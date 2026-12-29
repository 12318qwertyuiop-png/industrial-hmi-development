param([string]$Root=(Join-Path ([IO.Path]::GetTempPath()) ("上位机复测 "+[guid]::NewGuid().ToString('N'))),[switch]$Offline)
$ErrorActionPreference='Stop'
if(Test-Path -LiteralPath $Root){throw '测试必须使用新目录'}
New-Item -ItemType Directory -Path $Root|Out-Null
Write-Host "独立测试目录 $Root"
$p=Join-Path $Root '双泵'
$f=Join-Path $Root '五站灌装'
& "$PSScriptRoot\New-Hmi.ps1" -Destination $p -Name AquaLab
& "$PSScriptRoot\Build-Hmi.ps1" -Project $p -Output "$Root\双泵验收" -Offline:$Offline
& "$PSScriptRoot\New-Hmi.ps1" -Destination $f -Name BottleLab -Ui WinForms -Profile Fill -Title '五站瓶装生产线' -Units '进瓶','定位','灌装','旋盖','出料' -Target 18 -Limit 36
& "$PSScriptRoot\Build-Hmi.ps1" -Project $f -Output "$Root\灌装验收" -Offline:$Offline
# 给刚生成的测试工程增加一个新业务属性，并用实际运行结果回归。
$src=Join-Path $f 'Domain\Process.cs'
$test=Join-Path $f 'tests\Program.cs'
$utf=[Text.UTF8Encoding]::new($false)
[IO.File]::WriteAllText($src,[IO.File]::ReadAllText($src).Replace('public int Products {','public int FullBoxes => Products / 6; public int Products {'),$utf)
[IO.File]::AppendAllText($test,'s.All(true); for(int i=0;i<60;i++) s.Tick(); Test(s.FullBoxes==3,"six per box");',$utf)
& "$PSScriptRoot\Build-Hmi.ps1" -Project $f -Output "$Root\装箱验收" -Offline:$Offline
& "$PSScriptRoot\Test-Map.ps1" -Path "$PSScriptRoot\..\assets\example-map.json"
$bad=Join-Path $Root '缺项.json'
[IO.File]::WriteAllText($bad,'{"Source":"Offline","Stations":[{"Id":"A"}]}',$utf)
try{& "$PSScriptRoot\Test-Map.ps1" -Path $bad;throw '漏检'}catch{if($_.Exception.Message -notmatch '缺少点表'){throw};Write-Host "PASS 缺项拦截 $_"}
try{& "$PSScriptRoot\New-Hmi.ps1" -Destination $p;throw '覆盖保护失败'}catch{if($_.Exception.Message -notmatch '拒绝覆盖'){throw};Write-Host 'PASS 防覆盖'}
Write-Host '复测完成。另行检查非相关需求是否应触发及各窗口截图。'