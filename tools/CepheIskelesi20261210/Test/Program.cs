using System;
using System.Linq;
using ST4PlanIdCiz;
static class P
{
    static void Main(string[] a)
    {
        var ay = new CiAyar();
        foreach (double h in new[] { 5.0, 10, 15, 20, 22.5, 25, 30, 37.5, 45 })
            foreach (var set in new[] { CiKesitSeti.Tip1(), CiKesitSeti.Tip2() })
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var s = CepheIskelesiHesap.Hesapla(h, ay, set);
                var d = s.Burkulma.Where(x => x.Eleman.StartsWith("D")).OrderByDescending(x => x.Oran / x.Sinir).First();
                var c = s.Burkulma.Where(x => x.Eleman.StartsWith("C")).OrderByDescending(x => x.Oran / x.Sinir).FirstOrDefault();
                var e = s.Egilme.OrderByDescending(x => x.Sig / x.SigEm).First();
                Console.WriteLine($"h={h,5} {set.Ad} kat={s.Kat} yeterli={s.Yeterli} maks={s.MaksOran:0.00} ({s.MaksEleman}) | dikme N={d.N:0.00} M={d.Mx:0.0}/{d.My:0.0} oran={d.Oran:0.00}<{d.Sinir} {d.Komb} lam={d.Lambda:0.0} | capraz N={c?.N:0.00} oran={c?.Oran:0.00} | enine M={e.Deger:0.0} sig={e.Sig:0.0} | ankraj={s.MaksAnkrajKn:0.00} taban={s.MaksTabanKn:0.00} | {sw.ElapsedMilliseconds} ms");
            }
        var s20 = CepheIskelesiHesap.Hesapla(20, ay, CiKesitSeti.Tip1());
        Console.WriteLine($"Aref {s20.ARefDik} {s20.ARefPar} ek {s20.AEkSDik} {s20.AEkSPar} {s20.AEkDDik} {s20.AEkDPar} N={s20.YatayCalismaKn}");
        foreach (var r in s20.Ruzgar) Console.WriteLine($"{r.Kat} {r.Qs:0.00} {r.FsDik:0.00} {r.FsPar:0.00} {r.Qd:0.00} {r.FdDik:0.00} {r.FdPar:0.00}");
        foreach (var x in s20.Burkulma.Take(6)) Console.WriteLine($"{x.Eleman} N={x.N:0.00} M={x.Mx:0.00}/{x.My:0.00} {x.Komb} {x.SigEb:0.0}/{x.SigBem:0.0} {x.Oran:0.00}");
    }
}
