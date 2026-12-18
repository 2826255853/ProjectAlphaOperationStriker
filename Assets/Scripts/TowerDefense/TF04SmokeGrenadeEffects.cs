using UnityEngine;

/// <summary>Smoke grenade launch, flight, impact and lingering screen for TF-04.</summary>
[DisallowMultipleComponent]
public sealed class TF04SmokeGrenadeEffects : MonoBehaviour
{
    private const float VolleyCooldown = 20f;

    [SerializeField] private Transform leftLauncher;
    [SerializeField] private Transform rightLauncher;
    [SerializeField] private Transform rearLeftLauncher;
    [SerializeField] private Transform rearRightLauncher;
    [SerializeField, Min(.1f)] private float flightTime = 1.25f;
    [SerializeField, Min(1f)] private float throwDistance = 8f;
    [SerializeField, Min(.5f)] private float throwHeight = 3f;
    [SerializeField] private bool automatic = true;
    [SerializeField] private AudioClip releaseSound;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private GameObject burstPrefab;
    [SerializeField] private ParticleSystem screenPrefab;
    [SerializeField] private GameObject grenadeModel;

    private EnemyInstance enemy;
    private EnemyHealth health;
    private float nextLaunch;
    private bool automaticLaunchSuspended;

    private void Awake()
    {
        enemy = GetComponent<EnemyInstance>();
        health = GetComponent<EnemyHealth>();
    }

    private void OnEnable()
    {
        if (health != null) health.PlayerWeaponDamaged += OnPlayerWeaponDamaged;
    }

    private void OnDisable()
    {
        if (health != null) health.PlayerWeaponDamaged -= OnPlayerWeaponDamaged;
    }

    private void OnPlayerWeaponDamaged(EnemyHealth damagedHealth)
    {
        if (!automatic || automaticLaunchSuspended || BossEntranceCinematicState.IsPlaying
            || enemy == null || enemy.Resolution != EnemyInstance.ResolutionState.Alive
            || damagedHealth.IsDead || damagedHealth.IsProtected || Time.time < nextLaunch) return;

        nextLaunch = Time.time + VolleyCooldown;
        FireLeft();
        FireRight();
        Fire(rearLeftLauncher, -1f, -1f);
        Fire(rearRightLauncher, -1f, 1f);
    }

    public void FireLeft() => Fire(leftLauncher, 1f, -1f);
    public void FireRight() => Fire(rightLauncher, 1f, 1f);

    /// <summary>Holds automatic launches while a cinematic owns the boss.</summary>
    public void SuspendAutomaticLaunch() => automaticLaunchSuspended = true;

    /// <summary>Allows player weapon hits to trigger a volley after combat is handed back.</summary>
    public void ResumeAutomaticLaunch() => automaticLaunchSuspended = false;

    private void Fire(Transform launcher, float forwardSign, float sideSign)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || launcher == null || grenadeModel == null) return;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 target = transform.position + forward * (forwardSign * throwDistance) + right * (sideSign * 2f);
        RaycastHit[] hits = Physics.RaycastAll(target + Vector3.up * 20f, Vector3.down, 40f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        target.y = launcher.position.y;
        float groundY = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.transform == transform || hit.transform.IsChildOf(transform)) continue;
            if (hit.point.y <= groundY) continue;
            groundY = hit.point.y;
            target = hit.point + Vector3.up * .04f;
        }

        var grenade = Instantiate(grenadeModel, launcher.position, launcher.rotation);
        grenade.name = "TF-04 Smoke Grenade";
        TF04SmokeGrenadeFlight.PlayAt(launcher.position, releaseSound, .8f);
        TF04SmokeGrenadeFlight.PlayAt(launcher.position, launchSound, .92f);
        grenade.AddComponent<TF04SmokeGrenadeFlight>().Launch(target, flightTime, throwHeight,
            impactSound, burstPrefab, screenPrefab);
    }
}
