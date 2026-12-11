using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using NetTopologySuite.Operation.Overlay;
using NetTopologySuite.Operation.OverlayNG;

namespace ST4Yardimci
{
    // AutoCAD'den bağımsız ölçü çekirdeği. Birimler metre, m² ve m³.
    internal sealed class KalipIskeleMetraj
    {
        internal const string Dikmeli = "Dikmeli", Ucgen = "Üçgen payanda", Zemin = "Zemine oturan", Haric = "Kapsam dışı", DarSacak = "Saçak/portafo <0,50 m";
        internal static readonly string[] Turler = { Dikmeli, Ucgen, Zemin, DarSacak, Haric };
        internal sealed class PozTanimi
        {
            internal readonly string No, Aciklama, Aralik, Birim = "m³";
            internal readonly double Alt, Ust;
            internal PozTanimi(string no, string aralik, double alt, double ust)
            { No = no; Aralik = aralik; Aciklama = "Çelik borudan kalıp iskelesi yapılması (" + aralik + " m arası)"; Alt = alt; Ust = ust; }
        }
        // YFK 2026 analizleri, PDF 195–198. Kaynaktaki boşluk/parantez yazımı düzenlenmiştir.
        internal static readonly IReadOnlyList<PozTanimi> Pozlar = Array.AsReadOnly(new[] {
            new PozTanimi("15.185.1005", "0,00-4,00", 0, 4),
            new PozTanimi("15.185.1006", "4,01-6,00", 4.01, 6),
            new PozTanimi("15.185.1007", "6,01-8,00", 6.01, 8),
            new PozTanimi("15.185.1008", "8,01-10,00", 8.01, 10)
        });
        internal sealed class Duzlem
        {
            internal double X, Y, C;
            internal double Z(Coordinate p) => X * p.X + Y * p.Y + C;
            internal Duzlem Eksi(Duzlem p) => new Duzlem { X = X - p.X, Y = Y - p.Y, C = C - p.C };
        }
        internal sealed class Yuzey
        {
            internal int Kat, No;
            internal string Ad, Not = "";
            internal Geometry Alan;
            internal Duzlem Ust, Alt;
            internal bool Merdiven, Kontrol;
        }
        internal sealed class Bolge
        {
            internal string Kimlik, KatAdi, Kaynak, Not = "", Tur = Dikmeli;
            internal int Kat;
            internal Geometry Alan;
            internal Duzlem Tavan, Taban;
            internal double? ElleTaban;
            internal bool Secili = true, Incelendi;
            internal bool Kontrol;
            internal double UcgenBoy, UcgenEn;
            internal double AlanM2 => Alan.Area;
            internal double TavanKot => Tavan.Z(Alan.Centroid.Coordinate);
            internal double? TabanKot => ElleTaban ?? (Taban == null ? (double?)null : Taban.Z(Alan.Centroid.Coordinate));
            internal double? Yukseklik => TabanKot.HasValue ? TavanKot - TabanKot.Value : (double?)null;
            internal double HMin => Taban == null && !ElleTaban.HasValue ? double.NaN : Alan.Coordinates.Min(p => Tavan.Z(p) - (ElleTaban ?? Taban.Z(p)));
            internal double HMax => Taban == null && !ElleTaban.HasValue ? double.NaN : Alan.Coordinates.Max(p => Tavan.Z(p) - (ElleTaban ?? Taban.Z(p)));
            internal string Hata()
            {
                if (!Secili || Tur == Haric || Tur == Zemin) return null;
                if (!Turler.Contains(Tur)) return "Bilinmeyen kurulum türü";
                if (double.IsNaN(UcgenBoy) || double.IsInfinity(UcgenBoy) || double.IsNaN(UcgenEn) || double.IsInfinity(UcgenEn)) return "Üçgen ölçüleri sonlu sayı olmalı";
                if (Kontrol && !Incelendi) return "Özel bölgenin türü ve kotları incelenmeli";
                if (Tur == DarSacak) return UcgenEn > 0 && UcgenEn < 0.5 && Incelendi ? null : "Saçak/portafo çıkması b: 0 < b < 0,50 m olmalı; incelendi seçin";
                if (!Yukseklik.HasValue) return "İskelenin bastığı taban kotu eksik";
                if (HMin <= 0.000001) return "Taban, kalıp alt kotunun altında olmalı";
                if (Tur == Ucgen)
                {
                    if (Math.Abs(HMax - HMin) > 0.0001) return "Üçgen için sabit yükseklikli bölge tanımlayın";
                    if (UcgenBoy <= 0 || UcgenEn <= 0) return "Üçgen boyu L ve yatay eni b gerekli";
                    if (UcgenEn > Yukseklik.Value / 2 + 0.000001) return "Üçgen yatay eni kalıp yüksekliğinin yarısını aşamaz";
                }
                // Ölçü 1: meyilli tavanda vasati irtifa; poz ortalama net yüksekliğe atanır.
                if (Poz(Yukseklik.Value) == null) return "Bu yükseklik için 15.185.1005–1008 kapsamında poz yok";
                return null;
            }
            internal double Hacim => !Secili || Tur == Haric || Tur == Zemin || Tur == DarSacak || Hata() != null ? 0 :
                Tur == Ucgen ? 0.5 * UcgenBoy * UcgenEn * Yukseklik.Value : AlanM2 * Yukseklik.Value;
        }
        internal readonly List<Bolge> Bolgeler = new List<Bolge>();
        internal readonly List<string> Uyarilar = new List<string>();
        internal string Dosya;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly GeometryFactory Gf = new GeometryFactory();
        private static readonly PrecisionModel Pm = new PrecisionModel(10000);
        internal static string Poz(double h)
        {
            if (double.IsNaN(h) || double.IsInfinity(h) || h <= 0) return null;
            // YFK 2026'da 10 m üstü kalıp iskelesi pozu yok; kullanıcı kararı (06.12.2026): 10 m'yi aşan kurulum 8,01–10,00 m pozuna yazılır.
            if (h > 10 + 1e-8) return Pozlar[Pozlar.Count - 1].No;
            // Tarif cm hassasiyetinde; aradaki 4.00<h<4.01 vb. boşlukları düşük poza yuvarlama.
            return Pozlar.FirstOrDefault(p => h >= p.Alt - 1e-8 && h <= p.Ust + 1e-8)?.No;
        }
        private static double D(string s)
        {
            if (!double.TryParse(s.Trim(), NumberStyles.Float, Inv, out double v) || double.IsNaN(v) || double.IsInfinity(v))
                throw new FormatException("ST4 sayısal alanı okunamadı: " + s);
            return v;
        }
        private static double V(string[] f, int i) => i < f.Length && f[i].Trim().Length > 0 ? D(f[i]) : 0;
        private static int I(string[] f, int i) => checked((int)Math.Round(V(f, i)));
        private static Geometry Op(Geometry a, Geometry b, SpatialFunction fn)
        {
            Geometry Hazirla(Geometry g)
            {
                if (g is GeometryCollection && !(g is MultiPolygon) && g.Dimension == Dimension.Surface)
                    g = Gf.CreateMultiPolygon(Parcalar(g).Cast<Polygon>().ToArray());
                return g.IsValid ? g : GeometryFixer.Fix(g);
            }
            var sonuc = OverlayNG.Overlay(Hazirla(a), Hazirla(b), fn, Pm);
            if (a.Dimension == Dimension.Surface && b.Dimension == Dimension.Surface && !(sonuc is Polygon) && !(sonuc is MultiPolygon))
                return Gf.CreateMultiPolygon(Parcalar(sonuc).Cast<Polygon>().ToArray());
            return sonuc;
        }
        private static Geometry Kesis(Geometry a, Geometry b) => Op(a, b, SpatialFunction.Intersection);
        private static Geometry Fark(Geometry a, Geometry b) => Op(a, b, SpatialFunction.Difference);
        private static Geometry Birles(Geometry a, Geometry b) => Op(a, b, SpatialFunction.Union);
        private static Geometry Poligon(IEnumerable<Coordinate> pts)
        {
            var p = pts.ToList();
            if (p.Count < 3) throw new FormatException("Döşeme çokgeninin köşeleri eksik");
            p.Add(p[0].Copy());
            var g = Gf.CreatePolygon(p.ToArray());
            if (!g.IsValid || g.Area < 0.000001) throw new FormatException("Geçersiz / sıfır alanlı ST4 çokgeni");
            return g;
        }
        private sealed class Aks
        {
            internal double A, B, C;
        }
        private static Coordinate Kes(Dictionary<int, Aks> aks, int a, int b)
        {
            if (!aks.TryGetValue(a, out var x) || !aks.TryGetValue(b, out var y)) throw new FormatException("Eksik aks: " + a + "/" + b);
            double d = x.A * y.B - y.A * x.B;
            if (Math.Abs(d) < 1e-10) throw new FormatException("Paralel sınır aksları: " + a + "/" + b);
            return new Coordinate((x.C * y.B - y.C * x.B) / d, (x.A * y.C - y.A * x.C) / d);
        }
        private static Geometry Dortgen(Dictionary<int, Aks> aks, int[] ids)
        {
            if (ids.Length != 4 || ids.Any(x => !aks.ContainsKey(x))) throw new FormatException("Dört sınır aksı gerekli");
            foreach (var q in new[] { new[] { 0, 1, 2, 3 }, new[] { 0, 2, 1, 3 }, new[] { 0, 3, 1, 2 } })
            {
                try { return Poligon(new[] { Kes(aks, ids[q[0]], ids[q[2]]), Kes(aks, ids[q[1]], ids[q[2]]), Kes(aks, ids[q[1]], ids[q[3]]), Kes(aks, ids[q[0]], ids[q[3]]) }); }
                catch (FormatException) { }
            }
            throw new FormatException("Döşeme sınır aksları bir çokgen oluşturmuyor");
        }
        private static IEnumerable<Geometry> Parcalar(Geometry g)
        {
            if (g is Polygon p) { if (p.Area > 0.000001) yield return p; }
            else if (g is GeometryCollection)
                for (int i = 0; i < g.NumGeometries; i++) foreach (var x in Parcalar(g.GetGeometryN(i))) yield return x;
        }
        internal static KalipIskeleMetraj Oku(string dosya, string metin)
        {
            var r = new KalipIskeleMetraj { Dosya = dosya };
            string[] l = metin.Replace("\0", "").Replace("\r", "").Split('\n');
            if (l.Length < 6 || !l[0].StartsWith("STA4CAD VER.", StringComparison.OrdinalIgnoreCase)) throw new FormatException("STA4CAD ST4 başlığı bulunamadı");
            var bolumler = new Dictionary<string, List<string[]>>(StringComparer.OrdinalIgnoreCase);
            List<string[]> cur = null;
            bool hikaye = false;
            foreach (string s0 in l)
            {
                string s = s0.Trim();
                if (s.StartsWith("/"))
                {
                    int end = s.IndexOf('/', 1);
                    cur = null;
                    if (end > 1) bolumler[s.Substring(0, end + 1)] = cur = new List<string[]>();
                    hikaye = end > 1 && string.Equals(s.Substring(0, end + 1), "/Story/", StringComparison.OrdinalIgnoreCase);
                }
                // /Story/ üçlü kayıttır (ad, kısa ad, kot); ad satırı boş olabilir (ör. temel kat), atlanırsa kayıtlar kayar.
                else if (cur != null && (s.Length > 0 || hikaye)) cur.Add(s.Split(','));
            }
            List<string[]> B(string key) => bolumler.TryGetValue(key, out var b) ? b : new List<string[]>();
            var hdr = l[4].Split(',');
            int nx = I(hdr, 0), slabStep = I(hdr, 2), beamStep = I(hdr, 3), colStep = I(hdr, 4);
            if (nx < 1 || (slabStep != 100 && slabStep != 1000) || (beamStep != 100 && beamStep != 1000) || (colStep != 100 && colStep != 1000))
                throw new FormatException("ST4 aks / kat anahtarları desteklenmiyor");
            var aks = new Dictionary<int, Aks>();
            var ar = B("/Axis data/");
            for (int i = 0; i < ar.Count; i++)
                aks[i < nx ? 1001 + i : 2001 + i - nx] = i < nx ? new Aks { A = 1, B = -V(ar[i], 0), C = V(ar[i], 1) } : new Aks { A = -V(ar[i], 0), B = 1, C = V(ar[i], 1) };
            var katlar = new Dictionary<int, (string ad, double kot)>();
            var story = B("/Story/");
            for (int i = 0; i + 2 < story.Count; i += 3) katlar[I(story[i + 2], 1)] = (string.Join(",", story[i]), V(story[i + 2], 0));
            if (katlar.Count == 0) throw new FormatException("Kat kotları bulunamadı");
            var yuzeyler = new List<Yuzey>();
            var dr = B("/Floors Data/");
            for (int i = 0; i < dr.Count; i += 2)
            {
                var f = dr[i]; int no = I(f, 0); if (no <= 0) continue;
                int kat = no / slabStep;
                if (f.Length < 25 || !katlar.TryGetValue(kat, out var k)) throw new FormatException("Döşeme / kat kaydı eksik: " + no);
                double t = V(f, 1) / 100;
                if (t <= 0) throw new FormatException("Döşeme kalınlığı sıfır: " + no);
                Geometry p = Dortgen(aks, new[] { I(f, 8), I(f, 9), I(f, 10), I(f, 11) });
                var z = new Duzlem { C = k.kot + V(f, 15) / 100 };
                int egim = I(f, 14), merdiven = I(f, 24);
                double cos = 1;
                // Alan 4 döşeme tipi/çalışma doğrultusudur (0–6); 1/2 normal tek doğrultulu plaklarda da yaygın.
                // Kalıp altı her tipte üst − toplam kalınlıktır; yalnız dişli/kaset adayları (≥3) not alır.
                // Kullanıcı kararı (06.12.2026): merdiven kolu/sahanlık ortalama yükseklikle dikmeli hesaplanır.
                // Kol ST4'te eğimli döşemedir (alan 5 üst uç, alan 15 alt uç, alan 14 yön); düzlem ağırlık merkezinde ortalama verir.
                bool kontrol = false;
                string not = merdiven != 0 ? "Merdiven / sahanlık; ortalama kalıp altı" : I(f, 4) >= 3 ? "Dişli / kaset adayı döşeme; kalıp alt kotu üst − toplam kalınlık alındı" : "";
                if (egim != 0 && egim < 10 && (egim < 1 || egim > 4))
                {
                    // Yönü çözülemeyen eğim kodu (ör. 5: merdiven dönüş sahanlığı, köşeden köşeye iner).
                    // Kullanıcı kararıyla merdivende zaten ortalama yükseklik alınır: iki uç kotunun ortalaması yatay düzlem.
                    z = new Duzlem { C = k.kot + (V(f, 5) + V(f, 15)) / 200 };
                    not = (not.Length > 0 ? not + "; " : "") + "Eğim kodu " + egim + " çözülemedi; uç kotları ortalaması alındı";
                }
                else if (egim != 0)
                {
                    double angle;
                    if (egim >= 10) angle = (egim - 10) / 10.0 * Math.PI / 180;
                    else angle = new[] { 0, Math.PI / 2, -Math.PI / 2, Math.PI, 0 }[egim];
                    double dx = Math.Cos(angle), dy = Math.Sin(angle);
                    double smin = p.Coordinates.Min(c => dx * c.X + dy * c.Y), smax = p.Coordinates.Max(c => dx * c.X + dy * c.Y);
                    if (smax - smin < 0.00001) throw new FormatException("Eğim açıklığı sıfır: " + no);
                    double hi = k.kot + V(f, 5) / 100, grad = (z.C - hi) / (smax - smin);
                    z = new Duzlem { X = grad * dx, Y = grad * dy, C = hi - grad * smin };
                    cos = 1 / Math.Sqrt(1 + grad * grad);
                }
                yuzeyler.Add(new Yuzey { Kat = kat, No = no, Ad = no.ToString(Inv), Alan = p, Ust = z,
                    Alt = new Duzlem { X = z.X, Y = z.Y, C = z.C - t / cos }, Merdiven = merdiven == 1, Kontrol = kontrol, Not = not });
            }
            if (yuzeyler.Count == 0) throw new FormatException("Hesaplanabilir döşeme kaydı bulunamadı");
            if (yuzeyler.GroupBy(s => s.No).Any(g => g.Count() > 1)) throw new FormatException("ST4 içinde tekrarlanan döşeme kimliği var");
            var orijinal = yuzeyler.Select(s => new Yuzey { Kat = s.Kat, No = s.No, Alan = s.Alan, Ust = s.Ust, Alt = s.Alt, Merdiven = s.Merdiven, Kontrol = s.Kontrol }).ToList();
            // Kiriş bantları alanı tamamlar; kiriş betonunu düşerek net kalıp alanı hesaplanmaz.
            var kr = B("/Beams Data/");
            var beamBands = new List<(int kat, Geometry p)>();
            for (int i = 0; i < kr.Count; i += 3)
            {
                var f = kr[i]; int no = I(f, 0); if (no <= 0) continue;
                int kat = no / beamStep;
                if (!katlar.TryGetValue(kat, out var k)) throw new FormatException("Kiriş katı bulunamadı: " + no);
                if (Math.Abs(V(f, 15)) > 0.000001) throw new FormatException("Yaylı kirişli ST4: yay geometrisi henüz desteklenmiyor (" + no + ")");
                var a = Kes(aks, I(f, 4), I(f, 5)); var b = Kes(aks, I(f, 4), I(f, 6));
                // Plan ID'nin yön normalizasyonu: Y aksı üzerinde +x, X aksı üzerinde +y (model y yukarı).
                bool xYon = I(f, 4) >= 2000;
                if (xYon ? b.X < a.X : b.Y < a.Y) { var swap = a; a = b; b = swap; }
                double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy), w = V(f, 1) / 100;
                if (len < 0.000001 || w <= 0) throw new FormatException("Kiriş bandı geçersiz: " + no);
                double px = dy / len, py = -dx / len;
                int off = I(f, 7);
                double u = off == 0 ? w / 2 : off == -1 ? 0 : off == 1 ? w : off > 1 ? -off / 1000.0 + w : -off / 1000.0;
                double v = u - w;
                var p = Poligon(new[] { new Coordinate(a.X + px * u, a.Y + py * u), new Coordinate(b.X + px * u, b.Y + py * u), new Coordinate(b.X + px * v, b.Y + py * v), new Coordinate(a.X + px * v, a.Y + py * v) });
                beamBands.Add((kat, p));
                var adaylar = yuzeyler.Where(s => s.Kat == kat && !s.Merdiven && s.Alan.Distance(p) < 0.0001 &&
                    Math.Abs(s.Ust.Z(p.Centroid.Coordinate) - (k.kot + (V(f, 11) + V(f, 12)) / 200)) < 0.05).OrderBy(s => s.No).ToList();
                Geometry kalan = p;
                foreach (var s in adaylar)
                {
                    // Sadece döşemenin yanında bulunan bant; ayrı kotlu döşemeye körlemesine taşınmaz.
                    var yakin = Kesis(kalan, s.Alan.Buffer(w + 0.0001));
                    if (yakin.Area <= 0.000001) continue;
                    s.Alan = Birles(s.Alan, yakin); kalan = Fark(kalan, yakin);
                }
                if (kalan.Area > 0.01)
                    r.Uyarilar.Add("Kiriş " + no + ": döşemeyle eşleşmeyen " + kalan.Area.ToString("0.00", Inv) + " m² bant; bağımsız iskele genişliği idarece belirlenmeli");
            }
            // Kolon/perde izleri döşemeye bitişikse zarfı tamamlar; bağımsız kolonlar için ek hacim yok.
            var ca = B("/Column axis data/"); var cr = B("/Columns Data/");
            for (int i = 0; i + 1 < cr.Count; i += 3)
            {
                var f = cr[i]; int no = I(f, 0); if (no <= 0) continue;
                int kat = no / colStep, yerel = no % colStep - 1;
                if (yerel < 0 || yerel >= ca.Count) throw new FormatException("Kolon aks kaydı eksik: " + no);
                var q = ca[yerel]; var o = Kes(aks, I(q, 1), I(q, 2));
                double w = V(f, 1) / 100, h = V(f, 2) / 100;
                if (w <= 0 || h <= 0) continue;
                double Merkez(double c, double kod, double boy) => kod == 0 ? c : kod == -1 ? c + boy / 2 : kod == 1 ? c - boy / 2 : kod < 0 ? c + kod / 1000 + boy / 2 : c + kod / 1000 - boy / 2;
                double cx = Merkez(o.X, V(q, 3), w), cy = Merkez(o.Y, V(q, 4), h), a = -V(q, 6) * Math.PI / 180;
                var pts = new List<Coordinate>();
                int cnt = I(q, 0) == 2 ? 48 : 4;
                for (int j = 0; j < cnt; j++)
                {
                    double x = cnt == 4 ? new[] { -w / 2, w / 2, w / 2, -w / 2 }[j] : Math.Max(w, h) / 2 * Math.Cos(j * Math.PI * 2 / cnt);
                    double y = cnt == 4 ? new[] { -h / 2, -h / 2, h / 2, h / 2 }[j] : Math.Max(w, h) / 2 * Math.Sin(j * Math.PI * 2 / cnt);
                    pts.Add(new Coordinate(cx + x * Math.Cos(a) - y * Math.Sin(a), cy + x * Math.Sin(a) + y * Math.Cos(a)));
                }
                var p = Poligon(pts);
                var s0 = yuzeyler.FirstOrDefault(s => s.Kat == kat && !s.Merdiven && s.Alan.Distance(p) < 0.0001);
                if (s0 != null) s0.Alan = Birles(s0.Alan, p);
            }
            var kesitler = B("/Polygon section/").Where(f => f.Length >= 3).GroupBy(f => I(f, 2)).ToDictionary(g => g.Key, g => g.ToList());
            var pc = B("/Polygon columns/");
            for (int i = 0; i + 1 < pc.Count; i += 2)
            {
                var f = pc[i]; int no = I(f, 0); if (no <= 0) continue;
                int kat = no / colStep, yerel = no % colStep - 1;
                if (yerel < 0 || yerel >= ca.Count || !kesitler.TryGetValue(I(f, 1), out var kesit)) throw new FormatException("Poligon kolon kesiti / aksı eksik: " + no);
                var q = ca[yerel]; var o = Kes(aks, I(q, 1), I(q, 2)); double a = -V(q, 6) * Math.PI / 180;
                var p = Poligon(kesit.Select(v => new Coordinate(o.X + (V(v, 0) * Math.Cos(a) - V(v, 1) * Math.Sin(a)) / 100,
                    o.Y + (V(v, 0) * Math.Sin(a) + V(v, 1) * Math.Cos(a)) / 100)));
                var s0 = yuzeyler.FirstOrDefault(s => s.Kat == kat && !s.Merdiven && s.Alan.Distance(p) < 0.0001);
                if (s0 != null) s0.Alan = Birles(s0.Alan, p);
            }
            // Altlık adayları: gerçek döşeme üstleri ve radye üstleri. Bina taban kotu otomatik zemin değildir.
            // Kontrol bayrağı kalıp *altı* belirsizliğidir; döşeme üstü yine gerçek tabandır. Altlık dışı yalnız merdiven/sahanlık:
            // aksi halde üst kat bir alt kata kadar ölçülür (çift yükseklik, yanlış poz).
            // Merdiven/sahanlık da altlıktır: merdiven boşluğu üstündeki döşeme temele kadar (ör. 19–30 m) ölçülmez.
            var merdivenler = new HashSet<int>(yuzeyler.Where(s => s.Not.StartsWith("Merdiven", StringComparison.Ordinal)).Select(s => s.No));
            var altlik = yuzeyler.ToList();
            var rad = B("/Slab foundations/");
            for (int i = 0; i < rad.Count; i++)
            {
                var f = rad[i];
                // PL1 gibi ad satırı + veri + ikinci kot satırı; 30,0,0,0,0 sonlandırıcısı temel değildir.
                if (f.Length < 6 || !double.TryParse(f[0], NumberStyles.Float, Inv, out double kalinlik) || kalinlik <= 0) continue;
                int[] ids = { I(f, 1), I(f, 2), I(f, 3), I(f, 4) };
                if (ids.Any(id => id == 0)) continue;
                var p = Dortgen(aks, new[] { I(f, 1), I(f, 2), I(f, 3), I(f, 4) });
                altlik.Add(new Yuzey { Kat = -1, No = -i - 1, Ad = "Radye", Alan = p, Ust = new Duzlem { C = V(f, 5) + V(f, 0) / 100 } });
                i++;
            }
            // Kullanıcı kuralı (06.12.2026): subasman (kat 0 = temel üstü ya da adı SUBASMAN olan kat) döşemesine iskele yazılmaz;
            // döşemesi üst katın tabanıdır. İlk kat, altında döşeme/radye yoksa temel üstüne (kat 0 kotu) kadar ölçülür.
            var trk = new CultureInfo("tr-TR");
            bool Subasman(int kat) => kat == 0 || katlar[kat].ad.ToUpper(trk).Replace(" ", "").Replace(".", "").Contains("SUBASMAN");
            Yuzey temelUstu = katlar.TryGetValue(0, out var k0)
                ? new Yuzey { Kat = -2, No = int.MinValue, Ad = "Temel üstü", Ust = new Duzlem { C = k0.kot } }
                : null;
            int ilkKat = yuzeyler.Where(s => !Subasman(s.Kat)).Select(s => s.Kat).DefaultIfEmpty(int.MaxValue).Min();
            int sayac = 0;
            foreach (var s in yuzeyler.OrderBy(s => s.Kat).ThenBy(s => s.No))
            {
                if (Subasman(s.Kat)) continue;
                int bas = r.Bolgeler.Count;
                // Aynı kattaki çakışan ST4 panelleri ikinci kez sayılmaz; kotu farklı örtüşme incelenir.
                Geometry kalan = s.Alan;
                foreach (var once in yuzeyler.Where(t => t.Kat == s.Kat && t.No < s.No))
                {
                    var ort = Kesis(kalan, once.Alan);
                    if (ort.Area <= 0.000001) continue;
                    var hamS = orijinal.First(x => x.No == s.No);
                    var hamO = orijinal.First(x => x.No == once.No);
                    if (Kesis(hamS.Alan, hamO.Alan).Area > 0.01 && Math.Abs(s.Alt.Z(ort.Centroid.Coordinate) - once.Alt.Z(ort.Centroid.Coordinate)) > 0.01)
                    { s.Not += " / Aynı katta üst üste farklı kotlu paneller"; } // kendi kalıp altıyla ayrıca sayılır (kullanıcı: eksik bırakma)
                    else kalan = Fark(kalan, once.Alan);
                }
                if (kalan.Area < 0.000001) continue;
                var aday = altlik.Where(t => t.Kat < s.Kat && t.No != s.No && t.Alan.EnvelopeInternal.Intersects(kalan.EnvelopeInternal))
                    .Where(t => kalan.Coordinates.All(p => t.Ust.Z(p) < s.Alt.Z(p) - 0.000001)).OrderByDescending(t => t.Ust.Z(kalan.Centroid.Coordinate)).ToList();
                void Ekle(Geometry p, Yuzey taban)
                {
                    foreach (var parca in Parcalar(p))
                    {
                        bool konsol = false;
                        // Tek/iki kenarı taşıyıcıya değen panel: konsol adayını yalnız kullanıcı sınıflandırır.
                        var raw = orijinal.First(x => x.No == s.No);
                        var cc = raw.Alan.Coordinates;
                        int destek = 0;
                        for (int j = 0; j + 1 < cc.Length; j++)
                        {
                            var edge = Gf.CreateLineString(new[] { cc[j], cc[j + 1] });
                            var yakinBantlar = beamBands.Where(b => b.kat == s.Kat && edge.Distance(b.p) < 0.0001).Select(b => b.p).ToList();
                            if (yakinBantlar.Count > 0 && Kesis(edge, yakinBantlar.Aggregate(Birles).Buffer(0.001)).Length > edge.Length * 0.5) destek++;
                        }
                        konsol = destek > 0 && destek <= 2;
                        bool uzak = taban == null || (s.Kat > ilkKat && (taban.Kat < 0 || taban.Kat < s.Kat - 1));
                        var bolge = new Bolge { Kimlik = "B" + (++sayac).ToString("000", Inv), Kat = s.Kat, KatAdi = katlar[s.Kat].ad,
                            Kaynak = "D" + s.No, Alan = parca, Tavan = s.Alt, Taban = taban?.Ust,
                            // Saçak/konsol adayı bir alt kattaki döşemeye oturuyorsa dikmeli hesaplanır (üçgen formdan seçilir).
                            // Kat atlayıp temele/çok alttaki döşemeye iniyorsa (üst kat balkonu) kurulum kararı ister.
                            Kontrol = s.Kontrol, Not = s.Not + (konsol ? (uzak && taban != null ? " / Üst kat saçak-konsol: üçgen payanda" : " / Saçak-konsol adayı: dikmeli sayıldı; üçgen / kapsam dışı ise formdan seçin") : "") +
                                (taban == null ? " / Modelde altlık yok; gerçek taban kotunu girin" : ReferenceEquals(taban, temelUstu) ? " / Taban: temel üstü" :
                                 merdivenler.Contains(taban.No) ? " / Taban: merdiven/sahanlık" : "") };
                        // Kullanıcı kararı (06.12.2026): altında taban bulunmayan bölge zemine oturan sayılır, iskele yazılmaz.
                        if (taban == null) { bolge.Tur = Haric; bolge.Incelendi = true; }
                        // Üst kat saçak/konsolu (alt katta döşeme yok): üçgen payanda, H = alt kat kotundan kalıp altına, L = uzun kenar,
                        // b = min(çıkma derinliği, H/2) (Not 2 sınırı). Eğimli tavanda üçgen kurulmaz, dikmeli kalır.
                        else if (konsol && uzak && Math.Abs(s.Alt.X) < 1e-9 && Math.Abs(s.Alt.Y) < 1e-9)
                        {
                            var altKat = katlar.Keys.Where(k => k < s.Kat).DefaultIfEmpty(int.MinValue).Max();
                            double h = altKat == int.MinValue ? 0 : s.Alt.C - katlar[altKat].kot;
                            var mrr = (Polygon)new NetTopologySuite.Algorithm.MinimumDiameter(parca).GetMinimumRectangle();
                            var rc = mrr.ExteriorRing.Coordinates;
                            double e1 = rc[0].Distance(rc[1]), e2 = rc[1].Distance(rc[2]);
                            double L = Math.Max(e1, e2), d = Math.Min(e1, e2);
                            if (h > 0.01 && L > 0.01 && d > 0.01)
                            {
                                bolge.Tur = Ucgen; bolge.UcgenBoy = Math.Round(L, 3); bolge.UcgenEn = Math.Round(Math.Min(d, h / 2), 3);
                                bolge.ElleTaban = s.Alt.C - h; bolge.Incelendi = true;
                            }
                        }
                        r.Bolgeler.Add(bolge);
                    }
                }
                foreach (var t in aday)
                {
                    var p = Kesis(kalan, t.Alan);
                    if (p.Area < 0.000001) continue;
                    // Eğimli altlıklar birbirini kesse de ağırlık merkezinde en yüksek altlık (sıralama) esas alınır.
                    Ekle(p, t);
                    kalan = Fark(kalan, t.Alan);
                    if (kalan.Area < 0.000001) break;
                }
                if (kalan.Area > 0.000001)
                    Ekle(kalan, temelUstu != null && kalan.Coordinates.All(p => temelUstu.Ust.Z(p) < s.Alt.Z(p) - 0.000001) ? temelUstu : null);
                // 40 cm'den dar şerit parçası (kiriş bandı/kaçıklık artığı) alt döşemeye oturmuyor diye temele kadar ölçülmez;
                // aynı döşemenin bitişik en büyük parçasına katılır ve onun tabanını alır.
                var parcalar = r.Bolgeler.Skip(bas).ToList();
                foreach (var b in parcalar.Where(x => x.Alan.Length > 0 && 2 * x.Alan.Area / x.Alan.Length < 0.40).OrderBy(x => x.Alan.Area).ToList())
                {
                    var komsu = parcalar.Where(x => !ReferenceEquals(x, b) && r.Bolgeler.Contains(x) && x.Alan.Distance(b.Alan) < 0.001 && 2 * x.Alan.Area / x.Alan.Length >= 0.40)
                        .OrderByDescending(x => x.Alan.Area).FirstOrDefault();
                    if (komsu == null) continue;
                    komsu.Alan = Birles(komsu.Alan, b.Alan);
                    r.Bolgeler.Remove(b);
                }
            }
            // Kendi döşemesinde geniş komşusu olmayan dar şerit (ör. 10 cm'lik ST4 döşemesi) kat atlayıp temele inmez:
            // aynı kattaki bitişik en büyük dikmeli bölgenin tabanını alır.
            foreach (var b in r.Bolgeler.Where(x => x.Tur == Dikmeli && x.Alan.Length > 0 && 2 * x.Alan.Area / x.Alan.Length < 0.40).ToList())
            {
                var komsu = r.Bolgeler.Where(x => !ReferenceEquals(x, b) && x.Kat == b.Kat && x.Tur == Dikmeli && x.Taban != null &&
                        2 * x.Alan.Area / x.Alan.Length >= 0.40 && x.Alan.Distance(b.Alan) < 0.001)
                    .OrderByDescending(x => x.Alan.Area).FirstOrDefault();
                if (komsu == null || (b.TabanKot.HasValue && komsu.TabanKot.HasValue && b.TabanKot.Value >= komsu.TabanKot.Value - 0.01)) continue;
                if (komsu.Taban.Z(b.Alan.Centroid.Coordinate) >= b.Tavan.Z(b.Alan.Centroid.Coordinate) - 0.01) continue;
                b.Taban = komsu.Taban; b.ElleTaban = null;
            }
            // Aynı kaynak, tavan ve taban düzlemindeki parçalar tek düzenlenebilir bölgedir.
            // Alt kattaki panel sayısı tablo satırı sayısını artırmaz; farklı kotlar ayrı kalır.
            string PlaneKey(Duzlem z) => z == null ? "?" : z.X.ToString("R", Inv) + "," + z.Y.ToString("R", Inv) + "," + z.C.ToString("R", Inv);
            var birlesmis = new List<Bolge>();
            foreach (var g in r.Bolgeler.GroupBy(b => b.Kat + "|" + b.Kaynak + "|" + PlaneKey(b.Tavan) + "|" + PlaneKey(b.Taban) + "|" + b.Kontrol + "|" + b.Not))
            {
                var b = g.First(); b.Alan = g.Select(x => x.Alan).Aggregate(Birles); birlesmis.Add(b);
            }
            r.Bolgeler.Clear();
            foreach (var b in birlesmis) { b.Kimlik = "B" + (r.Bolgeler.Count + 1).ToString("000", Inv); r.Bolgeler.Add(b); }
            var tekUyari = r.Uyarilar.Distinct().ToList(); r.Uyarilar.Clear(); r.Uyarilar.AddRange(tekUyari);
            return r;
        }
    }
}
