param([string]$Source,[string]$Name='t')
$d=$PSScriptRoot
$plan=(Get-ChildItem "$d\buildPlan" -Filter 'ST4_Plan_ID_Ciz_2027_*.dll' | Sort-Object Name | Select-Object -Last 1).FullName
$nat="$d\Native_out"
if(!(Test-Path "$nat\Native.dll")){ & dotnet build "$d\Native\Native.csproj" -c Debug -v quiet "-p:PlanDll=$plan" "-p:OutputPath=$nat\" "-p:BaseIntermediateOutputPath=$d\objNative\" | Out-Null; if($LASTEXITCODE -ne 0){throw 'Native build failed'} }
$scr="$d\$Name.scr"
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$($nat.Replace('\','/'))/Native.dll`r`nRY_DRAW`r`n_.QUIT`r`n_Y`r`n" | Set-Content $scr -Encoding ASCII -NoNewline
$env:SF_SOURCE=$Source;$env:SF_RESULT="$d\out\$Name.txt";$env:SF_DWG="$d\out\$Name.dwg"
New-Item -ItemType Directory -Force "$d\out" | Out-Null
Remove-Item "$d\out\$Name.txt","$d\out\$Name.dwg" -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$Name.console.log"
