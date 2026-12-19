using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class DoubleLayerFacilityAuthoring
{
    private const float FrontTunnelRampTop = -86f;
    private const float FrontTunnelRampFoot = -95f;
    private const float FrontTunnelPortal = -104f;
    private const float FrontTunnelSpawn = -107f;
    private const float FrontTunnelGrate = -114f;
    private const float FrontTunnelFloor = -1.5f;
    private const float FrontTunnelRoadNear = -125f;
    private const float FrontTunnelReserveEnd = -148f;
    private const float FrontTunnelDeepFloor = -6.6f;
    private const float FrontTunnelLaneCenter = 24f;
    private const float FrontTunnelLaneHalfWidth = 4f;
    private const float FrontTunnelClearHalfWidth = 4.5f;
    private const float FrontTunnelOuterHalfWidth = 4.8f;
    private const int FrontTunnelRampSteps = 90;
    private const string FrontTunnelRoot = "Front Service Tunnels";
    private const string FrontTunnelYard = "Slotted Yard Slab";
    private const string FrontTunnelAssetPrefix = "Front tunnel - ";

    private static readonly float[] FrontTunnelFloorStations = Enumerable.Range(0, FrontTunnelRampSteps + 1)
        .Select(i => Mathf.Lerp(FrontTunnelRampTop, FrontTunnelRampFoot, i / (float)FrontTunnelRampSteps))
        .Reverse().Prepend(FrontTunnelGrate).ToArray();

    private static float FrontTunnelRoadHeight(float z)
    {
        float s = Mathf.Clamp(FrontTunnelRampTop - z, 0f, 9f);
        if (s <= 1f) return -3f * s * s / 32f;
        if (s <= 8f) return -3f * (s - .5f) / 16f;
        return FrontTunnelFloor + 3f * (9f - s) * (9f - s) / 32f;
    }

    private static float FrontTunnelRoofHeight(float z) =>
        Mathf.Lerp(3.5f, 3.9f, Mathf.InverseLerp(-106f, FrontTunnelPortal, z));

    private static float FrontTunnelDistanceHeight(float z) =>
        Mathf.Lerp(FrontTunnelDeepFloor, FrontTunnelFloor, Mathf.InverseLerp(FrontTunnelRoadNear, FrontTunnelGrate, z));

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
        float[] roofStations = { FrontTunnelGrate, -106f, FrontTunnelPortal };
        AddTunnelStrip(tunnel, label + " roof", concrete, x, FrontTunnelOuterHalfWidth * 2,
            roofStations, z => FrontTunnelRoofHeight(z) + .18f, .18f, true);
        foreach (int edge in new[] { -1, 1 })
        {
            float wallX = x + edge * (FrontTunnelOuterHalfWidth + FrontTunnelClearHalfWidth) * .5f;
            float wallWidth = FrontTunnelOuterHalfWidth - FrontTunnelClearHalfWidth;
            TunnelBox(tunnel, "Cut retaining wall", concrete, wallX, -.9f, -95f, wallWidth, 1.8f, 18f);
            TunnelBox(tunnel, "Freight tunnel sidewall", concrete, wallX, 1.12f, -109f, wallWidth, 5.96f, 10f);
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
        foreach (int z in new[] { -92, -101, -110 })
        {
            var stations = FrontTunnelFloorStations.Where(value => value > z - 1.5f && value < z + 1.5f)
                .Prepend(z - 1.5f).Append(z + 1.5f).ToArray();
            AddTunnelStrip(tunnel, label + " dash " + z, centerline.sharedMaterial, x, .16f, stations,
                value => FrontTunnelRoadHeight(value) + .021f, 0f, false);
        }
        TrimFrontTunnelMarker(objects[$"lane-guide-{label}-0"], -33f);
        AddTunnelNumber(tunnel, x, side, palette["White"], steel);

        const float spacing = .25f;
        for (int i = -17; i <= 17; i++)
            TunnelBox(tunnel, "Grate bar", steel, x + i * spacing, 1f, FrontTunnelGrate - .06f, .06f, 5f, .12f);
        foreach (float y in new[] { -1.28f, .5f, 2.5f, 3.38f })
            TunnelBox(tunnel, "Grate crossbar", steel, x, y, FrontTunnelGrate - .06f, 9f, .12f, .12f);
        foreach (float z in new[] { -105.2f, -109.6f, -113.3f })
        {
            TunnelBox(tunnel, "Recessed utility light", palette["White"], x, FrontTunnelRoofHeight(z),
                z, 1.75f, .015f, .17f, false);
            var light = new GameObject("Freight tunnel light").AddComponent<Light>();
            light.transform.SetParent(tunnel, false);
            light.transform.position = new Vector3(x, FrontTunnelRoofHeight(z) - .18f, z);
            light.type = LightType.Point;
            light.range = 10f;
            light.intensity = 2.2f;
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
        float[] stations, Func<float, float> top, float thickness, bool collision)
    {
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (float z in stations)
        {
            float y = top(z);
            vertices.Add(new Vector3(x - width * .5f, y, z));
            vertices.Add(new Vector3(x + width * .5f, y, z));
            vertices.Add(new Vector3(x - width * .5f, y - thickness, z));
            vertices.Add(new Vector3(x + width * .5f, y - thickness, z));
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
            new Vector3(x, FrontTunnelFloor, FrontTunnelGrate + .5f));
        controller.enabled = false;
        controller.transform.position = new Vector3(x, FrontTunnelFloor + .05f, FrontTunnelGrate + 1f);
        controller.enabled = true;
        Physics.SyncTransforms();
        for (int i = 0; i < 60; i++) controller.Move(new Vector3(0f, -.03f, -.05f));
        if (controller.transform.position.z < FrontTunnelGrate)
            throw new InvalidOperationException("FPS capsule passed the freight tunnel grate at " + x);
    }

    private static void ValidateFrontTunnelGeometry(Dictionary<string, MapForgeObjectProperties> objects)
    {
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
            }
            Vector3 spawn = new Vector3(x, FrontTunnelFloor, FrontTunnelSpawn);
            if (Vector3.Distance(objects["enemy-spawn-" + label].transform.position, spawn + Vector3.up * .08f) > .002f ||
                Vector3.Distance(objects["route-cargo-" + label + "-start"].transform.position, spawn) > .002f)
                throw new InvalidOperationException("Front ground spawn must begin inside the freight tunnel: " + label);
            foreach (float z in new[] { FrontTunnelPortal - .01f, FrontTunnelSpawn, FrontTunnelGrate + .1f })
            foreach (float dx in new[] { -FrontTunnelLaneHalfWidth, 0f, FrontTunnelLaneHalfWidth })
            {
                var point = new Vector3(x + dx, FrontTunnelFloor, z);
                RequireExteriorSupport(point);
                if (!Physics.Raycast(point + Vector3.up * .1f, Vector3.up, out var roof, 5.5f, ~0,
                        QueryTriggerInteraction.Ignore) || Mathf.Abs(roof.point.y - FrontTunnelRoofHeight(z)) > .02f)
                    throw new InvalidOperationException("Missing or obstructed freight tunnel clearance at " + point);
            }
            if (Physics.Raycast(new Vector3(x, FrontTunnelDeepFloor + .5f, -131f), Vector3.up,
                    9f, ~0, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("The tunnel extension beneath the public road must remain scenery.");
        }
        Debug.Log("FACILITY_FRONT_TUNNEL_GEOMETRY_PASS: two 9 m welded slopes, 5.4 m portal clearance, 5 m freight tunnel clearance.");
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
            RenderShot(camera, target, new Vector3(-24f, .2f, -112.5f), new Vector3(-24f, 1f, -95f), "04-tunnel-outlook.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-24f, -.25f, -111f), new Vector3(-24f, -2.7f, -122f), "05-grate.png", outputDirectory: output);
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

    private static void RenderFrontTunnelSection(Camera camera, RenderTexture target, string output)
    {
        var world = GameObject.Find(MapForgeWorldImporter.RootName).transform;
        var scenery = world.Find(PeripheralSceneryName);
        var roads = scenery.Find("Terrain and district roads");
        var hidden = scenery.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled &&
                (!renderer.name.StartsWith("Freight tunnel extensions", StringComparison.Ordinal) ||
                 renderer.name.EndsWith("shell", StringComparison.Ordinal)))
            .ToList();
        Transform tunnels = world.Find(FrontTunnelRoot);
        hidden.AddRange(tunnels.Find(FrontTunnelYard).GetComponentsInChildren<Renderer>());
        CameraClearFlags clear = camera.clearFlags;
        Color background = camera.backgroundColor;
        GameObject roadSection = null;
        try
        {
            foreach (Renderer renderer in hidden) renderer.enabled = false;
            var road = roads.Find("Front distributor").GetComponent<Renderer>();
            Bounds bounds = road.bounds;
            // The pavement is viewed along its length. Show its exposed cut face at the clip plane.
            roadSection = TunnelBox(tunnels, "Temporary highway section", road.sharedMaterial,
                -24.1f, bounds.center.y, bounds.center.z, .15f, bounds.size.y, bounds.size.z, false);
            camera.orthographic = true;
            camera.orthographicSize = 20f;
            camera.nearClipPlane = 10f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.17f, .19f, .22f);
            RenderShot(camera, target, new Vector3(-14f, 1f, -117f), new Vector3(-24f, 1f, -117f),
                "06-highway-section.png", outputDirectory: output);
        }
        finally
        {
            if (roadSection != null) Object.DestroyImmediate(roadSection);
            camera.clearFlags = clear;
            camera.backgroundColor = background;
            foreach (Renderer renderer in hidden) renderer.enabled = true;
        }
    }
}
