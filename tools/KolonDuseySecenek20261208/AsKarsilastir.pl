# Kullanım: perl AsKarsilastir.pl off.entities secenek.entities
# Kesit etiketleri (Nød ve 2xNød/s) için seçenekli çizimde, kapalı çizimdeki en yakın etikete göre
# As (adet x çap²) azalan yer var mı. Çıktı: AZALAN satırları + özet.
use strict; use utf8; binmode STDOUT,":encoding(UTF-8)";
sub oku { my ($f)=@_; my @r; open(my $h,'<:encoding(UTF-8)',$f) or die $f;
  while(<$h>){ chomp; s/\r$//; my @a=split /\|/;
    next unless $a[0] eq 'DBText' && $a[1] eq 'DONATI YAZISI (BEYKENT)';
    my $t=$a[3]; my $as; my ($x,$y)=split /,/,$a[4];
    if($t =~ /^(\d+)\x{f8}(\d+)$/){ $as=$1*$2*$2 }
    elsif($t =~ /^(\d+)x(\d+)\x{f8}(\d+)\//){ $as=$1*$2*$3*$3 }
    else { next }
    push @r,[$x,$y,$as,$t]; } close $h; return \@r; }
my $A=oku($ARGV[0]); my $B=oku($ARGV[1]);
my ($az,$art,$es)=(0,0,0);
for my $b (@$B){ my ($best,$bd)=(undef,1e9);
  for my $a (@$A){ next if abs($a->[1]-$b->[1])>3; my $d=abs($a->[0]-$b->[0]); if($d<$bd){$bd=$d;$best=$a} }
  next unless $best && $bd<40;
  if($b->[2] < $best->[2]-1e-6){ $az++; printf "AZALAN %s -> %s @ %.0f,%.0f\n",$best->[3],$b->[3],$b->[0],$b->[1]; }
  elsif($b->[2] > $best->[2]+1e-6){ $art++ } else { $es++ } }
printf "etiket=%d esit=%d artan=%d azalan=%d\n", scalar(@$B),$es,$art,$az;
