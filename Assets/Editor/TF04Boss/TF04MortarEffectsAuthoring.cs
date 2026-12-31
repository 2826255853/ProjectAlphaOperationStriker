using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class TF04MortarEffectsAuthoring
{
    private const string Art = "Assets/Models/ThunderFoundryBoss/";
    private const string Shared = "Assets/Models/DualMissileExhaust/Materials/";
    private const string MuzzlePath = Art + "TF04MortarMuzzle.prefab";
    private const string ShotPath = Art + "TF04MortarRound.prefab";
    private const string BlastPath = Art + "TF04MortarExplosion.prefab";

    internal static void Attach(GameObject boss, Transform visual)
    {
        TF04MortarMuzzleFlash muzzleEffect = AssetDatabase.LoadAssetAtPath<TF04MortarMuzzleFlash>(MuzzlePath);
        TF04MortarShot shot = AssetDatabase.LoadAssetAtPath<TF04MortarShot>(ShotPath);
        TF04MortarExplosion explosion = AssetDatabase.LoadAssetAtPath<TF04MortarExplosion>(BlastPath);
        if (!muzzleEffect || !shot || !explosion) Rebuild();

        Transform[] nodes = visual.GetComponentsInChildren<Transform>(true);
        Transform leftTube = nodes.Single(t => t.name == "BossMortar_RecessedTube_L");
        Transform rightTube = nodes.Single(t => t.name == "BossMortar_RecessedTube_R");
        Transform leftMuzzle = AddMuzzle(leftTube, "Mortar Muzzle L");
        Transform rightMuzzle = AddMuzzle(rightTube, "Mortar Muzzle R");
        var fields = new SerializedObject(boss.AddComponent<TF04MortarEffects>());
        fields.FindProperty("leftMuzzle").objectReferenceValue = leftMuzzle;
        fields.FindProperty("rightMuzzle").objectReferenceValue = rightMuzzle;
        fields.FindProperty("muzzlePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TF04MortarMuzzleFlash>(MuzzlePath);
        fields.FindProperty("shotPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TF04MortarShot>(ShotPath);
        fields.FindProperty("explosionPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TF04MortarExplosion>(BlastPath);
        fields.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("Tools/塔防/重建 TF-04 迫击炮特效资源")]
    internal static void Rebuild()
    {
        BuildMuzzle();
        BuildRound();
        BuildExplosion();
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/塔防/渲染 TF-04 迫击炮特效预览")]
    internal static void RenderPreview()
    {
        Rebuild();
        var stage = new GameObject("TF04 Mortar Preview Stage");
        var cameraObject = new GameObject("TF04 Mortar Preview Camera");
        var lightObject = new GameObject("TF04 Mortar Preview Light");
        RenderTexture target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        Texture2D image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        Material groundMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        RenderTexture previous = RenderTexture.active;
        try
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.SetParent(stage.transform, false);
            ground.transform.position = new Vector3(0f, -.15f, 1f);
            ground.transform.localScale = new Vector3(2.4f, 1f, 2f);
            groundMaterial.SetColor("_BaseColor", new Color(.14f, .155f, .17f));
            groundMaterial.SetFloat("_Smoothness", .18f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;

            TF04MortarMuzzleFlash muzzle = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<TF04MortarMuzzleFlash>(MuzzlePath), new Vector3(-5f, 1.1f, 0f), Quaternion.identity, stage.transform);
            muzzle.Play();
            Simulate(muzzle.GetComponentsInChildren<ParticleSystem>(true), .08f);
            Light muzzleLight = muzzle.GetComponentInChildren<Light>(true);
            muzzleLight.enabled = true;
            muzzleLight.intensity = 18f;

            TF04MortarShot round = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<TF04MortarShot>(ShotPath), new Vector3(0f, 3.8f, 1f), Quaternion.LookRotation(new Vector3(.65f, -.2f, 1f)), stage.transform);
            round.Launch(new Vector3(5f, 0f, 1f), null);
            round.transform.position = new Vector3(0f, 3.8f, 1f);
            Simulate(round.GetComponentsInChildren<ParticleSystem>(true), .7f);

            TF04MortarExplosion impact = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<TF04MortarExplosion>(BlastPath), new Vector3(5f, .1f, 1f), Quaternion.identity, stage.transform);
            impact.Play();
            Simulate(impact.GetComponentsInChildren<ParticleSystem>(true), .28f);
            Light impactLight = impact.GetComponentInChildren<Light>(true);
            impactLight.enabled = true;
            impactLight.intensity = 28f;

            cameraObject.transform.position = new Vector3(0f, 7.8f, -13f);
            cameraObject.transform.LookAt(new Vector3(0f, 2.2f, 1f));
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 44f;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.035f, .045f, .055f);
            camera.targetTexture = target;
            Light key = lightObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.3f;
            lightObject.transform.rotation = Quaternion.Euler(35f, -24f, 0f);
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            image.Apply();
            string previewPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "陷阱素材文件夹/ThunderFoundryBoss/MortarEffects/TF04MortarEffects-preview.png");
            File.WriteAllBytes(previewPath, image.EncodeToPNG());
            Debug.Log("TF04_MORTAR_PREVIEW_PASS " + previewPath);
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(stage);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(lightObject);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(groundMaterial);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }

    private static void Simulate(ParticleSystem[] systems, float time)
    {
        foreach (ParticleSystem system in systems) system.Simulate(time, true, false);
    }

    private static void BuildMuzzle()
    {
        var root = new GameObject("TF04 Mortar Muzzle Blast");
        try
        {
            var effect = root.AddComponent<TF04MortarMuzzleFlash>();
            Material flame = Load<Material>(Shared + "MissileGlow.mat");
            Material smoke = Load<Material>(Shared + "AirburstSoot.mat");
            ParticleSystem fire = Emitter(root.transform, "Muzzle Flash", flame, 32, .25f, 7f, .05f, .32f, 20f,
                new Color(1f, .96f, .78f), new Color(1f, .25f, .035f, 0f));
            fire.transform.localPosition = Vector3.forward * .24f;
            ParticleSystem propellant = Emitter(root.transform, "Propellant Smoke", smoke, 29, 2.5f, 2.8f, .22f, .8f, 32f,
                new Color(.37f, .34f, .31f), new Color(.48f, .47f, .44f, 0f));
            propellant.transform.localPosition = Vector3.forward * .38f;
            var smokeMain = propellant.main;
            smokeMain.gravityModifier = -.08f;
            ParticleSystem pressure = Emitter(root.transform, "Muzzle Pressure Wave", Load<Material>(Art + "TF04PressureFront.mat"),
                1, .24f, 14f, .7f, .7f, 0f, new Color(.85f, .88f, .9f), new Color(.65f, .68f, .7f, 0f));
            pressure.transform.localRotation = Quaternion.identity;
            pressure.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            Grow(pressure, .4f, 4.2f);

            Light light = PointLight(root.transform, "Muzzle Flash Light", new Color(1f, .47f, .19f), 14f);
            AudioSource report = Voice(root.transform, "TF04MortarLaunch.wav", .92f, 13f, 190f);
            Assign(effect, "flame", fire);
            Assign(effect, "smoke", propellant);
            Assign(effect, "pressureWave", pressure);
            Assign(effect, "flash", light);
            Assign(effect, "report", report);
            Assign(effect, "lifetime", 3.5f);
            Save(root, MuzzlePath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void BuildRound()
    {
        var root = new GameObject("TF04 120mm Mortar Round");
        try
        {
            TF04MortarShot shot = root.AddComponent<TF04MortarShot>();
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Steel Mortar Bomb";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0f, .015f);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(.145f, .245f, .145f);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = Load<Material>(Art + "TF04_FoundryCoat.mat");
            Transform fins = new GameObject("Tail Fins").transform;
            fins.SetParent(root.transform, false);
            fins.localPosition = new Vector3(0f, 0f, -.19f);
            for (int i = 0; i < 4; i++)
            {
                GameObject fin = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fin.name = "Fin " + (i + 1);
                fin.transform.SetParent(fins, false);
                fin.transform.localPosition = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(.072f, 0f, -.015f);
                fin.transform.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                fin.transform.localScale = new Vector3(.007f, .09f, .075f);
                Object.DestroyImmediate(fin.GetComponent<Collider>());
                fin.GetComponent<Renderer>().sharedMaterial = body.GetComponent<Renderer>().sharedMaterial;
            }

            ParticleSystem trail = Emitter(root.transform, "Flight Smoke Trail", Load<Material>(Shared + "AirburstSoot.mat"),
                12, 1.35f, .42f, .045f, .13f, 13f, new Color(.24f, .23f, .22f, .56f), new Color(.3f, .29f, .28f, 0f));
            var trailMain = trail.main;
            trailMain.simulationSpace = ParticleSystemSimulationSpace.World;
            trailMain.gravityModifier = -.015f;
            var trailEmission = trail.emission;
            trailEmission.enabled = true;
            trailEmission.rateOverTime = 11f;
            trail.transform.localPosition = Vector3.back * .3f;
            AudioSource whistle = Voice(root.transform, "TF04MortarFlight.wav", .78f, 8f, 270f);
            whistle.loop = true;
            whistle.dopplerLevel = .65f;
            Assign(shot, "shell", body.transform);
            Assign(shot, "tailSmoke", trail);
            Assign(shot, "flightWhistle", whistle);
            Assign(shot, "shellSpeed", 38f);
            Assign(shot, "arcHeight", 12f);
            Save(root, ShotPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void BuildExplosion()
    {
        var root = new GameObject("TF04 High Explosive Mortar Impact");
        try
        {
            TF04MortarExplosion effect = root.AddComponent<TF04MortarExplosion>();
            Material fire = Load<Material>(Shared + "MissileGlow.mat");
            Material soot = Load<Material>(Shared + "AirburstSoot.mat");
            ParticleSystem fireball = Emitter(root.transform, "High Explosive Fireball", fire, 48, .65f, 11f, .14f, 1.1f, 170f,
                new Color(1f, .96f, .77f), new Color(.89f, .18f, .025f, 0f));
            Grow(fireball, .3f, 2.4f);
            ParticleSystem smoke = Emitter(root.transform, "Rolling Blast Smoke", soot, 45, 4.6f, 4.2f, .6f, 2.4f, 145f,
                new Color(.31f, .3f, .29f), new Color(.46f, .44f, .41f, 0f));
            var smokeMain = smoke.main;
            smokeMain.gravityModifier = -.06f;
            smokeMain.startDelay = .08f;
            ParticleSystem debris = Emitter(root.transform, "Hot Fragment Spray", fire, 62, 1.35f, 18f, .018f, .08f, 155f,
                new Color(1f, .78f, .4f), new Color(.68f, .16f, .03f, 0f));
            var debrisMain = debris.main;
            debrisMain.gravityModifier = .72f;
            var debrisRenderer = debris.GetComponent<ParticleSystemRenderer>();
            debrisRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            debrisRenderer.lengthScale = 1.7f;
            ParticleSystem wave = Emitter(root.transform, "Blast Pressure Front", Load<Material>(Art + "TF04PressureFront.mat"),
                1, .32f, 18f, 1f, 1f, 0f, new Color(.83f, .89f, .91f, .7f), new Color(.65f, .68f, .7f, 0f));
            wave.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            Grow(wave, .5f, 7.5f);
            Light light = PointLight(root.transform, "Blast Flash", new Color(1f, .43f, .16f), 25f);
            AudioSource blast = Voice(root.transform, "TF04MortarBlast.wav", 1f, 18f, 320f);
            Assign(effect, "fireball", fireball);
            Assign(effect, "smoke", smoke);
            Assign(effect, "fragments", debris);
            Assign(effect, "pressureWave", wave);
            Assign(effect, "flash", light);
            Assign(effect, "blast", blast);
            Save(root, BlastPath);
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Transform AddMuzzle(Transform tube, string name)
    {
        Renderer[] renderers = tube.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers) bounds.Encapsulate(renderer.bounds);
        Transform muzzle = new GameObject(name).transform;
        muzzle.SetParent(tube, true);
        muzzle.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.center.y, bounds.max.z + .035f), tube.rotation);
        return muzzle;
    }

    private static ParticleSystem Emitter(Transform parent, string name, Material material, short count,
        float lifetime, float speed, float minSize, float maxSize, float angle, Color start, Color end)
    {
        GameObject host = new GameObject(name);
        host.transform.SetParent(parent, false);
        ParticleSystem system = host.AddComponent<ParticleSystem>();
        var main = system.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = Mathf.Max(.2f, lifetime);
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .6f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .55f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = start;
        main.maxParticles = count * 2;
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = .08f;
        var color = system.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(start.a * .6f, .25f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
        var renderer = host.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        return system;
    }

    private static void Grow(ParticleSystem system, float start, float end)
    {
        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, start), new Keyframe(1f, end)));
    }

    private static Light PointLight(Transform parent, string name, Color color, float range)
    {
        var host = new GameObject(name);
        host.transform.SetParent(parent, false);
        Light light = host.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.range = range;
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        light.enabled = false;
        return light;
    }

    private static AudioSource Voice(Transform parent, string clipName, float volume, float near, float far)
    {
        var host = new GameObject(clipName);
        host.transform.SetParent(parent, false);
        AudioSource source = host.AddComponent<AudioSource>();
        source.clip = Load<AudioClip>(Art + clipName);
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = near;
        source.maxDistance = far;
        source.dopplerLevel = 0f;
        source.volume = volume;
        return source;
    }

    private static void Assign(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Assign(Object target, string field, float value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).floatValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Save(GameObject root, string path)
    {
        if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException("Could not save " + path);
    }

    private static T Load<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new FileNotFoundException("Missing TF-04 mortar effect asset", path);
        return asset;
    }
}
