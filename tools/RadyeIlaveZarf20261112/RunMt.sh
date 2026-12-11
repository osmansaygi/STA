#!/bin/bash
# Core Console 2027: -BETONKALIP (st4, Eleman, nokta 0,0) + MT_TEST. Kullanim: RunMt.sh <ad> <yardimci.dll> <st4>
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; y=$2; st4=$3
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\n-BETONKALIP\r\n%s\r\nEleman\r\n0,0\r\nMT_TEST\r\n_.QUIT\r\n_Y\r\n' "$y" "$nat" "$st4" > "$d/reg/$ad.scr"
rm -f "$d/reg/$ad.txt"
cd "$d/reg" && MSYS_NO_PATHCONV=1 RL_DIR="$d/reg" RL_NAME="$ad" timeout 600 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" /s "$d/reg/$ad.scr" /l en-US > "$d/reg/$ad.console.log" 2>&1
echo "exit=$?"; cat "$d/reg/$ad.txt" 2>/dev/null || echo "sonuc yok"
