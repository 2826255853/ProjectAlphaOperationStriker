using UnityEngine;

public sealed class TF04CannonFlash : MonoBehaviour
{
    [SerializeField] private ParticleSystem core;
    [SerializeField] private ParticleSystem flame;
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private ParticleSystem pressure;
    [SerializeField] private ParticleSystem cases;
    [SerializeField] private ParticleSystem vent;
    [SerializeField] private Light spill;
    [SerializeField] private LineRenderer tracer;
    [SerializeField] private AudioSource report;
    [SerializeField] private AudioClip[] variations;
    [SerializeField] private AudioSource action;
    [SerializeField] private AudioSource flyby;
    [SerializeField] private AudioSource impact;

    private const float FlashTime = .074f;
    private const float TraceLength = 3.25f;
    private const float TraceSpeed = 172f;
    private Vector3 origin;
    private Vector3 direction;
    private float distance;
    private float shotTime;
    private int variation;
    private bool paused;
    private AudioSource[] voices;

    private void Awake()
    {
        voices = new[] { report, action, flyby, impact };
    }

    public void Emit(Transform muzzle, Transform outlet)
    {
        const float previewDistance = 28f;
        float length = Physics.Raycast(muzzle.position, muzzle.forward, out RaycastHit hit, previewDistance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : previewDistance;
        Emit(muzzle, outlet, muzzle.forward, length);
    }

    internal void Emit(Transform muzzle, Transform outlet, Vector3 shotDirection, float shotDistance)
    {
        origin = muzzle.position;
        direction = shotDirection;
        distance = shotDistance;
        transform.SetPositionAndRotation(origin, muzzle.rotation);
        cases.transform.SetPositionAndRotation(outlet.position, outlet.rotation);
        vent.transform.SetPositionAndRotation(outlet.position, outlet.rotation);
        core.Emit(3);
        flame.Emit(6);
        sparks.Emit(5);
        pressure.Emit(1);
        smoke.Emit(6);
        vent.Emit(2);
        cases.Emit(1);
        spill.enabled = true;
        spill.intensity = 9f;
        shotTime = Time.time;
        tracer.enabled = distance > .1f;
        UpdateTrace(0f);
        report.PlayOneShot(variations[variation]);
        variation = (variation + 1) % variations.Length;
        action.transform.position = outlet.position;
        action.Play();
        if (tracer.enabled) flyby.Play();
    }

    private void LateUpdate()
    {
        bool pause = Time.timeScale == 0f;
        if (paused != pause)
        {
            paused = pause;
            foreach (AudioSource voice in voices)
            {
                if (paused) voice.Pause();
                else voice.UnPause();
            }
        }
        if (paused) return;
        float age = Time.time - shotTime;
        if (spill.enabled)
        {
            float t = Mathf.Clamp01(1f - age / FlashTime);
            spill.intensity = 9f * t * t;
            spill.enabled = t > 0f;
        }
        if (tracer.enabled) UpdateTrace(age);
    }

    private void UpdateTrace(float age)
    {
        float head = .45f + age * TraceSpeed;
        float tail = Mathf.Max(0f, head - TraceLength);
        Vector3 tip = origin + direction * Mathf.Min(head, distance);
        tracer.SetPosition(0, origin + direction * tail);
        tracer.SetPosition(1, tip);
        flyby.transform.position = tip;
        if (tail >= distance) tracer.enabled = false;
    }

    public void Clear()
    {
        paused = false;
        spill.enabled = tracer.enabled = false;
        foreach (AudioSource voice in voices) voice.Stop();
        foreach (ParticleSystem layer in GetComponentsInChildren<ParticleSystem>(true))
            layer.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
