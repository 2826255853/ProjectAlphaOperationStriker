using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class FacilityNightLighting
{
    [Header("工厂停电")]
    [SerializeField, InspectorName("触发波次列表")] private int[] outageWaves;
    [SerializeField, Min(0), InspectorName("列表为空时的触发波次（0 为仅手动）")] private int outageWave = 9;
    [SerializeField, Min(.1f), InspectorName("持续时间（游戏秒）")] private float outageDuration = 30f;

    private EconomyManager wallet;
    private Guid triggeredRun;
    private readonly HashSet<int> triggeredWaves = new();
    private bool announceOutage;
    private double restoreAt;
    public bool PowerOutageActive { get; private set; }

    private void OnEnable()
    {
        EnemyInstance.Spawned += HandleSpawned;
    }

    private void HandleSpawned(EnemyInstance enemy)
    {
        int wave = enemy.WaveNumber;
        if (wave <= 0 ||
            enemy.SpawnPoint == null || enemy.SpawnPoint.gameObject.scene != gameObject.scene) return;
        if (outageWaves is { Length: > 0 } ? Array.IndexOf(outageWaves, wave) < 0 : wave != outageWave) return;

        if (triggeredRun != enemy.RunId)
        {
            triggeredRun = enemy.RunId;
            triggeredWaves.Clear();
        }

        // Multiple entrances can start the same wave in different frames.
        if (triggeredWaves.Add(wave)) TriggerPowerOutage();
    }

    [ContextMenu("触发工厂停电（运行时）")]
    public void TriggerPowerOutage()
    {
        BeginPowerOutage(outageDuration);
    }

    public void TriggerCinematicPowerOutage(float duration)
    {
        if (PowerOutageActive) return;
        BeginPowerOutage(duration);
    }

    private void BeginPowerOutage(float duration)
    {
        if (!Application.isPlaying || !isActiveAndEnabled) return;
        restoreAt = Time.timeAsDouble + Mathf.Max(.1f, duration);
        if (PowerOutageActive) return;
        wallet = EconomyManager.GetOrCreate();
        wallet.RunStarted += ResetPower;
        announceOutage = true;
        SetPowerOutage(true);
    }

    [ContextMenu("恢复工厂供电（运行时）")]
    public void RestorePower()
    {
        if (wallet != null) wallet.RunStarted -= ResetPower;
        wallet = null;
        announceOutage = false;
        SetPowerOutage(false);
    }

    private void SetPowerOutage(bool active)
    {
        if (PowerOutageActive == active) return;
        PowerOutageActive = active;
        if (rig != null) ApplyLighting(lastLightingHour);
    }

    private void UpdatePowerOutage()
    {
        if (Time.timeAsDouble >= restoreAt)
        {
            RestorePower();
            GameEventFeedbackUI.ShowPowerChange(false);
        }
        else if (announceOutage)
        {
            // All entrances have finished publishing their wave banners for this frame.
            announceOutage = false;
            GameEventFeedbackUI.ShowPowerChange(true);
        }
    }

    private void ResetPower(Guid runId) => RestorePower();

    private void OnDisable()
    {
        EnemyInstance.Spawned -= HandleSpawned;
        RestorePower();
    }
}
