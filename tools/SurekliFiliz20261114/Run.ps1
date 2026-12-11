param([string]$Source="D:\projeler\projeler2026\k$([char]0x131)z$([char]0x131)lkaya\20827_2_TICARI\STATIK\CK_20827_2_02.ST4",[string]$Name='ck02',[string]$PlanDll='')
$d=$PSScriptRoot
$plan=(Get-ChildItem "$d\buildPlan\ST4_Plan_ID_Ciz_2027_*.dll" | Sort LastWriteTime | Select -Last 1).FullName
if($PlanDll){$plan=$PlanDll}
& dotnet build "$d\Native\Native.csproj" -c Debug -v quiet "-p:PlanDll=$plan" | Out-Null
if($LASTEXITCODE -ne 0){throw 'Native build failed'}
$scr="$d\$Name.scr"
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$($d.Replace('\','/'))/Native/bin/Debug/net10.0-windows/Native.dll`r`nSF_DRAW`r`n_.QUIT`r`n_Y`r`n" | Set-Content $scr -Encoding ASCII -NoNewline
$env:SF_SOURCE=$Source;$env:SF_RESULT="$d\$Name.txt";$env:SF_DWG="$d\$Name.dwg"
Remove-Item "$d\$Name.txt","$d\$Name.dwg" -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\$Name.console.log"
"Plan DLL: $plan"
