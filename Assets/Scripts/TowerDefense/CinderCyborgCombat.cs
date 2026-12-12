using UnityEngine;

/// <summary>CC19 swipes at arm's length and commits to one fixed impact after a chase.</summary>
internal sealed class CinderCyborgCombat
{
    // TODO(确认): 追击速度、重击倍率和落点半径待实战调平。
    public const float ChaseSpeedMultiplier = 1.6f;
    public const float SlamMultiplier = 2.5f;
    private const float SlamRadius = 0.75f;

    private readonly Transform body;
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private Vector3 slamPoint;

    public bool Chasing { get; set; }
    public bool DirectSwipe { get; set; }
    public bool WindingUpSlam { get; private set; }

    public CinderCyborgCombat(Transform body) => this.body = body;

    public void Reset()
    {
        DirectSwipe = false;
        Chasing = false;
        WindingUpSlam = false;
    }

    public void BeginAttack(Vector3 target)
    {
        WindingUpSlam = Chasing;
        slamPoint = target;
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
