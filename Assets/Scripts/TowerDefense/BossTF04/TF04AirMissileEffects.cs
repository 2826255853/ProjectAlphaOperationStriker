using UnityEngine;

/// <summary>Controls the eight independently reloading air-defense tubes on the remote station.</summary>
[DisallowMultipleComponent]
public sealed class TF04AirMissileEffects : MonoBehaviour
{
    [SerializeField] private Transform[] leftSockets, rightSockets;
    [SerializeField] private TF04AirMissile shot;
    [SerializeField] private TF04GroundMissileBurst ejection;

    internal const float CombatRange = 50f;
    private const float SlotCooldown = 5f;

    private EnemyInstance enemy;
    private CombatSlot[] combatSlots;
    private int nextCombatSlot;
    private int leftIndex, rightIndex;

    private struct CombatSlot
    {
        public Transform Socket;
        public float ReadyAt;
    }

    private void Awake()
    {
        enemy = GetComponent<EnemyInstance>();
        int leftCount = leftSockets?.Length ?? 0;
        int rightCount = rightSockets?.Length ?? 0;
        combatSlots = new CombatSlot[leftCount + rightCount];
        int slot = 0;
        for (int i = 0; i < Mathf.Max(leftCount, rightCount); i++)
        {
            if (i < leftCount) combatSlots[slot++].Socket = leftSockets[i];
            if (i < rightCount) combatSlots[slot++].Socket = rightSockets[i];
        }
    }

    private void LateUpdate()
    {
        if (!CanFire || Time.deltaTime <= 0f || !enemy || !enemy.isActiveAndEnabled ||
            enemy.Resolution != EnemyInstance.ResolutionState.Alive || !enemy.Health || enemy.Health.IsDead ||
            enemy.Health.IsProtected || TrapAirborneProjectile.ActiveProjectiles.Count == 0) return;

        int start = nextCombatSlot;
        float now = Time.time;
        for (int offset = 0; offset < combatSlots.Length; offset++)
        {
            int index = (start + offset) % combatSlots.Length;
            ref CombatSlot slot = ref combatSlots[index];
            if (now < slot.ReadyAt || !IsUsable(slot.Socket)) continue;
            TrapAirborneProjectile target = FindTarget();
            if (!target) return;

            Spawn(slot.Socket).LaunchInterceptor(transform, target);
            slot.ReadyAt = now + SlotCooldown;
            nextCombatSlot = (index + 1) % combatSlots.Length;
        }
    }

    private TrapAirborneProjectile FindTarget()
    {
        TrapAirborneProjectile best = null;
        Vector3 origin = transform.position;
        float bestDistance = CombatRange * CombatRange;
        foreach (TrapAirborneProjectile projectile in TrapAirborneProjectile.ActiveProjectiles)
        {
            if (!projectile || !projectile.IsTargetable || projectile.AssignedInterceptor ||
                projectile.gameObject.scene != gameObject.scene) continue;
            float distance = (projectile.transform.position - origin).sqrMagnitude;
            if (distance > bestDistance) continue;
            best = projectile;
            bestDistance = distance;
        }
        return best;
    }

    [ContextMenu("预览左侧防空导弹")]
    private void PreviewLeft() => Preview(leftSockets, ref leftIndex);

    [ContextMenu("预览右侧防空导弹")]
    private void PreviewRight() => Preview(rightSockets, ref rightIndex);

    private void Preview(Transform[] sockets, ref int index)
    {
        if (sockets == null || sockets.Length == 0 || !sockets[index]) return;
        Transform tube = sockets[index];
        Fire(sockets, ref index, tube.position + tube.forward * 34f + Vector3.up * 19f);
    }

    public void FireLeft(Vector3 airPoint) => Fire(leftSockets, ref leftIndex, airPoint);
    public void FireRight(Vector3 airPoint) => Fire(rightSockets, ref rightIndex, airPoint);

    private void Fire(Transform[] sockets, ref int index, Vector3 point)
    {
        if (!CanFire || sockets == null || sockets.Length == 0) return;
        Transform tube = sockets[index];
        if (!IsUsable(tube)) return;
        Spawn(tube).Launch(transform, point);
        index = (index + 1) % sockets.Length;
    }

    private bool CanFire => Application.isPlaying && isActiveAndEnabled && Time.timeScale > 0f &&
        !BossEntranceCinematicState.IsPlaying && shot && ejection;

    private static bool IsUsable(Transform tube) => tube && tube.gameObject.activeInHierarchy;

    private TF04AirMissile Spawn(Transform tube)
    {
        Instantiate(ejection, tube.position, tube.rotation).Play();
        return Instantiate(shot, tube.position, tube.rotation);
    }
}
