# Core Console 2027: DWG ac, NETLOAD probe, komutlari calistir; istege bagli PNG (Extents veya pencere) ve kaydet.
# -Pencere @('ad=x1,y1,x2,y2', ...) -> <ad>.png (model koordinati)
param([Parameter(Mandatory)][string]$Dwg,[string]$Ad='dump',[string[]]$Komut=@('GES_DUMP'),[string]$Png='',[string[]]$Pencere=@(),[string]$Kaydet='',[string]$Ctb='monochrome.ctb')
$ErrorActionPreference='Stop'
$d=$PSScriptRoot
$nat="$d\Native\bin\Debug\net10.0-windows\Native.dll"
function F([string]$p){ '"' + $p.Replace([string][char]92,'/') + '"' }
function Plot([string]$alan,[string[]]$pts,[string]$out){
  $r=@('-PLOT','Y','Model','PublishToWeb PNG.pc3','Sun Hi-Res (1600.00 x 1280.00 Pixels)','Landscape','N',$alan) + $pts
  $r + @('Fit','Center','Y',$Ctb,'Y','A',(F $out),'N','Y')
}
$s=@('SECURELOAD','0','FILEDIA','0','_.NETLOAD',(F $nat)) + $Komut
if($Png){ $s += Plot 'Extents' @() $Png }
foreach($p in $Pencere){ $n,$c=$p.Split('='); $v=$c.Split(','); $s += Plot 'Window' @("$($v[0]),$($v[1])","$($v[2]),$($v[3])") "$d\$n.png" }
if($Kaydet){ Remove-Item $Kaydet -ErrorAction SilentlyContinue; $s += @('_.SAVEAS','2018',(F $Kaydet)) }
$s += @('_.QUIT','_Y')
$scr="$d\$Ad.scr"; $s | Set-Content -Encoding utf8 $scr
$env:GES_TXT="$d\$Ad.txt"
Push-Location $d
try { & 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' /i $Dwg /s $scr /l en-US *> "$d\$Ad.console.log" } finally { Pop-Location }
"exit=$LASTEXITCODE"
