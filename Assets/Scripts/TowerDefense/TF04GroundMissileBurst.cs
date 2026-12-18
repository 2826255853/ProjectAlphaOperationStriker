using UnityEngine;

/// <summary>Timed light and spatial sound for the launch puff and the surface-aligned blast.</summary>
[RequireComponent(typeof(AudioSource))]
public sealed class TF04GroundMissileBurst : MonoBehaviour
{
    [SerializeField] private float flashSeconds = .18f;
    [SerializeField] private float lifetime = 4f;
    private float age, peak;
    [SerializeField] private Light flash;
    private AudioSource voice;
    private bool paused;

    public void Play()
    {
        peak = flash.intensity;
        voice = GetComponent<AudioSource>();
        voice.pitch = Random.Range(.96f, 1.04f);
        voice.Play();
        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        if (!voice) return;
        if (paused != (Time.timeScale == 0f))
        {
            paused = !paused;
            if (paused) voice.Pause();
            else voice.UnPause();
        }
        if (!flash.enabled) return;
        age += Time.deltaTime;
        float fade = Mathf.Clamp01(1f - age / flashSeconds);
        flash.intensity = peak * fade * fade;
        flash.enabled = fade > 0f;
    }
}
