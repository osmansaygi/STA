# GUNCEL_2027 yayını (PS 5.1; Publish-CurrentNetload2027.ps1 adımları elle): yalnız Plan DLL değişir, Yardımcı aynen kalır.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$g = Join-Path $root 'NETLOAD\GUNCEL_2027'
$src = Join-Path $PSScriptRoot 'buildPlan'
$dll = Get-ChildItem $src -Filter 'ST4_Plan_ID_Ciz_2027_*.dll' | Sort-Object Name | Select-Object -Last 1
$pdb = Join-Path $src ($dll.BaseName + '.pdb')
$bytes = [IO.File]::ReadAllBytes($dll.FullName)
if (-not [Text.Encoding]::ASCII.GetString($bytes).Contains('.NETCoreApp,Version=v10.0')) { throw 'DLL net10 degil' }
$an = [Reflection.AssemblyName]::GetAssemblyName($dll.FullName).Name
if ($an -ne $dll.BaseName -or $an -notlike 'ST4_Plan_ID_Ciz_2027_*') { throw "Beklenmeyen modul adi $an" }

$zaman = Get-Date -Format 'yyyyMMdd_HHmmss_fff'
$ars = Join-Path $root "NETLOAD\arsiv\GUNCEL_2027_$zaman"
New-Item -ItemType Directory -Force $ars | Out-Null
Copy-Item (Join-Path $g '*') $ars -Force
"arsiv: $ars"

$eskiler = Get-ChildItem $g -Filter 'ST4_Plan_ID_Ciz_2027_*' | Where-Object { $_.BaseName -ne $dll.BaseName }
Copy-Item $dll.FullName, $pdb $g -Force
foreach ($f in @($dll.Name, ($dll.BaseName + '.pdb'))) {
    if ((Get-FileHash (Join-Path $src $f)).Hash -ne (Get-FileHash (Join-Path $g $f)).Hash) { throw "kopya hash farki $f" }
}
$kalan = @()
foreach ($e in $eskiler) {
    try { Remove-Item $e.FullName -Force; "eski kaldirildi (arsivde): $($e.Name)" }
    catch { $kalan += $e.Name; "KILITLI (AutoCAD acik): $($e.Name)" }
}

$j = Get-Content (Join-Path $g 'surumler.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$h = (Get-FileHash $dll.FullName).Hash
foreach ($p in $j.Plugins) { if ($p.Module -eq 'ST4_Plan_ID_Ciz_2027') { $p.Name = $dll.Name; $p.Source = $dll.FullName; $p.SHA256 = $h } }
$files = [ordered]@{}
foreach ($pr in $j.Files.PSObject.Properties) { if ($pr.Name -notlike 'ST4_Plan_ID_Ciz_2027_*') { $files[$pr.Name] = $pr.Value } }
$files[$dll.Name] = [pscustomobject]@{ Hash = $h; Source = $dll.FullName }
$files[$dll.BaseName + '.pdb'] = [pscustomobject]@{ Hash = (Get-FileHash $pdb).Hash; Source = $pdb }
$j.Files = [pscustomobject]$files
$j.Updated = (Get-Date -Format 'yyyy-MM-dd HH:mm:ss')
$j | ConvertTo-Json -Depth 5 | Set-Content (Join-Path $g 'surumler.json') -Encoding UTF8
$yard = ($j.Plugins | Where-Object { $_.Module -eq 'ST4_Yardimci_2027' }).Name
[IO.File]::WriteAllText((Join-Path $g 'OKU.txt'), "Plan: $($dll.Name)`r`nYardimci: $yard`r`n", (New-Object Text.UTF8Encoding($true)))
"yayin: $($dll.Name) SHA256 $h"
"klasor: " + ((Get-ChildItem $g -Filter 'ST4_*').Name -join ', ')
if ($kalan.Count -gt 0) { "UYARI: kilitli eski dosyalar AutoCAD kapaninca silinmeli: " + ($kalan -join ', ') }
