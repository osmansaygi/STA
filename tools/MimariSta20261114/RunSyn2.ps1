# Sentetik çizimde MIMARISTA: çizgiden kolon, uç parçası aks, numarasız merdiven, ölçüsüz.
$d=$PSScriptRoot; $f=$d.Replace('\','/'); $out="$d\out"; New-Item -ItemType Directory -Force $out | Out-Null
$Dll=(Get-ChildItem "$d\binYardimci2027\ST4_Yardimci_2027_*.dll" | Sort-Object LastWriteTime | Select-Object -Last 1).FullName
$core='C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe'
$env:MS_OUT="$out\syn2.rapor.txt"; $env:MS_DWG="$out\syn2.dwg"; $env:MS_WIN=''; $env:MS_SINIF=''
Remove-Item $env:MS_OUT,$env:MS_DWG -ErrorAction SilentlyContinue
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$($Dll.Replace('\','/'))`r`n_.NETLOAD`r`n$f/Dump/bin/Debug/net10.0-windows/Dump.dll`r`nMS_SYN2`r`nMS_TEST`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$out\s.scr" -Encoding ASCII -NoNewline
& $core /s "$out\s.scr" /l en-US *> "$out\syn2.con1.log"
Get-Content $env:MS_OUT -Encoding UTF8
$env:MS_OUT="$out\syn2.dump.txt"; $env:MS_PNG="$out\syn2.png"; $env:MS_VIEW=''; $env:MS_W='1400'
"SECURELOAD`r`n0`r`n_.NETLOAD`r`n$f/Dump/bin/Debug/net10.0-windows/Dump.dll`r`nMS_DUMP`r`nMS_PNG`r`n_.QUIT`r`n_Y`r`n" | Set-Content "$out\b.scr" -Encoding ASCII -NoNewline
& $core /i $env:MS_DWG /s "$out\b.scr" /l en-US *> "$out\syn2.con2.log"
