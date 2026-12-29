# Industrial HMI Development · 工业上位机开发 V2.0

把简短的设备需求转成可运行的 Windows 上位机工程。这个 Codex Skill 提供 **WPF 和 WinForms** 两套界面、双泵与灌装仿真、独立的 Modbus TCP 只读监控，以及从源码到发布包的 PowerShell 流程。

## 第一次试用

下载仓库并解压，在 Codex 打开含 [SKILL.md](SKILL.md) 的目录，发送下面这段话。

> 读取 SKILL.md，生成 WinForms 五站灌装上位机。工位是进瓶、定位、灌装、旋盖和出料，每分钟 18 瓶。模拟缺料，验证确认报警后仍保持停机，恢复后等待人工启动。交付源码、截图和运行包。

也可以在 Windows PowerShell 7 直接运行。需要 .NET SDK 10 或更高版本，以及 .NET 10 Desktop Runtime 和 ASP.NET Core Runtime 10。首次还原需可用 NuGet 源。

~~~powershell
$dest = Join-Path $env:TEMP ("AquaLab-" + [guid]::NewGuid())
./scripts/Environment.ps1
./scripts/New-Hmi.ps1 -Destination $dest -Name AquaLab -Ui Wpf -Profile Pump
./scripts/Build-Hmi.ps1 -Project $dest
~~~

在生成目录的 delivery-* 下打开 Publish/AquaLab.exe。换用另一种工艺时，请指定新的输出目录。

~~~powershell
$line = Join-Path $env:TEMP ("BottleLab-" + [guid]::NewGuid())
./scripts/New-Hmi.ps1 -Destination $line -Name BottleLab -Ui WinForms -Profile Fill -Units '进瓶','定位','灌装','旋盖','出料' -Target 18 -Limit 36
./scripts/Build-Hmi.ps1 -Project $line
~~~

## 三种运行方式

|方式|能力与边界|
|---|---|
|直接启动|离线仿真、单机调试、故障联锁、趋势、产量和 SQLite 报警记录。默认不连接设备或开启共享|
|带 --preview 和本机地址启动|通过二维码或链接查看仿真快照。三维工位示意支持旋转、缩放、聚焦和复位。仅提供只读网页|
|带 --read-only 和已授权的连接参数启动|独立只读窗口，支持同一 Modbus TCP 网关多个站点、整轮校验、超时退避及可选心跳。另附 Reader 命令行采集工具|

**现场使用前**须核对真实 PLC 程序、点表和授权。此版本不含现场写入或远程控制。Modbus RTU 用于离线解析与回放。三维图是工位状态示意，不含实物模型。其他工艺由 Codex 根据需求扩展。

## 工程与验收

- [工程分层、配置和扩展](references/build.md) · [三种运行方式](assets/template/使用说明.md)
- [点表与 SFC 工步](references/plc.md) · [开发排障](references/lessons.md)
- [验收说明](references/acceptance.md) · [调用示例](references/prompts.md)

运行 `./scripts/Test-Reuse.ps1` 可在临时目录生成两套工程并验证装箱扩展。测试只使用本机回环和模拟数据。发布包附带使用说明，截图、控件位置和构建日志单独保存在验收目录。