param([string]$Png,[int]$X,[int]$Y,[int]$W,[int]$H,[string]$Cikti,[double]$Olcek=1)
Add-Type -AssemblyName System.Drawing
$b=[System.Drawing.Bitmap]::FromFile($Png)
$nw=[int]($W*$Olcek);$nh=[int]($H*$Olcek)
$c=New-Object System.Drawing.Bitmap $nw,$nh
$g=[System.Drawing.Graphics]::FromImage($c);$g.InterpolationMode='HighQualityBicubic'
$g.DrawImage($b,(New-Object System.Drawing.Rectangle 0,0,$nw,$nh),(New-Object System.Drawing.Rectangle $X,$Y,$W,$H),'Pixel')
$c.Save($Cikti);$g.Dispose();$b.Dispose();$c.Dispose()
