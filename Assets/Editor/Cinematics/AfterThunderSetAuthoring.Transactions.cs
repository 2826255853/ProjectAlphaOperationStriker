using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
        internal static int Apply(Scene scene, Manifest manifest, string batch, string evidenceDir, bool rebindOnly = false)
        {
            RequireEditScene(scene);
            var comparison = Inspect(scene, manifest);
            var selected = comparison.rows.Where(row => row.entry.batch == batch).ToArray();
            FailOnConflicts(selected, comparison);
            var rows = selected.Where(row => row.Writes && (!rebindOnly || row.applied != null)).ToArray();
            foreach (var row in rows) Trial(row);
            var changed = rows.Where(row => NeedsUpdate(row, comparison.bindings)).ToArray();
            var anchorUpdates = DirectorAnchors(scene, comparison.bindings, rows)
                .Where(anchor => !SamePose(anchor.target, anchor.pose.position, anchor.pose.rotation, Vector3.one)).ToArray();
            if (changed.Length == 0 && anchorUpdates.Length == 0) return 0;

            Commit(scene, batch, evidenceDir, () =>
            {
                UpdateRows(scene, comparison, changed, anchorUpdates);
            }, candidate =>
            {
                var result = Inspect(candidate, manifest);
                FailOnConflicts(result.rows.Where(row => row.entry.batch == batch), result);
                foreach (var row in result.rows.Where(row => rows.Any(expected => expected.entry.key == row.entry.key)))
                    Require(row.applied != null && !NeedsUpdate(row, result.bindings), "保存后布景或重绑不一致 " + row.entry.key);
                ValidateDirectorAnchors(candidate, result.bindings,
                    result.rows.Where(row => rows.Any(expected => expected.entry.key == row.entry.key)));
            }, comparison.Description, candidate => Inspect(candidate, manifest).Description);
            return changed.Length == 0 ? anchorUpdates.Length : changed.Length;
        }

        internal static int SyncApproved(Scene scene, bool install)
        {
            var manifest = LoadManifest();
            var comparison = Inspect(scene, manifest);
            var approved = ApprovedRows(comparison);
            if (!install) Require(approved.All(row => row.applied != null), "有已验收批次未安装，请先应用对应批次。");
            var changed = approved.Where(row => NeedsUpdate(row, comparison.bindings)).ToArray();
            var anchors = DirectorAnchors(scene, comparison.bindings, approved)
                .Where(anchor => !SamePose(anchor.target, anchor.pose.position, anchor.pose.rotation, Vector3.one)).ToArray();
            foreach (var row in changed) Trial(row);
            if (changed.Length != 0 || anchors.Length != 0)
                UpdateRows(scene, comparison, changed, anchors);
            return changed.Length;
        }

        internal static void ValidateApproved(Scene scene)
        {
            var comparison = Inspect(scene, LoadManifest());
            var approved = ApprovedRows(comparison);
            foreach (var row in approved)
                Require(row.applied != null && !NeedsUpdate(row, comparison.bindings), "待应用或重绑 " + row.entry.key);
            ValidateDirectorAnchors(scene, comparison.bindings, approved);
            var root = comparison.root;
            Require(root && root.items.Length == approved.Length, "已验收布景清单与场景记录不一致。");
            var groups = approved.Where(row => row.applied.instance).GroupBy(row => row.entry.batch).ToArray();
            Require(root.transform.childCount == groups.Length, "布景批次根缺失或重复。");
            foreach (var group in groups)
            {
                var parent = root.transform.Find(group.Key);
                Require(parent && parent.childCount == group.Count() &&
                    group.Select(row => row.applied.instance).Distinct().Count() == group.Count(),
                    "布景实例缺失或重复 " + group.Key);
            }
        }

        static Row[] ApprovedRows(Comparison comparison)
        {
            var reviewed = comparison.rows.Where(row => row.entry.status == "Approved").ToArray();
            FailOnConflicts(reviewed, comparison);
            return reviewed.Where(row => row.Writes).ToArray();
        }

        static void UpdateRows(Scene scene, Comparison comparison, Row[] changed,
            (Transform target, Pose pose)[] anchorUpdates)
        {
            var root = comparison.root;
            if (!root) root = CreateRoot(scene);
            Undo.RegisterCompleteObjectUndo(root, "更新布景记录");
            Undo.RegisterCompleteObjectUndo(comparison.bindings, "重绑导演");
            foreach (var anchor in anchorUpdates)
            {
                Undo.RecordObject(anchor.target, "重定位演出锚点");
                SetPose(anchor.target, anchor.pose, Vector3.one);
                PrefabUtility.RecordPrefabInstancePropertyModifications(anchor.target);
            }
            var items = root.items.ToList();
            foreach (var row in changed)
            {
                var entry = row.entry;
                var item = row.applied;
                if (item == null)
                {
                    item = new Scenery.Item
                    {
                        batch = entry.batch, key = entry.key, prefabGuid = entry.prefabGuid,
                        action = entry.action, original = row.original, slot = row.slot,
                        objectId = entry.objectId, rendererPath = entry.rendererPath, rendererIndex = entry.rendererIndex,
                        originalEnabled = row.original && row.original.enabled,
                        originalMaterials = row.original ? row.original.sharedMaterials : Array.Empty<Material>(),
                        previousBinding = Scenery.GetBinding(comparison.bindings, row.slot)
                    };
                    items.Add(item);
                    if (row.action != Action.Reuse)
                    {
                        var group = FindOrCreateBatch(root, entry.batch);
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(row.prefab, group);
                        Undo.RegisterCreatedObjectUndo(instance, "安装共享布景");
                        item.instance = instance.transform;
                    }
                    if (row.action == Action.Replace)
                    {
                        Undo.RecordObject(row.original, "停用已覆盖的 Renderer");
                        row.original.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(row.original);
                    }
                }
                if (item.instance)
                {
                    Undo.RecordObject(item.instance, "布景定位");
                    SetPose(item.instance, row.pose, entry.localScale);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(item.instance);
                    item.appliedAppearance = Appearance(item.instance);
                }
                item.preview = entry.preview;
                item.position = row.pose.position;
                item.rotation = row.pose.rotation;
                item.scale = entry.localScale;
                var target = item.instance ? item.instance : item.original.transform;
                item.target = row.slot == Scenery.Slot.None ? target : ResolvePath(target, entry.bindingPath);
                Scenery.SetBinding(comparison.bindings, row.slot, item.target);
                if (row.ImpactSlot != Scenery.Slot.None)
                {
                    if (!item.hit) item.previousHit = Scenery.GetBinding(comparison.bindings, row.ImpactSlot);
                    item.hit = ResolvePath(target, entry.hitPath);
                    Scenery.SetBinding(comparison.bindings, row.ImpactSlot, item.hit);
                }
            }
            root.items = items.ToArray();
        }

        internal static void Validate(Scene scene, Manifest manifest, string batch)
        {
            var comparison = Inspect(scene, manifest);
            var rows = comparison.rows.Where(row => row.entry.batch == batch).ToArray();
            FailOnConflicts(rows, comparison);
            var approved = rows.Where(row => row.Writes).ToArray();
            foreach (var row in approved)
            {
                Trial(row);
                Require(row.applied != null && !NeedsUpdate(row, comparison.bindings), "待应用或重绑 " + row.entry.key);
            }
            ValidateDirectorAnchors(scene, comparison.bindings, approved);
        }

        static IEnumerable<(Transform target, Pose pose)> DirectorAnchors(Scene scene, AfterThunderBindings bindings,
            IEnumerable<Row> rows)
        {
            var anchors = rows.Select(row => row.entry.anchor).ToHashSet();
            if (anchors.Contains("Gate"))
                yield return (bindings.gateAnchor, DoubleLayerFacilityAuthoring.ResolveAfterThunderSceneryFrame(
                    scene, bindings, bindings.gateSource, "Gate"));
            if (anchors.Contains("Middle") || anchors.Contains("Lane"))
                yield return (bindings.middleSpawnAnchor, DoubleLayerFacilityAuthoring.ResolveAfterThunderSceneryFrame(
                    scene, bindings, bindings.middleRouteStart, "Middle"));
            foreach (var row in rows.Where(row => row.applied?.previousHit && row.ImpactSlot != Scenery.Slot.None))
                yield return (row.applied.previousHit, DoubleLayerFacilityAuthoring.ResolveAfterThunderSceneryFrame(
                    scene, bindings, null, row.entry.anchor));
        }

        static void ValidateDirectorAnchors(Scene scene, AfterThunderBindings bindings, IEnumerable<Row> rows)
        {
            foreach (var anchor in DirectorAnchors(scene, bindings, rows))
                Require(SamePose(anchor.target, anchor.pose.position, anchor.pose.rotation, Vector3.one),
                    "演出锚点待重绑 " + anchor.target.name);
        }

        internal static int Revert(Scene scene, string batch, string evidenceDir)
        {
            RequireEditScene(scene);
            var roots = scene.GetRootGameObjects();
            var root = FindScenery(scene);
            if (!root) return 0;
            var items = root.items.Where(item => item.batch == batch).ToArray();
            if (items.Length == 0) return 0;
            var bindings = roots.SelectMany(go => go.GetComponentsInChildren<AfterThunderBindings>(true)).SingleOrDefault();
            foreach (var item in items)
            {
                VerifyOwnedState(item, root);
                Require(item.slot == Scenery.Slot.None || (bindings &&
                    Scenery.GetBinding(bindings, item.slot) == item.target), "导演字段已被手工重绑 " + item.key);
                Require(!item.hit || Scenery.GetBinding(bindings, Scenery.ImpactSlot(item.slot)) == item.hit,
                    "墙面爆点已被手工重绑 " + item.key);
                Require(item.action == "Add" || (item.original &&
                    item.original.enabled == (item.action == "Reuse" && item.originalEnabled) &&
                    item.original.sharedMaterials.SequenceEqual(item.originalMaterials)), "旧 Renderer 目前有差异 " + item.key);
            }
            string DescribeItems(IEnumerable<Scenery.Item> entries) => string.Join("\n", entries
                .Select(item => $"{item.key} {item.action} GUID={item.prefabGuid} 引用={item.slot}/{item.target?.name} " +
                    $"旧 Renderer={item.objectId}/{item.rendererPath}[{item.rendererIndex}] 恢复启用={item.originalEnabled}"));
            Commit(scene, batch, evidenceDir, () =>
            {
                Undo.RegisterCompleteObjectUndo(root, "撤回布景记录");
                if (bindings) Undo.RegisterCompleteObjectUndo(bindings, "恢复导演引用");
                foreach (var item in items)
                {
                    if (item.slot != Scenery.Slot.None) Scenery.SetBinding(bindings, item.slot, item.previousBinding);
                    if (item.hit) Scenery.SetBinding(bindings, Scenery.ImpactSlot(item.slot), item.previousHit);
                    if (item.action == "Replace")
                    {
                        Undo.RecordObject(item.original, "恢复旧外观");
                        item.original.enabled = item.originalEnabled;
                        item.original.sharedMaterials = item.originalMaterials;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(item.original);
                    }
                    if (item.instance) Undo.DestroyObjectImmediate(item.instance.gameObject);
                }
                root.items = root.items.Except(items).ToArray();
                var group = root.transform.Find(batch);
                if (group && group.childCount == 0) Undo.DestroyObjectImmediate(group.gameObject);
                if (root.items.Length == 0 && root.transform.childCount == 0)
                    Undo.DestroyObjectImmediate(root.gameObject);
            }, candidate =>
            {
                var saved = FindScenery(candidate);
                Require(!saved || saved.items.All(item => item.batch != batch), "撤回后仍存在该批迁移记录。");
                var savedBindings = candidate.GetRootGameObjects().SelectMany(go =>
                    go.GetComponentsInChildren<AfterThunderBindings>(true)).SingleOrDefault();
                foreach (var item in items)
                {
                    if (item.original)
                    {
                        var original = AtScenePath(candidate, item.original.transform)
                            .GetComponents<Renderer>()[item.rendererIndex];
                        Require(original.enabled == item.originalEnabled &&
                            original.sharedMaterials.SequenceEqual(item.originalMaterials), "撤回后旧外观不一致 " + item.key);
                    }
                    if (item.slot != Scenery.Slot.None)
                        Require(Scenery.GetBinding(savedBindings, item.slot) ==
                            (item.previousBinding ? AtScenePath(candidate, item.previousBinding) : null),
                            "撤回后导演字段不一致 " + item.key);
                    if (item.previousHit)
                        Require(Scenery.GetBinding(savedBindings, Scenery.ImpactSlot(item.slot)) ==
                            AtScenePath(candidate, item.previousHit), "撤回后爆点不一致 " + item.key);
                }
            }, DescribeItems(items), candidate =>
            {
                var current = FindScenery(candidate);
                return current ? DescribeItems(current.items) : "已清空迁移记录。";
            });
            return items.Length;
        }

        static void RequireEditScene(Scene scene)
        {
            Require(scene.IsValid() && scene.isLoaded && !EditorApplication.isPlayingOrWillChangePlaymode,
                "请在编辑模式打开需要处理的场景。");
            Require(!scene.isDirty && File.Exists(scene.path), "请先保存当前场景，以便单批备份和复验。");
        }

        static void FailOnConflicts(IEnumerable<Row> rows, Comparison comparison)
        {
            if (rows.Any(row => row.error != null)) throw new InvalidOperationException(comparison.Description);
        }

        static Transform AtScenePath(Scene scene, Transform source)
        {
            var path = new Stack<int>();
            while (source.parent)
            {
                path.Push(source.GetSiblingIndex());
                source = source.parent;
            }
            var root = scene.GetRootGameObjects().Single(go => go.transform.GetSiblingIndex() == source.GetSiblingIndex());
            var current = root.transform;
            foreach (int index in path) current = current.GetChild(index);
            return current;
        }

        static void VerifyOwnership(Scenery.Item item, Row row)
        {
            Require(item.batch == row.entry.batch && item.action == row.entry.action && item.slot == row.slot &&
                (item.prefabGuid ?? "") == (row.entry.prefabGuid ?? "") && item.original == row.original,
                "已应用条目的归属发生变化，请先撤回原条目。");
            Require(!item.hit || row.ImpactSlot != Scenery.Slot.None,
                "已应用的爆点路径被移除，请先撤回原条目 " + item.key);
            if (item.instance) VerifyOwnedState(item, item.instance.GetComponentInParent<Scenery>());
            else Require(item.action == "Reuse", "已应用的共享实例缺失 " + item.key);
        }

        static void VerifyOwnedState(Scenery.Item item, Scenery root)
        {
            if (item.action == "Reuse") return;
            Require(root && item.instance && item.instance.parent && item.instance.parent.parent == root.transform &&
                item.instance.parent.name == item.batch, "共享实例缺失或被移出批次 " + item.key);
            var prefab = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.instance);
            Require(AssetDatabase.AssetPathToGUID(prefab) == item.prefabGuid &&
                item.instance.gameObject.activeSelf && SamePose(item.instance, item.position, item.rotation, item.scale) &&
                Appearance(item.instance) == item.appliedAppearance, "已放置外观有手工改动，请先复核 " + item.key);
        }

        static bool SamePose(Transform t, Vector3 position, Quaternion rotation, Vector3 scale) =>
            Vector3.Distance(t.position, position) <= .0001f && Quaternion.Angle(t.rotation, rotation) <= .02f &&
            Vector3.Distance(t.lossyScale, scale) <= .0001f;

        static bool NeedsUpdate(Row row, AfterThunderBindings bindings)
        {
            var item = row.applied;
            if (item == null || item.preview != row.entry.preview || !item.target) return true;
            var origin = item.instance ? item.instance : item.original.transform;
            if (item.instance && !SamePose(origin, row.pose.position, row.pose.rotation, row.entry.localScale)) return true;
            var target = row.slot == Scenery.Slot.None ? origin : ResolvePath(origin, row.entry.bindingPath);
            bool updateHit = row.ImpactSlot != Scenery.Slot.None &&
                (item.hit != ResolvePath(origin, row.entry.hitPath) || Scenery.GetBinding(bindings, row.ImpactSlot) != item.hit);
            return updateHit || item.target != target ||
                (row.slot != Scenery.Slot.None && Scenery.GetBinding(bindings, row.slot) != target);
        }

        static Scenery CreateRoot(Scene scene)
        {
            var go = new GameObject(Scenery.RootName);
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "添加布景根");
            return Undo.AddComponent<Scenery>(go);
        }

        static Transform FindOrCreateBatch(Scenery root, string batch)
        {
            var existing = root.transform.Cast<Transform>().Where(child => child.name == batch).ToArray();
            Require(existing.Length <= 1, "批次组重复 " + batch);
            if (existing.Length == 1)
            {
                Require(SamePose(existing[0], Vector3.zero, Quaternion.identity, Vector3.one), "批次组位姿被更改 " + batch);
                return existing[0];
            }
            var go = new GameObject(batch);
            SceneManager.MoveGameObjectToScene(go, root.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(go, "添加布景批次");
            Undo.SetTransformParent(go.transform, root.transform, "归入布景根");
            return go.transform;
        }

        static void SetPose(Transform target, Pose pose, Vector3 scale)
        {
            target.SetPositionAndRotation(pose.position, pose.rotation);
            target.localScale = scale;
        }

        static void Trial(Row row)
        {
            if (!row.prefab) return;
            var previewScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(row.prefab, previewScene);
                SetPose(instance.transform, row.pose, row.entry.localScale);
                var visible = instance.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
                Require(visible.Length != 0, "试装未找到可见网格 " + row.entry.key);
                if (row.ImpactSlot != Scenery.Slot.None)
                    Require(AfterThunderBindings.HitTouchesSurface(ResolvePath(instance.transform, row.entry.bindingPath),
                        ResolvePath(instance.transform, row.entry.hitPath)), "爆点未贴合指定饰面 " + row.entry.key);
                if (row.action == Action.Replace)
                {
                    var cover = visible[0].bounds;
                    foreach (var renderer in visible.Skip(1)) cover.Encapsulate(renderer.bounds);
                    cover.Expand(.02f);
                    Require(cover.Contains(row.original.bounds.min) && cover.Contains(row.original.bounds.max),
                        "试装未覆盖该旧 Renderer 的范围 " + row.entry.key);
                }
                if (row.action == Action.Reuse)
                    Require(visible.Length == 1 && row.original is MeshRenderer &&
                        visible[0].GetComponent<MeshFilter>().sharedMesh == row.original.GetComponent<MeshFilter>()?.sharedMesh &&
                        visible[0].sharedMaterials.SequenceEqual(row.original.sharedMaterials) &&
                        SamePose(visible[0].transform, row.original.transform.position,
                            row.original.transform.rotation, row.original.transform.lossyScale),
                        "试装外观与原件不一致，请先提取覆盖 " + row.entry.key);
            }
            finally { EditorSceneManager.ClosePreviewScene(previewScene); }
        }

        static void RequireRenderOnly(GameObject root, bool persistent)
        {
            Require(root.activeSelf, "共享布景根必须启用。");
            foreach (var component in root.GetComponentsInChildren<Component>(true))
                Require(component is Transform || component is MeshFilter || component is MeshRenderer,
                    "共享布景只接受纯渲染网格和挂点，发现 " + (component ? component.GetType().Name : "丢失脚本"));
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                Require(mesh && (!persistent || EditorUtility.IsPersistent(mesh)) && renderer.sharedMaterials.Length > 0 &&
                    renderer.sharedMaterials.All(material => material && (!persistent || EditorUtility.IsPersistent(material))),
                    "共享布景网格或材质缺失或尚未持久化 " + renderer.name);
            }
        }

        static string Appearance(Transform root)
        {
            string AssetId(Object asset) => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id)
                ? guid + "/" + id : AssetName(asset);
            return string.Join("\n", root.GetComponentsInChildren<Transform>(true).Select(transform =>
            {
                var renderer = transform.GetComponent<MeshRenderer>();
                string pose = transform == root ? "" :
                    $"{transform.localPosition:G9}/{transform.localRotation:G9}/{transform.localScale:G9}";
                return $"{AnimationUtility.CalculateTransformPath(transform, root)} {pose} {transform.gameObject.activeSelf}" +
                    (renderer ? $" {renderer.enabled} {AssetId(renderer.GetComponent<MeshFilter>()?.sharedMesh)} " +
                        string.Join(" ", renderer.sharedMaterials.Select(AssetId)) : "");
            }));
        }

        static string Gameplay(Scene scene)
        {
            // Compare every serialized property, including each grid mask bit and support reference.
            // Use scene paths for references because the reopened scene gets different instance IDs.
            string Reference(Object value) => value switch
            {
                GameObject go when go.scene == scene => ScenePath(go.transform),
                Component c when c.gameObject.scene == scene => ScenePath(c.transform) + "/" + c.GetType().FullName +
                    "/" + Array.IndexOf(c.GetComponents(c.GetType()), c),
                _ => AssetName(value)
            };
            var roots = scene.GetRootGameObjects();
            var components = roots.SelectMany(root => root.GetComponentsInChildren<Component>(true))
                .Where(component => component).ToArray();
            var result = new StringBuilder();
            foreach (var component in components)
            {
                if (!(component is Collider || component is TrapPlacementGrid || component is MonsterPathGrid ||
                      component is EnemySpawnPoint || component is AuthoredMonsterRoute ||
                      component is EnemyCore || component is WaveManager)) continue;
                var t = component.transform;
                result.AppendLine(FormattableString.Invariant(
                    $"{Reference(component)} {t.position:G9} {t.rotation:G9} {t.lossyScale:G9} {t.gameObject.activeInHierarchy}"));
                result.AppendLine(SerializedData(component, Reference));
            }
            return Hash128.Compute(result.ToString()).ToString();
        }

        static string ScenePath(Transform t) => t.parent
            ? ScenePath(t.parent) + "/" + t.name + "[" + t.GetSiblingIndex() + "]"
            : t.name; // Scenery roots are independent of gameplay roots.

        static string SerializedData(Object component, Func<Object, string> reference)
        {
            var json = EditorJsonUtility.ToJson(component);
            var result = new StringBuilder(System.Text.RegularExpressions.Regex.Replace(json,
                @"""instanceID"":-?\d+", @"""instanceID"":0"));
            using var serialized = new SerializedObject(component);
            using var property = serialized.GetIterator();
            while (property.Next(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference)
                    result.Append('\n').Append(property.propertyPath).Append('=').Append(reference(property.objectReferenceValue));
            return result.ToString();
        }

        static void Commit(Scene scene, string batch, string evidenceDir, System.Action change,
            System.Action<Scene> verify, string beforeReport, Func<Scene, string> afterReport)
        {
            var before = Gameplay(scene);
            byte[] source = File.ReadAllBytes(scene.path);
            Directory.CreateDirectory(evidenceDir);
            string evidence = Path.Combine(evidenceDir, $"{Path.GetFileNameWithoutExtension(scene.path)}-{batch}-{Guid.NewGuid():N}");
            Directory.CreateDirectory(evidence);
            File.WriteAllBytes(Path.Combine(evidence, Path.GetFileName(scene.path)), source);
            if (File.Exists(scene.path + ".meta"))
                File.Copy(scene.path + ".meta", Path.Combine(evidence, Path.GetFileName(scene.path) + ".meta"));
            File.WriteAllText(Path.Combine(evidence, "before.txt"), beforeReport);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("雷霆之后 " + batch);
            bool attemptedSave = false;
            try
            {
                change();
                Undo.FlushUndoRecordObjects();
                Require(Gameplay(scene) == before, "内存中玩法对象或布防掩码存在差异。");
                verify(scene);
                attemptedSave = true;
                Require(EditorSceneManager.SaveScene(scene), "保存场景失败。");
                var reopened = EditorSceneManager.OpenPreviewScene(scene.path);
                try
                {
                    Require(Gameplay(reopened) == before, "重开后玩法对象或布防掩码存在差异。");
                    verify(reopened);
                    File.WriteAllText(Path.Combine(evidence, "after.txt"), afterReport(reopened));
                }
                finally { EditorSceneManager.ClosePreviewScene(reopened); }
                File.WriteAllText(Path.Combine(evidence, "validation.txt"), $"PASS {batch}\ngameplay-before={before}\ngameplay-after={before}\n");
                Undo.CollapseUndoOperations(undo);
                Debug.Log($"AFTER_THUNDER_SCENERY_SAVED batch={batch} gameplay={before} backup={evidence}");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                if (attemptedSave)
                {
                    File.WriteAllBytes(scene.path, source);
                    AssetDatabase.ImportAsset(scene.path);
                }
                throw;
            }
        }

        internal static Scenery FindScenery(Scene scene) => scene.GetRootGameObjects()
            .SingleOrDefault(root => root.name == Scenery.RootName)?.GetComponent<Scenery>();
    }
}
