param([Parameter(Mandatory)][string]$St4,[Parameter(Mandatory)][string]$Ad,[string]$PlanDll='',[string]$Mod='')
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
New-Item -ItemType Directory -Force "$d\out" | Out-Null
$scr="$d\out\$Ad.scr"
@('SECURELOAD','0','_.NETLOAD',('"'+$PlanDll.Replace('\','/')+'"'),'_.NETLOAD',('"'+"$d\Probe\bin\Debug\net10.0-windows\TakProbe.dll".Replace('\','/')+'"'),'TAK_TEST','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:KS_OUT="$d\out\$Ad"; $env:KS_ST4=$St4; $env:KS_MOD=$Mod
Remove-Item "$d\out\$Ad.txt","$d\out\$Ad.dwg" -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$Ad.console.log" } finally { Pop-Location }
"$Ad exit=$LASTEXITCODE"
