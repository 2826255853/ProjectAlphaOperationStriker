using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string ShutterGroup = "Facility Security Shutters";
    private const string ShutterFolder = "Assets/Models/FacilityShutter";

    // Local +Z faces the core. Use the actual wall openings, not the decorative jamb spacing.
    private static IEnumerable<(string id, float yaw, float floor, float width, float height)> Doorways()
    {
        yield return ("entrance-lintel--24", 0, 0, 12, 5);
        yield return ("entrance-lintel-0", 0, 0, 12, 5.45f);
        yield return ("entrance-lintel-24", 0, 0, 12, 5);
        foreach (string side in new[] { "left", "right" })
        {
            bool west = side == "left";
            float yaw = west ? 90 : -90;
            yield return ($"rear-freight-{side}-door-header", 180, UpperFloorHeight, 12, 5.45f);
            yield return ($"wing-{side[0]}-door-head-0", yaw, 0, 12, 5.2f);
            yield return (west ? "wing-pump-shutter" : "wing-workshop-shutter", yaw, 0, 11.5f, 5.1f);
        }
    }

    [MenuItem("MapForge/Update Facility Security Shutters")]
    public static void UpdateSecurityShutters()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        InstallShutters(world);
        ValidateFacilityGeometry(scene);
        ValidateApprovedAfterThunder(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Failed to save facility shutters.");
        ValidateSavedScene();
    }

    private static void InstallShutters(GameObject world)
    {
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        Transform group = world.transform.Find(ShutterGroup);
        if (!group) group = ShutterChild(world.transform, ShutterGroup);
        if (!AssetDatabase.IsValidFolder(ShutterFolder)) AssetDatabase.CreateFolder("Assets/Models", "FacilityShutter");
        var parts = new ShutterParts();
        foreach (var site in Doorways())
        {
            Transform frame = group.Find(site.id);
            if (!frame) frame = ShutterChild(group, site.id);
            Vector3 pos = markers[site.id].transform.position;
            pos.y = site.floor;
            frame.SetPositionAndRotation(pos, Quaternion.Euler(0, site.yaw, 0));
            parts.Install(frame, site.width, site.height);
        }
        AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        CheckShutters(world);
    }

    internal static void AlignShutters(GameObject world)
    {
        Transform group = world.transform.Find(ShutterGroup);
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        foreach (var site in Doorways())
        {
            Transform frame = group.Find(site.id);
            Vector3 pos = markers[site.id].transform.position;
            pos.y = site.floor;
            if (frame.position == pos) continue;
            Undo.RecordObject(frame, "移动卷帘门");
            frame.position = pos;
        }
    }

    private static void CheckShutters(GameObject world)
    {
        var group = world.transform.Find(ShutterGroup);
        if (!group || group.childCount != Doorways().Count()) throw new InvalidOperationException("Missing facility shutters.");
        var markers = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        foreach (var site in Doorways())
        {
            Transform frame = group.Find(site.id);
            var gate = frame ? frame.GetComponent<FacilityShutter>() : null;
            var box = frame ? frame.GetComponent<BoxCollider>() : null;
            Vector3 pos = markers[site.id].transform.position;
            pos.y = site.floor;
            if (!gate || !gate.enabled || !box || box.enabled || box.isTrigger || !gate.InsideSwitch || !gate.OutsideSwitch ||
                gate.InsideSwitch.localPosition.z <= 0 || gate.OutsideSwitch.localPosition.z >= 0 ||
                Quaternion.Angle(frame.rotation, Quaternion.Euler(0, site.yaw, 0)) > .01f ||
                Vector3.Distance(frame.position, pos) > .01f || Mathf.Abs(box.size.x - site.width) > .01f ||
                Mathf.Abs(box.size.y - site.height) > .01f ||
                frame.GetComponentsInChildren<MeshFilter>(true).Any(m => !m.sharedMesh))
                throw new InvalidOperationException("Invalid shutter at " + site.id);
            var state = new SerializedObject(gate);
            foreach (string field in new[] { "barrier", "curtain", "bottomRail", "signals", "readyLight", "closedLight", "coolingLight" })
                if (!state.FindProperty(field).objectReferenceValue)
                    throw new InvalidOperationException($"Missing {field} on shutter {site.id}");
        }
        Debug.Log($"SHUTTERS_OK doors={group.childCount} switches={group.childCount * 2}");
    }

    private static Transform ShutterChild(Transform parent, string label)
    {
        var child = parent.Find(label);
        if (!child)
        {
            child = new GameObject(label).transform;
            child.SetParent(parent, false);
        }
        return child;
    }
}
