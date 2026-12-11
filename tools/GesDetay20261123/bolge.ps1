# dump.txt icindeki GES blok nesnelerini bolgeye gore katman/tur bazinda kutu ozetler
param([double]$x1,[double]$y1,[double]$x2,[double]$y2)
$t=Get-Content "$PSScriptRoot\dump.txt" -Encoding utf8
$inv=[Globalization.CultureInfo]::InvariantCulture
$g=@{}
$blk=$false
foreach($l in $t){
  if($l -like '=== BLOCK GES*'){$blk=$true;continue}; if($l -like '=== *'){$blk=$false}
  if(-not $blk){continue}
  if($l -notmatch '^\s+(\w+) L=(.+?) c=(\d+)'){continue}
  $typ=$matches[1];$lay=$matches[2]+" c"+$matches[3]
  $nums=[regex]::Matches($l,'(-?\d+\.?\d*),(-?\d+\.?\d*)') | % { ,@([double]::Parse($_.Groups[1].Value,$inv),[double]::Parse($_.Groups[2].Value,$inv)) }
  if(-not $nums){continue}
  $in=$nums | ? { $_[0] -ge $x1 -and $_[0] -le $x2 -and $_[1] -ge $y1 -and $_[1] -le $y2 }
  if(-not $in){continue}
  $k="$typ | $lay"
  if(-not $g[$k]){$g[$k]=@{n=0;a=1e9;b=1e9;c=-1e9;d=-1e9}}
  $e=$g[$k];$e.n++
  foreach($p in $in){$e.a=[Math]::Min($e.a,$p[0]);$e.b=[Math]::Min($e.b,$p[1]);$e.c=[Math]::Max($e.c,$p[0]);$e.d=[Math]::Max($e.d,$p[1])}
}
$g.GetEnumerator() | sort Name | % { "{0,-45} n={1,5}  [{2:0.0},{3:0.0} - {4:0.0},{5:0.0}]" -f $_.Name,$_.Value.n,$_.Value.a,$_.Value.b,$_.Value.c,$_.Value.d }
