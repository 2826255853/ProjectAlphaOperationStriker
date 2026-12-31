using UnityEngine;

/// <summary>Transient launch flash, smoke, casing and sound for one TF-04 grenade.</summary>
public sealed class TF04GrenadeShot : MonoBehaviour
{
    [SerializeField] private ParticleSystem flash;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private ParticleSystem cases;
    [SerializeField] private Light spill;
    [SerializeField] private AudioSource report;
    [SerializeField] private AudioSource action;
    [SerializeField] private float lifetime = 2.2f;
    private float started;

    public void Play(Transform outlet)
    {
        started = Time.time;
        flash.Emit(8);
        smoke.Emit(7);
        if (outlet != null)
        {
            cases.transform.SetPositionAndRotation(outlet.position, outlet.rotation);
            cases.Emit(1);
            action.transform.position = outlet.position;
            action.Play();
        }
        spill.enabled = true;
        report.Play();
    }

    private void Update()
    {
        float age = Time.time - started;
        spill.intensity = 14f * Mathf.Pow(Mathf.Clamp01(1f - age / .11f), 2f);
        spill.enabled = age < .11f;
        if (age >= lifetime) Destroy(gameObject);
    }

    private void OnDisable()
    {
        if (report != null) report.Stop();
        if (action != null) action.Stop();
    }
}
