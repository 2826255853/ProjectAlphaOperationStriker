using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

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

    internal static void Launch(HurricaneDroneEnemy source, Vector3 origin, Vector3 aimPoint,
        float speed, float damage, bool canHitPlayer, TrapInstance aimedTrap, Material trailMaterial)
    {
        Vector3 displacement = aimPoint - origin;
        float aimDistance = displacement.magnitude;
        if (aimDistance < 0.001f)
            return;

        var instance = new GameObject("Hurricane Cannon Round");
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
            DamageTrap(aimedTrap);
            return;
        }

        if (closest.collider != null)
        {
            StopAt(closest.point);
            HitCollider(closest.collider);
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
        if (trail != null)
        {
            trail.AddPosition(position);
            trail.emitting = false;
        }
        Destroy(gameObject, TrailLifetime);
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
        trail.startColor = new Color(1f, 0.9f, 0.62f, 1f);
        trail.endColor = new Color(1f, 0.34f, 0.08f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.AddPosition(origin);
    }
}
