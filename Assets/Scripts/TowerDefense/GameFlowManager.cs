using UnityEngine;
using UnityEngine.InputSystem;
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

#if UNITY_EDITOR
    internal bool DevelopmentWaveSkipUsed { get; private set; }

    public bool CanSkipToBossPreparationForDevelopment => Application.isPlaying
        && CurrentResult == Result.Playing && core != null && !core.IsDestroyed
        && WaveManager.Instance != null && WaveManager.Instance.TotalWaves == 10
        && WaveManager.Instance.Phase == WaveManager.BossPhase.RegularWaves;

    public bool TrySkipToBossPreparationForDevelopment()
    {
        if (!CanSkipToBossPreparationForDevelopment) return false;

        WaveManager waves = WaveManager.Instance;
        Scene scene = waves.gameObject.scene;
        EnemySpawnPoint[] points = System.Array.FindAll(EnemySpawnPoint.ActiveSpawnPoints,
            point => point.isActiveAndEnabled && point.gameObject.scene == scene);
        if (points.Length == 0) return false;

        DevelopmentWaveSkipUsed = true;
        foreach (EnemyInstance enemy in FindObjectsByType<EnemyInstance>(FindObjectsSortMode.None))
        {
            if (enemy.Resolution != EnemyInstance.ResolutionState.Alive || enemy.WaveNumber < 1
                || enemy.WaveNumber > waves.TotalWaves || enemy.SpawnPoint == null
                || enemy.SpawnPoint.gameObject.scene != scene) continue;

            enemy.gameObject.SetActive(false);
            Destroy(enemy.gameObject);
        }

        foreach (EnemySpawnPoint point in points) point.CompleteWavesForDevelopment();
        waves.ReportWaveCompleted(waves.TotalWaves);
        waves.PrepareBossBattle(points);
        return true;
    }
#endif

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
        WaveManager waves = WaveManager.Instance;
        if (waves == null) return;
        bool skipBossWait = waves.Phase == WaveManager.BossPhase.Preparing && Time.timeScale > 0f
            && !GameStartMenu.CursorOwned && !TrapSelectionMenu.IsOpen
            && Keyboard.current?.gKey.wasPressedThisFrame == true;
        if (!skipBossWait && Time.time < nextScan) return;
        nextScan = Time.time + 0.2f;
        if (waves.Phase == WaveManager.BossPhase.Preparing)
        {
            if (skipBossWait || waves.BossWaitRemaining <= 0f) waves.StartBossBattle();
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
        bool recordCompletedGame = result == Result.Victory || result == Result.Defeat;
#if UNITY_EDITOR
        recordCompletedGame &= !DevelopmentWaveSkipUsed;
#endif
        if (recordCompletedGame) GameSaveSystem.RecordCompletedGame(result == Result.Victory);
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
