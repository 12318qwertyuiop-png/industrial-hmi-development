---
name: industrial-hmi-development
description: 从简短设备需求、PLC 工程或点表生成、扩展和验收完整的 Windows 工业上位机，涵盖 C# WPF/WinForms、产线监控、SFC 工步、仿真、报警、趋势和发布。Use for end-to-end industrial HMI projects, PLC supervisory desktop apps and multi-station monitoring. Exclude standalone PLC edits, generic C# lessons, isolated UI styling, unrelated websites and standalone 3D modeling.
---

# 从少量条件交付完整上位机 · V2.0

用中文交流，关键业务与异常路径写中文注释。除非明确只要方案、教学或局部修改，直接开发、运行、排错、发布和交付。不要停在脚手架或截图。遵守当前项目 AGENTS.md，教学练习按用户学习进度处理。

## 先确定可交付范围

1. 读现有工程、说明、配置、测试和版本差异，确认最新有效源码、用户原版与实际部署版。列出每个需求的画面、操作、数据来源、联锁、预期和验收方法。已有工程在副本增量修改，保留框架、旧配置、数据库和可回退版本。
2. 只给设备用途也开始。默认新建 C# WPF 中文仿真工程，自选合理布局和模拟参数并列明假设。缺图可做工艺示意。缺地址、反馈、授权时继续独立部分，列明待核项，现场功能保持不可用。只有无法推断且会改变核心业务的条件才集中询问。
3. 有协议或点表时读 [PLC 与工步](references/plc.md)，完成映射、适配和回放，区分仿真、离线定义、历史回放和实机读回。禁止猜地址、伪造反馈、断线自动切仿真。接入、写入、下载按实际授权范围分别执行。不要为了测试启动机械设备。
4. 检查当前可用技能和 MCP。桌面代码配合 csharp-winforms-wpf，交互用 instrument-ui-design，通信和数据有效性用 hmi-comm-wrapper 与 instrument-control-core。汇川工程才用 inovance-autoshop，先查工具能力。没有配套技能时依随包说明实现。

## 实施

- 新建工程读 [生成与扩展](references/build.md)，从技能目录执行 [环境检查](scripts/Environment.ps1) 和 [生成脚本](scripts/New-Hmi.ps1)。模板位于 [assets/template](assets/template)。已有方案沿用其构建系统，不对旧目录执行生成器。
- 根据设备修改过程模型、单位、参数、画面、控制策略、事件和测试。泵站与灌装外的工艺必须编写相应模型，不能只换标题。按需求实现监控、操作、参数、报警、历史、趋势、导出及权限。所有可见按钮接真实业务逻辑。用 -Ui Wpf 或 -Ui WinForms 选择桌面界面。按 [运行方式](assets/template/使用说明.md) 选择仿真、二维码只读预览或 Modbus TCP 现场只读。预览仅共享模拟数据，现场窗口与之互斥。将三维状态方块替换为授权资产前先提交独立预览。手机、多站和三维按 [工程经验](references/lessons.md) 选配。
- PLC 修改以用户原工程副本为初版，默认保留 SFC 步号、转移条件和步内梯形图。除非明确要求，不改成普通梯形图寄存器状态机。将命令、响应、设备反馈分别显示。
- 生成项目用 [构建脚本](scripts/Build-Hmi.ps1) 编译测试发布并从发布目录启动验收。检查截图、日志与产物，修复后重跑。技能自身改版后运行 [复用测试](scripts/Test-Reuse.ps1)。按 [验收与交付](references/acceptance.md) 完成用户需求逐项检查。
- 交付源码、运行包、说明、示例配置、测试证据与待确认清单。清楚区分已运行、仅离线、未验证和失败。解释修改及原因。使用举例见 [调用示例](references/prompts.md)。