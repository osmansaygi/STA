# Kullanım: perl AsKesit.pl eski.entities yeni.entities
# Kesit düşey donatı etiketlerini (Nød, 2xNød/s) en yakın üstteki kesit başlığına (KOLON/PERDE ISMI)
# bağlar; her kesitte uç (en büyük çap) ve toplam As'ı (adet x çap²) karşılaştırır.
use strict; use utf8; binmode STDOUT,":encoding(UTF-8)";
sub oku { my ($f)=@_; my (@t,@l); open(my $h,'<:encoding(UTF-8)',$f) or die $f;
  while(<$h>){ chomp; s/\r$//; my @a=split /\|/; next unless $a[0] eq 'DBText';
    my ($x,$y)=split /,/,$a[4];
    if($a[1] =~ /ISMI/){ push @t,[$x,$y,$a[3]]; next }
    next unless $a[1] eq 'DONATI YAZISI (BEYKENT)';
    my $s=$a[3]; my ($n,$d);
    if($s =~ /^(\d+)\x{f8}(\d+)$/){ ($n,$d)=($1,$2) }
    elsif($s =~ /^(\d+)x(\d+)\x{f8}(\d+)\/\d+$/){ ($n,$d)=($1*$2,$3) } else { next }
    push @l,[$x,$y,$n,$d]; } close $h;
  my %say; for my $t (sort { $b->[1] <=> $a->[1] || $a->[0] <=> $b->[0] } @t){ $t->[3]=$t->[2]."#".(++$say{$t->[2]}) }
  my %k;
  for my $l (@l){ my ($b,$bd);
    for my $t (@t){ my $dy=$t->[1]-$l->[1]; next if $dy<0 || $dy>900; my $dx=abs($t->[0]-$l->[0]); next if $dx>700;
      my $dd=$dx+$dy; if(!defined $bd || $dd<$bd){$bd=$dd;$b=$t} }
    next unless $b; my $key=$b->[3];
    $k{$key}{top}+=$l->[2]*$l->[3]**2; $k{$key}{d}{$l->[3]}+=$l->[2]; $k{$key}{s}.=" $l->[2]ø$l->[3]"; }
  for my $v (values %k){ my ($dm)=sort {$b<=>$a} keys %{$v->{d}}; $v->{uc}=$v->{d}{$dm}*$dm*$dm; }
  return \%k; }
my $A=oku($ARGV[0]); my $B=oku($ARGV[1]); my ($az,$art,$es,$yok)=(0,0,0,0);
for my $k (sort keys %$A){ my $a=$A->{$k}; my $b=$B->{$k}; if(!$b){$yok++; next}
  if($b->{top} < $a->{top}-1e-6 || $b->{uc} < $a->{uc}-1e-6){ $az++; print "AZALAN $k :$a->{s} ->$b->{s}\n" }
  if($ENV{AS_GOSTER} && $k =~ /$ENV{AS_GOSTER}/){ print "GOSTER $k :$a->{s} ->$b->{s}\n" }
  elsif($b->{top} > $a->{top}+1e-6){ $art++ } else { $es++ } }
printf "kesit=%d esit=%d artan=%d azalan=%d eslesmeyen=%d\n", scalar(keys %$A),$es,$art,$az,$yok;
