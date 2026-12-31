using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string RoadGroup = "Facility Ground Interception";
    private const string UpperRoadName = "Ground Road Upper";
    private const float InteriorMainRoadHalfWidth = 8f;
    private const float InteriorParallelRoadHalfWidth = 4f;
    private const float InteriorParallelRoadCenterX = 24f;
    private static readonly string[] FrontInteriorDefensePadIds = { "ground-defense--1--25", "ground-defense-1--25" };
    private static string RoadOutput => Path.Combine(OutputDirectory, "ground-road-traps");

    private static bool InsideFrontRoadWidth(float x) => Mathf.Abs(x) < InteriorMainRoadHalfWidth ||
        Mathf.Abs(Mathf.Abs(x) - InteriorParallelRoadCenterX) < InteriorParallelRoadHalfWidth;

    private static IEnumerable<string> InteriorGroundRoadObjects()
    {
        foreach (string side in new[] { "left", "right" })
        for (int i = 2; i <= 6; i++)
            yield return $"route-cargo-route-{side}-{i}";

        // The front frame columns stand just outside the inside edge of each road.
        yield return "frame-column--18--25";
        yield return "frame-column-18--25";

        foreach (string id in FrontDoorGeometryIds()) yield return id;

        foreach (string id in new[]
                 {
                     "lane-edge-middle--1--35", "lane-edge-middle-1--35",
                     "lane-edge-middle--1--29", "lane-edge-middle-1--29",
                     "exterior-lane-left--1", "exterior-lane-left-1",
                     "exterior-lane-middle--1", "exterior-lane-middle-1",
                     "exterior-lane-right--1", "exterior-lane-right-1",
                     "ground-defense--1--25", "ground-defense--1--25-edge-0", "ground-defense--1--25-edge-1",
                     "ground-defense--1--25-edge-2", "ground-defense--1--25-edge-3",
                     "ground-defense-1--25", "ground-defense-1--25-edge-0", "ground-defense-1--25-edge-1",
                     "ground-defense-1--25-edge-2", "ground-defense-1--25-edge-3"
                 })
            yield return id;
    }

    private static IEnumerable<string> UpperGroundRoadObjects()
    {
        foreach (int side in new[] { -1, 1 })
        {
            yield return $"corridor-inner-{side}";
            yield return $"upper-route-stop-{side}";
            yield return $"turn-rear-guard-{side}";
            yield return $"turn-rear-guard-outer-{side}";
        }
        foreach (string side in new[] { "left", "right" })
        {
            yield return $"rear-freight-{side}-landing";
            yield return $"rear-freight-{side}-outer-rail";
        }
    }

    [MenuItem("MapForge/Update Facility Ground Interception Roads")]
    public static void UpdateGroundRoads() => UpdateGroundRoads(rebuildSideApproaches: true);

    [MenuItem("MapForge/Update Facility Interior Ground Roads")]
    public static void UpdateInteriorGroundRoads() => UpdateGroundRoads(rebuildSideApproaches: false);

    [MenuItem("MapForge/Update Facility Upper Ground Roads")]
    public static void UpdateUpperGroundRoads()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var backup = Directory.CreateDirectory(Path.Combine(RoadOutput, "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")));
        foreach (string path in new[] { ScenePath, ScenePath + ".meta" })
            File.Copy(path, Path.Combine(backup.FullName, Path.GetFileName(path)));
        var objects = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath)).objects.ToDictionary(node => node.id);
        foreach (string id in UpperGroundRoadObjects())
        {
            var node = source[id];
            var item = objects[id].transform;
            float[] position = node.transform.position, scale = node.transform.scale;
            item.localPosition = new Vector3(position[0], position[1], position[2]);
            item.localScale = new Vector3(scale[0], scale[1], scale[2]);
        }
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        ConfigureUpperGroundRoad(world, lanes, world.transform.Find(RoadGroup));
        ValidateFacilityGameplay(world);
        RebindApprovedAfterThunder(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save facility upper roads.");
        ValidateSavedScene();
    }

    private static void UpdateGroundRoads(bool rebuildSideApproaches)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        var backup = Directory.CreateDirectory(Path.Combine(RoadOutput, "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")));
        foreach (string path in new[] { ScenePath, ScenePath + ".meta" })
            File.Copy(path, Path.Combine(backup.FullName, Path.GetFileName(path)));
        var objects = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath)).objects.ToDictionary(node => node.id);
        foreach (string id in InteriorGroundRoadObjects())
        {
            float[] position = source[id].transform.position, scale = source[id].transform.scale;
            objects[id].transform.localPosition = new Vector3(position[0], position[1], position[2]);
            objects[id].transform.localScale = new Vector3(scale[0], scale[1], scale[2]);
        }
        if (rebuildSideApproaches)
        {
            foreach (var node in source.Values.Where(IsFacilitySideRoadSourceObject))
            {
                var item = objects[node.id].transform;
                float[] position = node.transform.position, scale = node.transform.scale;
                item.localPosition = new Vector3(position[0], position[1], position[2]);
                item.localScale = new Vector3(scale[0], scale[1], scale[2]);
            }
            CreateFacilitySideLaneBarriers(world.transform);
        }
        Physics.SyncTransforms();
        var expanded = CreateFacilityLaneGrid(lanes.transform.parent, objects);
        EditorUtility.CopySerialized(expanded, lanes);
        lanes.transform.position = expanded.transform.position;
        UnityEngine.Object.DestroyImmediate(expanded.gameObject);
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>().ToDictionary(grid => grid.name);
        // Rebuild the relocated front pads before subtracting dedicated pad cells from the road.
        foreach (string id in FrontInteriorDefensePadIds)
            CreateFacilityDefenseGrid(lanes.transform.parent, lanes, objects[id], grids["TrapPlacementGrid_" + id]);
        if (rebuildSideApproaches)
        {
            foreach (var pad in objects.Values.Where(item => item.objectId.StartsWith(WingDefensePrefix, StringComparison.Ordinal) &&
                         item.tags.Contains("defense-reservation")))
                CreateFacilityDefenseGrid(lanes.transform.parent, lanes, pad, grids["TrapPlacementGrid_" + pad.objectId]);
        }
        ConfigureGroundRoads(world, lanes);
        ValidateFacilityGameplay(world);
        ValidateCargoRoutes();
        ValidateExterior();
        RebindApprovedAfterThunder(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save facility roads.");
        AssetDatabase.SaveAssets();
        ValidateSavedScene();
    }

    private static Bounds InteriorGroundRoadBounds(Dictionary<string, MapForgeObjectProperties> markers)
    {
        Bounds slab = markers["ground-slab"].GetComponentInChildren<Renderer>().bounds;
        var bounds = new Bounds();
        bounds.SetMinMax(new Vector3(slab.min.x, -.05f, markers["front-wall-0"].transform.position.z),
            new Vector3(slab.max.x, .05f, markers["route-cargo-freight-main-0"].transform.position.z));
        return bounds;
    }

    // Indices use the combat grid so shared segments have exactly one owner per elevation.
    private static Dictionary<EnemySpawnPoint, Dictionary<Vector2Int, float>> FlatCorridors(
        GameObject world, MonsterPathGrid lanes, Bounds interior)
    {
        var result = new Dictionary<EnemySpawnPoint, Dictionary<Vector2Int, float>>();
        foreach (var spawn in world.GetComponentsInChildren<EnemySpawnPoint>().Where(s => !s.IsFlyingEntrance))
        {
            var cells = new Dictionary<Vector2Int, float>();
            result.Add(spawn, cells);
            var route = spawn.GetComponent<AuthoredMonsterRoute>();
            string id = spawn.GetComponent<MapForgeObjectProperties>().objectId;
            bool sideLane = id == PumpSpawnId || id == WorkshopSpawnId;
            foreach (var branch in route.Routes)
            for (int i = 1; i < branch.points.Length; i++)
            {
                Vector3 a = branch.points[i-1].position, b = branch.points[i].position;
                if (a.y > .05f || Mathf.Abs(a.y - b.y) > .01f) continue;
                float midZ = (a.z + b.z) * .5f;
                bool tunnelApproach = IsFrontTunnelEntrance(id) && midZ < FrontTunnelRampTop;
                if (tunnelApproach && midZ > FrontTunnelRampFoot) continue;
                Vector3 step = b - a;
                if (step.sqrMagnitude < .01f) continue;
                bool parallelFrontRoad = Mathf.Abs(step.x) < .01f && Mathf.Abs(a.x) >= 12f && Mathf.Abs(b.x) >= 12f
                    && Mathf.Sign(a.x) == Mathf.Sign(b.x);
                bool exteriorSideRoad = sideLane && !interior.Contains((a + b) * .5f);
                bool horizontalInteriorRoad = Mathf.Abs(step.z) < .01f && interior.Contains((a + b) * .5f);
                float width = exteriorSideRoad || horizontalInteriorRoad ? SideLaneHalfWidth : parallelFrontRoad
                    ? InteriorParallelRoadHalfWidth : InteriorMainRoadHalfWidth;
                Vector3 padding = new Vector3(width, 0f, width);
                Vector3 lower = Vector3.Min(a, b) - padding;
                Vector3 upper = Vector3.Max(a, b) + padding;
                lanes.TryWorldToCell(lower, out var min);
                lanes.TryWorldToCell(upper, out var max);
                for (int y = min.y; y <= max.y; y++)
                for (int x = min.x; x <= max.x; x++)
                {
                    var cell = new Vector2Int(x,y);
                    Vector3 point = lanes.CellToWorld(cell);
                    point.y = a.y;
                    if (interior.Contains(point) && IsAxisAligned(a, b))
                    {
                        // Rectangular joins keep the outside of each indoor bend square.
                        if (point.x <= lower.x || point.x >= upper.x || point.z <= lower.z || point.z >= upper.z)
                            continue;
                    }
                    else if (sideLane && IsAxisAligned(a, b) && Mathf.Min(Mathf.Abs(a.x), Mathf.Abs(b.x)) >= 36f)
                    {
                        if (!InsideSideLaneSegment(point, a, b)) continue;
                    }
                    else
                    {
                        Vector3 delta = point - a;
                        delta.y = 0;
                        float t = Vector3.Dot(delta, step) / step.sqrMagnitude;
                        if (t < 0 || t > 1 || (delta - t * step).sqrMagnitude > width * width) continue;
                    }
                    if (!lanes.IsInside(cell)) throw new InvalidOperationException("Route outside combat lattice: " + id);
                    cells[cell] = tunnelApproach ? FrontTunnelFloor : Mathf.RoundToInt(a.y);
                }
            }
        }
        return result;
    }

    private static bool SupportedRoad(Vector3 point)
    {
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            var start = point + new Vector3(.48f*x,.28f,.48f*z);
            if (!Physics.Raycast(start, Vector3.down, out var hit, .35f, ~0, QueryTriggerInteraction.Ignore)
                || hit.normal.y < .999f || Mathf.Abs(hit.point.y - point.y) > .03f) return false;
        }
        return !Physics.CheckBox(point + Vector3.up * 1.04f, new Vector3(.48f,.99f,.48f),
            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }

    // World-space edges of the mirrored trap rectangles. Coordinates are metres
    // on the main hall floor; door frames, pad edges and the ramp lip stay clear.
    private static bool InsideInteriorTrapLayout(Vector3 point)
    {
        float x = Mathf.Abs(point.x);
        float z = point.z;
        bool mainRoad = x < InteriorMainRoadHalfWidth && z >= -28f && z < -1f;
        bool frontBranches = x >= InteriorParallelRoadCenterX - InteriorParallelRoadHalfWidth &&
            x < InteriorParallelRoadCenterX + InteriorParallelRoadHalfWidth && z >= -29f && z < -21f;
        bool crossroad = x < 35f && z >= SideLaneZ - SideLaneHalfWidth && z < SideLaneZ + SideLaneHalfWidth;
        return mainRoad || frontBranches || crossroad;
    }

    private static void ConfigureGroundRoads(GameObject world, MonsterPathGrid lanes)
    {
        Physics.SyncTransforms();
        Transform root = world.transform.Find(RoadGroup);
        if (root == null)
        {
            root = new GameObject(RoadGroup).transform;
            root.SetParent(world.transform, false);
        }
        var existingGrids = root.GetComponentsInChildren<TrapPlacementGrid>()
            .Where(grid => grid.name != UpperRoadName).ToDictionary(grid => grid.name);
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        Bounds interior = InteriorGroundRoadBounds(markers);
        var corridors = FlatCorridors(world, lanes, interior);
        var spawns = corridors.Keys.Select(s => s.transform.position).ToArray();
        var thresholds = markers.Values.Where(p => (p.objectId.StartsWith("route-cargo-") &&
            p.objectId.EndsWith("-door") && p.transform.position.y < .1f) ||
            p.objectId == "wing-pump-shutter" || p.objectId == "wing-workshop-shutter")
            .Select(p => p.transform.position).ToArray();
        float frontDoorZ = interior.min.z;
        var pads = world.GetComponentsInChildren<TrapPlacementGrid>().Where(g => g.Surface == TrapPlacementGrid.SurfaceKind.Ground && !g.IsMountedSurface).ToArray();
        foreach (var floor in corridors.Values.SelectMany(v => v).Distinct().GroupBy(kv => kv.Value))
        {
            var mask = new bool[lanes.Columns * lanes.Rows];
            var supported = new HashSet<Vector2Int>();
            foreach (var entry in floor)
            {
                Vector3 point = lanes.CellToWorld(entry.Key);
                point.y = floor.Key;
                if (pads.Any(g => g.TryWorldToCell(point, out var pc) && g.IsOpen(pc))) continue;
                if (SupportedRoad(point)) supported.Add(entry.Key);
            }
            foreach (var cell in supported)
            {
                Vector3 point = lanes.CellToWorld(cell);
                point.y = floor.Key;
                if (interior.Contains(point) &&
                    (!lanes.TryWorldToCell(new Vector3(-point.x, point.y, point.z), out var mirror) || !supported.Contains(mirror)))
                    continue;
                lanes.SetOpen(cell, true);
                if (floor.Key == FrontTunnelFloor && point.z < FrontTunnelRampFoot - FrontTunnelTrapRows) continue;
                if (spawns.Any(p => (point-p).sqrMagnitude < 2.5f*2.5f)) continue;
                bool doorSeam = thresholds.Any(p => Mathf.Abs(point.x - p.x) < 1f && Mathf.Abs(point.z - p.z) <= 4f)
                    || (Mathf.Abs(point.z - frontDoorZ) < 1f && Mathf.Abs(point.x) < 31f);
                if (doorSeam || (interior.Contains(point) && !InsideInteriorTrapLayout(point))) continue;
                lanes.SetPermission(cell, GridPermission.TrapPlacement, true);
                mask[cell.x + cell.y * lanes.Columns] = true;
            }
            string gridName = FormattableString.Invariant($"Ground Road {floor.Key}");
            if (!existingGrids.Remove(gridName, out var grid))
            {
                grid = new GameObject(gridName).AddComponent<TrapPlacementGrid>();
                grid.transform.SetParent(root, false);
            }
            grid.transform.position = TrapGridAuthoring.GroundAnchor(lanes);
            grid.ConfigureLayout(lanes.Columns, lanes.Rows, lanes.CellSize, floor.Key + TrapGridAuthoring.SurfaceOffset,
                mask, TrapPlacementGrid.SurfaceKind.InterceptionRoad);
            grid.PathGridOverride = lanes;
        }
        foreach (var grid in existingGrids.Values)
            UnityEngine.Object.DestroyImmediate(grid.gameObject);
        ConfigureUpperGroundRoad(world, lanes, root);
    }

    private static HashSet<Vector2Int> UpperRoadCells(GameObject world, MonsterPathGrid lanes)
    {
        var cells = new HashSet<Vector2Int>();
        var padding = new Vector3(6f, 0f, 6f);
        foreach (var spawn in world.GetComponentsInChildren<EnemySpawnPoint>().Where(s => !s.IsFlyingEntrance))
        foreach (var branch in spawn.GetComponent<AuthoredMonsterRoute>().Routes)
        for (int i = 1; i < branch.points.Length; i++)
        {
            Vector3 a = branch.points[i - 1].position, b = branch.points[i].position;
            if (Mathf.Abs(a.y - UpperFloorHeight) > .01f || Mathf.Abs(b.y - UpperFloorHeight) > .01f) continue;
            Vector3 lower = Vector3.Min(a, b) - padding, upper = Vector3.Max(a, b) + padding;
            lanes.TryWorldToCell(lower, out var min);
            lanes.TryWorldToCell(upper, out var max);
            for (int z = min.y; z <= max.y; z++)
            for (int x = min.x; x <= max.x; x++)
            {
                var cell = new Vector2Int(x, z);
                Vector3 point = lanes.CellToWorld(cell);
                if (lanes.IsInside(cell) && point.x > lower.x && point.x < upper.x &&
                    point.z > lower.z && point.z < upper.z)
                    cells.Add(cell);
            }
        }
        return cells;
    }

    private static bool[] UpperRoadMask(GameObject world, MonsterPathGrid lanes, HashSet<Vector2Int> cells)
    {
        var pads = world.GetComponentsInChildren<TrapPlacementGrid>().Where(g =>
            !g.IsMountedSurface && !g.IsInterceptionRoad &&
            Mathf.Abs(g.PlacementHeight - UpperFloorHeight) < .1f).ToArray();
        var mask = new bool[lanes.Columns * lanes.Rows];
        foreach (var cell in cells)
        {
            Vector3 point = lanes.CellToWorld(cell);
            point.y = UpperFloorHeight;
            if (pads.Any(g => g.TryWorldToCell(point, out var pc) && g.IsOpen(pc))) continue;
            if (SupportedRoad(point)) mask[cell.x + cell.y * lanes.Columns] = true;
        }
        return mask;
    }

    private static void ConfigureUpperGroundRoad(GameObject world, MonsterPathGrid lanes, Transform root)
    {
        Physics.SyncTransforms();
        var grid = root.Find(UpperRoadName)?.GetComponent<TrapPlacementGrid>();
        if (grid == null)
        {
            grid = new GameObject(UpperRoadName).AddComponent<TrapPlacementGrid>();
            grid.transform.SetParent(root, false);
        }
        var mask = UpperRoadMask(world, lanes, UpperRoadCells(world, lanes));
        grid.transform.position = TrapGridAuthoring.GroundAnchor(lanes);
        grid.ConfigureLayout(lanes.Columns, lanes.Rows, lanes.CellSize, UpperFloorHeight + TrapGridAuthoring.SurfaceOffset,
            mask, TrapPlacementGrid.SurfaceKind.ElevatedInterceptionRoad);
    }

    private static void ValidateUpperGroundRoad(GameObject world, MonsterPathGrid lanes, TrapPlacementGrid grid)
    {
        Physics.SyncTransforms();
        var cells = UpperRoadCells(world, lanes);
        var mask = UpperRoadMask(world, lanes, cells);
        if (grid.PermissionGrid != null || !grid.HasSameOpenCells(mask) ||
            Mathf.Abs(grid.PlacementHeight - UpperFloorHeight - TrapGridAuthoring.SurfaceOffset) > .001f)
            throw new InvalidOperationException("Upper road grid is not aligned with the supported upper corridor.");

        int count = mask.Count(open => open);
        foreach (int side in new[] { -1, 1 })
        {
            for (float z = -8.5f; z <= 31.5f; z += 1f)
                RequireUpperRoadCell(grid, side * 21.5f, z);
            RequireUpperRoadCell(grid, side * 21.5f, 50.5f);
            RequireUpperRoadCell(grid, side * 32.5f, 50.5f);
            for (float z = 56.5f; z <= 69.5f; z += 1f)
                RequireUpperRoadCell(grid, side * 32.5f, z);
        }
        var spike = AssetDatabase.LoadAssetAtPath<TrapDefinition>(GroundSpikeTrapAuthoring.DefinitionPath);
        var sentry = Resources.Load<TrapDefinition>("AutoSentryTurret");
        foreach (var definition in new[] { spike, sentry })
        foreach (int side in new[] { -1, 1 })
        {
            if (definition == null || !cells.Any(cell =>
                grid.CellToWorld(cell).x * side > 0f && grid.CanPlaceTrap(cell, definition, out _)))
                throw new InvalidOperationException("Upper road has no usable ground trap footprint on side " + side);
        }

        Directory.CreateDirectory(RoadOutput);
        var texture = new Texture2D(lanes.Columns, lanes.Rows, TextureFormat.RGB24, false);
        try
        {
            var pixels = Enumerable.Repeat(new Color32(24, 31, 40, 255), mask.Length).ToArray();
            foreach (var cell in cells)
            {
                int index = cell.x + cell.y * lanes.Columns;
                pixels[index] = mask[index] ? new Color32(58, 209, 153, 255) : new Color32(233, 155, 71, 255);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(RoadOutput, "upper-coverage.png"), texture.EncodeToPNG());
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
        Debug.Log($"FACILITY_UPPER_ROADS_PASS: {count} open 1m cells of {cells.Count} upper road candidates at {UpperFloorHeight}m.");
    }

    private static void RequireUpperRoadCell(TrapPlacementGrid grid, float x, float z)
    {
        var point = new Vector3(x, UpperFloorHeight, z);
        if (!grid.TryWorldToCell(point, out var cell) || !grid.IsOpen(cell) || !SupportedRoad(point))
            throw new InvalidOperationException($"Upper corridor cell remains closed at {point}.");
    }

    private static void ValidateGroundRoads(GameObject world, MonsterPathGrid lanes)
    {
        var roads = world.GetComponentsInChildren<TrapPlacementGrid>().Where(g => g.IsInterceptionRoad)
            .ToDictionary(g => Mathf.Abs(g.PlacementHeight - TrapGridAuthoring.SurfaceOffset - FrontTunnelFloor) < .01f
                ? FrontTunnelFloor : Mathf.Round(g.PlacementHeight));
        ValidateUpperGroundRoad(world, lanes, roads[Mathf.Round(UpperFloorHeight)]);
        ValidateFacilitySideLaneRoutes(world, lanes, roads[0]);
        Bounds interior = InteriorGroundRoadBounds(world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .ToDictionary(p => p.objectId));
        ValidateFrontGroundRoadWidths(lanes, roads[0], roads[FrontTunnelFloor], interior);
        ValidateFrontInteriorDefenseGrids(world);
        ValidateFrontTunnelTrapArea(lanes, roads[FrontTunnelFloor]);
        ValidateInteriorGroundRoads(world, lanes, roads[0], interior);
        var seen = new HashSet<(Vector2Int cell, float height)>();
        var open = new HashSet<(Vector2Int cell, float height)>();
        var report = new List<string> { "entrance,flat_cells,buildable_cells,coverage" };
        var corridors = FlatCorridors(world, lanes, interior);
        foreach (var route in corridors)
        {
            int available = 0;
            foreach (var entry in route.Value)
            {
                seen.Add((entry.Key, entry.Value));
                if (!roads[entry.Value].IsOpen(entry.Key)) continue;
                if (!lanes.IsOpen(entry.Key)) throw new InvalidOperationException("Unreachable road cell: " + entry.Key);
                open.Add((entry.Key, entry.Value));
                available++;
            }
            var name = route.Key.GetComponent<MapForgeObjectProperties>().objectId;
            report.Add(FormattableString.Invariant($"{name},{route.Value.Count},{available},{100f*available/route.Value.Count:F1}%"));
            if (available * 2 <= route.Value.Count) throw new InvalidOperationException("Insufficient road coverage: " + report.Last());
        }
        if (corridors.Count != 7 || open.Count * 10 < seen.Count * 7) throw new InvalidOperationException("Insufficient total road coverage.");
        Directory.CreateDirectory(RoadOutput);
        report.Add(FormattableString.Invariant($"total,{seen.Count},{open.Count},{100f*open.Count/seen.Count:F1}%"));
        File.WriteAllLines(Path.Combine(RoadOutput,"coverage.csv"), report);
        var texture = new Texture2D(lanes.Columns, lanes.Rows, TextureFormat.RGB24, false);
        try
        {
            var pixels = Enumerable.Repeat(new Color32(24,31,40,255), lanes.Columns * lanes.Rows).ToArray();
            foreach (var entry in seen) pixels[entry.cell.y * lanes.Columns + entry.cell.x] = open.Contains(entry)
                ? new Color32(58,209,153,255) : new Color32(233,155,71,255);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(RoadOutput,"coverage.png"), texture.EncodeToPNG());
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
        Debug.Log("FACILITY_GROUND_ROADS_PASS " + string.Join(" | ", report.Skip(1)));
    }

    private static void ValidateFrontInteriorDefenseGrids(GameObject world)
    {
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>(true).ToDictionary(grid => grid.name);
        foreach (var (id, centerX) in new[] { ("ground-defense--1--25", -12f), ("ground-defense-1--25", 12f) })
        {
            if (!grids.TryGetValue("TrapPlacementGrid_" + id, out var grid))
                throw new InvalidOperationException("Missing front interior defense grid: " + id);
            int open = 0, minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            for (int y = 0; y < grid.Rows; y++)
            for (int x = 0; x < grid.Columns; x++)
            {
                if (!grid.IsOpen(new Vector2Int(x, y))) continue;
                open++;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }
            float half = grid.CellSize * .5f;
            float minWorldX = grid.CellToWorld(new Vector2Int(minX, minY)).x - half;
            float maxWorldX = grid.CellToWorld(new Vector2Int(maxX, maxY)).x + half;
            float minWorldZ = grid.CellToWorld(new Vector2Int(minX, minY)).z - half;
            float maxWorldZ = grid.CellToWorld(new Vector2Int(maxX, maxY)).z + half;
            if (open != 64 || maxX - minX + 1 != 8 || maxY - minY + 1 != 8 ||
                Mathf.Abs(minWorldX - (centerX - 4f)) > .001f || Mathf.Abs(maxWorldX - (centerX + 4f)) > .001f ||
                Mathf.Abs(minWorldZ + 13f) > .001f || Mathf.Abs(maxWorldZ + 5f) > .001f)
                throw new InvalidOperationException(
                    $"Front interior defense grid {id} must be 8 x 8 on x=[{centerX - 4:0.#},{centerX + 4:0.#}], z=[-13,-5]; " +
                    $"found {open} cells spanning x=[{minWorldX:0.###},{maxWorldX:0.###}], z=[{minWorldZ:0.###},{maxWorldZ:0.###}].");
        }
        Debug.Log("FACILITY_FRONT_INTERIOR_GRIDS_PASS: two mirrored 8 x 8 grids at x=[-16,-8]/[8,16], z=[-13,-5].");
    }

    private static void ValidateFrontGroundRoadWidths(MonsterPathGrid lanes, TrapPlacementGrid road,
        TrapPlacementGrid tunnelRoad, Bounds interior)
    {
        lanes.TryWorldToCell(interior.min, out Vector2Int min);
        lanes.TryWorldToCell(interior.max, out Vector2Int max);
        for (int y = 0; y <= min.y; y++)
        for (int x = min.x; x <= max.x; x++)
        {
            var cell = new Vector2Int(x, y);
            Vector3 point = lanes.CellToWorld(cell);
            if (point.z > interior.min.z || point.x < interior.min.x || point.x >= interior.max.x) continue;
            bool walkable = InsideFrontRoadWidth(point.x) && SupportedFrontRoad(point);
            bool lowered = IsFrontTunnelLane(point.x) && point.z < FrontTunnelRampTop;
            bool lowBuildable = tunnelRoad.IsOpen(cell);
            if (lanes.IsOpen(cell) != walkable || (road.IsOpen(cell) && (!walkable || lowered)) ||
                (lowBuildable && (!walkable || !lowered || point.z > FrontTunnelRampFoot)))
                throw new InvalidOperationException($"Front road width or clearance mismatch at {point}.");
        }
        Debug.Log("FACILITY_FRONT_ROAD_WIDTHS_PASS");
    }

    private static void ValidateInteriorGroundRoads(GameObject world, MonsterPathGrid lanes,
        TrapPlacementGrid road, Bounds interior)
    {
        lanes.TryWorldToCell(interior.min, out var min);
        lanes.TryWorldToCell(interior.max, out var max);
        int walkable = 0, buildable = 0;
        for (int z = min.y; z <= max.y; z++)
        for (int x = min.x; x <= max.x; x++)
        {
            var cell = new Vector2Int(x, z);
            Vector3 point = lanes.CellToWorld(cell);
            if (!interior.Contains(point)) continue;
            if (road.IsOpen(cell) != InsideInteriorTrapLayout(point) ||
                lanes.Allows(cell, GridPermission.TrapPlacement) != road.IsOpen(cell))
                throw new InvalidOperationException($"Interior trap layout mismatch at {point}.");
            if (!lanes.TryWorldToCell(new Vector3(-point.x, point.y, point.z), out var mirror) ||
                lanes.IsOpen(cell) != lanes.IsOpen(mirror) || road.IsOpen(cell) != road.IsOpen(mirror))
                throw new InvalidOperationException($"Asymmetric interior road cell at {point}.");
            if (lanes.IsOpen(cell)) walkable++;
            if (road.IsOpen(cell)) buildable++;
        }

        foreach (float x in new[] { -20.5f, 20.5f })
        foreach (float z in new[] { -25.5f, -24.5f })
        {
            Vector3 point = new Vector3(x, 0f, z);
            if (!lanes.TryWorldToCell(point, out var cell) || !lanes.IsOpen(cell) ||
                !road.IsOpen(cell) || !road.HasSurfaceSupport(cell, Vector2Int.one, null, out _))
                throw new InvalidOperationException($"Front road inside edge is blocked at {point}.");
        }

        // Sample clear sections at each T and between it and the side door.
        foreach (float x in new[] { -34.5f, -30.5f, -24.5f, -17.5f, 17.5f, 24.5f, 30.5f, 34.5f })
        {
            for (float offset = -SideLaneHalfWidth + .5f; offset < SideLaneHalfWidth; offset += 1f)
            {
                Vector3 point = new Vector3(x, 0f, SideLaneZ + offset);
                if (!lanes.TryWorldToCell(point, out var cell) || !lanes.IsOpen(cell) || !road.IsOpen(cell))
                    throw new InvalidOperationException($"Missing crossroad cell at {point}.");
            }
            Vector3 north = new Vector3(x, 0f, SideLaneZ + SideLaneHalfWidth + .5f);
            if (!lanes.TryWorldToCell(north, out var northCell) || lanes.IsOpen(northCell) || road.IsOpen(northCell))
                throw new InvalidOperationException($"Unexpected north exit at {north}.");

            // The existing southbound front branches remain open at the two junctions.
            if (Mathf.Abs(x) >= 20f && Mathf.Abs(x) < 28f) continue;
            Vector3 south = new Vector3(x, 0f, SideLaneZ - SideLaneHalfWidth - .5f);
            if (!lanes.TryWorldToCell(south, out var southCell) || lanes.IsOpen(southCell) || road.IsOpen(southCell))
                throw new InvalidOperationException($"Unexpected south exit at {south}.");
        }

        Vector3 rampApproach = new Vector3(0f, 0f, interior.max.z - lanes.CellSize * .5f);
        var path = new List<Vector3>();
        foreach (var entrance in world.GetComponentsInChildren<EnemySpawnPoint>().Where(s => !s.IsFlyingEntrance))
        {
            foreach (var branch in entrance.GetComponent<AuthoredMonsterRoute>().Routes)
            for (int i = 1; i < branch.points.Length; i++)
            {
                Vector3 start = branch.points[i - 1].position;
                Vector3 end = branch.points[i].position;
                if (Mathf.Abs(start.y) > .01f || Mathf.Abs(end.y) > .01f) continue;
                if (!IsAxisAligned(start, end))
                    throw new InvalidOperationException($"Diagonal ground route at {entrance.name}: {start} to {end}.");
                if (i > 1 && interior.Contains(start))
                {
                    Vector3 previous = branch.points[i - 2].position;
                    if (interior.Contains(previous) && Vector3.Dot(start - previous, end - start) < -.01f)
                        throw new InvalidOperationException($"Ground route doubles back at {start} ({entrance.name}).");
                }
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / (lanes.CellSize * .5f)));
                for (int j = 0; j <= steps; j++)
                {
                    Vector3 sample = Vector3.Lerp(start, end, j / (float)steps);
                    if (!interior.Contains(sample) || sample.z >= interior.max.z) continue;
                    if (!lanes.TryWorldToCell(sample, out var cell) || !lanes.IsOpen(cell))
                        throw new InvalidOperationException($"Interior route is closed at {sample} ({entrance.name}).");
                }
            }

            // Rear entrances already enter the building on the upper floor.
            string id = entrance.GetComponent<MapForgeObjectProperties>().objectId;
            if (id.StartsWith("enemy-spawn-upper-", StringComparison.Ordinal)) continue;
            if (!lanes.TryFindPath(entrance.transform.position, rampApproach, entrance.TravelDirection, path,
                    out bool reachedRamp) || !reachedRamp)
                throw new InvalidOperationException($"No grid path from {entrance.name} to the freight ramp.");
        }
        Debug.Log($"FACILITY_INTERIOR_ROADS_PASS: {walkable} walkable and {buildable} buildable mirrored cells.");
    }
}
