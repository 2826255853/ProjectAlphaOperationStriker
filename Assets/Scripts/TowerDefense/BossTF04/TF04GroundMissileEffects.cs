using UnityEngine;

/// <summary>Independent launcher slots with a shared firing cadence.</summary>
[DisallowMultipleComponent]
public sealed class TF04GroundMissileEffects : MonoBehaviour
{
    [SerializeField] private Transform[] leftSockets;
    [SerializeField] private Transform[] rightSockets;
    [SerializeField] private TF04GroundMissile shot;
    [SerializeField] private TF04GroundMissileBurst ignition;
    [SerializeField] private bool automatic = true;
    [SerializeField, Range(.15f, 1.5f)] private float rippleDelay = .42f;

    private const float SlotCooldown = 10f;
    private const float CombatRange = 50f;
    private const float CombatHeight = 20f;

    private EnemyInstance enemy;
    private int leftIndex, rightIndex;
    private float[] leftReadyAt, rightReadyAt;
    private float nextCombatShot;
    private bool preferRight;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];

    private void Awake()
    {
        enemy = GetComponent<EnemyInstance>();
        leftReadyAt = new float[leftSockets?.Length ?? 0];
        rightReadyAt = new float[rightSockets?.Length ?? 0];
    }

    private void Update()
    {
        float now = Time.time;
        if (!automatic || !enemy || enemy.Resolution != EnemyInstance.ResolutionState.Alive ||
            enemy.Health.IsProtected || BossEntranceCinematicState.IsPlaying ||
            Time.deltaTime <= 0f || now < nextCombatShot) return;

        int left = FindReadySlot(leftSockets, leftReadyAt, leftIndex, now);
        int right = FindReadySlot(rightSockets, rightReadyAt, rightIndex, now);
        if (left < 0 && right < 0) return;
        TrapInstance target = FindTarget();
        if (!target) return;

        bool useRight = right >= 0 && (preferRight || left < 0);
        Transform socket = useRight ? rightSockets[right] : leftSockets[left];
        if (!Fire(socket, target.transform.position, target)) return;

        if (useRight)
        {
            rightReadyAt[right] = now + SlotCooldown;
            rightIndex = (right + 1) % rightSockets.Length;
        }
        else
        {
            leftReadyAt[left] = now + SlotCooldown;
            leftIndex = (left + 1) % leftSockets.Length;
        }
        nextCombatShot = now + rippleDelay;
        preferRight = !useRight;
    }

    private TrapInstance FindTarget()
    {
        TrapInstance best = null;
        bool bestElevated = false;
        float bestDistance = float.PositiveInfinity;
        Vector3 origin = transform.position;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        foreach (TrapInstance trap in TrapInstance.ActiveTraps)
        {
            if (!trap || !trap.isActiveAndEnabled || trap.IsDestroyed || !trap.CanBeTargetedByEnemies) continue;
            Vector3 offset = trap.transform.position - origin;
            if (Mathf.Abs(offset.y) > CombatHeight) continue;
            offset.y = 0f;
            float distance = offset.sqrMagnitude;
            if (distance > CombatRange * CombatRange || Vector3.Dot(forward, offset) < -.0001f) continue;

            bool elevated = trap.OwnerGrid && trap.OwnerGrid.Surface is TrapPlacementGrid.SurfaceKind.Platform
                or TrapPlacementGrid.SurfaceKind.ElevatedInterceptionRoad;
            if (best && ((bestElevated && !elevated) || (bestElevated == elevated && distance >= bestDistance))) continue;
            best = trap;
            bestElevated = elevated;
            bestDistance = distance;
        }
        return best;
    }

    private static int FindReadySlot(Transform[] sockets, float[] readyAt, int start, float now)
    {
        for (int offset = 0; offset < readyAt.Length; offset++)
        {
            int index = (start + offset) % readyAt.Length;
            Transform socket = sockets[index];
            if (now >= readyAt[index] && socket && socket.gameObject.activeInHierarchy) return index;
        }
        return -1;
    }

    private static bool Ready(Transform[] sockets) =>
        sockets != null && sockets.Length > 0 && sockets[0] && sockets[0].gameObject.activeInHierarchy;

    [ContextMenu("预览左侧对地导弹")]
    private void PreviewLeft() => FireAhead(true);
    [ContextMenu("预览右侧对地导弹")]
    private void PreviewRight() => FireAhead(false);

    private void FireAhead(bool left)
    {
        var sockets = left ? leftSockets : rightSockets;
        if (!Ready(sockets)) return;
        Transform socket = sockets[left ? leftIndex : rightIndex];
        if (!socket) return;
        Vector3 ahead = Vector3.ProjectOnPlane(socket.forward, Vector3.up).normalized;
        Vector3 aim = socket.position + ahead * (left ? 23f : 26f);
        if (!FirstSurface(aim, Vector3.down, 14f, transform, groundHits, out RaycastHit ground)) return;
        if (left) FireLeft(ground.point);
        else FireRight(ground.point);
    }

    public void FireLeft(Vector3 target) => Fire(leftSockets, ref leftIndex, target);
    public void FireRight(Vector3 target) => Fire(rightSockets, ref rightIndex, target);

    private void Fire(Transform[] sockets, ref int index, Vector3 target)
    {
        if (sockets == null || sockets.Length == 0 || !Fire(sockets[index], target)) return;
        index = (index + 1) % sockets.Length;
    }

    private bool Fire(Transform socket, Vector3 aimPoint, TrapInstance target = null)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || BossEntranceCinematicState.IsPlaying ||
            !shot || !ignition || !socket || !socket.gameObject.activeInHierarchy) return false;
        Instantiate(ignition, socket.position, socket.rotation).Play();
        Instantiate(shot, socket.position, socket.rotation).Launch(transform, aimPoint, target);
        return true;
    }

    // Ignore the walker's single bounding box, which extends well past both pod faces.
    internal static bool FirstSurface(Vector3 start, Vector3 direction, float distance,
        Transform owner, RaycastHit[] buffer, out RaycastHit nearest, bool skipEnemies = false)
    {
        nearest = default;
        int count = Physics.RaycastNonAlloc(start, direction, buffer, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == buffer.Length)
        {
            buffer = Physics.RaycastAll(start, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            count = buffer.Length;
        }
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = buffer[i];
            if (owner && hit.collider.transform.IsChildOf(owner)) continue;
            if (skipEnemies && hit.collider.GetComponentInParent<EnemyHealth>()) continue;
            if (!nearest.collider || hit.distance < nearest.distance) nearest = hit;
        }
        return nearest.collider != null;
    }
}
