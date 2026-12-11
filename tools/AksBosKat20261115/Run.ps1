param([string]$Source,[string]$Name='t',[string]$PlanDll='',[string]$Mode='plan')
$d=$PSScriptRoot
$nat="$d\Native_$Name"
& dotnet build "$d\Native\Native.csproj" -c Debug -v quiet "-p:PlanDll=$PlanDll" "-p:OutputPath=$nat\" "-p:BaseIntermediateOutputPath=$d\objNative_$Name\" | Out-Null
if($LASTEXITCODE -ne 0){throw 'Native build failed'}
$scr="$d\$Name.scr"
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$($nat.Replace('\','/'))/Native.dll`r`nAK_DRAW`r`n_.QUIT`r`n_Y`r`n" | Set-Content $scr -Encoding ASCII -NoNewline
$env:SF_SOURCE=$Source;$env:SF_RESULT="$d\$Name.txt";$env:SF_DWG="$d\$Name.dwg";$env:AK_MODE=$Mode
Remove-Item "$d\$Name.txt","$d\$Name.dwg" -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\$Name.console.log"
