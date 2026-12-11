$ErrorActionPreference='Stop'
$src=Get-Content -Raw "$PSScriptRoot/../../../ST4_Yardimci/KalipIskeleMetrajRunner.cs"
$start=$src.IndexOf('    internal sealed class KalipIskeleMetrajForm')
if($start -lt 0){throw 'Form kaynağı bulunamadı'}
$usings=([regex]::Matches($src,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Where-Object {$_ -notmatch 'Autodesk|BeykentOrtak'}) -join "`n"
($usings+"`nnamespace ST4Yardimci {`n"+$src.Substring($start)) | Set-Content "$PSScriptRoot/Form.generated.cs" -Encoding utf8
