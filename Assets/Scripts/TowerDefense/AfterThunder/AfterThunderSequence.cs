using System;
using System.Collections.Generic;
using System.Linq;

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
        readonly AfterThunderDefinition definition;
        readonly Action<string> report;
        readonly Action restorePreview;
        readonly bool preview, sharedFacade, sharedLane;
        readonly Transform station;
        readonly Quaternion rest;
        readonly TF04LanceEffects lance;
        readonly MonsterPathFollower follower;
        readonly TF04BossEntranceCinematic cinematic;
        TimelineClip active;
        bool charge, chargeStarted, settled, handedBack, shown;
        float compression, firstLoad;
        float contactTime = float.PositiveInfinity;
        public double Time { get; private set; } = -1;
        float T => (float)Time;

        public AfterThunderSequence(AfterThunderPlayer player, AfterThunderBindings scene, AfterThunderView view,
            GameObject actor, Action<string> report)
        {
            this.view = view;
            this.report = report;
            definition = scene.definition;
            gate = scene.gateAnchor.position;
            spawn = scene.middleSpawnAnchor.position;
            clips = definition.timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Single()
                .GetClips().OrderBy(c => c.start).ToArray();
            halt = spawn + Vector3.forward * (FirstStride + Approach);
            preview = player.StandIn != null;
            sharedFacade = scene.facade != null;
            sharedLane = scene.laneScenery != null;
            world = new GameObject("After Thunder | take").transform;
            try
            {
                restorePreview = player.RestorePreview;
                boss = preview ? player.StandIn(world, spawn, halt) : actor;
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

                var walk = boss.GetComponent<TF04FoundryBossMovement>();
                lance = boss.GetComponent<TF04LanceEffects>();
                follower = preview ? null : boss.GetComponent<MonsterPathFollower>();
                cinematic = boss.GetComponent<TF04BossEntranceCinematic>();
                station = cinematic ? cinematic.AfterThunderStation : null;
                if (!station) station = preview ? scene.station : FindDeep(boss.transform, "RemoteStation_Yaw");
                if (!station) station = scene.station;
                rest = station ? station.localRotation : Quaternion.identity;
                if (walk) view.Bind(walk);
                view.Contact += Touchdown;
                set = Node("Freight entrance", world);
                set.position = gate;
                BindBossFixtures();
#if UNITY_EDITOR
                if (preview)
                {
                    BuildSet(scene);
                    BuildDebris(scene);
                    if (!bossFixtures) BuildCharge();
                }
                else
#endif
                    BindSet(scene);
                BuildImpacts(scene);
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
                if (preview) { if (!boss.activeSelf) boss.SetActive(true); }
                else if (!shown)
                {
                    shown = true;
                    if (cinematic) cinematic.SetVisualVisible(true);
                }
                float travel = Mathf.Lerp(0, FirstStride, Mathf.InverseLerp(15,16.1f,T)) +
                    Mathf.Lerp(0,Approach,Mathf.InverseLerp(16.1f,18.9f,T)) +
                    Mathf.Lerp(0,2.4f,Mathf.InverseLerp(27.56f,29,T));
                if (preview) boss.transform.position = spawn + Vector3.forward * travel;
                else if (follower) follower.AdvanceCinematicDistance(travel);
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
                if (station && !handedBack)
                    station.localRotation = Quaternion.AngleAxis(yaw, station.parent.InverseTransformDirection(Vector3.up)) * rest;
                if (headlampGroup && !handedBack && !headlampGroup.gameObject.activeSelf)
                    headlampGroup.gameObject.SetActive(true);
            }

            if (T >= 24 && T < 26.4f && !chargeStarted)
            {
                if (lance) lance.BeginCharge();
                charge = chargeStarted = true;
                Mark("lightOn");
            }
            if (T >= 26.4f && charge)
            {
                if (lance) lance.CancelCharge();
                charge = false;
                Mark("lightOff");
            }
            SampleCharge();
            // The A clip borrows the eye only for the exterior insert.
            bool exterior = shot.shot == "A" && T >= 7 && T < 13;
            if (exterior || shot.shot.StartsWith("B", StringComparison.Ordinal))
            {
                bool taking = view.CanLook;
                if (taking)
                {
                    view.Take(dolly);
                    if (!preview) BossEntranceCinematicState.BeginExclusive();
                }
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
                float lens = shot.fieldOfView + shot.lens.Evaluate(u);
                if (sharedLane && shot.shot == "B2")
                {
                    eye.x -= 3.4f;
                    eye.y = Mathf.Max(eye.y + .11f, anchor.y + 1.17f);
                }
                if (exterior)
                {
                    // Shoot from the central approach ahead of the side pads. This also keeps
                    // both sight lines outside the eight-metre shield volumes on the left pad.
                    if (sharedFacade)
                    {
                        eye += new Vector3(14.2f - .2f * progress, .5f, 10);
                        aim.x += 2;
                        lens += 13;
                    }
                    float Kick(float age) => Decay(age, 8) * Mathf.Sin(age * 42);
                    aim.y += .22f * Kick(T - FarHit) + .41f * Kick(T - NearHit);
                }
                dolly.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                view.eye.fieldOfView = lens;
                depth.active = shot.shot is "B1" or "B4" or "B5";
                depth.focusDistance.Override(shot.focus.Evaluate(u));
                if (!exterior && taking) Mark("take");
                if (!exterior && active != clip && shot.shot != "B1") Mark(shot.shot);
            }
            else if (shot.shot == "A" && !view.CanLook)
            {
                view.Release();
                if (!preview) BossEntranceCinematicState.BeginLookOnly();
            }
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
            ReleaseBossFixtures();
            if (station) station.localRotation = rest;
            depth.active = false;
            view.Release();
            if (!preview) BossEntranceCinematicState.BeginLookOnly();
            Mark("return");
        }

        static float Ease(float a, float b, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a,b,t));
        void Mark(string id) => report?.Invoke(id);

        static Transform Node(string label, Transform parent)
        {
            var obj = new GameObject(label).transform;
            obj.SetParent(parent, false);
            return obj;
        }

        static Transform FindDeep(Transform root, string label)
        {
            if (!root) return null;
            foreach (var item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == label) return item;
            return null;
        }

        U Own<U>(U item) where U : Object { owned.Add(item); return item; }

        public void Dispose()
        {
            Exception first = null;
            void Step(Action action)
            {
                try { action(); }
                catch (Exception exception)
                {
                    if (first == null) first = exception;
                    Debug.LogException(exception);
                }
            }
            Step(() => restorePreview?.Invoke());
            Step(ResetSet);
            Step(() => { if (station) station.localRotation = rest; });
            Step(() => { if (lance) lance.CancelCharge(); });
            Step(() =>
            {
                if (!eyeData) return;
                eyeData.renderPostProcessing = originalPost;
                eyeData.requiresDepthOption = originalDepth;
            });
            Step(() =>
            {
                if (!view) return;
                view.Contact -= Touchdown;
                view.Unbind();
            });
            Step(() =>
            {
                if (!world) return;
                world.gameObject.SetActive(false);
                Object.Destroy(world.gameObject);
            });
            Step(() =>
            {
                for (int i = owned.Count - 1; i >= 0; i--)
                    if (owned[i]) Object.Destroy(owned[i]);
                owned.Clear();
            });
            if (first != null) Debug.LogWarning("AFTER_THUNDER_DISPOSE_PARTIAL " + first.Message);
        }
    }
}
