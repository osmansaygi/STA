#!/bin/bash
# Core Console 2027: Plan DLL + Native probe. Kullanim: Run.sh <ad> <st4 (Windows yolu)> <RL_TEST|RD_TEST> [plan.dll]
# RL_TEST = RADYELEGANTKARSILASTIRMA cizimi (CizTakim GPR + hesap), RD_TEST = TEMELDONATI (plan kopyalari + RdPlanZarflari).
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; st4=$2; cmd=$3
plan=${4:-$(ls "$d"/build2027/ST4_Plan_ID_Ciz_2027_*.dll | sort | tail -1)}
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\n%s\r\n_.QUIT\r\n_Y\r\n' "$plan" "$nat" "$cmd" > "$d/$ad.scr"
rm -f "$d/$ad.txt"
cd "$d" && MSYS_NO_PATHCONV=1 RD_INS="${RD_INS:-0,0}" RL_DIR="$d" RL_NAME="$ad" RL_ST4="$st4" RL_CIZ=1 timeout 900 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" /s "$d/$ad.scr" /l en-US > "$d/$ad.console.log" 2>&1
echo "exit=$?"; cat "$d/$ad.txt" 2>/dev/null || echo "sonuc yok"
