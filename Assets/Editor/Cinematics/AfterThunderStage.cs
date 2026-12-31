using System;
using System.Collections.Generic;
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
        internal const string ScenePath = "Assets/Scenes/Dev/AfterThunderStage.unity";
        internal const string TimelinePath = AfterThunderAuthoring.TimelinePath;
        internal const string MiddleSpawn = "enemy-spawn-middle";

        [MenuItem("Tools/Alpha Striker/雷霆之后/更新独立布景", false, 120)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetSceneByPath(ScenePath).isLoaded)
                throw new InvalidOperationException("请先退出播放并关闭独立布景。");
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
            if (!timeline) throw new InvalidOperationException("Missing authored Timeline: " + TimelinePath);
            var shots = timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Single().GetClips().ToArray();
            if (shots.Length != 8 || shots.Any(s => !s.asset) ||
                Math.Abs(shots.Max(s => s.end) - AfterThunderTimeline.Length) > .0001)
                throw new InvalidOperationException("镜头轨道不完整。");
            if (Math.Abs(timeline.duration - AfterThunderTimeline.Length) > .0001)
                throw new InvalidOperationException("导演时长与分镜不符。");

            var source = EditorSceneManager.OpenPreviewScene(TF04FoundryBossAuthoring.ScenePath);
            try { BuildFrom(source, ScenePath); }
            finally { EditorSceneManager.ClosePreviewScene(source); }
        }

        internal static void BuildFrom(Scene source, string outputPath)
        {
            Scene stage = default;
            var active = SceneManager.GetActiveScene();
            try
            {
                var roots = source.GetRootGameObjects();
                var bindings = roots.SelectMany(o => o.GetComponentsInChildren<AfterThunderBindings>(true)).Single();
                var gateFrame = DoubleLayerFacilityAuthoring.ResolveAfterThunderSceneryFrame(source, bindings,
                    bindings.gateSource, "Gate");
                var middleFrame = DoubleLayerFacilityAuthoring.ResolveAfterThunderSceneryFrame(source, bindings,
                    bindings.middleRouteStart, "Middle");
                Vector3 origin = gateFrame.position;
                stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(stage);
                var gate = new GameObject("Freight gate").transform;
                gate.SetPositionAndRotation(origin, gateFrame.rotation);
                // Keep the lane position without importing the gameplay spawner into the preview.
                var spawn = new GameObject(MiddleSpawn).transform;
                spawn.SetParent(gate, false);
                spawn.SetPositionAndRotation(middleFrame.position, middleFrame.rotation);
                var scenery = new GameObject("Foundry | static scenery").transform;
                var provenance = scenery.gameObject.AddComponent<AfterThunderScenery>();
                var samples = new List<AfterThunderScenery.Sample>();
                var copies = new Dictionary<Renderer, Renderer>();
                var migration = AfterThunderSetAuthoring.FindScenery(source);
                var replacements = (migration ? migration.items : Array.Empty<AfterThunderScenery.Item>())
                    .Where(item => item.action == "Replace").ToDictionary(item => item.original);
                foreach (var r in roots.SelectMany(o => o.GetComponentsInChildren<MeshRenderer>(true)))
                {
                    bool visible = replacements.TryGetValue(r, out var replacement)
                        ? !replacement.preview && replacement.originalEnabled : r.enabled;
                    if (!visible || !r.gameObject.activeInHierarchy || !r.TryGetComponent(out MeshFilter mf) ||
                        !mf.sharedMesh || !r.bounds.Intersects(new Bounds(origin + Vector3.back*33, new Vector3(86,55,110)))) continue;
                    var sourceMarker = r.GetComponentInParent<MapForgeObjectProperties>();
                    if (!sourceMarker || sourceMarker.GetComponent<EnemySpawnPoint>()) continue;
                    var sample = CopySample(scenery, sourceMarker, r);
                    copies.Add(r, sample.renderer);
                    samples.Add(sample);
                }
                if (scenery.childCount == 0) throw new InvalidOperationException("未找到货运通道网格。");
                provenance.samples = samples.ToArray();
                CopySharedGroups(migration, copies);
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
                if (!EditorSceneManager.SaveScene(stage, outputPath))
                    throw new InvalidOperationException(outputPath);
                Debug.Log($"AFTER_THUNDER_STAGE_OK meshes={scenery.childCount} origin={origin} spawn={spawn.position}");
            }
            finally
            {
                if (active.IsValid()) SceneManager.SetActiveScene(active);
                if (stage.IsValid()) EditorSceneManager.CloseScene(stage, true);
            }
        }

        internal static void RefreshFrontEdge(Scene source)
        {
            const string id = DoubleLayerFacilityAuthoring.FrontRailId;
            var marker = source.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MapForgeObjectProperties>())
                .Single(part => part.objectId == id);
            var stage = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var provenance = stage.GetRootGameObjects().Select(root => root.GetComponent<AfterThunderScenery>())
                    .Single(component => component && component.samples.Length > 0);
                foreach (var sample in provenance.samples.Where(sample => sample.objectId == id))
                    Object.DestroyImmediate(sample.renderer.gameObject);
                provenance.samples = provenance.samples.Where(sample => sample.objectId != id).Concat(
                    marker.GetComponentsInChildren<MeshRenderer>().Where(renderer => renderer.enabled)
                        .Select(renderer => CopySample(provenance.transform, marker, renderer))).ToArray();
                EditorSceneManager.MarkSceneDirty(stage);
                if (!EditorSceneManager.SaveScene(stage)) throw new InvalidOperationException("Could not save " + ScenePath);
            }
            finally { EditorSceneManager.CloseScene(stage, true); }
        }

        private static AfterThunderScenery.Sample CopySample(Transform scenery, MapForgeObjectProperties marker, MeshRenderer source)
        {
            var part = new GameObject(marker.objectId).transform;
            part.SetParent(scenery);
            part.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            part.localScale = source.transform.lossyScale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var copy = part.gameObject.AddComponent<MeshRenderer>();
            copy.sharedMaterials = source.sharedMaterials;
            return new AfterThunderScenery.Sample
            {
                objectId = marker.objectId,
                rendererPath = AnimationUtility.CalculateTransformPath(source.transform, marker.transform),
                rendererIndex = Array.IndexOf(source.GetComponents<Renderer>(), source),
                renderer = copy
            };
        }

        static void CopySharedGroups(AfterThunderScenery source, Dictionary<Renderer, Renderer> copies)
        {
            if (!source || !source.items.Any(item => item.preview)) return;
            var root = new GameObject(AfterThunderScenery.RootName).AddComponent<AfterThunderScenery>();
            var items = new List<AfterThunderScenery.Item>();
            foreach (var item in source.items.Where(item => item.preview))
            {
                Transform instance = null, hit = null;
                Transform target;
                if (item.instance)
                {
                    var batch = root.transform.Find(item.batch);
                    if (!batch)
                    {
                        batch = new GameObject(item.batch).transform;
                        batch.SetParent(root.transform, false);
                    }
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(item.prefabGuid));
                    instance = ((GameObject)PrefabUtility.InstantiatePrefab(asset, batch)).transform;
                    instance.SetPositionAndRotation(item.position, item.rotation);
                    instance.localScale = item.scale;
                    target = AfterThunderSetAuthoring.ResolvePath(instance,
                        AnimationUtility.CalculateTransformPath(item.target, item.instance));
                    if (item.hit)
                        hit = AfterThunderSetAuthoring.ResolvePath(instance,
                            AnimationUtility.CalculateTransformPath(item.hit, item.instance));
                }
                else
                {
                    if (!item.original || !copies.TryGetValue(item.original, out var copy) || item.target != item.original.transform)
                        throw new InvalidOperationException("独立布景无法解析复用目标 " + item.key);
                    target = copy.transform;
                }
                items.Add(new AfterThunderScenery.Item
                {
                    batch = item.batch, key = item.key, prefabGuid = item.prefabGuid, instance = instance,
                    target = target, hit = hit, slot = item.slot, preview = true
                });
            }
            root.items = items.ToArray();
        }
    }
}
