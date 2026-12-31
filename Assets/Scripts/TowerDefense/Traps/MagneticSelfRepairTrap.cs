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
    private MagneticSelfRepairPresentation presentation;
    private float nextPulse;
    private float repairAt;
    private bool operational;

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        presentation = GetComponent<MagneticSelfRepairPresentation>();
    }

    private void OnDisable()
    {
        operational = false;
        presentation.SetRepairing(false);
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
            if (enemy.IsDead || !enemy.IsTargetable || TrapSplashTargetFilter.IsFlying(enemy)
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
