using System;
using System.Collections.Generic;
using AlphaStriker.Cinematics;
using UnityEngine;

/// <summary>
/// Scene-level wave configuration shared by every enemy spawn point.
/// Place one in a scene and edit <see cref="TotalWaves"/> to change the
/// number of waves for all entrances at once.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-1000)]
public sealed class WaveManager : MonoBehaviour
{
    [SerializeField, Min(1), Tooltip("全局总波次。场景中的所有出怪口共用此值。")]
    private int totalWaves = 3;

    [Header("最终首领战")]
    [SerializeField, Min(0), Tooltip("最后一波清场到首领入侵之间的秒数。")]
    private float bossPreparationSeconds = 20f;

    [Serializable]
    public sealed class BossGroup
    {
        [Tooltip("留空时自动选择通往核心的出怪口，优先地面入口。")]
        public EnemySpawnPoint entrance;
        public string bossName = "突击首领";
        [Tooltip("留空使用入口的默认怪物。")]
        public GameObject bossPrefab;
        [Min(1)] public int bossCount = 1;
        [Min(1f)] public float bossHealth = 1000f;
        [Min(0f)] public float coreDamage = 15f;
        [Tooltip("隐藏该组单位在玩家界面上的专属首领血条。")]
        public bool hideBossHealthBar;
        [Min(0)] public int escortCount;
        [Tooltip("随行普通怪预制体，留空使用入口默认怪物。")]
        public GameObject escortPrefab;
        [Min(0.05f), Tooltip("首领组内相邻单位的刷新间隔。")]
        public float spawnInterval = 0.35f;
    }

    [SerializeField, Tooltip("各组同时入场。空列表使用一名默认首领。")]
    private BossGroup[] bossGroups = { new BossGroup() };

    public enum BossPhase { RegularWaves, Preparing, Fighting }
    public BossPhase Phase { get; private set; }
    public float BossWaitRemaining => Mathf.Max(0f, bossStartsAt - Time.time);
    private float bossStartsAt;
    private readonly List<(EnemySpawnPoint entrance, BossGroup group)> invasion = new();
    private readonly List<EnemyInstance> bosses = new();
    public IReadOnlyList<EnemyInstance> Bosses => bosses;

    internal bool IsBossEntrance(EnemySpawnPoint point) => invasion.Exists(entry => entry.entrance == point);

    internal AfterThunderBindings FindAfterThunderPreparation()
    {
        if (invasion.Count != 1 || gameObject.scene.name !=
            System.IO.Path.GetFileNameWithoutExtension(MapSceneCatalog.ThunderFactoryPath)) return null;
        var (entrance, group) = invasion[0];
        if (group.bossCount != 1 || group.escortCount != 0 || !group.bossPrefab ||
            !group.bossPrefab.TryGetComponent<TF04BossEntranceCinematic>(out _)) return null;
        AfterThunderBindings.ResolveVersion(entrance, out var bindings);
        return bindings && bindings.selectedVersion == AfterThunderBindings.VersionChoice.AfterThunder ? bindings : null;
    }

    internal void PrepareBossBattle(EnemySpawnPoint[] points)
    {
        EnemySpawnPoint fallback = null;
        foreach (EnemySpawnPoint point in points)
        {
            if (!point.isActiveAndEnabled || !point.AllWavesAreCompleted || point.Core == null) continue;
            if (fallback == null || (fallback.IsFlyingEntrance && !point.IsFlyingEntrance)
                || (fallback.IsFlyingEntrance == point.IsFlyingEntrance && string.CompareOrdinal(point.name, fallback.name) < 0))
                fallback = point;
        }

        foreach (BossGroup group in bossGroups ?? Array.Empty<BossGroup>())
        {
            if (group == null) continue;
            EnemySpawnPoint point = group.entrance;
            if (point == null || !point.isActiveAndEnabled || point.Core == null) point = fallback;
            if (point != null) invasion.Add((point, group));
        }
        if (invasion.Count == 0 && fallback != null) invasion.Add((fallback, new BossGroup()));
        bossStartsAt = Time.time + Mathf.Max(0f, bossPreparationSeconds);
        Phase = BossPhase.Preparing;
    }

    internal void StartBossBattle()
    {
        if (Phase != BossPhase.Preparing) return;
        Phase = BossPhase.Fighting;
        StartCoroutine(SpawnBossInvasionRoutine());
    }

    private System.Collections.IEnumerator SpawnBossInvasionRoutine()
    {
        foreach (var (point, group) in invasion)
        {
            if (point == null || !point.isActiveAndEnabled || point.Core == null) continue;
            int count = Mathf.Max(1, group.bossCount);
            int total = checked(count + Mathf.Max(0, group.escortCount));
            for (int i = 0; i < total; i++)
            {
                if (point.Core.IsDestroyed) yield break;
                bool isBoss = i < count;
                var enemy = point.SpawnInvasionEnemy(i + 1, total, isBoss ? group.bossPrefab : group.escortPrefab,
                    isBoss ? group : null);
                if (isBoss && !group.hideBossHealthBar && enemy.Resolution == EnemyInstance.ResolutionState.Alive)
                    bosses.Add(enemy);
                if (i + 1 < total) yield return new WaitForSeconds(Mathf.Max(0.05f, group.spawnInterval));
            }
        }
    }

    private bool autoCreated;

    public static WaveManager Instance { get; private set; }
    public event Action<int> TotalWavesChanged;
    public event Action<int> CompletedWavesChanged;

    public int CompletedWaves { get; private set; }

    public int TotalWaves
    {
        get => Mathf.Max(1, totalWaves);
        set
        {
            int clamped = Mathf.Max(1, value);
            if (totalWaves == clamped) return;
            totalWaves = clamped;
            TotalWavesChanged?.Invoke(totalWaves);
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        EnemyInstance.Resolved += HandleEnemyResolved;
        totalWaves = Mathf.Max(1, totalWaves);
    }

    private void OnDestroy()
    {
        EnemyInstance.Resolved -= HandleEnemyResolved;
        if (Instance == this) Instance = null;
    }

    private void HandleEnemyResolved(EnemyInstance enemy, EnemyInstance.ResolutionState _) => bosses.Remove(enemy);

    /// <summary>Finds the scene manager or creates a temporary one at runtime.</summary>
    public static WaveManager GetOrCreate()
    {
        if (Instance != null) return Instance;

        WaveManager existing = FindAnyObjectByType<WaveManager>();
        if (existing != null)
        {
            Instance = existing;
            return existing;
        }

        var managerObject = new GameObject("Wave Manager");
        managerObject.SetActive(false);
        var manager = managerObject.AddComponent<WaveManager>();
        manager.autoCreated = true;
        managerObject.SetActive(true);
        return manager;
    }

    /// <summary>
    /// Migrates scenes made before the scene-level manager existed. The largest
    /// legacy value wins, so existing scenes retain their previous difficulty.
    /// Explicitly configured WaveManager components are never overwritten.
    /// </summary>
    internal void RegisterLegacyTotalWaves(int legacyValue)
    {
        if (!autoCreated || legacyValue <= 0)
            return;

        if (legacyValue > TotalWaves) TotalWaves = legacyValue;
    }

    internal void ReportWaveCompleted(int waveNumber)
    {
        if (waveNumber <= CompletedWaves) return;

        CompletedWaves = waveNumber;
        CompletedWavesChanged?.Invoke(CompletedWaves);
    }

    internal void ResetCompletedWaves()
    {
        Phase = BossPhase.RegularWaves;
        invasion.Clear();
        bosses.Clear();
        if (CompletedWaves == 0) return;

        CompletedWaves = 0;
        CompletedWavesChanged?.Invoke(CompletedWaves);
    }
}
