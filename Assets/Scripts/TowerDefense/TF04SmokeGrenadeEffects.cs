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
    [SerializeField, Min(1f)] private float smokeDuration = 9f;
    [SerializeField] private bool automatic = true;
    [SerializeField] private AudioClip releaseSound;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private Material smokeMaterial;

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

    private void Fire(Transform launcher)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || launcher == null) return;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
        Vector3 target = transform.position + forward * 5.5f + launcher.right * (launcher == leftLauncher ? -2.4f : 2.4f);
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
        if (float.IsNegativeInfinity(groundY)) target.y = transform.position.y;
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
        var grenade = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        grenade.name = "TF-04 Smoke Grenade";
        grenade.transform.position = launcher.position;
        grenade.transform.localScale = Vector3.one * .28f;
        grenade.GetComponent<Collider>().enabled = false;
        var renderer = grenade.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(.12f, .15f, .16f));
        else if (material.HasProperty("_Color")) material.color = new Color(.12f, .15f, .16f);
        renderer.sharedMaterial = material;
        AudioSource launch = grenade.AddComponent<AudioSource>();
        launch.playOnAwake = false;
        launch.spatialBlend = 1f;
        launch.minDistance = 4f;
        launch.maxDistance = 90f;
        launch.pitch = Random.Range(.94f, 1.04f);
        launch.PlayOneShot(null);

        Vector3 start = launcher.position;
        PlayAt(launcher.position, releaseSound, .8f);
        PlayAt(launcher.position, launchSound, .92f);
        float elapsed = 0f;
        while (elapsed < flightTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / flightTime);
            grenade.transform.position = Vector3.Lerp(start, target, t) + Vector3.up * (2.2f * 4f * t * (1f - t));
            grenade.transform.Rotate(Vector3.right, 900f * Time.deltaTime, Space.Self);
            yield return null;
        }
        grenade.transform.position = target;
        PlayAt(target, impactSound, .82f);
        SpawnSmoke(target);
        Destroy(material);
        Destroy(grenade);
    }

    private void SpawnSmoke(Vector3 position)
    {
        var cloud = new GameObject("TF-04 Smoke Screen");
        cloud.transform.position = position;
        ParticleSystem particles = cloud.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.duration = smokeDuration;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, 1.15f);
        main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.4f);
        main.startColor = new Color(.30f, .33f, .34f, .48f);
        main.maxParticles = 180;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = particles.emission;
        emission.rateOverTime = 18f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 1.1f;
        shape.radiusThickness = .8f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.y = new ParticleSystem.MinMaxCurve(.28f, .72f);
        var noise = particles.noise;
        noise.enabled = true;
        noise.strength = .55f;
        noise.frequency = .22f;
        var color = particles.colorOverLifetime;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(.27f, .30f, .32f), 0f), new GradientColorKey(new Color(.44f, .46f, .46f), .5f), new GradientColorKey(new Color(.48f, .49f, .48f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.58f, .16f), new GradientAlphaKey(.48f, .72f), new GradientAlphaKey(0f, 1f) });
        color.color = gradient;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = smokeMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Play();
        Destroy(cloud, smokeDuration + 8f);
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
