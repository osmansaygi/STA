param([string]$Dwg,[string]$View,[string]$Tag)
$d=$PSScriptRoot; $f=$d.Replace('\','/')
$env:MS_OUT="$d\out\$Tag.dump.txt"; $env:MS_PNG="$d\out\$Tag.png"; $env:MS_VIEW=$View; $env:MS_W="1800"
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$f/../MimariSta20261114/Dump/bin/Debug/net10.0-windows/Dump.dll`r`nMS_PNG`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$d\png.scr" -Encoding ASCII -NoNewline
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i $Dwg /s "$d\png.scr" /l en-US *> "$d\out\$Tag.png.log"
Get-Content "$d\out\$Tag.png.txt" -ErrorAction SilentlyContinue
