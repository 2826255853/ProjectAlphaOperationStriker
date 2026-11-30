using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Short visual and audio feedback for important combat events.</summary>
public sealed class GameEventFeedbackUI : MonoBehaviour
{
    private const float LeakWarningDistance = 14f;
    private static GameEventFeedbackUI instance;
    private readonly HashSet<EnemyInstance> warnedEnemies = new HashSet<EnemyInstance>();
    private readonly Dictionary<int, int> countdownSeconds = new Dictionary<int, int>();
    private readonly List<EnemyInstance> resolvedEnemies = new List<EnemyInstance>();
    private GUIStyle bannerStyle;
    private Texture2D pixel;
    private AudioSource audioSource;
    private string message;
    private Color tint;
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
        pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();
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
        if (pixel != null) Destroy(pixel);
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        warnedEnemies.Clear();
        countdownSeconds.Clear();
    }

    private void HandleSpawned(EnemyInstance enemy)
    {
        if (enemy == null) return;
        warnedEnemies.Add(enemy);
        if (enemy.SpawnIndexInWave == 1)
        {
            countdownSeconds.Remove(enemy.WaveNumber);
            Show($"第 {enemy.WaveNumber} 波开始", new Color(1f, 0.68f, 0.2f), 1.6f, 720f, 0.16f);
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
            Show($"击杀确认{suffix}", new Color(0.4f, 1f, 0.72f), 0.8f, 1080f + killStreak * 35f, 0.1f);
        }
        else if (result == EnemyInstance.ResolutionState.Leaked)
        {
            Show("敌人已突破防线", new Color(1f, 0.2f, 0.16f), 1.7f, 145f, 0.42f);
        }
    }

    private void Update()
    {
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
            Show("敌人即将抵达核心", new Color(1f, 0.48f, 0.18f), 1.1f, 480f, 0.2f);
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
            Show(seconds == 10 ? "敌军即将来袭" : seconds.ToString(), new Color(1f, 0.82f, 0.3f), 0.72f,
                420f + (10 - seconds) * 42f, 0.09f);
        }
    }

    private void Show(string text, Color color, float duration, float frequency, float volume)
    {
        message = text;
        tint = color;
        messageUntil = Time.unscaledTime + duration;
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
        if (Time.unscaledTime < flashUntil)
        {
            Color flash = tint;
            flash.a = 0.2f * (flashUntil - Time.unscaledTime) / 0.18f;
            GUI.color = flash;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), pixel);
        }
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
        GUI.color = new Color(tint.r, tint.g, tint.b, alpha * 0.86f);
        GUI.DrawTexture(new Rect(Screen.width * 0.25f, Screen.height * 0.17f, Screen.width * 0.5f, 58f), pixel);
        bannerStyle.normal.textColor = new Color(Color.white.r, Color.white.g, Color.white.b, alpha);
        GUI.Label(new Rect(Screen.width * 0.25f, Screen.height * 0.17f, Screen.width * 0.5f, 58f), message, bannerStyle);
        GUI.color = Color.white;
    }
}
