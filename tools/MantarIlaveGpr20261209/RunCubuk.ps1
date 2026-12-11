# MANTARDOSEME (formsuz) + pencere içindeki ilave kutularını Yardımcı RADYEILAVE ile çubuğa çevir.
param([string]$Name='saner_cubuk',[string]$St4='D:\projeler\projeler2026\oncan_mimarlik\saner\statik\SANER_01.ST4',[string]$Win='19500,300,24600,2600',[switch]$Duzen)
$ErrorActionPreference='Stop'
$d=$PSScriptRoot; $out="$d\out"
$PlanDll=(Get-ChildItem "$d\buildPlan\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
$YrdDll=(Get-ChildItem "$d\buildYrd\ST4_Yardimci_2027_2*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
$probe="$d\Probe\bin\Debug\net10.0-windows\Probe.dll"
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$dwg="$out\$Name.dwg"; Remove-Item $dwg -ErrorAction SilentlyContinue
$scr="$out\$Name.scr"
@('SECURELOAD','0','_.NETLOAD',(F $PlanDll),'_.NETLOAD',(F $YrdDll),'_.NETLOAD',(F $probe),'MI_RUN','MI_CUBUK','_.SAVEAS','2018',$dwg,'_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:MI_RESULT="$out\$Name.txt"; $env:MI_ST4=$St4; $env:MI_ILAVESIZ='0'; $env:MI_LOG="$out\$Name.ilave.txt"; $env:MI_WIN=$Win; $env:MI_DUZEN=$(if($Duzen){'1'}else{'0'})
Remove-Item $env:MI_RESULT,$env:MI_LOG -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$out\$Name.console.log"
"exit=$LASTEXITCODE plan=$PlanDll yrd=$YrdDll"
Get-Content $env:MI_RESULT | Select-String 'Yardimci=|kutuNesne|CUBUK|HATA|^OK'
