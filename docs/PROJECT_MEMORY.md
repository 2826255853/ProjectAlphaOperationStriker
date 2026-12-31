## 无人机模式隐藏右下角武器 HUD（2026-12-31）

- `AmmoDisplayUI` 的可见条件新增无人机视角判断（`DroneControlSession.IsDroneControlled`，代码置于 `ENABLE_DRONE_CODE` 内，未定义时恒为 false）：进入无人机模式后停用右下角整块 `Ammo Readout`，一并隐藏武器名/伤害/弱点状态、弹药与弹匣线、换弹提示；退出后按原有菜单/过场条件恢复。V 返回、菜单开启期间不误恢复、玩家死亡和无人机销毁等退出路径均已覆盖；其他 HUD 与输入不变。
- 验证：`Tests~/Editor/DroneGameplayIntegrationTests.cs` 的 `VKeyTogglesDroneInTheMainGameplayScene` 增加武器 HUD 与无人机提示 HUD 断言，`DroneGameplayIntegrationTests` 2/2 通过（Unity 6000.6.12f1；日志与 XML 位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/WeaponHudDroneMode/playmode-unity/20261231-205220/`）。临时暂存的测试源码与 `.meta` 已清理，移除后工程重新编译通过。未做人工实机截图验收。

## 玩家无人机移除 Q/E 原地旋转（2026-12-31）

- `QuadcopterFlightController` 不再读取 `Keyboard.current.qKey/eKey`，删除 `yawSmoothTime`、`_smoothYawRate`、`_yawDamp` 与键盘偏航混合；物理步只消费 `QueueMouseYaw` 累加的鼠标 yaw 角并 `MoveRotation`，左摇杆 X 仍按 `yawSpeed` 归一化显示鼠标偏航、Y 显示升降。
- 鼠标输入仍由 `DroneCameraController.Update` 用 `Mouse.current.delta.x * mouseSensitivity`（0.12）计算，方向、灵敏度和无平滑的直接响应与既有鼠标视角一致；`QuadcopterDrone.prefab` 移除已无用的 `yawSmoothTime` 序列化字段。
- 同步更新 `docs/systems/DroneControlIntegrationGuide.md`、`docs/plans/DRONE_INTEGRATION_PLAN.md` 中的键位说明（WASD/Shift/Ctrl/鼠标/V，无 Q/E）。未运行 Unity 编译或 PlayMode。

## 厂房内部前排两块陷阱网格改为 8×8（2026-12-31）

- 目标：`TrapPlacementGrid_ground-defense--1--25`（西/左）与 `TrapPlacementGrid_ground-defense-1--25`（东/右）由 7×8 改为 8×8，并对齐厂房内其他 8×8 地台的行列基准（1 m 格、格心落在半米坐标）和 X 向 ±4 m 对称边界。
- 原因与修正：原地台与边线中心在 X=±12.2，8 m 宽地台落在半米格网上只能容纳 7 列；现地台及四条边线整体回到 X=±12（仅 X 向移动 0.2 m），地台边界 X=[-16,-8]/[8,16]、Z=[-13,-5]，每块 8 列×8 行共 64 个开放格。Z 向与行基准未变。
- 同步修改：`Assets/Editor/MapForge/MapSources/double-layer-facility.json` 与 `C:/MapForge/wwwroot/examples/double-layer-facility.json` 的 10 个对象 position.x；`Assets/Scenes/DOUBLE_LAYER_FACILITY.unity` 由 `DoubleLayerFacilityAuthoring.UpdateInteriorGroundRoads` 重建原地台/边线、陷阱网格和地面道路掩码（只增两块网格内缘各 1 列，共 +2 个可用格）。
- `DoubleLayerFacilityAuthoring.GroundRoads` 新增 `FACILITY_FRONT_INTERIOR_GRIDS_PASS` 断言（两块均 8×8、64 格、边界 X=[-16,-8]/[8,16]、Z=[-13,-5]）。`ValidateSavedScene` 通过：`FACILITY_INTERIOR_ROADS_PASS: 1054 walkable and 976 buildable mirrored cells`、总可用网格格 3092。与既有网格/厂房边界无冲突，新补内缘列在 0.5 m 层无其他地面格占用（上层 Ground Road Upper 在 y=6.42，不相交）。

## 目录结构与文件归属重组（2026-12-31）

- 按职责/模块把平铺文件归档：`Assets/Editor` 146 个脚本与 8 个 `Run*.ps1` 分为 `MapForge/`、`Facility/`、`Cinematics/`、`TF04Boss/`、`Enemies/`、`Traps/`、`Level/`、`UI/`、`Player/`、`Tools/`、`Tests/`；`Assets/Scripts/TowerDefense` 163 个脚本分为 `Core/`、`Enemies/`、`Traps/`、`Facility/`、`UI/`、`BossTF04/`、`AfterThunder/`；`Assets/Scripts/FPS` 分为 `Player/`、`Weapons/`、`Drone/`、`UI/`、`Audio/`（`MapSceneCatalog.cs` 留在根）；`docs` 分为 `design/`、`systems/`、`cinematics/`、`level/`、`plans/`（`PROJECT_MEMORY.md` 与 `代码规范.txt` 留根）。
- 散落资源归位：`Assets/Editor/BarrierGeneratorFloor.shader` → `Assets/Shaders/`；`Assets/Editor/AfterThunderStage.unity` → `Assets/Scenes/Dev/`；`Assets/RoadsidePlatformMaterial.mat` → `Assets/Materials/`；地图源 `Assets/Editor/MapSources/*.json` → `Assets/Editor/MapForge/MapSources/`；根目录 `Plans/*.md` 并入 `docs/plans/`；根目录 20 个历史 `*.log` 归档到 `archive/logs/`（`.gitignore` 增加 `/archive/`）。
- 引用同步：所有 `.cs` 与 `.meta` 成对 `git mv`，GUID 不变；更新 `DoubleLayerFacilityAuthoring.SourcePath`、`AfterThunderSetAuthoring.ManifestPath`、`AfterThunderStage.ScenePath`、`AfterThunderBaseline` 的场景路径，并把其 `WriteTimeline` 中失效的 `Assets/Editor/AfterThunder.playable` 修正为 `Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunder.playable`；全仓库文本路径替换，Markdown 相对链接重算（177 条 0 失效）。完整清单与分类依据见 `docs/PROJECT_STRUCTURE.md`。未运行 Unity 编译；首次打开工程需等待重新导入与 `.csproj` 重建。

## 前场飞行口左/右路航线（2026-12-31）

- 前场两个飞行口（enemy-spawn-flying-front-left/right，(±36,16,-130)）的飓风无人机不再直飞核心：新增 `Assets/Scripts/TowerDefense/Enemies/FlyingLaneApproach.cs` 程序化生成航线——先沿出怪方向直飞 18 m（x 不变，平行货运动线），两段 S 形切入地面左右货运路对应车道 x=±24，沿车道保持飞行高度（核心 y+飞行高度=16）平行前进越过厂房前沿（z=-29.5），经 3.5 m 倒角转到共享核心进近轴 z=-18（地面路末端走廊），最后由 MonsterPathFollower 走直段核心腿。左右镜像、全程不越核心轴、不提前斜切核心。
- 接线：`EnemySpawnPoint.CollectFlyingRallyPoints` 末尾对 flyingEntrance 且位于核心前侧、横向在车道外的口启用该后备（显式集结 Transform/位置/AuthoredMonsterRoute 优先不变；后场两口保持直飞）。集结点 y 为基准高度（核心 y），跟随器再加 flightHeight，全程无爬升俯冲。MiniMapUI 预告路线走同一收集函数，自动一致。
- 校验：`ValidateFacilityAirRoutes` 新增前场车道断言（侧别纪律+逐段 BoxCast 扫掠），日志 FACILITY_AIR_LANE_PASS: front-left/right, 8 lane waypoints on side ∓1, clear at flight height 16.0；原 4 条 FACILITY_AIR_ROUTE_PASS 与 ValidateSavedScene 整体通过（Unity 6000.6.12f1）。EditMode 测试 `Tests~/Editor/FlyingLaneApproachTests.cs` 4/4 通过（镜像与侧别、后场不适用、出怪口接线、全程不越轴仿真），临时源码已按规范从 Assets 清理。日志与 XML 在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/flying-lane-approach/`。未做主场景人工 Play Mode 视觉验收。

## 飞行怪物有序集结点（2026-12-31）

- `MonsterPathFollower` 的飞行分支支持有序集结点：`InitializeFlying(..., IReadOnlyList<Vector3>)` / `InitializeFlyingViaWaypoints(...)` 按顺序逐段直飞，途中 `IsTravellingToRequiredWaypoint` / `IsTravellingToRallyPoint` 为真且不绑定核心，最后一个集结点到达后才经 `BeginCoreLeg` 切回核心；飞行高度仍为每个目标 Y 叠加 `flightHeight`，抵达事件仍只由 `CompleteArrival` 触发一次，核心伤害继续由 `EnemyInstance.HandleArrived` 按飞行怪结算。
- `EnemySpawnPoint` 新增 `flyingRallyPoints`、`flyingRallyPositions`（属性 `FlyingRallyPoints` / `FlyingRallyPositions`，可设 `UseFlyingRallyPoints`），按顺序传给飞行怪。空列表保持原直飞；空项、已销毁 Transform、非有限坐标会被跳过；未配置时依次回退到 `AuthoredMonsterRoute` 分支和 `useTargetWaypoint` 地面必经点。连续重合的集结点自动跳过，不会重复触发核心结算。`EnemySpawnPointEditor`、Gizmo 和 `MiniMapUI` 路线预览同步显示集结点折线。
- 验证：`Tests~/Editor/FlyingRallyPointTests.cs` 11/11 通过；连同 `AuthoredMonsterRouteTests` 11/11、`GroundEnemyCombatTests` 14/14、`FlyingSpawnPointTests` 3/3 共 39/39 通过（`C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyDamageResistance/step2-unity/20261231-171438-038/editmode-results.xml`）。临时测试源码与 meta 已从 Assets 清理。未做人工 Play Mode 视觉验收。

## 钩爪动态模糊（2026-12-23）

- PC 的 `PC_Renderer` 通过 `GrappleMotionBlurFeature` 在后处理前绘制径向动态模糊。强度跟随钩爪飞出、命中、牵引速度和张力，落地或普通脱钩后渐退。准星周围及模糊焦点保持清晰。
- `PlayerGrappleController` 只向所属玩家相机提供当帧数据。疾跑和普通移动不会起效，暂停、菜单、死亡、观战、爬梯或演出接管时清除效果。轻量画质沿用自身的 Mobile 渲染器。
- Windows D3D11 隔离 Play Mode 通过 19 项检查，使用输入系统模拟按 Q 发射，验证命中、牵引、落地、冷却、菜单暂停与恢复、死亡，以及高处挂点和准星清晰度。两次牵引分别覆盖相机后处理关闭和开启。对照图、已移出的探针和日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GrappleSystem/motion-blur/`。未在雷鸣工厂进行人工试玩。
- 移出探针后 Unity 重新编译并通过 `DoubleLayerFacilityAuthoring.ValidateSavedScene`，校验了正式场景的 82 个钩爪区域。

## 雷鸣工厂正面天桥围栏钩爪区域（2026-12-22）

- 正面天桥 `Front Bridge Walkway Collision` 下的 26 段围栏碰撞盒（前/后栏、三平台翼栏、衔接段栏与端栏、八个喇叭口斜栏）纳入钩爪区域。它们在 `DoubleLayerFacilityAuthoring.Grapple.cs` 的 `ConfigureFrontBridgeGrapple` 中按 `FitToBox` 自动配置 `GrappleZone`（围栏顶面长轴、非 perimeter、`minimumPullLift` 0），并逐段校验挂点线/吸附点与碰撞盒实际边界一致；同组 20 个甲板与桥面盒禁止挂 `GrappleZone`。全场由 56 个变为 82 个钩爪区域，其他区域逻辑不变。
- `MapForge/Update Facility Grapple Zones` 已写回正式场景；`ValidateSavedScene` 通过（`FACILITY_GRAPPLE_PASS: 82 grapple zones`）。临时探针用正式 `FPSPlayer` 胶囊与 `PlayerGrappleController.Acquire` 实测：26/26 段围栏从外侧 3.5 米瞄准可直接锁定、挂点落在栏顶边界；20 个甲板/桥面盒全部拒绝。探针已移出 `Assets`。日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GrappleSystem/bridge-guardrails/`。未进行人工 Play Mode。

## 雷鸣工厂波次昼夜

- 雷鸣工厂的 `SunPositionController` 复用 `WaveManager.CompletedWavesChanged`，开局 12:00，全场每清完一波推进一小时，沿用约 24 个游戏秒的过渡。第 12 波清场后过渡至 00:00，第 15 波清场后过渡至 03:00，重开恢复 12:00。
- `FacilityNightLighting.SetHour` 按 24 小时循环计算灯光，凌晨镜像复用黄昏渐变，午夜前后保持月光、夜雾和厂内灯具。`ConfigureFacilitySunClock` 同时用于全量生成、更新昼夜和更新波次，保证总波数与目标时段一致。
- 正式场景 Play Mode 使用波次事件探针通过 34 项检查，覆盖逐波目标、第一波的实际过渡、跨午夜停复电及重开。12:00、17:00 和 00:00 的同机位预览与记录位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/sun-progression/wave-clock-1200/`。未人工打完 15 波。

## 雷鸣工厂首领血条

- `WaveManager.BossGroup.hideBossHealthBar` 控制该组是否加入 `WaveStatusUI` 的首领血条列表。正式场景和 `ConfigureFacilityBossGroups` 都只让 TF-04 显示专属血条。四组增援无人机沿用原有生成与结算，普通敌人没有血条显示入口。

## 局内左下角玩家血量 HUD（2026-12-19）

- `VisorHud.Offset` 的水平/垂直曲面二次项反向，修正凹凸模拟方向；跳跃/落地的 `Motion` 脉冲未改。
- `WaveStatusUI` 保留核心血条在左上，把玩家当前/最大血量与血条移至左下角，血条绘制继续读取 `PlayerHealth.Instance`，不改血量和事件逻辑。六边形框内为运行时绘制的士兵头盔标识。项目当前没有角色肖像资源或角色选择数据入口，若后续加入多角色肖像，需把图标绑定到角色数据。
- `GrappleHUD` 技能图标整体上移，为左下血量区域让位。位置按屏幕高度缩放，血量区域按可用屏幕宽度限制。Unity 6000.6.12f1 批处理正常退出，`git diff --check` 通过；未进行 Play Mode 截图验收。
## 局内面罩 HUD（2026-12-19）

- `Assets/Scripts/FPS/UI/VisorHud.cs` 统一七色调色板、文字暗描边、IMGUI 与 Canvas 的投影和短时位移。周边读数按屏幕位置做二次曲面偏移、局部倾斜和缩放。IMGUI 的投影作用域结束时恢复原矩阵，Canvas 每帧从静止坐标计算。准星、瞄准镜、受击方位、世界标记、钩索挂点、陷阱血条和卷帘门提示保持对准原目标。菜单、选卡和过场保留各自的显示逻辑。
- `WaveStatusUI`、`EconomyHUD`、`MiniMapUI` 和 `TrapPlacementController` 分别负责左上波次与血量、金币、路线、操作提示。钩索和疾跑改为左下横排，地图为其预留高度。底部 4–8 槽位用抬升和长亮线标出选中项，右下弹药保留武器、换弹、伤害和弱点信息。放置网格通过 URP 透明材质显示蓝色可用格、亮色占地和红色无效格，沿用原网格和放置判断。
- `FirstPersonController.cs` 中两套控制器在实际移动后调用 `VisorHud.Flight.Moved`。起跳按初速度触发，落地按离地最高点与触地高度差计算。默认 1.3 米以内不重复震动，7 米达到上限，1080p 下峰值为 6 像素，最长 0.22 秒。暂停、失去控制或切入演出时清除。包内玩家在水平移动后可能丢掉接地状态，`FPSPackagePlayerMotion` 仅在高度变化不超过胶囊皮肤宽度时沿用上一帧竖直移动的触地结果。

- 无人机模式复用左下技能位置显示返回键，防止遮挡路线预告。雷鸣工厂 Play Mode 通过 48 项自动检查，含两套控制器模拟空格起跳、实际快捷栏位移、5.2 米落地、上限与回正、选卡和暂停恢复及无人机切换。已复核 1920×1080 和 1280×720 实景截图，移除临时验证脚本与 meta 后 Unity 编译通过。未人工打完整局。源码、9 张截图和记录见 `C:/Users/ASUS/Desktop/陷阱素材文件夹/VisorHUD/versions/v000002/`，旧版源码在相邻的 `v000001/`。

## 雷鸣工厂隧道内布防与出怪口后移（2026-12-19，v000029）

- 此版取代 v000028 的坡脚、格栅、出怪口和洞内布防参数。左右两坡沿 X=±24，从 Z=-86 经洞口 -104 延至 -122 的原隧道底面 Y=-6.6，主坡度 18.75%，两端各 0.8 米缓和。已移除格栅和横杆，直至 Z=-148 的端墙均可通行。原纯布景箱涵由正式的道路、内壁、顶板和碰撞替代。公路两处跨越段局部抬升，坡脚上方为长车留出变坡净空。
- `Ground Road -6.6` 两块 8×16 米平地位于 Z=-138…-122，每侧 128 格，墙面黄标标出两端。地面出怪口中心与路线起点移至 Z=-141，6×4 米出生范围与布防区隔 1 米。坡道、出生缓冲区、出生区及其后方禁放。中路、空中入口及波次不变。两份地图源同步更新 186 个位置。
- `DoubleLayerFacilityAuthoring.UpdateFacilityFrontTunnels` 重建坡道，更新怪物网格至 280×274 并重算依赖原点的网格。道路覆盖率为 4520/4864（92.9%）。`ValidateFrontTunnelTrapArea` 逐格核对通行、放置权限和高度，每侧 105 个地刺起放点均通过正式放置判断。保存后重载验证通过，含正式 FPS 胶囊双向通行、深处端墙阻挡、六条正面货运路线和 61 套陷阱网格。
- 正面两侧完整路线由约 275.82 米增至 310.14 米，中路 240.53 米，完整长度差为 28.9%。保留全程几何扫掠和长度记录，原 15% 差值限制改为比较洞外路线（240.53–272.83 米）。报告增加 `tunnelMeters`。未调整速度或波次，实际到达节奏未做人工 Play Mode 复核。
- `RenderFacilityFrontTunnelPreview` 生成洞内、出怪口、过路剖面和网格图。图 11 以青色绘制实际开放格，以橙色绘制出生范围，预览辅助线不存入场景。备份、定稿、预览和日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/versions/v000029/`。

## 雷鸣工厂洞口斜坡延长（2026-12-19，v000028）

- 本节更新下方 v000027 正面双隧道的坡面参数。按原有左右对称布局，将 X=±24 的两段下坡由 Z=-86…-95 延长到现有洞口 Z=-104，水平长度从 9 米变为 18 米。保留 18.75% 主坡度、原坡向、坡顶与坡脚各 1 米的缓和段。前 8 米沿用原高度关系，洞内地坪由 -1.5 米降为 -3.1875 米，洞口和屋面位置保持原样。
- `DoubleLayerFacilityAuthoring.FrontTunnels.cs` 用同一纵断面生成道路、边线、挡土墙和通行高度。挡土墙底沿坡面加深，洞内侧墙、格栅及横杆接至新地坪。`.Peripheral.cs` 分别插值远景箱涵的地面和顶面，在格栅处接回原屋面高度，公路下方和远端保持原高度。院坪边界、栏杆、周边平台和未受影响的装饰沿用原布局。
- 两份 `double-layer-facility.json` 同步更新 186 个位置，包括 182 个坡面路线节点、两个路线起点、两个出怪点，其他字段不变。定向入口 `DoubleLayerFacilityAuthoring.UpdateFacilityFrontTunnels` 就地更新源图对象、重建双隧道与外围几何、刷新原怪物网格和道路布防格，并重绑演出。全量生成使用相同参数。
- Unity 正式编译、定向更新、场景保存后重载、坡面五线采样及两端接缝、正式 FPS 胶囊双向通行和格栅阻挡、大型货运代理扫掠、61 套布防网格校验均通过。坡面继续禁放陷阱，低处平段缩短后总可布防道路格从 4440 减为 4296，覆盖率为 4296/4608（93.2%）。洞口和出怪口的 Z 坐标保持原值。
- `DoubleLayerFacilityAuthoring.RenderFacilityFrontTunnelPreview` 生成两侧近景、坡顶视角、洞内回望和箱涵剖面，已目视复核。备份、源码副本、预览与本轮日志归档于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/versions/v000028/`。本轮未进行人工 Play Mode 试玩或 Player 构建，未引入临时测试源码。

## 大厅音乐

- `LobbyMusicLibrary` 启动时创建并扫描 `Application.persistentDataPath/LobbyMusic` 的顶层目录，支持 MP3、OGG Vorbis、WAV。Windows 当前项目路径为 `C:/Users/ASUS/AppData/LocalLow/DefaultCompany/ProjectAlphaOperationStriker/LobbyMusic`，也可以从设置页复制实际路径。
- `GameStartMenuView.Music.cs` 在大厅与地图选择页提供上一首、暂停／继续、下一首。设置页可重新扫描、勾选曲目和调整顺序，按「保存列表」写入 `LobbyMusic.Playlist.v1`。初次扫描按文件名排序，新文件追加到已保存列表，缺失文件保留原顺序但播放时跳过。
- `LobbyMusic` 跨场景保留曲目和播放位置，只解码当前曲目。每次启动保持暂停。开始加载关卡时暂停，返回大厅恢复原来的播放或暂停状态。播放中自动顺序切换曲目，播完列表后停下，再按播放从头开始。手动切歌可循环，解码失败的文件会被跳过。
- Unity Play Mode 通过 22 项检查，覆盖三种音频格式、中文及特殊字符文件名、空目录、缺失与损坏文件、存档、暂停位置、雷鸣工厂往返和播完重开。预览和检查记录位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GameStartMenu/lobby-music/`。

## 关卡加载界面

- `GameStartMenu.SelectMap` 从 `MapSceneCatalog` 取得地图名，显示 `LevelLoadingScreen` 后进入关卡。已驻留的地图沿用当前场景，其他地图用 `SceneManager.LoadSceneAsync` 单场景加载。加载期间维持菜单暂停，等场景激活并走过一帧初始化后才恢复操作。返回大厅仍走原场景重载入口。
- 加载页复用主菜单中文字体，在相对屏幕留白内显示工厂实景，左右标注模式和地图名。图片资源为 `Assets/Resources/UI/LevelLoading/ThunderFactory.jpg`，取自雷鸣工厂第 25 版的左侧天桥机位 `37-bridge-flight-left.png`。
- 加载页至少停留 0.7 秒。Play Mode 已验证当前场景直接开局、从独立场景异步进入雷鸣工厂、返回大厅后再次开局。16:9、4:3、9:16 的截图与校验记录保存在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GameStartMenu/level-loading/`。

## 主菜单四级分支商城

- `GameStartMenu` 管理大厅的商城入口、返回按钮与 Esc，`GameStartMenuView` 用正式升级目录和已接入的效果适配器生成商品。当前为 RG777 雷锤电磁炮和密集阵近防炮，每条分支 1,000 战略资源。已购和余额不足时禁用购买，正式扣款入口仍单独重验。
- 点击购买先显示分支名称和价格，确认才调用原扣款入口，取消或 Esc 关闭弹窗并留在商城。弹窗期间屏蔽列表输入，确认时仍重验余额和购买资格。Play Mode 覆盖取消、单次扣款、重复确认、待确认期间余额变化以及恢复列表输入。预览和报告位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GameStartMenu/purchase-confirmation/`。
- `GameSaveSystem` 沿用原战略资源 PlayerPrefs 键。旧版纯数字余额可直接读取，首次购买后用同一条记录保存余额和已解锁的 `(TrapId, BranchId)`。之后的对局奖励继续更新这条记录。
- 图鉴打开时读取解锁状态，未购分支保留名称和图标并显示「未解锁」。`TrapUpgradeRuntime` 把正式存档的解锁检查传给 `TrapUpgradeService`，局内仍须满足原有等级要求和金币费用。主菜单预制体由 `GameStartMenuAuthoring` 生成，验证入口同时检查商品和图鉴条目。
- Unity Play Mode 验收覆盖从旧余额存档购买、重复购买和余额不足拦截、购买后读档与战绩奖励、图鉴状态切换、普通升级与局内分支门槛。测试使用正式菜单预制体和升级目录。Esc 实体按键未验收，返回大厅按钮已通过。报告及预览位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GameStartMenu/trap-shop/`。

## 飓风无人机机炮飞行弹道

- `HurricaneDroneEnemy.OnShotFired` 从正式预制体的 `Muzzle` 逐发放出 `HurricaneDroneRound`。默认速度 30 m/s，可在敌人组件的 `Projectile Speed` 调整。每发锁定开火时的方向，已有的机炮动画事件和每发伤害用于驱动该流程。
- 炮弹逐帧检测到实际接触点，可被场景遮挡。玩家离开弹道即可躲开，静态陷阱的瞄准点兼容缺少实体碰撞体的模型。弹道尾迹使用正式开火特效的加法火星材质，与无人机脱离后独立飞行和回收。
- 隔离 Play Mode 使用正式敌人预制体验证了动画开火、站定命中、开火后横移闪避、掩体中途拦截、无实体碰撞体的陷阱受击，以及无人机销毁后已发炮弹继续飞行。预览和测试记录位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/HurricaneDrone/CannonFlight/final/`。

## 爆破机器狗 Bomb Hound（2026-12-19）

- 玩法和数值见 [BombHound.md](design/BombHound.md)。`MonsterSpeciesCatalog.BombHound` 默认 60 生命、9 m/s。用 `BombHoundAuthoring.Build` 生成 `Assets/Resources/BombHound.prefab`，模型、调色贴图与材质在 `Assets/Models/BombHound/`。独立双弹筒、机身和四组三段腿由 `BombHoundGait` 按实际位移驱动。
- `EnemySpawnPoint.CreateEnemy` 为机器狗采用兵种速度并排除通用近战。`MonsterPathFollower.InterceptGroundStep` 在每帧起点与每段实际移动前调用 `BombHoundEnemy`，在首次接近到 2 m 时立即引爆。按根节点到玩家脚底或可攻击地面陷阱最近接触点的三维距离计伤，5 m 内由 100 线性递减至 0。自爆按 Despawned 结算，提前击杀不爆，抵达核心沿用地面漏怪规则。
- 雷鸣工厂 `IsBombHoundWave` 规定第 7 波左路、第 12 波右路和第 15 波左上路各替换 1 名普通兵。用 `UpdateFacilityWaves` 写入场景，保持 15 波 1000 只。Play Mode 通过 33 项战斗与预制体检查、9 项正式出怪口与路线检查。探针位于工程外，未人工打完整局。源文件、预览与验证记录归档于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/BombHound/versions/v000001/`。

## 雷鸣工厂正面双隧道（2026-12-19）

- 正式场景 `Assets/Scenes/DOUBLE_LAYER_FACILITY.unity` 通过 `DoubleLayerFacilityAuthoring.BuildAndPreview` 重建。两份 `double-layer-facility.json` 同步维护出生位置、坡面采样节点、路标和厂界分隔。专用生成器保留 `exterior-yard-slab` 的 ID 与外包尺寸，用分块地坪和焊接路面网格补足开槽。外围布景由 `.Peripheral.cs` 裁地、保留中央接驳，并将格栅后的箱涵并入原五个纯渲染分区。
- 两条边路 X = ±24。Z = -86 至 -95 下沉 1.5 米，Z = -104 开洞，新出怪口 Z = -107，格栅 Z = -114，远景端 Z = -148。公路下方的箱涵净高 5 米，洞口局部净高 5.4 米。`Ground Road -1.5` 开放 176 个格子，坡面禁放。战斗网格通过 `MonsterPathGrid.SurfaceStrip` 读取两条纵断面，地面怪在低处平段按实际高度选靶，跨坡的追击回到任务路线。
- Unity 扫掠实测正面六条货运分支 240.53–275.66 米。七个地面入口的布防覆盖合计 4440 / 4752 格（93.4%）。正式 FPS 胶囊双向通过两条隧道且无法穿过格栅。隔离 Play Mode 中，两侧第一波各 8 只由新口出洞、上坡并抵达厂内 T 字口，验证左卷帘关门受击和再开、洞顶遮挡、洞内近战与脱战回线。方案与验收范围见 [雷鸣工厂正面双隧道实施方案](level/雷鸣工厂正面双隧道实施方案.md)。
- 四个定向更新入口均通过。前排高台墙格实放火焰喷射器，天桥吊板实放喉灯，两者在 Play Mode 均触发并命中。备份、预览、覆盖率和验证日志已归档到 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/versions/v000027/`。临时探针及其 meta 已移出 Assets，最终重载校验通过。人工仍可复核小地图、明暗交界、跳跃和钩爪绕行、前空防御观感。

## 雷鸣工厂常规怪物扩波（2026-12-19）

- 正式入口仅雷鸣工厂。改前场景 10 波共 271 只，改后为 15 波共 1000 只（地面 908、空中 92）。总数逐波为 24、34、32、48、42、56、60、54、78、92、76、96、106、88、114。前 6 波共 236 只地面怪，第 7 波前空单侧依次刷 2 只飓风，沿用存档记录逐局轮换。第 8 波前空双侧启用，第 9 波加入后方短矛。
- `DoubleLayerFacilityAuthoring.Gameplay.cs` 的 `ConfigureFacilityEntranceWaves` 供全量生成与 `UpdateFacilityWaves` 共用。两份 `double-layer-facility.json` 都提供 11 个入口的前三波，通用地图设置仍为 3 波。每入口保留 1.5 秒刷怪间隔、30 秒开局、14 次 45 秒波间等待。第 15 波清场后进入 20 秒准备期，由中路单独生成 1 名 TF-04。昼夜进度按 15 波推进。
- Unity 已保存、重载正式场景并通过 `ValidateSavedScene`，校验 15 波总数、入口配置、混刷和飞行航线。隔离全量生成与定向更新的 165 条入口波次相同。加速 Play Mode 核对了 1000 只实刷与结算、首飞两侧轮换、按 G 提前呼叫和独立 Boss 胜负分支。试配难度与帧时间待人工实测。备份与验证日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/wave-count-optimization/`。

## 雷鸣工厂正面天桥端框与楼梯重接（2026-12-19）

- 本节取代此前楼梯整体外移方案。保留原桥面、三组地面和吊板网格、1.19 × 8 m 延长段与两侧走道。`AfterThunderSet.BuildBridge(shared)` 使纵梁从 |X|=27.89 的翼端节点连续接至端横梁内面，消除 0.11 m 断缝。两侧斜撑逐跨连接，端部加中柱、横梁、回折扶手及斜撑。
- 两份 `double-layer-facility.json` 同步。左右上平台 |X|=29.19…30.39、顶面 7.98 m，下平台 |X|=38…40、顶面 2 m，与前后高台齐边。每侧 30 块踏板，31 个等高升段，水平跨度 7.61 m，高差 5.98 m，坡角 38.16°。两道栏杆距走面 1.10/0.59 m。斜梁中心在坡线下方 0.44 m，平台底梁向内接至 |X|=29.06 的端横梁外面。
- 用 `DoubleLayerFacilityAuthoring.UpdateFacilityFrontDefensePlatforms` 同步天桥和楼梯。仅更新天桥预制体不会重设 MapForge 楼梯。新增 `FACILITY_FRONT_BRIDGE_JOINTS_PASS` 检查四处接缝与斜撑端点，`FACILITY_FLANK_FLIGHT_PASS` 检查逐阶踏步、斜梁、走面和扶手。场景保存与 `RenderPreview` 重载校验通过，FPS 胶囊完成双侧楼梯、绕行与全桥往返。预览 37–39 为两侧梯段、框架和平台，归档于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/versions/v000025/`。未人工 Play Mode 或打包。

## 雷鸣工厂正面天桥衔接延长段加宽（仅加宽，不外移）（2026-12-19）

- 问题与方案：楼梯顶端退让后，1.19 m × 2 m 的 `Landing Apron Deck` 只能把玩家送进 4 m 宽的陷阱网格带。保持楼梯（外移量 1.2 m）、三套平台地面网格（64/32/32 格）、三套吊板天花板网格、三块平台的位置/长度与整体布局全部不变，仅把左右衔接延长段在前后方向加宽为 8 m（Z=-64…-56，与桥面加宽段外缘齐平）；长度仍为 1.19 m（X=±28…±29.19），不向外加长也不外移。
- `AfterThunderSet.BuildBridge(shared)`：`Landing Apron Deck` 尺寸改为 (1.19, .36, 8)；侧护栏 `Apron Guard/Stringer/Channel` 改到 Z=±3.89/±3.76 外缘，`Apron Rail` 立柱在 X=±29.08；外端 X=±29.08 加端护栏 `Apron End Guard/Stringer/Channel/Rail`（仅封住 Z=±(0.89…3.89)，中央保留 1.78 m 开口对接 2 m 宽楼梯平台）；新增 6 根 `Apron Outrigger` 托梁。删除侧平台外端 `Wing End Guard/Stringer/Channel/Rail`（每侧 4 组、共 16 个部件），平台外端 8 m 宽全部向延长段敞开。
- `DoubleLayerFacilityAuthoring.FrontBridge.cs`：碰撞盒同步——`Landing Apron Deck *` 改为 1.19×8 m，`Apron Front/Rear Guardrail *` 移到 Z=±3.89，新增 4 个 `Apron End Guardrail *` 并移除 4 个 `Wing End Guardrail *`（碰撞盒总数仍为 46）；校验补充延长段 8 m 宽、1.19 m 长与中心位置不变、双轴镜像（`Apron End *`、`Apron Outrigger` 等）及旧平台端护栏必须不存在；新增 `FACILITY_FRONT_BRIDGE_APRON_SIDESTEP_PASS left|right` 校验延长段 Z 满 8 m、网格带（|Z|<2 m）外侧到走道边缘的侧移走廊、x=±28 交界无护栏阻挡且甲板高 7.98 m；`ValidateFrontBridgePlatformWalks` 增加「楼梯平台→延长段→侧移→2 m 走道」往返路线。
- 结果：玩家下楼梯后可在延长段内沿前后方向水平移动到网格带之外（Z=-64…-62 或 -58…-56），直接进入前后 2 m 走道，不必经过任何陷阱格；网格、平台、吊板、楼梯与整体布局均未移动。`UpdateFacilityFrontBridge`、`ValidateSavedScene`、`RenderPreview` 在 Unity 6000.6.12f1 批处理通过（PANEL/PLATFORM/STAIR_SETBACK/APRON_SIDESTEP/WALK/FLANK_ACCESS/CROSSING/PASS）；新预览 `35-front-bridge-apron-widened.png`、`36-front-bridge-aprons-overview.png`，备份/日志/预览副本位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/front-bridge-platform/apron-widen/`。未重新完整 Build，未人工 Play Mode。

## 雷鸣工厂正面天桥中路平台（2026-12-19）

- `AfterThunderSet.BuildBridge(shared)` 在正面天桥中路吊板（`Front Bridge Trap Panels/middle`，16×4 m，X=-8…8、Z=-62…-58、厚 0.12 m、底面 Y=6.98，与平台同投影）上方把 56 m 天桥中部展宽：顶面 Y=8.10 的 16×4 m 平台位于 Z=-62…-58，前后各保留 2 m 连续走道（外缘 Z=-64/-56，护栏中心 Z=±3.89），四个 45° 喇叭口在 X=±11 接回原 2 m 桥面。展宽段原护栏/纵梁/斜撑拆为外侧两段，新增翼侧与斜段护栏、立柱、格构和悬挑梁，几何关于 Z=-60 前后镜像。`AfterThunderSetAuthoring.UpdateFrontBridgePrefab` 每次重建：按名称+位置复用旧部件、克隆基础部件补齐新部件、删除过期部件并刷新 `appliedAppearance`。
- `DoubleLayerFacilityAuthoring.FrontBridge.cs` 在 `Front Bridge Walkway Collision` 下配置分段护栏、平台/走道/喇叭口碰撞盒，并新增 `Front Bridge Middle Platform/TrapPlacementGrid_front-bridge-platform` 平台地面陷阱网格：16 列×4 行 1 m 格全部开启（高度 8.12，`SurfaceKind.Platform`，可放 45 个 2×2 地面陷阱落位）。`Gameplay.cs` 将该网格排除在防区 pad 计数之外；`TrapPlacementGridEditor.ValidateTrapGrids` 对高出地面走道 1.5 m 以上的网格不再统计走道占用与地面重叠。
- `ValidateFrontBridgePlatform`（`FACILITY_FRONT_BRIDGE_PLATFORM_PASS`）校验平台/前后 2 m 走道/喇叭口镜像、64 格支撑与放置；`ValidateFrontBridgePlatformWalks`（`FACILITY_FRONT_BRIDGE_PLATFORM_WALK_PASS`）用正式 FPS 胶囊走通前后走道、喇叭口和平台往返，既有全桥与楼梯通行（`FACILITY_FRONT_BRIDGE_CROSSING_PASS`、`FACILITY_FLANK_ACCESS_PASS`）保持通过。
- 下方中路吊板同步加长到 4 米：仍为 16 米宽 × 0.12 米厚、中心 (0, 7.04, -60)、材质与父级连接不变，天花板网格由 16×2（32 格、8 个 2×2 位）变为 16×4（64 格、16 个 2×2 位）；左右桥底板仍为 8×2、2 米深，场内三块路口吊板逐项对比改前备份未变。`FACILITY_FRONT_BRIDGE_PANEL_PASS` 现在输出 `left/right depth=2m grid=8x2 capacity=4`、`middle depth=4m grid=16x4 capacity=16`。
- `UpdateFacilityFrontBridge`、`ValidateSavedScene`、`RenderPreview` 在 Unity 6000.6.12f1 批处理通过；新预览 `29-front-bridge-platform.png`、`30-front-bridge-platform-walkway.png`、`31-front-bridge-ceiling-panel.png`，备份、日志和预览副本位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/front-bridge-platform/`。未重新执行完整 `Build`，未进行人工 Play Mode。
## 雷鸣工厂正面天桥楼梯顶端退让（不移动网格）（2026-12-19）

- 问题与方案：左右 8×4 平台陷阱网格外缘在 X=±28，原楼梯顶端平台内缘在 X=±27.99，楼梯口紧贴最外侧陷阱格。保持三套地面陷阱网格（位置/掩码/尺寸逐项同改前）、三块平台与三块吊板不动；将左右 `exterior-flank-access-{left,right}-*` 整套楼梯组件（各 74 个：顶部平台、护栏/栏杆、30 级踏步、斜梁/扶手、走面、支撑柱，以及底部 crosswalk 平台、栏杆、立柱与支柱）沿 X 轴整体外移 1.2 m（左 -1.2、右 +1.2），全部尺寸、旋转与相对关系不变。两份地图源（`Assets/Editor/MapForge/MapSources/double-layer-facility.json` 与 `C:/MapForge/wwwroot/examples/double-layer-facility.json`）同步且 SHA256 一致（仅 148 个对象的 position.x 变化）；底部 crosswalk 外挑至 X=±41.0，仍由原钢支柱落地支撑，并与两侧高台在 X 向保留 1.445 m 搭接。
- `AfterThunderSet.BuildBridge(shared)` 在 X=±28…±29.19 新增 1.19 m × 2 m 的楼梯衔接平台 `Landing Apron Deck`（顶面 Y=7.98，与楼梯平台齐平）及 `Apron Guard/Stringer/Channel/Rail`，沿 Z=±0.89 连接桥端护栏与楼梯平台护栏。`FrontBridge.cs` 新增 6 个衔接平台/护栏碰撞盒（共 46 个），扩展镜像/尺寸/衔接校验与 `FACILITY_FRONT_BRIDGE_STAIR_SETBACK_PASS left/right clearance=1.19m`（距最外陷阱格 1.19 m，阈值 ≥1 m；所有楼梯组件不得越过衔接平台外沿）；三套平台网格仍为 64+32+32=128 格、21/45/21 个 2×2 落位。
- `FrontDefense.cs` 的 `ValidateFlankAccess` 改按衔接平台外沿（X=±29.19）检查楼梯顶端接合，允许底部 crosswalk 随楼梯外移并校验其与高台 X 向搭接 ≥1 m；`ValidateFrontBridgePlatformWalks` 增加经衔接平台到外移后楼梯平台（X=±29.77）的往返；`UpdateFacilityFrontDefensePlatforms` 开始时重建天桥预制体。
- Unity 6000.6.12f1 批处理 `UpdateFacilityFrontDefensePlatforms`、`ValidateSavedScene`、`RenderPreview` 通过（含三段 PANEL/PLATFORM_PASS、SETBACK_PASS、PLATFORM_WALK_PASS、FLANK_ACCESS_PASS、FRONT_BRIDGE_CROSSING_PASS、DEFENSE_STAIRS_PASS、DOUBLE_LAYER_FACILITY_VALIDATION_PASS）；新预览 `34-front-bridge-stair-setback.png`，备份/日志/预览副本位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/front-bridge-platform/stair-setback/`。未重新完整 Build、未人工 Play Mode。

## 雷鸣工厂正面天桥三平台与吊板（2026-12-19）

- `AfterThunderSet.BuildBridge(shared)` 在正面 56 m 天桥的中路与左右两侧生成三块抬高平台（顶面 Y=8.10、距桥面 0.12 m、前后贯穿 Z=-62…-58 共 4 m 宽）：中路 16×4 m（X=-8…8），左右各 8×4 m（X=-28…-20 与 X=20…28）。每块平台前后各保留 2 m 连续走道（外缘 Z=-64/-56，护栏中心 Z=±3.89）。中路平台四角由 45° 喇叭口在 X=±11 接回 2 m 桥面；两侧平台仅内侧各两个 45° 喇叭口在 X=±17 接回 2 m 桥面，外侧 X=±28 设 3 m 端护栏，中央留 1.78 m 开口对着楼梯平台。几何关于 Z=-60 前后镜像、关于 X=0 左右镜像。原护栏/纵梁/桁架缩至 X=±11…±17 两段（各 6 m），新增两侧翼护栏/立柱/格构/悬挑梁与端部构件；原桥面（Footway）、双墩、墩基与悬挑膝撑未改。`AfterThunderSetAuthoring.UpdateFrontBridgePrefab` 仍每次重建：按名称+位置复用旧部件、克隆基础部件补齐新部件、删除过期部件并刷新 `appliedAppearance`。
- `DoubleLayerFacilityAuthoring.FrontBridge.cs` 在 `Front Bridge Walkway Collision` 下配置 40 个分段护栏/平台/走道/喇叭口碰撞盒（`Platform Deck Left/Middle/Right`、`Wing Deck Front/Rear *`、`Wing End Guardrail *`、`Wing Flare *` 等）；分组改名 `Front Bridge Trap Platforms`，内含三套平台地面陷阱网格 `TrapPlacementGrid_front-bridge-platform[-left|-right]`：中路 16×4（64 格，45 个 2×2 落位），左右各 8×4（32 格，21 个 2×2 落位），全部 `SurfaceKind.Platform`、高度 8.12。`Gameplay.cs` 按前缀排除三套平台网格；`TrapPlacementGridEditor.ValidateTrapGrids` 对高出地面走道 1.5 m 以上的网格不再统计走道占用与地面重叠。
- 下方三块吊板（`Front Bridge Trap Panels/left|middle|right`）全部改为沿道路方向深 4 m（Z=-62…-58）：宽仍为 8/16/8 m、厚 0.12 m、中心 X=-24/0/24（Y=7.04，Z=-60）、材质与父级/支撑盒挂接不变；天花板网格自动为 8×4、16×4、8×4（2×2 容量 8/16/8）。场内三块路口吊板与楼梯/平台道具逐项对比改前备份未变。`FACILITY_FRONT_BRIDGE_PANEL_PASS` 输出三段 `depth=4m` 及对应 `grid=…x4`。
- `ValidateFrontBridgePlatform`（`FACILITY_FRONT_BRIDGE_PLATFORM_PASS left|middle|right`）校验三平台尺寸、前后 2 m 走道、八个喇叭口、双轴镜像、40 个碰撞盒、128 格支撑与落位；`ValidateFrontBridgePlatformWalks`（`FACILITY_FRONT_BRIDGE_PLATFORM_WALK_PASS`）用正式 FPS 胶囊走通三平台、前后走道、全部喇叭口及两侧经端部开口到楼梯平台的往返；既有全桥、楼梯与两侧平台通行（`FACILITY_FRONT_BRIDGE_CROSSING_PASS`、`FACILITY_FLANK_ACCESS_PASS`）保持通过。
- `UpdateFacilityFrontBridge`、`ValidateSavedScene`、`RenderPreview` 在 Unity 6000.6.12f1 批处理通过；预览 `29/30/31/32-front-bridge-*.png` 与 `33-front-bridge-left-platform.png`，备份、日志和预览副本位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/front-bridge-platform/`。未重新执行完整 `Build`，未进行人工 Play Mode。

## 雷鸣工厂中路前方栏杆让位楼梯与右侧镜像护栏

- 中路左缘（X=-8.22）的 AfterThunder 共享护栏 `Lane/Rail/01`（`Assets/Models/FacilityPeriphery/AfterThunder/Lane-Rail-01.prefab` 实例，挂 `M3`）原沿 Z=-100.21…-84.21，与左侧前方高台楼梯（Z=-84.75…-81.85）重叠约 0.5 m；现沿中路向前（-Z，朝外场）平移 1.0 m 至根部 z=-78.58，护栏 Z=-101.22…-85.22，与楼梯净距约 0.47 m。
- 在场景根级新增右侧镜像护栏 `Center Lane Railing Right`：同预制体、同尺寸，绕 Y 轴旋转 180°，根部 z=-107.83，几何中心与左侧关于 X=0 对称（X=+8.22，Z=-93.21）。
- 两根护栏实例各有独立的非触发 `BoxCollider`（center (-8.22,0.545,-14.625)，size (0.12,1.09,15.85) 本地坐标）；共享预制体保持纯渲染不加入碰撞体，避免触发 AfterThunder 布景纯渲染校验。AfterThunder 清单 `after-thunder-bindings.json` 中 `Lane/Rail/01` 的 `localPosition.z` 同步改为 -1.0，场景 `AfterThunderScenery` 条目位置同步为 (0,0,-78.58)。
- `DoubleLayerFacilityAuthoring.ValidateSavedScene` 通过（含 AFTER_THUNDER_SCENERY_CONSISTENCY_PASS、8/8 楼梯校验、DOUBLE_LAYER_FACILITY_VALIDATION_PASS）；专项校验 `CENTER_LANE_RAILING_PASS` 通过并完成重开预览。编辑脚本、备份、日志与预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CenterLaneRailing\`。

## 雷鸣工厂正面八高台地面楼梯

- 前方（外侧排 `exterior-{defense,flank-platform}-{left,right}-outer`，Z=-82…-62）四座高台在远离厂房门的 -Z 面（Z=-82）各加一组下到外场地面的楼梯；后方（内侧排 `*-inner`，Z=-58…-38）四座高台在靠近厂房门的 +Z 面（Z=-38）各加一组下到门前地坪的楼梯。每座一组共 8 组，楼梯净宽 11.92 m 与高台等宽：10 级踢面 ×0.20 m、9 级可见踏步深 0.30 m（水平投影 2.70 m，坡度 36.53°）。不可见平滑坡面碰撞体顶面在两端分别精确接 Y=2.00 台面与 Y=0 地面，两侧各设斜梁、上下两道黄色护栏（高出坡面 1.04 / 0.51 m，带碰撞）及上下端立柱；楼梯长 2.70 m，前方组落在 Z=-84.7…-82，后方组落在 Z=-38…-35.3。
- 源图新增 160 个 `exterior-platform-stair-{center-left,center-right,flank-left,flank-right}-{inner,outer}-*` 对象（20 件/组：walk-surface、tread-01…09、stringer-{inner,outer}、{inner,outer}-rail-{upper,mid}、{inner,outer}-post-{top,bottom}，tag `defense-stair`），对象总数 2,386→2,546；Unity 源图与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` SHA256 一致（`154c5805a87daddc8beda14ce795be344454efd345259a118203578a632f73c2`）。
- 为让后方两座外侧高台（`flank-*-inner`）楼梯落在净空地坪，将 `apron-edge--1`、`apron-edge-1` 两段 1.2 m 高路缘从 z=-40…-30 截短为 z=-35.3…-30（中心 z=-32.65、长 5.3 m），保留门前剩余路缘；楼梯不碰其余任何实体。既有地面装饰带 `exterior-crosswalk`（28 mm 高、无碰撞）从 4 组后方楼梯脚下穿过，属地面画线、不参与碰撞。后方楼梯底端距厂房门约 6.4 m，不遮挡三扇门；前方 4 组楼梯位于外场空地，不碰天桥、通道、车道与路缘。
- `DoubleLayerFacilityAuthoring.FrontDefense.cs` 增加 `PlatformStairPrefix`，把楼梯前缀与 `apron-edge*` 纳入 `IsFrontDefenseGeometry`（`UpdateFacilityFrontDefensePlatforms` 定向生成/更新）；新增 `ValidateDefenseStairs` 并在 `ValidateExteriorPlayerMovement` 中调用：校验楼梯宽度=高台、坡面朝向与角度、台面/坡中/地面接缝射线、部件足迹、与其它源对象渲染器/碰撞体严格不相交（1 cm 容差），并用正式 FPSPlayer 胶囊体沿 3 条车道往返上下全部 8 组楼梯。`RenderPreview` 新增 `25-front-platform-stairs.png`、`26-rear-platform-stairs.png`、`27-front-platform-stair-player.png`、`28-rear-platform-stair-player.png`。
- `UpdateFacilityFrontDefensePlatforms` 与保存重载校验通过：8/8 `FACILITY_DEFENSE_STAIR_PASS`、`FACILITY_DEFENSE_STAIRS_PASS`、`DOUBLE_LAYER_FACILITY_VALIDATION_PASS`，既有 57 套陷阱网格、通道、货运、钩爪区域校验均通过。逐项对比改前备份场景：57 个 `TrapPlacementGrid` 组件与 `MonsterPathGrid` 字节一致；2,386 个既有源标记中仅 2 段 `apron-edge` 路缘变更，其余变换与名称不变。未进行人工 Play Mode。预览、脚本、改前备份与日志归档于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000024\`。
- 新增 160 个楼梯节点引用的新材质位于 `Assets/MapForgeMaterials/7FA9C5E3B9E1E19AFD707E7E/`（160 个 `.mat` 及 `.meta`，需随场景一并纳入版本库）。生成脚本：`v000024\build-defense-platform-stairs.py`。

## 雷鸣工厂正面内侧高台通道

- 正面中路两侧的内侧高台（`exterior-defense-{left,right}-{outer,inner}`）各新增一条 2.45 米宽钢制通道 `exterior-platform-access-*`，跨过同侧前后高台之间 Z=-62 至 -58 的间隔。通道顶面 Y=2 米，靠中路一侧布置（距路缘 0.2 米），通道两侧均为通长护栏（无楼梯开口），四角设钢支撑；布置为外侧高台通道关于边路中线镜像后的位置。
- `exterior-platform-access-*` 同步维护在 Unity 源图和 `C:\MapForge\wwwroot\examples\double-layer-facility.json`（SHA256 一致），定向应用入口仍是 `DoubleLayerFacilityAuthoring.UpdateFacilityFrontDefensePlatforms`（`IsFrontDefenseGeometry` 纳入该前缀）。前缀不采用 `exterior-defense-` 开头，避免被 `IsCenterRoadPlatform` 当作高台统计。
- `DoubleLayerFacilityAuthoring.FrontDefense.cs` 新增 `ValidateDefenseAccess`：校验通道与前后高台顶面、Z 向搭接和朝路边缘距离、两侧护栏，并用正式 FPSPlayer 胶囊体沿通道中线及 ±0.65 米共三条线走通往返路线。
- Unity 定向更新与保存重载校验通过（含两侧 `FACILITY_DEFENSE_ACCESS_PASS`、既有外侧通道/货运净空/陷阱网格/钩爪区域校验）；`RenderPreview` 生成新预览。未进行人工 Play Mode。预览、脚本、日志与改前备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000023\`。

## 雷鸣工厂前方八个高台边缘钩爪区域

- 前方八个 2 米高台（`exterior-defense-{left,right}-{outer,inner}` 与 `exterior-flank-platform-{left,right}-{outer,inner}`）的顶面四周边缘均可挂钩。`GrappleZone` 新增 `perimeter` 模式：挂点吸附在顶面内缩 0.12 米的矩形边缘环上，`minimumPullLift` 为 0.6 米；原有线段挂点逻辑不变。
- `DoubleLayerFacilityAuthoring.Grapple.cs` 在 `ConfigureGrappleZones` 末尾统一配置并校验八个高台区域，完整重建、定向安装正面检修窗和 `MapForge/Update Facility Grapple Zones` 共用；全场共 56 个钩爪区域（45 段栏杆 + 3 段前梁 + 8 个高台）。
- Unity 保存重载校验通过；编辑器用正式 `FPSPlayer` 胶囊参数与 `PlayerGrappleController` 判定逻辑实测，8 个高台各 4 条边从地面 2.5 米外均可锁定、牵引并落到台面（32/32）。探针已移出 `Assets`，报告在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\GrappleSystem\front-platforms\`。未进行人工 Play Mode。

## 雷鸣工厂外侧高台与天桥楼梯

- 正面左右各一条 2.45 米宽的钢制通道，跨过同侧前后高台之间 Z=-62 至 -58 的间隔。通道顶面 Y=2 米，每侧从通道内侧接一段 2 米宽、30 级的楼梯，经上端平台接到 Y=7.98 米的天桥桥面。
- `exterior-flank-access-*` 同步维护在 Unity 源图和 `C:\MapForge\wwwroot\examples\double-layer-facility.json`，定向应用入口是 `DoubleLayerFacilityAuthoring.UpdateFacilityFrontDefensePlatforms`。`ConfigureFrontBridgeTrapPanels` 同时按桥面渲染边界配置承重和侧护栏碰撞，完整生成与布景重绑复用它。
- Unity 保存重载验证通过。使用正式 FPSPlayer 碰撞体走通两侧前后高台、四座高台与桥头之间的往返路线，以及全桥和两端楼梯的联通路线。既有货运净空和陷阱网格校验通过。未进行人工 Play Mode。预览和备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000022\`。

## 雷鸣工厂正面外侧高台与防空通道

- 以边路中线 X=±24 米为对称轴，新增四块 `exterior-flank-platform-*`。高台中心 X=±34.04 米，纵向和对应的内侧高台对齐，尺寸 11.92 × 20 米、顶面 Y=2 米。每座新增高台的顶面布置 12×20 个开放陷阱格，朝道路的立面布置 20×2 个开放墙格。
- 两座防空台中心从 X=±36、Z=-64 移到 X=±49、Z=-60，外场地坪拓宽到 112 米。每座防空台以两条 2.5 米宽带护栏的缓坡分别接通同侧两座高台，保留通往地面的入口坡道和钩爪挂点。Unity 源图与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 内容一致。
- `MapForge/Update Facility Front Defense Platforms` 定向更新正式场景，完整生成器复用同一份地图源和陷阱网格规则。Unity 保存重载验证通过，覆盖镜像布局、玩家碰撞体双向通过四条连接通道和两条入口坡道、三路怪物通行宽度、陷阱放置和防空覆盖。预览和改前备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000021\`。

## 雷鸣工厂正面三路怪物通行宽度

- `DoubleLayerFacilityAuthoring.Gameplay.cs` 生成正面外场怪物网格时，复用 `GroundRoads.cs` 的道路宽度与地面支撑、净空判定。按从左到右，三路同地面陷阱网格共用 X=-28 至 -20、-8 至 8、20 至 28 三组边界，格距 1 米。
- 出生区和门槛的陷阱掩码继续独立控制放置权限。正式场景本次只更新 `MonsterPathGrid.openCells`。`ValidateFrontGroundRoadWidths` 逐格校验外场道路，原厂内道路校验继续检查各入口到货运坡道的寻路。

## 雷鸣工厂正面天桥陷阱板

- 正面天桥从 47 米延长到 56 米，桥面和纵向构件的投影对齐左右路外缘 X=±28 米。桥中线按 1 米路网格对齐到 Z=-60，沿用原双墩。共享外观使用 `Bridge-Structure-01.prefab` 和《雷霆之后》的 M5 绑定，`MapForge/Update Facility Front Bridge` 可定向更新。
- `DoubleLayerFacilityAuthoring.FrontBridge.cs` 从地图的车道边线定位桥底三块实体平板，统一厚 0.12 米、中心 Z=-60、底面高 6.98 米并沿用 `FacilityCeilingPanel.mat`：2026-12-19 起三块均沿道路方向深 4 米（Z=-62…-58），宽度仍为 8/16/8 米，天花板网格分别为 8×4、16×4、8×4（与上方各自平台同投影；左右两块原为 8×2、2 米深）。三块吊板仍分别挂于 `Front Bridge Trap Panels/left|middle|right`，中心不变；厂房内三块路口吊板保持原尺寸。完整生成和布景重绑复用平板配置与 `CeilingTrapGridAuthoring`。
- Unity 保存重载通过桥跨、路网格线、货运净空和布防网格校验。编辑器逐个位点使用玩家放置射线（2×2 米「扼喉之灯」容量左/中/右为 4、16、4 个）。预览与备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000020\`。

## 雷鸣工厂中路外场高台

- `exterior-defense-{left,right}-{outer,inner}` 替换原中路两侧八块地面布防区及其旧标记。四块高台各宽 11.92 米、长 20 米，顶面 Y=2，横向从 |X|=8 延伸至 |X|=19.92，外缘距两侧车道黄线靠高台的一边 5 毫米。纵向覆盖 Z=-82 至 -62 和 -58 至 -38，中间 4 米间隔由《雷霆之后》的既有天桥双墩分隔。Unity 源图与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 内容一致。
- `DoubleLayerFacilityAuthoring.RoadsideWalls.cs` 从高台实体碰撞体生成 8 套长边墙面网格，每套 20×2 个一米格。内侧朝中路，外侧分别朝左右路。正门原六块黄色墙面挡板由这组网格取代。高台顶面的放置高度从实体上表面取样。现有关卡用 `DoubleLayerFacilityAuthoring.UpdateFacilityRoadsideWallPanels` 定向更新，完整 Build 也从同一地图源和墙格生成器构建。
- Unity 定向更新与重新加载校验通过，覆盖三路货运几何净空、320 个墙格支撑及各个 2×2 火焰喷射器起点。预览实际安装了正式火焰喷射器。俯视、桥墩分隔、实装图和改前备份见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000017\`。未进行人工 Play Mode 或全量重建验收。
- 拓宽版 `v000018` 通过相同的场景重载校验，并对比场景序列化结果。四个高台顶面网格之外的 23 套水平网格位置和开格掩码一致，共 8308 个开放格。地坪层的 4376 个开放格均与高台实体投影无交叠。比对结果及新版预览见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000018\`。
- `v000019` 将四套顶面网格按路网格距对齐为各 12×20 个开放格，朝边路侧外缘超出高台 8 厘米，每个格心仍由台面支撑。`DoubleLayerFacilityAuthoring.UpdateFacilityCenterRoadPlatformGrids` 就地重配四套网格，完整生成复用同一网格配置。保存重载校验、最外列哨戒炮实装预览、其余 23 套水平网格前后对比均通过。预览与备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000019\`。

## EM-07 定向 EMP 无人履带车

- 游戏预制体在 `Assets/Resources/EmpCrawler.prefab`，含 250 生命、命中盒、地面寻路和 `EmpCrawlerCombat`。车头朝本地 +Z，原点在履带接地面中心，待机首帧长 6.005 米、宽 3.018 米、高 3.896 米。雷鸣工厂第 8 波中路混刷 1 辆，移速 2.13 米/秒，出怪口跳过通用近战控制。
- `MonsterPathFollower` 记录真正发生位移的帧。`EmpCrawlerCombat` 只在行进时从朝向前方 180°、直线距离 10 米内锁定最近陷阱。子对象 Animator 的 `Moving` 控制扫描和行驶，`Fire` 触发 3.2 秒发射动作。约第 1.53 秒从 `EmitterSocket` 向锁定落点释放游戏投射特效，冷却自释放起计 10 秒。
- `EmpTrapField` 命中后生成半径暂定 4 米的蓝色透明球与动画电流，持续 5 秒。使用陷阱登记表判定球内落位，影响持续期间进入范围的陷阱。`TrapInstance.IsOperational` 统一停用陷阱，`TrapEmpTint` 临时替换模型材质，重叠场全部离开后还原原材质和原工作判定。
- 运行 `EmpCrawlerAuthoring.Build` 或「Tools > 塔防 > 重建 EM-07 定向 EMP 履带车」重建预制体、材质和控制器。`EmpCrawlerAuthoring.BuildAndIntegrate` 同步雷鸣工厂波次。`EmpCrawlerAuthoring.Validate` 检查战斗绑定、模型尺寸、朝向、接地、扫描、履带循环和发射复位。`DOUBLE_LAYER_FACILITY_VALIDATION_PASS` 和 `FACILITY_EM07_WAVE_UPDATED` 已通过。
- Blender 源、生成脚本、预览视频、Unity 关键帧和验证日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\EmpCrawler\versions\v000001\`。Unity 编辑器离屏采样已验证 Idle → Drive → EMP → Drive → Idle，临时预览脚本已移出工程。单个蒙皮网格约 10.36 万三角面，尚未做批量同屏性能验证。
- 隔离 Play Mode 的 15 项 EMP 断言通过，覆盖索敌距离和半圆边界、静止门槛、发射动画、命中与球内判定、5 秒计时、重叠恢复和连发冷却。临时探针已移出工程。命中、持续电流和恢复预览及日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\EmpCrawler\gameplay-20261219-131310\`。

## TF-04 A-8 防空导弹

- `TF04AirMissileAuthoring.Attach` 随 `TF04FoundryBossAuthoring.BuildPrefab` 绑定遥控站 `BossMANPADS_Left/Right_70mmSocket` 各四个筒口。菜单「Tools > 塔防 > 重建 TF-04 防空导弹与挂点」可单独更新。模型、蒙皮、材质、四段空间音效和四个预制体在 `Assets/Models/ThunderFoundryBoss/AirMissile/`。
- 实战由 `TF04AirMissileEffects` 在 Boss 存活、解除保护并结束登场后启动。以 Boss 根节点为中心，在 50 米三维球内优先锁定最近的存活陷阱飞行物。同一目标在同一时刻只分配给一枚拦截弹。八个槽位从各自发射时起独立冷却 5 秒，可同时拦截不同目标。
- 可拦截的我方陷阱飞行物继承 `TrapAirborneProjectile`，当前由双联导弹的 `MissileProjectile` 接入。实战拦截弹追踪运动目标，进入 1 米引信范围时对锁定目标造成 5 点伤害。默认 5 点生命的陷阱导弹被击落后复用无伤空爆与在途计数回收。拦截弹撞到沿途实体也会空爆。
- Play Mode 下等登场结束，从 Boss 上 `TF04AirMissileEffects` 组件菜单预览左右发射。`FireLeft(Vector3)` 和 `FireRight(Vector3)` 沿用指定世界点的声光预览，各侧循环选筒。复用 `TF04EntranceWake` 补尾烟、`TF04GroundMissileBurst` 管理瞬时声光。
- 正式预制体的隔离 Play Mode 验证覆盖保护期与演出门控、50 米边界、八槽独立冷却、单目标分配、掩体和手动预览。按 0.02 秒步进，两批槽位的实测再发间隔均为 5.020 秒，100 米/秒的陷阱导弹在飞行 0.160 秒时被击落。日志和已移出的临时探针位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\AirMissileCombat\`。正式关卡人工试玩待验。
- 正式预制体隔离 Play Mode 验证通过，覆盖登场门控、八筒定位与轮换、延迟点火、尾焰与尾烟、空间声源绑定、暂停、指定点空爆、翻滚破片、八发撞墙和清理。测试探针已移出 Assets。模型源、预制体备份、日志和带音效的正常速度与慢放预览见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000028\`。视频按帧混入原始音效，正式关卡人工试听待验。

## TF-04 实战双挂机炮

- `TF04CannonEffects` 在 Boss 存活、解除保护且结束登场后，攻击脚底距 Boss 三维直线距离 60 米以内的存活玩家。每轮左炮先发、左右交替各 5 发，发间 0.1 秒，本轮末发到下轮首发 5 秒。离开范围或死亡会中断当前轮次，冷却从上一发起算。
- 实战每发以玩家脚底上方 1 米为瞄准中心，在垂直于瞄准线的圆盘内独立采样偏差。散布半径为炮口到瞄准点距离的 2.5%，最小 0.85 米。曳光与命中判定共用散布后的射线，跳过 Boss 自身，首个碰撞体属于玩家时扣 20 点。登场和菜单预览沿用原有声光节奏。
- 正式预制体的隔离 Play Mode 验证覆盖 60 米边界、左右交替、掩体、登场保护、暂停续射和出圈中断。按 0.02 秒步进实测发间 0.100 秒、轮间 5.000 秒。探针已移出 `Assets/`，日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\CannonCombat\`。
- 三种武器的散布使用正式首领预制体和静止测试胶囊进行了隔离 Play Mode 验证。每组 64 发，迫击炮和榴弹分别打空 36、41 发，机炮在 10 米和 55 米分别打空 45、58 发。机炮被墙挡住或射线打空时均不扣血。迫击炮手动预览落点不变，榴弹出圈后的散布中心验证通过。临时探针已移出 `Assets/`，随后常规编译和《雷霆之后》时间线校验通过。日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\WeaponDispersion\`。

## TF-04 实战榴弹发射器

- `TF04GrenadeLauncherEffects` 沿用正式首领预制体的遥控站炮口和声光资源。TF-04 存活、解除保护并完成登场后，玩家脚底进入距首领根节点 40 米的三维范围即可触发。每轮 5 发，发间隔 0.2 秒，第五发到下一轮首发至少 10 秒。每发在玩家脚底周围 3.5 米水平圆盘内独立采样落点。玩家中途出圈时，本轮余弹继续以最后一个有效的脚底位置为散布中心。
- `TF04GrenadeRound` 独立飞行，撞到实体或抵达目标点时起爆。伤害按玩家当前脚底到爆心的三维距离计算，爆心 20 点、1 米处 10 点、2 米及以外为 0。`Fire()` 和 `Explode()` 继续供手动声光预览调用。
- 正式首领预制体的炮口和声光引用已核对。移出临时探针后，Unity 编译及《雷霆之后》双场景预检通过。Play Mode 探针在初始化测试玩家时遇到空引用，发射和伤害尚待实测。日志与探针保存在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\GrenadeCombat-20261218-200938-520\`。

## TF-04 实战烟雾弹

- `EnemyHealth.ApplyWeaponDamage` 在实际扣血后通知 `TF04SmokeGrenadeEffects`。存活且已交还战斗控制的 TF-04 第一次受到玩家武器伤害即可触发齐射，车首和车尾共四个烟雾弹筒口各发一枚。每轮从发射时刻冷却 20 秒，冷却内命中不排队。陷阱伤害不会触发。
- 车首弹落在 Boss 前方、车尾弹落在后方。`TF04SmokeGrenadeFlight` 独立完成飞行，落地时播放短促爆烟，持续烟幕于落地 5 秒后回收。`TF04SmokeGrenadeEffectsAuthoring` 在重建预制体时绑定四个模型筒口。
- 隔离 Play Mode 使用正式预制体和枪械射线验证了四筒同帧发射、同帧多弹丸去重、伤害来源筛选和 Boss 被击毁后在途弹落地。按 0.02 秒步进测得落地后 5.020 秒清除烟幕、两轮发射间隔 20.020 秒。探针已移出 `Assets/`，日志见 `C:/Users/ASUS/Desktop/陷阱素材文件夹/ThunderFoundryBoss/SmokeVolley-20261218-181057/`。

## TF-04 实战迫击炮

- `TF04MortarEffects` 在 Boss 存活、解除保护且结束登场后，按车体朝向锁定前方 180°、水平距离 20 米且相对高度差不超过 20 米内的玩家。左右炮口各自从成功发射时冷却 5 秒，两个槽位均可用时同时发射。
- `TF04MortarEffects` 用发射时的玩家脚底作为散布中心，两个炮口各自在 8 米水平圆盘内采样。`TF04MortarShot` 沿抛物线飞向该落点，按爆心到玩家当前脚底的三维距离结算伤害，爆心 100 点，5 米处为 0 点，中间线性衰减。`FireLeft`、`FireRight` 和 `Explode` 是声光预览入口。
- 隔离 Play Mode 使用正式首领预制体验证扇形及上下高度边界、登场门控、两个槽位的独立冷却，以及爆心、2.5 米与 5 米处分别造成 100、50、0 点伤害。探针已移出 `Assets/`，验证日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\MortarCombat\`。正式关卡实战试玩待验。

## TF-04 炮塔双侧 AG-8 对地导弹

- `TF04GroundMissileAuthoring.Attach` 接在 `TF04FoundryBossAuthoring.BuildPrefab`。按正式模型 `MissilePod_L/R_178mmSocket` 的渲染边界定位两组各四个筒口，挂点跟随炮塔。菜单「Tools > 塔防 > 重建 TF-04 对地导弹与挂点」仅重建导弹资源并更新首领预制体。定稿资源位于 `Assets/Models/ThunderFoundryBoss/GroundMissile/`。
- `TF04GroundMissileEffects` 在首领存活且完成登场后，按车体朝向选择前方 180°、水平 50 米、相对车体高度差 ±20 米内可被敌人攻击的陷阱。优先选高台或架高拦截道路，同优先级选水平距离最近者。左右交替发射，最短发射间隔 0.42 秒，8 个槽位分别在发射后冷却 10 秒。`FireLeft(Vector3)` 和 `FireRight(Vector3)` 仍可手动预览。
- `TF04GroundMissile` 脱筒后平飞 5 米，再沿拟合曲线爬升并近垂直俯冲。按轨迹长度以 100 米/秒推进并逐段扫掠实体。碰撞以撞点为爆心，5 米球内按三维距离从 100 点线性衰减，直接命中的陷阱按 100 点结算。落点陷阱提前消失时继续下探实体表面。
- 作战弹体默认 5 点生命，借用 `EnemyHealth`、空中目标标记和实体命中盒供玩家武器与防空陷阱瞄准。拦截播放空爆并移除飞行体，不结算地面伤害，不参与波次或击杀奖励。发射、命中和尾烟继续使用现有正式资源。
- `PhalanxTurretRig` 以模型实际炮管方向为零位，在各自父节点坐标中计算方位与俯仰。隔离 Play Mode 用正式首领预制体验证了选靶边界、八槽冷却、暂停续飞、碰撞和衰减、高台直击，以及玩家枪械、方阵和双联防空拦截。日志及移出的探针位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\GroundMissileCombat\`。正式关卡实战试玩待验。

## TF-04 实战电磁炮

- `TF04LanceEffects` 在 Boss 存活且登场结束后，以车体朝向为准，在前方 180°、水平 20 米内选最近的可被敌人攻击的陷阱。高台和架高拦截道路网格不参与选靶，保留炮口净空检查。炮塔和炮管持续跟踪当前最近目标，对准且充能完成后发射。
- 每轮两发。首发使用原有充能时长，轮内第二发充能 1 秒，第二发到下轮首发至少 20 秒。充能可在冷却尾段开始，射击时没有有效目标则等到重新取得目标。过场与菜单预览的 `Fire` 只播放声光。
- `TF04LanceShell` 按游戏时间每秒飞行 2000 米，每帧比较最早进入陷阱锚点 2 米球的距离与实体撞击距离。最远 500 米。爆点 10 米球内按三维距离线性衰减，陷阱走 TakeDamageFrom，玩家按脚底上方 1 米结算。弹芯、余迹、放电弧和冲击环复用炮轨材质，火球、破片和爆声复用迫击炮爆炸。
- 正式预制体的隔离 Play Mode 验证覆盖 20 米边界、身后、高台、架高道路、不可攻击陷阱、最近目标摧毁后转火与过场门控。在 0.02 秒步进下实测发间 1.000 秒、轮间 20.020 秒。探针已移出 `Assets/`，日志在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/ThunderFoundryBoss/LanceCombat-20261218-173935/`。

## 《雷霆之后》B6 电磁炮发射

- 正式和独立预览共用 `AfterThunder.playable`。B6 从 B5 的末帧机位、45° 视野和 1.24 米焦距侧移，移镜曲线有三个关键帧。`AfterThunderSequence` 在 24 秒启动充能，27.1 秒满充，27.2 秒调用一次 `TF04LanceEffects.Fire(world)`，由演出根清理炮效。发射只做演出，29 秒交还和原路线不变。分镜共 17 个事件，新增 `lanceFire`。
- Unity 独立预览 201 帧分段和 900 帧全片采集、跨发射帧中断清理及双场景绑定预检通过。分段与全片路径记录在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinematicWorkflow\B6-lance-20261218\验收.md`。未做人工试听及正式关卡实战复录。

## 雷鸣工厂正面卷帘门与道路对齐

- 正门从左到右覆盖 8、16、8 个 1 米道路格。付费卷帘的关闭碰撞体使用道路宽度，帘片每侧超出道路边界 2 厘米，与导轨搭接。源地图的墙边、门楣、门柱和旧滚轮同步调整，墙体开口每侧留 2 厘米安装间隙，左右门可通过原 8 米货运代理。
- `DoubleLayerFacilityAuthoring.Shutters.cs` 复用地面道路半宽。定向更新入口 `MapForge/Update Facility Security Shutters` 从源图同步正面门洞并重绑《雷霆之后》的两处墙面锚点。Unity 和 MapForge 两份地图源一致，完整重建复用同一组宽度。
- 正式场景重载和内存完整重建均通过货运路线、布防网格和演出绑定校验。Unity 编辑器逐格验证 32 个道路格在开启时畅通、关闭时被卷帘阻挡，并渲染两种状态。未进行人工 Play Mode 试玩。备份及预览归档在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000016\`。

## 2026-12-18 雷鸣工厂二楼正面检修挑台

- 正式场景第 2、5、8 跨改为 2.4 × 3.155 米常开检修口，外挑 2 米，踏面宽 4 米并接到二楼 6.40 米走面。原内栏切为四段，通长外窗台挂点改为三个可落脚的前梁，沿用两侧防空平台挂点。前梁以 0.70 米最小上抬量避过梁沿，钩爪扫掠时在脚底留间隙。
- `DoubleLayerFacilityAuthoring.FrontWindows.cs` 维护定向安装、栏杆和碰撞，完整重建使用同一入口。MapForge 增量移动中门时重算对应栏段。`FacilityFrontWindowsLayout` 同时供 `AfterThunderSet.BuildFacade` 和共享高窗预制体使用，独立布景采用同一资源与四段内栏。
- 编辑器用正式玩家胶囊及钩爪逻辑验证 27 组起钩、落脚和进出二楼。游戏 hitscan 检测复核各台前方 2、4、8 米，两翼可补射中台贴墙位置。保存场景改造前后 48 套布防格逐格相同，完整重建中四套侧路网格高度仅有约 0.00000006 米浮点差。正式关与 TF-04 测试关绑定预检通过。
- 独立布景实播中门和两处爆点，爆点各回调一次（约 11.004 和 12.434 秒），画面已复核。未进行人工键鼠实射或试听。备份、定稿、预览和日志归档在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000015\`。

## 2026-12-18 雷鸣工厂可付费卷帘门

- 正式场景的 `Facility Security Shutters` 包含正面 3 扇、二层后方 2 扇、泵房与车间各 2 扇门。每扇门内外各一个带 E 标识的开关。默认靠近 2.5 米按 E 花 25 金币，生命值 300，最长关闭 15 秒，破门或超时后自动开启并独立冷却 30 秒。数值在各门的 `FacilityShutter` 上调整。青绿、红、黄灯分别表示可用、已关闭和冷却。
- `TrapPlacementController` 处理附近开关优先级和提示，放置时 E 仍用于旋转。扣款走 `EconomyManager`，开新局重置。关闭时启用实体碰撞，`MonsterPathFollower` 逐段限制地面移动，`GroundEnemyCombat` 复用近战伤害和间隔，独立行为的地面单位每秒撞击 15 点。开门后沿原路继续，空中路线不受影响。
- `DoubleLayerFacilityAuthoring.Shutters.cs` 和 `.ShutterParts.cs` 维护安装和外观，定向更新入口为 `MapForge/Update Facility Security Shutters`。完整重建也安装，设施增量同步时跟随门楣位置。共享网格和材质在 `Assets/Models/FacilityShutter`，永久碰撞沿用地图原门柱，避免影响二层道路布防格。
- Play Mode 自动测试使用虚拟键盘触发 18 个开关，验证扣费、余额不足、放置模式、9 扇门阻挡与受击、五只怪合力破门、到时放行、冷却复用和换局重置。移除探针后重载正式场景，货运路线及 48 套陷阱网格校验通过。未做人工实机试玩。备份、预览、定稿和验证日志见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000014\`。

## 2026-12-18 雷鸣工厂东西侧道路墙面陷阱挡板对齐

- 东西两侧外场坡道的 4 块墙面陷阱挡板移到 `z=-25/-11`，沿 `z=-18` 的现有道路对称布置。`DoubleLayerFacilityAuthoring.RoadsideWalls.cs` 复用侧路中心线和宽度，按坡道碰撞体定位底座高度。挡板及其每块 4×2 格的墙面网格一起移动。
- 正式场景重载通过两侧货运路线及 48 套陷阱网格校验。编辑器实装西侧喷火器并渲染两侧预览。未进行人工 Play Mode 验收。备份、定稿及预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000013\`。

## 2026-12-18 雷鸣工厂正面挡板钩爪区域

- 正式场景在高窗下的外侧挡板顶沿新增 `Front Facade Grapple Zone`。`DoubleLayerFacilityAuthoring.Grapple.cs` 从外侧窗台计算连续挂点，长 71.7 米、高 7.67 米，位于中门锚点下。设施完整重建安装高窗后再生成挂点，`MapForge/Update Facility Grapple Zones` 可定向更新。正面两侧防空平台的挂点仍可用，全场共 46 个区域。
- Unity 编辑器用正式玩家胶囊参数和运行时钩爪方法验证广场 7 个位置均可锁定、牵引和落到挡板顶端。重开场景通过货运路线和 48 套布防网格校验。未进行人工 Play Mode 操作。日志和探针归档在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GrappleSystem\facade-top\`。

## 2026-12-18 《雷霆之后》接入方案第 15 步（正式切换）

- 正式 `DOUBLE_LAYER_FACILITY` 的 `After Thunder Director` 默认 `AfterThunder`，仅配置中路 TF-04。回退时把 `AfterThunderBindings.Selected Version` 保存为 `Legacy` 并重开该局。`RefreshAfterThunderFacilityScene`、设施专用重建和调用该重建的 MapForge 全量入口都沿用保存值。测试关、独立预览、地图源和 Timeline 保留原配置。
- Unity 分别以 `AfterThunder`、`Legacy` 刷新与重建，重开后均保留所选版本。48 套布防网格逐格导出和 13 个 M1–M6 共享实例清单哈希一致。Win64 以场景保存配置跑两局新版，均生成一只首领、16 项回调各一次、在 8.62 米交还，再以 3.20 m/s 继续前进。两局分别确认一次击杀奖励和一次真实抵达扣血。单独保存 `Legacy` 的 Win64 包完整播完旧登场，新导演零回调。
- 人工音画和实体操作十波采用用户确认，Win64 自动复验用探针加速常规波并清怪，准备和登场按正常速度运行。按用户指示豁免性能放行条件，本轮未复测。移出探针及 meta 后，双场景绑定、地图校验和正式 Win64 构建通过。归档位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000012\` 和 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000025\`。原始日志、正式构建及测试证据位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinematicWorkflow\step15-20261218\`。本轮停在第 15 步。

## 2026-12-18 《雷霆之后》第 14 步问题修复

- 正式关在单只 TF-04 的 `AfterThunder` 候选对局使用 `AfterThunderTransition`。`GameFlowManager` 在 20 秒准备期逐帧请求尚未加载的音频，倒计时归零和 G 共用一次转场。`WaveManager.StartBossBattle` 仅从 `Preparing` 切入，全黑跨过一帧再沿原流程生成真身。`AfterThunderPlayback` 在黑屏准备演出实例及 Timeline 图，渐亮结束后才从第 0 帧采样，沿用同一份 `AfterThunderControl` 输入快照。
- 性能 A/B/C 在隔离 Win64 构建测量。A 使用原撤回事务移除 13 个 M1–M6 实例，C 仅清除 B 的 153 个高窗固定件合批标记。六轮交错、每机位预热 8 秒和采样 18 秒，B/A 三机位 P95 配对增幅中位数 +2.74%、−2.83%、+7.39%，C/A 为 +0.89%、+0.11%、+6.45%。二层仍高于 5%，进入单组隔离。正式场景磁盘版号为 `Legacy`。原始帧间隔和本轮其他证据单独保存在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinematicWorkflow\step14-fix-20261218\`。
- 二层开发 Player 证实 M4 隐藏渲染的 P95 为 3.563 ms，前后两次对照为 3.672／3.659 ms。试把装卸区 30 个固定钢件按东西两段合成两个网格。试验件可构建，48 套网格和 13 个布景实例清单哈希与基线一致。直接替换该预制体触发 `Interior/Trim/01` 的已安装外观签名保护，阻断撤回基线。本轮已恢复 M4 源码及资源，保留试验件。继续此方案需在副本经正式撤回、更新资源、重新应用，验证完再重采独立布景。
- B1/B2/B6 采样 FOV 为 46°／56°／32°，实渲前原先统一被写回 80°。`AfterThunderView` 在独占机位采样及 URP 渲染前应用原导演镜位和镜头参数。夜间同分辨率三帧的位姿、角度及 FOV 渲染前后差为零，B2 的避栏位移随原曲线。对照组选两盏无阴影补光 `Moon rim`、`Deck bounce`，接入正式和预览共用采样，只在 15–29 秒启用。开发入口 G 触发转场、全黑跨帧生成、从第零帧播放与 27 秒停止恢复通过。新补光全片录制、完整转场矩阵、人工试听和实体键鼠十波仍待验，第 14 步尚待放行。
- 移出临时探针和 meta 后，`PreflightAfterThunder` 的正式和测试关均返回 `OK`，`ValidateSavedScene` 返回 `DOUBLE_LAYER_FACILITY_VALIDATION_PASS`。日志分别为本轮证据目录下的 `final-preflight.log` 和 `final-map.log`。

## 2026-12-18 雷鸣工厂正面钩爪换位

- 二层正面防坠栏 `2f-front-edge-rail` 位于高窗下的通长挡板后方，已移除该栏的 `GrappleZone`。正式场景的正面挂点改为前广场左右防空平台靠中央空地的两段实体栏杆（`exterior-aa-left-rail-5.8` 和 `exterior-aa-right-rail--5.8`）。`DoubleLayerFacilityAuthoring.Grapple.cs` 统一维护完整重建、定向更新和校验，当前共 45 段。
- 场景重载后通过货运路线和 48 套陷阱网格校验。编辑器探针使用正式 `FPSPlayer` 的胶囊参数和运行时钩爪方法，验证旧位置无法挂钩，两侧各三个接近角度均可牵引、落到栏顶并走上平台。探针已移出 `Assets`，截图和日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GrappleSystem\front-facade\`。未进行人工 Play Mode 操作。

## 雷鸣工厂开发者跳波工具

- 在 Unity Play Mode 开始正式 `DOUBLE_LAYER_FACILITY` 对局后，选择 `Tools > Alpha Striker > 开发者工具 > 跳过前 10 波，进入 Boss 等待`。开局和常规波进行中均可用。跳转完成各出怪口的常规波次，清理存活的常规波敌人，并进入正式 Boss 准备倒计时（当前配置为 20 秒）。Boss 登场后沿用现有演出与胜负结算。
- 菜单入口为 `Assets/Editor/Facility/FacilityDevelopmentMenu.cs`，编辑器专用运行逻辑在 `GameFlowManager`。跳波保留当前金币与核心血量，跳过的波次无奖励，使用过跳波的本局免写战绩与战略资源。
- 正式场景的两局 Play Mode 验证覆盖开局和出怪后跳转。两局 11 个出怪口均到达 10/10，第二局清理 5 个在场敌人。两局均完整等待 20 秒后只生成一只 TF-04，触发登场演出，并验证跳波局失败时战绩与战略资源不写入。临时探针已移出 `Assets`。

## 2026-12-18 《雷霆之后》接入方案第 14 步（已执行，放行待验）

- 正式 `DOUBLE_LAYER_FACILITY` 保持 `Legacy`。候选在隔离 Win64 Player 从菜单连续进入两局，11 个入口按正式配置走完十波并正常等待 20 秒。探针使用伤害接口清怪并加速常规波。单一 TF-04 全片交接 8.62 米、恢复速度 3.20 m/s、约 24 秒触发首枚烟雾弹。第一局击杀奖励 10 一次且核心 30，第二局把核心设为 10 后让首领真实抵达，扣血和失败结算各一次。Legacy 冷启动、1280×800 和 12 fps 跨 16 项回调通过。
- `TrapSlotHUD` 和 `DroneHUD` 遵循 `BossEntranceCinematicState`，修复陷阱快捷栏在 LateUpdate 重开画布。新版 Player 复录逐帧检查快捷栏，交还后恢复。测试关刷新入口排除 `front-wall-1/2` 的静态合批，保留局部墙面预检。真实测试关 30 秒、8.620 米、继续到 14.682 米和血量 1000→975 通过，注入失效时 Legacy 单独接管。
- 建造菜单入口先关闭菜单再保存游戏光标，交还恢复锁定。正对、背门、二层、远端、瞄准、无人机和建造菜单入口均复验通过，共 13 项控制与中断检查。12、25 秒各自验证暂停续播、强制停止、换局及卸载，恢复此前控件状态并清理临时对象和音轨。
- 正式与独立布景 13 个共享实例的预制体 GUID 及局部变换一致。48 套布防格改前改后逐格导出完全相同。探针和 meta 移出后，正式地图验证及 Win64 最终构建通过。双场景批处理预检补跑通过，正式雷鸣工厂为 `Legacy`，TF-04 测试关为 `AfterThunder`，两个场景均返回 `OK`，Unity 退出码为 0。日志见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000010.wip\preflight-clean.log`。独立、正式各录制 30 fps／900 帧，16 个回调各一次，两套原始音轨尾差均 -5.33 ms。空场与满防镜头、四足落地、首领从吊灯下通过、交还后分段走查吊灯／桥／二层背面／中路两侧均有证据。
- 用正式撤回事务从副本移除 M1–M6 作为性能基线，同机同画质测量。初测门区 P95 7.730→8.688 ms（+12.4%）。`AfterThunderSetAuthoring.BatchClerestoryFrames` 为共享高窗的 153 个不透明固定件启用静态合批，保留玻璃、灯具和两处爆点的渲染行为。三机位交错复测 +27.3%／+12.9%／+7.4%，仍超过 5% 首轮预算。保留原始截图、每轮帧时、内存及灯光统计。
- 验收在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000010.wip\验收.md`，双音轨对照和问题清单在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000023.wip\`，原始输出在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinematicWorkflow\step14-20261218\`。正式 B 段首领偏暗，人工全片审看、试听及实体键鼠十波待验。下一步 15 需先完成放行，本轮止于 14。

## 2026-12-18 《雷霆之后》接入方案第 13 步（通过，下一步 14）

- `DoubleLayerFacilityAuthoring.BuildFacilityFromSource` 在外围生成后调用 `BindAfterThunder` 和清单 `SyncApproved` 试装 M1–M6，保留已保存的版本选择。首领、地面道路、挂墙板、外围、夜景及导演刷新共用 `RebindApprovedAfterThunder`。`ValidateSavedScene` 只读检查已验收对象、引用和锚点。重建既有中部布防台时沿用 152 列网格，翼区和两块已更新的前侧布防台仍用完整网格。副本两次重建后 48 套网格逐格相同。
- `MapForgeLiveSync.Facility.cs` 在通用写入前为雷鸣工厂分流。既有中门、外墙和中路所列锚点可纯平移，先检查修订 ID 与字段，再原位应用、重绑和复核货运及布防，失败恢复内存场景。源内容一致的全量修订交给设施专用重建，内容有差异时按方案核对两处源的 SHA256 后重新发送。其他地图沿用原同步路径。新版镜头 A 随中门坐标系，B1–B6 取真实路线的里程和切向。
- 证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000009\step13\`。副本 13 个共享实例、八个定向入口、五次收件成功与十次预期拒绝、独立布景重采和移动版真实首领全片均已验证。正式仍 `Legacy`，场景、地图源、独立布景和 Timeline 文件无差异。下一步 14，尚未执行自然十波、Player、性能及人工音画验收。

## 2026-12-18 《雷霆之后》接入方案第 10–12 步（M4–M6 通过，下一步 13）

- 正式关与独立布景共用 M4 的两面分段装卸区饰面、M5 的 47 米栈桥和 M6 的警示灯座。两墩落地 X=±17.7 米，原外墩由内侧悬挑代替。现有锅炉房、烟囱及远景生成逻辑复用。累计 13 个装入实例、36 条去向。每批经副本试装、锚点反测、撤回和正式重复应用零写入。地图源、测试关和 Timeline 无改动。正式默认 `Legacy`。
- `FacilityNightLighting.Fixtures` 从场景共享组绑定吊灯主电路和备用警示灯、屋顶灯、安全灯，警示灯的昼夜旋转及演出扫光同属一个控制器。`TF04FoundryBossAuthoring.BuildPrefab` 将共享附件及原遥控站引用接入 `Walking Rig`。导演采样头灯和充能条，炮效与音源复用 `TF04LanceEffects`。29 秒关头灯并复位遥控站，停止与中断时复位演出反光及电路交接。
- 证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000008\`。背门冷暖、通行、抓钩、核心视线、地面及天花放置、货运净空、前侧空中航线、空场/满防机位、昼夜停复电和 25 秒暂停/停止已验。正式每轮 16 个定帧回调各一次，独立布景 900 个时间点、停止和重播通过。未执行第 13 步重建/实时增量接入、第 14 步自然十波、Player、性能及人工试听。

## 2026-12-17 《雷霆之后》接入方案第 07–09 步（M1–M3 通过，下一步 10）

- 正式关 `DOUBLE_LAYER_FACILITY` 与独立布景 `AfterThunderStage` 共用 `Assets/Models/FacilityPeriphery/AfterThunder` 内 9 套预制体，清单 M1/M2/M3 分别安装 2/5/3 个实例。仍由同步工具按批应用、验证、重绑和撤回。M1–M3 重复应用零写入，副本撤回恢复同机位截图。门组移动时吊灯、门组饰面和 A 机位随门，墙面爆点随各自墙体。中路组随真实路线。移除必需墙体时报具体 ID。玩法签名、48 套布防格、Timeline、地图源和测试关保持一致，正式默认 `Legacy`，本次停在 09。
- 吊灯枢轴设在 6.95 米，±26° 扫掠最低点 4.948 米。演出通过 Renderer PropertyBlock 驱动灯罩反光并在交还复位。M2 饰面用 `bindingPath` 绑定指定可见面、`hitPath` 绑定接触点，配对试装、保存和撤回。两爆点坐标分别为 (12,4.608,-30.034)、(-12,3.712,-30.034)，第 330、373 帧触发。A 段由共用采样逻辑将机位移到平台前方的中路，满铺 16 台已展开屏障发生器时门口与两爆点仍可见。高窗采用薄外壳和背框，实色部分对齐二层原护栏高度。
- M3 护栏沿路外移到 X=-8.22 米，烘焙三组路面网格并独立绑定两个炉渣节点。近景来自按真实路线里程定位的 S/H。B2 调整低机位横移以保留护栏前景。8,820 个开放地面格均不与护栏重叠，正式试播四足落地、地面放置预览、三台展开的西侧墙面喷火器下的 B6 和交还恢复均通过。验收、精确帧截图、备份与已移出探针在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000007\`。未执行 Player 构建、自然十波通关和人工试听。

## 2026-12-17 《雷霆之后》接入方案第 06 步（样件通过，下一步 07）

- 编辑器入口为 `Tools > Alpha Striker > 雷霆之后 > 场景物体同步`（`Assets/Editor/AfterThunderSetAuthoring*.cs`）。清单为 `Assets/Editor/MapForge/MapSources/after-thunder-bindings.json`，当前登记项均为 `Planned`。比较读取地图源和已保存场景的 ID、Renderer 及材质，支持生成组与稳定子路径。会写入的 `Approved` 行先在临时预览场景试装，正式或测试关的 `After Thunder Scenery/M1–M6` 与 `MapForgeWorld` 同级。场景组件 `AfterThunderScenery` 保存实装对象和原 Renderer、材质、导演引用；应用、重绑、撤回在内存与重开场景后复核玩法签名并保留改前备份。
- `AfterThunderStage.Build` 从正式场景采样，保存地图 ID、相对路径及 Renderer 序号，合入已应用且勾选给预览的共享件，排除相应旧外观。`AfterThunderPreview` 保留共享根并绑定导演字段。共享吊灯枢轴接入时才跳过旧吊灯生成。锚点取实际门槛和中路，近景用停步里程加 12.20 米，各中路分支须在该处一致。两墙点沿用现有墙面挂点定位。
- 雷鸣工厂副本 `front-wall-2` 同形着色样件实测应用 1、重复 0、重绑 1、撤回 1，另验同一旧件复用不生成实例。缺锚点、重复键、重复认领旧 Renderer、手工移动实例均拦截且零写入。独立布景副本重采、同 GUID 和共享材质、撤回回采原件均通过；正式关前后机位 PNG 哈希相同（撤回对照），48 套陷阱格和玩法签名一致。证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000006.wip\` 与 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000021.wip\`。临时探针和对应 `.meta` 已归到前者。正式地图、测试关、独立布景及 Timeline 文件哈希一致，默认 `Legacy`。第 07 步再提取正式共享吊灯。

## 2026-12-17 《雷霆之后》接入方案第 05 步（通过，未进入 06）

- 第 05 步（P2 镜头/输入/声音/环境/中断清理与正式地图显式试播）已通过。新增 `Assets/Scripts/TowerDefense/AfterThunder/AfterThunderControl.cs`（+`.meta`，GUID `b6e9da9825b79e5469a2665993651e66`）：正式演出期间接管实际视角来源（有效无人机优先，其次 KINEMATION 玩家、旧版玩家、通用活动相机；无人机相机失效先 `DroneControlSession.Exit()` 回玩家视角）、监听器（只保留活动视角一个）、`PlayerInput`、光标、音频暂停、游戏 HUD Canvas（排除 `GameStartMenuView`/暂停 Canvas）、随机闪电与转头。转头只由 `AfterThunderControl.Tick` 在 `BossEntranceCinematicState.AllowsLook` 且光标锁定时读鼠标增量：KINEMATION 反射更新 `FPSPlayer._lookInput.y` 并直接转玩家根/臂根，复用 `playerSettings.sensitivity`（正式关 0.5）；旧版用私有 `pitch/mouseSensitivity/maximumLookAngle/cameraPivot`；无人机调用 `DroneCameraController.ApplyCinematicLook`（0.12，非 kinematic Rigidbody 用 `MoveRotation`，并同步内部 pitch）。`Restore` 幂等逐项 try/catch 恢复全部状态。
- `BossEntranceCinematicState` 扩展为 `BossEntranceCinematicPhase { None, LookOnly, Exclusive }` + `AllowsLook/ExclusiveCamera/BeginLookOnly/BeginExclusive/End`，`IsPlaying` 仍是旧版直接赋值兼容的总门控（直接赋值时 Phase=None）。`AfterThunderSequence` 在非预览模式 7/15 秒 Take 后 `BeginExclusive`，13/29 秒 Release/HandBack 后 `BeginLookOnly`。`AfterThunderPlayback.Preflight` 新增关键项：活动视角 AudioListener 启用、场景有 PlayerInput；缺项 `Disarm` 旧版接管。`FinishTake` 统一处理自然结束、导演停止、组件禁用/销毁、换局 `EconomyManager.RunStarted`、结算 `GameFlowManager.ResultChanged`、首领非存活 `EnemyInstance.Resolved`：先显示真身（12 秒前中断也立即可见）、解除保护、恢复烟雾弹，再 `player.ResetTake`（Sequence 逐项 try/catch 恢复灯光/材质/遥控站/充能/后处理/相机父级与 FOV）、`view.Unbind`、`control.Restore`、释放认领与 `End()`；`AfterThunderSound.Cue` 对缺失音频返回 null，缺配音不阻断。
- 输入门控：`PlayerSprintAimBridge` 演出中结束 override/CancelAim；`FPSHitscanShooter.Update/FireHitscan` 丢弃弹药差并拒绝结算；`FPSPackagePlayerMotion.LateUpdate` 清缓冲跳跃；`PlayerGrappleController` 释放牵引并禁技能/HUD；`PlayerWeaponCategorySwitcher` 禁换枪；`DroneControlSession.Update` 演出中复位速度并禁用 `QuadcopterFlightController`/`DroneCameraController` 但保留 State/相机/监听器；`PlayerObserverMode`、`LadderClimbing` 停更；`TrapSelectionMenu` 演出中关闭且不响应 N；`TrapPlacementController` 退出放置并忽略输入，`TrapPlacementProjectionGunController` 不消费键鼠。IMGUI HUD 在 `EconomyHUD/GrappleHUD/HipFireCrosshairUI/PlayerDamageDirectionUI/GameEventFeedbackUI/WeaponScopeSight/TacticalPingHUD/MiniMapUI/TrapHealthBarUI/WaveStatusUI/TrapPlacementController.OnGUI` 的 IsPlaying 入口隐藏；`GameStartMenu`/菜单视图未改，暂停菜单始终优先。
- 环境：`FacilityLightning` 新增 `SuspendForCinematic/ResumeAfterCinematic`（`hold` 期间 `LateUpdate`/`Strike` 不调度，清 pending、停随机雷声源、清 flash；恢复重抽间隔不立即落雷，幂等）；新版不调用 `TriggerPowerOutage/TriggerCinematicPowerOutage`，已有停电按 `Time.timeAsDouble` 正常复电。`FacilityNightLighting*` 未改。
- 验证：正式地图 `DOUBLE_LAYER_FACILITY` 仅在 Play Mode 内存把 `selectedVersion` 设 `AfterThunder`（磁盘仍 `Legacy`，场景/资产零 diff），探针把波次标记完成并缩短准备后真实生成 TF-04。最终代码 `step05-full` 通过：30 秒全片、转头 0–7/13–15/29–30 秒按灵敏度生效（Δ80→yaw+40°、Δ-30→pitch+15°、Δ-60→yaw-30°、Δ40→yaw+20°），W/N/4/鼠标左右键被拦（位移 0、弹药 17→17、无菜单/布防），7–13 与 15–29 秒独占注入鼠标不转，13/29 秒复位 pos/angle/fov 差均 0.0000，12/25 秒附近及开场暂停冻结导演并暂停音频、暂停 Canvas 保持启用、恢复后时间连续，30 秒清理后 `phaseState=None protected=False speed=3.20 chargeStopped=True stationRestored=True lightningHold=False audioPaused=False cursor=Locked/False listeners=1 inputEnabled=True`，继续走 10.083→14.957 m、伤害 1000→975；随机闪电挂起/恢复通过。中断：12.221 秒 `director.Stop`（同时预置 4 秒停电于 t=4.624 演出中复电、提前显示真身并继续走）、25.116 秒禁用组件、25.101 秒 `BeginRun` 换局、25.103 秒注入 Victory 结算、25.107 秒场景重载卸载均清理/恢复通过。无人机来源 `source=Drone` 保持、转头 yaw+9.6°/pitch+3.6°、位置冻结、结束后仍 Drone 且控制恢复；无人机相机失效回退 `KinematicPlayer`。缺 `PlayerInput`、禁用活动 AudioListener 两轮均只播旧版；内存置空 `support/secondWave/wind` 仍播到 8.217 秒无异常；不覆盖开关的旧版默认 `LEGACY_DEFAULT_OK`。回归 `AfterThunderStep02.Validate`、`VerifyAfterThunderStep03`、`PreflightAfterThunder`、`ValidateSavedScene`（含货运/11 入口/48 套网格）、独立预览 `AfterThunderLive`（`AUTO_OK last=30.000 look=True fov=80 elapsed=29.28 REPLAY_OK`）全通过。临时探针 `AfterThunderStep05Inspect/Probe.cs` 已移至 `...\v000020.wip\step05\probes`，`Assets/Editor` 无测试源码，`Assets/_Recovery` 已清理。证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip\step05\`（`验收.md`、`step05-*.result/.log`、`preview-regress.*`、`regress-*.log`、`git-status.txt`、`git-diff-stat.txt`）。未执行：Player/EXE、自然十波+20 秒准备通关（属 14）、实体键鼠/听感/像素截图、抓钩/爬梯等个别边界单独用例。正式默认值仍 `Legacy`，下一步 06（P3 物体清单/差异/按批应用/重绑/撤回工具）。

## 2026-12-17 《雷霆之后》接入方案 01–04 步（04 已通过，未进入 05）

- 第 01 步（P0 基线）已完成：`Assets/Editor/Cinematics/AfterThunderBaseline.cs` 的 `AlphaStriker.Cinematics.AfterThunderBaseline.Capture` 通过（`AFTER_THUNDER_BASELINE_PASS`），在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip` 产出 `anchors-facility.csv`、`gameplay-baseline.txt`（11 个出怪口、10 波、1 核心、48 个陷阱网格）、`preview-stage-baseline.csv`、`timeline-baseline.txt`（8 段 A/B1–B6/C 的起止与曲线）、`timeline-dependencies.txt`、`object-destinations.csv`（M1–M6 去向初表与预览专用排除项）；`backup\` 保存正式场景、测试关、首领预制体、独立布景、Timeline、音频和地图源恢复点。本次未重采旧登场/独立新版画面，沿用 v000015.wip 已有预览。
- 第 02 步已通过（2026-12-17 复验）。`Assets/Models/ThunderFoundryBoss/AfterThunder/` 保存原 GUID 的 Timeline、Audio 和原位更新的定义。运行时入口为 `Assets/Scripts/TowerDefense/AfterThunder/AfterThunderPlayer.cs`。混合器按所属导演取播放器，由同一份 `AfterThunderSequence.Sample` 驱动镜头、对焦、灯光、冲击、碎屑和音频。取消全局 PreviewEvaluator。独立预览由 `Assets/Editor/Cinematics/AfterThunderPreview.cs` 注入替身、机位、两墙和事件，预览输入与原版造型生成仅在编辑器编译。缺可选布景时链声取中门，停止时恢复借用对象，仅销毁本次创建的对象。
- `AlphaStriker.Cinematics.AfterThunderStep02.BuildPlayer` 先核对 01 基线，构建时临时预载定义，结束恢复设置并检查入包资源。Win64 构建 0 错误，无 UnityEditor 程序集引用。直接起播、分段、重播、四处复位和 23.5 秒跳转通过。全片与 v000019.wip 对照 900 帧连续、16 个事件零帧差。探针移出后 `AfterThunderStep02.Validate` 通过。证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip\step02-recheck`。未主观试听，未在 EXE 或正式关卡触发演出。第 03 步记录见下条。
- 第 03 步（P2 场景绑定）已通过（2026-12-17 复验）。`Assets/Editor/Facility/DoubleLayerFacilityAuthoring.AfterThunder.cs`（原 `AfterThunderSceneSetup.cs` 已并入，按方案 §2.2）提供 `RefreshAfterThunderTestScene`、`RefreshAfterThunderFacilityScene`、`PreflightAfterThunder`、`VerifyAfterThunderStep03`，以及可供第 13 步复用的 `BindAfterThunder`、`ValidateAfterThunderScene`。`AfterThunderBindings` 保存 `selectedVersion`（正式 `Legacy`、测试关 `AfterThunder`）、导演、定义、中门 G、中路 S、两墙可见网格、两个带外法线的命中挂点、玩家眼锚点及源对象；`ResolveVersion(EnemySpawnPoint, out bindings)` 按出怪口所在场景解析，只对已配置的中路出怪口生效，缺失/禁用/重复配置回落 `Legacy`。两关只新增 `After Thunder Director` 根及 4 个锚点，未改玩法对象。实测锚点与 §3.2 一致：G=(0,0,-28.9)、S=(0,0,-96) 切向 +Z、远/近墙命中 (12,4.608,-30)/(-12,3.712,-30)。上一轮 `definition missing` 根因是定义资产在 `OpenScene` 前加载、打开场景时被卸载，已改为打开目标场景后加载。`VerifyAfterThunderStep03` 覆盖 34 项缺失/偏移负向预检、开关解析、旧登场完好与测试关单中路/零准备；`ValidateSavedScene` 与 `AfterThunderStep02.Validate` 回归通过。证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip\step03\`（`验收.md` 与各日志）。未做 Play Mode 实机（属 04/05）、独立预览重录和 Player 构建；正式默认值未切换，未进入 04。
- 第 04 步（P2 真实 TF-04 接入）已通过（2026-12-17）。运行时入口为 `Assets/Scripts/TowerDefense/AfterThunder/AfterThunderPlayback.cs`：`EnemySpawnPoint.CreateEnemy` 在 `EnemyInstance.Initialize` 前对中路首领候选隐藏外观并调用 `EnemyHealth.SetProtected(true)`，`PathFollower` 赋值后 `Confirm` 预检（导演空闲、30 秒时间线、活动视角、两墙命中面、路线不少于 8.62 米、步足/遥控站/充能挂点）并以本局 `RunId` 与首领实例认领；`TF04BossEntranceCinematic.Start` 单一路口调用 `TryBegin`，成功则跳过旧 `AcquireCinematicControl / RevealRoutine`，缺项时记录原因与对象 ID 后释放状态并回落旧版。`MonsterPathFollower` 新增 `BeginCinematic / EndCinematic / AdvanceCinematicDistance`，按目标里程沿真实路线推进并跳过常规 `Tick`；`AfterThunderSequence` 运行时用该接口、15 秒显示真身、`station/lance` 可空；`AfterThunderView` 保存并恢复真实相机局部位姿。保护期间 `EnemyHealth` 不扣血不减速，所有索敌入口按 `IsTargetable` 过滤；烟雾弹自动投放延后到 30 秒重新计时。测试关 Play Mode 实测（最终代码复跑）：13.121 秒视角复位、14.425 隐藏/15.140 显示、16.129 秒里程 1.469 米且右前足触地、17.031 秒 3.015 米、18.902 秒停步 6.220 米、25.029 秒保持 6.220 米、27.581 秒重新起步、29.002 秒交接 8.620 米并交还视角、29.969 秒导演结束；30 秒后解除保护、沿原路线继续到 14.805 米、伤害 1000→975；全程 1 名首领、`GameFlowManager=Playing`。短程轮 13–17 秒与平移中路锚点的回落测试也通过（`AFTER_THUNDER_PLAYBACK_FALLBACK reason=middle route does not start at the middle anchor`）。本机 Unity 6000.6.12f1 的 `PlayState` 无 `Stopped`，结束判定以 `PlayableDirector.stopped` 事件为主，避免进入时 CS0117。证据在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip\step04\`（`验收.md`、`step04-short.*`、`step04-full.*`、`step04-fallback.*`、`preview-regress.*`、`regress-*.log`）。未进入 05；正式默认值仍为 `Legacy`。
- 临时探针 `AfterThunderLive.cs`/`AfterThunderRegression.cs`/`AfterThunderAudit.cs` 及其 `.meta` 已从 `Assets/Editor` 移出到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip\probes`；第 04 步探针 `AfterThunderStep04Probe.cs` 及 `.meta` 在 `...\v000020.wip\step04\probes`。证据日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000020.wip\`（`baseline.log`、`step02-definition.log`、`step02-validate.log`、`step02-player.log`、`review\` 下的 `live*.log`/`audit*.log`）。
## 2026-12-15 BG-08 维修能量束与选择菜单图标

- `BarrierGeneratorTrap` 每次实际恢复生命值时通知 `BarrierGeneratorPresentation`。单次维修产生约 0.9 秒的绿色脉冲，最多两条，分别从塔冠连到受修陷阱模型；补满生命值的一跳也会显示。目标失效或离开范围即关束，发生器销毁或停用时清理特效。
- 正式陷阱定义 `Assets/Resources/BarrierGenerator.asset` 引用从 BG-08 模型渲染的透明图标。选择菜单的卡片和详情共用该图标。发生器外观改动后，可用 Tools > 塔防 > 屏障发生器 > 重建菜单图标。
- 隔离 Play Mode 验证正式定义放置、双目标维修、补满后的最后一跳、离开范围熄束和销毁清理。移出临时探针与 meta 后正式编译及菜单 Canvas 校验通过。两张实机预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\BarrierGenerator\versions\v000002\review`。未运行雷鸣工厂整关回归。

## 2026-12-15 BG-08 屏障发生器美术预制体

- Unity 编辑模式下打开 Tools > 塔防 > 屏障发生器 > 独立演示。独立预览使用临时 TrapDefinition 和真实 1 米地面格，中心占地 2 × 2 米。未创建正式菜单条目或接入防护、耗能玩法。
- `BarrierGeneratorAuthoring.Build` 将 `Assets/Models/BarrierGenerator/` 的 22 个分件、三张 2K 贴图及球壳着色器组装为 `Assets/Resources/BarrierGenerator.prefab`。塔体 41,428 个三角面，收起约 1.23 米，升起约 3.2 米。FBX 采用闭合姿态，Unity 负责部署动画。
- `BarrierGeneratorPresentation.SetPowered(bool)` 切换供能。默认通电，放置后按 TrapInstance 的一秒进度展开。球壳在占地中心独立渲染，世界半径 8 米。断电合冠、收回球壳，塔柱保持升起。
- 独立 Play Mode 已验证放置、球心与半径、部署断电、恢复与反向切换、预览和销毁清理。移出测试探针及 meta 后正式编译与重建通过。未在正式关卡回归。Blender 源、Unity 副本、14 秒录像和截图归档于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\BarrierGenerator\versions\v000001`。

## 2026-12-15 《雷霆之后》第二波外景

- 独立预览的 A 片段在 7–13 秒从中门斜前方仰拍，机位参数见 `Assets/Models/ThunderFoundryBoss/AfterThunder/AfterThunder.playable`。第 13 秒恢复玩家视角。上层高窗和外墙细节由 `AfterThunderSet.BuildFacade` 在预览中生成。
- `AfterThunderImpacts.secondWave` 复用现有 AGM-158 风格模型，以 0.85 马赫的动画速度掠入，在第 330、373 帧分别命中 `front-wall-2` 和 `front-wall-1` 的正面。爆点读取独立布景的网格边界。正式关卡与首领出场脚本未改。
- 全片 900 帧，16 项事件零帧差。速度、两次接触、视角复位、中断重播、切换至正式关卡和移出探针后的编译均通过。原速片段、慢放与全片见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000019.wip\review`。听感待验。

## 2026-12-15 《雷霆之后》第一波分三处落地

- 独立预览 A2 在第 67、75、84 帧依次照亮远处通道中央、中景右侧和左前方。调度见 `Assets/Editor/AfterThunderImpacts.cs` 中的 `firstWave`，反光和延迟轰响共用该表。机位、切点、第二波时序和正式关卡保持原样。
- 实录 900 帧，14 项事件均无帧差。中断重播、背向交还及移出探针后的编译通过。预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000017.wip\review`，开场见 first-wave.mp4，全片见 review.mp4。听感待验，未重跑正式关卡。

## 2026-12-15 《雷霆之后》中路出场

- 独立布景的 `Freight gate/enemy-spawn-middle` 保存关卡中路出怪口的地面位置。出怪口移动后用「更新独立布景」重采。第 15 秒首领在 (0, 0, -96) 现身，跟拍镜头和路边近景随首领平移，开场与交还视角留在中门。Timeline 和正式关卡未改。
- 全片 900 帧，11 项事件零帧差，29 秒交还正常。临时探针已移出，正式编译与分镜验证通过。预览及验收记录在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000016.wip\review`，未重新试听或做正式关卡回归。

## 2026-12-15 《雷霆之后》独立预览复录及回归

- 续作交付为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000015.wip\master` 中的 review.mp4、mix.wav、storyboard.jpg、checks.jpg 和 验收记录.md。上级目录保留旧版 screening、source-master 源码快照及质检脚本。等待人工试听，保留 .wip。启动和调镜见 [制作手册](cinematics/即时演算制作手册.md)。正式首领、场景和战斗逻辑未改。
- 编辑器冷启动时先让 URP 初始化，再进入预览。保留真实头灯阴影。镜头使用期间关闭异步着色器编译，停止时恢复。首帧占位色和本次全片的 _AdditionalShadowParams 告警已消失。重播及分段切换会解除旧采集，录制从零渲染音频，跳转预览不补放旧事件。
- 门口重新取景，优化吊灯链节、护栏、足底扬尘和头灯色温。整机全景在 26.5 秒出现，27.5 秒起在画面底部报幕。第二句电台重做限幅和电平。全片 900 帧、11 个事件零帧差，16.10 秒和 29.00 秒真实右前足触地。音轨短 5.33 ms，无削波。首句“支援”在离线自由听写中出现误识别，两句限定词表均命中，实际听感待验。
- live02、audit03 和 facility01 记录直接播放与重播、12/25 秒中断、背向交还、分段切换及退出预览进入正式关卡。正式十波配置直接跳至首领阶段，仅一个首领，原约 15 秒登场后继续移动。临时探针及 meta 移出后正式编译、ValidateSavedScene、货运通行及 48 套陷阱网格检查通过。

## 2026-12-15 《雷霆之后》独立预览临时交付

- 用户确认只做独立预览，保留正式登场。Unity 入口为 Tools > Alpha Striker > 雷霆之后 > 直接播放 或 打开分段预览。见 [制作手册](cinematics/即时演算制作手册.md)。独立场景和 Timeline 在 Assets/Scenes/Dev/AfterThunderStage.unity 与 AfterThunder.playable。AfterThunderView 仅编辑器编译。
- 临时版保存在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000015.wip\screening`。review.mp4、storyboard.jpg 和 report.md 已导出。2560 × 1440，30 fps，共 900 帧，11 个事件误差均为零帧，原始音频短 5.33 ms。16.10 秒右前足落地，29.00 秒交还，位置、旋转、FOV 误差均为零。前一轮 audit01.result 记录了 12 秒和 25 秒停止重播、背向交还及输入恢复。
- 按用户要求在第三次整片录制后暂停。保留 .wip，不归档。待处理 URP _AdditionalShadowParams 警告、室内光影及终版画面复看、两句中文合成语音和整体试听、直接播放自然结束与重播、移出探针后的正式编译及正式关卡回归。桌面 AfterThunderLive.cs 尚未运行。正式 Boss 脚本、预制体及场景未改。

## 2026-12-15 TF-04 战斗烟雾弹落地特效 v3

- `TF04SmokeGrenadeEffects.SpawnSmoke` 同时播放 `Assets/Models/ThunderFoundryBoss/SmokeGrenade/` 下的 `TF04SmokeBurst.prefab` 和 `TF04SmokeScreen.prefab`。`TF04SmokeGrenadeEffectsAuthoring.BindScreen` 在重建 Boss 时绑定这两项。落地不再使用导弹烟灰材质，登场烟幕和足底扬尘仍由登场演出控制。
- 爆闪用专用辉光贴图、扬尘和短时点光。烟幕使用四格体积烘焙图和 URP 着色器，根粒子系统按 `smokeDuration` 持续发烟（默认 9 秒），子系统只在落地时喷开一次，余烟散尽后自动销毁。
- 独立 Play Mode 布景验证两侧触发、默认及 1.25 秒自定义时长、回收和明暗效果。移出探针后正式编译通过。预览视频、分帧图、烘焙源码和改前备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TF04SmokeGrenade\versions\v000003`。未在雷鸣工厂整关验证。

## 2026-12-15 即时演算制作工具

- 入口见 [制作手册](cinematics/即时演算制作手册.md) 和 `.agents/skills/alpha-striker-cinematic/SKILL.md`。导演稿保持原样，`docs/cinematics/雷霆之后_分镜.json` 管理帧率、区间、关键帧与事件。
- `Assets/Editor/Cinematics/CinematicPreviewWindow.cs` 使用独立 PlayableDirector。Tools > Alpha Striker > Cinematic Preview 需要可见 Game 视图。正式 Boss 协程没有接入。空场景双颜色测试通过采集、编码和计划外事件告警，探针已移出，正式编译通过。未制作正片。
- 输出与本机 Python 编码依赖位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinematicWorkflow`。启动菜单可能覆盖空场景，录制时检查大厅和唯一监听器。批处理只验证计划。

## 2026-12-15 TF-04 坦克烟雾弹模型 v2

- 烟雾弹飞行外观使用 `Assets/Models/ThunderFoundryBoss/TF04_TankSmokeGrenade.fbx`，按 76 mm 级车载发射烟幕弹制作约 0.21 m 短筒比例，带橄榄绿钢筒、黑色端帽、橙色识别环、压接底沿和筒身标记。`TF04SmokeGrenadeEffectsAuthoring.Attach` 绑定模型，运行时按弹道切向定向并自旋；烟幕材质、落地烟幕与既有音效配置不变。
- Blender 源脚本、FBX、预览和 Unity 日志归档于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TF04SmokeGrenade\versions\v000002`，`v000001` 保留作回退。Unity 6000.6.12f1 对最终 FBX 成功导入并执行 `TF04FoundryBossAuthoring.BuildPrefab`，日志含 `TF04_FOUNDRY_BOSS_PREFAB_PASS`，无编译错误或异常。首领预制体仅增加新模型 GUID 引用，其他对象序列化数据保留。未运行 Play Mode。
## 2026-12-15 TF-04 登场暂缓导弹袭击

- `TF04BossEntranceCinematic.RevealRoutine` 当前跳过高超声速弹道袭击和亚声速巡航导弹袭击，按原显形时序继续演出。两段协程、Boss 预制体导弹引用及模型/特效资源保留作素材储备，之后可重新接回流程。

## 2026-12-14 TF-04 Boss 高速与低空导弹镜头

- `TF04BossEntranceCinematic` 将原外围弹道打击段改为五枚高超声速导弹从高处沿直线连续命中同一地面落点，机位在五次冲击期间保持固定；随后两枚亚音速巡航导弹以低空直线掠向厂房，镜头位于各自尾部后方并朝机头取景。厂房表面优先由射线命中定位，没有碰撞命中时按场景网格 Renderer 的包围盒回退。
- 高超声速升力体与亚音速巡航弹分别使用 `TF04HypersonicGlider.fbx` / `TF04SubsonicCruiseMissile.fbx` 和独立预制体。`TF04EntranceAuthoring.Rebuild` 只重建两份新预制体，再将引用绑定到 `Assets/Resources/TF04FoundryBoss.prefab`，保留已有烟幕、爆炸及开场延时配置。
- Blender 源、FBX 副本和模型预览暂存于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000014.wip`。视觉参考为 DARPA HAWC 公开飞行试验资料和美国海军 Tomahawk 公开资料；未找到可核实的高超声速导弹终端垂直俯冲实录，俯冲段作为电影化表达处理。
- Unity `ProjectVersion.txt` 对应编辑器执行 `TF04EntranceAuthoring.Rebuild` 成功，输出 `TF04_ENTRANCE_ASSETS_PASS`。Blender 5.3.1 FBX 导出和模型预览成功；未运行 Play Mode，镜头时长、实际墙面命中点和尾随视角仍需实机目视验收。

## 2026-12-14 TF-04 Boss 出场二稿《断电之后》

- `TF04BossEntranceCinematic` 将出场流程压至约 15 秒。停电后 3.8 秒显形，随后沿真实路线以 1.92 m/s 前进 3 秒。右前足真实触地时生成地裂与足底烟尘，并让镜头后撤 0.8 米。收脚后按 `EnemyInstance.DisplayName` 报幕，再以高机位展示双列飓风无人机、遥控站单次扫描和 2.4 秒电磁炮充能，最后返回开场机位交还控制。
- `TF04FoundryBossMovement` 提供足底触地事件、摆动脚收地和 0.1 米机身承重下沉。交还控制后首段行走会在约 0.4 秒内平滑恢复车身高度。`FacilityNightLighting.TriggerCinematicPowerOutage` 仅在当前未停电时设置 20 秒停电，使正常交还控制后约 5 秒复电，已有停电时保留计时。
- 编队无人机在交战前侧向离场并统一清理，头灯光源挂在实体灯头下。报幕字幕已接入，电台语音尚未制作。Unity 6000.6.12f1 的 `TF04FoundryBossAuthoring.BuildPrefab` 编译及执行成功。全量重建期间模型/灯光序列化数据也发生变化，最终仅保留 `openingDelay: 0`，其他预制体数据回到改前版本。未运行 Play Mode。

## 2026-12-14 TF-04 独立 Boss 测试关卡

- `Tools/Tower Defense/Create TF-04 Boss Test Level` 从雷鸣工厂复制出 `Assets/Scenes/TF04_BOSS_TEST.unity`，保留原场景的玩家出生点、核心和 TF-04 货运路线，只启用中路出怪口。普通波次禁用后由 `WaveManager` 进入既有 Boss 阶段，零准备时间生成一名 1000 生命的 TF-04，无需修改主场景。
- 新建关卡及生成器通过 Unity `6000.6.12f1` 批处理编译和场景生成。尚未进行人工 Play Mode 战斗验收。

## 2026-12-14 TF-04 Boss 登场即时演算

- `Assets/Models/ThunderFoundryBoss/Entrance/` 下的 `TF04EntranceMissile.prefab`、`TF04EntranceExplosion.prefab`、`TF04EntranceSmoke.prefab` 可分别拖入场景。导弹使用原创 `TF04Comet.fbx`，沿本地 +Z 朝向，移动时由 `TF04EntranceWake` 补齐尾烟。爆炸与烟幕在生成时播放，`TF04EntranceEffect` 负责闪光衰减和回收。材质复用 DualMissileExhaust 粒子贴图，爆炸音复用 TF04MortarBlast。
- `TF04EntranceAuthoring.Bind` 在重建首领时绑定三项引用，已有预制体保留手工调整。菜单「Tools/塔防/重建 TF-04 登场特效」会用代码中的参数重建三份预制体。镜头由 `TF04BossEntranceCinematic` 控制，低位跟拍、烟中显形、扫描与充能特写之间用切镜衔接，落足取 `TF04FoundryBossMovement` 的地面采样与步足解算。停电期间的局部补光随镜头控制权一起释放。
- 空中编队使用本场景 `enemy-spawn-flying-front-left` 和 `enemy-spawn-flying-front-right` 两个既有入口，以入口朝向为纵列轴，每侧 7 架、间隔 8.5 米。独立测试关使用停用入口的坐标，编队由登场演出生成。
- 独立测试关 Play Mode 验证 14 架无人机的点位、取景和演出结束。截图与验证日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\DroneEntranceColumns`。

- `TF04BossEntranceCinematic` 接在 `TF04FoundryBossAuthoring.BuildPrefab` 生成的 Boss 预制体上。Boss 出生后暂时停住路线速度，以 TF-04 出生点和朝向组织镜头。流程包含停电与闪电、六次弹道冲击、两次巡航导弹镜头、左右迫击炮、烟幕显形、飓风无人机两列编队、遥控站扫描、右前足砸地裂纹和电磁炮充能。完成后恢复原路线速度。
- 裂纹和无人机漂移仍由运行时代码生成。飓风无人机编队直接引用 `HurricaneDroneAuthoring.ModelPath` 的模型。首次电磁炮充能与遥控站短点射由登场演出接管，充能结束并恢复行走后开始原有的机炮短点射。
- 视觉参考采用 NASA 的 Artemis I 夜间发射照片与 USGS 的基拉韦厄火山喷发烟柱照片。独立测试关开启夜景预览录制 24 fps 实机画面，608 帧中 563 帧仰拍。核对 8 次飞越、8 次爆炸、1 次显形烟幕、14 架无人机同框及演出后恢复行走。移出临时探针后正式编译及 `ValidateSavedScene` 通过。源文件、改前备份、无声视频 `TF04-Entrance.mp4`、分镜图 `Storyboard.jpg` 和日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000013`。尚未人工验收音效。

## 2026-12-14 雷鸣工厂停电

- 方向光上的 `FacilityNightLighting.PowerOutage.cs` 监听本场景 `EnemyInstance.Spawned`，按局和波次去重。雷鸣工厂由 `ConfigureNightLighting` 配置第 8、11、14 波首敌调用 `TriggerPowerOutage`，每次使用原 30 个游戏秒设置。波次列表为空时可沿用旧场景的单波设置，雷鸣工厂将该备用字段设为 0，清空列表后仅手动触发。运行时组件菜单可触发停电或恢复供电。暂停冻结计时，换局和禁用时复位，`GameEventFeedbackUI` 提示停电及定时复电。
- 灯具与自发光材质共用 `Circuit` 分类。停电时启用 15 盏一层备用红灯，保留 12 盏旋转警示灯及道路、楼梯引导条和航空障碍灯。主光基础强度归零，`SetLightning` 同时驱动方向光和环境光，使有顶棚的下层在闪电时可见。复电按当前时刻重新计算。
- Unity 渲染与 Play Mode 探针验证实际出怪口触发、重复出怪、闪光回落、暂停、提示、复电、跨时段和换局。移出探针后正式编译及 `ValidateSavedScene` 通过。外场、核心和一层三组对比图、源码和验证日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000004`。

## 2026-12-14 雷鸣工厂闪电与雷声

- 方向光 `Directional Light` 上的 `FacilityLightning` 按游戏时间随机间隔 12～28 秒触发，最短和最长设成相同值可固定间隔。雷声默认延迟 2 秒，设为 0 可同步播放。进入游戏后，组件菜单「预览闪电与雷声（运行时）」可立即触发。每次雷声独立计时，暂停时冻结，换局取消。
- `DoubleLayerFacilityAuthoring.ConfigureNightLighting` 负责挂载组件并绑定 `Assets/Models/FacilityPeriphery/Thunder.wav`。昼夜共用 `FactoryNightSky.shader` 绘制分叉与云光，`FacilityNightLighting.SetLightning` 在对应时刻的日月光上叠加闪光。
- 如果现有雷鸣工厂场景缺少太阳引用或昼夜组件，调用 `DoubleLayerFacilityAuthoring.UpdateNightLighting` 可从场景方向光恢复绑定、补齐昼夜与闪电组件并保存场景，无需全量重建地图。
- 2026-12-20 从游戏菜单载入场景后，Play Mode 测到两次自动闪电间隔 18.980 秒、13.533 秒，第一声雷延迟 2.002 秒，闪光衰减后方向光强度恢复。预览图与日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/lightning/`。
- Unity 昼夜渲染、Play Mode 间隔与延迟、重叠、暂停、禁用和复位探针通过，移出探针后 `ValidateSavedScene` 通过。预览、合成脚本、改前备份和验证日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000003`。

## 2026-12-14 雷鸣工厂夜景

- `DoubleLayerFacilityAuthoring.ConfigureNightLighting` 用于完整生成和菜单 `MapForge/Update Facility Night Lighting` 定向更新。场景方向光上的 `SunPositionController` 按十波将 9 时推进至 22 时，每波过渡 24 个游戏秒。第六波结束时亮起引导灯和路灯，第八波结束时进入完整夜景。Play Mode 中在该组件菜单选择「切换雷鸣工厂夜景预览（运行时）」可即时切换，波次变化自动退出预览。
- `FacilityNightLighting` 与其 Fixtures、Atmosphere 分文件在运行时生成无碰撞灯具、厂房剪影和烟尘，按地图源 ID 连接已有灯头、楼梯、护栏、核心与厂房窗户。四个着色器在 `Assets/Models/FacilityPeriphery/`，通过场景显式引用。天空在原日间天空盒上叠加夜空，光柱采用透明锥形网格。
- Unity 图形批处理输出 10 张预览，Play Mode 调用 WaveManager 的波次完成事件验证黄昏 16 盏、夜间 52 盏新增灯、警示灯旋转、预览与换局复位。移出探针后正式场景、货运通行和 48 套陷阱网格校验通过。预览、场景与源码、play2.log 和 final-validation.log 位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\versions\v000002`，回退版为 `v000001`。

## 2026-12-13 机械蜘蛛炮兵型移动与 57 mm 炮击表现

- `Assets/Scripts/TowerDefense/Enemies/ArtillerySpiderPresentation.cs` 为炮兵预制体生成入口接入程序化八足步态、炮管后坐、炮口闪光与烟、黄铜弹壳抛射、短程可见 57 mm 炮弹和命中爆炸。表现触发点为 `ArtillerySpiderCombat` 的真实攻击循环。旧攻击结算仍立即执行范围伤害。
- `MechanicalSpiderAuthoring.BuildArtillery` 已重建 `Assets/Resources/ArtillerySpider.prefab`，并根据 `Cannon_Fairing` 自动生成炮口与抛壳挂点。炮兵 FBX 当前是静态模型，没有骨骼动画，因此步态按 `Leg_` 网格名旋转，不是骨骼驱动动画。
- 制作参考为 57 mm Bofors 操作影像与 M777 实弹炮口影像。表现由运行时代码生成，没有独立音效或独立特效预制体。Unity 6000.6.12f1 批处理重建通过，尚未进行人工 Play Mode 画面验收。

## 2026-12-13 机械蜘蛛炮兵型外观

- 独立模型 `Assets/Models/ArtillerySpider/ArtillerySpider.fbx` 的导入设置复用普通机械蜘蛛的 Surface、Optics、Vent 三套材质。模型朝向与普通版一致，在 Unity 中绕 Y 轴转 180° 后朝 +Z。目前交付范围为静态模型。
- `Dorsal_Saddle` 随背甲固定，`Cannon_57mm_Turret` 下包含 `Cannon_Fairing` 和 `Turret_Optics`。背部四块格栅分列座圈前后。FBX 回读检查默认姿态下的分件接触、步足和散热口避让。Unity 导入验证共 43 个网格、94,008 个三角面，宽 4.959、长 5.412、高 3.327 米，八足落地。临时检查代码已移出，正式源码编译与普通机械蜘蛛预制体验证通过。
- `C:\Users\ASUS\Desktop\陷阱素材文件夹\ArtillerySpider\versions\v000002` 保存打包贴图的 Blender 源、FBX、生成脚本、检查记录和六张预览。Blender 运行 `build_artillery_spider.py` 调用 `dorsal_pod.py` 和 `artillery_spider_mesh.py`。整机图为 `artillery-spider-preview.png`，turret 和 saddle 两张特写只在渲染时隐藏部分近侧步足。

## 2026-12-13 绯甲角兽咆哮扑地

- `RiftbackAuthoring.BuildCrimson` 将同骨架的独立动画 `Assets/Models/CrimsonRiftback/GroundSlam.fbx` 绑定到绯甲角兽控制器和预制体。Play Mode 下选中独立实例，在 RiftbackAnimation 组件菜单选择「预览绯甲角兽咆哮扑地」，或调用 `PlayGroundSlam()`。当前为显式播放，自动出招、伤害判定与音效待接入。
- 动画 30 fps，共 4.6 秒。张口仰头后半站，后足右、左、右迈三步，第 119 帧双爪同时落地，肩背下沉后恢复站姿。LateUpdate 把 MotionRoot 的前进量转给实例根节点。独立预制体 Play Mode 转向 90° 连播两次，各前移 2.2275 米并恢复待机。正式源码重建通过。
- `C:\Users\ASUS\Desktop\陷阱素材文件夹\CrimsonRiftback\versions\v000003` 中的 build.py 和 slam.py 生成动作源及独立 FBX，GroundSlam.mp4 为 Unity 逐帧采样的侧面与斜前方预览，sheet.png 为关键帧，poses.txt 和 play2.log 记录验收结果。基础模型来自 v000002。

## 2026-12-13 绯甲角兽

- `RiftbackAuthoring.BuildCrimson` 使用 `Assets/Models/CrimsonRiftback/CrimsonRiftback.fbx` 生成独立控制器和 `Assets/Resources/CrimsonRiftback.prefab`。深葡萄酒红叠甲和皮肤使用独立底色图，与裂脊角兽共用法线、金属度和光滑度贴图。模型制作脚本 `build.py` 和生成器使用相同的 1.375 倍系数，尺寸已烘入网格、骨架和动作位移，预制体缩放为 1。行走状态速度为 1/1.375，近战距离 5.5 米。
- `MonsterSpeciesCatalog.CrimsonRiftback` 暂定生命 250，近远程物理减伤 40%，爆炸减伤 25%，火焰易伤 10%。攻击伤害 24，间隔 1.75 秒，前摇 0.75 秒。出怪口负责实际移速。
- Unity 编辑模式重载验证 9 个蒙皮网格、388,327 个三角面、行走、角撞、撕咬及七类伤害。行走首帧长 × 宽 × 高为 10.185 × 4.100 × 4.994 米，43 帧高度范围 4.889～5.006 米。生成的根碰撞盒高 5.374 米。尚未编入波次，布置前需核对路线净空。
- 制作源、材质、FBX、预制体副本、`UnityCrimson.png`、与裂脊角兽的同尺度对比 `UnityPair.png` 及验证记录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CrimsonRiftback\versions\v000002`，回退版为 `v000001`。使用 Python 3.14 和对象目录下 `paint-deps` 中的 NumPy、Pillow 运行 paint.py 生成底色，Blender 运行 build.py 调用 anatomy.py、carapace.py、render.py 生成带动作模型和三张预览。

## 2026-12-13 雷鸣工厂 TF-04 下沉式长条舱口

- `TF04_Refined.fbx` 的炮塔外壳与两侧舱框已改成纵向长槽。两块盖板沿外侧长边向外打开 100°，`BossMortar_HatchHinge_L/R` 在闭合时局部旋转为单位旋转。Blender 源文件保留开合动画，Unity 默认开盖。原有 `TF04FoundryBossMovement` 驱动舱内炮身俯仰。
- FBX 回读验证双侧共 202 个俯仰姿态、202 个舱盖姿态与 9,898 条开口视线。雷鸣工厂场景引用的正式预制体在 Play Mode 实测仰角 50°～60°，炮管最高点至少低于 `BossMortar_Port_L/R` 基准面 3.23 厘米。版本目录 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000012` 包含 build.py、源模型、修改前备份、TF04-Open.png、TF04-Closed.png、TF04-Pair.png 和 TF04-Slot.mp4。

## 2026-12-13 雷鸣工厂 TF-04 双迫击炮俯仰

- `TF04_Refined.fbx` 默认打开两侧舱盖，`BossMortar_RecessedTube_L/R` 以各自座圈中心为转轴，沿炮塔前方上仰 55°。Unity 仍禁用 FBX 动画导入。`TF04FoundryBossMovement` 在首领存活时按游戏时间驱动两侧炮身同步俯仰，四秒往返一次。预制体的 `Mortar Pitch Amplitude` 为 0～5°，默认 5°。停用组件时恢复初始局部旋转。
- FBX 回读检查左右各 101 个姿态，炮身与固定网格无相交。雷鸣工厂首领组引用的预制体在 Play Mode 实测仰角 50°～60°，两侧内径均为 120 mm。源文件、改前备份、`TF04-Pair.png`、`TF04-Detail.png` 和 `TF04-Pitch.mp4` 见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000011`。

## 2026-12-13 雷鸣工厂 TF-04 双挂机炮声光

- `TF04FoundryBossAuthoring.BuildPrefab` 调用 `TF04CannonEffectsAuthoring.Attach`，绑定遥控站左右机炮、滑盖和抛壳点。首领登场 3.85 秒后默认左右交替演出 12 发。Play Mode 下可从 `TF04CannonEffects` 菜单「预览机炮短点射」重播，动画可调用 Fire、PlayBurst、CancelBurst。该组件只负责视听表现。
- `Assets/Models/ThunderFoundryBoss/TF04CannonFlash.prefab` 每侧复用一套世界空间粒子、曳光和空间音源。菜单「Tools/塔防/重建 TF-04 机炮特效资源」重新生成。弹壳复用 HurricaneDrone 的 SpentCase，TF04BrassSound 过滤首领自身碰撞盒，在场景表面回弹并播放金属声。TF04Vent.fbx 的滑盖绑定在保留世界单位的挂点下。
- 从雷鸣工厂首领组取得正式预制体，Play Mode 验证两轮共 24 发，记录 39 次地面接触音，滑盖开合、两侧挂点、粒子、音源、取消与清理通过。探针已移出并用正式源码重新生成预制体。带声预览 TF04-Cannon.mp4 由 48 fps 实机画面与事件帧混音合成。源文件、实拍参考、改前备份及日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000010`。

## 2026-12-13 玩家技能与疾跑

- `FirstPersonPlayerBootstrap.EnsurePlayerAbilities` 给两套角色挂载 `PlayerSkills`。疾跑按 F 触发，`TimedSkill` 用游戏时间计 3 秒生效期，随后冷却 10 秒。禁用时结束生效期，死亡由 `PlayerLifeStateController` 处理。输入条件共用 `PlayerGrappleController.CanUseSkills`。
- `FirstPersonController.cs` 中旧控制器直接倍乘水平位移。KINEMATION 玩家由 `PlayerSkills` 在 Update 前记录位置，`FPSPackagePlayerMotion.LateUpdate` 把本帧额外水平位移与原垂直移动一起交给 CharacterController。钩爪牵引和爬梯使用各自的移动逻辑。
- `GrappleHUD.Badge` 共用六边形、指针与冷却数字。下方疾跑图标生效时顺时针变灰，冷却期间顺时针恢复原色。验证日志与分阶段图标贴图在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SprintSkill`。

## 2026-12-13 雷鸣工厂 TF-04 电磁炮声光

- `TF04FoundryBossAuthoring.BuildPrefab` 调用 `TF04LanceEffectsAuthoring.Attach`，把沿炮管推进的蓝色光带、四段短弧、动态反光、3D 充能音源和炮口挂在 `InductionLance_Pitch` 下。首领生成并初始化为 Alive 后演出一次，默认充能 2.4 秒。Play Mode 下在 TF04LanceEffects 组件菜单选择「预览电磁炮充能和开火」可重播。攻击动画可单独调用 BeginCharge、CancelCharge、Fire。当前为视听演出，无新增伤害结算。
- `Assets/Models/ThunderFoundryBoss/TF04MuzzleDischarge.prefab` 在开火点独立播放七层世界空间粒子、短时暖光和 3.3 秒空间音效，播放结束自动销毁。菜单「Tools/塔防/重建 TF-04 炮口特效资源」可重新生成此预制体。两段原创 48 kHz 单声道 WAV、压力波贴图和电弧着色器在同一目录。
- 从雷鸣工厂场景首领组取得正式预制体，Play Mode 验证登场、俯仰、开火时序、音源与各粒子层、取消及回收，随后移出本次探针并重新编译生成正式预制体。带声预览 `TF04-Lance.mp4` 使用 48 fps 实机画面按开火帧合成 WAV。制作源、参考页、预览及修改前备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000009`。模型基于 v000008。

## 2026-12-12 钩爪与雷鸣工厂二层围栏

- `FirstPersonPlayerBootstrap` 为两套玩家挂载 `PlayerGrappleController`，自动带上 `GrappleHUD` 和 `GrappleVisual`。瞄准 2～30 米内的可达栏段，按 Q 以 60 米/秒发射，固定 0.1 秒后以 20 米/秒直线牵引。按玩家胶囊与 skinWidth 预检路线，垂直落脚后开始 5 秒冷却。牵引期间暂停普通移动和重力，玩家可转动视角。新增障碍或挂点失效会释放钩索。
- 在实体 BoxCollider 上添加 `GrappleZone`，默认沿顶面长轴设置连续挂点，Inspector 可调整局部起止点和瞄准容差。雷鸣工厂通过 `DoubleLayerFacilityAuthoring.Grapple.cs` 的 `GrappleRailIds` 维护 44 段围栏，完整 Build 与菜单 `MapForge/Update Facility Grapple Zones` 共用配置。地图源 ID 位于父对象，组件挂在几何子对象。出生点正前方的己方无人机会遮挡路线，向侧面瞄准可绕开。
- 自动化 Play Mode 通过 39 项检查，覆盖两套控制器、正面和两侧中庭及后方栏杆、端点站立和走下、低帧率、遮挡与中断、暂停、菜单、爬梯、无人机、观察、死亡复活及换局。临时探针已移出 Assets，重新编译、场景保存重载、货运路线及 48 套布防网格校验通过。实机截图、探针、`acceptance.log`、`final-validation.log` 和场景备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GrappleSystem\`。

## 2026-12-12 雷鸣工厂十波编队

- `DoubleLayerFacilityAuthoring.Gameplay.cs` 的 `ConfigureLaterWaves` 配置第 4～10 波。完整生成沿用地图源的前三波，`DoubleLayerFacilityAuthoring.UpdateFacilityWaves` 可在批处理中定向更新现有场景。七个地面和四个空中入口各有九段 45 秒准备时间，日照按十波推进，第十波后进入 TF-04 首领战。
- Unity 保存及重载验证通过。各波数量为 11、17、14、20、22、26、31、35、43、52。末波覆盖蒙面突击兵、轻装追击兵、裂颚猎犬、裂脊角兽、自爆机器人、机械蜘蛛、两款 CC-19、飓风和短矛无人机。尚未实机通关测试。

## 2026-12-12 CC-19 行走与近战动画

- 2026-12-13：`MonsterSpeciesCatalog` 分别登记红橙改造人 Ember（火抗 30%）与黄绿改造人 Lichen（电抗 30%）。`CinderCyborgAuthoring.ApplySpecies` 将数值写入各自预制体，沿用 `EnemyHealth` 分类结算。Unity 编辑模式两份预制体各验证七类伤害，基础 50 点对应抗性扣 35 点，其余扣 50 点。
- Ember、Lichen 两种预制体共用 `Assets/Models/CinderCyborg/CC19.controller`。在 Unity 执行 `CinderCyborgAuthoring.Build`，由 `CinderCyborgMotionBaker` 按当前模型骨架生成待机、行走、追击、左右挥爪、双手锤地六个 .anim 片段。模型源沿用 v000003。
- `GroundEnemyCombat` 检测到 `CinderCyborgAnimation` 时启用 `CinderCyborgCombat`。挡路陷阱优先，陷阱和初遇时已在 1.5 米内的可见玩家受左右交替轻击（10 点）。近身轻击允许玩家站在路边。8 米内视线无遮挡、脚下为可达开放怪物格的玩家触发 1.6 倍速追击，丢失视线、离开网格或超距时解除追击。视线按眼睛至玩家躯干的遮挡判定。
- 初次追击另需玩家位于怪物正面 180° 内。已锁定时允许转身跟随，贴身轻击可对身后玩家发动。重击结束后每只怪物独立冷却 5 秒，期间可正常行走、轻击玩家和陷阱。冷却到期后按索敌周期重新判定。
- 追到贴身后停步锁定落点，前摇 0.5 秒后复核距离、视线、脚下格与 0.75 米落点半径，命中扣 25 点。命中或挥空均在收招结束（动作第 35 帧，30 fps，受攻速影响）开始追击冷却。攻击间隔 1.2 秒。`CinderCyborgAnimation` 按实际移动速度调整步频，收到 `AttackStarted` 时按 `IsHeavyAttack` 选片段。布置波次仍由出怪口配置。
- 两种正式预制体在独立道路 Play Mode 通过 18 项检查，包含遮挡、禁行格、近身侧移闪避、轻重击伤害与恢复任务路线。探针和日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinderCyborg\combat\`。
- 两种配色逐帧采样并拍摄，锤地第 15 帧前方最低点离地约 0.3 mm。Ember 在独立道路 Play Mode 实测由行走转入追击、连续四次命中、丢失目标后恢复行走。动画源文件、预制体副本、`CC19-Motion.gif` 和 `play2.log` 归档在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinderCyborg\versions\v000004`。

## 2026-12-12 CC-19 防火服赛博格外观

- 红橙版 `Assets/Resources/CinderCyborgEmber.prefab` 与暗黄绿版 `Assets/Resources/CinderCyborgLichen.prefab` 共用 `Assets/Models/CinderCyborg/CC19.fbx`。单蒙皮网格、41 根骨骼、129,560 个三角面。两套 URP Lit 材质各有一张底色图，共用 2K 切线法线、金属度与光滑度、指示灯发光贴图。
- `CinderCyborgAuthoring.Build` 可从模型重建两份独立站姿外观。Unity 重载实测两者均高 1.962843 米，朝向 +Z，脚底 Y=0。当前交付范围为外观与骨架。正背面实拍已核对两种配色，临时检查和拍摄脚本及其 .meta 已移出 Assets。
- 当前外观为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CinderCyborg\versions\v000003`，回退版为 `v000002`。髋关节上移 100 mm，膝关节上移 49 mm，缩短腰腹和手臂。Unity 实测两侧髋、膝、踝离地分别为 1.064、0.591、0.129 米。`CC19_Comparison.png` 与 `BootComparison.png` 左旧右新，实拍见 `UnityPair.png`、`UnityBack.png` 和 `UnityBoots.png`。
- Blender 运行 `build.py` 组装 `mesh.py`、`tailoring.py`、`body.py`、`boots.py` 与 `limbs.py`，生成 `CC19.blend` 和 `CC19.fbx`。`tailoring.py` 负责骨架与网格的比例调整和贴身裁剪，`boots.py` 根据鞋楦截面生成圆头护甲、弧形扣带、足弓和分段鞋底，`paint.py` 可重建贴图，`audit.py` 用于 FBX 回读。

## 2026-12-12 外观版本保留

- 外观迭代按对象存放在桌面素材目录的 `<对象名>\versions\` 下。正式版本使用 `v000001` 格式，制作中加 `.wip` 后缀。新版验收后调用 `.agents/skills/alpha-striker-unity/scripts/complete-appearance-version.ps1` 自动归档，并保留全部正式版本。命名与旧版迁移以 `AGENTS.md` 为准。

## 2026-12-12 雷鸣工厂 TF-04 首领行走

- 正式预制体 `Assets/Resources/TF04FoundryBoss.prefab` 嵌套 `Assets/Models/ThunderFoundryBoss/TF04_Refined.fbx`。`TF04FoundryBossAuthoring.BuildPrefab` 生成预制体。`MapForge/Update Thunder Foundry Boss Setup` 同步已有场景的中门和首领组，雷鸣工厂完整生成也绑定同一首领组。
- 第三波清场 20 秒后，1,000 生命的首领从正面中路中心线出场。`TF04FoundryBossMovement` 用真实位移驱动四足步态，坡道上采样脚跟与脚尖支撑。`MonsterPathFollower` 在拐点原地转向，沿既有货运坡道及二层分支，以 3.2 米/秒走到距核心中心约 10 米的接近点，触发一次 15 点突破伤害。本阶段是行走与抵达结算。
- 中门净高由 4.96 米升至 5.48 米。门楣、门柱及卷帘的位置和尺寸已同步到 Unity 场景与两份地图源。Play Mode 跑通东西两条分支，每条约 240.5 米、78 个游戏秒。逐段采样共 2,880 个姿态，验证坡道支撑和固定场景净空。两轮核心均从 30 点扣至 15 点并进入胜利结算。
- 验证记录、五张东线实景、运行轨迹及改动前备份见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\integration\`。临时探针及其 `.meta` 已移出 `Assets`，随后保存场景重载、货运路线和 48 套布防网格校验通过。
- 2026-12-12 首领当前外观为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\versions\v000008`，回退版为 `v000007`。本版的 `rebuild.py` 从原始外壳按连通网格恢复顶盖、侧壁和后格栅，再按左右舱口重开凹槽。复杂面在导出前进行三角化。固定侧板属于 `MainTurret_Yaw_Shell`，弧面炮盾 `InductionLance_Mantlet` 与电磁炮共用父节点 `InductionLance_Pitch`。Unity 以初始局部旋转右乘绕局部 X 轴的旋转，正角抬头。FBX 回读与场景引用的正式预制体均按 -2° 到 +12°、步长 0.1° 验证 141 个姿态。活动件与固定网格无相交，Unity 验证了同步俯仰、归位、75 个网格、材质与碰撞盒。实景见 `UnityLow.png`、`UnityFront.png`、`UnityHigh.png` 与 `UnityDeck.png`。
- v000007 起，后部两组烟雾弹随 `RemoteStation_Cradle` 转动。主炮塔的 `BowSmoke_L` 和 `BowSmoke_R` 连同托架前移 0.40 米，顺前坡下倾 10°。`BossMortar_Port_L` 和 `BossMortar_Port_R` 前移 0.34 米，分别位于同侧烟雾弹后方 0.888 米。舱盖绕后缘 `BossMortar_HatchHinge_L` 和 `BossMortar_HatchHinge_R` 同步向后翻开 108°。源模型 `TF04_FoundrySteel.blend` 与 FBX 保留开合动画。Unity 导入器关闭动画，编辑器开盖预览在闭合姿态上绕局部 X 轴旋转 -108°。
- v000007 的炮管模型内径在 Unity 中实测左右均为 120 mm。FBX 回读验证了两侧炮管网格通过敞开舱口的空间、51 帧左右镜像开合及遥控站 720 个转向角度。Unity 通过场景引用的正式预制体检查双盖开闭姿态、四组烟雾弹挂点、74 个网格、材质与碰撞盒。闭盖俯视图见 `Overhead.png`，开盖近景见 `UnityDeck.png`，托架侧视图见 `Detail.png`。
- 两块相控阵雷达 `FactorySensor_Array_01` / `FactorySensor_Array_03` 分别固定在同侧 `MissilePod_L_Shell` / `MissilePod_R_Shell` 的外壁。两条固定条之间，雷达靠前、型号铭牌靠后，间隔约 8.6 cm。铭牌由舱壳网格复用原图集字形排版。早期 `ThunderFoundryBoss/refined/refine_tf04.py` 的输出早于传感器接入。
- TF-04 深灰钢制外观初版 v000004 的 68 个网格统一使用 `TF04_FoundryCoat.mat` 和四张 2K 图集，含切线空间法线图。关节压环、密封套及固定板并入各自运动部件。该版 Unity 隔离副本东线 Play Mode 采样 1,422 个姿态，行走 240.53 米并完成结算。与当时的 v000003 在相同姿态对比，中央路口吊板与顶部组件存在既有重叠，新增包围盒重叠和新增顶点接触均为零。

## 2026-12-11 最终波后的首领战

- 在场景的 `Wave Manager` 组件配置「最终首领战」。`Boss Preparation Seconds` 默认 20 秒。`Boss Groups` 每项可指定入口、首领名称、预制体、数量、生命、抵达核心的伤害，以及同批普通怪的预制体和数量。默认一名首领、1000 生命、突破扣 15 点、无随行怪。空入口优先选已完成普通波次且通往核心的地面入口，空预制体沿用入口默认怪物。
- `GameFlowManager` 在所有参战入口完成最后一波并清场后启动倒计时。`MiniMapUI` 按本次阵容的入口预告路线。`EnemySpawnPoint` 复用地面、飞行寻路及受击流程，首领和随行怪同批生成。`WaveStatusUI` 在画面中上方并列显示存活首领，位置不足时换行。
- 首领突破通过 `EnemyInstance` 的单次抵达事件扣血。普通怪独立按自身类型扣血。清场后沿用原胜利结算，核心被摧毁立即进入失败结算。雷鸣工厂 Play Mode 验证记录在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\BossBattle\`。

## 2026-12-11 雷鸣工厂一层路口吊板

- 吊板中心与一层三个道路汇合口对齐，X 为 -24、0、24 米，Z 均为 -18 米。东西两个 T 字口使用 8×8 米正方形，中央十字口使用 16×8 米长方形。沿用 5.34 米的板心高度，吊杆移至板角内侧，底面采用 1 米布防格。
- `DoubleLayerFacilityAuthoring.Gameplay.cs` 的完整生成入口和 `MapForge/Update Facility Ceiling Trap Panels` 共用路口几何。定向更新迁移三块旧板及吊杆，移除第四块旧板，并在保存前备份场景和 `.meta`。
- 校验覆盖三块板的碰撞体尺寸、256 个布防格的底面支撑及与一层道路格的对齐，并逐板确认喉灯有可用的安装位置。场景备份、Unity 记录和预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ceiling-junctions\`。

## 2026-12-11 雷鸣工厂一层布防网格规整

- `DoubleLayerFacilityAuthoring.GroundRoads.cs` 在厂内道路的地面支撑、净空和门槛检查后，按左右镜像的矩形边界收齐中央纵路、正面支路和东西横路。完整生成和局部更新共用边界，怪物通行仍取原道路范围。
- 已运行 `UpdateInteriorGroundRoads` 并通过保存重载校验。厂内道路布防格从 1,264 减至 1,160，通行格仍为 1,316。逐格验证矩形边界、左右对称和布防权限。修改前场景、Unity 日志及布防网格对照图位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\interior-grid-layout\20261211-162430\`。

## 2026-12-11 雷鸣工厂一层五路汇合调整

- 正面三路与东西侧门共用 Z=-18 米横路，X=±24 米为镜像 T 字口，X=0 为通往原货运坡道的中央十字口。
- 已运行一层道路定向更新与已保存场景校验。记录与回退文件位于 C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ground-junctions\20261211081609910。
- 左右正门依次经过 Z=-22、-20、-18 米，至 T 口转向中央。厂内东西横路全段按 16 米宽生成，正面边路宽 8 米。Unity 与 MapForge 地图源一致。保存重载后，一层厂内有 1,316 个通行格和 1,264 个道路布防格，左右逐格对称。校验覆盖两个 T 口及靠侧门的横断面、北侧收口和室内引导点折返。记录和俯视格图见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ground-junctions\finish\`。

## 雷鸣工厂东西侧进厂路线拉直（2026-12-11）

- 西侧旧取水站与东侧旧货运棚的地面出怪点、厂界开口和 1:20 坡道、翼区卷帘门、既有侧门全部对齐到 `z=-18`。出怪点到侧门的水平距离由每侧 125 米降至 98 米，进门前移除四个直角弯，继续接入原室内汇流点。
- 两份地图源同步，专用完整生成与 `MapForge/Update Facility Ground Interception Roads` 均从源图读取侧路位置。定向更新重建护栏、通行格、道路陷阱格及四块 8×8 米布防区。货运代理扫掠、玩家检修横穿、布防区净空与哨戒覆盖均通过保存重载校验，四块布防区共 256 个开放格。
- Play Mode 经过正式波次推进，在无陷阱干扰下确认第三波两名蒙面突击兵和两只裂颚猎犬全部过坡、穿侧门并进入厂内接入段。出生至穿门的游戏时间为猎犬 26.61～26.87 秒、士兵 48.86～49.74 秒。临时探针与 `.meta` 已移出 Assets。
- 实景俯视图、标注前后路线对比、两侧门近景和改动前备份位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/straight-side-roads/`。

## 雷鸣工厂飞行刷怪点移到场外（2026-12-11）

- 后场两个短矛无人机入口从 `(±36,16,94)` 延伸至 `(±49.5,16,136)`，沿原直线朝核心飞行。后场物流区地面最远到 `z=126`，前场两个飓风入口仍在外场地面 `z=-104` 以外的 `(±36,16,-130)`。场景和两份地图源同步。
- `ValidateFacilityAirRoutes` 以地图源校验场景坐标，按真实预制体外廓与 2 米出生散布检查前后场边界，并继续扫掠整条航线、校验防空覆盖和逐波数量。

## 雷鸣工厂正面道路与门洞调整（2026-12-10）

- 正面外场三条道路沿 `x=0` 与 `x=±24` 通往厂房。中路由 12 米扩为 16 米，两侧道路由 12 米收为 8 米。外场边界线与厂房前门处的中路标线已同步。门洞为中间 16 米、两侧 10 米，门框、卷帘、滚轮、门楣与横梁一并调整。两侧门比路面各宽 1 米，为 8 米宽货运代理保留通过净空。
- `DoubleLayerFacilityAuthoring.GroundRoads.cs` 将中路陷阱/通行走廊设为 16 米，左右平行支路设为 8 米，连接段保持 16 米宽。正门前两块 8×8 米布防预留区及边界标记各向外移 0.2 米，为新门框留出净距。局部更新入口 `MapForge/Update Facility Interior Ground Roads` 同步源图位置和尺寸后重建道路格，完整 Build 也读取同一地图源。
- Unity 6000.6.12f1 的局部更新与保存场景校验通过。当前室内道路有 1,376 个可通行格和 1,324 个可布防格；货运路线、28 个无障碍布防预留区及完整道路校验通过。重新渲染的预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\`，日志与备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\front-road-widths\`。Unity 源 `Assets/Editor/MapForge/MapSources/double-layer-facility.json` 与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 已同步。

## 雷鸣工厂二层道路布防（2026-12-10）

- 补齐二层零散封闭格：两份地图源将走廊内栏移至 x=±20.88，缩短前后栏杆端部，并将后门平台外沿扩宽 0.2 米、外栏移至 x=±33.1。定向更新入口同步这 12 个场景物体。两侧新增 114 格（原有格全部保留），当前二层道路共 2,760 格。保存重载后逐格验证补齐位置，货运路线、原有地面布防及完整场景校验通过。前后覆盖图和备份在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/upper-ground-roads/gap-fill/`。
- 二层左右主走廊、货运坡道通往走廊的平层连接段、后门平层道路及核心方向的转角，沿正式 `AuthoredMonsterRoute` 的 y=6.4 米路段生成 2,646 个 1 米地面陷阱格。逐格检查平面支撑和净空，排除已有二层布防格。
- `DoubleLayerFacilityAuthoring.GroundRoads.cs` 的完整生成入口和 `MapForge/Update Facility Upper Ground Roads` 定向更新入口共用生成逻辑。`Ground Road Upper` 使用 `ElevatedInterceptionRoad`，地面陷阱与道路阻挡交互沿用拦截道路规则，放置掩码独立于一层寻路权限。
- Unity 保存重载及地图完整校验通过。二层左右各验证了地刺和哨戒机枪的可放置占格，2,646 格均有地面支撑且与格心对齐。一层厂内道路仍为 1,320 个通行格和 1,268 个布防格。运行记录和覆盖图在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/upper-ground-roads/`。

## 干净检出的 Unity 依赖（2026-12-09）

- `Assets/KINEMATION` 随源码检出。FPS 玩家、武器和陷阱投影枪依赖其中的脚本，玩家预制体也引用该包的原始 GUID。更新时保留资源配套的 `.meta`。
- `Assets/TextMesh Pro` 保留编辑器内置 `com.unity.ugui` 提供的 Essential Resources，包含 TMP Settings、默认字体、材质、着色器及字体许可。TMP Settings 的全局回退字体使用项目内置的 `MenuChinese SDF`，覆盖换弹提示等沿用默认字体的中文文本。TMP 示例和本地归档文档仍由 `.gitignore` 排除。
- 从暂存文件创建的干净副本通过首次导入与编译。雷鸣工厂 Play Mode 验证了玩家预制体脚本、作战大厅选图、入局后的当前武器与波次初始化，以及弹药 HUD 实际使用中文回退字体。探针与 `.meta` 已移出临时副本的 `Assets`。

## 移除弃用的 Hovl Studio 内容（2026-12-09）

- 移除空的 `Assets/Hovl Studio` 文件夹元数据及 `docs/ThirdParty/Hovl Studio/` 内两份第三方说明。该素材目录已无实际资产，源码与 Authoring 不再引用该包。
- XM777 当前使用项目自有的 `Assets/Prefabs/Effects/XM777_Impact.prefab` 冲击波特效。历史记录中 2026-10-31 的外部爆炸引用结论已过时；自包含特效和运行时代码保留。

## 自修复磁暴塔玩法（2026-12-08）

- 正式定义为 `Assets/Resources/MagneticSelfRepairTurretDefinition.asset`，标识 `magnetic_self_repair_turret`。在地面选卡中装备，放置时扣 60 金币，固定占地 4×4 米，初始耐久 160。图鉴、卡片、槽位 HUD、血条及出售共用现有陷阱流程。
- `MagneticSelfRepairTrap` 在部署完成后寻找 8 米内最近的可伤害地面敌人，实体遮挡会阻断电弧。每 0.5 秒结算 12 点基础电伤，伤害通过敌人电抗。部署或上次造成伤害 3 秒后，受损塔每秒恢复 8 点基础耐久，恢复受最大耐久限制。命中同步停止恢复并切换放电表现。暂停使用缩放游戏时间。
- 常规升级通过伤害、维修及最大生命倍率接入，升级报价可预览三种数值。`MagneticSelfRepairArtAuthoring.UpdateGameplay` 定向更新正式资产和图标，完整美术生成也执行相同玩法接线。
- 磁暴塔进入怪物索敌名单，通用地面近战和自爆机器人取塔体边缘为交战点，裂颚猎犬遇到挡路的塔时停下啃咬。预制体的实体盒沿用安装包围盒，地面 `MonsterPathFollower` 每步按怪物碰撞半径截停。出售或摧毁后，原路线恢复通行。
- 雷鸣工厂场景验证有合法 4×4 落点。隔离 Play Mode 共通过 34 项检查，覆盖商店选卡、投影部署、扣款、索敌、电抗、暂停、修复、升级、出售、摧毁及换局。探针已移出 `Assets`，日志和图标预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MagneticSelfRepairTurret\gameplay\`。
- 碰撞修复后通过 52 项 Play Mode 检查，覆盖高速穿透、跨楼层与飞行移动、裂颚猎犬啃咬、自爆机器人，以及雷鸣工厂道路上的付费部署、怪物攻击和摧毁后续行。验证记录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MagneticSelfRepairTurret\enemy-targeting\facility-playmode.log`。

## 磁暴自修复塔美术（2026-12-08）

- 独立美术预制体为 `Assets/Resources/MagneticSelfRepairTurret.prefab`。四臂版含 89,544 个三角面，三张 4K PBR 图在 `Assets/Models/MagneticSelfRepairTurret/`。Unity 计算塔体尺寸为 3.776 × 3.776 × 2.296 米，底面从 y=0 起且不越过 4 × 4 米占地。
- 四套朝内的维修臂装在对角支脚上。FBX 分件原点对应各关节销轴，由 Authoring 绑定为 `RepairStationArm`。在 `SetRepairing(true)` 后四臂用 0.68 秒靠近塔芯，沿检修环往复短焊，复用维修站焊弧和飞溅；结束或放电时立即熄弧并收回。新版建模、配色脚本和工作源在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MagneticSelfRepairTurret\service-arms\`，子目录 `before` 保存改动前资产。Unity 编辑器采样 76 帧，检查了四向对称、焊距 55 毫米、焊点移动、中断、归位和放置预览，动作见同目录 `MR08-SelfRepair.gif`。
- `Assets/Scripts/TowerDefense/Traps/MagneticSelfRepairPresentation.cs` 只负责部署机械动作、电弧与修复回流视觉、核心玻璃发光和空间音效，提供世界落点放电、修复开关与按 Time.deltaTime 推进的接口。`Assets/Editor/Traps/MagneticSelfRepairArtAuthoring.cs` 用 `Tools/塔防/生成自修复磁暴塔美术预制体` 重建资产。正常放置 ghost 在 `TrapPlacementController.RebuildPreview` 保持折叠、暗场、静音。
- `MagneticSelfRepairTrap` 用实际命中位置调用 `PlayPulse(worldImpact)`，恢复耐久期间调用 `SetRepairing(true)`，攻击命中或修复结束时退出自修复表现。
- 完整源工程、声音母带、Unity 帧检查、渲染和 7 秒带声 MP4 在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MagneticSelfRepairTurret\`。Unity 编辑器验证了导入资产、放置预览和音画状态切换，采样 168 帧。临时探针在后续编译前已移出 `Assets/Editor/`。设计提案与验收边界见 `docs/design/自修复磁暴塔同类陷阱设计与接入方案.md`。

## 怪物索敌的陷阱名单（2026-12-08）

- `TrapInstance.CanBeTargetedByEnemies` 允许维修站（`repair-station`）、双联防空导弹发射架（`dual_missile_launcher_loaded`）、哨戒机枪（`auto_sentry_turret`）、XM777（`xm777`）和自修复磁暴塔（`magnetic_self_repair_turret`）。密集阵和 RG777 使用原陷阱实例和定义，继承相同资格。其他 ID 和无定义实例均跳过，已有 `Ignore Enemy Targeting` 仍可排除单个实例。
- 地面通用近战、裂颚猎犬挡路判定、飓风无人机和自爆机器人共用这一资格。`TrapPlacementGrid` 为名单上的实体地面陷阱补齐根碰撞盒，并在重建占格时恢复旧道路实例的实体碰撞。`TrapGroundCollision` 复用该碰撞盒计算地面移动净空、近战接触点和爆心到陷阱边缘的距离。密集阵和 RG777 沿用基础陷阱的碰撞盒。
- 雷鸣工厂 Play Mode 通过 153 项检查，覆盖四种基础陷阱和两个分支的付费放置、近战攻击、裂颚猎犬啃咬、自爆机器人、飓风无人机索敌资格、高速防穿透、出售后续行及旧道路触发器恢复。日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\EnemyTrapTargeting\all-solids-extended-playmode.log`。
- Unity 批处理通过 65 项索敌检查，覆盖 `Resources` 的 10 份陷阱定义、通用近战、飓风无人机、自爆机器人和两个四级分支的接线。移出临时探针及其 `.meta` 后，`GroundSpikeTrapValidation.Run` 通过 206 项断言。结果位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\EnemyTrapTargeting\`。

## FW-19 独立火焰特效（2026-12-08）

- 双击 `Assets/Prefabs/Effects/FlamethrowerFlameJet.prefab`，Prefab 模式会从已展开的火流开始预览。独立实例沿本地 +Z 持续喷射。8 个粒子系统分别表现点火、主火流、亮焰、蓝色焰心、脱落焰舌、尾烟、余烬和冷却烟。主火流、亮焰及焰舌共用 `Assets/Models/Flamethrower/FlameJet/TurbulentFlame.png`，这张 2048×2048 透明图集含 64 帧体积采样。
- 正式陷阱在 `Flame Origin/Spray Fx` 下嵌套同一预制体。`FlamethrowerFeedback` 按预热、喷射和冷却状态控制各层，起喷时以已展开的喷口到攻击盒远端的距离调整流速。进入冷却时余焰自然退散，停用时清除粒子。菜单 `Tools/塔防/生成火焰喷射器独立火焰` 定向重建资源并绑定正式陷阱；重建整机模型也会恢复挂接。
- 图集烘焙脚本、Unity 近景、雷鸣工厂实机短片和隔离测试记录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Flamethrower\FW19\FlameJet\`。
- 验收记录为制作目录下的 `tests-4.xml`。雷鸣工厂 Play Mode 完成付费部署、短矛无人机触发、持续喷射、余焰、出售清理与独立播放。单轮使目标生命从 50 降至 25。预制体模式预览及既有放置、范围、时序与反馈回归通过，临时探针已移出 Assets。

## 电弧发生器墙面陷阱（2026-12-08）

- 玩家在墙面选卡中选择「电弧发生器」后可花 40 金币安装在 2×2 格墙板上。固定喷口前方的 1×1×8 米攻击盒同时用于触发与命中。聚电 0.3 秒、放电 2 秒、冷却 1.9 秒；每轮对每个接触的敌人结算一次 20 点基础电伤，经过陷阱等级和敌人电抗修正。
- `ArcGeneratorAuthoring.Build` 重建正式陷阱、定义、选卡图标及独立特效 `Assets/Prefabs/Effects/ArcGeneratorDischarge.prefab`。单独打开特效可查看喷射形态。陷阱实例由 `ArcGeneratorTrap` 控制护板、锁扣、声音和电弧时序，放置预览收拢并暂停攻击。
- 定稿 FBX、2K 材质贴图及四段音效在 `Assets/Models/ArcGenerator/`。制作与验收目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ArcGenerator\`，含 Blender 工程、建模与音效脚本、Play Mode 探针、模型近景和带声音的实机短片。
- 在雷鸣工厂两处法线互相垂直的路侧墙板上完成付费部署和命中验证。25% 电抗的边界目标首轮扣 15；晚入场的多碰撞体目标首轮扣 20、二级次轮扣 25。图鉴、墙面选卡、收拢预览、飞行类别目标、敌人离场后继续喷射、出售与摧毁清理通过，结果见制作目录中的 `tests-3.xml`。

## 雷鸣工厂东西侧地面布防区（2026-12-07）

- Unity 与 MapForge 的双层设施源图为两条侧门路线各配置两片 8×8 米地面布防区。来向布防区中心为 `(x=±47, z=7)`，入厂弯道旁布防区中心为 `(x=±44, z=-27)`。两侧共 256 个开放的 1 米格，较原布局增加 64 格。
- 两份源图移开泵房及车间各一根立柱，并将西侧两处管箍沿管轴移出布防区。Unity 调整南侧弯道护栏，为两侧布防区留通道。完整生成应用新布局，菜单 `MapForge/Update Facility Wing Defense Pads` 可定向更新已有场景。
- 保存重载后检查了四片区域的支撑、净空、逐格镜像和基础哨戒机枪对接近路段的视线。两侧全部四条货运路线的扫掠校验、玩家侧门往返与共享陷阱网格校验通过。预览和备份位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/DoubleLayerFacility/side-defense-pads/`。

## 雷鸣工厂一层直角怪物道路（2026-12-07）

- Unity 与 MapForge 的双层设施源图同步更新了前门左右支路。两路沿 `x=±24` 直行，在 `z=-12` 横向汇入 `x=0`，再共用中路进入货运坡道。东西侧门在 `z=-18` 接入对应支路。
- `DoubleLayerFacilityAuthoring.GroundRoads.cs` 用矩形段拼接厂房一层的道路格，仅开放左右均有地面支撑和净空的配对格。门槛留出布防净空。完整 Build 使用同一规则，菜单 `MapForge/Update Facility Interior Ground Roads` 可定向更新现有场景并保留道路网格对象。
- Unity 已保存并重载正式场景，校验了一层 1,316 个可通行格与其中 1,264 个可布防格的逐格镜像、五个入口到坡道的寻路，以及通往二层核心走廊的货运路线净空。俯视图和本轮日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\interior-orthogonal-roads\`，原场景备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ground-road-traps\backup\20261207-233144-296\`。
- 前左入口右边和前右入口左边的缺口由 `z=-25` 的两根立柱压格造成。两份源图将柱中心从 `x=±18` 移到 `x=±17.5`，定向更新入口同步柱位。Unity 重载后验证新增的四格均可通行且可布防，仍逐格镜像。当前总计 1,320 个可通行格和 1,268 个可布防格，局部图为同目录下的 `front-entrance-edges-filled.png`。

## 裂脊角兽玩法与动作（2026-12-07）

- `RiftbackAuthoring.Build` 生成 `Assets/Resources/Riftback.prefab` 和模型目录中的 `Riftback.controller`。预制体沿用机械蜘蛛的 `MonsterPathFollower` 与 `GroundEnemyCombat`，由 `RiftbackAnimation` 按实际位移播放行走，并交替播放角撞和撕咬。共享近战组件支持可选前摇，裂脊角兽在目标仍可攻击时于前摇结束结算 24 点伤害。攻击间隔为 1.75 秒，0.75 秒前摇与动画接触时刻对齐，并随攻速减益延长。
- 雷鸣工厂第三波中路默认混刷一只裂脊角兽，移速 2.5 米/秒。`DoubleLayerFacilityAuthoring.UpdateFacilityRiftbackWave` 定向刷新现有场景，完整场景生成也包含该配置。`EnemyHealth` 的火抗配置为 −30%，火焰直击和燃烧均结算为 130%。
- `Assets/Models/BioSiegeBeast/Riftback.fbx` 含 23 根骨骼与九个蒙皮分件。Unity 以 Generic 导入，`Walk` 为 1.40 秒原地循环，`HornRam`（1.53 秒）和 `FangBite`（1.50 秒）均为单次攻击。三段均保持 MotionRoot 固定。
- 可编辑源文件、生成脚本、原静态 FBX 备份及动画预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\BioSiegeBeast\animation\`。重建使用该目录的 `animate_riftback.py`，它复用上一级的建模脚本，在网格合并前绑定牙齿、颚架和腿架。将动画导出件更新到正式路径时保留 Unity 的 FBX meta。
- Unity 编辑器逐帧采样确认三段时长、循环配置、首尾骨骼姿态和固定根节点。行走时两前蹄抬升约 0.23 米，两后蹄约 0.19 米。撕咬张颚 29°。日志为制作目录中的 `import-checked.log`。
- 隔离 Play Mode 从正式波次配置验证了裂脊角兽生成、地面追击、两段近战、退离取消、攻速减益、火焰直击和燃烧。连续追击发现 `MonsterPathGrid` 在命中路径目标后会留下搜索队列，已在每次搜索开始时重置队列长度。雷鸣工厂重载校验及 14 项地面战斗回归通过。预览、日志、场景备份与已移出的临时探针源码位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\BioSiegeBeast\gameplay\`。

## 放电减速陷阱外观与表现（2026-12-06）

- 定稿模型与贴图在 `Assets/Models/DischargeSlowTrap/`，制作源文件、Blender 自动备份、工作室渲染和音效源在桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DischargeSlowTrap\DS04\`。模型为 1.96 × 1.96 × 0.06 米四区检修踏板，含 16 片槽端退让盖。底色、法线与金属/光滑度通道均为 2K。
- `Assets/Editor/Traps/DischargeSlowTrapAuthoring.cs` 的 `Build` 生成 `Assets/Resources/DischargeSlowTrap.prefab`、`DischargeSlowTrap.asset` 与菜单图标。模型导入保留层级，以便部署动画驱动盖片。
- `DischargeSlowTrapFeedback` 在部署完成后按 2×2 米占格采样地面怪物的脚下分区，同步施加减速和蓝白放电。移速、攻速各按升级等级降低 10%、20%、30%、40%，最高等级暂沿用通用四级升级规则。撤下、离开或停用时清理对应来源，`EnemyHealth` 分别取两个属性的最大减速。放电不扣血。
- `MonsterPathFollower` 按当前移速倍率步进。通用近战、自爆机器人挥臂、裂颚猎犬啃咬读取攻速倍率。DS-04 预制体通过 `TrapInstance.CanBeTargetedByEnemies` 退出怪物主动选靶，通过 `WalkableFloorTrap` 维持道路通行。
- `DischargeSlowTrapAuthoring.UpdateGameplayPrefab` 定向更新现有预制体和定义，正式生成入口 `Build` 也保留接线。四区发光使用 Unity 内置 Quad，蓝白粒子引用持久化材质，两个对角各有四段等级指示。安装盒从踏板底部向上覆盖 0.06 米，避免把支撑地板判成安装冲突。
- Unity 共通过 16 项测试，含雷鸣工厂 `Ground Road 0` 的 2×2 放置校验、隔离 Play Mode 的付费放置和升级、四级移速 2→1.2 米/秒、近战间隔 1→约 1.67 秒、跨区、离开、移除和多源减速，以及 14 项通用地面战斗回归。测试报告和运行时截图位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DischargeSlowTrap\gameplay\`，临时测试源码和 meta 已移出 Assets。
- 项目 Unity `6000.6.12f1` 执行生成与验证均通过。验证记录 16 片盖、16 个电弧发射器、模型外廓 1.96 × 1.96 × 0.06 米及图标引用。预览为桌面素材目录内 `Studio.png`；导入后菜单缩略图为 `Assets/Models/TrapMenu/Icons/discharge-slow.png`。

## Assets 文档迁移（2026-12-06）

- 项目说明、设计方案和开发记录放在 docs。项目记忆入口为 docs/PROJECT_MEMORY.md，代码规范为 docs/代码规范.txt。
- 第三方说明与支持链接按原插件目录归档到 docs/ThirdParty。KINEMATION 和 TextMesh Pro 的本地归档沿用 Git 忽略规则。
- TextMesh Pro 的两份换行规则由 TMP Settings.asset 引用。Assets/Resources/UI/Fonts/OFL.txt 随字体资源打包，Assets/Readme.asset 由 URP 模板的编辑器脚本读取。

## RG777 炮口特效（2026-12-06）

- 菜单 `Tools/塔防/生成 RG777 炮口特效` 调用 `XM777VfxAuthoring.CreateRailMuzzle` 重建 `Assets/Prefabs/Effects/RG777_Muzzle.prefab`。分支生成器将其引用写入 XM777 正式预制体，`XM777Trap.FireAt` 按发射时的四级分支选择效果。
- Unity 编辑器用正式预制体触发基础型与升级型开火，核对了特效选择、炮口位置与方向、粒子发射、短闪熄灭和实例回收。63 帧预览及探针源码位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/RG777/firing/`。

## 正式陷阱与四级分支图标（2026-12-06）

- 基础陷阱在 `TrapDefinition.MenuIcon` 配置 Sprite，四级分支在 `TrapUpgradeCatalog.Branch.menuIcon` 配置 Sprite。图鉴、升级方向、确认、结果、选卡与槽位 HUD 共用 `TrapDefinition.ResolveMenuIcon`。运行时遇到缺少分支图标时显示基础图标，正式集成分支缺图会使编辑器验证失败。付费提交分支后，选卡列表、详情与 HUD 显示本局分支图标。
- `TrapSelectionMenuAuthoring.GenerateMissingIcons` 分别扫描陷阱定义与已集成升级分支。基础图标写入 `TrapDefinition.MenuIcon`，分支图标写入 `TrapUpgradeCatalog.Branch.menuIcon`。RG777 与密集阵均从目录配置的 `iconSourcePrefab` 生成分支 Sprite，保存到 `Assets/Resources/UI/TrapCodex/Branches/<TrapId>_<BranchId>.png`。两份定义目录中同一 `TrapId` 的基础图标由验证器检查是否引用同一 Sprite。
- Unity 编辑器批处理验证八个可选陷阱和两个已接入分支的图鉴、卡片及详情。通过正式菜单支付两次分支升级并核对方向、确认、结果及升级后的 HUD，同时验证分支缺图时回退和空槽。天花板测试件 `ceiling_test` 用于内部测试。预览、日志、预制体备份与已移出的探针源码位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapMenuIcons/shared-references/`。
- `TrapSelectionMenuAuthoring.RegeneratePhalanxIconBatch` 更新哨戒机枪的四级密集阵分支图标。RG777、密集阵分支预览与图标生成日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapMenuIcons/branch-icon-ownership/`。

## 四级分支放置预览（2026-12-08）

- `TrapPlacementController` 按槽位陷阱的 `TrapId` 读取本局已提交的分支。创建预览时复用 RG777 和密集阵的分支适配器，再收集材质用于合法与非法落点的着色。悬停时若分支 ID 变化则重建预览，因此同一槽位在升级或换局后会刷新。
- 分支预览沿用基础定义的占格与安装姿态。RG777 的支腿保持收拢，预览中的武器、分支适配器及碰撞体均停用。
- 隔离 Play Mode 使用两套正式预制体验证付费升级、同槽预览刷新、合法与非法落点着色、购买前后模型和落点一致，以及换局恢复基础外观。实机预览与测试记录位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapUpgradeSystem/placement-preview/`。

## 主菜单陷阱图鉴（2026-12-06）

- `GameStartMenuView` 在主菜单增加“陷阱图鉴”入口和两层可滚动图标页。顶层显示按 `TrapId` 去重的主陷阱；已集成且适配器可用的升级分支从顶层隐藏，点击主陷阱后详情页并列显示主陷阱和四级分支。现有条目为 XM777→RG777、哨戒机枪→密集阵；过滤 `ceiling_test`。图鉴只从未开局的主菜单打开，详情可返回主列表，返回大厅按钮和 Escape 可关闭图鉴。
- 主菜单预制体保存图鉴布局。首次打开图鉴时，用正式定义和升级目录生成卡片并读取图标，分支可用性复用 `TrapUpgradeRuntime.IsIntegratedBranchAvailable`。更换 Sprite 引用即时适用于下一次加载的菜单实例。
- `GameStartMenuAuthoring.GenerateAndValidate` 校验入口、两组分支结构、卡片图标和中文字体，并输出 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameStartMenu\command-lobby\trap-codex.png`、`trap-codex-xm777.png`、`trap-codex-sentry.png`。Unity `6000.6.12f1` 图形模式生成/验证通过，预览确认主列表与分支详情正常显示。

## 玩家陷阱槽位 HUD（2026-12-06）

- `TrapPlacementController` 挂载 `TrapSlotHUD`，在屏幕底部居中呈现五张卡片。图标通过升级服务读取，放置模式下的高亮读取 `SelectedSlot`，空槽用短横线表示。暂停和选卡菜单打开时隐藏。
- `TrapPlacementProjectionGunController` 的槽位键绑定同时供输入处理、选卡菜单和 HUD 使用。玩家可用主键盘或小键盘的 4–8 选槽。
- 雷鸣工厂 Play Mode 验证了五张真实图标、两组数字键、当前槽高亮、菜单显隐、出售清空和地图重载。确认 1920×1080 与 1280×720 均显示键位。截图和日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapSlotHUD/`，临时探针源码与 meta 已移出 Assets。

## 雷鸣工厂地面刷怪区域与车道分散（2026-12-06）

- `EnemySpawnPoint.GroundSpawnAreaSize` 定义按 `TravelDirection` 定向的出生矩形，`GroundRouteLateralSpread` 控制每波五档横向车道。候选出生点只取 `MonsterPathGrid` 开放格，先按入口/波次本地随机排序，再用最大间距选点，同波位置在候选格耗尽前不重复；零值保留旧单点行为。飞行刷怪仍沿用原有空中散布。
- `AuthoredMonsterRoute.GetRoute` 对长度至少 12 米的水平直线路段生成每米一个的横移采样点，并在路段末端 4 米平滑回中。带路径网格的入口只有在整段偏移采样格均开放时才启用该车道，坡道、楼内及网格未覆盖路段使用原路线。`MonsterPathFollower` 的任务路线仍用于战斗后恢复。
- `DoubleLayerFacilityAuthoring.Gameplay.cs` 在构建时为七个地面入口设置 6×4 米出生区域。车道上限取主路/侧路半宽减去当前地面预制体的横向碰撞半宽和 0.5 米净距，再限制在 3 米内。菜单 `MapForge/Update Facility Ground Spawn Distribution` 可定向更新现有场景，先备份 scene 与 meta，再运行玩法校验、保存和 `ValidateSavedScene`。本次备份为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ground-spawn-distribution\backup\20261206-020658-798\`。
- `AuthoredMonsterRouteTests`、`EnemySpawnDistributionTests` 与 `GroundEnemyCombatTests` 共 29/29 EditMode 用例通过，覆盖五档均衡、九只实际实例的刷怪、出生格有效性、路段回中、坡道保留、战斗后路线恢复、中心和两侧陷阱线覆盖，以及现有道路侧边陷阱攻击回归。测试结果和生成日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\EnemySpawnDistribution\`。
- 现有雷鸣工厂场景已定向更新并保存后重载校验通过，七个地面入口参数为 `6×4` 米 / `3` 米，四个空中入口保留 `0` 值。最终修正后未再次运行全量 `DoubleLayerFacilityAuthoring.Build`，后续完整重建仍应按项目规则验证。

## 飓风无人机机炮外观与开火表现（2026-12-06）

- `Assets/Models/HurricaneDrone/HurricaneDrone.fbx` 更新机炮的分段炮管、内凹炮口、后坐滑轨和抛壳槽。炮口仍挂在 `Gun_Recoil/BoreTip` 下，`Gun_Pitch/CaseOutlet` 标记抛壳点。空弹壳模型和表面贴图为同目录的 `SpentCase.fbx` 与 `SpentCase.png`。
- 30 mm 机炮外形参考现实直升机机炮收紧：炮口内径 30 mm，机炮总长约 1.7 m。源脚本在桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\cannon-pass\build_cannon.py`，重新导出后运行 `HurricaneDroneAuthoring.CreateAll` 更新 FBX 导入和预制体。
- `HurricaneDroneAuthoring.CreateAll` 生成共用开火特效 `Assets/Prefabs/Effects/HurricaneDroneGunfire.prefab`，并绑定到表现和敌人预制体。逐发事件在最新骨骼姿态下生成短闪、火星、炮口烟、抛壳口烟及一枚弹壳。世界坐标粒子保留原位，弹壳按重力下落并与静态表面碰撞。无人机停用后存活粒子继续播放至回收。
- 桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\cannon-pass\` 保存 `build_cannon.py`、`build_spent_case.py`、Blender 源、实机连发动图和日志。临时探针源码已移出 Assets。
- 隔离 Play Mode 使用正式怪物预制体对横移陷阱完成两组三连发，六次炮口闪光、目标生命 100→64、后坐行程 0.135 m、发射时最大跟瞄偏差 0.473°。验证了侧后方逐发抛壳、触地弹跳、目标丢失后恢复飞行、重新捕获、停用后残留粒子播放和回收。

## 双联防空导弹弹体生命值

- `MissileLauncherWeapon` 的 `Missile Max Health` 默认 5，装填模型、自定义预制体和后备弹体走同一个 `MissileProjectile.Initialize` 初始化入口。已发射弹体使用按模型包围盒生成的触发式命中盒，装填在轨上的弹药仍是发射器的视觉模型。
- 后续敌方拦截可显式查询触发体（`QueryTriggerInteraction.Collide`），通过 `MissileProjectile.IsTargetable` 确认可受击，再调用 `TakeDamage(float)`。致命命中关闭受击盒，就地播放空爆，复用 `Destroyed` 清理尾焰和发射器在途计数。被拦截的弹体不会结算命中或溅射，接触、近炸和超程引爆仍使用各自原有伤害流程。
- 编辑模式的发射器与炮塔测试共 25/25 通过。隔离 Play Mode 使用正式预制体验证了扣血、空爆位置、尾焰脱离及回收。临时源码已移出 `Assets/`，验证日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DualMissileLauncher\InterceptionTests\20261218-202448-130\`。

## 导弹追踪类型（2026-12-05）

- `MissileTrackingType` 提供 `Infrared` 与 `Radar`。`MissileLauncherWeapon` 在发射时把配置复制到每枚 `MissileProjectile`，后续干扰物可读取 `MissileProjectile.TrackingType`。双联防空导弹由生成器指定为红外，旧资产缺少该字段时也默认为红外。
- `MissileGuidanceMode` 继续决定是否在飞行中刷新拦截点。追踪类型目前用于标记导弹的传感器类别，干扰效果留待后续实现。
- Unity 编辑器探针覆盖正式预制体的红外出弹、后备模型和自定义预制体的雷达出弹，以及雷达搭配固定拦截点。`MissileLauncherWeaponTests` 18/18 通过，临时探针和测试源码均已移出 Assets。

## 地面步兵命名（2026-12-05）

- 普通地面小怪为「蒙面突击兵 / Masked Assault Trooper」，快速小怪为「轻装追击兵 / Light Pursuit Trooper」。`MonsterSpeciesCatalog` 统一提供名称，`EnemySpawnPoint` 根据本次实际使用的预制体接入运行时对象名、击杀提示和核心预警。
- `Assets/Prefabs/MaskedAssaultTrooper.prefab` 和 `Assets/Prefabs/LightPursuitTrooper.prefab` 是对应的游戏预制体。通过 Unity 原地重命名，已核对两个 GUID 与根对象 fileID。现有 `MaskedSoldierAuthoring` 和 `FastRunnerAuthoring` 批处理入口生成新名称的预制体，Unity 菜单使用正式中文名。
- 雷鸣工厂构建场景有蒙面突击兵的引用，轻装追击兵通过隔离混刷验证。Play Mode 探针通过运行时对象名、击杀、接近核心和突破文案的断言。`Tests~/Editor/FastRunnerTests.cs` 使用现行预制体路径与名称。

## 更换已放置的陷阱（2026-12-05）

- `TrapPlacementController` 启动和切换单场景地图时将五个陷阱槽重置为空。选陷阱菜单只在已装备的槽位右上角显示 ×，直接操作对应槽位；无已部署实例时立即清空，有实例时沿用出售确认，完成后留在选卡页。经济 UI 回归源码位于 `Tests~/Editor/EconomyUITests.cs`。
- `EconomyUITests` 通过 8/8，覆盖开局空槽、地图加载回调、出售未选中槽位、取消、退款与无部署直接清空。运行截图和测试报告位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapSelectionMenu\slot-sale\`，临时测试源码及 meta 已移出 Assets。
- `TrapSelectionMenu` 在更换或清空槽位前，按 `TrapId` 跨放置网格检查要换下的陷阱。Canvas 确认弹窗显示待售数量和金币，取消或按 Esc 回到原槽位与筛选页。确认时重新统计，数量或返还金额有变化时更新报价。
- `TrapSaleService` 沿用单个陷阱的回收比例，整批校验后一次返还并释放全部占格，再完成槽位更换。编辑器探针经过正式购买服务和卡片按钮，覆盖跨网格批量出售、取消恢复、余额溢出、清空槽位与弹窗期间最后一个陷阱被销毁。
- 隔离 Play Mode 验证确认和取消按钮、售出陷阱同帧停用与下一帧销毁。预览和验证日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapSelectionMenu\replacement-sale\`。键盘输入未通过批处理注入验证，临时探针源码及其 meta 已移出 Assets。

## RS-04 四臂维修站（2026-12-04）

- 正式预制体为 `Assets/Resources/RepairStation.prefab`。底座、升降送丝头、卷盘和四套焊臂共 38,146 个三角面。定稿 FBX 和三张 2K 表面贴图位于 `Assets/Models/RepairStation/`。
- `RepairStationDeployment` 使用购买后的一秒部署进度。预览与购买首帧共用收起姿态，四脚分别向外移动 0.16 米，冷却头上升 0.21 米。工作中的卷盘按同时焊接的工具头数量转动。
- `RepairStationTrap` 在实际回血后锁定该侧目标，`RepairStationArm` 驱动肩、肘和腕部，`RepairWeldEffect` 在工具头与工件之间显示弧光，在接触面生成飞溅和短暂蒸气。编辑器从地面陷阱的网格三角面采样到 `RepairContacts.asset`，运行时将采样点绑定到所选零件。更换地面陷阱模型后执行 `RepairStationAuthoring.CreateAssetsBatch` 刷新表面点库。图形模式下的 `GenerateAndPreviewBatch` 也会重新渲染维修站选卡图标。
- 桌面制作目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\RepairStation\service-cell\`。先以 Python 执行 `surfaces.py`，再用 Blender 执行 `assembly.py`。该目录保存旧资产备份、工作室渲染、工程源和 `RS-04-unity.gif`。
- 隔离 Play Mode 通过正式预览和付费放置入口，验证占格、首帧姿态、伸脚升降、目标表面焊点、送丝转动、邻接哨戒机枪 30→55→80 耐久和销毁目标时熄弧。编辑器另验四向维修及买卖。临时探针及其 meta 已移出 Assets。

## XM777 命中爆炸（2026-12-04）

- 正式炮塔与 RG777 分支共用 `Assets/Prefabs/Effects/XM777_Impact.prefab`。从 `XM777VfxAuthoring.CreateImpactPrefab` 可单独重建六层效果。翻滚破片、短闪和烟尘复用 `Assets/Models/DualMissileExhaust/` 下的网格与粒子材质。
- `XM777VfxPlayback` 只把地表波前与尘裙投到命中点下方可用的地面。其余粒子以原预测点为中心。伤害由 `XM777Trap.Detonate` 统一结算。
- XM777 EditMode 回归 64/64 通过。雷鸣工厂编辑器内通过正式炮塔的 Detonate 入口渲染，逐帧图与动图在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/XM777/ground-impact/facility/`。

## 非方形陷阱预览旋转接口（2026-12-04）

- `TrapDefinition.AllowPlacementRotation` 是开发者逐陷阱授权开关，默认关闭；开启后，非方形地面陷阱可在放置模式按 E 让预览按水平四分之一圈递增旋转。关闭或不满足几何条件时，按 E 无动作且不显示旋转提示。切换槽位/定义或退出放置模式会重置角度；放置模式外 E 仍拆除瞄准陷阱。
- 当前只旋转预览模型。`TrapPlacementGrid` 的占格矩形、购买/创建接口及 `TrapInstance` 尚未接收或持久化方向，因此实际购买仍按定义原始长宽与朝向完成。实现 2×4 米等陷阱的真实旋转时，需将方向接入悬停选格、网格标记、放置校验、购买创建、占用重建与实例朝向，并覆盖墙面/道路等网格类型。

## 防空导弹空爆特效（2026-12-02）

- `MissileProjectile.Explode` 在起爆点生成独立的 `Assets/Resources/MissileAirburst.prefab`。在预制体中可调整中心闪光、高温气团、翻滚破片、炽亮短迹、扩散波前和根节点残烟。粒子关闭碰撞与触发，残烟播完自动销毁整组特效。导弹自身统一结算直击与溅射。
- 雷鸣工厂 Play Mode 验证近炸与超程自爆，重复起爆只生成一次。三个初始 100 血的目标分别剩 55、77.5、100 血。实机动画、逐帧图、生成脚本及探针在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DualMissileExhaust\airburst\`。

## 地刺四针单元与部署（2026-12-03）

- 正式预制体 `Assets/Resources/GroundSpike.prefab` 在 2×2 米底板上排列 4×4 个针盒。`Spikes` 下每个 `Cartridge_*` 网格含四枚细钉，待机针尖高度 0.07 米，攻击行程 0.46 米。底板使用单独展开的 `DeckSurface.png` 绘制位置编号、警示条和边缘磨损，护盖和细钉使用各自的涂层、拉丝纹理。
- `GroundSpikeTrapAuthoring.CreateAssets` 接入四对 `Shutter_*` 排级网格。`GroundSpikeTrap` 订阅 `TrapInstance.DeploymentStarted`，四排护盖跟随一秒部署进度依次滑开。`TrapPlacementController` 将放置预览保持在合盖状态。原有攻击动画独立驱动 `Spikes`。
- 在桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GroundSpike\` 下先运行 `quad-needle/paint_surfaces.py`，再用 Blender 执行 `build_ground_spike.py`。从 `quad-needle` 将定稿 FBX 和三张贴图复制到正式模型目录，再执行 `GroundSpikeTrapAuthoring.BuildAndValidate`。素材目录含 Blender 源文件、前版备份、渲染图和 Unity 部署动图。
- 正式预制体在编辑器通过 205 项断言。雷鸣工厂 Play Mode 从地图网格放置，验证预览合盖、分排部署、部署中不造成伤害，以及部署后一次攻击令目标生命从 100 降至 60 并收针。运行探针已移出 Assets。

## 地刺模型与表面材质（2026-12-03 初版）

- 最终模型仍由 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GroundSpike\build_ground_spike.py` 生成；修正为当前用户桌面路径。`Assets/Models/GroundSpike/GroundSpike.fbx` 保持 2×2 m 安装面和 16 根独立可动刺，新增孔口护环、锁紧件、加固边梁与活塞壳体。运行逻辑和三态位移动画未变。
- `PlateSurface.png` / `SteelSurface.png` 是最终平铺表面纹理，脚本同步输出至模型目录；`GroundSpikeTrapAuthoring.AssignMaterials` 将它们绑定到 URP `_BaseMap`，重建时会备份现有材质。
- Blender 三态图与源文件在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GroundSpike\`。Unity 6000.6.11f1 `GroundSpikeTrapAuthoring.BuildAndValidate` 与图形模式 `RenderPreview` 均通过；结构校验覆盖 2×2 m 底盘、16 根刺、材质和既有攻击/放置契约。未做主场景 Play Mode 人工验收。

## 双联防空导弹发射声画（2026-12-02）

- 成功出弹后，`MissileLauncherWeapon.LaunchOneMissile` 按管号调用 `MissileExhaustFx.FlashRail`，从该管喷嘴触发短闪和固定位置的点火烟声。飞行段由 `Resources/MissileFlightEffects.prefab` 管理，预制体中可调火焰、烟团和两个空间音源。贴图、材质与原创合成 WAV 位于 `Assets/Models/DualMissileExhaust/`。
- 飞行烟迹按实际位移采样，命中时补齐最后一段。尾焰停喷后，发动机声短暂淡出，烟迹留在世界坐标继续扩散。点火烟团和飞行烟迹各自到期回收。
- 隔离 Play Mode 用正式发射器完成双发齐射，逐管短闪、双音源接线、飞行烟粒、命中后留烟与回收通过。四张实机渲染图、双发合成试听、生成脚本和本次探针在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DualMissileExhaust\launch-presentation\`。尚未做雷鸣工厂主场景人工混音试听。

## 雷鸣工厂外围景观（2026-12-02）

- `DoubleLayerFacilityAuthoring.Peripheral.cs` 生成厂区道路和远景地形、正门门卫与地磅、后场三座装卸仓库、西侧沉淀池和涵洞、东侧铁路装卸站。场景对象统一挂在 `Facility Peripheral Scenery` 下，使用 `Assets/Models/FacilityPeriphery/Scenery.asset` 内按区域和材质合并的网格。东侧保留原厂内轨道止挡，外侧装卸轨接向远郊，避开既有锅炉房。
- 完整 Build 包含外围景观。`MapForge/Update Facility Peripheral Scenery` 先备份场景与景观资源，再定向更新。`MapForge/Preview Facility Peripheral Scenery` 重载校验并输出六个角度。纯渲染组只包含 Transform、MeshFilter 与 MeshRenderer，既有路线、波次和陷阱网格沿用原生成链。
- 项目指定 Unity 批处理通过场景重新载入、货运净空、FPS 胶囊通行与陷阱网格校验，七路地面走廊实测可放置 5,376 格。六张预览、场景备份与日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\peripheral-scenery\`。未做人工 Play Mode 验收。

## 雷鸣工厂两侧小门直角路线与护栏（2026-12-01）

- `DoubleLayerFacilityAuthoring.SideLanes.cs` 将泵房、车间两路在外场的 `mouth/turn` 和 `shutter/apron` 节点分别对齐到 `|x|=105` 和 `|x|=49`。从出怪口到小门的运行时任务路线都沿 X/Z 轴，其中卷帘门至小门段有两个直角弯。完整 Build 和 `MapForge/Update Facility Ground Interception Roads` 共用入口，怪物格与占道路面陷阱格共用矩形段，每个门槛仍留布防净空。
- 每侧由 8 段混凝土底座、双层钢护栏和琥珀色反光片标出路缘。`|x|=40` 保留原检修路的横穿口，地面用琥珀色标线标识。护栏带实体碰撞，转角拓宽以容纳货运校验代理。
- `UpdateGroundRoads` 与 `RenderFacilitySideLanePreview` 均通过项目指定 Unity 批处理。保存前后校验包含两条入口的轴对齐、怪物格连续、路面陷阱格支撑、8×12 米货运代理转身及真实 FPS 胶囊穿越检修路。每侧地面路线 1,174 / 1,278 格可布防。未运行 Play Mode 波次。预览、备份及日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\side-door-lanes\`。

## 雷鸣工厂两侧小门地面陷阱网格（2026-12-01）

- `DoubleLayerFacilityAuthoring.GroundRoads.cs` 对 `route-cargo-pump-door` / `route-cargo-workshop-door` 周边地面格执行左右镜像交集，并从受支撑的共同开放格中选择最大连续矩形；两门窗口各为 20×12 米，窗口内不能组成配对矩形的格子关闭。保存场景校验会断言左右逐格对称且矩形无缺口。
- 使用项目指定 Unity 6000.6.11f1 执行 `DoubleLayerFacilityAuthoring.UpdateGroundRoads`，场景重建、Gameplay 校验和重新载入校验通过。七路地面走廊总可放置 4,882 / 5,214 格（93.6%），泵房/车间两路各 938 / 1,047 格（89.6%）。覆盖图、场景备份与日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ground-road-traps\`。

## 雷鸣工厂七路占道拦截（2026-12-01）

- 普通地面路线允许怪物通行与实体陷阱放置双权限。生成入口为 `DoubleLayerFacilityAuthoring.GroundRoads.cs`，完整 Build 自动调用。菜单 `MapForge/Update Facility Ground Interception Roads` 在现有工厂场景中定向生成并备份。两张地面掩码分别覆盖 0 m 和 −1 m 路段，共用路段按一米格去重。出生点周围 2.5 m、门槛和缺少支撑的格子留空。
- 重新载入后实测可建 5,050 / 5,214 格（96.9%）。正门左中右分别为 1,266/1,288、1,132/1,152、1,266/1,288，后场两路各 70/84，东西翼各 1,011/1,047。原有两块核心侧高台各 64 格。
- 地面近战对挡住任务路线的实体按占地边缘接敌。七入口实际生成怪物的 Play Mode 探针逐路验证投影选格、哨戒机枪放置、怪物锁敌扣血、拆毁后继续行进，另测横排、回收、地刺、贝蒂，共 11 个场景。探针临时提高怪物生命以观察完整拆毁过程。源码在 `Tests~/Editor/FacilityRoadCombatProbe.cs`，只在批处理运行时暂存于 Assets/Editor。
- 覆盖统计、俯视图、场景备份及日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ground-road-traps\`，备份中最早的一份是本次改动前的工厂场景。

## 雷鸣工厂核心侧二层放置区（2026-12-01）

- 二层核心侧左右两块 upper-defense--1--2 / upper-defense-1--2 均为 8×8 米，要求各有 64 个可放置格。DoubleLayerFacilityAuthoring.Gameplay.cs 不用单个地板 Collider 的 bounds 裁切这两块网格，避免分块地板误删有效列；仍按怪物路线屏蔽格子，并逐格验证实际地面支撑。
- ValidateFacilityGameplay 固定断言上述两格数为 64。Unity 重建及重新载入校验通过，陷阱网格共 45 套；生成后总可用 1 米格数由 1588 增至 1620。

## 雷鸣工厂道路墙面陷阱挡板（2026-11-30）

- `DoubleLayerFacilityAuthoring.RoadsideWalls.cs` 生成 14 块亮橙色挡板。正门三条路各配两块 6 列挡板，后场两条坡道和东西两翼进厂路各配两块 4 列挡板。各朝车道的静态支撑面开放两行 1 米网格，共 136 格。后场挡板为 z=116 的横向通道留出净空。
- 完整 Build 会生成挡板。`DoubleLayerFacilityAuthoring.UpdateFacilityRoadsideWallPanels` 可以在现有场景内更新挡板并备份场景。`RenderFacilityRoadsideWallPreview` 校验已保存的场景并输出四个方向及正式墙面陷阱安装近照。旧网格清理入口保留这组挡板。
- Unity 编辑器校验通过 45 套网格、挡板各格支撑、各列起点的 2×2 火焰喷射器放置、玩家通行及怪物几何路线。编辑器实际安装预制体验证对齐并生成近照，未做人工 Play Mode 验收。备份和预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\roadside-wall-panels\`。

# 机械蜘蛛新怪物（2026-11-30）

## 雷鸣工厂东西横路与侧门对齐（2026-12-11）
- 一层厂内东西横路从 16 米收为 8 米，与两侧小门接驳路共用 Z = -18 米轴线及 Z = -22 至 -14 米边界。
- 系统用同一宽度生成通行网格与陷阱布防网格。为让开横路南缘，原先 Z = -25 米处两块 8×8 米布防区及其边线对称移至 Z = -9 米。Unity 和 MapForge 地图源同步，定向更新会重建搬移的布防格。
- Unity 定向更新及保存重载校验通过。厂内有 1,056 个通行格和 976 个道路布防格，验证包括两侧门槛、正门支路、货运路线及左右镜像。

- 当前定稿为 `cooling-pass` 版。桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MechanicalSpider\build_mechanical_spider.py` 读取 `armor-pass` 图集，导出 49 个网格、88,640 个三角面的 FBX。双钳前伸方向加长 37%，锯片加长 50%。新增腹部五片叠甲、成对管路、腿根叉耳与钳臂导向套。Unity 量得宽 4.96 m、长 6.30 m，12 个散热弱点与四个武器节点通过校验。
- `MechanicalSpiderEnemy` 读取 `GroundEnemyCombat.CurrentTarget`，以实例属性块将眼睛从青蓝切换为红色。以背甲前缘为轴，后缘在锁敌时向前上方翻开 60°，失去目标后回落。Unity 隔离 Play Mode 通过待机、发现玩家、失去玩家、发现陷阱、失去陷阱五个阶段，两个目标均在近战范围外触发。预览图及日志在桌面同目录的 `cooling-pass\`，上版备份为 `backup-cooling-20261130-221836\`。

- 工业装甲版定稿 FBX 含 46 个刚体网格、76,776 个三角面（初版 25,228）。八腿采用从胯轴上扬至膝轴再下折至足尖的待机姿态。Unity 实测宽 4.96 m、长 5.72 m，背甲最高 2.14 m、最低膝轴中心 2.64 m。主碰撞盒取自机身，散热弱点随 12 组散热口重新定位。
- 桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MechanicalSpider\` 内的 `paint_spider.py` 生成三张 2K 底色、切线法线、金属度/光滑度图集；`build_mechanical_spider.py` 与 `spider_mesh.py` 生成模型、源文件及三个观察角度。FBX 与贴图从 `armor-pass\` 定稿后复制到正式模型目录，再运行 `MechanicalSpiderAuthoring.BuildAndValidate`，通过 ModelImporter 绑定 URP 材质。Unity 预制体图为 `armor-pass\unity-prefab.png`，旧版副本在 `backup-20261130-215806\`。
- Unity 校验覆盖逐腿膝高、足底接地、材质、12 个弱点和四处武器接线。预制体已将头部转向移动用的 +Z，钳臂出击偏移换算至 FBX 父节点坐标。编辑器探针确认钳臂沿目标方向前伸 0.32 m、锯片转动、两者可复位。未做主场景 Play Mode 实战。

- 初版模型 `Assets/Models/MechanicalSpider/MechanicalSpider.fbx` 由桌面素材目录 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MechanicalSpider\build_mechanical_spider.py` 生成；Blender 源文件、脚本和预览图都在该目录。预览为 `mechanical-spider-preview.png`。模型含八条多节步足、双钳与双链锯、封闭式雷达面板和顶部/侧面散热口；Unity 导入包围盒约 4.98 × 4.95 × 3.31 m。
- `MechanicalSpiderAuthoring.BuildAndValidate`（菜单 `Tools/Tower Defense/Mechanical Spider/Build Prefab`）生成 `Assets/Resources/MechanicalSpider.prefab` 和 URP 发光散热材质 `Assets/Models/MechanicalSpider/Materials/MechanicalSpider_Vent.mat`。预制体复用 `EnemyHealth`、`GroundEnemyCombat`、`MonsterPathFollower`，攻击由地面怪现有逻辑索敌并对玩家/陷阱结算；`MechanicalSpiderEnemy` 驱动钳臂/链锯动作和散热口脉冲。12 个面板级 `EnemyWeakPoint` 各自带独立 BoxCollider，倍率 2.5。
- 初版的 `MechanicalSpiderAuthoring.BuildAndValidate` 通过：尺寸约束通过，12 个弱点、四个武器 Transform 与 Resources 预制体接线齐全。日志和 Blender 预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MechanicalSpider\`。尚未把该预制体写入雷鸣工厂波次配置，需在出怪口逐波设置 `MechanicalSpider.prefab`；未做 Play Mode 攻击演出或实际弱点命中验收。

# ProjectAlphaOperationStriker 项目记忆

## 枪械命中准星反馈（2026-12-01）

- `EnemyHealth.ApplyWeaponDamage` 将本次实际扣血与击杀归属分别返回给 `FPSHitscanShooter`。实际扣血触发 `HipFireCrosshairUI`，准星中心间距从当前值的 40% 在 0.11 秒内恢复。`WeaponScopeSight` 复用同一动画驱动 MGX5 镜内分划。
- 命中 `EnemyWeakPoint` 时，准星两侧额外亮起 0.16 秒的金色双竖线。霰弹的后续普通命中保留弱点标记，击杀仍走原确认动画和音效。
- 独立 Unity 项目使用正式命中结算与准星代码通过 11 项断言，覆盖普通与弱点命中、霰弹混合命中、完全抵抗和反馈清理。原项目批处理因现有网格编辑器脚本缺少 `GridPermission` 而中止，未进行主场景视觉验收。探针及日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Crosshair\hit-feedback-20261201-221636\`。

## 霰弹枪逐颗命中与伤害（2026-11-30）

- `FPSHitscanShooter` 仍通过当前武器弹量变化进入 `FireHitscan`。`WeaponClass.Shotgun` 默认在相机瞄准方向的 4° 半角内发射 8 颗弹丸。弹丸数与角度可在组件的 Inspector 调整。其他武器沿瞄准方向使用单条射线。
- 先取得所有弹丸各自的首个有效碰撞，再逐颗结算。整发基础伤害均分，距离衰减、目标类型、弱点倍率和伤害抗性按每颗实际命中计算。`WeaponDamageStats.DefaultsFor` 会移除实例名尾部的 `(Clone)`，让 `KXG12` 等型号走同一套分类。
- Unity 编辑器批处理探针通过 14 项断言，覆盖三把霰弹枪的实例分类、近距整发伤害、多目标、弱点与抗性、距离衰减、遮挡及步枪单发。探针源码和 `.meta` 已清理，未做主场景人工射击验收。

## 游戏事件声画反馈（2026-11-30）

- 新增 `Assets/Scripts/TowerDefense/UI/GameEventFeedbackUI.cs`，运行时自建常驻反馈 HUD：波次等待最后十秒逐秒提示/音调、首只敌人生成时开波提示、击杀确认与连杀提示、敌人进入核心 14 m 范围时预警、实际漏怪时强烈提示。视觉由屏幕横幅与短色闪组成，音效由短音调运行时合成，无新增资源依赖。
- `EnemyInstance.Spawned` / `Resolved` 提供唯一生命周期事件；地面和飞行怪都通过同一 `Initialize` / `TryResolve` 路径接入。预警每只敌人仅出现一次，重开场景或波次清理计时状态。
- 击杀和连杀提示在右上角列表显示。每条保留 4 秒，最多 5 条，新击杀置顶，最旧条目从底部移除。列表与波次、核心预警横幅独立显示，切换场景时清空。
- 验证：项目指定 Unity `6000.6.11f1` 执行 `DoubleLayerFacilityAuthoring.ValidateSavedScene` 成功，日志含 `Exiting batchmode successfully now!` 与 `FACILITY_WING_WALK_PASS`；编译阶段无本次脚本错误，输出为既有弃用 API/未使用字段警告。未做人工 Play Mode 听觉与视觉验收。

## 哨戒机枪密集阵分支外观（2026-12-06）

- Phalanx Blender 生成源仍位于桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Phalanx\phalanx_build.py`，定稿模型 `Assets/Models/Phalanx/Phalanx.fbx` 更新为 160 个网格、约 3.01 万三角面。细节含六管加工炮口、底座检修缝/紧固件、炮塔侧板螺栓与雷达阵面格栅；支脚横向尺寸收至 1.72 m，炮组后移后最终包围盒 1.72×2.12×1.98 m。
- `PhalanxTrapAuthoring.EnsureMaterials` 生成 256 px 中性涂层颗粒/磨损表面图并绑定 URP/Lit 材质，重复生成会覆盖贴图。材质调为低饱和浅军绿与工业金属色。`PhalanxFireFx` 枪口火光使用径向火舌纹理，`SentryShellEjector` 的弹壳网格含锥肩、抽壳缘、弹口和黄铜颗粒纹理。
- `PhalanxTrapAuthoring.CreateAssetsBatch` 生成 `Assets/Resources/PhalanxVisual.prefab`，由哨戒机枪四级分支适配器加载。该视觉预制体复用哨戒机枪的陷阱实例和占格。目录以 `auto_sentry_turret` / `phalanx` 注册分支。
- 使用 `PhalanxTrapAuthoring.ValidateBatch` 校验视觉预制体、轴系、材质和安装范围。`PhalanxPreview.RenderPreviewBatch -WithGraphics` 将预览写入 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Phalanx\branch-only\preview\`。

## 投影枪模拟输入上升沿回归（2026-11-29）

- Stage 8 在模拟 `Digit4` 后，`QueueStateEvent` 会更新键盘按住状态，但 Unity 该输入更新下 `wasPressedThisFrame` 未置位；投影枪控制器只查帧边沿，因此原断言未进入放置模式。控制器现在同时检测 1–8 主键盘/小键盘的按住态上升沿，并对左右鼠标按钮作同样处理，仍保留原生 `wasPressedThisFrame` 路径。键盘/鼠标设备更换时重置对应边沿缓存。
- Stage 8 探针使用手动 Input System 更新，再调用真实放置与投影枪控制器的 `Update`，以稳定验证合成设备状态。阶段 7/8 契约校验通过 **12 项断言**。完整 Stage 8 已越过 `4` 键、放置购买、右键和按 `1` 退出断言，但在 KINEMATION 普通武器射击断言失败，合成鼠标状态未触发该输入链；因此不记录为 Stage 8 全通过。临时测试源码仅经 runner 暂存，结束后已清理。

## 三路汇合地图与编辑器工作区退役（2026-11-29）

- 移除 `THREE_ROUTE_MERGE_MAP`、`EditorWorkspace` 及其场景 GUID。现有 Build Settings 只启用 `DOUBLE_LAYER_FACILITY.unity`（雷鸣工厂），大厅通过 `MapSceneCatalog` 读取该配置。
- 移除旧地图的内置源 `Assets/mapforge-world.json`、启动自动导入、旧地图专用编辑菜单及工作区退出钩子。手动导入和 MapForge 实时同步继续服务其他地图，并拒绝为这两个退役名称生成场景。`Open-UnityWorkspace.ps1` 按项目配置启动 Unity，由 Unity 恢复场景布局。
- 大厅跨场景测试使用运行时之外临时保存的空场景，测试结束后一并清理该场景、测试源码及各自的 `.meta`。
- 经济与投影枪的场景测试改用雷鸣工厂，持久源码放在 `Tests~/Editor`。移除只适用于旧场景道路布局的断言，地刺的放置与通行性验收仍使用隔离网格。
- Unity 大厅 Play Mode 验收 2/2 通过。清理临时源码与场景后，`DoubleLayerFacilityAuthoring.ValidateSavedScene` 在正式配置下通过，覆盖雷鸣工厂路线、出怪口及 31 套陷阱网格。
- 投影枪 Stage 8 在雷鸣工厂进入 Play Mode，仍在探针模拟数字键 4 的断言失败，与旧场景已记录的失败点一致。测试临时源码及 `.meta` 已清理。

## 陷阱升级入口整合至选择界面（2026-11-29）

- 陷阱分配页中，每张有效陷阱卡始终显示自身升级箭头；卡片主体仍分配到当前槽位，箭头打开该陷阱对应的既有升级确认/方向流程。旧的全局“选择/升级”标签不再创建，已序列化的旧标签由 `TrapSelectionMenuView.EnsureUpgradeUI` 隐藏。
- `SetPreview` 与运行时刷新均显示卡片升级箭头，并隐藏旧标签，使编辑器 Canvas 预览与实际选择页一致。升级状态、报价和付费逻辑未改变。
- Unity `6000.6.11f1` 下 `TrapSelectionMenuAuthoring.ValidateAndPreviewBatch` 图形模式通过；`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapSelectionMenu\menu-default.png` 已目视确认箭头显示且旧标签消失。未做人工 Play Mode 点击验收。

- 点选卡片分配槽位后，选择菜单保持打开并刷新槽位显示。若更换需要先出售场上陷阱，确认后也回到当前选择页。普通或分支升级付款成功后自动收起升级窗口，并刷新卡片等级和余额。
- 三级陷阱的升级箭头直接打开四级升级窗口。普通及分支方向的报价、属性和可用状态在同一列表显示，需选定方向后在同一个窗口确认。取消直接回到选卡页，成功付款后恢复菜单交互。
- `TrapSlotHUD` 每帧只读取当前钱包的升级服务。钱包缺失时用基础图标，钱包创建仍由经济系统的启动与场景切换入口负责。
- 经济界面、Canvas、升级窗口、密集阵入口与升级付款自动化共通过 77/77。清理临时测试源码及 meta 后，图形模式预览确认四级方向和确认按钮同时显示。报告和预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapSelectionMenu\level-four\`。

## 无人机视角天空亮度（2026-11-28）

- `DroneControlSession` 每次切入无人机时沿用当前玩家相机的天空清屏、背景色、HDR 和 URP 后处理设置。Volume 使用玩家相机配置的触发点，默认取玩家相机位置，使局部调色也与玩家视角一致。正式无人机预制体原先没有 URP 相机数据，默认绕过了玩家启用的后处理。
- 雷鸣工厂使用正式玩家和无人机预制体在 Unity 编辑器中同位同向渲染天空，8 位亮度均值为玩家 205.48、修复前无人机 253.13、修复后无人机 205.49，修复后与玩家逐像素的单通道最大差为 2。切换与返回断言通过，临时探针源码和 meta 已清理。对比图和日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\QuadcopterDrone\sky-comparison-20261128-191035\`。

## 雷鸣工厂全景天空盒（2026-11-28）

- `Assets/Textures/Skyboxes/Factory_IndustrialSky_4K.jpg` 是工厂地图用的 4096×2048 2:1 全景云图。2026-11-28 修订为均匀阴天照明，移除固定太阳盘和定向强光，并对左右两侧各 96 像素做环绕融合；编码后左右边缘平均 RGB 差为 0.53/255。纹理以 sRGB、重复环绕、mipmap 和高质量压缩导入。
- `Assets/Scenes/DOUBLE_LAYER_FACILITY.unity` 已引用该天空盒，并以 Skybox 环境采样替代原三色环境光。`DoubleLayerFacilityAuthoring.ConfigurePresentation` 同步此设置，后续重建地图会继续使用该材质。
- `Assets/Materials/Skyboxes/Factory_IndustrialSky.mat` 使用 `Assets/Shaders/FactoryDynamicSky.shader`。云层曝光为 0.53，天顶过渡到平面投影以减少正午仰视时的接缝。亮盘和暖色光晕使用 URP 主方向光的方向，地表直射强度由 1.2 提至 1.45。重建地图时沿用该材质及方向光设置。
- Unity 批处理确认场景保存并输出 `FACTORY_SKYBOX_PASS`；贴图更新后 `FactorySkyboxRefresh.Verify` 确认 4K 尺寸、Repeat 环绕、材质及场景引用，`DoubleLayerFacilityAuthoring.ValidateSavedScene` 通过，31 套陷阱网格校验完成。天空贴图旧版副本在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FactorySkybox\backups\revision-2-20261128\`，场景副本在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FactorySkybox\backups\20261128-183702\`，批处理记录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FactorySkybox\`。

## 雷鸣工厂太阳位置推进（2026-11-28）

- `SunPositionController` 可按局内秒数或 `WaveManager.CompletedWaves` 推进方向光时间，`AnimationCurve` 支持线性与自定义非线性。太阳轨迹暂按零纬度、无地轴倾斜处理，正午过天顶。
- 工厂方向光由场景和 `DoubleLayerFacilityAuthoring.ConfigurePresentation` 同时挂接控制器，当前使用线性波次模式：0/1/2/3 个已完成波次对应 9/10/11/12 点。`EnemySpawnPoint` 仅在共享波次敌人全部结算后通知 `WaveManager`，重开波次会清零进度。
- Unity `6000.6.11f1` 下 `DoubleLayerFacilityAuthoring.Build` 与 `ValidateSavedScene` 均通过。Play Mode 加快刷怪并通过正式伤害入口结算三波，确认每波最后一只敌人仍存活时太阳保持原角度。四个阶段的亮盘与主方向光投影位置一致，仰角为 45°／60°／75°／90°。改动前后截图、机位对比和验证记录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\sun-progression\visible-sun-20261128-202717\`。

## 雷鸣工厂旧厂区两翼入侵（2026-11-28）

- 两侧出怪点在旧取水站和货运棚内，坐标为 x=±134、y=-0.92、z=-19。沿镜像的转角与 1:20 缓坡经过厂界破口，到厂界坡顶各 64.13 m，到现有核心各 304.02 m。西侧有冷却水渠、取水格栅和损坏护栏，东侧有轨道、脱轨平板车与延伸行车。保留原第三波混刷配置。
- 两个观察台位于 x=±59、z=23，从阀门检修台和行车控制室沿检修桥抵达。专用生成器校验室外路线节点镜像、出生点遮挡、转角和坡顶视线，以及玩家胶囊往返。旧卷帘门以破损形态固定在门楣。后场第二波实际刷出时，FacilityPumpIntake 触发对应翼警灯和撞击音。
- Unity 地图源与 MapForge 示例 SHA256 一致。BuildAndPreview 通过保存、重载、大怪扫掠、布防网格和预览。隔离 Play Mode 通过 1/1，确认两侧预警与第三波四只实怪进入厂房。预览、备份与测试记录位于 C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\industrial-approaches\。未评估全波次实战平衡。

## 哨戒机枪外观与部署（2026-11-28）

- `AutoSentryTurret` 装配 `Resources/SentryMachineGun`。定稿模型与贴图位于 `Assets/Models/SentryMachineGun/`。本体含火光共 17,704 个三角面，弹壳含 1,548 个三角面。装甲与黄铜按 UV 读取同一套 2K 底色、切线法线和金属度／光滑度图集，枪口火光单独读取 512 像素透明贴图。
- `SentryMachineGunAuthoring.CreateAssetsBatch` 重建机枪和弹壳预制体。四支脚的枢轴取自 FBX 的 `Marker_Foot_*`。脚垫归各自的支腿，升降座带动托架和瞄准枢轴，托架仅跟随水平旋转。运行 `TrapSelectionMenuAuthoring.RegenerateSentryIconBatch` 时启用图形设备，可更新选卡缩略图。
- `SentryDeployment` 使用 `TrapInstance.DeploymentStarted` 和既有 1 秒部署进度。预览和购买首帧共用收拢姿态，对角支腿伸出、脚垫接地，再抬升 9.5 厘米并转平枪身。隔离 Play Mode 通过正式悬停、购买、射击入口采样 87 帧。1 米格上占 2 × 2 格，支脚由 1.4392 米展开至 1.9200 米见方，脚底与网格高度一致。
- 制作源、旧模型备份、特写和部署实录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\field-station\`。运行 `surface.py` 生成图集，再用 Blender 运行 `assembly.py` 导出模型。预制体探针通过 38 项检查，阶段五编辑器验收通过 119 项断言。

## 对局结算返回主菜单（2026-11-28）

- `GameFlowManager` 首次判定胜负时启动 15 秒未缩放计时，`WaveStatusUI` 在结算提示下显示剩余秒数和 G 键提示。`GameStartMenu` 在已开局时处理超时和 G 键，沿用暂停菜单的入口场景重载流程。暂停期间倒计时继续运行。
- Unity Play Mode 已验证胜利后按 G 返回、失败后暂停计满 15 秒自动返回，以及返回后可重新开局。验证直接触发胜负结算，临时探针及对应 meta 已清理。

## 双联导弹发射器野战外观与部署（2026-11-28）

- 正式 FBX 继续沿用 `MissileLauncherTurretAuthoring.LauncherModelPath`。18 个刚性网格共 42,498 个三角面，按 UV 读取 `Assets/Models/DualMissileLauncher/` 下三张 2K 底色、切线法线、金属度／光滑度图集。双舱的空腔、外筒和舱口属于俯仰架，两枚可见弹体分别挂在 `Missile_01` 和 `Missile_02` 下，独立随装填隐藏。四角支撑属于固定底座。
- `MissileLauncherDeployment` 订阅 `TrapInstance.DeploymentStarted`。放置预览与购买首帧共用收起姿态，1 秒窗口内对角支脚先伸出、脚靴落地、托架抬升，再由炮塔接管俯仰。1 米网格使用 2 × 2 格，支脚展开实测 1.920 × 1.920 米，单边余量 4 厘米，待机仰角 14°。
- 制作源、原件备份和预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MissileLauncher\field-mount\`。运行 `surface.py` 生成贴图，然后用 Blender 运行 `field_mount.py` 生成 FBX 和工作室渲染。更新正式资源后运行 `MissileLauncherTurretAuthoring.CreateLauncherPrefab`，再以图形模式运行 `TrapSelectionMenuAuthoring.RegenerateDualMissileLauncherIconBatch` 更新选卡图。
- 隔离 Play Mode 经正式预览、购买和放置入口采样 337 帧，验证四脚接地、初始姿态连续、部署后瞄准、逐管发射与整轮装填。制作目录里的 `DML-02-deployment.gif` 是 Unity 实录，`DML-02-studio.png` 是外观图，`verified.txt` 保存实测尺寸。

## 当前 Unity 编辑器（2026-11-28 核实）

- `ProjectSettings/ProjectVersion.txt` 记录 Unity `6000.6.11f1`（修订 `34837772f4f8`）。本机 `C:\Program Files\Unity 6000.6.11f1\Editor\Unity.exe` 的产品版本与项目配置一致。
- 每次运行 Unity 前读取 `m_EditorVersion` 并定位对应安装。脚本和编译配置继续从项目版本文件获取版本。

## 扼喉之灯顶装总成与部署（2026-11-28）

- 正式预制体沿本地 +Z 向下挂装。四块检修面板共用 1.92 × 1.92 米顶板，展开深度为 1.1075 米。五种非发光材质按 UV 取样同一套 2K 底色、切线法线与金属度／光滑度图集。透镜、约束环和等离子核心保留独立的动画材质。
- 制作源位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\industrial\`。运行 `surface.py` 生成图集，再用 Blender 运行 `assembly.py` 生成 FBX、源文件和工作室预览。更新正式 FBX 与三张 PNG 后运行 `ThroatLampAuthoring.CreateAssetsBatch`，再以图形模式运行 `TrapSelectionMenuAuthoring.RegenerateThroatLampIconBatch` 更新选卡图。
- `TrapInstance.BeginDeployment` 在运行时放置成功后通知灯体。预览和落地首帧共用收拢姿态，部署窗口内按进度伸出轴承、转正灯头，再交回 Animator 与原瞄准逻辑。待机扫描绕本地 Z 轴，与天花板安装法线一致。
- 隔离 Play Mode 使用正式预制体、2 × 2 米天花板网格和购买入口，采样 66 帧核对预览与首帧连续、轴承下伸、灯头转正及冷却结束后开火。制作目录中的 `TL04-deployment.gif` 为 Unity 实录，`TL04-studio.png` 为 Blender 外观预览，`prefab-report.json` 记录安装包围盒。

## 局外武器配置与三槽配备（2026-11-27）

- 枪械侧视图由 `WeaponPortraitAuthoring.Generate` 从 FPSPlayer 引用的可选武器预制体正交渲染，按型号存入 `Assets/Resources/UI/WeaponPortraits/`。更新模型后使用菜单「Tools/行动打击/生成武器侧视图」重建。配置页的槽位、型号和图片随选择同步刷新，Play Mode 回归逐一验证了 18 个型号。总览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\WeaponLoadout\portraits\all-models.png`。

- 大厅的「武器配置」由 `GameStartMenuView.BuildLayout` 生成。1 号位可选手枪（含左轮），2、3 号位各选一把不同的主武器。左右箭头跳过另一主武器槽已占用的型号，选择后按型号名写入 PlayerPrefs。没有配置时按玩家实际武器库顺序补齐。
- `PlayerWeaponCategorySwitcher.Start` 在 FPSPlayer 完成武器初始化后建立目录，沿用 `PlayerWeaponCategories.Resolve` 的分类，再将玩家实际可切换列表按槽位收为三把。同图开局应用大厅选择，跨图开局由新玩家恢复。开局持手枪，数字键与小键盘直选槽位，滚轮沿三槽循环。
- `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1 -Fixtures PlayerWeaponCategoryTests` 临时载入 `Tests~/Editor/PlayerWeaponCategoryTests.cs`，结束时清除测试源码与 meta。14 项通过，含同图、跨图、局内按键、滚轮与菜单输入门控。报告在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\WeaponLoadout\20261127-231833-098\editmode-results.xml`。配置页预览由 `GameStartMenuAuthoring.GenerateAndValidate` 输出到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameStartMenu\command-lobby\weapon-loadout.png`。

## 玩家四轴无人机外观（2026-11-27）

- 玩家经 `Resources/QuadcopterDrone` 加载正式预制体。美术源位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\QuadcopterDrone\field-survey\`。先运行 `textures.py` 生成三张 2K 图集，再由 Blender 运行 `airframe.py` 生成模型及预览。建模脚本复用上一级目录的原始机身和枢轴定义。
- 定稿 FBX 和底色、切线法线、金属度/光滑度图集位于 `Assets/Models/QuadcopterDrone/`。用 `QuadcopterDroneAuthoring.CreateMaterialsAndPrefab` 重建材质和预制体。机壳、碳纤维和金属共用图集，指示灯与光学玻璃各用独立材质。模型有 25 个网格渲染器、43,656 个三角面，每组旋翼保留三片独立桨叶。
- 桌面制作目录中的 `QC04-unity.png` 由 Unity 重新加载正式预制体渲染。`unity-saved-prefab.log` 记录了四轴枢轴、自转、碰撞包围、镜头偏移及机载相机中央视野检查。

## 工兵双手遥控无人机（2026-11-27）

- 无人机模式下，`FieldEngineerAuthoring.Build` 先用站姿模型校准脚底和朝向，再装配 `FieldEngineer_Operator.fbx`。操控姿态、手持终端和双侧摇杆共用工兵的蒙皮与材质图集。生成器按 `Stick`、`Cap`、`Thumb` 的左右骨骼挂接 `DroneOperatorPose`。
- `DroneControlSession` 在显示工兵时绑定当前飞控。右杆读取本地横移和前进输入，左杆读取升降和物理步实际消费的鼠标偏航（键盘 Q/E 偏航已移除）。鼠标偏航按渲染帧汇总，松开后手指随摇杆回中。菜单暂停期间使用未缩放时间复位。
- 在隔离 Play Mode 使用正式玩家、无人机预制体及新版输入系统的 V 键事件，验证双向切换、两杆组合输入、鼠标偏航、菜单回中、脚底位置、模型复用及玩家死亡收起。75 帧无人机相机画面合成为 `drone-operation.mp4`。制作源、备份、截图及验证日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FieldEngineer\drone-operator\`。

## 第三人称玩家工兵（2026-11-27）

- 定稿模型在 `Assets/Models/FieldEngineer/`，背部为检修线盘与开口扳手，腕部配诊断屏。单蒙皮网格共 80,057 个三角面、21 根骨骼，使用一套 2K 底色、切线法线及金属度/光滑度图集。Blender 源文件、建模脚本、正背面预览与验证记录位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FieldEngineer\`。
- `FieldEngineerAuthoring.Build` 配置 URP 材质并生成 `Assets/Resources/FieldEngineer.prefab`，按脚部骨骼校准 Unity +Z 朝向，脚底位于根节点。无人机模式通过 `DroneControlSession` 首次进入时实例化工兵，暂停显示第一人称网格，退出时恢复显示并收起工兵。当前外观使用站立姿态。
- 隔离 Play Mode 经正式玩家和无人机预制体验证切换、脚底、朝向、返回第一人称、再次进入复用模型及禁用会话恢复。测试入口为无人机会话公开切换方法，验证日志为桌面目录中的 `view-test.log`。

## RG777 野战涂层与通电部署（2026-11-27）

- RG777.fbx 的刚性装甲、铭牌与助锄共用 2K 底色、切线法线与金属度/光滑度图集，蓝光部件独立。桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\RG777\field-deployment\` 保留生成脚本、原件备份、预览和 Play Mode 实录。
- `RG777BranchAuthoring.CreateAssetsBatch` 从模型挂接四对支腿/铲板枢轴与发光件。`RG777BranchAdapter` 激活分支时启动一秒表现，覆盖原地升级和升级后的放置。预览由 `TrapPlacementController` 固定在收起断电姿态。运行时用每实例的材质属性块控制承环、六组线圈、八段灯带和炮口的点亮顺序。
- 铲板的 FBX 静止姿态即接地姿态。展开时铲板先调平、支腿再落稳。隔离 Play Mode 经真实升级、预览与付费放置入口采样 73 帧，验证四脚接地、预览首帧连续和充能扫光；日志为素材目录的 `playmode-final.log`。

## XM777 写实材质与支腿部署动画（2026-11-26）

- 定稿 FBX Assets/Models/XM777/XM777.fbx 与 2K 图集 XM777_FieldCoat.png、XM777_SurfaceNormal.png、XM777_MetalSmooth.png 由桌面 C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\field-revision\build.py 从原源模型重建。FBX 保留转炮/俯仰挂点，固定件各合并为刚性网格，四条助锄与四块铲板保留枢轴。贴图包含涂层分区、边角磨损、擦痕、钢材和橡胶；URP 材质及贴图导入设置由 XM777TrapAuthoring.CreateAssets 创建。
- 2026-11-27 已用 Unity 正式预制体校准部署姿态。旋转均相对导入枢轴的本地 Y 轴。支腿从 +76° 收起转至 −44.85° 展开，铲板相对支腿从 −28° 转至 +28°。XM777DeploymentAnimation.Awake 应用收起姿态，TrapPlacementController 创建预览后禁用该动画，使预览与落地首帧一致。放置成功后四腿在 TrapInstance 的 1 秒部署窗口内依次展开，进度到 1 后保持支撑姿态。
- 放置成功后，光标停在同一 XM777 的放置原点时隐藏收起的预览，移到空格时恢复。隔离 Play Mode 经正式预览和付费放置入口采样 123 帧，确认枢轴转向、四块铲板贴近放置面（间隙约 0.19 mm）及部署后姿态稳定。日志和分阶段截图位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\deploy-pose-20261127\`。更换 FBX 后运行 XM777TrapAuthoring.CreateAssetsBatch 重建预制体，ValidatePresentationBatch 检查接线和材质，部署方向与接地高度须用 Play Mode 采样。
- 旧 FBX 和预制体备份，以及 Blender 源件/脚本、贴图图集和主视图/展开/特写预览，位于 C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\field-revision\。该次 Unity 验证使用 `6000.6.10f1`，验证日志也在素材目录。

## 陷阱放置部署冷却（2026-11-25）

- `TrapPlacementGrid.TryPlaceTrap` 成功占格后为运行时陷阱启动 1 秒部署计时；编辑器绘制和场景预置实例不启动计时。计时由 `TrapInstance.IsOperational` 统一提供。
- 自动攻击、地刺/跳雷、喷火、导弹、等离子炮、XM777、密集阵与维修站在模拟入口检查该状态。部署期间不推进攻击状态，不发射或维修；冷却结束后从待机开始。

## 玩家枪械击杀反馈（2026-11-25）

- `FPSHitscanShooter` 使用 `EnemyHealth.ApplyWeaponDamage` 的致命伤害结果触发 `HipFireCrosshairUI`。敌人血量在同一结算中从正数降到零才归给这一发，伤害回调里追加的陷阱伤害独立结算。
- 腰射和开镜共用 0.18 秒的四斜线击杀标记。默认音效从 `Resources/GunKillConfirm.wav` 加载，经独立 2D 音源播放，跟随全局音量。120 毫秒内的连续击杀刷新标记并合并音效。
- 隔离 Play Mode 通过 15 项断言。三路汇合图 Game View 预览和验证日志位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GunKillFeedback\`。临时探针源码及对应 meta 已移出 Assets。

## 局外作战大厅（2026-11-24）

- `GameStartMenuView.BuildLayout` 同时供正式预制体生成与运行时后备布局使用。大厅首页显示双色标题「阿尔法项目：强袭行动」和战略资源。从「统计数据」进入独立页面，读取 `GameSaveSystem.Current` 的已完成局数、胜场、败场和胜率，可用返回按钮或 Esc 回到大厅。设置页实时显示音量百分比。
- 选图目录继续取自 Build Settings。雷鸣工厂卡片使用 `Resources/UI/ThunderFactoryPlan.png` 展示设施轴测示意图，其他地图自动生成名称卡片。加工示意图的脚本、五页 Unity 预览及菜单回归报告在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameStartMenu\command-lobby\`。
- 运行 `GameStartMenuAuthoring.GenerateAndValidate` 可重建菜单、校验中文字形并渲染预览，统计页预览文件为 `font-statistics.png`。菜单 Play Mode 回归通过 2/2，覆盖同图开局、跨场景开局、暂停、返回大厅、统计页按钮切换、战绩与余额及音量数值。

## 角色与无人机临时标记（2026-11-24）

- `FirstPersonPlayerBootstrap` 为包内玩家、旧控制器玩家及动态生成玩家幂等挂载 `TacticalPingHUD`。沿用新版 Input System 的 Z 键与当前视角中心射线，在最近地图碰撞面放置标记；角色标记黄，无人机标记蓝，各自保留一个并在 20 秒后过期。相同来源再次标记会替换原标记。
- 标记位置在角色和无人机视角互相切换时保留并双向显示。距离每帧以当前操纵对象根节点至地图标记的三维直线距离计算。无人机视角补中心准星，使 Z 键瞄准点与射线投射位置一致。菜单/暂停和角色死亡时不接收输入或显示 HUD。
- 隔离 Play Mode 探针确认了场景装配、菜单输入门控和地图碰撞射线；合成键盘事件未触发 `Keyboard.current.zKey.wasPressedThisFrame`，完整的实机 Z/V 操作验收未通过该探针。临时探针源码及 `.meta` 已移除。随后使用项目版本 `ProjectVersion.txt` 指定的 Unity 完成正式源码编译，日志 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TacticalPing-20261124\compile-final.log` 正常退出且无 C# 编译错误。

## 波次 HUD 路线预告与漏怪提示（2026-11-24）

- `EnemySpawnPoint.GetWaveStatus` 统一波次 HUD 与小地图的准备阶段判定。预告读取当前波实际启用的出怪口及敌人类型，包含雷鸣工厂第二波空袭入口轮换。楼层摘要取自地面路线的实际途经高度，普通单层寻路网格显示为一层。
- `EnemyInstance.CoreReached` 在本局敌人结算抵达核心时通知 HUD。提示按来源累计本波漏怪数，波次切换后最多保留至最后一次漏怪满 6 秒。切图或换局清空记录。
- 首局引导与预告同屏，提示看小地图、用 4–8 选陷阱并左键放置，进入战斗后提示沿小地图寻找漏网敌人。战斗引导累计显示 10 秒后，通过 `AlphaStriker.WaveHud.GuideSeen` 保存到本机。
- 雷鸣工厂与三路汇合图的隔离 Play Mode 验证通过 16 项断言，覆盖空袭轮换、楼层、真实敌人抵达核心、切图和引导持久化。日志与两张 HUD 预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\WaveHud-20261124\`，临时验证源码和 meta 已移出 Assets。

## HurricaneDrone 机体与机炮（2026-11-22）

- 正式模型沿用 `Assets/Models/HurricaneDrone/HurricaneDrone.fbx`。四涵道机体、九叶风扇、光学组件及机炮合并为一个蒙皮网格，共 29,848 个三角面、10 根导入骨骼和 9 个材质槽。外壳使用同目录的 `HD_PanelCoat.png` 和 `HD_PanelNormal.png`。
- 美术源、生成脚本和预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\airframe-revision\`。运行该目录的 `build_airframe.py` 可用现成涂装贴图重建源件与 FBX。更新正式资源后，运行 `HurricaneDroneAuthoring.CreateAll` 同步材质与两套预制体。生成器就地更新 Animator Controller。
- 敌人将当前可攻击目标的世界坐标传给 `HurricaneDroneUnit`。Animator 更新后叠加 `Gun_Yaw` 和 `Gun_Pitch` 的跟瞄，`Gun_Recoil` 的轴向行程由攻击片段驱动。`Muzzle` 挂在随滑轨移动的 `BoreTip` 上。导入事件采用归一化时间，每次事件共用一份炮口焰实例及原有伤害回调。
- 正式怪物预制体在隔离 Play Mode 中对横移陷阱完成两组三连发，记录到 6 次炮口焰、36 点伤害、0.135 m 后坐行程。捕获目标 0.52 秒后的最大跟瞄偏差为 0.61°。下一轮首发后移除目标，剩余开火事件未触发，飞行恢复。记录见上述目录的 `combat-final.log`。
- 飞行怪物的 `HurricaneDroneUnit` 在路径跟随和 Animator 更新后采样实际水平位移。机身按速度持续前倾，按速度变化向加速方向倾斜，刹停时短暂抬头，悬停时回平。姿态在炮塔跟瞄前应用，开火期间平滑交给攻击片段。结束战斗后恢复进入悬停前的路线速度。
- 正式预制体的隔离 Play Mode 覆盖两个前飞动画接缝、刹停和回平、六发机炮结算及恢复 2.2 m/s。巡航俯仰 13.604° 至 13.814°，最大帧间变化 0.014°。采样与预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\flight-pose\`，临时探针源码与 meta 已移出 Assets。
- `HD_Hover` 的炮塔偏航曲线最大偏离安装姿态约 0.75°，`HD_FlyForward` 的炮管俯仰曲线偏离 6°。`HurricaneDroneUnit` 将非攻击状态的炮塔基准固定为安装姿态，丢失目标时沿原跟瞄权重平滑归位。攻击片段仍驱动 `Gun_Recoil` 的轴向后坐。
- 正式怪物预制体的隔离 Play Mode 连续采样 6 秒，覆盖前飞、悬停及相互切换，炮口相对机身的角度偏差低于 0.001°。横移目标的跟瞄误差最高 0.603°，后坐 0.135 m。移除目标后恢复飞行并停止结算伤害，重新捕获时恢复开火。日志为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\idle-gun\playmode-final.log`。

## FastRunner 防暴装备与写实材质（2026-11-22）

- 模型沿用 `Assets/Models/FastRunner/FastRunner.fbx`。身体 29,392 个三角面，独立警棍 560 个三角面。防撕裂布料的颜色、法线及 R-02 识别章贴图位于同目录的 `Textures`。运行 `FastRunnerAuthoring.CreateAssetsBatch` 可重建材质并更新原预制体。
- Blender 源件、生成脚本和新旧对照图在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FastRunner\riot-revision\`。Unity 正式预制体校验 12/12 通过，导入骨骼 21 根，警棍骨骼权重违规数为零。待机、跑步和挥棍的编辑器采样见该目录下的 `previews`。

## MaskedSoldier 巡逻装备与警棍（2026-11-22）

- 已在原 FBX 和预制体路径更新蒙面士兵。身体为 25,294 个三角面，独立武器网格 `MaskedSoldier_Baton` 为 1,204 个三角面。警棍沿用 `Hand.R` 下的历史挂点 `Knife`，行走和近战仍由 `MonsterWalkAnimator` 驱动。
- 当前 Blender 源文件和生成脚本为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\MaskedSoldier\patrol-revision\MaskedSoldier.blend` 与同目录 `build_patrol.py`。脚本导出 FBX、迷彩及织纹法线。复制到正式模型目录后，运行 `MaskedSoldierAuthoring.CreateAssetsBatch` 重建 13 个 URP 材质槽与预制体。
- Unity 导入探针检查到 21 根骨骼，警棍权重违规数为零。已用正式预制体渲染头部特写、待机、行走和挥棍姿态，图像在上述目录的 `previews` 下。验证范围为编辑器姿态采样。

## 付费放置失败与编辑器批量放置钱包（2026-11-22）

- `TrapPurchaseService.TryPurchase` 在预留金币前拒绝引用场景物体的陷阱模板。正式预制体和未指定预制体时的默认模型继续支持购买。创建过程中遇到重入占格或换局仍由原有事务清理占格并释放预留款。
- `TrapInstance` 在编辑模式下优先读取已有升级服务，没有可用服务时采用一级基础属性。直接用网格批量放置可在没有钱包的场景中完成。Play Mode 仍按需初始化运行时升级服务。
- 上次失败的两个购买用例已通过。原 EditMode 回归 71/71，通过额外升级耐久回归 19/19。报告位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\purchase-wallet-fix-20261121-235918\`。

## 陷阱和寻路网格的编辑器与运行时优化（2026-11-21）

- 原有 `openCells`、格子编号、半格偏移和地图文件继续使用。生成雷鸣工厂时按防区与支撑面的交集计算可放置格；在原场景的 27 个地面/平台防区上，新生成掩码与已保存掩码逐格一致。四块吊板仍提供 256 格。
- `GridMaskRuns` 从掩码缓存每行连续开放区段，适用于新旧地图。陷阱与怪物网格各用一张缓存 Mesh 绘制 Scene 辅助图形，选中时叠加格线。两个网格 Inspector 自动分页，原有画笔、全开全关及格子坐标沿用。场景关闭、物体移除或脚本重载时释放辅助 Mesh。
- 游戏放置模式按网格合并可用、占用和悬停区域，以掩码、占用、所选陷阱和悬停状态驱动更新。平台线复用开放区段。修改可放置格仍用原 Inspector 或 `SetOpen`；地图生成仍调用 `ConfigureLayout`。
- 实际地图的 944,176 个陷阱格位中，1,500 个开放格形成 234 个区段。DX12 开启 Gizmos 连续重绘 20 秒，31 个陷阱网格及 1 个怪物网格共用 32 张辅助 Mesh、2,132 顶点。关闭场景后辅助 Mesh 残留为 0。Play Mode 已核对放置、拆除、开关格子、切换地面/天花板陷阱、无效悬停提示和退出重进。
- 正式场景重载校验及投影枪契约 26 项断言通过。EditMode 回归 69/71 通过；两个购买用例在本次修改前的代码上独立复现相同失败：编辑器接受场景对象作为陷阱模板，以及批量放置后钱包单例仍存在。第七阶段测试源现放在 `Tests~/Editor`，原 `RunProjectionGunStage7Tests.ps1` 负责临时导入并清理。
- 同机 DX12 Play Mode 对照：在同一防区用哨戒机枪交替悬停两格，预热 4 次、采样 30 次。网格提示刷新主线程耗时中位数从 23.514 ms 降至 0.011 ms，P95 从 25.589 ms 降至 0.011 ms，提示渲染器从 1,244 个降至 31 个。计时覆盖一次提示刷新，不含整帧和 GPU 呈现。
- 验收目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\grid-performance-20261121-230924\`，图形与 Play Mode 日志为 `verified.log`，放置画面为 `play-placement.png`，刷新对照为 `timing-baseline.log` 和 `timing-verified.log`，旧版失败对照为 `baseline.xml`。

## 雷鸣工厂打开场景时的编辑器崩溃（2026-11-21）

- 在本机 RTX 5060 Laptop GPU 上，从空白工作场景打开 `DOUBLE_LAYER_FACILITY`，DX12 日志先确认场景加载完成，再于 Scene 视图绘制时报告 Gizmo 顶点数超过 38,347,922、图形环形缓冲区耗尽，最后发生设备丢失（`0x887A0005`）。
- `DoubleLayerFacilityAuthoring.CreateFacilityDefenseGrid` 给 27 个地面及平台防区各分配一份全图 152 × 230 的掩码。加上四块 8 × 8 吊板，`TrapPlacementGrid.OnDrawGizmos` 每次遍历 944,176 格，为每格各调用一次 `DrawCube` 和 `DrawWireCube`，包括防区外的禁用格。普通游戏画面不执行这段编辑器辅助绘制。
- DX11 对照能打开场景，但同样报告 Gizmo 顶点超限与图形缓冲区耗尽。默认 DX12 复现日志为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\editor-crash-check-20261121-225212\default.log`，DX11 对照为同目录 `dx11-probe.log`。
- 临时打开方法：在空白工作场景先关闭 Scene 视图工具栏的 Gizmos 总开关，再打开雷鸣工厂。相同 DX12 编辑器关闭此开关后，20 秒内收到 4,864 次 Scene 视图重绘回调，日志未出现顶点超限或设备丢失。对照日志为同目录 `dx12-scene-gizmos-off.log`。诊断结束时已切回空白工作场景并恢复开关。

## 双层设施室内吊板天花板陷阱网格（2026-11-21）

- `DoubleLayerFacilityAuthoring.Gameplay.cs` 在厂房内四处梁下车道生成独立的 8 × 8 m 吊板，中心为 `(±15.5, 5.34, -25/-12)`，吊杆接至二层楼板底面 `y=6.1`。每板带静态盒体支撑、8 × 8 个 1 m 天花板网格单元，并使用 `ThroatLamp` 验证支撑和 footprint。
- 清理入口 `MapForge/Clean Legacy Facility Trap Grids` 移除了早先场景中的 4 套墙面网格、4 套旧天花板网格、专用安装板及旧吊杆；本轮新增的四块吊板、网格与吊杆保留。生成器持续只生成新吊板，不恢复旧墙面网格。`Assets/Resources/FacilityCeilingPanel.mat` 为吊板与吊杆材质。
- Unity `6000.6.10f1` 场景校验通过：27 套地面/平台网格、4 套天花板网格（256 格），共享陷阱网格校验通过。近景预览为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\ceiling-trap-boards-20261121\preview\ceiling-panel-view.png`；场景及 `.meta` 备份在同目录 `backup\`。未做人工 Play Mode 放置或完整 Player 构建。

## 局外战略资源（2026-11-20）

- `GameFlowManager` 首次判定胜负时调用 `GameSaveSystem.RecordCompletedGame`。胜局发放 2000、败局发放 1000 战略资源，与已完成对局统计同时写入本机 PlayerPrefs。旧存档保留原统计，首次余额为 0。中途退出无结算奖励。
- `GameStartMenuView` 在主菜单右侧局外统计面板显示余额，每次返回主菜单从存档状态刷新。菜单预制体由 `GameStartMenuAuthoring` 生成并校验。本阶段只接入发放、存档和显示。
- 项目版本 Unity 图形模式验证 8/8 通过，覆盖两档奖励、存档重载、余额去重、旧存档、菜单刷新及中途退出。临时测试源码及 `.meta` 已清理。主菜单预览和报告分别位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameStartMenu\strategic-resources\main-menu.png` 和同目录的 `tests-final\results.xml`。

## Unity 编辑器升级至 6000.6.10f1（2026-11-20）

- 项目编辑器已从 `6000.6.9f1` 升级至 `6000.6.10f1`（修订 `40e81493c67d`）。`ProjectSettings/ProjectVersion.txt` 已记录新版本，本机已核实直接安装路径 `C:\Program Files\Unity 6000.6.10f1\Editor\Unity.exe` 存在。
- 打开项目和运行验证仍以 `ProjectSettings/ProjectVersion.txt` 的 `m_EditorVersion` 为准。各项历史验证按实际运行的编辑器版本记录。

## 投影枪双手握持校正（2026-11-20）

- `TrapPlacementProjectionGunAuthoring.FirstPersonOffset` 现为 `(0.155, -0.125, 0.450)` m，已重建正式 Resources 预制体。相机挂点仍由预制体独占偏移，运行时根节点只叠加约 0.22 秒的举枪过渡，菜单与暂停期间冻结过渡。
- `TrapPlacementProjectionGunController` 为正式模型实例挂载 `TrapPlacementProjectionGunGrip`。它在玩家动画后以模型 `GripAnchor` 定位双腕，右手主握、左手托握，固定当前 SK_Arms_Mono 骨骼的手指姿态。双臂使用两段 IK，极端俯仰时配合锁骨旋转抬肩，保持骨段原长。每帧动画前和退出/停用时恢复上一帧动画局部旋转，共涉及双侧锁骨、上臂、前臂、手腕与手指 38 个骨骼。
- 项目匹配版本 Unity 图形模式隔离 Play Mode 已验证真实玩家从主武器、手枪和发射器切入，三类均覆盖水平及 ±45° / ±80° 视角，双腕误差小于 0.003 m。退出后 38 个局部旋转恢复检查通过。正式资源结构验证通过，临时探针源码与 meta 已移出 Assets。验证范围为隔离场景，主地图人工键鼠手感尚待验收。
- 本轮第一人称及左右握持预览、验证日志、临时探针和生成器备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapPlacementProjectionGun\grip-adjustment\`，最终运行日志为 `runtime-shoulder.log`。清理探针后正式编译及 `CreateAssetsBatch` 重建通过，日志为 `production-compile.log`。预制体生成器的自动回退备份仍写 `stage5-unity/backups/`。

## 局外统计与暂停返回入口（2026-11-20）

- `GameStartMenuView` 在主菜单右侧显示 `GameSaveSystem.Current` 的已完成局数、胜场、败场和胜率，进入设置、地图选择和对局时隐藏。数据沿用本机 PlayerPrefs，零局胜率显示 0.0%，每次刷新主菜单重新读取。
- 局内暂停时隐藏主菜单背景图，使用 0.28 alpha 的全屏遮罩及 0.72 alpha 的菜单面板，主标题显示“游戏已暂停”，设置页同样保留暂停提示。继续游戏与 Esc 沿用时间、输入和光标恢复流程。
- `GameStartMenu.SelectMap` 记录开局前的入口场景。局内“退出游戏（返回主菜单）”异步重载入口场景，结束本局并打开初始主菜单；编辑器内支持返回未加入构建的 EditorWorkspace。加载期间禁用菜单按钮。主菜单退出入口仍调用应用退出。中途退出沿用存档系统的已完成对局口径。
- 菜单预制体与中文字形由 `GameStartMenuAuthoring.GenerateAndValidate` 重建，新增 `Tools/行动打击/预览战术菜单` 可生成主菜单、设置、地图选择、暂停及暂停设置五页预览。暂停离屏预览使用纯色背景检查透明度。
- `Tests~/Editor/GameStartMenuPlayModeTests.cs` 已适配当前雷鸣工厂单地图构建目录，另从 EditorWorkspace 覆盖跨场景进入与返回。Unity 按 ProjectVersion 精确匹配，图形模式 Play Mode 回归 2/2 通过，覆盖统计显示、暂停样式、继续、同地图和跨场景返回、再次开局及中途退出统计核对。临时 Assets 测试源码与 meta 已清理。未做人工 Esc 输入或独立 Player 构建验收。
- 本轮预览、生成日志及测试 XML 归档在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameStartMenu\statistics-pause\`，通过报告位于 `playmode-graphics\20261120-152557-330\editmode-results.xml`。

## Unity 编辑器空白启动（2026-11-20）

- `Assets/Editor/EditorWorkspaceStartup.cs` 在正常退出时关闭已加载的雷鸣工厂。退出仍保留 Unity 的保存确认，只有雷鸣工厂这一个已加载场景时切换到 `Assets/Scenes/EditorWorkspace.unity`。下次普通启动恢复退出时的场景布局。
- 崩溃退出或需要首次跳过上次场景时，运行项目根目录的 `Open-UnityWorkspace.ps1`。脚本按 `ProjectSettings/ProjectVersion.txt` 查找 Unity，通过 `-openfile` 直接打开空白工作场景。空白工作场景跳过 MapForge 启动时的自动全量导入，仍可手动打开地图或执行导入。
- 实机验证 `-openfile` 仅加载空白工作场景。手动加载雷鸣工厂时复现 DirectX 12 设备丢失，以 DirectX 11 进行退出验证，日志确认正常退出前切换到空白工作场景。之后使用普通 `-projectPath` 启动，DirectX 12 下仅恢复空白工作场景。

## 雷鸣工厂两翼厂外出怪口（2026-11-20）

- 西侧冷却区和东侧重件车间的地面入口及货运路线起点从厂区内侧 `x=±69` 外移到厂界外 `x=±82`，均位于 `z=-5`。源图新增左右外场引道，并将对应外侧路沿分段形成约 14 m 厂门通道。
- 两翼进场外墙改为净宽约 14 m 的开口并扩宽顶棚、侧墙间距，让大体型怪物代理可从厂外进入；原有卷帘门、室内货运路线、波次和陷阱网格配置沿用。
- Unity 源 `Assets/Editor/MapForge/MapSources/double-layer-facility.json` 与 MapForge 示例 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 已同步。源图备份和本轮构建日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\exterior-side-spawns-20261120\`。
- Unity `6000.6.9f1` 的 `DoubleLayerFacilityAuthoring.BuildAndPreview` 成功，包含保存后重载、两翼货运路线、楼梯/外场及陷阱网格校验。预览 `18-wing-site-overview.png`、`19-cooling-wing.png`、`20-heavy-workshop-wing.png` 已生成并目视检查。未做人工 PlayMode 刷怪或完整 Player 构建。

# 三路地图下线（2026-11-20）

- 移除测试场景 `Assets/Scenes/THREE_ROUTE_MERGE_MAP.unity` 及其 `.meta`，并从 `ProjectSettings/EditorBuildSettings.asset` 移除构建入口。当前可玩地图保留 `DOUBLE_LAYER_FACILITY.unity`。
- 场景与 `.meta` 备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\THREE_ROUTE_MERGE_MAP\backup\`。仍指向旧场景的编辑器 authoring/测试脚本属于历史工具，本次未改动；启用构建配置及运行时地图目录不再引用它。

## 短矛无人机接入双层设施（2026-11-20）

- `ShortSpearDroneAuthoring.Build` 从现有 `ShortSpear.fbx` 生成 `Assets/Resources/ShortSpearDroneEnemy.prefab`。预制体有 100 血、受击盒、原地螺旋桨动画和红色尾迹。`MonsterPathFollower` 驱动飞行，8 m/s 对应 0.5 秒尾迹，抵达后走现有飞行怪核心伤害结算。
- 双层设施的后场左右空口各在第 2、3 波刷一架短矛，前场继续刷飓风，三波空中总数为 2 / 3 / 4。`DoubleLayerFacilityAuthoring` 重建时保留这套配置，按各入口实际预制体验证航线净空和防空布防位覆盖。
- 定向运行验证 1/1 通过，覆盖后场两波实刷、飞行速度、四架抵达后核心共扣 4 点，以及航线旁玩家和陷阱血量无变化。尾迹采样 4.03 m，截图和 XML 位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\短矛无人机\integration\`。临时验证源码及 `.meta` 已从 Assets 移出。完整对局平衡待验收。

## 双层设施裂颌猎犬混刷（2026-11-20）

- `DoubleLayerFacilityAuthoring.Gameplay.cs` 复用 `EnemySpawnPoint` 的混刷配置。第 2 波正门左右口各刷 1 只裂颌猎犬，第 3 波西侧泵房和东侧重件车间各刷 1 只。每只替换同入口同波的一名士兵，速度 4 m/s，使用该入口已有货运路线。
- 保存场景后，定向 Play Mode 验证四处实刷及出发移动，并核对三波地面总数 9 / 14 / 10、空中总数 2 / 3 / 4。结果在桌面素材目录 `DoubleLayerFacility/crackjaw-waves/runtime-results.xml`，临时测试源码和 `.meta` 已清理。未做完整实战平衡验收。

## 写实版裂颌猎犬动画（2026-11-20）

- 动画以桌面「裂颌猎犬」写实建模脚本生成的模型为准。可编辑骨架、动作及 Run / Bite 动图位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\裂颌猎犬\Animation\`。游戏用贴图与带骨骼的 `CrackjawHound_Realistic.fbx` 在 `Assets/Models/CrackjawHound/`。
- `CrackjawHoundAuthoring.Build` 配置两个 Legacy Animation 片段并生成 `Assets/Resources/CrackjawHound.prefab`，可分配给地面出怪口。Run 为 16/30 秒循环，Bite 为 1 秒单次攻击。第 17 帧（从 0 计，30 fps）闭颌结算一次伤害。
- `CrackjawHound` 沿当前任务路径检测玩家和实体陷阱，连续受同一目标阻挡 1.25 秒后扑咬。目标让开即清除计时并恢复原路线。实际预制体通过隔离 Play Mode 的侧方、瞬时阻挡、打断蓄力、咬中玩家/陷阱和抵达终点验证。验收日志为桌面动画目录下的 `unity-play.log` 和 `unity-final.log`。本次未配置地图波次。

## 飓风无人机替换旧飞行怪（2026-11-19）

- 飞行出怪口默认加载 `Resources/HurricaneDroneEnemy.prefab`。通用出怪口、双层设施生成器和双层设施场景的四个入口及逐波配置均指向该正式怪物预制体。双层设施三波仍是 2 / 3 / 4 架，航线、刷怪时序、2.2 m/s 和 16 m 飞行高度沿用场景配置，无人机使用自身的 260 血和机炮行为。
- 旧飞行怪预制体及其生成入口已移除。2026-12-06 从项目中删除旧 FBX、Blender 源文件和对应的 Unity 元数据，旧预制体与两个模型 GUID 均无项目引用。Unity 批处理通过雷鸣工厂四条飞行路线和场景校验，前侧两处使用飓风无人机，后侧两处使用短矛无人机。三路合流当前只有三个地面入口。
- Unity 编辑器探针覆盖预制体接线、四个入口和空配置兜底实际生成、四条航线净空与导弹覆盖。记录在桌面素材目录 `HurricaneDrone/replace-flying-monster-20261119/unity-probe.txt`。
- 定向 Play Mode 通过 1/1，三波实际生成 2 / 3 / 4 架无人机，覆盖四个入口，并验证 260 血、实际飞行和原航线参数。测试报告在同目录 `playmode-verified.xml`。临时源码及 `.meta` 清理后，`DoubleLayerFacilityAuthoring.ValidateSavedScene` 正常编译、四路检查及场景重载通过，日志为同目录 `facility-validate.log`。人工实战和平衡体验未验证。

## 双层设施外场进攻路线标线（2026-11-19）

- `Assets/Editor/MapForge/MapSources/double-layer-facility.json` 三条外场主进攻线（x = -24/0/24）从出生区延伸至原汇流引导段，端点连续；线宽由 0.12 m 调至 0.18 m，材质色从 `#d4b348` 提亮至 `#f2c94c`。既有弯道、合流与厂房内标线维持原路径，只统一提亮三路中心引导线。
- MapForge 示例源 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 同步，SHA256 一致。Unity `6000.6.9f1` 执行 `DoubleLayerFacilityAuthoring.BuildAndPreview` 成功，场景生成/保存、重载验证及预览均通过；俯视和玩家视角已目视检查。预览：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\12-exterior-overview.png`、`13-exterior-player.png`。原地图源备份与日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\route-markings-20261119\`，场景备份由 Authoring 写入同级 `backup\`。
- 未执行人工 PlayMode 刷怪观察或 Player 构建；本次验证覆盖地图源几何、场景重建/重载和静态预览。

## 双层设施四向飞行出怪（2026-11-19）

- 移除原中轴飞行入口及旧装饰标记。新入口在正门外 `(±36,16,-130)`、后场物流区 `(±36,16,94)`，以 `X=0` 镜像。朝向核心上方 `(0,16,-18)`，沿用现有飞行控制和 2 m 出生散布。每条基准航线 117.64 m，速度 2.2 m/s。
- 飞行三波总量为 2 / 3 / 4。第一波仅前场双口，第二波后场双口加前场一口，第三波四口各一只。`FacilityAirWaveRotation` 在开图时用 PlayerPrefs 轮换第二波的前场侧。空波入口通过现有全场清场判据进入下一波准备时间，避免后场抢刷。
- Unity 地图源与 MapForge 示例同步，专用生成器保存场景后校验 7 个地面口、4 个飞行口、27 套陷阱网格。四路按飞行预制体范围与出生散布扫掠，正面防空台和后场二层布防位各有可覆盖同侧航线的双联导弹摆位。清理测试源码后正式重载校验与渲染通过，已目视检查桌面素材目录 `DoubleLayerFacility\22-air-routes.png`。
- 定向 Play Mode 验收 1/1 通过。隔离地面口后，9 只正式飞行怪完成三波并累计扣核心 9 点，验证空波等待、第二局前场换侧，以及四个指定阵地各对本路正式飞行怪造成 45 点导弹伤害。结果为桌面素材目录 `DoubleLayerFacility\air-approaches\runtime-20261119-172515\results.xml`，临时测试源码和 meta 已清理。未做全图实战平衡和 Player 构建。

## 双层设施出怪口与厂房门对称（2026-11-19）

- 全图 8 个正式入口。西侧冷却区和东侧重件车间的入口分别位于 (−69, 0.08, −5) 和 (69, 0.08, −5)。`enemy-spawn-workshop` 复用卷帘门组件并绑定右后场预警，两翼各在第三波接替本侧正面入口的 2 只怪。
- 厂房两侧一层货运门位于 z=−18，净宽 12 m，检修门位于 z=12，净宽 6 m；二层通口位于 z=21…25。工具房与收货办公室在两翼 z=34 相对，工具房与零件货架已移出右侧路线。
- Unity 与 MapForge 示例源图一致。重建场景后两翼共四条 232.89 m 货运分支通过大怪足迹和净空校验。隔离两翼的 Play Mode 用例验证第三波两侧开门，各 2 只穿过本侧厂房门，核心共扣 8 点。结果位于桌面素材目录 `DoubleLayerFacility/wing-symmetry/runtime-final.xml`。

## 波次等待怪物结算（2026-11-19）

- `EnemySpawnPoint` 生成完本波最后一只后保留当前波次，不立即启动波间计时。所有启用出怪口都完成本波配置数量的生成，且全场该波 `EnemyInstance` 均不再处于 `Alive` 后，各入口才进入原配置的准备时间并刷新下一波；最终波也在清场后才触发 `AllWavesCompleted`。
- 跨入口判断同时覆盖尚未刷完本波的入口，避免短波入口先进入下一波。`IsWaitingForWave` 仍代表下一波计时，不把战斗清场等待误显示为准备时间。
- Unity `6000.6.9f1` 批处理 `DeveloperTestSpawnChainAuthoring.ValidateMainSceneBatch` 通过，输出 `DEVELOPER_TEST_SPAWN_CHAIN_PASS`，无 C# 编译错误或方法异常。未做实际 PlayMode 波间时序验收。

## 四轴无人机鼠标偏航物理接管（2026-11-19）

- `DroneCameraController.Update` 原先直接 `transform.Rotate` 改动插值刚体根节点，和 `QuadcopterFlightController.FixedUpdate` 的刚体角速度写入竞争，可能表现为鼠标持续向左时视角间歇回弹。现在相机控制器把鼠标 yaw 角度累加到飞控；飞控在物理步合并键盘平滑偏航并通过 `Rigidbody.MoveRotation` 统一更新姿态。（2026-12-31 起键盘 Q/E 偏航已移除，鼠标水平移动为唯一原地旋转输入。）
- `Tests~/Editor/DroneCameraControllerTests.cs` 新增插值刚体回归用例，断言相机 Update 不直接改变根朝向，飞控物理步消费鼠标 yaw 并更新 Rigidbody 目标朝向。项目版本 Unity 的 EditMode 定向回归 **12/12 PASS**，NUnit XML 在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\QuadcopterDrone\mouse-yaw-physics\20261119-final\editmode-results.xml`。测试临时源码及 `.meta` 已清理；清理后 `QuadcopterDroneAuthoring.ProbePrefab` 正式编译与预制体验证通过。未做主场景人工 PlayMode 键鼠验收。

## 从开始游戏进入地图选择（2026-11-19）

- 主菜单「开始游戏」打开地图页，鼠标点选地图即开局，「返回」或 Esc 回主菜单。地图仍取启用的 Build Settings 场景。选择当前场景恢复输入和时间，选择其他场景走异步单场景加载，加载期间禁用地图按钮和返回。
- 跨场景后在目标地图重建暂停菜单并直接开始对局。「继续游戏」恢复当前对局。胜负管理、波次奖励和受击方位 HUD 在每次单场景加载时重新初始化。
- 菜单资源由 `GameStartMenuAuthoring.GenerateAndValidate` 重建，预览位于 `C:\Users\ASUS\Desktop\GameStartMenu\`。`RunGameStartMenuPlayModeTests.ps1` 从 `Tests~/Editor` 临时引入两张地图的回归夹具，退出后清理 Assets 内的源码及 meta。
- Play Mode 回归 **2/2 通过**，覆盖开始后显示地图、返回、默认地图开局、加载双层设施及目标地图的暂停与恢复。批处理直接调用暂停入口，实体 Esc 输入未覆盖。测试输出位于桌面 `GameStartMenu\playmode\20261119-152731-215\`。

## 双层设施两翼扩建（2026-11-19）

- 左右各接 32×96 m 地坪，厂房段总宽从 88 m（含检修车道）扩至 152 m，新增 6,144 m²。西侧加入双冷却塔、泵机大厅、厂房门洞和二层阀门检修台；东侧加入重件工位、贯穿侧门的行车、露天试车台，以及通往行车控制室和二层回廊的折返钢梯。两侧 8 m 检修车道横贯前后场。
- `enemy-spawn-pump` 复用源图 `route-cargo-pump-*` 接入原一层左路并轮换两个二层分支。新增入口只在第 3 波生成 2 只，正面左口第 3 波关闭。场景共 7 个正式出怪口。专用生成器挂载 `FacilityPumpIntake`，在后场左口刷出第 2 波敌人后亮灯并播放停机声，泵房第 3 波开刷前 4 秒打开卷帘门。
- 新增三块 6×8 m 布防位。地图共有 27 套陷阱网格，按层累计 1,244 个可用 1 m 格，其中两翼 144 格。两条新路线各约 232.89 m，通过大怪足迹和净空验证；真实 FPS 胶囊验证了新门洞、检修台、钢梯、连桥和控制室的双向通行。
- Unity 源图与 MapForge 示例 JSON 哈希一致。专用 `BuildAndPreview` 已保存并重载。四张预览位于桌面素材目录 `DoubleLayerFacility\18-wing-site-overview.png` 至 `21-crane-cab-view.png`。日志、源图和生成器备份位于同目录的 `side-wing-expansion\`，场景备份由生成器另存于 `backup\`。
- Play Mode 定向验收 **1/1 通过**。警灯开启时闸门保持关闭，第三波两只正式敌人穿过西侧门洞并共扣除核心 4 点耐久。夹具与 XML 已移到桌面素材，Assets 内临时源码及 meta 已清理。全波次实战平衡与 Player 构建未覆盖。

## 双层设施后场物流区与二层入侵（2026-11-19）

- 后场物流庭院为 88×70 m，地坪 x=±44、z=56…126，厂房两侧各有 8 m 宽的检修车道连通前后场。庭院沿两边排列货运坡道，中间布置调度棚、集装箱和设备区。两条坡道各宽 12 m，沿 z=110→70 抬升 6.4 m，经有柱梁支撑的装卸平台接后立面两处 12 m 宽的卷帘门。两侧平台通过 4 m 宽的检修连桥相连。
- 两个既有上层出怪口 ID 保留，位置移到后场平地 `(±27,0.08,117)`，朝向 -Z。源图 `route-cargo-upper-{left,right}-start` 接坡脚、坡顶、装卸平台和门洞，再接既有二层货运节点。后场各口第 1 波关闭，第 2 波 1 只，第 3 波 2 只。平面寻路网格在后场只开放坡脚外的平直进场段，登坡与上层依源图高度行进。
- 增设两个地面、两个二层布防位，各 6×8 m。全图 24 套陷阱网格、1,100 个按层统计的可用 1 m 格，其中后场 160 格。生产校验确认各后场阵地有有效 XM777 占位，校验共享掩码与半格对齐。后场几何路线报告与原六分支共用源图，并单列 rearRoutes，两路均为 152.51 m。
- Unity 与 MapForge 示例 JSON 的 SHA256 一致。专用 `BuildAndPreview` 保存并重载校验通过，覆盖两条后场路线、六条既有货运路线、真实 FPS 胶囊走两条检修车道与双向坡道和连桥、24 套陷阱网格。后场总览、坡脚与装卸门的预览分别为桌面 `DoubleLayerFacility\15-rear-passage.png`、`16-rear-freight-approach.png`、`17-rear-loading-door.png`，均已目视检查。源图、生成器和修改前场景的备份位于 `DoubleLayerFacility\rear-yard-expansion\backup-20261119-003829\`。
- 后场 PlayMode 验收 **1/1 通过**。隔离正门及空中出怪口、缩短空等时间后，两路后场按第 2/3 波自动生成 6 只正式敌人，每只都经过坡面和二层门洞，总计扣除核心 12 点耐久。夹具及 XML `rear-runtime-v2-results.xml` 留在桌面 `DoubleLayerFacility\rear-yard-expansion\`，已移除 Assets 内的临时测试源码及 meta。完整波次实战平衡未评估。

## 双层设施二层后部护墙开口（2026-11-19）

- 二层左右出生标记位于 `(±27,6.48,48)`，后侧 `turn-rear-guard-*` 在 z=50.15 横贯出生体积。两侧各分成内外两段，分别保留 |x|=17…22 与 32…35.15 的黄色护墙，在 |x|=22…32 留出 10 m 开口。开口下方使用现有连续楼板，外侧短墙接回转向平台外围护墙。
- Unity 地图源与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 同步，SHA256 一致。专用 `BuildAndPreview` 已重建保存场景。`.Cargo.cs` 补查两处出生点经 upper-4 到 upper-5 的完整身体足迹、支撑和净空，覆盖原六条货运路线未采样的 z=48 出生位置。源图中两个二层出生点当前均为 disabled。
- 本轮按项目记录版本运行 Unity，保存前及重载后均通过 `FACILITY_UPPER_ENTRANCES_PASS`、六条货运路线、楼梯、外场及 20 套陷阱网格校验，无 C# 编译错误或方法异常，正常退出。通行代理为 8×12×4.2 m、额外净空 0.6 m。未执行人工 PlayMode 刷怪验收或 Player 构建。
- 后部预览已目视检查：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\15-rear-passage.png`。源图与生成器备份位于 `DoubleLayerFacility\rear-passage-fix\backup\`，本轮日志为 `DoubleLayerFacility\rear-passage-fix\build-preview.log`；生成前场景备份由 Build 写入同目录的 `backup\20261119-003228-822\`。

## 双层设施正面外场与玩法接入（2026-11-18）

- 外场新增 `exterior-yard-slab`，96×64 m，x=±48、z=-104…-40；接现有主地板后正门外纵深 74.5 m。8 块 6×8 m 地面阵地位于 x=±12、z=-78/-66/-54/-42；两翼 x=±36、z=-64 各有 12×10 m、走面 y=2.4 的防空台与 3 m 宽缓坡。防空台有效阵地各 10×8 m，外场预留面积合计 544 m²，全图预留面积 976 m²。
- 三路地面出生及 `route-cargo-*-start` 移至 z=-96；飞行出生改为 (0,16,-136)，高度偏移 7.3 m 对齐核心 y=8.7 后的 y=16 飞行终点。Unity 与 MapForge 的 JSON 同步维护；专用 Authoring 将负责运行时路线和放置网格，不能改回普通导入器。
- 源、生成器与场景恢复点：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\exterior-expansion\backup\20261118-145040\`。一次性脚本 `exterior-expansion\expand-exterior.py` 只用于此次源图制作，正式重建仍直接读源 JSON。
- `.Gameplay.cs` 按源图的已启用出生点配置三路地面、一个飞行入口、核心及三波敌人；默认准备 30 秒、波间 45 秒，每个地面入口 3/4/2 只、飞行入口 2/3/4 只，待后续实战平衡。20 套网格复用 `TrapGridAuthoring` 掩码与半格对齐，外场 544 格、全图 940 格（均为 1 m 格）；预留几何面积与可用格数分别统计。
- `AuthoredMonsterRoute` 从源 `route-cargo-*` 关联真实场景节点，每口轮换两条货运分支。`MonsterPathFollower.InitializeAuthoredRoute` 保留坡道高度、禁止在一层经过核心下方时提前抵达，并在外场战斗后恢复尚未走完的任务。近战寻路网格只覆盖外场；室内和二层怪物继续货运任务，尚不主动绕路追击玩家。
- 项目记录版本 Unity 的 `BuildAndPreview` 正常生成并重载校验通过：1,204 个源对象，6 条货运路线 240.53…256.66 m，大怪完整足迹/净空与玩家楼梯、两座防空台缓坡、门前横向通行均通过。总览与防空台预览已目视检查；图片 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\12-exterior-overview.png`、`13-exterior-player.png`、`14-aa-platform.png`。
- 隔离夹具 `Tests~/Editor/AuthoredMonsterRouteTests.cs` 7 例，加 `FacilityExteriorPlayModeTests.cs` 1 例（实际进入 PlayMode），合计 **8/8 PASS，0 失败/跳过**。真实放置 8 个哨戒机枪、2 个双联导弹发射器；六只实怪走完六分支并扣核心 12 血；同速 2.2 m/s 的控制对照旧飞行 29.85 s、新飞行 53.49 s，倍率 1.792。XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\exterior-expansion\runtime-tests\results.xml`；临时复制到 Assets/Editor 的两份夹具及 meta 已清理。飞行计时探针没有血量、未受攻击；该结果不代表完整波次平衡验收。
- 本轮首次生成在碰撞同步前取支撑失败，已在配置玩法前补 `Physics.SyncTransforms()`。一次 NoNewWindow 启动触发 Burst 子进程 Console 的 Lock violation，改为隐藏独立进程启动后成功；最终构建日志 `exterior-expansion\build-preview-hidden.log` 含正常结束标记。未做人工 PlayMode 操作及完整 Player 构建。
- 清理测试源码后的正常 `ValidateSavedScene` 编译与共享 `Validate Trap Grids` 已通过，20 套均对齐、无埋入/悬空/无支撑/占道。覆盖 928 个不同 XZ 坐标，12 个坐标在不同楼层重合；按楼层累计是 940 格。两座防空台中心已用正式 40 m 导弹射程验算覆盖中轴飞行线。该次外场验证时哨戒机枪射程为 5 m，外场保留 12 m 净宽通道，因此当时使用 XM777 等长射程陷阱；截至 2026-11-20，哨戒机枪默认索敌范围与射程已调为 10 m。
- 因射程检查补强同一运行时夹具，正式外场 XM777 实际对中路地面目标造成 45 点伤害，防空台内侧的正式双联导弹对中轴空中目标造成 45 点伤害；之后六路漏怪与同速飞行对照仍通过，最终 **8/8 PASS**。外场 8 块地面阵地的生产校验改用正式 4×4 m XM777 占位。重复运行仍复用上述 XML 路径，最终日志包含 `FACILITY_COMBAT_ACCEPTANCE_PASS` 与 `FACILITY_RUNTIME_ACCEPTANCE_PASS`。

## Alpha Striker 技能维护（2026-11-18）

- `.agents/skills/alpha-striker-unity/SKILL.md` 保留共同约束与任务路由；既有玩法细节移入 `references/gameplay.md`，新增 `references/facility-authoring.md` 汇总双层设施专用生成链、同源路线、真实胶囊/大怪几何通行和验收边界。
- Unity 参考区分 executeMethod 与 runTests 的退出参数，要求本轮日志/产物及新 XML 证据；地图参考按当前配置恢复手工对象，避免固定恢复旧飞行怪、删场景触发导入或自动整文件回滚。本次为技能文档维护，不代表新一轮 Unity 或玩法验收。

## 双层设施扩容与货运动线（2026-11-18）

- 已实施 `DOUBLE_LAYER_FACILITY_EXPANSION_PLAN.md` 的建筑几何部分。主地板 72×96 m，中心 (0,-0.25,8)，边界 x=±36、z=-40…56，面积 6,912 m²（相对原主地板 +44%）；前立面 z=-29.5、二层 y=6.4 保留，后墙移到 z=55.5。外挑检修平台重新接到后墙，末端基础到 z=70，不计入主地板 96 m 进深。
- 新货运链：一层三路 x=-24/0/24 → 宽汇合区 → 中央 12 m 净宽主坡（z0…32，y0→5.2）→ 18×18 m 分流平台 → 10 m 净宽支坡（x9…17 与镜像，y5.2→6.4）→ 两侧 18 m 转向平台 → x=±27 的二层长回廊 → 核心两侧入口。核心移到 (0,-18)，18×18 m 基座上表面改为与二层齐平。主坡前后各 2 m、支坡前后各 1 m 变坡，坡道、栏杆、支撑与洞口均在源 JSON 中维护。
- 一层工位、货架和服务房重排，新增柱梁避开汇合区和通高洞口。两座原玩家楼梯的 170 个子对象保持不变；其源路径标记明确禁用、断链，不并入货运图。大怪代理长 12 m，地面出生中心由 z=-37 前移到 -33，以保证整只代理落在前场地板内。
- 源 JSON 新增隐藏的 `route-cargo-*` 路径节点，位置为实际走面高度（不加 .3 m 标记偏移），3 个 `route-cargo-left/middle/right-start` 经 links 分出 6 条至 role=end 的路径。`DoubleLayerFacilityAuthoring.Cargo.cs` 从同一源图读取几何验证路线，不维护第二套坡高公式；场景生成仍过滤所有玩法映射。
- 标出 10 块 `defense-reservation` 几何预留区，总计 432 m²：一层 4×48 m²、二层 4×48+2×24 m²。生产校验检查障碍、4.8 m 高空间及各角支撑。它们不是已启用的陷阱网格；尚未测得相对原图的运行时格数/陷阱容量增幅，不能把主地板 +44% 当成陷阱容量 +44%。
- 项目记录版本 Unity `6000.6.9f1` 执行 `DoubleLayerFacilityAuthoring.BuildAndPreview` 成功。保存前与重载后均通过实际 FPS 胶囊的楼梯往返、屋面露天、主地板尺寸、10 块预留区和 6 条货运几何路线检查。8×12×4.2 m 代理另加 .6 m 净空，沿线 .5 m 步距、转角 5° 步距检查碰撞和足迹支撑；坡段接缝探针避开端面法线误判。路线 177.53…193.66 m，入口最长/最短差约 9.1%。这是几何扫掠，不是运行时 AI 寻路、动画或战斗验证。
- 最终场景为 1,124 个源对象、1,108 个 Renderer、1,112 个 Collider；仍为 geometry-only，无怪物出怪、寻路网格、陷阱放置网格或战斗接入。未做人工 PlayMode、完整 Player 构建及旧图同口径路线增幅测量。专用验证属于生产 Authoring 入口，未在 Assets 留测试源码。
- 源 `Assets/Editor/MapForge/MapSources/double-layer-facility.json` 与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` SHA256 一致。预览 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\01-overview.png` 至 `11-longitudinal-section.png`，总览、上下层、坡道、分流及剖面已目视检查。最终日志同目录 `expansion-final-build.log` 包含 `Exiting batchmode successfully now!`，无编译错误或方法异常。
- 扩容前源、生成器、场景备份：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\expansion-backup\20261118-005843\`；每次生成场景另备份到 `backup\<时间戳>\`。一次性生成脚本 `expand-facility.py`、静态审阅和路线报告均在该桌面素材目录。正式重建继续直接读取源 JSON，不依赖一次性脚本。

## 双层设施第一轮结构改造（2026-11-18）

- 地图源 `Assets/Editor/MapForge/MapSources/double-layer-facility.json` 与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 同步为工业检修中心灰盒（635 个源对象）。主区域仍 60×80 m、二层楼面 y=6.4；侧/后墙顶降到 y=7.6，前立面移到 z=-29.5，入口前约 10 m 变为卸货前场，二层保持露天。
- 新增 36 根柱及主次梁；一层三条运输通道 x=-20/0/20，检修工位、备件货架与四间服务房沿通道外侧组织。后侧二层门接有支柱的露天检修平台；平台为本轮建筑空间，尚未接怪物玩法。
- 两座楼梯井中心仍 x=±14.5、z=20…30，改为双跑折返：每跑 18 个踢面、单级 3.2/18 m，踏步深 .3 m、跑宽 2.2 m。下跑 x=中心-1.25 从 z21 向北升到 y3.2，中间平台 z26.4…29.4，上跑 x=中心+1.25 向南返回，z20…21 的出口平台顶 y6.4。JSON 中楼梯路径节点相应更新，生成器仍过滤所有玩法映射。
- `DoubleLayerFacilityAuthoring` 生成两跑各自的不可见平滑碰撞面。`Build` 保存前先验几何与真实 FPS CharacterController 往返上下楼、平台转弯、三路地面通行及 3.8 m 净空；屋面检查同时检测 Collider 和 Renderer bounds。批处理一站入口 `BuildAndPreview`，新增 `05-workshop.png`、`06-ground-cutaway.png`（剖切只临时关闭 Renderer，不修改已保存场景）。
- 修复旧核心圆盘的碰撞：Unity 圆柱默认 CapsuleCollider 在扁平非等比缩放后半径变成 9 m，穿楼板堵住一层中路。将 `core-platform`、`core-pedestal` 改为矩形设备基座，尺寸/位置保留，避免引入导入器全局变更。
- 源文件备份：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\round1-backup\20261118-001821\`。场景重建前自动备份 scene、meta 与旧预览到同级 `backup\<时间戳>\`。
- 验证完成：源数据静态检查通过（ID、父级、路径链接、正尺寸、500 个地面采样、6 个屋面样本）；项目记录版本 Unity `6000.6.9f1` 执行 `BuildAndPreview` 成功，保存前与重新载入后均通过 `FACILITY_STAIRS_PASS`、`FACILITY_GROUND_ROUTES_PASS` 和露天检查，635 个对象 / 622 个 Renderer / 626 个 Collider。最终日志 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\round1-final-build.log` 有 `Exiting batchmode successfully now!`，无编译错误和方法异常。
- 六张预览生成完成，已目视检查总览、下层剖切、楼梯口与车间视角；源 JSON 与 MapForge 示例 SHA256 一致。未做人工 PlayMode 操作、完整 Player 构建或飞行怪战斗验证；本轮仍是 geometry-only 场景。生成材质库随场景保留，Unity 自动序列化 YAML 的空值尾空格不作手工格式化。

## 开发测试三段式出怪链（2026-11-16）

- `Assets/Editor/DeveloperTestSpawnChainAuthoring.cs` 提供菜单 `Tools/塔防/开发测试/配置三段式出怪链` / `校验三段式出怪链`，批处理入口分别为 `DeveloperTestSpawnChainAuthoring.ApplyMainSceneBatch` / `ValidateMainSceneBatch`。
- 配置主场景全部地面出怪口，每个入口共 9 只：第 1 波蒙面士兵 3 只；第 2 波蒙面士兵 4 只，其中 2 只按 50% 均匀混刷快速小怪（速度取 `MonsterSpeciesCatalog.FastRunner.MoveSpeed`）；第 3 波自爆机器人 2 只。每只间隔 1.5 秒，开局等待 2 秒，波间等待 5 秒。当前 3 个地面入口合计最多 27 只；飓风无人机入口及其 3 波 × 3 架配置不变。
- 配置前自动备份主场景及 `.meta` 到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\DeveloperTestSpawnChain\scene-backups\<时间戳>\`。2026-11-16 本次备份为 `...\20261116-165224\THREE_ROUTE_MERGE_MAP.unity`。
- 验证：项目 Unity `6000.6.9f1` 执行 `ApplyMainSceneBatch` 与 `ValidateMainSceneBatch` 均成功，后者输出 `DEVELOPER_TEST_SPAWN_CHAIN_PASS`；场景 diff 为 3 个地面出怪口的波次配置更新。未做 PlayMode 人工观察出怪、战斗与自爆行为。

## MGX5 瞄准镜：镜内放大 + 十字分划（2026-11-16）

- 新增运行时 `Assets/Scripts/FPS/Weapons/WeaponScopeSight.cs`，由 `FirstPersonPlayerBootstrap.EnsureWeaponScopeSight` 幂等挂到玩家根节点；MGX5 预制体（`Assets/KINEMATION/FPSAnimationPack/Prefabs/MGX5.prefab`，非仓库资产）本身不改。
- 触发判据：`PlayerSprintAimBridge.IsAiming` 为真、菜单未接管光标、且当前手持武器名包含 `scopeWeaponName`（默认 `mgx5`，忽略大小写与 `.prefab` 后缀）。武器名优先反射调用包内 `FPSPlayer.GetActiveWeapon()`；拿不到时退回「场景层级中名字命中且激活」的兜底。
- 镜内放大：`LateUpdate`（执行顺序 1010，晚于包内相机与 `HipFireCrosshairUI`）接管 `Camera.fieldOfView`，从进入瞄准那一帧的实际 FOV 用 SmoothStep 混合到 `aimFieldOfView`（默认 22°），`zoomInSpeed 12` / `zoomOutSpeed 10`；**不要在任意帧写死腰射 FOV**——包内 ADS 相机动画会改 FOV，混合起点必须采样当帧实际值。
- 十字分划：`OnGUI` 在屏幕中心绘制带中心间隙（`centerGap`）的十字，臂延伸到屏幕边缘内缩 `edgeMarginFraction` 处，线条/描边颜色与粗细均可序列化；透明度跟随 `zoomProgress` 淡入淡出。腰射准心 `HipFireCrosshairUI` 在 ADS 时隐藏，两者不重叠。
- 静态接口（供测试）：`WeaponScopeSight.BlendFieldOfView(base, aim, progress)` 与 `MatchesScopeWeapon(name, filter)`。
- 验证（2026-11-16，Unity `6000.6.9f1`）：批处理编译 `AssetDatabase.Refresh` 0 个 `error CS`、日志含 `Exiting batchmode successfully now!`；临时 EditMode 用例 3 例（混合端点/钳制单调/武器名匹配）**3/3 PASS**，XML `C:\Users\ASUS\Desktop\陷阱素材文件夹\ScopeSight\tests\editmode-results.xml`；跑完已删除临时源码与 `.meta` 并复跑编译确认。注意：Unity 批处理跑 `-runTests` **不能带 `-quit`**，否则测试框架未启动就退出、不产出结果 XML。
- 未做：主场景 PlayMode 人工键鼠观察 ADS 实际观感（放大倍率、分划粗细是否合适）、MGX5 专用镜内遮罩/镜筒视野、完整 Player 构建。

## 新怪物：自爆机器人 SelfDestructBot（2026-11-15）

### 外观质量更新（2026-11-29）

- 定稿采用双目传感器头、收腰胸壳、锥形大腿铸件、膝部减速器、小腿推杆和橡胶接地垫。腿骨枢轴校准到髋、膝与踝轴。Blender 网格为 29,316 顶点、57,516 三角面，含背部组件的模型高约 1.78 m。
- 桌面制作脚本同时生成 1024×1024 共享涂层图 `Assets/Models/SelfDestructBot/Textures/SDB_SurfaceGrunge.png`。非发光 Lit 材质使用该图，镜头和警示灯保留独立材质。运行 `SelfDestructBotAuthoring.CreateAll` 可重建绑定。
- 最终 FBX 经 Unity 重导入，`ProbeBatch` 报告 `SELF_DESTRUCT_BOT_PASS`。材质全部绑定，四段动画和挂点可读取。桌面 SelfDestructBot 目录保存 `chassis-build.log`、`chassis-probe.log` 和正背面、步态预览，未在雷鸣工厂 Play Mode 实机目视检查。

### 初版记录

- 模型/动画由桌面素材目录的 Blender 脚本产出：`C:\Users\ASUS\Desktop\陷阱素材文件夹\SelfDestructBot\build_selfdestruct_bot.py`
  （同目录有 `README.md`、`SelfDestructBot.blend`、`preview_*.png`、`build.log`、`unity-*.log`，v1 备份在 `backup-v1\`）。
  导出到 `Assets/Models/SelfDestructBot/SelfDestructBot.fbx`（13 850 顶点 / 13 674 面，高 1.96 m，机头朝 Unity +Z）。
- 生成链（幂等，**手改预制体会被覆盖**）：`Assets/Editor/Enemies/SelfDestructBotAuthoring.cs`
  → 13 个 `M_SDB_*` 材质（`Assets/Models/SelfDestructBot/Materials`）、导入设置与 `OnArmSwing` 动画事件、
  `Assets/Animations/SelfDestructBot/SelfDestructBot.controller`、`Assets/Resources/SelfDestructBotEnemy.prefab`。
  菜单 `Tools/塔防/生成自爆机器人预制体` / `校验自爆机器人预制体`；批处理 `SelfDestructBotAuthoring.CreateAll` / `ProbeBatch`（输出 `SELF_DESTRUCT_BOT_PASS`）。
- 动画片段：`SDB_Idle`(60f 循环)、`SDB_Walk`(40f 循环)、`SDB_Attack`(48f 单次，**第 22 帧命中**)、`SDB_Prime`(30f 循环)。
  骨架 `Root→Hips→Chest→Head/Bomb/Arm_*→Forearm_*`、`Hips→Thigh→Shin→Foot`；锚点 `SDB_Hand`（Forearm_R 下）、`SDB_Bomb`（Bomb 骨骼下）由生成器创建。
- 玩法：`Assets/Scripts/TowerDefense/Enemies/SelfDestructBotUnit.cs`（动画层，接收动画事件 `OnArmSwing`）+
  `SelfDestructBotEnemy.cs`（玩家进入 7 m 停步挥臂；走到「地面可攻击陷阱」1.8 m 内停步蓄爆 1.2 s，3.6 m 范围伤害；
  自爆走 `Destroy` 而非 `TakeDamage`，`EnemyInstance` 记为 `Despawned`，**不发击杀奖励**）。爆炸表现是程序化的 `SelfDestructBlastFx`。
- 警示灯（2026-11-16）：新增 `Assets/Scripts/TowerDefense/Enemies/SelfDestructBotWarningLight.cs`；`SelfDestructBotAuthoring.BuildEnemyPrefab` 将机器人 `M_SDB_BombGlow` Renderer 绑定进去。非蓄爆时 emission 保持低亮，`SelfDestructBotEnemy.IsPriming` 为真时以 3.5 Hz 脉冲到峰值；需有 `M_SDB_BombGlow` 材质槽，改模型命名/材质时同步调整生成器筛选。
- **不变量**：自爆机器人预制体**不能**带 `GroundEnemyCombat`——两套逻辑会抢 `MonsterPathFollower` 的 `FollowCombatPath` / `CombatMovementPaused`；
  `EnemySpawnPoint.CreateEnemy` 已对 `SelfDestructBotEnemy` 跳过自动添加（改这段时要一并保留）。
- 验证（2026-11-15）：Unity `6000.6.8f1`（`ProjectVersion.txt` 记录版本）批处理 `CreateAll` + `ProbeBatch` 均成功，
  日志含 `Exiting batchmode successfully now!`、无 C# 编译错误；探针 27 项全 OK（组件/骨骼/4 段动画/13 材质槽全绑定/Resources.Load 可取）。
  未做 PlayMode 实机验收（挥臂伤害、自爆范围、陷阱目标筛选的实际手感）；模型仅在 Blender 做过静态与姿态渲染验收。
- 本次验证（2026-11-16）：Unity `6000.6.9f1` 执行 `SelfDestructBotAuthoring.CreateAll` + `ProbeBatch` 成功，日志无 C# 编译错误/异常，探针 `SELF_DESTRUCT_BOT_PASS` 且包含警示灯组件。未做 PlayMode 的灯光闪烁观感及攻击/移动实机验收。注意 `BuildController` 每次会先删除并重建 controller 资产，ID 会变化。
- 接入关卡：给地面出怪口的 `WaveSpawnSettings.enemyPrefab`（或默认 `enemyPrefab`）填 `Assets/Resources/SelfDestructBotEnemy.prefab`。

## Unity 编辑器文档版本历史（2026-11-15）

- 当时的文档基准版本更新为 `6000.6.9f1`，默认直接安装路径为 `C:\Program Files\Unity 6000.6.9f1\Editor\Unity.exe`。
- 本次仅同步文档，不修改 `ProjectSettings/ProjectVersion.txt`，不代表已完成项目迁移或新版编译验收；实际运行仍读取该配置并核实对应安装。
- 下方带日期的验证、编译与测试记录保留实际使用的历史版本，不作为当前版本依据。

## 玩家腰射十字准心（2026-11-15）

- `Assets/Scripts/FPS/UI/HipFireCrosshairUI.cs` 负责绘制屏幕中心四段式十字准心；外观参数（颜色、线长/粗细、中心间距、描边）均为序列化字段，后续可在玩家预制体上配置或扩展自定义准心样式。
- `FirstPersonPlayerBootstrap` 幂等地为包内玩家、运行时生成玩家和场景内旧控制器玩家挂载该 HUD。腰射显示、`PlayerSprintAimBridge.IsAiming` 为真时（ADS）隐藏；`TrapSelectionMenu` / `GameStartMenu` 接管光标时隐藏。
- 移动扩散在 `HipFireCrosshairUI.LateUpdate`（执行顺序 1000）采样最终 `CharacterController.isGrounded` 与帧间水平位移，兼容旧控制器 Update 移动和包内 LateUpdate 垂直移动。奔跑额外间距 8、腾空 12、落地叠加 10（1080p 像素），扩散/收拢速度分别 90/30，落地冲量按 35/秒衰减，均可序列化配置。旧控制器复用 `IsSprinting` 并排除静步；包内复用桥接奔跑请求，并要求实际前向移动且速度至少 5 m/s（调整包内行走/奔跑速度时需同步设置 `minimumSprintSpeed`）。菜单、控制器禁用和爬梯时清空采样，首次采样不触发落地；ADS 隐藏规则沿用。
- 移动扩散验证（2026-11-15）：按 `ProjectVersion.txt` 使用对应 Unity 执行 `UnityEditor.AssetDatabase.Refresh`，日志有 `Exiting batchmode successfully now!`，无 C# 编译错误、无异常。日志：`C:\Users\ASUS\Desktop\陷阱素材文件夹\Crosshair\movement-spread-compile.log`；尺寸示意图（非游戏截图）：同目录 `movement-spread-reference.png`。未做主场景人工 PlayMode 动态观感验收或完整 Player 构建。
- 验证：项目记录版本 Unity `6000.6.8f1` 批处理导入/编译日志以 `Exiting batchmode successfully now!` 结束，未发现 C# 编译错误；有既存 API 弃用等警告。未做主场景实机观感验收。

## 资源清理第一轮（2026-11-14）

- 按 `docs/plans/RESOURCE_CLEANUP_PLAN.md` 的低风险候选清单，将 `Assets/Models/GameplayLadder.blend` 迁至 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameplayLadder\`，将 `Assets/Models/create_test_monster.py` 迁至 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TestMonster\`；若存在同名 `.meta`，与资源一并归档。
- 在计划允许扫描的源码、编辑器、模型、项目设置及包目录内，未发现两者的计划外路径引用。正式 FBX、Prefab、Resources、场景和 MapForge 资产未修改。
- 两个迁移 `.meta` 的 GUID 均无项目内引用；对允许目录检查后孤立 `.meta` 与空目录均为 0。Unity 导入/编译验证未执行（本次仅移出编辑器中间态文件，无运行时代码改动）。

## 颜色光柱传送（2026-11-01）

- `Assets/Scripts/FPS/Player/ColorPillarPortal.cs` 是运行时组件：玩家进入光柱触发区并持续 3 秒后，传送到最近的另一根同 `colorId` 光柱；计时按玩家根对象累计，离开会清零，抵达目标后必须离开才能重新触发。
- `Assets/Editor/Level/ColorPillarPortalAuthoring.cs` 的 `CreateAssetsAndPlaceInMainScene` 会生成 `Assets/Prefabs/ColorPillarPortal.prefab` 和 URP 材质，并在 `Assets/Scenes/THREE_ROUTE_MERGE_MAP.unity` 放置 Blue A/B 示例；入口为 `Tools/行动打击/生成颜色传送门并放入主场景`。新增颜色可复制该预制体并修改 `colorId`、材质及灯光颜色。
- 验证：项目 Unity 批处理 `ColorPillarPortalAuthoring.CreateAssetsAndPlaceInMainScene` 成功，脚本编译无错误，写入主场景两处预制体实例。未执行主场景 PlayMode 实机走入与传送验收。

## 哨戒机枪密集阵分支开火特效（2026-10-31）

- 新增运行时 `Assets/Scripts/TowerDefense/Traps/PhalanxFireFx.cs`：枪口火光 + 曳光弹，只由 `PhalanxAutoCannon` 的事件驱动。两者都是**程序化生成**（3 个交叉 quad + LineRenderer 池 + 运行时加法混合材质），所以 `PhalanxVisual.prefab` 里只挂组件、不需要美术 FX 网格，重生成预制体不会丢。
- `PhalanxAutoCannon` 新增 `ShotTraced(muzzle, aimPoint)` 事件（`ShotFired(muzzle)` 保持不变，火光与抛壳仍走它）。曳光弹必须走 `ShotTraced`，因为只有它带落点。
- 抛壳复用既有 `SentryShellEjector`（**没有**新写一份）：`BindWeapon()` 先找 `AutoSentryTurret`，再退回 `PhalanxAutoCannon`；`ejectionPort` / `casingPrefab` 为空时自动合成——抛壳口挂在 `PhalanxTurretRig.PitchPivot` 下（**不能挂 barrel cluster**，否则 1500°/s 自转会把弹壳甩成绕轴喷泉），弹壳是程序化黄铜圆柱。
- 50 发/秒的调参：`tracerEveryNthRound=1`、`tracerSpeed=240`、`tracerLength=2.4`（单发飞行约 0.23 s，约 11 条同时在天上）；抛壳 `poolSize=96`、`lifetime=1.2`（约 60 个同时存活）。
- 生成器 `PhalanxTrapAuthoring.CreateAssets` 现在会挂 `PhalanxFireFx` + `SentryShellEjector` 并写入 `muzzle` / `poolSize` / `lifetime` / `localVelocity`。**手改预制体会被覆盖**。
- 校验：`PhalanxTrapAuthoring.ProbeFireFxBatch` → `PHALANX_FX_PASS flash=on->off tracer=1->0 casing=1->1`。分支模型与特效资源仍由 `PhalanxVisual.prefab` 承载，视觉实例不创建第二个陷阱或占格。
- 预览入口：`PhalanxFireFxPreview.RenderPreview`（菜单 `Tools/塔防/预览哨戒机枪密集阵分支开火特效`，批处理需 `-WithGraphics`），输出三张 PNG 到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Phalanx\branch-only\fire-fx-preview\`。它同时打印 `PHALANX_FX_PREVIEW_CASINGS total=12 onScreen=12`，用 `WorldToViewportPoint` 数值确认弹壳在画面里。
- 抛壳口坐标系坑：`muzzle` 是 FBX 里的节点，局部轴**不是**世界上/右（`PHX_Base_Root` 带 X=270°）。合成抛壳口时用 `Quaternion.LookRotation(rig.BarrelDirection, Vector3.up)` 重建一个干净坐标系，否则 `localVelocity` 的 y 分量会变成水平甚至向下，弹壳一出膛就落地回收。
- 未做：主场景 PlayMode 实机观察 50 发/秒下的观感（火光亮度、曳光密度是否过密），未做完整 Player 构建。
## 哨戒机枪密集阵分支模型 · 转向轴系修复（2026-10-31）

- 建模完善（Blender 侧，脚本 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Phalanx\phalanx_build.py`）：按参考图 `密集阵.jpg` 补齐 ① 炮管加长到 0.62 m 并加**中段摇架套筒** `PHX_Barrel_Jacket` + 过渡颈筒 `PHX_Barrel_Neck`（原来炮组与炮座之间有可见悬空）② 楔形前装甲 `PHX_Turret_Cheek_L/R`（±22° 颊板）+ `PHX_Turret_Glacis`（-26° 首上装甲）③ 雷达背板 X 加强筋 `PHX_Radar_Brace_Clamp_L/R` ④ 前部光学镜 `PHX_Front_Optic` + `PHX_Front_Optic_Lens` ⑤ 圆柱供弹鼓 `PHX_Ammo_Drum` / `_Cap` / `_Hub`。
- **两个踩过的坑**：警示件原来用**实心圆柱**（`PHX_Barrel_Jacket_Band`、`PHX_Muzzle_Ring`），从正面把炮口轴线堵成一块橙色圆盘——炮口细节全看不见；改成 `primitive_torus_add` 圆环后才露出六根身管。另外炮组前移后必须先加颈筒，否则侧视图上炮管与 gun housing 之间出现悬空断口。
- 模型含六管炮口和前伸摇架。历史调姿后最终 FBX 有 160 个网格、约 3.01 万三角面；当前分支视觉外廓在 `branch-only` 目录记录的校验结果中确认。
- **转向轴系**：`PHX_Base_Root` 带 FBX 的 `X=270°` 节点旋转，子节点局部 `Vector3.up` 实际对应世界 **-Z**；`PhalanxTurretRig` 的偏航与俯仰必须先将世界轴换算到 pivot 父节点局部空间。用 `yawAxisLocal = Inverse(yawPivot.parent.rotation) * Vector3.up` 与 `pitchAxisLocal = Inverse(pitchPivot.parent.rotation) * Vector3.right`，修复后 `angle=0.00, aimed=True`。
- 材质解析表 `PhalanxTrapAuthoring.ResolveStyleKey` 增加 `Optic` → `MetalDark` 令牌（新增件走生成器而不是手改预制体）。
- 回归：`Tests~/Editor/PhalanxTurretRigTests.cs` 验证分支视觉 120 帧收敛及旋转父节点下偏航轴方向。
- 中间态：`C:\Users\ASUS\Desktop\陷阱素材文件夹\Phalanx\`（脚本、`.blend`、FBX、`preview\*.png`、`modeling-pass2-20261031\backup\` 改动前备份）。

## 防空导弹发射架 · 配色修复（2026-10-30）

- 症状：游戏内发射架「没有颜色」。根因是 `Assets/Models/Trap_Base_Disc_Dual_Launcher_Loaded.fbx` 的 11 个材质全部是 **FBX 内嵌子资产**（`guid: a1b2c3d4e5f6478899aabbccddeeff01`，type 3），材质名有语义（`Trap Base Dark Metal` / `Launcher Body Metal` / `Launcher Rail` / `Missile Body` / `Missile Nose` / `Missile Details` / `Missile Fins` / `Launcher Pylon Metal` / `Inner Groove` / `Warning Edge`）但**颜色全白**，所以整机渲染成一片白色高光（像素对比：旧渲染 top50 平均值 255,255,255）。预制体 `Assets/Prefabs/DualMissileLauncher.prefab` 直接引用了这些内嵌材质。
- 修复走生成器，不手改预制体：`MissileLauncherTurretAuthoring` 新增 `EnsureLauncherMaterials()` / `ApplyLauncherMaterials(root)` / `CreateLauncherPrefab` 里在 `FitLauncherToFootprint` 之后、挂尾焰之前调用。生成 `Assets/Models/DualMissileLauncher/Materials/M_DML_*.mat`（11 个 URP/Lit），按 **FBX 材质名 → 渲染器名 → 兜底装甲色** 三级解析（`ResolveLauncherStyle` / `MatchStyleToken` / `IsGenericMaterialName`），因此模型改名或换模型时只需改 `LauncherPartStyles` 表。
- 实际绑定：`DarkMetal`x3（机座盘/踏板/内圈）、`InnerGroove`x1、`WarningEdge`x9（外警示圈 + 8 个 `Radial_Lock`）、`PylonMetal`x3、`LauncherBody`x1、`Rail`x4（导轨/限位）、`MissileBody`x2、`MissileNose`x2、`MissileDetails`x2（弹尾环带，橙色标识）、`MissileFins`x8；备料 `ArmorLight` 供未匹配部件回退。共 35 个机体渲染器，8 个尾焰渲染器仍走既有 `Exhaust_*` 加色材质。
- **金属度全部压到 ≤0.55**：地图多为室内/半室内且没有反射探针，高金属度会让部件发黑；`WarningEdge` / `MissileDetails` 用橙色（#E87A12 / #E67517）、`MissileNose` 用红棕（#BD381F）、弹体近白（#EDEBE0），保证颜色可辨。
- 菜单图标同源：`TrapSelectionMenuAuthoring` 的 `dual_missile_launcher_loaded` 图标渲染自该预制体，新增批处理入口 `RegenerateDualMissileLauncherIconBatch()`（`GenerateIcons(false, "dual_missile_launcher_loaded")`）刷新 `Assets/Models/TrapMenu/Icons/dual_missile_launcher_loaded.png`。**坑**：图标/预览类渲染必须带 `-WithGraphics`，无图形批处理会写出整张 192 灰的空白图。
- 验证：`MissileLauncherTurretAuthoring.ProbeLauncherMaterials`（只读探针，打印 35 个渲染器的 FBX 材质名与解析结果）+ 预制体 YAML 静态核对（35/35 槽位绑定 `M_DML_*`、全部 `Universal Render Pipeline/Lit`，材质来自 `.mat` 而非 FBX 内嵌）；渲染对比 `MissileLauncherTurretPreview.RenderReloadStatePreview`。场景内没有预制体实例（运行时由 `TrapDefinition` 放置），无材质覆盖需要清理。
- 预览亮度注意：`RenderReloadStatePreview` / 图标渲染把线性渲染值直接写进 PNG，**画面比游戏内暗/过曝**，别据此判断配色；配色以 `.mat` 数值 + 游戏内观感为准。配色板图 `launcher-palette.png` 由 `.mat` 数据生成。
- 产物目录（含改动前预制体备份、探针/渲染日志、配色板、对比图）：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DualMissileLauncher\material-fix-20261030\`。
- 未做：主场景 PlayMode 实机观察发射架在真实光照下的观感，也未做完整 Player 构建。

## 防空导弹发射架 · 逐管装填表现（2026-10-30）

- 需求：某一位置（导轨/发射管）的导弹发射后，**该位置变为空管**，直到装填完毕才重新出现导弹。
- 新增运行时 `Assets/Scripts/TowerDefense/Traps/MissileLauncherReloadVisual.cs`：按管维护 `tubeLoaded[]`，空管时只把该管导弹的 **Renderer 关掉**（`Renderer.enabled = false`），**不** `SetActive(false)`——`Missile_01/02` 同时是 `MissileLauncherWeapon` 的发射口与尾焰喷嘴基准，节点一停就丢掉位置。
- `MissileLauncherWeapon` 接线：`Awake` 里 `ResolveReloadVisual()`（找不到组件就 `AddComponent`，所以旧预制体/场景实例也能生效），把 `muzzleA/muzzleB` 通过 `SetTubes` 交给装填组件；发射时 `NextTubeIndex()` 决定这一发来自哪根管子并立刻 `ClearTube(index)`；`Advance` 顶部在 `reloadRemaining` 归零的那一帧调用 `FinishReload()` 恢复两管。目标中途消失也照常走完装填（否则会永久空管）。
- 管序固定：`Missile_01` = 0（先发），`Missile_02` = 1；`NextTubeIndex` 仍是齐射轮换（`missilesLaunchedInSalvo % 2`），改轮换规则只改这一个函数。
- 生成器 `MissileLauncherTurretAuthoring.WireWeapon` 现在会把组件挂进预制体并写 `reloadVisual` / `tubeVisuals`；`Assets/Prefabs/DualMissileLauncher.prefab` 已重新生成（阵位调参未变：`reloadTime 4`、`projectileSpeed 100`、`maxFlightRange 50`、`flightRangeFollowsDetection 0`）。改模型或重新生成后请复查这两个引用。
- 回归：`Assets/Editor/MissileLauncherWeaponTests.cs` 新增 3 例——`FiredTubeStaysEmptyUntilTheReloadFinishes`（逐管清空 + 装填中仍为空 + 目标消失也恢复）、`EmptyTubeHidesOnlyThatRailsMissileMesh`（只关网格、节点与发射点位置保留）、`AuthoredPrefabWiresOneReloadVisualPerTube`（预制体两个位置绑定 `Missile_01/02`）。`RunEnemyDamageResistanceTests.ps1 -Fixtures MissileLauncherWeaponTests,MissileLauncherTurretTests` **24/24 PASS**（Unity `6000.6.7f1`），XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DualMissileLauncher\reload-visual-20261030\tests\20261030-213722-439\editmode-results.xml`。预览/回滚备份同目录（含改动前的 `DualMissileLauncher.prefab`）。
- 看图入口：`MissileLauncherTurretPreview.RenderReloadStatePreview`（菜单 `Tools/塔防/预览导弹装填状态`，批处理需 `-WithGraphics`），渲染「两管满装 / 左管空 / 两管空」三张 PNG 到 `%TEMP%\alpha-striker-unity\launcher-reload-preview`。
- 未做：主场景 PlayMode 人工观察整轮齐射→空管→装填回满的完整节奏。

## 防空导弹发射架射程调整（2026-10-30）

- 探测半径 `MissileLauncherTurret.detectionRange` 由 **12 m 改为 40 m**（源码默认值与 `Assets/Prefabs/DualMissileLauncher.prefab` 序列化值同步），判定仍是发射架根节点到 `EnemyInstance` 枢轴的 **3D 球面距离**，且仍然只打空中目标（`targetFilter: AirOnly`）。
- 弹体射程与探测解耦：`MissileLauncherWeapon.maxFlightRange` 由 18 m 改为 **50 m**，新增序列化开关 `flightRangeFollowsDetection`（默认 false）。`MissileLauncherWeapon.LaunchOneMissile` 在 `ConfigureTuning` 之后调用新增的 `MissileProjectile.SetFollowMountRange(bool)`，因此 `MissileProjectile.MaxFlightRange` 不再被发射架的 40 m 覆盖，自爆点按 50 m 飞行距离结算。
- 之所以需要这个开关：预制体 `projectilePrefab` 为空，运行时走 `CreateFallbackMissile` 兜底弹体，其 `useTurretRangeAsMaxFlightRange` 默认 true 会把弹体射程强制改回探测半径——只改 `maxFlightRange` 数字无效，这是本次踩到的点。
- 回归用例加在 `Assets/Editor/MissileLauncherWeaponTests.cs`：`AuthoredLauncherUsesFortyMetreDetectionAndFiftyMetreFlightRange`（预制体 40/50 + 开关为 false）与 `LaunchedMissileKeepsFiftyMetreFlightRangeWhenDetectionIsForty`（真实预制体发射链路断言 `MaxFlightRange == 50`）。入口 `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1 -Fixtures MissileLauncherWeaponTests,MissileLauncherTurretTests`。
- 弹速由 **60 m/s 提到 100 m/s**（`MissileLauncherWeapon.projectileSpeed` 默认值与预制体序列化值同步，`MissileProjectile.speed` 默认值一并对齐）；转向速率由 **180°/s 提到 360°/s**（`turnRateDegrees`，武器与弹体默认值及预制体同步）。100 m/s ÷ 360°/s 的转弯半径约 **15.9 m**，与 40 m 探测半径配合后横穿目标可被追上；再提弹速时必须同步检查该半径，否则会退化成直线弹。
- 装填时间由 **6 s 压到 4 s**（`MissileLauncherWeapon.reloadTime` 默认值与预制体序列化值同步）；齐射仍是 2 发、间隔 0.25 s，因此持续输出从约 0.33 发/秒提升到约 0.5 发/秒。升级系统仍然只改导弹直击/溅射伤害，不提供射程分支；`TrapUpgradeMenuSession` 未新增射程预览。

## 飓风无人机接入为飞行怪物（2026-10-30）

- 无人机从「只有动画的表现预制体」变成**可接入出怪口的飞行怪物**。新增运行时 `Assets/Scripts/TowerDefense/Enemies/HurricaneDroneEnemy.cs`（`[RequireComponent]` MonsterPathFollower + EnemyHealth + HurricaneDroneUnit）：按实际位移/偏航切 `FlyForward`/`BankTurn`/`Hover`（攻击状态不抢，交给 `HurricaneDroneUnit` 的 `attackClipSeconds` 收尾），索敌后悬停播 `HD_Attack`，`OnGunFire` 动画事件（6 发）逐发结算：陷阱走 `TrapInstance.TakeDamage`，玩家走 `PlayerHealth.TakeDamage`，不生成弹丸、不套 `MissileAimSolver`。
- 选靶：`attackRange` 45 m 内陷阱，默认**优先打能对空的陷阱**（`MissileLauncherTurret`），其次最近陷阱/玩家（`allowAttackPlayer` 可关）。射界只看水平 `aimConeDegrees = 40°`，并用 `Physics.RaycastAll` 跳过自身与目标做视线检测。
- 位移仍是**唯一一条**飞行分支 `MonsterPathFollower.InitializeFlying`，不新增寻路；悬停开火通过临时把 `follower.MoveSpeed` 置 0 实现（`CombatMovementPaused` 只在 `followingCombatPath` 时生效，对飞行无效，别再踩这个坑）。
- 预制体由 `HurricaneDroneAuthoring.CreateAll` 生成：表现件 `Assets/Prefabs/HurricaneDrone.prefab`，飞行怪物 `Assets/Resources/HurricaneDroneEnemy.prefab`（`EnemyHealth` 260 血、`MonsterPathFollower` flying + 速度 3.4 + 飞行高度 10）。**不加 `GroundEnemyCombat`**（飞行怪必须在近战追击中缺席，`ProbeEnemyPrefabBatch` 会检查）。构建逻辑抽成 `CreateDroneInstance`，两个预制体共用同一套 Animator/Muzzle/Unit 装配。
- 新增 `Assets/Editor/Enemies/HurricaneDroneSpawnAuthoring.cs`：幂等创建/刷新主场景空中出怪口 `Enemy Spawn Flying Drone`（父节点 `MapForgeWorld`，位置 `(-60,16,-40)`，`entranceAltitude 16`、`flyingSpawnSpread 4`、每波 3 只、间隔 2 s、首波延迟 12 s）。**坑**：`ApplyModifiedProperties` 会触发 `EnemySpawnPoint.OnValidate → EnsureWaveSpawnData`，用当时的 `enemiesPerWave`（默认 10）补默认逐波条目，所以逐波设置必须在基础字段之后用第二遍 `SerializedObject` 显式重写（`ApplyWaveSettings`）。
- 验证（Unity `6000.6.7f1`）：`dotnet build Assembly-CSharp-Editor.csproj` 0 错误（仅既有 warning）；`CreateAll` 成功（材质 8、动画 4、两个预制体）；`ProbeEnemyPrefabBatch` 12 项 OK → `HURRICANE_DRONE_ENEMY_PASS`；`CreateSpawnPointBatch` → `HURRICANE_DRONE_SPAWN_PASS`（16 项）；场景 diff 95 行新增、0 删除。场景/预制体改动前备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\enemy-prefab-20261030\`。
- 校验加强（2026-10-30）：`HurricaneDroneSpawnAuthoring.ValidateSpawnPoint` 现在对**每一波**都断言（启用、预制体=无人机、数量=3、类型=Flying、飞行高度=10、`GetEnemiesPerWave`=3），并断言逐波条目数 = `TotalWaves`，不再只看第 1 波。复跑 `ValidateBatch` **31/31 OK → `HURRICANE_DRONE_SPAWN_PASS`**（日志 `%TEMP%\alpha-striker-unity\drone-spawn2.log`）；同批 `ProbeEnemyPrefabBatch` → `HURRICANE_DRONE_ENEMY_PASS`。当前主场景 `WaveManager.totalWaves = 3`、出怪口 `enemiesPerWave = 3`、`initialWaveDelay = 12`、`waveTransitionDelays = [15, 30]`、`spawnInterval = 2`，即 3 波 × 每波 3 架 = 9 架。
- 未做：主场景 PlayMode 实机出怪/飞行/机炮命中/被击落验收，开火特效、弹壳、音效、坠毁动画、对象池，以及完整 Player 构建。当前主场景里**没有**旧的 `Enemy Spawn Flying`，空中出怪口只有这一个。
- 注意：本机 Unity 图形编辑器可能正开着（占用 `Library/`），但 `run-unity-method.ps1` 的批处理仍能正常跑完；判定仍以日志 `Exiting batchmode successfully now!` 为准。

## 陷阱升级系统 · 第 7 步（2026-10-29）

- `TrapSelectionMenuView.Upgrades.cs` 增量扩展已有 Canvas，增加选择/升级页签、模态确认和普通四级方向步骤；`TrapSelectionMenuCardView` 添加独立圆框箭头回调。选择页保留原槽位分配并关闭菜单；升级页复用分类/分页，卡片点击查看、箭头打开确认，满级入口禁用。三级确认进入普通方向选择，再次确认才付款；完整分支选项仍留待第 8 步。
- `TrapUpgradeMenuSession` 仅持有报价快照/选中定义/弹窗导航，确认参数为 TrapId、预期等级和报价版本，调用既有付费 service 重验不可变报价（含 RunId、配置与费用）。成功结果页拒绝重复确认；失败刷新报价并要求重新确认。取消不预约资金、不扣款；余额、升级和换局事件刷新界面，换局关闭旧弹窗。
- 七类属性预览从 `TrapDefinition.Prefab` 的实际基础字段读取，新增只读基础值 getter；最大血量使用预制体的 `BaseMaxHealth` 或与放置时一致的 `TrapInstance.DefaultBaseMaxHealth`。维修与伤害独立倍率、扼喉双伤害、贝蒂爆炸、火焰直伤/燃烧及导弹直伤/溅射均按报价倍率显示，不实例化战斗组件。
- 弹窗为现有 Canvas 的独立顶层遮罩；背景 CanvasGroup 禁止点击和导航，菜单操作也显式拒绝弹窗期间的分配/清空/筛选。Esc 返回一级；N 关闭菜单并清空弹窗。沿用 `TrapSelectionMenu.CursorOwned` 和松开鼠标后恢复武器机制，两份玩家 `UpdateCursor` 已核对，均位于 `FirstPersonController.cs`，无需改动。`EnsureEventSystem` 仅在运行模式调用 DontDestroyOnLoad，允许编辑期初始化菜单验证。
- 编辑器入口 `TrapUpgradeMenuAuthoring.AddMissingControlsAndPreview` 仅补缺失控件，不重建现有 Canvas/卡片/图标/字体；首次预制体备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step7\prefab-backup\`，七类确认预览在同级 `upgrade-<TrapId>.png`。工具可重复调用，已有控件与字体/布局保留；`TrapUpgradeArrowRing` 用网格绘圆框，无额外贴图。
- 新增持久测试 `Tests~/Editor/TrapUpgradeMenuTests.cs`（24 例）；`RunTrapUpgradeRulesTests.ps1 -IncludeStep7` 包含前六步回归。最终 EditMode **204/204 通过，0 失败、0 跳过**，其中菜单 24、前六步 180；报告：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step7\20261029-233524-610\editmode-results.xml`。四个界面用例初始化真实 Canvas 和放置控制器，验证独立箭头、底层隔离、原槽位分配、余额事件/成功结果/重复确认、换局关闭、满级禁用及重复补齐不改布局/字体。测试中定位并修复 Unity 组件不能用 `??` 判空的问题，背景 CanvasGroup 使用 Unity 的显式 null 判定补齐。
- 已确认 8 份临时测试源码及 `.meta` 全部清理；随后正常 Unity 编译、`AddMissingControlsAndPreview`、菜单及升级目录校验通过，无 C# 编译错误或方法异常。日志：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step7\normal-compile.log`。七类预览已重新生成；预览时动态字体产生的自动缓存变化恢复到原资产，未替换用户字体。未做真实 PlayMode 人工键鼠操作或完整 Player 构建。

## 陷阱升级系统 · 第 8 步（2026-10-30）

- `TrapUpgradeCatalog.GetBranches` / `TrapUpgradeService.GetBranches` 提供方向列表唯一读取入口；`TrapUpgradeService.GetQuote` 对分支同时校验 catalog `integrated` 与 `branchEffectAvailable`，报价和提交均拒绝未接入分支，不能只靠界面开关收款。
- `TrapUpgradeMenuSession` 新增 `Branch` 导航状态、选中分支和方向报价快照。三级确认进入方向页；普通四级进入二次确认；分支进入独立详情页，未接入时确认按钮不可用。返回/Esc 依次回到方向页、三级确认，状态与余额不变；成功后仍拒绝重复确认。
- `TrapSelectionMenuView.Upgrades.cs` 在用户现有 Canvas 中增量创建滚动方向列表，普通四级和每个 catalog 分支分别展示说明、费用、属性和状态；底层 CanvasGroup 继续阻断点击，方向页、分支详情页返回时恢复 EventSystem 焦点。`TrapSelectionMenu.CursorOwned`、玩家两份 `UpdateCursor` 无需新增副本。
- `TrapUpgradeMenuAuthoring.AddMissingControlsAndPreview` 的备份目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step8\prefab-backup\`。预览工具创建临时内存 catalog 示例分支，不写正式资源；方向/禁用详情预览写入 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step8\`。
- `RunTrapUpgradeRulesTests.ps1 -IncludeStep8` 最终 **209/209 PASS，0 FAIL，0 SKIP**：菜单 29、规则 49、支付 34、耐久 19、战斗接入 13、延迟伤害 21、Betty7 13、导弹 13、燃烧 6、经济 10、Canvas 2。XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step8\20261030-005143-601\editmode-results.xml`。临时源码及 `.meta` 已清理。
- `TrapUpgradeCatalogAuthoring.ValidateAll` 与图形模式 `TrapUpgradeMenuAuthoring.AddMissingControlsAndPreview` 均通过，使用项目记录 Unity `6000.6.7f1`，无 C# 编译错误或方法异常。未做真实 PlayMode 人工键鼠操作或完整 Player 构建；方向页/禁用详情 PNG 已用 `view_image` 检查可见性。

## 陷阱升级系统 · 第 9 步（2026-10-30）

- `TrapHealthBarUI.GetLevelLabel(TrapInstance)` 读取实例已提交的 `UpgradeState`：1～3 级显示“等级 N”，普通四级显示“等级 4 · 普通”，分支从当前 wallet 的升级 service 按 TrapId/BranchId 查配置名称，缺失配置时回退到 BranchId。HUD 不创建升级 service，也不持有第二份等级状态；升级、新实例和换局沿用实例同步机制。
- IMGUI 面板默认 `(280, 82)`，等级使用独立蓝色样式行，长分支名称换行并按内容增高；名称和血量各用独立区域防止覆盖。`CanDrawPanel` 在绘制时检查 `TrapSelectionMenu.CursorOwned`，菜单开启与关闭当帧立即隐藏整块面板，解决原先只停止选靶却仍延迟显示的问题。原射线、遮挡、无 Collider 回退、移开延迟和世界锚点共用原实现。
- 持久用例：`Tests~/Editor/TrapUpgradeHealthBarTests.cs`（23 例）；原 `Assets/Editor/TrapHealthBarUITests.cs` 已迁至 `Tests~/Editor/TrapHealthBarUITests.cs`（4 例）。统一入口 `Assets/Editor/Tests/RunTrapUpgradeRulesTests.ps1 -IncludeStep9`，包含前序 209 例并在 finally 清理临时源码和 `.meta`。最终 **236/236 PASS，0 FAIL，0 SKIP**，覆盖七类正式定义的等级/普通方向/内存测试分支名称、新实例与换局刷新、真实物理遮挡和 Collider 命中、无 Collider 选靶、移开延迟、菜单开启/关闭当帧/重新瞄准。
- 报告：`C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapUpgradeSystem/step9/20261030-113351-058/editmode-results.xml`。未执行主场景人工键鼠验收或完整 Player 构建；本步不制作分支技能，不推进第 10 步资产兼容与端到端验收。
- 图形编辑器进入空白预览场景的 PlayMode，复用实际 `EnsureStyles` / `DrawPanel` 生成七类 × 五种状态的 IMGUI 检查图（含低血量），已用 `view_image` 检查中文与布局：`C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapUpgradeSystem/step9/healthbar-levels.png`（2560×1440）。临时脚本和编辑器恢复场景留档在同目录，项目内临时脚本及 `.meta` 已清理；内存示例分支不写正式 catalog。批处理模式截屏未生成，最终通过图形编辑器捕获；这不是主场景人工输入验收。
- 清理全部暂存测试/预览源码后，正常 Unity 编译及 `TrapUpgradeCatalogAuthoring.ValidateAll` 通过：`TRAP_UPGRADE_CATALOG_PASS: 10 definitions, 8 TrapIds, one catalog`，无 C# 编译错误或方法异常。日志：同目录 `normal-compile.log`。测试自动产生的 TMP 字体缓存变化已恢复，未修改正式字体、场景或预制体。

## 陷阱升级系统 · 第 10 步（2026-10-30）

- `TrapUpgradeCatalogAuthoring` 继续以 `Assets/Resources/TrapUpgradeCatalog.asset` 为唯一正式配置入口；默认创建只补缺失资产，不覆盖已有 catalog。`ValidateAll` 同时扫描 `Assets/Resources` 与 `Assets/TrapDefinitions`，拒绝重复 TrapId 的冲突基础价格，并新增七类正式 TrapId 定义与七条默认升级配置的完整性检查。
- `TrapUpgradeRuntime` 新增 `AfterSceneLoad` 自动初始化，优先复用当前钱包绑定的服务；缺少 catalog 时 `TrapUpgradeService` 继续使用普通等级成长，方向列表保持为空，分支不会被隐式启用。
- 既有生成链的兼容修复：`Betty7TrapAuthoring` 只在新建定义时写入首发价格；`ThroatLampAuthoring` 重建时保留既有 `TrapInstance.maxHealth` 与原有战斗调参；`RepairStationAuthoring` 重建时保留既有基础血量、维修量及四臂时序参数，同时重新绑定模型引用和四臂 rig。未修改地图、MapForge 协议或陷阱模型。
- 新增持久用例 `Tests~/Editor/TrapUpgradeStep10Tests.cs`，并扩展 `RunTrapUpgradeRulesTests.ps1 -IncludeStep10`。Step10 全量 EditMode **241/241 PASS，0 FAIL，0 SKIP**；新增兼容/缺省初始化用例 5 例。报告：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step10\20261030-131522-401\editmode-results.xml`。测试临时源码及 `.meta` 已清理，持久测试留在 `Tests~`。
- 清理测试源码后，正式 Unity `6000.6.7f1` 编译及 `TrapUpgradeCatalogAuthoring.ValidateAll` 通过；日志：`C:\Users\ASUS\AppData\Local\Temp\alpha-striker-unity\20261030-131716-trapupgradecatalogauthoring-validateall.log`。`Betty7TrapAuthoring.ProbePrefab`、`ThroatLampAuthoring.ProbePrefabBatch`、`RepairStationAuthoring.ValidateBatch` 均通过；对应生成链重跑成功，运行产物备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step10\prefab-backup\`，随后恢复无关的材质/动画/预制体噪声。
- 未执行主场景真实 PlayMode 人工键鼠升级、攻击/维修过程验收或完整 Player 构建；这些项目不能由本次 EditMode 与编辑器探针结果替代。

## XM777 自动炮击陷阱接入（2026-10-30）

- 2026-12-19 调整爆心最大伤害：XM777 一级为 40，普通升级沿用原倍率；RG777 四级分支固定为 100。RG777 升级目录的伤害倍率同步为 2.5，图鉴显示最大伤害 100 点。
- 2026-12-19 调整水平射程：XM777 为 2.5–25 m，四级分支 RG777 为 0–30 m，边界均包含。目标和预测落点都用当前型号的射程检查，炮管俯仰沿各型号射程线性映射。RG777 图鉴与分支生成说明使用新射程。
- 爆炸距离衰减以爆心至敌人瞄准点的三维距离计算。XM777 在 1.5 m 内全伤，至 4 m 线性降到 35%。RG777 在 0.75 m 内全伤，至 2.5 m 线性降到 10%。超出各自半径不结算伤害。`PendingImpact` 在开火时记录中心伤害与分支，升级不改变在途弹的伤害曲线。
- 放置预览画面错乱修复（2026-10-30）：原 XM777 FBX 导入了 Blender 的 `PreviewCamera` 和三盏制作灯光，并被生成器保存在正式预制体中；瞄准地面网格使预览激活时，额外相机参与渲染，玩家与无人机模式共用此触发路径。`XM777.fbx.meta` 与 `XM777TrapAuthoring.CreateAssets` 现均关闭相机/灯光导入，已重新生成正式预制体；`TrapPlacementController.RebuildPreview` 也禁用预览所有子层级（含 inactive）的 Camera、AudioListener 和 Light，保护旧资源的预览。正式放置通过无相机/灯光的预制体避免同样问题。
- 本次 `XM777TrapTests` EditMode **15/15 PASS**：新增 active/inactive 制作相机用例，覆盖玩家/无人机视角相机引用下反复显隐，确认相机引用/位置/朝向不变；生成资产检查覆盖正式预制体、其实例及导入设置。报告与修改前备份：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\camera-fix\`。新增只读批处理探针 `XM777TrapAuthoring.ValidatePresentationBatch`，可检查相机/灯光/音频监听器未回流。测试不替代主场景人工 PlayMode 操作。
- 清理临时测试源码及 `.meta` 后，正常 Unity 编译完成，无 C# 编译错误，`normal-validation.log` 确认 `XM777_PRESENTATION_PASS`；正式预制体 Camera 从 1 降至 0、Light 从 3 降至 0，73 个 MeshRenderer 保留。日志在探针完成与退出阶段出现 Unity Licensing Client 的 `IServiceProvider` 已释放异常，随后仍记录成功退出；不应据 runner 的摘要宣称整份日志无异常。未执行主场景人工键鼠验收或完整 Player 构建。

- Visual repair on 2026-10-30: trap placement previews now disable the XM777 firing component, matching the other active trap preview behavior. `FitToFootprint` now preserves imported root scale while applying the 4 m footprint. The menu icon renderer now uses the normalized `Assets/Prefabs/XM777.prefab`; `TrapSelectionMenuAuthoring.RegenerateXM777IconBatch` refreshes only this icon. The updated EditMode suite passes 13/13, and the test source was removed from `Assets/Editor` before normal Unity validation.

- 运行时入口为 `Assets/Scripts/TowerDefense/Traps/XM777Trap.cs`：XM777 地面目标水平射程为 5～95 m，RG777 为 5～200 m，均包含端点。使用 `MissileAimSolver` / `MissileVelocityTracker` 预测炮弹拦截点；基础弹速 500 m/s、RG777 为 1000 m/s，基础每 3 秒发射、RG777 每 2 秒发射。炮弹以定时命中记录表示，不创建 projectile GameObject。仰角按各自射程线性映射至 0～45° / 0～30°；索敌与预测落点使用四路宽松视线检测。爆炸半径 4 m，基础爆炸伤害 45，并通过 `TrapInstance.GetEffectiveDamage` 接入升级倍率；爆炸范围伤害忽略墙体遮挡，类别由陷阱溅射配置筛选。
- 作者工具 `Assets/Editor/Traps/XM777TrapAuthoring.cs` 从最终模型 `Assets/Models/XM777/XM777.fbx` 生成 `Assets/Prefabs/XM777.prefab` 与 `Assets/Resources/XM777.asset`（TrapId `xm777`、地面安装、40 金币），并将炮塔 yaw 枢轴、炮口和模型层级接线固定下来。`nextShotTime` 为可序列化运行态字段，陷阱重新启用时清空旧待爆炸记录与冷却状态。
- `TrapUpgradeCatalogAuthoring` 与 `TrapSelectionMenuAuthoring` 已纳入 `xm777`；正式目录 `Assets/Resources/TrapUpgradeCatalog.asset` 有对应默认条目，菜单图标生成器从 XM777 FBX 生成 `Assets/Models/TrapMenu/Icons/xm777.png`，两份既有定义目录仍由统一校验扫描。
- 持久测试 `Tests~/Editor/XM777TrapTests.cs` 共 12 例，入口 `Assets/Editor/Tests/RunXM777TrapTests.ps1`；2026-10-30 使用项目记录 Unity `6000.6.7f1` **12/12 PASS**。随后 `TrapUpgradeCatalogAuthoring.ValidateAll` 与 `TrapSelectionMenuAuthoring.Validate` 均通过。测试源码未留在 `Assets/Editor`，未做主场景真实 PlayMode 炮击过程或完整 Player 构建。
- XM777 当前回归夹具通过 `EnemyInstance.Initialize` 建立存活态；`XM777Trap.velocityTracker` 在启用前初始化。专项包装 runner 只调用共享 runner，由共享 runner 独占测试源码暂存和清理。
- 2026-12-03 项目 Unity `6000.6.11f1` 执行 `RunXM777TrapTests.ps1`，**64/64 PASS**；XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\tests\20261203-222533-749\editmode-results.xml`。测试运行后 `Assets/Editor/XM777TrapTests.cs` 与 `.meta` 均已清理。
- XM777 制作中间态（Blender、FBX 备份、预览图和设计说明）完整保存在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\`；仓库只保留最终模型与 Unity 资产。

### XM777 转向修复（2026-10-30，滚转 → 水平旋转）

- 症状：游戏中炮塔「左右滚转」而不是水平转向。根因在模型导入轴系：`Assets/Models/XM777/XM777.fbx` 保留了 Blender 的坐标帧，预制体里的 `XM777_Base_Root` 局部旋转是 **X = -90°**，所以它的 `up` 是世界**水平**轴；`XM777Trap.AimYawAt` / `IsYawAligned` 原先都用 `yawPivot.parent.up` 当偏航轴，于是绕水平轴旋转 = 滚转。
- 修复：`XM777Trap` 新增 `yawAxisWorld`，由 `ResolveYawAxis()` 在捕获静止姿态时算出（取炮塔根节点 `transform.up`；与世界上方向夹角超过约 25° 时回退 `Vector3.up`）。两处偏航计算共用该字段，**不要**再回到 `yawPivot.parent.up`。
- 第二层坑（同一次修复）：`restYawRotation` 是四元数字段，默认值是 `(0,0,0,0)` 而不是单位四元数，原先只在 `Awake` 里赋值。编辑器工具/测试直接驱动组件（`Awake` 未运行）时 `restYawRotation * restBarrelForwardLocal` 归零，`AimYawAt` 会静默提前返回、炮塔完全不转。现改为 `EnsureRestPose()` 惰性捕获一次，`Awake` / `Tick` / `AimAt` 三个入口都调用；新增状态字段 `restCaptured`。
- 新增只读/工具接口：`XM777Trap.AimAt(Vector3, float)`（与游戏内同一套偏航数学，供工具和测试驱动）、`YawAxisWorld`、`BarrelDirectionWorld`、`BarrelElevationDegrees`。
- 回归用例 2 例，均在 `Tests~/Editor/XM777TrapTests.cs`：`TraversesHorizontallyWhenTheImportedRigParentIsAxisRotated` 复刻 `Base_Root` X=-90 的轴系，断言偏航轴竖直、转向时仰角不变、被施加的旋转轴必须竖直；`GeneratedPrefabTurnsAroundWorldUp` 用真实 `Assets/Prefabs/XM777.prefab` 走 `AimAt`，断言施加旋转轴竖直。**回退验证**：把两处轴临时改回 `yawPivot.parent.up` 后该用例失败（仰角从 45° 掉到约 0°），确认用例能抓住旧 bug。最终 EditMode **17/17 PASS**（Unity `6000.6.7f1`），XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\yaw-fix\before\20261030-183623-864\editmode-results.xml`（回退态 1 失败）与 `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\tests\20261030-184002-057\editmode-results.xml`（修复态全通过）。
- 看图入口：`Assets/Editor/Traps/XM777TrapPreview.cs`，菜单 `Tools/塔防/预览 XM777 转向`，批处理 `XM777TrapPreview.RenderRotationPreview`（需 `-WithGraphics`）。按 0/45/90/180/270° 驱动真实预制体渲染并写 `report.txt`；实测 achieved 与请求差约 2°（枪口偏离旋转轴的视差，属既有瞄准实现，本次未改），仰角恒为 45.00°，PNG 在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\yaw-fix\preview\`。
- 本次未做主线场景人工 PlayMode 炮击验收，也未做完整 Player 构建；炮击命中/伤害逻辑未改动。

### XM777 距离俯仰与宽松索敌（2026-10-30）

- 当前目标和预测落点的射程均以陷阱根节点为基座、按世界水平投影计算；仰角为 `Clamp01((distance - 10) / 90) * 45`，10/55/100 米分别为 0/22.5/45°。水平转向仍跟踪预测拦截点，俯仰使用当前敌人位置的水平距离；无目标时保持最后姿态。
- `XM777Trap` 新增序列化 `pitchPivot`、`pitchSpeedDegrees`（默认 240°/秒），生成器接线至已有 `XM777_Pitch_Root`；旧实例按节点名补齐。捕获原始局部姿态、原始仰角及父坐标系里的俯仰轴，相对模型原有 45° 姿态施加角差；yaw 继续使用先前修复的竖直轴。`AimAt(Vector3, float)` 驱动双轴，新增只读 `PitchPivot` 与统一映射 `ElevationForDistance(float)`。双轴均进入 3° 容差才开火，飞行时间仍为实际炮口到落点的三维距离 / 500，不新增重力弹道。
- 索敌和预测落点共用 `HasClearTargetPath`：中心、中心上方 1.5 米、水平左右各 0.75 米四条射线，任一路畅通即可；左右按基座到检测点的水平方向确定。每条射线沿用最近非自身碰撞体判定、忽略 Trigger、允许无 Collider 敌人；完整覆盖四路的高墙仍阻挡。爆炸伤害规则不变。
- 正式预制体已由生成器重建；原预制体、`.meta` 与定义备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\distance-elevation\backup\`。`XM777TrapAuthoring.ValidatePresentationBatch` 同时校验 yaw → pitch → muzzle 引用及无制作相机/灯光；预览工具默认输出至同目录 `preview\`，渲染三种距离 × 五种水平朝向，并断言实际仰角和水平对准误差；旧章节中的“仰角恒为 45°”仅描述历史状态。
- `RunXM777TrapTests.ps1` 最终 **38/38 PASS，0 FAIL，0 SKIP**（项目记录 Unity `6000.6.7f1`）；包括射程边界、高差、线性映射、真实预制体与导入轴、近远切换、双轴开火门槛、上方/侧方绕障、完整遮挡、预测落点规则与当前距离仰角、提前量越界、忽略自身/Trigger、敌人 Collider、最近目标及原有伤害/冷却回归。最终 XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\distance-elevation\tests-final\20261030-190317-457\editmode-results.xml`；测试源码保留在 `Tests~/Editor/XM777TrapTests.cs`，临时源码和 `.meta` 已清理。
- 图形批处理正常编译、预制体引用/表现校验及 **15/15 姿态预览通过**：`normal-validation-preview.log` 与 `preview\report.txt` 在上述目录；0/22.5/45° 三张代表图已用 `view_image` 检查。最终测试清理后再次执行正常编译与引用校验通过（`normal-validation-final.log`，`XM777_PRESENTATION_PASS`，无 C# 编译错误或方法异常）。未做主场景人工 PlayMode 炮击验收或完整 Player 构建。

- 射速调整（2026-10-30）：`XM777Trap.FireInterval` 由 `6f` 改为 `3f`，仍是唯一冷却来源（`FireAt` 里 `nextShotTime = clock + FireInterval`），预制体不序列化该值，无需重建 `Assets/Prefabs/XM777.prefab`。持久用例 `FiresEveryThreeSecondsAndDoesNotCreateProjectileObjects` 同步改为 3 秒节奏并断言 `XM777Trap.FireInterval == 3f`；`RunXM777TrapTests.ps1` **38/38 PASS**，XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\tests\20261030-190959-384\editmode-results.xml`，临时测试源码与 `.meta` 已清理。未做主场景人工 PlayMode 炮击验收。
- 稳定索敌（2026-10-30）：`XM777Trap.Tick` 在当前目标存活有效时保留锁定，不再每帧因更近怪物、暂时超出射程或视线遮挡而切换；仅目标死亡/失效或 `FireAt` 完成本次发射后重新选择，目标改变时重置速度估计。新增 `KeepsLivingTargetWhileCloserEnemyArrivesBeforeShot`，并更新越界用例以验证存活目标仍锁定；`RunXM777TrapTests.ps1` 使用 Unity `6000.6.7f1` **43/43 PASS**，XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\tests\20261030-222532-647\editmode-results.xml`。测试运行器已清除临时 `Assets/Editor/XM777TrapTests.cs` 与 `.meta`；未做主场景人工 PlayMode 炮击验收。
- 实际开火俯仰射界（2026-10-30）：`XM777Trap` 新增硬边界 `MinimumFiringElevationDegrees = -15` / `MaximumFiringElevationDegrees = +75`，开火前按基座到预测落点的真实仰角调用 `IsWithinFiringElevation`；边界含 0.001° 浮点容差。模型炮管的距离映射仍保持 0°～45°，因此只改变“能否开火”，不改变模型俯仰姿态。`XM777TrapTests` 新增射界边界与越界开火门控用例，`RunXM777TrapTests.ps1` **52/52 PASS**；XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\tests\20261030-232726-509\editmode-results.xml`。未做主场景人工 PlayMode 炮击验收。
- 射界再次调整（2026-10-30）：按最新要求将 XM777 实际开火俯仰射界改为 **-30°～+45°**；模型炮管原有距离映射仍保持 0°～45°不变。边界与越界门控用例同步更新，预期重新运行 XM777 测试。

重建日期：2026-10-16（系统重装后）。本文件保存可随工程保留的项目知识；以当前代码与配置为准，历史路径须重新核实。

## 测试天花板恢复入口（2026-10-30）

- 主地图测试板使用 `CeilingTrapGridAuthoring.AddTestPanelToMainScene` 就地恢复；避免为恢复单个测试板执行全量地图导入，以保留手工墙面网格和空中出怪口。恢复后检查实体可见性、支撑 Collider 和天花板安装网格，并保存主场景。
- 2026-10-30 已恢复缺失的 `ceiling_test_panel_20261025`，尺寸 4×4 米、底面高度 4 米、`CeilingTrapGrid_bottom` 为 4×4 格。新增菜单 `Tools/塔防/恢复主地图测试天花板`，重复恢复会启用实体、Renderer、Collider 和网格，并清除编辑器隐藏状态；复用已加载主场景，避免重新打开场景丢失内存修改。正式 Unity 编译及恢复探针通过（16/16 格有支撑），场景 diff 仅新增 294 行，原 26 个名称包含 Wall 的对象数量不变、场景 `.meta` 未变；未执行 PlayMode 放置验收。恢复前场景备份及 `restore.log` 位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CeilingTrapSystem\restore-20261030\`。

## 项目定位与可信来源

- 工程：Unity 第一人称射击 + 塔防；配套 MapForge 浏览器地图编辑器。
- 工程根目录：`C:\Unity Project\ProjectAlphaOperationStriker`。
- 运行时代码：`Assets/Scripts/FPS`、`Assets/Scripts/TowerDefense`、`Assets/Scripts/MapForge*.cs`；编辑器工具与验证：`Assets/Editor`。
- 主场景：`Assets/Scenes/THREE_ROUTE_MERGE_MAP.unity`，已在 `ProjectSettings/EditorBuildSettings.asset` 中确认。
- Unity 版本唯一依据：`ProjectSettings/ProjectVersion.txt`。运行前动态匹配安装目录，不把历史版本号固定到脚本或文档。
- 2026-10-24 核对时项目记录的 Unity 编辑器版本为 `6000.6.7f1`，仅作历史快照；当前文档基准见本文件顶部的「Unity 编辑器文档版本」，实际运行仍以 `ProjectSettings/ProjectVersion.txt` 为准。
- 本次确认包依赖：URP、新 Input System、Unity Test Framework；具体版本始终读 `Packages/manifest.json`。`activeInputHandler: 1`。
- 可信顺序：当前源码/配置 > 本文件的源码核对记录 > 技能中的历史环境描述。

## 系统重装后的环境快照（2026-10-16）

| 项目 | 已核实状态 | 对后续工作的影响 |
| --- | --- | --- |
| Unity | `C:\Program Files\Unity <项目记录版本>\Editor\Unity.exe` 对应文件存在；本次未发现正在运行的 Unity 进程 | 每次使用前重新匹配版本与进程 |
| Git | PATH 不可用；`C:\Program Files\Git\cmd\git.exe`、`bin\git.exe` 不存在 | 未取得 git status/diff；不能宣称工作区干净，也未执行提交 |
| .NET | `C:\Program Files\dotnet\dotnet.exe` 可定位 | SDK 可用性与编译尚未验证 |
| Node / Blender | PATH 不可用 | 不能据此认定机器所有位置都未安装 |
| Python | 仅定位到 `C:\Users\ASUS\AppData\Local\Microsoft\WindowsApps\python.exe` | 可能是应用执行别名，未验证真实解释器 |
| MapForge | 用户于 2026-10-16 确认原地图编辑器已迁移至 `C:\MapForge`（C 盘根目录）；2026-10-18 统一工程命名 | 启动与维护使用 `C:\MapForge\MapForge.csproj`；2026-10-18 确认 `.validation-build\UnityCompile.csproj` 不存在 |
| 第三方资源 | `Assets/KINEMATION`、`Assets/TextMesh Pro` 目录存在 | 只确认存在，未核验完整性或编译 |
| 陷阱中间素材（2026-10-27 更正） | 当前目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹`；`C:\Users\Origami` 是旧用户目录，已停用，不再使用 | 后续陷阱制作的中间产物统一放入 ASUS 当前桌面素材目录 |

此表是一次性观察，不是安装/迁移清单。环境变化后更新，不为了解决玩法任务顺带安装或升级工具。

## 后续编辑约束

- 遵守根目录 `AGENTS.md`：先说明目标文件，最多 5 次只读命令后落笔；优先最小改动。
- 只探索 `Assets/Scripts`、`Assets/Editor`、`Assets/Models`、`ProjectSettings`、`Packages`；技能按其指定路径读取。
- 不读取或遍历 Library、Logs、Temp、obj、Blender 源文件及根目录日志；大型 Unity YAML 只定位并读取局部。
- 输入使用新 Input System；生成资产优先修改 Authoring/Importer。
- 中间素材遵守用户指定的桌面素材目录；系统重装后的旧账户路径不能当作已验证环境。

## 玩家与输入

- 武器快捷分类（2026-10-23）：`PlayerWeaponCategory` / `PlayerWeaponCategories` 将现有 `WeaponClass.Pistol`（含左轮）映射为副武器（2）、`Launcher` 映射为发射器（3），其余包括 Unknown 均为主武器（1）。优先读武器子层级的 `WeaponDamageProfile`，无档案时按现有名字映射解析；运行时实例名去掉 `(Clone)`。当前 20 把武器为 14 主武器、4 副武器、2 发射器。
- `FirstPersonPlayerBootstrap.EnsureBridgeComponents` 安装 `PlayerWeaponCategorySwitcher`：支持主键盘/小键盘 1/2/3；重复按同类键循环该类所有武器，跨类返回记住上次武器。临时覆盖运行时 `ChangeWeapon` 的键盘绑定（移除旧 F），停用组件时恢复；保留滚轮。菜单、暂停、死亡、观察和玩家输入停用时阻止切枪。投影枪放置模式按任意 1/2/3 均退出并恢复普通武器 Renderer。
- KINEMATION 没有公开按索引装备接口，桥接反射集中在 switcher：`_weapons` / `_activeWeaponIndex` / `EquipWeapon(bool,bool)`。用与包内 `OnMouseWheel` 相同的立即装备路径（旧武器停用、设置索引、新武器启用、`EquipWeapon(false,true)`），同时取消待处理的 `EquipWeapon_Incremental` / `SetWeaponVisible`，避免延迟回调抢回武器。不编辑被忽略的第三方包或手工改 prefab。
- 数字键通过独立 `InputActionMap` 的 Button `performed` 事件接入，组件启停时同步启停，销毁时释放。回归入口：`Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1 -Fixtures PlayerWeaponCategoryTests,WeaponDamageProfileTests -OutputDirectory C:/Users/ASUS/Desktop/WeaponCategories`。真实 Unity 6000.6.6f1 验收 **24/24 通过、0 失败、0 跳过、无 C# 编译错误**：分类测试 14 项（含真实主场景进入 Play Mode 的集成测试），原武器伤害测试 10 项。覆盖主键盘 1/2/3、20 把武器的 14/4/2 分类与完整类内循环、跨类记忆、小键盘 2 退出投影枪、旧 F 不再切枪、主菜单/陷阱菜单阻止切枪、组件停用恢复原 F 绑定。结果：`C:/Users/ASUS/Desktop/WeaponCategories/20261023-231621-073/editmode-results.xml`。
- 无图形输入验收注意（2026-10-23）：测试临时设置 `editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView`、`backgroundBehavior = IgnoreFocus` 和 `Application.runInBackground = true`，结束时恢复；否则虚拟键盘事件可能只进入编辑器状态，不能触发游戏 Action。测试注入时临时用 `ProcessEventsManually` + `InputSystem.Update()`，立即恢复更新模式，不保存项目输入配置。进入 Play Mode 的 `UnityTest` 不要在迭代器里用捕获局部变量的调试 lambda：域重载后闭包可能失效，赋值时抛空引用；采用静态回调。主键盘数字键绑定路径为 `<Keyboard>/1` / `2` / `3`，通过实际控件匹配和按键事件验证。

- 菜单中文字体修复（2026-10-23）：`GameStartMenuView` 统一加载 `Resources/UI/Fonts/MenuChinese SDF`，初始化时也替换旧预制体中所有文本（含未激活的设置页）。源字体为随包携带的 Noto Sans CJK SC，路径 `Assets/Resources/UI/Fonts/NotoSansCJKsc-Regular.otf`，同目录保留 OFL 许可；不依赖目标机器的系统字体。`GameStartMenuAuthoring.GenerateAndValidate` 生成动态 TMP 字体、预填菜单及“继续游戏”字符、保存材质与图集子资源并重建菜单预制体；`Validate` 检查全部标签和字符覆盖，结果写到当前用户桌面 `GameStartMenu/font-validation.txt`。本次仅修字体，不改变战斗 HUD 显隐。
- 字体验收：Unity 编译、生成及 14 个标签（加“继续游戏”动态文字）的字符覆盖检查通过；主菜单与设置页渲染预览分别在 `C:\Users\ASUS\Desktop\GameStartMenu\font-main-menu.png`、`font-settings.png`，已确认中文字形正常。生成日志 `font-generation.log` 包含成功退出标记且无 C# 编译错误或异常；主场景、ProjectSettings、构建场景设置、包清单的前后 SHA256 均一致。备份在同目录 `font-fix-backup`，预览工具不保存或修改游戏场景。

- `FPS/FirstPersonPlayerBootstrap.cs` 在场景加载后复用现有 KINEMATION `FPSPlayer` 或旧 `FirstPersonController`；都没有才加载 `Resources/FPSPlayer`。负责补生命、观察、攀爬、移动、射击与 UI 桥接，并停用作为出生参考的场景摄像机。
- `FPS/FirstPersonController.cs` **同一文件有多个实现**，包括 `FirstPersonController`、`FPSPackagePlayerMotion`、`FPSHitscanShooter`；改移动/鼠标/射击前查所有相关类。KINEMATION 集成是明确依赖，不能把它当成纯旧控制器工程。
- 光标所有权既受 `TrapSelectionMenu.CursorOwned`，也受 `GameStartMenu.CursorOwned` / `BlocksPlayerCursor` 控制。两份 `UpdateCursor` 都必须尊重菜单，其他恢复光标的路径也要一致。
- `GameStartMenu`（`Assets/Scripts/FPS/UI/GameStartMenu.cs`）负责开始/暂停状态、输入禁用、Esc、光标和设置值；界面由 `GameStartMenuView` 构建。运行时优先加载 `Assets/Resources/UI/GameStartMenu.prefab`，预制体壳缺少已序列化布局时会自行构建 Canvas，并从 `Assets/Resources/UI/MainMenuBackground.png` 读取背景。正式视觉源图为 `Assets/UI/MainMenuBackground.png`；现有项目编译正常时，可运行 `Tools/行动打击/生成战术主菜单`（`GameStartMenuAuthoring.Generate`）将完整 Canvas 烘焙到同一 Prefab 路径，`验证战术主菜单` 用于资源接线检查。
- `PlayerHealth` 提供生命事件；`PlayerLifeStateController` 负责死亡后暂停控制、隐藏模型、进入 `PlayerObserverMode` 并延时复活；默认复活延迟 3 秒，优先指定/场景命名出生点，否则回到初始位置。它使用真实时间等待，不等同于塔防失败。
- `PlayerHealth` 从死亡恢复满血时，在发出 `Revived` 前开启 3 秒游戏时间的无敌保护。保护期间 `TakeDamage` 跳过扣血和受伤事件，游戏暂停时计时冻结。首次出生和存活时重置生命值不会新开保护。
- `PlayerSprintAimBridge` 桥接冲刺与瞄准；`Ladder.cs` 同时定义梯子与攀爬行为；`WeaponDamageProfile` / `WeaponDamageAuthoring` 管武器伤害配置。
- 梯子地面修复（2026-10-27）：`GameplayLadder.fbx` 导入后长轴沿世界 -Z（包围盒中心约 Z=-1.63），不能直接把 FBX 根节点当作竖直梯子。`GenerateLadderPrefab.Generate` 用独立玩法根节点和 Visual 包装层，将模型长轴转向 +Y，再按真实 Renderer 包围盒归一到 Y=0..3.2；触发区和 Ladder 高度使用同一范围。`PlaceGameplayLadders.Place` 先重建该预制体，再按既有 8 个对称点和朝向缩放到 Y=0..2，已更新主场景。`PlaceGameplayLadders.ValidateAndPreview` 检查长轴竖直、模型/触发区/攀爬上下界、脚下实际地面，并渲染预览；批处理修复入口 `RepairAndPreviewBatch` 需带 `-WithGraphics`。Unity 编译及 8/8 数值探针通过，目视确认竖直贴地；未做人工 Play Mode 攀爬。预览、报告、日志和修改前场景/预制体备份位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\GameplayLadder\ground-fix-20261027\`。
- 十字路口梯子（2026-10-30）：`IntersectionLadderAuthoring.Place` 在主场景中央路口的南北平台各放左右对称的两架 WallLadder，点位为 x=±6、z≈-20/-12，脚底道路高度 0.1、平台高度 2。入口以碰撞体探测平台及高度，保存前校验梯顶和下梯方向，独立分组 `IntersectionWallLadders_Symmetric`，可重复执行；场景备份和总览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\WallLadder\intersection-20261030-221208\`。Unity 批处理通过；未做人工 Play Mode 攀爬验收。

- 贴墙垂直梯子 WallLadder（2026-10-27 新增）：这是与 `GameplayLadder`（斜靠/独立式、占 1.35×0.5 m 触发区）**不同的模型**，两者都能用；主场景已按用户要求改用本模型（见下方「主场景梯子替换为贴墙梯子」）。
  - 模型 `Assets/Models/WallLadder/WallLadder.fbx`（Blender 源与全部中间态在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\WallLadder\`），单网格 1248 顶点 / 2368 三角面 / 3 材质槽。
  - **轴与原点约定**：长轴竖直，脚底在本地 Y=0，安装面（背面）在本地 Z=0，梯身朝 **+Z** 伸出，前进方向 +Z 背离墙面。因此摆放时根节点的 +Z 必须是“玩家所站的一侧”，墙体在 -Z 后方；相机/预览若放到 -Z 会被墙挡住。
  - 尺寸：可攀爬高度 3.20 m、导轨外缘 0.60 m、**含两侧墙面法兰总宽 0.66 m**、进深仅 **0.07 m**（10 mm 安装板 + 60 mm 导轨），这就是“贴合墙壁”的量化判据；`WallLadderAuthoring.MaxDepth = 0.12` 是上限。
  - 细节：10 根横档（间距 0.30 m，从 0.25 m 起）、3 组墙面安装板 + 12 颗螺栓、顶部深色端帽。材质 `WL_SafetyYellow` / `WL_SteelDark` / `WL_ZincBolt`。
  - 生成器 `Assets/Editor/Level/WallLadderAuthoring.cs`：`CreateAssetsBatch`（生成 `Assets/Models/WallLadder/Materials/M_WL_*.mat` 三个 URP/Lit 材质 + `Assets/Prefabs/WallLadder.prefab`）、`ValidateBatch`（16 项数值探针）、`RenderPreviewBatch`（需 `-WithGraphics`，4 张 PNG）。菜单在 `Tools/塔防/贴墙梯子/`。
  - 预制体结构：`WallLadder`（`Ladder` + `BoxCollider` 触发区）→ `Visual`（按包围盒归零到 Y=0 / Z=0 / X 居中）→ FBX 实例。触发区 0.80 × 3.20 × 0.60，比模型宽，因为模型只有 7 cm 厚。
  - **`Ladder.cs` 新增 `topDismountDirection`（本地向量，零值 = 沿用 `transform.forward`）**：贴墙梯子设为 `(0,0,-1)`，顶部自动下梯时把玩家推向墙内上层平台，而不是推离墙面掉下去。默认零值让 `GameplayLadder` 等既有梯子行为完全不变；`Ladder.DismountDirection` 是唯一读取点，`LadderClimbing` 的自动下梯用它。
  - 校验结论：Blender 复导入 15/15（高度/宽度/进深/贴地/贴墙共面/竖直/居中/材质/三角面预算），Unity 预制体 16/16（含长轴、脚底、安装面 Z=0、进深上限、下梯方向、触发区、唯一碰撞体、全 URP 材质）。**未做人工 Play Mode 攀爬验收**。
  - 两个踩过的坑：① 横档端面与导轨内侧面**完全共面**会产生 z-fighting 虚线，横档要嵌入导轨 5 mm；端帽也要略大于导轨并吞掉其顶面。② Cycles 预览里导轨的“台阶状条纹”是金属高光 + 降噪的噪点，不是几何问题（`diagnose.py` 证明 928 面、0 退化面、0 重复顶点，导轨正面是单个平面四边形）；降金属度后完全干净。

- 主场景梯子替换为贴墙梯子（2026-10-27）：主场景里原有的 8 根 `GameplayLadder_*` 已全部换成贴墙梯子 `WallLadder_*`，分组从 `GameplayLadders_Symmetric` 改为 `WallLadders_Symmetric`（点位仍是 ±6/±22 的 X、z=±40 与 z=-8 共 8 处，左右对称）。
  - 入口 `Assets/Editor/ReplaceGameplayLaddersWithWallLadder.cs`：菜单 `Tools/Map/用贴墙梯子替换原有梯子`，批处理 `ReplaceGameplayLaddersWithWallLadder.RunBatch`（预览需 `-WithGraphics`）。**不要**再跑 `PlaceGameplayLadders.Place`：它会重新生成旧式 `GameplayLadder`，跑完就变成新旧并存。
  - 摆放规则（唯一一套，别在别处另写）：先从旧梯子脚点沿“朝平台方向”打水平射线取真实墙面；再在墙面**内侧** 0.6 m 处向下取最高水平面得平台顶面（探针方向写反会打到外侧地面，把梯子压成最小 0.9 m，这是本次踩过的坑）；根节点落在墙面上、沿背离墙方向退 5 mm（`WallGap`，防安装板与墙面共面 z-fighting）；旋转 = `LookRotation(-towardsPlatform)`，使本地 +Z 朝玩家、本地 -Z 朝平台内侧（与 `topDismountDirection` 一致）；等比缩放 `(平台顶面 − 地面) / ModelHeight`，顶端与平台顶面齐平，与旧梯子的攀爬上界完全一致，因此玩法可达性不变。
  - 当前实测：8 个点平台顶面都是 2.00 m、地面 -0.02 m，缩放 0.631、梯高 2.02 m、贴墙间隙 5 mm、触发区 0.50×2.02×0.38。校验 82/82 通过（长轴竖直、脚底贴地、顶端对齐平台、贴合墙面、攀爬上界=模型顶端、下梯朝平台内侧、触发区覆盖、唯一碰撞体、旧梯子清空、数量=8）。
  - 可重复运行：场景里没有 `GameplayLadder_*` 时脚本改以现有 `WallLadder_*` 为基准重算（朝平台方向取 `-forward`），所以改参数后直接重跑即可，不必回滚场景；每次运行前把场景副本写到输出目录。
  - 产物：场景备份、`validation.txt`、9 张预览在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\WallLadder\scene-replace-20261027-231250\`（修改前场景与 `GameplayLadder.prefab` 备份在同级 `scene-replace-backup\`）。**未做人工 Play Mode 攀爬验收**（自动下梯能否真站上平台仍待实测）。


## 出怪、战斗与胜负

- Betty7 选靶规则（2026-10-27）：`GroundEnemyCombat.CanTargetTrap` 对 `Betty7JumpMineTrap` 和 `GroundSpikeTrap` 使用同一排除规则；普通怪物默认不追击、不近战攻击这两类可通行陷阱，继续任务路径。保留序列化字段 `allowAttackGroundSpikes`，仅特殊怪物显式开启时允许攻击两者；不改 `TrapInstance.TakeDamage` 的通用受伤能力。回归入口 `Tests~/Editor/Betty7GroundEnemyCombatTests.cs`（真实 Betty7 预制体、路过/站在陷阱上、普通陷阱照常攻击、已有 Betty7 目标即时失效）；Unity EditMode **3/3 通过，无 C# 编译错误**，结果 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Betty7\combat-tests\20261027-210423-405\editmode-results.xml`。临时导入的测试源码及 `.meta` 已清理；未做手动 PlayMode 验收。
- `WaveManager` 管总波数；`EnemySpawnPoint` 管每个入口的波配置、间隔、地面/飞行生成与奖励参数。入口可能多份，不能假设只有一个。
- `EnemySpawnPoint` → `EnemyInstance`（入口/波次/类型/本次击杀奖励）→ `EnemyHealth` 与 `MonsterPathFollower`。到达和死亡各有结算路径，避免重复结算。
- 地面移动复用 `MonsterPathGrid`；`GroundEnemyCombat` 管追击玩家/陷阱及返回任务路径。飞行走 `InitializeFlying`，不做网格寻路或地面投影，不附加 `GroundEnemyCombat`。
- `EnemySpawnPoint.GetDefaultFlyingEnemyPrefab` 加载 `Assets/Resources/HurricaneDroneEnemy.prefab` 作为飞行入口的默认预制体。`FlyingSpawnPointAuthoring` 放置通用入口，使用固定名称 `Enemy Spawn Flying` 判重。
- `EnemyCore` 管核心生命与地面/飞行到达伤害；`GameFlowManager` 判核心死亡失败，所有入口完成且场上没有 `EnemyInstance` 时胜利。失败会停止出怪。

## 经济与购买边界

- `EconomyManager` 是一局共用钱包，带 `RunId`、余额与预约金额。`BeginRun` 是开新局边界，波次变化不能重新发开局钱。默认开局 100 金币是待平衡值。
- 玩家放置必须走 `TrapPurchaseService.TryPurchase`：验证格子 → 预约金额 → 创建陷阱 → 提交扣款；失败释放预约并移除已创建实例。不要绕过服务直接免费调用网格放置接口。
- `TrapPlacementGrid.TryPlaceTrap` 是底层放置接口，编辑器制作等场景可以直接使用。
- 出售走 `TrapSaleService.TrySell`，默认返还比例 50%，支持养成覆盖；直接 `RemoveTrap` 不退款。返还按成本向下取整，避免买卖增币。
- `EnemyInstance` 在有效死亡路径发击杀奖励；`WaveRewardService` 观察各入口波次变化/完成并发波次奖励与提前呼叫奖励。修改奖励时一起检查多入口行为与边界，不能仅凭注释认定玩法结算时机。
- `EconomyHUD`、`EconomyUIState` 提供显示状态；不另建第二份余额。

## 放置网格与几何不变量

- `TrapPlacementController` 负责选槽、瞄准、多网格选择、预览与购买/拆除；`TrapPlacementPreview` 负责表现。场景可能有多种高度的网格，不能假定全图单网格。
- `TrapDefinition` 是陷阱配置资产：价格、预制体、占格、固定世界尺寸、`WalkableFloorTrap`、`MountType`、实体安装包围盒。实际平衡数值以序列化资产为准，不把源码默认值当成所有现有资产的数值。
- `TrapMountType` 同时供定义和网格使用，`Ground` 与 `Wall` 必须匹配；墙面与 `WalkableFloorTrap` 同时开启无效。
- `TrapPlacementGrid.CanPlaceTrap` 是编辑器、运行时、批量放置共用判定：安装类别、占格、跨网格重叠、地刺平地支撑、墙体支撑、实体冲突、怪物通行净空。`TrapPlacementGeometry` 提供公共几何，不另写一套判定。
- 地面网格区分 `Ground` / `Road` / `Platform`。道路生成与放置链支持可通行地刺；地刺不能放在高台。旧文档中“道路全部不可放陷阱”的描述不能覆盖当前实现。
- 墙面与地面陷阱按 `TrapDefinition.MountType` 使用相互独立的占用空间：跨类别的邻近、实体包围盒或跨网格 footprint 重叠不会阻止放置；同类别重叠以及墙体支撑、玩家碰撞和怪物通行净空检查保持不变。
- 怪物网格锚在格角，陷阱网格锚在格心，地面锚点相差本地 `(+0.5, 0, +0.5) × cellSize`。复用 `TrapGridAuthoring.GroundAnchor` / `CellCenter` / `DominantSurfaceTop`，并留意 `TrapPlacementGridEditor.MonsterGridToTrapGridOffset` 的对应定义。
- 地面/平台掩码由 `TrapGridAuthoring` 生成；墙面网格由 `WallTrapGridAuthoring` 或 MapForge 的 `unity.wallTrapGrids` 生成。墙面需要绑定支撑 Collider，验证法线、多个支撑探点、实体包围盒和道路净空；攻击/特效范围不计入实体安装体积。
- 主地图墙面网格（2026-10-24）：`WallTrapGridAuthoring.EnsureStarterGridForCurrentMap` 在 `Platform_*` 两侧按 1 m 单元生成/对齐网格，支撑 Collider 绑定平台侧面；墙面开格需通过 `TrapPlacementGrid.HasWallSupport`，无连续支撑的格子保持关闭。主场景当前有 24 个墙面网格、1156 个开放格（关闭了 28 个支撑不足格）。场景实测用“先打开 `THREE_ROUTE_MERGE_MAP`，再调用 `TrapPlacementGridEditor.ValidateTrapGrids`”；不打开地图直接调用只会报告场景没有网格。此次地面格与怪物网格对齐通过，墙面支撑异常 0，4608/4608 个地面格无重复覆盖；原地面/道路掩码另报告 1096/8 个埋入地形格，尚未处理，不能称全地图校验通过。墙格沿墙方向按地面格距/半格格心对齐，法线方向贴合墙面（不能要求其同时落在地面格心上）；最后的专用对齐探针误比较了法线方向，修正后因 30 分钟限制未复跑。原场景副本：`C:\Users\ASUS\Desktop\TrapGridBackups\THREE_ROUTE_MERGE_MAP_before_wall_trap_grids_20261024.unity`；可检查预览：同目录 `THREE_ROUTE_MERGE_MAP_wall_trap_grids_preview.png`（绿=开放，红=关闭；仅预览叠加层，未保存进场景）。
- `MapForgeWallTrapGrid` 保存墙体对象 ID + 网格 ID；`MapForgeSceneOrganization` 和实时同步共同维护，修改格式时一起检查。

## 陷阱与伤害

| 能力 | 运行时入口 | 生成/资产入口与约束 |
| --- | --- | --- |
| 机枪炮塔 | `AutoSentryTurret` + `SentryFireFeedback` / `SentryShellEjector` / `SentryLaserSight` | 子弹伤害分类为 `Bullet`；美术为 `Assets/Resources/SentryMachineGun.prefab`（四脚支架 + 通用机枪 + 激光瞄准 + 开火后坐/枪口焰 + 抛壳），入口与契约见「哨戒机枪模型与开火/抛壳动画」小节 |
| 对空双联导弹 | `MissileLauncherTurret` → `MissileLauncherWeapon` → `MissileProjectile` | `MissileLauncherTurretAuthoring.CreateLauncherPrefabBatch`；预制体配置为 `Assets/Prefabs/DualMissileLauncher.prefab`，定义分别位于 `Assets/Resources` 和 `Assets/TrapDefinitions` |
| 导弹尾焰 | `MissileExhaustFx` | `Assets/Models/DualMissileExhaust/DualMissileExhaust.fbx`；生成器负责安装两组并替换 URP 材质 |
| 地刺 | `GroundSpikeTrap` | `GroundSpikeTrapAuthoring.CreateAssets`；模型 `Assets/Models/GroundSpike/GroundSpike.fbx`，生成 `Assets/Resources/GroundSpike.prefab` / `.asset` |
| 贝蒂7号跳雷（地面陷阱） | `Betty7JumpMineTrap` | `Betty7TrapAuthoring.CreateAssets`；模型 `Assets/Models/Betty7/Betty7.fbx`，预制体 `Assets/Prefabs/Betty7.prefab`（四角 `Mine_01..04` 各自独立装填 + 方向择雷），定义 `Assets/Resources/Betty7.asset` |
| 墙面喷火器 | `FlamethrowerTrap` + `FlamethrowerFeedback` | 模型 `Assets/Models/Flamethrower/Flamethrower.fbx`（Blender 源在桌面「陷阱素材文件夹\Flamethrower」），`FlamethrowerModelAuthoring.CreateModelPrefabBatch` 生成 `Assets/Resources/Flamethrower.prefab`（`Model` 子节点 + `Flame Origin` / `Attack Origin` / 三个 Fx 挂点），定义 `Assets/Resources/Flamethrower.asset`；`CreateGraybox` 已加保护，检测到 `Model` 就拒绝覆盖 |
| 燃烧 | `FireStatusEffect` + `FireStatusEffectVisual` | 状态挂在怪物上，独立于点燃它的陷阱 |
| 瞄准陷阱血条 | `TrapHealthBarUI` | 复用 `TrapInstance.CurrentHealth` / `MaxHealth`，场景加载后自建 HUD |

以上资产位置由源码常量确认，未逐个打开资源检查其当前内容。

- 导弹瞄准与速度估计统一走 `MissileAimSolver` / `MissileVelocityTracker`；默认空中目标判定是 `EnemyInstance.MonsterType`，不是世界高度。默认只对空，yaw 可全圈，pitch 限制 0–75°。拦截点超仰角可退回瞄准本体；本体也超限则不能开火。
- 哨戒机枪竖直射界固定为 **-30°～+60°**（2026-10-24 明确）：`AutoSentryTurret.MinPitchDegrees = -30` / `MaxPitchDegrees = +60`，是硬边界，`ApplyPitchLimits` 只能在硬边界内收窄。瞄准改为按目标真实三维方向求仰角后夹取，`AimPivot` 同时承担 yaw 与 pitch；**目标超出射界时只跟踪、不开火**（`IsWithinFieldOfFire`，容差 0.5°），不要退化成“在限位姿态下照打”。`RequiredElevationDegrees` / `IsWithinFieldOfFire` / `ClampPitchDegrees` 是唯一判据，别在别处另写一套角度公式。出厂预制体 `Assets/Prefabs/AutoSentryTurret.prefab` 已显式写入 `minPitchDegrees: -30` / `maxPitchDegrees: 60`。回归：`SentryMachineGunTests`（18 例，含 5 例射界）与批处理 `SentryMachineGunStage5Validation.Run`（119 条断言）。
- 哨戒机枪的激光线挂在 `Aim Pivot` 下（`SentryLaserSight` 用 `laserEmitter.forward`），因此会跟随新增俯仰一起摆动，这符合弹道，不要为了“看起来水平”再把它拉平。
- 导弹弹道有持续修正预测与冻结拦截点两种模式，伤害归 `Explosive`；命中/溅射自行结算，不应为“没有 Collider”擅自补物理体。
- 地刺状态：`Ready → Extending → Holding → Retracting → Cooldown`；记录上一帧位置以检测快速穿越，每轮攻击去重，伤害归 `Melee`。
- 喷火器状态为 `Ready → Delay → Spraying → Cooldown`。触发和伤害共用向前的盒形体积，世界尺寸不随父级缩放。敌人的实体碰撞体与盒体重叠时命中。仅在没有启用的实体碰撞体时才使用怪物根节点作为判定点。每轮喷射按 `EnemyHealth` 对同一目标直接伤害一次，并施加燃烧。
- 燃烧在怪物上只有一份，重燃刷新时长并保留较高 DPS，不把不同来源的 DPS 简单相加；只积分有效剩余时间，死亡、重置和禁用时清理。
- 伤害抗性已落地（步骤 1–3，见本文下方专节）：`EnemyHealth` 上有七项可序列化抗性百分比、唯一分类结算入口 `TakeDamage(float, DamageType)` 与事件 `TypedDamaged`；玩家枪械/发射器经 `WeaponDamageProfile` 声明类别进入该入口，陷阱与燃烧经 `TrapDamageType` 兼容映射进入，旧 `Physical` 与无类别调用保持原始伤害。**新增伤害来源一律先选 `DamageType` 再调用分类入口，不要绕开它自行扣血。**
- 血条先射线选靶，失败时用 `FindTrapNearRay` 兜底，并尊重遮挡、身后过滤和菜单光标所有权。部分炮塔无 Collider，因此不能删掉近射线兜底。

## MapForge 管线与重装特别事项

- 当前导入器只接受 **v2** 世界格式，要求 `objects` 层级数据；不会自动迁移旧导出。
- `MapForgeWorldImporter` 是 partial 类，主文件与 `.Authored.cs` 必须一起保留；`MapForgeSceneOrganization` 负责 DTO、合法性、层级、组件映射和引用连接。
- 全量导入：`MapForgeWorldImporter.ImportDefault` 读取 `Assets/mapforge-world.json`，按世界名创建并保存场景。`Import` 会新建场景并覆盖同名场景文件，手工改动可能丢失。`ImportFromMenu` 会弹文件面板，不能作为无人值守批处理入口。
- 实时同步：MapForge 端 `C:\MapForge\MapForgeSync.cs`（2026-10-16 用户确认根目录已迁移，文件使用前核实） → 工程根 `MapForgeSync/mail/pending.json` → `Assets/Editor/MapForge/MapForgeLiveSync.cs`。编辑器轮询 2 秒、心跳 15 秒；通过 revision/status/applied 文件回执。协议目录是运行状态，不作为源代码提交。
- `MapForgeLiveSync.ApplyPending` 应用增量；确需整图重建时走 `RebuildInPlace`，保留场景身份，并按生成归属保留手工对象。它与 `Import` 的覆盖语义不同。
- 全量同步 world 暂存配置为 `Assets/MapForgeSync/sync-world.json`。增量按稳定对象 ID 更新；墙网格、路径链接、游戏引用与状态回执也属于同步链。
- `MapForgeObjectProperties` 提供对象元数据；`MapForgePathNode` 有 ID 查找、角色和链接；`MapForgeTrigger` 承载地图触发行为。改 JSON 字段时同步检查导入 DTO 与运行时组件。
- **重装风险：** `AutoImportIfNeeded` 在编辑器加载/域重载后比较 `EditorPrefs` 中的内容指纹。指纹缺失时，即使场景已存在，也会调用覆盖场景的 `Import`。系统重装可能清除该指纹；本次未读取注册表，不能判定它是否确实丢失。首次重新打开 Unity 前先备份主场景和地图 JSON，避免自动导入覆盖人工场景修改。
- 生成对象归属名称也保存在 `EditorPrefs`；没有记录时，原地重建会按当前世界文件推导并保留未识别对象。不要将此兜底误认为 `Import` 也能保留旧场景全部内容。

## 常用交互（按当前输入代码）

- `N`：陷阱菜单；`4/5/6/7`：选陷阱槽并进入放置；`Esc`：退出相应菜单/放置状态。
- 放置时左键购买，支持拖放；右键仅触发投影枪预留事件（2026-10-19，计划步骤 1-2）。放置模式外 `E` 拆除准星所指陷阱；配合 Shift 走出售逻辑。拆除与出售的经济行为不同。
- `G`：跳过波间等待。奖励逻辑涉及 `WaveRewardService`，改按键时检查经济影响。

## 验证与预览入口

| 修改范围 | 优先定位的验证 |
| --- | --- |
| 玩家生命、观察/复活 | `PlayerHealthTests`，并进行实际 PlayMode 交互检查 |
| 冲刺/瞄准与武器伤害 | `PlayerSprintAimBridgeTests`、`WeaponDamageProfileTests` |
| 钱包、购买与 UI | `EconomySystemTests`、`TrapPurchaseTests`、`EconomyUITests`、`EconomyAcceptanceTests` |
| 地面怪与飞行入口 | `GroundEnemyCombatTests`、`FlyingSpawnPointTests` |
| 导弹与尾焰 | `MissileLauncherTurretTests`、`MissileLauncherWeaponTests`、`MissileExhaustFxTests` |
| 哨戒机枪（含 -30°～+60° 竖直射界） | `SentryMachineGunTests`（`Assets/Editor/Tests/RunSentryMachineGunTests.ps1 -ExpectedCases 18`）、批处理 `SentryMachineGunStage5Validation.Run` |
| 陷阱血条 | `TrapHealthBarUITests` |
| 墙面放置 | `WallTrapPlacementTests`、`WallTrapGridValidation.Run` |
| 地刺 | `GroundSpikeTrapValidation.Run`、`GroundSpikeStage5Acceptance.Run` |
| 喷火器 | `FlamethrowerPlacementValidation.Run`、`FlamethrowerGrayboxValidation.Run`（现校验模型预制体结构，不再生成灰盒）、`FlamethrowerTimingValidation.Run` / `RunPlayMode`、`FlamethrowerAttackVolumeValidation.Run`、`FlamethrowerFeedbackValidation.Run` |
| 燃烧与伤害类别 | `FireStatusEffectTests`、`TrapDamageClassificationTests`、`EnemyDamageResistanceDataTests`、`EnemyDamageSettlementTests`、`WeaponDamageCategoryTests`、`WeaponDamageProfileTests` |
| 网格对齐/掩码 | `TrapPlacementGridEditor.ValidateTrapGrids` / `ValidateOverlap`；使用数值校验 |

- NUnit `*Tests` 使用 `#if UNITY_INCLUDE_TESTS`；通过 Unity `-runTests -testPlatform EditMode -testFilter <类名>` 运行，不能把 `-executeMethod` 当作执行 NUnit 的替代。
- `*Validation.Run` / `*Acceptance.Run` 是独立编辑器入口，先看方法副作用再调用；部分会创建资源、切换场景或进入 PlayMode，不能当作纯只读检查。
- 静态编辑器方法优先通过 `.agents/skills/alpha-striker-unity/scripts/run-unity-method.ps1` 调用。读 `references/unity-editor.md` 了解日志判定与单实例限制；测试要检查结果 XML 和实际用例数量，不能只看进程退出码。
- 历史 `dotnet build C:\MapForge\.validation-build\UnityCompile.csproj` 当前路径缺失；即使恢复，其 Include 列表也只覆盖部分地图代码，不能当作全项目编译通过。
- 预览：`GroundSpikeTrapAuthoring.RenderPreview`、`MissileLauncherTurretPreview.RenderPreview`、`MissileExhaustPreview.RenderPreview`、`FlamethrowerPlacementPreview.Render` / `RenderGraybox` / `RenderAttackVolume` / `RenderFeedback`、`FlamethrowerModelAuthoring.RenderModelPreview`（**必须 `-WithGraphics`，且首帧是预热帧**，否则第一张图会偏灰）。执行前检查输出位置；已有实现中部分走临时目录，喷火器走当前账户桌面，与用户指定旧账户素材路径不一定一致。新增产物应服从用户给定位置。
- 图形修改须有备份/回滚点和可查看预览；优先改生成器，再生成定稿资源。不要在本次记忆恢复任务中运行会写场景/资源的验证。

## 后续任务的最短开始方式

1. 读根目录 `AGENTS.md` 与本文件，选对应模块的源码和相关测试；不重复全项目扫描。
2. 先说明具体目标文件，在探索预算内落下最小修改，再完善；多文件功能先写依赖顺序和验收方式。
3. 需要地图/生成资源时，使用 MapForge 当前目录 `C:\MapForge`，并确认场景备份和导入语义；需要 Unity 时动态核实版本、安装与进程。
4. 用与变更对应的检查验证，并区分静态核对、编译、NUnit 和实际运行；有架构或环境变更时更新本文件。

## 本次完成与验证边界

- 已浏览运行时与编辑器代码索引，核对主要模块接口/数据流、包清单、主场景构建入口及本机工具路径；遵守受限目录与 YAML 局部读取规则。
- 本次仅写项目记忆、Unity 元数据和根目录读取入口；没有修改玩法代码、模型、场景、预制体或包配置。
- 未启动 Unity，未执行编译、NUnit、PlayMode 或会生成资源的验证；Git 当前不可用，未取得差异/仓库干净状态。
- 已确认（2026-10-16，用户提供）：MapForge 已迁移至 `C:\MapForge`。2026-10-18 已统一项目说明、技能、工程文件名、启动脚本及同步服务的根目录查找约定。尚未确认：素材源文件是否可恢复、Python/Blender 实际安装位置、Unity 第三方资源完整性、EditorPrefs 是否仍存在。

## MapForge 命名统一（2026-10-18）

- 配套工程文件为 `C:\MapForge\MapForge.csproj`；启动脚本 `Start-MapForge.ps1`、README 和 `MapForgeSync.FindContentRoot` 同步使用此文件名。
- Unity 代码已使用 MapForge 命名，本次只更新工程说明、技能和计划中的引用；没有改动地图格式、同步协议、场景及材质。
- 当前 Git、.NET SDK、Node 可从 PATH 调用；上面的 2026-10-16 环境快照属于历史记录。
- 轻量 Unity 编译工程 `C:\MapForge\.validation-build\UnityCompile.csproj` 当前不存在，不能继续把该命令当作可用的验证入口。
- 本次集中验证一轮：`dotnet build C:\MapForge\MapForge.csproj` 成功（0 警告、0 错误）；临时服务的 `/api/health` 返回 `ready / MapForge`，首页 HTTP 200，启动脚本 PowerShell 语法检查通过；`tests/unity-sync.test.js` 3 个用例通过、0 跳过。临时服务已停止，同步配置恢复原状；未启动 Unity 或执行 Unity 全项目编译。
- 项目源码及文档已无旧名称引用；Unity YAML 中的 `m_LightmapEditorSettings` 属于引擎序列化字段，保留原名。

## Git 环境恢复（2026-10-18）

- Git 已可从 PATH 运行（本次核对为 `2.55.0.windows.5`）；仓库根目录为 `C:\Unity Project\ProjectAlphaOperationStriker`，现有 `main` 分支与提交历史仍在，未删除或重建 `.git`。
- 保留远程 `origin`：`https://github.com/2826255853/ProjectAlphaOperationStriker.git`；禁用交互提示执行 `git ls-remote --exit-code origin refs/heads/main` 成功，远程 `main` 为 `0bf1726a2f5e8c434bc9ba52c2bbd7675dc3551b`，与本地 HEAD 一致。未验证写权限，未推送。
- 恢复开始时存在用户尚未提交的场景、材质、文档及工程版本改动；保留工作区内容，不重置或覆盖。
- `.gitignore` 继续排除 Unity 缓存、第三方素材及 MapForge 通信状态；补充导出对象、崩溃报告和测试结果的根目录忽略规则。Unity 正式资源及 `.meta` 继续跟踪。

- 初检缺少提交身份；依据最近三次提交中一致的作者记录，仅在本仓库恢复 `user.name = OrigamiTobiichi`、`user.email = 2826255853@qq.com`，`git var GIT_AUTHOR_IDENT` 验证成功。未修改全局 Git 身份。
- `git fsck --connectivity-only --no-dangling` 通过；`git check-ignore` 确认 Unity 缓存、通信状态及新增忽略项被排除，脚本、正式 FBX 和 `.meta` 未被误排除；被忽略的缓存和第三方素材未被跟踪。保留现有未提交改动，未自动暂存或创建提交；未运行 Unity。以上 2026-10-16 的 Git 不可用记录仅为历史快照。

## 投影枪计划步骤 1-2（2026-10-19）

- 计划与详细调用契约：`docs/design/TrapPlacementProjectionGunPlan.md` 的步骤 1-2 接入记录。
- `TrapPlacementController.PlacementMode` 是已有实例只读状态，`IsPlacementModeActive` 继续供普通射击桥查询；`PlacementModeChanged` 发布进入/退出。切槽、单次购买成功/失败及结束拖放均保留模式；`Esc` 和组件停用退出并重置拖放。
- 输入接口 `OnProjectionGunPrimaryAction()` 仍走 `PlaceAt → TrapPurchaseService.TryPurchase`；`OnProjectionGunSecondaryAction()` 仅发布 `ProjectionGunSecondaryAction`，没有默认游戏行为。`IsProjectionGunInputActive` 同时检查组件启用、现有放置状态和两个菜单的光标所有权。
- 当前输入轮询仍由 `TrapPlacementController.Update` 持有。步骤 3 接入专用投影枪控制器时需移交调用方，避免重复购买；不要再建一套模式或菜单状态。此轮没有制作模型、Prefab、场景接线或动画。
- 当前快速编译 csproj 仍缺失；按项目记录匹配的 Unity 编译无错误，`TrapPlacementProjectionGunContractValidation.Run` 的 26 条契约断言通过。该工具仅在批处理编辑器创建临时对象，不保存场景/资产；检查模式生命周期、购买/拖放扣款、菜单拦截与右键无默认行为。
- 校验前后场景、材质、地图及受保护配置的 SHA256 一致。最终日志：`C:\Users\ASUS\AppData\Local\Temp\alpha-striker-unity\projection-gun-20261019-165819\unity-contract-final.log`；本轮未运行 NUnit 或 PlayMode。鼠标帧模拟已撤去，真实鼠标和第一人称显示验收留给后续步骤。
- 指定旧账户素材目录的创建操作被 Windows 拒绝；本轮无美术中间产物，代码校验日志/备份使用技能规定的系统临时目录。未改变陷阱美术素材的默认存放约定。

## 投影枪计划步骤 3（2026-10-19）

- 新增 `Assets/Scripts/TowerDefense/Traps/TrapPlacementProjectionGunController.cs`。它接管放置模式下的槽位、Esc、左右键和拖放按住/释放轮询，仍通过 `TrapPlacementController` 的既有入口完成预览、购买和右键预留事件；没有新增放置模式或菜单状态。
- `TrapPlacementProjectionGunController` 监听 `PlacementModeChanged`，通过 Inspector 的 `projectionGunPrefab` 和可选 `projectionGunAnchor` 显示/隐藏投影枪实例。未配置 Prefab 时只输出一次明确警告，不创建替代物，也不替换普通武器；步骤3允许先使用空物体或占位 Prefab。
- `FPSHitscanShooter` 在放置模式的 Update 入口和 `FireHitscan` 伤害边界都检查 `TrapPlacementController.IsPlacementModeActive`，避免同一帧普通枪械命中结算；退出放置模式后沿用原武器桥接逻辑。
- 本轮未改场景接线或制作模型。`git diff --check` 仅报告现有场景 YAML 的空字段行尾空白；Unity 批处理契约验证因编辑器进程已运行而跳过，不能据此宣称编译或 PlayMode 已通过。

## 投影枪模型资源交付（2026-10-20）

- 本次只制作模型资源，为已有阶段三控制器准备美术资产；不修改控制器、输入、主场景或 MapForge，不生成 Prefab、手部、骨骼、Animator 或 IK。模型制作对应原计划步骤 4，不代表步骤 5-8 或阶段三运行接线完成。
- 用户本次明确采用当前账户素材目录：`C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/`，替代本任务旧文档中的 Origami 路径；其他历史素材不搬迁。参考图为同级 `投影枪设计图.png`，未改写。
- 已核实 Blender 可执行文件 `C:/Program Files/Blender Foundation/Blender 5.2/blender.exe`，本次报告版本为 5.2.2 LTS；这是环境快照，不是后续版本锁定要求。使用 Blender 后台建模和 Cycles 预览，没有使用图片生成替代三维模型。
- 素材目录包含 `build_projection_gun.py`、可编辑 `TrapPlacementProjectionGun.blend`、初版源和预览、定稿 FBX、六张最终预览、`material_parameters.json`、`first_person_checks.json`、`validation_report.json`、`validation.log` 与 `HANDOFF.md`。重复生成前备份已有源/FBX 到 `backups/<时间戳>/`；中间文件均不进仓库。
- 项目定稿：`Assets/Models/TrapPlacementProjectionGun/TrapPlacementProjectionGun.fbx` 及新建目录/FBX 元数据。FBX 共 14,724 三角面、7,506 个复导入顶点、13 个网格、7 种材质；长 0.318850 m、宽 0.093914 m、高 0.206950 m。装饰件导出时按材质合并，源文件仍保留独立对象和可编辑倒角。
- 根 `TrapPlacementProjectionGun`，模型目标局部坐标枪口 +Z / 向上 +Y、单位米；`Muzzle` 目标局部位置 (0, 0.040, 0.210)，`GripAnchor` 为 (0, -0.035, -0.042)。`ProjectionWindow` 为独立网格，其对象原点不是镜片中心；发射点使用 `Muzzle`。
- 材质槽：`PG_WhiteShell`、`PG_BlueArmor`、`PG_DarkStructure`、`PG_GripRubber`、`PG_ProjectionLens`、`PG_CyanEmission`、`PG_DisplayGlass`。全部不透明、无外部贴图依赖；显示符号为几何，未制作纹理 UV 图集。Unity URP 材质和发光需后续按 HANDOFF 参数重建，不宣称 FBX 能保留 Blender 全部着色表现。
- 校验入口：使用核实的 Blender 调用 `--background --factory-startup --python-exit-code 1 --python <素材目录>/validate_projection_gun.py`。从空场景复导入 FBX，13 项断言通过：面数预算、几何/法线/退化面/闭合边检查、材质、尺度、根与挂点、枪口目标轴向、仅网格和空节点，以及两档 FOV 中央视野与近裁剪检查。详见报告；复制到项目之前核对通过报告与 FBX SHA256 一致。
- 预览为侧/正/俯/三分之四视角，以及 16:9 垂直 FOV 60°/75° 无手部第一人称；已目视检查。相同挂载下模型位于右下方、中央区域无遮挡，最近几何深度 0.310 m。60° 下握把底端出画为构图裁切，不是近裁剪切穿。
- 验证边界：没有启动 Unity、未做 Unity 导入/编译/PlayMode/实际游戏验收。FBX 元数据参照现有模型导入结构，关闭动画/灯光/相机/BlendShape、保留层级且不加 Collider；此配置未由 Unity 实测。Blender 复导入根存在约 +90° X 的轴转换，接入时需核对 Unity 实际根朝向，不应重复旋转子网格。

## 投影枪尾部屏幕补充版（2026-10-20）

- 用户提供补充设计图，要求原模型基础上仅增加尾端屏幕与边框，并先备份、不可直接覆盖原模型。本次按此约束在独立副本制作；项目原始 `Assets/Models/TrapPlacementProjectionGun/TrapPlacementProjectionGun.fbx` 未改写。
- 制作前备份原始 Blender 源、原始项目 FBX、建模/校验脚本、参数、预览与交接资料至 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/backups/20261020-192315/`。原始项目 FBX 与备份 SHA-256 相同。
- 可编辑补充版：`C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/TrapPlacementProjectionGun_screen_update.blend`。一次性建模脚本：同目录 `add_rear_display.py`。桌面输出独立 FBX 为 `TrapPlacementProjectionGun_ScreenUpdated.fbx`；项目另存为 `Assets/Models/TrapPlacementProjectionGun/TrapPlacementProjectionGun_ScreenUpdated.fbx`，配独立 `.meta` GUID，不复用原 FBX GUID。
- 新增 5 个独立对象：蓝色外护框、深色内嵌边框、青色发光导光圈、暗色屏幕玻璃、可编辑几何像素图形。屏幕朝模型尾部（设计轴 -S），显示四格状态符号、正向 READY 与分段状态条；模型单位、原根、握持和枪口位置保持不变。
- Blender/Cycles 预览：同目录 `preview_rear_screen_detail.png`（后视细节）和 `preview_rear_screen_three_quarter.png`（整体斜后视）。已目视确认屏幕朝向、文字方向和整体外形；未启动 Unity，Unity 导入与游戏内材质/发光仍需后续实际验收。恢复方式是删除新增 `TrapPlacementProjectionGun_ScreenUpdated.fbx` 及其 `.meta`，不触碰原 FBX；源文件可从上述备份恢复。

- 补充验证：Blender 空场景重新导入新增 FBX 成功，83 个网格、9,242 个顶点、5 个尾屏网格、8 个材质（含独立 PG_RearDisplayCyan），边界尺寸 0.093914 × 0.324500 × 0.206950 m。报告存于桌面素材目录 screen_updated_fbx_validation.json。原项目 FBX 与备份 SHA-256 相同；新旧 Unity .meta GUID 不同。未运行 Unity 导入/游戏验收。

## 四轴无人机模型（2026-10-20）
- 编译隔离（2026-10-23）：无人机功能暂不参与默认编译。`DroneCameraController.cs`、`QuadcopterFlightController.cs`、`QuadcopterDroneAuthoring.cs` 使用 `#if ENABLE_DRONE_CODE`；测试还要求 `UNITY_INCLUDE_TESTS`。需要恢复无人机功能时，在 Unity Player Settings / Scripting Define Symbols 显式加入 `ENABLE_DRONE_CODE`，然后再处理测试程序集配置。
- 接入步骤 1 完成（2026-10-24）：`ProjectSettings/ProjectSettings.asset` 的 `scriptingDefineSymbols` 已写入 `Standalone: ENABLE_DRONE_CODE`（编辑器脚本沿用活动构建目标组，没有独立 Editor 键）。真实 Unity 6000.6.7f1 批处理编译零 `error CS`、无异常；`QuadcopterDroneAuthoring.ProbePrefab` 27 项 PASS、`ProbeModel` 26 项 PASS（旋翼枢轴/自转轴/桨盘/URP 材质全部通过）。探针显示云台节点实际名为 `Camera_Lens`（局部 z=0.178），接入计划里“模型用 Camera_Gimbal”的说法需按实际层级复核。报告与备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\QuadcopterDrone\probe-20261024.txt`。下一步按计划步骤 2 处理云台查找与光标副作用。
- 接入步骤 2 完成（2026-10-24）：`DroneCameraController` 优先查找 `Camera_Gimbal`，并兼容现有预制体实际使用的 `Camera_Lens`；两者都缺失时输出错误。`SetActive(bool)` 只切换组件启用状态，生命周期不再更改全局光标。通过 `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1 -Fixtures DroneCameraControllerTests`（临时定义 `UNITY_INCLUDE_TESTS`，默认 Editor 程序集可发现，无需新增 asmdef）运行 EditMode 夹具 9/9；结果：`C:\Users\ASUS\Desktop\陷阱素材文件夹\QuadcopterDrone\step2-unity\20261024-234437-423\editmode-results.xml`。

- 本次只交付美术资产与导入工具，不含飞行、输入、AI 或场景接线；不修改场景、MapForge、陷阱逻辑与玩家代码。
- 素材目录沿用当前账户：`C:/Users/ASUS/Desktop/陷阱素材文件夹/QuadcopterDrone/`（生成/校验脚本、.blend、8 张预览、`validation_report.json`、`model_stats.json`、`HANDOFF.md`、`backups/`）。定稿 FBX 进 `Assets/Models/QuadcopterDrone/`，URP 材质进其 `Materials/` 子目录，预制体 `Assets/Prefabs/QuadcopterDrone.prefab`。
- Unity 侧工具 `Assets/Editor/Enemies/QuadcopterDroneAuthoring.cs`：`ProbeModel` / `ProbePrefab`（写 `%TEMP%/alpha-striker-unity/quadcopter-drone/probe-*.json`）、`CreateDronePrefabMenu`（生成 URP 材质 + 预制体）。菜单在 `Tools/塔防/`。
- 规格：24,392 三角面、128 网格、14 空节点、6 材质；包围盒 0.6264 × 0.1923 × 0.6264 m；Unity 局部空间 +Y 向上、+Z 机头、+X 右；滑橇底面 Y = -0.078。
- 层级契约：`Drone_Root → Body / Arm_FL|FR|RL|RR → Rotor_FL|FR|RL|RR`，另有 `Camera_Gimbal`(0, 0.010, 0.178)、`Payload_Mount`(0, -0.070, -0.020)、`LandingGear_L|R`(∓0.072, -0.060, 0)。旋翼枢轴局部位置 (±0.200, 0.030, ±0.200)，**自转轴 = 枢轴局部 +Y**（`Rotate(Vector3.up, degPerSec*dt, Space.Self)`），实测自转 30° 桨盘漂移 0.3 mm；桨叶半径 0.095、保护环内径 0.108。
- 三条踩过的坑，改模型时别回退：① `export_scene.fbx` 的 `bake_space_transform` 必须为 **False**（为 True 时嵌套空节点逐层叠加坐标系转换，枢轴轴向与桨叶全部错乱）；② 导出前必须把网格顶点烘焙进父级空间（`build_quadcopter_drone.py` 的 flattening 段），FBX 无 parent-inverse 概念；③ Blender 空节点帧会带上 Z-up→Y-up 转换，故旋翼枢轴加 `ROTOR_PIVOT_FIX = +90° X` 补偿后在 Unity 才轴对齐；`.fbx.meta` 的 `bakeAxisConversion` 保持 0（设 1 会把整机转 180°、机头变成 -Z）。
- 材质：FBX 自带内置 Standard（URP 下品红）。`CreateDronePrefabMenu` 生成 `Assets/Models/QuadcopterDrone/Materials/M_DR_*.mat`（URP/Lit）并覆盖 6 个槽位后存预制体；改配色改该脚本 `Palette` 再重跑，不要手改 FBX 材质。`addColliders` 保持 0，碰撞体应在组件层加。
- 验证：Blender 复导入 39/39（`result: PASS`）、Unity 模型探针 PASS、Unity 预制体探针 PASS（6 材质均为 `Universal Render Pipeline/Lit`）；工程内 FBX 与校验件 SHA256 一致。**未做** Unity 实机飞行验收、PlayMode 测试、贴图/UV 图集与 LOD。

- 后续游戏接入路线见 `docs/systems/DroneControlIntegrationGuide.md`。当前仍是隔离的控制原型，尚未接入玩家控制或场景流程；步骤 2 已使 `DroneCameraController` 优先查找 `Camera_Gimbal` 并兼容预制体中的 `Camera_Lens`，同时取消自身的光标控制。`DroneCameraControllerTests` 现在可通过现有 EditMode runner 发现并已 9/9 通过。


## 投影枪阶段三续作（2026-10-20，进行中）

- 执行顺序：核对计划阶段三与现有控制器 → 补齐控制器接线和武器显示恢复 → 扩展契约验证并运行 Unity 编译/验证 → 更新原计划和本记忆中的验收结果。
- 复用 TrapPlacementController 的模式、购买和菜单状态；正式模型接入优先通过可重复生成的 Authoring 工具完成。场景或预制体写入前备份，视觉改动提供预览，保留现有无人机和模型未提交文件。

## 投影枪阶段四确认完成（2026-10-20）

- 原计划 `docs/design/TrapPlacementProjectionGunPlan.md` 步骤四已补齐模型验收与结果；阶段三运行验收及步骤五至八未在本轮执行。基础版与独立尾屏补充版均保留，后续 Prefab 优先用 `Assets/Models/TrapPlacementProjectionGun/TrapPlacementProjectionGun_ScreenUpdated.fbx`。
- 新增 `Assets/Editor/Tests/TrapPlacementProjectionGunModelValidation.cs` 与 `.meta`；菜单 `Tools/塔防/投影枪/检查阶段四模型并生成预览`，批处理 `TrapPlacementProjectionGunModelValidation.Run`（需要图形，技能脚本加 `-WithGraphics`）。只创建隔离预览场景、临时 URP/Lit 材质和校验报告，不保存场景/Prefab/材质资产。
- 以项目记录匹配的 Unity 实测（本次 `6000.6.6f1`）：226 项检查通过（基础版 43、尾屏版 183），编译无错误、无校验异常；六张 Unity 预览已目视确认。含导入、尺寸、网格/法线/非退化三角面、材质槽、枪口/握持挂点、尾屏结构、两档 FOV 的中心视野与近裁剪检查。
- Unity 根为零位置/零旋转/单位缩放，枪口 +Z、向上 +Y；不需要按 Blender 复导入根旋转额外补 90°。`Muzzle=(0,0.040,0.210)`、`GripAnchor=(0,-0.035,-0.042)`，两版相同。已确认第一人称构图起点 `(0.140,-0.105,0.420)` m、旋转零、16:9 垂直 FOV 60°/75°；尾屏最近几何深度 0.30435 m，预览近裁剪 0.05 m。60° 底端出画是构图裁切。
- 基础版 Unity 统计：13 网格、14,724 三角面、8,146 顶点、7 材质；尾屏版：83 网格、17,852 三角面、14,042 顶点、8 材质。Unity 导入顶点与先前 Blender 回读顶点口径不同，不能混用。尾屏五个独立网格与 `PG_RearDisplayCyan` 保留。
- 产物完整目录 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/stage4-unity/`，含六张 PNG、`validation-report.json`；最终日志在同素材根目录 `stage4-unity-validation-final.log`。预览使用既有材质参数，只在内存替换；同步着色器编译 + 预热渲染避免第一张全灰，结束恢复编辑器原设置。
- 执行前备份 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/backups/stage4-unity-20261020-201222/`。两份 FBX、主场景与地图 JSON 的执行前后 SHA256 均相同；保留已有无人机资源和其他未提交修改。后续阶段五的完成结果见下节。

## 投影枪阶段五完成（2026-10-20）

- 详细验收记录：`docs/design/TrapPlacementProjectionGunPlan.md` 的“步骤 5 实际交付与验收”。新增 `Assets/Editor/Level/TrapPlacementProjectionGunAuthoring.cs` 与 `TrapPlacementProjectionGunPrefabValidation.cs`（含 `.meta`）。
- 生成入口 `TrapPlacementProjectionGunAuthoring.CreateAssetsBatch`（菜单 `Tools/塔防/投影枪/生成阶段五材质和 Prefab`）；生成并验收入口 `TrapPlacementProjectionGunPrefabValidation.Run`（菜单 `Tools/塔防/投影枪/生成并验收阶段五 Prefab`，技能脚本需 `-WithGraphics`）。
- 从独立尾屏版 FBX 生成 `Assets/Resources/TrapPlacementProjectionGun.prefab`，八种正式 URP/Lit 材质保存在 `Assets/Models/TrapPlacementProjectionGun/Materials/PG_*.mat`。材质定义由生成器统一提供，阶段四预览复用；已符合定义的材质不重写，更新时复制材质属性并保留 URP 版本元数据，生成结束同步导入。
- 层级为零变换根 `TrapPlacementProjectionGun` → `FirstPersonMount`（相机相对位置 `(0.140, -0.105, 0.420)` m、零旋转）→ `Model`（嵌套尾屏版 FBX、零位置/旋转、单位缩放）。阶段六把根挂到相机/独立挂点，不要再次加模型偏移。原有 `Muzzle`、`GripAnchor`、`ProjectionWindow` 及五个尾屏网格保留。
- 全层级 Layer 2（内置 Ignore Raycast）；Renderer 关闭投射/接收阴影和运动矢量。只有 Transform、MeshFilter、MeshRenderer，不带物理、攻击脚本或动画/骨骼依赖。Prefab 的 URP 材质正常依赖包内编辑器 `AssetVersion.cs`，不将其误判为运行时武器脚本。
- 生成前校验资源与材质槽，已有目标资产先备份至 `stage5-unity/backups/<时间戳>/`。异常时回滚本阶段目标文件，仅保存拥有的资产，不保存场景；回滚故障注入未单独测试。
- Unity 按项目版本匹配，实际编译与批处理通过；577 项验收检查通过。连续两次生成的材质/Prefab 内容、GUID、全部 GameObject/组件本地 fileID 一致；83 个网格、17,852 个三角面，尺寸与阶段四一致。无 C# 编译错误或方法异常，日志含阶段五 PASS 与成功退出标记。当前快速编译 csproj 不存在，使用真实 Unity 编译结果。
- 三张正式 Prefab 预览已目视确认（60°/75° 第一人称 + 斜后视），输出完整目录 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/stage5-unity/`；报告 `validation-report.json`，成功日志 `stage5-acceptance-final.log`。两版 FBX、主场景/地图及相关元数据、项目/包配置共 13 个受保护文件的前后 SHA256 一致。
- 本阶段未执行运行时接线或 PlayMode。下一步是计划步骤六；阶段三尚未完成的运行验收与步骤七至八保持未验收状态。保留既有无人机资源和其他未提交修改。

## 投影枪步骤六完成（2026-10-21，待验证）

- `TrapPlacementProjectionGunController` 在无 Inspector Prefab 引用时从 `Resources/TrapPlacementProjectionGun` 解析正式资源；有 Prefab 时挂到指定 anchor 或主相机。Prefab 的 FirstPersonMount 已包含相机偏移，不得再叠加偏移。
- 放置模式切入时启用投影枪并暂时关闭当前普通武器 Renderer；退出或控制器停用时恢复 Renderer 原启用状态。普通武器输入屏蔽继续使用 `TrapPlacementController.SetWeaponInputSuppressed`，普通射击伤害边界仍有 `FPSHitscanShooter` 状态检查。
- 本步骤尚未运行自动化或实机验收；模式切换、资源缺失、普通武器恢复及左右键无副作用需步骤七至八验证。

## 投影枪步骤七测试实现（2026-10-21，验证受阻）

- 新增 `Assets/Editor/TrapPlacementProjectionGunStage7Tests.cs`（含 `.meta`），为 EditMode 用例，检查投影枪放置模式启停、缺失 Prefab 一次性警告/无替代物、右键预留事件与菜单门控、hitscan 伤害边界。现有 `TrapPlacementProjectionGunContractValidation` 提供左键购买/费用/拖放及右键无副作用契约覆盖。
- `C:\MapForge\.validation-build\UnityCompile.csproj` 不存在；Unity 批处理在测试运行前因 `FPSPlayer`、`FPSWeapon` 无法解析而全项目编译失败。当时将原因归为 KINEMATION 依赖缺失，未经核实；2026-10-21 续查定位到 `TrapPlacementProjectionGunController.cs` 漏写 `KINEMATION.FPSAnimationPack.Scripts.Player` / `.Weapon` 的 `using`，已补齐。此前阶段七测试和网格回归仍未通过验收，需单独重跑，不能用本次编译修复代替。
- 第一人称实机验收仍属于步骤八，本轮未运行。详细记录见 `docs/design/TrapPlacementProjectionGunPlan.md` 的步骤七实际交付段。

## FPS 类型引用修复（2026-10-21）

- `Assets/Scripts/TowerDefense/Traps/TrapPlacementProjectionGunController.cs` 补齐 Player / Weapon 两个 KINEMATION 命名空间引用；不添加替代类型、不修改第三方包、武器逻辑或资源。
- 使用 `ProjectSettings/ProjectVersion.txt` 对应的本机编辑器进行真实 Unity 批处理：编译无 C# 错误、无异常；`TrapPlacementProjectionGunContractValidation.Run` 返回 `PROJECTION_GUN_STEPS_1_2_PASS: 26 assertions`，日志包含成功退出标记。
- 日志：`C:/Users/ASUS/.codex/visualizations/2026/10/21/01a15cb0-f3df-7341-b260-a44f96111a38/fps-types-fix/unity-compile-contract-20261021-122447.log`。本次未执行阶段七 NUnit、网格回归或步骤八实机验收；不将契约检查等同于这些测试。

## 投影枪步骤七/八续作（2026-10-21）

- 阶段六控制器的 KINEMATION 类型编译问题已由两个 `using` 修复；真实 Unity 编译可通过。项目存在正式 `Resources/TrapPlacementProjectionGun.prefab`，所以将 Inspector 引用置空并不能模拟资源缺失，`Resources.Load` 会按设计加载正式 Prefab。测试通过直接调用一次性警告方法验证缺失分支，不移动或删除正式资源。
- 新增 `Assets/Editor/Tests/TrapPlacementProjectionGunStage78Validation.cs`，批处理 12 条隔离契约断言通过（含放置模式下 `FPSHitscanShooter.FireHitscan` 边界）；阶段 1-2 契约复跑 26 条通过。日志在 `C:/Users/ASUS/.codex/visualizations/2026/10/21/01a15cb5-4be9-73c3-8652-b3d4467bf91f/` 下，文件为 `stage78-validation-final5.log` 与 `projection-gun-contract-final.log`。
- `-runTests -testPlatform EditMode -testFilter TrapPlacementProjectionGunStage7Tests` 返回码 0，但未生成 XML/测试发现记录，不算 NUnit 通过。陷阱网格回归未运行。步骤八真实 Play Mode/第一人称输入、普通武器恢复、伤害隔离和菜单视角冻结验收尚未完成；不得把批处理契约测试记作实机验收。

## 投影枪步骤七自动化完成（2026-10-21）

- 以上“验证受阻/未生成 XML”是历史状态，本节取代阶段七的未验收结论；阶段八仍未完成。
- 新增可重复运行入口 `Assets/Editor/Tests/RunProjectionGunStage7Tests.ps1`：从 `ProjectSettings/ProjectVersion.txt` 精确定位已安装编辑器；已有 Unity 时拒绝启动第二实例。使用 `-runTests -testPlatform EditMode -extraScriptingDefines=UNITY_INCLUDE_TESTS`，**不要添加 `-quit`**，由异步 Test Runner 写完 XML 后退出。临时 define 不写入 PlayerSettings/包配置；未产出 XML、未发现指定 fixture、零用例、失败、跳过或编译错误均不算通过。
- `TrapPlacementProjectionGunStage7Tests` 扩为 13 项：模式进出、惰性创建/复用、停用后的 Renderer 状态快照恢复和重新订阅、正式 Resources Prefab 回退及挂点偏移、缺资源一次性警告、输入动作抑制/恢复、左键付费/拖放/余额不足、右键事件无出售/拆除副作用、两种菜单门控，以及真实物理靶标在放置时免伤、退出后普通 hitscan 恢复伤害。
- 控制器仅将资源解析后的显示逻辑提取为私有 `ShowResolvedProjectionGun(GameObject)`；缺资源测试直接传入 null，覆盖完整回退分支，不搬移/删除正式 Resources 资产，也不声称已模拟 Resources.Load 本身失败。
- 网格回归发现并修复两条过时断言：墙格 `CellToWorld` 是半格内缩的格心而非格角，类别不匹配文本按墙面目标提示。伤害分类测试显式 `ResetHealth()`，避免 EditMode 未分发 Awake 时初始血量为零。未更改网格、购买、伤害玩法实现。
- 真实 Unity 编译和 NUnit XML 确认 **70/70 通过、0 失败、0 跳过**：投影枪 13、购买 34、墙面网格 7、武器伤害档案 10、伤害类别 6。连续两轮全绿；最终结果目录 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/stage7-unity/20261021-130014-416/`，包含 `editmode-results.xml`、`editmode.log`、`summary.json` 及标准输出/错误，最终进程退出码也核实为 0。
- 普通编译（不加测试 define）及 `TrapPlacementProjectionGunContractValidation.Run` 另行通过：日志含 `PROJECTION_GUN_STEPS_1_2_PASS: 26 assertions`、成功退出标记，无 C# 编译错误/方法异常。日志 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TrapPlacementProjectionGun/stage7-unity/20261021-125802-201/placement-contract.log`。没有改场景、模型、Prefab、地图或包配置。
- 运行示例：PowerShell 执行本工程 `Assets/Editor/Tests/RunProjectionGunStage7Tests.ps1`；默认产物写当前账户桌面“陷阱素材文件夹/TrapPlacementProjectionGun/stage7-unity/<时间戳>”。这是永久项目测试工具，不是模型制作一次性脚本。普通武器 Renderer 隐藏的完整第三方玩家链路、真实鼠标/视角冻结与第一人称画面仍属阶段八；本阶段快照恢复和伤害测试不替代实机验收。

## 投影枪步骤八自动化验收续作（2026-10-22，未通过）

- 新增 `Assets/Editor/TrapPlacementProjectionGunStage8Tests.cs` 与 `Assets/Editor/Tests/RunProjectionGunStage8Tests.ps1`。用例从主场景进入 Play Mode，以 Input System 虚拟键鼠事件覆盖实际玩家与控制器链路：投影枪/普通武器 Renderer 显隐、左键放置与普通武器伤害/弹药隔离、右键无经济/拆除副作用、退出后普通射击恢复、菜单光标所有权与视角冻结。测试临时重定向运行时网格/射线和 hitscan LayerMask，不保存场景或 Prefab。
- Unity 6000.6.6f1 多轮运行均未通过，不能记为阶段八验收。最近一次批处理编译失败的原因是 Input System 1.20.0 不支持 `InputSystem.Update(InputUpdateType.Dynamic)`；之后已移除手动 `InputSystem.Update()`，改为在自动输入更新后的 `InputSystem.onAfterUpdate` 临时泵送生产轮询器。因 30 分钟时限未重跑。更早失败显示手动更新未提供所需 `wasPressedThisFrame` 边沿；当前版的事件时序与其余断言均待真实 NUnit/XML 运行确认。
- 运行入口 `Assets/Editor/Tests/RunProjectionGunStage8Tests.ps1` 默认结果目录为桌面“陷阱素材文件夹/TrapPlacementProjectionGun/stage8-unity/<时间戳>”，版本从 `ProjectVersion.txt` 探测并拒绝并发 Unity。当前阶段状态是**测试已编写、尚未通过**；下一轮先运行此入口，确认 XML fixture 零失败/零跳过后再更新项目计划。

## 独立改进路线文档（2026-10-21）

- 后续工作汇总入口为 `docs/PROJECT_IMPROVEMENT_ROADMAP.md`，按“已有明确计划 → 此前已提及但未形成实施方案 → 新增建议”排序；每项记录来源、最小交付与验收边界。
- 当前明确计划优先收尾投影枪步骤八真实第一人称验收；阶段七 70/70 自动化完成的最新记录不回退为待办。养成、抗性、数值平衡等按现有记忆/源码预留区分，不将无人机美术交付等同于玩法完成。
- 本次受只读目录限制，未读取 `docs/` 中已有三份方案正文，也未读取旧聊天；路线文档明示此覆盖范围及后续合并入口，不宣称穷尽所有历史需求。本次仅新增路线文档并追加本入口，未运行 Unity/测试或修改玩法、场景、资源。

## 蒙面士兵（普通小怪）模型与骨骼（2026-10-21）

- 参考图为 `C:\Users\ASUS\Desktop\策划\普通小怪_蒙面士兵_三视图.png`；按 `关卡设计示例（15波）.docx` 定位为「普通小怪 / 小怪」（攻击 5、血量 50、移速中），供第 1–15 波地面出怪复用。
- 定稿资源：`Assets/Models/MaskedSoldier/MaskedSoldier.fbx`（身体 5,231 顶点 / 10,102 三角面；刀 152 顶点 / 288 三角面）、`Assets/Models/MaskedSoldier/Textures/MaskedSoldier_Camo.png`、`Assets/Prefabs/MaskedSoldier.prefab`（根节点 1.8 m CapsuleCollider）。
- 生成/导入入口：`Assets/Editor/Enemies/MaskedSoldierAuthoring.cs`。菜单 `Tools/塔防/蒙面士兵/生成材质与预制体` = `CreateAssetsBatch`（生成 `Assets/Models/MaskedSoldier/Materials/*.mat` 的 URP/Lit 材质并 remap，存预制体）；菜单 `Tools/塔防/蒙面士兵/探针：模型与骨骼导入检查` = `ProbeModel`（只读，报告写到 `%TEMP%\alpha-striker-unity\masked-soldier\probe.json`）；菜单 `Tools/塔防/蒙面士兵/渲染预览图` = `RenderPreview`（需 `-WithGraphics`，输出三张 Unity 实机预览到桌面素材目录）。模型导入配置在 `ConfigureImporter`：Generic、不导入动画、不加 Collider、关网格压缩。
- **FBX 导出缩放**：必须用 Blender `apply_scale_options="FBX_SCALE_ALL"`。用 `FBX_SCALE_NONE` 时 Unity 导入后模型根节点是 100 倍缩放、网格本地 1/100（世界尺寸碰巧对，但脚本/碰撞/根运动易出错）。最终 FBX 已按 `FBX_SCALE_ALL` 重导：Unity 导入缩放 1.0，网格本地包围盒 0.7676 × 0.3780 × 1.8160 m；重导脚本 `reexport_fbx_scale_all.py`。
- 验证：Blender 空场景复导入 FBX 的 41/41 项通过（骨骼层级、刀父级与独立对象、权重归一化/影响数、尺寸、姿态变形、材质）；Unity 6000.6.6f1 批处理成功生成 15 个 URP 材质与预制体，探针确认缩放 1.0、21 骨骼、刀权重违规 0，三张 Unity 实机预览非品红。未做 PlayMode 战斗、动画剪辑或 LOD 验收。
- 骨骼 21 根：`Root / Hips / Spine / Chest / Neck / Head`，每侧 `Shoulder / UpperArm / LowerArm / Hand` + `UpperLeg / LowerLeg / Foot`，另加 `Knife`（父级 `Hand.R`）。骨骼命名使用 Blender 的 `.L` / `.R` 后缀；Unity Humanoid 自动映射不保证，按 Generic 用或手工绑 Avatar。
- **刀与身体分离**：`MaskedSoldier_Knife` 是独立蒙皮网格对象，所有顶点 100% 权重在 `Knife` 骨骼上（校验脚本断言无其他骨骼权重）；隐藏/替换/掉落刀不影响身体。不要把刀合并进 `MaskedSoldier_Body`。
- 蒙皮：躯干/四肢为沿骨链放样的连续网格，按高度/弧长在肩、肘、膝、髋做两骨平滑过渡（每顶点 ≤2 影响）；头盔、护具、手套、靴子、弹袋等硬质装具刚性绑到对应骨骼。站立高 1.816 m，脚底 z≈0.002，Unity 局部空间面向 +Z。
- 中间态与预览：`C:/Users/ASUS/Desktop/陷阱素材文件夹/MaskedSoldier/`，含 `build_masked_soldier.py`、`validate_masked_soldier.py`、`MaskedSoldier.blend`、`previews/`（正/侧/背/三分之四/持刀特写/骨骼姿态/FBX 回读姿态）、`model_stats.json`、`validation_report.json`、`backups/<时间戳>/`。重新生成前脚本会自动备份上一版 `.blend/.fbx`。
- 验证：Blender 空场景复导入 FBX 的 41/41 项通过（骨骼层级、刀父级与独立对象、权重归一化/影响数、尺寸、姿态变形、材质）；Unity 6000.6.6f1 批处理成功生成 15 个 URP 材质与预制体，探针确认缩放 1.0、21 骨骼、刀权重违规 0，三张 Unity 实机预览非品红。未做 PlayMode 战斗、动画剪辑或 LOD 验收。
- 关联修复：`Assets/Editor/TrapPlacementProjectionGunStage8Tests.cs` 补 `using UnityEngine.InputSystem.LowLevel;`（`MouseState` / `KeyboardState` 所在命名空间）；在此之前该文件会阻断全工程编译。

## 普通小怪走路/待机动画（2026-10-21）

- `Assets/Scripts/TowerDefense/Enemies/MonsterWalkAnimator.cs` 是**程序化骨骼动画**：不建 Animator/AnimationClip、不改 FBX 导入设置（`MaskedSoldierAuthoring.ConfigureImporter` 仍 `importAnimation = false`）。它在 `LateUpdate` 读根节点实际水平位移算速度，0=待机呼吸/轻微摇摆、1=走路摆腿摆臂，臂腿反相、小腿只向后弯；`ApplyPose(phase, blend)` 是预览与测试共用的采样入口，`RestoreRestPose()` 精确还原导入姿态，骨骼按名字（忽略大小写与 `.` `_` 空格）查找，缺骨骼只跳过。
- 预制体由 `MaskedSoldierAuthoring.CreateAssetsBatch` 在根节点加 `MonsterWalkAnimator`；**不要手工给预制体加/改这个组件**，重跑生成器即可。
- **一键接入与场景备份**：`Assets/Editor/Enemies/MaskedSoldierSceneWiring.cs`，菜单 `Tools/塔防/蒙面士兵/一键接入地面出怪点（含场景备份）` = `WireMenu`，批处理 `WireGroundSpawnersBatch`。它先把 `Assets/Scenes/THREE_ROUTE_MERGE_MAP.unity`（含 `.meta`）复制到 `C:/Users/ASUS/Desktop/陷阱素材文件夹/MaskedSoldier/scene-backups/<时间戳>/`，再用 `SerializedObject` 把**非飞行** `EnemySpawnPoint` 的 `enemyPrefab` 以及逐波覆盖里的空/`TestMonster` 预制体换成 `Assets/Prefabs/MaskedSoldier.prefab`，报告写到同素材目录 `scene-wiring/wiring-<时间戳>.json`（含改前/改后与跳过的对象）。不碰飞行出怪口、路径网格、核心、经济字段。
- 2026-10-21 已实际执行：场景只有 `Enemy Spawn Left / Center / Right` 三个地面出怪口（无飞行出怪口），3 个根 `enemyPrefab` + 9 条逐波覆盖全部改为蒙面士兵，场景 YAML 中 `TestMonster` 引用 0、蒙面士兵 GUID `7710ab44…` 引用 12。备份 `scene-backups/20261021-160246/` 与 shell 备份 `scene-backups/20261021-160217-shell/` 都在上述素材目录。
- 注意：`enemyPrefab` 是 Unity 侧手工字段，MapForge **全量导入**（`MapForgeWorldImporter.Import`）会按世界文件重写出怪点，可能把该字段重置；「Send to Unity」增量同步只改变动对象，一般不受影响。重装/重建场景后重新跑一次一键接入即可。
- 两个必须保留的细节：① `EnsureInitialized` 对每个 `SkinnedMeshRenderer` 设 `updateWhenOffscreen = true` 和 `forceMatrixRecalculationPerRender = true`，否则 LateUpdate 改骨骼会一帧延迟，编辑期批处理预览更是完全看不到姿态；② `Swing` 在角度为 0 时也必须写回 rest，不能提前 return，否则相位过中立点会残留上一姿态（曾导致“并腿相位仍是迈步”）。
- 预览入口仍是 `MaskedSoldierAuthoring.RenderPreview`（需 `-WithGraphics`），除原有三张静态图外新增 `walk_pose_idle/contact/passing/swing.png`，输出到 `C:/Users/ASUS/Desktop/陷阱素材文件夹/MaskedSoldier/previews/`；预览实例改用 `Object.Instantiate`（`PrefabUtility.InstantiatePrefab` 的实例在批处理下不反映姿态）。
- 验证：EditMode `Assets/Editor/Tests/MonsterWalkAnimatorTests.cs` 6/6 通过（预制体带组件、21 骨骼零缺失、走路摆腿>10°、待机腿不动、恢复精确、不动根节点）；`MaskedSoldierAuthoring.CreateAssetsBatch` 重新生成预制体成功。未做真实 Play Mode 验收，也不包含 LOD、受击/死亡动画。

## 怪物伤害抗性步骤 1：类别与数据契约（2026-10-22）

- 依据 `docs/design/ENEMY_DAMAGE_RESISTANCE_PROPOSAL.md` 第 1 步实施；**只建立数据契约，不改变实际扣血行为**。方案其余步骤（统一结算入口、伤害来源接入、Prefab 配置、回归）尚未实施，提案文档本身未改动。
- 新增 `Assets/Scripts/TowerDefense/Core/DamageType.cs`：七值权威枚举 `Fire=0 / Electric=1 / Frost=2 / Light=3 / RangedPhysical=4 / MeleePhysical=5 / Explosive=6`，数值是序列化契约，只能追加不能重排；`DamageTypeCatalog.All / Count / IsDefined / GetDisplayName` 提供遍历与中文标签。
- `Assets/Scripts/TowerDefense/Core/TrapDamageType.cs` 保留原枚举与全部数值，新增 `TrapDamageTypeCompatibility.TryGetDamageType(this TrapDamageType, out DamageType)`：`Fire→Fire`、`Explosive→Explosive`、`Energy→Electric`、`Bullet→RangedPhysical`、`Melee→MeleePhysical`；**旧 `Physical` 与未知值返回 false（无类别）**，禁止猜测成物理子类。
- `Assets/Scripts/TowerDefense/Enemies/EnemyHealth.cs` 增加七项 `[SerializeField] float xxxResistancePercent`（默认 0、随实例/Prefab 序列化、不依赖共享资产），以及 `GetResistancePercent(DamageType)`、`SetResistancePercent(DamageType, float)`（拒绝 NaN/Infinity 与未定义类别）、`GetDamageMultiplier(DamageType)`（`max(0, 1 - percent/100)`，纯查询）。`ResetHealth` 明确不重置抗性；`TakeDamage(float)` / `TakeDamage(float, TrapDamageType)` 与 `Damaged` / `TrapDamaged` / `Died` 均未改动。
- EditMode 用例 `Assets/Editor/Tests/EnemyDamageResistanceDataTests.cs` 20 项：七类枚举完整唯一且旧枚举数值不变、五项映射、`Physical`/未知无类别、默认全零、七字段序列化存在、实例互不串值、运行时克隆继承且改克隆不影响源、`ResetHealth` 保持配置、非法输入被忽略、倍率公式（含 100%/150% 归零、-100% 双倍）。
- 真实 Unity 6000.6.6f1 批处理 `-runTests -testPlatform EditMode -testFilter "EnemyDamageResistanceDataTests|TrapDamageClassificationTests"`：**26/26 通过、0 失败、0 跳过、0 个 `error CS`**；结果 `C:/Users/ASUS/AppData/Local/Temp/alpha-striker-unity/damage-resistance-step1/20261022-170934/editmode-results.xml`。日志中 `CaptureException` 只是既有 `EnemyHealth.TakeDamage` 的 `Debug.Log` 调用栈，不是异常。未改场景、Prefab、材质或包配置。

## 怪物伤害抗性步骤 2：唯一分类结算入口（2026-10-22）

- 依据 `docs/design/ENEMY_DAMAGE_RESISTANCE_PROPOSAL.md` 第 2 步实施；只改 `Assets/Scripts/TowerDefense/Enemies/EnemyHealth.cs` 与测试，未动伤害来源（步骤 3）、Prefab 或场景。
- 三个公开入口，都收敛到同一个私有 `ApplyDamage(requestedAmount, categorized, damageType, legacyTyped, legacyType)`：
  - `TakeDamage(float)` = 无类别原始伤害，不查抗性表，不发布 `TrapDamaged`/`TypedDamaged`。
  - `TakeDamage(float, DamageType)` = 唯一权威分类入口，按本实例 `max(0, 1 - percent/100)` 结算一次。
  - `TakeDamage(float, TrapDamageType)` = 兼容层，`TryGetDamageType` 成功则按映射类别结算并发布旧 `TrapDamaged`；旧 `Physical`/未知值走无类别原始伤害（仍发布 `TrapDamaged`，保持旧语义）。
- 新增 `TypedDamaged(EnemyHealth, float, DamageType)`：报告**抗性后实际扣血**（且被剩余血量截断），与 `TrapDamaged` 一致，不再把请求伤害当实际伤害。事件顺序保持 `Damaged → TrapDamaged（仅旧入口）→ TypedDamaged → Died`；`Died` 仍只在跨过 0 血时触发一次，`deathRaised` 后所有入口直接返回。
- 新增纯查询 `CalculateDamage(amount, DamageType)`（同公式、不扣血不发事件），供后续预览/UI 复用。
- 边界：最终伤害 `<= 0`（抗性 ≥100%、NaN）时不扣血、不发任何事件、不触发死亡；伤害请求 `<=0`/NaN 与死亡后调用照旧忽略；`Debug.Log` 文案格式不变，只是把数值换成实际扣血。
- EditMode 用例 `Assets/Editor/Tests/EnemyDamageSettlementTests.cs` 35 项：七类零/正/负抗、100%/150% 归零不发事件、请求值 vs 实际值（含被剩余血量截断）、无类别不吃抗性、五种旧映射只结算一次且同时发布两个事件、旧 `Physical` 不吃抗性、死亡只触发一次且死后免疫、`<=0` 忽略、`CalculateDamage` 纯查询、`ResetHealth` 后抗性仍生效。`LogAssert.ignoreFailingMessages` 只用于刻意击杀的用例（EditMode 下 `Destroy` 会报引擎错误）。
- 复跑入口 `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1`（默认 fixture：`EnemyDamageSettlementTests`、`EnemyDamageResistanceDataTests`、`TrapDamageClassificationTests`、`WeaponDamageProfileTests`、`FireStatusEffectTests`；`-Fixtures` 可覆盖）。真实 Unity 6000.6.6f1：**77/77 通过、0 失败、0 跳过、0 个 `error CS`**，各 fixture 35/20/6/10/6；最终结果 `C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyDamageResistance/step2-unity/20261022-172502-024/editmode-results.xml`。
- `FireStatusEffectTests` 此前从未进过 EditMode 回归集，本次才发现整份夹具在 EditMode 下跑不起来，**与抗性改动无关**。三处纯测试侧修正，运行时逻辑未动：① `SetUp` 补 `health.ResetHealth()`——EditMode 不派发 `Awake`，`CurrentHealth` 为 0 会让 `FireStatusEffect.Ignite` 在 `IsDead` 早退处直接返回，`burn` 变 null；② `ReignitionRefreshesDurationWithoutStackingAndKeepsHigherRate` 补 `burn = GetComponent<FireStatusEffect>()`，它原来直接用上一个用例残留的引用（NUnit 复用同一 fixture 实例）而抛 `MissingReferenceException`；③ `DisablingEnemyClearsBurn` 改为反射调用私有 `OnDisable`，因为 EditMode 不派发生命周期消息，而 `SendMessage("OnDisable")` 会触发原生 `ShouldRunBehaviour()` 断言日志。**以后给这类“只有 PlayMode 才有意义”的用例写 EditMode 版时直接沿用这套补偿，不要指望 `Awake`/`OnEnable`/`OnDisable` 在 EditMode 生效。**
- 未做：步骤 3 的武器/陷阱来源接入、Prefab 抗性数值、PlayMode 实机验收；燃烧在真实运行时的表现只到 EditMode 行为断言，未实机核对。

## 怪物伤害抗性步骤 3：接入已有伤害来源（2026-10-22）

- 依据 `docs/design/ENEMY_DAMAGE_RESISTANCE_PROPOSAL.md` 第 3 步实施；只改 `Assets/Scripts/FPS/Weapons/WeaponDamageProfile.cs`、`Assets/Scripts/FPS/Player/FirstPersonController.cs`（`FPSHitscanShooter`）、`Assets/Scripts/TowerDefense/Core/FireStatusEffect.cs`（仅注释）三处运行时文件 + 新增测试，未改场景、Prefab、美术或包配置。
- `WeaponDamageProfile.cs` 新增：`WeaponDamageTypeMode`（`Auto=0` 显式覆盖其余 7 类）、`WeaponDamageTypeMapping.TryGetForClass/TryGetForMode`、`WeaponDamageProfile.TryGetDamageType(out DamageType)` 与 `ConfigureDamageType(mode)`。**家族映射固定**：`Rifle/Pistol/Smg/Shotgun/Sniper/Lmg → RangedPhysical`、`Launcher → Explosive`、`Unknown → 无类别（返回 false）`。`WeaponDamageStats` 结构体与 8 参构造**故意未改**，避免动到既有资产序列化与测试。
- `FPSHitscanShooter` 新增 `ResolveDamageTypeFor(FPSWeapon, bool usePerWeaponDamage, out DamageType)`（档案优先，否则按解析出的家族映射；`usePerWeaponDamage=false` 或武器为空时返回无类别，**不按名字猜类别**）、只读 `CurrentWeaponDamageType`，`FireHitscan` 命中 `EnemyHealth` 时改为按类别走 `TakeDamage(float, DamageType)`，无类别时仍走 `TakeDamage(float)`。`SendMessageUpwards("TakeDamage", …)` 兼容分支保持原样。
- 陷阱与状态来源：`AutoSentryTurret`(`Bullet`)、`GroundSpikeTrap`(`Melee`)、`MissileProjectile`(`Explosive`)、`FlamethrowerTrap`(`Fire`)、`FireStatusEffect`(`Fire`) 全部已走 `TakeDamage(float, TrapDamageType)` → 兼容映射，**本就只结算一次**，故不改调用点，只在 `FireStatusEffect.Tick` 加注释说明“映射 1:1 到 Fire、只结算一次”。
- 差异记录（与提案文本不符处，按提案要求先记录不改行为）：项目当前**没有**玩家近战武器与手雷命中的伤害代码（`Assets/Scripts` 内无 melee/grenade 命中结算），所以“近战=MeleePhysical、手雷/RPG=爆炸”只通过档案声明落地：近战武器在 `WeaponDamageProfile` 上把 `damageTypeMode` 显式设为 `MeleePhysical`；RPG/发射器由 `Launcher → Explosive` 自动成立（玩家发射器走同一 hitscan 桥）。不为此新增近战/爆炸攻击系统。
- 新增 `Assets/Editor/Tests/WeaponDamageCategoryTests.cs` 18 项：六种枪族→远程物理、发射器→爆炸、`Unknown` 无类别、档案 Auto 派生、显式 `MeleePhysical` 覆盖与回退 Auto、无武器时无类别、暴露 `CurrentWeaponDamageType`、枪械只吃远程物理抗性、发射器只吃爆炸抗性、无类别武器保持原始伤害、燃烧按火抗只结算一次（`TrapDamaged` 恰好 1 次）、燃烧不吃爆炸/物理抗性、四种旧陷阱类别各只结算一次。
- `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1` 的默认 fixture 增加 `WeaponDamageCategoryTests`。真实 Unity 6000.6.6f1：**95/95 通过、0 失败、0 跳过、0 个 `error CS`**，各 fixture 35/20/6/10/18/6；结果 `C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyDamageResistance/step2-unity/20261022-173601-983/editmode-results.xml`（目录名沿用 step2-unity）。
- **坑（本机环境）**：本机 `pwsh` 实际是 **Windows PowerShell 5.1**，它按 ANSI(GBK) 解码**无 BOM** 的 `.ps1`。凡是带中文路径字面量的脚本，一旦编辑工具把 BOM 去掉，运行时会静默把路径写成乱码目录（本次就把结果写到 `Desktop\闄烽槺绱犳潗鏂囦欢澶筡EnemyDamageResistance\...`），测试照常全绿但产物落错位置。修法：`[System.IO.File]::WriteAllText($p, $text, (New-Object System.Text.UTF8Encoding($true)))` 补回 BOM，并用 `[System.Management.Automation.Language.Parser]::ParseFile` 检查中文字面量解码是否正确；**改这类脚本后必须复查 BOM**。用 PowerShell 原地改写含中文的脚本也危险：`Get-Content -Raw` + `Set-Content` 在无 BOM 输入下会直接把乱码写回文件。
- 未做：步骤 4 的 Prefab 抗性数值与实例生命周期核对、步骤 5 的运行时实机检查；电/冰冻/光攻击与致盲按提案不属于本步。步骤 3 完成后未重跑整套（复用同一次 95/95 结果），只修了脚本编码与默认路径。


## 普通小怪攻击（挥刀）动画（2026-10-22）

- 攻击动作**没有**新建第二个动画组件，而是并入 `Assets/Scripts/TowerDefense/Enemies/MonsterWalkAnimator.cs` 的同一趟骨骼写入：`ApplyPose` 末尾调用 `ApplyAttackPose` 把挥刀姿态叠加在走路/待机姿态之上。这样同一批骨骼（Spine / Chest / Hips / Head / UpperArm.R / LowerArm.R / Hand.R）只有一个写入者，避免两个组件抢骨骼 + LateUpdate 顺序 + 撤销上一帧 delta 这类问题。以后加动作仍走这个文件。
- 触发链路：`GroundEnemyCombat` 一般在出怪时添加、晚于 `Awake`，所以 `TickAttack` 每帧用 `GetComponent` / `GetComponentInParent` 兜底绑定，并订阅 `Attacked`。三种触发：① `IsAttacking` 上升沿；② 近战期间一段动作播完继续连砍（`loopWhileAttacking`）；③ `Attacked` 真正结算伤害时若已接近收招就重播，保证每一刀都有动作对应。外部可用 `TriggerAttack()` / `CancelAttack()`，`IsSwinging` / `AttackProgress` 只读。
- 时序用比例而不是写死帧：`attackDuration = 0.72s`，`attackWindupFraction = 0.30`（举刀完成）、`attackContactFraction = 0.44`（刀锋接触）、`attackRecoverFraction = 0.70`（收招完成）。`Keyed(t, time, value, ...)` 是唯一的曲线求值入口（分段 smoothstep），调节奏只改这些比例和关键帧，不要在别处再写一套插值。
- 姿态是「右臂举刀 → 斜劈向身体左前方 → 收刀回体侧」：起手绕角色右轴向后上抬（`attackArmSwingDegrees`）+ 向外张开（`attackOutwardDegrees`）+ 收肘（`attackElbowDegrees`）+ 躯干向右拧身蓄力；接触帧前挥、送胯、前倾（`attackLeanDegrees`）、甩腕（`attackWristDegrees`）。**符号约定**：绕角色 `right` 轴正角 = 手臂向后、负角 = 向前；绕 `up` 轴正角 = 向右转（右手持刀起手向右蓄力、下劈向左送力）。左臂与腿完全不参与，单手持刀。
- 挥刀进度 `1.0` 时所有曲线回到 0，即精确回到导入姿态，不会残留上一帧；无挥刀时 `ApplyPose(phase, blend)` 传 `-1` 哨兵，编辑器预览/测试可用 `ApplyPose(phase, blend, progress)` 采样任意关键帧。
- 预览仍是 `MaskedSoldierAuthoring.RenderPreview`（需 `-WithGraphics`），新增 `attack_pose_windup/contact/recover/contact_three_quarter.png`，输出到 `C:/Users/ASUS/Desktop/陷阱素材文件夹/MaskedSoldier/previews/`；正面机位看挥刀平面、斜前方机位确认刀臂不穿进胸腔（已目视确认）。调笔参数后必须重跑预览看图，别只靠数值判断。
- 回归测试：新增 `Assets/Editor/Tests/MonsterAttackPoseTests.cs`（7 项：下劈帧右臂大幅离开静止、举刀与下劈方向相反且夹角 > 60°、左臂与腿不动、进度 1.0 精确回静止、`-1` 不叠加、`TriggerAttack` / `CancelAttack`、`RestoreRestPose` 同时清挥刀）。跑法 `-runTests -testPlatform EditMode -testFilter "MonsterWalkAnimatorTests|MonsterAttackPoseTests"`，2026-10-22 实测 **13/13 通过、0 失败、0 跳过**。
- 未做真实 Play Mode 近战验收（出刀时机与伤害同步只按 `GroundEnemyCombat.Attacked` 逻辑推演）；没有受击/死亡/多段连招动画；所有角度与时序都是待调默认值。预制体未重新生成：`MonsterWalkAnimator` 新增字段在旧预制体上取脚本默认值即可生效。

## 哨戒机枪阶段 3：Unity 导入配置与 URP 材质（2026-10-23）

- 依据桌面设计稿 `C:\Users\ASUS\Desktop\陷阱素材文件夹\哨戒机枪设计.txt` 的 Step 3。唯一生成器是 `Assets/Editor/Traps/SentryMachineGunAuthoring.cs`：**不要手改 FBX 或 `.mat`**，配色只改脚本里的 switch 再重跑。批处理入口 `SentryMachineGunAuthoring.ConfigureImporterBatch`（配置导入 + 生成材质 + 探针），单跑探针 `SentryMachineGunAuthoring.ProbeModelBatch`；菜单 `Tools/塔防/哨戒机枪/配置导入并生成 URP 材质` 与 `Tools/塔防/哨戒机枪/探针模型`。
- 定稿模型：`Assets/Models/SentryMachineGun/SentryMachineGun.fbx`（69 网格 / 4132 三角面 / 75 节点）与 `SentryShellCasing.fbx`（3 网格 / 132 三角面）；Blender 源与预览图在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\`。
- 导入契约：`Generic`、`importAnimation=false`、`addCollider=false`、`meshCompression=Off`、`isReadable=true`、`globalScale=1`、`preserveHierarchy=true`、`weldVertices`/`optimizeMesh*` 全关（保证三角面数与顶点号确定，阶段 6 的预算断言依赖这点）、`materialImportMode=ImportStandard` + `AddRemap` 把 7 个 FBX 槽指向外部 URP 材质；若 remap 未绑定会自动退回 `ImportViaMaterialDescription` 重试一次再报错。
- 材质库 `Assets/Models/SentryMachineGun/Materials/`：`M_Sentry_DarkMetal / M_Sentry_Armor / M_Sentry_Accent / M_Sentry_Rubber / M_Sentry_LaserLens`（红自发光）/ `M_Sentry_Brass` / `M_Sentry_MuzzleFlash`（橙自发光）/ `M_Sentry_LaserBeam`（URP Unlit 加法混合，运行时激光线用）。材质比对走逐属性 `SameMaterial`，重复跑不会脏化 `.mat`（已实测二次运行零改动）。
- 探针 `ProbeModel` 写 `%TEMP%\alpha-striker-unity\sentry-machine-gun\probe-model.json`：19 项全绿——高 0.92 m、水平 1.261 × 1.710 m、脚底 y = 0、无 Collider、无空材质槽、全部 URP 着色器（无 Standard/品红）、8 个材质齐全、4 个 Marker 空节点齐备。
- **坐标轴结论（阶段 4 必须处理）**：Blender 沿 +Y 建枪，Unity 的 Y-up 转换把它变成 **-Z**。实测 `Marker_Pivot` (0, 0.62, 0)、`Marker_Muzzle` (0, 0.76, **-0.92**)、`Marker_Ejection` (**-0.13**, 0.78, 0.02)、`Marker_Laser_Emitter` (0, 0.895, -0.10)。所以阶段 4 要在 `Gun Recoil` 下给烘焙好的美术加 **180° 绕 Y 的 yaw**：之后 Muzzle 落到 +Z、抛壳口落到 **+X**（正是契约要求的右侧），**不需要重做 Blender**。Marker 派生的 Muzzle / Ejection Port / Laser Emitter 空节点必须放进同一个 yaw 容器，否则偏移会反向。
- 阶段 4 已完成（预制体、层级与组件接线），见下方「哨戒机枪阶段 4」小节；阶段 5-7（运行时验收、预览图、EditMode/PlayMode 测试）仍未做。
- 材质目视入口：`SentryMachineGunAuthoring.RenderMaterialPreview`（菜单 `Tools/塔防/哨戒机枪/预览导入材质`，**必须带 `-WithGraphics`**），输出到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\previews\unity-step3\`（三分之四 / 侧 / 正 / 俯四张，已目视确认：深枪灰机匣、橙色支腿、黄铜弹链、顶部红色激光镜）。截图前必须预热两帧，否则**第一张会渲染成平铺橙色**（批处理里 `camera.Render()` 首帧早于 URP 管线就绪），代码里已加两次丢弃式预热；以后写任何 `-WithGraphics` 截图工具都要照抄这个预热，别把首帧当真实结果。

## 哨戒机枪阶段 4：预制体、层级与组件接线（2026-10-23）

- 依据桌面设计稿 `C:\Users\ASUS\Desktop\陷阱素材文件夹\哨戒机枪设计.txt` 的 Step 4。生成器仍只有一个：`Assets/Editor/Traps/SentryMachineGunAuthoring.cs`，新增 `CreateAssetsBatch`（配置导入 → 备份 → 删旧资源 → 生成两个预制体 → 探针）与 `ProbePrefabBatch`；菜单 `Tools/塔防/哨戒机枪/生成阶段 4 预制体` 与 `Tools/塔防/哨戒机枪/探针预制体`。**两个预制体与材质一样由生成器拥有，不要手改。**
- 产物：`Assets/Resources/SentryMachineGun.prefab`（art 根）与 `Assets/Prefabs/SentryShellCasing.prefab`。旧 `Assets/Resources/SentryMachineGun.fbx|.blend`、`Assets/Models/SentryMachineGun.fbx|.blend`、`Assets/Models/create_sentry_machine_gun.py` 已在生成前删除（`deleted=5`，含 `.meta`），因此 `Resources.Load("SentryMachineGun")` 现在唯一命中新 prefab。生成前的原件与旧资源副本在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/SentryMachineGun/stage4-unity/backups/<时间戳>/`。
- 层级契约（代码按名字查找，不能改名）：`SentryMachineGun → Base → Leg_FL|FR|RL|RR`（每条腿 4 个零件：Leg / Foot / Foot_Sole / Brace）+ 底座杂件；`Aim Pivot (0, 0.62, 0) → Gun Recoil → Muzzle / Ejection Port / Laser Emitter / Muzzle Flash / Art`。`Gun Recoil` 静止时零偏移，只给后坐动画用，yaw 只写在 `Aim Pivot` 上。
- **轴向补偿（关键）**：FBX 枪口朝 -Z。`Art` 容器带 180° yaw，枪身网格（`Gun_*` / `Laser_*`）放在 `Art` 下、局部坐标 = 烘焙坐标 − 支点，于是 `Aim Pivot` 静止 yaw=0 时枪口朝 **+Z**。实测 pivot 局部：`Muzzle (0, 0.14, 0.92)`、`Ejection Port (0.13, 0.16, -0.02)`（右侧 +X）、`Laser Emitter (0, 0.275, 0.10)`；这些值与设计稿的目标值（0,0.08,0.95 / 0.13,0.10,0.02）不同，以模型实测为准。Marker 空节点不保留，只用于推导这三个点。
- `Muzzle` / `Ejection Port` / `Laser Emitter` 是无网格空节点；`Muzzle Flash` 是默认关闭的容器（`FX_Muzzle_Flash` + `FX_Muzzle_Flash_Collar`），由 `SentryFireFeedback` 开关。
- 组件接线（预制体根，SerializedObject 写入，重跑生成器会覆盖手工改线）：`SentryFireFeedback`（recoilRoot / muzzle / muzzleFlash）、`SentryShellEjector`（ejectionPort / casingPrefab）、`SentryLaserSight`（laserEmitter / beamMaterial = `M_Sentry_LaserBeam`）。
- 运行时脚本本轮一并落地（属于阶段 5 的代码；行为验收已于同日完成，见下方「哨戒机枪阶段 5」小节）：`Assets/Scripts/TowerDefense/Traps/SentryFireFeedback.cs`（纯函数 `EvaluateRecoil01(progress)`、`Tick(dt)`、`PlayShot`、结束精确回零）、`SentryShellEjector.cs`（32 个对象池、`SamplePosition` / `SampleRotation` 纯函数、`ActiveCasingCount`、弹壳父级挂在 art 根不随 yaw）、`SentryLaserSight.cs`（运行时建 2 点 LineRenderer、Raycast 截断并忽略 Trigger、炮塔未启用时隐藏；**编辑期不建线**，否则生成预制体时会多出 `Laser Beam` 子物体）。`AutoSentryTurret` 只加了 `ShotFired` 事件和 `AimPivot` / `Muzzle` 只读属性，瞄准/伤害/冷却逻辑未动。
- 验证：真实 Unity `6000.6.6f1` 批处理 `SentryMachineGunAuthoring.CreateAssetsBatch`，日志 `SENTRY_MG_STEP4_PREFABS_PASS` + `SENTRY_MG_STEP4_PROBE_PASS | checks=37 failed=0`。探针覆盖：`Resources.Load` 唯一命中、9 个契约节点各 1 个、四腿各 4 零件、包围盒 1.261 × 0.92 × 1.71 m（高 ≤ 1.70、脚底 y = 0）、4132 三角面、无 Collider/Rigidbody/Animator、材质全 URP 且都来自材质库、三处组件接线非空、枪口焰默认隐藏、弹壳预制体只有 Transform/MeshFilter/MeshRenderer。报告：`%TEMP%\alpha-striker-unity\sentry-machine-gun\probe-prefab.json` 与桌面 `stage4-unity/probe-prefab.json`；生成摘要 `stage4-unity/stage4-generation.json`。
- 未做：阶段 6 预览图与 `SentryMachineGunTests`、PlayMode 实机（阶段 5 的运行时行为验收已在同日补齐，见下节）。
- **环境坑（本轮实际踩到，先看这里）**：① 未跟踪文件 `Assets/Editor/DroneCameraControllerTests.cs` 继承 `InputTestFixture`，但工程没把 `com.unity.inputsystem` 列为 testable、默认 `Assembly-CSharp-Editor` 也不是测试程序集，该文件必然 `CS0246` 并阻断所有批处理。本轮验证时临时移出、结束后原样放回；**它仍需要自己的测试 asmdef（注意 asmdef 无法引用默认程序集，测试目标 `DroneCameraController` 在 `Assembly-CSharp` 里，所以更现实的是改写为不使用 `InputTestFixture`）**。② 验证过程中 `Assets/Scripts/FPS/UI/GameStartMenu.cs` 被并发删除（git 状态 `D`），引发 39 处 `CS0103: GameStartMenu`；已 `git checkout --` 恢复。改仓库前先确认没有其他会话在同时改文件。

## 哨戒机枪阶段 5：运行时动画脚本与行为验收（2026-10-23）

- 依据 `C:\Users\ASUS\Desktop\陷阱素材文件夹\哨戒机枪设计.txt` 的 Step 5。阶段 4 已落地的三个脚本本轮**修好了两个真实缺陷**并通过了行为验收，不再只是「代码存在」。
- 修 1（弹壳抛物线，真 bug）：`SentryShellEjector.Step` 原来每帧用「当前位置 + 恒定初速」的闭式公式推进，速度里**从不累加重力**，实测弹壳只会直线上升（t=1.0 s 时 y=2.93 m，纯 v·t），1.6 s 寿命到了也落不了地。改为记录出膛 `SpawnPosition` / `SpawnRotation`，每帧用 `SamplePosition(spawn, velocity, gravity, Age)` 解析积分；修复后顶点 0.25 s / 1.023 m、0.68 s 落地回收，符合手工计算。
- 修 2（可测性/健壮性）：`AutoSentryTurret.Update` 的循环体提取为 `public void Tick(float deltaTime)`（`Update` 仍传 `Time.deltaTime`，行为不变），使「弹链节奏」能在批处理里用固定步长确定性采样；`SentryLaserSight.UpdateBeam` 增加惰性 `GetComponentInParent<AutoSentryTurret>()`，不再依赖 `OnEnable`（编辑期不执行 `OnEnable`，否则线永远不显示）。**瞄准、伤害、冷却、兜底几何逻辑一行未改。**
- 新增验收入口 `Assets/Editor/Tests/SentryMachineGunStage5Validation.cs`：菜单 `Tools/塔防/哨戒机枪/验收阶段 5 运行时动画`，批处理 `SentryMachineGunStage5Validation.Run`（`-nographics` 即可，不写场景/预制体/材质）。覆盖 5 组：预制体接线（9 个契约节点各 1、7 个序列化引用、后坐/弹壳/激光参数）、炮塔回归（3 s 内 22–26 发 ≈ 8 发/s、每发 12 伤害、`ShotFired` 每发一次、冷却 1 s 期间 0 发、冷却后恢复、目标换到右翼后 yaw 跟随、目标消失即停火）、后坐与枪口焰（曲线端点 0 / 峰值落在 0.1–0.4、峰值位移 −0.04 m 与 3°、焰显示 0.045 s 并还原缩放、结束后**精确**回零、由真实 `ShotFired` 驱动）、弹壳（池 32 上限、挂在 art 根且不在 `Aim Pivot` 下、出膛点在 Ejection Port、弧线先升后降、向 +X 抛出、自旋、落地/超时回收、回收后对象停用）、激光（运行时 2 点 `LineRenderer`、射线被 3 m 处方块截断、炮塔禁用即隐藏并归零长度、重新启用恢复）。
- 结果：真实 Unity `6000.6.6f1` 批处理 **`SENTRY_MG_STAGE5_PASS: 114 assertions`**（含修复后的出厂预制体分支），`0` 失败、无 `error CS`、无异常、日志有 `Exiting batchmode successfully now!`。日志与归档：桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\stage5-unity\`。
- 出厂预制体 `Assets/Prefabs/AutoSentryTurret.prefab` 原本导入为 `BrokenPrefabAsset`，本轮已查明根因并修复，见下方「哨戒机枪出厂预制体修复」。
- 顺带修掉的编译阻断：`Assets/Editor/DroneCameraControllerTests.cs` 不再继承 `InputTestFixture`（改用 `InputSystem.AddDevice<Mouse>()` + `QueueDeltaStateEvent` + `InputSystem.Update()`，并手写 `[SetUp]`/`[TearDown]`），工程恢复可编译。**遗留**：该 fixture 仍未被 `-runTests -testFilter DroneCameraControllerTests` 发现（0 用例），而同目录 `TrapPurchaseTests` 正常发现 34 条，属该文件/无人机功能自己的问题，与哨戒机枪无关，后续处理无人机时再查。
- 未做：阶段 6（`SentryMachineGunPreview.RenderPreview` 预览图、`SentryMachineGunTests` NUnit 全套）、PlayMode 实机验收。

## 哨戒机枪阶段 6：预览与 EditMode 回归（2026-10-23）

- 阶段 6 入口：`Assets/Editor/Traps/SentryMachineGunPreview.cs`（菜单 `Tools/塔防/哨戒机枪/渲染阶段 6 预览`；批处理 `SentryMachineGunPreview.RenderPreviewBatch`，必须使用 `-WithGraphics`）与 `Assets/Editor/Tests/SentryMachineGunTests.cs`（`UNITY_INCLUDE_TESTS` 下的 EditMode fixture；PowerShell 入口 `Assets/Editor/Tests/RunSentryMachineGunTests.ps1`）。预览基于 `Assets/Resources/SentryMachineGun.prefab`，不改场景和生成资产。
- 预览输出桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\previews\unity-step6\`，含 14 张：三分之四/侧/正/俯、yaw 90/180/270、后坐峰值/回程/归零、枪口焰、弹壳 0.08/0.25/0.42 s，以及 `preview-manifest.json`。批处理预热两帧以等待 URP；目视确认外观、四腿、转向、后坐、枪口焰和可见弹壳弧线正常。
- 修复预览后坐采样：每张图都会重启单发周期，必须用该帧的**绝对**采样时间（0.18/0.5/1.0 × `SingleShotDuration`），不能把增量时间传给重置后的动画；否则回程和归零帧标签不实。弹壳帧使用 0.08/0.25/0.42 s，每帧都实际推进 `SentryShellEjector.Step`。
- 验证：Unity `6000.6.6f1` 图形批处理日志 `C:\Users\ASUS\AppData\Local\Temp\alpha-striker-unity\20261023-141644-sentrymachinegunpreview-renderpreviewbatch.log` 有 `SENTRY_MG_STEP6_PREVIEW_PASS: 14 frames` 和成功退出标记；`Assets/Editor/Tests/RunSentryMachineGunTests.ps1` 实测 `SentryMachineGunTests` **11/11 通过、0 失败、0 跳过**，XML 与日志在桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\stage6-unity\20261023-141711-189\`。覆盖占格/定义不变、尺寸、层级与朝向、URP 材质/无物理体、弹壳纯视觉、后坐/枪口焰、ShotFired/弹壳池与抛物线回收、激光遮挡/禁用、旧炮塔锁定和伤害。
- 本轮未做 PlayMode 实机战斗验收；阶段 6 仅要求 EditMode + 预览。Unity 测试 runner 因 Unity 编辑器单实例要求为 `-runTests` 单独启动，不与图形预览并行。

## 哨戒机枪出厂预制体修复（2026-10-23）

- 现象：`Assets/Prefabs/AutoSentryTurret.prefab` 的导入结果是 `UnityEditor.BrokenPrefabAsset`，子资源只有一个 `ImportLog`，`AssetDatabase.LoadAssetAtPath<GameObject>` 返回 null；两份 `AutoSentryTurret.asset` 的 `prefab` 引用（GUID 命中、fileID = 100100000）因此运行时解析成 null。
- **根因**（`SentryTrapPrefabRepair.DiagnoseBatch` 读出 ImportLog）：`Prefab file is corrupt: it contains an object using fileID 100100000, which is reserved for the Prefab asset. This usually indicates a bad merge or a manually edited Prefab file.` —— 该 prefab 是早期手写 YAML，把根 GameObject 的 fileID 用成了 Unity 保留值 `100100000`；现代 Unity 直接判损坏并拒绝导入。**手工改 YAML 修不好，必须让 Unity 自己重写。**
- 修复入口：`Assets/Editor/Traps/SentryTrapPrefabRepair.cs`。菜单 `Tools/塔防/哨戒机枪/诊断出厂陷阱预制体`（`DiagnoseBatch`，只读，打印主资源类型与 ImportLog 全文）与 `Tools/塔防/哨戒机枪/修复出厂陷阱预制体`（`RepairBatch`）。
- 修复步骤（`RepairBatch`，8 条自检）：先把 `prefab` + `.meta` 备份到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\backups\trapprefab-<时间戳>\` → 新建裸根 `Auto Sentry Turret` + `TrapInstance` + `AutoSentryTurret` → `PrefabUtility.SaveAsPrefabAsset` 写回原路径（**路径不变所以 `.meta` 与 GUID 不变**）→ 根对象 fileID 变了，用 `SerializedObject` 把 `Assets/Resources/AutoSentryTurret.asset` 与 `Assets/TrapDefinitions/AutoSentryTurret.asset` 的 `prefab` 重指到新根 → `ImportAsset(ForceUpdate)` + 校验。
- **两个坑**：① `AutoSentryTurret` 带 `[ExecuteAlways]`，`AddComponent` 当场跑 `Awake` 并把美术实例化进根节点；直接存盘会烘焙一份美术、运行时再生成一份 → 每座炮塔两根枪。`RepairBatch` 存盘前删掉 `Sentry Machine Gun Art` 子物体并把 `aimPivot` / `muzzle` 序列化字段置空（回到「裸根 + Awake 现造」）。② 定义资产里的 `{fileID: 100100000, guid: ...}` 是旧 fileID，不重指仍然是 null。
- 结果：`SENTRY_TRAP_PREFAB_REPAIR_PASS: 8 checks`（主资源是 GameObject、可 `LoadAssetAtPath`、GUID 不变 `8c6db5b3e6c7470ca27c3b9d5a46f102`、根带 TrapInstance / AutoSentryTurret、根无子物体、两份定义都解析到同一 prefab）。修复后 `SentryMachineGunStage5Validation.Run` 走真实预制体分支：实例化后**恰好一份**美术、Aim Pivot / Muzzle 自带解析、0.3 s 打 3 发共 36 伤害，总断言 114 条全过。
- 回滚：`backups/trapprefab-<时间戳>/` 有原 `prefab` 与 `.meta`；或 `git checkout -- Assets/Prefabs/AutoSentryTurret.prefab Assets/Resources/AutoSentryTurret.asset Assets/TrapDefinitions/AutoSentryTurret.asset`。**该 prefab 现在由工具生成，不要再手改 YAML。**

## 新游戏菜单 Play Mode 验收（2026-10-23）

- 新增 `Assets/Editor/GameStartMenuPlayModeTests.cs` 与运行入口 `Assets/Editor/Tests/RunGameStartMenuPlayModeTests.ps1`。测试从 `THREE_ROUTE_MERGE_MAP` 进入真实 Play Mode，验证主菜单打开时暂停时间、光标所有权、UI EventSystem、玩家 `InputAction` 禁用；进入设置、修改主音量、返回以及开始游戏后恢复时间、光标、菜单可见性和玩家输入。
- Unity `6000.6.6f1` 实测 NUnit **1/1 通过、0 失败、0 跳过**，无 C# 编译错误、异常或脚本编译阻断。结果归档：`C:\Users\ASUS\Desktop\陷阱素材文件夹\GameStartMenu\playmode-unity\20261023-110855-288\`，包含 `editmode-results.xml`、`editmode.log` 与 `summary.json`。
- 测试前备份并在测试后核对 `THREE_ROUTE_MERGE_MAP.unity`、`ProjectSettings/ProjectSettings.asset`、`ProjectSettings/EditorBuildSettings.asset`、`Packages/manifest.json` 的 SHA256，四项均未改变。未发现阻断，因此没有修改运行时菜单逻辑。

## 哨戒机枪枪口开孔（2026-10-23）

- 需求：在枪口开一个**小孔**模拟真实枪口，**不做完整内构**（不打通枪管、不加膛线/导气结构）。只改模型几何，不动 Unity 脚本、预制体、场景、材质。
- 唯一实现：`C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\add_muzzle_bore.py` 的 `bore_muzzle(dark_material=None)`。它用两段同轴圆柱对 `Gun_Muzzle_Tip` / `Gun_Muzzle_Device` / `Gun_Barrel` 做 `BOOLEAN DIFFERENCE`（solver=EXACT）：
  - 内孔：半径 **15.5 mm**，从枪口端面（Blender Y=0.945）往里钻 **87 mm**，孔底在 Y=0.858 封实；
  - 膛口冠（扩口）：半径 **23 mm**、深 **27 mm**，做出真实枪口的收口台阶；
  - 新内壁面沿用模型自带 `Sentry_DarkMetal`，所以孔内是暗色，不需要新建材质。
- **坐标契约**：枪口轴线 Blender `X=0, Z=0.76`，枪管沿 **+Y**；Unity 侧仍是 -Z（阶段 4 的 180° yaw 补偿不变）。切刀沿 +Y 覆盖 `[tip-depth, tip+0.06]`——**别把中心公式写成 `tip + overshoot - depth/2`**，那样切刀只从端面往里覆盖 `overshoot` 那么长，实测只钻出 30 mm 且扩口几乎没切到（本轮踩过）。
- **不新增对象、不改对象名**（脚本内部断言对象集合前后一致），因此 `Assets/Resources/SentryMachineGun.prefab` 按名字绑定的网格不受影响，**不需要重跑 `SentryMachineGunAuthoring.CreateAssetsBatch`**。
- 两种调用方式：① 独立脚本 `add_muzzle_bore.py` 打开 `SentryMachineGun.blend` 开孔后另存 `SentryMachineGun_muzzle_bore.blend` 并导出 FBX（源 blend 只读）；② `build_sentry_machine_gun.py` 的 `main()` 在 `build_sentry()` 之后直接 `import add_muzzle_bore; add_muzzle_bore.bore_muzzle(mats["dark"])`，**重建模型自动带孔**。两条路共用同一份代码，别各写一套参数。
- **幂等保护**：`bore_muzzle` 先用只打枪口对象的轴线射线测孔深，>20 mm 就判定「已开孔」直接跳过，避免重复运行把孔越钻越深。
- **导出坑**：独立脚本导出时必须排除预览场景对象（`Preview_Floor` 等），否则 FBX 会多出一个 `Preview_Floor` 网格（本轮踩过，70 vs 69 个网格）。用 `EXPORT_EXCLUDE_PREFIXES = ("Preview_", "BORE_CUT_", "Bore_", "Wide_")`，导出设置与建模脚本一致（`bake_space_transform=False`、`mesh_smooth_type="FACE"`）。
- 几何结果：开孔前 4132 三角面，开孔后 **4648**（+516，只加在三个枪口件上：`Gun_Muzzle_Tip` 60→320、`Gun_Muzzle_Device` 60→188、`Gun_Barrel` 60→188），切刀 32 段。包围盒不变（1.261 × 1.710 × 0.92 m），枪口端面仍在 Y=0.945 / Unity 的 `Muzzle` 空节点位置不变。
- 验证：① Blender 回读 FBX（`check_muzzle_bore_fbx.py`）——对象名/空节点集合与原 FBX 完全一致、原模型轴向射线打在端面（Y=0.945）、新模型打在孔底（Y=0.858，深 87 mm），5 项断言 `FBX_CHECK_RESULT PASS`；② 真实 Unity `6000.6.6f1` 跑 `Assets/Editor/Tests/RunSentryMachineGunTests.ps1` → `SentryMachineGunTests` **11/11 通过、0 失败、0 跳过**（结果在桌面 `SentryMachineGun\muzzle-bore-tests\20261023-143653-688\`），说明 FBX 重导入后预制体、材质、层级、朝向都没坏。
- 预览（已目视确认孔洞与扩口台阶）：`C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\previews\muzzle-bore\` 下 `muzzle_bore_01_muzzle_front.png`（正对枪口）、`02_muzzle_three_quarter.png`（斜前近景）、`03_side_overview.png`、`04_three_quarter_wide.png`、`05_side_wide.png`。**渲染前必须隐藏 `FX_Muzzle_Flash*`**，否则枪口焰锥（半径 0.21，伸到 Y=1.08）会把整个镜头糊住，什么也看不见。
- 备份与回滚：改前原件在 `SentryMachineGun\backups\muzzle-bore-20261023-142506\`（原 blend / 原 FBX / `.meta` / 建模脚本）；可用产物快照在 `backups\muzzle-bore-good-20261023-143340\`；建模脚本自动备份在 `backups\20261023-143452\`。回滚 = 把备份的 `SentryMachineGun.fbx` 拷回 `Assets/Models/SentryMachineGun/`（`.meta` 未改动，GUID 不变，无需重导预制体）。
- 未做：PlayMode 实机看孔（枪口焰、后坐动画下的观感）、LOD、孔内膛线/导气等内构；也没有改任何 C#、预制体、场景或材质。

## 哨戒机枪模型与开火/抛壳动画（2026-10-23，阶段 7 收尾总索引）

## 哨戒机枪索敌反馈（2026-10-23）
- `AutoSentryTurret` 增加默认开启的 `targetingFeedbackEnabled` Inspector 开关与 `TargetAcquired` 事件；只在无有效目标切换为有目标时发出，目标仍有效时更换目标不会重复发出。关闭开关时事件不触发。
- `SentryLaserSight` 订阅目标事件并在索敌时播放 0.1 秒亮、0.1 秒灭、0.1 秒亮，结束后持续亮；保留原有射线截断与炮塔禁用隐藏行为，`BeginTargetingPulse` / `TickTargetingPulse` 支持确定性采样。
- 新增 `SentryTargetingFeedback`：可配置 AudioClip，缺省生成 48 kHz、精确 0.1 秒的 880 Hz 滴声；序列为立即播放、0.1 秒停止、0.2 秒再次播放、0.3 秒结束。反馈由炮塔根 Inspector 开关控制。
- `SentryMachineGunAuthoring.CreateAssetsBatch` 自动挂载新音频反馈组件并在探针中校验；生成的 `Assets/Resources/SentryMachineGun.prefab` 已包含该组件，不要手工修改生成 prefab。
- 验证：`SentryMachineGunAuthoring.CreateAssetsBatch` 成功；`Assets/Editor/Tests/RunSentryMachineGunTests.ps1 -ExpectedCases 13` 结果 13/13 通过；`SentryMachineGunStage5Validation.Run` 成功，零编译错误/异常。测试覆盖首次锁定、目标保持不重复、目标消失后重新获得、激光脉冲边界、两次滴声启动与开关关闭。

- 这一节是「哨戒机枪」能力的**唯一入口**：以后改模型、动画或排障先看这里，再按需跳到上方「哨戒机枪阶段 3/4/5/6」「哨戒机枪出厂预制体修复」「哨戒机枪枪口开孔」小节。设计文档仍是 `C:\Users\ASUS\Desktop\陷阱素材文件夹\哨戒机枪设计.txt`（阶段 7 的收尾要求即来自其 Step 7）。
- 素材目录（全部中间态都在这，不进仓库）：`C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\`。仓库内只有定稿：模型、材质、两个生成预制体和脚本。
- **数据流（结构未改，仍是 2×2 定义）**：`TrapDefinition`（`Assets/Resources/AutoSentryTurret.asset` + `Assets/TrapDefinitions/AutoSentryTurret.asset`）→ `Assets/Prefabs/AutoSentryTurret.prefab`（裸根 + `TrapInstance` + `AutoSentryTurret`）→ `AutoSentryTurret.Awake` 中 `Resources.Load("SentryMachineGun")` → `Assets/Resources/SentryMachineGun.prefab`（art 根）。价格、占格、安装类别、购买/经济/伤害结算链一行未改。
- **资源所有权**：模型 `Assets/Models/SentryMachineGun/SentryMachineGun.fbx`（69 网格 / 4,648 三角面，含枪口开孔）与 `SentryShellCasing.fbx`（3 网格 / 132 三角面）；材质 `Assets/Models/SentryMachineGun/Materials/M_Sentry_*.mat` 共 8 个；两个视觉预制体由 `SentryMachineGunAuthoring.CreateAssetsBatch` 生成；出厂陷阱预制体由 `SentryTrapPrefabRepair.RepairBatch` 生成。**这四类资产都归生成器所有，不要手改**：改配色只动脚本里的配色表/材质定义再重跑。
- **层级契约（代码按名字查找，改名即断线）**：`SentryMachineGun → Base → Leg_FL|FR|RL|RR`（每条腿 Leg / Foot / Foot_Sole / Brace 四件）+ 底座杂件；`Aim Pivot (0, 0.62, 0) → Gun Recoil → Art / Muzzle / Ejection Port / Laser Emitter / Muzzle Flash`。`Aim Pivot` **只承载 yaw**（`AutoSentryTurret` 写它），`Gun Recoil` 静止零偏移**只给后坐动画**，`Art` 带 180° yaw 把 FBX 的 -Z 枪口翻成 +Z。实测 pivot 局部：`Muzzle (0, 0.14, 0.92)`、`Ejection Port (0.13, 0.16, -0.02)`、`Laser Emitter (0, 0.275, 0.10)`。
- **组件分工**（预制体根挂三个表现组件，炮塔只对外发一个事件）：
  - `AutoSentryTurret`：只新增 `event ShotFired(Vector3 枪口位置)`、只读 `AimPivot` / `Muzzle`、可测入口 `Tick(float)`；瞄准、伤害、冷却、兜底几何逻辑未动。
  - `SentryFireFeedback`：订阅 `ShotFired` 驱动后坐（沿 -Z 0.04 m、抬枪 3°，kickIn 0.18、单发 0.11 s）与枪口焰（0.045 s）；`EvaluateRecoil01(progress)` 纯函数、`Tick(dt)` 手动推进、结束精确回零。
  - `SentryShellEjector`：32 个池化弹壳，父级挂 art 根**不随 yaw**；`SamplePosition` / `SampleRotation` 解析积分（含 -9.81 重力），初速局部 (+1.5, +2.2, -0.4)、自旋 900°/s、寿命 1.6 s、落地或超时回收；`ActiveCasingCount` 可断言。
  - `SentryLaserSight`：运行时建两点 `LineRenderer`（材质 `M_Sentry_LaserBeam`），沿枪管射线截断（忽略 Trigger），炮塔未启用即隐藏；**编辑期不建线**，否则生成预制体会多出 `Laser Beam` 子物体。
- **验证命令（工程根执行，Unity 版本从 `ProjectSettings/ProjectVersion.txt` 动态匹配）**：
  - 行为总验收：`SentryMachineGunStage5Validation.Run`（`-nographics` 足够）→ 期望 `SENTRY_MG_STAGE5_PASS: 114 assertions`，覆盖接线、炮塔回归、后坐/枪口焰、弹壳、激光五组。
  - 预制体探针：`SentryMachineGunAuthoring.ProbePrefabBatch` → `SENTRY_MG_STEP4_PROBE_PASS | checks=37 failed=0`。
  - EditMode 回归：`Assets/Editor/Tests/RunSentryMachineGunTests.ps1` → `SentryMachineGunTests` 11 条，判定以 XML 的失败/跳过数为准（0/0），不看进程退出码。
  - 预览：`SentryMachineGunPreview.RenderPreviewBatch`（**必须 `-WithGraphics`**，且必须预热两帧）→ 桌面 `previews/unity-step6/` 的 14 张 + `preview-manifest.json`。
  - 出厂预制体排障：`SentryTrapPrefabRepair.DiagnoseBatch`（只读，打印 ImportLog）。
- **阶段 7 收尾复跑（2026-10-23）**：`Assets/Editor/Tests/RunSentryMachineGunTests.ps1 -OutputDirectory <桌面>\SentryMachineGun\stage7-unity` 实测 `SentryMachineGunTests` **11/11 通过、0 失败、0 跳过**，日志 0 个 `error CS`、第 3358 行 `Test run completed. Exiting with code 0 (Ok).`；结果目录 `C:\Users\ASUS\Desktop\陷阱素材文件夹\SentryMachineGun\stage7-unity\20261023-144500-739\`。日志里大量 `Exception` 命中是 `Debug.Log` 堆栈中的 `UnityLogCheckDelegatingCommand:CaptureException` 帧（伤害日志正常输出），不是测试异常；`failed` 命中只有许可证与 `abort_threads` 退出噪声，**排障时别被关键字计数误导，直接看 XML 的 failed/skipped**。收尾报告：同目录 `STAGE7_CLOSEOUT.md`。
- **边界（本轮明确未做，别当成已完成）**：
  - 没有 PlayMode 实机战斗验收（真机下开火节奏、枪口焰与弹壳观感、激光在复杂场景里的截断都只做过批处理断言与静态预览）。
  - 没有 AnimationClip / Animator 资产，全部是程序化动画；没有 LOD、UV 图集、贴图绘制（纯材质色块）；没有受击/被摧毁表现；没有俯仰（运行时只有 yaw）。
  - 测试只覆盖 EditMode + 预览；`AutoSentryTurret` 的既有行为回归靠 `SentryMachineGunStage5Validation` 与 11 条 EditMode 用例，不替代实机。
- **回滚**：模型回滚把 `SentryMachineGun\backups\muzzle-bore-20261023-142506\SentryMachineGun.fbx` 拷回（`.meta` 未动，GUID 不变）；预制体/材质回滚走 `git checkout -- Assets/Resources/SentryMachineGun.prefab Assets/Prefabs/SentryShellCasing.prefab Assets/Models/SentryMachineGun`；出厂陷阱预制体回滚见「哨戒机枪出厂预制体修复」小节。当前这些文件在本工作区仍是未提交状态（`Assets/Models/SentryMachineGun/SentryMachineGun.fbx`、`Assets/Models/SentryMachineGun/Materials/M_Sentry_LaserBeam.mat` 为 `M`，`Assets/Editor/Traps/SentryMachineGunPreview.cs` / `SentryMachineGunTests.cs` / `RunSentryMachineGunTests.ps1` 为未跟踪），提交前先确认没有其他会话在改同一批文件。

## 天花板陷阱系统首版（2026-10-25）
- `TrapMountType` 保留 `Ground=0`、`Wall=1`，新增 `Ceiling=2`；`TrapDefinition`/`TrapPlacementGrid` 统一使用三类匹配，Ceiling 与 `WalkableFloorTrap` 互斥。菜单筛选为“全部／地面／墙面／天花板”，类型标签和失败提示走 `TrapMountTypeExtensions`。
- `TrapPlacementGrid` 的贴面几何统一使用本地 XY；天花板网格的本地 +Z 指向下方。`CeilingTrapGridAuthoring` 只接受静态、水平、正缩放的 `BoxCollider`，按格中心与内缩四角检查支撑；同类占用仍冲突，Ceiling/Ground/Wall 的不同类别和支撑体互不阻挡。配置后调用 `Physics.SyncTransforms()`，避免 Play Mode 同帧采样关闭有效格。
- MapForge 字段为对象级 `unity.ceilingTrapGrids[]`：`id`、`origin`、`rotation`、`columns`、`rows`、`cellSize`、`surfaceOffset`、`autoFit`、`openCells`。前端位于 `C:\MapForge\wwwroot\ceiling-traps.js`，入口为“＋ 天花板与陷阱网格”和选中板块 Inspector 的“为底面添加／刷新网格”；服务端 `MapValidation.cs`、`map-format.schema.json`、Unity DTO/导入/实时同步均已同步。旧地图缺字段时按空数组处理。
- 灰盒资源由 `Assets/Editor/CeilingTrapTestPieceAuthoring.cs` 生成到 `Assets/Resources/CeilingTrapTest/`，定义 ID 为 `ceiling_test`，无攻击行为；预览入口为 `CeilingTrapSystemValidation.GenerateAndPreview`。中间态、截图、日志和 NUnit XML 在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CeilingTrapSystem\`。
- 验证证据：`Assets/Editor/Tests/RunCeilingTrapPlacementTests.ps1 -WithGraphics` 使用 Unity `6000.6.7f1`，`CeilingTrapPlacementTests` **17/17 通过、0 失败、0 跳过**；最新结果目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\CeilingTrapSystem\20261025-224737-640\`。Node 回归 `npm test` 为 25 通过、0 失败、4 跳过；MapForge API `tests/api.test.js` 在 `http://127.0.0.1:5097` 下 1/1 通过；浏览器 `tests/browser.mjs` 全部 PASS 且无未捕获异常；MapForge 编译 0 警告/0 错误；Unity 定向快速编译 0 错误，仅有既有 `MapForgeTrigger` 弃用警告。
- 主场景 `THREE_ROUTE_MERGE_MAP` 已加入 MapForge JSON 对应对象 `ceiling_test_panel_20261025` 和 `CeilingTrapGrid_bottom`；通过 `CeilingTrapGridAuthoring.AddTestPanelToMainScene` 添加。全量导入曾移除 24 个手工墙面网格，随后恢复导入前备份并仅添加测试板；静态比较确认原 24 个网格、`Enemy Spawn Flying` 和场景 GUID 都保留。主场景 diff 最终只增量加对象与几何，测试板材质在 `Assets/Resources/CeilingTrapTest/CeilingPanel.mat`。
- 首版限制：只支持水平盒体底面；倾斜、曲面、动态支撑、负缩放拒绝创建。主地图已做静态场景接入，尚未做主地图 Play Mode 实机放置/战斗验收；MapForge 增量同步入口已接线，但尚未对主地图执行人工 Send to Unity。

## 普通小怪引用回退修复（2026-10-25）
- `Assets/Editor/MapForge/MapForgeWorldImporter.cs` 的全量导入默认地面出怪预制体已从 `Assets/Prefabs/TestMonster.prefab` 改为 `MaskedSoldierAuthoring.PrefabPath`（`Assets/Prefabs/MaskedSoldier.prefab`），避免重新导入地图后恢复测试怪物。
- 已运行 `MaskedSoldierSceneWiring.WireGroundSpawnersBatch` 更新主场景；Unity 批处理日志确认成功且无 C# 编译错误/异常。主场景 `THREE_ROUTE_MERGE_MAP.unity` 中 `TestMonster` 引用为 0，蒙面士兵 GUID 引用为 12；飞行出怪口逻辑未改。

## 墙面陷阱网格恢复（2026-10-25）
- 本次实际打开主场景时墙面网格为 **0**；已用 `WallTrapGridAuthoring.EnsureStarterGridForCurrentMap` 恢复并保存 **24 个墙面网格、1184 个开放格、0 个关闭格、0 个支撑异常**。此数据取代上文 2026-10-24 的历史场景快照。地面/天花板网格实例保留；完整校验中地面/道路另有既有 6/8 个埋入地形格，本次未修改，不应称全地图校验通过。
- 根因链路：`MapForgeWorldImporter.Import` 创建新场景后未重建手工墙格；原位重建虽然可保留墙格对象，却会替换平台 Collider，而原 `AlignPlatformSideGrids` 在尺寸相同时不会重新绑定。现在全量导入和 `RebuildInPlace` 都调用 `WallTrapGridAuthoring.RestoreForScene`，仅处理主地图 `Platform_*` 两侧；重新绑定 Collider 时保留同尺寸网格原掩码。生成前同步物理变换，避免用未同步的平台形状关闭有效格。
- 可重复恢复入口：菜单 `Tools/Tower Defense/Restore Main Map Wall Trap Grids` 或批处理 `WallTrapGridRestoration.Restore`（预览需 `-WithGraphics`）。自动备份后恢复两次，检查幂等性、开放格支撑，并调用项目完整网格校验；预览叠加层不会保存到场景。
- 产物目录：`C:\Users\ASUS\Desktop\陷阱素材文件夹\WallTrapGridRestore\`。修改前原始场景和 `.meta` 在 `backup-20261025-234958\`；`validation.txt` 为场景校验，`wall-grids-restored.png` 为已目视确认的 Unity 实机预览，`restore.log` 含成功退出标记且无 C# 编译错误/异常。需要撤回场景时从该备份复制 `.unity` 回原路径，保留原 `.meta`。
- 回归：`RunEnemyDamageResistanceTests.ps1 -Fixtures WallTrapPlacementTests,CeilingTrapPlacementTests` 使用项目记录的 Unity 版本运行，**25/25 通过、0 失败、0 跳过**（墙面 8，天花板 17）。新增墙面用例覆盖平台 Collider 被替换后重新绑定、手绘关闭格保留及重复创建不增生对象；结果在 `tests\20261025-235202-420\editmode-results.xml`。未做主地图 Play Mode 人工放置验收。

## 高台可见放置网格线（2026-10-26）

- 用户确认需求为在高台显示清晰网格线。主场景原本已有 `TrapPlacementGrid_Platform`：1,088 个开放格、1 m 格距、放置高度 2.02 m；本次保留该掩码，仅给该对象增加 `PlatformTrapGridLines` 组件。
- `Assets/Scripts/TowerDefense/Traps/PlatformTrapGridLines.cs` 在编辑器和运行时根据开放格生成一份共享网格，格心四周各退半格构造边界，共用边不重复绘制；线宽 0.035 m，额外抬高 0.012 m，无 Collider。生成的子对象、Mesh、Material 不序列化，禁用组件时清理；重新加载场景时自动重建。
- `MapForgeWorldImporter.CreateTrapPlacementGrid` 与 `TrapPlacementGridEditor.ConfigureGrid` 在生成平台网格时补上该组件。入口 `PlatformTrapGridAuthoring.ApplyToCurrentMap` 自动备份主场景、复用 `TrapGridAuthoring.BuildPlatformMask`、保存场景并生成俯视/近景预览。
- 原始场景与 `.meta` 的已校验备份：`C:\Users\ASUS\Desktop\TrapGridBackups\PlatformGrid-20261026-174516\`。预览与日志：`C:\Users\ASUS\Desktop\TrapGridBackups\PlatformGridOutput\platform-grid-detail.png`、`platform-grids.png`、`visible-grid.log`、`validation.txt`。Unity 按项目版本启动，日志确认 `PLATFORM_GRID_PASS` 和成功退出，无 C# 错误/方法异常；高台 0 埋入、0 悬空、0 无支撑、0 道路重叠。整图原有地面/道路 6/8 个埋入地形格仍保留，未做主地图人工 Play Mode 放置验收。
- 本次 `run-unity-method.ps1` 的 `-NoNewWindow` 启动触发 Mono `System.Console` 无效 handle；使用动态匹配项目版本的 Unity 路径并以 `Start-Process -WindowStyle Hidden`（不重定向标准句柄）启动后编译、校验、预览均成功。未更改公共运行脚本。

## DroneControlSession 测试恢复与收尾（2026-10-26）

- `Assets/Editor/DroneControlSessionTests.cs` 原有 7 个会话用例恢复后，测试类需导入 `TowerDefense` 命名空间；夹具复用飞控的 `Rigidbody`，预先创建旋翼节点，并按 `Drone → Camera_Gimbal → DroneCamera(Camera)` 构建相机层级后再挂相机控制器。菜单私有 setter 用反射注入，teardown 销毁对象后恢复菜单静态状态和光标。
- 首次会话测试 3/7 失败的根因是新建 `PlayerHealth` 未执行 `Awake`，令默认 `CurrentHealth == 0` 被误判死亡；夹具显式初始化后会话测试 **7/7** 通过。与相机夹具联跑 **16/16**（会话 7、相机 9；0 失败、0 跳过）。XML：`C:\Users\ASUS\Desktop\DroneControlSessionChecks\20261026-202314-248\editmode-results.xml` 与 `C:\Users\ASUS\Desktop\DroneControlSessionChecks\20261026-202357-777\editmode-results.xml`。
- 符号关闭编译首次暴露 `FirstPersonPlayerBootstrap.activeDroneSession` 字段未受 `ENABLE_DRONE_CODE` 保护，导致宏关闭时找不到已被排除的 `DroneControlSession`。字段现由同一宏包围；无人机初始化方法已有关闭时空实现，因此宏开启时的运行路径未变。
- 从 `Tests~/Editor/DroneControlSessionTests.cs` 清除了临时 `TODO(确认)`。会话和相机测试源码及 `.meta` 保留在 `Tests~\Editor`，Unity 后续导入不包含测试专用源码；重跑前临时复制到 `Assets/Editor`，测试结束后立即移回。
- Unity `6000.6.7f1` 批处理编译：`ENABLE_DRONE_CODE` 关闭时 0 个 C# 编译错误，开启时也为 0。关闭宏验证使用临时 `ProjectSettings.asset` 快照并在结束时恢复，当前 Standalone 符号仍为 `ENABLE_DRONE_CODE`。日志：`C:\Users\ASUS\Desktop\DroneControlSessionChecks\20261026-step4-symbol-off\unity-compile.log`、`C:\Users\ASUS\Desktop\DroneControlSessionChecks\20261026-step4-symbol-off\unity-compile-symbol-on.log`。未做完整 Player 构建或 Play Mode 实机飞行验收。

## 快速小怪（新怪物种类）与防暴警棍兵模型（2026-10-26）

- 依据：参考图 `C:\Users\ASUS\Desktop\策划\` 的防暴警棍兵三视图 + `关卡设计示例（15波）.docx` 的「普通怪·地面·快速小怪：攻击 8，血量 40，移速快，光属性易伤」。设计意图是体型小、相对不易命中，逼迫手打玩家停下开火（第 2 波起大量使用）。
- **怪物数值唯一来源是 `Assets/Scripts/TowerDefense/Enemies/MonsterSpecies.cs`**：`MonsterSpecies`（Id / 显示名 / 血量 / 攻击 / 攻击间隔 / 移速 / 模型缩放 / 七类抗性 / 特性说明）+ `MonsterSpeciesCatalog.FastRunner`（`fast_runner`，40 HP、攻击 8、间隔 0.8 s、移速 4、缩放 0.9、光抗 -30%）。改平衡只改这里再重跑生成器，不要在生成器或预制体里另写数字。
- 生成入口 `Assets/Editor/Enemies/FastRunnerAuthoring.cs`：菜单 `Tools/塔防/快速小怪/生成材质与预制体` = `CreateAssetsBatch`（`Assets/Models/FastRunner/Materials/FR_*.mat` 15 个 URP/Lit 材质 + `Assets/Prefabs/FastRunner.prefab`）；`ProbeModel`（骨骼/警棍权重探针，写 `%TEMP%/alpha-striker-unity/fast-runner/probe.json`）；`Validate` / `ValidateBatch`（12 项断言，写 `validation.json`，失败抛异常）；`RenderPreview`（**需 `-WithGraphics`**，正/侧/背/三分之四 + 两个走路相位，输出桌面素材目录 `FastRunner\unity-previews\`）。
- 预制体结构：根 `FastRunner`（`CapsuleCollider` 1.78 m / r 0.30、`EnemyHealth`、`GroundEnemyCombat`、`MonsterWalkAnimator`，整体缩放 0.9）→ 子节点 `FastRunner_Model`（FBX 实例）。**不要手工加/改这几个组件**，重跑生成器即可；`GroundEnemyCombat` 带 `RequireComponent`，会连带 `MonsterPathFollower`。
- 模型规格：Blender 源 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FastRunner\build_fast_runner.py`（可编辑 `FastRunner.blend`）；身高 1.827 m、身体 7,607 顶点 / 14,708 三角面、警棍独立蒙皮网格 296 顶点 / 560 三角面；21 根骨骼（`Root/Hips/Spine/Chest/Neck/Head` + 两侧 `Shoulder/UpperArm/LowerArm/Hand` + `UpperLeg/LowerLeg/Foot` + `Baton` 挂 `Hand.R`），命名与 `MonsterWalkAnimator` 查找表一致，零缺失。
- **右手持棍**：警棍是 `FastRunner_Baton` 独立对象，权重 100% 在 `Baton` 骨骼上（父级 `Hand.R`），网格在世界 -X 侧，即角色右手；挥棍/摆动随 `Hand.R`。改握持方向只改 `build_baton()` 的 `axis` 与 `hand_center(-1)`。
- 材质要点：面罩 `FR_Visor_Glass` 是 URP 透明（`_Surface=1`、`SrcAlpha/OneMinusSrcAlpha`、`ZWrite=0`、`renderQueue=3000`、关 ShadowCaster），`_BaseColor` 的 **alpha 必须是 0.22 左右**，否则脸部被完全遮住（本轮踩过：alpha 默认 1，Unity 预览里只见一块黑板）。改配色改 `FastRunnerAuthoring.Palette` 再重跑。
- 一键进出怪口（已被下面的 50/50 混刷取代，保留作历史）：菜单 `Tools/塔防/快速小怪/写入选中出怪口的第1-3波` 原先把选中出怪口整波改成快速小怪；现在同名入口已改为写 50% 混刷。
- 验证：`Assets/Editor/FastRunnerTests.cs` 6/6 通过（数值表与文档一致、预制体血量/抗性/攻击接线、程序化步态骨骼齐全、警棍独立网格且挂 `Hand.R`、体型小于普通小怪）；Unity `6000.6.7f1`，结果 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FastRunner\editmode\20261026-221746-892\editmode-results.xml`。`ValidateBatch` 12 项 PASS、`RenderPreview` 出 6 张图并目视确认。
- 未做：PlayMode 实机战斗/追击验收、LOD、UV 图集与贴图、受击/死亡表现、`MonsterSpecies` 尚未接入 HUD 或图鉴。

## 快速小怪接入刷怪：一半普通 + 一半快速（2026-10-27）

- 刷怪侧新增「混刷」，不新增怪物种类也不复制出怪口：`EnemySpawnPoint.WaveSpawnSettings` 增加 `alternateEnemyPrefab`（第二种预制体）、`alternateShare`（0–1 占比）、`alternateMoveSpeed`（0 = 沿用出怪口速度）。主预制体仍是 `enemyPrefab`。
- 选怪唯一判据是 `EnemySpawnPoint.UseAlternatePrefab(indexInWave, share)`：按 `floor(i*share)` 的增量判断，整波正好 `floor(总数*share)` 只第二种怪，且在波内均匀交错（0.5 时是 普通/快速 交替，不会扎堆）。`GetAlternateCount` 是同一公式的数量版本，改占比逻辑只改这两处。
- 混刷只作用于地面波次（`MonsterType.Ground`）；飞行出怪口和飞行波次直接忽略，避免把地面快速小怪混进空中。
- **快速小怪的移速靠 `alternateMoveSpeed` 传下去**：`EnemySpawnPoint` 原来给所有怪统一 `moveSpeed`，所以生成器写入 `MonsterSpeciesCatalog.FastRunner.MoveSpeed`（4），不要在场景里手填数字。
- 编辑器入口 `Assets/Editor/Enemies/FastRunnerAuthoring.cs`：`ApplyMixedWaves(spawn, prefab, share)` 只写这三字段（不改数量），并把旧「整波快速小怪」配置的主预制体还原成出怪口默认预制体；菜单 `Tools/塔防/快速小怪/写入选中出怪口的 50% 快速小怪`；整场景入口菜单 `把主场景地面出怪口改为 50% 普通 + 50% 快速`，批处理 `FastRunnerAuthoring.ApplyMixedWavesToMainScene`（打开并保存构建场景列表第一个场景；**会写场景，先备份**）。
- 主场景已接线：`Assets/Scenes/THREE_ROUTE_MERGE_MAP.unity` 的 3 个地面出怪口 × 3 波 = 9 个波次均为 `alternateShare 0.5` / `alternateMoveSpeed 4`。场景备份：`C:\Users\ASUS\Desktop\陷阱素材文件夹\FastRunner\backups\20261027-141924`。
- 踩过的坑：`EnemySpawnPoint.OnValidate` 会调 `EnsureWaveSpawnData()` 把波次列表补齐到总波数，所以编辑期测试改 `waveSpawnSettings` 时必须同时把 `totalWaves` 固定成期望值，否则数组会被重新撑大。
- 回归：`FastRunnerTests` 新增 5 个用例——交替数量正好一半、0.5 时严格交错、边界与 clamp、真实 `CreateEnemy` 刷 10 只中 5 只快速且移速 4、`ApplyMixedWaves` 还原主预制体且不改波次数量。Unity `6000.6.7f1` 实跑 **11/11 通过、0 失败**，结果 `C:\Users\ASUS\Desktop\陷阱素材文件夹\FastRunner\editmode\20261027-144717-879\editmode-results.xml`；场景写入日志 `%TEMP%\alpha-striker-unity\20261027-141931-fastrunnerauthoring-applymixedwavestomainscene.log`，场景 diff 为纯新增 27 行（9 波 × 3 字段）。
- 未做：PlayMode 实机验收（快速小怪实际追击玩家、被陷阱击杀的实战表现）。

## 测试源码编译隔离

测试专用源码在测试结束后不得继续被 Unity 导入或编译。长期保留的测试源码应放在 Unity 不导入的 `Tests~` 目录或项目外；临时放在 `Assets/` 中的测试源码，应在测试完成后立即移出或删除并清理对应 `.meta`，再启动后续 Unity 编译或打开项目。不应把 `#if UNITY_INCLUDE_TESTS` 单独视为充分隔离。

## 无人机游戏内 V 键切换接入（2026-10-26）

- 根因：玩家 Bootstrap 用 `Resources.Load("QuadcopterDrone")`，原预制体却在 `Assets/Prefabs/`；并且原生成器只保存模型外观，未写入 Rigidbody、飞控和游戏相机。
- 无人机运行时资源现统一为 `Assets/Resources/QuadcopterDrone.prefab`。原 `.prefab` 与 `.meta` 已迁移后由 `QuadcopterDroneAuthoring.CreateDronePrefabMenu` 重建，保留 GUID。生成器现在加 Rigidbody、`QuadcopterFlightController`、`DroneCameraController`、Camera 和 AudioListener；`ProbePrefab` 同步检查这些组件。
- `FirstPersonPlayerBootstrap` 通过 `SceneManager.sceneLoaded` 为复用/生成的玩家接入无人机，并对已有有效会话与 HUD 做幂等检查。无人机和 HUD 随玩家/场景清理；一名玩家仅保留一个无人机与 HUD。
- V 输入由 `DroneControlSession` 持有 `<Keyboard>/v` `InputAction`，组件禁用/销毁时释放。进入 Drone 停用 `PlayerInput`、项目 FPS 移动/武器输入、玩家 Camera/AudioListener；返回时恢复原启用状态，飞控速度清零并冻结。菜单占用光标时拒绝切换并暂停飞控/观察输入；玩家死亡、无人机销毁或场景卸载会回到 Player。
- 回归源码 `Tests~/Editor/DroneGameplayIntegrationTests.cs`（运行时临时复制到 `Assets/Editor`，测试结束立即移回）。Unity `6000.6.7f1` EditMode runner 结果 **2/2 通过**，其中 PlayMode 用例进入主地图实际按 V 往返，并覆盖重复 Bootstrap、HUD 不重复、菜单拦截、玩家死亡及无人机销毁。XML：`C:\Users\ASUS\AppData\Local\Temp\DroneGameplayIntegration\20261026-222914-470\editmode-results.xml`。此后补充的会话销毁清理与生成器组件默认禁用未重新跑 EditMode；最终资源生成通过。
- 最终生成器批处理成功：`C:\Users\ASUS\AppData\Local\Temp\alpha-striker-unity\20261026-225415-quadcopterdroneauthoring-createdroneprefabmenu.log`；飞控、相机控制器、Camera 和监听器在预制体中初始禁用。Unity 当前启用 `ENABLE_DRONE_CODE`；关闭该符号的独立编译与 Standalone Player 构建尚未执行，其他含玩家场景也未逐个 PlayMode 验收。

## 无人机相机俯视修复（2026-10-27）

- 根因：模型原有 `Camera_Gimbal` 的本地 X 轴不是相机俯仰轴。预制体探针在原挂点写入本地 +30° 后，世界视线 `forward.y` 实测为 `+0.8660`（约向上 60°），因此限制值/鼠标输入本身不能修正其基准轴向。
- 修复：`DroneCameraController.Awake` 优先寻找独立 `DroneCameraPivot`；生成器在模型镜头位置建立该节点，直接挂载 Camera / AudioListener，并写入本地 +30° 初始俯角、85°下俯限位及序列化引用。旧 `Camera_Gimbal` / `Camera_Lens` 仍作为兼容回退。
- 验收：Unity `6000.6.7f1` 生成器批处理成功；最终 `QuadcopterDroneAuthoring.ProbePrefab` 报告 `result=PASS`，相机位于模型镜头位置（offset 0）、`forward.y=-0.5000`、俯视 30°、下俯限位 85°。
- 回归测试：为 `Tests~/Editor/DroneCameraControllerTests.cs` 加入默认朝下与独立枢轴优先用例，并更新俯仰预期。第一次运行暴露测试夹具再次调用 `Awake` 时没有清空已缓存枢轴，测试代码已修正。后续重跑被另一项目已运行的 Unity Editor 拒绝；没有终止该实例，修正后的 EditMode 全套仍待复验。临时复制到 `Assets/Editor` 的测试源码及 `.meta` 已在 runner 结束后清理。

## 贝蒂7号跳雷地面陷阱（2026-10-27）
- 放置预览攻击隔离：`TrapPlacementController.RebuildPreview` 必须停用预览层级里的全部 `Betty7JumpMineTrap`（含未激活子物体）；此前遗漏该类型，导致预览显示时 `LateUpdate → Tick` 也会侦测、发射和结算真实伤害。沿用其他陷阱的组件停用方式，`Tick` 已有 `isActiveAndEnabled` 门控，正式放置仍使用原预制体的启用组件。`Tests~/Editor/Betty7JumpMineSlotTests.cs` 新增真实预制体预览显示/隐藏/再次显示不攻击、不伤害的回归，Unity EditMode **13/13 通过、无编译错误**：`C:\Users\ASUS\Desktop\陷阱素材文件夹\Betty7\preview-tests\20261027-202018-106\editmode-results.xml`。临时测试源码及 `.meta` 已清理；未做手动 PlayMode 放置验收。
- 依据参考图（四角跳雷 ×4 + 中央侦测器 + 低矮装甲底座，即 `贝蒂7号 / 地面陷阱`）新建的可行走地面陷阱。模型脚本 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Betty7\build_betty7.py`（Blender 5.2 无头运行，自动备份 .blend 并渲染 6 张预览），定稿 FBX 在 `Assets/Models/Betty7/Betty7.fbx`。
- 几何契约（Blender 名 → Unity 名字驱动，改名字会断线）：`Betty7_Base`（底座+四角插槽+橙色警示条+中央基座）、`Detector_Dome`（青色发光半球）、`Mine_01..Mine_04`（四角跳雷筒，静止时坐进插槽、沿 +Z 竖直上跳）。整机 2.0×2.0 m、高约 0.51 m，底面在 y=0。
- 生成链（不要手改生成物）：`Assets/Editor/Traps/Betty7TrapAuthoring.cs` —— `CreateAssets`（菜单 `Tools/塔防/接入贝蒂7号陷阱预制体`）从 FBX 搭 `Assets/Prefabs/Betty7.prefab`（根 `Betty7` 挂 `TrapInstance` + `Betty7JumpMineTrap`，跳雷统一放进 `Mines` 空节点），按 Blender 材质名生成 `Assets/Models/Betty7/Materials/*.mat`（URP/Lit，橙色与青色带自发光）并写入 `Assets/Resources/Betty7.asset`（trapId `betty7`、显示名 `贝蒂7号`、2×2、`walkableFloorTrap`、Ground、首版价 60）。`ProbePrefab` 打印层级/材质/shader，`RenderPreview`（需 `-WithGraphics`）出 `preview_unity_hero/top/launch.png`。
- 运行时 `Assets/Scripts/TowerDefense/Traps/Betty7JumpMineTrap.cs`：**每个跳雷槽位各自一套状态机** `Ready→Arming→Launching→Detonating→Recovering→Cooldown`，装填计时（`cooldownSeconds`）只属于刚起爆的那一颗，其余槽位保持各自的 `Ready`/冷却。开火是"方向择雷"：先按水平距离取 `detectRadius` 内最近的地面怪，再在**已装填**的槽位里选朝向最贴合该怪方位（`Vector2.Dot` 最大）的一颗，方位相同再比到怪的水平距离；同一时间**只允许一颗起爆**（`IsAnyMineEngaged` 门控），所以四角跳雷是轮流启用而不是齐爆。可测入口 `Tick(float)`，`State` 是所有槽位的聚合态（最活跃的优先），另有 `GetMineState/IsMineReady/GetMineReloadRemaining/GetMineDetonationCount/LastLaunchedMineIndex/LastLaunchDirection`。侦测与伤害都用水平距离，**只打地面怪**（`MonsterType.Flying` 优先、`MonsterPathFollower.IsFlying` 兜底），与地刺同一套判据；起爆中心是**被选中那颗跳雷自己的角位**（`MineBlastCenter`）而不是陷阱中心，伤害由 `EnemyHealth.TakeDamage(damage, TrapDamageType.Explosive)` 结算，**不依赖 Collider**（与导弹一致，所以不用给模型补物理体）。改择雷规则只改 `SelectMineForTarget`，不要把方向判断复制到别处。
- 起爆特效是运行时自建：四发加法亮球 + 点光，`Destroy` 在非 PlayMode 下自动换成 `DestroyImmediate`（否则编辑期测试/预览会刷 `Destroy may not be called from edit mode` 错误）。
- 验证：回归用例 `Tests~\Editor\Betty7JumpMineSlotTests.cs`（**12 例**，不进 `Assets/`，运行时临时复制到 `Assets/Editor` 后用 `Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1 -Fixtures Betty7JumpMineSlotTests` 跑）覆盖：+Z/−Z/+X 三个方位各选对应侧的跳雷、同时只有一颗启用、单次发射只起爆一次、只有起爆的那颗进入装填、两个槽位的剩余装填时间差等于发射间隔、装填完毕后同一颗能再次发射、飞行怪不触发、侦测圈内但爆破圈外不掉血、跳雷回插槽，以及**真实 `Assets/Prefabs/Betty7.prefab` 四个 `mineRoots` 全部接线**。Unity `6000.6.7f1` EditMode 结果 **12/12 通过、0 失败、0 跳过、无 `error CS`**：`C:\Users\ASUS\Desktop\陷阱素材文件夹\Betty7\slot-tests\20261027-154704-418\editmode-results.xml`。用例夹具给怪物 100000 血：`EnemyHealth` 死亡时走 `Destroy`，编辑期会报错并留下待销毁对象污染后续 TearDown。早期旧用例（齐爆版 4/4）已归档为同目录 `Betty7JumpMineTrapTests.cs.bak`，仅作历史对照。
- 未做：PlayMode 实机放置/战斗验收、贴图与 UV（纯材质色块）、受击/销毁表现、对飞行怪的任何攻击（设计上刻意不做）。

## 扼喉之灯（天花板等离子陷阱）模型（2026-10-27）

- 依据 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\ThroatLamp_Orthographic_v01_prompt.txt`（三视图设计说明）制作的**天花板**陷阱模型。本轮**只做模型、URP 材质与预制体**：没有攻击/瞄准逻辑，没有 `TrapDefinition`，没有放进任何场景。
- 中间态全部在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\`：`build_throat_lamp.py`（唯一建模脚本）、`ThroatLamp.blend`、`ThroatLamp.fbx`、`previews\`（6 张 Cycles 图）、`unity-previews\`（5 张 URP 图）、`validation_report.json`、`material_parameters.json`、`backups\<时间戳>\`。定稿资源：`Assets/Models/ThroatLamp/ThroatLamp.fbx`、`Assets/Models/ThroatLamp/Materials/TL_*.mat`（8 个）、`Assets/Prefabs/ThroatLamp.prefab`。
- **坐标契约（关键，容易做错）**：天花板网格旋转来自 `CeilingTrapGridAuthoring.TryFit` 的 `LookRotation(-support.up, support.forward)`，即预制体**局部 +Z = 世界向下**；`TrapPlacementGrid.GetTrapWorldRotation` 对挂装面再乘 `definition.LocalRotation`。所以模型必须沿 **+Z 下垂**，Blender 侧因此**沿 −Y 建模**（`(bx,by,bz) → (bx, bz, −by)`）。按地面陷阱的习惯沿 −Y 出模会让装配横向伸出。接玩法时 `TrapDefinition.localRotation` 保持零即可。
- FBX 导出固定 `apply_scale_options="FBX_SCALE_ALL"`、`bake_space_transform=False`、`mesh_smooth_type="FACE"`、`axis_forward="-Z"`、`axis_up="Y"`；Blender 5.x 的 FBX 导出器**没有** `export_animations/export_cameras/export_lights` 参数，用了会直接 `TypeError`。
- 生成链只有一个入口 `Assets/Editor/Traps/ThroatLampAuthoring.cs`：`CreateAssetsBatch`（配置 `ModelImporter` + 生成材质 + 建预制体 + 探针；菜单 `Tools/塔防/扼喉之灯/配置导入并生成材质与预制体`）、`ProbePrefabBatch`、`RenderPreviewBatch`（**必须 `-WithGraphics`**，输出到桌面 `unity-previews\`，含两帧预热）。**先建材质再配置导入器**，否则 `AddRemap` 找不到材质、FBX 槽会退回内嵌 Standard（URP 下品红）。
- 预制体层级（生成器按名字前缀分组，**改名会断线**）：根 `ThroatLamp` → `Ceiling Mount`（`Mount_*`，z=0）/ `Yaw Pivot`（本地 z=0.075，`Yaw_*` `Yoke_*`）→ `Pitch Pivot`（本地 z=0.195，世界 z=0.270，`Head_*`）→ `Nozzle` 空节点（本地 z=0.130，世界 z=0.400，朝 +Z）。预制体**只有 Transform/MeshFilter/MeshRenderer 与两个空节点**：无 `TrapInstance`、无 Collider、无脚本，探针会断言这些为空。
- 尺寸与面数：72 个网格、9,616 三角面；包围盒 0.456（宽）× 0.410（下垂）× 0.456 m；安装板直径 0.456 m ≈ 2× 发射筒直径 0.20 m，符合设计稿比例。
- **发射口必须用开口圆环**：`build_throat_lamp.py` 的 `annulus()` 用 bmesh 建双层环（外壁/内壁/两端环面）。早期用实心 `cyl()` 时，最外那圈端面把约束环和白热核心整个遮住，预览只剩一块平板（本轮踩过）。沿 −Y 的正确层序：`Head_Nozzle_Rim`(0.104/0.086) → `Shoulder` → `Bowl`(0.086/0.064) → `Throat`(0.064/0.050) → `Head_Containment_Ring` torus(major 0.057) → `Head_Lens`(r 0.05，弱发光) → `Head_Plasma_Core`(r 0.017，白热)。
- 材质由 `ThroatLampAuthoring.Palette` 统一提供（改配色只改这里再重跑，**不要手改 `.mat`**）。Blender 与 Unity 的金属度/发光强度是**分别调过的两套数**：Unity 侧金属度 0.2–0.6、约束环发光 2.0、核心 5.5。原因：**URP 没有反射探针时金属几乎全黑**，早期 0.85 金属度在批处理预览里整机发黑；`RenderPreviewBatch` 另设 `RenderSettings.ambientMode = AmbientMode.Flat` 打底并在结束时恢复。
- 验收：Blender 侧 10 项结构断言 PASS + 6 张 Cycles 预览；Unity `6000.6.7f1` 批处理 `THROAT_LAMP_ASSETS_PASS`，探针 **24/24 PASS**（pivot 深度 0.075/0.270、Nozzle 世界 0.400 且 forward=(0,0,1)、72 个 renderer、8 个材质全 URP、无 Collider/Rigidbody/脚本/灯光相机、bounds minZ=0 maxZ=0.410），5 张 URP 预览目视确认无品红、发射口为橙红约束环 + 白热核心。日志：`%TEMP%\alpha-striker-unity\20261027-204405-throatlampauthoring-createassetsbatch.log`。
- 未做：攻击/瞄准/伤害、`TrapDefinition` 与 `TrapMountType.Ceiling` 接线、场景放置、PlayMode 验收、贴图与 UV（纯材质色块）、LOD。俯仰/水平旋转与等离子发光动画已在下一节补齐。

### 扼喉之灯：材质收尾与动画（2026-10-27）

- 材质收尾（`CreateOrUpdateMaterials` 内，改配色仍只改 `Palette`）：8 个 `TL_*.mat` 现在显式写 URP 表面开关——`_SpecularHighlights=1`、`_EnvironmentReflections=1`、禁用 `_SPECULARHIGHLIGHTS_OFF` / `_ENVIRONMENTREFLECTIONS_OFF`、`_Cull=Back`、`_AlphaClip=0`、`RenderType=Opaque`，等离子/镜片按玻璃金属读，不再像死板涂料。
- 动画由同一个生成器产出，资产在 `Assets/Models/ThroatLamp/Animations/`：`TL_IdleScan.anim`（6 s 循环）、`TL_Charge.anim`（1.4 s）、`TL_Discharge.anim`（0.9 s）、`ThroatLamp.controller`。**不要手改这些 `.anim` / `.controller`**：重跑 `CreateAssetsBatch` 会先 `ClearCurves` 再重建，控制器每次整份删除重建。
- 三条 clip 的曲线全部由编辑器按数学函数采样生成（`Sampled(length, f)`，默认 15 Hz，逐关键帧写入数值切线），不依赖 Unity 的自动切线策略（跨版本会变）。写曲线统一走 `AddCurve` / `AddEmission` / `AddLensScale`：
  - 旋转：`Transform.localEulerAnglesRaw.y`（yaw ±26° 扫视）、`.x`（pitch 4°±3.2° 点头、Discharge 时 −7° 后坐）。
  - 发光：`MeshRenderer.material._EmissionColor.r/g/b/a`（基准 约束环 2.0 / 核心 5.5 / 镜片 0.25；Charge 拉到 22 / 5.5 / 0.95，Discharge 再叠 `+12` / `+3` 指数闪光）。
  - 镜片呼吸：`m_LocalScale.x/y/z`（1.0↔1.12）。
- 控制器是**自播放循环**：`Idle →(exitTime 1.0, 0.12 s)→ Charge →(0.05 s)→ Discharge →(0.25 s)→ Idle`，默认态 `Idle`。另有 `Charge` / `Fire` 两个 Trigger 的 AnyState 转移留给后续玩法强制起爆；本轮没有任何脚本触发它们，接玩法时优先用这两个 Trigger。
- 预制体根新增唯一组件 `Animator`（`applyRootMotion=false`、`cullingMode=AlwaysAnimate`、`updateMode=Normal`），**仍然没有任何 MonoBehaviour**，`no_scripts` 探针依旧通过。
- 探针从 24 项扩到 36 项，新增 12 项动画断言：`animator_component` / `animator_controller` / `animator_no_root_motion` / `animator_always_animate` / `animation_clips`(3) / `animation_bindings_resolve`（每条 curve 的 path 必须能在预制体里解析，`MeshRenderer` 绑定还要真有 renderer）/ `yaw_animated`(>20°) / `pitch_animated`(>4°) / `emission_animated`(≥12 条) / `animation_states`(3) / `idle_loops` / `clip_lengths`。改层级名字会先在这几项炸掉。
- 动画姿态预览：`RenderAnimationPreviewBatch`（菜单 `Tools/塔防/扼喉之灯/渲染动画姿态预览（需图形）`，**必须 `-WithGraphics`**）按 clip 里的数值手工摆三个姿态（yaw ±26°、charge 三倍发光 + 镜片 1.10）渲染到 `unity-previews\anim\`。刻意不用 `AnimationMode` 采样：材质曲线在编辑期采样不可靠，手工摆姿态才能真看到发光变化。
- 验收：Unity `6000.6.7f1` 批处理 `THROAT_LAMP_ASSETS_PASS` + 探针 **36/36 PASS**、无编译错误无异常；静态 5 张与动画 3 张预览均目视确认（头部绕 X 左右摆、mount 不动、charge 帧白热核心与约束环明显变亮）。日志 `%TEMP%\alpha-striker-unity\20261027-210714-throatlampauthoring-createassetsbatch.log`、动画预览 `...\20261027-210742-throatlampauthoring-renderanimationpreviewbatch.log`；预览图 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\unity-previews\anim\`。
- 回滚点：改前把 `ThroatLamp.prefab` 与 `Materials\` 备份到 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\backups\anim-20261027-210639\`。
- 仍未验证：Animator 的真实运行（运行时是否生成材质实例、过渡混合手感）只有结构性断言，**未进 PlayMode**；也没接 `TrapDefinition` / 场景放置。
- 顺带修复（阻塞编译）：`Assets/Scripts/TowerDefense/Traps/RepairStationTrap.cs` 的 `IsBetter` 用了 Unity 6.7 已升级为错误的 `GetInstanceID()`，改用 `RuntimeHelpers.GetHashCode` 做稳定 tie-break。不修整个工程无法编译。

## 维修站（Repair Station）地面陷阱模型（2026-10-27）

- 依据桌面 `陷阱素材文件夹\RepairStation\维修站设计图.jpg` 与 `RepairStation_Design_v01.txt` 制作。初始交付只有模型；2026-10-27 已补充 URP 材质、Prefab、TrapDefinition 和四臂维修逻辑，接入说明见下节。
- 中间态全部在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\RepairStation\`：`build_repair_station.py`（唯一建模脚本，含材质/导出/统计）、`RepairStation.blend`、`RepairStation.fbx`、`render_previews.py`、`validate_repair_station.py`、5 张 Cycles 预览、`materials.json`（9 个材质的 PBR 参数，供后续建 URP 材质）、`HANDOFF.md`、`build_report.json`、`validation_report.json`。定稿模型：`Assets/Models/RepairStation/RepairStation.fbx`。
- 几何契约：整体 1.902 × 1.902 m（底座八边形 1.90，蓝饰带外凸 1 mm），静止高 1.2495 m，底面 z=0，原点在底座中心；朝前为 Blender -Y（Unity +Z）。34 网格 / 55,564 三角面 / 28,272 顶点 / 9 材质。
- 层级（名字即契约，改名会断层级）：`RepairStation` →（`Base`、`Housing`）与四条臂 `Arm_Front|Right|Back|Left`（空节点，绕 Z 转 0/90/180/270）→ `Shoulder_Yaw` → `Shoulder_Pitch` →（`ShoulderJoint`/`UpperArm`/`Cable_A`）→ `Elbow` →（`ElbowJoint`/`Forearm`/`Cable_B`）→ `Wrist` →（`Torch`、`WeldAxis`）。顶点已按枢轴原点烘进网格，枢轴局部位移归零，接动画直接给旋转即可。
- 四向同构是硬要求：四条臂网格数、臂心半径/高度、包围盒 90° 旋转关系都由校验断言，改一条臂要四臂一起改并重跑校验。
- 校验入口：`blender -b --factory-startup --python validate_repair_station.py`，会把 FBX 重新导入空场景跑 36 项断言，当前 36/36 PASS（尺寸、居中、贴地、四向同构、21 个枢轴、无非单位缩放/镜像、无退化三角面）。
- 预览：`render_previews.py` 出 `preview_three_quarter / front / top / arm_detail / deployed`；`deployed` 是临时旋转枢轴的展臂姿态，**不写回模型**，用来核对枢轴向。
- 踩过的坑：`prim_oct` 造的是实心八边形，用它做“细饰线/凹槽”会整面盖住下层（曾把底座顶面整片染蓝）；这类环形装饰要用 `prim_oct_ring`（八边形环），且环高只有几毫米时 bevel 必须给到 ≤0.001，否则 bevel 会压出退化三角面（校验会报 degenerate）。
- 后续仍未做：焊弧/火花/烟雾粒子与声音、主场景预放置、UV/贴图/LOD。现有陷阱血条直接读取统一 TrapInstance 血量，无需另加血量 UI。

### RepairStation 游戏接入（2026-10-27）

- 运行时：`Assets/Scripts/TowerDefense/Traps/RepairStationTrap.cs`；`TrapInstance.Repair(float)` 返回实际恢复值，拒绝非正数/NaN/无穷/已死亡，不触发 Damaged 或 Destroyed。每臂独立 CD=4 秒、每次 25 点，发现有效目标立即回血；换目标、组件开关不重置 CD。时间走 `Time.time` / `deltaTime`，暂停不触发首次维修，也不推进动作。
- 选靶：`TrapPlacementGeometry.TryGetGroundFootprint` / `FindSharedGroundSide` 使用网格占格矩形的世界共边，不用模型 AABB；同高度、跨网格、旋转网格均可，排除斜角、自身、墙面/天花板、未放置、禁用、已死亡、移出网格记录位置的对象和 `TrapPlacementPreview`。优先血量比例最低，再按距离、实例 ID 稳定决胜；共边最长的方向唯一归属，平手前/右/后/左，单站不会用两臂重复修同目标。
- 生成入口：`RepairStationAuthoring.CreateAssetsBatch`（菜单 `Tools/塔防/维修站/生成材质、Prefab 与陷阱定义`）；九种 URP/Lit 材质在 `Assets/Models/RepairStation/Materials/`，参数直接保留于生成器字典。最终资源为 `Assets/Resources/RepairStation.prefab` 与 `Assets/Resources/RepairStation.asset`，菜单自动加载；默认 40 金币、100 血、固定 2×2 米占格，走现有购买/出售链。重复生成保留资产 GUID，已有定义价格不覆盖。
- FBX 的 **实际 Unity 导入** 与初始交接坐标描述不同：空节点本地 Z 坐标翻转、祖先有 X=90°；生成器给 visual 额外 Y=180°，令 Front 朝 Unity +Z。保留原始四臂命名，按实际表面法线绑定前右后左索引；不要按名字数组直接认定 Unity 方向。Blender 参考角 yaw Z=-90 / pitch Y=-52 / elbow Y=-72 / wrist Y=55，对应导入关节本地 Z=-90 / Y=52 / Y=72 / Y=-55。
- 动作：0.3 秒展开 + 0.4 秒停留 + 0.3 秒收回，不缩放网格；枪口仅通过 MaterialPropertyBlock 在工作时显示已有青色自发光，无新增粒子/声音/IK。目标移走、禁用、售出或摧毁时动作复位；放置预览显式禁用维修组件，组件另有真实放置检查。
- 结构校验入口：`RepairStationAuthoring.ValidateBatch`；完整生成+图形预览：`RepairStationAuthoring.GenerateAndPreviewBatch`（运行器带 `-WithGraphics`），独立预览 `RenderPreviewBatch`。三张图、资源探针、购买维修出售集成报告在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\RepairStation\unity-previews\`，备份在同级 `unity-backup-20261027-210633\`。不修改主场景或 MapForge。
- 集成探针已验证：500 金币购买后剩 460，四个目标 40→65，3.99 秒仍 65，4 秒到 90，出售返 20 后 480；预览图已检查四臂工作姿态与 Blender 参考相符。
- 持久测试在 `Tests~/Editor/RepairStationTests.cs`，临时复制至 `Assets/Editor` 后以 `RunEnemyDamageResistanceTests.ps1 -Fixtures RepairStationTests` 执行。必须在 finally 移除临时源码与 `.meta` 再正常编译；Play Mode 测试可能让新版编辑器重序列化 TimeManager.asset，测试前备份并于结束后恢复该文件。
- 验收：Unity 6000.6.7f1 **17/17 PASS，0 失败、0 跳过**（含真实 Play Mode 暂停与恢复）；结果 `C:\Users\ASUS\Desktop\陷阱素材文件夹\RepairStation\unity-tests\20261027-211932-392\editmode-results.xml`。测试源码及 meta 已清理，TimeManager.asset 已还原；之后正常编译/资源校验日志 `unity-previews\final-compile.log`，无 C# 编译错误或方法异常。未做主场景人工键鼠验收或完整 Player 构建。

### 扼喉之灯游戏接入（2026-10-27，覆盖上方美术阶段的未接入说明）

- 生成入口仍为 `ThroatLampAuthoring.CreateAssetsBatch`：生成现有 `Assets/Prefabs/ThroatLamp.prefab`、新增 `Assets/Prefabs/ThroatLampPlasma.prefab` 和 `Assets/Resources/ThroatLamp.asset`。定义 ID=`throat-lamp`，天花板安装、固定 2×2 米占用、默认40金币；安装包围盒来自模型实际尺寸，模型保持原有0.456米宽度，不按占格放大。重复生成保留定义价格和玩法组件的 Inspector 数值。
- `ThroatLampTrap` 负责地面选敌、持续锁定、提前量瞄准及蓄能发射。复用 `MissileAimSolver` / `MissileVelocityTracker`；默认射程18米、弹速20米/秒、首次蓄能1.4秒、两次发射间隔4秒（包含后续蓄能）。目标失效/遮挡取消蓄能，不补发；预测点超出弹体射程时不发射。只允许安装法线朝向的0~85度锥内目标，飞行敌人不参与。
- 坐标：安装根局部+Z映射世界向下，运行时 yaw 绕局部Z、pitch绕局部X。`LateUpdate` 最终写入转轴，确保 Animator 不覆盖自动瞄准；保留原发光、镜片、位移后坐，无目标时原待机扫描。控制器不再自动循环攻击，仅 Charge/Fire 触发攻击，Discharge 自动回 Idle。运行时旋转覆盖原clip的旋转，安装板不动。
- `PlasmaProjectile` 冻结发射方向，逐帧扫掠比较场景障碍和地面敌人身体包围盒（无 Collider 时使用 renderer / 小型回退包围盒）。直接80点电伤害，命中点2米内其他地面敌人40点电伤害，不重复结算、不伤飞行敌人/玩家/陷阱、不附带控制；超出18米直接销毁。弹体模型和 TrailRenderer 引用 URP 材质。
- 菜单、购买、出售、血条沿用原流程。`TrapPlacementController` 显式禁用虚影的 `ThroatLampTrap`，组件自身也拒绝推进带 `TrapPlacementPreview` 的对象，防止预览开火。不改主场景或 MapForge。
- 探针已由“无脚本”改为检查 TrapInstance+ThroatLampTrap、炮口/Animator/弹体引用和2×2米天花板定义，**38/38 PASS**。图形预览入口 `ThroatLampAuthoring.RenderGameplayPreviewBatch`（运行器带 `-WithGraphics`），使用独立预览场景及运行时同一 `AimAt`，生成 `aim-and-charge.png` 与 `plasma-shot.png`，已检查朝向、材质和弹体可见性。
- 持久测试 `Tests~/Editor/ThroatLampTests.cs`，临时复制至 `Assets/Editor` 后跑 `RunEnemyDamageResistanceTests.ps1 -Fixtures ThroatLampTests`。**13/13 PASS，0失败、0跳过**，包括真实 Play Mode 购买扣40、占用与越界拒绝且不扣钱、Animator蓄能/放电、实际命中、血条近射线选靶、出售返20及释放占格；另覆盖3种安装朝向、4秒间隔、提前量/停止/转向、遮挡/失效/重选蓄能、虚影禁攻、超程预测、电抗性、范围边界、无碰撞体与高速扫掠。
- 验收产物统一在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\gameplay-validation\`，13项测试 XML 为 `tests\20261027-214103-149\editmode-results.xml`。临时测试源码与 `.meta` 已移至其 `test-staging\`；Play Mode 造成的 TimeManager 重序列化在结束后恢复。原 Authoring/Prefab/动画备份在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThroatLamp\backups\gameplay-20261027-213128\`。未做主场景人工键鼠验收或完整 Player 构建。

## 陷阱升级系统 · 第 1 步基线（2026-10-28）

- 计划：`docs/design/陷阱升级系统设计.md`（陷阱默认 1 级、最高 4 级，按 `TrapDefinition.TrapId` 共享等级，三级升四级选普通/分支方向）。第 1 步只做接入点核对，**未改功能代码**；完整基线记录在 `docs/design/陷阱升级系统-第1步基线.md`，计划各步骤已补「核对调整」。
- 代码基线 `main @ a7d82d7`（工作区干净），Unity `6000.6.7f1`。本次未启动 Unity、未编译、未跑测试。
- 七类正式陷阱的 `TrapId`：`auto_sentry_turret` / `ground-spike` / `dual_missile_launcher_loaded` / `flamethrower` / `betty7` / `throat-lamp` / `repair-station`。定义资产都在 `Assets/Resources/*.asset`（贝蒂7号 60 金币，其余 40），菜单 `Resources.LoadAll<TrapDefinition>("")` 只加载这里。
- **`auto_sentry_turret` 与 `dual_missile_launcher_loaded` 在 `Assets/TrapDefinitions/` 还有一份同名定义**，被 `SentryMachineGunTests`、`SentryTrapPrefabRepair`、`MissileLauncherTurretAuthoring`、`EconomyAcceptanceTests` 引用。升级配置以 `TrapId` 为键时要同时扫描两个目录并核对基础价格，不能只认 `Assets/Resources`。
- 血量口径：`TrapInstance.maxHealth`（序列化在预制体上，当前七类均为 100）就是「一级基础血量」；`TrapDefinition` 没有任何血量字段。`TrapInstance.Awake` 直接满血、`Repair` 以 `maxHealth` 封顶，升级改造要同时改这两处。
- **`Assets/Prefabs/DualMissileLauncher.prefab` 没有 `TrapInstance` 组件**，放置时由 `TrapPlacementGrid.TryPlaceTrap`（`TrapPlacementGrid.cs:776`）`AddComponent<TrapInstance>()` 补上，新放置实例的等级/满血逻辑必须覆盖这条分支。
- 伤害/维修的单点读取位置（升级只需在此乘倍率，不在弹体或状态里二次乘）：机枪 `AutoSentryTurret.FireAtTarget`（`damagePerShot` 12）；地刺 `GroundSpikeTrap.HasContact`（`damage` 40）；导弹 `MissileLauncherWeapon.LaunchOneMissile → ConfigureTuning`（`damagePerMissile` 45，溅射按 `damage × splashDamageRatio`）；喷火器 `FlamethrowerTrap.ApplyBurstDamage`（`directDamage` 20 + `FireStatusEffect.Ignite(dps)` 5）；贝蒂7号 `Betty7JumpMineTrap.DamageAround`（`damage` 55，需改为槽位在 `Arming → Launching` 采样）；扼喉之灯 `ThroatLampTrap.Advance → PlasmaProjectile.Initialize`（直击 80 / 溅射 40）；维修站 `RepairStationTrap.Tick → target.Repair(repairAmount)`（25）。
- **陷阱选择菜单现为 Canvas 预制体**：布局与卡片分别保存在 `Assets/Resources/UI/TrapSelectionMenu.prefab` / `TrapSelectionMenuCard.prefab`，由 `TrapSelectionMenuView` 绑定数据；54 张可编辑卡片组成 6×9 网格，保留 5 槽位、安装类别筛选、分页、详情和金币提示。`TrapSelectionMenuAuthoring.CreatePrefabIfMissing` 只创建缺失资产，只有显式 `RebuildPrefab` 才覆盖布局；缩略图生成入口 `GenerateMissingIcons` 只补缺失图片，`RegenerateAllIcons` 才覆盖。正式七类陷阱图标位于 `Assets/Models/TrapMenu/Icons/`，资源定义以 `TrapId` 共用同一 Sprite；`ceiling_test` 是 Resources 下的测试夹具，运行时目录不展示它。中文字体复用 `MenuChinese SDF`，EventSystem 复用现存对象并确保只使用 `InputSystemUIInputModule`。持久结构回归放在 `Tests~/Editor/TrapSelectionMenuCanvasTests.cs`，经济 UI 回归在 `EconomyUITests`；Unity 6000.6.7f1 预制体验证/生成器编译通过，结构与经济 UI 用例 **10/10 PASS**，含筛选、分页、卡片分配和清空。独立主场景投影枪集成用例在 N 键菜单步骤前因 Digit4 放置模式断言失败，故该用例未验证 N/Esc。1920×1080、1366×768、1280×720、2560×1080 预览及完整图标、日志、测试结果位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapSelectionMenu\`。
- 光标所有权判据只有 `TrapSelectionMenu.CursorOwned`（含关闭当帧）与 `GameStartMenu.CursorOwned`；新增弹窗的状态必须并入这两处，并同步检查 `FirstPersonController` 与 `FPSPackagePlayerMotion` 两份 `UpdateCursor`。
- 可复用的现成机制：`EconomyManager.SpendReservation.Commit` 已校验 `RunId`（换局后提交失败），`BeginRun` 是唯一新局边界；`ResetRuntimeState`（`SubsystemRegistration`）负责关闭域重载时清状态，升级状态也要在这里清。`TrapSaleService.RefundFor` 只按 `Cost × ratio` 计算，天然不含升级费用，无需改。
- 验证入口（本步未执行）：`Assets/Editor/Tests/RunEnemyDamageResistanceTests.ps1 -Fixtures <类名>`（临时 `UNITY_INCLUDE_TESTS`、无 `-quit`、必须查 XML 用例数）、`RunSentryMachineGunTests.ps1 -ExpectedCases 18`、`.agents/skills/alpha-striker-unity/scripts/run-unity-method.ps1`；持久测试放 `Tests~/Editor/`（已有 `Betty7JumpMineSlotTests`、`ThroatLampTests`、`RepairStationTests`）。

## 陷阱升级系统 · 第 2 步（2026-10-28）

- 规则核心：`Assets/Scripts/TowerDefense/Traps/TrapUpgradeState.cs`（1-4 级、None/Normal/Branch 方向、绝对倍率结构）、`TrapUpgradeCatalog.cs`（可空覆盖项；默认 1.00/1.25/1.50/2.00，维修量可独立覆盖；费用 ceil、至少 1 金币）、`TrapUpgradeService.cs`（按注入的 `Func<Guid>`/RunId 隔离 TrapId 状态，纯报价/状态转换与通知）。`GetQuote` 校验负放置价、同 TrapId 报价基础价冲突；`TryUpgrade` 防跨服务、换局、配置变化、重复报价和事件重入。四级分支需配置 `integrated` 且由调用者提供分支效果适配判定；没有适配器时不可用。
- 生产配置入口 `TrapUpgradeCatalogAuthoring.CreateDefaultIfMissing` 创建 `Assets/Resources/TrapUpgradeCatalog.asset`；若该资产已存在不会覆盖。`ValidateAll` 同时扫描 `Assets/Resources` 与 `Assets/TrapDefinitions`，重复 TrapId 仅允许基础放置价格一致。默认 catalog 含七类正式 TrapId。
- **范围边界：** 这是无扣款的规则核心，禁止把 `TryUpgrade` 直接暴露为正式付费升级入口；钱包新局通知/生命周期/安全扣款只在第 3 步接入。未接入菜单、`TrapInstance`、伤害、维修及战斗运行状态。菜单目前是用户修改中的 Canvas 预制体；后续仅增量改 `TrapSelectionMenuView` / `TrapSelectionMenuCardView`，不得覆盖预制体布局、卡片、字体和图标。
- 持久测试 `Tests~/Editor/TrapUpgradeRulesTests.cs`（49 个用例）；`Assets/Editor/Tests/RunTrapUpgradeRulesTests.ps1` 在运行时暂存 `TrapUpgradeRulesTests` 与 Canvas 结构回归类到 `Assets/Editor`，调用既有 `RunEnemyDamageResistanceTests.ps1` 并在 finally 清理源码及 `.meta`。Unity `6000.6.7f1` EditMode **51/51 PASS**（规则 49、Canvas 菜单 2），无跳过；XML `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step2\20261028-164319-622\editmode-results.xml`。日志确认两份定义目录均扫描通过。后续应先单独实施第 3 步支付与换局生命周期，再进入陷阱属性接入。

## 陷阱升级系统 · 第 3 步（2026-10-28）

- 付费入口：`TrapUpgradeRuntime.GetOrCreate()` 懒加载 Resources catalog 并绑定当前钱包；显式依赖可用 `TrapUpgradeService.ForWallet(wallet, catalog, branchAdapter)`，同钱包强制复用唯一服务，配置不一致会拒绝。该服务的 `TryUpgrade` 已付费；原 `new TrapUpgradeService(Func<Guid>, ...)` 仍是无副作用规则测试入口，正式玩法不可使用。
- 延迟确认：`TryReserveUpgrade(quote, out UpgradeReservation, out failure)` 预约可用余额，`Commit(out failure)` 重验 RunId、等级/方向、报价版本、价格、倍率、分支配置/效果可用性；`Dispose` 取消，重复提交无效。成功先静默提交钱包与等级，再刷新所有同 TrapId 场景实例，最后余额/`Upgraded` 通知。失败不扣款、不改等级；事件异常隔离，整个支付与新局通知期间拒绝重入升级。回调中换局会停止旧局通知。
- `EconomyManager.BeginRun` 新增 `RunStarted(Guid)`，在余额通知前同步清升级状态、取消旧预约并刷新仍存在（含 inactive）的陷阱，随后发 `RunReset(Guid)`。`SubsystemRegistration` 显式释放运行服务和钱包绑定，钱包销毁也会释放；正常波次不调用 BeginRun。
- `TrapInstance.UpgradeStateChanged(TrapInstance, TrapUpgradeState)` 仅是本步的刷新钩子，耐久/伤害/维修属性尚未应用，留待第 4 步。刷新查找场景实例，不依赖关闭 scene/domain reload 时可能为空的 ActiveTraps 集合；监听者间也核对 RunId，避免回调换局后收到旧状态。菜单与所有美术预制体保留当前用户修改。
- 持久用例 `Tests~/Editor/TrapUpgradePaymentTests.cs`；运行 `Assets/Editor/Tests/RunTrapUpgradeRulesTests.ps1 -IncludePayments` 自动暂存/清理 3 份测试源码和 `.meta`。Unity `6000.6.7f1` EditMode **92/92 PASS**（支付/生命周期 31、规则 49、钱包 10、Canvas 结构 2），无失败/跳过。XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step3\20261028-170058-808\editmode-results.xml`。关闭域/场景重载按 reset 方法与 surviving/inactive 实例的 EditMode 场景模拟验收，未做真实 PlayMode 菜单操作。下一步为第 4 步耐久与有效属性接口。
- 测试隔离后的正常 Unity 编译与 `TrapUpgradeCatalogAuthoring.ValidateAll` 通过：10 definitions / 8 TrapIds / one catalog，两份目录均检查，日志确认成功退出且无 C# 编译错误。日志 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step3\normal-compile.log`。

## 陷阱升级系统 · 第 4 步（2026-10-28）

- `TrapInstance.maxHealth` 仍保存一级基础血量；新增 `BaseMaxHealth`、有效 `MaxHealth`、只读等级/方向/倍率及伤害/维修换算接口。实例等级或倍率变化时按原血量比例调整当前血量；已摧毁实例保持 0。`Repair` 现在封顶到有效最大血量。
- 通过 `Awake`、`OnEnable` 和放置用 `Initialize` 同步本局状态；增加血量初始化标志，避免服务在场景对象 `Awake` 前刷新时把未初始化的 0 误认为摧毁。服务刷新直接传入其权威倍率；运行时懒加载会复用钱包已绑定的 service，保留显式 catalog 配置。
- **范围边界：** 本步只提供 `DamageMultiplier`、`RepairMultiplier`、`MaxHealthMultiplier`、`UpgradeMultipliers` 与 `GetEffectiveDamage(baseDamage)` / `GetEffectiveRepair(baseRepair)` 接口，供第 5/6/7 步读取。七类攻击/维修组件保持一级基值及原有结算逻辑，后续步骤再接入；本步不修改菜单、预制体、地图或模型。
- `Tests~/Editor/TrapUpgradeDurabilityTests.cs` 新增 19 个用例：七类 TrapId 的 1→4 级与同类共享/异类隔离、各级受伤比例、自定义一级血量、三项独立倍率、维修封顶、摧毁后不复活、换局降级、反复启停，以及真实 `TryPlaceTrap` 在预制体有/无 TrapInstance 两种分支的满血继承。`TrapUpgradePaymentTests` 另新增 3 个生命周期用例（现共 34）。运行 `Assets/Editor/Tests/RunTrapUpgradeRulesTests.ps1 -IncludeDurability`，Unity EditMode **114/114 PASS**（耐久 19、支付/实例 34、规则 49、钱包 10、Canvas 2），无失败/跳过；四份临时测试源码及 `.meta` 均已清理，持久源码留在 `Tests~/Editor/`。XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step4\20261028-174517-824\editmode-results.xml`。
- 测试清理后，正常 Unity 编译与 `TrapUpgradeCatalogAuthoring.ValidateAll` **通过**，日志确认方法完成且无 C# 编译错误/异常：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step4\normal-compile.log`。未做真实 PlayMode 菜单操作或完整 Player 构建。
- 辅助 `dotnet build C:\MapForge\.validation-build\UnityCompile.csproj` 未通过：其局部导入器编译缺失 `WallTrapGridAuthoring`（两处）和 `MaskedSoldierAuthoring` 类型；该工程不包含本步 TowerDefense 运行时代码。未扩修无关导入器，以后续成功的正式 Unity 编译为本步编译结论。

## 陷阱升级系统 · 第 5 步（2026-10-29）

- `AutoSentryTurret.FireAtTarget` 每发以一级 `damagePerShot` 调用所属 `TrapInstance.GetEffectiveDamage`；缺少 `TrapInstance` 时保留一级伤害。`GroundSpikeTrap.HasContact` 在 `hitThisAttack` 去重后的有效刺击处调用 `trap.GetEffectiveDamage(damage)`。两处均保留原有 `TrapDamageType`、抗性入口、目标筛选、攻击频率与状态机。
- `RepairStationTrap.Tick` 每臂调用 `target.Repair` 前以一级 `repairAmount` 调用 `self.GetEffectiveRepair`；不改写序列化基础值，不重置 `readyAt` 或动画动作。满血封顶、死亡拒绝、共边邻接、四臂独立冷却、目标优先级与暂停规则保持原样。
- 持久测试 `Tests~/Editor/TrapUpgradeCombatIntegrationTests.cs` 共 13 个用例，覆盖机枪/地刺一级与 1.25/1.5/2 倍倍率、同类 TrapId 共享、异类隔离、反复启停、机枪无 TrapInstance 兼容、维修站 25/31.25/37.5/50 点维修、独立维修覆盖、满血封顶、不复活、四臂选靶和升级不提前完成冷却。运行器新增 `-IncludeStep5`，执行时临时暂存并清理测试源码。
- `Assets/Editor/Tests/RunTrapUpgradeRulesTests.ps1 -IncludeStep5`（Unity `6000.6.7f1`）EditMode **127/127 PASS**，无失败/跳过；第 5 步 13、耐久 19、支付/实例 34、规则 49、钱包 10、Canvas 2。XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step5\20261029-215904-264\editmode-results.xml`。测试清理后 `TrapUpgradeCatalogAuthoring.ValidateAll` 正常 Unity 编译通过，日志：`C:\Users\ASUS\AppData\Local\Temp\alpha-striker-unity\20261029-220027-trapupgradecatalogauthoring-validateall.log`。
- 未进行真实 PlayMode 菜单操作或完整 Player 构建；第 6 步延迟/持续伤害接入仍待实施。

## Unity skill 文档更新（2026-10-29）

- `.agents/skills/alpha-striker-unity/SKILL.md` 与 `references/unity-editor.md` 已清理旧用户目录和固定 Unity 版本实例；执行版本以 `ProjectSettings/ProjectVersion.txt` 为准，辅助 `.csproj` 按其实际编入范围解释结果。
- 测试指南补充 `Tests~/Editor/` 持久测试、临时暂存 `.cs` 与 `.meta` 的清理、XML 用例数核对及测试后正常 Unity 编译；不把 `#if UNITY_INCLUDE_TESTS` 当作隔离。
- 新增 `references/trap-upgrades.md`，记录已完成的升级规则、付费预约、换局与有效生命接口，以及七类陷阱战斗属性仍待后续接入的边界。修改升级系统时先核对当前源码与本记忆中的最新阶段记录。
- 多文件 Plan 调整为不延迟首个最小文件写入；验收记录区分已通过、未执行和局部替代验证。

## 陷阱升级系统 · 第 6 步（2026-10-29）

- `MissileLauncherWeapon.LaunchOneMissile` 每发用 `TrapInstance.GetEffectiveDamage(damagePerMissile)` 写入 `MissileProjectile.ConfigureTuning`；放置可能在武器 Awake 后补 `TrapInstance`，因此发射时查找组件，无组件时保留一级行为。溅射仍只乘原 `splashDamageRatio`，在途弹体不读取新等级。
- `FlamethrowerTrap.ApplyBurstDamage` 对每个新命中的目标分别采样有效直伤与燃烧 DPS，再调用原有 Fire 分类入口及 `FireStatusEffect.Ignite`；已施加燃烧保持其 DPS，后续重新点燃沿用「刷新时长 + 取较高 DPS」。升级不清空本轮命中去重集合或重启喷射。
- `Betty7JumpMineTrap.MineSlot.LaunchDamage` 在每槽 `Arming → Launching` 以一级 `damage` 采样有效伤害；`Detonate → DamageAround(center, launchDamage)` 只读该快照。每次升空同时重置该槽 `DamageApplied`，修复原先槽位装填后再次起爆被旧去重标记阻止伤害的问题。升级不调用 `ResetToReady`，不改变各槽进度；下一次升空重新采样。
- `ThroatLampTrap.Advance` 在实际发射时分别采样一级 `directDamage` / `splashDamage` 后写入 `PlasmaProjectile.Initialize`；升级不重启蓄能，旧弹保持采样值。弹体保持原有地面筛选、遮挡、无 Collider 结算、电抗性与直击目标不重复溅射逻辑。
- 新增持久夹具 `Tests~/Editor/TrapUpgradeDelayedDamageTests.cs`（21 例）。`RunTrapUpgradeRulesTests.ps1 -IncludeStep6` 暂存前五步测试、本步测试及 `Betty7JumpMineSlotTests`，并运行既有 `MissileLauncherWeaponTests` / `FireStatusEffectTests`，finally 清理暂存源码及 `.meta`。Unity EditMode **180/180 PASS，0 失败、0 跳过**：本步 21、贝蒂 13、导弹 13、燃烧 6、前五步 127。报告与实际 Unity 版本见 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step6\20261029-221033-883\summary.json`，XML 在同目录 `editmode-results.xml`。
- 已确认 7 份临时测试源码及其 `.meta` 清理完成；随后正常 Unity 编译与 `TrapUpgradeCatalogAuthoring.ValidateAll` 通过，无 C# 编译错误或方法异常，日志归档 `C:\Users\ASUS\Desktop\陷阱素材文件夹\TrapUpgradeSystem\step6\normal-compile.log`。未进行真实 PlayMode 人工键鼠操作或完整 Player 构建。本步完成七类陷阱普通伤害/维修倍率接入；第 7 步菜单升级及之后步骤仍待实施。升级 skill 参考中的「战斗属性待接入」属于第 4 步历史边界，以本节及当前代码为准。

## 飓风无人机 Hurricane Drone（2026-10-30 新增）

- 资产：`Assets/Models/HurricaneDrone/HurricaneDrone.fbx`（骨骼 + 4 段动画）、`Assets/Models/HurricaneDrone/Materials/M_HD_*.mat`（8 个 URP Lit）、`Assets/Animations/HurricaneDrone/HurricaneDrone.controller`、`Assets/Prefabs/HurricaneDrone.prefab`。尺寸 7.70 x 7.70 x 2.36 m，5662 顶点 / 8 材质槽 / 1 蒙皮网格。
- 骨骼：`Root -> Body -> (Fan_FL/Fan_FR/Fan_BL/Fan_BR, Gun_Yaw -> Gun_Pitch)`；`Muzzle` 空物体挂在 `Gun_Pitch` 下，本地位置 (0,-1.18,2.42)。Blender 里机头朝 -Y，导出后 Unity 机头朝 +Z。
- 动画：`HD_Hover` 1.97s 循环 / `HD_FlyForward` 1.30s 循环 / `HD_BankTurn` 1.57s 循环 / `HD_Attack` 2.97s 单次。开火用**导入设置里的动画事件** `OnGunFire`（0.73/0.87/1.00/1.53/1.67/1.80s），不是场景里手挂的，重新生成预制体不会丢。
- 生成链：Blender 脚本 `C:\Users\ASUS\Desktop\陷阱素材文件夹\HurricaneDrone\build_drone_v3.py` -> `HurricaneDroneAuthoring.CreateAll`（材质/导入设置/控制器/预制体，幂等）。菜单 `Tools/塔防/生成飓风无人机预制体`、`Tools/塔防/校验飓风无人机预制体`、`Tools/塔防/预览飓风无人机`。
- 运行时：`Assets/Scripts/TowerDefense/Enemies/HurricaneDroneUnit.cs` **只管动画状态机**（Hover/FlyForward/BankTurn/Attack + ShotFired 事件），不含位移、选靶、伤害。飞行控制/伤害结算/血量是留给程序员的部分，规格见 `docs/systems/HURRICANE_DRONE_HANDOFF.md`。
- 两个已知坑：① `HD_Attack` 的 clip.length 被报成 5.34s（曲线数据其实只到 2.97s，FBX take 尾部有静止），`HurricaneDroneUnit.attackClipSeconds` 按 2.97s 计时收尾，别改成等 Animator 播完；② **本工程 batchmode 离屏渲染只出背景色** —— `Camera.Render()` 与 `RenderPipeline.SubmitRenderRequest` 都一样，现成的 `MissileLauncherTurretPreview` 同样如此，所以自动化视觉验收走 Blender 预览图，不要在 Unity 批处理里等截图。
- 已知坑③ **`Animator.HasState` 在拆机时刻恒为 false**（2026-10-30 实测）：无人机在攻击态被 `Destroy`/`SetActive(false)` 时，`HurricaneDroneEnemy.OnDisable → HurricaneDroneUnit.StopAttack` 会在 Animator 已被禁用之后才跑到（`[DefaultExecutionOrder(-5)]` 让脚本的 OnDisable 排在默认顺序组件之后），此时 `HasState(0, HD_Hover)` 返回 false，虽然控制器里那条状态明明存在，于是打出「Animator 里没有状态 HD_Hover」的假警告。实测数据：激活实例 `hasHover=True / hasFly=True / hasAttack=True`，`SetActive(false)` 之后同一个 Animator 引用 `HasState=False`。`HurricaneDroneUnit.ApplyMode` 现在缓存已验证过的状态（`knownStates`）并在 `!animator.isActiveAndEnabled` 时直接跳过，缺失提示也按状态去重（`warnedMissingStates`），所以拆机时不再刷警告；真缺状态时仍会报一次并带上控制器名（用 `AC_W_MGX5` 换控制器实测：两个缺失状态各报 1 次，第三次同一状态静默）。
- Blender 5.2 相关：`Action` 不再直接暴露 `fcurves`（改插值要走 `preferences.edit.keyframe_new_interpolation_type`）；`bake_anim_use_all_actions=True` 实测导不出任何 take，必须用 NLA 轨道导出；join 时要先建一个原点处的空对象当目标，否则会继承第一个部件的旋转/非等比缩放。
- XM777 特效接入（2026-10-30）：新增 `Assets/Scripts/TowerDefense/Traps/XM777VfxPlayback.cs`，由 `XM777Trap.FireAt` 在实际炮口触发 `muzzleEffectPrefab`，由 `Detonate` 在预测落点触发 `impactEffectPrefab`；特效播放完成后自动销毁，放置预览因 `XM777Trap.enabled = false` 不会触发。伤害、待命中记录、3 秒射击间隔和目标筛选未改。
- 特效生成器为 `Assets/Editor/Traps/XM777VfxAuthoring.cs`，菜单 `Tools/塔防/生成 XM777 特效预制体`；正式资源在 `Assets/Prefabs/Effects/XM777_Muzzle.prefab`、`XM777_Impact.prefab`，含火焰、烟雾与水平冲击波环。`XM777TrapAuthoring.CreateAssets` 会先生成/刷新特效并把两个预制体引用写入 `Assets/Prefabs/XM777.prefab`。
- XM777 特效中间验证目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\vfx\`；EditMode 回归 `42/42 PASS`，XML：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\vfx\tests\20261030-193839-918\editmode-results.xml`。最终接线校验日志：`C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\vfx\normal-validation-final.log`，输出 `XM777_PRESENTATION_PASS`。未进行主场景人工 PlayMode 操作验收。

- XM777 target selection fix (2026-10-31): retain the locked living target except when it moves inside MinimumRange; then search again for the nearest visible ground enemy in artillery range. Regression ReplacesTooCloseTargetWithAnotherEnemyInArtilleryRange passed. The XM777 suite ran 52/53; the remaining failure was GeneratedEffectsAndXm777PrefabReferencesAreWired (impact reference expected XM777_Impact, actual Explosion1).

### XM777 特效预制体引用归一（2026-10-31）

- 历史症状：`GeneratedEffectsAndXm777PrefabReferencesAreWired` 曾报告预制体冲击特效与生成器期望不一致。此处描述的是 2026-10-31 的状态，外部素材现已弃用并从项目移除。
- 当时的临时处理曾优先选择外部爆炸预制体，并以项目自有 `XM777_Impact` 作为回退。当前版本改用自包含的 `XM777_Impact`，不依赖外部包。
- 三处统一走该入口：`XM777TrapAuthoring.CreateAssets`（写入预制体）、`XM777TrapAuthoring.ValidatePresentationBatch`（校验并输出双方名字，引用过期时直接提示重建）、`Tests~/Editor/XM777TrapTests.cs` 的 `GeneratedEffectsAndXm777PrefabReferencesAreWired`（同时断言生成兜底物仍有 4 个 ParticleSystem + `Ground Shockwave`）。
- 当时运行时支持外部预制体的生命周期计算；该兼容分支已不再对应当前游戏资源状态。
- 验证（Unity `6000.6.7f1`）：`RunXM777TrapTests.ps1` **53/53 PASS**，XML `C:\Users\ASUS\Desktop\陷阱素材文件夹\XM777\effect-ref-fix-20261031\tests\20261031-120755-511\editmode-results.xml`（此前 52/53 的唯一失败项已通过）；随后 `XM777TrapAuthoring.ValidatePresentationBatch` 输出 `XM777_PRESENTATION_PASS`，无编译错误或异常。测试源码仍只留 `Tests~`，`Assets/Editor/XM777TrapTests.cs` 与 `.meta` 已由 runner 清除。
- 当时重建的预制体引用外部 `Explosion1`。该结论已由 2026-12-09 的自包含资源状态取代。历史验证结果仅记录当时的验收情况。

### 基于场景切换的地图选择（2026-10-31）

- `Assets/Scripts/FPS/MapSceneCatalog.cs` 从启用的 Build Settings 场景生成地图列表，使用场景文件名作为显示名；新增地图只需加入 `EditorBuildSettings`。
- `GameStartMenu` 增加地图选择状态。选择地图只更新当前 build index；确认开始时，当前场景直接关闭菜单，其他场景使用 `SceneManager.LoadSceneAsync` 单场景切换。
- 通过一次性 `skipMenuOnNextSceneLoad` 标志让目标场景加载后跳过首屏菜单，避免切图后重复弹出开始菜单；按 Escape 仍可重新打开菜单。
- `GameStartMenuView` 和 `GameStartMenuAuthoring` 同步生成/验证主菜单、地图页和设置页；菜单回归测试记录在 `Assets/Editor/GameStartMenuPlayModeTests.cs`，目录测试记录在 `Tests~/Editor/MapSceneCatalogTests.cs`。
- 验证：`GameStartMenuAuthoring.GenerateAndValidate` 成功；`RunGameStartMenuPlayModeTests.ps1` 通过 1/1。当前只验证已有单场景，尚未添加第二张地图做真实跨场景 PlayMode 验收。

### 哨戒机枪四级密集阵分支（2026-10-31）

- 新增 `Assets/Scripts/TowerDefense/Traps/PhalanxAutoCannon.cs`：50 m 射程、空中优先、无空中目标时选地面目标，50 发/秒，基础单发伤害 0.5，命中使用 `TrapDamageType.Bullet`。
- 新增 `Assets/Scripts/TowerDefense/Traps/SentryPhalanxBranchAdapter.cs`：保留原 `TrapInstance`，监听升级状态，在 `auto_sentry_turret` 四级 `phalanx` 分支原地切换哨戒逻辑、密集阵视觉和 `PhalanxTurretRig`。
- `Assets/Resources/TrapUpgradeCatalog.asset` 已加入集成分支 `phalanx`，默认四级分支价格为基础价格的 1.5 倍；`TrapUpgradeRuntime` 注册分支效果适配器。
- `Assets/Prefabs/AutoSentryTurret.prefab` 的分支适配器从 `Resources/PhalanxVisual` 实例化分支外观，原 `TrapInstance` 持续拥有占格和耐久。
- 分支、选卡和转向回归源码位于 `Tests~/Editor`。用 `RunEnemyDamageResistanceTests.ps1 -Fixtures SentryPhalanxMenuRegressionTests,SentryPhalanxBranchTests,PhalanxTurretRigTests` 暂存并运行 EditMode 回归。
### XM777 四级 RG777「雷锤」分支（2026-10-31）

- `Assets/Scripts/TowerDefense/Traps/RG777BranchAdapter.cs` 注册 `xm777/rg777` 分支并在原陷阱实例上切换模型；`TrapInstance`、陷阱等级/血量和 `XM777Trap` 的待命中炮弹均保留。离开分支时恢复 XM777 原显示与瞄准 rig。
- `Assets/Editor/Traps/RG777BranchAuthoring.cs` 生成 `Assets/Resources/RG777Visual.prefab`，配置 `Assets/Resources/TrapUpgradeCatalog.asset` 的四级分支，并给 `Assets/Prefabs/XM777.prefab` 挂接分支适配器。之后重建 XM777 时会自动保留这条接线。
- RG777 参数由 `XM777Trap` 按已提交的分支状态切换：水平射程 5–200 m、炮管仰角线性 0–30°、发射间隔 2 秒；单发基础伤害固定为 `BaseExplosionDamage * 5`（XM777 一级状态 45 × 5 = 225），发射时写入待命中记录。
- `Assets/Editor/Traps/RG777MaterialAuthoring.cs` 将 RG777 FBX 的 9 个材质槽绑定至 `Assets/Models/RG777/Materials/` 下 URP/Lit 材质；`RG777TrapPreview` 从最终分支预制体输出四视图至 `C:\Users\ASUS\Desktop\陷阱素材文件夹\RG777\integration\preview\`。
- 验证：项目 Unity `6000.6.7f1`，`RunXM777TrapTests.ps1` **63/63 PASS**（含 RG777 射程、角度、冷却、伤害与升级时冷却切换用例）；`RG777BranchAuthoring.ValidateIntegrationBatch` 校验完整升级目录、XM777 特效引用、RG777 rig 和 URP 材质，并实际验证分支模型切换/恢复；`RG777TrapPreview.RenderPreviewBatch -WithGraphics` 成功。未执行主场景人工 PlayMode 验收或完整 Player 构建。

## 双层设施地图场景（2026-11-16）

- 新场景 `Assets/Scenes/DOUBLE_LAYER_FACILITY.unity` 已加入 `EditorBuildSettings`，通过既有 `MapSceneCatalog` 在地图选择页显示；原 `THREE_ROUTE_MERGE_MAP` 场景保持不变。
- 地图源快照：`Assets/Editor/MapForge/MapSources/double-layer-facility.json`，与 `C:\MapForge\wwwroot\examples\double-layer-facility.json` 内容一致。位于 Editor 目录，避免作为运行时资源打包。原 JSON 中的 Unity 玩法映射保留，生成时仅在内存中过滤。
- 生成器 `Assets/Editor/Facility/DoubleLayerFacilityAuthoring.cs`，菜单 `MapForge/Build Double Layer Facility (Geometry Only)` / 批处理 `DoubleLayerFacilityAuthoring.Build`。复用 `MapForgeSceneOrganization.Create` 的层级、图元尺寸、碰撞和材质导入，不走默认导入器的波次/网格生成；重建已有目标场景前备份至桌面 `DoubleLayerFacility/backup/<时间戳>`。
- 本阶段只含地图几何、碰撞、光照和玩家出生相机；隐藏 spawnpoints/pathnodes 编辑辅助标记，过滤 EnemyCore、EnemySpawnPoint、MapForgePathNode、触发器、NavMesh 及陷阱网格映射。红色核心保留为装饰。暂未实现陷阱、怪物寻路网格或刷怪。
- 玩家沿用 `FirstPersonPlayerBootstrap` / `Resources/FPSPlayer`。出生相机 `(0,1.7,-32)` 朝 +Z，启动时落地到一层；保留全部原始楼梯几何，添加两条不可见 BoxCollider 斜坡来跨越 0.4 m 台阶，连接 y=0 与 y=6.4 的二层楼板。12 盏无阴影点光源补足一层室内光照。
- 校验 `DoubleLayerFacilityAuthoring.ValidateSavedScene`：194 个 MapForge 对象、188 个 Renderer、190 个 Collider（含禁用的辅助几何碰撞器）；出生净空、楼梯表面高度、地图列表注册、无玩法组件通过。使用 FPSPlayer 真实 CharacterController 的尺寸、stepOffset/slopeLimit/skinWidth，在编辑器内模拟 Move，上下两侧楼梯均通过 `FACILITY_STAIRS_PASS`；临时探针在 finally 销毁，不写入场景。
- Unity 按 `ProjectVersion.txt` 选择已安装版本，本次为 6000.6.9f1。Build 与 Validate/RenderPreview 正常完成，无 C# 编译错误或方法异常。验证为编辑器碰撞探针及离屏渲染，未做人工 PlayMode 操作、跨场景菜单操作或完整 Player 构建。
- 预览入口 `DoubleLayerFacilityAuthoring.RenderPreview`（批处理带 `-WithGraphics`）。预览与日志：`C:\Users\ASUS\Desktop\陷阱素材文件夹\DoubleLayerFacility\`，含 `01-overview.png`、`02-ground-floor.png`、`03-upper-floor.png`、`04-stairs.png`。场景重建使用专用入口；普通全量导入或 MapForge 实时同步不应用本阶段的玩法过滤与楼梯补充。

## 陷阱范围伤害敌人类别选项（2026-12-03）

- `TrapDefinition` 的 `SplashAffectsGround` / `SplashAffectsFlying` 控制陷阱溅射目标类别，缺少字段的旧定义和没有定义的试验实例均默认只伤害地面敌人。`TrapSplashTargetFilter` 根据 `EnemyInstance.MonsterType` 并回退到 `MonsterPathFollower.IsFlying` 统一判定。双联防空导弹的两个定义副本与预制体生成器显式配置为地面关闭、空中开启。
- 喉灯等离子弹、贝蒂跳雷和 XM777（含 RG777 分支）的溅射默认只伤害地面敌人。喉灯的索敌和直击也检查飞行移动模式。防空 `MissileProjectile` 的范围伤害固定只结算空中敌人，直击仍由原目标命中逻辑处理。回归覆盖见 `Tests~/Editor/MissileLauncherWeaponTests.cs` 的超程爆炸用例。
## 贝蒂七号模型、部署与空爆（2026-12-05）

- 正式模型在 `Assets/Models/Betty7/`。四颗编号弹舱、四块护板和中央探头独立分件。三张 2K 图集分别保存底色、法线和金属度/光滑度。选卡图标取自正式预制体。
- 桌面 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Betty7\FieldUnit\` 保存贴图脚本 `paint.py`、建模脚本 `field_unit.py`、Blender 源、旧资源备份和实机动图。更新 FBX 和贴图后用图形模式执行 `Betty7TrapAuthoring.BuildAndPreview`，可同时重建预制体、空爆、图标和维修接触点。
- `Betty7JumpMineTrap` 的护板与镜头跟随购买部署进度；放置预览固定为收拢姿态。被选中的弹舱将周边灯改为琥珀色，在原有逐槽状态机的起爆点生成 `Assets/Resources/Betty7Burst.prefab`。独立特效包含五组粒子和短时点光源。
- 13 项逐槽回归和 1 项进入 Play Mode 的购买、部署、空爆验证均通过。实测地面外廓 1.97 × 1.97 m，单次起爆使地面目标生命从 100 降至 45。测试源码与 meta 已移出 Assets。


## FW-19 墙面火焰喷射器（2026-12-05）

- 正式预制体为 `Assets/Resources/Flamethrower.prefab`。Unity 实测安装外廓为 1.82 × 1.69 × 0.79 米，底板贴在 2×2 墙面格的安装面上。四个网格共用一套 2K 底色、法线和金属度/光滑度图集。
- 模型分为 WallSlab、ShieldA、ShieldB、BarrelSlide。FlamethrowerTrap 将一秒部署进度映射到左右护板与喷头，Flame Origin 同步跟随。TrapPlacementController 对放置预览应用收拢姿态并停用攻击。
- 运行时从喷口到攻击盒远端计算火流长度，焰心和外焰使用同一张十六帧图集。停喷后已发射粒子继续运动，冷却烟从喷口升起。
- 桌面制作目录为 `C:\Users\ASUS\Desktop\陷阱素材文件夹\Flamethrower\FW19\`。依次运行 paint.py、Blender build.py，将定稿 FBX 和四张 PNG 复制至 Assets/Models/Flamethrower，然后用图形模式执行 FlamethrowerModelAuthoring.BuildAndPreview，重建预制体、材质和选卡图标。
- 隔离 Play Mode 从放置预览进入付费购买，验证护板先行、喷头前伸 0.30 米、部署期间目标满血、喷射和余焰；目标最终 100→75。放置、时序、范围和反馈共 426 项断言通过。实机动画为 FW19-deployment-and-fire.gif，测试探针保存在桌面制作目录。
## 怪物受击特效（2026-12-07）

- `EnemyHealth.Hit Effect Type` 默认 `None`。雷鸣工厂的蒙面突击兵与裂颚猎犬配置为 `Blood`，飓风与短矛无人机配置为 `ElectricSparks`。对应 Authoring 重建时写入同一配置。
- 正式特效预制体为 `Assets/Resources/EnemyHitImpacts/BloodImpact.prefab` 与 `ElectricImpact.prefab`。四张透明贴图和 URP 粒子材质位于 `Assets/Models/EnemyHitImpacts/`。血液叠加扇形血膜与受重力影响的液滴，电击叠加蓝白接触电弧与金属火星。在 Unity 检视器里调整各层。
- 实际扣血时由 `EnemyHitImpactFx` 实例化独立预制体。玩家射线命中使用接触点和法线，其他伤害优先使用敌人根碰撞体中心。致命命中可继续播放，实例在 1.2 秒回收。旧的运行时粒子和材质生成已删除。
- 隔离 Play Mode 通过 17 项检查，覆盖两套正式特效的纹理与发射层、四种正式怪物配置、射线命中位置与朝向、零伤害、关闭选项和致命受击回收。逐帧预览、生成源图、预制体备份与已移出的探针源码保存在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyHitImpacts/`。

## 2026-12-13 雷鸣工厂 TF-04 榴弹发射声光

- `TF04FoundryBossAuthoring.BuildPrefab` 通过 `TF04GrenadeEffectsAuthoring.Attach` 接入 `RemoteStation_40mmMuzzle`。`TF04GrenadeLauncherEffects.Fire()` 播放炮口火光、推进剂烟、40 mm 黄铜弹壳抛射与发射声；`TF04BrassSound` 过滤 Boss 自身并处理弹壳回弹、金属声。`Explode(position, normal)` 播放爆炸火球、滚烟、灼热碎片、压力波、闪光和低频爆炸声。Play Mode 组件菜单可预览完整发射与爆炸。
- 独立资源 `Assets/Models/ThunderFoundryBoss/TF04GrenadeShot.prefab`、`TF04GrenadeExplosion.prefab` 与四段 48 kHz WAV。音效生成源和构建日志在 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\GrenadeLauncher\`。最终音效在 Unity `6000.6.12f1` 下导入并由 Boss 预制体生成入口验证通过。
- `Fire()` 与 `Explode()` 提供动画事件/后续攻击逻辑调用点；本任务没有新增 Boss 榴弹伤害或飞行弹道逻辑，也未进行人工 Play Mode 画面验收。

## 2026-12-13 雷鸣工厂 TF-04 迫击炮声光

- `TF04FoundryBossAuthoring.BuildPrefab` 通过 `TF04MortarEffectsAuthoring.Attach` 接入 `BossMortar_RecessedTube_L/R` 炮口。`TF04MortarEffects.FireLeft/FireRight(target)` 播放炮口焰、推进剂烟、压力波与发射声，并生成带钢制弹体、尾烟和空间飞行啸声的迫击炮弹。弹体以 38 m/s 飞向目标，抛物线高度 12 米，抵达后播放高爆弹火球、滚烟、热碎片、压力波与爆炸声。`Explode(position, normal)` 可供后续攻击逻辑直接调用；本阶段未添加伤害、索敌或自动射击时序。
- 资源为 `Assets/Models/ThunderFoundryBoss/TF04MortarMuzzle.prefab`、`TF04MortarRound.prefab`、`TF04MortarExplosion.prefab` 和三段 48 kHz WAV。独立重建菜单为「Tools/塔防/重建 TF-04 迫击炮特效资源」，预览菜单为「Tools/塔防/渲染 TF-04 迫击炮特效预览」。
- 音效为原创程序合成的发射、弹体飞行啸声与爆炸 WAV，生成源、日志和 Unity 渲染预览位于 `C:\Users\ASUS\Desktop\陷阱素材文件夹\ThunderFoundryBoss\MortarEffects\`。Unity 6000.6.12f1 下生成首领预制体与预览通过，尚未进行人工 Play Mode 音画验收。
## 2026-12-13 机械蜘蛛炮兵型游戏接入

- `Assets/Editor/Enemies/MechanicalSpiderAuthoring.cs` 增加炮兵预制体生成入口，使用 `Assets/Models/ArtillerySpider/ArtillerySpider.fbx` 生成 `Assets/Resources/ArtillerySpider.prefab`，并把 `Cannon_57mm_Turret` 绑定到远程攻击组件。普通机械蜘蛛生成路径保持可用。
- `Assets/Scripts/TowerDefense/Enemies/ArtillerySpiderCombat.cs` 负责炮兵索敌与攻击：20 米内选择玩家或可被敌人攻击的陷阱，命中点 0.75 米内造成 2 点范围伤害，开火冷却 2 秒。开火停步 0.35 秒后，5 米外在冷却期间继续沿任务路线前进；进入 5 米后持续停步并按冷却射击。
- `DoubleLayerFacilityAuthoring.Gameplay.cs` 将设施波次中原机械蜘蛛入口改为炮兵预制体；`MechanicalSpiderAuthoring.BuildAndIntegrateArtillery` 重建预制体和雷鸣工厂波次。
- Unity 6000.6.12f1 批处理生成与 `DoubleLayerFacilityAuthoring.UpdateFacilityWaves` 场景验证通过，场景波次 YAML 已引用炮兵资源。未执行人工 Play Mode 战斗验收。
## 2026-12-14 TF-04 Boss 登场电影镜头与控制冻结

- `TF04BossEntranceCinematic` 新增独立电影摄像机，按停电远景、外围弹道打击、巡航导弹跟拍、迫击炮、烟幕显形、飓风编队、首领推进、遥控站扫描、右前足砸地和电磁炮充能组织全流程；详细分镜见 `docs/level/TF04_BOSS_ENTRANCE_STORYBOARD.md`。
- `BossEntranceCinematicState.IsPlaying` 为全局控制门。演出期屏蔽第一人称/无人机输入并停用玩家移动、射击与无人机飞行脚本。演出期暂停所有活动陷阱实例上的行为脚本，结束或演出组件销毁时按原状态恢复；摄像机和音频监听也按原启用状态恢复。
- Boss 登场演出期间禁用场景内所有 Canvas，包括演出期间新建的 Canvas；演出正常结束、组件禁用或销毁时，按各 Canvas 原启用状态恢复。
- 首领在无人机揭示后沿既有任务路线前进一小段，再展示遥控站与砸地。导弹、烟幕、裂纹和无人机编队仍由运行时代码生成。
- Unity `6000.6.12f1` 批处理脚本编译成功，未运行测试或 Play Mode。逐镜头手绘板、云层遮月动画、专用重型机械环境音和实机预览视频仍待后续制作；构图、镜头时长与特效密度需要实机确认。
## 2026-12-15 TF-04 Boss 烟雾弹投放表现

- TF04SmokeGrenadeEffects 接入 TF-04 首领预制体生成器，按默认 24 秒间隔交替从主炮塔两侧的 BowSmoke_L/R 发射。抛物线烟雾弹落在首领前方地面后生成持续约 17 秒的扩散灰烟。释放、发射和落地分别复用 TF04GrenadeAction.wav、TF04GrenadeReport.wav、TF04GrenadeCaseClink.wav，烟雾复用 AirburstSoot.mat。FireLeft / FireRight 可供后续战斗逻辑手动触发。当前只表现烟幕，不改变伤害或敌我遮挡规则。
- TF04FoundryBossAuthoring.BuildPrefab 使用项目记录的 Unity 6000.6.12f1 成功编译并重建 TF04FoundryBoss.prefab。未进行人工 Play Mode 观感验收，烟幕范围、间隔和音量仍可在组件 Inspector 调整。

## 2026-12-15 RedMantle 接入

- 新增 `Assets/Scripts/TowerDefense/Enemies/RedMantleStateMachine.cs`：小跑（默认）→ 贴身左右挥刀（自动交替）→ 玩家进入前方 10m / 60° 半角扇形累计 2s 后停步双刀前摇 2s → 以 2 倍小跑速度沿 `MonsterPathFollower.PathGrid` 追击并跳斩，追击超过 10s 或玩家离开通行网格/死亡时回小跑并进入 5s 锁定冷却。动作通过 `Animator` / `Animation` 触发器和 `StateChanged`、`AnimationRequested`、`MeleeSwingStarted`、`MeleeHit`、`JumpSlashStarted`、`JumpSlashImpact` 预留，未制作实际动作资源。
- `MonsterSpeciesCatalog.RedMantle` 当前暂定生命 180、攻击 18、间隔 1.2s、小跑 2.5m/s；`Assets/Editor/Enemies/RedMantleAuthoring.cs` 生成 `Assets/Resources/RedMantle.prefab`（复用 `Assets/Models/RedMantle/RM_Alloy.mat`）。`EnemySpawnPoint` 不再给 RedMantle 额外挂 `GroundEnemyCombat`。
- 雷鸣工厂 `DoubleLayerFacilityAuthoring.Gameplay.cs` 第 7 波中路混刷 1 只 RedMantle，并新增 `DoubleLayerFacilityAuthoring.UpdateFacilityRedMantleWave` 定向更新场景。Unity 6000.6.12f1 生成与校验通过，`RedMantleStateMachineTests` 5/5 通过（`C:\Users\ASUS\Desktop\陷阱素材文件夹\RedMantle\test-results\20261215-173451-701\editmode-results.xml`）。尚未人工 Play Mode 战斗与动作资源验收。

## 台风无人机 Typhoon Drone（2026-12-19）

- 新增 `Assets/Editor/Enemies/TyphoonDroneAuthoring.cs`，从 `HurricaneDroneEnemy` 预制体复制飞行、动画、索敌与生成接线，替换为 `Assets/Resources/TyphoonDroneEnemy.prefab`。`MonsterSpeciesCatalog.TyphoonDrone` 注册生命 1000、移速 3.4 m/s、攻击冷却 3.2 s；第 15 波雷鸣工厂正面左侧入口混刷 1 只台风，替换原有 1 只飓风，总数不变。
- `HurricaneDroneEnemy` / `HurricaneDroneRound` 增加可选范围弹体参数。台风 60mm 电磁炮使用 50 m/s、2 m 半径、命中点最大 80，距离线性衰减，灰蓝色 TrailRenderer 独立于来源无人机。飓风参数与行为保持 30 m/s、6 点单体伤害、无范围伤害。
- 外观源文件、贴图、Blender 脚本、预览与验证日志归档到 `C:/Users/ASUS/Desktop/陷阱素材文件夹/TyphoonDrone/versions/v000001/`。模型沿用飓风骨架与动画，增加灰蓝数字迷彩、分层装甲、每个升力风扇 16 片叶片及双导轨电磁炮。
- Unity 6000.6.12f1 通过 `TYPHOON_PREFAB_PASS`、`DOUBLE_LAYER_FACILITY_VALIDATION_PASS`、`TYPHOON_FACILITY_INTEGRATION_PASS`。隔离 Play Mode 29 项检查通过，覆盖第 15 波实际混刷、飞行移动、索敌开火、50 m/s 实测速率、80/40/0 范围伤害、玩家受击、死亡与尾迹回收。未进行完整人工通关或打包验收。

## 满防战斗查敌（2026-12-20）

- 炮塔、地面陷阱和玩家方常用弹体共享两类候选。`EnemyInstance.ActiveSnapshot` 在敌人启停或销毁后按需刷新，沿用 Unity 的枚举顺序。`EnemyHealth.ActiveSnapshot` 从原有注册表取快照，覆盖只挂血量组件的目标。快照不会因伤害回调停用敌人而被原地改写，消费方仍检查实时状态。
- Edit Mode 的地刺、喷火器时序与范围批处理校验在创建测试敌人时手动调用 `EnemyHealth.OnEnable`，销毁前调用 `OnDisable`，以维护与运行时相同的目标注册表。`GroundSpikeTrapValidation.Run` 通过 206 项断言，`FlamethrowerTimingValidation.Run` 通过 78 项时序及 203 项范围断言。日志位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyPool/trap-editor-validation/`。
- `GroundSpikeTrap` 在 `LateUpdate` 共享敌人前后两帧的足点，纯冷却帧只推进各地刺的时序，跨状态仍细分持续时间并扫掠。`PlasmaProjectile` 缓存瞄准体组件引用并读取实时边界，与 `MissileProjectile` 复用非分配球形扫掠，缓冲满载时重新收集完整命中。导弹挂架与武器在同帧共用无目标结果，敌人名单变化时可以立即重查。
- 隔离 Play Mode 通过 16 项检查，覆盖等距选靶、防空优先、演出保护、停用、伤害回调中移除敌人、无碰撞体命中与溅射、扫掠缓冲满载、地刺高速穿越、跨楼层和跨冷却。107 个敌人的固定负载中，30 座密集阵单步索敌的中位数从 4.675 ms 降至 0.220 ms，20 枚等离子弹单步推进从 4.233 ms 降至 0.970 ms。记录与已移出的探针在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/CombatTargeting/20261220/`。雷鸣工厂 Windows Player 的整帧数据待采集。

## 敌人对象池接入（2026-12-20）

- `EnemyPool` 在停用的池根下创建冷实例和预热库存。`EnemySpawnPoint` 在停用状态写入本次身份、配置血量、绑定路线和战斗组件，租约登记后才激活。`Spawned` 观察到已接线的活动对象，初始化时已经到达核心的敌人随后结算漏怪。
- `EnemyInstance.OnDisable` 将被外部停用的租约立即转入回收流程，只结算一次 `Despawned`。Unity 完成停用回调后再移回池根，期间已退场的血量组件忽略伤害和索敌。延后回收校验 `LeaseVersion`，关闭池时清理待回收对象。
- 生成与归还时序的隔离 Play Mode 通过 133 项断言，已有 `EnemyPoolTests` 8/8 通过。探针和验证记录位于 `C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyPool/lifecycle-order-20261220/`。
- 新增 `Assets/Scripts/TowerDefense/Enemies/EnemyPool.cs`：按（预制体, MonsterType）分池管理空闲/租用、`Warm` 预热、`MaxIdlePerPool=24` / `MaxTotalPerPool=64` 限额、溢出回退原创建路径、重复归还拒绝、重置失败淘汰、`ClosePool` 与场景卸载清理及统计快照；组件通过 `IEnemyPoolResettable.ResetForPool` 清理每轮状态。
- `EnemySpawnPoint.CreateEnemy` 先走对象池（首领、AfterThunder、SelfDestruct 模板回退原路径）；`EnemyHealth` 死亡、`EnemyInstance` 到达、`BombHoundEnemy` 自爆与 `GameFlowManager` 开发跳波改为退役归还。`EnemyInstance` 新增 `LeaseVersion` 与 `ResetForPool`，统一重置实例字段、血量（保护/减速/燃烧）、`MonsterPathFollower` 运行标志和各敌人组件状态；`AutoSentryTurret`、`MissileLauncherTurret`、`MissileLauncherWeapon`、`MissileProjectile` 的缓存目标按 `LeaseVersion` 校验。
- 地刺的前后足点与同次攻击去重按 `EnemyHealth` 和 `LeaseVersion` 记录，共享足点在结算前复核租约。喷火器按租约去重并在直伤回调后复核燃烧对象。喉灯与 XM777 在目标换租后重新索敌、重置测速，喉灯同时取消旧充能。实际归还并重租同一实例的隔离 Play Mode 回归通过 45 项断言，探针和日志在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyPool/trap-lease-regression/`。
- 验证：`Tests~/Editor/EnemyPoolTests.cs` 8/8 通过（`C:/Users/ASUS/Desktop/陷阱素材文件夹/EnemyPool/tests/20261220-173855-312/editmode-results.xml`）；PlayMode `EconomyAcceptanceTests` 已验证实景击杀、漏怪、空闲实例忽略伤害与复用，原失败项为既有波次计数断言（非池化修改导致）。4 项既有测试夹具失配记录见 `.workbuddy/memory/2026-12-20.md`。

## 主菜单角色选择（2026-12-31）

- `PlayableCharacterCatalog` 是角色选择的唯一数据源，当前只登记已实现角色「阿尔法突击手」（`alpha_striker`，前线突击），其余角色不登记、无资源与玩法逻辑。`Implemented` 过滤 `Implemented == true` 的条目；选择写入 PlayerPrefs `PlayerCharacter.SelectedId`，读取时未登记或缺失的 id 一律回退到首个已实现角色。`TrySelect` 只接受已实现角色。
- `GameStartMenu` 增加 `selectingCharacter` / `pendingCharacterId` 状态：`OpenCharacterSelection`、`SelectCharacter`（只接受已实现 id）、`ConfirmCharacterSelection`（落盘、应用到当前玩家、回大厅）、`CloseCharacterSelection`（取消未确认改动）。Esc 在角色页优先关闭角色页；其他页面的打开守卫已包含该状态。`Close()` 会清空该状态。
- `GameStartMenuView` 在屏幕右下角生成「当前角色」入口卡（`Character Entry`，不改动 Main Panel 行布局），展示当前已确认角色名；`Character Panel` 由 `BuildCharacterSelection` 生成，卡片与徽标（当前角色/已选择）由 `ShowCharacters` 运行时生成，确认/返回按钮固定在面板底部。入口卡与战略资源卡一样只在未开局的主菜单首页显示。
- `GameStartMenu.FinishMapLoad` 成功时调用 `PlayerCharacterIdentity.ApplyToLocalPlayer()`；`FirstPersonPlayerBootstrap` 在既有包玩家、旧控制器和新建玩家三条路径也调用 `ApplyTo`，把所选角色写入玩家根节点的 `PlayerCharacterIdentity`。后续实现多角色时从该组件读取角色并扩展应用逻辑。
- `GameStartMenuAuthoring` 已同步重建 `Assets/Resources/UI/GameStartMenu.prefab`（字体、结构校验与 `character-select.png` 预览）；Play Mode 回归 `GameStartMenuPlayModeTests` 现为 3/3，其中 `CharacterSelectionConfirmAppliesToPlayer` 覆盖入口、当前状态、未实现 id 拦截、确认落盘与玩家应用、取消路径和开局应用。同图开局等待已改为轮询菜单关闭以适配 0.7 秒加载页。预览与日志在 `C:/Users/ASUS/Desktop/陷阱素材文件夹/GameStartMenu/character-select/`。
