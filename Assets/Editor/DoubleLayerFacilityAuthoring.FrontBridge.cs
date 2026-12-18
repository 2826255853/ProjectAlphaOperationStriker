using System;
using System.IO;
using System.Linq;
using AlphaStriker.Cinematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class DoubleLayerFacilityAuthoring
{
    internal const string FrontBridgeKey = "Bridge/Structure/01";
    private const string FrontBridgePanelGroup = "Front Bridge Trap Panels";
    private static readonly string[] FrontBridgeLanes = { "left", "middle", "right" };

    internal static Transform FrontBridgeWorld(Scene scene) => scene.GetRootGameObjects()
        .Single(root => root.name == MapForgeWorldImporter.RootName).transform;

    private static (float left, float right)[] FrontBridgeRoadEdges(Transform world)
    {
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .Where(marker => marker.objectId != null && marker.objectId.StartsWith("exterior-lane-", StringComparison.Ordinal))
            .ToDictionary(marker => marker.objectId);
        return FrontBridgeLanes.Select(lane => (
            markers[$"exterior-lane-{lane}--1"].transform.position.x,
            markers[$"exterior-lane-{lane}-1"].transform.position.x)).ToArray();
    }

    internal static float FrontBridgeRoadCenterX(Scene scene)
    {
        var edges = FrontBridgeRoadEdges(FrontBridgeWorld(scene));
        return (edges[0].left + edges[edges.Length - 1].right) * .5f;
    }

    internal static float FrontBridgeRoadWidth(Scene scene)
    {
        var edges = FrontBridgeRoadEdges(FrontBridgeWorld(scene));
        return edges[edges.Length - 1].right - edges[0].left;
    }

    private static Transform FrontBridge(Transform world) => AfterThunderSetAuthoring.FindScenery(world.gameObject.scene)
        .items.Single(item => item.key == FrontBridgeKey).instance;

    private static Bounds FrontBridgePanelBounds(Bounds footway, float channelBottom, (float left, float right) road)
    {
        // The top seats 2 cm into the lower channels to keep the mounting plate flush with the steelwork.
        float centerY = channelBottom + .02f - FacilityCeilingPanelThickness * .5f;
        return new Bounds(new Vector3((road.left + road.right) * .5f, centerY, footway.center.z),
            new Vector3(road.right - road.left, FacilityCeilingPanelThickness, footway.size.z));
    }

    private static void ConfigureFrontBridgeTrapPanels(Transform world)
    {
        Transform bridge = FrontBridge(world);
        Bounds footway = bridge.Find("Footway").GetComponent<Renderer>().bounds;
        ConfigureFrontBridgeWalkwayCollision(world, footway);
        float channelBottom = bridge.Find("Channel").GetComponent<Renderer>().bounds.min.y;
        var roads = FrontBridgeRoadEdges(world);
        Transform group = world.Find(FrontBridgePanelGroup);
        if (!group)
        {
            group = new GameObject(FrontBridgePanelGroup).transform;
            group.SetParent(world, false);
            Undo.RegisterCreatedObjectUndo(group.gameObject, "Install front bridge trap panels");
        }

        for (int i = 0; i < roads.Length; i++)
        {
            string lane = FrontBridgeLanes[i];
            Bounds bounds = FrontBridgePanelBounds(footway, channelBottom, roads[i]);
            var panel = group.Find(lane);
            if (!panel)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = lane;
                go.isStatic = true;
                go.GetComponent<Renderer>().sharedMaterial = LoadFacilityCeilingPanelMaterial();
                panel = go.transform;
                panel.SetParent(group, false);
                var gridObject = new GameObject("Front Bridge Ceiling Grid " + lane);
                gridObject.transform.SetParent(panel, false);
                gridObject.AddComponent<TrapPlacementGrid>();
                Undo.RegisterCreatedObjectUndo(go, "Install front bridge trap panel");
            }

            var grid = panel.GetComponentInChildren<TrapPlacementGrid>();
            if (grid.IsCeilingSurface && panel.position == bounds.center && panel.localScale == bounds.size) continue;
            Undo.RecordObjects(new UnityEngine.Object[] { panel, grid, grid.transform }, "Align front bridge trap panel");
            panel.position = bounds.center;
            panel.localScale = bounds.size;
            CeilingTrapGridAuthoring.Configure(grid, panel.GetComponent<BoxCollider>(),
                new MapForgeSceneOrganization.CeilingTrapGridMap
                {
                    cellSize = FacilityCeilingCellSize, surfaceOffset = .01f, autoFit = true
                });
        }
    }

    private static void ConfigureFrontBridgeWalkwayCollision(Transform world, Bounds footway)
    {
        const string groupName = "Front Bridge Walkway Collision";
        Transform group = world.Find(groupName);
        if (!group)
        {
            group = new GameObject(groupName).transform;
            group.SetParent(world, false);
        }

        void SetBox(string name, Vector3 center, Vector3 size)
        {
            var child = group.Find(name);
            if (!child)
            {
                child = new GameObject(name).transform;
                child.SetParent(group, false);
                child.gameObject.isStatic = true;
                child.gameObject.AddComponent<BoxCollider>();
            }
            child.position = center;
            child.GetComponent<BoxCollider>().size = size;
        }

        SetBox("Footway", footway.center, footway.size);
        const float railHeight = 1.1f;
        const float railInset = .11f;
        var railSize = new Vector3(footway.size.x, railHeight, .09f);
        float railY = footway.max.y + railHeight * .5f;
        SetBox("Front Guardrail", new Vector3(footway.center.x, railY, footway.min.z + railInset), railSize);
        SetBox("Rear Guardrail", new Vector3(footway.center.x, railY, footway.max.z - railInset), railSize);
    }

    private static void ValidateFrontBridgeTrapPanels(Transform world, TrapDefinition trap)
    {
        var bridge = FrontBridge(world);
        Bounds footway = bridge.Find("Footway").GetComponent<Renderer>().bounds;
        float channelBottom = bridge.Find("Channel").GetComponent<Renderer>().bounds.min.y;
        var roads = FrontBridgeRoadEdges(world);
        const float tolerance = .001f;
        if (Mathf.Abs(footway.min.x - roads[0].left) > tolerance ||
            Mathf.Abs(footway.max.x - roads[roads.Length - 1].right) > tolerance ||
            bridge.GetComponentsInChildren<Renderer>().Any(part => part.bounds.min.x < footway.min.x - tolerance ||
                part.bounds.max.x > footway.max.x + tolerance))
            throw new InvalidOperationException("The front bridge projection must reach both outer road edges.");

        var group = world.Find(FrontBridgePanelGroup);
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        Vector3 lattice = TrapGridAuthoring.GroundAnchor(lanes);
        for (int i = 0; i < roads.Length; i++)
        {
            string lane = FrontBridgeLanes[i];
            var grid = group ? group.Find(lane)?.GetComponentInChildren<TrapPlacementGrid>() : null;
            Bounds bounds = FrontBridgePanelBounds(footway, channelBottom, roads[i]);
            float width = 2f * (i == 1 ? InteriorMainRoadHalfWidth : InteriorParallelRoadHalfWidth);
            if (grid == null || !grid.IsCeilingSurface || grid.SupportCollider != grid.transform.parent.GetComponent<BoxCollider>() ||
                grid.SupportCollider == null || !grid.TryGetFootprint(trap, out var footprint) || footprint != new Vector2Int(2, 2) ||
                Mathf.Abs(bounds.size.x - width) > tolerance || Mathf.Abs(grid.CellSize - FacilityCeilingCellSize) > tolerance ||
                grid.Columns != Mathf.RoundToInt(width) || grid.Rows != 2 ||
                Vector3.Distance(grid.SupportCollider.bounds.center, bounds.center) > tolerance ||
                Vector3.Distance(grid.SupportCollider.bounds.size, bounds.size) > tolerance)
                throw new InvalidOperationException("Invalid front bridge ceiling panel or grid: " + lane);

            Vector3 firstCell = grid.CellToWorld(Vector2Int.zero);
            Vector3 delta = (firstCell - lattice) / lanes.CellSize;
            if (Mathf.Abs(delta.x - Mathf.Round(delta.x)) > tolerance || Mathf.Abs(delta.z - Mathf.Round(delta.z)) > tolerance)
                throw new InvalidOperationException("Front bridge ceiling grid is off the road lattice: " + lane);

            for (int x = 0; x < grid.Columns; x += footprint.x)
                if (!grid.CanPlaceTrap(new Vector2Int(x, 0), trap, out string failure))
                    throw new InvalidOperationException($"Front bridge {lane} panel cannot fit the 2×2 trap at {x}: {failure}");
            Debug.Log($"FACILITY_FRONT_BRIDGE_PANEL_PASS {lane} x=[{bounds.min.x},{bounds.max.x}] " +
                $"z=[{bounds.min.z},{bounds.max.z}] y={bounds.min.y:F2} capacity={grid.Columns / footprint.x}");
        }
    }

    [MenuItem("MapForge/Update Facility Front Bridge")]
    public static void UpdateFacilityFrontBridge()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        AfterThunderSetAuthoring.UpdateFrontBridgePrefab(scene);
        RebindApprovedAfterThunder(scene);
        ValidateFacilityGeometry(scene);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the front bridge.");
        ValidateSavedScene();
        Debug.Log("FACILITY_FRONT_BRIDGE_SAVED_PASS");
    }
}
