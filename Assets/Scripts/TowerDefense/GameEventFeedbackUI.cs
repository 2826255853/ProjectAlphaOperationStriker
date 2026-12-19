using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Short visual and audio feedback for important combat events.</summary>
public sealed class GameEventFeedbackUI : MonoBehaviour
{
    private const float LeakWarningDistance = 14f;
    private const int MaxKillFeedEntries = 5;
    private const float KillFeedDuration = 4f;
    private const float FeedbackRowWidth = 236f;
    private const float FeedbackRowHeight = 30f;
    private static readonly Color KillTint = VisorHud.Cyan;
    private static GameEventFeedbackUI instance;
    private readonly HashSet<EnemyInstance> warnedEnemies = new HashSet<EnemyInstance>();
    private readonly Dictionary<int, int> countdownSeconds = new Dictionary<int, int>();
    private readonly List<EnemyInstance> resolvedEnemies = new List<EnemyInstance>();
    private readonly List<(string Text, float ExpiresAt)> killFeed = new List<(string, float)>(MaxKillFeedEntries);
    private readonly GUIContent bannerContent = new GUIContent();
    private readonly GUIContent killFeedContent = new GUIContent();
    private GUIStyle bannerStyle;
    private GUIStyle killFeedStyle;
    private AudioSource audioSource;
    private string message;
    private Color tint;
    private Color flashTint;
    private float messageUntil;
    private float flashUntil;
    private float nextCountdownPoll;
    private int killStreak;
    private float lastKillTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureCreated()
    {
        if (instance != null) return;
        var host = new GameObject("Game Event Feedback");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<GameEventFeedbackUI>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        var sourceObject = new GameObject("Feedback Audio");
        sourceObject.transform.SetParent(transform, false);
        audioSource = sourceObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        EnemyInstance.Spawned += HandleSpawned;
        EnemyInstance.Resolved += HandleResolved;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
        EnemyInstance.Spawned -= HandleSpawned;
        EnemyInstance.Resolved -= HandleResolved;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        warnedEnemies.Clear();
        countdownSeconds.Clear();
        killFeed.Clear();
        killStreak = 0;
    }

    private void HandleSpawned(EnemyInstance enemy)
    {
        if (enemy == null) return;
        warnedEnemies.Add(enemy);
        if (enemy.WaveNumber > 0 && enemy.SpawnIndexInWave == 1)
        {
            countdownSeconds.Remove(enemy.WaveNumber);
            Show($"第 {enemy.WaveNumber} 波开始", VisorHud.Cyan, 1.6f, 720f, 0.16f);
        }
    }

    private void HandleResolved(EnemyInstance enemy, EnemyInstance.ResolutionState result)
    {
        if (enemy == null) return;
        warnedEnemies.Remove(enemy);
        if (result == EnemyInstance.ResolutionState.Killed)
        {
            killStreak = Time.time - lastKillTime <= 2.5f ? killStreak + 1 : 1;
            lastKillTime = Time.time;
            string suffix = killStreak >= 3 ? $"  连杀 ×{killStreak}" : string.Empty;
            string label = string.IsNullOrEmpty(enemy.DisplayName) ? "击杀确认" : $"击杀 {enemy.DisplayName}";
            if (killFeed.Count == MaxKillFeedEntries) killFeed.RemoveAt(killFeed.Count - 1);
            killFeed.Insert(0, (label + suffix, Time.unscaledTime + KillFeedDuration));
            FlashAndPlayTone(KillTint, 1080f + killStreak * 35f, 0.1f);
        }
        else if (result == EnemyInstance.ResolutionState.Leaked)
        {
            Show($"{GetWarningSubject(enemy)}已突破防线", new Color(1f, 0.2f, 0.16f), 1.7f, 145f, 0.42f);
        }
    }

    private static string GetWarningSubject(EnemyInstance enemy) =>
        string.IsNullOrEmpty(enemy.DisplayName) ? "敌人" : enemy.DisplayName + " ";

    private void Update()
    {
        while (killFeed.Count > 0 && killFeed[killFeed.Count - 1].ExpiresAt <= Time.unscaledTime)
            killFeed.RemoveAt(killFeed.Count - 1);

        if (Time.unscaledTime >= nextCountdownPoll)
        {
            nextCountdownPoll = Time.unscaledTime + 0.1f;
            UpdateCountdowns();
        }
        resolvedEnemies.Clear();
        foreach (EnemyInstance enemy in warnedEnemies)
        {
            if (enemy == null || enemy.Resolution != EnemyInstance.ResolutionState.Alive)
            {
                resolvedEnemies.Add(enemy);
                continue;
            }
            EnemyCore core = enemy.SpawnPoint != null ? enemy.SpawnPoint.Core : null;
            if (core == null || Vector3.Distance(enemy.transform.position, core.transform.position) > LeakWarningDistance) continue;
            resolvedEnemies.Add(enemy);
            Show($"{GetWarningSubject(enemy)}即将抵达核心", new Color(1f, 0.48f, 0.18f), 1.1f, 480f, 0.2f);
        }
        foreach (EnemyInstance enemy in resolvedEnemies) warnedEnemies.Remove(enemy);
    }

    private void UpdateCountdowns()
    {
        foreach (EnemySpawnPoint point in EnemySpawnPoint.ActiveSpawnPoints)
        {
            if (point == null || !point.IsWaitingForWave) continue;
            int seconds = Mathf.CeilToInt(point.RemainingWaitTime);
            if (seconds > 10 || seconds < 1) continue;
            int wave = point.CurrentWave;
            if (countdownSeconds.TryGetValue(wave, out int previous) && seconds >= previous) continue;
            countdownSeconds[wave] = seconds;
            Show(seconds == 10 ? "敌军即将来袭" : seconds.ToString(), VisorHud.Ice, 0.72f,
                420f + (10 - seconds) * 42f, 0.09f);
        }
    }

    internal static void ShowPowerChange(bool outage)
    {
        if (instance == null) return;
        if (outage)
            instance.Show("工厂停电　应急照明已启动", new Color(1f, .52f, .29f), 2.4f, 180f, .2f);
        else
            instance.Show("工厂供电已恢复", VisorHud.Cyan, 1.6f, 680f, .14f);
    }

    private void Show(string text, Color color, float duration, float frequency, float volume)
    {
        message = text;
        tint = color;
        messageUntil = Time.unscaledTime + duration;
        FlashAndPlayTone(color, frequency, volume);
    }

    private void FlashAndPlayTone(Color color, float frequency, float volume)
    {
        flashTint = color;
        flashUntil = Time.unscaledTime + 0.18f;
        PlayTone(frequency, volume, 0.12f);
    }

    private void PlayTone(float frequency, float volume, float duration)
    {
        const int sampleRate = 22050;
        int count = Mathf.CeilToInt(sampleRate * duration);
        var samples = new float[count];
        for (int i = 0; i < count; i++)
        {
            float envelope = Mathf.Exp(-5f * i / count);
            samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * i / sampleRate) * envelope * volume;
        }
        var clip = AudioClip.Create("Combat Feedback Tone", count, 1, sampleRate, false);
        clip.SetData(samples, 0);
        audioSource.PlayOneShot(clip);
        Destroy(clip, duration + 0.1f);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || BossEntranceCinematicState.IsPlaying
            || GameStartMenu.CursorOwned || TrapSelectionMenu.IsOpen) return;
        DrawBanner();
        if (killFeed.Count == 0 && Time.unscaledTime >= flashUntil) return;
        float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 1.5f);
        float margin = 24f * scale;
        float availableWidth = Mathf.Max(0f, Screen.width - 2f * margin);
        float width = Mathf.Min(FeedbackRowWidth * scale, availableWidth);
        var firstRow = new Rect(Screen.width - margin - width, margin, width, FeedbackRowHeight * scale);
        using var projection = VisorHud.Project(firstRow);
        if (Time.unscaledTime < flashUntil)
        {
            Color flash = flashTint;
            flash.a = (flashUntil - Time.unscaledTime) / 0.18f;
            VisorHud.Line(new Rect(firstRow.x, 15f * scale, firstRow.width, 3f * scale), flash);
        }
        DrawKillFeed(firstRow, scale, availableWidth);
    }

    private void DrawBanner()
    {
        if (Time.unscaledTime >= messageUntil || string.IsNullOrEmpty(message)) return;
        if (bannerStyle == null)
        {
            bannerStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }
        float remaining = messageUntil - Time.unscaledTime;
        float alpha = Mathf.Clamp01(Mathf.Min(remaining * 4f, 1f));
        bannerContent.text = message;
        bannerStyle.fontSize = 30;
        float textWidth = bannerStyle.CalcSize(bannerContent).x;
        float width = Mathf.Clamp(textWidth + 32f, Screen.width * 0.5f, Screen.width * 0.94f);
        if (textWidth > width - 32f && textWidth > 0f)
            bannerStyle.fontSize = Mathf.Max(1, Mathf.FloorToInt(30f * (width - 32f) / textWidth));
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.17f, width, 58f);
        using var projection = VisorHud.Project(rect);
        bannerStyle.normal.textColor = VisorHud.WithAlpha(tint, alpha);
        VisorHud.Label(rect, message, bannerStyle);
        float gap = bannerStyle.CalcSize(bannerContent).x * .5f + 12f;
        float line = Mathf.Min(42f, rect.center.x - gap - 4f);
        if (line <= 0f) return;
        VisorHud.Line(new Rect(rect.center.x - gap - line, rect.center.y, line, 2f), bannerStyle.normal.textColor);
        VisorHud.Line(new Rect(rect.center.x + gap, rect.center.y, line, 2f), bannerStyle.normal.textColor);
    }

    private void DrawKillFeed(Rect firstRow, float scale, float availableWidth)
    {
        if (killFeed.Count == 0) return;

        killFeedStyle ??= new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleRight,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white },
            padding = new RectOffset(10, 12, 0, 0)
        };

        float now = Time.unscaledTime;
        killFeedStyle.fontSize = Mathf.RoundToInt(16f * scale);

        for (int i = 0; i < killFeed.Count; i++)
        {
            var entry = killFeed[i];
            float alpha = Mathf.Clamp01((entry.ExpiresAt - now) * 2f);
            killFeedContent.text = entry.Text;
            float width = Mathf.Clamp(killFeedStyle.CalcSize(killFeedContent).x, firstRow.width, availableWidth);
            var row = new Rect(firstRow.xMax - width, firstRow.y + i * (firstRow.height + 4f * scale), width, firstRow.height);
            var accent = VisorHud.WithAlpha(KillTint, alpha);
            VisorHud.Line(new Rect(row.xMax - 3f * scale, row.y + 6f * scale, 3f * scale, row.height - 12f * scale), accent);
            killFeedStyle.normal.textColor = VisorHud.WithAlpha(VisorHud.Ice, alpha);
            VisorHud.Label(row, entry.Text, killFeedStyle);
        }
    }
}
