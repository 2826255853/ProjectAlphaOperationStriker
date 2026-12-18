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
        ValidateApprovedAfterThunder(scene);
        ValidateFacilityGeometry(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the facility front defense platforms.");
        AssetDatabase.SaveAssets();
    }

    private static bool IsFrontDefenseGeometry(string id) =>
        id.StartsWith(FlankPlatformPrefix, StringComparison.Ordinal) ||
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
}
