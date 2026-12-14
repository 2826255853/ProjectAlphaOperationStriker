using System;
using UnityEngine;

public sealed partial class FacilityNightLighting
{
    [Header("工厂停电")]
    // TODO(确认): 默认在完整入夜后的第九波停电 30 个游戏秒。
    [SerializeField, Min(0), InspectorName("触发波次（0 为仅手动）")] private int outageWave = 9;
    [SerializeField, Min(.1f), InspectorName("持续时间（游戏秒）")] private float outageDuration = 30f;

    private EconomyManager wallet;
    private Guid triggeredRun;
    private bool announceOutage;
    private double restoreAt;
    public bool PowerOutageActive { get; private set; }

    private void OnEnable()
    {
        EnemyInstance.Spawned += HandleSpawned;
    }

    private void HandleSpawned(EnemyInstance enemy)
    {
        if (outageWave <= 0 || enemy.WaveNumber != outageWave || triggeredRun == enemy.RunId ||
            enemy.SpawnPoint == null || enemy.SpawnPoint.gameObject.scene != gameObject.scene) return;

        // Multiple entrances can start the same wave in different frames.
        triggeredRun = enemy.RunId;
        TriggerPowerOutage();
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
        if (rig != null) ApplyLighting(lastHour);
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
