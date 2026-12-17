using System;
using System.Linq;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace AlphaStriker.Cinematics
{
    /// <summary>
    /// Scene-level version switch and anchor binding for the After Thunder playback. Lives on the
    /// scene's "After Thunder Director". The formal facility keeps Legacy; the TF-04 test level
    /// opts in. Missing, disabled or invalid configuration always resolves to Legacy so the old
    /// entrance stays available. All references are serialized so the Player build resolves them
    /// without the Editor assembly.
    /// </summary>
    public sealed class AfterThunderBindings : MonoBehaviour
    {
        public enum VersionChoice { Legacy, AfterThunder }

        [Header("Version switch")]
        public VersionChoice selectedVersion = VersionChoice.Legacy;

        [Header("Playback")]
        public AfterThunderDefinition definition;
        public PlayableDirector director;

        [Header("Scene anchors")]
        [Tooltip("G: door-head-0 XZ on the threshold ground. Unit scale; forward points into the factory.")]
        public Transform gateAnchor;
        [Tooltip("S: first point of the selected middle cargo route. Unit scale; forward follows the route tangent.")]
        public Transform middleSpawnAnchor;
        [Tooltip("Visible mesh of front-wall-2; its bounds locate the far facade hit.")]
        public Transform wallFarAnchor;
        [Tooltip("Visible mesh of front-wall-1; its bounds locate the near facade hit.")]
        public Transform wallNearAnchor;
        [Tooltip("Hit point on front-wall-2; forward is the outward normal.")]
        public Transform wallFarHit;
        [Tooltip("Hit point on front-wall-1; forward is the outward normal.")]
        public Transform wallNearHit;
        [Tooltip("Authored player view marker (scene Main Camera). The active view is resolved at runtime.")]
        public Transform playerEye;

        [Header("Source objects (MapForge ids, for preflight and re-binding)")]
        public Transform gateSource;
        public Transform middleEntrance;
        public Transform middleRouteStart;
        public Transform middleRouteNext;
        public Transform wallFarSource;
        public Transform wallNearSource;

        [Header("Optional persistent scenery (M1-M6)")]
        public Transform station;
        public Transform pendantPivot, looseChip, looseSlag;
        public Transform canopy, facade, laneScenery, loadingBay, gantry, warningBeacon;
        public Light warning, interior, flare, gold, edge, bounce;
        public Material rim, glass;
        public Transform[] chainLinks;

        EnemyInstance activeBoss;
        Guid activeRunId;

        public static bool HitTouchesSurface(Transform surface, Transform hit, float tolerance = .01f)
        {
            if (!surface || !hit || !surface.TryGetComponent(out MeshRenderer renderer) ||
                !renderer.enabled || !surface.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh)
                return false;
            var point = surface.InverseTransformPoint(hit.position);
            var bounds = filter.sharedMesh.bounds;
            if (point.x < bounds.min.x || point.x > bounds.max.x ||
                point.y < bounds.min.y || point.y > bounds.max.y) return false;
            point.z = bounds.min.z;
            return Vector3.Distance(surface.TransformPoint(point), hit.position) <= tolerance &&
                Vector3.Angle(hit.forward, -surface.forward) <= 1f;
        }

        /// <summary>
        /// Claims this scene configuration for one boss instance of one run so a second spawn
        /// cannot start a duplicate performance. A destroyed instance releases the claim naturally.
        /// </summary>
        internal bool TryClaim(EnemyInstance boss)
        {
            if (boss == null || activeBoss != null) return false;
            activeBoss = boss;
            activeRunId = boss.RunId;
            return true;
        }

        internal bool IsClaimedBy(EnemyInstance boss) =>
            boss != null && activeBoss == boss && activeRunId == boss.RunId;

        internal void ReleaseClaim(EnemyInstance boss)
        {
            if (activeBoss != boss) return;
            activeBoss = null;
            activeRunId = Guid.Empty;
        }

        /// <summary>Returns the reason this binding cannot play; empty means valid.</summary>
        public string Validate()
        {
            if (definition == null) return "definition missing";
            if (!definition.ValidatePlayback(out string definitionReason)) return definitionReason;
            if (director == null) return "director missing";
            if (definition.timeline == null) return "definition timeline missing";
            if (director.playableAsset != definition.timeline) return "director timeline mismatch";
            if (director.playOnAwake) return "director has Play On Awake enabled";
            if (director.playableGraph.IsValid()) return "director is busy";
            if (gateAnchor == null) return "gateAnchor (door-head-0) missing";
            if (middleSpawnAnchor == null) return "middleSpawnAnchor (route-cargo-middle-start) missing";
            if (wallFarAnchor == null) return "wallFarAnchor (front-wall-2) missing";
            if (wallNearAnchor == null) return "wallNearAnchor (front-wall-1) missing";
            if (wallFarHit == null) return "wallFarHit (front-wall-2) missing";
            if (wallNearHit == null) return "wallNearHit (front-wall-1) missing";
            if (playerEye == null) return "playerEye (Main Camera) missing";
            if ((gateAnchor.lossyScale - Vector3.one).sqrMagnitude > .000001f) return "gateAnchor must keep unit scale";
            if ((middleSpawnAnchor.lossyScale - Vector3.one).sqrMagnitude > .000001f) return "middleSpawnAnchor must keep unit scale";
            var tracks = definition.timeline.GetOutputTracks().ToArray();
            if (tracks.Length != 1) return "timeline must have one output track";
            int clips = 0;
            foreach (var c in tracks[0].GetClips()) clips++;
            if (clips != 8) return "timeline must contain 8 shot clips (A, B1-B6, C)";
            return string.Empty;
        }

        public bool IsConfigured => Validate().Length == 0;

        /// <summary>
        /// Version that actually plays. Only an explicit, valid AfterThunder configuration opts in;
        /// everything else (including the formal facility) stays on the old entrance.
        /// </summary>
        public VersionChoice EffectiveVersion =>
            selectedVersion == VersionChoice.AfterThunder && IsConfigured ? VersionChoice.AfterThunder : VersionChoice.Legacy;

        /// <summary>True only for the configured middle TF-04 entrance; other entrances always stay on Legacy.</summary>
        public bool AppliesTo(EnemySpawnPoint entrance) =>
            entrance != null && middleEntrance != null && middleEntrance.GetComponent<EnemySpawnPoint>() == entrance;

        /// <summary>
        /// Resolves the scene switch for one spawn entrance. Missing, disabled or ambiguous
        /// configuration resolves to Legacy. <paramref name="bindings"/> is returned only for the
        /// configured middle entrance.
        /// </summary>
        public static VersionChoice ResolveVersion(EnemySpawnPoint entrance, out AfterThunderBindings bindings)
        {
            bindings = null;
            if (!entrance) return VersionChoice.Legacy;
            var scene = entrance.gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded) return VersionChoice.Legacy;
            AfterThunderBindings found = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var candidate in root.GetComponentsInChildren<AfterThunderBindings>(true))
                {
                    if (!candidate || !candidate.isActiveAndEnabled) continue;
                    if (found != null) return VersionChoice.Legacy; // ambiguous configuration: keep the old entrance
                    found = candidate;
                }
            }
            if (found == null || !found.AppliesTo(entrance)) return VersionChoice.Legacy;
            bindings = found;
            return found.EffectiveVersion;
        }
    }
}
