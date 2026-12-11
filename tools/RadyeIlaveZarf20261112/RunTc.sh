#!/bin/bash
# Core Console 2027: Plan + Yardimci + probe TC_TEST. Kullanim: RunTc.sh <ad> <st4> <plan.dll> <yardimci.dll> [ZF_100=1] [TC_DWG=...]
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; st4=$2; plan=$3; y=$4
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\nTC_TEST\r\n_.QUIT\r\n_Y\r\n' "$plan" "$y" "$nat" > "$d/reg/$ad.scr"
rm -f "$d/reg/$ad.txt"
cd "$d/reg" && MSYS_NO_PATHCONV=1 RL_DIR="$d/reg" RL_NAME="$ad" RL_ST4="$st4" ZF_100="$ZF_100" ZF_CROP="$ZF_CROP" TC_DWG="$TC_DWG" timeout 900 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" ${TC_DWG:+/i "$TC_DWG"} /s "$d/reg/$ad.scr" /l en-US > "$d/reg/$ad.console.log" 2>&1
echo "exit=$?"; cat "$d/reg/$ad.txt" 2>/dev/null || echo "sonuc yok"
