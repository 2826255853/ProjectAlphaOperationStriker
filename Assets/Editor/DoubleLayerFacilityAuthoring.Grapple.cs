using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private static IEnumerable<string> GrappleRailIds()
    {
        // Face the open forecourt from the inner edge of each raised AA platform.
        yield return "exterior-aa-left-rail-5.8";
        yield return "exterior-aa-right-rail--5.8";
        yield return "rear-atrium-guard";
        yield return "core-back-guard";
        foreach (int side in new[] { -1, 1 })
        {
            yield return $"atrium-edge-{side}";
            yield return $"corridor-inner-{side}";
            yield return $"upper-route-stop-{side}";
            yield return $"turn-outer-guard-{side}";
            yield return $"turn-rear-guard-{side}";
            yield return $"turn-rear-guard-outer-{side}";
        }

        foreach (string side in new[] { "left", "right" })
        {
            yield return $"rear-freight-{side}-outer-rail";
            foreach (string direction in new[] { "south", "north" })
            {
                yield return $"rear-freight-{side}-inner-rail-{direction}";
                yield return $"rear-freight-{side}-wing-rail-{direction}";
                yield return $"rear-freight-{side}-wing-return-{direction}";
            }
        }
        yield return "rear-yard-crosswalk-rail-south";
        yield return "rear-yard-crosswalk-rail-north";

        // Level galleries and bridges only. The stair flights have separate handrails.
        yield return "wing-pump-gallery-rail-14";
        yield return "wing-pump-gallery-rail-21";
        yield return "wing-pump-gallery-outer";
        yield return "wing-pump-balcony-north-return";
        yield return "wing-stair-bridge-guard-21";
        yield return "wing-stair-bridge-guard-25";
        yield return "wing-stair-bridge-guard-25-east";
        foreach (string wing in new[] { "pump", "workshop" })
        {
            yield return $"wing-{wing}-lookout-link-rail-21.08";
            yield return $"wing-{wing}-lookout-link-rail-24.92";
            yield return $"wing-{wing}-lookout-end-rail";
        }
    }

    private static void ConfigureGrappleZones(GameObject world, bool validateOnly = false)
    {
        var objects = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(p => p.objectId);
        var frontZone = objects["2f-front-edge-rail"].GetComponentInChildren<GrappleZone>(true);
        if (frontZone)
        {
            if (validateOnly) throw new InvalidOperationException("The front facade rail cannot be a grapple zone.");
            UnityEngine.Object.DestroyImmediate(frontZone);
        }
        int count = 0;
        foreach (string id in GrappleRailIds())
        {
            var rail = objects[id];
            var box = rail.GetComponentInChildren<BoxCollider>(true);
            if (!box || !box.enabled || box.isTrigger)
                throw new InvalidOperationException($"Missing solid rail box on {id}");
            var zone = box.GetComponent<GrappleZone>();
            if (!validateOnly && !zone)
            {
                zone = box.gameObject.AddComponent<GrappleZone>();
                zone.FitToBox();
            }
            if (!zone || Mathf.Abs(zone.StartPoint.y - box.bounds.max.y) > .01f ||
                Mathf.Abs(zone.EndPoint.y - box.bounds.max.y) > .01f ||
                Vector3.Distance(zone.StartPoint, zone.EndPoint) < .1f)
                throw new InvalidOperationException($"Invalid grapple line on {id}");
            count++;
        }
        Debug.Log($"FACILITY_GRAPPLE_PASS: {count} rail segments");
    }

    [MenuItem("MapForge/Update Facility Grapple Zones")]
    public static void UpdateGrappleZones()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Physics.SyncTransforms();
        ConfigureGrappleZones(GameObject.Find(MapForgeWorldImporter.RootName));
        string backup = Path.Combine(Path.GetDirectoryName(OutputDirectory), "GrappleSystem", "backup",
            DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backup);
        foreach (string path in new[] { ScenePath, ScenePath + ".meta" })
            File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save facility grapple zones.");
        ValidateSavedScene();
    }
}
