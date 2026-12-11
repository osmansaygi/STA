# KAPAK ↔ proje kartı Core Console denemesi: kartlı klasördeki statik DWG açılır, -KAPAK mimari okumadan çalıştırılır.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\KapakKart20261211\Run.ps1 -Dwg <kartli klasordeki statik.dwg> -Name <ad>
param([Parameter(Mandatory)][string]$Dwg, [string]$Name = 'kart', [int]$SureSn = 240)
$ErrorActionPreference = 'Stop'
$d = $PSScriptRoot
$dll = (Get-ChildItem "$d\binYardimci2027\ST4_Yardimci_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
$cikti = "$d\cikti"; New-Item -ItemType Directory -Force $cikti | Out-Null
function F([string]$p) { '"' + $p.Replace([string][char]92, '/') + '"' }
$scr = "$cikti\$Name.scr"; $outDwg = "$cikti\$Name.dwg"; $log = "$cikti\$Name.console.log"
Remove-Item $outDwg, $log -ErrorAction SilentlyContinue
@('SECURELOAD', '0', 'FILEDIA', '0', '_.NETLOAD', (F $dll), '-KAPAK', '', 'Proje', '', '0,0', '_.SAVEAS', '2018', (F $outDwg), '_.QUIT', '_Y') | Set-Content -Encoding Default $scr
$p = Start-Process -FilePath 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' -ArgumentList @('/i', "`"$Dwg`"", '/s', "`"$scr`"", '/l', 'en-US') -RedirectStandardOutput $log -NoNewWindow -PassThru
if (-not $p.WaitForExit($SureSn * 1000)) { $p.Kill(); "SURE ASIMI" } else { "exit=$($p.ExitCode)" }
"dll=$(Split-Path $dll -Leaf) dwg=$(Test-Path $outDwg)"
