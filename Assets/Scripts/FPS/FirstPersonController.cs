using UnityEngine;
using UnityEngine.InputSystem;
using KINEMATION.FPSAnimationPack.Scripts.Player;
using KINEMATION.FPSAnimationPack.Scripts.Weapon;

[RequireComponent(typeof(CharacterController))]
public sealed class FirstPersonController : MonoBehaviour
{
    [Header("View")]
    [SerializeField] private Transform cameraPivot;
    [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Range(1f, 89f)] private float maximumLookAngle = 85f;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float walkSpeed = 4.5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 7.5f;
    [SerializeField, Min(0f)] private float quietWalkSpeed = 2f;
    [SerializeField, Min(0f)] private float crouchSpeed = 2.2f;
    [SerializeField, Min(0f)] private float acceleration = 28f;

    [Header("Stance")]
    [SerializeField, Min(0.1f)] private float standingHeight = 1.8f;
    [SerializeField, Min(0.1f)] private float crouchingHeight = 1.15f;
    [SerializeField, Min(0f)] private float stanceChangeSpeed = 8f;
    [SerializeField, Min(0f)] private float standingCameraHeight = 1.65f;
    [SerializeField, Min(0f)] private float crouchingCameraHeight = 1f;

    [Header("Jump")]
    [Tooltip("The ballistic apex above take-off height.")]
    [SerializeField, Min(0.01f)] private float jumpHeight = 1.1f;
    [SerializeField, Min(0.01f)] private float gravity = 20f;
    [SerializeField, Min(0f)] private float groundedForce = 2f;

    private CharacterController characterController;
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction sprintAction;
    private InputAction quietWalkAction;
    private InputAction crouchAction;
    private InputAction jumpAction;
    private Vector3 horizontalVelocity;
    private VisorHud.Flight visorFlight;
    private readonly Collider[] ceilingOverlaps = new Collider[8];
    private float verticalVelocity;
    private float pitch;
    private float forwardInput;
    private bool sprintSuppressedByAim;

    public bool IsCrouching { get; private set; }
    public bool IsQuietWalking => quietWalkAction != null && quietWalkAction.IsPressed();

    /// <summary>Whether the player is actually sprinting right now: sprint key held, not crouching, moving forward.</summary>
    public bool IsSprinting => IsSprintRequested && forwardInput > 0f;
    public float JumpHeight => jumpHeight;

    public void SetCameraPivot(Transform pivot)
    {
        cameraPivot = pivot;
        if (cameraPivot != null)
        {
            cameraPivot.localPosition = Vector3.up * standingCameraHeight;
            cameraPivot.localRotation = Quaternion.identity;
        }
    }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        ConfigureController();
        CreateInputActions();

        if (cameraPivot == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>();
            cameraPivot = childCamera != null ? childCamera.transform : null;
        }

        LockCursor();
    }

    private void OnEnable()
    {
        moveAction.Enable();
        lookAction.Enable();
        sprintAction.Enable();
        quietWalkAction.Enable();
        crouchAction.Enable();
        jumpAction.Enable();
    }

    private void OnDisable()
    {
        visorFlight.Reset();
        moveAction.Disable();
        lookAction.Disable();
        sprintAction.Disable();
        quietWalkAction.Disable();
        crouchAction.Disable();
        jumpAction.Disable();
    }

    private void OnDestroy()
    {
        moveAction?.Dispose();
        lookAction?.Dispose();
        sprintAction?.Dispose();
        quietWalkAction?.Dispose();
        crouchAction?.Dispose();
        jumpAction?.Dispose();
    }

    private void Update()
    {
        if (BossEntranceCinematicState.IsPlaying)
        {
            visorFlight.Reset();
            return;
        }
        UpdateCursor();
        if (GameStartMenu.CursorOwned)
        {
            visorFlight.Reset();
            return;
        }
        UpdateView();
        if (TryGetComponent(out PlayerGrappleController grapple) && grapple.ControlsMotion)
        {
            visorFlight.Reset();
            horizontalVelocity = Vector3.zero;
            verticalVelocity = forwardInput = 0f;
            return;
        }
        UpdateStance();
        UpdateMovement();
    }

    /// <summary>Whether sprint input is currently available to the movement pass.</summary>
    public bool IsSprintRequested => sprintAction != null
                                     && sprintAction.IsPressed()
                                     && !IsCrouching
                                     && !sprintSuppressedByAim;

    /// <summary>Right-click aiming overrides sprint until the aim button is released.</summary>
    public void SetSprintSuppressedByAim(bool suppressed)
    {
        sprintSuppressedByAim = suppressed;
    }

    private void ConfigureController()
    {
        characterController.height = standingHeight;
        characterController.radius = Mathf.Min(0.35f, standingHeight * 0.45f);
        characterController.center = Vector3.up * (standingHeight * 0.5f);
        characterController.stepOffset = 0.3f;
        characterController.slopeLimit = 50f;
        characterController.skinWidth = 0.03f;
        characterController.minMoveDistance = 0f;
    }

    private void CreateInputActions()
    {
        moveAction = new InputAction("Move", InputActionType.Value);
        moveAction.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");
        moveAction.AddBinding("<Gamepad>/leftStick");

        lookAction = new InputAction("Look", InputActionType.Value);
        lookAction.AddBinding("<Mouse>/delta");

        sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
        sprintAction.AddBinding("<Gamepad>/leftStickPress");
        quietWalkAction = new InputAction("Quiet Walk", InputActionType.Button, "<Keyboard>/leftAlt");
        crouchAction = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.AddBinding("<Gamepad>/rightStickPress");
        jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
        jumpAction.AddBinding("<Gamepad>/buttonSouth");
    }

    private void UpdateView()
    {
        if (cameraPivot == null || Cursor.lockState != CursorLockMode.Locked)
        {
            return;
        }

        Vector2 look = lookAction.ReadValue<Vector2>() * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - look.y, -maximumLookAngle, maximumLookAngle);
        transform.Rotate(Vector3.up, look.x, Space.Self);
        cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void UpdateStance()
    {
        bool sprintingOverridesCrouch = sprintAction.IsPressed() && !sprintSuppressedByAim;
        bool wantsToCrouch = crouchAction.IsPressed() && !sprintingOverridesCrouch;
        IsCrouching = wantsToCrouch || !CanStandUp();

        float targetHeight = IsCrouching ? crouchingHeight : standingHeight;
        float newHeight = Mathf.MoveTowards(characterController.height, targetHeight, stanceChangeSpeed * Time.deltaTime);
        characterController.height = newHeight;
        characterController.center = Vector3.up * (newHeight * 0.5f);

        if (cameraPivot != null)
        {
            float targetCameraHeight = IsCrouching ? crouchingCameraHeight : standingCameraHeight;
            Vector3 target = Vector3.up * targetCameraHeight;
            cameraPivot.localPosition = Vector3.MoveTowards(
                cameraPivot.localPosition, target, stanceChangeSpeed * Time.deltaTime);
        }
    }

    private bool CanStandUp()
    {
        if (characterController.height >= standingHeight - 0.001f)
        {
            return true;
        }

        float radius = characterController.radius * 0.95f;
        Vector3 bottom = transform.position + Vector3.up * radius;
        Vector3 top = transform.position + Vector3.up * (standingHeight - radius);
        int overlapCount = Physics.OverlapCapsuleNonAlloc(
            bottom, top, radius, ceilingOverlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlapCount; i++)
        {
            Collider overlap = ceilingOverlaps[i];
            if (overlap != null && overlap.transform != transform && !overlap.transform.IsChildOf(transform))
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateMovement()
    {
        Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
        forwardInput = input.y;
        Vector3 desiredDirection = transform.right * input.x + transform.forward * input.y;
        float targetSpeed = SelectMovementSpeed(input.y);
        Vector3 desiredVelocity = desiredDirection * targetSpeed;
        horizontalVelocity = Vector3.MoveTowards(
            horizontalVelocity, desiredVelocity, acceleration * Time.deltaTime);

        bool grounded = characterController.isGrounded;
        bool jumped = grounded && jumpAction.WasPressedThisFrame() && !IsCrouching;
        if (jumped)
        {
            verticalVelocity = CalculateJumpSpeed(jumpHeight, gravity);
        }
        else if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -groundedForce;
        }

        float launchSpeed = jumped ? verticalVelocity : 0f;
        float verticalDisplacement;
        if (!grounded || jumped)
        {
            // Exact constant-acceleration integration keeps the configured ballistic apex.
            verticalDisplacement = verticalVelocity * Time.deltaTime
                                   - 0.5f * gravity * Time.deltaTime * Time.deltaTime;
            verticalVelocity -= gravity * Time.deltaTime;
        }
        else
        {
            verticalDisplacement = verticalVelocity * Time.deltaTime;
        }

        float multiplier = TryGetComponent(out PlayerSkills skills) ? skills.SpeedMultiplier : 1f;
        float before = transform.position.y;
        CollisionFlags flags = characterController.Move(
            horizontalVelocity * (Time.deltaTime * multiplier) + Vector3.up * verticalDisplacement);
        visorFlight.Moved(before, transform.position.y, (flags & CollisionFlags.Below) != 0, launchSpeed);

        if ((flags & CollisionFlags.Above) != 0 && verticalVelocity > 0f)
        {
            verticalVelocity = 0f;
        }
    }

    private float SelectMovementSpeed(float forwardInput)
    {
        if (IsCrouching)
        {
            return crouchSpeed;
        }

        if (quietWalkAction.IsPressed())
        {
            return quietWalkSpeed;
        }

        // Sprinting is intentionally forward-only. Strafe and backward input
        // remain at walk speed even while the sprint key is held.
        return IsSprinting ? sprintSpeed : walkSpeed;
    }

    public static float CalculateJumpSpeed(float height, float gravityMagnitude)
    {
        return Mathf.Sqrt(2f * Mathf.Max(0f, gravityMagnitude) * Mathf.Max(0f, height));
    }

    private static void UpdateCursor()
    {
        // While the trap menu owns the cursor, a click (or the Escape that
        // closes the menu) must not re-lock the view; the menu restores the
        // lock itself once it closes.
        if (TrapSelectionMenu.CursorOwned || GameStartMenu.BlocksPlayerCursor)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            LockCursor();
        }
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}

/// <summary>
/// Adds gravity and a simple jump to the KINEMATION FPS prefab. The package's
/// FPSPlayer continues to own horizontal movement, look, ADS and weapon input.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class FPSPackagePlayerMotion : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float crouchingHeight = 1.15f;
    [SerializeField, Min(0f)] private float stanceChangeSpeed = 8f;

    [SerializeField, Min(0f)] private float gravity = 20f;
    [SerializeField, Min(0f)] private float jumpHeight = 1.1f;
    [SerializeField, Min(0f)] private float groundedForce = 2f;

    private CharacterController characterController;
    private FPSPlayer fpsPlayer;
    private InputAction crouchAction;
    private Transform cameraPivot;
    private readonly Collider[] ceilingOverlaps = new Collider[8];
    private float standingHeight;
    private float standingCenterY;
    private float standingCameraHeight;
    private float verticalVelocity;
    private bool jumpRequested;
    private int lastFloorFrame = -2;
    private float lastFloorHeight;
    private VisorHud.Flight visorFlight;

    public bool IsCrouching { get; private set; }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        fpsPlayer = GetComponentInChildren<FPSPlayer>(true);
        standingHeight = characterController.height;
        standingCenterY = characterController.center.y;
        crouchingHeight = Mathf.Min(crouchingHeight, standingHeight);
        cameraPivot = GetComponentInChildren<Camera>(true)?.transform;
        if (cameraPivot != null)
        {
            standingCameraHeight = cameraPivot.localPosition.y;
        }

        crouchAction = new InputAction("Crouch", InputActionType.Button, "<Keyboard>/leftCtrl");
        crouchAction.AddBinding("<Keyboard>/c");
        crouchAction.AddBinding("<Gamepad>/rightStickPress");
    }

    private void OnEnable()
    {
        crouchAction?.Enable();
    }

    private void OnDisable()
    {
        lastFloorFrame = -2;
        visorFlight.Reset();
        crouchAction?.Disable();
        IsCrouching = false;
        RestoreStandingDimensions();
    }

    private void OnDestroy()
    {
        crouchAction?.Dispose();
    }

    private void Update()
    {
        if (BossEntranceCinematicState.IsPlaying) return;
        if (characterController == null || !characterController.enabled)
        {
            return;
        }

        UpdateCursor();
        if (GameStartMenu.CursorOwned) return;

        if (TryGetComponent(out PlayerGrappleController grapple) && grapple.ControlsMotion) return;
        if (WasJumpPressed())
        {
            jumpRequested = true;
        }
    }

    private void LateUpdate()
    {
        if (BossEntranceCinematicState.IsPlaying)
        {
            // Boss entrance owns movement: never apply vertical motion, and drop
            // any jump buffered just before the takeover so it cannot fire after release.
            visorFlight.Reset();
            jumpRequested = false;
            return;
        }
        if (GameStartMenu.CursorOwned || characterController == null || !characterController.enabled)
        {
            visorFlight.Reset();
            return;
        }

        if (TryGetComponent(out PlayerGrappleController grapple) && grapple.ControlsMotion)
        {
            visorFlight.Reset();
            verticalVelocity = 0f;
            jumpRequested = false;
            return;
        }

        LadderClimbing ladderClimbing = GetComponent<LadderClimbing>();
        if (ladderClimbing != null && ladderClimbing.IsClimbing)
        {
            visorFlight.Reset();
            verticalVelocity = 0f;
            return;
        }

        UpdateStance();

        // FPSPlayer's horizontal Move in Update can erase Below even at rest.
        // Keep the last vertical contact for one frame only, never across a warp.
        float before = transform.position.y;
        bool grounded = characterController.isGrounded || (lastFloorFrame == Time.frameCount - 1
            && Mathf.Abs(before - lastFloorHeight) <= characterController.skinWidth);
        if (grounded && verticalVelocity < 0f)
        {
            verticalVelocity = -groundedForce;
        }

        float launchSpeed = 0f;
        if (grounded && jumpRequested)
        {
            verticalVelocity = FirstPersonController.CalculateJumpSpeed(jumpHeight, gravity);
            launchSpeed = verticalVelocity;
            ReleaseAimForSprintRule();
            fpsPlayer?.OnJump();
            jumpRequested = false;
        }

        verticalVelocity -= gravity * Time.deltaTime;
        Vector3 movement = Vector3.up * (verticalVelocity * Time.deltaTime);
        if (TryGetComponent(out PlayerSkills skills)) movement += skills.ExtraPackageMovement();
        CollisionFlags flags = characterController.Move(movement);
        bool supported = (flags & CollisionFlags.Below) != 0;
        if (supported)
        {
            lastFloorFrame = Time.frameCount;
            lastFloorHeight = transform.position.y;
        }
        visorFlight.Moved(before, transform.position.y, supported, launchSpeed);
    }

    private void UpdateStance()
    {
        PlayerSprintAimBridge sprintBridge = GetComponent<PlayerSprintAimBridge>();
        bool sprintOverridesCrouch = sprintBridge != null && sprintBridge.IsSprintRequested;
        bool wantsToCrouch = crouchAction.IsPressed() && !sprintOverridesCrouch;
        IsCrouching = wantsToCrouch || !CanStandUp();

        float targetHeight = IsCrouching ? crouchingHeight : standingHeight;
        float newHeight = Mathf.MoveTowards(
            characterController.height, targetHeight, stanceChangeSpeed * Time.deltaTime);
        characterController.height = newHeight;
        characterController.center = new Vector3(
            characterController.center.x,
            standingCenterY - (standingHeight - newHeight) * 0.5f,
            characterController.center.z);

        if (cameraPivot != null)
        {
            Vector3 cameraPosition = cameraPivot.localPosition;
            float targetCameraHeight = standingCameraHeight - (standingHeight - newHeight);
            cameraPosition.y = Mathf.MoveTowards(
                cameraPosition.y, targetCameraHeight, stanceChangeSpeed * Time.deltaTime);
            cameraPivot.localPosition = cameraPosition;
        }
    }

    private bool CanStandUp()
    {
        if (characterController.height >= standingHeight - 0.001f)
        {
            return true;
        }

        float radius = characterController.radius * 0.95f;
        float standingBottom = standingCenterY - standingHeight * 0.5f;
        Vector3 bottom = transform.position + Vector3.up * (standingBottom + radius);
        Vector3 top = transform.position + Vector3.up * (standingBottom + standingHeight - radius);
        int overlapCount = Physics.OverlapCapsuleNonAlloc(
            bottom, top, radius, ceilingOverlaps, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlapCount; i++)
        {
            Collider overlap = ceilingOverlaps[i];
            if (overlap != null && overlap.transform != transform && !overlap.transform.IsChildOf(transform))
            {
                return false;
            }
        }

        return true;
    }

    private void RestoreStandingDimensions()
    {
        if (characterController == null || standingHeight <= 0f)
        {
            return;
        }

        characterController.height = standingHeight;
        characterController.center = new Vector3(
            characterController.center.x,
            standingCenterY,
            characterController.center.z);
        if (cameraPivot != null)
        {
            Vector3 cameraPosition = cameraPivot.localPosition;
            cameraPosition.y = standingCameraHeight;
            cameraPivot.localPosition = cameraPosition;
        }
    }

    /// <summary>
    /// Jumping immediately leaves ADS, avoiding a jump animation that remains in aim pose.
    /// </summary>
    public void ReleaseAimForSprintRule()
    {
        PlayerSprintAimBridge bridge = GetComponent<PlayerSprintAimBridge>();
        if (bridge != null)
        {
            bridge.CancelAim(true);
        }
    }

    private static void UpdateCursor()
    {
        // While the trap menu owns the cursor, a click (or the Escape that
        // closes the menu) must not re-lock the view; the menu restores the
        // lock itself once it closes.
        if (TrapSelectionMenu.CursorOwned || GameStartMenu.BlocksPlayerCursor)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Mouse.current != null
                 && (Mouse.current.leftButton.wasPressedThisFrame
                     || Mouse.current.rightButton.wasPressedThisFrame))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private static bool WasJumpPressed()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        return (keyboard != null && keyboard.spaceKey.wasPressedThisFrame)
               || (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
    }
}

/// <summary>
/// Turns each KINEMATION weapon shot into a lightweight hitscan query. The
/// package remains responsible for fire cadence, ammo, animation, sound and
/// recoil; this bridge only supplies gameplay hit detection for scene targets
/// that implement TakeDamage(float) (or a compatible SendMessage receiver).
/// Enemy hits settle through the categorized <see cref="EnemyHealth"/> entry when
/// the active weapon declares a <see cref="DamageType"/>; weapons without one keep
/// the legacy uncategorized path so no category is guessed for them.
/// </summary>
public sealed class FPSHitscanShooter : MonoBehaviour
{
    private const int MaxShotgunPelletCount = 32;

    [SerializeField, Min(0.1f)] private float range = 250f;
    [Tooltip("Fallback damage used only when a weapon has neither a WeaponDamageProfile nor a recognisable name.")]
    [SerializeField, Min(0f)] private float damage = 25f;
    [Tooltip("When on, every weapon resolves its damage from its own class profile, so each gun hits differently.")]
    [SerializeField] private bool usePerWeaponDamage = true;
    [SerializeField] private LayerMask hitMask = ~0;

    // TODO(确认): 根据近距离实战手感微调默认弹丸数和散射角。
    [Header("霰弹枪")]
    [SerializeField, Range(1, MaxShotgunPelletCount)] private int shotgunPelletCount = 8;
    [SerializeField, Range(0f, 45f), Tooltip("弹丸相对瞄准方向的最大散射角（度）。")]
    private float shotgunSpreadHalfAngle = 4f;

    private readonly RaycastHit[] shotgunHits = new RaycastHit[MaxShotgunPelletCount];
    private FPSPlayer player;
    private FPSWeapon observedWeapon;
    private WeaponDamageStats observedStats;
    private Camera playerCamera;
    private int previousAmmo = -1;
    private bool observedIsShotgun;
    private bool observedHasDamageType;
    private DamageType observedDamageType;

    /// <summary>Damage stats currently in effect, exposed for tests and HUD debugging.</summary>
    public WeaponDamageStats CurrentWeaponStats => observedStats;

    /// <summary>Base damage of the active weapon before falloff / archetype / weak point modifiers.</summary>
    public float CurrentWeaponBaseDamage => observedStats.BaseDamage;

    /// <summary>Whether per-weapon damage profiles are in effect (HUD reads this to mirror the shooter).</summary>
    public bool UsesPerWeaponDamage => usePerWeaponDamage;

    /// <summary>
    /// Authoritative category of the active weapon, or null when it has none.
    /// Null means the shooter keeps the legacy uncategorized damage path.
    /// </summary>
    public DamageType? CurrentWeaponDamageType => observedHasDamageType ? observedDamageType : (DamageType?)null;

    private void Awake()
    {
        // The bootstrap adds this bridge to the prefab root, while the package
        // player lives on its character child (alongside the weapon animator).
        player = GetComponentInChildren<FPSPlayer>(true);
        playerCamera = GetComponentInChildren<Camera>(true);
    }

    private void Update()
    {
        if (BossEntranceCinematicState.IsPlaying)
        {
            // Boss entrance owns the view. Discard any ammo/weapon delta that
            // happened during the cinematic so it cannot fire once control returns.
            previousAmmo = -1;
            observedWeapon = null;
            observedStats = default;
            observedIsShotgun = false;
            return;
        }
        if (GameStartMenu.CursorOwned) return;
        if (TrapPlacementController.IsPlacementModeActive)
        {
            // Trap placement owns the mouse while active; discard any weapon
            // state changes so a shot cannot damage gameplay targets.
            previousAmmo = -1;
            observedWeapon = null;
            observedStats = default;
            observedIsShotgun = false;
            return;
        }
        if (player == null || playerCamera == null)
        {
            return;
        }

        FPSWeapon activeWeapon;
        try
        {
            activeWeapon = player.GetActiveWeapon();
        }
        catch (System.ArgumentOutOfRangeException)
        {
            // FPSPlayer populates its weapon list in Start; wait one frame.
            return;
        }

        if (activeWeapon != observedWeapon)
        {
            observedWeapon = activeWeapon;
            ResolveWeaponStats(activeWeapon);
            previousAmmo = activeWeapon.GetActiveAmmo();
            return;
        }

        int ammo = activeWeapon.GetActiveAmmo();
        if (previousAmmo >= 0 && ammo < previousAmmo)
        {
            FireHitscan();
        }

        previousAmmo = ammo;
    }

    /// <summary>
    /// Picks the damage profile for the weapon that is currently equipped. A
    /// hand-authored <see cref="WeaponDamageProfile"/> on the weapon wins;
    /// otherwise the weapon name selects a class default so an unconfigured
    /// prefab still deals class-appropriate damage.
    /// </summary>
    private void ResolveWeaponStats(FPSWeapon weapon)
    {
        observedStats = ResolveStatsFor(weapon, damage, usePerWeaponDamage);
        WeaponClass weaponClass = usePerWeaponDamage
            ? observedStats.WeaponClass
            : ResolveStatsFor(weapon, damage).WeaponClass;
        observedIsShotgun = weaponClass == WeaponClass.Shotgun;
        observedHasDamageType = ResolveDamageTypeFor(weapon, usePerWeaponDamage, out observedDamageType);
    }

    /// <summary>
    /// Single source of truth for "what category does this weapon deal". A hand-authored
    /// <see cref="WeaponDamageProfile"/> wins; otherwise the weapon's resolved family decides.
    /// Returns false when nothing authoritative is known, which keeps the legacy raw-damage path.
    /// </summary>
    public static bool ResolveDamageTypeFor(FPSWeapon weapon, bool usePerWeaponDamage, out DamageType damageType)
    {
        damageType = default;
        if (!usePerWeaponDamage || weapon == null)
        {
            // Uniform-damage mode cannot know a family without guessing from the name.
            return false;
        }

        WeaponDamageProfile profile = weapon.GetComponentInChildren<WeaponDamageProfile>(true);
        if (profile != null)
        {
            return profile.TryGetDamageType(out damageType);
        }

        return WeaponDamageTypeMapping.TryGetForClass(
            WeaponDamageStats.DefaultsFor(weapon.gameObject.name, 0f).WeaponClass, out damageType);
    }

    /// <summary>
    /// Single source of truth for "what damage does this weapon do". Shared by
    /// the shooter and the ammo HUD so both always report the same numbers.
    /// </summary>
    public static WeaponDamageStats ResolveStatsFor(FPSWeapon weapon, float fallbackDamage, bool usePerWeaponDamage = true)
    {
        if (!usePerWeaponDamage || weapon == null)
        {
            return WeaponDamageStats.DefaultsFor(null, fallbackDamage);
        }

        WeaponDamageProfile profile = weapon.GetComponentInChildren<WeaponDamageProfile>(true);
        return profile != null
            ? profile.Stats
            : WeaponDamageStats.DefaultsFor(weapon.gameObject.name, fallbackDamage);
    }

    private void FireHitscan()
    {
        // A boss entrance owns the frame: never resolve a shot while it plays,
        // even if a package weapon animation still drains ammo in the background.
        if (BossEntranceCinematicState.IsPlaying)
        {
            return;
        }

        // The projection gun owns the placement-mode click; keep this guard at
        // the damage boundary as well as in Update so a same-frame weapon
        // state change cannot leak a normal shot into gameplay.
        if (TrapPlacementController.IsPlacementModeActive)
        {
            return;
        }

        if (observedStats.BaseDamage <= 0f)
        {
            return;
        }

        Ray aimRay = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int pelletCount = observedIsShotgun ? Mathf.Clamp(shotgunPelletCount, 1, MaxShotgunPelletCount) : 1;
        if (pelletCount == 1)
        {
            if (TryGetPelletHit(aimRay, out RaycastHit hit))
            {
                ApplyPelletHit(hit, 1f);
            }
            return;
        }

        float spreadRadius = Mathf.Tan(Mathf.Clamp(shotgunSpreadHalfAngle, 0f, 45f) * Mathf.Deg2Rad);
        Vector3 right = playerCamera.transform.right;
        Vector3 up = playerCamera.transform.up;
        int hitCount = 0;
        // Trace the whole shot before damage or impact marks can change the blockers.
        for (int pellet = 0; pellet < pelletCount; pellet++)
        {
            Vector2 spread = Random.insideUnitCircle * spreadRadius;
            Vector3 direction = aimRay.direction + right * spread.x + up * spread.y;
            if (TryGetPelletHit(new Ray(aimRay.origin, direction), out RaycastHit hit))
            {
                shotgunHits[hitCount++] = hit;
            }
        }

        float damageShare = 1f / pelletCount;
        for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
        {
            ApplyPelletHit(shotgunHits[hitIndex], damageShare);
        }
    }

    private bool TryGetPelletHit(Ray ray, out RaycastHit nearestHit)
    {
        // Skip the player's own colliders. Any other solid collider blocks this pellet.
        RaycastHit[] hits = Physics.RaycastAll(ray, range, hitMask,
            QueryTriggerInteraction.Ignore);
        nearestHit = default;
        float nearestDistance = float.PositiveInfinity;
        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.transform;
            if (hit.distance >= nearestDistance || hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                continue;
            }

            nearestHit = hit;
            nearestDistance = hit.distance;
        }

        return nearestHit.collider != null;
    }

    private void ApplyPelletHit(RaycastHit hit, float damageShare)
    {
        Collider hitCollider = hit.collider;
        if (hitCollider == null)
        {
            return;
        }

        // Allied traps still block pellets and show the surface impact.
        if (hitCollider.GetComponentInParent<TrapInstance>() != null)
        {
            BulletImpactMark.Spawn(hit.point, hit.normal);
            return;
        }

        EnemyHealth enemyHealth = hitCollider.GetComponentInParent<EnemyHealth>();
        if (enemyHealth != null)
        {
            EnemyWeakPoint weakPoint = hitCollider.GetComponent<EnemyWeakPoint>();
            bool hitWeakPoint = weakPoint != null;
            float weakPointMultiplier = hitWeakPoint ? weakPoint.DamageMultiplier : 1f;
            MonsterType targetType = ResolveMonsterType(hitCollider, enemyHealth);

            float appliedDamage = observedStats.Evaluate(hit.distance, weakPointMultiplier, targetType, true)
                * damageShare;
            if (hitWeakPoint)
            {
                Debug.Log($"[FPSHitscanShooter] 命中弱点，伤害提升至: {appliedDamage:0.##}", weakPoint);
            }

            Debug.Log($"[FPSHitscanShooter] {observedStats.WeaponClass} 造成伤害: {appliedDamage:0.##}" +
                      $"（基础 {observedStats.BaseDamage * damageShare:0.##}，距离 {hit.distance:0.##}m，目标 {targetType}）", this);
            var (damaged, lethal) = enemyHealth.ApplyWeaponDamage(
                appliedDamage, CurrentWeaponDamageType, hit.point, hit.normal);
            if (damaged
                && TryGetComponent(out HipFireCrosshairUI crosshair))
            {
                crosshair.ShowWeaponHit(playerCamera, hitWeakPoint);
                if (lethal) crosshair.ShowWeaponKill(playerCamera);
            }

            return;
        }

        // Preserve compatibility with TakeDamage(float) on non-enemy targets and their parents.
        BulletImpactMark.Spawn(hit.point, hit.normal);
        float impactDamage = observedStats.Evaluate(hit.distance, 1f, MonsterType.Ground, true) * damageShare;
        hit.transform.SendMessageUpwards("TakeDamage", impactDamage, SendMessageOptions.DontRequireReceiver);
    }

    /// <summary>Ground / flying archetype of the target, used for weapon-specific scaling.</summary>
    private static MonsterType ResolveMonsterType(Collider hitCollider, EnemyHealth enemyHealth)
    {
        EnemyInstance instance = hitCollider.GetComponentInParent<EnemyInstance>();
        if (instance == null && enemyHealth != null)
        {
            instance = enemyHealth.GetComponent<EnemyInstance>();
        }

        return instance != null ? instance.MonsterType : MonsterType.Ground;
    }
}

