// RADYEILAVEZARF Monolit simgesi: izometrik radye plağı; üst yüzde kobalt ana donatı, turuncu ilave zarf
// dikdörtgenleri (ısı dolgusu yok) ve içlerinde kobalt ilave çubukları. Kullanım: IkonUret <çıktı klasörü>
using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
string cikti = args.Length > 0 ? args[0] : ".";
Color ust = Color.FromArgb(243, 230, 205), on = Color.FromArgb(226, 208, 174), yan = Color.FromArgb(205, 185, 148);
Color cizgi = Color.FromArgb(110, 94, 70), mavi = Color.FromArgb(30, 78, 214), turuncu = Color.FromArgb(244, 122, 24);
PointF O = new PointF(128, 124);
const double K = 0.74;
PointF P(double s, double t, double z) => new PointF((float)(O.X + K * (s * 0.866 - t * 0.866)), (float)(O.Y + K * (s * 0.5 + t * 0.5 - z)));
using var bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
    using var kalem = new Pen(cizgi, 5f) { LineJoin = LineJoin.Round };
    void Yuz(Color c, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); g.DrawPolygon(kalem, p); }
    double s0 = -80, s1 = 80, t0 = -80, t1 = 80, z0 = -12, z1 = 12;
    Yuz(ust, P(s0, t0, z1), P(s1, t0, z1), P(s1, t1, z1), P(s0, t1, z1));
    Yuz(on, P(s0, t1, z0), P(s1, t1, z0), P(s1, t1, z1), P(s0, t1, z1));
    Yuz(yan, P(s1, t0, z0), P(s1, t1, z0), P(s1, t1, z1), P(s1, t0, z1));
    // ana donatı (ince kobalt, X yönü)
    using (var mp = new Pen(Color.FromArgb(150, mavi), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        foreach (double t in new[] { -55.0, -18.0, 18.0, 55.0 }) g.DrawLine(mp, P(s0 + 10, t, z1), P(s1 - 10, t, z1));
    // ilave zarfları: turuncu çerçeve, içinde kalın kobalt ilave çubukları
    void Zarf(double a0, double a1, double b0, double b1, int n)
    {
        PointF[] k = { P(a0, b0, z1), P(a1, b0, z1), P(a1, b1, z1), P(a0, b1, z1) };
        using (var zb = new SolidBrush(Color.FromArgb(70, turuncu))) g.FillPolygon(zb, k);
        using (var ip = new Pen(mavi, 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            for (int i = 0; i < n; i++)
            {
                double t = b0 + (b1 - b0) * (i + 1) / (n + 1);
                g.DrawLine(ip, P(a0 + 7, t, z1), P(a1 - 7, t, z1));
            }
        using var zp = new Pen(turuncu, 7f) { LineJoin = LineJoin.Round };
        g.DrawPolygon(zp, k);
    }
    Zarf(-62, 10, -64, -14, 2);
    Zarf(-6, 64, 6, 62, 3);
}
bmp.Save(Path.Combine(cikti, "radye_ilave_zarf_monolit.png"), ImageFormat.Png);
int x0 = 256, y0 = 256, x1 = 0, y1 = 0;
for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (bmp.GetPixel(x, y).A >= 48) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
var src = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1); double kk = 30.0 / Math.Max(src.Width, src.Height);
int w = (int)Math.Round(src.Width * kk), h = (int)Math.Round(src.Height * kk);
using var kucuk = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(kucuk)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle((32 - w) / 2, (32 - h) / 2, w, h), src, GraphicsUnit.Pixel); }
kucuk.Save(Path.Combine(cikti, "radye_ilave_zarf_32.png"), ImageFormat.Png);
using var buyuk = new Bitmap(128, 128); using (var g = Graphics.FromImage(buyuk)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.Clear(Color.FromArgb(59, 68, 83)); g.DrawImage(kucuk, 0, 0, 128, 128); }
buyuk.Save(Path.Combine(cikti, "radye_ilave_zarf_32x4.png"), ImageFormat.Png);
Console.WriteLine($"OK kırpma {src}");
