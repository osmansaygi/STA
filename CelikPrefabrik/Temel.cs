using System.Globalization;
using System.Text.RegularExpressions;
using ACadSharp.Entities;
using CSMath;

namespace CelikPrefabrik
{
    /// <summary>
    /// Betonarme temel altlığı (Plan ID "TEMEL APLIKASYON PLANI" paftası): temel hatılları (çelik bunların üstüne oturur), temeller, akslar,
    /// antetteki deprem / zemin / malzeme bilgileri. Koordinatlar okunduktan sonra üst yapıya (çelik dış yüzleri) hizalanır; yerel mm.
    /// </summary>
    public sealed class TemelAltlik
    {
        public List<(double X0, double Y0, double X1, double Y1)> Hatillar = new();          // hizalanmış, mm
        public List<(double X1, double Y1, double X2, double Y2, int Tur)> Cizgiler = new(); // 0 hatıl, 1 temel, 2 aks, 3 kolon
        public List<(double X, double Y, string Ad)> Akslar = new();
        public Dictionary<string, string> Antet = new();
        public List<string> Okunanlar = new(), Uyarilar = new();
        public double? Sds, Sd1, Ss, S1, Enlem, Boylam, Ie, R, D, HatilUstKot;
        public string ZeminSinifi, Dts, Beton, Donati, SistemTipi;
        public double HatilGen = 300;          // mm (en sık hatıl genişliği)
        public double Gen, Boy;                // hatıl dış ölçüsü (mm)
        public bool Hizalandi;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private double _bx0, _by0, _birim = 10;
        private readonly List<(double X0, double Y0, double X1, double Y1)> _hamHatil = new(), _hamKolon = new();
        private readonly List<(double X1, double Y1, double X2, double Y2, int Tur)> _hamCizgi = new();
        private readonly List<(double X, double Y, string Ad)> _hamAks = new();

        public static TemelAltlik Oku(string yol)
        {
            var t = new TemelAltlik();
            var doc = MimariPlan.Ac(yol);
            var yazi = new List<(double X, double Y, string M, string K)>();
            var hatilNokta = new List<(double X, double Y)>();
            foreach (var (e, tf) in MimariPlan.Duzle(doc.Entities, q => q))
            {
                string ly = (e.Layer?.Name ?? "").ToUpperInvariant();
                int tur = ly.Contains("TEMEL HATILI") && !ly.Contains("ISMI") ? 0 : ly.StartsWith("TEMEL") && !ly.Contains("ISMI") ? 1 : ly.Contains("AKS CIZG") ? 2 : ly.StartsWith("KOLON") && !ly.Contains("ISMI") ? 3 : -1;
                switch (e)
                {
                    case LwPolyline pl when tur >= 0:
                        {
                            var v = pl.Vertices.Select(x => tf(new XYZ(x.Location.X, x.Location.Y, 0))).ToList();
                            for (int i = 0; i + 1 < v.Count; i++) t._hamCizgi.Add((v[i].X, v[i].Y, v[i + 1].X, v[i + 1].Y, tur));
                            if (pl.IsClosed && v.Count > 2) t._hamCizgi.Add((v[^1].X, v[^1].Y, v[0].X, v[0].Y, tur));
                            if (tur == 0 && v.Count >= 3) { t._hamHatil.Add((v.Min(q => q.X), v.Min(q => q.Y), v.Max(q => q.X), v.Max(q => q.Y))); hatilNokta.AddRange(v.Select(q => (q.X, q.Y))); }
                            if (tur == 3 && v.Count >= 3) t._hamKolon.Add((v.Min(q => q.X), v.Min(q => q.Y), v.Max(q => q.X), v.Max(q => q.Y)));   // subasman kolonları da mesnet
                        }
                        break;
                    case Line l when tur >= 0: { var a = tf(l.StartPoint); var b = tf(l.EndPoint); t._hamCizgi.Add((a.X, a.Y, b.X, b.Y, tur)); if (tur == 0) { hatilNokta.Add((a.X, a.Y)); hatilNokta.Add((b.X, b.Y)); } } break;
                    case TextEntity te: { var q = tf(te.InsertPoint); yazi.Add((q.X, q.Y, MimariPlan.Duz(te.Value), ly)); } break;
                    case MText mt: { var q = tf(mt.InsertPoint); yazi.Add((q.X, q.Y, MimariPlan.Duz(mt.Value), ly)); } break;
                }
            }
            // ---- pafta birden çok görünüş içerebilir (temel planı, kesitler, hatıl detayı, ikinci plan): hatıl çizgileri kümelenir,
            //      alanı en büyük küme temel planıdır; çizgi, kolon ve aks yalnız o planın sınırından alınır
            {
                var hs = t._hamCizgi.Where(c => c.Tur == 0).ToList(); if (hs.Count == 0) hs = t._hamCizgi.Where(c => c.Tur == 1).ToList();
                if (hs.Count > 0)
                {
                    double ax0 = hs.Min(c => Math.Min(c.X1, c.X2)), ax1 = hs.Max(c => Math.Max(c.X1, c.X2)), ay0 = hs.Min(c => Math.Min(c.Y1, c.Y2)), ay1 = hs.Max(c => Math.Max(c.Y1, c.Y2));
                    double tol = 0.02 * Math.Sqrt((ax1 - ax0) * (ax1 - ax0) + (ay1 - ay0) * (ay1 - ay0));
                    var kok = Enumerable.Range(0, hs.Count).ToArray();
                    int K(int i) { while (kok[i] != i) i = kok[i] = kok[kok[i]]; return i; }
                    var kutu = hs.Select(c => (X0: Math.Min(c.X1, c.X2), Y0: Math.Min(c.Y1, c.Y2), X1: Math.Max(c.X1, c.X2), Y1: Math.Max(c.Y1, c.Y2))).ToList();
                    var sira = Enumerable.Range(0, hs.Count).OrderBy(i => kutu[i].X0).ToList();
                    for (int a = 0; a < sira.Count; a++)
                        for (int bb = a + 1; bb < sira.Count; bb++)
                        {
                            var p = kutu[sira[a]]; var q = kutu[sira[bb]]; if (q.X0 > p.X1 + tol) break;
                            if (q.Y0 <= p.Y1 + tol && p.Y0 <= q.Y1 + tol) kok[K(sira[a])] = K(sira[bb]);
                        }
                    var gruplar = Enumerable.Range(0, hs.Count).GroupBy(K).Select(g => (X0: g.Min(i => kutu[i].X0), Y0: g.Min(i => kutu[i].Y0), X1: g.Max(i => kutu[i].X1), Y1: g.Max(i => kutu[i].Y1), N: g.Count())).ToList();
                    var sec = gruplar.OrderByDescending(g => (g.X1 - g.X0) * (g.Y1 - g.Y0)).ThenBy(g => g.X0).First();
                    if (gruplar.Count > 1)
                    {
                        double m = 0.08 * Math.Max(sec.X1 - sec.X0, sec.Y1 - sec.Y0);
                        bool Ic(double x, double y) => x >= sec.X0 - m && x <= sec.X1 + m && y >= sec.Y0 - m && y <= sec.Y1 + m;
                        var tc = t._hamCizgi.Where(c => Ic(c.X1, c.Y1) && Ic(c.X2, c.Y2)).ToList(); t._hamCizgi.Clear(); t._hamCizgi.AddRange(tc);
                        var th = t._hamHatil.Where(h => Ic(h.X0, h.Y0) && Ic(h.X1, h.Y1)).ToList(); t._hamHatil.Clear(); t._hamHatil.AddRange(th);
                        var tk = t._hamKolon.Where(h => Ic(h.X0, h.Y0) && Ic(h.X1, h.Y1)).ToList(); t._hamKolon.Clear(); t._hamKolon.AddRange(tk);
                        hatilNokta = hatilNokta.Where(q => q.X >= sec.X0 - 1e-6 && q.X <= sec.X1 + 1e-6 && q.Y >= sec.Y0 - 1e-6 && q.Y <= sec.Y1 + 1e-6).ToList();
                        if (hatilNokta.Count < 4) hatilNokta = new() { (sec.X0, sec.Y0), (sec.X1, sec.Y1) };
                        yazi = yazi.Where(q => !q.K.Contains("AKS YAZI") || Ic(q.X, q.Y)).ToList();
                        t.Okunanlar.Add($"Temel paftasında {gruplar.Count} hatıl çizimi (plan, kesit, detay) bulundu; alanı en büyük olan temel planı olarak alındı.");
                    }
                }
            }
            if (hatilNokta.Count < 4) throw new InvalidOperationException("Temel altlığında \"TEMEL HATILI (BEYKENT)\" katmanında hatıl bulunamadı.");
            double x0 = hatilNokta.Min(q => q.X), x1 = hatilNokta.Max(q => q.X), y0 = hatilNokta.Min(q => q.Y), y1 = hatilNokta.Max(q => q.Y);
            double buyuk = Math.Max(x1 - x0, y1 - y0);
            t._birim = buyuk > 6000 ? 1 : buyuk > 60 ? 10 : 1000;
            t._bx0 = x0; t._by0 = y0; t.Gen = (x1 - x0) * t._birim; t.Boy = (y1 - y0) * t._birim;
            // hatıl genişliği: dikdörtgenlerin kısa kenarlarının en sık değeri
            var kisa = t._hamHatil.Select(h => Math.Round(Math.Min(h.X1 - h.X0, h.Y1 - h.Y0) * t._birim)).Where(v => v >= 150 && v <= 800).GroupBy(v => v).OrderByDescending(g => g.Count()).FirstOrDefault();
            if (kisa != null) t.HatilGen = kisa.Key;
            foreach (var y in yazi.Where(q => q.K.Contains("AKS YAZI"))) t._hamAks.Add((y.X, y.Y, y.M));

            // ---- antet: aynı satırdaki (±3 birim) soldaki etiket → sağdaki değer
            var antet = yazi.Where(q => q.K.Contains("ANTET") && q.M.Length > 0).ToList();
            string Deger(string etiket)
            {
                var e = antet.FirstOrDefault(q => Sade(q.M).Contains(Sade(etiket)));
                if (e.M == null) return null;
                var d = antet.Where(q => Math.Abs(q.Y - e.Y) < 4 && q.X > e.X + 1 && q.M != ":" && !ReferenceEquals(q.M, e.M)).OrderBy(q => q.X).FirstOrDefault();
                return d.M;
            }
            void Al(string etiket, string anahtar) { var v = Deger(etiket); if (!string.IsNullOrWhiteSpace(v)) t.Antet[anahtar] = v; }
            Al("SDs / SD1", "SDs / SD1"); Al("Ss / S1", "Ss / S1"); Al("Enlem, Boylam", "Enlem, Boylam"); Al("Zemin Sınıfı", "Zemin sınıfı"); Al("Deprem Tasarım Sınıfı", "DTS");
            Al("Bina Önem Katsayısı", "Bina önem katsayısı"); Al("Bina Yükseklik Sınıfı", "BYS"); Al("Bina Kullanım Sınıfı", "BKS"); Al("Taşıyıcı Sistem Tipi", "Taşıyıcı sistem"); Al("Temel Taşıma Gücü", "Zemin taşıma gücü (t/m²)"); Al("Zemin Yatak Katsayısı", "Zemin yatak katsayısı (t/m³)");
            // malzeme tablosu: "Temeller" satırındaki beton / donatı sınıfı
            {
                var e = antet.FirstOrDefault(q => Sade(q.M) == "TEMELLER");
                if (e.M != null)
                {
                    var satir = antet.Where(q => Math.Abs(q.Y - e.Y) < 4 && q.X > e.X + 1).OrderBy(q => q.X).Select(q => q.M).ToList();
                    t.Beton = satir.FirstOrDefault(s => Regex.IsMatch(s, @"^C\d\d")); t.Donati = satir.FirstOrDefault(s => Regex.IsMatch(s, @"^[BS]\d\d\d"));
                }
            }
            (double?, double?) Iki(string anahtar)
            {
                if (!t.Antet.TryGetValue(anahtar, out var v)) return (null, null);
                var m = Regex.Matches(v.Replace(',', '.'), @"-?\d+(\.\d+)?");
                return (m.Count > 0 ? double.Parse(m[0].Value, Inv) : null, m.Count > 1 ? double.Parse(m[1].Value, Inv) : null);
            }
            (t.Sds, t.Sd1) = Iki("SDs / SD1"); (t.Ss, t.S1) = Iki("Ss / S1"); (t.Enlem, t.Boylam) = Iki("Enlem, Boylam");
            t.Ie = Iki("Bina önem katsayısı").Item1; t.ZeminSinifi = t.Antet.GetValueOrDefault("Zemin sınıfı"); t.Dts = t.Antet.GetValueOrDefault("DTS"); t.SistemTipi = t.Antet.GetValueOrDefault("Taşıyıcı sistem");
            if (t.SistemTipi != null)
            {
                var mr = Regex.Match(t.SistemTipi, @"R\s*=\s*(\d+(?:[.,]\d+)?)"); var md = Regex.Match(t.SistemTipi, @"D\s*=\s*(\d+(?:[.,]\d+)?)");
                if (mr.Success) t.R = double.Parse(mr.Groups[1].Value.Replace(',', '.'), Inv); if (md.Success) t.D = double.Parse(md.Groups[1].Value.Replace(',', '.'), Inv);
            }
            // hatıl üst kotu: kesitlerdeki en yüksek kot yazısı
            var kotlar = yazi.Where(q => q.K.Contains("KOT YAZI")).Select(q => { var m = Regex.Match(q.M.Replace(',', '.'), @"^[+\-±]?\d+\.\d+$"); return m.Success ? double.Parse(q.M.Replace(',', '.').Replace("±", ""), Inv) : double.NaN; }).Where(v => !double.IsNaN(v)).ToList();
            if (kotlar.Count > 0) t.HatilUstKot = kotlar.Max();
            t.Okunanlar.Add($"Temel: hatıl dış ölçüsü {t.Gen / 1000:0.000} × {t.Boy / 1000:0.000} m, hatıl genişliği {t.HatilGen / 10:0} cm, {t._hamHatil.Count} hatıl" + (t.HatilUstKot != null ? $", hatıl üst kotu {t.HatilUstKot:+0.00;-0.00}" : "") + ".");
            if (t.Antet.Count > 0) t.Okunanlar.Add("Temel anteti: " + string.Join("; ", t.Antet.Select(kv => $"{kv.Key} = {kv.Value}")) + (t.Beton != null ? $"; temel betonu {t.Beton}" : "") + ".");
            else t.Uyarilar.Add("Temel altlığının antetinde deprem parametreleri bulunamadı; formdaki değerler kullanılır.");
            return t;
        }

        private static string Sade(string s) => (s ?? "").ToUpper(new CultureInfo("tr-TR")).Replace(" ", "");

        /// <summary>Hatıl dış dikdörtgenini çelik dış yüzlerinin dikdörtgenine oturtur (cx0…cy1 mm, mimari yerel). Ölçü farkı ortalanır.</summary>
        public void Hizala(double cx0, double cy0, double cx1, double cy1)
        {
            double dx = (cx0 + cx1) / 2 - Gen / 2, dy = (cy0 + cy1) / 2 - Boy / 2;
            (double, double) T(double x, double y) => ((x - _bx0) * _birim + dx, (y - _by0) * _birim + dy);
            Hatillar.Clear(); Cizgiler.Clear(); Akslar.Clear();
            foreach (var h in _hamHatil.Concat(_hamKolon)) { var a = T(h.X0, h.Y0); var b = T(h.X1, h.Y1); Hatillar.Add((a.Item1, a.Item2, b.Item1, b.Item2)); }
            foreach (var c in _hamCizgi) { var a = T(c.X1, c.Y1); var b = T(c.X2, c.Y2); Cizgiler.Add((a.Item1, a.Item2, b.Item1, b.Item2, c.Tur)); }
            foreach (var a in _hamAks) { var q = T(a.X, a.Y); Akslar.Add((q.Item1, q.Item2, a.Ad)); }
            double fx = Gen - (cx1 - cx0), fy = Boy - (cy1 - cy0);
            Hizalandi = true;
            // hatıl dış yüzü yapı dış yüzündeyse çelik dış kaplama payı kadar içeridedir (fark 2 × pay ≈ 80 mm): uyarı gerekmez
            if (fx < -30 || fy < -30 || fx > 130 || fy > 130)
            { string m = $"Temel hatılı dış ölçüsü ({Gen / 1000:0.000} × {Boy / 1000:0.000} m) ile çelik dış ölçüsü ({(cx1 - cx0) / 1000:0.000} × {(cy1 - cy0) / 1000:0.000} m) uyuşmuyor (fark {fx:0} / {fy:0} mm); temel ortalanarak bindirildi, kontrol edin."; if (!Uyarilar.Contains(m)) Uyarilar.Add(m); }
        }

        /// <summary>Verilen dikdörtgen (çelik ray izi, mm) bir hatılın üstünde mi? Dönüş: örtüşme oranı (0–1) ve ray ekseninin en yakın hatıl kenarına uzaklığı (mm).</summary>
        /// <summary>Ray ekseni boyunca, ray doğrultusunda uzanan (boyuna) bir hatılın içinde kalan örnek noktalarının oranı (çapraz gözü / çekme ankrajı için).</summary>
        public (double Herhangi, double Boyuna) OturmaBoyuna(double x0, double y0, double x1, double y1)
        {
            bool yatay = x1 - x0 >= y1 - y0; double boy = yatay ? x1 - x0 : y1 - y0, eks = yatay ? (y0 + y1) / 2 : (x0 + x1) / 2;
            int n = Math.Max(2, (int)(boy / 50)), her = 0, boyuna = 0;
            for (int i = 0; i <= n; i++)
            {
                double a = (yatay ? x0 : y0) + boy * i / n, px = yatay ? a : eks, py = yatay ? eks : a;
                bool Ic((double X0, double Y0, double X1, double Y1) h) => px >= h.X0 - 1 && px <= h.X1 + 1 && py >= h.Y0 - 1 && py <= h.Y1 + 1;
                if (Hatillar.Any(h => Ic((h.X0, h.Y0, h.X1, h.Y1)))) her++;
                if (Hatillar.Any(h => (h.X1 - h.X0 >= h.Y1 - h.Y0) == yatay && Ic((h.X0, h.Y0, h.X1, h.Y1)))) boyuna++;
            }
            return ((double)her / (n + 1), (double)boyuna / (n + 1));
        }

        public (double Oran, double Kenar) Oturma(double x0, double y0, double x1, double y1)
        {
            bool yatay = x1 - x0 >= y1 - y0; double boy = yatay ? x1 - x0 : y1 - y0, eks = yatay ? (y0 + y1) / 2 : (x0 + x1) / 2;
            int n = Math.Max(2, (int)(boy / 100)), ustunde = 0; double kenar = double.MaxValue;
            for (int i = 0; i <= n; i++)
            {
                double a = (yatay ? x0 : y0) + boy * i / n, px = yatay ? a : eks, py = yatay ? eks : a; bool var = false;
                foreach (var h in Hatillar)
                    if (px >= h.X0 - 1 && px <= h.X1 + 1 && py >= h.Y0 - 1 && py <= h.Y1 + 1)
                    {
                        var = true;
                        // ray eksenine dik doğrultuda hatıl kenarına uzaklık (hatıl ray boyunca uzanıyorsa)
                        bool hy = h.X1 - h.X0 >= h.Y1 - h.Y0;
                        if (hy == yatay) kenar = Math.Min(kenar, yatay ? Math.Min(py - h.Y0, h.Y1 - py) : Math.Min(px - h.X0, h.X1 - px));
                    }
                if (var) ustunde++;
            }
            return ((double)ustunde / (n + 1), kenar == double.MaxValue ? 0 : kenar);
        }
    }
}
