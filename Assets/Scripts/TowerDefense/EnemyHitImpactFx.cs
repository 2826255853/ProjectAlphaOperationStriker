using UnityEngine;

/// <summary>Creates short, procedural impact bursts for enemy damage.</summary>
internal static class EnemyHitImpactFx
{
    private static Material particleMaterial;

    public static void Play(EnemyHealth health, float appliedDamage)
    {
        if (health == null || !Application.isPlaying) return;

        EnemyHitEffectType effect = health.HitEffectType;
        if (effect == EnemyHitEffectType.None) return;

        bool sparks = effect == EnemyHitEffectType.ElectricSparks;
        var burst = new GameObject(sparks ? "Enemy Electric Hit" : "Enemy Blood Hit");
        burst.transform.position = health.transform.position + Vector3.up * 0.9f;
        ParticleSystem particles = burst.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.12f;
        main.startLifetime = sparks ? new ParticleSystem.MinMaxCurve(0.12f, 0.3f)
            : new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
        main.startSpeed = sparks ? new ParticleSystem.MinMaxCurve(2.5f, 5.5f)
            : new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
        main.startSize = sparks ? new ParticleSystem.MinMaxCurve(0.035f, 0.09f)
            : new ParticleSystem.MinMaxCurve(0.045f, 0.12f);
        main.startColor = sparks
            ? new ParticleSystem.MinMaxGradient(new Color(0.25f, 0.8f, 1f), Color.white)
            : new ParticleSystem.MinMaxGradient(new Color(0.48f, 0.015f, 0.025f), new Color(0.85f, 0.06f, 0.08f));
        main.gravityModifier = sparks ? 0.25f : 1.25f;
        main.maxParticles = 24;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = sparks ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.velocityScale = sparks ? 0.12f : 0f;
        renderer.lengthScale = sparks ? 2.8f : 1f;
        renderer.material = GetParticleMaterial();

        particles.Play();
        particles.Emit(sparks ? 12 : Mathf.Clamp(8 + Mathf.RoundToInt(appliedDamage * 0.15f), 8, 18));
        Object.Destroy(burst, sparks ? 0.65f : 0.9f);
    }

    private static Material GetParticleMaterial()
    {
        if (particleMaterial != null) return particleMaterial;
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
            ?? Shader.Find("Particles/Standard Unlit")
            ?? Shader.Find("Sprites/Default");
        if (shader == null) return null;
        particleMaterial = new Material(shader) { name = "Enemy Hit Particle Material" };
        return particleMaterial;
    }
}
