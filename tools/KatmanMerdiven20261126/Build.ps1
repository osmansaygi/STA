# Izole derleme (ortak bin/obj ve NETLOAD'a yazmaz). -Mod Plan|Yardimci, -Hedef 2027|48
param([ValidateSet('Plan','Yardimci')][string]$Mod='Plan',[ValidateSet('2027','48')][string]$Hedef='2027')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$proj=if($Mod -eq 'Plan'){"$root/ST4_Plan_ID_Ciz/ST4_Plan_ID_Ciz.csproj"}else{"$root/ST4_Yardimci/ST4_Yardimci.csproj"}
$tag="$Mod$Hedef"
$obj=Join-Path $PSScriptRoot "obj$tag/"; $bin=Join-Path $PSScriptRoot "bin$tag/"
New-Item -ItemType Directory -Force $obj,$bin | Out-Null
$a=@('build',$proj,'-c','Release','-v','minimal',"-p:BaseIntermediateOutputPath=$obj","-p:MSBuildProjectExtensionsPath=$obj","-p:OutputPath=$bin","-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/Isolated.targets")
if($Hedef -eq '2027'){$a+='-p:AutoCAD2027Build=true'}
& dotnet @a
if($LASTEXITCODE -ne 0){throw "$tag build failed"}
