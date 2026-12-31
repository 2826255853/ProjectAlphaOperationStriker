using UnityEngine;
using UnityEngine.InputSystem;

[AddComponentMenu("Gameplay/Ladder")]
public sealed class Ladder : MonoBehaviour
{
    [SerializeField, Min(0.5f)] private float height = 3f;
    [SerializeField, Min(0.2f)] private float width = 1f;
    [SerializeField, Min(0.2f)] private float depth = 0.8f;
    [SerializeField, Tooltip("Distance from top to trigger auto-dismount")]
    private float topDismountThreshold = 0.3f;
    [SerializeField, Tooltip("Local horizontal direction pushed when auto-dismounting at the top. " +
                             "Zero keeps the original transform.forward behaviour. " +
                             "Wall ladders use (0,0,-1) so the player steps toward the upper platform.")]
    private Vector3 topDismountDirection = Vector3.zero;

    private BoxCollider trigger;

    public float Bottom => transform.position.y;
    public float Top => transform.position.y + height * Mathf.Abs(transform.lossyScale.y);
    public float TopDismountThreshold => topDismountThreshold;
    public Vector3 Forward => transform.forward;
    public Vector3 DismountDirection => topDismountDirection.sqrMagnitude > 1e-4f
        ? transform.TransformDirection(topDismountDirection.normalized)
        : transform.forward;

    private void Awake() => EnsureTrigger();
    private void OnValidate() => EnsureTrigger();

    private void EnsureTrigger()
    {
        trigger = GetComponent<BoxCollider>();
        if (trigger == null) trigger = gameObject.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = Vector3.up * (height * 0.5f);
        trigger.size = new Vector3(width, height, depth);
    }
}

[AddComponentMenu("Gameplay/Ladder Climbing")]
[RequireComponent(typeof(CharacterController))]
public sealed class LadderClimbing : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float climbSpeed = 3f;
    [SerializeField, Tooltip("Vertical mouse sensitivity multiplier while climbing")]
    private float climbLookSensitivity = 0.5f;
    [SerializeField, Tooltip("Pitch limit while climbing (degrees)")]
    private float climbPitchLimit = 60f;

    private CharacterController controller;
    private Ladder ladder;
    private int ladderContacts;
    private float detachLockUntil;
    private bool wasClimbingLastFrame;

    public bool IsClimbing { get; private set; }

    private void Awake() => controller = GetComponent<CharacterController>();

    private void Update()
    {
        // Boss entrance owns the player: do not enter, leave or drive a ladder while it plays.
        if (BossEntranceCinematicState.IsPlaying) return;
        if (ladder == null || ladderContacts <= 0)
        {
            if (IsClimbing)
            {
                ExitClimb();
            }
            return;
        }

        if (TryGetComponent(out PlayerGrappleController grapple) && grapple.ControlsMotion) return;

        // Climbing is entered deliberately with vertical input. This prevents
        // a player spawned inside/near a trigger from being put into the state
        // before they interact with the ladder.
        if (!IsClimbing && Time.time >= detachLockUntil && Mathf.Abs(ReadVerticalInput()) > 0.01f)
        {
            IsClimbing = true;
            OnEnterClimb();
        }

        if (!IsClimbing) return;

        // Auto-dismount at top
        if (transform.position.y >= ladder.Top - ladder.TopDismountThreshold && ReadVerticalInput() > 0.01f)
        {
            ExitClimb();
            // Push the player slightly clear of the ladder. Free-standing ladders
            // keep pushing along transform.forward; wall ladders override this so
            // the player steps onto the platform behind the wall instead of falling.
            controller.Move(ladder.DismountDirection * 0.5f);
            return;
        }

        // Horizontal movement and jump are the conventional ways to leave a
        // ladder. Release the climb immediately and let the normal controller
        // move the player out of the trigger volume.
        if (ReadHorizontalInput().sqrMagnitude > 0.04f || WasJumpPressed())
        {
            ExitClimb();
        }

        wasClimbingLastFrame = true;
    }

    private void LateUpdate()
    {
        // Boss entrance owns the player: do not climb-move while it plays.
        if (BossEntranceCinematicState.IsPlaying) return;
        if (!IsClimbing || ladder == null || controller == null) return;

        Vector3 position = transform.position;
        float verticalInput = ReadVerticalInput();
        float targetY = Mathf.Clamp(
            position.y + verticalInput * climbSpeed * Time.deltaTime,
            ladder.Bottom,
            ladder.Top
        );

        // Disable gravity while climbing by only moving vertically
        controller.Move(Vector3.up * (targetY - position.y));
    }

    private void OnEnterClimb()
    {
        wasClimbingLastFrame = false;
        // TODO(确认): 是否需要禁用玩家武器输入？
    }
    private static float ReadVerticalInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return 0f;
        float value = 0f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) value += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) value -= 1f;
        return value;
    }

    private static Vector2 ReadHorizontalInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return Vector2.zero;
        return new Vector2(
            (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
            0f
        );
    }

    private static bool WasJumpPressed()
    {
        return (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
               || (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
    }

    public void ExitClimb()
    {
        if (!IsClimbing) return;

        IsClimbing = false;
        wasClimbingLastFrame = false;
        // Prevent the same held key from reattaching on the next frame.
        detachLockUntil = Time.time + 0.25f;

        // TODO(确认): 是否需要在退出时恢复重力或速度？
    }

    private void OnTriggerEnter(Collider other)
    {
        Ladder found = other.GetComponentInParent<Ladder>();
        if (found == null) return;

        // First contact with this ladder
        if (ladder != found)
        {
            ladder = found;
            ladderContacts = 1;
        }
        else
        {
            ladderContacts++;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Ladder found = other.GetComponentInParent<Ladder>();
        if (found == null || found != ladder) return;

        ladderContacts = Mathf.Max(0, ladderContacts - 1);
        if (ladderContacts == 0)
        {
            ladder = null;
            if (IsClimbing)
            {
                ExitClimb();
            }
        }
    }
}
