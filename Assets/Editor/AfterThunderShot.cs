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

        public void SetUp(string id, Vector3 position, Vector3 target, float fov)
        {
            shot = id;
            eye = position;
            aim = target;
            fieldOfView = fov;
            move = AnimationCurve.EaseInOut(0, 0, 1, 1);
            lens = AnimationCurve.Constant(0, 1, 0);
            focus = AnimationCurve.Constant(0, 1, (position - target).magnitude);
            switch (id)
            {
                case "A":
                    dolly = new Vector3(1,-.24f,2.5f);
                    pan = new Vector3(0,-.6f,0);
                    break;
                case "B1":
                    focus = AnimationCurve.EaseInOut(.06f, .84f, .43f, 4.2f);
                    break;
                case "B2":
                    dolly = new Vector3(0, .52f, 6.35f);
                    pan = new Vector3(0, .88f, 2.62f);
                    move = new AnimationCurve(new Keyframe(0, 0, .48f, .48f),
                        new Keyframe(.75f, .82f, 1.02f, 1.02f), new Keyframe(1, 1, 0, 0));
                    break;
                case "B3":
                    dolly = new Vector3(2.32f, .61f, .53f);
                    pan = new Vector3(.85f, .05f, -.07f);
                    move = AnimationCurve.EaseInOut(0, 0, .73f, 1);
                    lens = AnimationCurve.EaseInOut(0, 0, .74f, 7);
                    break;
                case "B4":
                    dolly = new Vector3(.15f, .06f, .25f);
                    pan = new Vector3(.29f, 0, .01f);
                    break;
                case "B5":
                    dolly = new Vector3(.87f, .1f, 7.03f);
                    pan = new Vector3(0, -.05f, 7.45f);
                    move = new AnimationCurve(new Keyframe(0, 0, 1.14f, 1.14f),
                        new Keyframe(.8f, .9f, 1.08f, 1.08f), new Keyframe(.982f, 1, 0, 0));
                    lens = AnimationCurve.EaseInOut(.55f, 0, .98f, -6);
                    focus = AnimationCurve.EaseInOut(.5f, 2.35f, .99f, 1.24f);
                    break;
            }
        }

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
    }
}
