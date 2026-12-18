using System;
using UnityEngine;
using UnityEngine.Playables;

namespace AlphaStriker.Cinematics
{
    [DisallowMultipleComponent, RequireComponent(typeof(PlayableDirector))]
    public sealed class AfterThunderPlayer : MonoBehaviour
    {
#if UNITY_EDITOR
        public static void WithSharedGeometry(AfterThunderDefinition definition, Transform sandbox,
            string key, System.Action<GameObject> publish, System.Func<Vector3, float> surfaceHeight = null) =>
            AfterThunderSequence.WithSharedGeometry(definition, sandbox, key, publish, surfaceHeight);
#endif

        AfterThunderBindings bindings;
        AfterThunderView view;
        GameObject actor;
        Action<string> report;
        AfterThunderSequence take;
        bool waitingForStart;
        internal Func<Transform, Vector3, Vector3, GameObject> StandIn { get; private set; }
        internal Action RestorePreview { get; private set; }

        public void Configure(AfterThunderBindings scene, AfterThunderView cameraView, GameObject boss, Action<string> events)
        {
            if (!scene || scene.director != GetComponent<PlayableDirector>() || !cameraView || !cameraView.eye)
                throw new ArgumentException("Director or camera binding mismatch.");
            if (!scene.definition || !scene.definition.ValidatePlayback(out _) || scene.definition.timeline != scene.director.playableAsset)
                throw new ArgumentException("Invalid playback definition.");
            ResetTake();
            bindings = scene;
            view = cameraView;
            actor = boss;
            report = events;
            StandIn = null;
            RestorePreview = null;
        }

#if UNITY_EDITOR
        public void ConfigurePreview(AfterThunderBindings scene, AfterThunderView cameraView,
            Func<Transform, Vector3, Vector3, GameObject> factory, Action<string> events, Action restore)
        {
            Configure(scene, cameraView, null, events);
            StandIn = factory;
            RestorePreview = restore;
        }
#endif

        internal void Sample(PlayableDirector source)
        {
            if (waitingForStart || !isActiveAndEnabled || !bindings || bindings.director != source || !Application.isPlaying) return;
            double seconds = source.time;
            if (take != null && seconds + .00001 < take.Time) ResetTake();
            PrepareTake();
            take.Sample(seconds);
        }

        void PrepareTake() => take ??= new AfterThunderSequence(this, bindings, view, actor, report);

        internal void PrimeTake()
        {
            waitingForStart = true;
            PrepareTake();
        }

        internal void StartTake() => waitingForStart = false;

        public void ResetTake()
        {
            take?.Dispose();
            take = null;
            waitingForStart = false;
        }

        void OnEnable() => GetComponent<PlayableDirector>().stopped += Stopped;
        void Stopped(PlayableDirector source) => ResetTake();
        void OnDisable()
        {
            GetComponent<PlayableDirector>().stopped -= Stopped;
            ResetTake();
        }
    }
}
