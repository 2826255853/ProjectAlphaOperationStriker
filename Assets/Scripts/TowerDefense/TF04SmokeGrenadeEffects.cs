using System.Collections;
using UnityEngine;

/// <summary>Smoke grenade launch, flight, impact and lingering screen for TF-04.</summary>
[DisallowMultipleComponent]
public sealed class TF04SmokeGrenadeEffects : MonoBehaviour
{
    [SerializeField] private Transform leftLauncher;
    [SerializeField] private Transform rightLauncher;
    [SerializeField, Min(1f)] private float interval = 24f;
    [SerializeField, Min(.1f)] private float flightTime = 1.25f;
    [SerializeField, Min(1f)] private float throwDistance = 8f;
    [SerializeField, Min(.5f)] private float throwHeight = 3f;
    [SerializeField, Min(1f)] private float smokeDuration = 9f;
    [SerializeField] private bool automatic = true;
    [SerializeField] private AudioClip releaseSound;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private GameObject burstPrefab;
    [SerializeField] private ParticleSystem screenPrefab;
    [SerializeField] private GameObject grenadeModel;

    private EnemyInstance enemy;
    private float nextLaunch;
    private bool leftNext = true;

    private void Awake()
    {
        enemy = GetComponent<EnemyInstance>();
        nextLaunch = Time.time + interval;
    }

    private void Update()
    {
        if (!automatic || !Application.isPlaying || enemy == null
            || enemy.Resolution != EnemyInstance.ResolutionState.Alive || Time.time < nextLaunch) return;
        nextLaunch = Time.time + interval;
        Fire(leftNext ? leftLauncher : rightLauncher);
        leftNext = !leftNext;
    }

    public void FireLeft() => Fire(leftLauncher);
    public void FireRight() => Fire(rightLauncher);

    /// <summary>Holds automatic launches while a cinematic owns the boss.</summary>
    public void SuspendAutomaticLaunch() => nextLaunch = float.PositiveInfinity;

    /// <summary>Restarts the configured interval from the moment combat is handed back.</summary>
    public void ResumeAutomaticLaunch() => nextLaunch = Time.time + interval;

    private void Fire(Transform launcher)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || launcher == null) return;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        float sideSign = launcher == leftLauncher ? -1f : 1f;
        Vector3 target = transform.position + forward * throwDistance + launcher.right * (sideSign * 2f);
        RaycastHit[] hits = Physics.RaycastAll(target + Vector3.up * 20f, Vector3.down, 40f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float groundY = float.NegativeInfinity;
        Vector3 groundNormal = Vector3.up;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.point.y <= groundY) continue;
            groundY = hit.point.y;
            groundNormal = hit.normal;
        }
        if (float.IsNegativeInfinity(groundY)) target.y = launcher.position.y;
        else
        {
            target.y = groundY + .04f;
            target = Vector3.ProjectOnPlane(target - new Vector3(0f, groundY, 0f), groundNormal)
                + new Vector3(0f, groundY + .04f, 0f);
        }
        StartCoroutine(ThrowGrenade(launcher, target));
    }

    private IEnumerator ThrowGrenade(Transform launcher, Vector3 target)
    {
        if (grenadeModel == null) yield break;
        var grenade = Instantiate(grenadeModel);
        grenade.name = "TF-04 Smoke Grenade";
        grenade.transform.position = launcher.position;
        Vector3 start = launcher.position;
        PlayAt(launcher.position, releaseSound, .8f);
        PlayAt(launcher.position, launchSound, .92f);
        float elapsed = 0f;
        while (elapsed < flightTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flightTime);
            grenade.transform.position = Vector3.Lerp(start, target, t) + Vector3.up * (throwHeight * 4f * t * (1f - t));
            Vector3 tangent = (target - start) + Vector3.up * (throwHeight * 4f * (1f - 2f * t));
            if (tangent.sqrMagnitude > .001f)
                grenade.transform.rotation = Quaternion.LookRotation(tangent.normalized, Vector3.up)
                    * Quaternion.AngleAxis(elapsed * 720f, Vector3.forward);
            yield return null;
        }
        grenade.transform.position = target;
        PlayAt(target, impactSound, .82f);
        SpawnSmoke(target);
        Destroy(grenade);
    }

    private void SpawnSmoke(Vector3 position)
    {
        if (burstPrefab) Instantiate(burstPrefab, position, Quaternion.identity);
        if (!screenPrefab) return;

        // Only the sustained emitter changes duration. The initial billows stay a one-shot.
        ParticleSystem screen = Instantiate(screenPrefab, position, Quaternion.identity);
        var main = screen.main;
        if (!Mathf.Approximately(main.duration, smokeDuration))
        {
            main.stopAction = ParticleSystemStopAction.None;
            screen.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            main.duration = smokeDuration;
            main.stopAction = ParticleSystemStopAction.Destroy;
            screen.Play(true);
        }
    }

    private static void PlayAt(Vector3 position, AudioClip clip, float volume)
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
