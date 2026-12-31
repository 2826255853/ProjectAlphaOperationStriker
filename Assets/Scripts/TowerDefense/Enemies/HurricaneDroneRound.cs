using UnityEngine;
using ShadowCastingMode = UnityEngine.Rendering.ShadowCastingMode;
using UnityEngine.SceneManagement;
using UnityEngine.Pool;

[AddComponentMenu("")]
internal sealed class HurricaneDroneRound : MonoBehaviour
{
    private const float TravelPastAimPoint = 6f;
    private const float TrailLifetime = 0.18f;
    private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static MaterialPropertyBlock trailProperties;

    private HurricaneDroneEnemy source;
    private TrapInstance aimedTrap;
    private TrailRenderer trail;
    private Vector3 origin;
    private Vector3 direction;
    private Vector3 aimPoint;
    private float speed;
    private float damage;
    private float aimDistance;
    private float travelled;
    private bool canHitPlayer;
    private float explosionRadius;
    private Color trailColor;

    internal static void Launch(HurricaneDroneEnemy source, Vector3 origin, Vector3 aimPoint,
        float speed, float damage, bool canHitPlayer, TrapInstance aimedTrap, Material trailMaterial,
        float explosionRadius = 0f, Color trailColor = default)
    {
        Vector3 displacement = aimPoint - origin;
        float aimDistance = displacement.magnitude;
        if (aimDistance < 0.001f)
            return;

        var instance = new GameObject(explosionRadius > 0f ? "Typhoon 60mm Railgun Round" : "Hurricane Cannon Round");
        SceneManager.MoveGameObjectToScene(instance, source.gameObject.scene);
        instance.transform.position = origin;
        var round = instance.AddComponent<HurricaneDroneRound>();
        round.source = source;
        round.aimedTrap = aimedTrap;
        round.origin = origin;
        round.aimPoint = aimPoint;
        round.direction = displacement / aimDistance;
        round.aimDistance = aimDistance;
        round.speed = Mathf.Max(1f, speed);
        round.damage = damage;
        round.canHitPlayer = canHitPlayer;
        round.explosionRadius = Mathf.Max(0f, explosionRadius);
        round.trailColor = trailColor;
        round.AddTrail(trailMaterial);
    }

    private void LateUpdate()
    {
        float range = aimDistance + TravelPastAimPoint;
        float nextDistance = Mathf.Min(travelled + speed * Time.deltaTime, range);
        float step = nextDistance - travelled;
        if (step <= 0f)
            return;

        var hits = HitBuffer;
        Vector3 position = transform.position;
        int count = Physics.RaycastNonAlloc(position, direction, hits, step, ~0, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
        {
            hits = Physics.RaycastAll(position, direction, step, ~0, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }

        RaycastHit closest = default;
        float closestDistance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.distance >= closestDistance || (source != null && hit.collider.transform.IsChildOf(source.transform)))
                continue;
            closest = hit;
            closestDistance = hit.distance;
        }

        // Some traps have no solid colliders. Their fixed aim point can still receive a round.
        if (nextDistance >= aimDistance && travelled <= aimDistance && aimDistance - travelled < closestDistance
            && HurricaneDroneEnemy.CanTargetTrap(aimedTrap)
            && (HurricaneDroneEnemy.TrapAimPoint(aimedTrap.transform) - aimPoint).sqrMagnitude < 0.01f)
        {
            StopAt(aimPoint);
            if (explosionRadius <= 0f) DamageTrap(aimedTrap);
            return;
        }

        if (closest.collider != null)
        {
            StopAt(closest.point);
            if (explosionRadius <= 0f) HitCollider(closest.collider);
            return;
        }

        travelled = nextDistance;
        transform.position = origin + direction * travelled;
        if (travelled >= range)
            StopAt(transform.position);
    }

    private void HitCollider(Collider hit)
    {
        PlayerHealth player = canHitPlayer ? hit.GetComponentInParent<PlayerHealth>() : null;
        if (player != null && player.isActiveAndEnabled && !player.IsDead)
        {
            player.TakeDamage(damage, origin);
            if (source != null)
                source.RecordHit(player.transform, damage);
            return;
        }

        TrapInstance trap = hit.GetComponentInParent<TrapInstance>();
        if (HurricaneDroneEnemy.CanTargetTrap(trap))
            DamageTrap(trap);
    }

    private void DamageTrap(TrapInstance trap)
    {
        trap.TakeDamageFrom(damage, origin);
        if (source != null)
            source.RecordHit(trap.transform, damage);
    }

    private void StopAt(Vector3 position)
    {
        transform.position = position;
        enabled = false;
        if (explosionRadius > 0f) Explode(position);
        if (trail != null)
        {
            trail.AddPosition(position);
            trail.emitting = false;
        }
        Destroy(gameObject, TrailLifetime);
    }

    private void Explode(Vector3 position)
    {
        // TODO(确认): 台风范围伤害按距离线性递减，接触点 80、2 米边缘为 0。
        // Snapshot because a lethal hit removes a trap from ActiveTraps immediately.
        using var trapLease = ListPool<TrapInstance>.Get(out var traps);
        traps.AddRange(TrapInstance.ActiveTraps);
        foreach (var trap in traps)
        {
            if (!HurricaneDroneEnemy.CanTargetTrap(trap) || trap.gameObject.scene != gameObject.scene) continue;
            float distance = DistanceToTarget(trap.transform, HurricaneDroneEnemy.TrapAimPoint(trap.transform), position);
            float amount = damage * Mathf.Clamp01(1f - distance / explosionRadius);
            if (amount <= 0f) continue;
            trap.TakeDamageFrom(amount, position);
            if (source != null) source.RecordHit(trap.transform, amount);
        }
        PlayerHealth player = canHitPlayer ? PlayerHealth.Instance : null;
        if (player == null || !player.isActiveAndEnabled || player.IsDead || player.gameObject.scene != gameObject.scene) return;
        float playerDistance = DistanceToTarget(player.transform, player.FeetPosition + Vector3.up * 1.1f, position);
        float playerDamage = damage * Mathf.Clamp01(1f - playerDistance / explosionRadius);
        if (playerDamage <= 0f) return;
        player.TakeDamage(playerDamage, position);
        if (source != null) source.RecordHit(player.transform, playerDamage);
    }

    private static float DistanceToTarget(Transform target, Vector3 fallback, Vector3 position)
    {
        float distance = Vector3.Distance(fallback, position);
        using var colliderLease = ListPool<Collider>.Get(out var colliders);
        target.GetComponentsInChildren(false, colliders);
        foreach (var collider in colliders)
        {
            if (!collider.enabled || collider.isTrigger || collider is MeshCollider { convex: false }) continue;
            distance = Mathf.Min(distance, Vector3.Distance(collider.ClosestPoint(position), position));
        }
        return distance;
    }

    private void AddTrail(Material material)
    {
        if (material == null)
            return;

        trail = gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial = material;
        // Keep the additive blend without stretching the spark texture over the whole streak.
        if (trailProperties == null)
        {
            trailProperties = new MaterialPropertyBlock();
            trailProperties.SetTexture(BaseMap, Texture2D.whiteTexture);
        }
        trail.SetPropertyBlock(trailProperties);
        trail.time = TrailLifetime;
        trail.minVertexDistance = 0.05f;
        trail.startWidth = 0.16f;
        trail.endWidth = 0.02f;
        trail.startColor = explosionRadius > 0f ? trailColor : new Color(1f, 0.9f, 0.62f, 1f);
        trail.endColor = explosionRadius > 0f
            ? new Color(trailColor.r, trailColor.g, trailColor.b, 0f) : new Color(1f, 0.34f, 0.08f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.AddPosition(origin);
    }
}
