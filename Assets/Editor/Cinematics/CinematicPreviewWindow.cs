using System;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;

namespace AlphaStriker.Cinematics
{
    public sealed class CinematicPreviewWindow : EditorWindow
    {
        [Serializable] public class Shot
        {
            public string id, goal;
            public float start, end;
            public float[] marks;
        }

        [Serializable] public class Plan
        {
            public int fps;
            public float duration;
            public Shot[] shots;
            public int Frame(float seconds) => Mathf.RoundToInt(seconds * fps);
        }

        const string Sheet = "docs/cinematics/雷霆之后_分镜.json";
        static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "陷阱素材文件夹", "CinematicWorkflow");
        PlayableDirector director;
        Plan plan;
        string json, folder, error;
        int shotIndex, generation, frame;
        float start, end, oldDelta;
        bool running, loop, audio, recording;
        DirectorUpdateMode oldMode;
        double oldTime;
        BinaryWriter samples;
        StreamWriter frames;
        StreamWriter events;
        bool preroll = true;
        bool export = true;
        System.Diagnostics.Process review;
        string status;

        void Export()
        {
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo("python",
                    $"\".agents/skills/alpha-striker-cinematic/scripts/review.py\" \"{folder}\" --encode")
                {
                    UseShellExecute = false, CreateNoWindow = true,
                    WorkingDirectory = Directory.GetCurrentDirectory()
                };
                review = System.Diagnostics.Process.Start(info);
                status = "正在生成拼图和视频";
                EditorApplication.update += PollReview;
            }
            catch (Exception e) { error = e.Message; }
        }

        void PollReview()
        {
            if (review == null || !review.HasExited) return;
            EditorApplication.update -= PollReview;
            status = review.ExitCode == 0 ? "已生成拼图、视频与报告" :
                review.ExitCode == 2 ? "有待核查项，查看 report.md" : "导出失败，运行 review.py 查看错误";
            review.Dispose();
            review = null;
            if (this) Repaint();
        }

        public static void ReportEvent(string id)
        {
            if (owner == null || owner.events == null || !owner.director) return;
            if (string.IsNullOrEmpty(id) || id.IndexOfAny(new[] { ',', '\n', '\r' }) >= 0)
                throw new ArgumentException(nameof(id));
            owner.events.WriteLine(FormattableString.Invariant($"{id},{owner.director.time:R}"));
        }
        int width, height, rate;
        static CinematicPreviewWindow owner;

        [MenuItem("Tools/Alpha Striker/Cinematic Preview")]
        static void Open() => GetWindow<CinematicPreviewWindow>("演出预览");

        internal static CinematicPreviewWindow Bind(PlayableDirector source)
        {
            var window = GetWindow<CinematicPreviewWindow>("演出预览");
            window.Cancel();
            window.director = source;
            window.Reload();
            window.Repaint();
            return window;
        }

        internal static void CancelIfOwned(PlayableDirector source)
        {
            if (owner && owner.director == source) owner.Cancel();
        }

        public static void ValidatePlan()
        {
            var p = Read(out _);
            Debug.Log($"CINEMATIC_PLAN_OK {p.shots.Length} shots, {p.Frame(p.duration)} frames");
        }

        static Plan Read(out string source)
        {
            source = File.ReadAllText(Sheet);
            var p = JsonUtility.FromJson<Plan>(source);
            if (p == null || p.fps < 1 || p.fps > 120 || p.shots == null || p.shots.Length == 0)
                throw new InvalidDataException(Sheet);
            int next = 0;
            foreach (var s in p.shots)
            {
                int last = p.Frame(s.end);
                if (p.Frame(s.start) != next || last <= next || s.marks == null || s.marks.Length == 0 ||
                    s.marks.Any(t => p.Frame(t) < next || p.Frame(t) >= last))
                    throw new InvalidDataException("Invalid shot " + s.id);
                next = last;
            }
            if (next != p.Frame(p.duration)) throw new InvalidDataException("Duration mismatch");
            return p;
        }

        void Reload()
        {
            try
            {
                plan = Read(out json);
                shotIndex = 0;
                start = 0;
                end = plan.duration;
                error = null;
            }
            catch (Exception e) { plan = null; error = e.Message; }
        }

        void OnEnable()
        {
            Reload();
            EditorApplication.playModeStateChanged += OnMode;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
        }

        void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnMode;
            AssemblyReloadEvents.beforeAssemblyReload -= Cancel;
            Cancel();
        }

        void OnMode(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.ExitingPlayMode) Cancel();
        }

        void OnGUI()
        {
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (!string.IsNullOrEmpty(status)) EditorGUILayout.LabelField(status);
            if (running)
            {
                EditorGUILayout.LabelField($"{frame / (float)plan.fps:F2} s    " + (recording ? "录制" : "预览"));
                if (GUILayout.Button("停止并复位")) Cancel();
                return;
            }
            if (!EditorApplication.isPlayingOrWillChangePlaymode && GUILayout.Button("打开《雷霆之后》独立布景"))
                AfterThunderPreview.Prepare();
            if (GUILayout.Button("重读分镜")) Reload();
            if (plan == null) return;
            director = (PlayableDirector)EditorGUILayout.ObjectField("独立预览 Timeline", director, typeof(PlayableDirector), true);
            EditorGUI.BeginChangeCheck();
            int index = EditorGUILayout.Popup("区间", shotIndex, new[]{"全片"}.Concat(plan.shots.Select(s => s.id)).ToArray());
            if (EditorGUI.EndChangeCheck())
            {
                shotIndex = index;
                start = index == 0 ? 0 : plan.shots[index-1].start;
                end = index == 0 ? plan.duration : plan.shots[index-1].end;
            }
            if (index > 0) EditorGUILayout.LabelField(plan.shots[index-1].goal, EditorStyles.wordWrappedLabel);
            start = EditorGUILayout.Slider("开始 (s)", start, 0, plan.duration);
            end = EditorGUILayout.Slider("结束 (s)", end, 0, plan.duration);
            loop = EditorGUILayout.Toggle("循环预览", loop);
            preroll = EditorGUILayout.Toggle("预览时从零预演", preroll);
            if (!preroll && start > 0)
                EditorGUILayout.HelpBox("跳转只检查机位。录制会从零预演以保留烟雾和声音。", MessageType.Info);
            export = EditorGUILayout.Toggle("录完自动导出", export);
            bool ready = EditorApplication.isPlaying && !EditorApplication.isPaused && director &&
                director.isActiveAndEnabled && director.playableAsset && !director.playOnAwake &&
                director.state != PlayState.Playing && !director.playableGraph.IsValid() &&
                director.gameObject.scene.name != "DOUBLE_LAYER_FACILITY" &&
                director.duration + .0001 >= end && plan.Frame(start) < plan.Frame(end) && owner == null;
            if (!ready) EditorGUILayout.HelpBox("需在独立 Play Mode 中指定未启动、关闭 Play On Awake、覆盖所选时段的导演。", MessageType.Info);
            using (new EditorGUI.DisabledScope(!ready))
            {
                if (GUILayout.Button("播放区间")) Run(false);
                using (new EditorGUI.DisabledScope(review != null))
                    if (GUILayout.Button("录制一次并导出关键帧")) Run(true);
            }
            if (Directory.Exists(folder) && GUILayout.Button("打开采集目录")) EditorUtility.RevealInFinder(folder);
        }

        async void Run(bool record)
        {
            if (running || owner != null) return;
            owner = this;
            int token = ++generation;
            running = true;
            recording = record;
            error = null;
            oldMode = director.timeUpdateMode;
            oldTime = director.time;
            oldDelta = Time.captureDeltaTime;
            int first = plan.Frame(start), limit = plan.Frame(end);
            try
            {
                if (Application.isBatchMode) throw new InvalidOperationException("需要可渲染的 Game 视图");
                if (record)
                {
                    CheckView();
                    BeginCapture(first, limit);
                }
                Time.captureFramerate = plan.fps;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                do
                {
                    frame = record || preroll ? 0 : first;
                    await Awaitable.NextFrameAsync();
                    if (token != generation) return;
                    if (record && !(audio = AudioRenderer.Start())) throw new IOException("AudioRenderer.Start");
                    director.time = frame / (double)plan.fps;
                    director.Play();
                    for (; frame < limit; frame++)
                    {
                        if (!director || !director.playableGraph.IsValid())
                            throw new OperationCanceledException("导演已停止，采集已取消。");
                        director.time = frame / (double)plan.fps;
                        director.Evaluate();
                        await Awaitable.EndOfFrameAsync();
                        if (token != generation) return;
                        if (record) Capture(frame >= first);
                        Repaint();
                        await Awaitable.NextFrameAsync();
                        if (token != generation) return;
                    }
                    director.Stop();
                } while (!record && loop);
                if (record)
                {
                    CloseStreams();
                    File.WriteAllText(Path.Combine(folder, "complete.txt"), (limit-first).ToString());
                    if (export) Export();
                }
            }
            catch (Exception e)
            {
                if (token == generation) { error = e.Message; Debug.LogException(e); }
            }
            finally { if (token == generation) Cancel(); }
        }

        void BeginCapture(int first, int limit)
        {
            if (AudioSettings.speakerMode != AudioSpeakerMode.Stereo)
                throw new InvalidOperationException("录制需要立体声输出");
            folder = Path.Combine(Root, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"plan.json"), json);
            frames = new StreamWriter(Path.Combine(folder,"frames.csv"));
            frames.WriteLine("frame,time,width,height,peak");
            events = new StreamWriter(Path.Combine(folder,"events.csv"));
            events.WriteLine("id,time");
            samples = new BinaryWriter(File.Create(Path.Combine(folder,"audio.f32")));
            rate = AudioSettings.outputSampleRate;
            File.WriteAllText(Path.Combine(folder,"range.csv"), $"first,limit,rate\n{first},{limit},{rate}\n");
            width = height = 0;
        }

        static void CheckView()
        {
            if (FindAnyObjectByType<GameStartMenuView>())
                throw new InvalidOperationException("大厅遮挡画面，请先关闭大厅");
            if (FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude).Count(l => l.enabled) != 1)
                throw new InvalidOperationException("需要且只允许一个启用的音频监听器");
        }

        void Capture(bool save)
        {
            if (save) CheckView();
            if (!audio || AudioSettings.outputSampleRate != rate || AudioSettings.speakerMode != AudioSpeakerMode.Stereo)
                throw new InvalidOperationException("音频采集状态异常");
            int count = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
            float peak = 0;
            using (var block = new NativeArray<float>(count, Allocator.Temp))
            {
                if (count > 0 && !AudioRenderer.Render(block)) throw new IOException("AudioRenderer.Render");
                // Advance the same sample clock throughout pre-roll. Only keep the selected range.
                if (!save) return;
                for (int i = 0; i < count; i++)
                {
                    peak = Mathf.Max(peak, Mathf.Abs(block[i]));
                    samples.Write(block[i]);
                }
            }
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                if (width == 0) { width = image.width; height = image.height; }
                if (image.width != width || image.height != height) throw new IOException("录制中分辨率改变");
                bool mark = plan.shots.Any(s => s.marks.Any(t => plan.Frame(t) == frame));
                File.WriteAllBytes(Path.Combine(folder, $"{frame:D5}.jpg"), image.EncodeToJPG(95));
                if (mark) File.WriteAllBytes(Path.Combine(folder, $"{frame:D5}.png"), image.EncodeToPNG());
                frames.WriteLine(FormattableString.Invariant($"{frame},{director.time:R},{width},{height},{peak:R}"));
            }
            finally { if (image) DestroyImmediate(image); }
        }

        void CloseStreams()
        {
            try { frames?.Dispose(); }
            finally
            {
                frames = null;
                try { samples?.Dispose(); }
                finally { samples = null; events?.Dispose(); events = null; }
            }
        }

        void Cancel()
        {
            if (!running) return;
            ++generation;
            running = false;
            owner = null;
            Time.captureDeltaTime = oldDelta;
            try
            {
                if (director)
                {
                    director.Stop();
                    director.timeUpdateMode = oldMode;
                    director.time = oldTime;
                }
            }
            finally
            {
                try { if (audio) AudioRenderer.Stop(); }
                finally { audio = false; CloseStreams(); Repaint(); }
            }
        }
    }
}
