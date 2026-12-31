using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class MagneticSelfRepairArtAuthoring
{
    private const string Art = "Assets/Models/MagneticSelfRepairTurret/";
    public const string PrefabPath = "Assets/Resources/MagneticSelfRepairTurret.prefab";
    private const string DefinitionPath = "Assets/Resources/MagneticSelfRepairTurretDefinition.asset";

    [MenuItem("Tools/塔防/生成自修复磁暴塔美术预制体")]
    public static void Build()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(Art + "MagneticSelfRepairTurret.fbx");
        importer.importAnimation = false;
        importer.importCameras = importer.importLights = false;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.SaveAndReimport();

        var surface = MakeMaterial("MR08_Surface");
        foreach (var (map, property, raw, normal) in new[] {
            ("BaseColor", "_BaseMap", false, false), ("Normal", "_BumpMap", true, true),
            ("MetalSmooth", "_MetallicGlossMap", true, false) })
        {
            string path = Art + "MR08_" + map + ".png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !raw;
            ti.maxTextureSize = 4096;
            ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            surface.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        surface.EnableKeyword("_NORMALMAP");
        surface.EnableKeyword("_METALLICSPECGLOSSMAP");
        surface.SetFloat("_Smoothness", 1f);
        surface.SetFloat("_Metallic", 1f);
        surface.SetFloat("_BumpScale", .44f);
        EditorUtility.SetDirty(surface);

        Material field = Glass("MR08_FieldGlass", new Color(.12f,.28f,.34f), new Color(.13f,.51f,.72f));
        Material repair = Glass("MR08_RepairGlass", new Color(.14f,.34f,.24f), new Color(.18f,.78f,.41f));
        Material amber = Glass("MR08_AmberSignal", new Color(.58f,.29f,.07f), new Color(.76f,.27f,.04f));
        var filament = MakeMaterial("Field filament", "AlphaStriker/Arc Filament");

        var root = new GameObject("MagneticSelfRepairTurret");
        try
        {
            var art = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(importer.assetPath), root.transform);
            art.name = "Assembly";
            var meshes = art.GetComponentsInChildren<MeshRenderer>();
            foreach (var mesh in meshes)
                mesh.sharedMaterials = mesh.sharedMaterials.Select(m => m.name switch
                {
                    "MR08_Surface" => surface,
                    "MR08_FieldGlass" => field,
                    "MR08_RepairGlass" => repair,
                    "MR08_AmberSignal" => amber,
                    _ => throw new InvalidOperationException("Unexpected FBX material " + m.name)
                }).ToArray();

            Bounds all = meshes.First().bounds;
            foreach (var mesh in meshes) all.Encapsulate(mesh.bounds);
            if (Mathf.Abs(all.min.y) > .01f || Mathf.Abs(all.center.x) > .01f || Mathf.Abs(all.center.z) > .01f
                || all.size.x > 4f || all.size.z > 4f || all.size.x < 3.6f || all.size.z < 3.6f
                || all.size.y < 2.1f || all.size.y > 2.5f)
                throw new InvalidOperationException("Unexpected installation bounds " + all.ToString("F3"));

            Transform Node(string name, Transform parent)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                return t;
            }
            MeshRenderer Part(string name) => meshes.Single(m => m.name == name);
            var spindle = Part("Spindle");
            var lift = Node("Core lift", root.transform);
            spindle.transform.SetParent(lift, true);
            var banks = new Transform[4];
            var tips = new Transform[4];
            var arms = new RepairStationArm[4];
            for (int i = 0; i < 4; i++)
            {
                Transform Hinge(string name, Transform parent)
                {
                    var mesh = Part(name + "_" + i).transform;
                    var pivot = Node(name + " pivot " + (i+1), parent);
                    pivot.position = mesh.position;
                    mesh.SetParent(pivot, true);
                    return pivot;
                }
                var arm = arms[i] = new RepairStationArm();
                arm.yaw = Hinge("ArmBase", root.transform);
                arm.shoulder = Hinge("UpperLink", arm.yaw);
                arm.elbow = Hinge("ForeLink", arm.shoulder);
                arm.wrist = Hinge("Torch", arm.elbow);
                arm.outlet = Hinge("Electrode", arm.wrist);
                MeshRenderer bank = Part("Bank_" + i);
                Vector3 radial = bank.bounds.center;
                radial.y = 0;
                radial.Normalize();
                banks[i] = Node("Coil carriage " + (i+1), root.transform);
                banks[i].localPosition = radial * .92f + Vector3.up * 1.27f;
                banks[i].rotation = Quaternion.LookRotation(radial);
                bank.transform.SetParent(banks[i], true);
                tips[i] = Node("Arc terminal", banks[i]);
                tips[i].position = radial * 1.075f + Vector3.up * 2.042f;
            }

            var fx = Node("Magnetic field", root.transform);
            LineRenderer Line(string name, int points, Color color, bool loop = false)
            {
                var line = Node(name, fx).gameObject.AddComponent<LineRenderer>();
                line.sharedMaterial = filament;
                line.useWorldSpace = false;
                line.generateLightingData = false;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                line.loop = loop;
                line.startColor = line.endColor = color;
                line.widthMultiplier = .036f;
                line.numCornerVertices = 2;
                line.numCapVertices = loop ? 0 : 2;
                line.positionCount = points;
                line.enabled = false;
                return line;
            }
            AudioSource Speaker(string name, bool loop)
            {
                var speaker = Node(name,root.transform).gameObject.AddComponent<AudioSource>();
                speaker.transform.localPosition = Vector3.up * 1.1f;
                speaker.playOnAwake = false;
                speaker.loop = loop;
                speaker.spatialBlend = 1f;
                speaker.minDistance = 2f;
                speaker.maxDistance = 21f;
                speaker.rolloffMode = AudioRolloffMode.Linear;
                speaker.dopplerLevel = 0f;
                return speaker;
            }
            var component = root.AddComponent<MagneticSelfRepairPresentation>();
            var data = new SerializedObject(component);
            void Ref(string name, Object item)
            {
                if (!item) throw new InvalidOperationException("Missing " + name);
                data.FindProperty(name).objectReferenceValue = item;
            }
            void Refs(string name, Object[] items)
            {
                var array = data.FindProperty(name);
                array.arraySize = items.Length;
                for (int i=0; i<items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
            Ref("spindle", lift);
            var armData = data.FindProperty("serviceArms");
            armData.arraySize = arms.Length;
            for (int i = 0; i < arms.Length; i++)
                armData.GetArrayElementAtIndex(i).boxedValue = arms[i];
            Ref("weldMaterial", AssetDatabase.LoadAssetAtPath<Material>(RepairStationAuthoring.MaterialDir + "/RS_WeldArc.mat"));
            Ref("coreGlass", spindle);
            int slot = Array.IndexOf(spindle.sharedMaterials,field);
            if (slot < 0) throw new InvalidOperationException("Missing core emission slot");
            data.FindProperty("glassSlot").intValue = slot;
            Refs("banks",banks);
            Refs("terminals",tips);
            data.FindProperty("spindleRest").vector3Value = lift.localPosition;
            var rests = data.FindProperty("bankRest");
            var rotations = data.FindProperty("bankRotation");
            rests.arraySize = rotations.arraySize = banks.Length;
            for (int i = 0; i < banks.Length; i++)
            {
                rests.GetArrayElementAtIndex(i).vector3Value = banks[i].localPosition;
                rotations.GetArrayElementAtIndex(i).quaternionValue = banks[i].localRotation;
            }
            Ref("pulseCore",Line("Arc white core",26,new Color(.78f,.95f,1f,1)));
            Ref("pulseBloom",Line("Arc blue sheath",26,new Color(.14f,.45f,1f,.64f)));
            Ref("pulseFork",Line("Arc secondary branch",12,new Color(.30f,.66f,1f,.88f)));
            Ref("corona",Line("Magnetic wavefront",84,Color.cyan,true));
            Refs("repairStreams",Enumerable.Range(1,4).Select(i => Line("Repair return " + i,24,
                new Color(.15f,1f,.58f,.95f))).ToArray());
            Ref("bed",Speaker("Field circulation",true));
            Ref("transients",Speaker("Mechanism and impulse",false));
            foreach (var (key, name) in new[] { ("deployClip","AnchorDeploy"), ("idleClip","FieldIdle"),
                ("pulseClip","FluxPulse"), ("repairClip","RepairCirculation") })
            {
                string path = Art + name + ".wav";
                var ai = (AudioImporter)AssetImporter.GetAtPath(path);
                var settings = ai.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                ai.defaultSampleSettings = settings;
                ai.SaveAndReimport();
                Ref(key, AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            SaveGameplayPrefab(root, all);
            Debug.Log($"MR08_ART_BUILT dimensions={all.size:F3} floor={all.min.y:F4} " +
                $"meshes={meshes.Length} triangles={meshes.Sum(m => m.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3)}");
        }
        finally { Object.DestroyImmediate(root); }
        FinishGameplaySetup();
    }

    [MenuItem("Tools/塔防/更新自修复磁暴塔玩法")]
    public static void UpdateGameplay()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            MeshRenderer[] meshes = root.GetComponentsInChildren<MeshRenderer>();
            Bounds bounds = meshes[0].bounds;
            foreach (MeshRenderer mesh in meshes) bounds.Encapsulate(mesh.bounds);
            SaveGameplayPrefab(root, bounds);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        FinishGameplaySetup();
    }

    private static void SaveGameplayPrefab(GameObject root, Bounds bounds)
    {
        var definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(DefinitionPath);
        if (definition == null)
        {
            definition = ScriptableObject.CreateInstance<TrapDefinition>();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
        }

        if (!root.TryGetComponent(out TrapInstance instance)) instance = root.AddComponent<TrapInstance>();
        if (!root.TryGetComponent<MagneticSelfRepairTrap>(out _)) root.AddComponent<MagneticSelfRepairTrap>();
        // Match the installation envelope and leave the supporting floor clear.
        bounds.SetMinMax(new Vector3(bounds.min.x, 0.02f, bounds.min.z), bounds.max);
        if (!root.TryGetComponent(out BoxCollider body)) body = root.AddComponent<BoxCollider>();
        body.center = bounds.center;
        body.size = bounds.size;
        body.isTrigger = false;
        var instanceFields = new SerializedObject(instance);
        instanceFields.FindProperty("definition").objectReferenceValue = definition;
        instanceFields.FindProperty("maxHealth").floatValue = 160f;
        instanceFields.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        if (!prefab) throw new InvalidOperationException(PrefabPath);
        var fields = new SerializedObject(definition);
        fields.FindProperty("trapId").stringValue = MagneticSelfRepairTrap.TrapId;
        fields.FindProperty("displayName").stringValue = "自修复磁暴塔";
        fields.FindProperty("prefab").objectReferenceValue = prefab;
        fields.FindProperty("cost").intValue = 60;
        fields.FindProperty("mountType").enumValueIndex = (int)TrapMountType.Ground;
        fields.FindProperty("footprintWidth").intValue = fields.FindProperty("footprintHeight").intValue = 4;
        fields.FindProperty("worldFootprint").vector2Value = new Vector2(4f, 4f);
        fields.FindProperty("installBoundsCenter").vector3Value = bounds.center;
        fields.FindProperty("installBoundsSize").vector3Value = bounds.size;
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void FinishGameplaySetup()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<TrapUpgradeCatalog>(TrapUpgradeCatalogAuthoring.CatalogPath);
        if (!catalog.Entries.Any(entry => entry.trapId == MagneticSelfRepairTrap.TrapId))
        {
            var fields = new SerializedObject(catalog);
            var entries = fields.FindProperty("entries");
            entries.arraySize++;
            entries.GetArrayElementAtIndex(entries.arraySize - 1).boxedValue = new TrapUpgradeCatalog.Entry
            {
                trapId = MagneticSelfRepairTrap.TrapId
            };
            fields.ApplyModifiedPropertiesWithoutUndo();
        }
        AssetDatabase.SaveAssets();
        TrapUpgradeCatalogAuthoring.ValidateAll();
        TrapSelectionMenuAuthoring.RegenerateMagneticSelfRepairIconBatch();
        Debug.Log("MR08_GAMEPLAY_BUILT");
    }

    private static Material MakeMaterial(string name, string shader = "Universal Render Pipeline/Lit")
    {
        string path = Art + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find(shader));
        AssetDatabase.CreateAsset(m,path);
        return m;
    }

    private static Material Glass(string name, Color body, Color light)
    {
        var m = MakeMaterial(name);
        m.SetColor("_BaseColor",body);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor",light);
        m.SetFloat("_Metallic",.32f);
        m.SetFloat("_Smoothness",.78f);
        EditorUtility.SetDirty(m);
        return m;
    }
}

[CustomEditor(typeof(MagneticSelfRepairPresentation))]
public sealed class MagneticSelfRepairArtInspector : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var art = (MagneticSelfRepairPresentation)target;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(!Application.isPlaying || !art.gameObject.scene.IsValid()))
        {
            EditorGUILayout.LabelField("Play Mode 美术预演", EditorStyles.boldLabel);
            if (GUILayout.Button("重播部署")) art.PlayDeployment();
            if (GUILayout.Button("向前放电")) art.PlayPulse(art.transform.TransformPoint(new Vector3(.45f,1f,3.2f)));
            if (GUILayout.Button("开始自修复")) art.SetRepairing(true);
            if (GUILayout.Button("恢复待机")) art.SetRepairing(false);
        }
    }
}

