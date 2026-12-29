param([Parameter(Mandatory)][string]$Project,[string]$Output,[switch]$Offline)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\Environment.ps1"
$root=(Resolve-Path -LiteralPath $Project).Path
$sln=@(Get-ChildItem -LiteralPath $root -Filter '*.slnx')
if($sln.Count -ne 1){throw '需指定生成项目的根目录'}
$name=$sln[0].BaseName
if(!$Output){$Output=Join-Path $root ('delivery-'+[guid]::NewGuid().ToString('N').Substring(0,8))}
$outDir=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if(Test-Path -LiteralPath $outDir){throw '交付目录已存在，拒绝覆盖'}
New-Item -ItemType Directory -Path $outDir|Out-Null
$pub=Join-Path $outDir 'Publish'
$report=Join-Path $outDir 'build.log'
function Invoke-HmiDotnet {
 Write-Host "dotnet $args"
 & dotnet @args 2>&1 | Tee-Object -FilePath $report -Append | Out-Host
 if($LASTEXITCODE){throw "dotnet 失败 $LASTEXITCODE"}
}
Push-Location -LiteralPath $root
try{
 $opt=@()
 if($Offline){$opt=@('--source',(Join-Path $outDir 'empty-feed'),'-p:NuGetAudit=false');New-Item -ItemType Directory -Path $opt[1]|Out-Null}
 Invoke-HmiDotnet restore $sln[0].Name @opt
 Invoke-HmiDotnet build $sln[0].Name --no-restore -c Release
 Invoke-HmiDotnet run --project tests/Checks.csproj -c Release --no-build -- src/station.json
 Invoke-HmiDotnet publish src/Hmi.csproj --no-restore -c Release -o $pub '-p:DebugType=None' '-p:DebugSymbols=false'
 if(Test-Path -LiteralPath 'Reader/Reader.csproj'){
  Invoke-HmiDotnet publish Reader/Reader.csproj --no-restore -c Release -o (Join-Path $pub 'Reader') '-p:DebugType=None' '-p:DebugSymbols=false'
 }
 Copy-Item -LiteralPath '使用说明.md' -Destination $pub
 $audit=Join-Path $outDir 'audit'
 $proc=Start-Process -FilePath (Join-Path $pub "$name.exe") -WorkingDirectory $pub -WindowStyle Hidden -ArgumentList ('--audit "'+$audit+'"') -PassThru -RedirectStandardError (Join-Path $outDir 'stderr.log')
 if(!$proc.WaitForExit(45000)){ $proc.Kill();throw '测试进程超时' }
 if($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$audit\passed.txt")){throw "发布版验收失败，请查看 $outDir\stderr.log"}
 Get-Content -LiteralPath "$audit\passed.txt" | Tee-Object -FilePath $report -Append
 Add-Type -AssemblyName System.IO.Compression.FileSystem
 [IO.Compression.ZipFile]::CreateFromDirectory($pub,(Join-Path $outDir "$name.zip"))
 Write-Host "通过。成品位于 $outDir"
}finally{Pop-Location}