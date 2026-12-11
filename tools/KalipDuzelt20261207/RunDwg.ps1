param([string]$Dwg,[string]$Etiket='dwg',[string]$Pngc='')
$d=$PSScriptRoot
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$scr="$d\out\dwg.scr"
@('SECURELOAD','0','_.NETLOAD',(F "$d\probebin\KdzProbe.dll"),'KDZ_DWG','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$h=[IO.Path]::GetFileNameWithoutExtension($Dwg)+"_"+$Etiket
$env:KD_RESULT="$d\out\$h.txt"; $env:KD_PNG="$d\out\$h.png"; $env:KD_DWG=$Dwg; $env:KD_PNGC=$Pngc
Remove-Item $env:KD_RESULT -ErrorAction SilentlyContinue
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> "$d\out\$h.console.log" } finally { Pop-Location }
"$h exit=$LASTEXITCODE"
