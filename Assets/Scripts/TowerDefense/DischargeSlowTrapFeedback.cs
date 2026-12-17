using System.Collections.Generic;
using UnityEngine;

/// <summary>Applies DS-04's slow and drives electrical feedback from the same footfalls.</summary>
[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(TrapInstance))]
public sealed class DischargeSlowTrapFeedback : MonoBehaviour
{
    [SerializeField, Min(0.05f)] private float pulseInterval = 0.42f;
    private HashSet<EnemyHealth> affected = new HashSet<EnemyHealth>();
    private HashSet<EnemyHealth> occupants = new HashSet<EnemyHealth>();
    private readonly ParticleSystem[][] arcs = new ParticleSystem[4][];
    private readonly float[] nextPulse = new float[4];
    private readonly float[] zoneGlow = new float[4];
    private int activeZones;
    private TrapInstance trap;
    private AudioSource audioSource;
    private AudioClip humClip;
    [SerializeField] private AudioClip pulseClip;
    private AudioSource pulseSource;
    private Light[] statusLights;
    private readonly Renderer[,] levelIndicators = new Renderer[2, 4];
    private int displayedLevel = -1;
    private readonly Renderer[] glowRenderers = new Renderer[4];
    private readonly Color[] emissionBase = new Color[4];
    private MaterialPropertyBlock glowProperties;
    private Light[] zoneLights;

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        audioSource.spatialBlend = 1f;
        audioSource.minDistance = 2f;
        audioSource.maxDistance = 11f;
        audioSource.volume = 0f;
        humClip = CreateHum();
        audioSource.clip = humClip;
        pulseSource = gameObject.AddComponent<AudioSource>();
        pulseSource.playOnAwake = false;
        pulseSource.spatialBlend = 1f;
        pulseSource.minDistance = 1f;
        pulseSource.maxDistance = 8f;
        pulseSource.volume = 0.32f;
        pulseSource.clip = pulseClip;
        Light[] lights = GetComponentsInChildren<Light>(true);
        statusLights = System.Array.FindAll(lights, light => light.name.StartsWith("Status Lamp"));
        for (int group = 0; group < levelIndicators.GetLength(0); group++)
        for (int segment = 0; segment < levelIndicators.GetLength(1); segment++)
        {
            Transform indicator = transform.Find(LevelIndicatorName(group, segment));
            if (indicator != null) levelIndicators[group, segment] = indicator.GetComponent<Renderer>();
        }
        UpdateLevelIndicators(0);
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
        glowProperties = new MaterialPropertyBlock();
        for (int zone = 0; zone < 4; zone++)
        {
            Transform glow = transform.Find("Zone Glow " + zone.ToString("00"));
            if (glow == null || !glow.TryGetComponent(out Renderer renderer)) continue;
            glowRenderers[zone] = renderer;
            emissionBase[zone] = renderer.sharedMaterial.GetColor("_EmissionColor");
            SetZoneIntensity(zone, 0f);
        }
    }

    private void Update()
    {
        bool operational = trap.isActiveAndEnabled && trap.IsOperational;
        int zones = 0;
        if (operational)
        {
            // TODO(确认): 最高等级沿用现有四级升级规则，待玩法定稿。
            float slow = trap.UpgradeLevel * 0.1f;
            foreach (EnemyHealth enemy in EnemyHealth.ActiveEnemies)
            {
                if (!TryGetZone(enemy, out int zone)) continue;
                occupants.Add(enemy);
                enemy.SetSlow(this, slow, slow);
                zones |= 1 << zone;
            }
        }

        foreach (EnemyHealth enemy in affected)
            if (enemy != null && !occupants.Contains(enemy)) enemy.RemoveSlow(this);
        affected.Clear();
        (affected, occupants) = (occupants, affected);

        if (zones != 0 && !audioSource.isPlaying) audioSource.Play();
        audioSource.volume = Mathf.MoveTowards(audioSource.volume, zones != 0 ? 0.095f : 0f, Time.deltaTime * 0.75f);
        if (zones == 0 && audioSource.isPlaying && audioSource.volume <= 0f) audioSource.Stop();

        for (int zone = 0; zone < arcs.Length; zone++)
        {
            bool wasActive = (activeZones & (1 << zone)) != 0;
            bool active = (zones & (1 << zone)) != 0;
            zoneGlow[zone] = active ? 1f : Mathf.MoveTowards(zoneGlow[zone], 0f, Time.deltaTime / 0.18f);
            SetZoneIntensity(zone, zoneGlow[zone]);
            if (zoneLights[zone] != null) zoneLights[zone].intensity = 1.1f * zoneGlow[zone];

            if (active && (!wasActive || Time.time >= nextPulse[zone]))
                EmitPulse(zone);
            else if (!active && wasActive)
                ClearArcs(zone);
        }
        activeZones = zones;
        foreach (Light light in statusLights) light.enabled = operational;
        UpdateLevelIndicators(operational ? trap.UpgradeLevel : 0);
    }

    private void EmitPulse(int zone)
    {
        nextPulse[zone] = Time.time + pulseInterval;
        foreach (ParticleSystem arc in arcs[zone])
        {
            if (!arc.isPlaying) arc.Play(false);
            arc.Emit(Random.Range(3, 6));
        }
        if (pulseClip != null && !pulseSource.isPlaying)
            pulseSource.PlayOneShot(pulseClip, Random.Range(0.72f, 1f));
    }

    private void ClearArcs(int zone)
    {
        foreach (ParticleSystem arc in arcs[zone])
            arc.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDisable()
    {
        foreach (EnemyHealth enemy in affected)
            if (enemy != null) enemy.RemoveSlow(this);
        affected.Clear();
        if (audioSource == null) return;
        audioSource.Stop();
        audioSource.volume = 0f;
        pulseSource.Stop();
        for (int zone = 0; zone < arcs.Length; zone++)
        {
            if ((activeZones & (1 << zone)) != 0) ClearArcs(zone);
            zoneGlow[zone] = 0f;
            SetZoneIntensity(zone, 0f);
            if (zoneLights[zone] != null) zoneLights[zone].intensity = 0f;
        }
        activeZones = 0;
        foreach (Light light in statusLights) light.enabled = false;
        UpdateLevelIndicators(0);
    }

    private void OnDestroy()
    {
        if (humClip != null) Destroy(humClip);
    }

    private bool TryGetZone(EnemyHealth enemy, out int zone)
    {
        zone = 0;
        if (enemy.IsDead || !enemy.IsTargetable || TrapSplashTargetFilter.IsFlying(enemy)) return false;
        // Ground routes place the enemy root at the feet. Use its current pose rather
        // than collider bounds, which can lag behind transform-driven movement.
        Vector3 local = transform.InverseTransformPoint(enemy.transform.position);
        if (local.x < -1f || local.x >= 1f || local.z < -1f || local.z >= 1f
            || local.y < -0.04f || local.y >= 0.48f) return false;
        zone = (local.x >= 0f ? 1 : 0) + (local.z >= 0f ? 2 : 0);
        return true;
    }

    private void SetZoneIntensity(int zone, float intensity)
    {
        Renderer renderer = glowRenderers[zone];
        if (renderer == null) return;
        renderer.enabled = intensity > 0f;
        glowProperties.SetColor("_EmissionColor", emissionBase[zone] * (2.4f * intensity));
        renderer.SetPropertyBlock(glowProperties);
    }

    public static string LevelIndicatorName(int group, int segment) => $"Level Indicator {group}.{segment}";

    private void UpdateLevelIndicators(int level)
    {
        if (displayedLevel == level) return;
        displayedLevel = level;
        for (int group = 0; group < levelIndicators.GetLength(0); group++)
        for (int segment = 0; segment < levelIndicators.GetLength(1); segment++)
        {
            Renderer indicator = levelIndicators[group, segment];
            if (indicator != null) indicator.enabled = segment < level;
        }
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
