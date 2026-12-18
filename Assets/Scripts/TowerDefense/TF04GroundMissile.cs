using UnityEngine;

/// <summary>The pivot follows the nose, so a hit stops at the surface even on a slow frame.</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class TF04GroundMissile : MonoBehaviour
{
    [SerializeField] private Transform fins;
    [SerializeField] private ParticleSystem wake;
    [SerializeField] private TF04GroundMissileBurst impact;
    [SerializeField, Min(1f)] private float speed = 33f;
    [SerializeField, Min(0f)] private float loft = 3.2f;
    public const float Length = 1.592f;
    private const float ExitTime = .105f;

    private Transform owner;
    private Vector3 origin, axis, exit, control, target;
    private float age, duration;
    private AudioSource rush;
    private bool paused;
    private Vector3 finScale;
    private readonly RaycastHit[] hits = new RaycastHit[8];

    public void Launch(Transform launcher, Vector3 point)
    {
        owner = launcher;
        origin = transform.position;
        axis = transform.forward;
        target = point;
        exit = origin + axis * Length;
        float distance = Vector3.Distance(exit, target);
        duration = Mathf.Max(.25f, distance / speed);
        control = exit + axis * (distance * .48f) + Vector3.up * Mathf.Min(loft * 2f, distance * .29f);
        finScale = fins.localScale;
        SetSpan(.32f);
        rush = GetComponent<AudioSource>();
        rush.Play();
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
        age += Time.deltaTime;
        float t = Mathf.Clamp01((age - ExitTime) / duration);
        Vector3 a = Vector3.Lerp(exit, control, t);
        Vector3 b = Vector3.Lerp(control, target, t);
        Vector3 next = age < ExitTime ? Vector3.Lerp(origin, exit, age / ExitTime) : Vector3.Lerp(a, b, t);
        Vector3 delta = next - transform.position;
        if (delta.sqrMagnitude > 1e-8f && TF04GroundMissileEffects.FirstSurface(
                transform.position, delta.normalized, delta.magnitude, owner, hits, out RaycastHit hit))
        {
            Strike(hit.point, hit.normal);
            return;
        }
        if (t >= 1f)
        {
            Strike(target, Vector3.up);
            return;
        }
        Vector3 tangent = Vector3.Lerp(axis, (b - a).normalized, Mathf.Clamp01((age - ExitTime) / .08f));
        transform.SetPositionAndRotation(next, Quaternion.LookRotation(tangent));
        float spread = Mathf.SmoothStep(.32f, 1f, (age - ExitTime) / .08f);
        SetSpan(spread);
        rush.pitch = Mathf.Lerp(.86f, 1.22f, t);
    }

    private void SetSpan(float span) =>
        fins.localScale = new Vector3(finScale.x * span, finScale.y * span, finScale.z);

    private void Strike(Vector3 point, Vector3 normal)
    {
        Instantiate(impact, point + normal * .035f, Quaternion.LookRotation(normal)).Play();
        wake.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        wake.transform.SetParent(null, true);
        Destroy(wake.gameObject, wake.main.startLifetime.constantMax + .1f);
        Destroy(gameObject);
    }
}
