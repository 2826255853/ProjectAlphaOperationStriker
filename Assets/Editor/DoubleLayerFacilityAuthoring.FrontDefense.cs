using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using AlphaStriker.Cinematics;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string FlankPlatformPrefix = "exterior-flank-platform-";
    private const string FlankAccessPrefix = "exterior-flank-access-";
    private const string DefenseAccessPrefix = "exterior-platform-access-";
    private const string PlatformStairPrefix = "exterior-platform-stair-";
    private const float DefenseStairRise = 2f;
    private const float DefenseStairTreadRun = .3f;
    private const int DefenseStairRiserCount = 10;
    private const int DefenseStairTreadCount = 9;
    private const float DefenseStairRun = DefenseStairTreadCount * DefenseStairTreadRun;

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
        // Rebuild the apron frame before fitting the access geometry to the saved scene.
        AfterThunderSetAuthoring.UpdateFrontBridgePrefab(scene);

        foreach (var node in document.objects.Where(node => IsFrontDefenseGeometry(node.id)))
        {
            if (markers.TryGetValue(node.id, out var marker))
            {
                GameObject geometry = marker.transform.Find(node.id).gameObject;
                MapForgeSceneOrganization.ApplyNodeTransform(node, marker.gameObject, geometry, nodes);
                if (node.id == "exterior-yard-slab") DisableSolidYardSlab(geometry);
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
        id.StartsWith(PlatformStairPrefix, StringComparison.Ordinal) ||
        id.StartsWith("apron-edge", StringComparison.Ordinal) ||
        id.StartsWith("exterior-aa-", StringComparison.Ordinal) ||
        id is "exterior-yard-slab" or "exterior-boundary-left" or "exterior-boundary-right"
            or "exterior-gate-divider-0" or "exterior-gate-divider-1"
            or "exterior-gate-divider-2" or "exterior-gate-divider-3";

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
        Bounds footway = FrontBridge(FrontBridgeWorld(controller.gameObject.scene)).Find("Footway")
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
            float edgeX = side == "left" ? footway.min.x : footway.max.x;
            float apronEdgeX = side == "left" ? edgeX - FrontBridgeApronLength : edgeX + FrontBridgeApronLength;
            float landingEdgeX = side == "left" ? landing.max.x : landing.min.x;
            const float tolerance = .002f;
            float FarEdge(Bounds b) => side == "left" ? b.min.x : b.max.x;
            if (Mathf.Abs(passage.min.z - outer.max.z) > tolerance || Mathf.Abs(passage.max.z - inner.min.z) > tolerance ||
                Mathf.Abs(FarEdge(passage) - FarEdge(outer)) > tolerance ||
                Mathf.Abs(FarEdge(passage) - FarEdge(inner)) > tolerance || passage.size.x < 2f - tolerance ||
                Mathf.Abs(passage.max.y - outer.max.y) > tolerance ||
                Mathf.Abs(passage.max.y - inner.max.y) > tolerance ||
                Mathf.Abs(landingEdgeX - apronEdgeX) > tolerance ||
                Mathf.Abs(landing.max.y - footway.max.y) > tolerance ||
                Mathf.Abs(landing.center.z - footway.center.z) > tolerance)
                throw new InvalidOperationException("Disconnected front bridge access on the " + side + ".");

            ValidateFlankFlight(objects, side, landing, passage, controller.slopeLimit);
            Vector3 junction = new Vector3(passage.center.x, passage.max.y, passage.center.z);
            Vector3 front = new Vector3(junction.x, outer.max.y, outer.max.z - 1f);
            Vector3 rear = new Vector3(junction.x, inner.max.y, inner.min.z + 1f);
            Vector3 landingCenter = new Vector3(landing.center.x, landing.max.y, landing.center.z);
            Vector3 onBridge = new Vector3(Mathf.MoveTowards(apronEdgeX, footway.center.x, 3f), footway.max.y, footway.center.z);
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

    private static void ValidateFlankFlight(Dictionary<string, MapForgeObjectProperties> objects,
        string side, Bounds landing, Bounds passage, float slopeLimit)
    {
        string prefix = FlankAccessPrefix + side + "-";
        float sign = side == "left" ? -1f : 1f;
        float z = landing.center.z;
        var top = new Vector3(landing.center.x + sign * landing.extents.x, landing.max.y, z);
        var foot = new Vector3(passage.center.x - sign * passage.extents.x, passage.max.y, z);
        float run = (foot.x - top.x) * sign, rise = top.y - foot.y;
        float pitch = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        if (pitch <= 0f || pitch >= slopeLimit || Mathf.Abs(landing.size.z - 2f) > .002f)
            throw new InvalidOperationException($"Invalid {side} bridge stair run or width, pitch={pitch}.");

        // Check oriented endpoints, including the upper face of the invisible walk collider.
        void Span(string id, Vector3 a, Vector3 b, bool walk = false)
        {
            var part = objects[prefix + id];
            Transform t = part.transform;
            Vector3 end = Vector3.right * (sign * .5f);
            Vector3 offset = walk ? Vector3.up * .5f : Vector3.zero;
            if (Vector3.Distance(t.TransformPoint(offset - end), a) > .002f ||
                Vector3.Distance(t.TransformPoint(offset + end), b) > .002f ||
                (walk && (part.GetComponentInChildren<BoxCollider>() is not { enabled: true, isTrigger: false } ||
                    Mathf.Abs(t.lossyScale.z - landing.size.z) > .002f)))
                throw new InvalidOperationException("Misaligned bridge stair span: " + part.objectId);
        }
        Span("walk-surface", top, foot, true);
        const int count = 30;
        for (int i = 1; i <= count; i++)
        {
            var tread = objects[$"{prefix}tread-{i:00}"].GetComponentInChildren<Renderer>();
            var center = Vector3.Lerp(foot, top, (i - .5f) / count);
            center.y = foot.y + rise * i / (count + 1) - tread.bounds.extents.y;
            if (!tread.enabled || Vector3.Distance(tread.bounds.center, center) > .002f ||
                Mathf.Abs(tread.bounds.size.x - run / count) > .002f ||
                Mathf.Abs(tread.bounds.size.z - landing.size.z) > .002f)
                throw new InvalidOperationException($"Disconnected {side} bridge tread {i}.");
        }
        foreach (int direction in new[] { -1, 1 })
        {
            string edge = direction < 0 ? "front-" : "rear-";
            Vector3 rail = Vector3.forward * (direction * .89f);
            // The horizontal beam seats against the apron header, 13 cm inside the deck edge.
            var seat = top + rail - Vector3.up * .63f;
            Span(edge + "landing-beam", seat - Vector3.right * (sign * (landing.size.x + .13f)), seat);
            var stringer = objects[prefix + edge + "stringer"].transform;
            Span(edge + "stringer", top + rail - Vector3.up * .44f, foot + rail - Vector3.up * .44f);
            // At the high edge of each tread the inclined upper face comes closest to the
            // walking surface. It must meet the tread's underside without piercing its top.
            var beamPlane = new Plane(stringer.up, stringer.TransformPoint(Vector3.up * .5f));
            for (int i = 1; i <= count; i++)
            {
                Bounds tread = objects[$"{prefix}tread-{i:00}"].GetComponentInChildren<Renderer>().bounds;
                var highEdge = new Vector3(tread.center.x - sign * tread.extents.x, tread.max.y, stringer.position.z);
                if (!beamPlane.Raycast(new Ray(highEdge, Vector3.down), out float depth) ||
                    depth > tread.size.y + .002f)
                    throw new InvalidOperationException($"Invalid {side} {edge}stringer contact under tread {i}.");
            }
            foreach (var (name, height) in new[] { ("handrail", 1.1f), ("midrail", .59f) })
            {
                Vector3 offset = rail + Vector3.up * height;
                Span(edge + "landing-" + name, top + offset - Vector3.right * (sign * landing.size.x), top + offset);
                Span(edge + name, top + offset, foot + offset);
            }
        }
        Debug.Log($"FACILITY_FLANK_FLIGHT_PASS {side} rise={rise:F3} run={run:F3} pitch={pitch:F2} treads={count}");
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

    private static void ValidateDefenseStairs(CharacterController controller,
        Dictionary<string, MapForgeObjectProperties> objects)
    {
        const float tolerance = .03f;
        float expectedTilt = Mathf.Atan2(DefenseStairRise, DefenseStairRun) * Mathf.Rad2Deg;
        var stairs = new (string Key, string Platform, bool Rear)[]
        {
            ("center-left-inner", "exterior-defense-left-inner", true),
            ("center-right-inner", "exterior-defense-right-inner", true),
            ("flank-left-inner", "exterior-flank-platform-left-inner", true),
            ("flank-right-inner", "exterior-flank-platform-right-inner", true),
            ("center-left-outer", "exterior-defense-left-outer", false),
            ("center-right-outer", "exterior-defense-right-outer", false),
            ("flank-left-outer", "exterior-flank-platform-left-outer", false),
            ("flank-right-outer", "exterior-flank-platform-right-outer", false)
        };
        var groundAndFloorFinish = new HashSet<string>
        {
            "ground-slab", "exterior-yard-slab", "rear-service-road-left", "rear-service-road-right",
            "exterior-crosswalk"
        };
        int verified = 0;
        foreach (var stair in stairs)
        {
            string baseId = PlatformStairPrefix + stair.Key;
            if (!objects.TryGetValue(stair.Platform, out var platformMarker) ||
                platformMarker.GetComponentInChildren<BoxCollider>() is not BoxCollider platformCollider ||
                !platformCollider.enabled)
                throw new InvalidOperationException("Missing defense platform collider for stair: " + stair.Key);
            Bounds platform = platformCollider.bounds;
            float dir = stair.Rear ? 1f : -1f;
            float edge = stair.Rear ? platform.max.z : platform.min.z;
            float foot = edge + dir * DefenseStairRun;
            float cx = platform.center.x;
            string basePrefix = baseId + "-";
            var parts = objects.Values.Where(item => item.objectId.StartsWith(basePrefix, StringComparison.Ordinal)).ToArray();
            int expectedParts = 1 + DefenseStairTreadCount + 2 + 4 + 4;
            if (parts.Length != expectedParts)
                throw new InvalidOperationException($"Defense stair {stair.Key} expects {expectedParts} parts, found {parts.Length}.");
            if (!objects.TryGetValue(baseId + "-walk-surface", out var walkMarker) ||
                walkMarker.GetComponentInChildren<BoxCollider>(true) is not BoxCollider walk || !walk.enabled || walk.isTrigger)
                throw new InvalidOperationException("Defense stair is missing its walk surface collider: " + stair.Key);
            if (Mathf.Abs(walk.bounds.size.x - platform.size.x) > tolerance ||
                Mathf.Abs(walk.bounds.max.x - platform.max.x) > tolerance ||
                Mathf.Abs(walk.bounds.min.x - platform.min.x) > tolerance)
                throw new InvalidOperationException("Defense stair width does not match its platform: " + stair.Key);
            float tilt = Vector3.Angle(walk.transform.forward, Vector3.forward);
            if (Mathf.Abs(tilt - expectedTilt) > .2f)
                throw new InvalidOperationException("Defense stair slope is misaligned: " + stair.Key);

            // Every visible part must stay inside the platform's X width and outside the platform's Z face.
            float outerEdge = Mathf.Max(edge, foot), innerEdge = Mathf.Min(edge, foot);
            foreach (var part in parts)
            {
                foreach (var renderer in part.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled))
                {
                    Bounds bounds = renderer.bounds;
                    // Sloped stringers and rails terminate into the platform face and the ground by a few centimetres.
                    if (bounds.min.x < platform.min.x - .05f || bounds.max.x > platform.max.x + .05f ||
                        bounds.min.z < innerEdge - .2f || bounds.max.z > outerEdge + .2f)
                        throw new InvalidOperationException("Defense stair part leaves its platform footprint: " + part.objectId);
                }
            }
            for (int i = 1; i <= DefenseStairTreadCount; i++)
            {
                if (!objects.ContainsKey($"{baseId}-tread-{i:00}"))
                    throw new InvalidOperationException("Defense stair is missing a tread: " + stair.Key);
            }

            // Smooth walk surface must meet the ground and the platform top without a lip.
            float halfWidth = platform.size.x * .5f;
            foreach (float dx in new[] { -(halfWidth - .6f), 0f, halfWidth - .6f })
            {
                float x = cx + dx;
                float risePerMetre = DefenseStairRise / DefenseStairRun;
                CheckDefenseStairFloor(new Vector3(x, 5f, edge + dir * .06f),
                    DefenseStairRise - risePerMetre * .06f, stair.Key + " top joint");
                CheckDefenseStairFloor(new Vector3(x, 5f, edge + dir * (DefenseStairRun * .5f)),
                    DefenseStairRise * .5f, stair.Key + " mid flight");
                CheckDefenseStairFloor(new Vector3(x, 5f, edge + dir * (DefenseStairRun - .06f)),
                    risePerMetre * .06f, stair.Key + " foot joint");
                CheckDefenseStairFloor(new Vector3(x, 5f, edge + dir * (DefenseStairRun + .25f)),
                    0f, stair.Key + " ground approach");
                CheckDefenseStairFloor(new Vector3(x, 5f, edge - dir * .25f),
                    platform.max.y, stair.Key + " platform landing");
            }

            // No authored structure may intrude into the stair volume (tolerance ignores touching faces).
            var footprint = new Bounds(
                new Vector3(cx, 1.625f, (edge + foot) * .5f),
                new Vector3(platform.size.x, 3.15f, DefenseStairRun));
            foreach (var marker in objects.Values)
            {
                if (marker.objectId == stair.Platform || marker.objectId.StartsWith(basePrefix, StringComparison.Ordinal) ||
                    groundAndFloorFinish.Contains(marker.objectId))
                    continue;
                Transform geometry = marker.transform.Find(marker.objectId);
                if (geometry == null) continue;
                foreach (var collider in geometry.GetComponentsInChildren<Collider>(true)
                             .Where(c => c.enabled && !c.isTrigger))
                {
                    if (StrictlyOverlaps(collider.bounds, footprint, .01f))
                        throw new InvalidOperationException($"Defense stair {stair.Key} intersects {marker.objectId} ({collider.GetType().Name}).");
                }
                foreach (var renderer in geometry.GetComponentsInChildren<Renderer>(true)
                             .Where(r => r.enabled && r.gameObject.activeInHierarchy))
                {
                    if (StrictlyOverlaps(renderer.bounds, footprint, .01f))
                        throw new InvalidOperationException($"Defense stair {stair.Key} overlaps visible geometry of {marker.objectId}.");
                }
            }

            // Actual FPS capsule walks up and down on three lanes across the full stair width.
            float inset = halfWidth - 1.2f;
            foreach (float dx in new[] { -inset, 0f, inset })
            {
                Vector3 approach = new Vector3(cx + dx, 0f, foot + dir * 1.1f);
                Vector3 landing = new Vector3(cx + dx, platform.max.y, edge - dir * 1.2f);
                WalkWingRoute(controller, $"defense stair {stair.Key} {dx:0.00}", approach, landing);
            }
            verified++;
            Debug.Log("FACILITY_DEFENSE_STAIR_PASS " + stair.Key +
                ": 11.92 m stair matches platform width, meets ground and top surface, avoids other geometry, and was walked both ways.");
        }
        Debug.Log($"FACILITY_DEFENSE_STAIRS_PASS: FPS capsule walked all {verified} defense-platform stairs up and down along three lanes.");
    }

    private static void CheckDefenseStairFloor(Vector3 origin, float expectedHeight, string label)
    {
        if (!Physics.Raycast(origin, Vector3.down, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore) ||
            hit.normal.y < .8f || Mathf.Abs(hit.point.y - expectedHeight) > .08f)
            throw new InvalidOperationException($"Unexpected defense stair surface at {label}: expected {expectedHeight:0.000}, got " +
                (hit.collider != null ? $"{hit.point.y:0.000} on {hit.collider.name}" : "nothing"));
    }

    private static bool StrictlyOverlaps(Bounds a, Bounds b, float epsilon) =>
        a.min.x < b.max.x - epsilon && a.max.x > b.min.x + epsilon &&
        a.min.y < b.max.y - epsilon && a.max.y > b.min.y + epsilon &&
        a.min.z < b.max.z - epsilon && a.max.z > b.min.z + epsilon;
}
