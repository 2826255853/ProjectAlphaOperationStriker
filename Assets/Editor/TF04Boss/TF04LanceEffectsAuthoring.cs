using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class TF04LanceEffectsAuthoring
{
    private const string Art = "Assets/Models/ThunderFoundryBoss/";
    private const string SharedParticles = "Assets/Models/DualMissileExhaust/Materials/";
    private const string BurstPath = Art + "TF04MuzzleDischarge.prefab";

    internal static void Attach(GameObject boss, Transform model)
    {
        TF04LanceBurst burst = AssetDatabase.LoadAssetAtPath<TF04LanceBurst>(BurstPath);
        if (!burst) burst = BuildDischarge();

        Transform[] parts = model.GetComponentsInChildren<Transform>(true);
        Transform pitch = parts.Single(part => part.name == "InductionLance_Pitch");
        Bounds tip = parts.Single(part => part.name == "InductionLance_L_TipWearPlate").GetComponent<Renderer>().bounds;
        Bounds otherTip = parts.Single(part => part.name == "InductionLance_R_TipWearPlate").GetComponent<Renderer>().bounds;
        // Prefab assembly takes place in the neutral +Z pose, before any pitch animation.
        Vector3 bore = model.forward;
        Vector3 mouth = (tip.center + otherTip.center) * .5f;
        Vector3 muzzlePosition = new Vector3(mouth.x, mouth.y, Mathf.Max(tip.max.z, otherTip.max.z) + .065f);
        Transform muzzle = AddChild(pitch, "Main Cannon Muzzle", muzzlePosition, model.rotation);

        AudioSource charge = AddChild(pitch, "Induction Charge Audio",
            Vector3.Lerp(pitch.position, muzzlePosition, .47f), model.rotation).gameObject.AddComponent<AudioSource>();
        ConfigureAudio(charge, Load<AudioClip>(Art + "TF04Charge.wav"), .79f, 7f, 115f, 42);

        Material arcMaterial = ArcMaterial();
        Transform channel = AddChild(pitch, "Ionized Channel", muzzlePosition - bore * 6.05f + model.up * .25f, model.rotation);
        LineRenderer spine = ArcLine(channel, arcMaterial, 2);
        spine.SetPosition(0, Vector3.zero);
        var lights = new Light[4];
        var arcs = new LineRenderer[4];
        for (int i = 0; i < arcs.Length; i++)
        {
            // Follow the gap between the wear rails from the shield to the muzzle.
            Vector3 contact = muzzlePosition - bore * Mathf.Lerp(6f, .18f, i / (arcs.Length - 1f)) + model.up * .17f;
            Transform rail = AddChild(pitch, $"Rail Charge {i + 1}", contact, model.rotation);
            arcs[i] = ArcLine(rail, arcMaterial, TF04LanceEffects.ArcPoints);

            Transform lamp = AddChild(rail, "Blue Spill", contact + model.up * .27f, model.rotation);
            lights[i] = PointLight(lamp, new Color(.16f, .49f, 1f), i == arcs.Length - 1 ? 3.1f : 2.3f);
        }

        var effects = new SerializedObject(boss.AddComponent<TF04LanceEffects>());
        effects.FindProperty("chargeAudio").objectReferenceValue = charge;
        effects.FindProperty("channel").objectReferenceValue = spine;
        effects.FindProperty("muzzle").objectReferenceValue = muzzle;
        effects.FindProperty("discharge").objectReferenceValue = burst;
        SetArray(effects.FindProperty("chargeLights"), lights);
        SetArray(effects.FindProperty("railArcs"), arcs);
        effects.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Tools/塔防/重建 TF-04 炮口特效资源")]
    internal static void RebuildDischarge()
    {
        BuildDischarge();
        AssetDatabase.SaveAssets();
    }

    private static TF04LanceBurst BuildDischarge()
    {
        Material fire = Load<Material>(SharedParticles + "AirburstIncandescence.mat");
        Material smoke = Load<Material>(SharedParticles + "AirburstSoot.mat");
        Material wave = ShockMaterial();
        var root = new GameObject("TF04 Muzzle Discharge");
        try
        {
            var burst = root.AddComponent<TF04LanceBurst>();
            AudioClip shot = Load<AudioClip>(Art + "TF04Discharge.wav");
            ConfigureAudio(root.GetComponent<AudioSource>(), shot, .95f, 19f, 240f, 25);
            Transform flashPoint = AddChild(root.transform, "Amber Flash Light", new Vector3(0f, .13f, .7f), Quaternion.identity);
            Light light = PointLight(flashPoint, new Color(1f, .63f, .31f), 16f);
            var playback = new SerializedObject(burst);
            playback.FindProperty("flashLight").objectReferenceValue = light;
            playback.FindProperty("flashIntensity").animationCurveValue = new AnimationCurve(
                new Keyframe(0f, 18f), new Keyframe(.037f, 12f), new Keyframe(.115f, 2.1f), new Keyframe(.21f, 0f));
            playback.FindProperty("lifetime").floatValue = Mathf.Max(3.65f, shot.length + .2f);
            playback.ApplyModifiedPropertiesWithoutUndo();

            ParticleSystem core = Layer(root, "White-hot Flash", fire, 12, .17f, 23f, .72f, 1.45f, 11f,
                new Color(1f, .93f, .77f), new Color(1f, .52f, .15f, 0f));
            core.GetComponent<ParticleSystemRenderer>().sortingFudge = -1f;
            Fade(core, 1f, .45f, .11f);
            ParticleSystem fireball = Layer(root, "Incandescent Gases", fire, 31, .36f, 16f, .68f, 2.15f, 28f,
                new Color(1f, .61f, .23f), new Color(.62f, .11f, .027f, 0f));
            Fade(fireball, .91f, .37f, .21f);

            ParticleSystem sparks = Layer(root, "Hot Metal Sparks", fire, 43, .77f, 15f, .025f, .071f, 38f,
                new Color(1f, .77f, .39f), new Color(.73f, .18f, .042f, 0f));
            var sparkMain = sparks.main;
            sparkMain.startLifetime = new ParticleSystem.MinMaxCurve(.19f, .74f);
            sparkMain.startSpeed = new ParticleSystem.MinMaxCurve(6f, 22f);
            sparkMain.gravityModifier = .64f;
            var streaks = sparks.GetComponent<ParticleSystemRenderer>();
            streaks.renderMode = ParticleSystemRenderMode.Stretch;
            streaks.lengthScale = 1.5f;
            streaks.velocityScale = .028f;
            Fade(sparks, 1f, .68f, .47f);

            ParticleSystem soot = Layer(root, "Dense Bore Smoke", smoke, 32, 2.35f, 5.7f, .68f, 1.61f, 21f,
                new Color(.42f, .39f, .36f), new Color(.51f, .50f, .47f, 0f));
            var sootMain = soot.main;
            sootMain.startDelay = .024f;
            sootMain.gravityModifier = -.13f;
            XM777VfxAuthoring.ConfigureBillows(soot, 3.2f);
            Fade(soot, .59f, .45f, .23f);
            ParticleSystem haze = Layer(root, "Expanding Grey Vapour", smoke, 22, 3.1f, 3.8f, .95f, 2.05f, 43f,
                new Color(.66f, .66f, .65f), new Color(.68f, .69f, .69f, 0f));
            var hazeMain = haze.main;
            hazeMain.startDelay = .082f;
            hazeMain.gravityModifier = -.075f;
            XM777VfxAuthoring.ConfigureBillows(haze, 2.6f);
            Fade(haze, .36f, .29f, .29f);

            PressureFront(root, wave, "Leading Pressure Front", .013f, .26f, 12.2f, 7.4f, .80f);
            PressureFront(root, wave, "Secondary Pressure Front", .067f, .23f, 10.8f, 5.7f, .33f);
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, BurstPath);
            if (!asset) throw new IOException("Could not save " + BurstPath);
            return asset.GetComponent<TF04LanceBurst>();
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    private static ParticleSystem Layer(GameObject root, string name, Material material, short count,
        float lifetime, float speed, float minSize, float maxSize, float angle, Color start, Color end)
    {
        var layer = XM777VfxAuthoring.ImpactBurst(root.transform, name, material,
            count, lifetime, speed, minSize, maxSize, angle, start, end);
        layer.transform.localRotation = Quaternion.identity;
        var shape = layer.shape;
        shape.radius = .14f;
        return layer;
    }

    private static void Fade(ParticleSystem layer, float start, float hold, float phase)
    {
        var color = layer.colorOverLifetime;
        Gradient tint = color.color.gradient;
        tint.SetKeys(tint.colorKeys, new[] { new GradientAlphaKey(start, 0f),
            new GradientAlphaKey(hold, phase), new GradientAlphaKey(0f, 1f) });
        color.color = tint;
    }

    private static void PressureFront(GameObject root, Material mat, string name, float delay,
        float life, float speed, float diameter, float opacity)
    {
        var layer = Layer(root, name, mat, 1, life, speed, 1f, 1f, 0f,
            new Color(.84f, .91f, .93f), new Color(.68f, .72f, .72f, 0f));
        var main = layer.main;
        main.startDelay = delay;
        main.startLifetime = life;
        main.startRotation = 0f;
        main.startSpeed = speed;
        var shape = layer.shape;
        shape.radius = 0f;
        var renderer = layer.GetComponent<ParticleSystemRenderer>();
        renderer.alignment = ParticleSystemRenderSpace.Local;
        renderer.sortingFudge = -2f;
        var size = layer.sizeOverLifetime;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, .68f, diameter * 1.65f, diameter * 1.65f),
            new Keyframe(1f, diameter, diameter * .46f, diameter * .46f)));
        Fade(layer, opacity, opacity * .42f, .35f);
    }

    private static Transform AddChild(Transform parent, string name, Vector3 position, Quaternion rotation)
    {
        Transform child = new GameObject(name).transform;
        child.SetParent(parent, true);
        child.SetPositionAndRotation(position, rotation);
        return child;
    }

    private static LineRenderer ArcLine(Transform host, Material material, int count)
    {
        var line = host.gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = false;
        line.positionCount = count;
        line.alignment = LineAlignment.View;
        line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    private static Light PointLight(Transform host, Color color, float range)
    {
        Light light = host.gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.renderMode = LightRenderMode.ForcePixel;
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }

    private static void ConfigureAudio(AudioSource source, AudioClip clip, float volume,
        float minDistance, float maxDistance, int priority)
    {
        source.clip = clip;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 0f;
        source.priority = priority;
        source.volume = volume;
    }

    private static Material ArcMaterial()
    {
        string path = Art + "TF04RailArc.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var material = new Material(Load<Shader>(Art + "TF04RailArc.shader"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Material ShockMaterial()
    {
        string path = Art + "TF04PressureFront.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Load<Material>(SharedParticles + "AirburstFront.mat"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", Load<Texture2D>(Art + "TF04PressureFront.png"));
        material.SetFloat("_Cull", (float)CullMode.Off);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new FileNotFoundException("Missing TF-04 effect asset", path);
        return asset;
    }

    private static void SetArray<T>(SerializedProperty property, T[] objects) where T : UnityEngine.Object
    {
        property.arraySize = objects.Length;
        for (int i = 0; i < objects.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = objects[i];
    }
}

