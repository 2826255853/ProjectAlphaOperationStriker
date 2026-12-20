using System;
using System.Collections.Generic;
using UnityEngine;

public enum RedMantleState
{
    PatrolRun = 0,
    MeleeLeft = 1,
    MeleeRight = 2,
    LockWindup = 3,
    JumpSlashChase = 4,
    JumpSlashAttack = 5
}

/// <summary>
/// RedMantle 的状态机：小跑 → 贴身左右挥刀；前方 10m 扇形持续 2s 锁定 →
/// 停步双刀前摇 2s → 2 倍小跑速度沿通行网格追击并跳斩，追击 10s 或玩家离开网格后
/// 回到小跑并进入 5s 锁定冷却。动作仅预留 Animation/Animator 与事件接口。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterPathFollower), typeof(EnemyHealth))]
[DefaultExecutionOrder(-20)]
public sealed class RedMantleStateMachine : MonoBehaviour, IEnemyPoolResettable
{
    [Header("Lock-on fan")]
    [SerializeField, Min(0.1f)] private float lockDetectionRange = 10f;
    // TODO(确认): “前方扇形”暂按 120° 总张角（半角 60°）实现，可按关卡手感调整。
    [SerializeField, Range(1f, 180f)] private float lockFanHalfAngle = 60f;
    [SerializeField, Min(0f)] private float lockAcquireSeconds = 2f;
    [SerializeField, Min(0.1f)] private float lockWindupSeconds = 2f;
    [SerializeField, Min(0.1f)] private float chaseTimeoutSeconds = 10f;
    [SerializeField, Min(0f)] private float lockCooldownSeconds = 5f;
    [SerializeField, Min(1f)] private float chaseSpeedMultiplier = 2f;
    [SerializeField, Min(0f)] private float roadHeightTolerance = 0.6f;

    [Header("Melee (left / right)")]
    [SerializeField, Min(0.1f)] private float meleeRange = 1.6f;
    [SerializeField, Min(0.1f)] private float meleeDuration = 0.55f;
    [SerializeField, Min(0f)] private float meleeHitTime = 0.22f;
    [SerializeField, Min(0f)] private float meleeCooldown = 1.2f;
    [SerializeField, Min(0f)] private float attackDamage = 18f;

    [Header("Jump slash")]
    [SerializeField, Min(0.1f)] private float jumpSlashRange = 2.6f;
    [SerializeField, Min(0.1f)] private float jumpSlashDuration = 0.65f;
    [SerializeField, Min(0f)] private float jumpSlashImpactTime = 0.30f;
    [SerializeField, Min(0.1f)] private float jumpSlashHitRadius = 2.4f;
    [SerializeField, Min(0f)] private float jumpSlashCooldown = 1.0f;
    [SerializeField, Min(0.05f)] private float repathInterval = 0.25f;

    [Header("Animation reservation (optional)")]
    [SerializeField] private Animator animator;
    [SerializeField] private Animation legacyAnimation;
    [SerializeField] private string runClip = "Run";
    [SerializeField] private string meleeLeftClip = "MeleeLeft";
    [SerializeField] private string meleeRightClip = "MeleeRight";
    [SerializeField] private string lockWindupClip = "DualBladeWindup";
    [SerializeField] private string jumpSlashClip = "JumpSlash";
    [SerializeField] private string jumpSlashAirClip = "JumpSlashAir";

    private readonly List<Vector3> candidatePath = new List<Vector3>();
    private MonsterPathFollower follower;
    private EnemyHealth health;
    private RedMantleState state = RedMantleState.PatrolRun;
    private float stateTime;
    private float stateDuration;
    private float lockAccumulated;
    private float lockCooldownRemaining;
    private float chaseElapsed;
    private float nextRepathTime;
    private float meleeCooldownRemaining;
    private float jumpSlashCooldownRemaining;
    private int lastMeleeSide = 1;
    private bool attackHitApplied;
    private bool hasDamageTarget;
    private PlayerHealth playerTarget;
    private TrapInstance trapTarget;
    private bool wasInitialized;
    private float simulationTime;

    public RedMantleState State => state;
    public float StateTime => stateTime;
    public float LockAccumulatedSeconds => lockAccumulated;
    public float LockCooldownRemaining => lockCooldownRemaining;
    public float ChaseElapsedSeconds => chaseElapsed;
    public int LastMeleeSide => lastMeleeSide;
    public bool IsLockedOn => state == RedMantleState.LockWindup
        || state == RedMantleState.JumpSlashChase || state == RedMantleState.JumpSlashAttack;
    public Transform CurrentTarget => playerTarget != null ? playerTarget.transform
        : trapTarget != null ? trapTarget.transform : null;

    public event Action<RedMantleState, RedMantleState> StateChanged;
    public event Action<RedMantleState, string> AnimationRequested;
    public event Action<int> MeleeSwingStarted;
    public event Action<int> MeleeHit;
    public event Action JumpSlashStarted;
    public event Action JumpSlashImpact;

    private void Awake()
    {
        follower = GetComponent<MonsterPathFollower>();
        health = GetComponent<EnemyHealth>();
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (legacyAnimation == null) legacyAnimation = GetComponentInChildren<Animation>(true);
    }

    private void OnValidate()
    {
        lockDetectionRange = Mathf.Max(0.1f, lockDetectionRange);
        lockFanHalfAngle = Mathf.Clamp(lockFanHalfAngle, 1f, 180f);
        lockAcquireSeconds = Mathf.Max(0f, lockAcquireSeconds);
        lockWindupSeconds = Mathf.Max(0.1f, lockWindupSeconds);
        chaseTimeoutSeconds = Mathf.Max(0.1f, chaseTimeoutSeconds);
        lockCooldownSeconds = Mathf.Max(0f, lockCooldownSeconds);
        chaseSpeedMultiplier = Mathf.Max(1f, chaseSpeedMultiplier);
        meleeRange = Mathf.Max(0.1f, meleeRange);
        meleeDuration = Mathf.Max(0.1f, meleeDuration);
        meleeHitTime = Mathf.Clamp(meleeHitTime, 0f, meleeDuration);
        meleeCooldown = Mathf.Max(0f, meleeCooldown);
        jumpSlashRange = Mathf.Max(0.1f, jumpSlashRange);
        jumpSlashDuration = Mathf.Max(0.1f, jumpSlashDuration);
        jumpSlashImpactTime = Mathf.Clamp(jumpSlashImpactTime, 0f, jumpSlashDuration);
        jumpSlashHitRadius = Mathf.Max(0.1f, jumpSlashHitRadius);
        jumpSlashCooldown = Mathf.Max(0f, jumpSlashCooldown);
        repathInterval = Mathf.Max(0.05f, repathInterval);
        attackDamage = Mathf.Max(0f, attackDamage);
    }

    private void Update() => Tick(Time.deltaTime);

    private void Tick(float dt)
    {
        if (follower == null || health == null || dt <= 0f) return;
        simulationTime += dt;
        meleeCooldownRemaining = Mathf.Max(0f, meleeCooldownRemaining - dt);
        jumpSlashCooldownRemaining = Mathf.Max(0f, jumpSlashCooldownRemaining - dt);
        if (lockCooldownRemaining > 0f) lockCooldownRemaining = Mathf.Max(0f, lockCooldownRemaining - dt);

        if (!follower.IsInitialized || follower.IsFlying || follower.HasArrived || health.IsDead)
        {
            if (health != null && health.IsDead) StopMovement();
            lockAccumulated = 0f;
            wasInitialized = follower.IsInitialized;
            return;
        }
        if (!wasInitialized)
        {
            wasInitialized = true;
            follower.CombatSpeedMultiplier = 1f;
            follower.MissionMovementBlocked = false;
            follower.CombatMovementPaused = false;
        }

        stateTime += dt * Mathf.Max(0.01f, health.AttackSpeedMultiplier);
        switch (state)
        {
            case RedMantleState.PatrolRun: TickPatrol(dt); break;
            case RedMantleState.MeleeLeft:
            case RedMantleState.MeleeRight: TickMelee(dt); break;
            case RedMantleState.LockWindup: TickLockWindup(dt); break;
            case RedMantleState.JumpSlashChase: TickChase(dt); break;
            case RedMantleState.JumpSlashAttack: TickJumpSlash(dt); break;
        }
    }

    private void TickPatrol(float dt)
    {
        follower.MissionMovementBlocked = false;
        follower.CombatMovementPaused = false;
        follower.CombatSpeedMultiplier = 1f;

        PlayerHealth player = PlayerHealth.Instance;
        bool playerInFan = IsPlayerInLockFan(player, out _);
        if (playerInFan && lockCooldownRemaining <= 0f)
        {
            lockAccumulated += dt;
            if (lockAccumulated >= lockAcquireSeconds)
            {
                BeginLockOn(player);
                return;
            }
        }
        else
        {
            lockAccumulated = 0f;
        }

        if (TryBeginMelee(player)) return;
    }

    private bool TryBeginMelee(PlayerHealth player)
    {
        if (meleeCooldownRemaining > 0f) return false;
        // 玩家优先级高于陷阱：贴身玩家可打断对陷阱的挥刀选择。
        if (player != null && IsPlayerMeleeReachable(player))
        {
            playerTarget = player;
            trapTarget = null;
            BeginMelee();
            return true;
        }

        TrapInstance nearest = FindNearestMeleeTrap();
        if (nearest != null)
        {
            playerTarget = null;
            trapTarget = nearest;
            BeginMelee();
            return true;
        }
        return false;
    }

    private void BeginMelee()
    {
        hasDamageTarget = true;
        attackHitApplied = false;
        lastMeleeSide = -lastMeleeSide;
        bool left = lastMeleeSide < 0;
        follower.MissionMovementBlocked = true;
        follower.CombatMovementPaused = true;
        // 贴身挥刀面向目标，避免沿用行进方向导致攻击背对玩家。
        FaceTowardsImmediately(CurrentTargetPosition());
        SetState(left ? RedMantleState.MeleeLeft : RedMantleState.MeleeRight, meleeDuration,
            left ? meleeLeftClip : meleeRightClip);
        MeleeSwingStarted?.Invoke(lastMeleeSide);
    }

    private void TickMelee(float dt)
    {
        Vector3 targetPosition = CurrentTargetPosition();
        FaceTowards(targetPosition, 720f, dt);
        if (!attackHitApplied && stateTime >= meleeHitTime)
        {
            attackHitApplied = true;
            ApplyMeleeDamage();
            MeleeHit?.Invoke(lastMeleeSide);
        }
        if (stateTime < stateDuration) return;
        meleeCooldownRemaining = meleeCooldown;
        playerTarget = null;
        trapTarget = null;
        hasDamageTarget = false;
        follower.MissionMovementBlocked = false;
        follower.CombatMovementPaused = false;
        SetState(RedMantleState.PatrolRun, 0f, runClip, false);
    }

    private void ApplyMeleeDamage()
    {
        if (!hasDamageTarget) return;
        if (playerTarget != null && IsPlayerMeleeReachable(playerTarget))
            playerTarget.TakeDamage(attackDamage, transform.position);
        else if (trapTarget != null && CanMeleeTrap(trapTarget))
            trapTarget.TakeDamageFrom(attackDamage, transform.position);
    }

    private void BeginLockOn(PlayerHealth player)
    {
        playerTarget = player;
        trapTarget = null;
        lockAccumulated = 0f;
        hasDamageTarget = false;
        attackHitApplied = false;
        // 锁定前摇必须立即停止沿任务路线或战斗路径前进。
        follower.MissionMovementBlocked = true;
        follower.CombatMovementPaused = true;
        follower.CombatSpeedMultiplier = 1f;
        FaceTowardsImmediately(player.FeetPosition);
        SetState(RedMantleState.LockWindup, lockWindupSeconds, lockWindupClip);
    }

    private void TickLockWindup(float dt)
    {
        if (!IsValidPlayerTarget(playerTarget))
        {
            EndLockOn();
            return;
        }
        FaceTowards(playerTarget.FeetPosition, 720f, dt);
        if (stateTime < stateDuration) return;
        chaseElapsed = 0f;
        nextRepathTime = 0f;
        follower.CombatMovementPaused = false;
        follower.MissionMovementBlocked = false;
        follower.CombatSpeedMultiplier = chaseSpeedMultiplier;
        if (!TryBuildChasePath(playerTarget, out _))
        {
            EndLockOn();
            return;
        }
        SetState(RedMantleState.JumpSlashChase, 0f, runClip, false);
    }

    private void TickChase(float dt)
    {
        chaseElapsed += dt;
        if (chaseElapsed > chaseTimeoutSeconds || !IsPlayerOnTraversalGrid(playerTarget)
            || !IsValidPlayerTarget(playerTarget))
        {
            EndLockOn();
            return;
        }

        float distance = PlanarDistance(transform.position, playerTarget.FeetPosition);
        // 目标已经足够近时直接进入跳斩；否则按节流间隔重新在怪物通行网格上寻路。
        if (distance <= jumpSlashRange && jumpSlashCooldownRemaining <= 0f)
        {
            BeginJumpSlash();
            return;
        }

        if (simulationTime >= nextRepathTime)
        {
            nextRepathTime = simulationTime + repathInterval;
            if (!TryBuildChasePath(playerTarget, out _))
            {
                EndLockOn();
                return;
            }
        }
    }

    private void BeginJumpSlash()
    {
        playerTarget = playerTarget != null ? playerTarget : PlayerHealth.Instance;
        follower.CombatMovementPaused = true;
        attackHitApplied = false;
        hasDamageTarget = playerTarget != null;
        SetState(RedMantleState.JumpSlashAttack, jumpSlashDuration, jumpSlashClip);
        JumpSlashStarted?.Invoke();
    }

    private void TickJumpSlash(float dt)
    {
        chaseElapsed += dt;
        if (chaseElapsed > chaseTimeoutSeconds || !IsPlayerOnTraversalGrid(playerTarget)
            || !IsValidPlayerTarget(playerTarget))
        {
            EndLockOn();
            return;
        }
        if (playerTarget != null) FaceTowards(playerTarget.FeetPosition, 720f, dt);
        if (!attackHitApplied && stateTime >= jumpSlashImpactTime)
        {
            attackHitApplied = true;
            if (hasDamageTarget && playerTarget != null
                && PlanarDistance(transform.position, playerTarget.FeetPosition) <= jumpSlashHitRadius)
                playerTarget.TakeDamage(attackDamage, transform.position);
            JumpSlashImpact?.Invoke();
        }
        if (stateTime < stateDuration) return;

        jumpSlashCooldownRemaining = jumpSlashCooldown;
        if (chaseElapsed > chaseTimeoutSeconds || !IsPlayerOnTraversalGrid(playerTarget)
            || !IsValidPlayerTarget(playerTarget))
        {
            EndLockOn();
            return;
        }
        follower.CombatMovementPaused = false;
        nextRepathTime = 0f;
        if (!TryBuildChasePath(playerTarget, out _))
        {
            EndLockOn();
            return;
        }
        SetState(RedMantleState.JumpSlashChase, 0f, runClip, false);
    }

    private void EndLockOn()
    {
        playerTarget = null;
        trapTarget = null;
        hasDamageTarget = false;
        chaseElapsed = 0f;
        lockAccumulated = 0f;
        // 追击超时或玩家脱离通行网格后，5 秒内不再锁定玩家。
        lockCooldownRemaining = lockCooldownSeconds;
        follower.CombatSpeedMultiplier = 1f;
        follower.CombatMovementPaused = false;
        follower.MissionMovementBlocked = false;
        follower.ResumeMissionPath();
        SetState(RedMantleState.PatrolRun, 0f, runClip, false);
    }

    private bool TryBuildChasePath(PlayerHealth player, out float distance)
    {
        candidatePath.Clear();
        distance = 0f;
        if (player == null) return false;
        Vector3 target = player.FeetPosition;
        MonsterPathGrid grid = follower.PathGrid;
        if (grid != null)
        {
            if (!grid.TryWorldToCell(transform.position, out Vector2Int startCell) || !grid.IsOpen(startCell)) return false;
            if (!grid.TryFindPath(transform.position, target, target - transform.position,
                    candidatePath, out bool reachedTarget) || !reachedTarget || candidatePath.Count == 0)
                return false;
        }
        else
        {
            candidatePath.Add(target);
        }
        Vector3 previous = transform.position;
        for (int i = 0; i < candidatePath.Count; i++)
        {
            distance += PlanarDistance(previous, candidatePath[i]);
            previous = candidatePath[i];
        }
        distance += PlanarDistance(previous, target);
        follower.CombatSpeedMultiplier = chaseSpeedMultiplier;
        follower.CombatMovementPaused = false;
        follower.FollowCombatPath(candidatePath);
        return true;
    }

    private bool IsPlayerInLockFan(PlayerHealth player, out float planarDistance)
    {
        planarDistance = 0f;
        if (!IsValidPlayerTarget(player) || !IsPlayerOnTraversalGrid(player)) return false;
        Vector3 delta = player.FeetPosition - transform.position;
        delta.y = 0f;
        planarDistance = delta.magnitude;
        if (planarDistance > lockDetectionRange) return false;
        if (planarDistance <= 0.001f) return true;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude <= 0.0001f) return false;
        float angle = Vector3.Angle(forward.normalized, delta / planarDistance);
        return angle <= lockFanHalfAngle;
    }

    private bool IsPlayerMeleeReachable(PlayerHealth player)
    {
        if (!IsValidPlayerTarget(player) || !IsPlayerOnTraversalGrid(player)) return false;
        return PlanarDistance(transform.position, player.FeetPosition) <= meleeRange;
    }

    private bool IsValidPlayerTarget(PlayerHealth player)
    {
        return player != null && player.isActiveAndEnabled && !player.IsDead && follower.PathGrid != null;
    }

    private bool IsPlayerOnTraversalGrid(PlayerHealth player)
    {
        if (player == null) return false;
        MonsterPathGrid grid = follower.PathGrid;
        if (grid == null) return true; // 无通行网格时按平面追击，避免直接判定脱离。
        Vector3 feet = player.FeetPosition;
        return grid.TryWorldToCell(feet, out Vector2Int cell) && grid.IsOpen(cell)
            && Mathf.Abs(feet.y - grid.CellToWorld(cell).y) <= roadHeightTolerance;
    }

    private TrapInstance FindNearestMeleeTrap()
    {
        TrapInstance nearest = null;
        float best = meleeRange;
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!CanMeleeTrap(trap)) continue;
            float distance = PlanarDistance(transform.position, TrapContact(trap));
            if (distance <= best)
            {
                best = distance;
                nearest = trap;
            }
        }
        return nearest;
    }

    private bool CanMeleeTrap(TrapInstance trap)
    {
        if (trap == null || !trap.isActiveAndEnabled || trap.IsDestroyed) return false;
        if (!trap.CanBeTargetedByEnemies) return false;
        if (trap.Definition != null && trap.Definition.WalkableFloorTrap) return false;
        Vector3 position = TrapContact(trap);
        return PlanarDistance(transform.position, position) <= meleeRange
            && Mathf.Abs(position.y - transform.position.y) <= roadHeightTolerance;
    }

    private Vector3 TrapContact(TrapInstance trap) => TrapGroundCollision.Contact(trap, transform.position);

    private Vector3 CurrentTargetPosition()
    {
        if (playerTarget != null) return playerTarget.FeetPosition;
        if (trapTarget != null) return TrapContact(trapTarget);
        return transform.position + transform.forward;
    }

    private void FaceTowards(Vector3 worldPosition, float degreesPerSecond, float dt)
    {
        Vector3 direction = worldPosition - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(direction, Vector3.up), degreesPerSecond * dt);
    }

    private void FaceTowardsImmediately(Vector3 worldPosition)
    {
        Vector3 direction = worldPosition - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
    }

    private void SetState(RedMantleState next, float duration, string animationName, bool emitAnimation = true)
    {
        RedMantleState previous = state;
        state = next;
        stateTime = 0f;
        stateDuration = duration;
        if (previous != next) StateChanged?.Invoke(previous, next);
        if (emitAnimation && !string.IsNullOrEmpty(animationName))
        {
            AnimationRequested?.Invoke(next, animationName);
            PlayReservedAnimation(animationName);
        }
    }

    private void PlayReservedAnimation(string animationName)
    {
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type != AnimatorControllerParameterType.Trigger) continue;
                if (parameter.name == animationName) animator.SetTrigger(parameter.name);
            }
            // 动作尚未制作时也保留跳斩两段动作的切换接口。
            if (animationName == jumpSlashClip && !string.IsNullOrEmpty(jumpSlashAirClip))
            {
                foreach (AnimatorControllerParameter parameter in animator.parameters)
                {
                    if (parameter.type == AnimatorControllerParameterType.Trigger
                        && parameter.name == jumpSlashAirClip)
                        animator.SetTrigger(parameter.name);
                }
            }
        }
        if (legacyAnimation != null && legacyAnimation.GetClip(animationName) != null)
            legacyAnimation.Play(animationName);
    }

    /// <summary>动画事件入口：可在导入的 Animation Clip 上绑定 "MeleeHit" / "JumpSlashImpact"。</summary>
    public void OnAnimationEvent(string eventName)
    {
        if (eventName == "MeleeHit" && !attackHitApplied
            && (state == RedMantleState.MeleeLeft || state == RedMantleState.MeleeRight))
        {
            attackHitApplied = true;
            ApplyMeleeDamage();
            MeleeHit?.Invoke(lastMeleeSide);
        }
        else if (eventName == "JumpSlashImpact" && !attackHitApplied
            && state == RedMantleState.JumpSlashAttack)
        {
            attackHitApplied = true;
            if (hasDamageTarget && playerTarget != null
                && PlanarDistance(transform.position, playerTarget.FeetPosition) <= jumpSlashHitRadius)
                playerTarget.TakeDamage(attackDamage, transform.position);
            JumpSlashImpact?.Invoke();
        }
    }

    private void StopMovement()
    {
        if (follower != null)
        {
            follower.MissionMovementBlocked = true;
            follower.CombatMovementPaused = true;
            follower.CombatSpeedMultiplier = 1f;
        }
        playerTarget = null;
        trapTarget = null;
        hasDamageTarget = false;
    }

    private void OnDisable()
    {
        if (follower != null)
        {
            follower.MissionMovementBlocked = false;
            follower.CombatMovementPaused = false;
            follower.CombatSpeedMultiplier = 1f;
            if (health == null || !health.IsDead) follower.ResumeMissionPath();
        }
        playerTarget = null;
        trapTarget = null;
        hasDamageTarget = false;
        lockAccumulated = 0f;
        wasInitialized = false;
    }

    public void ResetForPool()
    {
        candidatePath.Clear();
        state = RedMantleState.PatrolRun;
        stateTime = 0f;
        stateDuration = 0f;
        lockAccumulated = 0f;
        lockCooldownRemaining = 0f;
        chaseElapsed = 0f;
        nextRepathTime = 0f;
        meleeCooldownRemaining = 0f;
        jumpSlashCooldownRemaining = 0f;
        lastMeleeSide = 1;
        attackHitApplied = false;
        hasDamageTarget = false;
        playerTarget = null;
        trapTarget = null;
        wasInitialized = false;
        simulationTime = 0f;
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        Vector3 delta = a - b;
        delta.y = 0f;
        return delta.magnitude;
    }
}

