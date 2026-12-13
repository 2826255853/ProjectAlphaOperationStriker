using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static class HurricaneDroneGunEffectsAuthoring
{
    const string ModelFolder = "Assets/Models/HurricaneDrone/";
    const string SharedParticles = "Assets/Models/DualMissileExhaust/Materials/";
    const string EffectsPath = "Assets/Prefabs/Effects/HurricaneDroneGunfire.prefab";
    const string CasingMaterialPath = ModelFolder + "Materials/M_HD_SpentCase.mat";

    public static HurricaneDroneGunEffects Build()
    {
        var glowMaterial = Require<Material>(SharedParticles + "MissileGlow.mat");
        var fireMaterial = Require<Material>(SharedParticles + "AirburstIncandescence.mat");
        var smokeMaterial = Require<Material>(SharedParticles + "AirburstSoot.mat");
        var casingMesh = AssetDatabase.LoadAllAssetsAtPath(ModelFolder + "SpentCase.fbx").OfType<Mesh>().Single();
        var casingMaterial = BuildCasingMaterial();

        var root = new GameObject("Hurricane Drone Gunfire");
        try
        {
            var effects = root.AddComponent<HurricaneDroneGunEffects>();
            var core = Emitter(root.transform, "Hot Core", glowMaterial, 0.038f, 0.057f,
                0.28f, 0.40f, 4f, 7f, 7f, 16);
            core.transform.localPosition = Vector3.forward * 0.16f;
            Fade(core, new Color(1f, 0.98f, 0.88f), new Color(1f, 0.62f, 0.27f),
                Key(1f, 0f), Key(0.85f, 0.38f), Key(0f, 1f));

            var flame = Emitter(root.transform, "Expanding Flame", fireMaterial, 0.054f, 0.085f,
                0.28f, 0.44f, 6f, 10f, 15f, 24);
            flame.transform.localPosition = Vector3.forward * 0.29f;
            Stretch(flame, 1.6f, 0.014f);
            Fade(flame, new Color(1f, 0.63f, 0.28f), new Color(0.82f, 0.26f, 0.10f),
                Key(0.67f, 0f), Key(0.44f, 0.23f), Key(0f, 1f));
            Grow(flame, 0.7f, 1.28f);

            var sparks = Emitter(root.transform, "Hot Specks", fireMaterial, 0.085f, 0.17f,
                0.014f, 0.028f, 9f, 18f, 23f, 40);
            sparks.transform.localPosition = Vector3.forward * 0.18f;
            Stretch(sparks, 1.5f, 0.014f);
            Fade(sparks, new Color(1f, 0.78f, 0.42f), new Color(0.69f, 0.22f, 0.08f),
                Key(0.72f, 0f), Key(0f, 1f));

            var muzzleSmoke = Emitter(root.transform, "Muzzle Residue", smokeMaterial, 0.55f, 0.91f,
                0.18f, 0.35f, 1.1f, 2.8f, 21f, 64);
            Smoke(muzzleSmoke, 0.47f, 2.5f);
            var portSmoke = Emitter(root.transform, "Ejection Residue", smokeMaterial, 0.34f, 0.59f,
                0.105f, 0.19f, 0.6f, 1.2f, 24f, 24);
            Smoke(portSmoke, 0.30f, 1.9f);

            var cases = Emitter(root.transform, "Spent Cases", casingMaterial, 2.1f, 2.4f,
                1f, 1f, 4.8f, 6.5f, 11f, 48);
            ConfigureCases(cases, casingMesh);

            var light = new GameObject("Muzzle Light").AddComponent<Light>();
            light.transform.SetParent(root.transform, false);
            light.transform.localPosition = Vector3.forward * 0.23f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.69f, 0.38f);
            light.range = 3.2f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var fields = new SerializedObject(effects);
            fields.FindProperty("core").objectReferenceValue = core;
            fields.FindProperty("flame").objectReferenceValue = flame;
            fields.FindProperty("sparks").objectReferenceValue = sparks;
            fields.FindProperty("muzzleSmoke").objectReferenceValue = muzzleSmoke;
            fields.FindProperty("portSmoke").objectReferenceValue = portSmoke;
            fields.FindProperty("spentCases").objectReferenceValue = cases;
            fields.FindProperty("flashLight").objectReferenceValue = light;
            fields.ApplyModifiedPropertiesWithoutUndo();
            Directory.CreateDirectory(Path.GetDirectoryName(EffectsPath));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, EffectsPath);
            if (prefab == null)
                throw new IOException("无法保存飓风无人机开火特效 " + EffectsPath);
            return prefab.GetComponent<HurricaneDroneGunEffects>();
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    static Material BuildCasingMaterial()
    {
        var texture = Require<Texture2D>(ModelFolder + "SpentCase.png");
        var material = AssetDatabase.LoadAssetAtPath<Material>(CasingMaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, CasingMaterialPath);
        }
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Metallic", 0.64f);
        material.SetFloat("_Smoothness", 0.55f);
        EditorUtility.SetDirty(material);
        return material;
    }

    internal static ParticleSystem Emitter(Transform parent, string name, Material material,
        float lifeMin, float lifeMax, float sizeMin, float sizeMax, float speedMin, float speedMax,
        float angle, int capacity)
    {
        var system = new GameObject(name).AddComponent<ParticleSystem>();
        system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        system.transform.SetParent(parent, false);
        var main = system.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = capacity;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.014f;
        shape.angle = angle;

        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 0.5f;
        return system;
    }

    internal static void ConfigureCases(ParticleSystem system, Mesh mesh)
    {
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        var main = system.main;
        main.gravityModifier = 1f;
        main.startRotation3D = true;
        var orientation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.startRotationX = main.startRotationY = main.startRotationZ = orientation;
        var tumble = system.rotationOverLifetime;
        tumble.enabled = true;
        tumble.separateAxes = true;
        tumble.x = new ParticleSystem.MinMaxCurve(10f, 16f);
        tumble.y = new ParticleSystem.MinMaxCurve(-12f, -5f);
        tumble.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

        var collision = system.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.collidesWith = LayerMask.GetMask("Default");
        collision.enableDynamicColliders = false;
        collision.radiusScale = 0.06f;
        collision.bounce = 0.28f;
        collision.dampen = 0.35f;
        collision.lifetimeLoss = 0.19f;
        collision.minKillSpeed = 0.35f;
    }

    internal static void Smoke(ParticleSystem system, float opacity, float growth)
    {
        var main = system.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.gravityModifier = -0.075f;
        var limit = system.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.drag = 1.45f;
        limit.multiplyDragByParticleSize = false;
        limit.multiplyDragByParticleVelocity = false;
        var noise = system.noise;
        noise.enabled = true;
        noise.strength = 0.18f;
        noise.frequency = 0.77f;
        Grow(system, 0.48f, growth);
        Fade(system, new Color(0.51f, 0.49f, 0.46f), new Color(0.64f, 0.62f, 0.59f),
            Key(0.18f, 0f), Key(opacity, 0.15f), Key(opacity * 0.54f, 0.52f), Key(0f, 1f));
        system.GetComponent<ParticleSystemRenderer>().sortMode = ParticleSystemSortMode.Distance;
    }

    internal static void Stretch(ParticleSystem system, float length, float speed)
    {
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = length;
        renderer.velocityScale = speed;
    }

    internal static void Grow(ParticleSystem system, float start, float end)
    {
        var size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, start, 1f, end));
    }

    internal static void Fade(ParticleSystem system, Color start, Color end, params GradientAlphaKey[] alpha)
    {
        var color = system.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) }, alpha);
        color.color = gradient;
    }

    internal static GradientAlphaKey Key(float opacity, float time) => new GradientAlphaKey(opacity, time);

    static T Require<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new FileNotFoundException("缺少飓风无人机开火资源", path);
}
