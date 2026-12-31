using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static CinderCyborgAnimation;
using static UnityEngine.Mathf;

// Sample the actual CC-19 bind pose in prefab space. Only the pelvis translates.
internal sealed class CinderCyborgMotionBaker
{
    const int Fps = 30;
    readonly Transform root;
    readonly Dictionary<string, Transform> bones;
    readonly Dictionary<string, Quaternion> rest;
    readonly Dictionary<string, Vector3> origins;

    public CinderCyborgMotionBaker(Transform root, SkinnedMeshRenderer skin)
    {
        this.root = root;
        bones = skin.bones.ToDictionary(b => b.name);
        rest = bones.ToDictionary(b => b.Key, b => b.Value.rotation);
        origins = bones.ToDictionary(b => b.Key, b => b.Value.position);
    }

    public AnimatorController Build(string folder)
    {
        string path = folder + "CC19.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
            ?? AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        var bind = bones.Values.ToDictionary(b => b, b => b.localRotation);

        void ResetPose()
        {
            foreach (var pair in bind) pair.Key.localRotation = pair.Value;
            bones["Pelvis"].position = origins["Pelvis"];
        }

        void Bake(string name, int frames, bool loop, Action<float> pose, int row)
        {
            string clipPath = folder + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (!clip)
            {
                clip = new AnimationClip { name = name };
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            clip.ClearCurves();
            clip.frameRate = Fps;
            var rotations = bones.Values.ToDictionary(b => b, _ => new Quaternion[frames + 1]);
            var positions = new Vector3[frames + 1];
            for (int i = 0; i <= frames; i++)
            {
                ResetPose();
                pose((float)i / frames);
                positions[i] = bones["Pelvis"].localPosition;
                foreach (var pair in rotations)
                {
                    var q = pair.Key.localRotation;
                    if (i > 0 && Quaternion.Dot(pair.Value[i - 1], q) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    pair.Value[i] = q;
                }
            }
            ResetPose();

            var bindings = new List<EditorCurveBinding>();
            var curves = new List<AnimationCurve>();
            void Channel(Transform bone, string property, Func<int, float> sample)
            {
                string relative = AnimationUtility.CalculateTransformPath(bone, root);
                bindings.Add(EditorCurveBinding.FloatCurve(relative, typeof(Transform), property));
                var curve = new AnimationCurve();
                for (int f = 0; f <= frames; f++) curve.AddKey((float)f / Fps, sample(f));
                for (int f = 0; f <= frames; f++) curve.SmoothTangents(f, 0f);
                curves.Add(curve);
            }

            for (int axis = 0; axis < 3; axis++)
                Channel(bones["Pelvis"], "localPosition." + "xyz"[axis], i => positions[i][axis]);
            foreach (var pair in rotations)
            {
                if (pair.Value.All(q => Quaternion.Angle(q, bind[pair.Key]) < 0.01f)) continue;
                for (int axis = 0; axis < 4; axis++)
                    Channel(pair.Key, "localRotation." + "xyzw"[axis], i => pair.Value[i][axis]);
            }
            AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            var state = machine.states.FirstOrDefault(s => s.state.name == name).state
                ?? machine.AddState(name, new Vector3(270f, 60f * row));
            state.motion = clip;
            if (name == Idle) machine.defaultState = state;
            EditorUtility.SetDirty(state);
        }

        Bake(Idle, 1, true, _ => { }, 0);
        Bake(Walk, Fps, true, t => Gait(t, false), 1);
        Bake(Chase, RoundToInt(Fps * ChaseDuration), true, t => Gait(t, true), 2);
        Bake(Left, 27, false, t => Swipe(t, -1), 3);
        Bake(Right, 27, false, t => Swipe(t, 1), 4);
        Bake(Slam, RoundToInt(Fps * SlamDuration), false, GroundSlam, 5);
        EditorUtility.SetDirty(machine);
        return controller;
    }

    void Rotate(string bone, float pitch, float yaw, float roll)
    {
        bones[bone].rotation = Quaternion.Euler(pitch, yaw, roll) * rest[bone];
    }

    // Two links meet the planted ankle with the knee pointing towards the toe.
    void Leg(int side, float stride, float lift, float angle)
    {
        string suffix = side < 0 ? ".L" : ".R";
        string thigh = "Thigh" + suffix, shin = "Shin" + suffix, foot = "Foot" + suffix;
        var hip = bones[thigh].position;
        var goal = origins[foot] + new Vector3(0f, lift, stride);
        var upper = origins[shin] - origins[thigh];
        var lower = origins[foot] - origins[shin];
        var axis = (goal - hip).normalized;
        float reach = Vector3.Distance(goal, hip);
        float along = (upper.sqrMagnitude - lower.sqrMagnitude + reach * reach) / (2f * reach);
        var pole = Vector3.ProjectOnPlane(new Vector3(side * 0.19f, 0, 1), axis).normalized;
        var knee = hip + along * axis + Sqrt(Max(0, upper.sqrMagnitude - along * along)) * pole;
        bones[thigh].rotation = Quaternion.FromToRotation(upper, knee - hip) * rest[thigh];
        bones[shin].rotation = Quaternion.FromToRotation(lower, goal - bones[shin].position) * rest[shin];
        Rotate(foot, angle, 0, 0);
    }

    void Torso(Vector3 shift, float pelvisPitch, float hips, float lean, float twist, float bank)
    {
        bones["Pelvis"].position = origins["Pelvis"] + shift;
        Rotate("Pelvis", pelvisPitch, hips, bank * 0.4f);
        Rotate("Spine", Lerp(pelvisPitch, lean, 0.56f), (hips + twist) * 0.5f, bank * 0.75f);
        Rotate("Chest", lean, twist, bank);
        Rotate("Neck", lean * 0.76f, twist * 0.65f, bank * 0.6f);
        Rotate("Head", lean * 0.45f, twist * 0.25f, bank * 0.25f);
    }

    void Arm(int side, float upper, float lower, float wrist, float spread, float yaw, float curl,
        float palm = 0f)
    {
        string suffix = side < 0 ? ".L" : ".R";
        Rotate("UpperArm" + suffix, -upper, yaw, side * spread);
        Rotate("Forearm" + suffix, -lower, yaw, side * spread * 0.35f);
        var hand = Quaternion.Euler(-wrist, yaw, side * spread * 0.25f);
        if (palm > 0f)
        {
            // The plated back faces away from the runner's target, fingers up.
            var back = new Vector3(side * 0.82f, 0, 0.57f);
            var bind = Quaternion.LookRotation(back, new Vector3(0, -1, 0.25f));
            var push = Quaternion.LookRotation(new Vector3(-0.08f, 0.42f, -1), Vector3.up);
            hand = Quaternion.Slerp(hand, push * Quaternion.Inverse(bind), palm);
        }
        string handName = "Hand" + suffix;
        bones[handName].rotation = hand * rest[handName];
        var hinge = new Vector3(0.57f, 0, -side * 0.82f);
        for (int i = 1; i <= 4; i++)
        {
            string digit = "Digit" + i + suffix;
            var fan = Quaternion.AngleAxis((i - 2.5f) * palm * 6f, new Vector3(0.82f, 0, side * 0.57f));
            var bend = hand * fan * Quaternion.AngleAxis(curl, hinge);
            bones[digit].rotation = bend * rest[digit];
            bones[digit + ".Tip"].rotation = bend * Quaternion.AngleAxis(curl * 0.92f, hinge) * rest[digit + ".Tip"];
        }
        string thumb = "Thumb" + suffix;
        bones[thumb].rotation = hand * Quaternion.Euler(0, side * curl * 0.6f, side * palm * 20f) * rest[thumb];
    }

    void Gait(float time, bool run)
    {
        float phase = time * PI * 2f;
        float step = Cos(phase);
        float sway = Sin(phase);
        float down = Cos(2f * phase - (run ? 1.9f : 0.58f));
        float drop = run ? 0.154f + 0.05f * down : 0.09f + 0.033f * down;
        Torso(new Vector3(sway * 0.035f, -drop, 0), run ? 12 : 4, -step * 9,
            (run ? 27 : 10) + down * 2, run ? 17 + 5 * step : 11 * step, -sway * 4);

        for (int side = -1; side <= 1; side += 2)
        {
            float t = Repeat(time + (side < 0 ? 0.5f : 0f), 1f);
            float support = run ? 0.38f : 0.54f;
            float stride = run ? ChaseStride : WalkStride;
            float z = (support * 0.5f - t) * stride;
            float lift = 0f, angle = 0f;
            if (t > support)
            {
                float swing = (t - support) / (1 - support);
                float arc = Sin(PI * swing);
                z += stride * SmoothStep(0, 1, swing);
                lift = arc * (run ? 0.32f : 0.115f) * (1f + 0.4f * Cos(PI * swing));
                angle = arc * (run ? 36 : 14) * Cos(PI * (swing - 0.14f));
            }
            Leg(side, z, lift, angle);

            float counter = -side * Cos(phase - 0.22f);
            if (run && side < 0)
                Arm(side, 85 + 4 * sway, 66 + 3 * sway, 68, 4, 10, -17, 1);
            else if (run)
                Arm(side, -17 + 44 * counter, 23 + 48 * counter, 31 + 44 * counter, 8, -10, 29);
            else
                Arm(side, -7 + 26 * counter, 5 + 24 * counter, 6 + 20 * counter, 4, -side * 3, 8);
        }
    }

    static float Ease(float frame, float start, float end) =>
        SmoothStep(0f, 1f, InverseLerp(start, end, frame));

    void Swipe(float time, int side)
    {
        float f = time * 27;
        float wind = Ease(f, 0, 9) - Ease(f, 9, 15);
        float cut = Ease(f, 9, 15) - Ease(f, 15, 20);
        float follow = Ease(f, 15, 20) - Ease(f, 20, 27);
        float weight = wind + cut + follow;
        float drive = cut + 0.72f * follow;
        float twist = side * (34 * wind - 39 * cut - 52 * follow);
        Torso(new Vector3(side * (0.055f * wind - 0.065f * drive), -0.07f * weight,
            0.165f * drive - 0.055f * wind), 6 * weight, twist * 0.32f,
            6 * wind + 23 * drive, twist, side * (9 * wind - 11 * drive));
        Leg(-1, 0, 0, 0);
        Leg(1, 0, 0, 0);
        Arm(-side, 22 * wind - 24 * drive, 28 * wind - 8 * drive, 24 * wind - 5 * drive,
            12 * weight, -side * 6 * weight, 22 * weight);
        Arm(side, 28 * wind + 89 * cut + 53 * follow, 52 * wind + 55 * cut + 24 * follow,
            58 * wind + 65 * cut + 25 * follow, 49 * wind + 3 * cut + 8 * follow,
            side * (70 * wind - 17 * cut - 68 * follow), 12 * wind - 6 * cut + 22 * follow);
    }

    void GroundSlam(float time)
    {
        float f = time * 35;
        float gather = Ease(f, 0, 4) - Ease(f, 4, 9);
        float raise = Ease(f, 2, 10) - Ease(f, 10, 15);
        float hit = Ease(f, 10, 15) - Ease(f, 21, 35);
        float bounce = Ease(f, 15, 17) - Ease(f, 17, 21);
        float crouch = 0.1f * gather + 0.025f * raise + 0.494f * hit - 0.035f * bounce;
        Torso(new Vector3(0, -crouch, -0.105f * hit), 44 * hit, 0,
            16 * gather - 20 * raise + 101 * hit - 5 * bounce, 0, 0);
        for (int side = -1; side <= 1; side += 2)
        {
            Leg(side, 0, 0, 0);
            Arm(side, 162 * raise + 12 * hit, 153 * raise - 9 * hit,
                175 * raise + 6 * hit, 24 * gather + 12 * raise + 4 * hit,
                -side * (9 * raise + 24 * hit), 49 * (raise + hit));
        }
    }
}
