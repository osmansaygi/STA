# Mantar ilave: Plan DLL + Probe ile MANTARDOSEME (formsuz); DWG + döküm out\<Name>.*
param([string]$Name='saner',[string]$PlanDll='',[string]$St4='D:\projeler\projeler2026\oncan_mimarlik\saner\statik\SANER_01.ST4',[switch]$Ilavesiz,
  [string]$AltCap='',[string]$AltAr='',[string]$UstCap='',[string]$UstAr='')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot; $out="$d\out"; New-Item -ItemType Directory -Force $out | Out-Null
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\buildPlan\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
$probe="$d\Probe\bin\Debug\net10.0-windows\Probe.dll"
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$dwg="$out\$Name.dwg"; Remove-Item $dwg -ErrorAction SilentlyContinue
$scr="$out\$Name.scr"
@('SECURELOAD','0','_.NETLOAD',(F $PlanDll),'_.NETLOAD',(F $probe),'MI_RUN','_.SAVEAS','2018',$dwg,'_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:MI_RESULT="$out\$Name.txt"; $env:MI_ST4=$St4; $env:MI_ILAVESIZ=$(if($Ilavesiz){'1'}else{'0'}); $env:MI_LOG="$out\$Name.ilave.txt"
$env:MI_ALTCAP=$AltCap; $env:MI_ALTAR=$AltAr; $env:MI_USTCAP=$UstCap; $env:MI_USTAR=$UstAr
Remove-Item $env:MI_RESULT,$env:MI_LOG -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$out\$Name.console.log"
"exit=$LASTEXITCODE dll=$PlanDll"
if(Test-Path $env:MI_RESULT){Get-Content $env:MI_RESULT | Select-String -NotMatch '^say '}else{'sonuc yok'}
