# olc.sh etiket : üç projede ölçüm özeti
for p in 18171_3 E_TK_03 AA_TD_01; do
  f=out/${p}_$1.txt
  [ -f $f.plan.txt ] || { echo "$p: yok"; continue; }
  k=$(cd Olc && dotnet run -c Release --no-build -- ../$f.plan.txt | head -1)
  c=$(cd Cakisma && dotnet run -c Release --no-build -- ../$f.plan.txt | head -1)
  d=$(bash dup.sh $f.donati.txt | wc -l)
  echo "$p | $(grep -o 'COMPLETE\|FAIL' $f | head -1) | $k | $c | cift=$d"
done
