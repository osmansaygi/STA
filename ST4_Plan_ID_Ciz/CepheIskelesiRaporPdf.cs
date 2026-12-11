#if AUTOCAD2027
// CEPHEISKELESI hesap raporu (PDF): iskele geometrisi, kesitler, TS EN 12811-1 yükleri, 3B çubuk model, TS 648 kontrolleri,
// ankraj, metraj ve uygulama notları. Şekiller: plan, kesit, 3B model, rüzgâr profili, yükleme, kullanım oranları.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using GesRaporu;
using NetTopologySuite.Geometries;
using PdfSharp.Drawing;

namespace ST4PlanIdCiz
{
    internal static class CepheIskelesiRaporPdf
    {
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        private static string N(double x, int d = 2) => double.IsNaN(x) || double.IsInfinity(x) ? "—" : x.ToString("N" + d, Tr);

        private static readonly XColor CDikme = XColor.FromArgb(38, 99, 184), CYatay = XColor.FromArgb(120, 130, 145), CCapraz = XColor.FromArgb(226, 122, 36),
            CAnkraj = XColor.FromArgb(30, 140, 70), CBina = XColor.FromArgb(206, 208, 212), CPlatform = XColor.FromArgb(214, 168, 108), CRuzgar = XColor.FromArgb(90, 160, 215);
        private static XPen Kalem(XColor c, double w) => new XPen(c, w);

        private static void LogoHazirla()
        {
            try
            {
                string yol = Path.Combine(Path.GetTempPath(), "ST4_Plan_ID_Ciz", "beykent.png");
                if (!File.Exists(yol))
                {
                    using (Stream s = typeof(CepheIskelesiRaporPdf).Assembly.GetManifestResourceStream("ST4PlanIdCiz.beykent.png"))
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

        private static int _sekilNo;
        private static void Sekil(PdfYazici w, double h, string altyazi, Action<XGraphics, XRect> ciz)
        {
            w.Yer(h + 24);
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
            Yaz(g, metin, (x1 + x2) / 2, y - 2.5, 7, Renk.Koyu, XStringFormats.BaseLineCenter);
        }

        private static void OlcuDusey(XGraphics g, double x, double y1, double y2, string metin)
        {
            var p = Kalem(Renk.Gri, 0.5);
            g.DrawLine(p, x, y1, x, y2);
            g.DrawLine(p, x - 3, y1, x + 3, y1); g.DrawLine(p, x - 3, y2, x + 3, y2);
            var st = g.Save();
            g.TranslateTransform(x - 3, (y1 + y2) / 2); g.RotateTransform(-90);
            Yaz(g, metin, 0, 0, 7, Renk.Koyu, XStringFormats.BaseLineCenter);
            g.Restore(st);
        }

        private static void Ok(XGraphics g, double x1, double y1, double x2, double y2, XColor c, double w = 0.9)
        {
            g.DrawLine(Kalem(c, w), x1, y1, x2, y2);
            double dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy);
            if (l < 1e-6) return;
            dx /= l; dy /= l;
            g.DrawPolygon(Renk.F(c), new[] { new XPoint(x2, y2), new XPoint(x2 - dx * 5 - dy * 2, y2 - dy * 5 + dx * 2), new XPoint(x2 - dx * 5 + dy * 2, y2 - dy * 5 - dx * 2) }, XFillMode.Winding);
        }

        private static void Lejant(XGraphics g, double x, double y, params (XColor c, string ad)[] k)
        {
            foreach (var (c, ad) in k)
            {
                g.DrawLine(Kalem(c, 2.2), x, y - 2.5, x + 14, y - 2.5);
                Yaz(g, ad, x + 18, y, 7.5, Renk.Koyu);
                x += 26 + ad.Length * 4.1;
            }
        }

        // ---------------- Şekiller ----------------
        /// <summary>Hesap modelinin aksonometrik görünüşü: dikme, yatay, çapraz, ankraj ve mesnetler.</summary>
        private static void SekilModel(XGraphics g, XRect r, CiHesapSonuc h)
        {
            double ca = Math.Cos(Math.PI / 6), sa = Math.Sin(Math.PI / 6);
            (double x, double y) Iz(CiDugum d) => (d.X + d.Y * 1.6 * ca, d.Z + d.Y * 1.6 * sa);
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (CiDugum d in h.Dugumler) { var p = Iz(d); minX = Math.Min(minX, p.x); maxX = Math.Max(maxX, p.x); minY = Math.Min(minY, p.y); maxY = Math.Max(maxY, p.y); }
            double k = Math.Min((r.Width - 50) / (maxX - minX), (r.Height - 46) / (maxY - minY));
            double x0 = r.X + (r.Width - (maxX - minX) * k) / 2 - minX * k, y0 = r.Bottom - 22 + minY * k;
            XPoint P(CiDugum d) { var p = Iz(d); return new XPoint(x0 + p.x * k, y0 - p.y * k); }
            foreach (CiElemanTuru t in new[] { CiElemanTuru.Boyuna, CiElemanTuru.Enine, CiElemanTuru.Capraz, CiElemanTuru.Dikme })
                foreach (CiEleman e in h.Elemanlar.Where(q => q.Tur == t))
                {
                    XColor c = t == CiElemanTuru.Dikme ? CDikme : t == CiElemanTuru.Capraz ? CCapraz : CYatay;
                    g.DrawLine(Kalem(c, t == CiElemanTuru.Dikme ? 1.3 : t == CiElemanTuru.Capraz ? 1.0 : 0.7), P(h.Dugumler[e.I]), P(h.Dugumler[e.J]));
                }
            foreach (CiDugum d in h.Dugumler)
            {
                XPoint p = P(d);
                if (d.Tutulu[2]) g.DrawPolygon(Renk.F(Renk.Koyu), new[] { p, new XPoint(p.X - 3.5, p.Y + 6), new XPoint(p.X + 3.5, p.Y + 6) }, XFillMode.Winding);
                else if (d.Tutulu[1]) { g.DrawLine(Kalem(CAnkraj, 0.9), p.X, p.Y, p.X - 7 * ca, p.Y + 7 * sa); g.DrawEllipse(Renk.F(CAnkraj), p.X - 7 * ca - 1.6, p.Y + 7 * sa - 1.6, 3.2, 3.2); }
            }
            Lejant(g, r.X + 4, r.Y + 8, (CDikme, "Dikme " + h.Set.Dikme.Ad), (CYatay, "Yatay / çerçeve"), (CCapraz, "Çapraz " + h.Set.Capraz.Ad), (CAnkraj, "Ankraj"));
        }

        /// <summary>Enine kesit şeması: bina cephesi, iskele, platformlar, korkuluk, ankrajlar; ölçüler.</summary>
        private static void SekilKesit(XGraphics g, XRect r, CepheIskelesiProje pr, bool yukler)
        {
            int nk = pr.KatAdedi;
            double d = pr.KesitMesafeCm, gen = pr.Plan.Ayar.GenCm, ust = pr.UstCm;
            double genCm = 120 + d + gen + (yukler ? 260 : 170);
            double k = Math.Min((r.Width - 30) / genCm, (r.Height - 40) / (ust + 40));
            double xB = r.X + (r.Width - genCm * k) / 2 + 120 * k, yZ = r.Bottom - 20;
            double X(double cm) => xB + cm * k;
            double Y(double cm) => yZ - cm * k;
            double binaUst = Math.Max(ust - 60, (pr.UstKotM - pr.ZeminKotM) * 100.0);
            g.DrawRectangle(Renk.F(CBina), X(-25), Y(binaUst), 25 * k, binaUst * k);
            foreach (CiKatBilgi kt in pr.Katlar)
            {
                double z = (kt.KotM - pr.ZeminKotM) * 100.0;
                if (z < 20 || z > binaUst + 1) continue;
                g.DrawRectangle(Renk.F(CBina), X(-120), Y(z), 95 * k, Math.Max(1.2, 15 * k));
            }
            g.DrawLine(Kalem(Renk.Koyu, 0.8), X(-125), yZ, X(d + gen + 60), yZ);
            foreach (double x in new[] { d, d + gen }) g.DrawLine(Kalem(CDikme, 1.4), X(x), Y(pr.Ayar.AyarMiliCm * 0), X(x), Y(ust));
            for (int i = 0; i < nk; i++)
            {
                double z = pr.PlatformCm(i);
                g.DrawRectangle(Renk.F(CPlatform), X(d), Y(z + 6), gen * k, Math.Max(1.3, 6 * k));
                g.DrawLine(Kalem(CYatay, 0.8), X(d), Y(z), X(d + gen), Y(z));
                g.DrawEllipse(Renk.F(CYatay), X(d + gen) - 1.3, Y(z + 50) - 1.3, 2.6, 2.6); g.DrawEllipse(Renk.F(CYatay), X(d + gen) - 1.3, Y(z + 100) - 1.3, 2.6, 2.6);
            }
            foreach (double za in pr.AnkrajCm) { g.DrawLine(Kalem(CAnkraj, 1.0), X(0), Y(za), X(d), Y(za)); g.DrawEllipse(Renk.F(CAnkraj), X(0) - 1.6, Y(za) - 1.6, 3.2, 3.2); }
            if (yukler)
            {
                // servis yükü: üst kat %100, altı %50; rüzgâr okları
                double zt = pr.PlatformCm(nk - 1);
                for (int j = 0; j <= 4; j++) Ok(g, X(d + gen * j / 4.0), Y(zt + 6) - 16, X(d + gen * j / 4.0), Y(zt + 6) - 1, Renk.Uygunsuz, 0.7);
                Yaz(g, "q = " + N(pr.Ayar.ServisYukKnM2) + " kN/m² (%100)", X(d + gen) + 34, Y(zt + 6) - 8, 7, Renk.Uygunsuz);
                if (nk >= 2)
                {
                    double z2 = pr.PlatformCm(nk - 2);
                    for (int j = 0; j <= 4; j++) Ok(g, X(d + gen * j / 4.0), Y(z2 + 6) - 9, X(d + gen * j / 4.0), Y(z2 + 6) - 1, Renk.Uygunsuz, 0.6);
                    Yaz(g, "%50", X(d + gen) + 34, Y(z2 + 6) - 3, 7, Renk.Uygunsuz);
                }
                for (int i = 0; i < nk; i++)
                {
                    double z = pr.PlatformCm(i), boy = 10 + 16.0 * (i + 1) / nk;
                    Ok(g, X(d + gen) + 30, Y(z + 40), X(d + gen) + 30 - boy, Y(z + 40), CRuzgar, 0.8);
                }
                Yaz(g, "Rüzgâr (yükseklikle artar)", X(d + gen) + 34, Y(pr.PlatformCm(nk / 2) + 60), 7, CRuzgar);
                Yaz(g, "Ankraj: çekme / basınç", X(-118), Y(pr.PlatformCm(Math.Min(1, nk - 1)) + 30), 7, CAnkraj);
            }
            else
            {
                OlcuYatay(g, X(0), X(d), yZ + 11, N(d, 0));
                OlcuYatay(g, X(d), X(d + gen), yZ + 11, N(gen, 0));
                double ox = X(d + gen) + 26;
                OlcuDusey(g, ox, Y(pr.PlatformCm(0)), yZ, N(pr.PlatformCm(0), 0));
                if (nk >= 2) OlcuDusey(g, ox, Y(pr.PlatformCm(1)), Y(pr.PlatformCm(0)), N(pr.Ayar.KatYukM * 100, 0));
                OlcuDusey(g, ox + 22, Y(ust), yZ, N(ust, 0) + " cm");
                Yaz(g, pr.KotYazi(ust), ox + 30, Y(ust) + 3, 7, Renk.Koyu);
                Yaz(g, pr.KotYazi(0), ox + 30, yZ - 2, 7, Renk.Koyu);
                Lejant(g, r.X + 4, r.Y + 8, (CDikme, "Dikme"), (CPlatform, "Platform"), (CAnkraj, "Ankraj"), (CBina, "Bina"));
            }
        }

        /// <summary>İskele yerleşim planı: bina, iskele bandı, dikmeler, ankrajlar.</summary>
        private static void SekilPlan(XGraphics g, XRect r, CepheIskelesiProje pr)
        {
            CiPlan p = pr.Plan;
            Envelope e = p.Bina.EnvelopeInternal.Copy();
            e.ExpandBy(140);
            double k = Math.Min(r.Width / e.Width, (r.Height - 14) / e.Height);
            double x0 = r.X + (r.Width - e.Width * k) / 2, y0 = r.Y + 14 + (r.Height - 14 - e.Height * k) / 2;
            XPoint P(Coordinate c) => new XPoint(x0 + (c.X - e.MinX) * k, y0 + (e.MaxY - c.Y) * k);
            void Cokgen(Geometry geo, XBrush f, XPen pen)
            {
                for (int i = 0; i < geo.NumGeometries; i++)
                {
                    if (!(geo.GetGeometryN(i) is Polygon pg)) continue;
                    var yol = new XGraphicsPath { FillMode = XFillMode.Alternate };
                    yol.AddPolygon(pg.ExteriorRing.Coordinates.Select(P).ToArray());
                    foreach (LineString hr in pg.InteriorRings) yol.AddPolygon(hr.Coordinates.Select(P).ToArray());
                    if (f != null) g.DrawPath(pen, f, yol); else g.DrawPath(pen, yol);
                }
            }
            Cokgen(p.Bina, Renk.F(XColor.FromArgb(232, 234, 238)), Kalem(XColor.FromArgb(150, 155, 165), 0.5));
            foreach (CiYatay y in p.Yataylar) g.DrawLine(Kalem(y.Tur == 2 ? CYatay : CDikme, y.Tur == 2 ? 0.35 : 0.7), P(y.A), P(y.B));
            foreach (var a in p.AktifAnkrajlar(pr.Hesap.AnkrajAtlamali)) g.DrawLine(Kalem(CAnkraj, 0.6), P(a.Dikme), P(a.Bina));
            double rr = Math.Max(0.7, Math.Min(1.6, 9 * k));
            foreach (Coordinate d in p.Dikmeler) { XPoint q = P(d); g.DrawEllipse(Renk.F(Renk.Lacivert), q.X - rr, q.Y - rr, 2 * rr, 2 * rr); }
            Lejant(g, r.X + 4, r.Y + 8, (CDikme, "İskele (boyuna)"), (CYatay, "Enine"), (CAnkraj, "Ankraj"));
        }

        /// <summary>Rüzgâr: kat kat servis dışı hız basıncı ve cepheye dik kuvvet.</summary>
        private static void SekilRuzgar(XGraphics g, XRect r, CiHesapSonuc h)
        {
            var st = h.Ruzgar.OrderBy(q => q.Kat).ToList();
            if (st.Count == 0) return;
            double sol = r.X + 46, alt = r.Bottom - 22, ustY = r.Y + 16, orta = r.X + r.Width * 0.52;
            double sh = (alt - ustY) / st.Count;
            double qMaks = st.Max(q => q.Qd), fMaks = st.Max(q => Math.Max(q.FdDik, q.FsDik));
            double w1 = orta - sol - 60, w2 = r.Right - orta - 60;
            Yaz(g, "Hız basıncı q (kN/m²)", sol, r.Y + 8, 7.5, Renk.Koyu, null, true);
            Yaz(g, "Cepheye dik kat kuvveti F (kN)", orta + 10, r.Y + 8, 7.5, Renk.Koyu, null, true);
            for (int i = 0; i < st.Count; i++)
            {
                CiRuzgarSatiri s = st[i];
                double y = alt - (i + 1) * sh + sh * 0.18, bh = sh * 0.64;
                Yaz(g, s.Kat.ToString(Tr) + ". kat", r.X + 2, y + bh * 0.72, 7, Renk.Gri);
                g.DrawRectangle(Renk.F(CRuzgar), sol, y, w1 * s.Qd / qMaks, bh * 0.55);
                g.DrawRectangle(Renk.F(XColor.FromArgb(180, 205, 230)), sol, y + bh * 0.55, w1 * s.Qs / qMaks, bh * 0.45);
                Yaz(g, N(s.Qd), sol + w1 * s.Qd / qMaks + 3, y + bh * 0.5, 6.5, Renk.Koyu);
                g.DrawRectangle(Renk.F(CCapraz), orta + 10, y, w2 * s.FdDik / fMaks, bh * 0.55);
                g.DrawRectangle(Renk.F(XColor.FromArgb(244, 200, 160)), orta + 10, y + bh * 0.55, w2 * s.FsDik / fMaks, bh * 0.45);
                Yaz(g, N(s.FdDik) + " / " + N(s.FsDik), orta + 10 + w2 * Math.Max(s.FdDik, s.FsDik) / fMaks + 3, y + bh * 0.62, 6.5, Renk.Koyu);
            }
            g.DrawLine(Kalem(Renk.Koyu, 0.7), sol, ustY, sol, alt); g.DrawLine(Kalem(Renk.Koyu, 0.7), orta + 10, ustY, orta + 10, alt);
            Yaz(g, "koyu: servis dışı (en büyük rüzgâr)   •   açık: servis (çalışma) rüzgârı", r.X + 2, r.Bottom - 4, 7, Renk.Gri);
        }

        /// <summary>Eleman gruplarının en büyük kullanım oranı (1,00 sınır çizgisiyle).</summary>
        private static void SekilOran(XGraphics g, XRect r, List<(string ad, double oran)> gr)
        {
            double sol = r.X + 150, sag = r.Right - 46, w = sag - sol;
            double maks = Math.Max(1.15, gr.Max(q => q.oran) * 1.08);
            double sh = (r.Height - 26) / gr.Count;
            for (int i = 0; i < gr.Count; i++)
            {
                double y = r.Y + 8 + i * sh + sh * 0.2, bh = sh * 0.6, o = gr[i].oran;
                XColor c = o < 0.8 ? Renk.Uygun : o < 1.0 ? Renk.Turuncu : Renk.Uygunsuz;
                Yaz(g, gr[i].ad, r.X + 4, y + bh * 0.72, 8, Renk.Koyu);
                g.DrawRectangle(Renk.F(XColor.FromArgb(238, 240, 244)), sol, y, w, bh);
                g.DrawRectangle(Renk.F(c), sol, y, w * Math.Min(o, maks) / maks, bh);
                Yaz(g, N(o), sol + w * Math.Min(o, maks) / maks + 4, y + bh * 0.72, 8, Renk.Koyu, null, true);
            }
            double xs = sol + w / maks;
            g.DrawLine(new XPen(Renk.Uygunsuz, 0.9) { DashStyle = XDashStyle.Dash }, xs, r.Y + 4, xs, r.Bottom - 16);
            Yaz(g, "sınır 1,00", xs, r.Bottom - 5, 7, Renk.Uygunsuz, XStringFormats.BaseLineCenter);
        }

        /// <summary>Kat kat en büyük dikme basınç kuvveti.</summary>
        private static void SekilDikme(XGraphics g, XRect r, CiHesapSonuc h)
        {
            var kat = new SortedDictionary<int, double>();
            var ad = h.Elemanlar.Where(e => e.Tur == CiElemanTuru.Dikme).ToDictionary(e => e.Ad, e => (int)Math.Round(h.Dugumler[e.I].Z / (h.Ayar.KatYukM * 1000)) + 1);
            foreach (CiKontrolSatiri s in h.Burkulma)
                if (ad.TryGetValue(s.Eleman, out int k)) kat[k] = Math.Max(kat.TryGetValue(k, out double v) ? v : 0, -s.N);
            if (kat.Count == 0) return;
            double sol = r.X + 46, alt = r.Bottom - 8, ustY = r.Y + 16, w = r.Width - 110, maks = kat.Values.Max();
            double sh = (alt - ustY) / kat.Count;
            Yaz(g, "Dikme en büyük basınç kuvveti N (kN) — iskele katı", sol, r.Y + 8, 7.5, Renk.Koyu, null, true);
            int i = 0;
            foreach (var kv in kat)
            {
                double y = alt - (i + 1) * sh + sh * 0.2, bh = sh * 0.6;
                Yaz(g, kv.Key.ToString(Tr) + ". kat", r.X + 2, y + bh * 0.72, 7, Renk.Gri);
                g.DrawRectangle(Renk.F(CDikme), sol, y, w * kv.Value / maks, bh);
                Yaz(g, N(kv.Value), sol + w * kv.Value / maks + 3, y + bh * 0.72, 7, Renk.Koyu);
                i++;
            }
        }

        private static double GrupOran(CiHesapSonuc h, string anahtar)
        {
            double o = 0;
            foreach (CiKontrolSatiri s in h.Burkulma) if (s.Eleman.Contains(anahtar)) o = Math.Max(o, s.Oran / s.Sinir);
            foreach (CiKontrolSatiri s in h.Cekme.Concat(h.Egilme).Concat(h.Kesme)) if (s.Eleman.Contains(anahtar) && s.SigEm > 0) o = Math.Max(o, s.Sig / s.SigEm);
            return o;
        }

        // ---------------- Rapor ----------------
        public static void Uret(string yol, CepheIskelesiProje pr)
        {
            LogoHazirla();
            _sekilNo = 0;
            CiHesapSonuc h = pr.Hesap; CiAyar a = pr.Ayar; CiKesitSeti ks = h.Set; CiPlan pl = pr.Plan;
            string st4Ad = Path.GetFileName(pr.St4Path ?? "");
            int nk = pr.KatAdedi;
            const int EnCok = 30;

            var w = new PdfYazici
            {
                ProjeAdi = "CEPHE İŞ İSKELESİ HESAP RAPORU",
                AltBaslik = st4Ad,
                Firma = "BEYKENT PROJE MÜHENDİSLİK",
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = ""
            };

            // ---------------- Kapak ----------------
            w.YeniSayfa();
            w.Bosluk(36);
            w.Ortali("CEPHE İŞ İSKELESİ", 22);
            w.Ortali("HESAP RAPORU", 22);
            w.Bosluk(12);
            w.Ortali("Flanşlı (modüler) çelik boru iskele — " + ks.Ad + " kesit takımı", 13);
            w.Ortali("Proje dosyası: " + st4Ad + (string.IsNullOrEmpty(pr.KatAdi) ? "" : "   •   Esas alınan kat: " + pr.KatAdi), 11, false);
            w.Ortali("Tarih: " + w.Tarih, 11, false);
            w.Bosluk(10);
            w.Yer(330);
            w.Cizim(320, (g, r) => { try { SekilModel(g, new XRect(r.X + 20, r.Y, r.Width - 40, r.Height), h); } catch { } });
            w.Bosluk(10);
            w.Kutucuklar(new List<(string, string, XColor?)>
            {
                (N(pr.UstCm / 100.0) + " m", "İSKELE YÜKSEKLİĞİ", null),
                (nk.ToString(Tr), "PLATFORM KATI", null),
                (ks.Dikme.Ad, "DİKME KESİTİ", null),
                (N(h.MaksOran), "EN BÜYÜK KULLANIM", h.Yeterli ? Renk.Uygun : Renk.Uygunsuz)
            });
            w.Sonuc(h.Yeterli
                ? "Raporda verilen kesit ve aralıklarla kurulan cephe iskelesi; burkulma, çekme, eğilme, kesme, narinlik ve ankraj koşullarının tamamını sağlamaktadır."
                : "Bazı elemanlarda koşullar sağlanmamaktadır (ayrıntı: kontrol tabloları ve Sonuç bölümü). İskele bu haliyle kurulmamalı, özel olarak projelendirilmelidir.",
                h.Yeterli);
            w.YeniSayfa();
            w.Baslik("İÇİNDEKİLER", 12);
            w.IcindekilerYeri(250);

            // ---------------- 1 ----------------
            w.Baslik("1. AMAÇ VE KAPSAM");
            w.Paragraf("Bu rapor, " + st4Ad + " projesi için hazırlanan cephe iş iskelesinin statik hesabını içerir. İskele; cephe işleri (sıva, mantolama, boya, kaplama vb.) sırasında işçilerin ve malzemenin güvenle taşınması için bina çevresine kurulan, binaya ankrajlı, flanşlı (modüler) çelik boru iskeledir.");
            w.Paragraf("Rapor, aynı adlı iskele projesi paftasıyla birlikte kullanılır. Paftadaki eleman kodları (D: dikme, C: çapraz, Y: yatay eleman) ve yerleşim bu hesaptaki kabullerle aynıdır. Betonun dökümünde kullanılan kalıp iskelesi (dikme sistemi) bu raporun kapsamında değildir.");

            w.Baslik("2. ESAS ALINAN BELGELER");
            foreach (string s in new[]
            {
                "TS EN 12811-1 — Geçici iş donanımları, Bölüm 1: İş iskeleleri — performans gerekleri ve genel tasarım (yük sınıfları, rüzgâr, korkuluk yükleri).",
                "TS EN 12810-1 — Ön yapımlı bileşenlerden oluşan cephe iskeleleri: mamul özellikleri.",
                "TS 648 — Çelik yapıların hesap ve yapım kuralları (emniyet gerilmesi yöntemi; burkulma ve bileşik etki kontrolleri).",
                "TS 498 — Yapı elemanlarının boyutlandırılmasında alınacak yüklerin hesap değerleri.",
                "6331 sayılı İş Sağlığı ve Güvenliği Kanunu; Yapı İşlerinde İş Sağlığı ve Güvenliği Yönetmeliği (Ek-4: iskeleler).",
                "İş Ekipmanlarının Kullanımında Sağlık ve Güvenlik Şartları Yönetmeliği."
            }) w.Paragraf("• " + s, 10.5, false, false, 10);

            // ---------------- 3 ----------------
            w.Baslik("3. İSKELE SİSTEMİ VE GEOMETRİ");
            w.Paragraf("İskele iç dikme hattı, seçilen kat sınırından esas olarak " + N(pl.Ayar.HedefCm, 0) + " cm uzakta geçirilmiştir. Küçük girinti ve çıkıntılar izlenmemiş; bu yerlerde mesafe en az " + N(pl.Ayar.MinCm, 0) + ", en çok " + N(pl.Ayar.MaksCm, 0) + " cm olacak biçimde hat düzleştirilmiş, dilatasyonla ayrılan bloklar tek çevre olarak sarılmıştır. Dikmeler en çok " + N(pl.Ayar.AciklikCm, 0) + " cm arayla dizilmiş, köşelerde " + N(pl.Ayar.GenCm, 0) + " cm'lik köşe hücreleri kurulmuştur.");
            w.Deger("İskele (platform) genişliği", "bs", N(pl.Ayar.GenCm, 0), "cm");
            w.Deger("En büyük dikme açıklığı", "ls", N(pl.Ayar.AciklikCm, 0), "cm");
            w.Deger("Kat (platform) yüksekliği", "hl", N(a.KatYukM * 100, 0), "cm");
            w.Deger("Platform katı sayısı", "n", nk.ToString(Tr), "", "ilk platform zeminden " + N(pr.PlatformCm(0), 0) + " cm");
            w.Deger("İskele üst kotu", "", pr.KotYazi(pr.UstCm), "m", "zemin kotu " + pr.KotYazi(0) + " m, yükseklik " + N(pr.UstCm / 100.0) + " m");
            w.Deger("Hesap yüksekliği", "hs", N(h.Hs), "m", nk.ToString(Tr) + " × " + N(a.KatYukM) + " m");
            w.Deger("İskele çevresi", "", N(pl.CevreM, 1), "m", pl.Dikmeler.Count.ToString(Tr) + " dikme aksı, " + pl.AktifAnkrajlar(h.AnkrajAtlamali).Count.ToString(Tr) + " ankraj aksı");
            w.Deger("Cepheden mesafe (gerçekleşen)", "", double.IsNaN(pl.CepheMinCm) ? "—" : N(pl.CepheMinCm, 0) + " – " + N(pl.CepheMaksCm, 0), "cm");
            w.Deger("Alt ayar mili açıklığı", "", N(a.AyarMiliCm, 0), "cm", "en çok");
            w.Bosluk(6);
            Sekil(w, 250, "İskele yerleşim planı" + (string.IsNullOrEmpty(pr.KatAdi) ? "" : " (" + pr.KatAdi + " sınırına göre)"), (g, r) => SekilPlan(g, r, pr));
            Sekil(w, Math.Min(330, 150 + nk * 22), "İskele enine kesiti (A-A): cepheden mesafe, platformlar, korkuluklar ve ankrajlar", (g, r) => SekilKesit(g, r, pr, false));

            // ---------------- 4 ----------------
            w.Baslik("4. MALZEME VE KESİTLER");
            w.Paragraf("Bütün elemanlar " + a.Malzeme + " çeliğidir (akma dayanımı σa = " + N(a.Fy, 0) + " MPa, elastisite modülü E = " + N(a.E, 0) + " MPa). Emniyet gerilmeleri TS 648'e göre: eğilme ve çekmede σem = 0,6·σa = " + N(0.6 * a.Fy, 0) + " MPa, kaymada τem = σem/√3 = " + N(0.6 * a.Fy / Math.Sqrt(3), 1) + " MPa. Rüzgârlı yüklemelerde emniyet gerilmeleri %15 artırılır.");
            var kes = new List<string[]>();
            void Kes(string gorev, CiKesit k) => kes.Add(new[] { gorev, k.Ad, N(k.A, 0), N(k.IGuclu / 1e4, 2), N(k.WGuclu / 1e3, 2), N(k.IMin, 1), N(k.KgM, 2) });
            Kes("Dikme", ks.Dikme); Kes("Çapraz (diyagonal)", ks.Capraz); Kes("Enine (çerçeve) eleman", ks.UstEnine); Kes("Boyuna eleman", ks.Boyuna); Kes("Korkuluk", ks.Korkuluk);
            w.Tablo(new[] { "GÖREV", "KESİT", "A (mm²)", "I (cm⁴)", "W (cm³)", "i (mm)", "g (kg/m)" }, kes, new double[] { 130, 110, 55, 55, 55, 50, 55 }, null, 9);
            w.Paragraf("Kesit takımı iki tiptir: Tip 1 (dikme P48.3x3.2, çapraz P48.3x2.6, enine RH40x30x2) ve Tip 2 (dikme P60.3x3.2, diğer elemanlar P48.3x3.2). Hesap önce Tip 1 ile yapılır; herhangi bir koşul sağlanmazsa Tip 2'ye geçilir.", 10);
            if (pr.Tip1Denemesi != null && !ReferenceEquals(pr.Tip1Denemesi, h))
                w.Sonuc("Tip 1 kesitleri bu yükseklikte yeterli değildir (en büyük kullanım " + N(pr.Tip1Denemesi.MaksOran) + " — " + pr.Tip1Denemesi.MaksEleman + "). Tip 2 kesitleri kullanılmıştır.", true);
            else
                w.Sonuc("Tip 1 kesitleri bu yükseklik için yeterlidir; Tip 2'ye geçmeye gerek yoktur.", true);

            // ---------------- 5 ----------------
            w.Baslik("5. YÜKLER");
            w.Baslik("5.1. Sabit yükler (G)", 11);
            w.Paragraf("Elemanların öz ağırlığı kesit alanlarından hesaplanır (γ = 7850 kg/m³). Her platform katında metal platform (" + N(a.PlatformKg, 0) + " kg/açıklık) ve tekmelik (" + N(a.TekmelikKg, 0) + " kg/açıklık) ağırlığı enine elemana yayılı yük olarak etkir.", 10.5);
            w.Baslik("5.2. Servis (çalışma) yükü (Q)", 11);
            w.Deger("Yük sınıfı", "", a.YukSinifi.ToString(Tr), "", "TS EN 12811-1 Çizelge 3");
            w.Deger("Düzgün yayılı servis yükü", "q", N(a.ServisYukKnM2), "kN/m²");
            w.Paragraf("Servis yükü en üst çalışma katında %100, bir alt katta %50 alınır (TS EN 12811-1 Madde 6.2.9.2). Yatay çalışma yükü, bir açıklıktaki düşey servis yükünün %2,5'idir ve çalışma katında cepheye paralel (Nx) ve dik (Ny) doğrultuda ayrı ayrı uygulanır: toplam " + N(h.YatayCalismaKn) + " kN.", 10.5);
            w.Baslik("5.3. Rüzgâr yükü (W)", 11);
            w.Paragraf("Rüzgâr kuvveti F = cf · cs · q · A bağıntısıyla hesaplanır. Aerodinamik kuvvet katsayısı cf = " + N(a.Cf, 1) + "; konum katsayısı cepheye dik doğrultuda cs = " + N(a.CsDik) + ", paralel doğrultuda cs = " + N(a.CsPar, 1) + " alınmıştır. Referans alan, iskele cephe alanının doluluk oranıyla (" + N(a.DolulukOrani, 1) + ") çarpımıdır; çalışma katlarında malzeme ve ekipman için ek anma alanı eklenir (servis durumunda 0,40 m, servis dışında 0,20 m yüksekliğinde şerit).", 10.5);
            w.Deger("Servis (çalışma) rüzgârı hız basıncı", "qs", N(a.ServisRuzgarKnM2), "kN/m²", "bu rüzgârın üstünde çalışma durdurulur");
            w.Deger("Servis dışı rüzgâr hız basıncı", "q(z)", N(a.RuzgarTabanKnM2) + " + " + N(a.RuzgarArtisKnM2M, 5) + "·z", "kN/m²", "z: zeminden yükseklik (m)");
            w.Deger("Referans alan (dik / paralel)", "A", N(h.ARefDik) + " / " + N(h.ARefPar), "m²", h.Aciklik.ToString(Tr) + " açıklıklı tipik şerit");
            w.Bosluk(4);
            var rz = h.Ruzgar.Select(s => new[] { s.Kat.ToString(Tr), N(s.Qs), N(s.FsDik), N(s.FsPar), N(s.Qd), N(s.FdDik), N(s.FdPar) }).ToList();
            w.Tablo(new[] { "KAT", "q (kN/m²)", "F dik (kN)", "F par. (kN)", "q (kN/m²)", "F dik (kN)", "F par. (kN)" }, rz, new double[] { 50, 70, 70, 70, 70, 70, 70 }, null, 9,
                new[] { "", "SERVİS RÜZGÂRI (Ws)                    SERVİS DIŞI RÜZGÂR (W)" });
            Sekil(w, Math.Min(260, 70 + nk * 16), "Rüzgâr hız basıncı ve cepheye dik kat kuvvetleri", (g, r) => SekilRuzgar(g, r, h));
            Sekil(w, Math.Min(320, 150 + nk * 20), "Yükleme şeması: servis yükü (üst kat %100, altı %50), rüzgâr ve ankraj tepkileri", (g, r) => SekilKesit(g, r, pr, true));

            // ---------------- 6 ----------------
            w.Baslik("6. HESAP MODELİ VE YÜK BİRLEŞİMLERİ");
            w.Paragraf("İskelenin " + h.Aciklik.ToString(Tr) + " açıklıklı, " + nk.ToString(Tr) + " katlı tipik bir şeridi üç boyutlu çubuk sistem olarak çözülmüştür (doğrusal elastik, rijitlik yöntemi). Dikmeler boydan boya sürekli; enine (çerçeve) elemanlar dikmelere rijit, boyuna elemanlar ve çaprazlar mafsallı bağlıdır. Dikme tabanları ötelenmeye karşı tutulu, dönmeye serbesttir. " + (h.AnkrajAtlamali ? "Cephe tarafındaki dikmeler her katta, kat seviyesinin 10 cm altında, birer dikme atlamalı olarak binaya ankrajlıdır (cephe uçlarındaki dikmeler hep ankrajlı). Modelde yalnız bu düğümler tutuludur;" : "Cephe tarafındaki dikmeler her katta, kat seviyesinin 10 cm altında binaya ankrajlıdır;") + " ankraj, cepheye dik ve paralel ötelenmeyi önler. Çaprazlar dış yüzde ilk ve son açıklıkta ve arada her beş açıklıkta bir, zikzak düzende yer alır. Metal platformların yatay düzlemdeki diyafram etkisi, her açıklıkta platform düzleminde eşdeğer bir köşegen çubukla modele katılmıştır; ankrajsız düğümlerin cepheye dik yükü bu yolla komşu ankrajlara aktarılır.");
            Sekil(w, Math.Min(330, 170 + nk * 14), "Üç boyutlu hesap modeli (" + h.Dugumler.Count.ToString(Tr) + " düğüm, " + h.Elemanlar.Count.ToString(Tr) + " eleman)", (g, r) => SekilModel(g, r, h));
            w.Tablo(new[] { "BİRLEŞİM", "İÇERİK", "EMNİYET GERİLMESİ" }, new List<string[]>
            {
                new[] { "G + Q", "Sabit + servis yükü", "σem" },
                new[] { "G + Q ± Nx, G + Q ± Ny", "… + yatay çalışma yükü (paralel / dik)", "σem" },
                new[] { "G + Q ± Wsx, G + Q ± Wsy", "… + servis rüzgârı (paralel / dik)", "1,15·σem" },
                new[] { "G + Q ± Wx, G + Q ± Wy", "… + servis dışı rüzgâr (paralel / dik)", "1,15·σem" }
            }, new double[] { 150, 230, 110 }, null, 9);
            w.Paragraf("Her eleman için bütün birleşimler taranır; tablolarda en elverişsiz birleşimin sonucu verilir. Servis dışı rüzgârda servis yükünün de bulunduğu kabulü güvenli taraftadır.", 10);

            // ---------------- 7 ----------------
            w.Baslik("7. KESİT KONTROLLERİ");
            w.Yer(190);
            w.Baslik("7.1. Basınç + eğilme (burkulma) kontrolü", 11);
            w.Paragraf("Basınç altındaki elemanlarda TS 648 bileşik etki koşulları aranır: σeb/σbem + Cm·σb / [(1 − σeb/σ'e)·σB] ≤ 1,0 ve σeb/(0,6·σa) + σb/σB ≤ 1,0. Burkulma emniyet gerilmesi σbem narinliğe (λ = L/i) göre hesaplanır; narinlik 250'yi aşamaz. Rüzgârlı birleşimlerde sınır 1,15'tir.", 10.5);
            var bur = h.Burkulma.OrderByDescending(s => s.Oran / s.Sinir).ToList();
            w.Tablo(new[] { "ELEMAN", "BİRLEŞİM", "N (kN)", "M (kNm)", "σeb", "σbem", "σb", "λ", "ORAN", "SINIR", "SONUÇ" },
                bur.Take(EnCok).Select(s => new[] { s.Eleman, s.Komb, N(s.N), N(Math.Sqrt(s.Mx * s.Mx + s.My * s.My) / 1000.0, 3), N(s.SigEb, 1), N(s.SigBem, 1), N(s.SigBx + s.SigBy, 1), N(s.Lambda, 0), N(s.Oran), N(s.Sinir), s.Uygun ? "UYGUN" : "YETERSİZ" }).ToList(),
                new double[] { 112, 54, 38, 40, 32, 34, 32, 26, 34, 32, 56 }, (i, c) => c == 10 && !bur[i].Uygun, 8);
            if (bur.Count > EnCok) w.Paragraf("Basınç alan " + bur.Count.ToString(Tr) + " elemandan en elverişsiz " + EnCok.ToString(Tr) + " tanesi gösterilmiştir; diğerlerinin oranı daha küçüktür.", 9.5, false, true);
            Sekil(w, Math.Min(240, 60 + nk * 15), "Dikmelerde en büyük basınç kuvvetinin iskele katlarına dağılımı", (g, r) => SekilDikme(g, r, h));

            w.Yer(190);
            w.Baslik("7.2. Çekme kontrolü", 11);
            var cek = h.Cekme.OrderByDescending(s => s.Sig / s.SigEm).ToList();
            w.Tablo(new[] { "ELEMAN", "BİRLEŞİM", "N (kN)", "A (mm²)", "σ (MPa)", "σem (MPa)", "SONUÇ" },
                cek.Take(EnCok).Select(s => new[] { s.Eleman, s.Komb, N(s.Deger), N(s.A, 0), N(s.Sig, 1), N(s.SigEm, 1), s.Uygun ? "UYGUN" : "YETERSİZ" }).ToList(),
                new double[] { 150, 70, 52, 52, 52, 58, 56 }, (i, c) => c == 6 && !cek[i].Uygun, 8.5);
            if (cek.Count > EnCok) w.Paragraf("Çekme alan " + cek.Count.ToString(Tr) + " elemandan en elverişsiz " + EnCok.ToString(Tr) + " tanesi gösterilmiştir.", 9.5, false, true);

            w.Yer(190);
            w.Baslik("7.3. Eğilme kontrolü (enine elemanlar ve korkuluk)", 11);
            w.Paragraf("Platform yükünü taşıyan enine elemanlarda σ = M/W + N/A ≤ σem aranır. Korkulukta TS EN 12811-1 Madde 6.2.5.1 uyarınca açıklık ortasında 0,30 kN tekil yük alınır.", 10.5);
            var egi = h.Egilme.OrderByDescending(s => s.Sig / s.SigEm).ToList();
            w.Tablo(new[] { "ELEMAN", "BİRLEŞİM", "M (kNm)", "W (cm³)", "σ (MPa)", "σem (MPa)", "SONUÇ" },
                egi.Take(EnCok).Select(s => new[] { s.Eleman, s.Komb, N(s.Deger / 1000.0, 3), N(s.W / 1000.0, 2), N(s.Sig, 1), N(s.SigEm, 1), s.Uygun ? "UYGUN" : "YETERSİZ" }).ToList(),
                new double[] { 150, 70, 52, 52, 52, 58, 56 }, (i, c) => c == 6 && !egi[i].Uygun, 8.5);

            w.Yer(190);
            w.Baslik("7.4. Kesme kontrolü", 11);
            var kesm = h.Kesme.OrderByDescending(s => s.Sig / s.SigEm).ToList();
            w.Tablo(new[] { "ELEMAN", "BİRLEŞİM", "V (kN)", "τ (MPa)", "τem (MPa)", "SONUÇ" },
                kesm.Take(15).Select(s => new[] { s.Eleman, s.Komb, N(s.Deger), N(s.Sig, 1), N(s.SigEm, 1), s.Uygun ? "UYGUN" : "YETERSİZ" }).ToList(),
                new double[] { 160, 80, 60, 60, 65, 50 }, (i, c) => c == 5 && !kesm[i].Uygun, 8.5);
            w.Paragraf("Kesme gerilmesi τ = V / (A/2) bağıntısıyla hesaplanmıştır; en elverişsiz 15 eleman gösterilmiştir.", 9.5, false, true);

            w.Yer(190);
            w.Baslik("7.5. Ankraj kontrolü", 11);
            w.Paragraf("Ankrajlar cephe tarafındaki dikmeleri " + (h.AnkrajAtlamali ? "her katta kat seviyesinin 10 cm altında, birer dikme atlamalı" : "her katta kat seviyesinin 10 cm altında") + " betonarme elemana (kolon, perde, kiriş veya döşeme alnı) bağlar. Kat arası 4 m'yi aşan yerlerde (zemin ile ilk kat arası dahil) aralığın ortasına en yakın platform seviyesinde ara ankraj yapılır. Platform dışındaki ankraj kotlarında ankraj borusu iç ve dış dikmeye kelepçelenir ve cephe tarafında boyuna kuşak borusu konur; rüzgâr kuvveti iskele yüksekliği boyunca düğümlere yük yüksekliği oranında dağıtılmıştır. Ankraj kuvveti, modeldeki cepheye dik mesnet tepkisidir. " + a.AnkrajBoyut + " çelik dübel + halkalı cıvata için emniyetli çekme kuvveti " + N(a.AnkrajKapasiteKn, 1) + " kN alınmıştır.", 10.5);
            var ank = h.Ankraj.OrderByDescending(s => s.Cekme).ToList();
            w.Tablo(new[] { "DÜĞÜM", "BİRLEŞİM", "ANKRAJ KUVVETİ (kN)", "EMNİYETLİ KUVVET (kN)", "ORAN", "SONUÇ" },
                ank.Take(12).Select(s => new[] { s.Dugum.ToString(Tr), s.Komb, N(s.Cekme), N(s.Kapasite, 1), N(s.Cekme / s.Kapasite), s.Uygun ? "UYGUN" : "YETERSİZ" }).ToList(),
                new double[] { 60, 80, 110, 120, 55, 50 }, (i, c) => c == 5 && !ank[i].Uygun, 8.5);

            w.Baslik("7.6. Dikme tabanı ve zemin", 11);
            double tabanAlan = 0.15 * 0.15;
            w.Deger("En büyük dikme taban kuvveti", "Nmaks", N(h.MaksTabanKn, 1), "kN");
            w.Deger("Taban plakası altında basınç", "σ", N(h.MaksTabanKn / tabanAlan / 1000.0, 2), "MPa", "15 × 15 cm taban plakası");
            w.Deger("Ahşap takoz altında zemin basıncı", "σz", N(h.MaksTabanKn / (0.25 * 0.50), 0), "kN/m²", "25 × 50 cm kalas takoz ile");
            w.Paragraf("Dikmeler doğrudan toprak zemine oturtulmaz; sıkıştırılmış, düz zemine en az 5 cm kalınlığında, 25 cm genişliğinde kalas takoz üzerine kurulur. Zemin emniyet gerilmesi yukarıdaki değerden küçükse takoz boyutu büyütülmeli ya da grobeton üzerine kurulmalıdır.", 10);

            w.Yer(190);
            w.Baslik("7.7. Kullanım oranları özeti", 11);
            var gr = new List<(string, double)>
            {
                ("Dikme " + ks.Dikme.Ad, GrupOran(h, "Dikme")), ("Çapraz " + ks.Capraz.Ad, GrupOran(h, "Çapraz")), ("Enine " + ks.UstEnine.Ad, GrupOran(h, "Çerçeve")),
                ("Boyuna " + ks.Boyuna.Ad, GrupOran(h, "Boyuna")), ("Korkuluk " + ks.Korkuluk.Ad, GrupOran(h, "Korkuluk")), ("Ankraj " + a.AnkrajBoyut, h.MaksAnkrajKn / a.AnkrajKapasiteKn)
            };
            Sekil(w, 150, "Eleman gruplarının en büyük kullanım oranları (gerilme / emniyet gerilmesi)", (g, r) => SekilOran(g, r, gr));

            // ---------------- 8 ----------------
            w.Yer(190);
            w.Baslik("8. YAKLAŞIK METRAJ");
            w.Tablo(new[] { "ELEMAN", "KESİT", "MİKTAR", "BİRİM" },
                pr.Metraj().Select(m => new[] { m.Eleman, m.Kesit, m.Miktar.ToString(m.Birim == "adet" ? "N0" : "N1", Tr), m.Birim }).ToList(),
                new double[] { 210, 120, 80, 60 }, null, 9);
            w.Paragraf("Metraj, paftadaki yerleşime göre yaklaşık olarak verilmiştir; erişim merdivenleri, bağlantı kelepçeleri ve güvenlik ağı ayrıca hesaplanmalıdır.", 9.5, false, true);

            // ---------------- 9 ----------------
            w.Baslik("9. KURULUM VE KULLANIM KOŞULLARI");
            foreach (string s in new[]
            {
                "İskele, yetkin kişinin gözetiminde ve bu konuda eğitim almış işçilerce kurulur, sökülür ve değiştirilir; kurulum sonrası kontrol edilip \"kullanılabilir\" kartı asılmadan kullanılmaz.",
                (h.AnkrajAtlamali ? "Ankrajlar her katta kat seviyesinin 10 cm altında, birer cephe dikmesi atlanarak (cephe uçlarındaki dikmeler hep) betonarme elemana yapılır;" : "Ankrajlar her katta kat seviyesinin 10 cm altında, her cephe dikmesinde betonarme elemana yapılır;") + " dolgu duvara, korkuluğa veya doğramaya ankraj yapılmaz. Ankraj sökülecekse eşdeğeri önce kurulur.",
                "Platformun cepheye açıklığı 25 cm'yi geçen yerlerde cephe tarafına da korkuluk (üst + ara) ve tekmelik konur.",
                "Her platformda üst korkuluk (100 cm), ara korkuluk (50 cm) ve tekmelik (15 cm) bulunur; platformlar boşluksuz döşenir ve kalkmaya karşı kilitlenir.",
                "Servis rüzgârı (yaklaşık 65 km/saat, q = " + N(a.ServisRuzgarKnM2) + " kN/m²) aşıldığında çalışma durdurulur. İskeleye file, branda veya reklam panosu asılacaksa rüzgâr yükü artacağından hesap yenilenmelidir.",
                "Aynı düşeyde en çok iki katta aynı anda çalışılır; platformlara servis yükünü (" + N(a.ServisYukKnM2) + " kN/m²) aşan malzeme yığılmaz.",
                "Katlar arası çıkış iskele içi merdiven veya merdiven kulesiyle sağlanır; elemanlara tırmanılmaz.",
                "Fırtına, deprem, uzun süreli duruş veya değişiklikten sonra ve en geç haftada bir iskele yeniden kontrol edilir."
            }) w.Paragraf("• " + s, 10.5, false, false, 10);

            // ---------------- 10 ----------------
            w.Yer(190);
            w.Baslik("10. SONUÇ");
            w.Deger("Kesit takımı", "", ks.Ad, "", "dikme " + ks.Dikme.Ad + ", çapraz " + ks.Capraz.Ad + ", enine " + ks.UstEnine.Ad);
            w.Deger("En büyük kullanım oranı", "", N(h.MaksOran), "", h.MaksEleman);
            w.Deger("En büyük dikme basınç kuvveti", "", N(h.MaksDikmeKn), "kN");
            w.Deger("En büyük ankraj kuvveti", "", N(h.MaksAnkrajKn), "kN", "emniyetli " + N(a.AnkrajKapasiteKn, 1) + " kN");
            w.Bosluk(6);
            foreach (string n in pr.Bilgiler.Concat(pr.Uyarilar)) w.Paragraf("• " + n, 10, false, true, 10);
            w.Sonuc(h.Yeterli
                ? "Cephe iskelesi, " + N(pr.UstCm / 100.0) + " m yükseklik ve yük sınıfı " + a.YukSinifi.ToString(Tr) + " için " + ks.Ad + " kesit takımıyla YETERLİDİR."
                : "Cephe iskelesi bu yükseklik ve yük sınıfı için tip kesitlerle YETERSİZDİR; özel projelendirme gerekir.",
                h.Yeterli);

            w.Kaydet(yol);
        }
    }
}
#endif
