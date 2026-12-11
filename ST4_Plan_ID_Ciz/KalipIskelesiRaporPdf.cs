#if AUTOCAD2027
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using GesRaporu;
using PdfSharp.Drawing;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KALIPISKELESI hesap raporu (PDF): esas alınan belgeler, malzeme, yükler, yöntem ve kat kat
    /// döşeme / kiriş / kolon-perde kalıbı tabloları. Sonuçlar "SAĞLANIYOR / SAĞLANMIYOR" olarak yazılır.
    /// </summary>
    internal static class KalipIskelesiRaporPdf
    {
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        private static string N(double x, int d = 2) => double.IsNaN(x) ? "—" : double.IsInfinity(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Cm(double m) => double.IsInfinity(m) || double.IsNaN(m) ? "—" : (m * 100.0).ToString("0", Tr);

        private static void LogoHazirla()
        {
            try
            {
                string yol = Path.Combine(Path.GetTempPath(), "ST4_Plan_ID_Ciz", "beykent.png");
                if (!File.Exists(yol))
                {
                    using (Stream s = typeof(KalipIskelesiRaporPdf).Assembly.GetManifestResourceStream("ST4PlanIdCiz.beykent.png"))
                    {
                        if (s == null) return;
                        Directory.CreateDirectory(Path.GetDirectoryName(yol));
                        using (FileStream f = File.Create(yol)) s.CopyTo(f);
                    }
                }
                Logo.Yol = yol;
            }
            catch { }
        }

        private static string Dikme(KalipIskelesiAyar a, bool kule, int bag)
        {
            string s = a.AhsapDikme ? "10x10 ahşap" : kule ? "Kule tipi" : "Teleskopik";
            return bag > 0 ? s + " + " + bag.ToString(Tr) + " bağ" : s;
        }

        private static string[] AciklikSatiri(string ad, string kesit, double w, KiAciklik k) => new[]
        {
            ad, kesit, N(w), Cm(k.Egilme), Cm(k.Sehim), Cm(k.Kesme), Cm(k.Mesnet), Cm(k.Sinir), Cm(k.Secilen), k.Belirleyen
        };

        // ---------------- Şekiller ----------------
        private static readonly XColor Ahsap = XColor.FromArgb(214, 168, 108);
        private static readonly XColor AhsapKoyu = XColor.FromArgb(150, 105, 50);
        private static readonly XColor Beton = XColor.FromArgb(206, 208, 212);
        private static readonly XColor Celik = XColor.FromArgb(38, 99, 184);
        private static readonly XColor DikmeKirmizi = XColor.FromArgb(205, 45, 45);
        private static XPen Kalem(XColor c, double w) => new XPen(c, w);

        private static int _sekilNo;
        private static void Sekil(PdfYazici w, double h, string altyazi, Action<XGraphics, XRect> ciz)
        {
            w.Yer(h + 22);
            w.Cizim(h, (g, r) =>
            {
                g.DrawRectangle(new XPen(Renk.Ince, 0.6), Renk.F(XColor.FromArgb(252, 252, 253)), r);
                try { ciz(g, new XRect(r.X + 8, r.Y + 8, r.Width - 16, r.Height - 16)); } catch { }
            });
            _sekilNo++;
            w.Bosluk(3);
            w.Metin("Şekil " + _sekilNo.ToString(Tr) + " – " + altyazi, PdfYazici.P(8.5, false, true), Renk.Gri, PdfYazici.Sol, w.Y, w.Genislik, XStringFormats.TopCenter);
            w.Bosluk(16);
        }

        private static void Yaz(XGraphics g, string s, double x, double y, double pt, XColor c, XStringFormat f = null, bool kalin = false)
            => g.DrawString(s, PdfYazici.P(pt, kalin), Renk.F(c), new XPoint(x, y), f ?? XStringFormats.BaseLineLeft);

        private static void OlcuYatay(XGraphics g, double x1, double x2, double y, string metin)
        {
            var p = Kalem(Renk.Gri, 0.5);
            g.DrawLine(p, x1, y, x2, y);
            g.DrawLine(p, x1, y - 3, x1, y + 3); g.DrawLine(p, x2, y - 3, x2, y + 3);
            g.DrawLine(p, x1 - 2, y + 2, x1 + 2, y - 2); g.DrawLine(p, x2 - 2, y + 2, x2 + 2, y - 2);
            Yaz(g, metin, (x1 + x2) / 2, y - 2.5, 7.5, Renk.Koyu, XStringFormats.BaseLineCenter);
        }

        private static void OlcuDusey(XGraphics g, double x, double y1, double y2, string metin)
        {
            var p = Kalem(Renk.Gri, 0.5);
            g.DrawLine(p, x, y1, x, y2);
            g.DrawLine(p, x - 3, y1, x + 3, y1); g.DrawLine(p, x - 3, y2, x + 3, y2);
            var st = g.Save();
            g.TranslateTransform(x - 3, (y1 + y2) / 2); g.RotateTransform(-90);
            Yaz(g, metin, 0, 0, 7.5, Renk.Koyu, XStringFormats.BaseLineCenter);
            g.Restore(st);
        }

        private static void Kilavuz(XGraphics g, double x, double y, double xYazi, double yYazi, string metin)
        {
            var p = Kalem(Renk.Gri, 0.45);
            g.DrawEllipse(Renk.F(Renk.Gri), x - 1.2, y - 1.2, 2.4, 2.4);
            g.DrawLine(p, x, y, xYazi - 10, yYazi);
            g.DrawLine(p, xYazi - 10, yYazi, xYazi - 2, yYazi);
            Yaz(g, metin, xYazi, yYazi + 2.5, 7.5, Renk.Koyu);
        }

        private static void ZeminCiz(XGraphics g, double x1, double x2, double y)
        {
            g.DrawLine(Kalem(Renk.Koyu, 0.8), x1, y, x2, y);
            var p = Kalem(Renk.Gri, 0.4);
            for (double x = x1 + 5; x <= x2; x += 6) g.DrawLine(p, x, y, x - 4, y + 4);
        }

        /// <summary>Döşeme kalıbı kesiti: beton, levha, ızgara (kesit), taşıyıcı (görünüş), dikmeler; a1 ve a3 ölçülü.</summary>
        private static void SekilKalipSistemi(XGraphics g, XRect r, KalipIskelesiAyar a, KiDosemeEleman d)
        {
            KiDosemeSonuc s = d.Sonuc;
            double a1 = s.A1 * 100.0, a3 = s.A3 * 100.0;
            double hI = a.Ahsap ? 10.0 : 20.0, bI = a.Izgara?.BCm ?? 8.0, hT = a.Ahsap ? 10.0 : 20.0, tL = 2.4, tD = d.TCm, hDik = 110.0;
            double genCm = 2.0 * a3 + 70.0, topCm = hDik + hT + hI + tL + tD;
            double etiketW = 215;
            double k = Math.Min((r.Width - etiketW - 20) / genCm, (r.Height - 40) / topCm);
            double x0 = r.X + 10 + 35.0 * k, yZ = r.Bottom - 26;
            double X(double cm) => x0 + cm * k;
            double Y(double cm) => yZ - cm * k;
            ZeminCiz(g, X(-35), X(2 * a3 + 35), yZ);
            // dikmeler
            for (int i = 0; i < 3; i++)
            {
                double xc = X(i * a3);
                if (a.AhsapDikme)
                {
                    g.DrawRectangle(Kalem(AhsapKoyu, 0.6), Renk.F(Ahsap), xc - 5 * k, Y(hDik), 10 * k, hDik * k);
                    g.DrawLine(Kalem(AhsapKoyu, 0.5), xc - 7 * k, yZ - 1.5, xc + 7 * k, yZ - 3.5);
                }
                else
                {
                    g.DrawRectangle(Kalem(Celik, 0.6), Renk.F(XColor.FromArgb(214, 226, 243)), xc - 3 * k, Y(hDik * 0.55), 6 * k, hDik * 0.55 * k);
                    g.DrawRectangle(Kalem(Celik, 0.6), Renk.F(XColor.FromArgb(214, 226, 243)), xc - 2.2 * k, Y(hDik - 1), 4.4 * k, (hDik * 0.45 - 1) * k);
                    g.DrawRectangle(Kalem(Celik, 0.6), Renk.F(Celik), xc - 7 * k, yZ - 1.2 * k, 14 * k, 1.2 * k);
                    g.DrawRectangle(Kalem(Celik, 0.6), Renk.F(Celik), xc - 7 * k, Y(hDik), 14 * k, 1.2 * k);
                }
                double ym = Y(hDik * 0.7);
                g.DrawLine(Kalem(Renk.Gri, 0.4), xc - 9 * k, ym + 2, xc + 9 * k, ym - 2);
                g.DrawLine(Kalem(Renk.Gri, 0.4), xc - 9 * k, ym + 5, xc + 9 * k, ym + 1);
            }
            // taşıyıcı kiriş (görünüş)
            g.DrawRectangle(Kalem(AhsapKoyu, 0.6), Renk.F(Ahsap), X(-30), Y(hDik + hT), (2 * a3 + 60) * k, hT * k);
            // ızgara kirişleri (kesit)
            var izX = new List<double>();
            for (double x = -24; x <= 2 * a3 + 24; x += a1) izX.Add(x);
            foreach (double x in izX)
            {
                double xl = X(x - bI / 2), yu = Y(hDik + hT + hI);
                g.DrawRectangle(Kalem(AhsapKoyu, 0.6), Renk.F(Ahsap), xl, yu, bI * k, hI * k);
                g.DrawLine(Kalem(AhsapKoyu, 0.4), xl, yu, xl + bI * k, yu + hI * k);
                g.DrawLine(Kalem(AhsapKoyu, 0.4), xl + bI * k, yu, xl, yu + hI * k);
            }
            // levha + beton
            g.DrawRectangle(Kalem(AhsapKoyu, 0.6), Renk.F(XColor.FromArgb(236, 205, 160)), X(-30), Y(hDik + hT + hI + tL), (2 * a3 + 60) * k, tL * k);
            double yb = Y(topCm);
            g.DrawRectangle(Kalem(Renk.Gri, 0.6), Renk.F(Beton), X(-30), yb, (2 * a3 + 60) * k, tD * k);
            var tp = Kalem(XColor.FromArgb(170, 172, 178), 0.35);
            for (double x = X(-30) + 6; x < X(2 * a3 + 30); x += 9) g.DrawLine(tp, x, yb + tD * k, Math.Min(x + tD * k, X(2 * a3 + 30)), yb + Math.Max(0, tD * k - (X(2 * a3 + 30) - x)));
            // ölçüler
            if (izX.Count >= 2) OlcuYatay(g, X(izX[0]), X(izX[1]), yb - 8, "a1 = " + Cm(s.A1));
            OlcuYatay(g, X(0), X(a3), yZ + 16, "a3 = " + Cm(s.A3));
            // etiketler
            double xY = r.Right - etiketW + 12, yy = r.Y + 12;
            Kilavuz(g, X(2 * a3 + 20), yb + tD * k / 2, xY, yy, "Betonarme döşeme d = " + N(d.TCm, 0) + " cm");
            Kilavuz(g, X(2 * a3 + 26), Y(hDik + hT + hI + tL / 2), xY, yy + 15, "Kalıp yüzeyi: " + a.Levha.Ad);
            Kilavuz(g, X(izX.Last()), Y(hDik + hT + hI / 2), xY, yy + 30, "Izgara kirişi: " + a.Izgara.Ad + " / " + Cm(s.A1) + " cm");
            Kilavuz(g, X(2 * a3 + 28), Y(hDik + hT / 2), xY, yy + 45, "Taşıyıcı kiriş: " + a.Tasiyici.Ad + " / " + Cm(s.A2) + " cm");
            Kilavuz(g, X(2 * a3) + 4 * k, Y(hDik * 0.4), xY, Y(hDik * 0.4), "Dikme: " + Dikme(a, s.Kule, s.BagSayisi) + " / " + Cm(s.A3) + " cm");
        }

        /// <summary>Sürekli kiriş statik sistemi ve moment diyagramı.</summary>
        private static void SekilSurekliKiris(XGraphics g, XRect r)
        {
            double x0 = r.X + 30, L = (r.Width - 60) / 3.0, yk = r.Y + 40;
            // yük
            double yu = r.Y + 12;
            g.DrawLine(Kalem(DikmeKirmizi, 0.7), x0, yu, x0 + 3 * L, yu);
            for (int i = 0; i <= 18; i++)
            {
                double x = x0 + i * 3 * L / 18;
                g.DrawLine(Kalem(DikmeKirmizi, 0.6), x, yu, x, yk - 3);
                g.DrawPolygon(Renk.F(DikmeKirmizi), new[] { new XPoint(x - 2, yk - 6), new XPoint(x + 2, yk - 6), new XPoint(x, yk - 2) }, XFillMode.Winding);
            }
            Yaz(g, "w (düzgün yayılı yük)", x0, yu - 3, 8, DikmeKirmizi);
            g.DrawLine(Kalem(Renk.Koyu, 2.0), x0 - 10, yk, x0 + 3 * L + 10, yk);
            for (int i = 0; i <= 3; i++)
            {
                double x = x0 + i * L;
                g.DrawPolygon(Kalem(Renk.Koyu, 0.6), Renk.F(Renk.BaslikZemin), new[] { new XPoint(x, yk), new XPoint(x - 7, yk + 11), new XPoint(x + 7, yk + 11) }, XFillMode.Winding);
                g.DrawLine(Kalem(Renk.Gri, 0.5), x - 10, yk + 13, x + 10, yk + 13);
                if (i < 3) OlcuYatay(g, x, x + L, yk + 26, "L");
            }
            // moment diyagramı (M / wL²): mesnetler 0, −0,10, −0,10, 0
            double olc = Math.Max(60.0, (r.Height - 98.0) / 0.18), ym = r.Y + 84 + 0.10 * olc;
            double[] ms = { 0, -0.10, -0.10, 0 };
            var pts = new List<XPoint> { new XPoint(x0, ym) };
            for (int sp = 0; sp < 3; sp++)
                for (int j = 0; j <= 30; j++)
                {
                    double t = j / 30.0, m = 0.5 * t * (1 - t) + ms[sp] * (1 - t) + ms[sp + 1] * t;
                    pts.Add(new XPoint(x0 + (sp + t) * L, ym + m * olc));
                }
            pts.Add(new XPoint(x0 + 3 * L, ym));
            g.DrawPolygon(Kalem(Celik, 0.8), Renk.F(XColor.FromArgb(220, 232, 248)), pts.ToArray(), XFillMode.Winding);
            g.DrawLine(Kalem(Renk.Koyu, 0.6), x0, ym, x0 + 3 * L, ym);
            Yaz(g, "−0,10·w·L²", x0 + L, ym - 0.10 * olc - 4, 8, Celik, XStringFormats.BaseLineCenter, true);
            Yaz(g, "−0,10·w·L²", x0 + 2 * L, ym - 0.10 * olc - 4, 8, Celik, XStringFormats.BaseLineCenter, true);
            Yaz(g, "+0,08·w·L²", x0 + 0.42 * L, ym - 5, 8, Celik, XStringFormats.BaseLineCenter, true);
            Yaz(g, "M", x0 - 18, ym + 3, 9, Renk.Koyu, null, true);
            Yaz(g, "Mesnet tepkisi (dikme / alt kiriş yükü) N = 1,1·w·L     Kesme V = 0,6·w·L     Sehim Δ = w·L⁴ / (145·E·I)", r.X + r.Width / 2, r.Bottom - 2, 8, Renk.Koyu, XStringFormats.BaseLineCenter);
        }

        /// <summary>Kolon / perde kalıbında taze beton yanal basınç diyagramı.</summary>
        private static void SekilYanalBasinc(XGraphics g, XRect r, KalipIskelesiAyar a, double h, double pFormul)
        {
            double pHid = a.GammaBeton * h, p = Math.Min(pFormul, pHid), hs = Math.Min(h, p / a.GammaBeton);
            double yu = r.Y + 14, ya = r.Bottom - 16, H = ya - yu;
            double xd = r.X + r.Width * 0.30;
            // kalıp ve beton
            g.DrawRectangle(Kalem(Renk.Gri, 0.6), Renk.F(Beton), xd - 36, yu, 30, H);
            g.DrawRectangle(Kalem(AhsapKoyu, 0.6), Renk.F(Ahsap), xd - 6, yu, 6, H);
            for (int i = 0; i < 5; i++)
            {
                double y = yu + H * (i + 0.5) / 5;
                g.DrawRectangle(Kalem(AhsapKoyu, 0.5), Renk.F(Ahsap), xd, y - 3, 6, 6);
            }
            Yaz(g, "taze beton", xd - 21, yu - 4, 7.5, Renk.Gri, XStringFormats.BaseLineCenter);
            OlcuDusey(g, xd - 48, yu, ya, "H = " + N(h) + " m");
            // basınç diyagramı
            double wMax = r.Width * 0.38, xs = xd + 12, kP = wMax / Math.Max(p, pHid);
            double yhs = yu + H * hs / h;
            var poli = new[] { new XPoint(xs, yu), new XPoint(xs + p * kP, yhs), new XPoint(xs + p * kP, ya), new XPoint(xs, ya) };
            g.DrawPolygon(Kalem(DikmeKirmizi, 0.9), Renk.F(XColor.FromArgb(250, 222, 218)), poli, XFillMode.Winding);
            g.DrawLine(new XPen(Renk.Gri, 0.5) { DashStyle = XDashStyle.Dash }, xs + p * kP, yhs, xs + pHid * kP, ya);
            for (int i = 1; i < 8; i++)
            {
                double y = yu + H * i / 8.0, px = y <= yhs ? p * (y - yu) / Math.Max(1e-6, yhs - yu) : p;
                if (px * kP > 8) g.DrawLine(Kalem(DikmeKirmizi, 0.5), xs + px * kP, y, xs + 2, y);
            }
            Yaz(g, "P = " + N(p, 1) + " kN/m²", xs + p * kP / 2, ya - 8, 9, DikmeKirmizi, XStringFormats.BaseLineCenter, true);
            Yaz(g, "γ·h (hidrostatik) = " + N(pHid, 1), xs + pHid * kP - 2, ya + 11, 7.5, Renk.Gri, XStringFormats.BaseLineRight);
            if (hs < h - 1e-3)
            {
                g.DrawLine(new XPen(Renk.Gri, 0.4) { DashStyle = XDashStyle.Dot }, xd - 40, yhs, xs + p * kP, yhs);
                Yaz(g, "hs = P / γ = " + N(hs) + " m", xs + p * kP + 6, yhs + 3, 8, Renk.Koyu);
            }
            Yaz(g, "P = min( 8,5 + 950·R/(T+18) ; γ·h )", r.Right - 4, yu + 6, 8, Renk.Koyu, XStringFormats.BaseLineRight, true);
            Yaz(g, "R = " + N(a.DokumHizi, 1) + " m/saat,  T = " + N(a.Sicaklik, 0) + " °C,  γ = " + N(a.GammaBeton, 0) + " kN/m³", r.Right - 4, yu + 18, 7.5, Renk.Gri, XStringFormats.BaseLineRight);
        }

        /// <summary>Kat kalıp iskelesi plan şeması: döşemeler, taşıyıcı hatlar, dikmeler.</summary>
        private static void SekilPlan(XGraphics g, XRect r, KiKat kat)
        {
            var dos = kat.Dosemeler.Where(d => !d.Merdiven && d.Poly != null).ToList();
            var cs = dos.SelectMany(d => d.Poly.Coordinates).ToList();
            foreach (var kk in kat.Kirisler) foreach (var p in kk.Dikmeler) cs.Add(new NetTopologySuite.Geometries.Coordinate(p.X, p.Y));
            if (cs.Count < 3) return;
            double xmin = cs.Min(c => c.X), xmax = cs.Max(c => c.X), ymin = cs.Min(c => c.Y), ymax = cs.Max(c => c.Y);
            double lejW = 120, kx = (r.Width - lejW - 10) / Math.Max(1, xmax - xmin), ky = (r.Height - 10) / Math.Max(1, ymax - ymin), k = Math.Min(kx, ky);
            double ox = r.X + 5 + (r.Width - lejW - 10 - (xmax - xmin) * k) / 2, oy = r.Y + 5 + (r.Height - 10 - (ymax - ymin) * k) / 2;
            XPoint P(double x, double y) => new XPoint(ox + (x - xmin) * k, oy + (ymax - y) * k);
            foreach (var d in dos)
                for (int i = 0; i < d.Poly.NumGeometries; i++)
                    if (d.Poly.GetGeometryN(i) is NetTopologySuite.Geometries.Polygon pg)
                        g.DrawPolygon(Kalem(Renk.Gri, 0.5), Renk.F(Renk.Serit), pg.ExteriorRing.Coordinates.Select(c => P(c.X, c.Y)).ToArray(), XFillMode.Winding);
            double rd = Math.Max(0.9, Math.Min(2.0, 6.0 * k));
            foreach (var d in dos)
            {
                foreach (var (a, b) in d.TasiyiciHatlar) g.DrawLine(Kalem(Celik, 0.6), P(a.X, a.Y), P(b.X, b.Y));
                foreach (var p in d.Dikmeler) { XPoint q = P(p.X, p.Y); g.DrawEllipse(Renk.F(DikmeKirmizi), q.X - rd, q.Y - rd, 2 * rd, 2 * rd); }
                if (d.TipNo > 0 && d.AlanM2 > 6) { XPoint q = P(d.Etiket.X, d.Etiket.Y); Yaz(g, "D" + d.TipNo.ToString(Tr), q.X, q.Y + 3, 7, Renk.Uygun, XStringFormats.BaseLineCenter, true); }
            }
            foreach (var kr in kat.Kirisler)
                foreach (var p in kr.Dikmeler) { XPoint q = P(p.X, p.Y); g.DrawRectangle(Renk.F(Renk.Turuncu), q.X - rd, q.Y - rd, 2 * rd, 2 * rd); }
            // gösterim
            double lx = r.Right - lejW + 8, ly = r.Y + 12;
            g.DrawEllipse(Renk.F(DikmeKirmizi), lx, ly - 3, 5, 5); Yaz(g, "Döşeme dikmesi", lx + 10, ly + 2, 7.5, Renk.Koyu);
            g.DrawRectangle(Renk.F(Renk.Turuncu), lx, ly + 11, 5, 5); Yaz(g, "Kiriş altı dikmesi", lx + 10, ly + 16, 7.5, Renk.Koyu);
            g.DrawLine(Kalem(Celik, 1.0), lx - 1, ly + 30, lx + 7, ly + 30); Yaz(g, "Taşıyıcı kiriş hattı", lx + 10, ly + 32, 7.5, Renk.Koyu);
            Yaz(g, kat.DosemeDikmeAdet.ToString(Tr) + " + " + kat.KirisDikmeAdet.ToString(Tr) + " dikme", lx, ly + 52, 8, Renk.Koyu, null, true);
        }

        /// <summary>Kapak: binanın perspektif (izometrik) görünüşü — kat döşemeleri ve kolon/perdeler, ST4 geometrisinden.</summary>
        private static void SekilBina(XGraphics g, XRect r, KalipIskelesiProje p)
        {
            const double A = 35.0 * Math.PI / 180.0, E = 30.0 * Math.PI / 180.0;
            double ca = Math.Cos(A), sa = Math.Sin(A), se = Math.Sin(E), ce = Math.Cos(E);
            (double x, double y) Pr(double x, double y, double z) => (x * ca - y * sa, -((x * sa + y * ca) * se + z * ce));
            double Derin(double x, double y, double z) => -ce * sa * x - ce * ca * y + se * z;

            var katlar = p.Katlar.Where(k => k.Taban != null && !k.Taban.IsEmpty).OrderBy(k => k.KotM).ToList();
            if (katlar.Count == 0) return;
            const double T = 22.0; // döşeme görünür kalınlığı (cm)
            var yuzler = new List<(double der, int sira, (double x, double y)[] pts, XColor renk)>();
            int sira = 0;

            IEnumerable<NetTopologySuite.Geometries.Polygon> Poligonlar(NetTopologySuite.Geometries.Geometry geo)
            {
                if (geo == null || geo.IsEmpty) yield break;
                NetTopologySuite.Geometries.Geometry s = geo;
                try { s = NetTopologySuite.Simplify.DouglasPeuckerSimplifier.Simplify(geo, 3.0); } catch { }
                for (int i = 0; i < s.NumGeometries; i++)
                    if (s.GetGeometryN(i) is NetTopologySuite.Geometries.Polygon pg && pg.Area > 50.0) yield return pg;
            }
            XColor Ton(XColor c, double k) => XColor.FromArgb((int)Math.Min(255, c.R * k), (int)Math.Min(255, c.G * k), (int)Math.Min(255, c.B * k));
            // Bir poligonu z0..z1 arasında uzatır: görünen yan yüzler + üst yüz (sıra numarası grubu korur)
            void Prizma(NetTopologySuite.Geometries.Polygon pg, double z0, double z1, XColor renk, bool ust)
            {
                int grup = sira++;
                var halkalar = new List<NetTopologySuite.Geometries.Coordinate[]> { pg.ExteriorRing.Coordinates };
                for (int h = 0; h < pg.NumInteriorRings; h++) halkalar.Add(pg.GetInteriorRingN(h).Coordinates);
                var yanlar = new List<(double, (double, double)[], XColor)>();
                foreach (var cs in halkalar)
                {
                    // yön: dış halka saat yönü tersi olsun (normal dışa)
                    double alan = 0; for (int i = 0; i + 1 < cs.Length; i++) alan += cs[i].X * cs[i + 1].Y - cs[i + 1].X * cs[i].Y;
                    bool ters = alan < 0;
                    for (int i = 0; i + 1 < cs.Length; i++)
                    {
                        var a0 = cs[i]; var b0 = cs[i + 1];
                        double ex = b0.X - a0.X, ey = b0.Y - a0.Y, L = Math.Sqrt(ex * ex + ey * ey);
                        if (L < 1e-6) continue;
                        double nx = ey / L, ny = -ex / L; if (ters) { nx = -nx; ny = -ny; }
                        double gor = nx * -sa + ny * -ca;
                        if (gor <= 0.02) continue;
                        yanlar.Add((Derin((a0.X + b0.X) / 2, (a0.Y + b0.Y) / 2, (z0 + z1) / 2),
                            new[] { Pr(a0.X, a0.Y, z0), Pr(b0.X, b0.Y, z0), Pr(b0.X, b0.Y, z1), Pr(a0.X, a0.Y, z1) },
                            Ton(renk, 0.62 + 0.28 * gor)));
                    }
                }
                foreach (var y in yanlar.OrderBy(q => q.Item1)) yuzler.Add((grup, yuzler.Count, y.Item2, y.Item3));
                if (ust)
                    foreach (var cs in halkalar)
                        yuzler.Add((grup, yuzler.Count, cs.Select(c => Pr(c.X, c.Y, z1)).ToArray(), halkalar[0] == cs ? renk : XColor.Empty));
            }

            var renkDoseme = XColor.FromArgb(214, 216, 220);
            var renkKolon = XColor.FromArgb(176, 160, 138);
            double zAlt = (katlar[0].KotM - Math.Max(2.5, katlar[0].KatYuksekligiM)) * 100.0;
            // zemin
            var zarf = katlar.Select(k => k.Taban.EnvelopeInternal).Aggregate((e1, e2) => { var e = new NetTopologySuite.Geometries.Envelope(e1); e.ExpandToInclude(e2); return e; });
            double pay = Math.Max(zarf.Width, zarf.Height) * 0.08;
            yuzler.Add((sira++, 0, new[] { Pr(zarf.MinX - pay, zarf.MinY - pay, zAlt), Pr(zarf.MaxX + pay, zarf.MinY - pay, zAlt), Pr(zarf.MaxX + pay, zarf.MaxY + pay, zAlt), Pr(zarf.MinX - pay, zarf.MaxY + pay, zAlt) }, XColor.FromArgb(232, 236, 228)));

            double zOnceki = zAlt;
            var kotYazilari = new List<((double x, double y) p, string s)>();
            foreach (KiKat k in katlar)
            {
                double z1 = k.KotM * 100.0;
                // kolonlar: derinlik sırasına göre
                var kol = Poligonlar(k.KolonGeo).OrderBy(pg => Derin(pg.Centroid.X, pg.Centroid.Y, 0)).ToList();
                foreach (var pg in kol) Prizma(pg, zOnceki, z1 - T, renkKolon, false);
                foreach (var pg in Poligonlar(k.Taban).OrderBy(pg => Derin(pg.Centroid.X, pg.Centroid.Y, 0))) Prizma(pg, z1 - T, z1, renkDoseme, true);
                kotYazilari.Add((Pr(zarf.MaxX, zarf.MinY, z1), (k.Ad ?? "") + "  " + (k.KotM >= 0 ? "+" : "") + k.KotM.ToString("0.00", Tr)));
                zOnceki = z1;
            }

            // ölçek: tüm izdüşüm noktaları r'ye sığsın (sağda kot yazısı payı)
            var tum = yuzler.SelectMany(q => q.pts).ToList();
            double mnX = tum.Min(q => q.x), mxX = tum.Max(q => q.x), mnY = tum.Min(q => q.y), mxY = tum.Max(q => q.y);
            double yazPay = 110;
            double f = Math.Min((r.Width - yazPay) / Math.Max(1, mxX - mnX), r.Height / Math.Max(1, mxY - mnY));
            double ox = r.X + (r.Width - yazPay - (mxX - mnX) * f) / 2 - mnX * f, oy = r.Y + (r.Height - (mxY - mnY) * f) / 2 - mnY * f;
            XPoint X(( double x, double y) q) => new XPoint(ox + q.x * f, oy + q.y * f);

            var kenar = new XPen(XColor.FromArgb(90, 92, 98), 0.25);
            foreach (var y in yuzler)
            {
                var pts = y.pts.Select(X).ToArray();
                if (y.renk.IsEmpty)
                {
                    // iç halka (boşluk): arka planla doldur
                    g.DrawPolygon(kenar, new XSolidBrush(XColor.FromArgb(252, 252, 253)), pts, XFillMode.Winding);
                    continue;
                }
                g.DrawPolygon(kenar, new XSolidBrush(y.renk), pts, XFillMode.Winding);
            }
            // kat kot yazıları
            double sonY = double.MaxValue;
            foreach (var ky in kotYazilari)
            {
                XPoint a0 = X(ky.p);
                double ty = Math.Min(a0.Y, sonY - 10);
                double tx = ox + mxX * f + 12;
                g.DrawLine(new XPen(Renk.Gri, 0.4) { DashStyle = XDashStyle.Dot }, a0.X + 3, a0.Y, tx - 3, ty);
                Yaz(g, ky.s, tx, ty + 2.5, 7.5, Renk.Koyu);
                sonY = ty;
            }
        }

        public static void Uret(string yol, KalipIskelesiProje p)
        {
            LogoHazirla();
            _sekilNo = 0;
            KalipIskelesiAyar a = p.Ayar;
            string st4Ad = Path.GetFileName(p.St4Path ?? "");
            var benzer = new HashSet<string>(p.Katlar.SelectMany(k => k.BenzerKatlar), StringComparer.OrdinalIgnoreCase);
            List<KiKat> katlar = p.Katlar.Where(k => !benzer.Contains(k.Ad) && (k.Dosemeler.Count + k.Kirisler.Count + k.Kolonlar.Count) > 0).ToList();
            int yetersiz = katlar.Sum(k => k.Dosemeler.Count(d => !d.Sonuc.Yeterli) + k.Kirisler.Count(d => !d.Sonuc.Yeterli) + k.Kolonlar.Count(d => !d.Sonuc.Yeterli));
            int eleman = katlar.Sum(k => k.Dosemeler.Count + k.Kirisler.Count + k.Kolonlar.Count);
            bool tamam = yetersiz == 0;
            double fPik = 8.5 + 950.0 * a.DokumHizi / (a.Sicaklik + 18.0);

            var w = new PdfYazici
            {
                ProjeAdi = "KALIP VE KALIP İSKELESİ HESAP RAPORU",
                AltBaslik = st4Ad,
                Firma = "BEYKENT PROJE MÜHENDİSLİK",
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = ""
            };

            // ---------------- Kapak ----------------
            w.YeniSayfa();
            w.Bosluk(40);
            w.Ortali("KALIP VE KALIP İSKELESİ", 22);
            w.Ortali("HESAP RAPORU", 22);
            w.Bosluk(14);
            w.Ortali(p.SistemAdi, 13);
            w.Ortali("Proje dosyası: " + st4Ad, 11, false);
            w.Ortali("Tarih: " + w.Tarih, 11, false);
            w.Bosluk(10);
            w.Yer(330);
            w.Cizim(320, (g, r) => { try { SekilBina(g, r, p); } catch { } });
            w.Bosluk(10);
            w.Kutucuklar(new List<(string, string, XColor?)>
            {
                (p.Katlar.Count.ToString(Tr), "KAT", null),
                (N(p.ToplamAlanM2, 0) + " m²", "TOPLAM İNŞAAT ALANI", null),
                (eleman.ToString("N0", Tr), "HESAPLANAN ELEMAN", null),
                (yetersiz.ToString(Tr), "YETERSİZ ELEMAN", tamam ? Renk.Uygun : Renk.Uygunsuz)
            });
            w.Sonuc(tamam
                ? "Raporda verilen aralıklarla kurulan kalıp ve kalıp iskelesi, bütün elemanlarda eğilme, kesme, sehim ve dikme yükü koşullarını sağlamaktadır."
                : "Bazı elemanlarda koşullar sağlanmamaktadır (ayrıntı: kat tabloları ve Uyarılar bölümü). Bu elemanlar düzeltilmeden proje uygulanmamalıdır.",
                tamam);
            w.YeniSayfa();
            w.Baslik("İÇİNDEKİLER", 12);
            w.IcindekilerYeri(260);

            // ---------------- 1. Amaç ----------------
            w.Baslik("1. AMAÇ VE KAPSAM");
            w.Paragraf("Bu rapor, " + st4Ad + " projesinin betonarme döşeme, kiriş, kolon ve perdelerinin dökümünde kullanılacak kalıbın ve bu kalıbı taşıyan kalıp iskelesinin (dikme sistemi) hesabını içerir. Eleman boyutları ve kat yükseklikleri STA4CAD proje dosyasından okunmuştur.");
            w.Paragraf("Rapor, aynı adlı kalıp iskelesi paftalarıyla birlikte kullanılır. Paftada her döşeme, kiriş ve kolon/perde için bir tip numarası (D1, K1, S1, P1 …) verilmiştir; bu rapordaki tablolar aynı tip numaralarıyla düzenlenmiştir.");
            w.Paragraf("Cephe (iş) iskelesi bu raporun kapsamında değildir.");

            w.Baslik("2. ESAS ALINAN BELGELER");
            foreach (string s in new[]
            {
                "Çevre, Şehircilik ve İklim Değişikliği Bakanlığı — Kalıp ve Taşıyıcı Kalıp İskelesi Tebliği taslağı (hesap esasları, güvenlik katsayısı, söküm süreleri).",
                "TS EN 12812 — Kalıp iskeleleri: performans gerekleri ve genel tasarım.",
                "TS EN 1065 — Çelikten ayarlanabilir teleskopik dikmeler.",
                "TS EN 13377 — Ön yapımlı ahşap kalıp kirişleri (H20).",
                "TS 498 — Yapı elemanlarının boyutlandırılmasında alınacak yüklerin hesap değerleri.",
                "TS 647 / TS EN 338 — Ahşap yapıların hesap ve yapım kuralları; yapı kerestesi dayanım sınıfları.",
                "6331 sayılı İş Sağlığı ve Güvenliği Kanunu ve Yapı İşlerinde İş Sağlığı ve Güvenliği Yönetmeliği."
            }) w.Paragraf("• " + s, 10.5, false, false, 10);
            w.Paragraf("Tebliğ henüz taslak durumundadır; hesap esasları taslak metne göre alınmıştır.", 10, false, true);

            // ---------------- 3. Malzeme ----------------
            w.Baslik("3. KALIP SİSTEMİ VE MALZEME");
            w.Paragraf(a.Karma
                ? "Ahşap kalıp + çelik dikme sistemi: kalıp yüzeyi, ızgara ve taşıyıcı kirişler " + a.AhsapSinif + " sınıfı yapı kerestesi; dikmeler TS EN 1065 teleskopik çelik dikmedir (kalıp altı yüksekliği " + N(a.TeleskopikMaksH) + " m'yi aşan yerlerde kule tipi iskele). Toplam inşaat alanı " + N(p.ToplamAlanM2, 0) + " m² olduğundan, " + N(a.AhsapAlanSiniriM2, 0) + " m² üstündeki binalarda ahşap taşıyıcı iskele kullanılamaz kuralı gereği dikmeler çelik seçilmiştir; kural kalıp yüzeyini ve kirişleri kapsamaz."
                : a.Ahsap
                ? "Ahşap kalıp sistemi: kalıp yüzeyi, ızgara ve taşıyıcı kirişler ile dikmeler " + a.AhsapSinif + " sınıfı yapı kerestesidir. Toplam inşaat alanı " + N(p.ToplamAlanM2, 0) + " m² olup ahşap taşıyıcı iskele için öngörülen " + N(a.AhsapAlanSiniriM2, 0) + " m² sınırının altındadır."
                : "Endüstriyel kalıp sistemi: kalıp yüzeyi plywood, ızgara ve taşıyıcı kirişler H20 ahşap kalıp kirişi, dikmeler TS EN 1065 teleskopik çelik dikmedir. Kalıp altı yüksekliği " + N(a.TeleskopikMaksH) + " m'yi aşan yerlerde çaprazlı kule (masa) tipi iskele kullanılır.");
            KiDosemeEleman ornekD = katlar.SelectMany(k => k.DosemeTipleri).FirstOrDefault(x => x.Sonuc != null && x.Sonuc.A1 > 0 && x.Sonuc.A3 > 0);
            if (ornekD != null)
                Sekil(w, 210, "Döşeme kalıbı ve kalıp iskelesi bileşenleri (D" + ornekD.TipNo.ToString(Tr) + ", taşıyıcı kiriş boyunca kesit)", (g, r) => SekilKalipSistemi(g, r, a, ornekD));
            var mal = new List<string[]>();
            void Kesit(string gorev, KiKesit k) => mal.Add(new[] { gorev, k.Ad, N(k.A / 100.0, 1), N(k.I / 1e4, 0), N(k.W / 1e3, 1), N(k.E, 0), N(k.Fm, 1), N(k.Fv, 1) });
            Kesit("Kalıp yüzeyi (1 m şerit)", a.Levha);
            Kesit("Izgara kirişi", a.Izgara);
            Kesit("Taşıyıcı kiriş", a.Tasiyici);
            Kesit("Kolon-perde dikey kirişi", a.KolonDikey);
            Kesit("Kuşak", a.Kusak);
            w.Tablo(new[] { "GÖREV", "KESİT", "A (cm²)", "I (cm⁴)", "W (cm³)", "E (MPa)", "fm (MPa)", "fv (MPa)" }, mal,
                new double[] { 110, 140, 40, 44, 42, 42, 42, 40 }, null, 8.5);
            w.Bosluk(4);
            w.Paragraf("Dayanımlar karakteristik değerlerdir; emniyet gerilmesi güvenlik katsayısına bölünerek bulunur (GK = " + N(a.GK, 1) + "). H20 kirişte ayrıca üretici izin değerleri (M = 5,0 kNm, V = 11,0 kN) aşılmaz.", 10);
            if (a.AhsapDikme)
                w.Deger("Ahşap dikme", "10x10 cm", a.AhsapSinif, "", "fc = " + N(a.AhsapFc, 0) + " MPa, E = " + N(a.AhsapE, 0) + " MPa");
            else
            {
                w.Deger("Teleskopik dikme dayanımı", "Nd", N(a.DikmeNd, 1), "kN", "emniyetli yük Nem = Nd / GK = " + N(a.DikmeNd / a.GK, 1) + " kN");
                w.Deger("Kule tipi iskele ayak dayanımı", "Nd", N(a.KuleNd, 1), "kN", "emniyetli yük Nem = " + N(a.KuleNd / a.GK, 1) + " kN");
            }
            w.Deger("Gergi çubuğu", a.GergiAd, N(a.GergiNEm, 1), "kN", "emniyetli çekme kuvveti");
            w.Deger("Payanda", a.PayandaAd, a.PayandaNEm > 0 ? N(a.PayandaNEm, 1) : "—", a.PayandaNEm > 0 ? "kN" : "", a.PayandaNEm > 0 ? "emniyetli eksenel kuvvet" : "emniyetli kuvvet boyuna göre (burkulma) hesaplanır");

            // ---------------- 4. Yükler ----------------
            w.Baslik("4. YÜKLER");
            w.Deger("Taze beton + donatı birim ağırlığı", "γ", N(a.GammaBeton, 1), "kN/m³");
            w.Deger("Kalıp öz ağırlığı", "gk", N(a.GKalip), "kN/m²");
            w.Deger("Hareketli yük (işçi, ekipman, döküm)", "q", N(a.Q), "kN/m²");
            w.Deger("En küçük toplam düşey yük", "p,min", N(a.MinToplam), "kN/m²");
            w.Deger("Döküm hızı", "R", N(a.DokumHizi, 1), "m/saat");
            w.Deger("Beton sıcaklığı", "T", N(a.Sicaklik, 0), "°C");
            w.Deger("Yanal basınç üst sınırı", "P", N(fPik, 1), "kN/m²", "P = 8,5 + 950·R / (T + 18)");
            w.Deger("Güvenlik katsayısı", "GK", N(a.GK, 1), "");
            w.Paragraf("Düşey yük: p = γ·d + gk + q ≥ p,min (d: döşeme kalınlığı ya da kiriş yüksekliği, m). Yükler katsayısız alınır; güvenlik malzeme dayanımının GK'ya bölünmesiyle sağlanır.", 10);
            w.Paragraf("Yanal basınç: kolon, perde ve kiriş yan kalıbında P = min( 8,5 + 950·R/(T+18) ; γ·h ) (h: taze beton yüksekliği, m).", 10);
            KiKolonEleman ornekS = katlar.SelectMany(k => k.KolonTipleri).OrderByDescending(x => x.YukseklikM).FirstOrDefault();
            double hOrnek = ornekS?.YukseklikM ?? (katlar.FirstOrDefault()?.KatYuksekligiM ?? 3.0);
            Sekil(w, 190, "Kolon / perde kalıbında taze beton yanal basıncı (H = " + N(hOrnek) + " m)", (g, r) => SekilYanalBasinc(g, r, a, hOrnek, fPik));

            // ---------------- 5. Yöntem ----------------
            w.Baslik("5. HESAP YÖNTEMİ");
            w.Paragraf("Kalıp yüzeyi, ızgara kirişleri ve taşıyıcı kirişler en az üç açıklıklı sürekli kiriş kabul edilir. Düzgün yayılı w yükü (N/mm) için izin verilen en büyük açıklık L (mm) şu dört koşulun en küçüğüdür:");
            w.Deger("Eğilme", "M = w·L² / 10", "L = 3,16 · √( Fb · W / w )", "", null, false, 110, 400);
            w.Deger("Sehim (L / " + N(a.SehimOrani, 0) + ")", "Δ = w·L⁴ / (145·E·I)", "L = " + N(Math.Pow(145.0 / a.SehimOrani, 1.0 / 3.0), 3) + " · ³√( E · I / w )", "", null, false, 110, 400);
            w.Deger("Kesme", "V = 0,6·w·L", "L = Fv · A / ( 0,9 · w )", "", null, false, 110, 400);
            w.Deger("Mesnet (dikme) yükü", "N = 1,1·w·L", "L = Nem / ( 1,1 · w )", "", null, false, 110, 400);
            w.Paragraf("Burada Fb = fm / GK ve Fv = fv / GK emniyet gerilmeleridir. Bulunan açıklık 5 cm'lik adıma aşağı yuvarlanır ve uygulama üst sınırını aşamaz.", 10);
            Sekil(w, 150, "Üç açıklıklı sürekli kiriş: yükleme ve eğilme momenti", (g, r) => SekilSurekliKiris(g, r));
            w.Paragraf("Hesap sırası (döşeme): (1) kalıp yüzeyi 1 m şerit, w = p → ızgara kirişi aralığı a1; (2) ızgara kirişi, w = p·a1 → taşıyıcı kiriş aralığı a2; (3) taşıyıcı kiriş, w = p·a2 → dikme aralığı a3; (4) dikme yükü N = 1,1·p·a2·a3 ≤ Nem.", 10);
            w.Paragraf("Kiriş kalıbı: taban levhası kiriş boyunca dizilen enine ızgaralara oturur; enine ızgaralar kirişin iki yanındaki boyuna taşıyıcılara, taşıyıcılar çift dikmeye basar. Kiriş yan kalıbı yanal basınca göre hesaplanır; yüksek kirişlerde gergi çubuğu kullanılır.", 10);
            w.Paragraf("Kolon ve perde kalıbı: yanal basınç kalıp yüzeyinden dikey kirişlere, dikey kirişlerden yatay kuşaklara, kuşaklardan gergi çubuklarına aktarılır. Gergi kuvveti N = P · (kuşak aralığı) · (gergi aralığı) ≤ Nem. Payandalar rüzgâr ve şakül için " + N(a.RuzgarQ) + " kN/m² · " + N(a.RuzgarC, 1) + " yatay yüke göre kontrol edilir.", 10);
            if (a.AhsapDikme)
                w.Paragraf("Ahşap dikme: narinlik le/d ≤ 50; kritik burkulma gerilmesi FcE = 0,822·E / (le/d)², kolon kararlılık katsayısı Cp = (1+α)/1,6 − √( ((1+α)/1,6)² − α/0,8 ), α = FcE / Fc; emniyetli yük Nem = Cp · Fc · d². Serbest boy " + N(a.AhsapBagAraligi, 1) + " m'yi aşarsa iki yönde yatay bağ konur.", 10);
            w.Paragraf("Alt kat kontrolü: dökülen katın yükü p, alttaki döşemenin taşıyabileceği ek yükü (1,4G + 1,6Q − öz ağırlık) aşıyorsa dikmeler birden fazla kat boyunca bırakılır (\"dikmeli kat sayısı\").", 10);

            // ---------------- 6. Katlar ----------------
            int bolum = 6;
            foreach (KiKat kat in katlar)
            {
                w.YeniSayfa();
                w.Baslik(bolum.ToString(Tr) + ". " + PlanIdDrawingManager.KiKatBasligi(kat.Ad));
                string bilgi = "Kat yüksekliği " + N(kat.KatYuksekligiM) + " m; kat üst kotu " + (kat.KotM >= 0 ? "+" : "") + N(kat.KotM) + " m.";
                if (kat.BenzerKatlar.Count > 0) bilgi += " Aynı kalıp iskelesi düzeniyle kurulan benzer katlar: " + string.Join(", ", kat.BenzerKatlar) + ".";
                w.Paragraf(bilgi, 10);
                if (kat.Dosemeler.Any(d => d.Dikmeler.Count > 0) || kat.Kirisler.Any(x => x.Dikmeler.Count > 0))
                    Sekil(w, 250, PlanIdDrawingManager.KiKatBasligi(kat.Ad) + " kalıp iskelesi plan şeması (ölçeksiz)", (g, r) => SekilPlan(g, r, kat));

                var dTip = kat.DosemeTipleri.ToList();
                if (dTip.Count > 0)
                {
                    w.Baslik(bolum.ToString(Tr) + ".1 Döşeme kalıbı", 11);
                    var ozet = new List<string[]>();
                    var sonuclar = new List<bool>();
                    foreach (KiDosemeEleman d in dTip)
                    {
                        KiDosemeSonuc s = d.Sonuc;
                        var ayni = kat.Dosemeler.Where(x => x.TipNo == d.TipNo).ToList();
                        bool ok = ayni.All(x => x.Sonuc.Yeterli);
                        sonuclar.Add(ok);
                        ozet.Add(new[]
                        {
                            "D" + d.TipNo.ToString(Tr), ayni.Count.ToString(Tr), N(d.TCm, 0), N(d.HM), N(s.P), Cm(s.A1), Cm(s.A2), Cm(s.A3),
                            Dikme(a, s.Kule, s.BagSayisi), N(s.NDikme, 1), N(s.NEm, 1), ayni.Max(x => x.Sonuc.AltKatSayisi).ToString(Tr), ok ? "SAĞLANIYOR" : "SAĞLANMIYOR"
                        });
                    }
                    w.Tablo(new[] { "TİP", "ADET", "d (cm)", "H (m)", "p", "a1", "a2", "a3", "DİKME", "N (kN)", "Nem (kN)", "KAT", "SONUÇ" }, ozet,
                        new double[] { 28, 30, 34, 34, 34, 28, 28, 28, 84, 40, 46, 28, 74 }, (r, c) => c == 12 && !sonuclar[r], 8.5);
                    w.Paragraf("p: toplam düşey yük (kN/m²); a1 / a2 / a3: ızgara kirişi / taşıyıcı kiriş / dikme aralığı (cm); KAT: dikmeli kat sayısı.", 8.5, false, true);
                    w.Bosluk(4);
                    foreach (KiDosemeEleman d in dTip)
                    {
                        KiDosemeSonuc s = d.Sonuc;
                        w.Paragraf("D" + d.TipNo.ToString(Tr) + " — d = " + N(d.TCm, 0) + " cm; p = " + N(a.GammaBeton, 0) + "·" + N(d.TCm / 100.0) + " + " + N(a.GKalip) + " + " + N(a.Q) + " = " + N(s.G + a.Q) + (s.P > s.G + a.Q + 1e-6 ? " → " + N(s.P) : "") + " kN/m²", 9.5, true);
                        w.Tablo(new[] { "ELEMAN", "KESİT", "w (kN/m)", "EĞİLME", "SEHİM", "KESME", "MESNET", "SINIR", "SEÇİLEN", "BELİRLEYEN" }, new List<string[]>
                        {
                            AciklikSatiri("Kalıp yüzeyi → a1", a.Levha.Ad, s.P, s.Izgara),
                            AciklikSatiri("Izgara kirişi → a2", a.Izgara.Ad, s.P * s.A1, s.Tasiyici),
                            AciklikSatiri("Taşıyıcı kiriş → a3", a.Tasiyici.Ad, s.P * s.A2, s.Dikme)
                        }, new double[] { 86, 96, 42, 38, 38, 38, 40, 36, 42, 60 }, (r, c) => c == 8, 8);
                        w.Paragraf("Dikme yükü N = " + N(a.DikmeArtirma) + " · " + N(s.P) + " · " + N(s.A2) + " · " + N(s.A3) + " = " + N(s.NDikme, 1) + " kN " + (s.NDikme <= s.NEm + 1e-6 ? "≤" : ">") + " Nem = " + N(s.NEm, 1) + " kN (" + s.DikmeAd + (s.BagSayisi > 0 ? ", " + s.BagSayisi.ToString(Tr) + " sıra yatay bağ, serbest boy " + N(s.EtkinBoy) + " m" : "") + ").", 9);
                        w.Bosluk(3);
                    }
                }

                var kTip = kat.KirisTipleri.ToList();
                if (kTip.Count > 0)
                {
                    w.Baslik(bolum.ToString(Tr) + ".2 Kiriş kalıbı", 11);
                    var rows = new List<string[]>();
                    var sonuclar = new List<bool>();
                    foreach (KiKirisEleman k in kTip)
                    {
                        KiKirisSonuc s = k.Sonuc;
                        var ayni = kat.Kirisler.Where(x => x.TipNo == k.TipNo).ToList();
                        bool ok = ayni.All(x => x.Sonuc.Yeterli);
                        sonuclar.Add(ok);
                        rows.Add(new[]
                        {
                            "K" + k.TipNo.ToString(Tr), ayni.Count.ToString(Tr), N(k.BCm, 0) + "/" + N(k.HCm, 0), N(k.HM), N(s.P), Cm(s.TabanIzgara.Secilen), N(s.IzgaraOran),
                            Cm(s.Dikme.Secilen), Dikme(a, s.Kule, s.BagSayisi), N(s.NDikme, 1), N(s.NEm, 1), N(s.PYan, 1), Cm(s.YanDikey.Secilen),
                            s.GergiSira > 0 ? s.GergiSira.ToString(Tr) + " / " + Cm(s.GergiAralik) : "—", ok ? "SAĞLANIYOR" : "SAĞLANMIYOR"
                        });
                    }
                    w.Tablo(new[] { "TİP", "ADET", "b/h", "H (m)", "p", "ENİNE", "ORAN", "DİKME", "DİKME TİPİ", "N", "Nem", "P yan", "YAN", "GERGİ", "SONUÇ" }, rows,
                        new double[] { 24, 26, 36, 30, 30, 30, 30, 32, 72, 28, 28, 30, 26, 36, 58 }, (r, c) => c == 14 && !sonuclar[r], 7.5);
                    w.Paragraf("p: kiriş tabanı düşey yükü (kN/m²); ENİNE: enine ızgara aralığı (cm); ORAN: enine ızgara kullanım oranı (≤ 1); DİKME: çift dikme aralığı (cm); N / Nem: dikme yükü / emniyetli yük (kN); P yan: yan kalıp basıncı (kN/m²); YAN: yan dikey kiriş aralığı (cm); GERGİ: sıra / aralık (cm).", 8.5, false, true);
                    w.Bosluk(4);
                }

                var sTip = kat.KolonTipleri.ToList();
                if (sTip.Count > 0)
                {
                    w.Baslik(bolum.ToString(Tr) + ".3 Kolon ve perde kalıbı", 11);
                    var rows = new List<string[]>();
                    var sonuclar = new List<bool>();
                    foreach (KiKolonEleman k in sTip)
                    {
                        KiKolonSonuc s = k.Sonuc;
                        var ayni = kat.Kolonlar.Where(x => x.TipNo == k.TipNo && x.Perde == k.Perde).ToList();
                        bool ok = ayni.All(x => x.Sonuc.Yeterli);
                        sonuclar.Add(ok);
                        rows.Add(new[]
                        {
                            (k.Perde ? "P" : "S") + k.TipNo.ToString(Tr), ayni.Count.ToString(Tr), N(k.BCm, 0) + "/" + N(k.HCm, 0), N(k.YukseklikM), N(s.PFormul, 1), N(s.PHidro, 1), N(s.PMaks, 1),
                            Cm(s.Dikey.Secilen), Cm(s.Kusak.Secilen), s.KusakAdet.ToString(Tr), Cm(s.Gergi.Secilen), N(s.NGergi, 1), N(s.GergiNEmKullanilan, 1),
                            N(s.NPayanda, 1), N(s.NPayandaEm, 1), ok ? "SAĞLANIYOR" : "SAĞLANMIYOR"
                        });
                    }
                    w.Tablo(new[] { "TİP", "ADET", "KESİT", "H (m)", "P1", "P2", "P", "DİKEY", "KUŞAK", "ADET", "GERGİ", "N", "Nem", "Np", "Np,em", "SONUÇ" }, rows,
                        new double[] { 24, 24, 42, 28, 28, 30, 28, 30, 32, 26, 30, 28, 28, 26, 30, 60 }, (r, c) => c == 15 && !sonuclar[r], 7.5);
                    w.Paragraf("P1 = 8,5 + 950·R/(T+18); P2 = γ·H; P = min(P1, P2) (kN/m²). DİKEY / KUŞAK / GERGİ: dikey kiriş, kuşak ve gergi aralığı (cm); ADET: kuşak sırası; N / Nem: gergi kuvveti / emniyetli kuvvet (kN); Np / Np,em: payanda kuvveti / emniyetli kuvvet (kN).", 8.5, false, true);
                }

                var uy = kat.Dosemeler.SelectMany(d => d.Sonuc.Uyarilar).Concat(kat.Kirisler.SelectMany(d => d.Sonuc.Uyarilar))
                    .Concat(kat.Kolonlar.SelectMany(d => d.Sonuc.Uyarilar)).Distinct().ToList();
                if (uy.Count > 0)
                {
                    w.Bosluk(4);
                    w.Paragraf("Uyarılar:", 10, true);
                    foreach (string u in uy) w.Paragraf("• " + u, 10, false, false, 10, true, Renk.F(Renk.Uygunsuz));
                }
                double alan = kat.Dosemeler.Where(d => !d.Merdiven).Sum(d => d.AlanM2);
                w.Bosluk(4);
                w.Paragraf("Yaklaşık malzeme: döşeme kalıp alanı " + N(alan, 1) + " m²; döşeme dikmesi " + kat.DosemeDikmeAdet.ToString(Tr) + " adet; kiriş altı dikmesi " + kat.KirisDikmeAdet.ToString(Tr) + " adet; taşıyıcı kiriş " + N(kat.Dosemeler.Sum(d => d.TasiyiciBoyM), 0) + " m.", 9.5);
                bolum++;
            }

            // ---------------- Uygulama ve söküm ----------------
            w.YeniSayfa();
            w.Baslik(bolum.ToString(Tr) + ". UYGULAMA VE SÖKÜM KURALLARI");
            foreach (string s in new[]
            {
                "Raporda ve paftada verilen aralıklar en büyük değerlerdir; uygulamada küçültülebilir, büyütülemez.",
                "Dikmeler şakülünde, eksiz ve sağlam zemine taban plakası ya da kalas üzerine oturtulur. Zemine basan dikmelerin altındaki zemin sıkıştırılır, su alması önlenir.",
                a.AhsapDikme ? "Ahşap dikme en az 10x10 cm, eksiz ve kuru olur; altı çift kamayla sıkılır, başı taşıyıcıya çivili kulakla bağlanır. Yatay bağ ve çaprazlar iki yönde konur."
                        : "Teleskopik dikmeler pimi takılı, üç ayakla ya da yatay bağla devrilmeye karşı tutulmuş olur. Kule tipi iskelede çaprazlar eksiksiz takılır.",
                a.Ahsap ? "Kiriş ve levha ekleri bir mesnedin (dikmenin) üzerine getirilir." : "Kiriş ve levha ekleri bir mesnedin üzerine getirilir; H20 kirişlerde bindirme boyu en az 15 cm'dir.",
                "Beton tabakalar halinde ve hesapta esas alınan döküm hızını (" + N(a.DokumHizi, 1) + " m/saat) aşmadan dökülür; kalıp üzerine malzeme yığılmaz.",
                "Döküm sırasında kalıp ve dikmeler sürekli gözlenir; yedek dikme hazır bulundurulur.",
                "Dikmeli kat sayısı 1'den büyük verilen döşemelerde alt kat(lar)ın dikmeleri döküm bitene kadar sökülmez.",
                "En erken söküm süreleri: kolon ve perde yan kalıbı 1 gün, döşeme kalıbı 7 gün, kiriş kalıbı 14 gün. Söküm sonrası açıklık ortasında emniyet dikmesi bırakılır.",
                "Söküm süresi hava sıcaklığına ve beton dayanım gelişimine göre şantiye şefi ve yapı denetim kuruluşunca uzatılır; kısaltılamaz.",
                "Çalışmalar 6331 sayılı Kanun ve Yapı İşlerinde İş Sağlığı ve Güvenliği Yönetmeliği'ne uygun yürütülür."
            }) w.Paragraf("• " + s, 10.5, false, false, 10);

            if (p.Uyarilar.Count > 0)
            {
                bolum++;
                w.Baslik(bolum.ToString(Tr) + ". UYARILAR");
                foreach (string u in p.Uyarilar.Distinct()) w.Paragraf("• " + u, 10, false, false, 10, true, Renk.F(Renk.Uygunsuz));
            }
            w.Bosluk(10);
            w.Sonuc(tamam ? "SONUÇ: Kalıp ve kalıp iskelesi verilen aralıklarla yeterlidir." : "SONUÇ: Yetersiz elemanlar düzeltilmelidir.", tamam);

            w.Kaydet(yol);
        }
    }
}
#endif
