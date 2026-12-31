using System;
using System.Collections.Generic;
using AlphaStriker.Cinematics;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Implemented by enemy components that keep per-life state which must be restored
/// before a pooled instance is rented again. Called while the instance is inactive.
/// </summary>
public interface IEnemyPoolResettable
{
    void ResetForPool();
}

/// <summary>
/// Per-template enemy object pool for docs/systems/ENEMY_OBJECT_POOL.md.
/// Owns acquisition, return, reset and physical destruction of pooled enemy
/// instances. Gameplay rules (target selection, routes, rewards, core damage and
/// wave progress) remain in <see cref="EnemySpawnPoint"/>, <see cref="EnemyInstance"/>
/// and the enemy components.
/// </summary>
public static class EnemyPool
{
    public const int DefaultMaxIdlePerPool = 24;
    public const int DefaultMaxTotalPerPool = 64;

    /// <summary>Maximum number of idle instances kept per pool key.</summary>
    public static int MaxIdlePerPool { get; private set; } = DefaultMaxIdlePerPool;

    /// <summary>Hard cap on idle plus leased instances created per pool key.</summary>
    public static int MaxTotalPerPool { get; private set; } = DefaultMaxTotalPerPool;

    /// <summary>Allows disabling pooling for diagnostics; new spawns then use the original create/destroy path.</summary>
    public static bool Enabled { get; set; } = true;

    public readonly struct Snapshot
    {
        public readonly int PoolCount;
        public readonly int IdleInstances;
        public readonly int LeasedInstances;
        public readonly int TotalCreated;
        public readonly int TotalReused;
        public readonly int TotalReturned;
        public readonly int TotalDestroyed;
        public readonly int OverflowFallbacks;
        public readonly int RejectedReturns;
        public readonly int ResetFailures;

        public Snapshot(int poolCount, int idleInstances, int leasedInstances, int totalCreated,
            int totalReused, int totalReturned, int totalDestroyed, int overflowFallbacks,
            int rejectedReturns, int resetFailures)
        {
            PoolCount = poolCount;
            IdleInstances = idleInstances;
            LeasedInstances = leasedInstances;
            TotalCreated = totalCreated;
            TotalReused = totalReused;
            TotalReturned = totalReturned;
            TotalDestroyed = totalDestroyed;
            OverflowFallbacks = overflowFallbacks;
            RejectedReturns = rejectedReturns;
            ResetFailures = resetFailures;
        }
    }

    internal sealed class Bucket
    {
        public readonly PoolKey Key;
        public readonly GameObject Prefab;
        public readonly MonsterType Type;
        public readonly List<EnemyInstance> Idle = new List<EnemyInstance>();
        public readonly HashSet<EnemyInstance> Leased = new HashSet<EnemyInstance>();
        public readonly HashSet<EnemyInstance> Returning = new HashSet<EnemyInstance>();
        public bool Closed;
        public int Total => Idle.Count + Leased.Count + Returning.Count;

        public Bucket(PoolKey key, GameObject prefab, MonsterType type)
        {
            Key = key;
            Prefab = prefab;
            Type = type;
        }
    }

    internal readonly struct PoolKey : IEquatable<PoolKey>
    {
        public readonly GameObject Prefab;
        public readonly MonsterType Type;

        public PoolKey(GameObject prefab, MonsterType type)
        {
            Prefab = prefab;
            Type = type;
        }

        public bool Equals(PoolKey other) => ReferenceEquals(Prefab, other.Prefab) && Type == other.Type;

        public override bool Equals(object obj) => obj is PoolKey other && Equals(other);

        public override int GetHashCode()
        {
            int prefabHash = Prefab != null ? System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Prefab) : 0;
            return unchecked(prefabHash * 397 ^ (int)Type);
        }
    }

    private static readonly Dictionary<PoolKey, Bucket> pools = new Dictionary<PoolKey, Bucket>();
    private static Transform poolRoot;
    private static bool sceneHookRegistered;

    private static int totalCreated;
    private static int totalReused;
    private static int totalReturned;
    private static int totalDestroyed;
    private static int overflowFallbacks;
    private static int rejectedReturns;
    private static int resetFailures;

    public static Snapshot Stats
    {
        get
        {
            int idle = 0;
            int leased = 0;
            foreach (Bucket bucket in pools.Values)
            {
                if (bucket == null || bucket.Closed) continue;
                idle += bucket.Idle.Count;
                leased += bucket.Leased.Count;
            }
            return new Snapshot(pools.Count, idle, leased, totalCreated, totalReused, totalReturned,
                totalDestroyed, overflowFallbacks, rejectedReturns, resetFailures);
        }
    }

    public static void ConfigureLimits(int maxIdlePerPool, int maxTotalPerPool)
    {
        if (maxIdlePerPool < 0) throw new ArgumentOutOfRangeException(nameof(maxIdlePerPool));
        if (maxTotalPerPool < maxIdlePerPool) throw new ArgumentOutOfRangeException(nameof(maxTotalPerPool));
        MaxIdlePerPool = maxIdlePerPool;
        MaxTotalPerPool = maxTotalPerPool;
    }

    public static void ResetDiagnostics()
    {
        totalCreated = 0;
        totalReused = 0;
        totalReturned = 0;
        totalDestroyed = 0;
        overflowFallbacks = 0;
        rejectedReturns = 0;
        resetFailures = 0;
    }

    public static bool IsPooled(EnemyInstance instance) =>
        instance != null && instance.PoolBucket != null;

    public static bool IsIdle(EnemyInstance instance) =>
        instance != null && instance.PoolBucket != null && instance.PooledIdle;

    internal static bool IsTemplatePoolable(GameObject prefab, bool bossContext)
    {
        if (!Enabled || prefab == null || bossContext) return false;
        if (!prefab.activeSelf) return false;
        // Bosses and the After Thunder cinematic add one-shot components/state that are not resettable.
        if (prefab.GetComponent<TF04FoundryBossMovement>() != null) return false;
        if (prefab.GetComponent<TF04BossEntranceCinematic>() != null) return false;
        if (prefab.GetComponent<AfterThunderPlayback>() != null) return false;
        // Self-destruct units carry a multi-phase prime state; keep them on the legacy path.
        if (prefab.GetComponent<SelfDestructBotEnemy>() != null) return false;
        return true;
    }

    /// <summary>
    /// Pre-creates up to <paramref name="count"/> idle instances for a template.
    /// Warmed instances are inactive, never registered as live enemies and obey
    /// the same idle/total caps as runtime expansion.
    /// </summary>
    public static int Warm(GameObject template, MonsterType monsterType, bool bossContext, int count)
    {
        if (!IsTemplatePoolable(template, bossContext) || count <= 0) return 0;
        EnsureSceneHook();
        var key = new PoolKey(template, monsterType);
        if (!pools.TryGetValue(key, out Bucket bucket) || bucket.Closed)
        {
            bucket = new Bucket(key, template, monsterType);
            pools[key] = bucket;
        }

        int capacity = Math.Min(Math.Min(count, MaxIdlePerPool - bucket.Idle.Count),
            MaxTotalPerPool - bucket.Total);
        if (capacity <= 0) return 0;

        Transform root = EnsureRoot();
        int warmed = 0;
        for (int i = 0; i < capacity; i++)
        {
            GameObject created = InstantiateInactive(template, root);
            var instance = created.GetComponent<EnemyInstance>() ?? created.AddComponent<EnemyInstance>();
            if (created.GetComponent<MonsterPathFollower>() == null) created.AddComponent<MonsterPathFollower>();
            instance.PoolBucket = bucket;
            instance.PooledIdle = true;
            bucket.Idle.Add(instance);
            totalCreated++;
            warmed++;
        }
        return warmed;
    }

    internal static bool TryAcquire(GameObject template, MonsterType monsterType, bool bossContext,
        Vector3 position, Quaternion rotation, Transform parent, out GameObject enemy, out EnemyInstance instance)
    {
        enemy = null;
        instance = null;
        if (!IsTemplatePoolable(template, bossContext)) return false;

        EnsureSceneHook();
        var key = new PoolKey(template, monsterType);
        if (!pools.TryGetValue(key, out Bucket bucket) || bucket.Closed)
        {
            bucket = new Bucket(key, template, monsterType);
            pools[key] = bucket;
        }

        // Prefer an already idle instance; discard any stale/damaged candidates.
        while (bucket.Idle.Count > 0)
        {
            int last = bucket.Idle.Count - 1;
            EnemyInstance candidate = bucket.Idle[last];
            bucket.Idle.RemoveAt(last);
            if (candidate == null)
            {
                // Destroyed behind the pool's back; it has already left the pool bookkeeping.
                continue;
            }

            candidate.PooledIdle = false;
            if (!PrepareRentedInstance(candidate, template, position, rotation, parent))
            {
                resetFailures++;
                candidate.PoolBucket = null;
                DestroyPoolObject(candidate.gameObject);
                totalDestroyed++;
                PruneBucket(bucket);
                continue;
            }

            bucket.Leased.Add(candidate);
            totalReused++;
            instance = candidate;
            enemy = candidate.gameObject;
            return true;
        }

        if (!pools.TryGetValue(key, out Bucket activeBucket) || !ReferenceEquals(activeBucket, bucket) || bucket.Closed)
        {
            bucket = new Bucket(key, template, monsterType);
            pools[key] = bucket;
        }

        if (bucket.Total >= MaxTotalPerPool)
        {
            overflowFallbacks++;
            PruneBucket(bucket);
            return false;
        }

        GameObject created = InstantiateInactive(template, position, rotation, parent);
        instance = created.GetComponent<EnemyInstance>() ?? created.AddComponent<EnemyInstance>();
        if (created.GetComponent<MonsterPathFollower>() == null) created.AddComponent<MonsterPathFollower>();
        instance.PoolBucket = bucket;
        instance.PooledIdle = false;
        bucket.Leased.Add(instance);
        totalCreated++;
        enemy = created;
        return true;
    }

    private static bool PrepareRentedInstance(EnemyInstance instance, GameObject template,
        Vector3 position, Quaternion rotation, Transform parent)
    {
        Transform target = instance.transform;
        if (parent != null) target.SetParent(parent, false);
        else target.SetParent(null, false);
        target.position = position;
        target.rotation = rotation;
        target.localScale = template.transform.localScale;
        target.name = template.name + "(Clone)";

        // Warm stock has never run Awake or lived through a previous lease.
        if (instance.LeaseVersion == 0) return true;

        try
        {
            return instance.ResetForPool();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, instance);
            return false;
        }
    }

    internal static GameObject InstantiateInactive(GameObject template, Vector3 position, Quaternion rotation,
        Transform parent)
    {
        GameObject created = InstantiateInactive(template, EnsureRoot());
        created.transform.SetParent(parent, false);
        created.transform.SetPositionAndRotation(position, rotation);
        return created;
    }

    private static GameObject InstantiateInactive(GameObject template, Transform root)
    {
        GameObject created = UnityEngine.Object.Instantiate(template, root);
        created.SetActive(false);
        return created;
    }

    internal static bool Return(EnemyInstance instance) => ReturnCore(instance, defer: false);

    internal static bool ReturnAfterDisable(EnemyInstance instance) => ReturnCore(instance, defer: true);

    private static bool ReturnCore(EnemyInstance instance, bool defer)
    {
        if (instance == null) return false;
        Bucket bucket = instance.PoolBucket;
        if (bucket == null) return false;
        if (bucket.Closed || !pools.TryGetValue(bucket.Key, out Bucket current) || !ReferenceEquals(current, bucket))
        {
            rejectedReturns++;
            return false;
        }

        if (bucket.Returning.Contains(instance)) return true;

        if (instance.PooledIdle)
        {
            // Duplicate/late return: never enqueue twice.
            rejectedReturns++;
            return true;
        }

        if (!bucket.Leased.Remove(instance))
        {
            rejectedReturns++;
            return false;
        }

        bucket.Returning.Add(instance);
        try
        {
            instance.PrepareForPoolIdle();
        }
        finally
        {
            if (Application.isPlaying && (defer || instance.IsActivating))
                CompleteReturnNextFrame(instance, bucket);
            else
                CompleteReturn(instance, bucket);
        }
        return true;
    }

    private static async void CompleteReturnNextFrame(EnemyInstance instance, Bucket bucket)
    {
        // Unity is still changing the hierarchy in OnDisable or during activation.
        // Wait for those callbacks before changing activeSelf or moving the root.
        int leaseVersion = instance.LeaseVersion;
        await Awaitable.NextFrameAsync();
        if (instance != null && instance.LeaseVersion == leaseVersion) CompleteReturn(instance, bucket);
    }

    internal static void FinishActivation(EnemyInstance instance)
    {
        // An enable or spawn callback can retire the object while keeping its root active.
        Bucket bucket = instance.PoolBucket;
        if (bucket != null) CompleteReturn(instance, bucket);
    }

    private static void CompleteReturn(EnemyInstance instance, Bucket bucket)
    {
        if (instance == null || bucket.Closed || !bucket.Returning.Contains(instance)) return;
        if (instance.gameObject.activeSelf) instance.gameObject.SetActive(false);
        if (instance == null || bucket.Closed) return;

        if (MaxIdlePerPool <= 0 || bucket.Idle.Count >= MaxIdlePerPool)
        {
            bucket.Returning.Remove(instance);
            instance.PoolBucket = null;
            DestroyPoolObject(instance.gameObject);
            totalDestroyed++;
            PruneBucket(bucket);
            return;
        }

        Transform root = EnsureRoot();
        instance.transform.SetParent(root, false);
        if (instance == null || !bucket.Returning.Remove(instance)) return;
        instance.PooledIdle = true;
        bucket.Idle.Add(instance);
        totalReturned++;
    }

    internal static void NotifyDestroyed(EnemyInstance instance)
    {
        if (instance == null) return;
        Bucket bucket = instance.PoolBucket;
        if (bucket == null) return;
        instance.PoolBucket = null;
        bool tracked = false;
        if (instance.PooledIdle)
        {
            instance.PooledIdle = false;
            bucket.Idle.Remove(instance);
            tracked = true;
        }
        else if (bucket.Leased.Remove(instance) || bucket.Returning.Remove(instance))
        {
            tracked = true;
        }
        if (tracked) totalDestroyed++;
        PruneBucket(bucket);
    }

    /// <summary>
    /// Closes every pool: idle stock is destroyed, leased instances are detached from
    /// pool ownership and continue under the legacy destroy path when they retire.
    /// Safe to call repeatedly and on scene unload.
    /// </summary>
    public static void ClosePool()
    {
        if (pools.Count == 0)
        {
            if (poolRoot != null) DestroyPoolObject(poolRoot.gameObject);
            poolRoot = null;
            return;
        }

        var snapshot = new List<Bucket>(pools.Values);
        pools.Clear();
        for (int i = 0; i < snapshot.Count; i++)
        {
            Bucket bucket = snapshot[i];
            bucket.Closed = true;
            for (int j = 0; j < bucket.Idle.Count; j++)
            {
                EnemyInstance idle = bucket.Idle[j];
                if (idle == null) continue;
                idle.PoolBucket = null;
                idle.PooledIdle = false;
                DestroyPoolObject(idle.gameObject);
                totalDestroyed++;
            }
            foreach (EnemyInstance leased in bucket.Leased)
            {
                if (leased == null) continue;
                leased.PoolBucket = null;
                leased.PooledIdle = false;
            }
            foreach (EnemyInstance returning in bucket.Returning)
            {
                if (returning == null) continue;
                returning.PoolBucket = null;
                DestroyPoolObject(returning.gameObject);
                totalDestroyed++;
            }
            bucket.Idle.Clear();
            bucket.Leased.Clear();
            bucket.Returning.Clear();
        }

        if (poolRoot != null) DestroyPoolObject(poolRoot.gameObject);
        poolRoot = null;
    }

    private static void PruneBucket(Bucket bucket)
    {
        if (bucket == null || bucket.Closed) return;
        if (bucket.Total > 0) return;
        if (pools.TryGetValue(bucket.Key, out Bucket current) && ReferenceEquals(current, bucket))
            pools.Remove(bucket.Key);
    }

    private static Transform EnsureRoot()
    {
        if (poolRoot != null) return poolRoot;
        var rootObject = new GameObject("Enemy Pool (Runtime)");
        rootObject.SetActive(false);
        poolRoot = rootObject.transform;
        return poolRoot;
    }

    private static void DestroyPoolObject(UnityEngine.Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(target);
        else UnityEngine.Object.DestroyImmediate(target);
    }

    private static void EnsureSceneHook()
    {
        if (sceneHookRegistered) return;
        sceneHookRegistered = true;
        SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        SceneManager.sceneUnloaded += HandleSceneUnloaded;
    }

    private static void HandleSceneUnloaded(Scene scene)
    {
        // Single-scene project: everything in the old run belongs to the unloaded scene.
        ClosePool();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        pools.Clear();
        poolRoot = null;
        sceneHookRegistered = false;
        MaxIdlePerPool = DefaultMaxIdlePerPool;
        MaxTotalPerPool = DefaultMaxTotalPerPool;
        Enabled = true;
        ResetDiagnostics();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneHook() => EnsureSceneHook();
}
