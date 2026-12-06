using System.Collections.Generic;
using UnityEngine;

/// <summary>Retracts the four paired electrode covers during the standard trap deployment.</summary>
public sealed class DischargeSlowTrapDeployment : MonoBehaviour
{
    private readonly List<(Transform transform, Vector3 closed, Vector3 scale)> covers =
        new List<(Transform, Vector3, Vector3)>();
    private TrapInstance trap;
    private bool deploying;

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        if (trap != null) trap.DeploymentStarted += Begin;
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (!child.name.StartsWith("Shutter")) continue;
            covers.Add((child, child.localPosition, child.localScale));
        }
        SetPose(0f);
        if (trap != null) deploying = !trap.IsOperational;
    }

    private void OnDestroy()
    {
        if (trap != null) trap.DeploymentStarted -= Begin;
    }

    private void Begin()
    {
        deploying = true;
        SetPose(0f);
    }

    private void Update()
    {
        if (!deploying || trap == null) return;
        float progress = trap.DeploymentProgress;
        SetPose(progress);
        deploying = progress < 1f;
    }

    private void SetPose(float progress)
    {
        float retract = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 0.98f, progress));
        foreach (var cover in covers)
        {
            cover.transform.localPosition = cover.closed
                + Vector3.up * (0.032f * (1f - retract));
            Vector3 scale = cover.scale;
            scale.x *= 1f - 0.94f * retract;
            cover.transform.localScale = scale;
        }
    }

    public void HoldPlacementPose() => SetPose(0f);
}
