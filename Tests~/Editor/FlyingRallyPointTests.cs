#if UNITY_INCLUDE_TESTS
using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>Covers ordered flying rally points and their arrival/core hand-off.</summary>
public sealed class FlyingRallyPointTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private static readonly MethodInfo TickMethod = typeof(MonsterPathFollower)
        .GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic);

    [TearDown]
    public void TearDown()
    {
        for (int i = objects.Count - 1; i >= 0; i--)
            if (objects[i] != null) UnityEngine.Object.DestroyImmediate(objects[i]);
        objects.Clear();
    }

    [Test]
    public void FlyingEnemyVisitsOrderedRallyPointsThenSwitchesToCoreOnce()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        int arrivals = 0;
        follower.Arrived += _ => arrivals++;
        follower.InitializeFlying(core.transform, core.Position, 10f, 2f, core,
            new[] { new Vector3(2f, 0f, 0f), new Vector3(5f, 0f, 0f) });

        Assert.That(follower.IsFlying, Is.True);
        Assert.That(follower.IsTravellingToRequiredWaypoint, Is.True);
        Assert.That(follower.IsTravellingToRallyPoint, Is.True);
        Assert.That(follower.RallyPointCount, Is.EqualTo(2));
        Assert.That(follower.CurrentRallyPointIndex, Is.EqualTo(0));
        Assert.That(follower.Waypoints.Count, Is.EqualTo(1));
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(2f, 2f, 0f)));
        Assert.That(follower.DestinationPosition, Is.EqualTo(new Vector3(2f, 0f, 0f)));

        Tick(follower, 1f);
        Assert.That(follower.transform.position, Is.EqualTo(new Vector3(2f, 2f, 0f)));
        Assert.That(follower.IsTravellingToRallyPoint, Is.True);
        Assert.That(follower.CurrentRallyPointIndex, Is.EqualTo(1));
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(5f, 2f, 0f)));
        Assert.That(follower.HasArrived, Is.False);
        Assert.That(arrivals, Is.Zero);

        Tick(follower, 1f);
        Assert.That(follower.transform.position, Is.EqualTo(new Vector3(5f, 2f, 0f)));
        Assert.That(follower.IsTravellingToRequiredWaypoint, Is.False);
        Assert.That(follower.CurrentRallyPointIndex, Is.EqualTo(-1));
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(10f, 2f, 0f)));
        Assert.That(follower.HasArrived, Is.False);
        Assert.That(arrivals, Is.Zero);

        Tick(follower, 1f);
        Assert.That(follower.HasArrived, Is.True);
        Assert.That(arrivals, Is.EqualTo(1));
        Assert.That(core.CurrentHealth, Is.EqualTo(core.MaxHealth), "The follower itself must not damage the core.");

        Tick(follower, 1f);
        follower.RebuildPath();
        Tick(follower, 1f);
        Assert.That(arrivals, Is.EqualTo(1), "Repeated ticks and rebuilds must not re-raise Arrived.");
    }

    [Test]
    public void EmptyRallyPointsKeepTheOriginalDirectFlight()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 3f, 0f));
        follower.InitializeFlying(core.transform, core.Position, 5f, 3f, core, Array.Empty<Vector3>());

        Assert.That(follower.IsTravellingToRequiredWaypoint, Is.False);
        Assert.That(follower.RallyPointCount, Is.Zero);
        Assert.That(follower.CurrentRallyPointIndex, Is.EqualTo(-1));
        Assert.That(follower.Waypoints.Count, Is.EqualTo(1));
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(10f, 3f, 0f)));
    }

    [Test]
    public void InvalidRallyPointsAreSkippedWithoutBlockingValidOnes()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        follower.InitializeFlying(core.transform, core.Position, 5f, 2f, core, new[]
        {
            new Vector3(float.NaN, 0f, 0f),
            new Vector3(3f, 0f, 0f),
            new Vector3(float.PositiveInfinity, 0f, 0f)
        });

        Assert.That(follower.RallyPointCount, Is.EqualTo(1));
        Assert.That(follower.IsTravellingToRallyPoint, Is.True);
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(3f, 2f, 0f)));
    }

    [Test]
    public void AllInvalidRallyPointsFallBackToDirectFlight()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        follower.InitializeFlying(core.transform, core.Position, 5f, 2f, core, new[]
        {
            new Vector3(float.NaN, 0f, 0f),
            new Vector3(0f, float.NegativeInfinity, 0f)
        });

        Assert.That(follower.RallyPointCount, Is.Zero);
        Assert.That(follower.IsTravellingToRallyPoint, Is.False);
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(10f, 2f, 0f)));
    }

    [Test]
    public void TransformRallyListSkipsNullAndMissingTransforms()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        Transform first = Create("Rally A").transform;
        first.position = new Vector3(2f, 0f, 0f);
        Transform removed = Create("Rally Removed").transform;
        Transform second = Create("Rally B").transform;
        second.position = new Vector3(6f, 0f, 0f);
        UnityEngine.Object.DestroyImmediate(removed.gameObject);

        follower.InitializeFlyingViaWaypoints(core.transform, core.Position, 5f, 2f, core,
            new[] { first, null, removed, second });

        Assert.That(follower.RallyPointCount, Is.EqualTo(2));
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(2f, 2f, 0f)));
    }

    [Test]
    public void PassingTheCoreBeforeRallyPointsDoesNotCompleteOrLetItBeSkipped()
    {
        EnemyCore core = Core(new Vector3(0f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        int arrivals = 0;
        follower.Arrived += _ => arrivals++;
        follower.InitializeFlying(core.transform, core.Position, 5f, 2f, core,
            new[] { new Vector3(4f, 0f, 0f) });

        Tick(follower, 0.2f);

        Assert.That(follower.HasArrived, Is.False, "Being inside the core radius must not skip a rally point.");
        Assert.That(follower.CurrentRallyPointIndex, Is.EqualTo(0));
        Assert.That(arrivals, Is.Zero);

        follower.transform.position = new Vector3(4f, 2f, 0f);
        Tick(follower, 0.2f);
        Assert.That(follower.IsTravellingToRallyPoint, Is.False);
        Assert.That(follower.HasArrived, Is.False);
    }

    [Test]
    public void DuplicateRallyPointsDoNotRestartTheCoreLegOrDoubleRaiseArrival()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        int arrivals = 0;
        follower.Arrived += _ => arrivals++;
        follower.InitializeFlying(core.transform, core.Position, 5f, 2f, core, new[]
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, 0f)
        });

        Tick(follower, 0.2f);

        Assert.That(follower.IsTravellingToRallyPoint, Is.False);
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(10f, 2f, 0f)));
        Assert.That(follower.HasArrived, Is.False);

        Tick(follower, 5f);
        Tick(follower, 1f);
        Assert.That(follower.HasArrived, Is.True);
        Assert.That(arrivals, Is.EqualTo(1));
    }

    [Test]
    public void FlyingWithoutCoreStillUsesRallyPointsThenFallbackDestination()
    {
        MonsterPathFollower follower = Follower(new Vector3(0f, 2f, 0f));
        int arrivals = 0;
        follower.Arrived += _ => arrivals++;
        follower.InitializeFlying(null, new Vector3(10f, 0f, 0f), 5f, 2f, null,
            new[] { new Vector3(4f, 0f, 0f) });

        Assert.That(follower.IsTravellingToRallyPoint, Is.True);
        Tick(follower, 1f);
        Assert.That(follower.transform.position, Is.EqualTo(new Vector3(4f, 2f, 0f)));
        Assert.That(follower.IsTravellingToRallyPoint, Is.False);
        Assert.That(follower.HasArrived, Is.False, "The fallback destination is still a normal leg.");
        Tick(follower, 2f);
        Assert.That(follower.HasArrived, Is.True);
        Assert.That(arrivals, Is.EqualTo(1));
    }

    [Test]
    public void SpawnPointFeedsOrderedRallyPointsToFlyingMonster()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        EnemySpawnPoint spawn = Spawn(new Vector3(0f, 2f, 0f));
        spawn.MonsterType = MonsterType.Flying;
        spawn.Core = core;
        spawn.FlightHeight = 2f;
        Transform first = Create("Spawn rally A").transform;
        first.position = new Vector3(2f, 0f, 0f);
        Transform second = Create("Spawn rally B").transform;
        second.position = new Vector3(5f, 0f, 0f);
        spawn.FlyingRallyPoints = new List<Transform> { first, second };

        EnemyInstance instance = spawn.SpawnEnemy();
        objects.Add(instance.gameObject);
        MonsterPathFollower follower = instance.PathFollower;

        Assert.That(follower, Is.Not.Null);
        Assert.That(follower.IsFlying, Is.True);
        Assert.That(follower.IsTravellingToRallyPoint, Is.True);
        Assert.That(follower.RallyPointCount, Is.EqualTo(2));
        Assert.That(follower.Waypoints[0], Is.EqualTo(new Vector3(2f, 2f, 0f)));
    }

    [Test]
    public void SpawnPointFallsBackToAuthoredRouteBranchThenTargetWaypoint()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        EnemySpawnPoint spawn = Spawn(new Vector3(0f, 2f, 0f));
        spawn.MonsterType = MonsterType.Flying;
        spawn.Core = core;
        spawn.FlightHeight = 2f;
        Transform authoredA = Create("Authored A").transform;
        authoredA.position = new Vector3(3f, 0f, 0f);
        Transform authoredB = Create("Authored B").transform;
        authoredB.position = new Vector3(6f, 0f, 0f);
        spawn.gameObject.AddComponent<AuthoredMonsterRoute>().Configure(new[] { new[] { authoredA, authoredB } });

        EnemyInstance instance = spawn.SpawnEnemy();
        objects.Add(instance.gameObject);
        Assert.That(instance.PathFollower.RallyPointCount, Is.EqualTo(2));
        Assert.That(instance.PathFollower.Waypoints[0], Is.EqualTo(new Vector3(3f, 2f, 0f)));

        UnityEngine.Object.DestroyImmediate(instance.gameObject);
        EnemySpawnPoint legacy = Spawn(new Vector3(0f, 2f, 0f));
        legacy.MonsterType = MonsterType.Flying;
        legacy.Core = core;
        legacy.FlightHeight = 2f;
        legacy.UseTargetWaypoint = true;
        legacy.TargetPosition = new Vector3(4f, 0f, 0f);

        EnemyInstance viaWaypoint = legacy.SpawnEnemy();
        objects.Add(viaWaypoint.gameObject);
        Assert.That(viaWaypoint.PathFollower.RallyPointCount, Is.EqualTo(1));
        Assert.That(viaWaypoint.PathFollower.Waypoints[0], Is.EqualTo(new Vector3(4f, 2f, 0f)));
    }

    [Test]
    public void SpawnPointSkipsNullAndInvalidRallyEntriesThenFliesDirect()
    {
        EnemyCore core = Core(new Vector3(10f, 0f, 0f));
        EnemySpawnPoint spawn = Spawn(new Vector3(0f, 2f, 0f));
        spawn.MonsterType = MonsterType.Flying;
        spawn.Core = core;
        spawn.FlightHeight = 2f;
        spawn.SetFlyingRallyPoints(null, null);
        spawn.FlyingRallyPositions = new List<Vector3> { new Vector3(float.NaN, 0f, 0f) };

        EnemyInstance instance = spawn.SpawnEnemy();
        objects.Add(instance.gameObject);

        Assert.That(instance.PathFollower.RallyPointCount, Is.Zero);
        Assert.That(instance.PathFollower.IsTravellingToRallyPoint, Is.False);
        Assert.That(instance.PathFollower.Waypoints[0], Is.EqualTo(new Vector3(10f, 2f, 0f)));
    }

    private MonsterPathFollower Follower(Vector3 position)
    {
        GameObject go = Create("Flying follower");
        go.transform.position = position;
        return go.AddComponent<MonsterPathFollower>();
    }

    private EnemyCore Core(Vector3 position)
    {
        GameObject go = Create("Core");
        go.transform.position = position;
        EnemyCore core = go.AddComponent<EnemyCore>();
        Invoke(core, "Awake");
        return core;
    }

    private EnemySpawnPoint Spawn(Vector3 position)
    {
        GameObject go = Create("Flying spawn");
        go.transform.position = position;
        EnemySpawnPoint spawn = go.AddComponent<EnemySpawnPoint>();
        var serialized = new UnityEditor.SerializedObject(spawn);
        serialized.FindProperty("spawningEnabled").boolValue = false;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return spawn;
    }

    private GameObject Create(string name)
    {
        var go = new GameObject(name);
        objects.Add(go);
        return go;
    }

    private static void Tick(MonsterPathFollower follower, float deltaTime)
    {
        Assert.That(TickMethod, Is.Not.Null);
        TickMethod.Invoke(follower, new object[] { deltaTime });
    }

    private static void Invoke(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(method, Is.Not.Null, $"Missing method {methodName}");
        method.Invoke(target, null);
    }
}
#endif
