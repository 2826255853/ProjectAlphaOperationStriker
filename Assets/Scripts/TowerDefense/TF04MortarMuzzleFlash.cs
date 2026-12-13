using UnityEngine;

/// <summary>Brief muzzle flame, propellant smoke, pressure front, and report.</summary>
public sealed class TF04MortarMuzzleFlash : MonoBehaviour
{
    [SerializeField] private ParticleSystem flame;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private ParticleSystem pressureWave;
    [SerializeField] private Light flash;
    [SerializeField] private AudioSource report;
    [SerializeField] private float lifetime = 3.5f;
    private float age;

    public void Play()
    {
        age = 0f;
        flame.Emit(28);
        smoke.Emit(25);
        pressureWave.Emit(1);
        flash.enabled = true;
        report.Play();
    }

    private void Update()
    {
        age += Time.deltaTime;
        flash.intensity = 18f * Mathf.Pow(Mathf.Clamp01(1f - age / .13f), 2f);
        flash.enabled = age < .13f;
        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (report != null) report.Stop();
    }
}
