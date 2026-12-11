using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using PdfSharp.Drawing;

namespace KaziRaporu
{
    /// <summary>Kesiti PDF sayfasına ölçekli çizer (standart ölçek: 1/25, 1/50, 1/75, 1/100 …).</summary>
    public static class KesitPdf
    {
        private const double Mm = 72.0 / 25.4;
        private static readonly int[] Olcekler = { 20, 25, 50, 75, 100, 125, 150, 200, 250 };

        public static double Ciz(XGraphics g, KesitCizim k, double x0, double y0, double w, double h)
        {
            double bw = k.MaxX - k.MinX, bh = k.MaxY - k.MinY;
            double sigan = Math.Min(w / bw, (h - 8 * Mm) / bh);            // pt / m
            int olcek = Olcekler.FirstOrDefault(n => 1000 * Mm / n <= sigan, 500);
            double s = 1000 * Mm / olcek;
            double ox = x0 + (w - bw * s) / 2 - k.MinX * s, oy = y0 + 8 * Mm + k.MaxY * s;
            XPoint P(double x, double y) => new(ox + x * s, oy - y * s);
            double fh = k.YaziH * s;

            var baslikF = new XFont("Calibri", 11, XFontStyleEx.Bold);
            var bas = $"ŞEVLİ KAZI KESİTİ   Ö: 1/{olcek}";
            g.DrawString(bas, baslikF, XBrushes.Black, x0 + (w - g.MeasureString(bas, baslikF).Width) / 2, y0, XStringFormats.TopLeft);

            foreach (var a in k.Alanlar)
            {
                var pts = a.Noktalar.Select(p => P(p.X, p.Y)).ToArray();
                var renk = a.K switch
                {
                    Kalem.Zemin => XColor.FromArgb(236, 224, 200),
                    Kalem.Temel => XColor.FromArgb(205, 205, 205),
                    Kalem.Grobeton => XColor.FromArgb(160, 160, 160),
                    _ => XColors.White,
                };
                g.DrawPolygon(new XPen(XColors.Black, a.K == Kalem.Zemin ? 0 : 0.6) { Width = a.K == Kalem.Zemin ? 0.01 : 0.6 }, new XSolidBrush(renk), pts, XFillMode.Winding);
                if (a.K == Kalem.Zemin)
                {
                    // Zemin taraması (45°)
                    var st = g.Save();
                    var path = new XGraphicsPath(); path.AddPolygon(pts);
                    g.IntersectClip(path);
                    var kalem = new XPen(XColor.FromArgb(170, 140, 95), 0.4);
                    double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
                    for (double xx = minX - (maxY - minY); xx < maxX; xx += 2.6 * Mm)
                        g.DrawLine(kalem, xx, maxY, xx + (maxY - minY), minY);
                    g.Restore(st);
                }
            }

            foreach (var c in k.Cizgiler)
            {
                var pen = c.K switch
                {
                    Kalem.Kazi => new XPen(XColors.Black, 1.4),
                    Kalem.TabiiZemin => new XPen(XColor.FromArgb(120, 90, 50), 0.8) { DashStyle = XDashStyle.Dash },
                    Kalem.Kesik => new XPen(XColors.Black, 0.6),
                    _ => new XPen(XColors.Black, 0.6),
                };
                g.DrawLine(pen, P(c.X1, c.Y1), P(c.X2, c.Y2));
            }

            var of = new XFont("Calibri", Math.Max(6.5, fh * 0.9));
            var op = new XPen(XColor.FromArgb(30, 60, 150), 0.5);
            foreach (var o in k.Olculer)
            {
                double d = 2.6 * k.YaziH;
                var a1 = P(o.X1, o.Y1); var a2 = P(o.X2, o.Y2);
                var b1 = P(o.X1 + o.Ox * d, o.Y1 + o.Oy * d); var b2 = P(o.X2 + o.Ox * d, o.Y2 + o.Oy * d);
                g.DrawLine(op, a1, b1); g.DrawLine(op, a2, b2); g.DrawLine(op, b1, b2);
                double t = 1.2 * Mm;
                foreach (var b in new[] { b1, b2 }) g.DrawLine(op, b.X - t, b.Y + t, b.X + t, b.Y - t);
                var m = new XPoint((b1.X + b2.X) / 2, (b1.Y + b2.Y) / 2);
                var sz = g.MeasureString(o.Metin, of);
                var br = new XSolidBrush(XColor.FromArgb(30, 60, 150));
                if (Math.Abs(o.Ox) > 0.5)
                {
                    var st = g.Save();
                    g.RotateAtTransform(-90, m);
                    g.DrawString(o.Metin, of, br, m.X - sz.Width / 2, m.Y - sz.Height - 0.6 * Mm * Math.Sign(o.Ox) * 0 - (o.Ox > 0 ? -sz.Height - 0.5 * Mm : 0.5 * Mm), XStringFormats.TopLeft);
                    g.Restore(st);
                }
                else
                    g.DrawString(o.Metin, of, br, m.X - sz.Width / 2, o.Oy < 0 ? m.Y + 0.5 * Mm : m.Y - sz.Height - 0.5 * Mm, XStringFormats.TopLeft);
            }

            foreach (var y in k.Yazilar)
            {
                var f = new XFont("Calibri", Math.Max(6.5, y.H * s), XFontStyleEx.Bold);
                var sz = g.MeasureString(y.Metin, f);
                var p = P(y.X, y.Y);
                double x = y.Hiza == 1 ? p.X - sz.Width / 2 : y.Hiza == 2 ? p.X - sz.Width : p.X;
                g.DrawString(y.Metin, f, XBrushes.Black, x, p.Y - sz.Height, XStringFormats.TopLeft);
            }
            return 8 * Mm + bh * s;
        }
    }

    /// <summary>Kesiti AutoCAD DWG olarak yazar (cm, BEYKENT katmanları; ölçüler çizgi + yazı).</summary>
    public static class KesitDwg
    {
        public static void Yaz(KesitCizim k, Girdi g, Karar kr, string yol)
        {
            var doc = new CadDocument();
            doc.Header.Version = ACadVersion.AC1027;
            var stil = new TextStyle("BEYKENT") { Filename = "arial.ttf" };
            doc.TextStyles.Add(stil);
            if (!doc.AppIds.TryGetValue("ACAD", out var acad)) { acad = new AppId("ACAD"); doc.AppIds.Add(acad); }
            stil.ExtendedData.Add(acad, new ACadSharp.XData.ExtendedData(new ACadSharp.XData.ExtendedDataRecord[]
                { new ACadSharp.XData.ExtendedDataString("Arial"), new ACadSharp.XData.ExtendedDataInteger32(0) }));
            Layer L(string ad, short renk) { var l = new Layer(ad) { Color = new ACadSharp.Color(renk) }; doc.Layers.Add(l); return l; }
            var lKazi = L("KAZI SEV (BEYKENT)", 1);
            var lZemin = L("TABII ZEMIN (BEYKENT)", 34);
            var lTemel = L("TEMEL (BEYKENT)", 3);
            var lOlcu = L("OLCU (BEYKENT)", 5);
            var lYazi = L("YAZI (BEYKENT)", 7);
            var lTarama = L("TARAMA (BEYKENT)", 8);
            const double S = 100; // m → cm
            XYZ P(double x, double y) => new(x * S, y * S, 0);

            void Cizgi(double x1, double y1, double x2, double y2, Layer l) =>
                doc.Entities.Add(new Line { StartPoint = P(x1, y1), EndPoint = P(x2, y2), Layer = l });
            // Hizalı TEXT AutoCAD açılışında konumlanmadığından tek satır MTEXT (satır aralığı AtLeast: AUDIT temiz)
            void Yazi(double x, double y, string m, double h, int hiza, Layer l, double aci = 0) =>
                doc.Entities.Add(new MText
                {
                    Value = m.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}"),
                    Height = h * S, Style = stil, Layer = l, InsertPoint = P(x, y), RectangleWidth = 0,
                    AttachmentPoint = hiza == 1 ? AttachmentPointType.BottomCenter : hiza == 2 ? AttachmentPointType.BottomRight : AttachmentPointType.BottomLeft,
                    AlignmentPoint = new XYZ(Math.Cos(aci), Math.Sin(aci), 0),
                    LineSpacingStyle = LineSpacingStyleType.AtLeast, LineSpacing = 1,
                });

            foreach (var a in k.Alanlar)
            {
                var pl = new LwPolyline { IsClosed = true, Layer = a.K == Kalem.Zemin ? lTarama : lTemel };
                foreach (var p in a.Noktalar) pl.Vertices.Add(new LwPolyline.Vertex(new XY(p.X * S, p.Y * S)));
                doc.Entities.Add(pl);
            }
            foreach (var c in k.Cizgiler)
                Cizgi(c.X1, c.Y1, c.X2, c.Y2, c.K == Kalem.Kazi ? lKazi : c.K == Kalem.TabiiZemin ? lZemin : lTemel);
            foreach (var o in k.Olculer)
            {
                double d = 2.6 * k.YaziH, t = 0.5 * k.YaziH;
                double bx1 = o.X1 + o.Ox * d, by1 = o.Y1 + o.Oy * d, bx2 = o.X2 + o.Ox * d, by2 = o.Y2 + o.Oy * d;
                Cizgi(o.X1, o.Y1, bx1, by1, lOlcu); Cizgi(o.X2, o.Y2, bx2, by2, lOlcu); Cizgi(bx1, by1, bx2, by2, lOlcu);
                Cizgi(bx1 - t, by1 - t, bx1 + t, by1 + t, lOlcu); Cizgi(bx2 - t, by2 - t, bx2 + t, by2 + t, lOlcu);
                double mx = (bx1 + bx2) / 2, my = (by1 + by2) / 2;
                if (Math.Abs(o.Ox) > 0.5) Yazi(mx + (o.Ox > 0 ? 1.4 : -0.4) * k.YaziH * 0.9, my, o.Metin, k.YaziH * 0.9, 1, lOlcu, Math.PI / 2);
                else Yazi(mx, o.Oy < 0 ? my - 1.4 * k.YaziH : my + 0.4 * k.YaziH, o.Metin, k.YaziH * 0.9, 1, lOlcu);
            }
            foreach (var y in k.Yazilar) Yazi(y.X, y.Y, y.Metin, y.H, y.Hiza, lYazi);
            Yazi((k.MinX + k.MaxX) / 2, k.MaxY + 1.5 * k.YaziH, "ŞEVLİ KAZI KESİTİ", 1.6 * k.YaziH, 1, lYazi);
            Yazi((k.MinX + k.MaxX) / 2, k.MinY - 1.2 * k.YaziH,
                $"{g.Mahalle.ToUpper(new System.Globalization.CultureInfo("tr-TR"))} MAH. {g.Ada} ADA {g.Parsel} PARSEL  -  KAZI DERİNLİĞİ {Rapor.M(kr.D)} m, ŞEV {kr.Alfa:0}°{(kr.Palye > 0 ? $", {kr.Palye} PALYE {Rapor.M(g.PalyeGenisligi)} m" : "")}", k.YaziH, 1, lYazi);

            using var w = new DwgWriter(yol, doc);
            w.Write();
        }
    }
}
