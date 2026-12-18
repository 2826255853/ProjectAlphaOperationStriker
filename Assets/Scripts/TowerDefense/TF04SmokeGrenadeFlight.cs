using System.Collections;
using UnityEngine;

internal sealed class TF04SmokeGrenadeFlight : MonoBehaviour
{
    private const float SmokeDuration = 5f;

    internal void Launch(Vector3 target, float flightTime, float throwHeight, AudioClip impactSound,
        GameObject burstPrefab, ParticleSystem screenPrefab)
    {
        StartCoroutine(Fly(target, flightTime, throwHeight, impactSound, burstPrefab, screenPrefab));
    }

    private IEnumerator Fly(Vector3 target, float flightTime, float throwHeight, AudioClip impactSound,
        GameObject burstPrefab, ParticleSystem screenPrefab)
    {
        Vector3 start = transform.position;
        float launchTime = Time.time;
        float elapsed;
        while ((elapsed = Time.time - launchTime) < flightTime)
        {
            float progress = elapsed / flightTime;
            transform.position = Vector3.Lerp(start, target, progress)
                + Vector3.up * (throwHeight * 4f * progress * (1f - progress));
            Vector3 tangent = (target - start) + Vector3.up * (throwHeight * 4f * (1f - 2f * progress));
            if (tangent.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up)
                    * Quaternion.AngleAxis(elapsed * 720f, Vector3.forward);
            yield return null;
        }

        PlayAt(target, impactSound, .82f);
        if (burstPrefab) Instantiate(burstPrefab, target, Quaternion.identity);
        if (screenPrefab) Destroy(Instantiate(screenPrefab, target, Quaternion.identity).gameObject, SmokeDuration);
        Destroy(gameObject);
    }

    internal static void PlayAt(Vector3 position, AudioClip clip, float volume)
    {
        if (clip == null) return;
        var audioObject = new GameObject("TF-04 Smoke Grenade Sound");
        audioObject.transform.position = position;
        var source = audioObject.AddComponent<AudioSource>();
        source.spatialBlend = 1f;
        source.minDistance = 5f;
        source.maxDistance = 100f;
        source.volume = volume;
        source.pitch = Random.Range(.96f, 1.04f);
        source.clip = clip;
        source.Play();
        Destroy(audioObject, clip.length + .1f);
    }
}
