using GesRaporu;
using PdfSharp.Drawing;

namespace CelikCati
{
    /// <summary>Çizim modelini PDF sayfasındaki bir dikdörtgene ölçekleyerek çizer.</summary>
    public static class CizimPdf
    {
        public static void Ciz(XGraphics gx, XRect r, Cizim c, double kalinlikKat = 1)
        {
            var b = c.Sinir();
            double w = b.X1 - b.X0, h = b.Y1 - b.Y0;
            if (w <= 0 || h <= 0) return;
            double s = Math.Min(r.Width / w, r.Height / h);
            double ox = r.X + (r.Width - w * s) / 2, oy = r.Y + (r.Height - h * s) / 2;
            XPoint P(double x, double y) => new(ox + (x - b.X0) * s, oy + (b.Y1 - y) * s);
            var kalemler = new Dictionary<string, XPen>();
            XPen Kalem(Katman k)
            {
                if (!kalemler.TryGetValue(k.Ad + k.Kesik, out var p))
                    {
                    kalemler[k.Ad + k.Kesik] = p = new XPen(XColor.FromArgb(k.R, k.Gr, k.B), Math.Max(0.15, k.Kalinlik / 100.0 * 0.9 * kalinlikKat)) { LineCap = XLineCap.Round, LineJoin = XLineJoin.Round };
                    if (k.Kesik) { p.DashStyle = XDashStyle.Custom; p.DashPattern = new[] { Math.Max(1.5, 5 * s / p.Width), Math.Max(1.0, 2.5 * s / p.Width) }; p.LineCap = XLineCap.Flat; }
                }
                return p;
            }
            foreach (var o in c.Ogeler)
            {
                switch (o)
                {
                    case OCizgi l: gx.DrawLine(Kalem(l.K), P(l.X1, l.Y1), P(l.X2, l.Y2)); break;
                    case OCoklu p:
                        var n = p.N.Select(q => P(q.X, q.Y)).ToArray();
                        if (n.Length < 2) break;
                        if (p.Dolu) gx.DrawPolygon(new XSolidBrush(XColor.FromArgb(p.K.R, p.K.Gr, p.K.B)), n, XFillMode.Winding);
                        else if (p.Kapali) gx.DrawPolygon(Kalem(p.K), n);
                        else gx.DrawLines(Kalem(p.K), n);
                        break;
                    case OOlcu ol:
                        {
                            var pr = ol.Parcalar();
                            foreach (var (a1, b1, a2, b2) in pr.Cizgiler) gx.DrawLine(Kalem(ol.K), P(a1, b1), P(a2, b2));
                            double pt = ol.H * s * 1.12;
                            if (pt < 1.2) break;
                            var f = new XFont(PdfYazici.Aile, pt);
                            var m = P(pr.TX, pr.TY);
                            var st = gx.Save();
                            gx.TranslateTransform(m.X, m.Y); gx.RotateTransform(-pr.TAci);
                            double tw = gx.MeasureString(ol.Yazi(), f).Width;
                            gx.DrawString(ol.Yazi(), f, new XSolidBrush(XColor.FromArgb(ol.K.R, ol.K.Gr, ol.K.B)), -tw / 2, pt * 0.36);
                            gx.Restore(st);
                        }
                        break;
case ODaire d: { var m = P(d.X, d.Y); double rr = d.R * s; gx.DrawEllipse(Kalem(d.K), m.X - rr, m.Y - rr, 2 * rr, 2 * rr); } break;
                    case OYazi y:
                        {
                            double pt = y.H * s * 1.12;
                            if (pt < 1.2) break;
                            var f = new XFont(PdfYazici.Aile, pt);
                            var m = P(y.X, y.Y);
                            var st = gx.Save();
                            gx.TranslateTransform(m.X, m.Y);
                            gx.RotateTransform(-y.Aci);
                            double tw = gx.MeasureString(y.Metin, f).Width;
                            double dx = y.Hiza == 1 ? -tw / 2 : y.Hiza == 2 ? -tw : 0;
                            double dy = y.Orta ? pt * 0.36 : 0;
                            gx.DrawString(y.Metin, f, new XSolidBrush(XColor.FromArgb(y.K.R, y.K.Gr, y.K.B)), dx, dy);
                            gx.Restore(st);
                        }
                        break;
                }
            }
        }
    }
}
