using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Scenery = AlphaStriker.Cinematics.AfterThunderScenery;

namespace AlphaStriker.Cinematics
{
    public static partial class AfterThunderSetAuthoring
    {
        internal const string ManifestPath = "Assets/Editor/MapForge/MapSources/after-thunder-bindings.json";
        internal const string SharedPath = "Assets/Models/FacilityPeriphery/AfterThunder";

        [Serializable] internal sealed class Manifest { public Entry[] entries; }
        [Serializable] internal sealed class Entry
        {
            public string batch, key, anchor, objectId, generatedGroup, generatedKey;
            public string rendererPath, prefabGuid, action, binding, bindingPath, hitPath;
            public int rendererIndex;
            public bool originalEnabled = true, fullyCovered, preview;
            public Vector3 localPosition, localEulerAngles, localScale = Vector3.one;
            public string preservedGameplay, conflictReason, shots, beforeScreenshot, afterScreenshot, status;
        }

        enum Action { Add, Reuse, Replace, PerformanceOnly, PreviewOnly, Keep, Conflict }
        static readonly string[] Labels = { "新增", "复用", "换外观", "仅演出", "仅预览", "保留正式", "冲突" };

        sealed class Row
        {
            public Entry entry;
            public Action action;
            public Scenery.Item applied;
            public GameObject prefab;
            public Renderer original;
            public Scenery.Slot slot;
            public Scenery.Slot ImpactSlot => string.IsNullOrEmpty(entry.hitPath) ? Scenery.Slot.None : Scenery.ImpactSlot(slot);
            public Pose pose;
            public string error;
            public readonly List<string> notes = new();
            public bool Writes => entry.status == "Approved" &&
                (action == Action.Add || action == Action.Reuse || action == Action.Replace);
        }

        sealed class Comparison
        {
            public Scenery root;
            public AfterThunderBindings bindings;
            public Row[] rows;
            public string Description => string.Join("\n", rows.Select(row =>
                $"[{Labels[(int)(row.error == null ? row.action : Action.Conflict)]}] " +
                $"{row.entry.batch} {row.entry.key} ({row.entry.status})" +
                (row.applied == null ? "" : " 已应用") +
                $" 锚点={row.entry.anchor}/{row.entry.objectId} 镜头={row.entry.shots}" +
                (row.original ? $" 原 Renderer={row.entry.rendererPath}[{row.entry.rendererIndex}] 原启用={row.entry.originalEnabled}" : "") +
                (row.prefab ? $" GUID={row.entry.prefabGuid} 局部位姿={row.entry.localPosition}/{row.entry.localEulerAngles}/{row.entry.localScale}" : "") +
                $" 保留={row.entry.preservedGameplay} 截图={row.entry.beforeScreenshot} → {row.entry.afterScreenshot}" +
                $" {row.error} {row.entry.conflictReason} {string.Join(" | ", row.notes)}"));
        }

        internal static Manifest LoadManifest(string path = ManifestPath) =>
            JsonUtility.FromJson<Manifest>(File.ReadAllText(path)) ??
            throw new InvalidDataException("迁移清单无法读取。");

        internal static string Compare(Scene scene, Manifest manifest) => Inspect(scene, manifest).Description;

        static Comparison Inspect(Scene scene, Manifest manifest)
        {
            var roots = scene.GetRootGameObjects();
            var sceneryRoots = roots.Where(root => root.name == Scenery.RootName).ToArray();
            if (sceneryRoots.Length > 1 || (sceneryRoots.Length == 1 && !sceneryRoots[0].GetComponent<Scenery>()))
                throw new InvalidOperationException("After Thunder Scenery 根重名或缺少迁移记录。");
            var root = sceneryRoots.SingleOrDefault()?.GetComponent<Scenery>();
            var directors = roots.SelectMany(go => go.GetComponentsInChildren<AfterThunderBindings>(true)).ToArray();
            var bindings = directors.Length == 1 ? directors[0] : null;
            var markers = roots.SelectMany(go => go.GetComponentsInChildren<MapForgeObjectProperties>(true))
                .ToLookup(marker => marker.objectId);
            var map = MapForgeSceneOrganization.Parse(File.ReadAllText(DoubleLayerFacilityAuthoring.SourcePath))
                .objects.ToDictionary(node => node.id);

            var entries = manifest.entries ?? throw new InvalidDataException("清单缺少 entries。");
            if (entries.Any(entry => entry == null)) throw new InvalidDataException("清单含空行。");
            var keys = entries.ToLookup(entry => entry.key);
            var items = (root ? root.items : Array.Empty<Scenery.Item>()).ToLookup(item => item.key);
            var rows = entries.Select(entry =>
            {
                var row = new Row { entry = entry };
                try
                {
                    Require(entry.batch?.Length == 2 && entry.batch[0] == 'M' && entry.batch[1] >= '1' &&
                        entry.batch[1] <= '6', "批次必须是 M1–M6。");
                    Require(!string.IsNullOrWhiteSpace(entry.key) && entry.key.Contains("/") &&
                        keys[entry.key].Count() == 1 && items[entry.key].Count() <= 1, "过场键为空或重复。");
                    Require(Enum.TryParse(entry.action, out row.action) && Enum.IsDefined(typeof(Action), row.action), "未知处理方式。");
                    Require(entry.status == "Planned" || entry.status == "Approved", "验收状态必须为 Planned 或 Approved。");
                    Require(row.action != Action.Conflict, "待解决的外观冲突。");
                    row.applied = items[entry.key].SingleOrDefault();

                    Transform source = null;
                    if (!string.IsNullOrEmpty(entry.objectId))
                    {
                        Require(markers[entry.objectId].Count() == 1, $"地图锚点 {entry.objectId} 缺失或重复。");
                        source = markers[entry.objectId].Single().transform;
                        if (map.TryGetValue(entry.objectId, out var node))
                            DescribeMapDifference(node, map, source, row);
                        else row.notes.Add("地图源无此 ID，场景保留手工件");
                    }
                    else if (!string.IsNullOrEmpty(entry.generatedGroup))
                    {
                        var group = roots.Where(go => go.name == entry.generatedGroup).ToArray();
                        Require(group.Length == 1, $"生成组 {entry.generatedGroup} 缺失或重复。");
                        source = ResolvePath(group[0].transform, entry.generatedKey);
                    }

                    if (row.action == Action.Reuse || row.action == Action.Replace)
                    {
                        Require(source, "旧 Renderer 缺少来源。");
                        var renderers = ResolvePath(source, entry.rendererPath).GetComponents<Renderer>();
                        Require(entry.rendererIndex >= 0 && entry.rendererIndex < renderers.Length, "旧 Renderer 序号无效。");
                        row.original = renderers[entry.rendererIndex];
                        Require(string.IsNullOrEmpty(entry.objectId) ||
                            row.original.GetComponentInParent<MapForgeObjectProperties>() == source.GetComponent<MapForgeObjectProperties>(),
                            "旧 Renderer 属于另一个地图对象。");
                        row.notes.Add("旧材质 " + string.Join(", ", row.original.sharedMaterials.Select(AssetName)));
                    }

                    if (!row.Writes) return row;
                    Require(bindings, "导演绑定缺失或重复。");
                    Require(source, "缺少可定位的地图件或生成件。");
                    row.pose = Placement(scene, bindings, source, entry);
                    if (!string.IsNullOrEmpty(entry.binding))
                        Require(Enum.TryParse(entry.binding, out row.slot) && Enum.IsDefined(typeof(Scenery.Slot), row.slot), "未知重绑字段。");
                    if (!string.IsNullOrEmpty(entry.prefabGuid))
                    {
                        var path = AssetDatabase.GUIDToAssetPath(entry.prefabGuid);
                        Require(path.StartsWith(SharedPath + "/", StringComparison.Ordinal), "共享预制体必须位于 " + SharedPath);
                        row.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        Require(row.prefab && PrefabUtility.IsPartOfPrefabAsset(row.prefab), "共享预制体 GUID 无效。");
                        RequireRenderOnly(row.prefab, persistent: true);
                        row.notes.Add("共享材质 " + string.Join(", ", row.prefab.GetComponentsInChildren<Renderer>(true)
                            .SelectMany(renderer => renderer.sharedMaterials).Select(AssetName).Distinct()));
                    }
                    Require(row.action == Action.Reuse || row.prefab, "新增或换外观缺少共享预制体。");
                    Require(row.action != Action.Replace || entry.fullyCovered, "只有完整覆盖的旧 Renderer 可以停用。");
                    if (row.original)
                    {
                        Require((row.applied?.originalEnabled ?? row.original.enabled) == entry.originalEnabled,
                            "原 Renderer 启用值与清单不同。");
                        if (row.applied != null)
                            Require(row.applied.original == row.original &&
                                row.original.sharedMaterials.SequenceEqual(row.applied.originalMaterials) &&
                                row.original.enabled == (row.applied.action == "Replace" ? false : row.applied.originalEnabled),
                                "旧 Renderer 或其材质有手工改动，请先复核两边的差异。");
                    }
                    if (row.applied != null)
                    {
                        VerifyOwnership(row.applied, row);
                        if (row.slot != Scenery.Slot.None && Scenery.GetBinding(bindings, row.slot) != row.applied.target)
                            row.notes.Add("导演字段需重绑 " + row.slot);
                    }
                    if (row.slot != Scenery.Slot.None)
                        ResolvePath(row.action == Action.Reuse ? row.original.transform : row.prefab.transform, entry.bindingPath);
                    if (!string.IsNullOrEmpty(entry.hitPath))
                    {
                        Require(row.prefab && row.ImpactSlot != Scenery.Slot.None, "爆点必须关联共享墙面。");
                        ResolvePath(row.prefab.transform, entry.hitPath);
                    }
                }
                catch (InvalidOperationException ex) { row.error = ex.Message; }
                return row;
            }).ToArray();

            FlagDuplicateClaims(rows.Where(row => row.Writes && row.original), row => row.original,
                "同一旧 Renderer 被多次认领。");
            FlagDuplicateClaims(rows.Where(row => row.Writes && row.slot != Scenery.Slot.None), row => row.slot,
                "同一导演字段被多次认领。");
            foreach (var row in rows.Where(row => row.Writes && row.ImpactSlot != Scenery.Slot.None))
                if (rows.Any(other => other.Writes && other.slot == row.ImpactSlot))
                    row.error = "同一爆点被多次认领。";
            foreach (var row in rows.Where(row => row.Writes))
            {
                if (items.SelectMany(group => group).Any(item => item.key != row.entry.key &&
                    ((row.original && row.original == item.original) ||
                     (row.slot != Scenery.Slot.None && (row.slot == item.slot ||
                        (item.hit && row.slot == Scenery.ImpactSlot(item.slot)))) ||
                     (row.ImpactSlot != Scenery.Slot.None && row.ImpactSlot == item.slot))))
                    row.error = "旧件或导演字段已被其他已应用条目认领。";
            }

            return new Comparison { root = root, bindings = bindings, rows = rows };
        }

        static void FlagDuplicateClaims<T>(IEnumerable<Row> rows, Func<Row, T> selector, string error)
        {
            foreach (var group in rows.GroupBy(selector).Where(group => group.Count() > 1))
                foreach (var row in group) row.error = error;
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        internal static Transform ResolvePath(Transform root, string path)
        {
            foreach (var part in (path ?? "").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var matches = root.Cast<Transform>().Where(child => child.name == part).ToArray();
                Require(matches.Length == 1, $"路径 {path} 的节点 {part} 缺失或重复。");
                root = matches[0];
            }
            return root;
        }

        static string AssetName(Object asset) => asset ?
            $"{asset.name} ({AssetDatabase.GetAssetPath(asset)})" : "缺失";

        static void DescribeMapDifference(MapForgeSceneOrganization.Node node,
            Dictionary<string, MapForgeSceneOrganization.Node> map, Transform source, Row row)
        {
            Vector3 Vec(float[] values) => new(values[0], values[1], values[2]);
            Matrix4x4 World(MapForgeSceneOrganization.Node item)
            {
                var r = Vec(item.transform.rotation) * Mathf.Rad2Deg;
                var local = Matrix4x4.TRS(Vec(item.transform.position),
                    Quaternion.AngleAxis(r.x, Vector3.right) * Quaternion.AngleAxis(r.y, Vector3.up) *
                    Quaternion.AngleAxis(r.z, Vector3.forward), Vec(item.transform.scale));
                return !string.IsNullOrEmpty(item.parentId) && map.TryGetValue(item.parentId, out var parent)
                    ? World(parent) * local : local;
            }
            var authored = World(node);
            if (Vector3.Distance(authored.GetColumn(3), source.position) > .01f ||
                Quaternion.Angle(authored.rotation, source.rotation) > .1f ||
                Vector3.Distance(authored.lossyScale, source.lossyScale) > .01f)
                row.notes.Add($"地图源 {authored.GetColumn(3)} 与场景 {source.position} 的位姿有差异，采用场景位姿");
            row.notes.Add($"地图源材质 {node.color}/{node.material?.type}");
        }

        static Pose Placement(Scene scene, AfterThunderBindings bindings, Transform source, Entry entry)
        {
            var frame = DoubleLayerFacilityAuthoring.ResolveAfterThunderSceneryFrame(scene, bindings, source, entry.anchor);
            Require(Finite(entry.localPosition) && Finite(entry.localEulerAngles) && Finite(entry.localScale) &&
                entry.localScale.x > 0 && entry.localScale.y > 0 && entry.localScale.z > 0, "局部位姿或缩放无效。");
            Vector3 position = frame.position + frame.rotation * entry.localPosition;
            if (entry.key == DoubleLayerFacilityAuthoring.FrontBridgeKey)
            {
                position.x = DoubleLayerFacilityAuthoring.FrontBridgeRoadCenterX(scene);
                position.z = Mathf.Round(position.z);
            }
            return new Pose(position, frame.rotation * Quaternion.Euler(entry.localEulerAngles));
        }

        static bool Finite(Vector3 value) =>
            float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
