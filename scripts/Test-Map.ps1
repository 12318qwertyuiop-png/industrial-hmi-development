param([Parameter(Mandatory)][string]$Path)
$ErrorActionPreference='Stop'
$m=Get-Content -LiteralPath $Path -Encoding UTF8 -Raw | ConvertFrom-Json
$errors=[Collections.Generic.List[string]]::new()
function Test-HmiInt($value,$min,$max){
 return (($value -is [int] -or $value -is [long]) -and $value -ge $min -and $value -le $max)
}
if($m.Source -notin 'Simulation','Offline','Field'){ $errors.Add('缺少 Source 数据来源') }
if(!$m.Stations){$errors.Add('缺少 Stations 站点')}
$ids=@{};$addresses=@{};$total=0
foreach($s in $m.Stations){
 $id=[string]$s.Id
 if(!$id.Trim() -or $ids.ContainsKey($id)){$errors.Add("站点标识缺失或重复 $id")}
 $ids[$id]=1
 if(!(Test-HmiInt $s.Address 1 247) -or $addresses.ContainsKey([string]$s.Address)){$errors.Add("$id 缺少有效且唯一的站号")}
 $addresses[[string]$s.Address]=1
 if(!$s.Ranges){$errors.Add("$id 缺少已核对读取范围 Ranges")}
 if(!$s.Tags){$errors.Add("$id 缺少点表 Tags")}
 $names=@{};$offsets=@{}
 foreach($r in $s.Ranges){
  $max=if($r.Function -eq 1){2000}else{125}
  if(!(Test-HmiInt $r.Function 1 3) -or $r.Function -eq 2 -or !(Test-HmiInt $r.Start 0 65535) -or !(Test-HmiInt $r.Count 1 $max) -or $r.Start+$r.Count -gt 65536){$errors.Add("$id 非法读取块")}
 }
 foreach($t in $s.Tags){
  $key="$id/$($t.Id)";$total++
  $addr="$($t.Function)/$($t.Offset)"
  if(!([string]$t.Id).Trim() -or $names.ContainsKey([string]$t.Id) -or $offsets.ContainsKey($addr)){$errors.Add("$key 空名、重名或重复地址")}
  $names[[string]$t.Id]=1;$offsets[$addr]=1
  if(!(Test-HmiInt $t.Offset 0 65535) -or !(Test-HmiInt $t.Function 1 3) -or !(($t.Function -eq 1 -and $t.Type -eq 'Bit') -or ($t.Function -eq 3 -and $t.Type -in 'Int16','UInt16'))){$errors.Add("$key 缺少有效偏移、功能码或类型");continue}
  if($t.Role -notin 'Measurement','Feedback','Heartbeat','CommandEcho','Step' -or !$t.Unit -or !($t.Scale -is [int] -or $t.Scale -is [long] -or $t.Scale -is [double]) -or !$t.Scale){$errors.Add("$key 缺少角色、单位或比例")}
  $hits=@($s.Ranges|Where-Object {$_.Function -eq $t.Function -and $_.Start -le $t.Offset -and $_.Start+$_.Count -gt $t.Offset})
  if($hits.Count -ne 1){$errors.Add("$key 读取覆盖次数 $($hits.Count)，必须唯一")}
 }
}
if($errors.Count){throw ($errors -join [Environment]::NewLine)}
Write-Host "通过 $total 个点的静态检查。未验证实际 PLC 映射。"