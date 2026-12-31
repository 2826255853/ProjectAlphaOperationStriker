using UnityEngine;

/// <summary>Plays one authored XM777 effect and removes it after all particles finish.</summary>
[DisallowMultipleComponent]
public sealed class XM777VfxPlayback : MonoBehaviour
{
    [SerializeField, Min(0f)] private float minimumLifetime = 0.25f;
    [SerializeField] private Transform groundWave;
    [SerializeField] private Light flashLight;
    private float peakIntensity;
    private const float FlashDuration = 0.075f;
    private float elapsed;
    private float lifetime;
    private bool playing;

    public void Play()
    {
        if (groundWave != null) PlaceGroundWave();
        ParticleSystem[] systems = GetComponentsInChildren<ParticleSystem>();
        lifetime = minimumLifetime;
        elapsed = 0f;
        playing = true;
        if (flashLight != null)
        {
            if (peakIntensity == 0f) peakIntensity = flashLight.intensity;
            flashLight.intensity = peakIntensity;
            flashLight.enabled = true;
        }
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem system = systems[i];
            if (system == null) continue;
            system.Play(false);
            ParticleSystem.MainModule main = system.main;
            lifetime = Mathf.Max(lifetime, main.startDelay.constantMax + main.duration + main.startLifetime.constantMax);
        }
    }

    private void PlaceGroundWave()
    {
        // The predicted hit can be at torso height. Only the dust and pressure front follow the floor.
        Vector3 origin = transform.position + Vector3.up * 0.35f;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 4f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        foreach (var hit in hits)
        {
            if (hit.distance >= nearest || hit.normal.y < 0.45f || hit.rigidbody != null
                || hit.collider is CharacterController || hit.collider.GetComponentInParent<EnemyInstance>() != null
                || hit.collider.GetComponentInParent<TrapInstance>() != null) continue;
            nearest = hit.distance;
            groundWave.SetPositionAndRotation(hit.point + hit.normal * 0.055f,
                Quaternion.FromToRotation(Vector3.up, hit.normal));
        }
        groundWave.gameObject.SetActive(nearest < float.PositiveInfinity);
    }

    private void Update() => Advance(Time.deltaTime);

    /// <summary>Deterministic lifetime step used by runtime and EditMode verification.</summary>
    public void Advance(float deltaTime)
    {
        if (!playing || deltaTime <= 0f) return;
        elapsed += deltaTime;
        if (flashLight != null && flashLight.enabled)
        {
            float remaining = Mathf.Clamp01(1f - elapsed / FlashDuration);
            flashLight.intensity = peakIntensity * remaining * remaining;
            flashLight.enabled = remaining > 0f;
        }
        if (elapsed < lifetime) return;
        playing = false;
        if (Application.isPlaying) Destroy(gameObject);
        else DestroyImmediate(gameObject);
    }
}
