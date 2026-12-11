param([string]$Cmd='ST4KATMANTEMIZLE')
$d=$PSScriptRoot;$out="$d/out"
$dll=(Get-ChildItem "$d/binPlan2027/ST4_Plan_ID_Ciz_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName.Replace('\','/')
@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',"`"$dll`"",$Cmd,'','','_.QUIT','_Y') | Set-Content "$out/dene.scr" -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/s',"`"$out/dene.scr`"",'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput "$out/dene.log" -RedirectStandardError "$out/dene.err"
if(!$p.WaitForExit(40000)){Stop-Process -Id $p.Id;'ZAMAN ASIMI'}
Get-Content "$out/dene.log" -Encoding Unicode | Select-Object -Last 8
