using System.Globalization;
using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;

namespace IstinatDuvari
{
    /// <summary>Vaziyet planındaki bir çizgi zinciri (plan biriminde, m'ye çevrilmiş).</summary>
    public sealed class PlanHat
    {
        public string Katman { get; set; }
        /// <summary>Duvarın görünen yüksekliği (m); 0 → bağlam çizgisi (parsel sınırı vb.).</summary>
        public double Yuk { get; set; }
        public List<double[]> N { get; set; } = new();
        public double Boy => Enumerable.Range(1, Math.Max(0, N.Count - 1)).Sum(i => Math.Sqrt(Math.Pow(N[i][0] - N[i - 1][0], 2) + Math.Pow(N[i][1] - N[i - 1][1], 2)));
    }

    /// <summary>Plandaki kot yazısı / kot işareti (m; Metin boşsa yalnız işaret).</summary>
    public sealed class PlanYazi
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double H { get; set; }
        public double Aci { get; set; }
        public string Metin { get; set; }
    }

    public sealed class PlanVeri
    {
        public string Dosya { get; set; }
        public List<PlanHat> Hatlar { get; set; } = new();
        public List<PlanYazi> Yazilar { get; set; } = new();
        /// <summary>Yükseklik → toplam boy (m).</summary>
        public Dictionary<double, double> Boylar() => Hatlar.Where(h => h.Yuk > 0).GroupBy(h => h.Yuk).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => Math.Round(g.Sum(h => h.Boy), 2));
    }

    /// <summary>Plan DWG'sindeki bir katmanın özeti (seçim penceresi için).</summary>
    public sealed class PlanKatman
    {
        public string Ad; public int Adet; public double Boy;   // Boy: çizim biriminde
        public double? Yuk;      // addan çıkarılan görünen yükseklik (m)
        public bool Baglam;      // parsel / arsa sınırı gibi
        public List<List<(double X, double Y)>> Zincirler = new();
        /// <summary>Kot katmanındaki yazılar ve blok noktaları (çizim biriminde).</summary>
        public List<(double X, double Y, double H, double Aci, string Metin)> Yazilar = new();
    }

    public static class PlanOku
    {
        private static readonly Regex YukDeseni = new(@"(?<![\d.,])(\d+(?:[.,]\d+)?)\s*(?:m|M|mt|MT)?\s*[_\-\s.]*(?:ist|İST|IST|İst|istinat|ISTINAT|İSTİNAT)", RegexOptions.Compiled);
        private static readonly Regex YukDeseni2 = new(@"(?:ist|İST|IST|İst|istinat|ISTINAT|İSTİNAT)[^\d]*(\d+(?:[.,]\d+)?)\s*(?:m|M)\b", RegexOptions.Compiled);
        private static readonly Regex BaglamDeseni = new(@"arsa|parsel|m[üu]lkiyet|imar|kadastro|tretuvar|kald[ıi]r[ıi]m|^-?yol|kot", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>Katman adından görünen yükseklik: "3m_ist", "IST 2.5M", "istinat-4m" …</summary>
        public static double? AdYuksekligi(string ad)
        {
            var m = YukDeseni.Match(ad); if (!m.Success) m = YukDeseni2.Match(ad);
            if (!m.Success) return null;
            return double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0.2 && v < 20 ? v : null;
        }

        /// <summary>DWG'nin model alanındaki çizgi, çoklu çizgi ve yaylar katman katman toplanır (yaylar parçalanır).</summary>
        public static (List<PlanKatman> Katmanlar, double BirimM) Oku(string yol)
        {
            CadDocument doc;
            using (var r = new DwgReader(yol)) doc = r.Read();
            var k = new Dictionary<string, PlanKatman>(StringComparer.OrdinalIgnoreCase);
            PlanKatman Al(Entity e)
            {
                string ad = e.Layer?.Name ?? "0";
                if (!k.TryGetValue(ad, out var p)) k[ad] = p = new PlanKatman { Ad = ad, Yuk = AdYuksekligi(ad), Baglam = BaglamDeseni.IsMatch(ad) && !ad.Contains("BEYKENT", StringComparison.OrdinalIgnoreCase) && !ad.StartsWith("Sheet", StringComparison.OrdinalIgnoreCase) };
                return p;
            }
            foreach (var e in doc.Entities)
            {
                List<(double, double)> z = e switch
                {
                    Line l => new() { (l.StartPoint.X, l.StartPoint.Y), (l.EndPoint.X, l.EndPoint.Y) },
                    Arc a => Yay(a.Center.X, a.Center.Y, a.Radius, a.StartAngle, a.EndAngle),
                    LwPolyline p => Coklu(p),
                    _ => null,
                };
                if (z == null && (e.Layer?.Name ?? "").Contains("kot", StringComparison.OrdinalIgnoreCase))
                {
                    // kot katmanı: yazılar ve kot işareti blokları planda gösterilir
                    var y = e switch
                    {
                        TextEntity t when !string.IsNullOrWhiteSpace(t.Value) => (t.InsertPoint.X, t.InsertPoint.Y, t.Height, t.Rotation, t.Value),
                        MText mt when !string.IsNullOrWhiteSpace(mt.Value) => (mt.InsertPoint.X, mt.InsertPoint.Y - mt.Height, mt.Height, mt.Rotation, Regex.Replace(mt.Value, @"\\[A-Za-z][^;]*;|[{}]", "")),
                        Insert ins => (ins.InsertPoint.X, ins.InsertPoint.Y, 0.0, 0.0, ""),
                        _ => (0.0, 0.0, -1.0, 0.0, null),
                    };
                    if (y.Item3 >= 0) { var kp = Al(e); kp.Adet++; kp.Yazilar.Add(y); }
                    continue;
                }
                if (z == null || z.Count < 2) continue;
                var pk = Al(e); pk.Adet++; pk.Zincirler.Add(z);
                for (int i = 1; i < z.Count; i++) pk.Boy += Math.Sqrt(Math.Pow(z[i].Item1 - z[i - 1].Item1, 2) + Math.Pow(z[i].Item2 - z[i - 1].Item2, 2));
            }
            double birim = doc.Header.InsUnits switch
            {
                ACadSharp.Types.Units.UnitsType.Millimeters => 0.001,
                ACadSharp.Types.Units.UnitsType.Centimeters => 0.01,
                ACadSharp.Types.Units.UnitsType.Meters => 1,
                _ => double.NaN,
            };
            var liste = k.Values.OrderByDescending(p => p.Yuk.HasValue).ThenBy(p => p.Yuk ?? 99).ThenBy(p => p.Ad).ToList();
            // daha önce çizilmiş istinat paftası: "3M istinat duvari kesiti (1/25) - 85 m" başlıklarından ölçek
            var kalibre = new List<double>();
            var bas = new Regex(@"(\d+(?:[.,]\d+)?)\s*M\s+ist[^\-]*-\s*(\d+(?:[.,]\d+)?)\s*m\b", RegexOptions.IgnoreCase);
            foreach (var e in doc.Entities)
            {
                string m = e is TextEntity t ? t.Value : e is MText mt ? mt.Value : null; if (m == null) continue;
                var r = bas.Match(m); if (!r.Success) continue;
                double y = double.Parse(r.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture), L = double.Parse(r.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
                var pk = liste.FirstOrDefault(p => p.Yuk == y); if (pk != null && pk.Boy > 0 && L > 0) kalibre.Add(L / pk.Boy);
            }
            if (kalibre.Count > 0) { kalibre.Sort(); birim = kalibre[kalibre.Count / 2]; }
            if (double.IsNaN(birim))
            {
                // birim yazılmamış: parsel / duvar büyüklüğünden tahmin (duvarlar toplamı 5 – 3000 m arası olmalı)
                double top = liste.Where(p => p.Yuk.HasValue).Sum(p => p.Boy); if (top <= 0) top = liste.Sum(p => p.Boy);
                birim = top > 300000 ? 0.001 : top > 3000 ? 0.01 : 1;
            }
            return (liste, birim);
        }

        private static List<(double, double)> Yay(double cx, double cy, double r, double a0, double a1)
        {
            if (a1 < a0) a1 += 2 * Math.PI;
            int n = Math.Max(2, (int)Math.Ceiling((a1 - a0) / (Math.PI / 36)));
            return Enumerable.Range(0, n + 1).Select(i => { double t = a0 + (a1 - a0) * i / n; return (cx + r * Math.Cos(t), cy + r * Math.Sin(t)); }).ToList();
        }

        private static List<(double, double)> Coklu(LwPolyline p)
        {
            var v = p.Vertices; var z = new List<(double, double)>();
            int n = v.Count, son = p.IsClosed ? n : n - 1;
            if (n == 0) return z;
            z.Add((v[0].Location.X, v[0].Location.Y));
            for (int i = 0; i < son; i++)
            {
                var a = v[i]; var b = v[(i + 1) % n];
                if (Math.Abs(a.Bulge) > 1e-9)
                {
                    // yay: bulge = tan(θ/4)
                    double x1 = a.Location.X, y1 = a.Location.Y, x2 = b.Location.X, y2 = b.Location.Y, th = 4 * Math.Atan(a.Bulge);
                    double c = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)), r = c / (2 * Math.Sin(Math.Abs(th) / 2));
                    double mx = (x1 + x2) / 2, my = (y1 + y2) / 2, h = Math.Sqrt(Math.Max(0, r * r - c * c / 4)), s = Math.Sign(a.Bulge) * (Math.Abs(th) > Math.PI ? -1 : 1);
                    double cx = mx - s * h * (y2 - y1) / c, cy = my + s * h * (x2 - x1) / c;
                    double t0 = Math.Atan2(y1 - cy, x1 - cx); int m = Math.Max(2, (int)Math.Ceiling(Math.Abs(th) / (Math.PI / 36)));
                    for (int j = 1; j <= m; j++) { double t = t0 + th * j / m; z.Add((cx + r * Math.Cos(t), cy + r * Math.Sin(t))); }
                }
                else z.Add((b.Location.X, b.Location.Y));
            }
            return z;
        }

        /// <summary>Seçilen katmanlardan plan verisi (koordinatlar m).</summary>
        public static PlanVeri Veri(string dosya, IEnumerable<(PlanKatman K, double Yuk, bool Baglam)> secim, double birimM)
        {
            var v = new PlanVeri { Dosya = dosya };
            foreach (var (k, yuk, baglam) in secim)
            {
                foreach (var z in k.Zincirler)
                    v.Hatlar.Add(new PlanHat { Katman = k.Ad, Yuk = baglam ? 0 : yuk, N = z.Select(p => new[] { p.X * birimM, p.Y * birimM }).ToList() });
                foreach (var y in k.Yazilar)
                    v.Yazilar.Add(new PlanYazi { X = y.X * birimM, Y = y.Y * birimM, H = y.H * birimM, Aci = y.Aci, Metin = y.Metin });
            }
            return v;
        }
    }
}
