# DENEME2'yi Core Console 2027'de çizer; çıktı out\<ad>.txt(.donati.txt)
param([string[]]$St4,[string]$PlanDll='',[string]$Etiket='x')
$d=$PSScriptRoot
$kd=Join-Path $d '..\KalipDeneme2_20261024' | Resolve-Path
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\..\..\NETLOAD\GUNCEL_2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
New-Item -ItemType Directory -Force "$d\out" | Out-Null
$scr="$d\out\deneme2.scr"
@('SECURELOAD','0','_.NETLOAD',(F $PlanDll),'_.NETLOAD',(F "$d\probebin\Probe2.dll"),'KD2_KALIP','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
foreach($s in ($St4 -split ",")){
  $h=[IO.Path]::GetFileNameWithoutExtension($s)+"_"+$Etiket
  $env:KD_RESULT="$d\out\$h.txt"; $env:KD_MODE='DENEME2'; $env:KD_PNG="$d\out\$h.png"; $env:KD_ST4=$s
  Remove-Item $env:KD_RESULT -ErrorAction SilentlyContinue
  Push-Location "$d\out"
  try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$h.console.log" } finally { Pop-Location }
  "$h exit=$LASTEXITCODE " + $(if(Test-Path $env:KD_RESULT){(Get-Content $env:KD_RESULT | Select-String 'COMPLETE|FAIL|donati ms').Line -join ' '}else{'sonuc yok'})
}
