using System;
using System.Collections.Generic;
using AlphaStriker.Cinematics;
using UnityEngine;

/// <summary>
/// Developer-positioned enemy entrance. While active, it creates a finite number of enemy waves.
/// If no prefab is assigned, an empty placeholder is created so models can be added later.
/// </summary>
public sealed class EnemySpawnPoint : MonoBehaviour
{
    [Serializable]
    public sealed class WaveSpawnSettings
    {
        [Tooltip("是否在这一波从该出怪口生成敌人。")]
        public bool enabled = true;

        [Min(0), Tooltip("这一波生成的数量。设为 0 等同于关闭本波。")]
        public int enemyCount = 10;

        [Tooltip("这一波使用的怪物预制体。留空则使用出怪口的默认预制体。")]
        public GameObject enemyPrefab;

        public MonsterType monsterType = MonsterType.Ground;
        [Min(0f)] public float flightHeight = 3f;

        [Header("混刷（同一波两种怪）")]
        [Tooltip("混刷用的第二种怪物预制体（例如" + MonsterSpeciesCatalog.LightPursuitTrooperName + "）。留空时整波只用主预制体。")]
        public GameObject alternateEnemyPrefab;

        [Range(0f, 1f), Tooltip("第二种怪物在本波中的占比。0.5 表示一半主预制体、一半第二种；按生成顺序均匀交错，不会扎堆。")]
        public float alternateShare = 0.5f;

        [Min(0f), Tooltip("第二种怪物使用的移动速度；0 表示沿用出怪口的移动速度。")]
        public float alternateMoveSpeed;
    }

    [Header("Spawn Settings")]
    [SerializeField, Tooltip("Whether this entrance is currently producing enemies.")]
    private bool spawningEnabled = true;

    [SerializeField, Min(0.01f), Tooltip("Seconds between enemy spawns.")]
    private float spawnInterval = 1f;

    [Header("Kill Reward")]
    [SerializeField, Tooltip("覆盖该出怪口生成的所有怪物的击杀奖励；关闭时地面怪 10、飞行怪 15。")]
    private bool overrideKillReward;

    [SerializeField, Min(0), Tooltip("启用覆盖时每只怪物的击杀奖励；允许 0。生成后修改不会改变已生成怪物的奖励。")]
    private int killRewardOverride = 10;

    public int GetKillReward(MonsterType type)
    {
        if (overrideKillReward)
        {
            if (killRewardOverride < 0) throw new ArgumentOutOfRangeException(nameof(killRewardOverride));
            return killRewardOverride;
        }
        // TODO(确认): 暂用地面怪 10、飞行怪 15，后续按关卡平衡调整。
        return type == MonsterType.Flying ? 15 : 10;
    }

    [Header("Wave Settings")]
    // Kept hidden for migration. New scenes use WaveManager.TotalWaves globally.
    [SerializeField, HideInInspector, Min(1), Tooltip("Legacy per-entrance value; migrated to WaveManager.")]
    private int totalWaves = 3;

    [SerializeField, Min(1), Tooltip("Number of enemies produced during each wave.")]
    private int enemiesPerWave = 10;

    [SerializeField, Tooltip("逐波覆盖设置。列表元素对应第 1 波、第 2 波……；未填写的波次使用默认数量和预制体。")]
    private List<WaveSpawnSettings> waveSpawnSettings = new List<WaveSpawnSettings>();

    [SerializeField, Min(0f), Tooltip("Seconds from game start (or restart) to the first enemy of wave one.")]
    private float initialWaveDelay = 5f;

    [SerializeField, Tooltip("One wait time per wave transition. Element 0 is wave 1 to 2, element 1 is wave 2 to 3, and so on.")]
    private float[] waveTransitionDelays = { 15f, 30f };

    // Retains and migrates scenes created before per-transition delays were introduced.
    [SerializeField, HideInInspector]
    private float timeBetweenWaves = -1f;

    [Header("Optional References")]
    [SerializeField, Tooltip("Leave empty to create a model-free enemy placeholder.")]
    private GameObject enemyPrefab;

    [SerializeField, Tooltip("Optional parent for spawned enemies. Leave empty to use the scene root.")]
    private Transform enemyParent;

    [Header("Monster Path")]
    [SerializeField, Tooltip("Grid whose open cells monsters may traverse. If empty, monsters move directly to the target.")]
    private MonsterPathGrid pathGrid;

    [SerializeField, Tooltip("Scene core that all newly spawned monsters will pursue. Leave empty to find the first EnemyCore in the scene.")]
    private EnemyCore core;

    [SerializeField, Tooltip("When enabled, monsters must reach the target waypoint before continuing to the core.")]
    private bool useTargetWaypoint;

    [SerializeField, Tooltip("Optional required waypoint transform. When empty, Target Position is used.")]
    private Transform targetPoint;

    [SerializeField, Tooltip("Required waypoint used when no Target Point transform is assigned.")]
    private Vector3 targetPosition;

    [SerializeField, Tooltip("Preferred initial travel direction; also breaks pathfinding ties.")]
    private Vector3 travelDirection = Vector3.forward;

    [SerializeField, Min(0f), Tooltip("Monster movement speed in world units per second.")]
    private float moveSpeed = 2f;

    [SerializeField, Tooltip("地面怪物的出生矩形尺寸，X 为道路横向宽度，Y 为沿行进方向的纵深。零值保持单点刷怪。")]
    private Vector2 groundSpawnAreaSize;

    [SerializeField, Min(0f), Tooltip("地面怪物沿宽阔直线路段分布的最大横向偏移。零值关闭路线横移。")]
    private float groundRouteLateralSpread;

    [SerializeField, Tooltip("Default movement type for spawned monsters.")]
    private MonsterType monsterType = MonsterType.Ground;

    [SerializeField, Min(0f), Tooltip("Height above the target's Y position used by flying monsters.")]
    private float flightHeight = 3f;

    [Header("Flying Entrance")]
    [SerializeField, Tooltip("开启后本出怪口只生成飞行怪物，并把它自己放在空中。")]
    private bool flyingEntrance;

    [SerializeField, Min(0f), Tooltip("飞行出怪口所在的空中高度（世界 Y）。运行时进入场景会把出怪口抬到此高度。")]
    private float entranceAltitude = 12f;

    [SerializeField, Min(0f), Tooltip("飞行怪物生成时在水平方向的随机散布半径，避免全部叠在同一个点。")]
    private float flyingSpawnSpread = 2f;

    [Header("Flying Rally Points")]
    [SerializeField, Tooltip("飞行怪物按顺序依次到达的集结点（Transform）。空项或无效点会被跳过；全部到达后切换目标飞向核心。留空则直接飞向核心。")]
    private List<Transform> flyingRallyPoints = new List<Transform>();

    [SerializeField, Tooltip("飞行集结点的后备世界坐标；仅在未配置有效的 Transform 集结点时使用。")]
    private List<Vector3> flyingRallyPositions = new List<Vector3>();

    public const string DefaultFlyingEnemyResourceName = "HurricaneDroneEnemy";
    private static GameObject cachedDefaultFlyingEnemyPrefab;
    private float timeUntilNextSpawn;
    private int spawnSequence;
    private int currentWave;
    private int spawnedInCurrentWave;
    private int waitingForWaveResolution;
    private bool allWavesCompleted;
    private WaveManager waveManager;
    private int preparedDistributionWave = int.MinValue;
    private int preparedDistributionCount = -1;
    private Vector3[] preparedSpawnPositions = Array.Empty<Vector3>();
    private float[] preparedRouteOffsets = Array.Empty<float>();

    /// <summary>Raised after the final wave has been fully resolved.</summary>
    public event Action<EnemySpawnPoint> AllWavesCompleted;

    public bool SpawningEnabled
    {
        get => spawningEnabled;
        set
        {
            if (spawningEnabled == value) return;

            if (value && allWavesCompleted)
            {
                RestartWaves();
                return;
            }

            spawningEnabled = value;
        }
    }

    public float SpawnInterval
    {
        get => spawnInterval;
        set => spawnInterval = Mathf.Max(0.01f, value);
    }

    public GameObject EnemyPrefab { get => enemyPrefab; set => enemyPrefab = value; }
    public MonsterPathGrid PathGrid { get => pathGrid; set => pathGrid = value; }
    public EnemyCore Core { get => core; set => core = value; }
    public bool UseTargetWaypoint { get => useTargetWaypoint; set => useTargetWaypoint = value; }
    public Transform TargetPoint { get => targetPoint; set => targetPoint = value; }
    public Vector3 TargetPosition { get => targetPosition; set => targetPosition = value; }
    public Vector3 TravelDirection { get => travelDirection; set => travelDirection = value; }
    public float MoveSpeed { get => moveSpeed; set => moveSpeed = Mathf.Max(0f, value); }
    public Vector2 GroundSpawnAreaSize
    {
        get => groundSpawnAreaSize;
        set => groundSpawnAreaSize = Vector2.Max(Vector2.zero, value);
    }
    public float GroundRouteLateralSpread
    {
        get => groundRouteLateralSpread;
        set => groundRouteLateralSpread = Mathf.Max(0f, value);
    }
    public MonsterType MonsterType { get => monsterType; set => monsterType = value; }
    public float FlightHeight { get => flightHeight; set => flightHeight = Mathf.Max(0f, value); }
    /// <summary>True when this entrance only produces airborne monsters.</summary>
    public bool IsFlyingEntrance { get => flyingEntrance; set => flyingEntrance = value; }
    public float EntranceAltitude { get => entranceAltitude; set => entranceAltitude = Mathf.Max(0f, value); }
    public float FlyingSpawnSpread { get => flyingSpawnSpread; set => flyingSpawnSpread = Mathf.Max(0f, value); }
    /// <summary>Ordered rally point transforms visited by flying monsters before the core.</summary>
    public List<Transform> FlyingRallyPoints
    {
        get => flyingRallyPoints ??= new List<Transform>();
        set => flyingRallyPoints = value ?? new List<Transform>();
    }
    /// <summary>Alias matching the waypoint wording used by the ground route config.</summary>
    public List<Transform> FlyingWaypoints
    {
        get => FlyingRallyPoints;
        set => FlyingRallyPoints = value;
    }
    /// <summary>Ordered fallback world positions used when no valid rally transform is supplied.</summary>
    public List<Vector3> FlyingRallyPositions
    {
        get => flyingRallyPositions ??= new List<Vector3>();
        set => flyingRallyPositions = value ?? new List<Vector3>();
    }
    /// <summary>True when at least one usable flying rally point is configured.</summary>
    public bool UseFlyingRallyPoints
    {
        get
        {
            if (flyingRallyPoints != null)
                for (int i = 0; i < flyingRallyPoints.Count; i++)
                    if (flyingRallyPoints[i] != null) return true;
            if (flyingRallyPositions != null)
                for (int i = 0; i < flyingRallyPositions.Count; i++)
                    if (IsFinitePoint(flyingRallyPositions[i])) return true;
            return false;
        }
    }

    /// <summary>Replaces the ordered flying rally point list.</summary>
    public void SetFlyingRallyPoints(params Transform[] points)
    {
        FlyingRallyPoints = points != null ? new List<Transform>(points) : new List<Transform>();
    }

    /// <summary>Replaces the ordered fallback flying rally positions.</summary>
    public void SetFlyingRallyPositions(params Vector3[] points)
    {
        FlyingRallyPositions = points != null ? new List<Vector3>(points) : new List<Vector3>();
    }

    /// <summary>
    /// Collects the ordered flying rally points in world space. Explicit flying rally
    /// transforms win, then the fallback position list, then an attached
    /// <see cref="AuthoredMonsterRoute"/> branch, then the legacy ground waypoint config.
    /// Null, destroyed and non-finite entries are skipped.
    /// </summary>
    public void CollectFlyingRallyPoints(int spawnSequence, List<Vector3> results)
    {
        if (results == null) throw new ArgumentNullException(nameof(results));
        results.Clear();
        if (flyingRallyPoints != null)
        {
            for (int i = 0; i < flyingRallyPoints.Count; i++)
            {
                Transform point = flyingRallyPoints[i];
                if (point == null) continue;
                Vector3 position = point.position;
                if (IsFinitePoint(position)) results.Add(position);
            }
        }

        if (results.Count == 0 && flyingRallyPositions != null)
        {
            for (int i = 0; i < flyingRallyPositions.Count; i++)
            {
                Vector3 position = flyingRallyPositions[i];
                if (IsFinitePoint(position)) results.Add(position);
            }
        }

        if (results.Count == 0)
        {
            AuthoredMonsterRoute route = GetComponent<AuthoredMonsterRoute>();
            if (route != null && route.Routes != null && route.Routes.Count > 0)
            {
                AuthoredMonsterRoute.Route selected = route.Routes[Mathf.Abs(spawnSequence - 1) % route.Routes.Count];
                Transform[] points = selected?.points;
                if (points != null)
                {
                    for (int i = 0; i < points.Length; i++)
                    {
                        Transform point = points[i];
                        if (point == null) continue;
                        Vector3 position = point.position;
                        if (IsFinitePoint(position)) results.Add(position);
                    }
                }
            }
        }

        if (results.Count == 0 && useTargetWaypoint)
        {
            Vector3 position = targetPoint != null ? targetPoint.position : targetPosition;
            if (IsFinitePoint(position)) results.Add(position);
        }

        if (results.Count == 0 && flyingEntrance)
        {
            // Front airborne entrances of the facility follow the matching ground cargo lane
            // (parallel to the left/right road, over the factory shell, then the shared core
            // axis) instead of beelining the core. Explicit rally lists above always win,
            // and the legacy ground target waypoint is superseded here because it is
            // meaningless for a flying lane approach. Rear entrances keep straight flight.
            Vector3 corePosition = core != null && core.transform != null
                ? core.transform.position
                : (targetPoint != null ? targetPoint.position : targetPosition);
            FlyingLaneApproach.TryBuildRoute(transform.position, corePosition, results);
        }
    }

    private static bool IsFinitePoint(Vector3 point)
    {
        return !float.IsNaN(point.x) && !float.IsInfinity(point.x)
            && !float.IsNaN(point.y) && !float.IsInfinity(point.y)
            && !float.IsNaN(point.z) && !float.IsInfinity(point.z);
    }
    /// <summary>Total wave count shared by every spawn point in the scene.</summary>
    public int TotalWaves => waveManager != null ? waveManager.TotalWaves : Mathf.Max(1, totalWaves);
    public int EnemiesPerWave => GetEnemiesPerWave(currentWave);
    public int GetEnemiesPerWave(int waveNumber)
    {
        WaveSpawnSettings settings = GetWaveSettings(waveNumber);
        return settings != null ? Mathf.Max(0, settings.enemyCount) : Mathf.Max(0, enemiesPerWave);
    }
    public bool IsWaveEnabled(int waveNumber)
    {
        WaveSpawnSettings settings = GetWaveSettings(waveNumber);
        return (settings == null || settings.enabled) && GetEnemiesPerWave(waveNumber) > 0;
    }

    internal void SetWaveEnabled(int waveNumber, bool enabled)
    {
        WaveSpawnSettings settings = GetWaveSettings(waveNumber);
        if (settings != null) settings.enabled = enabled;
    }

    /// <summary>Returns the enemy type configured for a specific wave at this entrance.</summary>
    public MonsterType GetMonsterTypeForWave(int waveNumber)
    {
        if (flyingEntrance) return MonsterType.Flying;
        return GetWaveSettings(waveNumber)?.monsterType ?? monsterType;
    }
    public float InitialWaveDelay
    {
        get => initialWaveDelay;
        set => initialWaveDelay = Mathf.Max(0f, value);
    }
    public int CurrentWave => currentWave;
    public int SpawnedInCurrentWave => spawnedInCurrentWave;
    public bool AllWavesAreCompleted => allWavesCompleted;
    public int WaveTransitionCount => waveTransitionDelays?.Length ?? 0;

    /// <summary>
    /// True while this spawn point is waiting before the first enemy of a wave.
    /// Spawn intervals between enemies are intentionally not reported as wave waits.
    /// </summary>
    public bool IsWaitingForWave => spawningEnabled && !allWavesCompleted && spawnedInCurrentWave == 0 && timeUntilNextSpawn > 0f;

    /// <summary>Seconds remaining before this spawn point creates the next wave's first enemy.</summary>
    public float RemainingWaitTime => IsWaitingForWave ? Mathf.Max(0f, timeUntilNextSpawn) : 0f;

    public static EnemySpawnPoint[] ActiveSpawnPoints => FindObjectsByType<EnemySpawnPoint>(FindObjectsSortMode.None);

    internal static int GetWaveStatus(EnemySpawnPoint[] points, out int totalWaves, out float wait, out bool complete)
    {
        int wave = 0;
        totalWaves = 0;
        wait = 0f;
        complete = true;
        foreach (EnemySpawnPoint point in points)
        {
            if (point == null || !point.isActiveAndEnabled) continue;
            if (!point.SpawningEnabled && !point.AllWavesAreCompleted) continue;
            wave = Mathf.Max(wave, point.CurrentWave);
            totalWaves = Mathf.Max(totalWaves, point.TotalWaves);
            complete &= point.AllWavesAreCompleted;
        }

        if (wave == 0 || complete) return wave;

        float nextSpawn = float.PositiveInfinity;
        foreach (EnemySpawnPoint point in points)
        {
            if (point == null || !point.IsForecastEntrance(wave)) continue;
            if (!point.IsWaitingForWave) return wave;
            nextSpawn = Mathf.Min(nextSpawn, point.RemainingWaitTime);
        }
        if (!float.IsPositiveInfinity(nextSpawn)) wait = nextSpawn;
        return wave;
    }

    internal bool IsForecastEntrance(int wave) => isActiveAndEnabled && SpawningEnabled
        && CurrentWave == wave && IsWaveEnabled(wave);

    /// <summary>Immediately ends the current pre-wave wait, if one is active.</summary>
    public void SkipWait()
    {
        if (IsWaitingForWave) timeUntilNextSpawn = 0f;
    }

    private void Awake()
    {
        waveManager = WaveManager.GetOrCreate();
        waveManager.RegisterLegacyTotalWaves(totalWaves);
        waveManager.TotalWavesChanged += HandleTotalWavesChanged;
        if (flyingEntrance) LiftEntranceIntoAir();
        if (core == null) core = FindAnyObjectByType<EnemyCore>();
        if (pathGrid == null && core != null) pathGrid = core.PathGrid;
        if (pathGrid == null) pathGrid = FindAnyObjectByType<MonsterPathGrid>();
        EnsureWaveTransitionData();
        ResetWaveProgress();
    }

    private void OnDestroy()
    {
        if (waveManager != null) waveManager.TotalWavesChanged -= HandleTotalWavesChanged;
    }

    private void HandleTotalWavesChanged(int value)
    {
        EnsureWaveTransitionData();
        EnsureWaveSpawnData();
        if (currentWave > value)
        {
            currentWave = value;
            spawnedInCurrentWave = 0;
            allWavesCompleted = false;
        }
    }

    private void OnValidate()
    {
        spawnInterval = Mathf.Max(0.01f, spawnInterval);
        totalWaves = Mathf.Max(1, totalWaves);
        enemiesPerWave = Mathf.Max(1, enemiesPerWave);
        initialWaveDelay = Mathf.Max(0f, initialWaveDelay);
        moveSpeed = Mathf.Max(0f, moveSpeed);
        groundSpawnAreaSize = Vector2.Max(Vector2.zero, groundSpawnAreaSize);
        groundRouteLateralSpread = Mathf.Max(0f, groundRouteLateralSpread);
        flightHeight = Mathf.Max(0f, flightHeight);
        entranceAltitude = Mathf.Max(0f, entranceAltitude);
        flyingSpawnSpread = Mathf.Max(0f, flyingSpawnSpread);
        if (flyingRallyPoints == null) flyingRallyPoints = new List<Transform>();
        if (flyingRallyPositions == null) flyingRallyPositions = new List<Vector3>();
        EnsureWaveTransitionData();
        EnsureWaveSpawnData();
    }

    private void Update()
    {
        if (allWavesCompleted)
        {
            // Serialized fields can be changed directly from the Inspector without using the property setter.
            if (!spawningEnabled) return;
            ResetWaveProgress();
        }

        if (!spawningEnabled) return;

        if (waitingForWaveResolution > 0)
        {
            if (!IsWaveResolvedAcrossSpawnPoints(waitingForWaveResolution)) return;

            int resolvedWave = waitingForWaveResolution;
            waitingForWaveResolution = 0;
            waveManager.ReportWaveCompleted(resolvedWave);
            if (resolvedWave >= TotalWaves)
            {
                CompleteAllWaves();
                return;
            }

            currentWave = resolvedWave + 1;
            spawnedInCurrentWave = 0;
            timeUntilNextSpawn = GetWaveTransitionDelay(resolvedWave);
        }

        timeUntilNextSpawn -= Time.deltaTime;
        if (timeUntilNextSpawn > 0f) return;

        SpawnNextWaveEnemy();
    }

    /// <summary>Creates one enemy immediately, independently of the automatic timer.</summary>
    public EnemyInstance SpawnEnemy()
    {
        return CreateEnemy(0, 0);
    }

    /// <summary>Clears wave progress and starts again from wave one.</summary>
    public void RestartWaves()
    {
        waveManager?.ResetCompletedWaves();
        ResetWaveProgress();
        spawningEnabled = true;
    }

    private void SpawnNextWaveEnemy()
    {
        // An empty entrance still waits for the other entrances to finish this wave.
        if (!IsWaveEnabled(currentWave))
        {
            waitingForWaveResolution = currentWave;
            timeUntilNextSpawn = 0f;
            return;
        }

        int indexInWave = spawnedInCurrentWave + 1;
        CreateEnemy(currentWave, indexInWave);
        spawnedInCurrentWave = indexInWave;

        int waveCount = GetEnemiesPerWave(currentWave);
        if (spawnedInCurrentWave < waveCount)
        {
            timeUntilNextSpawn = spawnInterval;
            return;
        }

        waitingForWaveResolution = currentWave;
        timeUntilNextSpawn = 0f;
    }

    private static bool IsWaveResolvedAcrossSpawnPoints(int waveNumber)
    {
        EnemySpawnPoint[] spawnPoints = FindObjectsByType<EnemySpawnPoint>(FindObjectsSortMode.None);
        foreach (EnemySpawnPoint point in spawnPoints)
        {
            if (!point.spawningEnabled || point.allWavesCompleted || point.currentWave > waveNumber)
                continue;

            if (point.currentWave < waveNumber)
                return false;

            if (point.IsWaveEnabled(waveNumber)
                && point.spawnedInCurrentWave < point.GetEnemiesPerWave(waveNumber))
                return false;
        }

        EnemyInstance[] enemies = FindObjectsByType<EnemyInstance>(FindObjectsSortMode.None);
        foreach (EnemyInstance enemy in enemies)
        {
            if (enemy != null
                && enemy.Resolution == EnemyInstance.ResolutionState.Alive
                && enemy.WaveNumber == waveNumber)
                return false;
        }

        return true;
    }

    /// <summary>
    /// 混刷判定：本波第 <paramref name="indexInWave"/> 只（从 1 开始）是否使用第二种怪物。
    /// 用 floor(index * share) 的增量判断，整波正好生成 floor(总数 * share) 只，且在波内均匀交错。
    /// </summary>
    public static bool UseAlternatePrefab(int indexInWave, float share)
    {
        if (indexInWave < 1) return false;
        share = Mathf.Clamp01(share);
        if (share <= 0f) return false;
        if (share >= 1f) return true;
        return Mathf.FloorToInt(indexInWave * share) > Mathf.FloorToInt((indexInWave - 1) * share);
    }

    /// <summary>本波中第二种怪物的数量；用于 UI/测试核对占比。</summary>
    public static int GetAlternateCount(int waveCount, float share)
    {
        if (waveCount <= 0) return 0;
        return Mathf.Clamp(Mathf.FloorToInt(waveCount * Mathf.Clamp01(share)), 0, waveCount);
    }

    internal EnemyInstance SpawnInvasionEnemy(int index, int groupSize, GameObject prefab, WaveManager.BossGroup boss)
    {
        return CreateEnemy(0, index, groupSize, prefab, boss);
    }

    private EnemyInstance CreateEnemy(int waveNumber, int indexInWave, int invasionSize = 0,
        GameObject invasionPrefab = null, WaveManager.BossGroup boss = null)
    {
        WaveSpawnSettings settings = GetWaveSettings(waveNumber);
        MonsterType selectedType = GetMonsterTypeForWave(waveNumber);
        // Reject invalid configuration before creating a partially initialized enemy.
        GetKillReward(selectedType);
        spawnSequence++;
        // 空中混刷只接受已配置为飞行的预制体，旧波次留空时行为保持不变。
        bool useAlternate = settings != null
            && settings.alternateEnemyPrefab != null
            && (selectedType == MonsterType.Ground ||
                (settings.alternateEnemyPrefab.TryGetComponent<MonsterPathFollower>(out var alternateFollower)
                    && alternateFollower.IsFlying))
            && UseAlternatePrefab(indexInWave, settings.alternateShare);
        GameObject selectedPrefab = invasionSize > 0 ? invasionPrefab :
            useAlternate ? settings.alternateEnemyPrefab : settings?.enemyPrefab;
        if (selectedPrefab == null) selectedPrefab = enemyPrefab;
        if (selectedPrefab == null && flyingEntrance) selectedPrefab = GetDefaultFlyingEnemyPrefab();
        var bossMovement = boss != null && selectedType == MonsterType.Ground && selectedPrefab != null
            ? selectedPrefab.GetComponent<TF04FoundryBossMovement>() : null;
        var authoredRoute = selectedType == MonsterType.Ground ? GetComponent<AuthoredMonsterRoute>() : null;
        // The walker fits the cargo centerline and ends at the approach marker outside the core pedestal.
        var bossRoute = bossMovement != null && authoredRoute != null ? authoredRoute.GetRoute(spawnSequence, null) : null;
        Vector3 spawnPosition = bossRoute != null ? bossRoute[0] : GetSpawnPosition();
        float routeLateralOffset = 0f;
        if (selectedType == MonsterType.Ground && bossMovement == null
            && (groundSpawnAreaSize.sqrMagnitude > 0f || groundRouteLateralSpread > 0f))
        {
            int distributionWave = invasionSize > 0 ? 0 : waveNumber > 0 ? waveNumber : -spawnSequence;
            int distributionCount = invasionSize > 0 ? invasionSize : waveNumber > 0 ? GetEnemiesPerWave(waveNumber) : 1;
            EnsureGroundDistribution(distributionWave, distributionCount);
            int distributionIndex = Mathf.Max(0, indexInWave - 1);
            if (distributionIndex >= 0 && distributionIndex < preparedSpawnPositions.Length)
            {
                spawnPosition = preparedSpawnPositions[distributionIndex];
                routeLateralOffset = preparedRouteOffsets[distributionIndex];
            }
        }
        Vector3 direction = travelDirection.sqrMagnitude > 0.001f ? travelDirection : transform.forward;
        Vector3 groundDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
        Quaternion spawnRotation = bossMovement != null && groundDirection.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(groundDirection) : transform.rotation;
        GameObject enemy;
        EnemyInstance instance;
        bool bossContext = boss != null || bossMovement != null;
        if (!EnemyPool.TryAcquire(selectedPrefab, selectedType, bossContext, spawnPosition, spawnRotation,
                enemyParent, out enemy, out instance))
        {
            enemy = selectedPrefab != null
                ? EnemyPool.InstantiateInactive(selectedPrefab, spawnPosition, spawnRotation, enemyParent)
                : CreatePlaceholderEnemy(spawnPosition);
            instance = enemy.GetComponent<EnemyInstance>() ?? enemy.AddComponent<EnemyInstance>();
        }
        try
        {
            MonsterPathFollower follower = enemy.GetComponent<MonsterPathFollower>() ?? enemy.AddComponent<MonsterPathFollower>();
            instance.enabled = true;
            instance.MonsterType = selectedType;
            var names = MonsterSpeciesCatalog.GetNamesForPrefab(selectedPrefab != null ? selectedPrefab.name : null);
            instance.DisplayName = names.English == null ? string.Empty : $"{names.Chinese} / {names.English}";
            if (names.English != null)
                enemy.name = names.English;
            if (boss != null)
            {
                instance.DisplayName = string.IsNullOrWhiteSpace(boss.bossName) ? "首领" : boss.bossName;
                if (boss.bossCount > 1) instance.DisplayName += $" {indexInWave}";
                instance.ConfigureBoss(boss);
            }
            // The After Thunder candidate is protected and hidden before Spawned is raised. The version
            // is confirmed again after PathFollower is bound, so a failed preflight falls back to Legacy.
            AfterThunderPlayback afterThunder = null;
            if (boss != null && bossMovement != null && enemy != null
                && AfterThunderBindings.ResolveVersion(this, out AfterThunderBindings afterThunderBindings)
                    == AfterThunderBindings.VersionChoice.AfterThunder)
            {
                afterThunder = enemy.AddComponent<AfterThunderPlayback>();
                afterThunder.Prepare(afterThunderBindings, instance);
            }
            instance.Initialize(this, spawnSequence, waveNumber, indexInWave);
            follower.enabled = true;
            float selectedHeight = settings?.flightHeight ?? flightHeight;
            // 第二种怪物可以带自己的速度，0 表示沿用出怪口速度。
            float selectedSpeed = useAlternate && settings.alternateMoveSpeed > 0f
                ? settings.alternateMoveSpeed
                : moveSpeed;
            if (bossMovement != null) selectedSpeed = bossMovement.WalkSpeed;
            bool bombHound = selectedType == MonsterType.Ground && enemy.TryGetComponent<BombHoundEnemy>(out _);
            if (bombHound) selectedSpeed = MonsterSpeciesCatalog.BombHound.MoveSpeed;
            Transform destinationPoint = core != null ? core.transform : targetPoint;
            Vector3 destination = destinationPoint != null ? destinationPoint.position : targetPosition;
            if (selectedType == MonsterType.Flying)
            {
                var flyingRallyPointsAtSpawn = new List<Vector3>();
                CollectFlyingRallyPoints(spawnSequence, flyingRallyPointsAtSpawn);
                follower.InitializeFlying(destinationPoint, destination, selectedSpeed, selectedHeight, core,
                    flyingRallyPointsAtSpawn);
            }
            else if (authoredRoute != null)
            {
                var route = bossRoute ?? authoredRoute.GetRoute(spawnSequence, core, spawnPosition, routeLateralOffset, pathGrid);
                follower.InitializeAuthoredRoute(route, selectedSpeed, core, pathGrid, arriveAtRouteEnd: bossRoute != null);
            }
            else if (core != null && useTargetWaypoint)
            {
                follower.InitializeViaWaypoint(pathGrid, targetPoint, targetPosition, direction, selectedSpeed, core);
            }
            else
            {
                follower.Initialize(pathGrid, destinationPoint, destination, direction, selectedSpeed, core);
            }
            instance.PathFollower = follower;
            if (afterThunder != null) afterThunder.Confirm(follower);
            if (instance.Resolution == EnemyInstance.ResolutionState.Alive && bossMovement == null
                && selectedType == MonsterType.Ground && enemy.GetComponent<GroundEnemyCombat>() == null
                // 自爆机器人自带索敌/挥臂/自爆逻辑，再套 GroundEnemyCombat 会两边抢 follower 的路径与移动暂停。
                && enemy.GetComponent<SelfDestructBotEnemy>() == null
                && !bombHound
                && enemy.GetComponent<CrackjawHound>() == null
                // RedMantle 自带完整状态机，再挂 GroundEnemyCombat 会抢同一份路径与移动暂停。
                && enemy.GetComponent<RedMantleStateMachine>() == null
                && enemy.GetComponent<EmpCrawlerCombat>() == null)
                enemy.AddComponent<GroundEnemyCombat>();
            instance.ActivateAndPublish(selectedPrefab == null || selectedPrefab.activeSelf);
        }
        catch
        {
            if (instance != null) instance.DespawnAndRelease();
            throw;
        }
        return instance;
    }

    private void ResetWaveProgress()
    {
        currentWave = 1;
        spawnedInCurrentWave = 0;
        waitingForWaveResolution = 0;
        allWavesCompleted = false;
        timeUntilNextSpawn = initialWaveDelay;
        preparedDistributionWave = int.MinValue;
        preparedDistributionCount = -1;
        preparedSpawnPositions = Array.Empty<Vector3>();
        preparedRouteOffsets = Array.Empty<float>();
    }

    private WaveSpawnSettings GetWaveSettings(int waveNumber)
    {
        int index = waveNumber - 1;
        return waveSpawnSettings != null && index >= 0 && index < waveSpawnSettings.Count
            ? waveSpawnSettings[index]
            : null;
    }

    private void CompleteAllWaves()
    {
        allWavesCompleted = true;
        spawningEnabled = false;
        timeUntilNextSpawn = 0f;
        AllWavesCompleted?.Invoke(this);
    }

#if UNITY_EDITOR
    internal void CompleteWavesForDevelopment()
    {
        if (allWavesCompleted) return;
        currentWave = TotalWaves;
        spawnedInCurrentWave = GetEnemiesPerWave(currentWave);
        waitingForWaveResolution = 0;
        CompleteAllWaves();
    }
#endif

    private void EnsureWaveSpawnData()
    {
        int requiredCount = Mathf.Max(0, TotalWaves);
        if (waveSpawnSettings == null) waveSpawnSettings = new List<WaveSpawnSettings>();
        while (waveSpawnSettings.Count < requiredCount)
            waveSpawnSettings.Add(new WaveSpawnSettings { enabled = true, enemyCount = enemiesPerWave });
        if (waveSpawnSettings.Count > requiredCount)
            waveSpawnSettings.RemoveRange(requiredCount, waveSpawnSettings.Count - requiredCount);
        for (int i = 0; i < waveSpawnSettings.Count; i++)
        {
            if (waveSpawnSettings[i] == null) waveSpawnSettings[i] = new WaveSpawnSettings();
            waveSpawnSettings[i].enemyCount = Mathf.Max(0, waveSpawnSettings[i].enemyCount);
            waveSpawnSettings[i].flightHeight = Mathf.Max(0f, waveSpawnSettings[i].flightHeight);
            waveSpawnSettings[i].alternateShare = Mathf.Clamp01(waveSpawnSettings[i].alternateShare);
            waveSpawnSettings[i].alternateMoveSpeed = Mathf.Max(0f, waveSpawnSettings[i].alternateMoveSpeed);
        }
    }

    /// <summary>Gets the wait after the specified wave. Wave numbers are one-based.</summary>
    public float GetWaveTransitionDelay(int completedWaveNumber)
    {
        int index = completedWaveNumber - 1;
        return waveTransitionDelays != null && index >= 0 && index < waveTransitionDelays.Length
            ? Mathf.Max(0f, waveTransitionDelays[index])
            : 0f;
    }

    /// <summary>Changes the wait after the specified wave. Wave numbers are one-based.</summary>
    public bool SetWaveTransitionDelay(int completedWaveNumber, float seconds)
    {
        EnsureWaveTransitionData();
        int index = completedWaveNumber - 1;
        if (index < 0 || index >= waveTransitionDelays.Length) return false;

        waveTransitionDelays[index] = Mathf.Max(0f, seconds);
        return true;
    }

    private void EnsureWaveTransitionData()
    {
        int requiredCount = Mathf.Max(0, TotalWaves - 1);
        if (timeBetweenWaves >= 0f)
        {
            waveTransitionDelays = new float[requiredCount];
            for (int i = 0; i < requiredCount; i++) waveTransitionDelays[i] = timeBetweenWaves;
            timeBetweenWaves = -1f;
            return;
        }

        if (waveTransitionDelays != null && waveTransitionDelays.Length == requiredCount)
        {
            for (int i = 0; i < waveTransitionDelays.Length; i++)
                waveTransitionDelays[i] = Mathf.Max(0f, waveTransitionDelays[i]);
            return;
        }

        float[] previous = waveTransitionDelays;
        waveTransitionDelays = new float[requiredCount];
        for (int i = 0; i < requiredCount; i++) waveTransitionDelays[i] = 5f;
        if (previous != null)
            Array.Copy(previous, waveTransitionDelays, Mathf.Min(previous.Length, waveTransitionDelays.Length));
    }

    /// <summary>
    /// Airborne monster model used when no prefab is assigned. Loaded once from
    /// Resources so scenes do not need a hard reference to the flying model.
    /// </summary>
    public static GameObject GetDefaultFlyingEnemyPrefab()
    {
        if (cachedDefaultFlyingEnemyPrefab == null)
            cachedDefaultFlyingEnemyPrefab = Resources.Load<GameObject>(DefaultFlyingEnemyResourceName);
        return cachedDefaultFlyingEnemyPrefab;
    }

    /// <summary>Origin used for one enemy. Flying entrances scatter monsters in the air.</summary>
    private Vector3 GetSpawnPosition()
    {
        Vector3 origin = transform.position;
        if (!flyingEntrance) return origin;

        origin.y = Mathf.Max(origin.y, entranceAltitude);
        if (flyingSpawnSpread > 0f)
        {
            Vector2 offset = UnityEngine.Random.insideUnitCircle * flyingSpawnSpread;
            origin.x += offset.x;
            origin.z += offset.y;
        }

        return origin;
    }

    private void EnsureGroundDistribution(int waveNumber, int enemyCount)
    {
        if (preparedDistributionWave == waveNumber && preparedDistributionCount == enemyCount) return;

        preparedDistributionWave = waveNumber;
        preparedDistributionCount = enemyCount;
        int positionSeed = unchecked(Mathf.RoundToInt(transform.position.x * 1000f) * 73856093
            ^ Mathf.RoundToInt(transform.position.z * 1000f) * 19349663);
        int seed = unchecked(Environment.TickCount ^ positionSeed ^ waveNumber * 7919);
        BuildGroundSpawnDistribution(pathGrid, transform.position, travelDirection, groundSpawnAreaSize,
            groundRouteLateralSpread, enemyCount, seed, out preparedSpawnPositions, out preparedRouteOffsets);
    }

    /// <summary>Builds deterministic, evenly spaced spawn positions and balanced lane assignments for one wave.</summary>
    public static void BuildGroundSpawnDistribution(MonsterPathGrid grid, Vector3 origin, Vector3 direction,
        Vector2 areaSize, float maximumLateralOffset, int enemyCount, int seed,
        out Vector3[] positions, out float[] routeOffsets)
    {
        enemyCount = Mathf.Max(0, enemyCount);
        areaSize = Vector2.Max(Vector2.zero, areaSize);
        maximumLateralOffset = Mathf.Min(Mathf.Max(0f, maximumLateralOffset), areaSize.x * 0.5f);
        positions = new Vector3[enemyCount];
        routeOffsets = BuildBalancedLaneOffsets(enemyCount, maximumLateralOffset, seed);
        if (enemyCount == 0) return;

        if (grid == null || areaSize.x <= 0f || areaSize.y <= 0f)
        {
            for (int i = 0; i < enemyCount; i++) positions[i] = origin;
            for (int i = 0; i < routeOffsets.Length; i++) routeOffsets[i] = 0f;
            return;
        }

        Vector3 forward = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        var random = new System.Random(seed);
        var candidateCells = new List<Vector3>();
        for (int y = 0; y < grid.Rows; y++)
        for (int x = 0; x < grid.Columns; x++)
        {
            var cell = new Vector2Int(x, y);
            if (!grid.IsOpen(cell)) continue;
            Vector3 candidate = grid.CellToWorld(cell);
            Vector3 relative = candidate - origin;
            float lateral = Vector3.Dot(relative, right);
            float depth = Vector3.Dot(relative, forward);
            if (Mathf.Abs(lateral) > areaSize.x * 0.5f || Mathf.Abs(depth) > areaSize.y * 0.5f) continue;
            candidate.y = origin.y;
            candidateCells.Add(candidate);
        }

        if (candidateCells.Count == 0)
        {
            for (int i = 0; i < enemyCount; i++)
            {
                positions[i] = origin;
                routeOffsets[i] = 0f;
            }
            return;
        }

        float laneBand = maximumLateralOffset > 0f ? Mathf.Max(0.25f, areaSize.x / 10f) : areaSize.x;
        var assignedByLane = new Dictionary<float, List<int>>();
        for (int index = 0; index < routeOffsets.Length; index++)
        {
            float laneOffset = routeOffsets[index];
            if (!assignedByLane.TryGetValue(laneOffset, out List<int> indices))
            {
                indices = new List<int>();
                assignedByLane.Add(laneOffset, indices);
            }
            indices.Add(index);
        }

        foreach (var lane in assignedByLane)
        {
            List<Vector3> laneCandidates = candidateCells.FindAll(candidate =>
                Mathf.Abs(Vector3.Dot(candidate - origin, right) - lane.Key) <= laneBand);
            if (laneCandidates.Count == 0)
            {
                float nearestLateral = float.PositiveInfinity;
                foreach (Vector3 candidate in candidateCells)
                    nearestLateral = Mathf.Min(nearestLateral,
                        Mathf.Abs(Vector3.Dot(candidate - origin, right) - lane.Key));
                laneCandidates = candidateCells.FindAll(candidate =>
                    Mathf.Abs(Vector3.Dot(candidate - origin, right) - lane.Key) <= nearestLateral + 0.001f);
            }

            Vector3[] selected = SelectSpreadPositions(laneCandidates, lane.Value.Count, random);
            for (int i = 0; i < lane.Value.Count; i++) positions[lane.Value[i]] = selected[i];
        }
    }

    /// <summary>Returns a shuffled set of lane offsets with per-lane counts differing by at most one.</summary>
    public static float[] BuildBalancedLaneOffsets(int enemyCount, float maximumLateralOffset, int seed)
    {
        enemyCount = Mathf.Max(0, enemyCount);
        var offsets = new float[enemyCount];
        if (enemyCount == 0 || maximumLateralOffset <= 0f) return offsets;

        int[] slots = enemyCount switch
        {
            1 => new[] { 2 },
            2 => new[] { 0, 4 },
            3 => new[] { 0, 2, 4 },
            4 => new[] { 0, 1, 3, 4 },
            _ => new[] { 0, 1, 2, 3, 4 }
        };
        var random = new System.Random(seed);
        for (int i = 0; i < enemyCount; i++)
        {
            int slot = slots[i % slots.Length];
            offsets[i] = Mathf.Lerp(-maximumLateralOffset, maximumLateralOffset, slot * 0.25f);
        }
        for (int i = offsets.Length - 1; i > 0; i--)
        {
            int swapIndex = random.Next(i + 1);
            (offsets[i], offsets[swapIndex]) = (offsets[swapIndex], offsets[i]);
        }
        return offsets;
    }

    private static Vector3[] SelectSpreadPositions(List<Vector3> candidates, int count, System.Random random)
    {
        var result = new Vector3[count];
        if (candidates.Count == 0) return result;
        var remaining = new List<Vector3>(candidates);
        result[0] = remaining[random.Next(remaining.Count)];
        remaining.Remove(result[0]);
        int selected = 1;
        while (selected < count && remaining.Count > 0)
        {
            float greatestDistance = -1f;
            var farthest = new List<int>();
            for (int candidateIndex = 0; candidateIndex < remaining.Count; candidateIndex++)
            {
                float nearestDistance = float.PositiveInfinity;
                for (int previousIndex = 0; previousIndex < selected; previousIndex++)
                    nearestDistance = Mathf.Min(nearestDistance,
                        (remaining[candidateIndex] - result[previousIndex]).sqrMagnitude);
                if (nearestDistance > greatestDistance + 0.001f)
                {
                    greatestDistance = nearestDistance;
                    farthest.Clear();
                    farthest.Add(candidateIndex);
                }
                else if (Mathf.Abs(nearestDistance - greatestDistance) <= 0.001f)
                {
                    farthest.Add(candidateIndex);
                }
            }
            int chosenIndex = farthest[random.Next(farthest.Count)];
            result[selected++] = remaining[chosenIndex];
            remaining.RemoveAt(chosenIndex);
        }
        int uniqueCount = selected;
        while (selected < count)
        {
            result[selected] = result[selected % uniqueCount];
            selected++;
        }
        return result;
    }

    /// <summary>Keeps an airborne entrance above the ground even if it was authored at Y = 0.</summary>
    private void LiftEntranceIntoAir()
    {
        Vector3 position = transform.position;
        if (position.y >= entranceAltitude) return;
        // TODO(确认): 是否需要让飞行出怪口在编辑器中就实时抬升（目前只在运行时生效）。
        position.y = entranceAltitude;
        transform.position = position;
    }

    private GameObject CreatePlaceholderEnemy(Vector3 spawnPosition)
    {
        var placeholder = new GameObject($"Enemy Placeholder {spawnSequence:000}");
        placeholder.SetActive(false);
        placeholder.transform.SetPositionAndRotation(spawnPosition, transform.rotation);
        if (enemyParent != null) placeholder.transform.SetParent(enemyParent, true);
        return placeholder;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = !spawningEnabled
            ? new Color(0.45f, 0.45f, 0.45f, 0.8f)
            : (flyingEntrance ? new Color(0.15f, 0.55f, 1f, 0.9f) : new Color(1f, 0.2f, 0.1f, 0.9f));
        Gizmos.DrawWireSphere(transform.position, 0.5f);
        Gizmos.DrawRay(transform.position, transform.forward);
        Vector3 direction = travelDirection.sqrMagnitude > 0.001f ? travelDirection.normalized : transform.forward;
        Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.9f);
        Gizmos.DrawRay(transform.position, direction);
        Vector3 corePosition = core != null ? core.Position : (targetPoint != null ? targetPoint.position : targetPosition);
        var flyingPreviewRally = new List<Vector3>();
        bool flyingPreview = flyingEntrance || monsterType == MonsterType.Flying;
        if (flyingPreview) CollectFlyingRallyPoints(1, flyingPreviewRally);
        if (flyingPreview && flyingPreviewRally.Count > 0)
        {
            Vector3 previous = transform.position;
            Gizmos.color = new Color(0.85f, 0.15f, 1f, 0.9f);
            for (int i = 0; i < flyingPreviewRally.Count; i++)
            {
                Gizmos.DrawLine(previous, flyingPreviewRally[i]);
                Gizmos.DrawWireSphere(flyingPreviewRally[i], 0.2f);
                previous = flyingPreviewRally[i];
            }
            Gizmos.DrawLine(previous, corePosition);
        }
        else if (core != null && useTargetWaypoint)
        {
            Vector3 waypoint = targetPoint != null ? targetPoint.position : targetPosition;
            Gizmos.DrawLine(transform.position, waypoint);
            Gizmos.color = new Color(0.85f, 0.15f, 1f, 0.9f);
            Gizmos.DrawWireSphere(waypoint, 0.2f);
            Gizmos.DrawLine(waypoint, corePosition);
        }
        else
        {
            Gizmos.DrawLine(transform.position, corePosition);
        }

        if (flyingEntrance)
        {
            Vector3 ground = new Vector3(transform.position.x, 0f, transform.position.z);
            Gizmos.color = new Color(0.15f, 0.55f, 1f, 0.5f);
            Gizmos.DrawLine(ground, transform.position);
            Gizmos.DrawWireCube(transform.position, new Vector3(flyingSpawnSpread * 2f, 0.1f, flyingSpawnSpread * 2f));
        }
        else if (groundSpawnAreaSize.sqrMagnitude > 0f)
        {
            Vector3 forward = Vector3.ProjectOnPlane(travelDirection, Vector3.up);
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.LookRotation(forward.normalized), Vector3.one);
            Gizmos.color = new Color(0.25f, 1f, 0.45f, 0.65f);
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(groundSpawnAreaSize.x, 0.1f, groundSpawnAreaSize.y));
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
