param([string]$Dwg)
$d=$PSScriptRoot;$out="$d\out"; Remove-Item "$out\dump.txt" -ErrorAction SilentlyContinue
@('SECURELOAD','0','(load "C:/Users/BEYKENT/Documents/CURSOR/Osman_donusum/tools/CepheIskelesi20261210/out/dump.lsp")','DUMPX','_.QUIT','_Y') | Set-Content "$out\dump.scr" -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/i',"`"$Dwg`"",'/s',"`"$out\dump.scr`"",'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput "$out\dump.log"
if(!$p.WaitForExit(60000)){Stop-Process -Id $p.Id;'ZAMAN ASIMI'}
