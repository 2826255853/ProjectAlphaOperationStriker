using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// RedMantle 预制体生成器：使用 Assets/Models/RedMantle/RedMantle.fbx 与现有 RM_Alloy 材质，
/// 接入 RedMantleStateMachine，并把动作槽位留给后续导入的 Animation / Animator。
/// </summary>
public static class RedMantleAuthoring
{
    public const string ModelPath = "Assets/Models/RedMantle/RedMantle.fbx";
    public const string PrefabPath = "Assets/Resources/RedMantle.prefab";
    public const string PrefabName = MonsterSpeciesCatalog.RedMantlePrefabName;

    [MenuItem("Tools/塔防/RedMantle/生成预制体")]
    public static void CreatePrefabMenu()
    {
        CreatePrefabBatch();
        EditorUtility.DisplayDialog("RedMantle", "预制体已生成：\n" + PrefabPath, "好");
    }

    [MenuItem("Tools/塔防/RedMantle/校验预制体")]
    public static void ValidateMenu()
    {
        int failures = Validate();
        EditorUtility.DisplayDialog("RedMantle", failures == 0 ? "校验通过" : "校验失败：" + failures + " 项", "好");
    }

    public static void CreatePrefabBatch()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (model == null) throw new FileNotFoundException("找不到 RedMantle 模型: " + ModelPath);

        var species = MonsterSpeciesCatalog.RedMantle;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        instance.name = PrefabName + "_Model";
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        // 读取 FBX 源资源的真实网格包围盒（包括 SkinnedMesh 绑定姿态）。
        Bounds bounds = default;
        bool hasBounds = false;
        foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
        {
            Bounds local = ComputeRendererBoundsInRootSpace(instance.transform, renderer);
            if (local.size.sqrMagnitude <= 0.0001f) continue;
            if (!hasBounds) { bounds = local; hasBounds = true; }
            else bounds.Encapsulate(local);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
        if (!hasBounds)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.bounds.size.sqrMagnitude <= 0.0001f) continue;
                if (!hasBounds) { bounds = renderer.bounds; hasBounds = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
        }
        if (!hasBounds)
        {
            // 最后兜底：保证预制体至少有可被武器命中的碰撞体。
            bounds = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(1.2f, 2f, 1.2f));
            hasBounds = true;
        }

        // 接入预留 Animator：即使动作资源尚未制作，也把控制器挂点固定到模型根节点。
        Animator animator = instance.GetComponentInChildren<Animator>(true);
        if (animator == null) animator = instance.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var root = new GameObject(PrefabName);
        instance.transform.SetParent(root.transform, false);
        root.transform.localScale = Vector3.one * species.ModelScale;

        var capsule = root.AddComponent<CapsuleCollider>();
        if (hasBounds)
        {
            Vector3 localCenter = root.transform.InverseTransformPoint(bounds.center);
            capsule.center = new Vector3(0f, Mathf.Max(0.1f, localCenter.y), 0f);
            capsule.height = Mathf.Max(0.4f, bounds.size.y / Mathf.Max(0.01f, species.ModelScale));
            capsule.radius = Mathf.Max(0.15f, Mathf.Max(bounds.size.x, bounds.size.z)
                / Mathf.Max(0.01f, species.ModelScale) * 0.35f);
        }
        else
        {
            capsule.center = new Vector3(0f, 1f, 0f);
            capsule.height = 2f;
            capsule.radius = 0.45f;
        }
        capsule.direction = 1;

        var health = root.AddComponent<EnemyHealth>();
        var healthSo = new SerializedObject(health);
        healthSo.FindProperty("maxHealth").floatValue = species.MaxHealth;
        healthSo.FindProperty("hitEffectType").intValue = (int)EnemyHitEffectType.Blood;
        healthSo.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < DamageTypeCatalog.Count; i++)
        {
            DamageType type = DamageTypeCatalog.All[i];
            health.SetResistancePercent(type, species.GetResistancePercent(type));
        }

        var follower = root.AddComponent<MonsterPathFollower>();
        var followerSo = new SerializedObject(follower);
        followerSo.FindProperty("moveSpeed").floatValue = species.MoveSpeed;
        followerSo.ApplyModifiedPropertiesWithoutUndo();

        var stateMachine = root.AddComponent<RedMantleStateMachine>();
        var smSo = new SerializedObject(stateMachine);
        smSo.FindProperty("lockDetectionRange").floatValue = 10f;
        smSo.FindProperty("lockFanHalfAngle").floatValue = 60f;
        smSo.FindProperty("lockAcquireSeconds").floatValue = 2f;
        smSo.FindProperty("lockWindupSeconds").floatValue = 2f;
        smSo.FindProperty("chaseTimeoutSeconds").floatValue = 10f;
        smSo.FindProperty("lockCooldownSeconds").floatValue = 5f;
        smSo.FindProperty("chaseSpeedMultiplier").floatValue = 2f;
        smSo.FindProperty("attackDamage").floatValue = species.AttackDamage;
        smSo.FindProperty("meleeCooldown").floatValue = species.AttackInterval;
        smSo.FindProperty("animator").objectReferenceValue = animator;
        smSo.ApplyModifiedPropertiesWithoutUndo();

        string dir = Path.GetDirectoryName(PrefabPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[RedMantle] prefab=" + PrefabPath + " species=" + species.Id
            + " hp=" + species.MaxHealth + " speed=" + species.MoveSpeed
            + " bounds=" + (hasBounds ? bounds.size.ToString("F2") : "n/a")
            + " saved=" + (prefab != null));
    }


    private static Bounds ComputeRendererBoundsInRootSpace(Transform root, Renderer renderer)
    {
        Mesh mesh = null;
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        if (renderer is SkinnedMeshRenderer skinned)
        {
            mesh = skinned.sharedMesh;
            if (mesh == null) return new Bounds();
            // 绑定姿态顶点（Unity 导入后 sharedMesh 为 bind pose，带蒙皮权重但无动画）
            Vector3[] vertices = mesh.vertices;
            if (vertices != null && vertices.Length > 0)
            {
                Matrix4x4 skinMatrix = toRoot * renderer.transform.localToWorldMatrix;
                Bounds result = new Bounds(skinMatrix.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                for (int i = 1; i < vertices.Length; i++)
                    result.Encapsulate(skinMatrix.MultiplyPoint3x4(vertices[i]));
                return result;
            }
            return new Bounds();
        }
        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null) return new Bounds();
        Matrix4x4 matrix = toRoot * renderer.transform.localToWorldMatrix;
        Bounds mb = mesh.bounds;
        Vector3 center = mb.center, extents = mb.extents;
        Bounds box = new Bounds();
        bool first = true;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = center + new Vector3((i & 1) == 0 ? -extents.x : extents.x,
                (i & 2) == 0 ? -extents.y : extents.y, (i & 4) == 0 ? -extents.z : extents.z);
            Vector3 point = matrix.MultiplyPoint3x4(corner);
            if (first) { box = new Bounds(point, Vector3.zero); first = false; }
            else box.Encapsulate(point);
        }
        return box;
    }

    public static int Validate()
    {
        int failures = 0;
        void Check(bool ok, string message)
        {
            if (ok) Debug.Log("[RedMantle] PASS " + message);
            else { failures++; Debug.LogError("[RedMantle] FAIL " + message); }
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Check(prefab != null, "预制体存在: " + PrefabPath);
        if (prefab != null)
        {
            var species = MonsterSpeciesCatalog.RedMantle;
            var health = prefab.GetComponent<EnemyHealth>();
            var follower = prefab.GetComponent<MonsterPathFollower>();
            var stateMachine = prefab.GetComponent<RedMantleStateMachine>();
            Check(health != null && Mathf.Approximately(health.MaxHealth, species.MaxHealth), "血量与物种表一致");
            Check(health != null && health.HitEffectType == EnemyHitEffectType.Blood, "受击特效为 Blood");
            Check(follower != null && Mathf.Approximately(follower.MoveSpeed, species.MoveSpeed), "小跑速度与物种表一致");
            Check(stateMachine != null, "挂载 RedMantleStateMachine");
            Check(stateMachine != null && !stateMachine.IsLockedOn, "初始为小跑状态");
            Check(prefab.GetComponent<GroundEnemyCombat>() == null, "不与 GroundEnemyCombat 抢路径");
            Check(prefab.GetComponentInChildren<Renderer>(true) != null, "包含模型 Renderer");
        }
        Debug.Log("[RedMantle] validation " + (failures == 0 ? "PASS" : "FAIL") + " failures=" + failures);
        return failures;
    }

    public static void ValidateBatch()
    {
        if (Validate() > 0) throw new InvalidOperationException("RedMantle 预制体校验失败");
    }
}
