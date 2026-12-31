using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>重建 EM-07 敌人预制体。模型朝 +Z，原点在履带接地面中心。</summary>
public static class EmpCrawlerAuthoring
{
    const string Folder = "Assets/Models/EmpCrawler/";
    const string Model = Folder + "EmpCrawler.fbx";
    const string Controller = Folder + "EmpCrawler.controller";
    public const string PrefabPath = "Assets/Resources/EmpCrawler.prefab";

    public static void BuildAndIntegrate()
    {
        Build();
        DoubleLayerFacilityAuthoring.UpdateFacilityEmpCrawlerWave();
    }

    [MenuItem("Tools/塔防/重建 EM-07 定向 EMP 履带车")]
    public static void Build()
    {
        var material = MakeMaterial();
        var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        importer.importLights = false;
        importer.importCameras = false;
        importer.importBlendShapes = false;
        importer.animationCompression = ModelImporterAnimationCompression.Off;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), material.name), material);
        // 分段保留循环首尾的同姿态采样。发射为单次动作。
        ModelImporterClipAnimation Slice(string name, int first, int last, bool loop)
        {
            var clip = importer.defaultClipAnimations.Single();
            clip.name = name;
            clip.firstFrame = first;
            clip.lastFrame = last;
            clip.loopTime = loop;
            clip.lockRootRotation = clip.lockRootHeightY = clip.lockRootPositionXZ = true;
            return clip;
        }
        importer.clipAnimations = new[]
        {
            Slice("Idle", 0, 120, true), Slice("Drive", 121, 301, true), Slice("EMP", 302, 398, false)
        };
        importer.SaveAndReimport();

        var controller = MakeController();
        var root = new GameObject(MonsterSpeciesCatalog.EmpCrawlerPrefabName);
        try
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
            model.transform.SetParent(root.transform, false);
            var animator = model.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = controller;
            var socket = model.GetComponentsInChildren<Transform>().Single(t => t.name == "EmitterSocket");
            if (socket.position.z < 0f)
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial = material;
            // 让离开发射面的脉冲环也参与剔除范围计算。
            var bounds = skin.localBounds;
            var reference = skin.rootBone ? skin.rootBone : skin.transform;
            foreach (float x in new[] { -2f, 2f })
                foreach (float y in new[] { 1f, 5.5f })
                    bounds.Encapsulate(reference.InverseTransformPoint(new Vector3(x, y, 7f)));
            skin.localBounds = bounds;
            AttachCombat(root, animator, socket);
            if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                throw new InvalidOperationException(PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        Validate();
    }

    static void AttachCombat(GameObject root, Animator animator, Transform socket)
    {
        var species = MonsterSpeciesCatalog.EmpCrawler;
        var body = root.AddComponent<BoxCollider>();
        body.center = new Vector3(0f, 1.45f, 0f);
        body.size = new Vector3(2.9f, 2.9f, 5.7f);

        var health = new SerializedObject(root.AddComponent<EnemyHealth>());
        health.FindProperty("maxHealth").floatValue = species.MaxHealth;
        health.FindProperty("hitEffectType").enumValueIndex = (int)EnemyHitEffectType.ElectricSparks;
        health.ApplyModifiedPropertiesWithoutUndo();

        var follower = root.AddComponent<MonsterPathFollower>();
        follower.MoveSpeed = species.MoveSpeed;
        var combat = new SerializedObject(root.AddComponent<EmpCrawlerCombat>());
        combat.FindProperty("animator").objectReferenceValue = animator;
        combat.FindProperty("emitter").objectReferenceValue = socket;
        combat.FindProperty("fieldMaterial").objectReferenceValue = MakeEmpMaterial("EMP_Field", true,
            new Color(0.04f, 0.36f, 1f, 0.32f));
        combat.FindProperty("disabledTrapMaterial").objectReferenceValue = MakeEmpMaterial("EMP_DisabledTrap", false,
            new Color(1f, 0.035f, 0.015f, 1f));
        combat.ApplyModifiedPropertiesWithoutUndo();
    }

    static Material MakeEmpMaterial(string name, bool field, Color color)
    {
        string path = Folder + name + ".mat";
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "EmpVisual.shader");
        if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("EMP visual shader");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_EmpColor", color);
        material.SetFloat("_Field", field ? 1f : 0f);
        material.SetFloat("_SrcBlend", (float)(field ? BlendMode.SrcAlpha : BlendMode.One));
        material.SetFloat("_DstBlend", (float)(field ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        material.SetFloat("_ZWrite", field ? 0f : 1f);
        material.SetFloat("_Cull", (float)(field ? CullMode.Off : CullMode.Back));
        material.renderQueue = (int)(field ? RenderQueue.Transparent : RenderQueue.Geometry);
        material.SetOverrideTag("RenderType", field ? "Transparent" : "Opaque");
        EditorUtility.SetDirty(material);
        return material;
    }

    static Material MakeMaterial()
    {
        const string path = Folder + "EM07_Ceramic.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        Texture2D Map(string name)
        {
            var file = Folder + "EM07_" + name + ".png";
            var settings = (TextureImporter)AssetImporter.GetAtPath(file);
            settings.sRGBTexture = name != "Surface";
            settings.mipmapEnabled = true;
            settings.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(file);
        }
        mat.SetTexture("_BaseMap", Map("Paint"));
        mat.SetTexture("_MetallicGlossMap", Map("Surface"));
        mat.SetTexture("_EmissionMap", Map("Glow"));
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.EnableKeyword("_EMISSION");
        mat.SetFloat("_Smoothness", 1f);
        mat.SetColor("_EmissionColor", Color.white * 3.1f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static AnimatorController MakeController()
    {
        var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        if (!controller)
            controller = AnimatorController.CreateAnimatorControllerAtPath(Controller);
        var graph = controller.layers[0].stateMachine;
        foreach (var entry in graph.states) graph.RemoveState(entry.state);
        controller.parameters = Array.Empty<AnimatorControllerParameter>();
        controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
        AnimatorState State(string name, int x, int y)
        {
            var state = graph.AddState(name, new Vector3(x, y, 0));
            state.motion = clips[name];
            return state;
        }
        var idle = State("Idle", 300, 80);
        var drive = State("Drive", 300, 230);
        var fire = State("EMP", 600, 150);
        graph.defaultState = idle;
        // 履带板沿闭合轨迹移动，跨动作插值会让它们穿过轮轴。
        void Connect(AnimatorState from, AnimatorState to, string parameter, bool value)
        {
            var transition = from.AddTransition(to);
            transition.duration = 0f;
            transition.hasExitTime = from == fire;
            transition.exitTime = 1f;
            transition.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
        }
        Connect(idle, fire, "Fire", true);
        Connect(drive, fire, "Fire", true);
        Connect(idle, drive, "Moving", true);
        Connect(drive, idle, "Moving", false);
        Connect(fire, drive, "Moving", true);
        Connect(fire, idle, "Moving", false);
        EditorUtility.SetDirty(controller);
        return controller;
    }

    public static void Validate()
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        var mesh = new Mesh();
        try
        {
            var animator = root.GetComponentInChildren<Animator>();
            var combat = new SerializedObject(root.GetComponent<EmpCrawlerCombat>());
            if (combat.FindProperty("animator").objectReferenceValue != animator ||
                !combat.FindProperty("emitter").objectReferenceValue ||
                !combat.FindProperty("fieldMaterial").objectReferenceValue ||
                !combat.FindProperty("disabledTrapMaterial").objectReferenceValue ||
                !root.GetComponent<BoxCollider>() || root.GetComponent<GroundEnemyCombat>() ||
                !Mathf.Approximately(root.GetComponent<EnemyHealth>().MaxHealth, MonsterSpeciesCatalog.EmpCrawler.MaxHealth) ||
                !Mathf.Approximately(root.GetComponent<MonsterPathFollower>().MoveSpeed, MonsterSpeciesCatalog.EmpCrawler.MoveSpeed))
                throw new InvalidOperationException("EM07 战斗组件或初始配置异常");
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = animator.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(c => c.name);
            void Pose(string name, float time) => clips[name].SampleAnimation(animator.gameObject, time);
            Bounds Measure()
            {
                skin.BakeMesh(mesh);
                var vertices = mesh.vertices;
                var matrix = skin.localToWorldMatrix;
                var result = new Bounds(matrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                foreach (var v in vertices) result.Encapsulate(matrix.MultiplyPoint3x4(v));
                return result;
            }
            Pose("Idle", 0);
            var body = Measure();
            var socket = bones["EmitterSocket"];
            Debug.Log($"EM07 size={body.size:F3} minY={body.min.y:F4} socket={socket.position:F3}");
            if (Mathf.Abs(body.size.z - 6) > .07f || Mathf.Abs(body.size.x - 3) > .06f ||
                Mathf.Abs(body.min.y) > .02f || socket.position.z < 1.5f || !animator.avatar.isValid)
                throw new InvalidOperationException("EM07 车体尺寸、地面原点、发射朝向或骨架异常");
            var tip = socket.position;
            var tread = bones["Belt_00"];
            var rest = tread.position;
            Pose("Idle", 1);
            if (Mathf.Abs(socket.position.x - tip.x) < .5f) throw new InvalidOperationException("方位轴未扫描");
            Pose("Drive", 1);
            if (Mathf.Abs(tread.position.z - rest.z) < 1.9f) throw new InvalidOperationException("履带未前进");
            for (int frame = 1; frame < 180; frame += 12)
            {
                Pose("Drive", frame / 30f);
                var moving = Measure();
                if (Mathf.Abs(moving.min.y) > .02f || Mathf.Abs(moving.size.z - 6) > .07f)
                    throw new InvalidOperationException($"履带接地异常，帧 {frame}，最低点 {moving.min.y:F4}，车长 {moving.size.z:F4}");
            }
            Pose("Drive", 6);
            if (Vector3.Distance(tread.position, rest) > .02f) throw new InvalidOperationException("履带循环未闭合");
            Pose("EMP", 0);
            var sector = bones["Sector_00"];
            var folded = sector.localPosition;
            Pose("EMP", 53f / 30f);
            var wave = bones["ShockFront"];
            Debug.Log($"EM07 wave={wave.position:F3} scale={wave.localScale:F3} sector={sector.localPosition:F3}");
            if (wave.position.z < 3.4f || wave.localScale.x < .85f || Vector3.Distance(folded, sector.localPosition) < .1f)
                throw new InvalidOperationException("阵列展开或脉冲方向异常");
            Pose("EMP", 3.2f);
            if (wave.localScale.x > .002f || Vector3.Distance(folded, sector.localPosition) > .01f)
                throw new InvalidOperationException("阵列未复位");
            Debug.Log("EM07_PREFAB_PASS");
        }
        finally
        {
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(root);
        }
    }
}

