param([string]$Name='yeni',[int]$Yuz=0,[string]$Cmd='TEMEL_DRAW',[string]$St4='D:\projeler\projeler2026\oncan_mimarlik\beysehir_ticari\SON_STATIK\BYS_T9.ST4',[string]$PlanDll='')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot; $out="$d\out"
$dll=$PlanDll
if(-not $dll){$dll=(Get-ChildItem "$d\buildPlan\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object LastWriteTime | Select-Object -Last 1).FullName}
$nts=Join-Path (Split-Path $dll) 'NetTopologySuite.dll'
$bin="$d\nbin_$Name"
& dotnet build "$d\Native\Native.csproj" -c Release -v q "-p:PlanDll=$dll" "-p:NtsDll=$nts" "-p:OutputPath=$bin\" "-p:BaseIntermediateOutputPath=$d\nobj_$Name\" | Out-Null
if($LASTEXITCODE -ne 0){throw 'native build'}
$scr="$out\$Name.scr"
@('SECURELOAD','0','_.NETLOAD',("$bin\Native.dll").Replace('\','/'),$Cmd,'_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:KD_RESULT="$out\$Name.txt"; $env:KD_SOURCE=$St4; $env:KD_DWG="$out\$Name.dwg"; $env:KD_100="$Yuz"
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$out\$Name.console.log"
Get-Content $env:KD_RESULT
