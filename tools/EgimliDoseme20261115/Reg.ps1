# Düz projelerde eski (yayındaki) / yeni Plan DLL KALIP50 varlık dökümü karşılaştırması.
param([string]$Mode='kalip',[string]$Only='')
$d=$PSScriptRoot
$old=(Resolve-Path "$d\..\AksBosKat20261115\binPlan2027\ST4_Plan_ID_Ciz_2027_20261115_154042.dll").Path
$ck='D:\projeler\projeler2026\k'+[char]0x131+'z'+[char]0x131+'lkaya\20827_2_TICARI\STATIK\CK_20827_2_02.st4'
$list=@(
 @('ck',$ck),
 @('hho','D:\projeler\projeler2026\ahmet_kustepe\hasan_huseyin_ozgul\statik\HHO_01.st4'),
 @('nulk','D:\projeler\projeler2026\ahmet_kustepe\nevzat_ulker\STATIK\N_ULK_02.ST4'),
 @('bys','D:\projeler\projeler2026\oncan_mimarlik\beysehir_ticari\SON_STATIK\BYS_T9.ST4'),
 @('bzk','D:\projeler\projeler2026\oncan_mimarlik\bozkir_ds\statik\BZK_ODS_02.ST4'),
 @('atfl','D:\projeler\projeler2026\ahmet_kustepe\adem_tafli\STATIK\A_TFL.st4'))
foreach($p in $list){
  if($Only -and $p[0] -ne $Only){continue}
  $a=(& "$d\Run.ps1" -Source $p[1] -Name ($p[0]+"_$Mode"+'_eski') -PlanDll $old -Mode $Mode | Select-String 'ENT|COMPLETE|Exception' ) -join ' '
  $b=(& "$d\Run.ps1" -Source $p[1] -Name ($p[0]+"_$Mode"+'_yeni') -Mode $Mode | Select-String 'ENT|COMPLETE|Exception') -join ' '
  $fa="$d\$($p[0])_$($Mode)_eski.dump.txt"; $fb="$d\$($p[0])_$($Mode)_yeni.dump.txt"
  $same=(Test-Path $fa) -and (Test-Path $fb) -and ((Get-FileHash $fa).Hash -eq (Get-FileHash $fb).Hash)
  "{0}: eski[{1}] yeni[{2}] birebir={3}" -f $p[0],$a,$b,$same
}
