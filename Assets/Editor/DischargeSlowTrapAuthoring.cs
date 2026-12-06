using System.IO;
using UnityEditor;
using UnityEngine;

public static class DischargeSlowTrapAuthoring
{
    private const string Model = "Assets/Models/DischargeSlowTrap/DischargeDeck.fbx";
    private const string Folder = "Assets/Models/DischargeSlowTrap";
    private const string Prefab = "Assets/Resources/DischargeSlowTrap.prefab";
    private const string DefinitionPath = "Assets/Resources/DischargeSlowTrap.asset";
    private const string MaterialPath = Folder + "/DischargeDeck.mat";
    private const string SignalMaterialPath = Folder + "/DischargeSignal.mat";
    private const string ArcMaterialPath = Folder + "/DischargeArc.mat";

    [MenuItem("Tools/塔防/生成放电减速陷阱")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (source == null) throw new FileNotFoundException("Export DS-04 DischargeDeck.fbx first.", Model);
        var modelImporter = (ModelImporter)AssetImporter.GetAtPath(Model);
        if (!modelImporter.preserveHierarchy)
        {
            modelImporter.preserveHierarchy = true;
            modelImporter.SaveAndReimport();
            source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        }

        SetTextureImport(Folder + "/DeckColor.png", false, false);
        SetTextureImport(Folder + "/DeckNormal.png", true, false);
        SetTextureImport(Folder + "/DeckMetal.png", false, true);

        Material surface = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (surface == null) surface = new Material(lit);
        surface.name = "DS04 Graphite Deck";
        surface.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/DeckColor.png"));
        surface.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/DeckNormal.png"));
        surface.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/DeckMetal.png"));
        surface.SetFloat("_Metallic", 0.72f);
        surface.EnableKeyword("_METALLICSPECGLOSSMAP");
        surface.EnableKeyword("_NORMALMAP");
        surface.SetFloat("_Smoothness", 0.68f);
        if (AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) == null)
            AssetDatabase.CreateAsset(surface, MaterialPath);
        else
            EditorUtility.SetDirty(surface);

        GameObject root = new GameObject("DS-04 Discharge Slow Trap");
        root.AddComponent<TrapInstance>();
        DischargeSlowTrapDeployment deployment = root.AddComponent<DischargeSlowTrapDeployment>();
        DischargeSlowTrapFeedback feedback = root.AddComponent<DischargeSlowTrapFeedback>();
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
        model.name = "Deck";
        model.transform.SetParent(root.transform, false);
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }

        SerializedObject feedbackData = new SerializedObject(feedback);
        AudioClip snap = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/DischargeSnap.wav");
        feedbackData.FindProperty("pulseClip").objectReferenceValue = snap;
        feedbackData.ApplyModifiedPropertiesWithoutUndo();

        for (int zone = 0; zone < 4; zone++)
        {
            float x = zone % 2 == 0 ? -0.46f : 0.46f;
            float z = zone < 2 ? -0.46f : 0.46f;
            GameObject glow = new GameObject("Zone Glow " + zone.ToString("00"));
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(x, 0.062f, z);
            glow.AddComponent<MeshFilter>();
            glow.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Material emissive = new Material(lit) { name = "DS04 Zone " + zone.ToString("00") + " Emission" };
            emissive.color = new Color(0.12f, 0.57f, 1f, 0.3f);
            emissive.EnableKeyword("_EMISSION");
            emissive.SetColor("_EmissionColor", new Color(0.01f, 0.08f, 0.18f));
            emissive.SetFloat("_Surface", 1f);
            emissive.SetFloat("_Blend", 2f);
            emissive.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            emissive.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            emissive.SetFloat("_ZWrite", 0f);
            emissive.renderQueue = 3000;
            string materialAsset = Folder + "/Zone" + zone.ToString("00") + ".mat";
            AssetDatabase.CreateAsset(emissive, AssetDatabase.GenerateUniqueAssetPath(materialAsset));
            glow.GetComponent<Renderer>().sharedMaterial = emissive;
            Light indicator = new GameObject("Zone " + zone.ToString("00") + " Active Light").AddComponent<Light>();
            indicator.transform.SetParent(root.transform, false);
            indicator.transform.localPosition = new Vector3(x * 0.77f, 0.10f, z * 0.77f);
            indicator.color = new Color(0.28f, 0.72f, 1f);
            indicator.intensity = 0.12f;
            indicator.range = 0.38f;
            indicator.shadows = LightShadows.None;
            AddArcs(root.transform, zone, x, z, zone % 2 == 0 ? -1f : 1f);
        }
        AddStatusLamp(root.transform, 0, -0.77f, 0.77f);
        AddStatusLamp(root.transform, 1, 0.77f, -0.77f);
        ConfigureGameplay(root);

        Transform[] transforms = model.GetComponentsInChildren<Transform>(true);
        int covers = 0;
        foreach (Transform child in transforms)
            if (child.name.StartsWith("Shutter")) covers++;
        if (covers != 16) Debug.LogWarning("DS04 expected 16 electrode cover leaves, found " + covers + ".");
        root.transform.localScale = Vector3.one;
        PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        Object.DestroyImmediate(root);
        SetDefinition(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        TrapSelectionMenuAuthoring.RegenerateDischargeSlowIconBatch();
        Debug.Log("DISCHARGE_SLOW_TRAP_BUILD_PASS: " + Prefab);
    }

    public static void UpdateGameplayPrefab()
    {
        using (var prefab = new PrefabUtility.EditPrefabContentsScope(Prefab))
            ConfigureGameplay(prefab.prefabContentsRoot);
        SetDefinition(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
        AssetDatabase.SaveAssets();
        Validate();
    }

    private static void ConfigureGameplay(GameObject root)
    {
        var instance = new SerializedObject(root.GetComponent<TrapInstance>());
        instance.FindProperty("ignoreEnemyTargeting").boolValue = true;
        instance.ApplyModifiedPropertiesWithoutUndo();

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Mesh quadMesh = quad.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(quad);
        for (int zone = 0; zone < 4; zone++)
        {
            Transform glow = root.transform.Find("Zone Glow " + zone.ToString("00"));
            glow.localRotation = Quaternion.Euler(90f, 0f, 0f);
            glow.localScale = new Vector3(0.69f, 0.69f, 1f);
            glow.GetComponent<MeshFilter>().sharedMesh = quadMesh;
            glow.GetComponent<MeshRenderer>().enabled = false;
            Light light = root.transform.Find("Zone " + zone.ToString("00") + " Active Light").GetComponent<Light>();
            light.intensity = 0f;
        }

        Material arc = LoadOrCreateMaterial(ArcMaterialPath, "Universal Render Pipeline/Particles/Unlit");
        arc.SetColor("_BaseColor", new Color(0.52f, 0.82f, 1f, 0.9f));
        arc.EnableKeyword("_EMISSION");
        arc.SetColor("_EmissionColor", new Color(0.34f, 1.1f, 2f));
        EditorUtility.SetDirty(arc);
        foreach (ParticleSystemRenderer renderer in root.GetComponentsInChildren<ParticleSystemRenderer>())
            renderer.sharedMaterial = arc;

        Material signal = LoadOrCreateMaterial(SignalMaterialPath, "Universal Render Pipeline/Lit");
        signal.SetColor("_BaseColor", new Color(0.16f, 0.52f, 0.69f));
        signal.EnableKeyword("_EMISSION");
        signal.SetColor("_EmissionColor", new Color(0.20f, 1.05f, 1.5f));
        EditorUtility.SetDirty(signal);
        for (int group = 0; group < 2; group++)
        for (int segment = 0; segment < 4; segment++)
        {
            string name = DischargeSlowTrapFeedback.LevelIndicatorName(group, segment);
            Transform indicator = root.transform.Find(name);
            if (indicator == null)
            {
                indicator = new GameObject(name).transform;
                indicator.SetParent(root.transform, false);
                indicator.gameObject.AddComponent<MeshFilter>();
                indicator.gameObject.AddComponent<MeshRenderer>();
            }
            float side = group == 0 ? 1f : -1f;
            indicator.localPosition = new Vector3(side * (0.61f + 0.039f * segment), 0.063f, -side * 0.925f);
            indicator.localRotation = Quaternion.Euler(90f, 0f, 0f);
            indicator.localScale = new Vector3(0.016f, 0.035f, 1f);
            indicator.GetComponent<MeshFilter>().sharedMesh = quadMesh;
            MeshRenderer renderer = indicator.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = signal;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.enabled = false;
        }
    }

    private static Material LoadOrCreateMaterial(string path, string shaderName)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(shaderName));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static void Validate()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        TrapDefinition definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(DefinitionPath);
        if (prefab == null || definition == null || definition.Prefab != prefab)
            throw new System.InvalidOperationException("DS-04 prefab and trap definition are not linked.");
        if (definition.Footprint != new Vector2Int(2, 2)
            || definition.WorldFootprint != new Vector2(2f, 2f)
            || !definition.WalkableFloorTrap || definition.SplashAffectsGround || definition.SplashAffectsFlying)
            throw new System.InvalidOperationException("DS-04 placement footprint or target flags are incorrect.");
        if (prefab.GetComponent<DischargeSlowTrapDeployment>() == null
            || prefab.GetComponent<DischargeSlowTrapFeedback>() == null
            || prefab.GetComponent<TrapInstance>() == null
            || prefab.GetComponent<TrapInstance>().CanBeTargetedByEnemies)
            throw new System.InvalidOperationException("DS-04 runtime components are missing.");

        int covers = 0;
        foreach (Transform item in prefab.GetComponentsInChildren<Transform>(true))
            if (item.name.StartsWith("Shutter")) covers++;
        ParticleSystem[] arcs = prefab.GetComponentsInChildren<ParticleSystem>(true);
        if (covers != 16 || arcs.Length != 16)
            throw new System.InvalidOperationException("DS-04 electrode covers or arc channels are incomplete. Covers="
                + covers + ", arcs=" + arcs.Length + ".");
        for (int zone = 0; zone < 4; zone++)
            if (prefab.transform.Find("Zone Glow " + zone.ToString("00"))?.GetComponent<MeshFilter>().sharedMesh == null)
                throw new System.InvalidOperationException("DS-04 zone glow is missing: " + zone);
        foreach (ParticleSystem arc in arcs)
            if (arc.GetComponent<ParticleSystemRenderer>().sharedMaterial == null)
                throw new System.InvalidOperationException("DS-04 arc material is missing.");
        for (int group = 0; group < 2; group++)
        for (int segment = 0; segment < 4; segment++)
            if (prefab.transform.Find(DischargeSlowTrapFeedback.LevelIndicatorName(group, segment))
                ?.GetComponent<MeshFilter>().sharedMesh == null)
                throw new System.InvalidOperationException("DS-04 level indicator is missing.");

        Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Models/TrapMenu/Icons/discharge-slow.png");
        if (icon == null || definition.MenuIcon != icon)
            throw new System.InvalidOperationException("DS-04 trap menu icon is not linked.");

        Bounds bounds = default;
        bool hasBounds = false;
        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer) continue;
            Bounds local = renderer.bounds;
            if (!hasBounds) { bounds = local; hasBounds = true; }
            else bounds.Encapsulate(local);
        }
        Vector3 size = bounds.size;
        if (!hasBounds || Mathf.Abs(size.x - 1.96f) > 0.06f || Mathf.Abs(size.z - 1.96f) > 0.06f)
            throw new System.InvalidOperationException("DS-04 visual footprint is outside its authored 1.96 m bounds: " + size);
        Debug.Log("DISCHARGE_SLOW_TRAP_VALIDATION_PASS: " + covers
            + " covers, " + arcs.Length + " arc emitters, bounds=" + size + ", icon=" + AssetDatabase.GetAssetPath(icon));
    }

    private static void SetDefinition(GameObject prefabAsset)
    {
        TrapDefinition definition = AssetDatabase.LoadAssetAtPath<TrapDefinition>(DefinitionPath);
        bool created = definition == null;
        if (created) definition = ScriptableObject.CreateInstance<TrapDefinition>();
        SerializedObject settings = new SerializedObject(definition);
        settings.FindProperty("trapId").stringValue = "discharge-slow";
        settings.FindProperty("displayName").stringValue = "放电减速陷阱";
        settings.FindProperty("prefab").objectReferenceValue = prefabAsset;
        settings.FindProperty("footprintWidth").intValue = 2;
        settings.FindProperty("footprintHeight").intValue = 2;
        settings.FindProperty("walkableFloorTrap").boolValue = true;
        settings.FindProperty("mountType").enumValueIndex = (int)TrapMountType.Ground;
        settings.FindProperty("worldFootprint").vector2Value = new Vector2(2f, 2f);
        settings.FindProperty("installBoundsCenter").vector3Value = new Vector3(0f, 0.03f, 0f);
        settings.FindProperty("installBoundsSize").vector3Value = new Vector3(1.96f, 0.06f, 1.96f);
        settings.FindProperty("splashAffectsGround").boolValue = false;
        settings.FindProperty("splashAffectsFlying").boolValue = false;
        if (created) settings.FindProperty("cost").intValue = TrapDefinition.DefaultCost;
        settings.ApplyModifiedPropertiesWithoutUndo();
        if (created) AssetDatabase.CreateAsset(definition, DefinitionPath);
        else EditorUtility.SetDirty(definition);
    }

    private static void SetTextureImport(string path, bool normal, bool linear)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !linear && !normal;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
    }

    private static void AddStatusLamp(Transform parent, int index, float x, float z)
    {
        Light lamp = new GameObject("Status Lamp " + index.ToString("00")).AddComponent<Light>();
        lamp.transform.SetParent(parent, false);
        lamp.transform.localPosition = new Vector3(x, 0.10f, z);
        lamp.color = new Color(0.25f, 0.70f, 1f);
        lamp.intensity = 0.14f;
        lamp.range = 0.3f;
        lamp.shadows = LightShadows.None;
    }

    private static void AddArcs(Transform parent, int zone, float x, float z, float axis)
    {
        for (int pair = 0; pair < 2; pair++)
        for (int leap = 0; leap < 2; leap++)
        {
            GameObject arc = new GameObject("Arc Zone " + zone.ToString("00") + " Pair " + pair);
            arc.transform.SetParent(parent, false);
            arc.transform.localPosition = new Vector3(x + axis * (pair == 0 ? -0.116f : 0.116f), 0.064f, z);
            var system = arc.AddComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.035f, 0.13f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.24f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
            main.startColor = new Color(0.56f, 0.86f, 1f, 0.92f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.position = new Vector3(0f, 0f, (leap == 0 ? -0.19f : 0.19f));
            shape.rotation = new Vector3(90f, 0f, 0f);
            shape.scale = new Vector3(0.024f, 0.01f, 0.01f);
            var renderer = arc.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }
    }

}
