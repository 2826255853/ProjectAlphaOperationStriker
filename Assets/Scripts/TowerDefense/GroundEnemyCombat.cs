using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Ground enemies prefer a nearby reachable player, then traps, then their mission route.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterPathFollower), typeof(EnemyHealth))]
[DefaultExecutionOrder(-10)]
public sealed class GroundEnemyCombat : MonoBehaviour, IEnemyPoolResettable
{
    [Header("Player priority")]
    [SerializeField, Min(0f), Tooltip("玩家进入此距离且站在可达道路上时，优先追击玩家。")]
    private float playerDetectionDistance = 8f;
    [SerializeField, Min(0f), Tooltip("追击中的玩家超过此距离时，放弃玩家并重新选择陷阱。")]
    private float playerDisengageDistance = 12f;
    [SerializeField, Min(0f), Tooltip("目标脚下与道路的最大高度差，防止追击高台上的玩家。")]
    private float roadHeightTolerance = 0.6f;

    [Header("Trap targeting")]
    [SerializeField, Min(0f)] private float trapDetectionDistance = 8f;

    [Header("Melee attack")]
    [SerializeField, Min(0.1f)] private float attackRange = 1.5f;
    [SerializeField, Min(0f)] private float attackDamage = 10f;
    [SerializeField, Min(0.01f)] private float attackInterval = 1f;
    [SerializeField, Min(0f)] private float attackWindup;
    [SerializeField, Min(0.05f)] private float repathInterval = 0.25f;

    private readonly List<Vector3> candidatePath = new List<Vector3>();
    private readonly List<Vector3> selectedPath = new List<Vector3>();
    private MonsterPathFollower follower;
    private EnemyHealth health;
    private PlayerHealth playerTarget;
    private TrapInstance trapTarget;
    private Vector3 pathEnd;
    private float nextRepathTime;
    private float attackCooldownRemaining;
    private float attackWindupRemaining;
    private Transform windupTarget;
    private CinderCyborgCombat cyborg;

    public Transform CurrentTarget => playerTarget != null ? playerTarget.transform
        : trapTarget != null ? trapTarget.transform : null;
    public bool IsTargetingPlayer => playerTarget != null;
    public bool IsAttacking { get; private set; }
    public bool IsHeavyAttack => cyborg != null && cyborg.PerformingSlam;
    public event Action<Transform> AttackStarted;
    public event Action<GroundEnemyCombat, Transform> Attacked;

    private void Awake()
    {
        follower = GetComponent<MonsterPathFollower>();
        health = GetComponent<EnemyHealth>();
        if (TryGetComponent<CinderCyborgAnimation>(out _))
            cyborg = new CinderCyborgCombat(transform);
    }

    private void OnValidate()
    {
        playerDetectionDistance = Mathf.Max(0f, playerDetectionDistance);
        playerDisengageDistance = Mathf.Max(playerDetectionDistance, playerDisengageDistance);
        roadHeightTolerance = Mathf.Max(0f, roadHeightTolerance);
        trapDetectionDistance = Mathf.Max(0f, trapDetectionDistance);
        attackRange = Mathf.Max(0.1f, attackRange);
        attackDamage = Mathf.Max(0f, attackDamage);
        attackInterval = Mathf.Max(0.01f, attackInterval);
        attackWindup = Mathf.Clamp(attackWindup, 0f, attackInterval);
        repathInterval = Mathf.Max(0.05f, repathInterval);
    }

    private void Update()
    {
        float attackSpeed = health.AttackSpeedMultiplier;
        attackCooldownRemaining = Mathf.Max(0f, attackCooldownRemaining - Time.deltaTime * attackSpeed);
        IsAttacking = false;
        if (!follower.IsInitialized || follower.IsFlying || follower.HasArrived)
        {
            windupTarget = null;
            return;
        }
        if (health != null && health.IsDead)
        {
            windupTarget = null;
            follower.CombatMovementPaused = true;
            return;
        }

        if (IsHeavyAttack)
        {
            IsAttacking = true;
            // Keep the original facing through recovery, even when the player dodges.
            bool finished = cyborg.AdvanceSlam(Time.deltaTime * attackSpeed, out bool impact);
            if (impact && windupTarget && CanTargetPlayer(playerTarget, attackRange) && cyborg.InSlamArea(playerTarget))
                DealDamage(playerTarget.FeetPosition, attackDamage * CinderCyborgCombat.SlamMultiplier);
            if (!finished) return;
            windupTarget = null;
            cyborg.FinishSlam();
            nextRepathTime = 0f;
            return;
        }

        bool targetInvalid = playerTarget != null ? !CanTargetPlayer(playerTarget, playerDisengageDistance)
            : trapTarget != null ? !CanTargetTrap(trapTarget) : follower.IsFollowingCombatPath;
        if (targetInvalid || Time.time >= nextRepathTime)
        {
            SelectTarget();
            nextRepathTime = Time.time + repathInterval;
        }
        if (CurrentTarget == null)
        {
            windupTarget = null;
            return;
        }

        Vector3 targetPosition = playerTarget != null ? playerTarget.FeetPosition : TrapContact(trapTarget);
        float distance = PlanarDistance(transform.position, targetPosition);
        // Requiring the remaining route to fit in melee range prevents attacks across closed cells/corners.
        float remainingDistance = follower.RemainingPathDistance + PlanarDistance(pathEnd, targetPosition);
        IsAttacking = distance <= attackRange && (cyborg?.DirectSwipe == true || remainingDistance <= attackRange);
        follower.CombatMovementPaused = IsAttacking;
        if (windupTarget != CurrentTarget || !IsAttacking) windupTarget = null;
        if (!IsAttacking) return;

        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction, Vector3.up), 720f * Time.deltaTime);
        if (attackSpeed <= 0f) return;

        if (windupTarget != null)
        {
            attackWindupRemaining -= Time.deltaTime * attackSpeed;
            if (attackWindupRemaining > 0f) return;
            windupTarget = null;
        }
        else
        {
            if (attackCooldownRemaining > 0f) return;
            if (cyborg != null && direction.sqrMagnitude > 0.0001f
                && Vector3.Dot(transform.forward, direction.normalized) < 0.98f) return;
            attackCooldownRemaining = attackInterval;
            if (attackWindup > 0f)
            {
                attackWindupRemaining = attackWindup;
                windupTarget = CurrentTarget;
                cyborg?.BeginAttack(targetPosition);
                AttackStarted?.Invoke(windupTarget);
                return;
            }
        }
        DealDamage(targetPosition, attackDamage);
    }

    internal void StrikeShutter(FacilityShutter shutter)
    {
        if (attackCooldownRemaining > 0f || IsHeavyAttack) return;
        attackCooldownRemaining = attackInterval;
        windupTarget = null;
        IsAttacking = true;
        AttackStarted?.Invoke(shutter.transform);
        shutter.TakeDamage(attackDamage);
        Attacked?.Invoke(this, shutter.transform);
    }

    private void DealDamage(Vector3 targetPosition, float damage)
    {
        Transform attackedTarget = CurrentTarget;
        if (playerTarget != null) playerTarget.TakeDamage(damage, transform.position);
        else trapTarget.TakeDamageFrom(damage, transform.position);
        Debug.DrawLine(transform.position + Vector3.up, targetPosition + Vector3.up, Color.yellow, 0.2f);
        Attacked?.Invoke(this, attackedTarget);
    }

    private void SelectTarget()
    {
        PlayerHealth player = PlayerHealth.Instance;
        if (TryInterceptRoadBlocker()) return;
        if (cyborg != null && !cyborg.Chasing && cyborg.CanSee(player, attackRange, roadHeightTolerance)
            && !FacilityShutter.Separates(transform.position, player.FeetPosition))
        {
            playerTarget = player;
            trapTarget = null;
            cyborg.DirectSwipe = true;
            candidatePath.Clear();
            candidatePath.Add(transform.position);
            BeginCombatPath(candidatePath);
            return;
        }
        if (cyborg != null) cyborg.DirectSwipe = false;
        float playerRange = player != null && player == playerTarget
            ? playerDisengageDistance : playerDetectionDistance;
        if ((cyborg == null || cyborg.Chasing || cyborg.CanStartChase(player))
            && CanTargetPlayer(player, playerRange)
            && TryBuildCombatPath(player.FeetPosition, true, playerDisengageDistance, out _))
        {
            playerTarget = player;
            trapTarget = null;
            if (cyborg != null) cyborg.Chasing = true;
            BeginCombatPath(candidatePath);
            return;
        }

        playerTarget = null;
        cyborg?.Reset();
        // Recheck permissions as well as health and reachability for the current trap.
        if (CanTargetTrap(trapTarget)
            && TryBuildCombatPath(TrapContact(trapTarget), false, trapDetectionDistance * 2f, out _))
        {
            BeginCombatPath(candidatePath);
            return;
        }

        trapTarget = null;
        float bestDistance = float.PositiveInfinity;
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!CanTargetTrap(trap)
                || !TryBuildCombatPath(TrapContact(trap), false, trapDetectionDistance * 2f, out float distance)
                || distance >= bestDistance) continue;
            trapTarget = trap;
            bestDistance = distance;
            selectedPath.Clear();
            selectedPath.AddRange(candidatePath);
        }
        if (trapTarget != null) BeginCombatPath(selectedPath);
        else follower.ResumeMissionPath();
    }

    private static bool RoadFootprint(TrapInstance trap, out Bounds bounds)
    {
        bounds = default;
        var grid = trap.OwnerGrid;
        if (grid == null || !grid.IsInterceptionRoad || !trap.Definition || trap.Definition.WalkableFloorTrap
            || !grid.TryGetFootprint(trap.Definition, out var size)) return false;
        var meters = grid.CellWorldSize;
        bounds = new Bounds(grid.GetTrapWorldPosition(trap.OriginCell, size),
            new Vector3(size.x * meters.x, .12f, size.y * meters.y));
        return true;
    }

    private Vector3 TrapContact(TrapInstance trap) => TrapGroundCollision.Contact(trap, transform.position);

    private bool TryInterceptRoadBlocker()
    {
        Vector3 step = Vector3.ProjectOnPlane(follower.MissionStep, Vector3.up);
        if (step.sqrMagnitude < .01f) return false;
        TrapInstance first = null;
        float closest = float.PositiveInfinity;
        foreach (var trap in TrapInstance.ActiveTraps)
        {
            if (!RoadFootprint(trap, out var bounds) || !CanTargetTrap(trap)) continue;
            Vector3 start = transform.position;
            start.y = bounds.center.y;
            if (!bounds.IntersectRay(new Ray(start, step.normalized), out var distance)
                || distance > step.magnitude || distance >= closest) continue;
            if (!TryBuildCombatPath(TrapContact(trap), false, trapDetectionDistance * 2f, out _)) continue;
            closest = distance;
            first = trap;
            selectedPath.Clear();
            selectedPath.AddRange(candidatePath);
        }
        if (first == null) return false;
        cyborg?.Reset();
        playerTarget = null;
        trapTarget = first;
        BeginCombatPath(selectedPath);
        return true;
    }

    private bool CanTargetPlayer(PlayerHealth player, float range)
    {
        if (player && FacilityShutter.Separates(transform.position, player.FeetPosition)) return false;
        if (cyborg != null)
        {
            if (cyborg.DirectSwipe) return cyborg.CanSee(player, attackRange, roadHeightTolerance);
            range = Mathf.Min(range, playerDetectionDistance);
            if (!cyborg.CanSee(player, range, roadHeightTolerance)) return false;
        }
        if (player == null || !player.isActiveAndEnabled || player.IsDead || follower.PathGrid == null) return false;
        Vector3 feet = player.FeetPosition;
        MonsterPathGrid grid = follower.PathGrid;
        if (PlanarDistance(transform.position, feet) > range ||
            !grid.TryWorldToCell(feet, out Vector2Int cell) || !grid.IsOpen(cell)) return false;
        if (!grid.TryGetAuthoredSurfaceHeight(feet, out float roadHeight)) roadHeight = grid.CellToWorld(cell).y;
        return Mathf.Abs(feet.y - roadHeight) <= roadHeightTolerance;
    }

    private bool CanTargetTrap(TrapInstance trap)
    {
        if (trap == null || !trap.isActiveAndEnabled || trap.IsDestroyed) return false;
        if (!trap.CanBeTargetedByEnemies) return false;
        Vector3 position = TrapContact(trap);
        return PlanarDistance(transform.position, position) <= trapDetectionDistance
            && !FacilityShutter.Separates(transform.position, position)
            && Mathf.Abs(position.y - transform.position.y) <= roadHeightTolerance;
    }

    private bool TryBuildCombatPath(Vector3 target, bool requireOpenTarget, float maxDistance, out float distance)
    {
        candidatePath.Clear();
        distance = 0f;
        MonsterPathGrid grid = follower.PathGrid;
        if (grid != null)
        {
            // Combat cannot snap the monster through a blocked cell to another road.
            if (!grid.TryWorldToCell(transform.position, out Vector2Int start) || !grid.IsOpen(start) ||
                grid.IsOnAuthoredSlope(transform.position)) return false;
            if (!grid.TryFindPath(transform.position, target, target - transform.position,
                    candidatePath, out bool reachedTarget)) return false;
            if (requireOpenTarget && !reachedTarget) return false;
            // A roadside trap can be attacked from an adjacent reachable road cell.
            if (!reachedTarget && PlanarDistance(candidatePath[candidatePath.Count - 1], target) > attackRange) return false;
        }
        else candidatePath.Add(target);

        Vector3 previous = transform.position;
        foreach (Vector3 point in candidatePath)
        {
            if (grid != null && grid.IsOnAuthoredSlope(point)) return false;
            distance += PlanarDistance(previous, point);
            previous = point;
        }
        distance += PlanarDistance(previous, target);
        return distance <= maxDistance;
    }

    private void BeginCombatPath(List<Vector3> path)
    {
        if (cyborg != null)
            follower.CombatSpeedMultiplier = cyborg.Chasing ? CinderCyborgCombat.ChaseSpeedMultiplier : 1f;
        pathEnd = path[path.Count - 1];
        follower.FollowCombatPath(path);
    }

    private void OnDisable()
    {
        cyborg?.Reset();
        playerTarget = null;
        trapTarget = null;
        windupTarget = null;
        IsAttacking = false;
        if (follower != null && (health == null || !health.IsDead)) follower.ResumeMissionPath();
    }

    /// <summary>Clears targets, cooldowns and combat pose so a pooled enemy starts a new life.</summary>
    public void ResetForPool()
    {
        candidatePath.Clear();
        selectedPath.Clear();
        playerTarget = null;
        trapTarget = null;
        windupTarget = null;
        pathEnd = default;
        nextRepathTime = 0f;
        attackCooldownRemaining = 0f;
        attackWindupRemaining = 0f;
        IsAttacking = false;
        cyborg?.ResetForPool();
    }

    private static float PlanarDistance(Vector3 a, Vector3 b)
    {
        Vector3 delta = a - b;
        delta.y = 0f;
        return delta.magnitude;
    }
}

