using UnityEngine;

/// <summary>Resolve brass against scenery while excluding the enclosing boss hitbox.</summary>
[RequireComponent(typeof(ParticleSystem))]
public sealed class TF04BrassSound : MonoBehaviour
{
    [SerializeField] private AudioSource impact;
    private readonly RaycastHit[] hits = new RaycastHit[8];
    private ParticleSystem cases;
    private ParticleSystem.Particle[] particles;
    private Transform owner;
    private float nextSound;

    private void Awake()
    {
        cases = GetComponent<ParticleSystem>();
        particles = new ParticleSystem.Particle[cases.main.maxParticles];
        var boss = GetComponentInParent<TF04CannonEffects>();
        var grenadeLauncher = GetComponentInParent<TF04GrenadeLauncherEffects>();
        owner = boss ? boss.transform : grenadeLauncher ? grenadeLauncher.transform : transform.root;
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f || cases.particleCount == 0) return;
        int count = cases.GetParticles(particles);
        bool changed = false;
        for (int i = 0; i < count; i++)
        {
            ref ParticleSystem.Particle particle = ref particles[i];
            Vector3 velocity = particle.velocity;
            float dt = Mathf.Min(Time.deltaTime, particle.startLifetime - particle.remainingLifetime);
            Vector3 step = velocity * dt;
            if (step.sqrMagnitude < .000001f) continue;
            Vector3 start = particle.position - step;
            int found = Physics.RaycastNonAlloc(start, step, hits, step.magnitude + .022f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int j = 0; j < found; j++)
            {
                if (hits[j].transform.IsChildOf(owner)) continue;
                if (nearest < 0 || hits[j].distance < hits[nearest].distance) nearest = j;
            }
            if (nearest < 0) continue;
            RaycastHit contact = hits[nearest];
            float speed = -Vector3.Dot(velocity, contact.normal);
            particle.position = contact.point + contact.normal * .027f;
            particle.velocity = Vector3.ProjectOnPlane(velocity, contact.normal) * .61f
                + contact.normal * (speed * .28f);
            if (speed < 1.2f) particle.remainingLifetime = 0f;
            changed = true;
            if (speed < 1f || Time.time < nextSound) continue;
            impact.transform.position = contact.point;
            impact.pitch = .93f + Mathf.Repeat(Time.time * 7.25f, .17f);
            impact.PlayOneShot(impact.clip, Mathf.Clamp01(speed * .14f));
            nextSound = Time.time + .043f;
        }
        if (changed) cases.SetParticles(particles, count);
    }
}
