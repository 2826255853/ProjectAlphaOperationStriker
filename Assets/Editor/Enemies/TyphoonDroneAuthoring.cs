using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>台风复用飓风骨架、动画、飞行与索敌，仅替换独立模型及炮弹配置。</summary>
public static class TyphoonDroneAuthoring
{
    public const string ModelFolder = "Assets/Models/TyphoonDrone";
    public const string ModelPath = ModelFolder + "/TyphoonDrone.fbx";
    public const string PrefabPath = "Assets/Resources/" + MonsterSpeciesCatalog.TyphoonDronePrefabName + ".prefab";

    [MenuItem("Tools/塔防/生成台风无人机预制体")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null) throw new FileNotFoundException(ModelPath);
        importer.importAnimation = false;
        importer.isReadable = true;
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.SaveAndReimport();
        const string texturePath = ModelFolder + "/TD_DigitalCamo.png";
        var textureImporter = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        textureImporter.filterMode = FilterMode.Point;
        textureImporter.wrapMode = TextureWrapMode.Repeat;
        textureImporter.SaveAndReimport();

        var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HurricaneDroneAuthoring.EnemyPrefabPath);
        if (!basePrefab) throw new FileNotFoundException(HurricaneDroneAuthoring.EnemyPrefabPath);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).GetComponentInChildren<SkinnedMeshRenderer>();
        if (!source) throw new InvalidDataException("台风模型缺少蒙皮网格");
        var root = Object.Instantiate(basePrefab);
        try
        {
            root.name = MonsterSpeciesCatalog.TyphoonDronePrefabName;
            var renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = root.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name);
            renderer.bones = source.bones.Select(b => bones[b.name]).ToArray();
            renderer.rootBone = bones[source.rootBone.name];
            // Blender re-export can change the FBX unit transform. Bind in the actual production rig space.
            var mesh = Object.Instantiate(source.sharedMesh);
            mesh.name = "TyphoonDrone";
            var conversion = renderer.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
            mesh.vertices = mesh.vertices.Select(conversion.MultiplyPoint3x4).ToArray();
            mesh.normals = mesh.normals.Select(n => conversion.MultiplyVector(n).normalized).ToArray();
            mesh.bindposes = renderer.bones.Select(b => b.worldToLocalMatrix * renderer.transform.localToWorldMatrix).ToArray();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            const string meshPath = ModelFolder + "/TyphoonDroneMesh.asset";
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (savedMesh)
            {
                EditorUtility.CopySerialized(mesh, savedMesh);
                Object.DestroyImmediate(mesh);
            }
            else { AssetDatabase.CreateAsset(mesh, meshPath); savedMesh = mesh; }
            renderer.sharedMesh = savedMesh;
            renderer.localBounds = new Bounds(Vector3.zero, new Vector3(9f, 4f, 9f));
            renderer.sharedMaterials = source.sharedMaterials.Select(m => BuildMaterial(m.name, basePrefab)).ToArray();
            renderer.updateWhenOffscreen = true;
            root.GetComponent<MonsterPathFollower>().MoveSpeed = MonsterSpeciesCatalog.TyphoonDrone.MoveSpeed;
            var health = new SerializedObject(root.GetComponent<EnemyHealth>());
            health.FindProperty("maxHealth").floatValue = MonsterSpeciesCatalog.TyphoonDrone.MaxHealth;
            health.ApplyModifiedPropertiesWithoutUndo();
            var combat = new SerializedObject(root.GetComponent<HurricaneDroneEnemy>());
            combat.FindProperty("damagePerShot").floatValue = MonsterSpeciesCatalog.TyphoonDrone.AttackDamage;
            combat.FindProperty("projectileSpeed").floatValue = MonsterSpeciesCatalog.TyphoonProjectileSpeed;
            combat.FindProperty("explosionRadius").floatValue = MonsterSpeciesCatalog.TyphoonExplosionRadius;
            combat.FindProperty("burstCooldown").floatValue = MonsterSpeciesCatalog.TyphoonDrone.AttackInterval;
            combat.FindProperty("projectileTrailMaterial").objectReferenceValue = TrailMaterial();
            combat.FindProperty("projectileTrailColor").colorValue = new Color(.42f, .58f, .72f, 1f);
            combat.ApplyModifiedPropertiesWithoutUndo();
            // 电磁炮使用独立灰蓝炮口闪光，不抛出机炮黄铜弹壳。
            var unit = new SerializedObject(root.GetComponent<HurricaneDroneUnit>());
            unit.FindProperty("gunEffectsPrefab").objectReferenceValue = null;
            unit.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<TyphoonRailgunEffects>();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        Validate();
    }

    static Material BuildMaterial(string name, GameObject basePrefab)
    {
        Directory.CreateDirectory(ModelFolder + "/Materials");
        string path = ModelFolder + "/Materials/" + name.Replace("M_HD_", "M_TD_") + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var original = basePrefab.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials.FirstOrDefault(m => m.name == name);
        if (!mat)
        {
            mat = original ? new Material(original) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.name = Path.GetFileNameWithoutExtension(path);
        bool painted = name == "M_HD_WhiteShell" || name == "M_HD_AmberPaint" || name == "M_TD_DigitalArmor";
        if (painted)
        {
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ModelFolder + "/TD_DigitalCamo.png"));
            mat.DisableKeyword("_NORMALMAP");
            mat.SetFloat("_Metallic", .45f);
            mat.SetFloat("_Smoothness", .38f);
        }
        else if (!original)
        {
            bool coil = name == "M_TD_CoilBlue";
            mat.SetColor("_BaseColor", coil ? new Color(.18f, .43f, .65f) : new Color(.11f, .15f, .20f));
            mat.SetFloat("_Metallic", .8f);
            mat.SetFloat("_Smoothness", .5f);
            if (coil) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(.12f, .28f, .42f)); }
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material TrailMaterial()
    {
        string path = ModelFolder + "/Materials/M_TD_Trail.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", new Color(.7f, .85f, 1f, 1f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = 3000;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static void BuildAndPreview() { Build(); TyphoonDronePreview.RenderPreviewBatch(); }

    [MenuItem("Tools/塔防/生成台风并接入雷鸣工厂")]
    public static void BuildAndIntegrate()
    {
        Build();
        DoubleLayerFacilityAuthoring.UpdateFacilityWaves();
        Debug.Log("TYPHOON_FACILITY_INTEGRATION_PASS wave=15 count=1 total=1000");
    }

    [MenuItem("Tools/塔防/校验台风无人机")]
    public static void Validate()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (!prefab || !Resources.Load<GameObject>(MonsterSpeciesCatalog.TyphoonDronePrefabName))
            throw new InvalidDataException("台风 Resources 预制体不可用");
        if (prefab.GetComponent<EnemyHealth>().MaxHealth != 1000f || !prefab.GetComponent<MonsterPathFollower>().IsFlying
            || prefab.GetComponent<GroundEnemyCombat>() != null) throw new InvalidDataException("台风生命或飞行配置错误");
        var combat = new SerializedObject(prefab.GetComponent<HurricaneDroneEnemy>());
        if (combat.FindProperty("damagePerShot").floatValue != 80f || combat.FindProperty("projectileSpeed").floatValue != 50f
            || combat.FindProperty("explosionRadius").floatValue != 2f) throw new InvalidDataException("台风弹道配置错误");
        var unit = prefab.GetComponent<HurricaneDroneUnit>();
        if (!unit.muzzle || !unit.animator.runtimeAnimatorController || !prefab.GetComponent<TyphoonRailgunEffects>())
            throw new InvalidDataException("台风炮口或动画接线错误");
        var renderer = prefab.GetComponentInChildren<SkinnedMeshRenderer>();
        if (!renderer.sharedMesh || renderer.bones.Any(b => !b) || renderer.sharedMaterials.Any(m => !m)
            || renderer.sharedMesh.bounds.size.x < 7f || renderer.sharedMesh.bounds.size.x > 9f
            || !combat.FindProperty("projectileTrailMaterial").objectReferenceValue)
            throw new InvalidDataException("台风蒙皮或材质丢失");
        var original = AssetDatabase.LoadAssetAtPath<GameObject>(HurricaneDroneAuthoring.EnemyPrefabPath);
        var oldCombat = new SerializedObject(original.GetComponent<HurricaneDroneEnemy>());
        if (original.GetComponent<EnemyHealth>().MaxHealth != HurricaneDroneAuthoring.EnemyMaxHealth
            || oldCombat.FindProperty("projectileSpeed").floatValue != 30f || oldCombat.FindProperty("damagePerShot").floatValue != 6f
            || oldCombat.FindProperty("explosionRadius").floatValue != 0f) throw new InvalidDataException("飓风默认行为发生变化");
        Debug.Log("TYPHOON_PREFAB_PASS hp=1000 speed=50 radius=2 damage=80 hurricane=unchanged");
    }
}
