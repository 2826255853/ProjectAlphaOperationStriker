using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    /// <summary>Step 01 baseline inventory: restores nothing; writes evidence only.</summary>
    public static class AfterThunderBaseline
    {
        public const string DefaultWorkDir = @"C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip";
        static string WorkDir => string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TF04_WORK"))
            ? DefaultWorkDir : Environment.GetEnvironmentVariable("TF04_WORK");

        [MenuItem("Tools/Alpha Striker/雷霆之后/记录第 01 步基线")]
        public static void Capture()
        {
            Directory.CreateDirectory(WorkDir);
            WriteSceneAnchors();
            WriteTimeline();
            WritePreviewStage();
            WriteGameplay();
            WriteObjectDestinations();
            Debug.Log("AFTER_THUNDER_BASELINE_PASS " + WorkDir);
        }

        static string F(Vector3 v) => FormattableString.Invariant($"{v.x:F3},{v.y:F3},{v.z:F3}");
        static string F(Quaternion q) => FormattableString.Invariant($"{q.eulerAngles.x:F2},{q.eulerAngles.y:F2},{q.eulerAngles.z:F2}");
        static string F(Vector3 v, bool raw) => F(v);

        static void WriteSceneAnchors()
        {
            EditorSceneManager.OpenScene(DoubleLayerFacilityAuthoring.ScenePath, OpenSceneMode.Single);
            var lines = new List<string> { "kind,id,path,pos,rot,scale,bounds" };
            var markers = Object.FindObjectsByType<MapForgeObjectProperties>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .OrderBy(m => m.objectId).ToArray();
            foreach (var m in markers)
            {
                var r = m.GetComponent<Renderer>();
                lines.Add($"mapforgemark,{m.objectId},{PathOf(m.transform)},{F(m.transform.position)},{F(m.transform.rotation)},{F(m.transform.lossyScale)},{Bounds(r)}");
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                         .Where(t => t.parent == null || t.GetComponent<PlayableDirector>() || t.GetComponent<FacilityNightLighting>() || t.GetComponent<WaveManager>() || t.GetComponent<EnemyCore>())
                         .OrderBy(t => t.name))
            {
                lines.Add($"root,{t.name},{PathOf(t)},{F(t.position)},{F(t.rotation)},{F(t.lossyScale)},");
            }
            var camera = Camera.main;
            if (camera) lines.Add($"camera,{camera.name},{PathOf(camera.transform)},{F(camera.transform.position)},{F(camera.transform.rotation)},{F(camera.transform.lossyScale)},fov={camera.fieldOfView:F1}");
            File.WriteAllLines(Path.Combine(WorkDir, "anchors-facility.csv"), lines);
            Debug.Log("BASELINE anchors=" + lines.Count + " markers=" + markers.Length);
        }

        static void WriteTimeline()
        {
            const string path = "Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunder.playable";
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(path);
            if (!timeline) throw new InvalidOperationException("Timeline missing: " + path);
            var lines = new List<string> { $"timeline,{timeline.name},{timeline.duration:F6},{timeline.editorSettings.frameRate}" };
            foreach (var track in timeline.GetOutputTracks())
            {
                lines.Add($"track,{track.GetType().FullName},{track.name},clips={track.GetClips().Count()}");
                foreach (var clip in track.GetClips().OrderBy(c => c.start))
                {
                    var shot = clip.asset as AfterThunderShot;
                    if (!shot) { lines.Add($"clip,{clip.displayName},{clip.start:F6},{clip.duration:F6},not-a-shot"); continue; }
                    lines.Add($"clip,{clip.displayName},{clip.start:F6},{clip.duration:F6},{shot.shot},{F(shot.eye)},{F(shot.aim)},{F(shot.dolly)},{F(shot.pan)},{shot.fieldOfView:F4}");
                    lines.Add($"  curves,move={Curve(shot.move)}");
                    lines.Add($"  curves,focus={Curve(shot.focus)}");
                    lines.Add($"  curves,lens={Curve(shot.lens)}");
                }
            }
            File.WriteAllLines(Path.Combine(WorkDir, "timeline-baseline.txt"), lines);
            var deps = AssetDatabase.GetDependencies(path, true).OrderBy(p => p).ToArray();
            File.WriteAllLines(Path.Combine(WorkDir, "timeline-dependencies.txt"), deps);
            Debug.Log("BASELINE timeline clips=" + timeline.GetOutputTracks().SelectMany(t => t.GetClips()).Count() + " deps=" + deps.Length);
        }

        static string Curve(AnimationCurve curve)
        {
            if (curve == null) return "null";
            return string.Join(";", curve.keys.Select(k => FormattableString.Invariant(
                $"[t={k.time:F4},v={k.value:F4},in={k.inTangent:F4},out={k.outTangent:F4}]")));
        }

        static void WritePreviewStage()
        {
            const string path = "Assets/Scenes/Dev/AfterThunderStage.unity";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var lines = new List<string> { "root,name,pos,rot,scale,mesh,materials" };
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    var r = t.GetComponent<Renderer>();
                    var mf = t.GetComponent<MeshFilter>();
                    lines.Add($"stage,{PathOf(t)},{F(t.position)},{F(t.rotation)},{F(t.lossyScale)},{(mf && mf.sharedMesh ? mf.sharedMesh.name : "-")},{(r ? string.Join("|", r.sharedMaterials.Where(x => x).Select(x => x.name)) : "-")}");
                }
            File.WriteAllLines(Path.Combine(WorkDir, "preview-stage-baseline.csv"), lines);
            Debug.Log("BASELINE stage rows=" + lines.Count);
        }

        static void WriteGameplay()
        {
            EditorSceneManager.OpenScene(DoubleLayerFacilityAuthoring.ScenePath, OpenSceneMode.Single);
            var lines = new List<string>();
            var wm = Object.FindAnyObjectByType<WaveManager>();
            var spawns = Object.FindObjectsByType<EnemySpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            lines.Add($"waveManager,{(wm ? wm.name : "MISSING")},totalWaves={(wm ? wm.TotalWaves : -1)},spawns={spawns.Length}");
            foreach (var s in spawns.OrderBy(s => s.name))
                lines.Add($"spawn,{s.name},{s.transform.position:F3},enabled={s.SpawningEnabled},active={s.gameObject.activeInHierarchy},kind={(s.IsFlyingEntrance ? "flying" : "ground")}");
            var core = Object.FindAnyObjectByType<EnemyCore>();
            if (core) lines.Add($"core,{core.name},{core.transform.position:F3}");
            var grids = Object.FindObjectsByType<TrapPlacementGrid>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var g in grids.OrderBy(g => g.name))
            {
                var c = g.Columns * g.Rows; var open = 0; for (int y = 0; y < g.Rows; y++) for (int x = 0; x < g.Columns; x++) if (g.IsOpen(new Vector2Int(x, y))) open++;
                lines.Add($"trapgrid,{g.name},{g.transform.position:F3},{F(g.transform.lossyScale)},cellSize={g.CellSize:F3},cells={c},open={open},sha={HashGrid(g)}");
            }
            var paths = Object.FindObjectsByType<MonsterPathGrid>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var p in paths.OrderBy(p => p.name))
                lines.Add($"monstergrid,{p.name},{p.transform.position:F3},{F(p.transform.lossyScale)},cellSize={p.CellSize:F3}");
            var routes = GameObject.FindObjectsByType<MonsterPathFollower>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            lines.Add($"followers={routes.Length}");
            var doorHead = GameObject.FindObjectsByType<MapForgeObjectProperties>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(m => m.objectId == "door-head-0");
            var wall1 = GameObject.FindObjectsByType<MapForgeObjectProperties>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(m => m.objectId == "front-wall-1");
            var wall2 = GameObject.FindObjectsByType<MapForgeObjectProperties>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(m => m.objectId == "front-wall-2");
            lines.Add($"anchor,door-head-0,{(doorHead ? doorHead.transform.position.ToString("F3") : "MISSING")}");
            lines.Add($"anchor,front-wall-1,{(wall1 ? wall1.transform.position.ToString("F3") : "MISSING")}");
            lines.Add($"anchor,front-wall-2,{(wall2 ? wall2.transform.position.ToString("F3") : "MISSING")}");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
            lines.Add($"prefab,{TF04FoundryBossAuthoring.PrefabPath},transforms={prefab.GetComponentsInChildren<Transform>(true).Length},missingScripts={prefab.GetComponentsInChildren<Transform>(true).Sum(t => t.GetComponents<Component>().Count(c => c == null))}");
            File.WriteAllLines(Path.Combine(WorkDir, "gameplay-baseline.txt"), lines);
            Debug.Log("BASELINE gameplay spawns=" + spawns.Length + " trapgrids=" + grids.Length);
        }

        static string HashGrid(TrapPlacementGrid grid)
        {
            var sb = new StringBuilder();
            // Dump component object graph cell data via serialized fields for a stable snapshot.
            var so = new SerializedObject(grid);
            var prop = so.GetIterator();
            while (prop.NextVisible(true))
                if (prop.propertyType == SerializedPropertyType.Generic || prop.isArray)
                    sb.Append(prop.propertyPath).Append(':').Append(prop.arraySize).Append(';');
            var bytes = MD5.Create().ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
            return BitConverter.ToString(bytes).Replace("-", "").Substring(0, 16);
        }

        static void WriteObjectDestinations()
        {
            var lines = new List<string>
            {
                "batch,previewKey,mapAnchor,oldRenderer,sharedPrefabGuid,pose,action,keepGameplay,conflictReason,screenshots,status",
                "M1,Gate/Pendant/01,door-head-0,<new>,TBD,gate-relative,新增吊灯（十节链+灯罩+护笼）;门头只定位不隐藏,门洞及门框碰撞,链枢轴5.48m护笼3.97m低于4.8m净空,待第07步,待实施",
                "M1,Gate/Canopy,door-head-0,<new>,TBD,gate-relative,新增门外约4.97m雨棚钢梁,门洞及门框碰撞,与中门原框区分,待第07步,待实施",
                "M2,Facade/Far/01,front-wall-2,<new-or-cover>,TBD,wall-relative,原墙作基层安装饰面;远爆点投到新饰面,原墙ID/承力碰撞/背面可见性,饰面与旧外表面不得叠绘,待第08步,待实施",
                "M2,Facade/Near/01,front-wall-1,<new-or-cover>,TBD,wall-relative,原墙作基层安装饰面;近爆点投到新饰面,原墙ID/承力碰撞/背面可见性,同上,待第08步,待实施",
                "M3,Lane/Rail/01,route-cargo-middle-start,<new>,TBD,route-relative,新增近景护栏;保留原车道线,怪物通道/可布防格/引导灯,护栏原X-5.76m落入6m通道需整组横移,待第09步,待实施",
                "M3,Lane/Debris,route-cargo-middle-start,<new>,TBD,route-relative,格栅110条肋+30块湿斑+可跳动炉渣,路面/地面陷阱格,无第二层碰撞,待第09步,待实施",
                "M4,Interior/01,route-cargo-middle-start,<new>,TBD,gate-relative,门内装卸区墙板/内栏杆/安全灯柱/标线,横路/楼梯/抓钩/核心视线/吊顶板,内栏杆原X±5.25m落入主路8m半宽需分段,待第10步,待实施",
                "M5,Bridge/01,door-head-0,<new>,TBD,gate-relative,栈桥桥面47m/桁架/栏杆/桥墩,三条货运道/空中航线/对空射界,外墩X±21.3m与车道±24m差2.7m需悬挑,待第11步,待实施",
                "M6,Lights/01,door-head-0,<new>,TBD,gate-relative,吊灯冷暖反射/警示灯/头灯/充能条/遥控站,FacilityNightLighting电路,只允许一个控制器驱动同一盏灯,待第12步,待实施",
                "Preview,Stage/FootSupport,<none>,<none>,<none>,preview-only,正式地图排除;仅独立预览保留,无,仅供预览足底射线,不迁移,已排除",
                "Preview,Preview/Moon,<none>,<none>,<none>,preview-only,正式地图排除;仅独立预览保留,无,正式用FacilityNightLighting,不迁移,已排除",
                "Preview,Preview/Director+Eye,<none>,<none>,<none>,preview-only,正式地图排除;仅独立预览保留,无,正式导演另建,不迁移,已排除"
            };
            File.WriteAllLines(Path.Combine(WorkDir, "object-destinations.csv"), lines);
        }

        static string PathOf(Transform t)
        {
            var parts = new Stack<string>();
            while (t) { parts.Push(t.name); t = t.parent; }
            return string.Join("/", parts);
        }

        static string Bounds(Renderer r) => r ? FormattableString.Invariant(
            $"{r.bounds.center.x:F2},{r.bounds.center.y:F2},{r.bounds.center.z:F2};{r.bounds.size.x:F2},{r.bounds.size.y:F2},{r.bounds.size.z:F2}") : "";
    }
}




