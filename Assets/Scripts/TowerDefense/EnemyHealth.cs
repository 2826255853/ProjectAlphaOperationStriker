using System;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyHitEffectType
{
    None = 0,
    Blood = 1,
    ElectricSparks = 2
}

/// <summary>Runtime health for enemies that can be damaged by player weapons.</summary>
[DisallowMultipleComponent]
public sealed class EnemyHealth : MonoBehaviour
{
    private static readonly HashSet<EnemyHealth> activeEnemies = new HashSet<EnemyHealth>();
    internal static IReadOnlyCollection<EnemyHealth> ActiveEnemies => activeEnemies;
    private static EnemyHealth[] activeSnapshot;

    // Damage listeners can remove entries from ActiveEnemies during enumeration.
    internal static ReadOnlySpan<EnemyHealth> ActiveSnapshot
    {
        get
        {
            if (activeSnapshot == null)
            {
                activeSnapshot = activeEnemies.Count == 0 ? Array.Empty<EnemyHealth>() : new EnemyHealth[activeEnemies.Count];
                activeEnemies.CopyTo(activeSnapshot);
            }
            return activeSnapshot;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        activeEnemies.Clear();
        activeSnapshot = null;
    }

    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [SerializeField, Tooltip("手动指定该怪物的受击特效；默认关闭。")]
    private EnemyHitEffectType hitEffectType = EnemyHitEffectType.None;

    [Header("伤害抗性（%）：正数减伤，负数易伤，0 不变")]
    [SerializeField, Tooltip("火：火焰直击与燃烧持续伤害")] private float fireResistancePercent;
    [SerializeField, Tooltip("电：电属性伤害；不改变控制效果")] private float electricResistancePercent;
    [SerializeField, Tooltip("冰冻：冰冻类别伤害；不改变减速或冻结")] private float frostResistancePercent;
    [SerializeField, Tooltip("光：光属性伤害；不改变致盲")] private float lightResistancePercent;
    [SerializeField, Tooltip("远程物理：枪械、弓弩等远程实体攻击")] private float rangedPhysicalResistancePercent;
    [SerializeField, Tooltip("近程物理：近战、地刺等近距离实体攻击")] private float meleePhysicalResistancePercent;
    [SerializeField, Tooltip("爆炸：爆炸冲击与爆炸范围伤害")] private float explosiveResistancePercent;

    public float MaxHealth => maxHealth;
    internal void SetMaxHealth(float amount) => maxHealth = Mathf.Max(1f, amount);
    public EnemyHitEffectType HitEffectType => hitEffectType;
    public float CurrentHealth { get; private set; }
    public bool IsDead => CurrentHealth <= 0f;
    public event Action<EnemyHealth> Damaged;
    internal event Action<EnemyHealth> PlayerWeaponDamaged;
    /// <summary>
    /// Raised for trap damage, including the legacy uncategorized <see cref="TrapDamageType.Physical"/> value.
    /// The amount is the health actually deducted by that request (never the pre-resistance request amount).
    /// </summary>
    public event Action<EnemyHealth, float, TrapDamageType> TrapDamaged;
    /// <summary>
    /// Raised for damage that carries an authoritative <see cref="DamageType"/>.
    /// The amount is the health actually deducted after resistance, so subscribers never see the requested value.
    /// </summary>
    public event Action<EnemyHealth, float, DamageType> TypedDamaged;
    public event Action<EnemyHealth> Died;

    private bool deathRaised;
    private Dictionary<UnityEngine.Object, Vector2> slows;
    private EnemyInstance owner;
    private bool ownerResolved;

    private EnemyInstance Owner
    {
        get
        {
            if (!ownerResolved)
            {
                owner = GetComponent<EnemyInstance>();
                ownerResolved = true;
            }
            return owner;
        }
    }

    /// <summary>Restores template baseline state before a pooled instance is rented again.</summary>
    internal void ResetForPool()
    {
        SetProtected(false);
        ResetHealth();
    }

    public float MovementSpeedMultiplier { get; private set; } = 1f;
    public float AttackSpeedMultiplier { get; private set; } = 1f;

    /// <summary>
    /// Set while a cinematic performance owns this enemy. The enemy stays registered in
    /// <see cref="ActiveEnemies"/> and alive for wave/victory bookkeeping, but target acquisition and
    /// every damage entry point must skip it until combat is handed back.
    /// </summary>
    public bool IsProtected { get; private set; }
    public bool IsTargetable => !IsProtected && (Owner == null || !Owner.IsRetiredInPool);

    public void SetProtected(bool value) => IsProtected = value;

    public void SetSlow(UnityEngine.Object source, float movementSlow, float attackSlow)
    {
        if (source == null || !isActiveAndEnabled || IsDead || IsProtected) return;
        Vector2 reduction = new Vector2(Mathf.Clamp01(movementSlow), Mathf.Clamp01(attackSlow));
        slows ??= new Dictionary<UnityEngine.Object, Vector2>();
        if (slows.TryGetValue(source, out Vector2 previous) && previous.Equals(reduction)) return;
        slows[source] = reduction;
        RefreshSlowMultipliers();
    }

    public void RemoveSlow(UnityEngine.Object source)
    {
        if (slows != null && slows.Remove(source)) RefreshSlowMultipliers();
    }

    private void RefreshSlowMultipliers()
    {
        Vector2 strongest = Vector2.zero;
        foreach (Vector2 reduction in slows.Values)
            strongest = Vector2.Max(strongest, reduction);
        MovementSpeedMultiplier = 1f - strongest.x;
        AttackSpeedMultiplier = 1f - strongest.y;
    }

    private void ClearSlows()
    {
        if (slows == null) return;
        slows.Clear();
        RefreshSlowMultipliers();
    }

    private void OnEnable()
    {
        if (TryGetComponent(out EnemyInstance identity) && identity.IsRetiredInPool) return;
        if (activeEnemies.Add(this)) activeSnapshot = null;
    }

    private void OnDisable()
    {
        if (activeEnemies.Remove(this)) activeSnapshot = null;
        ClearSlows();
    }

    private void Awake()
    {
        CurrentHealth = Mathf.Max(1f, maxHealth);
    }

    /// <summary>
    /// Applies uncategorized damage exactly as requested. Resistance is intentionally not applied here:
    /// legacy callers cannot declare a category, so no category is guessed on their behalf.
    /// </summary>
    public void TakeDamage(float amount)
    {
        ApplyDamage(amount, false, default, false, default);
    }

    /// <summary>
    /// Applies damage under the authoritative category: resistance is read from this instance,
    /// the final damage is <c>max(0, 1 - resistancePercent / 100)</c> scaled, then the existing
    /// health, death-deduplication and kill flow runs once.
    /// </summary>
    public void TakeDamage(float amount, DamageType type)
    {
        ApplyDamage(amount, true, type, false, default);
    }

    internal (bool Damaged, bool Lethal) ApplyWeaponDamage(
        float amount, DamageType? type, Vector3 hitPoint, Vector3 hitNormal)
    {
        var result = ApplyDamage(amount, type.HasValue, type.GetValueOrDefault(), false, default, hitPoint, hitNormal);
        if (result.Damaged) PlayerWeaponDamaged?.Invoke(this);
        return result;
    }

    /// <summary>
    /// Compatibility entry for existing trap callers. Known categories forward through the fixed
    /// mapping in <see cref="TrapDamageTypeCompatibility"/> and settle resistance once;
    /// the legacy <see cref="TrapDamageType.Physical"/> value stays uncategorized raw damage.
    /// </summary>
    public void TakeDamage(float amount, TrapDamageType type)
    {
        if (type.TryGetDamageType(out DamageType mappedType))
        {
            ApplyDamage(amount, true, mappedType, true, type);
        }
        else
        {
            ApplyDamage(amount, false, default, true, type);
        }
    }

    /// <summary>
    /// Final damage this instance would take for a categorized request, without changing health or events.
    /// Returns zero for non-positive requests and for categories fully resisted or beyond.
    /// </summary>
    public float CalculateDamage(float requestedAmount, DamageType type)
    {
        if (requestedAmount <= 0f || float.IsNaN(requestedAmount))
        {
            return 0f;
        }

        float damage = requestedAmount * GetDamageMultiplier(type);
        return float.IsNaN(damage) ? 0f : Mathf.Max(0f, damage);
    }

    /// <summary>Restores this instance to full health when reused from a pool.</summary>
    public void ResetHealth()
    {
        ClearSlows();
        deathRaised = false;
        CurrentHealth = Mathf.Max(1f, maxHealth);
        GetComponent<FireStatusEffect>()?.Clear();
        // Resistances are prototype configuration and deliberately survive a health reset.
    }

    /// <summary>
    /// Signed resistance percentage for one category: +30 means 70% damage taken, -30 means 130%.
    /// Unconfigured categories and undefined enum values return 0.
    /// </summary>
    public float GetResistancePercent(DamageType type)
    {
        switch (type)
        {
            case DamageType.Fire: return fireResistancePercent;
            case DamageType.Electric: return electricResistancePercent;
            case DamageType.Frost: return frostResistancePercent;
            case DamageType.Light: return lightResistancePercent;
            case DamageType.RangedPhysical: return rangedPhysicalResistancePercent;
            case DamageType.MeleePhysical: return meleePhysicalResistancePercent;
            case DamageType.Explosive: return explosiveResistancePercent;
            default: return 0f;
        }
    }

    /// <summary>
    /// Authoring and test hook for the per-instance resistance configuration.
    /// Does not modify health, events or the damage pipeline.
    /// </summary>
    public void SetResistancePercent(DamageType type, float percent)
    {
        if (float.IsNaN(percent) || float.IsInfinity(percent))
        {
            return;
        }

        switch (type)
        {
            case DamageType.Fire: fireResistancePercent = percent; break;
            case DamageType.Electric: electricResistancePercent = percent; break;
            case DamageType.Frost: frostResistancePercent = percent; break;
            case DamageType.Light: lightResistancePercent = percent; break;
            case DamageType.RangedPhysical: rangedPhysicalResistancePercent = percent; break;
            case DamageType.MeleePhysical: meleePhysicalResistancePercent = percent; break;
            case DamageType.Explosive: explosiveResistancePercent = percent; break;
        }
    }

    /// <summary>
    /// Damage multiplier implied by the resistance: max(0, 1 - resistancePercent / 100).
    /// </summary>
    public float GetDamageMultiplier(DamageType type)
    {
        return Mathf.Max(0f, 1f - GetResistancePercent(type) / 100f);
    }

    /// <summary>
    /// Single settlement path shared by every damage entry point.
    /// Applies resistance at most once, deducts health, publishes the actually deducted amount
    /// and runs the existing death-deduplication flow.
    /// </summary>
    /// <returns>Whether this request deducted health and whether it received credit for the kill.</returns>
    private (bool Damaged, bool Lethal) ApplyDamage(
        float requestedAmount, bool categorized, DamageType damageType, bool legacyTyped, TrapDamageType legacyType,
        Vector3? hitPoint = null, Vector3 hitNormal = default)
    {
        EnemyInstance identity = Owner;
        if (identity != null && identity.IsRetiredInPool) return default;
        if (IsProtected || deathRaised || IsDead || requestedAmount <= 0f || float.IsNaN(requestedAmount))
        {
            return default;
        }

        float finalDamage = categorized ? requestedAmount * GetDamageMultiplier(damageType) : requestedAmount;
        if (float.IsNaN(finalDamage) || finalDamage <= 0f)
        {
            // Fully resisted (resistance >= 100%) or a non-finite scale: no health change, no events, no death.
            return default;
        }

        float previousHealth = CurrentHealth;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - finalDamage);
        float appliedDamage = previousHealth - CurrentHealth;
        // Damage subscribers can apply their own damage before this call returns.
        bool lethalHit = CurrentHealth <= 0f;

        Debug.Log($"[EnemyHealth] {gameObject.name} 受到伤害: {appliedDamage:0.##}，剩余血量: {CurrentHealth:0.##}/{MaxHealth:0.##}", this);
        if (appliedDamage > 0f) EnemyHitImpactFx.Play(this, hitPoint, hitNormal);
        Damaged?.Invoke(this);

        if (legacyTyped)
        {
            TrapDamaged?.Invoke(this, appliedDamage, legacyType);
        }

        if (categorized)
        {
            TypedDamaged?.Invoke(this, appliedDamage, damageType);
        }

        if (!lethalHit || CurrentHealth > 0f || deathRaised)
        {
            return (appliedDamage > 0f, false);
        }

        deathRaised = true;
        ClearSlows();
        GetComponent<FireStatusEffect>()?.Clear();
        Died?.Invoke(this);
        if (identity == null || !identity.TryReleaseToPool()) Destroy(gameObject);
        return (true, true);
    }
}
