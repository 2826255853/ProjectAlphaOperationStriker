using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class RiftbackAuthoring
{
    private const string ModelFolder = "Assets/Models/BioSiegeBeast/";
    private const string CrimsonFolder = "Assets/Models/CrimsonRiftback/";
    public const string PrefabPath = "Assets/Resources/Riftback.prefab";
    public const string CrimsonPrefabPath = "Assets/Resources/CrimsonRiftback.prefab";
    private const float AttackWindup = 0.75f;

    [MenuItem("Tools/Tower Defense/Riftback/Build Prefab")]
    public static void Build()
    {
        BuildPrefab(ModelFolder, PrefabPath, MonsterSpeciesCatalog.RiftbackPrefabName, 1f, null);
    }

    [MenuItem("Tools/Tower Defense/Riftback/Build Crimson Riftback")]
    public static void BuildCrimson()
    {
        // The 5 m FBX bakes this scale into the mesh, skeleton and walk stride.
        BuildPrefab(CrimsonFolder, CrimsonPrefabPath, MonsterSpeciesCatalog.CrimsonRiftbackPrefabName,
            1.375f, MonsterSpeciesCatalog.CrimsonRiftback);
    }

    private static void BuildPrefab(string folder, string prefabPath, string name, float size, MonsterSpecies species)
    {
        string modelPath = folder + name + ".fbx";
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
            throw new InvalidOperationException($"Missing Riftback model at {modelPath}.");

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().ToArray();
        AnimationClip walk = FindClip(clips, "Walk");
        AnimationClip hornRam = FindClip(clips, "HornRam");
        AnimationClip fangBite = FindClip(clips, "FangBite");
        AnimatorController controller = BuildController(folder + name + ".controller", walk, hornRam, fangBite, size);
        if (prefabPath == CrimsonPrefabPath)
        {
            var slam = AssetDatabase.LoadAssetAtPath<AnimationClip>(CrimsonFolder + "GroundSlam.fbx");
            if (!slam || slam.isLooping)
                throw new InvalidOperationException("Expected the non-looping Crimson Riftback ground slam.");
            SetState(controller.layers[0].stateMachine, "GroundSlam", slam, 1f, new Vector3(240, 310));
        }
        var root = new GameObject(name);
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            visual.name = name + "_Visual";
            Transform[] bones = visual.GetComponentsInChildren<Transform>();
            Transform head = bones.Single(bone => bone.name == "Head");
            Transform body = bones.Single(bone => bone.name == "Body");
            if (head.position.z < body.position.z)
                visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            SkinnedMeshRenderer[] meshes = visual.GetComponentsInChildren<SkinnedMeshRenderer>();
            Bounds hull = meshes.Single(renderer => renderer.name == "Hide").bounds;
            hull.Encapsulate(meshes.Single(renderer => renderer.name == "Crown and skull").bounds);
            if (species != null)
                hull.Encapsulate(meshes.Single(renderer => renderer.name == "Mantle").bounds);
            hull.SetMinMax(new Vector3(hull.min.x, 0f, hull.min.z), hull.max);
            var collider = root.AddComponent<BoxCollider>();
            collider.center = hull.center;
            collider.size = hull.size;

            Animator animator = visual.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var health = root.AddComponent<EnemyHealth>();
            var combat = new SerializedObject(root.AddComponent<GroundEnemyCombat>());
            if (species == null)
            {
                health.SetResistancePercent(DamageType.Fire, -30f);
            }
            else
            {
                var stats = new SerializedObject(health);
                stats.FindProperty("maxHealth").floatValue = species.MaxHealth;
                stats.ApplyModifiedPropertiesWithoutUndo();
                foreach (var type in DamageTypeCatalog.All)
                    health.SetResistancePercent(type, species.GetResistancePercent(type));
                root.GetComponent<MonsterPathFollower>().MoveSpeed = species.MoveSpeed;
            }
            // TODO(确认): 攻击伤害和索敌距离沿用机械蜘蛛，触及距离及节奏按裂脊角兽的模型和动作设定。
            combat.FindProperty("playerDetectionDistance").floatValue = 10f;
            combat.FindProperty("playerDisengageDistance").floatValue = 14f;
            combat.FindProperty("trapDetectionDistance").floatValue = 8f;
            combat.FindProperty("attackRange").floatValue = 4f * size;
            combat.FindProperty("attackDamage").floatValue = species?.AttackDamage ?? 24f;
            combat.FindProperty("attackInterval").floatValue = species?.AttackInterval ?? 1.75f;
            combat.FindProperty("attackWindup").floatValue = AttackWindup;
            combat.ApplyModifiedPropertiesWithoutUndo();

            var animation = new SerializedObject(root.AddComponent<RiftbackAnimation>());
            animation.FindProperty("animator").objectReferenceValue = animator;
            if (prefabPath == CrimsonPrefabPath)
                animation.FindProperty("slamRoot").objectReferenceValue = bones.Single(bone => bone.name == "MotionRoot");
            animation.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null)
                throw new InvalidOperationException($"Could not save {prefabPath}.");
            Debug.Log($"RIFTBACK_PREFAB_BUILT {name} bounds={hull} headZ={head.position.z:F2} bodyZ={body.position.z:F2}");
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

    private static AnimatorController BuildController(string path, AnimationClip walk, AnimationClip hornRam,
        AnimationClip fangBite, float size)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
            ?? AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        machine.defaultState = SetState(machine, "Idle", walk, 0f, new Vector3(240, 30));
        SetState(machine, "Walk", walk, 1f / size, new Vector3(240, 100));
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
