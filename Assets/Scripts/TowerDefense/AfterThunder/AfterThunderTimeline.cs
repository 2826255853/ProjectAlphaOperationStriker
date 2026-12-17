using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace AlphaStriker.Cinematics
{
    [TrackClipType(typeof(AfterThunderShot))]
    [TrackColor(.18f, .57f, .65f)]
    public sealed class AfterThunderTimeline : TrackAsset
    {
        public const double Length = 30;

        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int count)
        {
            var mixer = ScriptPlayable<Execute>.Create(graph, count);
            mixer.GetBehaviour().director = graph.GetResolver() as PlayableDirector;
            return mixer;
        }

        public sealed class Execute : PlayableBehaviour
        {
            public PlayableDirector director;
            public override void PrepareFrame(Playable playable, FrameData info)
            {
                if (director && director.TryGetComponent(out AfterThunderPlayer player)) player.Sample(director);
            }
        }
    }
}
