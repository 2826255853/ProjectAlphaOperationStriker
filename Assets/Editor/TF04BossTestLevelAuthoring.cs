using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TF04BossTestLevelAuthoring
{
    private const string SourceScenePath = "Assets/Scenes/DOUBLE_LAYER_FACILITY.unity";
    private const string TestScenePath = "Assets/Scenes/TF04_BOSS_TEST.unity";
    private const string BossSpawnId = "enemy-spawn-middle";

    [MenuItem("Tools/Tower Defense/Create TF-04 Boss Test Level")]
    public static void CreateBossTestLevel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play Mode before creating the boss test scene.");
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TestScenePath) == null
            && !AssetDatabase.CopyAsset(SourceScenePath, TestScenePath))
            throw new InvalidOperationException("Could not copy the Double Layer Facility scene.");

        Scene scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
        GameObject oldTestController = GameObject.Find("TF-04 Boss Test Controller");
        if (oldTestController != null) UnityEngine.Object.DestroyImmediate(oldTestController);
        MapForgeObjectProperties[] mapObjects = UnityEngine.Object.FindObjectsByType<MapForgeObjectProperties>(
            FindObjectsSortMode.None);
        EnemySpawnPoint bossEntrance = null;
        foreach (MapForgeObjectProperties mapObject in mapObjects)
        {
            if (mapObject.objectId == BossSpawnId)
            {
                bossEntrance = mapObject.GetComponent<EnemySpawnPoint>();
                continue;
            }

            if (mapObject.GetComponent<EnemySpawnPoint>() != null)
                mapObject.gameObject.SetActive(false);
        }

        WaveManager waveManager = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
        GameObject bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
        if (bossEntrance == null || waveManager == null || bossPrefab == null)
            throw new MissingReferenceException("The copied scene is missing its boss entrance, wave manager, or TF-04 prefab.");

        bossEntrance.SpawningEnabled = true;
        var entranceData = new SerializedObject(bossEntrance);
        SerializedProperty waves = entranceData.FindProperty("waveSpawnSettings");
        for (int i = 0; i < waves.arraySize; i++)
            waves.GetArrayElementAtIndex(i).FindPropertyRelative("enabled").boolValue = false;
        entranceData.ApplyModifiedPropertiesWithoutUndo();

        var managerData = new SerializedObject(waveManager);
        managerData.FindProperty("totalWaves").intValue = 1;
        managerData.ApplyModifiedPropertiesWithoutUndo();
        TF04FoundryBossAuthoring.ConfigureBossGroup(waveManager, bossEntrance, bossPrefab);
        managerData = new SerializedObject(waveManager);
        managerData.FindProperty("bossPreparationSeconds").floatValue = 0f;
        managerData.ApplyModifiedPropertiesWithoutUndo();

        EnemySpawnPoint[] activeEntrances = UnityEngine.Object.FindObjectsByType<EnemySpawnPoint>();
        if (activeEntrances.Length != 1 || activeEntrances[0] != bossEntrance)
            throw new InvalidOperationException("The boss test scene must have only its middle entrance active.");

        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, TestScenePath))
            throw new InvalidOperationException("Could not save the TF-04 boss test scene.");
        AssetDatabase.SaveAssets();
        Debug.Log("TF04_BOSS_TEST_LEVEL_PASS " + TestScenePath);
    }
}
