using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class TF04SmokeGrenadeEffectsAuthoring
{
    private const string Art = "Assets/Models/ThunderFoundryBoss/";
    private const string GrenadeModel = "Assets/Models/ThunderFoundryBoss/TF04_TankSmokeGrenade.fbx";

    internal static void Attach(GameObject boss, Transform visual)
    {
        Transform[] nodes = visual.GetComponentsInChildren<Transform>(true);
        var serialized = new SerializedObject(boss.AddComponent<TF04SmokeGrenadeEffects>());
        serialized.FindProperty("leftLauncher").objectReferenceValue = nodes.Single(node => node.name == "BowSmoke_L_66mmSocket");
        serialized.FindProperty("rightLauncher").objectReferenceValue = nodes.Single(node => node.name == "BowSmoke_R_66mmSocket");
        serialized.FindProperty("rearLeftLauncher").objectReferenceValue = nodes.Single(node => node.name == "SternSmoke_L_66mmSocket");
        serialized.FindProperty("rearRightLauncher").objectReferenceValue = nodes.Single(node => node.name == "SternSmoke_R_66mmSocket");
        serialized.FindProperty("releaseSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "TF04GrenadeAction.wav");
        serialized.FindProperty("launchSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "TF04GrenadeReport.wav");
        serialized.FindProperty("impactSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "TF04GrenadeCaseClink.wav");
        BindScreen(serialized);
        serialized.FindProperty("grenadeModel").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(GrenadeModel);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void BindScreen(SerializedObject serialized)
    {
        const string folder = Art + "SmokeGrenade/";
        var burst = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "TF04SmokeBurst.prefab");
        var screen = AssetDatabase.LoadAssetAtPath<ParticleSystem>(folder + "TF04SmokeScreen.prefab");
        if (!burst || !screen) throw new MissingReferenceException("Missing TF-04 smoke grenade effects in " + folder);
        serialized.FindProperty("burstPrefab").objectReferenceValue = burst;
        serialized.FindProperty("screenPrefab").objectReferenceValue = screen;
    }
}
