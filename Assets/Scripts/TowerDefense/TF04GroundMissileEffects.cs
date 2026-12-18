using UnityEngine;

/// <summary>Independent four-tube launchers. Combat callers supply a world-space aim point.</summary>
[DisallowMultipleComponent]
public sealed class TF04GroundMissileEffects : MonoBehaviour
{
    [SerializeField] private Transform[] leftSockets;
    [SerializeField] private Transform[] rightSockets;
    [SerializeField] private TF04GroundMissile shot;
    [SerializeField] private TF04GroundMissileBurst ignition;
    // TODO(确认): 战斗选靶接管前，默认每轮向前方地面左右各演示一发，仅作视听表现。
    [SerializeField] private bool automatic = true;
    [SerializeField, Min(2f)] private float interval = 14f;
    [SerializeField, Min(0f)] private float firstDelay = 5f;
    [SerializeField, Range(.15f, 1.5f)] private float rippleDelay = .42f;

    private EnemyInstance enemy;
    private int leftIndex, rightIndex;
    private float remaining;
    private bool rightPending;
    private readonly RaycastHit[] groundHits = new RaycastHit[16];

    private void Awake() => enemy = GetComponent<EnemyInstance>();
    private void OnEnable() => ResetSalvo();

    private void ResetSalvo()
    {
        remaining = firstDelay;
        rightPending = false;
    }

    private void Update()
    {
        if (!automatic || !enemy || enemy.Resolution != EnemyInstance.ResolutionState.Alive ||
            BossEntranceCinematicState.IsPlaying || !shot || !Ready(leftSockets) || !Ready(rightSockets))
        {
            ResetSalvo();
            return;
        }
        remaining -= Time.deltaTime;
        if (remaining > 0f || Time.deltaTime <= 0f) return;
        FireAhead(!rightPending);
        remaining = rightPending ? interval - rippleDelay : rippleDelay;
        rightPending = !rightPending;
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
        if (!Application.isPlaying || !isActiveAndEnabled || BossEntranceCinematicState.IsPlaying ||
            !shot || !ignition || sockets == null || sockets.Length == 0) return;
        Transform socket = sockets[index];
        if (!socket || !socket.gameObject.activeInHierarchy) return;
        index = (index + 1) % sockets.Length;
        Instantiate(ignition, socket.position, socket.rotation).Play();
        Instantiate(shot, socket.position, socket.rotation).Launch(transform, target);
    }

    // Ignore the walker's single bounding box, which extends well past both pod faces.
    internal static bool FirstSurface(Vector3 start, Vector3 direction, float distance,
        Transform owner, RaycastHit[] buffer, out RaycastHit nearest)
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
            if (!nearest.collider || hit.distance < nearest.distance) nearest = hit;
        }
        return nearest.collider != null;
    }
}
