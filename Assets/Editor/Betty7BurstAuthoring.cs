using System.IO;
using UnityEditor;
using UnityEngine;

internal static class Betty7BurstAuthoring
{
    internal const string Path = "Assets/Resources/Betty7Burst.prefab";
    private const string Materials = "Assets/Models/DualMissileExhaust/Materials/";

    internal static Betty7Burst Build()
    {
        Material fire = Load("AirburstIncandescence");
        Material smoke = Load("AirburstSoot");
        Material wave = Load("AirburstFront");
        var root = new GameObject("Betty7 Burst");
        try
        {
            root.AddComponent<Betty7Burst>();
            var light = root.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .68f, .32f);
            light.shadows = LightShadows.None;
            var flash = XM777VfxAuthoring.ImpactBurst(root.transform, "Ignition", fire, 5,
                .095f, 1.8f, .62f, .96f, 85f, new Color(1f,.95f,.75f), new Color(1f,.46f,.12f,0f));
            flash.GetComponent<ParticleSystemRenderer>().sortingFudge = 1f;

            var ring = XM777VfxAuthoring.ImpactBurst(root.transform, "Pulse Front", wave, 1,
                .21f, 0f, 1f, 1f, 0f, new Color(.87f,.98f,.94f,.68f), new Color(.71f,.85f,.84f,0f));
            var shape = ring.shape;
            shape.enabled = false;
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            var size = ring.sizeOverLifetime;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f,.3f,18f,18f), new Keyframe(1f,3.3f,2f,2f)));

            var flame = XM777VfxAuthoring.ImpactBurst(root.transform, "Rolling Flame", fire, 11,
                .31f, 2.8f, .32f, .69f, 85f, new Color(1f,.56f,.16f), new Color(.66f,.12f,.025f,0f));
            var flameShape = flame.shape;
            flameShape.shapeType = ParticleSystemShapeType.Sphere;

            var sparks = XM777VfxAuthoring.ImpactBurst(root.transform, "Cooling Sparks", fire, 29,
                .53f, 5.8f, .024f, .048f, 82f, new Color(1f,.76f,.32f), new Color(.75f,.24f,.07f,0f));
            var sparkShape = sparks.shape;
            sparkShape.shapeType = ParticleSystemShapeType.Sphere;
            var sparkMain = sparks.main;
            sparkMain.gravityModifier = .65f;
            var trails = sparks.GetComponent<ParticleSystemRenderer>();
            trails.renderMode = ParticleSystemRenderMode.Stretch;
            trails.lengthScale = 1.6f;
            trails.velocityScale = .038f;

            var cloud = XM777VfxAuthoring.ImpactBurst(root.transform, "Rolling Soot", smoke, 16,
                1.12f, 1.7f, .43f, .80f, 73f, new Color(.27f,.23f,.19f,.82f), new Color(.48f,.47f,.44f,0f));
            var smokeMain = cloud.main;
            smokeMain.startDelay = .043f;
            XM777VfxAuthoring.ConfigureBillows(cloud, 1.8f);
            foreach (var system in root.GetComponentsInChildren<ParticleSystem>())
            {
                var main = system.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Path);
            return prefab.GetComponent<Betty7Burst>();
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static Material Load(string name)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(Materials + name + ".mat");
        if (!material) throw new FileNotFoundException("Missing Betty7 particle material", name);
        return material;
    }
}

