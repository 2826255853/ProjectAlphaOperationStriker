using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent, RequireComponent(typeof(CharacterController), typeof(GrappleHUD), typeof(GrappleVisual))]
[DefaultExecutionOrder(900)]
public sealed class PlayerGrappleController : MonoBehaviour
{
    public enum Phase { Ready, Flying, Attached, Pulling, Landing, Cooldown }

    [SerializeField, Min(0)] private float minRange = 2f;
    [SerializeField, Min(.1f)] private float maxRange = 30f;
    [SerializeField, Min(.1f)] private float flightSpeed = 60f;
    [SerializeField, Min(0)] private float attachTime = .1f;
    [SerializeField, Min(.1f)] private float pullSpeed = 20f;
    [SerializeField, Min(0)] private float cooldown = 5f;

    [Header("Grapple Motion Blur")]
    [SerializeField, Min(.01f)] private float blurSpeedSmoothing = .05f;
    [SerializeField, Min(.01f)] private float blurAccelerationSmoothing = .08f;
    [SerializeField, Min(0)] private float blurHitPulse = .35f;
    [SerializeField, Min(0)] private float blurYankPulse = .7f;

    public Phase State { get; private set; }
    public bool ControlsMotion => State == Phase.Pulling || State == Phase.Landing;
    public float CooldownRemaining => Mathf.Max(0, readyAt - Time.time);
    public float CooldownDuration => cooldown;
    public bool ShowCooldownIcon => isActiveAndEnabled && HasControl && Time.timeScale > 0 &&
        !BossEntranceCinematicState.IsPlaying &&
        !GameStartMenu.BlocksPlayerCursor && !TrapSelectionMenu.CursorOwned;
    public bool CanUseSkills => ShowCooldownIcon && !ControlsMotion && (!input || input.inputIsActive);

    private CharacterController motor;
    private Camera view;
    private PlayerHealth health;
    private PlayerObserverMode observer;
    private LadderClimbing ladder;
    private PlayerInput input;
    private InputAction suspendedMove;
    private GrappleHUD hud;
    private GrappleVisual visual;
    private GrappleZone zone;
    private Collider rail;
    private Vector3 anchor, destination, head, pullPosition;
    private float attachedAt, readyAt;
    private Vector3 blurLastHead, blurVelocity, blurLastVelocity;
    private float blurAcceleration;
    private float blurImpact;
    private bool blurHasHistory;
    private int blurFrame = -1;
    private GrappleMotionBlurFeature.MotionSample blurSample;

    private readonly RaycastHit[] hits = new RaycastHit[48];
    private readonly Collider[] overlaps = new Collider[24];

    private Vector3 Feet => transform.TransformPoint(motor.center) - Vector3.up * (motor.height * .5f);
    private bool HasControl => motor.enabled && view && view.isActiveAndEnabled &&
        !BossEntranceCinematicState.IsPlaying &&
        (!health || !health.IsDead) && (!observer || !observer.IsActive) && (!ladder || !ladder.IsClimbing);

    private void Awake()
    {
        motor = GetComponent<CharacterController>();
        view = GetComponentInChildren<Camera>(true);
        health = GetComponent<PlayerHealth>();
        observer = GetComponent<PlayerObserverMode>();
        ladder = GetComponent<LadderClimbing>();
        input = GetComponentInChildren<PlayerInput>(true);
        hud = GetComponent<GrappleHUD>();
        visual = GetComponent<GrappleVisual>();
    }

    private void OnDisable()
    {
        if (hud) hud.Hide();
        Release();
        blurFrame = -1;
        ResetBlurMotion();
    }

    private void Update()
    {
        // PlayerInput can reactivate the whole action map on return from a menu.
        if (ControlsMotion && suspendedMove != null && suspendedMove.enabled) suspendedMove.Disable();
    }

    private void LateUpdate()
    {
        blurImpact = 0f;
        Step();
        DriveMotionBlur();
    }

    private void Step()
    {
        hud.Hide();
        if (BossEntranceCinematicState.IsPlaying)
        {
            // Boss entrance owns the player: drop any rope/pull, hide the HUD and
            // keep cooldown timers untouched; normal control resumes after release.
            Release();
            return;
        }
        if (!HasControl)
        {
            Release();
            return;
        }
        if (Time.timeScale <= 0 || GameStartMenu.BlocksPlayerCursor) return;
        if (State == Phase.Cooldown && CooldownRemaining <= 0) State = Phase.Ready;

        if ((State == Phase.Ready || State == Phase.Cooldown) && !TryLaunch()) return;

        if (!zone || !zone.isActiveAndEnabled || !rail || !rail.enabled || rail.isTrigger ||
            (zone.Anchor(anchor) - anchor).sqrMagnitude > .0001f)
        {
            Release();
            return;
        }

        float dt = Time.deltaTime;
        switch (State)
        {
            case Phase.Flying:
                Vector3 next = Vector3.MoveTowards(head, anchor, flightSpeed * dt);
                if (!Visible(head, next, rail))
                {
                    Release();
                    return;
                }
                head = next;
                if (head == anchor)
                {
                    attachedAt = Time.time;
                    State = Phase.Attached;
                    blurImpact = blurHitPulse;
                }
                break;
            case Phase.Attached:
                if (Time.time - attachedAt >= attachTime) BeginPull();
                break;
            case Phase.Pulling:
                if (!ClearPath(Feet, destination) || !Advance(destination, pullSpeed * dt))
                {
                    Release();
                    return;
                }
                if (pullPosition == destination) State = Phase.Landing;
                break;
            case Phase.Landing:
                Land(dt);
                break;
        }
        if (zone) visual.Draw(view, head, State == Phase.Flying ? -1 : Time.time - attachedAt);
    }

    private void DriveMotionBlur()
    {
        blurFrame = Time.frameCount;
        blurSample = default;
        bool aiming = State == Phase.Flying || State == Phase.Attached;
        if (!CanShowMotionBlur || (!aiming && !ControlsMotion))
        {
            ResetBlurMotion();
            return;
        }

        Vector3 headPosition = view.transform.position;
        float dt = Time.deltaTime;
        if (blurHasHistory)
        {
            Vector3 velocity = (headPosition - blurLastHead) / dt;
            if (velocity.sqrMagnitude > 80f * 80f)
            {
                ResetBlurMotion();
            }
            else
            {
                float acceleration = (velocity - blurLastVelocity).magnitude / dt;
                blurVelocity = Vector3.Lerp(blurVelocity, velocity, 1f - Mathf.Exp(-dt / blurSpeedSmoothing));
                blurAcceleration = Mathf.Lerp(blurAcceleration, acceleration,
                    1f - Mathf.Exp(-dt / blurAccelerationSmoothing));
                blurLastVelocity = velocity;
            }
        }
        blurLastHead = headPosition;
        blurHasHistory = true;

        float speed = blurVelocity.magnitude;
        Vector3 direction = speed > 1.5f ? blurVelocity / speed : (anchor - headPosition).normalized;
        blurSample = new GrappleMotionBlurFeature.MotionSample
        {
            Active = true,
            Speed = speed,
            Acceleration = blurAcceleration,
            Tension = State == Phase.Pulling ? 1f : State == Phase.Landing ? .5f : 0f,
            Aiming = aiming,
            Impact = blurImpact,
            Focus = aiming ? anchor : headPosition + direction * 10f
        };
    }

    private bool CanShowMotionBlur => ShowCooldownIcon && Time.deltaTime > 0f &&
        (!input || input.inputIsActive);

    internal bool TryGetMotionBlur(Camera camera, out GrappleMotionBlurFeature.MotionSample sample)
    {
        sample = blurSample;
        return camera == view && blurFrame == Time.frameCount && CanShowMotionBlur;
    }

    private void ResetBlurMotion()
    {
        blurHasHistory = false;
        blurVelocity = blurLastVelocity = Vector3.zero;
        blurAcceleration = 0f;
    }

    private bool TryLaunch()
    {
        if (TrapSelectionMenu.CursorOwned || (input && !input.inputIsActive) || !Acquire()) return false;
        if (State == Phase.Cooldown || Keyboard.current?.qKey.wasPressedThisFrame != true)
        {
            hud.Show(view, anchor, CooldownRemaining, cooldown);
            return false;
        }
        State = Phase.Flying;
        head = GrappleVisual.Origin(view);
        return true;
    }

    private void BeginPull()
    {
        // The player may have moved during flight. Recheck without changing the selected point.
        if (!FindDestination() || !Visible(view.transform.position, anchor, rail))
        {
            Release();
            return;
        }
        State = Phase.Pulling;
        pullPosition = Feet;
        blurImpact = blurYankPulse;
        InputAction move = input ? input.actions?.FindAction("Move") : null;
        if (move == null || !move.enabled) return;
        suspendedMove = move;
        move.Disable();
    }

    private void Release()
    {
        if (suspendedMove != null && input && input.inputIsActive) suspendedMove.Enable();
        suspendedMove = null;
        zone = null;
        rail = null;
        State = CooldownRemaining > 0 ? Phase.Cooldown : Phase.Ready;
        if (visual) visual.Hide();
    }

    private bool Acquire()
    {
        Ray ray = new Ray(view.transform.position, view.transform.forward);
        // Direct hits take priority over nearby edges. Only expand the search on a miss.
        if (Physics.Raycast(ray, out RaycastHit direct, maxRange, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && direct.collider.TryGetComponent(out GrappleZone directZone))
            return Select(directZone, direct.collider, direct.point);

        int count = Physics.SphereCastNonAlloc(ray, GrappleZone.MaxTolerance, hits, maxRange,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        GrappleZone best = null;
        Collider box = null;
        Vector3 hit = default;
        for (int i = 0; i < count; i++)
        {
            Collider candidate = hits[i].collider;
            if (!candidate.TryGetComponent(out GrappleZone region) || !region.isActiveAndEnabled) continue;
            float along = Vector3.Dot(hits[i].point - ray.origin, ray.direction);
            if (along >= nearest) continue;
            Vector3 center = ray.GetPoint(along);
            Vector3 point = candidate.ClosestPoint(center);
            if (Vector3.Distance(center, point) > region.AimTolerance) continue;
            nearest = along;
            best = region;
            box = candidate;
            hit = point;
        }
        return best && Select(best, box, hit);
    }

    private bool Select(GrappleZone region, Collider box, Vector3 point)
    {
        if (!region.isActiveAndEnabled) return false;
        zone = region;
        rail = box;
        anchor = region.Anchor(point);
        float distance = Vector3.Distance(view.transform.position, anchor);
        return distance >= minRange && distance <= maxRange &&
            Visible(view.transform.position, anchor, box) && Visible(GrappleVisual.Origin(view), anchor, box) &&
            FindDestination();
    }

    private bool Visible(Vector3 from, Vector3 to, Collider target)
    {
        Vector3 delta = to - from;
        int count = Physics.RaycastNonAlloc(from, delta.normalized, hits, delta.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (hits[i].collider != target && !hits[i].transform.IsChildOf(transform)) return false;
        return count < hits.Length;
    }

    private bool FindDestination()
    {
        // Sweep the whole jump, including the descent, using the same feet reference as Move.
        float radius = motor.radius;
        float clearance = motor.skinWidth + .015f;
        Vector3 lower = anchor + Vector3.up * (radius + clearance);
        Vector3 upper = anchor + Vector3.up * (motor.height - radius + clearance);
        int count = Physics.OverlapCapsuleNonAlloc(lower, upper, radius + motor.skinWidth, overlaps,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == overlaps.Length) return false;
        for (int i = 0; i < count; i++)
            if (!overlaps[i].transform.IsChildOf(transform)) return false;
        if (!Supported()) return false;

        Vector3 feet = Feet;
        int firstStep = Mathf.Max(1, Mathf.CeilToInt(zone.MinimumPullLift * 10f));
        for (int step = firstStep; step <= 15; step++)
        {
            destination = anchor + Vector3.up * (motor.skinWidth + step * .1f);
            if (!ClearPath(anchor + Vector3.up * clearance, destination)) return false;
            if (ClearPath(feet, destination)) return true;
        }
        return false;
    }

    private bool ClearPath(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float radius = motor.radius;
        Vector3 upper = from + Vector3.up * (motor.height - radius);
        float sweepRadius = radius + Mathf.Max(0, motor.skinWidth - .01f);
        // Keep the lateral margin without expanding the swept foot through its supporting floor.
        Vector3 lower = from + Vector3.up * (sweepRadius + .015f);
        int count = Physics.CapsuleCastNonAlloc(lower, upper, sweepRadius, delta.normalized, hits,
            delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!hits[i].transform.IsChildOf(transform)) return false;
        return count < hits.Length;
    }

    private bool Advance(Vector3 target, float distance)
    {
        // Maintain the locked path even if the package still has residual movement.
        Vector3 end = Vector3.MoveTowards(pullPosition, target, distance);
        Vector3 start = Feet;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(start, end) / (motor.radius * .5f)));
        for (int i = 1; i <= steps; i++)
        {
            Vector3 next = Vector3.Lerp(start, end, i / (float)steps);
            motor.Move(next - Feet);
            if (Vector3.Distance(Feet, next) > .015f) return false;
        }
        pullPosition = end;
        return true;
    }

    private bool Supported()
    {
        return Physics.Raycast(anchor + Vector3.up * .12f, Vector3.down, out RaycastHit hit,
            .16f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
            hit.collider == rail && hit.normal.y > .9f && Mathf.Abs(hit.point.y - anchor.y) < .015f;
    }

    private void Land(float dt)
    {
        Vector3 delta = anchor - Feet;
        if (!Supported() || Mathf.Abs(delta.x) > .03f || Mathf.Abs(delta.z) > .03f)
        {
            Release();
            return;
        }
        float drop = Mathf.Min(pullSpeed, 6f) * dt;
        if (-delta.y > drop + motor.skinWidth + .02f)
        {
            if (!Advance(anchor, drop)) Release();
            return;
        }
        CollisionFlags flags = motor.Move(delta - Vector3.up * (motor.skinWidth + .04f));
        if ((flags & CollisionFlags.Below) != 0 && Vector3.Distance(Feet, anchor) <= motor.skinWidth + .035f)
            readyAt = Time.time + cooldown;
        Release();
    }
}
