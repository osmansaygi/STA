// KALIPDUZELT Monolit simgesi: beton döşeme plağı + turuncu çerçeveli yeni çıkma (değişen kat sınırı) + şaft boşluğu
// + plaktan çıkmaya uzanan kobalt donatı çubukları.
// Kullanım: Ikon <çıktı klasörü>  → kalip_duzelt_monolit.png (256) + ba_kalipduzelt.png (32)
using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
string cikti = args.Length > 0 ? args[0] : ".";
Color ust = Color.FromArgb(243, 230, 205), on = Color.FromArgb(226, 208, 174), yan = Color.FromArgb(205, 185, 148), dip = Color.FromArgb(150, 130, 98);
Color cizgi = Color.FromArgb(110, 94, 70), mavi = Color.FromArgb(30, 78, 214), turuncu = Color.FromArgb(244, 122, 24);
PointF O = new PointF(118, 96);
PointF P(double s, double t, double z) => new PointF((float)(O.X + s * 0.866 - t * 0.866), (float)(O.Y + s * 0.5 + t * 0.5 - z));
using var bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
    using var kalem = new Pen(cizgi, 5f) { LineJoin = LineJoin.Round };
    void Yuz(Color c, Pen k, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); g.DrawPolygon(k, p); }
    double a = 62, z0 = -24;
    // çıkma (yeni kat sınırı): plağın +s yüzünden dışarı
    double c0 = -6, c1 = 46, cs = a + 44;
    // döşeme plağı
    Yuz(ust, kalem, P(-a, -a, 0), P(a, -a, 0), P(a, a, 0), P(-a, a, 0));
    Yuz(on, kalem, P(-a, a, z0), P(a, a, z0), P(a, a, 0), P(-a, a, 0));
    Yuz(yan, kalem, P(a, -a, z0), P(a, a, z0), P(a, a, 0), P(a, -a, 0));
    // çıkma gövdesi
    Yuz(ust, kalem, P(a, c0, 0), P(cs, c0, 0), P(cs, c1, 0), P(a, c1, 0));
    Yuz(on, kalem, P(a, c1, z0), P(cs, c1, z0), P(cs, c1, 0), P(a, c1, 0));
    Yuz(yan, kalem, P(cs, c0, z0), P(cs, c1, z0), P(cs, c1, 0), P(cs, c0, 0));
    // şaft boşluğu
    double b0 = -40, b1 = -4, d0 = -44, d1 = -8;
    using (var ince = new Pen(cizgi, 4f) { LineJoin = LineJoin.Round })
    {
        Yuz(dip, ince, P(b0, d0, z0), P(b1, d0, z0), P(b1, d1, z0), P(b0, d1, z0));
        Yuz(yan, ince, P(b0, d0, z0), P(b1, d0, z0), P(b1, d0, 0), P(b0, d0, 0));
        Yuz(on, ince, P(b0, d0, z0), P(b0, d1, z0), P(b0, d1, 0), P(b0, d0, 0));
        g.DrawPolygon(ince, new[] { P(b0, d0, 0), P(b1, d0, 0), P(b1, d1, 0), P(b0, d1, 0) });
    }
    // donatı: plaktan çıkmaya uzanan iki çubuk + dik bir çubuk
    using (var mp = new Pen(mavi, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
    {
        g.DrawLines(mp, new[] { P(-a + 12, 8, 0), P(cs - 10, 8, 0) });
        g.DrawLines(mp, new[] { P(-a + 12, 32, 0), P(cs - 10, 32, 0) });
        g.DrawLines(mp, new[] { P(20, -a + 12, 0), P(20, a - 12, 0) });
    }
    // yeni sınır vurgusu
    using (var tk = new Pen(turuncu, 9f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
        g.DrawLines(tk, new[] { P(a, c0, 0), P(cs, c0, 0), P(cs, c1, 0), P(a, c1, 0) });
}
bmp.Save(Path.Combine(cikti, "kalip_duzelt_monolit.png"), ImageFormat.Png);
int x0 = 256, y0 = 256, x1 = 0, y1 = 0;
for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (bmp.GetPixel(x, y).A >= 48) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
var src = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1); double kk = 30.0 / Math.Max(src.Width, src.Height);
int ww = (int)Math.Round(src.Width * kk), hh = (int)Math.Round(src.Height * kk);
using var kucuk = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(kucuk)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle((32 - ww) / 2, (32 - hh) / 2, ww, hh), src, GraphicsUnit.Pixel); }
kucuk.Save(Path.Combine(cikti, "ba_kalipduzelt.png"), ImageFormat.Png);
// Önizleme: 32 pikselin 8 kat büyütülmüşü (koyu ve açık zemin).
using var onz = new Bitmap(560, 280, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(onz))
{
    g.Clear(Color.FromArgb(49, 52, 56)); g.FillRectangle(Brushes.WhiteSmoke, 280, 0, 280, 280);
    g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
    g.DrawImage(kucuk, new Rectangle(12, 12, 256, 256)); g.DrawImage(kucuk, new Rectangle(292, 12, 256, 256));
    g.DrawImage(kucuk, new Rectangle(4, 4, 32, 32)); g.DrawImage(kucuk, new Rectangle(284, 4, 32, 32));
}
onz.Save(Path.Combine(cikti, "onizleme.png"), ImageFormat.Png);
Console.WriteLine($"OK kırpma {src}");
