using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TF04FoundryBossAuthoring
{
    public const string ModelPath = "Assets/Models/ThunderFoundryBoss/TF04_Refined.fbx";
    public const string PrefabPath = "Assets/Resources/TF04FoundryBoss.prefab";
    public const string ScenePath = DoubleLayerFacilityAuthoring.ScenePath;
    private const string BossEntranceId = "enemy-spawn-middle";
    private static readonly string[] MiddleDoorIds =
        { "entrance-lintel-0", "door-jamb-0--1", "door-jamb-0-1", "door-head-0", "door-roller-0" };

    [MenuItem("Tools/塔防/生成雷鸣工厂首领预制体")]
    public static void BuildPrefab()
    {
        ConfigureModelImport();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) throw new MissingReferenceException("Refined TF04 model was not imported: " + ModelPath);

        var root = new GameObject("TF04 Foundry Boss");
        try
        {
            var modelRoot = new GameObject("Walking Rig").transform;
            modelRoot.SetParent(root.transform, false);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, modelRoot);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;

            var collider = root.AddComponent<BoxCollider>();
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
            collider.center = bounds.center;
            collider.size = bounds.size;
            root.AddComponent<EnemyHealth>();
            var follower = new SerializedObject(root.AddComponent<MonsterPathFollower>());
            follower.FindProperty("turnSpeed").floatValue = 95f;
            follower.FindProperty("turnBeforeMoving").boolValue = true;
            follower.ApplyModifiedPropertiesWithoutUndo();
            var movement = new SerializedObject(root.AddComponent<TF04FoundryBossMovement>());
            movement.FindProperty("modelRoot").objectReferenceValue = modelRoot;
            movement.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<EnemyInstance>();
            var entrance = new SerializedObject(root.AddComponent<TF04BossEntranceCinematic>());
            entrance.FindProperty("visualRoot").objectReferenceValue = visual.transform;
            entrance.FindProperty("droneVisualPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(HurricaneDroneAuthoring.ModelPath);
            entrance.FindProperty("openingDelay").floatValue = 0f;
            TF04EntranceAuthoring.Bind(entrance);
            entrance.ApplyModifiedPropertiesWithoutUndo();
            TF04LanceEffectsAuthoring.Attach(root, visual.transform);
            TF04CannonEffectsAuthoring.Attach(root, visual.transform);
            TF04GrenadeEffectsAuthoring.Attach(root, visual.transform);
            TF04MortarEffectsAuthoring.Attach(root, visual.transform);
            TF04SmokeGrenadeEffectsAuthoring.Attach(root, visual.transform);

            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                throw new IOException("Could not save the TF04 prefab: " + PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("TF04_FOUNDRY_BOSS_PREFAB_PASS " + PrefabPath);
    }

    private static void ConfigureModelImport()
    {
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        var coat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/ThunderFoundryBoss/TF04_FoundryCoat.mat");
        if (importer == null || coat == null) throw new MissingReferenceException("TF04 model or chassis material is missing.");
        importer.bakeAxisConversion = true;
        importer.preserveHierarchy = true;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), coat.name), coat);
        importer.SaveAndReimport();
    }

    [MenuItem("MapForge/Update Thunder Foundry Boss Setup")]
    public static void UpdateFacilityBossSetup()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildPrefab();
        EditorSceneManager.OpenScene(ScenePath);
        WaveManager manager = Object.FindAnyObjectByType<WaveManager>();
        var world = GameObject.Find(MapForgeWorldImporter.RootName);
        var objects = world.GetComponentsInChildren<MapForgeObjectProperties>(true).ToDictionary(item => item.objectId);
        var entrance = objects[BossEntranceId].GetComponent<EnemySpawnPoint>();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (manager == null || entrance == null || prefab == null)
            throw new MissingReferenceException("The facility boss manager, middle entrance, or prefab is missing.");

        var source = MapForgeSceneOrganization.Parse(File.ReadAllText(DoubleLayerFacilityAuthoring.SourcePath));
        foreach (string id in MiddleDoorIds)
        {
            var door = source.objects.Single(node => node.id == id).transform;
            Transform target = objects[id].transform;
            target.localPosition = new Vector3(door.position[0], door.position[1], door.position[2]);
            target.localScale = new Vector3(door.scale[0], door.scale[1], door.scale[2]);
        }
        ConfigureBossGroup(manager, entrance, prefab);
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        if (!EditorSceneManager.SaveScene(manager.gameObject.scene)) throw new IOException("Could not save " + ScenePath);
        Debug.Log("TF04_FOUNDRY_BOSS_SCENE_PASS entrance=" + entrance.name + " route=authored-middle-cargo");
    }

    internal static void ConfigureBossGroup(WaveManager manager, EnemySpawnPoint entrance, GameObject prefab)
    {
        var serialized = new SerializedObject(manager);
        SerializedProperty groups = serialized.FindProperty("bossGroups");
        groups.arraySize = 1;
        SerializedProperty group = groups.GetArrayElementAtIndex(0);
        group.FindPropertyRelative("entrance").objectReferenceValue = entrance;
        group.FindPropertyRelative("bossName").stringValue = "雷鸣工厂守卫";
        group.FindPropertyRelative("bossPrefab").objectReferenceValue = prefab;
        group.FindPropertyRelative("bossCount").intValue = 1;
        group.FindPropertyRelative("bossHealth").floatValue = 1000f;
        group.FindPropertyRelative("coreDamage").floatValue = 15f;
        group.FindPropertyRelative("escortCount").intValue = 0;
        group.FindPropertyRelative("escortPrefab").objectReferenceValue = null;
        serialized.FindProperty("bossPreparationSeconds").floatValue = 20f;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
