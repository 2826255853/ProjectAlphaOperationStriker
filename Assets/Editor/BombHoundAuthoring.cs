using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BombHoundAuthoring
{
    private const string Folder = "Assets/Models/BombHound/";
    private const string ModelPath = Folder + "BombHound.fbx";
    public const string PrefabPath = "Assets/Resources/" + MonsterSpeciesCatalog.BombHoundPrefabName + ".prefab";

    [MenuItem("Tools/塔防/重建爆破机器狗")]
    public static void Build()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.importAnimation = importer.importCameras = importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        importer.SaveAndReimport();
        var material = BuildMaterial();
        var root = new GameObject(MonsterSpeciesCatalog.BombHoundPrefabName);
        try
        {
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
            visual.transform.SetParent(root.transform, false);
            foreach (var renderer in visual.GetComponentsInChildren<MeshRenderer>()) renderer.sharedMaterial = material;
            BindGait(root, visual.transform);

            var species = MonsterSpeciesCatalog.BombHound;
            var body = root.AddComponent<BoxCollider>();
            body.size = new Vector3(.84f, 1.4f, 1.93f);
            body.center = new Vector3(0f, .7f, .235f);
            var health = new SerializedObject(root.AddComponent<EnemyHealth>());
            health.FindProperty("maxHealth").floatValue = species.MaxHealth;
            health.FindProperty("hitEffectType").enumValueIndex = (int)EnemyHitEffectType.ElectricSparks;
            health.ApplyModifiedPropertiesWithoutUndo();
            root.AddComponent<MonsterPathFollower>().MoveSpeed = species.MoveSpeed;
            root.AddComponent<BombHoundEnemy>();
            if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath)) throw new InvalidOperationException(PrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
        AssetDatabase.SaveAssets();
        Debug.Log("BOMB_HOUND_BUILT " + PrefabPath);
    }

    private static void BindGait(GameObject root, Transform rig)
    {
        var parts = rig.GetComponentsInChildren<MeshRenderer>().ToDictionary(r => r.name, r => r.transform);
        Vector3 front = parts["FrontLUpper"].position;
        Debug.Log($"Bomb Hound hip {front:F3}, foot {parts["FrontLPaw"].position:F3}, body {parts["Chassis"].GetComponent<Renderer>().bounds}");
        if (front.z < 0f) rig.Rotate(0f, 180f, 0f, Space.World);
        if (Mathf.Abs(parts["FrontLUpper"].position.z - .433f) > .005f ||
            Mathf.Abs(parts["FrontLPaw"].position.y - .119f) > .005f ||
            parts["FrontLUpper"].localPosition.z <= 0f)
            throw new InvalidOperationException("Bomb Hound rig requires metre units, +Y up and local +Z forward.");

        var gait = new SerializedObject(root.AddComponent<BombHoundGait>());
        gait.FindProperty("chassis").objectReferenceValue = parts["Chassis"];
        gait.FindProperty("payload").objectReferenceValue = parts["Payload"];
        var legs = gait.FindProperty("legs");
        string[] names = { "FrontL", "FrontR", "RearL", "RearR" };
        float[] phases = { 0f, .14f, .52f, .66f };
        legs.arraySize = names.Length;
        for (int i = 0; i < names.Length; i++)
        {
            var leg = legs.GetArrayElementAtIndex(i);
            leg.FindPropertyRelative("upper").objectReferenceValue = parts[names[i] + "Upper"];
            leg.FindPropertyRelative("lower").objectReferenceValue = parts[names[i] + "Lower"];
            leg.FindPropertyRelative("paw").objectReferenceValue = parts[names[i] + "Paw"];
            leg.FindPropertyRelative("phase").floatValue = phases[i];
        }
        gait.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Texture2D Palette(string name)
    {
        var path = Folder + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material BuildMaterial()
    {
        const string path = Folder + "BombHound.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", Palette("Armor"));
        material.SetFloat("_Metallic", .32f);
        material.SetFloat("_Smoothness", .53f);
        material.SetTexture("_EmissionMap", Palette("Glow"));
        material.SetColor("_EmissionColor", Color.white * 3f);
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(material);
        return material;
    }
}
