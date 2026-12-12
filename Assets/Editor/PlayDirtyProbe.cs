using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
static class PlayDirtyProbe
{
    const string Key = "PlayDirtyProbe.Active";
    static PlayDirtyProbe()
    {
        if (SessionState.GetBool(Key, false)) Listen();
    }
    static void Listen()
    {
        EditorSceneManager.sceneDirtied += OnDirty;
        EditorApplication.playModeStateChanged += Changed;
    }
    static void OnDirty(Scene scene)
    {
        if (!Application.isPlaying)
            Debug.Log("PROBE dirty " + scene.name + " " + System.Environment.StackTrace);
    }
    public static void Run()
    {
        SessionState.SetBool(Key, true);
        Listen();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/DOUBLE_LAYER_FACILITY.unity");
        Debug.Log("PROBE opened dirty=" + scene.isDirty);
        EditorApplication.delayCall += EditorApplication.EnterPlaymode;
    }
    static void Changed(PlayModeStateChange state)
    {
        Debug.Log("PROBE " + state + " dirty=" + SceneManager.GetActiveScene().isDirty);
        if (state == PlayModeStateChange.EnteredPlayMode)
            Later(EditorApplication.ExitPlaymode);
        if (state == PlayModeStateChange.EnteredEditMode)
            Later(() => {
                Debug.Log("PROBE end dirty=" + SceneManager.GetActiveScene().isDirty);
                SessionState.SetBool(Key, false);
                if (!SceneManager.GetActiveScene().isDirty) EditorApplication.Exit(0);
            });
    }
    static void Later(System.Action action)
    {
        double end = EditorApplication.timeSinceStartup + 5;
        EditorApplication.update += Check;
        void Check()
        {
            if (EditorApplication.timeSinceStartup < end) return;
            EditorApplication.update -= Check;
            action();
        }
    }
}
