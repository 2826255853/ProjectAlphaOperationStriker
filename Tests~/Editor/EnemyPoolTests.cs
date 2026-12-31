#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Regression coverage for docs/systems/ENEMY_OBJECT_POOL.md:
/// reuse identity, reset of per-life state, single settlement, pool limits and
/// fallback paths. Fixtures use lightweight runtime enemies so the pool contract
/// is verified independently from scene content.
/// </summary>
public sealed class EnemyPoolTests
{
    private readonly List<GameObject> owned = new List<GameObject>();
    private EnemyPool.Snapshot baseline;

    [SetUp]
    public void SetUp()
    {
        EnemyPool.ClosePool();
        EnemyPool.ConfigureLimits(EnemyPool.DefaultMaxIdlePerPool, EnemyPool.DefaultMaxTotalPerPool);
        EnemyPool.Enabled = true;
        EnemyPool.ResetDiagnostics();
        baseline = EnemyPool.Stats;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = owned.Count - 1; i >= 0; i--)
            if (owned[i] != null) UnityEngine.Object.DestroyImmediate(owned[i]);
        owned.Clear();
        EnemyPool.ClosePool();
        EnemyPool.Enabled = true;
        EnemyPool.ConfigureLimits(EnemyPool.DefaultMaxIdlePerPool, EnemyPool.DefaultMaxTotalPerPool);
        EnemyPool.ResetDiagnostics();
        if (EconomyManager.Instance != null)
            UnityEngine.Object.DestroyImmediate(EconomyManager.Instance.gameObject);
    }

    [Test]
    public void KilledEnemyReturnsToPoolAndNextSpawnReusesCleanInstance()
    {
        GameObject prefab = CreateEnemyPrefab("Pool Kill Stub");
        EnemySpawnPoint spawn = CreateSpawn(prefab, new Vector3(2f, 0f, 3f));
        GameObject parent = Track(new GameObject("Spawned Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        int spawnedEvents = 0;
        int resolvedEvents = 0;
        EnemyInstance.ResolutionState resolvedState = EnemyInstance.ResolutionState.Alive;
        Action<EnemyInstance> onSpawned = _ => spawnedEvents++;
        Action<EnemyInstance, EnemyInstance.ResolutionState> onResolved = (_, state) =>
        {
            resolvedEvents++;
            resolvedState = state;
        };
        Subscribe("Spawned", onSpawned);
        Subscribe("Resolved", onResolved);
        try
        {
            EconomyManager wallet = EconomyManager.GetOrCreate();
            wallet.BeginRun(100);
            GameObject slowSource = Track(new GameObject("Slow Source"));

            EnemyInstance first = spawn.SpawnEnemy();
            Track(first.gameObject);
            EnemyHealth health = GetComponent<EnemyHealth>(first);
            GroundEnemyCombat combat = first.GetComponent<GroundEnemyCombat>();
            Assert.That(combat, Is.Not.Null, "A ground spawn should still attach GroundEnemyCombat.");
            Assert.That(first.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));
            Assert.That(first.LeaseVersion, Is.EqualTo(1));
            Assert.That(spawnedEvents, Is.EqualTo(1));
            Assert.That(health.CurrentHealth, Is.EqualTo(health.MaxHealth));

            // Pollute per-life state before retirement.
            health.SetProtected(true);
            health.SetProtected(false);
            health.SetSlow(slowSource, 0.5f, 0.4f);
            health.TakeDamage(25f, DamageType.Fire);
            first.PathFollower.CombatMovementPaused = true;
            SetProperty(first.PathFollower, "CombatSpeedMultiplier", 2f);
            first.PathFollower.MissionMovementBlocked = true;
            first.PathFollower.FollowCombatPath(new[] { new Vector3(50f, 0f, 50f) });
            SetField(combat, "attackCooldownRemaining", 4f);
            SetField(combat, "nextRepathTime", 99f);
            first.GetComponent<EnemyPoolResetProbe>().MarkDirty();

            health.TakeDamage(1000f, DamageType.Fire);

            Assert.That(first.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Killed));
            Assert.That(wallet.Balance, Is.EqualTo(110), "A killed enemy grants its reward once.");
            Assert.That(resolvedEvents, Is.EqualTo(1));
            Assert.That(resolvedState, Is.EqualTo(EnemyInstance.ResolutionState.Killed));
            Assert.That(EnemyPool.IsIdle(first), Is.True, "The dead enemy should wait in the pool.");
            Assert.That(first.gameObject.activeSelf, Is.False);
            Assert.That(EnemyPool.Stats.TotalCreated - baseline.TotalCreated, Is.EqualTo(1));
            Assert.That(EnemyPool.Stats.TotalReturned - baseline.TotalReturned, Is.EqualTo(1));

            // An idle instance must not accept new damage or rewards.
            health.TakeDamage(50f, DamageType.Fire);
            Assert.That(wallet.Balance, Is.EqualTo(110));
            Assert.That(resolvedEvents, Is.EqualTo(1));

            EnemyInstance second = spawn.SpawnEnemy();
            Track(second.gameObject);
            Assert.That(second, Is.SameAs(first), "The next spawn of the same template should reuse the instance.");
            Assert.That(EnemyPool.Stats.TotalCreated - baseline.TotalCreated, Is.EqualTo(1));
            Assert.That(EnemyPool.Stats.TotalReused - baseline.TotalReused, Is.EqualTo(1));
            Assert.That(second.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));
            Assert.That(second.LeaseVersion, Is.EqualTo(2));
            Assert.That(second.gameObject.activeSelf, Is.True);
            Assert.That(second.transform.parent, Is.SameAs(parent.transform));
            Assert.That(second.transform.position, Is.EqualTo(new Vector3(2f, 0f, 3f)));
            Assert.That(spawnedEvents, Is.EqualTo(2));
            Assert.That(GetProperty<string>(second, "DisplayName"), Is.Empty);
            Assert.That(second.SpawnSequence, Is.Not.EqualTo(0));

            // Fully reset state.
            EnemyHealth secondHealth = GetComponent<EnemyHealth>(second);
            Assert.That(secondHealth.CurrentHealth, Is.EqualTo(secondHealth.MaxHealth));
            Assert.That(secondHealth.IsDead, Is.False);
            Assert.That(secondHealth.IsProtected, Is.False);
            Assert.That(secondHealth.MovementSpeedMultiplier, Is.EqualTo(1f));
            Assert.That(secondHealth.AttackSpeedMultiplier, Is.EqualTo(1f));
            Assert.That(secondHealth.IsTargetable, Is.True);
            Assert.That(second.PathFollower, Is.SameAs(first.PathFollower));
            Assert.That(second.PathFollower.IsInitialized, Is.True);
            Assert.That(second.PathFollower.HasArrived, Is.False);
            Assert.That(second.PathFollower.IsFollowingCombatPath, Is.False);
            Assert.That(second.PathFollower.CombatMovementPaused, Is.False);
            Assert.That(GetProperty<float>(second.PathFollower, "CombatSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(second.PathFollower.MissionMovementBlocked, Is.False);
            GroundEnemyCombat secondCombat = second.GetComponent<GroundEnemyCombat>();
            Assert.That(secondCombat, Is.Not.Null);
            Assert.That(GetField<float>(secondCombat, "attackCooldownRemaining"), Is.EqualTo(0f));
            Assert.That(GetField<float>(secondCombat, "nextRepathTime"), Is.EqualTo(0f));
            Assert.That(secondCombat.IsAttacking, Is.False);
            Assert.That(secondCombat.CurrentTarget, Is.Null);
            EnemyPoolResetProbe probe = second.GetComponent<EnemyPoolResetProbe>();
            Assert.That(probe.Dirty, Is.EqualTo(0), "IEnemyPoolResettable must run before reuse.");
            Assert.That(probe.ResetCount, Is.EqualTo(1));

            secondHealth.TakeDamage(1000f, DamageType.Fire);
            Assert.That(wallet.Balance, Is.EqualTo(120), "Reward is granted once per new life, not carried over.");
            Assert.That(resolvedEvents, Is.EqualTo(2));
            Assert.That(spawnedEvents, Is.EqualTo(2));
        }
        finally
        {
            Unsubscribe("Spawned", onSpawned);
            Unsubscribe("Resolved", onResolved);
        }
    }

    [Test]
    public void ForcedRetirementClearsBurnSlowAndProtectionBeforeReuse()
    {
        GameObject prefab = CreateEnemyPrefab("Pool Despawn Stub");
        EnemySpawnPoint spawn = CreateSpawn(prefab, new Vector3(-1f, 0.5f, 4f));
        GameObject parent = Track(new GameObject("Despawn Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);
        GameObject slowSource = Track(new GameObject("Slow Source"));

        EnemyInstance first = spawn.SpawnEnemy();
        Track(first.gameObject);
        EnemyHealth health = GetComponent<EnemyHealth>(first);
        health.SetProtected(true);
        health.SetSlow(slowSource, 0.7f, 0.6f);
        FireStatusEffect burn = first.gameObject.AddComponent<FireStatusEffect>();
        SetProperty(burn, "RemainingSeconds", 5f);
        SetProperty(burn, "DamagePerSecond", 2f);
        Assert.That(health.IsProtected, Is.True);
        Assert.That(burn.IsBurning, Is.True);
        first.GetComponent<EnemyPoolResetProbe>().MarkDirty();

        Invoke(first, "DespawnAndRelease");
        Assert.That(first.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Despawned));
        Assert.That(EnemyPool.IsIdle(first), Is.True);
        Assert.That(wallet.Balance, Is.EqualTo(100), "Forced retirement must not reward a kill.");

        EnemyInstance second = spawn.SpawnEnemy();
        Track(second.gameObject);
        Assert.That(second, Is.SameAs(first));
        EnemyHealth secondHealth = GetComponent<EnemyHealth>(second);
        Assert.That(secondHealth.IsProtected, Is.False);
        Assert.That(secondHealth.IsTargetable, Is.True);
        Assert.That(secondHealth.MovementSpeedMultiplier, Is.EqualTo(1f));
        Assert.That(secondHealth.AttackSpeedMultiplier, Is.EqualTo(1f));
        Assert.That(burn.IsBurning, Is.False);
        Assert.That(burn.RemainingSeconds, Is.EqualTo(0f));
        Assert.That(second.GetComponent<EnemyPoolResetProbe>().Dirty, Is.EqualTo(0));
        Assert.That(secondHealth.CurrentHealth, Is.EqualTo(secondHealth.MaxHealth));
    }

    [Test]
    public void ArrivalAtCoreResolvesLeakedOnceAndReusesTheInstance()
    {
        GameObject prefab = CreateEnemyPrefab("Pool Core Stub");
        GameObject coreObject = Track(new GameObject("Pool Core"));
        coreObject.transform.position = Vector3.zero;
        EnemyCore core = coreObject.AddComponent<EnemyCore>();
        Invoke(core, "Awake");
        EnemySpawnPoint spawn = CreateSpawn(prefab, Vector3.zero);
        SetField(spawn, "core", core);
        GameObject parent = Track(new GameObject("Core Spawn Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);

        int leakedResolved = 0;
        Action<EnemyInstance, EnemyInstance.ResolutionState> onResolved = (_, state) =>
        {
            if (state == EnemyInstance.ResolutionState.Leaked) leakedResolved++;
        };
        Subscribe("Resolved", onResolved);
        try
        {
            EnemyInstance first = spawn.SpawnEnemy();
            Track(first.gameObject);
            Assert.That(first.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Leaked),
                "Spawning inside the core must resolve synchronously like before.");
            Assert.That(core.CurrentHealth, Is.EqualTo(core.MaxHealth - 2f));
            Assert.That(wallet.Balance, Is.EqualTo(100));
            Assert.That(leakedResolved, Is.EqualTo(1));
            Assert.That(EnemyPool.IsIdle(first), Is.True);

            EnemyInstance second = spawn.SpawnEnemy();
            Track(second.gameObject);
            Assert.That(second, Is.SameAs(first));
            Assert.That(second.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Leaked));
            Assert.That(second.LeaseVersion, Is.EqualTo(2));
            Assert.That(core.CurrentHealth, Is.EqualTo(core.MaxHealth - 4f),
                "Each spawn resolves its own leak once.");
            Assert.That(leakedResolved, Is.EqualTo(2));
            Assert.That(EnemyPool.Stats.TotalCreated - baseline.TotalCreated, Is.EqualTo(1));
            Assert.That(EnemyPool.Stats.TotalReused - baseline.TotalReused, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.EqualTo(100));
        }
        finally
        {
            Unsubscribe("Resolved", onResolved);
        }
    }

    [Test]
    public void PoolLimitsRejectOverflowAndTrimExcessIdleWithoutStealingActiveEnemies()
    {
        EnemyPool.ConfigureLimits(1, 2);
        EnemyPool.ResetDiagnostics();
        GameObject prefab = CreateEnemyPrefab("Pool Limit Stub");
        EnemySpawnPoint spawn = CreateSpawn(prefab, new Vector3(6f, 0f, 6f));
        GameObject parent = Track(new GameObject("Limit Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);

        EnemyInstance a = spawn.SpawnEnemy();
        EnemyInstance b = spawn.SpawnEnemy();
        EnemyInstance overflow = spawn.SpawnEnemy();
        Track(a.gameObject);
        Track(b.gameObject);
        Track(overflow.gameObject);
        Assert.That(a, Is.Not.SameAs(b));
        Assert.That(overflow, Is.Not.SameAs(a));
        Assert.That(overflow, Is.Not.SameAs(b));
        Assert.That(EnemyPool.IsPooled(a), Is.True);
        Assert.That(EnemyPool.IsPooled(b), Is.True);
        Assert.That(EnemyPool.IsPooled(overflow), Is.False, "Overflow must fall back to the non-pooled path.");
        Assert.That(EnemyPool.Stats.TotalCreated, Is.EqualTo(2));
        Assert.That(EnemyPool.Stats.OverflowFallbacks, Is.EqualTo(1));
        Assert.That(a.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));
        Assert.That(b.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));

        GetComponent<EnemyHealth>(a).TakeDamage(1000f);
        Assert.That(EnemyPool.IsIdle(a), Is.True);
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(1));
        GetComponent<EnemyHealth>(b).TakeDamage(1000f);
        Assert.That(EnemyPool.IsIdle(b), Is.False, "Idle stock above the cap is discarded, never stacked.");
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(1));
        Assert.That(EnemyPool.Stats.TotalDestroyed, Is.EqualTo(1));

        EnemyInstance next = spawn.SpawnEnemy();
        Track(next.gameObject);
        Assert.That(next, Is.SameAs(a), "Only the retained idle instance may be reused.");
        Assert.That(EnemyPool.IsIdle(a), Is.False);
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(0));
    }

    [Test]
    public void DuplicateReturnIsRejectedAndCloseDestroysIdleStock()
    {
        GameObject prefab = CreateEnemyPrefab("Pool Close Stub");
        EnemySpawnPoint spawn = CreateSpawn(prefab, new Vector3(8f, 0f, 1f));
        GameObject parent = Track(new GameObject("Close Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);

        EnemyInstance first = spawn.SpawnEnemy();
        Track(first.gameObject);
        GetComponent<EnemyHealth>(first).TakeDamage(1000f);
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(1));
        Assert.That((bool)Invoke(first, "TryReleaseToPool"), Is.True,
            "A duplicate return is absorbed as a no-op.");
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(1));
        Assert.That(EnemyPool.Stats.RejectedReturns, Is.EqualTo(1));

        EnemyPool.ClosePool();
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(0));
        Assert.That(EnemyPool.Stats.PoolCount, Is.EqualTo(0));
        Assert.That(first == null, Is.True, "Closing the pool destroys idle instances.");

        EnemyInstance afterClose = spawn.SpawnEnemy();
        Track(afterClose.gameObject);
        Assert.That(afterClose == null, Is.False);
        Assert.That(EnemyPool.Stats.TotalCreated, Is.EqualTo(2));
        Assert.That(EnemyPool.Stats.TotalReused, Is.EqualTo(0));
    }

    [Test]
    public void ResetFailureDiscardsInstanceAndFallsBackToFreshInstance()
    {
        GameObject prefab = CreateEnemyPrefab("Pool Broken Reset Stub");
        EnemySpawnPoint spawn = CreateSpawn(prefab, new Vector3(0f, 0f, 7f));
        GameObject parent = Track(new GameObject("Broken Reset Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);

        EnemyInstance first = spawn.SpawnEnemy();
        Track(first.gameObject);
        EnemyPoolResetProbe probe = first.GetComponent<EnemyPoolResetProbe>();
        GetComponent<EnemyHealth>(first).TakeDamage(1000f);
        Assert.That(EnemyPool.IsIdle(first), Is.True);

        // Break the next reset: the pool must discard the instance and create a fresh one.
        probe.ThrowOnReset = true;
        LogAssert.Expect(LogType.Exception, new Regex("Simulated reset failure"));
        EnemyInstance second = spawn.SpawnEnemy();
        Track(second.gameObject);
        Assert.That(second == null, Is.False);
        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(EnemyPool.Stats.ResetFailures, Is.EqualTo(1));
        Assert.That(EnemyPool.Stats.TotalCreated, Is.EqualTo(2));
        Assert.That(second.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));
        Assert.That(second.GetComponent<EnemyPoolResetProbe>().ThrowOnReset, Is.False,
            "The discarded instance must not be rented again.");
    }

    [Test]
    public void WarmCreatesIdleInstancesThatAreReusedBeforeAnyNewCreation()
    {
        GameObject prefab = CreateEnemyPrefab("Pool Warm Stub");
        EnemySpawnPoint spawn = CreateSpawn(prefab, new Vector3(1f, 0f, 2f));
        GameObject parent = Track(new GameObject("Warm Parent"));
        SetField(spawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);

        int warmed = EnemyPool.Warm(prefab, MonsterType.Ground, false, 2);
        Assert.That(warmed, Is.EqualTo(2));
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(2));
        Assert.That(EnemyPool.Stats.LeasedInstances, Is.EqualTo(0));

        EnemyInstance first = spawn.SpawnEnemy();
        Track(first.gameObject);
        EnemyInstance second = spawn.SpawnEnemy();
        Track(second.gameObject);
        Assert.That(first, Is.Not.SameAs(second));
        Assert.That(EnemyPool.Stats.TotalCreated - baseline.TotalCreated, Is.EqualTo(2),
            "Warmed instances must be rented before creating new ones.");
        Assert.That(EnemyPool.Stats.TotalReused - baseline.TotalReused, Is.EqualTo(2));
        Assert.That(EnemyPool.Stats.IdleInstances, Is.EqualTo(0));
        Assert.That(first.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));
        Assert.That(second.Resolution, Is.EqualTo(EnemyInstance.ResolutionState.Alive));
        Assert.That(GetComponent<EnemyHealth>(first).CurrentHealth, Is.EqualTo(GetComponent<EnemyHealth>(first).MaxHealth));
        Assert.That(GetComponent<EnemyHealth>(second).CurrentHealth, Is.EqualTo(GetComponent<EnemyHealth>(second).MaxHealth));
    }

    [Test]
    public void DomeBossAndSelfDestructTemplatesUseLegacyPath()
    {
        GameObject bossLike = Track(new GameObject("Boss Stub Prefab"));
        bossLike.AddComponent<EnemyHealth>();
        bossLike.AddComponent<TF04BossEntranceCinematic>();
        EnemySpawnPoint bossSpawn = CreateSpawn(bossLike, Vector3.zero);
        GameObject parent = Track(new GameObject("Legacy Parent"));
        SetField(bossSpawn, "enemyParent", parent.transform);
        EconomyManager wallet = EconomyManager.GetOrCreate();
        wallet.BeginRun(100);

        EnemyInstance first = bossSpawn.SpawnEnemy();
        Track(first.gameObject);
        EnemyInstance second = bossSpawn.SpawnEnemy();
        Track(second.gameObject);
        Assert.That(first, Is.Not.SameAs(second));
        Assert.That(EnemyPool.IsPooled(first), Is.False);
        Assert.That(EnemyPool.IsPooled(second), Is.False);
        Assert.That(EnemyPool.Stats.TotalCreated, Is.EqualTo(0));
    }

    private GameObject CreateEnemyPrefab(string name)
    {
        var prefab = new GameObject(name);
        owned.Add(prefab);
        prefab.AddComponent<EnemyHealth>();
        prefab.AddComponent<MonsterPathFollower>();
        prefab.AddComponent<EnemyPoolResetProbe>();
        return prefab;
    }

    private EnemySpawnPoint CreateSpawn(GameObject prefab, Vector3 position)
    {
        var spawnObject = Track(new GameObject("Spawn " + prefab.name));
        spawnObject.transform.position = position;
        var spawn = spawnObject.AddComponent<EnemySpawnPoint>();
        spawn.EnemyPrefab = prefab;
        return spawn;
    }

    private GameObject Track(GameObject go)
    {
        owned.Add(go);
        return go;
    }

    private static T GetComponent<T>(EnemyInstance instance) where T : Component =>
        instance.GetComponent<T>();

    private static void SetProperty(object target, string name, object value)
    {
        PropertyInfo property = target.GetType().GetProperty(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(property, Is.Not.Null, "Missing property " + name);
        property.SetValue(target, value);
    }

    private static T GetProperty<T>(object target, string name)
    {
        PropertyInfo property = target.GetType().GetProperty(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(property, Is.Not.Null, "Missing property " + name);
        return (T)property.GetValue(target);
    }

    private static void Subscribe(string eventName, Delegate handler)
    {
        FieldInfo field = typeof(EnemyInstance).GetField(eventName,
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, "Missing EnemyInstance event " + eventName);
        field.SetValue(null, Delegate.Combine((Delegate)field.GetValue(null), handler));
    }

    private static void Unsubscribe(string eventName, Delegate handler)
    {
        FieldInfo field = typeof(EnemyInstance).GetField(eventName,
            BindingFlags.Static | BindingFlags.NonPublic);
        field?.SetValue(null, Delegate.Remove((Delegate)field.GetValue(null), handler));
    }

    private static object Invoke(object target, string methodName, params object[] args)
    {
        MethodInfo method = target.GetType().GetMethod(methodName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null, "Missing method " + methodName);
        return method.Invoke(target, args);
    }

    private static void SetField(object target, string fieldName, object value)
    {
        FieldInfo field = target.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, "Missing field " + fieldName);
        field.SetValue(target, value);
    }

    private static T GetField<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.That(field, Is.Not.Null, "Missing field " + fieldName);
        return (T)field.GetValue(target);
    }
}

/// <summary>Test hook verifying IEnemyPoolResettable execution and reset-failure isolation.</summary>
public sealed class EnemyPoolResetProbe : MonoBehaviour, IEnemyPoolResettable
{
    public int Dirty { get; private set; }
    public int ResetCount { get; private set; }
    public bool ThrowOnReset { get; set; }

    public void MarkDirty() => Dirty++;

    public void ResetForPool()
    {
        ResetCount++;
        if (ThrowOnReset) throw new InvalidOperationException("Simulated reset failure");
        Dirty = 0;
    }

    public void PrepareForRent() => ThrowOnReset = false;
}
#endif
