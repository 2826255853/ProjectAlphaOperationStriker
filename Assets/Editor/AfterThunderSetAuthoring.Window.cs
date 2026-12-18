using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    public static partial class AfterThunderSetAuthoring
    {
        internal const string ClerestoryPrefabPath = SharedPath + "/Facade-Clerestory-01.prefab";

        internal const string FrontBridgePrefabPath = SharedPath + "/Bridge-Structure-01.prefab";

        internal static void UpdateFrontBridgePrefab(Scene scene)
        {
            var scenery = FindScenery(scene);
            var item = scenery.items.Single(entry => entry.key == DoubleLayerFacilityAuthoring.FrontBridgeKey);
            VerifyOwnedState(item, scenery);

            var prefab = PrefabUtility.LoadPrefabContents(FrontBridgePrefabPath);
            try
            {
                var existing = prefab.transform.Cast<Transform>().ToList();
                Require(existing.Count != 0, "天桥预制体缺少可用于复制的网格部件。");
                var claimed = new List<Transform>(existing.Count);
                var definition = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(
                    DoubleLayerFacilityAuthoring.AfterThunderDefinitionPath);
                AfterThunderPlayer.WithSharedGeometry(definition, prefab.transform, item.key, generated =>
                {
                    var template = existing[0];
                    foreach (Transform shape in generated.transform)
                    {
                        var part = existing.FirstOrDefault(candidate => !claimed.Contains(candidate) &&
                            candidate.name == shape.name && candidate.localPosition == shape.localPosition);
                        if (!part)
                        {
                            // New bridge parts (platform, walkways, flares, wing rails) clone a
                            // cube-shaped bridge part so they keep the shared bridge material.
                            part = Object.Instantiate(template, prefab.transform, false);
                            part.name = shape.name;
                        }
                        part.SetLocalPositionAndRotation(shape.localPosition, shape.localRotation);
                        part.localScale = shape.localScale;
                        claimed.Add(part);
                    }
                    foreach (var stale in existing.Where(candidate => !claimed.Contains(candidate)))
                        Object.DestroyImmediate(stale.gameObject);
                    Object.DestroyImmediate(generated);
                }, null);
                RequireRenderOnly(prefab, persistent: true);
                Require(PrefabUtility.SaveAsPrefabAsset(prefab, FrontBridgePrefabPath), "天桥预制体保存失败。");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            AssetDatabase.ImportAsset(FrontBridgePrefabPath, ImportAssetOptions.ForceSynchronousImport);
            var updated = AssetDatabase.LoadAssetAtPath<GameObject>(FrontBridgePrefabPath);
            string appearance = Appearance(updated.transform);
            Require(Appearance(item.instance) == appearance, "正式场景未同步天桥预制体。");
            item.appliedAppearance = appearance;
            EditorUtility.SetDirty(scenery);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        internal static void UpdateClerestoryPrefab(Scene scene)
        {
            var scenery = FindScenery(scene);
            var item = System.Linq.Enumerable.Single(scenery.items, entry => entry.key == "Facade/Clerestory/01");
            VerifyOwnedState(item, scenery);
            if (item.instance.Find(FacilityFrontWindowsLayout.GroupName)) return;

            var prefab = PrefabUtility.LoadPrefabContents(ClerestoryPrefabPath);
            try
            {
                var steel = prefab.transform.Find("Eaves").GetComponent<MeshRenderer>().sharedMaterial;
                string materialPath = Path.ChangeExtension(ClerestoryPrefabPath, ".asset");
                var yellow = new Material(steel) { name = "Safety yellow", color = new Color(.74f, .42f, .115f) };
                yellow.SetFloat("_Metallic", .33f);
                AssetDatabase.AddObjectToAsset(yellow, materialPath);
                AssetDatabase.SaveAssets();
                FacilityFrontWindowsLayout.Apply(prefab.transform, steel, yellow);
                MarkClerestoryFrames(prefab);
                RequireRenderOnly(prefab, persistent: true);
                Require(PrefabUtility.SaveAsPrefabAsset(prefab, ClerestoryPrefabPath), "高窗预制体保存失败。");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            AssetDatabase.ImportAsset(ClerestoryPrefabPath, ImportAssetOptions.ForceSynchronousImport);
            var updated = AssetDatabase.LoadAssetAtPath<GameObject>(ClerestoryPrefabPath);
            string appearance = Appearance(updated.transform);
            Require(item.instance.Find(FacilityFrontWindowsLayout.GroupName) &&
                Appearance(item.instance) == appearance, "共享高窗实例未与更新后的预制体同步。");
            item.appliedAppearance = appearance;
            EditorUtility.SetDirty(scenery);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        [MenuItem("Tools/Alpha Striker/雷霆之后/合批高窗固定窗框", false, 122)]
        public static void BatchClerestoryFrames()
        {
            var prefab = PrefabUtility.LoadPrefabContents(ClerestoryPrefabPath);
            try
            {
                int changed = MarkClerestoryFrames(prefab);
                if (changed > 0 && !PrefabUtility.SaveAsPrefabAsset(prefab, ClerestoryPrefabPath))
                    throw new IOException("高窗合批设置保存失败。");
                Debug.Log($"AFTER_THUNDER_CLERESTORY_BATCH_PASS changed={changed}");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        static int MarkClerestoryFrames(GameObject prefab)
        {
            int changed = 0;
            foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name is not ("Seam" or "Rear mullion" or "Transom" or "Stanchion"
                    or "Sill" or "Interior sill" or "Interior lintel") &&
                    !AnimationUtility.CalculateTransformPath(renderer.transform, prefab.transform)
                        .StartsWith(FacilityFrontWindowsLayout.GroupName + "/", StringComparison.Ordinal)) continue;
                var part = renderer.gameObject;
                var flags = GameObjectUtility.GetStaticEditorFlags(part);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) continue;
                GameObjectUtility.SetStaticEditorFlags(part, flags | StaticEditorFlags.BatchingStatic);
                changed++;
            }
            return changed;
        }

        internal static GameObject Publish(GameObject source, string prefabPath)
        {
            Require(prefabPath.StartsWith(SharedPath + "/", StringComparison.Ordinal) &&
                prefabPath.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                prefabPath == TF04FoundryBossAuthoring.AfterThunderAttachmentsPath, "共享件请存入 " + SharedPath);
            RequireRenderOnly(source, persistent: false);
            string dependencies = prefabPath.Substring(0, prefabPath.Length - ".prefab".Length) + ".asset";
            Require(!File.Exists(prefabPath) && !File.Exists(dependencies), "共享资产路径已存在，请在 Project 中编辑已有资产。");
            var sandbox = EditorSceneManager.NewPreviewScene();
            try
            {
                var clone = Object.Instantiate(source);
                SceneManager.MoveGameObjectToScene(clone, sandbox);
                clone.name = Path.GetFileNameWithoutExtension(prefabPath);
                clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clone.transform.localScale = Vector3.one;
                if (prefabPath == ClerestoryPrefabPath) MarkClerestoryFrames(clone);
                var embedded = new Dictionary<Object, Object>();
                T Copy<T>(T asset, bool copyPersistent = false) where T : Object
                {
                    if (!asset || (!copyPersistent && EditorUtility.IsPersistent(asset))) return asset;
                    if (embedded.TryGetValue(asset, out var existing)) return (T)existing;
                    var copy = Object.Instantiate(asset);
                    copy.name = asset.name;
                    copy.hideFlags = HideFlags.None;
                    if (embedded.Count == 0) AssetDatabase.CreateAsset(copy, dependencies);
                    else AssetDatabase.AddObjectToAsset(copy, dependencies);
                    embedded.Add(asset, copy);
                    return copy;
                }

                foreach (var filter in clone.GetComponentsInChildren<MeshFilter>(true))
                    filter.sharedMesh = Copy(filter.sharedMesh);
                foreach (var renderer in clone.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int index = 0; index < materials.Length; index++)
                    {
                        var material = Copy(materials[index], copyPersistent: true);
                        foreach (string property in material.GetTexturePropertyNames())
                        {
                            var texture = material.GetTexture(property);
                            Require(!(texture is RenderTexture), "请先烘焙 RenderTexture " + property);
                            if (texture && !EditorUtility.IsPersistent(texture))
                            {
                                Require(texture is Texture2D, "程序贴图必须先烘焙成 Texture2D " + property);
                                material.SetTexture(property, Copy((Texture2D)texture));
                            }
                        }
                        EditorUtility.SetDirty(material);
                        materials[index] = material;
                    }
                    renderer.sharedMaterials = materials;
                }
                RequireRenderOnly(clone, persistent: true);
                var asset = PrefabUtility.SaveAsPrefabAsset(clone, prefabPath);
                Require(asset, "保存共享预制体失败 " + prefabPath);
                if (embedded.Count != 0)
                {
                    AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(dependencies));
                    AssetDatabase.ImportAsset(dependencies);
                }
                return asset;
            }
            catch
            {
                AssetDatabase.DeleteAsset(prefabPath);
                AssetDatabase.DeleteAsset(dependencies);
                throw;
            }
            finally { EditorSceneManager.ClosePreviewScene(sandbox); }
        }

        sealed class MigrationWindow : EditorWindow
        {
            static readonly string[] Batches = { "M1", "M2", "M3", "M4", "M5", "M6" };
            int batchIndex;
            Vector2 scroll;
            string output = "";

            [MenuItem("Tools/Alpha Striker/雷霆之后/场景物体同步", false, 121)]
            static void Open() => GetWindow<MigrationWindow>("雷霆之后 · 场景物体同步");

            void OnGUI()
            {
                var scene = SceneManager.GetActiveScene();
                EditorGUILayout.LabelField("当前场景", scene.path);
                batchIndex = EditorGUILayout.Popup("批次", batchIndex, Batches);
                string batch = Batches[batchIndex];
                bool supported = scene.path == DoubleLayerFacilityAuthoring.ScenePath ||
                    scene.path == DoubleLayerFacilityAuthoring.AfterThunderTestScenePath;
                if (!supported)
                    EditorGUILayout.HelpBox("请打开雷鸣工厂或 TF-04 测试关。", MessageType.Info);
                using (new EditorGUI.DisabledScope(!supported || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("比较差异")) Run(() => Compare(scene, LoadManifest()));
                        if (GUILayout.Button("应用所选批次")) Run(() => Change("应用",
                            evidence => Apply(scene, LoadManifest(), batch, evidence)));
                        if (GUILayout.Button("验证")) Run(() =>
                        {
                            var manifest = LoadManifest();
                            Validate(scene, manifest, batch);
                            return "验证通过\n" + Compare(scene, manifest);
                        });
                        if (GUILayout.Button("撤回所选批次")) Run(() => Change("撤回",
                            evidence => Revert(scene, batch, evidence)));
                    }
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("重绑已应用件")) Run(() => Change("重绑",
                            evidence => Apply(scene, LoadManifest(), batch, evidence, rebindOnly: true)));
                        if (GUILayout.Button("刷新独立布景")) Run(() =>
                        {
                            AfterThunderStage.Build();
                            return "已从正式场景刷新独立布景。";
                        });
                    }
                }
                var selection = Selection.activeGameObject;
                using (new EditorGUI.DisabledScope(!selection || EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (GUILayout.Button("提取选中的纯渲染件")) Run(() =>
                    {
                        if (!AssetDatabase.IsValidFolder(SharedPath))
                            AssetDatabase.CreateFolder(Path.GetDirectoryName(SharedPath).Replace('\\', '/'), "AfterThunder");
                        string path = EditorUtility.SaveFilePanelInProject("保存共享预制体", selection.name,
                            "prefab", "选择新预制体", SharedPath);
                        if (string.IsNullOrEmpty(path)) return output;
                        var asset = Publish(selection, path);
                        return $"已提取 {asset.name}\nGUID {AssetDatabase.AssetPathToGUID(path)}";
                    });
                }
                if (output.Length > 0 && GUILayout.Button("导出当前报告"))
                {
                    string path = EditorUtility.SaveFilePanel("导出差异", EvidenceRoot, "after-thunder-diff.txt", "txt");
                    if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, output);
                }
                scroll = EditorGUILayout.BeginScrollView(scroll);
                EditorGUILayout.SelectableLabel(output, EditorStyles.wordWrappedLabel, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }

            static string EvidenceRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "陷阱素材文件夹", "DoubleLayerFacility", "versions");

            string Change(string verb, Func<string, int> operation)
            {
                string evidence = EditorUtility.OpenFolderPanel("选择本批验收与场景备份所在目录", EvidenceRoot, "");
                if (string.IsNullOrEmpty(evidence)) return output;
                int count = operation(evidence);
                return $"{verb} {Batches[batchIndex]}，修改 {count} 项\n备份目录 {evidence}";
            }

            void Run(Func<string> work)
            {
                try { output = work(); }
                catch (Exception ex) { output = ex.Message; Debug.LogException(ex); }
            }
        }
    }
}
