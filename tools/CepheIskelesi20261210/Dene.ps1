param([string]$St4='D:/projeler/projeler2026/ser_mimarlik/kos_idari/statik_20260610/KOS_D1_02.ST4',[string]$Ad='kos',[string]$Kat='',[string]$Zemin='',[string]$Ust='',[string]$Statik='',[string]$Aks='',[int]$Sure=240)
$d=$PSScriptRoot;$out="$d/out"
$dll=(Get-ChildItem "$d/binPlan2027/ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName.Replace('\','/')
$dwg="$out/$Ad.dwg".Replace('\','/'); $pdf="$out/${Ad}_rapor.pdf".Replace('\','/')
Remove-Item $dwg,$pdf -ErrorAction SilentlyContinue
@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',"`"$dll`"",'-CEPHEISKELESI',$St4,$Kat,$Zemin,$Ust,'',$Statik,$Aks,'0,0',$pdf,'_.SAVEAS','2018',"`"$dwg`"",'_.QUIT','_Y') | Set-Content "$out/dene.scr" -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/s',"`"$out/dene.scr`"",'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput "$out/dene.log" -RedirectStandardError "$out/dene.err"
if(!$p.WaitForExit($Sure*1000)){Stop-Process -Id $p.Id;'ZAMAN ASIMI'}
Get-Content "$out/dene.log" -Encoding Unicode | Where-Object { $_ -match 'CEPHEISKELESI|UYARI|B.LG.|Hata|hata|Exception|   at ' } | Select-Object -Last 30
