// CEPHEISKELESI — tip detaylar (programdan, projenin ölçü ve kesitleriyle çizilir; şablondaki hazır tip detayların yerine).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace ST4PlanIdCiz
{
    internal static partial class CepheIskelesiCizim
    {
        private const string LCerceve = "ISKELE DETAY CERCEVE (BEYKENT)", LTarama = "TARAMA (BEYKENT)", LBeton = "KESIT (BEYKENT)", LZemin = "ZEMIN (BEYKENT)";
        /// <summary>Şablondaki (ISKELE_PAFTA.dwg) tip detay bölgesi; bu bölgedeki hazır çizimler alınmaz.</summary>
        private const double SbTdX0 = 25384.0, SbTdY0 = 2733.0, SbTdX1 = 26709.0, SbTdY1 = 4175.0;

        /// <summary>Yerel ölçekli çizim yardımcısı: koordinatlar gerçek cm, kağıda K ile aktarılır.</summary>
        private sealed class Td
        {
            public Ctx C; public double Ox, Oy, K = 1;
            public double X(double x) => Ox + x * K;
            public double Y(double y) => Oy + y * K;
            public void L(double x1, double y1, double x2, double y2, string ly) => Cizgi(C, X(x1), Y(y1), X(x2), Y(y2), ly);
            public void R(double x1, double y1, double x2, double y2, string ly) => Kutu(C, X(x1), Y(y1), X(x2), Y(y2), ly);
            public void O(double x, double y, double r, string ly) => Daire(C, X(x), Y(y), r * K, ly);
            /// <summary>Boru (iki kenar çizgisi); kapak: uçları kapat.</summary>
            public void B(double x1, double y1, double x2, double y2, double cap, string ly, bool kapak = false)
            {
                Boru(C, X(x1), Y(y1), X(x2), Y(y2), cap * K / 2, ly);
                if (!kapak) return;
                double dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 1e-9) return;
                double nx = -dy / l * cap / 2, ny = dx / l * cap / 2;
                L(x1 + nx, y1 + ny, x1 - nx, y1 - ny, ly); L(x2 + nx, y2 + ny, x2 - nx, y2 - ny, ly);
            }
            public void P(string ly, bool kapali, params double[] xy)
            {
                var pl = new Polyline { Layer = ly, Closed = kapali };
                for (int i = 0; i + 1 < xy.Length; i += 2) pl.AddVertexAt(i / 2, new Point2d(X(xy[i]), Y(xy[i + 1])), 0, 0, 0);
                Ekle(C, pl);
            }
            /// <summary>Dikdörtgene 45° tarama (s: kağıtta çizgi aralığı; yon: +1 / veya −1 \).</summary>
            public void Tara(double x1, double y1, double x2, double y2, double s, int yon = 1)
            {
                double ax = Math.Min(X(x1), X(x2)), bx = Math.Max(X(x1), X(x2)), ay = Math.Min(Y(y1), Y(y2)), by = Math.Max(Y(y1), Y(y2));
                double w = bx - ax, h = by - ay;
                for (double t = -h + s / 2; t < w; t += s)
                {
                    double xa = Math.Max(0, t), xb = Math.Min(w, t + h);
                    if (xb - xa < 0.3) continue;
                    double ya = xa - t, yb = xb - t;
                    if (yon < 0) { xa = w - xa; xb = w - xb; }
                    Cizgi(C, ax + xa, ay + ya, ax + xb, ay + yb, LTarama);
                }
            }
            public DBText T(double x, double y, string m, double h = 8, int hiza = 1, double aci = 0) => Yaz(C, X(x), Y(y), m, h, LYazi, hiza, aci);
            /// <summary>Kılavuz çizgili not: yazı (tx,ty)'de başlar (saga) ya da biter, çizgi (px,py)'ye gider.</summary>
            public void Not(string m, double tx, double ty, double px, double py, bool saga = true, double h = 8)
            {
                double x = X(tx), y = Y(ty);
                DBText yz = saga ? Yaz(C, x + 3, y, m, h, LYazi, 3) : Yaz(C, x - 3, y - h * 0.5, m, h, LYazi, 2);
                double sol = saga ? x : x - 3 - m.Length * h * 0.6, sag = saga ? x + 3 + m.Length * h * 0.6 : x;
                try { Extents3d e = yz.GeometricExtents; sol = e.MinPoint.X - 3; sag = e.MaxPoint.X + 3; } catch { }
                double bx = Math.Abs(X(px) - sol) <= Math.Abs(X(px) - sag) ? sol : sag;
                Cizgi(C, bx, y, X(px), Y(py), LOlcu);
                Daire(C, X(px), Y(py), 1.1, LOlcu);
            }
            public void Balon(int n, double bx, double by, double px, double py)
            {
                double x = X(bx), y = Y(by), tx = X(px), ty = Y(py), d = Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y));
                BalonKagit(C, n, x, y);
                if (d > 9.5) { Cizgi(C, x + (tx - x) / d * 8.5, y + (ty - y) / d * 8.5, tx, ty, LOlcu); Daire(C, tx, ty, 1.1, LOlcu); }
            }
            /// <summary>Hizalı ölçü; off: ölçü çizgisinin kağıttaki uzaklığı (yönün soluna +). Yazı: gerçek uzunluk ya da metin.</summary>
            public void Olcu(double x1, double y1, double x2, double y2, double off, string metin = null)
            {
                double dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 1e-6) return;
                double nx = -dy / l, ny = dx / l;
                var d = new AlignedDimension(new Point3d(X(x1), Y(y1), 0), new Point3d(X(x2), Y(y2), 0),
                    new Point3d((X(x1) + X(x2)) / 2 + nx * off, (Y(y1) + Y(y2)) / 2 + ny * off, 0), metin ?? l.ToString("0.#", Tr), C.DimDetay) { Layer = LOlcu };
                Ekle(C, d);
            }
        }

        private static void BalonKagit(Ctx c, int n, double x, double y)
        {
            Daire(c, x, y, 8.5, LKesit);
            Yaz(c, x, y, n.ToString(CultureInfo.InvariantCulture), 9, LYazi);
        }

        /// <summary>"P60.3x3.2" → 6.03 (cm).</summary>
        private static double CapCm(string ad)
        {
            if (string.IsNullOrEmpty(ad) || ad.Length < 2) return 4.83;
            int i = ad.IndexOf('x');
            string s = ad.Substring(1, (i > 1 ? i : ad.Length) - 1);
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double mm) && mm > 10 ? mm / 10.0 : 4.83;
        }

        private static void Hucre(Ctx c, double x0, double y0, double x1, double y1, string baslik)
        {
            Kutu(c, x0, y0, x1, y1, LCerceve);
            DBText t = Yaz(c, (x0 + x1) / 2, y0 + 24, baslik, 13, LKesit);
            double w;
            try { Extents3d e = t.GeometricExtents; w = e.MaxPoint.X - e.MinPoint.X; } catch { w = baslik.Length * 9; }
            Cizgi(c, (x0 + x1) / 2 - w / 2 - 8, y0 + 13, (x0 + x1) / 2 + w / 2 + 8, y0 + 13, LKesit);
        }

        /// <summary>Tip detaylar; (x0, y0) bölgenin sol alt köşesi (1325 × 1442).</summary>
        private static void TipDetayCiz(Ctx c, CepheIskelesiProje pr, double x0, double y0)
        {
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, LCerceve, 40, LineWeight.LineWeight020);
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, LTarama, 8, LineWeight.LineWeight009);
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, LBeton, 151, LineWeight.LineWeight030);
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, LZemin, 43, LineWeight.LineWeight025);
            CiKesitSeti ks = pr.Hesap.Set;
            var g = new TdGirdi
            {
                Ac = pr.Plan.Ayar.AciklikCm, Gen = pr.Plan.Ayar.GenCm, Hl = pr.Ayar.KatYukM * 100.0, Taban = pr.Ayar.AyarMiliCm + 50.0,
                D = Math.Max(20.0, Math.Min(50.0, pr.KesitMesafeCm)), Dd = CapCm(ks.Dikme.Ad), Dy = CapCm(ks.Boyuna.Ad),
                Dk = ProfilEtiketi(ks.Dikme.Ad), Yt = ProfilEtiketi(ks.Boyuna.Ad), En = ProfilEtiketi(ks.UstEnine.Ad), Cp = ProfilEtiketi(ks.Capraz.Ad), Kr = ProfilEtiketi(ks.Korkuluk.Ad),
                Mil = pr.Ayar.AyarMiliCm, Ank = pr.Ayar.AnkrajBoyut, AnkKn = pr.Ayar.AnkrajKapasiteKn, Atlamali = pr.Hesap.AnkrajAtlamali
            };
            TdSistem(c, g, x0, y0, x0 + 700, y0 + 900);
            TdFlans(c, g, x0, y0 + 912, x0 + 345, y0 + 1442);
            TdTaban(c, g, x0 + 355, y0 + 912, x0 + 700, y0 + 1442);
            TdAnkraj(c, g, x0 + 710, y0 + 912, x0 + 1325, y0 + 1442);
            TdPlatform(c, g, x0 + 710, y0 + 470, x0 + 1325, y0 + 900);
            TdKose(c, g, x0 + 710, y0, x0 + 1010, y0 + 458);
            TdMerdiven(c, g, x0 + 1020, y0, x0 + 1325, y0 + 458);
        }

        private sealed class TdGirdi
        {
            public double Ac, Gen, Hl, Taban, D, Dd, Dy, Mil, AnkKn;
            public string Dk, Yt, En, Cp, Kr, Ank;
            public bool Atlamali;
        }

        /// <summary>Zemin çizgisi ve altında eğik tarama (ZEMIN katmanı).</summary>
        private static void TdZemin(Ctx c, double x1, double x2, double y)
        {
            Cizgi(c, x1, y, x2, y, LZemin);
            for (double x = x1 + 10; x <= x2; x += 20) Cizgi(c, x, y, x - 12, y - 12, LTarama);
        }

        private static string S0(double v) => v.ToString("0.#", Tr);

        /// <summary>Dikme tabanı (altlık, plaka, ayar mili) — görünüşlerde.</summary>
        private static void TdAyak(Td t, double x, double taban, double dd)
        {
            t.R(x - 14, 0, x + 14, 4, LDetay);
            t.R(x - 7.5, 4, x + 7.5, 5, LFlans);
            double ms = Math.Max(12, taban - 50);
            t.L(x - 1.9, 5, x - 1.9, 5 + ms, LFlans); t.L(x + 1.9, 5, x + 1.9, 5 + ms, LFlans);
            t.R(x - 4.5, 5 + ms - 3, x + 4.5, 5 + ms, LFlans);
        }

        // ---------- 1. tipik iskele sistemi (ön + yan görünüş) ----------
        private static void TdSistem(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "TİPİK İSKELE SİSTEMİ");
            const double K = 0.75;
            double ac = g.Ac, gen = g.Gen, hl = g.Hl, d = g.D, dd = g.Dd, dy = g.Dy;
            double[] z = { g.Taban, g.Taban + hl, g.Taban + 2 * hl, g.Taban + 3 * hl };
            int nz = z.Length;
            double ust = z[nz - 1] + 112, ms = 5 + Math.Max(12, g.Taban - 50);
            double zf1 = z[0] + 130, zf2 = zf1 + 290;                       // kat seviyeleri (örnek)
            double zf3 = zf2 + 290;
            double[] kat = new[] { zf1, zf2, zf3 }.Where(q => q < ust - 20).ToArray();
            double[] za = kat.Select(q => q - 10).ToArray();
            double onGen = 2 * ac * K, yanGen = (25 + d + gen) * K;
            double bos = Math.Max(60, (x1 - x0 - onGen - yanGen - 95 - 45) );
            var f = new Td { C = c, Ox = x0 + 95, Oy = y0 + 160, K = K };
            var s = new Td { C = c, Ox = f.Ox + onGen + Math.Min(bos, 120) + 25 * K, Oy = f.Oy, K = K };

            // --- ön görünüş ---
            TdZemin(c, f.X(-30), f.X(2 * ac + 30), f.Y(0));
            for (int i = 0; i <= 2; i++)
            {
                double x = i * ac;
                TdAyak(f, x, g.Taban, dd);
                f.B(x, ms, x, ust, dd, LDetay, true);
            }
            for (int k = 0; k < nz; k++)
            {
                f.B(dd / 2, z[k], 2 * ac - dd / 2, z[k], dy, LYatay);
                f.B(dd / 2, z[k] + 50, 2 * ac - dd / 2, z[k] + 50, dy, LYatay);
                f.B(dd / 2, z[k] + 100, 2 * ac - dd / 2, z[k] + 100, dy, LYatay);
                f.R(dd / 2, z[k] + 2.6, 2 * ac - dd / 2, z[k] + 8.6, LDetay);
                f.R(dd / 2, z[k] + 8.6, 2 * ac - dd / 2, z[k] + 23.6, LGizli);
            }
            f.B(4, z[0] + 3, ac - 4, z[1] - 3, dy, LCapraz);
            f.B(ac - 4, z[1] + 3, 4, z[2] - 3, dy, LCapraz);
            f.B(4, z[2] + 3, ac - 4, z[3] - 3, dy, LCapraz);
            foreach (double a in za)
                for (int i = 0; i <= 2; i++)
                    if (!g.Atlamali || i != 1) AnkrajIsareti(c, f.X(i * ac) - 8, f.Y(a));
            f.Olcu(0, 0, ac, 0, -34, S0(ac)); f.Olcu(ac, 0, 2 * ac, 0, -34, S0(ac));
            f.Olcu(0, 0, 0, z[0], 40, S0(z[0])); f.Olcu(0, z[0], 0, z[1], 40, S0(hl)); f.Olcu(0, z[1], 0, z[2], 40, S0(hl)); f.Olcu(0, z[2], 0, z[3], 40, S0(hl)); f.Olcu(0, z[3], 0, z[3] + 100, 40, "100");
            Yaz(c, f.X(ac), f.Y(ust) + 22, "ÖN GÖRÜNÜŞ", 9, LYazi);

            // --- yan görünüş (bina ile) ---
            double xi = d, xd = d + gen;
            TdZemin(c, s.X(-25) - 30, s.X(xd) + 30, s.Y(0));
            s.R(-25, 0, 0, ust, LBeton); s.Tara(-25, 0, 0, ust, 7, -1);
            foreach (double zf in kat)
            {
                s.P(LBeton, false, -25, zf, -85, zf, -85, zf - 15, -25, zf - 15);
                s.Tara(-85, zf - 15, -25, zf, 6);
                Cizgi(c, s.X(-85) - 4, s.Y(zf), s.X(-85) - 34, s.Y(zf), LOlcu);
                Yaz(c, s.X(-85) - 4, s.Y(zf) + 3, "KAT", 7, LYazi, 2);
            }
            foreach (double x in new[] { xi, xd }) { TdAyak(s, x, g.Taban, dd); s.B(x, ms, x, ust, dd, LDetay, true); }
            for (int k = 0; k < nz; k++)
            {
                s.B(xi + dd / 2, z[k], xd - dd / 2, z[k], dy, LYatay);
                s.R(xi + dd / 2, z[k] + 2.6, xd - dd / 2, z[k] + 8.6, LDetay);
                s.R(xd - dd / 2 - 3, z[k] + 8.6, xd - dd / 2, z[k] + 23.6, LDetay);
                foreach (double q in new[] { 0.0, 50, 100 }) { s.R(xd - 6.2, z[k] + q - 0.5, xd + 6.2, z[k] + q + 0.5, LFlans); s.O(xd, z[k] + q, dy / 2, LYatay); }
                s.R(xi - 6.2, z[k] - 0.5, xi + 6.2, z[k] + 0.5, LFlans); s.O(xi, z[k], dy / 2, LYatay);
            }
            foreach (double a in za)
            {
                s.B(0, a, xd + dd / 2 + 6, a, 4.83, LAnkraj, true);
                s.R(-1.5, a - 6, 0, a + 6, LBolt);
            }
            s.Olcu(0, 0, xi, 0, -34, S0(d)); s.Olcu(xi, 0, xd, 0, -34, S0(gen));
            s.Olcu(xd + 14, zf1, xd + 14, za[0], 26, "10");
            Yaz(c, s.X((xi + xd) / 2 - 12), s.Y(ust) + 22, "YAN GÖRÜNÜŞ", 9, LYazi);

            // --- balonlar ---
            f.Balon(1, ac + 38, z[0] + 150, ac + dd / 2, z[0] + 138);
            f.Balon(2, ac + 130, z[1] - 38, ac + 130, z[1] - dy / 2);
            s.Balon(3, (xi + xd) / 2, z[1] - 40, (xi + xd) / 2, z[1] - dy / 2);
            f.Balon(4, ac * 0.5 + 50, (z[0] + z[1]) / 2 + 24, ac * 0.5 + 3, (z[0] + z[1]) / 2 + 3);
            f.Balon(5, ac + 60, z[1] + 76, ac + 60, z[1] + 7);
            f.Balon(6, ac + 115, z[1] + 76, ac + 115, z[1] + 19);
            f.Balon(7, ac + 175, z[2] + 76, ac + 175, z[2] + 50 + dy / 2);
            f.Balon(8, ac + 45, 44, ac + 2, 22);
            s.Balon(9, -58, za[0] - 42, -3, za[0] - 1);
            f.Balon(10, 2 * ac + 44, 30, 2 * ac + 12, 3);

            // --- lejant ---
            string[] lej =
            {
                "DİKME (" + g.Dk + ")", "BOYUNA YATAY (" + g.Yt + ")", "ENİNE YATAY (" + g.En + ")", "ÇAPRAZ (" + g.Cp + ")", "METAL PLATFORM",
                "TEKMELİK (h = 15 cm)", "KORKULUK: ÜST 100, ARA 50 cm (" + g.Kr + ")", "AYAR MİLİ + TABAN PLAKASI", "ANKRAJ (" + g.Ank + "), KAT SEVİYESİNİN 10 cm ALTI", "AHŞAP ALTLIK"
            };
            for (int i = 0; i < lej.Length; i++)
            {
                double lx = x0 + (i < 5 ? 40 : 330), ly = y0 + 112 - (i % 5) * 17;
                BalonKagit(c, i + 1, lx, ly);
                Yaz(c, lx + 14, ly, lej[i], 8, LYazi, 3);
            }
        }

        /// <summary>Kama başlıklı yatay ucu (görünüş): başlık dikmeye dayanır, kama flanştan geçer. yon: +1 sağdaki, −1 soldaki eleman.</summary>
        private static void TdYatayUcu(Td t, double y, double dd, double dy, double boy, int yon)
        {
            double a = yon * (dd / 2 + 0.1), b = yon * (dd / 2 + 6.2), e = yon * boy;
            t.P(LDetay, true, a, y - 4.2, a, y + 4.2, b, y + dy / 2, b, y - dy / 2);
            t.L(b, y + dy / 2, e, y + dy / 2, LYatay); t.L(b, y - dy / 2, e, y - dy / 2, LYatay);
            double kx = yon * (dd / 2 + 2.6);
            t.P(LBolt, true, kx - 0.7, y + 7.2, kx + 0.7, y + 7.2, kx + 0.35, y - 6.2, kx - 0.35, y - 6.2);
        }

        // ---------- 2. flanş düğüm detayı ----------
        private static void TdFlans(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "FLANŞ DÜĞÜM DETAYI");
            double dd = g.Dd, dy = g.Dy;
            var t = new Td { C = c, Ox = (x0 + x1) / 2, Oy = y0 + 350, K = 4.4 };
            // görünüş
            t.B(0, -24, 0, 30, dd, LDetay);
            t.R(-6.2, -0.5, 6.2, 0.5, LFlans);
            TdYatayUcu(t, 0, dd, dy, 33, -1); TdYatayUcu(t, 0, dd, dy, 33, 1);
            t.L(5.2, 0.5, 8.4, 3.4, LCapraz); t.O(5.2, 0.5, 0.7, LCapraz);
            t.B(8.4, 3.4, 22, 20, dy, LCapraz, true);
            t.Not("DİKME " + g.Dk, -6, 31.5, -dd / 2, 26, false);
            t.Not("ÇAPRAZ " + g.Cp, 7, 31.5, 17, 16.5);
            t.Not("ÇELİK KAMA", -36, 15, -(dd / 2 + 2.6), 6.5);
            t.Not("YATAY " + g.Yt, -36, -11, -22, -dy / 2);
            t.Not("KAMA BAŞLIĞI", 9, -11, dd / 2 + 3.5, -3.4);
            Yaz(c, x0 + 14, t.Y(31.5) + 20, "GÖRÜNÜŞ", 8, LKesit, 3);
            // plan
            var p = new Td { C = c, Ox = t.Ox, Oy = y0 + 128, K = 4.4 };
            p.O(0, 0, 6.2, LFlans); p.O(0, 0, dd / 2, LDetay); p.O(0, 0, dd / 2 - 0.32, LGizli);
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4, r = i % 2 == 0 ? 0.75 : 1.15;
                p.O(4.75 * Math.Cos(a), 4.75 * Math.Sin(a), r, LFlans);
            }
            foreach (int yon in new[] { -1, 1 })
            {
                double a = yon * (dd / 2 + 0.1), b = yon * (dd / 2 + 6.2), e = yon * 33;
                p.P(LDetay, true, a, -2.6, a, 2.6, b, dy / 2, b, -dy / 2);
                p.L(b, dy / 2, e, dy / 2, LYatay); p.L(b, -dy / 2, e, -dy / 2, LYatay);
                p.R(yon * (dd / 2 + 2.6) - 0.6, -1.6, yon * (dd / 2 + 2.6) + 0.6, 1.6, LBolt);
            }
            p.P(LDetay, true, -2.6, dd / 2 + 0.1, 2.6, dd / 2 + 0.1, dy / 2, dd / 2 + 6.2, -dy / 2, dd / 2 + 6.2);
            p.L(-dy / 2, dd / 2 + 6.2, -dy / 2, 14.5, LYatay); p.L(dy / 2, dd / 2 + 6.2, dy / 2, 14.5, LYatay);
            p.Not("FLANŞ (8 DELİKLİ ROZET)", -36, 13, -4.6, 4.3);
            Yaz(c, x0 + 14, p.Y(14.5) + 10, "PLAN", 8, LKesit, 3);
            Yaz(c, (x0 + x1) / 2, y0 + 56, "Küçük delik: yatay eleman (90°)  •  büyük delik: çapraz", 7, LYazi);
            Yaz(c, (x0 + x1) / 2, y0 + 44, "Kamalar çekiçle sıkılır; gevşek kama bırakılmaz.", 7, LYazi);
        }

        // ---------- 3. taban detayı ----------
        private static void TdTaban(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "DİKME TABAN DETAYI");
            double dd = g.Dd, dy = g.Dy, mil = Math.Max(15, Math.Min(45, g.Mil));
            var t = new Td { C = c, Ox = x0 + 118, Oy = y0 + 92, K = 4.0 };
            TdZemin(c, x0 + 14, x1 - 14, t.Y(0));
            t.R(-20, 0, 20, 5, LDetay); t.Tara(-20, 0, 20, 5, 6);
            t.R(-7.5, 5, 7.5, 5.8, LFlans);
            double ys = 5.8 + mil;
            t.L(-1.9, 5.8, -1.9, ys, LFlans); t.L(1.9, 5.8, 1.9, ys, LFlans);
            for (double y = 6.6; y < ys - 3.4; y += 1.5) t.L(-1.9, y, 1.9, y + 0.7, LFlans);
            t.L(-1.9, ys, -1.9, ys + 12, LGizli); t.L(1.9, ys, 1.9, ys + 12, LGizli);
            t.P(LFlans, true, -4.2, ys - 3, 4.2, ys - 3, 4.2, ys, -4.2, ys);
            t.P(LFlans, false, -4.2, ys - 1.5, -9, ys - 0.6, -9, ys - 2.4, -4.2, ys - 2.4);
            t.P(LFlans, false, 4.2, ys - 1.5, 9, ys - 0.6, 9, ys - 2.4, 4.2, ys - 2.4);
            t.B(0, ys, 0, ys + 60, dd, LDetay);
            t.L(-dd / 2, ys, dd / 2, ys, LDetay);
            double yf = ys + 20;
            t.R(-6.2, yf - 0.5, 6.2, yf + 0.5, LFlans);
            TdYatayUcu(t, yf, dd, dy, 24, -1); TdYatayUcu(t, yf, dd, dy, 34, 1);
            t.Olcu(-9.5, 5.8, -9.5, ys, 30, "≤ " + S0(mil));
            t.Not("DİKME " + g.Dk, 11, ys + 50, dd / 2, ys + 47);
            t.Not("İLK FLANŞ + ALT YATAY", 11, ys + 34, 5.5, yf + 0.6);
            t.Not("AYAR SOMUNU (KELEBEK)", 13, ys - 9, 4.2, ys - 2.2);
            t.Not("AYAR MİLİ Ø38", 13, 5.8 + mil * 0.45, 1.9, 5.8 + mil * 0.45);
            t.Not("TABAN PLAKASI 150×150×8", 13, 11, 6.5, 5.8);
            t.T(22, 2.5, "AHŞAP ALTLIK t ≥ 5 cm", 8, 3);
            Yaz(c, (x0 + x1) / 2, y0 + 62, "SIKIŞTIRILMIŞ ZEMİN YA DA BETON", 7, LYazi);
            Yaz(c, (x0 + x1) / 2, y0 + 48, "Dikme tuğla, briket gibi parçalara oturtulmaz.", 7, LYazi);
        }

        // ---------- 4. ankraj detayı (kesit) ----------
        private static void TdAnkraj(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "ANKRAJ DETAYI");
            double d = g.D, gen = g.Gen, dd = g.Dd;
            double K = Math.Min(2.6, (x1 - x0 - 255 - 40) / (d + gen + 12));
            var t = new Td { C = c, Ox = x0 + 255, Oy = y0 + 318, K = K };
            double alt = -72, ust = 46, xi = d, xd = d + gen, ya = -10;
            // bina: dolgu duvar (üst, alt), kiriş, döşeme
            t.P(LBeton, false, -25, ust, -25, 0, -78, 0);
            t.P(LBeton, false, -78, -15, -25, -15, -25, -50, 0, -50);
            t.L(0, alt, 0, ust, LBeton); t.L(-25, -50, -25, alt, LBeton); t.L(-25, 0, 0, 0, LBeton);
            t.Tara(-25, 0, 0, ust, 5, -1); t.Tara(-25, alt, 0, -50, 5, -1);
            t.Tara(-25, -50, 0, 0, 7); t.Tara(-78, -15, -25, 0, 7);
            // kat seviyesi
            Cizgi(c, t.X(-78), t.Y(0), t.X(-25), t.Y(0), LBeton);
            Yaz(c, t.X(-76), t.Y(0) + 9, "KAT SEVİYESİ", 8, LYazi, 3);
            // dübel + halkalı cıvata
            t.R(-12, ya - 0.8, 1.2, ya + 0.8, LBolt); t.R(-12, ya - 1.5, -6, ya + 1.5, LBolt);
            t.R(0, ya - 2.2, 1.2, ya + 2.2, LBolt);
            t.O(4.0, ya, 2.8, LBolt); t.O(4.0, ya, 1.6, LBolt);
            // ankraj borusu (kancalı) ve kelepçeler
            t.P(LAnkraj, false, 9.5, ya - 0.8, 4.6, ya - 0.8, 3.6, ya + 0.4, 4.4, ya + 1.2, 5.2, ya + 0.8, 9.5, ya + 0.8);
            t.B(9.5, ya, xd + dd / 2 + 9, ya, 4.83, LAnkraj, true);
            foreach (double x in new[] { xi, xd })
            {
                t.B(x, alt, x, ust, dd, LDetay);
                t.R(x - dd / 2 - 1.6, ya - 4.4, x + dd / 2 + 1.6, ya + 4.4, LBolt);
                t.L(x - dd / 2 - 1.6, ya - 4.4, x + dd / 2 + 1.6, ya + 4.4, LBolt); t.L(x - dd / 2 - 1.6, ya + 4.4, x + dd / 2 + 1.6, ya - 4.4, LBolt);
            }
            // ölçüler
            t.Olcu(d * 0.5, 0, d * 0.5, ya, 0.1, "10");
            Cizgi(c, t.X(0), t.Y(0), t.X(d * 0.5) + 6, t.Y(0), LOlcu);
            t.Olcu(0, alt, xi, alt, -24, S0(d)); t.Olcu(xi, alt, xd, alt, -24, S0(gen));
            // notlar
            t.Not("HALKALI CIVATA + ÇELİK DÜBEL " + g.Ank, 6, ust + 26, 4.0, ya + 2.8);
            t.Not("ANKRAJ BORUSU D48.3/3.2 (KANCALI)", xi + 9, ust + 12, xi + gen * 0.45, ya + 2.4);
            t.Not("DOLGU DUVAR (ANKRAJ YAPILMAZ)", -78, ust + 26, -13, 30);
            t.Not("B.A. KİRİŞ", -76, -40, -13, -32);
            t.Not("KELEPÇE (HER İKİ DİKMEDE)", xi + 9, -30, xi + dd / 2 + 1.6, ya - 4.4);
            t.T(xi + dd / 2 + 2, -62, "İÇ DİKME", 8, 3);
            Yaz(c, t.X(xd - dd / 2) - 5, t.Y(-62) - 4, "DIŞ DİKME", 8, LYazi, 2);
            double ny = y0 + 86;
            string[] notlar =
            {
                "Ankraj ekseni kat seviyesinin 10 cm altındadır; dübel betonarme kiriş ya da döşeme alnına açılır.",
                string.Format(Tr, "Dübelin emniyetli çekme kapasitesi en az {0:0.0} kN olacak; şüphede çekme deneyi yapılır.", g.AnkKn),
                "Ankraj borusu iç ve dış dikmeye kelepçeyle bağlanır; ankrajlar söküm sırası gelmeden çıkarılmaz."
            };
            for (int i = 0; i < notlar.Length; i++) Yaz(c, x0 + 16, ny - i * 13, notlar[i], 7, LYazi, 3);
        }

        // ---------- 5. platform kesiti ----------
        private static void TdPlatform(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "PLATFORM VE KORKULUK KESİTİ");
            double d = g.D, gen = g.Gen, dd = g.Dd, dy = g.Dy;
            double K = Math.Min(2.3, 270.0 / (d + gen));
            var t = new Td { C = c, Ox = x0 + 118, Oy = y0 + 137, K = K };
            double alt = -20, ust = 116, xi = d, xd = d + gen, yp = 8.6;
            t.R(-22, alt, 0, ust, LBeton); t.Tara(-22, alt, 0, ust, 6, -1);
            Yaz(c, t.X(-22) - 12, t.Y(48), "BİNA CEPHESİ", 8, LYazi, 1, Math.PI / 2);
            foreach (double x in new[] { xi, xd })
            {
                t.B(x, alt, x, ust, dd, LDetay);
                foreach (double y in new[] { 0.0, 50, 100 }) t.R(x - 6.2, y - 0.5, x + 6.2, y + 0.5, LFlans);   // flanşlar 50 cm'de bir
            }
            // flanşa kamayla bağlı, kesite dik eleman (boyuna yatay / korkuluk): başlık + boru kesiti + kama
            void Dugum(double x, double y, string ly)
            {
                t.R(x - 2.7, y - 4.2, x + 2.7, y + 4.2, ly == LGizli ? LGizli : LDetay);
                t.O(x, y, dy / 2, ly);
                t.R(x - 0.4, y + 4.2, x + 0.4, y + 7.4, ly == LGizli ? LGizli : LBolt);
            }
            Dugum(xi, 0, LYatay); Dugum(xd, 0, LYatay);
            Dugum(xd, 50, LYatay); Dugum(xd, 100, LYatay);
            Dugum(xi, 50, LGizli); Dugum(xi, 100, LGizli);
            // enine yatay (kesit düzleminde): kama başlıkları + boru
            double ea = xi + dd / 2 + 0.1, eb = xi + dd / 2 + 6.2, ec = xd - dd / 2 - 6.2, ed = xd - dd / 2 - 0.1;
            t.P(LDetay, true, ea, -4.2, ea, 4.2, eb, dy / 2, eb, -dy / 2);
            t.P(LDetay, true, ed, -4.2, ed, 4.2, ec, dy / 2, ec, -dy / 2);
            t.L(eb, dy / 2, ec, dy / 2, LYatay); t.L(eb, -dy / 2, ec, -dy / 2, LYatay);
            foreach (double kx in new[] { xi + dd / 2 + 2.6, xd - dd / 2 - 2.6 })
                t.P(LBolt, true, kx - 0.7, 7.2, kx + 0.7, 7.2, kx + 0.35, -6.2, kx - 0.35, -6.2);
            // platformlar (C kesitli iki metal kalas) ve tekmelik
            double pa = eb + 0.4, pb = ec - 3.4, po = (pa + pb) / 2;
            foreach (double[] q in new[] { new[] { pa, po - 0.4 }, new[] { po + 0.4, pb } })
            {
                t.P(LDetay, true, q[0], dy / 2 + 0.2, q[1], dy / 2 + 0.2, q[1], yp, q[0], yp);
                t.P(LDetay, false, q[0] + 0.5, dy / 2 + 0.2, q[0] + 0.5, yp - 0.5, q[1] - 0.5, yp - 0.5, q[1] - 0.5, dy / 2 + 0.2);
            }
            t.R(pb + 0.4, yp, pb + 2.9, yp + 15, LDetay); t.Tara(pb + 0.4, yp, pb + 2.9, yp + 15, 4);
            // ölçüler (flanş eksenleri arası)
            t.Olcu(0, alt, xi, alt, -24, S0(d)); t.Olcu(xi, alt, xd, alt, -24, S0(gen));
            double xo = xd + 6.2 + 3;
            t.Olcu(xo, 0, xo, 50, -22, "50"); t.Olcu(xo, 50, xo, 100, -22, "50");
            t.Olcu(xo, 0, xo, 100, -50, "100");
            // notlar
            double xn = xo + 62 / K;
            t.Not("ÜST KORKULUK " + g.Kr, xn, 108, xd + dy / 2, 100.8);
            t.Not("ARA KORKULUK " + g.Kr, xn, 58, xd + dy / 2, 50.8);
            t.Not("FLANŞ + KAMA", xn, 78, xd + 6.2, 100);
            t.Not("TEKMELİK h = 15 cm", xn, 30, pb + 2.9, yp + 11);
            t.Not("BOYUNA YATAY " + g.Yt, xn, -9, xd + dy / 2, -0.8);
            t.T((xi + xd) / 2, yp + 9, "METAL PLATFORM (KANCALI)", 8);
            t.T((xi + xd) / 2, -11, "ENİNE YATAY " + g.En, 8);
            t.T((xi + xd) / 2, 80, "Korkuluk da kamalı yatay elemandır;", 7);
            t.T((xi + xd) / 2, 74, "dikmenin 50 ve 100 cm'deki flanşına takılır.", 7);
            t.T((xi + xd) / 2, 62, "Cepheye boşluk 30 cm'den büyükse", 7);
            t.T((xi + xd) / 2, 56, "iç korkuluk (kesikli) da takılır.", 7);
            Yaz(c, x0 + 16, y0 + 47, "Platformlar aralıksız döşenir ve kancaları kilitlenir; tekmelik ve korkuluk takılmadan platformda çalışılmaz.", 7, LYazi, 3);
        }

        // ---------- 6. köşe hücresi planı ----------
        private static void TdKose(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "KÖŞE HÜCRESİ PLANI");
            double d = g.D, gen = g.Gen, dd = g.Dd, e = d + gen, b = 52;
            double K = Math.Min(1.5, 165.0 / e);
            var t = new Td { C = c, Ox = x0 + 98, Oy = y0 + 215, K = K };
            // bina köşesi
            t.P(LBeton, false, 0, -b, 0, 0, -b, 0);
            t.Tara(-b, -b, 0, 0, 9, -1);
            // iskele bantları
            t.L(-b, d, e, d, LYatay); t.L(-b, e, e, e, LYatay);
            t.L(d, -b, d, e, LYatay); t.L(e, -b, e, e, LYatay);
            double xa = -b + 10;
            t.L(xa, d, xa, e, LYatay); t.L(d, xa, e, xa, LYatay);
            t.L(d, d, e, e, LGizli); t.L(d, e, e, d, LGizli);
            foreach (double[] q in new[] { new[] { d, d }, new[] { e, d }, new[] { d, e }, new[] { e, e }, new[] { xa, d }, new[] { xa, e }, new[] { d, xa }, new[] { e, xa } })
            { t.O(q[0], q[1], dd / 2 + 0.8, LFlans); t.O(q[0], q[1], dd / 2 - 0.6, LFlans); }
            // en yakın ankrajlar
            t.L(xa, d, xa, 0, LAnkraj); AnkrajIsareti(c, t.X(xa), t.Y(d * 0.5));
            t.L(d, xa, 0, xa, LAnkraj); AnkrajIsareti(c, t.X(d * 0.5), t.Y(xa));
            // ölçüler
            t.Olcu(d, e, e, e, 22, S0(gen)); t.Olcu(e, d, e, e, -22, S0(gen));
            t.Olcu(-b * 0.45, 0, -b * 0.45, d, 0.1, S0(d));
            t.T((d + e) / 2, (d + e) / 2 + 6, "KÖŞE", 8); t.T((d + e) / 2, (d + e) / 2 - 6, "HÜCRESİ", 8);
            Yaz(c, t.X(-b / 2), t.Y(-b / 2), "BİNA", 10, LYazi);
            string[] notlar = { "Köşede dört dikmeli kare hücre kurulur;", "iki cephenin platformu hücrede birleşir.", "Köşeye en yakın dikmeler ankrajlıdır." };
            for (int i = 0; i < notlar.Length; i++) Yaz(c, (x0 + x1) / 2, y0 + 86 - i * 14, notlar[i], 7.5, LYazi);
        }

        // ---------- 7. çıkış: kapaklı platform + merdiven ----------
        private static void TdMerdiven(Ctx c, TdGirdi g, double x0, double y0, double x1, double y1)
        {
            Hucre(c, x0, y0, x1, y1, "ÇIKIŞ MERDİVENİ");
            double ac = g.Ac, hl = g.Hl, dd = g.Dd, dy = g.Dy;
            double K = Math.Min(0.9, Math.Min(225.0 / ac, 300.0 / (hl + 125)));
            var t = new Td { C = c, Ox = (x0 + x1) / 2 - ac * K / 2 + 8, Oy = y0 + 112, K = K };
            double ust = hl + 108;
            foreach (double x in new[] { 0.0, ac }) t.B(x, -18, x, ust, dd, LDetay);
            foreach (double z in new[] { 0.0, hl })
            {
                t.B(dd / 2, z, ac - dd / 2, z, dy, LYatay);
                t.B(dd / 2, z + 50, ac - dd / 2, z + 50, dy, LYatay);
                t.B(dd / 2, z + 100, ac - dd / 2, z + 100, dy, LYatay);
            }
            t.R(dd / 2, 2.6, ac - dd / 2, 8.6, LDetay);
            double ka = ac - 80, kb = ac - 18;
            t.R(dd / 2, hl + 2.6, ka, hl + 8.6, LDetay); t.R(kb, hl + 2.6, ac - dd / 2, hl + 8.6, LDetay);
            t.L(ka, hl + 8.6, ka + 20, hl + 8.6 + 58, LDetay); t.L(ka + 3, hl + 8.6, ka + 23, hl + 8.6 + 58, LDetay);
            // merdiven
            double mx1 = ac - 185, my1 = 8.6, mx2 = ac - 60, my2 = hl + 20;
            t.B(mx1, my1, mx2, my2, 6, LCapraz, true);
            double ml = Math.Sqrt((mx2 - mx1) * (mx2 - mx1) + (my2 - my1) * (my2 - my1)), ux = (mx2 - mx1) / ml, uy = (my2 - my1) / ml;
            for (double q = 20; q < ml - 8; q += 28) t.L(mx1 + ux * q + uy * 3, my1 + uy * q - ux * 3, mx1 + ux * q - uy * 3, my1 + uy * q + ux * 3, LCapraz);
            t.Olcu(0, 0, 0, hl, 26, S0(hl));
            t.Not("KAPAKLI PLATFORM", 12, hl + 34, ka - 30, hl + 8.6);
            t.Not("MERDİVEN", 12, hl * 0.72, mx1 + ux * ml * 0.55 - 3, my1 + uy * ml * 0.55);
            string[] notlar = { "Çıkış, kapaklı platform ve iç merdivenle yapılır;", "merdivenler katlarda şaşırtmalı yerleştirilir,", "kapak geçişten sonra kapatılır." };
            for (int i = 0; i < notlar.Length; i++) Yaz(c, (x0 + x1) / 2, y0 + 78 - i * 13, notlar[i], 7, LYazi);
        }
    }
}
