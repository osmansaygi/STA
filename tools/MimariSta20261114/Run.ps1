# MIMARISTA Core Console denemesi: -Name <dwg/ad> [-Win "x0,y0,x1,y1;..."] [-Sinif "katman=Sinif;.."] [-View "x0,y0,x1,y1"]
param([string]$Name='emre',[string]$Win='',[string]$Sinif='',[string]$View='',[string]$Tag='t',[int]$W=2400,[string]$Dll='',[switch]$Yalniz)
$d=$PSScriptRoot; $f=$d.Replace('\','/')
if(!$Dll){$Dll=(Get-ChildItem "$d\binYardimci2027\ST4_Yardimci_2027_*.dll" | Sort-Object LastWriteTime | Select-Object -Last 1).FullName}
$out="$d\out"; New-Item -ItemType Directory -Force $out | Out-Null
$core='C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe'
$dwg="$out\$Name.$Tag.dwg"
if(!$Yalniz){
  $env:MS_OUT="$out\$Name.$Tag.rapor.txt"; $env:MS_DWG=$dwg; $env:MS_WIN=$Win; $env:MS_SINIF=$Sinif
  Remove-Item $env:MS_OUT,$dwg -ErrorAction SilentlyContinue
  "SECURELOAD`r`n0`r`n_.NETLOAD`r`n$($Dll.Replace('\','/'))`r`n_.NETLOAD`r`n$f/Dump/bin/Debug/net10.0-windows/Dump.dll`r`nMS_TEST`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$out\a.scr" -Encoding ASCII -NoNewline
  & $core /i "$d\dwg\$Name.dwg" /s "$out\a.scr" /l en-US *> "$out\$Name.$Tag.con1.log"
  if(Test-Path $env:MS_OUT){ Get-Content $env:MS_OUT -Encoding UTF8 } else { 'RAPOR YOK'; Get-Content "$out\$Name.$Tag.con1.log" -Tail 15 }
}
if(Test-Path $dwg){
  $env:MS_OUT="$out\$Name.$Tag.dump.txt"; $env:MS_PNG="$out\$Name.$Tag.png"; $env:MS_VIEW=$View; $env:MS_W="$W"
  "SECURELOAD`r`n0`r`n_.NETLOAD`r`n$f/Dump/bin/Debug/net10.0-windows/Dump.dll`r`nMS_DUMP`r`nMS_PNG`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$out\b.scr" -Encoding ASCII -NoNewline
  & $core /i $dwg /s "$out\b.scr" /l en-US *> "$out\$Name.$Tag.con2.log"
  Get-Content "$out\$Name.$Tag.png.txt"
}
