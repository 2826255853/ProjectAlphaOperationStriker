using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static HurricaneDroneGunEffectsAuthoring;
using Object = UnityEngine.Object;

internal static class TF04GrenadeEffectsAuthoring
{
    private const string Art = "Assets/Models/ThunderFoundryBoss/";
    private const string Shared = "Assets/Models/DualMissileExhaust/Materials/";
    private const string Drone = "Assets/Models/HurricaneDrone/";
    private const string ShotPath = Art + "TF04GrenadeShot.prefab";
    private const string ExplosionPath = Art + "TF04GrenadeExplosion.prefab";

    internal static void Attach(GameObject root, Transform visual)
    {
        TF04GrenadeShot shot = AssetDatabase.LoadAssetAtPath<TF04GrenadeShot>(ShotPath);
        TF04GrenadeExplosion explosion = AssetDatabase.LoadAssetAtPath<TF04GrenadeExplosion>(ExplosionPath);
        if (!shot) shot = BuildShot();
        if (!explosion) explosion = BuildExplosion();

        Transform tip = visual.GetComponentsInChildren<Transform>(true)
            .Single(t => t.name == "RemoteStation_40mmMuzzle");
        Bounds bounds = tip.GetComponent<Renderer>().bounds;
        Vector3 mouth = new Vector3(bounds.center.x, bounds.center.y, bounds.max.z + .018f);
        Transform muzzle = Anchor(tip, "40mm Grenade Muzzle", mouth, visual.forward);
        Transform outlet = Anchor(tip, "40mm Case Outlet",
            mouth - visual.right * .13f - visual.forward * .17f - visual.up * .08f,
            -visual.forward - visual.up * .45f - visual.right * .25f);
        var fields = new SerializedObject(root.AddComponent<TF04GrenadeLauncherEffects>());
        fields.FindProperty("muzzle").objectReferenceValue = muzzle;
        fields.FindProperty("caseOutlet").objectReferenceValue = outlet;
        fields.FindProperty("shotPrefab").objectReferenceValue = shot;
        fields.FindProperty("explosionPrefab").objectReferenceValue = explosion;
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Tools/塔防/重建 TF-04 榴弹发射特效资源")]
    internal static void Rebuild()
    {
        BuildShot();
        BuildExplosion();
        AssetDatabase.SaveAssets();
    }

    private static TF04GrenadeShot BuildShot()
    {
        var root = new GameObject("TF04 Grenade Muzzle Flash");
        try
        {
            var fields = new SerializedObject(root.AddComponent<TF04GrenadeShot>());
            Material glow = Load<Material>(Shared + "MissileGlow.mat");
            Material soot = Load<Material>(Shared + "AirburstSoot.mat");
            ParticleSystem flash = Emitter(root.transform, "Muzzle Fireball", glow,
                .045f, .095f, .18f, .34f, 2.5f, 6.5f, 19f, 24);
            Fade(flash, new Color(1f, .96f, .79f), new Color(1f, .31f, .055f),
                Key(1f, 0f), Key(.9f, .25f), Key(0f, 1f));
            flash.transform.localPosition = Vector3.forward * .08f;
            fields.FindProperty("flash").objectReferenceValue = flash;

            ParticleSystem smoke = Emitter(root.transform, "Propellant Smoke", soot,
                .52f, 1.25f, .24f, .58f, .35f, 1.9f, 24f, 32);
            Smoke(smoke, .28f, 2.2f);
            smoke.transform.localPosition = Vector3.forward * .14f;
            fields.FindProperty("smoke").objectReferenceValue = smoke;

            ParticleSystem cases = Emitter(root.transform, "40mm Brass Case", Load<Material>(Drone + "Materials/M_HD_SpentCase.mat"),
                1.7f, 2.3f, 1f, 1f, 1.8f, 3f, 17f, 4);
            Mesh caseMesh = AssetDatabase.LoadAllAssetsAtPath(Drone + "SpentCase.fbx").OfType<Mesh>().Single();
            ConfigureCases(cases, caseMesh);
            var caseMain = cases.main;
            caseMain.startSize = new ParticleSystem.MinMaxCurve(3.35f, 4.2f);
            caseMain.gravityModifier = 1.25f;
            var caseCollision = cases.collision;
            caseCollision.enabled = false;
            caseCollision.radiusScale = .12f;
            caseCollision.collidesWith = Physics.DefaultRaycastLayers;
            AudioSource caseImpact = Voice(root.transform, "TF04GrenadeCaseClink.wav", .31f, 3f);
            var caseSound = new SerializedObject(cases.gameObject.AddComponent<TF04BrassSound>());
            caseSound.FindProperty("impact").objectReferenceValue = caseImpact;
            caseSound.ApplyModifiedPropertiesWithoutUndo();
            cases.transform.SetParent(root.transform, true);
            fields.FindProperty("cases").objectReferenceValue = cases;

            var light = new GameObject("Muzzle Spill").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Point;
            light.range = 9f;
            light.color = new Color(1f, .48f, .19f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            fields.FindProperty("spill").objectReferenceValue = light;
            fields.FindProperty("report").objectReferenceValue = Voice(root.transform, "TF04GrenadeReport.wav", .88f, 12f);
            fields.FindProperty("action").objectReferenceValue = Voice(root.transform, "TF04GrenadeAction.wav", .48f, 5f);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save<TF04GrenadeShot>(root, ShotPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static TF04GrenadeExplosion BuildExplosion()
    {
        var root = new GameObject("TF04 Grenade Detonation");
        try
        {
            var fields = new SerializedObject(root.AddComponent<TF04GrenadeExplosion>());
            Material fire = Load<Material>(Shared + "MissileGlow.mat");
            Material smoke = Load<Material>(Shared + "AirburstSoot.mat");
            ParticleSystem fireball = Emitter(root.transform, "High Explosive Fireball", fire,
                .18f, .48f, .65f, 1.45f, 3f, 10f, 150f, 48);
            Fade(fireball, new Color(1f, .95f, .76f), new Color(.92f, .25f, .045f),
                Key(1f, 0f), Key(.92f, .08f), Key(0f, 1f));
            Grow(fireball, .3f, 2.4f);
            fields.FindProperty("fireball").objectReferenceValue = fireball;

            ParticleSystem soot = Emitter(root.transform, "Rolling Blast Soot", smoke,
                1.6f, 3.7f, .9f, 2.2f, 1.1f, 5.4f, 160f, 48);
            Smoke(soot, .39f, 2.9f);
            fields.FindProperty("soot").objectReferenceValue = soot;

            ParticleSystem debris = Emitter(root.transform, "Hot Fragment Spray", fire,
                .55f, 1.8f, .045f, .13f, 7f, 22f, 155f, 64);
            Stretch(debris, 1.6f, .018f);
            Fade(debris, new Color(1f, .91f, .63f), new Color(.66f, .2f, .045f),
                Key(1f, 0f), Key(0f, 1f));
            var debrisMain = debris.main;
            debrisMain.gravityModifier = .7f;
            fields.FindProperty("debris").objectReferenceValue = debris;

            ParticleSystem pressure = Emitter(root.transform, "Blast Pressure Front",
                Load<Material>(Art + "TF04PressureFront.mat"), .2f, .2f, 1f, 1f, 0f, 0f, 0f, 2);
            pressure.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            Grow(pressure, .35f, 4.5f);
            Fade(pressure, new Color(1f, .91f, .78f), Color.gray,
                Key(.7f, 0f), Key(.4f, .18f), Key(0f, 1f));
            fields.FindProperty("pressure").objectReferenceValue = pressure;

            var light = new GameObject("Detonation Light").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.type = LightType.Point;
            light.range = 20f;
            light.color = new Color(1f, .48f, .2f);
            light.shadows = LightShadows.None;
            light.enabled = false;
            fields.FindProperty("flash").objectReferenceValue = light;
            fields.FindProperty("blast").objectReferenceValue = Voice(root.transform, "TF04GrenadeBlast.wav", 1f, 18f);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return Save<TF04GrenadeExplosion>(root, ExplosionPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Transform Anchor(Transform parent, string name, Vector3 position, Vector3 direction)
    {
        Transform anchor = new GameObject(name).transform;
        anchor.SetParent(parent, true);
        anchor.SetPositionAndRotation(position, Quaternion.LookRotation(direction, Vector3.up));
        return anchor;
    }

    private static AudioSource Voice(Transform parent, string clip, float volume, float near)
    {
        AudioSource source = new GameObject(clip).AddComponent<AudioSource>();
        source.transform.SetParent(parent, false);
        source.clip = Load<AudioClip>(Art + clip);
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.minDistance = near;
        source.maxDistance = near * 18f;
        source.volume = volume;
        return source;
    }

    private static T Save<T>(GameObject root, string path) where T : Component
    {
        if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException("Could not save " + path);
        return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<T>();
    }

    private static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("Missing TF-04 grenade effect asset", path);
}
