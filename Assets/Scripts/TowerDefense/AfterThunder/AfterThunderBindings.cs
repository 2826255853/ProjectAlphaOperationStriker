using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace AlphaStriker.Cinematics
{
    /// <summary>
    /// Scene-level binding for the After Thunder playback. Lives on the scene's After Thunder Director.
    /// All references are serialized so the Player build can resolve them without the Editor assembly.
    /// </summary>
    public sealed class AfterThunderBindings : MonoBehaviour
    {
        public enum VersionChoice { Legacy, AfterThunder }

        [Header("Version switch")]
        public VersionChoice selectedVersion = VersionChoice.Legacy;

        [Header("Scene references")]
        public AfterThunderDefinition definition;
        public PlayableDirector director;
        public Transform gateAnchor;
        public Transform middleSpawnAnchor;
        public Transform wallFarAnchor;
        public Transform wallNearAnchor;
        public Transform playerEye;

        [Header("Optional persistent scenery (M1-M6)")]
        public Transform station;
        public Transform pendantPivot, looseChip, looseSlag;
        public Light warning, interior, flare, gold, edge, bounce;
        public Material rim, glass;
        public Transform[] chainLinks;

        /// <summary>Returns the reason this binding cannot play; empty means valid.</summary>
        public string Validate()
        {
            if (definition == null) return "definition missing";
            if (director == null) return "director missing";
            if (definition.timeline == null) return "definition timeline missing";
            if (gateAnchor == null) return "gateAnchor (door-head-0) missing";
            if (middleSpawnAnchor == null) return "middleSpawnAnchor (enemy-spawn-middle) missing";
            if (wallFarAnchor == null) return "wallFarAnchor (front-wall-2) missing";
            if (wallNearAnchor == null) return "wallNearAnchor (front-wall-1) missing";
            if (playerEye == null) return "playerEye missing";
            if (director.playOnAwake) return "director has Play On Awake enabled";
            if (director.playableGraph.IsValid()) return "director is busy";
            var tracks = definition.timeline.GetOutputTracks().ToArray();
            if (tracks.Length != 1) return "timeline must have one output track";
            int clips = 0;
            foreach (var c in tracks[0].GetClips()) clips++;
            if (clips != 8) return "timeline must contain 8 shot clips (A, B1-B6, C)";
            return string.Empty;
        }

        public bool IsConfigured => Validate().Length == 0;
    }
}
