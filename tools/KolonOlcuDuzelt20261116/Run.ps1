param([string]$Source,[string]$Name="t",[string]$Scale="50",[string]$View="300,500,2100,1900")
$d=$PSScriptRoot; $f=$d.Replace('\','/')
$plan=(Get-ChildItem "$d\..\..\NETLOAD\GUNCEL_2027\ST4_Plan_ID_Ciz_2027_*.dll" | Select-Object -Last 1).FullName
$yar=(Get-ChildItem "$d\binYardimci2027\ST4_Yardimci_2027_*.dll" | Sort-Object LastWriteTime | Select-Object -Last 1).FullName.Replace('\','/')
& dotnet build "$d\Native\Native.csproj" -c Debug -v quiet "-p:PlanDll=$plan" "-p:OutputPath=$d\NativeBin\" "-p:BaseIntermediateOutputPath=$d\objNative\" | Out-Null
if($LASTEXITCODE -ne 0){throw 'Native build failed'}
$K="KOLONOLCUDUZELT`r`nALL`r`n`r`nKO_DIMS`r`n"
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$f/NativeBin/Native.dll`r`nKO_DRAW`r`nKO_DIMS`r`nKO_PNG`r`n_.NETLOAD`r`n$yar`r`n$K"+"KO_SHIFT`r`n$K$K"+"KO_CHECK`r`nKO_PNG`r`nKO_SAVE`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$d\$Name.scr" -Encoding ASCII -NoNewline
$env:KO_SOURCE=$Source;$env:KO_RESULT="$d\$Name.txt";$env:KO_DWG="$d\out\$Name.dwg";$env:KO_SCALE=$Scale;$env:KO_PNG="$d/out/$Name";$env:KO_VIEW=$View
Remove-Item "$d\$Name.txt","$d\out\$Name.dwg" -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s "$d\$Name.scr" /l en-US *> "$d\$Name.console.log"
Get-Content "$d\$Name.txt"
Select-String -Path "$d\$Name.console.log" -Pattern 'KOLONOLCUDUZELT:' -Encoding Unicode | ForEach-Object { $_.Line }
