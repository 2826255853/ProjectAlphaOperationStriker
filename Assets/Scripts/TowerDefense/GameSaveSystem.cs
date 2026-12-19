using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>Stores completed-game statistics, strategic resources, and branch unlocks on this device.</summary>
public static class GameSaveSystem
{
    private const string KeyPrefix = "AlphaStriker.GameStats.";
    private const string TotalGamesKey = KeyPrefix + "TotalGamesPlayed";
    private const string GamesWonKey = KeyPrefix + "GamesWon";
    private const string GamesLostKey = KeyPrefix + "GamesLost";
    private const string StrategicResourcesKey = KeyPrefix + "StrategicResources";
    private const int VictoryReward = 2000;
    private const int DefeatReward = 1000;
    public const int TrapBranchPrice = 1000;

    [Serializable]
    private sealed class StrategicProgress
    {
        public long balance;
        public List<UnlockedTrapBranch> unlockedBranches = new List<UnlockedTrapBranch>();
    }

    [Serializable]
    private sealed class UnlockedTrapBranch
    {
        public string trapId;
        public string branchId;
    }

    public readonly struct Statistics
    {
        public int TotalGamesPlayed { get; }
        public int GamesWon { get; }
        public int GamesLost { get; }
        public long StrategicResources { get; }

        internal Statistics(int totalGamesPlayed, int gamesWon, int gamesLost, long strategicResources)
        {
            TotalGamesPlayed = totalGamesPlayed;
            GamesWon = gamesWon;
            GamesLost = gamesLost;
            StrategicResources = strategicResources;
        }
    }

    private static Statistics statistics;
    private static StrategicProgress strategicProgress;
    private static bool isLoaded;

    public static Statistics Current
    {
        get
        {
            EnsureLoaded();
            return statistics;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LoadAtStartup()
    {
        isLoaded = false;
        EnsureLoaded();
    }

    internal static void RecordCompletedGame(bool won)
    {
        EnsureLoaded();
        int total = statistics.TotalGamesPlayed;
        int wins = statistics.GamesWon;
        int losses = statistics.GamesLost;

        if (total == int.MaxValue || (won && wins == int.MaxValue) || (!won && losses == int.MaxValue))
            return;

        total++;
        if (won) wins++;
        else losses++;

        int reward = won ? VictoryReward : DefeatReward;
        long strategicResources = System.Math.Min(statistics.StrategicResources, long.MaxValue - reward) + reward;
        statistics = new Statistics(total, wins, losses, strategicResources);
        PlayerPrefs.SetInt(TotalGamesKey, total);
        PlayerPrefs.SetInt(GamesWonKey, wins);
        PlayerPrefs.SetInt(GamesLostKey, losses);
        strategicProgress.balance = strategicResources;
        SaveStrategicProgress(strategicProgress);
        PlayerPrefs.Save();
    }

    public static bool IsTrapBranchUnlocked(string trapId, string branchId)
    {
        EnsureLoaded();
        return strategicProgress.unlockedBranches.Exists(branch => branch != null
            && branch.trapId == trapId && branch.branchId == branchId);
    }

    internal static bool TryPurchaseTrapBranch(string trapId, string branchId)
    {
        EnsureLoaded();
        if (!TrapUpgradeCatalog.IsValidId(trapId) || !TrapUpgradeCatalog.IsValidId(branchId)
            || strategicProgress.balance < TrapBranchPrice || IsTrapBranchUnlocked(trapId, branchId))
            return false;

        TrapUpgradeCatalog catalog = Resources.Load<TrapUpgradeCatalog>(TrapUpgradeCatalog.ResourcePath);
        if (!TrapUpgradeRuntime.IsImplementedBranch(trapId, catalog?.GetBranch(trapId, branchId)))
            return false;

        var purchased = new StrategicProgress
        {
            balance = strategicProgress.balance - TrapBranchPrice,
            unlockedBranches = new List<UnlockedTrapBranch>(strategicProgress.unlockedBranches)
            {
                new UnlockedTrapBranch { trapId = trapId, branchId = branchId }
            }
        };
        SaveStrategicProgress(purchased);
        PlayerPrefs.Save();
        strategicProgress = purchased;
        statistics = new Statistics(statistics.TotalGamesPlayed, statistics.GamesWon,
            statistics.GamesLost, strategicProgress.balance);
        return true;
    }

    private static void SaveStrategicProgress(StrategicProgress progress)
    {
        string value = progress.unlockedBranches.Count == 0
            ? progress.balance.ToString(CultureInfo.InvariantCulture)
            : JsonUtility.ToJson(progress);
        PlayerPrefs.SetString(StrategicResourcesKey, value);
    }

    private static StrategicProgress LoadStrategicProgress()
    {
        string value = PlayerPrefs.GetString(StrategicResourcesKey, "0");
        if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long balance))
            return new StrategicProgress { balance = balance };

        if (value.StartsWith("{", StringComparison.Ordinal))
        {
            try
            {
                StrategicProgress progress = JsonUtility.FromJson<StrategicProgress>(value);
                if (progress != null && progress.balance >= 0 && progress.unlockedBranches != null)
                    return progress;
            }
            catch (ArgumentException)
            {
                // An unreadable local save uses the default strategic progress.
            }
        }

        return new StrategicProgress();
    }

    private static void EnsureLoaded()
    {
        if (isLoaded) return;
        isLoaded = true;

        int total = PlayerPrefs.GetInt(TotalGamesKey, 0);
        int wins = PlayerPrefs.GetInt(GamesWonKey, 0);
        int losses = PlayerPrefs.GetInt(GamesLostKey, 0);
        strategicProgress = LoadStrategicProgress();
        long strategicResources = strategicProgress.balance;

        if (total >= 0 && wins >= 0 && losses >= 0 && (long)wins + losses == total)
        {
            statistics = new Statistics(total, wins, losses, strategicResources);
            return;
        }

        statistics = new Statistics(0, 0, 0, strategicResources);
        PlayerPrefs.SetInt(TotalGamesKey, 0);
        PlayerPrefs.SetInt(GamesWonKey, 0);
        PlayerPrefs.SetInt(GamesLostKey, 0);
        PlayerPrefs.Save();
    }
}
