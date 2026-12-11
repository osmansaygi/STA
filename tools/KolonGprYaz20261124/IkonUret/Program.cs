// GPRDUZELT Monolit simgesi: izometrik fildişi kolon + kiriş, kobalt donatılar; sağda rapor (GPR) sayfası,
// turuncu tablo satırları ve kolondan sayfaya turuncu ok. Kullanım: IkonUret <çıktı klasörü>
using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
string cikti = args.Length > 0 ? args[0] : ".";
Color ust = Color.FromArgb(243, 230, 205), on = Color.FromArgb(226, 208, 174), yan = Color.FromArgb(205, 185, 148);
Color cizgi = Color.FromArgb(110, 94, 70), mavi = Color.FromArgb(30, 78, 214), turuncu = Color.FromArgb(244, 122, 24);
Color kagit = Color.FromArgb(250, 246, 236);
PointF O = new PointF(110, 150);
const double K = 0.80;
PointF P(double s, double t, double z) => new PointF((float)(O.X + K * (s * 0.866 - t * 0.866)), (float)(O.Y + K * (s * 0.5 + t * 0.5 - z)));
using var bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
    using var kalem = new Pen(cizgi, 5f) { LineJoin = LineJoin.Round };
    void Yuz(Color c, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); g.DrawPolygon(kalem, p); }
    double a = 34, z0 = -60, z1 = 110;
    // kolon gövdesi
    Yuz(on, P(-a, a, z0), P(a, a, z0), P(a, a, z1), P(-a, a, z1));
    Yuz(yan, P(a, -a, z0), P(a, a, z0), P(a, a, z1), P(a, -a, z1));
    Yuz(ust, P(-a, -a, z1), P(a, -a, z1), P(a, a, z1), P(-a, a, z1));
    // kiriş kolu (kolonun sol üstünden sola uzanır)
    double kGen = 22, kz0 = z1 - 46;
    Yuz(on, P(-a - 70, a - 6, kz0), P(-a, a - 6, kz0), P(-a, a - 6, z1), P(-a - 70, a - 6, z1));
    Yuz(ust, P(-a - 70, a - 6 - kGen * 2, z1), P(-a, a - 6 - kGen * 2, z1), P(-a, a - 6, z1), P(-a - 70, a - 6, z1));
    using (var kp = new Pen(mavi, 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
    { g.DrawLine(kp, P(-a - 62, a - 6, z1 - 10), P(-a + 4, a - 6, z1 - 10)); g.DrawLine(kp, P(-a - 62, a - 6, kz0 + 10), P(-a + 4, a - 6, kz0 + 10)); }
    // düşey donatılar (ön ve yan yüzde, üstten filiz)
    using (var dp = new Pen(mavi, 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
    {
        foreach (double s in new[] { -20.0, 20.0 }) g.DrawLine(dp, P(s, a, z0 + 14), P(s, a, z1 + 26));
        g.DrawLine(dp, P(a, -10, z0 + 14), P(a, -10, z1 + 26));
    }
    using (var ep = new Pen(Color.FromArgb(170, mavi), 3.5f))
        foreach (double z in new[] { -30.0, 10.0, 50.0, 90.0 }) { g.DrawLine(ep, P(-a + 6, a, z), P(a, a, z)); g.DrawLine(ep, P(a, a, z), P(a, -a + 6, z)); }
    // rapor sayfası
    var sayfa = new RectangleF(150, 70, 90, 116);
    var kose = new PointF[] { new(sayfa.Left, sayfa.Top), new(sayfa.Right - 24, sayfa.Top), new(sayfa.Right, sayfa.Top + 24), new(sayfa.Right, sayfa.Bottom), new(sayfa.Left, sayfa.Bottom) };
    using (var kb = new SolidBrush(kagit)) g.FillPolygon(kb, kose);
    g.DrawPolygon(kalem, kose);
    g.DrawLines(kalem, new PointF[] { new(sayfa.Right - 24, sayfa.Top), new(sayfa.Right - 24, sayfa.Top + 24), new(sayfa.Right, sayfa.Top + 24) });
    using (var gp = new Pen(cizgi, 4f)) foreach (float y in new[] { 112f, 136f, 160f }) g.DrawLine(gp, sayfa.Left + 12, y, sayfa.Right - 12, y);
    using (var tp = new Pen(turuncu, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(tp, sayfa.Left + 14, 124, sayfa.Right - 14, 124);
    using (var mp = new Pen(mavi, 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(mp, sayfa.Left + 14, 92, sayfa.Left + 44, 92);
    // kolondan sayfaya ok
    using (var op = new Pen(turuncu, 10f) { StartCap = LineCap.Round, EndCap = LineCap.Flat })
    { op.CustomEndCap = new AdjustableArrowCap(2.6f, 2.4f, true); g.DrawLine(op, 112, 204, 172, 204); }
}
bmp.Save(Path.Combine(cikti, "gpr_duzelt_monolit.png"), ImageFormat.Png);
int x0 = 256, y0 = 256, x1 = 0, y1 = 0;
for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (bmp.GetPixel(x, y).A >= 48) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
var src = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1); double kk = 30.0 / Math.Max(src.Width, src.Height);
int w = (int)Math.Round(src.Width * kk), h = (int)Math.Round(src.Height * kk);
using var kucuk = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(kucuk)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle((32 - w) / 2, (32 - h) / 2, w, h), src, GraphicsUnit.Pixel); }
kucuk.Save(Path.Combine(cikti, "gpr_duzelt_32.png"), ImageFormat.Png);
using var buyuk = new Bitmap(128, 128); using (var g = Graphics.FromImage(buyuk)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.Clear(Color.FromArgb(59, 68, 83)); g.DrawImage(kucuk, 0, 0, 128, 128); }
buyuk.Save(Path.Combine(cikti, "gpr_duzelt_32x4.png"), ImageFormat.Png);
Console.WriteLine($"OK kırpma {src}");
