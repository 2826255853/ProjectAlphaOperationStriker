using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string SideLaneBarrierRoot = "Facility Side Door Road Barriers";
    private const float SideLaneHalfWidth = 4f;
    private const float SideLaneZ = -18f;
    private static string SideLaneOutput => Path.Combine(OutputDirectory, "straight-side-roads");
    private const string WingDefensePrefix = "wing-defense-";
    private static string WingDefenseOutput => Path.Combine(OutputDirectory, "side-defense-pads");
    private static readonly string[] WingDefenseClearanceObjects =
        { "wing-pump-column-7.8", "wing-crane-column-45.1-7.15", "wing-blue-main-collar-0-2", "wing-blue-main-collar-1-2" };

    [MenuItem("MapForge/Update Facility Wing Defense Pads")]
    public static void UpdateFacilityWingDefensePads()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating the wing defense pads.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        var nodes = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath)).objects.ToDictionary(node => node.id);
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(item => item.objectId);
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>().ToDictionary(grid => grid.name);
        var backup = Directory.CreateDirectory(Path.Combine(WingDefenseOutput, "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")));
        foreach (string path in new[] { ScenePath, ScenePath + ".meta" })
            File.Copy(path, Path.Combine(backup.FullName, Path.GetFileName(path)));

        foreach (var node in nodes.Values.Where(item => item.id.StartsWith(WingDefensePrefix, StringComparison.Ordinal) ||
                     WingDefenseClearanceObjects.Contains(item.id)))
        {
            Transform parent = markers[node.parentId].transform;
            GameObject go, geometry;
            if (markers.TryGetValue(node.id, out var marker))
            {
                go = marker.gameObject;
                go.name = node.name;
                go.transform.SetParent(parent, false);
                geometry = go.transform.Find(node.id).gameObject;
            }
            else
            {
                go = MapForgeSceneOrganization.CreateHierarchyNode(node, parent, scene.name, out geometry);
                markers.Add(node.id, go.GetComponent<MapForgeObjectProperties>());
            }
            MapForgeSceneOrganization.ApplyNodeTransform(node, go, geometry, nodes);
        }

        CreateFacilitySideLaneBarriers(world.transform);
        Physics.SyncTransforms();
        foreach (var pad in markers.Values.Where(item => item.objectId.StartsWith(WingDefensePrefix, StringComparison.Ordinal) &&
                     item.tags.Contains("defense-reservation")))
        {
            grids.TryGetValue("TrapPlacementGrid_" + pad.objectId, out var existing);
            CreateFacilityDefenseGrid(lanes.transform.parent, lanes, pad, existing);
        }

        Validate(scene, nodes.Count);
        ValidateFacilityGameplay(world);
        ValidateCargoRoutes();
        ValidateExterior();
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the wing defense pads.");
        AssetDatabase.SaveAssets();
        ValidateSavedScene();
    }

    private static void ValidateFacilityWingDefensePads(TrapPlacementGrid[] grids, MonsterPathGrid lanes)
    {
        var sentry = Resources.Load<TrapDefinition>("AutoSentryTurret");
        float range = sentry.Prefab.GetComponentInChildren<AutoSentryTurret>(true).DetectionRange;
        var west = new HashSet<Vector2>();
        var east = new HashSet<Vector2>();
        var pads = grids.Where(grid => grid.name.StartsWith("TrapPlacementGrid_" + WingDefensePrefix, StringComparison.Ordinal)).ToArray();
        foreach (var grid in pads)
        {
            var cells = new List<Vector2Int>();
            for (int row = 0; row < grid.Rows; row++)
            for (int column = 0; column < grid.Columns; column++)
            {
                var cell = new Vector2Int(column, row);
                if (grid.IsOpen(cell)) cells.Add(cell);
            }

            if (grid.Surface != TrapPlacementGrid.SurfaceKind.Ground || grid.CellSize != 1f ||
                cells.Count != 64 || cells.Max(cell => cell.x) - cells.Min(cell => cell.x) != 7 ||
                cells.Max(cell => cell.y) - cells.Min(cell => cell.y) != 7)
                throw new InvalidOperationException("Wing defense pad must have a full 8 x 8 ground grid: " + grid.name);

            Vector3 center = cells.Select(grid.CellToWorld).Aggregate(Vector3.zero, (sum, point) => sum + point) / cells.Count;
            var side = center.x < 0f ? west : east;
            foreach (var cell in cells)
            {
                Vector3 point = grid.CellToWorld(cell);
                if (!side.Add(new Vector2(Mathf.Abs(point.x), point.z)))
                    throw new InvalidOperationException("Wing defense grids overlap: " + grid.name);
            }

            var target = new Vector3(center.x, 1.2f, SideLaneZ);
            if (!lanes.TryWorldToCell(target, out var lane) || !lanes.IsOpen(lane) ||
                !grid.TryGetFootprint(sentry, out var footprint) ||
                !cells.Any(cell =>
                {
                    if (!grid.CanPlaceTrap(cell, sentry, out _)) return false;
                    Vector3 muzzle = grid.GetTrapWorldPosition(cell, footprint) + Vector3.up * 1.6f;
                    return Vector3.Distance(muzzle, target) <= range &&
                        !Physics.Linecast(muzzle, target, ~0, QueryTriggerInteraction.Ignore);
                }))
                throw new InvalidOperationException("Wing defense pad lacks a sentry position overlooking its road: " + grid.name);
        }
        if (pads.Length != 4 || west.Count != 128 || !west.SetEquals(east))
            throw new InvalidOperationException("Each side road requires two mirrored 8 x 8 ground defense pads.");
        Debug.Log("FACILITY_WING_DEFENSE_PASS: two mirrored 8 x 8 pads per side, 256 ground cells with sentry coverage.");
    }

    private static bool IsFacilitySideRoadSourceObject(MapForgeSceneOrganization.Node node)
    {
        string id = node.id;
        if (id.StartsWith(WingDefensePrefix, StringComparison.Ordinal) ||
            id.StartsWith("route-cargo-pump-", StringComparison.Ordinal) ||
            id.StartsWith("route-cargo-workshop-", StringComparison.Ordinal) ||
            id.StartsWith("wing-cooling-tower-1-", StringComparison.Ordinal) ||
            id.StartsWith("wing-cooling-louvre-1-", StringComparison.Ordinal))
            return true;
        if (id == PumpSpawnId || id == WorkshopSpawnId || id == "wing-cooling-plinth-1" ||
            id == "spares-rack-1-9" || id == "spares-rack-1-16")
            return true;
        foreach (string side in new[] { "left", "right" })
        {
            string prefix = "wing-" + side + "-";
            if (id == prefix + "exterior-approach" || id.StartsWith(prefix + "outer-curb", StringComparison.Ordinal))
                return true;
        }
        foreach (string wing in new[] { "pump", "workshop" })
        {
            string prefix = "wing-" + wing + "-";
            if (node.parentId == prefix + "inlet" &&
                (id.StartsWith(prefix + "inlet-", StringComparison.Ordinal) || id == prefix + "shutter" ||
                 id == prefix + "beacon" || id == prefix + "breach-header" || id == prefix + "outer-guide" ||
                 id == prefix + "portal-return"))
                return true;
        }
        return false;
    }

    private static bool IsAxisAligned(Vector3 a, Vector3 b) =>
        Mathf.Abs(a.x - b.x) < .01f || Mathf.Abs(a.z - b.z) < .01f;

    private static bool InsideSideLaneSegment(Vector3 point, Vector3 start, Vector3 end) =>
        point.x > Mathf.Min(start.x, end.x) - SideLaneHalfWidth &&
        point.x < Mathf.Max(start.x, end.x) + SideLaneHalfWidth &&
        point.z > Mathf.Min(start.z, end.z) - SideLaneHalfWidth &&
        point.z < Mathf.Max(start.z, end.z) + SideLaneHalfWidth;

    private static readonly (float start, float end)[] SideLaneGuardSpans =
        { (36.85f, 38.7f), (41.3f, 44f), (55f, 60.65f) };

    private static void CreateFacilitySideLaneBarriers(Transform world)
    {
        Transform root = world.Find(SideLaneBarrierRoot);
        if (root != null) UnityEngine.Object.DestroyImmediate(root.gameObject);
        root = new GameObject(SideLaneBarrierRoot).transform;
        root.SetParent(world, false);
        Material concrete = LoadRoadsideWallMaterial("Side Door Barrier Concrete", new Color32(153, 151, 136, 255));
        Material steel = LoadRoadsideWallMaterial("Roadside Trap Panel Trim", new Color32(49, 56, 62, 255));
        Material amber = LoadRoadsideWallMaterial("Roadside Trap Panel Orange", new Color32(255, 126, 26, 255));

        foreach (int sign in new[] { -1, 1 })
        {
            string sideName = sign < 0 ? "West Pump Road" : "East Workshop Road";
            Transform side = new GameObject(sideName).transform;
            side.SetParent(root, false);
            // Leave openings for the service crossing at x = +/-40 and for the defense pads.
            foreach (int shoulder in new[] { -1, 1 })
            foreach (var (from, to) in SideLaneGuardSpans)
            {
                float z = SideLaneZ + shoulder * 5.5f;
                Vector3 start = new Vector3(sign * from, 0f, z);
                Vector3 end = new Vector3(sign * to, 0f, z);
                Transform guard = new GameObject(shoulder < 0 ? "South shoulder" : "North shoulder").transform;
                guard.SetParent(side, false);
                Vector3 travel = end - start;
                guard.SetPositionAndRotation((start + end) * .5f,
                    Quaternion.LookRotation(Vector3.Cross(travel, Vector3.up), Vector3.up));
                float length = travel.magnitude;

                var collision = guard.gameObject.AddComponent<BoxCollider>();
                collision.center = Vector3.up * .59f;
                collision.size = new Vector3(length, 1.18f, .42f);
                AddRoadsideWallVisual(guard, "Concrete footing", concrete, 0f, .16f, length + .16f, .48f);
                AddRoadsideWallVisual(guard, "Concrete curb", concrete, .16f, .36f, length + .16f, .32f);
                AddRoadsideWallVisual(guard, "Steel lower rail", steel, .59f, .66f, length + .08f, .09f);
                AddRoadsideWallVisual(guard, "Steel upper rail", steel, 1.03f, 1.14f, length + .08f, .14f);
                int bays = Mathf.CeilToInt(length / 3f);
                for (int i = 0; i < bays; i++)
                {
                    float offset = ((i + .5f) / bays - .5f) * length;
                    AddRoadsideWallVisual(guard, "Steel post", steel, .34f, 1.18f, .12f, .15f, offset);
                    AddRoadsideWallVisual(guard, "Amber reflector", amber, 1.02f, 1.14f, .34f, .16f, offset);
                }
            }

            Transform crossing = new GameObject("Marked Service Walk Crossing").transform;
            crossing.SetParent(side, false);
            crossing.position = new Vector3(sign * 40f, 0f, SideLaneZ);
            for (int i = -4; i <= 4; i++)
            {
                Transform stripe = AddRoadsideWallVisual(crossing, "Crossing stripe", amber, 0f, .012f, 2.2f, .34f);
                stripe.localPosition += Vector3.forward * (i * 1.2f);
            }
        }
    }

    private static void ValidateFacilitySideLaneRoutes(GameObject world, MonsterPathGrid lanes, TrapPlacementGrid road)
    {
        Transform barriers = world.transform.Find(SideLaneBarrierRoot);
        if (barriers == null || barriers.GetComponentsInChildren<BoxCollider>().Length != 4 * SideLaneGuardSpans.Length)
            throw new InvalidOperationException("Both side door lanes require their roadside barriers.");

        foreach (var spawn in world.GetComponentsInChildren<EnemySpawnPoint>())
        {
            string id = spawn.GetComponent<MapForgeObjectProperties>()?.objectId;
            if (id != PumpSpawnId && id != WorkshopSpawnId) continue;
            foreach (var branch in spawn.GetComponent<AuthoredMonsterRoute>().Routes)
            {
                for (int i = 1; i < branch.points.Length; i++)
                {
                    Transform previous = branch.points[i - 1];
                    Transform next = branch.points[i];
                    if (previous.GetComponent<MapForgeObjectProperties>().objectId.EndsWith("-door", StringComparison.Ordinal)) break;
                    Vector3 start = previous.position;
                    Vector3 end = next.position;
                    if (Mathf.Abs(start.z - SideLaneZ) > .01f || Mathf.Abs(end.z - SideLaneZ) > .01f ||
                        Mathf.Abs(end.x) >= Mathf.Abs(start.x))
                        throw new InvalidOperationException($"Side approach leaves the direct doorway line at {id}: {start} to {end}");
                    int steps = Mathf.CeilToInt(Vector3.Distance(start, end));
                    for (int step = 0; step <= steps; step++)
                    {
                        Vector3 center = Vector3.Lerp(start, end, step / (float)steps);
                        if (!lanes.TryWorldToCell(center, out var cell) || !lanes.IsOpen(cell))
                            throw new InvalidOperationException($"Closed monster route at {id}: {center}");
                    }
                }
            }

            float sign = Mathf.Sign(spawn.transform.position.x);
            foreach (float x in new[] { 44.5f, 56.5f, 72.5f })
            {
                var sample = new Vector3(sign * x, 0f, SideLaneZ - .5f);
                lanes.TryWorldToCell(sample, out var cell);
                if (!road.IsOpen(cell) || !road.HasSurfaceSupport(cell, Vector2Int.one, null, out _))
                    throw new InvalidOperationException($"Missing side door road trap cell: {sample}");
            }
        }
        Debug.Log("FACILITY_SIDE_LANES_PASS: straight routes to both doorways, continuous monster lanes and supported road trap cells.");
    }

    [MenuItem("MapForge/Preview Facility Side Door Roads")]
    public static void RenderFacilitySideLanePreview()
    {
        ValidateSavedScene();
        Directory.CreateDirectory(SideLaneOutput);
        Directory.CreateDirectory(WingDefenseOutput);
        Camera camera = Camera.main;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        bool originalProjection = camera.orthographic;
        float originalSize = camera.orthographicSize;
        float originalFarClip = camera.farClipPlane;
        var target = new RenderTexture(1280, 800, 24);
        var plan = new RenderTexture(1900, 950, 24);
        var overhead = new List<Renderer>();
        try
        {
            camera.targetTexture = target;
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "west" : "east";
                RenderShot(camera, target, new Vector3(sign * 73f, 29f, -44f), new Vector3(sign * 48f, 0f, SideLaneZ),
                    side + "-overview.png", outputDirectory: SideLaneOutput);
                RenderShot(camera, target, new Vector3(sign * 52f, 2f, -17.8f), new Vector3(sign * 36f, 1.6f, -18f),
                    side + "-door.png", outputDirectory: SideLaneOutput);
            }

            camera.targetTexture = plan;
            camera.orthographic = true;
            camera.orthographicSize = 82.5f;
            camera.farClipPlane = 300f;
            var siteCenter = new Vector3(0f, 0f, -9f);
            RenderShot(camera, plan, siteCenter + Vector3.up * 170f, siteCenter, "unity-overhead.png",
                Vector3.forward, SideLaneOutput);
            camera.targetTexture = target;

            // Cut away overhead equipment so the plan shows the entire ground footprint.
            var padBounds = UnityEngine.Object.FindObjectsByType<MapForgeObjectProperties>(FindObjectsSortMode.None)
                .Where(marker => marker.objectId.StartsWith(WingDefensePrefix, StringComparison.Ordinal) &&
                    marker.tags.Contains("defense-reservation"))
                .Select(marker => marker.GetComponentInChildren<Renderer>().bounds).ToArray();
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Bounds bounds = renderer.bounds;
                if (!renderer.enabled || bounds.min.y < 4.8f || !padBounds.Any(pad =>
                    bounds.min.x < pad.max.x && bounds.max.x > pad.min.x &&
                    bounds.min.z < pad.max.z && bounds.max.z > pad.min.z))
                    continue;
                overhead.Add(renderer);
                renderer.enabled = false;
            }
            camera.orthographic = true;
            camera.orthographicSize = 23f;
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "west" : "east";
                var center = new Vector3(sign * 52f, 0f, -10f);
                RenderShot(camera, target, center + Vector3.up * 110f, center, side + "-defense-pads.png",
                    Vector3.forward, WingDefenseOutput);
            }
            Debug.Log("FACILITY_WING_DEFENSE_PREVIEW_PASS: " + WingDefenseOutput);
        }
        finally
        {
            foreach (var renderer in overhead) renderer.enabled = true;
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.orthographic = originalProjection;
            camera.orthographicSize = originalSize;
            camera.farClipPlane = originalFarClip;
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(plan);
        }
    }
}
