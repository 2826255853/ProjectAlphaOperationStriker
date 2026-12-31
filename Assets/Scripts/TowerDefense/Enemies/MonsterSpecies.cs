using System;
using System.Collections.Generic;

/// <summary>
/// 一种怪物的玩法数值定义（血量 / 攻击 / 移速 / 伤害抗性 / 模型缩放）。
/// 数值来源是关卡设计文档《关卡设计示例（15波）》的“怪物详细介绍”，
/// 由编辑器工具 <c>FastRunnerAuthoring</c> 写进对应预制体，运行时只读。
/// 预制体仍是唯一权威的战斗配置；本类型负责“这个怪物应该是什么数值”，
/// 避免同一份数值在生成器、测试和文档里各写一遍。
/// </summary>
public sealed class MonsterSpecies
{
    /// <summary>稳定标识，用于存档、日志与测试查询；不要随手改名。</summary>
    public readonly string Id;

    /// <summary>面向玩家的名字，也是 HUD / 图鉴的显示名。</summary>
    public readonly string DisplayName;

    /// <summary>最大生命值。</summary>
    public readonly float MaxHealth;

    /// <summary>每次近战攻击的伤害。</summary>
    public readonly float AttackDamage;

    /// <summary>两次近战攻击之间的间隔（秒）。</summary>
    public readonly float AttackInterval;

    /// <summary>该怪物默认移动速度（米/秒），由出怪口写入 MonsterPathFollower。</summary>
    public readonly float MoveSpeed;

    /// <summary>模型统一缩放，用来把同一套骨架做出体型差异。</summary>
    public readonly float ModelScale;

    /// <summary>七类伤害抗性百分比，索引与 <see cref="DamageType"/> 的数值一致。</summary>
    public readonly float[] ResistancePercent;

    /// <summary>设计文档里的特性说明，供策划核对与 HUD 提示使用。</summary>
    public readonly string TraitSummary;

    public MonsterSpecies(string id, string displayName, float maxHealth, float attackDamage,
        float attackInterval, float moveSpeed, float modelScale, string traitSummary,
        params (DamageType type, float percent)[] resistances)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("怪物标识不能为空", nameof(id));
        if (maxHealth <= 0f) throw new ArgumentOutOfRangeException(nameof(maxHealth));
        if (attackDamage < 0f) throw new ArgumentOutOfRangeException(nameof(attackDamage));
        if (attackInterval <= 0f) throw new ArgumentOutOfRangeException(nameof(attackInterval));
        if (moveSpeed <= 0f) throw new ArgumentOutOfRangeException(nameof(moveSpeed));
        if (modelScale <= 0f) throw new ArgumentOutOfRangeException(nameof(modelScale));

        Id = id;
        DisplayName = displayName;
        MaxHealth = maxHealth;
        AttackDamage = attackDamage;
        AttackInterval = attackInterval;
        MoveSpeed = moveSpeed;
        ModelScale = modelScale;
        TraitSummary = traitSummary ?? string.Empty;

        ResistancePercent = new float[DamageTypeCatalog.Count];
        if (resistances == null) return;
        foreach (var entry in resistances)
        {
            if (!DamageTypeCatalog.IsDefined(entry.type))
                throw new ArgumentOutOfRangeException(nameof(resistances), "未定义的伤害类别");
            ResistancePercent[(int)entry.type] = entry.percent;
        }
    }

    /// <summary>带符号的抗性百分比：正数减伤、负数易伤、0 不变。</summary>
    public float GetResistancePercent(DamageType type)
    {
        return DamageTypeCatalog.IsDefined(type) ? ResistancePercent[(int)type] : 0f;
    }
}

/// <summary>
/// 本关怪物种类的唯一数值表。新增怪物时在这里追加一项，再由对应的
/// Authoring 工具把数值写进预制体；不要在生成器里另写一份数字。
/// </summary>
public static class MonsterSpeciesCatalog
{
    public const string FastRunnerId = "fast_runner";
    public const string MaskedAssaultTrooperName = "蒙面突击兵";
    public const string MaskedAssaultTrooperEnglishName = "Masked Assault Trooper";
    public const string MaskedAssaultTrooperPrefabName = "MaskedAssaultTrooper";
    public const string LightPursuitTrooperName = "轻装追击兵";
    public const string LightPursuitTrooperEnglishName = "Light Pursuit Trooper";
    public const string LightPursuitTrooperPrefabName = "LightPursuitTrooper";
    public const string RiftbackPrefabName = "Riftback";
    public const string CrimsonRiftbackPrefabName = "CrimsonRiftback";
    public const string CinderCyborgEmberPrefabName = "CinderCyborgEmber";
    public const string CinderCyborgLichenPrefabName = "CinderCyborgLichen";
    public const string RedMantlePrefabName = "RedMantle";
    public const string EmpCrawlerPrefabName = "EmpCrawler";
    public const string BombHoundPrefabName = "BombHound";
    public const string TyphoonDronePrefabName = "TyphoonDroneEnemy";
    public const float TyphoonProjectileSpeed = 50f;
    public const float TyphoonExplosionRadius = 2f;

    public static readonly MonsterSpecies TyphoonDrone = new MonsterSpecies(
        "typhoon_drone", "台风无人机", maxHealth: 1000f, attackDamage: 80f,
        attackInterval: 3.2f, moveSpeed: 3.4f, modelScale: 1f,
        traitSummary: "灰蓝数码迷彩装甲飞行单位，60mm 电磁炮，弹速 50 m/s，2 米范围最大伤害 80");

    /// <summary>
    /// 轻装追击兵：攻击 8、血量 40、移速快、光属性易伤（关卡设计文档“怪物详细介绍·普通怪·地面”）。
    /// 设计意图：体型小、相对不易命中，逼迫手打玩家停下开火；只靠走位甩不掉它。
    /// </summary>
    public static readonly MonsterSpecies FastRunner = new MonsterSpecies(
        FastRunnerId,
        LightPursuitTrooperName,
        maxHealth: 40f,
        attackDamage: 8f,
        attackInterval: 0.8f,
        moveSpeed: 4f,
        modelScale: 0.9f,
        traitSummary: "移速快、体型小不易命中；光属性易伤",
        (DamageType.Light, -30f));

    public static readonly MonsterSpecies CinderCyborgEmber = new MonsterSpecies(
        "cinder_cyborg_ember", "红橙改造人", maxHealth: 100f, attackDamage: 10f,
        attackInterval: 1.2f, moveSpeed: 2f, modelScale: 1f, traitSummary: "火属性减伤 30%",
        (DamageType.Fire, 30f));

    public static readonly MonsterSpecies CinderCyborgLichen = new MonsterSpecies(
        "cinder_cyborg_lichen", "黄绿改造人", maxHealth: 100f, attackDamage: 10f,
        attackInterval: 1.2f, moveSpeed: 2f, modelScale: 1f, traitSummary: "电属性减伤 30%",
        (DamageType.Electric, 30f));

    // TODO(确认): 绯甲角兽暂定 250 生命，重甲主要抵抗物理和爆炸，保留轻微火焰弱点。
    public static readonly MonsterSpecies CrimsonRiftback = new MonsterSpecies(
        "crimson_riftback", "绯甲角兽", maxHealth: 250f, attackDamage: 24f,
        attackInterval: 1.75f, moveSpeed: RiftbackAnimation.WalkReferenceSpeed, modelScale: 1f,
        traitSummary: "近战和远程物理减伤 40%，爆炸减伤 25%，火焰易伤 10%",
        (DamageType.MeleePhysical, 40f), (DamageType.RangedPhysical, 40f),
        (DamageType.Explosive, 25f), (DamageType.Fire, -10f));

    // TODO(确认): RedMantle 的数值暂按中甲双刀突击怪设定，后续按关卡平衡调整。
    public static readonly MonsterSpecies RedMantle = new MonsterSpecies(
        "red_mantle", "赤斗篷", maxHealth: 180f, attackDamage: 18f,
        attackInterval: 1.2f, moveSpeed: 2.5f, modelScale: 1f,
        traitSummary: "小跑巡逻；贴身左右挥刀；前方扇形持续锁定后双刀前摇、双倍速度跳斩追击");

    // TODO(确认): 履带车暂定 250 生命，移动速度匹配现有履带动画。
    public static readonly MonsterSpecies EmpCrawler = new MonsterSpecies(
        "emp_crawler", "定向EMP无人履带车", maxHealth: 250f, attackDamage: 0f,
        attackInterval: 10f, moveSpeed: 2.13f, modelScale: 1f, traitSummary: "行进时发射 EMP，停用落点附近的陷阱");

    // TODO(确认): 机器狗默认 60 生命、9 m/s，无近战，攻击间隔占位不参与起爆。
    public static readonly MonsterSpecies BombHound = new MonsterSpecies(
        "bomb_hound", "爆破机器狗", maxHealth: 60f, attackDamage: 0f,
        attackInterval: 1f, moveSpeed: 9f, modelScale: 1f,
        traitSummary: "高速直奔核心，距玩家或可攻击地面陷阱 2 米立即自爆，5 米内伤害由 100 线性衰减至 0");

    /// <summary>全部已定义种类；顺序稳定，便于测试与图鉴遍历。</summary>
    public static readonly IReadOnlyList<MonsterSpecies> All = new[]
    {
        FastRunner, CinderCyborgEmber, CinderCyborgLichen, CrimsonRiftback, RedMantle, EmpCrawler, BombHound, TyphoonDrone
    };

    // 根据原始预制体名识别兵种，旧版预制体也能显示现行名称。
    internal static (string Chinese, string English) GetNamesForPrefab(string prefabName) => prefabName switch
    {
        MaskedAssaultTrooperPrefabName or "MaskedSoldier" => (MaskedAssaultTrooperName, MaskedAssaultTrooperEnglishName),
        LightPursuitTrooperPrefabName or "FastRunner" => (LightPursuitTrooperName, LightPursuitTrooperEnglishName),
        RiftbackPrefabName => ("裂脊角兽", "Riftback"),
        CrimsonRiftbackPrefabName => (CrimsonRiftback.DisplayName, "Crimson Riftback"),
        CinderCyborgEmberPrefabName => (CinderCyborgEmber.DisplayName, "Cinder Cyborg Ember"),
        CinderCyborgLichenPrefabName => (CinderCyborgLichen.DisplayName, "Cinder Cyborg Lichen"),
        RedMantlePrefabName => (RedMantle.DisplayName, "Red Mantle"),
        EmpCrawlerPrefabName => (EmpCrawler.DisplayName, "EM-07 Directional EMP Crawler"),
        BombHoundPrefabName => (BombHound.DisplayName, "Bomb Hound"),
        TyphoonDronePrefabName => (TyphoonDrone.DisplayName, "Typhoon Drone"),
        _ => default
    };

    /// <summary>按标识查找；未定义时返回 null。</summary>
    public static MonsterSpecies Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var species in All)
        {
            if (string.Equals(species.Id, id, StringComparison.Ordinal))
            {
                return species;
            }
        }

        return null;
    }
}
