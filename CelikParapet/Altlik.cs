using System.Globalization;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;

namespace CelikParapet
{
    /// <summary>Parapet hattı: düz ve yay parçalarından oluşan çoklu çizgi (m). Yay boyu parametresiyle nokta, teğet ve izdüşüm.</summary>
    public sealed class Hat
    {
        public sealed record Parca(double X0, double Y0, double X1, double Y1, double Bulge)
        {
            public bool Yay => Math.Abs(Bulge) > 1e-9;
            public double Kiris => Math.Sqrt((X1 - X0) * (X1 - X0) + (Y1 - Y0) * (Y1 - Y0));
            public double Aci => 4 * Math.Atan(Bulge);                       // işaretli merkez açı
            public double R => Yay ? Kiris / (2 * Math.Abs(Math.Sin(Aci / 2))) : double.PositiveInfinity;
            public double L => Yay ? R * Math.Abs(Aci) : Kiris;
            public (double X, double Y) Merkez
            {
                get
                {
                    double mx = (X0 + X1) / 2, my = (Y0 + Y1) / 2, c = Kiris, ux = (X1 - X0) / c, uy = (Y1 - Y0) / c;
                    double d = R * Math.Cos(Aci / 2) * Math.Sign(Bulge);           // kirişten merkeze (sol normal yönünde, bulge > 0 sola döner)
                    return (mx - uy * d, my + ux * d);
                }
            }
            public (double X, double Y, double Tx, double Ty) Nokta(double s)
            {
                if (!Yay) { double c = Kiris, t = s / c; return (X0 + (X1 - X0) * t, Y0 + (Y1 - Y0) * t, (X1 - X0) / c, (Y1 - Y0) / c); }
                var (cx, cy) = Merkez; double a0 = Math.Atan2(Y0 - cy, X0 - cx), a = a0 + Math.Sign(Bulge) * s / R;
                double sg = Math.Sign(Bulge);
                return (cx + R * Math.Cos(a), cy + R * Math.Sin(a), -Math.Sin(a) * sg, Math.Cos(a) * sg);
            }
        }

        public List<Parca> Parcalar { get; } = new();
        public bool Kapali;
        public double L => Parcalar.Sum(p => p.L);

        public (double X, double Y, double Tx, double Ty) Nokta(double s)
        {
            s = Math.Clamp(s, 0, L);
            foreach (var p in Parcalar) { if (s <= p.L + 1e-9) return p.Nokta(Math.Min(s, p.L)); s -= p.L; }
            var q = Parcalar[^1]; return q.Nokta(q.L);
        }

        /// <summary>Noktanın hatta izdüşümü: yay boyu s, uzaklık, işaretli taraf (+ sol).</summary>
        public (double S, double D, double Taraf) Izdusum(double x, double y)
        {
            double en = double.MaxValue, sEn = 0, taraf = 0, s0 = 0;
            foreach (var p in Parcalar)
            {
                double sl;
                if (!p.Yay)
                {
                    double c = p.Kiris, ux = (p.X1 - p.X0) / c, uy = (p.Y1 - p.Y0) / c;
                    sl = Math.Clamp((x - p.X0) * ux + (y - p.Y0) * uy, 0, c);
                }
                else
                {
                    // sayısal arama (yay boyunca 200 nokta + ince ayar)
                    double best = 0, bd = double.MaxValue;
                    for (int i = 0; i <= 200; i++) { double t = p.L * i / 200; var n = p.Nokta(t); double d = (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y); if (d < bd) { bd = d; best = t; } }
                    double h = p.L / 200;
                    for (int k = 0; k < 30; k++) { foreach (var t in new[] { best - h, best + h }) { if (t < 0 || t > p.L) continue; var n = p.Nokta(t); double d = (n.X - x) * (n.X - x) + (n.Y - y) * (n.Y - y); if (d < bd) { bd = d; best = t; } } h /= 2; }
                    sl = best;
                }
                var q = p.Nokta(sl); double dd = Math.Sqrt((q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y));
                if (dd < en) { en = dd; sEn = s0 + sl; taraf = Math.Sign(q.Tx * (y - q.Y) - q.Ty * (x - q.X)); }
                s0 += p.L;
            }
            return (sEn, en, taraf);
        }

        /// <summary>Doğrultunun 25°'den fazla kırıldığı köşelerin yay boyu konumları (uçlar hariç).</summary>
        public List<double> Koseler()
        {
            var l = new List<double>(); double s = 0;
            for (int i = 0; i + 1 < Parcalar.Count; i++)
            {
                s += Parcalar[i].L;
                var a = Parcalar[i].Nokta(Parcalar[i].L); var b = Parcalar[i + 1].Nokta(0);
                double cos = a.Tx * b.Tx + a.Ty * b.Ty;
                if (cos < Math.Cos(25 * Math.PI / 180)) l.Add(s);
            }
            if (Kapali && Parcalar.Count > 1)
            {
                var a = Parcalar[^1].Nokta(Parcalar[^1].L); var b = Parcalar[0].Nokta(0);
                if (a.Tx * b.Tx + a.Ty * b.Ty < Math.Cos(25 * Math.PI / 180)) { l.Add(0); l.Add(L); }
            }
            return l;
        }

        /// <summary>Yayları kırık çizgiye çevirerek hat noktaları (çizim için).</summary>
        public List<(double X, double Y)> Noktalar(double ofset = 0, double adim = 0.05)
        {
            // her parça kendi normaliyle ofsetlenir; parça birleşimlerinde iki ofset doğrusu kesiştirilir (gönye), teğet birleşimde ortak nokta
            var parcalar = new List<List<(double X, double Y)>>();
            foreach (var p in Parcalar)
            {
                int k = p.Yay ? Math.Max(4, (int)Math.Ceiling(p.L / adim)) : 1;
                var l = new List<(double X, double Y)>();
                for (int i = 0; i <= k; i++) { var q = p.Nokta(p.L * i / k); l.Add((q.X - q.Ty * ofset, q.Y + q.Tx * ofset)); }
                parcalar.Add(l);
            }
            void Birlestir(List<(double X, double Y)> a, List<(double X, double Y)> b)
            {
                var a0 = a[^2]; var a1 = a[^1]; var b0 = b[0]; var b1 = b[1];
                if (Math.Abs(a1.X - b0.X) + Math.Abs(a1.Y - b0.Y) < 1e-6) return;
                double dx1 = a1.X - a0.X, dy1 = a1.Y - a0.Y, dx2 = b1.X - b0.X, dy2 = b1.Y - b0.Y, det = dx1 * dy2 - dy1 * dx2;
                if (Math.Abs(det) > 1e-12)
                {
                    double t = ((b0.X - a0.X) * dy2 - (b0.Y - a0.Y) * dx2) / det;
                    var x = (a0.X + dx1 * t, a0.Y + dy1 * t);
                    if (Math.Abs(x.Item1 - a1.X) + Math.Abs(x.Item2 - a1.Y) < 10 * Math.Abs(ofset) + 1e-6) { a[^1] = x; b[0] = x; return; }
                }
                var m = ((a1.X + b0.X) / 2, (a1.Y + b0.Y) / 2); a[^1] = m; b[0] = m;
            }
            for (int i = 0; i + 1 < parcalar.Count; i++) Birlestir(parcalar[i], parcalar[i + 1]);
            if (Kapali && parcalar.Count > 1) Birlestir(parcalar[^1], parcalar[0]);
            var n = new List<(double, double)>();
            foreach (var l in parcalar) n.AddRange(n.Count == 0 ? l : l.Skip(1));
            return n;
        }
    }

    public sealed record Baba(double X, double Y, double Gen, double Boy, double S, double Aci);

    /// <summary>
    /// Altlık DWG: plan (PARAPET katmanında bir ya da iki çoklu çizgi = parapet yüzleri / ekseni; hat içindeki kapalı dörtgenler = babalar; "KAPLAMA" yazısı = kaplama tarafı)
    /// ve kesit (kot işareti + baba dikdörtgeni, kuşaklar, dikme, kaplama; blok içinde olabilir). Birim babalardan anlaşılır (m / cm / mm).
    /// </summary>
    public sealed class Altlik
    {
        public Hat Hat = new();
        public List<Baba> Babalar = new();
        public double HatGenislik = double.NaN;            // iki yüz çizgisi arası (m)
        public double KaplamaTaraf = 1;                     // +1: hattın solu (ilerleme yönüne göre)
        public double DosemeKot = double.NaN, BabaYukseklik = double.NaN, DikmeBoy = double.NaN, KaplamaAlt = double.NaN, KaplamaUst = double.NaN;
        public double KesitBabaGen = double.NaN, KesitDikmeGen = double.NaN;
        public List<double> Kusaklar = new();               // kuşak eksen kotları (baba üstünden, m)
        public List<string> Okunanlar = new(), Uyarilar = new();
        public double Birim = 0.01;

        private static string K(Entity e) => (e.Layer?.Name ?? "").ToUpperInvariant().Replace(" (BEYKENT)", "").Trim();
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private sealed record Kutu(double X0, double Y0, double X1, double Y1, string Katman, bool Kapali4, Entity E)
        {
            public double W => X1 - X0; public double H => Y1 - Y0;
        }

        public static Altlik Oku(string yol)
        {
            // AutoCAD'de açık dosya: paylaşımlı okuma için geçici kopyadan oku
            string tmp = Path.Combine(Path.GetTempPath(), "celikparapet_" + Guid.NewGuid().ToString("N") + ".dwg");
            using (var src = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var dst = File.Create(tmp)) src.CopyTo(dst);
            try { var doc = DwgReader.Read(tmp); return new Altlik().Coz(doc); }
            finally { try { File.Delete(tmp); } catch { } }
        }

        private Altlik Coz(CadDocument doc)
        {
            var ents = doc.Entities.ToList();
            var parapet = ents.OfType<LwPolyline>().Where(p => K(p).StartsWith("PARAPET") && p.Vertices.Count >= 2).ToList();
            if (parapet.Count == 0) throw new InvalidOperationException("Altlıkta PARAPET katmanında çoklu çizgi (parapet hattı) bulunamadı.");

            // dörtgenler: babalar (plan) + kesit babası
            var dortgen = ents.OfType<LwPolyline>().Where(p => !K(p).StartsWith("PARAPET") && p.IsClosed && p.Vertices.Count == 4 && p.Vertices.All(v => Math.Abs(v.Bulge) < 1e-9)).ToList();
            // birim: dörtgenlerin kenar boyundan (baba ≈ 0,2–0,6 m)
            var kenar = dortgen.Select(p => Math.Sqrt(Math.Pow(p.Vertices[1].Location.X - p.Vertices[0].Location.X, 2) + Math.Pow(p.Vertices[1].Location.Y - p.Vertices[0].Location.Y, 2))).Where(x => x > 0).OrderBy(x => x).ToList();
            double med = kenar.Count > 0 ? kenar[kenar.Count / 2] : 30;
            Birim = med < 2 ? 1 : med < 150 ? 0.01 : 0.001;
            double b = Birim;

            Hat HatYap(LwPolyline p)
            {
                var h = new Hat { Kapali = p.IsClosed };
                var v = p.Vertices; int n = v.Count;
                for (int i = 0; i < (p.IsClosed ? n : n - 1); i++)
                {
                    var a = v[i]; var c = v[(i + 1) % n];
                    if (Math.Abs(a.Location.X - c.Location.X) + Math.Abs(a.Location.Y - c.Location.Y) < 1e-9) continue;
                    h.Parcalar.Add(new Hat.Parca(a.Location.X * b, a.Location.Y * b, c.Location.X * b, c.Location.Y * b, a.Bulge));
                }
                return h;
            }

            var bant = parapet.Where(p => p.IsClosed && p.Vertices.Count >= 4 && p.Vertices.All(v => Math.Abs(v.Bulge) < 1e-9 || true)).Select(p => (P: p, W: BantGenislik(p) * b)).Where(q => q.W > 0.05 && q.W < 1.0).OrderByDescending(q => q.P.Vertices.Count).FirstOrDefault();
            if (bant.P != null && BantEkseni(bant.P, b))
            {
                HatGenislik = bant.W;
                Okunanlar.Add(FormattableString.Invariant($"Parapet hattı: kapalı bant (iki yüz + uç kapakları, {HatGenislik * 100:0} cm), eksen boyu {Hat.L:0.00} m, {Hat.Parcalar.Count} parça ({Hat.Parcalar.Count(q => q.Yay)} yay), açık"));
                if (parapet.Count > 1) Uyarilar.Add($"PARAPET katmanındaki diğer {parapet.Count - 1} çizgi yok sayıldı (parapet kapalı bant olarak okundu).");
            }
            else if (parapet.Count >= 2 && parapet[0].Vertices.Count == parapet[1].Vertices.Count)
            {
                // iki yüz çizgisi: köşe noktaları ortalanarak eksen (yaylar eşmerkezli kabul)
                var p0 = parapet[0]; var p1 = parapet[1];
                // ikinci çizgi ters yönde çizilmişse çevir
                double dAyni = Uz(p0.Vertices[0], p1.Vertices[0]), dTers = Uz(p0.Vertices[0], p1.Vertices[^1]);
                var v1 = dTers < dAyni ? p1.Vertices.AsEnumerable().Reverse().ToList() : p1.Vertices.ToList();
                bool ters = dTers < dAyni;
                Hat.Kapali = p0.IsClosed;
                int n = p0.Vertices.Count;
                for (int i = 0; i < (p0.IsClosed ? n : n - 1); i++)
                {
                    var a0 = p0.Vertices[i]; var c0 = p0.Vertices[(i + 1) % n];
                    var a1 = v1[i]; var c1 = v1[(i + 1) % n];
                    double bul1 = ters ? -v1[(i + 1) % n].Bulge : a1.Bulge;
                    double x0 = (a0.Location.X + a1.Location.X) / 2 * b, y0 = (a0.Location.Y + a1.Location.Y) / 2 * b, x1 = (c0.Location.X + c1.Location.X) / 2 * b, y1 = (c0.Location.Y + c1.Location.Y) / 2 * b;
                    double bul = Math.Abs(a0.Bulge) > 1e-9 ? (a0.Bulge + bul1) / 2 : 0;
                    Hat.Parcalar.Add(new Hat.Parca(x0, y0, x1, y1, bul));
                }
                var h0 = HatYap(p0);
                var orta = Hat.Nokta(Hat.L * 0.37);
                HatGenislik = 2 * h0.Izdusum(orta.X, orta.Y).D;
                Okunanlar.Add(FormattableString.Invariant($"Parapet hattı: iki yüz çizgisi ({HatGenislik * 100:0} cm arayla), eksen boyu {Hat.L:0.00} m, {Hat.Parcalar.Count} parça ({Hat.Parcalar.Count(q => q.Yay)} yay){(Hat.Kapali ? ", kapalı" : ", açık")}"));
            }
            else
            {
                Hat = HatYap(parapet.OrderByDescending(p => p.Vertices.Count).First());
                Okunanlar.Add(FormattableString.Invariant($"Parapet hattı (eksen): boy {Hat.L:0.00} m, {Hat.Parcalar.Count} parça ({Hat.Parcalar.Count(q => q.Yay)} yay){(Hat.Kapali ? ", kapalı" : ", açık")}"));
                if (parapet.Count >= 2) Uyarilar.Add("PARAPET katmanındaki çizgilerin köşe sayıları farklı; en çok köşeli çizgi eksen alındı.");
            }

            // babalar: hat eksenine yakın (≤ 0,6 m) kapalı dörtgenler
            foreach (var p in dortgen)
            {
                var pt = p.Vertices.Select(v => (X: v.Location.X * b, Y: v.Location.Y * b)).ToList();
                double cx = pt.Average(q => q.X), cy = pt.Average(q => q.Y);
                var iz = Hat.Izdusum(cx, cy);
                if (iz.D > 0.6) continue;
                double e1 = Math.Sqrt(Math.Pow(pt[1].X - pt[0].X, 2) + Math.Pow(pt[1].Y - pt[0].Y, 2)), e2 = Math.Sqrt(Math.Pow(pt[2].X - pt[1].X, 2) + Math.Pow(pt[2].Y - pt[1].Y, 2));
                if (e1 < 0.1 || e2 < 0.1 || e1 > 2 || e2 > 2) continue;
                var t = Hat.Nokta(iz.S);
                // kenarlardan hatta paralel olanı "boy"
                double ux = (pt[1].X - pt[0].X) / e1, uy = (pt[1].Y - pt[0].Y) / e1;
                bool e1Paralel = Math.Abs(ux * t.Tx + uy * t.Ty) > 0.7;
                double boy = e1Paralel ? e1 : e2, gen = e1Paralel ? e2 : e1;
                Babalar.Add(new Baba(cx, cy, gen, boy, iz.S, Math.Atan2(t.Ty, t.Tx)));
            }
            Babalar = Babalar.OrderBy(q => q.S).ToList();
            if (Babalar.Count < 2) throw new InvalidOperationException("Parapet hattı üzerinde en az iki baba (kapalı dörtgen) bulunamadı.");
            Okunanlar.Add(FormattableString.Invariant($"Babalar: {Babalar.Count} adet, {Babalar[0].Gen * 100:0}×{Babalar[0].Boy * 100:0} cm; aralıklar {Babalar.Zip(Babalar.Skip(1), (x, y) => y.S - x.S).Min():0.00}–{Babalar.Zip(Babalar.Skip(1), (x, y) => y.S - x.S).Max():0.00} m"));
            foreach (var q in Babalar.Where(q => Math.Abs(q.Gen - Babalar[0].Gen) > 0.01 || Math.Abs(q.Boy - Babalar[0].Boy) > 0.01).Take(3))
                Uyarilar.Add(FormattableString.Invariant($"Farklı boyutlu baba: {q.Gen * 100:0}×{q.Boy * 100:0} cm (s = {q.S:0.00} m); hesapta en küçük boyut kullanılır."));

            // kaplama tarafı
            var yazilar = new List<(string M, double X, double Y)>();
            foreach (var e in ents)
            {
                if (e is TextEntity tx) yazilar.Add((tx.Value ?? "", tx.InsertPoint.X * b, tx.InsertPoint.Y * b));
                else if (e is MText mt) yazilar.Add((mt.Value ?? "", mt.InsertPoint.X * b, mt.InsertPoint.Y * b));
            }
            var kap = yazilar.FirstOrDefault(y => y.M.ToUpper(new CultureInfo("tr-TR")).Contains("KAPLAMA"));
            if (kap.M != null)
            {
                var iz = Hat.Izdusum(kap.X, kap.Y);
                KaplamaTaraf = iz.Taraf == 0 ? 1 : iz.Taraf;
                Okunanlar.Add($"Kaplama tarafı: \"{kap.M.Trim()}\" yazısına göre hattın {(KaplamaTaraf > 0 ? "sol" : "sağ")} yanı (ilerleme yönüne göre; hat içine bakan yüz {(Ic(kap.X, kap.Y) ? "kaplama" : "arka")})");
            }
            else Uyarilar.Add("\"KAPLAMA TARAFI\" yazısı bulunamadı; kaplama hattın sol yanında kabul edildi.");

            KesitOku(doc, ents, yazilar);
            return this;
        }

        private bool Ic(double x, double y) => true;

        /// <summary>Kapalı çokgenin "bant genişliği" ≈ 2·Alan / Çevre (ince şeritte şerit genişliği; çizim biriminde, düz kenar kabulü).</summary>
        private static double BantGenislik(LwPolyline p)
        {
            var v = p.Vertices; int n = v.Count; double a = 0, c = 0;
            for (int i = 0; i < n; i++) { var p0 = v[i].Location; var p1 = v[(i + 1) % n].Location; a += p0.X * p1.Y - p1.X * p0.Y; c += Math.Sqrt((p1.X - p0.X) * (p1.X - p0.X) + (p1.Y - p0.Y) * (p1.Y - p0.Y)); }
            return c > 0 ? Math.Abs(a) / c : 0;
        }

        /// <summary>
        /// Kapalı bant (parapetin iki yüzü + iki uç kapağı tek çoklu çizgi): en kısa iki kenar uç kapağıdır; aralarındaki iki yan
        /// karşılıklı köşeleri ortalanarak açık eksen kurulur. Yan köşe sayıları farklıysa false.
        /// </summary>
        private bool BantEkseni(LwPolyline p, double b)
        {
            var v = p.Vertices; int n = v.Count;
            double L(int i) { var a = v[i].Location; var c = v[(i + 1) % n].Location; return Math.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Y - a.Y) * (c.Y - a.Y)); }
            var kisa = Enumerable.Range(0, n).Where(i => Math.Abs(v[i].Bulge) < 1e-9).OrderBy(L).Take(2).OrderBy(i => i).ToList();
            if (kisa.Count < 2) return false;
            int c1 = kisa[0], c2 = kisa[1];
            // yan A: c1+1 … c2 (ileri), yan B: c2+1 … c1 (ileri) ters çevrilir
            var A = new List<(double X, double Y, double B)>(); for (int i = (c1 + 1) % n; ; i = (i + 1) % n) { A.Add((v[i].Location.X, v[i].Location.Y, v[i].Bulge)); if (i == c2) break; }
            var Bf = new List<int>(); for (int i = (c2 + 1) % n; ; i = (i + 1) % n) { Bf.Add(i); if (i == c1) break; }
            if (A.Count != Bf.Count || A.Count < 2) return false;
            // ters yönde: nokta Bf[k] (sondan), kenar bulgesi = −(önceki köşenin ileri bulgesi)
            var B = new List<(double X, double Y, double B)>();
            for (int k = Bf.Count - 1; k >= 0; k--) { int i = Bf[k]; int onceki = k > 0 ? Bf[k - 1] : -1; B.Add((v[i].Location.X, v[i].Location.Y, onceki >= 0 ? -v[onceki].Bulge : 0)); }
            // uç kapakları karşılıklı mı (A[0] ↔ B[0] yakın)
            Hat = new Hat { Kapali = false };
            for (int i = 0; i + 1 < A.Count; i++)
            {
                double x0 = (A[i].X + B[i].X) / 2 * b, y0 = (A[i].Y + B[i].Y) / 2 * b, x1 = (A[i + 1].X + B[i + 1].X) / 2 * b, y1 = (A[i + 1].Y + B[i + 1].Y) / 2 * b;
                double bul = Math.Abs(A[i].B) > 1e-9 ? (A[i].B + B[i].B) / 2 : 0;
                if (Math.Abs(x1 - x0) + Math.Abs(y1 - y0) > 1e-9) Hat.Parcalar.Add(new Hat.Parca(x0, y0, x1, y1, bul));
            }
            return Hat.Parcalar.Count > 0;
        }
        private static double Uz(LwPolyline.Vertex a, LwPolyline.Vertex c) => Math.Sqrt(Math.Pow(a.Location.X - c.Location.X, 2) + Math.Pow(a.Location.Y - c.Location.Y, 2));

        /// <summary>Kesit: kot yazısının yanındaki çizim (blok patlatılarak). Baba = taban kotunda oturan kapalı dörtgen; kuşaklar = baba üstündeki küçük kutular; dikme = en yüksek dar kutu.</summary>
        private void KesitOku(CadDocument doc, List<Entity> ents, List<(string M, double X, double Y)> yazilar)
        {
            double b = Birim;
            var kot = yazilar.Select(y => (y.M, y.X, y.Y, V: KotDeger(y.M))).Where(y => !double.IsNaN(y.V)).ToList();
            if (kot.Count == 0) { Uyarilar.Add("Kesitte kot yazısı (ör. +15.00) bulunamadı; kesit değerleri formdan alınır."); return; }
            var k0 = kot[0];
            // kot çizgisi: yazının altındaki KOT CIZGISI yatay çizgilerinden en alçağı (üçgen ucu)
            var kc = ents.OfType<Line>().Where(l => K(l).StartsWith("KOT CIZGI") && Math.Abs(l.StartPoint.Y - l.EndPoint.Y) < 1e-6).Select(l => l.StartPoint.Y * b).Where(y => y <= k0.Y + 0.05 && y >= k0.Y - 0.5).ToList();
            double yKot = kc.Count > 0 ? kc.Min() : k0.Y - 0.03;
            DosemeKot = k0.V;

            // kesit öğeleri: kot noktasından ± 3 m içindeki her şey (bloklar patlatılır), plan hattından uzak olanlar
            var kutular = new List<Kutu>();
            void Topla(Entity e, double dx, double dy, string kat, int derin)
            {
                if (derin > 4) return;
                switch (e)
                {
                    case Insert ins:
                        if (ins.Block == null) return;
                        double ix = ins.InsertPoint.X, iy = ins.InsertPoint.Y;
                        bool olcekli = Math.Abs(ins.XScale - 1) > 1e-6 || Math.Abs(ins.YScale - 1) > 1e-6 || Math.Abs(ins.Rotation) > 1e-6;
                        if (olcekli) { var bb = ins.GetBoundingBox(); kutular.Add(new Kutu((bb.Min.X + dx) * b, (bb.Min.Y + dy) * b, (bb.Max.X + dx) * b, (bb.Max.Y + dy) * b, kat ?? K(ins), false, ins)); return; }
                        if (ins.Block.BlockEntity != null) { ix -= ins.Block.BlockEntity.BasePoint.X; iy -= ins.Block.BlockEntity.BasePoint.Y; }
                        if (derin >= 1) { var bb = ins.GetBoundingBox(); kutular.Add(new Kutu((bb.Min.X + dx) * b, (bb.Min.Y + dy) * b, (bb.Max.X + dx) * b, (bb.Max.Y + dy) * b, K(ins), true, ins)); return; }
                        foreach (var c in ins.Block.Entities) Topla(c, dx + ix, dy + iy, K(c), derin + 1);
                        return;
                    case TextEntity or MText or Hatch: return;
                    default:
                        try
                        {
                            var bb = e.GetBoundingBox(); if (double.IsNaN(bb.Min.X) || double.IsInfinity(bb.Min.X)) return;
                            bool k4 = e is LwPolyline lp && lp.IsClosed && lp.Vertices.Count == 4;
                            kutular.Add(new Kutu((bb.Min.X + dx) * b, (bb.Min.Y + dy) * b, (bb.Max.X + dx) * b, (bb.Max.Y + dy) * b, kat ?? K(e), k4, e));
                        }
                        catch { }
                        return;
                }
            }
            foreach (var e in ents)
            {
                if (K(e).StartsWith("PARAPET") || K(e).StartsWith("KOT")) continue;
                Topla(e, 0, 0, null, 0);
            }
            // kot noktasının sağında / solunda 3 m, üstünde 5 m içindeki kutular; plan babaları hariç
            var yakin = kutular.Where(q => q.Y1 > yKot - 0.6 && q.Y0 < yKot + 5 && q.X1 > k0.X - 4 && q.X0 < k0.X + 4 && q.W < 3 && q.H < 6)
                               .Where(q => !Babalar.Any(bb => Math.Abs(bb.X - (q.X0 + q.X1) / 2) < 0.02 && Math.Abs(bb.Y - (q.Y0 + q.Y1) / 2) < 0.02)).ToList();
            // baba: alt kenarı kot çizgisinde, genişliği 0,2–0,8 m kapalı dörtgen
            var baba = yakin.Where(q => q.Kapali4 && Math.Abs(q.Y0 - yKot) < 0.03 && q.W > 0.15 && q.W < 0.9 && q.H > 0.1 && q.H < 1.5).OrderBy(q => Math.Abs(q.X0 - k0.X)).FirstOrDefault();
            if (baba == null) { Uyarilar.Add("Kesitte kot çizgisine oturan baba dikdörtgeni bulunamadı; kesit değerleri formdan alınır."); return; }
            BabaYukseklik = baba.H; KesitBabaGen = baba.W;
            double y0 = baba.Y1, xa = baba.X0 - 0.3, xb = baba.X1 + 0.3;
            var ust = yakin.Where(q => q.Y1 > y0 + 0.02 && q.X1 > xa && q.X0 < xb && q != baba).ToList();
            if (ust.Count == 0) { Uyarilar.Add("Kesitte baba üstünde öğe bulunamadı."); return; }
            // dikme: baba ortasına yakın, yüksekliği en büyük, genişliği babadan küçük
            var dik = ust.Where(q => q.H > 1.0 && q.W <= baba.W * 1.02 && q.W > 0.03 && (q.X0 + q.X1) / 2 > baba.X0 && (q.X0 + q.X1) / 2 < baba.X1).OrderByDescending(q => q.H).FirstOrDefault();
            if (dik != null) { DikmeBoy = dik.Y1 - y0; KesitDikmeGen = Math.Min(dik.W, baba.W); }
            // kuşaklar: küçük kutular (≤ 15 × 20 cm), dikmenin iki yüzünde; eksen kotu ortaları, aynı kotlar birleştirilir
            var kus = ust.Where(q => q.W < 0.15 && q.H < 0.25 && q.H > 0.02 && q.W > 0.02 && q.Y0 > y0 + 0.02).Select(q => Math.Round(((q.Y0 + q.Y1) / 2 - y0) * 1000) / 1000).ToList();
            foreach (var k in kus.OrderBy(x => x)) if (Kusaklar.Count == 0 || k - Kusaklar[^1] > 0.03) Kusaklar.Add(k);
            // kaplama: ince uzun düşey çizgiler (yükseklik > 1 m)
            var uzun = ust.Where(q => q.H > 1.0 && q.W < 0.03 && q != dik).ToList();
            if (uzun.Count > 0) { KaplamaAlt = uzun.Min(q => q.Y0) - y0; KaplamaUst = uzun.Max(q => q.Y1) - y0; }
            Okunanlar.Add(FormattableString.Invariant($"Kesit: döşeme üstü {Kot(DosemeKot)}, baba {baba.W * 100:0}×{baba.H * 100:0} cm (üst {Kot(DosemeKot + baba.H)}){(dik != null ? $", dikme boyu {DikmeBoy * 100:0} cm" : "")}{(uzun.Count > 0 ? $", kaplama {KaplamaAlt * 100:0}–{KaplamaUst * 100:0} cm" : "")}"));
            if (Kusaklar.Count > 0) Okunanlar.Add("Kuşak eksen kotları (baba üstünden): " + string.Join(", ", Kusaklar.Select(x => (x * 100).ToString("0.#", Inv))) + " cm");
        }

        public static string Kot(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Inv);

        private static double KotDeger(string m)
        {
            var s = (m ?? "").Trim().Replace("±", "").Replace(',', '.').Replace(" ", "");
            if (s.Length < 2 || !(s[0] == '+' || s[0] == '-' || char.IsDigit(s[0]))) return double.NaN;
            return double.TryParse(s, NumberStyles.Float, Inv, out var v) && Math.Abs(v) < 500 && s.Contains('.') ? v : double.NaN;
        }
    }
}
