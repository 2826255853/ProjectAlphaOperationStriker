using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using AlphaStriker.Cinematics;

/// <summary>
/// Step 03: creates the scene-level After Thunder binding on the test level (AfterThunder)
/// and on the formal facility (Legacy by default). The formal scene is never switched here.
/// </summary>
public static class AfterThunderSceneSetup
{
    public const string FacilityScene = "Assets/Scenes/DOUBLE_LAYER_FACILITY.unity";
    public const string TestScene = "Assets/Scenes/TF04_BOSS_TEST.unity";
    public const string DirectorName = "After Thunder Director";
    public const string DefinitionPath = "Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunderDefinition.asset";

    [MenuItem("Tools/Alpha Striker/雷霆之后/刷新测试关绑定（AfterThunder）")]
    public static void RefreshTestScene()
    {
        var def = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(DefinitionPath);
        if (!def) { Debug.LogError("AFTER_THUNDER_DEFINITION_MISSING " + DefinitionPath); return; }
        var scene = EditorSceneManager.OpenScene(TestScene, OpenSceneMode.Single);
        var bindings = Bind(scene, def, AfterThunderBindings.VersionChoice.AfterThunder);
        string reason = bindings.Validate();
        if (reason.Length > 0) throw new InvalidOperationException("Test binding invalid: " + reason);
        // Preserve single-middle-spawn and zero-preparation configuration.
        var spawns = UnityEngine.Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var active = spawns.Where(s => s.gameObject.activeInHierarchy && s.SpawningEnabled).ToArray();
        if (active.Length != 1 || active[0].name != "Enemy Spawn Middle")
            throw new InvalidOperationException("Test scene must keep only the middle spawn active.");
        var wm = UnityEngine.Object.FindAnyObjectByType<WaveManager>();
        if (!wm) throw new MissingReferenceException("WaveManager missing");
        var so = new SerializedObject(wm);
        if (Math.Abs(so.FindProperty("bossPreparationSeconds").floatValue) > .0001f)
            throw new InvalidOperationException("Test scene must keep zero boss preparation.");
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, TestScene)) throw new IOException("Save failed: " + TestScene);
        Debug.Log("AFTER_THUNDER_TEST_BINDING_PASS version=" + bindings.selectedVersion + " spawns=" + spawns.Length + " active=" + active.Length);
    }

    [MenuItem("Tools/Alpha Striker/雷霆之后/刷新正式场景绑定（保持 Legacy）")]
    public static void RefreshFacilityScene()
    {
        var def = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(DefinitionPath);
        if (!def) { Debug.LogError("AFTER_THUNDER_DEFINITION_MISSING " + DefinitionPath); return; }
        var scene = EditorSceneManager.OpenScene(FacilityScene, OpenSceneMode.Single);
        var bindings = Bind(scene, def, AfterThunderBindings.VersionChoice.Legacy);
        if (bindings.selectedVersion != AfterThunderBindings.VersionChoice.Legacy)
            throw new InvalidOperationException("Formal scene must stay on Legacy.");
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene, FacilityScene)) throw new IOException("Save failed: " + FacilityScene);
        Debug.Log("AFTER_THUNDER_FACILITY_BINDING_PASS version=" + bindings.selectedVersion);
    }

    [MenuItem("Tools/Alpha Striker/雷霆之后/预检场景绑定")]
    public static void Preflight()
    {
        PreflightScene(TestScene, out string testReason);
        PreflightScene(FacilityScene, out string facilityReason);
        Debug.Log("AFTER_THUNDER_PREFLIGHT test=" + (testReason.Length == 0 ? "OK" : testReason) + " facility=" + (facilityReason.Length == 0 ? "OK" : facilityReason));
        if (testReason.Length > 0) throw new InvalidOperationException("Test preflight failed: " + testReason);
    }

    public static string PreflightScene(string path, out string reason)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var bindings = scene.GetRootGameObjects().Select(r => r.GetComponentInChildren<AfterThunderBindings>(true)).FirstOrDefault(b => b);
        if (!bindings) { reason = "AfterThunderBindings missing"; return reason; }
        reason = bindings.Validate();
        if (reason.Length > 0) return reason;
        if (bindings.gateAnchor.GetComponentInParent<MapForgeObjectProperties>()?.objectId != "door-head-0")
            return "gateAnchor is not door-head-0";
        if (bindings.middleSpawnAnchor.name != "enemy-spawn-middle") return "middleSpawnAnchor is not enemy-spawn-middle";
        if (bindings.wallFarAnchor.GetComponentInParent<MapForgeObjectProperties>()?.objectId != "front-wall-2")
            return "wallFarAnchor is not front-wall-2";
        if (bindings.wallNearAnchor.GetComponentInParent<MapForgeObjectProperties>()?.objectId != "front-wall-1")
            return "wallNearAnchor is not front-wall-1";
        if (!bindings.director.playOnAwake) return "director Play On Awake must stay off";
        return string.Empty;
    }

    static AfterThunderBindings Bind(Scene scene, AfterThunderDefinition def, AfterThunderBindings.VersionChoice choice)
    {
        var roots = scene.GetRootGameObjects();
        var props = UnityEngine.Object.FindObjectsByType<MapForgeObjectProperties>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Transform Find(string id) => props.FirstOrDefault(p => p.objectId == id)?.transform;
        Transform gate = Find("door-head-0");
        Transform spawn = Find("enemy-spawn-middle");
        Transform wallFar = Find("front-wall-2");
        Transform wallNear = Find("front-wall-1");
        if (!gate || !spawn || !wallFar || !wallNear)
            throw new MissingReferenceException("Required anchor missing: gate=" + (gate != null) + " spawn=" + (spawn != null) + " far=" + (wallFar != null) + " near=" + (wallNear != null));
        var directorGo = roots.FirstOrDefault(r => r.name == DirectorName);
        if (!directorGo)
        {
            directorGo = new GameObject(DirectorName);
            SceneManager.MoveGameObjectToScene(directorGo, scene);
        }
        var director = directorGo.GetComponent<PlayableDirector>(); if (!director) director = directorGo.AddComponent<PlayableDirector>();
        director.playOnAwake = false;
        director.playableAsset = def.timeline;
        director.extrapolationMode = DirectorWrapMode.None;
        director.timeUpdateMode = DirectorUpdateMode.GameTime;
        var bindings = directorGo.GetComponent<AfterThunderBindings>(); if (!bindings) bindings = directorGo.AddComponent<AfterThunderBindings>();
        bindings.selectedVersion = choice;
        bindings.definition = def;
        bindings.director = director;
        bindings.gateAnchor = gate;
        bindings.middleSpawnAnchor = spawn;
        bindings.wallFarAnchor = wallFar;
        bindings.wallNearAnchor = wallNear;
        var eye = Camera.main ? Camera.main.transform : null;
        if (!eye) eye = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Select(c => c.transform).FirstOrDefault();
        bindings.playerEye = eye;
        EditorUtility.SetDirty(bindings);
        EditorUtility.SetDirty(director);
        return bindings;
    }
}









