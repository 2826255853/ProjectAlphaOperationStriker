using UnityEngine;

/// <summary>Fill gaps between rendered frames without changing the prop's animation.</summary>
[RequireComponent(typeof(ParticleSystem))]
public sealed class TF04EntranceWake : MonoBehaviour
{
    [SerializeField, Min(.03f)] private float spacing = .115f;
    private ParticleSystem plume;
    private Vector3 previous;

    private void OnEnable()
    {
        plume = GetComponent<ParticleSystem>();
        previous = transform.position;
    }

    private void LateUpdate()
    {
        if (!plume.isPlaying || Time.deltaTime <= 0f) return;
        Vector3 delta = transform.position - previous;
        float distance = delta.magnitude;
        if (distance < spacing) return;

        // A teleport starts a new wake instead of drawing a line across the scene.
        if (distance > spacing * plume.main.maxParticles)
        {
            previous = transform.position;
            return;
        }
        Vector3 step = delta * (spacing / distance);
        int count = Mathf.FloorToInt(distance / spacing);
        for (int i = 0; i < count; i++)
        {
            previous += step;
            plume.Emit(new ParticleSystem.EmitParams { position = previous }, 1);
        }
    }
}
