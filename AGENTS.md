# AGENTS.md

## 当前 Windows 用户目录

- 当前用户目录为 `C:\Users\ASUS`；桌面陷阱素材目录使用 `C:\Users\ASUS\Desktop\陷阱素材文件夹`。
- `C:\Users\Origami` 是旧用户目录，已停用，不再使用；历史记录中的旧路径仅供追溯，不作为当前文件读写或工具运行路径。

## 项目记忆入口（系统重装后重建）

后续在本工程开展编辑前，先读取 `docs/PROJECT_MEMORY.md`，再按任务读取对应源码。该文件记录模块入口、数据流、验证方式与重装后的环境状态。代码和当前配置优先于历史记录。完成涉及架构、工作流或环境变化的任务后，同步更新相关记忆，避免重复全量探索。

目录归属见 `docs/PROJECT_STRUCTURE.md`：`Assets/Scripts/FPS` 分 `Player/Weapons/Drone/UI/Audio`，`Assets/Scripts/TowerDefense` 分 `Core/Enemies/Traps/Facility/UI/BossTF04/AfterThunder/Tests`，`Assets/Editor` 分 `MapForge/Facility/Cinematics/TF04Boss/Enemies/Traps/Level/UI/Player/Tools/Tests`（地图源在 `Assets/Editor/MapForge/MapSources/`，编辑期舞台在 `Assets/Scenes/Dev/AfterThunderStage.unity`），`docs` 按用途分 `design/systems/cinematics/level/plans`。新增文件按所在模块归类，移动资源时连同 `.meta` 一起移动。

项目说明、策划案和开发记录放在 `docs/`。第三方文档归档到 `docs/ThirdParty/`。Unity 读取的文本资源和随游戏打包的字体许可保留在资源目录。

## 首要目标：尽早产出文件修改

本项目的任务默认期望**先动手、后完善**。长时间只读探索不给文件修改，视为失败的工作方式。

### 硬性节奏要求

1. **探索预算**：在开始任何探索前，先用 3 行以内说明「我要改哪个文件、改成什么样」。随后最多执行 10 次只读命令（含搜索、读文件）。达到上限后必须开始编辑文件。
2. **早写**：一旦确定第一个要修改的文件，立即写入最小可用改动，再逐步完善。不要等「全部想清楚」才落笔。
3. **每 10 分钟一次可见进展**：至少产生一次文件写入或一次明确的中间汇报（改了什么、下一步是什么）。若 10 分钟内没有文件写入，立即停止分析，改为提交当前最小可行补丁。
4. **不确定就定默认值**：拿不准需求时，选择合理默认实现，并在代码中加 `// TODO(确认): ...` 注释说明。不要为了等确认而停下。
5. **1 小时硬性时限**：从任务开始计时，若 AI 在 1 小时内仍未处理完毕，**立即停止启动任何新的测试**。当前正在执行的测试允许跑完，但跑完后不再进入后续测试，直接切换到项目编辑（写代码 / 改配置 / 改场景与资源），并优先产出可提交的最小文件改动。
6. **超时后仍要汇报**：因超时切换到编辑时，用一句话说明「已完成的测试 + 放弃的测试 + 现在开始改哪个文件」，然后立刻落笔。

### 探索范围约束

- 只读以下目录：`docs`、`Assets/Scripts`、`Assets/Editor`、`Assets/Models`、`ProjectSettings`、`Packages`。
- **禁止**读取或遍历：`Library/`、`Logs/`、`Temp/`、`obj/`、`*.blend`、`*.blend1`、根目录下的 `*.log`。
- `.unity` / `.prefab` / `.asset` 为 YAML，体量大。用 `Select-String` 按关键字（GUID、组件名、对象名）定位行号，只读取定位到的局部片段，**不要整文件读取**。
- 优先用 `git status` / `git diff --stat` 了解现状，而不是全量列目录。

### 任务切分

- 把任务拆成多个 ≤15 分钟的单元，每个单元必须结束于一次文件修改。
- 大改动先提交骨架（类、方法签名、空实现），再填充逻辑。
- 每个逻辑单元完成后立即给出简短 diff 摘要，不要攒到最后一次性汇报。

### 本项目已知信息（避免重复探索）

- 截至 2026-11-28，项目使用 Unity `6000.6.11f1`（修订 `34837772f4f8`），已核实本机安装于 `C:\Program Files\Unity 6000.6.11f1\Editor\Unity.exe`。每次运行前以 `ProjectSettings/ProjectVersion.txt` 为准，并核实对应安装。
- 版本号会随升级不定期变化，任何文档、脚本、`.csproj` 都不要写死版本号：一律以 `ProjectSettings/ProjectVersion.txt` 记录的 `m_EditorVersion` + `C:\Program Files\Unity *` 下的实际目录为准。`.agents/skills/alpha-striker-unity/scripts/run-unity-method.ps1` 与 `C:\MapForge\.validation-build\UnityCompile.csproj` 已改成自动探测，升级后无需手改。
- `Assets/KINEMATION` 与 `Assets/TextMesh Pro` 的 Essential Resources 随仓库检出，保留原 `.meta` 中的 GUID。更新 TMP 基础资源时，以项目 Unity 编辑器内置 `com.unity.ugui` 附带的资源包为准；`Examples & Extras` 可在本地按需导入。
- 游戏场景：`Assets/Scenes/DOUBLE_LAYER_FACILITY.unity`（雷鸣工厂）。
- 代码目录：`Assets/Scripts/FPS`、`Assets/Scripts/TowerDefense`、`Assets/Editor`。
- 近期新增能力（2026-09）：**空中出怪口**（场景对象名 `Enemy Spawn Flying`，默认怪物预制体 `Assets/Resources/HurricaneDroneEnemy.prefab`，通用入口由 `Assets/Editor/Level/FlyingSpawnPointAuthoring.cs` 放置；飞行移动走 `MonsterPathFollower.InitializeFlying`，不走怪物路径网格）、**打开陷阱菜单时锁定玩家视角**（判据 `TrapSelectionMenu.CursorOwned`，`FirstPersonController` / `FPSPackagePlayerMotion` 两份 `UpdateCursor` 都尊重它）、**瞄准陷阱显示血条**（`Assets/Scripts/TowerDefense/UI/TrapHealthBarUI.cs`）、**双联导弹发射器对空陷阱**（`Assets/Scripts/TowerDefense/MissileLauncher*.cs` + `MissileProjectile` / `MissileAimSolver`，瞄准拦截点、默认只打飞行怪）与 **MapForge「Send to Unity」实时同步**（`Assets/Editor/MapForge/MapForgeLiveSync.cs` ↔ `C:\MapForge\MapForgeSync.cs`，走 `MapForgeSync/mail/pending.json`，只就地改写变过的对象，不会删掉手工加的空中出怪口）。细节见 `.agents/skills/alpha-striker-unity/SKILL.md`。
- Blender 生成/导出脚本（`*.py`）与 Unity 运行时代码无关；按下面的文件放置规范，它们应放在桌面「陷阱素材文件夹」而不是仓库根目录。

### 陷阱外形设计规范

- 新建或调整陷阱外形时，按实际占用的格数和单格尺寸确定模型比例。以安装面为基准，底座或固定结构的轮廓须落在所占网格内，并在 Unity 的放置预览中核对尺寸与对齐。

### 外观版本命名与保留

- 陷阱、敌人、场景等外观迭代按对象存放在桌面素材目录的 `<对象名>\versions\` 下。正式版本文件夹从 `v000001` 起使用六位递增编号。制作中的目录加 `.wip` 后缀，例如 `v000003.wip`。分配新编号时也计入制作中的目录。同一版本的可编辑源文件、贴图、导出件及验收预览一起归档。
- 新版验收通过后，制作流程必须从项目根目录调用 `& '.agents/skills/alpha-striker-unity/scripts/complete-appearance-version.ps1' -ObjectName Flamethrower -Version 3`，将参数换成本次对象及编号。脚本将 `v000003.wip` 归档为 `v000003`，保留全部正式版本。验收失败或制作中断时保留上次的回退点。
- 已有对象首次采用新规则时，先核对旧版内容和依赖，将确认属于该对象的历史版本按先后顺序纳入 `versions`，以当前可用版作为新版的回退点。仍被引用的资源沿用固定路径，版本目录存放对应副本。

### 文件放置规范：陷阱制作的中间态文件

制作与迭代陷阱时产生的**一切中间态文件**，统一放到桌面素材文件夹，**不要**落在仓库里：

`C:\Users\ASUS\Desktop\陷阱素材文件夹`

- 中间态包含：Blender 源文件与自动备份（`*.blend` / `*.blend1` / `*.blend2`）、临时导出的模型（`*.fbx` / `*.obj` / `*.glb` / `*.stl`）、贴图与烘焙产物（`*.png` / `*.tga` / `*.exr`）、预览图与试渲染（`*.png` / `*.mp4`）、一次性数据与日志（`*.json` / `*.txt` / `*.log`）。
- 只为这次陷阱制作服务的一次性脚本（含 Blender 的 `*.py`）也写进该文件夹，**不要**再放到仓库根目录。
- 该文件夹内按陷阱名建子目录（如 `陷阱素材文件夹\Flamethrower\`）。外观迭代产物按上节进入 `versions`，其他制作中间态写在对应对象子目录里。目录不存在就直接创建。
- 只有**最终定稿**的资源才允许进仓库：模型放 `Assets/Models/<TrapName>/*.fbx`（含贴图），预制体放 `Assets/Resources/*.prefab`。
- 已有代码用 `const string` 引用的路径不要为了「归位」而搬家（例如 `HurricaneDroneAuthoring.ModelPath`）；搬路径要连常量与 `.meta` 一起改，这属于独立任务。
- 汇报时给出该文件夹下的完整绝对路径，方便用户直接打开查看；不要用相对路径或仓库内路径代替。

### 中断与升级

- 1 小时到点：跑完当前测试即视为中断点。不再排队或启动新测试，转为直接编辑项目文件，并在本轮汇报里标注哪些测试被放弃。
- 若连续两次尝试仍无法定位问题，直接汇报「已确认的事实 + 已排除的可能 + 需要用户提供的信息」，不要继续无限探索。
- 用户说「先做个最小版本」时，只做能跑通的最小改动，不附带重构与优化。

### Git 推送网络回退

- `git push` 常规连接失败时，继续尝试通过本机代理端口 `7897` 推送；默认使用 `http://127.0.0.1:7897`，以单次命令配置代理，不修改全局 Git 代理设置。
- 若代理推送也失败，保留本地提交，并汇报失败原因及本地分支状态。

## 测试源码编译隔离

- 测试完成后，不得让 Unity 再导入或编译测试专用源码。持久测试源码放在 Unity 不导入的 `Tests~` 目录或项目外；若为运行测试临时放入 `Assets/`，测试结束后立即移出或删除测试源码及对应 `.meta`，再进行后续 Unity 编译、打开项目或其他验证。
- 不得只依赖 `#if UNITY_INCLUDE_TESTS` 作为测试结束后的隔离手段；测试结束后的 Unity 编译不得包含已完成测试的测试专用源码。
