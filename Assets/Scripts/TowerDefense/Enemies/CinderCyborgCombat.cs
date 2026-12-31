using UnityEngine;

/// <summary>CC19 swipes at arm's length and commits to one fixed impact after a chase.</summary>
internal sealed class CinderCyborgCombat
{
    // TODO(确认): 追击速度、重击倍率和落点半径待实战调平。
    public const float ChaseSpeedMultiplier = 1.6f;
    public const float SlamMultiplier = 2.5f;
    private const float SlamRadius = 0.75f;
    private const float ChaseCooldown = 5f;

    private readonly Transform body;
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private Vector3 slamPoint;
    private float nextChaseTime;
    private float slamElapsed;

    public bool Chasing { get; set; }
    public bool DirectSwipe { get; set; }
    public bool PerformingSlam { get; private set; }

    public CinderCyborgCombat(Transform body) => this.body = body;

    public bool CanStartChase(PlayerHealth player)
    {
        if (!player || Time.time < nextChaseTime) return false;
        Vector3 offset = player.FeetPosition - body.position;
        offset.y = 0f;
        // TODO(确认): 初次锁定取正面 180 度，已锁定后允许转身跟随。
        return Vector3.Dot(body.forward, offset) > 0f;
    }

    public void FinishSlam()
    {
        Reset();
        nextChaseTime = Time.time + ChaseCooldown;
    }

    public void Reset()
    {
        DirectSwipe = false;
        Chasing = false;
        PerformingSlam = false;
    }

    public void ResetForPool()
    {
        Reset();
        slamElapsed = 0f;
        slamPoint = default;
        nextChaseTime = 0f;
    }

    public void BeginAttack(Vector3 target)
    {
        PerformingSlam = Chasing;
        slamElapsed = 0f;
        slamPoint = target;
    }

    public bool AdvanceSlam(float attackDelta, out bool impact)
    {
        float previous = slamElapsed;
        slamElapsed += attackDelta;
        impact = previous < CinderCyborgAnimation.ImpactTime && slamElapsed >= CinderCyborgAnimation.ImpactTime;
        return slamElapsed >= CinderCyborgAnimation.SlamDuration;
    }

    public bool InSlamArea(PlayerHealth player)
    {
        Vector3 offset = player.FeetPosition - slamPoint;
        offset.y = 0f;
        return offset.sqrMagnitude <= SlamRadius * SlamRadius;
    }

    public bool CanSee(PlayerHealth player, float range, float heightTolerance)
    {
        if (!player || !player.isActiveAndEnabled || player.IsDead) return false;
        Vector3 feet = player.FeetPosition;
        Vector3 delta = feet - body.position;
        if (Mathf.Abs(delta.y) > heightTolerance || delta.sqrMagnitude > range * range) return false;

        Vector3 eye = body.position + Vector3.up * 1.6f;
        Vector3 sight = feet + Vector3.up - eye;
        int count = Physics.RaycastNonAlloc(eye, sight.normalized, hits, sight.magnitude,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Transform obstacle = hits[i].collider.transform;
            if (!obstacle.IsChildOf(body) && !obstacle.IsChildOf(player.transform)) return false;
        }
        return count < hits.Length;
    }
}
