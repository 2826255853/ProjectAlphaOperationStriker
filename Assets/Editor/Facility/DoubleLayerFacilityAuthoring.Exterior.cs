using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private static void ValidateExterior()
    {
        Physics.SyncTransforms();
        var objects = UnityEngine.Object.FindObjectsByType<MapForgeObjectProperties>(FindObjectsSortMode.None)
            .ToDictionary(item => item.objectId);
        if (!objects.TryGetValue("exterior-yard-slab", out var yard))
            throw new InvalidOperationException("Missing exterior defense yard.");
        var renderer = yard.GetComponentInChildren<Renderer>();
        var cut = GameObject.Find(MapForgeWorldImporter.RootName).transform.Find(FrontTunnelRoot + "/" + FrontTunnelYard);
        if (renderer == null || renderer.enabled || yard.GetComponentInChildren<Collider>().enabled || cut == null)
            throw new InvalidOperationException("The front tunnel slots must replace the authored slab geometry.");
        Bounds yardBounds = cut.GetComponentsInChildren<Renderer>().Select(part => part.bounds)
            .Aggregate((a, b) => { a.Encapsulate(b); return a; });
        if (Vector3.Distance(yardBounds.size, new Vector3(112f, .5f, 64f)) > .02f ||
            Vector3.Distance(yardBounds.center, new Vector3(0f, -.25f, -72f)) > .02f)
            throw new InvalidOperationException("Exterior yard must measure 112 x 64 m, centered at z=-72.");

        foreach (float side in new[] { -1f, 1f })
        {
            string id = side < 0f ? "wing-left-slab" : "wing-right-slab";
            Bounds wing = objects[id].GetComponentInChildren<Renderer>().bounds;
            if (Vector3.Distance(wing.size, new Vector3(32f, .5f, 96f)) > .02f ||
                Vector3.Distance(wing.center, new Vector3(side * 60f, -.25f, 8f)) > .02f)
                throw new InvalidOperationException("Invalid wing slab dimensions: " + id);
            foreach (float x in new[] { 43.9f, 44.1f, 74f })
            foreach (float z in new[] { -39f, 39f, 55f })
                RequireExteriorSupport(new Vector3(side * x, 0f, z));
        }

        foreach (float x in new[] { -46f, -24f, 0f, 24f, 46f })
        foreach (float z in new[] { -102f, -92f, -82f })
            RequireExteriorSupport(new Vector3(x, IsFrontTunnelLane(x) ? FrontTunnelRoadHeight(z) : 0f, z));
        foreach (float x in new[] { -30f, 0f, 30f })
        foreach (float z in new[] { -40.1f, -40f, -39.9f, -35f })
            RequireExteriorSupport(new Vector3(x, 0f, z));

        ValidateCenterRoadPlatformLayout(objects);
        ValidateFlankPlatformLayout(objects);

        foreach (string side in new[] { "left", "right" })
        {
            string id = "exterior-aa-" + side + "-slab";
            if (!objects.TryGetValue(id, out var platform))
                throw new InvalidOperationException("Missing exterior AA platform: " + id);
            var platformRenderer = platform.GetComponentInChildren<Renderer>();
            if (platformRenderer == null || Mathf.Abs(platformRenderer.bounds.max.y - 2.4f) > .02f ||
                Mathf.Abs(platformRenderer.bounds.size.x - 12f) > .02f ||
                Mathf.Abs(platformRenderer.bounds.size.z - 10f) > .02f)
                throw new InvalidOperationException("Exterior AA platform must measure 12 x 10 m with a 2.4 m walk surface: " + id);
        }

        foreach (string node in new[] { "start", "mouth", "turn", "toe", "crest", "shutter", "apron", "door" })
        {
            Vector3 west = objects["route-cargo-pump-" + node].transform.position;
            Vector3 east = objects["route-cargo-workshop-" + node].transform.position;
            if (Vector3.Distance(west, new Vector3(-east.x, east.y, east.z)) > .02f)
                throw new InvalidOperationException("Factory wing approaches must mirror each other at " + node);
        }

        foreach (float side in new[] { -1f, 1f })
        {
            FindWingObservationPoint(objects, side);
        }
        Debug.Log("FACILITY_WING_APPROACH_PASS: mirrored route nodes, concealed sources and visible outer approaches and ramps from both upper posts.");
        ValidateFrontTunnelGeometry(objects);
        ValidateExteriorPlayerMovement(objects);
        Debug.Log("FACILITY_EXTERIOR_PASS: 112 x 64 m supported yard, eight mirrored roadside platforms, " +
            "two 12 x 10 m AA platforms, actual FPS capsule walked both access ramps and all four connections in both directions.");
        Debug.Log("FACILITY_REAR_WALK_PASS: actual FPS capsule walked both side roads, both freight ramps in both directions and the upper crosswalk.");
        Debug.Log("FACILITY_WING_WALK_PASS: actual FPS capsule crossed the pump hall and west balcony, and walked the east steel stair to the control cab and upper corridor in both directions.");
    }

    private static void RequireExteriorSupport(Vector3 expected)
    {
        var hits = Physics.RaycastAll(expected + Vector3.up * .6f, Vector3.down, 1.1f,
                ~0, QueryTriggerInteraction.Ignore)
            .Where(hit => hit.normal.y > .9f && Mathf.Abs(hit.point.y - expected.y) < .08f).ToArray();
        if (hits.Length == 0)
            throw new InvalidOperationException("Exterior floor has a gap at " + expected);
    }

    private static void ValidateExteriorPlayerMovement(Dictionary<string, MapForgeObjectProperties> objects)
    {
        var prefab = Resources.Load<GameObject>("FPSPlayer");
        var source = prefab != null ? prefab.GetComponentInChildren<CharacterController>(true) : null;
        if (source == null) throw new InvalidOperationException("FPSPlayer has no CharacterController.");
        var probe = new GameObject("Temporary Exterior Walk Validation");
        try
        {
            var controller = probe.AddComponent<CharacterController>();
            controller.height = source.height;
            controller.radius = source.radius;
            controller.center = source.center;
            controller.stepOffset = source.stepOffset;
            controller.slopeLimit = source.slopeLimit;
            controller.skinWidth = source.skinWidth;
            controller.minMoveDistance = 0f;
            ValidateFlankAccess(controller, objects);
            ValidateDefenseAccess(controller, objects);
            ValidateDefenseStairs(controller, objects);
            ValidateFrontBridgePlatformWalks(controller);
            foreach (float side in new[] { -1f, 1f })
            {
                WalkFrontTunnel(controller, side * FrontTunnelLaneCenter);
                float x = side * 49f;
                WalkWingRoute(controller, "exterior AA platform access " + x,
                    new Vector3(x, 0f, -43f),
                    new Vector3(x, 2.4f, -58f),
                    new Vector3(x, 2.4f, -62f));
                foreach (float z in new[] { -63.35f, -56.65f })
                {
                    WalkWingRoute(controller, $"AA platform connection {x}, {z}",
                        new Vector3(side * 38f, 2f, z),
                        new Vector3(side * 45f, 2.4f, z));
                }
            }
            controller.enabled = false;
            probe.transform.position = new Vector3(-30f, .05f, -35f);
            controller.enabled = true;
            Physics.SyncTransforms();
            WalkTo(controller, new Vector3(30f, 0f, -35f), "entrance apron transverse passage");
            WalkTo(controller, new Vector3(-30f, 0f, -35f), "entrance apron return passage");

            foreach (float side in new[] { -1f, 1f })
            {
                float road = 40f * side;
                float lane = 27f * side;
                controller.enabled = false;
                probe.transform.position = new Vector3(side * 41f, .05f, -42f);
                controller.enabled = true;
                Physics.SyncTransforms();
                WalkTo(controller, new Vector3(road, 0f, 8f), "side service road");
                WalkTo(controller, new Vector3(road, 0f, 65f), "rear yard access");
                WalkTo(controller, new Vector3(road, 0f, 116f), "perimeter apron");
                WalkTo(controller, new Vector3(lane, 0f, 116f), "rear freight approach");
                WalkTo(controller, new Vector3(lane, UpperFloorHeight, 63f), "rear freight ramp ascent");
                WalkTo(controller, new Vector3(lane, UpperFloorHeight, 48f), "upper loading door");
                WalkTo(controller, new Vector3(lane, UpperFloorHeight, 63f), "return to upper loading apron");
                WalkTo(controller, new Vector3(-lane, UpperFloorHeight, 63f), "upper service crosswalk");
                WalkTo(controller, new Vector3(-lane, 0f, 116f), "rear freight ramp descent");
            }

            WalkWingRoute(controller, "west pump hall access", new Vector3(-31f, 0f, 12f),
                new Vector3(-49f, 0f, 12f), new Vector3(-53f, 0f, 12f));
            WalkWingRoute(controller, "west valve gallery", new Vector3(-31f, UpperFloorHeight, 23f),
                new Vector3(-41f, UpperFloorHeight, 23f), new Vector3(-60f, UpperFloorHeight, 23f));
            WalkWingRoute(controller, "east workshop door", new Vector3(27f, 0f, 11.2f),
                new Vector3(46f, 0f, 11.2f));
            WalkWingRoute(controller, "east external steel stair", new Vector3(54f, 0f, 23.5f),
                new Vector3(54f, HalfStairHeight, 33.45f), new Vector3(50.8f, HalfStairHeight, 33.45f),
                new Vector3(50.8f, UpperFloorHeight, 23.5f), new Vector3(39.2f, UpperFloorHeight, 23.5f),
                new Vector3(39.2f, UpperFloorHeight, 28f));
            WalkWingRoute(controller, "crane control cab to observation bay", new Vector3(39.2f, UpperFloorHeight, 28f),
                new Vector3(39.2f, UpperFloorHeight, 23.5f), new Vector3(60f, UpperFloorHeight, 23.5f));
            WalkWingRoute(controller, "east bridge to upper corridor", new Vector3(49f, UpperFloorHeight, 23.5f),
                new Vector3(31f, UpperFloorHeight, 23.5f), new Vector3(31f, UpperFloorHeight, 33f));
        }
        finally { UnityEngine.Object.DestroyImmediate(probe); }
    }

    private static void WalkWingRoute(CharacterController controller, string label, params Vector3[] route)
    {
        controller.enabled = false;
        controller.transform.position = route[0] + Vector3.up * .05f;
        controller.enabled = true;
        Physics.SyncTransforms();
        for (int i = 1; i < route.Length; i++)
            WalkTo(controller, route[i], label + " outbound segment " + i);
        for (int i = route.Length - 2; i >= 0; i--)
            WalkTo(controller, route[i], label + " return segment " + i);
    }

    private static void RenderExteriorPreviews(Camera camera, RenderTexture target)
    {
        camera.fieldOfView = 48f;
        RenderShot(camera, target, new Vector3(86f, 98f, -151f), new Vector3(0f, 2f, -42f), "12-exterior-overview.png");
        camera.fieldOfView = 75f;
        RenderShot(camera, target, new Vector3(0f, 1.7f, -90f), new Vector3(0f, 3f, -29.5f), "13-exterior-player.png");
        RenderShot(camera, target, new Vector3(-56f, 19f, -39f), new Vector3(-41f, 2.4f, -60f), "14-aa-platform.png");
        camera.fieldOfView = 54f;
        RenderShot(camera, target, new Vector3(0f, 85f, -104f), new Vector3(0f, 1f, -60f), "14-front-defense-platforms.png");
        camera.fieldOfView = 46f;
        RenderShot(camera, target, new Vector3(0f, 61f, -90f), new Vector3(0f, 4f, -60f), "14-front-bridge-access.png");
        RenderShot(camera, target, new Vector3(45f, 17f, -70f), new Vector3(33f, 4.5f, -60f), "14-front-bridge-stair.png");
        camera.fieldOfView = 72f;
        RenderShot(camera, target, new Vector3(38.6f, 3.7f, -60f), new Vector3(28f, 8.6f, -60f), "14-front-bridge-stair-player.png");
        camera.fieldOfView = 60f;
        RenderShot(camera, target, new Vector3(0f, 26f, -84f), new Vector3(0f, 2f, -59f), "14-front-defense-access.png");
        camera.fieldOfView = 72f;
        RenderShot(camera, target, new Vector3(-9.425f, 3.7f, -65.5f), new Vector3(-9.425f, 2.4f, -55f), "14-front-defense-access-player.png");
        camera.fieldOfView = 55f;
        RenderShot(camera, target, new Vector3(0f, 24f, -112f), new Vector3(0f, 1.2f, -80f), "25-front-platform-stairs.png");
        camera.fieldOfView = 60f;
        RenderShot(camera, target, new Vector3(0f, 34f, -47f), new Vector3(0f, 1.1f, -36.6f), "26-rear-platform-stairs.png");
        camera.fieldOfView = 72f;
        RenderShot(camera, target, new Vector3(-13.96f, 1.7f, -92.5f), new Vector3(-13.96f, 1.6f, -82f), "27-front-platform-stair-player.png");
        RenderShot(camera, target, new Vector3(-13.96f, 1.7f, -31.6f), new Vector3(-13.96f, 1.7f, -38f), "28-rear-platform-stair-player.png");
        camera.fieldOfView = 46f;
        RenderShot(camera, target, new Vector3(0f, 17f, -78f), new Vector3(0f, 7.9f, -60f), "29-front-bridge-platform.png");
        camera.fieldOfView = 72f;
        RenderShot(camera, target, new Vector3(-20f, 9.6f, -54.5f), new Vector3(0f, 8.0f, -60f), "30-front-bridge-platform-walkway.png");
        camera.fieldOfView = 60f;
        RenderShot(camera, target, new Vector3(0f, 2.6f, -76f), new Vector3(0f, 6.8f, -60f), "31-front-bridge-ceiling-panel.png");
        camera.fieldOfView = 62f;
        RenderShot(camera, target, new Vector3(0f, 42f, -98f), new Vector3(0f, 7.6f, -60f), "32-front-bridge-three-platforms.png");
        camera.fieldOfView = 55f;
        RenderShot(camera, target, new Vector3(-24f, 14.5f, -72f), new Vector3(-22f, 7.9f, -60f), "33-front-bridge-left-platform.png");
        RenderShot(camera, target, new Vector3(36f, 12.5f, -68.5f), new Vector3(27f, 7.9f, -60f), "34-front-bridge-stair-setback.png");
        camera.fieldOfView = 52f;
        RenderShot(camera, target, new Vector3(42f, 14.5f, -73f), new Vector3(27.2f, 7.9f, -60.5f), "35-front-bridge-apron-widened.png");
        camera.fieldOfView = 60f;
        RenderShot(camera, target, new Vector3(0f, 26f, -96f), new Vector3(0f, 7.8f, -59.5f), "36-front-bridge-aprons-overview.png");
        foreach (int side in new[] { -1, 1 })
        {
            string label = side < 0 ? "left" : "right";
            camera.fieldOfView = 47f;
            RenderShot(camera, target, new Vector3(side * 35f, 6.6f, -72f),
                new Vector3(side * 33f, 5.45f, -60f), $"37-bridge-flight-{label}.png");
            camera.fieldOfView = 54f;
            RenderShot(camera, target, new Vector3(side * 31f, 5.9f, -67f),
                new Vector3(side * 28.5f, 7.82f, -62.1f), $"38-bridge-frame-{label}.png");
            RenderShot(camera, target, new Vector3(side * 33.5f, 11f, -55f),
                new Vector3(side * 29f, 8.1f, -60f), $"39-bridge-landing-{label}.png");
        }
    }

    private static void RenderRearPreviews(Camera camera, RenderTexture target)
    {
        camera.fieldOfView = 50f;
        RenderShot(camera, target, new Vector3(88f, 68f, 147f), new Vector3(0f, 3f, 79f), "15-rear-passage.png");
        camera.fieldOfView = 68f;
        RenderShot(camera, target, new Vector3(-28f, 2.8f, 123f), new Vector3(-27f, 7f, 54f), "16-rear-freight-approach.png");
        RenderShot(camera, target, new Vector3(13f, 8.3f, 63f), new Vector3(27f, 7.7f, 55f), "17-rear-loading-door.png");
    }

    private static Vector3 FindWingObservationPoint(Dictionary<string, MapForgeObjectProperties> objects, float side)
    {
        string lane = side < 0f ? "pump" : "workshop";
        Bounds deck = objects["wing-" + lane + "-lookout"].GetComponentInChildren<Renderer>().bounds;
        Vector3 Chest(string node) => objects["route-cargo-" + lane + "-" + node].transform.position + Vector3.up * 1.4f;
        Vector3 outerRoad = Chest("turn");
        Vector3 ramp = Vector3.Lerp(Chest("toe"), Chest("crest"), .65f);
        Vector3 start = Chest("start");
        var approach = new[] { outerRoad, ramp, outerRoad + Vector3.forward * .4f, ramp + Vector3.forward * .4f };
        var approachBlockers = new HashSet<string>();
        int concealed = 0;
        bool Visible(Vector3 eye, Vector3 target) =>
            !Physics.Linecast(eye, target, ~0, QueryTriggerInteraction.Ignore);
        for (float inset = .8f; inset < deck.size.x - .6f; inset += .5f)
        for (float z = deck.min.z + .7f; z < deck.max.z - .6f; z += .4f)
        {
            float x = side < 0f ? deck.min.x + inset : deck.max.x - inset;
            Vector3 eye = new Vector3(x, deck.max.y + 1.7f, z);
            if (Physics.CheckCapsule(eye - Vector3.up * 1.3f, eye, .28f, ~0, QueryTriggerInteraction.Ignore))
                continue;
            if (Visible(eye, start)) continue;
            concealed++;
            bool unobstructed = true;
            foreach (Vector3 target in approach)
            {
                if (!Physics.Linecast(eye, target, out var hit, ~0, QueryTriggerInteraction.Ignore)) continue;
                approachBlockers.Add(hit.collider.name);
                unobstructed = false;
            }
            if (unobstructed) return eye;
        }
        throw new InvalidOperationException($"No standing view of the {lane} approach and ramp. " +
            $"{concealed} positions conceal the spawn; approach blockers: {string.Join(", ", approachBlockers)}.");
    }
    private static void RenderWingPreviews(Camera camera, RenderTexture target)
    {
        var objects = UnityEngine.Object.FindObjectsByType<MapForgeObjectProperties>(FindObjectsSortMode.None)
            .ToDictionary(item => item.objectId);
        camera.farClipPlane = 420f;
        camera.fieldOfView = 57f;
        RenderShot(camera, target, new Vector3(0f, 196f, -121f), new Vector3(0f, 0f, 9f), "18-wing-site-overview.png");
        camera.fieldOfView = 64f;
        RenderShot(camera, target, new Vector3(-106f, 42f, -53f), new Vector3(-100f, 0f, -4f), "19-cooling-wing.png");
        RenderShot(camera, target, new Vector3(106f, 42f, -53f), new Vector3(100f, 0f, -4f), "20-heavy-workshop-wing.png");
        RenderShot(camera, target, FindWingObservationPoint(objects, 1f), new Vector3(98f, 0f, SideLaneZ), "21-crane-cab-view.png");
        RenderShot(camera, target, FindWingObservationPoint(objects, -1f), new Vector3(-98f, 0f, SideLaneZ), "22-valve-gallery-view.png");
    }
}
