using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;

namespace AlphaStriker.Cinematics
{
    /// <summary>
    /// Step 04/05 (P2): hands a real spawned TF-04 to the After Thunder performance. Attached by
    /// <see cref="EnemySpawnPoint"/> for the configured middle entrance before the enemy is
    /// initialized, so protection and hidden appearance are in place before Spawned is raised.
    /// Preflight runs after the path follower is bound; any missing key item logs the reason and
    /// releases everything so <see cref="TF04BossEntranceCinematic"/> falls back to the old entrance.
    /// Step 05 adds view/input/audio/environment ownership, pause handling and one idempotent cleanup
    /// used by normal completion, forced stops, disables/destroys, new runs, settlement and unload.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AfterThunderPlayback : MonoBehaviour
    {
        public const float FirstStride = 1.42f;
        public const float Approach = 4.8f;
        public const float StopMileage = FirstStride + Approach;
        public const float HandoffMileage = StopMileage + 2.4f;

        AfterThunderBindings bindings;
        EnemyInstance instance;
        TF04BossEntranceCinematic cinematic;
        EnemyHealth health;
        MonsterPathFollower follower;
        TF04FoundryBossMovement walker;
        TF04LanceEffects lance;
        TF04SmokeGrenadeEffects smoke;
        Transform station;
        AfterThunderPlayer player;
        AfterThunderView view;
        AfterThunderControl control;
        Guid runId;
        bool armed, started, finished, stopRaised;
        bool ownedView, ownedPlayer, ownedControl;
        bool previousCinematicState;
        GameFlowManager flow;
        EconomyManager wallet;
        Guid walletRunId;
        BossEntranceCinematicPhase lastPhase = BossEntranceCinematicPhase.None;

        public bool IsArmed => armed;
        public bool IsPlaying => started;
        public AfterThunderControl Control => control;

        /// <summary>Called by EnemySpawnPoint before EnemyInstance.Initialize raises Spawned.</summary>
        public void Prepare(AfterThunderBindings scene, EnemyInstance owner)
        {
            bindings = scene;
            instance = owner;
            cinematic = GetComponent<TF04BossEntranceCinematic>();
            health = GetComponent<EnemyHealth>();
            if (cinematic) cinematic.SetVisualVisible(false);
            if (health) health.SetProtected(true);
        }

        /// <summary>Runs preflight after PathFollower is assigned and claims the scene configuration.</summary>
        public bool Confirm(MonsterPathFollower pathFollower)
        {
            follower = pathFollower;
            if (instance) runId = instance.RunId;
            if (!instance || instance.Resolution != EnemyInstance.ResolutionState.Alive)
                return Disarm("boss instance is not alive");
            if (!health) health = instance.GetComponent<EnemyHealth>();
            if (!Preflight(out string reason, out string objectId)) return Disarm(reason, objectId);
            if (!bindings.TryClaim(instance)) return Disarm("another boss already claimed the performance");
            follower.BeginCinematic();
            armed = true;
            Debug.Log($"AFTER_THUNDER_PLAYBACK_ARMED run={runId} boss={instance.name} station={(station ? station.name : "missing")}");
            return true;
        }

        /// <summary>
        /// Called from TF04BossEntranceCinematic.Start as the single version branch. Returning true
        /// means the new performance owns this boss and the old entrance routine must not run.
        /// </summary>
        public bool TryBegin(TF04BossEntranceCinematic owner)
        {
            if (!armed || started || finished || owner != cinematic) return false;
            if (!instance || instance.Resolution != EnemyInstance.ResolutionState.Alive || instance.RunId != runId)
                return Disarm("run or boss instance changed before start");
            if (!bindings || !bindings.IsClaimedBy(instance)) return Disarm("claim lost before start");
            if (!Preflight(out string reason, out string objectId)) return Disarm(reason, objectId);
            if (BossEntranceCinematicState.IsPlaying)
                return Disarm("another entrance cinematic is already active", ObjectId(bindings.middleEntrance));
            if (!AfterThunderControl.TryResolveView(out Camera eye, out AfterThunderControl.ViewSource source, out string viewReason) ||
                !eye || !eye.transform.parent)
                return Disarm(viewReason.Length > 0 ? viewReason : "active view or its parent is unavailable",
                    ObjectId(bindings.playerEye));

            Transform root = eye.transform.parent;
            view = root.GetComponent<AfterThunderView>();
            if (!view)
            {
                view = root.gameObject.AddComponent<AfterThunderView>();
                ownedView = true;
            }
            view.PrepareRuntime(eye);

            PlayableDirector director = bindings.director;
            player = director.GetComponent<AfterThunderPlayer>();
            if (!player)
            {
                player = director.gameObject.AddComponent<AfterThunderPlayer>();
                ownedPlayer = true;
            }
            try
            {
                player.Configure(bindings, view, gameObject, OnEvent);
                control = gameObject.AddComponent<AfterThunderControl>();
                ownedControl = true;
                control.Initialize(view, eye, source);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return Disarm("runtime view/input configuration failed: " + exception.Message, ObjectId(bindings.playerEye));
            }

            previousCinematicState = BossEntranceCinematicState.IsPlaying;
            BossEntranceCinematicState.BeginLookOnly();
            lastPhase = BossEntranceCinematicState.Phase;
            smoke = GetComponent<TF04SmokeGrenadeEffects>();
            if (smoke) smoke.SuspendAutomaticLaunch();
            SubscribeLifecycle();
            started = true;
            director.stopped += OnDirectorStopped;
            try
            {
                director.time = 0;
                director.Play();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                FinishTake("director start failed: " + exception.Message);
                return false;
            }
            AudioListener ear = eye.GetComponent<AudioListener>();
            Debug.Log($"AFTER_THUNDER_PLAYBACK_START run={runId} boss={instance.name} bossId={ObjectId(transform)} " +
                      $"station={station.name} view={eye.name} source={control.Source} owner={control.OwnerName} " +
                      $"sensitivity={control.Sensitivity:F3} listener={(ear ? ear.name : "missing")} duration={director.duration:F3} phase={BossEntranceCinematicState.Phase}");
            return true;
        }

        void OnDirectorStopped(PlayableDirector source)
        {
            stopRaised = true;
            Debug.Log($"AFTER_THUNDER_DIRECTOR_STOPPED time={source.time:F3} state={source.state} frame={Time.frameCount}");
        }

        void Update()
        {
            if (!started || finished) return;
            if (control) control.Tick();
            BossEntranceCinematicPhase phase = BossEntranceCinematicState.Phase;
            if (phase != lastPhase)
            {
                lastPhase = phase;
                Debug.Log($"AFTER_THUNDER_VIEW_PHASE phase={phase} time={(bindings && bindings.director ? bindings.director.time : -1):F3} frame={Time.frameCount}");
            }
            if (!bindings || !bindings.director)
            {
                FinishTake("director destroyed");
                return;
            }
            PlayableDirector director = bindings.director;
            // A manual pause keeps time and state Paused without raising stopped. Natural end,
            // director.Stop(), disable or destroy all raise stopped or clear the enabled state.
            bool ended = stopRaised || !director.enabled || !director.gameObject.activeInHierarchy;
            if (!ended) return;
            Debug.Log($"AFTER_THUNDER_DIRECTOR_STATE state={director.state} time={director.time:F3} " +
                      $"enabled={director.enabled} active={director.gameObject.activeInHierarchy} " +
                      $"graph={director.playableGraph.IsValid()} timeScale={Time.timeScale} frame={Time.frameCount}");
            FinishTake("director stopped");
        }

        void OnEvent(string id) => Debug.Log($"AFTER_THUNDER_EVENT id={id}");

        void SubscribeLifecycle()
        {
            flow = GameFlowManager.Instance;
            if (flow) flow.ResultChanged += OnResultChanged;
            wallet = EconomyManager.Instance;
            if (wallet)
            {
                walletRunId = wallet.RunId;
                wallet.RunStarted += OnRunStarted;
            }
            EnemyInstance.Resolved += OnEnemyResolved;
        }

        void UnsubscribeLifecycle()
        {
            if (flow)
            {
                flow.ResultChanged -= OnResultChanged;
                flow = null;
            }
            if (wallet)
            {
                wallet.RunStarted -= OnRunStarted;
                wallet = null;
            }
            EnemyInstance.Resolved -= OnEnemyResolved;
        }

        void OnResultChanged(GameFlowManager.Result result)
        {
            if (started && !finished && result != GameFlowManager.Result.Playing)
                FinishTake("settlement " + result);
        }

        void OnRunStarted(Guid id)
        {
            if (started && !finished && id != walletRunId) FinishTake("new run");
        }

        void OnEnemyResolved(EnemyInstance enemy, EnemyInstance.ResolutionState result)
        {
            if (started && !finished && enemy == instance) FinishTake("boss resolved " + result);
        }

        /// <summary>
        /// The single idempotent cleanup for normal completion and every interruption. Each release
        /// is isolated so one broken reference cannot keep the view/input locks or audio pause held.
        /// </summary>
        void FinishTake(string reason)
        {
            if (!started || finished) return;
            finished = true;
            started = false;
            armed = false;
            UnsubscribeLifecycle();
            string failure = null;
            void Step(Action action, string label)
            {
                try { action(); }
                catch (Exception exception)
                {
                    if (failure == null) failure = label + ": " + exception.Message;
                    Debug.LogException(exception, this);
                }
            }

            PlayableDirector director = bindings ? bindings.director : null;
            if (director)
            {
                Step(() => director.stopped -= OnDirectorStopped, "unsubscribe director");
                Step(() =>
                {
                    if (director.playableGraph.IsValid() && director.state == PlayState.Playing) director.Stop();
                }, "stop director");
            }
            Step(() => { if (follower) follower.EndCinematic(); }, "follower");
            Step(() => { if (health) health.SetProtected(false); }, "health");
            // An interruption before 15 s must reveal the real body immediately at its walked progress.
            Step(() => { if (cinematic) cinematic.SetVisualVisible(true); }, "visual");
            Step(() => { if (smoke) smoke.ResumeAutomaticLaunch(); }, "smoke");
            string bossName = instance ? instance.name : "destroyed";
            float remaining = follower ? follower.RemainingPathDistance : -1f;
            bool stillProtected = health && health.IsProtected;
            float speed = follower ? follower.MoveSpeed : -1f;
            string transientFailure = ReleaseTransients();
            if (failure == null) failure = transientFailure;
            Step(() => { if (bindings) bindings.ReleaseClaim(instance); }, "claim");
            BossEntranceCinematicState.End();
            lastPhase = BossEntranceCinematicPhase.None;
            Debug.Log($"AFTER_THUNDER_PLAYBACK_END reason={reason} run={runId} boss={bossName} remainingRoute={remaining:F3} " +
                      $"protected={stillProtected} speed={speed:F3} phase={BossEntranceCinematicState.Phase} " +
                      $"audioPaused={AudioListener.pause} cursor={Cursor.lockState}/{Cursor.visible} failure={failure ?? "none"}");
        }

        string ReleaseTransients()
        {
            string failure = null;
            void Step(Action action, string label)
            {
                try { action(); }
                catch (Exception exception)
                {
                    if (failure == null) failure = label + ": " + exception.Message;
                    Debug.LogException(exception, this);
                }
            }
            Step(() => { if (player) player.ResetTake(); }, "reset take");
            Step(() => { if (view) view.Unbind(); }, "unbind view");
            Step(() => { if (control) control.Restore(); }, "control restore");
            Step(() => { if (player && ownedPlayer) Destroy(player); }, "destroy player");
            Step(() => { if (view && ownedView) Destroy(view); }, "destroy view");
            Step(() => { if (control && ownedControl) Destroy(control); }, "destroy control");
            player = null;
            view = null;
            control = null;
            ownedPlayer = ownedView = ownedControl = false;
            return failure;
        }

        bool Disarm(string reason, string objectId = null)
        {
            if (armed && bindings) bindings.ReleaseClaim(instance);
            armed = false;
            string failure = null;
            try { if (follower && follower.IsCinematicActive) follower.EndCinematic(); }
            catch (Exception exception) { failure = exception.Message; Debug.LogException(exception, this); }
            try { if (health) health.SetProtected(false); }
            catch (Exception exception) { failure ??= exception.Message; Debug.LogException(exception, this); }
            try { if (cinematic) cinematic.SetVisualVisible(true); }
            catch (Exception exception) { failure ??= exception.Message; Debug.LogException(exception, this); }
            try { if (smoke) smoke.ResumeAutomaticLaunch(); }
            catch (Exception exception) { failure ??= exception.Message; Debug.LogException(exception, this); }
            string transientFailure = ReleaseTransients();
            if (failure == null) failure = transientFailure;
            BossEntranceCinematicState.End();
            Debug.Log($"AFTER_THUNDER_PLAYBACK_FALLBACK reason={reason} object={objectId ?? ObjectId(transform)} boss={(instance ? instance.name : "missing")} run={runId} failure={failure ?? "none"}");
            return false;
        }

        void OnDisable()
        {
            if (started) FinishTake("component disabled");
            else if (armed) Disarm("component disabled before start");
        }

        void OnDestroy()
        {
            if (started) FinishTake("boss destroyed");
            else if (armed) Disarm("boss destroyed before start");
        }

        /// <summary>
        /// Checks every key item named by §2.2.3 before the performance may start. Optional scenery
        /// (M1-M6) and missing voice lines are not checked here. Step 05 adds the active audio
        /// listener and player input as key references because input/audio ownership needs them.
        /// </summary>
        bool Preflight(out string reason, out string objectId)
        {
            reason = string.Empty;
            objectId = ObjectId(transform);
            if (!bindings) { reason = "bindings missing"; return false; }
            if (!instance || instance.Resolution != EnemyInstance.ResolutionState.Alive)
            {
                reason = "boss instance is not alive";
                return false;
            }
            if (!cinematic) { reason = "TF04BossEntranceCinematic missing"; return false; }
            if (AfterThunderBindings.ResolveVersion(instance.SpawnPoint, out var resolved) !=
                AfterThunderBindings.VersionChoice.AfterThunder || resolved != bindings)
            {
                reason = "scene version no longer resolves to this AfterThunder binding";
                objectId = ObjectId(bindings.middleEntrance);
                return false;
            }
            string bindingReason = bindings.Validate();
            if (bindingReason.Length > 0)
            {
                reason = bindingReason;
                objectId = ObjectId(bindings.middleEntrance);
                return false;
            }
            PlayableDirector director = bindings.director;
            if (Math.Abs(director.duration - AfterThunderTimeline.Length) > .01)
            {
                reason = FormattableString.Invariant($"timeline duration {director.duration:F3} != {AfterThunderTimeline.Length:F3}");
                return false;
            }
            if (!AfterThunderControl.TryResolveView(out Camera eye, out _, out string viewReason) ||
                !eye || !eye.transform.parent)
            {
                reason = viewReason.Length > 0 ? viewReason : "active view or its parent is unavailable";
                objectId = ObjectId(bindings.playerEye);
                return false;
            }
            AudioListener listener = eye.GetComponent<AudioListener>();
            if (!listener || !listener.enabled)
            {
                reason = "active view audio listener unavailable";
                objectId = eye.name;
                return false;
            }
            bool hasInput = false;
            foreach (PlayerInput input in FindObjectsByType<PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (input && input.gameObject.scene.IsValid()) { hasInput = true; break; }
            if (!hasInput)
            {
                reason = "player input unavailable";
                objectId = ObjectId(bindings.playerEye);
                return false;
            }
            if (!HasHitFace(bindings.wallFarAnchor, bindings.wallFarHit))
            {
                reason = "far wall hit face unavailable";
                objectId = ObjectId(bindings.wallFarSource);
                return false;
            }
            if (!HasHitFace(bindings.wallNearAnchor, bindings.wallNearHit))
            {
                reason = "near wall hit face unavailable";
                objectId = ObjectId(bindings.wallNearSource);
                return false;
            }
            if (!follower || !follower.IsInitialized || follower.IsFlying)
            {
                reason = "middle route follower not initialized";
                objectId = ObjectId(bindings.middleEntrance);
                return false;
            }
            if (follower.Waypoints.Count == 0 ||
                Vector3.Distance(follower.Waypoints[0], bindings.middleSpawnAnchor.position) > .05f)
            {
                reason = "middle route does not start at the middle anchor";
                objectId = ObjectId(bindings.middleRouteStart);
                return false;
            }
            if (follower.RemainingPathDistance + .0001f < HandoffMileage)
            {
                reason = FormattableString.Invariant($"middle route provides {follower.RemainingPathDistance:F3} m, need {HandoffMileage:F2} m");
                objectId = ObjectId(bindings.middleRouteStart);
                return false;
            }
            walker = GetComponent<TF04FoundryBossMovement>();
            if (!walker || !walker.isActiveAndEnabled)
            {
                reason = "TF-04 foot/leg rig unavailable";
                return false;
            }
            lance = GetComponent<TF04LanceEffects>();
            if (!lance || !lance.isActiveAndEnabled)
            {
                reason = "TF-04 charge mount unavailable";
                return false;
            }
            station = FindDeep(transform, "RemoteStation_Yaw");
            if (!station) station = bindings.station;
            if (!station)
            {
                reason = "TF-04 remote station mount unavailable";
                return false;
            }
            return true;
        }

        static bool HasHitFace(Transform wall, Transform hit)
        {
            if (!wall || !hit) return false;
            if (!wall.TryGetComponent(out MeshRenderer renderer) ||
                !renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return false;
            Bounds bounds = renderer.bounds;
            Vector3 point = hit.position;
            if (point.x < bounds.min.x - .05f || point.x > bounds.max.x + .05f ||
                point.y < bounds.min.y - .05f || point.y > bounds.max.y + .05f ||
                point.z < bounds.min.z - .05f || point.z > bounds.max.z + .05f) return false;
            return Vector3.Angle(hit.forward, -wall.forward) <= 1f;
        }

        static Transform FindDeep(Transform root, string label)
        {
            if (!root) return null;
            foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                if (item.name == label) return item;
            return null;
        }

        static string ObjectId(Transform item)
        {
            if (!item) return "missing";
            MapForgeObjectProperties properties = item.GetComponentInParent<MapForgeObjectProperties>();
            return properties && !string.IsNullOrEmpty(properties.objectId) ? properties.objectId : item.name;
        }
    }
}
