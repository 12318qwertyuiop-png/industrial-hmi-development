# 生成与维护 V2 工程

在技能根目录使用 PowerShell 7。检查 Windows、SDK 10+、Windows Desktop Runtime 10、ASP.NET Core Runtime 10、系统 SQLite。依赖 Microsoft.Data.Sqlite.Core 10.0.5、SQLitePCLRaw.provider.winsqlite3 2.1.11 与 QRCoder 1.6.0。缓存齐全且明确离线构建时传 -Offline，使用空源和本地缓存，单次跳过联网审计。默认构建保留审计。

~~~powershell
$dest=Join-Path ([IO.Path]::GetTempPath()) ("项目-"+[guid]::NewGuid())
./scripts/Environment.ps1
./scripts/New-Hmi.ps1 -Destination $dest -Name AquaPlant -Title '变频供水监控' -Ui Wpf -Profile Pump -Units '主泵','辅泵' -Target 0.36 -Limit 0.6
./scripts/Build-Hmi.ps1 -Project $dest
~~~

工程名用大写英文字母开头的 2 至 49 位字母数字下划线。中文放 Title 或目录名称。-Ui 选 Wpf 或 WinForms。-Profile 选 Pump 或 Fill。灌装参数示例为 -Units '进瓶','定位','灌装','旋盖','出料' -Target 18 -Limit 36。模板支持 1 至 6 个短工位名称。按工艺修改范围和单位。不要在技能模板目录直接构建。

## 分层与调用链

|工程|职责与扩展位置|
|---|---|
|Domain|Process.cs 定义配置、仿真模型和快照。泵用一阶响应，灌装用小数累计瓶数。多站并行、批次、暂停续作需独立建模|
|Devices|Readback.cs 负责 RTU 解码、心跳、步骤追踪。Acquisition.cs 负责回放整轮采集。TcpReader.cs 管理只读网络连接、分站和异常退避|
|Storage|Journal.cs 参数化写入事件和报警。新项目按站号和报警码细分、设置归档策略。大流量改为后台队列，避免在 UI 线程阻塞|
|Services|Session 在仿真窗口与预览之间传递序列化快照。StationMonitor 负责真实只读通道与状态失效。Overview.html 为内嵌网页|
|src|Hmi.csproj 仅启用所选 UI。WPF 修改 MainWindow.xaml 和事件代码，WinForms 修改生成的 Dashboard.cs。复杂页面再拆视图模型或 Presenter（界面逻辑协调器）|
|Reader|独立控制台，按行输出多个站的完整只读采样。严格限制为经授权的地址和范围|
|tests|控制台断言、故障注入、回放、TCP 回环和网页权限测试。桌面窗口的 Audit 入口另测按钮、截图和数据库|

切换模式时显式重启程序，禁止从现场读数自动切到仿真。模板提供桌面仿真操作、现场只读、网页只读三种能力边界，没有多用户账号管理。现场控制另做权限和互锁审核。运行方法见 [使用说明](../assets/template/使用说明.md)。

## 维护与扩展

保留已有解决方案的文件布局、框架、数据库和控件库。先建立能够重现的基线。V1 新建工程升级时注意原 src 中的 Process、Journal 和读取类已分层，先在副本迁移自定义业务，避免同名工程覆盖运行数据库。保持旧版可回退。

例如输送分拣项目，需定义入口、检测、分流、出口传感器与堵料超时。分别跟踪在途件、合格件和剔除件。回放重复边沿、丢件、堵塞与复位。同步修改界面标签、趋势单位、输入校验、使用说明和验收用例。模板生成器按目录复制顶层文件，新增工程或嵌套目录时更新复制清单和 slnx。