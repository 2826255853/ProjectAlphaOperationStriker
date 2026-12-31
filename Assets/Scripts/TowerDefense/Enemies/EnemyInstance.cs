using System;
using UnityEngine;

/// <summary>Runtime identity for an enemy created by an <see cref="EnemySpawnPoint"/>.</summary>
public sealed class EnemyInstance : MonoBehaviour
{
    private static EnemyInstance[] activeSnapshot;
    internal static int CandidateRevision { get; private set; }

    // Discover once after membership changes. The native enumeration order is
    // also the tie-break order used by the existing turret target comparisons.
    // Existing readers keep their snapshot if a damage callback despawns an enemy.
    internal static ReadOnlySpan<EnemyInstance> ActiveSnapshot => activeSnapshot ??= FindObjectsByType<EnemyInstance>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        activeSnapshot = null;
        CandidateRevision = 0;
    }

    private static void InvalidateSnapshot()
    {
        activeSnapshot = null;
        CandidateRevision++;
    }

    public enum ResolutionState { Alive, Killed, Leaked, Despawned }
    internal static event Action<EnemyInstance> CoreReached;
    internal static event Action<EnemyInstance> Spawned;
    internal static event Action<EnemyInstance, ResolutionState> Resolved;

    public ResolutionState Resolution { get; private set; } = ResolutionState.Despawned;
    /// <summary>Increments on every spawn so pooled-instance references from an earlier life can be rejected.</summary>
    public int LeaseVersion { get; private set; }
    internal EnemyPool.Bucket PoolBucket { get; set; }
    internal bool PooledIdle { get; set; }
    internal bool IsRetiredInPool => PoolBucket != null && Resolution != ResolutionState.Alive;
    internal bool IsActivating { get; private set; }
    public int KillReward { get; private set; }
    public Guid RunId { get; private set; }
    public EnemySpawnPoint SpawnPoint { get; private set; }
    public int SpawnSequence { get; private set; }
    public float SpawnTime { get; private set; }
    public int WaveNumber { get; private set; }
    public int SpawnIndexInWave { get; private set; }
    public MonsterType MonsterType { get; internal set; }
    internal string DisplayName { get; set; }
    private MonsterPathFollower pathFollower;
    private EnemyHealth health;
    private Collider aimCollider;
    private Renderer aimRenderer;
    internal EnemyHealth Health => health != null ? health : GetComponent<EnemyHealth>();

    internal Bounds AimBounds
    {
        get
        {
            if (aimCollider == null || !aimCollider.gameObject.activeInHierarchy)
                aimCollider = GetComponentInChildren<Collider>();
            if (aimCollider != null) return aimCollider.bounds;

            if (aimRenderer == null || !aimRenderer.gameObject.activeInHierarchy)
                aimRenderer = GetComponentInChildren<Renderer>();
            return aimRenderer != null ? aimRenderer.bounds : new Bounds(transform.position, Vector3.one * 0.6f);
        }
    }

    private void OnTransformChildrenChanged()
    {
        aimCollider = null;
        aimRenderer = null;
    }

    private float? bossCoreDamage;
    private EconomyManager economy;

    public MonsterPathFollower PathFollower
    {
        get => pathFollower;
        internal set
        {
            if (pathFollower == value) return;
            if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
            pathFollower = value;
            if (pathFollower != null) pathFollower.Arrived += HandleArrived;
        }
    }

    internal void ConfigureBoss(WaveManager.BossGroup boss)
    {
        bossCoreDamage = Mathf.Max(0f, boss.coreDamage);
        var receiver = GetComponent<EnemyHealth>() ?? gameObject.AddComponent<EnemyHealth>();
        receiver.SetMaxHealth(boss.bossHealth);
    }

    internal void Initialize(EnemySpawnPoint spawnPoint, int spawnSequence, int waveNumber, int spawnIndexInWave)
    {
        DetachCallbacks();
        if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
        pathFollower = null;
        LeaseVersion = unchecked(LeaseVersion + 1);
        bossCoreDamage = null;
        aimCollider = null;
        aimRenderer = null;
        SpawnPoint = spawnPoint;
        SpawnSequence = spawnSequence;
        SpawnTime = Time.time;
        WaveNumber = waveNumber;
        SpawnIndexInWave = spawnIndexInWave;

        EnsureDamageReceiver();
        health = GetComponent<EnemyHealth>();
        health.ResetHealth();
        economy = EconomyManager.GetOrCreate();
        RunId = economy.RunId;
        KillReward = spawnPoint != null ? spawnPoint.GetKillReward(MonsterType) : 0;
        Resolution = ResolutionState.Alive;
        health.Died += HandleDied;
    }

    internal void ActivateAndPublish(bool activate)
    {
        IsActivating = true;
        try
        {
            if (activate) gameObject.SetActive(true);
            if (!gameObject.activeInHierarchy)
            {
                DespawnAndRelease();
                return;
            }
            if (Resolution == ResolutionState.Alive) Spawned?.Invoke(this);
        }
        finally
        {
            IsActivating = false;
            if (this != null && gameObject.activeInHierarchy)
            {
                if (PoolBucket != null) EnemyPool.FinishActivation(this);
                else if (Resolution != ResolutionState.Alive) gameObject.SetActive(false);
            }
        }

        // Building the initial path can complete it before the enemy is announced.
        if (pathFollower != null && pathFollower.HasArrived) HandleArrived(pathFollower);
    }

    /// <summary>
    /// Restores this instance to the same baseline as a freshly created one.
    /// Called by <see cref="EnemyPool"/> while the object is still inactive.
    /// </summary>
    internal bool ResetForPool()
    {
        EnemyHealth currentHealth = GetComponent<EnemyHealth>();
        if (currentHealth != null) currentHealth.Died -= HandleDied;
        if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
        pathFollower = null;

        health = currentHealth;
        SpawnPoint = null;
        SpawnSequence = 0;
        SpawnTime = 0f;
        WaveNumber = 0;
        SpawnIndexInWave = 0;
        MonsterType = MonsterType.Ground;
        DisplayName = string.Empty;
        KillReward = 0;
        RunId = Guid.Empty;
        economy = null;
        bossCoreDamage = null;
        aimCollider = null;
        aimRenderer = null;
        Resolution = ResolutionState.Despawned;

        bool ok = true;
        try
        {
            currentHealth?.ResetForPool();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            ok = false;
        }

        MonsterPathFollower follower = GetComponent<MonsterPathFollower>();
        if (follower != null)
        {
            try { follower.ResetForPool(); }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                ok = false;
            }
        }

        if (resettables == null) resettables = GetComponentsInChildren<IEnemyPoolResettable>(true);
        for (int i = 0; i < resettables.Length; i++)
        {
            IEnemyPoolResettable resettable = resettables[i];
            if (resettable == null) continue;
            try { resettable.ResetForPool(); }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                ok = false;
            }
        }
        return ok;
    }

    private IEnemyPoolResettable[] resettables;

    /// <summary>Detaches per-life callbacks when the pool takes ownership of an idle instance.</summary>
    internal void PrepareForPoolIdle()
    {
        if (Resolution == ResolutionState.Alive) TryResolve(ResolutionState.Despawned);
        DetachCallbacks();
        if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
        pathFollower = null;
        aimCollider = null;
        aimRenderer = null;
    }

    internal bool TryReleaseToPool() => PoolBucket != null && EnemyPool.Return(this);

    /// <summary>Forced retirement that never rewards a kill (used by cleanup and self-destruct paths).</summary>
    internal void DespawnAndRelease()
    {
        if (TryReleaseToPool()) return;
        if (Resolution == ResolutionState.Alive) TryResolve(ResolutionState.Despawned);
        DetachCallbacks();
        if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
        if (!IsActivating && gameObject.activeSelf) gameObject.SetActive(false);
        Destroy(gameObject);
    }

    private void EnsureDamageReceiver()
    {
        if (GetComponent<EnemyHealth>() == null)
        {
            gameObject.AddComponent<EnemyHealth>();
        }

        // Some imported test models contain only renderers. Add a simple body
        // hit volume so a hitscan weapon has a physical target to intersect.
        if (GetComponentInChildren<Collider>(true) != null)
        {
            return;
        }

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        CapsuleCollider hitCollider = gameObject.AddComponent<CapsuleCollider>();
        Vector3 lossyScale = transform.lossyScale;
        float scaleX = Mathf.Max(0.001f, Mathf.Abs(lossyScale.x));
        float scaleY = Mathf.Max(0.001f, Mathf.Abs(lossyScale.y));
        float scaleZ = Mathf.Max(0.001f, Mathf.Abs(lossyScale.z));
        hitCollider.center = transform.InverseTransformPoint(bounds.center);
        hitCollider.height = Mathf.Max(0.2f, bounds.size.y / scaleY);
        hitCollider.radius = Mathf.Max(0.1f, Mathf.Max(bounds.size.x / scaleX, bounds.size.z / scaleZ) * 0.5f);
        hitCollider.direction = 1;
    }

    private void HandleArrived(MonsterPathFollower follower)
    {
        if (IsActivating) return;
        if (follower.HasCoreTarget && TryResolve(ResolutionState.Leaked))
        {
            if (IsCurrentRun && SpawnPoint != null && SpawnPoint.Core != null)
            {
                CoreReached?.Invoke(this);
                if (bossCoreDamage.HasValue) SpawnPoint.Core.TakeDamage(bossCoreDamage.Value);
                else SpawnPoint.Core.TakeDamage(MonsterType);
            }
            if (!TryReleaseToPool()) Destroy(gameObject);
        }
    }

    private bool IsCurrentRun => economy != null && economy == EconomyManager.Instance
        && economy.IsInitialized && economy.RunId == RunId;

    private void HandleDied(EnemyHealth sender)
    {
        if (!TryResolve(ResolutionState.Killed) || !IsCurrentRun) return;
        try
        {
            economy.Grant(KillReward);
        }
        catch (OverflowException)
        {
            // A rejected reward must not interrupt EnemyHealth's destruction.
            Debug.LogWarning("击杀奖励超过金币余额上限，本次奖励未发放。", this);
        }
    }

    private bool TryResolve(ResolutionState result)
    {
        if (Resolution != ResolutionState.Alive) return false;
        Resolution = result;
        DetachCallbacks();
        if (pathFollower != null) pathFollower.enabled = false;
        Resolved?.Invoke(this, result);
        return true;
    }

    private void DetachCallbacks()
    {
        if (health != null) health.Died -= HandleDied;
        if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
    }

    private void OnEnable() => InvalidateSnapshot();

    private void OnDisable()
    {
        InvalidateSnapshot();
        if (PoolBucket != null && EnemyPool.ReturnAfterDisable(this)) return;
        TryResolve(ResolutionState.Despawned);
        DetachCallbacks();
    }

    private void OnDestroy()
    {
        InvalidateSnapshot();
        TryResolve(ResolutionState.Despawned);
        DetachCallbacks();
        if (pathFollower != null) pathFollower.Arrived -= HandleArrived;
        EnemyPool.NotifyDestroyed(this);
    }
}
