# Bir DWG'yi (salt okunur kopyası üzerinden) Core Console'da açıp out\<Name>.dump.txt dökümünü üretir.
param([string]$Dwg,[string]$Name)
$ErrorActionPreference='Stop'
$d=$PSScriptRoot; $out="$d\out"; New-Item -ItemType Directory -Force $out | Out-Null
$probe="$d\Probe\bin\Debug\net10.0-windows\Probe.dll"
$kopya="$out\$Name.ref.dwg"; Copy-Item $Dwg $kopya -Force
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$scr="$out\$Name.dump.scr"
@('SECURELOAD','0','_.NETLOAD',(F $probe),'MI_DUMP','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$env:MI_DUMP_OUT="$out\$Name.dump.txt"; Remove-Item $env:MI_DUMP_OUT -ErrorAction SilentlyContinue
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i $kopya /s $scr /l en-US *> "$out\$Name.dump.console.log"
"exit=$LASTEXITCODE"; if(Test-Path $env:MI_DUMP_OUT){ (Get-Item $env:MI_DUMP_OUT).Length } else { 'dokum yok' }
