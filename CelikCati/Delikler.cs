using System.Globalization;

namespace CelikCati
{
    /// <summary>Çatıyı kesen baca / hacim (plan dikdörtgeni, m, yerel eksen). Çatı bu dikdörtgenin çevresinde DelikPayi kadar açık bırakılır.</summary>
    public sealed class CatiDeligi
    {
        public double X0 { get; set; }
        public double Y0 { get; set; }
        public double X1 { get; set; }
        public double Y1 { get; set; }
        /// <summary>true: baca (küçük); false: çatıyı kesen hacim (merdiven / asansör çıkışı vb.).</summary>
        public bool Baca { get; set; } = true;
        /// <summary>Yakın iki boşluk arasındaki dar aralığı kapatan köprü (nesne değil; yalnız çatıyı keser).</summary>
        [System.Text.Json.Serialization.JsonIgnore] public bool Kopru { get; set; }
        /// <summary>Birleşik açıklık grubu (aynı grup tek çokgen açıklık).</summary>
        [System.Text.Json.Serialization.JsonIgnore] public int Grup { get; set; }
        public double En => Math.Abs(X1 - X0);
        public double Boy => Math.Abs(Y1 - Y0);
    }

    public static class DelikBul
    {
        private static readonly CultureInfo Tr = new("tr-TR");

        /// <summary>
        /// Mimari çatı planı çizgilerinden çatı içindeki dikdörtgenler (baca, çatıyı kesen hacim): uçları köşelerde buluşan dört dik parça;
        /// iç içe olanlardan (duvar kalınlığı) dıştaki alınır. Kısa kenarı ≤ 1,2 m baca, büyüğü hacim.
        /// </summary>
        public static List<CatiDeligi> Mimariden(MimariCati mim, CatiYuzey yz)
        {
            var sonuc = new List<CatiDeligi>();
            if (mim == null || yz == null) return sonuc;
            const double tol = 0.03;
            var yatay = mim.Cizgiler.Where(c => Math.Abs(c.Y1 - c.Y2) < 0.005 && Math.Abs(c.X1 - c.X2) > 0.15)
                .Select(c => (Y: (c.Y1 + c.Y2) / 2, A: Math.Min(c.X1, c.X2), B: Math.Max(c.X1, c.X2))).ToList();
            var dusey = mim.Cizgiler.Where(c => Math.Abs(c.X1 - c.X2) < 0.005 && Math.Abs(c.Y1 - c.Y2) > 0.15)
                .Select(c => (X: (c.X1 + c.X2) / 2, A: Math.Min(c.Y1, c.Y2), B: Math.Max(c.Y1, c.Y2))).ToList();
            bool Dusey(double x, double y0, double y1) => dusey.Any(d => Math.Abs(d.X - x) < tol && d.A <= y0 + tol && d.B >= y1 - tol);
            var aday = new List<CatiDeligi>();
            for (int i = 0; i < yatay.Count; i++)
                for (int j = 0; j < yatay.Count; j++)
                {
                    var a = yatay[i]; var b = yatay[j];
                    double h = b.Y - a.Y;
                    if (h < 0.2 || h > 6.0) continue;
                    if (Math.Abs(a.A - b.A) > tol || Math.Abs(a.B - b.B) > tol) continue;
                    double x0 = (a.A + b.A) / 2, x1 = (a.B + b.B) / 2;
                    if (x1 - x0 < 0.2 || x1 - x0 > 6.0) continue;
                    if (!Dusey(x0, a.Y, b.Y) || !Dusey(x1, a.Y, b.Y)) continue;
                    double cx = (x0 + x1) / 2, cy = (a.Y + b.Y) / 2;
                    // merkez çatıda (oluk dışında); en az iki köşe çatıda ya da kenarında, dışarı taşan köşeler çatı kenarından en çok 0,60 m
                    // uzakta (saçağı / parapeti aşıp çatı kenarına oturan merdiven evi, asansör çekirdeği gibi)
                    if (!yz.Icinde(cx, cy) || yz.OlukIcinde(cx, cy)) continue;
                    var kose = new[] { (x0, a.Y), (x1, a.Y), (x1, b.Y), (x0, b.Y) };
                    if (kose.Count(k => yz.IcindeVeyaSinirda(k.Item1, k.Item2, 0.05)) < 2) continue;
                    if (!kose.All(k => yz.IcindeVeyaSinirda(k.Item1, k.Item2, 0.60))) continue;
                    aday.Add(new CatiDeligi { X0 = Math.Round(x0, 3), Y0 = Math.Round(a.Y, 3), X1 = Math.Round(x1, 3), Y1 = Math.Round(b.Y, 3) });
                }
            // iç içe / çakışanlardan dıştaki (en büyük) kalır
            foreach (var d in aday.OrderByDescending(d => d.En * d.Boy))
            {
                if (sonuc.Any(s => d.X0 >= s.X0 - tol && d.X1 <= s.X1 + tol && d.Y0 >= s.Y0 - tol && d.Y1 <= s.Y1 + tol)) continue;
                if (sonuc.Any(s => d.X0 < s.X1 && d.X1 > s.X0 && d.Y0 < s.Y1 && d.Y1 > s.Y0)) continue;
                d.Baca = Math.Min(d.En, d.Boy) <= 1.2;
                sonuc.Add(d);
            }
            return sonuc.OrderBy(d => d.Y0).ThenBy(d => d.X0).ToList();   // 50 cm'den yakınlar geometride tek açıklık olur (Birlestir); listede ayrı kalır
        }

        /// <summary>
        /// Aralarındaki boşluk &lt; BirlesmeAraligi (0,50 m) olan bacalar / hacimler tek açıklık sayılır (arasına eleman atılmaz):
        /// kapsayan dikdörtgen; kısa kenarı 1,2 m'yi geçerse hacim.
        /// </summary>
        public const double BirlesmeAraligi = 0.50;
        public static List<CatiDeligi> Birlestir(IEnumerable<CatiDeligi> giris)
        {
            // her nesne kendi dikdörtgeni olarak kalır (çokgen açıklık); aralarındaki 50 cm'den dar aralıklar köprü dikdörtgeniyle kapanır
            var l = (giris ?? Enumerable.Empty<CatiDeligi>()).Select(d => new CatiDeligi
            { X0 = Math.Min(d.X0, d.X1), Y0 = Math.Min(d.Y0, d.Y1), X1 = Math.Max(d.X0, d.X1), Y1 = Math.Max(d.Y0, d.Y1), Baca = d.Baca }).ToList();
            int n = l.Count; var grup = Enumerable.Range(0, n).ToArray();
            int Kok(int i) { while (grup[i] != i) i = grup[i] = grup[grup[i]]; return i; }
            var kopru = new List<CatiDeligi>();
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var p = l[i]; var q = l[j];
                    double gx = Math.Max(0, Math.Max(p.X0, q.X0) - Math.Min(p.X1, q.X1)), gy = Math.Max(0, Math.Max(p.Y0, q.Y0) - Math.Min(p.Y1, q.Y1));
                    if (gx >= BirlesmeAraligi - 1e-9 || gy >= BirlesmeAraligi - 1e-9) continue;
                    grup[Kok(i)] = Kok(j);
                    if (gx <= 1e-9 && gy <= 1e-9) continue;   // değiyor / kesişiyor: köprü gerekmez
                    // aralık bandı: aralık doğrultusunda boşluk, dik doğrultuda ortak kısım (köşegen aralıkta köşe kutusu)
                    double bx0 = gx > 0 ? Math.Min(p.X1, q.X1) : Math.Max(p.X0, q.X0), bx1 = gx > 0 ? Math.Max(p.X0, q.X0) : Math.Min(p.X1, q.X1);
                    double by0 = gy > 0 ? Math.Min(p.Y1, q.Y1) : Math.Max(p.Y0, q.Y0), by1 = gy > 0 ? Math.Max(p.Y0, q.Y0) : Math.Min(p.Y1, q.Y1);
                    if (bx1 - bx0 > 1e-6 && by1 - by0 > 1e-6) kopru.Add(new CatiDeligi { X0 = bx0, Y0 = by0, X1 = bx1, Y1 = by1, Baca = true, Kopru = true, Grup = -1 - i });
                }
            for (int i = 0; i < n; i++) l[i].Grup = Kok(i);
            foreach (var k in kopru) k.Grup = l[-1 - k.Grup].Grup;
            return l.Concat(kopru).ToList();
        }

        private static bool KesisirMi(Kirik k, double x0, double y0, double x1, double y1)
        {
            double kx0 = Math.Min(k.X1, k.X2), kx1 = Math.Max(k.X1, k.X2), ky0 = Math.Min(k.Y1, k.Y2), ky1 = Math.Max(k.Y1, k.Y2);
            return kx1 >= x0 && kx0 <= x1 && ky1 >= y0 && ky0 <= y1;
        }

        public static string Metin(IEnumerable<CatiDeligi> l) => string.Join(Environment.NewLine, (l ?? Enumerable.Empty<CatiDeligi>()).Select(d =>
            $"{(d.Baca ? "baca" : "hacim")}: {d.X0.ToString("0.###", CultureInfo.InvariantCulture)},{d.Y0.ToString("0.###", CultureInfo.InvariantCulture)}; {d.X1.ToString("0.###", CultureInfo.InvariantCulture)},{d.Y1.ToString("0.###", CultureInfo.InvariantCulture)}"));

        /// <summary>"baca: x0,y0; x1,y1" / "hacim: …" satırları.</summary>
        public static List<CatiDeligi> Oku(string metin)
        {
            var l = new List<CatiDeligi>();
            foreach (var ham in (metin ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var s = ham.Trim(); if (s.Length == 0) continue;
                bool baca = !s.StartsWith("hacim", StringComparison.OrdinalIgnoreCase);
                int c = s.IndexOf(':'); if (c >= 0) s = s[(c + 1)..];
                var p = s.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(q => q.Split(',').Select(v => double.Parse(v.Trim(), CultureInfo.InvariantCulture)).ToArray()).ToArray();
                if (p.Length != 2 || p[0].Length != 2 || p[1].Length != 2) throw new FormatException("Delik satırı: \"baca: x0,y0; x1,y1\"");
                l.Add(new CatiDeligi { X0 = Math.Min(p[0][0], p[1][0]), Y0 = Math.Min(p[0][1], p[1][1]), X1 = Math.Max(p[0][0], p[1][0]), Y1 = Math.Max(p[0][1], p[1][1]), Baca = baca });
            }
            return l;
        }
    }
}
