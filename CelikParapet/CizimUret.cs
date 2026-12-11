using System.Globalization;
using CelikCati;

namespace CelikParapet
{
    public sealed class ParapetPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        public List<(string Poz, string Tanim, int Adet, double Boy, double Kg)> Metraj { get; } = new();
        public double CelikKg => Metraj.Sum(m => m.Kg);
        public List<(string Tanim, double Boy, double DisC, double IcC, double Dis, double IcDis)> Boya { get; } = new();
        public List<(string Poz, string Tanim, int Adet)> Baglanti { get; } = new();
    }

    /// <summary>Parapet paftası: plan, tipik kesit, arka yüz açılımı, dikme ayağı ve kuşak birleşim detayları, notlar ve metraj (diğer çelik programlarının düzeni).</summary>
    public static class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private const double S100 = 50, S50 = 100, S10 = 500, S5 = 1000;
        private const double Yh = 10;
        public const double SutunGen = 575, PaftaYukseklik = 4500;
        public static readonly Katman KParapet = new("PARAPET (BEYKENT)", 7, 60, 60, 60, 25);
        public static readonly Katman KBaba = new("BABA (BEYKENT)", 3, 20, 140, 60, 35);
        public static readonly Katman KDikme = new("CELIK DIKME (BEYKENT)", 5, 40, 70, 200, 35);
        public static readonly Katman KKusak = new("CELIK KUSAK (BEYKENT)", 4, 0, 140, 170, 25);
        public static readonly Katman KKaplama = new("KAPLAMA (BEYKENT)", 30, 214, 120, 20, 25);
        public static readonly Katman KKaplamaIc = new("ARKA KAPLAMA (BEYKENT)", 40, 200, 150, 60, 20);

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
        private static void KutuKesit(Cizim c, Katman k, double u, double v, double b, double h, double t)
        {
            c.Dikdortgen(k, u - b / 2, v - h / 2, u + b / 2, v + h / 2);
            if (t > 0 && b > 2 * t && h > 2 * t) c.Dikdortgen(k, u - b / 2 + t, v - h / 2 + t, u + b / 2 - t, v + h / 2 - t);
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
        private static void Not(Cizim c, double x, double y, string m, double h = Yh, int hiza = 0) => c.Yazi(Katmanlar.Yazi, x, y, h, m, 0, hiza);
        private static void KaynakIsaret(Cizim c, double u, double v, double yon = 1) { double k = 5 / c.S; c.Dolu(Katmanlar.Kaynak, (u, v), (u + k * yon, v), (u, v + k)); }

        // ------------------------------------------------------------------ pafta
        public static ParapetPafta Uret(ParapetHesap h)
        {
            var p = new ParapetPafta();
            MetrajHazirla(h, p);
            var plan = Plan(h); var kes = Kesit(h); var acl = Acilim(h); var ayak = AyakDetay(h); var bag = KusakBag(h);
            var vida = h.G.Kimyasal ? AnkrajVidaDetayi.Ciz(h.Duzen.D, h.Duzen.Hef, h.Duzen.T, h.G.AnkrajSinifi, KimyasalHarclar.Bul(h.G.KimyasalHarc).Ad, DwgYazici.OlcuStil, 9,
                AnkrajVidaDetayi.Notlar(h.Duzen.D, h.Duzen.Hef, h.Duzen.T, h.G.AnkrajSinifi, KimyasalHarclar.Bul(h.G.KimyasalHarc).Ad, KimyasalHarclar.Bul(h.G.KimyasalHarc).Tau, KimyasalHarclar.Bul(h.G.KimyasalHarc).Urunler)) : null;
            if (vida != null) Baslik(vida, $"ANKRAJ VİDASI DETAYI ({AnkrajVidaDetayi.Olcek})");
            var tab = Tablolar(h, p);
            p.Gorunusler["plan"] = plan; p.Gorunusler["kesit"] = kes; p.Gorunusler["acilim"] = acl;
            var det = new List<Cizim> { ayak, bag }; if (vida != null) det.Add(vida);
            p.Gorunusler["detay"] = Akis(det, 2600, 60);
            p.Gorunusler["tablo"] = tab;

            const double kenar = 50, antetH = 300;
            var g = h.G;
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, g.Blok, "ÇELİK PARAPET"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "ÇELİK PARAPET DİKME VE KUŞAKLARI",
                ["1:50"] = "1:100 - 1:10 - 1:5",
                ["S235"] = h.Celik.Ad,
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            var gorunus = new List<Cizim> { plan, acl, kes, ayak, bag }; if (vida != null) gorunus.Add(vida); gorunus.Add(tab);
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
                        p.Tum.Ekle(c, xx + (cw - (b.X1 - b.X0)) / 2 - b.X0, y - H + ic - b.Y0);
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

        // ------------------------------------------------------------------ plan 1:100
        private static Cizim Plan(ParapetHesap h)
        {
            var a = h.A; var hat = a.Hat; var c = new Cizim();
            var pts = hat.Noktalar(0, 0.05);
            double x0 = pts.Min(q => q.X), y0 = pts.Min(q => q.Y);
            c.S = S100; c.Ox = -x0 * S100; c.Oy = -y0 * S100;
            double kt = a.KaplamaTaraf, hc = h.Dk.H / 1000, bc = h.Dk.B / 1000, bk = h.Kk.B / 1000;
            double yuz = double.IsNaN(a.HatGenislik) ? h.BabaGen / 2 : a.HatGenislik / 2;
            // parapet yüzleri (baba hizası), kuşaklar, kaplamalar
            foreach (var s in new[] { -1.0, 1.0 }) c.Coklu(KParapet, hat.Kapali, hat.Noktalar(s * yuz).ToArray());
            foreach (var s in new[] { -1.0, 1.0 }) { c.Coklu(KKusak, hat.Kapali, hat.Noktalar(s * (hc / 2)).ToArray()); c.Coklu(KKusak, hat.Kapali, hat.Noktalar(s * (hc / 2 + bk)).ToArray()); }
            c.Coklu(KKaplama, hat.Kapali, hat.Noktalar(kt * h.ED).ToArray());
            if (h.KapI.Yuk > 0) c.Coklu(KKaplamaIc, hat.Kapali, hat.Noktalar(kt * h.EI).ToArray());
            // babalar ve dikmeler
            foreach (var d in h.Dikmeler)
            {
                var t = hat.Nokta(d.S); double tx = t.Tx, ty = t.Ty, nx = -ty, ny = tx;
                (double, double) P(double u, double v) => (d.B.X + tx * u + nx * v, d.B.Y + ty * u + ny * v);
                double gb = d.B.Boy / 2, gg = d.B.Gen / 2;
                c.Coklu(KBaba, true, P(-gb, -gg), P(gb, -gg), P(gb, gg), P(-gb, gg));
                c.Coklu(KDikme, true, P(-bc / 2, -hc / 2), P(bc / 2, -hc / 2), P(bc / 2, hc / 2), P(-bc / 2, hc / 2));
                var (lx, ly) = P(0, -kt * (yuz + 0.55));
                c.Yazi(Katmanlar.KolonIsmi, lx, ly, 12, d.Ad, 0, 1, true);
                var (bx, by) = P(0, -kt * (yuz + 0.85));
                c.Yazi(Katmanlar.Yazi, bx, by, 8, $"{d.Bolge} {N(d.Cp)}", 0, 1, true);
            }
            // dikme aralıkları (dış yanda, kiriş üzerinde; yayda yay boyu yazılır)
            for (int i = 0; i + 1 < h.Dikmeler.Count; i++)
            {
                var d1 = h.Dikmeler[i]; var d2 = h.Dikmeler[i + 1];
                double sm = (d1.S + d2.S) / 2; var tm = hat.Nokta(sm);
                double ofs = -kt * (yuz + 0.25);
                var p1 = hat.Nokta(d1.S); var p2 = hat.Nokta(d2.S);
                double yay = d2.S - d1.S, kir = h.Kiris(d1.S, d2.S);
                string m = Math.Abs(yay - kir) > 0.005 ? $"{Mm(yay)} (yay)" : Mm(yay);
                double ux = p2.X - p1.X, uy = p2.Y - p1.Y, l = Math.Sqrt(ux * ux + uy * uy); if (l < 1e-6) continue;
                double nx = -uy / l, ny = ux / l;
                // ölçü çizgisi hat dışına: orta nokta normali ile kiriş normalinin işaret uyumu
                double sg = Math.Sign(nx * -tm.Ty + ny * tm.Tx) * Math.Sign(ofs);
                double dd = Math.Abs(ofs) + Math.Abs((tm.X - (p1.X + p2.X) / 2) * nx + (tm.Y - (p1.Y + p2.Y) / 2) * ny);
                c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, p1.X, p1.Y, p2.X, p2.Y, (p1.X + p2.X) / 2 + nx * dd * sg, (p1.Y + p2.Y) / 2 + ny * dd * sg, null, m, Yh);
            }
            // yay yarıçapları
            double s0 = 0;
            foreach (var pr in hat.Parcalar)
            {
                if (pr.Yay) { var q = hat.Nokta(s0 + pr.L / 2); c.Yazi(Katmanlar.Yazi, q.X - q.Ty * kt * (yuz + 0.5), q.Y + q.Tx * kt * (yuz + 0.5), 10, $"R = {Mm(pr.R)} (eksen)", 0, 1, true); }
                s0 += pr.L;
            }
            // kaplama tarafı yazısı
            { var q = hat.Nokta(hat.L * 0.5); c.Yazi(Katmanlar.Yazi, q.X - q.Ty * kt * (yuz + 0.7), q.Y + q.Tx * kt * (yuz + 0.7), 12, "KAPLAMA TARAFI (" + h.KapD.Ad.Split(',')[0] + ")", Math.Atan2(q.Ty, q.Tx) * 180 / Math.PI is var an && (an > 90 || an < -90) ? an + 180 : an, 1, true); }
            Baslik(c, "PARAPET PLANI (1:100)");
            return c;
        }

        // ------------------------------------------------------------------ tipik kesit 1:10
        private static Cizim Kesit(ParapetHesap h)
        {
            var c = new Cizim { S = S10 }; var g = h.G; var z = h.Duzen;
            double hc = h.Dk.H / 1000, bk = h.Kk.B / 1000, hk = h.Kk.H / 1000, tk = h.Kk.Tw / 1000, td = h.Dk.Tw / 1000, bg = h.BabaGen, bh = h.BabaH, T = z.T / 1000;
            // kaplama tarafı solda (u < 0)
            double uD0 = -(hc / 2 + bk + g.DisBosluk / 1000), uD1 = uD0 - h.KapD.Kalinlik / 1000, uI0 = hc / 2 + bk + g.IcBosluk / 1000, uI1 = uI0 + h.KapI.Kalinlik / 1000;
            // döşeme ve baba
            c.Coklu(Katmanlar.Beton, false, (-0.55, -bh), (-bg / 2, -bh), (-bg / 2, 0), (bg / 2, 0), (bg / 2, -bh), (0.55, -bh));
            c.Cizgi(Katmanlar.Beton, -0.55, -bh - 0.15, 0.55, -bh - 0.15);
            BetonTarama(c, -bg / 2, -bh, bg / 2, 0, 0.05);
            // taban levhası, ankrajlar
            c.Dikdortgen(Katmanlar.Levha, -z.Bn / 2000, 0, z.Bn / 2000, T);
            foreach (var s in new[] { -1.0, 1.0 })
            {
                double u = s * z.Sn / 2000, d = z.D / 1000;
                c.Dikdortgen(Katmanlar.Ankraj, u - d / 2, -z.Hef / 1000, u + d / 2, T + 0.012 + d);
                c.Dikdortgen(Katmanlar.Ankraj, u - d * 0.9, T, u + d * 0.9, T + 0.004);
                c.Dikdortgen(Katmanlar.Ankraj, u - d * 0.85, T + 0.004, u + d * 0.85, T + 0.004 + 0.8 * d);
            }
            // dikme
            c.Dikdortgen(KDikme, -hc / 2, T, hc / 2, h.Hd);
            c.Kesikli(Katmanlar.Gizli, -hc / 2 + td, T, -hc / 2 + td, h.Hd); c.Kesikli(Katmanlar.Gizli, hc / 2 - td, T, hc / 2 - td, h.Hd);
            c.Dikdortgen(KDikme, -hc / 2, h.Hd - 0.006, hc / 2, h.Hd);
            KaynakIsaret(c, -hc / 2, T, -1); KaynakIsaret(c, hc / 2, T, 1);
            // kuşaklar ve kaplama askıları
            foreach (var zz in h.Kusaklar)
            {
                KutuKesit(c, KKusak, -(hc / 2 + bk / 2), zz, bk, hk, tk);
                KutuKesit(c, KKusak, hc / 2 + bk / 2, zz, bk, hk, tk);
                if (g.DisBosluk > 5) { c.Coklu(KKaplama, false, (-(hc / 2 + bk), zz + hk / 2 - 0.01), (uD0, zz + hk / 2 - 0.01), (uD0, zz + hk / 2 + 0.03)); }
            }
            // kaplamalar ve harpuşta
            c.Dikdortgen(KKaplama, uD1, h.KapAlt, uD0, h.KapUst);
            if (h.KapI.Yuk > 0) c.Dikdortgen(KKaplamaIc, uI0, h.KapAlt, Math.Max(uI1, uI0 + 0.004), h.KapUst);
            double hu = h.KapUst + 0.012, hl = uD1 - 0.03, hr = Math.Max(uI1, hc / 2 + bk) + 0.03;
            c.Coklu(Katmanlar.Levha, false, (hl, hu - 0.06), (hl, hu), (hr, hu + 0.02), (hr, hu - 0.04));
            // ölçüler: sağda kuşak zinciri, altta genişlikler
            var zl = new List<double> { 0 }; zl.AddRange(h.Kusaklar); zl.Add(h.Hd); if (h.KapUst > h.Hd + 0.005) zl.Add(h.KapUst);
            Zincir(c, zl, hr + 0.06, 0.06, false);
            Olc(c, hr + 0.20, -bh, hr + 0.20, 0, 0.0); Olc(c, hr + 0.20, 0, hr + 0.20, h.Hd, 0.0);
            Zincir(c, new[] { -(hc / 2 + bk), -hc / 2, hc / 2, hc / 2 + bk }, -bh - 0.04, -0.05);
            Olc(c, -bg / 2, -bh - 0.15, bg / 2, -bh - 0.15, -0.08);
            if (g.DisBosluk > 5) Olc(c, uD1, h.KapUst + 0.06, -(hc / 2 + bk), h.KapUst + 0.06, 0.05);
            // kotlar
            KotIsareti(c, -0.5, -bh, h.DosemeKot, true);
            KotIsareti(c, -0.5, 0, h.DosemeKot + bh, true);
            KotIsareti(c, -0.5, h.KapUst, h.UstKot, true);
            // etiketler
            double ex = hr + 0.45;
            c.Poz(0, h.Hd * 0.62, ex, h.Hd * 0.62, "D", $"{h.Dk.Gorunen} dikme");
            c.Poz(hc / 2 + bk / 2, h.Kusaklar[Math.Max(0, h.Kusaklar.Count - 2)], ex, h.Kusaklar[Math.Max(0, h.Kusaklar.Count - 2)] + 0.02, "K", $"{h.Kk.Gorunen} kuşak");
            c.Poz(z.Bn / 2000 - 0.01, T / 2, ex, 0.10, "TL", $"PL{z.Bn:0}×{z.Bt:0}×{z.T:0}");
            c.Poz(z.Sn / 2000, -z.Hef / 2000, ex, -0.12, "AN", $"M{z.D:0} {g.AnkrajSinifi}, hef {z.Hef:0}");
            c.Etiket(uD1, h.KapAlt + (h.KapUst - h.KapAlt) * 0.35, uD1 - 0.30, h.KapAlt + (h.KapUst - h.KapAlt) * 0.40, h.KapD.Ad.Split(',')[0]);
            if (h.KapI.Yuk > 0) c.Etiket(uI1, h.KapAlt + (h.KapUst - h.KapAlt) * 0.20, ex - 0.05, h.KapAlt + (h.KapUst - h.KapAlt) * 0.28, h.KapI.Ad);
            c.Etiket(0, -bh / 2, -0.45, -bh / 2 + 0.05, $"Betonarme baba {Mm(bg)}×{Mm(h.BabaBoy)}, h = {Mm(bh)}");
            c.Etiket(0, hu + 0.01, -0.45, hu + 0.12, "Harpuşta (sac, eğimli)");
            Not(c, -0.55, -bh - 0.40, "Kaplama tarafı solda gösterilmiştir. Kuşaklar dikme yan yüzlerinden sürekli geçer.", 9);
            Baslik(c, "TİPİK PARAPET KESİTİ (1:10)");
            return c;
        }

        // ------------------------------------------------------------------ arka yüz açılımı 1:100 (yükseklik 1:50)
        private static Cizim Acilim(ParapetHesap h)
        {
            var c = new Cizim { S = S100 }; var hat = h.A.Hat;
            double L = hat.L, bc = h.Dk.B / 1000, hk = h.Kk.H / 1000, bh = h.BabaH, k = 2.0;   // düşey 2 kat büyütülür (okunaklık)
            double Z(double z) => z * k;
            c.Cizgi(Katmanlar.Beton, -0.3, Z(-bh), L + 0.3, Z(-bh));
            foreach (var d in h.Dikmeler)
            {
                c.Dikdortgen(KBaba, d.S - d.B.Boy / 2, Z(-bh), d.S + d.B.Boy / 2, 0);
                c.Dikdortgen(KDikme, d.S - bc / 2, 0, d.S + bc / 2, Z(h.Hd));
                c.Yazi(Katmanlar.KolonIsmi, d.S, Z(h.KapUst) + 0.35, 11, d.Ad, 0, 1, true);
                c.Yazi(Katmanlar.Yazi, d.S, Z(-bh) - 0.30, 8, d.Bolge, 0, 1, true);
            }
            double xs = hat.Kapali ? 0 : 0, xe = L;
            foreach (var z in h.Kusaklar) { c.Cizgi(KKusak, xs, Z(z - hk / 2), xe, Z(z - hk / 2)); c.Cizgi(KKusak, xs, Z(z + hk / 2), xe, Z(z + hk / 2)); }
            c.Dikdortgen(KKaplamaIc, 0, Z(h.KapAlt), L, Z(h.KapUst));
            // parça sınırları (yay başı / sonu, köşe)
            double s0 = 0;
            foreach (var p in hat.Parcalar)
            {
                if (p.Yay) { c.Kesikli(Katmanlar.Gizli, s0, Z(-bh), s0, Z(h.KapUst) + 0.2); c.Kesikli(Katmanlar.Gizli, s0 + p.L, Z(-bh), s0 + p.L, Z(h.KapUst) + 0.2); c.Yazi(Katmanlar.Yazi, s0 + p.L / 2, Z(h.KapUst) + 0.65, 9, $"YAY R = {Mm(p.R)}", 0, 1, true); }
                s0 += p.L;
            }
            foreach (var kk in h.Koseler) c.Kesikli(Katmanlar.Gizli, kk, Z(-bh), kk, Z(h.KapUst) + 0.2);
            // ölçüler
            var u = new List<double> { 0 }; u.AddRange(h.Dikmeler.Select(d => d.S)); u.Add(L);
            u = u.Distinct().OrderBy(x => x).ToList();
            for (int i = 0; i + 1 < u.Count; i++) if (u[i + 1] - u[i] > 0.03) c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, u[i], Z(-bh), u[i + 1], Z(-bh), u[i], Z(-bh) - 0.55, 0, Mm(u[i + 1] - u[i]), Yh);
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, 0, Z(-bh), L, Z(-bh), 0, Z(-bh) - 0.95, 0, $"{Mm(L)} (parapet ekseni açınımı)", Yh);
            KotIsareti(c, -0.4, Z(-bh), h.DosemeKot, false);
            KotIsareti(c, -0.4, Z(h.KapUst), h.UstKot, false);
            Not(c, 0, Z(h.KapUst) + 1.0, $"Arka yüzden (kaplama tarafının karşısından) bakış; eksen boyunca açınım. Düşey ölçek 1:50. Kuşaklar: {h.Kusaklar.Count} sıra × 2 yüz {h.Kk.Gorunen}. Alttaki harfler rüzgâr bölgesidir (TS EN 1991-1-4 Tablo 7.9).", 9);
            Baslik(c, "PARAPET AÇINIMI — ARKA YÜZ GÖRÜNÜŞÜ (1:100 / düşey 1:50)");
            return c;
        }

        // ------------------------------------------------------------------ dikme ayağı detayı 1:5
        private static Cizim AyakDetay(ParapetHesap h)
        {
            var c = new Cizim { S = S5 }; var z = h.Duzen;
            double bg = h.BabaGen, bb = h.BabaBoy, hc = h.Dk.H / 1000, bc = h.Dk.B / 1000, td = h.Dk.Tw / 1000;
            // plan: x parapet boyunca, y parapete dik (kaplama tarafı aşağı)
            c.Dikdortgen(KBaba, -bb / 2, -bg / 2, bb / 2, bg / 2);
            c.Dikdortgen(Katmanlar.Levha, -z.Bt / 2000, -z.Bn / 2000, z.Bt / 2000, z.Bn / 2000);
            c.Dikdortgen(KDikme, -bc / 2, -hc / 2, bc / 2, hc / 2);
            c.Dikdortgen(KDikme, -bc / 2 + td, -hc / 2 + td, bc / 2 - td, hc / 2 - td);
            foreach (var sx in new[] { -1.0, 1.0 }) foreach (var sy in new[] { -1.0, 1.0 })
                {
                    double x = sx * z.St / 2000, y = sy * z.Sn / 2000;
                    c.Daire(Katmanlar.Ankraj, x, y, z.D / 2000); c.Daire(Katmanlar.Ankraj, x, y, AnkrajVidaDetayi.Pul(z.D).D / 2000);
                }
            double e = 0.03;
            Zincir(c, new[] { -bb / 2, -z.Bt / 2000, -z.St / 2000, z.St / 2000, z.Bt / 2000, bb / 2 }, -bg / 2 - e, -0.03);
            Zincir(c, new[] { -bg / 2, -z.Bn / 2000, -z.Sn / 2000, z.Sn / 2000, z.Bn / 2000, bg / 2 }, bb / 2 + e, 0.03, false);
            Olc(c, -bc / 2, hc / 2 + 0.01, bc / 2, hc / 2 + 0.01, 0.03);
            c.Etiket(bc / 2, 0, bb / 2 + 0.12, 0.02, $"{h.Dk.Gorunen}, " + (h.ATaban >= h.Dk.Tw - 1e-6 ? "tam nüfuziyetli küt kaynak" : $"çevre köşe kaynağı a{h.ATaban:0.#}"));
            c.Etiket(z.St / 2000, z.Sn / 2000, bb / 2 + 0.12, bg / 2 + 0.06, $"4 adet M{z.D:0} ({h.G.AnkrajSinifi}) {(h.G.Kimyasal ? "kimyasal" : "gömülü")}, hef {z.Hef:0}");
            c.Etiket(-z.Bt / 2000 + 0.01, -z.Bn / 2000 + 0.01, -bb / 2 - 0.10, -bg / 2 - 0.12, $"Taban levhası PL{z.Bn:0}×{z.Bt:0}×{z.T:0}, delik Ø{AnkrajVidaDetayi.DelikCapi(z.D, false) + 2:0}");
            Not(c, -bb / 2, -bg / 2 - 0.20, "Aşağı: kaplama tarafı. Levha altına 10–20 mm akıcı rötresiz harç (grout).", 9);
            Baslik(c, "DİKME AYAĞI PLANI (1:5)");
            return c;
        }

        // ------------------------------------------------------------------ kuşak – dikme birleşimi 1:5
        private static Cizim KusakBag(ParapetHesap h)
        {
            var c = new Cizim { S = S5 };
            double hc = h.Dk.H / 1000, bc = h.Dk.B / 1000, td = h.Dk.Tw / 1000, bk = h.Kk.B / 1000, hk = h.Kk.H / 1000, tk = h.Kk.Tw / 1000, l = 0.18;
            // plan kesiti (x parapet boyunca, y parapete dik)
            c.Dikdortgen(KDikme, -bc / 2, -hc / 2, bc / 2, hc / 2); c.Dikdortgen(KDikme, -bc / 2 + td, -hc / 2 + td, bc / 2 - td, hc / 2 - td);
            foreach (var s in new[] { -1.0, 1.0 })
            {
                double y0 = s * hc / 2, y1 = s * (hc / 2 + bk);
                c.Coklu(KKusak, false, (-l, y0), (l, y0)); c.Coklu(KKusak, false, (-l, y1), (l, y1));
                c.Kesikli(Katmanlar.Gizli, -l, y0 + s * tk, l, y0 + s * tk); c.Kesikli(Katmanlar.Gizli, -l, y1 - s * tk, l, y1 - s * tk);
                KaynakIsaret(c, -bc / 2, y0, -1); KaynakIsaret(c, bc / 2, y0, 1);
            }
            Olc(c, -bc / 2, -hc / 2 - bk - 0.02, bc / 2, -hc / 2 - bk - 0.02, -0.03, $"{h.Dk.B:0} kaynak boyu");
            Zincir(c, new[] { -hc / 2 - bk, -hc / 2, hc / 2, hc / 2 + bk }, l + 0.02, 0.02, false);
            c.Etiket(bc / 2, hc / 2 + bk / 2, l + 0.10, hc / 2 + bk + 0.05, $"{h.Kk.Gorunen} kuşak (iki yüzde)");
            c.Etiket(bc / 2, -hc / 2, l + 0.10, -hc / 2 - bk - 0.06, $"a{h.AKusak:0.#} köşe kaynağı, kuşak üst ve alt kenarında");
            Not(c, -l, -hc / 2 - bk - 0.14, "Plan kesiti. Kuşak ekleri dikme hizasında değil, açıklıkta tam nüfuziyetli küt kaynakla yapılır.", 9);
            Baslik(c, "KUŞAK – DİKME BİRLEŞİMİ (1:5)");
            return c;
        }

        // ------------------------------------------------------------------ metraj
        private static void MetrajHazirla(ParapetHesap h, ParapetPafta p)
        {
            int n = h.Dikmeler.Count, nk = h.Kusaklar.Count; var z = h.Duzen;
            double ld = h.Hd - z.T / 1000, L = h.A.Hat.L;
            p.Metraj.Add(("D", $"Dikme {h.Dk.Gorunen}", n, ld, n * ld * h.Dk.G));
            p.Boya.Add(($"Dikme {h.Dk.Ad}", n * ld, h.Dk.Cevre, h.Dk.Kutu.IcCevre, n * ld * h.Dk.Cevre, n * ld * (h.Dk.Cevre + h.Dk.Kutu.IcCevre)));
            int yuz = h.KapI.Yuk > 0 ? 2 : 2;
            double lk = L * nk * yuz;
            p.Metraj.Add(("K", $"Kuşak {h.Kk.Gorunen} ({nk} sıra × {yuz} yüz, hat boyunca{(h.A.Hat.Parcalar.Any(q => q.Yay) && h.G.YaydaBukulu ? ", yaylarda bükülmüş" : "")})", nk * yuz, L, lk * h.Kk.G));
            p.Boya.Add(($"Kuşak {h.Kk.Ad}", lk, h.Kk.Cevre, h.Kk.Kutu.IcCevre, lk * h.Kk.Cevre, lk * (h.Kk.Cevre + h.Kk.Kutu.IcCevre)));
            double kgL = z.Bn / 1000 * z.Bt / 1000 * z.T / 1000 * 7850;
            p.Metraj.Add(("TL", $"Taban levhası PL{z.Bn:0}×{z.Bt:0}×{z.T:0}", n, 0, n * kgL));
            p.Boya.Add(("Taban levhası (üst yüz + kenarlar)", 0, 0, 0, n * (z.Bn * z.Bt / 1e6 + 2 * (z.Bn + z.Bt) * z.T / 1e6), n * (z.Bn * z.Bt / 1e6 + 2 * (z.Bn + z.Bt) * z.T / 1e6)));
            p.Metraj.Add(("UK", $"Dikme üst kapak levhası PL{h.Dk.H:0}×{h.Dk.B:0}×6", n, 0, n * h.Dk.H / 1000 * h.Dk.B / 1000 * 0.006 * 7850));
            p.Baglanti.Add(("AN", $"{(h.G.Kimyasal ? "Kimyasal ankraj saplaması" : "Gömülü ankraj saplaması (filiz)")} M{z.D:0} ({h.G.AnkrajSinifi}) L = {(h.G.Kimyasal ? AnkrajVidaDetayi.Boy(z.D, z.Hef, z.T) : z.Hef + z.T + 60):0} mm, hef {z.Hef:0} + somun + pul", 4 * n));
        }

        // ------------------------------------------------------------------ tablolar
        private static Cizim Tablolar(ParapetHesap h, ParapetPafta p)
        {
            var c = new Cizim(); var g = h.G; var z = h.Duzen;
            double w = SutunGen + 250, y = 0, sh = 26;
            void Bas(string t) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y); c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, t, 0, 1, true); y -= sh + 6; }
            void Satir(double[] oran, params string[] hucre)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); double x = 0;
                for (int i = 0; i < hucre.Length; i++) { if (i > 0) c.Cizgi(Katmanlar.Tablo, x, y - sh, x, y); c.Yazi(Katmanlar.TabloYazi, x + 6, y - sh / 2, 10, hucre[i], 0, 0, true); x += w * oran[i]; }
                y -= sh;
            }
            var iki = new[] { 0.30, 0.70 };
            Bas("PARAPET BİLGİLERİ");
            Satir(iki, "Parapet hattı", $"{N(h.HatL)} m (eksen), {h.Dikmeler.Count} baba / dikme, aralık {N(h.Dikmeler.Zip(h.Dikmeler.Skip(1), (a, b) => b.S - a.S).Min())}–{N(h.Dikmeler.Zip(h.Dikmeler.Skip(1), (a, b) => b.S - a.S).Max())} m");
            Satir(iki, "Kotlar", $"döşeme {KotYazi(h.DosemeKot)}, baba üstü {KotYazi(h.DosemeKot + h.BabaH)}, parapet üstü {KotYazi(h.UstKot)} (zeminden {N(h.Ze)} m)");
            Satir(iki, "Dikme / kuşak", $"{h.Dk.Gorunen} (h = {Mm(h.Hd)}), {h.Kusaklar.Count} sıra × 2 yüz {h.Kk.Gorunen}; toplam genişlik {h.Dk.H + 2 * h.Kk.B:0} mm ≤ baba {Mm(h.BabaGen)} mm");
            Satir(iki, "Kaplama", $"dış: {h.KapD.Ad} ({N(h.KapD.Yuk)} kN/m²); arka: {h.KapI.Ad} ({N(h.KapI.Yuk)} kN/m²)");
            Satir(iki, "Rüzgâr", $"TS EN 1991-1-4, vb,0 = {g.RuzgarHizi:0} m/s, arazi {g.Arazi}, qp = {N(h.Qp, 3)} kN/m²; cp,net A {N(h.CpA)} B {N(h.CpB)} C {N(h.CpC)} D {N(h.CpD)}");
            Satir(iki, "Deprem / insan", $"TBDY 2018 Böl. 13: Fe = {N(h.DepremKatsayi, 3)}·W (SDS {N(g.Sds)}); insan itme yükü {N(g.InsanYuku)} kN/m üst kenarda");
            Satir(iki, "Malzeme", $"Çelik {h.Celik.Ad}, baba betonu {g.Beton}, ankraj {g.AnkrajSinifi}, elektrot E42");
            Satir(iki, "Dikme ayağı", $"{z.Tanim} ({(g.Kimyasal ? KimyasalHarclar.Bul(g.KimyasalHarc).Ad : "döküm öncesi gömülü")})");
            if (g.Kimyasal) Satir(iki, "Uygun ürünler", KimyasalHarclar.Bul(g.KimyasalHarc).Urunler);
            y -= 12;
            Bas("NOTLAR");
            foreach (var n in new[]
            {
                "Dikmeler her babanın ortasına, parapet eksenine dik yerleştirilir; babalar arası açıklıklar plandaki ölçülere göredir, imalattan önce yerinde kontrol edilecektir.",
                "Kuşaklar dikmelerin iki yan yüzünden sürekli geçer ve her dikmede üst / alt kenarlarından köşe kaynağıyla bağlanır. Kuşak ekleri dikme hizasından en az 300 mm uzakta, tam nüfuziyetli küt kaynakla yapılır.",
                g.YaydaBukulu ? "Yaylı bölgelerde kuşaklar, plandaki eksen yarıçapına göre (iç / dış kuşak yarıçapı ofsetli) silindirle bükülerek imal edilir." : "Yaylı bölgelerde kuşaklar dikmeler arasında düz parçalar olarak imal edilir; kaplama alt konstrüksiyonu yayı izler.",
                "Kaplama alt konstrüksiyonu (askı, ankraj, profil) kaplama firmasınca kuşaklara bağlanacak şekilde projelendirilecektir; askı noktaları kuşak eksenlerinde olmalıdır.",
                "Taban levhası altına 10–20 mm akıcı, rötresiz harç (grout) dökülür; levha somunlarla tesviye edilir.",
                g.Kimyasal ? "Kimyasal ankraj delikleri baba donatısı taranarak açılır; donatı kesilmez. Delik temizliği ve kür süresi üretici talimatına göre yapılır." : "Gömülü ankrajlar baba betonu dökülmeden önce şablonla yerleştirilir ve baba boyuna donatısına bağlanır.",
                "Betonarme babaların bu projede verilen dikme taban kuvvetlerini taşıması (boyuna donatı, döşemeye bağlantı) betonarme projesinde kontrol edilecektir.",
                "Çelik yüzeyler Sa 2½ temizlik sonrası 1 kat epoksi astar + 2 kat poliüretan son kat boya (dış ortam) ya da sıcak daldırma galvaniz ile korunur; kutu profil uçları kapatılır.",
                "Parapet arkasında rüzgârla biriken kar ve su yalıtımı detayları mimari / betonarme projeye göredir.",
            }) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); c.Yazi(Katmanlar.TabloYazi, 6, y - sh / 2, 9, n, 0, 0, true); y -= sh; }
            y -= 12;
            Bas("DİKME TABAN KUVVETLERİ (KARAKTERİSTİK, BABA ÜSTÜNDE)");
            var dk = new[] { 0.10, 0.12, 0.12, 0.12, 0.13, 0.13, 0.14, 0.14 };
            Satir(dk, "Dikme", "Bölge / cp", "Gen. (m)", "NG (kN)", "MG (kN·m)", "Mw (kN·m)", "Vw (kN)", "Me (kN·m)");
            foreach (var d in h.Dikmeler) Satir(dk, d.Ad, $"{d.Bolge} {N(d.Cp)}", N(d.Genislik), N(d.NG), N(d.MG, 3), N(d.Mw), N(d.Vw), N(d.Me));
            y -= 12;
            Bas("ÇELİK METRAJI");
            var bes = new[] { 0.08, 0.46, 0.08, 0.12, 0.12, 0.14 };
            Satir(bes, "Poz", "Kesit / tanım", "Adet", "Boy (mm)", "Top. boy (m)", "Ağırlık (kg)");
            foreach (var (poz, tanim, adet, boy, kg) in p.Metraj) Satir(bes, poz, tanim, adet.ToString(), boy > 0 ? Mm(boy) : "—", boy > 0 ? (adet * boy).ToString("0.0", Tr) : "—", kg.ToString("0.0", Tr));
            Satir(bes, "", "TOPLAM (fire ve kaynak hariç)", "", "", "", p.CelikKg.ToString("0.0", Tr));
            foreach (var (poz, tanim, adet) in p.Baglanti) Satir(bes, poz, tanim, adet.ToString(), "—", "—", "—");
            y -= 12;
            Bas("BOYA METRAJI (YÜZEY ALANLARI)");
            var by = new[] { 0.42, 0.12, 0.18, 0.14, 0.14 };
            Satir(by, "Tanım", "Boy (m)", "Çevre dış / iç (m²/m)", "Dış (m²)", "Dış + iç (m²)");
            foreach (var b0 in p.Boya) Satir(by, b0.Tanim, b0.Boy > 0 ? b0.Boy.ToString("0.0", Tr) : "—", b0.DisC > 0 ? $"{b0.DisC.ToString("0.000", Tr)} / {b0.IcC.ToString("0.000", Tr)}" : "—", b0.Dis.ToString("0.0", Tr), b0.IcDis.ToString("0.0", Tr));
            Satir(by, "TOPLAM BOYA YÜZEYİ", "", "", p.Boya.Sum(q => q.Dis).ToString("0.0", Tr) + " m²", p.Boya.Sum(q => q.IcDis).ToString("0.0", Tr) + " m²");
            return c;
        }
    }
}
