using System;
using System.Linq;
using UnityEngine;

namespace AlphaStriker.Cinematics
{
    /// <summary>
    /// Serialized references for the After Thunder playback. Lives in a persistent asset and is
    /// assigned to the scene-level bindings / director so runtime playback never uses AssetDatabase.
    /// </summary>
    [CreateAssetMenu(menuName = "Alpha Striker/After Thunder Definition")]
    public sealed class AfterThunderDefinition : ScriptableObject
    {
        [Header("Timeline")]
        public UnityEngine.Timeline.TimelineAsset timeline;

        [Header("Audio")]
        public AudioClip tread, armour, chain, clinker, wind, incoming, idle, slew, support, secondWave, ring, undertone;
        public AudioClip thunder, blast;

        [Header("Impact / effect assets")]
        public GameObject smokePrefab;
        public GameObject blastPrefab;
        public GameObject cruiseMissilePrefab;
        public GameObject groundDustPrefab;
        public Material vapourMaterial;
        public Material iceTrailMaterial;
        public Material emberMaterial, dustMaterial;
        public Shader lightShaftShader;
        public Shader litShader;

        [Header("Source paths (editor diagnostics only)")]
        public string timelinePath = "Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunder.playable";
        public string audioDirectory = "Assets/Models/ThunderFoundryBoss/AfterThunder/Audio/";

        public AudioClip FindAudio(string id)
        {
            switch (id)
            {
                case "Tread": return tread;
                case "Armour": return armour;
                case "Chain": return chain;
                case "Clinker": return clinker;
                case "Wind": return wind;
                case "Incoming": return incoming;
                case "Idle": return idle;
                case "Slew": return slew;
                case "Support": return support;
                case "SecondWave": return secondWave;
                case "Ring": return ring;
                case "Undertone": return undertone;
                case "Thunder": return thunder;
                case "Blast": return blast;
                default: return null;
            }
        }


        /// <summary>
        /// Runtime playback requirements. A missing voice line only removes that cue and keeps the
        /// on-screen subtitle, so audio is deliberately not part of this check.
        /// </summary>
        public bool ValidatePlayback(out string reason)
        {
            if (timeline == null) { reason = "definition.timeline missing"; return false; }
            if (!timeline.GetOutputTracks().Any()) { reason = "timeline has no tracks"; return false; }
            if (smokePrefab == null || blastPrefab == null || cruiseMissilePrefab == null)
            { reason = "definition effect prefab missing"; return false; }
            if (!litShader || !lightShaftShader || !vapourMaterial || !iceTrailMaterial || !emberMaterial || !dustMaterial)
            { reason = "definition material or shader missing"; return false; }
            reason = string.Empty;
            return true;
        }

        public bool Validate(out string reason)
        {
            if (!ValidatePlayback(out reason)) return false;
            foreach (string id in new[]{"Tread","Armour","Chain","Clinker","Wind","Incoming","Idle","Slew","Support","SecondWave","Ring","Undertone","Thunder","Blast"})
                if (FindAudio(id) == null) { reason = "definition audio missing: " + id; return false; }
            reason = string.Empty;
            return true;
        }
    }
}
