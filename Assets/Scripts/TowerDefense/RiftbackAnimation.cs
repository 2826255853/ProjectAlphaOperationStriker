using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(GroundEnemyCombat))]
public sealed class RiftbackAnimation : MonoBehaviour
{
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
    private static readonly int HornRam = Animator.StringToHash("Base Layer.HornRam");
    private static readonly int FangBite = Animator.StringToHash("Base Layer.FangBite");

    public const float WalkReferenceSpeed = 2.5f;

    [SerializeField] private Animator animator;

    private GroundEnemyCombat combat;
    private EnemyHealth health;
    private Vector3 previousPosition;
    private Transform attackTarget;
    private int state;
    private bool useHornRam;

    private void Awake()
    {
        combat = GetComponent<GroundEnemyCombat>();
        health = GetComponent<EnemyHealth>();
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
        useHornRam = true;
        state = 0;
        combat.AttackStarted += PlayAttack;
    }

    private void OnDisable()
    {
        combat.AttackStarted -= PlayAttack;
        attackTarget = null;
    }

    private void PlayAttack(Transform target)
    {
        attackTarget = target;
        state = useHornRam ? HornRam : FangBite;
        useHornRam = !useHornRam;
        animator.speed = health.AttackSpeedMultiplier;
        animator.Play(state, 0, 0f);
    }

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        float distance = (position - previousPosition).magnitude;
        previousPosition = position;

        if (attackTarget != null && combat.IsAttacking && combat.CurrentTarget == attackTarget)
        {
            AnimatorStateInfo playing = animator.GetCurrentAnimatorStateInfo(0);
            if (playing.fullPathHash != state || playing.normalizedTime < 1f)
            {
                animator.speed = health.AttackSpeedMultiplier;
                return;
            }
        }

        attackTarget = null;
        float moveSpeed = Time.deltaTime > 0f ? distance / Time.deltaTime : 0f;
        int nextState = moveSpeed > 0.01f ? Walk : Idle;
        animator.speed = nextState == Walk ? moveSpeed / WalkReferenceSpeed : 1f;
        if (state == nextState) return;
        animator.CrossFadeInFixedTime(nextState, 0.1f, 0, 0f);
        state = nextState;
    }
}
