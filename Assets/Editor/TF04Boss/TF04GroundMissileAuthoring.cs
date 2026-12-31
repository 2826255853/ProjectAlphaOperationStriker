using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using static TF04EntranceAuthoring;

internal static class TF04GroundMissileAuthoring
{
    private const string Folder = "Assets/Models/ThunderFoundryBoss/GroundMissile/";
    private const string Shot = "TF04_AG8";
    private const string Launch = "AG8_Ignition";
    private const string Impact = "AG8_Impact";

    [MenuItem("Tools/塔防/重建 TF-04 对地导弹与挂点")]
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
        Debug.Log("TF04_GROUND_MISSILES_PASS");
    }

    internal static void Attach(GameObject boss, Transform visual)
    {
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Shot + ".prefab") ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Launch + ".prefab") ||
            !AssetDatabase.LoadAssetAtPath<GameObject>(Folder + Impact + ".prefab")) BuildAssets();
        if (!boss.TryGetComponent(out TF04GroundMissileEffects launcher))
            launcher = boss.AddComponent<TF04GroundMissileEffects>();
        var fields = new SerializedObject(launcher);
        BindSockets("L", "leftSockets");
        BindSockets("R", "rightSockets");
        fields.FindProperty("shot").objectReferenceValue = Load<TF04GroundMissile>(Shot + ".prefab");
        fields.FindProperty("ignition").objectReferenceValue = Load<TF04GroundMissileBurst>(Launch + ".prefab");
        fields.ApplyModifiedPropertiesWithoutUndo();

        void BindSockets(string side, string field)
        {
            string prefix = "MissilePod_" + side + "_178mmSocket";
            var tubes = visual.GetComponentsInChildren<MeshRenderer>(true)
                .Where(r => r.name.StartsWith(prefix, StringComparison.Ordinal))
                .OrderByDescending(r => r.bounds.center.y).ThenByDescending(r => Mathf.Abs(r.bounds.center.x)).ToArray();
            if (tubes.Length != 4) throw new InvalidDataException(prefix + " count " + tubes.Length);
            var sockets = fields.FindProperty(field);
            sockets.arraySize = tubes.Length;
            for (int i = 0; i < tubes.Length; i++)
            {
                var tube = tubes[i];
                string name = "AG8 Muzzle " + side + (i + 1);
                Transform tip = tube.transform.Find(name);
                if (!tip)
                {
                    tip = new GameObject(name).transform;
                    tip.SetParent(tube.transform, false);
                }
                Bounds bounds = tube.bounds;
                tip.SetPositionAndRotation(bounds.center + boss.transform.forward * (bounds.extents.z + .005f), boss.transform.rotation);
                sockets.GetArrayElementAtIndex(i).objectReferenceValue = tip;
            }
        }
    }

    private static void BuildAssets()
    {
        Save(Launch, root => Burst(root, false));
        Save(Impact, root => Burst(root, true));
        Save(Shot, BuildRound);
        AssetDatabase.SaveAssets();
    }

    private static void BuildRound(GameObject root)
    {
        var shot = root.AddComponent<TF04GroundMissile>();
        var fields = new SerializedObject(shot);
        fields.FindProperty("impact").objectReferenceValue = Load<TF04GroundMissileBurst>(Impact + ".prefab");
        GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Shot + ".fbx"), root.transform);
        var renderers = body.GetComponentsInChildren<MeshRenderer>();
        MeshRenderer shell = renderers.Single(r => r.name == "Airframe");
        Transform fins = renderers.Single(r => r.name == "Fins").transform;
        body.transform.rotation = Quaternion.FromToRotation(shell.transform.forward, root.transform.forward) * body.transform.rotation;
        body.transform.position -= Vector3.forward * shell.bounds.max.z;
        if (Mathf.Abs(shell.bounds.size.z - TF04GroundMissile.Length) > .003f)
            throw new InvalidDataException("Unexpected TF04_AG8 FBX axis or scale.");
        foreach (var renderer in renderers)
            renderer.sharedMaterials = renderer.sharedMaterials.Select(Paint).ToArray();
        fields.FindProperty("fins").objectReferenceValue = fins;
        Audio(root, "Rush", .68f, 5f);
        Vector3 nozzle = Vector3.back * TF04GroundMissile.Length;
        var lamp = new GameObject("Motor spill").AddComponent<Light>();
        lamp.transform.SetParent(root.transform, false);
        lamp.transform.localPosition = nozzle + Vector3.back * .2f;
        lamp.color = new Color(1f, .48f, .17f);
        lamp.intensity = 4.5f;
        lamp.range = 3f;
        Jet("Amber plume", "MissileGlow", .078f, 18f, .3f,
            new Color(1f, .42f, .08f, .68f), new Color(1f, .12f, .01f, 0f));
        Jet("White hot core", "MissileGlow", .044f, 16f, .19f,
            new Color(1f, .96f, .8f), new Color(1f, .55f, .1f, 0f));
        var wake = Jet("AG8 vapour", "MissileBillow", 1.45f, .65f, .58f,
            new Color(.86f, .835f, .79f, .54f), new Color(.46f, .48f, .52f, 0f));
        Grow(wake, .5f, 2.3f);
        var smoke = wake.main;
        smoke.simulationSpace = ParticleSystemSimulationSpace.World;
        smoke.gravityModifier = -.034f;
        smoke.maxParticles = 600;
        var emission = wake.emission;
        emission.rateOverTime = 0;
        wake.gameObject.AddComponent<TF04EntranceWake>();
        fields.FindProperty("wake").objectReferenceValue = wake;
        fields.ApplyModifiedPropertiesWithoutUndo();

        ParticleSystem Jet(string name, string material, float life, float speed, float size, Color start, Color end)
        {
            var ps = Emitter(root, name, material, 0, life, speed, size, start, end);
            ps.transform.localPosition = nozzle;
            ps.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var shape = ps.shape;
            shape.radius = .036f;
            shape.angle = 3.5f;
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startDelay = .1f;
            var flow = ps.emission;
            flow.rateOverTime = 360f;
            Grow(ps, 1.15f, .15f);
            return ps;
        }
    }

    private static Material Paint(Material source)
    {
        string path = Folder + source.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = source.name };
        (Color color, float metal, float smooth) = source.name switch
        {
            "AG8_Coat" => (Color.white, .32f, .46f),
            "AG8_Graphite" => (new Color(.18f,.2f,.21f), .56f, .62f),
            "AG8_Foil" => (new Color(.31f,.34f,.27f), .48f, .48f),
            "AG8_Titanium" => (new Color(.62f,.65f,.67f), .74f, .66f),
            "AG8_Brass" => (new Color(.86f,.63f,.25f), .65f, .68f),
            "AG8_Optic" => (new Color(.08f,.32f,.39f), .48f, .91f),
            "AG8_Aperture" => (new Color(.06f,.07f,.08f), .12f, .25f),
            _ => throw new InvalidDataException("Unknown AG8 finish " + source.name)
        };
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metal);
        mat.SetFloat("_Smoothness", smooth);
        if (source.name == "AG8_Coat") mat.SetTexture("_BaseMap", Load<Texture2D>(Shot + "_Coat.png"));
        if (!AssetDatabase.Contains(mat)) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void Burst(GameObject root, bool impact)
    {
        var burst = root.AddComponent<TF04GroundMissileBurst>();
        var light = new GameObject("Flash").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = Vector3.forward * (impact ? .92f : .24f);
        light.type = LightType.Point;
        light.color = new Color(1f, .55f, .21f);
        light.range = impact ? 14f : 5f;
        light.intensity = impact ? 34f : 9f;
        Audio(root, impact ? "Impact" : "Launch", impact ? 1f : .9f, impact ? 14f : 8f);
        var fields = new SerializedObject(burst);
        fields.FindProperty("flash").objectReferenceValue = light;
        fields.FindProperty("lifetime").floatValue = impact ? 4f : 1.8f;
        fields.FindProperty("flashSeconds").floatValue = impact ? .22f : .115f;
        fields.ApplyModifiedPropertiesWithoutUndo();

        var fire = Layer("Fire front", "AirburstIncandescence", 23, .61f, 5.6f, 2.55f, 68f,
            new Color(1f, .87f, .56f), new Color(.54f, .055f, .006f, 0f));
        Roll(fire);
        var smoke = Layer("Tumbling smoke", "AirburstSoot", 25, 3.5f, 2.2f, 2.65f, 64f,
            new Color(.29f, .26f, .22f, .85f), new Color(.45f, .46f, .47f, 0f));
        var soot = smoke.main;
        soot.startDelay = impact ? .08f : .035f;
        soot.gravityModifier = -.055f;
        Roll(smoke);
        var sparks = Layer("Sparks", "MissileGlow", 52, 1.05f, 14f, .065f, 76f,
            new Color(1f, .81f, .45f), new Color(1f, .17f, .024f, 0f));
        var sparksMain = sparks.main;
        sparksMain.gravityModifier = .92f;
        var streak = sparks.GetComponent<ParticleSystemRenderer>();
        streak.renderMode = ParticleSystemRenderMode.Stretch;
        streak.velocityScale = .032f;
        streak.lengthScale = 2f;
        if (!impact) return;
        fire.transform.localPosition = Vector3.forward * .57f;
        smoke.transform.localPosition = Vector3.forward * .82f;
        var dust = Layer("Surface dust", "MissileBillow", 34, 1.3f, 6f, 2.3f, 90f,
            new Color(.56f, .48f, .39f, .64f), new Color(.42f, .4f, .38f, 0f));
        var skirt = dust.shape;
        skirt.radius = .35f;
        skirt.radiusThickness = .035f;
        // Orient single-sided billboards out of the struck surface, even on vertical hits.
        dust.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        dust.transform.localPosition = Vector3.forward * .09f;
        skirt.rotation = new Vector3(0f, 180f, 0f);
        dust.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        var wave = Layer("Pressure wave", "AirburstFront", 1, .34f, 0f, 1f, 0f,
            new Color(1f, .86f, .7f, .8f), new Color(.64f, .68f, .75f, 0f));
        wave.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        wave.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        var front = wave.main;
        front.startSize = 1f;
        front.startLifetime = .34f;
        Grow(wave, 1f, 13f);

        ParticleSystem Layer(string name, string mat, short count, float life, float speed, float size,
            float angle, Color start, Color end)
        {
            var ps = Emitter(root, name, mat, impact ? count : (short)(count / 2),
                life * (impact ? 1f : .39f), speed * (impact ? 1f : .64f), size * (impact ? 1f : .3f), start, end);
            ps.transform.localRotation = Quaternion.identity;
            var shape = ps.shape;
            shape.radius = impact ? .16f : .065f;
            shape.angle = impact ? angle : 39f;
            return ps;
        }
    }

    private static void Audio(GameObject root, string clip, float volume, float near)
    {
        AudioSource source = root.GetComponent<AudioSource>();
        source.clip = Load<AudioClip>("AG8_" + clip + ".wav");
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.volume = volume;
        source.minDistance = near;
        source.maxDistance = 150f;
        source.dopplerLevel = clip == "Rush" ? .55f : 0f;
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
