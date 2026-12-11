# AutoCAD açıkken: dosya dosya kopya. Eski Plan DLL kilitli değilse arşive taşınır.
$ErrorActionPreference='Stop'
$r=(Resolve-Path "$PSScriptRoot\..\..").Path; $cur="$r\NETLOAD\GUNCEL_2027"; $bin="$PSScriptRoot\binPlan2027"
$plan=(Get-ChildItem "$bin\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1)
$eski=Get-ChildItem "$cur\ST4_Plan_ID_Ciz_2027_*" | Where-Object { $_.BaseName -ne $plan.BaseName }
Copy-Item $plan.FullName "$cur\$($plan.Name)" -Force
Copy-Item ([IO.Path]::ChangeExtension($plan.FullName,'.pdb')) "$cur\$($plan.BaseName).pdb" -Force
if((Get-FileHash $plan.FullName).Hash -ne (Get-FileHash "$cur\$($plan.Name)").Hash){ throw 'hash' }
$ars="$r\NETLOAD\arsiv\GUNCEL_2027_"+(Get-Date -Format 'yyyyMMdd_HHmmss_fff'); New-Item -ItemType Directory $ars | Out-Null
foreach($e in $eski){ try { Move-Item -LiteralPath $e.FullName -Destination $ars -ErrorAction Stop; "arsiv: $($e.Name)" } catch { "KILITLI (AutoCAD kullaniyor): $($e.Name)" } }
$j=Get-Content "$cur\surumler.json" -Raw | ConvertFrom-Json
$j.Updated=(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
$p=$j.Plugins | Where-Object { $_.Name -like 'ST4_Plan_ID_Ciz_2027_*' }
$p.Module=$plan.BaseName; $p.Name=$plan.Name; $p.Source=$plan.FullName; $p.SHA256=(Get-FileHash $plan.FullName).Hash
$files=[ordered]@{}
foreach($f in Get-ChildItem $cur -File | Where-Object { $_.Name -ne 'surumler.json' -and $_.Name -ne 'OKU.txt' }){
  $old=$j.Files.PSObject.Properties[$f.Name]
  $src= if($f.Name -like "$($plan.BaseName).*"){ Join-Path $bin $f.Name } elseif($old){ $old.Value.Source } else { $f.FullName }
  $files[$f.Name]=[ordered]@{Hash=(Get-FileHash $f.FullName).Hash;Source=$src}
}
[ordered]@{Updated=$j.Updated;AutoCAD=2027;Plugins=$j.Plugins;Files=$files} | ConvertTo-Json -Depth 6 | Set-Content "$cur\surumler.json" -Encoding utf8
Get-ChildItem "$cur\ST4_*.dll" | ForEach-Object Name
