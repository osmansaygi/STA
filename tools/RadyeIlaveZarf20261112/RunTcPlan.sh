#!/bin/bash
# Core Console 2027: kullanıcı DWG kopyası + Yardimci TEMELCEKURUPLAN (secim noktasi, yerlesim noktasi) + TC_TEST dökümü/PNG.
# Kullanim: RunTcPlan.sh <ad> <dwg> <yardimci.dll> <plan.dll> <secim x,y> <yerlesim x,y> [ZF_CROP=...]
d=$(cd "$(dirname "$0")" && pwd -W)
ad=$1; dwg=$2; y=$3; plan=$4; sec=$5; yer=$6
nat="$d/Native/bin/Debug/net10.0-windows/Native.dll"
printf 'SECURELOAD\r\n0\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\n_.NETLOAD\r\n"%s"\r\nTEMELCEKURUPLAN\r\n%s\r\n%s\r\nTC_TEST\r\n_.QUIT\r\n_Y\r\n' "$plan" "$y" "$nat" "$sec" "$yer" > "$d/reg/$ad.scr"
rm -f "$d/reg/$ad.txt"
cd "$d/reg" && MSYS_NO_PATHCONV=1 RL_DIR="$d/reg" RL_NAME="$ad" TC_DWG=1 ZF_CROP="$ZF_CROP" timeout 900 "/c/Program Files/Autodesk/AutoCAD 2027/accoreconsole.exe" /i "$dwg" /s "$d/reg/$ad.scr" /l en-US > "$d/reg/$ad.console.log" 2>&1
echo "exit=$?"
