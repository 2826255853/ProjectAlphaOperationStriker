using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class ArcGeneratorAuthoring
{
    private const string Art = "Assets/Models/ArcGenerator/";
    private const string TrapPath = "Assets/Resources/ArcGenerator.prefab";
    public const string EffectPath = "Assets/Prefabs/Effects/ArcGeneratorDischarge.prefab";
    public const string Id = "arc-generator";

    [MenuItem("Tools/塔防/生成电弧发生器")]
    public static void Build()
    {
        Material surface = Surface();
        Material pilot = MaterialAsset("PilotGlass", "Universal Render Pipeline/Lit");
        pilot.SetColor("_BaseColor", new Color(.27f, .62f, .72f));
        pilot.EnableKeyword("_EMISSION");
        pilot.SetColor("_EmissionColor", new Color(.12f, 1.05f, 1.65f));
        EditorUtility.SetDirty(pilot);
        GameObject effect = BuildEffect();
        var root = new GameObject("ArcGenerator");
        try
        {
            Transform model = new GameObject("Housing").transform;
            model.SetParent(root.transform, false);
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "ArcGenerator.fbx");
            Object.Instantiate(fbx, model, false);
            var meshes = model.GetComponentsInChildren<MeshRenderer>();
            MeshRenderer Part(string name) => meshes.Single(r => r.name == name);
            var emitter = Part("Pilot");
            var chassis = Part("Chassis");
            if (emitter.bounds.center.z < chassis.bounds.center.z) model.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.localScale *= 1.86f / chassis.bounds.size.x;
            model.localPosition -= Vector3.forward * chassis.bounds.min.z;
            foreach (var mesh in meshes) mesh.sharedMaterial = mesh == emitter ? pilot : surface;
            var guards = new[] { Part("GuardA"), Part("GuardB") }.OrderBy(r => r.bounds.center.x).ToArray();

            Transform Mount(string name, MeshRenderer part)
            {
                var pivot = new GameObject(name).transform;
                pivot.SetParent(root.transform, false);
                part.transform.SetParent(pivot, true);
                return pivot;
            }

            var instance = root.AddComponent<TrapInstance>();
            var reference = AssetDatabase.LoadAssetAtPath<TrapDefinition>(FlamethrowerTrapAuthoring.DefinitionPath);
            var durability = new SerializedObject(instance);
            durability.FindProperty("maxHealth").floatValue = reference.Prefab.GetComponent<TrapInstance>().BaseMaxHealth;
            durability.ApplyModifiedPropertiesWithoutUndo();
            var trap = root.AddComponent<ArcGeneratorTrap>();
            var outlet = (GameObject)PrefabUtility.InstantiatePrefab(effect, root.transform);
            outlet.transform.localPosition = new Vector3(emitter.bounds.center.x, emitter.bounds.center.y, chassis.bounds.max.z);
            var discharge = outlet.GetComponent<ArcGeneratorDischarge>();
            discharge.Show(ArcGeneratorTrap.Phase.Ready);
            foreach (var line in outlet.GetComponentsInChildren<LineRenderer>())
                PrefabUtility.RecordPrefabInstancePropertyModifications(line);
            var speaker = outlet.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.volume = .8f;
            speaker.minDistance = 2f;
            speaker.maxDistance = 22f;
            speaker.dopplerLevel = 0f;
            var fields = new SerializedObject(trap);
            void Bind(string key, Object value) => fields.FindProperty(key).objectReferenceValue = value;
            Bind("leftGuard", Mount("Left guide", guards[0]));
            Bind("rightGuard", Mount("Right guide", guards[1]));
            Bind("latch", Mount("Release", Part("Lock")));
            Bind("indicator", emitter.gameObject);
            Bind("discharge", discharge);
            Bind("speaker", speaker);
            Bind("deploySound", Clip("Latch"));
            Bind("chargeSound", Clip("Charge"));
            Bind("dischargeSound", Clip("Current"));
            Bind("cutoffSound", Clip("Cutoff"));
            fields.ApplyModifiedPropertiesWithoutUndo();
            trap.SetDeploymentPose(1f);
            Bounds bounds = chassis.bounds;
            foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
            if (bounds.size.x > 2f || bounds.size.y > 2f || outlet.transform.localPosition.z < .6f)
                throw new InvalidOperationException("Check wall footprint and outlet orientation: " + bounds);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, TrapPath);
            WriteDefinition(prefab, bounds, reference.Cost);
            Debug.Log($"ARC_GENERATOR_BUILT size={bounds.size:F3} outlet={outlet.transform.localPosition:F3} cost={reference.Cost}");
        }
        finally { Object.DestroyImmediate(root); }

        var catalog = AssetDatabase.LoadAssetAtPath<TrapUpgradeCatalog>(TrapUpgradeCatalogAuthoring.CatalogPath);
        if (!catalog.Entries.Any(e => e.trapId == Id))
        {
            var settings = new SerializedObject(catalog);
            var entries = settings.FindProperty("entries");
            entries.arraySize++;
            var entry = entries.GetArrayElementAtIndex(entries.arraySize - 1);
            entry.boxedValue = new TrapUpgradeCatalog.Entry { trapId = Id };
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
        TrapSelectionMenuAuthoring.RegenerateArcGeneratorIconBatch();
        TrapUpgradeCatalogAuthoring.ValidateAll();
    }

    private static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Art + name + ".wav");

    private static void WriteDefinition(GameObject prefab, Bounds bounds, int cost)
    {
        const string path = "Assets/Resources/ArcGenerator.asset";
        var definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(path);
        if (!definition)
        {
            definition = ScriptableObject.CreateInstance<TrapDefinition>();
            AssetDatabase.CreateAsset(definition, path);
        }
        var so = new SerializedObject(definition);
        so.FindProperty("trapId").stringValue = Id;
        so.FindProperty("displayName").stringValue = "电弧发生器";
        so.FindProperty("prefab").objectReferenceValue = prefab;
        so.FindProperty("cost").intValue = cost;
        so.FindProperty("mountType").enumValueIndex = (int)TrapMountType.Wall;
        so.FindProperty("footprintWidth").intValue = so.FindProperty("footprintHeight").intValue = 2;
        so.FindProperty("installBoundsCenter").vector3Value = bounds.center;
        so.FindProperty("installBoundsSize").vector3Value = bounds.size;
        so.FindProperty("skipMonsterClearanceCheck").boolValue = true;
        so.FindProperty("splashAffectsFlying").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material Surface()
    {
        var mat = MaterialAsset("Housing", "Universal Render Pipeline/Lit");
        foreach (var (name, property, normal, linear) in new[] {
            ("ArcSurface", "_BaseMap", false, false), ("ArcNormal", "_BumpMap", true, true),
            ("ArcMetal", "_MetallicGlossMap", false, true) })
        {
            string path = Art + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type || importer.sRGBTexture == linear)
            {
                importer.textureType = type;
                importer.sRGBTexture = !linear;
                importer.SaveAndReimport();
            }
            mat.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        mat.EnableKeyword("_NORMALMAP");
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_BumpScale", .52f);
        mat.SetFloat("_Metallic", 1f);
        mat.SetFloat("_Smoothness", 1f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MaterialAsset(string name, string shader)
    {
        string path = Art + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        mat = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static GameObject BuildEffect()
    {
        var root = new GameObject("ArcGeneratorDischarge");
        try
        {
            var fx = root.AddComponent<ArcGeneratorDischarge>();
            var serialized = new SerializedObject(fx);
            Material material = MaterialAsset("Plasma", "AlphaStriker/Arc Filament");
            LineRenderer Line(string name, int points, float width, Color color, float tip)
            {
                var child = new GameObject(name);
                child.transform.SetParent(root.transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.useWorldSpace = false;
                line.sharedMaterial = material;
                line.positionCount = points;
                line.startWidth = width;
                line.endWidth = width * tip;
                line.startColor = line.endColor = color;
                line.numCornerVertices = 2;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                return line;
            }
            void Lines(string field, int count, int points, float width, Color color, float tip)
            {
                var array = serialized.FindProperty(field);
                array.arraySize = count;
                for (int i = 0; i < count; i++)
                    array.GetArrayElementAtIndex(i).objectReferenceValue = Line(field + " " + (i + 1), points, width, color, tip);
            }
            serialized.FindProperty("core").objectReferenceValue = Line("Hot channel", 129, .068f, new Color(.70f,.92f,1f), .78f);
            serialized.FindProperty("halo").objectReferenceValue = Line("Ion glow", 129, .26f, new Color(.09f,.27f,1f,.52f), .8f);
            Lines("forks", 12, 17, .036f, new Color(.38f,.66f,1f,.92f), .09f);
            Lines("corona", 4, 25, .035f, new Color(.63f,.81f,1f), .78f);
            Lines("sparks", 4, 2, .021f, new Color(.64f,.86f,1f), .1f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            fx.Show(ArcGeneratorTrap.Phase.Firing);
            return PrefabUtility.SaveAsPrefabAsset(root, EffectPath);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
