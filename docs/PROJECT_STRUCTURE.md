# 项目目录结构与文件归属（2026-12-31 重组）

本文件记录一次按职责/模块/用途进行的目录重组：调整后的目录概览、分类依据、完整移动清单，以及同步更新的引用。Unity 资源引用依赖 `.meta` 中的 GUID，本次移动均成对移动 `.cs` 与 `.meta`，因此场景、预制体、材质对脚本与资源的引用保持不变。

## 一、调整后的目录概览

```text
ProjectAlphaOperationStriker/
├─ AGENTS.md / README.md            项目约定与说明
├─ Open-UnityWorkspace.ps1          本地打开工程脚本
├─ archive/logs/                    历史构建/导入日志（本次由根目录 *.log 归档，Git 忽略）
├─ MapForgeSync/                    MapForge 实时同步运行时状态（Git 忽略）
├─ Tests~/                          不参与 Unity 导入的持久测试源码
├─ Packages/  ProjectSettings/  UserSettings/
├─ docs/
│  ├─ PROJECT_MEMORY.md             项目记忆入口（开发记录，倒序追加）
│  ├─ PROJECT_STRUCTURE.md          本文件：目录结构与归属说明
│  ├─ 代码规范.txt
│  ├─ design/                       玩法、数值、陷阱与角色设计
│  ├─ systems/                      系统实现说明、评审与性能分析
│  ├─ cinematics/                   即时演算「雷霆之后」资料
│  ├─ level/                        关卡改造方案与进度记录
│  ├─ plans/                        专项实施计划
│  └─ ThirdParty/                   第三方文档归档
└─ Assets/
   ├─ Editor/                       全部为编辑器程序集（无独立 asmdef）
   │  ├─ MapForge/                   MapForge 导入/同步/场景组织 + MapSources/ 地图源 JSON
   │  ├─ Facility/                   雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring.*）
   │  ├─ Cinematics/                 「雷霆之后」舞台、同步与预览工具
   │  ├─ TF04Boss/                   首领 TF-04 入场、攻击与测试关工具
   │  ├─ Enemies/                    敌人/无人机 Authoring 与预览
   │  ├─ Traps/                      陷阱 Authoring、预览、烘焙与修复
   │  ├─ Level/                      布防网格、出怪口、梯子、投影枪等关卡工具
   │  ├─ UI/                         大厅、陷阱菜单、升级目录、武器头像
   │  ├─ Player/                     玩家武器伤害配置
   │  ├─ Tools/                      诊断探针与辅助页
   │  └─ Tests/                      编辑期测试/验证/验收类与 Run*.ps1
   ├─ Scripts/
   │  ├─ FPS/
   │  │  ├─ Player/  Weapons/  Drone/  UI/  Audio/
   │  │  └─ MapSceneCatalog.cs       地图目录（保留在入口层）
   │  └─ TowerDefense/
   │     ├─ Core/                    对局流程、经济、波次、存档、伤害分类、状态效果
   │     ├─ Enemies/                 敌人 AI、寻路、生成与表现
   │     ├─ Traps/                   陷阱行为、弹道、部署、升级与表现
   │     ├─ Facility/                设施灯光、断电、闸门、泵房等运行时逻辑
   │     ├─ UI/                      HUD、陷阱菜单、升级界面
   │     ├─ BossTF04/                首领 TF-04 入场演出与攻击
   │     ├─ AfterThunder/            即时演算运行时
   │     └─ Tests/                   运行时侧探针
   ├─ Scenes/                        DOUBLE_LAYER_FACILITY.unity、TF04_BOSS_TEST.unity、Dev/AfterThunderStage.unity
   ├─ Shaders/                       BarrierGeneratorFloor.shader 等
   ├─ Materials/                     RoadsidePlatformMaterial.mat 等
   ├─ Models/  Prefabs/  Resources/  Textures/  Animations/  UI/  Settings/  TrapDefinitions/
   ├─ MapForgeMaterials/  MapForgeSync/  KINEMATION/  TextMesh Pro/  TutorialInfo/
   └─ DefaultNetworkPrefabs.asset、InputSystem_Actions.inputactions、Readme.asset
```

## 二、分类依据

| 范围 | 依据 |
| --- | --- |
| `Assets/Editor/*` | 按工具服务的业务对象分目录（MapForge / Facility / Cinematics / TF04Boss / Enemies / Traps / Level / UI / Player / Tools）；以 `Tests`/`Validation`/`Acceptance` 结尾的测试验证类与 `Run*.ps1` 统一进 `Tests/`。Editor 目录整体属于编辑器程序集，移动不改变编译归属。 |
| `Assets/Scripts/TowerDefense/*` | 按运行时职责分目录：Core（流程/经济/波次/存档/伤害/状态）、Enemies、Traps、Facility、UI、BossTF04、AfterThunder；`Tests/` 保持原样。 |
| `Assets/Scripts/FPS/*` | 按玩家、武器、无人机、UI、音频分目录；`MapSceneCatalog.cs` 是选图入口，留在 FPS 根。 |
| `docs/*.md` | 按文档用途：design（设计/策划）、systems（实现/评审/性能）、cinematics（即时演算）、level（关卡方案）、plans（专项计划）；`PROJECT_MEMORY.md` 与 `代码规范.txt` 是入口与规范，留在 docs 根；原根目录 `Plans/` 并入 `docs/plans/`。 |
| 散落资源 | `Assets/Editor/BarrierGeneratorFloor.shader` 是着色器 → `Assets/Shaders/`；`Assets/Editor/AfterThunderStage.unity` 是编辑期预览场景 → `Assets/Scenes/Dev/`；`Assets/RoadsidePlatformMaterial.mat` 是材质 → `Assets/Materials/`。 |
| 根目录日志 | 根目录 20 个历史 `*.log` 构建/导入日志归档到 `archive/logs/`（仍被 Git 忽略）。 |
| 刻意未动 | `Assets/Resources`、`Assets/Prefabs`、`Assets/Models`、`Assets/Textures`、`Assets/TrapDefinitions`、`Assets/KINEMATION`、`Assets/TextMesh Pro`：被 `Resources.Load`、平台/工具约定或第三方包路径引用；`ProjectSettings`、`Packages` 属 Unity 工程配置；`Tests~` 是隔离测试目录；`MapForgeSync/` 为外部 MapForge 约定的运行时状态目录。 |

## 三、文件移动清单

说明：每条目均同时移动了对应的 `.meta`（保持 GUID 不变）；共移动 398 个资源/文档文件，连同 359 个 `.meta` 共 757 项（另有 23 个新建目录的 `.meta` 按 Unity 格式生成）。

### 文档 · design（12 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `docs/BombHound.md` | `docs/design/BombHound.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/DischargeSlowTrapDesign.md` | `docs/design/DischargeSlowTrapDesign.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/ENEMY_DAMAGE_RESISTANCE_PROPOSAL.md` | `docs/design/ENEMY_DAMAGE_RESISTANCE_PROPOSAL.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/GAMEPLAY_OVERVIEW.md` | `docs/design/GAMEPLAY_OVERVIEW.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/GameplayImprovementProposals.md` | `docs/design/GameplayImprovementProposals.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/TrapPlacementProjectionGunPlan.md` | `docs/design/TrapPlacementProjectionGunPlan.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/XM777_RG777_BALANCE.md` | `docs/design/XM777_RG777_BALANCE.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/天花板陷阱系统计划.md` | `docs/design/天花板陷阱系统计划.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/自修复磁暴塔同类陷阱设计与接入方案.md` | `docs/design/自修复磁暴塔同类陷阱设计与接入方案.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/裂颌猎犬设定.md` | `docs/design/裂颌猎犬设定.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/陷阱升级系统-第1步基线.md` | `docs/design/陷阱升级系统-第1步基线.md` | 玩法/数值/关卡设计文档与策划案 |
| `docs/陷阱升级系统设计.md` | `docs/design/陷阱升级系统设计.md` | 玩法/数值/关卡设计文档与策划案 |

### 文档 · systems（11 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `docs/DroneControlIntegrationGuide.md` | `docs/systems/DroneControlIntegrationGuide.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/DroneControlSessionTests_检查与修复方案.md` | `docs/systems/DroneControlSessionTests_检查与修复方案.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/ENEMY_OBJECT_POOL.md` | `docs/systems/ENEMY_OBJECT_POOL.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/EnemyPathfinding.md` | `docs/systems/EnemyPathfinding.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/EnemyPoolReview.md` | `docs/systems/EnemyPoolReview.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/FactoryFrontWindows.md` | `docs/systems/FactoryFrontWindows.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/HURRICANE_DRONE_HANDOFF.md` | `docs/systems/HURRICANE_DRONE_HANDOFF.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/MASKED_ASSAULT_TROOPER_AI_ROUTE_CONTROL.md` | `docs/systems/MASKED_ASSAULT_TROOPER_AI_ROUTE_CONTROL.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/PERFORMANCE_ANALYSIS.md` | `docs/systems/PERFORMANCE_ANALYSIS.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/PathfindingOptimizationReview.md` | `docs/systems/PathfindingOptimizationReview.md` | 已落地系统的实现说明、评审与性能分析 |
| `docs/游戏对象池实现.md` | `docs/systems/游戏对象池实现.md` | 已落地系统的实现说明、评审与性能分析 |

### 文档 · cinematics（6 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `docs/即时演算制作手册.md` | `docs/cinematics/即时演算制作手册.md` | 即时演算「雷霆之后」的制作手册、分镜与接入记录 |
| `docs/即时演算验收.md` | `docs/cinematics/即时演算验收.md` | 即时演算「雷霆之后」的制作手册、分镜与接入记录 |
| `docs/雷霆之后-第14步问题修复方案.md` | `docs/cinematics/雷霆之后-第14步问题修复方案.md` | 即时演算「雷霆之后」的制作手册、分镜与接入记录 |
| `docs/雷霆之后_分镜.json` | `docs/cinematics/雷霆之后_分镜.json` | 即时演算「雷霆之后」的制作手册、分镜与接入记录 |
| `docs/雷霆之后_即时演算动画提示词.md` | `docs/cinematics/雷霆之后_即时演算动画提示词.md` | 即时演算「雷霆之后」的制作手册、分镜与接入记录 |
| `docs/雷霆之后_雷鸣工厂接入与场景同步方案.md` | `docs/cinematics/雷霆之后_雷鸣工厂接入与场景同步方案.md` | 即时演算「雷霆之后」的制作手册、分镜与接入记录 |

### 文档 · level（7 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `docs/DOUBLE_LAYER_FACILITY_EXPANSION_PLAN.md` | `docs/level/DOUBLE_LAYER_FACILITY_EXPANSION_PLAN.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |
| `docs/DOUBLE_LAYER_FACILITY_RAMP_PLAN.md` | `docs/level/DOUBLE_LAYER_FACILITY_RAMP_PLAN.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |
| `docs/TF04_BOSS_ENTRANCE_REVISION.md` | `docs/level/TF04_BOSS_ENTRANCE_REVISION.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |
| `docs/TF04_BOSS_ENTRANCE_STORYBOARD.md` | `docs/level/TF04_BOSS_ENTRANCE_STORYBOARD.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |
| `docs/关卡怪物数量优化.md` | `docs/level/关卡怪物数量优化.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |
| `docs/雷鸣工厂五路同线T字路口方案.md` | `docs/level/雷鸣工厂五路同线T字路口方案.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |
| `docs/雷鸣工厂正面双隧道实施方案.md` | `docs/level/雷鸣工厂正面双隧道实施方案.md` | 雷鸣工厂/雷鸣工厂首领区的关卡改造方案与进度记录 |

### 文档 · plans（4 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Plans/EconomySystemPlan.md` | `docs/plans/EconomySystemPlan.md` | 专项实施计划（原根目录 Plans 归并到 docs/plans） |
| `Plans/WallTrapPlacementPlan.md` | `docs/plans/WallTrapPlacementPlan.md` | 专项实施计划（原根目录 Plans 归并到 docs/plans） |
| `docs/DRONE_INTEGRATION_PLAN.md` | `docs/plans/DRONE_INTEGRATION_PLAN.md` | 无人机接入计划归入专项计划（补移） |
| `docs/RESOURCE_CLEANUP_PLAN.md` | `docs/plans/RESOURCE_CLEANUP_PLAN.md` | 专项实施计划 |

### Assets/Editor（编辑器工具）（156 个文件）

#### editor/Cinematics（9）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/AfterThunderAuthoring.cs` | `Assets/Editor/Cinematics/AfterThunderAuthoring.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderBaseline.cs` | `Assets/Editor/Cinematics/AfterThunderBaseline.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderPreview.cs` | `Assets/Editor/Cinematics/AfterThunderPreview.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderSetAuthoring.Transactions.cs` | `Assets/Editor/Cinematics/AfterThunderSetAuthoring.Transactions.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderSetAuthoring.Window.cs` | `Assets/Editor/Cinematics/AfterThunderSetAuthoring.Window.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderSetAuthoring.cs` | `Assets/Editor/Cinematics/AfterThunderSetAuthoring.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderStage.cs` | `Assets/Editor/Cinematics/AfterThunderStage.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/AfterThunderStep02.cs` | `Assets/Editor/Cinematics/AfterThunderStep02.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |
| `Assets/Editor/CinematicPreviewWindow.cs` | `Assets/Editor/Cinematics/CinematicPreviewWindow.cs` | 「雷霆之后」即时演算编辑工具、舞台与预览 |

#### editor/Enemies（21）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/BombHoundAuthoring.cs` | `Assets/Editor/Enemies/BombHoundAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/CinderCyborgAuthoring.cs` | `Assets/Editor/Enemies/CinderCyborgAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/CinderCyborgMotionBaker.cs` | `Assets/Editor/Enemies/CinderCyborgMotionBaker.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/CrackjawHoundAuthoring.cs` | `Assets/Editor/Enemies/CrackjawHoundAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/EmpCrawlerAuthoring.cs` | `Assets/Editor/Enemies/EmpCrawlerAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/FastRunnerAuthoring.cs` | `Assets/Editor/Enemies/FastRunnerAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/FieldEngineerAuthoring.cs` | `Assets/Editor/Enemies/FieldEngineerAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/HurricaneDroneAuthoring.cs` | `Assets/Editor/Enemies/HurricaneDroneAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/HurricaneDroneGunEffectsAuthoring.cs` | `Assets/Editor/Enemies/HurricaneDroneGunEffectsAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/HurricaneDronePreview.cs` | `Assets/Editor/Enemies/HurricaneDronePreview.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/HurricaneDroneSpawnAuthoring.cs` | `Assets/Editor/Enemies/HurricaneDroneSpawnAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/MaskedSoldierAuthoring.cs` | `Assets/Editor/Enemies/MaskedSoldierAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/MaskedSoldierSceneWiring.cs` | `Assets/Editor/Enemies/MaskedSoldierSceneWiring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/MechanicalSpiderAuthoring.cs` | `Assets/Editor/Enemies/MechanicalSpiderAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/QuadcopterDroneAuthoring.cs` | `Assets/Editor/Enemies/QuadcopterDroneAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/RedMantleAuthoring.cs` | `Assets/Editor/Enemies/RedMantleAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/RiftbackAuthoring.cs` | `Assets/Editor/Enemies/RiftbackAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/SelfDestructBotAuthoring.cs` | `Assets/Editor/Enemies/SelfDestructBotAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/ShortSpearDroneAuthoring.cs` | `Assets/Editor/Enemies/ShortSpearDroneAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/TyphoonDroneAuthoring.cs` | `Assets/Editor/Enemies/TyphoonDroneAuthoring.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |
| `Assets/Editor/TyphoonDronePreview.cs` | `Assets/Editor/Enemies/TyphoonDronePreview.cs` | 敌人/无人机编辑期 Authoring、预览与挂载工具 |

#### editor/Facility（18）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/DoubleLayerFacilityAuthoring.AfterThunder.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.AfterThunder.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.Cargo.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Cargo.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.Exterior.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Exterior.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.FrontBridge.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.FrontBridge.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.FrontDefense.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.FrontDefense.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.FrontTunnels.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.FrontTunnels.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.FrontWindows.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.FrontWindows.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.Gameplay.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Gameplay.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.Grapple.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Grapple.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.GroundRoads.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.GroundRoads.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.Peripheral.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Peripheral.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.RoadsideWalls.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.RoadsideWalls.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.ShutterParts.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.ShutterParts.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.Shutters.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.Shutters.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.SideLanes.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.SideLanes.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/DoubleLayerFacilityAuthoring.cs` | `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/FacilityDevelopmentMenu.cs` | `Assets/Editor/Facility/FacilityDevelopmentMenu.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |
| `Assets/Editor/RedesignMapWithCeilingArches.cs` | `Assets/Editor/Facility/RedesignMapWithCeilingArches.cs` | 雷鸣工厂场景生成器（DoubleLayerFacilityAuthoring 系列）与设施维护菜单 |

#### editor/Level（11）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/CeilingTrapGridAuthoring.cs` | `Assets/Editor/Level/CeilingTrapGridAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/ColorPillarPortalAuthoring.cs` | `Assets/Editor/Level/ColorPillarPortalAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/EnemySpawnPointEditor.cs` | `Assets/Editor/Level/EnemySpawnPointEditor.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/FlyingSpawnPointAuthoring.cs` | `Assets/Editor/Level/FlyingSpawnPointAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/GenerateLadderPrefab.cs` | `Assets/Editor/Level/GenerateLadderPrefab.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/MonsterPathGridEditor.cs` | `Assets/Editor/Level/MonsterPathGridEditor.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/TrapGridAuthoring.cs` | `Assets/Editor/Level/TrapGridAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/TrapPlacementGridEditor.cs` | `Assets/Editor/Level/TrapPlacementGridEditor.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/TrapPlacementProjectionGunAuthoring.cs` | `Assets/Editor/Level/TrapPlacementProjectionGunAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/WallLadderAuthoring.cs` | `Assets/Editor/Level/WallLadderAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |
| `Assets/Editor/WallTrapGridAuthoring.cs` | `Assets/Editor/Level/WallTrapGridAuthoring.cs` | 关卡网格、出怪口、梯子与布防投影枪的关卡编辑工具 |

#### editor/MapForge（7）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/MapForgeLiveSync.Facility.cs` | `Assets/Editor/MapForge/MapForgeLiveSync.Facility.cs` | MapForge 地图导入、实时同步与场景组织工具 |
| `Assets/Editor/MapForgeLiveSync.cs` | `Assets/Editor/MapForge/MapForgeLiveSync.cs` | MapForge 地图导入、实时同步与场景组织工具 |
| `Assets/Editor/MapForgeSceneOrganization.cs` | `Assets/Editor/MapForge/MapForgeSceneOrganization.cs` | MapForge 地图导入、实时同步与场景组织工具 |
| `Assets/Editor/MapForgeWorldImporter.Authored.cs` | `Assets/Editor/MapForge/MapForgeWorldImporter.Authored.cs` | MapForge 地图导入、实时同步与场景组织工具 |
| `Assets/Editor/MapForgeWorldImporter.cs` | `Assets/Editor/MapForge/MapForgeWorldImporter.cs` | MapForge 地图导入、实时同步与场景组织工具 |
| `Assets/Editor/MapSources/after-thunder-bindings.json` | `Assets/Editor/MapForge/MapSources/after-thunder-bindings.json` | MapForge 地图源 JSON，随 MapForge 工具归入同一目录 |
| `Assets/Editor/MapSources/double-layer-facility.json` | `Assets/Editor/MapForge/MapSources/double-layer-facility.json` | MapForge 地图源 JSON，随 MapForge 工具归入同一目录 |

#### editor/Player（1）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/WeaponDamageAuthoring.cs` | `Assets/Editor/Player/WeaponDamageAuthoring.cs` | 玩家武器伤害配置工具 |

#### editor/TF04Boss（10）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/TF04AirMissileAuthoring.cs` | `Assets/Editor/TF04Boss/TF04AirMissileAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04BossTestLevelAuthoring.cs` | `Assets/Editor/TF04Boss/TF04BossTestLevelAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04CannonEffectsAuthoring.cs` | `Assets/Editor/TF04Boss/TF04CannonEffectsAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04EntranceAuthoring.cs` | `Assets/Editor/TF04Boss/TF04EntranceAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04FoundryBossAuthoring.cs` | `Assets/Editor/TF04Boss/TF04FoundryBossAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04GrenadeEffectsAuthoring.cs` | `Assets/Editor/TF04Boss/TF04GrenadeEffectsAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04GroundMissileAuthoring.cs` | `Assets/Editor/TF04Boss/TF04GroundMissileAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04LanceEffectsAuthoring.cs` | `Assets/Editor/TF04Boss/TF04LanceEffectsAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04MortarEffectsAuthoring.cs` | `Assets/Editor/TF04Boss/TF04MortarEffectsAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |
| `Assets/Editor/TF04SmokeGrenadeEffectsAuthoring.cs` | `Assets/Editor/TF04Boss/TF04SmokeGrenadeEffectsAuthoring.cs` | 雷鸣工厂首领 TF-04 的入场、攻击与测试关编辑工具 |

#### editor/Tests（42）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/CeilingTrapPlacementTests.cs` | `Assets/Editor/Tests/CeilingTrapPlacementTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/CeilingTrapSystemValidation.cs` | `Assets/Editor/Tests/CeilingTrapSystemValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/EconomySystemTests.cs` | `Assets/Editor/Tests/EconomySystemTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/EnemyDamageResistanceDataTests.cs` | `Assets/Editor/Tests/EnemyDamageResistanceDataTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/EnemyDamageSettlementTests.cs` | `Assets/Editor/Tests/EnemyDamageSettlementTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FireStatusEffectTests.cs` | `Assets/Editor/Tests/FireStatusEffectTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FlamethrowerAttackVolumeValidation.cs` | `Assets/Editor/Tests/FlamethrowerAttackVolumeValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FlamethrowerFeedbackValidation.cs` | `Assets/Editor/Tests/FlamethrowerFeedbackValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FlamethrowerGrayboxValidation.cs` | `Assets/Editor/Tests/FlamethrowerGrayboxValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FlamethrowerPlacementValidation.cs` | `Assets/Editor/Tests/FlamethrowerPlacementValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FlamethrowerTimingValidation.cs` | `Assets/Editor/Tests/FlamethrowerTimingValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/FlyingSpawnPointTests.cs` | `Assets/Editor/Tests/FlyingSpawnPointTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/GroundEnemyCombatTests.cs` | `Assets/Editor/Tests/GroundEnemyCombatTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/GroundSpikeStage5Acceptance.cs` | `Assets/Editor/Tests/GroundSpikeStage5Acceptance.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/GroundSpikeTrapValidation.cs` | `Assets/Editor/Tests/GroundSpikeTrapValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/MissileExhaustFxTests.cs` | `Assets/Editor/Tests/MissileExhaustFxTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/MissileLauncherTurretTests.cs` | `Assets/Editor/Tests/MissileLauncherTurretTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/MonsterAttackPoseTests.cs` | `Assets/Editor/Tests/MonsterAttackPoseTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/MonsterWalkAnimatorTests.cs` | `Assets/Editor/Tests/MonsterWalkAnimatorTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/PlayerHealthTests.cs` | `Assets/Editor/Tests/PlayerHealthTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/PlayerSprintAimBridgeTests.cs` | `Assets/Editor/Tests/PlayerSprintAimBridgeTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RepairStationSentryGameplayTests.cs` | `Assets/Editor/Tests/RepairStationSentryGameplayTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunCeilingTrapPlacementTests.ps1` | `Assets/Editor/Tests/RunCeilingTrapPlacementTests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunEnemyDamageResistanceTests.ps1` | `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunGameStartMenuPlayModeTests.ps1` | `Assets/Editor/Tests/RunGameStartMenuPlayModeTests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunProjectionGunStage7Tests.ps1` | `Assets/Editor/Tests/RunProjectionGunStage7Tests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunProjectionGunStage8Tests.ps1` | `Assets/Editor/Tests/RunProjectionGunStage8Tests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunSentryMachineGunTests.ps1` | `Assets/Editor/Tests/RunSentryMachineGunTests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunTrapUpgradeRulesTests.ps1` | `Assets/Editor/Tests/RunTrapUpgradeRulesTests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/RunXM777TrapTests.ps1` | `Assets/Editor/Tests/RunXM777TrapTests.ps1` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/SentryMachineGunStage5Validation.cs` | `Assets/Editor/Tests/SentryMachineGunStage5Validation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/SentryMachineGunTests.cs` | `Assets/Editor/Tests/SentryMachineGunTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/TrapDamageClassificationTests.cs` | `Assets/Editor/Tests/TrapDamageClassificationTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/TrapPlacementProjectionGunContractValidation.cs` | `Assets/Editor/Tests/TrapPlacementProjectionGunContractValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/TrapPlacementProjectionGunModelValidation.cs` | `Assets/Editor/Tests/TrapPlacementProjectionGunModelValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/TrapPlacementProjectionGunPrefabValidation.cs` | `Assets/Editor/Tests/TrapPlacementProjectionGunPrefabValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/TrapPlacementProjectionGunStage78Validation.cs` | `Assets/Editor/Tests/TrapPlacementProjectionGunStage78Validation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/TrapPurchaseTests.cs` | `Assets/Editor/Tests/TrapPurchaseTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/WallTrapGridValidation.cs` | `Assets/Editor/Tests/WallTrapGridValidation.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/WallTrapPlacementTests.cs` | `Assets/Editor/Tests/WallTrapPlacementTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/WeaponDamageCategoryTests.cs` | `Assets/Editor/Tests/WeaponDamageCategoryTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |
| `Assets/Editor/WeaponDamageProfileTests.cs` | `Assets/Editor/Tests/WeaponDamageProfileTests.cs` | 编辑期测试、验证、验收类与测试运行脚本（仍留在 Editor 程序集，保证 Run*.ps1 可用） |

#### editor/Tools（2）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/GridInspectorPage.cs` | `Assets/Editor/Tools/GridInspectorPage.cs` | 一次性诊断探针与编辑器辅助页 |
| `Assets/Editor/PlayDirtyProbe.cs` | `Assets/Editor/Tools/PlayDirtyProbe.cs` | 一次性诊断探针与编辑器辅助页 |

#### editor/Traps（30）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/ArcGeneratorAuthoring.cs` | `Assets/Editor/Traps/ArcGeneratorAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/BarrierGeneratorAuthoring.cs` | `Assets/Editor/Traps/BarrierGeneratorAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/BarrierGeneratorPreview.cs` | `Assets/Editor/Traps/BarrierGeneratorPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/Betty7BurstAuthoring.cs` | `Assets/Editor/Traps/Betty7BurstAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/Betty7TrapAuthoring.cs` | `Assets/Editor/Traps/Betty7TrapAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/DischargeSlowTrapAuthoring.cs` | `Assets/Editor/Traps/DischargeSlowTrapAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/FlamethrowerFlameJetAuthoring.cs` | `Assets/Editor/Traps/FlamethrowerFlameJetAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/FlamethrowerModelAuthoring.cs` | `Assets/Editor/Traps/FlamethrowerModelAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/FlamethrowerPlacementPreview.cs` | `Assets/Editor/Traps/FlamethrowerPlacementPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/FlamethrowerTrapAuthoring.cs` | `Assets/Editor/Traps/FlamethrowerTrapAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/GroundSpikeTrapAuthoring.cs` | `Assets/Editor/Traps/GroundSpikeTrapAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/MagneticSelfRepairArtAuthoring.cs` | `Assets/Editor/Traps/MagneticSelfRepairArtAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/MissileExhaustPreview.cs` | `Assets/Editor/Traps/MissileExhaustPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/MissileLauncherTurretAuthoring.cs` | `Assets/Editor/Traps/MissileLauncherTurretAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/MissileLauncherTurretPreview.cs` | `Assets/Editor/Traps/MissileLauncherTurretPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/PhalanxFireFxPreview.cs` | `Assets/Editor/Traps/PhalanxFireFxPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/PhalanxPreview.cs` | `Assets/Editor/Traps/PhalanxPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/PhalanxTrapAuthoring.cs` | `Assets/Editor/Traps/PhalanxTrapAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/RG777BranchAuthoring.cs` | `Assets/Editor/Traps/RG777BranchAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/RG777MaterialAuthoring.cs` | `Assets/Editor/Traps/RG777MaterialAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/RG777TrapPreview.cs` | `Assets/Editor/Traps/RG777TrapPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/RepairContactSurfaceBaker.cs` | `Assets/Editor/Traps/RepairContactSurfaceBaker.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/RepairStationAuthoring.cs` | `Assets/Editor/Traps/RepairStationAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/SentryMachineGunAuthoring.cs` | `Assets/Editor/Traps/SentryMachineGunAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/SentryMachineGunPreview.cs` | `Assets/Editor/Traps/SentryMachineGunPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/SentryTrapPrefabRepair.cs` | `Assets/Editor/Traps/SentryTrapPrefabRepair.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/ThroatLampAuthoring.cs` | `Assets/Editor/Traps/ThroatLampAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/XM777TrapAuthoring.cs` | `Assets/Editor/Traps/XM777TrapAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/XM777TrapPreview.cs` | `Assets/Editor/Traps/XM777TrapPreview.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |
| `Assets/Editor/XM777VfxAuthoring.cs` | `Assets/Editor/Traps/XM777VfxAuthoring.cs` | 陷阱编辑期 Authoring、预览、烘焙与修复工具 |

#### editor/UI（5）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/GameStartMenuAuthoring.cs` | `Assets/Editor/UI/GameStartMenuAuthoring.cs` | 大厅、陷阱菜单、升级目录与武器头像的 UI 编辑工具 |
| `Assets/Editor/TrapSelectionMenuAuthoring.cs` | `Assets/Editor/UI/TrapSelectionMenuAuthoring.cs` | 大厅、陷阱菜单、升级目录与武器头像的 UI 编辑工具 |
| `Assets/Editor/TrapUpgradeCatalogAuthoring.cs` | `Assets/Editor/UI/TrapUpgradeCatalogAuthoring.cs` | 大厅、陷阱菜单、升级目录与武器头像的 UI 编辑工具 |
| `Assets/Editor/TrapUpgradeMenuAuthoring.cs` | `Assets/Editor/UI/TrapUpgradeMenuAuthoring.cs` | 大厅、陷阱菜单、升级目录与武器头像的 UI 编辑工具 |
| `Assets/Editor/WeaponPortraitAuthoring.cs` | `Assets/Editor/UI/WeaponPortraitAuthoring.cs` | 大厅、陷阱菜单、升级目录与武器头像的 UI 编辑工具 |

### Assets/Scripts/TowerDefense（塔防运行时）（163 个文件）

#### td/AfterThunder（1）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/AfterThunderView.cs` | `Assets/Scripts/TowerDefense/AfterThunder/AfterThunderView.cs` | 雷霆之后即时演算运行时（并入已有 AfterThunder 目录） |

#### td/BossTF04（26）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/BossEntranceCinematicState.cs` | `Assets/Scripts/TowerDefense/BossTF04/BossEntranceCinematicState.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04AirMissile.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04AirMissile.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04AirMissileEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04AirMissileEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04BossEntranceCinematic.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04BossEntranceCinematic.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04BrassSound.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04BrassSound.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04CannonEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04CannonEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04CannonFlash.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04CannonFlash.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04EntranceEffect.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04EntranceEffect.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04EntranceWake.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04EntranceWake.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04FoundryBossMovement.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04FoundryBossMovement.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GrenadeExplosion.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GrenadeExplosion.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GrenadeLauncherEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GrenadeLauncherEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GrenadeRound.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GrenadeRound.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GrenadeShot.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GrenadeShot.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GroundMissile.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GroundMissile.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GroundMissileBurst.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GroundMissileBurst.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04GroundMissileEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04GroundMissileEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04LanceBurst.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04LanceBurst.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04LanceEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04LanceEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04LanceShell.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04LanceShell.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04MortarEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04MortarEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04MortarExplosion.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04MortarExplosion.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04MortarMuzzleFlash.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04MortarMuzzleFlash.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04MortarShot.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04MortarShot.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04SmokeGrenadeEffects.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04SmokeGrenadeEffects.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |
| `Assets/Scripts/TowerDefense/TF04SmokeGrenadeFlight.cs` | `Assets/Scripts/TowerDefense/BossTF04/TF04SmokeGrenadeFlight.cs` | 雷鸣工厂首领 TF-04 入场演出与攻击实现 |

#### td/Core（13）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/DamageType.cs` | `Assets/Scripts/TowerDefense/Core/DamageType.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/EconomyManager.cs` | `Assets/Scripts/TowerDefense/Core/EconomyManager.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/EconomyUIState.cs` | `Assets/Scripts/TowerDefense/Core/EconomyUIState.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/EnemyCore.cs` | `Assets/Scripts/TowerDefense/Core/EnemyCore.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/FireStatusEffect.cs` | `Assets/Scripts/TowerDefense/Core/FireStatusEffect.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/FireStatusEffectVisual.cs` | `Assets/Scripts/TowerDefense/Core/FireStatusEffectVisual.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/GameFlowManager.cs` | `Assets/Scripts/TowerDefense/Core/GameFlowManager.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/GameSaveSystem.cs` | `Assets/Scripts/TowerDefense/Core/GameSaveSystem.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/TrapDamageType.cs` | `Assets/Scripts/TowerDefense/Core/TrapDamageType.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/TrapPurchaseService.cs` | `Assets/Scripts/TowerDefense/Core/TrapPurchaseService.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/TrapSaleService.cs` | `Assets/Scripts/TowerDefense/Core/TrapSaleService.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/WaveManager.cs` | `Assets/Scripts/TowerDefense/Core/WaveManager.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |
| `Assets/Scripts/TowerDefense/WaveRewardService.cs` | `Assets/Scripts/TowerDefense/Core/WaveRewardService.cs` | 对局流程、经济、波次、存档、伤害分类与状态效果等核心系统 |

#### td/Enemies（35）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/ArtillerySpiderCombat.cs` | `Assets/Scripts/TowerDefense/Enemies/ArtillerySpiderCombat.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/ArtillerySpiderPresentation.cs` | `Assets/Scripts/TowerDefense/Enemies/ArtillerySpiderPresentation.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/AuthoredMonsterRoute.cs` | `Assets/Scripts/TowerDefense/Enemies/AuthoredMonsterRoute.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/BombHoundEnemy.cs` | `Assets/Scripts/TowerDefense/Enemies/BombHoundEnemy.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/BombHoundGait.cs` | `Assets/Scripts/TowerDefense/Enemies/BombHoundGait.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/CinderCyborgAnimation.cs` | `Assets/Scripts/TowerDefense/Enemies/CinderCyborgAnimation.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/CinderCyborgCombat.cs` | `Assets/Scripts/TowerDefense/Enemies/CinderCyborgCombat.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/CrackjawHound.cs` | `Assets/Scripts/TowerDefense/Enemies/CrackjawHound.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EmpCrawlerCombat.cs` | `Assets/Scripts/TowerDefense/Enemies/EmpCrawlerCombat.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EnemyHealth.cs` | `Assets/Scripts/TowerDefense/Enemies/EnemyHealth.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EnemyHitImpactFx.cs` | `Assets/Scripts/TowerDefense/Enemies/EnemyHitImpactFx.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EnemyInstance.cs` | `Assets/Scripts/TowerDefense/Enemies/EnemyInstance.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EnemyPool.cs` | `Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EnemySpawnPoint.cs` | `Assets/Scripts/TowerDefense/Enemies/EnemySpawnPoint.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/EnemyWeakPoint.cs` | `Assets/Scripts/TowerDefense/Enemies/EnemyWeakPoint.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/FlyingLaneApproach.cs` | `Assets/Scripts/TowerDefense/Enemies/FlyingLaneApproach.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/GroundEnemyCombat.cs` | `Assets/Scripts/TowerDefense/Enemies/GroundEnemyCombat.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/HurricaneDroneEnemy.cs` | `Assets/Scripts/TowerDefense/Enemies/HurricaneDroneEnemy.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/HurricaneDroneGunEffects.cs` | `Assets/Scripts/TowerDefense/Enemies/HurricaneDroneGunEffects.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/HurricaneDroneRound.cs` | `Assets/Scripts/TowerDefense/Enemies/HurricaneDroneRound.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/HurricaneDroneUnit.cs` | `Assets/Scripts/TowerDefense/Enemies/HurricaneDroneUnit.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/MechanicalSpiderEnemy.cs` | `Assets/Scripts/TowerDefense/Enemies/MechanicalSpiderEnemy.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/MonsterPathFollower.cs` | `Assets/Scripts/TowerDefense/Enemies/MonsterPathFollower.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/MonsterPathGrid.cs` | `Assets/Scripts/TowerDefense/Enemies/MonsterPathGrid.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/MonsterSpecies.cs` | `Assets/Scripts/TowerDefense/Enemies/MonsterSpecies.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/MonsterType.cs` | `Assets/Scripts/TowerDefense/Enemies/MonsterType.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/MonsterWalkAnimator.cs` | `Assets/Scripts/TowerDefense/Enemies/MonsterWalkAnimator.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/QuadcopterFlightController.cs` | `Assets/Scripts/TowerDefense/Enemies/QuadcopterFlightController.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/RedMantleStateMachine.cs` | `Assets/Scripts/TowerDefense/Enemies/RedMantleStateMachine.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/RiftbackAnimation.cs` | `Assets/Scripts/TowerDefense/Enemies/RiftbackAnimation.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/SelfDestructBlastFx.cs` | `Assets/Scripts/TowerDefense/Enemies/SelfDestructBlastFx.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/SelfDestructBotEnemy.cs` | `Assets/Scripts/TowerDefense/Enemies/SelfDestructBotEnemy.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/SelfDestructBotUnit.cs` | `Assets/Scripts/TowerDefense/Enemies/SelfDestructBotUnit.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/SelfDestructBotWarningLight.cs` | `Assets/Scripts/TowerDefense/Enemies/SelfDestructBotWarningLight.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |
| `Assets/Scripts/TowerDefense/TyphoonRailgunEffects.cs` | `Assets/Scripts/TowerDefense/Enemies/TyphoonRailgunEffects.cs` | 敌人/飞行单位实现、AI、寻路、生成与表现 |

#### td/Facility（9）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/FacilityAirWaveRotation.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityAirWaveRotation.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityLightning.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityLightning.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityNightLighting.Atmosphere.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityNightLighting.Atmosphere.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityNightLighting.Fixtures.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityNightLighting.Fixtures.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityNightLighting.PowerOutage.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityNightLighting.PowerOutage.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityNightLighting.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityNightLighting.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityPumpIntake.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityPumpIntake.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/FacilityShutter.cs` | `Assets/Scripts/TowerDefense/Facility/FacilityShutter.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |
| `Assets/Scripts/TowerDefense/SunPositionController.cs` | `Assets/Scripts/TowerDefense/Facility/SunPositionController.cs` | 雷鸣工厂场景设施（灯光、断电、泵房、闸门）运行时逻辑 |

#### td/Traps（67）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/ArcGeneratorDischarge.cs` | `Assets/Scripts/TowerDefense/Traps/ArcGeneratorDischarge.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/ArcGeneratorTrap.cs` | `Assets/Scripts/TowerDefense/Traps/ArcGeneratorTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/AutoSentryTurret.cs` | `Assets/Scripts/TowerDefense/Traps/AutoSentryTurret.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/BarrierGeneratorPresentation.cs` | `Assets/Scripts/TowerDefense/Traps/BarrierGeneratorPresentation.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/BarrierGeneratorTrap.cs` | `Assets/Scripts/TowerDefense/Traps/BarrierGeneratorTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/Betty7Burst.cs` | `Assets/Scripts/TowerDefense/Traps/Betty7Burst.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/Betty7JumpMineTrap.cs` | `Assets/Scripts/TowerDefense/Traps/Betty7JumpMineTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/DischargeSlowTrapDeployment.cs` | `Assets/Scripts/TowerDefense/Traps/DischargeSlowTrapDeployment.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/DischargeSlowTrapFeedback.cs` | `Assets/Scripts/TowerDefense/Traps/DischargeSlowTrapFeedback.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/EmpTrapField.cs` | `Assets/Scripts/TowerDefense/Traps/EmpTrapField.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/FlamethrowerFeedback.cs` | `Assets/Scripts/TowerDefense/Traps/FlamethrowerFeedback.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/FlamethrowerFlameJet.cs` | `Assets/Scripts/TowerDefense/Traps/FlamethrowerFlameJet.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/FlamethrowerTrap.cs` | `Assets/Scripts/TowerDefense/Traps/FlamethrowerTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/ForwardTrapVolume.cs` | `Assets/Scripts/TowerDefense/Traps/ForwardTrapVolume.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/GridMaskRuns.cs` | `Assets/Scripts/TowerDefense/Traps/GridMaskRuns.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/GroundSpikeTrap.cs` | `Assets/Scripts/TowerDefense/Traps/GroundSpikeTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MagneticSelfRepairPresentation.cs` | `Assets/Scripts/TowerDefense/Traps/MagneticSelfRepairPresentation.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MagneticSelfRepairTrap.cs` | `Assets/Scripts/TowerDefense/Traps/MagneticSelfRepairTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileAimSolver.cs` | `Assets/Scripts/TowerDefense/Traps/MissileAimSolver.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileExhaustFx.cs` | `Assets/Scripts/TowerDefense/Traps/MissileExhaustFx.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileFlightEffects.cs` | `Assets/Scripts/TowerDefense/Traps/MissileFlightEffects.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileLauncherDeployment.cs` | `Assets/Scripts/TowerDefense/Traps/MissileLauncherDeployment.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileLauncherReloadVisual.cs` | `Assets/Scripts/TowerDefense/Traps/MissileLauncherReloadVisual.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileLauncherTurret.cs` | `Assets/Scripts/TowerDefense/Traps/MissileLauncherTurret.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileLauncherWeapon.cs` | `Assets/Scripts/TowerDefense/Traps/MissileLauncherWeapon.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/MissileProjectile.cs` | `Assets/Scripts/TowerDefense/Traps/MissileProjectile.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/PhalanxAutoCannon.cs` | `Assets/Scripts/TowerDefense/Traps/PhalanxAutoCannon.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/PhalanxFireFx.cs` | `Assets/Scripts/TowerDefense/Traps/PhalanxFireFx.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/PhalanxTurretRig.cs` | `Assets/Scripts/TowerDefense/Traps/PhalanxTurretRig.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/PlasmaProjectile.cs` | `Assets/Scripts/TowerDefense/Traps/PlasmaProjectile.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/PlatformTrapGridLines.cs` | `Assets/Scripts/TowerDefense/Traps/PlatformTrapGridLines.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RG777BranchAdapter.cs` | `Assets/Scripts/TowerDefense/Traps/RG777BranchAdapter.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RG777DeploymentAnimation.cs` | `Assets/Scripts/TowerDefense/Traps/RG777DeploymentAnimation.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RepairContactSurfaces.cs` | `Assets/Scripts/TowerDefense/Traps/RepairContactSurfaces.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RepairStationArm.cs` | `Assets/Scripts/TowerDefense/Traps/RepairStationArm.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RepairStationDeployment.cs` | `Assets/Scripts/TowerDefense/Traps/RepairStationDeployment.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RepairStationTrap.cs` | `Assets/Scripts/TowerDefense/Traps/RepairStationTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/RepairWeldEffect.cs` | `Assets/Scripts/TowerDefense/Traps/RepairWeldEffect.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/SentryDeployment.cs` | `Assets/Scripts/TowerDefense/Traps/SentryDeployment.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/SentryFireFeedback.cs` | `Assets/Scripts/TowerDefense/Traps/SentryFireFeedback.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/SentryLaserSight.cs` | `Assets/Scripts/TowerDefense/Traps/SentryLaserSight.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/SentryPhalanxBranchAdapter.cs` | `Assets/Scripts/TowerDefense/Traps/SentryPhalanxBranchAdapter.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/SentryShellEjector.cs` | `Assets/Scripts/TowerDefense/Traps/SentryShellEjector.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/SentryTargetingFeedback.cs` | `Assets/Scripts/TowerDefense/Traps/SentryTargetingFeedback.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/ThroatLampTrap.cs` | `Assets/Scripts/TowerDefense/Traps/ThroatLampTrap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapAirborneProjectile.cs` | `Assets/Scripts/TowerDefense/Traps/TrapAirborneProjectile.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapDefinition.cs` | `Assets/Scripts/TowerDefense/Traps/TrapDefinition.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapEmpTint.cs` | `Assets/Scripts/TowerDefense/Traps/TrapEmpTint.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapGroundCollision.cs` | `Assets/Scripts/TowerDefense/Traps/TrapGroundCollision.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapInstance.cs` | `Assets/Scripts/TowerDefense/Traps/TrapInstance.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapMountType.cs` | `Assets/Scripts/TowerDefense/Traps/TrapMountType.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementController.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementController.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementGeometry.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementGeometry.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementGrid.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementGrid.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementOverlay.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementOverlay.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementPreview.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementPreview.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementProjectionGunController.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementProjectionGunController.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapPlacementProjectionGunGrip.cs` | `Assets/Scripts/TowerDefense/Traps/TrapPlacementProjectionGunGrip.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapSplashTargetFilter.cs` | `Assets/Scripts/TowerDefense/Traps/TrapSplashTargetFilter.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapUpgradeArrowRing.cs` | `Assets/Scripts/TowerDefense/Traps/TrapUpgradeArrowRing.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapUpgradeCatalog.cs` | `Assets/Scripts/TowerDefense/Traps/TrapUpgradeCatalog.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapUpgradeRuntime.cs` | `Assets/Scripts/TowerDefense/Traps/TrapUpgradeRuntime.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapUpgradeService.cs` | `Assets/Scripts/TowerDefense/Traps/TrapUpgradeService.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/TrapUpgradeState.cs` | `Assets/Scripts/TowerDefense/Traps/TrapUpgradeState.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/XM777DeploymentAnimation.cs` | `Assets/Scripts/TowerDefense/Traps/XM777DeploymentAnimation.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/XM777Trap.cs` | `Assets/Scripts/TowerDefense/Traps/XM777Trap.cs` | 陷阱行为、弹道、部署、升级与表现 |
| `Assets/Scripts/TowerDefense/XM777VfxPlayback.cs` | `Assets/Scripts/TowerDefense/Traps/XM777VfxPlayback.cs` | 陷阱行为、弹道、部署、升级与表现 |

#### td/UI（12）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/TowerDefense/EconomyHUD.cs` | `Assets/Scripts/TowerDefense/UI/EconomyHUD.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/GameEventFeedbackUI.cs` | `Assets/Scripts/TowerDefense/UI/GameEventFeedbackUI.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/MiniMapUI.cs` | `Assets/Scripts/TowerDefense/UI/MiniMapUI.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapHealthBarUI.cs` | `Assets/Scripts/TowerDefense/UI/TrapHealthBarUI.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapSelectionMenu.cs` | `Assets/Scripts/TowerDefense/UI/TrapSelectionMenu.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapSelectionMenuCardView.cs` | `Assets/Scripts/TowerDefense/UI/TrapSelectionMenuCardView.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapSelectionMenuView.Upgrades.cs` | `Assets/Scripts/TowerDefense/UI/TrapSelectionMenuView.Upgrades.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapSelectionMenuView.cs` | `Assets/Scripts/TowerDefense/UI/TrapSelectionMenuView.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapSlotHUD.cs` | `Assets/Scripts/TowerDefense/UI/TrapSlotHUD.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapUpgradeMenuSession.cs` | `Assets/Scripts/TowerDefense/UI/TrapUpgradeMenuSession.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/TrapUpgradeMenuUI.cs` | `Assets/Scripts/TowerDefense/UI/TrapUpgradeMenuUI.cs` | 对局内 HUD、陷阱菜单与升级界面 |
| `Assets/Scripts/TowerDefense/WaveStatusUI.cs` | `Assets/Scripts/TowerDefense/UI/WaveStatusUI.cs` | 对局内 HUD、陷阱菜单与升级界面 |

### Assets/Scripts/FPS（第一人称运行时）（36 个文件）

#### fps/Audio（2）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/FPS/LobbyMusic.cs` | `Assets/Scripts/FPS/Audio/LobbyMusic.cs` | 大厅音乐库与播放 |
| `Assets/Scripts/FPS/LobbyMusicLibrary.cs` | `Assets/Scripts/FPS/Audio/LobbyMusicLibrary.cs` | 大厅音乐库与播放 |

#### fps/Drone（3）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/FPS/DroneCameraController.cs` | `Assets/Scripts/FPS/Drone/DroneCameraController.cs` | 无人机视角与操控会话 |
| `Assets/Scripts/FPS/DroneControlSession.cs` | `Assets/Scripts/FPS/Drone/DroneControlSession.cs` | 无人机视角与操控会话 |
| `Assets/Scripts/FPS/DroneOperatorPose.cs` | `Assets/Scripts/FPS/Drone/DroneOperatorPose.cs` | 无人机视角与操控会话 |

#### fps/Player（17）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/FPS/ColorPillarPortal.cs` | `Assets/Scripts/FPS/Player/ColorPillarPortal.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/FirstPersonController.cs` | `Assets/Scripts/FPS/Player/FirstPersonController.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/FirstPersonPlayerBootstrap.cs` | `Assets/Scripts/FPS/Player/FirstPersonPlayerBootstrap.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/GrappleMotionBlurFeature.cs` | `Assets/Scripts/FPS/Player/GrappleMotionBlurFeature.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/GrappleVisual.cs` | `Assets/Scripts/FPS/Player/GrappleVisual.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/GrappleZone.cs` | `Assets/Scripts/FPS/Player/GrappleZone.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/Ladder.cs` | `Assets/Scripts/FPS/Player/Ladder.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/LadderClimbStateLogger.cs` | `Assets/Scripts/FPS/Player/LadderClimbStateLogger.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerGrappleController.cs` | `Assets/Scripts/FPS/Player/PlayerGrappleController.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerHealth.cs` | `Assets/Scripts/FPS/Player/PlayerHealth.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerLifeStateController.cs` | `Assets/Scripts/FPS/Player/PlayerLifeStateController.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerObserverMode.cs` | `Assets/Scripts/FPS/Player/PlayerObserverMode.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerSkills.cs` | `Assets/Scripts/FPS/Player/PlayerSkills.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerSprintAimBridge.cs` | `Assets/Scripts/FPS/Player/PlayerSprintAimBridge.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerWeaponCategory.cs` | `Assets/Scripts/FPS/Player/PlayerWeaponCategory.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerWeaponCategorySwitcher.cs` | `Assets/Scripts/FPS/Player/PlayerWeaponCategorySwitcher.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |
| `Assets/Scripts/FPS/PlayerWeaponLoadout.cs` | `Assets/Scripts/FPS/Player/PlayerWeaponLoadout.cs` | 玩家控制、生命/技能、抓钩、梯子与武器挂载 |

#### fps/UI（11）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/FPS/AmmoDisplayUI.cs` | `Assets/Scripts/FPS/UI/AmmoDisplayUI.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/DroneHUD.cs` | `Assets/Scripts/FPS/UI/DroneHUD.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/GameStartMenu.cs` | `Assets/Scripts/FPS/UI/GameStartMenu.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/GameStartMenuView.Music.cs` | `Assets/Scripts/FPS/UI/GameStartMenuView.Music.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/GameStartMenuView.cs` | `Assets/Scripts/FPS/UI/GameStartMenuView.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/GrappleHUD.cs` | `Assets/Scripts/FPS/UI/GrappleHUD.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/HipFireCrosshairUI.cs` | `Assets/Scripts/FPS/UI/HipFireCrosshairUI.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/LevelLoadingScreen.cs` | `Assets/Scripts/FPS/UI/LevelLoadingScreen.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/PlayerDamageDirectionUI.cs` | `Assets/Scripts/FPS/UI/PlayerDamageDirectionUI.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/TacticalPingHUD.cs` | `Assets/Scripts/FPS/UI/TacticalPingHUD.cs` | HUD、作战大厅、过场加载与提示界面 |
| `Assets/Scripts/FPS/VisorHud.cs` | `Assets/Scripts/FPS/UI/VisorHud.cs` | HUD、作战大厅、过场加载与提示界面 |

#### fps/Weapons（3）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Scripts/FPS/BulletImpactMark.cs` | `Assets/Scripts/FPS/Weapons/BulletImpactMark.cs` | 武器伤害配置、瞄具与命中效果 |
| `Assets/Scripts/FPS/WeaponDamageProfile.cs` | `Assets/Scripts/FPS/Weapons/WeaponDamageProfile.cs` | 武器伤害配置、瞄具与命中效果 |
| `Assets/Scripts/FPS/WeaponScopeSight.cs` | `Assets/Scripts/FPS/Weapons/WeaponScopeSight.cs` | 武器伤害配置、瞄具与命中效果 |

### 场景 / 着色器 / 材质散落资源（1 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/AfterThunderStage.unity` | `Assets/Scenes/Dev/AfterThunderStage.unity` | 编辑期预览舞台场景归入 Scenes/Dev，与正式关卡场景分离 |

### shaders（1 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/Editor/BarrierGeneratorFloor.shader` | `Assets/Shaders/BarrierGeneratorFloor.shader` | 着色器归入 Assets/Shaders，与 Editor 工具代码分离 |

### assets（1 个文件）

| 原路径 | 新路径 | 分类依据 |
| --- | --- | --- |
| `Assets/RoadsidePlatformMaterial.mat` | `Assets/Materials/RoadsidePlatformMaterial.mat` | 材质归入 Assets/Materials |

### 根目录日志归档（20 个，Git 忽略）

`mapforge_import*.log`、`roadside_platforms*.log`、`unity_import*.log`、`unity_ladder*.log`、`unity_place_ladders*.log`、`unity_prefab.log` → `archive/logs/`（同名）。

## 四、同步更新的引用与配置

| 类别 | 具体内容 |
| --- | --- |
| 编辑器脚本内的路径常量 | `DoubleLayerFacilityAuthoring.SourcePath` → `Assets/Editor/MapForge/MapSources/double-layer-facility.json`；`AfterThunderSetAuthoring.ManifestPath` → `Assets/Editor/MapForge/MapSources/after-thunder-bindings.json`；`AfterThunderStage.ScenePath` → `Assets/Scenes/Dev/AfterThunderStage.unity`；`AfterThunderBaseline.WritePreviewStage` 场景路径同步更新。 |
| 修正失效常量 | `AfterThunderBaseline.WriteTimeline` 原写 `Assets/Editor/AfterThunder.playable`（该路径无文件），改为实际位置 `Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunder.playable`。 |
| 文本路径引用 | 全仓库文本（`.md`/`.cs`/`.ps1`/`.json`/`.txt`/`.shader`）中出现的旧路径按移动映射统一替换：`AGENTS.md`、`README.md`、`docs/**`、`.agents/skills/**` 共 47+ 个文件。 |
| Markdown 相对链接 | 对移动后的 docs 文档及指向它们的文档重算相对路径，并修正 `../Assets/...` 深度；全仓库 177 条相对链接校验 0 失效。 |
| Git 忽略 | `.gitignore` 增加 `/archive/`（历史日志归档目录）。 |
| 场景/预制体/材质引用 | 不需要改动：Unity 以 `.meta` GUID 引用，移动时成对移动。`ProjectSettings/EditorBuildSettings.asset` 中的 `Assets/Scenes/DOUBLE_LAYER_FACILITY.unity` 路径未变。 |
| IDE 工程文件 | 根目录 `*.csproj`/`*.sln` 为 Unity 自动生成且被忽略，下次打开 Unity 时会按新路径重建；如 IDE 暂时报旧路径，重新打开 Unity 或执行「Assets > Open C# Project」即可。 |

## 五、验证结果

- 757 项移动（398 个文件 + 359 个 `.meta`）全部通过 `git mv` 完成，无目标冲突、无遗漏源文件；抽查 `FirstPersonController.cs.meta` 等 GUID 与移动前一致，`Assets/` 下不再有缺失或孤立的 `.meta`（扫描 0 个）。
- 全仓库文本扫描：旧路径残留 0 处。
- 全部 Markdown 相对链接（177 条）逐一解析存在，失效 0 条。
- 新增 23 个文件夹 `.meta`，格式与 Unity 文件夹 meta 一致（`folderAsset: yes` + `DefaultImporter`）。
- 未运行 Unity 编辑器编译验证；首次打开工程时 Unity 会重新导入并生成 `.csproj`，建议随后执行一次完整编译与 `DoubleLayerFacilityAuthoring.ValidateSavedScene` 复核。
