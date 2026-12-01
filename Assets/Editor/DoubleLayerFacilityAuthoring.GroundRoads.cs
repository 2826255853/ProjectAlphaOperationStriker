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
    private static string RoadOutput => Path.Combine(OutputDirectory, "ground-road-traps");

    [MenuItem("MapForge/Update Facility Ground Interception Roads")]
    public static void UpdateGroundRoads()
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
        AlignFacilitySideApproaches(objects);
        CreateFacilitySideLaneBarriers(world.transform);
        var expanded = CreateFacilityLaneGrid(lanes.transform.parent, objects);
        EditorUtility.CopySerialized(expanded, lanes);
        lanes.transform.position = expanded.transform.position;
        UnityEngine.Object.DestroyImmediate(expanded.gameObject);
        ConfigureGroundRoads(world, lanes);
        ValidateFacilityGameplay(world);
        ValidateCargoRoutes();
        ValidateExterior();
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save facility roads.");
        AssetDatabase.SaveAssets();
        ValidateSavedScene();
    }

    // Indices use the combat grid so shared segments have exactly one owner per elevation.
    private static Dictionary<EnemySpawnPoint, Dictionary<Vector2Int, int>> FlatCorridors(GameObject world, MonsterPathGrid lanes)
    {
        var result = new Dictionary<EnemySpawnPoint, Dictionary<Vector2Int, int>>();
        foreach (var spawn in world.GetComponentsInChildren<EnemySpawnPoint>().Where(s => !s.IsFlyingEntrance))
        {
            var cells = new Dictionary<Vector2Int, int>();
            result.Add(spawn, cells);
            var route = spawn.GetComponent<AuthoredMonsterRoute>();
            string id = spawn.GetComponent<MapForgeObjectProperties>().objectId;
            bool sideLane = id == PumpSpawnId || id == WorkshopSpawnId;
            float width = sideLane ? SideLaneHalfWidth : 6f;
            foreach (var branch in route.Routes)
            for (int i = 1; i < branch.points.Length; i++)
            {
                Vector3 a = branch.points[i-1].position, b = branch.points[i].position;
                if (a.y > .05f || Mathf.Abs(a.y - b.y) > .01f) continue;
                Vector3 step = b - a;
                if (step.sqrMagnitude < .01f) continue;
                lanes.TryWorldToCell(Vector3.Min(a,b) - new Vector3(width,0,width), out var min);
                lanes.TryWorldToCell(Vector3.Max(a,b) + new Vector3(width,0,width), out var max);
                for (int y = min.y; y <= max.y; y++)
                for (int x = min.x; x <= max.x; x++)
                {
                    var cell = new Vector2Int(x,y);
                    Vector3 point = lanes.CellToWorld(cell);
                    if (sideLane && IsAxisAligned(a, b) && Mathf.Min(Mathf.Abs(a.x), Mathf.Abs(b.x)) >= 36f)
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
                    cells[cell] = Mathf.RoundToInt(a.y);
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

    private static void ConfigureGroundRoads(GameObject world, MonsterPathGrid lanes)
    {
        Physics.SyncTransforms();
        var old = world.transform.Find(RoadGroup);
        if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
        var root = new GameObject(RoadGroup);
        root.transform.SetParent(world.transform, false);
        var corridors = FlatCorridors(world, lanes);
        var spawns = corridors.Keys.Select(s => s.transform.position).ToArray();
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true);
        var thresholds = markers.Where(p => (p.objectId.StartsWith("route-cargo-") &&
            p.objectId.EndsWith("-door") && p.transform.position.y < .1f) ||
            p.objectId == "wing-pump-shutter" || p.objectId == "wing-workshop-shutter")
            .Select(p => p.transform.position).ToArray();
        float frontDoorZ = markers.Single(p => p.objectId == "front-wall-0").transform.position.z;
        var pads = world.GetComponentsInChildren<TrapPlacementGrid>().Where(g => g.Surface == TrapPlacementGrid.SurfaceKind.Ground && !g.IsMountedSurface).ToArray();
        foreach (var floor in corridors.Values.SelectMany(v => v).Distinct().GroupBy(kv => kv.Value))
        {
            var mask = new bool[lanes.Columns * lanes.Rows];
            foreach (var entry in floor)
            {
                var cell = entry.Key;
                Vector3 point = lanes.CellToWorld(cell);
                point.y = floor.Key;
                if (pads.Any(g => g.TryWorldToCell(point, out var pc) && g.IsOpen(pc))) continue;
                if (!SupportedRoad(point)) continue;
                lanes.SetOpen(cell, true);
                if (spawns.Any(p => (point-p).sqrMagnitude < 2.5f*2.5f)) continue;
                bool doorSeam = thresholds.Any(p => Mathf.Abs(point.x - p.x) < 1f && Mathf.Abs(point.z - p.z) <= 4f)
                    || (Mathf.Abs(point.z - frontDoorZ) < 1f && Mathf.Abs(point.x) < 31f);
                if (doorSeam) continue;
                lanes.SetPermission(cell, GridPermission.TrapPlacement, true);
                mask[cell.x + cell.y * lanes.Columns] = true;
            }
            var grid = new GameObject("Ground Road " + floor.Key).AddComponent<TrapPlacementGrid>();
            grid.transform.SetParent(root.transform, false);
            grid.transform.position = TrapGridAuthoring.GroundAnchor(lanes);
            grid.ConfigureLayout(lanes.Columns, lanes.Rows, lanes.CellSize, floor.Key + TrapGridAuthoring.SurfaceOffset,
                mask, TrapPlacementGrid.SurfaceKind.InterceptionRoad);
            grid.PathGridOverride = lanes;
        }
    }

    private static void ValidateGroundRoads(GameObject world, MonsterPathGrid lanes)
    {
        var roads = world.GetComponentsInChildren<TrapPlacementGrid>().Where(g => g.IsInterceptionRoad)
            .ToDictionary(g => Mathf.RoundToInt(g.PlacementHeight));
        ValidateFacilitySideLaneRoutes(world, lanes, roads[0]);
        var seen = new HashSet<Vector2Int>();
        var open = new HashSet<Vector2Int>();
        var report = new List<string> { "entrance,flat_cells,buildable_cells,coverage" };
        var corridors = FlatCorridors(world, lanes);
        foreach (var route in corridors)
        {
            int available = 0;
            foreach (var entry in route.Value)
            {
                seen.Add(entry.Key);
                if (!roads[entry.Value].IsOpen(entry.Key)) continue;
                if (!lanes.IsOpen(entry.Key)) throw new InvalidOperationException("Unreachable road cell: " + entry.Key);
                open.Add(entry.Key);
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
            foreach (var cell in seen) pixels[cell.y * lanes.Columns + cell.x] = open.Contains(cell)
                ? new Color32(58,209,153,255) : new Color32(233,155,71,255);
            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(Path.Combine(RoadOutput,"coverage.png"), texture.EncodeToPNG());
        }
        finally { UnityEngine.Object.DestroyImmediate(texture); }
        Debug.Log("FACILITY_GROUND_ROADS_PASS " + string.Join(" | ", report.Skip(1)));
    }
}
