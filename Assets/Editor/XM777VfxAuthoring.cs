using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Builds the editable, self-contained XM777 particle effect prefabs.</summary>
public static class XM777VfxAuthoring
{
    public const string EffectsFolder = "Assets/Prefabs/Effects";
    public const string MuzzlePrefabPath = EffectsFolder + "/XM777_Muzzle.prefab";
    public const string RailMuzzlePrefabPath = EffectsFolder + "/RG777_Muzzle.prefab";
    public const string ImpactPrefabPath = EffectsFolder + "/XM777_Impact.prefab";

    private const string TextureFolder = EffectsFolder + "/Textures";
    private const string MaterialFolder = EffectsFolder + "/Materials";
    private const string SoftTexturePath = TextureFolder + "/XM777_SoftParticle.png";
    private const string FlameMaterialPath = MaterialFolder + "/XM777_Flame.mat";
    private const string SmokeMaterialPath = MaterialFolder + "/XM777_Smoke.mat";

    [MenuItem("Tools/塔防/生成 XM777 特效预制体")]
    public static void CreateEffects()
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(EffectsFolder);
        EnsureFolder(TextureFolder);
        EnsureFolder(MaterialFolder);

        CreateTextureIfMissing(SoftTexturePath);
        AssetDatabase.Refresh();

        Texture2D soft = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftTexturePath);
        Material flame = CreateMaterial(FlameMaterialPath, soft, new Color(1f, 0.66f, 0.34f, 1f));
        Material smoke = CreateMaterial(SmokeMaterialPath, soft, new Color(0.3f, 0.29f, 0.27f, 0.72f));

        CreateMuzzlePrefab(flame, smoke);
        CreateImpactPrefab();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("XM777_VFX_GENERATED: muzzle flame/smoke and impact fire/smoke/shockwave prefabs are ready.");
    }

    public static void CreateEffectsBatch() => CreateEffects();

    public static GameObject LoadMuzzlePrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(MuzzlePrefabPath);

    public static GameObject LoadImpactPrefab() => AssetDatabase.LoadAssetAtPath<GameObject>(ImpactPrefabPath);

    private static void CreateMuzzlePrefab(Material flame, Material smoke)
    {
        GameObject root = new GameObject("XM777 Muzzle FX");
        try
        {
            root.AddComponent<XM777VfxPlayback>();
            AddBurst(root.transform, "Muzzle Flash", flame, ParticleSystemRenderMode.Stretch,
                new Color(1f, 0.78f, 0.46f, 0.94f), new Color(0.75f, 0.15f, 0.025f, 0f),
                0.16f, 0.25f, 0.1f, 0.38f, 13f, 12, 15f, false, false);
            AddBurst(root.transform, "Muzzle Smoke", smoke, ParticleSystemRenderMode.Billboard,
                new Color(0.32f, 0.3f, 0.27f, 0.62f), new Color(0.15f, 0.14f, 0.13f, 0f),
                1.15f, 0.25f, 0.38f, 0.95f, 22f, 14, 2.4f, true, true);
            PrefabUtility.SaveAsPrefabAsset(root, MuzzlePrefabPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    // Share the project's textured smoke sprites and chipped-metal mesh with the missile effects.
    private const string ParticleAssets = "Assets/Models/DualMissileExhaust/";

    [MenuItem("Tools/塔防/生成 RG777 炮口特效")]
    public static void CreateRailMuzzle()
    {
        Material glow = LoadParticleAsset<Material>("Materials/AirburstIncandescence.mat");
        Material smoke = LoadParticleAsset<Material>("Materials/AirburstSoot.mat");
        var root = new GameObject("RG777 Muzzle FX");
        try
        {
            var playback = root.AddComponent<XM777VfxPlayback>();
            var lightObject = new GameObject("Muzzle Light");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = Vector3.forward * 0.22f;
            var light = lightObject.AddComponent<Light>();
            light.color = new Color(1f, 0.86f, 0.68f);
            light.range = 5f;
            light.intensity = 4f;
            light.enabled = false;
            var serialized = new SerializedObject(playback);
            serialized.FindProperty("flashLight").objectReferenceValue = light;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // All cones emit along local +Z, the same axis as the authored bore.
            var core = AddBurst(root.transform, "White Hot Core", glow, ParticleSystemRenderMode.Billboard,
                Color.white, new Color(1f, 0.79f, 0.46f, 0f), 0.065f, 0.08f,
                0.42f, 0.62f, 6f, 14, 22f, false, true);
            core.GetComponent<ParticleSystemRenderer>().sortingFudge = 1f;
            var flare = AddBurst(root.transform, "Incandescent Plume", glow, ParticleSystemRenderMode.Billboard,
                new Color(1f, 0.80f, 0.48f), new Color(1f, 0.36f, 0.08f, 0f),
                0.12f, 0.12f, 0.36f, 0.82f, 13f, 20, 18f, false, true);
            var flareMain = flare.main;
            flareMain.startColor = Color.white;
            flareMain.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            flareMain.startSpeed = new ParticleSystem.MinMaxCurve(4f, 24f);
            var flareEmission = flare.emission;
            flareEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14), new ParticleSystem.Burst(0.028f, 6) });

            var sparks = AddBurst(root.transform, "Cooling Sparks", glow, ParticleSystemRenderMode.Stretch,
                new Color(1f, 0.83f, 0.53f), new Color(0.75f, 0.25f, 0.055f, 0f),
                0.28f, 0.1f, 0.026f, 0.055f, 18f, 16, 15f, false, true);
            var sparkMain = sparks.main;
            sparkMain.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            sparkMain.gravityModifier = 0.9f;
            var streaks = sparks.GetComponent<ParticleSystemRenderer>();
            streaks.lengthScale = 1.8f;
            streaks.velocityScale = 0.025f;

            var plume = AddBurst(root.transform, "Rolling Vapour", smoke, ParticleSystemRenderMode.Billboard,
                new Color(0.91f, 0.86f, 0.78f, 0.90f), new Color(0.57f, 0.59f, 0.60f, 0f),
                1.2f, 0.12f, 0.65f, 1.35f, 15f, 32, 8f, true, true);
            var plumeMain = plume.main;
            plumeMain.startColor = Color.white;
            plumeMain.startDelay = 0.026f;
            plumeMain.startSpeed = new ParticleSystem.MinMaxCurve(2f, 10f);
            plumeMain.startLifetime = new ParticleSystem.MinMaxCurve(0.70f, 1.20f);
            plumeMain.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            ConfigureBillows(plume, 4f);
            if (PrefabUtility.SaveAsPrefabAsset(root, RailMuzzlePrefabPath) == null)
                throw new System.InvalidOperationException("Failed to save RG777 muzzle effect.");
        }
        finally { Object.DestroyImmediate(root); }
        RG777BranchAuthoring.WireBranchAdapterIfAvailable();
    }

    public static void CreateImpactPrefab()
    {
        Material soot = LoadParticleAsset<Material>("Materials/AirburstSoot.mat");
        Material fire = LoadParticleAsset<Material>("Materials/AirburstIncandescence.mat");
        Material metal = LoadParticleAsset<Material>("Materials/AirburstFlakes.mat");
        Material front = LoadParticleAsset<Material>("Materials/AirburstFront.mat");
        Mesh shard = LoadParticleAsset<Mesh>("AirburstFlake.asset");

        GameObject root = new GameObject("XM777 Impact FX");
        try
        {
            XM777VfxPlayback playback = root.AddComponent<XM777VfxPlayback>();
            var flash = ImpactBurst(root.transform, "Impact Flash", fire, 6, 0.13f, 3f,
                1.25f, 2.1f, 75f, new Color(1f, 0.93f, 0.72f), new Color(1f, 0.32f, 0.06f, 0f));
            flash.GetComponent<ParticleSystemRenderer>().sortingFudge = 1f;

            var fragments = ImpactBurst(root.transform, "Tumbling Fragments", metal, 32, 0.84f, 11f,
                0.07f, 0.21f, 76f, new Color(0.48f, 0.42f, 0.34f), new Color(0.16f, 0.14f, 0.12f, 0f));
            var shardRenderer = fragments.GetComponent<ParticleSystemRenderer>();
            shardRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            shardRenderer.mesh = shard;
            var shardMain = fragments.main;
            shardMain.gravityModifier = 1.4f;
            shardMain.startRotation3D = true;
            shardMain.startRotationX = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
            var tumble = fragments.rotationOverLifetime;
            tumble.enabled = true;
            tumble.separateAxes = true;
            tumble.x = new ParticleSystem.MinMaxCurve(-13f, 12f);
            tumble.y = new ParticleSystem.MinMaxCurve(-9f, 10f);
            tumble.z = new ParticleSystem.MinMaxCurve(-7f, 8f);
            var shardSize = fragments.sizeOverLifetime;
            shardSize.enabled = false;

            var plume = ImpactBurst(root.transform, "Impact Smoke", soot, 21, 1.85f, 4.2f,
                1.15f, 2.25f, 45f, new Color(0.28f, 0.24f, 0.20f, 0.96f), new Color(0.54f, 0.50f, 0.46f, 0f));
            ConfigureBillows(plume, 1.5f);
            var smokeMain = plume.main;
            smokeMain.startDelay = 0.045f;

            var ejecta = ImpactBurst(root.transform, "Dust Jets", soot, 15, 0.48f, 6.8f,
                0.26f, 0.54f, 63f, new Color(0.40f, 0.34f, 0.27f, 0.91f), new Color(0.55f, 0.50f, 0.43f, 0f));
            var jets = ejecta.GetComponent<ParticleSystemRenderer>();
            jets.renderMode = ParticleSystemRenderMode.Stretch;
            jets.velocityScale = 0.13f;
            jets.lengthScale = 1.8f;

            Transform ground = new GameObject("Ground Shockwave").transform;
            ground.SetParent(root.transform, false);
            var wave = ImpactBurst(ground, "Pressure Front", front, 1, 0.28f, 0f,
                1f, 1f, 0f, new Color(0.93f, 0.89f, 0.82f, 0.70f), new Color(0.72f, 0.66f, 0.57f, 0f));
            wave.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var waveShape = wave.shape;
            waveShape.enabled = false;
            var waveRenderer = wave.GetComponent<ParticleSystemRenderer>();
            waveRenderer.alignment = ParticleSystemRenderSpace.Local;
            var waveSize = wave.sizeOverLifetime;
            waveSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f, 18f, 18f), new Keyframe(1f, 12f, 5f, 5f)));

            var skirt = ImpactBurst(ground, "Swept Dust", soot, 55, 0.88f, 7.5f,
                0.7f, 1.35f, 0f, new Color(0.61f, 0.52f, 0.41f, 0.75f), new Color(0.64f, 0.59f, 0.52f, 0f));
            var skirtShape = skirt.shape;
            skirtShape.shapeType = ParticleSystemShapeType.Circle;
            skirtShape.radius = 0.32f;
            skirtShape.radiusThickness = 0f;
            skirt.transform.localPosition = Vector3.up * 0.08f;
            var dustMain = skirt.main;
            dustMain.startRotation = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            dustMain.startSize3D = true;
            dustMain.startSizeX = new ParticleSystem.MinMaxCurve(1.25f, 2f);
            dustMain.startSizeY = new ParticleSystem.MinMaxCurve(0.52f, 0.95f);
            skirt.GetComponent<ParticleSystemRenderer>().pivot = new Vector3(0f, 0.35f, 0f);
            ConfigureBillows(skirt, 2.3f);

            var serialized = new SerializedObject(playback);
            serialized.FindProperty("groundWave").objectReferenceValue = ground;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.SaveAsPrefabAsset(root, ImpactPrefabPath) == null)
                throw new System.InvalidOperationException("Failed to save XM777 impact effect.");
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static T LoadParticleAsset<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(ParticleAssets + path);
        if (asset == null) throw new FileNotFoundException("Missing impact particle asset", ParticleAssets + path);
        return asset;
    }

    internal static ParticleSystem ImpactBurst(Transform parent, string name, Material material, short count,
        float lifetime, float speed, float minSize, float maxSize, float angle, Color start, Color end)
    {
        var system = AddBurst(parent, name, material, ParticleSystemRenderMode.Billboard,
            start, end, lifetime, 0.1f, minSize, maxSize, angle, count, speed, false, true);
        system.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var main = system.main;
        main.startColor = Color.white; // Gradient supplies the tint and opacity once.
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.78f, lifetime);
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        return system;
    }

    internal static void ConfigureBillows(ParticleSystem system, float drag)
    {
        var limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = drag;
        limit.multiplyDragByParticleSize = false;
        limit.multiplyDragByParticleVelocity = false;
        var size = system.sizeOverLifetime;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.38f, 1f, 1.7f));
        var noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.34f;
        noise.frequency = 0.7f;
        noise.scrollSpeed = 0.3f;
        var roll = system.rotationOverLifetime;
        roll.enabled = true;
        roll.z = new ParticleSystem.MinMaxCurve(-0.65f, 0.65f);
    }

    private static ParticleSystem AddBurst(Transform parent, string name, Material material,
        ParticleSystemRenderMode renderMode, Color startColor, Color endColor,
        float lifetime, float duration, float minSize, float maxSize, float coneAngle,
        short count, float speed, bool risingSmoke, bool worldSpace)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.SetActive(false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.stopAction = ParticleSystemStopAction.None;
        main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.startLifetime = lifetime;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.68f, speed * 1.32f);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = startColor;
        main.maxParticles = Mathf.Max(count + 4, 8);

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.07f;
        shape.radiusThickness = 0.8f;
        ConfigureColorAndSize(ps, startColor, endColor);
        if (risingSmoke)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            velocity.y = new ParticleSystem.MinMaxCurve(0.3f, 1.15f);
        }

        ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = renderMode;
        renderer.sharedMaterial = material;
        renderer.alignment = ParticleSystemRenderSpace.View;
        renderer.allowRoll = true;
        renderer.receiveShadows = false;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(true);
        return ps;
    }

    private static void ConfigureColorAndSize(ParticleSystem ps, Color start, Color end)
    {
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(end.a, 1f) });
        color.color = gradient;
        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.12f)));
    }

    private static Material CreateMaterial(string path, Texture2D texture, Color tint)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Universal Render Pipeline/Unlit")
            ?? Shader.Find("Particles/Standard Unlit");
        if (shader == null) throw new System.InvalidOperationException("No supported particle shader was found.");
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
        if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void CreateTextureIfMissing(string path)
    {
        if (File.Exists(path)) return;
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        texture.name = Path.GetFileNameWithoutExtension(path);
        Color[] pixels = new Color[size * size];
        float center = (size - 1f) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x - center) / center;
            float dy = (y - center) / center;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float alpha = Mathf.Pow(Mathf.Clamp01(1f - radius), 1.8f);
            pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = false;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }
}
