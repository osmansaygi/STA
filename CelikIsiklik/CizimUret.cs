using System.Globalization;
using CelikCati;

namespace CelikIsiklik
{
    public sealed class IsiklikPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        public List<(string Poz, string Tanim, int Adet, double Boy, double Kg)> Metraj { get; } = new();
        public double CelikKg => Metraj.Sum(m => m.Kg);
        public List<(string Tanim, double Boy, double DisC, double IcC, double Dis, double IcDis)> Boya { get; } = new();
        public List<(string Poz, string Tanim, int Adet)> Baglanti { get; } = new();
        public double KaplamaAlan;
    }

    /// <summary>Işıklık paftası: plan, enine / boyuna kesit, alın görünüşü, kemer ayağı ve aşık – kaplama detayları, notlar ve metraj (diğer çelik programlarının düzeni).</summary>
    public static class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private const double S50 = 100, S20 = 250, S5 = 1000;
        private const double Yh = 10;
        public const double SutunGen = 575, PaftaYukseklik = 4500;
        public static readonly Katman KParapet = new("BETONARME PARAPET (BEYKENT)", 3, 20, 140, 60, 35);
        public static readonly Katman KCevre = new("CELIK CEVRE KIRISI (BEYKENT)", 30, 214, 120, 20, 35);
        public static readonly Katman KKemer = new("CELIK KEMER (BEYKENT)", 5, 40, 70, 200, 35);
        public static readonly Katman KAsik = new("CELIK ASIK (BEYKENT)", 4, 0, 140, 170, 25);
        public static readonly Katman KKirma = new("CELIK KIRMA MERTEK (BEYKENT)", 6, 150, 40, 160, 35);
        public static readonly Katman KDikme = new("CELIK ALIN DIKMESI (BEYKENT)", 140, 40, 110, 190, 25);
        public static readonly Katman KKaplama = new("CAM KAPLAMA (BEYKENT)", 131, 60, 160, 190, 20);
        public static readonly Katman KGergi = new("GERGI (BEYKENT)", 1, 200, 40, 40, 20);

        private static string Mm(double m) => Math.Round(m * 1000).ToString("0", Inv);
        private static string N(double x, int d = 2) => x.ToString("0." + new string('#', d), Tr);
        public static string KotYazi(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Inv);

        // ------------------------------------------------------------------ yardımcılar
        private static void Olc(Cizim c, double x1, double y1, double x2, double y2, double ofs, string metin = null)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (l < 1e-6) return;
            double nx = -(y2 - y1) / l, ny = (x2 - x1) / l;
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x1, y1, x2, y2, x1 + nx * ofs, y1 + ny * ofs, null, metin ?? Mm(l), Yh);
        }
        private static void Zincir(Cizim c, IList<double> u, double v, double ofs, bool yatay = true)
        {
            for (int i = 0; i + 1 < u.Count; i++)
            {
                if (u[i + 1] - u[i] < 1e-6) continue;
                if (yatay) Olc(c, u[i], v, u[i + 1], v, ofs); else Olc(c, v, u[i + 1], v, u[i], ofs);
            }
        }
        private static void KotIsareti(Cizim c, double x, double y, double kot, bool sag = true)
        {
            double k = 100 / c.S, R = 0.0652 * k, e = 0.087 * k, s = sag ? 1 : -1;
            string m = KotYazi(kot);
            double uz = Math.Max(0.40, 0.078 + m.Length * 0.052 + 0.05) * k;
            c.Daire(Katmanlar.KotCizgi, x, y, R);
            (double, double)[] Ceyrek(double a0) => new[] { (x, y) }.Concat(Enumerable.Range(0, 7).Select(i => { double t = a0 + Math.PI / 2 * i / 6; return (x + R * Math.Cos(t), y + R * Math.Sin(t)); })).ToArray();
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(0)); c.Dolu(Katmanlar.KotCizgi, Ceyrek(Math.PI));
            c.Cizgi(Katmanlar.KotCizgi, x - s * e, y, x + s * (uz - e), y);
            c.Cizgi(Katmanlar.KotCizgi, x, y - e, x, y + e);
            c.Yazi(Katmanlar.Kot, x + s * 0.078 * k, y + 0.01 * k, 10, m, 0, sag ? 0 : 2);
        }
        private static void Baslik(Cizim c, string metin)
        {
            var b = c.Sinir();
            c.Ogeler.Add(new OYazi(Katmanlar.Baslik, (b.X0 + b.X1) / 2, b.Y0 - 48, 20, metin, 0, 1));
        }
        private static void BetonTarama(Cizim c, double u0, double v0, double u1, double v1, double ara)
        {
            double w = u1 - u0, h = v1 - v0;
            for (double d = ara; d < w + h; d += ara)
            {
                double ax = u0 + Math.Max(0, d - h), ay = v0 + Math.Min(d, h), bx = u0 + Math.Min(d, w), by = v0 + Math.Max(0, d - w);
                c.Cizgi(Katmanlar.Tarama, ax, ay, bx, by);
            }
        }
        private static void Not(Cizim c, double x, double y, string m, double h = Yh, int hiza = 0)
        {
            double yy = y; foreach (var s in Sar(m, 170)) { c.Yazi(Katmanlar.Yazi, x, yy, h, s, 0, hiza); yy -= h * 1.6 / c.S; }
        }
        /// <summary>Uzun metni sözcük sınırından en çok n karakterlik satırlara böler (DWG TEXT 256 karakter sınırı).</summary>
        private static List<string> Sar(string m, int n)
        {
            var l = new List<string>(); var sb = new System.Text.StringBuilder();
            foreach (var w in (m ?? "").Split(' '))
            {
                if (sb.Length > 0 && sb.Length + 1 + w.Length > n) { l.Add(sb.ToString()); sb.Clear(); }
                if (sb.Length > 0) sb.Append(' '); sb.Append(w);
            }
            if (sb.Length > 0) l.Add(sb.ToString());
            return l;
        }
        private static void KaynakIsaret(Cizim c, double u, double v, double yon = 1) { double k = 5 / c.S; c.Dolu(Katmanlar.Kaynak, (u, v), (u + k * yon, v), (u, v + k)); }
        /// <summary>Döndürülmüş dikdörtgen (merkez, genişlik u yönünde, yükseklik normal yönde, açı rad).</summary>
        private static void Dondur(Cizim c, Katman k, double x, double y, double w, double h, double a, double t = 0)
        {
            double ux = Math.Cos(a), uy = Math.Sin(a), nx = -uy, ny = ux;
            (double, double) P(double u, double v) => (x + ux * u + nx * v, y + uy * u + ny * v);
            c.Coklu(k, true, P(-w / 2, -h / 2), P(w / 2, -h / 2), P(w / 2, h / 2), P(-w / 2, h / 2));
            if (t > 0 && w > 2 * t && h > 2 * t) c.Coklu(k, true, P(-w / 2 + t, -h / 2 + t), P(w / 2 - t, -h / 2 + t), P(w / 2 - t, h / 2 - t), P(-w / 2 + t, h / 2 - t));
        }
        /// <summary>Çoklu çizginin d kadar sol (yukarı) ofseti; birleşimlerde gönye.</summary>
        private static List<(double X, double Y)> Ofset(IList<(double X, double Y)> p, double d)
        {
            var r = new List<(double, double)>();
            for (int i = 0; i < p.Count; i++)
            {
                (double, double) Nor(int a, int b) { double dx = p[b].X - p[a].X, dy = p[b].Y - p[a].Y, l = Math.Sqrt(dx * dx + dy * dy); return (-dy / l, dx / l); }
                var n1 = i > 0 ? Nor(i - 1, i) : Nor(0, 1); var n2 = i + 1 < p.Count ? Nor(i, i + 1) : n1;
                double mx = n1.Item1 + n2.Item1, my = n1.Item2 + n2.Item2, ml = Math.Sqrt(mx * mx + my * my); mx /= ml; my /= ml;
                double k = d / Math.Max(0.3, mx * n1.Item1 + my * n1.Item2);
                r.Add((p[i].X + mx * k, p[i].Y + my * k));
            }
            return r;
        }
        /// <summary>Yan dikmesiz kemer uçlarını çevre kirişi üstünde (z = zt) yatay keser: üst / alt kenar ilk ve son parçaları uzatılır.</summary>
        private static void UcKes(List<(double X, double Y)> u, List<(double X, double Y)> a, IsiklikGeometri o, double zt)
        {
            if (u.Count < 2) return;
            foreach (var l in new[] { u, a })
                foreach (var (i, j, dik) in new[] { (0, 1, o.DikmeSol), (l.Count - 1, l.Count - 2, o.DikmeSag) })
                {
                    if (dik > 0) continue;
                    double dx = l[i].X - l[j].X, dy = l[i].Y - l[j].Y;
                    if (Math.Abs(dy) < 1e-6 || Math.Abs(dy) < 0.25 * Math.Abs(dx)) continue;   // yatığa yakın mertek: düşey uç
                    double t = (zt - l[j].Y) / dy; l[i] = (l[j].X + dx * t, zt);
                }
        }

        private static void Balon(Cizim c, double x, double y, string ad)
        {
            double r = 0.28 * 100 / c.S;
            c.Daire(Katmanlar.AksBalon, x, y, r);
            c.Yazi(Katmanlar.AksYazi, x, y, 14, ad, 0, 1, true);
        }

        // ------------------------------------------------------------------ pafta
        public static IsiklikPafta Uret(IsiklikHesap h)
        {
            var p = new IsiklikPafta();
            MetrajHazirla(h, p);
            var plan = Plan(h); var en = Enine(h); var boy = Boyuna(h); var alin = h.Geo.AlinVar ? Alin(h) : null;
            var ayak = AyakDetay(h); var birl = AsikDetay(h); var kd = h.Geo.DikmeSol > 0 ? KirisDetay(h) : null;
            var vida = h.G.Kimyasal ? AnkrajVidaDetayi.Ciz(h.Duzen.D, h.Duzen.Hef, Math.Max(h.LevhaT, 6), h.G.AnkrajSinifi, KimyasalHarclar.Bul(h.G.KimyasalHarc).Ad, DwgYazici.OlcuStil, 9,
                AnkrajVidaDetayi.Notlar(h.Duzen.D, h.Duzen.Hef, Math.Max(h.LevhaT, 6), h.G.AnkrajSinifi, KimyasalHarclar.Bul(h.G.KimyasalHarc).Ad, KimyasalHarclar.Bul(h.G.KimyasalHarc).Tau, KimyasalHarclar.Bul(h.G.KimyasalHarc).Urunler)) : null;
            if (vida != null) Baslik(vida, $"ANKRAJ VİDASI DETAYI ({AnkrajVidaDetayi.Olcek})");
            var tab = Tablolar(h, p);
            p.Gorunusler["plan"] = plan; p.Gorunusler["enine"] = en;
            p.Gorunusler["boyuna"] = alin == null ? boy : Akis(new List<Cizim> { boy, alin }, 4000, 80);
            var det = new List<Cizim> { ayak }; if (kd != null) det.Add(kd); det.Add(birl); if (vida != null) det.Add(vida);
            p.Gorunusler["detay"] = Akis(det, 2600, 60);
            p.Gorunusler["tablo"] = tab;

            const double kenar = 50, antetH = 300;
            var g = h.G;
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, g.Blok, "ÇELİK IŞIKLIK"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "ÇELİK ÇATI IŞIKLIĞI",
                ["1:50"] = "1:50 - 1:20 - 1:5",
                ["S235"] = h.Celik.Ad,
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            var gorunus = new List<Cizim> { plan, en, boy }; if (alin != null) gorunus.Add(alin); gorunus.Add(ayak); if (kd != null) gorunus.Add(kd); gorunus.Add(birl); if (vida != null) gorunus.Add(vida); gorunus.Add(tab);
            const double ic = 30, bosluk = 25;
            double YukC(Cizim c) { var b = c.Sinir(); return b.Y1 - b.Y0 + 2 * ic; }
            double GenC(Cizim c) { var b = c.Sinir(); return b.X1 - b.X0 + 2 * ic; }
            double svH = PaftaYukseklik - 2 * kenar;
            while (gorunus.Max(YukC) > svH - 2 * kenar + 1e-6 || tabloYuk + 50 + antetH > svH - 50) svH += 500;
            double icH = svH - 2 * kenar;
            var sutunlar = new List<(double W, List<(double H, List<Cizim> L)> Satir)>();
            foreach (var c in gorunus)
            {
                double w = GenC(c), hh = YukC(c);
                var s = sutunlar.Count > 0 ? sutunlar[^1] : default;
                bool yeniSutun = sutunlar.Count == 0;
                if (!yeniSutun)
                {
                    var son = s.Satir[^1];
                    double satirW = son.L.Sum(GenC) + bosluk * son.L.Count;
                    if (satirW + w <= s.W + 1e-6 && hh <= son.H * 1.6 + 1e-6 && son.H <= hh * 1.6 + 1e-6) { son.L.Add(c); s.Satir[^1] = (Math.Max(son.H, hh), son.L); continue; }
                    double topH = s.Satir.Sum(r => r.H) + bosluk * s.Satir.Count;
                    if (w > s.W + 1e-6 && s.Satir.Count > 0 && topH + hh <= icH) { s.W = w; sutunlar[^1] = s; }
                    if (w <= s.W + 1e-6 && topH + hh <= icH + 1e-6) { s.Satir.Add((hh, new List<Cizim> { c })); continue; }
                    yeniSutun = true;
                }
                sutunlar.Add((w, new List<(double, List<Cizim>)> { (hh, new List<Cizim> { c }) }));
            }
            double x = 0;
            foreach (var (W, satirlar) in sutunlar)
            {
                double y = 0;
                double artH = Math.Max(0, icH - satirlar.Sum(q => q.H) - bosluk * (satirlar.Count - 1)) / satirlar.Count;
                for (int r = 0; r < satirlar.Count; r++)
                {
                    var (H, L) = satirlar[r]; H += artH;
                    double xx = x, artW = Math.Max(0, W - L.Sum(GenC) - bosluk * (L.Count - 1)) / L.Count;
                    for (int i = 0; i < L.Count; i++)
                    {
                        var c = L[i]; var b = c.Sinir();
                        double cw = i == L.Count - 1 ? x + W - xx : GenC(c) + artW;
                        p.Tum.Ekle(c, xx + (cw - (b.X1 - b.X0)) / 2 - b.X0, y - H + ic - b.Y0 + (H - YukC(c)) / 2);
                        p.Tum.Dikdortgen(Katmanlar.IcAntet, xx, y - H, xx + cw, y);
                        xx += cw + bosluk;
                    }
                    y -= H + bosluk;
                }
                x += W + bosluk;
            }
            var cb = p.Tum.Sinir();
            double ax0 = cb.X0 - kenar, ax1 = cb.X1 + kenar, ay1 = cb.Y1 + kenar, ay0 = ay1 - svH;
            double sx0 = ax1 + 25, sx1 = sx0 + SutunGen;
            p.Tum.Ekle(antet, sx0, ay0);
            p.Tum.Ogeler.Add(new OSablon(Katmanlar.PaftaAlan, sx0, ay0, sablonDegis));
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 365.6, ay0 + 75, 10, DateTime.Today.ToString("dd.MM.yyyy"), 0, 1, true);
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 431.2, ay0 + 17.5, 10, "1 / 1", 0, 1, true);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, sx0, ay0, sx1, ay0 + antetH);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, ax0, ay0, ax1, ay1);
            p.Tum.Dikdortgen(Katmanlar.PaftaIc, ax0 - 25, ay0 - 25, sx1 + 25, ay1 + 25);
            p.Tum.Dikdortgen(Katmanlar.Pafta, ax0 - 50, ay0 - 50, sx1 + 50, ay1 + 50);
            return p;
        }

        private static Cizim Akis(List<Cizim> liste, double maxGen, double ara)
        {
            var tum = new Cizim(); double x = 0, y = 0, satirH = 0;
            foreach (var c in liste)
            {
                var b = c.Sinir(); double w = b.X1 - b.X0, hh = b.Y1 - b.Y0;
                if (x > 0 && x + w > maxGen) { x = 0; y -= satirH + ara; satirH = 0; }
                tum.Ekle(c, x - b.X0, y - b.Y1);
                x += w + ara; satirH = Math.Max(satirH, hh);
            }
            return tum;
        }

        // ------------------------------------------------------------------ plan 1:50 (yatay: uzun açıklık y, düşey: kısa açıklık x)
        private static Cizim Plan(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S50 };
            bool par = h.G.ParapetVar;
            double Lx = o.Lx, Ly = o.Ly, tw = par ? h.G.ParapetKalinlik : 2 * Math.Max(0.30, o.Uzanti + 0.25), bk = o.Bk, ba = h.Ak.B / 1000, bm = h.Km.B / 1000, uz = o.Uzanti;
            if (par)
            {
                // parapet yüzleri (aks ± t/2)
                c.Dikdortgen(KParapet, -tw / 2, -tw / 2, Ly + tw / 2, Lx + tw / 2);
                c.Dikdortgen(KParapet, tw / 2, tw / 2, Ly - tw / 2, Lx - tw / 2);
            }
            else
            {
                // galeri boşluğu kenarı (döşeme kenarı) aksın içinde
                double dt = h.G.DosemeTasma;
                c.Dikdortgen(KParapet, dt, dt, Ly - dt, Lx - dt);
                c.Yazi(Katmanlar.Yazi, Ly * 0.3, Lx * 0.25, 12, "GALERİ BOŞLUĞU (döşeme kenarı)", 0, 1, true);
            }
            // taban levhaları (her ayakta)
            double lx2 = h.LevhaX / 2000, ly2 = h.LevhaY / 2000;
            var ayaklar = new List<(double Y, double X)>();
            foreach (var y in o.KemerY) { ayaklar.Add((y, 0)); ayaklar.Add((y, Lx)); }
            foreach (var (y, _, sol) in o.UzunKisaMertek) ayaklar.Add((y, sol ? 0 : Lx));
            foreach (var (x, _, alt) in o.KisaKisaMertek) ayaklar.Add((alt ? 0 : Ly, x));
            if (o.Tur == CatiBicimi.Kirma) foreach (var (y, x) in new[] { (0.0, 0.0), (0.0, Lx), (Ly, 0.0), (Ly, Lx) }) ayaklar.Add((y, x));
            foreach (var (y, x) in ayaklar)
            {
                bool kisa = o.Tur == CatiBicimi.Kirma && (y < 1e-6 || y > Ly - 1e-6) && x > 1e-6 && x < Lx - 1e-6;
                bool uc = !kisa && !h.G.ParapetVar && (y < 1e-6 || y > Ly - 1e-6);   // döşemeye oturan uç kemer ayağı: ankrajlar dışta
                double sa = h.Duzen.S / 2000, ra = h.Duzen.D / 2000;
                if (uc)
                {
                    double sy = y < 1e-6 ? -1 : 1, ya = h.UcYA / 1000, xa = h.UcS / 2000, ea = h.LevhaEa / 1000;
                    double x0 = x - Math.Max(xa + ea, h.Kk.H / 2000 + 0.01), x1 = x + Math.Max(xa + ea, h.Kk.H / 2000 + 0.01);
                    double y0 = y - sy * (ya + ea), y1 = y + sy * (h.Kk.B / 2000 + 0.01);
                    c.Dikdortgen(Katmanlar.Levha, Math.Min(y0, y1), x0, Math.Max(y0, y1), x1);
                    foreach (var s in new[] { -1.0, 1.0 }) c.Daire(Katmanlar.Ankraj, y - sy * ya, x + s * xa, ra);
                    continue;
                }
                double hx = kisa ? ly2 : lx2, hy = kisa ? lx2 : ly2;   // kısa kenar mertekleri y doğrultusunda
                double yy = y, xx = x;   // uç kemer ayakları da kemer (aks) hizasında
                c.Dikdortgen(Katmanlar.Levha, yy - hy, xx - hx, yy + hy, xx + hx);
                foreach (var s in new[] { -1.0, 1.0 }) { if (kisa) c.Daire(Katmanlar.Ankraj, yy, xx + s * sa, ra); else c.Daire(Katmanlar.Ankraj, yy + s * sa, xx, ra); }
            }
            foreach (var (x, _) in o.AlinDikme) foreach (var y in new[] { 0.0, Ly })
                {
                    double lw = h.Ad.H / 1000 + 0.06, lh = h.Ad.B / 1000 + 0.10, yy = y;   // alın dikmesi uç kemer düzleminde
                    c.Dikdortgen(Katmanlar.Levha, yy - lw / 2, x - lh / 2, yy + lw / 2, x + lh / 2);
                }
            // akslar ve balonlar
            double ak = tw / 2 + 0.9;
            foreach (var x in new[] { 0.0, Lx }) c.EksenCizgisi(Katmanlar.Aks, -ak, x, Ly + ak, x);   // akslar isimsiz (balon yok)
            foreach (var y in new[] { 0.0, Ly }) c.EksenCizgisi(Katmanlar.Aks, y, -ak, y, Lx + ak);
            // kemerler / çerçeveler
            foreach (var y in o.KemerY) c.Dikdortgen(KKemer, y - bk / 2, -uz, y + bk / 2, Lx + uz);
            var asikX = o.Profil.Where(q => q.Asik).Select(q => q.X).ToList();
            if (o.Tur != CatiBicimi.Kirma)
            {
                // aşıklar kemerler arasında
                for (int j = 0; j + 1 < o.KemerY.Count; j++)
                    foreach (var x in asikX)
                    {
                        double y0 = o.KemerY[j] + bk / 2, y1 = o.KemerY[j + 1] - bk / 2;
                        c.Dikdortgen(KAsik, y0, x - ba / 2, y1, x + ba / 2);
                    }
                // kaplama işareti (her gözde iki kısa eğik çizgi)
                var xs = new List<double> { 0 }; xs.AddRange(asikX.Where(x => x > 1e-6 && x < Lx - 1e-6)); xs.Add(Lx);
                for (int j = 0; j + 1 < o.KemerY.Count; j++)
                    for (int i = 0; i + 1 < xs.Count; i++)
                    {
                        double ym = (o.KemerY[j] + o.KemerY[j + 1]) / 2, xm = (xs[i] + xs[i + 1]) / 2, k = Math.Min(0.12, (xs[i + 1] - xs[i]) / 5);
                        foreach (var d in new[] { -0.03, 0.03 }) c.Cizgi(KKaplama, ym + d - k / 2, xm - k / 2, ym + d + k / 2, xm + k / 2);
                    }
                // alın dikmeleri
                foreach (var (x, _) in o.AlinDikme) foreach (var y in new[] { 0.0, Ly })
                    {
                        double hd = h.Ad.H / 1000, bd = h.Ad.B / 1000, yy = y;
                        c.Dikdortgen(KDikme, yy - hd / 2, x - bd / 2, yy + hd / 2, x + bd / 2);
                    }
            }
            else
            {
                double lr0 = Lx / 2, lr1 = Ly - Lx / 2;
                // kırma mertekleri (köşelerden mahya uçlarına), mahya
                var kose = new[] { (0.0, 0.0, lr0, Lx / 2), (0.0, Lx, lr0, Lx / 2), (Ly, 0.0, lr1, Lx / 2), (Ly, Lx, lr1, Lx / 2) };
                foreach (var (y0, x0, y1, x1) in kose)
                {
                    double dx = y1 - y0, dy = x1 - x0, l = Math.Sqrt(dx * dx + dy * dy), nx = -dy / l * bm / 2, ny = dx / l * bm / 2;
                    c.Coklu(KKirma, true, (y0 + nx, x0 + ny), (y1 + nx, x1 + ny), (y1 - nx, x1 - ny), (y0 - nx, x0 - ny));
                }
                // aşık halkaları (saçaktan d uzaklıkta; son halka mahya)
                foreach (var d in o.HalkaD)
                {
                    if (d >= Lx / 2 - 1e-6) { if (lr1 > lr0 + 1e-6) c.Dikdortgen(KAsik, lr0, Lx / 2 - ba / 2, lr1, Lx / 2 + ba / 2); continue; }
                    c.Dikdortgen(KAsik, d - ba / 2, d - ba / 2, Ly - d + ba / 2, Lx - d + ba / 2);
                    c.Dikdortgen(KAsik, d + ba / 2, d + ba / 2, Ly - d - ba / 2, Lx - d - ba / 2);
                }
                // kısa mertekler
                foreach (var (y, run, sol) in o.UzunKisaMertek) { double x0 = sol ? 0 : Lx - run, x1 = sol ? run : Lx; c.Dikdortgen(KKemer, y - bk / 2, x0, y + bk / 2, x1); }
                foreach (var (x, run, alt) in o.KisaKisaMertek) { double y0 = alt ? 0 : Ly - run, y1 = alt ? run : Ly; c.Dikdortgen(KKemer, y0, x - bk / 2, y1, x + bk / 2); }
            }
            // kesit çizgileri
            double ym0 = o.KemerY.Count > 1 ? (o.KemerY[o.KemerY.Count / 2 - 1] + o.KemerY[o.KemerY.Count / 2]) / 2 : Ly / 2;
            c.Kesikli(Katmanlar.KesitKesik, ym0, -tw / 2 - 0.5, ym0, Lx + tw / 2 + 0.5);
            c.Yazi(Katmanlar.Baslik, ym0 + 0.12, -tw / 2 - 0.55, 16, "A", 0, 0, true); c.Yazi(Katmanlar.Baslik, ym0 + 0.12, Lx + tw / 2 + 0.55, 16, "A", 0, 0, true);
            double xb = asikX.Count > 1 ? (asikX[asikX.Count / 2 - 1] + asikX[asikX.Count / 2]) / 2 : Lx / 2;
            if (o.Tur == CatiBicimi.Kirma) xb = Lx / 2 + 0.25;
            c.Kesikli(Katmanlar.KesitKesik, -tw / 2 - 0.5, xb, Ly + tw / 2 + 0.5, xb);
            c.Yazi(Katmanlar.Baslik, -tw / 2 - 0.55, xb + 0.12, 16, "B", 0, 2, true); c.Yazi(Katmanlar.Baslik, Ly + tw / 2 + 0.55, xb + 0.12, 16, "B", 0, 0, true);
            // ölçüler: kemer aralıkları (üst), aşık izdüşümleri (sol), akslar
            var yz = new List<double> { 0 };
            if (o.Tur == CatiBicimi.Kirma) { yz.AddRange(o.UzunKisaMertek.Where(q => q.Sol).Select(q => q.Y)); yz.AddRange(o.KemerY); }
            else yz.AddRange(o.KemerY);
            yz.Add(Ly); yz = yz.Distinct().OrderBy(v => v).ToList();
            Zincir(c, yz, Lx + tw / 2, 0.45);
            Olc(c, 0, Lx + tw / 2, Ly, Lx + tw / 2, 0.85);
            var xz = new List<double> { 0 }; xz.AddRange(o.Tur == CatiBicimi.Kirma ? o.HalkaD : asikX); xz.Add(Lx); xz = xz.Where(v => v <= Lx + 1e-9).Distinct().OrderBy(v => v).ToList();
            Zincir(c, xz, -tw / 2, 0.45, false);
            Olc(c, -tw / 2, Lx, -tw / 2, 0, 0.85);
            // etiketler
            double ye = o.KemerY.Count > 1 ? o.KemerY[1] : Ly / 2;
            int nk = o.KemerY.Count;
            c.Etiket(ye, Lx * 0.30, ye + 0.9, Lx + tw / 2 + 1.35, $"K: {(o.Tur == CatiBicimi.Tonoz ? "kemer" : "mertek")} {h.Kk.Gorunen} ({nk} adet)");
            if (asikX.Count > 0 || o.HalkaD.Count > 0)
            {
                double xa = o.Tur == CatiBicimi.Kirma ? o.HalkaD[0] : asikX[asikX.Count / 2];
                double yy = o.Tur == CatiBicimi.Kirma ? Ly / 2 : (o.KemerY[0] + o.KemerY[1]) / 2;
                c.Etiket(yy, xa, yy + 0.6, -tw / 2 - 1.1, $"A: aşık {h.Ak.Gorunen}, üstü kemer üstüyle aynı hizada");
            }
            c.Etiket(Ly * 0.75, Lx, Ly * 0.75 + 0.5, Lx + tw / 2 + 1.35, $"TL: {(o.DikmeSol > 0 ? "dikme" : "kemer")} ayağı taban levhası PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0}, {h.Duzen.Tanim}");
            if (o.Tur == CatiBicimi.Kirma) c.Etiket(Lx / 4, Lx / 4, Lx / 4 + 0.6, -tw / 2 - 1.1 - 0.35, $"KM: kırma merteği {h.Km.Gorunen}");
            if (o.AlinVar) c.Etiket(0.08, o.AlinDikme[0].X, -tw / 2 - 1.2, o.AlinDikme[0].X + 0.4, $"AD: alın dikmesi {h.Ad.Gorunen}");
            Not(c, 0, -tw / 2 - 1.75, $"Kaplama: {h.Kap.Ad}. Akslar {(h.G.ParapetVar ? "betonarme parapet eksenleri" : $"verilen açıklık çizgileri; döşeme (galeri boşluğu) kenarı aksın {Mm(h.G.DosemeTasma)} mm içinde")}. Her ayak kendi taban levhasıyla {(h.G.Kimyasal ? "kimyasal" : "gömülü")} 2 ankrajla {(h.G.ParapetVar ? "parapete" : "döşemeye")} bağlanır (çevre kirişi yok)." + (o.Uzanti > 0 ? $" Kirişler dikme dış yüzünden {Mm(h.G.KirisTasma)} mm taşar." : ""), 9);
            Baslik(c, "IŞIKLIK PLANI (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ mesnet betonu (parapet ya da döşeme)
        /// <summary>u aksındaki mesnet: parapet (aks ortalı duvar + dış döşeme) ya da döşeme (galeri kenarı aksın dt içinde). dis: −1 sol, +1 sağ.</summary>
        private static void Mesnet(Cizim c, IsiklikHesap h, double u, int dis, double tabanBoy, double tara = 0.06)
        {
            var g = h.G;
            if (g.ParapetVar)
            {
                double tw = g.ParapetKalinlik, hp = g.ParapetYukseklik;
                c.Dikdortgen(KParapet, u - tw / 2, -hp, u + tw / 2, 0);
                BetonTarama(c, u - tw / 2, -hp, u + tw / 2, 0, tara);
                double d0 = dis < 0 ? u - tw / 2 - tabanBoy : u + tw / 2, d1 = dis < 0 ? u - tw / 2 : u + tw / 2 + tabanBoy;
                c.Dikdortgen(KParapet, d0, -hp - 0.25, d1, -hp);
                BetonTarama(c, d0, -hp - 0.25, d1, -hp, tara);
                c.Dikdortgen(KParapet, u - tw / 2, -hp - 0.25, u + tw / 2, -hp);
                double kx = dis < 0 ? d0 : d1;
                c.Cizgi(Katmanlar.Mimari, kx, -hp - 0.32, kx, -hp + 0.07);
            }
            else
            {
                double ts = g.DosemeKalinlik, dt = g.DosemeTasma;
                double d0 = dis < 0 ? u - tabanBoy : u - dt, d1 = dis < 0 ? u + dt : u + tabanBoy;
                c.Dikdortgen(KParapet, d0, -ts, d1, 0);
                BetonTarama(c, d0, -ts, d1, 0, tara);
                double kx = dis < 0 ? d0 : d1;
                c.Cizgi(Katmanlar.Mimari, kx, -ts - 0.07, kx, 0.07);
            }
        }
        private static double MesnetAlt(IsiklikHesap h) => h.G.ParapetVar ? h.G.ParapetYukseklik + 0.25 : h.G.DosemeKalinlik;
        private static double MesnetKenar(IsiklikHesap h) => h.G.ParapetVar ? h.G.ParapetKalinlik / 2 : 0.25;

        /// <summary>Çoklu çizgi üzerinde x'teki y (ara değer).</summary>
        private static double YAra(IList<(double X, double Y)> l, double x)
        {
            for (int i = 0; i + 1 < l.Count; i++)
                if (x >= Math.Min(l[i].X, l[i + 1].X) - 1e-9 && x <= Math.Max(l[i].X, l[i + 1].X) + 1e-9)
                    return Math.Abs(l[i + 1].X - l[i].X) < 1e-9 ? l[i].Y : l[i].Y + (l[i + 1].Y - l[i].Y) * (x - l[i].X) / (l[i + 1].X - l[i].X);
            return x < l[0].X ? l[0].Y : l[^1].Y;
        }

        // ------------------------------------------------------------------ enine kesit 1:20
        private static Cizim Enine(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S20 }; var g = h.G;
            double hk = o.Hk, z0 = o.Z0, ka = (h.Kap.ToplamT + 12) / 1000, tk = h.Kk.Tw / 1000, ke = MesnetKenar(h), ma = MesnetAlt(h);
            Mesnet(c, h, 0, -1, 0.6); Mesnet(c, h, o.Lx, 1, 0.6);
            var ax = o.Profil.Select(q => (q.X, q.Z)).ToList();
            var cx = o.Cati.Select(q => (q.X, q.Z)).ToList();
            var ust = Ofset(ax, hk / 2);
            var eu = Ofset(cx, hk / 2); var ea = Ofset(cx, -hk / 2);
            UcKes(eu, ea, o, z0);
            c.Coklu(KKemer, false, eu.ToArray()); c.Coklu(KKemer, false, ea.ToArray());
            c.Cizgi(KKemer, eu[0].X, eu[0].Y, ea[0].X, ea[0].Y); c.Cizgi(KKemer, eu[^1].X, eu[^1].Y, ea[^1].X, ea[^1].Y);
            for (int i = 0; i + 1 < cx.Count; i++) c.Kesikli(Katmanlar.Gizli, cx[i].X, cx[i].Z, cx[i + 1].X, cx[i + 1].Z, 6, 4);
            // taban levhaları, ankrajlar, yan dikmeler (kiriş altına kadar), kiriş içi berkitmeler
            double lx = h.LevhaX / 1000, d = h.Duzen.D / 1000;
            foreach (var (u, dik) in new[] { (0.0, o.DikmeSol), (o.Lx, o.DikmeSag) })
            {
                c.Dikdortgen(Katmanlar.Levha, u - lx / 2, 0, u + lx / 2, z0);
                c.Dikdortgen(Katmanlar.Ankraj, u - d / 2, -h.Duzen.Hef / 1000, u + d / 2, z0 + 0.02);
                if (dik > 0)
                {
                    double zb = YAra(ea, u);
                    c.Dikdortgen(KKemer, u - hk / 2, z0, u + hk / 2, zb);
                    foreach (var s in new[] { -1.0, 1.0 }) c.Kesikli(Katmanlar.Gizli, u + s * (hk / 2 - tk), zb, u + s * (hk / 2 - tk), YAra(eu, u + s * (hk / 2 - tk)), 4, 3);
                }
            }
            // aşıklar (kesit), kaplama
            for (int i = 0; i < o.Profil.Count; i++)
            {
                if (!o.Profil[i].Asik) continue;
                double tl = i > 0 ? Math.Atan2(ax[i].Z - ax[i - 1].Z, ax[i].X - ax[i - 1].X) : Math.Atan2(ax[1].Z - ax[0].Z, ax[1].X - ax[0].X);
                double tr = i + 1 < ax.Count ? Math.Atan2(ax[i + 1].Z - ax[i].Z, ax[i + 1].X - ax[i].X) : tl, t = (tl + tr) / 2;
                double ha = h.Ak.H / 1000, off = hk / 2 - ha / 2;
                // uçtaki aşık kiriş içine taşmasın diye dikmeli biçimde dikme ekseninde, dikmesizde ayak üstünde
                Dondur(c, KAsik, ax[i].X - Math.Sin(t) * off, ax[i].Z + Math.Cos(t) * off, h.Ak.B / 1000, ha, t, h.Ak.Tw / 1000);
            }
            var kap1 = Ofset(cx, hk / 2 + 0.008); var kap2 = Ofset(cx, hk / 2 + ka);
            c.Coklu(KKaplama, false, kap1.ToArray()); c.Coklu(KKaplama, false, kap2.ToArray());
            // gergi
            if (g.Gergi) { double zg = o.DikmeSol > 0 ? z0 + 0.05 : ax[0].Z - hk / 2 + 0.02; c.Cizgi(KGergi, ax[0].X + hk / 2, zg, ax[^1].X - hk / 2, zg); c.Etiket(o.Lx * 0.35, zg, o.Lx * 0.35 + 0.3, zg - 0.25, $"Gergi Ø{g.GergiCap} + gerdirme (her kemerde)"); }
            // kotlar
            KotIsareti(c, -ke - 0.55, 0, g.AltKot, false);
            if (g.ParapetVar) KotIsareti(c, -ke - 0.55, -g.ParapetYukseklik, g.AltKot - g.ParapetYukseklik, false);
            KotIsareti(c, o.Lx + ke + 0.35, o.H, h.TepeKot);
            KotIsareti(c, o.Lx / 2, o.H + ka + 0.50, h.TepeKot + ka);
            c.Cizgi(Katmanlar.KotCizgi, o.Lx / 2, o.H + ka, o.Lx / 2, o.H + ka + 0.50);
            // ölçüler
            Olc(c, 0, -ma, o.Lx, -ma, -0.35);
            Olc(c, o.Lx + ke + 0.25, 0, o.Lx + ke + 0.25, o.H, -0.25);
            if (o.Tur != CatiBicimi.Duz) Olc(c, o.Lx / 2, ax[0].Z, o.Lx / 2, o.Zc, 0.12, $"f = {Mm(o.F)}");
            if (!g.ParapetVar) { Olc(c, 0, -ma, g.DosemeTasma, -ma, -0.15); Olc(c, o.Lx - g.DosemeTasma, -ma, o.Lx, -ma, -0.15); }
            else Olc(c, -ke, -g.ParapetYukseklik, -ke, 0, 0.25);
            if (o.Uzanti > 0)
            {
                double zt = eu[0].Y + 0.03;
                Olc(c, cx[0].X, zt, -hk / 2, zt, 0.10); Olc(c, o.Lx + hk / 2, zt, cx[^1].X, zt, 0.10);
                if (o.DikmeSol > 0) Olc(c, -hk / 2 - 0.12, z0, -hk / 2 - 0.12, YAra(ea, 0), 0.0, Mm(YAra(ea, 0) - z0));
            }
            // aşık aralıkları (kemer boyunca kiriş boyları)
            for (int i = 0; i + 1 < ax.Count; i++)
            {
                double l = Math.Sqrt(Math.Pow(ax[i + 1].X - ax[i].X, 2) + Math.Pow(ax[i + 1].Z - ax[i].Z, 2));
                if (i % Math.Max(1, ax.Count / 8) == 0 || ax.Count <= 10) Olc(c, ust[i].X, ust[i].Y, ust[i + 1].X, ust[i + 1].Y, 0.16 + ka, Mm(l));
            }
            // etiketler
            int mi = Math.Max(1, o.Profil.Count / 4);
            var al = Ofset(ax, -hk / 2);
            c.Etiket(al[mi].X, al[mi].Y, al[mi].X + 0.35, al[mi].Y - 0.45, $"{(o.Tur == CatiBicimi.Tonoz ? "Kemer" : "Mertek")} {h.Kk.Gorunen}" + (o.Tur == CatiBicimi.Tonoz ? $", R = {Mm(o.R)} (eksen)" : o.Tur == CatiBicimi.Duz ? $", eğim %{g.DuzEgim:0.#}" : $", eğim {o.Alfa:0.#}°"));
            int ai = o.Profil.FindIndex(q => q.Asik && q.X > o.Lx * 0.55 && q.X < o.Lx - 0.05); if (ai < 0) ai = o.Profil.Count / 2;
            c.Etiket(ust[ai].X, ust[ai].Y - 0.02, ust[ai].X + 0.45, ust[ai].Y + 0.85, $"Aşık {h.Ak.Gorunen} (kaplamaya dik)");
            var kp = Ofset(ax, hk / 2 + ka); int ki = ai > 1 ? ai - 1 : ai;
            c.Etiket(kp[ki].X, kp[ki].Y, kp[ki].X - 0.4, kp[ki].Y + 0.55, h.Kap.Ad);
            if (o.DikmeSol > 0) c.Etiket(o.Lx + hk / 2, (z0 + YAra(ea, o.Lx)) / 2, o.Lx + ke + 0.5, YAra(ea, o.Lx) - 0.05, $"Yan dikme {h.Kk.Gorunen} (kiriş altına kaynaklı)");
            c.Etiket(o.Lx + lx / 2, z0 / 2, o.Lx + ke + 0.5, z0 + 0.20, $"Taban levhası PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0}");
            c.Etiket(o.Lx, -0.06, o.Lx + ke + 0.5, -0.30, $"{(g.Kimyasal ? "Kimyasal" : "Gömülü")} ankraj 2 M{h.Duzen.D:0}, hef {h.Duzen.Hef:0}");
            c.Etiket(o.Lx + 0.3, -ma / 2, o.Lx + ke + 0.5, -ma / 2 - 0.45, g.ParapetVar ? $"Betonarme parapet {Mm(g.ParapetKalinlik)} (mevcut)" : $"Betonarme döşeme {Mm(g.DosemeKalinlik)} (mevcut)");
            Baslik(c, "A-A ENİNE KESİT (1:20)");
            return c;
        }

        // ------------------------------------------------------------------ boyuna kesit 1:50
        private static Cizim Boyuna(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S50 };
            double hk = o.Hk, bk = o.Bk, z0 = o.Z0, ka = (h.Kap.ToplamT + 12) / 1000, ke = MesnetKenar(h), ma = MesnetAlt(h), ly = h.LevhaY / 1000;
            Mesnet(c, h, 0, -1, 0.8); Mesnet(c, h, o.Ly, 1, 0.8);
            double ze0 = o.Profil.Min(q => q.Z) - hk / 2;
            void Ayak(double y) { double yy = y; c.Dikdortgen(Katmanlar.Levha, yy - ly / 2, 0, yy + ly / 2, z0); }
            if (o.Tur != CatiBicimi.Kirma)
            {
                foreach (var y in o.KemerY) { double y0 = y - bk / 2, y1 = y + bk / 2; c.Dikdortgen(KKemer, y0, z0, y1, o.H); Ayak(y); }
                foreach (var q in o.Profil.Where(q => q.Asik).Select(q => q.Z + hk / 2).Distinct())
                    c.Cizgi(KAsik, bk, q - h.Ak.H / 1000, o.Ly - bk, q - h.Ak.H / 1000);
                c.Cizgi(KKaplama, 0, o.H + ka, o.Ly, o.H + ka);
            }
            else
            {
                double r0 = o.Lx / 2, r1 = o.Ly - o.Lx / 2;
                var kon = new[] { (0.0, o.Ze), (r0, o.Zc), (r1, o.Zc), (o.Ly, o.Ze) };
                c.Coklu(KKirma, false, kon.Select(q => (q.Item1, q.Item2 + hk / 2)).ToArray());
                c.Coklu(KKirma, false, kon.Select(q => (q.Item1, q.Item2 - hk / 2)).ToArray());
                foreach (var y in o.KemerY) { c.Dikdortgen(KKemer, y - bk / 2, ze0, y + bk / 2, o.H); Ayak(y); }
                foreach (var (y, _, sol) in o.UzunKisaMertek.Where(q => q.Sol)) { double zt = o.Ze + o.F * Math.Min(y, o.Ly - y) / (o.Lx / 2) + hk / 2; c.Dikdortgen(KKemer, y - bk / 2, ze0, y + bk / 2, zt); Ayak(y); }
                foreach (var d in o.HalkaD) { double z = o.Ze + o.F * d / (o.Lx / 2) + hk / 2 - h.Ak.H / 1000; c.Cizgi(KAsik, d, z, o.Ly - d, z); }
                c.Coklu(KKaplama, false, kon.Select(q => (q.Item1, q.Item2 + hk / 2 + ka)).ToArray());
            }
            KotIsareti(c, -ke - 0.9, 0, h.G.AltKot, false);
            KotIsareti(c, o.Ly + ke + 0.4, o.H, h.TepeKot);
            var yz = new List<double> { 0 }; yz.AddRange(o.KemerY);
            if (o.Tur == CatiBicimi.Kirma) yz.AddRange(o.UzunKisaMertek.Where(q => q.Sol).Select(q => q.Y));
            yz.Add(o.Ly); yz = yz.Distinct().OrderBy(v => v).ToList();
            Zincir(c, yz, -ma, -0.5);
            Olc(c, 0, -ma, o.Ly, -ma, -1.0);
            Olc(c, o.Ly + ke + 0.2, 0, o.Ly + ke + 0.2, o.H, -0.4);
            Baslik(c, "B-B BOYUNA KESİT (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ alın görünüşü 1:20
        private static Cizim Alin(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S20 };
            double hk = o.Hk, z0 = o.Z0, hd = h.Ad.H / 1000, bd = h.Ad.B / 1000, ha = h.Ak.H / 1000;
            c.Cizgi(KParapet, -0.3, 0, o.Lx + 0.3, 0);
            var ax = o.Cati.Select(q => (q.X, q.Z)).ToList();
            var ust = Ofset(ax, hk / 2); var alt = Ofset(ax, -hk / 2);
            UcKes(ust, alt, o, z0);
            c.Coklu(KKemer, false, ust.ToArray()); c.Coklu(KKemer, false, alt.ToArray());
            foreach (var (u, dik) in new[] { (0.0, o.DikmeSol), (o.Lx, o.DikmeSag) })
            {
                c.Dikdortgen(Katmanlar.Levha, u - h.LevhaX / 2000, 0, u + h.LevhaX / 2000, z0);
                if (dik > 0) c.Dikdortgen(KKemer, u - hk / 2, z0, u + hk / 2, YAra(alt, u));
            }
            // alt kayıt (dikmeler arasında, levha üstünde) ve dikmeler
            var xs = new List<double> { o.DikmeSol > 0 ? hk / 2 : 0.05 }; xs.AddRange(o.AlinDikme.Select(q => q.X)); xs.Add(o.Lx - (o.DikmeSag > 0 ? hk / 2 : 0.05));
            for (int i = 0; i + 1 < xs.Count; i++) c.Dikdortgen(KAsik, xs[i] + (i > 0 ? bd / 2 : 0), z0, xs[i + 1] - (i + 2 < xs.Count ? bd / 2 : 0), z0 + ha);
            foreach (var (x, hh) in o.AlinDikme)
            {
                c.Dikdortgen(Katmanlar.Levha, x - bd / 2 - 0.05, 0, x + bd / 2 + 0.05, z0);
                c.Dikdortgen(KDikme, x - bd / 2, z0, x + bd / 2, YAra(alt, x));
            }
            foreach (var z in o.AlinKayit)
            {
                double x0 = 0, x1 = o.Lx;
                for (double x = 0; x <= o.Lx / 2; x += 0.005) if (YAra(alt, x) > z + ha / 2) { x0 = x; break; }
                for (double x = o.Lx; x >= o.Lx / 2; x -= 0.005) if (YAra(alt, x) > z + ha / 2) { x1 = x; break; }
                c.Dikdortgen(KAsik, x0, z - ha / 2, x1, z + ha / 2);
            }
            var xz = new List<double> { 0 }; xz.AddRange(o.AlinDikme.Select(q => q.X)); xz.Add(o.Lx);
            Zincir(c, xz, 0, -0.3);
            if (o.AlinKayit.Count > 0) { var zz = new List<double> { z0 }; zz.AddRange(o.AlinKayit); Zincir(c, zz, -0.15, 0.3, false); }
            c.Etiket(o.AlinDikme[0].X, z0 + 0.2, -0.5, z0 + 0.6, $"Alın dikmesi {h.Ad.Gorunen}, aralık {Mm(o.AlinAralik)}, ayağında levha + 2 ankraj");
            c.Etiket(xs[0] + 0.15, z0 + ha / 2, -0.5, z0 + 0.25, $"Alt kayıt {h.Ak.Gorunen}");
            if (o.AlinKayit.Count > 0) c.Etiket(o.Lx * 0.7, o.AlinKayit[0], o.Lx + 0.2, o.AlinKayit[0] - 0.25, $"Yatay kayıt {h.Ak.Gorunen}");
            Not(c, 0, -0.75, "Alın yüzü: uç kemer, alt kayıt, dikmeler ve kayıtlarla 4 kenarından tutulan düşey cam / polikarbon.", 9);
            Baslik(c, "ALIN GÖRÜNÜŞÜ (1:20)");
            return c;
        }

        // ------------------------------------------------------------------ ayak – döşeme (parapet) birleşimi 1:5: kesit + levha planı
        private static Cizim AyakDetay(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S5 }; var z = h.Duzen; var g = h.G;
            double hk = o.Hk, bk = o.Bk, tk = h.Kk.Tw / 1000, d = z.D / 1000, hef = z.Hef / 1000, t = h.LevhaT / 1000, grout = 0.015;
            double lx = h.LevhaX / 1000, ly = h.LevhaY / 1000, sa = z.S / 1000;
            bool dik = o.DikmeSol > 0;
            double cIc = h.CIc / 1000;                     // ankraj ekseninden galeri boşluğu kenarına (+x içe)
            double alt = g.ParapetVar ? -Math.Max(hef + 0.08, 0.25) : -g.DosemeKalinlik;
            // beton: parapette iki yüz, döşemede iç kenar + dış taraf
            double b0 = g.ParapetVar ? -g.ParapetKalinlik / 2 : -0.30, b1 = cIc;
            c.Dikdortgen(KParapet, b0, alt, b1, 0);
            BetonTarama(c, b0, alt, b1, 0, 0.025);
            c.Cizgi(Katmanlar.Mimari, b0 - 0.02, alt, b1 + 0.02, alt);
            c.Dikdortgen(Katmanlar.Tarama, -lx / 2, 0, lx / 2, grout);
            double zb = grout, zt = zb + t;
            c.Dikdortgen(Katmanlar.Levha, -lx / 2, zb, lx / 2, zt);
            // ankraj (kesit düzlemi ankraj ekseninden; ayak arkada) + pul + somun
            var (pd, pt) = AnkrajVidaDetayi.Pul(z.D); var (ss, sm) = AnkrajVidaDetayi.Somun(z.D);
            c.Dikdortgen(Katmanlar.Ankraj, -d / 2, -hef, d / 2, zt + pt / 1000 + sm / 1000 + AnkrajVidaDetayi.Tasma(z.D) / 1000);
            c.Dikdortgen(Katmanlar.Levha, -pd / 2000, zt, pd / 2000, zt + pt / 1000);
            c.Dikdortgen(Katmanlar.Ankraj, -ss / 2000, zt + pt / 1000, ss / 2000, zt + pt / 1000 + sm / 1000);
            // ayak: yan dikme (düşey) ya da kemer ucu (yatay kesilmiş)
            double lk = 0.30;
            double th = dik ? Math.PI / 2 : Math.Atan2(o.Profil[1].Z - o.Profil[0].Z, o.Profil[1].X - o.Profil[0].X);
            double ux = Math.Cos(th), uy = Math.Sin(th), nx = -uy, ny = ux, xK0, xK1;
            if (dik) { c.Dikdortgen(KKemer, -hk / 2, zt, hk / 2, zt + lk); c.Kesikli(Katmanlar.Gizli, -hk / 2 + tk, zt, -hk / 2 + tk, zt + lk, 4, 3); c.Kesikli(Katmanlar.Gizli, hk / 2 - tk, zt, hk / 2 - tk, zt + lk, 4, 3); xK0 = -hk / 2; xK1 = hk / 2; }
            else if (th > 20 * Math.PI / 180 && !h.KusAgzi)
            {
                (double X, double Y) Kes(double v) { double px = nx * v, pz = zt + ny * v, tt = (zt - pz) / uy; return (px + ux * tt, zt); }
                var a = Kes(-hk / 2); var b = Kes(hk / 2);
                c.Coklu(KKemer, true, a, (a.X + ux * lk, a.Y + uy * lk), (a.X + ux * lk + nx * hk, a.Y + uy * lk + ny * hk), b);
                xK0 = Math.Min(a.X, b.X); xK1 = Math.Max(a.X, b.X);
            }
            else
            {
                double x0 = -lx / 2 + 0.015;
                (double, double) P(double u, double v) => (x0 + ux * u + nx * v, zt + uy * u + ny * v);
                c.Coklu(KKemer, true, P(0, 0), P(lk, 0), P(lk, hk), (x0, zt + hk / Math.Cos(th)));
                xK0 = x0; xK1 = Math.Min(lx / 2 - 0.015, x0 + lk);
            }
            KaynakIsaret(c, xK0, zt, -1); KaynakIsaret(c, xK1, zt, 1);
            // ölçüler (kesit)
            Olc(c, -lx / 2, zt + 0.01, lx / 2, zt + 0.01, dik ? lk + 0.04 : 0.12);
            Olc(c, b1 + 0.03, 0, b1 + 0.03, -hef, -0.04, $"hef {z.Hef:0}");
            Olc(c, 0, alt - 0.02, b1, alt - 0.02, -0.03, Mm(cIc) + (g.ParapetVar ? "" : " (döşeme kenarına)"));
            if (g.ParapetVar) Olc(c, b0, alt - 0.02, 0, alt - 0.02, -0.03);
            c.Etiket(0, -hef * 0.6, b0 - 0.08, -hef * 0.6 - 0.05, $"{(g.Kimyasal ? "Kimyasal ankraj" : "Gömülü ankraj")} M{z.D:0} ({g.AnkrajSinifi}), hef {z.Hef:0}");
            c.Etiket(-lx / 2, zb + t / 2, b0 - 0.08, zt + 0.05, $"Taban levhası PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0}, delik Ø{AnkrajVidaDetayi.DelikCapi(z.D, false) + 2:0}");
            c.Etiket(lx / 2, grout / 2, b1 + 0.10, 0.03, "10–20 mm rötresiz harç (grout)");
            c.Etiket(dik ? hk / 2 : xK1 + ux * lk * 0.6 + nx * hk, dik ? zt + lk * 0.6 : zt + uy * lk * 0.6 + ny * hk, b1 + 0.10, zt + 0.22, $"{(dik ? "Yan dikme" : o.Tur == CatiBicimi.Tonoz ? "Kemer" : "Mertek")} {h.Kk.Gorunen}, çevre köşe kaynağı a{h.AKemer:0.#}");
            c.Etiket(b1 - 0.02, alt / 2, b1 + 0.10, alt / 2 - 0.04, g.ParapetVar ? $"Betonarme parapet {Mm(g.ParapetKalinlik)}, {g.Beton}" : $"Betonarme döşeme, {g.Beton} (galeri boşluğu kenarı)");
            Not(c, b0, alt - 0.10, "Kesit: ankraj ekseninden, kemer düzleminde (ayak arkada).", 9);
            // levha planı (sağda): x kemer düzleminde, y uzun doğrultu
            double px0 = b1 + 0.55, py0 = -0.05 - ly / 2;
            c.Dikdortgen(Katmanlar.Levha, px0 - lx / 2, py0 - ly / 2, px0 + lx / 2, py0 + ly / 2);
            double ph = dik ? hk : Math.Min(hk / Math.Max(0.5, Math.Sin(th)), lx - 0.03);
            c.Dikdortgen(KKemer, px0 - ph / 2, py0 - bk / 2, px0 + ph / 2, py0 + bk / 2);
            if (dik) c.Dikdortgen(KKemer, px0 - ph / 2 + tk, py0 - bk / 2 + tk, px0 + ph / 2 - tk, py0 + bk / 2 - tk);
            foreach (var s in new[] { -1.0, 1.0 }) { c.Daire(Katmanlar.Ankraj, px0, py0 + s * sa / 2, d / 2); c.Daire(Katmanlar.Ankraj, px0, py0 + s * sa / 2, pd / 2000); }
            c.Kesikli(Katmanlar.Gizli, px0 + cIc, py0 - ly / 2 - 0.04, px0 + cIc, py0 + ly / 2 + 0.04, 6, 4);
            Zincir(c, new[] { py0 - ly / 2, py0 - sa / 2, py0 + sa / 2, py0 + ly / 2 }, px0 - lx / 2 - 0.02, 0.03, false);
            Olc(c, px0 - lx / 2, py0 - ly / 2 - 0.02, px0 + lx / 2, py0 - ly / 2 - 0.02, -0.03);
            c.Yazi(Katmanlar.Yazi, px0, py0 + ly / 2 + 0.06, 10, "LEVHA PLANI", 0, 1);
            c.Yazi(Katmanlar.Yazi, px0 + cIc + 0.01, py0 - ly / 2 - 0.06, 8, g.ParapetVar ? "parapet yüzü" : "döşeme kenarı", 0, 0);
            Baslik(c, $"{(dik ? "DİKME" : "KEMER AYAĞI")} – {(g.ParapetVar ? "PARAPET" : "DÖŞEME")} BİRLEŞİMİ (1:5)");
            return c;
        }

        // ------------------------------------------------------------------ dikme – kiriş birleşimi 1:5 (sol saçak, kemer düzleminde)
        private static Cizim KirisDetay(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S5 };
            double hk = o.Hk, tk = h.Kk.Tw / 1000, ta = Math.Max(5, h.Kk.Tw) / 1000, uz = o.Uzanti, ka = h.Kap.ToplamT / 1000;
            double th = Math.Atan2(o.Profil[1].Z - o.Profil[0].Z, o.Profil[1].X - o.Profil[0].X), ux = Math.Cos(th), uy = Math.Sin(th), nx = -uy, ny = ux;
            double l1 = 0.45;                               // kiriş görünen boyu (dikme ekseninden içe)
            (double, double) K(double s, double v) => (s * ux + nx * v, s * uy + ny * v);   // eksen orijini: dikme ekseni ∩ kiriş ekseni
            double s0 = -uz / Math.Max(Math.Abs(ux), 1e-6);
            // kiriş: alt / üst kenar, uç kapak levhası
            c.Coklu(KKemer, false, K(s0, hk / 2), K(l1, hk / 2)); c.Coklu(KKemer, false, K(s0, -hk / 2), K(l1, -hk / 2));
            c.Coklu(KKemer, false, K(s0, hk / 2 - tk), K(l1, hk / 2 - tk)); c.Coklu(KKemer, false, K(s0, -hk / 2 + tk), K(l1, -hk / 2 + tk));
            c.Coklu(Katmanlar.Levha, true, K(s0, -hk / 2), K(s0, hk / 2), K(s0 - ta, hk / 2), K(s0 - ta, -hk / 2));
            c.Cizgi(Katmanlar.Mimari, K(l1, hk / 2 + 0.02).Item1, K(l1, hk / 2 + 0.02).Item2, K(l1, -hk / 2 - 0.02).Item1, K(l1, -hk / 2 - 0.02).Item2);
            // berkitme levhaları kiriş içinde, dikme yan yüzleri hizasında
            foreach (var x in new[] { -hk / 2 + tk / 2, hk / 2 - tk / 2 })
            {
                double s = x / Math.Max(Math.Abs(ux), 1e-6);
                c.Coklu(Katmanlar.Levha, false, K(s, -hk / 2 + tk), K(s, hk / 2 - tk));
            }
            // dikme: kiriş alt yüzünden aşağı
            double zAlt(double x) { double s = (x - uy * hk / 2) / ux; return s * uy - ux * hk / 2; }
            double hd = 0.30, zl = zAlt(-hk / 2), zr = zAlt(hk / 2), zmin = Math.Min(zl, zr) - hd;
            c.Coklu(KKemer, false, (-hk / 2, zl), (-hk / 2, zmin)); c.Coklu(KKemer, false, (hk / 2, zr), (hk / 2, zmin));
            c.Kesikli(Katmanlar.Gizli, -hk / 2 + tk, zl, -hk / 2 + tk, zmin, 4, 3); c.Kesikli(Katmanlar.Gizli, hk / 2 - tk, zr, hk / 2 - tk, zmin, 4, 3);
            c.Cizgi(Katmanlar.Mimari, -hk / 2 - 0.02, zmin, hk / 2 + 0.02, zmin);
            KaynakIsaret(c, -hk / 2, zl, -1); KaynakIsaret(c, hk / 2, zr, 1);
            // saçak aşığı (dikme ekseninde, kiriş üstü hizasında, arkada) ve kaplama
            double ha = h.Ak.H / 1000, ba = h.Ak.B / 1000;
            var (ax0, az0) = K(0, hk / 2 - ha / 2);
            Dondur(c, Katmanlar.Gizli, ax0, az0, ba, ha, th);
            c.Coklu(KKaplama, false, K(s0, hk / 2 + 0.008), K(l1, hk / 2 + 0.008)); c.Coklu(KKaplama, false, K(s0, hk / 2 + 0.008 + ka), K(l1, hk / 2 + 0.008 + ka));
            // ölçüler
            var p1 = K(s0, hk / 2);
            Olc(c, p1.Item1, p1.Item2 + 0.06, -hk / 2, p1.Item2 + 0.06, 0.03, Mm(uz - hk / 2));
            Olc(c, -hk / 2, zmin - 0.02, hk / 2, zmin - 0.02, -0.03);
            Olc(c, l1 * ux + 0.04, K(l1, -hk / 2).Item2, l1 * ux + 0.04, K(l1, hk / 2).Item2, -0.03);
            // etiketler
            c.Etiket(K(0.30, 0).Item1, K(0.30, hk / 2).Item2, 0.55, K(0.30, hk / 2).Item2 + 0.12, $"Taşıyıcı kiriş {h.Kk.Gorunen}, dikme üstünden kesintisiz");
            c.Etiket(-hk / 2, (zl + zmin) / 2, -uz - 0.20, (zl + zmin) / 2 - 0.05, $"Yan dikme {h.Kk.Gorunen}, üst ucu kiriş altına " + (h.DikmeKirisTam ? "tam nüfuziyetli küt kaynak" : $"çevre köşe kaynağı a{h.ADikmeKiris:0.#}"));
            c.Etiket(K(s0 - ta / 2, -hk / 4).Item1, K(s0, -hk / 4).Item2, -uz - 0.20, K(s0, -hk / 2).Item2 - 0.10, $"Uç kapak levhası PL{Math.Max(5, h.Kk.Tw):0}, çevresi kaynaklı");
            c.Etiket(hk / 2 - tk / 2, K(0, 0).Item2, 0.55, K(0, 0).Item2 - 0.10, $"Berkitme levhası PL{Math.Max(6, h.Kk.Tw):0} (2 adet, dikme yüzleri hizasında)");
            c.Etiket(ax0, az0, 0.55, az0 + 0.25, $"Saçak aşığı {h.Ak.Gorunen} (arkada)");
            Baslik(c, "DİKME – KİRİŞ BİRLEŞİMİ (1:5)");
            return c;
        }


        // ------------------------------------------------------------------ aşık – kemer birleşimi ve kaplama 1:5 (kemere dik kesit)
        private static Cizim AsikDetay(IsiklikHesap h)
        {
            var o = h.Geo; var c = new Cizim { S = S5 };
            double hk = o.Hk, bk = o.Bk, tk = h.Kk.Tw / 1000, ha = h.Ak.H / 1000, ba = h.Ak.B / 1000, ta = h.Ak.Tw / 1000, l = 0.22;
            double t = h.Kap.ToplamT / 1000, cont = 0.008;
            // kemer kesiti (ortada)
            c.Dikdortgen(KKemer, -bk / 2, -hk / 2, bk / 2, hk / 2); c.Dikdortgen(KKemer, -bk / 2 + tk, -hk / 2 + tk, bk / 2 - tk, hk / 2 - tk);
            // aşıklar iki yanda (boyuna görünüş), üstü kemer üstüyle aynı hizada
            foreach (var s in new[] { -1.0, 1.0 })
            {
                double x0 = s * bk / 2, x1 = s * (bk / 2 + l);
                c.Coklu(KAsik, false, (x0, hk / 2), (x1, hk / 2)); c.Coklu(KAsik, false, (x0, hk / 2 - ha), (x1, hk / 2 - ha));
                c.Kesikli(Katmanlar.Gizli, x0, hk / 2 - ta, x1, hk / 2 - ta, 6, 4); c.Kesikli(Katmanlar.Gizli, x0, hk / 2 - ha + ta, x1, hk / 2 - ha + ta, 6, 4);
                KaynakIsaret(c, x0, hk / 2 - ha, s); KaynakIsaret(c, x0, hk / 2 - 0.005, s);
                // kaplama + conta
                double k0 = s * (bk / 2 + 0.006), k1 = s * (bk / 2 + l);
                c.Dikdortgen(KKaplama, Math.Min(k0, k1), hk / 2 + cont, Math.Max(k0, k1), hk / 2 + cont + t);
                if (h.Kap.Cam && h.Kap.Isicam) { double ti = h.Kap.Dis.Sum() / 1000; c.Cizgi(KKaplama, Math.Min(k0, k1), hk / 2 + cont + t - ti, Math.Max(k0, k1), hk / 2 + cont + t - ti); }
                c.Dikdortgen(Katmanlar.Tarama, s > 0 ? bk / 2 - 0.004 : -bk / 2 - 0.016, hk / 2, s > 0 ? bk / 2 + 0.016 : -bk / 2 + 0.004, hk / 2 + cont);
            }
            // baskı profili
            double bw = Math.Max(bk + 0.03, 0.06), bh = 0.012, zb = hk / 2 + cont + t;
            c.Dikdortgen(Katmanlar.Levha, -bw / 2, zb + 0.004, bw / 2, zb + 0.004 + bh);
            c.Dikdortgen(Katmanlar.Tarama, -bw / 2, zb, -bw / 2 + 0.012, zb + 0.004); c.Dikdortgen(Katmanlar.Tarama, bw / 2 - 0.012, zb, bw / 2, zb + 0.004);
            c.Cizgi(Katmanlar.Ankraj, 0, zb + 0.004 + bh, 0, hk / 2 - tk - 0.005);
            // ölçüler ve etiketler
            Olc(c, -bk / 2, -hk / 2 - 0.02, bk / 2, -hk / 2 - 0.02, -0.03);
            Olc(c, bk / 2 + l + 0.02, hk / 2, bk / 2 + l + 0.02, -hk / 2, 0.03);
            Olc(c, -bk / 2 - l - 0.02, hk / 2, -bk / 2 - l - 0.02, hk / 2 - ha, -0.03);
            c.Etiket(0, zb + 0.004 + bh, 0.10, zb + 0.07, "Alüminyum baskı profili + EPDM conta, paslanmaz vida (≤ 300 mm aralık)");
            c.Etiket(bk / 2 + l * 0.7, zb - t / 2, bk / 2 + l + 0.06, zb + 0.03, h.Kap.Ad);
            c.Etiket(-bk / 2 - l * 0.6, hk / 2 - ha / 2, -bk / 2 - l - 0.06, hk / 2 - ha - 0.04, $"Aşık {h.Ak.Gorunen}, çevre köşe kaynağı a{h.AAsik:0.#}");
            c.Etiket(0, -hk / 4, -bk / 2 - l - 0.06, -hk / 2 - 0.06, $"{(o.Tur == CatiBicimi.Tonoz ? "Kemer" : "Mertek")} {h.Kk.Gorunen}");
            c.Etiket(bk / 2 + 0.006, hk / 2 + cont / 2, bk / 2 + l + 0.06, hk / 2 - 0.04, "EPDM taşıyıcı conta (kemer ve aşık üstünde)");
            Not(c, -bk / 2 - l, -hk / 2 - 0.10, "Kemere dik kesit. Aşık ekseni kemer düzlemine dik; kaplama kemer ve aşıklar üstünde 4 kenarından mesnetli.", 9);
            Baslik(c, "AŞIK – KEMER BİRLEŞİMİ VE KAPLAMA (1:5)");
            return c;
        }

        // ------------------------------------------------------------------ metraj
        private static void MetrajHazirla(IsiklikHesap h, IsiklikPafta p)
        {
            var o = h.Geo; double g9 = 1;
            void Ekle(string poz, Kesit k, string tanim, int adet, double boy, double topBoy = -1)
            {
                double tb = topBoy >= 0 ? topBoy : adet * boy;
                if (tb <= 1e-6) return;
                p.Metraj.Add((poz, $"{tanim} {k.Gorunen}", adet, boy, tb * k.G * g9));
                p.Boya.Add(($"{tanim} {k.Ad}", tb, k.Cevre, k.Kutu.IcCevre, tb * k.Cevre, tb * (k.Cevre + k.Kutu.IcCevre)));
            }
            double lk = o.Gelisim + o.DikmeSol + o.DikmeSag + 2 * o.Uzanti;
            int nk = o.KemerY.Count;
            Ekle("K", h.Kk, o.Tur == CatiBicimi.Tonoz ? "Kemer (bükülmüş)" : "Mertek", nk, lk);
            int na = o.Profil.Count(q => q.Asik);
            if (o.Tur != CatiBicimi.Kirma)
            {
                double la = o.Ly - nk * o.Bk;
                Ekle("A", h.Ak, "Aşık (kemerler arası parçalar)", na, la);
                p.KaplamaAlan = o.Gelisim * o.Ly + 2 * AlinAlan(o) + (o.DikmeSol + o.DikmeSag) * o.Ly;
                if (o.AlinVar)
                {
                    Ekle("AD", h.Ad, "Alın dikmesi", o.AlinDikme.Count * 2, o.AlinDikme.Average(q => q.H), o.AlinDikme.Sum(q => q.H) * 2);
                    double kayit = 0;
                    foreach (var zk in o.AlinKayit) { int n = 0; for (double x = 0; x <= o.Lx; x += 0.01) if (o.ZEksen(x) - o.Hk / 2 > zk) n++; kayit += n * 0.01; }
                    if (kayit > 0) Ekle("AK", h.Ak, "Alın yatay kaydı", o.AlinKayit.Count * 2, kayit / Math.Max(1, o.AlinKayit.Count), kayit * 2);
                }
            }
            else
            {
                double alfa = o.Alfa * Math.PI / 180, la = 0;
                foreach (var d in o.HalkaD) la += d >= o.Lx / 2 - 1e-6 ? o.Lr : 2 * (o.Ly - 2 * d) + 2 * (o.Lx - 2 * d);
                Ekle("A", h.Ak, "Aşık (yatay halkalar + mahya)", o.HalkaD.Count, la / Math.Max(1, o.HalkaD.Count), la);
                double km = Math.Sqrt(o.Lh * o.Lh + o.F * o.F);
                Ekle("KM", h.Km, "Kırma merteği", 4, km);
                double kisa = o.UzunKisaMertek.Sum(q => q.Run) + o.KisaKisaMertek.Sum(q => q.Run);
                Ekle("KK", h.Kk, "Kısa mertek", o.UzunKisaMertek.Count + o.KisaKisaMertek.Count, kisa / Math.Max(1, o.UzunKisaMertek.Count + o.KisaKisaMertek.Count) / Math.Cos(alfa), kisa / Math.Cos(alfa));
                p.KaplamaAlan = o.Lx * o.Ly / Math.Cos(alfa) + 2 * (o.Lx + o.Ly) * (o.DikmeSol);
            }
            if (h.G.Gergi)
            {
                double d = double.Parse(h.G.GergiCap, Inv), kg = Math.PI * d * d / 4e6 * 7850;
                p.Metraj.Add(("G", $"Gergi Ø{d:0} dişli çubuk + gerdirme", nk, o.Lx, nk * o.Lx * kg));
            }
            // levhalar: ayak taban levhaları, alın dikmesi levhaları, kiriş uç kapakları ve berkitmeler
            int ayak = (o.Tur == CatiBicimi.Kirma ? nk + o.UzunKisaMertek.Count / 2 + o.KisaKisaMertek.Count / 2 + 2 : nk) * 2;
            double kgL = h.LevhaX / 1000 * h.LevhaY / 1000 * h.LevhaT / 1000 * 7850;
            p.Metraj.Add(("TL", $"Ayak taban levhası PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0}", ayak, 0, ayak * kgL));
            p.Boya.Add(("Taban levhaları (üst yüz + kenarlar)", 0, 0, 0, ayak * (h.LevhaX * h.LevhaY + 2 * (h.LevhaX + h.LevhaY) * h.LevhaT) / 1e6, ayak * (h.LevhaX * h.LevhaY + 2 * (h.LevhaX + h.LevhaY) * h.LevhaT) / 1e6));
            int nad = o.AlinDikme.Count * 2;
            double lad = (h.Ad.H + 60) / 1000, wad = (h.Ad.B + 100) / 1000;
            if (nad > 0) p.Metraj.Add(("AL", $"Alın dikmesi taban levhası PL{lad * 1000:0}×{wad * 1000:0}×10", nad, 0, nad * lad * wad * 0.010 * 7850));
            if (o.Uzanti > 0)
            {
                double tkp = Math.Max(5, h.Kk.Tw), tb = Math.Max(6, h.Kk.Tw);
                p.Metraj.Add(("UK", $"Kiriş uç kapak levhası PL{h.Kk.H:0}×{h.Kk.B:0}×{tkp:0}", 2 * nk, 0, 2 * nk * h.Kk.H * h.Kk.B * tkp * 7.85e-6));
                p.Metraj.Add(("BL", $"Kiriş içi berkitme levhası PL{h.Kk.H - 2 * h.Kk.Tw:0}×{h.Kk.B - 2 * h.Kk.Tw:0}×{tb:0} (dikme hizasında)", 4 * nk, 0, 4 * nk * (h.Kk.H - 2 * h.Kk.Tw) * (h.Kk.B - 2 * h.Kk.Tw) * tb * 7.85e-6));
            }
            var z = h.Duzen;
            p.Baglanti.Add(("AN", $"{(h.G.Kimyasal ? "Kimyasal ankraj saplaması" : "Gömülü ankraj saplaması")} M{z.D:0} ({h.G.AnkrajSinifi}) L = {(h.G.Kimyasal ? AnkrajVidaDetayi.Boy(z.D, z.Hef, h.LevhaT) : z.Hef + h.LevhaT + 60):0} mm, hef {z.Hef:0} + somun + pul (ayak başına 2)", ayak * 2 + nad * 2));
            p.Baglanti.Add(("BP", $"Alüminyum baskı profili + EPDM conta (kemer ve aşık üstleri), toplam ≈ {(nk * o.Gelisim + na * o.Ly).ToString("0", Inv)} m", 1));
        }

        private static double AlinAlan(IsiklikGeometri o)
        {
            double a = 0;
            for (int i = 0; i + 1 < o.Profil.Count; i++) a += (o.Profil[i + 1].X - o.Profil[i].X) * ((o.Profil[i].Z + o.Profil[i + 1].Z) / 2 + o.Hk / 2 - o.Z0);
            return Math.Max(0, a);
        }

        // ------------------------------------------------------------------ tablolar
        private static Cizim Tablolar(IsiklikHesap h, IsiklikPafta p)
        {
            var c = new Cizim(); var g = h.G; var o = h.Geo; var z = h.Duzen;
            double w = SutunGen + 250, y = 0, sh = 26;
            void Bas(string t) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y); c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, t, 0, 1, true); y -= sh + 6; }
            void Satir(double[] oran, params string[] hucre)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); double x = 0;
                for (int i = 0; i < hucre.Length; i++) { if (i > 0) c.Cizgi(Katmanlar.Tablo, x, y - sh, x, y); c.Yazi(Katmanlar.TabloYazi, x + 6, y - sh / 2, 10, hucre[i], 0, 0, true); x += w * oran[i]; }
                y -= sh;
            }
            var iki = new[] { 0.28, 0.72 };
            Bas("IŞIKLIK BİLGİLERİ");
            Satir(iki, "Biçim / açıklıklar", $"{g.Bicim}; {N(o.Lx)} × {N(o.Ly)} m ({(g.ParapetVar ? "parapet aksları" : "verilen akslar")}), {o.KemerY.Count} {(o.Tur == CatiBicimi.Tonoz ? "kemer" : "mertek")}, aralık {N(h.AsikAciklik)} m");
            Satir(iki, "Kotlar", $"alt ({(g.ParapetVar ? "parapet" : "döşeme")} üstü) {KotYazi(g.AltKot)}, çelik tepe {KotYazi(h.TepeKot)} (H = {N(o.H)} m), kemer yüksekliği f = {N(o.F)} m" + (o.Tur == CatiBicimi.Tonoz ? $", R = {N(o.R, 3)} m" : $", eğim {o.Alfa:0.#}°"));
            Satir(iki, "Kaplama", $"{h.Kap.Ad}; ağırlık {N(h.GKap)} kN/m², aşık aralığı ≤ {N(h.PanelB)} m, alan ≈ {N(p.KaplamaAlan, 1)} m²");
            Satir(iki, "Profiller", $"kemer {h.Kk.Gorunen}, aşık {h.Ak.Gorunen}, taban levhası PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0}" + (o.Tur == CatiBicimi.Kirma ? $", kırma {h.Km.Gorunen}" : "") + (o.AlinVar ? $", alın dikmesi {h.Ad.Gorunen}" : ""));
            Satir(iki, "Kar", $"TS 498:2021 bölge {g.KarBolgesiNo}, rakım {g.Rakim:0} m: Sk = {N(h.Sk)} kN/m²; şekil katsayısı {(o.Tur == CatiBicimi.Tonoz ? $"0,8 / μ3 = {N(h.Mu3)}" : $"μ1 = {N(h.Mu1)}")} (TS EN 1991-1-3)");
            Satir(iki, "Rüzgâr / deprem", $"vb,0 = {g.RuzgarHizi:0} m/s, arazi {g.Arazi}, qp = {N(h.Qp, 3)} kN/m² (ze {N(h.Ze, 1)} m); cp,net +{N(h.CpBasinc)} / {N(h.CpEmme)}; deprem Fe = {N(h.CE, 3)}·W");
            Satir(iki, "Malzeme", $"Çelik {h.Celik.Ad}, {(g.ParapetVar ? "parapet" : "döşeme")} betonu {g.Beton}, ankraj {g.AnkrajSinifi}, elektrot E42");
            Satir(iki, "Mesnet", $"{(g.Gergi ? $"kemer altı gergi Ø{g.GergiCap}, " : "itki ankrajlarla betonarmeye, ")}her ayakta taban levhası + {z.Tanim} ({(g.Kimyasal ? KimyasalHarclar.Bul(g.KimyasalHarc).Ad : "döküm öncesi gömülü")}); çevre kirişi yok");
            if (g.Kimyasal) Satir(iki, "Uygun ürünler", KimyasalHarclar.Bul(g.KimyasalHarc).Urunler);
            y -= 12;
            Bas("NOTLAR");
            foreach (var n in new[]
            {
                g.ParapetVar ? "Tüm ölçüler mm, kotlar m'dir. Açıklıklar betonarme parapet akslarındandır; imalattan önce yerinde ölçülerek kontrol edilecektir." : $"Tüm ölçüler mm, kotlar m'dir. Açıklıklar verilen akslardandır; galeri boşluğu (döşeme) kenarı her yanda aksın {Mm(g.DosemeTasma)} mm içindedir. İmalattan önce yerinde ölçülecektir.",
                $"Çevre kirişi yoktur: her {(o.DikmeSol > 0 ? "dikme" : "kemer ayağı")} kendi taban levhasıyla 10–20 mm rötresiz harç üzerine oturur ve iki ankrajla {(g.ParapetVar ? "parapete" : "döşemeye")} bağlanır (dikme – döşeme birleşim detayı)." + (o.DikmeSol > 0 ? $" Taşıyıcı kiriş dikme üstünden kesintisiz geçer, dikme dış yüzünden en az {Mm(g.KirisTasma)} mm taşar, ucu kapak levhasıyla kapatılır; kiriş içinde dikme yüzleri hizasında berkitme levhaları vardır." : ""),
                o.Tur == CatiBicimi.Tonoz ? $"Kemerler eksen yarıçapı R = {Mm(o.R)} mm'ye göre silindirle soğuk bükülür; aşık düğümlerinin koordinatları tabloda verilmiştir. Bükme sonrası yüzeyde ezilme / dalga kabul edilmez." : "Mertek birleşimleri (mahya, kırım) tam nüfuziyetli küt kaynakla yapılır.",
                "Aşıklar kemerler arasına, üst yüzleri kemer üstüyle aynı hizada (kaplama ikisine birden oturur) yerleştirilir ve çevrelerinden köşe kaynağıyla bağlanır.",
                h.Kap.Cam ? "Cam: yatay / eğik camda iç (alt) cam lamine olmalıdır (kırılınca düşmez). Cam panelleri 4 kenarından EPDM conta üzerine oturur, alüminyum baskı profiliyle tutulur; cam – çelik teması olmaz, kenar boşluğu ≥ 5 mm." :
                                "Polikarbon: kanallar eğim yönünde; panel uçları üstte delikli toz bandı, altta delikli bant + U profil ile kapatılır. Isıl genleşme için vida delikleri genişletilir, profil içinde 3 mm/m boşluk bırakılır.",
                $"Kaplama birleşimleri, taban levhaları çevresi ve {(g.ParapetVar ? "parapet üst kotu" : "döşeme kenarı")} su yalıtımı (membran / sac dönüş) mimari detaya göre yapılır; yağmur suyu galeri boşluğu dışına atılır.",
                "Çelik yüzeyler Sa 2½ temizlik sonrası 1 kat epoksi astar + 2 kat poliüretan son kat boya ya da sıcak daldırma galvaniz ile korunur; kutu profil uçları kapatılır.",
                "Bakım: ışıklık üstüne doğrudan basılmaz; temizlik ve bakım yürüme yolu / sepetli platformla yapılır.",
                g.Kimyasal ? "Kimyasal ankraj delikleri parapet donatısı taranarak açılır; donatı kesilmez. Delik temizliği ve kür süresi ürün föyüne göredir." : "Gömülü ankrajlar parapet betonu dökülmeden önce şablonla yerleştirilir ve parapet donatısına bağlanır.",
            }) foreach (var sat in Sar(n, 190)) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); c.Yazi(Katmanlar.TabloYazi, 6, y - sh / 2, 9, sat, 0, 0, true); y -= sh; }
            y -= 12;
            Bas("KEMER EKSENİ DÜĞÜM KOORDİNATLARI (mm, sol ayak ekseninden)");
            var dz = new[] { 0.10, 0.15, 0.15, 0.10, 0.15, 0.15, 0.20 };
            Satir(dz, "Düğüm", "x", "z", "Düğüm", "x", "z", "Aşık");
            var pr = o.Profil; int yari = (pr.Count + 1) / 2;
            for (int i = 0; i < yari; i++)
            {
                var a = pr[i]; var b = i + yari < pr.Count ? pr[i + yari] : null;
                Satir(dz, (i + 1).ToString(), Mm(a.X), Mm(a.Z - pr[0].Z), b == null ? "" : (i + yari + 1).ToString(), b == null ? "" : Mm(b.X), b == null ? "" : Mm(b.Z - pr[0].Z), (a.Asik ? "var" : "—") + (b == null ? "" : " / " + (b.Asik ? "var" : "—")));
            }
            y -= 12;
            Bas("ÇELİK METRAJI");
            var bes = new[] { 0.08, 0.46, 0.08, 0.12, 0.12, 0.14 };
            Satir(bes, "Poz", "Kesit / tanım", "Adet", "Boy (mm)", "Top. boy (m)", "Ağırlık (kg)");
            foreach (var (poz, tanim, adet, boy, kg) in p.Metraj) Satir(bes, poz, tanim, adet.ToString(), boy > 0 ? Mm(boy) : "—", boy > 0 ? (adet * boy).ToString("0.0", Tr) : "—", kg.ToString("0.0", Tr));
            Satir(bes, "", "TOPLAM (fire ve kaynak hariç)", "", "", "", p.CelikKg.ToString("0.0", Tr));
            foreach (var (poz, tanim, adet) in p.Baglanti) Satir(bes, poz, tanim, adet.ToString(), "—", "—", "—");
            Satir(bes, "KP", $"Kaplama: {h.Kap.Ad}", "", "", $"{p.KaplamaAlan.ToString("0.0", Tr)} m²", "—");
            y -= 12;
            Bas("BOYA METRAJI (YÜZEY ALANLARI)");
            var by = new[] { 0.42, 0.12, 0.18, 0.14, 0.14 };
            Satir(by, "Tanım", "Boy (m)", "Çevre dış / iç (m²/m)", "Dış (m²)", "Dış + iç (m²)");
            foreach (var b0 in p.Boya) Satir(by, b0.Tanim, b0.Boy.ToString("0.0", Tr), $"{b0.DisC.ToString("0.000", Tr)} / {b0.IcC.ToString("0.000", Tr)}", b0.Dis.ToString("0.0", Tr), b0.IcDis.ToString("0.0", Tr));
            Satir(by, "TOPLAM BOYA YÜZEYİ", "", "", p.Boya.Sum(q => q.Dis).ToString("0.0", Tr) + " m²", p.Boya.Sum(q => q.IcDis).ToString("0.0", Tr) + " m²");
            return c;
        }
    }
}
