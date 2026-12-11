#!/bin/sh
# Eski/yeni DXF: varlık imzaları (tip|katman|yuvarlanmış koordinatlar|metin) farkı.
sig() {
  tr -d '\r' < "$1" | awk 'NR%2==1{c=$1;next}{
    if(c=="0"){ if(t!="") print t"|"l"|"p"|"s; t=$0; l=""; p=""; s="" }
    if(c=="8") l=$0;
    if(c=="10"||c=="11"||c=="20"||c=="21") p=p sprintf("%.0f,", $0);
    if(c=="1") s=$0 }' | grep -v "^SECTION\|^ENDSEC\|^EOF\|^TABLE\|^ENDTAB\|^BLOCK\|^ENDBLK\|^LAYER\|^STYLE\|^DIMSTYLE\|^LTYPE" | sort
}
for i in "$@"; do
  sig out/q${i}o.dxf > out/q${i}o.sig; sig out/q${i}n.dxf > out/q${i}n.sig
  echo "r$i: eski=$(wc -l < out/q${i}o.sig) yeni=$(wc -l < out/q${i}n.sig) yalniz_eski=$(comm -23 out/q${i}o.sig out/q${i}n.sig | wc -l) yalniz_yeni=$(comm -13 out/q${i}o.sig out/q${i}n.sig | wc -l)"
done
