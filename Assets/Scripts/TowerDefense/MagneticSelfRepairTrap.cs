using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TrapInstance), typeof(MagneticSelfRepairPresentation))]
public sealed class MagneticSelfRepairTrap : MonoBehaviour
{
    public const string TrapId = "magnetic_self_repair_turret";
    public const float Range = 8f;
    public const float PulseInterval = 0.5f;
    public const float BaseDamage = 12f;
    public const float RepairDelay = 3f;
    public const float BaseRepairPerSecond = 8f;

    private TrapInstance trap;
    private BoxCollider body;
    private MagneticSelfRepairPresentation presentation;
    private float nextPulse;
    private float repairAt;
    private bool operational;

    private static readonly HashSet<MagneticSelfRepairTrap> activeTowers = new();
    private bool HasSolidBody => body != null && body.enabled && !body.isTrigger && !trap.IsDestroyed;

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        body = GetComponent<BoxCollider>();
        presentation = GetComponent<MagneticSelfRepairPresentation>();
    }

    private void OnEnable() => activeTowers.Add(this);

    private void OnDisable()
    {
        activeTowers.Remove(this);
        operational = false;
        presentation.SetRepairing(false);
    }

    internal static bool TryGetGroundContact(TrapInstance instance, Vector3 position, out Vector3 contact)
    {
        contact = default;
        if (instance == null || !instance.TryGetComponent(out MagneticSelfRepairTrap tower) || !tower.HasSolidBody)
            return false;
        position.y = instance.transform.position.y;
        contact = tower.body.ClosestPoint(position);
        contact.y = position.y;
        return true;
    }

    internal static float LimitGroundStep(Vector3 position, Vector3 direction, float distance, Collider enemyBody)
    {
        if (activeTowers.Count == 0) return distance;
        Vector3 extents = enemyBody != null ? enemyBody.bounds.extents : Vector3.zero;
        float radius = Mathf.Max(extents.x, extents.z);
        if (enemyBody is BoxCollider enemyBox)
        {
            // A long body needs the same clearance while the unit turns.
            Vector3 halfSize = Vector3.Scale(enemyBox.size * 0.5f, enemyBox.transform.lossyScale);
            radius = new Vector2(halfSize.x, halfSize.z).magnitude;
        }
        position.y += extents.y;
        foreach (MagneticSelfRepairTrap tower in activeTowers)
        {
            if (!tower.HasSolidBody) continue;
            BoxCollider box = tower.body;
            Transform frame = box.transform;
            Vector3 scale = frame.lossyScale;
            // Sweep the ground unit's body against the oriented installation box.
            // The path follower writes transforms directly, bypassing physics movement.
            Bounds obstacle = new Bounds(box.center, box.size);
            obstacle.Expand(2f * new Vector3(radius / Mathf.Abs(scale.x),
                extents.y / Mathf.Abs(scale.y), radius / Mathf.Abs(scale.z)));
            Vector3 start = frame.InverseTransformPoint(position);
            Vector3 localDirection = frame.InverseTransformVector(direction);
            // A unit already overlapping the clearance margin can leave it.
            if (!obstacle.Contains(start)
                && obstacle.IntersectRay(new Ray(start, localDirection), out float hit))
                distance = Mathf.Min(distance, Mathf.Max(0f, hit / localDirection.magnitude - 0.01f));
        }
        return distance;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;
        if (!trap.IsOperational || trap.Definition == null)
        {
            operational = false;
            presentation.SetRepairing(false);
            return;
        }

        float now = Time.time;
        if (!operational)
        {
            operational = true;
            nextPulse = now;
            repairAt = now + RepairDelay;
        }

        if (now >= nextPulse)
        {
            nextPulse = now + PulseInterval;
            EnemyHealth target = FindTarget(out Vector3 impact);
            if (target != null)
            {
                float previousHealth = target.CurrentHealth;
                target.TakeDamage(trap.GetEffectiveDamage(BaseDamage), TrapDamageType.Energy);
                if (target.CurrentHealth < previousHealth)
                {
                    repairAt = now + RepairDelay;
                    presentation.PlayPulse(impact);
                }
            }
        }

        float repairTime = Mathf.Clamp(now - repairAt, 0f, deltaTime);
        bool restored = repairTime > 0f && trap.CurrentHealth < trap.MaxHealth
            && trap.Repair(trap.GetEffectiveRepair(BaseRepairPerSecond) * repairTime) > 0f;
        presentation.SetRepairing(restored && trap.CurrentHealth < trap.MaxHealth);
    }

    private EnemyHealth FindTarget(out Vector3 impact)
    {
        EnemyHealth closest = null;
        float closestDistance = Range * Range;
        Vector3 origin = transform.position + transform.up;
        Vector3 arcOrigin = transform.position + 1.8f * transform.up;
        impact = default;
        foreach (EnemyHealth enemy in EnemyHealth.ActiveEnemies)
        {
            if (enemy.IsDead || TrapSplashTargetFilter.IsFlying(enemy)
                || enemy.GetDamageMultiplier(DamageType.Electric) <= 0f) continue;

            Vector3 point = enemy.TryGetComponent(out Collider collider) && collider.enabled
                ? collider.bounds.center : enemy.transform.position;
            float distance = (point - origin).sqrMagnitude;
            if (distance > closestDistance || !HasClearPath(arcOrigin, point)) continue;

            closest = enemy;
            closestDistance = distance;
            impact = point;
        }
        return closest;
    }

    private bool HasClearPath(Vector3 origin, Vector3 impact)
    {
        Vector3 delta = impact - origin;
        float distance = delta.magnitude;
        if (distance <= Mathf.Epsilon) return true;

        // Solid scenery blocks arcs across walls and floors. Units can move through the arc path.
        foreach (RaycastHit hit in Physics.RaycastAll(origin, delta / distance, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider.transform.IsChildOf(transform) && !hit.collider.GetComponentInParent<EnemyHealth>())
                return false;
        }
        return true;
    }
}
