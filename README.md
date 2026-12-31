# 阿尔法项目：强袭行动

`ProjectAlphaOperationStriker` 是一款使用 Unity 6 开发的第一人称射击与塔防游戏。玩家在波次间布置防线，在战斗中用枪械和陷阱拦截地面与空中敌人，保护核心。项目仍在开发中。本仓库保存项目自有代码、场景和配套资源。

## 当前玩法

- **局外作战大厅**提供地图选择、音量设置和战绩页，可查看完赛局数、胜负场次、胜率和战略资源余额。完成对局后，胜局获得 2,000 战略资源，败局获得 1,000，战绩与余额保存在本机。
- **波次防守**包含准备和战斗阶段。小地图与波次 HUD 提示出怪口和进攻路线，敌人突破防线抵达核心时会提示来源。守住核心并消灭所有波次的敌人即可获胜，核心被摧毁则判负。
- **第一人称战斗**支持枪械交战和无人机侦察，两个视角都能放置临时位置标记。枪械击杀时有准星标记和确认音效。
- **陷阱管理**通过投影枪在布防网格上放置陷阱。局内金币用于购买和升级，已部署的陷阱可出售，维修站可为受损陷阱恢复耐久。部分陷阱可在四级选择分支，例如哨戒机枪的「密集阵」和 XM777 的 RG777「雷锤」。

## 当前地图

| 地图 | 构建状态与玩法 | 场景 |
| --- | --- | --- |
| 雷鸣工厂 | 当前构建启用的地图。厂房分两层，包含地面进攻和空袭路线，支持地面、平台和天花板布防。 | [DOUBLE_LAYER_FACILITY.unity](Assets/Scenes/DOUBLE_LAYER_FACILITY.unity) |

大厅选图列表随 Unity 构建场景配置更新。见 [EditorBuildSettings.asset](ProjectSettings/EditorBuildSettings.asset)。

## 常用操作

| 按键 | 操作 |
| --- | --- |
| `N` | 打开或关闭陷阱菜单 |
| `4`–`8` | 选择已装备的陷阱槽位并进入放置模式 |
| 鼠标左键 | 在放置模式下部署当前陷阱 |
| `G` | 跳过波次准备倒计时 |
| `Z` | 在人物或无人机视角下标记准星指向的位置 |
| `Esc` | 返回菜单上一级或在对局中打开暂停菜单 |

## 恢复开发环境

1. 在 Unity Hub 添加项目根目录，使用 `m_EditorVersion` 指定的编辑器版本打开项目。见 [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt)。
2. 等待 Package Manager 解析依赖和 Unity 完成首次导入。KINEMATION、TextMesh Pro Essential Resources 和原有的 `.meta` 文件随仓库检出。见 [包清单](Packages/manifest.json) 和 [锁文件](Packages/packages-lock.json)。
3. 打开雷鸣工厂场景，进入 Play Mode，在作战大厅选图并开始游戏。

## 工程入口

- 玩家控制、第一人称枪械、无人机与作战大厅见 [Assets/Scripts/FPS](Assets/Scripts/FPS)，下分 `Player/`、`Weapons/`、`Drone/`、`UI/`、`Audio/`。
- 敌人、波次、寻路、布防网格、陷阱升级与对局存档见 [Assets/Scripts/TowerDefense](Assets/Scripts/TowerDefense)，下分 `Core/`、`Enemies/`、`Traps/`、`Facility/`、`UI/`、`BossTF04/`、`AfterThunder/`。
- MapForge 导入与实时同步、地图和预制体生成工具见 [Assets/Editor](Assets/Editor)，按模块分为 `MapForge/`、`Facility/`、`Cinematics/`、`TF04Boss/`、`Enemies/`、`Traps/`、`Level/`、`UI/`、`Player/`、`Tools/`、`Tests/`。
- 正式模型和随附贴图见 [Assets/Models](Assets/Models)。
- 文档按用途分在 `docs/design/`、`docs/systems/`、`docs/cinematics/`、`docs/level/`、`docs/plans/`；开发记录、生成入口与验证方法见 [项目记忆](docs/PROJECT_MEMORY.md)，目录归属与移动清单见 [目录结构说明](docs/PROJECT_STRUCTURE.md)。

仓库保留 Unity `.meta` 文件以维护资源 GUID。Unity 缓存、日志、IDE 生成文件、模型备份和 TMP 示例按 Git 忽略规则管理。
