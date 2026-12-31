using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Layout = AlphaStriker.Cinematics.FacilityFrontWindowsLayout;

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
        var frontZone = objects[FrontRailId].GetComponentInChildren<GrappleZone>(true);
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
        count += ConfigureFrontFacadeGrapple(world, validateOnly);
        count += ConfigureFrontPlatformGrapple(objects, validateOnly);
        count += ConfigureFrontBridgeGrapple(world, validateOnly);
        Debug.Log($"FACILITY_GRAPPLE_PASS: {count} grapple zones");
    }

    private const float FrontPlatformPullLift = .6f;

    private static IEnumerable<string> FrontPlatformIds()
    {
        foreach (string side in new[] { "left", "right" })
        foreach (string section in new[] { "outer", "inner" })
        {
            yield return $"exterior-defense-{side}-{section}";
            yield return $"exterior-flank-platform-{side}-{section}";
        }
    }

    private static int ConfigureFrontPlatformGrapple(Dictionary<string, MapForgeObjectProperties> objects, bool validateOnly)
    {
        int count = 0;
        foreach (string id in FrontPlatformIds())
        {
            if (!objects.TryGetValue(id, out var platform))
                throw new InvalidOperationException("Missing front defense platform " + id);
            var box = platform.GetComponentInChildren<BoxCollider>(true);
            if (!box || !box.enabled || box.isTrigger)
                throw new InvalidOperationException("Missing solid front defense platform on " + id);
            var zone = box.GetComponent<GrappleZone>();
            if (!validateOnly)
            {
                if (!zone) zone = box.gameObject.AddComponent<GrappleZone>();
                var data = new SerializedObject(zone);
                data.FindProperty("perimeter").boolValue = true;
                data.FindProperty("minimumPullLift").floatValue = FrontPlatformPullLift;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            ValidateFrontPlatformZone(id, box, zone);
            count++;
        }
        return count;
    }

    private static void ValidateFrontPlatformZone(string id, BoxCollider box, GrappleZone zone)
    {
        if (!zone || !zone.isActiveAndEnabled || zone.transform != box.transform ||
            !zone.IsPerimeter || !Mathf.Approximately(zone.MinimumPullLift, FrontPlatformPullLift))
            throw new InvalidOperationException("Invalid front platform grapple zone on " + id);
        Bounds bounds = box.bounds;
        const float tolerance = .01f;
        float insetX = Mathf.Min(GrappleZone.PerimeterInset, bounds.extents.x);
        float insetZ = Mathf.Min(GrappleZone.PerimeterInset, bounds.extents.z);
        Validate(new Vector3(bounds.center.x, bounds.max.y, bounds.max.z),
            new Vector3(bounds.center.x, bounds.max.y, bounds.max.z - insetZ));
        Validate(new Vector3(bounds.center.x, bounds.max.y, bounds.min.z),
            new Vector3(bounds.center.x, bounds.max.y, bounds.min.z + insetZ));
        Validate(new Vector3(bounds.min.x, bounds.max.y, bounds.center.z),
            new Vector3(bounds.min.x + insetX, bounds.max.y, bounds.center.z));
        Validate(new Vector3(bounds.max.x, bounds.max.y, bounds.center.z),
            new Vector3(bounds.max.x - insetX, bounds.max.y, bounds.center.z));
        // Hits on the platform body must snap to the top perimeter.
        foreach (var hit in new[]
                 {
                     new Vector3(bounds.center.x, bounds.max.y, bounds.center.z),
                     new Vector3(bounds.center.x, bounds.center.y, bounds.max.z),
                     new Vector3(bounds.max.x, bounds.center.y, bounds.center.z)
                 })
        {
            Vector3 anchor = zone.Anchor(hit);
            if (Mathf.Abs(anchor.y - bounds.max.y) > .002f)
                throw new InvalidOperationException("Platform grapple anchor left the top face on " + id);
            float edge = Mathf.Min(
                Mathf.Min(Mathf.Abs(anchor.x - (bounds.min.x + insetX)), Mathf.Abs(anchor.x - (bounds.max.x - insetX))),
                Mathf.Min(Mathf.Abs(anchor.z - (bounds.min.z + insetZ)), Mathf.Abs(anchor.z - (bounds.max.z - insetZ))));
            if (edge > tolerance)
                throw new InvalidOperationException("Platform grapple anchor left the top perimeter on " + id);
        }

        void Validate(Vector3 hit, Vector3 expected)
        {
            Vector3 anchor = zone.Anchor(hit);
            if (Vector3.Distance(anchor, expected) > tolerance)
                throw new InvalidOperationException(
                    $"Platform grapple edge mismatch on {id}: {anchor} != {expected}");
        }
    }

    private static int ConfigureFrontFacadeGrapple(GameObject world, bool validateOnly)
    {
        var facade = FrontWindowsFacade(world.scene, out var gate);
        var group = gate.Find(FrontWindowCollisionName);
        if (!group || gate.Find(OldFrontGrappleName))
            throw new InvalidOperationException("Missing maintenance collisions or obsolete front grapple zone.");
        ConfigureFrontGuard(world, facade, validateOnly: true);
        var capsule = FrontWindowsPlayerCapsule();
        const float minimumPullLift = .7f;
        float halfLength = Layout.FrontClearWidth * .5f - capsule.radius - capsule.skinWidth - .12f;
        if (halfLength < .1f)
            throw new InvalidOperationException("The player capsule is too wide for the front grapple beams.");

        foreach (float x in Layout.Centers)
        {
            string platform = Layout.PlatformName(x);
            var visual = facade.Find(Layout.GroupName).Find(platform).Find(Layout.BeamName);
            var beam = group.Find(platform)?.Find(Layout.BeamName);
            var box = beam ? beam.GetComponent<BoxCollider>() : null;
            if (!box || !box.enabled || box.isTrigger ||
                Vector3.Distance(beam.position, visual.position) > .004f ||
                Vector3.Distance(box.size, visual.localScale) > .004f)
                throw new InvalidOperationException("Missing or misaligned front beam on " + platform);

            var zone = beam.GetComponent<GrappleZone>();
            Vector3 top = box.center + Vector3.up * (box.size.y * .5f);
            Vector3 start = top - Vector3.right * halfLength;
            Vector3 end = top + Vector3.right * halfLength;
            if (!validateOnly)
            {
                if (!zone) zone = beam.gameObject.AddComponent<GrappleZone>();
                var data = new SerializedObject(zone);
                data.FindProperty("start").vector3Value = start;
                data.FindProperty("end").vector3Value = end;
                data.FindProperty("minimumPullLift").floatValue = minimumPullLift;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            if (!zone || !zone.isActiveAndEnabled ||
                !Mathf.Approximately(zone.MinimumPullLift, minimumPullLift) ||
                Vector3.Distance(zone.StartPoint, beam.TransformPoint(start)) > .004f ||
                Vector3.Distance(zone.EndPoint, beam.TransformPoint(end)) > .004f)
                throw new InvalidOperationException("Invalid front grapple line on " + platform);
        }
        return Layout.Centers.Length;
    }


    private const string FrontBridgeCollisionGroup = "Front Bridge Walkway Collision";
    private const int FrontBridgeGuardrailCount = 26;

    private static bool IsFrontBridgeGuardrail(string name) =>
        name.StartsWith("Front Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Rear Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Wing Front Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Wing Rear Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Apron Front Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Apron Rear Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Apron End Guardrail ", StringComparison.Ordinal) ||
        name.StartsWith("Wing Flare Guardrail ", StringComparison.Ordinal);

    // The front bridge guardrails are authored collision boxes rather than map-source rails.
    // Give every guardrail box its own top-edge line; decks and the footway stay non-grapplable.
    private static int ConfigureFrontBridgeGrapple(GameObject world, bool validateOnly)
    {
        Transform group = world.transform.Find(FrontBridgeCollisionGroup);
        if (!group) throw new InvalidOperationException("Missing " + FrontBridgeCollisionGroup + ".");
        int count = 0;
        foreach (Transform rail in group)
        {
            var box = rail.GetComponent<BoxCollider>();
            if (!box || !box.enabled || box.isTrigger)
                throw new InvalidOperationException("Missing solid front bridge box on " + rail.name);
            var zone = rail.GetComponent<GrappleZone>();
            if (!IsFrontBridgeGuardrail(rail.name))
            {
                if (zone)
                    throw new InvalidOperationException("Front bridge deck must not be a grapple zone: " + rail.name);
                continue;
            }
            if (!validateOnly)
            {
                if (!zone) zone = rail.gameObject.AddComponent<GrappleZone>();
                var data = new SerializedObject(zone);
                data.FindProperty("perimeter").boolValue = false;
                data.FindProperty("minimumPullLift").floatValue = 0f;
                data.ApplyModifiedPropertiesWithoutUndo();
                zone.FitToBox();
            }
            ValidateFrontBridgeGuardrailZone(rail, box, zone);
            count++;
        }
        if (count != FrontBridgeGuardrailCount)
            throw new InvalidOperationException(
                $"Expected {FrontBridgeGuardrailCount} front bridge guardrails, found {count}.");
        return count;
    }

    private static void ValidateFrontBridgeGuardrailZone(Transform rail, BoxCollider box, GrappleZone zone)
    {
        if (!zone || !zone.isActiveAndEnabled || zone.transform != rail || zone.IsPerimeter ||
            zone.AimTolerance <= 0f || zone.AimTolerance > GrappleZone.MaxTolerance ||
            zone.MinimumPullLift < 0f || zone.MinimumPullLift > 1.5f)
            throw new InvalidOperationException("Invalid front bridge guardrail grapple zone on " + rail.name);
        Vector3 size = box.size;
        Vector3 top = box.center + Vector3.up * (size.y * .5f);
        Vector3 half = rail.TransformVector(Vector3.right * size.x).magnitude >
                       rail.TransformVector(Vector3.forward * size.z).magnitude
            ? Vector3.right * (size.x * .5f)
            : Vector3.forward * (size.z * .5f);
        Vector3 start = rail.TransformPoint(top - half);
        Vector3 end = rail.TransformPoint(top + half);
        const float tolerance = .01f;
        if (Vector3.Distance(zone.StartPoint, start) > tolerance ||
            Vector3.Distance(zone.EndPoint, end) > tolerance ||
            Vector3.Distance(start, end) < .1f ||
            Mathf.Abs(zone.StartPoint.y - box.bounds.max.y) > tolerance)
            throw new InvalidOperationException(
                "Front bridge guardrail grapple line does not match its collider bounds: " + rail.name);

        Vector3 line = end - start;
        foreach (Vector3 hit in new[] { box.bounds.center, start, end, rail.TransformPoint(top) })
        {
            Vector3 anchor = zone.Anchor(hit);
            float t = Mathf.Clamp01(Vector3.Dot(anchor - start, line) / line.sqrMagnitude);
            Vector3 onLine = start + line * t;
            if ((anchor - onLine).sqrMagnitude > tolerance * tolerance ||
                Mathf.Abs(anchor.y - box.bounds.max.y) > tolerance)
                throw new InvalidOperationException(
                    "Front bridge guardrail grapple anchor left its top edge: " + rail.name);
        }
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
