using System;
using System.Collections.Generic;
using System.Reflection;
using KINEMATION.FPSAnimationPack.Scripts.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlphaStriker.Cinematics
{
    /// <summary>
    /// Step 05 (P2): runtime ownership of the player's view, input, HUD, audio focus and
    /// lightning scheduling while After Thunder plays on a real boss. Everything acquired here is
    /// released by <see cref="Restore"/>; the sequence/view restore camera and post-processing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AfterThunderControl : MonoBehaviour
    {
        public enum ViewSource { Unknown, KinematicPlayer, LegacyPlayer, Drone, Generic }

        struct InputState { public PlayerInput input; public bool enabled; }
        struct CanvasState { public Canvas canvas; public bool enabled; }
        struct ListenerState { public AudioListener listener; public bool enabled; }

        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly FieldInfo FpsLookInput = typeof(FPSPlayer).GetField("_lookInput", Hidden);
        static readonly FieldInfo FpsMoveInput = typeof(FPSPlayer).GetField("_moveInput", Hidden);
        static readonly FieldInfo FpsSprinting = typeof(FPSPlayer).GetField("_bSprinting", Hidden);
        static readonly FieldInfo FpsTacSprinting = typeof(FPSPlayer).GetField("_bTacSprinting", Hidden);
        static readonly FieldInfo FpsAiming = typeof(FPSPlayer).GetField("_isAiming", Hidden);
        static readonly FieldInfo FpsRecoil = typeof(FPSPlayer).GetField("_recoilAnimation", Hidden);
        static readonly FieldInfo LegacyPitch = typeof(FirstPersonController).GetField("pitch", Hidden);
        static readonly FieldInfo LegacyPivot = typeof(FirstPersonController).GetField("cameraPivot", Hidden);
        static readonly FieldInfo LegacySensitivity = typeof(FirstPersonController).GetField("mouseSensitivity", Hidden);
        static readonly FieldInfo LegacyMaxLook = typeof(FirstPersonController).GetField("maximumLookAngle", Hidden);
        static readonly FieldInfo DroneSensitivity = typeof(DroneCameraController).GetField("mouseSensitivity", Hidden);

        readonly List<InputState> inputs = new();
        readonly List<CanvasState> canvases = new();
        readonly HashSet<Canvas> canvasSet = new();
        readonly List<ListenerState> listeners = new();
        Canvas keptCanvas;

        AfterThunderView view;
        Camera eye;
        ViewSource source;
        FPSPlayer fpsPlayer;
        Transform fpsRoot;
        FirstPersonController legacy;
        float legacyPitch;
        DroneCameraController droneCamera;
        FacilityLightning lightning;
        bool suspendedLightning;
        bool active;
        bool paused;
        float pitch;
        float sensitivity;
        string ownerName = "unknown";
        bool savedAudioPause;
        float savedVolume;
        CursorLockMode savedCursorLock;
        bool savedCursorVisible;
        bool savedEyeEnabled;
        float savedEyeFov;

        public bool IsActive => active;
        public ViewSource Source => source;
        public Camera Eye => eye;
        public string OwnerName => ownerName;
        public float Sensitivity => sensitivity;
        public bool IsPaused => paused;
        public int HiddenCanvasCount => canvases.Count;
        public int CapturedInputCount => inputs.Count;
        public int CapturedListenerCount => listeners.Count;
        public float Pitch => pitch;

        /// <summary>
        /// Resolves the view that is actually driving the screen: an active drone view first, then
        /// the package player, then the legacy player, then any active gameplay camera. An invalid
        /// drone source is returned to the valid player view before falling back.
        /// </summary>
        public static bool TryResolveView(out Camera resolved, out ViewSource kind, out string reason)
        {
            resolved = null;
            kind = ViewSource.Unknown;
            reason = string.Empty;
#if ENABLE_DRONE_CODE
            DroneControlSession session = DroneControlSession.ActiveSession;
            if (session != null && session.IsDroneControlled)
            {
                Camera droneView = session.ControlCamera;
                if (droneView && droneView.isActiveAndEnabled && droneView.transform.parent)
                {
                    resolved = droneView;
                    kind = ViewSource.Drone;
                    return true;
                }
                // A drone view whose camera was lost returns to the real player view first.
                session.Exit();
                Camera playerFallback = FindPlayerCamera(out ViewSource playerKind);
                if (playerFallback)
                {
                    resolved = playerFallback;
                    kind = playerKind;
                    return true;
                }
            }
#endif
            Camera playerCamera = FindPlayerCamera(out kind);
            if (playerCamera)
            {
                resolved = playerCamera;
                return true;
            }
            Camera main = Camera.main;
            if (main && main.isActiveAndEnabled && main.transform.parent)
            {
                resolved = main;
                kind = ViewSource.Generic;
                return true;
            }
            reason = "active view or its parent is unavailable";
            return false;
        }

        static Camera FindPlayerCamera(out ViewSource kind)
        {
            kind = ViewSource.Unknown;
            FPSPlayer player = FindAnyObjectByType<FPSPlayer>();
            if (player && player.isActiveAndEnabled)
            {
                Transform root = player.transform.root;
                foreach (Camera candidate in root.GetComponentsInChildren<Camera>(true))
                {
                    if (!candidate || !candidate.isActiveAndEnabled) continue;
                    kind = ViewSource.KinematicPlayer;
                    return candidate;
                }
            }
            FirstPersonController firstPerson = FindAnyObjectByType<FirstPersonController>();
            if (firstPerson && firstPerson.isActiveAndEnabled)
            {
                Camera candidate = firstPerson.GetComponentInChildren<Camera>(true);
                if (candidate && candidate.isActiveAndEnabled)
                {
                    kind = ViewSource.LegacyPlayer;
                    return candidate;
                }
            }
            return null;
        }

        /// <summary>Takes ownership of input, listeners, cursor, HUD, lightning and audio pause.</summary>
        public void Initialize(AfterThunderView cameraView, Camera activeEye, ViewSource viewSource)
        {
            if (!cameraView || !activeEye) throw new ArgumentException("Runtime view or camera missing.");
            view = cameraView;
            eye = activeEye;
            source = viewSource;

            // Snapshot the gameplay cursor after the build menu has returned ownership.
            TrapSelectionMenu.CloseForCinematic();
            savedAudioPause = AudioListener.pause;
            savedVolume = AudioListener.volume;
            savedCursorLock = Cursor.lockState;
            savedCursorVisible = Cursor.visible;
            savedEyeEnabled = eye.enabled;
            savedEyeFov = eye.fieldOfView;

            fpsPlayer = FindAnyObjectByType<FPSPlayer>();
            if (fpsPlayer)
            {
                fpsRoot = fpsPlayer.transform.root;
                if (FpsLookInput != null && FpsLookInput.GetValue(fpsPlayer) is Vector2 look) pitch = look.y;
            }
            switch (source)
            {
                case ViewSource.KinematicPlayer:
                    ownerName = fpsPlayer ? fpsPlayer.name + "@" + fpsRoot.name : "missing";
                    sensitivity = fpsPlayer && fpsPlayer.playerSettings ? fpsPlayer.playerSettings.sensitivity : 1f;
                    break;
                case ViewSource.LegacyPlayer:
                    legacy = FindAnyObjectByType<FirstPersonController>();
                    ownerName = legacy ? legacy.name : "missing";
                    sensitivity = LegacySensitivity != null && legacy ? (float)LegacySensitivity.GetValue(legacy) : .12f;
                    if (legacy && LegacyPitch != null) legacyPitch = (float)LegacyPitch.GetValue(legacy);
                    break;
                case ViewSource.Drone:
#if ENABLE_DRONE_CODE
                    ownerName = DroneControlSession.ActiveSession ? DroneControlSession.ActiveSession.name : "drone";
#endif
                    droneCamera = eye.GetComponentInParent<DroneCameraController>();
                    sensitivity = DroneSensitivity != null && droneCamera ? (float)DroneSensitivity.GetValue(droneCamera) : .12f;
                    break;
                default:
                    ownerName = eye.name;
                    sensitivity = .12f;
                    break;
            }

            active = true;
            CaptureListeners();
            CaptureInputs();
            SuppressGameplayInput();
            SuspendLightning();
            HideGameplayCanvases();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            paused = false;
            AudioListener.pause = savedAudioPause;
        }

        internal void KeepCanvas(Canvas canvas) => keptCanvas = canvas;

        void CaptureListeners()
        {
            AudioListener eyeListener = eye.GetComponent<AudioListener>();
            foreach (AudioListener item in FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!item || !item.gameObject.scene.IsValid()) continue;
                bool keep = item == eyeListener;
                listeners.Add(new ListenerState { listener = item, enabled = item.enabled });
                if (item.enabled != keep) item.enabled = keep;
            }
        }

        void CaptureInputs()
        {
            foreach (PlayerInput item in FindObjectsByType<PlayerInput>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!item || !item.gameObject.scene.IsValid()) continue;
                inputs.Add(new InputState { input = item, enabled = item.enabled });
                if (item.enabled) item.enabled = false;
            }
        }

        void SuppressGameplayInput()
        {
            if (!fpsPlayer) return;
            PlayerSprintAimBridge bridge = fpsPlayer.GetComponentInParent<PlayerSprintAimBridge>();
            if (bridge) bridge.CancelAim(true);
            if (FpsMoveInput != null) FpsMoveInput.SetValue(fpsPlayer, Vector2.zero);
            if (FpsSprinting != null) FpsSprinting.SetValue(fpsPlayer, false);
            if (FpsTacSprinting != null) FpsTacSprinting.SetValue(fpsPlayer, false);
            if (FpsAiming != null) FpsAiming.SetValue(fpsPlayer, false);
            if (FpsRecoil != null && FpsRecoil.GetValue(fpsPlayer) is object recoil && recoil != null)
            {
                FieldInfo aiming = recoil.GetType().GetField("isAiming", Hidden);
                if (aiming != null) aiming.SetValue(recoil, false);
            }
            if (FpsLookInput != null) FpsLookInput.SetValue(fpsPlayer, new Vector2(0f, pitch));
            try
            {
                var weapon = fpsPlayer.GetActiveWeapon();
                if (weapon) weapon.OnFireReleased();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        void SuspendLightning()
        {
            lightning = FindAnyObjectByType<FacilityLightning>();
            if (!lightning || !lightning.isActiveAndEnabled) return;
            lightning.SuspendForCinematic();
            suspendedLightning = true;
        }

        /// <summary>Called every frame while the performance owns the boss.</summary>
        public void Tick()
        {
            if (!active) return;
            bool nowPaused = GameStartMenu.CursorOwned || GameStartMenu.BlocksPlayerCursor || Time.timeScale <= 0f;
            if (nowPaused != paused)
            {
                paused = nowPaused;
                Debug.Log($"AFTER_THUNDER_PAUSE paused={paused} timeScale={Time.timeScale:F2} phase={BossEntranceCinematicState.Phase} audioPaused={savedAudioPause || paused}");
            }
            AudioListener.pause = savedAudioPause || paused;
            HideGameplayCanvases();
            if (paused) return;

            bool looking = BossEntranceCinematicState.AllowsLook && Cursor.lockState == CursorLockMode.Locked;
            Vector2 delta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            if (source == ViewSource.KinematicPlayer && fpsPlayer)
            {
                if (looking) ApplyKinematicLook(delta);
                // FPSPlayer treats _lookInput.x as a per-frame yaw delta; never leave a stale delta.
                if (FpsLookInput != null) FpsLookInput.SetValue(fpsPlayer, new Vector2(0f, pitch));
            }
            else if (fpsPlayer && FpsLookInput != null)
            {
                FpsLookInput.SetValue(fpsPlayer, new Vector2(0f, pitch));
            }

            if (looking)
            {
                if (source == ViewSource.LegacyPlayer && legacy) ApplyLegacyLook(delta);
                else if (source == ViewSource.Drone && droneCamera) droneCamera.ApplyCinematicLook(delta);
                else if (source == ViewSource.Generic && view) view.Look(delta * sensitivity);
            }
            if (Cursor.lockState != CursorLockMode.Locked || Cursor.visible)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        void ApplyKinematicLook(Vector2 delta)
        {
            if (delta == Vector2.zero) return;
            Vector2 look = delta * sensitivity;
            pitch = Mathf.Clamp(pitch - look.y, -90f, 90f);
            if (fpsRoot) fpsRoot.rotation *= Quaternion.Euler(0f, look.x, 0f);
            if (fpsPlayer) fpsPlayer.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        void ApplyLegacyLook(Vector2 delta)
        {
            if (delta == Vector2.zero) return;
            Vector2 look = delta * sensitivity;
            float max = LegacyMaxLook != null ? (float)LegacyMaxLook.GetValue(legacy) : 85f;
            legacyPitch = Mathf.Clamp(legacyPitch - look.y, -max, max);
            if (LegacyPitch != null) LegacyPitch.SetValue(legacy, legacyPitch);
            legacy.transform.Rotate(Vector3.up, look.x, Space.Self);
            Transform pivot = LegacyPivot != null ? LegacyPivot.GetValue(legacy) as Transform : null;
            if (pivot) pivot.localRotation = Quaternion.Euler(legacyPitch, 0f, 0f);
        }

        void HideGameplayCanvases()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!canvas || canvas == keptCanvas || IsPauseCanvas(canvas)) continue;
                if (canvasSet.Contains(canvas))
                {
                    if (canvas.enabled) canvas.enabled = false;
                    continue;
                }
                if (!canvas.enabled) continue;
                canvasSet.Add(canvas);
                canvases.Add(new CanvasState { canvas = canvas, enabled = true });
                canvas.enabled = false;
            }
        }

        static bool IsPauseCanvas(Canvas canvas)
        {
            if (canvas.GetComponentInParent<GameStartMenuView>(true) != null) return true;
            if (canvas.GetComponentInParent<GameStartMenu>(true) != null) return true;
            return canvas.name.StartsWith("GameStartMenu", StringComparison.Ordinal);
        }

        /// <summary>Releases everything acquired by <see cref="Initialize"/>. Safe to call twice.</summary>
        public void Restore()
        {
            if (!active) return;
            active = false;
            Exception first = null;
            void Step(Action action)
            {
                try { action(); }
                catch (Exception exception)
                {
                    if (first == null) first = exception;
                    Debug.LogException(exception, this);
                }
            }
            Step(() => AudioListener.pause = savedAudioPause);
            Step(() => { Cursor.lockState = savedCursorLock; Cursor.visible = savedCursorVisible; });
            Step(() =>
            {
                if (fpsPlayer && FpsLookInput != null) FpsLookInput.SetValue(fpsPlayer, new Vector2(0f, pitch));
            });
            Step(() =>
            {
                foreach (ListenerState state in listeners)
                    if (state.listener) state.listener.enabled = state.enabled;
                listeners.Clear();
            });
            Step(() =>
            {
                foreach (InputState state in inputs)
                    if (state.input) state.input.enabled = state.enabled;
                inputs.Clear();
            });
            Step(() =>
            {
                foreach (CanvasState state in canvases)
                    if (state.canvas) state.canvas.enabled = state.enabled;
                canvases.Clear();
                canvasSet.Clear();
            });
            Step(() =>
            {
                if (suspendedLightning && lightning) lightning.ResumeAfterCinematic();
                suspendedLightning = false;
            });
            Step(() =>
            {
                if (eye)
                {
                    eye.enabled = savedEyeEnabled;
                    eye.fieldOfView = savedEyeFov;
                }
            });
            Step(() => { if (Math.Abs(AudioListener.volume - savedVolume) > .0001f) AudioListener.volume = savedVolume; });
            if (first != null) Debug.LogWarning("AFTER_THUNDER_CONTROL_RESTORE_PARTIAL " + first.Message, this);
        }

        void OnDisable()
        {
            if (active) Restore();
        }
    }
}
