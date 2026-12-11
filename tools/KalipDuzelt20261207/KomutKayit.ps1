# Gerçek komut kaydı denetimi: DLL'i NETLOAD eder, KALIPDUZELT komutlarını komut satırından çağırır (yansıma yok).
param([string]$PlanDll,[string]$Etiket='kayit')
$d=$PSScriptRoot
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
$scr="$d\out\kayit.scr"
@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',(F $PlanDll),'KALIPDUZELTDONATI','','','KALIPDUZELTSINIR','_.QUIT','_Y') | Set-Content -Encoding ascii $scr
$log="$d\out\kayit_$Etiket.log"
Push-Location "$d\out"
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /s $scr /l en-US *> $log } finally { Pop-Location }
$t=[IO.File]::ReadAllText($log,[Text.Encoding]::Unicode)
$bilinmeyen=([regex]::Matches($t,'Unknown command')).Count
$cevap=([regex]::Matches($t,'KALIPDUZELT|seçim yapılmadı|secim yapilmadi|Kat s|Bo.luk|Merdiven')).Count
"$Etiket bilinmeyen=$bilinmeyen yanit=$cevap"
($t -split "`n") | Where-Object { $_ -match 'Unknown|KALIPDUZELT|seçim|Lisans|lisans' } | Select-Object -First 12
