using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace AlphaStriker.Cinematics
{
    public static class AfterThunderStep02
    {
        public static void Validate()
        {
            AfterThunderAuthoring.ValidateTimeline();
            var def = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(AfterThunderAuthoring.DefinitionPath);
            if (!def) throw new InvalidOperationException("Definition asset missing: " + AfterThunderAuthoring.DefinitionPath);
            string reason;
            if (!def.Validate(out reason)) throw new InvalidOperationException("Definition invalid: " + reason);
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(AfterThunderAuthoring.TimelinePath);
            if (def.timeline != timeline) throw new InvalidOperationException("Unexpected Timeline binding.");
            var dependencies = AssetDatabase.GetDependencies(AfterThunderAuthoring.DefinitionPath, true);
            Debug.Log("AFTER_THUNDER_DEPS " + string.Join(", ", dependencies));
            if (dependencies.Any(p => p.StartsWith("Assets/") && p.Contains("/Editor/")) || dependencies.Count(p => p.EndsWith(".wav")) != 14)
                throw new InvalidOperationException("Editor dependency or incomplete audio.");
            if (timeline.GetOutputTracks().Any(t => t.GetType().Assembly.GetName().Name == "Assembly-CSharp-Editor"))
                throw new InvalidOperationException("Timeline track still lives in editor assembly.");
            foreach (var clip in timeline.GetOutputTracks().SelectMany(t => t.GetClips()))
                if (clip.asset.GetType().Assembly.GetName().Name != "Assembly-CSharp")
                    throw new InvalidOperationException("Clip asset still editor-only: " + clip.displayName);
            if (timeline.GetOutputTracks().SelectMany(t => t.GetClips()).Any(c => !(c.asset is AfterThunderShot)))
                throw new InvalidOperationException("Timeline clip type missing.");
            // Prove the 8 curves match the Step 01 baseline text exactly (times, values, tangents).
            string baseline = Path.Combine(AfterThunderBaseline.DefaultWorkDir, "timeline-baseline.txt");
            if (!File.Exists(baseline)) throw new FileNotFoundException(baseline);
            {
                var expected = File.ReadAllLines(baseline).Where(l => l.StartsWith("  curves,") || l.StartsWith("clip,")).ToArray();
                var actual = new System.Collections.Generic.List<string>();
                foreach (var clip in timeline.GetOutputTracks().Single().GetClips().OrderBy(c => c.start))
                {
                    var shot = (AfterThunderShot)clip.asset;
                    actual.Add(FormattableString.Invariant($"clip,{clip.displayName},{clip.start:F6},{clip.duration:F6},{shot.shot},{F(shot.eye)},{F(shot.aim)},{F(shot.dolly)},{F(shot.pan)},{shot.fieldOfView:F4}"));
                    actual.Add("  curves,move=" + Curve(shot.move));
                    actual.Add("  curves,focus=" + Curve(shot.focus));
                    actual.Add("  curves,lens=" + Curve(shot.lens));
                }
                if (!expected.SequenceEqual(actual))
                    throw new InvalidOperationException("Timeline curves differ from Step 01 baseline.");
            }
            Debug.Log("AFTER_THUNDER_STEP02_PASS timeline=" + timeline.duration.ToString("F3") + " clips=" + timeline.GetOutputTracks().SelectMany(t => t.GetClips()).Count() + " audio=" + AssetDatabase.GetDependencies(AfterThunderAuthoring.DefinitionPath, true).Count(p => p.EndsWith(".wav")) + " curves=identical");
        }

        static string F(Vector3 v) => FormattableString.Invariant($"{v.x:F3},{v.y:F3},{v.z:F3}");
        static string Curve(AnimationCurve curve) => curve == null ? "null" :
            string.Join(";", curve.keys.Select(k => FormattableString.Invariant($"[t={k.time:F4},v={k.value:F4},in={k.inTangent:F4},out={k.outTangent:F4}]")));

        public static void BuildPlayer()
        {
            Validate();
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No enabled build scenes.");
            string output = Environment.GetEnvironmentVariable("TF04_PLAYER_OUT");
            if (string.IsNullOrEmpty(output)) output = Path.Combine(AfterThunderBaseline.DefaultWorkDir.Replace(@"\ThunderFoundryBoss\versions\v000020.wip", ""), "PlayerBuild", "AfterThunderStep02.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.DetailedBuildReport
            };
            // No production scene references this definition until the next integration stage.
            var original = PlayerSettings.GetPreloadedAssets();
            var definition = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(AfterThunderAuthoring.DefinitionPath);
            UnityEditor.Build.Reporting.BuildReport report;
            try
            {
                PlayerSettings.SetPreloadedAssets(original.Append(definition).ToArray());
                report = BuildPipeline.BuildPlayer(options);
            }
            finally { PlayerSettings.SetPreloadedAssets(original); }
            Debug.Log("AFTER_THUNDER_PLAYER_BUILD " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors + " path=" + output);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                throw new InvalidOperationException("Player build failed: " + report.summary.result);
            var packed = report.packedAssets.SelectMany(a => a.contents).Select(a => a.sourceAssetPath).ToHashSet();
            var required = AssetDatabase.GetDependencies(AfterThunderAuthoring.DefinitionPath, true)
                .Where(path => path.EndsWith(".wav") || path.EndsWith(".prefab") || path.EndsWith(".playable") ||
                               path == AfterThunderAuthoring.DefinitionPath).ToArray();
            var missing = required.Where(path => !packed.Contains(path)).ToArray();
            if (missing.Length != 0) throw new InvalidOperationException("Missing from Player: " + string.Join(", ", missing));
            Debug.Log("AFTER_THUNDER_PACKED " + string.Join(", ", required));
        }
    }
}
