namespace CelikCati
{
    /// <summary>Form önizlemesi: çizim modelini GDI+ ile bitmap'e çizer.</summary>
    public static class CizimGdi
    {
        /// <summary>Ciz() ile aynı yerleşim: çizim koordinatından bitmap noktasına ve tersine dönüşüm.</summary>
        public static (Func<double, double, PointF> Ileri, Func<PointF, (double X, double Y)> Geri)? Donusum(RectangleF r, Cizim c, (double X0, double Y0, double X1, double Y1)? sinir = null)
        {
            var b = sinir ?? c.Sinir();
            double w = b.X1 - b.X0, h = b.Y1 - b.Y0;
            if (w <= 0 || h <= 0) return null;
            double s = Math.Min(r.Width / w, r.Height / h);
            double ox = r.X + (r.Width - w * s) / 2, oy = r.Y + (r.Height - h * s) / 2;
            return ((x, y) => new PointF((float)(ox + (x - b.X0) * s), (float)(oy + (b.Y1 - y) * s)),
                    p => (b.X0 + (p.X - ox) / s, b.Y1 - (p.Y - oy) / s));
        }

        public static void Ciz(Graphics g, RectangleF r, Cizim c, (double X0, double Y0, double X1, double Y1)? sinir = null)
        {
            var b = sinir ?? c.Sinir();
            g.SetClip(r);
            double w = b.X1 - b.X0, h = b.Y1 - b.Y0;
            if (w <= 0 || h <= 0) return;
            double s = Math.Min(r.Width / w, r.Height / h);
            double ox = r.X + (r.Width - w * s) / 2, oy = r.Y + (r.Height - h * s) / 2;
            PointF P(double x, double y) => new((float)(ox + (x - b.X0) * s), (float)(oy + (b.Y1 - y) * s));
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var kalem = new Dictionary<string, Pen>();
            Pen K(Katman k)
            {
                if (!kalem.TryGetValue(k.Ad + k.Kesik, out var p))
                {
                    kalem[k.Ad + k.Kesik] = p = new Pen(Color.FromArgb(k.R, k.Gr, k.B), Math.Max(1f, k.Kalinlik / 25f));
                    if (k.Kesik) { float d = (float)Math.Max(2, 5 * s / p.Width), b = (float)Math.Max(1.5, 2.5 * s / p.Width); p.DashPattern = new[] { d, b }; }   // DASHED, LTSCALE 10: 5 / 2,5 cm
                }
                return p;
            }
            foreach (var o in c.Ogeler)
            {
                try
                {
                    switch (o)
                    {
                        case OCizgi l: g.DrawLine(K(l.K), P(l.X1, l.Y1), P(l.X2, l.Y2)); break;
                        case OCoklu p:
                            var n = p.N.Select(q => P(q.X, q.Y)).ToArray();
                            if (n.Length < 2) break;
                            if (p.Dolu) { using var br = new SolidBrush(Color.FromArgb(p.K.R, p.K.Gr, p.K.B)); g.FillPolygon(br, n); }
                            else if (p.Kapali) g.DrawPolygon(K(p.K), n); else g.DrawLines(K(p.K), n);
                            break;
                        case OOlcu ol:
                            {
                                var pr = ol.Parcalar();
                                foreach (var (a1, b1, a2, b2) in pr.Cizgiler) g.DrawLine(K(ol.K), P(a1, b1), P(a2, b2));
                                float px = (float)(ol.H * s * 1.15);
                                if (px < 3) break;
                                using var f = new Font("Segoe UI", px, GraphicsUnit.Pixel);
                                var m = P(pr.TX, pr.TY);
                                var st = g.Save();
                                g.TranslateTransform(m.X, m.Y); g.RotateTransform((float)-pr.TAci);
                                var sz = g.MeasureString(ol.Yazi(), f);
                                using var br = new SolidBrush(Color.FromArgb(ol.K.R, ol.K.Gr, ol.K.B));
                                g.DrawString(ol.Yazi(), f, br, -sz.Width / 2, -sz.Height / 2);
                                g.Restore(st);
                            }
                            break;
case ODaire d: { var m = P(d.X, d.Y); float rr = (float)(d.R * s); g.DrawEllipse(K(d.K), m.X - rr, m.Y - rr, 2 * rr, 2 * rr); } break;
                        case OYazi y:
                            {
                                float px = (float)(y.H * s * 1.15);
                                if (px < 3) break;
                                using var f = new Font("Segoe UI", px, GraphicsUnit.Pixel);
                                var m = P(y.X, y.Y);
                                var st = g.Save();
                                g.TranslateTransform(m.X, m.Y);
                                g.RotateTransform((float)-y.Aci);
                                var sz = g.MeasureString(y.Metin, f);
                                float dx = y.Hiza == 1 ? -sz.Width / 2 : y.Hiza == 2 ? -sz.Width : 0;
                                float dy = y.Orta ? -sz.Height / 2 : -sz.Height * 0.82f;
                                using var br = new SolidBrush(Color.FromArgb(y.K.R, y.K.Gr, y.K.B));
                                g.DrawString(y.Metin, f, br, dx, dy);
                                g.Restore(st);
                            }
                            break;
                    }
                }
                catch { }
            }
            foreach (var p in kalem.Values) p.Dispose();
        }
    }
}
