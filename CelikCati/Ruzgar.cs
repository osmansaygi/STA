namespace CelikCati
{
    /// <summary>
    /// TS EN 1991-1-4 (Eurocode 1, Bölüm 1-4) rüzgar etkileri: tepe hız basıncı qp(z) (4.5) ve kapalı yapı çatısı dış basınç
    /// katsayıları cpe,10 (Tablo 7.4a/b beşik, Tablo 7.5 kırma), iç basınç cpi = +0,2 / −0,3 (7.2.9 not 2, açıklık oranı bilinmiyor).
    /// </summary>
    public static class EnRuzgar
    {
        public const double Rho = 1.25;          // kg/m³ hava yoğunluğu (önerilen)
        public const double CpiArti = 0.2, CpiEksi = -0.3;

        /// <summary>Arazi kategorisi (Tablo 4.1): ad, z0 (m), zmin (m), açıklama.</summary>
        public static readonly (string Ad, double Z0, double Zmin, string Aciklama)[] Araziler =
        {
            ("0", 0.003, 1, "deniz / kıyı (açık deniz)"),
            ("I", 0.01, 1, "göl, engelsiz düz arazi"),
            ("II", 0.05, 2, "alçak bitki örtüsü, seyrek engel (açık kırsal)"),
            ("III", 0.3, 5, "köy, banliyö, düzenli bitki örtüsü"),
            ("IV", 1.0, 10, "şehir merkezi (yüzeyin ≥ %15'i ≥ 15 m yapı)"),
        };

        public static int AraziIndeks(string kat)
        {
            var k = (kat ?? "II").Trim().ToUpperInvariant();
            int i = Array.FindIndex(Araziler, a => a.Ad == k);
            return i < 0 ? 2 : i;
        }

        public sealed record Sonuc(double Vb, double Z, double Ze, double Z0, double Kr, double Cr, double Vm, double Iv, double Qb, double Qp, double Ce, string Kategori);

        /// <summary>qp(z) = [1 + 7·Iv(z)]·½·ρ·vm²(z); vm = cr·co·vb (co = 1, cdir = cseason = 1), kN/m².</summary>
        public static Sonuc Hesapla(double z, double vb0, string kategori)
        {
            var a = Araziler[AraziIndeks(kategori)];
            double vb = Math.Max(vb0, 1);
            double ze = Math.Max(z, a.Zmin);
            double kr = 0.19 * Math.Pow(a.Z0 / 0.05, 0.07);
            double cr = kr * Math.Log(ze / a.Z0);
            double vm = cr * vb;
            double iv = 1 / Math.Log(ze / a.Z0);
            double qb = 0.5 * Rho * vb * vb / 1000;
            double qp = (1 + 7 * iv) * 0.5 * Rho * vm * vm / 1000;
            return new Sonuc(vb, z, ze, a.Z0, kr, cr, vm, iv, qb, qp, qp / qb, a.Ad);
        }

        // eğimler (°) ve bölge değerleri (en küçük, en büyük); tek değerli hücrelerde ikisi aynı
        public static readonly double[] Egimler = { 5, 15, 30, 45, 60, 75 };
        private static (double Min, double Max)[] S(params double[] v) => Enumerable.Range(0, v.Length / 2).Select(i => (v[2 * i], v[2 * i + 1])).ToArray();
        private static (double Min, double Max)[] T(params double[] v) => v.Select(x => (x, x)).ToArray();

        /// <summary>Tablo 7.4a beşik çatı, θ = 0° (F, G, H, I, J).</summary>
        public static readonly Dictionary<string, (double Min, double Max)[]> Besik0 = new()
        {
            ["F"] = S(-1.7, 0.0, -0.9, 0.2, -0.5, 0.7, 0.0, 0.7, 0.7, 0.7, 0.8, 0.8),
            ["G"] = S(-1.2, 0.0, -0.8, 0.2, -0.5, 0.7, 0.0, 0.7, 0.7, 0.7, 0.8, 0.8),
            ["H"] = S(-0.6, 0.0, -0.3, 0.2, -0.2, 0.4, 0.0, 0.6, 0.7, 0.7, 0.8, 0.8),
            ["I"] = S(-0.6, 0.2, -0.4, 0.0, -0.4, 0.0, -0.2, 0.0, -0.2, -0.2, -0.2, -0.2),
            ["J"] = S(-0.6, 0.2, -1.0, 0.0, -0.5, 0.0, -0.3, 0.0, -0.3, -0.3, -0.3, -0.3),
        };
        /// <summary>Tablo 7.4b beşik çatı, θ = 90° (F, G, H, I).</summary>
        public static readonly Dictionary<string, (double Min, double Max)[]> Besik90 = new()
        {
            ["F"] = T(-1.6, -1.3, -1.1, -1.1, -1.1, -1.1),
            ["G"] = T(-1.3, -1.3, -1.4, -1.4, -1.2, -1.2),
            ["H"] = T(-0.7, -0.6, -0.8, -0.9, -0.8, -0.8),
            ["I"] = T(-0.6, -0.5, -0.5, -0.5, -0.5, -0.5),
        };
        /// <summary>Tablo 7.5 kırma çatı, θ = 0° (diğer doğrultu aynı tablo, öbür yüzey eğimiyle).</summary>
        public static readonly Dictionary<string, (double Min, double Max)[]> Kirma = new()
        {
            ["F"] = S(-1.7, 0.0, -0.9, 0.2, -0.5, 0.5, 0.0, 0.7, 0.7, 0.7, 0.8, 0.8),
            ["G"] = S(-1.2, 0.0, -0.8, 0.2, -0.5, 0.7, 0.0, 0.7, 0.7, 0.7, 0.8, 0.8),
            ["H"] = S(-0.6, 0.0, -0.3, 0.2, -0.2, 0.4, 0.0, 0.6, 0.7, 0.7, 0.8, 0.8),
            ["I"] = T(-0.3, -0.5, -0.4, -0.3, -0.3, -0.3),
            ["J"] = T(-0.6, -1.0, -0.7, -0.6, -0.6, -0.6),
            ["K"] = T(-0.6, -1.2, -0.5, -0.3, -0.3, -0.3),
            ["L"] = T(-1.2, -1.4, -1.4, -1.3, -1.2, -1.2),
            ["M"] = T(-0.6, -0.6, -0.8, -0.8, -0.4, -0.4),
            ["N"] = T(-0.4, -0.3, -0.2, -0.2, -0.2, -0.2),
        };

        /// <summary>Eğimde doğrusal ara değer (5°'nin altı 5° değeri, 75°'nin üstü 75° değeri).</summary>
        public static (double Min, double Max) Ara((double Min, double Max)[] v, double alfa)
        {
            double a = Math.Clamp(alfa, Egimler[0], Egimler[^1]);
            int i = 0; while (i < Egimler.Length - 2 && a > Egimler[i + 1]) i++;
            double t = (a - Egimler[i]) / (Egimler[i + 1] - Egimler[i]);
            return (v[i].Min + (v[i + 1].Min - v[i].Min) * t, v[i].Max + (v[i + 1].Max - v[i].Max) * t);
        }

        /// <summary>
        /// Programın üç bölgesine dış basınç zarfları (cpe,10): A iç alan (H, I; kırmada M, N), B saçak / mahya şeritleri (θ = 0° F, G ve J),
        /// C yan kenar şeritleri (θ = 90° F, G; kırmada kırım şeritleri K, L).
        /// </summary>
        public static ((double Min, double Max) A, (double Min, double Max) B, (double Min, double Max) C, string Tablo) Kapali(double alfa, bool kirma)
        {
            (double Min, double Max) Z(IEnumerable<(double Min, double Max)> l) { var a = l.ToList(); return (a.Min(x => x.Min), a.Max(x => x.Max)); }
            if (kirma)
            {
                var k = Kirma.ToDictionary(x => x.Key, x => Ara(x.Value, alfa));
                return (Z(new[] { k["H"], k["I"], k["M"], k["N"] }), Z(new[] { k["F"], k["G"], k["J"] }), Z(new[] { k["K"], k["L"] }), "Tablo 7.5 (kırma çatı)");
            }
            var b0 = Besik0.ToDictionary(x => x.Key, x => Ara(x.Value, alfa));
            var b9 = Besik90.ToDictionary(x => x.Key, x => Ara(x.Value, alfa));
            return (Z(new[] { b0["H"], b0["I"], b9["H"], b9["I"] }), Z(new[] { b0["F"], b0["G"], b0["J"] }), Z(new[] { b9["F"], b9["G"] }), "Tablo 7.4a / 7.4b (beşik çatı)");
        }

        /// <summary>Net katsayı: cpe − cpi; basınç (aşağı) için cpi = −0,3, emme (yukarı) için cpi = +0,2.</summary>
        public static (double Max, double Min) Net((double Min, double Max) cpe) => (cpe.Max - CpiEksi, cpe.Min - CpiArti);
    }
}
