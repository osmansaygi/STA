# Core Console 2027: gerçek HHO_SU kopyasında -(GENELMETRAJ|DONATIMETRAJ) (ALL seçim + HHO_01.st4 + Excel) → yeni tablolar PNG/TXT.
param([string]$Dwg="$PSScriptRoot/cc/hho.dwg",[string]$St4='D:/projeler/projeler2026/ahmet_kustepe/hasan_huseyin_ozgul/statik/HHO_01.st4',[string]$Ad='hho')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$dll=(Get-ChildItem "$d/binYardimci2027/ST4_Yardimci_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
$native="$d/Native/bin/Debug/net10.0-windows/Native.dll"
function Q([string]$s){'"'+$s.Replace('\','/')+'"'}
$env:ST_PNG="$d/cc/$Ad.png"; $env:ST_TXT="$d/cc/$Ad.txt"
$xlsx="$d/cc/$Ad.xlsx"
foreach($p in @($env:ST_PNG,$env:ST_TXT,$xlsx)){ if(Test-Path $p){Remove-Item $p} }
$scr="$d/cc/$Ad.scr"; $log="$d/cc/$Ad-console.log"; $err="$d/cc/$Ad-err.log"
@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',(Q $dll),'_.NETLOAD',(Q $native),'GM_MARK','DONATIMETRAJTOPLAMKAT','ALL','','-20000,9000','GM_RENDER','_.QUIT','_Y') | Set-Content $scr -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/i',(Q $Dwg),'/s',(Q $scr),'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
if(!$p.WaitForExit(180000)){Stop-Process -Id $p.Id;throw 'Core Console 180 sn içinde bitmedi'}
"exit=$($p.ExitCode)"
Get-Content $log -Encoding Unicode | Select-String '(GENELMETRAJ|DONATIMETRAJ)' | ForEach-Object { $_.Line }
