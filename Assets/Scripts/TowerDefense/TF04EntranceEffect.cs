using UnityEngine;

/// <summary>One-shot effects play on spawn. The residual plume outlives the flash.</summary>
public sealed class TF04EntranceEffect : MonoBehaviour
{
    [SerializeField, Min(.1f)] private float lifetime = 5f;
    [SerializeField] private Light flash;
    [SerializeField, Min(.01f)] private float flashDuration = .24f;
    private float peak;
    private float elapsed;

    private void Start()
    {
        Destroy(gameObject, lifetime);
        if (flash == null) enabled = false;
        else peak = flash.intensity;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float remaining = Mathf.Clamp01(1f - elapsed / flashDuration);
        flash.intensity = peak * remaining * remaining;
        if (remaining > 0f) return;
        flash.enabled = false;
        enabled = false;
    }
}
