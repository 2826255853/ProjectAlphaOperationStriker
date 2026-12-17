using UnityEngine;
using UnityEngine.Playables;

namespace AlphaStriker.Cinematics
{
    public sealed class AfterThunderShot : PlayableAsset
    {
        public string shot;
        public Vector3 eye, aim, dolly, pan;
        public float fieldOfView;
        public AnimationCurve move, focus, lens;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
