using UnityEngine;

/// <summary>Lazy runtime owner. No menu or prefab generation is required to use paid upgrades.</summary>
public static class TrapUpgradeRuntime
{
    private static EconomyManager wallet;
    private static TrapUpgradeService service;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void InitializeAfterSceneLoad()
    {
        GetOrCreate();
    }

    public static TrapUpgradeService GetOrCreate()
    {
        EconomyManager current = EconomyManager.GetOrCreate();
        if (current == wallet && service != null && !service.IsDisposed) return service;
        if (current.UpgradeService != null && !current.UpgradeService.IsDisposed)
        {
            service?.Dispose();
            wallet = current;
            service = current.UpgradeService;
            return service;
        }
        ResetRuntimeState();
        wallet = current;
        service = TrapUpgradeService.ForWallet(current,
            Resources.Load<TrapUpgradeCatalog>(TrapUpgradeCatalog.ResourcePath),
            IsIntegratedBranchAvailable, GameSaveSystem.IsTrapBranchUnlocked);
        return service;
    }

    public static bool IsImplementedBranch(string trapId, TrapUpgradeCatalog.Branch branch) =>
        branch != null && branch.integrated && IsIntegratedBranchAvailable(trapId, branch.branchId);

    public static bool IsIntegratedBranchAvailable(string trapId, string branchId) =>
        SentryPhalanxBranchAdapter.IsAvailable(trapId, branchId)
        || RG777BranchAdapter.IsAvailable(trapId, branchId);

    internal static void ResetRuntimeState()
    {
        service?.Dispose();
        service = null;
        wallet = null;
    }
}
