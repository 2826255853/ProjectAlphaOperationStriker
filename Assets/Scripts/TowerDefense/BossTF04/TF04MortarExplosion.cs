using UnityEngine;

/// <summary>Standalone high explosive impact for the TF-04 mortar.</summary>
public sealed class TF04MortarExplosion : MonoBehaviour
{
    [SerializeField] private ParticleSystem fireball;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private ParticleSystem fragments;
    [SerializeField] private ParticleSystem pressureWave;
    [SerializeField] private Light flash;
    [SerializeField] private AudioSource blast;
    [SerializeField] private float lifetime = 5f;
    private float age;

    public void Play()
    {
        age = 0f;
        fireball.Emit(30);
        smoke.Emit(24);
        fragments.Emit(42);
        pressureWave.Emit(1);
        flash.enabled = true;
        blast.Play();
    }

    private void Update()
    {
        age += Time.deltaTime;
        flash.intensity = 28f * Mathf.Pow(Mathf.Clamp01(1f - age / .2f), 2f);
        flash.enabled = age < .2f;
        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (blast != null) blast.Stop();
    }
}
