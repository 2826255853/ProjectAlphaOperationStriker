using System.Collections.Generic;
using UnityEngine;

/// <summary>The pivot follows the nose, so a hit stops at the surface even on a slow frame.</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class TF04GroundMissile : MonoBehaviour
{
    [SerializeField] private Transform fins;
    [SerializeField] private ParticleSystem wake;
    [SerializeField] private TF04GroundMissileBurst impact;
    [SerializeField, Min(1f)] private float maxHealth = 5f;
    public const float Length = 1.592f;
    private const float Speed = 100f;
    private const float LevelFlightDistance = 5f;
    private const float BlastRadius = 5f;
    private const float PeakDamage = 100f;
    private const int DiveSamples = 32;
    private const int AimNode = DiveSamples + 1;

    private Transform owner;
    private TrapInstance target;
    private EnemyHealth health;
    private CapsuleCollider hitbox;
    private readonly Vector3[] route = new Vector3[AimNode + 2];
    private int nextNode;
    private float travelled;
    private AudioSource rush;
    private bool combat;
    private bool finished;
    private bool paused;
    private Vector3 finScale;
    private readonly RaycastHit[] hits = new RaycastHit[8];

    public void Launch(Transform launcher, Vector3 point, TrapInstance selectedTrap = null)
    {
        owner = launcher;
        target = selectedTrap;
        combat = selectedTrap != null;
        BuildRoute(point);
        if (combat) EnableInterception();
        if (fins)
        {
            finScale = fins.localScale;
            SetSpan(.32f);
        }
        rush = GetComponent<AudioSource>();
        rush.Play();
    }

    private void BuildRoute(Vector3 point)
    {
        Vector3 axis = transform.forward;
        Vector3 horizontal = Vector3.ProjectOnPlane(axis, Vector3.up).normalized;
        if (horizontal == Vector3.zero) horizontal = Vector3.forward;
        route[0] = transform.position + axis * Length;
        Vector3 exit = route[1] = route[0] + horizontal * LevelFlightDistance;

        // Match the horizontal exit tangent and end vertically over the aim point.
        float reach = Vector3.ProjectOnPlane(point - exit, Vector3.up).magnitude;
        Vector3 bend = exit + horizontal * Mathf.Clamp(reach * .3f, 2f, 12f);
        float approachHeight = Mathf.Clamp(reach * .22f, 6f, 12f);
        Vector3 aboveTarget = point + Vector3.up * (approachHeight + Mathf.Max(0f, exit.y - point.y));
        for (int i = 1; i <= DiveSamples; i++)
        {
            float t = (float)i / DiveSamples;
            Vector3 a = Vector3.Lerp(exit, bend, t);
            Vector3 b = Vector3.Lerp(bend, aboveTarget, t);
            Vector3 c = Vector3.Lerp(aboveTarget, point, t);
            route[i + 1] = Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);
        }
        // If the trap was sold or destroyed in flight, continue down to the next physical surface.
        route[AimNode + 1] = point - Vector3.up * 25f;
    }

    private void EnableInterception()
    {
        hitbox = gameObject.AddComponent<CapsuleCollider>();
        hitbox.direction = 2;
        hitbox.center = Vector3.back * (Length * .5f);
        hitbox.radius = .25f;
        hitbox.height = Length;
        health = gameObject.AddComponent<EnemyHealth>();
        health.SetMaxHealth(maxHealth);
        health.ResetHealth();
        health.Died += Intercepted;

        // Share the anti-air target interface without registering a wave spawn or a kill reward.
        gameObject.AddComponent<EnemyInstance>().MonsterType = MonsterType.Flying;
    }

    private void Update()
    {
        if (!rush || finished) return;
        if (combat && BossEntranceCinematicState.IsPlaying)
        {
            Finish(transform.position, -transform.forward, false);
            return;
        }
        if (paused != (Time.timeScale == 0f))
        {
            paused = !paused;
            if (paused) rush.Pause();
            else rush.UnPause();
        }
        if (!paused) Advance(Speed * Time.deltaTime);
    }

    private void Advance(float step)
    {
        // Spend distance along each segment so both motion and the collision sweep follow the same curve.
        while (step > 0f)
        {
            Vector3 start = transform.position;
            Vector3 delta = route[nextNode] - start;
            float distance = delta.magnitude;
            float movement = Mathf.Min(step, distance);
            bool reachedNode = step >= distance;
            if (distance > 0f)
            {
                Vector3 direction = delta / distance;
                if (TF04GroundMissileEffects.FirstSurface(start, direction, movement, owner, hits,
                        out RaycastHit hit, combat))
                {
                    Strike(hit.point, hit.normal, hit.collider.GetComponentInParent<TrapInstance>(), start);
                    return;
                }
                Vector3 next = reachedNode ? route[nextNode] : start + direction * movement;
                // Transport the previous frame to retain roll through the vertical dive.
                Quaternion turn = Quaternion.FromToRotation(transform.forward, direction);
                transform.SetPositionAndRotation(next, turn * transform.rotation);
            }

            travelled += movement;
            step -= movement;
            if (!reachedNode) break;
            if (nextNode == AimNode && (!combat || StillAtAimPoint()))
            {
                Strike(route[AimNode], Vector3.up, target, start);
                return;
            }
            if (++nextNode == route.Length)
            {
                Finish(transform.position, -transform.forward, false);
                return;
            }
        }
        if (fins) SetSpan(Mathf.SmoothStep(.32f, 1f, (travelled - Length) / LevelFlightDistance));
        rush.pitch = Mathf.Lerp(.86f, 1.22f, (float)nextNode / AimNode);
    }

    private bool StillAtAimPoint() => target && target.isActiveAndEnabled && !target.IsDestroyed
        && (target.transform.position - route[AimNode]).sqrMagnitude < .0001f;

    private void SetSpan(float span) =>
        fins.localScale = new Vector3(finScale.x * span, finScale.y * span, finScale.z);

    private void Intercepted(EnemyHealth _) => Finish(transform.position, -transform.forward, true);

    private void Strike(Vector3 point, Vector3 normal, TrapInstance directHit, Vector3 approach)
    {
        Finish(point, normal, true);
        if (!combat) return;

        // Damage callbacks can destroy traps and remove them from the active collection.
        foreach (TrapInstance trap in new List<TrapInstance>(TrapInstance.ActiveTraps))
        {
            if (!trap || !trap.isActiveAndEnabled || trap.IsDestroyed || !trap.CanTakeSelfDestructBlastDamage) continue;
            float amount = trap == directHit ? PeakDamage : DamageAt(point, trap.transform.position);
            if (amount > 0f) trap.TakeDamageFrom(amount, approach);
        }
        PlayerHealth player = PlayerHealth.Instance;
        if (player && player.isActiveAndEnabled && !player.IsDead)
            player.TakeDamage(DamageAt(point, player.FeetPosition + Vector3.up), point);
    }

    private static float DamageAt(Vector3 epicentre, Vector3 point) =>
        PeakDamage * Mathf.Clamp01(1f - Vector3.Distance(epicentre, point) / BlastRadius);

    private void Finish(Vector3 point, Vector3 normal, bool showImpact)
    {
        if (finished) return;
        finished = true;
        if (hitbox) hitbox.enabled = false;
        if (health)
        {
            health.Died -= Intercepted;
            health.SetProtected(true);
        }
        if (showImpact && impact)
            Instantiate(impact, point + normal * .035f, Quaternion.LookRotation(normal)).Play();
        if (wake)
        {
            wake.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            wake.transform.SetParent(null, true);
            Destroy(wake.gameObject, wake.main.startLifetime.constantMax + .1f);
        }
        Destroy(gameObject);
    }
}
