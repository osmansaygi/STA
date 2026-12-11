namespace IstinatDuvari
{
    /// <summary>Donatı yerleşimi: pozlar, çubuk şekilleri (kesit düzleminde, m) ve metraj.</summary>
    public sealed partial class DuvarHesap
    {
        public Donati GovdeAna, GovdeUstDonati;
        /// <summary>Gövde arka yüz donatısı tek parça mı (kısa duvar)? Değilse filiz + üst çubuk.</summary>
        public bool TekParca;
        public double Pas => G.Paspayi / 100;
        public double Bindirme(int cap) => G.KenetCarpan * cap / 1000.0;
        /// <summary>Çekme yüzünde, tüm çubukların aynı kesitte eklendiği bindirme: TS 500 9.2 l0 = α1·lb, α1 = 1 + 0,5·r = 1,5; lb = 0,12·fyd/fctd·ø ≥ 20ø. Girdideki katsayıdan kısa olamaz.</summary>
        public double BindirmeCekme(int cap) => Yuvarla5(Math.Max(Bindirme(cap), 1.5 * Math.Max(0.12 * Fyd / Fctd, 20) * cap / 1000.0));

        private static double Yuvarla5(double m) => Math.Ceiling(m * 20 - 1e-6) / 20;
        private static double Uzunluk((double X, double Y)[] p)
        {
            double s = 0;
            for (int i = 1; i < p.Length; i++) s += Math.Sqrt(Sq(p[i].X - p[i - 1].X) + Sq(p[i].Y - p[i - 1].Y));
            return Math.Round(s, 2);
        }
        private int EnineAdet(double araCm) => (int)Math.Floor((G.Uzunluk - 2 * Pas) * 100 / araCm + 1e-6) + 1;
        private (int Adet, double Boy) Boyuna(int nokta, int cap)
        {
            double l = G.Uzunluk - 2 * Pas, lap = Bindirme(cap);
            int n = Math.Max(1, (int)Math.Ceiling((l - lap) / Math.Max(1, G.MaxBoy - lap) - 1e-9));
            return (nokta * n, Math.Round((l + (n - 1) * lap) / n, 2));
        }
        /// <summary>Gövde arka yüz çubuğunun ekseni.</summary>
        private double XArka(double y, int cap) => Xb(Math.Max(y, Hk)) - Pas - cap / 2000.0;

        private void PozEkle(string ad, Donati d, (double X, double Y)[] sekil, (double X, double Y)[] noktalar = null, int adet = -1, double boy = -1, bool ciroz = false)
        {
            var p = new Poz { No = Pozlar.Count + 1, Ad = ad, Cap = d.Cap, Ara = ciroz ? 0 : d.Ara, Sekil = sekil, Noktalar = noktalar, Ciroz = ciroz };
            if (noktalar != null && !ciroz) { var b = Boyuna(noktalar.Length, d.Cap); p.Adet = b.Adet; p.Boy = b.Boy; }
            else { p.Adet = adet > 0 ? adet : EnineAdet(d.Ara); p.Boy = boy > 0 ? boy : Uzunluk(sekil); }
            if (p.Boy > G.MaxBoy + 1e-6) Uyarilar.Add($"Poz {p.No} ({ad}) boyu {p.Boy:0.00} m, en büyük çubuk boyunu ({G.MaxBoy:0.##} m) aşıyor; ek yapılmalıdır.");
            Pozlar.Add(p);
        }

        /// <summary>Temel boyuna çubuk yerleri: iki uç, gövde çubuk hizaları ve aralarda en çok "ara" aralıkla eşit bölme.</summary>
        private static List<double> BoyunaX(double x0, double x1, double g1, double g2, double ara)
        {
            var sabit = new List<double> { x0 };
            if (g1 > x0 + 0.05 && g1 < x1 - 0.05) sabit.Add(g1);
            if (g2 > sabit[^1] + 0.05 && g2 < x1 - 0.05) sabit.Add(g2);
            sabit.Add(x1);
            var r = new List<double>();
            for (int i = 0; i + 1 < sabit.Count; i++)
            {
                double a = sabit[i], b = sabit[i + 1]; int n = Math.Max(1, (int)Math.Ceiling((b - a) / Math.Max(0.05, ara) - 1e-6));
                if (i == 1 && g1 > x0 + 0.05 && g2 > g1 && Math.Abs(a - g1) < 1e-9 && Math.Abs(b - g2) < 1e-9) n = 1;   // gövde içinde ara çubuk yok
                for (int k = 0; k < n; k++) r.Add(a + (b - a) * k / n);
            }
            r.Add(x1);
            return r;
        }

        private void DonatiYerlesimi()
        {
            var g = G; double c = Pas, hs = g.H - Hk, xh = Xb(Hk);
            if (g.Agirlik) { MetrajHesap(); return; }   // donatısız
            GovdeAna = Govde.Don ?? new Donati(32, 10);
            var ana = GovdeAna; var on = GovdeOnDusey ?? new Donati((int)g.MinCap, 25);
            var yArka = GovdeYatayArka ?? new Donati((int)g.MinCap, 25); var yOn = GovdeYatayOn ?? new Donati((int)g.MinCap, 25);
            var alt = TemelAlt ?? new Donati(32, 10); var ust = TemelUst ?? new Donati(32, 10);
            var bAlt = TemelBoyunaAlt ?? new Donati((int)g.MinCap, 25); var bUst = TemelBoyunaUst ?? new Donati((int)g.MinCap, 25);
            TekParca = hs <= Math.Max(0, g.TekParcaH) + 1e-9;

            // ---- gövde arka yüz: kademeli donatı. Moment yükseklikle hızla azaldığından (≈ h³) yüksek duvarda donatı yukarıda azaltılır:
            // tercih "iki çubuktan biri kesilir" (aynı çap, iki kat aralık — şantiyede en kolayı), olmazsa aynı aralıkta küçük çap.
            // Parça boyu 1 m'den kısa kalacaksa bölünmez; 6 m üstü gövdede ikinci kademe aranır.
            var ustD = ana; double y0 = Hk; Donati ust2 = null; double y1 = double.NaN;
            IEnumerable<Donati> Adaylar(Donati altD, double y)
            {
                if (altD.Ara * 2 <= 30 + 1e-9 && on.Ara >= altD.Ara - 1e-9) { var yari = new Donati(altD.Cap, altD.Ara * 2); if (yari.As + 1e-9 >= GovdeAsGerekli(y, yari.Cap)) yield return yari; }
                foreach (int cap in Caplar.Where(k => k >= (int)g.MinCap && k < altD.Cap))
                {
                    var dn = new Donati(cap, altD.Ara);
                    if (dn.As + 1e-9 >= GovdeAsGerekli(y, cap)) { yield return dn; break; }
                }
            }
            if (!TekParca && hs > 3.5 && !g.Payandali && !g.Bodrum)
            {
                double enIyi = ana.As * (BindirmeCekme(ana.Cap) + hs);
                for (double y = Hk + 1.0; y <= Math.Min(Hk + hs * 0.6, g.H - 1.0) + 1e-9; y += 0.25)
                    foreach (var dn in Adaylar(ana, y))
                    {
                        double w = ana.As * (y - Hk + BindirmeCekme(dn.Cap)) + dn.As * (g.H - y);
                        if (dn.Cap == ana.Cap) w *= 0.95;   // yarı yarıya kesme: %5'e kadar fark göze alınır
                        if (w < enIyi - 1e-6) { enIyi = w; ustD = dn; y0 = y; }
                    }
                if (y0 > Hk && hs > 6)
                {
                    double enIyi2 = ustD.As * (g.H - y0) * 0.97;   // ikinci kademe en az %3 kazandırmalı
                    for (double y = y0 + 1.5; y <= g.H - 1.0 + 1e-9; y += 0.25)
                        foreach (var dn in Adaylar(ustD, y))
                        {
                            double w = ustD.As * (y - y0 + BindirmeCekme(dn.Cap)) + dn.As * (g.H - y);
                            if (dn.Cap == ustD.Cap) w *= 0.95;
                            if (w < enIyi2 - 1e-6) { enIyi2 = w; ust2 = dn; y1 = y; }
                        }
                }
            }
            if (!TekParca && hs > 3.5 && !g.Payandali && !g.Bodrum) ElleKademe(ana, ref ustD, ref y0, ref ust2, ref y1);
            GovdeUstDonati = ustD; UstDonatiAlt = y0; FilizUst = TekParca ? g.H - c : Math.Min(g.H - c, Yuvarla5(y0 + BindirmeCekme(ustD.Cap)));
            GovdeUst2Donati = ust2; Ust2DonatiAlt = y1;
            if (!TekParca && y0 > Hk)
            {
                KesimKotu = y0;
                Kontroller.Add(new Kontrol("Betonarme", $"Gövde üst bölümü (temel altından {y0:0.00} m): eğilme donatısı {ustD}", GovdeAsGerekli(y0, ustD.Cap), ustD.As, "cm²/m", "en elverişsiz birleşim"));
                if (ust2 != null) Kontroller.Add(new Kontrol("Betonarme", $"Gövde en üst bölümü (temel altından {y1:0.00} m): eğilme donatısı {ust2}", GovdeAsGerekli(y1, ust2.Cap), ust2.As, "cm²/m", "en elverişsiz birleşim"));
            }

            // ---- gövde düşey çubukları
            double yAyak = c + (alt.Cap + bAlt.Cap) / 1000.0 + ana.Cap / 2000.0, xa = XArka(Hk, ana.Cap), yTepe = g.H - c - ana.Cap / 2000.0;
            double ayak = Bindirme(ana.Cap), onYer = xa - c, arkaYer = B - c - xa;
            int yon = onYer >= Math.Min(ayak, arkaYer) ? -1 : +1;            // ayak öne (ön ampatmana) doğru; yer yoksa arkaya
            ayak = Math.Max(0.15, Math.Min(ayak, yon < 0 ? onYer : arkaYer));
            double xOn = Xf + c + on.Cap / 2000.0, kapak = Math.Max(0.1, g.TepeKal - 2 * c - on.Cap / 1000.0);
            if (TekParca)
                PozEkle("Gövde arka yüz düşey", ana, new[] { (xa + yon * ayak, yAyak), (xa, yAyak), (xa, Hk), (XArka(yTepe, ana.Cap), yTepe), (XArka(yTepe, ana.Cap) - kapak, yTepe) });
            else
            {
                PozEkle("Gövde arka yüz filiz", ana, new[] { (xa + yon * ayak, yAyak), (xa, yAyak), (xa, Hk), (XArka(FilizUst, ana.Cap), FilizUst) });
                double kay = (ana.Cap + ustD.Cap) / 2000.0; yTepe = g.H - c - ustD.Cap / 2000.0;
                if (ust2 == null)
                    PozEkle("Gövde arka yüz düşey", ustD, new[] { (XArka(y0, ustD.Cap) - kay, y0), (XArka(yTepe, ustD.Cap) - kay, yTepe), (XArka(yTepe, ustD.Cap) - kay - kapak, yTepe) });
                else
                {
                    double yOrta = Math.Min(g.H - c, Yuvarla5(y1 + BindirmeCekme(ust2.Cap))); yTepe = g.H - c - ust2.Cap / 2000.0;
                    PozEkle("Gövde arka yüz düşey (orta)", ustD, new[] { (XArka(y0, ustD.Cap) - kay, y0), (XArka(yOrta, ustD.Cap) - kay, yOrta) });
                    PozEkle("Gövde arka yüz düşey (üst)", ust2, new[] { (XArka(y1, ust2.Cap), y1), (XArka(yTepe, ust2.Cap), yTepe), (XArka(yTepe, ust2.Cap) - kapak, yTepe) });
                }
            }
            double yAyakOn = yAyak + (ana.Cap + on.Cap) / 2000.0, ayakOn = Math.Max(0.15, Math.Min(Bindirme(on.Cap), B - c - xOn));
            int yonOn = B - c - xOn >= 0.3 ? +1 : -1; if (yonOn < 0) ayakOn = Math.Max(0.15, Math.Min(Bindirme(on.Cap), xOn - c));
            OnFilizUst = TekParca ? g.H - c : Math.Min(g.H - c, Yuvarla5(Hk + Bindirme(on.Cap)));
            if (TekParca)
                PozEkle("Gövde ön yüz düşey", on, new[] { (xOn + yonOn * ayakOn, yAyakOn), (xOn, yAyakOn), (xOn, g.H - c), (xOn + 0.10, g.H - c) });
            else
            {
                PozEkle("Gövde ön yüz filiz", on, new[] { (xOn + yonOn * ayakOn, yAyakOn), (xOn, yAyakOn), (xOn, OnFilizUst) });
                PozEkle("Gövde ön yüz düşey", on, new[] { (xOn + on.Cap / 1000.0, OnFilizUst - Bindirme(on.Cap)), (xOn + on.Cap / 1000.0, g.H - c), (xOn + on.Cap / 1000.0 + 0.10, g.H - c) });
            }

            // ---- gövde yatay çubukları (kesitte nokta; düşey çubukların iç yanında)
            var nA = new List<(double, double)>(); var nO = new List<(double, double)>();
            for (double y = Hk + 0.05; y <= g.H - c + 1e-9; y += yArka.Ara / 100) nA.Add((XArka(y, ana.Cap) - (ana.Cap + yArka.Cap) / 2000.0, y));
            for (double y = Hk + 0.05; y <= g.H - c + 1e-9; y += yOn.Ara / 100) nO.Add((xOn + (on.Cap + yOn.Cap) / 2000.0, y));
            PozEkle("Gövde arka yüz yatay", yArka, null, nA.ToArray());
            PozEkle("Gövde ön yüz yatay", yOn, null, nO.ToArray());

            // ---- temel
            double yb = c + alt.Cap / 2000.0, kanca = Math.Min(0.15, Math.Max(0.1, Dt - 2 * c)), x1 = c + alt.Cap / 2000.0, x2 = B - c - alt.Cap / 2000.0;
            PozEkle("Temel alt enine", alt, new[] { (x1, yb + kanca), (x1, yb), (x2, yb), (x2, yb + kanca) });
            double Yt(double x) => TemelUstY(x) - c - ust.Cap / 2000.0;
            double u1 = c + alt.Cap / 1000.0 + ust.Cap / 2000.0, u2 = B - u1, yAlt = c + alt.Cap / 1000.0;
            var su = new List<(double, double)> { (u1, yAlt), (u1, Yt(u1)) };
            if (g.Guse > 1e-6) { if (Xf > u1 + 0.05) su.Add((Xf, Yt(Xf))); if (xh < u2 - 0.05) su.Add((xh, Yt(xh))); }
            su.Add((u2, Yt(u2))); su.Add((u2, yAlt));
            PozEkle("Temel üst enine", ust, su.ToArray());
            var tA = new List<(double, double)>(); var tU = new List<(double, double)>();
            // boyuna çubuklar: uçlarda ve gövde düşey çubuklarının hizasında birer çubuk, aralar eşit (örnek pafta düzeni)
            double xg1 = xOn, xg2 = xa;
            foreach (double x in BoyunaX(u1, u2, xg1, xg2, bAlt.Ara / 100)) tA.Add((x, c + alt.Cap / 1000.0 + bAlt.Cap / 2000.0));
            foreach (double x in BoyunaX(u1, u2, xg1, xg2, bUst.Ara / 100)) tU.Add((x, TemelUstY(x) - c - ust.Cap / 1000.0 - bUst.Cap / 2000.0));
            PozEkle("Temel alt boyuna", bAlt, null, tA.ToArray());
            PozEkle("Temel üst boyuna", bUst, null, tU.ToArray());

            // ---- çirozlar (ø8): düşey çubukların ve yatay çubukların kesiştiği yerde, iki yüzdeki çubuğa denk gelir.
            // Yatayda en seyrek düşey aralığın (arka / ön, kademeler dahil) katı, düşeyde yatay aralığın katı; ikisi de ≤ 50 cm (≥ 4 adet/m², TS 500 12.3).
            double sv = new[] { ana.Ara, on.Ara, ustD.Ara, ust2?.Ara ?? 0 }.Max(), sh = yOn.Ara;
            int nx = Math.Max(1, (int)Math.Floor(50 / sv + 1e-9)); CirozAdim = Math.Max(1, (int)Math.Floor(50 / sh + 1e-9));
            CirozX = nx * sv; CirozY = CirozAdim * sh;
            var cz = new List<(double, double)>();
            for (int i = CirozAdim; i < nO.Count; i += CirozAdim) cz.Add((xOn, nO[i].Item2));
            double tOrt = (g.TepeKal + GovdeKal(Hk)) / 2;
            int czAdet = (int)Math.Ceiling(hs * 100 / CirozY - 1e-9) * Math.Max(1, (int)Math.Ceiling(g.Uzunluk * 100 / CirozX - 1e-9));
            PozEkle($"Gövde çirozu ({CirozX:0}×{CirozY:0} cm)", new Donati(8, 50), null, cz.ToArray(), czAdet, Math.Round(Math.Max(0.1, tOrt - 2 * c) + 0.16, 2), true);

            // ---- kayma dişi: U çubuk (kolları temele kenetlenir) ve boyuna çubuklar
            if (g.Dis)
            {
                var dd = DisDonati ?? new Donati((int)g.MinCap, 20); double r = dd.Cap / 2000.0;
                double dx0 = DisX0 + c + r, dx1 = DisX1 - c - r, dyb = -g.DisDerinlik + c + r, dyu = Math.Min(Hk - c - 0.03, Bindirme(dd.Cap) - g.DisDerinlik + c);
                dyu = Math.Max(dyu, Math.Min(Hk - c - 0.03, 0.25));
                PozEkle("Kayma dişi U çubuğu", dd, new[] { (dx0, dyu), (dx0, dyb), (dx1, dyb), (dx1, dyu) });
                var bn = new List<(double, double)>(); var bd = new Donati((int)g.MinCap, 20); double br = (dd.Cap + bd.Cap) / 2000.0;
                for (double y = dyb + br; y < -0.05; y += 0.20) { bn.Add((dx0 + br, y)); bn.Add((dx1 - br, y)); }
                if (bn.Count == 0) { bn.Add((dx0 + br, dyb + br)); bn.Add((dx1 - br, dyb + br)); }
                PozEkle("Kayma dişi boyuna", bd, null, bn.ToArray());
            }
            // ---- payandalar: eğik çekme çubukları, yatay ve düşey bağlar (bir kesit boyu = bir payanda aralığı)
            if (g.Payandali)
            {
                int np = PayandaSayisi; double t = g.PayandaKal, yB = TemelUstY(B), xt = Xb(g.H), cp = PayandaCap / 1000.0, off = c + cp / 2;
                double ex = xt - B, ey = g.H - yB, el = Math.Sqrt(ex * ex + ey * ey); ex /= el; ey /= el;
                double p0x = B - ey * off, p0y = yB + ex * off;   // eğik yüzün içeri ötelenmiş çizgisi (normal (−ey, ex))
                double xa1 = B - off, ya1 = p0y + (xa1 - p0x) / ex * ey;
                if (double.IsNaN(ya1) || double.IsInfinity(ya1)) ya1 = yB;
                double yc = g.H - off, xc = p0x + (yc - p0y) / ey * ex;
                double ybas = c + alt.Cap / 1000.0 + bAlt.Cap / 1000.0 + cp / 2, xson = Xf + c + on.Cap / 1000.0 + cp / 2;
                PozEkle("Payanda eğik çekme çubuğu", new Donati(PayandaCap, 0), new[] { (xa1, ybas), (xa1, ya1), (xc, yc), (xson, yc) }, null, PayandaAdet * np);
                var ybg = PayandaYatayBag ?? new Donati(12, 20); var db = PayandaDuseyBag ?? new Donati(12, 20);
                double ic = t - 2 * c - ybg.Cap / 1000.0;
                PayandaYatayY.Clear(); double lt = 0;
                for (double y = Hk + 0.10; y <= g.H - c - 0.05 + 1e-9; y += ybg.Ara / 100) { PayandaYatayY.Add(y); lt += PayandaYuzX(y) - c - (Xf + c); }
                double lort = PayandaYatayY.Count > 0 ? lt / PayandaYatayY.Count : 0.5;
                PozEkle("Payanda yatay bağı (iki kollu U)", ybg, new[] { (0.0, 0.0), (lort, 0.0), (lort, ic), (0.0, ic) }, null, Math.Max(1, PayandaYatayY.Count) * np, Math.Round(2 * lort + ic, 2));
                PayandaDuseyX.Clear(); double ht = 0;
                for (double x = xh + 0.10; x <= B - c - 0.05 + 1e-9; x += db.Ara / 100) { PayandaDuseyX.Add(x); double yu = x <= xt ? g.H - c : yB + (x - B) * (g.H - yB) / (xt - B) - c; ht += yu - c; }
                double hort = PayandaDuseyX.Count > 0 ? ht / PayandaDuseyX.Count : 0.5;
                PozEkle("Payanda düşey bağı (iki kollu U)", db, new[] { (0.0, hort), (0.0, 0.0), (ic, 0.0), (ic, hort) }, null, Math.Max(1, PayandaDuseyX.Count) * np, Math.Round(2 * hort + ic, 2));
            }

            // ---- poz sırası ve numaraları (örnek pafta): temel üst, temel alt, boyuna / yatay (aynı çap ve boy tek poz), çiroz, gövde arka, gövde ön
            int Sira(Poz p) => p.Ad.StartsWith("Temel üst enine") ? 0 : p.Ad.StartsWith("Temel alt enine") ? 1 : p.Ciroz ? 3 : p.Sekil == null ? 2 : p.Ad.StartsWith("Gövde arka") ? 4 : 5;
            var sirali = Pozlar.Select((p, i) => (p, i)).OrderBy(t => Sira(t.p)).ThenBy(t => t.i).Select(t => t.p).ToList();
            Pozlar.Clear(); Pozlar.AddRange(sirali);
            int no = 0; var duz = new Dictionary<(int, double), int>();
            foreach (var p in Pozlar)
            {
                if (p.Sekil == null && !p.Ciroz) { var k = (p.Cap, Math.Round(p.Boy, 2)); if (!duz.TryGetValue(k, out var n)) duz[k] = n = ++no; p.No = n; }
                else p.No = ++no;
            }

            MetrajHesap();
        }

        /// <summary>Beton, kalıp (iki uç yüz dahil; diş zemine karşı dökülür) ve donatı metrajı, kesitte gösterilen duvar boyu için.</summary>
        private void MetrajHesap()
        {
            var g = G;
            BetonM3 = AlanBeton * g.Uzunluk;
            double arkaYuz = Math.Sqrt(Sq(g.H - Hk) + Sq(Xb(Hk) - Xb(g.H)));
            KalipM2 = ((g.H - Hk) + arkaYuz + 2 * Dt) * g.Uzunluk + 2 * AlanBeton;
            if (g.Payandali)
            {
                double kenar = Math.Sqrt(Sq(B - Xb(g.H)) + Sq(g.H - TemelUstY(B)));
                KalipM2 += PayandaSayisi * (2 * PayandaAlan + kenar * g.PayandaKal - g.PayandaKal * (g.H - Hk));
            }
            DemirKg = Pozlar.Sum(p => p.Kg);
        }
    }
}
