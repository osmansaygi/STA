param([string]$Dwg,[string]$Ad,[int]$Gen=3200,[string]$Pencere='')
$d=$PSScriptRoot;$out="$d\out"; New-Item -ItemType Directory -Force $out | Out-Null
$kop="$out\$Ad.dwg"; Copy-Item -LiteralPath $Dwg $kop -Force
$pdf="$out\$Ad.pdf"; if(Test-Path $pdf){Remove-Item $pdf}
$alan=if($Pencere){@('Window')+$Pencere.Split(';')}else{@('Extents')}
(@('FILEDIA','0','_.ZOOM','_E','-PLOT','Y','','DWG To PDF.pc3','ISO full bleed A0 (841.00 x 1189.00 MM)','Millimeters','Landscape','N')+$alan+@('Fit','Center','Y','acad.ctb','Y','N',$pdf.Replace('\','/'),'N','Y','_.QUIT','_Y')) | Set-Content "$out\plot_$Ad.scr" -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/i',"`"$kop`"",'/s',"`"$out\plot_$Ad.scr`"",'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput "$out\plot_$Ad.log"
if(!$p.WaitForExit(120000)){Stop-Process -Id $p.Id;'ZAMAN ASIMI'}
$png="$out\png_$Ad"; New-Item -ItemType Directory -Force $png | Out-Null
& powershell -NoProfile -ExecutionPolicy Bypass -File "$d\..\..\output\celik-platform\pdf2png.ps1" -Pdf $pdf -Cikti $png -Genislik $Gen
Get-ChildItem $png | Select-Object FullName
