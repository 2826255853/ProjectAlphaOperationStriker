using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
public sealed class TF04LanceBurst : MonoBehaviour
{
    [SerializeField] private Light flashLight;
    [SerializeField] private AnimationCurve flashIntensity;
    [SerializeField] private float lifetime = 4f;

    private AudioSource shotAudio;
    private float firedAt;
    private bool playing;
    private bool audioPaused;

    public void Play()
    {
        firedAt = Time.time;
        playing = true;
        shotAudio = GetComponent<AudioSource>();
        shotAudio.Play();
        flashLight.intensity = flashIntensity.Evaluate(0f);
        flashLight.enabled = true;
        foreach (ParticleSystem layer in GetComponentsInChildren<ParticleSystem>())
            layer.Play(false);
    }

    private void LateUpdate()
    {
        if (!playing) return;
        bool paused = Time.timeScale == 0f;
        if (paused != audioPaused)
        {
            if (paused) shotAudio.Pause();
            else shotAudio.UnPause();
            audioPaused = paused;
        }

        float elapsed = Time.time - firedAt;
        if (elapsed >= lifetime)
        {
            Destroy(gameObject);
            return;
        }
        float intensity = flashIntensity.Evaluate(elapsed);
        flashLight.enabled = intensity > 0f;
        flashLight.intensity = intensity;
    }
}

