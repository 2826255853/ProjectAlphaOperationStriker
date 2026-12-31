using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>2x2 wall trap: delayed forward box burst, then a short recharge.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TrapInstance))]
[DefaultExecutionOrder(1000)]
public sealed class FlamethrowerTrap : MonoBehaviour
{
    public float BaseDirectDamage => directDamage;
    public float BaseBurnDps => burnDamagePerSecond;
    public enum AttackState { Ready, Delay, Spraying, Cooldown }

    // 0.01 mm absorbs floating-point roundoff at closed faces after wall rotation.
    internal const float DefaultRange = 8f;
    private const float VolumeBoundaryTolerance = 0.00001f;
    // Sub-microsecond tolerance keeps split frames on the same state boundary.
    private const double StateBoundaryTolerance = 0.0000001;

    [SerializeField, Min(0f)] private float directDamage = 20f;
    [SerializeField, Min(0.001f)] private float triggerDelay = 0.1f;
    [SerializeField, Min(0.001f)] private float sprayDuration = 2f;
    [SerializeField, Min(0.001f)] private float cooldownDuration = 1.9f;
    [SerializeField, Min(0.01f)] private float range = DefaultRange;
    [SerializeField, Min(0.01f)] private float width = 2f;
    [SerializeField, Min(0.01f)] private float height = 2f;
    [SerializeField, Min(0.01f)] private float burnDuration = 1f;
    [SerializeField, Min(0f)] private float burnDamagePerSecond = 5f;
    [SerializeField] private Transform slide, leftShield, rightShield, outlet;
    [SerializeField, HideInInspector] private Vector3 slideOpen, leftOpen, rightOpen, outletOpen;
    private bool deploying;

    private TrapInstance trap;
    private FlamethrowerFeedback feedback;
    private AttackState state;
    private double stateTime;
    private readonly HashSet<(EnemyHealth Enemy, int LeaseVersion)> hitThisBurst = new();
    private readonly List<(EnemyHealth Enemy, EnemyInstance Identity, int LeaseVersion)> attackTargets = new();
    private readonly List<Collider> bodyColliders = new List<Collider>();
    private readonly HashSet<Collider> overlaps = new HashSet<Collider>();
    private Collider[] overlapBuffer = new Collider[32];

    public AttackState State => state;
    public float Range => range;
    public Vector3 AttackVolumeSize => new Vector3(width, height, range);
    // Attack dimensions are metres, independent of model or parent scale.
    public Matrix4x4 AttackVolumeMatrix => Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
    public float TriggerDelay => triggerDelay;
    public float SprayDuration => sprayDuration;
    public float CooldownDuration => cooldownDuration;

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        feedback = GetComponent<FlamethrowerFeedback>();
        if (feedback == null) feedback = gameObject.AddComponent<FlamethrowerFeedback>();
        feedback.Bind(this);
    }

    private void OnEnable()
    {
        if (trap == null) trap = GetComponent<TrapInstance>();
        if (feedback == null)
        {
            feedback = GetComponent<FlamethrowerFeedback>();
            if (feedback == null) feedback = gameObject.AddComponent<FlamethrowerFeedback>();
        }
        feedback.Bind(this);
        state = AttackState.Ready;
        stateTime = 0f;
        hitThisBurst.Clear();
        attackTargets.Clear();
        feedback.ResetFeedback();
        trap.DeploymentStarted += BeginDeployment;
        BeginDeployment();
    }
    private void OnDisable()
    {
        if (trap != null) trap.DeploymentStarted -= BeginDeployment;
        state = AttackState.Ready;
        stateTime = 0f;
        hitThisBurst.Clear();
        feedback?.ResetFeedback();
    }
    public void ConfigureMechanism(Transform barrel, Transform left, Transform right, Transform origin)
    {
        slide = barrel;
        leftShield = left;
        rightShield = right;
        outlet = origin;
        slideOpen = transform.InverseTransformPoint(slide.position);
        leftOpen = transform.InverseTransformPoint(left.position);
        rightOpen = transform.InverseTransformPoint(right.position);
        outletOpen = transform.InverseTransformPoint(origin.position);
    }

    private void BeginDeployment()
    {
        deploying = trap.DeploymentProgress < 1f;
        SetDeploymentPose(trap.DeploymentProgress);
    }

    public void SetDeploymentPose(float progress)
    {
        if (!slide || !leftShield || !rightShield || !outlet) return;
        float closed = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.46f, progress));
        float recessed = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.34f, 0.96f, progress));
        Vector3 shieldTravel = new Vector3(0.295f, 0f, 0.155f);
        leftShield.position = transform.TransformPoint(leftOpen + shieldTravel * closed);
        shieldTravel.x = -shieldTravel.x;
        rightShield.position = transform.TransformPoint(rightOpen + shieldTravel * closed);
        Vector3 slideTravel = Vector3.back * (0.30f * recessed);
        slide.position = transform.TransformPoint(slideOpen + slideTravel);
        outlet.position = transform.TransformPoint(outletOpen + slideTravel);
    }

    private void Update()
    {
        if (deploying)
        {
            float progress = trap.DeploymentProgress;
            SetDeploymentPose(progress);
            deploying = progress < 1f;
        }
        Tick(Time.deltaTime);
    }

    public void Tick(float deltaTime)
    {
        if (!isActiveAndEnabled || trap == null || !trap.IsOperational
            || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime)) return;
        double remaining = deltaTime;
        while (remaining > StateBoundaryTolerance)
        {
            if (state == AttackState.Ready)
            {
                if (!HasTargetInRange()) return;
                // Commit this burst: losing the trigger target never cancels preheat.
                EnterState(AttackState.Delay);
            }
            double duration = StateDuration();
            double step = System.Math.Min(remaining, System.Math.Max(0d, duration - stateTime));
            if (state == AttackState.Spraying) ApplyBurstDamage();
            if (!isActiveAndEnabled || trap == null || !trap.IsOperational) return;
            stateTime += step; remaining -= step;
            if (stateTime + StateBoundaryTolerance < duration) continue;
            if (state == AttackState.Delay) EnterState(AttackState.Spraying);
            else if (state == AttackState.Spraying) EnterState(AttackState.Cooldown);
            else if (state == AttackState.Cooldown) EnterState(AttackState.Ready);
            if (!isActiveAndEnabled || trap == null || !trap.IsOperational) return;
        }
    }

    private void EnterState(AttackState next)
    {
        state = next;
        stateTime = 0d;
        feedback?.SetState(next);
        if (next == AttackState.Delay) hitThisBurst.Clear();
        // Hit at the opening boundary, even when no frame time remains after Delay.
        if (next == AttackState.Spraying) ApplyBurstDamage();
    }

    private float StateDuration() => Mathf.Max(0.001f, state == AttackState.Delay ? triggerDelay
        : state == AttackState.Spraying ? sprayDuration : cooldownDuration);

    private bool HasTargetInRange()
    {
        return CollectAttackTargets(null, attackTargets) > 0;
    }

    private void ApplyBurstDamage()
    {
        CollectAttackTargets(null, attackTargets);
        for (int i = 0; i < attackTargets.Count; i++)
        {
            var (enemy, identity, leaseVersion) = attackTargets[i];
            if (!IsLivingTarget(enemy) || (identity != null && identity.LeaseVersion != leaseVersion)
                || !hitThisBurst.Add((enemy, leaseVersion))) continue;
            // Sample on application; the independent burn retains this DPS after upgrades.
            float effectiveDirectDamage = trap.GetEffectiveDamage(directDamage);
            float effectiveBurnDps = trap.GetEffectiveDamage(burnDamagePerSecond);
            enemy.TakeDamage(effectiveDirectDamage, TrapDamageType.Fire);
            if (identity == null || identity.LeaseVersion == leaseVersion)
                FireStatusEffect.Ignite(enemy, burnDuration, effectiveBurnDps);
        }
    }

    /// <summary>Replace results with unique living targets touching the spray volume.</summary>
    public int CollectAttackTargets(List<EnemyHealth> results)
    {
        if (results == null) throw new System.ArgumentNullException(nameof(results));
        return CollectAttackTargets(results, null);
    }

    private int CollectAttackTargets(List<EnemyHealth> results,
        List<(EnemyHealth Enemy, EnemyInstance Identity, int LeaseVersion)> targets)
    {
        results?.Clear();
        targets?.Clear();
        var enemies = EnemyHealth.ActiveSnapshot;
        if (enemies.Length == 0) return 0;
        CollectBodyOverlaps();
        Matrix4x4 toLocal = AttackVolumeMatrix.inverse;
        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyHealth enemy = enemies[i];
            if (!IsLivingTarget(enemy)) continue;
            EnemyInstance identity = enemy.GetComponentInParent<EnemyInstance>();
            if (!BodyTouchesSpray(identity != null ? identity.transform : enemy.transform, toLocal)) continue;
            results?.Add(enemy);
            targets?.Add((enemy, identity, identity != null ? identity.LeaseVersion : 0));
        }
        overlaps.Clear();
        return results != null ? results.Count : targets.Count;
    }

    /// <summary>Check the enemy's body colliders, falling back to its root for collider-free targets.</summary>
    public bool IsInAttackVolume(EnemyHealth enemy)
    {
        if (!IsLivingTarget(enemy)) return false;
        EnemyInstance identity = enemy.GetComponentInParent<EnemyInstance>();
        CollectBodyOverlaps();
        bool touches = BodyTouchesSpray(identity != null ? identity.transform : enemy.transform, AttackVolumeMatrix.inverse);
        overlaps.Clear();
        return touches;
    }

    private static bool IsLivingTarget(EnemyHealth enemy) => enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead && enemy.IsTargetable;

    private void CollectBodyOverlaps()
    {
        // Authored routes move enemies by Transform in Update, before the next physics step.
        Physics.SyncTransforms();
        var physicsScene = gameObject.scene.GetPhysicsScene();
        Vector3 center = transform.position + transform.forward * (range * 0.5f);
        Vector3 halfExtents = AttackVolumeSize * 0.5f + Vector3.one * VolumeBoundaryTolerance;
        int count;
        while ((count = physicsScene.OverlapBox(center, halfExtents, overlapBuffer, transform.rotation,
            Physics.AllLayers, QueryTriggerInteraction.Ignore)) == overlapBuffer.Length)
        {
            overlapBuffer = new Collider[overlapBuffer.Length * 2];
        }
        for (int i = 0; i < count; i++) overlaps.Add(overlapBuffer[i]);
        System.Array.Clear(overlapBuffer, 0, count);
    }

    private bool BodyTouchesSpray(Transform body, Matrix4x4 toLocal)
    {
        body.GetComponentsInChildren(false, bodyColliders);
        bool hasBodyCollider = false;
        foreach (Collider collider in bodyColliders)
        {
            // Sensor triggers do not define the enemy's exposed body.
            if (!collider.enabled || collider.isTrigger) continue;
            hasBodyCollider = true;
            if (overlaps.Contains(collider)) return true;
        }
        if (hasBodyCollider) return false;

        Vector3 local = toLocal.MultiplyPoint3x4(body.position);
        return local.z >= -VolumeBoundaryTolerance && local.z <= range + VolumeBoundaryTolerance
            && Mathf.Abs(local.x) <= width * 0.5f + VolumeBoundaryTolerance
            && Mathf.Abs(local.y) <= height * 0.5f + VolumeBoundaryTolerance;
    }

    private void OnDrawGizmosSelected()
    {
        Matrix4x4 previousMatrix = Gizmos.matrix;
        Color previousColor = Gizmos.color;
        Gizmos.matrix = AttackVolumeMatrix;
        Gizmos.color = new Color(1f, 0.25f, 0.05f, 0.8f);
        Gizmos.DrawWireCube(Vector3.forward * range * 0.5f, AttackVolumeSize);
        Gizmos.DrawLine(Vector3.zero, Vector3.forward * range);
        Gizmos.matrix = previousMatrix;
        Gizmos.color = previousColor;
    }
}
