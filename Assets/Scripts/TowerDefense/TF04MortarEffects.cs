using UnityEngine;

/// <summary>Visual and audio cues for the TF-04 twin mortar launchers.</summary>
[DisallowMultipleComponent]
public sealed class TF04MortarEffects : MonoBehaviour
{
    [SerializeField] private Transform leftMuzzle;
    [SerializeField] private Transform rightMuzzle;
    [SerializeField] private TF04MortarMuzzleFlash muzzlePrefab;
    [SerializeField] private TF04MortarShot shotPrefab;
    [SerializeField] private TF04MortarExplosion explosionPrefab;

    public void FireLeft(Vector3 target) => Fire(leftMuzzle, target);
    public void FireRight(Vector3 target) => Fire(rightMuzzle, target);

    public void Explode(Vector3 position, Vector3 normal)
    {
        if (!Application.isPlaying || explosionPrefab == null) return;
        Instantiate(explosionPrefab, position, Quaternion.LookRotation(normal)).Play();
    }

    private void Fire(Transform muzzle, Vector3 target)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || muzzle == null || muzzlePrefab == null || shotPrefab == null) return;
        Instantiate(muzzlePrefab, muzzle.position, muzzle.rotation).Play();
        Instantiate(shotPrefab, muzzle.position, muzzle.rotation).Launch(target, explosionPrefab);
    }
}
