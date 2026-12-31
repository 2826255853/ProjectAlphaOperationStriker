using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Runtime HUD for wave progress, incoming routes and core breaches.
/// </summary>
public sealed class WaveStatusUI : MonoBehaviour
{
    private static readonly Color AccentColor = VisorHud.Cyan;
    private static readonly Color AlertColor = new Color(1f, 0.42f, 0.36f, 1f);
    private const string GuideSeenKey = "AlphaStriker.WaveHud.GuideSeen";
    private const float GuideCombatSeconds = 10f;
    private const float LeakHoldSeconds = 6f;

    private readonly SortedDictionary<string, int> leakedRoutes = new SortedDictionary<string, int>(StringComparer.Ordinal);
    private EnemySpawnPoint[] spawnPoints = Array.Empty<EnemySpawnPoint>();
    private EnemyCore core;
    private Guid runId;
    private int currentWave;
    private int totalWaves;
    private float waitTime;
    private bool allCompleted;
    private float nextRefreshTime;
    private int forecastWave;
    private string groundForecast;
    private string airForecast;
    private bool hasAirRaid;
    private int leakWave;
    private float lastLeakTime;
    private string leakSummary;
    private bool showGuide;
    private float combatGuideTime;
    private GUIStyle waveStyle;
    private GUIStyle valueStyle;
    private GUIStyle labelStyle;
    private GUIStyle accentStyle;
    private GUIStyle resultStyle;
    private GUIStyle resultHintStyle;
    private GUIStyle intelStyle;
    private GUIStyle guideStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateForScene()
    {
        if (FindAnyObjectByType<WaveStatusUI>() != null) return;
        var hudObject = new GameObject("Wave Status UI");
        DontDestroyOnLoad(hudObject);
        hudObject.AddComponent<WaveStatusUI>();
    }

    private void OnEnable()
    {
        EnemyInstance.CoreReached += HandleCoreReached;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        ResetMatch(EconomyManager.Instance != null ? EconomyManager.Instance.RunId : Guid.Empty);
    }

    private void OnDisable()
    {
        EnemyInstance.CoreReached -= HandleCoreReached;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        spawnPoints = Array.Empty<EnemySpawnPoint>();
        core = null;
        ResetMatch(Guid.Empty);
    }

    private void ResetMatch(Guid id)
    {
        runId = id;
        nextRefreshTime = 0f;
        currentWave = 0;
        forecastWave = 0;
        leakWave = 0;
        leakSummary = null;
        leakedRoutes.Clear();
        combatGuideTime = 0f;
        showGuide = PlayerPrefs.GetInt(GuideSeenKey) == 0;
    }

    private void Update()
    {
        EconomyManager wallet = EconomyManager.Instance;
        if (wallet != null && wallet.RunId != runId) ResetMatch(wallet.RunId);

        bool refresh = Time.unscaledTime >= nextRefreshTime;
        if (refresh)
        {
            spawnPoints = FindObjectsByType<EnemySpawnPoint>(FindObjectsSortMode.None);
            if (core == null) core = FindAnyObjectByType<EnemyCore>();
            nextRefreshTime = Time.unscaledTime + 0.5f;
        }

        currentWave = EnemySpawnPoint.GetWaveStatus(spawnPoints, out totalWaves, out waitTime, out allCompleted);
        int nextForecastWave = waitTime > 0f ? currentWave : 0;
        if (nextForecastWave > 0 && (refresh || nextForecastWave != forecastWave))
            RefreshForecast(nextForecastWave);
        forecastWave = nextForecastWave;

        if (BossEntranceCinematicState.IsPlaying || GameStartMenu.CursorOwned || TrapSelectionMenu.IsOpen || currentWave == 0
            || allCompleted || (GameFlowManager.Instance != null && GameFlowManager.Instance.CurrentResult != GameFlowManager.Result.Playing))
            return;

        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
        {
            foreach (EnemySpawnPoint point in spawnPoints)
                if (point != null && point.isActiveAndEnabled) point.SkipWait();
        }

        if (showGuide && waitTime <= 0f)
        {
            combatGuideTime += Time.deltaTime;
            if (combatGuideTime >= GuideCombatSeconds)
            {
                showGuide = false;
                PlayerPrefs.SetInt(GuideSeenKey, 1);
                PlayerPrefs.Save();
            }
        }
    }

    private void HandleCoreReached(EnemyInstance enemy)
    {
        if (enemy.WaveNumber <= 0) return;
        if (runId != enemy.RunId) ResetMatch(enemy.RunId);
        if (leakWave != enemy.WaveNumber)
        {
            leakWave = enemy.WaveNumber;
            leakedRoutes.Clear();
        }

        lastLeakTime = Time.time;
        string direction = GetEntranceDirection(enemy.SpawnPoint);
        if (enemy.MonsterType == MonsterType.Flying) direction += "空中";
        leakedRoutes.TryGetValue(direction, out int count);
        leakedRoutes[direction] = count + 1;

        var labels = new List<string>(leakedRoutes.Count);
        foreach (var route in leakedRoutes)
            labels.Add($"{route.Key} ×{route.Value}");
        leakSummary = $"漏怪  ·  {string.Join("、", labels)}";
    }

    private void RefreshForecast(int wave)
    {
        var ground = new SortedSet<string>(StringComparer.Ordinal);
        var upper = new SortedSet<string>(StringComparer.Ordinal);
        var ascending = new SortedSet<string>(StringComparer.Ordinal);
        var air = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (EnemySpawnPoint point in spawnPoints)
        {
            if (point == null || !point.IsForecastEntrance(wave)) continue;
            string direction = GetEntranceDirection(point);
            if (point.GetMonsterTypeForWave(wave) == MonsterType.Flying)
            {
                air.TryGetValue(direction, out int count);
                air[direction] = count + point.GetEnemiesPerWave(wave);
                continue;
            }

            GetRouteFloors(point, out bool usesGround, out bool usesUpper);
            if (usesGround && usesUpper) ascending.Add(direction);
            else if (usesUpper) upper.Add(direction);
            else ground.Add(direction);
        }

        var lines = new List<string>(3);
        if (ground.Count > 0) lines.Add($"一层  ·  {string.Join("、", ground)}");
        if (upper.Count > 0) lines.Add($"二层  ·  {string.Join("、", upper)}");
        if (ascending.Count > 0) lines.Add($"一层 → 二层  ·  {string.Join("、", ascending)}");
        groundForecast = string.Join("\n", lines);
        hasAirRaid = air.Count > 0;
        var airLabels = new List<string>(air.Count);
        foreach (var route in air)
            airLabels.Add($"{route.Key} ×{route.Value}");
        airForecast = hasAirRaid ? $"空袭  ·  {string.Join("、", airLabels)}" : "本波无空袭";
    }

    private static void GetRouteFloors(EnemySpawnPoint point, out bool ground, out bool upper)
    {
        // The authored walking points use floor surfaces. The core model sits above its floor.
        float groundY = point.PathGrid != null
            ? point.PathGrid.CellToWorld(Vector2Int.zero).y
            : point.transform.position.y;
        const float upperFloorThreshold = 3f;
        ground = true;
        upper = false;
        if (!point.TryGetComponent<AuthoredMonsterRoute>(out var route)) return;

        bool foundGround = false;
        foreach (AuthoredMonsterRoute.Route branch in route.Routes)
        {
            foreach (Transform step in branch.points)
            {
                if (step == null) continue;
                if (step.position.y - groundY >= upperFloorThreshold) upper = true;
                else foundGround = true;
            }
        }
        ground = foundGround || !upper;
    }

    private static string GetEntranceDirection(EnemySpawnPoint point)
    {
        if (point.TryGetComponent<MapForgeObjectProperties>(out var properties))
        {
            switch (properties.objectId)
            {
                case "enemy-spawn-left": return "左路";
                case "enemy-spawn-middle": return "中路";
                case "enemy-spawn-right": return "右路";
                case "enemy-spawn-upper-left": return "后场左侧";
                case "enemy-spawn-upper-right": return "后场右侧";
                case "enemy-spawn-pump": return "西侧冷却泵房";
                case "enemy-spawn-workshop": return "东侧车间";
                case "enemy-spawn-flying-front-left": return "前场左侧";
                case "enemy-spawn-flying-front-right": return "前场右侧";
                case "enemy-spawn-flying-rear-left": return "后场左侧";
                case "enemy-spawn-flying-rear-right": return "后场右侧";
            }
        }
        switch (point.name)
        {
            case "Enemy Spawn Left": return "左路";
            case "Enemy Spawn Center": return "中路";
            case "Enemy Spawn Right": return "右路";
        }
        if (point.Core == null) return point.name;
        Vector3 fromCore = point.transform.position - point.Core.Position;
        if (Mathf.Abs(fromCore.x) > Mathf.Abs(fromCore.z))
            return fromCore.x > 0f ? "东侧" : "西侧";
        return fromCore.z >= 0f ? "北侧" : "南侧";
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || BossEntranceCinematicState.IsPlaying) return;
        // The start menu is a full-screen overlay; keep the gameplay HUD out of it.
        if (GameStartMenu.CursorOwned || TrapSelectionMenu.IsOpen) return;
        GameFlowManager flow = GameFlowManager.Instance;
        bool playing = flow == null || flow.CurrentResult == GameFlowManager.Result.Playing;
        if (!playing)
        {
            EnsureStyles();
            string message = flow.CurrentResult == GameFlowManager.Result.Victory ? "游戏胜利" : "游戏失败";
            VisorHud.Label(new Rect(Screen.width * 0.5f - 180f, Screen.height * 0.5f - 40f, 360f, 80f), message, resultStyle);
            double remaining = System.Math.Ceiling(flow.ReturnSecondsRemaining);
            string hint = remaining > 0 ? $"{remaining} 秒后返回主菜单 · 按 G 立即返回" : "按 G 返回主菜单";
            VisorHud.Label(new Rect(Screen.width * 0.5f - 180f, Screen.height * 0.5f + 30f, 360f, 28f),
                hint, resultHintStyle);
        }
        bool showLeak = leakSummary != null && (Time.time - lastLeakTime < LeakHoldSeconds
            || (playing && forecastWave == 0 && !allCompleted && currentWave == leakWave));
        WaveManager waves = WaveManager.Instance;
        bool bossStage = playing && waves != null && waves.Phase != WaveManager.BossPhase.RegularWaves;
        float intelTop = 18f;
        if (bossStage && currentWave > 0 && totalWaves > 0 && waves.Bosses.Count > 0)
        {
            EnsureStyles();
            intelTop = DrawBossBars(waves.Bosses);
        }
        if (showLeak || (playing && currentWave > 0 && !allCompleted && (showGuide || forecastWave > 0)))
            DrawIntel(playing, showLeak, intelTop);
        if (currentWave <= 0 || totalWaves <= 0) return;
        EnsureStyles();
        using var projection = VisorHud.Project(new Rect(22f, 18f, 244f, 144f));
        VisorHud.Line(new Rect(23f, 23f, 4f, 23f), AccentColor);
        string title = bossStage ? "最终首领战" : $"波次  {Mathf.Max(1, currentWave):00} / {totalWaves:00}";
        VisorHud.Label(new Rect(36f, 16f, 230f, 34f), title, waveStyle);

        if (bossStage)
        {
            string status = waves.Phase == WaveManager.BossPhase.Preparing
                ? $"首领将在 {Mathf.CeilToInt(waves.BossWaitRemaining)} 秒后入侵"
                : waves.Bosses.Count > 0 ? "阻止首领抵达核心" : "清除剩余敌人";
            VisorHud.Label(new Rect(24f, 49f, 246f, 24f), status, accentStyle);
            if (waves.Phase == WaveManager.BossPhase.Preparing)
                VisorHud.Label(new Rect(24f, 73f, 246f, 21f), "按 G 跳过等待", guideStyle);
        }
        else if (playing && waitTime > 0f)
        {
            VisorHud.Label(new Rect(24f, 49f, 246f, 24f),
                $"下一波将在 {Mathf.CeilToInt(waitTime)} 秒后开始", accentStyle);
            VisorHud.Label(new Rect(24f, 73f, 246f, 21f), "按 G 跳过等待", guideStyle);
        }
        else if (playing || allCompleted)
        {
            VisorHud.Label(new Rect(24f, 49f, 246f, 24f),
                allCompleted ? "全部波次完成" : "本波进行中", accentStyle);
        }
        if (core != null)
            DrawVital("核心", 98f, core.CurrentHealth, core.MaxHealth, VisorHud.Blue);
        PlayerHealth player = PlayerHealth.Instance;
        if (player != null)
            DrawPlayerVital(player);
    }

    private void DrawPlayerVital(PlayerHealth player)
    {
        float scale = Mathf.Clamp(Screen.height / 900f, .68f, 1.45f);
        float size = 48f * scale;
        float left = 22f * scale;
        float bottom = 18f * scale;
        float y = Screen.height - bottom - size;
        float barX = left + size + 12f * scale;
        float barWidth = Mathf.Max(86f, Mathf.Min(230f * scale, Screen.width - barX - 18f * scale));
        Rect group = new Rect(left, y, size + 12f * scale + barWidth, size);
        using var projection = VisorHud.Project(group);

        DrawHexAvatar(new Rect(left, y, size, size));
        float fraction = Mathf.Clamp01(player.CurrentHealth / Mathf.Max(1f, player.MaxHealth));
        Color color = fraction <= .25f ? AlertColor : AccentColor;
        valueStyle.normal.textColor = fraction <= .25f ? AlertColor : VisorHud.Ice;
        VisorHud.Label(new Rect(barX, y + 1f * scale, barWidth, 19f * scale),
            $"{player.CurrentHealth:0.#} / {player.MaxHealth:0.#}", valueStyle);
        DrawGauge(new Rect(barX, y + 27f * scale, barWidth, 7f * scale), fraction, color);
        VisorHud.Label(new Rect(barX, y + 34f * scale, barWidth, 14f * scale), "玩家", accentStyle);
    }

    private static void DrawHexAvatar(Rect rect)
    {
        float scale = rect.width / 48f;
        Vector2 center = rect.center;
        Vector2[] points =
        {
            new Vector2(center.x, rect.y), new Vector2(rect.xMax, rect.y + rect.height * .25f),
            new Vector2(rect.xMax, rect.y + rect.height * .75f), new Vector2(center.x, rect.yMax),
            new Vector2(rect.x, rect.y + rect.height * .75f), new Vector2(rect.x, rect.y + rect.height * .25f)
        };
        for (int i = 0; i < points.Length; i++)
            DrawHudStroke(points[i], points[(i + 1) % points.Length], VisorHud.Cyan, 2f * scale);

        // Compact helmet-and-shoulders mark remains legible at small resolutions.
        DrawHudStroke(center + new Vector2(-8f, -2f) * scale, center + new Vector2(-5f, -9f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(-5f, -9f) * scale, center + new Vector2(5f, -9f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(5f, -9f) * scale, center + new Vector2(8f, -2f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(-8f, -2f) * scale, center + new Vector2(8f, -2f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(0f, 2f) * scale, center + new Vector2(0f, 7f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(-12f, 14f) * scale, center + new Vector2(-8f, 8f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(-8f, 8f) * scale, center + new Vector2(8f, 8f) * scale, VisorHud.Ice, 2f * scale);
        DrawHudStroke(center + new Vector2(8f, 8f) * scale, center + new Vector2(12f, 14f) * scale, VisorHud.Ice, 2f * scale);
    }

    private static void DrawHudStroke(Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        GUI.color = color;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, from);
        GUI.DrawTexture(new Rect(from.x, from.y - thickness * .5f, delta.magnitude, thickness), Texture2D.whiteTexture);
        GUI.matrix = oldMatrix;
        GUI.color = oldColor;
    }

    private void DrawVital(string title, float y, float value, float max, Color color)
    {
        float fraction = Mathf.Clamp01(value / Mathf.Max(1f, max));
        if (fraction <= .25f) color = AlertColor;
        VisorHud.Label(new Rect(24f, y, 60f, 22f), title, labelStyle);
        valueStyle.normal.textColor = fraction <= .25f ? AlertColor : VisorHud.Ice;
        VisorHud.Label(new Rect(80f, y, 174f, 22f), $"{value:0.#} / {max:0.#}", valueStyle);
        DrawGauge(new Rect(25f, y + 24f, 228f, 4f), fraction, color);
    }

    private static void DrawGauge(Rect bar, float fraction, Color color)
    {
        VisorHud.Line(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), VisorHud.Ink);
        VisorHud.Line(bar, VisorHud.Navy);
        float pitch = bar.width * .1f;
        Rect fill = new Rect(bar.x, bar.y, bar.width * fraction, bar.height);
        if (fill.width > 0f) VisorHud.Line(fill, color);
        for (int i = 1; i < 10; ++i)
            VisorHud.Line(new Rect(bar.x + i * pitch - 1f, bar.y, 2f, bar.height), VisorHud.Ink);
    }

    private float DrawBossBars(IReadOnlyList<EnemyInstance> bosses)
    {
        const float gap = 8f;
        const float minBarWidth = 236f;
        // Keep the wave display and the kill feed clear, stacking bosses on smaller screens.
        float available = Mathf.Max(minBarWidth, Screen.width - 580f);
        int columns = Mathf.Clamp(Mathf.FloorToInt((available + gap) / (minBarWidth + gap)), 1, bosses.Count);
        float width = Mathf.Min(340f, (available - gap * (columns - 1)) / columns);
        for (int i = 0; i < bosses.Count; i++)
        {
            int column = i % columns;
            int rowSize = Mathf.Min(columns, bosses.Count - i + column);
            float left = Mathf.Max(275f, (Screen.width - rowSize * width - (rowSize - 1) * gap) * 0.5f);
            Rect panel = new Rect(left + column * (width + gap), 18f + (i / columns) * 52f, width, 46f);
            EnemyInstance boss = bosses[i];
            if (boss == null) continue;
            EnemyHealth health = boss.Health;
            using var projection = VisorHud.Project(panel);
            string hp = $"{Mathf.CeilToInt(health.CurrentHealth)} / {Mathf.CeilToInt(health.MaxHealth)}";
            float hpWidth = labelStyle.CalcSize(new GUIContent(hp)).x;
            VisorHud.Label(new Rect(panel.xMax - 8f - hpWidth, panel.y + 2f, hpWidth, 26f), hp, labelStyle);
            VisorHud.Label(new Rect(panel.x + 8f, panel.y + 2f, width - hpWidth - 20f, 26f), boss.DisplayName, labelStyle);
            Rect bar = new Rect(panel.x + 8f, panel.y + 31f, panel.width - 16f, 7f);
            DrawGauge(bar, Mathf.Clamp01(health.CurrentHealth / Mathf.Max(1f, health.MaxHealth)), AlertColor);
        }
        return 18f + Mathf.CeilToInt(bosses.Count / (float)columns) * 52f;
    }

    private void DrawIntel(bool playing, bool showLeak, float top)
    {
        const float left = 290f;
        const float padding = 12f;
        float width = Mathf.Min(440f, Screen.width - left - 18f);
        if (width < 100f) return;
        float textWidth = width - 2f * padding;
        EnsureStyles();

        bool showForecast = playing && forecastWave > 0;
        bool showHint = playing && showGuide && currentWave > 0 && !allCompleted;
        string hint = showForecast && combatGuideTime <= 0f
            ? "先看小地图路线，按 4–8 选陷阱，左键放置。"
            : TrapPlacementController.IsPlacementModeActive
                ? "按 Esc 退出放置，沿小地图找漏网敌人，开火补漏。"
                : "沿小地图找漏网敌人，开火补漏。";

        float groundHeight = showForecast ? Measure(groundForecast, intelStyle, textWidth) : 0f;
        float airHeight = showForecast ? Measure(airForecast, intelStyle, textWidth) : 0f;
        float leakHeight = showLeak ? Measure(leakSummary, intelStyle, textWidth) : 0f;
        float guideHeight = showHint ? Measure(hint, guideStyle, textWidth) : 0f;
        float height = 2f * padding + groundHeight + airHeight + leakHeight + guideHeight;
        using var projection = VisorHud.Project(new Rect(left, top, width, height));
        VisorHud.Line(new Rect(left, top + padding + 3f, 3f, 14f), showLeak ? AlertColor : VisorHud.Blue);
        float y = top + padding;
        DrawIntelLine(leakSummary, intelStyle, AlertColor, left + padding, ref y, textWidth, leakHeight);
        DrawIntelLine(groundForecast, intelStyle, VisorHud.Ice, left + padding, ref y, textWidth, groundHeight);
        DrawIntelLine(airForecast, intelStyle, hasAirRaid ? AccentColor : VisorHud.Ice, left + padding, ref y, textWidth, airHeight);
        DrawIntelLine(hint, guideStyle, VisorHud.Ice, left + padding, ref y, textWidth, guideHeight);
    }

    private static float Measure(string text, GUIStyle style, float width) =>
        string.IsNullOrEmpty(text) ? 0f : style.CalcHeight(new GUIContent(text), width) + 4f;

    private static void DrawIntelLine(string text, GUIStyle style, Color color, float x, ref float y, float width, float height)
    {
        if (height <= 0f) return;
        style.normal.textColor = color;
        VisorHud.Label(new Rect(x, y, width, height), text, style);
        y += height;
    }

    private void EnsureStyles()
    {
        if (labelStyle != null) return;
        labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(),
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = VisorHud.Ice }
        };
        waveStyle = new GUIStyle(labelStyle) { fontSize = 24 };
        valueStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleRight };
        accentStyle = new GUIStyle(labelStyle)
        {
            fontSize = 17,
            normal = { textColor = AccentColor }
        };
        intelStyle = new GUIStyle(labelStyle) { fontSize = 16, wordWrap = true };
        guideStyle = new GUIStyle(intelStyle) { fontSize = 15, fontStyle = FontStyle.Normal };
        resultStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 42,
            fontStyle = FontStyle.Bold,
            normal = { textColor = VisorHud.Ice }
        };
        resultHintStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter };
    }
}
