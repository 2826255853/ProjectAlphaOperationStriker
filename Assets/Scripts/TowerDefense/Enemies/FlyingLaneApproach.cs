using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural flight route for the two front airborne entrances of the Thunder Foundry
/// (DOUBLE_LAYER_FACILITY). A front monster no longer beelines at the core from its spawn:
/// it first flies straight ahead parallel to the front cargo roads, merges onto the same
/// lateral lane as the matching ground road (<c>route-cargo-left/right-*</c> at x = ±24),
/// keeps that lane at flight altitude until it is above the factory shell, then chamfers
/// onto the shared core approach axis (z = -18, the corridor the ground roads end on) and
/// lets <see cref="MonsterPathFollower"/> finish the straight core leg from there.
/// Left and right flights mirror each other and never cross the core axis early, so the
/// two streams stay on their own side until they converge at the core itself.
/// Rally positions are base altitudes: <see cref="MonsterPathFollower"/> adds the flight
/// height on top, and the base y equals the core y so the whole route stays level with the
/// final core approach (no climb or dive between legs).
/// </summary>
public static class FlyingLaneApproach
{
    /// <summary>
    /// Lane x offset of the front ground cargo roads (route-cargo-left/right tunnel and
    /// route markers run at x = ±24). The flight lane mirrors it at flight altitude.
    /// </summary>
    public const float LaneOffsetX = 24f;

    /// <summary>Factory shell front plane (front-wall-* markers at z = -29.5).</summary>
    public const float FactoryFrontZ = -29.5f;

    /// <summary>
    /// Shared east-west approach axis the ground cargo roads end on
    /// (route-cargo-route-left/right-4..6 run at z = -18).
    /// </summary>
    public const float CoreAxisZ = -18f;

    /// <summary>Distance flown straight ahead from the spawn before the lane merge starts.</summary>
    public const float StraightRunLength = 18f;

    /// <summary>Lateral distance covered by each half of the two-stage lane merge.</summary>
    public const float MergeStepX = 8f;

    /// <summary>Forward length of the chamfer that joins the lane onto the core axis.</summary>
    public const float LaneChamfer = 3.5f;

    /// <summary>
    /// True when the entrance is a front-side airborne spawn that qualifies for the lane
    /// approach: it sits on the approach side of the core and laterally outside the cargo
    /// lane. Rear entrances (and anything already inside the lane) keep their existing
    /// straight flight.
    /// </summary>
    public static bool IsFrontLaneEntrance(Vector3 spawnPosition, Vector3 corePosition)
    {
        return spawnPosition.z < corePosition.z
            && Mathf.Abs(spawnPosition.x - corePosition.x) > LaneOffsetX;
    }

    /// <summary>
    /// Builds the lane route for a front entrance. Returns false when the entrance does not
    /// qualify (rear entrance, degenerate layout); on failure <paramref name="results"/> is
    /// left empty so callers fall back to their previous straight flight. On success the
    /// list holds base positions (y without the flight-height offset) ordered from the
    /// spawn towards the final approach marker; the follower then flies the straight core
    /// leg from the last marker itself.
    /// </summary>
    public static bool TryBuildRoute(Vector3 spawnPosition, Vector3 corePosition, List<Vector3> results)
    {
        if (results == null) throw new System.ArgumentNullException(nameof(results));
        if (!IsFrontLaneEntrance(spawnPosition, corePosition)) return false;

        // Approach comes from the negative-z side; the shared axis must not sit past the core.
        float axisZ = Mathf.Min(CoreAxisZ, corePosition.z);
        int side = spawnPosition.x < corePosition.x ? -1 : 1;
        float laneX = corePosition.x + side * LaneOffsetX;
        float baseY = corePosition.y;

        results.Clear();
        // 1. Straight ahead from the spawn, parallel to the cargo roads (constant x).
        results.Add(new Vector3(spawnPosition.x, baseY, spawnPosition.z + StraightRunLength));
        // 2. Two-step S merge onto the road lane; each step is a gentle diagonal that never
        //    aims at the core, so the approach never early-cuts towards it.
        results.Add(new Vector3(spawnPosition.x - side * MergeStepX, baseY, spawnPosition.z + StraightRunLength + 10f));
        results.Add(new Vector3(laneX, baseY, spawnPosition.z + StraightRunLength + 18f));
        // 3. Long leg straight down the road lane, parallel to the ground trajectory.
        results.Add(new Vector3(laneX, baseY, FactoryFrontZ - 10.5f));
        // 4. Cross the factory front plane and stay over the shell - only past this point may
        //    the route bend towards the core.
        results.Add(new Vector3(laneX, baseY, FactoryFrontZ + 3.5f));
        // 5. Run the lane down to just before the road corner, then chamfer onto the shared
        //    core approach axis.
        results.Add(new Vector3(laneX, baseY, axisZ - 2.5f));
        results.Add(new Vector3(laneX - side * LaneChamfer, baseY, axisZ));
        // 6. Approach marker on the axis; the core leg mirrors the ground road end segment.
        results.Add(new Vector3(corePosition.x + side * 14f, baseY, axisZ));

        for (int i = 0; i < results.Count; i++)
        {
            if (!IsFinite(results[i]))
            {
                results.Clear();
                return false;
            }
        }
        // Layout sanity: the route must advance towards the core and never overshoot it.
        if (!(spawnPosition.z + StraightRunLength < results[2].z
                && results[2].z < results[3].z
                && results[3].z < results[5].z
                && results[5].z <= axisZ
                && axisZ <= corePosition.z))
        {
            results.Clear();
            return false;
        }
        return true;
    }

    private static bool IsFinite(Vector3 point)
    {
        return !float.IsNaN(point.x) && !float.IsInfinity(point.x)
            && !float.IsNaN(point.y) && !float.IsInfinity(point.y)
            && !float.IsNaN(point.z) && !float.IsInfinity(point.z);
    }
}
