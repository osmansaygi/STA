param([string]$Dwg,[string]$St4,[string]$Kutu,[string]$Pngc,[string]$Zon="",[string]$Etiket='g',[string]$Yuz='0',[string]$Basamak='',[string]$PlanDll='')
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$kopya="$d\out\gercek.dwg"; Copy-Item -LiteralPath $Dwg $kopya -Force
$scr="$d\out\gercek.scr"
@('SECURELOAD','0','_.NETLOAD',(F $PlanDll),'_.NETLOAD',(F "$d\probebin\KdzProbe.dll"),'KDZ_GERCEK','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$h=[IO.Path]::GetFileNameWithoutExtension($Dwg)+"_"+$Etiket
$env:KD_RESULT="$d\out\$h.txt"; $env:KD_PNG="$d\out\$h.png"; $env:KD_ST4=$St4; $env:KD_KUTU=$Kutu; $env:KD_PNGC=$Pngc; $env:KD_YUZ=$Yuz; $env:KD_ZON=$Zon; $env:KD_BASAMAK=$Basamak
Remove-Item $env:KD_RESULT -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i $kopya /s $scr /l en-US *> "$d\out\$h.console.log" } finally { Pop-Location }
"$h exit=$LASTEXITCODE"; Get-Content $env:KD_RESULT
