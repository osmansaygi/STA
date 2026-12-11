param([string]$St4='D:\projeler\projeler2026\ser_mimarlik\kos_idari\statik_20260610\KOS_D1_02.ST4',[string]$Sistem='Endustriyel',[string]$Cizim='Hepsi',[string]$Izgara='Evet',[string]$Ad='kos',[string]$Statik='',[string]$Pencere='')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$out=Join-Path $d 'out'; New-Item -ItemType Directory -Force $out | Out-Null
$env:KI_IZ="$out/iz.txt"; Remove-Item $env:KI_IZ -ErrorAction SilentlyContinue
$dll=(Get-ChildItem "$d/binPlan2027/ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
function Q([string]$s){'"'+$s.Replace('\','/')+'"'}
$dwg="$out/$Ad.dwg"; $pdf="$out/$Ad.pdf"; $scr="$out/$Ad.scr"; $log="$out/$Ad-console.log"; $err="$out/$Ad-err.log"
foreach($p in @($dwg,$pdf)){if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p}}
$sa=@(); if($Cizim -in 'Hepsi','KesitYok'){ if($Statik){ $sa=@('Evet',$Statik) } else { $sa=@('') } }
$alan=if($Pencere){@('Window')+$Pencere.Split(';')}else{@('Extents')}
$c=@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',(Q $dll),'-KALIPISKELESI',$St4,$Sistem,$Cizim,$Izgara)+$sa+@('0,0','','_.ZOOM','_E',
 '-PLOT','Y','','DWG To PDF.pc3','ISO full bleed A0 (841.00 x 1189.00 MM)','Millimeters','Landscape','N')+$alan+@('Fit','Center','Y','acad.ctb','Y','N',($pdf.Replace('\','/')),'N','Y',
 '_.SAVEAS','2018',($dwg.Replace('\','/')),'_.QUIT','_Y')
$c | Set-Content $scr -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/s',(Q $scr),'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
if(!$p.WaitForExit(120000)){Stop-Process -Id $p.Id;Write-Output 'ZAMAN ASIMI'}
Write-Output "exit=$($p.ExitCode)"
Get-Content $log -Encoding Unicode | Where-Object { $_ -match 'KALIP|UYARI|rror|Hata|xception|Unknown|   at ' } | Select-Object -First 40
Get-ChildItem $out | Select-Object Name,Length
