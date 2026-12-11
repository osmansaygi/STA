using System;
using System.Globalization;
using System.IO;
using System.Linq;
using ST4Yardimci;

class Program
{
    static int n;
    static void Check(bool ok, string m) { if (!ok) throw new Exception(m); n++; }
    static void Near(double a, double b, string m) => Check(Math.Abs(a-b)<0.00001, m+" actual="+a+" expected="+b);
    static string Fixture(double clear, int step=100, string extra="", string slabExtra="", double off=0)
    {
        string[] f = Enumerable.Repeat("0", 28).ToArray();
        f[0]=(step+1).ToString(); f[1]="20"; f[8]="1001"; f[9]="1002"; f[10]="2001"; f[11]="2002"; f[15]=off.ToString(CultureInfo.InvariantCulture);
        return "STA4CAD VER.14.1\nOSMAN\nTEST\n1,0\n2,2,"+step+","+step+","+step+"\n/Story/\nSu basman\n0\n0,0\nZEMIN\nZ-\n"+(clear+0.2-off/100).ToString("R",CultureInfo.InvariantCulture)+",1\n/Axis data/\n0,0\n0,10\n0,0\n0,10\n/Floors Data/\n"+string.Join(",",f)+"\n0,0\n"+slabExtra+"/Slab foundations/\n20,1001,1002,2001,2002,-.2\n0,0\n"+extra;
    }
    static KalipIskeleMetraj Read(string text) => KalipIskeleMetraj.Oku("test.st4",text);
    static string Slab(int id, string axes, int tip)
    {
        string[] f = Enumerable.Repeat("0", 28).ToArray();
        var a = axes.Split(',');
        f[0]=id.ToString(); f[1]="20"; f[4]=tip.ToString(); f[8]=a[0]; f[9]=a[1]; f[10]=a[2]; f[11]=a[3];
        return string.Join(",",f)+"\n0,0\n";
    }
    // İki katlı, 1. kat yarım (x 0–5), 2. kat tam; x 5–10 galeri. 1. kat alan4=2 (tek doğrultulu normal plak).
    internal static string MultiStorey(int tip1=2) =>
        "STA4CAD VER.14.1\nOSMAN\nTEST\n1,0\n3,2,100,100,100\n/Story/\nSu basman\n0\n0,0\nZEMIN\nZ-\n3.2,1\n1.KAT\n1-\n6.4,2\n/Axis data/\n0,0\n0,10\n0,5\n0,0\n0,10\n/Floors Data/\n"
        + Slab(101,"1001,1003,2001,2002",tip1) + Slab(201,"1001,1002,2001,2002",0) + "/Slab foundations/\n20,1001,1002,2001,2002,-.2\n0,0\n";
    static void Main(string[] args)
    {
        Check(KalipIskeleMetraj.Pozlar.Count==4,"YFK 2026 all four load-bearing formwork scaffold tariffs");
        var expected=new[]{("15.185.1005","0,00-4,00"),("15.185.1006","4,01-6,00"),("15.185.1007","6,01-8,00"),("15.185.1008","8,01-10,00")};
        foreach(var e in expected)
        {
            var poz=KalipIskeleMetraj.Pozlar.Single(p=>p.No==e.Item1);
            Check(poz.Aciklama=="Çelik borudan kalıp iskelesi yapılması ("+e.Item2+" m arası)" && poz.Birim=="m³","full official title and unit "+e.Item1);
        }
        foreach(var pair in new[]{(4.0,"15.185.1005"),(4.01,"15.185.1006"),(6.0,"15.185.1006"),(6.01,"15.185.1007"),(8.0,"15.185.1007"),(8.01,"15.185.1008"),(10.0,"15.185.1008"),(5.2,"15.185.1006")})
        {
            Check(KalipIskeleMetraj.Poz(pair.Item1)==pair.Item2,"height boundary "+pair.Item1);
            var p=Read(Fixture(pair.Item1)); Check(p.Bolgeler.Count==1,"one region");
            Near(p.Bolgeler[0].Hacim,100*pair.Item1,"whole volume in one height tariff");
        }
        foreach(double h in new[]{0,-1,4.001,6.005,8.009,double.NaN,double.PositiveInfinity}) Check(KalipIskeleMetraj.Poz(h)==null,"uncovered height "+h);
        foreach(double h in new[]{10.01,11.85,25.0}) Check(KalipIskeleMetraj.Poz(h)=="15.185.1008","above 10 m priced as 8.01-10.00 m (user decision) "+h);
        Near(Read(Fixture(11.85)).Bolgeler.Single().Hacim,1185,"above 10 m full volume counted");
        var thousand=Read(Fixture(3.2,1000)); Near(thousand.Bolgeler.Single().Hacim,320,"1000 floor keys");
        var lowered=Read(Fixture(3.2,100,off:-30)); Near(lowered.Bolgeler.Single().Hacim,320,"offset cm applied once");
        var b=Read(Fixture(5.2)).Bolgeler.Single();
        b.Tur=KalipIskeleMetraj.Ucgen; b.UcgenBoy=10; b.UcgenEn=2; Near(b.Hacim,52,"triangular replaces rectangular");
        b.UcgenEn=2.61; Check(b.Hata()!=null,"triangle b <= H/2");
        b.UcgenEn=2.6; Near(b.Hacim,67.6,"triangle b = H/2");
        b.Tur=KalipIskeleMetraj.DarSacak;b.UcgenEn=.49;b.Incelendi=true;Near(b.Hacim,0,"narrow eave excluded");Check(b.Hata()==null,"narrow eave valid");
        b.UcgenEn=.5;Check(b.Hata()!=null,"0.50 not less than 0.50");
        b.Tur=KalipIskeleMetraj.Zemin;Near(b.Hacim,0,"ground slab no scaffold");
        b.Tur=KalipIskeleMetraj.Dikmeli;b.ElleTaban=6;Check(b.Hata()!=null,"negative clear height");
        var noBase=Read(Fixture(3.2).Replace("20,1001,1002,2001,2002,-.2\n0,0\n", ""));
        // Kullanıcı kuralı: radye/döşeme yoksa ilk kat temel üstüne (kat 0 kotu) kadar ölçülür.
        Check(noBase.Bolgeler.Single().Hata()==null,"first floor without radye measured to foundation top");
        Near(noBase.Bolgeler.Single().Hacim,320,"foundation top = storey 0 elevation");
        var noStory0=Read(Fixture(3.2).Replace("20,1001,1002,2001,2002,-.2\n0,0\n", "").Replace("Su basman\n0\n0,0\n","Su basman\n0\n0,9\n"));
        // Kullanıcı kararı: tabansız bölge zemine oturan sayılır (kapsam dışı), eksik bırakılmaz, taban uydurulmaz.
        Check(noStory0.Bolgeler.All(z=>z.Hata()==null && z.Tur==KalipIskeleMetraj.Haric && z.Hacim==0),"no base: excluded, not invented");
        var sub=Read(Fixture(3.2,slabExtra:Slab(1,"1001,1002,2001,2002",0).Replace("\n0,0\n","\n0,0\n")));
        Check(sub.Bolgeler.All(z=>z.Kat!=0),"subasman (storey 0) slab gets no scaffold");
        var named=MultiStorey().Replace("ZEMIN\nZ-\n3.2,1","SU BASMAN\nS-\n3.2,1");
        var nm=Read(named);
        Check(nm.Bolgeler.All(z=>z.Kat!=1),"storey named SU BASMAN gets no scaffold");
        Near(nm.Bolgeler.Where(z=>z.Kat==2).Min(z=>z.Yukseklik.Value),3.0,"floor above subasman measured to subasman slab top");
        var k="/Column axis data/\n1,1001,2001,0,0,0,0\n/Columns Data/\n101,100,100\n0,0,0,0,0,0,3.4,0\n0\n";
        var column=Read(Fixture(3.2,extra:k));
        Near(column.Bolgeler.Sum(x=>x.AlanM2),100.75,"column completes outside corner without concrete deduction");
        var extra=string.Join(",",new[]{"102","20","0","0","0","0","0","0","1001","1002","2001","2002","0","0","0","0","0","0","0","0","0","0","0","0","0"})+"\n0,0\n";
        var duplicate=Read(Fixture(3.2,slabExtra:extra)); Near(duplicate.Bolgeler.Sum(x=>x.Hacim),320,"overlapping panels counted once");
        var slope=Read(Fixture(3.2).Replace(",2002,0,0,0,0,",",2002,0,0,4,0,").Replace("101,20,0,0,0,0,","101,20,0,0,0,100,"));
        Check(slope.Bolgeler.Single().Hata()==null && KalipIskeleMetraj.Poz(slope.Bolgeler.Single().Yukseklik.Value)=="15.185.1005","YFK mean height applies even when slope endpoints cross 4m");
        Near(slope.Bolgeler.Single().Hacim,100*(3.9-.2*Math.Sqrt(1.01)),"slope mean volume crossing 4m is not omitted");
        var highSlope=Read(Fixture(4.2).Replace(",2002,0,0,0,0,",",2002,0,0,4,0,").Replace("101,20,0,0,0,0,","101,20,0,0,0,100,"));
        Check(KalipIskeleMetraj.Poz(highSlope.Bolgeler.Single().Yukseklik.Value)=="15.185.1006","slope mean height picks 4.01-6m tariff");
        var uniformSlope=Read(Fixture(2.8).Replace(",2002,0,0,0,0,",",2002,0,0,4,0,").Replace("101,20,0,0,0,0,","101,20,0,0,0,100,"));
        Near(uniformSlope.Bolgeler.Single().Hacim,100*(3.5-.2*Math.Sqrt(1.01)),"affine slope integrated using area centroid and normal thickness");
        var beam="/Beams Data/\n101,30,80,0,1003,2001,2002,0,0,0,0,0,0,0,0,0\n0\n0\n";
        var interior=Fixture(3.2,extra:beam).Replace("2,2,100,100,100","3,2,100,100,100").Replace("/Axis data/\n0,0\n0,10\n0,0\n0,10","/Axis data/\n0,0\n0,10\n0,5\n0,0\n0,10");
        Near(Read(interior).Bolgeler.Sum(x=>x.Hacim),320,"deep interior beam not deducted from scaffold void");
        var namedFoundation=Read(Fixture(3.2).Replace("/Slab foundations/\n","/Slab foundations/\nPL1\n")+"\0\0");Near(namedFoundation.Bolgeler.Single().Hacim,320,"named radye and NUL padding");
        foreach(int tip in new[]{0,1,2,3})
        {
            var ms=Read(MultiStorey(tip));
            var k2=ms.Bolgeler.Where(z=>z.Kat==2).OrderBy(z=>z.Yukseklik).ToList();
            Check(k2.Count==2,"upper floor split into supported part and gallery, tip="+tip);
            Near(k2[0].Yukseklik.Value,3.0,"upper floor over type "+tip+" slab measured to that slab top, not one storey lower");
            Check(KalipIskeleMetraj.Poz(k2[0].Yukseklik.Value)=="15.185.1005","supported part 1005, tip="+tip);
            Near(k2[1].Yukseklik.Value,6.2,"gallery part measured to radye");
            Check(KalipIskeleMetraj.Poz(k2[1].Yukseklik.Value)=="15.185.1007","gallery part 1007, tip="+tip);
            Check(ms.Bolgeler.Single(z=>z.Kat==1).Hata()==null,"type "+tip+" slab needs no manual review");
            Near(ms.Bolgeler.Sum(z=>z.Hacim),150+150+310,"multi storey total, tip="+tip);
        }
        bool bad=false; try{Read(Fixture(3).Replace("1001,1002,2001,2002","1001,1999,2001,2002"));}catch(FormatException){bad=true;} Check(bad,"bad axes rejected");
        foreach(string path in args)
        {
            try { var p=Read(File.ReadAllText(path)); Console.WriteLine("SAMPLE "+Path.GetFileName(path)+" regions="+p.Bolgeler.Count+" unresolved="+p.Bolgeler.Count(z=>z.Hata()!=null)+" warnings="+p.Uyarilar.Count);
                foreach(var g in p.Bolgeler.Where(z=>z.Hata()!=null).GroupBy(z=>z.Hata())) Console.WriteLine("  "+g.Count()+" "+g.Key+" area="+g.Sum(z=>z.AlanM2).ToString("0.00"));
                foreach(var g in p.Bolgeler.Where(z=>z.Kontrol).SelectMany(z=>z.Not.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries).Select(t=>t.Trim()).Distinct().Select(t=>(t,z))).GroupBy(x=>x.t).OrderByDescending(g=>g.Count()))
                    Console.WriteLine("  REASON "+g.Count()+" area="+g.Sum(x=>x.z.AlanM2).ToString("0.0")+" "+g.Key);
                if(Environment.GetEnvironmentVariable("KS_DIAG_HIGH")=="1")
                    foreach(var z in p.Bolgeler.Where(z=>z.Yukseklik>5.5))
                        Console.WriteLine("  HIGH "+z.Kimlik+" kat="+z.Kat+" "+z.Kaynak+" A="+z.AlanM2.ToString("0.00")+" tavan="+z.TavanKot.ToString("0.00")+" taban="+z.TabanKot?.ToString("0.00")+" bbox="+z.Alan.EnvelopeInternal+" not="+z.Not);
                foreach(var g in p.Bolgeler.GroupBy(z=>z.Kat).OrderBy(g=>g.Key))
                    Console.WriteLine("  KAT "+g.Key+" "+g.First().KatAdi+" ok="+g.Sum(z=>z.Hacim).ToString("0.0")+" m3 eksik="+g.Count(z=>z.Hata()!=null)+" H="+string.Join(";",g.Where(z=>z.Yukseklik.HasValue).GroupBy(z=>Math.Round(z.Yukseklik.Value,2)).OrderByDescending(h=>h.Sum(z=>z.AlanM2)).Take(4).Select(h=>h.Key.ToString("0.00")+"("+h.Sum(z=>z.AlanM2).ToString("0")+")")));
                foreach(var g in p.Uyarilar.Take(3)) Console.WriteLine("  "+g);
            }
            catch(Exception e){Console.WriteLine("SAMPLE REJECTED "+Path.GetFileName(path)+": "+e.Message);}
        }
        Console.WriteLine("PASS "+n+" assertions");
    }
}
