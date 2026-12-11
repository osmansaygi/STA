using System.Globalization;
using CelikCati;

namespace CelikPlatform
{
    public enum KesitTuru { Kutu, UPN }

    /// <summary>Çubuk kesiti (mm, mm², mm⁴…). X: güçlü eksen (düşey yük eğilmesi), Y: zayıf eksen.</summary>
    public sealed class Kesit
    {
        public string Ad; public KesitTuru Tur;
        public double H, B, Tw, Tf;
        public double A, Ix, Iy, J, Sx, Sy, Zx, Zy, Rx, Ry, G, Cw;
        /// <summary>
        /// Limonun iç yüzüne bağlanan basamak yükünün kayma merkezine uzaklığı (mm). Kutu: B/2. UPN (gövde içte, başlıklar dışa):
        /// kayma merkezi gövde eksenin dışında e0 = 3b'²tf / (6b'tf + h0·tw) kadar; yük gövdenin iç yüzünde (tw/2).
        /// </summary>
        public double DisMerkezlik => Tur == KesitTuru.Kutu ? B / 2 : 3 * Math.Pow(B - Tw / 2, 2) * Tf / (6 * (B - Tw / 2) * Tf + (H - Tf) * Tw) + Tw / 2;
        public Profil Kutu;
        public override string ToString() => Ad;
        public string Gorunen => Tur == KesitTuru.UPN ? $"UPN {H:0}" : Kutu.Gorunen;
        /// <summary>Birim boy dış yüzeyi (m²/m), boya metrajı için.</summary>
        public double Cevre => Tur == KesitTuru.Kutu ? Kutu.DisCevre : (2 * H + 4 * B - 2 * Tw) / 1000;

        // UPN (TS EN 10279 / DIN 1026-1): h, b, tw, tf, A cm², G kg/m, Ix cm⁴, Wx cm³, Iy cm⁴, Wy cm³, Wpl,x cm³, It cm⁴
        private static readonly double[][] Upn =
        {
            new[] { 80, 45, 6, 8, 11.0, 8.64, 106, 26.5, 19.4, 6.36, 31.8, 2.16 },
            new[] { 100, 50, 6, 8.5, 13.5, 10.6, 206, 41.2, 29.3, 8.49, 49.0, 2.81 },
            new[] { 120, 55, 7, 9, 17.0, 13.4, 364, 60.7, 43.2, 11.1, 72.6, 4.15 },
            new[] { 140, 60, 7, 10, 20.4, 16.0, 605, 86.4, 62.7, 14.8, 103, 5.68 },
            new[] { 160, 65, 7.5, 10.5, 24.0, 18.8, 925, 116, 85.3, 18.3, 138, 7.39 },
            new[] { 180, 70, 8, 11, 28.0, 22.0, 1350, 150, 114, 22.4, 179, 9.55 },
            new[] { 200, 75, 8.5, 11.5, 32.2, 25.3, 1910, 191, 148, 27.0, 228, 11.9 },
            new[] { 220, 80, 9, 12.5, 37.4, 29.4, 2690, 245, 197, 33.6, 292, 16.0 },
            new[] { 240, 85, 9.5, 13, 42.3, 33.2, 3600, 300, 248, 39.6, 358, 19.7 },
            new[] { 260, 90, 10, 14, 48.3, 37.9, 4820, 371, 317, 47.7, 442, 25.5 },
            new[] { 280, 95, 10, 15, 53.3, 41.8, 6280, 448, 399, 57.2, 532, 31.0 },
            new[] { 300, 100, 10, 16, 58.8, 46.2, 8030, 535, 495, 67.8, 632, 37.4 },
        };

        private static Kesit UpnOlustur(double[] u)
        {
            var k = new Kesit
            {
                Ad = "UPN" + u[0].ToString("0", CultureInfo.InvariantCulture), Tur = KesitTuru.UPN, H = u[0], B = u[1], Tw = u[2], Tf = u[3],
                A = u[4] * 100, G = u[5], Ix = u[6] * 1e4, Sx = u[7] * 1e3, Iy = u[8] * 1e4, Sy = u[9] * 1e3, Zx = u[10] * 1e3, J = u[11] * 1e4,
            };
            k.Rx = Math.Sqrt(k.Ix / k.A); k.Ry = Math.Sqrt(k.Iy / k.A);
            // zayıf eksen plastik mukavemet momenti (düz başlıklı idealleştirme)
            double h = k.H, b = k.B, tw = k.Tw, tf = k.Tf, a = h * tw + 2 * tf * (b - tw);
            double xp = h * tw >= a / 2 ? a / (2 * h) : tw + (a / 2 - h * tw) / (2 * tf);
            k.Zy = xp <= tw
                ? h * xp * xp / 2 + h * (tw - xp) * (tw - xp) / 2 + 2 * tf * (b - tw) * ((b + tw) / 2 - xp)
                : h * tw * (xp - tw / 2) + 2 * tf * ((xp - tw) * (xp - tw) / 2 + (b - xp) * (b - xp) / 2);
            // çarpılma sabiti (U kesit): b' = b − tw/2, h0 = h − tf
            double bb = b - tw / 2, h0 = h - tf;
            k.Cw = tf * Math.Pow(bb, 3) * h0 * h0 / 12 * (3 * bb * tf + 2 * h0 * tw) / (6 * bb * tf + h0 * tw);
            return k;
        }

        private static Kesit KutuOlustur(Profil p)
        {
            double am = (p.B - p.T) * (p.H - p.T), cev = 2 * ((p.B - p.T) + (p.H - p.T));
            return new Kesit
            {
                Ad = p.Ad, Tur = KesitTuru.Kutu, H = p.H, B = p.B, Tw = p.T, Tf = p.T, Kutu = p,
                A = p.A, Ix = p.Ix, Iy = p.Iy, Sx = p.Sx, Sy = p.Sy, Zx = p.Zx, Zy = p.Zy, Rx = p.Rx, Ry = p.Ry, G = p.G,
                J = 4 * am * am * p.T / cev,
            };
        }

        private static List<Kesit> _liste;
        public static IReadOnlyList<Kesit> Liste => _liste ??= Profiller.Liste.Where(p => p.H >= 40 && p.T >= 2).Select(KutuOlustur).Concat(Upn.Select(UpnOlustur)).ToList();
        public static IEnumerable<Kesit> Kutular => Liste.Where(k => k.Tur == KesitTuru.Kutu);
        public static IEnumerable<Kesit> Upnler => Liste.Where(k => k.Tur == KesitTuru.UPN);

        public static Kesit Bul(string ad)
        {
            string s = (ad ?? "").Trim().ToUpperInvariant().Replace(" ", "");
            if (s.StartsWith("UNP")) s = "UPN" + s[3..];
            if (s.StartsWith("NPU")) s = "UPN" + s[3..];
            var k = Liste.FirstOrDefault(x => x.Ad.ToUpperInvariant() == s);
            if (k != null) return k;
            if (s.StartsWith("UPN")) return null;
            var p = Profiller.Bul(ad);
            return p == null ? null : KutuOlustur(p);
        }
    }

    /// <summary>Tek bir sınır durumu kontrolü: istem / kapasite.</summary>
    public sealed record Kontrol(string Ad, double Istem, double Kapasite, string Birim, string Kombinasyon, string Not = null)
    {
        public double Oran => Kapasite > 0 ? Istem / Kapasite : (Istem > 0 ? double.PositiveInfinity : 0);
        public bool Yeterli => Oran <= 1.0 + 1e-9;
    }

    /// <summary>Bir elemanın (kiriş hattı, kolon, bağlantı) tüm kontrolleri ve rapora yazılacak ara değerleri.</summary>
    public sealed class ElemanSonuc
    {
        public string Ad = "", Kesit = "";
        /// <summary>Formda seçim için eleman anahtarı (K1, S1, M1 …); mesnet grubunda ilk düğüm.</summary>
        public string Anahtar;
        public List<Kontrol> Kontroller { get; } = new();
        public Dictionary<string, double> D { get; } = new();
        public List<string> Notlar { get; } = new();
        public Kontrol Belirleyici => Kontroller.OrderByDescending(k => k.Oran).FirstOrDefault();
        public double Oran => Kontroller.Count == 0 ? 0 : Kontroller.Max(k => k.Oran);
        public bool Yeterli => Kontroller.All(k => k.Yeterli);
    }

    /// <summary>Kesit karakteristik dayanımları — ÇYTHYE 2016 (AISC 360-10 ile aynı esaslar). Birimler N, mm.</summary>
    public sealed class KesitDayanim
    {
        public readonly Kesit K; public readonly Celik C;
        public double Mpx, Mnx, Mny, Vnx, Vny, Tn;
        public string Sinif = "kompakt";
        public const double PhiB = 0.90, PhiV = 0.90, PhiC = 0.90, PhiT = 0.90;
        private const double E = Celik.E;

        public KesitDayanim(Kesit k, Celik c)
        {
            K = k; C = c;
            double fy = c.Fy, kk = Math.Sqrt(E / fy);
            if (k.Tur == KesitTuru.Kutu)
            {
                var p = k.Kutu;
                (Mpx, Mnx, Sinif) = KutuMoment(p.DuzB / p.T, p.DuzH / p.T, p.Zx, p.Sx, p.H);
                var (_, mny, s2) = KutuMoment(p.DuzH / p.T, p.DuzB / p.T, p.Zy, p.Sy, p.B);
                Mny = mny; if (Sinif == "kompakt") Sinif = s2;
                Vnx = KutuKesme(p.DuzH); Vny = KutuKesme(p.DuzB);
                // burulma (ÇYTHYE 11.3 / AISC H3.1): Tn = Fcr·C
                double ht = Math.Max(p.DuzH, p.DuzB) / p.T;
                double fcr = ht <= 2.45 * kk ? 0.6 * fy : ht <= 3.07 * kk ? 0.6 * fy * 2.45 * kk / ht : 0.458 * Math.PI * Math.PI * E / (ht * ht);
                Tn = fcr * (2 * (p.B - p.T) * (p.H - p.T) * p.T - 4.5 * (4 - Math.PI) * Math.Pow(p.T, 3));
            }
            else
            {
                // UPN: başlık b/tf ≤ 0,38√(E/Fy), gövde h/tw ≤ 3,76√(E/Fy) (haddelenmiş U profillerin tamamı kompakt)
                double lf = k.B / k.Tf, lw = (k.H - 2 * k.Tf) / k.Tw;
                if (lf > 0.38 * kk || lw > 3.76 * kk) Sinif = "kompakt olmayan";
                Mpx = fy * k.Zx; Mnx = Mpx;
                Mny = Math.Min(fy * k.Zy, 1.6 * fy * k.Sy);                    // ÇYTHYE 9.6 / AISC F6
                Vnx = 0.6 * fy * k.H * k.Tw;                                   // G2: Cv = 1 (h/tw ≤ 2,24√(E/Fy))
                Vny = 0.6 * fy * 2 * k.B * k.Tf;
                Tn = 0.6 * fy * k.J / Math.Max(k.Tw, k.Tf);                    // açık kesit: yalnız St. Venant burulması (yaklaşık)
            }
        }

        private (double Mp, double Mn, string Sinif) KutuMoment(double bt, double ht, double z, double s, double hGov)
        {
            double fy = C.Fy, mp = fy * z, mn = mp, kfy = Math.Sqrt(fy / E), k = Math.Sqrt(E / fy);
            double lpf = 1.12 * k, lrf = 1.40 * k, lpw = 2.42 * k, lrw = 5.70 * k;
            string sinif = "kompakt";
            if (bt > lpf && bt <= lrf) { mn = Math.Min(mn, mp - (mp - fy * s) * (3.57 * bt * kfy - 4.0)); sinif = "kompakt olmayan başlık"; }
            else if (bt > lrf)
            {
                double t = K.Tw, b = bt * t;
                double be = Math.Min(b, 1.92 * t * k * (1 - 0.38 / bt * k));
                double kayip = (b - be) * t, yb = hGov / 2 - t / 2, a = K.A - kayip, ybar = kayip * yb / a;
                double i = s * hGov / 2 - kayip * yb * yb - a * ybar * ybar;
                mn = Math.Min(mn, fy * i / (hGov / 2 + ybar)); sinif = "narin başlık";
            }
            if (ht > lpw && ht <= lrw) { mn = Math.Min(mn, mp - (mp - fy * s) * (0.305 * ht * kfy - 0.738)); if (sinif == "kompakt") sinif = "kompakt olmayan gövde"; }
            else if (ht > lrw) { mn = Math.Min(mn, fy * s * 0.5); sinif = "narin gövde (kullanılmamalı)"; }
            return (mp, Math.Min(mn, mp), sinif);
        }

        private double KutuKesme(double h)
        {
            double t = K.Tw, ht = h / t, fy = C.Fy, kv = 5, r = Math.Sqrt(kv * E / fy);
            double cv = ht <= 1.10 * r ? 1.0 : ht <= 1.37 * r ? 1.10 * r / ht : 1.51 * kv * E / (ht * ht * fy);
            return 0.6 * fy * 2 * h * t * cv;
        }

        /// <summary>Güçlü eksen eğilme dayanımı; UPN'de yanal burulmalı burkulma (ÇYTHYE 9.2 / AISC F2), Lb mm.</summary>
        public (double Mn, double Lp, double Lr) Egilme(double lb)
        {
            if (K.Tur == KesitTuru.Kutu) return (Mnx, 0, 0);
            double fy = C.Fy, ho = K.H - K.Tf;
            double rts = Math.Sqrt(Math.Sqrt(K.Iy * K.Cw) / K.Sx);
            double c = ho / 2 * Math.Sqrt(K.Iy / K.Cw);
            double lp = 1.76 * K.Ry * Math.Sqrt(E / fy);
            double jc = K.J * c / (K.Sx * ho);
            double lr = 1.95 * rts * E / (0.7 * fy) * Math.Sqrt(jc + Math.Sqrt(jc * jc + 6.76 * Math.Pow(0.7 * fy / E, 2)));
            double mn;
            if (lb <= lp) mn = Mpx;
            else if (lb <= lr) mn = Math.Min(Mpx, Mpx - (Mpx - 0.7 * fy * K.Sx) * (lb - lp) / (lr - lp));
            else
            {
                double lr2 = lb / rts;
                double fcr = Math.PI * Math.PI * E / (lr2 * lr2) * Math.Sqrt(1 + 0.078 * jc * lr2 * lr2);
                mn = Math.Min(Mpx, fcr * K.Sx);
            }
            return (mn, lp, lr);
        }

        /// <summary>Eksenel basınç (ÇYTHYE 8.2 / AISC E3; kutuda narin duvar için E7). KL mm, N.</summary>
        public (double Pn, double Fcr, double KLr) Basinc(double klx, double kly)
        {
            double fy = C.Fy;
            double klr = Math.Max(klx / K.Rx, kly / K.Ry);
            if (klr < 1e-6) return (fy * K.A, fy, 0);
            double fe = Math.PI * Math.PI * E / (klr * klr), q = 1;
            if (K.Tur == KesitTuru.Kutu)
            {
                var p = K.Kutu; double lr = 1.40 * Math.Sqrt(E / fy);
                double Ae(double b) { double bt = b / p.T; if (bt <= lr) return b * p.T; return Math.Min(b, 1.92 * p.T * Math.Sqrt(E / fy) * (1 - 0.38 / bt * Math.Sqrt(E / fy))) * p.T; }
                double kayip = 2 * (p.DuzB * p.T - Ae(p.DuzB)) + 2 * (p.DuzH * p.T - Ae(p.DuzH));
                q = (p.A - kayip) / p.A;
            }
            double fcr = q * fy / fe <= 2.25 ? q * Math.Pow(0.658, q * fy / fe) * fy : 0.877 * fe;
            return (fcr * K.A, fcr, klr);
        }

        public double Cekme => C.Fy * K.A;
    }
}
