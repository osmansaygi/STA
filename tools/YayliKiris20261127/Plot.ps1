param([string]$Dwg,[string]$Win,[string]$Out)
$d=$PSScriptRoot; $w=$Win.Split(',')
$png=(Join-Path $d "$Out.png").Replace('\','/')
Remove-Item $png -ErrorAction SilentlyContinue
$scr="$d\p_$Out.scr"
"FILEDIA`r`n0`r`n-PLOT`r`nY`r`nModel`r`nPublishToWeb PNG.pc3`r`nSun Hi-Res (1600.00 x 1280.00 Pixels)`r`nLandscape`r`nN`r`nWindow`r`n$($w[0]),$($w[1])`r`n$($w[2]),$($w[3])`r`nFit`r`nCenter`r`nY`r`nmonochrome.ctb`r`nY`r`nA`r`n$png`r`nN`r`nY`r`n_.QUIT`r`n_Y`r`n" | Set-Content $scr -Encoding ASCII -NoNewline
& 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i "$d\$Dwg" /s $scr /l en-US *> "$d\p_$Out.log"
Test-Path $png
