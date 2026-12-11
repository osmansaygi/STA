param([string]$St4='D:\projeler\projeler2026\tecen\makam_dekor_emirgazi\STATIK\MD_C_02.ST4',[string]$Sistem='Endustriyel',[string]$Cizim='Hepsi',[string]$Izgara='Evet',[string]$Ad='mdc',[string]$Statik='',[string]$Dll='')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$out=Join-Path $d 'out'; New-Item -ItemType Directory -Force $out | Out-Null
$env:KI_OLC="$out/$Ad-olc.txt"; Remove-Item $env:KI_OLC -ErrorAction SilentlyContinue
if(-not $Dll){ $Dll=(Get-ChildItem "$d/binPlan2027/ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName }
function Q([string]$s){'"'+$s.Replace('\','/')+'"'}
$dwg="$out/$Ad.dwg"; $pdf="$out/$Ad.pdf"; $scr="$out/$Ad.scr"; $log="$out/$Ad-console.log"; $err="$out/$Ad-err.log"
foreach($p in @($dwg,$pdf)){if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p}}
$sa=@(); if($Cizim -in 'Hepsi','KesitYok'){ if($Statik){ $sa=@('Evet',$Statik) } else { $sa=@('') } }
$c=@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',(Q $Dll),'-KALIPISKELESI',$St4,$Sistem,$Cizim,$Izgara)+$sa+@('0,0',($pdf.Replace('.pdf','_rapor.pdf').Replace('\','/')),'_.ZOOM','_E',
 ('(load '+(Q "$d/olc.lsp")+')'),'OLCHIZA','OLCKATMAN',
 '-PLOT','Y','','DWG To PDF.pc3','ISO full bleed A0 (841.00 x 1189.00 MM)','Millimeters','Landscape','N','Extents','Fit','Center','Y','acad.ctb','Y','N',($pdf.Replace('\','/')),'N','Y',
 '_.SAVEAS','2018',($dwg.Replace('\','/')),'_.QUIT','_Y')
$c | Set-Content $scr -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/s',(Q $scr),'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
if(!$p.WaitForExit(600000)){Stop-Process -Id $p.Id;Write-Output 'ZAMAN ASIMI'}
Write-Output "exit=$($p.ExitCode)"
Get-Content $log -Encoding Unicode | Where-Object { $_ -match 'KALIP|UYARI|rror|Hata|xception|Unknown|   at ' } | Select-Object -First 30
if(Test-Path $env:KI_OLC){ Get-Content $env:KI_OLC }
