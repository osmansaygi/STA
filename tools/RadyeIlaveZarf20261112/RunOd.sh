#!/bin/bash
# Core Console 2027: Yardimci DLL + Native probe OD_TEST. Kullanim: RunOd.sh <ad> <yardimci.dll> [ZF_100=1] [OD_MANTAR=1]
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; y=$2
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\nOD_TEST\r\n_.QUIT\r\n_Y\r\n' "$y" "$nat" > "$d/reg/$ad.scr"
rm -f "$d/reg/$ad.txt"
cd "$d/reg" && MSYS_NO_PATHCONV=1 RL_DIR="$d/reg" RL_NAME="$ad" ZF_100="$ZF_100" OD_MANTAR="$OD_MANTAR" OD_SEHPA="$OD_SEHPA" timeout 600 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" /s "$d/reg/$ad.scr" /l en-US > "$d/reg/$ad.console.log" 2>&1
echo "exit=$?"; cat "$d/reg/$ad.txt" 2>/dev/null || echo "sonuc yok"
