using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class FlamethrowerFlameJetAuthoring
{
    public const string EffectPath = "Assets/Prefabs/Effects/FlamethrowerFlameJet.prefab";
    private const string Art = "Assets/Models/Flamethrower/FlameJet/";

    // A loose ParticleSystem can be previewed with Unity's particle overlay.
    // Opening the whole prefab should also show the assembled stream immediately.
    [InitializeOnLoadMethod]
    private static void RegisterPrefabPreview()
    {
        PrefabStage.prefabStageOpened += OpenPreview;
        PrefabStage.prefabStageClosing += ClosePreview;
        EditorApplication.delayCall += () => OpenPreview(PrefabStageUtility.GetCurrentPrefabStage());
    }

    private static ParticleSystem preview;
    private static double previewTime;

    private static void OpenPreview(PrefabStage stage)
    {
        if (stage == null || stage.assetPath != EffectPath || EditorApplication.isPlayingOrWillChangePlaymode) return;
        preview = stage.prefabContentsRoot.GetComponent<FlamethrowerFlameJet>()?.Stream;
        if (!preview) return;
        preview.Simulate(.75f, true, true, false);
        previewTime = EditorApplication.timeSinceStartup;
        EditorApplication.update -= AdvancePreview;
        EditorApplication.update += AdvancePreview;
        SceneView.RepaintAll();
    }

    private static void ClosePreview(PrefabStage stage)
    {
        if (stage.assetPath != EffectPath) return;
        EditorApplication.update -= AdvancePreview;
        preview = null;
    }

    private static void AdvancePreview()
    {
        if (!preview || EditorApplication.isPlayingOrWillChangePlaymode) return;
        double now = EditorApplication.timeSinceStartup;
        float step = (float)(now - previewTime);
        if (step < 1f / 30f) return;
        previewTime = now;
        preview.Simulate(Mathf.Min(step, .1f), true, false, false);
        SceneView.RepaintAll();
    }

    [MenuItem("Tools/塔防/生成火焰喷射器独立火焰")]
    public static void Build()
    {
        GameObject effect = BuildEffect();
        string path = FlamethrowerTrapAuthoring.PrefabPath;
        using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            Attach(scope.prefabContentsRoot, effect);
        AssetDatabase.SaveAssets();
        Debug.Log("FW19 flame jet saved and mounted: " + EffectPath);
    }

    public static void Attach(GameObject trap, GameObject effect = null)
    {
        var mount = trap.transform.Find("Flame Origin/Spray Fx");
        if (!mount) throw new InvalidOperationException("FW-19 Spray Fx mount missing");
        if (!effect) effect = AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath);
        if (!effect) effect = BuildEffect();
        var existing = mount.GetComponentInChildren<FlamethrowerFlameJet>(true);
        if (!existing)
        {
            var nested = (GameObject)PrefabUtility.InstantiatePrefab(effect, mount);
            existing = nested.GetComponent<FlamethrowerFlameJet>();
        }
        var settings = new SerializedObject(trap.GetComponent<FlamethrowerFeedback>());
        settings.FindProperty("flameJet").objectReferenceValue = existing;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static GameObject BuildEffect()
    {
        Material fire = MakeMaterial("Fire", "TurbulentFlame", false);
        Material glow = MakeMaterial("Incandescence", "TurbulentFlame", true);
        Material soot = MakeMaterial("Smoke", "SootWisp", false);
        Material glint = MakeMaterial("Glint", "Cinder", true);
        Material pilotVeil = MakeMaterial("Pilot", "PilotVeil", true);
        var root = new GameObject("FlamethrowerFlameJet");
        try
        {
            // Distances here describe the standalone VFX. The mounted stream scales
            // its travel to the actual open nozzle-to-boundary distance on ignition.
            const float span = FlamethrowerFlameJet.AuthoredReach;
            var body = Layer("Rolling flame", root.transform, fire, 46, span * 1.73f, .48f, .55f, 1.0f, 1.32f, 2.7f);
            Flipbook(body);
            Stretch(body, 1.55f, .017f);
            Grow(body, .19f, .78f, 1.47f);
            Tint(body, Color.white, new Color(1f,.88f,.74f), new Color(.72f,.40f,.29f), .19f, .92f);
            Turbulence(body, .26f);

            var mantle = Layer("Luminous folds", body.transform, glow, 35, span * 1.88f, .22f, .42f, .64f, .97f, 2.9f);
            Flipbook(mantle);
            Stretch(mantle, 1.85f, .012f);
            Grow(mantle, .18f, .74f, 1.18f);
            Tint(mantle, new Color(1f,.88f,.66f), new Color(1f,.95f,.74f), new Color(1f,.66f,.24f), .22f, .92f);
            Turbulence(mantle, .16f);

            var core = Layer("Blue pilot core", body.transform, pilotVeil, 76, span * 1.70f, .072f, .111f, .16f, .27f, 1.25f);
            Stretch(core, 2.35f, .010f);
            Grow(core, .54f, .86f, 1.18f);
            Tint(core, new Color(.12f,.33f,1f), new Color(.32f,.62f,1f), new Color(.94f,.84f,.56f), .89f, .90f);
            core.GetComponent<ParticleSystemRenderer>().sortingOrder = 1;

            var tongues = Layer("Detached tongues", body.transform, fire, 18, span * 1.74f, .46f, .56f, .44f, .85f, 5.4f);
            Flipbook(tongues);
            Stretch(tongues, 2.18f, .018f);
            Grow(tongues, .19f, .85f, 1.22f);
            Tint(tongues, Color.white, new Color(1f,.89f,.66f), new Color(.94f,.54f,.24f), .09f, .88f);
            Turbulence(tongues, .62f);

            var haze = Layer("Trailing soot", body.transform, soot, 13, span * 1.12f, .60f, .84f, .72f, 1.28f, 3.9f);
            Grow(haze, .28f, .85f, 1.45f);
            Tint(haze, new Color(.44f,.32f,.25f), new Color(.32f,.27f,.26f), new Color(.23f,.23f,.24f), 0f, .31f);
            Lift(haze, .72f);
            Turbulence(haze, .27f);
            haze.GetComponent<ParticleSystemRenderer>().sortingOrder = -1;

            var embers = Layer("Carried embers", body.transform, glint, 25, span * 1.51f, .27f, .62f, .040f, .082f, 8.2f);
            Stretch(embers, 2.0f, .012f);
            Tint(embers, new Color(1f,.92f,.55f), new Color(1f,.68f,.22f), new Color(.9f,.24f,.07f), .85f, 1f);
            Turbulence(embers, .43f);
            embers.GetComponent<ParticleSystemRenderer>().sortingOrder = 1;

            var pilot = Layer("Ignition at outlet", root.transform, glint, 110, 1.6f, .065f, .13f, .08f, .18f, 11f);
            Tint(pilot, new Color(.30f,.51f,1f), new Color(1f,.84f,.43f), new Color(1f,.38f,.06f), .90f, 1f);
            Stretch(pilot, 1.32f, .024f);
            var exhaust = Layer("Cooling wisp", root.transform, soot, 8, .49f, .58f, 1.16f, .18f, .36f, 12f);
            Grow(exhaust, .52f, .86f, 1.44f);
            Tint(exhaust, new Color(.50f,.42f,.39f), new Color(.42f,.39f,.38f), new Color(.32f,.31f,.31f), .15f, .37f);
            Lift(exhaust, .8f);

            var jet = new SerializedObject(root.AddComponent<FlamethrowerFlameJet>());
            jet.FindProperty("ignition").objectReferenceValue = pilot;
            jet.FindProperty("stream").objectReferenceValue = body;
            jet.FindProperty("exhaust").objectReferenceValue = exhaust;
            jet.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EffectPath, out bool ok);
            return ok && prefab ? prefab : throw new IOException("Failed to save " + EffectPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Material MakeMaterial(string name, string image, bool additive)
    {
        string texPath = Art + image + ".png";
        var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (!importer) throw new FileNotFoundException(texPath);
        var compression = TextureImporterCompression.CompressedHQ;
        if (!importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp ||
            importer.textureCompression != compression || importer.maxTextureSize != 2048)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = compression;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
        string path = Art + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", additive ? 2f : 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static ParticleSystem Layer(string name, Transform parent, Material material,
        int rate, float speed, float lifeMin, float lifeMax, float sizeMin, float sizeMax, float angle)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startSpeed = speed;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.maxParticles = Mathf.CeilToInt(rate * lifeMax) + 6;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        var emission = ps.emission;
        emission.rateOverTime = rate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = .046f;
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.maxParticleSize = 1f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        return ps;
    }

    private static void Flipbook(ParticleSystem ps)
    {
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = sheet.numTilesY = 8;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, .999f);
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, .999f));
    }

    private static void Stretch(ParticleSystem ps, float length, float velocity)
    {
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = length;
        r.velocityScale = velocity;
        r.freeformStretching = true;
    }

    private static void Grow(ParticleSystem ps, float initial, float middle, float end)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0, initial), new Keyframe(.34f, middle), new Keyframe(1, end)));
    }

    private static void Tint(ParticleSystem ps, Color start, Color middle, Color end, float initialAlpha, float peakAlpha)
    {
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(start, 0), new GradientColorKey(middle, .47f),
                new GradientColorKey(end, 1) },
            new[] { new GradientAlphaKey(initialAlpha, 0), new GradientAlphaKey(peakAlpha, .48f),
                new GradientAlphaKey(peakAlpha * .83f, .79f), new GradientAlphaKey(0, 1) });
        var module = ps.colorOverLifetime;
        module.enabled = true;
        module.color = gradient;
    }

    private static void Lift(ParticleSystem ps, float speed)
    {
        var drift = ps.velocityOverLifetime;
        drift.enabled = true;
        drift.space = ParticleSystemSimulationSpace.World;
        drift.y = speed;
    }

    private static void Turbulence(ParticleSystem ps, float strength)
    {
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = strength;
        noise.frequency = .9f;
        noise.scrollSpeed = .56f;
    }
}
