using UnityEngine;
using UnityEngine.Rendering;

/// <summary>A short arc, its reflection on the workpiece, and hot spatter thrown back toward the tool.</summary>
internal sealed class RepairWeldEffect
{
    private const int SparkCount = 14;
    private readonly GameObject root;
    private readonly LineRenderer line;
    private readonly ParticleSystem sparks;
    private readonly ParticleSystem flare;
    private readonly Light glow;
    private readonly ParticleSystem.Particle[] particles = new ParticleSystem.Particle[SparkCount];
    private readonly ParticleSystem.Particle[] halo = new ParticleSystem.Particle[4];
    public bool IsVisible => root.activeSelf;

    public RepairWeldEffect(Transform outlet, Material material)
    {
        root = new GameObject("Weld contact");
        root.transform.SetParent(outlet, false);
        line = root.AddComponent<LineRenderer>();
        line.sharedMaterial = material;
        line.useWorldSpace = true;
        line.positionCount = 4;
        line.numCornerVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.startColor = new Color(.22f, .7f, 1f);
        line.endColor = new Color(.86f, .96f, 1f);
        glow = root.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(.55f, .80f, 1f);
        glow.range = .46f;
        glow.shadows = LightShadows.None;

        sparks = CreateParticles("Weld spatter", material, SparkCount);
        var streaks = sparks.GetComponent<ParticleSystemRenderer>();
        streaks.renderMode = ParticleSystemRenderMode.Stretch;
        streaks.velocityScale = .055f;
        streaks.lengthScale = 1.15f;
        flare = CreateParticles("Arc glow and vapour", material, halo.Length);
    }

    private ParticleSystem CreateParticles(string name, Material material, int capacity)
    {
        var particleObject = new GameObject(name);
        particleObject.transform.SetParent(root.transform, false);
        var system = particleObject.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = capacity;
        var emission = system.emission;
        emission.enabled = false;
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        system.Pause();
        return system;
    }

    public void Hide()
    {
        if (IsVisible) root.SetActive(false);
    }

    public void Show(Vector3 start, Vector3 end, Vector3 up, float elapsed)
    {
        if (!IsVisible) root.SetActive(true);
        Vector3 normal = (start - end).normalized;
        root.transform.position = end + normal * .024f + up * .018f;
        Vector3 across = Vector3.Cross(normal, up).normalized;
        if (across.sqrMagnitude < .1f) across = root.transform.right;
        float pulse = .5f + .5f * Mathf.Sin(elapsed * 107f);
        line.startWidth = .012f + .009f * pulse;
        line.endWidth = .029f + .013f * pulse;
        line.SetPosition(0, start);
        line.SetPosition(1, Vector3.Lerp(start, end, .38f) + across * (.009f * pulse));
        line.SetPosition(2, Vector3.Lerp(start, end, .71f) - across * (.01f * pulse));
        line.SetPosition(3, end);
        glow.intensity = .25f + .48f * pulse;

        for (int i = 0; i < particles.Length; i++)
        {
            float life = .19f + .023f * (i % 6);
            float phase = elapsed / life + i * .618f;
            float age = Mathf.Repeat(phase, 1f) * life;
            float angle = i * 2.4f + Mathf.Floor(phase) * 1.71f;
            Vector3 velocity = normal * (.80f + .48f * Mathf.Cos(angle)) +
                across * (1.32f * Mathf.Sin(angle)) + up * (.68f + .16f * (i % 7));
            particles[i].position = end + velocity * age - up * (3.7f * age * age);
            particles[i].velocity = velocity - up * (7.4f * age);
            particles[i].startSize = Mathf.Lerp(.024f, .006f, age / life);
            particles[i].startColor = Color.Lerp(new Color(1f, .85f, .42f), new Color(1f, .27f, .035f), age / life);
            particles[i].startLifetime = life;
            particles[i].remainingLifetime = life - age;
        }
        sparks.SetParticles(particles, particles.Length);
        for (int i = 0; i < halo.Length; i++)
        {
            float age = Mathf.Repeat(elapsed * 2.8f + i * .33f, 1f);
            bool core = i == 0;
            halo[i].position = root.transform.position + (core ? Vector3.zero :
                up * (.02f + .24f * age) + across * (.032f * Mathf.Sin(i + 5f * age)));
            halo[i].startSize = core ? .095f + .05f * pulse : .055f + .11f * age;
            halo[i].startColor = core ? new Color(.65f, .86f, 1f, .92f) : new Color(.42f, .53f, .63f, .16f * (1f - age));
            halo[i].startLifetime = 1f;
            halo[i].remainingLifetime = 1f;
        }
        flare.SetParticles(halo, halo.Length);
    }
}

