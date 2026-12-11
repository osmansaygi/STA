param([string]$Dwg,[string]$Ara='',[string]$Zon='',[string]$Katman='',[string]$Pngc='',[string]$Etiket='zon')
$d=$PSScriptRoot
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$scr="$d\out\zon.scr"
@('SECURELOAD','0','_.NETLOAD',(F "$d\probebin\KdzProbe.dll"),'KDZ_ZON','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$h=[IO.Path]::GetFileNameWithoutExtension($Dwg)+"_"+$Etiket
$env:KD_RESULT="$d\out\$h.txt"; $env:KD_PNG="$d\out\$h.png"; $env:KD_ARA=$Ara; $env:KD_ZON=$Zon; $env:KD_KATMAN=$Katman; $env:KD_PNGC=$Pngc
Remove-Item $env:KD_RESULT -ErrorAction SilentlyContinue
$kopya="$d\out\zon_kopya.dwg"; Copy-Item -LiteralPath $Dwg $kopya -Force
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i $kopya /s $scr /l en-US /readonly *> "$d\out\$h.console.log" } finally { Pop-Location }
"$h exit=$LASTEXITCODE"
