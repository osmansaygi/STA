# dup.sh donati.txt : aynı metin+açı, boy ekseninde aynı konum (±8), dik yönde <250 cm etiket çiftleri
awk '$1=="T"{ s=$0; sub(/^T [0-9]+ /,"",s); t=s; sub(/ @.*/,"",t); p=s; sub(/.*@/,"",p); split(p,a,/[, r]+/); n++; T[n]=t; X[n]=a[1]; Y[n]=a[2]; R[n]=a[3] }
END{ for(i=1;i<=n;i++) for(j=i+1;j<=n;j++){ if(T[i]!=T[j]||R[i]!=R[j]) continue; dx=X[i]-X[j]; dy=Y[i]-Y[j]; if(dx<0)dx=-dx; if(dy<0)dy=-dy;
 if((R[i]%180==0 && dx<8 && dy<250) || (R[i]%180!=0 && dy<8 && dx<250)) print T[i], X[i]","Y[i], X[j]","Y[j], "r"R[i] } }' $1
