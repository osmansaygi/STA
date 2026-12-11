# Core Console 2027: verilen DLL(ler) + Probe ile OS_* komutu. Sonuç reg\<Name>.txt (+ .dims).
param([string]$Cmd='OS_KIRIS',[string]$Name='kiris',[string[]]$Dll=@(),[string]$St4='',[string]$P100='0')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot; $reg="$d\reg"; New-Item -ItemType Directory -Force $reg | Out-Null
$probe=Join-Path $d 'Probe\bin\Debug\net10.0-windows\Probe.dll'
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$lines=@('SECURELOAD','0')
foreach($x in ($Dll -join ";").Split(";")){ if(!$x){continue}; $lines+='_.NETLOAD'; $lines+=(F $x) }
$lines+=@('_.NETLOAD',(F $probe),$Cmd,'_.QUIT','_Y')
$scr="$reg\$Name.scr"; $lines | Set-Content -Encoding ascii $scr
$env:OS_RESULT="$reg\$Name.txt"; $env:OS_ST4=$St4; $env:OS_P100=$P100
Remove-Item $env:OS_RESULT,"$($env:OS_RESULT).dims" -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$reg\$Name.console.log"
"exit=$LASTEXITCODE"
if(Test-Path $env:OS_RESULT){Get-Content $env:OS_RESULT}else{'sonuc yok'}
