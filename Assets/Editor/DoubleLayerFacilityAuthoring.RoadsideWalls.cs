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
    private const string RoadsideWallOutput = "roadside-wall-panels";
    private const float RoadsideWallThickness = .28f;
    private const float RoadsideWallHeight = 2.5f;
    private const float RoadsideWallGridBase = .37f;
    private const int RoadsideWallRows = 2;
    private const float SideRoadsideWallSetback = 3f;
    private const int SideRoadsideWallColumns = 4;
    private static readonly (string name, int columns, Vector3 bottom, Vector3 normal)[] RoadsideWalls =
    {
        ("Front West Road Outer", 6, new Vector3(-31.5f, 0f, -72f), Vector3.right),
        ("Front West Road Inner", 6, new Vector3(-17.2f, 0f, -72f), Vector3.left),
        ("Front Center Road West", 6, new Vector3(-6.8f, 0f, -72f), Vector3.right),
        ("Front Center Road East", 6, new Vector3(6.8f, 0f, -72f), Vector3.left),
        ("Front East Road Inner", 6, new Vector3(17.2f, 0f, -72f), Vector3.right),
        ("Front East Road Outer", 6, new Vector3(31.5f, 0f, -72f), Vector3.left),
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

        CreateFacilityRoadsideWallPanels(world.transform);
        Physics.SyncTransforms();
        ValidateFacilityGameplay(world);
        ValidateCargoRoutes();
        ValidateExterior();
        RebindApprovedAfterThunder(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save facility roadside wall panels.");
        AssetDatabase.SaveAssets();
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
            grid.ConfigureLayout(columns, RoadsideWallRows, 1f, 0f,
                Enumerable.Repeat(true, columns * RoadsideWallRows).ToArray(),
                TrapPlacementGrid.SurfaceKind.Ground, TrapMountType.Wall, support);
        }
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
        Transform root = world.Find(RoadsideWallRootName);
        if (root == null || root.childCount != walls.Length || grids.Length != walls.Length)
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
                grid.Columns != columns || grid.Rows != RoadsideWallRows || Mathf.Abs(grid.CellSize - 1f) > .001f ||
                grid.SupportCollider == null || grid.SupportCollider.transform != panel || !panel.gameObject.isStatic ||
                (panel.position - bottom).sqrMagnitude > .0001f || Vector3.Dot(grid.SurfaceNormal, normal) < .999f)
                throw new InvalidOperationException("Invalid facility roadside wall panel: " + name);

            for (int x = 0; x < columns; x++)
            for (int y = 0; y < RoadsideWallRows; y++)
            {
                var cell = new Vector2Int(x, y);
                Vector3 center = grid.CellToWorld(cell);
                if (!grid.IsOpen(cell) || !grid.HasSurfaceSupport(cell, Vector2Int.one, null, out _) ||
                    !Physics.Raycast(center + normal * .75f, -normal, out var hit, .8f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.collider != grid.SupportCollider ||
                    Vector3.Dot(hit.normal, normal) < .999f)
                    throw new InvalidOperationException("Blocked or unsupported wall trap cell: " + name + cell);
                cells++;
            }
            if (!grid.TryGetFootprint(flamethrower, out var footprint) || footprint.y != RoadsideWallRows)
                throw new InvalidOperationException("Roadside wall grid cannot host the full-height trap: " + name);
            for (int x = 0; x <= columns - footprint.x; x++)
            {
                if (!grid.CanPlaceTrap(new Vector2Int(x, 0), flamethrower, out string failure))
                    throw new InvalidOperationException($"Flamethrower placement blocked on {name}, column {x}: {failure}");
            }
        }
        Debug.Log($"FACILITY_ROADSIDE_WALLS_PASS: {grids.Length} panels, {cells} open 1m wall cells in two rows, full-height flamethrower fits across every panel.");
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
            RenderShot(camera, target, new Vector3(0f, 36f, -113f), new Vector3(0f, 0f, -68f),
                "front.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(0f, 35f, 156f), new Vector3(0f, 0f, 110f),
                "rear.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(-106f, 16f, SideLaneZ - 9f), new Vector3(-87f, 0f, SideLaneZ),
                "west.png", outputDirectory: output);
            RenderShot(camera, target, new Vector3(106f, 16f, SideLaneZ - 9f), new Vector3(87f, 0f, SideLaneZ),
                "east.png", outputDirectory: output);

            var grid = GameObject.Find("Wall Trap Grid - West Intake Approach South").GetComponent<TrapPlacementGrid>();
            var flamethrower = AssetDatabase.LoadAssetAtPath<TrapDefinition>(FlamethrowerTrapAuthoring.DefinitionPath);
            if (!grid.TryPlaceTrap(new Vector2Int(1, 0), flamethrower, out installed, out string failure))
                throw new InvalidOperationException("Could not install flamethrower for roadside panel preview: " + failure);
            Transform panel = grid.transform.parent;
            Vector3 focus = panel.position + Vector3.up * 1.2f;
            RenderShot(camera, target, focus + panel.forward * 5f + Vector3.left * 3f + Vector3.up * .6f, focus,
                "west-mounted-trap.png", outputDirectory: output);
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
