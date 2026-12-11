using System.Globalization;
using CelikCati;

namespace CelikMarkiz
{
    public sealed class MarkizPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        public List<(string Poz, string Tanim, int Adet, double Boy, double Kg)> Metraj { get; } = new();
        public double CelikKg => Metraj.Sum(m => m.Kg);
        public List<(string Tanim, double Boy, double DisC, double IcC, double Dis, double IcDis)> Boya { get; } = new();
        public List<(string Poz, string Tanim, int Adet)> Baglanti { get; } = new();
    }

    /// <summary>Markiz paftası: plan, ön görünüş, A-A kesiti, örme kiriş, konsol, mesnet ve gergi detayları, notlar ve metraj (çatı / merdiven / platform düzeni).</summary>
    public static class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private const double S50 = 100, S20 = 250, S10 = 500;   // 1 m = 100 birim (1:50), 250 (1:20), 500 (1:10)
        private const double Yh = 10;
        public const double SutunGen = 575, PaftaYukseklik = 4500;
        public static readonly Katman KCam = new("CAM (BEYKENT)", 4, 0, 150, 200, 25);
        public static readonly Katman KCephe = new("CEPHE (KAPSAM DISI) (BEYKENT)", 8, 150, 150, 150, 18, true);
        public static readonly Katman KKiris = Katmanlar.Mertek, KAsik = Katmanlar.Asik, KKolon = Katmanlar.Kolon, KGergi = Katmanlar.Capraz;
        public static readonly Katman KKonsol = new("KONSOL (BEYKENT)", 5, 40, 70, 200, 30);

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
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(0));
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(Math.PI));
            c.Cizgi(Katmanlar.KotCizgi, x - s * e, y, x + s * (uz - e), y);
            c.Cizgi(Katmanlar.KotCizgi, x, y - e, x, y + e);
            c.Yazi(Katmanlar.Kot, x + s * 0.078 * k, y + 0.01 * k, 10, m, 0, sag ? 0 : 2);
        }

        private static void Baslik(Cizim c, string metin)
        {
            var b = c.Sinir();
            c.Ogeler.Add(new OYazi(Katmanlar.Baslik, (b.X0 + b.X1) / 2, b.Y0 - 48, 20, metin, 0, 1));
        }

        private static void Bant(Cizim c, Katman k, double x1, double y1, double x2, double y2, double w)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)); if (l < 1e-9) return;
            double nx = -(y2 - y1) / l * w / 2, ny = (x2 - x1) / l * w / 2;
            c.Coklu(k, true, (x1 + nx, y1 + ny), (x2 + nx, y2 + ny), (x2 - nx, y2 - ny), (x1 - nx, y1 - ny));
        }

        /// <summary>Kutu profil kesiti (merkez, b × h, et t; m).</summary>
        private static void KutuKesit(Cizim c, Katman k, double u, double v, double b, double h, double t)
        {
            c.Dikdortgen(k, u - b / 2, v - h / 2, u + b / 2, v + h / 2);
            if (t > 0 && b > 2 * t && h > 2 * t) c.Dikdortgen(k, u - b / 2 + t, v - h / 2 + t, u + b / 2 - t, v + h / 2 - t);
        }

        private static void BetonTarama(Cizim c, double u0, double v0, double u1, double v1, double ara)
        {
            // 45° çizgilerle tarama (dikdörtgen içinde)
            double w = u1 - u0, h = v1 - v0;
            for (double d = ara; d < w + h; d += ara)
            {
                double ax = u0 + Math.Max(0, d - h), ay = v0 + Math.Min(d, h), bx = u0 + Math.Min(d, w), by = v0 + Math.Max(0, d - w);
                c.Cizgi(Katmanlar.Tarama, ax, ay, bx, by);
            }
        }

        private static void Not(Cizim c, double x, double y, string m, double h = Yh, int hiza = 0) => c.Yazi(Katmanlar.Yazi, x, y, h, m, 0, hiza);

        // ------------------------------------------------------------------ pafta
        public static MarkizPafta Uret(MarkizHesap h)
        {
            var p = new MarkizPafta();
            MetrajHazirla(h, p);
            var plan = Plan(h); var on = OnGorunus(h); var kes = Kesit(h);
            var kAlt = KirisDetay(h, 0); var kUst = KirisDetay(h, 1);
            var kon = KonsolDetay(h); var mesA = MesnetDetay(h, 0); var mesU = MesnetDetay(h, 1); var asb = AsikBagDetay(h);
            var ger = h.G.GergiPimli ? new List<Cizim> { PimDetay(h, false), PimDetay(h, true) } : h.G.Gergi == GergiTuru.Boru ? new List<Cizim> { GergiAltDetay(h), GergiUstDetay(h) } : new List<Cizim> { GergiDetay(h) };
            var tab = Tablolar(h, p);
            p.Gorunusler["plan"] = plan; p.Gorunusler["on"] = on; p.Gorunusler["kesit"] = kes;
            p.Gorunusler["kiris"] = Akis(new List<Cizim> { kAlt, kUst }, 3200, 60);
            p.Gorunusler["detay"] = Akis(new List<Cizim> { kon, asb, mesA, mesU }.Concat(ger).ToList(), 3200, 60);
            p.Gorunusler["gergi"] = Akis(ger, 3200, 60);
            p.Gorunusler["tablo"] = tab;

            const double kenar = 50, antetH = 300;
            var g = h.G;
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, g.Blok, "ÇELİK MARKİZ"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "ÇELİK MARKİZ VE CEPHE KİRİŞLERİ",
                ["1:50"] = "1:50 - 1:20 - 1:10",
                ["S235"] = h.M.Celik.Ad,
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            var gorunus = new List<Cizim> { plan, on, kes, kAlt, kUst, kon, asb, mesA, mesU }; gorunus.AddRange(ger); gorunus.Add(tab);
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

        // ------------------------------------------------------------------ ortak ölçüler
        private sealed record Olculer(double Bc, double Hc, double Ob, double Ot, double Tp1, double Tp2, double Bp, double Hp, double Tf, double Tw, double Kb);
        private static Olculer Ol(MarkizHesap h, int k) => new(h.M.Baslik[k].B / 1000, h.M.Baslik[k].H / 1000, h.M.Orgu[k].B / 1000, h.M.Orgu[k].Tw / 1000,
            0.015, h.G.KonsolLevhaT / 1000, h.KonsolLevhaB / 1000, h.KonsolLevhaH / 1000, h.G.KonsolTf / 1000, h.G.KonsolTw / 1000, h.G.KonsolB / 1000);

        // ------------------------------------------------------------------ dolu gövdeli kiriş yardımcıları
        /// <summary>Kiriş kesiti: ön yüz y = yOn (U(y) ile yatay eksene), alt kot zAlt. 2U: iki U uç uca; HE düşey: I; HE yatay: başlıklar düşey.</summary>
        private static void ProfilKesit(Cizim c, Katman k, KirisProfil kp, Func<double, double> U, double yOn, double zAlt)
        {
            double h = kp.H / 1000, b = kp.B / 1000, tw = kp.Tw / 1000, tf = kp.Tf / 1000, zt = zAlt + h, yb = yOn - b;
            if (kp.Kapali)
            {
                double bu = kp.Bu / 1000, ym = yOn - bu;
                c.Coklu(k, true, (U(yOn), zAlt), (U(yOn), zt), (U(ym), zt), (U(ym), zt - tf), (U(yOn - tw), zt - tf), (U(yOn - tw), zAlt + tf), (U(ym), zAlt + tf), (U(ym), zAlt));
                c.Coklu(k, true, (U(yb), zAlt), (U(yb), zt), (U(ym), zt), (U(ym), zt - tf), (U(yb + tw), zt - tf), (U(yb + tw), zAlt + tf), (U(ym), zAlt + tf), (U(ym), zAlt));
                KaynakIsaret(c, U(ym), zt); KaynakIsaret(c, U(ym), zAlt);
            }
            else if (!kp.Yatay)
            {
                double ym = yOn - b / 2;
                c.Coklu(k, true, (U(yOn), zt), (U(yb), zt), (U(yb), zt - tf), (U(ym - tw / 2), zt - tf), (U(ym - tw / 2), zAlt + tf), (U(yb), zAlt + tf), (U(yb), zAlt),
                                 (U(yOn), zAlt), (U(yOn), zAlt + tf), (U(ym + tw / 2), zAlt + tf), (U(ym + tw / 2), zt - tf), (U(yOn), zt - tf));
            }
            else
            {
                double zm = zAlt + h / 2;   // yatay: H = başlık genişliği (düşey), B = profil yüksekliği (yatay)
                c.Coklu(k, true, (U(yOn), zAlt), (U(yOn), zt), (U(yOn - tf), zt), (U(yOn - tf), zm + tw / 2), (U(yb + tf), zm + tw / 2), (U(yb + tf), zt), (U(yb), zt),
                                 (U(yb), zAlt), (U(yb + tf), zAlt), (U(yb + tf), zm - tw / 2), (U(yOn - tf), zm - tw / 2), (U(yOn - tf), zAlt));
                if (kp.Kapakli)
                {
                    double tp = kp.KapakT / 1000;
                    c.Dikdortgen(Katmanlar.Levha, U(yOn - tf), zt - tp, U(yb + tf), zt); c.Dikdortgen(Katmanlar.Levha, U(yOn - tf), zAlt, U(yb + tf), zAlt + tp);
                    KaynakIsaret(c, U(yOn - tf), zt); KaynakIsaret(c, U(yb + tf), zt); KaynakIsaret(c, U(yOn - tf), zAlt); KaynakIsaret(c, U(yb + tf), zAlt);
                }
            }
        }
        /// <summary>Kapak levhaları kiriş uçlarından bu kadar geride biter (mesnet bulonlarına erişim).</summary>
        public const double KapakBosluk = 0.20;
        private static void KaynakIsaret(Cizim c, double u, double z) { double k = 6 / c.S; c.Dolu(Katmanlar.Kaynak, (u - k, z), (u + k, z), (u, z + k * 1.4)); }

        /// <summary>Konsolun kiriş ön yüzünden başladığı uzaklık (m): mafsallıda 10 mm boşluk, ankastrede alın levhası (örmede + bağlantı levhası).</summary>
        private static double KonsolBas(MarkizHesap h)
        {
            var q = Ol(h, 0);
            if (h.G.KonsolMafsal) return (h.M.Orme ? q.Tp1 : 0) + 0.010;
            return h.M.Orme ? q.Tp1 + q.Tp2 : q.Tp2;
        }

        /// <summary>Gergi ucu bağlantı levhası (boru): gergi ekseni boyunca, uç noktasından geriye bindirme + 60 mm; w genişlik.</summary>
        private static void GergiLevha(Cizim c, MarkizHesap h, Func<double, double> U, double y0, double z0, double ey, double ez)
        {
            double lw = h.LamaBoy / 1000, w = h.LamaGen / 1000;
            Bant(c, Katmanlar.Levha, U(y0), z0, U(y0 + ey * (lw + 0.06)), z0 + ez * (lw + 0.06), w * 0.7);
        }

        // ------------------------------------------------------------------ bulon çizimi
        /// <summary>Bulon başı / somun görünüşü (eksen bakışı): altıgen (anahtar ağzı s) + pul dairesi + bulon dairesi.</summary>
        private static void BulonBas(Cizim c, double u, double v, double dMm)
        {
            var (s, _) = AnkrajVidaDetayi.Somun(dMm); var (pd, _) = AnkrajVidaDetayi.Pul(dMm);
            double r = s / 1000 / Math.Sqrt(3);
            c.Coklu(Katmanlar.Ankraj, true, Enumerable.Range(0, 6).Select(i => (u + r * Math.Cos(Math.PI / 6 + i * Math.PI / 3), v + r * Math.Sin(Math.PI / 6 + i * Math.PI / 3))).ToArray());
            c.Daire(Katmanlar.Ankraj, u, v, pd / 2000);
            c.Daire(Katmanlar.Ankraj, u, v, dMm / 2000);
        }

        /// <summary>Bulon yan görünüşü (eksen x yönünde): x0–x1 arası sıkılan paket; solda baş, sağda pul + somun + diş taşması; v ekseni.</summary>
        private static void BulonYan(Cizim c, double x0, double x1, double v, double dMm)
        {
            double d = dMm / 1000; var (s, m) = AnkrajVidaDetayi.Somun(dMm); var (pd, pt) = AnkrajVidaDetayi.Pul(dMm);
            double k = 0.65 * d, sw = s / 1000, pdm = pd / 1000, ptm = pt / 1000, mm = m / 1000, tas = Math.Max(0.005, 0.4 * d);
            c.Dikdortgen(Katmanlar.Ankraj, x0 - ptm - k, v - sw / 2, x0 - ptm, v + sw / 2);                          // baş
            c.Dikdortgen(Katmanlar.Ankraj, x0 - ptm, v - pdm / 2, x0, v + pdm / 2);                                  // pul (baş altı)
            c.Dikdortgen(Katmanlar.Ankraj, x0 - ptm, v - d / 2, x1 + ptm + mm + tas, v + d / 2);                    // gövde + diş
            c.Dikdortgen(Katmanlar.Ankraj, x1, v - pdm / 2, x1 + ptm, v + pdm / 2);                                  // pul (somun altı)
            c.Dikdortgen(Katmanlar.Ankraj, x1 + ptm, v - sw / 2, x1 + ptm + mm, v + sw / 2);                        // somun
            c.Cizgi(Katmanlar.Aks, x0 - ptm - k - 0.01, v, x1 + ptm + mm + tas + 0.01, v);
        }

        // ------------------------------------------------------------------ plan
        private static Cizim Plan(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var c = new Cizim { S = S50 }; var q = Ol(h, 0); var z = h.Duzenler.OrderByDescending(q => q.Bp).First();
            // kolonlar (mevcut betonarme)
            foreach (var (x0, x1, ad) in new[] { (-o.KolonG, 0.0, o.KolonSol), (o.L, o.L + o.KolonG, o.KolonSag) })
            {
                c.Dikdortgen(Katmanlar.Mimari, x0, -o.KolonD, x1, 0);
                BetonTarama(c, x0, -o.KolonD, x1, 0, 0.10);
                c.Yazi(Katmanlar.KolonIsmi, (x0 + x1) / 2, -o.KolonD - 0.22, 10, $"{ad} {o.KolonBoyut}".Trim(), 0, 1);
            }
            // cephe (kapsam dışı)
            double cy0 = !double.IsNaN(h.A.CepheY0) ? h.A.CepheY0 : o.CepheY - 0.05, cy1 = !double.IsNaN(h.A.CepheY1) ? h.A.CepheY1 : o.CepheY + 0.05;
            c.Cizgi(KCephe, 0, cy0, o.L, cy0); c.Cizgi(KCephe, 0, cy1, o.L, cy1);
            // örme kiriş (planda alt ve üst üst üste): başlıklar, enine elemanlar, üst yüz diyagonalleri
            double yf = m.YFront(0), yb = m.YBack(0), xs0 = 0;
            if (!m.Orme)
            {
                // dolu gövdeli kirişler planda üst üste: üst kiriş (geniş olan) kesik, alt kiriş sürekli çizgi
                for (int k = 1; k >= 0; k--)
                {
                    var kp = m.KP[k]; double b = kp.B / 1000, tfm = kp.Tf / 1000;
                    var kat = k == 1 && Math.Abs(m.KP[1].B - m.KP[0].B) > 1 ? Katmanlar.Gizli : KKiris;
                    c.Dikdortgen(kat, 0, o.YOn - b, o.L, o.YOn);
                    if (kp.Kapali) c.Cizgi(kat, 0, o.YOn - kp.Bu / 1000, o.L, o.YOn - kp.Bu / 1000);
                    else if (kp.Yatay) { c.Cizgi(kat, 0, o.YOn - tfm, o.L, o.YOn - tfm); c.Cizgi(kat, 0, o.YOn - b + tfm, o.L, o.YOn - b + tfm); }
                    else c.Cizgi(Katmanlar.Gizli, 0, o.YOn - b / 2, o.L, o.YOn - b / 2);
                }
                yf = o.YOn - m.KP[0].B / 2000;
            }
            var xs = m.Orme ? m.KirisX[0] : new List<double>();
            if (m.Orme) foreach (var yy in new[] { yf, yb }) c.Dikdortgen(KKiris, 0, yy - q.Bc / 2, o.L, yy + q.Bc / 2);
            for (int i = 0; i < xs.Count; i++)
            {
                double xx = Math.Clamp(xs[i], q.Ob / 2, o.L - q.Ob / 2);
                c.Dikdortgen(KKiris, xx - q.Ob / 2, yb + q.Bc / 2, xx + q.Ob / 2, yf - q.Bc / 2);
                if (i + 1 < xs.Count)
                {
                    bool cift = i % 2 == 0;
                    double xa = xs[i], xb = xs[i + 1];
                    if (cift) Bant(c, KKiris, xa + q.Ob / 2, yf - q.Bc / 2, xb - q.Ob / 2, yb + q.Bc / 2, q.Ob * 0.9);
                    else Bant(c, KKiris, xa + q.Ob / 2, yb + q.Bc / 2, xb - q.Ob / 2, yf - q.Bc / 2, q.Ob * 0.9);
                }
            }
            _ = xs0;
            // mesnet levhaları
            double yc = h.MesnetYc;
            foreach (var (x0, x1) in new[] { (0.0, z.T / 1000), (o.L - z.T / 1000, o.L) }) c.Dikdortgen(Katmanlar.Levha, x0, yc - z.Bp / 2000, x1, yc + z.Bp / 2000);
            // konsollar, bağlantı levhaları, gergiler
            double s0 = KonsolBas(h);
            foreach (var xc in o.KonsolX)
            {
                if (h.G.KonsolMafsal) { if (m.Orme) c.Dikdortgen(Katmanlar.Levha, xc - q.Bp / 2, o.YOn, xc + q.Bp / 2, o.YOn + q.Tp1); double y0k = o.YOn + (m.Orme ? q.Tp1 : 0), kbk = h.Kosebent.B / 1000, ktk = h.Kosebent.T / 1000; foreach (int sg in new[] { -1, 1 }) { double x0k = xc + sg * q.Tw / 2; c.Coklu(Katmanlar.Levha, true, (x0k, y0k), (x0k + sg * kbk, y0k), (x0k + sg * kbk, y0k + ktk), (x0k + sg * ktk, y0k + ktk), (x0k + sg * ktk, y0k + kbk), (x0k, y0k + kbk)); } }
                else c.Dikdortgen(Katmanlar.Levha, xc - q.Bp / 2, o.YOn, xc + q.Bp / 2, o.YOn + s0);
                c.Dikdortgen(KKonsol, xc - q.Kb / 2, o.YOn + s0, xc + q.Kb / 2, o.YOn + o.Lk);
                c.Cizgi(KKonsol, xc, o.YOn + s0, xc, o.YOn + o.Lk);
                Bant(c, KGergi, xc, o.YOn, xc, o.YOn + o.SGergi, (m.GergiBoru?.D ?? 40) / 1000 * (h.G.Gergi == GergiTuru.Boru ? 1 : 0.6));
            }
            // yatay çaprazlar (aşık düzleminde, uç bölmelerde X)
            var cpz = m.Elemanlar.Where(e => e.Tur == Tur.Capraz).ToList();
            foreach (var e in cpz) c.Kesikli(KGergi, e.I.P.X, e.I.P.Y, e.J.P.X, e.J.P.Y);
            if (cpz.Count > 0) { var e0 = cpz[0]; c.Poz((e0.I.P.X + e0.J.P.X) / 2, (e0.I.P.Y + e0.J.P.Y) / 2, (e0.I.P.X + e0.J.P.X) / 2 - 0.6, o.CamY1 + 0.45, "ÇP", $"YATAY ÇAPRAZ Ø{m.CaprazCap:0} (M{m.CaprazCap:0} dişli uç + gergi tandeli, konsol üst başlığındaki PL10 kulağa pimli), {cpz.Count} ADET"); }
            // sargı kanatları (üst kiriş mesnedi)
            for (int kk = 0; kk < 2; kk++)
                if (h.Duzenler[kk].Sargi)
                {
                    double ts = h.Duzenler[kk].T / 1000, sb = h.Duzenler[kk].SargiB / 1000;
                    foreach (var (xa, xb) in new[] { (-sb, ts), (o.L - ts, o.L + sb) }) { c.Dikdortgen(Katmanlar.Levha, xa, 0, xb, ts); c.Dikdortgen(Katmanlar.Levha, xa, -o.KolonD - ts, xb, -o.KolonD); }
                }
            // aşıklar
            foreach (var yr in o.AsikY) c.Dikdortgen(KAsik, o.CamX0, yr - m.Asik.B / 2000, o.CamX1, yr + m.Asik.B / 2000);
            // cam
            c.Dikdortgen(KCam, o.CamX0, o.CamY0, o.CamX1, o.CamY1);
            // etiketler
            double xe = o.KonsolX[Math.Min(1, o.KonsolX.Count - 1)];
            c.Poz(o.L * 0.62, yf, o.L * 0.62 + 0.4, -o.KolonD - 0.55, "AK / ÜK", m.Orme ? "ALT VE ÜST ÖRME KİRİŞ (planda üst üste)" : $"ALT KİRİŞ {m.KP[0].Gorunen} / ÜST KİRİŞ {m.KP[1].Gorunen} (planda üst üste)");
            c.Poz(xe, o.YOn + o.Lk * 0.5, xe + 0.35, o.YOn + o.Lk * 0.5 + 0.25, "K1", $"MARKİZ KONSOLU ({o.KonsolX.Count} ADET)");
            c.Poz(xe, o.YOn + o.SGergi * 0.35, xe + 0.35, o.YOn + o.SGergi * 0.35 - 0.20, "G1", "GERGİ");
            c.Poz(o.KonsolX[^1] + 0.45, o.AsikY[^1], o.KonsolX[^1] + 0.75, o.CamY1 + 0.30, "A1", $"CAM TAŞIYICI AŞIK {m.Asik.Ad}");
            Not(c, o.L / 2, o.CamY1 + 0.10, Kaplamalar.Bul(h.G.Kaplama).Ad.ToUpper(Tr) + " (cam firmasınca)", Yh, 1);
            Not(c, o.L / 2, cy1 + 0.04, "CEPHE SİSTEMİ — KAPSAM DIŞI", 8, 1);
            // ölçüler
            var zx = new List<double> { o.CamX0, 0 }; zx.AddRange(o.KonsolX); zx.Add(o.L); zx.Add(o.CamX1);
            zx = zx.Distinct().OrderBy(v => v).ToList();
            Zincir(c, zx, o.CamY1, 0.45);
            Olc(c, 0, o.CamY1, o.L, o.CamY1, 0.80);
            Olc(c, o.CamX0, o.CamY1, o.CamX1, o.CamY1, 1.10);
            var zy = new List<double> { -o.KolonD, 0, o.YOn + o.Lk }; zy.AddRange(o.AsikY); zy.Add(o.YOn); zy.Add(o.CamY1);
            zy = zy.Distinct().OrderBy(v => v).ToList();
            Zincir(c, zy, o.CamX1, -0.40, false);
            Olc(c, o.CamX1, o.YOn + o.Lk, o.CamX1, o.YOn, -0.75);
            // kesit işareti
            double xk = o.KonsolX[o.KonsolX.Count / 2] + 0.25, ya = -o.KolonD - 0.30, yu = o.CamY1 + 0.25;
            c.Cizgi(Katmanlar.Baslik, xk, ya, xk, ya + 0.25); c.Cizgi(Katmanlar.Baslik, xk, yu - 0.25, xk, yu);
            c.Cizgi(Katmanlar.Baslik, xk, ya, xk + 0.20, ya); c.Cizgi(Katmanlar.Baslik, xk, yu, xk + 0.20, yu);
            c.Yazi(Katmanlar.Baslik, xk + 0.08, ya - 0.20, 14, "A", 0, 1); c.Yazi(Katmanlar.Baslik, xk + 0.08, yu + 0.05, 14, "A", 0, 1);
            Baslik(c, "ÇELİK MARKİZ PLANI (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ ön görünüş (dışarıdan)
        private static Cizim OnGorunus(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var c = new Cizim { S = S50 }; var q = Ol(h, 0);
            double U(double x) => o.L - x;                 // dışarıdan bakış: x ters
            double ust = Math.Max(o.UstKot, o.CepheUst);
            c.Cizgi(Katmanlar.Beton, -o.KolonG - 0.6, 0, o.L + o.KolonG + 0.6, 0);
            for (double u = -o.KolonG - 0.6; u < o.L + o.KolonG + 0.6; u += 0.20) c.Cizgi(Katmanlar.Tarama, u, 0, u - 0.12, -0.12);
            foreach (var (x0, x1, ad) in new[] { (-o.KolonG, 0.0, o.KolonSol), (o.L, o.L + o.KolonG, o.KolonSag) })
            {
                c.Dikdortgen(Katmanlar.Mimari, U(x1), 0, U(x0), ust);
                c.Yazi(Katmanlar.KolonIsmi, (U(x0) + U(x1)) / 2, ust + 0.15, 10, ad, 0, 1);
            }
            c.Dikdortgen(Katmanlar.Mimari, 0, ust - 0.60, o.L, ust);
            c.Dikdortgen(KCephe, 0, o.CepheAlt, o.L, o.CepheUst);
            Not(c, o.L / 2, (o.ZUst + o.Hk + o.CepheUst) / 2, "CEPHE SİSTEMİ (DİKMELER, CAM, KAPILAR) — KAPSAM DIŞI, CEPHE FİRMASINCA HESAPLANIR", 10, 1);
            for (int k = 0; k < 2 && !m.Orme; k++)
            {
                var kp = m.KP[k]; double z0 = k == 0 ? o.ZAlt : o.ZUst, hh = kp.H / 1000, tf = kp.Tf / 1000;
                c.Dikdortgen(KKiris, 0, z0, o.L, z0 + hh);
                if (kp.Kapali) { c.Cizgi(KKiris, 0, z0 + tf, o.L, z0 + tf); c.Cizgi(KKiris, 0, z0 + hh - tf, o.L, z0 + hh - tf); }
                else if (!kp.Yatay) { c.Cizgi(KKiris, 0, z0 + tf, o.L, z0 + tf); c.Cizgi(KKiris, 0, z0 + hh - tf, o.L, z0 + hh - tf); }
                c.Yazi(Katmanlar.MertekIsmi, o.L * 0.25, z0 + hh + 0.05, 9, (k == 0 ? "AK – ALT KİRİŞ " : "ÜK – ÜST KİRİŞ ") + kp.Gorunen, 0, 1);
            }
            for (int k = 0; k < 2 && m.Orme; k++)
            {
                var ok = Ol(h, k); double zb = m.ZBot(k), zt = m.ZTop(k);
                foreach (var zz in new[] { zb, zt }) c.Dikdortgen(KKiris, 0, zz - ok.Hc / 2, o.L, zz + ok.Hc / 2);
                var xs = m.KirisX[k];
                for (int i = 0; i < xs.Count; i++)
                {
                    double uu = Math.Clamp(U(xs[i]), ok.Ob / 2, o.L - ok.Ob / 2);
                    c.Dikdortgen(KKiris, uu - ok.Ob / 2, zb + ok.Hc / 2, uu + ok.Ob / 2, zt - ok.Hc / 2);
                    if (i + 1 < xs.Count)
                    {
                        double ua = U(xs[i]) - ok.Ob / 2, ub = U(xs[i + 1]) + ok.Ob / 2;
                        if (i % 2 == 0) Bant(c, KKiris, ua, zb + ok.Hc / 2, ub, zt - ok.Hc / 2, ok.Ob * 0.9);
                        else Bant(c, KKiris, ua, zt - ok.Hc / 2, ub, zb + ok.Hc / 2, ok.Ob * 0.9);
                    }
                }
                c.Yazi(Katmanlar.MertekIsmi, o.L * 0.25, (k == 0 ? o.ZAlt : o.ZUst) + o.Hk + 0.05, 9, k == 0 ? $"AK – ALT ÖRME KİRİŞ ({m.Baslik[0].Ad} / {m.Orgu[0].Ad})" : $"ÜK – ÜST ÖRME KİRİŞ ({m.Baslik[1].Ad} / {m.Orgu[1].Ad})", 0, 1);
            }
            foreach (var xc in o.KonsolX)
            {
                double u = U(xc);
                if (m.Orme) c.Dikdortgen(Katmanlar.Levha, u - q.Bp / 2, o.ZAlt + o.Hk / 2 - q.Hp / 2, u + q.Bp / 2, o.ZAlt + o.Hk / 2 + q.Hp / 2);
                // konsol ucu (I) ve gergi
                double zt = o.KonsolUst, zb = o.KonsolUst - o.HUc;
                c.Dikdortgen(KKonsol, u - q.Kb / 2, zt - q.Tf, u + q.Kb / 2, zt); c.Dikdortgen(KKonsol, u - q.Kb / 2, zb, u + q.Kb / 2, zb + q.Tf);
                c.Dikdortgen(KKonsol, u - q.Tw / 2, zb + q.Tf, u + q.Tw / 2, zt - q.Tf);
                double gd = h.G.Gergi == GergiTuru.Boru ? m.GergiBoru.D / 1000 : m.GergiCap / 1000;
                c.Dikdortgen(KGergi, u - gd / 2, o.ZGergiAlt, u + gd / 2, o.ZGergiUst);
                { double lt = (h.G.Gergi == GergiTuru.Boru ? h.LamaT : h.KulakGen) / 1000, lh = (h.G.Gergi == GergiTuru.Boru ? h.LamaGen : h.KulakGen) / 1000; c.Dikdortgen(Katmanlar.Levha, u - lt / 2, o.ZGergiUst - lh / 2, u + lt / 2, o.ZGergiUst + lh / 2); }
            }
            double camU = o.CamAlt + o.CamKalinlik;
            c.Dikdortgen(KCam, U(o.CamX1), o.CamAlt, U(o.CamX0), camU);
            c.Dikdortgen(KAsik, U(o.CamX1), m.Geo.AsikZ - m.Asik.H / 2000, U(o.CamX0), m.Geo.AsikZ + m.Asik.H / 2000);
            // kotlar
            double uk = o.L + o.KolonG + 0.25;
            foreach (var kt in new[] { 0, o.ZAlt, o.ZUst, o.ZUst + m.KirisH(1), camU, o.CepheUst }.Distinct()) KotIsareti(c, uk, kt, kt);
            var zx = new List<double> { 0 }; zx.AddRange(o.KonsolX.Select(U)); zx.Add(o.L); zx = zx.OrderBy(v => v).ToList();
            Zincir(c, zx, 0, -0.45);
            Olc(c, 0, 0, o.L, 0, -0.80);
            Baslik(c, "ÖN GÖRÜNÜŞ — DIŞARIDAN (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ A-A kesiti
        private static void KonsolYan(MarkizHesap h, Cizim c, Func<double, double> U, bool olcu)
        {
            var m = h.M; var o = m.Geo; var q = Ol(h, 0);
            double s0 = KonsolBas(h);                         // konsol başlangıcı (kiriş ön yüzünden)
            double Ust(double s) => o.KonsolUst; double Alt(double s) => o.KonsolUst - m.KonsolH(s);
            // başlıklar
            c.Coklu(KKonsol, true, (U(o.YOn + s0), Ust(0)), (U(o.YOn + o.Lk), Ust(0)), (U(o.YOn + o.Lk), Ust(0) - q.Tf), (U(o.YOn + s0), Ust(0) - q.Tf));
            var alt = new List<(double, double)> { (U(o.YOn + s0), Alt(0)), (U(o.YOn + o.SEgim), Alt(o.SEgim)), (U(o.YOn + o.Lk), Alt(o.Lk)) };
            var altU = alt.Select(p => (p.Item1, p.Item2 + q.Tf)).Reverse();
            c.Coklu(KKonsol, true, alt.Concat(altU).ToArray());
            c.Dikdortgen(KKonsol, U(o.YOn + o.Lk), Alt(o.Lk), U(o.YOn + o.Lk - 0.010), Ust(0));
            foreach (var s in o.DelikS) c.Daire(KKonsol, U(o.YOn + s), m.ZKonsol(s), o.DelikD / 2);
            // kök bağlantısı
            double zc = o.ZAlt + o.Hk / 2, zk = o.KonsolUst - o.HKok / 2;
            if (h.G.KonsolMafsal)
            {
                // çift köşebent (yan görünüş): öndeki köşebendin gövde kanadı, dışa dönük kanadın kesiti, bulon başları
                double y0 = o.YOn + (m.Orme ? q.Tp1 : 0), kb = h.Kosebent.B / 1000, kt = h.Kosebent.T / 1000, fh = h.FinH / 1000;
                if (m.Orme) c.Dikdortgen(Katmanlar.Levha, U(o.YOn), zc - q.Hp / 2, U(o.YOn + q.Tp1), zc + q.Hp / 2);
                c.Dikdortgen(Katmanlar.Levha, U(y0), zk - fh / 2, U(y0 + kb), zk + fh / 2);
                c.Cizgi(Katmanlar.Levha, U(y0 + kt), zk - fh / 2, U(y0 + kt), zk + fh / 2);
                KaynakIsaret(c, U(y0) - 0.006, zk + fh / 2); KaynakIsaret(c, U(y0) - 0.006, zk - fh / 2);
                for (int i = 0; i < h.FinN; i++) BulonBas(c, U(y0 + h.FinE / 1000), zk + (i - (h.FinN - 1) / 2.0) * h.FinP / 1000, h.FinD);
            }
            else if (m.Orme)
            {
                c.Dikdortgen(Katmanlar.Levha, U(o.YOn), zc - q.Hp / 2, U(o.YOn + q.Tp1), zc + q.Hp / 2);
                c.Dikdortgen(Katmanlar.Levha, U(o.YOn + q.Tp1), zc - q.Hp / 2, U(o.YOn + s0), zc + q.Hp / 2);
                foreach (var zb in new[] { zc - q.Hp / 2 + 0.05, zc + q.Hp / 2 - 0.05 })
                {
                    double d = BulonCapM(h.G.KonsolBulon);
                    c.Dikdortgen(Katmanlar.Ankraj, U(o.YOn - 0.025), zb - d / 2, U(o.YOn + s0 + 0.025), zb + d / 2);
                    c.Dikdortgen(Katmanlar.Ankraj, U(o.YOn - 0.012), zb - d * 0.9, U(o.YOn), zb + d * 0.9);
                    c.Dikdortgen(Katmanlar.Ankraj, U(o.YOn + s0), zb - d * 0.9, U(o.YOn + s0 + 0.012), zb + d * 0.9);
                }
            }
            else
            {
                c.Dikdortgen(Katmanlar.Levha, U(o.YOn), zk - q.Hp / 2, U(o.YOn + s0), zk + q.Hp / 2);
                KaynakIsaret(c, U(o.YOn) - 0.006, zk + q.Hp / 2); KaynakIsaret(c, U(o.YOn) - 0.006, zk - q.Hp / 2);
            }
            // aşıklar + dikmeler, cam
            foreach (var yr in o.AsikY)
            {
                KutuKesit(c, KAsik, U(yr), o.AsikZ, m.Asik.B / 1000, m.Asik.H / 1000, m.Asik.Tw / 1000);
                double alt0 = o.AsikZ - m.Asik.H / 2000;
                if (alt0 - o.KonsolUst > 0.004) c.Dikdortgen(KAsik, U(yr) - 0.015, o.KonsolUst, U(yr) + 0.015, alt0);
            }
            c.Dikdortgen(KCam, U(o.CamY0), o.CamAlt, U(o.CamY1), o.CamAlt + o.CamKalinlik);
            // gergi ve uç bağlantıları
            bool boru = h.G.Gergi == GergiTuru.Boru;
            double gd = boru ? m.GergiBoru.D / 1000 : m.GergiCap / 1000, kw = h.KulakGen / 1000;
            double ya = o.YOn + o.SGergi, za = o.ZGergiAlt, yu = o.YOn, zu = o.ZGergiUst;
            double dl = Math.Sqrt((ya - yu) * (ya - yu) + (za - zu) * (za - zu)), ey = (yu - ya) / dl, ez = (zu - za) / dl;
            if (boru)
            {
                double kl = h.LamaBoy / 1000 + 0.45;
                if (h.G.GergiPimli) PimliGergiCiz(c, h, U, !olcu, true, olcu ? kl : null); else GergiBoruCiz(c, h, U, !olcu, true, olcu ? kl : null);
                if (olcu)
                {
                    var ga = h.GergiUcGeo(false); var gp = h.PimUcGeo(false); var a0 = h.G.GergiPimli ? gp.BoruUcu : ga.A; double bu = U(a0.Y + ga.Ey * kl), bz = a0.Z + ga.Ez * kl;
                    c.Cizgi(Katmanlar.Kaynak, bu - 0.04, bz - 0.04, bu + 0.04, bz + 0.04); c.Yazi(Katmanlar.Yazi, bu + 0.03, bz + 0.03, 9, "GERGİ (üst ucu: ayrı detay)", 0, 0);
                }
            }
            else
            {
                double e0 = kw * 0.9, lUst = olcu ? 0.45 : dl - 2 * e0;
                var (bu, bz) = (U(ya + ey * (e0 + lUst)), za + ez * (e0 + lUst));
                Bant(c, KGergi, U(ya + ey * e0), za + ez * e0, bu, bz, gd);
                if (olcu) { c.Cizgi(Katmanlar.Kaynak, bu - 0.04, bz - 0.04, bu + 0.04, bz + 0.04); c.Yazi(Katmanlar.Yazi, bu + 0.03, bz + 0.03, 9, "GERGİ (üst kiriş ön yüzüne)", 0, 0); }
                c.Dikdortgen(Katmanlar.Levha, U(ya) - kw / 2, o.KonsolUst, U(ya) + kw / 2, za + kw / 2);
                c.Daire(Katmanlar.Ankraj, U(ya), za, BulonCapM(h.G.GergiPim) / 2);
                if (!olcu) { c.Dikdortgen(Katmanlar.Levha, U(yu), zu - kw / 2, U(yu + kw), zu + kw / 2); c.Daire(Katmanlar.Ankraj, U(yu + kw / 2), zu, BulonCapM(h.G.GergiPim) / 2); }
            }
            if (!olcu) return;
            var sx = new List<double> { o.YOn, o.YOn + o.Lk, o.YOn + o.SGergi, o.YOn + o.SEgim }; sx.AddRange(o.DelikS.Select(s => o.YOn + s));
            var su = sx.Distinct().Select(U).OrderBy(v => v).ToList();
            Zincir(c, su, Alt(o.Lk) - 0.02, -0.30 * 250 / c.S);
        }

        private static double BulonCapM(string ad) => MarkizHesap.BulonCap(ad) / 1000;

        private static Cizim Kesit(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var c = new Cizim { S = S20 };
            double U(double y) => -y;
            double ust = Math.Max(o.UstKot, o.CepheUst);
            // mevcut kolon (görünüş), üst kiriş, zemin
            c.Dikdortgen(Katmanlar.Mimari, U(0), 0, U(-o.KolonD), ust);
            c.Dikdortgen(Katmanlar.Mimari, U(0), ust - 0.60, U(-o.KolonD), ust);
            c.Cizgi(Katmanlar.Beton, U(o.CamY1 + 0.6), 0, U(-o.KolonD - 0.6), 0);
            for (double u = U(o.CamY1 + 0.6); u < U(-o.KolonD - 0.6); u += 0.10) c.Cizgi(Katmanlar.Tarama, u, 0, u - 0.06, -0.06);
            // cephe
            double cy0 = !double.IsNaN(h.A.CepheY0) ? h.A.CepheY0 : o.CepheY - 0.05, cy1 = !double.IsNaN(h.A.CepheY1) ? h.A.CepheY1 : o.CepheY + 0.05;
            c.Dikdortgen(KCephe, U(cy1), o.CepheAlt, U(cy0), o.CepheUst);
            c.Yazi(Katmanlar.Yazi, U(cy1) - 0.04, o.CepheAlt + 1.0, 10, "CEPHE DİKMESİ — KAPSAM DIŞI (cephe firmasınca)", 90, 0);
            // kiriş mesnet levhaları (kolon yan yüzünde, kesit doğrultusunda görünüş) ve ankraj somunları
            for (int k = 0; k < 2; k++)
            {
                var zk = h.Duzenler[k]; double yc = h.MesnetYc, zc = m.ZOrta(k), bp = zk.Bp / 1000, hp = zk.Hp / 1000;
                c.Dikdortgen(Katmanlar.Levha, U(yc - bp / 2), zc - hp / 2, U(yc + bp / 2), zc + hp / 2);
                foreach (var (py, pz) in zk.Konumlar(m.KirisH(k) * 1000)) BulonBas(c, U(yc + py / 1000), zc + pz / 1000, zk.D);
                c.Poz(U(yc - bp / 2), zc - hp / 2 + 0.03, U(-o.KolonD) + 0.20, zc - hp / 2 - 0.12, k == 0 ? "LV1a" : "LV1b", $"{(k == 0 ? "ALT" : "ÜST")} KİRİŞ MESNET LEVHASI {zk.Tanim} (kolon yan yüzünde)");
                if (zk.Sargi) { double ts = zk.T / 1000; c.Dikdortgen(Katmanlar.Levha, U(0), zc - hp / 2, U(ts), zc + hp / 2); c.Dikdortgen(Katmanlar.Levha, U(-o.KolonD - ts), zc - hp / 2, U(-o.KolonD), zc + hp / 2); }
            }
            for (int k = 0; k < 2 && !m.Orme; k++)
            {
                var kp = m.KP[k]; double z0 = k == 0 ? o.ZAlt : o.ZUst;
                ProfilKesit(c, KKiris, kp, U, o.YOn, z0);
                c.Poz(U(o.YOn - kp.B / 2000), z0 + kp.H / 1000, U(o.YOn - kp.B / 2000) + 0.45, z0 + kp.H / 1000 + 0.25, k == 0 ? "AK" : "ÜK", (k == 0 ? "ALT KİRİŞ " : "ÜST KİRİŞ ") + kp.Gorunen);
            }
            // örme kirişler
            for (int k = 0; k < 2 && m.Orme; k++)
            {
                var q = Ol(h, k); double yf = m.YFront(k), yb = m.YBack(k), zb = m.ZBot(k), zt = m.ZTop(k), t = m.Baslik[k].Tw / 1000;
                foreach (var (yy, zz) in new[] { (yf, zb), (yf, zt), (yb, zb), (yb, zt) }) KutuKesit(c, KKiris, U(yy), zz, q.Bc, q.Hc, t);
                c.Dikdortgen(KKiris, U(yf) - q.Ob / 2, zb + q.Hc / 2, U(yf) + q.Ob / 2, zt - q.Hc / 2);
                c.Dikdortgen(KKiris, U(yb) - q.Ob / 2, zb + q.Hc / 2, U(yb) + q.Ob / 2, zt - q.Hc / 2);
                c.Dikdortgen(KKiris, U(yf) + q.Bc / 2, zt - q.Ob / 2, U(yb) - q.Bc / 2, zt + q.Ob / 2);
                c.Dikdortgen(KKiris, U(yf) + q.Bc / 2, zb - q.Ob / 2, U(yb) - q.Bc / 2, zb + q.Ob / 2);
                c.Poz(U((yf + yb) / 2), zt + q.Hc / 2, U((yf + yb) / 2) + 0.45, zt + q.Hc / 2 + 0.25, k == 0 ? "AK" : "ÜK", (k == 0 ? "ALT" : "ÜST") + $" ÖRME KİRİŞ {Mm(o.Wk)}×{Mm(o.Hk)}");
            }
            KonsolYan(h, c, U, false);
            // etiketler
            c.Poz(U(o.YOn + o.Lk * 0.55), o.KonsolUst - o.HKok / 2, U(o.YOn + o.Lk * 0.55) - 0.2, o.KonsolUst - 0.55, "K1", $"KONSOL I{Mm(o.HKok)}…{Mm(o.HUc)}×{h.G.KonsolB:0}×{h.G.KonsolTw:0}×{h.G.KonsolTf:0}");
            double ym = o.YOn + o.SGergi * 0.5, zm = (o.ZGergiAlt + o.ZGergiUst) / 2;
            c.Poz(U(ym), zm, U(ym) - 0.45, zm + 0.35, "G1", h.G.Gergi == GergiTuru.Boru ? $"GERGİ BORUSU {m.GergiBoru.Ad}" : $"GERGİ ÇUBUĞU Ø{m.GergiCap:0}");
            c.Poz(U(o.AsikY[^1]), o.AsikZ, U(o.AsikY[^1]) - 0.3, o.CamAlt + 0.35, "A1", $"AŞIK {m.Asik.Ad}");
            Not(c, U(o.CamY1), o.CamAlt + 0.06, Kaplamalar.Bul(h.G.Kaplama).Ad.ToUpper(Tr), Yh, 0);
            // kotlar
            double uk = U(-o.KolonD) + 0.55;
            foreach (var kt in new[] { 0, o.ZAlt, o.ZUst, o.ZUst + m.KirisH(1), o.CamAlt + o.CamKalinlik, o.CepheUst }.Distinct()) KotIsareti(c, uk, kt, kt);
            // ölçüler
            var su = new List<double> { U(o.YOn + o.Lk), U(o.YOn + o.SGergi), U(o.YOn), U(0), U(-o.KolonD) }.OrderBy(v => v).ToList();
            Zincir(c, su, o.KonsolUst + 0.0, 0.0 + (o.ZUst + m.KirisH(1) - o.KonsolUst) + 0.35);
            var sa = new List<double> { U(o.CamY1) }; sa.AddRange(o.AsikY.Select(U)); sa.Add(U(o.CamY0)); sa.Add(U(o.YOn)); sa = sa.OrderBy(v => v).ToList();
            Zincir(c, sa, o.CamAlt + o.CamKalinlik, 0.20);
            var sz = new List<double> { 0, o.ZAlt, o.ZAlt + m.KirisH(0), o.ZUst, o.ZUst + m.KirisH(1), o.CepheUst }.Distinct().OrderBy(v => v).ToList();
            Zincir(c, sz, U(-o.KolonD), 0.22, false);
            Olc(c, U(o.YOn + o.Lk), o.KonsolUst, U(o.YOn + o.Lk), o.KonsolUst - o.HUc, 0.20);
            Olc(c, U(o.YOn + 0.05), o.KonsolUst, U(o.YOn + 0.05), o.KonsolUst - o.HKok, -0.20);
            Baslik(c, "A-A KESİTİ (1:20)");
            return c;
        }

        // ------------------------------------------------------------------ örme kiriş detayı
        private static Cizim KirisDetayDolu(MarkizHesap h, int k)
        {
            var m = h.M; var o = m.Geo; var kp = m.KP[k]; var c = new Cizim { S = S20 }; var z = h.Duzenler[k]; var q = Ol(h, 0);
            string on = k == 0 ? "AK" : "ÜK"; double hh = kp.H / 1000, tf = kp.Tf / 1000, z0 = k == 0 ? o.ZAlt : o.ZUst;
            // ön görünüş (z yerel: 0 = kiriş altı)
            c.Dikdortgen(KKiris, 0, 0, o.L, hh);
            if (!kp.Yatay) { c.Cizgi(KKiris, 0, tf, o.L, tf); c.Cizgi(KKiris, 0, hh - tf, o.L, hh - tf); }
            double hp = z.Hp / 1000;
            c.Dikdortgen(Katmanlar.Levha, -z.T / 1000, hh / 2 - hp / 2, 0, hh / 2 + hp / 2);
            c.Dikdortgen(Katmanlar.Levha, o.L, hh / 2 - hp / 2, o.L + z.T / 1000, hh / 2 + hp / 2);
            if (!m.Orme)
            {
                // mesnet yan levhaları (ön yüzde görünür) ve bulonlar: sol uç yuvarlak delik, sağ uç uzun delik (kayar)
                double lf = h.YanLevhaBoyK(k) / 1000, xb = (h.MesnetBosluk + h.MesnetKenar) / 1000, pzb = h.MesnetPz(k) / 1000, d0 = (h.MesnetBulonD + 2) / 1000, ky = h.Kayma / 1000; int ns = h.MesnetSira(k);
                foreach (bool sag in new[] { false, true })
                {
                    double x0 = sag ? o.L - lf : 0, xbb = sag ? o.L - xb : xb;
                    c.Dikdortgen(Katmanlar.Levha, x0, 0, x0 + lf, hh);
                    for (int i = 0; i < ns; i++)
                    {
                        double zb = hh / 2 + (i - (ns - 1) / 2.0) * pzb;
                        BulonBas(c, xbb, zb, h.MesnetBulonD);
                        if (sag) c.Coklu(Katmanlar.Gizli, true, Enumerable.Range(0, 13).Select(j => (xbb + ky / 2 + d0 / 2 * Math.Cos(-Math.PI / 2 + j * Math.PI / 12), zb + d0 / 2 * Math.Sin(-Math.PI / 2 + j * Math.PI / 12))).Concat(Enumerable.Range(0, 13).Select(j => (xbb - ky / 2 + d0 / 2 * Math.Cos(Math.PI / 2 + j * Math.PI / 12), zb + d0 / 2 * Math.Sin(Math.PI / 2 + j * Math.PI / 12)))).ToArray());
                    }
                }
                c.Poz(lf / 2, hh, lf + 0.25, hh + 0.90, k == 0 ? "LV12a" : "LV12b", $"MESNET YAN LEVHASI 2 × PL{h.YanLevhaT:0}×{lf * 1000:0}×{hh * 1000:0} her uçta (mesnet levhasına atölyede kaynaklı); {h.MesnetBulonN(k)} + {h.MesnetBulonN(k)} M{h.MesnetBulonD:0} {h.G.BulonSinifi}; SOL uç sabit (yuvarlak delik), SAĞ uç kayar ({d0 * 1000:0}×{(d0 + ky) * 1000:0} uzun delik)");
                if (kp.Kapakli) { c.Kesikli(Katmanlar.Gizli, KapakBosluk, 0, KapakBosluk, hh); c.Kesikli(Katmanlar.Gizli, o.L - KapakBosluk, 0, o.L - KapakBosluk, hh); }
            }
            bool ic = kp.Kapali || (k == 0 && !h.G.KonsolMafsal) || kp.Yatay;   // konsol / gergi hizasında iç levha (diyafram / berkitme)
            foreach (var xc in o.KonsolX)
            {
                if (k == 0)
                {
                    double zk = o.KonsolUst - o.HKok / 2 - z0;
                    if (h.G.KonsolMafsal) { double kbk = h.Kosebent.B / 1000; c.Dikdortgen(Katmanlar.Levha, xc - q.Tw / 2 - kbk, zk - h.FinH / 2000, xc + q.Tw / 2 + kbk, zk + h.FinH / 2000); c.Cizgi(Katmanlar.Levha, xc, zk - h.FinH / 2000, xc, zk + h.FinH / 2000); }
                    else c.Dikdortgen(Katmanlar.Levha, xc - q.Bp / 2, zk - q.Hp / 2, xc + q.Bp / 2, zk + q.Hp / 2);
                }
                else
                {
                    double zg = o.ZGergiUst - z0, w = (h.G.Gergi == GergiTuru.Boru ? h.LamaT : h.KulakGen) / 1000, lh = (h.G.Gergi == GergiTuru.Boru ? h.LamaGen : h.KulakGen) / 1000;
                    c.Dikdortgen(Katmanlar.Levha, xc - w / 2, zg - lh / 2, xc + w / 2, zg + lh / 2);
                }
                if (ic) { c.Cizgi(Katmanlar.Gizli, xc - 0.03, tf, xc - 0.03, hh - tf); c.Cizgi(Katmanlar.Gizli, xc + 0.03, tf, xc + 0.03, hh - tf); }
            }
            var zx = new List<double> { 0 }; zx.AddRange(o.KonsolX); zx.Add(o.L);
            Zincir(c, zx, 0, -0.18);
            Olc(c, 0, 0, o.L, 0, -0.45);
            Olc(c, o.L + 0.05, 0, o.L + 0.05, hh, -0.25);
            string icAd = kp.Kapali ? "DİYAFRAM PL10 (atölyede, kutu kapatılmadan)" : kp.Kapakli ? "BERKİTME PL10 (iki gözde; kapak levhaları kaynatılmadan önce)" : "BERKİTME PL10 (iki yanlı)";
            c.Poz(o.L * 0.3, hh / 2, o.L * 0.3 + 0.15, hh + 0.35, on, $"{(k == 0 ? "ALT" : "ÜST")} KİRİŞ {kp.Gorunen}, L = {Mm(o.L)} (iki uçta mesnet levhası LV1)");
            if (ic) c.Poz(o.KonsolX[0] + 0.03, hh / 2, o.KonsolX[0] + 0.25, -0.40, "", (k == 0 ? "konsol" : "gergi") + " hizasında " + icAd);
            c.Poz(o.KonsolX[1], k == 0 ? (o.KonsolUst - o.HKok / 2 - z0) : (o.ZGergiUst - z0), o.KonsolX[1] + 0.25, hh + 0.65, k == 0 ? (h.G.KonsolMafsal ? "LV2" : "LV3") : "LV4",
                k == 0 ? (h.G.KonsolMafsal ? $"ÇİFT KÖŞEBENT 2 × L{h.Kosebent.B:0}x{h.Kosebent.T:0}, L = {h.FinH:0} (atölyede kirişe kaynaklı; konsol {h.FinN} {h.G.KonsolBulon} ile bulonlanır)" : $"KONSOL ALIN LEVHASI (şantiyede çevre kaynağı a = {h.Tumu.First(e => e.Anahtar == "KonsolBag").D["a"]:0})")
                       : (h.G.GergiPimli ? $"GERGİ KULAĞI PL{h.G.KulakT:0} (damla, R{h.KulakR:0}, taban {h.KulakTaban:0}; kirişe iki yanlı kaynaklı)" : h.G.Gergi == GergiTuru.Boru ? $"GERGİ BAĞLANTI LEVHASI PL{h.LamaGen:0}×{h.LamaBoy + 60:0}×{h.LamaT:0} (kirişe kaynaklı)" : $"GERGİ KULAKLARI 2×PL{h.KulakGen:0}×{h.G.KulakT:0}"));
            c.Yazi(Katmanlar.Baslik, o.L / 2, hh + 1.0, 14, "ÖN GÖRÜNÜŞ", 0, 1);
            // enine kesit 1:10
            var d = new Cizim { S = S10 };
            ProfilKesit(d, KKiris, kp, y => -y, 0, 0);
            Olc(d, 0, hh + 0.02, kp.B / 1000, hh + 0.02, 0.08); Olc(d, kp.B / 1000 + 0.02, 0, kp.B / 1000 + 0.02, hh, -0.08);
            d.Yazi(Katmanlar.Yazi, 0, -0.08, 9, "← ön yüz (markiz / cephe tarafı)", 0, 0);
            if (kp.Kapali) d.Yazi(Katmanlar.Yazi, 0, -0.16, 9, $"UPN başlık uçları üst ve alttan sürekli kaynaklı (a = {h.Tumu.First(e => e.Anahtar == "Kaynak").D.GetValueOrDefault($"aD{k}", 5):0} mm), uçlar mesnet levhasıyla kapalı", 0, 0);
            else if (kp.Yatay) d.Yazi(Katmanlar.Yazi, 0, -0.16, 9, $"{kp.Ad} gövdesi yatay: ön başlık konsol / gergi bağlantı yüzü" + (kp.Kapakli ? $"; üst ve alt yüz PL{kp.KapakT:0} kapak levhasıyla kapalı (başlıklar arası, dış yüzden yarım V kaynak a = {h.Tumu.FirstOrDefault(e => e.Anahtar == "Kaynak")?.D.GetValueOrDefault($"aK{k}", 6) ?? 6:0}), uçlardan {KapakBosluk * 1000:0} mm geride biter; açık uç bölgelerinde gövdede Ø20 su tahliye deliği" : "; gövdede her 1,0 m de ve uçlarda Ø20 su tahliye deliği (üst kanal)"), 0, 0);
            d.Yazi(Katmanlar.Baslik, kp.B / 2000, hh + 0.20, 14, "ENİNE KESİT (1:10)", 0, 1);
            var b = c.Sinir(); var bd = d.Sinir();
            c.Ekle(d, b.X1 + 60 - bd.X0, b.Y0 - bd.Y0 + 40);
            Baslik(c, $"{(k == 0 ? "ALT" : "ÜST")} KİRİŞ ({on}) DETAYI (1:20) — kotu {KotYazi(z0)} / {KotYazi(z0 + hh)}");
            return c;
        }

        private static Cizim KirisDetay(MarkizHesap h, int k)
        {
            if (!h.M.Orme) return KirisDetayDolu(h, k);
            var m = h.M; var o = m.Geo; var q = Ol(h, k); var c = new Cizim { S = S20 }; var z = h.Duzenler[k];
            string on = k == 0 ? "AK" : "ÜK";
            double zb = m.ZBot(k) - (k == 0 ? o.ZAlt : o.ZUst), zt = m.ZTop(k) - (k == 0 ? o.ZAlt : o.ZUst), hk = o.Hk;
            var xs = m.KirisX[k];
            // ön yüz görünüşü (z yerel: 0 = kiriş altı)
            foreach (var zz in new[] { zb, zt }) c.Dikdortgen(KKiris, 0, zz - q.Hc / 2, o.L, zz + q.Hc / 2);
            for (int i = 0; i < xs.Count; i++)
            {
                double xx = Math.Clamp(xs[i], q.Ob / 2, o.L - q.Ob / 2);
                c.Dikdortgen(KKiris, xx - q.Ob / 2, zb + q.Hc / 2, xx + q.Ob / 2, zt - q.Hc / 2);
                if (i + 1 < xs.Count)
                {
                    double xa = xs[i] + q.Ob / 2, xb = xs[i + 1] - q.Ob / 2;
                    if (i % 2 == 0) Bant(c, KKiris, xa, zb + q.Hc / 2, xb, zt - q.Hc / 2, q.Ob * 0.9);
                    else Bant(c, KKiris, xa, zt - q.Hc / 2, xb, zb + q.Hc / 2, q.Ob * 0.9);
                }
            }
            double hp = z.Hp / 1000, hz = hk / 2;
            c.Dikdortgen(Katmanlar.Levha, -z.T / 1000, hz - hp / 2, 0, hz + hp / 2);
            c.Dikdortgen(Katmanlar.Levha, o.L, hz - hp / 2, o.L + z.T / 1000, hz + hp / 2);
            foreach (var xc in o.KonsolX)
            {
                if (k == 0) c.Dikdortgen(Katmanlar.Levha, xc - q.Bp / 2, hz - q.Hp / 2, xc + q.Bp / 2, hz + q.Hp / 2);
                else { double zg = o.ZGergiUst - o.ZUst, kw = h.KulakGen / 1000; c.Dikdortgen(Katmanlar.Levha, xc - 0.06, zg - kw / 2 - 0.02, xc + 0.06, zg + kw / 2 + 0.02); }
            }
            c.Poz(xs[1] / 2, zt, xs[1] / 2 + 0.15, hk + 0.35, on + "1", $"BAŞLIK {m.Baslik[k].Ad} (4 adet)");
            c.Poz(xs[2], hz, xs[2] + 0.12, hk + 0.65, on + "2", $"DİKME {m.Orgu[k].Ad}");
            c.Poz((xs[2] + xs[3]) / 2, hz, (xs[2] + xs[3]) / 2 + 0.25, -0.40, on + "4", $"DİYAGONAL {m.Orgu[k].Ad}");
            Zincir(c, xs, 0, -0.18);
            Olc(c, 0, 0, o.L, 0, -0.45);
            Olc(c, o.L + 0.05, 0, o.L + 0.05, hk, -0.25);
            c.Yazi(Katmanlar.Baslik, o.L / 2, hk + 0.95, 14, "ÖN (VE ARKA) YÜZ", 0, 1);
            // üst yüz (plan) — 1:20, ön yüzün üstünde
            double v0 = hk + 1.35; double yf = o.Wk - q.Bc / 2, yb = q.Bc / 2;
            foreach (var yy in new[] { yf, yb }) c.Dikdortgen(KKiris, 0, v0 + yy - q.Bc / 2, o.L, v0 + yy + q.Bc / 2);
            for (int i = 0; i < xs.Count; i++)
            {
                double xx = Math.Clamp(xs[i], q.Ob / 2, o.L - q.Ob / 2);
                c.Dikdortgen(KKiris, xx - q.Ob / 2, v0 + yb + q.Bc / 2, xx + q.Ob / 2, v0 + yf - q.Bc / 2);
                if (i + 1 < xs.Count)
                {
                    double xa = xs[i] + q.Ob / 2, xb = xs[i + 1] - q.Ob / 2;
                    if (i % 2 == 0) Bant(c, KKiris, xa, v0 + yf - q.Bc / 2, xb, v0 + yb + q.Bc / 2, q.Ob * 0.9);
                    else Bant(c, KKiris, xa, v0 + yb + q.Bc / 2, xb, v0 + yf - q.Bc / 2, q.Ob * 0.9);
                }
            }
            c.Poz(xs[1], v0 + o.Wk / 2, xs[1] + 0.2, v0 + o.Wk + 0.30, on + "3", $"ENİNE {m.Orgu[k].Ad}");
            Olc(c, o.L + 0.05, v0, o.L + 0.05, v0 + o.Wk, -0.25);
            c.Yazi(Katmanlar.Baslik, o.L / 2, v0 + o.Wk + 0.55, 14, "ÜST (VE ALT) YÜZ", 0, 1);
            // enine kesit 1:10 (sağda)
            var d = new Cizim { S = S10 };
            double t = m.Baslik[k].Tw / 1000;
            foreach (var (yy, zz) in new[] { (q.Bc / 2, zb), (q.Bc / 2, zt), (o.Wk - q.Bc / 2, zb), (o.Wk - q.Bc / 2, zt) }) KutuKesit(d, KKiris, yy, zz, q.Bc, q.Hc, t);
            d.Dikdortgen(KKiris, q.Bc / 2 - q.Ob / 2, zb + q.Hc / 2, q.Bc / 2 + q.Ob / 2, zt - q.Hc / 2);
            d.Dikdortgen(KKiris, o.Wk - q.Bc / 2 - q.Ob / 2, zb + q.Hc / 2, o.Wk - q.Bc / 2 + q.Ob / 2, zt - q.Hc / 2);
            d.Dikdortgen(KKiris, q.Bc, zt - q.Ob / 2, o.Wk - q.Bc, zt + q.Ob / 2);
            d.Dikdortgen(KKiris, q.Bc, zb - q.Ob / 2, o.Wk - q.Bc, zb + q.Ob / 2);
            Olc(d, 0, hk + 0.02, o.Wk, hk + 0.02, 0.08); Olc(d, o.Wk + 0.02, 0, o.Wk + 0.02, hk, -0.08);
            Olc(d, 0, -0.02, q.Bc, -0.02, -0.06, m.Baslik[k].Ad.TrimStart('R'));
            d.Yazi(Katmanlar.Yazi, o.Wk / 2, -0.20, 9, "ÖN YÜZ: markiz / cephe tarafı ←", 0, 1);
            d.Yazi(Katmanlar.Baslik, o.Wk / 2, hk + 0.22, 14, "ENİNE KESİT (1:10)", 0, 1);
            var b = c.Sinir(); var bd = d.Sinir();
            c.Ekle(d, b.X1 + 0.25 * S20 - bd.X0 + 40, b.Y0 - bd.Y0 + 40);
            Baslik(c, $"{(k == 0 ? "ALT" : "ÜST")} ÖRME KİRİŞ ({on}) DETAYI (1:20) — kotu {KotYazi(k == 0 ? o.ZAlt : o.ZUst)} / {KotYazi((k == 0 ? o.ZAlt : o.ZUst) + o.Hk)}");
            return c;
        }

        // ------------------------------------------------------------------ konsol detayı
        private static Cizim KonsolDetay(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var q = Ol(h, 0); var c = new Cizim { S = S10 };
            double U(double y) => -y;
            var kb = h.Tumu.First(e => e.Anahtar == "KonsolBag");
            if (m.Orme) { double t = m.Baslik[0].Tw / 1000; foreach (var zz in new[] { m.ZBot(0), m.ZTop(0) }) KutuKesit(c, KKiris, U(m.YFront(0)), zz, q.Bc, q.Hc, t); }
            else ProfilKesit(c, KKiris, m.KP[0], U, o.YOn, o.ZAlt);
            KonsolYan(h, c, U, true);
            double zk = o.KonsolUst - o.HKok / 2;
            Olc(c, U(o.YOn + o.Lk), o.KonsolUst, U(o.YOn + o.Lk), o.KonsolUst - o.HUc, 0.10);
            Olc(c, U(o.YOn + 0.30), o.KonsolUst, U(o.YOn + 0.30), o.KonsolUst - o.HKok, -0.06);
            string kokNot;
            if (h.G.KonsolMafsal)
            {
                c.Poz(U(o.YOn + h.FinB / 2000), zk + h.FinH / 2000, U(o.YOn) + 0.30, zk + h.FinH / 2000 + 0.20, "LV2", $"ÇİFT KÖŞEBENT 2 × L{h.Kosebent.B:0}x{h.Kosebent.T:0}, L = {h.FinH:0} (dış kanatlar atölyede kirişe a = {kb.D["aw"]:0.#} kaynaklı" + (h.KosBerkitme ? $"; uçlarda üçgen berkitme PL{h.Kosebent.T:0}, LV2b" : "") + ")");
                c.Poz(U(o.YOn + h.FinE / 1000), zk + (h.FinN - 1) / 2.0 * h.FinP / 1000, U(o.YOn) + 0.30, zk + h.FinH / 2000 + 0.36, "B1", $"{h.FinN} BULON {h.G.KonsolBulon} {h.G.BulonSinifi} + 2 PUL + SOMUN (çift tesirli, delik Ø{h.FinD + 2:0})");
                kokNot = $"Mafsallı bağlantı: konsol gövdesi iki köşebent arasına {h.FinN} bulonla bağlanır; konsol ile kiriş arasında 10 mm boşluk bırakılır, şantiyede kaynak yapılmaz.";
            }
            else if (m.Orme)
            {
                double zc = o.ZAlt + o.Hk / 2;
                c.Poz(U(o.YOn + 0.02), zc + q.Hp / 2 - 0.02, U(o.YOn) + 0.25, zc + q.Hp / 2 + 0.15, "LV2", $"KİRİŞ BAĞLANTI LEVHASI PL{q.Bp * 1000:0}×{q.Hp * 1000:0}×15 (atölyede AK ön başlıklarına kaynaklı)");
                c.Poz(U(o.YOn + q.Tp1 + 0.01), zc - q.Hp / 2 + 0.02, U(o.YOn) + 0.25, zc - q.Hp / 2 - 0.15, "LV3", $"KONSOL ALIN LEVHASI PL{q.Bp * 1000:0}×{q.Hp * 1000:0}×{h.G.KonsolLevhaT:0}, 4 {h.G.KonsolBulon} {h.G.BulonSinifi}");
                kokNot = $"Başlık – alın levhası a = {kb.D["af"]:0} mm, gövde – alın levhası a = {kb.D["aw"]:0} mm";
            }
            else
            {
                c.Poz(U(o.YOn + q.Tp2 / 2), zk + q.Hp / 2, U(o.YOn) + 0.25, zk + q.Hp / 2 + 0.15, "LV3", $"KONSOL ALIN LEVHASI PL{q.Bp * 1000:0}×{q.Hp * 1000:0}×{h.G.KonsolLevhaT:0} — şantiyede kirişe çevre kaynağı a = {kb.D["a"]:0} mm");
                kokNot = $"Başlık – alın levhası a = {kb.D["af"]:0} mm, gövde – alın levhası a = {kb.D["aw"]:0} mm (atölye)";
            }
            c.Poz(U(o.YOn + o.Lk * 0.4), o.KonsolUst - q.Tf / 2, U(o.YOn + o.Lk * 0.4) + 0.2, o.KonsolUst + 0.22, "K1", $"ÜST BAŞLIK PL{h.G.KonsolB:0}×{h.G.KonsolTf:0}, GÖVDE PL{h.G.KonsolTw:0}, ALT BAŞLIK PL{h.G.KonsolB:0}×{h.G.KonsolTf:0}");
            if (o.DelikD > 0) c.Poz(U(o.YOn + o.DelikS[0]), m.ZKonsol(o.DelikS[0]), U(o.YOn + o.DelikS[0]) - 0.15, o.KonsolUst - o.HKok - 0.20, "", $"Ø{o.DelikD * 1000:0} GÖVDE BOŞLUĞU ({o.DelikS.Count} ADET)");
            if (h.G.GergiPimli) c.Poz(U(o.YOn + o.SGergi), o.KonsolUst + 0.05, U(o.YOn + o.SGergi) - 0.20, o.KonsolUst + 0.35, "LV4", $"GERGİ KULAĞI PL{h.G.KulakT:0} damla (R{h.KulakR:0}), pim {h.G.GergiPim} — ayrıntı: GERGİ ALT UCU DETAYI");
            else if (h.G.Gergi == GergiTuru.Boru) c.Poz(U(o.YOn + o.SGergi), o.KonsolUst + 0.05, U(o.YOn + o.SGergi) - 0.20, o.KonsolUst + 0.35, "LV4", $"GERGİ BAĞLANTI LEVHASI PL{h.LamaGen:0}×{h.LamaBoy + 60:0}×{h.LamaT:0} (konsol üst başlığına kaynaklı, camda derz)");
            Not(c, U(o.YOn + o.Lk / 2), o.KonsolUst - o.HKok - 0.42, $"Başlık – gövde: iki yanlı sürekli köşe kaynağı a = {kb.D["ag"]:0} mm. " + kokNot, 9, 1);
            // kök bağlantısı görünüşü (sağda)
            var d = new Cizim { S = S10 };
            double hk0 = o.HKok;
            void Konsol(double zz) { d.Dikdortgen(KKonsol, -q.Kb / 2, zz + hk0 / 2 - q.Tf, q.Kb / 2, zz + hk0 / 2); d.Dikdortgen(KKonsol, -q.Kb / 2, zz - hk0 / 2, q.Kb / 2, zz - hk0 / 2 + q.Tf); d.Dikdortgen(KKonsol, -q.Tw / 2, zz - hk0 / 2 + q.Tf, q.Tw / 2, zz + hk0 / 2 - q.Tf); }
            if (h.G.KonsolMafsal)
            {
                // B–B: kök bağlantısının plan kesiti (bulon hizasından): kiriş ön yüzü, iki köşebent, konsol gövdesi, bulon (baş, pullar, somun)
                double fb = h.Kosebent.B / 1000, kt = h.Kosebent.T / 1000, fh = h.FinH / 1000, tw = q.Tw, g = h.FinE / 1000;
                double kirisT = (m.Orme ? 0.015 : (m.KP[0].Kapali ? m.KP[0].Tw : m.KP[0].Tf) / 1000);
                d.Dikdortgen(KKiris, -0.15, -kirisT, 0.15, 0);
                d.Yazi(Katmanlar.Yazi, -0.15, -kirisT - 0.035, 8, m.Orme ? "bağlantı levhası" : $"{m.KP[0].Ad} ön yüzü", 0, 0);
                foreach (int sg in new[] { -1, 1 })
                {
                    double x0 = sg * tw / 2;
                    d.Coklu(Katmanlar.Levha, true, (x0, 0), (x0 + sg * fb, 0), (x0 + sg * fb, kt), (x0 + sg * kt, kt), (x0 + sg * kt, fb), (x0, fb));
                    if (h.KosBerkitme) { double bs = fb - 0.015; d.Coklu(Katmanlar.Gizli, true, (x0 + sg * kt, kt), (x0 + sg * bs, kt), (x0 + sg * kt, bs)); }
                    KaynakIsaret(d, x0 + sg * fb, 0.003);
                }
                d.Dikdortgen(KKonsol, -tw / 2, 0.010, tw / 2, fb + 0.08);
                KirikCizgi(d, -tw * 2, fb + 0.08, tw * 2, fb + 0.08);
                BulonYan(d, -(tw / 2 + kt), tw / 2 + kt, g, h.FinD);
                Olc(d, tw / 2 + kt + 0.04, 0, tw / 2 + kt + 0.04, g, -0.03, $"g={h.FinE:0}");
                Olc(d, -tw / 2 - fb, -kirisT - 0.012, tw / 2 + fb, -kirisT - 0.012, -0.03);
                Olc(d, tw / 2 + fb + 0.01, 0, tw / 2 + fb + 0.01, fb, -0.05, $"{h.Kosebent.B:0}");
                d.Yazi(Katmanlar.Yazi, 0, fb + 0.11, 8, "konsol gövdesi (kiriş yüzünden 10 mm boşluk)", 0, 1);
                d.Yazi(Katmanlar.Baslik, 0, fb + 0.17, 12, "B–B KÖK PLAN KESİTİ", 0, 1);
                var e = new Cizim { S = S10 };
                e.Dikdortgen(Katmanlar.Levha, 0, -fh / 2, fb, fh / 2); e.Cizgi(Katmanlar.Levha, kt, -fh / 2, kt, fh / 2);
                if (h.KosBerkitme) { double bs = fb - 0.015; e.Dikdortgen(Katmanlar.Levha, kt, fh / 2 - kt, bs, fh / 2); e.Dikdortgen(Katmanlar.Levha, kt, -fh / 2, bs, -fh / 2 + kt); e.Yazi(Katmanlar.Yazi, fb + 0.01, fh / 2 - kt / 2, 7, $"uç berkitmesi PL{h.Kosebent.T:0} (üçgen {bs * 1000:0}×{bs * 1000:0}, LV2b)", 0, 0); }
                var zl = new List<double> { -fh / 2 };
                for (int i = 0; i < h.FinN; i++) { double zb = (i - (h.FinN - 1) / 2.0) * h.FinP / 1000; zl.Add(zb); BulonBas(e, g, zb, h.FinD); }
                zl.Add(fh / 2);
                KaynakIsaret(e, 0, fh / 2); KaynakIsaret(e, 0, -fh / 2);
                Olc(e, 0, fh / 2 + 0.01, g, fh / 2 + 0.01, 0.04, $"{h.FinE:0}"); Olc(e, 0, fh / 2 + 0.01, fb, fh / 2 + 0.01, 0.08, $"{h.Kosebent.B:0}");
                Zincir(e, zl, fb + 0.01, -0.05, false);
                e.Yazi(Katmanlar.Yazi, fb / 2, -fh / 2 - 0.05, 8, $"← kiriş ön yüzü: dış kanat ucu boyunca + dönüşler a = {h.Tumu.First(x => x.Anahtar == "KonsolBag").D["aw"]:0.#}", 0, 1);
                e.Yazi(Katmanlar.Baslik, fb / 2, fh / 2 + 0.16, 12, $"KÖŞEBENT L{h.Kosebent.B:0}x{h.Kosebent.T:0} GÖRÜNÜŞÜ", 0, 1);
                var bd0 = d.Sinir(); var be = e.Sinir(); d.Ekle(e, bd0.X1 + 40 - be.X0, (bd0.Y0 + bd0.Y1) / 2 - (be.Y0 + be.Y1) / 2);
            }
            else
            {
                d.Dikdortgen(Katmanlar.Levha, -q.Bp / 2, -q.Hp / 2, q.Bp / 2, q.Hp / 2);
                double zk2 = m.Orme ? zk - (o.ZAlt + o.Hk / 2) : 0;
                Konsol(zk2);
                if (m.Orme)
                {
                    double g2 = (q.Bp - 0.08) / 2, db = BulonCapM(h.G.KonsolBulon);
                    foreach (var zz in new[] { -q.Hp / 2 + 0.05, q.Hp / 2 - 0.05 }) foreach (var yy in new[] { -g2, g2 }) { d.Daire(Katmanlar.Ankraj, yy, zz, db / 2 + 0.001); d.Cizgi(Katmanlar.Ankraj, yy - db, zz, yy + db, zz); d.Cizgi(Katmanlar.Ankraj, yy, zz - db, yy, zz + db); }
                    Olc(d, -g2, -q.Hp / 2 - 0.01, g2, -q.Hp / 2 - 0.01, -0.05);
                }
                Olc(d, -q.Bp / 2, q.Hp / 2 + 0.01, q.Bp / 2, q.Hp / 2 + 0.01, 0.05);
                Olc(d, q.Bp / 2 + 0.01, -q.Hp / 2, q.Bp / 2 + 0.01, q.Hp / 2, -0.06);
                d.Yazi(Katmanlar.Baslik, 0, q.Hp / 2 + 0.14, 12, "ALIN LEVHASI GÖRÜNÜŞÜ", 0, 1);
            }
            var b = c.Sinir(); var bd = d.Sinir();
            c.Ekle(d, b.X1 + 60 - bd.X0, (b.Y0 + b.Y1) / 2 - (bd.Y0 + bd.Y1) / 2);
            Baslik(c, $"MARKİZ KONSOLU (K1) DETAYI (1:10) — {o.KonsolX.Count} ADET");
            return c;
        }

        // ------------------------------------------------------------------ mesnet (ankraj) detayı
        private static Cizim MesnetDetay(MarkizHesap h, int kk)
        {
            var m = h.M; var o = m.Geo; var z = h.Duzenler[kk]; var c = new Cizim { S = S10 }; var q = Ol(h, 0);
            double bp = z.Bp / 1000, hp = z.Hp / 1000, kd = o.KolonD, tp = z.T / 1000, kay = h.KolonMerkezKaymasi / 1000, yc = h.MesnetYc, hk = m.KirisH(kk) * 1000; var ms = h.Mesnetler[kk];
            // kolon yüzü görünüşü: yatay eksen y (kolon genişliği, kolon ortası 0), düşey z (levha merkezine göre)
            double Y(double y) => y - (-kd / 2);
            c.Dikdortgen(Katmanlar.Mimari, -kd / 2, -hp / 2 - 0.15, kd / 2, hp / 2 + 0.15);
            c.Dikdortgen(Katmanlar.Levha, Y(yc) - bp / 2, -hp / 2, Y(yc) + bp / 2, hp / 2);
            if (m.Orme)
            {
                double t = m.Baslik[kk].Tw / 1000;
                foreach (var (yy, zz) in new[] { (m.YFront(kk), m.ZBot(kk)), (m.YFront(kk), m.ZTop(kk)), (m.YBack(kk), m.ZBot(kk)), (m.YBack(kk), m.ZTop(kk)) })
                    KutuKesit(c, KKiris, Y(yy), zz - (m.ZBot(kk) + m.ZTop(kk)) / 2, q.Bc, q.Hc, t);
            }
            else ProfilKesit(c, KKiris, m.KP[kk], Y, o.YOn, -m.KP[kk].H / 2000);
            if (!m.Orme)
            {
                // yan levhalar (kesitte) ve bulonlar: kirişin ön ve arka yüzünde
                var kp = m.KP[kk]; double hb = kp.H / 1000, ty = h.YanLevhaT / 1000, yf = o.YOn, yr = o.YOn - kp.B / 1000, tfl = (kp.Yatay ? kp.Tf : kp.Tw) / 1000, pzb = h.MesnetPz(kk) / 1000; int ns = h.MesnetSira(kk);
                bool yanda = kp.Yatay || kp.KapaliKesit;
                if (yanda)
                {
                    c.Dikdortgen(Katmanlar.Levha, Y(yf), -hb / 2, Y(yf + ty), hb / 2); c.Dikdortgen(Katmanlar.Levha, Y(yr - ty), -hb / 2, Y(yr), hb / 2);
                    for (int i = 0; i < ns; i++)
                    {
                        double zb = (i - (ns - 1) / 2.0) * pzb;
                        BulonYan(c, Y(yf - tfl), Y(yf + ty), zb, h.MesnetBulonD);
                        BulonYan(c, Y(yr - ty), Y(yr + tfl), zb, h.MesnetBulonD);
                    }
                }
                if (z.Sargi) { double ts = z.T / 1000; c.Dikdortgen(Katmanlar.Levha, -kd / 2 - ts, -hp / 2, -kd / 2, hp / 2); c.Dikdortgen(Katmanlar.Levha, kd / 2, -hp / 2, kd / 2 + ts, hp / 2); c.Yazi(Katmanlar.Yazi, kd / 2 + ts + 0.01, hp / 2 - 0.03, 8, "sargı kanadı", 0, 0); }
            }
            var poz = z.Konumlar(hk).ToList();
            foreach (var (py, pz) in poz) BulonBas(c, Y(yc) + py / 1000, pz / 1000, z.D);
            var ys = poz.Select(p => p.Y).Distinct().OrderBy(v => v).Select(v => Y(yc) + v / 1000).ToList();
            var zs = poz.Select(p => p.Z).Distinct().OrderBy(v => v).Select(v => v / 1000).ToList();
            var zy = new List<double> { -kd / 2 }; zy.AddRange(ys); zy.Add(kd / 2);
            Zincir(c, zy, hp / 2 + 0.15, 0.06);
            Olc(c, Y(yc) - bp / 2, -hp / 2, Y(yc) + bp / 2, -hp / 2, -0.06);
            var zz2 = new List<double> { -hp / 2 }; zz2.AddRange(zs); zz2.Add(hp / 2);
            Zincir(c, zz2, Y(yc) + bp / 2, -0.08, false);
            c.Yazi(Katmanlar.Yazi, 0, -hp / 2 - 0.30, 9, $"KOLON YÜZÜ ({o.KolonSol} / {o.KolonSag}, kolon genişliği {Mm(kd)} mm) — kenara uzaklık ca = {h.KenarMesafe(z):0} mm; {(kk == 0 ? "alt" : "üst")} kiriş {(m.Orme ? "örme" : m.KP[kk].Gorunen)}", 0, 1);
            c.Yazi(Katmanlar.Baslik, 0, hp / 2 + 0.32, 12, "KOLON YÜZÜNDEN GÖRÜNÜŞ", 0, 1);
            _ = kay;
            // yan kesit: kolon içine ankraj
            var d = new Cizim { S = S10 };
            double hef = z.Hef / 1000, L = AnkrajVidaDetayi.Boy(z.D, z.Hef, z.T) / 1000;
            d.Dikdortgen(Katmanlar.Mimari, -0.40, -hp / 2 - 0.15, 0, hp / 2 + 0.15);
            BetonTarama(d, -0.40, -hp / 2 - 0.15, 0, hp / 2 + 0.15, 0.06);
            d.Dikdortgen(Katmanlar.Levha, 0, -hp / 2, tp, hp / 2);
            foreach (var zz in zs)
            {
                d.Dikdortgen(Katmanlar.Ankraj, -hef, zz - z.D / 2000, L - hef, zz + z.D / 2000);
                d.Dikdortgen(Katmanlar.Ankraj, tp, zz - z.D / 1000, tp + z.D * 0.8 / 1000, zz + z.D / 1000);
            }
            if (m.Orme) foreach (var zz in new[] { m.ZBot(kk), m.ZTop(kk) }) d.Dikdortgen(KKiris, tp, zz - (m.ZBot(kk) + m.ZTop(kk)) / 2 - q.Hc / 2, tp + 0.30, zz - (m.ZBot(kk) + m.ZTop(kk)) / 2 + q.Hc / 2);
            else
            {
                // yan levha (kanat) görünüşü: mesnet levhasına kaynaklı, kiriş başlığına bulonlu; sol uçta yuvarlak, sağ uçta uzun delik
                var kp = m.KP[kk]; double hb = kp.H / 1000, lf = h.YanLevhaBoyK(kk) / 1000, gap = h.MesnetBosluk / 1000, xb = tp + (h.MesnetBosluk + h.MesnetKenar) / 1000;
                double db = h.MesnetBulonD, d0 = (db + 2) / 1000, ky = h.Kayma / 1000, pzb = h.MesnetPz(kk) / 1000; int ns = h.MesnetSira(kk);
                d.Dikdortgen(KKiris, tp + gap, -hb / 2, tp + 0.42, hb / 2); KirikCizgi(d, tp + 0.42, -hb / 2 - 0.02, tp + 0.42, hb / 2 + 0.02);
                if (kp.Kapakli) d.Yazi(Katmanlar.Yazi, tp + 0.30, hb / 2 + 0.012, 7, $"kapak PL{kp.KapakT:0} uçtan {KapakBosluk * 1000:0} mm geride", 0, 1);
                d.Dikdortgen(Katmanlar.Levha, tp, -hb / 2, tp + lf, hb / 2);
                KaynakIsaret(d, tp + 0.004, hb / 2); KaynakIsaret(d, tp + 0.004, -hb / 2);
                for (int i = 0; i < ns; i++)
                {
                    double zb = (i - (ns - 1) / 2.0) * pzb;
                    BulonBas(d, xb, zb, db);
                    // sağ uç uzun deliği (kesikli): d0 × (d0 + kayma)
                    d.Coklu(Katmanlar.Gizli, true, Enumerable.Range(0, 13).Select(j => (xb + ky / 2 + d0 / 2 * Math.Cos(-Math.PI / 2 + j * Math.PI / 12), zb + d0 / 2 * Math.Sin(-Math.PI / 2 + j * Math.PI / 12))).Concat(Enumerable.Range(0, 13).Select(j => (xb - ky / 2 + d0 / 2 * Math.Cos(Math.PI / 2 + j * Math.PI / 12), zb + d0 / 2 * Math.Sin(Math.PI / 2 + j * Math.PI / 12)))).ToArray());
                }
                var zl = new List<double> { -hb / 2 }; for (int i = 0; i < ns; i++) zl.Add((i - (ns - 1) / 2.0) * pzb); zl.Add(hb / 2);
                Zincir(d, zl, tp + lf + 0.01, -0.05, false);
                Olc(d, tp, -hb / 2 - 0.01, tp + lf, -hb / 2 - 0.01, -0.05, $"{lf * 1000:0}"); Olc(d, tp, -hb / 2 - 0.01, xb, -hb / 2 - 0.01, -0.09, $"{(xb - tp) * 1000:0}"); Olc(d, tp, hb / 2 + 0.01, tp + gap, hb / 2 + 0.01, 0.04, $"{gap * 1000:0}");
                d.Yazi(Katmanlar.Yazi, -0.40, -hp / 2 - 0.21, 8, $"2 × yan levha PL{h.YanLevhaT:0}×{lf * 1000:0}×{hb * 1000:0} (atölyede, iki yüzden a = {ms.D.GetValueOrDefault("aw", h.Tumu.First(e => e.Anahtar == (kk == 0 ? "MesnetBagAlt" : "MesnetBagUst")).D["aw"]):0.#})", 0, 1);
                d.Yazi(Katmanlar.Yazi, -0.40, -hp / 2 - 0.25, 8, $"{2 * h.MesnetBulonN(kk)} M{db:0} {h.G.BulonSinifi}: SOL uç Ø{d0 * 1000:0} yuvarlak delik, SAĞ uç {d0 * 1000:0}×{(d0 + ky) * 1000:0} uzun delik (kesikli) + 8 mm pul levhası, kontra somun", 0, 1);
                if (z.Sargi)
                {
                    double sb = z.SargiB / 1000;
                    d.Dikdortgen(Katmanlar.Levha, -sb, -hp / 2, 0, hp / 2);
                    d.Yazi(Katmanlar.Yazi, -0.40, hp / 2 + 0.21, 8, $"sargı kanadı PL{z.T:0}×{z.SargiB:0}×{z.Hp:0} (kolonun ön ve arka yüzünde, harçla oturtulur)", 0, 1);
                }
            }
            Olc(d, -hef, zs[0] - 0.03, 0, zs[0] - 0.03, -0.05, $"hef={z.Hef:0}");
            Olc(d, 0, hp / 2 + 0.01, tp, hp / 2 + 0.01, 0.05, $"{z.T:0}");
            d.Yazi(Katmanlar.Baslik, 0, hp / 2 + 0.32, 12, "YAN KESİT", 0, 1);
            var b = c.Sinir(); var bd = d.Sinir();
            c.Ekle(d, b.X1 + 50 - bd.X0, (b.Y0 + b.Y1) / 2 - (bd.Y0 + bd.Y1) / 2);
            var hr = KimyasalHarclar.Bul(h.G.KimyasalHarc);
            var cv = AnkrajVidaDetayi.Ciz(z.D, z.Hef, z.T, h.G.AnkrajSinifi, hr.Ad, DwgYazici.OlcuStil, 9, AnkrajVidaDetayi.Notlar(z.D, z.Hef, z.T, h.G.AnkrajSinifi, hr.Ad, hr.Tau, hr.Urunler));
            b = c.Sinir(); var bv = cv.Sinir();
            c.Ekle(cv, b.X0 - bv.X0, b.Y0 - 70 - bv.Y1);
            Baslik(c, $"{(kk == 0 ? "ALT" : "ÜST")} KİRİŞ MESNEDİ (LV1{(kk == 0 ? "a" : "b")}) DETAYI (1:10) — {z.Tanim}, 2 ADET (iki kolonda; levha kolon ortasında; oran {ms.Oran.ToString("0.00", Tr)})");
            return c;
        }

        // ------------------------------------------------------------------ aşık – konsol bağlantısı ve yatay çapraz bağlantısı
        private static Cizim AsikBagDetay(MarkizHesap h)
        {
            var m = h.M; var c = new Cizim { S = S5 };
            double kb = h.G.KonsolB / 1000, tf = h.G.KonsolTf / 1000, tw = h.G.KonsolTw / 1000, ab = m.Asik.B / 1000, ah = m.Asik.H / 1000, at = m.Asik.Tw / 1000, tp = h.AsikTabanT / 1000, bp = h.AsikTabanB / 1000;
            double d = MarkizHesap.BulonCap(h.AsikBulon), yb = h.AsikBulonY / 1000, xbz = h.AsikBulonX / 1000;
            // 1) aşık ekseni boyunca kesit (görünüş x = konsol başlığı genişliği yönü değil, aşığa dik): yatay eksen y (aşığa dik), düşey z
            c.Dikdortgen(KKonsol, -0.10, -tf, 0.10, 0); KirikCizgi(c, -0.10, -tf - 0.01, -0.10, 0.01); KirikCizgi(c, 0.10, -tf - 0.01, 0.10, 0.01);
            c.Dikdortgen(KKonsol, -tw / 2, -tf - 0.06, tw / 2, -tf);
            c.Dikdortgen(Katmanlar.Levha, -bp / 2, 0, bp / 2, tp);
            c.Dikdortgen(KAsik, -ab / 2, tp, ab / 2, tp + ah); c.Dikdortgen(KAsik, -ab / 2 + at, tp + at, ab / 2 - at, tp + ah - at);
            KaynakIsaret(c, -ab / 2, tp); KaynakIsaret(c, ab / 2, tp);
            foreach (int sg in new[] { -1, 1 })
            {
                // bulonlar çapraz konumda: biri +x, biri −x tarafında (gövdeden uzak); bu kesitte ikisi de görünür
                double y = sg * yb;
                c.Dikdortgen(Katmanlar.Ankraj, y - d / 2000, -tf - 0.012, y + d / 2000, tp + 0.012);
                var (s, mm) = AnkrajVidaDetayi.Somun(d); c.Dikdortgen(Katmanlar.Ankraj, y - s / 2000, tp, y + s / 2000, tp + mm / 1000); c.Dikdortgen(Katmanlar.Ankraj, y - s / 2000, -tf - mm / 1000, y + s / 2000, -tf);
            }
            Olc(c, -bp / 2, -tf - 0.03, bp / 2, -tf - 0.03, -0.03, $"{bp * 1000:0}");
            Olc(c, -yb, tp + ah + 0.01, yb, tp + ah + 0.01, 0.03, $"{2 * yb * 1000:0}");
            c.Yazi(Katmanlar.Yazi, 0, -tf - 0.10, 8, $"aşık {m.Asik.Ad} taban levhası LV13 PL{h.AsikTabanT:0}×{h.AsikTabanB:0}×{h.G.KonsolB:0}'e atölyede iki yandan a = {h.Tumu.First(e => e.Anahtar == "AsikBag").D["aw"]:0.#} kaynaklı", 0, 1);
            c.Yazi(Katmanlar.Yazi, 0, -tf - 0.13, 8, $"2 {h.AsikBulon} {h.G.BulonSinifi} (çapraz konumda, gövdeden {xbz * 1000:0} mm), delik Ø{d + 2:0}; aşık konsol üzerinde süreklidir", 0, 1);
            c.Yazi(Katmanlar.Baslik, 0, tp + ah + 0.07, 11, "AŞIK – KONSOL BAĞLANTISI (1:5)", 0, 1);
            // 2) planda taban levhası: bulonların çapraz yerleşimi
            var p = new Cizim { S = S5 };
            p.Dikdortgen(KKonsol, -kb / 2, -0.12, kb / 2, 0.12); p.Kesikli(KKonsol, -tw / 2, -0.12, -tw / 2, 0.12); p.Kesikli(KKonsol, tw / 2, -0.12, tw / 2, 0.12);
            p.Dikdortgen(Katmanlar.Levha, -kb / 2, -bp / 2, kb / 2, bp / 2);
            p.Dikdortgen(KAsik, -kb / 2 - 0.04, -ab / 2, kb / 2 + 0.04, ab / 2);
            BulonBas(p, xbz, -yb, d); BulonBas(p, -xbz, yb, d);
            Olc(p, -kb / 2, bp / 2 + 0.01, kb / 2, bp / 2 + 0.01, 0.03, $"{h.G.KonsolB:0}");
            Olc(p, 0, -yb, xbz, -yb, -0.035, $"{xbz * 1000:0}");
            p.Yazi(Katmanlar.Yazi, 0, -0.12 - 0.03, 8, "PLAN (konsol başlığı, taban levhası, aşık)", 0, 1);
            var b = c.Sinir(); var bpp = p.Sinir(); c.Ekle(p, b.X1 + 40 - bpp.X0, (b.Y0 + b.Y1) / 2 - (bpp.Y0 + bpp.Y1) / 2);
            if (h.G.YatayCapraz)
            {
                // 3) yatay çapraz bağlantısı: konsol üst başlığına kaynaklı kulak + çatal uç + pim; gergi tandeli çubuk ortasında
                var q = new Cizim { S = S5 }; double dc = m.CaprazCap / 1000;
                q.Dikdortgen(KKonsol, -0.12, -tf, 0.12, 0);
                q.Dikdortgen(Katmanlar.Levha, -0.04, 0, 0.04, 0.06); q.Daire(Katmanlar.Ankraj, 0, 0.035, (dc + 0.002) / 2);
                q.Dikdortgen(KGergi, 0.02, 0.035 - dc / 2, 0.22, 0.035 + dc / 2);
                q.Dikdortgen(KGergi, 0.0, 0.035 - 0.022, 0.07, 0.035 + 0.022);
                KaynakIsaret(q, -0.04, 0); KaynakIsaret(q, 0.04, 0);
                q.Yazi(Katmanlar.Yazi, 0, -tf - 0.04, 8, $"kulak LV14 PL10×80×60 (konsol üst başlığına iki yandan a = 5), çatal uç + pim M{m.CaprazCap:0}; çubuk Ø{m.CaprazCap:0}, ortada gergi tandeli (elle gerdirilir)", 0, 1);
                q.Yazi(Katmanlar.Baslik, 0, 0.12, 11, "YATAY ÇAPRAZ BAĞLANTISI (1:5)", 0, 1);
                b = c.Sinir(); var bq = q.Sinir(); c.Ekle(q, b.X1 + 40 - bq.X0, (b.Y0 + b.Y1) / 2 - (bq.Y0 + bq.Y1) / 2);
            }
            Baslik(c, $"AŞIK VE ÇAPRAZ BAĞLANTILARI (1:5) — {m.Geo.KonsolX.Count * m.Geo.AsikY.Count} AŞIK BAĞLANTISI");
            return c;
        }

        // ------------------------------------------------------------------ pimli gergi ucu (damla kulak + çatal başlık)
        /// <summary>Pimli uç (görünüş): kulak, çatal, kapak, pim + kubbe somun; boru BoruUcu'ndan diğer uca (ya da kırpılmış boyda).</summary>
        private static void PimUcCiz(Cizim c, MarkizHesap h, MarkizHesap.PimUc u, Func<double, double> U, Func<double, double> Z, bool detay)
        {
            var b = h.M.GergiBoru; double D = b.D / 1000, d = h.PimD / 1000, dir = u.Ust ? -1 : 1;
            c.Coklu(Katmanlar.Levha, true, u.Kulak.Select(p => (U(p.Y), Z(p.Z))).ToArray());
            c.Coklu(KGergi, true, u.Catal.Select(p => (U(p.Y), Z(p.Z))).ToArray());
            // kapak levhası: eksene dik, genişlik D + 10 mm, kalınlık 15 mm
            double ny = -u.Ez, nz = u.Ey, w = D / 2 + 0.005, ey = u.Ey * dir, ez = u.Ez * dir, tk = h.KapakT / 1000;
            var k0 = u.Kapak; var k1 = (k0.Y + ey * tk, k0.Z + ez * tk);
            c.Coklu(KGergi, true, (U(k0.Y + ny * w), Z(k0.Z + nz * w)), (U(k1.Item1 + ny * w), Z(k1.Item2 + nz * w)), (U(k1.Item1 - ny * w), Z(k1.Item2 - nz * w)), (U(k0.Y - ny * w), Z(k0.Z - nz * w)));
            c.Daire(Katmanlar.Ankraj, U(u.P.Y), Z(u.P.Z), d / 2);
            c.Daire(Katmanlar.Ankraj, U(u.P.Y), Z(u.P.Z), d * 0.85);                     // kubbe somun
            if (detay) { c.Cizgi(Katmanlar.Aks, U(u.P.Y) - d * 1.4, Z(u.P.Z), U(u.P.Y) + d * 1.4, Z(u.P.Z)); c.Cizgi(Katmanlar.Aks, U(u.P.Y), Z(u.P.Z) - d * 1.4, U(u.P.Y), Z(u.P.Z) + d * 1.4); }
        }

        private static void PimliGergiCiz(Cizim c, MarkizHesap h, Func<double, double> U, bool ust, bool alt, double? kirp = null)
        {
            var ua = h.PimUcGeo(false); var uu = h.PimUcGeo(true); double D = h.M.GergiBoru.D / 1000;
            var a0 = ua.BoruUcu; var a1 = uu.BoruUcu;
            if (kirp.HasValue) a1 = (a0.Y + ua.Ey * kirp.Value, a0.Z + ua.Ez * kirp.Value);
            Bant(c, KGergi, U(a0.Y), a0.Z, U(a1.Y), a1.Z, D);
            if (alt) PimUcCiz(c, h, ua, U, z => z, false);
            if (ust) PimUcCiz(c, h, uu, U, z => z, false);
        }

        /// <summary>Pim kesiti: çatal levhaları – kulak – çatal levhaları, pim, pullar ve iki ucunda kubbe somun.</summary>
        private static Cizim PimKesit(MarkizHesap h, string ad)
        {
            var c = new Cizim { S = S5 }; double tl = h.G.KulakT / 1000, tf = h.G.CatalT / 1000, g = MarkizHesap.PimBosluk / 1000, d = h.PimD / 1000, rl = h.KulakR / 1000, rf = h.CatalR / 1000;
            double x0 = -(tl / 2 + g + tf), x1 = -x0;
            c.Dikdortgen(Katmanlar.Levha, -tl / 2, -rl, tl / 2, rl);
            c.Dikdortgen(KGergi, -(tl / 2 + g + tf), -rf, -(tl / 2 + g), rf);
            c.Dikdortgen(KGergi, tl / 2 + g, -rf, tl / 2 + g + tf, rf);
            double pul = 0.003, kub = d * 0.85;
            c.Dikdortgen(Katmanlar.Ankraj, x0 - pul - 0.012, -d / 2, x1 + pul + 0.016, d / 2);
            c.Dikdortgen(Katmanlar.Ankraj, x0 - pul, -d * 0.9, x0, d * 0.9); c.Dikdortgen(Katmanlar.Ankraj, x1, -d * 0.9, x1 + pul, d * 0.9);
            // kubbe somunlar (iki uçta)
            foreach (int sgn in new[] { -1, 1 })
            {
                double xs = sgn < 0 ? x0 - pul : x1 + pul, hs = d * 0.8;
                var n = new List<(double, double)> { (xs, -kub), (xs + sgn * hs * 0.55, -kub) };
                for (int i = 0; i <= 10; i++) { double t = -Math.PI / 2 + Math.PI * i / 10; n.Add((xs + sgn * (hs * 0.55 + hs * 0.45 * Math.Cos(t)), kub * Math.Sin(t))); }
                n.Add((xs, kub));
                c.Coklu(Katmanlar.Ankraj, true, n.ToArray());
            }
            c.Cizgi(Katmanlar.Aks, x0 - 0.04, 0, x1 + 0.04, 0);
            Olc(c, -tl / 2, rl + 0.01, tl / 2, rl + 0.01, 0.02, $"{h.G.KulakT:0}");
            Olc(c, tl / 2 + g, rf + 0.01, tl / 2 + g + tf, rf + 0.01, 0.045, $"{h.G.CatalT:0}");
            Olc(c, -(tl / 2 + g), -rf - 0.01, tl / 2 + g, -rf - 0.01, -0.02, $"{h.G.KulakT + 2 * MarkizHesap.PimBosluk:0}");
            c.Yazi(Katmanlar.Yazi, 0, -rf - 0.075, 8, $"pim {h.G.GergiPim} {h.G.BulonSinifi} (delik Ø{h.PimDelik:0}), kubbe somun DIN 1587 + pul (iki uçta)", 0, 1);
            c.Yazi(Katmanlar.Baslik, 0, rl + 0.06, 12, ad, 0, 1);
            return c;
        }

        private static Cizim PimDetay(MarkizHesap h, bool ust)
        {
            var m = h.M; var o = m.Geo; var u = h.PimUcGeo(ust); var kb = h.Tumu.First(e => e.Anahtar == (ust ? "GergiBagUst" : "GergiBagAlt"));
            var c = new Cizim { S = S5 };
            double U(double y) => -(y - u.W.Y); double Z(double z) => z - u.W.Z;
            double D = m.GergiBoru.D / 1000, dir = ust ? -1 : 1;
            if (!ust)
            {
                double tf = h.G.KonsolTf / 1000, ka = u.W.Y - 0.40, kbY = u.W.Y + 0.40, h0 = Math.Min(m.KonsolH(u.W.Y - o.YOn), 0.18);
                c.Dikdortgen(KKonsol, U(kbY), Z(o.KonsolUst - tf), U(ka), Z(o.KonsolUst));
                c.Cizgi(KKonsol, U(kbY), Z(o.KonsolUst - h0), U(ka), Z(o.KonsolUst - h0));
                KirikCizgi(c, U(kbY), Z(o.KonsolUst), U(kbY), Z(o.KonsolUst - h0)); KirikCizgi(c, U(ka), Z(o.KonsolUst), U(ka), Z(o.KonsolUst - h0));
                c.Yazi(Katmanlar.Yazi, U(ka) - 0.01, Z(o.KonsolUst - 0.12), 9, $"K1 KONSOL (üst başlık PL{h.G.KonsolB:0}×{h.G.KonsolTf:0})", 0, 2);
                foreach (var yr in o.AsikY.Where(v => v > ka && v < kbY)) KutuKesit(c, KAsik, U(yr), Z(o.AsikZ), m.Asik.B / 1000, m.Asik.H / 1000, m.Asik.Tw / 1000);
                double camA = o.CamAlt, camU = o.CamAlt + o.CamKalinlik, ky0 = u.Kulak.Where(p => p.Z <= camU + 1e-6 && p.Z >= camA - 0.05).Select(p => p.Y).DefaultIfEmpty(u.W.Y).Min(), ky1 = u.Kulak.Where(p => p.Z <= camU + 0.05).Select(p => p.Y).DefaultIfEmpty(u.W.Y).Max();
                double g0 = u.W.Y - 0.03, g1 = u.W.Y + 0.03;
                foreach (var p in u.Kulak.Zip(u.Kulak.Skip(1).Append(u.Kulak[0])))
                    if ((p.First.Z - camA) * (p.Second.Z - camA) <= 0 || (p.First.Z - camU) * (p.Second.Z - camU) <= 0) { double t = Math.Abs(p.Second.Z - p.First.Z) < 1e-9 ? 0 : (camA - p.First.Z) / (p.Second.Z - p.First.Z); double yy = p.First.Y + (p.Second.Y - p.First.Y) * Math.Clamp(t, 0, 1); g0 = Math.Min(g0, yy); g1 = Math.Max(g1, yy); }
                g0 -= 0.003; g1 += 0.003;
                c.Dikdortgen(KCam, U(g0), Z(camA), U(ka), Z(camU)); c.Dikdortgen(KCam, U(kbY), Z(camA), U(g1), Z(camU));
                c.Yazi(Katmanlar.Yazi, U(ka) + 0.01, Z(camU) + 0.012, 8, $"cam (kulak geçişinde {h.G.KulakT + 6:0} mm derz)", 0, 2);
                _ = ky0; _ = ky1;
                KaynakIsaret(c, U(u.W.Y - u.Taban / 2) - 0.006, Z(o.KonsolUst)); KaynakIsaret(c, U(u.W.Y + u.Taban / 2) + 0.006, Z(o.KonsolUst));
                Olc(c, U(u.W.Y + u.Taban / 2), Z(o.KonsolUst), U(u.W.Y - u.Taban / 2), Z(o.KonsolUst), -0.05, $"{u.Taban * 1000:0}");
                Olc(c, U(u.W.Y) + 0.0, Z(o.KonsolUst), U(u.W.Y), Z(u.P.Z), 0.0, "");
                Olc(c, U(u.P.Y) + u.Rl + 0.03, Z(o.KonsolUst), U(u.P.Y) + u.Rl + 0.03, Z(u.P.Z), -0.02, $"{(u.P.Z - o.KonsolUst) * 1000:0}");
            }
            else
            {
                if (m.Orme) { var q = Ol(h, 1); double t = m.Baslik[1].Tw / 1000; foreach (var zz in new[] { m.ZBot(1), m.ZTop(1) }) KutuKesit(c, KKiris, U(m.YFront(1)), Z(zz), q.Bc, q.Hc, t); c.Dikdortgen(Katmanlar.Levha, U(o.YOn), Z(o.ZUst - 0.02), U(o.YOn - 0.015), Z(o.ZUst + o.Hk + 0.02)); }
                else
                {
                    ProfilKesit(c, KKiris, m.KP[1], y => U(y), o.YOn, Z(o.ZUst)); var kp = m.KP[1];
                    if (kp.Kapali || kp.Yatay) c.Poz(U(o.YOn - kp.B / 2000), Z(o.ZUst + kp.H / 2000) - 0.02, U(o.YOn - kp.B / 2000) + 0.10, Z(o.ZUst) - 0.10, "LV7", (kp.Kapali ? "DİYAFRAM" : "BERKİTME") + " PL10 (gergi hizasında, kiriş içinde)");
                }
                double zc = u.TabanMerkez;
                KaynakIsaret(c, U(o.YOn) - 0.006, Z(zc + u.Taban / 2) + 0.004); KaynakIsaret(c, U(o.YOn) - 0.006, Z(zc - u.Taban / 2) - 0.004);
                Olc(c, U(o.YOn), Z(zc - u.Taban / 2), U(o.YOn), Z(zc + u.Taban / 2), 0.05, $"{u.Taban * 1000:0}");
                Olc(c, U(o.YOn), Z(u.P.Z) - u.Rl - 0.03, U(u.P.Y), Z(u.P.Z) - u.Rl - 0.03, 0.0, $"{(o.YOn - u.P.Y) * 1000:0}");
            }
            PimUcCiz(c, h, u, U, Z, true);
            double l2 = 0.30; var bU = (u.BoruUcu.Y + u.Ey * dir * l2, u.BoruUcu.Z + u.Ez * dir * l2);
            Bant(c, KGergi, U(u.BoruUcu.Y), Z(u.BoruUcu.Z), U(bU.Item1), Z(bU.Item2), D);
            { double nx = -u.Ez, nz = u.Ey; KirikCizgi(c, U(bU.Item1 + nx * D * 0.7), Z(bU.Item2 + nz * D * 0.7), U(bU.Item1 - nx * D * 0.7), Z(bU.Item2 - nz * D * 0.7)); }
            c.Cizgi(Katmanlar.Aks, U(u.W.Y - u.Ey * dir * 0.03), Z(u.W.Z - u.Ez * dir * 0.03), U(bU.Item1 + u.Ey * dir * 0.05), Z(bU.Item2 + u.Ez * dir * 0.05));
            c.Daire(Katmanlar.Baslik, 0, 0, 0.006);
            c.Yazi(Katmanlar.Baslik, 0.012, ust ? 0.012 : -0.022, 9, ust ? "ÇN (gergi ekseni × kiriş ön yüzü)" : "ÇN (gergi ekseni × konsol üstü)", 0, 0);
            // yarıçap ve çatal ölçüleri
            Olc(c, U(u.P.Y), Z(u.P.Z), U(u.P.Y) - u.Rl * 0.7071, Z(u.P.Z) + u.Rl * 0.7071, 0, $"R{h.KulakR:0}");
            Olc(c, U(u.P.Y), Z(u.P.Z), U(u.P.Y) + u.Rf * 0.7071, Z(u.P.Z) - u.Rf * 0.7071, 0, $"R{h.CatalR:0}");
            Olc(c, U(u.P.Y), Z(u.P.Z), U(u.Kapak.Y), Z(u.Kapak.Z), ust ? 0.05 : -0.05, $"{Math.Sqrt(Math.Pow(u.Kapak.Y - u.P.Y, 2) + Math.Pow(u.Kapak.Z - u.P.Z, 2)) * 1000:0}");
            double alfa = Math.Atan2(Math.Abs(u.Ez), Math.Abs(u.Ey)) * 180 / Math.PI;
            c.Yazi(Katmanlar.Yazi, U(bU.Item1) + 0.03, Z(bU.Item2), 9, $"α = {alfa:0.0}° (yatayla)", 0, 0);
            // etiketler
            double ex = U(u.P.Y), ez0 = Z(u.P.Z);
            c.Poz(U((u.W.Y + u.P.Y) / 2), Z((u.W.Z + u.P.Z) / 2), ex - 0.25, ez0 + 0.16, "LV4", $"KULAK PL{h.G.KulakT:0}, damla biçimli (ucu R{h.KulakR:0}, taban {u.Taban * 1000:0}), {(ust ? "kiriş ön yüzüne" : "konsol üst başlığına")} iki yanlı a = {kb.D["aL"]:0.#}, kaynak taşlanır");
            c.Poz(ex + u.Rf * 0.5 * (ust ? -1 : 1), ez0 + u.Rf * 0.3, ex + 0.18, ez0 + 0.26, "LV11", $"ÇATAL 2 × PL{h.G.CatalT:0} (ucu R{h.CatalR:0}, boruya doğru daralır), kapağa iki yanlı a = {kb.D["aC"]:0.#}");
            c.Poz(U(u.Kapak.Y), Z(u.Kapak.Z), U(u.Kapak.Y) + 0.18, Z(u.Kapak.Z) - 0.12, "LV9", $"BORU BAŞLIK KAPAĞI PL{h.KapakT:0} Ø{m.GergiBoru.D + 10:0}, boruya çevre kaynağı a = {kb.D["aP"]:0.#}");
            c.Poz(U(bU.Item1 - u.Ey * dir * 0.06), Z(bU.Item2 - u.Ez * dir * 0.06), U(bU.Item1) - 0.10, Z(bU.Item2) + (ust ? -0.08 : 0.08), "G1", $"GERGİ BORUSU {m.GergiBoru.Ad}");
            c.Poz(ex, ez0, ex - 0.20, ez0 - 0.14, "", $"PİM {h.G.GergiPim} {h.G.BulonSinifi}, iki ucunda kubbe somun");
            var ks = PimKesit(h, ust ? "F–F (pimden)" : "E–E (pimden)");
            var bb = c.Sinir(); var bk = ks.Sinir(); c.Ekle(ks, bb.X1 + 40 - bk.X0, bb.Y1 - bk.Y1);
            bb = c.Sinir();
            c.Ogeler.Add(new OYazi(Katmanlar.Yazi, (bb.X0 + bb.X1) / 2, bb.Y0 - 14, 8, $"N = {kb.D["N"]:0.0} kN (tasarım). Kontroller: rapor \"{kb.Ad}\" (oran {kb.Oran.ToString("0.00", Tr)}). Kenar berkitmesi yoktur; levha kenarları yuvarlatılıp kaynaklar taşlanır." + (ust ? " Montaj: kulaklar atölyede kaynaklı, gergi şantiyede pimlenir." : ""), 0, 1));
            // parça ve ölçü listesi
            {
                var (pd, pt) = AnkrajVidaDetayi.Pul(h.PimD); double kubH = Math.Ceiling(1.4 * h.PimD / 5) * 5, lp = Math.Ceiling((h.G.KulakT + 2 * MarkizHesap.PimBosluk + 2 * h.G.CatalT + 2 * pt + 2 * 0.8 * h.PimD) / 5) * 5;
                double aK = h.KulakR - h.PimDelik / 2, aC = h.CatalR - h.PimDelik / 2, lc = Math.Sqrt(Math.Pow(u.Kapak.Y - u.P.Y, 2) + Math.Pow(u.Kapak.Z - u.P.Z, 2)) * 1000 + h.CatalR;
                var sat = new[]
                {
                    "PARÇA VE ÖLÇÜ LİSTESİ (bir uç için)",
                    $"LV4  KULAK          1 adet  PL{h.G.KulakT:0}, damla biçimli: uç R{h.KulakR:0}, taban {u.Taban * 1000:0} mm, pim deliği Ø{h.PimDelik:0} (matkapla, raybalı)",
                    $"                              a = R − d0/2 = {aK:0} mm ≥ 1,33·beff = {1.33 * h.KulakBeff:0} mm;  w = 2R = {2 * h.KulakR:0} mm ≥ 2·beff + d = {2 * h.KulakBeff + h.PimD:0} mm  (beff = 2t + 16 = {h.KulakBeff:0})",
                    $"LV11 ÇATAL LEVHASI  2 adet  PL{h.G.CatalT:0}: uç R{h.CatalR:0}, boy ≈ {lc:0} mm, boruya doğru Ø{m.GergiBoru.D:0} genişliğe daralır, delik Ø{h.PimDelik:0}; iç açıklık {h.G.KulakT + 2 * MarkizHesap.PimBosluk:0} mm",
                    $"                              a = {aC:0} mm ≥ {1.33 * h.CatalBeff:0} mm;  w = {2 * h.CatalR:0} mm ≥ {2 * h.CatalBeff + h.PimD:0} mm",
                    $"LV9  KAPAK          1 adet  PL{h.KapakT:0} Ø{m.GergiBoru.D + 10:0}: boruya çevre kaynağı a = {kb.D["aP"]:0.#}; çatal levhaları kapağa iki yanlı a = {kb.D["aC"]:0.#}",
                    $"PİM                 1 adet  {h.G.GergiPim} {h.G.BulonSinifi} dişli pim, L ≈ {lp:0} mm (diş kulak içine girmez, düz gövde ezilme bölgesinde)",
                    $"KUBBE SOMUN         2 adet  DIN 1587 {h.G.GergiPim} (yükseklik ≈ {kubH:0} mm) + 2 pul Ø{pd:0}×{pt:0}; sıkılıp kilitlenir (Loctite / nokta)",
                    $"KAYNAK              kulak – {(ust ? "kiriş ön yüzü" : "konsol üst başlığı")} iki yanlı köşe a = {kb.D["aL"]:0.#}, taşlanır; tüm kenarlar kırılır (R2)",
                };
                var bb0 = c.Sinir(); double yy = bb0.Y0 - 30;
                foreach (var t in sat) { c.Ogeler.Add(new OYazi(t.StartsWith("PARÇA") ? Katmanlar.TabloBaslik1 : Katmanlar.Yazi, bb0.X0, yy, 9, t, 0, 0)); yy -= 15; }
            }
            Baslik(c, ust ? "GERGİ ÜST UCU – ÜST KİRİŞ PİMLİ BİRLEŞİMİ (1:5)" : "GERGİ ALT UCU – KONSOL PİMLİ BİRLEŞİMİ (1:5)");
            return c;
        }

        // ------------------------------------------------------------------ gergi uç birleşimleri (boru): alt uç ve üst uç ayrı detaylar
        private const double S5 = 1000;   // 1:5

        /// <summary>Gergi borusu + uç levhaları (kesit / konsol görünüşünde): levha çokgenleri ve borunun iki ucu arası.</summary>
        private static void GergiBoruCiz(Cizim c, MarkizHesap h, Func<double, double> U, bool ust, bool alt, double? kirp = null)
        {
            var ga = h.GergiUcGeo(false); var gu = h.GergiUcGeo(true); double D = h.M.GergiBoru.D / 1000;
            var a0 = ga.A; var a1 = gu.A;
            if (kirp.HasValue) a1 = (a0.Y + ga.Ey * kirp.Value, a0.Z + ga.Ez * kirp.Value);
            Bant(c, KGergi, U(a0.Y), a0.Z, U(a1.Y), a1.Z, D);
            if (alt) c.Coklu(Katmanlar.Levha, true, ga.Levha.Select(p => (U(p.Y), p.Z)).ToArray());
            if (ust) c.Coklu(Katmanlar.Levha, true, gu.Levha.Select(p => (U(p.Y), p.Z)).ToArray());
        }

        private static void KirikCizgi(Cizim c, double x1, double y1, double x2, double y2)
        {
            double mx = (x1 + x2) / 2, my = (y1 + y2) / 2, dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy), nx = -dy / l * 0.012, ny = dx / l * 0.012;
            c.Coklu(Katmanlar.Kaynak, false, (x1, y1), (mx - dx * 0.05, my - dy * 0.05), (mx + nx, my + ny), (mx - nx, my - ny), (mx + dx * 0.05, my + dy * 0.05), (x2, y2));
        }

        /// <summary>Boru ucu kesiti: yarık boru içinden geçen levha ve dört dikiş.</summary>
        private static Cizim BoruUcKesit(MarkizHesap h, string ad)
        {
            var c = new Cizim { S = S5 }; var b = h.M.GergiBoru; double r = b.D / 2000, t = h.LamaT / 1000, w = h.LamaGen / 1000, et = b.T / 1000;
            c.Daire(KGergi, 0, 0, r); c.Daire(KGergi, 0, 0, r - et);
            c.Dikdortgen(Katmanlar.Levha, -w / 2, -t / 2, w / 2, t / 2);
            foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1) })
            {
                double x = sx * Math.Sqrt(Math.Max(r * r - t * t / 4, 0)), y = sy * t / 2, a = 0.004;
                c.Dolu(Katmanlar.Kaynak, (x, y), (x + sx * a, y), (x, y + sy * a));
            }
            Olc(c, -r, -r - 0.01, r, -r - 0.01, -0.02, $"Ø{b.D:0.#}");
            Olc(c, w / 2 + 0.01, -t / 2, w / 2 + 0.01, t / 2, -0.02, $"{h.LamaT:0}");
            var kb = h.Tumu.First(e => e.Anahtar == "GergiBagAlt");
            c.Yazi(Katmanlar.Yazi, 0, -r - 0.07, 8, $"yarık genişliği {h.LamaT + 2:0} mm; 4 dikiş a = {kb.D["aB"]:0.#} mm × {h.LamaBoy:0} mm", 0, 1);
            c.Yazi(Katmanlar.Baslik, 0, r + 0.05, 12, ad, 0, 1);
            return c;
        }

        /// <summary>Gergi levhasının serbest kenar berkitmesi (levhaya dik PL60×8): görünüşte kenar boyunca 8 mm şerit.</summary>
        private static void KenarBerkitmesi(Cizim c, MarkizHesap.GergiUc g, int ei, Func<double, double> U, Func<double, double> Z)
        {
            if (ei < 0) return;
            var p1 = g.Levha[ei]; var p2 = g.Levha[(ei + 1) % g.Levha.Count];
            Bant(c, Katmanlar.Levha, U(p1.Y), Z(p1.Z), U(p2.Y), Z(p2.Z), 0.008);
            double mx = (U(p1.Y) + U(p2.Y)) / 2, mz = (Z(p1.Z) + Z(p2.Z)) / 2;
            c.Poz(mx, mz, mx - 0.12, mz + 0.10, "LV10", $"KENAR BERKİTMESİ PL60×8, L = {Math.Sqrt(Math.Pow(p2.Y - p1.Y, 2) + Math.Pow(p2.Z - p1.Z, 2)) * 1000:0} (levhaya dik, iki yanlı köşe kaynağı)");
        }

        private static Cizim GergiAltDetay(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var g = h.GergiUcGeo(false); var kb = h.Tumu.First(e => e.Anahtar == "GergiBagAlt");
            var c = new Cizim { S = S5 };
            double U(double y) => -(y - g.W.Y); double Z(double z) => z - g.W.Z;
            double D = m.GergiBoru.D / 1000, tf = h.G.KonsolTf / 1000, y0 = Math.Min(g.Levha[0].Y, g.Levha[1].Y), y1 = Math.Max(g.Levha[0].Y, g.Levha[1].Y);
            double ka = g.W.Y - 0.40, kbY = g.W.Y + 0.40, h0 = m.KonsolH(g.W.Y - o.YOn);
            // konsol (görünüş): üst başlık, gövde sınırı, kırık çizgi
            c.Dikdortgen(KKonsol, U(kbY), Z(o.KonsolUst - tf), U(ka), Z(o.KonsolUst));
            c.Cizgi(KKonsol, U(kbY), Z(o.KonsolUst - Math.Min(h0, 0.18)), U(ka), Z(o.KonsolUst - Math.Min(h0, 0.18)));
            KirikCizgi(c, U(kbY), Z(o.KonsolUst), U(kbY), Z(o.KonsolUst - Math.Min(h0, 0.18)));
            KirikCizgi(c, U(ka), Z(o.KonsolUst), U(ka), Z(o.KonsolUst - Math.Min(h0, 0.18)));
            c.Yazi(Katmanlar.Yazi, U(ka) - 0.01, Z(o.KonsolUst - 0.12), 9, $"K1 KONSOL (üst başlık PL{h.G.KonsolB:0}×{h.G.KonsolTf:0}, gövde PL{h.G.KonsolTw:0})", 0, 2);
            // gövde berkitmesi (levha altında, gövdenin iki yanı)
            double tst = kb.D["tst"] / 1000;
            c.Dikdortgen(Katmanlar.Gizli, U(g.W.Y + tst / 2), Z(o.KonsolUst - Math.Min(h0, 0.18)), U(g.W.Y - tst / 2), Z(o.KonsolUst - tf));
            c.Poz(U(g.W.Y), Z(o.KonsolUst - 0.08), U(g.W.Y) + 0.12, Z(o.KonsolUst - 0.16), "LV8", $"BERKİTME 2 × PL{kb.D["bst"]:0}×{kb.D["tst"]:0} (gövdenin iki yanı, çalışma noktası hizasında)");
            // aşıklar ve cam (derzli)
            foreach (var yr in o.AsikY.Where(v => v > ka && v < kbY)) KutuKesit(c, KAsik, U(yr), Z(o.AsikZ), m.Asik.B / 1000, m.Asik.H / 1000, m.Asik.Tw / 1000);
            double camA = o.CamAlt, camU = o.CamAlt + o.CamKalinlik, dz0 = g.Levha.Min(p => p.Y) - 0.010, dz1 = g.Levha.Max(p => p.Y) + 0.010;
            c.Dikdortgen(KCam, U(dz0), Z(camA), U(ka), Z(camU)); c.Dikdortgen(KCam, U(kbY), Z(camA), U(dz1), Z(camU));
            c.Yazi(Katmanlar.Yazi, U((dz0 + dz1) / 2), Z(camU) + 0.012, 8, "camda derz (cam firması, silikonla kapatılır)", 0, 1);
            // levha, boru, eksen, çalışma noktası
            c.Coklu(Katmanlar.Levha, true, g.Levha.Select(p => (U(p.Y), Z(p.Z))).ToArray());
            KenarBerkitmesi(c, g, g.Ust ? h.KenarBerkitmeUst : h.KenarBerkitmeAlt, U, Z);
            KaynakIsaret(c, U(y0) - 0.006, Z(o.KonsolUst)); KaynakIsaret(c, U(y1) + 0.006, Z(o.KonsolUst));
            double l2 = h.LamaBoy / 1000 + 0.28;
            var bU = (g.A.Y + g.Ey * l2, g.A.Z + g.Ez * l2);
            Bant(c, KGergi, U(g.A.Y), Z(g.A.Z), U(bU.Item1), Z(bU.Item2), D);
            double et = m.GergiBoru.T / 1000; var sl = (g.A.Y + g.Ey * (h.LamaBoy / 1000 + 0.005), g.A.Z + g.Ez * (h.LamaBoy / 1000 + 0.005));
            Bant(c, Katmanlar.Gizli, U(g.A.Y), Z(g.A.Z), U(sl.Item1), Z(sl.Item2), h.LamaT / 1000 + 0.002);
            { double nx = -g.Ez, nz = g.Ey; KirikCizgi(c, U(bU.Item1 + nx * D * 0.7), Z(bU.Item2 + nz * D * 0.7), U(bU.Item1 - nx * D * 0.7), Z(bU.Item2 - nz * D * 0.7)); }
            c.Cizgi(Katmanlar.Aks, U(g.W.Y - g.Ey * 0.05), Z(g.W.Z - g.Ez * 0.05), U(bU.Item1 + g.Ey * 0.05), Z(bU.Item2 + g.Ez * 0.05));
            c.Daire(Katmanlar.Baslik, 0, 0, 0.006);
            c.Yazi(Katmanlar.Baslik, 0.012, -0.022, 9, "ÇN (çalışma noktası: gergi ekseni × konsol üstü)", 0, 0);
            double alfa = Math.Atan2(Math.Abs(g.Ez), Math.Abs(g.Ey)) * 180 / Math.PI;
            c.Yazi(Katmanlar.Yazi, U(bU.Item1) + 0.03, Z(bU.Item2), 9, $"α = {alfa:0.0}° (yatayla)", 0, 0);
            // ölçüler: taban, bindirme, serbest boy, genişlik, cam – boru ucu
            Olc(c, U(y1), Z(o.KonsolUst), U(y0), Z(o.KonsolUst), -0.05, $"{(y1 - y0) * 1000:0}");
            Olc(c, U(g.W.Y), Z(o.KonsolUst), U(y0), Z(o.KonsolUst), -0.09, $"{(g.W.Y - y0) * 1000:0}");
            Olc(c, U(g.A.Y), Z(g.A.Z), U(g.B.Y), Z(g.B.Z), -0.06, $"bindirme {h.LamaBoy:0}");
            Olc(c, U(g.W.Y), Z(g.W.Z), U(g.A.Y), Z(g.A.Z), -0.06, $"{g.Serbest * 1000:0}");
            Olc(c, U(y0) + 0.0, Z(camU), U(y0), Z(g.A.Z), 0.03, $"{(g.A.Z - camU) * 1000:0}");
            // etiketler
            c.Poz(U((y0 + y1) / 2), Z(o.KonsolUst + 0.03), U(y0) + 0.10, Z(o.KonsolUst) + 0.20, "LV4", $"BAĞLANTI LEVHASI PL{h.LamaT:0} (çokgen, taban {(y1 - y0) * 1000:0} mm), konsol üst başlığına iki yanlı a = {kb.D["aL"]:0.#}");
            c.Poz(U(bU.Item1 - g.Ey * 0.06), Z(bU.Item2 - g.Ez * 0.06), U(bU.Item1) - 0.10, Z(bU.Item2) + 0.08, "G1", $"BORU {m.GergiBoru.Ad}: ucu {h.LamaT + 2:0} mm yarılır, levhaya geçirilip 4 dikişle kaynatılır; boru ucu PL5 kapakla kapatılır");
            var ks = BoruUcKesit(h, "C–C");
            var bb = c.Sinir(); var bk = ks.Sinir(); c.Ekle(ks, bb.X1 + 40 - bk.X0, bb.Y1 - bk.Y1);
            c.Ogeler.Add(new OYazi(Katmanlar.Yazi, (bb.X0 + bb.X1) / 2, bb.Y0 - 14, 8, $"N = {kb.D["N"]:0.0} kN (tasarım). Kontroller: rapor \"Gergi alt ucu\" (oran {kb.Oran.ToString("0.00", Tr)}).", 0, 1));
            Baslik(c, "GERGİ ALT UCU – KONSOL BİRLEŞİMİ (1:5)");
            return c;
        }

        private static Cizim GergiUstDetay(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var g = h.GergiUcGeo(true); var kb = h.Tumu.First(e => e.Anahtar == "GergiBagUst");
            var c = new Cizim { S = S5 };
            double U(double y) => -(y - g.W.Y); double Z(double z) => z - g.W.Z;
            double D = m.GergiBoru.D / 1000;
            // üst kiriş kesiti (gergi hizasında kesilmiş) ya da örme kirişin ön başlıkları
            if (m.Orme) { var q = Ol(h, 1); double t = m.Baslik[1].Tw / 1000; foreach (var zz in new[] { m.ZBot(1), m.ZTop(1) }) KutuKesit(c, KKiris, U(m.YFront(1)), Z(zz), q.Bc, q.Hc, t); c.Dikdortgen(Katmanlar.Levha, U(o.YOn), Z(o.ZUst - 0.02), U(o.YOn - 0.015), Z(o.ZUst + o.Hk + 0.02)); }
            else
            {
                ProfilKesit(c, KKiris, m.KP[1], y => U(y), o.YOn, Z(o.ZUst));
                var kp = m.KP[1];
                if (kp.Kapali || kp.Yatay) c.Poz(U(o.YOn - kp.B / 2000), Z(o.ZUst + kp.H / 2000) - 0.02, U(o.YOn - kp.B / 2000) + 0.10, Z(o.ZUst) - 0.10, "LV7", (kp.Kapali ? "DİYAFRAM" : "BERKİTME") + " PL10 (gergi hizasında, kiriş içinde)");
            }
            double z0 = g.Levha.Min(p => p.Z), z1 = g.Levha.Max(p => p.Z);
            c.Coklu(Katmanlar.Levha, true, g.Levha.Select(p => (U(p.Y), Z(p.Z))).ToArray());
            KenarBerkitmesi(c, g, g.Ust ? h.KenarBerkitmeUst : h.KenarBerkitmeAlt, U, Z);
            KaynakIsaret(c, U(o.YOn) - 0.006, Z(z1) + 0.004); KaynakIsaret(c, U(o.YOn) - 0.006, Z(z0) - 0.004);
            double l2 = h.LamaBoy / 1000 + 0.28;
            var bU = (g.A.Y - g.Ey * l2, g.A.Z - g.Ez * l2);
            Bant(c, KGergi, U(g.A.Y), Z(g.A.Z), U(bU.Item1), Z(bU.Item2), D);
            var sl = (g.A.Y - g.Ey * (h.LamaBoy / 1000 + 0.005), g.A.Z - g.Ez * (h.LamaBoy / 1000 + 0.005));
            Bant(c, Katmanlar.Gizli, U(g.A.Y), Z(g.A.Z), U(sl.Item1), Z(sl.Item2), h.LamaT / 1000 + 0.002);
            { double nx = -g.Ez, nz = g.Ey; KirikCizgi(c, U(bU.Item1 + nx * D * 0.7), Z(bU.Item2 + nz * D * 0.7), U(bU.Item1 - nx * D * 0.7), Z(bU.Item2 - nz * D * 0.7)); }
            c.Cizgi(Katmanlar.Aks, U(g.W.Y + g.Ey * 0.03), Z(g.W.Z + g.Ez * 0.03), U(bU.Item1 - g.Ey * 0.05), Z(bU.Item2 - g.Ez * 0.05));
            c.Daire(Katmanlar.Baslik, 0, 0, 0.006);
            c.Yazi(Katmanlar.Baslik, 0.012, 0.012, 9, "ÇN (gergi ekseni × kiriş ön yüzü)", 0, 0);
            Olc(c, U(o.YOn), Z(z0), U(o.YOn), Z(z1), 0.05, $"{(z1 - z0) * 1000:0}");
            Olc(c, U(o.YOn), Z(g.W.Z), U(o.YOn), Z(z1), 0.09, $"{(z1 - g.W.Z) * 1000:0}");
            Olc(c, U(g.B.Y), Z(g.B.Z), U(g.A.Y), Z(g.A.Z), -0.06, $"bindirme {h.LamaBoy:0}");
            Olc(c, U(g.A.Y), Z(g.A.Z), U(g.W.Y), Z(g.W.Z), -0.06, $"{g.Serbest * 1000:0}");
            Olc(c, U(o.YOn) - 0.0, Z(o.ZGergiUst), U(o.YOn), Z(o.ZUst), -0.14, $"{(o.ZGergiUst - o.ZUst) * 1000:0}");
            c.Poz(U((g.Levha.Min(p => p.Y) + o.YOn) / 2), Z((z0 + z1) / 2), U(o.YOn) - 0.20, Z(z1) + 0.10, "LV4", $"BAĞLANTI LEVHASI PL{h.LamaT:0} (çokgen, taban {(z1 - z0) * 1000:0} mm), kiriş ön yüzüne iki yanlı a = {kb.D["aL"]:0.#}");
            c.Poz(U(bU.Item1 + g.Ey * 0.06), Z(bU.Item2 + g.Ez * 0.06), U(bU.Item1) - 0.10, Z(bU.Item2) - 0.06, "G1", $"BORU {m.GergiBoru.Ad}: ucu yarılır, 4 dikiş a = {kb.D["aB"]:0.#} × {h.LamaBoy:0} mm; boru ucu PL5 kapakla kapatılır");
            var ks = BoruUcKesit(h, "D–D");
            var bb = c.Sinir(); var bk = ks.Sinir(); c.Ekle(ks, bb.X1 + 40 - bk.X0, bb.Y1 - bk.Y1);
            c.Ogeler.Add(new OYazi(Katmanlar.Yazi, (bb.X0 + bb.X1) / 2, bb.Y0 - 14, 8, $"N = {kb.D["N"]:0.0} kN (tasarım). Kontroller: rapor \"Gergi üst ucu\" (oran {kb.Oran.ToString("0.00", Tr)}). Montaj: önce alt uç, gergi boyu yerinde ölçülerek üst uç kaynatılır.", 0, 1));
            Baslik(c, "GERGİ ÜST UCU – ÜST KİRİŞ BİRLEŞİMİ (1:5)");
            return c;
        }

        // ------------------------------------------------------------------ gergi detayı
        private static Cizim GergiDetay(MarkizHesap h)
        {
            var m = h.M; var c = new Cizim { S = S10 };
            bool boru = h.G.Gergi == GergiTuru.Boru;
            if (boru)
            {
                // mesnet yüzü (konsol üst başlığı / kiriş ön yüzü) → bağlantı levhası → yarık boru (bindirme lw)
                double w = h.LamaGen / 1000, lw = h.LamaBoy / 1000, tl = h.LamaT / 1000, gd = m.GergiBoru.D / 1000, tb = m.GergiBoru.T / 1000, boy = lw + 0.06 + 0.25;
                var kb = h.Tumu.First(e => e.Anahtar == "GergiBag");
                c.Dikdortgen(Katmanlar.Mimari, -w / 2 - 0.06, -0.02, w / 2 + 0.06, 0);
                c.Dikdortgen(Katmanlar.Levha, -w / 2, 0, w / 2, lw + 0.06);
                c.Dikdortgen(KGergi, -gd / 2, 0.06, gd / 2, boy); c.Dikdortgen(KGergi, -gd / 2 + tb, 0.06, gd / 2 - tb, boy);
                c.Cizgi(Katmanlar.Kaynak, -gd / 2, 0.06, gd / 2, 0.06);
                KaynakIsaret(c, -w / 2, 0.003); KaynakIsaret(c, w / 2, 0.003); KaynakIsaret(c, gd / 2 + 0.005, 0.06 + lw / 2);
                Olc(c, w / 2 + 0.03, 0.06, w / 2 + 0.03, 0.06 + lw, -0.05, $"bindirme {h.LamaBoy:0}");
                Olc(c, -w / 2, lw + 0.08, w / 2, lw + 0.08, 0.04);
                c.Poz(-w / 4, lw / 2, -w / 2 - 0.20, lw * 0.75, "LV4", $"BAĞLANTI LEVHASI PL{h.LamaGen:0}×{h.LamaBoy + 60:0}×{h.LamaT:0}, mesnete iki yanlı a = {kb.D["aL"]:0.#}");
                c.Poz(gd / 2, boy - 0.05, w / 2 + 0.15, boy, "G1", $"BORU {m.GergiBoru.Ad}: ucu {h.LamaT + 2:0} mm yarılır, levhaya 4 dikiş a = {kb.D["aB"]:0.#} × {h.LamaBoy:0} mm; uç kapatılır");
                Not(c, 0, -0.08, "Gergi boyu montajda ölçülerek kesilir; önce konsol tarafı, sonra kiriş tarafı kaynatılır (konsol ucu hafif ters sehimli tutulur).", 8, 1);
                Baslik(c, "GERGİ UÇ BAĞLANTISI DETAYI (1:10) — konsol ve üst kiriş tarafı aynı (kaynaklı)");
                return c;
            }
            double kw = h.KulakGen / 1000, dp = BulonCapM(h.G.GergiPim), boy2 = 0.45, gc = m.GergiCap / 1000;
            c.Dikdortgen(Katmanlar.Levha, -0.02, -kw / 2, kw + 0.04, -kw / 2 + 0.012);
            c.Dikdortgen(Katmanlar.Levha, 0, -kw / 2, kw, kw / 2);
            c.Daire(Katmanlar.Ankraj, kw / 2, 0, dp / 2);
            c.Daire(Katmanlar.Ankraj, kw / 2, 0, dp * 0.85);
            c.Dikdortgen(KGergi, kw / 2 - 0.01, 0, kw / 2 + 0.01, 0.10);
            c.Dikdortgen(KGergi, kw / 2 - gc / 2, 0.16, kw / 2 + gc / 2, boy2);
            c.Dikdortgen(Katmanlar.Levha, kw / 2 - gc * 0.9, 0.04, kw / 2 + gc * 0.9, 0.16);
            Not(c, kw / 2 + gc + 0.02, 0.10, $"çatal uç (M{m.GergiCap:0} dişli, kontra somunlu)", 8);
            Olc(c, 0, -kw / 2 - 0.02, kw, -kw / 2 - 0.02, -0.04);
            c.Poz(kw / 2 + dp, 0, kw + 0.15, -0.06, "", $"PİM {h.G.GergiPim} {h.G.BulonSinifi} (çift tesirli, somun + kontra / kopilya)");
            c.Poz(0.005, kw / 4, -0.10, kw / 2 + 0.06, "LV4", $"KULAK 2 × PL{h.KulakGen:0}×{h.KulakGen + 40:0}×{h.G.KulakT:0}");
            c.Poz(kw / 2, boy2 - 0.05, kw + 0.15, boy2, "G1", $"Ø{m.GergiCap:0} ÇUBUK, gergi tandeli ile boy ayarı");
            Baslik(c, "GERGİ UÇ BAĞLANTISI DETAYI (1:10) — konsol ve üst kiriş tarafı aynı");
            return c;
        }

        // ------------------------------------------------------------------ metraj
        private static void MetrajHazirla(MarkizHesap h, MarkizPafta p)
        {
            var m = h.M; var o = m.Geo; var z = h.Duzen;
            for (int k = 0; k < 2 && !m.Orme; k++)
            {
                var kp = m.KP[k]; string ad = k == 0 ? "Alt" : "Üst";
                p.Metraj.Add((k == 0 ? "AK1" : "ÜK1", $"{ad} kiriş {kp.Gorunen}" + (kp.Kapali ? " (2 adet UPN, sürekli kaynaklı)" : ""), 1, o.L, o.L * kp.G));
                p.Boya.Add(($"{ad} kiriş {kp.Ad}", o.L, kp.Cevre, 0, o.L * kp.Cevre, o.L * kp.Cevre));
            }
            for (int k = 0; k < 2 && m.Orme; k++)
            {
                string on = k == 0 ? "AK" : "ÜK", ad = k == 0 ? "Alt" : "Üst";
                var bs = m.Baslik[k]; var og = m.Orgu[k];
                var el = m.Elemanlar.Where(e => e.Kiris == k).ToList();
                double cut(Eleman e) => e.Tur == Tur.Baslik ? e.L : Math.Max(0.02, e.L - bs.H / 1000);
                foreach (var (poz, alt, tanim) in new[] { (on + "1", "", $"{ad} kiriş başlığı {bs.Ad}"), (on + "2", "dikme", $"{ad} kiriş dikmesi {og.Ad}"), (on + "3", "enine", $"{ad} kiriş enine bağlantısı {og.Ad}"), (on + "4", "diyagonal", $"{ad} kiriş diyagonali {og.Ad}") })
                {
                    var l = poz.EndsWith("1") ? el.Where(e => e.Tur == Tur.Baslik).ToList() : el.Where(e => e.Tur == Tur.Orgu && e.Alt == alt).ToList();
                    if (l.Count == 0) continue;
                    var kes = poz.EndsWith("1") ? bs : og;
                    double top = l.Sum(cut);
                    int adet = poz.EndsWith("1") ? 4 : l.Count; double boy = poz.EndsWith("1") ? o.L : top / l.Count;
                    p.Metraj.Add((poz, tanim, adet, boy, top * kes.G));
                    p.Boya.Add((tanim, top, kes.Kutu.DisCevre, kes.Kutu.IcCevre, top * kes.Kutu.DisCevre, top * (kes.Kutu.DisCevre + kes.Kutu.IcCevre)));
                }
            }
            int nk = o.KonsolX.Count;
            // konsol: başlıklar + gövde (değişken yükseklik, boşluklar düşülür)
            double tf = h.G.KonsolTf / 1000, tw = h.G.KonsolTw / 1000, b = h.G.KonsolB / 1000, lk = o.Lk - 0.015 - h.G.KonsolLevhaT / 1000;
            double gAlan = 0; for (int i = 0; i < 100; i++) { double s = o.Lk * (i + 0.5) / 100; gAlan += (m.KonsolH(s) - 2 * tf) * o.Lk / 100; }
            gAlan -= o.DelikS.Count * Math.PI * o.DelikD * o.DelikD / 4;
            double kg1 = (2 * b * tf * lk + gAlan * tw) * 7850;
            p.Metraj.Add(("K1", $"Markiz konsolu I{Mm(o.HKok)}…{Mm(o.HUc)}×{h.G.KonsolB:0}×{h.G.KonsolTw:0}×{h.G.KonsolTf:0} (kaynaklı)", nk, lk, nk * kg1));
            double kYuz = nk * (2 * (2 * b * lk) + 2 * gAlan + 2 * (o.HKok + o.HUc) / 2 * tf * 0);
            p.Boya.Add(("Markiz konsolu (levhalar iki yüz)", nk * lk, 0, 0, kYuz, kYuz));
            foreach (var r in Enumerable.Range(0, o.AsikY.Count))
                if (r == 0) { double l = o.CamX1 - o.CamX0; p.Metraj.Add(("A1", $"Cam taşıyıcı aşık {m.Asik.Ad}", o.AsikY.Count, l, o.AsikY.Count * l * m.Asik.G)); p.Boya.Add(($"Aşık {m.Asik.Ad}", o.AsikY.Count * l, m.Asik.Kutu.DisCevre, m.Asik.Kutu.IcCevre, o.AsikY.Count * l * m.Asik.Kutu.DisCevre, o.AsikY.Count * l * (m.Asik.Kutu.DisCevre + m.Asik.Kutu.IcCevre))); }
            double lg = m.Gergiler[0].E.L - (h.G.Gergi == GergiTuru.Boru ? 0.06 - 2 * h.LamaBoy / 1000 * 0 : 2 * h.KulakGen / 1000 * 0.9);
            if (h.G.GergiPimli) { var b0 = h.PimUcGeo(false).BoruUcu; var b1 = h.PimUcGeo(true).BoruUcu; lg = Math.Sqrt(Math.Pow(b1.Y - b0.Y, 2) + Math.Pow(b1.Z - b0.Z, 2)); }
            if (h.G.Gergi == GergiTuru.Boru) { p.Metraj.Add(("G1", $"Gergi borusu {m.GergiBoru.Ad}", nk, lg, nk * lg * m.GergiBoru.G)); p.Boya.Add(($"Gergi borusu {m.GergiBoru.Ad}", nk * lg, m.GergiBoru.Cevre, 0, nk * lg * m.GergiBoru.Cevre, nk * lg * m.GergiBoru.Cevre)); }
            else { double ag = Math.PI * m.GergiCap * m.GergiCap / 4e6; p.Metraj.Add(("G1", $"Gergi çubuğu Ø{m.GergiCap:0} (dişli uçlu, tandelli)", nk, lg, nk * lg * ag * 7850)); p.Boya.Add(($"Gergi çubuğu Ø{m.GergiCap:0}", nk * lg, Math.PI * m.GergiCap / 1000, 0, nk * lg * Math.PI * m.GergiCap / 1000, nk * lg * Math.PI * m.GergiCap / 1000)); }
            void Lv(string poz, string tanim, int adet, double bm, double hm, double tm)
            {
                p.Metraj.Add((poz, $"{tanim} PL{bm * 1000:0}×{hm * 1000:0}×{tm * 1000:0}", adet, 0, adet * bm * hm * tm * 7850));
                double a = adet * (2 * bm * hm + 2 * (bm + hm) * tm); p.Boya.Add(($"{tanim} (iki yüz + kenar)", 0, 0, 0, a, a));
            }
            for (int kk = 0; kk < 2; kk++) { var zk = h.Duzenler[kk]; Lv(kk == 0 ? "LV1a" : "LV1b", kk == 0 ? "Alt kiriş mesnet levhası" : "Üst kiriş mesnet levhası", 2, zk.Bp / 1000, zk.Hp / 1000, zk.T / 1000); }
            if (!m.Orme)
                for (int kk = 0; kk < 2; kk++)
                {
                    var kp0 = m.KP[kk]; var zk0 = h.Duzenler[kk]; string sv = kk == 0 ? "a" : "b", ad0 = kk == 0 ? "alt" : "üst";
                    Lv("LV12" + sv, $"Mesnet yan levhası ({ad0} kiriş; sağ uçta uzun delikli)", 4, h.YanLevhaBoyK(kk) / 1000, kp0.H / 1000, h.YanLevhaT / 1000);
                    p.Baglanti.Add(("B3" + sv, $"Bulon {h.G.MesnetBulon} {h.G.BulonSinifi} + somun + kontra somun + 2 pul ({ad0} kiriş mesnedi; sağ uçta 8 mm pul levhası)", 2 * 2 * h.MesnetBulonN(kk)));
                    if (zk0.Sargi) Lv("LV1" + (kk == 0 ? "c" : "d"), $"Sargı kanadı ({ad0} kiriş mesnedi, kolon ön / arka yüzü)", 4, zk0.SargiB / 1000, zk0.Hp / 1000, zk0.T / 1000);
                    if (kp0.Kapakli)
                    {
                        double lkp = o.L - 2 * KapakBosluk;
                        p.Metraj.Add((kk == 0 ? "AK2" : "ÜK2", $"{(kk == 0 ? "Alt" : "Üst")} kiriş kapak levhası PL{kp0.KapakT:0}×{kp0.KapakB:0} (başlıklar arası, uçlardan {KapakBosluk * 1000:0} mm geride)", 2, lkp, 2 * lkp * kp0.KapakB / 1000 * kp0.KapakT / 1000 * 7850));
                    }
                }
            if (h.KosBerkitme) { double bs0 = (h.Kosebent.B - 15) / 1000; p.Metraj.Add(("LV2b", $"Köşebent uç berkitmesi PL{h.Kosebent.T:0} üçgen {bs0 * 1000:0}×{bs0 * 1000:0}", nk * 4, 0, nk * 4 * bs0 * bs0 / 2 * h.Kosebent.T / 1000 * 7850)); }
            { int na = nk * o.AsikY.Count; double ba = h.AsikTabanB / 1000, la = h.G.KonsolB / 1000; Lv("LV13", "Aşık taban levhası (aşık altına kaynaklı, konsola 2 bulon)", na, ba, la, h.AsikTabanT / 1000); p.Baglanti.Add(("B4", $"Bulon {h.AsikBulon} {h.G.BulonSinifi} + somun + 2 pul (aşık – konsol)", na * 2)); }
            if (h.G.YatayCapraz)
            {
                var cpz = m.Elemanlar.Where(e => e.Tur == Tur.Capraz).ToList(); double dc = m.CaprazCap / 1000, lc = cpz.Count > 0 ? cpz.Max(e => e.L) : 0;
                p.Metraj.Add(("ÇP", $"Yatay çapraz çubuğu Ø{m.CaprazCap:0} (iki ucu M{m.CaprazCap:0} dişli, gergi tandeli ile)", cpz.Count, lc, cpz.Count * lc * Math.PI * dc * dc / 4 * 7850));
                Lv("LV14", "Çapraz bağlantı kulağı (konsol üst başlığına kaynaklı)", cpz.Count * 2, 0.08, 0.06, 0.010);
                p.Baglanti.Add(("B5", $"Pim bulonu M{m.CaprazCap:0} {h.G.BulonSinifi} + çatal uç + gergi tandeli (yatay çapraz)", cpz.Count * 2));
            }
            if (h.G.KonsolMafsal)
            {
                if (m.Orme) Lv("LV2a", "Kiriş – konsol bağlantı levhası", nk, h.KonsolLevhaB / 1000, h.KonsolLevhaH / 1000, 0.015);
                { var (kb0, kt0) = h.Kosebent; double gk = (2 * kb0 - kt0) * kt0 * 7850e-6; p.Metraj.Add(("LV2", $"Konsol bağlantı köşebendi L{kb0:0}x{kt0:0}", nk * 2, h.FinH / 1000, nk * 2 * h.FinH / 1000 * gk)); double ck = (4 * kb0 - 2 * kt0) / 1000; p.Boya.Add(($"Köşebent L{kb0:0}x{kt0:0}", nk * 2 * h.FinH / 1000, ck, 0, nk * 2 * h.FinH / 1000 * ck, nk * 2 * h.FinH / 1000 * ck)); }
                p.Baglanti.Add(("B1", $"Bulon {h.G.KonsolBulon} {h.G.BulonSinifi} + somun + 2 pul (konsol köşebentleri, çift tesirli)", nk * h.FinN));
            }
            else
            {
                if (m.Orme) Lv("LV2", "Kiriş – konsol bağlantı levhası", nk, h.KonsolLevhaB / 1000, h.KonsolLevhaH / 1000, 0.015);
                Lv("LV3", "Konsol alın levhası", nk, h.KonsolLevhaB / 1000, h.KonsolLevhaH / 1000, h.G.KonsolLevhaT / 1000);
                if (m.Orme) p.Baglanti.Add(("B1", $"Bulon {h.G.KonsolBulon} {h.G.BulonSinifi} + somun + 2 pul (konsol bağlantısı)", nk * 4));
            }
            if (!m.Orme)
            {
                for (int kk = 0; kk < 2; kk++) { var kp0 = m.KP[kk]; bool ic = kp0.Kapali || (kk == 0 && !h.G.KonsolMafsal) || kp0.Yatay;
                if (ic) { double bi = (kp0.Kapali ? kp0.B - 2 * kp0.Tw : kp0.B - 2 * kp0.Tf) / 1000, hi = (kp0.Kapali ? kp0.H - 2 * kp0.Tf : kp0.Yatay ? (kp0.H - kp0.Tw) / 2 : kp0.H - 2 * kp0.Tf) / 1000; Lv(kk == 0 ? "LV6" : "LV7", (kp0.Kapali ? "Diyafram levhası" : "Berkitme levhası") + (kk == 0 ? " (alt kiriş, konsol hizası)" : " (üst kiriş, gergi hizası)"), nk * (kp0.Kapali ? 1 : 2), bi, hi, 0.010); } }
            }
            if (h.G.GergiPimli)
            {
                double Alan(List<(double Y, double Z)> pl) { double a = 0; for (int i = 0; i < pl.Count; i++) { var u0 = pl[i]; var v0 = pl[(i + 1) % pl.Count]; a += u0.Y * v0.Z - v0.Y * u0.Z; } return Math.Abs(a) / 2; }
                foreach (bool ust in new[] { false, true })
                {
                    var pu = h.PimUcGeo(ust); double ak = Alan(pu.Kulak), ac = Alan(pu.Catal), tl = h.G.KulakT / 1000, tc = h.G.CatalT / 1000;
                    string uc = ust ? "üst" : "alt";
                    p.Metraj.Add((ust ? "LV4b" : "LV4a", $"Gergi kulağı ({uc} uç) PL{h.G.KulakT:0} damla R{h.KulakR:0}, taban {pu.Taban * 1000:0}", nk, 0, nk * ak * tl * 7850));
                    p.Metraj.Add((ust ? "LV11b" : "LV11a", $"Gergi çatal levhası ({uc} uç) PL{h.G.CatalT:0} R{h.CatalR:0}", nk * 2, 0, nk * 2 * ac * tc * 7850));
                    p.Boya.Add(($"Gergi kulağı + çatal ({uc} uç, iki yüz)", 0, 0, 0, nk * 2 * (ak + 2 * ac), nk * 2 * (ak + 2 * ac)));
                }
                double dk = (m.GergiBoru.D + 10) / 1000;
                p.Metraj.Add(("LV9", $"Gergi borusu başlık kapağı PL{h.KapakT:0} Ø{m.GergiBoru.D + 10:0}", nk * 2, 0, nk * 2 * Math.PI * dk * dk / 4 * h.KapakT / 1000 * 7850));
                p.Baglanti.Add(("P1", $"Dişli pim {h.G.GergiPim} {h.G.BulonSinifi} + 2 kubbe somun DIN 1587 + 2 pul (gergi uçları)", nk * 2));
            }
            else
            if (h.G.Gergi == GergiTuru.Boru)
            {
                double Alan(List<(double Y, double Z)> pl) { double a = 0; for (int i = 0; i < pl.Count; i++) { var u = pl[i]; var v = pl[(i + 1) % pl.Count]; a += u.Y * v.Z - v.Y * u.Z; } return Math.Abs(a) / 2; }
                foreach (bool ust in new[] { false, true })
                {
                    var gu = h.GergiUcGeo(ust); double a = Alan(gu.Levha), t = h.LamaT / 1000;
                    double bx = gu.Levha.Max(q => q.Y) - gu.Levha.Min(q => q.Y), bz = gu.Levha.Max(q => q.Z) - gu.Levha.Min(q => q.Z);
                    string tn = ust ? "Gergi üst bağlantı levhası" : "Gergi alt bağlantı levhası";
                    p.Metraj.Add((ust ? "LV4b" : "LV4a", $"{tn} PL{h.LamaT:0} çokgen ({bx * 1000:0}×{bz * 1000:0} dış ölçü, ayrı detay)", nk, 0, nk * a * t * 7850));
                    p.Boya.Add(($"{tn} (iki yüz)", 0, 0, 0, nk * 2 * a, nk * 2 * a));
                }
                var kbA = h.Tumu.First(e => e.Anahtar == "GergiBagAlt"); double h0 = m.KonsolH(o.SGergi);
                Lv("LV8", "Konsol gövde berkitmesi (gergi altı)", nk * 2, kbA.D["bst"] / 1000, h0 - 2 * h.G.KonsolTf / 1000, kbA.D["tst"] / 1000);
                Lv("LV9", "Gergi borusu uç kapağı", nk * 2, m.GergiBoru.D / 1000, m.GergiBoru.D / 1000, 0.005);
                foreach (bool ust in new[] { false, true })
                {
                    int ei = ust ? h.KenarBerkitmeUst : h.KenarBerkitmeAlt; if (ei < 0) continue;
                    var gu = h.GergiUcGeo(ust); var p1 = gu.Levha[ei]; var p2 = gu.Levha[(ei + 1) % gu.Levha.Count];
                    double lkb = Math.Sqrt(Math.Pow(p2.Y - p1.Y, 2) + Math.Pow(p2.Z - p1.Z, 2));
                    Lv(ust ? "LV10b" : "LV10a", $"Gergi levhası kenar berkitmesi ({(ust ? "üst" : "alt")} uç)", nk, 0.060, lkb, 0.008);
                }
            }
            else
            {
                Lv("LV4", "Gergi kulağı", nk * 4, h.KulakGen / 1000, (h.KulakGen + 40) / 1000, h.G.KulakT / 1000);
                p.Baglanti.Add(("B2", $"Pim bulonu {h.G.GergiPim} {h.G.BulonSinifi} + somun + kontra (gergi uçları)", nk * 2));
            }
            for (int kk = 0; kk < 2; kk++) { var zk = h.Duzenler[kk]; p.Baglanti.Add((kk == 0 ? "ANa" : "ANb", $"Kimyasal ankraj saplaması M{zk.D:0} ({h.G.AnkrajSinifi}) L = {AnkrajVidaDetayi.Boy(zk.D, zk.Hef, zk.T):0} mm, hef {zk.Hef:0} ({(kk == 0 ? "alt" : "üst")} kiriş mesnetleri)", 2 * zk.Adet)); }
        }

        // ------------------------------------------------------------------ tablolar
        private static Cizim Tablolar(MarkizHesap h, MarkizPafta p)
        {
            var c = new Cizim(); var g = h.G; var m = h.M; var o = m.Geo;
            double w = SutunGen + 250, y = 0, sh = 26;
            void Bas(string t) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y); c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, t, 0, 1, true); y -= sh + 6; }
            void Satir(double[] oran, params string[] hucre)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); double x = 0;
                for (int i = 0; i < hucre.Length; i++) { if (i > 0) c.Cizgi(Katmanlar.Tablo, x, y - sh, x, y); c.Yazi(Katmanlar.TabloYazi, x + 6, y - sh / 2, 10, hucre[i], 0, 0, true); x += w * oran[i]; }
                y -= sh;
            }
            var iki = new[] { 0.30, 0.70 };
            Bas("MARKİZ VE CEPHE KİRİŞLERİ BİLGİLERİ");
            Satir(iki, "Açıklık / kolonlar", $"{N(o.L, 3)} m net, {o.KolonSol} – {o.KolonSag} {o.KolonBoyut}");
            Satir(iki, "Kirişler", m.Orme ? $"AK {KotYazi(o.ZAlt)} ve ÜK {KotYazi(o.ZUst)} kotunda, {Mm(o.Wk)}×{Mm(o.Hk)} mm uzay kafes (4 başlık); başlık {m.Baslik[0].Ad} / {m.Baslik[1].Ad}, örgü {m.Orgu[0].Ad} / {m.Orgu[1].Ad}" : $"AK {KotYazi(o.ZAlt)}: {m.KP[0].Gorunen}, ÜK {KotYazi(o.ZUst)}: {m.KP[1].Gorunen}; iki uçta mafsallı mesnet");
            Satir(iki, "Markiz", $"{o.KonsolX.Count} konsol (I{Mm(o.HKok)}…{Mm(o.HUc)}), çıkma {N(o.Lk)} m, {o.AsikY.Count} sıra aşık {m.Asik.Ad}, gergi {(g.Gergi == GergiTuru.Boru ? m.GergiBoru.Ad + " boru" : "Ø" + m.GergiCap.ToString("0") + " çubuk")}");
            Satir(iki, "Kaplama", $"{Kaplamalar.Bul(g.Kaplama).Ad} ({N(Kaplamalar.Bul(g.Kaplama).Yuk)} kN/m²) + ilave {N(g.IlaveSabit)} kN/m²");
            Satir(iki, "Kar", $"TS 498:2021 {g.KarBolgesiNo}. bölge, rakım {g.Rakim:0} m: Sk = {N(m.Sk)} kN/m²{(g.KarBirikmesi ? $"; cephe dibinde birikme μ = {N(m.MuW)} (TS EN 1991-1-3)" : "")}");
            Satir(iki, "Rüzgâr", $"{(g.RuzgarTS498 ? "TS 498" : $"TS EN 1991-1-4, vb,0 = {g.RuzgarHizi:0} m/s, arazi {g.Arazi}")}: markiz qp = {N(m.Qp, 3)}, cephe qp = {N(m.QpCephe, 3)} kN/m²");
            Satir(iki, "Deprem", $"Eşdeğer yatay {N(g.DepremYatay)}·W, düşey ±{N(g.DepremDusey)}·W (TBDY 2018 Bölüm 16)");
            Satir(iki, "Malzeme", $"Çelik {m.Celik.Ad}, kolon betonu {g.Beton}, bulon {g.BulonSinifi}, ankraj saplaması {g.AnkrajSinifi}, elektrot E42");
            Satir(iki, "Mesnetler", $"alt kiriş: {h.Duzenler[0].Tanim}; üst kiriş: {h.Duzenler[1].Tanim}");
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); Satir(iki, "Kimyasal ankraj", $"{hr.Ad}, τRk,cr ≥ {N(hr.Tau, 1)} MPa (çatlamış beton, ETA)"); Satir(iki, "Uygun ürünler", hr.Urunler); }
            y -= 12;
            Bas("NOTLAR");
            foreach (var n in new[]
            {
                "KAPSAM: Cephe sistemi (düşey cephe dikmeleri, cam, kapılar, hava perdesi ve bunların bağlantıları) bu projenin kapsamı DIŞINDADIR; cephe firmasınca hesaplanıp projelendirilecektir.",
                "Cephe dikmeleri kendi ağırlıklarını taşır; örme kirişler yalnız markizin tüm yüklerini ve cephe dikmelerinden gelen yatay rüzgâr (ve deprem) tepkilerini karşılar.",
                $"Cephe dikmeleri örme kirişlere yalnız yatay doğrultuda (cepheye dik) mesnetlenir; düşey yük aktaran bağlantı yapılmaz (oval delik / kayar bağlantı). Kabul edilen dikme mesnetleri: {m.CepheMesnetMetin.Replace(" m:", " m →")} (1 kN/m için tepkiler).",
                "Cam (lamine temperli) ve cam tutucu profiller cam firmasınca seçilecek; cam, aşıklara üretici detayına göre (EPDM takoz, mekanik tutucu) oturtulacaktır.",
                (m.Orme ? "Kirişler kolon yüzlerine mafsallı mesnetlenmiştir: mesnet levhası kolon yan yüzüne kimyasal ankrajla bağlanır." : $"Kirişler kolon yüzlerine mafsallı mesnetlenmiştir: kolon yan yüzüne kimyasal ankrajlı mesnet levhasına kaynaklı iki yan levha, kirişe bulonla bağlanır. SOL uçta yuvarlak delik (sabit), SAĞ uçta x yönünde uzun delik (kayar, ±{1.2e-5 * 40 * m.Geo.L * 1000:0.0} mm ısıl hareket): sağ uç bulonları elle sıkılıp kontra somunla emniyete alınır.") + " Ankraj delikleri kolon donatısı taranarak açılır; donatı kesilmez.",
                m.Orme ? "Örme kiriş, konsol ve levhalar atölyede kaynaklı imal edilir; şantiyede bulonlu bağlantılar ve ankrajlar yapılır." : "Kirişler, konsollar ve levhalar atölyede kaynaklı imal edilir (köşebentler, gergi kulakları / levhaları ve kiriş uç kapakları kirişe atölyede kaynaklanır); şantiyede " + (h.G.KonsolMafsal ? "konsollar köşebentlere bulonlanır" : "konsol alın levhaları kirişe çevre kaynağıyla bağlanır") + (h.G.GergiPimli ? ", gergiler pimle takılır; kirişler mesnet yan levhalarına bulonlanır." : ", gergiler levhalara kaynatılır."),
                h.G.KonsolMafsal ? $"Konsollar kirişe MAFSALLI bağlanır (2 köşebent L{h.Kosebent.B:0}x{h.Kosebent.T:0} + {h.FinN} {h.G.KonsolBulon} {h.G.BulonSinifi}); konsol ile kiriş arasına kaynak yapılmaz. Konsol, gergi kaynatılana kadar geçici olarak desteklenir." : "Konsol alın levhaları kirişe ankastre (çevre kaynağı) bağlanır.",
                "Köşe kaynakları: " + (h.Tumu.FirstOrDefault(e => e.Anahtar == "Kaynak")?.Kesit is string kk && kk.Length > 0 ? kk + "; " : "") + "bağlantı kaynakları ilgili detaylarda verilmiştir; görünen kaynaklar taşlanacaktır.",
                h.G.GergiPimli ? $"Gergi boruları iki uçta pimli (mafsallı) bağlanır: mesnette damla biçimli kulak PL{h.G.KulakT:0}, boru ucunda kapak + 2 çatal levhası PL{h.G.CatalT:0}, pim {h.G.GergiPim} {h.G.BulonSinifi} ve iki ucunda kubbe somun. Kenar berkitmesi yoktur; kenarlar yuvarlatılır, kaynaklar taşlanır." : h.G.Gergi == GergiTuru.Boru ? $"Gergi boruları uçlarından yarılıp bağlantı levhalarına {h.LamaBoy:0} mm bindirmeyle dört dikişle kaynatılır; boru uçları kapatılır." : "Gergi uçları pim bulonuyla çatal kulaklara mafsallı bağlanır; pim somunu kontra somunla ya da kopilya ile emniyete alınır.",
                "Tüm ölçüler imalattan önce yerinde kontrol edilecektir. Kotlar ±0,00 bitmiş zemin kotuna göredir.",
                "Çelik yüzeyler Sa 2½ temizlik sonrası 1 kat antipas + 2 kat son kat boya (dış ortam) ile korunacaktır; kapalı kutu profillerin uçları kapatılacaktır.",
            }) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); c.Yazi(Katmanlar.TabloYazi, 6, y - sh / 2, 9, n, 0, 0, true); y -= sh; }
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
