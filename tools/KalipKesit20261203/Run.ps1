# KALIPKESIT Core Console testi: kalıp DWG'sini açar, komutu verilen hatlarla çalıştırır, sonucu out\<ad>.dwg olarak kaydeder.
# Örnek: .Run.ps1 -Dwg ..gimliDoseme20261115slim_kalip_v4.dwg -Ad aslim -Hatlar "600,4370|4900,4370|600,6000|C;2360,500|2360,5350|-1500,500|D"  (hat: ilk|ikinci|yer|ad; hatlar ; ile)
param([Parameter(Mandatory=$true)][string]$Dwg,[string]$Ad='t',[string]$Hatlar)
$d=$PSScriptRoot; $f=$d.Replace('\','/'); $out="$d\out"; New-Item -ItemType Directory -Force $out | Out-Null
$Dll=(Get-ChildItem "$d\binYardimci2027\ST4_Yardimci_2027_*.dll" | Sort-Object LastWriteTime | Select-Object -Last 1).FullName.Replace('\','/')
$k=''
foreach($h in $Hatlar.Split(';')){ $p=$h.Split('|'); $k+="KALIPKESIT`r`n$($p[0])`r`n$($p[1])`r`n$($p[3])`r`n$($p[2])`r`n" }
$save="$f/out/$Ad.dwg"
Remove-Item "$out\$Ad.dwg" -ErrorAction SilentlyContinue
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$Dll`r`n$k"+"_.SAVEAS`r`n2018`r`n$save`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$out\$Ad.scr" -Encoding ASCII -NoNewline
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i (Resolve-Path $Dwg).Path /s "$out\$Ad.scr" /l en-US *> "$out\$Ad.console.log"
Get-Content "$out\$Ad.console.log" -Encoding Unicode | Select-String -Pattern 'KALIPKESIT|Uyar|Kesit boyu|rror|xception' | ForEach-Object { $_.Line }
if(Test-Path "$out\$Ad.dwg"){ "KAYIT: $out\$Ad.dwg" } else { "KAYIT YOK" }
