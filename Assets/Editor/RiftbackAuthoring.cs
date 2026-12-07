using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class RiftbackAuthoring
{
    private const string ModelFolder = "Assets/Models/BioSiegeBeast/";
    private const string ModelPath = ModelFolder + "Riftback.fbx";
    private const string ControllerPath = ModelFolder + "Riftback.controller";
    public const string PrefabPath = "Assets/Resources/Riftback.prefab";
    private const float AttackWindup = 0.75f;

    [MenuItem("Tools/Tower Defense/Riftback/Build Prefab")]
    public static void Build()
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null)
            throw new InvalidOperationException($"Missing Riftback model at {ModelPath}.");

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().ToArray();
        AnimationClip walk = FindClip(clips, "Walk");
        AnimationClip hornRam = FindClip(clips, "HornRam");
        AnimationClip fangBite = FindClip(clips, "FangBite");
        AnimatorController controller = BuildController(walk, hornRam, fangBite);
        var root = new GameObject(MonsterSpeciesCatalog.RiftbackPrefabName);
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = "Riftback_Visual";
            Transform[] bones = visual.GetComponentsInChildren<Transform>();
            Transform head = bones.Single(bone => bone.name == "Head");
            Transform body = bones.Single(bone => bone.name == "Body");
            if (head.position.z < body.position.z)
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            SkinnedMeshRenderer[] meshes = visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds hull = meshes.Single(renderer => renderer.name == "Hide").bounds;
            hull.Encapsulate(meshes.Single(renderer => renderer.name == "Crown and skull").bounds);
            hull.SetMinMax(new Vector3(hull.min.x, 0f, hull.min.z), hull.max);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = hull.center;
            collider.size = hull.size;

            Animator animator = visual.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            root.AddComponent<EnemyHealth>().SetResistancePercent(DamageType.Fire, -30f);
            var combat = new SerializedObject(root.AddComponent<GroundEnemyCombat>());
            // TODO(确认): 攻击伤害和索敌距离沿用机械蜘蛛，触及距离及节奏按裂脊角兽的模型和动作设定。
            combat.FindProperty("playerDetectionDistance").floatValue = 10f;
            combat.FindProperty("playerDisengageDistance").floatValue = 14f;
            combat.FindProperty("trapDetectionDistance").floatValue = 8f;
            combat.FindProperty("attackRange").floatValue = 4f;
            combat.FindProperty("attackDamage").floatValue = 24f;
            combat.FindProperty("attackInterval").floatValue = 1.75f;
            combat.FindProperty("attackWindup").floatValue = AttackWindup;
            combat.ApplyModifiedPropertiesWithoutUndo();

            var animation = new SerializedObject(root.AddComponent<RiftbackAnimation>());
            animation.FindProperty("animator").objectReferenceValue = animator;
            animation.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                throw new InvalidOperationException($"Could not save {PrefabPath}.");
            Debug.Log($"RIFTBACK_PREFAB_BUILT bounds={hull} headZ={head.position.z:F2} bodyZ={body.position.z:F2}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
    }

    private static AnimationClip FindClip(AnimationClip[] clips, string name)
    {
        return clips.SingleOrDefault(clip => clip.name == name)
            ?? throw new InvalidOperationException($"Missing Riftback animation {name}.");
    }

    private static AnimatorController BuildController(AnimationClip walk, AnimationClip hornRam, AnimationClip fangBite)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        machine.defaultState = SetState(machine, "Idle", walk, 0f, new Vector3(240, 30));
        SetState(machine, "Walk", walk, 1f, new Vector3(240, 100));
        // Frame 25 of HornRam and frame 20 of FangBite both land at the 0.75 s melee windup.
        SetState(machine, "HornRam", hornRam, 25f / hornRam.frameRate / AttackWindup, new Vector3(240, 170));
        SetState(machine, "FangBite", fangBite, 20f / fangBite.frameRate / AttackWindup, new Vector3(240, 240));
        return controller;
    }

    private static AnimatorState SetState(AnimatorStateMachine machine, string name, AnimationClip clip,
        float speed, Vector3 position)
    {
        AnimatorState state = machine.states.FirstOrDefault(child => child.state.name == name).state
            ?? machine.AddState(name, position);
        state.motion = clip;
        state.speed = speed;
        EditorUtility.SetDirty(state);
        return state;
    }
}
