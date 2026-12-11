# Core Console 2027: KIRISACILIMLARI çiroz denemesi. Çıktı out\<Ad>.*
param([Parameter(Mandatory)][string]$St4,[Parameter(Mandatory)][string]$Ad,[string]$PlanDll='',[switch]$Ciroz,[switch]$Form)
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
New-Item -ItemType Directory -Force "$d\out" | Out-Null
$scr="$d\out\$Ad.scr"
@('SECURELOAD','0','_.NETLOAD',('"'+$PlanDll.Replace('\','/')+'"'),'_.NETLOAD',('"'+"$d\Probe\bin\Debug\net10.0-windows\CirozProbe.dll".Replace('\','/')+'"'),'KC_TEST','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:KC_OUT="$d\out\$Ad"; $env:KC_ST4=$St4; $env:KC_CIROZ=$(if($Ciroz){'1'}else{'0'}); $env:KC_FORM=$(if($Form){'1'}else{'0'})
Remove-Item "$d\out\$Ad.txt" -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$Ad.console.log" } finally { Pop-Location }
"$Ad exit=$LASTEXITCODE"
Get-Content "$d\out\$Ad.txt"
