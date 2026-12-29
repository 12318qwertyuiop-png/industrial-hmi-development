param([Parameter(Mandatory)][string]$Destination,
[ValidatePattern('^[A-Z][A-Za-z0-9_]{1,48}$')][string]$Name='PlantDemo',
[ValidateSet('Wpf','WinForms')][string]$Ui='Wpf',
[string]$Title,[ValidateSet('Pump','Fill')][string]$Profile='Pump',
[string[]]$Units,[double]$Target=-1,[double]$Limit=-1)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\Environment.ps1"
if($Name -cnotmatch '^[A-Z][A-Za-z0-9_]{1,48}$' -or $Name -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9]|Domain|Services|Storage|Devices|Reader|Checks|Hmi|Windows|System|Microsoft|SQLitePCL)$'){throw '请使用大写字母开头的英文工程名，避开系统名称'}
$pump=$Profile -eq 'Pump'
if($pump){
 $Profile='Pump'
 if(!$Title){$Title='恒压供水监控'}
 if(!$Units){$Units=@('一号泵','二号泵')}
 if($Target -eq -1){$Target=.36}
 if($Limit -eq -1){$Limit=.6}
}else{
 $Profile='Fill'
 if(!$Title){$Title='灌装线监控'}
 if(!$Units){$Units=@('上料','灌装','旋盖','出料')}
 if($Target -eq -1){$Target=12}
 if($Limit -eq -1){$Limit=30}
}
if(!$Title.Trim() -or $Units.Count -gt 6 -or ($Units|Where-Object{[string]::IsNullOrWhiteSpace($_)}|Measure-Object).Count -or @($Units|Sort-Object -Unique).Count -ne $Units.Count -or !($Target -gt 0 -and $Target -le $Limit) -or $Limit -gt 1000000){throw '工位须为 1~6 个非空唯一名称，目标须大于零且不超过上限，上限最大 1000000'}
$root=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
if(Test-Path -LiteralPath $root){throw '目标已存在，拒绝覆盖。维护项目请直接编辑副本'}
$source=(Resolve-Path "$PSScriptRoot\..\assets\template").Path
New-Item -ItemType Directory -Path $root -ErrorAction Stop|Out-Null
$utf=[Text.UTF8Encoding]::new($false)
foreach($part in 'Domain','Devices','Storage','Services','Reader','src','tests'){
 $to=Join-Path $root $part
 [IO.Directory]::CreateDirectory($to)|Out-Null
 foreach($f in Get-ChildItem -File -LiteralPath (Join-Path $source $part)){
  if($part -eq 'src' -and $Ui -eq 'WinForms' -and $f.Name -like 'MainWindow*'){continue}
  $data=[IO.File]::ReadAllText($f.FullName).Replace('PlantApp',$Name)
  if($f.Name -eq 'Hmi.csproj' -and $Ui -eq 'WinForms'){$data=$data.Replace('UseWPF','UseWindowsForms')}
  [IO.File]::WriteAllText((Join-Path $to $f.Name),$data,$utf)
 }
}
if($Ui -eq 'WinForms'){
 $form=[IO.File]::ReadAllText((Join-Path $source 'Forms/Dashboard.cs')).Replace('PlantApp',$Name)
 [IO.File]::WriteAllText((Join-Path $root 'src/Dashboard.cs'),$form,$utf)
}
$config=[ordered]@{Title=$Title;Profile=$Profile;Units=$Units;Target=$Target;Limit=$Limit}
[IO.File]::WriteAllText((Join-Path $root 'src\station.json'),($config|ConvertTo-Json),$utf)
[IO.File]::WriteAllText((Join-Path $root "$Name.slnx"),'<Solution><Project Path="Reader/Reader.csproj" /><Project Path="Domain/Domain.csproj" /><Project Path="Devices/Devices.csproj" /><Project Path="Services/Services.csproj" /><Project Path="Storage/Storage.csproj" /><Project Path="src/Hmi.csproj" /><Project Path="tests/Checks.csproj" /></Solution>',$utf)
Copy-Item -LiteralPath "$PSScriptRoot\..\assets\example-map.json" -Destination (Join-Path $root "tests\replay-map.json")
Copy-Item -LiteralPath "$source\使用说明.md" -Destination $root
Write-Host "已创建 $Profile 工程 $root"

