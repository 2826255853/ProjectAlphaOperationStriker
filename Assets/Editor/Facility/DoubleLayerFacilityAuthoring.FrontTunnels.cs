using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class DoubleLayerFacilityAuthoring
{
    private const float FrontTunnelRampTop = -86f;
    private const float FrontTunnelPortal = -104f;
    private const float FrontTunnelRampFoot = -122f;
    private const float FrontTunnelFloor = -6.6f;
    private const float FrontTunnelGrade = 3f / 16f;
    private const float FrontTunnelEase = FrontTunnelRampTop - FrontTunnelRampFoot + FrontTunnelFloor / FrontTunnelGrade;
    private const int FrontTunnelTrapRows = 16;
    private const float FrontTunnelSpawn = FrontTunnelRampFoot - FrontTunnelTrapRows - 3f;
    private const float FrontTunnelRoadNear = -125f;
    private const float FrontTunnelReserveEnd = -148f;
    private const float FrontTunnelLaneCenter = 24f;
    private const float FrontTunnelLaneHalfWidth = 4f;
    private const float FrontTunnelClearHalfWidth = 4.5f;
    private const float FrontTunnelOuterHalfWidth = 4.8f;
    private const int FrontTunnelRampSteps = 90;
    private const string FrontTunnelRoot = "Front Service Tunnels";
    private const string FrontTunnelYard = "Slotted Yard Slab";
    private const string FrontTunnelAssetPrefix = "Front tunnel - ";

    [MenuItem("MapForge/Update Facility Front Tunnel Slopes")]
    public static void UpdateFacilityFrontTunnels()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating the tunnel slopes.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        if (world == null) throw new InvalidOperationException("Missing facility root.");
        string backup = Path.Combine(OutputDirectory, "front-tunnels", "backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backup);
        foreach (string path in new[] { ScenePath, ScenePath + ".meta", PeripheralAssetPath, PeripheralAssetPath + ".meta" })
            if (File.Exists(path)) File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));

        var objects = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(item => item.objectId);
        foreach (var node in MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath)).objects.Where(node =>
                     IsFrontTunnelEntrance(node.id) || node.id == "route-cargo-left-start" || node.id == "route-cargo-right-start" ||
                     node.id.StartsWith("route-cargo-left-tunnel-", StringComparison.Ordinal) ||
                     node.id.StartsWith("route-cargo-right-tunnel-", StringComparison.Ordinal)))
        {
            float[] p = node.transform.position;
            objects[node.id].transform.localPosition = new Vector3(p[0], p[1], p[2]);
        }
        Transform previous = world.transform.Find(FrontTunnelRoot);
        if (previous != null) Object.DestroyImmediate(previous.gameObject);
        Transform tunnels = CreateFrontTunnels(world);
        CreatePeripheralScenery(world.transform);
        StoreFrontTunnelMeshes(tunnels);
        Physics.SyncTransforms();
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        var updated = CreateFacilityLaneGrid(lanes.transform.parent, objects);
        EditorUtility.CopySerialized(updated, lanes);
        lanes.transform.position = updated.transform.position;
        Object.DestroyImmediate(updated.gameObject);
        // The extended combat lattice starts farther south. Keep the full-size masks on that lattice.
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>().ToDictionary(grid => grid.name);
        foreach (var pad in objects.Values.Where(item => item.tags != null && item.tags.Contains("defense-reservation") &&
                     (item.objectId.StartsWith(WingDefensePrefix, StringComparison.Ordinal) || FrontInteriorDefensePadIds.Contains(item.objectId))))
            CreateFacilityDefenseGrid(lanes.transform.parent, lanes, pad, grids["TrapPlacementGrid_" + pad.objectId]);
        ConfigureFrontBridgePlatformGrids(world.transform, FrontBridge(world.transform).Find("Footway").GetComponent<Renderer>().bounds);
        ConfigureGroundRoads(world, lanes);
        RebindApprovedAfterThunder(scene);
        ValidateExterior();
        ValidateCargoRoutes();
        ValidateFacilityGameplay(world);
        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save tunnel slopes.");
        AssetDatabase.SaveAssets();
        ValidateSavedScene();
        Debug.Log("FACILITY_FRONT_TUNNEL_UPDATE_PASS");
    }

    private static readonly float[] FrontTunnelFloorStations = Enumerable.Range(0, FrontTunnelRampSteps + 1)
        .Select(i => Mathf.Lerp(FrontTunnelRampTop, FrontTunnelRampFoot, i / (float)FrontTunnelRampSteps))
        .Reverse().Prepend(FrontTunnelReserveEnd).ToArray();

    private static float FrontTunnelRoadHeight(float z)
    {
        float length = FrontTunnelRampTop - FrontTunnelRampFoot;
        float s = Mathf.Clamp(FrontTunnelRampTop - z, 0f, length);
        // Equal easing at each end preserves the 3/16 grade and the existing underpass elevation.
        if (s <= FrontTunnelEase) return -FrontTunnelGrade * s * s / (2f * FrontTunnelEase);
        if (s <= length - FrontTunnelEase) return -FrontTunnelGrade * (s - FrontTunnelEase * .5f);
        return FrontTunnelFloor + FrontTunnelGrade * (length - s) * (length - s) / (2f * FrontTunnelEase);
    }

    // The long freight body bridges the toe before the rear wheels reach the flat.
    private const float FrontTunnelHaunch = -.4f;
    private const float FrontTunnelLowRoof = FrontTunnelFloor + 5f;
    private const float FrontTunnelRoofLowStart = -135f;
    private const float FrontTunnelRoofHighEnd = -129f;
    private static readonly float[] FrontTunnelRoofStations =
        { FrontTunnelReserveEnd, FrontTunnelRoofLowStart, FrontTunnelRoofHighEnd, FrontTunnelRoadNear, -114f, -106f, FrontTunnelPortal };

    private static float FrontTunnelRoofHeight(float z)
    {
        if (z >= -114f) return Mathf.Lerp(3.5f, 3.9f, Mathf.InverseLerp(-106f, FrontTunnelPortal, z));
        if (z >= FrontTunnelRoadNear) return Mathf.Lerp(FrontTunnelHaunch, 3.5f, Mathf.InverseLerp(FrontTunnelRoadNear, -114f, z));
        return Mathf.Lerp(FrontTunnelLowRoof, FrontTunnelHaunch, Mathf.InverseLerp(FrontTunnelRoofLowStart, FrontTunnelRoofHighEnd, z));
    }

    private static bool IsFrontTunnelLane(float x) =>
        Mathf.Abs(Mathf.Abs(x) - FrontTunnelLaneCenter) < FrontTunnelLaneHalfWidth;

    private static bool IsFrontTunnelEntrance(string id) => id == "enemy-spawn-left" || id == "enemy-spawn-right";

    private static float FacilityEntranceHalfWidth(string id) => IsFrontTunnelEntrance(id)
        ? FrontTunnelLaneHalfWidth : id == PumpSpawnId || id == WorkshopSpawnId ? SideLaneHalfWidth : 6f;

    private static bool SupportedFrontRoad(Vector3 point)
    {
        if (point.z < FrontTunnelPortal && !IsFrontTunnelLane(point.x)) return false;
        if (point.z >= FrontTunnelRampTop || !IsFrontTunnelLane(point.x)) return SupportedRoad(point);
        if (point.z <= FrontTunnelRampFoot) return SupportedRoad(point);
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        {
            var sample = new Vector3(point.x + .48f * x, 0f, point.z + .48f * z);
            sample.y = FrontTunnelRoadHeight(sample.z);
            if (!Physics.Raycast(sample + Vector3.up * .2f, Vector3.down, out var hit, .3f,
                    ~0, QueryTriggerInteraction.Ignore) || hit.normal.y < .98f ||
                Mathf.Abs(hit.point.y - sample.y) > .03f) return false;
        }
        return !Physics.CheckBox(point + Vector3.up * 1.07f, new Vector3(.48f, .93f, .48f),
            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }

    private static Transform CreateFrontTunnels(GameObject world)
    {
        var objects = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(item => item.objectId);
        var slab = objects["exterior-yard-slab"];
        var slabRenderer = slab.GetComponentInChildren<Renderer>();
        Bounds bounds = slabRenderer.bounds;
        Material road = slabRenderer.sharedMaterial;
        var palette = AssetDatabase.LoadAllAssetsAtPath(PeripheralAssetPath).OfType<Material>()
            .ToDictionary(material => material.name);
        var root = new GameObject(FrontTunnelRoot).transform;
        root.SetParent(world.transform, false);
        var yard = new GameObject(FrontTunnelYard).transform;
        yard.SetParent(root, false);
        DisableSolidYardSlab(slabRenderer.gameObject);

        YardBlock(bounds.min.x, bounds.max.x, FrontTunnelRampTop, bounds.max.z);
        float left = bounds.min.x;
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * FrontTunnelLaneCenter;
            YardBlock(left, x - FrontTunnelOuterHalfWidth, bounds.min.z, FrontTunnelRampTop);
            left = x + FrontTunnelOuterHalfWidth;
            AddFrontTunnel(root, objects, side, road, palette);
        }
        YardBlock(left, bounds.max.x, bounds.min.z, FrontTunnelRampTop);
        AddFrontTunnelBoundary(root, objects);
        return root;

        void YardBlock(float x0, float x1, float z0, float z1) =>
            TunnelBox(yard, "Yard slab section", road, (x0 + x1) * .5f,
                bounds.center.y, (z0 + z1) * .5f, x1 - x0, bounds.size.y, z1 - z0);
    }

    private static void DisableSolidYardSlab(GameObject geometry)
    {
        geometry.GetComponent<Renderer>().enabled = false;
        geometry.GetComponent<Collider>().enabled = false;
    }

    private static void AddFrontTunnelBoundary(Transform root, Dictionary<string, MapForgeObjectProperties> objects)
    {
        Transform boundary = new GameObject("Front tunnel boundary").transform;
        boundary.SetParent(root, false);
        for (int i = 0; i < 4; i++)
        {
            Bounds divider = objects["exterior-gate-divider-" + i].GetComponentInChildren<Renderer>().bounds;
            var fence = new GameObject("Front perimeter fence " + i).AddComponent<BoxCollider>();
            fence.transform.SetParent(boundary, false);
            fence.transform.position = new Vector3(divider.center.x, 1.5f, -104.02f);
            fence.size = new Vector3(divider.size.x, 3f, .12f);
        }
    }

    private static void StoreFrontTunnelMeshes(Transform tunnels)
    {
        var stored = AssetDatabase.LoadAllAssetsAtPath(PeripheralAssetPath).OfType<Mesh>()
            .Where(mesh => mesh.name.StartsWith(FrontTunnelAssetPrefix, StringComparison.Ordinal))
            .ToDictionary(mesh => mesh.name, mesh => (Object)mesh);
        foreach (var filter in tunnels.GetComponentsInChildren<MeshFilter>())
        {
            Mesh mesh = filter.sharedMesh;
            if (!mesh.name.StartsWith(FrontTunnelAssetPrefix, StringComparison.Ordinal)) continue;
            Mesh persisted = StorePeripheralAsset(mesh, stored);
            filter.sharedMesh = persisted;
            if (filter.TryGetComponent(out MeshCollider collider)) collider.sharedMesh = persisted;
        }
        foreach (var obsolete in stored.Values) Object.DestroyImmediate(obsolete, true);
    }

    private static void AddFrontTunnel(Transform root, Dictionary<string, MapForgeObjectProperties> objects,
        int side, Material road, Dictionary<string, Material> palette)
    {
        string label = side < 0 ? "left" : "right";
        float x = side * FrontTunnelLaneCenter;
        Material concrete = palette["ConcreteDark"];
        Material steel = palette["Steel"];
        Material yellow = palette["Yellow"];
        var tunnel = new GameObject(side < 0 ? "01 Left freight tunnel" : "02 Right freight tunnel").transform;
        tunnel.SetParent(root, false);
        AddTunnelStrip(tunnel, label + " road", road, x, FrontTunnelClearHalfWidth * 2,
            FrontTunnelFloorStations, FrontTunnelRoadHeight, .35f, true);
        AddTunnelStrip(tunnel, label + " roof", concrete, x, FrontTunnelOuterHalfWidth * 2,
            FrontTunnelRoofStations, z => FrontTunnelRoofHeight(z) + .18f, .18f, true);
        foreach (int edge in new[] { -1, 1 })
        {
            float wallX = x + edge * (FrontTunnelOuterHalfWidth + FrontTunnelClearHalfWidth) * .5f;
            float wallWidth = FrontTunnelOuterHalfWidth - FrontTunnelClearHalfWidth;
            AddTunnelStrip(tunnel, label + " cut retaining wall " + edge, concrete, wallX, wallWidth,
                FrontTunnelFloorStations.Where(z => z >= FrontTunnelPortal).ToArray(), _ => 0f, .35f, true,
                z => FrontTunnelRoadHeight(z) - .35f);
            AddTunnelStrip(tunnel, label + " lining " + edge, concrete, wallX, wallWidth,
                FrontTunnelRoofStations.Concat(FrontTunnelFloorStations.Where(z => z <= FrontTunnelPortal))
                    .Distinct().OrderBy(z => z).ToArray(), FrontTunnelRoofHeight, .35f, true,
                z => FrontTunnelRoadHeight(z) - .35f);
            // Mark the buildable bays on the wall, leaving the full eight-metre lane clear.
            float inside = x + edge * FrontTunnelClearHalfWidth;
            TunnelBox(tunnel, "Bay rub rail", steel, inside - edge * .035f, FrontTunnelFloor + .74f,
                FrontTunnelRampFoot - FrontTunnelTrapRows * .5f, .07f, .24f, FrontTunnelTrapRows, false);
            for (int row = 0; row <= FrontTunnelTrapRows; row += 4)
            {
                bool end = row == 0 || row == FrontTunnelTrapRows;
                float z = FrontTunnelRampFoot - row;
                TunnelBox(tunnel, "Bay marker", end ? yellow : palette["White"], inside - edge * .012f,
                    FrontTunnelFloor + 1.22f, z, .024f, end ? .72f : .32f, .14f, false);
                TunnelBox(tunnel, "Rail reflector", yellow, inside - edge * .08f,
                    FrontTunnelFloor + .74f, z, .02f, .12f, .34f, false);
            }
            TunnelBox(tunnel, "Cut guard rail", steel, wallX, .95f, -95f, wallWidth, .12f, 18f);
            for (int z = -86; z >= -104; z -= 2)
                TunnelBox(tunnel, "Guard rail post", steel, wallX, .49f, z, .1f, .98f, .1f);
            for (int band = 0; band < 5; band++)
                TunnelBox(tunnel, "Portal hazard marking", yellow, wallX, .36f + band * .34f,
                    FrontTunnelPortal + .02f, .25f, .13f, .035f, false).transform.localRotation =
                    Quaternion.Euler(0f, 0f, edge * 36f);

            var marker = objects[$"exterior-lane-{label}-{edge}"];
            var line = marker.GetComponentInChildren<Renderer>();
            TrimFrontTunnelMarker(marker, line.bounds.max.z);
            AddTunnelStrip(tunnel, label + " edge " + edge, line.sharedMaterial, marker.transform.position.x, .15f,
                FrontTunnelFloorStations, z => FrontTunnelRoadHeight(z) + .018f, 0f, false);
        }

        var centerline = objects[$"exterior-centerline-{label}--92"].GetComponentInChildren<Renderer>();
        centerline.enabled = false;
        for (int z = -92; z - 1.5f > FrontTunnelReserveEnd; z -= 9)
        {
            var stations = FrontTunnelFloorStations.Where(value => value > z - 1.5f && value < z + 1.5f)
                .Prepend(z - 1.5f).Append(z + 1.5f).ToArray();
            AddTunnelStrip(tunnel, label + " dash " + z, centerline.sharedMaterial, x, .16f, stations,
                value => FrontTunnelRoadHeight(value) + .021f, 0f, false);
        }
        TrimFrontTunnelMarker(objects[$"lane-guide-{label}-0"], -33f);
        AddTunnelNumber(tunnel, x, side, palette["White"], steel);

        TunnelBox(tunnel, "Freight tunnel end wall", steel, x, FrontTunnelFloor + 2.5f,
            FrontTunnelReserveEnd - .06f, 9.6f, 5f, .12f);
        foreach (int sign in new[] { -1, 1 })
        {
            float jamb = x + sign * 3.8f;
            TunnelBox(tunnel, "End frame", concrete, jamb, FrontTunnelFloor + 2.5f,
                FrontTunnelReserveEnd + .06f, .46f, 5f, .12f, false);
            for (int band = 0; band < 6; band++)
                TunnelBox(tunnel, "End warning stripe", yellow, jamb, FrontTunnelFloor + .42f + band * .36f,
                    FrontTunnelReserveEnd + .13f, .42f, .14f, .02f, false).transform.localRotation =
                    Quaternion.Euler(0f, 0f, sign * 32f);
        }
        for (float z = FrontTunnelPortal - 2f; z > FrontTunnelReserveEnd; z -= 5f)
        {
            var fixture = TunnelBox(tunnel, "Recessed utility light", palette["White"], x, FrontTunnelRoofHeight(z) - .025f,
                z, 1.75f, .035f, .17f, false);
            fixture.transform.rotation = Quaternion.LookRotation(new Vector3(0f,
                FrontTunnelRoofHeight(z + .085f) - FrontTunnelRoofHeight(z - .085f), .17f));
            var light = new GameObject("Freight tunnel light").AddComponent<Light>();
            light.transform.SetParent(tunnel, false);
            light.transform.position = new Vector3(x, FrontTunnelRoofHeight(z) - .45f, z);
            light.type = LightType.Point;
            light.range = 12f;
            light.intensity = 3.2f;
            light.color = new Color(.91f, .91f, .82f);
            light.shadows = LightShadows.None;
        }
    }

    private static void AddTunnelNumber(Transform tunnel, float center, int side, Material white, Material steel)
    {
        TunnelBox(tunnel, "Freight bore number plate", steel, center + 3.8f, 3.98f,
            FrontTunnelPortal + .035f, .83f, .30f, .08f, false);
        Digit(center + 3.98f, "abcdef");
        Digit(center + 3.61f, side < 0 ? "bc" : "abdeg");

        void Digit(float x, string segments)
        {
            foreach (var segment in new (char name, float dx, float dy, float w, float h)[]
                     {
                         ('a', 0, .09f, .115f, .021f), ('g', 0, 0, .115f, .021f),
                         ('d', 0, -.09f, .115f, .021f), ('b', .058f, .045f, .021f, .08f),
                         ('c', .058f, -.045f, .021f, .08f), ('f', -.058f, .045f, .021f, .08f),
                         ('e', -.058f, -.045f, .021f, .08f)
                     })
                if (segments.Contains(segment.name))
                    TunnelBox(tunnel, "Painted number", white, x - segment.dx, 3.98f + segment.dy,
                        FrontTunnelPortal + .079f, segment.w, segment.h, .008f, false);
        }
    }

    private static void TrimFrontTunnelMarker(MapForgeObjectProperties marker, float nearZ)
    {
        var t = marker.transform;
        t.position = new Vector3(t.position.x, t.position.y, (nearZ + FrontTunnelRampTop) * .5f);
        t.localScale = new Vector3(t.localScale.x, t.localScale.y, nearZ - FrontTunnelRampTop);
    }

    private static GameObject TunnelBox(Transform parent, string name, Material material,
        float x, float y, float z, float width, float height, float depth, bool collision = true)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.position = new Vector3(x, y, z);
        part.transform.localScale = new Vector3(width, height, depth);
        part.isStatic = true;
        part.GetComponent<Renderer>().sharedMaterial = material;
        if (!collision) Object.DestroyImmediate(part.GetComponent<Collider>());
        return part;
    }

    private static void AddTunnelStrip(Transform parent, string name, Material material, float x, float width,
        float[] stations, Func<float, float> top, float thickness, bool collision, Func<float, float> bottom = null)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (float z in stations)
        {
            float y = top(z);
            vertices.Add(new Vector3(x - width * .5f, y, z));
            vertices.Add(new Vector3(x + width * .5f, y, z));
            float baseY = bottom != null ? bottom(z) : y - thickness;
            vertices.Add(new Vector3(x - width * .5f, baseY, z));
            vertices.Add(new Vector3(x + width * .5f, baseY, z));
        }
        for (int i = 0; i < vertices.Count - 4; i += 4)
        {
            Face(i, i + 4, i + 5, i + 1);
            if (thickness <= 0f) continue;
            Face(i + 2, i + 3, i + 7, i + 6);
            Face(i, i + 2, i + 6, i + 4);
            Face(i + 1, i + 5, i + 7, i + 3);
        }
        if (thickness > 0f)
        {
            Face(0, 1, 3, 2);
            int end = vertices.Count - 4;
            Face(end, end + 2, end + 3, end + 1);
        }
        var mesh = new Mesh { name = FrontTunnelAssetPrefix + name };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.isStatic = true;
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (collision) part.AddComponent<MeshCollider>().sharedMesh = mesh;

        void Face(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }
    }

    private static void WalkFrontTunnel(CharacterController controller, float x)
    {
        WalkWingRoute(controller, "front freight tunnel " + x, new Vector3(x, 0f, -32f),
            new Vector3(x, 0f, FrontTunnelRampTop), new Vector3(x, FrontTunnelFloor, FrontTunnelRampFoot),
            new Vector3(x, FrontTunnelFloor, FrontTunnelSpawn), new Vector3(x, FrontTunnelFloor, FrontTunnelReserveEnd + .5f));
        controller.enabled = false;
        controller.transform.position = new Vector3(x, FrontTunnelFloor + .05f, FrontTunnelReserveEnd + 1f);
        controller.enabled = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 60; i++) controller.Move(new Vector3(0f, -.03f, -.05f));
        if (controller.transform.position.z < FrontTunnelReserveEnd)
            throw new InvalidOperationException("FPS capsule passed the freight tunnel end wall at " + x);
    }

    private static void ValidateFrontTunnelTrapArea(MonsterPathGrid lanes, TrapPlacementGrid road)
    {
        var spike = AssetDatabase.LoadAssetAtPath<TrapDefinition>(GroundSpikeTrapAuthoring.DefinitionPath);
        int width = Mathf.RoundToInt(2f * FrontTunnelLaneHalfWidth);
        if (FrontTunnelTrapRows < 16 || FrontTunnelSpawn + 2f > FrontTunnelRampFoot - FrontTunnelTrapRows ||
            spike == null || !road.TryGetFootprint(spike, out var size) || size.x > width || size.y > FrontTunnelTrapRows)
            throw new InvalidOperationException("Missing tunnel trap area or spawn clearance.");
        foreach (int side in new[] { -1, 1 })
        {
            int placements = 0;
            float left = side * FrontTunnelLaneCenter - FrontTunnelLaneHalfWidth;
            for (int col = 0; col < width; col++)
            for (float z = FrontTunnelReserveEnd + .5f; z < FrontTunnelRampTop; z += 1f)
            {
                Vector3 p = new Vector3(left + col + .5f, FrontTunnelRoadHeight(z), z);
                bool expected = z < FrontTunnelRampFoot && z > FrontTunnelRampFoot - FrontTunnelTrapRows;
                if (!lanes.TryWorldToCell(p, out var cell) || !lanes.IsOpen(cell) ||
                    !road.TryWorldToCell(p, out var tile) || road.IsOpen(tile) != expected ||
                    lanes.Allows(cell, GridPermission.TrapPlacement) != expected ||
                    Mathf.Abs(lanes.CellToWorld(cell).y - p.y) > .01f)
                    throw new InvalidOperationException("Tunnel traversal or placement mask mismatch at " + p);
                if (!expected || col + size.x > width || z + size.y - .5f > FrontTunnelRampFoot) continue;
                if (!road.CanPlaceTrap(tile, spike, out string failure))
                    throw new InvalidOperationException($"Tunnel spike placement failed at {p}: {failure}");
                placements++;
            }
            Debug.Log($"FACILITY_TUNNEL_TRAPS_PASS side={side} grid={width}x{FrontTunnelTrapRows} spikeOrigins={placements} spawnZ={FrontTunnelSpawn}");
        }
    }

    private static void ValidateFrontTunnelGeometry(Dictionary<string, MapForgeObjectProperties> objects)
    {
        if (Mathf.Abs(FrontTunnelRoadHeight(FrontTunnelRampFoot) - FrontTunnelFloor) > .001f)
            throw new InvalidOperationException("The grade must meet the underpass floor.");
        foreach (int side in new[] { -1, 1 })
        {
            string label = side < 0 ? "left" : "right";
            float x = side * FrontTunnelLaneCenter;
            for (int i = 0; i <= FrontTunnelRampSteps; i++)
            {
                float z = FrontTunnelFloorStations[i + 1];
                Vector3 expected = new Vector3(x, FrontTunnelRoadHeight(z), z);
                if (Vector3.Distance(expected, objects[$"route-cargo-{label}-tunnel-{i:00}"].transform.position) > .002f)
                    throw new InvalidOperationException("The cargo route differs from the constructed tunnel grade at " + expected);
                foreach (float dx in new[] { -4.4f, -2f, 0f, 2f, 4.4f })
                    RequireExteriorSupport(expected + Vector3.right * dx);
            }
            foreach (float join in new[] { FrontTunnelRampTop, FrontTunnelPortal, FrontTunnelRampFoot })
            foreach (float offset in new[] { -.05f, 0f, .05f })
                RequireExteriorSupport(new Vector3(x, FrontTunnelRoadHeight(join + offset), join + offset));
            Vector3 spawn = new Vector3(x, FrontTunnelFloor, FrontTunnelSpawn);
            if (Vector3.Distance(objects["enemy-spawn-" + label].transform.position, spawn + Vector3.up * .08f) > .002f ||
                Vector3.Distance(objects["route-cargo-" + label + "-start"].transform.position, spawn) > .002f)
                throw new InvalidOperationException("Front ground spawn must begin inside the freight tunnel: " + label);
            for (float z = FrontTunnelPortal - .01f; z > FrontTunnelReserveEnd; z -= .5f)
            foreach (float dx in new[] { -FrontTunnelLaneHalfWidth, 0f, FrontTunnelLaneHalfWidth })
            {
                var point = new Vector3(x + dx, FrontTunnelRoadHeight(z), z);
                RequireExteriorSupport(point);
                if (!Physics.Raycast(point + Vector3.up * .1f, Vector3.up, out var roof,
                        FrontTunnelRoofHeight(z) - FrontTunnelFloor + .1f, ~0,
                        QueryTriggerInteraction.Ignore) || Mathf.Abs(roof.point.y - FrontTunnelRoofHeight(z)) > .02f)
                    throw new InvalidOperationException("Missing or obstructed freight tunnel clearance at " + point);
            }
        }
        Debug.Log(FormattableString.Invariant($"FACILITY_FRONT_TUNNEL_GEOMETRY_PASS: two {FrontTunnelRampTop - FrontTunnelRampFoot:F1} m slopes, grade={FrontTunnelGrade:P2}, floor={FrontTunnelFloor:F4} m, five-width support and eased joins passed."));
    }

    [MenuItem("MapForge/Preview Facility Front Tunnel Slopes")]
    public static void RenderFacilityFrontTunnelPreview()
    {
        ValidateSavedScene();
        string output = Path.Combine(OutputDirectory, "front-tunnels");
        RenderFrontTunnelViews(output);
        Debug.Log("FACILITY_FRONT_TUNNEL_PREVIEW_PASS " + output);
    }

    private static void RenderFrontTunnelViews(string output)
    {
        Directory.CreateDirectory(output);
        var camera = Camera.main;
        var target = new RenderTexture(1600, 1000, 24);
        var previous = RenderTexture.active;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        float fov = camera.fieldOfView;
        bool orthographic = camera.orthographic;
        float size = camera.orthographicSize;
        float near = camera.nearClipPlane;
        RenderTexture formerTarget = camera.targetTexture;
        try
        {
            camera.targetTexture = target;
            camera.orthographic = true;
            camera.orthographicSize = 41f;
            RenderShot(camera, target, new Vector3(0f, 85f, -105f), new Vector3(0f, 0f, -105f),
                "01-front.png", Vector3.forward, output);
            camera.orthographic = false;
            camera.fieldOfView = 55f;
            RenderShot(camera, target, new Vector3(-24f, 1.7f, -33f), new Vector3(-24f, 1f, -104f), "02-west-door.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-14f, 8f, -81f), new Vector3(-24f, 0f, -103f), "03-cut-and-portal.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-24f, FrontTunnelFloor + 1.65f, -131f), new Vector3(-24f, -2.5f, -104f), "04-tunnel-outlook.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-24f, FrontTunnelRoadHeight(-112f) + 1.65f, -112f),
                new Vector3(-24f, FrontTunnelFloor + .6f, FrontTunnelSpawn), "05-tunnel-interior.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(14f, 8f, -81f), new Vector3(24f, -1f, -103f), "07-east-cut-and-portal.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-24f, 1.7f, -86f), new Vector3(-24f, FrontTunnelRoadHeight(-104f) + 1f, -104f), "08-slope-player-view.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(24f, FrontTunnelFloor + 1.65f, FrontTunnelSpawn),
                new Vector3(24f, FrontTunnelFloor + 1f, FrontTunnelRampFoot), "09-spawn-outlook.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-8f, 12f, -148f), new Vector3(-24f, 0f, -126f), "10-underpass.png", outputDirectory: output);
            RenderFrontTunnelGrid(camera, target, output);
            RenderFrontTunnelSection(camera, target, output);
        }
        finally
        {
            camera.targetTexture = formerTarget;
            camera.fieldOfView = fov;
            camera.orthographic = orthographic;
            camera.orthographicSize = size;
            camera.nearClipPlane = near;
            camera.transform.SetPositionAndRotation(position, rotation);
            RenderTexture.active = previous;
            Object.DestroyImmediate(target);
        }
    }

    private static void RenderFrontTunnelGrid(Camera camera, RenderTexture target, string output)
    {
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var grid = world.GetComponentsInChildren<TrapPlacementGrid>().Single(item => item.IsInterceptionRoad &&
            Mathf.Abs(item.PlacementHeight - TrapGridAuthoring.SurfaceOffset - FrontTunnelFloor) < .01f);
        var spawn = world.GetComponentsInChildren<EnemySpawnPoint>().Single(item =>
            item.GetComponent<MapForgeObjectProperties>().objectId == "enemy-spawn-left");
        var overlay = new GameObject("Temporary tunnel grid preview");
        var material = new Material(Shader.Find("Sprites/Default"));
        try
        {
            // The overlay follows the saved mask, not the design rectangle.
            for (int row = 0; row < grid.Rows; row++)
            for (int col = 0; col < grid.Columns; col++)
            {
                var cell = new Vector2Int(col, row);
                if (!grid.IsOpen(cell)) continue;
                Vector3 center = grid.CellToWorld(cell);
                if (center.x < 0f) Outline(center, Vector2.one * grid.CellSize, new Color(.12f, .92f, .76f));
            }
            Outline(spawn.transform.position, spawn.GroundSpawnAreaSize, new Color(1f, .52f, .1f));
            camera.orthographic = true;
            camera.orthographicSize = 6.8f;
            // Clip through the ceiling for a true-scale plan, with the factory to the right.
            camera.nearClipPlane = 7f;
            RenderShot(camera, target, new Vector3(-24f, 4f, -132.5f), new Vector3(-24f, FrontTunnelFloor, -132.5f),
                "11-trap-grid.png", Vector3.left, output);
        }
        finally
        {
            Object.DestroyImmediate(overlay);
            Object.DestroyImmediate(material);
        }

        void Outline(Vector3 center, Vector2 size, Color color)
        {
            var line = new GameObject("Overlay").AddComponent<LineRenderer>();
            line.transform.SetParent(overlay.transform, false);
            line.sharedMaterial = material;
            line.loop = true;
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = .035f;
            line.positionCount = 4;
            Vector3 a = Vector3.right * (size.x * .5f), b = Vector3.forward * (size.y * .5f);
            center.y = FrontTunnelFloor + .06f;
            line.SetPositions(new[] { center - a - b, center + a - b, center + a + b, center - a + b });
        }
    }

    private static void RenderFrontTunnelSection(Camera camera, RenderTexture target, string output)
    {
        var world = GameObject.Find(MapForgeWorldImporter.RootName).transform;
        var scenery = world.Find(PeripheralSceneryName);
        var roads = scenery.Find("Terrain and district roads");
        var hidden = scenery.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled).ToList();
        Transform tunnels = world.Find(FrontTunnelRoot);
        hidden.AddRange(tunnels.Find(FrontTunnelYard).GetComponentsInChildren<Renderer>());
        hidden.AddRange(tunnels.GetComponentsInChildren<Renderer>().Where(r => r.enabled &&
            (r.name.Contains(" lining ") || r.name.Contains(" cut retaining wall ") || r.name == "Bay rub rail" ||
             r.name == "Bay marker" || r.name == "Rail reflector" || r.bounds.center.x > 0f)));
        CameraClearFlags clear = camera.clearFlags;
        Color background = camera.backgroundColor;
        var section = new GameObject("Temporary underpass section");
        try
        {
            foreach (Renderer renderer in hidden) renderer.enabled = false;
            var road = roads.Find("Front distributor").GetComponent<Renderer>();
            Bounds bounds = road.bounds;
            // The pavement is viewed along its length. Show its exposed cut face at the clip plane.
            TunnelBox(section.transform, "Temporary highway section", road.sharedMaterial,
                -24.1f, FrontBridgeRoadTop - .2f, bounds.center.z, .15f, .4f, bounds.size.z, false);
            var palette = AssetDatabase.LoadAllAssetsAtPath(PeripheralAssetPath).OfType<Material>()
                .ToDictionary(material => material.name);
            TunnelBox(section.transform, "Trap footprint", palette["Green"], -24.1f, FrontTunnelFloor + .12f,
                FrontTunnelRampFoot - FrontTunnelTrapRows * .5f, .15f, .24f, FrontTunnelTrapRows, false);
            TunnelBox(section.transform, "Spawn footprint", palette["Yellow"], -24.1f, FrontTunnelFloor + .12f,
                FrontTunnelSpawn, .15f, .24f, 4f, false);
            camera.orthographic = true;
            camera.orthographicSize = 21f;
            // Expose the side faces of the actual road and roof meshes after hiding the lining.
            camera.nearClipPlane = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.75f, .79f, .81f);
            RenderShot(camera, target, new Vector3(-14f, -1f, -117f), new Vector3(-24f, -1f, -117f),
                "06-highway-section.png", outputDirectory: output);
        }
        finally
        {
            Object.DestroyImmediate(section);
            camera.clearFlags = clear;
            camera.backgroundColor = background;
            foreach (Renderer renderer in hidden) renderer.enabled = true;
        }
    }
}
