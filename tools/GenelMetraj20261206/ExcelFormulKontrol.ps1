# GENELMETRAJ Excel formül kontrolü: önbellek değeri = Excel hesabı, hata yok; pafta hücresi değişince özet değişir.
param([string]$Xlsx="$PSScriptRoot/cc/sb.xlsx")
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$kopya=Join-Path $env:TEMP ("gm_formul_"+[guid]::NewGuid().ToString('N')+".xlsx"); Copy-Item $Xlsx $kopya
$zip=[IO.Compression.ZipFile]::OpenRead($kopya)
$wbXml=(New-Object IO.StreamReader($zip.GetEntry('xl/workbook.xml').Open())).ReadToEnd()
$adlar=[regex]::Matches($wbXml,'<sheet name="([^"]+)"')|%{[Net.WebUtility]::HtmlDecode($_.Groups[1].Value)}
$onbellek=@{}; $fsay=0
for($i=0;$i -lt $adlar.Count;$i++){
  $x=(New-Object IO.StreamReader($zip.GetEntry("xl/worksheets/sheet$($i+1).xml").Open())).ReadToEnd()
  foreach($m in [regex]::Matches($x,'<c r="([A-Z]+\d+)"[^>]*><f>([^<]*)</f>(?:<v>([^<]*)</v>)?</c>')){ $fsay++; $onbellek["$($adlar[$i])|$($m.Groups[1].Value)"]=[double]::Parse($m.Groups[3].Value,[Globalization.CultureInfo]::InvariantCulture) }
}
$zip.Dispose()
"formül hücresi: $fsay"
$xl=New-Object -ComObject Excel.Application; $xl.Visible=$false; $xl.DisplayAlerts=$false
try{
  $wb=$xl.Workbooks.Open($kopya); $xl.CalculateFull()
  $fark=0; $hata=0
  foreach($k in $onbellek.Keys){ $p=$k.Split('|'); $v=$wb.Worksheets.Item($p[0]).Range($p[1]).Value2
    if($v -is [int]){ $hata++; "HATA $k"; continue }
    if([math]::Abs([double]$v-$onbellek[$k]) -gt 0.05){ $fark++; if($fark -le 10){"FARK $k excel=$v önbellek=$($onbellek[$k])"} } }
  "fark=$fark hata=$hata"
  # yayılım: pafta dökümünde ilk satırın ilk çap hücresi +1000
  $pf=$wb.Worksheets.Item('Demir (pafta)'); $oz=$wb.Worksheets.Item('Özet'); $dm=$wb.Worksheets.Item('Demir')
  $son=$oz.UsedRange.Rows.Count; $genelSatir=0; for($r=1;$r -le $son;$r++){ if($oz.Cells.Item($r,1).Value2 -eq 'GENEL TOPLAM'){$genelSatir=$r} }
  $once=$oz.Cells.Item($genelSatir,2).Value2; $dOnce=$dm.UsedRange.Value2
  $h=$pf.Range('D4'); "pafta D4 ($($pf.Range('A4').Value2) / $($pf.Range('B4').Value2)) = $($h.Value2)"
  $h.Value2=[double]$h.Value2+1000; $xl.Calculate()
  $sonra=$oz.Cells.Item($genelSatir,2).Value2
  "Özet genel demir: $once -> $sonra (fark $([math]::Round($sonra-$once,2)))"
  "pafta E4 toplam satırı: $($pf.Cells.Item(4,$pf.UsedRange.Columns.Count).Formula)"
  "Demir B4 formülü: $($dm.Range('B4').Formula)"
  "Özet B4 formülü: $($oz.Range('B4').Formula) | C4: $($oz.Range('C4').Formula) | E4: $($oz.Range('E4').Formula)"
  $wb.Close($false)
} finally { $xl.Quit(); [Runtime.InteropServices.Marshal]::ReleaseComObject($xl)|Out-Null; Remove-Item $kopya -ErrorAction SilentlyContinue }
