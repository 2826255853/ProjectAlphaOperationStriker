using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Moves an enemy along a MonsterPathGrid route toward a destination.</summary>
public sealed class MonsterPathFollower : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 2f;
    [SerializeField, Min(0f)] private float turnSpeed = 720f;
    [SerializeField] private bool turnBeforeMoving;
    [SerializeField, Min(0.01f)] private float stoppingDistance = 0.05f;
    [SerializeField] private bool flying;
    [SerializeField, Min(0f)] private float flightHeight = 3f;

    private readonly List<Vector3> waypoints = new List<Vector3>();
    private EnemyHealth health;
    private Collider body;
    private float shutterHitCooldown;
    private MonsterPathGrid pathGrid;
    private Transform destination;
    private Vector3 destinationPoint;
    private Vector3 travelDirection;
    private EnemyCore targetCore;
    private EnemyCore finalCore;
    private Vector3 lastPathTarget;
    private int waypointIndex;
    private bool initialized;
    private bool travellingToRequiredWaypoint;
    private bool currentPathReachesDestination;
    private bool followingCombatPath;
    private readonly List<Vector3> authoredMissionRoute = new List<Vector3>();
    private bool hasAuthoredMissionRoute;
    private bool arriveAtAuthoredRouteEnd;
    private int authoredNextWaypoint;
    private readonly List<Vector3> flyingRallyPoints = new List<Vector3>();
    private int flyingRallyIndex = -1;
    private Transform flyingFinalDestination;
    private Vector3 flyingFinalDestinationPoint;
    private bool hasFlyingFinalDestination;
    private bool cinematicActive;
    private float cinematicMileage;

    public bool IsInitialized => initialized;
    public bool HasArrived { get; private set; }
    public bool HasCoreTarget => targetCore != null || finalCore != null;
    public bool IsTravellingToRequiredWaypoint => travellingToRequiredWaypoint;
    /// <summary>True while a flying monster is still visiting its ordered rally points.</summary>
    public bool IsTravellingToRallyPoint => travellingToRequiredWaypoint && flying;
    /// <summary>Number of valid ordered rally points configured for this flight.</summary>
    public int RallyPointCount => flyingRallyPoints.Count;
    /// <summary>Index of the rally point the flight is currently heading to, or -1 when none are active.</summary>
    public int CurrentRallyPointIndex => flying && flyingRallyIndex >= 0 && flyingRallyIndex < flyingRallyPoints.Count
        ? flyingRallyIndex : -1;
    /// <summary>Rally points (base world positions before flight height is applied) for the active flight.</summary>
    public IReadOnlyList<Vector3> FlyingRallyPoints => flyingRallyPoints;
    public IReadOnlyList<Vector3> RallyPoints => flyingRallyPoints;
    public int CurrentRallyIndex => CurrentRallyPointIndex;
    public event Action<MonsterPathFollower> Arrived;
    // A proximity fuse may consume a partial step before arrival, even on a multi-waypoint frame.
    internal Func<Vector3, bool> InterceptGroundStep { get; set; }
    public IReadOnlyList<Vector3> Waypoints => waypoints;
    public float MoveSpeed { get => moveSpeed; set => moveSpeed = Mathf.Max(0f, value); }
    public bool IsFlying => flying;
    public MonsterPathGrid PathGrid => pathGrid;
    public bool IsFollowingCombatPath => followingCombatPath;
    public bool CombatMovementPaused { get; set; }
    internal float CombatSpeedMultiplier { get; set; } = 1f;
    public bool MissionMovementBlocked { get; set; }
    public bool IsCinematicActive => cinematicActive;
    private int lastMovementFrame = -1;
    internal bool MovedThisFrame => lastMovementFrame == Time.frameCount;
    internal Vector3 MissionStep
    {
        get
        {
            for (int i = authoredNextWaypoint; hasAuthoredMissionRoute && i < authoredMissionRoute.Count; i++)
            {
                Vector3 step = authoredMissionRoute[i] - transform.position;
                if (step.sqrMagnitude > .01f) return step;
            }
            return NextRouteStep;
        }
    }
    public Vector3 NextRouteStep => waypointIndex < waypoints.Count
        ? waypoints[waypointIndex] - transform.position : Vector3.zero;
    public float RemainingPathDistance
    {
        get
        {
            float distance = 0f;
            Vector3 previous = transform.position;
            for (int i = waypointIndex; i < waypoints.Count; i++)
            {
                Vector3 delta = waypoints[i] - previous;
                if (!flying && (!hasAuthoredMissionRoute || followingCombatPath)) delta.y = 0f;
                distance += delta.magnitude;
                previous = waypoints[i];
            }
            if (flying && initialized && !HasArrived && !followingCombatPath && !hasAuthoredMissionRoute
                && travellingToRequiredWaypoint)
            {
                for (int i = Mathf.Max(0, flyingRallyIndex + 1); i < flyingRallyPoints.Count; i++)
                {
                    Vector3 point = flyingRallyPoints[i];
                    point.y += flightHeight;
                    distance += Vector3.Distance(previous, point);
                    previous = point;
                }
                distance += Vector3.Distance(previous, GetFlyingFinalTarget());
            }
            return distance;
        }
    }
    public float FlightHeight { get => flightHeight; set => flightHeight = Mathf.Max(0f, value); }
    public Vector3 DestinationPosition => destination != null ? destination.position : destinationPoint;

    /// <summary>Temporarily follows a validated combat route without replacing the mission destination.</summary>
    public void FollowCombatPath(IReadOnlyList<Vector3> path)
    {
        if (!initialized || flying || HasArrived) return;
        followingCombatPath = true;
        CombatMovementPaused = false;
        waypoints.Clear();
        for (int i = 0; i < path.Count; i++) waypoints.Add(path[i]);
        waypointIndex = 0;
    }

    public void ResumeMissionPath()
    {
        if (!followingCombatPath) return;
        followingCombatPath = false;
        CombatMovementPaused = false;
        RebuildPath();
    }

    /// <summary>
    /// Hands the follower to a cinematic performance. Normal <see cref="Tick"/> advancement is
    /// skipped until <see cref="EndCinematic"/> so only the performance moves the root.
    /// </summary>
    public void BeginCinematic()
    {
        if (!initialized || HasArrived) return;
        cinematicActive = true;
        cinematicMileage = 0f;
    }

    public void EndCinematic() => cinematicActive = false;

    /// <summary>
    /// Advances along the currently selected route until the root has covered
    /// <paramref name="targetMileage"/> metres of cinematic travel. Only the not-yet-consumed
    /// increment is applied, so a held segment (unchanged target) does not move the root. The
    /// existing waypoint cursor, turn rate, route, arrival mode and core binding are reused.
    /// </summary>
    public void AdvanceCinematicDistance(float targetMileage)
    {
        if (!cinematicActive || !initialized || HasArrived) return;
        if (float.IsNaN(targetMileage) || targetMileage <= cinematicMileage) return;
        float remaining = targetMileage - cinematicMileage;
        float speed = Mathf.Max(.01f, moveSpeed * (health != null ? health.MovementSpeedMultiplier : 1f));
        while (remaining > 0f && waypointIndex < waypoints.Count)
        {
            Vector3 position = transform.position;
            Vector3 target = waypoints[waypointIndex];
            Vector3 toTarget = target - position;
            float distance = toTarget.magnitude;
            if (distance <= .0001f)
            {
                waypointIndex++;
                if (hasAuthoredMissionRoute && !followingCombatPath) authoredNextWaypoint = waypointIndex;
                continue;
            }

            float step = Mathf.Min(distance, remaining);
            transform.position = position + toTarget * (step / distance);
            TurnTowards(toTarget, step / speed);
            remaining -= step;
            cinematicMileage += step;
            if (step < distance - .0001f) break;
            waypointIndex++;
            if (hasAuthoredMissionRoute && !followingCombatPath) authoredNextWaypoint = waypointIndex;
        }
    }

    public void SetDestination(Vector3 worldPosition)
    {
        hasAuthoredMissionRoute = false;
        targetCore = null;
        finalCore = null;
        travellingToRequiredWaypoint = false;
        ClearFlyingRallyState();
        destination = null;
        flying = false;
        destinationPoint = worldPosition;
        HasArrived = false;
        RebuildPath();
    }

    public void SetDestination(Transform target)
    {
        hasAuthoredMissionRoute = false;
        targetCore = null;
        finalCore = null;
        travellingToRequiredWaypoint = false;
        ClearFlyingRallyState();
        destination = target;
        flying = false;
        HasArrived = false;
        RebuildPath();
    }

    private void Awake()
    {
        TryGetComponent(out health);
        TryGetComponent(out body);
    }

    private void OnValidate()
    {
        moveSpeed = Mathf.Max(0f, moveSpeed);
        turnSpeed = Mathf.Max(0f, turnSpeed);
        stoppingDistance = Mathf.Max(0.01f, stoppingDistance);
        flightHeight = Mathf.Max(0f, flightHeight);
    }

    /// <summary>Clears every per-life movement, pathing and combat flag before pool reuse.</summary>
    internal void ResetForPool()
    {
        waypoints.Clear();
        authoredMissionRoute.Clear();
        hasAuthoredMissionRoute = false;
        arriveAtAuthoredRouteEnd = false;
        authoredNextWaypoint = 0;
        followingCombatPath = false;
        CombatMovementPaused = false;
        CombatSpeedMultiplier = 1f;
        MissionMovementBlocked = false;
        cinematicActive = false;
        cinematicMileage = 0f;
        travellingToRequiredWaypoint = false;
        ClearFlyingRallyState();
        currentPathReachesDestination = false;
        shutterHitCooldown = 0f;
        lastMovementFrame = -1;
        waypointIndex = 0;
        initialized = false;
        HasArrived = false;
        flying = false;
        pathGrid = null;
        destination = null;
        destinationPoint = default;
        travelDirection = default;
        targetCore = null;
        finalCore = null;
        lastPathTarget = default;
        InterceptGroundStep = null;
        Arrived = null;
    }

    /// <summary>Called by EnemySpawnPoint immediately after an enemy is created.</summary>
    public void Initialize(MonsterPathGrid grid, Transform target, Vector3 fallbackTarget, Vector3 direction, float speed)
    {
        Initialize(grid, target, fallbackTarget, direction, speed, null);
    }

    public void Initialize(MonsterPathGrid grid, Transform target, Vector3 fallbackTarget, Vector3 direction, float speed, EnemyCore core)
    {
        hasAuthoredMissionRoute = false;
        ClearFlyingRallyState();
        pathGrid = grid;
        destination = target;
        destinationPoint = fallbackTarget;
        travelDirection = direction;
        moveSpeed = Mathf.Max(0f, speed);
        flying = false;
        targetCore = core;
        finalCore = core;
        travellingToRequiredWaypoint = false;
        waypointIndex = 0;
        HasArrived = false;
        initialized = true;
        RebuildPath();
    }

    /// <summary>Initializes a flying monster. Flying movement ignores the ground grid.</summary>
    public void InitializeFlying(Transform target, Vector3 fallbackTarget, float speed, float height, EnemyCore core)
    {
        InitializeFlying(target, fallbackTarget, speed, height, core, (IReadOnlyList<Vector3>)null);
    }

    /// <summary>
    /// Initializes a flying monster that must visit the ordered rally points first and only
    /// then switch its target to the core. Empty, null or non-finite points are skipped;
    /// an empty list preserves the original direct flight to the destination.
    /// </summary>
    public void InitializeFlying(Transform target, Vector3 fallbackTarget, float speed, float height,
        EnemyCore core, IReadOnlyList<Vector3> rallyPoints)
    {
        InitializeFlyingCore(target, fallbackTarget, speed, height, core);
        if (rallyPoints != null)
        {
            for (int i = 0; i < rallyPoints.Count; i++)
            {
                Vector3 point = rallyPoints[i];
                if (IsFinite(point)) flyingRallyPoints.Add(point);
            }
        }
        StartFlyingMission();
    }

    /// <summary>Transform-list overload aligned with the ground waypoint configuration.</summary>
    public void InitializeFlyingViaWaypoints(Transform target, Vector3 fallbackTarget, float speed, float height,
        EnemyCore core, IReadOnlyList<Transform> waypoints)
    {
        InitializeFlyingCore(target, fallbackTarget, speed, height, core);
        if (waypoints != null)
        {
            for (int i = 0; i < waypoints.Count; i++)
            {
                Transform point = waypoints[i];
                if (point == null) continue;
                Vector3 position = point.position;
                if (IsFinite(position)) flyingRallyPoints.Add(position);
            }
        }
        StartFlyingMission();
    }

    /// <summary>Vector-position overload of <see cref="InitializeFlyingViaWaypoints"/>.</summary>
    public void InitializeFlyingViaWaypoints(Transform target, Vector3 fallbackTarget, float speed, float height,
        EnemyCore core, IReadOnlyList<Vector3> rallyPoints)
    {
        InitializeFlying(target, fallbackTarget, speed, height, core, rallyPoints);
    }

    private void InitializeFlyingCore(Transform target, Vector3 fallbackTarget, float speed, float height, EnemyCore core)
    {
        hasAuthoredMissionRoute = false;
        ClearFlyingRallyState();
        pathGrid = null;
        destination = target;
        destinationPoint = fallbackTarget;
        travelDirection = Vector3.forward;
        moveSpeed = Mathf.Max(0f, speed);
        flightHeight = Mathf.Max(0f, height);
        flying = true;
        targetCore = core;
        finalCore = core;
        flyingFinalDestination = target;
        flyingFinalDestinationPoint = fallbackTarget;
        hasFlyingFinalDestination = true;
        travellingToRequiredWaypoint = false;
        waypointIndex = 0;
        HasArrived = false;
        initialized = true;
    }

    private void StartFlyingMission()
    {
        if (flyingRallyPoints.Count > 0)
        {
            BeginRallyLeg(0);
            return;
        }
        flyingRallyIndex = -1;
        travellingToRequiredWaypoint = false;
        targetCore = finalCore;
        RebuildPath();
    }

    /// <summary>
    /// Starts a two-leg route: required waypoint first, then the final core.
    /// The second leg is not started unless the required waypoint is actually reachable.
    /// </summary>
    public void InitializeViaWaypoint(
        MonsterPathGrid grid,
        Transform waypoint,
        Vector3 fallbackWaypoint,
        Vector3 direction,
        float speed,
        EnemyCore core)
    {
        hasAuthoredMissionRoute = false;
        ClearFlyingRallyState();
        pathGrid = grid;
        destination = waypoint;
        destinationPoint = fallbackWaypoint;
        travelDirection = direction;
        moveSpeed = Mathf.Max(0f, speed);
        targetCore = null;
        flying = false;
        finalCore = core;
        travellingToRequiredWaypoint = true;
        waypointIndex = 0;
        HasArrived = false;
        initialized = true;
        RebuildPath();
    }

    /// <summary>Follows a validated authored mission, including ramp heights and floor changes.</summary>
    /// <param name="arriveAtRouteEnd">Use the final authored approach marker for a body that cannot enter the core center.</param>
    public void InitializeAuthoredRoute(IReadOnlyList<Vector3> route, float speed, EnemyCore core,
        MonsterPathGrid combatGrid = null, bool arriveAtRouteEnd = false)
    {
        if (route == null || route.Count == 0) throw new ArgumentException("The authored route is empty.", nameof(route));
        ClearFlyingRallyState();
        cinematicActive = false;
        cinematicMileage = 0f;
        authoredMissionRoute.Clear();
        for (int i = 0; i < route.Count; i++) authoredMissionRoute.Add(route[i]);
        authoredNextWaypoint = 0;
        hasAuthoredMissionRoute = true;
        arriveAtAuthoredRouteEnd = arriveAtRouteEnd;
        pathGrid = combatGrid;
        destination = core != null ? core.transform : null;
        destinationPoint = route[route.Count - 1];
        targetCore = core;
        finalCore = core;
        travellingToRequiredWaypoint = false;
        moveSpeed = Mathf.Max(0f, speed);
        flying = false;
        initialized = true;
        HasArrived = false;
        RebuildPath();
    }

    public void RebuildPath()
    {
        if (cinematicActive) return;
        followingCombatPath = false;
        CombatMovementPaused = false;
        waypointIndex = 0;
        waypoints.Clear();
        if (hasAuthoredMissionRoute)
        {
            waypoints.AddRange(authoredMissionRoute);
            waypointIndex = authoredNextWaypoint;
            currentPathReachesDestination = true;
            return;
        }
        Vector3 target = destination != null ? destination.position : destinationPoint;
        if (flying) target.y += flightHeight;
        lastPathTarget = target;
        if (targetCore != null && targetCore.IsWithinArrivalRange(transform.position))
        {
            CompleteArrival();
            return;
        }

        bool foundGridPath = false;
        currentPathReachesDestination = pathGrid == null;
        if (pathGrid != null)
            foundGridPath = pathGrid.TryFindPath(transform.position, target, travelDirection, waypoints, out currentPathReachesDestination);
        else if (waypoints.Count == 0 && (target - transform.position).sqrMagnitude > stoppingDistance * stoppingDistance)
            waypoints.Add(target);

        if (pathGrid != null && !foundGridPath)
        {
            // There is no open cell to use. Keep the enemy alive so it can never be
            // mistaken for a successful arrival at the core.
            HasArrived = false;
        }
    }

    private void Update() => Tick(Time.deltaTime);

    private void Tick(float deltaTime)
    {
        if (!initialized || HasArrived) return;
        if (cinematicActive) return;
        if (!flying && InterceptGroundStep?.Invoke(Vector3.zero) == true) return;
        float attackRate = health ? health.AttackSpeedMultiplier : 1f;
        shutterHitCooldown = Mathf.Max(0f, shutterHitCooldown - deltaTime * attackRate);
        if (followingCombatPath && CombatMovementPaused) return;
        bool checkCoreArrival = !followingCombatPath && !hasAuthoredMissionRoute && targetCore != null;
        if (checkCoreArrival && targetCore.IsWithinArrivalRange(transform.position))
        {
            CompleteArrival();
            return;
        }
        if (!followingCombatPath && !hasAuthoredMissionRoute && destination != null && pathGrid != null && (destination.position - lastPathTarget).sqrMagnitude > pathGrid.CellSize * pathGrid.CellSize)
            RebuildPath();
        float effectiveSpeed = moveSpeed * (health != null ? health.MovementSpeedMultiplier : 1f);
        if (followingCombatPath) effectiveSpeed *= CombatSpeedMultiplier;
        float remainingDistance = effectiveSpeed * deltaTime;
        bool turnOnGround = turnBeforeMoving && !flying;
        while (waypointIndex < waypoints.Count)
        {
            Vector3 target = waypoints[waypointIndex];
            Vector3 position = transform.position;
            if (!flying && (!hasAuthoredMissionRoute || followingCombatPath)) target.y = position.y;
            Vector3 toTarget = target - position;
            float distance = toTarget.magnitude;
            bool isLastWaypoint = waypointIndex == waypoints.Count - 1;

            // Preserve the stopping tolerance at the destination. Intermediate points
            // must be reached before turning so the route stays inside its corridor.
            if (distance > (isLastWaypoint ? stoppingDistance : 0f))
            {
                if (!followingCombatPath && MissionMovementBlocked) return;
                if (turnOnGround && TurnInPlace(toTarget, deltaTime)) return;

                float step = Mathf.Min(distance, remainingDistance);
                FacilityShutter shutter = null;
                if (!flying && step > 0f)
                {
                    step = TrapGroundCollision.LimitStep(position, toTarget / distance, step, body);
                    if (step > 0f) shutter = FacilityShutter.LimitStep(position, toTarget / distance, body, ref step);
                }
                bool reachedWaypoint = step >= distance;
                if (step > 0f)
                {
                    Vector3 next = reachedWaypoint ? target : position + toTarget * (step / distance);
                    if (!flying && InterceptGroundStep?.Invoke(next - position) == true) return;
                    transform.position = next;
                    lastMovementFrame = Time.frameCount;
                }

                float turnTime = effectiveSpeed > 0f ? step / effectiveSpeed : deltaTime;
                if (!turnOnGround) TurnTowards(toTarget, turnTime);
                if (shutter)
                {
                    if (attackRate > 0f && !(health && health.IsDead) && shutterHitCooldown <= 0f)
                    {
                        if (TryGetComponent(out GroundEnemyCombat combat) && combat.isActiveAndEnabled)
                            combat.StrikeShutter(shutter);
                        else
                        {
                            // Special enemies without the shared melee component ram the door once a second.
                            shutterHitCooldown = 1f;
                            shutter.TakeDamage(15f);
                        }
                    }
                    return;
                }

                if (step > 0f && checkCoreArrival && targetCore.IsWithinArrivalRange(transform.position))
                {
                    CompleteArrival();
                    return;
                }

                if (!reachedWaypoint && (!isLastWaypoint || distance - step > stoppingDistance)) return;
                remainingDistance -= step;
            }

            waypointIndex++;
            if (hasAuthoredMissionRoute && !followingCombatPath) authoredNextWaypoint = waypointIndex;
        }

        HandleCurrentDestinationReached();
    }

    private bool TurnInPlace(Vector3 direction, float deltaTime)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f || turnSpeed <= 0f) return false;
        Quaternion desired = Quaternion.LookRotation(direction);
        if (Quaternion.Angle(transform.rotation, desired) < 0.1f) return false;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * deltaTime);
        return true;
    }

    private void TurnTowards(Vector3 direction, float deltaTime)
    {
        if (!flying) direction.y = 0f;
        if (deltaTime <= 0f || direction.sqrMagnitude < 0.0001f) return;
        Quaternion desired = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, turnSpeed * deltaTime);
    }

    private void HandleCurrentDestinationReached()
    {
        // Reaching a player/trap must never complete a required waypoint or damage the core.
        if (followingCombatPath) return;
        if (!currentPathReachesDestination) return;

        if (travellingToRequiredWaypoint)
        {
            if (flying && flyingRallyIndex >= 0)
            {
                AdvanceFlyingRallyLeg();
                return;
            }
            BeginCoreLeg();
            return;
        }

        if (targetCore == null || (hasAuthoredMissionRoute && arriveAtAuthoredRouteEnd)
            || targetCore.IsWithinArrivalRange(transform.position))
            CompleteArrival();
    }

    private void BeginRallyLeg(int index)
    {
        flyingRallyIndex = index;
        travellingToRequiredWaypoint = true;
        // The core must stay untargeted while rally points remain, otherwise flying
        // close to the core would complete the mission before visiting them.
        targetCore = null;
        destination = null;
        destinationPoint = flyingRallyPoints[index];
        waypointIndex = 0;
        RebuildPath();
    }

    private void AdvanceFlyingRallyLeg()
    {
        int next = flyingRallyIndex + 1;
        while (next < flyingRallyPoints.Count)
        {
            Vector3 target = flyingRallyPoints[next];
            target.y += flightHeight;
            if ((target - transform.position).sqrMagnitude > stoppingDistance * stoppingDistance) break;
            next++;
        }

        if (next < flyingRallyPoints.Count)
        {
            BeginRallyLeg(next);
            return;
        }

        flyingRallyIndex = flyingRallyPoints.Count;
        BeginCoreLeg();
    }

    private void BeginCoreLeg()
    {
        travellingToRequiredWaypoint = false;
        if (flying)
        {
            if (hasFlyingFinalDestination)
            {
                destination = flyingFinalDestination;
                destinationPoint = flyingFinalDestinationPoint;
            }
            else if (finalCore != null)
            {
                targetCore = finalCore;
                destination = targetCore.transform;
                destinationPoint = targetCore.Position;
            }
            else
            {
                targetCore = null;
                CompleteArrival();
                return;
            }
            targetCore = finalCore;
            waypointIndex = 0;
            HasArrived = false;
            RebuildPath();
            return;
        }

        targetCore = finalCore;
        if (targetCore == null)
        {
            CompleteArrival();
            return;
        }

        destination = targetCore.transform;
        destinationPoint = targetCore.Position;
        waypointIndex = 0;
        HasArrived = false;
        RebuildPath();
    }

    private Vector3 GetFlyingFinalTarget()
    {
        Vector3 point;
        if (hasFlyingFinalDestination)
            point = flyingFinalDestination != null ? flyingFinalDestination.position : flyingFinalDestinationPoint;
        else if (finalCore != null)
            point = finalCore.transform != null ? finalCore.transform.position : finalCore.Position;
        else
            point = destinationPoint;
        point.y += flightHeight;
        return point;
    }

    private void ClearFlyingRallyState()
    {
        flyingRallyPoints.Clear();
        flyingRallyIndex = -1;
        flyingFinalDestination = null;
        flyingFinalDestinationPoint = default;
        hasFlyingFinalDestination = false;
    }

    private static bool IsFinite(Vector3 point)
    {
        return !float.IsNaN(point.x) && !float.IsInfinity(point.x)
            && !float.IsNaN(point.y) && !float.IsInfinity(point.y)
            && !float.IsNaN(point.z) && !float.IsInfinity(point.z);
    }

    private void CompleteArrival()
    {
        if (HasArrived) return;
        HasArrived = true;
        Arrived?.Invoke(this);
    }
}
