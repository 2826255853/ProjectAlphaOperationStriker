using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class FacilityDevelopmentMenu
{
    private const string SkipWavesMenu = "Tools/Alpha Striker/开发者工具/跳过前 10 波，进入 Boss 等待";

    [MenuItem(SkipWavesMenu, true)]
    private static bool CanSkipWaves()
    {
        var flow = GameFlowManager.Instance;
        var waves = WaveManager.Instance;
        Scene scene = SceneManager.GetActiveScene();
        return EditorApplication.isPlaying && scene.path == DoubleLayerFacilityAuthoring.ScenePath
            && waves != null && waves.gameObject.scene == scene
            && flow != null && flow.CanSkipToBossPreparationForDevelopment;
    }

    [MenuItem(SkipWavesMenu)]
    private static void SkipWaves()
    {
        if (!CanSkipWaves()) return;
        if (!GameFlowManager.Instance.TrySkipToBossPreparationForDevelopment())
            Debug.LogWarning("开发者工具：未找到可用的出怪口，无法进入 Boss 等待。");
    }
}
