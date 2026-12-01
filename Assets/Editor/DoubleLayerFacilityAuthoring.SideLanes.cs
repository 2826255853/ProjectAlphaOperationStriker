using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string SideLaneBarrierRoot = "Facility Side Door Road Barriers";
    private const float SideLaneHalfWidth = 4f;
    private const float SideLaneApronX = 49f;
    private const float SideLaneYardTurnX = 105f;
    private static string SideLaneOutput => Path.Combine(OutputDirectory, "side-door-lanes");

    private static void AlignFacilitySideApproaches(Dictionary<string, MapForgeObjectProperties> objects)
    {
        foreach (string wing in new[] { "pump", "workshop" })
        {
            string prefix = "route-cargo-" + wing + "-";
            foreach (var (marker, absoluteX) in new[]
            {
                ("mouth", SideLaneYardTurnX), ("turn", SideLaneYardTurnX),
                ("shutter", SideLaneApronX), ("apron", SideLaneApronX)
            })
            {
                Transform point = objects[prefix + marker].transform;
                Vector3 position = point.position;
                position.x = Mathf.Sign(position.x) * absoluteX;
                point.position = position;
            }
        }
        Physics.SyncTransforms();
    }

    private static bool IsAxisAligned(Vector3 a, Vector3 b) =>
        Mathf.Abs(a.x - b.x) < .01f || Mathf.Abs(a.z - b.z) < .01f;

    private static bool InsideSideLaneSegment(Vector3 point, Vector3 start, Vector3 end) =>
        point.x > Mathf.Min(start.x, end.x) - SideLaneHalfWidth &&
        point.x < Mathf.Max(start.x, end.x) + SideLaneHalfWidth &&
        point.z > Mathf.Min(start.z, end.z) - SideLaneHalfWidth &&
        point.z < Mathf.Max(start.z, end.z) + SideLaneHalfWidth;

    private static void CreateFacilitySideLaneBarriers(Transform world)
    {
        Transform previous = world.Find(SideLaneBarrierRoot);
        if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
        Transform root = new GameObject(SideLaneBarrierRoot).transform;
        root.SetParent(world, false);
        Material concrete = LoadRoadsideWallMaterial("Side Door Barrier Concrete", new Color32(153, 151, 136, 255));
        Material steel = LoadRoadsideWallMaterial("Roadside Trap Panel Trim", new Color32(49, 56, 62, 255));
        Material amber = LoadRoadsideWallMaterial("Roadside Trap Panel Orange", new Color32(255, 126, 26, 255));

        foreach (int sign in new[] { -1, 1 })
        {
            Transform side = new GameObject(sign < 0 ? "West Pump Road" : "East Workshop Road").transform;
            side.SetParent(root, false);
            // The shoulders widen around both bends for the swept cargo footprint.
            // Openings at x = +/-40 keep the existing service walk continuous.
            foreach (var (name, from, to) in new[]
            {
                ("North approach", new Vector2(59.8f, 2.55f), new Vector2(41.35f, 2.55f)),
                ("North shoulder", new Vector2(41.35f, 2.55f), new Vector2(41.35f, -12.8f)),
                ("North doorway", new Vector2(38.7f, -12.8f), new Vector2(36.85f, -12.8f)),
                ("South approach", new Vector2(59.8f, -10.75f), new Vector2(56.6f, -10.75f)),
                ("South shoulder", new Vector2(56.6f, -10.75f), new Vector2(56.6f, -22.45f)),
                ("South bend", new Vector2(52.6f, -25.65f), new Vector2(42.4f, -25.65f)),
                ("South return", new Vector2(42.4f, -25.65f), new Vector2(42.4f, -23.6f)),
                ("South doorway", new Vector2(38.7f, -23.6f), new Vector2(36.85f, -23.6f))
            })
            {
                Vector3 start = new Vector3(sign * from.x, 0f, from.y);
                Vector3 end = new Vector3(sign * to.x, 0f, to.y);
                Transform guard = new GameObject(name).transform;
                guard.SetParent(side, false);
                Vector3 travel = end - start;
                guard.SetPositionAndRotation((start + end) * .5f,
                    Quaternion.LookRotation(Vector3.Cross(travel, Vector3.up), Vector3.up));
                float length = travel.magnitude;

                var collision = guard.gameObject.AddComponent<BoxCollider>();
                collision.center = Vector3.up * .59f;
                collision.size = new Vector3(length, 1.18f, .42f);
                AddRoadsideWallVisual(guard, "Concrete footing", concrete, 0f, .16f, length + .16f, .48f);
                AddRoadsideWallVisual(guard, "Concrete curb", concrete, .16f, .36f, length + .16f, .32f);
                AddRoadsideWallVisual(guard, "Steel lower rail", steel, .59f, .66f, length + .08f, .09f);
                AddRoadsideWallVisual(guard, "Steel upper rail", steel, 1.03f, 1.14f, length + .08f, .14f);
                int bays = Mathf.CeilToInt(length / 3f);
                for (int i = 0; i < bays; i++)
                {
                    float offset = ((i + .5f) / bays - .5f) * length;
                    AddRoadsideWallVisual(guard, "Steel post", steel, .34f, 1.18f, .12f, .15f, offset);
                    AddRoadsideWallVisual(guard, "Amber reflector", amber, 1.02f, 1.14f, .34f, .16f, offset);
                }
            }

            Transform crossing = new GameObject("Marked Service Walk Crossing").transform;
            crossing.SetParent(side, false);
            crossing.position = new Vector3(sign * 40f, 0f, -18.2f);
            for (int i = -4; i <= 4; i++)
            {
                Transform stripe = AddRoadsideWallVisual(crossing, "Crossing stripe", amber, 0f, .012f, 2.2f, .34f);
                stripe.localPosition += Vector3.forward * (i * 1.2f);
            }
        }
    }

    private static void ValidateFacilitySideLaneRoutes(GameObject world, MonsterPathGrid lanes, TrapPlacementGrid road)
    {
        Transform barriers = world.transform.Find(SideLaneBarrierRoot);
        if (barriers == null || barriers.GetComponentsInChildren<BoxCollider>().Length != 16)
            throw new InvalidOperationException("Both side door lanes require their roadside barriers.");

        foreach (var spawn in world.GetComponentsInChildren<EnemySpawnPoint>())
        {
            string id = spawn.GetComponent<MapForgeObjectProperties>()?.objectId;
            if (id != PumpSpawnId && id != WorkshopSpawnId) continue;
            foreach (var branch in spawn.GetComponent<AuthoredMonsterRoute>().Routes)
            {
                for (int i = 1; i < branch.points.Length; i++)
                {
                    Transform previous = branch.points[i - 1];
                    Transform next = branch.points[i];
                    if (previous.GetComponent<MapForgeObjectProperties>().objectId.EndsWith("-door", StringComparison.Ordinal)) break;
                    Vector3 start = previous.position;
                    Vector3 end = next.position;
                    if (!IsAxisAligned(start, end))
                        throw new InvalidOperationException($"Diagonal side approach at {id}: {start} to {end}");
                    int steps = Mathf.CeilToInt(Vector3.Distance(start, end));
                    for (int step = 0; step <= steps; step++)
                    {
                        Vector3 center = Vector3.Lerp(start, end, step / (float)steps);
                        if (!lanes.TryWorldToCell(center, out var cell) || !lanes.IsOpen(cell))
                            throw new InvalidOperationException($"Closed monster route at {id}: {center}");
                    }
                }
            }

            float sign = Mathf.Sign(spawn.transform.position.x);
            foreach (Vector3 sample in new[] { new Vector3(sign * 44.5f, 0f, -18.5f), new Vector3(sign * 49.5f, 0f, -11.5f) })
            {
                lanes.TryWorldToCell(sample, out var cell);
                if (!road.IsOpen(cell) || !road.HasSurfaceSupport(cell, Vector2Int.one, null, out _))
                    throw new InvalidOperationException($"Missing side door road trap cell: {sample}");
            }
        }
        Debug.Log("FACILITY_SIDE_LANES_PASS: orthogonal routes, aligned road grids and two sets of barriers.");
    }

    [MenuItem("MapForge/Preview Facility Side Door Roads")]
    public static void RenderFacilitySideLanePreview()
    {
        ValidateSavedScene();
        Directory.CreateDirectory(SideLaneOutput);
        Camera camera = Camera.main;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        RenderTexture previousTarget = camera.targetTexture;
        RenderTexture previousActive = RenderTexture.active;
        var target = new RenderTexture(1280, 800, 24);
        try
        {
            camera.targetTexture = target;
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "west" : "east";
                RenderShot(camera, target, new Vector3(sign * 63f, 30f, -33f), new Vector3(sign * 48f, 0f, -11f),
                    side + "-overview.png", outputDirectory: SideLaneOutput);
                RenderShot(camera, target, new Vector3(sign * 52f, 2f, -17.8f), new Vector3(sign * 36f, 1.6f, -18f),
                    side + "-door.png", outputDirectory: SideLaneOutput);
            }
        }
        finally
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
