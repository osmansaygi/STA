param([string]$Ad='kos',[string]$Cikti='p1',[string]$P1='0,0',[string]$P2='5400,4600',[int]$Gen=3000)
$d=$PSScriptRoot;$out="$d\out"
$pdf="$out\$Cikti.pdf"; if(Test-Path $pdf){Remove-Item $pdf}
@('FILEDIA','0','-PLOT','Y','','DWG To PDF.pc3','ISO full bleed A0 (841.00 x 1189.00 MM)','Millimeters','Landscape','N','Window',$P1,$P2,'Fit','Center','Y','acad.ctb','Y','N',$pdf.Replace('\','/'),'N','Y','_.QUIT','_Y') | Set-Content "$out\plot.scr" -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/i',"`"$out\$Ad.dwg`"",'/s',"`"$out\plot.scr`"",'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput "$out\plot.log"
if(!$p.WaitForExit(90000)){Stop-Process -Id $p.Id;'ZAMAN ASIMI'}
$png="$out\png_$Cikti"; New-Item -ItemType Directory -Force $png | Out-Null
& powershell -NoProfile -ExecutionPolicy Bypass -File "$d\..\..\output\celik-platform\pdf2png.ps1" -Pdf $pdf -Cikti $png -Genislik $Gen
