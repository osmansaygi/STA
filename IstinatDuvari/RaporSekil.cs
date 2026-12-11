using System.Globalization;
using GesRaporu;
using PdfSharp.Drawing;

namespace IstinatDuvari
{
    /// <summary>Hesap raporu şekilleri: kuvvetler ve basınç dağılımı, taban basıncı, toptan göçme dairesi, ampatman yükleri, gövde moment / donatı grafiği.</summary>
    internal static class RaporSekil
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 1) => x.ToString("N" + d, Tr);

        private static readonly XColor Beton = XColor.FromArgb(214, 218, 224), BetonCizgi = XColor.FromArgb(70, 78, 92);
        private static readonly XColor Zemin = XColor.FromArgb(244, 234, 212), ZeminCizgi = XColor.FromArgb(176, 150, 104);
        private static readonly XColor Statik = XColor.FromArgb(38, 99, 184), Sursarj = XColor.FromArgb(46, 150, 90), Dinamik = XColor.FromArgb(226, 122, 36), Su = XColor.FromArgb(60, 160, 210);
        private static readonly XColor Agirlik = XColor.FromArgb(90, 96, 108), Kirmizi = XColor.FromArgb(200, 40, 40);

        /// <summary>Dünya (m) → sayfa dönüşümü; y yukarı.</summary>
        private sealed class Olcek
        {
            public readonly double S, X0, Y0; private readonly double _ox, _oy;
            public Olcek(XRect r, double x0, double y0, double x1, double y1, double pay = 14)
            {
                S = Math.Min((r.Width - 2 * pay) / Math.Max(1e-6, x1 - x0), (r.Height - 2 * pay) / Math.Max(1e-6, y1 - y0));
                X0 = x0; Y0 = y0;
                _ox = r.X + (r.Width - (x1 - x0) * S) / 2; _oy = r.Y + r.Height - (r.Height - (y1 - y0) * S) / 2;
            }
            public XPoint P(double x, double y) => new(_ox + (x - X0) * S, _oy - (y - Y0) * S);
            public XPoint[] P((double X, double Y)[] p) => p.Select(q => P(q.X, q.Y)).ToArray();
        }

        /// <summary>Çakışmayan etiket yerleştirme.</summary>
        private sealed class Etiket
        {
            private readonly List<XRect> _dolu = new();
            private readonly XGraphics _g;
            public Etiket(XGraphics g) { _g = g; }
            public void Dolu(XRect r) => _dolu.Add(r);
            public void Yaz(string s, double x, double y, int hiza, XColor c, double pt = 6.8, bool kalin = false)
            {
                var f = PdfYazici.P(pt, kalin); var sz = _g.MeasureString(s, f); double w = sz.Width + 3, h = sz.Height + 0.5;
                double x0 = hiza < 0 ? x - w - 2 : hiza > 0 ? x + 2 : x - w / 2, y0 = y - h / 2;
                foreach (double k in new[] { 0, 1, -1, 2, -2, 3, -3, 4, -4 })
                {
                    var r = new XRect(x0, y0 + k * h, w, h);
                    if (!_dolu.Any(o => o.IntersectsWith(r))) { y0 += k * h; break; }
                }
                var rr = new XRect(x0, y0, w, h); _dolu.Add(rr);
                _g.DrawRectangle(new XSolidBrush(XColor.FromArgb(225, 255, 255, 255)), rr);
                _g.DrawString(s, f, new XSolidBrush(c), rr, XStringFormats.Center);
            }
        }

        private static void Ok(XGraphics g, XPoint a, XPoint b, XColor c, double w = 1.1, double bas = 4.5)
        {
            if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 0.5) return;
            g.DrawLine(new XPen(c, w), a, b);
            double t = Math.Atan2(b.Y - a.Y, b.X - a.X);
            var p1 = new XPoint(b.X - bas * Math.Cos(t - 0.38), b.Y - bas * Math.Sin(t - 0.38));
            var p2 = new XPoint(b.X - bas * Math.Cos(t + 0.38), b.Y - bas * Math.Sin(t + 0.38));
            g.DrawPolygon(new XSolidBrush(c), new[] { b, p1, p2 }, XFillMode.Winding);
        }

        private static void Poligon(XGraphics g, XPoint[] p, XColor dolgu, XColor cizgi, double w = 0.8)
        {
            if (p == null || p.Length < 3) return;
            g.DrawPolygon(new XPen(cizgi, w), new XSolidBrush(dolgu), p, XFillMode.Winding);
        }

        private static void Baslik(XGraphics g, XRect r, string s) =>
            g.DrawString(s, PdfYazici.P(8, true), new XSolidBrush(Renk.Kobalt), new XRect(r.X, r.Y, r.Width, 12), XStringFormats.TopCenter);

        private static void Cerceve(XGraphics g, XRect r) => g.DrawRectangle(new XPen(Renk.Cizgi, 0.6), r);

        /// <summary>Duvar, zemin ve temel çizgileri.</summary>
        private static void Duvar(XGraphics g, Olcek o, DuvarHesap h, double xMin, double xMax)
        {
            double yOn = h.OnZeminPoligon != null && h.OnZeminPoligon.Length > 2 ? h.OnZeminPoligon.Max(p => p.Y) : h.Dt;
            // ön ve arka zemin, duvar dışına uzatılmış
            var onDis = new[] { (xMin, 0.0), (0.0, 0.0), (0.0, yOn), (xMin, yOn) };
            Poligon(g, o.P(onDis), Zemin, Zemin, 0.1);
            var arka = new List<(double X, double Y)> { (h.B, 0) };
            for (double x = h.B; x <= xMax + 1e-9; x += Math.Max(0.05, (xMax - h.B) / 20)) arka.Add((x, h.ZeminY(x)));
            arka.Add((xMax, 0));
            Poligon(g, o.P(arka.ToArray()), Zemin, Zemin, 0.1);
            if (h.OnZeminPoligon != null) Poligon(g, o.P(h.OnZeminPoligon), Zemin, Zemin, 0.1);
            if (h.ArkaZeminPoligon != null) Poligon(g, o.P(h.ArkaZeminPoligon), Zemin, Zemin, 0.1);
            var zc = new XPen(ZeminCizgi, 0.9);
            g.DrawLine(zc, o.P(xMin, yOn), o.P(0, yOn));
            var ust = new List<XPoint>(); for (double x = h.Xs; x <= xMax + 1e-9; x += Math.Max(0.05, (xMax - h.Xs) / 30)) ust.Add(o.P(x, h.ZeminY(x)));
            if (ust.Count > 1) g.DrawLines(zc, ust.ToArray());
            Poligon(g, o.P(h.BetonPoligon), Beton, BetonCizgi, 0.9);
            // temel altı
            g.DrawLine(new XPen(ZeminCizgi, 0.6) { DashStyle = XDashStyle.Dash }, o.P(xMin, 0), o.P(0, 0));
            g.DrawLine(new XPen(ZeminCizgi, 0.6) { DashStyle = XDashStyle.Dash }, o.P(h.B, 0), o.P(xMax, 0));
        }

        private static string Kod(Kuvvet k, Dictionary<char, int> say)
        {
            say[k.Tur] = say.GetValueOrDefault(k.Tur) + 1; int i = say[k.Tur];
            return k.Tur switch
            {
                'G' => "W" + i,
                'Q' => "Q",
                'H' => "Pas",
                'S' => "Qas",
                'W' => "Pw",
                'U' => "U",
                'E' when k.Ad.Contains("itki") => k.Ad.Contains("Sürşarj") ? "ΔQad" : "ΔPad",
                'E' when k.Fv == 0 => "kh·W" + (say['k'] = say.GetValueOrDefault('k') + 1),
                _ => "E" + i,
            };
        }

        /// <summary>Kuvvet şeması: bir yükleme durumunda duvara etkiyen kuvvetler ve sanal arka yüzde (topuk ucu) basınç dağılımı.</summary>
        public static List<string> Kuvvetler(XGraphics g, XRect r, DuvarHesap h, Durum d)
        {
            Cerceve(g, r); Baslik(g, new XRect(r.X, r.Y + 3, r.Width, 12), d.Ad);
            var kv = d.Kuvvetler.Where(k => !(k.Tur == 'E' && k.Fh == 0)).ToList();   // düşey deprem etkileri gösterilmez
            var yanal = kv.Where(k => k.Fh != 0 && Math.Abs(k.X - h.B) < 1e-6 && k.Tur is 'H' or 'S' or 'W' or 'E').ToList();
            double hv = Math.Max(0.1, h.Hv);
            // basınç katmanları (kPa): statik üçgen, sürşarj / dinamik dikdörtgen, su üçgeni
            double P(Kuvvet k, double y)
            {
                double f = k.Fh;
                if (k.Tur == 'H') return y < hv ? 2 * f / hv * (1 - y / hv) : 0;
                if (k.Tur == 'W') { double hw = Math.Max(0.1, 3 * k.Y); return y < hw ? 2 * f / hw * (1 - y / hw) : 0; }
                return y < hv ? f / hv : 0;
            }
            double pMax = 0; for (double y = 0; y <= hv; y += hv / 40) pMax = Math.Max(pMax, yanal.Sum(k => P(k, y)));
            double gen = Math.Max(h.B, h.G.H) * 0.42, ps = pMax > 1e-9 ? gen / pMax : 0;
            double xMin = -0.30 * h.B - 0.3, xMax = h.B + gen + 0.6;
            var o = new Olcek(new XRect(r.X, r.Y + 14, r.Width, r.Height - 14), xMin, -0.15 * h.G.H, xMax, h.G.H * 1.12, 10);
            g.Save(); g.IntersectClip(r);
            Duvar(g, o, h, xMin, xMax);
            var et = new Etiket(g);
            // sanal arka yüz
            g.DrawLine(new XPen(Renk.Gri, 0.7) { DashStyle = XDashStyle.DashDot }, o.P(h.B, 0), o.P(h.B, hv));
            // basınç katmanları
            var renk = new Dictionary<char, XColor> { ['H'] = Statik, ['S'] = Sursarj, ['W'] = Su, ['E'] = Dinamik };
            var alt = new double[41]; var ys = Enumerable.Range(0, 41).Select(i => hv * i / 40).ToArray();
            foreach (var k in yanal.OrderBy(k => k.Tur == 'H' ? 0 : k.Tur == 'W' ? 1 : k.Tur == 'S' ? 2 : 3))
            {
                var ic = ys.Select((y, i) => o.P(h.B + alt[i] * ps, y)).ToList();
                for (int i = 0; i <= 40; i++) alt[i] += P(k, ys[i]);
                var dis = ys.Select((y, i) => o.P(h.B + alt[i] * ps, y)).Reverse();
                var c = renk.GetValueOrDefault(k.Tur, Dinamik);
                g.DrawPolygon(new XPen(c, 0.6), new XSolidBrush(XColor.FromArgb(70, c.R, c.G, c.B)), ic.Concat(dis).ToArray(), XFillMode.Winding);
            }
            if (pMax > 0) et.Yaz($"p = {N(alt[0])} kPa", o.P(h.B + alt[0] * ps, 0).X, o.P(0, 0).Y + 7, 0, Renk.Koyu);
            // kuvvet okları
            double fMax = Math.Max(1e-6, kv.Max(k => Math.Sqrt(k.Fh * k.Fh + k.Fv * k.Fv)));
            double Uz(double f) => Math.Max(14, 0.30 * h.G.H * o.S * Math.Sqrt(f / fMax));
            var say = new Dictionary<char, int>(); var lejant = new List<string>();
            foreach (var k in kv)
            {
                string kod = Kod(k, say); double f = Math.Sqrt(k.Fh * k.Fh + k.Fv * k.Fv);
                var uc = o.P(k.X, k.Y);
                if (k.Tur == 'Q')
                {   // sürşarj: zemin yüzünde yayılı oklar
                    double x0 = h.Xs, x1 = Math.Min(xMax, h.B + gen);
                    for (double x = x0; x <= x1 + 1e-9; x += (x1 - x0) / 7)
                    { var a = o.P(x, h.ZeminY(x)); Ok(g, new XPoint(a.X, a.Y - 11), a, Sursarj, 0.8, 3.5); }
                    var a0 = o.P(x0, h.ZeminY(x0)); var a1 = o.P(x1, h.ZeminY(x1));
                    g.DrawLine(new XPen(Sursarj, 0.8), new XPoint(a0.X, a0.Y - 11), new XPoint(a1.X, a1.Y - 11));
                    et.Yaz($"q = {N(h.G.Surjarj)} kPa", (a0.X + a1.X) / 2, a0.Y - 18, 0, Sursarj, 6.8, true);
                    lejant.Add($"Q: sürşarj (topuk üstü {N(k.Fv)} kN)"); continue;
                }
                double ux = -k.Fh / f, uy = -k.Fv / f;   // ileri (−x) ve aşağı (−y) yön
                double L = Uz(f);
                var bas = new XPoint(uc.X - ux * L, uc.Y + uy * L);
                var c = k.Tur switch { 'G' => Agirlik, 'H' => Statik, 'S' => Sursarj, 'W' => Su, 'U' => Su, _ => Dinamik };
                Ok(g, bas, uc, c, 1.3);
                g.DrawEllipse(new XSolidBrush(c), uc.X - 1.6, uc.Y - 1.6, 3.2, 3.2);
                et.Yaz($"{kod} = {N(f)}", bas.X, bas.Y, k.Fh != 0 && k.Fv == 0 ? (ux < 0 ? 1 : -1) : 0, c, 6.8, true);
                lejant.Add($"{kod}: {k.Ad.ToLower(Tr)}");
            }
            // devrilme noktası
            var O = o.P(0, 0);
            g.DrawEllipse(new XPen(Kirmizi, 1), new XSolidBrush(XColors.White), O.X - 2.5, O.Y - 2.5, 5, 5);
            et.Yaz("O", O.X - 3, O.Y + 6, -1, Kirmizi, 7, true);
            g.Restore();
            return lejant;
        }

        /// <summary>Taban basıncı dağılımı (servis birleşimi G + Q [± E]) ve bileşke.</summary>
        public static void Taban(XGraphics g, XRect r, DuvarHesap h, Durum d, double sinir)
        {
            Cerceve(g, r); Baslik(g, new XRect(r.X, r.Y + 3, r.Width, 12), d.Ad);
            var ge = h.Gerilme(d.N, d.M);
            double qs = Math.Max(h.G.Qt, ge.Qmax), derin = 0.45 * h.B, ps = derin / Math.Max(1e-6, qs);
            var o = new Olcek(new XRect(r.X, r.Y + 16, r.Width, r.Height - 20), -0.12 * h.B, -derin - 0.25 * h.B, 1.12 * h.B, h.Hk + 0.55 * h.B, 8);
            g.Save(); g.IntersectClip(r);
            var et = new Etiket(g);
            // temel ve gövde başlangıcı
            var kes = h.BetonPoligon.Where(p => p.Y <= h.Hk + 0.5 * h.B + 1e-9).ToArray();
            g.Save(); var ust = o.P(0, h.Hk + 0.5 * h.B); g.IntersectClip(new XRect(r.X, ust.Y, r.Width, r.Bottom - ust.Y));
            Poligon(g, o.P(h.BetonPoligon), Beton, BetonCizgi, 0.8); g.Restore();
            // basınç
            var pts = new List<XPoint> { o.P(0, 0) };
            for (int i = 0; i <= 60; i++) { double x = h.B * i / 60; pts.Add(o.P(x, -ge.Q(x) * ps)); }
            pts.Add(o.P(h.B, 0));
            g.DrawPolygon(new XPen(Statik, 0.8), new XSolidBrush(XColor.FromArgb(70, Statik.R, Statik.G, Statik.B)), pts.ToArray(), XFillMode.Winding);
            // qt çizgisi
            var t0 = o.P(0, -h.G.Qt * ps); var t1 = o.P(h.B, -h.G.Qt * ps);
            g.DrawLine(new XPen(Kirmizi, 0.7) { DashStyle = XDashStyle.Dash }, t0, t1);
            et.Yaz($"qt = {N(h.G.Qt, 0)}", t1.X, t1.Y, 1, Kirmizi);
            et.Yaz($"{N(ge.Q(0))} kPa", o.P(0, 0).X, o.P(0, -ge.Q(0) * ps).Y + 6, 0, Renk.Koyu, 6.8, true);
            et.Yaz($"{N(ge.Q(h.B))} kPa", o.P(h.B, 0).X, o.P(0, -ge.Q(h.B) * ps).Y + 6, 0, Renk.Koyu, 6.8, true);
            if (ge.Temas < h.B - 1e-3) et.Yaz($"temas {N(ge.Temas, 2)} m", o.P(ge.Temas / 2, 0).X, o.P(0, -derin * 0.3).Y, 0, Renk.Gri);
            // bileşke ve çekirdek sınırları
            double xr = h.B / 2 - d.E;
            var a = o.P(xr, h.Hk + 0.35 * h.B); var b = o.P(xr, 0);
            Ok(g, a, b, Kirmizi, 1.4);
            et.Yaz($"N = {N(d.N)} kN, e = {N(d.E, 2)} m", a.X, a.Y - 4, 0, Kirmizi, 6.8, true);
            var kp = new XPen(Renk.Gri, 0.6) { DashStyle = XDashStyle.Dot };
            foreach (double x in new[] { h.B / 2 - sinir, h.B / 2 + sinir, h.B / 2 })
                g.DrawLine(kp, o.P(x, h.Hk + 0.08 * h.B), o.P(x, -0.06 * h.B));
            et.Yaz(sinir < h.B / 4 ? "B/6" : "B/3", o.P(h.B / 2 - sinir, 0).X, o.P(0, h.Hk + 0.12 * h.B).Y, 0, Renk.Gri);
            g.Restore();
        }

        /// <summary>Toptan göçme: kritik kayma daireleri.</summary>
        public static void Toptan(XGraphics g, XRect r, DuvarHesap h)
        {
            Cerceve(g, r);
            var daire = new List<(DuvarHesap.KaymaDairesi K, string Ad, XColor C)> { (h.ToptanStatik, "statik", Statik) };
            if (h.ToptanDeprem != null) daire.Add((h.ToptanDeprem, "deprem", Dinamik));
            double xMin = Math.Min(-0.3 * h.B, daire.Min(d => d.K.XCikis) - 0.5), xMax = Math.Max(h.B + 1, daire.Max(d => d.K.XGiris) + 0.5);
            double yMin = daire.Min(d => d.K.Yo - d.K.R) - 0.3, yMax = Math.Max(h.G.H * 1.1, daire.Max(d => d.K.Yo) + 0.4);
            var o = new Olcek(new XRect(r.X, r.Y + 4, r.Width, r.Height - 8), xMin, yMin, xMax, yMax, 10);
            g.Save(); g.IntersectClip(r);
            double yOn = h.OnZeminPoligon != null && h.OnZeminPoligon.Length > 2 ? h.OnZeminPoligon.Max(p => p.Y) : h.Dt;
            var zem = new List<(double X, double Y)> { (xMin, yMin), (xMin, yOn), (0, yOn), (0, 0), (h.B, 0) };
            for (double x = h.B; x <= xMax + 1e-9; x += (xMax - h.B) / 20) zem.Add((x, h.ZeminY(x)));
            zem.Add((xMax, yMin));
            Poligon(g, o.P(zem.ToArray()), Zemin, ZeminCizgi, 0.6);
            if (h.ArkaZeminPoligon != null) Poligon(g, o.P(h.ArkaZeminPoligon), Zemin, Zemin, 0.1);
            if (h.OnZeminPoligon != null) Poligon(g, o.P(h.OnZeminPoligon), Zemin, Zemin, 0.1);
            Poligon(g, o.P(h.BetonPoligon), Beton, BetonCizgi, 0.9);
            var et = new Etiket(g);
            foreach (var (k, ad, c) in daire)
            {
                var pts = new List<XPoint>();
                for (int i = 0; i <= 80; i++)
                {
                    double x = k.XCikis + (k.XGiris - k.XCikis) * i / 80, dy = k.R * k.R - (x - k.Xo) * (x - k.Xo);
                    if (dy >= 0) pts.Add(o.P(x, k.Yo - Math.Sqrt(dy)));
                }
                if (pts.Count > 1) g.DrawLines(new XPen(c, 1.5), pts.ToArray());
                var m = o.P(k.Xo, k.Yo);
                g.DrawEllipse(new XSolidBrush(c), m.X - 2, m.Y - 2, 4, 4);
                if (pts.Count > 1) g.DrawLine(new XPen(c, 0.5) { DashStyle = XDashStyle.Dash }, m, pts[pts.Count / 2]);
                et.Yaz($"{ad}: Gs = {N(k.Gs, 2)}  (R = {N(k.R, 2)} m)", m.X, m.Y - 8, 0, c, 7, true);
            }
            g.Restore();
        }

        /// <summary>Temel ampatmanları: belirleyici birleşimde üstten gelen yükler, taban basıncı ve kesit momentleri.</summary>
        public static void Ampatman(XGraphics g, XRect r, DuvarHesap h)
        {
            Cerceve(g, r);
            var b = h.Birlesimler.FirstOrDefault(x => x.Ad == h.ArkaAmpUst?.KombM) ?? h.Birlesimler[0];
            Baslik(g, new XRect(r.X, r.Y + 3, r.Width, 12), "Birleşim: " + b.Ad);
            var (n, m, _) = h.TabanKuvvet(b); var ge = h.Gerilme(n, m);
            double xh = h.Xb(h.Hk), wMax = 1;
            for (int i = 0; i <= 40; i++) { double x = xh + (h.B - xh) * i / 40; wMax = Math.Max(wMax, h.ArkaYuk(b, x)); }
            double qMax = Math.Max(1, ge.Qmax), sc = 0.30 * h.B / Math.Max(wMax, qMax);
            var o = new Olcek(new XRect(r.X, r.Y + 16, r.Width, r.Height - 18), -0.35 * h.B, -qMax * sc - 0.10 * h.B, 1.45 * h.B, h.Hk + wMax * sc + 0.22 * h.B, 8);
            g.Save(); g.IntersectClip(r);
            var et = new Etiket(g);
            g.Save(); var ust = o.P(0, h.Hk + 0.25 * h.B); g.IntersectClip(new XRect(r.X, ust.Y, r.Width, r.Bottom - ust.Y));
            Poligon(g, o.P(h.BetonPoligon), Beton, BetonCizgi, 0.8); g.Restore();
            // topuk üstü yük
            if (h.B - xh > 1e-6)
            {
                var ys = new List<XPoint> { o.P(xh, h.Hk) };
                for (int i = 0; i <= 40; i++) { double x = xh + (h.B - xh) * i / 40; ys.Add(o.P(x, h.Hk + h.ArkaYuk(b, x) * sc)); }
                ys.Add(o.P(h.B, h.Hk));
                g.DrawPolygon(new XPen(Agirlik, 0.6), new XSolidBrush(XColor.FromArgb(60, Agirlik.R, Agirlik.G, Agirlik.B)), ys.ToArray(), XFillMode.Winding);
                for (int i = 1; i < 6; i++) { double x = xh + (h.B - xh) * i / 6; Ok(g, o.P(x, h.Hk + h.ArkaYuk(b, x) * sc), o.P(x, h.Hk), Agirlik, 0.7, 3.5); }
                double w0 = h.ArkaYuk(b, (xh + h.B) / 2);
                et.Yaz($"zemin + beton + sürşarj ≈ {N(w0)} kPa", o.P((xh + h.B) / 2, 0).X, o.P(0, h.Hk + w0 * sc).Y - 7, 0, Agirlik);
                double pv = h.G.TopukPv ? h.ArkaPv(b) : 0;
                if (pv > 1e-6)
                {
                    var uc = o.P(h.B, h.Hk); Ok(g, new XPoint(uc.X, uc.Y - 28), uc, Statik, 1.4);
                    et.Yaz($"Pv = {N(pv)} kN (itkinin düşey bileşeni)", uc.X, uc.Y - 32, 1, Statik, 6.8, true);
                }
            }
            // taban basıncı (yukarı)
            var pts = new List<XPoint> { o.P(0, 0) };
            for (int i = 0; i <= 60; i++) { double x = h.B * i / 60; pts.Add(o.P(x, -ge.Q(x) * sc)); }
            pts.Add(o.P(h.B, 0));
            g.DrawPolygon(new XPen(Statik, 0.7), new XSolidBrush(XColor.FromArgb(55, Statik.R, Statik.G, Statik.B)), pts.ToArray(), XFillMode.Winding);
            for (int i = 1; i < 10; i++) { double x = h.B * i / 10, q = ge.Q(x); if (q * sc * o.S > 6) Ok(g, o.P(x, -q * sc), o.P(x, 0), Statik, 0.7, 3.5); }
            et.Yaz($"{N(ge.Q(0))} kPa", o.P(0, 0).X, o.P(0, -ge.Q(0) * sc).Y + 6, 0, Statik, 6.8, true);
            et.Yaz($"{N(ge.Q(h.B))} kPa", o.P(h.B, 0).X, o.P(0, -ge.Q(h.B) * sc).Y + 6, 0, Statik, 6.8, true);
            // kritik kesitler
            var kp = new XPen(Kirmizi, 0.9) { DashStyle = XDashStyle.Dash };
            if (h.Xf > 1e-6 && h.OnAmpKesit != null)
            {
                g.DrawLine(kp, o.P(h.Xf, h.Hk + 0.15 * h.B), o.P(h.Xf, -0.05 * h.B));
                et.Yaz($"ön: Md = {N(h.OnAmpKesit.Md)} kN·m" + (h.OnAmpKesit.KombM != b.Ad ? $" ({h.OnAmpKesit.KombM})" : ""), o.P(h.Xf, 0).X, o.P(0, h.Hk + 0.18 * h.B).Y, -1, Kirmizi, 6.8, true);
            }
            if (h.B - xh > 1e-6 && h.ArkaAmpUst != null)
            {
                g.DrawLine(kp, o.P(xh, h.Hk + 0.15 * h.B), o.P(xh, -0.05 * h.B));
                et.Yaz($"arka: Md = {N(h.ArkaAmpUst.Md)} kN·m", o.P(xh, 0).X, o.P(0, h.Hk + 0.18 * h.B).Y, 1, Kirmizi, 6.8, true);
            }
            g.Restore();
        }

        private static double Adim(double max)
        {
            if (max <= 0) return 1;
            double k = Math.Pow(10, Math.Floor(Math.Log10(max / 4)));
            foreach (double c in new[] { 1, 2, 2.5, 5, 10 }) if (max / (c * k) <= 5.5) return c * k;
            return 10 * k;
        }

        /// <summary>Gövde boyunca tasarım momenti zarfı ve gerekli / mevcut donatı.</summary>
        public static void Govde(XGraphics g, XRect r, DuvarHesap h)
        {
            var sol = new XRect(r.X, r.Y, r.Width / 2 - 4, r.Height); var sag = new XRect(r.X + r.Width / 2 + 4, r.Y, r.Width / 2 - 4, r.Height);
            int n = 40; double y0 = h.Hk, y1 = h.Ys;
            var yl = Enumerable.Range(0, n + 1).Select(i => y0 + (y1 - y0) * i / n).ToList();
            foreach (double yk in new[] { h.UstDonatiAlt, h.Ust2DonatiAlt }) if (!double.IsNaN(yk) && yk > y0 + 1e-6 && yk < y1) { yl.Add(yk - 1e-4); yl.Add(yk); }
            var ys = yl.OrderBy(y => y).ToArray();
            var md = ys.Select(y => h.Birlesimler.Max(b => h.GovdeTesir(y, b).M)).ToArray();
            Donati Mevcut(double y) =>
                h.GovdeUst2Donati != null && !double.IsNaN(h.Ust2DonatiAlt) && y >= h.Ust2DonatiAlt ? h.GovdeUst2Donati :
                h.GovdeUstDonati != null && h.UstDonatiAlt > h.Hk + 1e-6 && y >= h.UstDonatiAlt ? h.GovdeUstDonati : h.GovdeAna;
            var ger = ys.Select(y => h.GovdeAsGerekli(y, Mevcut(y)?.Cap ?? 16)).ToArray();
            var mev = ys.Select(y => Mevcut(y)?.As ?? 0).ToArray();
            Grafik(g, sol, "Tasarım momenti zarfı Md (kN·m/m)", ys, new[] { (md, Statik, "Md") }, h);
            Grafik(g, sag, "Arka yüz donatısı (cm²/m)", ys, new[] { (ger, Kirmizi, "gerekli"), (mev, Sursarj, "mevcut") }, h);
        }

        private static void Grafik(XGraphics g, XRect r, string baslik, double[] ys, (double[] V, XColor C, string Ad)[] seri, DuvarHesap h)
        {
            Cerceve(g, r); Baslik(g, new XRect(r.X, r.Y + 3, r.Width, 12), baslik);
            var a = new XRect(r.X + 34, r.Y + 20, r.Width - 46, r.Height - 40);
            double vMax = seri.Max(s => s.V.Where(v => !double.IsInfinity(v) && !double.IsNaN(v)).DefaultIfEmpty(1).Max()) * 1.08, y0 = ys[0], y1 = ys[^1];
            XPoint P(double v, double y) => new(a.X + a.Width * Math.Min(v, vMax) / vMax, a.Bottom - a.Height * (y - y0) / (y1 - y0));
            var ince = new XPen(Renk.Cizgi, 0.5); var f = PdfYazici.P(6.3); var fb = new XSolidBrush(Renk.Gri);
            double ad = Adim(vMax);
            for (double v = 0; v <= vMax + 1e-9; v += ad) { g.DrawLine(ince, P(v, y0), P(v, y1)); g.DrawString(N(v, ad < 1 ? 1 : 0), f, fb, new XRect(P(v, y0).X - 15, a.Bottom + 2, 30, 8), XStringFormats.TopCenter); }
            double ay = Adim(y1 - y0);
            for (double y = Math.Ceiling(y0 / ay) * ay; y <= y1 + 1e-9; y += ay) { g.DrawLine(ince, P(0, y), P(vMax, y)); g.DrawString(N(y, 1), f, fb, new XRect(r.X + 2, P(0, y).Y - 4, 28, 8), XStringFormats.CenterRight); }
            g.DrawString("kot (m)", f, fb, new XRect(r.X + 2, a.Y - 10, 40, 8), XStringFormats.TopLeft);
            g.DrawRectangle(new XPen(Renk.Gri, 0.6), a);
            // kademe kotları
            var kp = new XPen(Renk.Turuncu, 0.7) { DashStyle = XDashStyle.Dash };
            foreach (double yk in new[] { h.UstDonatiAlt, h.Ust2DonatiAlt })
                if (!double.IsNaN(yk) && yk > y0 + 1e-6 && yk < y1)
                { g.DrawLine(kp, P(0, yk), P(vMax, yk)); g.DrawString($"kesim {N(yk, 2)} m", f, new XSolidBrush(Renk.Turuncu), new XRect(a.Right - 62, P(0, yk).Y - 9, 60, 8), XStringFormats.TopRight); }
            double ly = a.Y + 4; int si = 0;
            foreach (var (v, c, adi) in seri)
            {
                si++;
                var pts = v.Select((x, i) => P(double.IsInfinity(x) || double.IsNaN(x) ? vMax : x, ys[i])).ToArray();
                g.DrawLines(new XPen(c, 1.4), pts);
                g.DrawLine(new XPen(c, 1.4), a.Right - 52, ly + 3, a.Right - 40, ly + 3);
                g.DrawString(adi, f, new XSolidBrush(c), new XRect(a.Right - 38, ly - 1, 38, 8), XStringFormats.TopLeft); ly += 9;
                g.DrawString(N(v[0], 2), PdfYazici.P(6.5, true), new XSolidBrush(c), new XRect(pts[0].X - 42, pts[0].Y - 10 * si, 40, 8), XStringFormats.TopRight);
            }
        }
    }
}
