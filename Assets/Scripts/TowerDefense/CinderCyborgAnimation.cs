using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator), typeof(GroundEnemyCombat))]
public sealed class CinderCyborgAnimation : MonoBehaviour
{
    public const string Idle = "CC19_Idle";
    public const string Walk = "CC19_Walk";
    public const string Chase = "CC19_Chase";
    public const string Left = "CC19_SwipeLeft";
    public const string Right = "CC19_SwipeRight";
    public const string Slam = "CC19_GroundSlam";
    public const float ImpactTime = 0.5f;
    public const float WalkStride = 1.48f;
    public const float ChaseStride = 2.12f;
    public const float ChaseDuration = 2f / 3f;

    Animator animator;
    GroundEnemyCombat combat;
    EnemyHealth health;
    Vector3 previousPosition;
    Transform attackTarget;
    string motion;
    bool rightNext;
    bool attacking;
    bool heavyDue;

    void Awake()
    {
        animator = GetComponent<Animator>();
        combat = GetComponent<GroundEnemyCombat>();
        health = GetComponent<EnemyHealth>();
    }

    void OnEnable()
    {
        previousPosition = transform.position;
        rightNext = false;
        heavyDue = false;
        attacking = false;
        motion = null;
        combat.AttackStarted += BeginAttack;
    }

    void OnDisable()
    {
        combat.AttackStarted -= BeginAttack;
        attackTarget = null;
    }

    void BeginAttack(Transform target)
    {
        // TODO(确认): 默认两次交替轻击接一次重击。
        if (heavyDue) PlayHeavyAttack();
        else PlayLightAttack();
        attackTarget = target;
    }

    public void PlayLightAttack()
    {
        Attack(rightNext ? Right : Left);
        heavyDue = rightNext;
        rightNext = !rightNext;
    }

    public void PlayHeavyAttack()
    {
        heavyDue = false;
        Attack(Slam);
    }

    void Attack(string clip)
    {
        attackTarget = null;
        attacking = true;
        motion = clip;
        animator.speed = health.AttackSpeedMultiplier;
        animator.CrossFadeInFixedTime("Base Layer." + clip, 0.08f, 0, 0f);
    }

    void LateUpdate()
    {
        float distance = Vector3.Distance(previousPosition, transform.position);
        previousPosition = transform.position;
        if (Time.deltaTime <= 0f) return;

        if (attacking)
        {
            animator.speed = health.AttackSpeedMultiplier;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool cancelled = attackTarget && (!combat.IsAttacking || combat.CurrentTarget != attackTarget);
            if (!cancelled && (animator.IsInTransition(0) || state.normalizedTime < 1f)) return;
            attacking = false;
            attackTarget = null;
        }

        float speed = distance / Time.deltaTime;
        bool chase = combat.IsTargetingPlayer;
        string next = speed < 0.01f ? Idle : chase ? Chase : Walk;
        animator.speed = next == Idle ? 1f : speed * (chase ? ChaseDuration / ChaseStride : 1f / WalkStride);
        if (motion == next) return;
        animator.CrossFadeInFixedTime("Base Layer." + next, 0.12f, 0, 0f);
        motion = next;
    }
}
