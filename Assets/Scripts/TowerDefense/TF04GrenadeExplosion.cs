using UnityEngine;

/// <summary>Standalone grenade detonation effects for the TF-04.</summary>
public sealed class TF04GrenadeExplosion : MonoBehaviour
{
    [SerializeField] private ParticleSystem fireball;
    [SerializeField] private ParticleSystem soot;
    [SerializeField] private ParticleSystem debris;
    [SerializeField] private ParticleSystem pressure;
    [SerializeField] private Light flash;
    [SerializeField] private AudioSource blast;
    [SerializeField] private float lifetime = 4.5f;
    private float started;

    public void Play()
    {
        started = Time.time;
        fireball.Emit(22);
        soot.Emit(18);
        debris.Emit(28);
        pressure.Emit(1);
        blast.Play();
        flash.enabled = true;
    }

    private void Update()
    {
        float age = Time.time - started;
        flash.intensity = 22f * Mathf.Pow(Mathf.Clamp01(1f - age / .16f), 2f);
        flash.enabled = age < .16f;
        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (blast != null) blast.Stop();
    }
}
