using System.Globalization;
using CelikCati;

namespace CelikParapet
{
    /// <summary>Dikme (her babada bir): hat üzerindeki yeri, komşu açıklıklar, yük genişliği, rüzgâr bölgesi.</summary>
    public sealed class Dikme
    {
        public int No; public Baba B; public double S, L1, L2, Genislik, Cp; public string Bolge = "D";
        public string Ad => "D" + No;
        // karakteristik etkiler (taban, + kaplama tarafına doğru)
        public double NG, MG, Vw, Mw, Fq, Mq, Fe, Me, Zg, W;
        public double[] Fw;     // kuşak kotlarındaki rüzgâr kuvvetleri (kN)
        public double Sehim;    // servis, mm
    }

    /// <summary>
    /// Sürekli kiriş (kuşak): dikmelerde mesnetli, uçlarda konsollu; açıklık başına düzgün yayılı yük. Açı-deplasman yöntemi (mesnet dönmeleri).
    /// Sonuçlar EI = 1 için (sehimler 1/EI ile ölçeklenir). Moment işareti: alt lif çekme +.
    /// </summary>
    public sealed class SurekliKiris
    {
        public double[] Ml, Mr, Mmax, Vmax, Sehim, R; public double KonsolSehim0, KonsolSehim1;
        public static SurekliKiris Coz(double[] L, double[] w, double a0, double w0, double a1, double w1)
        {
            int ns = L.Length, n = ns + 1; var k = new double[n, n]; var f = new double[n];
            for (int j = 0; j < ns; j++)
            {
                double c = 2 / L[j], fem = w[j] * L[j] * L[j] / 12;
                k[j, j] += 2 * c; k[j, j + 1] += c; k[j + 1, j] += c; k[j + 1, j + 1] += 2 * c;
                f[j] += fem; f[j + 1] -= fem;
            }
            f[0] -= w0 * a0 * a0 / 2; f[n - 1] += w1 * a1 * a1 / 2;
            var th = Gauss(k, f, n);
            var s = new SurekliKiris { Ml = new double[ns], Mr = new double[ns], Mmax = new double[ns], Vmax = new double[ns], Sehim = new double[ns], R = new double[n] };
            for (int j = 0; j < ns; j++)
            {
                double c = 2 / L[j], fem = w[j] * L[j] * L[j] / 12, l = L[j], q = w[j];
                double mab = c * (2 * th[j] + th[j + 1]) - fem, mba = c * (th[j] + 2 * th[j + 1]) + fem;
                double ml = mab, mr = -mba, vl = q * l / 2 + (mr - ml) / l, vr = q * l - vl;
                double x0 = q > 1e-12 ? Math.Clamp(vl / q, 0, l) : 0, mp = ml + vl * x0 - q * x0 * x0 / 2;
                s.Ml[j] = ml; s.Mr[j] = mr; s.Mmax[j] = Math.Max(Math.Max(Math.Abs(ml), Math.Abs(mr)), Math.Abs(mp)); s.Vmax[j] = Math.Max(Math.Abs(vl), Math.Abs(vr));
                double dm = 0;
                for (int i = 1; i < 40; i++) { double x = l * i / 40; double v = q * x * (l * l * l - 2 * l * x * x + x * x * x) / 24 + ml * x * (l - x) * (2 * l - x) / (6 * l) + mr * x * (l * l - x * x) / (6 * l); dm = Math.Max(dm, Math.Abs(v)); }
                s.Sehim[j] = dm; s.R[j] += vl; s.R[j + 1] += vr;
            }
            s.R[0] += w0 * a0; s.R[n - 1] += w1 * a1;
            s.KonsolSehim0 = w0 * Math.Pow(a0, 4) / 8 + Math.Abs(th[0]) * a0; s.KonsolSehim1 = w1 * Math.Pow(a1, 4) / 8 + Math.Abs(th[n - 1]) * a1;
            return s;
        }
        private static double[] Gauss(double[,] a, double[] b, int n)
        {
            var m = (double[,])a.Clone(); var x = (double[])b.Clone();
            for (int i = 0; i < n; i++)
            {
                for (int r = i + 1; r < n; r++) { if (Math.Abs(m[r, i]) < 1e-15) continue; double t = m[r, i] / m[i, i]; for (int c = i; c < n; c++) m[r, c] -= t * m[i, c]; x[r] -= t * x[i]; }
            }
            for (int i = n - 1; i >= 0; i--) { double s = x[i]; for (int c = i + 1; c < n; c++) s -= m[i, c] * x[c]; x[i] = s / m[i, i]; }
            return x;
        }
    }

    public sealed record Komb(string Ad, double GG, double GQ, double GW, double GE, double Isaret, double EN, double ET, string Metin);
    public sealed record TabanKuvvet(string Dikme, string Komb, double N, double Mn, double Vn, double Mt, double Vt, bool Deprem);

    /// <summary>Taban levhası + ankraj düzeni (mm).</summary>
    public sealed record AnkrajDuzeni(double D, double Hef, double T, double Bn, double Bt, double Ea)
    {
        public double Sn => Bn - 2 * Ea; public double St => Bt - 2 * Ea;
        public string Tanim => FormattableString.Invariant($"PL{Bn:0}×{Bt:0}×{T:0}, 4 M{D:0} hef {Hef:0}");
    }

    /// <summary>
    /// Çelik parapet hesabı (ÇYTHYE 2016 YDKT): dikmeler babaya ankastre konsol, kuşaklar dikmeler arasında açıklık (basit kiriş momenti, güvenli taraf).
    /// Rüzgâr TS EN 1991-1-4 7.4.1 (serbest duvar / parapet, Tablo 7.9, φ = 1), deprem TBDY 2018 Bölüm 13 (yapısal olmayan eleman), insan itme yükü TS EN 1991-1-1.
    /// </summary>
    public sealed class ParapetHesap
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public readonly Altlik A; public readonly ParapetGirdi G;
        public readonly Celik Celik; public Kesit Dk, Kk;
        public readonly List<string> Uyarilar = new();

        // geometri (m)
        public double BabaGen, BabaBoy, BabaH, DosemeKot, Hd, KapAlt, KapUst, Hp, UstKot, Ze;
        public List<double> Kusaklar = new(); public List<double> KusakTrib = new();
        public List<Dikme> Dikmeler = new();
        public double HatL, BasCikma, SonCikma;
        public List<double> Koseler = new();
        // yükler
        public EnRuzgar.Sonuc Ruz; public double Qp, Ce;
        public (string Ad, double Yuk, double Kalinlik, double Sehim) KapD, KapI;
        public double GD, GI, ED, EI;   // kN/m², dikme ekseninden kaplama ağırlık merkezine (m, + kaplama tarafı)
        public double CpA, CpB, CpC, CpD;
        public List<Komb> Dayanim = new(), Servis = new();
        public List<ElemanSonuc> Tumu = new();
        public AnkrajDuzeni Duzen;
        public List<TabanKuvvet> Taban = new();
        public double Fck, FubAnkraj; public const double Fexx = 420;
        public double AKusak, ATaban;
        public double HesapSuresi;
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);
        public double KusakSehimSiniri => G.KusakSehim > 0 ? G.KusakSehim : Math.Max(KapD.Sehim, KapI.Sehim);
        public double KusakL(double yayBoyu, double sOrta) => G.YaydaBukulu ? yayBoyu : Kiris(sOrta - yayBoyu / 2, sOrta + yayBoyu / 2);

        public ParapetHesap(Altlik a, ParapetGirdi g)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            A = a; G = g; Celik = Celik.Bul(g.Celik);
            Dk = Kesit.Bul(g.Dikme) ?? throw new InvalidOperationException("Dikme profili tanınmadı: " + g.Dikme);
            Kk = Kesit.Bul(g.Kusak) ?? throw new InvalidOperationException("Kuşak profili tanınmadı: " + g.Kusak);
            if (Dk.Tur != KesitTuru.Kutu || Kk.Tur != KesitTuru.Kutu) throw new InvalidOperationException("Dikme ve kuşak kutu profil olmalıdır (ör. RH200x100x5, RH100x50x3).");

            Fck = double.Parse(g.Beton.TrimStart('C'), Inv);
            FubAnkraj = g.AnkrajSinifi switch { "4.6" => 400, "5.6" => 500, _ => 800 };
            Geometri();
            Yukler();
            Kombinasyonlar();
            KusakKontrol();
            DikmeKontrol();
            KaynakKontrol();
            AyakKontrol();
            HesapSuresi = sw.Elapsed.TotalMilliseconds;
        }

        private static double V(double formdan, double cizimden, double varsayilan) => formdan > 0 ? formdan : !double.IsNaN(cizimden) && cizimden > 0 ? cizimden : varsayilan;

        // ------------------------------------------------------------------ geometri
        private void Geometri()
        {
            var a = A; var g = G;
            BabaGen = V(g.BabaGenislik, a.Babalar.Min(b => b.Gen), 0.30);
            BabaBoy = V(g.BabaBoy, a.Babalar.Min(b => b.Boy), 0.30);
            BabaH = V(g.BabaYukseklik, a.BabaYukseklik, 0.40);
            DosemeKot = !double.IsNaN(g.DosemeKot) ? g.DosemeKot : !double.IsNaN(a.DosemeKot) ? a.DosemeKot : 0;
            Hd = V(g.DikmeBoy, a.DikmeBoy, 2.40);
            KapAlt = !double.IsNaN(g.KaplamaAlt) ? g.KaplamaAlt : !double.IsNaN(a.KaplamaAlt) ? a.KaplamaAlt : 0.10;
            KapUst = V(g.KaplamaUst, a.KaplamaUst, Hd + 0.05);
            if (g.KusakAdet > 0)
            {
                double ilk = g.KusakIlk > 0 ? g.KusakIlk : 0.25, ara = g.KusakAralik > 0 ? g.KusakAralik : (Hd - 0.2 - ilk) / Math.Max(1, g.KusakAdet - 1);
                for (int i = 0; i < g.KusakAdet; i++) Kusaklar.Add(ilk + i * ara);
            }
            else if (a.Kusaklar.Count > 0) Kusaklar.AddRange(a.Kusaklar);
            else { for (double z = 0.25; z < Hd - 0.05; z += 0.40) Kusaklar.Add(z); Uyarilar.Add("Kuşak kotları çizimden okunamadı: 25 cm'den başlayıp 40 cm aralık kabul edildi."); }
            Kusaklar = Kusaklar.Where(z => z > 0 && z <= Hd + 1e-6).OrderBy(z => z).ToList();
            if (Kusaklar.Count == 0) throw new InvalidOperationException("Kuşak kotu yok.");
            for (int i = 0; i < Kusaklar.Count; i++)
            {
                double lo = i == 0 ? Math.Min(KapAlt, Kusaklar[0]) : (Kusaklar[i - 1] + Kusaklar[i]) / 2;
                double hi = i == Kusaklar.Count - 1 ? Math.Max(KapUst, Kusaklar[i]) : (Kusaklar[i] + Kusaklar[i + 1]) / 2;
                KusakTrib.Add(hi - lo);
            }
            Hp = BabaH + Math.Max(KapUst, Hd);
            UstKot = DosemeKot + Hp;
            Ze = Math.Max(UstKot - g.ZeminKot, 1);
            double toplamGen = Dk.H / 1000 + 2 * Kk.B / 1000;
            if (toplamGen > BabaGen + 1e-6) Uyarilar.Add(FormattableString.Invariant($"Dikme ({Dk.H:0}) + 2 kuşak ({Kk.B:0}) = {toplamGen * 1000:0} mm, baba genişliğini ({BabaGen * 1000:0} mm) aşıyor."));

            HatL = a.Hat.L; Koseler = a.Hat.Koseler();
            var bl = a.Babalar;
            BasCikma = a.Hat.Kapali ? 0 : bl[0].S; SonCikma = a.Hat.Kapali ? 0 : HatL - bl[^1].S;
            for (int i = 0; i < bl.Count; i++)
            {
                double l1 = i > 0 ? bl[i].S - bl[i - 1].S : a.Hat.Kapali ? bl[0].S + HatL - bl[^1].S : 0;
                double l2 = i < bl.Count - 1 ? bl[i + 1].S - bl[i].S : a.Hat.Kapali ? bl[0].S + HatL - bl[^1].S : 0;
                double gen = (l1 + l2) / 2 + (i == 0 ? BasCikma : 0) + (i == bl.Count - 1 ? SonCikma : 0);
                Dikmeler.Add(new Dikme { No = i + 1, B = bl[i], S = bl[i].S, L1 = l1, L2 = l2, Genislik = gen });
            }
            if (BasCikma > 0.6 || SonCikma > 0.6) Uyarilar.Add(FormattableString.Invariant($"Hat ucunda son babadan sonra {Math.Max(BasCikma, SonCikma):0.00} m konsol kuşak var."));
        }

        /// <summary>İki yay boyu arasında hat üzerindeki noktalar arası kiriş (düz) uzunluk.</summary>
        public double Kiris(double s1, double s2) { var p = A.Hat.Nokta(s1); var q = A.Hat.Nokta(s2); return Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)); }

        // ------------------------------------------------------------------ yükler
        /// <summary>TS EN 1991-1-4 Tablo 7.9 (φ = 1): serbest uçtan uzaklığa göre bölge ve cp,net; l/h ile ara değer.</summary>
        public (double A, double B, double C, double D) CpUc()
        {
            double lh = HatL / Hp;
            (double, double, double, double) T3 = (2.3, 1.4, 1.2, 1.2), T5 = (2.9, 1.8, 1.4, 1.2), T10 = (3.4, 2.1, 1.7, 1.2);
            (double, double, double, double) Ara((double A, double B, double C, double D) p, (double A, double B, double C, double D) q, double t) => (p.A + (q.A - p.A) * t, p.B + (q.B - p.B) * t, p.C + (q.C - p.C) * t, p.D + (q.D - p.D) * t);
            if (A.Hat.Kapali || !G.UclarSerbest) return T10;
            if (lh <= 3) return T3; if (lh <= 5) return Ara(T3, T5, (lh - 3) / 2); if (lh <= 10) return Ara(T5, T10, (lh - 5) / 5); return T10;
        }
        public static readonly (double A, double B, double C, double D) CpKose = (2.1, 1.8, 1.4, 1.2);

        /// <summary>Hat üzerindeki s noktasında cp,net ve bölge adı.</summary>
        public (double Cp, string Bolge) CpNokta(double s)
        {
            double h = Hp; var uc = CpUc();
            (double, string) Bol((double A, double B, double C, double D) t, double x) => x < 0.3 * h ? (t.A, "A") : x < 2 * h ? (t.B, "B") : x < 4 * h ? (t.C, "C") : (t.D, "D");
            var best = (t: uc.D, "D");
            if (!A.Hat.Kapali && G.UclarSerbest) { var r = Bol(uc, Math.Min(s, HatL - s)); if (r.Item1 > best.Item1) best = r; }
            if (G.KoseBolgesi) foreach (var k in Koseler) { var r = Bol(CpKose, Math.Abs(s - k)); if (r.Item1 > best.Item1) best = r; }
            return (best.Item1 * G.CpArtis, best.Item2);
        }
        /// <summary>[s1, s2] aralığında boy ağırlıklı ortalama cp,net (bölgelerin yük bileşkesi; açıklık yükü olarak).</summary>
        public double CpOrt(double s1, double s2)
        {
            if (s2 - s1 < 1e-6) return CpNokta(s1).Cp;
            double t = 0; const int n = 200;
            for (int i = 0; i < n; i++) t += CpNokta(s1 + (s2 - s1) * (i + 0.5) / n).Cp;
            return t / n;
        }
        /// <summary>[s1, s2] aralığında en büyük cp,net.</summary>
        public (double Cp, string Bolge) CpAralik(double s1, double s2)
        {
            var r = CpNokta(s1);
            for (int i = 1; i <= 40; i++) { var q = CpNokta(s1 + (s2 - s1) * i / 40); if (q.Cp > r.Cp) r = q; }
            return r;
        }

        public double DepremKatsayi
        {
            get
            {
                double c = 0.4 * G.Sds * G.Ie * (1 + 2 * Math.Clamp(G.ZH, 0, 1)) * (2.5 / 2.5);
                return Math.Clamp(c, 0.3 * G.Sds * G.Ie, 1.6 * G.Sds * G.Ie);
            }
        }

        private void Yukler()
        {
            var g = G;
            Ruz = EnRuzgar.Hesapla(Ze, g.RuzgarHizi, g.Arazi); Qp = Ruz.Qp; Ce = Ruz.Ce;
            var u = CpUc(); CpA = u.A; CpB = u.B; CpC = u.C; CpD = u.D;
            KapD = Kaplamalar.Bul(Kaplamalar.Dis, g.DisKaplama); KapI = Kaplamalar.Bul(Kaplamalar.Ic, g.IcKaplama);
            GD = KapD.Yuk + g.IlaveSabit; GI = KapI.Yuk + (KapI.Yuk > 0 ? g.IlaveSabit : 0);
            double hc = Dk.H / 1000, bk = Kk.B / 1000;
            ED = hc / 2 + bk + g.DisBosluk / 1000 + KapD.Kalinlik / 2000;
            EI = -(hc / 2 + bk + g.IcBosluk / 1000 + KapI.Kalinlik / 2000);
            double hk = KapUst - KapAlt, gk = Kk.G * 1.10 * 9.81 / 1000, gd = Dk.G * 1.10 * 9.81 / 1000, ce = DepremKatsayi;
            int nk = Kusaklar.Count;
            AciklikHazirla();
            // kuşak sürekli kiriş tepkileri: her sıra için rüzgâr (açıklık başına cp) ve üst sırada insan yükü
            var rW = new double[nk][]; double[] rQ = null;
            for (int i = 0; i < nk; i++)
            {
                double tr = KusakTrib[i];
                rW[i] = SurekliKiris.Coz(SpL, SpCp.Select(c => Qp * c * tr).ToArray(), BasCikma, Qp * Cp0 * tr, SonCikma, Qp * Cp1 * tr).R;
            }
            rQ = SurekliKiris.Coz(SpL, SpL.Select(_ => g.InsanYuku).ToArray(), BasCikma, g.InsanYuku, SonCikma, g.InsanYuku).R;
            for (int j = 0; j < Dikmeler.Count; j++)
            {
                var d = Dikmeler[j]; double w = d.Genislik;
                var cp = new List<(double, string)>();
                if (j > 0) cp.Add((SpCp[j - 1], SpBolge[j - 1])); else if (BasCikma > 0.02) cp.Add((Cp0, B0));
                if (j < SpL.Length) cp.Add((SpCp[j], SpBolge[j])); else if (SonCikma > 0.02) cp.Add((Cp1, B1));
                var en = cp.OrderByDescending(x => x.Item1).First(); d.Cp = en.Item1; d.Bolge = en.Item2;
                d.Fw = new double[nk];
                for (int i = 0; i < nk; i++) d.Fw[i] = rW[i][j];
                d.Vw = d.Fw.Sum(); d.Mw = Enumerable.Range(0, nk).Sum(i => d.Fw[i] * Kusaklar[i]);
                double gD = GD * hk * w, gI = GI * hk * w, gK = 2 * nk * gk * w, gDk = gd * Hd, gH = g.Harpusta * w;
                d.NG = gD + gI + gK + gDk + gH; d.W = d.NG;
                d.MG = gD * ED + gI * EI;
                d.Zg = (gD * (KapAlt + KapUst) / 2 + gI * (KapAlt + KapUst) / 2 + gK * Kusaklar.Average() + gDk * Hd / 2 + gH * Hd) / Math.Max(d.NG, 1e-9);
                d.Fq = rQ[j]; d.Mq = d.Fq * Hd;
                d.Fe = ce * d.NG; d.Me = d.Fe * d.Zg;
            }
        }

        private void Kombinasyonlar()
        {
            Dayanim.Add(new Komb("Y1", 1.4, 0, 0, 0, 1, 0, 0, "1,4G"));
            foreach (var (s, k) in new[] { (1.0, "+"), (-1.0, "−") })
            {
                Dayanim.Add(new Komb("Y2" + k, 1.2, 1.6, 0, 0, s, 0, 0, $"1,2G {k} 1,6Q"));
                Dayanim.Add(new Komb("Y3" + k, 1.2, 0.5, 1.6, 0, s, 0, 0, $"1,2G {k} 1,6W {k} 0,5Q"));
                Dayanim.Add(new Komb("Y4" + k, 0.9, 0, 1.6, 0, s, 0, 0, $"0,9G {k} 1,6W"));
                Dayanim.Add(new Komb("Y5" + k, 1.2, 0, 0, 1, s, 1, 0.3, $"1,2G {k} Edik {k} 0,3Eboy"));
                Dayanim.Add(new Komb("Y6" + k, 1.2, 0, 0, 1, s, 0.3, 1, $"1,2G {k} 0,3Edik {k} Eboy"));
                Dayanim.Add(new Komb("Y7" + k, 0.9, 0, 0, 1, s, 1, 0.3, $"0,9G {k} Edik {k} 0,3Eboy"));
                Servis.Add(new Komb("S1" + k, 1, 0, 1, 0, s, 0, 0, $"G {k} W"));
                Servis.Add(new Komb("S2" + k, 1, 1, 0, 0, s, 0, 0, $"G {k} Q"));
            }
        }

        public TabanKuvvet Kuvvet(Dikme d, Komb k) => new(d.Ad, k.Ad,
            k.GG * d.NG,
            k.GG * d.MG + k.Isaret * (k.GQ * d.Mq + k.GW * d.Mw + k.GE * k.EN * d.Me),
            k.Isaret * (k.GQ * d.Fq + k.GW * d.Vw + k.GE * k.EN * d.Fe),
            k.GE * k.ET * d.Me, k.GE * k.ET * d.Fe, k.GE > 0);

        // ------------------------------------------------------------------ kuşaklar
        /// <summary>Kuşak açıklıkları: (yay boyu, orta s, hesap boyu L, cp, bölge, konsol mu).</summary>
        public List<(double Yay, double S, double L, double Cp, string Bolge, bool Konsol)> Acikliklar()
        {
            var l = new List<(double, double, double, double, string, bool)>();
            var bl = Dikmeler;
            for (int i = 0; i + 1 < bl.Count; i++)
            {
                double s1 = bl[i].S, s2 = bl[i + 1].S, yay = s2 - s1; var cp = CpAralik(s1, s2);
                l.Add((yay, (s1 + s2) / 2, G.YaydaBukulu ? yay : Kiris(s1, s2), cp.Cp, cp.Bolge, false));
            }
            if (A.Hat.Kapali && bl.Count > 1) { double yay = bl[0].S + HatL - bl[^1].S; var cp = CpNokta(0); l.Add((yay, 0, yay, cp.Cp, cp.Bolge, false)); }
            if (BasCikma > 0.02) { var cp = CpAralik(0, bl[0].S); l.Add((BasCikma, BasCikma / 2, 2 * BasCikma, cp.Cp, cp.Bolge, true)); }
            if (SonCikma > 0.02) { var cp = CpAralik(bl[^1].S, HatL); l.Add((SonCikma, HatL - SonCikma / 2, 2 * SonCikma, cp.Cp, cp.Bolge, true)); }
            return l;
        }

        // kuşak açıklıkları (dikmeler arası) ve uç konsolları
        public double[] SpL, SpYay, SpS, SpCp; public string[] SpBolge; public double Cp0, Cp1; public string B0 = "D", B1 = "D";
        private void AciklikHazirla()
        {
            var bl = Dikmeler; int ns = bl.Count - 1;
            SpL = new double[ns]; SpYay = new double[ns]; SpS = new double[ns]; SpCp = new double[ns]; SpBolge = new string[ns];
            for (int j = 0; j < ns; j++)
            {
                double s1 = bl[j].S, s2 = bl[j + 1].S; var cp = CpAralik(s1, s2);
                SpYay[j] = s2 - s1; SpS[j] = (s1 + s2) / 2; SpL[j] = G.YaydaBukulu ? s2 - s1 : Kiris(s1, s2); SpCp[j] = CpOrt(s1, s2); SpBolge[j] = cp.Bolge;
            }
            var c0 = CpAralik(0, bl[0].S); Cp0 = CpOrt(0, bl[0].S); B0 = c0.Bolge;
            var c1 = CpAralik(bl[^1].S, HatL); Cp1 = CpOrt(bl[^1].S, HatL); B1 = c1.Bolge;
            if (A.Hat.Kapali) Uyarilar.Add("Kapalı hat: kuşaklar son dikme ile ilk dikme arasında da sürekli kabul edilmedi (güvenli taraf: o açıklık konsol değil, hesaba katılmadı) — kontrol edilmeli.");
        }

        private void KusakKontrol()
        {
            var kd = new KesitDayanim(Kk, Celik);
            double E = Celik.E * 1e3, gk = Kk.G * 1.10 * 9.81 / 1000, bk = Kk.B / 1000, ce = DepremKatsayi;   // E kN/m²
            double EIy = E * Kk.Iy * 1e-12, EIx = E * Kk.Ix * 1e-12;
            int ns = SpL.Length; var bir = SpL.Select(_ => 1.0).ToArray();
            foreach (bool dis in new[] { true, false })
            {
                double gy = dis ? GD : GI, ek = bk / 2 + (dis ? G.DisBosluk / 1000 + KapD.Kalinlik / 2000 : G.IcBosluk / 1000 + KapI.Kalinlik / 2000);
                if (!dis && KapI.Yuk <= 0) continue;
                var s = new ElemanSonuc { Ad = dis ? "Kuşaklar — kaplama yüzü" : "Kuşaklar — arka yüz", Kesit = Kk.Gorunen, Anahtar = dis ? "KusakD" : "KusakI" };
                double bOran = -1; Kontrol[] bK = null; string bNot = "";
                double sehW = 0, sehWs = 1, sehG = 0, sehGs = 1; string sWyer = "", sGyer = "";
                for (int i = 0; i < Kusaklar.Count; i++)
                {
                    double tr = KusakTrib[i], wG = gy * tr + gk, t = gy * tr * ek, wQ = i == Kusaklar.Count - 1 ? G.InsanYuku : 0;
                    var kW = SurekliKiris.Coz(SpL, SpCp.Select(c => Qp * c * tr).ToArray(), BasCikma, Qp * Cp0 * tr, SonCikma, Qp * Cp1 * tr);
                    var kG = SurekliKiris.Coz(SpL, bir.Select(x => x * wG).ToArray(), BasCikma, wG, SonCikma, wG);
                    var kQ = SurekliKiris.Coz(SpL, bir.Select(x => x * wQ).ToArray(), BasCikma, wQ, SonCikma, wQ);
                    // açıklıklar + iki uç konsolu (konsol: M = w·a²/2)
                    var yerler = Enumerable.Range(0, ns).Select(j => (j, SpL[j], SpCp[j], SpBolge[j], kW.Mmax[j], kG.Mmax[j], kQ.Mmax[j], kW.Vmax[j], kG.Vmax[j], kQ.Vmax[j], kW.Sehim[j] / EIy, kG.Sehim[j] / EIx, false)).ToList();
                    if (BasCikma > 0.02) yerler.Add((-1, BasCikma, Cp0, B0, Qp * Cp0 * tr * BasCikma * BasCikma / 2, wG * BasCikma * BasCikma / 2, wQ * BasCikma * BasCikma / 2, Qp * Cp0 * tr * BasCikma, wG * BasCikma, wQ * BasCikma, kW.KonsolSehim0 / EIy, kG.KonsolSehim0 / EIx, true));
                    if (SonCikma > 0.02) yerler.Add((-2, SonCikma, Cp1, B1, Qp * Cp1 * tr * SonCikma * SonCikma / 2, wG * SonCikma * SonCikma / 2, wQ * SonCikma * SonCikma / 2, Qp * Cp1 * tr * SonCikma, wG * SonCikma, wQ * SonCikma, kW.KonsolSehim1 / EIy, kG.KonsolSehim1 / EIx, true));
                    foreach (var (j, L, cp, bol, mW, mG, mQ, vW, vG, vQ, dW, dG, konsol) in yerler)
                    {
                        double mE = ce * mG, vE = ce * vG, Tg = t * (konsol ? L : L / 2);
                        foreach (var (ad, fg, fh, fv) in new[]
                        {
                            ("1,4G", 1.4, 0.0, 0.0),
                            ("1,2G + 1,6W + 0,5Q", 1.2, 1.6 * mW + 0.5 * mQ, 1.6 * vW + 0.5 * vQ),
                            ("0,9G + 1,6W", 0.9, 1.6 * mW, 1.6 * vW),
                            ("1,2G + 1,6Q", 1.2, 1.6 * mQ, 1.6 * vQ),
                            ("1,2G + E", 1.2, mE, vE),
                        })
                        {
                            double mx = fg * mG, my = fh, vx = fg * vG, vy = fv, tt = fg * Tg;
                            double rM = mx * 1e6 / (0.9 * kd.Mnx) + my * 1e6 / (0.9 * kd.Mny);
                            double rV = Math.Max(vx * 1e3 / (0.9 * kd.Vnx), vy * 1e3 / (0.9 * kd.Vny)), rT = tt * 1e6 / (0.9 * kd.Tn);
                            double rB = rM + Math.Pow(rV + rT, 2);
                            if (rB > bOran)
                            {
                                bOran = rB;
                                bNot = FormattableString.Invariant($"{i + 1}. sıra (z = {Kusaklar[i]:0.00} m, şerit {tr:0.00} m), {(konsol ? "uç konsol" : $"{j + 1}. açıklık")} L = {L:0.00} m, cp = {cp:0.00} ({bol})");
                                bK = new[]
                                {
                                    new Kontrol("Eğilme Mx/φMnx + My/φMny ≤ 1 (ÇYTHYE 11.1)", rM, 1, "", ad),
                                    new Kontrol("Kesme V/φVn (düşey / yatay en elverişsiz)", rV, 1, "", ad),
                                    new Kontrol("Burulma T/φTn (kaplama dışmerkezliği)", rT, 1, "", ad),
                                    new Kontrol("Birleşik (Mr/Mc) + (Vr/Vc + Tr/Tc)² ≤ 1 (AISC H3.2)", rB, 1, "", ad),
                                };
                                s.D["Mx"] = mx; s.D["My"] = my; s.D["T"] = tt; s.D["V"] = Math.Max(vx, vy); s.D["L"] = L; s.D["wW"] = Qp * cp * tr; s.D["wG"] = wG; s.D["t"] = t;
                            }
                        }
                        double lim = (konsol ? Math.Max(2 * L, j == -1 ? SpL[0] : SpL[^1]) : L) * 1000;
                        string yer = FormattableString.Invariant($"{i + 1}. sıra, {(konsol ? "uç konsol" : $"{j + 1}. açıklık")} L = {L:0.00} m");
                        if (dW * 1000 / (lim / KusakSehimSiniri) > sehW / sehWs) { sehW = dW * 1000; sehWs = lim / KusakSehimSiniri; sWyer = yer; }
                        if (dG * 1000 / (lim / G.KusakDuseySehim) > sehG / sehGs) { sehG = dG * 1000; sehGs = lim / G.KusakDuseySehim; sGyer = yer; }
                    }
                }
                s.Kontroller.AddRange(bK);
                s.Kontroller.Add(new Kontrol($"Yatay sehim (rüzgâr, servis) ≤ L/{KusakSehimSiniri:0}" + (sWyer != "" ? " — " + sWyer : ""), sehW, sehWs, "mm", "W"));
                s.Kontroller.Add(new Kontrol($"Düşey sehim (zati, servis) ≤ L/{G.KusakDuseySehim:0}" + (sGyer != "" ? " — " + sGyer : ""), sehG, sehGs, "mm", "G"));
                s.Notlar.Add("Belirleyici yer: " + bNot + ".");
                s.Notlar.Add("Kuşaklar dikmelerde mesnetli sürekli kiriş olarak çözülmüştür (açıklık başına rüzgâr bölgesi, uçlarda konsol). Burulma her dikmede tutulu kabul edilmiştir. Her yüzün kuşakları rüzgârın net basıncının tamamını alacak şekilde boyutlandırılmıştır (güvenli taraf).");
                if (A.Hat.Parcalar.Any(p => p.Yay)) s.Notlar.Add(G.YaydaBukulu ? "Yaylı bölgede kuşaklar silindirle bükülür; açıklık yay boyu alınmıştır (eğrilikten doğan burulma ihmal)." : "Yaylı bölgede kuşaklar dikmeler arasında düz (poligon); kaplama alt konstrüksiyonu yayı izler.");
                s.D["Mnx"] = kd.Mnx / 1e6; s.D["Mny"] = kd.Mny / 1e6; s.D["Tn"] = kd.Tn / 1e6; s.D["ek"] = ek;
                Tumu.Add(s);
            }
        }

        // ------------------------------------------------------------------ dikmeler
        private void DikmeKontrol()
        {
            var kd = new KesitDayanim(Dk, Celik);
            double E = Celik.E, L = Hd * 1000;
            var (pn, _, klr) = kd.Basinc(2.0 * L, 2.0 * L);
            var s = new ElemanSonuc { Ad = "Dikmeler", Kesit = Dk.Gorunen + " (" + Dk.H.ToString("0", Inv) + " parapete dik)", Anahtar = "Dikme" };
            double bOran = -1; Kontrol bH = null, bV = null; Dikme bD = null; string bk = "";
            double vMax = 0, oV = 0; string kV = "—";
            foreach (var d in Dikmeler)
            {
                foreach (var k in Dayanim)
                {
                    var q = Kuvvet(d, k); Taban.Add(q);
                    double pr = q.N * 1e3, pc = 0.9 * pn, mrx = Math.Abs(q.Mn) * 1e6, mry = Math.Abs(q.Mt) * 1e6, mcx = 0.9 * kd.Mnx, mcy = 0.9 * kd.Mny;
                    double r = pr / pc >= 0.2 ? pr / pc + 8.0 / 9 * (mrx / mcx + mry / mcy) : pr / (2 * pc) + mrx / mcx + mry / mcy;
                    if (r > bOran) { bOran = r; bD = d; bk = k.Ad; s.D["N"] = q.N; s.D["Mn"] = q.Mn; s.D["Mt"] = q.Mt; s.D["Vn"] = q.Vn; }
                    double rv = Math.Max(Math.Abs(q.Vn) * 1e3 / (0.9 * kd.Vnx), Math.Abs(q.Vt) * 1e3 / (0.9 * kd.Vny));
                    if (rv > oV) { oV = rv; kV = k.Ad; vMax = Math.Abs(q.Vn); }
                }
                // servis sehimi: kuşak kotlarındaki noktasal kuvvetler + dışmerkez zati moment + insan yükü
                double ei = E * Dk.Ix, dW = 0;
                for (int i = 0; i < Kusaklar.Count; i++) { double z = Kusaklar[i] * 1000; dW += d.Fw[i] * 1e3 * z * z * (3 * L - z) / (6 * ei); }
                double dQ = d.Fq * 1e3 * L * L * L / (3 * ei), dG = Math.Abs(d.MG) * 1e6 * L * L / (2 * ei);
                d.Sehim = Math.Max(dW, dQ) + dG;
            }
            s.Kontroller.Add(new Kontrol($"Eğilme + eksenel H1 (ÇYTHYE 11.1) — {bD.Ad}", bOran, 1, "", bk));
            s.Kontroller.Add(new Kontrol("Kesme V/φVn", oV, 1, "", kV));
            var dm = Dikmeler.OrderByDescending(x => x.Sehim).First();
            s.Kontroller.Add(new Kontrol($"Üst uç sehimi (servis) ≤ H/{G.DikmeSehim:0} — {dm.Ad}", dm.Sehim, L / G.DikmeSehim, "mm", "G + W / G + Q"));
            s.Kontroller.Add(new Kontrol("Narinlik KL/r ≤ 200 (K = 2, konsol)", klr, 200, "", "—"));
            s.Kontroller.Add(new Kontrol("Dikme + 2 kuşak ≤ baba genişliği", Dk.H + 2 * Kk.B, BabaGen * 1000, "mm", "—"));
            if (kd.Sinif != "kompakt") s.Notlar.Add("Kesit sınıfı: " + kd.Sinif + " (eğilme dayanımı azaltıldı).");
            s.Notlar.Add(FormattableString.Invariant($"Belirleyici dikme {bD.Ad}: yük genişliği {bD.Genislik:0.00} m, cp,net = {bD.Cp:0.00} ({bD.Bolge} bölgesi); φMnx = {0.9 * kd.Mnx / 1e6:0.00} kN·m, φMny = {0.9 * kd.Mny / 1e6:0.00} kN·m, φPn = {0.9 * pn / 1e3:0.0} kN."));
            s.D["phiMnx"] = 0.9 * kd.Mnx / 1e6; s.D["phiMny"] = 0.9 * kd.Mny / 1e6; s.D["phiPn"] = 0.9 * pn / 1e3; s.D["phiVn"] = 0.9 * kd.Vnx / 1e3; s.D["KLr"] = klr;
            Tumu.Add(s);
        }

        // ------------------------------------------------------------------ kaynaklar
        public static double KaynakA(double t1, double t2) { double tmin = Math.Min(t1, t2), a = Math.Floor(0.7 * tmin * 2) / 2; return Math.Max(3, Math.Min(a, tmin)); }

        private void KaynakKontrol()
        {
            double phiF = 0.75 * 0.6 * Fexx;   // N/mm² (kaynak boğaz alanı)
            // kuşak – dikme: kuşak üst ve alt kenarında, dikme genişliği boyunca iki yatay köşe kaynağı
            {
                AKusak = KaynakA(Kk.Tw, Dk.Tw);
                double lw = Dk.B, hk = Kk.H, best = 0; string kb = "—", yer = "";
                var dmax = Dikmeler.OrderByDescending(d => d.Genislik * d.Cp).First();
                foreach (bool dis in new[] { true, false })
                {
                    double gy = dis ? GD : GI, ek = Kk.B / 2000 + (dis ? G.DisBosluk / 1000 + KapD.Kalinlik / 2000 : G.IcBosluk / 1000 + KapI.Kalinlik / 2000);
                    foreach (var d in Dikmeler)
                        for (int i = 0; i < Kusaklar.Count; i++)
                        {
                            double tr = KusakTrib[i], w = Math.Max(d.Genislik, d.Fw[i] / Math.Max(Qp * d.Cp * tr, 1e-9));   // sürekli kiriş tepkisinin etkin genişliği
                            double rn = 1.6 * d.Fw[i], rv = 1.2 * (gy * tr + Kk.G * 9.81e-3 * 1.1) * w, t = 1.2 * gy * tr * ek * w;
                            double fn = (rn * 1e3 / 2 + t * 1e6 / hk) / lw, fv = rv * 1e3 / 2 / lw, f = Math.Sqrt(fn * fn + fv * fv);
                            if (f > best) { best = f; kb = "1,2G + 1,6W"; yer = $"{d.Ad}, {i + 1}. sıra, {(dis ? "kaplama" : "arka")} yüzü"; }
                        }
                }
                var s = new ElemanSonuc { Ad = "Kuşak – dikme köşe kaynağı", Kesit = FormattableString.Invariant($"2 × a{AKusak:0.#} × {lw:0} mm (kuşak üst ve alt kenarı)"), Anahtar = "KaynakK" };
                s.Kontroller.Add(new Kontrol("Kaynak bileşke gerilmesi (çekme + burulma çifti + düşey) ≤ φ·0,6·FEXX·a", best, phiF * AKusak, "N/mm", kb));
                s.Notlar.Add($"Belirleyici: {yer}. Kuşak dikmenin yan yüzünden sürekli geçer; dikme genişliği boyunca üst ve alt kenarından köşe kaynağıyla bağlanır.");
                Tumu.Add(s);
            }
            // dikme – taban levhası: çevre köşe kaynağı
            {
                double h = Dk.H, b = Dk.B; ATaban = KaynakA(Dk.Tw, 12);
                ATaban = Math.Max(ATaban, Math.Ceiling(0.7 * Dk.Tw));
                double aw = 2 * (h + b), sx = h * b + h * h / 3, sy = h * b + b * b / 3, best = 0; string kb = "—", yer = "";
                foreach (var q in Taban)
                {
                    double fN = Math.Abs(-q.N * 1e3 / aw) + Math.Abs(q.Mn) * 1e6 / sx + Math.Abs(q.Mt) * 1e6 / sy;
                    double fV = Math.Sqrt(q.Vn * q.Vn + q.Vt * q.Vt) * 1e3 / aw, f = Math.Sqrt(fN * fN + fV * fV);
                    if (f > best) { best = f; kb = q.Komb; yer = q.Dikme; }
                }
                // gerekli köşe kaynağı; et kalınlığını aşarsa tam nüfuziyetli küt kaynak (dayanım = dikme kesiti)
                double aGer = best / phiF; ATaban = Math.Max(4, Math.Ceiling(aGer * 2) / 2);
                bool cjp = ATaban > Dk.Tw;
                var s = new ElemanSonuc { Ad = "Dikme – taban levhası kaynağı", Kesit = cjp ? "tam nüfuziyetli küt kaynak (dikme ucu pahlı)" : FormattableString.Invariant($"çevre köşe kaynağı a{ATaban:0.#}"), Anahtar = "KaynakT" };
                if (!cjp) s.Kontroller.Add(new Kontrol($"Kaynak bileşke gerilmesi (doğrusal kaynak kesiti) ≤ φ·0,6·FEXX·a — {yer}", best, phiF * ATaban, "N/mm", kb));
                else { ATaban = Dk.Tw; var dk = Tumu.First(e => e.Anahtar == "Dikme"); s.Kontroller.Add(new Kontrol("Tam nüfuziyetli küt kaynak: dayanım dikme kesitine eşit (ÇYTHYE 13.2.1) — dikme eğilme oranı", dk.Kontroller[0].Istem, 1, "", dk.Kontroller[0].Kombinasyon)); s.Notlar.Add(FormattableString.Invariant($"Köşe kaynağı için a = {aGer:0.0} mm gerekiyor (et {Dk.Tw:0} mm): dikme ucu 45° pah açılarak levhaya tam nüfuziyetli küt kaynakla bağlanır, kök tarafına takviye köşe kaynağı a{Math.Min(Dk.Tw, 5):0}.")); }
                Tumu.Add(s);
            }
        }

        // ------------------------------------------------------------------ dikme ayağı (taban levhası + ankraj)
        private static readonly double[] Caplar = { 10, 12, 16, 20, 24 };
        private static readonly double[] Kalinliklar = { 10, 12, 15, 20, 25, 30, 35, 40 };

        public AnkrajDuzeni DuzenYap(double d, double hef, double t)
        {
            double bn = BabaGen * 1000 - 2 * G.LevhaKenar, bt = BabaBoy * 1000 - 2 * G.LevhaKenar;
            double ea = Math.Max(35, Math.Ceiling(2 * d / 5) * 5);
            return new AnkrajDuzeni(d, hef, t, bn, bt, ea);
        }

        private void AyakKontrol()
        {
            double hMax = Math.Max(BabaH * 1000 - 40, 60);
            if (G.AnkrajOto)
            {
                ElemanSonuc son = null; AnkrajDuzeni sec = null;
                foreach (var d in Caplar)
                {
                    foreach (var hef in (G.Kimyasal ? new[] { 8 * d, 10 * d, 12 * d, 15 * d, 20 * d } : new[] { hMax }).Select(x => Math.Min(Math.Ceiling(x / 10) * 10, hMax)).Distinct())
                    {
                        var z = DuzenYap(d, hef, 10); var lv = Levha(z, false); z = z with { T = lv.T };
                        var r = Ankraj(z);
                        if (r.Yeterli && lv.S.Yeterli) { son = r; sec = z; break; }
                        if (son == null || r.Oran < son.Oran) { son = r; sec = z; }
                    }
                    if (son != null && son.Yeterli) break;
                }
                Duzen = sec;
            }
            else
            {
                double d = double.Parse(G.AnkrajCap, Inv);
                double hef = G.Hef > 0 ? G.Hef : Math.Min(Math.Ceiling(10 * d / 10) * 10, hMax);
                Duzen = DuzenYap(d, hef, G.LevhaT);
            }
            var levha = Levha(Duzen, !G.AnkrajOto);
            Tumu.Add(levha.S);
            Tumu.Add(Ankraj(Duzen));
        }

        /// <summary>Levha altı basınç bloğu ve ankraj çekmesi (bir doğrultu): moment M, basınç N (kN, kN·m), levha boyu b ⟂ moment, genişlik w, ankraj aralığı s (mm).</summary>
        public (double T, double C, double A) Blok(double m, double n, double b, double w, double s)
        {
            m = Math.Abs(m) * 1e6; n *= 1e3; double fc = 0.65 * 0.85 * Fck, a = b / 10, t = 0;
            if (m <= n * b / 6) return (0, n / 1e3, b);
            for (int i = 0; i < 40; i++)
            {
                double kol = s / 2 + b / 2 - a / 2;
                t = Math.Max(0, (m - n * (b / 2 - a / 2)) / kol);
                double an = (t + n) / (fc * w);
                if (Math.Abs(an - a) < 0.01) { a = an; break; }
                a = an;
            }
            return (t / 1e3, (t + n) / 1e3, a);
        }

        private (ElemanSonuc S, double T) Levha(AnkrajDuzeni z, bool elle = true)
        {
            double fy = Celik.Fy, m = (z.Bn - 0.95 * Dk.H) / 2, mt = (z.Bt - 0.95 * Dk.B) / 2;
            double mBas = 0, mCek = 0, oBlok = 0; string kb = "—", kc = "—", ko = "—";
            foreach (var q in Taban)
            {
                var (tn, cn, an) = Blok(q.Mn, q.N, z.Bn, z.Bt, z.Sn);
                double fp = cn * 1e3 / (an * z.Bt), x = Math.Min(an, m), mb = fp * x * (m - x / 2);
                if (mb > mBas) { mBas = mb; kb = q.Komb; }
                double kol = Math.Max(z.Sn / 2 - Dk.H / 2, 0), mc = tn * 1e3 * kol / Math.Min(z.Bt, 2 * kol + Dk.B);
                if (mc > mCek) { mCek = mc; kc = q.Komb; }
                double ob = tn > 0 ? an / (z.Bn / 2) : 0; if (ob > oBlok) { oBlok = ob; ko = q.Komb; }
            }
            double mu = Math.Max(mBas, mCek), treq = Math.Sqrt(4 * mu / (0.9 * fy));
            double t = elle ? z.T : Kalinliklar.FirstOrDefault(k => k >= treq - 1e-6 && k >= 10, Kalinliklar[^1]);
            var s = new ElemanSonuc { Ad = "Taban levhası", Kesit = FormattableString.Invariant($"PL{z.Bn:0}×{z.Bt:0}×{t:0}"), Anahtar = "Levha" };
            s.Kontroller.Add(new Kontrol("Levha eğilmesi — beton basıncı (konsol m) Mu ≤ φ·Fy·t²/4", mBas, 0.9 * fy * t * t / 4, "N·mm/mm", kb));
            s.Kontroller.Add(new Kontrol("Levha eğilmesi — ankraj çekmesi", mCek, 0.9 * fy * t * t / 4, "N·mm/mm", kc));
            s.Kontroller.Add(new Kontrol("Basınç bloğu levha yarısına sığar a ≤ B/2 (beton ezilmesi φ·0,85·fc)", oBlok, 1, "", ko));
            s.Kontroller.Add(new Kontrol("Levha babaya sığar (kenar payı ≥ 15 mm)", 15, G.LevhaKenar, "mm", "—"));
            { double ac = Math.Max(z.St / 2 - Dk.B / 2, z.Sn / 2 - Dk.H / 2), ger = AnkrajVidaDetayi.Somun(z.D).S / 2 + 5; s.Kontroller.Add(new Kontrol("Ankraj ekseni – dikme yüzü aralığı ≥ somun / 2 + 5 mm (sıkma)", ger, ac, "mm", "—", "Ankrajlar dikmenin yanında, en az bir doğrultuda dikme yüzünün dışında kalmalıdır.")); }
            s.D["m"] = m; s.D["treq"] = treq;
            return (s, t);
        }

        private ElemanSonuc Ankraj(AnkrajDuzeni z)
        {
            bool kim = G.Kimyasal;
            var s = new ElemanSonuc { Ad = kim ? "Kimyasal ankraj" : "Gömülü ankraj (filiz)", Kesit = z.Tanim + (kim ? ", " + KimyasalHarclar.Bul(G.KimyasalHarc).Ad.ToLower(new CultureInfo("tr-TR")) : ""), Anahtar = "Ankraj" };
            double d = z.D, ab = Math.PI * d * d / 4, ase = 0.78 * ab, futa = Math.Min(FubAnkraj, 860), fck = Fck, hef = z.Hef, tau = KimyasalHarclar.Bul(G.KimyasalHarc).Tau;
            double phiNs = 0.75 * ase * futa / 1e3, phiVs = 0.65 * 0.6 * ase * futa / 1e3;
            double ca = G.LevhaKenar + z.Ea, caT = G.LevhaKenar + z.Ea, ha = BabaH * 1000, sn = z.Sn, st = z.St;
            double kc = kim ? 7 : 10;
            double nb = (hef <= 280 ? kc * Math.Sqrt(fck) * Math.Pow(hef, 1.5) : 3.9 * Math.Sqrt(fck) * Math.Pow(hef, 5.0 / 3)) / 1e3;
            // çekme grubu: çekme tarafındaki 2 ankraj (dik moment) — kenarlar: arka kenar ca, yan kenarlar caT, karşı sıra sn uzakta
            double c15 = 1.5 * hef;
            double anc = (Math.Min(c15, ca) + Math.Min(c15, sn + ca)) * (Math.Min(c15, caT) * 2 + Math.Min(st, 3 * hef)), anco = 9 * hef * hef;
            double cmin = Math.Min(ca, caT), psiEd = cmin < c15 ? 0.7 + 0.3 * cmin / c15 : 1;
            double ncbg = Math.Min(anc / anco, 2) * psiEd * nb;
            double cNa = 10 * d * Math.Sqrt(tau / 7.6), nba = tau * Math.PI * d * hef / 1e3;
            double ana = (Math.Min(cNa, ca) + Math.Min(cNa, sn + ca)) * (Math.Min(cNa, caT) * 2 + Math.Min(st, 2 * cNa)), anao = 4 * cNa * cNa;
            double psiEdNa = cmin < cNa ? 0.7 + 0.3 * cmin / cNa : 1, nag = Math.Min(ana / anao, 2) * psiEdNa * nba;
            // kesme: kenara doğru (parapete dik) — ön sıra (c1 = ca, yarısı) / arka sıra (c1 = ca + sn, tamamı)
            double le = Math.Min(hef, 8 * d);
            double Vb(double c1) => Math.Min(0.6 * Math.Pow(le / d, 0.2) * Math.Sqrt(d) * Math.Sqrt(fck) * Math.Pow(c1, 1.5), 3.7 * Math.Sqrt(fck) * Math.Pow(c1, 1.5)) / 1e3;
            double Vcbg(double c1, double c2, double sp) { double av = (Math.Min(1.5 * c1, c2) * 2 + Math.Min(sp, 3 * c1)) * Math.Min(1.5 * c1, ha), avo = 4.5 * c1 * c1; double pe = c2 < 1.5 * c1 ? 0.7 + 0.3 * c2 / (1.5 * c1) : 1; double ph = Math.Max(1, Math.Sqrt(1.5 * c1 / ha)); return av / avo * pe * ph * Vb(c1); }
            double vOnN = Vcbg(ca, caT, st), vArN = Vcbg(ca + sn, caT, st), vOnT = Vcbg(caT, ca, sn), vArT = Vcbg(caT + st, ca, sn);
            double vcp = (hef >= 65 ? 2 : 1) * (kim ? Math.Min(ncbg, nag) : ncbg) * 2;
            double tMax = 0, vMax = 0, oSt = 0, oK = 0, oA = 0, oV = 0, oP = 0, oE = 0, tSur = 0; string kT = "—", kV = "—", kS = "—", kK = "—", kA = "—", kVv = "—", kP = "—", kE = "—";
            foreach (var q in Taban)
            {
                var bn = Blok(q.Mn, q.N, z.Bn, z.Bt, sn); var bt = Blok(q.Mt, q.N, z.Bt, z.Bn, st);
                double t1 = bn.T / 2 + bt.T / 2, tg = bn.T + bt.T;
                double v1 = Math.Sqrt(q.Vn * q.Vn + q.Vt * q.Vt) / 4;
                if (t1 > tMax) { tMax = t1; kT = q.Komb; }
                if (v1 > vMax) { vMax = v1; kV = q.Komb; }
                double o = Math.Pow(t1 / phiNs, 5.0 / 3) + Math.Pow(v1 / phiVs, 5.0 / 3); if (o > oSt) { oSt = o; kS = q.Komb; }
                if (q.Komb == "Y1" && t1 > tSur) tSur = t1;
                double ds = q.Deprem ? 0.75 : 1;
                double ok = tg / (0.65 * ds * ncbg), oa = kim ? tg / (0.65 * ds * nag) : 0;
                if (ok > oK) { oK = ok; kK = q.Komb; }
                if (oa > oA) { oA = oa; kA = q.Komb; }
                double vn = Math.Abs(q.Vn), vt = Math.Abs(q.Vt);
                double rv = Math.Max(vn / 2 / (0.70 * vOnN), vn / (0.70 * vArN)) + Math.Max(vt / 2 / (0.70 * vOnT), vt / (0.70 * vArT));
                if (rv > oV) { oV = rv; kVv = q.Komb; }
                double rp = Math.Sqrt(vn * vn + vt * vt) / (0.70 * vcp); if (rp > oP) { oP = rp; kP = q.Komb; }
                double on = Math.Max(ok, oa), ovv = Math.Max(rv, rp);
                double et = on <= 0.2 || ovv <= 0.2 ? Math.Max(on, ovv) : (on + ovv) / 1.2;
                if (et > oE) { oE = et; kE = q.Komb; }
            }
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme Nua ≤ φ·Ase·futa (ACI 17.6.1, φ = 0,75)", tMax, phiNs, "kN", kT));
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – kesme Vua ≤ φ·0,6·Ase·futa (ACI 17.7.1, φ = 0,65)", vMax, phiVs, "kN", kV));
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme + kesme (N/φNsa)^5/3 + (V/φVsa)^5/3 ≤ 1", oSt, 1, "", kS));
            if (kim)
            {
                s.Kontroller.Add(new Kontrol("Beton koni kopması ΣN ≤ φNcbg (ACI 17.6.2, baba kenarları etkili)", oK, 1, "", kK));
                s.Kontroller.Add(new Kontrol("Aderans ΣN ≤ φNag (ACI 17.6.5)", oA, 1, "", kA));
                s.Kontroller.Add(new Kontrol("Kalıcı yük altında sürekli çekme Nua,s ≤ 0,55·φ·Nba (1,4G)", tSur, 0.55 * 0.65 * nba, "kN", "Y1"));
                s.Kontroller.Add(new Kontrol("Baba kenarına doğru kesme kopması (ACI 17.7.2, ön / arka sıra)", oV, 1, "", kVv));
                s.Kontroller.Add(new Kontrol("Kaldıraçlı kopma V ≤ φVcpg (ACI 17.7.3)", oP, 1, "", kP));
                s.Kontroller.Add(new Kontrol("Beton çekme + kesme etkileşimi (ACI 17.8)", oE, 1, "", kE));
            }
            else
            {
                // ankraj donatısı (ACI 17.5.2.1): çekme baba boyuna donatısına bindirmeyle, kesme baba üst etriyesine aktarılır
                double asGer = tMax * 2 * 1e3 / (0.75 * G.Fyk);
                s.Notlar.Add(FormattableString.Invariant($"Ankraj donatısı (ACI 17.5.2.1): çekme sırasındaki iki ankrajın kuvveti babanın o yüzündeki boyuna donatıya bindirmeyle aktarılır; bunun için en az As = {asGer:0} mm² (φ = 0,75, fy = {G.Fyk:0} MPa) gerekir. Babada gerekli donatı Bölüm 7'dedir."));
                s.D["AsGer"] = asGer;
                s.Kontroller.Add(new Kontrol("Kenar kesmesi: baba üstündeki kapalı etriye (en az Φ10, ankrajları saran) Vu ≤ φ·2·As·fy", Math.Sqrt(Taban.Max(q => q.Vn * q.Vn + q.Vt * q.Vt)), 0.75 * 2 * 78.5 * G.Fyk / 1e3, "kN", kV));
            }
            s.Kontroller.Add(new Kontrol(kim ? "Baba kenarına uzaklık ca ≥ 6d (ACI 17.9.2)" : "Baba kenarına uzaklık ca ≥ max(3d; 50 mm) (döküm öncesi, beton örtüsü)", kim ? 6 * d : Math.Max(3 * d, 50), Math.Min(ca, caT), "mm", "—"));
            s.Kontroller.Add(new Kontrol("Ankraj aralığı ≥ 6d", 6 * d, Math.Min(sn, st), "mm", "—"));
            s.Kontroller.Add(new Kontrol(kim ? "Gömme derinliği 4d ≤ hef ≤ baba yüksekliği − 40" : "Gömme boyu hef ≥ 15d (uç somunlu / bükülü) ve ≤ baba yüksekliği − 40", kim ? Math.Max(4 * d, 60) : 15 * d, Math.Min(hef, ha - 40), "mm", "—"));
            s.Notlar.Add("Deprem kombinasyonlarında beton çekme dayanımları 0,75 ile azaltılmıştır (ACI 17.10.5.4). Çatlamış beton, ψc = 1. Ase ≈ 0,78·Ab, futa ≤ min(Fub; 860 MPa).");
            if (!kim) s.Notlar.Add("Gömülü ankraj: saplamalar baba betonu dökülmeden önce taban levhası şablonuyla yerleştirilir, uçları baba boyuna donatısına bindirilir (ankraj donatısı, ACI 17.5.2.1). Koni kopması tutucu olarak yine kontrol edilmiştir.");
            s.D["Ncbg"] = ncbg; s.D["Nag"] = nag; s.D["Nb"] = nb; s.D["ANc"] = anc; s.D["ANco"] = anco; s.D["psiEd"] = psiEd; s.D["cNa"] = cNa; s.D["ca"] = ca; s.D["Vcb"] = vOnN; s.D["Vcp"] = vcp; s.D["T"] = tMax; s.D["V"] = vMax; s.D["hef"] = hef; s.D["tau"] = tau;
            return s;
        }

        // ------------------------------------------------------------------ babaya aktarılan yükler
        /// <summary>Her dikme için karakteristik taban kuvvetleri ve babada gerekli boyuna donatı (bilgi).</summary>
        public List<(Dikme D, double MuBaba, double AsGerekli)> BabaDonatisi()
        {
            var l = new List<(Dikme, double, double)>();
            double dd = BabaGen * 1000 - 45, fyd = G.Fyk / 1.15;
            foreach (var d in Dikmeler)
            {
                double mu = Dayanim.Max(k => { var q = Kuvvet(d, k); return Math.Abs(q.Mn) + Math.Abs(q.Vn) * BabaH; });
                l.Add((d, mu, mu * 1e6 / (fyd * 0.9 * dd)));
            }
            return l;
        }

        // ------------------------------------------------------------------ öneri
        public static ParapetGirdi Oner(Altlik a, ParapetGirdi kaynak, out List<string> degisen, bool yalnizYetersiz = false)
        {
            var g = kaynak.Kopya(); var dg = new List<string>(); degisen = dg;
            bool Yeter(ParapetHesap h, params string[] an) => h.Tumu.Where(e => an.Contains(e.Anahtar)).All(e => e.Yeterli);
            ParapetHesap Dene(ParapetGirdi x) { try { return new ParapetHesap(a, x); } catch { return null; } }
            var ilk = Dene(g); if (ilk == null) { dg.Add("Hesap kurulamadı."); return g; }
            double babaMm = ilk.BabaGen * 1000;
            var kk0 = Kesit.Bul(g.Kusak);
            void Ara(string ad, string[] anahtar, List<Kesit> aday, Func<ParapetGirdi, string> oku, Action<ParapetGirdi, string> ata)
            {
                var h0 = Dene(g); if (yalnizYetersiz && h0 != null && Yeter(h0, anahtar)) return;
                // hafiften ağıra doğrusal tarama (ankraj – dikme aralığı gibi geometrik koşullar ağırlıkla monoton değil)
                int iyi = -1;
                for (int i = 0; i < aday.Count && iyi < 0; i++) { var d = g.Kopya(); ata(d, aday[i].Ad); var h = Dene(d); if (h != null && Yeter(h, anahtar)) iyi = i; }
                if (iyi < 0) { dg.Add($"{ad}: listede yeterli kesit yok"); return; }
                string once = oku(g); ata(g, aday[iyi].Ad);
                if (once != oku(g)) dg.Add($"{ad}: {once} → {oku(g)}");
            }
            // kuşak: aynı parapete dik genişlik (B), düşey yükseklik ≥ B
            var kus = Kesit.Kutular.Where(k => Math.Abs(k.B - kk0.B) < 1e-6 && k.H >= k.B && k.H <= 160 && k.Tw >= 3).OrderBy(k => k.G).ToList();
            Ara("Kuşak", new[] { "KusakD", "KusakI", "KaynakK" }, kus, x => x.Kusak, (x, v) => x.Kusak = v);
            var kk = Kesit.Bul(g.Kusak); double hmax = babaMm - 2 * kk.B;
            var dik = Kesit.Kutular.Where(k => k.H <= hmax + 1e-6 && k.H >= 80 && k.Tw >= 3).OrderBy(k => k.G).ToList();
            Ara("Dikme", new[] { "Dikme", "KaynakT" }, dik, x => x.Dikme, (x, v) => x.Dikme = v);
            g.AnkrajOto = true;
            var son = Dene(g); if (son != null && !son.HepsiYeterli) dg.Add("Yetersiz kalan: " + string.Join(", ", son.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)));
            return g;
        }
    }
}
