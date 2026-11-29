using UnityEngine;
using UnityEngine.InputSystem;
using KINEMATION.FPSAnimationPack.Scripts.Player;
using KINEMATION.FPSAnimationPack.Scripts.Weapon;

/// <summary>
/// Owns projection-gun mouse input and display state while
/// TrapPlacementController owns placement state, hover resolution, preview
/// rendering, and purchases.
/// </summary>
[DisallowMultipleComponent]
public sealed class TrapPlacementProjectionGunController : MonoBehaviour
{
    [SerializeField] private TrapPlacementController placement;
    [Tooltip("Optional first-person projection-gun placeholder or final prefab. It is never used as a replacement for the normal weapon.")]
    [SerializeField] private GameObject projectionGunPrefab;
    [Tooltip("Optional mount. When empty, the main camera is used while the projection gun is shown.")]
    [SerializeField] private Transform projectionGunAnchor;

    private GameObject projectionGunInstance;
    private Renderer[] hiddenWeaponRenderers;
    private bool[] previousRendererStates;
    private bool weaponVisualsSuppressed;
    private bool missingPrefabWarningIssued;
    private bool subscribed;
    private bool droneControlSubscribed;
    private Keyboard previousSlotKeyboard;
    private bool previousDigit4Pressed;
    private bool previousDigit5Pressed;
    private bool previousDigit6Pressed;
    private bool previousDigit7Pressed;
    private bool previousDigit8Pressed;
    private bool previousDigit1Pressed;
    private bool previousDigit2Pressed;
    private bool previousDigit3Pressed;
    private Mouse previousInputMouse;
    private bool previousLeftMousePressed;
    private bool previousRightMousePressed;
    private float equipProgress;
    private Vector3 restingPosition;
    private Quaternion restingRotation;

    private void LateUpdate()
    {
        if (projectionGunInstance == null || !projectionGunInstance.activeSelf) return;
        if (Time.timeScale <= 0f || TrapSelectionMenu.CursorOwned || GameStartMenu.CursorOwned) return;

        equipProgress = Mathf.MoveTowards(equipProgress, 1f, Time.deltaTime / 0.22f);
        float lowered = 1f - Mathf.SmoothStep(0f, 1f, equipProgress);
        projectionGunInstance.transform.SetLocalPositionAndRotation(
            restingPosition + new Vector3(0f, -0.12f, -0.04f) * lowered,
            restingRotation * Quaternion.Euler(12f * lowered, 0f, 0f));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureRuntimeController()
    {
        if (FindAnyObjectByType<TrapPlacementProjectionGunController>() != null) return;
        GameObject host = new GameObject("Trap Placement Projection Gun Controller");
        DontDestroyOnLoad(host);
        host.AddComponent<TrapPlacementProjectionGunController>();
    }

    private void Awake()
    {
        TryBindPlacement();
    }

    private void OnEnable()
    {
        TryBindPlacement();
#if ENABLE_DRONE_CODE
        if (!droneControlSubscribed)
        {
            DroneControlSession.ControlModeChanged += OnDroneControlModeChanged;
            droneControlSubscribed = true;
        }
        if (DroneControlSession.ActiveSession != null && DroneControlSession.ActiveSession.IsDroneControlled)
            OnDroneControlModeChanged(DroneControlSession.ActiveSession);
#endif
    }

    private void Update()
    {
        TryBindPlacement();
        if (placement == null) return;
        bool slotPressed = TryGetTrapSlotPressed(out int slot);
        if (TrapSelectionMenu.CursorOwned || GameStartMenu.CursorOwned) return;

        if (WasEscapePressed() && placement.PlacementMode)
        {
            placement.ExitPlacementMode();
            return;
        }

        // While placing traps, reserve the three weapon-category keys and wheel
        // for returning to the player's normal weapon. Exiting restores its
        // visuals and re-enables the weapon input actions.
        if (placement.PlacementMode && WasNormalWeaponSwitchRequested())
        {
            placement.ExitPlacementMode();
            return;
        }

        if (slotPressed)
        {
            placement.SelectTrapSlot(slot);
            if (!placement.PlacementMode) placement.EnterPlacementMode();
            return;
        }

        if (!placement.IsProjectionGunInputActive) return;

        if (WasMouseButtonPressed(1)) placement.OnProjectionGunSecondaryAction();
        if (WasMouseButtonPressed(0)) placement.OnProjectionGunPrimaryAction();
        if (IsMouseButtonHeld(0)) placement.OnProjectionGunPrimaryHeld();
        if (WasMouseButtonReleased(0)) placement.OnProjectionGunPrimaryReleased();
    }

    private void TryBindPlacement()
    {
        if (placement == null) placement = FindAnyObjectByType<TrapPlacementController>();
        if (placement == null || subscribed) return;

        placement.PlacementModeChanged += OnPlacementModeChanged;
        subscribed = true;
        OnPlacementModeChanged(placement.PlacementMode);
    }

    private void OnPlacementModeChanged(bool enabled)
    {
        if (!enabled)
        {
            HideProjectionGunAndRestoreWeapon();
            return;
        }

        if (IsDroneModeActive())
        {
            HideProjectionGunAndRestoreWeapon();
            return;
        }

        if (projectionGunPrefab == null)
            projectionGunPrefab = Resources.Load<GameObject>("TrapPlacementProjectionGun");

        ShowResolvedProjectionGun(projectionGunPrefab);
    }

    private static bool IsDroneModeActive()
    {
#if ENABLE_DRONE_CODE
        return DroneControlSession.ActiveSession != null && DroneControlSession.ActiveSession.IsDroneControlled;
#else
        return false;
#endif
    }

    private void HideProjectionGunAndRestoreWeapon()
    {
        if (projectionGunInstance != null) projectionGunInstance.SetActive(false);
        SetNormalWeaponVisualsVisible(true);
    }

#if ENABLE_DRONE_CODE
    private void OnDroneControlModeChanged(DroneControlSession session)
    {
        if (placement == null) TryBindPlacement();
        if (placement != null && placement.PlacementMode)
            OnPlacementModeChanged(true);
    }
#endif

    // Keep resource lookup separate from presentation so the genuine missing-resource
    // fallback can be verified without moving or deleting the shipped Resources asset.
    private void ShowResolvedProjectionGun(GameObject prefab)
    {
        if (prefab == null)
        {
            WarnMissingPrefabOnce();
            return;
        }

        if (projectionGunInstance == null)
        {
            Transform anchor = projectionGunAnchor != null ? projectionGunAnchor : Camera.main != null ? Camera.main.transform : transform;
            projectionGunInstance = Instantiate(prefab, anchor);
            projectionGunInstance.name = prefab.name + " (Projection Gun)";
            restingPosition = projectionGunInstance.transform.localPosition;
            restingRotation = projectionGunInstance.transform.localRotation;
            Transform model = projectionGunInstance.transform.Find("FirstPersonMount/Model");
            if (model != null)
            {
                var grip = projectionGunInstance.GetComponent<TrapPlacementProjectionGunGrip>();
                if (grip == null) grip = projectionGunInstance.AddComponent<TrapPlacementProjectionGunGrip>();
                grip.Bind(FindAnyObjectByType<FPSPlayer>(), model, anchor);
            }
            equipProgress = 0f;
        }
        if (!projectionGunInstance.activeSelf) equipProgress = 0f;
        projectionGunInstance.SetActive(true);
        SetNormalWeaponVisualsVisible(false);
    }

    private void WarnMissingPrefabOnce()
    {
        if (missingPrefabWarningIssued) return;
        Debug.LogWarning("[TrapPlacementProjectionGunController] 未配置投影枪 Prefab；放置模式仍可工作，但不会替换或隐藏普通武器。", this);
        missingPrefabWarningIssued = true;
    }

    private void SetNormalWeaponVisualsVisible(bool visible)
    {
        if (visible)
        {
            if (!weaponVisualsSuppressed) return;
            for (int i = 0; i < hiddenWeaponRenderers.Length; i++)
                if (hiddenWeaponRenderers[i] != null) hiddenWeaponRenderers[i].enabled = previousRendererStates[i];
            hiddenWeaponRenderers = null;
            previousRendererStates = null;
            weaponVisualsSuppressed = false;
            return;
        }

        if (weaponVisualsSuppressed) return;
        FPSPlayer player = FindAnyObjectByType<FPSPlayer>();
        if (player == null) return;
        FPSWeapon weapon;
        try { weapon = player.GetActiveWeapon(); }
        catch (System.ArgumentOutOfRangeException) { return; }
        if (weapon == null) return;
        hiddenWeaponRenderers = weapon.GetComponentsInChildren<Renderer>(true);
        previousRendererStates = new bool[hiddenWeaponRenderers.Length];
        for (int i = 0; i < hiddenWeaponRenderers.Length; i++)
        {
            previousRendererStates[i] = hiddenWeaponRenderers[i] != null && hiddenWeaponRenderers[i].enabled;
            if (hiddenWeaponRenderers[i] != null) hiddenWeaponRenderers[i].enabled = false;
        }
        weaponVisualsSuppressed = true;
    }

    private void OnDisable()
    {
#if ENABLE_DRONE_CODE
        if (droneControlSubscribed)
        {
            DroneControlSession.ControlModeChanged -= OnDroneControlModeChanged;
            droneControlSubscribed = false;
        }
#endif
        if (placement != null && subscribed) placement.PlacementModeChanged -= OnPlacementModeChanged;
        subscribed = false;
        HideProjectionGunAndRestoreWeapon();
    }

    private bool TryGetTrapSlotPressed(out int slot)
    {
        slot = -1;
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            previousSlotKeyboard = null;
            previousDigit4Pressed = previousDigit5Pressed = previousDigit6Pressed = false;
            previousDigit7Pressed = previousDigit8Pressed = false;
            previousDigit1Pressed = previousDigit2Pressed = previousDigit3Pressed = false;
            return false;
        }

        if (previousSlotKeyboard != keyboard)
        {
            previousSlotKeyboard = keyboard;
            previousDigit4Pressed = previousDigit5Pressed = previousDigit6Pressed = false;
            previousDigit7Pressed = previousDigit8Pressed = false;
            previousDigit1Pressed = previousDigit2Pressed = previousDigit3Pressed = false;
        }

        bool digit4Pressed = keyboard.digit4Key.isPressed || keyboard.numpad4Key.isPressed;
        bool digit5Pressed = keyboard.digit5Key.isPressed || keyboard.numpad5Key.isPressed;
        bool digit6Pressed = keyboard.digit6Key.isPressed || keyboard.numpad6Key.isPressed;
        bool digit7Pressed = keyboard.digit7Key.isPressed || keyboard.numpad7Key.isPressed;
        bool digit8Pressed = keyboard.digit8Key.isPressed || keyboard.numpad8Key.isPressed;

        if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame || digit4Pressed && !previousDigit4Pressed) slot = 0;
        else if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame || digit5Pressed && !previousDigit5Pressed) slot = 1;
        else if (keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame || digit6Pressed && !previousDigit6Pressed) slot = 2;
        else if (keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame || digit7Pressed && !previousDigit7Pressed) slot = 3;
        else if (keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame || digit8Pressed && !previousDigit8Pressed) slot = 4;

        previousDigit4Pressed = digit4Pressed;
        previousDigit5Pressed = digit5Pressed;
        previousDigit6Pressed = digit6Pressed;
        previousDigit7Pressed = digit7Pressed;
        previousDigit8Pressed = digit8Pressed;
        return slot >= 0;
    }

    private static bool WasEscapePressed()
    {
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    private bool WasNormalWeaponSwitchRequested()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            bool digit1Pressed = keyboard.digit1Key.isPressed || keyboard.numpad1Key.isPressed;
            bool digit2Pressed = keyboard.digit2Key.isPressed || keyboard.numpad2Key.isPressed;
            bool digit3Pressed = keyboard.digit3Key.isPressed || keyboard.numpad3Key.isPressed;
            bool wasPressed = keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame || digit1Pressed && !previousDigit1Pressed ||
                keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame || digit2Pressed && !previousDigit2Pressed ||
                keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame || digit3Pressed && !previousDigit3Pressed;
            previousDigit1Pressed = digit1Pressed;
            previousDigit2Pressed = digit2Pressed;
            previousDigit3Pressed = digit3Pressed;
            if (wasPressed) return true;
        }

        Mouse mouse = Mouse.current;
        return mouse != null && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f;
    }

    private bool WasMouseButtonPressed(int button)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
        {
            previousInputMouse = null;
            previousLeftMousePressed = previousRightMousePressed = false;
            return false;
        }

        if (previousInputMouse != mouse)
        {
            previousInputMouse = mouse;
            previousLeftMousePressed = previousRightMousePressed = false;
        }

        bool leftPressed = mouse.leftButton.isPressed;
        bool rightPressed = mouse.rightButton.isPressed;
        if (button == 0)
        {
            bool wasPressed = mouse.leftButton.wasPressedThisFrame || leftPressed && !previousLeftMousePressed;
            previousLeftMousePressed = leftPressed;
            return wasPressed;
        }

        bool rightWasPressed = mouse.rightButton.wasPressedThisFrame || rightPressed && !previousRightMousePressed;
        previousRightMousePressed = rightPressed;
        return rightWasPressed;
    }

    private static bool IsMouseButtonHeld(int button)
    {
        if (Mouse.current == null) return false;
        return button == 0 ? Mouse.current.leftButton.isPressed : Mouse.current.rightButton.isPressed;
    }

    private static bool WasMouseButtonReleased(int button)
    {
        if (Mouse.current == null) return false;
        return button == 0 ? Mouse.current.leftButton.wasReleasedThisFrame : Mouse.current.rightButton.wasReleasedThisFrame;
    }
}
