using System;
using UnityEngine;

/// <summary>Fixed-direction plasma with swept contacts and categorized electric damage.</summary>
[DisallowMultipleComponent]
public sealed class PlasmaProjectile : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float hitRadius = 0.1f;
    private Vector3 direction;
    private float speed, maxRange, directDamage, splashDamage, splashRadius;
    private Transform owner;
    private TrapInstance ownerTrap;
    private bool initialized;
    public float TravelledDistance { get; private set; }
    public bool HasImpacted { get; private set; }
    public Vector3 Direction => direction;

    public void Initialize(Vector3 flightDirection, float flightSpeed, float range,
        float direct, float splash, float radius, Transform source)
    {
        direction = flightDirection.normalized;
        speed = Mathf.Max(0.01f, flightSpeed);
        maxRange = Mathf.Max(0.01f, range);
        directDamage = Mathf.Max(0f, direct);
        splashDamage = Mathf.Max(0f, splash);
        splashRadius = Mathf.Max(0f, radius);
        owner = source;
        ownerTrap = source != null ? source.GetComponentInParent<TrapInstance>() : null;
        TravelledDistance = 0f;
        HasImpacted = false;
        initialized = true;
    }

    private void Update() => Advance(Time.deltaTime);

    public void Advance(float deltaTime)
    {
        if (!initialized || HasImpacted || deltaTime <= 0f) return;
        float step = Mathf.Min(speed * deltaTime, maxRange - TravelledDistance);
        Vector3 start = transform.position;
        float nearest = step;
        bool hit = false;
        EnemyInstance direct = null;
        foreach (RaycastHit contact in TrapCombatSweep.SphereCast(start, hitRadius, direction, step))
        {
            if (IgnoreObstacle(contact.collider, owner) || contact.distance > nearest) continue;
            nearest = contact.distance;
            hit = true;
        }
        var enemies = EnemyInstance.ActiveSnapshot;
        Ray path = new Ray(start, direction);
        foreach (EnemyInstance enemy in enemies)
        {
            if (!IsEligible(enemy)) continue;
            Bounds bounds = enemy.AimBounds;
            bounds.Expand(hitRadius * 2f);
            float distance = 0f;
            if (!bounds.Contains(start) && !bounds.IntersectRay(path, out distance)) continue;
            if (distance > nearest) continue;
            nearest = distance;
            direct = enemy;
            hit = true;
        }
        transform.position = start + direction * nearest;
        TravelledDistance += nearest;
        if (hit) Impact(direct, enemies);
        else if (TravelledDistance + 0.0001f >= maxRange) Remove();
    }

    private void Impact(EnemyInstance direct, ReadOnlySpan<EnemyInstance> enemies)
    {
        HasImpacted = true;
        // Snapshot before applying damage: a kill may disable or destroy its instance.
        foreach (EnemyInstance enemy in enemies)
        {
            if (!IsLivingEnemy(enemy)) continue;
            bool primary = enemy == direct;
            if (!primary && (AimPosition(enemy) - transform.position).sqrMagnitude > splashRadius * splashRadius) continue;
            EnemyHealth health = enemy.Health;
            if (!primary && !TrapSplashTargetFilter.Allows(ownerTrap, health)) continue;
            health.TakeDamage(primary ? directDamage : splashDamage, DamageType.Electric);
        }
        Remove();
    }

    public static bool IsEligible(EnemyInstance enemy)
    {
        if (!IsLivingEnemy(enemy) || enemy.MonsterType != MonsterType.Ground) return false;
        MonsterPathFollower follower = enemy.PathFollower;
        return follower != null ? !follower.IsFlying : !TrapSplashTargetFilter.IsFlying(enemy.Health);
    }

    private static bool IsLivingEnemy(EnemyInstance enemy)
    {
        if (enemy == null || !enemy.isActiveAndEnabled || enemy.Resolution != EnemyInstance.ResolutionState.Alive)
            return false;
        EnemyHealth health = enemy.Health;
        return health != null && !health.IsDead && health.IsTargetable;
    }

    public static Vector3 AimPosition(EnemyInstance enemy) => enemy.AimBounds.center;

    private static bool IgnoreObstacle(Collider collider, Transform source)
    {
        return collider == null || collider.GetComponentInParent<EnemyInstance>() != null
            || (source != null && collider.transform.IsChildOf(source));
    }

    public static bool HasClearPath(Vector3 from, Vector3 to, Transform source)
    {
        Vector3 delta = to - from;
        foreach (RaycastHit hit in TrapCombatSweep.SphereCast(from, 0.1f, delta.normalized, delta.magnitude))
            if (!IgnoreObstacle(hit.collider, source)) return false;
        return true;
    }

    private void Remove()
    {
        initialized = false;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }
}

internal static class TrapCombatSweep
{
    private static readonly RaycastHit[] hits = new RaycastHit[32];

    // Callers consume the span before any damage or callback can run another sweep.
    internal static ReadOnlySpan<RaycastHit> SphereCast(Vector3 origin, float radius, Vector3 direction, float distance)
    {
        int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, distance,
            Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
            return Physics.SphereCastAll(origin, radius, direction, distance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
        return hits.AsSpan(0, count);
    }
}
