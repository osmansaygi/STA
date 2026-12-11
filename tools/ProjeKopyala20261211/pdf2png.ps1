param([string]$Pdf, [string]$Cikti, [int]$Genislik = 1000, [string]$Sayfalar = "")
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
$null = [Windows.Data.Pdf.PdfDocument, Windows.Data.Pdf, ContentType = WindowsRuntime]
$null = [Windows.Storage.Streams.InMemoryRandomAccessStream, Windows.Storage.Streams, ContentType = WindowsRuntime]
$asTask = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' })[0]
function Bekle($op, [Type]$t) { $task = $asTask.MakeGenericMethod($t).Invoke($null, @($op)); $task.Wait() | Out-Null; $task.Result }
$asAction = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' })[0]
$dosya = Bekle ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Pdf)) ([Windows.Storage.StorageFile])
$belge = Bekle ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($dosya)) ([Windows.Data.Pdf.PdfDocument])
$liste = if ($Sayfalar) { $Sayfalar.Split(",") | ForEach-Object { [int]$_ - 1 } } else { 0..($belge.PageCount-1) }
foreach ($i in $liste) {
  $sayfa = $belge.GetPage($i)
  $akis = New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
  $sec = New-Object Windows.Data.Pdf.PdfPageRenderOptions
  $sec.DestinationWidth = $Genislik
  ($asAction.Invoke($null, @($sayfa.RenderToStreamAsync($akis, $sec)))).Wait() | Out-Null
  $net = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($akis)
  $hedef = [System.IO.File]::Create((Join-Path $Cikti ("s{0:D2}.png" -f ($i + 1))))
  $net.CopyTo($hedef); $hedef.Close(); $net.Close()
}
"$($belge.PageCount) sayfa"
