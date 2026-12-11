// KALIPKESIT Monolit simgesi: iki sarkık kirişli beton döşeme parçası; kesilen ön yüz (kesit) kobalt taramalı,
// kesim hattı turuncu çizgi + iki uçta bakış yönü okları.
// Kullanım: Ikon <çıktı klasörü>  → ba_kalipkesit_monolit.png (256) + ba_kalipkesit.png (32) + onizleme32x4.png
using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
string cikti = args.Length > 0 ? args[0] : ".";
Color ust = Color.FromArgb(243, 230, 205), on = Color.FromArgb(226, 208, 174), yan = Color.FromArgb(205, 185, 148);
Color cizgi = Color.FromArgb(110, 94, 70), mavi = Color.FromArgb(30, 78, 214), turuncu = Color.FromArgb(244, 122, 24), turuncuK = Color.FromArgb(200, 92, 14);
PointF O = new PointF(124, 112);
PointF P(double s, double t, double z) => new PointF((float)(O.X + s * 0.866 - t * 0.866), (float)(O.Y + s * 0.5 + t * 0.5 - z));
using var bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
    using var kalem = new Pen(cizgi, 5f) { LineJoin = LineJoin.Round };
    void Yuz(Color c, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); g.DrawPolygon(kalem, p); }
    double s0 = -58, s1 = 40, tA = -66, tB = 66, d = 18, hb = -40;
    double[][] kir = { new double[] { -48, -24 }, new double[] { 20, 44 } };
    // kiriş yan yüzleri (döşeme altında, +t yüzü görünür)
    foreach (var k in kir) Yuz(yan, P(s0, k[1], hb), P(s1, k[1], hb), P(s1, k[1], 0), P(s0, k[1], 0));
    // döşeme sol ön yüzü ve üst yüzü
    Yuz(yan, P(s0, tB, 0), P(s1, tB, 0), P(s1, tB, d), P(s0, tB, d));
    Yuz(ust, P(s0, tA, d), P(s1, tA, d), P(s1, tB, d), P(s0, tB, d));
    // kesit yüzü (s = s1): döşeme + iki kiriş sarkması
    var prof = new (double t, double z)[] { (tA, d), (tB, d), (tB, 0), (kir[1][1], 0), (kir[1][1], hb), (kir[1][0], hb), (kir[1][0], 0),
        (kir[0][1], 0), (kir[0][1], hb), (kir[0][0], hb), (kir[0][0], 0), (tA, 0) };
    var yuz = prof.Select(q => P(s1, q.t, q.z)).ToArray();
    using (var b = new SolidBrush(on)) g.FillPolygon(b, yuz);
    using (var yol = new GraphicsPath()) { yol.AddPolygon(yuz); var eski = g.Clip; g.SetClip(yol);
        using (var tp = new Pen(mavi, 5f)) for (int x = -260; x < 300; x += 17) g.DrawLine(tp, x, 256, x + 256, 0);
        g.Clip = eski; }
    g.DrawPolygon(kalem, yuz);
    // turuncu kesim hattı + bakış okları
    using (var op = new Pen(turuncu, 9f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        g.DrawLine(op, P(s1 - 8, tA - 16, d), P(s1 - 8, tB + 16, d));
    using (var ok = new SolidBrush(turuncu)) using (var okK = new Pen(turuncuK, 4f) { LineJoin = LineJoin.Round })
        foreach (double t in new[] { tA - 16, tB + 16 })
        {
            var u = new[] { P(s1 - 8, t - 16, d), P(s1 - 8, t + 16, d), P(s1 + 24, t, d) };
            g.FillPolygon(ok, u); g.DrawPolygon(okK, u);
        }
}
bmp.Save(Path.Combine(cikti, "ba_kalipkesit_monolit.png"), ImageFormat.Png);
int bx0 = 256, by0 = 256, bx1 = 0, by1 = 0;
for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (bmp.GetPixel(x, y).A >= 48) { bx0 = Math.Min(bx0, x); by0 = Math.Min(by0, y); bx1 = Math.Max(bx1, x); by1 = Math.Max(by1, y); }
var src = Rectangle.FromLTRB(bx0, by0, bx1 + 1, by1 + 1); double k2 = 30.0 / Math.Max(src.Width, src.Height);
int w2 = (int)Math.Round(src.Width * k2), h2 = (int)Math.Round(src.Height * k2);
using var kucuk = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(kucuk)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle((32 - w2) / 2, (32 - h2) / 2, w2, h2), src, GraphicsUnit.Pixel); }
kucuk.Save(Path.Combine(cikti, "ba_kalipkesit.png"), ImageFormat.Png);
using var buyuk = new Bitmap(128, 128); using (var g = Graphics.FromImage(buyuk)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(kucuk, new Rectangle(0, 0, 128, 128)); }
buyuk.Save(Path.Combine(cikti, "onizleme32x4.png"), ImageFormat.Png);
Console.WriteLine($"OK kırpma {src}");
