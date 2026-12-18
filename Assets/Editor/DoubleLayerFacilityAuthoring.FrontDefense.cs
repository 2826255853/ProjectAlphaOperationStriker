using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string FlankPlatformPrefix = "exterior-flank-platform-";
    private const string FlankAccessPrefix = "exterior-flank-access-";
    private const string DefenseAccessPrefix = "exterior-platform-access-";

    [MenuItem("MapForge/Update Facility Front Defense Platforms")]
    public static void UpdateFacilityFrontDefensePlatforms()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating the front defense platforms.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var document = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath));
        var nodes = document.objects.ToDictionary(node => node.id);
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .ToDictionary(marker => marker.objectId);
        Transform yard = markers["exterior-yard"].transform;
        var prefabCache = new Dictionary<string, GameObject>();

        string backup = Path.Combine(OutputDirectory, "front-defense-backup", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backup);
        File.Copy(ScenePath, Path.Combine(backup, Path.GetFileName(ScenePath)));
        File.Copy(ScenePath + ".meta", Path.Combine(backup, Path.GetFileName(ScenePath) + ".meta"));

        foreach (var node in document.objects.Where(node => IsFrontDefenseGeometry(node.id)))
        {
            if (markers.TryGetValue(node.id, out var marker))
            {
                GameObject geometry = marker.transform.Find(node.id).gameObject;
                MapForgeSceneOrganization.ApplyNodeTransform(node, marker.gameObject, geometry, nodes);
                if (geometry.TryGetComponent<GrappleZone>(out var zone)) zone.FitToBox();
                continue;
            }
            var added = MapForgeSceneOrganization.CreateHierarchyNode(node, yard, document.name, out var mesh);
            MapForgeSceneOrganization.ApplyNodeTransform(node, added, mesh, nodes);
            MapForgeSceneOrganization.ApplyUnityMapping(node, added, mesh, null, prefabCache);
            markers.Add(node.id, added.GetComponent<MapForgeObjectProperties>());
        }

        Physics.SyncTransforms();
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>(true).ToDictionary(grid => grid.name);
        Bounds centralBounds = FacilityCentralGridBounds(markers);
        foreach (var pad in markers.Values.Where(marker => IsFrontDefenseGeometry(marker.objectId) &&
                     marker.tags.Contains("defense-reservation")))
        {
            grids.TryGetValue("TrapPlacementGrid_" + pad.objectId, out var grid);
            CreateFacilityDefenseGrid(lanes.transform.parent, lanes, pad, grid, centralBounds);
        }
        UpdateRoadDefensePlatformWalls(world.transform, world.transform.Find(RoadsideWallRootName), flankOnly: true);
        ConfigureFrontBridgeTrapPanels(world.transform);
        ValidateApprovedAfterThunder(scene);
        ValidateFacilityGeometry(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the facility front defense platforms.");
        AssetDatabase.SaveAssets();
    }

    private static bool IsFrontDefenseGeometry(string id) =>
        id.StartsWith(FlankPlatformPrefix, StringComparison.Ordinal) ||
        id.StartsWith(FlankAccessPrefix, StringComparison.Ordinal) ||
        id.StartsWith(DefenseAccessPrefix, StringComparison.Ordinal) ||
        id.StartsWith("exterior-aa-", StringComparison.Ordinal) ||
        id is "exterior-yard-slab" or "exterior-boundary-left" or "exterior-boundary-right"
            or "exterior-gate-divider-0" or "exterior-gate-divider-3";

    private static void ValidateFlankPlatformLayout(Dictionary<string, MapForgeObjectProperties> objects)
    {
        foreach (int side in new[] { -1, 1 })
        {
            string name = side < 0 ? "left" : "right";
            foreach (string section in new[] { "outer", "inner" })
            {
                var inside = objects[$"{CenterRoadPlatformPrefix}{name}-{section}"].GetComponentInChildren<BoxCollider>();
                var outside = objects[$"{FlankPlatformPrefix}{name}-{section}"].GetComponentInChildren<BoxCollider>();
                Vector3 mirror = inside.bounds.center;
                mirror.x = 2f * side * 24f - mirror.x;
                if (!outside.enabled || outside.isTrigger ||
                    Vector3.Distance(outside.bounds.center, mirror) > .01f ||
                    Vector3.Distance(outside.bounds.size, inside.bounds.size) > .01f)
                    throw new InvalidOperationException("The outer platform must mirror the inner platform across the road: " +
                        outside.name);
            }
        }
    }

    private static void ValidateFlankAccess(CharacterController controller,
        Dictionary<string, MapForgeObjectProperties> objects)
    {
        Bounds bridge = FrontBridge(FrontBridgeWorld(controller.gameObject.scene)).Find("Footway")
            .GetComponent<Renderer>().bounds;
        var throughRoute = new List<Vector3>();
        foreach (string side in new[] { "left", "right" })
        {
            Bounds Surface(string suffix) => objects[FlankAccessPrefix + side + "-" + suffix]
                .GetComponentInChildren<BoxCollider>().bounds;
            Bounds outer = objects[FlankPlatformPrefix + side + "-outer"].GetComponentInChildren<BoxCollider>().bounds;
            Bounds inner = objects[FlankPlatformPrefix + side + "-inner"].GetComponentInChildren<BoxCollider>().bounds;
            Bounds passage = Surface("crosswalk");
            Bounds landing = Surface("landing");
            float edgeX = side == "left" ? bridge.min.x : bridge.max.x;
            float landingEdgeX = side == "left" ? landing.max.x : landing.min.x;
            const float tolerance = .02f;
            if (passage.min.z > outer.max.z || passage.max.z < inner.min.z ||
                passage.min.x < outer.min.x || passage.max.x > outer.max.x ||
                Mathf.Abs(passage.max.y - outer.max.y) > tolerance ||
                Mathf.Abs(passage.max.y - inner.max.y) > tolerance ||
                Mathf.Abs(landingEdgeX - edgeX) > tolerance ||
                Mathf.Abs(landing.max.y - bridge.max.y) > tolerance ||
                Mathf.Abs(landing.center.z - bridge.center.z) > tolerance)
                throw new InvalidOperationException("Disconnected front bridge access on the " + side + ".");

            Vector3 junction = new Vector3(passage.center.x, passage.max.y, passage.center.z);
            Vector3 front = new Vector3(junction.x, outer.max.y, outer.max.z - 1f);
            Vector3 rear = new Vector3(junction.x, inner.max.y, inner.min.z + 1f);
            Vector3 landingCenter = new Vector3(landing.center.x, landing.max.y, landing.center.z);
            Vector3 onBridge = new Vector3(Mathf.MoveTowards(edgeX, bridge.center.x, 3f), bridge.max.y, bridge.center.z);
            WalkWingRoute(controller, side + " flank crosswalk", front, junction, rear);
            WalkWingRoute(controller, side + " flank stair via front platform", front, junction, landingCenter, onBridge);
            WalkWingRoute(controller, side + " flank stair via rear platform", rear, junction, landingCenter, onBridge);
            Debug.Log("FACILITY_FLANK_ACCESS_PASS " + side + ": FPS capsule crossed the gap and walked to and from the bridge from both platforms.");
            if (side == "left") throughRoute.AddRange(new[] { front, junction, landingCenter });
            else throughRoute.AddRange(new[] { landingCenter, junction, rear });
        }
        WalkWingRoute(controller, "full front bridge crossing", throughRoute.ToArray());
        Debug.Log("FACILITY_FRONT_BRIDGE_CROSSING_PASS: FPS capsule crossed the full bridge and used both stairs in both directions.");
    }

    private static void ValidateDefenseAccess(CharacterController controller,
        Dictionary<string, MapForgeObjectProperties> objects)
    {
        const float tolerance = .02f;
        foreach (string side in new[] { "left", "right" })
        {
            float sign = side == "left" ? -1f : 1f;
            Bounds outer = objects[CenterRoadPlatformPrefix + side + "-outer"].GetComponentInChildren<BoxCollider>().bounds;
            Bounds inner = objects[CenterRoadPlatformPrefix + side + "-inner"].GetComponentInChildren<BoxCollider>().bounds;
            Bounds passage = objects[DefenseAccessPrefix + side + "-crosswalk"].GetComponentInChildren<BoxCollider>().bounds;
            Bounds roadRail = objects[DefenseAccessPrefix + side + "-crosswalk-road-handrail"].GetComponentInChildren<BoxCollider>().bounds;
            Bounds farRail = objects[DefenseAccessPrefix + side + "-crosswalk-far-handrail"].GetComponentInChildren<BoxCollider>().bounds;
            float roadEdge = sign < 0f ? outer.max.x : outer.min.x;
            float passageRoadEdge = sign < 0f ? passage.max.x : passage.min.x;
            if (passage.min.z > outer.max.z + tolerance || passage.max.z < inner.min.z - tolerance ||
                passage.min.x < outer.min.x - tolerance || passage.max.x > outer.max.x + tolerance ||
                passageRoadEdge * sign < roadEdge * sign || Mathf.Abs(passageRoadEdge - roadEdge) > .5f ||
                Mathf.Abs(passage.max.y - outer.max.y) > tolerance ||
                Mathf.Abs(passage.max.y - inner.max.y) > tolerance ||
                roadRail.max.y - passage.max.y < .9f || farRail.max.y - passage.max.y < .9f ||
                roadRail.min.x < passage.min.x - tolerance || roadRail.max.x > passage.max.x + tolerance ||
                farRail.min.x < passage.min.x - tolerance || farRail.max.x > passage.max.x + tolerance)
                throw new InvalidOperationException("Disconnected inner defense platform access on the " + side + ".");

            Vector3 junction = new Vector3(passage.center.x, passage.max.y, passage.center.z);
            Vector3 front = new Vector3(junction.x, outer.max.y, outer.max.z - 1f);
            Vector3 rear = new Vector3(junction.x, inner.max.y, inner.min.z + 1f);
            foreach (float dx in new[] { -.65f, 0f, .65f })
                WalkWingRoute(controller, side + " defense platform crosswalk " + dx,
                    front + Vector3.right * dx, junction + Vector3.right * dx, rear + Vector3.right * dx);
            Debug.Log("FACILITY_DEFENSE_ACCESS_PASS " + side +
                ": FPS capsule crossed the 2.45 m inner platform passage between front and rear platforms.");
        }
    }
}
