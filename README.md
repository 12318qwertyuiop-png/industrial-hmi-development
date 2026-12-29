# 工业上位机开发 · Industrial HMI Development

一个面向 Windows 工业监控项目的 Codex Skill。输入设备用途和工艺要求，生成可编译、可操作的 C# WPF 仿真工程，包含手自动切换、故障联锁、实时趋势、SQLite 事件记录和离线验收。

## 使用 Codex

下载或克隆本仓库，在 Codex 中打开目录，输入以下请求即可试用，无需全局安装。

> 请读取 SKILL.md，生成五站灌装线仿真上位机。工位依次为进瓶、定位、灌装、旋盖和出料，每分钟 18 瓶。验证缺料停机、报警确认和恢复后等待启动，给我源码和运行包。

[更多调用示例](references/prompts.md) · [工程生成与扩展](references/build.md) · [PLC 点表与工步](references/plc.md) · [排障经验](references/lessons.md)

## 直接生成双泵示例

在 Windows 安装 .NET SDK 10 或更高版本及 .NET 10 Desktop Runtime。在仓库根目录用 PowerShell 运行，首次构建需要 NuGet 包源或完整缓存。

~~~powershell
$dest = Join-Path $env:TEMP ("AquaLab-" + [guid]::NewGuid())
./scripts/New-Hmi.ps1 -Destination $dest -Name AquaLab -Profile Pump
./scripts/Build-Hmi.ps1 -Project $dest
~~~

生成的工程保存在 $dest 下。构建脚本会运行逻辑测试、从发布目录启动窗口验收并生成运行包。使用 `./scripts/Test-Reuse.ps1` 可在临时目录复测双泵和灌装两套工程。

## 适用范围

内置 Pump 和 Fill 两种仿真模型。其他设备需按实际工艺扩展。Modbus RTU 示例使用离线帧回放，未内置现场串口读写。示例地址和参数仅用于测试。现场使用前须依据原 PLC 工程核对信号、反馈、联锁和授权范围。

[验收与交付说明](references/acceptance.md)

