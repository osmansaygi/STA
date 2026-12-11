using System.Globalization;
using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;

namespace CelikPrefabrik
{
    /// <summary>Duvardaki boşluk: duvar başlangıcından S0–S1 (mm), döşemeden Alt–Ust (mm). Kapı / geçitte Alt = 0.</summary>
    public sealed class Bosluk
    {
        public double S0, S1, Alt, Ust; public bool Kapi; public string Kaynak = "";
        public double Gen => S1 - S0;
        public double Yuk => Ust - Alt;
    }

    /// <summary>
    /// Mimariden okunan düz duvar (eksenlere paralel). Yerel koordinat mm; Yatay: x boyunca. F0 &lt; F1 duvarın iki yüzü (dik koordinat),
    /// A0 &lt; A1 boyuna uçlar. Dis: dış duvar; DisYon: dış yüzün dik eksendeki yönü (+1 / −1).
    /// </summary>
    public sealed class MimariDuvar
    {
        public bool Yatay, Dis; public int DisYon;
        public double F0, F1, A0, A1;
        public List<Bosluk> Bosluklar = new();
        public double Kalinlik => F1 - F0;
        public double Boy => A1 - A0;
        public double Eksen => (F0 + F1) / 2;
    }

    public sealed record MimariYazi(double X, double Y, string Metin, string Katman);

    /// <summary>
    /// Mimari kat planından duvar ve boşluk okuma. Duvar katmanındaki çizgiler 5 mm'lik ızgaraya işlenir; çizgilerle çevrili ince (≤ 45 cm)
    /// kapalı bölgeler duvar kütlesi sayılır (pencereler dahil), kütledeki kesintiler kapı / geçit boşluğudur. Pencereler duvar içindeki
    /// kısa doğrama çizgilerinden, ölçüleri plandaki "genişlik x yükseklik" yazılarından alınır.
    /// </summary>
    public sealed partial class MimariPlan
    {
        public List<MimariDuvar> Duvarlar = new();
        public List<(double X1, double Y1, double X2, double Y2)> Cizgiler = new();   // altlık (mm, yerel)
        public List<MimariYazi> Yazilar = new();
        public List<string> Okunanlar = new(), Uyarilar = new();
        public double Gen, Boy;                 // dış duvar dış yüzleri arası (mm)
        public double BirimMm = 10;             // çizim birimi → mm
        public double OrjX, OrjY;               // yerel orijinin çizim koordinatı
        public int PlanAdedi;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private sealed record Seg(double X1, double Y1, double X2, double Y2, string Katman, bool Yay);

        internal static IEnumerable<(Entity E, Func<XYZ, XYZ> T)> Duzle(IEnumerable<Entity> es, Func<XYZ, XYZ> tf, int derinlik = 0)
        {
            foreach (var e in es)
            {
                if (e is Insert ins && derinlik < 6 && ins.Block != null)
                {
                    var bp = ins.Block.BlockEntity.BasePoint; double sx = ins.XScale, sy = ins.YScale, r = ins.Rotation; var ip = ins.InsertPoint;
                    double c = Math.Cos(r), s = Math.Sin(r);
                    Func<XYZ, XYZ> f2 = p => { double x = (p.X - bp.X) * sx, y = (p.Y - bp.Y) * sy; return tf(new XYZ(ip.X + x * c - y * s, ip.Y + x * s + y * c, 0)); };
                    foreach (var x in Duzle(ins.Block.Entities, f2, derinlik + 1)) if (x.E is not AttributeDefinition) yield return x;
                    // blok nitelikleri (kot bloklarındaki "+4.85" gibi değerler) — konumları bloğun bulunduğu uzayda
                    foreach (var at in ins.Attributes) if (!at.IsInvisible && !string.IsNullOrWhiteSpace(at.Value)) yield return (at, tf);
                }
                else yield return (e, tf);
            }
        }

        internal static CadDocument Ac(string yol)
        {
            // AutoCAD'de açık dosya kilitli olabilir: paylaşımlı aç, belleğe al
            using var fs = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var ms = new MemoryStream(); fs.CopyTo(ms); ms.Position = 0;
            using var r = new DwgReader(ms);
            return r.Read();
        }

        internal static string Duz(string m)
        {
            if (string.IsNullOrEmpty(m)) return "";
            string s = Regex.Replace(m, @"\\S([^;^/#]*)[\^/#]([^;]*);", "$1");
            s = Regex.Replace(s, @"\\[fFHhWwQqTtCcAapP][^;\\]*;", "");
            s = Regex.Replace(s, @"\\A\d;?", "");
            s = Regex.Replace(s, @"\\[PpNn~]", " ");
            s = Regex.Replace(s, @"\\[LlOoKk]", "");
            s = s.Replace("{", "").Replace("}", "").Replace("%%u", "").Replace("%%U", "");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        public static MimariPlan Oku(string yol, string duvarKatmani, int planNo = 0)
        {
            var p = new MimariPlan();
            var doc = Ac(yol);
            var rx = new Regex(string.IsNullOrWhiteSpace(duvarKatmani) ? "duvar|wall" : duvarKatmani, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var segler = new List<Seg>(); var yazilar = new List<MimariYazi>(); var dikdortgen = new List<(double X0, double Y0, double X1, double Y1)>(); var kapiYay = new List<(double Cx, double Cy, double Ax, double Ay, double Bx, double By)>(); var isaretBosluk = new List<(double X0, double Y0, double X1, double Y1)>(); var rxKapiK = new Regex("kap[ıi]|door", RegexOptions.IgnoreCase);
            foreach (var (e, t) in Duzle(doc.Entities, q => q))
            {
                string ly = e.Layer?.Name ?? "";
                void S(XYZ a, XYZ b, bool yay = false) { var u = t(a); var v = t(b); if (Math.Abs(u.X - v.X) + Math.Abs(u.Y - v.Y) > 1e-9) segler.Add(new Seg(u.X, u.Y, v.X, v.Y, ly, yay)); }
                switch (e)
                {
                    case Line l: S(l.StartPoint, l.EndPoint); break;
                    case LwPolyline pl:
                        {
                            var v = pl.Vertices.Select(x => new XYZ(x.Location.X, x.Location.Y, 0)).ToList();
                            for (int i = 0; i + 1 < v.Count; i++) S(v[i], v[i + 1], Math.Abs(pl.Vertices[i].Bulge) > 1e-9);
                            if (pl.IsClosed && v.Count > 2) S(v[^1], v[0], Math.Abs(pl.Vertices[^1].Bulge) > 1e-9);
                            // eksenlere paralel kapalı dikdörtgen (görünüşlerde kapı / pencere kasası)
                            var tv = v.Select(q => t(q)).ToList(); if (tv.Count == 5 && Math.Abs(tv[0].X - tv[4].X) + Math.Abs(tv[0].Y - tv[4].Y) < 1e-6) tv.RemoveAt(4);
                            if (tv.Count == 4 && (pl.IsClosed || true) && pl.Vertices.All(q => Math.Abs(q.Bulge) < 1e-9) && Enumerable.Range(0, 4).All(i => Math.Abs(tv[i].X - tv[(i + 1) % 4].X) < 1e-6 || Math.Abs(tv[i].Y - tv[(i + 1) % 4].Y) < 1e-6))
                                dikdortgen.Add((tv.Min(q => q.X), tv.Min(q => q.Y), tv.Max(q => q.X), tv.Max(q => q.Y)));
                            if (tv.Count == 4 && ly.Equals("CIZGI (BEYKENT)", StringComparison.OrdinalIgnoreCase)) isaretBosluk.Add((tv.Min(q => q.X), tv.Min(q => q.Y), tv.Max(q => q.X), tv.Max(q => q.Y)));
                        }
                        break;
                    case Arc a:
                        {
                            { double sw = a.EndAngle - a.StartAngle; while (sw < 0) sw += 2 * Math.PI; if (Math.Abs(sw - Math.PI / 2) < 0.2 && (rxKapiK.IsMatch(ly) || ly == "0")) { var cc = t(a.Center); var pa = t(new XYZ(a.Center.X + a.Radius * Math.Cos(a.StartAngle), a.Center.Y + a.Radius * Math.Sin(a.StartAngle), 0)); var pb = t(new XYZ(a.Center.X + a.Radius * Math.Cos(a.EndAngle), a.Center.Y + a.Radius * Math.Sin(a.EndAngle), 0)); kapiYay.Add((cc.X, cc.Y, pa.X, pa.Y, pb.X, pb.Y)); } }
                            double s0 = a.StartAngle, s1 = a.EndAngle; if (s1 < s0) s1 += 2 * Math.PI; XYZ pr = default;
                            for (int i = 0; i <= 12; i++) { double an = s0 + (s1 - s0) * i / 12; var q = new XYZ(a.Center.X + a.Radius * Math.Cos(an), a.Center.Y + a.Radius * Math.Sin(an), 0); if (i > 0) S(pr, q, true); pr = q; }
                        }
                        break;
                    case TextEntity te: { var q = t(te.InsertPoint); yazilar.Add(new MimariYazi(q.X, q.Y, Duz(te.Value), ly)); } break;
                    case MText mt: { var q = t(mt.InsertPoint); yazilar.Add(new MimariYazi(q.X, q.Y, Duz(mt.Value), ly)); } break;
                }
            }
            // işaretli plan: KOLON (BEYKENT) katmanındaki kapalı oda sınırları ve dış hat duvar çizgisi yerine geçer
            bool isaretli = segler.Count(s => s.Katman.Equals("KOLON (BEYKENT)", StringComparison.OrdinalIgnoreCase)) >= 8 && isaretBosluk.Count > 0;
            if (isaretli) rx = new Regex(@"^KOLON \(BEYKENT\)$", RegexOptions.IgnoreCase);
            var duvarSeg = segler.Where(s => !s.Yay && rx.IsMatch(s.Katman) && !Regex.IsMatch(s.Katman, "tarama|hatch", RegexOptions.IgnoreCase)).ToList();
            if (duvarSeg.Count < 8) throw new InvalidOperationException($"Duvar katmanı bulunamadı (\"{rx}\" ile eşleşen katmanda çizgi yok). Formdaki \"Duvar katmanı\" alanına mimarideki duvar katmanının adını yazın.");

            // ---- plan kümeleri: duvar çizgileri 2,5 m'lik gözlerde birleştirilir, en büyük küme (ya da seçilen) alınır
            double goz = Kume(duvarSeg, out var kumeler);
            p.PlanAdedi = kumeler.Count;
            var secim = kumeler[Math.Clamp(planNo, 0, kumeler.Count - 1)];
            double bx0 = secim.Min(s => Math.Min(s.X1, s.X2)), bx1 = secim.Max(s => Math.Max(s.X1, s.X2)), by0 = secim.Min(s => Math.Min(s.Y1, s.Y2)), by1 = secim.Max(s => Math.Max(s.Y1, s.Y2));
            // birim: bina 3–80 m arasında olmalı
            double buyuk = Math.Max(bx1 - bx0, by1 - by0);
            p.BirimMm = buyuk > 6000 ? 1 : buyuk > 60 ? 10 : 1000;
            double b = p.BirimMm / 10;                      // çizim birimi → cm
            p.Okunanlar.Add($"Mimari: {kumeler.Count} plan kümesi; seçilen küme {(bx1 - bx0) * b / 100:0.00} × {(by1 - by0) * b / 100:0.00} m, çizim birimi {(p.BirimMm == 10 ? "cm" : p.BirimMm == 1 ? "mm" : "m")}.");

            // ---- ızgara (5 mm): duvar çizgileri engel
            const double hucre = 0.5; double pay = 60;      // cm
            double gx0 = bx0 * b - pay, gy0 = by0 * b - pay;
            int W = (int)Math.Ceiling(((bx1 - bx0) * b + 2 * pay) / hucre) + 2, H = (int)Math.Ceiling(((by1 - by0) * b + 2 * pay) / hucre) + 2;
            if ((long)W * H > 60_000_000) throw new InvalidOperationException("Plan çok büyük (ızgara sınırı aşıldı); duvar katmanını ya da plan seçimini kontrol edin.");
            var engel = new bool[W * H];
            int IX(double xcm) => (int)Math.Round((xcm - gx0) / hucre); int IY(double ycm) => (int)Math.Round((ycm - gy0) / hucre);
            void Isle(Seg s)
            {
                int x1 = IX(s.X1 * b), y1 = IY(s.Y1 * b), x2 = IX(s.X2 * b), y2 = IY(s.Y2 * b);
                int dx = Math.Abs(x2 - x1), dy = Math.Abs(y2 - y1), sx = x1 < x2 ? 1 : -1, sy = y1 < y2 ? 1 : -1, err = dx - dy;
                while (true)
                {
                    if (x1 >= 0 && x1 < W && y1 >= 0 && y1 < H) engel[y1 * W + x1] = true;
                    if (x1 == x2 && y1 == y2) break;
                    int e2 = 2 * err;
                    if (e2 > -dy && e2 < dx) { err -= dy; x1 += sx; if (x1 >= 0 && x1 < W && y1 >= 0 && y1 < H) engel[y1 * W + x1] = true; err += dx; y1 += sy; }   // köşegen adımda sızıntı olmasın
                    else if (e2 > -dy) { err -= dy; x1 += sx; }
                    else { err += dx; y1 += sy; }
                }
            }
            foreach (var s in secim) Isle(s);
            // duvar yüzü bazen kapı / pencere katmanında (kasa ile birleşik) çizilir: o katmanın uzun, eksenlere paralel çizgileri de sınırdır
            var rxKP = new Regex(Environment.GetEnvironmentVariable("PRF_EKKATMAN") ?? "kap[ıi]|pencere|door|window|do[ğg]rama|^alan$", RegexOptions.IgnoreCase);
            if (!isaretli)
            foreach (var s in segler.Where(s => !s.Yay && !rx.IsMatch(s.Katman) && rxKP.IsMatch(s.Katman) && (Math.Abs(s.X1 - s.X2) < 1e-6 * (1 + Math.Abs(s.X1)) || Math.Abs(s.Y1 - s.Y2) < 1e-6 * (1 + Math.Abs(s.Y1)))
                     && Math.Sqrt((s.X1 - s.X2) * (s.X1 - s.X2) + (s.Y1 - s.Y2) * (s.Y1 - s.Y2)) * b >= 6
                     && Math.Min(s.X1, s.X2) >= bx0 - 1 && Math.Max(s.X1, s.X2) <= bx1 + 1 && Math.Min(s.Y1, s.Y2) >= by0 - 1 && Math.Max(s.Y1, s.Y2) <= by1 + 1)) Isle(s);
            // ---- bölgeler: engelsiz hücrelerin bağlı bileşenleri; ince (her hücrede en küçük koşu ≤ 45 cm) kapalı bölge = kütle
            int Tmax = (int)(45 / hucre);
            var hx = new ushort[W * H]; var vy = new ushort[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W;)
                {
                    if (engel[y * W + x]) { x++; continue; }
                    int x2 = x; while (x2 < W && !engel[y * W + x2]) x2++;
                    ushort l = (ushort)Math.Min(x2 - x, 60000); for (int i = x; i < x2; i++) hx[y * W + i] = l; x = x2;
                }
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H;)
                {
                    if (engel[y * W + x]) { y++; continue; }
                    int y2 = y; while (y2 < H && !engel[y2 * W + x]) y2++;
                    ushort l = (ushort)Math.Min(y2 - y, 60000); for (int i = y; i < y2; i++) vy[i * W + x] = l; y = y2;
                }
            var bil = new int[W * H]; var kutle = new bool[W * H]; var kuyruk = new int[W * H]; int no = 0;
            for (int i0 = 0; i0 < W * H; i0++)
            {
                if (engel[i0] || bil[i0] != 0) continue;
                no++; int bas = 0, son = 0; kuyruk[son++] = i0; bil[i0] = no; int ince = 0; bool kenar = false;
                while (bas < son)
                {
                    int c = kuyruk[bas++], cx = c % W, cy = c / W;
                    if (Math.Min(hx[c], vy[c]) <= Tmax) ince++;
                    if (cx == 0 || cy == 0 || cx == W - 1 || cy == H - 1) kenar = true;
                    if (cx > 0 && !engel[c - 1] && bil[c - 1] == 0) { bil[c - 1] = no; kuyruk[son++] = c - 1; }
                    if (cx < W - 1 && !engel[c + 1] && bil[c + 1] == 0) { bil[c + 1] = no; kuyruk[son++] = c + 1; }
                    if (cy > 0 && !engel[c - W] && bil[c - W] == 0) { bil[c - W] = no; kuyruk[son++] = c - W; }
                    if (cy < H - 1 && !engel[c + W] && bil[c + W] == 0) { bil[c + W] = no; kuyruk[son++] = c + W; }
                }
                if (!kenar && ince >= 0.7 * son) for (int i = 0; i < son; i++) kutle[kuyruk[i]] = true;
            }
            // engel hücreleri: komşusu kütle ise kütle
            var M = (bool[])kutle.Clone();
            for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) { int c = y * W + x; if (engel[c] && (kutle[c - 1] || kutle[c + 1] || kutle[c - W] || kutle[c + W])) M[c] = true; }
            // köşe hücreleri (iki engelin kesişimi)
            for (int y = 1; y < H - 1; y++) for (int x = 1; x < W - 1; x++) { int c = y * W + x; if (engel[c] && !M[c] && ((M[c - 1] && M[c - W]) || (M[c + 1] && M[c - W]) || (M[c - 1] && M[c + W]) || (M[c + 1] && M[c + W]))) M[c] = true; }

            // ---- kütle koşuları
            var mh = new ushort[W * H]; var mv = new ushort[W * H]; var mvBas = new int[W * H]; var mhBas = new int[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W;)
                {
                    if (!M[y * W + x]) { x++; continue; }
                    int x2 = x; while (x2 < W && M[y * W + x2]) x2++;
                    for (int i = x; i < x2; i++) { mh[y * W + i] = (ushort)Math.Min(x2 - x, 60000); mhBas[y * W + i] = x; }
                    x = x2;
                }
            for (int x = 0; x < W; x++)
                for (int y = 0; y < H;)
                {
                    if (!M[y * W + x]) { y++; continue; }
                    int y2 = y; while (y2 < H && M[y2 * W + x]) y2++;
                    for (int i = y; i < y2; i++) { mv[i * W + x] = (ushort)Math.Min(y2 - y, 60000); mvBas[i * W + x] = y; }
                    y = y2;
                }
            int Tmin = (int)(6 / hucre);
            // bant adayları: (yatay) sütun bazında (y0, kalınlık); art arda sütunlar birleşir
            var bantlar = new List<(bool Yatay, int F0, int F1, int A0, int A1)>();
            {
                var d = new Dictionary<(int, int), (int Bas, int Son)>();
                for (int x = 0; x < W; x++)
                {
                    var gor = new HashSet<(int, int)>();
                    for (int y = 0; y < H;)
                    {
                        int c = y * W + x;
                        if (!M[c]) { y++; continue; }
                        int t = mv[c], y0 = mvBas[c];
                        if (t >= Tmin && t <= Tmax && mh[c] >= 1.2 * t) gor.Add((y0, y0 + t - 1));
                        y = y0 + t;
                    }
                    foreach (var k in d.Keys.ToList()) if (!gor.Contains(k)) { var v = d[k]; bantlar.Add((true, k.Item1, k.Item2, v.Bas, v.Son)); d.Remove(k); }
                    foreach (var k in gor) d[k] = d.TryGetValue(k, out var v) ? (v.Bas, x) : (x, x);
                }
                foreach (var kv in d) bantlar.Add((true, kv.Key.Item1, kv.Key.Item2, kv.Value.Bas, kv.Value.Son));
                d.Clear();
                for (int y = 0; y < H; y++)
                {
                    var gor = new HashSet<(int, int)>();
                    for (int x = 0; x < W;)
                    {
                        int c = y * W + x;
                        if (!M[c]) { x++; continue; }
                        int t = mh[c], x0 = mhBas[c];
                        if (t >= Tmin && t <= Tmax && mv[c] >= 1.2 * t) gor.Add((x0, x0 + t - 1));
                        x = x0 + t;
                    }
                    foreach (var k in d.Keys.ToList()) if (!gor.Contains(k)) { var v = d[k]; bantlar.Add((false, k.Item1, k.Item2, v.Bas, v.Son)); d.Remove(k); }
                    foreach (var k in gor) d[k] = d.TryGetValue(k, out var v) ? (v.Bas, y) : (y, y);
                }
                foreach (var kv in d) bantlar.Add((false, kv.Key.Item1, kv.Key.Item2, kv.Value.Bas, kv.Value.Son));
            }
            // aynı banttaki parçalar tek hatta toplanır (yüzler ±1 hücre)
            var hatlar = new List<(bool Yatay, int F0, int F1, List<(int A0, int A1)> P)>();
            foreach (var g in bantlar.Where(q => q.A1 - q.A0 + 1 >= 1.2 * (q.F1 - q.F0 + 1)).OrderByDescending(q => q.A1 - q.A0))
            {
                int i = hatlar.FindIndex(hh => hh.Yatay == g.Yatay && Math.Abs(hh.F0 - g.F0) <= 1 && Math.Abs(hh.F1 - g.F1) <= 1);
                if (i < 0) hatlar.Add((g.Yatay, g.F0, g.F1, new List<(int, int)> { (g.A0, g.A1) })); else hatlar[i].P.Add((g.A0, g.A1));
            }
            bool Dolu(bool yatay, int f0, int f1, int a)
            {
                int say = 0, n = f1 - f0 + 1;
                for (int f = f0; f <= f1; f++) { int x = yatay ? a : f, y = yatay ? f : a; if (x >= 0 && x < W && y >= 0 && y < H && M[y * W + x]) say++; }
                return say >= n - 1 && say >= 0.9 * n;
            }
            var ham = new List<(bool Yatay, int F0, int F1, List<(int A0, int A1)> Dolu)>();
            foreach (var hh in hatlar)
            {
                int top = hh.P.Sum(q => q.A1 - q.A0 + 1);
                if (top * hucre < 30) continue;   // iki duvar arasındaki kısa ara duvarlar (vestiyer yanı vb.) da alınır
                int a0 = hh.P.Min(q => q.A0), a1 = hh.P.Max(q => q.A1);
                // uçları kütle boyunca uzat (köşe / T birleşim karesi)
                for (int k = 0; k < Tmax && Dolu(hh.Yatay, hh.F0, hh.F1, a0 - 1); k++) a0--;
                for (int k = 0; k < Tmax && Dolu(hh.Yatay, hh.F0, hh.F1, a1 + 1); k++) a1++;
                var dolu = new List<(int, int)>(); int bas = -1;
                for (int a = a0; a <= a1 + 1; a++)
                {
                    bool d = a <= a1 && Dolu(hh.Yatay, hh.F0, hh.F1, a);
                    if (d && bas < 0) bas = a; else if (!d && bas >= 0) { dolu.Add((bas, a - 1)); bas = -1; }
                }
                // 3 cm'den kısa kesintileri kapat
                for (int i = dolu.Count - 1; i > 0; i--) if (dolu[i].Item1 - dolu[i - 1].Item2 - 1 <= 6) { dolu[i - 1] = (dolu[i - 1].Item1, dolu[i].Item2); dolu.RemoveAt(i); }
                if (dolu.Count > 0) ham.Add((hh.Yatay, hh.F0, hh.F1, dolu));
            }
            // daha kalın, kısa ve başka hattı örten hatlar (pilastr / kasa kalınlaşması) atılır
            ham = ham.Where(q => !ham.Any(o => !ReferenceEquals(o.Dolu, q.Dolu) && o.Yatay == q.Yatay && o.F0 >= q.F0 - 1 && o.F1 <= q.F1 + 1 && (o.F1 - o.F0) < (q.F1 - q.F0) - 2
                                           && o.Dolu.Sum(d => d.A1 - d.A0) > 2 * q.Dolu.Sum(d => d.A1 - d.A0))).ToList();

            // ---- gerçek yüz koordinatları: ızgara sınırını en yakın duvar çizgisine oturt
            var yCizgi = secim.Where(s => Math.Abs(s.Y1 - s.Y2) < 1e-6 * (1 + Math.Abs(s.Y1))).Select(s => s.Y1 * b).Distinct().OrderBy(v => v).ToArray();
            var xCizgi = secim.Where(s => Math.Abs(s.X1 - s.X2) < 1e-6 * (1 + Math.Abs(s.X1))).Select(s => s.X1 * b).Distinct().OrderBy(v => v).ToArray();
            double Otur(double[] l, double v) { int i = Array.BinarySearch(l, v); if (i >= 0) return v; i = ~i; double en = v, f = 0.76; if (i < l.Length && Math.Abs(l[i] - v) < f) { en = l[i]; f = Math.Abs(l[i] - v); } if (i > 0 && Math.Abs(l[i - 1] - v) < f) en = l[i - 1]; return en; }
            double DX(int ix) => gx0 + ix * hucre; double DY(int iy) => gy0 + iy * hucre;

            var duvarlar = new List<MimariDuvar>();
            foreach (var q in ham)
            {
                double f0 = Otur(q.Yatay ? yCizgi : xCizgi, q.Yatay ? DY(q.F0) : DX(q.F0)), f1 = Otur(q.Yatay ? yCizgi : xCizgi, q.Yatay ? DY(q.F1) : DX(q.F1));
                var parca = q.Dolu.Select(d => (A0: Otur(q.Yatay ? xCizgi : yCizgi, q.Yatay ? DX(d.A0) : DY(d.A0)), A1: Otur(q.Yatay ? xCizgi : yCizgi, q.Yatay ? DX(d.A1) : DY(d.A1)))).ToList();
                // 3,5 m'den geniş kesinti: ayrı duvar
                var grup = new List<List<(double A0, double A1)>> { new() { parca[0] } };
                for (int i = 1; i < parca.Count; i++) { if (parca[i].A0 - parca[i - 1].A1 > 350) grup.Add(new()); grup[^1].Add(parca[i]); }
                foreach (var gr in grup)
                {
                    if (gr.Sum(z => z.A1 - z.A0) < 40) continue;
                    var dv = new MimariDuvar { Yatay = q.Yatay, F0 = f0, F1 = f1, A0 = gr[0].A0, A1 = gr[^1].A1 };
                    for (int i = 1; i < gr.Count; i++) dv.Bosluklar.Add(new Bosluk { S0 = gr[i - 1].A1 - dv.A0, S1 = gr[i].A0 - dv.A0, Kapi = true, Kaynak = "kütle kesintisi" });
                    duvarlar.Add(dv);
                }
            }
            // hiçbir dik duvara değmeyen parçalar (yazı kutusu, doğrama etiketi vb.) duvar değildir
            bool Deger(MimariDuvar a, MimariDuvar c) => a.Yatay != c.Yatay && a.A0 - 3 <= c.F1 && a.A1 + 3 >= c.F0 && c.A0 - 3 <= a.F1 && c.A1 + 3 >= a.F0;
            for (bool degisti = true; degisti;)
            {
                degisti = false;
                foreach (var d in duvarlar.ToList()) if (!duvarlar.Any(o => o != d && Deger(d, o))) { duvarlar.Remove(d); degisti = true; }
            }
            if (duvarlar.Count < 3) throw new InvalidOperationException("Mimaride duvar bulunamadı. Duvarların iki yüzü de duvar katmanında çizilmiş ve kapalı olmalı; katman adını kontrol edin.");

            // ---- duvar uçlarından geçişler: duvar katmanında duvar kalınlığı kadar dik uç çizgileri (duvar ucu kapağı) arasında duvar yüzü çizilmemişse
            //      orası kapı / geçittir (oda alanı çizgileri geçişi kapatsa da)
            {
                int eklenen = 0;
                var ds = duvarSeg.Select(s => (X1: s.X1 * b, Y1: s.Y1 * b, X2: s.X2 * b, Y2: s.Y2 * b)).ToList();
                var digerSeg = segler.Where(s => !s.Yay && !rx.IsMatch(s.Katman) && !Regex.IsMatch(s.Katman, "^alan$", RegexOptions.IgnoreCase)).Select(s => (X1: s.X1 * b, Y1: s.Y1 * b, X2: s.X2 * b, Y2: s.Y2 * b)).ToList();
                foreach (var d in duvarlar)
                {
                    double t = d.F1 - d.F0; if (t < 5 || t > 45) continue;
                    var kapak = new List<double>();
                    foreach (var s in ds)
                    {
                        bool dik = d.Yatay ? Math.Abs(s.X1 - s.X2) < 0.3 : Math.Abs(s.Y1 - s.Y2) < 0.3; if (!dik) continue;
                        double p0 = d.Yatay ? Math.Min(s.Y1, s.Y2) : Math.Min(s.X1, s.X2), p1 = d.Yatay ? Math.Max(s.Y1, s.Y2) : Math.Max(s.X1, s.X2), a = d.Yatay ? s.X1 : s.Y1;
                        if (p0 > d.F0 + 1.5 || p1 < d.F1 - 1.5 || p1 - p0 > t + 3) continue;
                        if (a < d.A0 + 5 || a > d.A1 - 5) continue;
                        kapak.Add(a);
                    }
                    kapak = kapak.Distinct().OrderBy(v => v).ToList();
                    double Yuz(double f, double a0, double a1)
                    {
                        double ort = 0;
                        foreach (var s in ds)
                        {
                            bool par = d.Yatay ? Math.Abs(s.Y1 - s.Y2) < 0.3 : Math.Abs(s.X1 - s.X2) < 0.3; if (!par) continue;
                            double ff = d.Yatay ? s.Y1 : s.X1; if (Math.Abs(ff - f) > 1.2) continue;
                            double q0 = Math.Max(a0, d.Yatay ? Math.Min(s.X1, s.X2) : Math.Min(s.Y1, s.Y2)), q1 = Math.Min(a1, d.Yatay ? Math.Max(s.X1, s.X2) : Math.Max(s.Y1, s.Y2));
                            if (q1 > q0) ort += q1 - q0;
                        }
                        return ort / Math.Max(1, a1 - a0);
                    }
                    for (int i = 0; i + 1 < kapak.Count; i++)
                    {
                        double a0 = kapak[i], a1 = kapak[i + 1], g = a1 - a0; if (g < 40 || g > 300) continue;
                        bool y0 = Yuz(d.F0, a0 + 2, a1 - 2) > 0.3, y1 = Yuz(d.F1, a0 + 2, a1 - 2) > 0.3;
                        double s0 = a0 - d.A0, s1 = a1 - d.A0;
                        if (d.Bosluklar.Any(q => Math.Min(q.S1, s1) - Math.Max(q.S0, s0) > 0.3 * g)) continue;
                        // aralıkta duvara paralel doğrama / cam çizgileri (duvar dışı katmanlarda) varsa pencere
                        int cam = digerSeg.Count(s => (d.Yatay ? Math.Abs(s.Y1 - s.Y2) < 0.3 : Math.Abs(s.X1 - s.X2) < 0.3) && (d.Yatay ? s.Y1 : s.X1) > d.F0 + 0.5 && (d.Yatay ? s.Y1 : s.X1) < d.F1 - 0.5
                                                       && Math.Min(a1, d.Yatay ? Math.Max(s.X1, s.X2) : Math.Max(s.Y1, s.Y2)) - Math.Max(a0, d.Yatay ? Math.Min(s.X1, s.X2) : Math.Min(s.Y1, s.Y2)) > 0.4 * g);
                        if (y0 && y1) continue;                                   // iki yüz de çizili: duvar dolu
                        if ((y0 || y1) && cam == 0) continue;                    // tek yüz kesik, doğrama yok: boşluk değil
                        bool pen = cam >= 1 && (g <= 160 || y0 || y1);   // geniş camlı aralık (iki yüz kesik) sürme kapıdır
                        d.Bosluklar.Add(new Bosluk { S0 = s0, S1 = s1, Kapi = !pen, Alt = pen ? double.NaN : 0, Ust = pen && g <= 60 ? 50 : double.NaN, Kaynak = pen ? (g <= 60 ? "duvar uçları arası pencere (havalandırma)" : "duvar uçları arası pencere") : "duvar uçları arası geçiş" });
                        eklenen++;
                    }
                    d.Bosluklar = d.Bosluklar.OrderBy(q => q.S0).ToList();
                }
                if (eklenen > 0) p.Okunanlar.Add($"Duvar uçlarından {eklenen} kapı / geçit bulundu.");
            }

            // ---- kapı kanadı yaylarından kapılar: menteşe (yay merkezi) duvar bandında, kapalı konumdaki kanat ucu duvar boyunca → kapı genişliği = yarıçap
            {
                int eklenen = 0;
                foreach (var y0 in kapiYay)
                {
                    double cx = y0.Cx * b, cy = y0.Cy * b, r = Math.Sqrt(Math.Pow(y0.Ax - y0.Cx, 2) + Math.Pow(y0.Ay - y0.Cy, 2)) * b;
                    if (r < 55 || r > 130) continue;
                    var uc = new[] { (X: y0.Ax * b, Y: y0.Ay * b), (X: y0.Bx * b, Y: y0.By * b) };
                    foreach (var d in duvarlar)
                    {
                        double dik = d.Yatay ? cy : cx, boy = d.Yatay ? cx : cy;
                        if (dik < d.F0 - 14 || dik > d.F1 + 14 || boy < d.A0 - 8 || boy > d.A1 + 8) continue;
                        // kapalı konumdaki kanat ucu: dik koordinatı duvar bandına en yakın uç
                        var e = uc.OrderBy(p => Math.Abs((d.Yatay ? p.Y : p.X) - dik)).First();
                        if (Math.Abs((d.Yatay ? e.Y : e.X) - dik) > 25) continue;
                        double ae = d.Yatay ? e.X : e.Y, lo = Math.Max(d.A0, Math.Min(boy, ae)), hi = Math.Min(d.A1, Math.Max(boy, ae));
                        if (hi - lo < 50) continue;
                        double s0 = lo - d.A0, s1 = hi - d.A0;
                        if (d.Bosluklar.Any(q => Math.Min(q.S1, s1) - Math.Max(q.S0, s0) > 0.3 * (s1 - s0))) continue;
                        d.Bosluklar.Add(new Bosluk { S0 = s0, S1 = s1, Kapi = true, Alt = 0, Ust = double.NaN, Kaynak = "kapı kanadı (yay)" });
                        d.Bosluklar = d.Bosluklar.OrderBy(q => q.S0).ToList(); eklenen++;
                        break;
                    }
                }
                if (eklenen > 0) p.Okunanlar.Add($"Kapı kanadı yaylarından {eklenen} kapı bulundu (oda alanı çizgileri kapı geçişini kapattığı yerlerde).");
            }

            // ---- kanat dikdörtgeninden kapılar: duvara dik, ince (≤ 8 cm), 55–130 cm boyunda dikdörtgen; bir ucu duvar yüzünde (menteşe),
            //      öbür ucundan duvara çekilmiş düz (ya da yay) açılım çizgisinin duvardaki ucu kapının öbür kenarıdır
            {
                int eklenen = 0;
                var egikSeg = segler.Where(s => Math.Abs(s.X1 - s.X2) * b > 5 && Math.Abs(s.Y1 - s.Y2) * b > 5).Select(s => (X1: s.X1 * b, Y1: s.Y1 * b, X2: s.X2 * b, Y2: s.Y2 * b)).ToList();
                foreach (var r0 in dikdortgen)
                {
                    double rx0 = r0.X0 * b, ry0 = r0.Y0 * b, rx1 = r0.X1 * b, ry1 = r0.Y1 * b, w = rx1 - rx0, hgt = ry1 - ry0;
                    bool dikeyKanat = w <= 8 && hgt >= 55 && hgt <= 130, yatayKanat = hgt <= 8 && w >= 55 && w <= 130;
                    if (!dikeyKanat && !yatayKanat) continue;
                    foreach (var d in duvarlar)
                    {
                        // dikey kanat yatay duvara, yatay kanat düşey duvara diktir
                        if (d.Yatay != dikeyKanat) continue;
                        double ka = d.Yatay ? (rx0 + rx1) / 2 : (ry0 + ry1) / 2;                  // kanadın duvar boyunca konumu (menteşe)
                        double u0 = d.Yatay ? ry0 : rx0, u1 = d.Yatay ? ry1 : rx1;                 // kanadın dik doğrultudaki uçları
                        if (ka < d.A0 - 5 || ka > d.A1 + 5) continue;
                        double yakin, uzak;
                        if (Math.Abs(u0 - d.F1) <= 15 || (u0 >= d.F0 - 2 && u0 <= d.F1 + 2)) { yakin = u0; uzak = u1; }
                        else if (Math.Abs(u1 - d.F0) <= 15 || (u1 >= d.F0 - 2 && u1 <= d.F1 + 2)) { yakin = u1; uzak = u0; }
                        else continue;
                        // açılım çizgisi: kanat ucundan duvar bandına
                        double tx = d.Yatay ? ka : uzak, ty = d.Yatay ? uzak : ka; double? ae = null;
                        foreach (var s in egikSeg)
                            foreach (var (px, py, qx, qy) in new[] { (s.X1, s.Y1, s.X2, s.Y2), (s.X2, s.Y2, s.X1, s.Y1) })
                            {
                                if (Math.Abs(px - tx) > 10 || Math.Abs(py - ty) > 10) continue;
                                double qd = d.Yatay ? qy : qx; if (qd < d.F0 - 15 || qd > d.F1 + 15) continue;
                                ae = d.Yatay ? qx : qy;
                            }
                        if (ae == null) continue;
                        double lo = Math.Max(d.A0, Math.Min(ka, ae.Value)), hi = Math.Min(d.A1, Math.Max(ka, ae.Value));
                        if (hi - lo < 50 || hi - lo > 140) continue;
                        double s0 = lo - d.A0, s1 = hi - d.A0;
                        if (d.Bosluklar.Any(q => Math.Min(q.S1, s1) - Math.Max(q.S0, s0) > 0.3 * (s1 - s0))) continue;
                        d.Bosluklar.Add(new Bosluk { S0 = s0, S1 = s1, Kapi = true, Alt = 0, Ust = double.NaN, Kaynak = "kapı kanadı" });
                        d.Bosluklar = d.Bosluklar.OrderBy(q => q.S0).ToList(); eklenen++;
                        break;
                    }
                }
                if (eklenen > 0) p.Okunanlar.Add($"Kapı kanadı çizimlerinden {eklenen} kapı bulundu (duvar çizgisi kapı geçişini kapattığı yerlerde).");
            }

            // ---- camlı (doğramalı) dış kenarlar: dış hat üstündeki duvar, köşeye ulaşmıyorsa ve aradaki duvar bandında cam / doğrama çizgileri varsa
            //      köşeye kadar uzatılır; cam çizgilerinin kapladığı kısımlar boşluk, kalan kısa parçalar duvar (köşe ayağı) olur.
            {
                double ex0 = duvarlar.Where(d => !d.Yatay).Min(d => d.F0), ex1 = duvarlar.Where(d => !d.Yatay).Max(d => d.F1), ey0 = duvarlar.Where(d => d.Yatay).Min(d => d.F0), ey1 = duvarlar.Where(d => d.Yatay).Max(d => d.F1);
                var tumSeg = segler.Where(s => !s.Yay && !rx.IsMatch(s.Katman)).Select(s => (X1: s.X1 * b, Y1: s.Y1 * b, X2: s.X2 * b, Y2: s.Y2 * b)).ToList();
                // band [f0, f1] (dik koordinat) içinde, [a0, a1] aralığındaki duvara paralel cam çizgilerinin birleşimi
                List<(double A0, double A1)> Cam(bool yatay, double f0, double f1, double a0, double a1)
                {
                    var l = new List<(double A0, double A1)>();
                    foreach (var s in tumSeg)
                    {
                        bool par = yatay ? Math.Abs(s.Y1 - s.Y2) < 0.2 : Math.Abs(s.X1 - s.X2) < 0.2; if (!par) continue;
                        double f = yatay ? s.Y1 : s.X1; if (f < f0 - 8 || f > f1 + 8) continue;
                        double p0 = Math.Max(a0, Math.Min(yatay ? s.X1 : s.Y1, yatay ? s.X2 : s.Y2)), p1 = Math.Min(a1, Math.Max(yatay ? s.X1 : s.Y1, yatay ? s.X2 : s.Y2));
                        if (p1 - p0 >= 25) l.Add((p0, p1));
                    }
                    // en az iki paralel çizginin örttüğü kısımlar (cam / kasa çifti)
                    var kes = l.SelectMany(q => new[] { q.A0, q.A1 }).Distinct().OrderBy(v => v).ToList(); var sonuc = new List<(double A0, double A1)>();
                    for (int i = 0; i + 1 < kes.Count; i++) { double m = (kes[i] + kes[i + 1]) / 2; if (l.Count(q => q.A0 <= m && q.A1 >= m) >= 2) { if (sonuc.Count > 0 && Math.Abs(sonuc[^1].A1 - kes[i]) < 1) sonuc[^1] = (sonuc[^1].A0, kes[i + 1]); else sonuc.Add((kes[i], kes[i + 1])); } }
                    for (int i = sonuc.Count - 1; i > 0; i--) if (sonuc[i].A0 - sonuc[i - 1].A1 < 12) { sonuc[i - 1] = (sonuc[i - 1].A0, sonuc[i].A1); sonuc.RemoveAt(i); }
                    return sonuc.Where(q => q.A1 - q.A0 >= 40).ToList();
                }
                foreach (var d in duvarlar.ToList())
                {
                    bool dis = d.Yatay ? (Math.Abs(d.F0 - ey0) < 3 || Math.Abs(d.F1 - ey1) < 3) : (Math.Abs(d.F0 - ex0) < 3 || Math.Abs(d.F1 - ex1) < 3);
                    if (!dis) continue;
                    double hed0 = d.Yatay ? ex0 : ey0, hed1 = d.Yatay ? ex1 : ey1;
                    foreach (int uc in new[] { 0, 1 })
                    {
                        double a0 = uc == 0 ? hed0 : d.A1, a1 = uc == 0 ? d.A0 : hed1;
                        if (a1 - a0 < 30) continue;
                        // aradaki kısımda başka duvar varsa (aynı hatta) dokunma
                        if (duvarlar.Any(o => o != d && o.Yatay == d.Yatay && Math.Abs(o.F0 - d.F0) < 3 && o.A1 > a0 + 5 && o.A0 < a1 - 5)) continue;
                        var cam = Cam(d.Yatay, d.F0, d.F1, a0, a1);
                        if (cam.Count == 0 || cam.Sum(q => q.A1 - q.A0) < 0.5 * (a1 - a0)) continue;
                        double eskiA0 = d.A0;
                        if (uc == 0) { d.A0 = a0; foreach (var bo in d.Bosluklar) { bo.S0 += eskiA0 - a0; bo.S1 += eskiA0 - a0; } }
                        else d.A1 = a1;
                        foreach (var q in cam)
                            d.Bosluklar.Add(new Bosluk { S0 = Math.Max(0, q.A0 - d.A0), S1 = Math.Min(d.A1 - d.A0, q.A1 - d.A0), Kapi = false, Alt = double.NaN, Ust = double.NaN, Kaynak = "camlı dış kenar (doğrama çizgileri)" });
                        d.Bosluklar = d.Bosluklar.OrderBy(q => q.S0).ToList();
                        p.Okunanlar.Add($"{(d.Yatay ? "Yatay" : "Düşey")} dış duvar ({(d.Yatay ? "y" : "x")} = {(d.F0 + d.F1) / 2 / 100:0.00} m) camlı kısım boyunca köşeye uzatıldı ({(a1 - a0) / 100:0.00} m, {cam.Count} doğrama).");
                    }
                }
            }

            // ---- dış duvarlar: duvar kütlesinin dış silueti
            double dx0 = duvarlar.Where(d => !d.Yatay).Min(d => d.F0), dx1 = duvarlar.Where(d => !d.Yatay).Max(d => d.F1), dy0 = duvarlar.Where(d => d.Yatay).Min(d => d.F0), dy1 = duvarlar.Where(d => d.Yatay).Max(d => d.F1);
            foreach (var d in duvarlar)
            {
                // duvarın bir yüzünün ötesinde (aynı açıklıkta) başka duvar yoksa dış duvar
                bool Otesi(int yon)
                {
                    double orta = (d.A0 + d.A1) / 2, f = yon > 0 ? d.F1 : d.F0; int say = 0, top = 0;
                    for (double a = d.A0 + 10; a < d.A1 - 5; a += 20)
                    {
                        top++;
                        bool var = duvarlar.Any(o => o != d && (o.Yatay == d.Yatay
                            ? (yon > 0 ? o.F0 >= f - 1 : o.F1 <= f + 1) && a >= o.A0 && a <= o.A1
                            : (yon > 0 ? o.A1 > f + 30 : o.A0 < f - 30) && a >= o.F0 - 1 && a <= o.F1 + 1));
                        if (var) say++;
                    }
                    return top > 0 && say > 0.5 * top;
                }
                bool arti = Otesi(1), eksi = Otesi(-1);
                if (!arti && eksi) { d.Dis = true; d.DisYon = 1; } else if (arti && !eksi) { d.Dis = true; d.DisYon = -1; }
                else if (!arti && !eksi) { d.Dis = true; d.DisYon = d.Eksen > ((d.Yatay ? dy0 + dy1 : dx0 + dx1) / 2) ? 1 : -1; }
            }

            // ---- boşluk yazıları: "160" + "x140" (pencere: genişlik x yükseklik), "210" / "100" (kapı: yükseklik / genişlik)
            var sayi = new List<(double X, double Y, double V, bool Carpi)>();
            foreach (var y in yazilar)
            {
                double xc = y.X * b, yc = y.Y * b;
                if (xc < bx0 * b - 150 || xc > bx1 * b + 150 || yc < by0 * b - 150 || yc > by1 * b + 150) continue;
                var m = Regex.Match(y.Metin.Replace(" ", ""), @"^([xX×/]?)(\d{2,3})$");
                if (m.Success) sayi.Add((xc, yc, double.Parse(m.Groups[2].Value, Inv), m.Groups[1].Value != ""));
                var m2 = Regex.Match(y.Metin.Replace(" ", ""), @"^(\d{2,3})[xX×/](\d{2,3})$");
                if (m2.Success) { sayi.Add((xc, yc, double.Parse(m2.Groups[1].Value, Inv), false)); sayi.Add((xc + 0.01, yc, double.Parse(m2.Groups[2].Value, Inv), true)); }
            }
            var pencereYazi = new List<(double X, double Y, double Gen, double Yuk)>(); var kapiYazi = new List<(double X, double Y, double Gen, double Yuk)>();
            var kullanildi = new bool[sayi.Count];
            for (int i = 0; i < sayi.Count; i++)
            {
                if (!sayi[i].Carpi) continue;
                int en = -1; double ed = 60;
                for (int j = 0; j < sayi.Count; j++) { if (j == i || sayi[j].Carpi || kullanildi[j]) continue; double dd = Math.Abs(sayi[j].X - sayi[i].X) + Math.Abs(sayi[j].Y - sayi[i].Y); if (dd < ed) { ed = dd; en = j; } }
                if (en >= 0) { kullanildi[en] = kullanildi[i] = true; pencereYazi.Add(((sayi[i].X + sayi[en].X) / 2, (sayi[i].Y + sayi[en].Y) / 2, sayi[en].V, sayi[i].V)); }
            }
            for (int i = 0; i < sayi.Count; i++)
            {
                if (kullanildi[i] || sayi[i].Carpi) continue;
                int en = -1; double ed = 45;
                for (int j = i + 1; j < sayi.Count; j++) { if (kullanildi[j] || sayi[j].Carpi) continue; double dd = Math.Abs(sayi[j].X - sayi[i].X) + Math.Abs(sayi[j].Y - sayi[i].Y); if (dd < ed) { ed = dd; en = j; } }
                if (en < 0) continue;
                double a = sayi[i].V, c = sayi[en].V, yuk = Math.Max(a, c), gen = Math.Min(a, c);
                if (yuk < 190 || yuk > 300 || gen < 60) continue;
                kullanildi[i] = kullanildi[en] = true; kapiYazi.Add(((sayi[i].X + sayi[en].X) / 2, (sayi[i].Y + sayi[en].Y) / 2, gen, yuk));
            }

            if (Environment.GetEnvironmentVariable("PRF_DEBUG") == "1") { foreach (var q in sayi) p.Okunanlar.Add(FormattableString.Invariant($"sayi {q.X:0} {q.Y:0} {q.V} {q.Carpi}")); foreach (var q in pencereYazi) p.Okunanlar.Add(FormattableString.Invariant($"PY {q.X:0} {q.Y:0} {q.Gen}x{q.Yuk}")); foreach (var q in kapiYazi) p.Okunanlar.Add(FormattableString.Invariant($"KY {q.X:0} {q.Y:0} {q.Gen}/{q.Yuk}")); p.Okunanlar.Add($"yazi adedi {yazilar.Count}"); foreach (var y in yazilar.Where(z => z.Katman.Contains("duvar")).Take(12)) p.Okunanlar.Add("Y: [" + y.Metin + "]"); }
            // ---- pencereler: duvar bandı içinde en az 3 kez yinelenen kısa paralel çizgiler (kanat / kasa); ölçü yazısıyla eşleşen grup penceredir
            var adaylar = new List<(MimariDuvar D, double A0, double A1)>();
            foreach (var d in duvarlar)
            {
                var ic = new List<(double A0, double A1)>();
                foreach (var s in secim)
                {
                    bool yat = Math.Abs(s.Y1 - s.Y2) < 1e-6 * (1 + Math.Abs(s.Y1)), dus = Math.Abs(s.X1 - s.X2) < 1e-6 * (1 + Math.Abs(s.X1));
                    if (d.Yatay ? !yat : !dus) continue;
                    double f = (d.Yatay ? s.Y1 : s.X1) * b, a0 = Math.Min(d.Yatay ? s.X1 : s.Y1, d.Yatay ? s.X2 : s.Y2) * b, a1 = Math.Max(d.Yatay ? s.X1 : s.Y1, d.Yatay ? s.X2 : s.Y2) * b;
                    if (f <= d.F0 + 1.2 || f >= d.F1 - 1.2 || a1 < d.A0 || a0 > d.A1 || a1 - a0 < 15 || a1 - a0 > 330) continue;
                    ic.Add((Math.Round(a0), Math.Round(a1)));
                }
                var kanat = ic.GroupBy(q => q).Where(g => g.Count() >= 3 || (g.Count() >= 2 && g.Key.A1 - g.Key.A0 < 60)).Select(g => g.Key).OrderBy(q => q.A0).ToList();
                // tek kanatlar ve 12 cm'den yakın komşu kanatların her birleşimi aday
                for (int i = 0; i < kanat.Count; i++)
                {
                    double a0 = kanat[i].A0, a1 = kanat[i].A1; adaylar.Add((d, a0, a1));
                    for (int j = i + 1; j < kanat.Count && kanat[j].A0 <= a1 + 12; j++) { a1 = Math.Max(a1, kanat[j].A1); adaylar.Add((d, a0, a1)); }
                }
            }
            {
                var esles = new List<(double Uz, int Yazi, int Aday)>();
                for (int ti = 0; ti < pencereYazi.Count; ti++)
                    for (int ai = 0; ai < adaylar.Count; ai++)
                    {
                        var t = pencereYazi[ti]; var a = adaylar[ai]; var d = a.D; double gen = a.A1 - a.A0;
                        if (gen > t.Gen + 8 || gen < t.Gen - Math.Max(18, 0.15 * t.Gen)) continue;   // kanat ölçüsü kasa payı kadar küçüktür
                        double tx = d.Yatay ? t.X : t.Y, ty = d.Yatay ? t.Y : t.X, boyuna = Math.Abs(tx - (a.A0 + a.A1) / 2), dik = Math.Abs(ty - d.Eksen);
                        if (dik > 220 || boyuna > Math.Max(150, 0.6 * gen)) continue;
                        esles.Add((boyuna + 0.6 * dik + 0.5 * Math.Abs(t.Gen - gen), ti, ai));
                    }
                var yaziK = new HashSet<int>(); var kapali = new List<(MimariDuvar D, double A0, double A1)>();
                foreach (var e in esles.OrderBy(q => q.Uz))
                {
                    var a = adaylar[e.Aday]; var t = pencereYazi[e.Yazi];
                    if (yaziK.Contains(e.Yazi) || kapali.Any(k => k.D == a.D && k.A0 < a.A1 - 1 && k.A1 > a.A0 + 1)) continue;
                    yaziK.Add(e.Yazi); kapali.Add(a);
                    bool kapi = t.Yuk >= 190;
                    double orta = (a.A0 + a.A1) / 2 - a.D.A0, yg = Math.Max(t.Gen, a.A1 - a.A0);   // boşluk: yazıdaki doğrama ölçüsü, kanat ortasına göre
                    a.D.Bosluklar.Add(new Bosluk { S0 = Math.Max(0, orta - yg / 2), S1 = Math.Min(a.D.A1 - a.D.A0, orta + yg / 2), Kapi = kapi, Alt = kapi ? 0 : double.NaN, Ust = t.Yuk, Kaynak = $"doğrama + yazı {t.Gen:0}x{t.Yuk:0}" });
                }
                if (!isaretli) for (int ti = 0; ti < pencereYazi.Count; ti++) if (!yaziK.Contains(ti)) p.Uyarilar.Add($"Mimarideki {pencereYazi[ti].Gen:0}x{pencereYazi[ti].Yuk:0} pencere yazısı bir duvardaki doğramayla eşleştirilemedi.");
            }
            // ---- duvar ucundaki kapılar: duvar ucu ile aynı hizadaki dik duvar arasındaki açıklık, uyan bir kapı yazısı varsa
            foreach (var d in duvarlar)
            {
                foreach (int yon in new[] { -1, 1 })
                {
                    double uc = yon > 0 ? d.A1 : d.A0;
                    if (duvarlar.Any(o => o.Yatay != d.Yatay && uc >= o.F0 - 3 && uc <= o.F1 + 3 && o.A0 - 3 <= d.F1 && o.A1 + 3 >= d.F0)) continue;   // uç bir dik duvara oturuyor
                    MimariDuvar karsi = null; double ara = 351;
                    foreach (var o in duvarlar.Where(o => o.Yatay != d.Yatay && o.A0 - 3 <= d.F0 && o.A1 + 3 >= d.F1))
                    {
                        double a = yon > 0 ? o.F0 - uc : uc - o.F1;
                        if (a > 40 && a < ara) { ara = a; karsi = o; }
                    }
                    if (karsi == null) continue;
                    double mx = uc + yon * ara / 2; (double X, double Y, double Gen, double Yuk)? yz = null; double ed = 200;
                    foreach (var t in kapiYazi)
                    {
                        double tx = d.Yatay ? t.X : t.Y, ty = d.Yatay ? t.Y : t.X, dd = Math.Abs(tx - mx) + Math.Abs(ty - d.Eksen);
                        if (Math.Abs(t.Gen - ara) <= Math.Max(15, 0.15 * t.Gen) && dd < ed) { ed = dd; yz = t; }
                    }
                    if (yz == null) continue;
                    if (yon > 0) { d.Bosluklar.Add(new Bosluk { S0 = d.A1 - d.A0, S1 = d.A1 - d.A0 + ara, Kapi = true, Ust = yz.Value.Yuk, Kaynak = $"duvar ucu + yazı {yz.Value.Yuk:0}/{yz.Value.Gen:0}" }); d.A1 += ara; }
                    else { foreach (var bo in d.Bosluklar) { bo.S0 += ara; bo.S1 += ara; } d.Bosluklar.Add(new Bosluk { S0 = 0, S1 = ara, Kapi = true, Ust = yz.Value.Yuk, Kaynak = $"duvar ucu + yazı {yz.Value.Yuk:0}/{yz.Value.Gen:0}" }); d.A0 -= ara; }
                }
            }
            // ---- kapı yazıları ve bitişik sabit kanat (kütle kesintisine 15 cm'den yakın doğrama: tek boşluk)
            foreach (var d in duvarlar)
            {
                d.Bosluklar = d.Bosluklar.OrderBy(z => z.S0).ToList();
                for (int i = d.Bosluklar.Count - 1; i > 0; i--)
                {
                    var a = d.Bosluklar[i - 1]; var c = d.Bosluklar[i];
                    if (c.S0 - a.S1 <= 15 && (a.Kaynak.StartsWith("kütle") || c.Kaynak.StartsWith("kütle"))) { a.S1 = c.S1; a.Kapi = true; a.Alt = 0; a.Ust = double.NaN; a.Kaynak = "kütle kesintisi + sabit kanat"; d.Bosluklar.RemoveAt(i); }
                }
                foreach (var bo in d.Bosluklar.Where(z => z.Kapi && (z.Kaynak.StartsWith("kütle") || z.Kaynak.StartsWith("duvar uçları"))))
                {
                    double mx = d.A0 + (bo.S0 + bo.S1) / 2, gen = bo.Gen; double ed = 260; (double X, double Y, double Gen, double Yuk)? yz = null;
                    foreach (var t in kapiYazi)
                    {
                        double tx = d.Yatay ? t.X : t.Y, ty = d.Yatay ? t.Y : t.X, dd = Math.Abs(tx - mx) + Math.Abs(ty - d.Eksen);
                        if (Math.Abs(t.Gen - gen) <= Math.Max(15, 0.15 * t.Gen) && dd < ed) { ed = dd; yz = t; }
                    }
                    bo.Ust = yz?.Yuk ?? double.NaN; if (yz != null) bo.Kaynak += $" + yazı {yz.Value.Yuk:0}/{yz.Value.Gen:0}";
                    if (yz == null)
                    {
                        // çift kanatlı kapının sabit kanadı kapalı çizilmiş olabilir: daha geniş kapı yazısı varsa boşluk yazı tarafına genişletilir
                        ed = 200;
                        foreach (var t in kapiYazi)
                        {
                            double tx = d.Yatay ? t.X : t.Y, ty = d.Yatay ? t.Y : t.X, dd = Math.Abs(tx - mx) + Math.Abs(ty - d.Eksen);
                            if (t.Gen > gen + 15 && t.Gen <= gen + 120 && dd < ed) { ed = dd; yz = t; }
                        }
                        if (yz != null)
                        {
                            double tx2 = d.Yatay ? yz.Value.X : yz.Value.Y;
                            if (tx2 < mx) bo.S0 = Math.Max(0, bo.S1 - yz.Value.Gen); else bo.S1 = Math.Min(d.A1 - d.A0, bo.S0 + yz.Value.Gen);
                            bo.Ust = yz.Value.Yuk; bo.Kaynak += $" + sabit kanat, yazı {yz.Value.Yuk:0}/{yz.Value.Gen:0}";
                        }
                    }
                }
            }

            // ---- işaretli plan (BEYKENT düzeni): CIZGI (BEYKENT) dikdörtgenleri boşluk, yanındaki YAZI (BEYKENT) "G x Y - h" (cm; h yerden yükseklik).
            //      Varsa otomatik bulunan boşlukların yerine geçer.
            if (isaretli)
            {
                var rxB = new Regex(@"^\s*(\d+(?:[.,]\d+)?)\s*[xX×/*]\s*(\d+(?:[.,]\d+)?)\s*(?:[-–]\s*(\d+(?:[.,]\d+)?))?");
                var etiket = yazilar.Where(y => y.Katman.Equals("YAZI (BEYKENT)", StringComparison.OrdinalIgnoreCase)).Select(y => (y, m: rxB.Match(y.Metin))).Where(q => q.m.Success)
                    .Select(q => (X: q.y.X * b, Y: q.y.Y * b, G: double.Parse(q.m.Groups[1].Value.Replace(',', '.'), Inv), Yuk: double.Parse(q.m.Groups[2].Value.Replace(',', '.'), Inv),
                                  H: q.m.Groups[3].Success ? double.Parse(q.m.Groups[3].Value.Replace(',', '.'), Inv) : double.NaN)).ToList();
                foreach (var d in duvarlar) d.Bosluklar.Clear();
                int n = 0, yazisiz = 0;
                // önce her dikdörtgenin duvarı; sonra yazılar dikdörtgenlere tekil eşlenir (en yakın çift önce; yazı esas, dikdörtgen konumu verir)
                var kutu = new List<(MimariDuvar D, bool Yatay, double A0, double A1, double Cx, double Cy)>();
                foreach (var r0 in isaretBosluk)
                {
                    double rx0 = r0.X0 * b, ry0 = r0.Y0 * b, rx1 = r0.X1 * b, ry1 = r0.Y1 * b, cx = (rx0 + rx1) / 2, cy = (ry0 + ry1) / 2;
                    bool yatay = rx1 - rx0 >= ry1 - ry0;
                    var d = duvarlar.Where(w => w.Yatay == yatay && (yatay ? cy : cx) >= w.F0 - 3 && (yatay ? cy : cx) <= w.F1 + 3 && (yatay ? cx : cy) >= w.A0 - 5 && (yatay ? cx : cy) <= w.A1 + 5)
                                    .OrderBy(w => Math.Abs((yatay ? cy : cx) - w.Eksen)).FirstOrDefault();
                    if (d == null) { p.Uyarilar.Add($"İşaretli boşluk ({cx / 100:0.00}, {cy / 100:0.00} m) bir duvar üstünde değil; atlandı."); continue; }
                    kutu.Add((d, yatay, Math.Max(d.A0, yatay ? rx0 : ry0), Math.Min(d.A1, yatay ? rx1 : ry1), cx, cy));
                }
                // uzaklık: yazının dikdörtgen merkezine uzaklığı; genişlik uyumsuzluğu cezalandırılır
                var ciftler = new List<(int K, int E, double P)>();
                for (int i = 0; i < kutu.Count; i++)
                    for (int j = 0; j < etiket.Count; j++)
                    {
                        double uz = Math.Sqrt(Math.Pow(etiket[j].X - kutu[i].Cx, 2) + Math.Pow(etiket[j].Y - kutu[i].Cy, 2)), gen = kutu[i].A1 - kutu[i].A0;
                        if (uz > Math.Max(200, 0.8 * gen + 100)) continue;
                        ciftler.Add((i, j, uz + 2 * Math.Abs(etiket[j].G - gen)));
                    }
                var kEs = new int[kutu.Count]; Array.Fill(kEs, -1); var eKul = new bool[etiket.Count];
                foreach (var c in ciftler.OrderBy(q => q.P)) if (kEs[c.K] < 0 && !eKul[c.E]) { kEs[c.K] = c.E; eKul[c.E] = true; }
                for (int i = 0; i < kutu.Count; i++)
                {
                    var (d, yatay, a0r, a1r, cx, cy) = kutu[i];
                    bool var_ = kEs[i] >= 0; var e = var_ ? etiket[kEs[i]] : default;
                    double gen = var_ ? e.G : a1r - a0r, orta = (a0r + a1r) / 2;
                    double a0 = Math.Max(d.A0, orta - gen / 2), a1 = Math.Min(d.A1, orta + gen / 2);
                    if (var_ && Math.Abs(e.G - (a1r - a0r)) > 5) p.Uyarilar.Add($"İşaretli boşluk ({cx / 100:0.00}, {cy / 100:0.00} m): yazı {e.G:0.#} cm, çizilen dikdörtgen {a1r - a0r:0.#} cm; yazıdaki genişlik alındı.");
                    double h = var_ && !double.IsNaN(e.H) ? e.H : double.NaN;
                    bool kapi = var_ ? (double.IsNaN(h) || h < 5) : gen >= 70;
                    if (!var_) yazisiz++;
                    d.Bosluklar.Add(new Bosluk
                    {
                        S0 = a0 - d.A0, S1 = a1 - d.A0, Kapi = kapi, Alt = kapi ? 0 : (double.IsNaN(h) ? double.NaN : h * 10), Ust = var_ ? e.Yuk : double.NaN,
                        Kaynak = var_ ? $"işaretli: {e.G:0.#}×{e.Yuk:0.#}{(double.IsNaN(e.H) ? "" : $" - {e.H:0.#}")}" : "işaretli (yazısız)",
                    });
                    n++;
                }
                int bosYazi = eKul.Count(q => !q);
                if (bosYazi > 0) p.Uyarilar.Add($"{bosYazi} YAZI (BEYKENT) boşluk yazısı hiçbir CIZGI (BEYKENT) dikdörtgenine eşlenmedi; yazının yanına boşluk dikdörtgeni çizin.");
                foreach (var d in duvarlar) d.Bosluklar = d.Bosluklar.OrderBy(q => q.S0).ToList();
                p.Okunanlar.Add($"İşaretli plan: duvarlar KOLON (BEYKENT) oda sınırlarından, {n} boşluk CIZGI (BEYKENT) ve YAZI (BEYKENT) etiketlerinden alındı" + (yazisiz > 0 ? $" ({yazisiz} boşluğun yazısı yok, varsayılan)" : "") + ".");
            }

            // ---- yerel koordinat (mm): orijin dış kütlenin sol alt köşesi
            p.OrjX = dx0 / b; p.OrjY = dy0 / b; p.Gen = (dx1 - dx0) * 10; p.Boy = (dy1 - dy0) * 10;
            foreach (var d in duvarlar)
            {
                double of = d.Yatay ? dy0 : dx0, oa = d.Yatay ? dx0 : dy0;
                d.F0 = (d.F0 - of) * 10; d.F1 = (d.F1 - of) * 10; d.A0 = (d.A0 - oa) * 10; d.A1 = (d.A1 - oa) * 10;
                foreach (var bo in d.Bosluklar) { bo.S0 *= 10; bo.S1 *= 10; bo.Ust *= 10; }
            }
            p.Duvarlar = duvarlar.OrderByDescending(d => d.Dis).ThenBy(d => d.Yatay ? 0 : 1).ThenBy(d => d.Eksen).ThenBy(d => d.A0).ToList();
            double kx0 = dx0 - 250, kx1 = dx1 + 250, ky0 = dy0 - 250, ky1 = dy1 + 250;
            foreach (var s in segler)
            {
                double x1 = s.X1 * b, y1 = s.Y1 * b, x2 = s.X2 * b, y2 = s.Y2 * b;
                if (Math.Min(x1, x2) < kx0 || Math.Max(x1, x2) > kx1 || Math.Min(y1, y2) < ky0 || Math.Max(y1, y2) > ky1) continue;
                if (Regex.IsMatch(s.Katman, "aks|grid|ölçü|olcu|dim|kesit|tarama|hatch", RegexOptions.IgnoreCase)) continue;
                p.Cizgiler.Add(((x1 - dx0) * 10, (y1 - dy0) * 10, (x2 - dx0) * 10, (y2 - dy0) * 10));
            }
            foreach (var y in yazilar)
            {
                double x = y.X * b, yy = y.Y * b;
                if (x < kx0 || x > kx1 || yy < ky0 || yy > ky1 || y.Metin.Length < 3 || y.Metin.Length > 24 || Regex.IsMatch(y.Metin, @"^[\d\s,.xX×:Aa=m²]+$")) continue;
                p.Yazilar.Add(new MimariYazi((x - dx0) * 10, (yy - dy0) * 10, y.Metin, y.Katman));
            }
            int nd = p.Duvarlar.Count(d => d.Dis), nk = p.Duvarlar.Sum(d => d.Bosluklar.Count(z => z.Kapi)), np = p.Duvarlar.Sum(d => d.Bosluklar.Count(z => !z.Kapi));
            p.Okunanlar.Add($"Dış ölçü {p.Gen / 1000:0.000} × {p.Boy / 1000:0.000} m; {nd} dış, {p.Duvarlar.Count - nd} iç duvar; {nk} kapı / geçit, {np} pencere.");
            p.Okunanlar.Add("Duvar kalınlıkları (cm): dış " + string.Join(", ", p.Duvarlar.Where(d => d.Dis).Select(d => Math.Round(d.Kalinlik / 10, 1)).Distinct().OrderBy(v => v).Select(v => v.ToString("0.#", Inv)))
                            + "; iç " + string.Join(", ", p.Duvarlar.Where(d => !d.Dis).Select(d => Math.Round(d.Kalinlik / 10, 1)).Distinct().OrderBy(v => v).Select(v => v.ToString("0.#", Inv))));
            p.GorunusOku(segler, yazilar, dikdortgen, (bx0, by0, bx1, by1));
            foreach (var d in p.Duvarlar) foreach (var bo in d.Bosluklar)
                    if (double.IsNaN(bo.Ust)) p.Uyarilar.Add($"{(d.Yatay ? "Yatay" : "Düşey")} duvar ({(d.Yatay ? "y" : "x")} = {d.Eksen / 1000:0.00} m) üzerindeki {bo.Gen / 10:0} cm {(bo.Kapi ? "kapı / geçit" : "pencere")} için {(isaretli ? "YAZI (BEYKENT) yazısı yok" : "plan yazısı ve görünüş bulunamadı")}; varsayılan yükseklik kullanıldı.");
            _ = goz;
            p.CatiOku(segler, yazilar);
            return p;
        }

        private static double Kume(List<Seg> seg, out List<List<Seg>> kumeler)
        {
            // birim tahmini için önce kaba ölçek: medyan çizgi boyu
            var boy = seg.Select(s => Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1)).OrderBy(v => v).ToList();
            double genis = seg.Max(s => Math.Max(s.X1, s.X2)) - seg.Min(s => Math.Min(s.X1, s.X2));
            double goz = Math.Max(boy[boy.Count * 9 / 10] * 0.6, genis / 400);
            if (goz <= 0) goz = 1;
            var ebeveyn = new Dictionary<(long, long), (long, long)>();
            (long, long) Bul((long, long) k) { while (!ebeveyn[k].Equals(k)) { ebeveyn[k] = ebeveyn[ebeveyn[k]]; k = ebeveyn[k]; } return k; }
            void Ekle((long, long) k) { if (!ebeveyn.ContainsKey(k)) ebeveyn[k] = k; }
            void Birlestir((long, long) a, (long, long) b2) { var ra = Bul(a); var rb = Bul(b2); if (!ra.Equals(rb)) ebeveyn[ra] = rb; }
            IEnumerable<(long, long)> Gozler(Seg s)
            {
                int n = (int)Math.Ceiling((Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1)) / goz) + 1;
                for (int i = 0; i <= n; i++) { double t = (double)i / n; yield return ((long)Math.Floor((s.X1 + (s.X2 - s.X1) * t) / goz), (long)Math.Floor((s.Y1 + (s.Y2 - s.Y1) * t) / goz)); }
            }
            foreach (var s in seg) { (long, long)? on = null; foreach (var k in Gozler(s)) { Ekle(k); if (on != null) Birlestir(on.Value, k); on = k; } }
            foreach (var k in ebeveyn.Keys.ToList())
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++) { var q = (k.Item1 + dx, k.Item2 + dy); if ((dx != 0 || dy != 0) && ebeveyn.ContainsKey(q)) Birlestir(k, q); }
            var gr = new Dictionary<(long, long), List<Seg>>();
            foreach (var s in seg) { var r = Bul(Gozler(s).First()); if (!gr.TryGetValue(r, out var l)) gr[r] = l = new(); l.Add(s); }
            kumeler = gr.Values.OrderByDescending(l => l.Sum(s => Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1))).ToList();
            // çok küçük kümeler (toplam boy en büyüğün %15'inden az) plan değildir
            double enb = kumeler[0].Sum(s => Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1));
            kumeler = kumeler.Where(l => l.Sum(s => Math.Abs(s.X2 - s.X1) + Math.Abs(s.Y2 - s.Y1)) >= 0.15 * enb).ToList();
            return goz;
        }
    }
}
