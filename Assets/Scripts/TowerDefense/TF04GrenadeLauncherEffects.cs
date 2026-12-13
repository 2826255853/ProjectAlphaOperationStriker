using UnityEngine;
using System.Collections;

/// <summary>Visual and audio cues for the TF-04 grenade launcher.</summary>
[DisallowMultipleComponent]
public sealed class TF04GrenadeLauncherEffects : MonoBehaviour
{
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform caseOutlet;
    [SerializeField] private TF04GrenadeShot shotPrefab;
    [SerializeField] private TF04GrenadeExplosion explosionPrefab;

    [ContextMenu("预览榴弹发射")]
    public void Fire()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || muzzle == null || shotPrefab == null) return;
        Instantiate(shotPrefab, muzzle.position, muzzle.rotation, transform).Play(caseOutlet);
    }

    public void Explode(Vector3 position, Vector3 normal)
    {
        if (!Application.isPlaying || explosionPrefab == null) return;
        Instantiate(explosionPrefab, position, Quaternion.LookRotation(normal)).Play();
    }

    [ContextMenu("预览榴弹发射与爆炸")]
    public void PreviewSequence()
    {
        if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(PreviewRoutine());
    }

    private IEnumerator PreviewRoutine()
    {
        Fire();
        yield return new WaitForSeconds(.9f);
        if (muzzle == null) yield break;

        Vector3 direction = muzzle.forward;
        Vector3 origin = muzzle.position + direction * 2f;
        Vector3 impact = origin + direction * 24f;
        Vector3 normal = -direction;
        if (Physics.Raycast(origin, direction, out RaycastHit hit, 24f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            impact = hit.point;
            normal = hit.normal;
        }
        Explode(impact, normal);
    }
}
