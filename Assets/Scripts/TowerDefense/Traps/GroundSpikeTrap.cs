using System.Collections.Generic;
using UnityEngine;

/// <summary>A walkable, two metre floor trap. Swept tests also catch frame-to-frame crossings.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TrapInstance))]
[DefaultExecutionOrder(1000)]
public sealed class GroundSpikeTrap : MonoBehaviour
{
    public float BaseDamage => damage;
    public enum AttackState { Ready, Extending, Holding, Retracting, Cooldown }

    [SerializeField] private Transform spikeGroup;
    // Pairs of sliding leaves in deployment order, from the first row to the last.
    [SerializeField] private Transform[] shutterPairs;
    [SerializeField, Min(0f)] private float damage = 40f;
    [SerializeField, Min(0.001f)] private float extendSeconds = 0.12f;
    [SerializeField, Min(0.001f)] private float holdSeconds = 0.18f;
    [SerializeField, Min(0.001f)] private float retractSeconds = 0.20f;
    [SerializeField, Min(0.001f)] private float cooldownSeconds = 3f;
    [SerializeField, Min(0f)] private float extensionHeight = 0.46f;
    [SerializeField, Min(0f)] private float floorTolerance = 0.2f;

    private struct Motion
    {
        internal EnemyHealth Enemy;
        internal EnemyInstance Identity;
        internal int LeaseVersion;
        internal Vector3 Previous;
        internal Vector3 Current;
    }

    private static Dictionary<(EnemyHealth Enemy, int LeaseVersion), Vector3> framePositions = new();
    private static Dictionary<(EnemyHealth Enemy, int LeaseVersion), Vector3> priorFramePositions = new();
    private static readonly List<Motion> frameMotion = new List<Motion>();
    private static int sampledFrame = -1;
    private static int enabledSpikes;

    private Dictionary<(EnemyHealth Enemy, int LeaseVersion), Vector3> tickPositions = new();
    private Dictionary<(EnemyHealth Enemy, int LeaseVersion), Vector3> priorTickPositions = new();
    private readonly List<Motion> tickMotion = new List<Motion>();
    private readonly HashSet<(EnemyHealth Enemy, int LeaseVersion)> hitThisAttack = new();
    private int lastOperationalFrame = -2;
    private TrapInstance trap;
    private Vector3 restPosition;
    private float[] openShutterX;
    private bool deploying;
    private float elapsed;
    public AttackState State { get; private set; }

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        if (spikeGroup == null) spikeGroup = transform.Find("Spikes");
        if (spikeGroup != null) restPosition = spikeGroup.localPosition;
    }

    private void OnEnable()
    {
        enabledSpikes++;
        if (trap == null) trap = GetComponent<TrapInstance>();
        trap.Destroyed += StopAttack;
        trap.DeploymentStarted += BeginOpening;
        deploying = trap.DeploymentProgress < 1f;
        SetDeploymentPose(trap.DeploymentProgress);
    }

    private void OnDisable()
    {
        if (trap != null)
        {
            trap.Destroyed -= StopAttack;
            trap.DeploymentStarted -= BeginOpening;
        }
        StopAttack(trap);
        if (--enabledSpikes == 0) ClearFrameMotion();
    }

    private void StopAttack(TrapInstance unused)
    {
        State = AttackState.Ready;
        elapsed = 0f;
        tickPositions.Clear();
        priorTickPositions.Clear();
        lastOperationalFrame = -2;
        hitThisAttack.Clear();
        SetExtension(0f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetMotion()
    {
        enabledSpikes = 0;
        ClearFrameMotion();
    }

    private static void ClearFrameMotion()
    {
        sampledFrame = -1;
        framePositions.Clear();
        priorFramePositions.Clear();
        frameMotion.Clear();
    }

    private void LateUpdate()
    {
        if (!PrepareTick()) return;
        int frame = Time.frameCount;
        if (sampledFrame != frame)
        {
            // Shared LateUpdate sample after path followers have finished moving.
            // Keep it even in cooldown so the next ready frame can sweep the crossing.
            if (sampledFrame != frame - 1) framePositions.Clear();
            CollectMotion(ref framePositions, ref priorFramePositions, frameMotion);
            sampledFrame = frame;
        }

        bool usePrevious = lastOperationalFrame == frame - 1;
        lastOperationalFrame = frame;
        AdvanceAttack(Time.deltaTime, frameMotion, usePrevious);
    }

    private void BeginOpening()
    {
        deploying = true;
        SetDeploymentPose(0f);
    }

    public void SetDeploymentPose(float progress)
    {
        if (shutterPairs == null) return;
        if (openShutterX == null)
        {
            openShutterX = new float[shutterPairs.Length];
            for (int i = 0; i < shutterPairs.Length; i++)
                if (shutterPairs[i] != null) openShutterX[i] = shutterPairs[i].localPosition.x;
        }
        for (int i = 0; i < shutterPairs.Length; i++)
        {
            Transform leaf = shutterPairs[i];
            if (leaf == null) continue;
            int row = i / 2;
            float opening = Mathf.InverseLerp(row * 0.19f, row * 0.19f + 0.43f, progress);
            Vector3 position = leaf.localPosition;
            float open = openShutterX[i];
            position.x = open - Mathf.Sign(open) * 0.107f * (1f - Mathf.SmoothStep(0f, 1f, opening));
            leaf.localPosition = position;
        }
    }

    // Explicit simulation entry point allows deterministic editor verification.
    public void Tick(float deltaTime)
    {
        if (!PrepareTick()) return;
        CollectMotion(ref tickPositions, ref priorTickPositions, tickMotion);
        AdvanceAttack(deltaTime, tickMotion, true);
        tickMotion.Clear();
    }

    private bool PrepareTick()
    {
        if (!isActiveAndEnabled || trap == null) return false;
        if (deploying)
        {
            float progress = trap.DeploymentProgress;
            SetDeploymentPose(progress);
            deploying = progress < 1f;
        }
        return trap.IsOperational;
    }

    private static void CollectMotion(ref Dictionary<(EnemyHealth Enemy, int LeaseVersion), Vector3> current,
        ref Dictionary<(EnemyHealth Enemy, int LeaseVersion), Vector3> previous, List<Motion> motion)
    {
        (current, previous) = (previous, current);
        current.Clear();
        motion.Clear();
        foreach (EnemyHealth enemy in EnemyHealth.ActiveSnapshot)
        {
            if (!IsGroundTarget(enemy, out EnemyInstance identity)) continue;
            int leaseVersion = identity != null ? identity.LeaseVersion : 0;
            var lease = (enemy, leaseVersion);
            Vector3 feet = FeetPosition(enemy);
            current.Add(lease, feet);
            motion.Add(new Motion
            {
                Enemy = enemy,
                Identity = identity,
                LeaseVersion = leaseVersion,
                Current = feet,
                Previous = previous.TryGetValue(lease, out Vector3 last) ? last : feet
            });
        }
        previous.Clear();
    }

    private void AdvanceAttack(float deltaTime, List<Motion> motion, bool usePrevious)
    {
        float remaining = Mathf.Max(0f, deltaTime);
        float offset = 0f;
        // Subdivide at state boundaries so long frames never extend the damage window into cooldown.
        do
        {
            if (State == AttackState.Ready)
            {
                if (!HasContact(motion, usePrevious, deltaTime, offset, remaining, false, out float delay)) break;
                offset += delay;
                remaining -= delay;
                hitThisAttack.Clear();
                State = AttackState.Extending;
                elapsed = 0f;
            }
            float duration = Duration();
            float step = Mathf.Min(remaining, Mathf.Max(0f, duration - elapsed));
            if (State == AttackState.Extending || State == AttackState.Holding)
                HasContact(motion, usePrevious, deltaTime, offset, step, true, out _);
            if (!trap.IsOperational || !isActiveAndEnabled) return;
            elapsed += step;
            offset += step;
            remaining -= step;
            UpdatePose(duration);
            if (elapsed < duration) break;
            State = State == AttackState.Cooldown ? AttackState.Ready : (AttackState)((int)State + 1);
            elapsed = 0f;
        } while (remaining > 0f || State == AttackState.Ready);
    }

    private bool HasContact(List<Motion> motion, bool usePrevious, float frameTime, float offset,
        float step, bool applyDamage, out float delay)
    {
        bool found = false;
        delay = step;
        float start = frameTime > 0f ? offset / frameTime : 1f;
        float end = frameTime > 0f ? (offset + step) / frameTime : 1f;
        Matrix4x4 toLocal = transform.worldToLocalMatrix;
        // Feet must remain on this floor; tall bounds cannot reach down from another storey.
        Bounds volume = new Bounds(Vector3.zero, new Vector3(2f, floorTolerance * 2f, 2f));
        for (int i = 0; i < motion.Count; i++)
        {
            if (!trap.IsOperational || !isActiveAndEnabled) break;
            Motion sample = motion[i];
            EnemyHealth enemy = sample.Enemy;
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || !enemy.IsTargetable
                || (sample.Identity != null && sample.Identity.LeaseVersion != sample.LeaseVersion)) continue;
            Vector3 previous = usePrevious ? sample.Previous : sample.Current;
            Vector3 a = toLocal.MultiplyPoint3x4(Vector3.Lerp(previous, sample.Current, start));
            Vector3 b = toLocal.MultiplyPoint3x4(Vector3.Lerp(previous, sample.Current, end));
            Vector3 segment = b - a;
            float fraction = 0f;
            bool contact = volume.Contains(a);
            if (!contact && segment.sqrMagnitude > 0.000001f
                && volume.IntersectRay(new Ray(a, segment.normalized), out float distance)
                && distance <= segment.magnitude)
            {
                contact = true;
                fraction = distance / segment.magnitude;
            }
            if (!contact && volume.Contains(b)) { contact = true; fraction = 1f; }
            if (!contact) continue;
            found = true;
            delay = Mathf.Min(delay, fraction * step);
            if (applyDamage && hitThisAttack.Add((enemy, sample.LeaseVersion)))
                enemy.TakeDamage(trap.GetEffectiveDamage(damage), TrapDamageType.Melee);
        }
        return found;
    }

    private static bool IsGroundTarget(EnemyHealth enemy, out EnemyInstance identity)
    {
        identity = null;
        if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || !enemy.IsTargetable) return false;
        identity = enemy.GetComponentInParent<EnemyInstance>();
        MonsterPathFollower follower = enemy.GetComponentInParent<MonsterPathFollower>();
        return (identity != null || follower != null)
            && (identity == null || identity.MonsterType != MonsterType.Flying)
            && (follower == null || !follower.IsFlying);
    }

    private static Vector3 FeetPosition(EnemyHealth enemy)
    {
        Collider body = enemy.GetComponentInChildren<Collider>();
        if (body != null && body.enabled)
        {
            Bounds bounds = body.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }
        return enemy.transform.position;
    }

    private float Duration()
    {
        switch (State)
        {
            case AttackState.Extending: return Mathf.Max(0.001f, extendSeconds);
            case AttackState.Holding: return Mathf.Max(0.001f, holdSeconds);
            case AttackState.Retracting: return Mathf.Max(0.001f, retractSeconds);
            default: return Mathf.Max(0.001f, cooldownSeconds);
        }
    }

    private void UpdatePose(float duration)
    {
        float fraction = Mathf.Clamp01(elapsed / duration);
        SetExtension(State == AttackState.Extending ? fraction : State == AttackState.Holding ? 1f
            : State == AttackState.Retracting ? 1f - fraction : 0f);
    }

    private void SetExtension(float fraction)
    {
        if (spikeGroup != null) spikeGroup.localPosition = restPosition + Vector3.up * (extensionHeight * fraction);
    }
}
