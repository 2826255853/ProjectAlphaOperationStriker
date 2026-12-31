# 蒙面突击兵 AI 行为控制方案：路线锚定的仇恨、追击与注意力约束

> 适用对象：普通地面小怪「蒙面突击兵 / Masked Assault Trooper」（`Assets/Prefabs/MaskedAssaultTrooper.prefab`，出怪时由 `EnemySpawnPoint` 动态挂 `GroundEnemyCombat`）。
> 结论先行：把**原定行进路线**设为唯一不可被战斗改写的主状态；仇恨、追击、挑衅、引诱都只是挂在路线上的**有预算的临时覆盖层**。反应分为「原地反应 / 路线内清除 / 有界出击」三档，越靠后的档位约束越严，且任何档位退出后都能确定性地回到原路线游标。

---

## 0. 现状基线（代码事实，2026-12-20 核对）

| 项目 | 现状 | 代码位置 |
| --- | --- | --- |
| 控制组件 | 地面怪出怪时动态添加 `GroundEnemyCombat`（预制体未序列化该组件），默认值：玩家发现 8 m、脱离 12 m、高度容差 0.6 m、陷阱发现 8 m、近战距离 1.5 m、攻击 10、间隔 1 s、重寻路 0.25 s | `Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs`、`GroundEnemyCombat.cs` |
| 路线载体 | `MonsterPathFollower` 同时持有任务路线与战斗路径：`authoredMissionRoute`（逐怪含横向车道偏移与斜坡高度）、`followingCombatPath` 开关、`authoredNextWaypoint` 游标（仅在非战斗路径推进） | `MonsterPathFollower.cs` |
| 覆盖与恢复 | `FollowCombatPath()` 只替换当前 `waypoints`，不改任务目的地；`ResumeMissionPath()` → `RebuildPath()`：授权路线从 `authoredNextWaypoint` 原游标续走，网格路线从当前位置重新寻路到终点。任务到达结算在 `followingCombatPath` 时被忽略（"追到玩家/陷阱不得完成任务"） | `MonsterPathFollower.cs` 90–106、294–330、439–454 |
| 当前选目标顺序 | ① 路面拦截陷阱（footprint 与下一步段相交）→ ② 近战直接挥刀玩家 → ③ 8 m/12 m 迟滞内且可达的玩家 → ④ 保留当前陷阱 → ⑤ 最近可达陷阱（平面 ≤ 8 m、路径 ≤ 16 m）→ ⑥ 回任务路线 | `GroundEnemyCombat.SelectTarget()` |
| 攻击门槛 | 平面距离 ≤ 攻击距离，且「剩余路径 + 目标距离」≤ 攻击距离（防隔墙/拐角隔格打人）；攻击期间 `CombatMovementPaused` | `GroundEnemyCombat.Update()` 115–121 |
| 已有的参考模式 | 自爆机器人：挑衅半径 7 m / 脱离 10 m，`FollowCombatPath` 后 `ResumeMissionPath`；赤斗篷 `RedMantleStateMachine`：巡逻跑 → 10 m/60° 扇形蓄 2 s 锁定 → 2 s 前摇 → 双倍速追击，10 s 超时或离开通行网格即回路线，并进入 5 s 锁定冷却 | `SelfDestructBotEnemy.cs`、`RedMantleStateMachine.cs` |

**基线缺口（正是本方案要补的部分）**

1. **无路线锚点与追击时长**：玩家保持在 12 m 脱离半径内即可被连续"风筝"，`TryBuildCombatPath(..., playerDisengageDistance)` 每次都从怪物当前位置算 12 m 预算，可无限拉离原路线。
2. **陷阱偏离只受 16 m 路径长度约束**：没有"必须位于路线走廊内"的限制，远处陷阱可以把怪引走。
3. **攻击距离/阻挡校验之外缺少走廊与预算的联合约束**，目标切换后预算从当前位置重新起算。
4. **蒙面突击兵没有显式的"挑衅"规则**；只有自爆机器人与赤斗篷各有独立机制。
5. `GroundEnemyCombat` 被改造人、角兽、机械蜘蛛等共用，任何收紧都要**按兵种隔离**，不能直接改默认行为。

---

## 一、核心机制

### 1.1 双层状态模型：任务路线只读，战斗只是覆盖层

| 层 | 内容 | 可变性 | 约束 |
| --- | --- | --- | --- |
| **任务路线层（主状态）** | `authoredMissionRoute`（逐怪实例）、`authoredNextWaypoint` 游标、目的地/核心；无授权路线时为到核心的网格路线 | 只允许"沿路线前进"单向推进 | 战斗逻辑**禁止**调用 `SetDestination` / `Initialize*` / `RebuildPath` 改写目的地；禁止写 `authoredNextWaypoint`（合法重同步除外，见 2.5） |
| **战斗覆盖层（临时）** | 当前目标 `playerTarget`/`trapTarget`、锚点 `A`、走廊半径 `R`、路径预算 `L`、时长上限 `T`、冷却 `C`、反应档位 `Tier` | 可随时整体清除 | 只能通过 `FollowCombatPath()` 替换 `waypoints`；退出只能走 `ResumeMissionPath()`；预算按锚点一次性记账，不随目标切换重置 |

**锚点 A 定义**：进入有位移的反应（T3 有界出击）瞬间的怪物位置，同时记录当前 `authoredNextWaypoint`（或网格路线的当前路径段）。之后所有"离开路线多远、走了多长、过了多久"都相对 A 与任务路线折线计算，**不相对当前位置**——这是防止被连续引诱逐步带离的关键。

### 1.2 五档响应层级（注意力切换被限制在档位内）

| 层级 | 名称 | 触发 | 是否位移 | 任务路线/游标 | 退出后 |
| --- | --- | --- | --- | --- | --- |
| **T0** | 戒备（感知但不行动） | 玩家出现/挑衅，但未通过可达性、高度、门、攻击包络等任一校验 | 否（仅朝向/动画提示可叠加，不占 `waypoints`） | 不动 | 继续走，无状态残留 |
| **T1** | 原地反应 | 目标已处于"攻击包络"：平面距离 ≤ 攻击距离 **且** 沿当前路径到目标距离 ≤ 攻击距离；或是紧贴下一步段的阻断物 | 否（只暂停 `CombatMovementPaused`） | 游标不动，不换路径 | 挥击完成/目标失效 → 立即续走，无冷却级影响 |
| **T2** | 路线内清除（阻断处理） | 卷帘门，或 footprint 与下一步段相交的路面拦截陷阱（P1） | 不离开路面（可沿路线走到相邻可达格） | 游标只随正常行进推进 | 卷帘门破坏/打开、陷阱清除 → 直接续走 |
| **T3** | 有界出击（Sally） | 玩家或走廊内陷阱满足全部门槛，且策略允许（P3/P4） | 是，沿校验过的战斗路径，受 R/L/T/C 约束 | 游标冻结，不推进；退出恢复原游标 | 任何退出条件触发 → `ResumeMissionPath()` + 冷却 C |
| **T4** | 强制中断 | 死亡、到达核心、过场演出、禁用/回收 | — | — | 死亡/到达不恢复；禁用时若存活则恢复路线 |

**提案参数（`// TODO(确认)`，需实测调手感）**

| 参数 | 建议默认 | 说明 |
| --- | --- | --- |
| 玩家发现 / 脱离半径 | 8 m / 12 m | 沿用现有迟滞，防边界抖动 |
| 高度容差 | 0.6 m | 沿用，防追高台玩家 |
| 路线走廊半径 R | 3.0 m | 怪物位置及战斗路径任一点到**本人任务路线折线**的平面距离上限 |
| 单次出击路径预算 L | 6.0 m | 从锚点 A 起沿战斗/网格路径累计的行走长度上限（含折返） |
| 单次出击时长 T | 3.0 s | 从离开路线起计时 |
| 出击冷却 C | 2.0 s | T3 结束后拒绝再次进入 T3；T1/T2 不受限 |
| 挑衅戒备时长 | 1.5 s | 只影响 T0 注意力与朝向，不产生位移 |

### 1.3 路线跟随约束（不变量）

1. **移动唯一出口**：位移只经 `MonsterPathFollower`；战斗只准 `FollowCombatPath()`，恢复只准 `ResumeMissionPath()`。
2. **走廊约束**：T3 的战斗路径每个路点、以及怪物实际位置，必须落在本人任务路线折线 ±R 之内（平面投影距离）；斜坡/多楼层以平面距离 + 高度容差 0.6 m 判定。
3. **预算约束**：`pathLen(A → 候选路径终点)` ≤ L，且 `sallyElapsed` ≤ T，且不在冷却 C 内。
4. **合法性约束**：战斗路径只能经过 `MonsterPathGrid` 的开放格，禁止 `IsOnAuthoredSlope` 节点；玩家目标要求"路径真正到达目标格"（`reachedTarget`）；陷阱允许从相邻可达格攻击，但其接触点与路径末端距离 ≤ 攻击距离。
5. **攻击门槛**：`平面距离 ≤ 1.5 m` 且 `剩余路径距离 + 末段到目标距离 ≤ 1.5 m`（沿用的"剩余路径"判据，暂命名为**攻击包络**）。
6. **任务结算隔离**：`followingCombatPath == true` 时，任何路点走完都不得触发 `HandleCurrentDestinationReached` / 到达核心 / 完成必经路点。
7. **单调进度**：`authoredNextWaypoint` 在战斗期间不变；恢复后从原游标继续，不允许回退到之前的路点，也不允许因战斗跳点。

---

## 二、判定规则

### 2.1 感知与仇恨判定（进入"可行动"的门槛）

玩家成为候选目标必须**全部通过**下列检查，任一失败只进入 **T0 戒备**，不累计仇恨、不进入战斗路径：

| # | 条件 | 规则 |
| --- | --- | --- |
| 1 | 目标有效 | `PlayerHealth.Instance` 非空、active、未死亡 |
| 2 | 感知距离 | 新目标平面距离 ≤ 8 m；已是当前目标时放宽到 12 m（迟滞，沿用） |
| 3 | 站位于可通行道路 | 玩家脚下世界坐标能映射到 `MonsterPathGrid` 的开放格 |
| 4 | 高度一致 | `|玩家脚底高度 − 该格表面高度|` ≤ 0.6 m（高台、屋顶、斜坡外沿一律不追） |
| 5 | 不隔门 | `FacilityShutter.Separates(怪物位置, 玩家位置)` 为 false |
| 6 | 路径可达 | 从当前位置在网格上寻路能真正到达玩家所在格（`reachedTarget == true`） |
| 7 | 预算允许 | 满足 T3 的走廊/路径/时长/冷却门槛（若只满足攻击包络，则降为 T1 原地反应） |

**挑衅（玩家主动挥击、射击或做出挑衅动作）**：视为一次注意力刺激——置 `tauntTimer = 1.5 s`、触发朝向/动画提示；**不能绕过上述任何门槛**。挑衅只有在玩家已落入攻击包络时才映射到 T1；否则停留在 T0 并继续行进。冷却 C 期间挑衅不触发 T3。

**感知节流**：目标重评沿用 0.25 s 的 `repathInterval`；但"目标失效/死亡/关门/超出脱离半径"这类硬失效每帧检查并立即退出（沿用现有 `targetInvalid` 分支）。

### 2.2 目标优先级（同帧只能有一个主目标）

```
P0 不可控状态（死亡 / 已到达 / 过场 / 未初始化 / 飞行 / 禁用） → 不选目标
P1 路线阻断：卷帘门，或 footprint 与下一步段相交的路面拦截陷阱
P2 攻击包络内的玩家（T1 原地反击；玩家威胁等级高于陷阱）
P3 位于路线走廊内且可达的陷阱（T2/T3；拆除后消除对后续路线的持续威胁）
P4 通过全部 T3 门槛的玩家（有界出击）
P5 无威胁 → 沿任务路线继续行进
```

规则细则：

- **粘性（防抖）**：当前目标只要仍有效、仍在释放半径内且未超预算，就优先保留，不因新目标出现而切换；仅在失效、预算耗尽或重评节拍到来时重新排序。切换目标**不重置**锚点 A、已用路径、计时与冷却。
- **同级排序**：按网格/战斗路径距离近者优先；完全相等时按 `TrapInstance` 稳定顺序（如实例 ID）打破平局，避免 0.25 s 节拍来回跳。
- **与现状的差异**：现有 `SelectTarget()` 是"玩家 > 陷阱"，本方案改为"阻断物 > 近战玩家 > 走廊内陷阱 > 可出击玩家"——理由：陷阱拆除是原地/走廊内行为、且巷战里放任路边陷阱会持续威胁后续波次；对玩家的追击是有预算且可随时放弃的行为，排在后面更符合"路线优先"。

### 2.3 各档位的精确判定条件

**T1 原地反应（不改变路线）**

- 玩家：在攻击包络内（条件 6.2）：`平面距离 ≤ 1.5 m` 且 `沿当前路径（任务或战斗路径，取所在模式）+ 末段到目标 ≤ 1.5 m`；并且通过 2.1 的 1–5 条。
- 阻断物：卷帘门紧贴行进前方（`FacilityShutter.LimitStep` 停止移动）；或路面拦截陷阱的 footprint 与 `MissionStep` 射线相交且交点距离 ≤ 当前步长（现有 `TryInterceptRoadBlocker` 判据）。
- 行为：原地转向 → 前摇（`attackWindup`）→ 命中/挥击 → 恢复；期间 `CombatMovementPaused = true`；前摇中若目标失效或离开包络则清空 `windupTarget`、不造成伤害，立即续走。全程不调用 `FollowCombatPath`，`waypoints` 与游标不变。

**T2 路线内清除**

- 卷帘门：`MissionMovementBlocked = true` 停步，按 `StrikeShutter` 节拍（1 s）攻击；门破坏/打开后解除阻塞，`waypointIndex` 保持原位继续。
- 路面拦截陷阱：只能打击"从当前路线位置可及"的那一个；攻击位置不离开路线所在开放格；拆除后继续沿原 `waypoints` 走。

**T3 有界出击（全部门槛同时满足才允许）**

1. 目标属于 P3（走廊内陷阱）或 P4（玩家）；
2. 目标通过 2.1 全部检查；对陷阱：`CanBeTargetedByEnemies`、非可行走地板陷阱类型、平面距离 ≤ 8 m、高度容差内、不隔门；
3. 从**锚点 A** 起算的战斗/网格路径长度 ≤ L，且该路径每个路点与本人任务路线折线的平面距离 ≤ R；
4. `sallyElapsed + Δt ≤ T`，且 `sallyCooldownRemaining == 0`；
5. 玩家目标还要求路径"真正到达"目标格（不允许走到隔墙相邻格就开打）。

**任意一条不满足 → 不进入或立即退出 T3**；不满足出击条件但满足攻击包络的，只做 T1。

### 2.4 短暂反应但不改变路线的条件（汇总）

| 刺激 | 允许的反应 | 明确禁止 | 恢复 |
| --- | --- | --- | --- |
| 玩家进入近战距离且路径可达（T1） | 原地转向 + 挥击（暂停移动） | `FollowCombatPath`、改 `waypoints`、改游标 | 挥击结束下一帧续走；目标提前离开则取消前摇 |
| 玩家挑衅但不在攻击包络 | 朝向/警示动画、`tauntTimer` | 任何位移、暂停超过一瞬、累计仇恨 | 1.5 s 后自动衰减，直接继续路线 |
| 卷帘门挡住路线 | 停步攻击门 | 绕过、另寻他路改目的地 | 门开后原位续走 |
| 路面拦截陷阱压住下一步段 | 原地/相邻格攻击陷阱 | 追到走廊外的其他陷阱 | 拆除后续走 |
| 玩家站在高台/门后/隔墙/不可达 | 仅 T0 戒备 | 寻路、靠近、远程 | 不进战斗层 |
| 目标在攻击前摇中位移出包络 | 清空 `windupTarget`，不结算伤害 | 追踪补刀、拖长前摇 | 前摇取消，续走 |

**判定"攻击包络"的用意**：单纯平面距离 ≤ 1.5 m 可能隔着 0.5 m 厚的墙、关闭的卷帘门或高台边缘；加上"剩余路径 ≤ 1.5 m"后，只有真正能走到目标身边才允许停步挥击，从机制上消灭"隔墙停步"这种隐性脱轨。

### 2.5 合法中断与恢复路线

| 情形 | 中断类型 | 允许动作 | 恢复条件 | 恢复方式 |
| --- | --- | --- | --- | --- |
| 近战目标进入包络 | T1 原地 | 原地攻击 | 攻击结束 / 目标失效 | 继续原 `waypoints`，游标不变，无冷却 |
| 卷帘门 / 路面拦截陷阱阻断 | T2 路线内 | 原地清除阻断物 | 门破坏/打开、陷阱失效 | 原游标续走 |
| 走廊内可达陷阱 | T3 有界出击 | 沿预算内路径接近并拆除 | 拆除 / 超 R/L/T / 目标失效 / 路径不再合法 | `ResumeMissionPath()` → 回到 `authoredNextWaypoint`（网格路线则从当前位置重寻路到终点）；冷却 C |
| 满足门槛的玩家 | T3 有界出击 | 有限追击 | 击杀 / 玩家 >12 m / 超 R/L/T / 玩家离开通行网格、关门、上高台 / 路径失效 | 同上；冷却 C 期间拒绝再次 T3，但仍可 T1 |
| 目标切换（玩家↔陷阱） | T3 内切换 | 新目标必须重新过门槛 | 不满足则退出；满足则沿用同一 A、预算、计时、冷却 | 同 T3 |
| 死亡 | T4 | 停止一切移动与选敌 | 不恢复 | 永久停 |
| 抵达核心 / 完成必经路点 | T4 | 停止选敌 | 不恢复 | 仅在任务模式结算 |
| 组件禁用 / 回收 | T4 | 清目标、清前摇 | `OnDisable` 时若存活 | `ResumeMissionPath()` + 清理 `CombatMovementPaused` |
| 过场演出 | T4 | 跳过正常 `Tick` | `EndCinematic()` | 游标与路线保持，演出结束继续 |
| 下一任务路点确实不可达（网格变化、被挤出路线格） | 唯一合法**重同步** | 沿 `authoredMissionRoute` 向后找第一个从当前位置可达的后续路点 | 寻路成功 | 游标**只增不减**；若都不达，保持存活、不结算到达、原地等待，不进入战斗路径 |

**恢复的硬性步骤**（`ResumeMissionPath` 后必须校验）：

1. `followingCombatPath = false`、`CombatMovementPaused = false`、`CombatSpeedMultiplier = 1`。
2. `RebuildPath()`；授权路线从 `authoredNextWaypoint` 恢复 `waypoints`，网格路线从当前位置重寻路。
3. 校验 `waypoints.Count > 0` 且首段可达；失败则进入"等待/重同步"状态，不得原地反复转向或误结算到达。
4. 启动冷却 `sallyCooldownRemaining = C`（仅 T3 退出时）。

---

## 三、边界情况

| # | 场景 | 期望行为 | 依据 |
| --- | --- | --- | --- |
| 1 | 玩家站在高台、屋顶、箱子上，平面距离 2 m | 不追、不原地挥击，仅 T0；继续行进 | 高度差 > 0.6 m 拒绝（2.1-4） |
| 2 | 玩家躲在关闭卷帘门/门后 | 不索敌、不穿门追击；门打开后的下一个 0.25 s 重评才可能进入 | `FacilityShutter.Separates` |
| 3 | 玩家隔沟、隔墙或站在未开放格 | 不追（`TryFindPath` 失败或 `!reachedTarget`） | 2.1-6、2.3-5 |
| 4 | 玩家在 8 m 外反复挑衅 | 只刷新 1.5 s 戒备与朝向，不改变 `waypoints`/游标/速度 | T0 不占路径；挑衅不绕过门槛 |
| 5 | 玩家边打边退（风筝），保持在 12 m 内 | 最远离路线 ≤ R、累计 ≤ L、≤ T；触发后立即 `ResumeMissionPath` 回锚，进入冷却；之后 C 秒内不再被拉走。单次偏离有上限，反复引诱不产生累计位移 | 预算相对 A 记账且不随目标切换重置 |
| 6 | 玩家绕到怪物身后打一下就跑 | 若在攻击包络内，只触发 T1 原地回身挥击；否则按 P4 是否满足 T3 预算决定，不能无限追背 | 2.2 优先级 + T1/T3 |
| 7 | T3 途中玩家跑进关闭的门 / 跳上高台 / 死亡 / 下线 | 目标立即失效 → 清前摇 → 回任务路线；游标不回退 | 2.1、2.5 |
| 8 | T3 途中另一个更近的陷阱或玩家出现 | 只有当前目标失效或重评节拍到达才换目标；切换不刷新 A/L/T/C；新目标不满足门槛则直接退出而不是"顺手再追一个" | 2.2 粘性、2.3-3 |
| 9 | 攻击前摇中目标离开攻击包络 | 清 `windupTarget`，命中时不结算伤害，不延长前摇；路线未被改写 | `GroundEnemyCombat` 现有前摇复核 + T1 规则 |
| 10 | 两个陷阱等距、或陷阱反复进出 8 m 边缘 | 保留当前目标；同级按路径距离与稳定实例顺序；8/12 m 式迟滞用于"保留中的目标" | 粘性 + 迟滞 |
| 11 | 路面拦截陷阱只擦到路线旁边，不在下一步段内 | 不升级为 P1；按 P3 走廊内陷阱规则处理（满足 R/L/T 才出击） | `TryInterceptRoadBlocker` 判据 |
| 12 | 多楼层/带斜坡的授权路线（如雷鸣工厂上下层路线） | 战斗路径禁止 `IsOnAuthoredSlope` 节点；T3 不能借斜坡跨层；恢复回到带正确高度的 `authoredNextWaypoint` | 代码已有斜坡拒绝；T3 走廊按平面折线 + 高度容差 |
| 13 | 同入口多怪使用横向偏移车道 | 走廊与恢复都按**本人** `authoredMissionRoute`（含本人车道偏移）；恢复后回到本人车道的下一路点，不并到相邻怪路线 | `AuthoredMonsterRoute.BuildRoute` 逐怪采样；`authoredMissionRoute` 为实例字段 |
| 14 | 玩家站在路中间用身体挡路（非攻击） | 不进入追击；能绕则沿网格继续，物理碰撞按角色控制器处理，不算路线偏离；近战范围外不因堵路而开打 | 目标门槛与攻击包络；碰撞不修改任务状态 |
| 15 | 据点/终点近在咫尺时被挑衅 | 仍在任务模式则按门槛判断；一旦 `HasArrived` 或处于任务到达结算，立即停止选敌，不会"到了核心又回头追人" | `Update` 的 `HasArrived` 早退；`HandleCurrentDestinationReached` 隔离 |
| 16 | 怪物被击杀在 T3 途中 | 立即停移动、清目标，不执行恢复，不结算到达 | T4 / 现有 `IsDead` 分支 |
| 17 | 组件禁用后重新启用 | 禁用时若存活恢复任务路线并清空状态；启用后从原游标继续，重新按 0.25 s 节拍评估 | `OnDisable` 现有恢复 + 状态清零 |
| 18 | 战斗路径寻路失败（无开放格、目标格关闭） | 不产生战斗路径，留在任务模式；若任务路线本身寻路失败，保持存活、`HasArrived=false`、不误判到达，等待网格变化 | `TryBuildCombatPath` 返回 false；`RebuildPath` 失败处理 |
| 19 | 攻击速度倍率变化（减速/加速陷阱、Buff） | 攻击冷却与前摇按 `AttackSpeedMultiplier` 缩放；建议 T3 时长 T 用**真实时间**计（不被减速无限拉长追击） | 现有 `attackSpeed` 缩放沿用；T 计时用 `Time.deltaTime` 不缩放 |
| 20 | 飞行怪/自爆机器人/赤斗篷/emp 履带车 | 不套用本方案：飞行怪 `IsFlying` 早退；后三者分别由 `SelfDestructBotEnemy`、`RedMantleStateMachine`、`EmpCrawlerCombat` 自管且有互斥判定 | `GroundEnemyCombat.Update` 早退；`EnemySpawnPoint` 互斥挂载 |
| 21 | 初始未初始化 / 出生保护期 | `!IsInitialized` 不选敌；可在出怪点增加 0.5 s 出生宽限（可选），防止贴脸出生瞬间进入 T1 | 现有 `follower.IsInitialized` 早退 |

---

## 四、落地映射（最小改动建议）

**隔离风险**：`GroundEnemyCombat` 目前同时服务蒙面突击兵、改造人、角兽、机械蜘蛛等，直接改默认逻辑会改变所有地面怪。建议二选一：

- **方案 A（推荐、改动小）**：给 `GroundEnemyCombat` 增加 `routeAnchoredPolicy`（布尔或枚举，默认关），`EnemySpawnPoint` 在给蒙面突击兵/普通地面小怪 `AddComponent` 后写入启用；或通过新增序列化字段由出怪点设置。未启用兵种完全走现有逻辑。
- **方案 B**：新增独立的 `RouteAnchoredCombat` 组件，与 `GroundEnemyCombat` 互斥挂载；`EnemySpawnPoint` 对 `MaskedAssaultTrooper` 只挂新组件。缺点是近战/受击/动画事件要重新接线（`MonsterWalkAnimator`、`RiftbackAnimation` 等均依赖 `GroundEnemyCombat` 的类型与事件）。

**需要新增的状态字段（`GroundEnemyCombat` 内，策略启用时生效）**

```csharp
// TODO(确认): 手感参数，待 Play Mode 实测
float routeCorridorRadius = 3f;   // R
float sallyPathBudget = 6f;        // L
float sallyMaxSeconds = 3f;        // T
float sallyCooldownSeconds = 2f;   // C
float tauntAlertSeconds = 1.5f;
Vector3 sallyAnchor;               // A
float sallyElapsed;
float sallyCooldownRemaining;
float tauntRemaining;
bool sallyActive;                  // 是否在 T3
```

**`MonsterPathFollower` 需暴露的只读查询**

- 当前是否战斗路径、`authoredNextWaypoint`、任务模式下的剩余路径/下一步段（已有 `MissionStep`、`RemainingPathDistance`）。
- 任务路线折线（授权路线返回 `authoredMissionRoute` 只读视图；网格路线可由当前 `waypoints` 或下一次寻路代表），供 T3 做"路点到路线折线的平面距离 ≤ R"与"预算从锚点 A 起算"的校验。
- 一个 `bool TryRejoinMissionRoute(...)` 或恢复后校验入口，避免 `RebuildPath()` 失败时静默原地。

**建议测试（PlayMode / EditMode 探针）**

1. 玩家在 8 m 外挑衅：怪物 `waypoints`、`waypointIndex`、`authoredNextWaypoint` 均不变。
2. 玩家在 8 m 内可达处持续站立 10 s：任一时刻怪物到任务路线平面距离 ≤ R，T 秒后已 `followingCombatPath == false`，且 C 秒内不再进入战斗路径。
3. 玩家沿路后退保持 10 m：当偏离达到 R/L/T 任一上限时退出并回到 `authoredNextWaypoint`，游标不回退、不跳过后续路点。
4. 玩家死亡/关门/跳上高台：下一次更新即退出战斗路径并恢复任务路线。
5. 攻击包络：目标在 1.5 m 内但剩余路径 > 1.5 m（隔墙/角落）时不停步、不挥击。
6. 路面拦截陷阱清除与卷帘门攻击保持现有行为，且不触发任务到达结算。
7. 斜坡/多楼层路线：T1/T3 路径不经过 `IsOnAuthoredSlope` 节点，恢复后仍从原高度路点续走。
8. 回归：改造人、角兽、机械蜘蛛等未启用策略的兵种行为完全不变。

---

## 附：核心判定伪代码（策略启用时）

```text
Update(dt):
  tick cooldowns (attack, sallyCooldown)
  if not initialized / flying / arrived / dead -> exit combat, return
  if sallyActive:
      sallyElapsed += dt
      if target invalid or target out of release range or !IsOnOpenGrid(target)
         or sallyElapsed > T or PathTo(target) exceeds L or leaves corridor R
         or !TargetStillValid(target):
            ExitSally()
  every repathInterval or hard invalid:
      candidates = []
      blocker = FindRoadBlockerOnNextMissionStep()        // P1
      if blocker: HandleRouteLocal(blocker)               // T2, no FollowCombatPath
      else if PlayerInAttackEnvelope(): HandleRouteLocal(player)  // T1, no FollowCombatPath
      else if corridorTrap reachable within budget: BeginOrRefreshSally(trap)   // P3
      else if player passes full sally gates: BeginOrRefreshSally(player)       // P4
      else if sallyActive: ExitSally()                     // back to mission route
      else: ContinueMissionRoute()
  if target and AttackEnvelope(target):
      pause movement, windup, verify on hit, resume
  else:
      CombatMovementPaused = false

BeginSally(target):
  if sallyCooldownRemaining > 0 -> deny
  if !sallyActive: sallyAnchor = position; sallyElapsed = 0
  path = gridPath(anchor -> target, all nodes open, no slope,
                  every node within R of own mission route polyline,
                  length <= L, target reached if player)
  if invalid -> ContinueMissionRoute()
  sallyActive = true; FollowCombatPath(path)   // mission cursor untouched

ExitSally():
  sallyActive = false; playerTarget = null; trapTarget = null
  sallyCooldownRemaining = C
  ResumeMissionPath() -> waypoints restored from authoredNextWaypoint (or rebuilt from position)
  verify waypoints non-empty & first leg reachable, else enter wait/resync state
```
