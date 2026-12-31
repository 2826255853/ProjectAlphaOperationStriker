using UnityEngine;

/// <summary>Flies to a presentation cue or intercepts a live trap projectile.</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class TF04AirMissile : MonoBehaviour
{
    public const float Length = 1.52f;
    [SerializeField] private Transform fins;
    [SerializeField] private GameObject motor;
    [SerializeField] private ParticleSystem wake;
    [SerializeField] private TF04GroundMissileBurst ignition, airburst;

    private readonly RaycastHit[] hits = new RaycastHit[8];
    private Transform owner;
    private AudioSource rush;
    private Vector3 start, axis, target, finScale;
    private float age, duration, arrival;
    private bool paused;
    private const float ExitTime = .105f;
    private const float IgniteTime = .16f;
    private const float CombatIgniteTime = .08f;
    private const float CombatSpeed = 180f;
    private const float CombatLifetime = 1f;
    private const float FuseRadius = 1f;
    private const float InterceptionDamage = 5f;

    private bool interceptor;
    private int launchFrame;
    private TrapAirborneProjectile interceptionTarget;
    private Vector3 combatOrigin, lastTargetPosition;

    public void Launch(Transform launcher, Vector3 point)
    {
        PrepareLaunch(launcher);
        target = point;
        duration = Mathf.Max(.12f, Vector3.Distance(ExitPoint, point) / 52f);
        arrival = IgniteTime + duration;
    }

    internal void LaunchInterceptor(Transform launcher, TrapAirborneProjectile projectile)
    {
        PrepareLaunch(launcher);
        interceptor = true;
        launchFrame = Time.frameCount;
        interceptionTarget = projectile;
        projectile.AssignedInterceptor = this;
        combatOrigin = launcher.position;
        lastTargetPosition = projectile.transform.position;
    }

    private void PrepareLaunch(Transform launcher)
    {
        owner = launcher;
        start = transform.position;
        axis = transform.forward;
        finScale = fins.localScale;
        SetSpan(.27f);
        rush = GetComponent<AudioSource>();
    }

    private Vector3 ExitPoint => start + axis * (Length + 1.1f);

    private Vector3 Position(float time)
    {
        if (time <= IgniteTime) return Vector3.Lerp(start, ExitPoint, time / IgniteTime);
        float t = Mathf.Clamp01((time - IgniteTime) / duration);
        Vector3 bend = ExitPoint + axis * Mathf.Min(duration * 14f, 9f);
        return Vector3.Lerp(Vector3.Lerp(ExitPoint, bend, t), Vector3.Lerp(bend, target, t), t);
    }

    private void Update()
    {
        if (!rush) return;
        if (paused != (Time.timeScale == 0f))
        {
            paused = !paused;
            if (paused) rush.Pause();
            else rush.UnPause();
        }

        if (paused || interceptor) return;
        float end = Mathf.Min(age + Time.deltaTime, arrival);
        while (age < end)
        {
            // Sample the bend and the ignition cue even when a frame spans the whole exit.
            float limit = age < IgniteTime ? Mathf.Min(end, IgniteTime) : end;
            age = Mathf.Min(limit, age + .016f);
            if (!MoveTo(Position(age))) return;
            if (age >= IgniteTime) Ignite();
        }
        UpdateFlightEffects(ExitTime, IgniteTime);
        if (age >= arrival) Burst(target);
    }

    private void LateUpdate()
    {
        if (!interceptor || !rush || paused || Time.deltaTime <= 0f || launchFrame == Time.frameCount) return;
        if (!interceptionTarget || !interceptionTarget.IsTargetable)
        {
            Burst(transform.position);
            return;
        }

        Vector3 targetPosition = interceptionTarget.transform.position;
        Vector3 targetVelocity = interceptionTarget.Velocity;
        float frameStart = age;
        float end = Mathf.Min(age + Time.deltaTime, CombatLifetime);
        while (age < end)
        {
            bool ejecting = age < CombatIgniteTime;
            float nextAge = ejecting ? Mathf.Min(end, CombatIgniteTime) : end;
            Vector3 targetStart = Vector3.Lerp(lastTargetPosition, targetPosition, (age - frameStart) / Time.deltaTime);
            Vector3 targetEnd = Vector3.Lerp(lastTargetPosition, targetPosition, (nextAge - frameStart) / Time.deltaTime);
            Vector3 next = ejecting
                ? Vector3.Lerp(start, ExitPoint, nextAge / CombatIgniteTime)
                : InterceptStep(targetStart, targetVelocity, nextAge - age);
            if (!SweepInterceptor(next, targetStart, targetEnd)) return;
            age = nextAge;
            if (age >= CombatIgniteTime) Ignite();
        }

        lastTargetPosition = targetPosition;
        UpdateFlightEffects(CombatIgniteTime * (ExitTime / IgniteTime), CombatIgniteTime);
        if (age >= CombatLifetime) Burst(transform.position);
    }

    private Vector3 InterceptStep(Vector3 targetPosition, Vector3 velocity, float deltaTime)
    {
        Vector3 origin = transform.position;
        MissileAimSolver.TrySolveIntercept(origin, targetPosition, velocity, CombatSpeed, out Vector3 aim, out _);
        // Continue through the lead point so the fuse can sweep the target's motion over the full frame.
        Vector3 direction = (aim - origin).normalized;
        return origin + direction * (CombatSpeed * deltaTime);
    }

    private bool SweepInterceptor(Vector3 next, Vector3 targetStart, Vector3 targetEnd)
    {
        const float rangeSquared = TF04AirMissileEffects.CombatRange * TF04AirMissileEffects.CombatRange;
        Vector3 origin = transform.position;
        Vector3 delta = next - origin;
        float limit = 1f;
        bool reachedLimit = (next - combatOrigin).sqrMagnitude >= rangeSquared;
        if (reachedLimit)
        {
            Vector3 offset = origin - combatOrigin;
            float along = Vector3.Dot(offset, delta.normalized);
            float distance = -along + Mathf.Sqrt(Mathf.Max(0f, along * along + rangeSquared - offset.sqrMagnitude));
            limit = delta.sqrMagnitude > 0f ? Mathf.Clamp01(distance / delta.magnitude) : 0f;
        }

        float contact = FuseContact(origin - targetStart, delta - (targetEnd - targetStart));
        bool intercept = contact <= limit &&
            (Vector3.Lerp(targetStart, targetEnd, contact) - combatOrigin).sqrMagnitude <= rangeSquared;
        if (!MoveTo(origin + delta * (intercept ? contact : limit))) return false;
        if (intercept) interceptionTarget.TakeDamage(InterceptionDamage);
        if (!intercept && !reachedLimit) return true;

        Burst(transform.position);
        return false;
    }

    // First entry into the fuse sphere in target-relative coordinates.
    private static float FuseContact(Vector3 offset, Vector3 delta)
    {
        float outside = offset.sqrMagnitude - FuseRadius * FuseRadius;
        if (outside <= 0f) return 0f;
        float lengthSquared = delta.sqrMagnitude;
        float toward = -Vector3.Dot(offset, delta);
        float discriminant = toward * toward - lengthSquared * outside;
        if (lengthSquared <= 1e-8f || toward <= 0f || discriminant < 0f) return float.PositiveInfinity;
        return (toward - Mathf.Sqrt(discriminant)) / lengthSquared;
    }

    private bool MoveTo(Vector3 next)
    {
        Vector3 origin = transform.position;
        Vector3 delta = next - origin;
        if (delta.sqrMagnitude <= 1e-10f) return true;
        float distance = delta.magnitude;
        Vector3 direction = delta / distance;
        if (TF04GroundMissileEffects.FirstSurface(origin, direction, distance, owner, hits, out RaycastHit hit))
        {
            Burst(hit.point);
            return false;
        }
        transform.SetPositionAndRotation(next, Quaternion.FromToRotation(transform.forward, direction) * transform.rotation);
        return true;
    }

    private void Ignite()
    {
        if (motor.activeSelf) return;
        motor.SetActive(true);
        Instantiate(ignition, motor.transform.position, transform.rotation).Play();
        rush.Play();
    }

    private void UpdateFlightEffects(float exitTime, float ignitionTime)
    {
        SetSpan(Mathf.SmoothStep(.27f, 1f, Mathf.InverseLerp(exitTime, ignitionTime, age)));
        rush.pitch = Mathf.Lerp(.8f, 1.13f, (age - ignitionTime) / .32f);
    }

    private void SetSpan(float span) =>
        fins.localScale = Vector3.Scale(finScale, new Vector3(span, span, 1f));

    private void Burst(Vector3 point)
    {
        ReleaseTarget();
        Instantiate(airburst, point, transform.rotation).Play();
        if (motor.activeSelf)
        {
            wake.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            wake.transform.SetParent(null, true);
            Destroy(wake.gameObject, wake.main.startLifetime.constantMax + .1f);
        }
        Destroy(gameObject);
    }

    private void OnDisable() => ReleaseTarget();

    private void ReleaseTarget()
    {
        if (interceptionTarget && interceptionTarget.AssignedInterceptor == this)
            interceptionTarget.AssignedInterceptor = null;
        interceptionTarget = null;
    }
}
