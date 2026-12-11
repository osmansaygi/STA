param([string]$Source,[string]$Name='t',[string]$PlanDll='',[string]$Mode='kalip',[string]$Png='')
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
$nat="$d\Native_$Name"
& dotnet build "$d\Native\Native.csproj" -c Debug -v quiet "-p:PlanDll=$PlanDll" "-p:OutputPath=$nat\" "-p:BaseIntermediateOutputPath=$d\objNative_$Name\" | Out-Null
if($LASTEXITCODE -ne 0){throw 'Native build failed'}
$scr="$d\$Name.scr"
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$($nat.Replace('\','/'))/Native.dll`r`nEG_DRAW`r`n_.QUIT`r`n_Y`r`n" | Set-Content $scr -Encoding ASCII -NoNewline
$env:SF_SOURCE=$Source;$env:SF_RESULT="$d\$Name.txt";$env:SF_DWG="$d\$Name.dwg";$env:SF_DUMP="$d\$Name.dump.txt";$env:EG_MODE=$Mode;$env:EG_PNG=$Png
Remove-Item "$d\$Name.txt","$d\$Name.dwg","$d\$Name.dump.txt" -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\$Name.console.log"
"dll=$PlanDll"
if(Test-Path "$d\$Name.txt"){Get-Content "$d\$Name.txt" | Where-Object {$_ -notlike 'KC|*'}}else{'sonuc yok'}
