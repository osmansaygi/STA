param([switch]$FormOnly,[ValidateSet('Normal','MissingBase')][string]$Case='Normal')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$dll=(Get-ChildItem "$d/binYardimci2027/ST4_Yardimci_2027_*.dll" | Sort-Object Name | Select-Object -Last 1).FullName
$native="$d/Native/bin/Debug/net10.0-windows/Native.dll"
function Q([string]$s){'"'+$s.Replace('\','/')+'"'}
$suffix=if($Case -eq 'MissingBase'){'-missing'}else{''}
$env:KS_EXPECT_PARTIAL=if($Case -eq 'MissingBase'){'1'}else{'0'}
$env:KS_ST4=if($Case -eq 'MissingBase'){"$d/missing-base.st4"}else{"$d/normal.st4"}
$env:KS_RESULT="$d/native-result$suffix.txt"
$env:KS_FORMPNG="$d/form.png"
$env:ST_PNG="$d/table$suffix.png"
$env:ST_TXT="$d/table$suffix.txt"
$dwg="$d/normal$suffix.dwg"
$scr=if($FormOnly){"$d/form-native.scr"}else{"$d/native$suffix.scr"}
$log=if($FormOnly){"$d/form-native-console.log"}else{"$d/native$suffix-console.log"}
$err=if($FormOnly){"$d/form-native-error.log"}else{"$d/native$suffix-error.log"}
$commands=@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',(Q $dll),'_.NETLOAD',(Q $native))
if($FormOnly){$commands+=@('KS_FORM')}else{
    foreach($path in @($env:KS_RESULT,$dwg,$env:ST_PNG,$env:ST_TXT)){if(Test-Path -LiteralPath $path){Remove-Item -LiteralPath $path}}
    $commands+=@('-KALIPISKELEMETRAJ',$env:KS_ST4,'0,0','KS_CHECK','ST_RENDER','_.QSAVE',$dwg)
}
($commands+@('_.QUIT','_Y')) | Set-Content $scr -Encoding utf8
$p=Start-Process -FilePath 'C:/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe' -ArgumentList @('/s',(Q $scr),'/l','en-US') -WindowStyle Hidden -PassThru -RedirectStandardOutput $log -RedirectStandardError $err
if(!$p.WaitForExit(45000)){Stop-Process -Id $p.Id;throw 'Core Console 45 saniyede tamamlanmadı'}
Write-Output "Core Console exit=$($p.ExitCode)"
if($p.ExitCode -ne 0){Get-Content $log -Encoding Unicode -Tail 15;throw 'Core Console başarısız sonlandı'}
if($FormOnly){if(!(Test-Path $env:KS_FORMPNG)){throw 'Form PNG oluşmadı'};Get-Content ($env:KS_FORMPNG+'.stages.txt')}
else{if(!(Test-Path $env:KS_RESULT)){Get-Content $log -Encoding Unicode -Tail 35;throw 'Native doğrulama sonucu oluşmadı'};Get-Content $env:KS_RESULT}
