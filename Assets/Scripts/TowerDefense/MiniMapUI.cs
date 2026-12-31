using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Top-down route and enemy overview for the current gameplay scene.</summary>
public sealed class MiniMapUI : MonoBehaviour
{
    private const float RefreshInterval = 0.35f;
    private const float MapSide = 222f;
    private const int BossPreview = -2;
    private static readonly Color GridColor = VisorHud.WithAlpha(VisorHud.Cyan, .40f);
    private static readonly Color GridShadow = VisorHud.WithAlpha(VisorHud.Ink, .38f);
    private static readonly Color Stroke = VisorHud.WithAlpha(VisorHud.Ink, .9f);
    private static readonly Color RouteColor = VisorHud.Cyan;
    private static readonly Color GroundColor = new Color(1f, 0.25f, 0.24f, 1f);
    private static readonly Color FlyingColor = new Color(1f, 0.82f, 0.22f, 1f);
    private static readonly Color EntranceColor = VisorHud.Ice;

    private readonly List<RoutePreview> routePreviews = new List<RoutePreview>();
    private EnemySpawnPoint[] spawnPoints = System.Array.Empty<EnemySpawnPoint>();
    private EnemyInstance[] enemies = System.Array.Empty<EnemyInstance>();
    private EnemySpawnPoint[] cachedRouteEntrances = System.Array.Empty<EnemySpawnPoint>();
    private Rect mapArea;
    private Bounds worldBounds;
    private float nextRefreshTime;
    private bool hasWorldBounds;
    private int previewWave;
    private int cachedRouteWave = -1;
    private int cachedRouteSceneHandle = -1;
    private Texture2D circleTexture;
    private GUIStyle titleStyle;
    private GUIStyle legendStyle;

    private sealed class RoutePreview
    {
        public EnemySpawnPoint SpawnPoint;
        public MonsterType MonsterType;
        public readonly List<Vector3[]> Branches = new List<Vector3[]>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateForScene()
    {
        if (FindAnyObjectByType<MiniMapUI>() != null) return;
        var hudObject = new GameObject("Mini Map UI");
        DontDestroyOnLoad(hudObject);
        hudObject.AddComponent<MiniMapUI>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefreshTime) return;
        nextRefreshTime = Time.unscaledTime + RefreshInterval;
        RefreshMapData();
    }

    private void RefreshMapData()
    {
        spawnPoints = FindObjectsByType<EnemySpawnPoint>(FindObjectsSortMode.None);
        enemies = FindObjectsByType<EnemyInstance>(FindObjectsSortMode.None);
        hasWorldBounds = false;
        previewWave = 0;
        int wave = EnemySpawnPoint.GetWaveStatus(spawnPoints, out _, out float wait, out _);
        previewWave = wait > 0f ? wave : 0;
        WaveManager manager = WaveManager.Instance;
        if (manager != null && manager.Phase == WaveManager.BossPhase.Preparing
            && GameFlowManager.Instance?.CurrentResult == GameFlowManager.Result.Playing)
            previewWave = BossPreview;
        EnemyCore sceneCore = FindAnyObjectByType<EnemyCore>();

        for (int i = 0; i < spawnPoints.Length; i++)
        {
            EnemySpawnPoint spawnPoint = spawnPoints[i];
            if (spawnPoint == null) continue;
            IncludeInBounds(spawnPoint.transform.position);
            MonsterPathGrid pathGrid = spawnPoint.PathGrid;
            if (pathGrid != null)
            {
                Vector3 gridOrigin = pathGrid.transform.TransformPoint(Vector3.zero);
                Vector3 gridWidth = pathGrid.transform.TransformPoint(new Vector3(pathGrid.Columns * pathGrid.CellSize, 0f, 0f));
                Vector3 gridDepth = pathGrid.transform.TransformPoint(new Vector3(0f, 0f, pathGrid.Rows * pathGrid.CellSize));
                Vector3 gridFarCorner = pathGrid.transform.TransformPoint(new Vector3(
                    pathGrid.Columns * pathGrid.CellSize, 0f, pathGrid.Rows * pathGrid.CellSize));
                IncludeInBounds(gridOrigin);
                IncludeInBounds(gridWidth);
                IncludeInBounds(gridDepth);
                IncludeInBounds(gridFarCorner);
            }

            AuthoredMonsterRoute authoredRoute = spawnPoint.GetComponent<AuthoredMonsterRoute>();
            if (authoredRoute != null)
            {
                IReadOnlyList<AuthoredMonsterRoute.Route> routes = authoredRoute.Routes;
                for (int routeIndex = 0; routeIndex < routes.Count; routeIndex++)
                {
                    Transform[] points = routes[routeIndex]?.points;
                    if (points == null) continue;
                    for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
                        if (points[pointIndex] != null) IncludeInBounds(points[pointIndex].position);
                }
            }

            EnemyCore core = spawnPoint.Core != null ? spawnPoint.Core : sceneCore;
            if (core != null) IncludeInBounds(core.Position);
            if (spawnPoint.TargetPoint != null) IncludeInBounds(spawnPoint.TargetPoint.position);
            else IncludeInBounds(spawnPoint.TargetPosition);
            List<Transform> flyingRallyTransforms = spawnPoint.FlyingRallyPoints;
            for (int pointIndex = 0; pointIndex < flyingRallyTransforms.Count; pointIndex++)
                if (flyingRallyTransforms[pointIndex] != null) IncludeInBounds(flyingRallyTransforms[pointIndex].position);
            List<Vector3> flyingRallyPositions = spawnPoint.FlyingRallyPositions;
            for (int pointIndex = 0; pointIndex < flyingRallyPositions.Count; pointIndex++)
                if (IsFinitePosition(flyingRallyPositions[pointIndex])) IncludeInBounds(flyingRallyPositions[pointIndex]);
        }

        if (previewWave != 0)
        {
            var routeEntrances = new List<EnemySpawnPoint>();
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                EnemySpawnPoint spawnPoint = spawnPoints[i];
                if (spawnPoint == null) continue;
                bool forecast = previewWave == BossPreview ? manager.IsBossEntrance(spawnPoint)
                    : spawnPoint.IsForecastEntrance(previewWave);
                if (forecast) routeEntrances.Add(spawnPoint);
            }

            int sceneHandle = SceneManager.GetActiveScene().GetHashCode();
            if (ShouldRebuildRoutePreviews(previewWave, sceneHandle, routeEntrances))
            {
                routePreviews.Clear();
                for (int i = 0; i < routeEntrances.Count; i++)
                {
                    EnemySpawnPoint spawnPoint = routeEntrances[i];
                    AuthoredMonsterRoute authoredRoute = spawnPoint.GetComponent<AuthoredMonsterRoute>();
                    EnemyCore core = spawnPoint.Core != null ? spawnPoint.Core : sceneCore;
                    routePreviews.Add(BuildRoutePreview(spawnPoint, authoredRoute, core, previewWave));
                }
                cachedRouteWave = previewWave;
                cachedRouteSceneHandle = sceneHandle;
                cachedRouteEntrances = routeEntrances.ToArray();
            }
        }
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyInstance enemy = enemies[i];
            if (enemy != null && enemy.Resolution == EnemyInstance.ResolutionState.Alive)
                IncludeInBounds(enemy.transform.position);
        }

        if (!hasWorldBounds) worldBounds = new Bounds(Vector3.zero, new Vector3(1f, 0f, 1f));
        Vector3 size = worldBounds.size;
        size.x = Mathf.Max(10f, size.x * 1.08f);
        size.z = Mathf.Max(10f, size.z * 1.08f);
        worldBounds.size = size;
    }

    private bool ShouldRebuildRoutePreviews(int wave, int sceneHandle, List<EnemySpawnPoint> entrances)
    {
        if (wave != cachedRouteWave || sceneHandle != cachedRouteSceneHandle
            || entrances.Count != cachedRouteEntrances.Length)
            return true;

        for (int i = 0; i < entrances.Count; i++)
        {
            bool found = false;
            for (int cachedIndex = 0; cachedIndex < cachedRouteEntrances.Length; cachedIndex++)
            {
                if (entrances[i] != cachedRouteEntrances[cachedIndex]) continue;
                found = true;
                break;
            }
            if (!found) return true;
        }
        return false;
    }

    private RoutePreview BuildRoutePreview(EnemySpawnPoint spawnPoint, AuthoredMonsterRoute authoredRoute,
        EnemyCore core, int wave)
    {
        var preview = new RoutePreview
        {
            SpawnPoint = spawnPoint,
            MonsterType = spawnPoint.GetMonsterTypeForWave(wave)
        };

        if (preview.MonsterType == MonsterType.Flying)
        {
            Vector3 destination = core != null ? core.Position : GetFallbackDestination(spawnPoint);
            if (authoredRoute != null && authoredRoute.Routes.Count > 0)
            {
                IReadOnlyList<AuthoredMonsterRoute.Route> routes = authoredRoute.Routes;
                for (int i = 0; i < routes.Count; i++)
                {
                    Transform[] points = routes[i]?.points;
                    if (points == null || points.Length == 0) continue;
                    var branch = new List<Vector3> { spawnPoint.transform.position };
                    for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
                    {
                        if (points[pointIndex] == null) continue;
                        branch.Add(points[pointIndex].position);
                        IncludeInBounds(points[pointIndex].position);
                    }
                    branch.Add(destination);
                    preview.Branches.Add(branch.ToArray());
                }
                if (preview.Branches.Count > 0)
                {
                    IncludeInBounds(destination);
                    return preview;
                }
            }

            var flyingRally = new List<Vector3>();
            spawnPoint.CollectFlyingRallyPoints(1, flyingRally);
            if (flyingRally.Count > 0)
            {
                var branch = new List<Vector3> { spawnPoint.transform.position };
                for (int i = 0; i < flyingRally.Count; i++)
                {
                    branch.Add(flyingRally[i]);
                    IncludeInBounds(flyingRally[i]);
                }
                branch.Add(destination);
                preview.Branches.Add(branch.ToArray());
            }
            else
            {
                preview.Branches.Add(new[] { spawnPoint.transform.position, destination });
            }
            IncludeInBounds(destination);
            return preview;
        }

        if (authoredRoute != null && authoredRoute.Routes.Count > 0)
        {
            IReadOnlyList<AuthoredMonsterRoute.Route> routes = authoredRoute.Routes;
            for (int i = 0; i < routes.Count; i++)
            {
                Transform[] points = routes[i]?.points;
                if (points == null || points.Length == 0) continue;
                var branch = new List<Vector3>(points.Length + 2) { spawnPoint.transform.position };
                for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
                {
                    if (points[pointIndex] == null) continue;
                    branch.Add(points[pointIndex].position);
                    IncludeInBounds(points[pointIndex].position);
                }
                if (core != null)
                {
                    Vector3 end = core.Position;
                    end.y = branch[branch.Count - 1].y;
                    branch.Add(end);
                }
                preview.Branches.Add(branch.ToArray());
            }
            return preview;
        }

        Vector3 target = core != null ? core.Position : GetFallbackDestination(spawnPoint);
        var path = new List<Vector3>();
        bool viaWaypoint = core != null && spawnPoint.UseTargetWaypoint;
        Vector3 firstTarget = viaWaypoint ? GetFallbackDestination(spawnPoint) : target;
        if (spawnPoint.PathGrid != null)
        {
            bool foundPath = spawnPoint.PathGrid.TryFindPath(spawnPoint.transform.position, firstTarget,
                spawnPoint.TravelDirection, path);
            if (!foundPath) return preview;
            if (viaWaypoint)
            {
                var secondLeg = new List<Vector3>();
                if (!spawnPoint.PathGrid.TryFindPath(firstTarget, target, spawnPoint.TravelDirection, secondLeg))
                    return preview;
                path.AddRange(secondLeg);
            }
        }
        else
        {
            if (viaWaypoint) path.Add(firstTarget);
            path.Add(target);
        }
        var pointsOnPath = new Vector3[path.Count + 1];
        pointsOnPath[0] = spawnPoint.transform.position;
        for (int i = 0; i < path.Count; i++)
        {
            pointsOnPath[i + 1] = path[i];
            IncludeInBounds(path[i]);
        }
        preview.Branches.Add(pointsOnPath);
        IncludeInBounds(target);
        return preview;
    }

    private static Vector3 GetFallbackDestination(EnemySpawnPoint spawnPoint)
    {
        return spawnPoint.TargetPoint != null ? spawnPoint.TargetPoint.position : spawnPoint.TargetPosition;
    }

    private static bool IsFinitePosition(Vector3 position)
    {
        return !float.IsNaN(position.x) && !float.IsInfinity(position.x)
            && !float.IsNaN(position.y) && !float.IsInfinity(position.y)
            && !float.IsNaN(position.z) && !float.IsInfinity(position.z);
    }

    private void IncludeInBounds(Vector3 position)
    {
        if (!hasWorldBounds)
        {
            worldBounds = new Bounds(position, Vector3.zero);
            hasWorldBounds = true;
        }
        else
        {
            worldBounds.Encapsulate(position);
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || BossEntranceCinematicState.IsPlaying) return;
        if (GameStartMenu.CursorOwned || TrapSelectionMenu.IsOpen) return;
        EnsureTexturesAndStyles();

        float top = TrapPlacementController.IsPlacementModeActive ? 326f : 216f;
        float skillSpace = 112f * Mathf.Clamp(Screen.height / 1080f, .70f, 2f);
        float available = Screen.height - skillSpace - top;
        // On short viewports keep the route visible by moving the legend beside it.
        bool verticalLegend = available < 211f;
        float side = Mathf.Min(MapSide, Screen.width - 36f);
        float mapSize = Mathf.Min(side - (verticalLegend ? 66f : 16f), available - (verticalLegend ? 32f : 63f));
        if (mapSize < 76f) return;
        Rect bounds = new Rect(18f, top, side, mapSize + (verticalLegend ? 32f : 63f));
        Color previousColor = GUI.color;
        using (VisorHud.Project(bounds))
        {
            VisorHud.Label(new Rect(bounds.x + 8f, bounds.y + 2f, side - 16f, 20f),
                previewWave == BossPreview ? "路线预览  ·  首领入侵" :
                previewWave > 0 ? $"路线预览  ·  第 {previewWave} 波" : "小地图", titleStyle);

            mapArea = new Rect(bounds.x + 8f, bounds.y + 27f, mapSize, mapSize);
            DrawGrid();
            if (previewWave != 0)
            {
                DrawRoutes();
                DrawSpawnPoints();
            }
            DrawEnemies();
            Rect legend = verticalLegend
                ? new Rect(mapArea.xMax + 12f, mapArea.center.y - 36f, 40f, 72f)
                : new Rect(mapArea.x, mapArea.yMax + 5f, mapArea.width, 18f);
            DrawLegend(legend, verticalLegend);
        }
        GUI.color = previousColor;
    }

    private void DrawGrid()
    {
        // Open corners leave the playfield visible even with no routes to preview.
        for (int i = 0; i < 4; i++)
        {
            float x = (i & 1) == 0 ? mapArea.xMin : mapArea.xMax;
            float y = (i & 2) == 0 ? mapArea.yMin : mapArea.yMax;
            Vector2 corner = new Vector2(x, y);
            DrawLine(corner, corner + Vector2.right * ((i & 1) == 0 ? 12f : -12f), 2f, VisorHud.Cyan);
            DrawLine(corner, corner + Vector2.up * ((i & 2) == 0 ? 12f : -12f), 2f, VisorHud.Cyan);
        }
        for (int i = 1; i < 4; i++)
        {
            float x = Mathf.Lerp(mapArea.xMin, mapArea.xMax, i * 0.25f);
            float y = Mathf.Lerp(mapArea.yMin, mapArea.yMax, i * 0.25f);
            DrawLine(new Vector2(x, mapArea.yMin), new Vector2(x, mapArea.yMax), 1f, GridColor, true);
            DrawLine(new Vector2(mapArea.xMin, y), new Vector2(mapArea.xMax, y), 1f, GridColor, true);
        }
    }

    private void DrawRoutes()
    {
        // Branches share long runs. Paint all outlines first so one route cannot
        // overwrite the bright centre of its neighbour at a merge or a short step.
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < routePreviews.Count; i++)
        {
            RoutePreview preview = routePreviews[i];
            for (int branchIndex = 0; branchIndex < preview.Branches.Count; branchIndex++)
            {
                Vector3[] branch = preview.Branches[branchIndex];
                float width = branchIndex == 0 ? 2.5f : 2f;
                Color color = branchIndex == 0 ? RouteColor : VisorHud.Blue;
                for (int pointIndex = 1; pointIndex < branch.Length; pointIndex++)
                    DrawLine(WorldToMap(branch[pointIndex - 1]), WorldToMap(branch[pointIndex]),
                        pass == 0 ? width + 2f : width, pass == 0 ? Stroke : color, outline: false);
            }
        }
    }

    private void DrawSpawnPoints()
    {
        for (int i = 0; i < routePreviews.Count; i++)
        {
            RoutePreview preview = routePreviews[i];
            if (preview.SpawnPoint == null) continue;
            Vector2 position = WorldToMap(preview.SpawnPoint.transform.position);
            DrawEntrance(position, 12f, preview.MonsterType == MonsterType.Flying ? FlyingColor : RouteColor);
        }
    }

    private void DrawEnemies()
    {
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyInstance enemy = enemies[i];
            if (enemy == null || enemy.Resolution != EnemyInstance.ResolutionState.Alive) continue;
            DrawEnemy(WorldToMap(enemy.transform.position), enemy.MonsterType == MonsterType.Flying);
        }
    }

    private void DrawLegend(Rect rect, bool vertical)
    {
        float column = vertical ? rect.width : rect.width / 4f;
        var icon = new Vector2(rect.x + 5f, rect.y + 9f);
        Vector2 step = vertical ? new Vector2(0f, 18f) : new Vector2(column, 0f);
        Rect label = new Rect(icon.x + 6f, rect.y, column - 10f, 18f);
        DrawEnemy(icon, false);
        VisorHud.Label(label, "地面", legendStyle);
        icon += step;
        label.position += step;
        DrawEnemy(icon, true);
        VisorHud.Label(label, "空中", legendStyle);
        icon += step;
        label.position += step;
        DrawLine(icon - Vector2.right * 4f, icon + Vector2.right * 4f, 2f, RouteColor);
        VisorHud.Label(label, "路线", legendStyle);
        icon += step;
        label.position += step;
        DrawEntrance(icon, 9f, RouteColor);
        VisorHud.Label(label, "入口", legendStyle);
    }

    private Vector2 WorldToMap(Vector3 worldPosition)
    {
        float worldWidth = Mathf.Max(1f, worldBounds.size.x);
        float worldDepth = Mathf.Max(1f, worldBounds.size.z);
        float scale = Mathf.Min(mapArea.width / worldWidth, mapArea.height / worldDepth);
        Vector2 center = mapArea.center;
        // The factory front is toward negative Z, which maps to smaller GUI Y values.
        return new Vector2(
            center.x - (worldPosition.x - worldBounds.center.x) * scale,
            center.y + (worldPosition.z - worldBounds.center.z) * scale);
    }

    private void DrawEntrance(Vector2 center, float size, Color color)
    {
        DrawCircle(center, size + 3f, Stroke);
        DrawCircle(center, size, EntranceColor);
        DrawCircle(center, size - 4f, color);
    }

    private void DrawEnemy(Vector2 center, bool flying)
    {
        if (!flying)
        {
            DrawCircle(center, 10f, Stroke);
            DrawCircle(center, 7f, GroundColor);
            return;
        }

        // The silhouette also distinguishes airborne targets without relying on hue.
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = previous * Matrix4x4.TRS(center, Quaternion.Euler(0f, 0f, 45f), Vector3.one);
        GUI.color = Stroke;
        GUI.DrawTexture(new Rect(-4f, -4f, 8f, 8f), Texture2D.whiteTexture);
        GUI.color = FlyingColor;
        GUI.DrawTexture(new Rect(-2.75f, -2.75f, 5.5f, 5.5f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.matrix = previous;
    }

    private void DrawCircle(Vector2 center, float size, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), circleTexture);
        GUI.color = Color.white;
    }

    private static void DrawLine(Vector2 start, Vector2 end, float width, Color color, bool grid = false, bool outline = true)
    {
        Vector2 delta = end - start;
        if (delta.sqrMagnitude < 0.01f) return;
        Matrix4x4 oldMatrix = GUI.matrix;
        // Construct each segment in map space before applying the visor projection.
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        GUI.matrix = oldMatrix * Matrix4x4.TRS(start, Quaternion.Euler(0f, 0f, angle), Vector3.one);
        float length = delta.magnitude;
        if (outline)
        {
            GUI.color = grid ? GridShadow : Stroke;
            GUI.DrawTexture(new Rect(0f, -width * 0.5f - 1f, length, width + 2f), Texture2D.whiteTexture);
        }
        GUI.color = color;
        GUI.DrawTexture(new Rect(-.5f, -width * 0.5f, length + 1f, width), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.matrix = oldMatrix;
    }

    private void EnsureTexturesAndStyles()
    {
        if (circleTexture == null)
        {
            const int resolution = 32;
            circleTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), new Vector2((resolution - 1) * 0.5f, (resolution - 1) * 0.5f));
                float alpha = Mathf.Clamp01((resolution * 0.5f - distance) * 2f);
                circleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            circleTexture.Apply();
        }

        if (titleStyle != null) return;
        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(),
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = VisorHud.Cyan }
        };
        legendStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            padding = new RectOffset(),
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = VisorHud.Ice }
        };
    }

    private void OnDestroy()
    {
        if (circleTexture != null) Destroy(circleTexture);
    }
}
