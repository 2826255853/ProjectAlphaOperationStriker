using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent, DefaultExecutionOrder(-100)]
public sealed class PlayerSkills : MonoBehaviour
{
    public TimedSkill Sprint { get; } = new TimedSkill(3f, 10f);
    public float SpeedMultiplier => isActiveAndEnabled && Sprint.Active ? 2f : 1f;
    private PlayerGrappleController grapple;
    private Vector3 movementStart;
    private int movementFrame = -1;

    private void Awake() => grapple = GetComponent<PlayerGrappleController>();

    private void Update()
    {
        if (!grapple || !grapple.CanUseSkills) return;

        if (Keyboard.current?.fKey.wasPressedThisFrame == true) Sprint.TryActivate();
        if (!Sprint.Active) return;
        movementStart = transform.position;
        movementFrame = Time.frameCount;
    }

    // FPSPlayer moves in Update. Add only its horizontal travel to the package's LateUpdate move.
    public Vector3 ExtraPackageMovement()
    {
        if (movementFrame != Time.frameCount || !grapple || !grapple.CanUseSkills)
            return Vector3.zero;
        Vector3 delta = transform.position - movementStart;
        delta.y = 0;
        return delta * (SpeedMultiplier - 1f);
    }

    private void OnDisable() => Sprint.Cancel();
}

public sealed class TimedSkill
{
    private readonly float duration;
    public float Cooldown { get; }
    private float endsAt = float.NegativeInfinity;

    public TimedSkill(float duration, float cooldown)
    {
        this.duration = duration;
        Cooldown = cooldown;
    }

    public bool Active => Time.time < endsAt;
    public float ActiveProgress => Mathf.Clamp01(1f - (endsAt - Time.time) / duration);
    public float CooldownRemaining => Mathf.Clamp(endsAt + Cooldown - Time.time, 0, Cooldown);

    public void TryActivate()
    {
        if (!Active && CooldownRemaining <= 0) endsAt = Time.time + duration;
    }

    public void Cancel()
    {
        if (Active) endsAt = Time.time;
    }
}
