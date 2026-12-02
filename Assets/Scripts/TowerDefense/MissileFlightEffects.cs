using UnityEngine;

/// <summary>Owns the moving exhaust, stationary launch cloud, and world-space trail for one shot.</summary>
public sealed class MissileFlightEffects : MonoBehaviour
{
    [SerializeField] private ParticleSystem jet;
    [SerializeField] private ParticleSystem smoke;
    [SerializeField] private ParticleSystem launchCloud;
    [SerializeField] private AudioSource motor;
    [SerializeField, Min(0.05f)] private float smokeSpacing = 0.12f;
    [SerializeField, Min(0f)] private float smokeOffsetBehindJet = 0.65f;

    private static MissileFlightEffects prefab;
    private MissileProjectile missile;
    private Vector3 lastNozzle;
    private float distanceToNext;
    private float shutdownTime;
    private float motorVolume;
    private const float ReleaseSeconds = 0.085f;
    private Vector3 SmokeOrigin => transform.position - transform.forward * smokeOffsetBehindJet;

    public static void Launch(MissileProjectile round, Vector3 launchPoint)
    {
        if (prefab == null) prefab = Resources.Load<MissileFlightEffects>("MissileFlightEffects");
        if (prefab == null) return;
        MissileFlightEffects fx = Instantiate(prefab, round.transform, false);
        fx.Begin(round, launchPoint);
    }

    private void Begin(MissileProjectile round, Vector3 launchPoint)
    {
        missile = round;
        missile.Destroyed += EndFlight;
        lastNozzle = SmokeOrigin;
        smoke.transform.SetParent(null, true);
        smoke.Play();
        launchCloud.transform.SetParent(null, true);
        launchCloud.transform.position = launchPoint;
        launchCloud.Play();
        AudioSource ignition = launchCloud.GetComponent<AudioSource>();
        ignition.pitch = Random.Range(0.96f, 1.04f);
        ignition.Play();
        Destroy(launchCloud.gameObject, Mathf.Max(launchCloud.main.startLifetime.constantMax + launchCloud.main.duration,
            ignition.clip.length / ignition.pitch) + 0.1f);

        jet.Play();
        jet.Emit(4);
        motor.pitch = Random.Range(0.95f, 1.04f);
        motorVolume = motor.volume;
        motor.Play();
    }

    private void LateUpdate()
    {
        if (missile != null)
        {
            LaySmoke(SmokeOrigin);
            return;
        }

        motor.volume = motorVolume * Mathf.Clamp01(1f - (Time.time - shutdownTime) / ReleaseSeconds);
    }

    // Sample by distance so a fast shot draws a continuous line even on a long frame.
    private void LaySmoke(Vector3 nozzle)
    {
        Vector3 segment = nozzle - lastNozzle;
        float length = segment.magnitude;
        if (length < 0.0001f) return;
        Vector3 direction = segment / length;
        var puff = new ParticleSystem.EmitParams();
        while (distanceToNext <= length)
        {
            puff.position = lastNozzle + direction * distanceToNext;
            smoke.Emit(puff, 1);
            distanceToNext += smokeSpacing;
        }
        distanceToNext -= length;
        lastNozzle = nozzle;
    }

    private void EndFlight(MissileProjectile round)
    {
        LaySmoke(SmokeOrigin);
        round.Destroyed -= EndFlight;
        missile = null;
        transform.SetParent(null, true);
        jet.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        ReleaseSmoke();
        shutdownTime = Time.time;
        Destroy(gameObject, ReleaseSeconds);
    }

    private void ReleaseSmoke()
    {
        if (smoke == null) return;
        smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        Destroy(smoke.gameObject, smoke.main.startLifetime.constantMax + 0.1f);
        smoke = null;
    }

    private void OnDestroy()
    {
        if (missile != null) missile.Destroyed -= EndFlight;
        if (smoke != null && smoke.transform.parent == null) ReleaseSmoke();
    }
}
