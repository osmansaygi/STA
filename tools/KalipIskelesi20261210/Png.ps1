param([string]$Ad,[int]$Gen=3200)
$o="$PSScriptRoot\out"; New-Item -ItemType Directory -Force "$o\png_$Ad" | Out-Null
& powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\..\..\output\celik-platform\pdf2png.ps1" -Pdf "$o\$Ad.pdf" -Cikti "$o\png_$Ad" -Genislik $Gen
