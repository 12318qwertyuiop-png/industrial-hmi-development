# 从条件到工程

在技能根目录运行 PowerShell。选择用户工作区中尚不存在的绝对输出路径，示例使用临时目录。环境为 Windows、.NET SDK 10 以上、Desktop Runtime 10、Windows SQLite。用 pwsh 运行，优先还原现有锁定版本。模板使用 Microsoft.Data.Sqlite.Core 10.0.5 与 SQLitePCLRaw.provider.winsqlite3 2.1.11。默认依赖已安装运行时，目标机缺运行时时另按架构执行自包含发布并重新验证。

~~~powershell
$dest=Join-Path ([IO.Path]::GetTempPath()) ("项目-"+[guid]::NewGuid())
./scripts/Environment.ps1
./scripts/New-Hmi.ps1 -Destination $dest -Name AquaPlant -Title '变频供水监控' -Profile Pump -Units '主泵','辅泵' -Target 0.36 -Limit 0.6
./scripts/Build-Hmi.ps1 -Project $dest
~~~

灌装改用新的目标目录和独立工程名，参数示例为 -Profile Fill -Name BottleLine -Units '进瓶','定位','灌装','旋盖','出料' -Target 18 -Limit 36。工程名用大写英文字母开头的 2 至 49 位字母数字下划线，中文放 Title 和目录。每个实例使用独立名称，避免共用历史库。缓存齐全且明确离线构建时可传 -Offline，仅该次使用本地缓存和空源，跳过 NuGet 在线审计。常规构建保留审计。

## 模板修改点

- src/Process.cs 的 Config、Simulator 和 Snapshot 定义仿真业务。Pump 通过一阶响应接近目标，Fill 按瓶/分钟累计产量，工位是串行示意。1 至 6 个短名称为内置布局范围。多站并行、配方批次、暂停续作需另写独立状态和验收用例。不要用仿真模型判断真实动作安全。
- src/MainWindow.xaml 放布局，窗口代码接事件与渲染。当前窗口直接使用 Simulator。接设备时抽离视图模型，将 ISource 接到后台采集后的最新不可变快照，单独设计受控命令接口，禁止把串口读取塞进 UI 定时器。增加异步操作后支持取消、关闭释放、重复点击拦截。
- src/Journal.cs 为仿真事件库，参数化 SQL，重开只恢复设定。正式报警表增加设备、报警码、级别、发生、确认人、确认时间、恢复和未知原因，按站号与报警码去重。用单写入队列，配置保留期、磁盘满提示和迁移备份。当前模板只保留事件流水。
- src/station.json 在创建时生成。更换工艺时同步调整 Config.Validate、单位、输入范围、故障语义、趋势刻度、操作提示、使用说明和自动测试。协议、配置和界面分别管理。凭据使用操作系统凭据存储，示例仅留占位。
- tests/Program.cs 与 ReplayTest.cs 跑逻辑和采集回放。修改模型后更新测试，保留原场景。窗口 Audit 用真实按钮事件，需同步覆盖新增交互。生成器复制模板顶层文件，若新增子目录或工程引用，修改生成脚本并更新 slnx。
- 非内置例子：输送分拣项目需定义入口、检测、分流、出口传感器与堵料超时，分别跟踪在途件、合格件、剔除件。用到件序列驱动画面，验证重复边沿、丢件、出口堵塞与复位。删除原泵/灌装术语和测试假设。