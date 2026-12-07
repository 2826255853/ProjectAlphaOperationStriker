using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 飓风无人机：导入设置 / URP 材质 / 动画控制器 / 预制体 的生成入口。
///
/// 模型与动画由桌面素材目录的 Blender 脚本产出：
///   C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\cannon-pass\build_cannon.py
/// 该脚本重新导出后，本工具可重复运行（幂等）：材质按名字补齐、导入设置按名字回填、
/// 预制体整体重建。手工改预制体会在下次重建时丢失，要改请改这里。
///
/// 菜单：Tools/塔防/生成飓风无人机预制体
/// 批处理：HurricaneDroneAuthoring.CreateAll
/// </summary>
public static class HurricaneDroneAuthoring
{
    public const string ModelPath = "Assets/Models/HurricaneDrone/HurricaneDrone.fbx";
    public const string MaterialDir = "Assets/Models/HurricaneDrone/Materials";
    public const string AnimDir = "Assets/Animations/HurricaneDrone";
    public const string ControllerPath = AnimDir + "/HurricaneDrone.controller";
    /// <summary>纯表现预制体（菜单预览、装饰用）。</summary>
    public const string PrefabPath = "Assets/Prefabs/HurricaneDrone.prefab";
    /// <summary>
    /// 可接入出怪口的飞行怪物预制体：表现预制体 + EnemyHealth / MonsterPathFollower(飞行) / HurricaneDroneEnemy。
    /// 放在 Resources 下，作为所有飞行出怪口的默认怪物。
    /// </summary>
    public const string EnemyPrefabPath = "Assets/Resources/" + EnemyPrefabResourceName + ".prefab";
    /// <summary>Resources.Load 用的资源名。</summary>
    public const string EnemyPrefabResourceName = EnemySpawnPoint.DefaultFlyingEnemyResourceName;

    // 飞行怪物默认参数（与空中出怪口的飞行分支一致：不走 MonsterPathGrid）
    public const float EnemyMaxHealth = 200f;
    public const float EnemyMoveSpeed = 3.4f;
    public const float EnemyFlightHeight = 10f;

    public const string MuzzleObjectName = "Muzzle";

    // 循环播放的空中位移类动画；攻击是单次播放。
    static readonly string[] LoopClips = { "HD_Hover", "HD_FlyForward", "HD_BankTurn" };
    static readonly string[] AllClips = { "HD_Hover", "HD_FlyForward", "HD_BankTurn", "HD_Attack" };

    // 攻击动画里 6 次开火的帧号（30 fps）。这里的值必须与 Blender 脚本 FIRE_FRAMES 一致。
    static readonly int[] FireFrames = { 22, 26, 30, 46, 50, 54 };
    const int AttackLastFrame = 89;

    struct MatDef
    {
        public string Name;
        public Color BaseColor;
        public float Metallic;
        public float Smoothness;
        public Color Emission;
        public float EmissionIntensity;

        public MatDef(string name, Color baseColor, float metallic, float smoothness,
                      Color emission = default, float emissionIntensity = 0f)
        {
            Name = name;
            BaseColor = baseColor;
            Metallic = metallic;
            Smoothness = smoothness;
            Emission = emission;
            EmissionIntensity = emissionIntensity;
        }
    }

    static readonly MatDef[] Materials =
    {
        new MatDef("M_HD_WhiteShell", new Color(0.68f, 0.72f, 0.73f), 0.24f, 0.46f),
        new MatDef("M_HD_DarkMetal", new Color(0.075f, 0.082f, 0.095f), 0.85f, 0.55f),
        new MatDef("M_HD_BlackCarbon", new Color(0.025f, 0.028f, 0.035f), 0.30f, 0.58f),
        new MatDef("M_HD_Steel", new Color(0.46f, 0.48f, 0.51f), 0.90f, 0.72f),
        new MatDef("M_HD_OrdnanceBrass", new Color(0.62f, 0.44f, 0.14f), 0.85f, 0.58f),
        new MatDef("M_HD_CoreGlow", new Color(0.10f, 0.38f, 1.0f), 0.0f, 0.55f,
                   new Color(0.10f, 0.52f, 0.88f), 2.0f),
        new MatDef("M_HD_LensGlass", new Color(0.02f, 0.05f, 0.18f), 0.30f, 0.92f),
        new MatDef("M_HD_MidGrey", new Color(0.34f, 0.35f, 0.37f), 0.55f, 0.60f),
        new MatDef("M_HD_AmberPaint", new Color(0.88f, 0.42f, 0.12f), 0.18f, 0.48f),
    };

    [MenuItem("Tools/塔防/生成飓风无人机预制体")]
    public static void CreateAllFromMenu()
    {
        CreateAll();
    }

    /// <summary>批处理入口：材质 + 导入设置 + 控制器 + 预制体。</summary>
    public static void CreateAll()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
        {
            // 改过 FBX 后先刷新一次，保证能取到资源
            AssetDatabase.Refresh();
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath) == null)
        {
            Debug.LogError($"[HurricaneDrone] 找不到模型：{ModelPath}");
            return;
        }

        var materials = EnsureMaterials();
        ConfigureImporter(materials);
        var clips = LoadClips();
        if (clips.Count == 0)
        {
            Debug.LogError("[HurricaneDrone] 没有解析到 HD_* 动画片段，请检查 FBX 的 NLA 轨道名。");
            return;
        }

        var controller = BuildController(clips);
        var gunEffects = HurricaneDroneGunEffectsAuthoring.Build();
        BuildPrefab(controller, gunEffects);
        BuildEnemyPrefab(controller, gunEffects);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[HurricaneDrone] 完成：材质 {materials.Count} 个，动画 {clips.Count} 段，表现预制体 {PrefabPath}，飞行怪物预制体 {EnemyPrefabPath}");
    }

    // ---------------------------------------------------------------- 材质
    static List<Material> EnsureMaterials()
    {
        Directory.CreateDirectory(MaterialDir);
        var list = new List<Material>();
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        foreach (var def in Materials)
        {
            string path = $"{MaterialDir}/{def.Name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.name = def.Name;
            mat.SetColor("_BaseColor", def.BaseColor);
            mat.SetColor("_Color", def.BaseColor);
            mat.SetFloat("_Metallic", def.Metallic);
            mat.SetFloat("_Smoothness", def.Smoothness);
            mat.SetFloat("_Glossiness", def.Smoothness);
            if (def.Name == "M_HD_WhiteShell")
            {
                var paint = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/HurricaneDrone/HD_PanelCoat.png");
                if (paint == null) throw new FileNotFoundException("缺少 HurricaneDrone 外壳涂装贴图");
                mat.SetTexture("_BaseMap", paint);
                const string normalPath = "Assets/Models/HurricaneDrone/HD_PanelNormal.png";
                var normalImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
                if (normalImporter == null) throw new FileNotFoundException("缺少 HurricaneDrone 外壳法线贴图");
                if (normalImporter.textureType != TextureImporterType.NormalMap)
                {
                    normalImporter.textureType = TextureImporterType.NormalMap;
                    normalImporter.SaveAndReimport();
                }
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                mat.SetFloat("_BumpScale", 0.65f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (def.EmissionIntensity > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", def.Emission * def.EmissionIntensity);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            list.Add(mat);
        }
        return list;
    }

    // ------------------------------------------------------------ 导入设置
    static void ConfigureImporter(List<Material> materials)
    {
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogWarning("[HurricaneDrone] 取不到 ModelImporter，跳过导入设置。");
            return;
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;
        importer.importBlendShapes = false;
        importer.importCameras = false;
        importer.importLights = false;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.isReadable = false;
        importer.optimizeMeshPolygons = true;
        importer.optimizeMeshVertices = true;

        // 材质名 -> 工程内 .mat 的重映射（FBX 里带的是 Blender 内置材质）
        var byName = new Dictionary<string, Material>();
        foreach (var m in materials)
        {
            byName[m.name] = m;
        }
        foreach (var pair in byName)
        {
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), pair.Key), pair.Value);
        }

        // 片段循环设置 + 开火动画事件
        var clipSettings = importer.clipAnimations;
        if (clipSettings == null || clipSettings.Length == 0)
        {
            clipSettings = importer.defaultClipAnimations;
        }
        for (int i = 0; i < clipSettings.Length; i++)
        {
            var c = clipSettings[i];
            bool loop = IsLoopClip(c.name);
            c.loopTime = loop;
            c.wrapMode = loop ? WrapMode.Loop : WrapMode.Clamp;
            // 显式裁到设计好的帧区间：Blender 的 NLA 烘焙偶尔会给出多余尾巴
            // （HD_Attack 实测导成过 5.34s，正确值是 90 帧 = 2.97s），这里按名字兜底。
            c.firstFrame = 0;
            c.lastFrame = LastFrameFor(c.name);
            c.events = c.name != null && c.name.Contains("Attack") ? BuildFireEvents() : new AnimationEvent[0];
            clipSettings[i] = c;
        }
        importer.clipAnimations = clipSettings;

        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    /// <summary>每段动画应当在 FBX 里裁到的最后帧（30 fps，含首帧）。</summary>
    static int LastFrameFor(string clipName)
    {
        if (string.IsNullOrEmpty(clipName))
        {
            return 0;
        }
        if (clipName.Contains("HD_Attack")) return AttackLastFrame;
        if (clipName.Contains("HD_Hover")) return 59;       // 60 帧 = 1.97 s
        if (clipName.Contains("HD_FlyForward")) return 39;  // 40 帧 = 1.30 s
        if (clipName.Contains("HD_BankTurn")) return 47;    // 48 帧 = 1.57 s
        return 0;
    }

    static bool IsLoopClip(string clipName)    {
        if (string.IsNullOrEmpty(clipName))
        {
            return false;
        }
        foreach (var name in LoopClips)
        {
            if (clipName.Contains(name))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 开火时机做成动画事件（函数名 OnGunFire），由 HurricaneDroneUnit 接收。
    /// 导入的 FBX 片段不能直接 AnimationUtility.SetAnimationEvents，所以事件写在导入设置里。
    /// </summary>
    static AnimationEvent[] BuildFireEvents()
    {
        var events = new AnimationEvent[FireFrames.Length];
        for (int i = 0; i < FireFrames.Length; i++)
        {
            events[i] = new AnimationEvent
            {
                functionName = HurricaneDroneUnit.GunFireEventName,
                // ModelImporter consumes normalized clip time. Blender frames start at 1.
                time = (FireFrames[i] - 1f) / AttackLastFrame,
                messageOptions = SendMessageOptions.DontRequireReceiver
            };
        }
        return events;
    }

    // ------------------------------------------------------------ 动画片段
    static List<AnimationClip> LoadClips()
    {
        var found = new List<AnimationClip>();
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(ModelPath))
        {
            var clip = asset as AnimationClip;
            if (clip == null || clip.name.StartsWith("__preview__"))
            {
                continue;
            }
            found.Add(clip);
        }
        // 按固定顺序排列，方便控制器状态命名
        found.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return found;
    }

    static AnimationClip FindClip(List<AnimationClip> clips, string key)
    {
        foreach (var clip in clips)
        {
            if (clip.name.Contains(key))
            {
                return clip;
            }
        }
        return null;
    }

    // ------------------------------------------------------- 动画控制器
    static AnimatorController BuildController(List<AnimationClip> clips)
    {
        Directory.CreateDirectory(AnimDir);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var machine = controller.layers[0].stateMachine;

        var entries = new (string key, string state, float speed)[]
        {
            ("HD_Hover", HurricaneDroneUnit.StateHover, 1f),
            ("HD_FlyForward", HurricaneDroneUnit.StateFlyForward, 1f),
            ("HD_BankTurn", HurricaneDroneUnit.StateBankTurn, 1f),
            ("HD_Attack", HurricaneDroneUnit.StateAttack, 1f),
        };

        AnimatorState defaultState = null;
        foreach (var entry in entries)
        {
            var clip = FindClip(clips, entry.key);
            if (clip == null)
            {
                Debug.LogWarning($"[HurricaneDrone] 缺少动画片段 {entry.key}");
                continue;
            }
            var state = System.Array.Find(machine.states, child => child.state.name == entry.state).state
                ?? machine.AddState(entry.state);
            state.motion = clip;
            state.speed = entry.speed;
            state.writeDefaultValues = true;
            if (defaultState == null)
            {
                defaultState = state;
            }
        }
        if (defaultState != null)
        {
            machine.defaultState = defaultState;
        }
        return controller;
    }

    // ------------------------------------------------------------ 预制体
    /// <summary>从 FBX 建一个装配好 Animator / Muzzle / HurricaneDroneUnit 的实例（未存成资产）。</summary>
    static GameObject CreateDroneInstance(AnimatorController controller, HurricaneDroneGunEffects gunEffects)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        instance.name = "HurricaneDrone";
        instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        instance.transform.localScale = Vector3.one;

        var animator = instance.GetComponent<Animator>();
        if (animator == null)
        {
            animator = instance.AddComponent<Animator>();
        }
        animator.runtimeAnimatorController = controller;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var pitch = FindDeep(instance.transform, "Gun_Pitch");
        var tip = FindDeep(instance.transform, "BoreTip");
        var outlet = FindDeep(instance.transform, "CaseOutlet");
        if (pitch == null || tip == null || outlet == null || !tip.IsChildOf(pitch) || outlet.parent != pitch)
            throw new InvalidDataException("HurricaneDrone 缺少机炮骨骼、炮口或抛壳口标记");
        var muzzle = new GameObject(MuzzleObjectName).transform;
        muzzle.SetParent(tip, false);
        muzzle.rotation = Quaternion.LookRotation(tip.position - pitch.position, instance.transform.up);
        var ejectionPort = new GameObject("Ejection Port").transform;
        ejectionPort.SetParent(outlet, false);
        Vector3 right = instance.transform.right;
        Vector3 outward = Mathf.Sign(Vector3.Dot(outlet.position - pitch.position, right)) * right;
        ejectionPort.rotation = Quaternion.LookRotation(outward - muzzle.forward * 0.42f -
            instance.transform.up * 0.14f, instance.transform.up);

        var unit = instance.GetComponent<HurricaneDroneUnit>();
        if (unit == null)
        {
            unit = instance.AddComponent<HurricaneDroneUnit>();
        }
        unit.animator = animator;
        unit.muzzle = muzzle;
        var rig = new SerializedObject(unit);
        rig.FindProperty("gunYaw").objectReferenceValue = pitch.parent;
        rig.FindProperty("gunPitch").objectReferenceValue = pitch;
        rig.FindProperty("ejectionPort").objectReferenceValue = ejectionPort;
        rig.FindProperty("gunEffectsPrefab").objectReferenceValue = gunEffects;
        rig.ApplyModifiedPropertiesWithoutUndo();
        return instance;
    }

    static GameObject BuildPrefab(AnimatorController controller, HurricaneDroneGunEffects gunEffects)
    {
        Directory.CreateDirectory("Assets/Prefabs");
        var instance = CreateDroneInstance(controller, gunEffects);
        PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
        Object.DestroyImmediate(instance);
        return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    /// <summary>
    /// 生成可接入出怪口的飞行怪物预制体。
    /// 组件组合：HurricaneDroneUnit（动画）+ EnemyHealth（血量）+ MonsterPathFollower（飞行分支）
    /// + HurricaneDroneEnemy（索敌/机炮/动画驱动）。
    /// **不加 GroundEnemyCombat**：近战追击依赖地面网格可达性，飞行怪必须缺席（见 FlyingSpawnPointTests）。
    /// </summary>
    static GameObject BuildEnemyPrefab(AnimatorController controller, HurricaneDroneGunEffects gunEffects)
    {
        Directory.CreateDirectory("Assets/Resources");
        var instance = CreateDroneInstance(controller, gunEffects);
        instance.name = EnemyPrefabResourceName;

        var health = instance.GetComponent<EnemyHealth>() ?? instance.AddComponent<EnemyHealth>();
        var follower = instance.GetComponent<MonsterPathFollower>() ?? instance.AddComponent<MonsterPathFollower>();
        var enemy = instance.GetComponent<HurricaneDroneEnemy>() ?? instance.AddComponent<HurricaneDroneEnemy>();

        // 血量：EnemyHealth 的 maxHealth 是私有序列化字段
        var healthSo = new SerializedObject(health);
        healthSo.FindProperty("maxHealth").floatValue = EnemyMaxHealth;
        healthSo.FindProperty("hitEffectType").intValue = (int)EnemyHitEffectType.ElectricSparks;
        healthSo.ApplyModifiedPropertiesWithoutUndo();

        // 飞行移动：与 MonsterPathFollower.InitializeFlying 同一套字段，运行时由出怪口再次赋值
        var followerSo = new SerializedObject(follower);
        followerSo.FindProperty("moveSpeed").floatValue = EnemyMoveSpeed;
        followerSo.FindProperty("flightHeight").floatValue = EnemyFlightHeight;
        followerSo.FindProperty("flying").boolValue = true;
        followerSo.FindProperty("turnSpeed").floatValue = 180f;
        followerSo.ApplyModifiedPropertiesWithoutUndo();

        // 显式接线，避免依赖运行时自动查找
        var enemySo = new SerializedObject(enemy);
        enemySo.FindProperty("follower").objectReferenceValue = follower;
        enemySo.FindProperty("health").objectReferenceValue = health;
        enemySo.FindProperty("unit").objectReferenceValue = instance.GetComponent<HurricaneDroneUnit>();
        enemySo.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(instance, EnemyPrefabPath);
        Object.DestroyImmediate(instance);
        return AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
    }

    /// <summary>探针：输出预制体的层级、骨骼、动画片段与朝向，供人工核对。</summary>
    [MenuItem("Tools/塔防/校验飓风无人机预制体")]
    public static void ProbePrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[HurricaneDrone] 预制体不存在：{PrefabPath}");
            return;
        }
        var renderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        var muzzle = prefab.GetComponentInChildren<Transform>(true) != null ? FindDeep(prefab.transform, MuzzleObjectName) : null;
        var animator = prefab.GetComponent<Animator>();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[HurricaneDrone] 预制体校验");
        sb.AppendLine($"  蒙皮网格: {renderers.Length}，材质槽: {(renderers.Length > 0 ? renderers[0].sharedMaterials.Length : 0)}");
        sb.AppendLine($"  Animator: {(animator != null && animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "缺失")}");
        sb.AppendLine($"  炮口: {(muzzle != null ? muzzle.name + " @" + muzzle.position : "缺失")}");
        var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
        sb.AppendLine($"  包围盒尺寸: {bounds.size}（设计图 7.60 x 7.60 x 2.40，注意 Unity 的 Y/Z 与 Blender 互换）");
        foreach (var bone in new[] { "Root", "Body", "Fan_FL", "Fan_FR", "Fan_BL", "Fan_BR", "Gun_Yaw", "Gun_Pitch" })
        {
            sb.AppendLine($"  骨骼 {bone}: {(FindDeep(prefab.transform, bone) != null ? "OK" : "缺失")}");
        }
        Debug.Log(sb.ToString());
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
            {
                return t;
            }
        }
        return null;
    }

    public static void ProbePrefabBatch()
    {
        ProbePrefab();
    }

    /// <summary>
    /// 探针：飞行怪物预制体的接线（组件齐全、飞行分支、没有 GroundEnemyCombat、Resources 路径可取）。
    /// 失败时输出 <c>HURRICANE_DRONE_ENEMY_FAIL</c>，成功输出 <c>HURRICANE_DRONE_ENEMY_PASS</c>。
    /// </summary>
    [MenuItem("Tools/塔防/校验飓风无人机飞行怪物预制体")]
    public static void ProbeEnemyPrefab()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (prefab == null)
        {
            Debug.LogError($"[HurricaneDrone] 飞行怪物预制体不存在：{EnemyPrefabPath}，先跑 CreateAll。");
            return;
        }

        var sb = new System.Text.StringBuilder();
        var failures = new List<string>();
        sb.AppendLine("[HurricaneDrone] 飞行怪物预制体校验");

        Check(prefab.GetComponent<EnemyInstance>() == null, "EnemyInstance 由出怪口在运行时添加（预制体不需要）", sb, failures);
        var health = prefab.GetComponent<EnemyHealth>();
        Check(health != null, "EnemyHealth", sb, failures);
        if (health != null)
        {
            sb.AppendLine($"  血量: {health.MaxHealth}");
            Check(health.MaxHealth >= 100f, "血量 >= 100", sb, failures);
        }

        var follower = prefab.GetComponent<MonsterPathFollower>();
        Check(follower != null, "MonsterPathFollower", sb, failures);
        if (follower != null)
        {
            sb.AppendLine($"  移动速度: {follower.MoveSpeed}，飞行高度: {follower.FlightHeight}，IsFlying: {follower.IsFlying}");
            Check(follower.IsFlying, "飞行分支已开启（IsFlying）", sb, failures);
            Check(follower.MoveSpeed > 0f, "移动速度 > 0", sb, failures);
        }

        var enemy = prefab.GetComponent<HurricaneDroneEnemy>();
        Check(enemy != null, "HurricaneDroneEnemy", sb, failures);
        var unit = prefab.GetComponent<HurricaneDroneUnit>();
        Check(unit != null, "HurricaneDroneUnit", sb, failures);
        if (unit != null)
        {
            Check(unit.animator != null && unit.animator.runtimeAnimatorController != null,
                "Animator + Controller", sb, failures);
            Check(unit.muzzle != null, "Muzzle 挂点", sb, failures);
        }

        Check(prefab.GetComponent<GroundEnemyCombat>() == null, "没有 GroundEnemyCombat（飞行怪必须缺席近战追击）", sb, failures);
        Check(Resources.Load<GameObject>(EnemyPrefabResourceName) != null,
            $"Resources.Load(\"{EnemyPrefabResourceName}\") 可取到", sb, failures);

        sb.AppendLine(failures.Count == 0 ? "HURRICANE_DRONE_ENEMY_PASS" : $"HURRICANE_DRONE_ENEMY_FAIL: {string.Join(" / ", failures)}");
        Debug.Log(sb.ToString());
    }

    static void Check(bool condition, string label, System.Text.StringBuilder sb, List<string> failures)
    {
        sb.AppendLine($"  [{(condition ? "OK" : "FAIL")}] {label}");
        if (!condition)
        {
            failures.Add(label);
        }
    }

    public static void ProbeEnemyPrefabBatch()
    {
        ProbeEnemyPrefab();
    }
}
