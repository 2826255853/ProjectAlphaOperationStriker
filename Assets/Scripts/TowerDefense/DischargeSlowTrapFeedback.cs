using System.Collections.Generic;
using UnityEngine;

/// <summary>Footfall-sensitive, non-damaging electrical feedback for DS-04.</summary>
public sealed class DischargeSlowTrapFeedback : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float pulseInterval = 0.42f;
    private readonly Dictionary<EnemyHealth, int> enemyZones = new Dictionary<EnemyHealth, int>();
    private readonly HashSet<EnemyHealth> current = new HashSet<EnemyHealth>();
    private readonly List<EnemyHealth> cleanup = new List<EnemyHealth>();
    private readonly ParticleSystem[][] arcs = new ParticleSystem[4][];
    private AudioSource audioSource;
    [SerializeField] private AudioClip pulseClip;
    private AudioSource pulseSource;
    private Light[] statusLights;
    private Material[] emissionMaterials;
    private Color[] emissionBase;
    private Light[] zoneLights;
    private float nextPulse;
    private float lastActivity;

    private void Awake()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 2f;
        audioSource.maxDistance = 11f;
        audioSource.volume = 0f;
        audioSource.clip = CreateHum();
        pulseSource = gameObject.AddComponent<AudioSource>();
        pulseSource.playOnAwake = false;
        pulseSource.spatialBlend = 1f;
        pulseSource.minDistance = 1f;
        pulseSource.maxDistance = 8f;
        pulseSource.volume = 0.32f;
        pulseSource.clip = pulseClip;
        Light[] lights = GetComponentsInChildren<Light>(true);
        statusLights = System.Array.FindAll(lights, light => light.name.StartsWith("Status Lamp"));
        for (int i = 0; i < statusLights.Length; i++)
        {
            statusLights[i].enabled = true;
            statusLights[i].intensity = 0.14f;
        }
        zoneLights = new Light[4];
        for (int zone = 0; zone < zoneLights.Length; zone++)
        {
            Transform indicator = transform.Find("Zone " + zone.ToString("00") + " Active Light");
            zoneLights[zone] = indicator != null ? indicator.GetComponent<Light>() : null;
        }
        ParticleSystem[] systems = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < 4; i++)
        {
            arcs[i] = System.Array.FindAll(systems, p => p.gameObject.name.StartsWith("Arc Zone " + i.ToString("00") + " "));
        }
        emissionMaterials = new Material[4];
        emissionBase = new Color[4];
        for (int zone = 0; zone < 4; zone++)
        {
            Transform glow = transform.Find("Zone Glow " + zone.ToString("00"));
            emissionMaterials[zone] = glow != null ? glow.GetComponent<Renderer>().material : null;
            if (emissionMaterials[zone] == null) continue;
            emissionMaterials[zone].EnableKeyword("_EMISSION");
            emissionBase[zone] = emissionMaterials[zone].GetColor("_EmissionColor");
            SetZoneIntensity(zone, 0f);
        }
    }

    private void Update()
    {
        if (!audioSource.isPlaying) audioSource.Play();
        current.Clear();
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!IsOverlapping(enemy)) continue;
            current.Add(enemy);
            enemyZones[enemy] = NearestZone(enemy.transform.position);
        }

        bool active = current.Count > 0;
        if (active) lastActivity = Time.time;
        bool recentlyActive = active || Time.time - lastActivity < 0.24f;
        float gain = active ? 0.095f : recentlyActive ? 0.055f : 0f;
        audioSource.volume = Mathf.MoveTowards(audioSource.volume, gain, Time.deltaTime * 0.75f);

        for (int i = 0; i < 4; i++)
        {
            bool zoneActive = false;
            foreach (int zone in enemyZones.Values) zoneActive |= zone == i && active;
            SetZoneIntensity(i, zoneActive ? 1.0f : 0f);
            if (zoneLights[i] != null) zoneLights[i].intensity = zoneActive ? 1.1f : 0.12f;
        }
        for (int i = 0; i < statusLights.Length; i++)
        {
            statusLights[i].intensity = i < 2
                ? Mathf.Lerp(0.1f, 0.55f, 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f + i))
                : (active ? 1.15f : 0.14f);
        }

        if (active && Time.time >= nextPulse)
        {
            nextPulse = Time.time + pulseInterval;
            foreach (EnemyHealth enemy in current)
            {
                int zone = enemyZones[enemy];
                for (int pair = 0; pair < arcs[zone].Length; pair++)
                    arcs[zone][pair].Emit(Random.Range(3, 6));
                if (pulseSource != null && pulseClip != null && !pulseSource.isPlaying)
                    pulseSource.PlayOneShot(pulseClip, Random.Range(0.72f, 1f));
            }
        }

        cleanup.Clear();
        foreach (EnemyHealth enemy in enemyZones.Keys)
            if (enemy == null || !current.Contains(enemy)) cleanup.Add(enemy);
        foreach (EnemyHealth enemy in cleanup) enemyZones.Remove(enemy);
    }

    private bool IsOverlapping(EnemyHealth enemy)
    {
        if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead || TrapSplashTargetFilter.IsFlying(enemy)) return false;
        Collider body = enemy.GetComponentInChildren<Collider>();
        Vector3 feet = body != null && body.enabled
            ? new Vector3(body.bounds.center.x, body.bounds.min.y, body.bounds.center.z)
            : enemy.transform.position;
        Vector3 local = transform.InverseTransformPoint(feet);
        return Mathf.Abs(local.x) < 0.98f && Mathf.Abs(local.z) < 0.98f
            && local.y >= -0.04f && local.y < 0.48f;
    }

    private int NearestZone(Vector3 worldPosition)
    {
        Vector3 local = transform.InverseTransformPoint(worldPosition);
        return (local.x > 0f ? 1 : 0) + (local.z > 0f ? 2 : 0);
    }

    private void SetZoneIntensity(int zone, float intensity)
    {
        Material material = emissionMaterials[zone];
        if (material != null) material.SetColor("_EmissionColor", emissionBase[zone] * (intensity > 0.5f ? 2.4f : 0f));
    }

    private AudioClip CreateHum()
    {
        const int samples = 16384, rate = 22050;
        var data = new float[samples];
        uint seed = 740921;
        for (int i = 0; i < samples; i++)
        {
            seed = 1664525 * seed + 1013904223;
            float noise = ((seed >> 9) / 8388608f - 1f) * 0.18f;
            float t = i / (float)rate;
            data[i] = Mathf.Clamp((Mathf.Sin(t * 2f * Mathf.PI * 82f) * 0.65f
                + Mathf.Sin(t * 2f * Mathf.PI * 164f) * 0.24f + noise) * 0.32f, -1f, 1f);
        }
        var clip = AudioClip.Create("DS04 Transformer Idle", samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
