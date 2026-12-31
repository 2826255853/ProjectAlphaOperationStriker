using UnityEngine;

internal static class EnemyHitImpactFx
{
    private static GameObject bloodImpact;
    private static GameObject electricImpact;

    public static void Play(EnemyHealth health, Vector3? hitPoint, Vector3 hitNormal)
    {
        if (!Application.isPlaying || health == null) return;

        GameObject prefab = health.HitEffectType switch
        {
            EnemyHitEffectType.Blood => bloodImpact != null
                ? bloodImpact
                : bloodImpact = Resources.Load<GameObject>("EnemyHitImpacts/BloodImpact"),
            EnemyHitEffectType.ElectricSparks => electricImpact != null
                ? electricImpact
                : electricImpact = Resources.Load<GameObject>("EnemyHitImpacts/ElectricImpact"),
            _ => null,
        };

        if (prefab == null) return;

        Vector3 position;
        Quaternion rotation;
        if (hitPoint.HasValue)
        {
            position = hitPoint.Value + hitNormal * 0.035f;
            rotation = Quaternion.FromToRotation(Vector3.forward, hitNormal);
        }
        else
        {
            position = health.TryGetComponent(out Collider body) && body.enabled
                ? body.bounds.center
                : health.transform.position + Vector3.up * 0.9f;
            rotation = Quaternion.FromToRotation(Vector3.forward, Vector3.up);
        }

        GameObject impact = Object.Instantiate(prefab, position, rotation);
        Object.Destroy(impact, 1.2f);
    }
}
