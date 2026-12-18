using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace AlphaStriker.Cinematics
{
    public static class AfterThunderAuthoring
    {
        public const string Root = "Assets/Models/ThunderFoundryBoss/AfterThunder/";
        public const string TimelinePath = Root + "AfterThunder.playable";
        public const string AudioDir = Root + "Audio/";
        public const string DefinitionPath = "Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunderDefinition.asset";

        [MenuItem("Tools/Alpha Striker/雷霆之后/构建播放定义")]
        public static void BuildDefinition()
        {
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
            if (!timeline) throw new InvalidOperationException("Timeline missing: " + TimelinePath);
            var def = AssetDatabase.LoadAssetAtPath<AfterThunderDefinition>(DefinitionPath);
            if (!def)
            {
                if (File.Exists(DefinitionPath)) throw new InvalidOperationException("Cannot load existing definition.");
                def = ScriptableObject.CreateInstance<AfterThunderDefinition>();
                AssetDatabase.CreateAsset(def, DefinitionPath);
            }
            def.timeline = timeline;
            def.tread = LoadAudio("Tread"); def.armour = LoadAudio("Armour"); def.chain = LoadAudio("Chain");
            def.clinker = LoadAudio("Clinker"); def.wind = LoadAudio("Wind"); def.incoming = LoadAudio("Incoming");
            def.idle = LoadAudio("Idle"); def.slew = LoadAudio("Slew"); def.support = LoadAudio("Support");
            def.secondWave = LoadAudio("SecondWave"); def.ring = LoadAudio("Ring"); def.undertone = LoadAudio("Undertone");
            def.thunder = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Models/FacilityPeriphery/Thunder.wav");
            def.blast = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Models/ThunderFoundryBoss/TF04MortarBlast.wav");
            def.smokePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/ThunderFoundryBoss/Entrance/TF04EntranceSmoke.prefab");
            def.blastPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/ThunderFoundryBoss/Entrance/TF04EntranceExplosion.prefab");
            def.cruiseMissilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/ThunderFoundryBoss/Entrance/TF04EntranceSubsonicCruiseMissile.prefab");
            def.groundDustPrefab = def.smokePrefab;
            def.litShader = Shader.Find("Universal Render Pipeline/Lit");
            def.lightShaftShader = Shader.Find("Alpha Striker/Facility/Light shaft");
            Material Ensure(Material existing, string name, Shader shader)
            {
                if (existing) return existing;
                var material = new Material(shader) { name = name };
                AssetDatabase.AddObjectToAsset(material, def);
                return material;
            }
            var trail = Shader.Find("Sprites/Default");
            def.iceTrailMaterial = Ensure(def.iceTrailMaterial, "Ice trail", trail);
            def.vapourMaterial = Ensure(def.vapourMaterial, "Vapour", trail);
            def.dustMaterial = def.smokePrefab.transform.Find("Lifting veil").GetComponent<ParticleSystemRenderer>().sharedMaterial;
            if (!def.emberMaterial)
            {
                def.emberMaterial = Ensure(null, "Ember", def.litShader);
                def.emberMaterial.color = new Color(.92f,.245f,.05f);
                def.emberMaterial.SetFloat("_Metallic", .6f);
                def.emberMaterial.SetFloat("_Smoothness", .59f);
                def.emberMaterial.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(def.emberMaterial);
            }
            def.timelinePath = TimelinePath;
            def.audioDirectory = AudioDir;
            EditorUtility.SetDirty(def);
            AssetDatabase.SaveAssets();
            string reason;
            if (!def.Validate(out reason)) throw new InvalidOperationException("AfterThunderDefinition invalid: " + reason);
            Debug.Log("AFTER_THUNDER_DEFINITION_PASS timeline=" + timeline.duration.ToString("F3") + " clips=" + timeline.GetOutputTracks().SelectMany(t => t.GetClips()).Count() + " deps=" + AssetDatabase.GetDependencies(DefinitionPath, true).Length);
        }

        static AudioClip LoadAudio(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioDir + name + ".wav");
            if (!clip) throw new MissingReferenceException("Audio missing: " + AudioDir + name + ".wav");
            return clip;
        }

        [MenuItem("Tools/Alpha Striker/雷霆之后/验证 Timeline 与分镜")]
        public static void ValidateTimeline()
        {
            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(TimelinePath);
            if (!timeline) throw new MissingReferenceException("Timeline missing: " + TimelinePath);
            if (Math.Abs(timeline.duration - 30) > .0001) throw new InvalidOperationException("Duration mismatch: " + timeline.duration);
            var tracks = timeline.GetOutputTracks().ToArray();
            if (tracks.Length != 1 || tracks[0].GetType() != typeof(AfterThunderTimeline))
                throw new InvalidOperationException("Unexpected tracks.");
            var clips = tracks[0].GetClips().OrderBy(c => c.start).ToArray();
            string[] ids = { "A", "B1", "B2", "B3", "B4", "B5", "B6", "C" };
            if (clips.Length != ids.Length) throw new InvalidOperationException("Clip count " + clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                var shot = clips[i].asset as AfterThunderShot;
                if (!shot || shot.shot != ids[i] || clips[i].displayName != ids[i])
                    throw new InvalidOperationException("Clip " + i + " is not " + ids[i]);
                if (shot.move == null || shot.focus == null || shot.lens == null)
                    throw new InvalidOperationException("Missing curve on " + ids[i]);
                if (Math.Abs(shot.move.keys.Length - ExpectedMoveKeys(ids[i])) > 0)
                    throw new InvalidOperationException("Move curve reset on " + ids[i] + " keys=" + shot.move.keys.Length);
            }
            Debug.Log("AFTER_THUNDER_TIMELINE_PASS clips=8 duration=" + timeline.duration.ToString("F3"));
        }

        static int ExpectedMoveKeys(string id) => id is "B2" or "B5" or "B6" ? 3 : 2;
    }
}
