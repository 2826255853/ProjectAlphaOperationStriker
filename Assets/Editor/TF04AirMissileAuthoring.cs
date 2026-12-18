using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using static TF04EntranceAuthoring;

internal static class TF04AirMissileAuthoring
{
    private const string Folder = "Assets/Models/ThunderFoundryBoss/AirMissile/";
    private const string Shot = "TF04_A8";
    private const string Eject = "A8_Eject";
    private const string Ignite = "A8_Ignite";
    private const string Blast = "A8_Airburst";

    [MenuItem("Tools/塔防/重建 TF-04 防空导弹与挂点")]
    public static void RebuildAndBind()
    {
        BuildAssets();
        const string path = TF04FoundryBossAuthoring.PrefabPath;
        GameObject boss = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Attach(boss, boss.transform.Find("Walking Rig"));
            if (!PrefabUtility.SaveAsPrefabAsset(boss, path)) throw new IOException(path);
        }
        finally { PrefabUtility.UnloadPrefabContents(boss); }
        AssetDatabase.SaveAssets();
        Debug.Log("TF04_AIR_MISSILES_PASS");
    }

    internal static void Attach(GameObject boss, Transform visual)
    {
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Shot + ".prefab") ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Eject + ".prefab") ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Ignite + ".prefab") ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Blast + ".prefab")) BuildAssets();
        if (!boss.TryGetComponent(out TF04AirMissileEffects launcher))
            launcher = boss.AddComponent<TF04AirMissileEffects>();
        var fields = new SerializedObject(launcher);
        var meshes = visual.GetComponentsInChildren<MeshRenderer>(true);
        Bind("Left", "leftSockets");
        Bind("Right", "rightSockets");
        fields.FindProperty("shot").objectReferenceValue = Load<TF04AirMissile>(Shot + ".prefab");
        fields.FindProperty("ejection").objectReferenceValue = Load<TF04GroundMissileBurst>(Eject + ".prefab");
        fields.ApplyModifiedPropertiesWithoutUndo();

        void Bind(string side, string field)
        {
            string prefix = "BossMANPADS_" + side + "_70mmSocket";
            var tubes = meshes.Where(m => m.name.StartsWith(prefix, StringComparison.Ordinal))
                .OrderByDescending(m => m.bounds.center.y).ThenByDescending(m => Mathf.Abs(m.bounds.center.x)).ToArray();
            if (tubes.Length != 4) throw new InvalidDataException(prefix + " count " + tubes.Length);
            var sockets = fields.FindProperty(field);
            sockets.arraySize = tubes.Length;
            for (int i = 0; i < tubes.Length; i++)
            {
                var tube = tubes[i];
                string name = "A8 Muzzle " + side + (i + 1);
                Transform tip = tube.transform.Find(name);
                if (!tip)
                {
                    tip = new GameObject(name).transform;
                    tip.SetParent(tube.transform, false);
                }
                Bounds bounds = tube.bounds;
                tip.SetPositionAndRotation(bounds.center + boss.transform.forward * (bounds.extents.z + .003f), boss.transform.rotation);
                sockets.GetArrayElementAtIndex(i).objectReferenceValue = tip;
            }
        }
    }

    private static void BuildAssets()
    {
        Save(Eject, root => BuildBurst(root, Eject, 1.65f, .08f, 4f, 6f, .84f, 7f));
        Save(Ignite, root => BuildBurst(root, Ignite, 1.65f, .13f, 6f, 10f, .76f, 9f));
        Save(Blast, root => BuildBurst(root, Blast, 3.8f, .18f, 13f, 35f, .94f, 14f));
        Save(Shot, BuildRound);
        AssetDatabase.SaveAssets();
    }

    private static void BuildRound(GameObject root)
    {
        var fields = new SerializedObject(root.AddComponent<TF04AirMissile>());
        var body = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Shot + ".fbx"), root.transform);
        var meshes = body.GetComponentsInChildren<MeshRenderer>();
        MeshRenderer shell = meshes.Single(m => m.name == "Airframe");
        body.transform.rotation = Quaternion.FromToRotation(shell.transform.forward, Vector3.forward) * body.transform.rotation;
        body.transform.position -= Vector3.forward * shell.bounds.max.z;
        if (Mathf.Abs(shell.bounds.size.z - TF04AirMissile.Length) > .002f || shell.bounds.size.x > .08f)
            throw new InvalidDataException("Check A8 axis and scale " + shell.bounds.size);
        foreach (var m in meshes) m.sharedMaterials = m.sharedMaterials.Select(Paint).ToArray();
        fields.FindProperty("fins").objectReferenceValue = meshes.Single(m => m.name == "Fins").transform;
        fields.FindProperty("ignition").objectReferenceValue = Load<TF04GroundMissileBurst>(Ignite + ".prefab");
        fields.FindProperty("airburst").objectReferenceValue = Load<TF04GroundMissileBurst>(Blast + ".prefab");
        Audio(root, "A8_Fly", .44f, 4f, true);
        var motor = new GameObject("Sustainer");
        motor.transform.SetParent(root.transform, false);
        motor.transform.localPosition = Vector3.back * TF04AirMissile.Length;
        fields.FindProperty("motor").objectReferenceValue = motor;
        Lamp(motor, 2.4f, 2.3f, -.15f);
        Jet("White core", .034f, .067f, 19f, new Color(1f, .96f, .81f));
        Jet("Amber envelope", .063f, .145f, 22f, new Color(1f, .46f, .085f, .67f));
        var wake = Emitter(motor, "Condensation", "MissileBillow", 0, 1.32f, .46f, .48f,
            new Color(.94f, .935f, .91f, .46f), new Color(.58f, .61f, .64f, 0f));
        wake.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var shape = wake.shape;
        shape.radius = .029f;
        shape.angle = 21f;
        var main = wake.main;
        main.gravityModifier = -.042f;
        main.maxParticles = 900;
        Grow(wake, .43f, 2.55f);
        Roll(wake);
        var turbulence = wake.noise;
        turbulence.strength = .28f;
        wake.gameObject.AddComponent<TF04EntranceWake>();
        fields.FindProperty("wake").objectReferenceValue = wake;
        motor.SetActive(false);
        fields.ApplyModifiedPropertiesWithoutUndo();

        void Jet(string name, float life, float size, float speed, Color color)
        {
            var ps = Emitter(motor, name, "MissileGlow", 0, life, speed, size, color, new Color(1f, .2f, .02f, 0f));
            ps.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var settings = ps.main;
            settings.simulationSpace = ParticleSystemSimulationSpace.Local;
            var flow = ps.emission;
            flow.rateOverTime = 520f;
            var plume = ps.shape;
            plume.radius = .012f;
            plume.angle = 2.5f;
            Grow(ps, 1.12f, .16f);
        }
    }

    private static Material Paint(Material source)
    {
        string path = Folder + source.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name };
        (Color color, float metal, float smooth) = source.name switch
        {
            "A8_Olive" => (Color.white, .26f, .51f),
            "A8_Carbon" => (new Color(.18f,.21f,.22f), .52f, .59f),
            "A8_Titanium" => (new Color(.65f,.67f,.69f), .73f, .66f),
            "A8_Amber" => (new Color(.97f,.65f,.19f), .26f, .62f),
            "A8_Optic" => (new Color(.09f,.36f,.41f), .48f, .92f),
            _ => throw new InvalidDataException("Unknown A8 finish " + source.name)
        };
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", smooth);
        if (source.name == "A8_Olive") mat.SetTexture("_BaseMap", Load<Texture2D>("A8_Skin.png"));
        if (!AssetDatabase.Contains(mat)) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void BuildBurst(GameObject root, string cue, float lifetime, float flashSeconds,
        float range, float intensity, float volume, float near)
    {
        var fields = new SerializedObject(root.AddComponent<TF04GroundMissileBurst>());
        fields.FindProperty("flash").objectReferenceValue = Lamp(root, range, intensity, .1f);
        fields.FindProperty("lifetime").floatValue = lifetime;
        fields.FindProperty("flashSeconds").floatValue = flashSeconds;
        fields.ApplyModifiedPropertiesWithoutUndo();
        Audio(root, cue, volume, near, false);
        bool blast = cue == Blast;
        bool eject = cue == Eject;
        Color hot = new Color(1f, .9f, .67f);
        Color ember = new Color(1f, .17f, .018f, 0f);
        var flash = Layer("Hot flash", "MissileGlow", 4, blast ? .16f : .095f, .35f,
            blast ? 4.7f : eject ? .44f : .9f, hot, ember);
        Grow(flash, .98f, .13f);
        var smoke = Layer("Rolling smoke", blast ? "AirburstSoot" : "MissileBillow",
            (short)(blast ? 28 : 17), blast ? 3.1f : 1.46f, blast ? 1.78f : 2.1f,
            blast ? 1.93f : .83f, blast ? new Color(.29f,.27f,.26f,.89f) : new Color(.88f,.85f,.77f,.61f),
            new Color(.51f,.54f,.58f,0f));
        var soot = smoke.main;
        soot.startDelay = blast ? .064f : .018f;
        soot.gravityModifier = -.054f;
        Roll(smoke);
        var sparks = Layer("Hot streaks", "MissileGlow", (short)(blast ? 68 : 14),
            blast ? .86f : .32f, blast ? 16f : 8f, blast ? .057f : .026f, hot, ember);
        var spark = sparks.main;
        spark.gravityModifier = .85f;
        var renderer = sparks.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .042f;
        renderer.lengthScale = 2f;
        Grow(sparks, 1f, .12f);
        if (eject) return;
        var flame = Layer("Fire pockets", "AirburstIncandescence", (short)(blast ? 23 : 7),
            blast ? .51f : .19f, blast ? 5.4f : 3.4f, blast ? 1.84f : .44f, hot, ember);
        Roll(flame);
        if (!blast) return;
        var haze = Layer("Expanding vapour", "MissileBillow", 14, 1.68f, 2.85f, 2.1f,
            new Color(.63f, .61f, .57f, .34f), new Color(.48f, .5f, .54f, 0f));
        var mist = haze.main;
        mist.startDelay = .14f;
        mist.gravityModifier = -.085f;
        Grow(haze, .25f, 1.95f);
        Roll(haze);
        var ring = Layer("Pressure front", "AirburstFront", 1, .31f, 0f, 1f,
            new Color(1f,.89f,.76f,.67f), new Color(.81f,.87f,.98f,0f));
        var front = ring.main;
        front.startLifetime = .31f;
        front.startSize = 1f;
        Grow(ring, .6f, 10.8f);
        var debris = Layer("Falling fragments", "AirburstFlakes", 33, 1.39f, 9f, .17f,
            new Color(.49f,.42f,.32f), new Color(.12f,.11f,.1f,0f));
        var shards = debris.GetComponent<ParticleSystemRenderer>();
        shards.renderMode = ParticleSystemRenderMode.Mesh;
        const string shardPath = "Assets/Models/DualMissileExhaust/AirburstFlake.asset";
        shards.mesh = AssetDatabase.LoadAssetAtPath<Mesh>(shardPath) ?? throw new FileNotFoundException(shardPath);
        var fragment = debris.main;
        fragment.startDelay = .035f;
        fragment.gravityModifier = 1.05f;
        fragment.startRotation3D = true;
        fragment.startRotationX = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        var tumble = debris.rotationOverLifetime;
        tumble.enabled = true;
        tumble.separateAxes = true;
        tumble.x = new ParticleSystem.MinMaxCurve(-14f, 14f);
        tumble.y = new ParticleSystem.MinMaxCurve(-11f, 11f);
        tumble.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
        Grow(debris, 1f, .4f);

        ParticleSystem Layer(string name, string mat, short count, float life, float speed, float size,
            Color start, Color end)
        {
            var ps = Emitter(root, name, mat, count, life, speed, size, start, end);
            ps.transform.localRotation = eject ? Quaternion.identity : Quaternion.Euler(0f, 180f, 0f);
            var shape = ps.shape;
            if (blast) shape.shapeType = ParticleSystemShapeType.Sphere;
            else shape.angle = eject ? 37f : 22f;
            shape.radius = blast ? .09f : .032f;
            return ps;
        }
    }

    private static Light Lamp(GameObject root, float range, float intensity, float offset)
    {
        var light = new GameObject("Spill").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = Vector3.forward * offset;
        light.color = new Color(1f, .58f, .23f);
        light.range = range;
        light.intensity = intensity;
        return light;
    }

    private static void Audio(GameObject root, string clip, float volume, float near, bool loop)
    {
        AudioSource source = root.GetComponent<AudioSource>();
        source.clip = Load<AudioClip>(clip + ".wav");
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.volume = volume;
        source.minDistance = near;
        source.maxDistance = 150f;
        source.loop = loop;
        source.dopplerLevel = loop ? .58f : 0f;
    }

    private static void Save(string name, Action<GameObject> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root);
            string path = Folder + name + ".prefab";
            if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static T Load<T>(string name) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(Folder + name) ?? throw new FileNotFoundException(name);
}
