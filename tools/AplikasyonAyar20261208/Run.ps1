# Core Console 2027: KOLONST4 ayar düğmeleri denemesi. Çıktı out\<Ad>.*
param([Parameter(Mandatory)][string]$St4,[Parameter(Mandatory)][string]$Ad,[string]$PlanDll='',[switch]$O25,[switch]$Form)
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\..\KolonDuseySecenek20261208\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
New-Item -ItemType Directory -Force "$d\out" | Out-Null
$scr="$d\out\$Ad.scr"
@('SECURELOAD','0','_.NETLOAD',('"'+$PlanDll.Replace('\','/')+'"'),'_.NETLOAD',('"'+"$d\Probe\bin\Debug\net10.0-windows\AplProbe.dll".Replace('\','/')+'"'),'APL_TEST','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:AP_OUT="$d\out\$Ad"; $env:AP_ST4=$St4; $env:AP_O25=$(if($O25){'1'}else{'0'}); $env:AP_FORM=$(if($Form){'1'}else{'0'})
Remove-Item "$d\out\$Ad.txt" -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$Ad.console.log" } finally { Pop-Location }
"$Ad exit=$LASTEXITCODE"
Get-Content "$d\out\$Ad.txt" | Select-Object -First 60
