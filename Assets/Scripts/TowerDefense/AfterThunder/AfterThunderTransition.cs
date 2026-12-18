using System;
using UnityEngine;
using UnityEngine.UI;

namespace AlphaStriker.Cinematics
{
    // Owned by GameFlowManager for one WaveManager preparation and one economy run.
    internal sealed class AfterThunderTransition : IDisposable
    {
        const float FadeSeconds = .6f;
        const float BlackTimeout = 3f;
        static readonly string[] AudioCues =
        {
            "Support", "SecondWave", "Wind", "Incoming", "Chain", "Tread", "Armour", "Clinker",
            "Idle", "Slew", "Ring", "Undertone", "Thunder", "Blast"
        };

        enum Stage { Preparing, FadingOut, Black, FadingIn, Revealed, Completed, Cancelled }

        readonly AfterThunderBindings bindings;
        readonly EconomyManager economy;
        readonly Guid runId;
        readonly WaveManager waves;
        Stage stage;
        int nextCue, blackFrame;
        float elapsed;
        double blackLastTick;
        bool spawned, ownsGate;
        bool timedOut;
        Canvas overlay;
        Image shade;
        EnemyInstance spawnedBoss;
        EnemyInstance heldBoss;
        AfterThunderPlayback preparedPlayback;
        internal AfterThunderView View { get; private set; }
        internal AfterThunderControl Control { get; private set; }
        internal bool OwnsView { get; private set; }
        internal bool IsWaiting => stage is Stage.FadingOut or Stage.Black or Stage.FadingIn;
        internal bool IsRevealed => stage == Stage.Revealed;
        internal bool IsCancelled => stage == Stage.Cancelled;
        internal bool CanPrepare => stage == Stage.Black;
        internal bool IsPaused => Control && Control.IsPaused;

        internal AfterThunderTransition(AfterThunderBindings bindings, WaveManager waves, EconomyManager economy)
        {
            this.bindings = bindings;
            this.waves = waves;
            this.economy = economy;
            runId = economy.RunId;
            economy.RunStarted += RunStarted;
        }

        internal bool Matches(EnemyInstance enemy) => spawned && stage != Stage.Completed && enemy && enemy.RunId == runId &&
            bindings && bindings.AppliesTo(enemy.SpawnPoint);

        internal void WarmNextCue()
        {
            if (stage != Stage.Preparing || !bindings || !bindings.definition || nextCue == AudioCues.Length) return;
            AudioClip clip = bindings.definition.FindAudio(AudioCues[nextCue++]);
            if (clip && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }

        internal bool Begin(GameObject owner)
        {
            if (stage != Stage.Preparing || BossEntranceCinematicState.IsPlaying ||
                !AfterThunderControl.TryResolveView(out Camera eye, out var source, out _)) return false;
            try
            {
                Transform root = eye.transform.parent;
                View = root.GetComponent<AfterThunderView>();
                OwnsView = !View;
                if (OwnsView) View = root.gameObject.AddComponent<AfterThunderView>();
                View.PrepareRuntime(eye);
                Control = owner.AddComponent<AfterThunderControl>();
                Control.Initialize(View, eye, source);
                BossEntranceCinematicState.BeginExclusive();
                ownsGate = true;
                MakeOverlay(owner.transform);
                Enter(Stage.FadingOut);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, owner);
                Dispose();
                return false;
            }
        }

        internal void Tick()
        {
            if (!IsWaiting) return;
            if (!economy || economy.RunId != runId || !waves || !Control || !Control.Eye)
            {
                bool shouldSpawn = !spawned && waves && economy && economy.RunId == runId;
                Dispose();
                if (shouldSpawn) waves.StartBossBattle();
                return;
            }
            Control.Tick();
            double now = Time.realtimeSinceStartupAsDouble;
            float delta = stage == Stage.Black ? (float)(now - blackLastTick) : Time.unscaledDeltaTime;
            if (stage == Stage.Black) blackLastTick = now;
            if (Control.IsPaused) return;
            elapsed += delta;
            switch (stage)
            {
                case Stage.FadingOut:
                    SetShade(elapsed / FadeSeconds);
                    if (elapsed < FadeSeconds) return;
                    blackFrame = Time.frameCount;
                    Enter(Stage.Black);
                    break;
                case Stage.Black:
                    if (Time.frameCount == blackFrame) return;
                    if (!spawned)
                    {
                        spawned = true;
                        waves.StartBossBattle();
                        if (waves.Bosses.Count == 1) spawnedBoss = waves.Bosses[0];
                    }
                    if (elapsed >= BlackTimeout)
                    {
                        timedOut = true;
                        if (spawnedBoss)
                        {
                            if (spawnedBoss.TryGetComponent(out AfterThunderPlayback playback))
                                playback.CancelPrepared("black preparation timed out");
                            HoldLegacy(spawnedBoss);
                        }
                        Enter(Stage.FadingIn);
                    }
                    break;
                case Stage.FadingIn:
                    SetShade(1f - elapsed / FadeSeconds);
                    if (elapsed < FadeSeconds) return;
                    RemoveOverlay();
                    ReleaseHeldBoss();
                    if (!preparedPlayback) ReleaseControl();
                    Enter(Stage.Revealed);
                    break;
            }
        }

        internal bool Reveal(AfterThunderPlayback playback)
        {
            if (stage != Stage.Black) return false;
            double pending = Control.IsPaused ? 0 : Time.realtimeSinceStartupAsDouble - blackLastTick;
            if (elapsed + pending >= BlackTimeout)
            {
                timedOut = true;
                Enter(Stage.FadingIn);
                return false;
            }
            preparedPlayback = playback;
            Enter(Stage.FadingIn);
            return true;
        }

        internal void HoldLegacy(EnemyInstance boss)
        {
            if (heldBoss == boss) return;
            heldBoss = boss;
            if (boss.TryGetComponent(out EnemyHealth health)) health.SetProtected(true);
            if (boss.TryGetComponent(out TF04SmokeGrenadeEffects smoke)) smoke.SuspendAutomaticLaunch();
            if (boss.PathFollower) boss.PathFollower.BeginCinematic();
            if (boss.TryGetComponent(out TF04BossEntranceCinematic entrance)) entrance.SetVisualVisible(false);
        }

        internal void TransferControl()
        {
            ownsGate = false;
            Control = null;
            View = null;
            OwnsView = false;
            preparedPlayback = null;
            economy.RunStarted -= RunStarted;
            Enter(Stage.Completed);
        }

        internal void CompleteLegacy()
        {
            if (stage != Stage.Revealed) return;
            ReleaseControl();
            if (economy) economy.RunStarted -= RunStarted;
            string reason = timedOut ? "black preparation timed out" : bindings ? bindings.Validate() : "bindings missing";
            Debug.Log($"AFTER_THUNDER_TRANSITION_LEGACY run={runId} reason={reason}");
            Enter(Stage.Completed);
        }

        void MakeOverlay(Transform parent)
        {
            overlay = new GameObject("After Thunder fade", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
            overlay.transform.SetParent(parent, false);
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.sortingOrder = 499; // GameStartMenuView uses 500.
            var panel = new GameObject("Black", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(overlay.transform, false);
            shade = panel.GetComponent<Image>();
            shade.rectTransform.anchorMax = Vector2.one;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.raycastTarget = false;
            Control.KeepCanvas(overlay);
            SetShade(0);
        }

        void SetShade(float alpha) => shade.color = new Color(0, 0, 0, Mathf.Clamp01(alpha));

        void Enter(Stage next)
        {
            Debug.Log($"AFTER_THUNDER_TRANSITION run={runId} {stage}->{next} seconds={elapsed:F3} frame={Time.frameCount}");
            stage = next;
            elapsed = 0;
            if (next == Stage.Black) blackLastTick = Time.realtimeSinceStartupAsDouble;
        }

        void RemoveOverlay()
        {
            if (!overlay) return;
            overlay.enabled = false;
            UnityEngine.Object.Destroy(overlay.gameObject);
            overlay = null;
        }

        void ReleaseHeldBoss()
        {
            if (!heldBoss) return;
            if (heldBoss.PathFollower && heldBoss.PathFollower.IsCinematicActive) heldBoss.PathFollower.EndCinematic();
            if (heldBoss.TryGetComponent(out EnemyHealth health)) health.SetProtected(false);
            if (heldBoss.TryGetComponent(out TF04SmokeGrenadeEffects smoke)) smoke.ResumeAutomaticLaunch();
            if (heldBoss.TryGetComponent(out TF04BossEntranceCinematic entrance)) entrance.SetVisualVisible(true);
            heldBoss = null;
        }

        void RunStarted(Guid id) { if (id != runId) Dispose(); }

        void ReleaseControl()
        {
            try { if (View) View.Unbind(); }
            catch (Exception exception) { Debug.LogException(exception); }
            finally
            {
                if (View && OwnsView) UnityEngine.Object.Destroy(View);
                if (Control)
                {
                    Control.Restore();
                    UnityEngine.Object.Destroy(Control);
                }
                Control = null;
                View = null;
                OwnsView = false;
                if (ownsGate) BossEntranceCinematicState.End();
                ownsGate = false;
            }
        }

        public void Dispose()
        {
            if (stage is Stage.Cancelled or Stage.Completed) return;
            Enter(Stage.Cancelled);
            if (economy) economy.RunStarted -= RunStarted;
            RemoveOverlay();
            try
            {
                ReleaseHeldBoss();
                if (spawnedBoss && spawnedBoss.TryGetComponent(out AfterThunderPlayback playback))
                    playback.CancelPrepared("transition cancelled");
                preparedPlayback = null;
            }
            finally { ReleaseControl(); }
        }
    }
}
