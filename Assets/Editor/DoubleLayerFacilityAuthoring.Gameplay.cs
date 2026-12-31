using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class DoubleLayerFacilityAuthoring
{
    private const string PumpSpawnId = "enemy-spawn-pump";
    private const string WorkshopSpawnId = "enemy-spawn-workshop";
    private const string MiddleSpawnId = "enemy-spawn-middle";
    private const int RiftbackWave = 3;
    // TODO(确认): 第 8 波中路混入一辆 EM-07，按试玩反馈调整出现时机。
    private const int EmpCrawlerWave = 8;
    private const string FrontLeftAirSpawnId = "enemy-spawn-flying-front-left";
    private const string FrontRightAirSpawnId = "enemy-spawn-flying-front-right";
    private const string RearLeftAirSpawnId = "enemy-spawn-flying-rear-left";
    private const string RearRightAirSpawnId = "enemy-spawn-flying-rear-right";
    private const string FacilityCeilingPanelMaterialPath = "Assets/Resources/FacilityCeilingPanel.mat";
    private const float FacilityCeilingPanelHeight = 5.34f;
    private const float FacilityCeilingPanelThickness = .12f;
    private const float FacilityCeilingCellSize = 1f;
    private const float FacilityCeilingSuspensionTop = 6.1f;
    private const string FacilityCeilingPanelPrefix = "Facility Ceiling Trap Panel ";
    private const string FacilityCeilingHangerPrefix = "Facility Ceiling Panel Suspension ";
    private const string FacilityCeilingGridPrefix = "FacilityCeilingTrapPlacementGrid_";
    private static readonly (string name, float centerX, float roadHalfWidth, string oldSuffix)[] FacilityCeilingJunctions =
    {
        ("West Junction", -InteriorParallelRoadCenterX, InteriorParallelRoadHalfWidth, "Front_Beam_West"),
        ("Center Junction", 0f, InteriorMainRoadHalfWidth, "Workshop_Beam_West"),
        ("East Junction", InteriorParallelRoadCenterX, InteriorParallelRoadHalfWidth, "Front_Beam_East")
    };
    private static string FacilityCeilingOutput => Path.Combine(OutputDirectory, "ceiling-junctions");

    // Gameplay is applied after the geometry import so the facility keeps its
    // authored multi-storey cargo routes instead of a flat imported path grid.
    private static void ConfigureFacilityGameplay(GameObject world)
    {
        var document = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath));
        var instances = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .ToDictionary(item => item.objectId);
        var gameplay = new GameObject("Facility Gameplay");
        gameplay.transform.SetParent(world.transform, false);
        var manager = gameplay.AddComponent<WaveManager>();
        manager.TotalWaves = FacilityWaveCount;

        EnemyCore core = instances["energy-core"].gameObject.AddComponent<EnemyCore>();
        var sourceCore = document.objects.First(node => node.id == "energy-core").unity.enemyCore;
        var serializedCore = new SerializedObject(core);
        serializedCore.FindProperty("maxHealth").floatValue = sourceCore.maxHealth;
        serializedCore.FindProperty("groundDamage").floatValue = sourceCore.groundDamage;
        serializedCore.FindProperty("flyingDamage").floatValue = sourceCore.flyingDamage;
        serializedCore.FindProperty("arrivalRadius").floatValue = sourceCore.arrivalRadius;
        serializedCore.ApplyModifiedPropertiesWithoutUndo();

        CreateFacilitySideLaneBarriers(world.transform);
        MonsterPathGrid lanes = CreateFacilityLaneGrid(gameplay.transform, instances);
        Bounds centralGridBounds = FacilityCentralGridBounds(instances);
        // Existing front and rear reservation grids use the 152 m lattice from before the wing extension.
        centralGridBounds.Encapsulate(Vector3.left * 76f);
        centralGridBounds.Encapsulate(Vector3.right * 76f);
        foreach (var pad in instances.Values.Where(item => item.tags != null && item.tags.Contains("defense-reservation")))
            CreateFacilityDefenseGrid(gameplay.transform, lanes, pad, centralGridBounds: centralGridBounds);
        CreateFacilityCeilingTrapPanels(world.transform);
        CreateFacilityRoadsideWallPanels(world.transform);

        var groundPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MaskedSoldierAuthoring.PrefabPath);
        var flyingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HurricaneDroneAuthoring.EnemyPrefabPath);
        var shortSpearPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShortSpearDroneAuthoring.PrefabPath);
        var houndPrefab = Resources.Load<GameObject>("CrackjawHound");
        var riftbackPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiftbackAuthoring.PrefabPath);
        var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
        if (groundPrefab == null || flyingPrefab == null || shortSpearPrefab == null || houndPrefab == null)
            throw new InvalidOperationException($"Facility requires {MaskedSoldierAuthoring.PrefabName}, HurricaneDroneEnemy, ShortSpearDroneEnemy and CrackjawHound prefabs.");
        if (riftbackPrefab == null)
            throw new InvalidOperationException("Build the Riftback prefab before building the facility.");
        if (bossPrefab == null)
            throw new InvalidOperationException("Build the Thunder Foundry boss prefab before building the facility.");
        float groundHalfWidth = GetMaximumGroundEnemyHalfWidth(groundPrefab, houndPrefab);
        float middleHalfWidth = GetMaximumGroundEnemyHalfWidth(groundPrefab, riftbackPrefab,
            RequiredEnemy(EmpCrawlerAuthoring.PrefabPath));
        var authored = document.objects.Where(node => node.id.StartsWith("route-cargo-", StringComparison.Ordinal))
            .ToDictionary(node => node.id);

        foreach (var node in document.objects.Where(node => node.unity?.spawnPoint != null && node.unity.spawnPoint.enabled))
        {
            var mapping = node.unity.spawnPoint;
            bool flying = mapping.flyingEntrance;
            bool shortSpear = flying && (node.id == RearLeftAirSpawnId || node.id == RearRightAirSpawnId);
            var entrance = instances[node.id].gameObject.AddComponent<EnemySpawnPoint>();
            entrance.Core = core;
            entrance.PathGrid = flying ? null : lanes;
            entrance.EnemyPrefab = shortSpear ? shortSpearPrefab : flying ? flyingPrefab : groundPrefab;
            entrance.MonsterType = flying ? MonsterType.Flying : MonsterType.Ground;
            entrance.IsFlyingEntrance = flying;
            if (!flying)
            {
                entrance.GroundSpawnAreaSize = new Vector2(6f, 4f);
                float corridorHalfWidth = FacilityEntranceHalfWidth(node.id);
                float enemyHalfWidth = node.id == MiddleSpawnId ? middleHalfWidth : groundHalfWidth;
                entrance.GroundRouteLateralSpread = Mathf.Clamp(corridorHalfWidth - enemyHalfWidth - 0.5f, 0f, 3f);
            }
            entrance.EntranceAltitude = mapping.entranceAltitude;
            entrance.FlightHeight = mapping.flightHeight;
            entrance.FlyingSpawnSpread = 2f;
            entrance.MoveSpeed = shortSpear ? ShortSpearDroneAuthoring.MoveSpeed : mapping.moveSpeed;
            entrance.SpawnInterval = mapping.spawnInterval;
            // TODO(确认): 首版外场给30秒布防、波间45秒；后续按实战调整源图波次配置。
            entrance.InitialWaveDelay = Mathf.Max(30f, mapping.initialDelay);
            var direction = mapping.travelDirection;
            entrance.TravelDirection = direction == null ? Vector3.forward
                : new Vector3(direction[0], direction[1], direction[2]);
            if (flying) entrance.transform.rotation = Quaternion.LookRotation(entrance.TravelDirection, Vector3.up);
            ConfigureFacilityEntranceWaves(entrance, node.id, mapping);
            if (!flying)
            {
                var branches = new List<Transform[]>();
                CollectFacilityRoute("route-cargo-" + mapping.laneId + "-start", new List<string>(), authored, instances, branches);
                entrance.gameObject.AddComponent<AuthoredMonsterRoute>().Configure(branches.ToArray());
            }
        }
        ConfigureFacilityBossGroups(manager, instances, bossPrefab);
        ConfigureWingIntake(instances, PumpSpawnId, "wing-pump-", "enemy-spawn-upper-left");
        ConfigureWingIntake(instances, WorkshopSpawnId, "wing-workshop-", "enemy-spawn-upper-right");
        ConfigureGroundRoads(world, lanes);
        gameplay.AddComponent<FacilityAirWaveRotation>().Configure(
            instances[FrontLeftAirSpawnId].GetComponent<EnemySpawnPoint>(),
            instances[FrontRightAirSpawnId].GetComponent<EnemySpawnPoint>());
        Physics.SyncTransforms();
    }

    private const int FacilityWaveCount = 15;

    private static void ConfigureFacilityBossGroups(WaveManager manager,
        Dictionary<string, MapForgeObjectProperties> instances, GameObject tf04Prefab)
    {
        var serialized = new SerializedObject(manager);
        var groups = serialized.FindProperty("bossGroups");
        groups.arraySize = 5;
        void Set(int index, EnemySpawnPoint entrance, string name, GameObject prefab, int count, float interval)
        {
            var group = groups.GetArrayElementAtIndex(index);
            group.FindPropertyRelative("entrance").objectReferenceValue = entrance;
            group.FindPropertyRelative("bossName").stringValue = name;
            group.FindPropertyRelative("bossPrefab").objectReferenceValue = prefab;
            group.FindPropertyRelative("bossCount").intValue = count;
            group.FindPropertyRelative("bossHealth").floatValue = index == 0 ? 50000f : 1000f;
            group.FindPropertyRelative("coreDamage").floatValue = index == 0 ? 15f : 1f;
            group.FindPropertyRelative("hideBossHealthBar").boolValue = index != 0;
            group.FindPropertyRelative("escortCount").intValue = 0;
            group.FindPropertyRelative("escortPrefab").objectReferenceValue = null;
            group.FindPropertyRelative("spawnInterval").floatValue = interval;
        }
        Set(0, instances[MiddleSpawnId].GetComponent<EnemySpawnPoint>(), "雷鸣工厂守卫", tf04Prefab, 1, 0.35f);
        var left = instances[FrontLeftAirSpawnId].GetComponent<EnemySpawnPoint>();
        var right = instances[FrontRightAirSpawnId].GetComponent<EnemySpawnPoint>();
        Set(1, left, "左路飓风无人机编队", RequiredEnemy(HurricaneDroneAuthoring.EnemyPrefabPath), 30, 0.45f);
        Set(2, left, "左路台风无人机编队", RequiredEnemy(TyphoonDroneAuthoring.PrefabPath), 20, 0.55f);
        Set(3, right, "右路飓风无人机编队", RequiredEnemy(HurricaneDroneAuthoring.EnemyPrefabPath), 30, 0.45f);
        Set(4, right, "右路台风无人机编队", RequiredEnemy(TyphoonDroneAuthoring.PrefabPath), 20, 0.55f);
        serialized.FindProperty("bossPreparationSeconds").floatValue = 20f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject RequiredEnemy(string path)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new FileNotFoundException("Missing facility enemy", path);
        return prefab;
    }

    private static void ConfigureFacilityEntranceWaves(EnemySpawnPoint entrance, string id,
        MapForgeSceneOrganization.SpawnPointMap opening)
    {
        if (opening.waves == null || opening.waves.Length != 3)
            throw new InvalidOperationException("Missing facility opening waves: " + id);

        var data = new SerializedObject(entrance);
        data.FindProperty("totalWaves").intValue = FacilityWaveCount;
        var waves = data.FindProperty("waveSpawnSettings");
        waves.arraySize = FacilityWaveCount;
        var delays = data.FindProperty("waveTransitionDelays");
        delays.arraySize = FacilityWaveCount - 1;
        for (int i = 0; i < delays.arraySize; i++)
            delays.GetArrayElementAtIndex(i).floatValue = 45f;

        var soldier = entrance.EnemyPrefab;
        var runner = RequiredEnemy(FastRunnerAuthoring.PrefabPath);
        var hound = RequiredEnemy("Assets/Resources/CrackjawHound.prefab");
        var bot = RequiredEnemy(SelfDestructBotAuthoring.EnemyPrefabPath);
        var spider = RequiredEnemy(MechanicalSpiderAuthoring.ArtilleryPrefabPath);
        var beast = RequiredEnemy(RiftbackAuthoring.PrefabPath);
        var crimson = RequiredEnemy("Assets/Resources/CrimsonRiftback.prefab");
        var ember = RequiredEnemy("Assets/Resources/CinderCyborgEmber.prefab");
        var lichen = RequiredEnemy("Assets/Resources/CinderCyborgLichen.prefab");
        var redMantle = RequiredEnemy(RedMantleAuthoring.PrefabPath);
        var bombHound = RequiredEnemy(BombHoundAuthoring.PrefabPath);

        void Set(int number, int count, GameObject primary, GameObject alternate = null, int mixed = 0)
        {
            if (IsBombHoundWave(id, number))
            {
                alternate = bombHound;
                mixed = 1;
            }
            var wave = waves.GetArrayElementAtIndex(number - 1);
            wave.FindPropertyRelative("enabled").boolValue = count > 0;
            wave.FindPropertyRelative("enemyCount").intValue = count;
            wave.FindPropertyRelative("enemyPrefab").objectReferenceValue = primary;
            wave.FindPropertyRelative("monsterType").enumValueIndex = (int)entrance.MonsterType;
            wave.FindPropertyRelative("flightHeight").floatValue = entrance.FlightHeight;
            wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue = alternate;
            wave.FindPropertyRelative("alternateShare").floatValue = mixed == 0 ? 0f : (float)mixed / count;
            wave.FindPropertyRelative("alternateMoveSpeed").floatValue =
                alternate == bombHound ? MonsterSpeciesCatalog.BombHound.MoveSpeed :
                alternate == runner ? MonsterSpeciesCatalog.FastRunner.MoveSpeed :
                alternate == hound ? 4f : alternate == beast ? RiftbackAnimation.WalkReferenceSpeed :
                alternate == redMantle ? MonsterSpeciesCatalog.RedMantle.MoveSpeed : 0f;
            if (alternate == crimson) wave.FindPropertyRelative("alternateMoveSpeed").floatValue = RiftbackAnimation.WalkReferenceSpeed;
            if (alternate == ember || alternate == lichen) wave.FindPropertyRelative("alternateMoveSpeed").floatValue = 2f;
        }

        if (id.StartsWith("enemy-spawn-flying-"))
        {
            int[] airCounts = id == FrontLeftAirSpawnId || id == FrontRightAirSpawnId
                ? new[] { 0, 0, 0, 0, 0, 0, 2, 3, 4, 5, 6, 7, 4, 5, 5 }
                : new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 4, 5 };
            for (int i = 0; i < airCounts.Length; i++) Set(i + 1, airCounts[i], entrance.EnemyPrefab);
            data.ApplyModifiedPropertiesWithoutUndo();
            return;
        }

        int[] counts = id switch
        {
            MiddleSpawnId => new[] { 10, 12, 16, 16, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 25 },
            "enemy-spawn-left" or "enemy-spawn-right" => new[] { 10, 14, 17, 12, 12, 13, 14, 15, 16, 15, 16, 17, 18, 19, 15 },
            "enemy-spawn-upper-left" or "enemy-spawn-upper-right" => new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 8, 9, 9, 10, 8 },
            PumpSpawnId or WorkshopSpawnId => new[] { 0, 0, 0, 10, 14, 15, 14, 14, 14, 8, 8, 7, 7, 6, 2 },
            _ => throw new InvalidOperationException("Unknown facility spawn: " + id)
        };
        for (int i = 0; i < counts.Length; i++)
        {
            GameObject alternate = null;
            int mixed = 0;
            if (id == MiddleSpawnId)
                alternate = i switch { 2 => beast, 4 => bot, 5 => hound, 6 => redMantle, 7 => RequiredEnemy(EmpCrawlerAuthoring.PrefabPath), 8 => spider, 9 => crimson, 10 => ember, 11 => lichen, 12 => bombHound, 13 => runner, _ => null };
            else if ((id == "enemy-spawn-left" || id == "enemy-spawn-right") && i is 1 or 3 or 6 or 11)
                alternate = i == 1 ? hound : i == 3 ? runner : i == 6 ? bot : redMantle;
            else if ((id == PumpSpawnId || id == WorkshopSpawnId) && i is 4 or 9 or 12 or 14)
                alternate = i == 4 ? hound : i == 9 ? bot : i == 12 ? runner : hound;
            else if (id == "enemy-spawn-upper-left" && i == 14)
                alternate = bombHound;
            mixed = alternate ? 1 : 0;
            Set(i + 1, counts[i], soldier, alternate, mixed);
        }
        if (id == MiddleSpawnId)
        {
            ConfigureRiftbackWave(waves.GetArrayElementAtIndex(RiftbackWave - 1), beast);
            ConfigureEmpCrawlerWave(waves.GetArrayElementAtIndex(EmpCrawlerWave - 1), RequiredEnemy(EmpCrawlerAuthoring.PrefabPath));
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // TODO(确认): 三条地面路线各替换一名普通兵，保持各波总数和已有特殊怪数量。
    private static bool IsBombHoundWave(string id, int wave) => (id, wave) is
        ("enemy-spawn-left", 7) or ("enemy-spawn-right", 12) or ("enemy-spawn-upper-left", 15);

    public static void UpdateFacilityWaves()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var manager = world.GetComponentInChildren<WaveManager>();
        manager.TotalWaves = FacilityWaveCount;
        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath));
        var openings = source.objects.Where(node => node.unity?.spawnPoint != null)
            .ToDictionary(node => node.id, node => node.unity.spawnPoint);
        var instances = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .ToDictionary(item => item.objectId, item => item);
        foreach (var entrance in world.GetComponentsInChildren<EnemySpawnPoint>(true))
        {
            string id = entrance.GetComponent<MapForgeObjectProperties>().objectId;
            ConfigureFacilityEntranceWaves(entrance, id, openings[id]);
        }
        ConfigureFacilityBossGroups(manager, instances, RequiredEnemy(TF04FoundryBossAuthoring.PrefabPath));
        var sunController = UnityEngine.Object.FindFirstObjectByType<SunPositionController>();
        if (sunController != null) ConfigureFacilitySunClock(sunController);
        ValidateFacilityGameplay(world);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save facility waves.");
        ValidateSavedScene();
    }

    public static void UpdateFacilityRedMantleWave()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RedMantleAuthoring.PrefabPath);
        if (prefab == null) throw new InvalidOperationException("Build the RedMantle prefab first.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var entrance = world.GetComponentsInChildren<EnemySpawnPoint>(true)
            .Single(item => item.GetComponent<MapForgeObjectProperties>().objectId == MiddleSpawnId);
        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath));
        ConfigureFacilityEntranceWaves(entrance, MiddleSpawnId,
            source.objects.Single(node => node.id == MiddleSpawnId).unity.spawnPoint);
        ValidateFacilityGameplay(world);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("Could not save the RedMantle wave.");
        ValidateSavedScene();
        Debug.Log("FACILITY_REDMANTLE_WAVE_UPDATED");
    }

    private static void ConfigureEmpCrawlerWave(SerializedProperty wave, GameObject prefab)
    {
        int count = wave.FindPropertyRelative("enemyCount").intValue;
        if (count < 2) throw new InvalidOperationException("The EM-07 wave requires at least two enemies.");
        wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue = prefab;
        wave.FindPropertyRelative("alternateShare").floatValue = 1f / count;
        wave.FindPropertyRelative("alternateMoveSpeed").floatValue = MonsterSpeciesCatalog.EmpCrawler.MoveSpeed;
    }

    public static void UpdateFacilityEmpCrawlerWave()
    {
        var prefab = RequiredEnemy(EmpCrawlerAuthoring.PrefabPath);
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var middle = world.GetComponentsInChildren<EnemySpawnPoint>(true)
            .Single(item => item.GetComponent<MapForgeObjectProperties>().objectId == MiddleSpawnId);
        var data = new SerializedObject(middle);
        ConfigureEmpCrawlerWave(data.FindProperty("waveSpawnSettings").GetArrayElementAtIndex(EmpCrawlerWave - 1), prefab);
        data.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
        ValidateFacilityGameplay(world);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the EM-07 wave.");
        ValidateSavedScene();
        Debug.Log("FACILITY_EM07_WAVE_UPDATED");
    }

    private static void ConfigureRiftbackWave(SerializedProperty wave, GameObject prefab)
    {
        int count = wave.FindPropertyRelative("enemyCount").intValue;
        if (count < 2) throw new InvalidOperationException("The Riftback wave requires at least two enemies.");
        // TODO(确认): 第三波中路混刷一只裂脊角兽，移速暂定为 2.5 米/秒。
        wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue = prefab;
        wave.FindPropertyRelative("alternateShare").floatValue = 1f / count;
        wave.FindPropertyRelative("alternateMoveSpeed").floatValue = RiftbackAnimation.WalkReferenceSpeed;
    }

    public static void UpdateFacilityRiftbackWave()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RiftbackAuthoring.PrefabPath);
        if (prefab == null) throw new InvalidOperationException("Build the Riftback prefab first.");
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var entrance = world.GetComponentsInChildren<EnemySpawnPoint>(true)
            .Single(item => item.GetComponent<MapForgeObjectProperties>().objectId == MiddleSpawnId);
        var data = new SerializedObject(entrance);
        ConfigureRiftbackWave(data.FindProperty("waveSpawnSettings").GetArrayElementAtIndex(RiftbackWave - 1), prefab);
        data.ApplyModifiedPropertiesWithoutUndo();
        float halfWidth = GetMaximumGroundEnemyHalfWidth(entrance.EnemyPrefab, prefab);
        entrance.GroundRouteLateralSpread = Mathf.Clamp(6f - halfWidth - 0.5f, 0f, 3f);
        Physics.SyncTransforms();
        ValidateFacilityGameplay(world);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene))
            throw new IOException("Could not save the Riftback wave.");
        Debug.Log("FACILITY_RIFTBACK_WAVE_UPDATED");
    }

    private static void ConfigureWingIntake(Dictionary<string, MapForgeObjectProperties> instances,
        string spawnId, string gatePrefix, string rearSpawnId)
    {
        var entrance = instances[spawnId].GetComponent<EnemySpawnPoint>();
        var rear = instances[rearSpawnId].GetComponent<EnemySpawnPoint>();
        var beacon = instances[gatePrefix + "beacon"].GetComponentInChildren<Renderer>();
        var warning = beacon.gameObject.AddComponent<AudioSource>();
        warning.playOnAwake = false;
        warning.spatialBlend = 1f;
        warning.minDistance = 12f;
        warning.maxDistance = 70f;
        warning.rolloffMode = AudioRolloffMode.Linear;
        entrance.gameObject.AddComponent<FacilityPumpIntake>().Configure(entrance, rear, beacon, warning, spawnId == WorkshopSpawnId);
    }

    [MenuItem("MapForge/Update Facility Ground Spawn Distribution")]
    public static void UpdateFacilityGroundSpawnDistribution()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before updating facility spawn distribution.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Directory.CreateDirectory(OutputDirectory);
        string backupDirectory = Path.Combine(OutputDirectory, "ground-spawn-distribution", "backup",
            DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backupDirectory);
        File.Copy(ScenePath, Path.Combine(backupDirectory, Path.GetFileName(ScenePath)));
        if (File.Exists(ScenePath + ".meta"))
            File.Copy(ScenePath + ".meta", Path.Combine(backupDirectory, Path.GetFileName(ScenePath) + ".meta"));

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var entrances = world.GetComponentsInChildren<EnemySpawnPoint>(true);
        var groundEntrances = entrances.Where(item => !item.IsFlyingEntrance).ToArray();
        if (groundEntrances.Length != 7)
            throw new InvalidOperationException("Expected seven ground entrances before updating spawn distribution.");

        GameObject groundPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MaskedSoldierAuthoring.PrefabPath);
        GameObject houndPrefab = Resources.Load<GameObject>("CrackjawHound");
        float groundHalfWidth = GetMaximumGroundEnemyHalfWidth(groundPrefab, houndPrefab);
        foreach (EnemySpawnPoint entrance in groundEntrances)
        {
            string id = entrance.GetComponent<MapForgeObjectProperties>().objectId;
            float corridorHalfWidth = FacilityEntranceHalfWidth(id);
            float enemyHalfWidth = id == MiddleSpawnId
                ? GetMaximumGroundEnemyHalfWidth(groundPrefab, AssetDatabase.LoadAssetAtPath<GameObject>(RiftbackAuthoring.PrefabPath))
                : groundHalfWidth;
            entrance.GroundSpawnAreaSize = new Vector2(6f, 4f);
            entrance.GroundRouteLateralSpread = Mathf.Clamp(corridorHalfWidth - enemyHalfWidth - 0.5f, 0f, 3f);
            EditorUtility.SetDirty(entrance);
        }

        Physics.SyncTransforms();
        ValidateFacilityGameplay(world);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save facility ground spawn distribution.");
        AssetDatabase.SaveAssets();
        ValidateSavedScene();
        Debug.Log("FACILITY_GROUND_SPAWN_DISTRIBUTION_UPDATED: seven ground entrances, " +
            "6 x 4 m spawn areas, five balanced lanes.");
    }

    private static void ValidateFacilityGameplay(GameObject world)
    {
        var entrances = world.GetComponentsInChildren<EnemySpawnPoint>(true);
        ValidateFacilityWaveSchedule(world, entrances);
        ValidateFacilityBossGroups(world);
        float groundHalfWidth = GetMaximumGroundEnemyHalfWidth(
            AssetDatabase.LoadAssetAtPath<GameObject>(MaskedSoldierAuthoring.PrefabPath),
            Resources.Load<GameObject>("CrackjawHound"));
        var cores = world.GetComponentsInChildren<EnemyCore>(true);
        var grids = world.GetComponentsInChildren<TrapPlacementGrid>(true);
        var ceilingGrids = grids.Where(grid => grid.IsCeilingSurface).ToArray();
        var wallGrids = grids.Where(grid => grid.IsWallSurface).ToArray();
        var groundGrids = grids.Where(grid => !grid.IsMountedSurface && !grid.IsInterceptionRoad &&
            !IsFrontBridgePlatformGrid(grid)).ToArray();
        var pads = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .Where(item => item.tags != null && item.tags.Contains("defense-reservation")).ToArray();
        if (cores.Length != 1 || entrances.Length != 11 || entrances.Count(item => item.IsFlyingEntrance) != 4)
            throw new InvalidOperationException("Facility requires one core, seven ground entrances and four flying entrances.");
        if (groundGrids.Length != pads.Length || pads.Any(pad =>
                !groundGrids.Any(grid => grid.name == "TrapPlacementGrid_" + pad.objectId)))
            throw new InvalidOperationException("Every facility defense reservation requires a usable placement grid.");
        foreach (string id in new[] { "upper-defense--1--2", "upper-defense-1--2" })
        {
            var grid = groundGrids.SingleOrDefault(item => item.name == "TrapPlacementGrid_" + id);
            if (grid == null) throw new InvalidOperationException("Missing core-adjacent upper defense grid: " + id);
            int openCells = 0;
            for (int y = 0; y < grid.Rows; y++)
            for (int x = 0; x < grid.Columns; x++)
                if (grid.IsOpen(new Vector2Int(x, y))) openCells++;
            if (openCells != 64)
                throw new InvalidOperationException("Core-adjacent upper defense grid must have 64 cells: " +
                    id + " has " + openCells);
        }
        int exteriorCells = 0, rearCells = 0, wingCells = 0, allCells = 0;
        var lanes = world.GetComponentInChildren<MonsterPathGrid>();
        foreach (var grid in groundGrids)
        {
            bool roadPlatform = IsRoadDefensePlatform(grid.name.Substring("TrapPlacementGrid_".Length));
            int count = 0;
            for (int y = 0; y < grid.Rows; y++)
            for (int x = 0; x < grid.Columns; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!grid.IsOpen(cell)) continue;
                count++;
                Vector3 point = grid.CellToWorld(cell);
                if (grid.Surface != TrapPlacementGrid.SurfaceKind.Platform && lanes.TryWorldToCell(point, out var roadCell) && lanes.IsOpen(roadCell))
                    throw new InvalidOperationException("Facility placement cell overlaps an enemy lane: " + grid.name);
                if (!Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - (point.y - TrapGridAuthoring.SurfaceOffset)) > .03f)
                    throw new InvalidOperationException("Facility placement cell lacks aligned support: " + grid.name + cell);
            }
            if (count == 0) throw new InvalidOperationException("Empty facility placement grid: " + grid.name);
            if (roadPlatform && (grid.Surface != TrapPlacementGrid.SurfaceKind.Platform || grid.Columns != 12 ||
                    grid.Rows != 20 || Mathf.Abs(grid.CellSize - 1f) > .001f || count != 240))
                throw new InvalidOperationException("The road platform requires 12 x 20 open cells: " + grid.name);
            bool rearPad = grid.name.Contains("rear-defense-");
            bool outerWingPad = grid.name.Contains("wing-defense-") && grid.name.EndsWith("-apron", StringComparison.Ordinal);
            var definition = Resources.Load<TrapDefinition>(grid.name.Contains("exterior-aa-")
                ? "DualMissileLauncherLoaded"
                : (roadPlatform || rearPad || outerWingPad) ? "XM777" : "AutoSentryTurret");
            if (definition == null) throw new InvalidOperationException("Facility defense trap definition is missing.");
            bool canPlace = false;
            for (int y = 0; y < grid.Rows && !canPlace; y++)
            for (int x = 0; x < grid.Columns && !canPlace; x++)
            {
                var cell = new Vector2Int(x, y);
                if (grid.IsOpen(cell) && grid.CanPlaceTrap(cell, definition, out _)) canPlace = true;
            }
            if (!canPlace) throw new InvalidOperationException("No valid " + definition.DisplayName + " footprint on " + grid.name);
            allCells += count;
            if (grid.name.Contains("exterior-")) exteriorCells += count;
            if (rearPad) rearCells += count;
            if (grid.name.Contains("wing-defense-")) wingCells += count;
        }
        ValidateFacilityWingDefensePads(groundGrids, lanes);
        foreach (var entrance in entrances)
        {
            if (!entrance.SpawningEnabled || entrance.Core != cores[0] || entrance.EnemyPrefab == null)
                throw new InvalidOperationException("Facility entrance is not configured: " + entrance.name);
            if (entrance.IsFlyingEntrance) continue;
            string id = entrance.GetComponent<MapForgeObjectProperties>().objectId;
            bool rear = id.StartsWith("enemy-spawn-upper-", StringComparison.Ordinal);
            var mission = entrance.GetComponent<AuthoredMonsterRoute>();
            if (mission == null || mission.Routes.Count != (rear ? 1 : 2))
                throw new InvalidOperationException("Ground entrance has an unexpected number of cargo branches: " + entrance.name);
            if (entrance.GroundSpawnAreaSize != new Vector2(6f, 4f) || entrance.GroundRouteLateralSpread <= 0f)
                throw new InvalidOperationException("Ground entrance is missing its spawn area or safe lane spread: " + entrance.name);
            float enemyHalfWidth = groundHalfWidth;
            if (id == MiddleSpawnId)
            {
                var riftback = AssetDatabase.LoadAssetAtPath<GameObject>(RiftbackAuthoring.PrefabPath);
                var crawler = RequiredEnemy(EmpCrawlerAuthoring.PrefabPath);
                var waves = new SerializedObject(entrance).FindProperty("waveSpawnSettings");
                var wave = waves.GetArrayElementAtIndex(RiftbackWave - 1);
                float share = wave.FindPropertyRelative("alternateShare").floatValue;
                if (riftback == null || !entrance.IsWaveEnabled(RiftbackWave) ||
                    wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue != riftback ||
                    EnemySpawnPoint.GetAlternateCount(entrance.GetEnemiesPerWave(RiftbackWave), share) != 1)
                    throw new InvalidOperationException("The third middle-lane wave must spawn one Riftback.");
                var empWave = waves.GetArrayElementAtIndex(EmpCrawlerWave - 1);
                if (!entrance.IsWaveEnabled(EmpCrawlerWave) ||
                    empWave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue != crawler ||
                    !Mathf.Approximately(empWave.FindPropertyRelative("alternateMoveSpeed").floatValue,
                        MonsterSpeciesCatalog.EmpCrawler.MoveSpeed) ||
                    EnemySpawnPoint.GetAlternateCount(entrance.GetEnemiesPerWave(EmpCrawlerWave),
                        empWave.FindPropertyRelative("alternateShare").floatValue) != 1)
                    throw new InvalidOperationException("The eighth middle-lane wave must spawn one EM-07.");
                enemyHalfWidth = GetMaximumGroundEnemyHalfWidth(entrance.EnemyPrefab, riftback, crawler);
            }
            ValidateGroundSpawnAndRouteDistribution(entrance, cores[0], enemyHalfWidth);
            if (rear && (entrance.TravelDirection != Vector3.back ||
                Enumerable.Range(1, 9).Any(wave => entrance.IsWaveEnabled(wave)) ||
                !entrance.IsWaveEnabled(10) || entrance.GetEnemiesPerWave(10) != 8))
                throw new InvalidOperationException("Rear entrance must face the factory and join from wave ten: " + entrance.name);
            if ((id == PumpSpawnId || id == WorkshopSpawnId) &&
                (entrance.TravelDirection != (id == PumpSpawnId ? Vector3.right : Vector3.left) ||
                Enumerable.Range(1, 3).Any(wave => entrance.IsWaveEnabled(wave)) ||
                !entrance.IsWaveEnabled(4) || entrance.GetEnemiesPerWave(4) != 10 ||
                entrance.GetComponent<FacilityPumpIntake>() == null))
                throw new InvalidOperationException("Invalid fourth-wave side entrance: " + id);
            for (int i = 1; i <= mission.Routes.Count; i++)
            {
                var route = mission.GetRoute(i, cores[0]);
                if (Vector3.Distance(route[0], entrance.transform.position) > .2f ||
                    Mathf.Abs(route[route.Count - 1].y - UpperFloorHeight) > .01f)
                    throw new InvalidOperationException("Ground mission is detached from entrance/floor: " + entrance.name);
            }
        }
        ValidateGroundRoads(world, lanes);
        ValidateFacilityRoadsideWallPanels(world.transform, wallGrids);
        ValidateFacilityCeilingTrapPanels(world.transform, ceilingGrids);
        ValidateFacilityAirRoutes(world, cores[0], entrances, groundGrids);
        var sentry = Resources.Load<TrapDefinition>("AutoSentryTurret").Prefab.GetComponentInChildren<AutoSentryTurret>(true);
        Debug.Log($"FACILITY_GAMEPLAY_PASS: {entrances.Length} entrances, {groundGrids.Length} ground/platform grids and " +
            $"{ceilingGrids.Length} ceiling grids ({ceilingGrids.Sum(grid => grid.Columns * grid.Rows)} cells), " +
            $"{exteriorCells} front yard / {rearCells} rear yard / {wingCells} side wings / {allCells} total usable 1m cells; " +
            $"current sentry prefab range {sentry.DetectionRange:F1}m. Ground missions use authored ramp heights.");
    }

    private static void ValidateFacilityBossGroups(GameObject world)
    {
        var manager = world.GetComponentInChildren<WaveManager>();
        var data = new SerializedObject(manager);
        var groups = data.FindProperty("bossGroups");
        if (groups.arraySize != 5)
            throw new InvalidOperationException("Facility Boss battle requires TF-04 plus four drone groups.");
        if (groups.GetArrayElementAtIndex(0).FindPropertyRelative("hideBossHealthBar").boolValue)
            throw new InvalidOperationException("TF-04 requires a dedicated Boss HUD health bar.");
        var hurricane = RequiredEnemy(HurricaneDroneAuthoring.EnemyPrefabPath);
        var typhoon = RequiredEnemy(TyphoonDroneAuthoring.PrefabPath);
        for (int i = 1; i < groups.arraySize; i++)
        {
            var group = groups.GetArrayElementAtIndex(i);
            bool isHurricane = i is 1 or 3;
            if (!group.FindPropertyRelative("hideBossHealthBar").boolValue ||
                group.FindPropertyRelative("bossCount").intValue != (isHurricane ? 30 : 20) ||
                !Mathf.Approximately(group.FindPropertyRelative("spawnInterval").floatValue,
                    isHurricane ? .45f : .55f) ||
                group.FindPropertyRelative("bossPrefab").objectReferenceValue != (isHurricane ? hurricane : typhoon))
                throw new InvalidOperationException("Facility drone Boss groups are inconsistent.");
        }
        Debug.Log("FACILITY_BOSS_GROUPS_PASS: only TF-04 has a Boss HUD health bar; each route has 30 Hurricane / 20 Typhoon drones with interval spawning.");
    }

    private static void ValidateFacilityWaveSchedule(GameObject world, EnemySpawnPoint[] entrances)
    {
        if (world.GetComponentInChildren<WaveManager>().TotalWaves != FacilityWaveCount ||
            entrances.Any(point => point.TotalWaves != FacilityWaveCount ||
                point.WaveTransitionCount != FacilityWaveCount - 1))
            throw new InvalidOperationException("Incomplete facility wave schedule.");
        var soldier = RequiredEnemy(MaskedSoldierAuthoring.PrefabPath);
        foreach (var point in entrances)
        {
            string id = point.GetComponent<MapForgeObjectProperties>().objectId;
            var data = new SerializedObject(point);
            var waves = data.FindProperty("waveSpawnSettings");
            var delays = data.FindProperty("waveTransitionDelays");
            if (!point.enabled || waves.arraySize != FacilityWaveCount ||
                point.InitialWaveDelay != 30f || point.SpawnInterval != 1.5f ||
                Enumerable.Range(0, delays.arraySize).Any(index => delays.GetArrayElementAtIndex(index).floatValue != 45f))
                throw new InvalidOperationException("Invalid facility wave timing or schedule: " + id);
            if (point.IsFlyingEntrance) continue;

            int[] counts = id switch
            {
                MiddleSpawnId => new[] { 10, 12, 16, 16, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 25 },
                "enemy-spawn-left" or "enemy-spawn-right" => new[] { 10, 14, 17, 12, 12, 13, 14, 15, 16, 15, 16, 17, 18, 19, 15 },
                "enemy-spawn-upper-left" or "enemy-spawn-upper-right" => new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 8, 9, 9, 10, 8 },
                PumpSpawnId or WorkshopSpawnId => new[] { 0, 0, 0, 10, 14, 15, 14, 14, 14, 8, 8, 7, 7, 6, 2 },
                _ => throw new InvalidOperationException("Unknown facility ground spawn: " + id)
            };
            for (int i = 0; i < waves.arraySize; i++)
            {
                var wave = waves.GetArrayElementAtIndex(i);
                int count = wave.FindPropertyRelative("enemyCount").intValue;
                var alternate = wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue;
                float share = wave.FindPropertyRelative("alternateShare").floatValue;
                float speed = wave.FindPropertyRelative("alternateMoveSpeed").floatValue;
                if (IsBombHoundWave(id, i + 1))
                {
                    if (alternate != RequiredEnemy(BombHoundAuthoring.PrefabPath) ||
                        !Mathf.Approximately(speed, MonsterSpeciesCatalog.BombHound.MoveSpeed))
                        throw new InvalidOperationException($"Invalid Bomb Hound: {id}, wave {i + 1}.");
                }
                if (count != counts[i] || wave.FindPropertyRelative("enabled").boolValue != (count > 0) ||
                    wave.FindPropertyRelative("enemyPrefab").objectReferenceValue != soldier ||
                    (alternate == null && (speed != 0f || share != 0f)) ||
                    (alternate != null && EnemySpawnPoint.GetAlternateCount(count, share) < 1))
                    throw new InvalidOperationException($"Invalid facility ground roster: {id}, wave {i + 1}.");
            }
        }

        int[] totals = { 30, 40, 50, 60, 70, 75, 80, 85, 90, 95, 100, 105, 110, 115, 95 };
        for (int number = 1; number <= FacilityWaveCount; number++)
        {
            int count = 0;
            var roster = new HashSet<string>();
            foreach (var point in entrances.Where(item => item.IsWaveEnabled(number)))
            {
                var wave = new SerializedObject(point).FindProperty("waveSpawnSettings")
                    .GetArrayElementAtIndex(number - 1);
                int size = point.GetEnemiesPerWave(number);
                count += size;
                roster.Add(wave.FindPropertyRelative("enemyPrefab").objectReferenceValue.name);
                var alternate = wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue;
                if (alternate && EnemySpawnPoint.GetAlternateCount(size, wave.FindPropertyRelative("alternateShare").floatValue) > 0)
                    roster.Add(alternate.name);
            }
            if (count != totals[number - 1])
                throw new InvalidOperationException($"Facility wave {number} must spawn {totals[number - 1]} enemies, found {count}.");
            Debug.Log($"FACILITY_WAVE {number}: {count} enemies, {string.Join(", ", roster)}");
        }
    }

    private static void ValidateFacilityCeilingTrapPanels(Transform world, TrapPlacementGrid[] grids)
    {
        var trap = Resources.Load<TrapDefinition>("ThroatLamp");
        int panelCount = FacilityCeilingJunctions.Length + FrontBridgeLanes.Length;
        if (grids.Length != panelCount || trap == null || trap.MountType != TrapMountType.Ceiling)
            throw new InvalidOperationException($"Facility requires {panelCount} ceiling panels and a ceiling trap definition.");

        ValidateFrontBridgeTrapPanels(world, trap);

        var groundRoad = world.Find(RoadGroup + "/Ground Road 0")?.GetComponent<TrapPlacementGrid>();
        if (groundRoad == null) throw new InvalidOperationException("Facility ground road grid is missing.");
        foreach (var junction in FacilityCeilingJunctions)
        {
            Bounds expected = FacilityCeilingPanelBounds(junction.centerX, junction.roadHalfWidth);
            Transform panel = world.Find(FacilityCeilingPanelPrefix + junction.name);
            var grid = grids.SingleOrDefault(candidate => candidate.transform.parent == panel);
            if (grid == null || grid.SupportCollider == null || grid.SupportCollider.transform != panel ||
                !grid.SupportsDefinition(trap) || Mathf.Abs(grid.CellSize - FacilityCeilingCellSize) > .001f ||
                Mathf.Abs(grid.Columns * grid.CellSize - expected.size.x) > .001f ||
                Mathf.Abs(grid.Rows * grid.CellSize - expected.size.z) > .001f ||
                (grid.SupportCollider.bounds.center - expected.center).sqrMagnitude > .000001f ||
                (grid.SupportCollider.bounds.size - expected.size).sqrMagnitude > .000001f)
                throw new InvalidOperationException("Invalid ceiling panel or grid bounds at " + junction.name);

            for (int y = 0; y < grid.Rows; y++)
            for (int x = 0; x < grid.Columns; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!grid.IsOpen(cell))
                    throw new InvalidOperationException("Ceiling panel contains a closed trap cell: " + grid.name + cell);
                if (!grid.HasSurfaceSupport(cell, Vector2Int.one, trap, out string failure))
                    throw new InvalidOperationException("Ceiling panel cell lacks trap support: " + grid.name + cell + " " + failure);
                Vector3 center = expected.min + new Vector3((x + .5f) * grid.CellSize, -grid.SurfaceOffset,
                    (y + .5f) * grid.CellSize);
                if ((grid.CellToWorld(cell) - center).sqrMagnitude > .000001f ||
                    !groundRoad.TryWorldToCell(center, out var roadCell) || !groundRoad.IsOpen(roadCell))
                    throw new InvalidOperationException($"Ceiling cell at {junction.name} is misaligned with the ground road at {center}.");
            }

            bool canPlace = false;
            for (int y = 0; y < grid.Rows && !canPlace; y++)
            for (int x = 0; x < grid.Columns && !canPlace; x++)
                canPlace = grid.CanPlaceTrap(new Vector2Int(x, y), trap, out _);
            if (!canPlace) throw new InvalidOperationException("No valid ceiling trap footprint on " + grid.name);
            Debug.Log($"FACILITY_CEILING_JUNCTION_PASS: {junction.name} centered at ({expected.center.x}, " +
                $"{expected.center.z}), {grid.Columns}x{grid.Rows} one-metre cells.");
        }
    }

    private static float GetMaximumGroundEnemyHalfWidth(params GameObject[] prefabs)
    {
        float maximum = 0.3f;
        foreach (GameObject prefab in prefabs)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            if (string.IsNullOrEmpty(path)) continue;
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Physics.SyncTransforms();
                foreach (Collider collider in contents.GetComponentsInChildren<Collider>(true))
                {
                    if (collider.isTrigger) continue;
                    Vector3 scale = collider.transform.lossyScale;
                    scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    float halfWidth = collider switch
                    {
                        CapsuleCollider capsule when capsule.direction == 1 => capsule.radius * Mathf.Max(scale.x, scale.z),
                        SphereCollider sphere => sphere.radius * Mathf.Max(scale.x, scale.z),
                        BoxCollider box => box.size.x * scale.x * 0.5f,
                        MeshCollider mesh when mesh.sharedMesh != null => mesh.sharedMesh.bounds.extents.x * scale.x,
                        _ => 0.3f
                    };
                    maximum = Mathf.Max(maximum, halfWidth);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        return maximum;
    }

    private static void ValidateGroundSpawnAndRouteDistribution(EnemySpawnPoint entrance, EnemyCore core,
        float groundHalfWidth)
    {
        const int sampleCount = 9;
        const int seed = 918273;
        EnemySpawnPoint.BuildGroundSpawnDistribution(entrance.PathGrid, entrance.transform.position,
            entrance.TravelDirection, entrance.GroundSpawnAreaSize, entrance.GroundRouteLateralSpread,
            sampleCount, seed, out Vector3[] spawnPositions, out _);
        if (spawnPositions.Length != sampleCount || spawnPositions.Distinct().Count() != sampleCount)
            throw new InvalidOperationException("Ground spawn area cannot provide nine distinct positions: " + entrance.name);
        for (int i = 0; i < spawnPositions.Length; i++)
        {
            if (!entrance.PathGrid.TryWorldToCell(spawnPositions[i], out Vector2Int cell)
                || !entrance.PathGrid.IsOpen(cell))
                throw new InvalidOperationException("Ground spawn sample is outside an open lane cell: " + entrance.name);
            if (IsFrontTunnelEntrance(entrance.GetComponent<MapForgeObjectProperties>().objectId) &&
                (spawnPositions[i].z < FrontTunnelSpawn - 2f || spawnPositions[i].z > FrontTunnelSpawn + 2f ||
                 Mathf.Abs(spawnPositions[i].y - FrontTunnelFloor - .08f) > .01f))
                throw new InvalidOperationException("Ground spawn sample is outside the lowered tunnel birth area: " + spawnPositions[i]);
        }

        AuthoredMonsterRoute mission = entrance.GetComponent<AuthoredMonsterRoute>();
        Vector3 forward = Vector3.ProjectOnPlane(entrance.TravelDirection, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        foreach (float offset in EnemySpawnPoint.BuildBalancedLaneOffsets(5,
                     entrance.GroundRouteLateralSpread, seed))
        for (int branch = 1; branch <= mission.Routes.Count; branch++)
        {
            Vector3 routeStart = entrance.transform.position + right * offset;
            List<Vector3> route = mission.GetRoute(branch, core, routeStart, offset, entrance.PathGrid);
            foreach (Vector3 point in route)
            {
                if (point.y > 0.1f) continue;
                if (!entrance.PathGrid.TryWorldToCell(point, out Vector2Int cell)
                    || !entrance.PathGrid.IsOpen(cell)) continue;

                float groundGap = IsFrontTunnelLane(point.x) && point.z < FrontTunnelRampTop &&
                    point.z > FrontTunnelRampFoot ? .05f : .02f;
                Vector3 bottom = point + Vector3.up * (groundHalfWidth + groundGap);
                Vector3 top = point + Vector3.up * (Mathf.Max(groundHalfWidth, 1.8f - groundHalfWidth) + 0.02f);
                Collider[] blockers = Physics.OverlapCapsule(bottom, top, groundHalfWidth,
                    ~0, QueryTriggerInteraction.Ignore);
                if (blockers.Length > 0)
                    throw new InvalidOperationException($"Lateral lane collides at {entrance.name}: {point}. " +
                        string.Join(", ", blockers.Select(collider => collider.name + " (" + collider.GetType().Name + ")")));
            }
        }
    }

    private static void ValidateFacilityAirRoutes(GameObject world, EnemyCore core, EnemySpawnPoint[] entrances,
        TrapPlacementGrid[] grids)
    {
        var air = entrances.Where(item => item.IsFlyingEntrance)
            .ToDictionary(item => item.GetComponent<MapForgeObjectProperties>().objectId);
        var rotation = world.GetComponentInChildren<FacilityAirWaveRotation>();
        int firstAirWave = FacilityAirWaveRotation.FirstAirWave;
        if (rotation == null || rotation.FrontLeft != air[FrontLeftAirSpawnId] ||
            rotation.FrontRight != air[FrontRightAirSpawnId] ||
            !rotation.FrontLeft.IsWaveEnabled(firstAirWave) || !rotation.FrontRight.IsWaveEnabled(firstAirWave))
            throw new InvalidOperationException("Both front air routes must start enabled for the first air raid.");

        var launcherDefinition = Resources.Load<TrapDefinition>("DualMissileLauncherLoaded");
        var launcher = launcherDefinition?.Prefab?.GetComponentInChildren<MissileLauncherTurret>(true);
        if (launcher == null || launcher.DetectionRange <= 0f)
            throw new InvalidOperationException("The facility air route check requires the dual missile launcher.");
        var routes = new[]
        {
            (FrontLeftAirSpawnId, false, "exterior-aa-left-reservation"),
            (FrontRightAirSpawnId, false, "exterior-aa-right-reservation"),
            (RearLeftAirSpawnId, true, "rear-defense-upper-left"),
            (RearRightAirSpawnId, true, "rear-defense-upper-right")
        };
        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(SourcePath));
        var sourceEntrances = source.objects.Where(node => node.unity?.spawnPoint?.flyingEntrance == true)
            .ToDictionary(node => node.id);
        var geometry = world.GetComponentsInChildren<MapForgeObjectProperties>(true)
            .ToDictionary(item => item.objectId);
        Bounds frontYard = geometry["exterior-yard-slab"].GetComponentInChildren<Renderer>().bounds;
        Bounds rearYard = geometry["rear-service-foundation"].GetComponentInChildren<Renderer>().bounds;
        var hurricane = AssetDatabase.LoadAssetAtPath<GameObject>(HurricaneDroneAuthoring.EnemyPrefabPath);
        var shortSpear = AssetDatabase.LoadAssetAtPath<GameObject>(ShortSpearDroneAuthoring.PrefabPath);
        if (hurricane == null || shortSpear == null || !hurricane.TryGetComponent<HurricaneDroneEnemy>(out _))
            throw new InvalidOperationException("The facility air routes require both drone enemy prefabs.");

        foreach (var (id, rear, padId) in routes)
        {
            var prefab = rear ? shortSpear : hurricane;
            var sourceEntrance = sourceEntrances[id];
            float expectedSpeed = rear ? ShortSpearDroneAuthoring.MoveSpeed : sourceEntrance.unity.spawnPoint.moveSpeed;
            var entrance = air[id];
            var waves = new SerializedObject(entrance).FindProperty("waveSpawnSettings");
            int[] counts = rear
                ? new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 4, 5 }
                : new[] { 0, 0, 0, 0, 0, 0, 2, 3, 4, 5, 6, 7, 4, 5, 5 };
            if (entrance.EnemyPrefab != prefab)
                throw new InvalidOperationException("Invalid drone prefab configuration: " + id);
            for (int i = 0; i < counts.Length; i++)
            {
                var wave = waves.GetArrayElementAtIndex(i);
                if (wave.FindPropertyRelative("enemyCount").intValue != counts[i] ||
                    wave.FindPropertyRelative("enabled").boolValue != (counts[i] > 0) ||
                    wave.FindPropertyRelative("enemyPrefab").objectReferenceValue != prefab ||
                    wave.FindPropertyRelative("alternateEnemyPrefab").objectReferenceValue != null ||
                    wave.FindPropertyRelative("alternateShare").floatValue != 0f ||
                    wave.FindPropertyRelative("alternateMoveSpeed").floatValue != 0f)
                    throw new InvalidOperationException($"Invalid facility air roster: {id}, wave {i + 1}.");
            }

            Vector3 start = entrance.transform.position;
            var position = sourceEntrance.transform.position;
            var expectedStart = new Vector3(position[0], position[1], position[2]);
            Vector3 end = core.Position + Vector3.up * entrance.FlightHeight;
            Vector3 route = end - start;
            float distance = route.magnitude;
            Vector3 direction = route.normalized;
            if (Vector3.Distance(start, expectedStart) > .01f ||
                Mathf.Abs(end.y - start.y) > .01f || Mathf.Abs(entrance.EntranceAltitude - start.y) > .01f ||
                distance < 115f || expectedSpeed <= 0f || !Mathf.Approximately(entrance.MoveSpeed, expectedSpeed) ||
                Vector3.Dot(entrance.transform.forward, direction) < .999f)
                throw new InvalidOperationException("Invalid facility air route: " + id);

            Bounds bounds = new Bounds(start, Vector3.zero);
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                probe.transform.SetPositionAndRotation(start, entrance.transform.rotation);
                foreach (var renderer in probe.GetComponentsInChildren<Renderer>())
                    if (renderer is not TrailRenderer) bounds.Encapsulate(renderer.bounds);
            }
            finally { UnityEngine.Object.DestroyImmediate(probe); }
            Physics.SyncTransforms();
            float spreadDiameter = entrance.FlyingSpawnSpread * 2f;
            bounds.Expand(new Vector3(spreadDiameter, 0f, spreadDiameter));
            if (rear ? bounds.min.z <= rearYard.max.z : bounds.max.z >= frontYard.min.z)
                throw new InvalidOperationException("Flying monster can spawn inside the playable yard: " + id);
            if (Physics.CheckBox(bounds.center, bounds.extents, Quaternion.identity, ~0,
                    QueryTriggerInteraction.Ignore) ||
                Physics.BoxCast(bounds.center, bounds.extents, direction, out _, Quaternion.identity, distance, ~0,
                    QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Flying monster plus spawn spread intersects scenery: " + id);

            var grid = grids.Single(item => item.name == "TrapPlacementGrid_" + padId);
            ValidateAirDefensePlacement(grid, launcherDefinition, launcher.DetectionRange, start, end);
            Debug.Log($"FACILITY_AIR_ROUTE_PASS: {id}, {distance:F2} m / {distance / entrance.MoveSpeed:F2} s, " +
                $"clear for {prefab.name} and covered by {padId}.");
        }

        // Front airborne monsters must fly the cargo-lane approach: parallel to the matching
        // ground road, over the factory shell, then along the shared core axis - never an
        // early beeline or a diagonal cut, and never crossing to the opposite lane.
        foreach (var id in new[] { FrontLeftAirSpawnId, FrontRightAirSpawnId })
        {
            var entrance = air[id];
            Vector3 start = entrance.transform.position;
            float flightY = core.Position.y + entrance.FlightHeight;
            var laneRoute = new List<Vector3>();
            if (!FlyingLaneApproach.TryBuildRoute(start, core.Position, laneRoute))
                throw new InvalidOperationException(
                    "Front air entrance must qualify for the cargo lane approach: " + id);
            float side = Mathf.Sign(start.x - core.Position.x);
            Vector3 previous = start;
            foreach (var basePoint in laneRoute)
            {
                if (float.IsNaN(basePoint.x) || float.IsInfinity(basePoint.x)
                    || float.IsNaN(basePoint.z) || float.IsInfinity(basePoint.z)
                    || Mathf.Sign(basePoint.x - core.Position.x) != side)
                    throw new InvalidOperationException(
                        "Front air lane route leaves its own side of the core axis: " + id);
                Vector3 point = basePoint + Vector3.up * entrance.FlightHeight;
                Vector3 segment = point - previous;
                if (Physics.BoxCast(previous, Vector3.one * 1.5f, segment.normalized, out _,
                        Quaternion.identity, segment.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException(
                        "Flying lane approach intersects scenery: " + id);
                previous = point;
            }
            Vector3 corePoint = core.Position + Vector3.up * entrance.FlightHeight;
            Vector3 finalSegment = corePoint - previous;
            if (Physics.BoxCast(previous, Vector3.one * 1.5f, finalSegment.normalized, out _,
                    Quaternion.identity, finalSegment.magnitude, ~0, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException(
                    "Flying lane core leg intersects scenery: " + id);
            Debug.Log($"FACILITY_AIR_LANE_PASS: {id}, {laneRoute.Count} lane waypoints on side {side}, clear at flight height {flightY:F1}.");
        }

        int[] expectedCounts = { 0, 0, 0, 0, 0, 0, 4, 6, 8, 10, 12, 14, 16, 18, 20 };
        for (int wave = 1; wave <= expectedCounts.Length; wave++)
        {
            int count = air.Values.Where(item => item.IsWaveEnabled(wave)).Sum(item => item.GetEnemiesPerWave(wave));
            if (count != expectedCounts[wave - 1])
                throw new InvalidOperationException($"Wave {wave} must spawn {expectedCounts[wave - 1]} flying monsters.");
        }
    }

    private static void ValidateAirDefensePlacement(TrapPlacementGrid grid, TrapDefinition launcher, float range,
        Vector3 start, Vector3 end)
    {
        if (grid.TryGetFootprint(launcher, out Vector2Int footprint))
        {
            Vector3 route = end - start;
            for (int y = 0; y < grid.Rows; y++)
            for (int x = 0; x < grid.Columns; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!grid.CanPlaceTrap(cell, launcher, out _)) continue;
                Vector3 site = grid.GetTrapWorldPosition(cell, footprint);
                Vector3 crossing = start + route * Mathf.Clamp01(Vector3.Dot(site - start, route) / route.sqrMagnitude);
                if (Vector3.Distance(site, crossing) < range &&
                    !Physics.Linecast(site + Vector3.up, crossing, ~0, QueryTriggerInteraction.Ignore)) return;
            }
        }
        throw new InvalidOperationException("No exposed missile launcher placement covers the flying approach: " + grid.name);
    }

    private static Bounds FacilityCentralGridBounds(Dictionary<string, MapForgeObjectProperties> instances)
    {
        var bounds = instances["exterior-yard-slab"].GetComponentInChildren<Renderer>().bounds;
        bounds.Encapsulate(instances["ground-slab"].GetComponentInChildren<Renderer>().bounds);
        bounds.Encapsulate(instances["rear-service-foundation"].GetComponentInChildren<Renderer>().bounds);
        return bounds;
    }

    private static MonsterPathGrid CreateFacilityLaneGrid(Transform parent,
        Dictionary<string, MapForgeObjectProperties> instances)
    {
        var slab = instances["ground-slab"].GetComponentInChildren<Renderer>().bounds;
        Bounds worldBounds = FacilityCentralGridBounds(instances);
        worldBounds.Encapsulate(new Vector3(0f, FrontTunnelFloor, FrontTunnelReserveEnd));
        foreach (string side in new[] { "left", "right" })
            worldBounds.Encapsulate(instances["wing-" + side + "-slab"].GetComponentInChildren<Renderer>().bounds);
        foreach (string id in new[] { PumpSpawnId, WorkshopSpawnId })
            worldBounds.Encapsulate(instances[id].transform.position + Vector3.right *
                Mathf.Sign(instances[id].transform.position.x) * 6f);
        var go = new GameObject("Facility Exterior Monster Lanes");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(worldBounds.min.x, 0f, worldBounds.min.z);
        var lanes = go.AddComponent<MonsterPathGrid>();
        var serialized = new SerializedObject(lanes);
        serialized.FindProperty("columns").intValue = Mathf.RoundToInt(worldBounds.size.x);
        serialized.FindProperty("rows").intValue = Mathf.RoundToInt(worldBounds.size.z);
        serialized.FindProperty("cellSize").floatValue = 1f;
        serialized.FindProperty("pathHeight").floatValue = 0f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        lanes.EnsureCellData();
        Vector3 origin = go.transform.position;
        lanes.ConfigureSurfaceStrips(new[] { -1, 1 }.Select(side =>
        {
            float x = side * FrontTunnelLaneCenter - origin.x;
            return new MonsterPathGrid.SurfaceStrip(
                new Vector2(x - FrontTunnelLaneHalfWidth, x + FrontTunnelLaneHalfWidth),
                FrontTunnelReserveEnd - origin.z, FrontTunnelRampFoot - origin.z, FrontTunnelRampTop - origin.z,
                FrontTunnelFloorStations.Skip(1).Select(FrontTunnelRoadHeight).ToArray());
        }).ToArray());
        float entranceZ = instances["front-wall-0"].transform.position.z;
        var rearApproaches = new[] { "left", "right" }.Select(side =>
            instances["route-cargo-upper-" + side + "-ramp-toe"].transform.position).ToArray();
        Vector3[] Approach(string wing) => new[] { "start", "mouth", "turn", "toe", "crest", "shutter", "apron", "door" }.Select(node =>
            instances["route-cargo-" + wing + "-" + node].transform.position).ToArray();
        var westApproach = Approach("pump");
        var eastApproach = Approach("workshop");
        Physics.SyncTransforms();
        for (int y = 0; y < lanes.Rows; y++)
        for (int x = 0; x < lanes.Columns; x++)
        {
            var cell = new Vector2Int(x, y);
            Vector3 center = lanes.CellToWorld(cell);
            bool frontLane = center.z <= entranceZ && InsideFrontRoadWidth(center.x) && SupportedFrontRoad(center);
            bool rearLane = rearApproaches.Any(toe => center.z >= toe.z && Mathf.Abs(center.x - toe.x) < 6f);
            bool wingLane = (center.x < slab.min.x && InSideApproach(center, westApproach)) ||
                (center.x > slab.max.x && InSideApproach(center, eastApproach));
            lanes.SetOpen(cell, frontLane || rearLane || wingLane);
        }
        return lanes;
    }

    private static bool InSideApproach(Vector3 point, Vector3[] approach)
    {
        for (int i = 1; i < approach.Length; i++)
            if (InsideSideLaneSegment(point, approach[i - 1], approach[i])) return true;
        return false;
    }

    private static void CreateFacilityDefenseGrid(Transform parent, MonsterPathGrid lanes, MapForgeObjectProperties pad,
        TrapPlacementGrid grid = null, Bounds? centralGridBounds = null)
    {
        Bounds bounds = pad.GetComponentInChildren<Renderer>().bounds;
        bool roadPlatform = IsRoadDefensePlatform(pad.objectId);
        float floor = roadPlatform ? bounds.max.y : bounds.min.y;
        Vector3 probe = new Vector3(bounds.center.x, floor + 1f, bounds.center.z);
        var hits = Physics.RaycastAll(probe, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)
            .Where(hit => hit.normal.y > .99f && Mathf.Abs(hit.point.y - floor) < .04f).OrderBy(hit => hit.distance).ToArray();
        if (hits.Length == 0) throw new InvalidOperationException("No support under defense pad " + pad.objectId);
        Vector3 anchor = TrapGridAuthoring.GroundAnchor(lanes);
        int columns = lanes.Columns, rows = lanes.Rows;
        bool[] mask;
        if (roadPlatform)
        {
            // These elevated surfaces are separate from the 2D ground lane mask.
            // Snap both edges to the lattice, allowing the outermost 8 cm to overhang.
            Vector3 offset = (bounds.min - lanes.transform.position) / lanes.CellSize;
            Vector3 limit = (bounds.max - lanes.transform.position) / lanes.CellSize;
            int left = Mathf.RoundToInt(offset.x), bottom = Mathf.RoundToInt(offset.z);
            columns = Mathf.RoundToInt(limit.x) - left;
            rows = Mathf.RoundToInt(limit.z) - bottom;
            anchor += new Vector3(left, 0f, bottom) * lanes.CellSize;
            mask = Enumerable.Repeat(true, columns * rows).ToArray();
        }
        else
        {
            bool coreAdjacentUpperPad = pad.objectId == "upper-defense--1--2" || pad.objectId == "upper-defense-1--2";
            Bounds? support = floor < .1f || coreAdjacentUpperPad ? (Bounds?)null : hits[0].collider.bounds;
            mask = TrapGridAuthoring.BuildDefensePadMask(lanes, anchor, bounds, support);
        }
        // The side approach update refitted only wing pads and the two relocated front pads.
        // Keep the central lattice on the earlier pads when rebuilding from the same map geometry.
        if (!roadPlatform && centralGridBounds is Bounds central && !pad.objectId.StartsWith(WingDefensePrefix, StringComparison.Ordinal) &&
            !FrontInteriorDefensePadIds.Contains(pad.objectId) && bounds.min.x >= central.min.x &&
            bounds.max.x <= central.max.x && bounds.min.z >= central.min.z && bounds.max.z <= central.max.z)
        {
            int left = Mathf.RoundToInt((central.min.x - lanes.transform.position.x) / lanes.CellSize);
            int bottom = Mathf.RoundToInt((central.min.z - lanes.transform.position.z) / lanes.CellSize);
            columns = Mathf.RoundToInt(central.size.x / lanes.CellSize);
            rows = Mathf.RoundToInt(central.size.z / lanes.CellSize);
            var cropped = new bool[columns * rows];
            for (int y = 0; y < rows; y++)
                Array.Copy(mask, (bottom + y) * lanes.Columns + left, cropped, y * columns, columns);
            mask = cropped;
            anchor += new Vector3(left, 0f, bottom) * lanes.CellSize;
        }
        if (grid == null)
        {
            grid = new GameObject("TrapPlacementGrid_" + pad.objectId).AddComponent<TrapPlacementGrid>();
            grid.transform.SetParent(parent, false);
        }
        grid.transform.position = anchor;
        grid.ConfigureLayout(columns, rows, lanes.CellSize, floor + TrapGridAuthoring.SurfaceOffset, mask,
            floor < .1f ? TrapPlacementGrid.SurfaceKind.Ground : TrapPlacementGrid.SurfaceKind.Platform);
        grid.PathGridOverride = lanes;
        // Reloaded grids discover the scene's single lane grid via ResolvePathGrid.
        if (floor > .1f && !grid.TryGetComponent<PlatformTrapGridLines>(out _))
            grid.gameObject.AddComponent<PlatformTrapGridLines>();
    }

    private static Bounds FacilityCeilingPanelBounds(float centerX, float roadHalfWidth)
    {
        return new Bounds(new Vector3(centerX, FacilityCeilingPanelHeight, SideLaneZ),
            new Vector3(roadHalfWidth * 2f, FacilityCeilingPanelThickness, SideLaneHalfWidth * 2f));
    }

    private static void CreateFacilityCeilingTrapPanels(Transform parent)
    {
        const string removedSuffix = "Workshop_Beam_East";
        Transform oldPanel = parent.Find(FacilityCeilingPanelPrefix + removedSuffix.Replace('_', ' '));
        if (oldPanel != null) UnityEngine.Object.DestroyImmediate(oldPanel.gameObject);
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Transform oldHanger = parent.Find($"{FacilityCeilingHangerPrefix}{removedSuffix} {x} {z}");
            if (oldHanger != null) UnityEngine.Object.DestroyImmediate(oldHanger.gameObject);
        }

        foreach (var junction in FacilityCeilingJunctions)
        {
            string panelName = FacilityCeilingPanelPrefix + junction.name;
            Transform existing = parent.Find(panelName) ??
                parent.Find(FacilityCeilingPanelPrefix + junction.oldSuffix.Replace('_', ' '));
            var panel = existing != null ? existing.gameObject : GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = panelName;
            ConfigureFacilityCeilingPanel(panel, junction.name.Replace(' ', '_'),
                FacilityCeilingPanelBounds(junction.centerX, junction.roadHalfWidth), parent, junction.oldSuffix);
        }
    }

    [MenuItem("MapForge/Update Facility Ceiling Trap Panels")]
    public static void UpdateFacilityCeilingTrapPanels()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before changing facility ceiling panels.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject world = scene.GetRootGameObjects().FirstOrDefault(root => root.name == MapForgeWorldImporter.RootName);
        if (world == null) throw new InvalidOperationException("Facility scene has no MapForgeWorld root.");

        string backupDirectory = Path.Combine(FacilityCeilingOutput, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(backupDirectory);
        File.Copy(ScenePath, Path.Combine(backupDirectory, Path.GetFileName(ScenePath)));
        File.Copy(ScenePath + ".meta", Path.Combine(backupDirectory, Path.GetFileName(ScenePath) + ".meta"));

        CreateFacilityCeilingTrapPanels(world.transform);
        Physics.SyncTransforms();
        ValidateFacilityCeilingTrapPanels(world.transform, world.GetComponentsInChildren<TrapPlacementGrid>(true)
            .Where(grid => grid.IsCeilingSurface).ToArray());
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save facility ceiling trap panels.");
        Debug.Log("FACILITY_CEILING_UPDATE_PASS: backup at " + backupDirectory);
    }

    [MenuItem("MapForge/Clean Legacy Facility Trap Grids")]
    public static void CleanLegacyFacilityTrapGrids()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before changing facility ceiling panels.");
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject world = scene.GetRootGameObjects().FirstOrDefault(root => root.name == MapForgeWorldImporter.RootName);
        if (world == null) throw new InvalidOperationException("Facility scene has no MapForgeWorld root.");

        string backupDirectory = Path.Combine(OutputDirectory, "ceiling-trap-boards-20261121", "backup");
        Directory.CreateDirectory(backupDirectory);
        string sceneBackup = Path.Combine(backupDirectory, "DOUBLE_LAYER_FACILITY.before-ceiling-grid.unity");
        if (!File.Exists(sceneBackup)) File.Copy(ScenePath, sceneBackup);
        string metaBackup = sceneBackup + ".meta";
        if (File.Exists(ScenePath + ".meta") && !File.Exists(metaBackup)) File.Copy(ScenePath + ".meta", metaBackup);

        CreateFacilityCeilingTrapPanels(world.transform);

        var newPanelTransforms = FacilityCeilingJunctions
            .Select(junction => world.transform.Find(FacilityCeilingPanelPrefix + junction.name))
            .Append(world.transform.Find(FrontBridgePanelGroup))
            .Where(transform => transform != null).ToArray();
        var legacyGrids = world.GetComponentsInChildren<TrapPlacementGrid>(true)
            .Where(grid => (grid.IsWallSurface && !IsFacilityRoadsideWallGrid(grid, world.transform)) || (grid.IsCeilingSurface
                && !newPanelTransforms.Any(panel => grid.transform.IsChildOf(panel))))
            .ToArray();
        var legacySupports = new HashSet<GameObject>();
        foreach (var grid in legacyGrids)
        {
            Collider support = grid.SupportCollider;
            if (support != null && IsLegacyTrapMountSupport(support.gameObject))
                legacySupports.Add(support.gameObject);
            UnityEngine.Object.DestroyImmediate(grid.gameObject);
        }

        foreach (Transform item in world.GetComponentsInChildren<Transform>(true))
        {
            if (newPanelTransforms.Any(panel => item == panel || item.IsChildOf(panel))) continue;
            if (item != world.transform && IsLegacyTrapMountSupport(item.gameObject))
                legacySupports.Add(item.gameObject);
        }
        foreach (var support in legacySupports)
            if (support != null) UnityEngine.Object.DestroyImmediate(support);

        CreateFacilityCeilingTrapPanels(world.transform);
        Physics.SyncTransforms();
        var remainingGrids = world.GetComponentsInChildren<TrapPlacementGrid>(true);
        if (remainingGrids.Any(grid => grid.IsWallSurface && !IsFacilityRoadsideWallGrid(grid, world.transform)))
            throw new InvalidOperationException("Legacy wall trap grids remain in the facility.");
        ValidateFacilityCeilingTrapPanels(world.transform, remainingGrids.Where(grid => grid.IsCeilingSurface).ToArray());
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, ScenePath))
            throw new IOException("Could not save facility ceiling trap panels.");
        Debug.Log("FACILITY_LEGACY_GRIDS_CLEAN_PASS: removed " + legacyGrids.Length
            + " legacy wall/ceiling grids and " + legacySupports.Count + " support objects.");
    }

    private static bool IsLegacyTrapMountSupport(GameObject candidate)
    {
        return candidate.name.StartsWith("Wall Trap Mount Plate", StringComparison.Ordinal)
            || candidate.name.StartsWith("Ceiling Trap Mount Plate", StringComparison.Ordinal)
            || candidate.name.StartsWith("Ceiling Panel Suspension", StringComparison.Ordinal);
    }

    private static void ConfigureFacilityCeilingPanel(GameObject panel, string suffix, Bounds bounds,
        Transform suspensionParent, string oldSuffix)
    {
        panel.transform.SetParent(suspensionParent, false);
        panel.transform.position = bounds.center;
        panel.transform.rotation = Quaternion.identity;
        panel.transform.localScale = bounds.size;
        panel.SetActive(true);
        panel.isStatic = true;
        var support = panel.GetComponent<BoxCollider>() ?? panel.AddComponent<BoxCollider>();
        support.enabled = true;
        support.isTrigger = false;
        Material panelMaterial = LoadFacilityCeilingPanelMaterial();
        var panelRenderer = panel.GetComponent<Renderer>();
        if (panelRenderer != null) panelRenderer.sharedMaterial = panelMaterial;

        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            string hangerName = $"{FacilityCeilingHangerPrefix}{suffix} {x} {z}";
            Transform existingHanger = suspensionParent.Find(hangerName) ??
                suspensionParent.Find($"{FacilityCeilingHangerPrefix}{oldSuffix} {x} {z}");
            GameObject hanger = existingHanger != null ? existingHanger.gameObject
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            hanger.name = hangerName;
            hanger.transform.SetParent(suspensionParent, false);
            const float hangerInset = .12f;
            hanger.transform.position = new Vector3(bounds.center.x + x * (bounds.extents.x - hangerInset),
                (bounds.center.y + FacilityCeilingSuspensionTop) * .5f,
                bounds.center.z + z * (bounds.extents.z - hangerInset));
            hanger.transform.rotation = Quaternion.identity;
            hanger.transform.localScale = new Vector3(.12f, FacilityCeilingSuspensionTop - bounds.center.y, .12f);
            hanger.isStatic = true;
            var hangerRenderer = hanger.GetComponent<Renderer>();
            if (hangerRenderer != null) hangerRenderer.sharedMaterial = panelMaterial;
        }

        string gridName = FacilityCeilingGridPrefix + suffix;
        var grid = panel.GetComponentsInChildren<TrapPlacementGrid>(true).FirstOrDefault();
        if (grid == null)
        {
            var gridObject = new GameObject(gridName);
            gridObject.transform.SetParent(panel.transform, false);
            grid = gridObject.AddComponent<TrapPlacementGrid>();
        }
        grid.gameObject.name = gridName;
        var mapping = new MapForgeSceneOrganization.CeilingTrapGridMap
        {
            cellSize = FacilityCeilingCellSize,
            surfaceOffset = 0.01f,
            autoFit = true
        };
        CeilingTrapGridAuthoring.Configure(grid, support, mapping);
    }

    private static Material LoadFacilityCeilingPanelMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(FacilityCeilingPanelMaterialPath);
        if (material != null) return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP/Lit shader is unavailable for facility ceiling panels.");
        material = new Material(shader)
        {
            name = "Facility Ceiling Panel",
            color = new Color(0.34f, 0.39f, 0.42f)
        };
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.28f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.42f);
        AssetDatabase.CreateAsset(material, FacilityCeilingPanelMaterialPath);
        return material;
    }

    public static void RenderFacilityCeilingPanelPreview()
    {
        ValidateSavedScene();
        string previewDirectory = Path.Combine(FacilityCeilingOutput, "preview");
        Directory.CreateDirectory(previewDirectory);
        Camera camera = Camera.main;
        Vector3 position = camera.transform.position;
        Quaternion rotation = camera.transform.rotation;
        float fieldOfView = camera.fieldOfView;
        RenderTexture previous = RenderTexture.active;
        var target = new RenderTexture(1600, 1000, 24);
        try
        {
            camera.targetTexture = target;
            camera.fieldOfView = 78f;
            foreach (var junction in FacilityCeilingJunctions)
            {
                string fileName = junction.name.Replace(' ', '-').ToLowerInvariant() + ".png";
                RenderShot(camera, target, new Vector3(junction.centerX, 1.6f, SideLaneZ - 10.5f),
                    new Vector3(junction.centerX, 4.4f, SideLaneZ), fileName, Vector3.up, previewDirectory);
            }
            Debug.Log("FACILITY_CEILING_PREVIEW_PASS: " + previewDirectory);
        }
        finally
        {
            camera.targetTexture = null;
            camera.fieldOfView = fieldOfView;
            camera.transform.SetPositionAndRotation(position, rotation);
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(target);
        }
    }

    private static void CollectFacilityRoute(string id, List<string> visiting,
        Dictionary<string, MapForgeSceneOrganization.Node> authored,
        Dictionary<string, MapForgeObjectProperties> instances, List<Transform[]> branches)
    {
        if (visiting.Contains(id) || !authored.TryGetValue(id, out var node) || !instances.ContainsKey(id))
            throw new InvalidOperationException("Invalid facility cargo route at " + id);
        visiting.Add(id);
        var links = node.unity.pathNode.links;
        if (links == null || links.Length == 0)
        {
            if (node.unity.pathNode.role != "end") throw new InvalidOperationException("Unterminated cargo route " + id);
            branches.Add(visiting.Select(key => instances[key].transform).ToArray());
        }
        else foreach (string next in links) CollectFacilityRoute(next, new List<string>(visiting), authored, instances, branches);
    }
}
