$ErrorActionPreference='Stop'
if ($env:OS -ne 'Windows_NT'){throw 'WPF 和 WinForms 需要 Windows'}
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)){throw '缺少 .NET SDK'}
$version=dotnet --version
if ($LASTEXITCODE -or [int]($version.Split('.')[0]) -lt 10){throw '请使用 .NET SDK 10 或以上，检查 global.json'}
if (!(dotnet --list-runtimes | Select-String '^Microsoft.WindowsDesktop.App 10\.')){throw '缺少 .NET 10 Desktop Runtime'}
if (!(dotnet --list-runtimes | Select-String '^Microsoft.AspNetCore.App 10[.]')){throw '缺少 ASP.NET Core Runtime 10'}
if (!(Test-Path "$env:windir\System32\winsqlite3.dll")){throw '缺少 Windows SQLite 组件'}
Write-Host "Windows / SDK $version / Desktop 10 / SQLite OK"
$cache=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $HOME '.nuget\packages'}
foreach($p in 'qrcoder\1.6.0','microsoft.data.sqlite.core\10.0.5','sqlitepclraw.provider.winsqlite3\2.1.11'){
 if(!(Test-Path -LiteralPath (Join-Path $cache $p))){Write-Warning "本地缓存缺少 $p，构建时需要可用 NuGet 源"}
}