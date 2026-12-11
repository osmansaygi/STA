using System.Globalization;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;

namespace CelikMerdiven
{
    public readonly record struct P2(double X, double Y)
    {
        public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Y + b.Y);
        public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Y - b.Y);
        public static P2 operator *(P2 a, double k) => new(a.X * k, a.Y * k);
        public double Boy => Math.Sqrt(X * X + Y * Y);
        public P2 Birim { get { double l = Boy; return l < 1e-12 ? new P2(0, 0) : new P2(X / l, Y / l); } }
        public P2 Dik => new(-Y, X);
        public static double Nokta(P2 a, P2 b) => a.X * b.X + a.Y * b.Y;
        public static double Capraz(P2 a, P2 b) => a.X * b.Y - a.Y * b.X;
        public double Uzaklik(P2 b) => (this - b).Boy;
    }

    public readonly record struct P3(double X, double Y, double Z)
    {
        public static P3 operator +(P3 a, P3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator *(P3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
        public double Boy => Math.Sqrt(X * X + Y * Y + Z * Z);
        public P2 Plan => new(X, Y);
    }

    public sealed record Seg(P2 A, P2 B)
    {
        public double Boy => A.Uzaklik(B);
        public P2 Yon => (B - A).Birim;
        public P2 Orta => (A + B) * 0.5;
        public P2 Nokta(double t) => A + (B - A) * t;

        /// <summary>Noktanın doğru parçasına en yakın noktası: parametre (0–1) ve uzaklık.</summary>
        public (double T, double D) Yakin(P2 p)
        {
            var d = B - A; double l2 = P2.Nokta(d, d);
            double t = l2 < 1e-18 ? 0 : Math.Clamp(P2.Nokta(p - A, d) / l2, 0, 1);
            return (t, p.Uzaklik(Nokta(t)));
        }

        /// <summary>İki doğru parçasının kesişimi (tol: uç taşma payı, m). Paralelse null.</summary>
        public (double T, double U)? Kesisim(Seg o, double tol = 0)
        {
            var r = B - A; var s = o.B - o.A;
            double c = P2.Capraz(r, s);
            if (Math.Abs(c) < 1e-9 * Math.Max(1e-9, r.Boy * s.Boy)) return null;
            double t = P2.Capraz(o.A - A, s) / c, u = P2.Capraz(o.A - A, r) / c;
            double et = tol / Math.Max(r.Boy, 1e-9), eu = tol / Math.Max(s.Boy, 1e-9);
            if (t < -et || t > 1 + et || u < -eu || u > 1 + eu) return null;
            return (Math.Clamp(t, 0, 1), Math.Clamp(u, 0, 1));
        }
    }

    /// <summary>Altlıktaki merdiven dışı öğe (betonarme kiriş, kolon, yazı…): plan görünüşünde zemin olarak çizilir.</summary>
    public sealed record ArkaPlan(string Katman, P2[] Noktalar, bool Kapali, string Yazi = null, double YaziH = 0);

    /// <summary>
    /// Kullanıcının hazırladığı merdiven altlık planı. Katmanlar (" (BEYKENT)" eki olsa da olmasa da):
    /// MERDIVEN = kontur + basamak (rıht) çizgileri; MERDIVEN KIRIS = çelik kiriş / limon eksenleri; MERDIVEN KOLON = kolon yerleri (daire);
    /// MERDIVEN MESNET = betona mesnet noktaları (daire); MERDIVEN YAZI = çıkış yolu (başlangıcında daire, sonunda ok).
    /// Koordinatlar metreye çevrilir; orijin merdivenin sol alt köşesidir.
    /// </summary>
    public enum Simetri { Yok, SagSol, AltUst }

    public sealed class Altlik
    {
        public string Yol = "";
        public double Birim = 0.01;                    // çizim birimi → m
        public P2 Orijin;                              // çizim koordinatında (çizim birimi)
        public List<Seg> Merdiven = new();
        public List<Seg> Kirisler = new();
        public List<P2> Kolonlar = new();
        public List<P2> Mesnetler = new();
        public List<P2> YolNoktalari = new();
        public List<ArkaPlan> Arka = new();
        public List<string> Uyarilar = new();
        public string BetonKirisAdi = "";
        /// <summary>Pahtan çevrilen radyuslu köşeler: köşe noktası (pahsız kesişim) ve yay noktaları (sırayla).</summary>
        public List<(P2 Kose, P2[] Yay)> Yaylar = new();
        /// <summary>MERDIVEN katmanındaki çoklu çizgiler (kontur), model koordinatında (en az 3 köşe).</summary>
        public List<P2[]> Konturlar = new();

        /// <summary>
        /// Planın simetriği (altlık DWG değişmez): 1 = sağ–sol (düşey eksene göre), 2 = alt–üst (yatay eksene göre).
        /// Merdiven ve kiriş çizgilerinin kapladığı alanın ortasından aynalanır; çıkış yönü korunur. Yazıların yalnız yeri aynalanır.
        /// </summary>
        public Altlik Aynala(Simetri s)
        {
            if (s == Simetri.Yok) return this;
            var nokta = Merdiven.SelectMany(q => new[] { q.A, q.B }).Concat(Kirisler.SelectMany(q => new[] { q.A, q.B })).ToList();
            double gx = nokta.Max(p => p.X), gy = nokta.Max(p => p.Y);   // orijin merdivenin sol alt köşesi: alan 0..gx, 0..gy
            bool x = s == Simetri.SagSol;
            P2 M(P2 p) => x ? new P2(gx - p.X, p.Y) : new P2(p.X, gy - p.Y);
            Seg S(Seg q) => new(M(q.A), M(q.B));
            return new Altlik
            {
                Yol = Yol, Birim = Birim, Orijin = Orijin, BetonKirisAdi = BetonKirisAdi,
                Merdiven = Merdiven.Select(S).ToList(), Kirisler = Kirisler.Select(S).ToList(), Konturlar = Konturlar.Select(k => k.Select(M).ToArray()).ToList(),
                Kolonlar = Kolonlar.Select(M).ToList(), Mesnetler = Mesnetler.Select(M).ToList(), YolNoktalari = YolNoktalari.Select(M).ToList(),
                Arka = Arka.Select(o =>
                {
                    if (o.Yazi == null) return o with { Noktalar = o.Noktalar.Select(M).ToArray() };
                    // sola yaslı yazı: aynada yazı yine soldan okunur, başlangıcı yazı boyu kadar kaydırılır
                    var p = M(o.Noktalar[0]); double w = o.Yazi.Length * o.YaziH * 0.6;
                    return o with { Noktalar = new[] { x ? new P2(p.X - w, p.Y) : new P2(p.X, p.Y - o.YaziH) } };
                }).ToList(),
                Uyarilar = new List<string>(Uyarilar) { x ? "Plan sağ–sol simetriği alınarak hesaplanmış ve çizilmiştir." : "Plan alt–üst simetriği alınarak hesaplanmış ve çizilmiştir." },
            };
        }

        /// <summary>Listeleri ayrı kopya (önbellekteki altlık değişmesin).</summary>
        public Altlik Kopya() => new Altlik { Yaylar = new(Yaylar), Konturlar = new(Konturlar), Yol = Yol, Birim = Birim, Orijin = Orijin, BetonKirisAdi = BetonKirisAdi, Merdiven = new(Merdiven), Kirisler = new(Kirisler), Kolonlar = new(Kolonlar), Mesnetler = new(Mesnetler), YolNoktalari = new(YolNoktalari), Arka = new(Arka), Uyarilar = new(Uyarilar) };

        private static string Ad(string katman)
        {
            string s = (katman ?? "").ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C');
            int i = s.IndexOf('(');
            if (i > 0) s = s[..i];
            return string.Join(" ", s.Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries));
        }

        public static Altlik Oku(string yol)
        {
            // dosya AutoCAD'de açıkken de okunabilsin: geçici kopya
            string gecici = Path.Combine(Path.GetTempPath(), "celikmerdiven_" + Guid.NewGuid().ToString("N") + ".dwg");
            CadDocument doc;
            try
            {
                using (var kaynak = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var hedef = File.Create(gecici)) kaynak.CopyTo(hedef);
                doc = DwgReader.Read(gecici);
            }
            finally { try { File.Delete(gecici); } catch { } }

            var a = new Altlik { Yol = yol };
            var mer = new List<(P2, P2)>(); var kir = new List<(P2, P2)>(); var kol = new List<P2>(); var mes = new List<P2>();
            var yolCok = new List<List<P2>>(); var yolDaire = new List<P2>(); var yolOk = new List<P2>(); var yolCizgi = new List<(P2, P2)>();
            var arka = new List<ArkaPlan>(); var kontur = new List<List<P2>>();
            static P2 Q(CSMath.XYZ v) => new(v.X, v.Y);
            static List<P2> Cok(LwPolyline p) => p.Vertices.Select(v => new P2(v.Location.X, v.Location.Y)).ToList();
            foreach (var e in doc.ModelSpace.Entities)
            {
                string k = Ad(e.Layer?.Name);
                switch (k)
                {
                    case "MERDIVEN":
                        if (e is Line l) mer.Add((Q(l.StartPoint), Q(l.EndPoint)));
                        else if (e is LwPolyline p) { var n = Cok(p); for (int i = 0; i + 1 < n.Count; i++) mer.Add((n[i], n[i + 1])); if (p.IsClosed && n.Count > 2) mer.Add((n[^1], n[0])); if (n.Count > 2 && !p.IsClosed) kontur.Add(n); }
                        break;
                    case "MERDIVEN KIRIS":
                        if (e is Line l2) kir.Add((Q(l2.StartPoint), Q(l2.EndPoint)));
                        else if (e is LwPolyline p2) { var n = Cok(p2); for (int i = 0; i + 1 < n.Count; i++) kir.Add((n[i], n[i + 1])); if (p2.IsClosed && n.Count > 2) kir.Add((n[^1], n[0])); }
                        break;
                    case "MERDIVEN KOLON":
                        if (e is Circle c) kol.Add(Q(c.Center));
                        else if (e is LwPolyline p3 && p3.Vertices.Count > 2) { var n = Cok(p3); kol.Add(new P2(n.Average(v => v.X), n.Average(v => v.Y))); }
                        else if (e is Insert ins) kol.Add(Q(ins.InsertPoint));
                        break;
                    case "MERDIVEN MESNET":
                        if (e is Circle c2) mes.Add(Q(c2.Center));
                        else if (e is LwPolyline p4 && p4.Vertices.Count > 2) { var n = Cok(p4); mes.Add(new P2(n.Average(v => v.X), n.Average(v => v.Y))); }
                        else if (e is Insert ins2) mes.Add(Q(ins2.InsertPoint));
                        break;
                    case "MERDIVEN YAZI":
                        if (e is LwPolyline py) { var n = Cok(py); if (py.IsClosed && n.Count <= 4) yolOk.Add(new P2(n.Average(v => v.X), n.Average(v => v.Y))); else if (n.Count >= 2) yolCok.Add(n); }
                        else if (e is Line ly) yolCizgi.Add((Q(ly.StartPoint), Q(ly.EndPoint)));
                        else if (e is Circle cy) yolDaire.Add(Q(cy.Center));
                        break;
                    default:
                        if (e is Line la) arka.Add(new ArkaPlan(k, new[] { Q(la.StartPoint), Q(la.EndPoint) }, false));
                        else if (e is LwPolyline pa) arka.Add(new ArkaPlan(k, Cok(pa).ToArray(), pa.IsClosed));
                        else if (e is TextEntity t && !string.IsNullOrWhiteSpace(t.Value)) arka.Add(new ArkaPlan(k, new[] { Q(t.InsertPoint) }, false, t.Value.Trim(), t.Height));
                        else if (e is MText mt && !string.IsNullOrWhiteSpace(mt.Value)) arka.Add(new ArkaPlan(k, new[] { Q(mt.InsertPoint) }, false, mt.Value.Trim(), mt.Height));
                        break;
                }
            }
            if (mer.Count == 0) throw new InvalidOperationException("Çizimde MERDIVEN katmanında çizgi bulunamadı. Basamak çizgileri ve kontur \"MERDIVEN\" (veya \"MERDIVEN (BEYKENT)\") katmanında olmalıdır.");
            if (kir.Count == 0) throw new InvalidOperationException("Çizimde MERDIVEN KIRIS katmanında kiriş / limon ekseni bulunamadı.");

            // çıkış yolu: çoklu çizgi yoksa tek tek çizgiler uç uca dizilir
            if (yolCok.Count == 0 && yolCizgi.Count > 0)
            {
                var kalan = new List<(P2, P2)>(yolCizgi);
                var z = new List<P2> { kalan[0].Item1, kalan[0].Item2 }; kalan.RemoveAt(0);
                bool eklendi = true;
                while (eklendi && kalan.Count > 0)
                {
                    eklendi = false;
                    for (int i = 0; i < kalan.Count; i++)
                    {
                        var (p, q) = kalan[i];
                        double tol = 1e-6 * Math.Max(1, z[0].Boy);
                        if (z[^1].Uzaklik(p) < tol + 0.5) z.Add(q); else if (z[^1].Uzaklik(q) < tol + 0.5) z.Add(p);
                        else if (z[0].Uzaklik(q) < tol + 0.5) z.Insert(0, p); else if (z[0].Uzaklik(p) < tol + 0.5) z.Insert(0, q);
                        else continue;
                        kalan.RemoveAt(i); eklendi = true; break;
                    }
                }
                yolCok.Add(z);
            }
            if (yolCok.Count == 0) throw new InvalidOperationException("Çizimde MERDIVEN YAZI katmanında çıkış yolu (çıkış okunun çizgisi) bulunamadı.");
            static double Uz(List<P2> n) { double s = 0; for (int i = 0; i + 1 < n.Count; i++) s += n[i].Uzaklik(n[i + 1]); return s; }
            var yolN = yolCok.OrderByDescending(Uz).First();

            // birim: merdiven boyutundan (cm çizimde yüzlerce, m çizimde birkaç birim)
            double gen = Math.Max(mer.Max(s => Math.Max(s.Item1.X, s.Item2.X)) - mer.Min(s => Math.Min(s.Item1.X, s.Item2.X)),
                                  mer.Max(s => Math.Max(s.Item1.Y, s.Item2.Y)) - mer.Min(s => Math.Min(s.Item1.Y, s.Item2.Y)));
            a.Birim = gen > 5000 ? 0.001 : gen > 50 ? 0.01 : 1.0;
            double b = a.Birim;

            // yön: başlangıç dairesi ya da uçtaki ok
            double yak = 0.40 / b;
            bool tersCevir = false;
            if (yolDaire.Count > 0)
            {
                double d0 = yolDaire.Min(c => c.Uzaklik(yolN[0])), d1 = yolDaire.Min(c => c.Uzaklik(yolN[^1]));
                if (d1 < d0 && d1 < yak) tersCevir = true;
            }
            else if (yolOk.Count > 0)
            {
                double d0 = yolOk.Min(c => c.Uzaklik(yolN[0])), d1 = yolOk.Min(c => c.Uzaklik(yolN[^1]));
                if (d0 < d1 && d0 < yak) tersCevir = true;
            }
            else a.Uyarilar.Add("Çıkış yolunun başlangıç dairesi / oku bulunamadı: çizgi çizildiği yönde çıkış kabul edildi.");
            if (tersCevir) yolN.Reverse();

            double x0 = Math.Min(mer.Min(s => Math.Min(s.Item1.X, s.Item2.X)), kir.Min(s => Math.Min(s.Item1.X, s.Item2.X)));
            double y0 = Math.Min(mer.Min(s => Math.Min(s.Item1.Y, s.Item2.Y)), kir.Min(s => Math.Min(s.Item1.Y, s.Item2.Y)));
            a.Orijin = new P2(x0, y0);
            P2 M(P2 p) => new((p.X - x0) * b, (p.Y - y0) * b);
            a.Merdiven = mer.Where(s => s.Item1.Uzaklik(s.Item2) * b > 1e-4).Select(s => new Seg(M(s.Item1), M(s.Item2))).ToList();
            a.Kirisler = kir.Where(s => s.Item1.Uzaklik(s.Item2) * b > 1e-3).Select(s => new Seg(M(s.Item1), M(s.Item2))).ToList();
            a.Kolonlar = kol.Select(M).ToList();
            a.Mesnetler = mes.Select(M).ToList();
            a.Konturlar = kontur.Select(k => k.Select(M).ToArray()).ToList();
            a.YolNoktalari = yolN.Select(M).ToList();
            // arka plan: merdiven çevresindeki (3 m) öğeler
            double mx1 = a.Merdiven.Max(s => Math.Max(s.A.X, s.B.X)), my1 = a.Merdiven.Max(s => Math.Max(s.A.Y, s.B.Y));
            foreach (var o in arka)
            {
                var n = o.Noktalar.Select(M).ToArray();
                if (n.Any(p => p.X > -3 && p.X < mx1 + 3 && p.Y > -3 && p.Y < my1 + 3)) a.Arka.Add(o with { Noktalar = n, YaziH = o.YaziH * b });
            }
            // betonarme kiriş adı: mesnet noktasına en yakın, boyutlu ("(30/60)") kiriş yazısı
            var kYazi = a.Arka.Where(o => o.Yazi != null && o.Katman.Contains("KIRIS") && o.Noktalar.Length > 0).ToList();
            double Uzak(ArkaPlan o) => a.Mesnetler.Count == 0 ? 0 : a.Mesnetler.Min(p => p.Uzaklik(o.Noktalar[0]));
            a.BetonKirisAdi = kYazi.OrderBy(o => o.Yazi.Contains('(') ? 0 : 1).ThenBy(Uzak).Select(o => o.Yazi).FirstOrDefault() ?? "";
            if (a.Kolonlar.Count == 0 && a.Mesnetler.Count == 0) a.Uyarilar.Add("MERDIVEN KOLON ve MERDIVEN MESNET katmanlarında nokta yok: merdiven yalnız alt döşemeye oturan uçlarından mesnetlenir.");
            return a;
        }

        /// <summary>Mesnet alınan betonarme kirişin boyutu (m): "KZ-05 (30/60)" yazısından; yoksa 0,30 × 0,60.</summary>
        public (double B, double H) BetonKirisBoyut()
        {
            var s = BetonKirisAdi ?? ""; int i = s.IndexOf('('), j = s.IndexOf(')');
            if (i >= 0 && j > i)
            {
                var q = s[(i + 1)..j].Split('/', 'x', 'X');
                if (q.Length == 2 && double.TryParse(q[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var b) && double.TryParse(q[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var hh) && b > 5 && hh > 5) return (b / 100, hh / 100);
            }
            return (0.30, 0.60);
        }

        /// <summary>Noktanın içinde kaldığı betonarme kiriş bandı (KIRIS katmanında karşılıklı iki paralel çizgi, 15–100 cm aralıklı).</summary>
        public sealed record KirisBant(P2 Normal, double C1, double C2, double B, double H, string Ad)
        {
            /// <summary>Bant genişliği (m) içinde, normal yönünde: C1 noktadan 1. yüze (−normal), C2 2. yüze (+normal) uzaklık.</summary>
            public double Gen => C1 + C2;
        }

        public KirisBant KirisBandi(P2 p)
        {
            var cz = Arka.Where(o => o.Yazi == null && o.Katman == "KIRIS").SelectMany(o =>
            {
                var r = new List<Seg>();
                for (int i = 0; i + 1 < o.Noktalar.Length; i++) r.Add(new Seg(o.Noktalar[i], o.Noktalar[i + 1]));
                if (o.Kapali && o.Noktalar.Length > 2) r.Add(new Seg(o.Noktalar[^1], o.Noktalar[0]));
                return r;
            }).Where(s => s.Boy > 0.05).ToList();
            KirisBant en = null;
            foreach (var s in cz)
            {
                var nrm = s.Yon.Dik; double t = P2.Nokta(p - s.A, s.Yon);
                if (t < -0.02 || t > s.Boy + 0.02) continue;
                double d1 = P2.Nokta(p - s.A, nrm);
                foreach (var o in cz)
                {
                    if (o == s || Math.Abs(P2.Capraz(o.Yon, s.Yon)) > 0.02) continue;
                    double tp = P2.Nokta(p - o.A, o.Yon);
                    if (tp < -0.02 || tp > o.Boy + 0.02) continue;
                    double d2 = P2.Nokta(p - o.A, nrm);
                    if (Math.Sign(d1) == Math.Sign(d2) || Math.Abs(d1 - d2) < 0.15 || Math.Abs(d1 - d2) > 1.0) continue;
                    double c1 = Math.Abs(d1), c2 = Math.Abs(d2); var n = d1 > 0 ? nrm : nrm * -1;   // n: 1. yüzden noktaya
                    if (en != null && en.Gen <= c1 + c2) continue;
                    // boyut: en yakın "(b/h)" yazısı
                    var yz = Arka.Where(q => q.Yazi != null && q.Katman.Contains("KIRIS") && q.Yazi.Contains('(')).OrderBy(q => q.Noktalar[0].Uzaklik(p)).FirstOrDefault();
                    double hh = 0.60; string ad = "";
                    if (yz != null)
                    {
                        ad = yz.Yazi; int i = ad.IndexOf('('), j = ad.IndexOf(')');
                        var q = i >= 0 && j > i ? ad[(i + 1)..j].Split('/', 'x', 'X') : Array.Empty<string>();
                        if (q.Length == 2 && double.TryParse(q[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var hv) && hv > 5) hh = hv / 100;
                    }
                    en = new KirisBant(n, c1, c2, c1 + c2, hh, ad);
                }
            }
            return en;
        }

        /// <summary>Merdiven konturundaki 45° eşit kollu pahları (komşu iki kenar dik) radyuslu köşeye (8 parçalı yay) çevirir.</summary>
        public Altlik PahlariYayYap()
        {
            var a = Kopya(); var sil = new HashSet<Seg>(); var ek = new List<Seg>();
            foreach (var s in Merdiven)
            {
                var d = s.Yon; if (Math.Abs(Math.Abs(d.X) - Math.Abs(d.Y)) > 0.02) continue;     // 45°
                Seg Komsu(P2 u) => Merdiven.FirstOrDefault(o => o != s && (o.A.Uzaklik(u) < 1e-4 || o.B.Uzaklik(u) < 1e-4));
                var k1 = Komsu(s.A); var k2 = Komsu(s.B);
                if (k1 == null || k2 == null || Math.Abs(P2.Nokta(k1.Yon, k2.Yon)) > 0.02) continue;   // komşular birbirine dik
                double r = s.Boy / Math.Sqrt(2);
                if (k1.Boy < r * 0.9 || k2.Boy < r * 0.9) continue;
                // köşe: komşu doğruların kesişimi; yay merkezi O = A + B − köşe
                var u1 = k1.A.Uzaklik(s.A) < 1e-4 ? k1.B : k1.A; var u2 = k2.A.Uzaklik(s.B) < 1e-4 ? k2.B : k2.A;
                var y1 = (s.A - u1).Birim; var y2 = (s.B - u2).Birim;
                var kose = s.A + y1 * r; var o = s.A + s.B - kose;
                double a1 = Math.Atan2(s.A.Y - o.Y, s.A.X - o.X), a2 = Math.Atan2(s.B.Y - o.Y, s.B.X - o.X), da = a2 - a1;
                while (da > Math.PI) da -= 2 * Math.PI; while (da < -Math.PI) da += 2 * Math.PI;
                var prv = s.A;
                for (int i = 1; i <= 8; i++) { double t = a1 + da * i / 8; var q = i == 8 ? s.B : new P2(o.X + r * Math.Cos(t), o.Y + r * Math.Sin(t)); ek.Add(new Seg(prv, q)); prv = q; }
                a.Yaylar.Add((kose, new[] { s.A }.Concat(ek.Skip(ek.Count - 8).Select(q => q.B)).ToArray()));
                sil.Add(s);
            }
            if (sil.Count == 0) return this;
            a.Merdiven = Merdiven.Where(s => !sil.Contains(s)).Concat(ek).ToList();
            return a;
        }

        public static string N(double v, int d = 2) => v.ToString("0." + new string('0', d), CultureInfo.GetCultureInfo("tr-TR"));
    }
}
