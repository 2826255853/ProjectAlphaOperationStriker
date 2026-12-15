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
    public static class AfterThunderStage
    {
        internal const string ScenePath = "Assets/Editor/AfterThunderStage.unity";
        internal const string TimelinePath = "Assets/Editor/AfterThunder.playable";
        internal const string MiddleSpawn = "enemy-spawn-middle";

        [MenuItem("Tools/Alpha Striker/雷霆之后/更新独立布景", false, 120)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetSceneByPath(ScenePath).isLoaded)
                throw new InvalidOperationException("请先退出播放并关闭独立布景。");
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
            if (!timeline)
            {
                timeline = AfterThunderTimeline.Create();
                AssetDatabase.CreateAsset(timeline, TimelinePath);
                foreach (var track in timeline.GetOutputTracks())
                {
                    AssetDatabase.AddObjectToAsset(track, timeline);
                    foreach (var clip in track.GetClips())
                    {
                        clip.asset.name = clip.displayName;
                        AssetDatabase.AddObjectToAsset(clip.asset, timeline);
                    }
                }
                EditorUtility.SetDirty(timeline);
                AssetDatabase.SaveAssetIfDirty(timeline);
            }
            var shots = timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Single().GetClips().ToArray();
            if (shots.Length != 8 || shots.Any(s => !s.asset) ||
                Math.Abs(shots.Max(s => s.end) - AfterThunderTimeline.Length) > .0001)
                throw new InvalidOperationException("镜头轨道不完整。");
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = AfterThunderTimeline.Length;
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssetIfDirty(timeline);
            if (Math.Abs(timeline.duration - AfterThunderTimeline.Length) > .0001)
                throw new InvalidOperationException("导演时长与分镜不符。");

            var source = Application.isBatchMode
                ? EditorSceneManager.OpenScene(TF04FoundryBossAuthoring.ScenePath)
                : EditorSceneManager.OpenPreviewScene(TF04FoundryBossAuthoring.ScenePath);
            Scene stage = default;
            var active = SceneManager.GetActiveScene();
            try
            {
                var roots = source.GetRootGameObjects();
                var markers = roots.SelectMany(o => o.GetComponentsInChildren<MapForgeObjectProperties>(true));
                Vector3 origin = markers.Single(m => m.objectId == "door-head-0").transform.position;
                origin.y = 0;
                stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(stage);
                var gate = new GameObject("Freight gate").transform;
                gate.position = origin;
                // Keep the lane position without importing the gameplay spawner into the preview.
                var spawn = new GameObject(MiddleSpawn).transform;
                spawn.SetParent(gate, false);
                Vector3 entrance = markers.Single(m => m.objectId == MiddleSpawn).transform.position;
                spawn.position = new Vector3(entrance.x, origin.y, entrance.z);
                var scenery = new GameObject("Foundry | static scenery").transform;
                foreach (var r in roots.SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true)))
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || !r.TryGetComponent(out MeshFilter mf) ||
                        !mf.sharedMesh || !r.bounds.Intersects(new Bounds(origin + Vector3.back*33, new Vector3(86,55,110)))) continue;
                    var sourceMarker = r.GetComponentInParent<MapForgeObjectProperties>();
                    if (!sourceMarker || sourceMarker.GetComponent<EnemySpawnPoint>()) continue;
                    var part = new GameObject(sourceMarker.objectId).transform;
                    part.SetParent(scenery);
                    part.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                    part.localScale = r.transform.lossyScale;
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                    part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
                }
                if (scenery.childCount == 0) throw new InvalidOperationException("未找到货运通道网格。");
                var floor = new GameObject("Foot support").AddComponent<BoxCollider>();
                floor.transform.position = origin + new Vector3(0,-.1f,-30);
                floor.size = new Vector3(18, .2f, 86);
                var light = new GameObject("Moon").AddComponent<Light>();
                light.type = LightType.Directional;
                light.shadows = LightShadows.Soft;
                var night = roots.SelectMany(o => o.GetComponentsInChildren<FacilityNightLighting>(true)).Single();
                EditorUtility.CopySerialized(night, light.gameObject.AddComponent<FacilityNightLighting>());
                var director = new GameObject("雷霆之后").AddComponent<PlayableDirector>();
                director.playOnAwake = false;
                director.extrapolationMode = DirectorWrapMode.None;
                // The editor preview binds the timeline after the play scene has loaded.
                if (!EditorSceneManager.SaveScene(stage, ScenePath))
                    throw new InvalidOperationException(ScenePath);
                Debug.Log($"AFTER_THUNDER_STAGE_OK meshes={scenery.childCount} origin={origin} spawn={spawn.position} duration={timeline.duration:F3}");
            }
            finally
            {
                if (active.IsValid()) SceneManager.SetActiveScene(active);
                if (stage.IsValid()) EditorSceneManager.CloseScene(stage, true);
                if (!Application.isBatchMode) EditorSceneManager.ClosePreviewScene(source);
            }
        }
    }
}
