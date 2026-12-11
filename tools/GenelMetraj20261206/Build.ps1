param([ValidateSet('Plan','Yardimci')][string]$Mod='Yardimci')
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$proj=if($Mod -eq 'Plan'){"$root/ST4_Plan_ID_Ciz/ST4_Plan_ID_Ciz.csproj"}else{"$root/ST4_Yardimci/ST4_Yardimci.csproj"}
$obj=Join-Path $PSScriptRoot "obj${Mod}2027/"
$bin=Join-Path $PSScriptRoot "bin${Mod}2027/"
$env:DOTNET_PROCESSOR_COUNT='2'
& dotnet build $proj -c Release -v minimal -p:AutoCAD2027Build=true -p:NuGetAudit=false -p:UseSharedCompilation=false "-p:BaseIntermediateOutputPath=$obj" "-p:MSBuildProjectExtensionsPath=$obj" "-p:OutputPath=$bin" "-p:CustomAfterMicrosoftCommonTargets=$PSScriptRoot/Isolated.targets"
if($LASTEXITCODE -ne 0){throw "$Mod derlemesi başarısız"}
