using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Optional multi-storey mission routes attached to an enemy entrance.</summary>
[DisallowMultipleComponent]
public sealed class AuthoredMonsterRoute : MonoBehaviour
{
    private const float MinimumLateralSegmentLength = 12f;
    private const float LateralTransitionLength = 4f;

    [Serializable]
    public sealed class Route
    {
        public Transform[] points = Array.Empty<Transform>();
    }

    [SerializeField] private Route[] routes = Array.Empty<Route>();

    public IReadOnlyList<Route> Routes => routes;

    public void Configure(Transform[][] branches)
    {
        if (branches == null || branches.Length == 0)
            throw new ArgumentException("At least one authored route is required.", nameof(branches));
        routes = new Route[branches.Length];
        for (int i = 0; i < branches.Length; i++)
            routes[i] = new Route { points = (Transform[])branches[i].Clone() };
    }

    public List<Vector3> GetRoute(int spawnIndex, EnemyCore core)
    {
        return BuildRoute(spawnIndex, core, default, false, 0f, null);
    }

    /// <summary>Builds a ground route that starts at the sampled spawn position and uses a stable lateral lane.</summary>
    public List<Vector3> GetRoute(int spawnIndex, EnemyCore core, Vector3 spawnPosition, float lateralOffset)
    {
        return BuildRoute(spawnIndex, core, spawnPosition, true, lateralOffset, null);
    }

    /// <summary>Builds a lateral route only through cells marked open on the ground travel grid.</summary>
    public List<Vector3> GetRoute(int spawnIndex, EnemyCore core, Vector3 spawnPosition,
        float lateralOffset, MonsterPathGrid pathGrid)
    {
        return BuildRoute(spawnIndex, core, spawnPosition, true, lateralOffset, pathGrid);
    }

    private List<Vector3> BuildRoute(int spawnIndex, EnemyCore core, Vector3 spawnPosition,
        bool overrideStart, float lateralOffset, MonsterPathGrid pathGrid)
    {
        if (routes == null || routes.Length == 0)
            throw new InvalidOperationException("Enemy entrance has no authored routes.");
        Route route = routes[Mathf.Abs(spawnIndex - 1) % routes.Length];
        var positions = new List<Vector3>();
        foreach (Transform point in route.points)
        {
            if (point == null) throw new InvalidOperationException("An authored enemy route point is missing.");
            positions.Add(point.position);
        }
        if (positions.Count == 0) throw new InvalidOperationException("An authored enemy route is empty.");
        if (core != null)
        {
            // The decorative core is elevated above its platform; monsters finish
            // at its horizontal location while keeping their final walking height.
            Vector3 end = core.Position;
            end.y = positions[positions.Count - 1].y;
            positions.Add(end);
        }
        if (Mathf.Abs(lateralOffset) < 0.001f)
        {
            if (overrideStart) positions[0] = spawnPosition;
            return positions;
        }

        var offsetRoute = new List<Vector3> { overrideStart ? spawnPosition : positions[0] };
        for (int i = 1; i < positions.Count; i++)
        {
            Vector3 start = positions[i - 1];
            Vector3 end = positions[i];
            Vector3 segment = end - start;
            float length = segment.magnitude;
            bool isFlat = Mathf.Abs(segment.y) <= 0.01f;
            if (!isFlat || length < MinimumLateralSegmentLength)
            {
                offsetRoute.Add(end);
                continue;
            }

            Vector3 direction = segment / length;
            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            if (i == 1 && overrideStart)
            {
                Vector3 alongSegment = Vector3.ProjectOnPlane(spawnPosition - start, Vector3.up);
                start += Vector3.Project(alongSegment, direction);
                segment = end - start;
                length = segment.magnitude;
                direction = segment / length;
                right = Vector3.Cross(Vector3.up, direction).normalized;
            }
            int samples = Mathf.CeilToInt(length);
            var segmentRoute = new List<Vector3>(samples);
            bool routeFitsOpenCells = true;
            for (int sample = 1; sample <= samples; sample++)
            {
                float t = sample / (float)samples;
                float distanceFromStart = length * t;
                float fadeIn = i == 1 ? 1f : Mathf.SmoothStep(0f, 1f, distanceFromStart / LateralTransitionLength);
                float fadeOut = Mathf.SmoothStep(0f, 1f, (length - distanceFromStart) / LateralTransitionLength);
                float offset = lateralOffset * fadeIn * fadeOut;
                Vector3 point = Vector3.Lerp(start, end, t) + right * offset;
                if (!IsOpenPathCell(pathGrid, point)) routeFitsOpenCells = false;
                segmentRoute.Add(point);
            }
            if (routeFitsOpenCells) offsetRoute.AddRange(segmentRoute);
            else offsetRoute.Add(end);
        }
        return offsetRoute;
    }

    private static bool IsOpenPathCell(MonsterPathGrid grid, Vector3 point)
    {
        return grid == null || (grid.TryWorldToCell(point, out Vector2Int cell) && grid.IsOpen(cell));
    }
}
