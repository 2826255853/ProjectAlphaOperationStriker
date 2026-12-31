using UnityEngine;

/// <summary>One TF-04 grenade in flight. Its impact and damage outlive the launcher.</summary>
public sealed class TF04GrenadeRound : MonoBehaviour
{
    private const float FlightSpeed = 32f;
    private const float BlastRadius = 2f;
    private const float PeakDamage = 20f;

    private Transform owner;
    private PlayerHealth targetPlayer;
    private TF04GrenadeExplosion explosionPrefab;
    private Vector3 origin;
    private Vector3 target;
    private float arcHeight;
    private float duration;
    private float elapsed;

    internal static void Launch(Vector3 origin, Vector3 target, Transform owner, PlayerHealth player,
        TF04GrenadeExplosion explosionPrefab)
    {
        var round = new GameObject("TF-04 Grenade Round").AddComponent<TF04GrenadeRound>();
        round.transform.position = round.origin = origin;
        round.target = target;
        round.owner = owner;
        round.targetPlayer = player;
        round.explosionPrefab = explosionPrefab;
        float distance = Vector3.Distance(origin, target);
        round.arcHeight = Mathf.Min(distance * .15f, 4f);
        round.duration = Mathf.Max(.15f, distance / FlightSpeed);
    }

    private void Update()
    {
        if (BossEntranceCinematicState.IsPlaying)
        {
            Destroy(gameObject);
            return;
        }
        if (Time.deltaTime <= 0f) return;

        elapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsed / duration);
        Vector3 end = Vector3.Lerp(origin, target, progress) + Vector3.up * (4f * arcHeight * progress * (1f - progress));
        if (TryFindImpact(transform.position, end, out RaycastHit hit))
        {
            Explode(hit.point, hit.normal);
            return;
        }

        transform.position = end;
        if (progress >= 1f) Explode(end, Vector3.up);
    }

    private bool TryFindImpact(Vector3 start, Vector3 end, out RaycastHit impact)
    {
        impact = default;
        Vector3 step = end - start;
        float distance = step.magnitude;
        if (distance <= Mathf.Epsilon) return false;

        float nearest = float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.RaycastAll(start, step / distance, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= nearest) continue;
            Transform hitTransform = hit.collider.transform;
            if (owner && hitTransform.IsChildOf(owner)) continue;
            // The aim point and splash distance both use the player's feet.
            if (targetPlayer && hitTransform.IsChildOf(targetPlayer.transform)) continue;
            nearest = hit.distance;
            impact = hit;
        }
        return impact.collider != null;
    }

    private void Explode(Vector3 point, Vector3 normal)
    {
        Destroy(gameObject);
        if (explosionPrefab) Instantiate(explosionPrefab, point, Quaternion.LookRotation(normal)).Play();

        PlayerHealth player = PlayerHealth.Instance;
        if (!player || player != targetPlayer || !player.isActiveAndEnabled || player.IsDead) return;
        float distance = Vector3.Distance(point, player.FeetPosition);
        float damage = PeakDamage * Mathf.Clamp01(1f - distance / BlastRadius);
        if (damage > 0f) player.TakeDamage(damage, point);
    }
}
