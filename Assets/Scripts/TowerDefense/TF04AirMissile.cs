using UnityEngine;

/// <summary>Visual flight to a world-space cue. The root tracks the nose of the airframe.</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class TF04AirMissile : MonoBehaviour
{
    public const float Length = 1.52f;
    [SerializeField] private Transform fins;
    [SerializeField] private GameObject motor;
    [SerializeField] private ParticleSystem wake;
    [SerializeField] private TF04GroundMissileBurst ignition, airburst;

    private readonly RaycastHit[] hits = new RaycastHit[8];
    private Transform owner;
    private AudioSource rush;
    private Vector3 start, axis, target, finScale;
    private float age, duration, arrival;
    private bool paused;
    private const float ExitTime = .105f;
    private const float IgniteTime = .16f;

    public void Launch(Transform launcher, Vector3 point)
    {
        owner = launcher;
        start = transform.position;
        axis = transform.forward;
        target = point;
        finScale = fins.localScale;
        SetSpan(.27f);
        rush = GetComponent<AudioSource>();
        duration = Mathf.Max(.12f, Vector3.Distance(ExitPoint, point) / 52f);
        arrival = IgniteTime + duration;
    }

    private Vector3 ExitPoint => start + axis * (Length + 1.1f);

    private Vector3 Position(float time)
    {
        if (time <= IgniteTime) return Vector3.Lerp(start, ExitPoint, time / IgniteTime);
        float t = Mathf.Clamp01((time - IgniteTime) / duration);
        Vector3 bend = ExitPoint + axis * Mathf.Min(duration * 14f, 9f);
        return Vector3.Lerp(Vector3.Lerp(ExitPoint, bend, t), Vector3.Lerp(bend, target, t), t);
    }

    private void Update()
    {
        if (!rush) return;
        if (paused != (Time.timeScale == 0f))
        {
            paused = !paused;
            if (paused) rush.Pause();
            else rush.UnPause();
        }

        if (paused) return;
        float end = Mathf.Min(age + Time.deltaTime, arrival);
        while (age < end)
        {
            // Sample the bend and the ignition cue even when a frame spans the whole exit.
            float limit = age < IgniteTime ? Mathf.Min(end, IgniteTime) : end;
            age = Mathf.Min(limit, age + .016f);
            Vector3 next = Position(age);
            Vector3 delta = next - transform.position;
            if (delta.sqrMagnitude > 1e-10f)
            {
                Vector3 direction = delta.normalized;
                if (TF04GroundMissileEffects.FirstSurface(transform.position, direction, delta.magnitude,
                    owner, hits, out RaycastHit hit))
                {
                    Burst(hit.point);
                    return;
                }
                transform.SetPositionAndRotation(next,
                    Quaternion.FromToRotation(transform.forward, direction) * transform.rotation);
            }
            if (age >= IgniteTime && !motor.activeSelf)
            {
                motor.SetActive(true);
                Instantiate(ignition, motor.transform.position, transform.rotation).Play();
                rush.Play();
            }
        }
        SetSpan(Mathf.SmoothStep(.27f, 1f, Mathf.InverseLerp(ExitTime, IgniteTime, age)));
        rush.pitch = Mathf.Lerp(.8f, 1.13f, (age - IgniteTime) / .32f);
        if (age >= arrival) Burst(target);
    }

    private void SetSpan(float span) =>
        fins.localScale = Vector3.Scale(finScale, new Vector3(span, span, 1f));

    private void Burst(Vector3 point)
    {
        Instantiate(airburst, point, transform.rotation).Play();
        if (motor.activeSelf)
        {
            wake.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            wake.transform.SetParent(null, true);
            Destroy(wake.gameObject, wake.main.startLifetime.constantMax + .1f);
        }
        Destroy(gameObject);
    }
}
