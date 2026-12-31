using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class TrapInstance : MonoBehaviour
{
    public const float DeploymentCooldownSeconds = 1f;
    [SerializeField] private TrapDefinition definition;
    [SerializeField] private Vector2Int originCell;
    [SerializeField] private bool ignoreEnemyTargeting;
    public const float DefaultBaseMaxHealth = 100f;
    [SerializeField, Min(1f)] private float maxHealth = DefaultBaseMaxHealth;

    private TrapUpgradeState upgradeState = TrapUpgradeState.Initial;
    private TrapUpgradeMultipliers upgradeMultipliers = TrapUpgradeCatalog.DefaultMultipliers(1);
    private bool healthInitialized;
    private float operationalAt;
    private readonly HashSet<EmpTrapField> empFields = new HashSet<EmpTrapField>();
    private TrapEmpTint empTint;

    private static readonly HashSet<TrapInstance> activeTraps = new HashSet<TrapInstance>();
    public static IReadOnlyCollection<TrapInstance> ActiveTraps => activeTraps;
    internal TrapPlacementGrid OwnerGrid { get; set; }
    public float BaseMaxHealth => maxHealth;
    public float MaxHealth => maxHealth * upgradeMultipliers.MaxHealth;
    public float CurrentHealth { get; private set; }
    public bool IsDestroyed => CurrentHealth <= 0f;
    public bool CanBeTargetedByEnemies => !ignoreEnemyTargeting && IsEnemyTargetType(definition);
    internal static bool HasGroundBody(TrapDefinition definition) => IsEnemyTargetType(definition)
        && definition.MountType == TrapMountType.Ground && !definition.WalkableFloorTrap;
    private static bool IsEnemyTargetType(TrapDefinition definition) => definition != null
        && (definition.TrapId is "repair-station" or "dual_missile_launcher_loaded" or "auto_sentry_turret" or "xm777"
            or MagneticSelfRepairTrap.TrapId or BarrierGeneratorTrap.TrapId);
    internal bool CanTakeSelfDestructBlastDamage => !ignoreEnemyTargeting;
    public bool IsEmpDisabled => empFields.Count > 0;
    public bool IsOperational => !IsDestroyed && !IsEmpDisabled && Time.time >= operationalAt;
    public float DeploymentProgress => Mathf.Clamp01(1f - (operationalAt - Time.time) / DeploymentCooldownSeconds);
    public TrapUpgradeState UpgradeState => upgradeState;
    public int UpgradeLevel => upgradeState.Level;
    public TrapUpgradeDirection UpgradeDirection => upgradeState.Direction;
    public float DamageMultiplier => upgradeMultipliers.Damage;
    public float RepairMultiplier => upgradeMultipliers.Repair;
    public float MaxHealthMultiplier => upgradeMultipliers.MaxHealth;
    public float EnergyMultiplier => upgradeMultipliers.Energy > 0f ? upgradeMultipliers.Energy : upgradeMultipliers.Repair;
    public TrapUpgradeMultipliers UpgradeMultipliers => upgradeMultipliers;
    public float GetEffectiveDamage(float baseDamage) => baseDamage * DamageMultiplier;
    public float GetEffectiveRepair(float baseRepair) => baseRepair * RepairMultiplier;
    public event Action<TrapInstance> Damaged;
    public event Action<TrapInstance> Destroyed;
    public event Action<TrapInstance, Vector3> DamageAbsorbed;
    internal event Action DeploymentStarted;
    /// <summary>Refresh hook; durability/combat adapters read the service's committed state here.</summary>
    public event Action<TrapInstance, TrapUpgradeState> UpgradeStateChanged;

    internal void RefreshUpgradeState(TrapUpgradeState state, TrapUpgradeMultipliers multipliers,
        Func<bool> isCurrent)
    {
        if (this == null || !isCurrent()) return;
        ApplyUpgradeState(state, multipliers, false);
        if (UpgradeStateChanged == null) return;
        foreach (Action<TrapInstance, TrapUpgradeState> listener in UpgradeStateChanged.GetInvocationList())
        {
            if (this == null || !isCurrent()) break;
            try { listener(this, state); }
            catch (Exception exception) { Debug.LogException(exception, this); }
        }
    }

    public TrapDefinition Definition => definition;
    public Vector2Int OriginCell => originCell;

    internal void BeginDeployment()
    {
        operationalAt = Time.time + DeploymentCooldownSeconds;
        DeploymentStarted?.Invoke();
    }

    internal void EnterEmpField(EmpTrapField field)
    {
        if (empFields.Add(field) && empFields.Count == 1)
            empTint = new TrapEmpTint(field.DisabledTrapMaterial);
        empTint?.Apply(this);
    }

    internal void ExitEmpField(EmpTrapField field)
    {
        if (!empFields.Remove(field) || empFields.Count != 0) return;
        empTint?.Restore();
        empTint = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => activeTraps.Clear();

    private void Awake()
    {
        if (!healthInitialized)
        {
            CurrentHealth = Mathf.Max(1f, maxHealth);
            healthInitialized = true;
        }
        SynchronizeUpgradeState(false);
    }

    private void OnEnable()
    {
        activeTraps.Add(this);
        SynchronizeUpgradeState(false);
    }
    private void OnDisable()
    {
        activeTraps.Remove(this);
        empTint?.Restore();
    }
    private void OnDestroy()
    {
        if (OwnerGrid != null) OwnerGrid.ForgetTrap(this);
    }

    public void TakeDamage(float amount)
    {
        TakeDamageInternal(amount, false, Vector3.zero);
    }

    /// <summary>Attacks with a known origin must strike a covering barrier's outer surface first.</summary>
    public void TakeDamageFrom(float amount, Vector3 sourcePosition)
    {
        TakeDamageInternal(amount, true, sourcePosition);
    }

    private void TakeDamageInternal(float amount, bool hasSource, Vector3 sourcePosition)
    {
        if (IsDestroyed || amount <= 0f) return;
        float remaining = amount;
        if (BarrierGeneratorTrap.TryIntercept(this, hasSource, sourcePosition, out BarrierGeneratorTrap barrier,
                out Vector3 surfacePoint))
        {
            float absorbed = barrier.AbsorbDamage(amount, Time.time);
            if (absorbed > 0f)
            {
                remaining = Mathf.Max(0f, amount - absorbed);
                DamageAbsorbed?.Invoke(this, surfacePoint);
                if (remaining <= 0.00001f) return;
            }
        }
        // Health loss (not a fully absorbed hit) interrupts the recharge countdown.
        ApplyDirectDamage(remaining);
    }

    private void ApplyDirectDamage(float amount)
    {
        if (IsDestroyed || amount <= 0f) return;
        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        if (TryGetComponent(out BarrierGeneratorTrap selfGenerator))
            selfGenerator.InterruptRecharge(Time.time);
        Damaged?.Invoke(this);
        if (!IsDestroyed) return;
        activeTraps.Remove(this);
        Destroyed?.Invoke(this);
        if (OwnerGrid == null || !OwnerGrid.RemoveTrap(this)) Destroy(gameObject);
    }

    /// <summary>Restores a living trap's health without emitting damage/destruction events.</summary>
    public float Repair(float amount)
    {
        if (IsDestroyed || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return 0f;
        float previous = CurrentHealth;
        CurrentHealth = Mathf.Min(MaxHealth, CurrentHealth + amount);
        return CurrentHealth - previous;
    }

    internal void Initialize(TrapDefinition definition, Vector2Int originCell)
    {
        this.definition = definition;
        this.originCell = originCell;
        gameObject.name = definition == null ? "Trap" : definition.DisplayName;
        SynchronizeUpgradeState(true);
    }

    private void SynchronizeUpgradeState(bool fillHealth)
    {
        if (definition == null || !TrapUpgradeCatalog.IsValidId(definition.TrapId))
        {
            upgradeState = TrapUpgradeState.Initial;
            upgradeMultipliers = TrapUpgradeCatalog.DefaultMultipliers(1);
            if (fillHealth || !healthInitialized) CurrentHealth = MaxHealth;
            healthInitialized = true;
            return;
        }

        EconomyManager wallet = EconomyManager.Instance;
        TrapUpgradeService service = wallet != null ? wallet.UpgradeService : null;
        if (service == null || service.IsDisposed)
        {
            if (!Application.isPlaying)
            {
                ApplyUpgradeState(TrapUpgradeState.Initial, TrapUpgradeCatalog.DefaultMultipliers(1), fillHealth);
                return;
            }
            service = TrapUpgradeRuntime.GetOrCreate();
        }
        ApplyUpgradeState(service.GetState(definition.TrapId), service.GetMultipliers(definition.TrapId), fillHealth);
    }

    private void ApplyUpgradeState(TrapUpgradeState nextState, TrapUpgradeMultipliers nextMultipliers,
        bool fillHealth)
    {
        float previousMaxHealth = MaxHealth;
        bool wasInitialized = healthInitialized;
        bool wasDestroyed = wasInitialized && CurrentHealth <= 0f;
        float healthRatio = !wasInitialized || previousMaxHealth <= 0f
            ? 1f : Mathf.Clamp01(CurrentHealth / previousMaxHealth);
        bool changed = !upgradeState.Equals(nextState) || !upgradeMultipliers.Equals(nextMultipliers);

        upgradeState = nextState;
        upgradeMultipliers = nextMultipliers;

        if (wasDestroyed) CurrentHealth = 0f;
        else if (fillHealth || !wasInitialized) CurrentHealth = MaxHealth;
        else if (changed) CurrentHealth = MaxHealth * healthRatio;
        else CurrentHealth = Mathf.Min(CurrentHealth, MaxHealth);
        healthInitialized = true;
    }
}








