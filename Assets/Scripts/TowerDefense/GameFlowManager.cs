using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Resolves tower-defense victory and defeat conditions for the scene.</summary>
[DefaultExecutionOrder(-900)]
public sealed class GameFlowManager : MonoBehaviour
{
    private const double ReturnDelaySeconds = 15;

    public enum Result { Playing, Victory, Defeat }
    public static GameFlowManager Instance { get; private set; }
    public Result CurrentResult { get; private set; }
    public double ReturnSecondsRemaining => CurrentResult == Result.Playing
        ? 0 : System.Math.Max(0, returnToMenuAt - Time.unscaledTimeAsDouble);
    public event System.Action<Result> ResultChanged;

    private EnemyCore core;
    private EnemySpawnPoint[] spawnPoints = System.Array.Empty<EnemySpawnPoint>();
    private float nextScan;
    private double returnToMenuAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Initialize()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        CreateForScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) CreateForScene();
    }

    private static void CreateForScene()
    {
        if (FindAnyObjectByType<GameFlowManager>() != null) return;
        new GameObject("Game Flow Manager").AddComponent<GameFlowManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        CurrentResult = Result.Playing;
    }

    private void Update()
    {
        if (CurrentResult != Result.Playing) return;
        if (core == null)
        {
            core = FindAnyObjectByType<EnemyCore>();
            if (core != null) core.Destroyed += HandleCoreDestroyed;
        }
        if (core != null && core.IsDestroyed) { SetResult(Result.Defeat); return; }
        if (Time.time < nextScan) return;
        nextScan = Time.time + 0.2f;
        WaveManager waves = WaveManager.Instance;
        if (waves == null) return;
        if (waves.Phase == WaveManager.BossPhase.Preparing)
        {
            if (waves.BossWaitRemaining <= 0f) waves.StartBossBattle();
            return;
        }
        if (waves.Phase == WaveManager.BossPhase.RegularWaves)
        {
            if (waves.CompletedWaves < waves.TotalWaves) return;
            spawnPoints = EnemySpawnPoint.ActiveSpawnPoints;
            int wave = EnemySpawnPoint.GetWaveStatus(spawnPoints, out _, out _, out bool complete);
            if (wave == 0 || !complete) return;
        }
        foreach (EnemyHealth enemy in EnemyHealth.ActiveEnemies)
            if (!enemy.IsDead) return;
        if (waves.Phase == WaveManager.BossPhase.RegularWaves && core != null)
            waves.PrepareBossBattle(spawnPoints);
        else
            SetResult(Result.Victory);
    }

    private void HandleCoreDestroyed(EnemyCore _) => SetResult(Result.Defeat);

    private void SetResult(Result result)
    {
        if (CurrentResult != Result.Playing) return;
        CurrentResult = result;
        returnToMenuAt = Time.unscaledTimeAsDouble + ReturnDelaySeconds;
        if (result == Result.Victory || result == Result.Defeat)
            GameSaveSystem.RecordCompletedGame(result == Result.Victory);
        if (result == Result.Defeat)
        {
            EnemySpawnPoint[] points = FindObjectsByType<EnemySpawnPoint>();
            for (int i = 0; i < points.Length; i++)
                if (points[i] != null) points[i].SpawningEnabled = false;
        }
        ResultChanged?.Invoke(result);
        Debug.Log(result == Result.Victory ? "游戏胜利" : "游戏失败");
    }

    private void OnDestroy()
    {
        if (core != null) core.Destroyed -= HandleCoreDestroyed;
        if (Instance == this) Instance = null;
    }
}
