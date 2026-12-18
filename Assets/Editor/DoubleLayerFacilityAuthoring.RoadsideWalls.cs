using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string RoadsideWallRootName = "Facility Roadside Wall Trap Panels";
    private const string CenterRoadPlatformPrefix = "exterior-defense-";
    private const string CenterRoadWallPrefix = "Platform Wall Trap Grid - ";
    private const float CenterRoadPlatformHeight = 2f;
    private const string RoadsideWallOutput = "roadside-wall-panels";
    private const float RoadsideWallThickness = .28f;
    private const float RoadsideWallHeight = 2.5f;
    private const float RoadsideWallGridBase = .37f;
    private const int RoadsideWallRows = 2;
    private const float SideRoadsideWallSetback = 3f;
    private const int SideRoadsideWallColumns = 4;
    private static readonly (string name, int columns, Vector3 bottom, Vector3 normal)[] RoadsideWalls =
    {
        // Keep the cross-approach at z = 116 clear for the service road.
        ("Rear West Ramp Outer", 4, new Vector3(-35.2f, 0f, 112.8f), Vector3.right),
        ("Rear West Ramp Inner", 4, new Vector3(-21.7f, 0f, 112.8f), Vector3.left),
        ("Rear East Ramp Inner", 4, new Vector3(21.7f, 0f, 112.8f), Vector3.right),
        ("Rear East Ramp Outer", 4, new Vector3(35.2f, 0f, 112.8f), Vector3.left)
    };

    private static IEnumerable<(string name, int columns, Vector3 bottom, Vector3 normal)> GetRoadsideWalls(Transform world)
    {
        foreach (var wall in RoadsideWalls) yield return wall;

        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true);
        foreach (var (prefix, roadId, x) in new[]
        {
            ("West Intake Approach", "wing-left-exterior-approach", -87f),
            ("East Workshop Approach", "wing-right-exterior-approach", 87f)
        })
        {
            var approach = markers.Single(marker => marker.objectId == roadId).GetComponentInChildren<BoxCollider>();
            yield return SideRoadsideWall(prefix + " South", approach, x, Vector3.forward);
            yield return SideRoadsideWall(prefix + " North", approach, x, Vector3.back);
        }
    }

    private static (string name, int columns, Vector3 bottom, Vector3 normal) SideRoadsideWall(
        string name, BoxCollider approach, float x, Vector3 normal)
    {
        Vector3 bottom = new Vector3(x, 0f, SideLaneZ) - normal * (SideLaneHalfWidth + SideRoadsideWallSetback);
        // Seat the upright plate just below the ramp at its downhill end so the base has no gap.
        float halfWidth = SideRoadsideWallColumns * .5f + .12f;
        float downhillX = x + Mathf.Sign(x) * halfWidth;
        var ray = new Ray(new Vector3(downhillX, 4f, bottom.z), Vector3.down);
        if (!approach || !approach.Raycast(ray, out var hit, 8f))
            throw new InvalidOperationException("Missing approach ramp beneath " + name);
        bottom.y = hit.point.y - .015f;
        return (name, SideRoadsideWallColumns, bottom, normal);
    }

    [MenuItem("MapForge/Update Double Layer Facility Roadside Wall Panels")]
    public static void UpdateFacilityRoadsideWallPanels()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating roadside wall panels.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        if (world == null) throw new InvalidOperationException("Facility scene has no MapForgeWorld root.");

        string backup = Path.Combine(OutputDirectory, RoadsideWallOutput, "backup",
            DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backup);
        File.Copy(ScenePath, Path.Combine(backup, Path.GetFileName(ScenePath)));
        File.Copy(ScenePath + ".meta", Path.Combine(backup, Path.GetFileName(ScenePath) + ".meta"));

        UpdateCenterRoadPlatforms(world);
        CreateFacilityRoadsideWallPanels(world.transform);
        Physics.SyncTransforms();
        RebindApprovedAfterThunder(scene);
        ValidateFacilityGeometry(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save facility roadside wall panels.");
        AssetDatabase.SaveAssets();
    }

    private static bool IsCenterRoadPlatform(string id) => id.StartsWith(CenterRoadPlatformPrefix, StringComparison.Ordinal);

    private static bool IsRoadDefensePlatform(string id) =>
        IsCenterRoadPlatform(id) || id.StartsWith(FlankPlatformPrefix, StringComparison.Ordinal);

    [MenuItem("MapForge/Update Double Layer Facility Center Road Platform Grids")]
    public static void UpdateFacilityCenterRoadPlatformGrids()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating the platform grids.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>(true).ToDictionary(grid => grid.name);
        Physics.SyncTransforms();
        foreach (var platform in world.GetComponentsInChildren<MapForgeObjectProperties>(true)
                     .Where(marker => IsCenterRoadPlatform(marker.objectId)))
        {
            var grid = grids["TrapPlacementGrid_" + platform.objectId];
            CreateFacilityDefenseGrid(grid.transform.parent, lanes, platform, grid);
        }
        ValidateFacilityGeometry(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save facility platform grids.");
    }

    private static void UpdateCenterRoadPlatforms(GameObject world)
    {
        var document = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath));
        var nodes = document.objects.ToDictionary(node => node.id);
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true);
        var yard = markers.Single(marker => marker.objectId == "exterior-yard").transform;
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        var oldGrids = world.GetComponentsInChildren<TrapPlacementGrid>(true)
            .Where(grid => grid.name.StartsWith("TrapPlacementGrid_" + CenterRoadPlatformPrefix, StringComparison.Ordinal));
        foreach (var grid in oldGrids) UnityEngine.Object.DestroyImmediate(grid.gameObject);
        foreach (var marker in markers.Where(marker => IsCenterRoadPlatform(marker.objectId) ||
                     marker.objectId.StartsWith("exterior-pad-mark-", StringComparison.Ordinal)))
            UnityEngine.Object.DestroyImmediate(marker.gameObject);

        var platforms = new List<MapForgeObjectProperties>();
        var prefabCache = new Dictionary<string, GameObject>();
        foreach (var node in document.objects.Where(node => IsCenterRoadPlatform(node.id)))
        {
            var platform = MapForgeSceneOrganization.CreateHierarchyNode(node, yard, document.name, out var geometry);
            MapForgeSceneOrganization.ApplyNodeTransform(node, platform, geometry, nodes);
            MapForgeSceneOrganization.ApplyUnityMapping(node, platform, geometry, null, prefabCache);
            platforms.Add(platform.GetComponent<MapForgeObjectProperties>());
        }

        Physics.SyncTransforms();
        Bounds centralGridBounds = FacilityCentralGridBounds(markers.Where(marker => marker != null)
            .ToDictionary(marker => marker.objectId));
        centralGridBounds.Encapsulate(Vector3.left * 76f);
        centralGridBounds.Encapsulate(Vector3.right * 76f);
        foreach (var platform in platforms)
            CreateFacilityDefenseGrid(lanes.transform.parent, lanes, platform, centralGridBounds: centralGridBounds);
    }

    private static IEnumerable<(string name, BoxCollider support, int columns, Vector3 origin, Vector3 normal)>
        GetRoadDefensePlatformWalls(Transform world, bool flankOnly = false)
    {
        foreach (var platform in world.GetComponentsInChildren<MapForgeObjectProperties>(true)
                     .Where(marker => IsRoadDefensePlatform(marker.objectId)))
        {
            if (flankOnly && IsCenterRoadPlatform(platform.objectId)) continue;
            var support = platform.GetComponentInChildren<BoxCollider>();
            if (!support || !support.enabled)
                throw new InvalidOperationException("Missing solid road platform: " + platform.objectId);
            Bounds bounds = support.bounds;
            int columns = Mathf.FloorToInt(bounds.size.z + .001f);
            foreach (int sign in new[] { -1, 1 })
            {
                if (!IsCenterRoadPlatform(platform.objectId) && sign == Mathf.Sign(bounds.center.x)) continue;
                var origin = new Vector3(bounds.center.x + sign * bounds.extents.x, bounds.min.y,
                    bounds.center.z + sign * columns * .5f);
                yield return (CenterRoadWallPrefix + platform.objectId + (sign < 0 ? " West" : " East"),
                    support, columns, origin, Vector3.right * sign);
            }
        }
    }

    private static void ValidateCenterRoadPlatformLayout(Dictionary<string, MapForgeObjectProperties> objects)
    {
        var bridge = UnityEngine.Object.FindFirstObjectByType<AlphaStriker.Cinematics.AfterThunderScenery>()?
            .items.SingleOrDefault(item => item.key == "Bridge/Structure/01")?.instance;
        if (!bridge || objects.Keys.Count(IsCenterRoadPlatform) != 4)
            throw new InvalidOperationException("Expected four center road platforms and the existing bridge.");

        var piers = bridge.GetComponentsInChildren<Renderer>(true).Where(renderer => renderer.name == "Pier foundation")
            .OrderBy(renderer => renderer.bounds.center.x).ToArray();
        if (piers.Length != 2) throw new InvalidOperationException("Expected two existing front bridge piers.");
        for (int i = 0; i < piers.Length; i++)
        {
            string side = i == 0 ? "left" : "right";
            Bounds pier = piers[i].bounds;
            Bounds outer = PlatformBounds(side, "outer");
            Bounds inner = PlatformBounds(side, "inner");
            if (outer.max.z > pier.min.z || inner.min.z < pier.max.z ||
                pier.center.x < outer.min.x || pier.center.x > outer.max.x ||
                pier.center.x < inner.min.x || pier.center.x > inner.max.x)
                throw new InvalidOperationException("The bridge pier must separate the " + side + " platforms.");
        }

        Bounds PlatformBounds(string side, string section)
        {
            var platform = objects[$"{CenterRoadPlatformPrefix}{side}-{section}"];
            var box = platform.GetComponentInChildren<BoxCollider>();
            if (!box || !box.enabled || box.isTrigger || !box.gameObject.isStatic ||
                Mathf.Abs(box.bounds.min.y) > .01f || Mathf.Abs(box.bounds.max.y - CenterRoadPlatformHeight) > .01f ||
                Mathf.Abs(box.bounds.size.z - 20f) > .01f)
                throw new InvalidOperationException("Invalid 2 m tall center road platform: " + platform.objectId);
            return box.bounds;
        }
    }

    private static bool IsFacilityRoadsideWallGrid(TrapPlacementGrid grid, Transform world)
    {
        Transform root = world.Find(RoadsideWallRootName);
        return root != null && grid.transform.IsChildOf(root);
    }

    private static void CreateFacilityRoadsideWallPanels(Transform world)
    {
        Physics.SyncTransforms();
        var walls = GetRoadsideWalls(world).ToArray();
        Material orange = LoadRoadsideWallMaterial("Roadside Trap Panel Orange", new Color32(255, 126, 26, 255));
        Material trim = LoadRoadsideWallMaterial("Roadside Trap Panel Trim", new Color32(49, 56, 62, 255));
        Transform previous = world.Find(RoadsideWallRootName);
        if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
        Transform root = new GameObject(RoadsideWallRootName).transform;
        root.SetParent(world, false);

        UpdateRoadDefensePlatformWalls(world, root);

        foreach (var (name, columns, bottom, normal) in walls)
        {
            Transform panel = new GameObject(name).transform;
            panel.SetParent(root, false);
            panel.SetPositionAndRotation(bottom, Quaternion.LookRotation(normal, Vector3.up));
            panel.gameObject.isStatic = true;
            float width = columns + .24f;

            var support = panel.gameObject.AddComponent<BoxCollider>();
            support.center = Vector3.up * (RoadsideWallHeight * .5f);
            support.size = new Vector3(width, RoadsideWallHeight, RoadsideWallThickness);
            AddRoadsideWallVisual(panel, "Orange mounting plate", orange, RoadsideWallGridBase - .06f,
                RoadsideWallHeight - .09f, width - .12f, RoadsideWallThickness);
            AddRoadsideWallVisual(panel, "Base rail", trim, 0f, RoadsideWallGridBase - .06f, width, RoadsideWallThickness);
            AddRoadsideWallVisual(panel, "Top rail", trim, RoadsideWallHeight - .09f, RoadsideWallHeight,
                width, RoadsideWallThickness + .02f);

            var grid = new GameObject("Wall Trap Grid - " + name).AddComponent<TrapPlacementGrid>();
            grid.transform.SetParent(panel, false);
            grid.transform.localPosition = new Vector3(-columns * .5f, RoadsideWallGridBase, RoadsideWallThickness * .5f);
            ConfigureRoadsideWallGrid(grid, columns, support);
        }
    }

    private static void UpdateRoadDefensePlatformWalls(Transform world, Transform root, bool flankOnly = false)
    {
        foreach (var (name, support, columns, origin, normal) in GetRoadDefensePlatformWalls(world, flankOnly))
        {
            var grid = root.Find(name)?.GetComponent<TrapPlacementGrid>();
            if (grid == null)
            {
                grid = new GameObject(name).AddComponent<TrapPlacementGrid>();
                grid.transform.SetParent(root, false);
            }
            grid.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(normal, Vector3.up));
            ConfigureRoadsideWallGrid(grid, columns, support);
        }
    }

    private static void ConfigureRoadsideWallGrid(TrapPlacementGrid grid, int columns, BoxCollider support)
    {
        grid.ConfigureLayout(columns, RoadsideWallRows, 1f, 0f,
            Enumerable.Repeat(true, columns * RoadsideWallRows).ToArray(),
            TrapPlacementGrid.SurfaceKind.Ground, TrapMountType.Wall, support);
    }

    private static Transform AddRoadsideWallVisual(Transform panel, string name, Material material,
        float bottom, float top, float width, float depth, float offset = 0f)
    {
        GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visual.name = name;
        visual.isStatic = true;
        UnityEngine.Object.DestroyImmediate(visual.GetComponent<BoxCollider>());
        visual.transform.SetParent(panel, false);
        visual.transform.localPosition = new Vector3(offset, (top + bottom) * .5f, 0f);
        visual.transform.localScale = new Vector3(width, top - bottom, depth);
        visual.GetComponent<Renderer>().sharedMaterial = material;
        return visual.transform;
    }

    private static Material LoadRoadsideWallMaterial(string name, Color color)
    {
        string path = "Assets/Materials/" + name.Replace(' ', '_') + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP/Lit shader is unavailable for roadside wall panels.");
        material = new Material(shader) { name = name, color = color };
        material.SetFloat("_Smoothness", .28f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void ValidateFacilityRoadsideWallPanels(Transform world, TrapPlacementGrid[] grids)
    {
        Physics.SyncTransforms();
        var walls = GetRoadsideWalls(world).ToArray();
        var platformWalls = GetRoadDefensePlatformWalls(world).ToArray();
        Transform root = world.Find(RoadsideWallRootName);
        int expected = walls.Length + platformWalls.Length;
        if (root == null || root.childCount != expected || grids.Length != expected || platformWalls.Length != 12)
            throw new InvalidOperationException("Facility roadside wall panel count mismatch.");

        var flamethrower = AssetDatabase.LoadAssetAtPath<TrapDefinition>(FlamethrowerTrapAuthoring.DefinitionPath);
        if (flamethrower == null || flamethrower.MountType != TrapMountType.Wall)
            throw new InvalidOperationException("Facility roadside panels require the wall flamethrower definition.");
        int cells = 0;
        foreach (var (name, columns, bottom, normal) in walls)
        {
            Transform panel = root.Find(name);
            var grid = panel != null ? panel.GetComponentInChildren<TrapPlacementGrid>() : null;
            if (grid == null || !grids.Contains(grid) ||
                grid.SupportCollider == null || grid.SupportCollider.transform != panel || !panel.gameObject.isStatic ||
                (panel.position - bottom).sqrMagnitude > .0001f)
                throw new InvalidOperationException("Invalid facility roadside wall panel: " + name);
            cells += ValidateWallGrid(grid, columns, normal);
        }
        int platformCells = 0;
        foreach (var (name, support, columns, origin, normal) in platformWalls)
        {
            var grid = root.Find(name)?.GetComponent<TrapPlacementGrid>();
            if (grid == null || !grids.Contains(grid) || grid.SupportCollider != support ||
                Vector3.Distance(grid.transform.position, origin) > .01f)
                throw new InvalidOperationException("Invalid road defense platform wall: " + name);
            platformCells += ValidateWallGrid(grid, columns, normal);
        }
        Debug.Log($"FACILITY_ROAD_PLATFORMS_PASS: eight {CenterRoadPlatformHeight} m platforms, {platformWalls.Length} wall grids and {platformCells} open cells facing the three front lanes.");
        Debug.Log($"FACILITY_ROADSIDE_WALLS_PASS: {walls.Length} panels, {cells} open 1m wall cells in two rows, full-height flamethrower fits across every panel.");

        int ValidateWallGrid(TrapPlacementGrid grid, int columns, Vector3 normal)
        {
            if (grid.Columns != columns || grid.Rows != RoadsideWallRows || Mathf.Abs(grid.CellSize - 1f) > .001f ||
                Vector3.Dot(grid.SurfaceNormal, normal) < .999f)
                throw new InvalidOperationException("Invalid wall grid layout: " + grid.name);
            for (int x = 0; x < columns; x++)
            for (int y = 0; y < RoadsideWallRows; y++)
            {
                var cell = new Vector2Int(x, y);
                Vector3 center = grid.CellToWorld(cell);
                if (!grid.IsOpen(cell) || !grid.HasSurfaceSupport(cell, Vector2Int.one, null, out _) ||
                    !Physics.Raycast(center + normal * .75f, -normal, out var hit, .8f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider != grid.SupportCollider ||
                    Vector3.Dot(hit.normal, normal) < .999f)
                    throw new InvalidOperationException("Blocked or unsupported wall trap cell: " + grid.name + cell);
            }
            if (!grid.TryGetFootprint(flamethrower, out var footprint) || footprint.y != RoadsideWallRows)
                throw new InvalidOperationException("Roadside wall grid cannot host the full-height trap: " + grid.name);
            for (int x = 0; x <= columns - footprint.x; x++)
            {
                if (!grid.CanPlaceTrap(new Vector2Int(x, 0), flamethrower, out string failure))
                    throw new InvalidOperationException($"Flamethrower placement blocked on {grid.name}, column {x}: {failure}");
            }
            return columns * RoadsideWallRows;
        }
    }

    [MenuItem("MapForge/Preview Double Layer Facility Roadside Wall Panels")]
    public static void RenderFacilityRoadsideWallPreview()
    {
        ValidateSavedScene();
        string output = Path.Combine(OutputDirectory, RoadsideWallOutput, "preview", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(output);
        Camera camera = Camera.main;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        float fieldOfView = camera.fieldOfView;
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        var target = new RenderTexture(1280, 800, 24);
        TrapInstance installed = null;
        try
        {
            camera.targetTexture = target;
            camera.fieldOfView = 50f;
            RenderShot(camera, target, new Vector3(0f, 51f, -106f), new Vector3(0f, 0f, -58f),
                "front.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(29f, 11f, -68f), new Vector3(13f, 1f, -59.9f),
                "bridge-pier-gap.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(0f, 35f, 156f), new Vector3(0f, 0f, 110f),
                "rear.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-106f, 16f, SideLaneZ - 9f), new Vector3(-87f, 0f, SideLaneZ),
                "west.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(106f, 16f, SideLaneZ - 9f), new Vector3(87f, 0f, SideLaneZ),
                "east.png", outputDirectory: output);

            var grid = GameObject.Find(CenterRoadWallPrefix + "exterior-defense-left-outer East").GetComponent<TrapPlacementGrid>();
            var flamethrower = AssetDatabase.LoadAssetAtPath<TrapDefinition>(FlamethrowerTrapAuthoring.DefinitionPath);
            if (!grid.TryPlaceTrap(new Vector2Int(1, 0), flamethrower, out installed, out string failure))
                throw new InvalidOperationException("Could not install flamethrower for roadside panel preview: " + failure);
            Vector3 focus = grid.CellToWorld(new Vector2Int(1, 0)) + Vector3.up * .5f;
            RenderShot(camera, target, focus + grid.SurfaceNormal * 5f + Vector3.back * 3f + Vector3.up * 1.3f, focus,
                "center-road-mounted-trap.png", outputDirectory: output);

            UnityEngine.Object.DestroyImmediate(installed.gameObject);
            var edgeGrid = GameObject.Find("TrapPlacementGrid_" + CenterRoadPlatformPrefix + "right-outer")
                .GetComponent<TrapPlacementGrid>();
            var sentry = Resources.Load<TrapDefinition>("AutoSentryTurret");
            if (!edgeGrid.TryGetFootprint(sentry, out var footprint))
                throw new InvalidOperationException("The sentry footprint does not fit the platform grid.");
            var edgeCell = new Vector2Int(edgeGrid.Columns - footprint.x, edgeGrid.Rows / 2);
            if (!edgeGrid.TryPlaceTrap(edgeCell, sentry, out installed, out failure))
                throw new InvalidOperationException("Could not install the sentry on the outer platform column: " + failure);
            focus = installed.transform.position;
            RenderShot(camera, target, focus + new Vector3(6f, 5f, -8f), focus,
                "center-road-platform-edge.png", outputDirectory: output);
            Debug.Log("FACILITY_ROADSIDE_WALL_PREVIEW_PASS: " + output);
        }
        finally
        {
            if (installed != null) UnityEngine.Object.DestroyImmediate(installed.gameObject);
            camera.targetTexture = previousTarget;
            camera.fieldOfView = fieldOfView;
            camera.transform.SetPositionAndRotation(position, rotation);
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
