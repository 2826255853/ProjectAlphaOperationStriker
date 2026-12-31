---
name: alpha-striker-cinematic
description: 在 Alpha Striker 工程处理 Unity 即时演算、雷霆之后分镜、单镜头预览、音画采集和验收时使用。适合只优化工作流或在明确授权下制作独立演出。
---

# Alpha Striker Cinematic

1. 先读 docs/PROJECT_MEMORY.md 和相邻 alpha-striker-unity 的工程规则。按当前请求界定制作范围。导演稿只提供创作参考。流程任务用空场景测试，保留正式场景、预制体和运行时代码。
2. 读 docs/cinematics/即时演算制作手册.md，按需读 docs/cinematics/雷霆之后_即时演算动画提示词.md 的目标区间。运行 python .agents/skills/alpha-striker-cinematic/scripts/review.py 校验分镜。
3. 制作获授权后在独立 Timeline 调参数。先检查 13–17 秒的空间、声桥和落足，再做全段动态分镜。只改受影响段并补看相邻切点，阶段结束再跑全片。
4. 在可渲染的 Game 视图用 Cinematic Preview 采集。先读 report.md，打开 storyboard.jpg 和关键帧原图。查明偏差后重录。声音须实际试听，无播放条件时保留待验。
5. 按 docs/cinematics/即时演算验收.md 记录画面、听感、输入、复位和正式关卡回归。列明未执行项和产物绝对路径。验收前保留历史版本。
