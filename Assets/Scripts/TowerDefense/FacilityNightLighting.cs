using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Scene-local lighting rig driven by the facility's wave clock.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(Light))]
public sealed partial class FacilityNightLighting : MonoBehaviour
{
    [SerializeField] private Shader skyShader;
    [SerializeField] private Shader beamShader;
    [SerializeField] private Shader hazeShader;
    [SerializeField] private Shader glowShader;
    [SerializeField] private Shader litShader;

    private static readonly Color Moon = new Color32(0x91, 0xB5, 0xE8, 255);
    private static readonly Color Ambient = new Color32(0x34, 0x47, 0x63, 255);
    private static readonly Color Factory = new Color32(0xFF, 0xD6, 0x9A, 255);
    private static readonly Color Warning = new Color32(0xFF, 0x50, 0x28, 255);
    private static readonly Color Energy = new Color32(0x36, 0xDE, 0xFF, 255);
    private static readonly Color Amber = new Color32(0xFF, 0xB6, 0x5C, 255);
    private static readonly Vector3 MoonDirection = new Vector3(.36f, .46f, -.87f).normalized;

    private readonly List<Object> owned = new();
    private readonly List<(Light lamp, float strength, float hour, Circuit circuit)> lamps = new();
    private readonly List<(Material material, Color emission, float hour, Circuit circuit)> emitters = new();
    private readonly List<(Renderer renderer, Material original, Material night)> replacements = new();
    private readonly List<Light> beacons = new();
    private readonly List<Light> interior = new();
    private readonly List<Renderer> nightEffects = new();
    private Transform rig;
    private Light sun;
    private Color daylight;
    private float brightness;
    private Color baseSunColor;
    private float baseSunIntensity;
    private Vector4 lightning;
    private Material sky, beam, dust, smoke, red, glow;
    private Renderer skyRenderer, haloRenderer;
    private Transform motes;
    private float darkness;
    private float lastLightingHour = float.NaN;

    private T Own<T>(T asset) where T : Object
    {
        owned.Add(asset);
        return asset;
    }

    private void Initialize()
    {
        sun = GetComponent<Light>();
        daylight = sun.color;
        brightness = sun.intensity;
        rig = new GameObject("Facility lighting").transform;
        SceneManager.MoveGameObjectToScene(rig.gameObject, gameObject.scene);
        var hall = GameObject.Find("Facility Interior Lighting");
        if (hall != null && hall.scene == gameObject.scene)
        {
            hall.GetComponentsInChildren(interior);
            interior.RemoveAll(lamp => !lamp.enabled);
        }
        sky = Own(new Material(skyShader));
        sky.SetVector("_MoonDirection", MoonDirection);
        beam = Own(new Material(beamShader));
        glow = Own(new Material(glowShader));
        dust = Own(new Material(hazeShader));
        smoke = Own(new Material(hazeShader));
        smoke.SetFloat("_Smoke", 1f);
        BuildFixtures();
        BuildAtmosphere();
    }

    private static float Fade(float hour, float begin, float end) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(begin, end, hour));

    public void SetHour(float hour)
    {
        if (rig == null) Initialize();
        float clockHour = Mathf.Repeat(hour, 24f);
        // Mirror the evening fades for dawn, keeping their full night values across midnight.
        float lightingHour = Mathf.Max(clockHour, 24f - clockHour);
        float previousHour = lastLightingHour;
        lastLightingHour = lightingHour;
        // Only the sun moves during the day. After moonrise the rig animates in LateUpdate.
        if (lightingHour <= 15.5f && previousHour <= 15.5f) return;
        if (lightingHour >= 19.4f && previousHour >= 19.4f)
        {
            sun.transform.rotation = Quaternion.LookRotation(-MoonDirection);
            return;
        }
        ApplyLighting(lightingHour);
    }

    private void ApplyLighting(float hour)
    {
        darkness = Fade(hour, 16.4f, 19.4f);
        float sunset = Fade(hour, 15.5f, 17.8f);
        float moonrise = Fade(hour, 18f, 19.4f);
        baseSunColor = Color.Lerp(Color.Lerp(daylight, new Color(1f, .63f, .39f), sunset), Moon, moonrise);
        baseSunIntensity = brightness * (1f - Fade(hour, 16f, 18f)) + .48f * moonrise;
        if (hour >= 18f) sun.transform.rotation = Quaternion.LookRotation(-MoonDirection);

        sky.SetFloat("_Blend", Fade(hour, 16.2f, 18f));
        sky.SetFloat("_Night", darkness);
        foreach (var effect in nightEffects) effect.enabled = darkness > 0f && !PowerOutageActive;
        haloRenderer.enabled = darkness > 0f || PowerOutageActive;
        RenderSettings.ambientMode = PowerOutageActive || darkness > 0 ? AmbientMode.Trilight : AmbientMode.Skybox;
        SetLightning(lightning);
        if (!PowerOutageActive)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.64f, .68f, .75f), Ambient, darkness);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.5f, .52f, .56f), Ambient * .72f, darkness);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(.35f, .34f, .32f), Ambient * .45f, darkness);
        }
        RenderSettings.reflectionIntensity = PowerOutageActive ? 0f : Mathf.Lerp(1f, .17f, darkness);
        RenderSettings.fog = darkness > 0;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.Lerp(new Color(.55f, .44f, .42f), new Color(.185f, .267f, .395f), darkness);
        RenderSettings.fogDensity = .0066f * darkness;

        foreach (var lamp in interior)
        {
            // Some scene lights are already gone when an active outage ends on unload.
            if (!lamp) continue;
            lamp.color = Color.Lerp(new Color(.8f, .88f, 1f), Factory, darkness);
            lamp.enabled = !PowerOutageActive;
            lamp.intensity = Mathf.Lerp(2.5f, 22f, darkness);
        }
        foreach (var (lamp, strength, start, circuit) in lamps)
        {
            if (!lamp || lamp == afterThunderWarning) continue;
            lamp.intensity = strength * FixturePower(hour, start, circuit);
            lamp.enabled = lamp.intensity > 0f;
        }
        foreach (var (material, emission, start, circuit) in emitters)
            material.SetColor("_EmissionColor", emission * FixturePower(hour, start, circuit));
        foreach (var (renderer, original, night) in replacements)
        {
            var target = darkness > 0f || PowerOutageActive ? night : original;
            if (renderer != null && renderer.sharedMaterial != target) renderer.sharedMaterial = target;
        }

        beam.SetColor("_Tint", Factory.linear * (.22f * Fade(hour, 17.65f, 18.55f)));
        glow.SetVector("_Power", PowerOutageActive ? new Vector4(0, 1, 0, 1)
            : new Vector4(Fade(hour, 17.55f, 18.15f), Fade(hour, 17f, 17.6f),
            Fade(hour, 17.1f, 17.7f), darkness));
        dust.SetFloat("_Opacity", darkness);
        smoke.SetFloat("_Opacity", darkness);
        AnimateSignals();
    }

    private float FixturePower(float hour, float start, Circuit circuit)
    {
        if (PowerOutageActive) return circuit == Circuit.Mains ? 0f : 1f;
        if (circuit == Circuit.Standby) return 0f;
        return Fade(hour, start, start + .6f);
    }

    public void SetLightning(Vector4 strike)
    {
        lightning = strike;
        if (skyRenderer == null || sun == null) return;
        skyRenderer.enabled = lastLightingHour > 16.2f || strike.w > 0f;
        sky.SetVector("_Lightning", strike);
        sun.color = Color.Lerp(baseSunColor, new Color(.74f, .84f, 1f), strike.w);
        sun.intensity = (PowerOutageActive ? 0f : baseSunIntensity) + 3.6f * strike.w;
        if (PowerOutageActive)
        {
            // Scattered lightning also reaches the covered lower floor.
            Color skyLight = Color.Lerp(Ambient * .56f, Moon, strike.w);
            RenderSettings.ambientSkyColor = skyLight;
            RenderSettings.ambientEquatorColor = skyLight * .72f;
            RenderSettings.ambientGroundColor = skyLight * .45f;
        }
    }

    private void LateUpdate()
    {
        if (PowerOutageActive) UpdatePowerOutage();
        if (rig == null || (darkness <= 0f && !PowerOutageActive)) return;
        AnimateSignals();
        if (PowerOutageActive) return;
        Camera camera = Camera.main;
        if (camera != null) motes.position = camera.transform.position;
    }

    private void AnimateSignals()
    {
        float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(Time.time * 3.4f)), 6f);
        float signalPower = PowerOutageActive ? 1f : darkness;
        red.SetColor("_EmissionColor", new Color(1f, .012f, .003f) * (signalPower * (1.2f + 8f * pulse)));
        glow.SetFloat("_Pulse", .22f + .78f * pulse);
        for (int i = 0; i < beacons.Count; i++)
            beacons[i].transform.rotation = Quaternion.Euler(22f, 150f * Time.time + 53f * i, 0);
        UpdateAfterThunderWarning();
    }

    private void OnDestroy()
    {
        foreach (var (renderer, original) in sharedLensMaterials)
            if (renderer) renderer.sharedMaterial = original;
        if (rig != null) Release(rig.gameObject);
        foreach (var asset in owned) Release(asset);
    }

    private static void Release(Object asset)
    {
        if (Application.isPlaying) Destroy(asset);
        else DestroyImmediate(asset);
    }
}
