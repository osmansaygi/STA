# box.sh file x0 x1 y0 y1 : çubuk (P) ve yazı (T) satırları kutuda
awk -v x0=$2 -v x1=$3 -v y0=$4 -v y1=$5 '
$1=="P"{ for(i=3;i<=NF;i++){split($i,a,","); if(a[1]>=x0&&a[1]<=x1&&a[2]>=y0&&a[2]<=y1){print;break}} }
$1=="T"{ s=$0; sub(/.*@/,"",s); split(s,a,/[, ]/); if(a[1]>=x0&&a[1]<=x1&&a[2]>=y0&&a[2]<=y1) print }' $1
