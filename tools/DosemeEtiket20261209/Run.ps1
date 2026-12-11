param([string]$Mode='KALIP50',[string]$St4='D:\projeler\projeler2026\void\piri_reis\STATIK_C\PR_CD_02.ST4')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$scr="$d\$Mode.scr"
@('SECURELOAD','0','_.NETLOAD',(F $PlanDll),'_.NETLOAD',(F "$d\Native\bin\Debug\net10.0-windows\Native.dll"),'KD_KALIP','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:KD_RESULT="$d\$Mode.txt"; $env:KD_MODE=$Mode; $env:KD_PNGNAME=$Mode; $env:KD_PNG="$d/$Mode.png"; if($env:PNGC){$env:KD_PNGC=$env:PNGC}; $env:KD_ST4=$St4
Remove-Item $env:KD_RESULT -ErrorAction SilentlyContinue
Push-Location $d
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\$Mode.console.log" } finally { Pop-Location }
"exit=$LASTEXITCODE"
if(Test-Path $env:KD_RESULT){Get-Content $env:KD_RESULT | Where-Object { $_ -notmatch '^E ' } | Select-Object -First 30}else{'sonuc yok'}
