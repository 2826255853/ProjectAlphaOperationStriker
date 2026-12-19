using UnityEngine;

/// <summary>World-space firing effects shared by the Hurricane presentation and enemy prefabs.</summary>
public sealed class HurricaneDroneGunEffects : MonoBehaviour
{
    [SerializeField] ParticleSystem core;
    [SerializeField] ParticleSystem flame;
    [SerializeField] ParticleSystem sparks;
    [SerializeField] ParticleSystem muzzleSmoke;
    [SerializeField] ParticleSystem portSmoke;
    [SerializeField] ParticleSystem spentCases;
    [SerializeField] Light flashLight;

    const float LightDuration = 0.048f;
    float flashUntil;
    float particlesUntil;
    float longestParticleLife;

    public float RemainingLifetime => Mathf.Max(0f, particlesUntil - Time.time);

    internal Material TracerMaterial => sparks != null ? sparks.GetComponent<ParticleSystemRenderer>().sharedMaterial : null;

    void Awake()
    {
        longestParticleLife = Mathf.Max(core.main.startLifetime.constantMax,
            flame.main.startLifetime.constantMax, sparks.main.startLifetime.constantMax,
            muzzleSmoke.main.startLifetime.constantMax, portSmoke.main.startLifetime.constantMax,
            spentCases.main.startLifetime.constantMax, LightDuration);
    }

    public void Emit(Transform muzzle, Transform ejectionPort)
    {
        // Moving the emitters between shots leaves the earlier particles in world space.
        transform.SetPositionAndRotation(muzzle.position, muzzle.rotation);
        portSmoke.transform.SetPositionAndRotation(ejectionPort.position, ejectionPort.rotation);
        spentCases.transform.SetPositionAndRotation(ejectionPort.position, ejectionPort.rotation);

        core.Emit(2);
        flame.Emit(3);
        sparks.Emit(5);
        muzzleSmoke.Emit(6);
        portSmoke.Emit(2);
        spentCases.Emit(1);

        flashUntil = Time.time + LightDuration;
        particlesUntil = Time.time + longestParticleLife;
        flashLight.intensity = 2.5f;
        flashLight.enabled = true;
        enabled = true;
    }

    void LateUpdate()
    {
        float remaining = Mathf.Clamp01((flashUntil - Time.time) / LightDuration);
        flashLight.intensity = 2.5f * remaining * remaining;
        if (remaining > 0f)
            return;

        flashLight.enabled = false;
        enabled = false;
    }
}
