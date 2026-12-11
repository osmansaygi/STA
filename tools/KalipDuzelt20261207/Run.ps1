# KALIPDUZELT Core Console 2027 denemesi; çıktı out\<ad>_<etiket>.txt
param([switch]$YalnizF0,[string]$BosY="0.5",[string]$St4,[string]$PlanDll='',[string]$Etiket='x',[int]$Kopya=1)
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
New-Item -ItemType Directory -Force "$d\out" | Out-Null
$scr="$d\out\kdz.scr"
@('SECURELOAD','0','_.NETLOAD',(F $PlanDll),'_.NETLOAD',(F "$d\probebin\KdzProbe.dll"),'KDZ_TEST','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$h=[IO.Path]::GetFileNameWithoutExtension($St4)+"_"+$Etiket
$env:KD_RESULT="$d\out\$h.txt"; $env:KD_PNG="$d\out\$h.png"; $env:KD_ST4=$St4; $env:KD_KOPYA="$Kopya"; $env:KD_BOSY=$BosY; $env:KD_YALNIZ_F0=$(if($YalnizF0){"1"}else{"0"})
Remove-Item $env:KD_RESULT -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$h.console.log" } finally { Pop-Location }
"$h exit=$LASTEXITCODE"
Get-Content $env:KD_RESULT
