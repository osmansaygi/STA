// MIMARISTA Monolit simgesi: beton döşeme plağı üstünde kobalt aks ızgarası, kesişimde beton kolon, turuncu "dışa aktar" oku (mimari → STA4).
// Kullanım: Ikon <çıktı klasörü>  → ba_mimarista_monolit.png (256) + ba_mimarista.png (32)
using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
string cikti = args.Length > 0 ? args[0] : ".";
Color ust = Color.FromArgb(243, 230, 205), on = Color.FromArgb(226, 208, 174), yan = Color.FromArgb(205, 185, 148);
Color cizgi = Color.FromArgb(110, 94, 70), mavi = Color.FromArgb(30, 78, 214), turuncu = Color.FromArgb(244, 122, 24), turuncuK = Color.FromArgb(200, 92, 14);
PointF O = new PointF(118, 168);
PointF P(double s, double t, double z) => new PointF((float)(O.X + s * 0.866 - t * 0.866), (float)(O.Y + s * 0.5 + t * 0.5 - z));
using var bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
    using var kalem = new Pen(cizgi, 5f) { LineJoin = LineJoin.Round };
    void Yuz(Color c, Pen k, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); g.DrawPolygon(k, p); }
    // döşeme plağı
    double a = 66, z0 = -20;
    Yuz(ust, kalem, P(-a, -a, 0), P(a, -a, 0), P(a, a, 0), P(-a, a, 0));
    Yuz(on, kalem, P(-a, a, z0), P(a, a, z0), P(a, a, 0), P(-a, a, 0));
    Yuz(yan, kalem, P(a, -a, z0), P(a, a, z0), P(a, a, 0), P(a, -a, 0));
    // kobalt aks ızgarası (çizgi–nokta–çizgi)
    using (var mp = new Pen(mavi, 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, DashCap = DashCap.Round, DashPattern = new float[] { 2.4f, 1.1f, 0.3f, 1.1f } })
    {
        g.DrawLine(mp, P(-a + 8, -22, 0), P(a - 8, -22, 0));
        g.DrawLine(mp, P(-a + 8, 30, 0), P(a - 8, 30, 0));
        g.DrawLine(mp, P(-24, -a + 8, 0), P(-24, a - 8, 0));
        g.DrawLine(mp, P(30, -a + 8, 0), P(30, a - 8, 0));
    }
    // aks kesişiminde beton kolon
    double k0 = 12, h = 74, cx = 30, cy = 30;
    using (var ince = new Pen(cizgi, 4.5f) { LineJoin = LineJoin.Round })
    {
        Yuz(on, ince, P(cx - k0, cy + k0, 0), P(cx + k0, cy + k0, 0), P(cx + k0, cy + k0, h), P(cx - k0, cy + k0, h));
        Yuz(yan, ince, P(cx + k0, cy - k0, 0), P(cx + k0, cy + k0, 0), P(cx + k0, cy + k0, h), P(cx + k0, cy - k0, h));
        Yuz(ust, ince, P(cx - k0, cy - k0, h), P(cx + k0, cy - k0, h), P(cx + k0, cy + k0, h), P(cx - k0, cy + k0, h));
    }
    // turuncu aktarım oku: sağ üste (STA4'e gönder)
    using (var ok = new SolidBrush(turuncu))
    using (var okK = new Pen(turuncuK, 4f) { LineJoin = LineJoin.Round })
    {
        float x0 = 150, y0 = 62, w = 13, L = 46, bas = 30;
        var o1 = new[] { new PointF(x0, y0 - w), new PointF(x0 + L, y0 - w), new PointF(x0 + L, y0 - bas), new PointF(x0 + L + 40, y0),
                         new PointF(x0 + L, y0 + bas), new PointF(x0 + L, y0 + w), new PointF(x0, y0 + w) };
        g.FillPolygon(ok, o1); g.DrawPolygon(okK, o1);
    }
}
bmp.Save(Path.Combine(cikti, "ba_mimarista_monolit.png"), ImageFormat.Png);
int bx0 = 256, by0 = 256, bx1 = 0, by1 = 0;
for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (bmp.GetPixel(x, y).A >= 48) { bx0 = Math.Min(bx0, x); by0 = Math.Min(by0, y); bx1 = Math.Max(bx1, x); by1 = Math.Max(by1, y); }
var src = Rectangle.FromLTRB(bx0, by0, bx1 + 1, by1 + 1); double k = 30.0 / Math.Max(src.Width, src.Height);
int w2 = (int)Math.Round(src.Width * k), h2 = (int)Math.Round(src.Height * k);
using var kucuk = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(kucuk)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle((32 - w2) / 2, (32 - h2) / 2, w2, h2), src, GraphicsUnit.Pixel); }
kucuk.Save(Path.Combine(cikti, "ba_mimarista.png"), ImageFormat.Png);
Console.WriteLine($"OK kırpma {src}");
