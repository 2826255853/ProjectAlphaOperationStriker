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
        readonly Quaternion gateRotation, laneRotation;
        readonly Pose followStart, followApproach;
        const float FirstStride = 1.42f, Approach = 4.8f;
        const float ChargeStart = 24f, ChargeFull = 27.1f, LanceFire = 27.2f;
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
        bool charge, settled, handedBack, shown;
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
            gateRotation = scene.gateAnchor.rotation;
            spawn = scene.middleSpawnAnchor.position;
            clips = definition.timeline.GetOutputTracks().OfType<AfterThunderTimeline>().Single()
                .GetClips().OrderBy(c => c.start).ToArray();
            preview = player.StandIn != null;
            var route = preview || !actor ? null : actor.GetComponent<MonsterPathFollower>()?.Waypoints;
            float stopMileage = AfterThunderPlayback.StopMileage;
            var fallback = new Pose(spawn, scene.middleSpawnAnchor.rotation);
            var stop = RouteFrame(route, fallback, stopMileage);
            halt = stop.position;
            laneRotation = stop.rotation;
            followStart = RouteFrame(route, fallback, stopMileage - 5.25f);
            followApproach = RouteFrame(route, fallback, stopMileage - 2.86f);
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
                BuildBossFill();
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
                if (preview) boss.transform.position = spawn + laneRotation * Vector3.forward * travel;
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

            if (T >= ChargeStart && T < LanceFire && !charge)
            {
                if (lance) lance.BeginCharge(ChargeFull - ChargeStart, T - ChargeStart);
                charge = true;
                Mark("lightOn");
            }
            if (before < LanceFire && T >= LanceFire)
            {
                charge = false;
                Mark("lightOff");
                if (lance)
                {
                    // Keep the burst in world space and dispose it with this take on stop/replay.
                    lance.Fire(world);
                    Mark("lanceFire");
                }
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
                Pose frame = shot.shot switch
                {
                    "A" => new Pose(gate, gateRotation),
                    "B1" => followStart,
                    "B2" => followApproach,
                    _ => new Pose(halt, laneRotation)
                };
                Vector3 eyeOffset = shot.eye + shot.dolly * progress;
                Vector3 aimOffset = shot.aim + shot.pan * progress;
                float lens = shot.fieldOfView + shot.lens.Evaluate(u);
                if (sharedLane && shot.shot == "B2")
                {
                    eyeOffset.x -= 3.4f;
                    eyeOffset.y = Mathf.Max(eyeOffset.y + .11f, 1.17f);
                }
                if (exterior)
                {
                    // Shoot from the central approach ahead of the side pads. This also keeps
                    // both sight lines outside the eight-metre shield volumes on the left pad.
                    if (sharedFacade)
                    {
                        eyeOffset += new Vector3(14.2f - .2f * progress, .5f, 10);
                        aimOffset.x += 2;
                        lens += 13;
                    }
                    float Kick(float age) => Decay(age, 8) * Mathf.Sin(age * 42);
                    aimOffset.y += .22f * Kick(T - FarHit) + .41f * Kick(T - NearHit);
                }
                Vector3 eye = frame.position + frame.rotation * eyeOffset;
                Vector3 aim = frame.position + frame.rotation * aimOffset;
                dolly.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye));
                view.SetShotLens(lens);
                depth.active = shot.shot is "B1" or "B4" or "B5" or "B6";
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

        static Pose RouteFrame(IReadOnlyList<Vector3> route, Pose fallback, float mileage)
        {
            for (int i = 1; route != null && i < route.Count; i++)
            {
                Vector3 segment = route[i] - route[i - 1];
                float length = segment.magnitude;
                if (length <= .0001f) continue;
                if (mileage <= length)
                    return new Pose(route[i - 1] + segment * (mileage / length), Quaternion.LookRotation(segment, Vector3.up));
                mileage -= length;
                fallback = new Pose(route[i], Quaternion.LookRotation(segment, Vector3.up));
            }
            return new Pose(fallback.position + fallback.rotation * Vector3.forward * mileage, fallback.rotation);
        }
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
