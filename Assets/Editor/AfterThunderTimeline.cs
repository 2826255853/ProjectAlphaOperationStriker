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
        public static TimelineAsset Create()
        {
            var asset = CreateInstance<TimelineAsset>();
            asset.name = "雷霆之后";
            asset.editorSettings.frameRate = 30;
            var track = asset.CreateTrack<AfterThunderTimeline>(null, "TF-04  /  摄影与调度");
            track.Add("A", 0, 15, new Vector3(-14.6f,.95f,-29.5f), new Vector3(-2,6.9f,-1), 37);
            track.Add("B1", 15, 17, new Vector3(-5.55f,.2f,7.8f), new Vector3(-3.15f,.76f,4.6f), 46);
            track.Add("B2", 17, 19.5, new Vector3(-6.4f,.72f,-2.4f), new Vector3(-1.7f,2.23f,0), 56);
            track.Add("B3", 19.5, 21.5, new Vector3(-2.7f,5.48f,.55f), new Vector3(-.85f,4.08f,-1.55f), 42);
            track.Add("B4", 21.5, 23.5, new Vector3(-2.15f,4.24f,-.15f), new Vector3(0,4.66f,-2.05f), 41);
            track.Add("B5", 23.5, 26.5, new Vector3(-1.6f,3.23f,2.45f), new Vector3(0,3.65f,.86f), 51);
            track.Add("B6", 26.5, 29, new Vector3(-4.75f,.5f,15), new Vector3(0,2.64f,1.2f), 32);
            track.Add("C", 29, Length);
            return asset;
        }

        void Add(string id, double start, double end, Vector3 eye = default, Vector3 aim = default, float lens = 0)
        {
            TimelineClip clip = CreateClip<AfterThunderShot>();
            clip.displayName = id;
            clip.start = start;
            clip.duration = end - start;
            ((AfterThunderShot)clip.asset).SetUp(id, eye, aim, lens);
        }

        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int count)
        {
            var mixer = ScriptPlayable<Execute>.Create(graph, count);
            mixer.GetBehaviour().director = go.GetComponent<PlayableDirector>();
            return mixer;
        }

        public sealed class Execute : PlayableBehaviour
        {
            public PlayableDirector director;
            public override void PrepareFrame(Playable playable, FrameData info)
            {
                if (director) AfterThunderPreview.Evaluate(director);
            }
        }
    }
}
