// KOLONOLCUDUZELT Monolit simgesi: beton plak üstünde beton kolon, kolondan geçen kobalt aks,
// kolonun ön yüzünde turuncu kaçıklık ölçüsü (iki parça) ve aksın kaydığını anlatan turuncu çift ok.
// Kullanım: Ikon <çıktı klasörü>  → ba_kolonolcuduzelt_monolit.png (256) + ba_kolonolcuduzelt.png (32)
using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging;
string cikti = args.Length > 0 ? args[0] : ".";
Color ust = Color.FromArgb(243, 230, 205), on = Color.FromArgb(226, 208, 174), yan = Color.FromArgb(205, 185, 148);
Color cizgi = Color.FromArgb(110, 94, 70), mavi = Color.FromArgb(30, 78, 214), turuncu = Color.FromArgb(244, 122, 24), turuncuK = Color.FromArgb(200, 92, 14);
PointF O = new PointF(128, 150);
PointF P(double s, double t, double z) => new PointF((float)(O.X + s * 0.866 - t * 0.866), (float)(O.Y + s * 0.5 + t * 0.5 - z));
using var bmp = new Bitmap(256, 256, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(bmp))
{
    g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
    using var kalem = new Pen(cizgi, 5f) { LineJoin = LineJoin.Round };
    void Yuz(Color c, Pen k, params PointF[] p) { using var b = new SolidBrush(c); g.FillPolygon(b, p); g.DrawPolygon(k, p); }
    // döşeme plağı
    double a = 72, z0 = -18;
    Yuz(ust, kalem, P(-a, -a, 0), P(a, -a, 0), P(a, a, 0), P(-a, a, 0));
    Yuz(on, kalem, P(-a, a, z0), P(a, a, z0), P(a, a, 0), P(-a, a, 0));
    Yuz(yan, kalem, P(a, -a, z0), P(a, a, z0), P(a, a, 0), P(a, -a, 0));
    // kobalt aks (t doğrultusunda), kolonun içinden kaçık geçer
    double kx = 14, ky = -22, kw = 26, kd = 18, h = 42, aksS = kx + 9;
    using (var mp = new Pen(mavi, 10f) { StartCap = LineCap.Round, EndCap = LineCap.Round, DashCap = DashCap.Round, DashPattern = new float[] { 2.4f, 1.1f, 0.3f, 1.1f } })
        g.DrawLine(mp, P(aksS, -a + 8, 0), P(aksS, a - 8, 0));
    // beton kolon
    using (var ince = new Pen(cizgi, 4.5f) { LineJoin = LineJoin.Round })
    {
        Yuz(on, ince, P(kx - kw, ky + kd, 0), P(kx + kw, ky + kd, 0), P(kx + kw, ky + kd, h), P(kx - kw, ky + kd, h));
        Yuz(yan, ince, P(kx + kw, ky - kd, 0), P(kx + kw, ky + kd, 0), P(kx + kw, ky + kd, h), P(kx + kw, ky - kd, h));
        Yuz(ust, ince, P(kx - kw, ky - kd, h), P(kx + kw, ky - kd, h), P(kx + kw, ky + kd, h), P(kx - kw, ky + kd, h));
    }
    // aksın kolon üstündeki izi
    using (var mp2 = new Pen(mavi, 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        g.DrawLine(mp2, P(aksS, ky - kd, h), P(aksS, ky + kd, h));
    // turuncu kaçıklık ölçüsü: kolonun ön yüzü önünde, aksla bölünmüş iki parça
    double dt = ky + kd + 30;
    using (var op = new Pen(turuncuK, 7f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
    {
        g.DrawLine(op, P(kx - kw, dt, 0), P(kx + kw, dt, 0));
        foreach (double s in new[] { kx - kw, aksS, kx + kw })
        {
            g.DrawLine(op, P(s, ky + kd + 4, 0), P(s, dt + 7, 0));
            g.DrawLine(op, P(s - 7, dt + 7, 0), P(s + 7, dt - 7, 0));   // mimari ölçü çentiği
        }
    }
    // turuncu çift ok: aks kaydı → ölçü düzelir (sağ üst)
    using (var ok = new SolidBrush(turuncu))
    using (var okK = new Pen(turuncuK, 4f) { LineJoin = LineJoin.Round })
    {
        float cx = 186, cy = 46, w = 10, L = 26, bas = 24, uc = 30;
        var o1 = new[] { new PointF(cx - L, cy - w), new PointF(cx + L, cy - w), new PointF(cx + L, cy - bas), new PointF(cx + L + uc, cy),
                         new PointF(cx + L, cy + bas), new PointF(cx + L, cy + w), new PointF(cx - L, cy + w), new PointF(cx - L, cy + bas),
                         new PointF(cx - L - uc, cy), new PointF(cx - L, cy - bas) };
        g.FillPolygon(ok, o1); g.DrawPolygon(okK, o1);
    }
}
bmp.Save(Path.Combine(cikti, "ba_kolonolcuduzelt_monolit.png"), ImageFormat.Png);
int bx0 = 256, by0 = 256, bx1 = 0, by1 = 0;
for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++) if (bmp.GetPixel(x, y).A >= 48) { bx0 = Math.Min(bx0, x); by0 = Math.Min(by0, y); bx1 = Math.Max(bx1, x); by1 = Math.Max(by1, y); }
var src = Rectangle.FromLTRB(bx0, by0, bx1 + 1, by1 + 1); double k = 30.0 / Math.Max(src.Width, src.Height);
int w2 = (int)Math.Round(src.Width * k), h2 = (int)Math.Round(src.Height * k);
using var kucuk = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
using (var g = Graphics.FromImage(kucuk)) { g.Clear(Color.Transparent); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(bmp, new Rectangle((32 - w2) / 2, (32 - h2) / 2, w2, h2), src, GraphicsUnit.Pixel); }
kucuk.Save(Path.Combine(cikti, "ba_kolonolcuduzelt.png"), ImageFormat.Png);
using var buyuk = new Bitmap(128, 128); using (var g = Graphics.FromImage(buyuk)) { g.Clear(Color.White); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(kucuk, new Rectangle(0, 0, 128, 128)); }
buyuk.Save(Path.Combine(cikti, "onizleme32x4.png"), ImageFormat.Png);
Console.WriteLine($"OK kırpma {src}");
