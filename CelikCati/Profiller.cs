using System.Globalization;

namespace CelikCati
{
    /// <summary>Soğuk şekillendirilmiş kare / dikdörtgen kutu profil (TS EN 10219). Birimler mm.</summary>
    public sealed class Profil
    {
        public string Ad { get; init; }          // R80x3 (kare) / RH120x80x3 (dikdörtgen) — örnek paftadaki adlandırma
        public double H { get; init; }           // mm, güçlü eksene dik yükseklik (büyük kenar)
        public double B { get; init; }           // mm, genişlik
        public double T { get; init; }           // mm, et kalınlığı
        public bool Kare => Math.Abs(H - B) < 1e-9;

        // Kesit özellikleri (köşe yarıçaplı, sayısal integrasyon)
        public double A, Ix, Iy, Sx, Sy, Zx, Zy, Rx, Ry, G; // mm², mm⁴, mm³, mm³, mm, kg/m
        public double Ro, Ri;                                 // dış / iç köşe yarıçapı
        /// <summary>Boya için birim boy başına dış yüzey (m²/m): köşe yarıçaplı dış çevre.</summary>
        public double DisCevre => (2 * (H + B) - (8 - 2 * Math.PI) * Ro) / 1000;
        /// <summary>Birim boy başına iç yüzey (m²/m): köşe yarıçaplı iç çevre.</summary>
        public double IcCevre => Math.Max(0, 2 * (H - 2 * T + B - 2 * T) - (8 - 2 * Math.PI) * Ri) / 1000;

        public string Gorunen => Kare ? $"□ {N(H)}x{N(B)}x{N(T)}" : $"▭ {N(H)}x{N(B)}x{N(T)}";
        public override string ToString() => Ad;
        private static string N(double x) => x.ToString("0.##", CultureInfo.InvariantCulture);

        public static Profil Olustur(double h, double b, double t)
        {
            if (b > h) (h, b) = (b, h);
            string ad = Math.Abs(h - b) < 1e-9 ? $"R{N(h)}x{N(t)}" : $"RH{N(h)}x{N(b)}x{N(t)}";
            var p = new Profil { Ad = ad, H = h, B = b, T = t };
            p.Hesapla();
            return p;
        }

        private void Hesapla()
        {
            // TS EN 10219-2: dış köşe yarıçapı t ≤ 6 mm için 1,6t–2,4t; ortalama 2t; 6–10 mm için 2,5t
            Ro = T <= 6 ? 2.0 * T : 2.5 * T;
            Ri = Math.Max(Ro - T, 0);
            (A, Ix, Sx, Zx) = Eksen(H, B);
            (_, Iy, Sy, Zy) = Eksen(B, H);
            Rx = Math.Sqrt(Ix / A);
            Ry = Math.Sqrt(Iy / A);
            G = A * 7850e-6; // kg/m
        }

        /// <summary>Yükseklik h doğrultusunda eğilme: alan, atalet, elastik ve plastik mukavemet momenti.</summary>
        private (double A, double I, double S, double Z) Eksen(double h, double b)
        {
            const int n = 4000;
            double dy = h / 2 / n, a = 0, i = 0, z = 0;
            for (int k = 0; k < n; k++)
            {
                double y = (k + 0.5) * dy;
                double w = Genislik(y, h, b, Ro) - Genislik(y, h - 2 * T, b - 2 * T, Ri);
                a += w * dy; i += w * y * y * dy; z += w * y * dy;
            }
            return (2 * a, 2 * i, 2 * i / (h / 2), 2 * z);
        }

        private static double Genislik(double y, double h, double b, double r)
        {
            if (y >= h / 2) return 0;
            double ust = h / 2 - r;
            if (y <= ust || r <= 0) return b;
            double d = y - ust;
            return b - 2 * (r - Math.Sqrt(Math.Max(r * r - d * d, 0)));
        }

        /// <summary>Yerel burkulma için düz parça genişlikleri (ÇYTHYE / AISC: b = B − 3t, h = H − 3t).</summary>
        public double DuzB => B - 3 * T;
        public double DuzH => H - 3 * T;
    }

    /// <summary>Standart kare ve dikdörtgen kutu profil kataloğu (TS EN 10219 üretici listelerindeki yaygın boyutlar).</summary>
    public static class Profiller
    {
        private static readonly (double H, double B, double[] T)[] Boyutlar =
        {
            (20, 20, new[] { 1.5, 2 }), (25, 25, new[] { 1.5, 2, 2.5 }), (30, 30, new[] { 1.5, 2, 2.5, 3 }),
            (40, 40, new[] { 1.5, 2, 2.5, 3, 4 }), (50, 50, new[] { 2, 2.5, 3, 4, 5 }), (60, 60, new[] { 2, 2.5, 3, 4, 5 }),
            (70, 70, new[] { 2, 2.5, 3, 4, 5 }), (80, 80, new[] { 2, 2.5, 3, 4, 5, 6 }), (90, 90, new double[] { 3, 4, 5, 6 }),
            (100, 100, new[] { 2.5, 3, 4, 5, 6, 8 }), (120, 120, new double[] { 3, 4, 5, 6, 8 }), (140, 140, new double[] { 4, 5, 6, 8 }),
            (150, 150, new double[] { 4, 5, 6, 8, 10 }), (160, 160, new double[] { 4, 5, 6, 8, 10 }), (180, 180, new double[] { 5, 6, 8, 10 }),
            (200, 200, new double[] { 5, 6, 8, 10 }),
            (30, 20, new[] { 1.5, 2 }), (40, 20, new[] { 1.5, 2, 2.5, 3 }), (40, 30, new[] { 1.5, 2, 2.5, 3 }),
            (50, 30, new[] { 2, 2.5, 3, 4 }), (60, 30, new[] { 2, 2.5, 3, 4 }), (60, 40, new[] { 2, 2.5, 3, 4 }),
            (70, 40, new[] { 2, 2.5, 3, 4 }), (80, 40, new[] { 2, 2.5, 3, 4, 5 }), (80, 60, new[] { 2.5, 3, 4, 5 }),
            (90, 50, new[] { 2.5, 3, 4, 5 }), (100, 40, new[] { 2.5, 3, 4, 5 }), (100, 50, new[] { 2.5, 3, 4, 5, 6 }),
            (100, 60, new[] { 2.5, 3, 4, 5, 6 }), (100, 80, new double[] { 3, 4, 5, 6 }), (120, 40, new double[] { 3, 4, 5 }),
            (120, 60, new double[] { 3, 4, 5, 6 }), (120, 80, new double[] { 3, 4, 5, 6, 8 }), (140, 60, new double[] { 3, 4, 5, 6 }),
            (140, 80, new double[] { 3, 4, 5, 6, 8 }), (150, 50, new double[] { 3, 4, 5, 6 }), (150, 100, new double[] { 4, 5, 6, 8 }),
            (160, 80, new double[] { 4, 5, 6, 8 }), (180, 100, new double[] { 4, 5, 6, 8, 10 }), (200, 100, new double[] { 4, 5, 6, 8, 10 }),
            (200, 120, new double[] { 5, 6, 8, 10 }), (250, 150, new double[] { 5, 6, 8, 10 }),
        };

        private static List<Profil> _liste;

        public static IReadOnlyList<Profil> Liste => _liste ??= Boyutlar
            .SelectMany(b => b.T.Select(t => Profil.Olustur(b.H, b.B, t)))
            .OrderBy(p => p.Kare ? 0 : 1).ThenBy(p => p.H).ThenBy(p => p.B).ThenBy(p => p.T).ToList();

        public static Profil Bul(string ad)
        {
            var p = Liste.FirstOrDefault(x => string.Equals(x.Ad, (ad ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
            if (p != null) return p;
            // Katalog dışı: "120x80x3", "RH120x80x3", "R80x3"
            var s = (ad ?? "").Trim().ToUpperInvariant().TrimStart('R', 'H', '□', '▭', ' ').Replace(',', '.');
            var parca = s.Split('X', '*').Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : double.NaN).ToArray();
            if (parca.Length == 2 && parca.All(v => v > 0)) return Profil.Olustur(parca[0], parca[0], parca[1]);
            if (parca.Length == 3 && parca.All(v => v > 0)) return Profil.Olustur(parca[0], parca[1], parca[2]);
            return null;
        }
    }

    /// <summary>Yapı çeliği (ÇYTHYE 2016 Tablo 2.1A, TS EN 10219).</summary>
    public sealed record Celik(string Ad, double Fy, double Fu)
    {
        public const double E = 200000; // MPa
        public static readonly Celik[] Liste = { new("S235", 235, 360), new("S275", 275, 430), new("S355", 355, 510) };
        public static Celik Bul(string ad) => Liste.FirstOrDefault(c => c.Ad == ad) ?? Liste[0];
    }
}
