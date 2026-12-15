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
        Transform left = nodes.Single(node => node.name == "BowSmoke_L");
        Transform right = nodes.Single(node => node.name == "BowSmoke_R");
        var serialized = new SerializedObject(boss.AddComponent<TF04SmokeGrenadeEffects>());
        serialized.FindProperty("leftLauncher").objectReferenceValue = left;
        serialized.FindProperty("rightLauncher").objectReferenceValue = right;
        serialized.FindProperty("releaseSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "TF04GrenadeAction.wav");
        serialized.FindProperty("launchSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "TF04GrenadeReport.wav");
        serialized.FindProperty("impactSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Art + "TF04GrenadeCaseClink.wav");
        serialized.FindProperty("smokeMaterial").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/DualMissileExhaust/Materials/AirburstSoot.mat");
        serialized.FindProperty("grenadeModel").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<GameObject>(GrenadeModel);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }
}
