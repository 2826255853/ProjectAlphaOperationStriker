using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static HurricaneDroneGunEffectsAuthoring;
using Object = UnityEngine.Object;

internal static class TF04CannonEffectsAuthoring
{
    private const string Art = "Assets/Models/ThunderFoundryBoss/";
    private const string Shared = "Assets/Models/DualMissileExhaust/Materials/";
    private const string Drone = "Assets/Models/HurricaneDrone/";
    private const string Prefab = Art + "TF04CannonFlash.prefab";

    internal static void Attach(GameObject root, Transform visual)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<TF04CannonFlash>(Prefab);
        if (!prefab) prefab = Build();
        var rig = visual.GetComponentsInChildren<Transform>(true);
        Transform cradle = rig.Single(t => t.name == "RemoteStation_Cradle");
        var muzzles = new Transform[2];
        var outlets = new Transform[2];
        var slides = new Transform[2];
        var ventModel = Load<GameObject>(Art + "TF04Vent.fbx");
        var steel = VentMaterial();
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "Left" : "Right";
            Transform tip = rig.Single(t => t.name == $"RemoteStation_{side}_25mmMuzzle");
            Bounds rim = tip.GetComponent<Renderer>().bounds;
            Vector3 mouth = new Vector3(rim.center.x, rim.center.y, rim.max.z + .008f);
            muzzles[i] = Anchor(tip, side + " Flash", mouth, visual.forward);

            Bounds panel = rig.Single(t => t.name == $"BossMANPADS_{side}_Pod").GetComponent<Renderer>().bounds;
            float sign = Mathf.Sign(panel.center.x);
            Vector3 outlet = new Vector3(panel.center.x + sign * panel.extents.x,
                panel.min.y - .092f, panel.center.z - .15f);
            // Preserve metre scale under the imported cradle. The FBX face points along local -Z.
            var mount = Anchor(cradle, side + " Vent Mount", outlet, Vector3.left * sign);
            var vent = (GameObject)PrefabUtility.InstantiatePrefab(ventModel, mount);
            vent.name = side + " Ejection Vent";
            vent.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (Renderer renderer in vent.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = steel;
            slides[i] = vent.GetComponentsInChildren<Transform>().Single(t => t.name == "Slide");
            outlets[i] = Anchor(cradle, side + " Brass Outlet", outlet + Vector3.right * (.055f * sign),
                new Vector3(sign, .36f, -.16f));
        }
        var fields = new SerializedObject(root.AddComponent<TF04CannonEffects>());
        AssignArray(fields, "muzzles", muzzles);
        AssignArray(fields, "outlets", outlets);
        AssignArray(fields, "slides", slides);
        fields.FindProperty("effectPrefab").objectReferenceValue = prefab;
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material VentMaterial()
    {
        const string path = Art + "TF04Vent.mat";
        var steel = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (steel) return steel;
        steel = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        steel.SetTexture("_BaseMap", Load<Texture2D>(Art + "TF04Vent.png"));
        steel.SetFloat("_Metallic", .67f);
        steel.SetFloat("_Smoothness", .48f);
        AssetDatabase.CreateAsset(steel, path);
        return steel;
    }

    private static Transform Anchor(Transform parent, string name, Vector3 position, Vector3 direction)
    {
        Transform anchor = new GameObject(name).transform;
        anchor.SetParent(parent, true);
        anchor.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up));
        return anchor;
    }

    [MenuItem("Tools/塔防/重建 TF-04 机炮特效资源")]
    internal static void Rebuild()
    {
        Build();
        AssetDatabase.SaveAssets();
    }

    private static TF04CannonFlash Build()
    {
        var root = new GameObject("TF04 Cannon Flash");
        try
        {
            Transform host = root.transform;
            var fields = new SerializedObject(root.AddComponent<TF04CannonFlash>());
            void Bind(string key, Object value) => fields.FindProperty(key).objectReferenceValue = value;
            Material flameMap = Additive("TF04Afterburn", 1.65f);
            Material smokeMap = Load<Material>(Shared + "AirburstSoot.mat");
            var core = Emitter(host, "White Core", Load<Material>(Shared + "MissileGlow.mat"),
                .036f, .055f, .36f, .54f, 3f, 7f, 6f, 12);
            core.transform.localPosition = Vector3.forward * .11f;
            Fade(core, new Color(1f, .92f, .72f), new Color(1f, .43f, .12f),
                Key(1f, 0f), Key(.9f, .46f), Key(0f, 1f));
            Bind("core", core);

            var flame = Emitter(host, "Incandescent Plume", flameMap,
                .048f, .079f, .32f, .56f, 6f, 14f, 15f, 20);
            flame.transform.localPosition = Vector3.forward * .49f;
            Stretch(flame, 1.24f, .014f);
            flame.GetComponent<ParticleSystemRenderer>().sortingFudge = 1f;
            Grow(flame, .76f, 1.3f);
            Fade(flame, Color.white, new Color(.88f, .33f, .095f),
                Key(1f, 0f), Key(.8f, .31f), Key(0f, 1f));
            Bind("flame", flame);

            var sparks = Emitter(host, "Embers", flameMap, .08f, .21f, .012f, .028f, 7f, 21f, 33f, 24);
            Stretch(sparks, 1.35f, .012f);
            Fade(sparks, new Color(1f, .84f, .43f), new Color(.75f, .24f, .07f), Key(1f, 0f), Key(0f, 1f));
            Bind("sparks", sparks);

            var smoke = Emitter(host, "Rolling Smoke", smokeMap, .83f, 1.55f, .42f, .82f, 2.1f, 5f, 23f, 96);
            Smoke(smoke, .34f, 2.85f);
            Bind("smoke", smoke);
            var vent = Emitter(host, "Port Smoke", smokeMap, .31f, .72f, .15f, .32f, .5f, 1.7f, 26f, 24);
            Smoke(vent, .29f, 2.15f);
            Bind("vent", vent);

            var wave = Emitter(host, "Pressure Wave", Load<Material>(Art + "TF04PressureFront.mat"),
                .115f, .115f, 1f, 1f, 9f, 9f, 0f, 4);
            wave.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            Grow(wave, .24f, 2.28f);
            Fade(wave, new Color(1f, .91f, .79f), Color.gray, Key(.55f, 0f), Key(.32f, .46f), Key(0f, 1f));
            Bind("pressure", wave);

            var cases = Emitter(host, "Spent Brass", Load<Material>(Drone + "Materials/M_HD_SpentCase.mat"),
                2.1f, 2.65f, 1f, 1f, 4.5f, 6.1f, 10f, 32);
            ConfigureCases(cases, AssetDatabase.LoadAllAssetsAtPath(Drone + "SpentCase.fbx").OfType<Mesh>().Single());
            var collision = cases.collision;
            collision.enabled = false;
            var impact = Voice(host, "Brass", .32f, 4f);
            var sound = new SerializedObject(cases.gameObject.AddComponent<TF04BrassSound>());
            sound.FindProperty("impact").objectReferenceValue = impact;
            sound.ApplyModifiedPropertiesWithoutUndo();
            Bind("cases", cases);
            Bind("impact", impact);

            var spill = new GameObject("Warm Spill").AddComponent<Light>();
            spill.transform.SetParent(host, false);
            spill.transform.localPosition = Vector3.forward * .26f + Vector3.up * .07f;
            spill.type = LightType.Point;
            spill.range = 6.6f;
            spill.color = new Color(1f, .59f, .28f);
            spill.shadows = LightShadows.None;
            spill.enabled = false;
            Bind("spill", spill);
            var line = new GameObject("Red Tracer").AddComponent<LineRenderer>();
            line.transform.SetParent(host, false);
            line.sharedMaterial = Additive("TF04Tracer", 1.78f);
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = .105f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            Bind("tracer", line);
            Bind("report", Voice(host, "Report1", .68f, 11f));
            Bind("action", Voice(host, "Action", .35f, 6f));
            Bind("flyby", Voice(host, "Pass", .22f, 2.5f));
            AssignArray(fields, "variations", new[] { Load<AudioClip>(Art + "TF04Report1.wav"),
                Load<AudioClip>(Art + "TF04Report2.wav"), Load<AudioClip>(Art + "TF04Report3.wav") });
            fields.ApplyModifiedPropertiesWithoutUndo();
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            if (!asset) throw new IOException("Could not save " + Prefab);
            return asset.GetComponent<TF04CannonFlash>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static AudioSource Voice(Transform host, string clip, float volume, float near)
    {
        AudioSource voice = new GameObject(clip).AddComponent<AudioSource>();
        voice.transform.SetParent(host, false);
        voice.clip = Load<AudioClip>(Art + "TF04" + clip + ".wav");
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.dopplerLevel = 0f;
        voice.minDistance = near;
        voice.maxDistance = near * 16f;
        voice.volume = volume;
        return voice;
    }

    private static Material Additive(string name, float intensity)
    {
        string path = Art + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Load<Material>(Shared + "AirburstIncandescence.mat"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetTexture("_BaseMap", Load<Texture2D>(Art + name + ".png"));
        material.SetColor("_BaseColor", new Color(intensity, intensity, intensity, 1f));
        EditorUtility.SetDirty(material);
        return material;
    }

    private static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing TF-04 cannon asset", path);

    private static void AssignArray(SerializedObject fields, string name, Object[] values)
    {
        var array = fields.FindProperty(name);
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
