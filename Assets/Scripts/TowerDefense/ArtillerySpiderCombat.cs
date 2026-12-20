using UnityEngine;

[RequireComponent(typeof(EnemyHealth), typeof(MonsterPathFollower))]
public sealed class ArtillerySpiderCombat : MonoBehaviour, IEnemyPoolResettable
{
    [SerializeField, Min(0f)] private float detectionRange = 20f;
    [SerializeField, Min(0f)] private float terminalRange = 5f;
    [SerializeField, Min(0f)] private float splashRadius = 0.75f;
    [SerializeField, Min(0f)] private float damage = 2f;
    [SerializeField, Min(0.01f)] private float attackCooldown = 2f;
    [SerializeField] private Transform cannon;
    [SerializeField] private ArtillerySpiderPresentation presentation;

    private readonly Collider[] overlap = new Collider[64];
    private MonsterPathFollower follower;
    private EnemyHealth health;
    private Transform target;
    private PlayerHealth targetPlayer;
    private TrapInstance targetTrap;
    private float cooldown;
    private float firePause;

    public Transform CurrentTarget => target;
    public float CooldownRemaining => cooldown;

    private void Awake()
    {
        follower = GetComponent<MonsterPathFollower>();
        health = GetComponent<EnemyHealth>();
    }

    public void ResetForPool()
    {
        target = null;
        targetPlayer = null;
        targetTrap = null;
        cooldown = 0f;
        firePause = 0f;
        if (follower != null) follower.CombatMovementPaused = false;
    }

    private void Update()
    {
        if (health.IsDead || follower.IsFlying || follower.HasArrived || !follower.IsInitialized)
        {
            follower.CombatMovementPaused = false;
            return;
        }

        cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        firePause = Mathf.Max(0f, firePause - Time.deltaTime);
        if (!IsValidTarget()) SelectTarget();
        if (target == null)
        {
            follower.CombatMovementPaused = firePause > 0f;
            return;
        }

        Vector3 aim = TargetPoint();
        Vector3 direction = aim - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction), 360f * Time.deltaTime);
        if (cannon != null)
        {
            Vector3 cannonDirection = aim - cannon.position;
            cannon.rotation = Quaternion.RotateTowards(cannon.rotation,
                Quaternion.LookRotation(cannonDirection), 120f * Time.deltaTime);
        }

        bool terminal = PlanarDistance(transform.position, target.position) <= terminalRange;
        follower.CombatMovementPaused = terminal || firePause > 0f;
        if (cooldown > 0f || firePause > 0f) return;

        cooldown = attackCooldown;
        firePause = 0.35f;
        follower.CombatMovementPaused = true;
        if (presentation != null) presentation.Fire(aim);
        ApplySplash(aim);
    }

    private bool IsValidTarget()
    {
        if (targetPlayer != null)
            return targetPlayer.isActiveAndEnabled && !targetPlayer.IsDead
                && PlanarDistance(transform.position, targetPlayer.FeetPosition) <= detectionRange;
        return targetTrap != null && targetTrap.isActiveAndEnabled && !targetTrap.IsDestroyed
            && targetTrap.CanBeTargetedByEnemies
            && PlanarDistance(transform.position, targetTrap.transform.position) <= detectionRange;
    }

    private void SelectTarget()
    {
        target = null;
        targetPlayer = null;
        targetTrap = null;
        float bestDistance = detectionRange;
        PlayerHealth player = PlayerHealth.Instance;
        if (player != null && player.isActiveAndEnabled && !player.IsDead)
        {
            float distance = PlanarDistance(transform.position, player.FeetPosition);
            if (distance <= bestDistance)
            {
                bestDistance = distance;
                target = player.transform;
                targetPlayer = player;
            }
        }
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (trap == null || !trap.isActiveAndEnabled || trap.IsDestroyed || !trap.CanBeTargetedByEnemies)
                continue;
            float distance = PlanarDistance(transform.position, trap.transform.position);
            if (distance > bestDistance) continue;
            bestDistance = distance;
            target = trap.transform;
            targetTrap = trap;
            targetPlayer = null;
        }
    }

    private Vector3 TargetPoint() => targetPlayer != null ? targetPlayer.FeetPosition + Vector3.up
        : targetTrap != null ? targetTrap.transform.position : target.position;

    private void ApplySplash(Vector3 point)
    {
        int count = Physics.OverlapSphereNonAlloc(point, splashRadius, overlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Collider hit = overlap[i];
            if (hit == null || hit.transform.root == transform) continue;
            PlayerHealth player = hit.GetComponentInParent<PlayerHealth>();
            if (player != null && !player.IsDead)
            {
                player.TakeDamage(damage, transform.position);
                continue;
            }
            TrapInstance trap = hit.GetComponentInParent<TrapInstance>();
            if (trap != null && !trap.IsDestroyed && trap.CanBeTargetedByEnemies)
                trap.TakeDamageFrom(damage, transform.position);
        }
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f;
        b.y = 0f;
        return Vector3.Distance(a, b);
    }
}

