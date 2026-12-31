#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Covers the front airborne lane approach: monsters from the two front flying entrances
/// must fly parallel to the matching ground cargo road, stay on their own side until they
/// are above the factory shell, and only then turn onto the shared core axis.
/// </summary>
public sealed class FlyingLaneApproachTests
{
    private static readonly Vector3 CorePosition = new Vector3(0f, 8.7f, -18f);
    private static readonly Vector3 FrontLeftSpawn = new Vector3(-36f, 16f, -130f);
    private static readonly Vector3 FrontRightSpawn = new Vector3(36f, 16f, -130f);
    private const float FlightHeight = 7.3f;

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
    public void FrontLeftAndRightRoutesMirrorAndStayOnTheirOwnSide()
    {
        var left = new List<Vector3>();
        var right = new List<Vector3>();
        Assert.That(FlyingLaneApproach.TryBuildRoute(FrontLeftSpawn, CorePosition, left), Is.True);
        Assert.That(FlyingLaneApproach.TryBuildRoute(FrontRightSpawn, CorePosition, right), Is.True);
        Assert.That(left.Count, Is.GreaterThan(4));
        Assert.That(left.Count, Is.EqualTo(right.Count));

        for (int i = 0; i < left.Count; i++)
        {
            // Base altitude equals the core y: the whole flight stays level with the core leg.
            Assert.That(left[i].y, Is.EqualTo(CorePosition.y).Within(1e-4f));
            Assert.That(right[i].y, Is.EqualTo(CorePosition.y).Within(1e-4f));
            // Never cross the core axis before the final approach marker.
            Assert.That(left[i].x, Is.LessThan(0f));
            Assert.That(right[i].x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(left[i].x), Is.EqualTo(Mathf.Abs(right[i].x)).Within(1e-4f), $"Mirror x at {i}");
            Assert.That(left[i].z, Is.EqualTo(right[i].z).Within(1e-4f), $"Mirror z at {i}");
        }

        // First leg is straight ahead: parallel to the cargo roads, x unchanged.
        Assert.That(left[0].x, Is.EqualTo(FrontLeftSpawn.x).Within(1e-4f));
        Assert.That(left[0].z, Is.GreaterThan(FrontLeftSpawn.z));
        // z advances towards the core on every waypoint (no backtracking).
        float previousZ = FrontLeftSpawn.z;
        for (int i = 0; i < left.Count; i++)
        {
            Assert.That(left[i].z, Is.GreaterThanOrEqualTo(previousZ - 1e-4f));
            previousZ = left[i].z;
        }
        // The turn towards the core only happens above the factory shell, and the route ends
        // on the shared ground-road approach axis.
        Assert.That(left[left.Count - 1].z, Is.EqualTo(FlyingLaneApproach.CoreAxisZ).Within(1e-4f));
        bool pastFactory = false;
        for (int i = 0; i < left.Count; i++)
        {
            if (left[i].z > FlyingLaneApproach.FactoryFrontZ) pastFactory = true;
            else Assert.That(pastFactory, Is.False, "No waypoint may approach the core before the factory shell.");
            if (i > 0 && pastFactory && left[i].x > left[i - 1].x)
                Assert.That(left[i - 1].z, Is.GreaterThan(FlyingLaneApproach.FactoryFrontZ),
                    "Lateral move towards the core axis must start above the factory shell.");
        }
    }

    [Test]
    public void RearAndInnerEntrancesDoNotQualify()
    {
        var results = new List<Vector3>();
        Assert.That(FlyingLaneApproach.TryBuildRoute(new Vector3(-49.5f, 16f, 136f), CorePosition, results), Is.False);
        Assert.That(results, Is.Empty, "Rear entrances keep the straight flight.");
        Assert.That(FlyingLaneApproach.TryBuildRoute(new Vector3(-20f, 16f, -60f), CorePosition, results), Is.False);
        Assert.That(results, Is.Empty, "Entrances already inside the cargo lane keep the straight flight.");
        Assert.That(FlyingLaneApproach.TryBuildRoute(FrontLeftSpawn, CorePosition, results), Is.True);
    }

    [Test]
    public void FrontFlyingSpawnFollowsTheLaneAndRearSpawnStaysDirect()
    {
        EnemyCore core = Core(CorePosition);
        EnemySpawnPoint front = FlyingSpawn(FrontLeftSpawn);
        front.Core = core;
        front.FlightHeight = FlightHeight;

        EnemyInstance frontInstance = front.SpawnEnemy();
        objects.Add(frontInstance.gameObject);
        MonsterPathFollower follower = frontInstance.PathFollower;

        Assert.That(follower.IsFlying, Is.True);
        Assert.That(follower.IsTravellingToRallyPoint, Is.True);
        var expected = new List<Vector3>();
        Assert.That(FlyingLaneApproach.TryBuildRoute(FrontLeftSpawn, CorePosition, expected), Is.True);
        Assert.That(follower.RallyPointCount, Is.EqualTo(expected.Count));
        Assert.That(follower.Waypoints[0], Is.EqualTo(expected[0] + Vector3.up * FlightHeight));

        UnityEngine.Object.DestroyImmediate(frontInstance.gameObject);
        EnemySpawnPoint rear = FlyingSpawn(new Vector3(-49.5f, 16f, 136f));
        rear.Core = core;
        rear.FlightHeight = FlightHeight;
        EnemyInstance rearInstance = rear.SpawnEnemy();
        objects.Add(rearInstance.gameObject);
        Assert.That(rearInstance.PathFollower.RallyPointCount, Is.Zero);
        Assert.That(rearInstance.PathFollower.IsTravellingToRallyPoint, Is.False);
        Assert.That(rearInstance.PathFollower.Waypoints[0],
            Is.EqualTo(CorePosition + Vector3.up * FlightHeight));
    }

    [Test]
    public void FollowerFliesLeftLaneWithoutCrossingTheCoreAxis()
    {
        EnemyCore core = Core(CorePosition);
        var lane = new List<Vector3>();
        Assert.That(FlyingLaneApproach.TryBuildRoute(FrontLeftSpawn, CorePosition, lane), Is.True);
        MonsterPathFollower follower = Follower(FrontLeftSpawn);
        int arrivals = 0;
        follower.Arrived += _ => arrivals++;
        follower.InitializeFlying(core.transform, core.Position, 10f, FlightHeight, core, lane);

        float previousZ = follower.transform.position.z;
        int steps = 0;
        while (!follower.HasArrived && steps < 600)
        {
            Tick(follower, 0.1f);
            steps++;
            Vector3 position = follower.transform.position;
            Assert.That(position.y, Is.EqualTo(CorePosition.y + FlightHeight).Within(0.05f),
                "The flight must hold the cruising altitude on every leg.");
            Assert.That(position.x, Is.LessThanOrEqualTo(0.001f), "The left stream must never cross the core axis.");
            Assert.That(position.z, Is.GreaterThanOrEqualTo(previousZ - 0.05f), "The flight must keep advancing towards the core.");
            previousZ = position.z;
        }
        Assert.That(follower.HasArrived, Is.True, $"Flight did not arrive within {steps} steps.");
        Assert.That(arrivals, Is.EqualTo(1));
        Assert.That(steps, Is.LessThan(600));
    }

    private MonsterPathFollower Follower(Vector3 position)
    {
        GameObject go = Create("Lane follower");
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

    private EnemySpawnPoint FlyingSpawn(Vector3 position)
    {
        GameObject go = Create("Flying spawn");
        go.transform.position = position;
        EnemySpawnPoint spawn = go.AddComponent<EnemySpawnPoint>();
        var serialized = new UnityEditor.SerializedObject(spawn);
        serialized.FindProperty("spawningEnabled").boolValue = false;
        serialized.FindProperty("flyingEntrance").boolValue = true;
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
