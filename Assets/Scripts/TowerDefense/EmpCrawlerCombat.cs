using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(MonsterPathFollower), typeof(EnemyHealth))]
public sealed class EmpCrawlerCombat : MonoBehaviour, IEnemyPoolResettable
{
    private const float DetectionRadius = 10f;
    private const float CooldownSeconds = 10f;
    private static readonly int Moving = Animator.StringToHash("Moving");
    private static readonly int Fire = Animator.StringToHash("Fire");

    [SerializeField] private Animator animator;
    [SerializeField] private Transform emitter;
    [SerializeField] private Material fieldMaterial;
    [SerializeField] private Material disabledTrapMaterial;
    // TODO(确认): 命中球半径暂定 4 米，可按布防密度在预制体上调整。
    [SerializeField, Min(0.1f)] private float fieldRadius = 4f;
    [SerializeField, Min(0f)] private float animationReleaseSeconds = 46f / 30f;

    private MonsterPathFollower follower;
    private EnemyHealth health;
    private float readyAt;
    private float releaseAt;
    private bool windingUp;
    private Vector3 impactPoint;

    private void Awake()
    {
        follower = GetComponent<MonsterPathFollower>();
        health = GetComponent<EnemyHealth>();
    }

    private void OnDisable()
    {
        ResetCombatState();
    }

    public void ResetForPool()
    {
        ResetCombatState();
        impactPoint = default;
    }

    private void ResetCombatState()
    {
        windingUp = false;
        readyAt = 0f;
        releaseAt = 0f;
        if (animator)
        {
            animator.ResetTrigger(Fire);
            animator.SetBool(Moving, false);
        }
    }

    private void LateUpdate()
    {
        bool moving = follower.isActiveAndEnabled && follower.MovedThisFrame && !follower.HasArrived
            && !health.IsDead && !BossEntranceCinematicState.IsPlaying;
        animator.SetBool(Moving, moving);

        if (windingUp)
        {
            if (Time.time < releaseAt) return;
            windingUp = false;
            if (health.IsDead || BossEntranceCinematicState.IsPlaying)
            {
                animator.Play("Idle");
                return;
            }

            readyAt = Time.time + CooldownSeconds;
            EmpTrapField.Launch(gameObject.scene, emitter.position, impactPoint, fieldRadius, fieldMaterial,
                disabledTrapMaterial);
            return;
        }

        if (!moving || Time.time < readyAt) return;
        TrapInstance target = FindNearestTrap(transform.position, transform.forward);
        if (!target) return;

        impactPoint = target.transform.position;
        releaseAt = Time.time + animationReleaseSeconds;
        windingUp = true;
        animator.SetTrigger(Fire);
    }

    internal static TrapInstance FindNearestTrap(Vector3 origin, Vector3 forward)
    {
        forward.y = 0f;
        float nearestSquared = DetectionRadius * DetectionRadius;
        TrapInstance nearest = null;
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!trap || trap.IsDestroyed) continue;
            Vector3 offset = trap.transform.position - origin;
            float distanceSquared = offset.sqrMagnitude;
            if (distanceSquared > nearestSquared || Vector3.Dot(forward, offset) < 0f) continue;
            if (nearest && distanceSquared == nearestSquared) continue;
            nearest = trap;
            nearestSquared = distanceSquared;
        }
        return nearest;
    }
}
