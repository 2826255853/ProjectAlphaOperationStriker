using System;
using UnityEngine;
using UnityEngine.Playables;

namespace AlphaStriker.Cinematics
{
    /// <summary>
    /// Step 04 (P2): hands a real spawned TF-04 to the After Thunder performance. Attached by
    /// <see cref="EnemySpawnPoint"/> for the configured middle entrance before the enemy is
    /// initialized, so protection and hidden appearance are in place before Spawned is raised.
    /// Preflight runs after the path follower is bound; any missing key item logs the reason and
    /// releases everything so <see cref="TF04BossEntranceCinematic"/> falls back to the old entrance.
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
        Guid runId;
        bool armed, started, finished, stopRaised;
        bool ownedView, ownedPlayer;
        bool previousCinematicState;

        public bool IsArmed => armed;
        public bool IsPlaying => started;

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

            Camera eye = ResolveActiveCamera();
            if (!eye || !eye.transform.parent) return Disarm("active view or its parent is unavailable");
            Transform root = eye.transform.parent;
            view = root.GetComponent<AfterThunderView>();
            if (!view)
            {
                view = root.gameObject.AddComponent<AfterThunderView>();
                ownedView = true;
            }
            view.eye = eye;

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
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return Disarm("player configuration failed: " + exception.Message);
            }

            previousCinematicState = BossEntranceCinematicState.IsPlaying;
            BossEntranceCinematicState.IsPlaying = true;
            smoke = GetComponent<TF04SmokeGrenadeEffects>();
            if (smoke) smoke.SuspendAutomaticLaunch();
            started = true;
            director.stopped += OnDirectorStopped;
            director.time = 0;
            director.Play();
            Debug.Log($"AFTER_THUNDER_PLAYBACK_START run={runId} boss={instance.name} bossId={ObjectId(transform)} station={station.name} view={eye.name} duration={director.duration:F3}");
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
            if (!bindings || !bindings.director)
            {
                FinishTake("director destroyed");
                return;
            }
            PlayableDirector director = bindings.director;
            // A manual pause keeps time and state Paused without raising stopped; only an actual
            // stop, a disabled director or a director that reached its end ends the performance.
            // PlayState has no Stopped member in this Unity version: a natural end raises stopped
            // and rewinds time to zero, while a manual pause keeps the current time.
            bool ended = stopRaised || !director.enabled || !director.gameObject.activeInHierarchy ||
                         (director.state == PlayState.Paused && director.time <= .0001);
            if (!ended) return;
            Debug.Log($"AFTER_THUNDER_DIRECTOR_STATE state={director.state} time={director.time:F3} " +
                      $"enabled={director.enabled} active={director.gameObject.activeInHierarchy} " +
                      $"graph={director.playableGraph.IsValid()} timeScale={Time.timeScale} frame={Time.frameCount}");
            FinishTake("director stopped");
        }

        void OnEvent(string id) => Debug.Log($"AFTER_THUNDER_EVENT id={id}");

        void FinishTake(string reason)
        {
            if (!started || finished) return;
            finished = true;
            started = false;
            armed = false;
            if (follower) follower.EndCinematic();
            if (health) health.SetProtected(false);
            if (smoke) smoke.ResumeAutomaticLaunch();
            BossEntranceCinematicState.IsPlaying = previousCinematicState;
            if (player)
            {
                player.ResetTake();
                if (ownedPlayer) Destroy(player);
            }
            if (view)
            {
                view.Unbind();
                if (ownedView) Destroy(view);
            }
            if (bindings) bindings.ReleaseClaim(instance);
            if (bindings && bindings.director) bindings.director.stopped -= OnDirectorStopped;
            player = null;
            view = null;
            Debug.Log($"AFTER_THUNDER_PLAYBACK_END reason={reason} run={runId} boss={(instance ? instance.name : "destroyed")} remainingRoute={(follower ? follower.RemainingPathDistance : -1f):F3} protected={(health ? health.IsProtected : false)} speed={(follower ? follower.MoveSpeed : -1f):F3}");
        }

        bool Disarm(string reason, string objectId = null)
        {
            if (armed && bindings) bindings.ReleaseClaim(instance);
            armed = false;
            if (follower && follower.IsCinematicActive) follower.EndCinematic();
            if (health) health.SetProtected(false);
            if (cinematic) cinematic.SetVisualVisible(true);
            Debug.Log($"AFTER_THUNDER_PLAYBACK_FALLBACK reason={reason} object={objectId ?? ObjectId(transform)} boss={(instance ? instance.name : "missing")} run={runId}");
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
        /// (M1-M6) and missing voice lines are not checked here.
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
            Camera eye = ResolveActiveCamera();
            if (!eye || !eye.transform.parent)
            {
                reason = "active view or its parent is unavailable";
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

        static Camera ResolveActiveCamera()
        {
            Camera main = Camera.main;
            if (main && main.isActiveAndEnabled) return main;
            foreach (Camera candidate in FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (candidate && candidate.isActiveAndEnabled && candidate.targetTexture == null) return candidate;
            return null;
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
