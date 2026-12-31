using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Four independent repair arms. Only real, grid-owned ground traps can operate.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TrapInstance))]
public sealed class RepairStationTrap : MonoBehaviour
{
    public float BaseRepairAmount => repairAmount;
    [SerializeField, Min(0.01f)] private float repairAmount = 25f;
    [SerializeField, Min(0.01f)] private float cooldownSeconds = 4f;
    [SerializeField, Min(0.01f)] private float deploySeconds = 0.3f;
    [SerializeField, Min(0f)] private float holdSeconds = 0.4f;
    [SerializeField, Min(0.01f)] private float retractSeconds = 0.3f;
    [SerializeField] private RepairStationArm[] arms = new RepairStationArm[4];
    [SerializeField] private Transform wireReel;
    [SerializeField] private Material weldMaterial;
    [SerializeField] private RepairContactSurfaces contactSurfaces;
    private readonly List<MeshRenderer> targetMeshes = new List<MeshRenderer>();

    private TrapInstance self;
    private readonly TrapInstance[] targets = new TrapInstance[4];
    private readonly TrapInstance[] animatingTargets = new TrapInstance[4];
    private readonly float[] readyAt = new float[4];
    private readonly float[] animationAt = { float.NegativeInfinity, float.NegativeInfinity,
        float.NegativeInfinity, float.NegativeInfinity };
    private readonly int[] repairCounts = new int[4];
    private readonly Vector3[] sourceCorners = new Vector3[4], targetCorners = new Vector3[4];
    private bool restCaptured;

    public float RepairAmount => repairAmount;
    public float CooldownSeconds => cooldownSeconds;
    public int GetRepairCount(int arm) => repairCounts[arm];
    public TrapInstance GetTarget(int arm) => targets[arm];
    public float GetCooldownRemaining(int arm) => Mathf.Max(0f, readyAt[arm] - Time.time);
    public bool HasBoundArms => arms != null && arms.Length == 4 && Array.TrueForAll(arms, a => a != null && a.IsBound);

    private void Awake()
    {
        self = GetComponent<TrapInstance>();
        CaptureRest();
    }

    public void ConfigureArms(RepairStationArm[] bindings, Transform reel, Material weld, RepairContactSurfaces surfaces)
    {
        if (bindings == null || bindings.Length != 4) throw new ArgumentException("Four arm rigs required.");
        arms = bindings;
        wireReel = reel;
        weldMaterial = weld;
        contactSurfaces = surfaces;
        restCaptured = false;
        CaptureRest();
    }

    private void CaptureRest()
    {
        if (restCaptured || !HasBoundArms) return;
        foreach (RepairStationArm arm in arms) arm.CaptureRest();
        restCaptured = true;
    }

    private void Update()
    {
        // Scaled game time pauses both cooldown and pose, including the first repair.
        if (Time.deltaTime <= 0f) return;
        Tick(Time.time);
        if (wireReel && restCaptured)
        {
            int working = 0;
            foreach (var arm in arms) if (arm.Welding) working++;
            wireReel.Rotate(Vector3.right, 95f * Time.deltaTime * working, Space.Self);
        }
    }

    // Explicit time input keeps deterministic editor acceptance on the same runtime path.
    public void Tick(float now)
    {
        if (self == null) self = GetComponent<TrapInstance>();
        CaptureRest();
        if (!isActiveAndEnabled || self == null || !self.IsOperational
            || !TrapPlacementGeometry.TryGetGroundFootprint(self, sourceCorners))
        {
            ClearTargetsAndPose();
            return;
        }
        Array.Clear(targets, 0, targets.Length);
        foreach (TrapInstance candidate in TrapInstance.ActiveTraps)
        {
            if (candidate.CurrentHealth >= candidate.MaxHealth) continue;
            int side = TrapPlacementGeometry.FindSharedGroundSide(self, candidate, sourceCorners, targetCorners);
            if (side >= 0 && IsBetter(candidate, targets[side])) targets[side] = candidate;
        }
        for (int i = 0; i < 4; i++)
        {
            TrapInstance target = targets[i];
            if (now >= readyAt[i] && target != null && target.isActiveAndEnabled
                && target.IsOperational
                && TrapPlacementGeometry.FindSharedGroundSide(self, target, sourceCorners, targetCorners) == i
                && target.Repair(self.GetEffectiveRepair(repairAmount)) > 0f)
            {
                readyAt[i] = now + Mathf.Max(0.01f, cooldownSeconds);
                animationAt[i] = now;
                animatingTargets[i] = target;
                repairCounts[i]++;
                if (restCaptured) arms[i].BindContact(target, targetMeshes, contactSurfaces);
            }
            // A fully repaired target may finish its action; removed/displaced targets may not.
            if (float.IsNegativeInfinity(animationAt[i])) continue;
            if (!animatingTargets[i] || TrapPlacementGeometry.FindSharedGroundSide(self, animatingTargets[i], sourceCorners, targetCorners) != i)
            {
                if (restCaptured) arms[i].Stop();
                animationAt[i] = float.NegativeInfinity;
                animatingTargets[i] = null;
                continue;
            }
            float elapsed = now - animationAt[i];
            if (elapsed >= deploySeconds + holdSeconds + retractSeconds)
            {
                if (restCaptured) arms[i].Stop();
                animatingTargets[i] = null;
                animationAt[i] = float.NegativeInfinity;
                continue;
            }
            float blend = elapsed < deploySeconds ? Mathf.Clamp01(elapsed / Mathf.Max(0.01f, deploySeconds))
                : elapsed < deploySeconds + holdSeconds ? 1f
                : 1f - Mathf.Clamp01((elapsed - deploySeconds - holdSeconds) / Mathf.Max(0.01f, retractSeconds));
            if (restCaptured)
                arms[i].Work(Mathf.SmoothStep(0f, 1f, blend), elapsed >= deploySeconds && elapsed < deploySeconds + holdSeconds,
                    elapsed - deploySeconds, transform.up, weldMaterial);
        }
    }

    private bool IsBetter(TrapInstance candidate, TrapInstance previous)
    {
        if (previous == null) return true;
        float difference = candidate.CurrentHealth / candidate.MaxHealth - previous.CurrentHealth / previous.MaxHealth;
        if (Mathf.Abs(difference) > 0.00001f) return difference < 0f;
        float distance = (candidate.transform.position - transform.position).sqrMagnitude;
        float oldDistance = (previous.transform.position - transform.position).sqrMagnitude;
        return Mathf.Abs(distance - oldDistance) > 0.00001f ? distance < oldDistance
            : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(candidate)
                < System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(previous);
    }

    private void OnDisable() => ClearTargetsAndPose();
    private void ClearTargetsAndPose()
    {
        Array.Clear(targets, 0, targets.Length);
        Array.Clear(animatingTargets, 0, animatingTargets.Length);
        for (int i = 0; i < 4; i++)
        {
            animationAt[i] = float.NegativeInfinity;
            if (restCaptured) arms[i].Stop();
        }
        // Deliberately preserve readyAt: toggling a component cannot bypass cooldown.
    }
}
