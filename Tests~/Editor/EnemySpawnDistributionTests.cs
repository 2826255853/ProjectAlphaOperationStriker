#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class EnemySpawnDistributionTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private MonsterPathGrid grid;

    [SetUp]
    public void SetUp()
    {
        grid = Create("Spawn grid", Vector3.zero).AddComponent<MonsterPathGrid>();
        for (int z = 0; z <= 4; z++)
        for (int x = 1; x <= 7; x++)
            grid.SetOpen(new Vector2Int(x, z), true);
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = objects.Count - 1; i >= 0; i--)
            if (objects[i] != null) Object.DestroyImmediate(objects[i]);
        objects.Clear();
    }

    [Test]
    public void WaveSpawnSamplesStayOnOpenCellsInsideTheOrientedArea()
    {
        Vector3 origin = new Vector3(4.5f, 0.08f, 2.5f);
        EnemySpawnPoint.BuildGroundSpawnDistribution(grid, origin, Vector3.forward,
            new Vector2(6f, 4f), 3f, 9, 12345,
            out Vector3[] positions, out float[] offsets);

        Assert.That(positions.Length, Is.EqualTo(9));
        Assert.That(new HashSet<Vector3>(positions).Count, Is.EqualTo(9));
        Assert.That(new HashSet<float>(offsets).Count, Is.EqualTo(5));
        for (int i = 0; i < positions.Length; i++)
        {
            Assert.That(grid.TryWorldToCell(positions[i], out Vector2Int cell), Is.True);
            Assert.That(grid.IsOpen(cell), Is.True);
            Assert.That(positions[i].y, Is.EqualTo(origin.y));
            Assert.That(Mathf.Abs(positions[i].x - origin.x - offsets[i]), Is.LessThanOrEqualTo(0.6f));
            Assert.That(Mathf.Abs(positions[i].z - origin.z), Is.LessThanOrEqualTo(2f));
        }
    }

    [Test]
    public void LaneAssignmentsAreDeterministicAndBalanced()
    {
        float[] first = EnemySpawnPoint.BuildBalancedLaneOffsets(9, 3f, 9876);
        float[] repeated = EnemySpawnPoint.BuildBalancedLaneOffsets(9, 3f, 9876);
        Assert.That(first, Is.EqualTo(repeated));

        var counts = new Dictionary<float, int>();
        foreach (float offset in first)
            counts[offset] = counts.TryGetValue(offset, out int count) ? count + 1 : 1;

        Assert.That(counts.Count, Is.EqualTo(5));
        Assert.That(Mathf.Max(counts.Values.ToArray()) - Mathf.Min(counts.Values.ToArray()), Is.LessThanOrEqualTo(1));
    }

    [Test]
    public void MissingWalkableSpawnCellsFallBackToTheEntrance()
    {
        var blocked = Create("Blocked grid", new Vector3(30f, 0f, 30f)).AddComponent<MonsterPathGrid>();
        EnemySpawnPoint.BuildGroundSpawnDistribution(blocked, new Vector3(31.5f, 0.08f, 31.5f),
            Vector3.forward, new Vector2(6f, 4f), 3f, 3, 42,
            out Vector3[] positions, out float[] offsets);

        Assert.That(positions, Is.All.EqualTo(new Vector3(31.5f, 0.08f, 31.5f)));
        Assert.That(offsets, Is.All.EqualTo(0f));
    }

    [Test]
    public void ActualNineEnemyWaveUsesBalancedLanesAndCoversRoadsideTrapLines()
    {
        MonsterPathGrid waveGrid = Create("Wave grid", new Vector3(-8f, 0f, -2f)).AddComponent<MonsterPathGrid>();
        SetField(waveGrid, "rows", 32);
        waveGrid.EnsureCellData();
        for (int z = 0; z < waveGrid.Rows; z++)
        for (int x = 0; x < waveGrid.Columns; x++)
            waveGrid.SetOpen(new Vector2Int(x, z), true);

        GameObject spawnObject = Create("Wave entrance", Vector3.zero);
        EnemySpawnPoint spawn = spawnObject.AddComponent<EnemySpawnPoint>();
        GameObject enemyPrefab = Create("Ground enemy prefab", Vector3.zero);
        GameObject spawnedEnemies = Create("Spawned wave", Vector3.zero);
        spawn.PathGrid = waveGrid;
        spawn.EnemyPrefab = enemyPrefab;
        spawn.GroundSpawnAreaSize = new Vector2(6f, 4f);
        spawn.GroundRouteLateralSpread = 3f;
        SetField(spawn, "enemyParent", spawnedEnemies.transform);
        SetField(spawn, "waveSpawnSettings", new List<EnemySpawnPoint.WaveSpawnSettings>
        {
            new EnemySpawnPoint.WaveSpawnSettings
            {
                enabled = true,
                enemyCount = 9,
                enemyPrefab = enemyPrefab,
                monsterType = MonsterType.Ground
            }
        });

        Transform routeStart = Create("Wave route start", Vector3.zero).transform;
        Transform routeEnd = Create("Wave route end", new Vector3(0f, 0f, 24f)).transform;
        spawnObject.AddComponent<AuthoredMonsterRoute>().Configure(new[] { new[] { routeStart, routeEnd } });
        MethodInfo createEnemy = typeof(EnemySpawnPoint).GetMethod("CreateEnemy", BindingFlags.Instance | BindingFlags.NonPublic);
        var instances = new List<EnemyInstance>();
        for (int index = 1; index <= 9; index++)
        {
            var instance = (EnemyInstance)createEnemy.Invoke(spawn, new object[] { 1, index, 0, null, null });
            instances.Add(instance);
        }

        Assert.That(instances.Count, Is.EqualTo(9));
        Assert.That(new HashSet<Vector3>(instances.Select(instance => instance.transform.position)).Count, Is.EqualTo(9));
        Assert.That(instances.All(instance => waveGrid.TryWorldToCell(instance.transform.position, out Vector2Int cell)
            && waveGrid.IsOpen(cell)), Is.True);
        var laneCounts = instances.GroupBy(instance => Mathf.Round(instance.PathFollower.Waypoints[1].x * 2f) * 0.5f)
            .ToDictionary(group => group.Key, group => group.Count());
        Assert.That(laneCounts.Count, Is.EqualTo(5));
        Assert.That(laneCounts.Values.Max() - laneCounts.Values.Min(), Is.LessThanOrEqualTo(1));

        foreach (float trapX in new[] { -3f, 0f, 3f })
        {
            Vector3 trapLinePoint = new Vector3(trapX, 0f, 10f);
            float nearestRouteDistance = instances.Min(instance =>
                DistanceToRoute(instance.PathFollower.Waypoints, trapLinePoint));
            Assert.That(nearestRouteDistance, Is.LessThanOrEqualTo(0.75f),
                $"Trap line x={trapX} should have monsters passing within close attack range. Nearest route distance was {nearestRouteDistance:F2} m.");
        }
    }

    private GameObject Create(string name, Vector3 position)
    {
        var obj = new GameObject(name);
        obj.transform.position = position;
        objects.Add(obj);
        return obj;
    }

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static float DistanceToRoute(IReadOnlyList<Vector3> route, Vector3 target)
    {
        float nearest = float.PositiveInfinity;
        Vector2 targetPoint = new Vector2(target.x, target.z);
        for (int i = 1; i < route.Count; i++)
        {
            Vector2 start = new Vector2(route[i - 1].x, route[i - 1].z);
            Vector2 segment = new Vector2(route[i].x - route[i - 1].x, route[i].z - route[i - 1].z);
            float t = segment.sqrMagnitude > 0f
                ? Mathf.Clamp01(Vector2.Dot(targetPoint - start, segment) / segment.sqrMagnitude)
                : 0f;
            nearest = Mathf.Min(nearest, Vector2.Distance(targetPoint, start + segment * t));
        }
        return nearest;
    }
}
#endif
