using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class TF04EntranceAuthoring
{
    private const string Art = "Assets/Models/ThunderFoundryBoss/";
    private const string Folder = Art + "Entrance/";
    private const string Shared = "Assets/Models/DualMissileExhaust/Materials/";

    internal static void Bind(SerializedObject cinematic)
    {
        cinematic.FindProperty("missilePrefab").objectReferenceValue = Prefab("Missile", Missile);
        cinematic.FindProperty("hypersonicMissilePrefab").objectReferenceValue = Prefab("HypersonicMissile", HypersonicMissile);
        cinematic.FindProperty("subsonicCruiseMissilePrefab").objectReferenceValue = Prefab("SubsonicCruiseMissile", SubsonicCruiseMissile);
        cinematic.FindProperty("explosionPrefab").objectReferenceValue = Prefab("Explosion", Explosion);
        cinematic.FindProperty("smokePrefab").objectReferenceValue = Prefab("Smoke", Smoke);
    }

    [MenuItem("Tools/塔防/重建 TF-04 登场特效")]
    public static void Rebuild()
    {
        Prefab("HypersonicMissile", HypersonicMissile, true);
        Prefab("SubsonicCruiseMissile", SubsonicCruiseMissile, true);
        RebindBossPrefab();
        AssetDatabase.SaveAssets();
        Debug.Log("TF04_ENTRANCE_ASSETS_PASS");
    }

    private static void RebindBossPrefab()
    {
        const string bossPath = "Assets/Resources/TF04FoundryBoss.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(bossPath);
        try
        {
            var cinematicComponent = root.GetComponent<TF04BossEntranceCinematic>();
            if (cinematicComponent == null) throw new MissingComponentException("TF04BossEntranceCinematic");
            var cinematic = new SerializedObject(cinematicComponent);
            Bind(cinematic);
            cinematic.ApplyModifiedPropertiesWithoutUndo();
            if (!PrefabUtility.SaveAsPrefabAsset(root, bossPath)) throw new IOException(bossPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static GameObject Prefab(string kind, Action<GameObject> build, bool rebuild = false)
    {
        string name = "TF04Entrance" + kind;
        string path = Folder + name + ".prefab";
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab && !rebuild) return prefab;
        var root = new GameObject(name);
        try
        {
            build(root);
            if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
            return Load<GameObject>(path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static T Load<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new FileNotFoundException(path);
        return asset;
    }

    private static Material Paint(Material source)
    {
        string path = Folder + source.name + ".mat";
        Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (paint) return paint;
        Color color = source.name switch
        {
            "Pearl" => new Color(.85f, .89f, .93f),
            "Carbon" => new Color(.19f, .24f, .31f),
            "Intake" => new Color(.035f, .045f, .055f),
            "Vermilion" => new Color(1f, .32f, .065f),
            "Signal" => new Color(1f, .64f, .15f),
            _ => throw new InvalidDataException(source.name)
        };
        paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        paint.SetColor("_BaseColor", color);
        paint.SetFloat("_Metallic", .36f);
        paint.SetFloat("_Smoothness", .57f);
        paint.EnableKeyword("_EMISSION");
        paint.SetColor("_EmissionColor", color.linear * (source.name == "Signal" ? 3f : .11f));
        AssetDatabase.CreateAsset(paint, path);
        return paint;
    }

    private static void Missile(GameObject root)
    {
        BuildMissile(root, "TF04Comet.fbx", true);
    }

    private static void HypersonicMissile(GameObject root)
    {
        BuildMissile(root, "TF04HypersonicGlider.fbx", true);
    }

    private static void SubsonicCruiseMissile(GameObject root)
    {
        BuildMissile(root, "TF04SubsonicCruiseMissile.fbx", false);
    }

    private static void BuildMissile(GameObject root, string modelFile, bool hypersonic)
    {
        var model = Load<GameObject>(Folder + modelFile);
        var body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        foreach (var renderer in body.GetComponentsInChildren<MeshRenderer>())
            renderer.sharedMaterials = Array.ConvertAll(renderer.sharedMaterials, Paint);
        var glow = Plume(root, "Hot core", "MissileGlow", .15f, hypersonic ? 18f : 5.5f,
            hypersonic ? .58f : .28f, hypersonic ? new Color(.66f, .84f, 1f) : new Color(1f, .63f, .27f));
        var main = glow.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var trail = Plume(root, "Vapour wake", "MissileBillow", hypersonic ? .7f : 1.22f,
            hypersonic ? 1.1f : .45f, hypersonic ? .44f : .87f,
            hypersonic ? new Color(.49f, .69f, .87f, .3f) : new Color(.76f, .79f, .82f, .43f));
        var emission = trail.emission;
        emission.rateOverTime = 0f;
        trail.gameObject.AddComponent<TF04EntranceWake>();
        Grow(trail, .48f, hypersonic ? 1.25f : 1.8f);
        Point(root, "Amber spill", Vector3.back * 1.32f,
            hypersonic ? new Color(.35f, .68f, 1f) : new Color(1f, .46f, .14f), hypersonic ? 8f : 5f, 3f);
        Point(root, "Cold glint", new Vector3(0f, 1.2f, .55f), new Color(.68f, .82f, 1f), 4f, 2.3f);
        Point(root, "Bounce", new Vector3(0f, -1.65f, -.08f), new Color(.7f, .78f, 1f), 1.9f, 2.8f);
    }

    private static ParticleSystem Plume(GameObject root, string name, string material, float life,
        float speed, float size, Color color)
    {
        var ps = Emitter(root, name, material, 0, life, speed, size, color, new Color(.36f, .27f, .24f, 0f));
        ps.transform.localPosition = Vector3.back * 1.04f;
        ps.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var shape = ps.shape;
        shape.angle = 6f;
        shape.radius = .055f;
        var emission = ps.emission;
        emission.rateOverTime = 125f;
        Grow(ps, 1f, .13f);
        return ps;
    }

    private static void Explosion(GameObject root)
    {
        var soot = Emitter(root, "Turbulent ash", "AirburstSoot", 37, 3.8f, 3.2f, 3.6f,
            new Color(.23f, .18f, .16f, .89f), new Color(.37f, .39f, .41f, 0f));
        var ash = soot.main;
        ash.startDelay = .09f;
        ash.gravityModifier = -.045f;
        Roll(soot);
        var fire = Emitter(root, "Rolling fire", "AirburstIncandescence", 29, .88f, 4.3f, 3.1f,
            new Color(1f, .9f, .49f), new Color(.39f, .045f, .008f, 0f));
        Gradient heat = new Gradient();
        heat.SetKeys(new[] { new GradientColorKey(new Color(1f,.91f,.54f),0f),
            new GradientColorKey(new Color(1f,.39f,.055f),.27f),
            new GradientColorKey(new Color(.65f,.08f,.01f),.7f),
            new GradientColorKey(new Color(.17f,.028f,.006f),1f) }, Fade(1f));
        var colors = fire.colorOverLifetime;
        colors.color = heat;
        Roll(fire);
        var flash = Emitter(root, "Ignition", "MissileGlow", 5, .19f, .9f, 6.8f,
            new Color(1f, .95f, .76f), new Color(1f, .32f, .09f, 0f));
        Grow(flash, .72f, 1.4f);
        var sparks = Emitter(root, "Falling embers", "MissileGlow", 82, 1.1f, 13f, .095f,
            new Color(1f, .85f, .36f), new Color(1f, .18f, .025f, 0f));
        var main = sparks.main;
        main.gravityModifier = 1.35f;
        var streak = sparks.GetComponent<ParticleSystemRenderer>();
        streak.renderMode = ParticleSystemRenderMode.Stretch;
        streak.velocityScale = .024f;
        streak.lengthScale = 1.8f;
        Grow(sparks, 1f, .2f);
        var light = Point(root, "Firelight", Vector3.up * 1.6f, new Color(1f, .43f, .11f), 54f, 15f);
        var sound = root.AddComponent<AudioSource>();
        sound.clip = Load<AudioClip>(Art + "TF04MortarBlast.wav");
        sound.spatialBlend = 1f;
        sound.minDistance = 9f;
        sound.volume = .65f;
        sound.playOnAwake = true;
        OneShot(root, 4.5f, light);
    }

    private static void Smoke(GameObject root)
    {
        // Leave a gap between the banks as the rising curtain thins.
        for (int side = -1; side <= 1; side += 2)
        {
            var bank = Emitter(root, side < 0 ? "Left billows" : "Right billows", "AirburstSoot",
                22, 3.85f, 2.15f, 5.3f, new Color(.29f, .31f, .34f, .76f), new Color(.5f, .55f, .61f, 0f));
            bank.transform.localPosition = new Vector3(side * 2.55f, .1f, 0f);
            bank.transform.localRotation = Quaternion.LookRotation(new Vector3(side * .62f, 1f, .05f));
            var shape = bank.shape;
            shape.radius = 1.75f;
            shape.angle = 35f;
            Roll(bank);
            Grow(bank, .51f, 1.63f);
        }
        var veil = Emitter(root, "Lifting veil", "MissileBillow", 20, 1.95f, 2.3f, 5.4f,
            new Color(.44f, .48f, .52f, .83f), new Color(.64f, .67f, .69f, 0f));
        Roll(veil);
        Grow(veil, .65f, 1.6f);
        OneShot(root, 5f, null);
    }

    private static void OneShot(GameObject root, float lifetime, Light flash)
    {
        var effect = new SerializedObject(root.AddComponent<TF04EntranceEffect>());
        effect.FindProperty("lifetime").floatValue = lifetime;
        effect.FindProperty("flash").objectReferenceValue = flash;
        effect.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Light Point(GameObject root, string name, Vector3 offset, Color color, float power, float range)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = offset;
        light.type = LightType.Point;
        light.color = color;
        light.intensity = power;
        light.range = range;
        return light;
    }

    internal static ParticleSystem Emitter(GameObject root, string name, string material, short count,
        float life, float speed, float size, Color start, Color end)
    {
        var child = new GameObject(name);
        child.transform.SetParent(root.transform, false);
        child.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = child.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = count == 0;
        main.duration = life;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * .64f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .42f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.maxParticles = 256;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        if (count > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 79f;
        shape.radius = .45f;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Load<Material>(Shared + material + ".mat");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.maxParticleSize = 2f;
        renderer.sortMode = ParticleSystemSortMode.Distance;
        var color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) }, Fade(start.a));
        color.color = gradient;
        Grow(ps, .25f, 1.6f);
        return ps;
    }

    private static GradientAlphaKey[] Fade(float alpha) => new[] { new GradientAlphaKey(alpha, 0f),
        new GradientAlphaKey(alpha * .85f, .33f), new GradientAlphaKey(0f, 1f) };

    internal static void Grow(ParticleSystem ps, float from, float to)
    {
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
    }

    internal static void Roll(ParticleSystem ps)
    {
        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-.78f, .78f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = .66f;
        noise.frequency = .58f;
        noise.scrollSpeed = .4f;
        noise.quality = ParticleSystemNoiseQuality.Medium;
    }
}
