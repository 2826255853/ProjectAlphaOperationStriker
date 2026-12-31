# 敌人对象池审查

范围为当前构建设置中的雷鸣工厂正式场景。依据为源码、关卡生成器和场景序列化配置。本次未运行 Unity。数量为场景配置值，帧耗时、实际同时存活数和内存占用需在 Play Mode 或 Windows Player 中测量。

## 当前配置与行为

| 核对项 | 当前值或行为 |
| --- | --- |
| 池键 | 预制体引用 × `MonsterType`（地面／空中）。各出怪口共用同键池 |
| 池容量 | 每键最多保留 24 个空闲对象，空闲与租用合计最多 64。满池后该次仍按原路径实例化，退场后销毁 |
| 预热 | 正式运行时没有 `Warm` 调用，实际预热 **0**。也没有正式的 `ConfigureLimits` 调用 |
| 复用条件 | 默认启用。模板须存在且根节点启用。首领配置、TF-04／After Thunder、自爆机器人绕过池。爆破机器狗可复用 |
| 归还入口 | 伤害致死、到达核心、爆破机器狗自爆及开发跳波清场。归还会解除实例的死亡／到达回调并停用对象。超出空闲上限时销毁 |
| 重置与身份 | 二次租用重置血量、死亡标记、减速、燃烧、保护、寻路及已实现重置接口的组件。出怪口设置本局身份并增加 `LeaseVersion`，重新初始化路线 |
| 正式压力 | 11 个入口，15 波、配置共 1,200 只，第一波 30 只，第 14 波 115 只，其中 96 只使用同一普通地面兵预制体。入口配置间隔 1.5 秒，首波等待 30 秒。首领阶段另有 TF-04、60 只飓风和 40 只台风，四组无人机均绕过池 |

依据见 [EnemyPool.cs](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L23)、[EnemySpawnPoint.cs](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L456)、[EnemyInstance.cs](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L102)、[场景入口之一](../../Assets/Scenes/DOUBLE_LAYER_FACILITY.unity#L297076)、[场景首领配置](../../Assets/Scenes/DOUBLE_LAYER_FACILITY.unity#L210054)和[关卡生成器](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Gameplay.cs#L136)。

## 高优先级

1. **跨帧目标与受击记录会把复用后的敌人当成原敌人。** 地刺前后帧用 `EnemyHealth` 引用关联足点，上一帧在旧路线、本帧在另一路出生的同一对象会被当作发生长距离穿越。地刺和喷火器也只按引用记录本次已经命中过谁，新租约可能因此免伤。喉灯和 XM777 会延续同引用的锁定、充能或速度样本，只要新位置仍符合其目标判定。导弹及部分炮塔已经检查 `LeaseVersion`，可沿用该做法。建议统一用实例与租约代次保存任何跨帧目标、位移历史和单次攻击去重，并校验同一份采样内延后执行的伤害。保留只挂 `EnemyHealth` 的现有目标兼容。回归用例覆盖相邻两帧跨路复用、攻击窗口内的新租约和炮塔改锁。
   [地刺足点采样](../../Assets/Scripts/TowerDefense/Traps/GroundSpikeTrap.cs#L170) · [地刺命中去重](../../Assets/Scripts/TowerDefense/Traps/GroundSpikeTrap.cs#L222) · [喷火器](../../Assets/Scripts/TowerDefense/Traps/FlamethrowerTrap.cs#L173) · [喉灯](../../Assets/Scripts/TowerDefense/Traps/ThroatLampTrap.cs#L98) · [XM777](../../Assets/Scripts/TowerDefense/Traps/XM777Trap.cs#L259)
2. **租用与生成提交顺序留有重入窗口。** 冷创建时模板先激活再登记租约。复用时先解除空闲标记，激活后才加入 `Leased`。随后 `Initialize` 才增加代次并发出 `Spawned`，该通知又早于路线及通用战斗组件接线。若 `OnEnable` 同步触发退场，`Return` 在租用集合找不到实例时仍返回成功，之后外层取得逻辑照常登记。若 `Spawned` 订阅者同步退场，生成逻辑仍会继续配置旧对象的路线。现有订阅者未验证有这种触发。建议冷创建、复用和预热共用停用准备路径，先建立代次与租用记录，再完成初始化和激活。让 `Spawned` 观察到完整对象，并显式处理路径初始化同步到达。失败时清理租用记录及实例。让回收 API 接收并验证预期租约，明确区分已归还和未持有该租约。
   [取得与归还](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L226) · [生成顺序](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L502) · [同步到达处理](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L77)
3. **外部停用会留下已退场的租用对象。** 敌人根节点或父节点被停用时，`EnemyInstance.OnDisable` 会把敌人结算为 `Despawned`，但仍留在 `Leased`。停用本身无法释放槽位，重新启用还可能让已满血的退场实例重新进入活动血量列表。正式入口未设置敌人父节点，也未发现当前普通退场依赖外部停用。建议外部永久移除统一调用显式退场；对意外停用提供按代次的延后归还或淘汰，并给池自身停用及场景卸载加保护，避免对引擎回调递归归还。覆盖父节点停用、再次启用和直接销毁用例。
   [实例 OnDisable / OnDestroy](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L286) · [池的退场与销毁](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L307) · [血量活动注册](../../Assets/Scripts/TowerDefense/Enemies/EnemyHealth.cs#L142)
4. **爆破机器狗的步态漏重置。** 爆炸与碰撞步进回调已有重置，但 `BombHoundGait` 只在 `Awake` 设置 `lastPosition`，保留上次的步态相位、权重及姿态。复用后的第一帧会把从旧死亡点到新入口的位移算作步行距离。当前同局多波使用该预制体。建议在新位置恢复骨骼与机身基准姿态并重置步态、权重和位移起点。普通士兵的 `MonsterWalkAnimator` 已恢复静止姿态及重置速度与攻击状态，仍保留步行动画与待机相位。建议明确是否允许保留这两个纯表现状态。
   [机器狗战斗](../../Assets/Scripts/TowerDefense/Enemies/BombHoundEnemy.cs#L20) · [机器狗步态](../../Assets/Scripts/TowerDefense/Enemies/BombHoundGait.cs#L53) · [普通兵动画](../../Assets/Scripts/TowerDefense/Enemies/MonsterWalkAnimator.cs#L99)

## 容量、性能与场景生命周期

5. **统一的 24／64 与当前负载缺少实测对应。** 第 14 波的 96 个普通兵名额在全部同时存活时会有 32 只走溢出路径。在某波退场完且只留 24 个空闲对象的情况下，下一波若达到这一级并发，至少创建 72 个该模板。稀有组件或重型模型同样可各自保留 24 个空闲对象，池没有全局对象或内存预算。建议先按池键记录同时租用峰值、冷创建、复用、溢出、淘汰和空闲峰值，按高频与低频模板分配预算。以正常防守和低击杀压测作为两组样本。溢出继续出怪以保留正式刷怪节奏。
   [容量判断](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L178) · [满池与回收裁剪](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L256) · [场景出怪配置之一](../../Assets/Scenes/DOUBLE_LAYER_FACILITY.unity#L297076)
6. **预热入口尚未接线，直接启用也会集中激活模板。** `Warm` 当前在活动池根下实例化活动模板，再逐个停用，故会运行激活回调。方法同步完成整批工作，也不会执行出怪口动态补装血量、命中体或战斗组件的完整流程。建议在加载／布防的可用时间内分帧预建，先从普通兵 8–12 只做对照，采用停用层级装配。必要的一次性初始化和激活带来的成本应在 Player 中分别测量。首领两类无人机可共用纯模板池，但要先把首领组的生命值、核心伤害、名称和 HUD 标记做成每次租用显式配置，并复测普通飓风与增援交替；TF-04 的一次性演出保留原路径。
   [预热](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L173) · [动态补装](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L561) · [四组出怪](../../Assets/Scripts/TowerDefense/Core/WaveManager.cs#L96)
7. **空闲库存持有上一轮引用，场景清理依赖单场景假设。** 归还只拆核心回调，`SpawnPoint`、经济实例、路线和核心目标等到下次租用才清空；寻路列表清空后仍保留已扩张的缓冲区。正式换局采用单场景重载，场景根节点通常随场景销毁，未发现已证实的跨局泄漏。加载额外场景后卸载任何场景时，当前处理器却会清空所有池并丢弃根节点引用，未卸载场景里的空闲对象可能留在层级里。建议在归还时释放本局和本轮引用，场景或 `RunId` 作为池所有者；卸载时只清对应池并显式销毁相应库存。给退出首领阶段或长时间空闲的库存一个可测量的裁剪点。
   [归还清理](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L194) · [路线清理](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L196) · [关闭／卸载](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L372) · [单场景载入](../../Assets/Scripts/FPS/UI/GameStartMenu.cs#L268)
8. **模板准入和配置 API 无法保证已有实例仍符合契约。** 准入只检查少数根组件，新增带状态的子组件也会自动入池。重置组件列表首次发现后永久缓存，运行时新增或替换的组件可能遗漏；外部销毁必要组件也不一定让重置失败。`ConfigureLimits` 只改数值，已有超额空闲库存不会立即收缩，取得路径也会先复用旧库存。建议为正式模板明确标记或维护已验收清单，区分必需组件、可动态安装组件和可清理子组件。调低预算时立即裁剪空闲实例，让已租用对象正常退场后收缩，并在验证中覆盖变更预算和损坏模板。
   [准入／预算](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L135) · [复用流程](../../Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs#L226) · [重置缓存](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L166)
9. **场景查询和逐次伤害日志仍可能占用帧预算。** 等待过波时各入口每帧各自调用波次就绪检查，重复枚举并产生数组，即使同一帧已获相同结论。伤害入口对每次有效伤害拼接并输出日志。建议由 `WaveManager` 每帧共享一次结果或直接用波次结算计数；在正式 Player 关掉高频伤害日志，再用等量敌群对照测量。敌人池不包含其飞行弹体，Profiler 仍应单列弹药和特效的创建与销毁数据。
   [过波检查](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L329) · [伤害日志](../../Assets/Scripts/TowerDefense/Enemies/EnemyHealth.cs#L301) · [无人机弹体](../../Assets/Scripts/TowerDefense/Enemies/HurricaneDroneRound.cs#L140)
10. **曾被点燃的敌人保留整套燃烧特效。** 首次点燃会添加两个粒子系统、一盏灯和运行时材质。回收会停播和清粒子，但空闲实例仍保留这些对象。复用后燃烧脚本也会在未燃烧时反复请求停止特效。材质由 `new Material` 创建，设置了 `HideAndDontSave`，未找到该组件显式销毁材质的代码。建议用共享材质或补齐原生材质的销毁所有权，在燃烧结束时停用组件的逐帧更新。测量充分点燃后回大厅的材质数和内存，再决定是否拆成独立特效池。
    [燃烧组件](../../Assets/Scripts/TowerDefense/Core/FireStatusEffect.cs#L20) · [燃烧表现分配](../../Assets/Scripts/TowerDefense/Core/FireStatusEffectVisual.cs#L52) · [运行时材质](../../Assets/Scripts/TowerDefense/Core/FireStatusEffectVisual.cs#L127)

## 首领阶段的接入前置检查

- `ConfigureBoss` 设置的核心伤害随后被 `Initialize` 清空，到达时就会按兵种结算。建议先清旧租约状态，再应用该组配置，并单独验证每种敌人的核心伤害。
  [设置首领配置](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L516) · [初始化](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L95) · [到达结算](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L255)
- 首领协程在两只敌人之间等待时，胜利检查只看当前活动血量列表。若列表在该间隙为空，可提前判胜，余下名额仍在协程中。建议显式跟踪待生成名额或协程完成状态，并要求待生成与在场敌人都归零后才判胜。覆盖两次生成之间消灭所有在场敌人的情形。
  [分批生成](../../Assets/Scripts/TowerDefense/Core/WaveManager.cs#L96) · [胜利检查](../../Assets/Scripts/TowerDefense/Core/GameFlowManager.cs#L137)

## 验收顺序

1. 确认同一份租约只结算一次，覆盖普通击杀、到达核心、机器狗自爆、重复归还、意外停用、生成即到达、开发跳波和返回大厅重开。
2. 固定种子与布防脚本，在 Windows Player 比较关池、现状与分帧预热三组。采集第 1 波、第 14 波和首领增援的创建／回收峰值、GC 分配、主线程 P95／P99 帧耗时和空闲库存内存。
3. 对比开始对局前、打完三局重开后及返回大厅后的内存快照。按兵种查看空闲实例、已移除场景的引用、动画／粒子资源和池根数量。以实测峰值和回大厅后的释放结果定正式预算。
