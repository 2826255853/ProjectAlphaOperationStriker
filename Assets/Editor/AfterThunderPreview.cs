using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    [InitializeOnLoad]
    public static class AfterThunderPreview
    {
        const string PreviousScene = "AlphaStriker.AfterThunder.Previous";
        const string AutoPlay = "AlphaStriker.AfterThunder.AutoPlay";
        static PlayableDirector director;
        static AfterThunderView view;
        static AfterThunderSequence sequence;
        static float timeScale;
        static bool visible;
        static CursorLockMode cursor;
        static float volume;
        static bool paused;

        static AfterThunderPreview()
        {
            EditorApplication.playModeStateChanged += OnMode;
            AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
        }

        [MenuItem("Tools/Alpha Striker/雷霆之后/直接播放", false, 100)]
        public static void Play() => Open(true);

        [MenuItem("Tools/Alpha Striker/雷霆之后/打开分段预览", false, 101)]
        public static void Prepare() => Open(false);

        static void Open(bool auto)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (!director) throw new InvalidOperationException("先退出当前关卡，再启动独立预览。");
                if (director.playableGraph.IsValid()) director.Stop();
                if (auto) director.Play();
                else CinematicPreviewWindow.Bind(director);
                return;
            }
            var stage = AssetDatabase.LoadAssetAtPath<SceneAsset>(AfterThunderStage.ScenePath);
            if (!stage)
            {
                AfterThunderStage.Build();
                stage = AssetDatabase.LoadAssetAtPath<SceneAsset>(AfterThunderStage.ScenePath);
            }
            if (!stage) throw new InvalidOperationException(AfterThunderStage.ScenePath);
            SessionState.SetString(PreviousScene, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) ?? "");
            SessionState.SetBool(AutoPlay, auto);
            EditorSceneManager.playModeStartScene = stage;
            EditorApplication.EnterPlaymode();
        }

        static void RestoreStartScene()
        {
            string path = SessionState.GetString(PreviousScene, "#");
            if (path == "#") return;
            EditorSceneManager.playModeStartScene = path.Length == 0 ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            SessionState.EraseString(PreviousScene);
        }

        static void OnMode(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.EnteredEditMode || mode == PlayModeStateChange.EnteredPlayMode)
                RestoreStartScene();
            if (mode == PlayModeStateChange.ExitingPlayMode) Shutdown();
            if (mode != PlayModeStateChange.EnteredPlayMode ||
                SceneManager.GetActiveScene().path != AfterThunderStage.ScenePath) return;
            EditorApplication.delayCall += SetUp;
        }

        static void SetUp()
        {
            var scene = SceneManager.GetActiveScene();
            if (!Application.isPlaying || scene.path != AfterThunderStage.ScenePath || director) return;
            director = scene.GetRootGameObjects().Select(o => o.GetComponent<PlayableDirector>()).Single(d => d);
            // Editor-only assets can be stripped from serialized scene references on reload.
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(AfterThunderStage.TimelinePath);
            if (!timeline || timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Count() != 1 ||
                Math.Abs(timeline.duration - AfterThunderTimeline.Length) > .0001)
                throw new InvalidOperationException("《雷霆之后》Timeline 缺失或时长不完整。");
            director.playableAsset = timeline;
            float fov = Camera.main ? Camera.main.fieldOfView : 80f;
            timeScale = Time.timeScale;
            cursor = Cursor.lockState;
            visible = Cursor.visible;
            volume = AudioListener.volume;
            paused = AudioListener.pause;

            // Game bootstraps run in every play scene, including an empty one. Never touch another scene.
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == director.gameObject || root.GetComponent<FacilityNightLighting>() ||
                    root.name == "Freight gate" || root.name == "Foot support" || root.name == "Foundry | static scenery") continue;
                root.SetActive(false);
            }
            Time.timeScale = 1;
            AudioListener.pause = false;
            AudioListener.volume = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var night = Object.FindAnyObjectByType<FacilityNightLighting>();
            night.SetHour(22);
            var gate = GameObject.Find("Freight gate").transform;
            view = new GameObject("First person | door").AddComponent<AfterThunderView>();
            view.transform.SetPositionAndRotation(gate.position + new Vector3(-1.45f, 1.68f, 3.8f),
                Quaternion.Euler(-7, 177, 0));
            view.eye = new GameObject("Preview eye").AddComponent<Camera>();
            view.eye.transform.SetParent(view.transform, false);
            view.eye.fieldOfView = fov;
            view.eye.nearClipPlane = .04f;
            view.eye.farClipPlane = 550;
            view.eye.gameObject.AddComponent<AudioListener>();
            director.stopped += Stop;
            director.timeUpdateMode = DirectorUpdateMode.GameTime;
            bool auto = SessionState.GetBool(AutoPlay, false);
            SessionState.EraseBool(AutoPlay);
            if (auto) director.Play();
            else CinematicPreviewWindow.Bind(director);
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            Debug.Log($"AFTER_THUNDER_READY fov={fov} duration={director.duration:F3}");
        }

        internal static void Evaluate(PlayableDirector source)
        {
            if (director != source || !view || !Application.isPlaying) return;
            double time = source.time;
            if (sequence != null && time + .00001 < sequence.Time) Stop(source);
            if (sequence == null)
            {
                var timeline = (TimelineAsset)source.playableAsset;
                var shots = timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Single().GetClips().OrderBy(c => c.start).ToArray();
                sequence = new AfterThunderSequence(view, GameObject.Find("Freight gate").transform.position, shots);
            }
            sequence.Sample(time);
        }

        static void Stop(PlayableDirector source)
        {
            sequence?.Dispose();
            sequence = null;
        }

        static void Shutdown()
        {
            EditorApplication.delayCall -= SetUp;
            Stop(director);
            if (director) director.stopped -= Stop;
            if (view)
            {
                Time.timeScale = timeScale;
                AudioListener.pause = paused;
                AudioListener.volume = volume;
                Cursor.lockState = cursor;
                Cursor.visible = visible;
                Object.DestroyImmediate(view.gameObject);
            }
            view = null;
            director = null;
        }
    }
}
