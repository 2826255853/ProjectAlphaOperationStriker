#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;

public sealed class UnifiedGridPermissionTests
{
    private readonly List<GameObject> objects = new List<GameObject>();
    private readonly List<ScriptableObject> assets = new List<ScriptableObject>();

    [TearDown]
    public void TearDown()
    {
        for (int i = objects.Count - 1; i >= 0; i--)
            if (objects[i] != null) Object.DestroyImmediate(objects[i]);
        objects.Clear();
        for (int i = assets.Count - 1; i >= 0; i--)
            if (assets[i] != null) Object.DestroyImmediate(assets[i]);
        assets.Clear();
    }

    [Test]
    public void CellPermissionsAreIndependentAndCanChangeIndividually()
    {
        MonsterPathGrid grid = CreateGrid();
        Vector2Int cell = new Vector2Int(2, 3);

        grid.SetPermission(cell, GridPermission.MonsterTravel, true);
        grid.SetPermission(cell, GridPermission.TrapPlacement, false);
        Assert.That(grid.Allows(cell, GridPermission.MonsterTravel), Is.True);
        Assert.That(grid.Allows(cell, GridPermission.TrapPlacement), Is.False);

        grid.SetPermission(cell, GridPermission.TrapPlacement, true);
        Assert.That(grid.Allows(cell, GridPermission.MonsterTravel), Is.True,
            "Enabling trap placement must not clear monster traversal.");
        Assert.That(grid.Allows(cell, GridPermission.TrapPlacement), Is.True);

        grid.SetPermission(cell, GridPermission.MonsterTravel, false);
        Assert.That(grid.Allows(cell, GridPermission.MonsterTravel), Is.False);
        Assert.That(grid.Allows(cell, GridPermission.TrapPlacement), Is.True,
            "Disabling monster traversal must not clear trap placement.");
    }

    [Test]
    public void PathSearchCannotCrossTrapOnlyCells()
    {
        MonsterPathGrid grid = CreateGrid();
        var route = new List<Vector3>();
        Vector2Int start = new Vector2Int(0, 0);
        Vector2Int middle = new Vector2Int(1, 0);
        Vector2Int goal = new Vector2Int(3, 0);
        Vector2Int reachableButNotGoal = new Vector2Int(1, 1);
        grid.SetPermission(start, GridPermission.MonsterTravel, true);
        grid.SetPermission(middle, GridPermission.TrapPlacement, true);
        grid.SetPermission(goal, GridPermission.MonsterTravel, true);
        grid.SetPermission(new Vector2Int(0, 1), GridPermission.MonsterTravel, true);
        grid.SetPermission(reachableButNotGoal, GridPermission.MonsterTravel, true);

        bool found = grid.TryFindPath(grid.CellToWorld(start), grid.CellToWorld(goal), Vector3.right,
            route, out bool reachedTarget);

        Assert.That(found, Is.True, "The pathfinder should retain its closest-reachable-cell fallback.");
        Assert.That(reachedTarget, Is.False);
        for (int i = 0; i < route.Count; i++)
        {
            Assert.That(grid.TryWorldToCell(route[i], out Vector2Int pathCell), Is.True);
            Assert.That(grid.Allows(pathCell, GridPermission.MonsterTravel), Is.True,
                $"Path point {i} crossed a cell closed to monsters.");
        }

        grid.SetPermission(middle, GridPermission.MonsterTravel, true);
        Assert.That(grid.TryFindPath(grid.CellToWorld(start), grid.CellToWorld(goal), Vector3.right,
            route, out reachedTarget), Is.True);
        Assert.That(reachedTarget, Is.True);
    }

    [Test]
    public void PermissionChangesInvalidateAnyCachedPathResult()
    {
        MonsterPathGrid grid = CreateGrid();
        var route = new List<Vector3>();
        Vector2Int start = new Vector2Int(0, 0);
        Vector2Int middle = new Vector2Int(1, 0);
        Vector2Int goal = new Vector2Int(2, 0);
        grid.SetPermission(start, GridPermission.MonsterTravel, true);
        grid.SetPermission(middle, GridPermission.MonsterTravel, true);
        grid.SetPermission(middle, GridPermission.TrapPlacement, true);
        grid.SetPermission(goal, GridPermission.MonsterTravel, true);
        Assert.That(grid.TryFindPath(grid.CellToWorld(start), grid.CellToWorld(goal), Vector3.right,
            route, out bool reachedTarget), Is.True);
        Assert.That(reachedTarget, Is.True);

        grid.SetPermission(middle, GridPermission.MonsterTravel, false);
        Assert.That(grid.TryFindPath(grid.CellToWorld(start), grid.CellToWorld(goal), Vector3.right,
            route, out reachedTarget), Is.True);
        Assert.That(reachedTarget, Is.False,
            "A route computed before a permission edit must not be reused after the grid changes.");
    }

    [Test]
    public void TrapCanBePlacedOnCellClosedToMonsters()
    {
        GameObject root = new GameObject("Unified placement test");
        objects.Add(root);
        MonsterPathGrid pathGrid = root.AddComponent<MonsterPathGrid>();
        TrapPlacementGrid trapGrid = root.AddComponent<TrapPlacementGrid>();
        trapGrid.PathGridOverride = pathGrid;
        trapGrid.ConfigureLayout(pathGrid.Columns, pathGrid.Rows, pathGrid.CellSize, 0f,
            new bool[pathGrid.Columns * pathGrid.Rows], TrapPlacementGrid.SurfaceKind.Ground);
        Vector2Int cell = new Vector2Int(4, 4);
        trapGrid.SetPermission(cell, GridPermission.TrapPlacement, true);
        TrapDefinition definition = ScriptableObject.CreateInstance<TrapDefinition>();
        assets.Add(definition);

        Assert.That(pathGrid.Allows(cell, GridPermission.MonsterTravel), Is.False);
        Assert.That(trapGrid.Allows(cell, GridPermission.TrapPlacement), Is.True);
        Assert.That(trapGrid.CanPlaceTrap(cell, definition, out string failure), Is.True, failure);
    }

    [Test]
    public void RepeatedPathQueriesKeepReturningValidRoutes()
    {
        MonsterPathGrid grid = CreateGrid();
        for (int y = 0; y < grid.Rows; y++)
        for (int x = 0; x < grid.Columns; x++)
            grid.SetPermission(new Vector2Int(x, y), GridPermission.MonsterTravel, true);

        Vector3 start = grid.CellToWorld(new Vector2Int(0, 0));
        Vector3 goal = grid.CellToWorld(new Vector2Int(grid.Columns - 1, grid.Rows - 1));
        var route = new List<Vector3>(grid.Columns * grid.Rows);
        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
        {
            Assert.That(grid.TryFindPath(start, goal, Vector3.forward, route, out bool reachedTarget), Is.True);
            Assert.That(reachedTarget, Is.True);
        }
        stopwatch.Stop();
        TestContext.Progress.WriteLine($"100 path queries: {stopwatch.Elapsed.TotalMilliseconds:F2} ms");
    }

    private MonsterPathGrid CreateGrid()
    {
        GameObject root = new GameObject("Unified grid test");
        objects.Add(root);
        MonsterPathGrid grid = root.AddComponent<MonsterPathGrid>();
        for (int y = 0; y < grid.Rows; y++)
        for (int x = 0; x < grid.Columns; x++)
        {
            Vector2Int cell = new Vector2Int(x, y);
            grid.SetPermission(cell, GridPermission.MonsterTravel, false);
            grid.SetPermission(cell, GridPermission.TrapPlacement, false);
        }
        return grid;
    }
}
#endif
