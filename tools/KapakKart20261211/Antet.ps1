# Plan ID anteti ↔ proje kartı: kartlı klasördeki ST4 ile CEPHEISKELESI|HataST4 çizilir, DWG'deki yazılarda aranan metin sayılır.
param([Parameter(Mandatory)][string]$St4, [string]$Name = 'antet', [string]$Ara = '', [int]$SureSn = 300)
$d = $PSScriptRoot
$dll = (Get-ChildItem "$d\binPlan2027\ST4_Plan_ID_Ciz_2027_2*.dll" | Sort-Object Name | Select-Object -Last 1).FullName.Replace('\', '/')
$cikti = "$d\cikti"; New-Item -ItemType Directory -Force $cikti | Out-Null
$dwg = "$cikti\$Name.dwg".Replace('\', '/'); $log = "$cikti\$Name.console.log"; $lsp = "$cikti\ara.lsp".Replace('\', '/')
Remove-Item $dwg, $log -ErrorAction SilentlyContinue
@"
(defun c:ARAX (/ ss i e s n) (setq n 0 ss (ssget "_X" '((0 . "TEXT,MTEXT"))) i 0)
 (if ss (while (< i (sslength ss)) (setq e (entget (ssname ss i)) s (cdr (assoc 1 e)))
  (if (wcmatch (strcase s) "*$($Ara.ToUpper())*") (progn (setq n (1+ n)) (princ (strcat "\nBULUNDU: " s))))
  (setq i (1+ i))))
 (princ (strcat "\nARAX adet=" (itoa n))) (princ))
"@ | Set-Content $lsp -Encoding Default
@('SECURELOAD', '0', 'FILEDIA', '0', '_.NETLOAD', "`"$dll`"", '-CEPHEISKELESI', $St4.Replace('\', '/'), '', '', '', '', '', '', '0,0', "$cikti/$Name.pdf".Replace('\','/'), "(load `"$lsp`")", 'ARAX', '_.SAVEAS', '2018', "`"$dwg`"", '_.QUIT', '_Y') | Set-Content "$cikti\$Name.scr" -Encoding Default
$p = Start-Process -FilePath 'C:\Program Files\Autodesk\AutoCAD 2027\accoreconsole.exe' -ArgumentList @('/s', "`"$cikti\$Name.scr`"", '/l', 'en-US') -RedirectStandardOutput $log -NoNewWindow -PassThru
if (-not $p.WaitForExit($SureSn * 1000)) { $p.Kill(); 'SURE ASIMI' }
Get-Content $log -Encoding Unicode | Where-Object { $_ -match 'BULUNDU|ARAX|TEMEL50|Hata|hata|Exception|Unknown' } | Select-Object -Last 15
"dll=$(Split-Path $dll -Leaf) dwg=$(Test-Path $dwg)"
