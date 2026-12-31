using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(GroundEnemyCombat))]
public sealed class RiftbackAnimation : MonoBehaviour, IEnemyPoolResettable
{
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Walk = Animator.StringToHash("Base Layer.Walk");
    private static readonly int HornRam = Animator.StringToHash("Base Layer.HornRam");
    private static readonly int FangBite = Animator.StringToHash("Base Layer.FangBite");
    private static readonly int GroundSlam = Animator.StringToHash("Base Layer.GroundSlam");

    public const float WalkReferenceSpeed = 2.5f;

    [SerializeField] private Animator animator;
    [SerializeField] private Transform slamRoot;

    private GroundEnemyCombat combat;
    private EnemyHealth health;
    private Vector3 previousPosition;
    private Transform attackTarget;
    private int state;
    private bool useHornRam;
    private float slamTravel;

    private void Awake()
    {
        combat = GetComponent<GroundEnemyCombat>();
        health = GetComponent<EnemyHealth>();
    }

    private void OnEnable()
    {
        ResetPresentationState();
        if (combat != null) combat.AttackStarted += PlayAttack;
    }

    private void OnDisable()
    {
        if (combat != null) combat.AttackStarted -= PlayAttack;
        attackTarget = null;
        if (state == GroundSlam && animator != null && animator.isActiveAndEnabled)
            animator.Play(Idle, 0, 0f);
    }

    private void ResetPresentationState()
    {
        previousPosition = transform.position;
        useHornRam = true;
        state = 0;
        slamTravel = 0f;
        attackTarget = null;
    }

    public void ResetForPool() => ResetPresentationState();

    [ContextMenu("预览绯甲角兽咆哮扑地")]
    public void PlayGroundSlam()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || !slamRoot || !animator.isActiveAndEnabled
            || health.IsDead || state == GroundSlam || combat.IsAttacking) return;

        attackTarget = null;
        slamTravel = 0f;
        state = GroundSlam;
        animator.speed = health.AttackSpeedMultiplier;
        animator.CrossFadeInFixedTime(GroundSlam, 0.1f, 0, 0f);
    }

    private bool UpdateGroundSlam()
    {
        animator.speed = health.AttackSpeedMultiplier;
        AnimatorStateInfo playing = animator.GetCurrentAnimatorStateInfo(0);
        if (playing.fullPathHash != GroundSlam) return animator.IsInTransition(0);

        // The clip stores cumulative travel. Transfer each delta to the actor once.
        float travel = transform.InverseTransformPoint(slamRoot.position).z;
        transform.position += transform.TransformVector(Vector3.forward * (travel - slamTravel));
        slamRoot.localPosition = Vector3.zero;
        slamTravel = travel;
        previousPosition = transform.position;
        return playing.normalizedTime < 1f;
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
        if (state == GroundSlam && UpdateGroundSlam()) return;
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
        // A blend out of the translated final pose would apply part of the stride again.
        if (state == GroundSlam)
            animator.Play(nextState, 0, 0f);
        else
            animator.CrossFadeInFixedTime(nextState, 0.1f, 0, 0f);
        state = nextState;
    }
}
