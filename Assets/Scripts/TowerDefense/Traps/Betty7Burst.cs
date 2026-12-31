using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Light))]
public sealed class Betty7Burst : MonoBehaviour
{
    private Light flash;
    private float peak;
    private float elapsed;
    private float lifetime;

    public void Play(float radius, float intensity)
    {
        transform.localScale = Vector3.one * (Mathf.Max(.01f, radius) / .55f);
        flash = GetComponent<Light>();
        flash.range = Mathf.Max(.01f, radius * 6f);
        flash.intensity = peak = intensity;
        elapsed = lifetime = 0f;
        foreach (ParticleSystem layer in GetComponentsInChildren<ParticleSystem>())
        {
            var main = layer.main;
            layer.Play(false);
            lifetime = Mathf.Max(lifetime, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
        }
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (flash && flash.enabled)
        {
            float fade = Mathf.Clamp01(1f - elapsed / .13f);
            flash.intensity = peak * fade * fade;
            flash.enabled = fade > 0f;
        }
        if (elapsed >= lifetime) Destroy(gameObject);
    }
}

