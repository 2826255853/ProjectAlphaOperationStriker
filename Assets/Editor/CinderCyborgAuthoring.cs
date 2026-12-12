using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CinderCyborgAuthoring
{
    const string Folder = "Assets/Models/CinderCyborg/";
    const string ModelPath = Folder + "CC19.fbx";

    [MenuItem("Tools/行动打击/怪物/重建 CC-19 双配色外观")]
    public static void Build()
    {
        var normal = ImportTexture("Normal", TextureImporterType.NormalMap, false);
        var surface = ImportTexture("Surface", TextureImporterType.Default, false);
        var signal = ImportTexture("Signal", TextureImporterType.Default, true);
        var ember = Finish("Ember", normal, surface, signal);
        var lichen = Finish("Lichen", normal, surface, signal);
        AssetDatabase.SaveAssets();

        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = false;
        importer.addCollider = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), ember.name), ember);
        importer.SaveAndReimport();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        SaveAppearance(model, ember, "CinderCyborgEmber");
        SaveAppearance(model, lichen, "CinderCyborgLichen");
    }

    static Texture2D ImportTexture(string name, TextureImporterType type, bool srgb)
    {
        string path = Folder + "CC19_" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = type;
        importer.sRGBTexture = srgb;
        importer.alphaIsTransparency = false;
        importer.maxTextureSize = 2048;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Finish(string variant, Texture2D normal, Texture2D surface, Texture2D signal)
    {
        string name = "CC19_" + variant;
        string path = Folder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("Missing URP Lit shader");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", ImportTexture(variant, TextureImporterType.Default, true));
        material.SetTexture("_BumpMap", normal);
        material.SetFloat("_BumpScale", 0.6f);
        material.EnableKeyword("_NORMALMAP");
        material.SetTexture("_MetallicGlossMap", surface);
        material.SetFloat("_Smoothness", 1f);
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        material.SetTexture("_EmissionMap", signal);
        material.SetColor("_EmissionColor", new Color(1.85f, 1.85f, 1.85f));
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        material.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(material);
        return material;
    }

    static void SaveAppearance(GameObject model, Material finish, string name)
    {
        var root = new GameObject(name);
        var baked = new Mesh();
        try
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || skin.sharedMaterials.Length != 1)
                throw new InvalidOperationException("Expected one CC19 skin and one material slot");

            Transform Bone(string id) => Array.Find(skin.bones, b => b && b.name == id)
                ?? throw new InvalidOperationException($"Missing CC19 bone {id}");
            Vector3 forward = Bone("Toes.L").position - Bone("Foot.L").position;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up);
            instance.transform.rotation = Quaternion.FromToRotation(forward.normalized, Vector3.forward)
                * instance.transform.rotation;
            skin.sharedMaterial = finish;
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
            skin.BakeMesh(baked);
            float floor = float.PositiveInfinity;
            float top = float.NegativeInfinity;
            foreach (var vertex in baked.vertices)
            {
                float y = skin.transform.TransformPoint(vertex).y;
                floor = Mathf.Min(floor, y);
                top = Mathf.Max(top, y);
            }
            float height = top - floor;
            if (!(height >= 1.9f && height <= 2f))
                throw new InvalidOperationException($"Unexpected CC19 height {height:F3} m");
            instance.transform.position -= Vector3.up * floor;
            PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            string path = $"Assets/Resources/{name}.prefab";
            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            if (!saved || saved.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial != finish)
                throw new InvalidOperationException($"Failed to save {name} with {finish.name}");
            Debug.Log($"{name} ready, height {height:F3} m, {skin.bones.Length} bones.");
        }
        finally
        {
            Object.DestroyImmediate(baked);
            Object.DestroyImmediate(root);
        }
    }
}
