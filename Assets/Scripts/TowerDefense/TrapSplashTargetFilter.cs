using UnityEngine;

/// <summary>Applies a trap definition's ground/air selection to area damage.</summary>
public static class TrapSplashTargetFilter
{
    public static bool Allows(TrapInstance trap, EnemyHealth enemy)
    {
        if (enemy == null || !enemy.IsTargetable) return false;
        TrapDefinition definition = trap != null ? trap.Definition : null;
        return IsFlying(enemy) ? definition != null && definition.SplashAffectsFlying
            : definition == null || definition.SplashAffectsGround;
    }

    public static bool IsFlying(EnemyHealth enemy)
    {
        EnemyInstance identity = enemy.GetComponentInParent<EnemyInstance>();
        if (identity != null && identity.MonsterType == MonsterType.Flying) return true;

        MonsterPathFollower follower = enemy.GetComponentInParent<MonsterPathFollower>();
        return follower != null && follower.IsFlying;
    }
}
