#!/bin/bash
# Core Console 2027: DWG + Yardimci + probe TP_TEST (TEMELCEKURUPLAN istemsiz). Kullanim: RunTp.sh <ad> <dwg> <yardimci.dll>  (TP_DIS, TP_YER, ZF_CROP env)
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; dwg=$2; y=$3
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\nTP_TEST\r\n_.QUIT\r\n_Y\r\n' "$y" "$nat" > "$d/reg/$ad.scr"
rm -f "$d/reg/$ad.txt"
cd "$d/reg" && MSYS_NO_PATHCONV=1 RL_DIR="$d/reg" RL_NAME="$ad" TP_DIS="$TP_DIS" TP_YER="$TP_YER" ZF_CROP="$ZF_CROP" ZF_CROP2="$ZF_CROP2" TP_KOTDEGIS="$TP_KOTDEGIS" TP_DUMP="$TP_DUMP" timeout 600 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" /i "$dwg" /s "$d/reg/$ad.scr" /l en-US > "$d/reg/$ad.console.log" 2>&1
echo "exit=$?"; cat "$d/reg/$ad.txt" 2>/dev/null || echo "sonuc yok"
