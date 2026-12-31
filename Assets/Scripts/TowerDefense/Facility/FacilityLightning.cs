using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(FacilityNightLighting))]
public sealed class FacilityLightning : MonoBehaviour
{
    [Header("闪电与雷声（游戏秒）")]
    [SerializeField, Min(.5f), InspectorName("最短闪电间隔")] private float minInterval = 12f;
    [SerializeField, Min(.5f), InspectorName("最长闪电间隔")] private float maxInterval = 28f;
    [SerializeField, Min(0f), InspectorName("雷声延迟")] private float thunderDelay = 2f;
    [SerializeField, Range(0f, 1f), InspectorName("雷声音量")] private float thunderVolume = .75f;
    [SerializeField, InspectorName("雷声音频")] private AudioClip thunderClip;

    private readonly System.Random random = new();
    private readonly List<double> pendingThunder = new();
    private FacilityNightLighting lightingRig;
    private AudioSource thunder;
    private EconomyManager wallet;
    private double lastStrike;
    private float intervalSample;
    private Vector4 flash;
    private bool flashing;
    private bool paused;
    private bool hold;

    private void Awake()
    {
        lightingRig = GetComponent<FacilityNightLighting>();
        thunder = gameObject.AddComponent<AudioSource>();
        thunder.playOnAwake = false;
        thunder.spatialBlend = 0f;
    }

    private void OnEnable() => ScheduleNext();

    private void ScheduleNext()
    {
        lastStrike = Time.timeAsDouble;
        intervalSample = (float)random.NextDouble();
    }

    private void LateUpdate()
    {
        if (wallet == null && EconomyManager.Instance != null)
        {
            wallet = EconomyManager.Instance;
            wallet.RunStarted += ResetStorm;
        }

        if (paused != (Time.timeScale == 0f))
        {
            paused = Time.timeScale == 0f;
            if (paused) thunder.Pause();
            else thunder.UnPause();
        }
        if (paused) return;
        if (hold) return;

        double now = Time.timeAsDouble;
        float age = (float)(now - lastStrike);
        if (age >= Mathf.Lerp(minInterval, maxInterval, intervalSample))
            Strike();
        else if (flashing)
        {
            // A weaker return stroke follows the initial discharge along the same path.
            float first = Mathf.Clamp01(1f - age / .12f);
            float second = Mathf.Clamp01(1f - Mathf.Abs(age - .16f) / (age < .16f ? .045f : .27f));
            flash.w = first * first + .68f * second * second;
            flashing = age < .43f;
            lightingRig.SetLightning(flash);
        }

        for (int i = pendingThunder.Count - 1; i >= 0; i--)
        {
            if (now < pendingThunder[i]) continue;
            pendingThunder.RemoveAt(i);
            thunder.PlayOneShot(thunderClip, thunderVolume);
        }
    }

    [ContextMenu("预览闪电与雷声（运行时）")]
    private void Strike()
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Time.timeScale == 0f || hold) return;
        ScheduleNext();
        var camera = Camera.main;
        float yaw = camera != null ? camera.transform.eulerAngles.y : 0f;
        float angle = (yaw + Mathf.Lerp(-35f, 35f, (float)random.NextDouble())) * Mathf.Deg2Rad;
        flash = new Vector4(Mathf.Sin(angle), Mathf.Cos(angle), random.Next(1024), 1f);
        flashing = true;
        lightingRig.SetLightning(flash);
        if (thunderClip == null) return;
        if (thunderDelay <= 0f) thunder.PlayOneShot(thunderClip, thunderVolume);
        else pendingThunder.Add(lastStrike + thunderDelay);
    }

    public void PlayCinematicStrike() => Strike();

    /// <summary>Yields the storm to a cinematic: random flashes and thunder wait until resumed.</summary>
    public void SuspendForCinematic()
    {
        hold = true;
        pendingThunder.Clear();
        if (thunder != null) thunder.Stop();
        flash = Vector4.zero;
        flashing = false;
        if (lightingRig != null) lightingRig.SetLightning(flash);
    }

    /// <summary>Restarts the random interval from the current game time. Repeated calls are ignored.</summary>
    public void ResumeAfterCinematic()
    {
        if (!hold) return;
        hold = false;
        pendingThunder.Clear();
        ScheduleNext();
    }

    private void ResetStorm(Guid runId)
    {
        ScheduleNext();
        pendingThunder.Clear();
        if (thunder != null) thunder.Stop();
        flash = Vector4.zero;
        flashing = false;
        if (lightingRig != null) lightingRig.SetLightning(flash);
    }

    private void OnDisable()
    {
        if (wallet != null) wallet.RunStarted -= ResetStorm;
        wallet = null;
        ResetStorm(Guid.Empty);
    }

    private void OnValidate()
    {
        minInterval = Mathf.Max(.5f, minInterval);
        maxInterval = Mathf.Max(minInterval, maxInterval);
        thunderDelay = Mathf.Max(0f, thunderDelay);
    }
}
