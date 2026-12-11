using System.Globalization;
using CelikCati;

namespace CelikMarkiz
{
    /// <summary>Dairesel boru (TS EN 10219 CHS). mm.</summary>
    public sealed class Boru
    {
        public double D, T, A, I, S, Z, R, J, G;
        public string Ad => $"Ø{D.ToString("0.#", CultureInfo.InvariantCulture)}x{T.ToString("0.#", CultureInfo.InvariantCulture)}";
        public double Cevre => Math.PI * D / 1000;
        public static Boru Olustur(double d, double t)
        {
            double di = d - 2 * t;
            var b = new Boru { D = d, T = t, A = Math.PI * (d * d - di * di) / 4, I = Math.PI * (Math.Pow(d, 4) - Math.Pow(di, 4)) / 64 };
            b.S = 2 * b.I / d; b.Z = (Math.Pow(d, 3) - Math.Pow(di, 3)) / 6; b.R = Math.Sqrt(b.I / b.A); b.J = 2 * b.I; b.G = b.A * 7850e-6;
            return b;
        }
        public static readonly (double D, double[] T)[] Boyutlar =
        {
            (33.7, new[] { 2.6, 3.2 }), (42.4, new[] { 2.6, 3.2, 4.0 }), (48.3, new[] { 2.6, 3.2, 4.0 }), (60.3, new[] { 3.2, 4.0, 5.0 }),
            (76.1, new[] { 3.2, 4.0, 5.0 }), (88.9, new[] { 3.2, 4.0, 5.0, 6.3 }), (101.6, new[] { 4.0, 5.0, 6.3 }), (114.3, new[] { 4.0, 5.0, 6.3 }),
            (139.7, new[] { 4.0, 5.0, 6.3, 8.0 }), (168.3, new[] { 5.0, 6.3, 8.0 }),
        };
        public static IEnumerable<Boru> Liste => Boyutlar.SelectMany(b => b.T.Select(t => Olustur(b.D, t))).OrderBy(b => b.A);
        public static Boru Bul(string ad)
        {
            var s = (ad ?? "").Trim().ToUpperInvariant().TrimStart('Ø', 'O', 'D', 'C', 'H', 'S', ' ').Replace(',', '.');
            var p = s.Split('X', '*').Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN).ToArray();
            return p.Length == 2 && p.All(v => v > 0) ? Olustur(p[0], p[1]) : null;
        }
        /// <summary>Basınç (ÇYTHYE 8.2 / AISC E3, E7: D/t > 0,11E/Fy narin). KL mm → (Pn N, λ).</summary>
        public (double Pn, double KLr) Basinc(double kl, double fy)
        {
            double e = Celik.E, klr = kl / R, fe = Math.PI * Math.PI * e / Math.Max(klr * klr, 1e-9), q = 1;
            double dt = D / T;
            if (dt > 0.11 * e / fy) q = Math.Min(1, 0.038 * e / (fy * dt) + 2.0 / 3);
            double fcr = q * fy / fe <= 2.25 ? q * Math.Pow(0.658, q * fy / fe) * fy : 0.877 * fe;
            return (fcr * A, klr);
        }
    }

    /// <summary>Kaynaklı simetrik I kesit (konsol): h yükseklik, b başlık, tf, tw (mm). Güçlü eksen yatay.</summary>
    public sealed class IKesit
    {
        public double H, B, Tf, Tw, A, Ix, Iy, Sx, Sy, Zx, Zy, J, Cw, Rx, Ry, G;
        public static IKesit Olustur(double h, double b, double tf, double tw)
        {
            double hw = h - 2 * tf;
            var k = new IKesit { H = h, B = b, Tf = tf, Tw = tw };
            k.A = 2 * b * tf + hw * tw;
            k.Ix = (b * h * h * h - (b - tw) * hw * hw * hw) / 12;
            k.Iy = 2 * tf * b * b * b / 12 + hw * tw * tw * tw / 12;
            k.Sx = 2 * k.Ix / h; k.Sy = 2 * k.Iy / b;
            k.Zx = b * tf * (h - tf) + tw * hw * hw / 4; k.Zy = tf * b * b / 2 + hw * tw * tw / 4;
            k.J = (2 * b * tf * tf * tf + (h - tf) * tw * tw * tw) / 3;
            k.Cw = k.Iy * (h - tf) * (h - tf) / 4;
            k.Rx = Math.Sqrt(k.Ix / k.A); k.Ry = Math.Sqrt(k.Iy / k.A); k.G = k.A * 7850e-6;
            return k;
        }

        /// <summary>Güçlü eksen eğilme dayanımı (ÇYTHYE 9.2–9.3 / AISC F2, F3): akma, yanal burulmalı burkulma (Lb mm, Cb), başlık yerel burkulması. N·mm.</summary>
        public (double Mn, string Sinif, double Lp, double Lr) Egilme(double fy, double lb, double cb = 1)
        {
            double e = Celik.E, mp = fy * Zx, hw = H - 2 * Tf, ho = H - Tf;
            double lf = B / (2 * Tf), lpf = 0.38 * Math.Sqrt(e / fy), kc = Math.Clamp(4 / Math.Sqrt(hw / Tw), 0.35, 0.76), lrf = 0.95 * Math.Sqrt(kc * e / (0.7 * fy));
            double lw = hw / Tw, lpw = 3.76 * Math.Sqrt(e / fy);
            string sinif = lf <= lpf ? "kompakt" : lf <= lrf ? "kompakt olmayan başlık" : "narin başlık";
            if (lw > lpw) sinif += ", kompakt olmayan gövde";
            double rts = Math.Sqrt(Math.Sqrt(Iy * Cw) / Sx), c = 1;
            double lp = 1.76 * Ry * Math.Sqrt(e / fy), jc = J * c / (Sx * ho);
            double lr = 1.95 * rts * e / (0.7 * fy) * Math.Sqrt(jc + Math.Sqrt(jc * jc + 6.76 * Math.Pow(0.7 * fy / e, 2)));
            double mltb;
            if (lb <= lp) mltb = mp;
            else if (lb <= lr) mltb = Math.Min(mp, cb * (mp - (mp - 0.7 * fy * Sx) * (lb - lp) / (lr - lp)));
            else { double r2 = lb / rts; mltb = Math.Min(mp, cb * Math.PI * Math.PI * e / (r2 * r2) * Math.Sqrt(1 + 0.078 * jc * r2 * r2) * Sx); }
            double mflb = mp;
            if (lf > lpf && lf <= lrf) mflb = mp - (mp - 0.7 * fy * Sx) * (lf - lpf) / (lrf - lpf);
            else if (lf > lrf) mflb = 0.9 * e * kc * Sx / (lf * lf);
            if (lw > lpw) mflb = Math.Min(mflb, fy * Sx);   // gövde kompakt değilse elastik moment ile sınırlanır (tutucu)
            return (Math.Min(mltb, mflb), sinif, lp, lr);
        }

        /// <summary>Gövde kesme dayanımı (AISC G2.1), net gövde yüksekliği hNet (delikli kesitte h − d). N.</summary>
        public double Kesme(double fy, double hNet)
        {
            double e = Celik.E, hw = H - 2 * Tf, ht = hw / Tw, kv = 5.0;   // ÇYTHYE / AISC 360-10 G2.1(b): kaynaklı gövdede kv = 5, Cv = 1 için h/tw ≤ 1,10√(kv·E/Fy)
            double cv = ht <= 1.10 * Math.Sqrt(kv * e / fy) ? 1 : ht <= 1.37 * Math.Sqrt(kv * e / fy) ? 1.10 * Math.Sqrt(kv * e / fy) / ht : 1.51 * kv * e / (ht * ht * fy);
            return 0.6 * fy * hNet * Tw * cv;
        }

        public (double Pn, double KLr) Basinc(double klx, double kly, double fy)
        {
            double e = Celik.E, klr = Math.Max(klx / Rx, kly / Ry), fe = Math.PI * Math.PI * e / Math.Max(klr * klr, 1e-9);
            double fcr = fy / fe <= 2.25 ? Math.Pow(0.658, fy / fe) * fy : 0.877 * fe;
            return (fcr * A, klr);
        }
    }
}

namespace CelikMarkiz
{
    /// <summary>Ortak sabitler ve yük tabloları (çelik çatı / GES programlarıyla aynı değerler).</summary>
    public static class Hesaplar
    {
        public static readonly System.Globalization.CultureInfo Tr = new("tr-TR");
        public const double Gr = 9.80665e-3; // kg → kN

        /// <summary>TS EN 1991-1-4 Tablo 7.6 tek eğimli sundurma net basınç katsayıları (φ = 0). Satır eğim 0…30°; sütun cf max/min, A, B, C.</summary>
        private static readonly double[,] Cp =
        {
            { 0.2, -0.5, 0.5, -0.6, 1.8, -1.3, 1.1, -1.4 },
            { 0.4, -0.7, 0.8, -1.1, 2.1, -1.7, 1.3, -1.8 },
            { 0.5, -0.9, 1.2, -1.5, 2.4, -2.0, 1.6, -2.1 },
            { 0.7, -1.1, 1.4, -1.8, 2.7, -2.4, 1.8, -2.5 },
            { 0.8, -1.3, 1.7, -2.2, 2.9, -2.8, 2.1, -2.9 },
            { 1.0, -1.6, 2.0, -2.6, 3.1, -3.2, 2.3, -3.2 },
            { 1.2, -1.8, 2.2, -3.0, 3.2, -3.8, 2.4, -3.6 },
        };
        public static (double Max, double Min) CpNet(double alfaDerece, int sutun)
        {
            double a = Math.Clamp(alfaDerece, 0, 30) / 5; int i = Math.Min((int)Math.Floor(a), 5); double t = a - i;
            double L(int c) => Cp[i, c] + (Cp[i + 1, c] - Cp[i, c]) * t;
            return (L(2 * sutun), L(2 * sutun + 1));
        }
        public static double BetonFck(string sinif) => double.TryParse((sinif ?? "C25").TrimStart('C', 'c').Split('/')[0], out var v) ? v : 25;
        public static double BulonFub(string sinif) => sinif switch { "4.6" => 400, "5.6" => 500, "10.9" => 1000, _ => 800 };
    }

    /// <summary>TS 498:2021 Çizelge 3 — karakteristik kar yükü Sk (kN/m²) (GES raporu ile aynı tablo).</summary>
    public static class KarTablosu
    {
        public static readonly int[] Kotlar = { 200, 300, 400, 500, 600, 700, 800, 900, 1000 };
        public static readonly string[] KotEtiket = { "0-200", "300", "400", "500", "600", "700", "800", "900", "1000" };
        public static readonly double[,] Sk =
        {
            { 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.80, 0.85 },
            { 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.85, 0.90 },
            { 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.80, 0.90, 0.95 },
            { 0.75, 0.75, 0.75, 0.80, 0.80, 0.80, 0.85, 0.95, 1.00 },
            { 0.75, 0.75, 0.80, 0.85, 0.85, 0.85, 0.90, 1.00, 1.10 },
            { 0.75, 0.80, 0.85, 0.90, 0.90, 0.90, 0.95, 1.10, 1.20 },
            { 0.80, 0.90, 0.95, 0.95, 0.95, 0.95, 1.10, 1.20, 1.30 },
            { 0.80, 0.95, 1.05, 1.10, 1.10, 1.10, 1.25, 1.30, 1.40 },
            { 0.80, 1.05, 1.10, 1.20, 1.30, 1.35, 1.40, 1.50, 1.60 },
        };
        public static int Satir(double rakim) { for (int i = 0; i < Kotlar.Length; i++) if (rakim <= Kotlar[i] + 1e-9) return i; return Kotlar.Length - 1; }
        public static double Artis(double rakim) => rakim <= 1000 ? 1.0 : rakim <= 1500 ? 1.10 : 1.15;
    }

    /// <summary>TS 498 Çizelge 4 — yüksekliğe bağlı rüzgâr hızı ve emme basıncı.</summary>
    public static class RuzgarTablosu
    {
        public static readonly (string Aralik, double Hiz, double Q)[] Satirlar = { ("0 - 8", 28, 0.5), ("9 - 20", 36, 0.8), ("21 - 100", 42, 1.1), ("> 100", 46, 1.3) };
        public static int Satir(double h) => h <= 8 ? 0 : h <= 20 ? 1 : h <= 100 ? 2 : 3;
    }
}

namespace CelikMarkiz
{
    public enum KirisTipi { Orme, Kutu2U, HEA, HEB }

    /// <summary>
    /// Dolu gövdeli kiriş kesiti (mm): 2U kutu (iki UPN başlık uçlarından birbirine kaynaklı, kapalı kesit) ya da HEA / HEB (gövde düşey).
    /// x: güçlü eksen (düşey yük eğilmesi), y: zayıf eksen (cepheye dik yatay yük eğilmesi).
    /// </summary>
    public sealed class KirisProfil
    {
        public KirisTipi Tip; public string Ad;
        public double H, B, Tw, Tf, R, A, Ix, Iy, Zx, Zy, Sx, Sy, J, Cw, G, A0;
        public double Bu, E0;                  // 2U: tek UPN başlık genişliği ve ağırlık merkezi (sırttan)
        public bool Kapali => Tip == KirisTipi.Kutu2U;
        /// <summary>Boya yüzeyi (m²/m), dış.</summary>
        public double Cevre => Kapakli ? 2 * (H + B) / 1000 : Yatay ? Asil.Cevre : Kapali ? 2 * (H + B) / 1000 : (2 * H + 4 * B - 2 * Tw) / 1000;
        public override string ToString() => Ad;

        // UPN: h, b, tw, tf, A cm², Ix cm⁴, Iy cm⁴, Wpl,x cm³, e cm (DIN 1026-1 / TS EN 10279)
        private static readonly double[][] Upn =
        {
            new[] { 140, 60, 7, 10, 20.4, 605, 62.7, 103, 1.75 }, new[] { 160, 65, 7.5, 10.5, 24.0, 925, 85.3, 138, 1.84 },
            new[] { 180, 70, 8, 11, 28.0, 1350, 114, 179, 1.92 }, new[] { 200, 75, 8.5, 11.5, 32.2, 1910, 148, 228, 2.01 },
            new[] { 220, 80, 9, 12.5, 37.4, 2690, 197, 292, 2.14 }, new[] { 240, 85, 9.5, 13, 42.3, 3600, 248, 358, 2.23 },
            new[] { 260, 90, 10, 14, 48.3, 4820, 317, 442, 2.36 }, new[] { 280, 95, 10, 15, 53.3, 6280, 399, 532, 2.53 },
            new[] { 300, 100, 10, 16, 58.8, 8030, 495, 632, 2.70 },
        };
        // HE: anma, h, b, tw, tf, r, A cm², Ix cm⁴, Wpl,x cm³, Iy cm⁴, Wpl,y cm³, It cm⁴, Iw ×10³ cm⁶ (TS EN 10365)
        private static readonly double[][] Hea =
        {
            new double[] { 140, 133, 140, 5.5, 8.5, 12, 31.4, 1033, 173.5, 389, 84.8, 8.13, 15.06 }, new double[] { 160, 152, 160, 6, 9, 15, 38.8, 1673, 245.1, 616, 117.6, 12.19, 31.41 },
            new double[] { 180, 171, 180, 6, 9.5, 15, 45.3, 2510, 324.9, 925, 156.5, 14.80, 60.21 }, new double[] { 200, 190, 200, 6.5, 10, 18, 53.8, 3692, 429.5, 1336, 203.8, 20.98, 108.0 },
            new double[] { 220, 210, 220, 7, 11, 18, 64.3, 5410, 568.5, 1955, 270.6, 28.46, 193.3 }, new double[] { 240, 230, 240, 7.5, 12, 21, 76.8, 7763, 744.6, 2769, 351.7, 41.55, 328.5 },
            new double[] { 260, 250, 260, 7.5, 12.5, 24, 86.8, 10450, 919.8, 3668, 430.2, 52.37, 516.4 }, new double[] { 280, 270, 280, 8, 13, 24, 97.3, 13670, 1112, 4763, 518.1, 62.10, 785.4 },
            new double[] { 300, 290, 300, 8.5, 14, 27, 112.5, 18260, 1383, 6310, 641.2, 85.17, 1200 }, new double[] { 320, 310, 300, 9, 15.5, 27, 124.4, 22930, 1628, 6985, 709.7, 108.0, 1512 },
            new double[] { 340, 330, 300, 9.5, 16.5, 27, 133.5, 27690, 1850, 7436, 755.9, 127.2, 1824 }, new double[] { 360, 350, 300, 10, 17.5, 27, 142.8, 33090, 2088, 7887, 802.3, 148.8, 2177 },
            new double[] { 400, 390, 300, 11, 19, 27, 159.0, 45070, 2562, 8564, 872.9, 189.0, 2942 }, new double[] { 450, 440, 300, 11.5, 21, 27, 178.0, 63720, 3216, 9465, 965.5, 243.8, 4148 },
            new double[] { 500, 490, 300, 12, 23, 27, 197.5, 86970, 3949, 10370, 1059, 309.3, 5643 },
        };
        private static readonly double[][] Heb =
        {
            new double[] { 140, 140, 140, 7, 12, 12, 43.0, 1509, 245.4, 550, 119.8, 20.06, 22.48 }, new double[] { 160, 160, 160, 8, 13, 15, 54.3, 2492, 354.0, 889, 170.0, 31.24, 47.94 },
            new double[] { 180, 180, 180, 8.5, 14, 15, 65.3, 3831, 481.4, 1363, 231.0, 42.16, 93.75 }, new double[] { 200, 200, 200, 9, 15, 18, 78.1, 5696, 642.5, 2003, 305.8, 59.28, 171.1 },
            new double[] { 220, 220, 220, 9.5, 16, 18, 91.0, 8091, 827.0, 2843, 393.9, 76.57, 295.4 }, new double[] { 240, 240, 240, 10, 17, 21, 106.0, 11260, 1053, 3923, 498.4, 102.7, 486.9 },
            new double[] { 260, 260, 260, 10, 17.5, 24, 118.4, 14920, 1283, 5135, 602.2, 123.8, 753.7 }, new double[] { 280, 280, 280, 10.5, 18, 24, 131.4, 19270, 1534, 6595, 717.6, 143.7, 1130 },
            new double[] { 300, 300, 300, 11, 19, 27, 149.1, 25170, 1869, 8563, 870.1, 185.0, 1688 }, new double[] { 320, 320, 300, 11.5, 20.5, 27, 161.3, 30820, 2149, 9239, 939.1, 225.1, 2069 },
            new double[] { 340, 340, 300, 12, 21.5, 27, 170.9, 36660, 2408, 9690, 985.7, 257.2, 2454 }, new double[] { 360, 360, 300, 12.5, 22.5, 27, 180.6, 43190, 2683, 10140, 1032, 292.5, 2883 },
            new double[] { 400, 400, 300, 13.5, 24, 27, 197.8, 57680, 3232, 10820, 1104, 355.7, 3817 }, new double[] { 450, 450, 300, 14, 26, 27, 218.0, 79890, 3982, 11720, 1198, 440.5, 5258 },
            new double[] { 500, 500, 300, 14.5, 28, 27, 238.6, 107200, 4815, 12620, 1292, 538.4, 7018 },
        };

        private static KirisProfil Ust(double[] u)
        {
            double h = u[0], b = u[1], tw = u[2], tf = u[3], a = u[4] * 100, e = u[8] * 10;
            var k = new KirisProfil { Tip = KirisTipi.Kutu2U, Ad = $"2UPN{h:0}", H = h, B = 2 * b, Tw = tw, Tf = tf, Bu = b, E0 = e, A = 2 * a };
            k.Ix = 2 * u[5] * 1e4; k.Zx = 2 * u[7] * 1e3;
            double d = b - e;                                    // UPN ağırlık merkezi – birleşim düzlemi
            k.Iy = 2 * (u[6] * 1e4 + a * d * d); k.Zy = 2 * a * d;
            k.Sx = k.Ix / (h / 2); k.Sy = k.Iy / b;
            k.A0 = (2 * b - tw) * (h - tf);
            k.J = 4 * k.A0 * k.A0 / (2 * (h - tf) / tw + 2 * (2 * b - tw) / tf); k.Cw = 0; k.G = k.A * 7850e-6;
            return k;
        }
        private static KirisProfil HeOlustur(double[] u, KirisTipi t)
        {
            var k = new KirisProfil { Tip = t, Ad = (t == KirisTipi.HEA ? "HEA" : "HEB") + u[0].ToString("0"), H = u[1], B = u[2], Tw = u[3], Tf = u[4], R = u[5], A = u[6] * 100 };
            k.Ix = u[7] * 1e4; k.Zx = u[8] * 1e3; k.Iy = u[9] * 1e4; k.Zy = u[10] * 1e3; k.J = u[11] * 1e4; k.Cw = u[12] * 1e9;
            k.Sx = k.Ix / (k.H / 2); k.Sy = k.Iy / (k.B / 2); k.G = k.A * 7850e-6;
            return k;
        }
        /// <summary>Gövde yatay yerleşim (ör. HEA500 → 300 yüksek × 490 geniş): düşey yük zayıf eksende, yatay yük güçlü eksende.</summary>
        public bool Yatay; public KirisProfil Asil;
        public KirisProfil Dondur() => new()
        {
            Tip = Tip, Ad = Ad, H = B, B = H, Tw = Tw, Tf = Tf, R = R, A = A, Ix = Iy, Iy = Ix, Zx = Zy, Zy = Zx, Sx = Iy / (B / 2), Sy = Ix / (H / 2), J = J, Cw = Cw, G = G, Yatay = true, Asil = this,
        };
        /// <summary>Gövde yatay HE'nin üst ve alt açık yüzleri, başlıklar arasına (uçlarla aynı hizada) kaynaklı iki kapak levhasıyla kapatılır: iki gözlü kapalı kesit.</summary>
        public double KapakT; public bool Kapakli => KapakT > 0;
        public bool KapaliKesit => Kapali || Kapakli;
        public double KapakB => B - 2 * Tf;
        /// <summary>Kapak levhası narin olmamalı (AISC Tablo B4.1b, durum 17: b/t ≤ 1,40·√(E/Fy)).</summary>
        public static bool KapakUygun(double bp, double tp, double fy) => tp > 0 && bp / tp <= 1.40 * Math.Sqrt(Celik.E / fy);
        public KirisProfil Kapat(double tp)
        {
            if (!Yatay || tp <= 0) return this;
            var k = (KirisProfil)MemberwiseClone(); double bp = B - 2 * Tf, zc = H / 2 - tp / 2;
            k.KapakT = tp; k.A = A + 2 * bp * tp;
            k.Ix = Ix + 2 * (bp * tp * tp * tp / 12 + bp * tp * zc * zc); k.Iy = Iy + 2 * tp * bp * bp * bp / 12;
            k.Zx = Zx + 2 * bp * tp * zc; k.Zy = Zy + tp * bp * bp / 2; k.Sx = k.Ix / (H / 2); k.Sy = k.Iy / (B / 2);
            k.A0 = (B - Tf) * (H - tp); k.J = J + 4 * k.A0 * k.A0 / (2 * (H - tp) / Tf + 2 * (B - Tf) / tp); k.Cw = 0; k.G = k.A * 7850e-6;
            return k;
        }
        public string Gorunen => Ad + (Yatay ? " (gövde yatay)" : "") + (Kapakli ? $" + 2 kapak PL{KapakT:0}" : "");
        public static IEnumerable<KirisProfil> Liste(KirisTipi t) => t switch
        {
            KirisTipi.Kutu2U => Upn.Select(Ust), KirisTipi.HEA => Hea.Select(u => HeOlustur(u, KirisTipi.HEA)), KirisTipi.HEB => Heb.Select(u => HeOlustur(u, KirisTipi.HEB)), _ => Enumerable.Empty<KirisProfil>(),
        };
        public static KirisProfil Bul(string ad, KirisTipi t, bool yatay = false)
        {
            var s = (ad ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("UNP", "UPN").Replace("NPU", "UPN").Replace("2U", "2UPN").Replace("2UPNPN", "2UPN");
            var k0 = Liste(t).FirstOrDefault(k => k.Ad == s); return k0 != null && yatay && t != KirisTipi.Kutu2U ? k0.Dondur() : k0;
        }
        public static string Varsayilan(KirisTipi t) => t switch { KirisTipi.Kutu2U => "2UPN240", KirisTipi.HEA => "HEA240", _ => "HEB220" };

        /// <summary>I kesitte yanal burulmalı burkulma için eşdeğer kaynaklı I (haddelenmiş değerlerle).</summary>
        public IKesit I()
        {
            var k = IKesit.Olustur(H, B, Tf, Tw);
            k.A = A; k.Ix = Ix; k.Iy = Iy; k.Zx = Zx; k.Zy = Zy; k.Sx = Sx; k.Sy = Sy; k.J = J; k.Cw = Cw; k.Rx = Math.Sqrt(Ix / A); k.Ry = Math.Sqrt(Iy / A); k.G = G;
            return k;
        }

        /// <summary>Dayanımlar (N, N·mm): güçlü / zayıf eksen eğilme (Lb mm), düşey / yatay kesme, burulma, basınç (KL mm).</summary>
        public (double Mnx, double Mny, double Vnz, double Vny, double Tn, string Sinif) Dayanim(double fy, double lb)
        {
            double e = Celik.E;
            if (Kapakli)
            {
                double bp = KapakB, lam = bp / KapakT, lp = 1.12 * Math.Sqrt(e / fy), lr = 1.40 * Math.Sqrt(e / fy), mp = fy * Zx;
                double mnx = lam <= lp ? mp : Math.Min(mp, mp - (mp - fy * Sx) * (3.57 * lam * Math.Sqrt(fy / e) - 4.0));   // AISC F7.2 (kompakt olmayan kapak)
                string s = lam <= lp ? "kompakt (kapalı kesit)" : lam <= lr ? "kapak levhası kompakt olmayan (F7.2)" : "kapak levhası narin";
                return (mnx, fy * Zy, 0.6 * fy * 2 * H * Tf, 0.6 * fy * (B * Tw + 2 * bp * KapakT), 0.6 * fy * 2 * A0 * Math.Min(Tf, KapakT), s);
            }
            if (Yatay) { var a0 = Asil.Dayanim(fy, lb); return (a0.Mny, a0.Mnx, a0.Vny, a0.Vnz, a0.Tn, a0.Sinif); }
            if (Kapali)
            {
                double bt = (B - 2 * Tw) / Tf, ht = (H - 2 * Tf) / Tw;
                string s = bt <= 1.12 * Math.Sqrt(e / fy) && ht <= 2.42 * Math.Sqrt(e / fy) ? "kompakt" : "kompakt olmayan";
                double mnx = fy * Zx, mny = fy * Zy;
                if (s != "kompakt") { mnx = fy * Sx; mny = fy * Sy; }
                return (mnx, mny, 0.6 * fy * 2 * H * Tw, 0.6 * fy * 2 * B * Tf, 0.6 * fy * 2 * A0 * Math.Min(Tw, Tf), s);
            }
            var (mn, sinif, _, _) = I().Egilme(fy, lb);
            double lf = B / (2 * Tf), mny2 = lf <= 0.38 * Math.Sqrt(e / fy) ? Math.Min(fy * Zy, 1.6 * fy * Sy) : 0.7 * fy * Sy;
            return (mn, mny2, 0.6 * fy * H * Tw, 0.6 * fy * 2 * B * Tf, 0.6 * fy * J / Math.Max(Tw, Tf), sinif);
        }
        public (double Pn, double KLr) Basinc(double klx, double kly, double fy)
        {
            double e = Celik.E, klr = Math.Max(klx / Math.Sqrt(Ix / A), kly / Math.Sqrt(Iy / A)), fe = Math.PI * Math.PI * e / Math.Max(klr * klr, 1e-9);
            double fcr = fy / fe <= 2.25 ? Math.Pow(0.658, fy / fe) * fy : 0.877 * fe;
            return (fcr * A, klr);
        }
    }
}
