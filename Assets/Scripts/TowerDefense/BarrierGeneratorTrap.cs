using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Barrier generator gameplay: stores energy, intercepts outside attacks on the
/// outer sphere, repairs up to two damaged traps inside the barrier, and
/// recharges after five seconds without spending energy.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TrapInstance))]
public sealed class BarrierGeneratorTrap : MonoBehaviour
{
    public const string TrapId = "barrier_generator";
    public const float BaseMaxEnergy = 200f;
    /// <summary>Level-one repair: one energy restores one percent of target max health.</summary>
    public const float BaseRepairPercentPerEnergy = 0.01f;
    public const float RepairInterval = 1f;
    public const float RepairEnergyCost = 10f;
    public const int MaxRepairTargets = 2;
    public const float RechargeDelay = 5f;
    public const float RechargeInterval = 1f;
    public const float RechargeAmount = 20f;

    private static readonly HashSet<BarrierGeneratorTrap> activeGenerators = new HashSet<BarrierGeneratorTrap>();

    private TrapInstance trap;
    private BarrierGeneratorPresentation presentation;
    private readonly TrapInstance[] repairTargets = new TrapInstance[MaxRepairTargets];
    private float energy = BaseMaxEnergy;
    private float previousMaxEnergy = BaseMaxEnergy;
    private float nextRepairAt;
    private float nextRechargeAt;
    private float lastEnergySpendAt;
    private bool initialized;
    private float repairCount;
    private float absorbedDamage;

    public float MaxEnergy => BaseMaxEnergy * (trap != null ? trap.EnergyMultiplier : 1f);
    public float CurrentEnergy => energy;
    public float EnergyRatio => MaxEnergy <= 0f ? 0f : Mathf.Clamp01(energy / MaxEnergy);
    public float RepairPercentPerEnergy => BaseRepairPercentPerEnergy * (trap != null ? trap.RepairMultiplier : 1f);
    public float Radius => BarrierGeneratorPresentation.Radius;
    public int RepairCount => Mathf.RoundToInt(repairCount);
    public float AbsorbedDamage => absorbedDamage;
    public float RepairPerSecond => RepairEnergyCost * RepairPercentPerEnergy;
    public float NextRepairAt => nextRepairAt;
    public float NextRechargeAt => nextRechargeAt;
    public float LastEnergySpendAt => lastEnergySpendAt;
    private bool IsGhost => GetComponentInParent<TrapPlacementPreview>() != null;
    public bool IsBarrierActive => isActiveAndEnabled && !IsGhost && trap != null && trap.IsOperational && !trap.IsDestroyed && energy > 0f;
    public bool IsRepairingAny => repairTargets[0] != null || repairTargets[1] != null;
    public float GetRepairAmount(TrapInstance target)
        => target == null ? 0f : target.MaxHealth * RepairEnergyCost * RepairPercentPerEnergy;
    public TrapInstance GetRepairTarget(int slot)
        => slot >= 0 && slot < repairTargets.Length ? repairTargets[slot] : null;
    public bool IsRepairing(TrapInstance target)
    {
        for (int i = 0; i < repairTargets.Length; i++)
            if (repairTargets[i] == target) return true;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => activeGenerators.Clear();

    private void Awake()
    {
        trap = GetComponent<TrapInstance>();
        presentation = GetComponent<BarrierGeneratorPresentation>();
        if (!initialized)
        {
            initialized = true;
            previousMaxEnergy = MaxEnergy;
            energy = previousMaxEnergy;
        }
    }

    private void OnEnable()
    {
        if (trap == null) trap = GetComponent<TrapInstance>();
        if (presentation == null) presentation = GetComponent<BarrierGeneratorPresentation>();
        activeGenerators.Add(this);
        if (trap != null)
        {
            trap.Damaged += OnTrapDamaged;
            trap.Destroyed += OnTrapDestroyed;
            trap.UpgradeStateChanged += OnUpgradeStateChanged;
        }
        float currentMax = MaxEnergy;
        if (!initialized)
        {
            initialized = true;
            previousMaxEnergy = currentMax;
            energy = currentMax;
        }
        else if (currentMax > 0f && previousMaxEnergy > 0f && Mathf.Abs(currentMax - previousMaxEnergy) > 0.0001f)
        {
            energy = Mathf.Min(currentMax, energy * (currentMax / previousMaxEnergy));
            previousMaxEnergy = currentMax;
        }
        lastEnergySpendAt = Time.time;
        nextRepairAt = Time.time + RepairInterval;
        nextRechargeAt = lastEnergySpendAt + RechargeDelay;
        SyncPresentation();
    }

    private void OnDisable()
    {
        activeGenerators.Remove(this);
        if (trap != null)
        {
            trap.Damaged -= OnTrapDamaged;
            trap.Destroyed -= OnTrapDestroyed;
            trap.UpgradeStateChanged -= OnUpgradeStateChanged;
        }
        ReleaseAllTargets();
        StopPresentation();
    }

    private void OnDestroy() => ReleaseAllTargets();

    private void OnTrapDamaged(TrapInstance damaged)
    {
        // Losing health interrupts the no-consumption recharge countdown.
        InterruptRecharge(Time.time);
    }

    private void OnTrapDestroyed(TrapInstance destroyed)
    {
        ReleaseAllTargets();
        StopPresentation();
    }

    private void StopPresentation()
    {
        if (presentation == null) return;
        presentation.StopRepairBeams();
        presentation.SetPowered(false);
    }

    private void OnUpgradeStateChanged(TrapInstance changed, TrapUpgradeState state)
    {
        float newMax = MaxEnergy;
        if (newMax > 0f && previousMaxEnergy > 0f)
            energy = Mathf.Min(newMax, energy * (newMax / previousMaxEnergy));
        energy = Mathf.Clamp(energy, 0f, newMax);
        previousMaxEnergy = newMax;
        SyncPresentation();
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f) return;
        Tick(Time.time);
    }

    /// <summary>Explicit time entry keeps editor/PlayMode acceptance deterministic.</summary>
    public void Tick(float now)
    {
        if (!isActiveAndEnabled || IsGhost || trap == null) return;
        if (!initialized)
        {
            initialized = true;
            previousMaxEnergy = MaxEnergy;
            energy = previousMaxEnergy;
        }
        float max = MaxEnergy;
        energy = Mathf.Clamp(energy, 0f, max);
        if (!trap.IsOperational || trap.IsDestroyed)
        {
            ReleaseAllTargets();
            nextRepairAt = now + RepairInterval;
            nextRechargeAt = now + RechargeDelay;
            SyncPresentation();
            return;
        }

        TickRecharge(now, max);
        TickRepair(now);
        SyncPresentation();
    }

    private void TickRecharge(float now, float max)
    {
        if (energy >= max - 0.00001f)
        {
            nextRechargeAt = now + RechargeDelay;
            return;
        }
        if (now - lastEnergySpendAt < RechargeDelay)
        {
            nextRechargeAt = lastEnergySpendAt + RechargeDelay;
            return;
        }
        if (now + 0.00001f < nextRechargeAt) return;
        energy = Mathf.Min(max, energy + RechargeAmount);
        nextRechargeAt = now + RechargeInterval;
    }

    private void TickRepair(float now)
    {
        for (int i = 0; i < repairTargets.Length; i++)
            if (!IsValidTarget(repairTargets[i])) repairTargets[i] = null;

        if (energy + 0.00001f < RepairEnergyCost)
        {
            ReleaseAllTargets();
            return;
        }
        if (now + 0.00001f < nextRepairAt) return;

        nextRepairAt = now + RepairInterval;
        AcquireTargets();
        for (int i = 0; i < repairTargets.Length; i++)
        {
            TrapInstance target = repairTargets[i];
            if (target == null || energy + 0.00001f < RepairEnergyCost) continue;
            float heal = GetRepairAmount(target);
            float restored = target.Repair(heal);
            if (restored <= 0f)
            {
                repairTargets[i] = null;
                continue;
            }
            // Charging is per repair event: one event consumes up to 10 energy
            // (less if only a partial heal is needed), and every point restores
            // the upgraded percentage of the target max health.
            float cost = RepairEnergyCost;
            float fullHeal = target.MaxHealth * cost * RepairPercentPerEnergy;
            if (heal > 0f && restored < heal - 0.0001f && fullHeal > 0f)
                cost = Mathf.Clamp(RepairEnergyCost * (restored / heal), 0f, RepairEnergyCost);
            ConsumeEnergy(cost, now);
            repairCount += 1f;
            if (presentation != null) presentation.ShowRepairPulse(i, target);
            if (target.CurrentHealth >= target.MaxHealth - 0.0001f) repairTargets[i] = null;
        }
    }

    private void AcquireTargets()
    {
        for (int slot = 0; slot < repairTargets.Length; slot++)
        {
            if (repairTargets[slot] != null) continue;
            TrapInstance best = null;
            foreach (TrapInstance candidate in TrapInstance.ActiveTraps)
            {
                if (!IsValidTarget(candidate) || IsClaimedByOther(candidate)) continue;
                if (IsAlreadyAssigned(candidate)) continue;
                if (best == null || IsBetterTarget(candidate, best)) best = candidate;
            }
            repairTargets[slot] = best;
            if (best == null) break;
        }
    }

    private bool IsValidTarget(TrapInstance target)
    {
        if (target == null || target == trap || !target.isActiveAndEnabled || target.IsDestroyed
            || !target.IsOperational || target.CurrentHealth >= target.MaxHealth - 0.0001f) return false;
        if (target.GetComponentInParent<TrapPlacementPreview>() != null) return false;
        return (target.transform.position - transform.position).sqrMagnitude <= Radius * Radius + 0.0001f;
    }

    private bool IsAlreadyAssigned(TrapInstance target)
    {
        for (int i = 0; i < repairTargets.Length; i++)
            if (repairTargets[i] == target) return true;
        return false;
    }

    private bool IsClaimedByOther(TrapInstance target)
    {
        // A target accepts only one generator at a time. Existing claims are
        // exclusive; a released/full target can be picked up on the next tick.
        foreach (BarrierGeneratorTrap other in activeGenerators)
        {
            if (other == null || other == this || !other.isActiveAndEnabled) continue;
            if (other.IsRepairing(target)) return true;
        }
        return false;
    }

    private bool IsBetterTarget(TrapInstance candidate, TrapInstance previous)
    {
        float candidateRatio = candidate.MaxHealth <= 0f ? 0f : candidate.CurrentHealth / candidate.MaxHealth;
        float previousRatio = previous.MaxHealth <= 0f ? 0f : previous.CurrentHealth / previous.MaxHealth;
        if (Mathf.Abs(candidateRatio - previousRatio) > 0.00001f) return candidateRatio < previousRatio;
        float candidateDistance = (candidate.transform.position - transform.position).sqrMagnitude;
        float previousDistance = (previous.transform.position - transform.position).sqrMagnitude;
        if (Mathf.Abs(candidateDistance - previousDistance) > 0.00001f) return candidateDistance < previousDistance;
        return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(candidate)
            < System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(previous);
    }

    /// <summary>Consumes energy and restarts the five-second recharge delay.</summary>
    public float ConsumeEnergy(float amount, float now)
    {
        if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
        float consumed = Mathf.Min(energy, amount);
        if (consumed <= 0f) return 0f;
        energy -= consumed;
        if (energy < 0.0001f) energy = 0f;
        InterruptRecharge(now);
        if (energy + 0.00001f < RepairEnergyCost) ReleaseAllTargets();
        return consumed;
    }

    public void InterruptRecharge(float now)
    {
        lastEnergySpendAt = now;
        nextRechargeAt = now + RechargeDelay;
    }

    /// <summary>Barrier absorbs up to its remaining energy; 1 energy cancels 1 damage.</summary>
    public float AbsorbDamage(float amount, float now)
    {
        if (amount <= 0f || !IsBarrierActive) return 0f;
        float absorbed = ConsumeEnergy(amount, now);
        absorbedDamage += absorbed;
        if (absorbed > 0f) Absorbed?.Invoke(this, absorbed);
        return absorbed;
    }

    public event Action<BarrierGeneratorTrap, float> Absorbed;

    private void ReleaseAllTargets()
    {
        for (int i = 0; i < repairTargets.Length; i++) repairTargets[i] = null;
    }

    private void SyncPresentation()
    {
        if (presentation != null) presentation.SetPowered(IsBarrierActive);
    }

    /// <summary>
    /// Finds the nearest active barrier covering <paramref name="target"/> and
    /// checks that the attack source lies outside that barrier's outer sphere.
    /// Returns the intersection point on the outer surface.
    /// </summary>
    public static bool TryIntercept(TrapInstance target, bool hasSource, Vector3 sourcePosition,
        out BarrierGeneratorTrap generator, out Vector3 surfacePoint)
    {
        generator = null;
        surfacePoint = default;
        if (target == null || target.IsDestroyed) return false;
        float bestDistance = float.PositiveInfinity;
        Vector3 targetPoint = target.transform.position;
        foreach (BarrierGeneratorTrap candidate in activeGenerators)
        {
            if (candidate == null || !candidate.IsBarrierActive) continue;
            Vector3 center = candidate.transform.position;
            float radius = candidate.Radius;
            float targetDistanceSq = (targetPoint - center).sqrMagnitude;
            if (targetDistanceSq > radius * radius + 0.0001f) continue;
            if (hasSource && (sourcePosition - center).sqrMagnitude < radius * radius - 0.0001f) continue;
            if (targetDistanceSq >= bestDistance) continue;
            bestDistance = targetDistanceSq;
            generator = candidate;
            surfacePoint = ComputeSurfacePoint(center, radius, hasSource, sourcePosition, targetPoint);
        }
        return generator != null;
    }

    public static bool TryIntercept(TrapInstance target, Vector3 sourcePosition,
        out BarrierGeneratorTrap generator, out Vector3 surfacePoint)
        => TryIntercept(target, true, sourcePosition, out generator, out surfacePoint);

    private static Vector3 ComputeSurfacePoint(Vector3 center, float radius, bool hasSource,
        Vector3 source, Vector3 target)
    {
        if (hasSource)
        {
            Vector3 delta = target - source;
            float length = delta.magnitude;
            if (length > 0.0001f)
            {
                Vector3 direction = delta / length;
                Vector3 relative = source - center;
                float b = Vector3.Dot(relative, direction);
                float c = relative.sqrMagnitude - radius * radius;
                float discriminant = b * b - c;
                if (discriminant >= 0f)
                {
                    float t = -b - Mathf.Sqrt(discriminant);
                    if (t >= 0f && t <= length) return source + direction * t;
                }
            }
            Vector3 outward = source - center;
            if (outward.sqrMagnitude > 0.0001f) return center + outward.normalized * radius;
        }
        Vector3 fallback = target - center;
        if (fallback.sqrMagnitude < 0.0001f) fallback = Vector3.up;
        return center + fallback.normalized * radius;
    }

    /// <summary>Returns the outer-surface impact point for a known attack source, if any.</summary>
    public static bool TryGetInterceptPoint(TrapInstance target, Vector3 sourcePosition, out Vector3 surfacePoint)
        => TryIntercept(target, true, sourcePosition, out _, out surfacePoint);
}

