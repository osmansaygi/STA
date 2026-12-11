# Core Console 2027: KOLONDUSEY seçenek denemesi. Çıktı out\<Ad>.*
# -Opt "dengele=1;net=6;govde=20;iz=1;alin=1"  -Png "SZ-67;SZ-17" (yazı içeren kesit çevresi)  -KatKat  -Form
param([Parameter(Mandatory)][string]$St4,[Parameter(Mandatory)][string]$Ad,[string]$PlanDll='',[string]$Opt='',[string]$Png='',[switch]$KatKat,[switch]$Form)
$d=$PSScriptRoot
if(-not $PlanDll){$PlanDll=(Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName}
New-Item -ItemType Directory -Force "$d\out" | Out-Null
$scr="$d\out\$Ad.scr"
@('SECURELOAD','0','_.NETLOAD',('"'+$PlanDll.Replace('\','/')+'"'),'_.NETLOAD',('"'+"$d\Probe\bin\Debug\net10.0-windows\KdsProbe.dll".Replace('\','/')+'"'),'KDS_TEST','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:KS_OUT="$d\out\$Ad"; $env:KS_ST4=$St4; $env:KS_OPT=$Opt; $env:KS_PNG=$Png; $env:KS_KAT=$(if($KatKat){'1'}else{'0'}); $env:KS_FORM=$(if($Form){'1'}else{'0'})
Remove-Item "$d\out\$Ad.txt" -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$Ad.console.log" } finally { Pop-Location }
"$Ad exit=$LASTEXITCODE"
Get-Content "$d\out\$Ad.txt" | Select-Object -First 60
