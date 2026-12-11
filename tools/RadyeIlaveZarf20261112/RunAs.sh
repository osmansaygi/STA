#!/bin/bash
# Core Console 2027: Plan DLL + Native probe ZF_ASMAX. Kullanim: Run.sh <ad> <st4 (Windows yolu)> <plan.dll> [ZF_100=1]
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; st4=$2; plan=$3
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\nZF_ASMAX\r\n_.QUIT\r\n_Y\r\n' "$plan" "$nat" > "$d/reg/$ad.scr"
rm -f "$d/reg/$ad.txt"
cd "$d/reg" && MSYS_NO_PATHCONV=1 RL_DIR="$d/reg" RL_NAME="$ad" RL_ST4="$st4" ZF_CROP="$ZF_CROP" timeout 900 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" /s "$d/reg/$ad.scr" /l en-US > "$d/reg/$ad.console.log" 2>&1
echo "exit=$?"; cat "$d/reg/$ad.txt" 2>/dev/null || echo "sonuc yok"
