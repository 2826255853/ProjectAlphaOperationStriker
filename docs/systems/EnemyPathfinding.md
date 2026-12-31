# 敌人寻路系统

**雷鸣工厂的地面敌人沿预设的三维货运路线攻向核心，局部追击才会用到二维网格 A*。飞行敌人默认直飞，配置集结点后先按顺序经过集结点再飞向核心。** 普通地面入口若没有配置货运路线，也可以用 A* 规划整段任务。排查走错路时，先确认出生选路，再看战斗是否接管，最后检查下一步移动是否受阻。

本文依据仓库内的运行时代码、编辑器生成器和雷鸣工厂地图源。文中的默认参数可由场景或预制体覆盖。第 6 节的风险按代码路径推断，未测量运行时耗时或故障频率。

**优先排查三处。** 追击结束后直接走向旧路点，可能切过墙角。普通网格任务断路后缺少自动恢复条件，可能阻塞波次。密集布防时，每个移动子步都要遍历活跃陷阱，值得先测量这部分开销。

## 源码入口

| 模块 | 职责 |
| --- | --- |
| [EnemySpawnPoint](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs) | 在 `CreateEnemy` 中选择移动模式，传入出生位置、速度与核心。 |
| [AuthoredMonsterRoute](../../Assets/Scripts/TowerDefense/Enemies/AuthoredMonsterRoute.cs) | 把关卡配置的分支节点转换为世界坐标路线。 |
| [MonsterPathGrid](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs) | 管理通行格与地表高度，提供 `TryFindPath`。 |
| [MonsterPathFollower](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs) | 保存任务状态，执行当前路点，处理追击、归队与抵达。 |
| [GroundEnemyCombat](../../Assets/Scripts/TowerDefense/Enemies/GroundEnemyCombat.cs) | 判断目标能否追击，生成临时战斗路径。 |
| [EnemyInstance](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs) 与 [EnemyCore](../../Assets/Scripts/TowerDefense/Core/EnemyCore.cs) | 区分抵达、击杀和移除，按当局身份及敌人类型结算核心伤害。 |

## 1. 出生时如何选路

预设路线与 `PathGrid` 可以共存。网格还用于出生散布和横向分道。跟随器直接更新 `transform.position`，这条执行链没有调用 `NavMeshAgent`。

[EnemySpawnPoint.CreateEnemy](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L456) 是定时刷怪、手动 `SpawnEnemy` 和入侵组 `SpawnInvasionEnemy` 的共同入口。空中入口强制飞行，其余按波次类型或入口默认值决定。目标优先取核心，再取 `targetPoint`，最后用 `targetPosition`。按下表从上到下匹配，命中即停止。

| 条件 | 跟随器初始化方法 | 实际执行的路线 |
| --- | --- | --- |
| 飞行怪 | `InitializeFlying` | 清空跟随器网格；按顺序经过已配置的飞行集结点（空项/无效点跳过，坐标为 0 时保持原直飞），全部到达后切换目标，向核心 Y 加 `flightHeight` 后的点直飞。跳过地面阻挡检测。 |
| 地面入口挂有 `AuthoredMonsterRoute` | `InitializeAuthoredRoute` | 按入口生成序号轮换分支。普通怪在末节点高度补上核心的 XZ，TF-04 首领沿中心线到接近点即可结算。 |
| 其余地面怪有核心且启用 `useTargetWaypoint` | `InitializeViaWaypoint` | 先去必经点。第一段完整到达后，`BeginCoreLeg` 才把 `finalCore` 转为当前目标并重建第二段。 |
| 其余地面怪 | `Initialize` | 有网格时搜索当前目的地。无网格时直接走向目标，两段式任务的每一段也遵循此规则。 |

`Awake` 优先保留入口自己的网格，缺失时依次取 `core.PathGrid` 和场景中任意一个 `MonsterPathGrid`。多网格关卡应显式绑定。**缺少网格**允许直行，**已有网格但搜索失败**会保留单位并停止沿任务前进，两者的排查方向不同。

## 2. 关卡数据怎样变成路线

### 雷鸣工厂的两份数据

[ConfigureFacilityGameplay](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Gameplay.cs#L39) 在编辑器中读取 [地图源](../../Assets/Editor/MapForge/MapSources/double-layer-facility.json)，从 `energy-core` 复制生命、分类伤害和抵达半径，按启用的 `unity.spawnPoint` 配置入口、波次、方向和速度。运行时使用已绑定的组件和节点。

1. **带高度的任务分支。** 从 `route-cargo-{laneId}-start` 出发，[CollectFacilityRoute](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Gameplay.cs#L1289) 按 `unity.pathNode.links` 递归展开，每个叶子生成一个 `Transform[]`。当前分支有环、引用丢失或叶子未标为 `end` 会报错。生成器校验后方 `enemy-spawn-upper-*` 各有一条分支，其余地面入口各有两条。玩家楼梯不会因具有碰撞体就加入货运图。
2. **地面可通行区域。** [CreateFacilityLaneGrid](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Gameplay.cs#L938) 根据地坪、侧翼和隧道边界生成 1 米格，写入双隧道的高度条带，按正面路宽与支撑、后方坡脚和侧翼通道开放格子。[GroundRoads](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.GroundRoads.cs#L291) 继续补充道路通行格，并分别维护陷阱布防范围。`ValidateInteriorGroundRoads` 检查到坡道接近点的搜索结果，明确要求 `reachedRamp` 为真。[ValidateCargoRoutes](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Cargo.cs#L10) 检查货运路线的几何通行。两类校验分别覆盖格子连通性和实体净空。

按当前 JSON 中启用的入口逐一展开链接，可得到 **7 个地面入口、12 条地面任务分支，另有 4 个飞行入口**。下表统计原始节点，包含起点和终点，未计入运行时的横移采样和核心补点。

| 地面入口的 `laneId` | 每入口分支数 | 每条节点数 | 终点 |
| --- | ---: | ---: | --- |
| `left`、`right` | 2 | 115 | 经隧道后分往二层左、右终点 |
| `middle` | 2 | 21 | 二层左、右终点 |
| `pump`、`workshop` | 2 | 30 | 二层左、右终点 |
| `upper-left`、`upper-right` | 1 | 10 | 各自同侧终点 |

这五个双分支入口共用分岔节点 `route-cargo-freight-main-6`。例如中路两只敌人先后选中的路线直到该节点才分开。如果两侧终点同时异常，先查这个节点的 `links` 和两个下游分支。

普通地图另有 [MapForgeWorldImporter.CreateGameplayObjects](../../Assets/Editor/MapForge/MapForgeWorldImporter.cs#L477) 入口。它读取 `data.pathGrid` 的原点、行列、格距和高度，优先拷贝 `openCells`，缺失时用 `OpenSegment` 逐格打通线段。只有将分支实际配置到 `AuthoredMonsterRoute`，出怪口才会选择预设路线。

### 同一路口为何会走出不同轨迹

- [BuildGroundSpawnDistribution](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L715) 在雷鸣工厂按入口方向筛选 6 × 4 米出生区内的开放格，按最多五档横移量分组、分散选点。横移上限考虑通道半宽、敌人半宽与 0.5 米余量，最高 3 米。无有效候选时退回入口原点并取消偏移。分布按波号和数量缓存，运行时种子包含 `Environment.TickCount`，跨局复现需要记录种子。
- [BuildRoute](../../Assets/Scripts/TowerDefense/Enemies/AuthoredMonsterRoute.cs#L49) 用 `abs(spawnSequence - 1) % routes.Length` 选分支。这里用入口生成序号，波内序号用于分配出生位置。两条分支时，第 1、3 只走第一条，第 2、4 只走第二条。节点位置在生成时复制为世界坐标，之后移动节点不会自动刷新已有敌人的路线。
- 有横移时，原始段长至少 12 米且高差不超过 0.01 米才尝试分道。约每米采样一次，非首段前 4 米平滑进入车道，各段最后 4 米回中。有网格时任一点越界或关闭，就只追加该段原终点。短段和坡段同样保留原终点。TF-04 的首领分支通过 `GetRoute(spawnSequence, null)` 跳过横移和追加核心中心。

## 3. 网格搜索的实现与返回值

### 数据结构与代价

[MonsterPathGrid](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs#L51) 把局部 XZ 除以 `cellSize` 后向下取整，按 `index = x + y × columns` 展平。格坐标的 y 对应局部 Z。网格原点位于格角，`CellToWorld` 在两轴各加半格取中心。高度默认取 `pathHeight`，命中 `SurfaceStrip` 时沿局部 Z 对高度样本线性插值。**高度只改变采样位置，一个 XZ 格仍只有一个通行状态。**

| 数据 | 作用 |
| --- | --- |
| `bool[] openCells`、`byte[] placementPermissions` | 前者决定怪物通行，后者的 0、1、2 分别表示继承、禁止、允许布防。可走与可放是两个判定。 |
| `searchCosts`、`searchParents`、`reversePath` | 记录累计代价、前驱和反向回溯结果，再按起点到终点输出世界坐标。 |
| `searchHeap`、`heapPositions` | 二叉最小堆保存待扩展格，反向索引支持发现更低代价时原地上浮。 |
| `searchStamps`、`closedStamps`、`searchGeneration` | 区分本轮已发现、已关闭的格子。每轮清零堆长度，代数回绕到零才清空标记数组。工作数组由同一网格的串行查询复用。 |

[TryFindPath](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs#L204) 执行四邻域 A*。起终点若越界或关闭，分别全表寻找曼哈顿距离最近的开放格，等距保留行优先顺序中首个匹配。这个投影没有检查与另一端是否连通。

1. 从修正后的起点开始，只扩展开放且未关闭的上下左右邻格。令 `d` 为归一化的行进方向 XZ，`e` 为单位邻步。有方向时每步代价为 `1 + 0.05 × (1 − dot(e, d))`，顺向、垂直、逆向分别为 1、1.05、1.10。无方向时每步为 1。
2. [SearchScore](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs#L412) 以累计代价加到目标的曼哈顿距离排序，有方向时再减去 `0.001 × dot(起点到当前格的单位向量, d)`。分数相同按格索引排序。方向既参与累计代价，也微调扩展顺序。搜索不计楼层、坡度、身体宽度或实时陷阱占用。
3. 弹出目标后沿前驱回溯，通常不输出起点格，输出沿途格心。命中原目标格时追加精确的 `targetWorld`。若堆耗尽，回溯到已弹出格中距**修正后目标**曼哈顿距离最小者，只有严格更近才更新。

设网格共有 N 格。按四邻域和二叉堆实现，搜索最坏时间为 O(N log N)，复用工作区为 O(N)。非法起点和终点各会额外触发一次 O(N) 扫描。路径回溯还需按输出格数转换坐标，每次转换顺序匹配高度条带。

### 两个布尔值必须分开读

| 返回值 | `reachedTarget` | 示例与调用含义 |
| --- | --- | --- |
| `true` | `true` | 命中原请求目标格。起终同格时只输出目标世界坐标。表示有完整路线，敌人仍需实际走到。 |
| `true` | `false` | 目标被替换为开放格，或不连通但存在更近的可达格。可走到替代点，不能据此切换必经段或判定突破。修正后同格也可只返回一个格心。 |
| `false` | `false` | 没有开放格、断路且没有比起点更近的可达格，或输出列表为空引用。没有可用路线。 |

若只有起点被修正，仍可能得到 `true / true`。通用近战因此先检查敌人脚下格。四参数重载会丢弃 `reachedTarget`，只适合不需要区分完整与部分路线的调用者。

## 4. 从重建路径到突破核心

### 4.1 哪些事件会改变当前路径

[MonsterPathFollower](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L294) 用 `waypoints + waypointIndex` 表示当前执行进度，另用 `authoredMissionRoute + authoredNextWaypoint` 保存预设任务进度。每帧都会推进移动，只有下列事件会建路或换路。

| 触发条件 | 执行动作 | 是否调用 A* |
| --- | --- | --- |
| 出生初始化、显式 `RebuildPath` | 清空当前路点并退出战斗路径。预设路线复制任务列表并恢复索引，飞行或无网格生成直达点 | 只有普通有网格任务需要搜索，已在核心范围内时可直接抵达 |
| `SetDestination` 两个重载 | 清除预设任务、核心绑定和必经点状态，切换为地面目标后重建 | 取决于是否还有网格。原核心任务会被取消 |
| 普通网格任务的目标 Transform 移动 | 非战斗、非预设且有网格时，目标距上次建路位置**严格超过一格**才重建 | 是。坐标常量、飞行和预设路线不走该检查 |
| 完整走完必经点段 | 地面调用 `BeginCoreLeg` 改绑核心并重建；飞行集结点按序推进，全部到达后才在 `BeginCoreLeg` 切回核心 | 有网格时按当前位置重新搜索；飞行直接重建直线航点 |
| 选中战斗目标或刷新追击 | 战斗组件先评估候选路径，`FollowCombatPath` 复制选定结果并从索引 0 开始 | 可能为多个候选分别搜索，跟随器接管时不再搜索 |
| 战斗丢失目标或退出 | `ResumeMissionPath` 仅在正在追击时调用重建 | 普通任务重新搜索，预设任务直接走向保存的下一个节点 |
| 仅调用 `SetOpen` 或放置实体陷阱 | `SetOpen` 修改掩码并让绘制缓存失效，实体阻挡在步进时检查 | 均不会主动通知已有跟随器重算 |

### 4.2 逐帧推进与阻挡

[Tick](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L334) 依次处理状态、路点和抵达。

1. **计算本帧可走距离。** 未初始化、已抵达或处于演出时跳过常规推进。`CombatMovementPaused` 只暂停战斗路径，`MissionMovementBlocked` 只拦截任务移动。距离预算为 `moveSpeed × MovementSpeedMultiplier × deltaTime`，追击时再乘 `CombatSpeedMultiplier`。允许一帧经过多个路点，中间点必须走到，只有最后一点使用 `stoppingDistance`，默认 0.05 米。
2. **决定移动方向。** 预设任务和飞行保留三维位移。普通地面网格任务与地面追击把目标 Y 固定为当前 Y，因此即使格心含坡高，跟随器也不会自动沿坡升降。开启 `turnBeforeMoving` 的地面单位先原地转向，其余边走边转。
3. **裁剪地面步长。** [TrapGroundCollision.LimitStep](../../Assets/Scripts/TowerDefense/Traps/TrapGroundCollision.cs#L23) 根据敌人体宽和高度扩张陷阱实体盒，在盒子局部空间检测移动线段，长方体敌人以水平半对角线留出转身余量。随后 [FacilityShutter.LimitStep](../../Assets/Scripts/TowerDefense/Facility/FacilityShutter.cs#L175) 截停卷帘门前的移动。通用近战用 `StrikeShutter` 攻门，其余单位按基础 1 秒冷却撞门，每次 15 点伤害，攻速倍率影响冷却。障碍移除后可以继续原路。
4. **提交位移并更新索引。** 地面 `InterceptGroundStep` 可以先消耗本次位移。只在执行预设任务时同步 `authoredNextWaypoint`。追击经过的路点不会推进任务进度。

### 4.3 战斗如何借用寻路

[GroundEnemyCombat.Update](../../Assets/Scripts/TowerDefense/Enemies/GroundEnemyCombat.cs#L71) 的执行顺序为 −10，通常先于跟随器。常规状态下，目标失效会立即重选，否则按 `repathInterval` 刷新，默认 0.25 秒。以下为通用近战的默认值，特殊敌人另有规则。

1. **先处理挡路陷阱。** [TryInterceptRoadBlocker](../../Assets/Scripts/TowerDefense/Enemies/GroundEnemyCombat.cs#L244) 用 `MissionStep` 投影到水平面，找这一步首先撞到、可攻击且能接近的拦截道路陷阱，忽略可踩踏地板陷阱。预设任务优先从保存的任务索引取方向，其余情形回退到当前路点方向。
2. **再追玩家。** 默认发现距离 8 米，已锁定时放宽至 12 米。玩家脚下须在开放格，与道路高度相差不超过 0.6 米，且没有卷帘门隔开。常规追击要求完整到达玩家格，水平路径长度不超过 12 米。红橙、黄绿改造人的 `DirectSwipe` 分支可以在近身可见时原地攻击。
3. **再选陷阱。** 优先保留仍合法的原陷阱，否则遍历 `TrapInstance.ActiveTraps`，在 8 米探测范围内选路径距离最短的合格对象。带实体盒的陷阱取接触点。允许部分路径，但末端到接触点不得超过攻击距离，计入末端间隙的总长不得超过探测距离的两倍。
4. **判断能否攻击。** [TryBuildCombatPath](../../Assets/Scripts/TowerDefense/Enemies/GroundEnemyCombat.cs#L299) 要求有网格时起点开放，并排除位于已标注斜坡上的起点或路径点。普通攻击要求水平直线距离和「剩余路长 + 路径末端到目标的距离」都在 1.5 米内，以减少隔拐角攻击。攻击时暂停战斗移动，无目标则恢复任务。

**例子**　中路敌人正走向货运坡道，玩家在邻近开放路口进入探测范围。若没有挡路陷阱且路线满足上限，战斗组件覆盖当前路点。玩家随后跳上超出高度容差的平台，敌人重选目标。没有其他目标时，跟随器取回原分支和下一个未走完的节点。当前位置到该节点之间没有额外的接回路径搜索，这正是第 6 节第一项风险的来源。

| 特殊行为 | 与跟随器的交互 |
| --- | --- |
| [自爆机器人](../../Assets/Scripts/TowerDefense/Enemies/SelfDestructBotEnemy.cs#L486)、[RedMantle](../../Assets/Scripts/TowerDefense/Enemies/RedMantleStateMachine.cs#L387) | 各自构建战斗路径。前者按引爆范围判断能否接受陷阱附近的部分路径，后者追玩家要求完整可达。两者没有复用通用近战的整条路径坡段检查。 |
| [裂颚猎犬](../../Assets/Scripts/TowerDefense/Enemies/CrackjawHound.cs#L29)、[爆破机器狗](../../Assets/Scripts/TowerDefense/Enemies/BombHoundEnemy.cs#L33) | 前者检查下一步，遇阻设置任务暂停并啃咬。后者在当前点和实际移动线段上检查首次进入 2 米触发范围的位置，先引爆再终止步进。 |
| [飓风无人机](../../Assets/Scripts/TowerDefense/Enemies/HurricaneDroneEnemy.cs#L413) | 悬停开火时保存速度并禁用跟随器，结束后恢复，避免转向逻辑与飞行移动争用朝向。 |
| [TF-04 演出](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L112) | `BeginCinematic` 后由 `AdvanceCinematicDistance` 按目标里程增量推进同一条路线，常规 `Tick` 和 `RebuildPath` 暂停。`EndCinematic` 交还控制，保留已走进度。 |

### 4.4 何时算突破

- **飞行集结点（`EnemySpawnPoint.FlyingRallyPoints` / `FlyingRallyPositions`）**：按列表顺序保存世界坐标，空列表保持原直飞。未配置时依次回退到入口上的 `AuthoredMonsterRoute` 分支和 `useTargetWaypoint` 必经点，与地面配置对齐。空对象、已销毁 Transform 和非有限坐标会被跳过；连续重合的点不会重复触发，也不会在未到达最后一个集结点前结算核心。到达事件仍由 `CompleteArrival` 单次触发，核心伤害继续走 `EnemyInstance.HandleArrived` 的飞行怪结算。
- [HandleCurrentDestinationReached](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L439) 在路点耗尽时先排除战斗路径和未完整到达的路径，再处理必经点。无核心的普通目的地可触发 `Arrived`，不会造成核心伤害。
- [EnemyCore.IsWithinArrivalRange](../../Assets/Scripts/TowerDefense/Core/EnemyCore.cs#L44) 只比较 XZ。雷鸣工厂地图源的半径为 0.35 米。非预设、非战斗且当前目标是核心时，建路、帧开始和实际移动后都有机会按真实距离提前抵达，**即使搜索只给出部分路径**。普通预设任务须走完路线再检查半径。TF-04 允许在指定接近点完成。
- `CompleteArrival` 只触发一次事件。[EnemyInstance.HandleArrived](../../Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs#L111) 要求有核心目标，且能从 `Alive` 转为 `Leaked`。确认属于当前局且入口核心有效后才扣血。地图源配置地面 2 点、飞行 1 点，[TF-04 首领组](../../Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Gameplay.cs#L136) 覆盖为 15 点。绑定跟随器时还会补查 `HasArrived`，覆盖出生即抵达的情况。
- [IsWaveResolvedAcrossSpawnPoints](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L403) 会等待本波所有参战入口完成生成，且本波没有存活实例。因此无法继续前进的存活怪会影响整波结算。

## 5. 现有设计的优点

- **跨层路线可控。** 关卡作者可以指定坡脚、转弯、升层和大型首领的接近点。局部战斗仍可查询二维道路，避免让单层格子决定上下层连接。
- **任务与追击分离。** 单独的任务游标和核心绑定让战斗结束后仍能沿原分支推进。战斗路点耗尽不会触发下一任务段或扣血。
- **搜索结果保留了用途差异。** 同样的部分路径可用于接近路边陷阱，却不能直接证明玩家或必经点可达。真实核心距离和单次结算又提供了独立检查。
- **重复搜索已有内存复用。** 网格工作数组、代数标记、可更新优先级的堆和战斗候选列表减少了逐次清表与分配。后续优化可以优先减少无效查询和全量遍历。

## 6. 优化建议与验收顺序

按失败后果、覆盖的敌人和触发频率排序。同级按编号先后推进。P1 优先保护路线和波次，其次处理高频计算。P2 解决特定行为和工具间的不一致。P3 在测量收益后再增加缓存。以下均为建议，尚未修改游戏逻辑。

### P1 · 1　验证追击结束后的归队路线（准确性、稳定性）

**影响范围**　所有会离开预设路线再归队的地面怪，尤其是直角路口、长直段和坡道入口。[ResumeMissionPath](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L100) 恢复旧索引后，从追击终点直走到原节点。沿途的陷阱和卷帘门仍能截停它，但没有校验该线段是否跨过关闭格、墙角或无支撑区域。

**改进与验收**　保留原分支和必经节点，先检查同层直线是否有足够净空。不能直达时，用网格求一段到原路上同层可达点的连接路径，再恢复三维任务。跨层段应回到坡脚等已知入口。让玩家把敌人引过 L 形路口后脱离，检查返程不穿墙、不跳过坡道、不反复折返，最后只结算一次。

### P1 · 2　让断路有明确状态和恢复条件（稳定性）

**影响范围**　普通网格任务和必经点任务。部分路径耗尽后，`HandleCurrentDestinationReached` 直接返回。静止目标不会满足移动阈值，[SetOpen](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs#L141) 也没有唤醒等待者。若无其他重建事件，敌人可能持续存活，所有入口都在等待这一波结束。雷鸣工厂正常的预设任务不依赖这次全程搜索。

**改进与验收**　区分无路、部分到达、正在攻门和主动停步。给通行掩码增加独立版本号，变化时优先唤醒受影响的等待者，补充低频退避重试并记录入口、波次、起终格与失败原因。地图生成时检查两段必经路线。封闭第一段后确认不跳段、不扣血，重新开放后应自动续行，永久断路应产生可定位的告警。不可把超时直接视作突破。

### P1 · 3　缩小每帧碰撞与每轮索敌的扫描范围（性能）

**影响范围**　密集布防和多入口同时出怪。[LimitStep](../../Assets/Scripts/TowerDefense/Traps/TrapGroundCollision.cs#L35) 对每个实际地面移动子步遍历全部活跃陷阱。`TryInterceptRoadBlocker` 和 [SelectTarget](../../Assets/Scripts/TowerDefense/Enemies/GroundEnemyCombat.cs#L175) 也会扫描，多个合格候选可能各跑一次 A*。若一帧有 S 个地面移动子步、T 个陷阱，仅步长裁剪最坏就检查 S × T 个候选。地图断开时，一次搜索还可能遍历整个起点连通区。

**改进与验收**　先统计每帧子步数、扫描对象数、搜索次数、扩展格数和主线程耗时的第 95 百分位。按楼层和空间分区登记实体陷阱，移动只查询扫过范围加身体半径，索敌只查探测范围。错开普通重选时刻，目标失效仍即时处理。按相同种子、波次和布防对比优化前后，核对首个阻挡物、攻击对象、实际扣血与耗时峰值。共享网格的堆和代数数组可变，若并发查询须先隔离每次搜索的工作区。

### P2 · 4　统一坡道与楼层的追击条件（准确性、可维护性）

**影响范围**　正面双隧道、上层投影与地面重合处。通用近战会读取玩家脚下的连续坡高并拒绝经过标注斜坡的路径。自爆机器人和 RedMantle 以格心高度筛选玩家，候选路径检查也有差异。三者追击时都由跟随器压平 Y，可能出现同一位置一个怪拒追、另一个怪沿错误高度追击。

**改进与验收**　提取共享的地表高度、起点层、可走路段与完整性检查，保留各怪的追击范围、引爆距离和攻击动作。先明确哪些单位允许上坡追击，允许者按实际地表更新 Y。用坡底、坡中、坡顶和上下层同 XZ 四组位置逐类核验，确保不能隔层近战或悬空。仅在需要跨层自由追击时再引入分层网格与显式连接边。

### P2 · 5　明确移动暂停由哪个行为控制（稳定性、可维护性）

**影响范围**　炮兵蜘蛛和后续专用战斗组件。[ArtillerySpiderCombat](../../Assets/Scripts/TowerDefense/Enemies/ArtillerySpiderCombat.cs#L62) 在开火后 0.35 秒及近距离写入 `CombatMovementPaused`，但任务移动不会读取该标志。同时 [CreateEnemy 的自动挂载条件](../../Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs#L557) 未排除炮兵组件，满足其余条件时还会加上通用近战。存在停步失效或多个脚本争用移动状态的风险，需在实际生成路径验证。

**改进与验收**　为专用战斗组件声明是否接管移动，统一处理任务暂停与战斗暂停，避免继续扩展按类型排除的条件。通过正式出怪口生成炮兵，分别记录远距开火、进入 5 米、目标死亡后三段的组件列表、路径类型和逐帧位移，再回归近战、飞行悬停与首领演出。

### P2 · 6　小地图区分完整路线和部分路线（准确性）

**影响范围**　使用网格和必经点的入口。[MiniMapUI.BuildRoutePreview](../../Assets/Scripts/TowerDefense/UI/MiniMapUI.cs#L213) 使用忽略 `reachedTarget` 的重载。第一段只走到断点时，预览仍可能从原必经点计算第二段并拼接，画出运行时不会走的连线。预设入口展示全部分支中心线，也不代表单只怪的横移或追击轨迹。

**改进与验收**　两段都读取完整性标记，第一段不完整时停止拼接并标出断点。将通行版本加入预览缓存失效条件。分别断开第一段、第二段并恢复，核对预览终点与跟随器实际可走终点一致。

### P3 · 7　按实测结果减少全图扫描与重复计长（性能）

**影响范围**　[FindNearestOpen](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs#L310) 每修正一个非法端点就扫完整张表。`BuildGroundSpawnDistribution` 为每个需要新分布的入口遍历全部格子。[RemainingPathDistance](../../Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs#L70) 每次读取都会从当前索引累加剩余路段。三项分别随非法端点次数、入口数和剩余路点数增长。

**改进与验收**　先分别计数。若端点修正频繁，按通行版本缓存最近开放格，保留等距时按格索引选取的规则。出生候选只遍历旋转出生矩形的网格包围范围。长路径频繁计长时缓存后缀长度，只更新当前位置到下一点的距离。用同一组关闭格、同一种子和逐帧位移对比修正结果、出生分布与剩余距离，并记录额外内存。

## 7. 建议的最小回归集

| 场景 | 关键观察值 | 通过条件 |
| --- | --- | --- |
| 同格、关闭目标、断开区域、全关闭，再连续搜索 | 返回值、`reachedTarget`、末点、堆长度 | 同格保留精确目标，部分路径不冒充完整路径，上一轮残留不影响下一轮 |
| 必经点前断路，随后重新开通 | `IsTravellingToRequiredWaypoint`、`HasArrived`、本波存活数 | 未到必经点不切段，修复后只在到达核心时结算。当前实现需显式触发重建 |
| 中路两条分支分别引怪至墙角后脱战 | 任务索引、实际轨迹、坡脚与坡顶高度 | 保留分支，接回路段有支撑且不穿墙 |
| 路上放置实体塔、可踩踏陷阱和卷帘门 | 步长、当前目标、攻击冷却、门状态 | 实体阻挡有效，可踩踏陷阱不截停，门破后续行 |
| 普通地面怪、飞行怪、TF-04 分别突破 | `Arrived`、`Resolution`、核心生命差值 | 按雷鸣工厂配置分别扣 2、1、15 点，击杀与突破互斥 |

以上是后续改动的验收条件。本次仅核对源码与地图源链接，未执行 Unity Play Mode 或性能采样。
