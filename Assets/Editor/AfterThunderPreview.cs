using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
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
        static AfterThunderPlayer player;
        static bool allowAsyncShaders;
        static float timeScale;
        static bool visible;
        static CursorLockMode cursor;
        static float volume;
        static bool paused;
        static bool saved;
        static Transform gate;
        static int startupFrames;
        static bool pendingPlay;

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
                CinematicPreviewWindow.CancelIfOwned(director);
                if (director.playableGraph.IsValid()) director.Stop();
                director.timeUpdateMode = DirectorUpdateMode.GameTime;
                director.time = 0;
                if (auto) director.Play();
                else CinematicPreviewWindow.Bind(director);
                return;
            }
            // A launch from a cold editor can precede the first Scene view render.
            // Let URP create its resources before changing play scenes.
            pendingPlay = auto;
            startupFrames = 0;
            EditorApplication.update -= StartWhenReady;
            StartWhenReady();
        }

        static void StartWhenReady()
        {
            EditorApplication.update -= StartWhenReady;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (GraphicsSettings.currentRenderPipeline && RenderPipelineManager.currentPipeline == null &&
                startupFrames++ < 12)
            {
                SceneView.RepaintAll();
                EditorApplication.QueuePlayerLoopUpdate();
                EditorApplication.update += StartWhenReady;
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
            SessionState.SetBool(AutoPlay, pendingPlay);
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
            try { BindScene(scene); }
            catch
            {
                Shutdown();
                throw;
            }
        }

        static void BindScene(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            director = roots.Select(o => o.GetComponent<PlayableDirector>()).Single(d => d);
            var night = roots.Select(o => o.GetComponent<FacilityNightLighting>()).Single(n => n);
            gate = roots.Single(o => o.name == "Freight gate").transform;
            // Editor-only assets can be stripped from serialized scene references on reload.
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(AfterThunderStage.TimelinePath);
            if (!timeline || timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Count() != 1 ||
                Math.Abs(timeline.duration - AfterThunderTimeline.Length) > .0001)
                throw new InvalidOperationException("《雷霆之后》Timeline 缺失或时长不完整。");
            director.playableAsset = timeline;
            director.playOnAwake = false;
            player = director.gameObject.AddComponent<AfterThunderPlayer>();
            float fov = Camera.main ? Camera.main.fieldOfView : 80f;
            timeScale = Time.timeScale;
            cursor = Cursor.lockState;
            visible = Cursor.visible;
            volume = AudioListener.volume;
            paused = AudioListener.pause;
            saved = true;

            // Game bootstraps run in every play scene, including an empty one. Never touch another scene.
            foreach (var root in roots)
            {
                if (root == director.gameObject || root.GetComponent<FacilityNightLighting>() ||
                    root.name == "Freight gate" || root.name == "Foot support" || root.name == "Foundry | static scenery" ||
                    (root.name == AfterThunderScenery.RootName && root.GetComponent<AfterThunderScenery>())) continue;
                root.SetActive(false);
            }
            Time.timeScale = 1;
            AudioListener.pause = false;
            AudioListener.volume = 1;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            night.SetHour(22);
            view = new GameObject("First person | door").AddComponent<AfterThunderView>();
            view.transform.SetPositionAndRotation(gate.position + new Vector3(-3.15f, 1.68f, 3.25f),
                Quaternion.Euler(-3.5f, 174, 0));
            view.eye = new GameObject("Preview eye").AddComponent<Camera>();
            view.eye.transform.SetParent(view.transform, false);
            view.eye.fieldOfView = fov;
            view.eye.nearClipPlane = .04f;
            view.eye.farClipPlane = 550;
            view.eye.gameObject.AddComponent<AudioListener>();
            view.gameObject.AddComponent<AfterThunderPreviewInput>().view = view;
            var scenery = roots.Single(o => o.name == "Foundry | static scenery").transform;
            var bindings = director.gameObject.AddComponent<AfterThunderBindings>();
            bindings.definition = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(AfterThunderAuthoring.DefinitionPath);
            bindings.director = director;
            bindings.gateAnchor = gate;
            bindings.middleSpawnAnchor = gate.Find(AfterThunderStage.MiddleSpawn);
            bindings.wallFarAnchor = scenery.Find("front-wall-2");
            bindings.wallNearAnchor = scenery.Find("front-wall-1");
            BindSharedScenery(scene, bindings);
            bindings.playerEye = view.eye.transform;
            player.ConfigurePreview(bindings, view, CreateStandIn, CinematicPreviewWindow.ReportEvent, RestoreShaders);
            director.timeUpdateMode = DirectorUpdateMode.GameTime;
            bool auto = SessionState.GetBool(AutoPlay, false);
            SessionState.EraseBool(AutoPlay);
            if (auto) director.Play();
            else CinematicPreviewWindow.Bind(director);
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            Debug.Log($"AFTER_THUNDER_READY fov={fov} duration={director.duration:F3}");
        }

        internal static void BindSharedScenery(Scene scene, AfterThunderBindings bindings)
        {
            var shared = AfterThunderSetAuthoring.FindScenery(scene);
            if (!shared) return;
            foreach (var item in shared.items)
            {
                AfterThunderScenery.SetBinding(bindings, item.slot, item.target);
                if (item.hit)
                    AfterThunderScenery.SetBinding(bindings, AfterThunderScenery.ImpactSlot(item.slot), item.hit);
            }
        }

        static GameObject CreateStandIn(Transform world, Vector3 spawn, Vector3 halt)
        {
            allowAsyncShaders = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var cradle = new GameObject("Display only").transform;
            cradle.SetParent(world, false);
            cradle.gameObject.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
            var boss = Object.Instantiate(prefab, spawn, Quaternion.identity, cradle);
            foreach (var b in boss.GetComponentsInChildren<MonoBehaviour>(true))
                if (b && !(b is TF04FoundryBossMovement) && !(b is TF04LanceEffects)) b.enabled = false;
            foreach (var c in boss.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (var a in boss.GetComponentsInChildren<AudioSource>(true)) a.playOnAwake = false;
            boss.GetComponent<MonsterPathFollower>().InitializeAuthoredRoute(new[] { halt + Vector3.forward*12 }, 0, null);
            director.GetComponent<AfterThunderBindings>().station = boss.GetComponentsInChildren<Transform>(true).First(n => n.name == "RemoteStation_Yaw");
            boss.SetActive(false);
            cradle.gameObject.SetActive(true);
            return boss;
        }

        static void RestoreShaders() => ShaderUtil.allowAsyncCompilation = allowAsyncShaders;

        static void Shutdown()
        {
            EditorApplication.update -= StartWhenReady;
            EditorApplication.delayCall -= SetUp;
            if (director) CinematicPreviewWindow.CancelIfOwned(director);
            if (player) player.ResetTake();
            if (saved)
            {
                saved = false;
                Time.timeScale = timeScale;
                AudioListener.pause = paused;
                AudioListener.volume = volume;
                Cursor.lockState = cursor;
                Cursor.visible = visible;
            }
            player = null;
            if (view) Object.DestroyImmediate(view.gameObject);
            gate = null;
            view = null;
            director = null;
        }
    }
}
