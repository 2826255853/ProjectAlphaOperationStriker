using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Timeline;
using Object = UnityEngine.Object;

namespace AlphaStriker.Cinematics
{
    sealed partial class AfterThunderSequence : IDisposable
    {
        readonly AfterThunderView view;
        readonly Vector3 gate, spawn, halt;
        const float FirstStride = 1.42f, Approach = 4.8f;
        readonly TimelineClip[] clips;
        readonly Transform world;
        readonly List<Object> owned = new();
        readonly Transform dolly;
        readonly DepthOfField depth;
        readonly GameObject boss;
        readonly UniversalAdditionalCameraData eyeData;
        readonly bool originalPost;
        readonly CameraOverrideOption originalDepth;
        readonly bool allowAsyncShaders;
        readonly Transform station;
        readonly Quaternion rest;
        readonly TF04LanceEffects lance;
        TimelineClip active;
        bool charge, settled, handedBack;
        float compression, firstLoad;
        float contactTime = float.PositiveInfinity;
        public double Time { get; private set; } = -1;
        float T => (float)Time;

        public AfterThunderSequence(AfterThunderView view, Vector3 gate, Vector3 spawn, TimelineClip[] clips)
        {
            this.view = view;
            this.gate = gate;
            this.clips = clips;
            this.spawn = spawn;
            halt = spawn + Vector3.forward * (FirstStride + Approach);
            world = new GameObject("After Thunder | take").transform;
            allowAsyncShaders = ShaderUtil.allowAsyncCompilation;
            try
            {
                // The first visible frame of the walker must never use Unity's cyan placeholder.
                ShaderUtil.allowAsyncCompilation = false;
                dolly = Node("Cinematic dolly", world);
                var profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
                var volume = Node("Lens", world).gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100;
                volume.sharedProfile = profile;
                depth = Own(profile.Add<DepthOfField>());
                depth.mode.Override(DepthOfFieldMode.Bokeh);
                depth.focalLength.Override(40);
                depth.aperture.Override(3.8f);
                depth.active = false;
                var bloom = Own(profile.Add<Bloom>());
                bloom.intensity.Override(.24f);
                bloom.threshold.Override(1f);
                bloom.scatter.Override(.54f);
                eyeData = view.eye.GetUniversalAdditionalCameraData();
                originalPost = eyeData.renderPostProcessing;
                originalDepth = eyeData.requiresDepthOption;
                eyeData.renderPostProcessing = true;
                eyeData.requiresDepthTexture = true;

                var cradle = Node("Display only", world);
                cradle.gameObject.SetActive(false);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TF04FoundryBossAuthoring.PrefabPath);
                boss = Object.Instantiate(prefab, spawn, Quaternion.identity, cradle);
                var walk = boss.GetComponent<TF04FoundryBossMovement>();
                lance = boss.GetComponent<TF04LanceEffects>();
                foreach (var b in boss.GetComponentsInChildren<MonoBehaviour>(true))
                    if (b && b != walk && b != lance) b.enabled = false;
                foreach (var c in boss.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                foreach (var a in boss.GetComponentsInChildren<AudioSource>(true)) a.playOnAwake = false;
                var follower = boss.GetComponent<MonsterPathFollower>();
                follower.InitializeAuthoredRoute(new[] { halt + Vector3.forward*12 }, 0, null);
                station = boss.GetComponentsInChildren<Transform>(true).First(n => n.name == "RemoteStation_Yaw");
                rest = station.localRotation;
                view.Bind(walk);
                view.Contact += Touchdown;
                boss.SetActive(false);
                cradle.gameObject.SetActive(true);
                BuildSet();
                BuildDebris();
                BuildCharge();
                BuildImpacts();
                BuildSound();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Sample(double seconds)
        {
            if (Math.Abs(seconds - Time) < .000001) return;
            // A composition-only seek must not emit every preceding blast and line of dialogue.
            float before = Time < 0 && seconds > 0 ? (float)seconds - .0001f : T;
            Time = seconds;
            view.Seconds = T;
            SampleSet(before);
            SampleDebris();
            SampleImpacts(before);
            SampleSound(before);
            var clip = clips.LastOrDefault(c => seconds + .000001 >= c.start);
            if (clip == null) return;
            var shot = (AfterThunderShot)clip.asset;
            if (T >= 15)
            {
                if (!boss.activeSelf) boss.SetActive(true);
                float travel = Mathf.Lerp(0, FirstStride, Mathf.InverseLerp(15,16.1f,T)) +
                    Mathf.Lerp(0,Approach,Mathf.InverseLerp(16.1f,18.9f,T)) +
                    Mathf.Lerp(0,2.4f,Mathf.InverseLerp(27.56f,29,T));
                boss.transform.position = spawn + Vector3.forward * travel;
                if (T >= contactTime)
                {
                    float dip = .116f * Ease(.04f,.23f,T-contactTime);
                    if (dip > firstLoad) view.Compress(dip-firstLoad);
                    firstLoad = dip;
                }
                if (T >= 18.94f && !settled) { view.Settle(); settled = true; }
                float load = .12f * Ease(18.95f, 19.33f, T);
                if (load > compression) view.Compress(load - compression);
                compression = load;
                float yaw = Mathf.Lerp(21, -32, Ease(21.57f,23.26f,T));
                station.localRotation = Quaternion.AngleAxis(yaw, station.parent.InverseTransformDirection(Vector3.up)) * rest;
            }

            if (T >= 24 && T < 26.4f && !charge)
            {
                lance.BeginCharge();
                charge = true;
                Mark("lightOn");
            }
            if (T >= 26.4f && charge)
            {
                lance.CancelCharge();
                charge = false;
                Mark("lightOff");
            }
            SampleCharge();
            // The A clip borrows the eye only for the exterior insert.
            bool exterior = shot.shot == "A" && T >= 7 && T < 13;
            if (exterior || shot.shot.StartsWith("B", StringComparison.Ordinal))
            {
                bool taking = view.CanLook;
                if (taking) view.Take(dolly);
                float u = exterior ? Mathf.InverseLerp(7, 13, T)
                    : Mathf.Clamp01((float)((seconds - clip.start) / clip.duration));
                float progress = shot.move.Evaluate(u);
                Vector3 anchor = shot.shot switch
                {
                    "A" => gate,
                    "B1" => halt - Vector3.forward * 5.25f,
                    "B2" => halt - Vector3.forward * 2.86f,
                    _ => halt
                };
                Vector3 eye = anchor + shot.eye + shot.dolly * progress;
                Vector3 aim = anchor + shot.aim + shot.pan * progress;
                if (exterior)
                {
                    float Kick(float age) => Decay(age, 8) * Mathf.Sin(age * 42);
                    aim.y += .22f * Kick(T - FarHit) + .41f * Kick(T - NearHit);
                }
                dolly.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                view.eye.fieldOfView = shot.fieldOfView + shot.lens.Evaluate(u);
                depth.active = shot.shot is "B1" or "B4" or "B5";
                depth.focusDistance.Override(shot.focus.Evaluate(u));
                if (!exterior && taking) Mark("take");
                if (!exterior && active != clip && shot.shot != "B1") Mark(shot.shot);
            }
            else if (shot.shot == "A" && !view.CanLook) view.Release();
            // The final contact normally returns the eye in LateUpdate. Also recover on direct seeks.
            if (T > 29.02f && !view.CanLook) HandBack();
            active = clip;
        }

        void Touchdown(int leg, Pose support)
        {
            bool heavy = leg == 1;
            if (heavy && T<17) contactTime = T;
            FootDust(support.position, heavy);
            PlayFoot(support.position, heavy);
            if (heavy && T >= 29) HandBack();
        }

        void HandBack()
        {
            if (handedBack) return;
            handedBack = true;
            depth.active = false;
            view.Release();
            Mark("return");
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));
        static void Mark(string id) => CinematicPreviewWindow.ReportEvent(id);

        static Transform Node(string label, Transform parent)
        {
            var obj = new GameObject(label).transform;
            obj.SetParent(parent, false);
            return obj;
        }

        U Own<U>(U item) where U : Object { owned.Add(item); return item; }

        public void Dispose()
        {
            ShaderUtil.allowAsyncCompilation = allowAsyncShaders;
            if (station) station.localRotation = rest;
            if (lance) lance.CancelCharge();
            if (eyeData)
            {
                eyeData.renderPostProcessing = originalPost;
                eyeData.requiresDepthOption = originalDepth;
            }
            if (view)
            {
                view.Contact -= Touchdown;
                view.Unbind();
            }
            if (world) world.gameObject.SetActive(false);
            if (world) Object.DestroyImmediate(world.gameObject);
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i]) Object.DestroyImmediate(owned[i]);
            owned.Clear();
        }
    }
}
