using System;
using System.Globalization;
using ST4PlanIdCiz;

static class P
{
    static int ok, fail;
    static void Esit(string ad, double beklenen, double bulunan, double tol = 1e-6)
    {
        bool e = Math.Abs(beklenen - bulunan) <= tol;
        if (e) ok++; else fail++;
        Console.WriteLine((e ? "PASS " : "FAIL ") + ad + " beklenen=" + beklenen.ToString("0.###", CultureInfo.InvariantCulture) + " bulunan=" + bulunan.ToString("0.###", CultureInfo.InvariantCulture));
    }
    static void Dogru(string ad, bool k) { if (k) ok++; else fail++; Console.WriteLine((k ? "PASS " : "FAIL ") + ad); }

    static int Main()
    {
        var ci = CultureInfo.InvariantCulture;
        // --- STASteel 3.4.16 (KOS D1, Derbent) ile karşılaştırma: aynı malzeme kabulleri ---
        var s = KalipIskelesiAyar.Varsayilan(KalipSistemi.Endustriyel);
        s.Levha = KiKesit.Levha("18", 18, 10000, 30, 3);
        s.Izgara = KiKesit.Dikdortgen("100x100", 100, 100, 10000, 30, 3);
        var h20 = KiKesit.H20(); h20.MIzin = h20.VIzin = h20.EIIzin = 0; s.Tasiyici = h20; s.KolonDikey = h20;
        s.MaksIzgaraAralik = 2; s.MaksDikmeAralik = 5; s.MaksKolonDikeyAralik = 2; s.MaksKusakAralik = 2;
        Esit("STA levha p=7,40 -> 0,70", 0.70, KalipIskelesiHesap.Aciklik(s.Levha, 7.40, s).Secilen);
        Esit("STA levha p=8,63 -> 0,65", 0.65, KalipIskelesiHesap.Aciklik(s.Levha, 8.63, s).Secilen);
        Esit("STA H20 p=7,40 a2=1,50 masa -> 1,40", 1.40, KalipIskelesiHesap.Aciklik(h20, 7.40 * 1.5, s, 40 / 2.0).Secilen);
        Esit("STA H20 p=8,63 a2=1,50 masa -> 1,20", 1.20, KalipIskelesiHesap.Aciklik(h20, 8.63 * 1.5, s, 40 / 2.0).Secilen);
        Esit("STA H20 p=7,90 a2=1,50 masa -> 1,35", 1.35, KalipIskelesiHesap.Aciklik(h20, 7.90 * 1.5, s, 40 / 2.0).Secilen);
        Esit("STA H20 p=6,18 a2=1,30 teleskopik -> 1,10", 1.10, KalipIskelesiHesap.Aciklik(h20, 6.18 * 1.3, s, 20 / 2.0).Secilen);
        Esit("STA H20 p=6,18 a2=1,95 teleskopik -> 0,75", 0.75, KalipIskelesiHesap.Aciklik(h20, 6.18 * 1.95, s, 20 / 2.0).Secilen);
        Esit("Yanal basinc R=2 T=20 -> 58,5", 58.5, KalipIskelesiHesap.YanalBasinc(s, 4.3, out _, out _), 1e-9);
        Esit("Yanal basinc hidrostatik 0,6 m -> 15", 15.0, KalipIskelesiHesap.YanalBasinc(s, 0.6, out _, out _), 1e-9);
        Esit("STA kolon levha p=58,5 -> 0,35", 0.35, KalipIskelesiHesap.Aciklik(s.Levha, 58.5, s).Secilen);
        Esit("STA kolon H20 w=58,5x0,35 -> 0,75", 0.75, KalipIskelesiHesap.Aciklik(h20, 58.5 * 0.35, s).Secilen);
        // Tebliğ Tablo 1: 20 kPa, t=18, F15/E15 -> 280 mm
        var f15 = KiKesit.Levha("F15/E15", 18, 1500, 15, 1.0);
        double l = Math.Min(Math.Min(KalipIskelesiHesap.Aciklik(f15, 20, s).Egilme, KalipIskelesiHesap.Aciklik(f15, 20, s).Sehim), 9);
        Dogru("Teblig Tablo 1 (20 kPa, 18 mm, F15/E15) ~ 280 mm: " + (l * 1000).ToString("0", ci), Math.Abs(l * 1000 - 280) < 8);
        // Ahşap dikme (Tebliğ 5a-b), C14 10x10
        Esit("Ahsap dikme 10x10 C14 3,0 m ~ 36,7 kN", 36.7, KalipIskelesiHesap.AhsapDikmeNEm(100, 3.0, 16, 4700, 2), 0.15);
        Esit("Ahsap dikme 10x10 C14 2,5 m ~ 47,7 kN", 47.7, KalipIskelesiHesap.AhsapDikmeNEm(100, 2.5, 16, 4700, 2), 0.15);
        Esit("Ahsap dikme 10x10 C14 3,5 m ~ 28,3 kN", 28.3, KalipIskelesiHesap.AhsapDikmeNEm(100, 3.5, 16, 4700, 2), 0.15);
        Esit("Ahsap dikme narinlik > 50 -> 0", 0, KalipIskelesiHesap.AhsapDikmeNEm(100, 5.1, 16, 4700, 2));

        // --- Varsayılan iki sistem: tutarlılık ---
        foreach (KalipSistemi sis in new[] { KalipSistemi.Endustriyel, KalipSistemi.Ahsap })
        {
            var a = KalipIskelesiAyar.Varsayilan(sis);
            Console.WriteLine("== " + sis + " | levha " + a.Levha.Ad + " | izgara " + a.Izgara.Ad + " | tasiyici " + a.Tasiyici.Ad);
            foreach (double t in new[] { 12.0, 15, 20, 25, 30 })
                foreach (double hh in new[] { 2.8, 3.5, 4.5, 6.0 })
                {
                    var d = KalipIskelesiHesap.Doseme(a, t, hh - t / 100);
                    Console.WriteLine(string.Format(ci, "D t={0} H={1:0.00} p={2:0.00} a1={3:0.00}({4}) a2={5:0.00}({6}) a3={7:0.00}({8}) N={9:0.0}/{10:0.0} {11} bag={12} {13}",
                        t, d.HM, d.P, d.A1, d.Izgara.Belirleyen, d.A2, d.Tasiyici.Belirleyen, d.A3, d.Dikme.Belirleyen, d.NDikme, d.NEm, d.DikmeAd, d.BagSayisi, string.Join("|", d.Uyarilar)));
                    Dogru("  dikme N<=Nem", d.NEm <= 0 || d.NDikme <= d.NEm + 1e-6);
                    Dogru("  aralik sinirlari", d.A1 <= a.MaksIzgaraAralik + 1e-9 && d.A2 <= a.MaksTasiyiciAralik + 1e-9 && d.A3 <= a.MaksDikmeAralik + 1e-9);
                }
            foreach (var (b, hk) in new[] { (25.0, 50.0), (30, 60), (50, 60), (80, 80), (40, 120) })
            {
                var k = KalipIskelesiHesap.Kiris(a, b, hk, 15, 3.0 - hk / 100);
                Console.WriteLine(string.Format(ci, "K {0}x{1} p={2:0.00} izgara={3:0.00}({4}) oran={5:0.00} dikme={6:0.00}({7}) N={8:0.0}/{9:0.0} yan h={10:0.00} pyan={11:0.0} yandikey={12:0.00} gergi {13}x{14:0.00} N={15:0.0}",
                    b, hk, k.P, k.TabanIzgara.Secilen, k.TabanIzgara.Belirleyen, k.IzgaraOran, k.Dikme.Secilen, k.Dikme.Belirleyen, k.NDikme, k.NEm, k.YanYukseklik, k.PYan, k.YanDikey.Secilen, k.GergiSira, k.GergiAralik, k.NGergi));
                Dogru("  kiris yeterli", k.Yeterli);
            }
            foreach (var (b, hk, per) in new[] { (40.0, 40.0, false), (60, 80, false), (80, 80, false), (30, 300, true), (35, 520, true) })
            {
                var k = KalipIskelesiHesap.Kolon(a, b, hk, 3.0, per);
                Console.WriteLine(string.Format(ci, "S {0}x{1} {2} p={3:0.0} dikey={4:0.00}({5}) kusak={6:0.00}({7}) x{8} gergi={9:0.00}({10}) N={11:0.0}/{12:0.0} payanda {13}+{14} N={15:0.0}/{16:0.0} L={17:0.00} {18}",
                    b, hk, per ? "perde" : "kolon", k.PMaks, k.Dikey.Secilen, k.Dikey.Belirleyen, k.Kusak.Secilen, k.Kusak.Belirleyen, k.KusakAdet, k.Gergi.Secilen, k.Gergi.Belirleyen, k.NGergi, k.GergiNEmKullanilan,
                    k.PayandaUzun, k.PayandaKisa, k.NPayanda, k.NPayandaEm, k.PayandaBoy, string.Join("|", k.Uyarilar)));
                Dogru("  kolon yeterli", k.Yeterli);
            }
        }
        var dz = KalipIskelesiHesap.Diz(5.0, 1.5, 0.3);
        Dogru("Diz 5,0 m / 1,5 -> 4 aralik: " + string.Join(";", dz.ConvertAll(x => x.ToString("0.00", ci))), dz.Count == 4 && Math.Abs(dz[0] - 0.3) < 1e-9 && Math.Abs(dz[3] - 4.7) < 1e-9);
        Esit("Alt kat kapasitesi G=6 Q=2 t=18", 1.4 * 6 + 1.6 * 2 - 4.5, KalipIskelesiHesap.AltKatKapasitesi(6, 2, 18));
        // Karma: ahşap kalıp + çelik dikme
        {
            var km = KalipIskelesiAyar.Varsayilan(KalipSistemi.Ahsap, "C14", 0, true);
            var ah = KalipIskelesiAyar.Varsayilan(KalipSistemi.Ahsap);
            var dk = KalipIskelesiHesap.Doseme(km, 15, 2.85); var da = KalipIskelesiHesap.Doseme(ah, 15, 2.85);
            Dogru("Karma: ahsap kalip, celik dikme bayraklari", km.Ahsap && km.Karma && !km.AhsapDikme && ah.AhsapDikme && !ah.Karma);
            Dogru("Karma: izgara ve tasiyici araligi ahsapla ayni", dk.A1 == da.A1 && dk.A2 == da.A2);
            Esit("Karma: teleskopik Nem = 20/2", 10.0, dk.NEm);
            Dogru("Karma: yatay bag yok, kule degil, yeterli", dk.BagSayisi == 0 && !dk.Kule && dk.Yeterli);
            Dogru("Karma: 4,5 m kalip altinda kule", KalipIskelesiHesap.Doseme(km, 15, 4.5).Kule);
            Dogru("Karma: celik payanda", KalipIskelesiHesap.Kolon(km, 30, 50, 3.0, false).NPayandaEm == 10.0);
        }
        Console.WriteLine("TOPLAM PASS=" + ok + " FAIL=" + fail);
        return fail == 0 ? 0 : 1;
    }
}
