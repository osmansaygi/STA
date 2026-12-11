# KAT SINIRI polyline'larında geri dönen (giren-çıkan) kısımları bulur
BEGIN{FS="|"}
$2=="KAT SINIRI (BEYKENT)" && $1=="Polyline" {
  n=split($4,a," "); m=0
  for(i=2;i<=n;i++){ if(a[i]=="") continue; split(a[i],b,"/"); split(b[1],c,","); m++; X[m]=c[1]; Y[m]=c[2] }
  pl++; printf "PL%d n=%d\n", pl, m
  for(i=1;i<=m;i++){ p=(i+m-2)%m+1; q=i%m+1
    vx=X[i]-X[p]; vy=Y[i]-Y[p]; wx=X[q]-X[i]; wy=Y[q]-Y[i]
    lv=sqrt(vx*vx+vy*vy); lw=sqrt(wx*wx+wy*wy); if(lv<1e-9||lw<1e-9) continue
    dot=(vx*wx+vy*wy)/(lv*lw); cr=(vx*wy-vy*wx)/(lv*lw)
    if(dot<-0.9) printf "  geri donus @%s,%s (%.1f / %.1f)\n", X[i],Y[i],lv,lw
  }
  # dar boğaz: ardışık olmayan paralel zıt kenarlar arası < 3 cm
  for(i=1;i<=m;i++){ i2=i%m+1
    for(j=i+2;j<=m;j++){ j2=j%m+1; if(j2==i) continue
      ax=X[i2]-X[i]; ay=Y[i2]-Y[i]; bx=X[j2]-X[j]; by=Y[j2]-Y[j]
      la=sqrt(ax*ax+ay*ay); lb=sqrt(bx*bx+by*by); if(la<5||lb<5) continue
      if((ax*bx+ay*by)/(la*lb) > -0.999) continue
      d=((X[j]-X[i])*ay-(Y[j]-Y[i])*ax)/la; if(d<0)d=-d; if(d>3) continue
      # izdüşüm örtüşmesi
      t1=((X[j]-X[i])*ax+(Y[j]-Y[i])*ay)/la; t2=((X[j2]-X[i])*ax+(Y[j2]-Y[i])*ay)/la
      lo=(t1<t2?t1:t2); hi=(t1<t2?t2:t1); if(lo<0)lo=0; if(hi>la)hi=la; if(hi-lo<5) continue
      printf "  dar yarik d=%.2f ortusme=%.0f kenar %s,%s-%s,%s\n", d, hi-lo, X[i],Y[i],X[i2],Y[i2]
    }}
}
