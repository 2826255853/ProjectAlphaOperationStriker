using System.Collections.Generic;
using UnityEngine;

/// <summary>沿地面任务路径冲向核心，接近有效目标时立即引爆。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MonsterPathFollower), typeof(EnemyHealth))]
public sealed class BombHoundEnemy : MonoBehaviour, IEnemyPoolResettable
{
    public const float TriggerRadius = 2f;
    public const float BlastRadius = 5f;
    public const float PeakDamage = 100f;

    private MonsterPathFollower follower;
    private EnemyHealth health;
    public bool Detonated { get; private set; }

    public static float DamageAt(float distance) =>
        PeakDamage * Mathf.Clamp01(1f - distance / BlastRadius);

    private void OnEnable()
    {
        follower = GetComponent<MonsterPathFollower>();
        health = GetComponent<EnemyHealth>();
        follower.InterceptGroundStep = CheckStep;
    }

    private void OnDisable() => follower.InterceptGroundStep = null;

    public void ResetForPool()
    {
        Detonated = false;
        if (follower != null) follower.InterceptGroundStep = null;
    }

    private static bool ValidGroundTrap(TrapInstance trap) =>
        trap && trap.isActiveAndEnabled && !trap.IsDestroyed && trap.CanBeTargetedByEnemies
        && trap.Definition.MountType == TrapMountType.Ground;

    private bool CheckStep(Vector3 step)
    {
        if (Detonated || health.IsDead) return true;
        Vector3 start = transform.position;
        float first = float.PositiveInfinity;
        var player = PlayerHealth.Instance;
        if (player && player.isActiveAndEnabled && !player.IsDead)
            first = Entry(start, step, player.FeetPosition, null);

        if (first > 0f)
        {
            foreach (var trap in TrapInstance.ActiveTraps)
            {
                if (!ValidGroundTrap(trap)) continue;
                first = Mathf.Min(first, Entry(start, step, TrapGroundCollision.Contact(trap, start), trap));
                if (first == 0f) break;
            }
        }
        if (first > 1f) return false;

        transform.position = start + step * first;
        Detonate(transform.position, player);
        return true;
    }

    // 沿实际位移找第一次进入 2 m 的位置。点目标直接求交，矩形占地的最近点会随移动改变。
    private static float Entry(Vector3 start, Vector3 step, Vector3 contact, TrapInstance trap)
    {
        Vector3 offset = contact - start;
        float gap = offset.sqrMagnitude - TriggerRadius * TriggerRadius;
        if (gap <= 0f) return 0f;
        float toward = Vector3.Dot(offset, step);
        if (toward <= 0f || gap > 2f * toward) return float.PositiveInfinity;
        if (!trap || !TrapGroundCollision.TryGetBody(trap, out _))
        {
            float discriminant = toward * toward - step.sqrMagnitude * gap;
            return discriminant < 0f ? float.PositiveInfinity : gap / (toward + Mathf.Sqrt(discriminant));
        }

        // 到凸占地的距离先减后增。先找最近时刻，再在靠近段二分首个接触点。
        const int floatPrecision = 24;
        float lo = 0f, hi = 1f;
        for (int i = 0; i < floatPrecision; i++)
        {
            float t = (lo + hi) * .5f;
            Vector3 p = start + step * t;
            Vector3 delta = TrapGroundCollision.Contact(trap, p) - p;
            if (delta.sqrMagnitude <= TriggerRadius * TriggerRadius)
            {
                hi = t;
                break;
            }
            if (Vector3.Dot(delta, step) > 0f) lo = t;
            else hi = t;
        }
        Vector3 nearest = start + step * hi;
        if ((TrapGroundCollision.Contact(trap, nearest) - nearest).sqrMagnitude > TriggerRadius * TriggerRadius)
            return float.PositiveInfinity;
        for (int i = 0; i < floatPrecision; i++)
        {
            float t = (lo + hi) * .5f;
            if (t == lo || t == hi) break;
            Vector3 p = start + step * t;
            if ((TrapGroundCollision.Contact(trap, p) - p).sqrMagnitude <= TriggerRadius * TriggerRadius) hi = t;
            else lo = t;
        }
        return hi;
    }

    private void Detonate(Vector3 center, PlayerHealth player)
    {
        Detonated = true;
        // 先退出活跃敌人和波次计数，防止同帧到达核心或重复击杀。
        if (TryGetComponent(out EnemyInstance identity))
        {
            identity.DespawnAndRelease();
        }
        else
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
        var traps = new List<TrapInstance>(TrapInstance.ActiveTraps);
        if (player && player.isActiveAndEnabled && !player.IsDead)
        {
            float damage = DamageAt(Vector3.Distance(center, player.FeetPosition));
            if (damage > 0f) player.TakeDamage(damage, center);
        }
        foreach (var trap in traps)
        {
            if (!ValidGroundTrap(trap)) continue;
            float damage = DamageAt(Vector3.Distance(center, TrapGroundCollision.Contact(trap, center)));
            if (damage > 0f) trap.TakeDamageFrom(damage, center);
        }
        SelfDestructBlastFx.Spawn(center, BlastRadius);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, TriggerRadius);
        Gizmos.color = new Color(1f, .65f, .2f);
        Gizmos.DrawWireSphere(transform.position, BlastRadius);
    }
}
