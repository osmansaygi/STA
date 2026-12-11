using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CelikPlatform
{
    /// <summary>
    /// Program simgesi (Monolit ailesi): sıcak fildişi beton döşeme üstünde kademeli çelik platform — kobalt mavi kolon / kiriş / çapraz,
    /// fildişi kademe levhaları, turuncu rıht kenarı ve taban levhaları. İzometrik, şeffaf zemin. "--simge" ile .ico (256/64/48/32/24/16) üretilir.
    /// </summary>
    internal static class Simge
    {
        private static readonly Color Fildisi = Color.FromArgb(247, 240, 222), FildisiYan = Color.FromArgb(226, 215, 190), FildisiOn = Color.FromArgb(206, 194, 166);
        private static readonly Color Kobalt = Color.FromArgb(38, 99, 184), KobaltKoyu = Color.FromArgb(26, 70, 140), KobaltAcik = Color.FromArgb(86, 140, 214);
        private static readonly Color Turuncu = Color.FromArgb(232, 126, 36), TuruncuKoyu = Color.FromArgb(196, 98, 20), Cizgi = Color.FromArgb(40, 52, 76);

        public static Bitmap Ciz(int boy)
        {
            var bmp = new Bitmap(boy, boy, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
            double s = boy / 17.5, cx = boy * 0.50, cy = boy * 0.30, c30 = Math.Cos(Math.PI / 6), s30 = 0.5;
            PointF P(double x, double y, double z) => new((float)(cx + (x - y) * c30 * s), (float)(cy + (x + y) * s30 * s - z * s));
            float kalem = Math.Max(1f, boy / 110f);
            void Yuz(Color renk, params PointF[] n) { using var b = new SolidBrush(renk); g.FillPolygon(b, n); if (boy >= 48) { using var p = new Pen(Cizgi, kalem) { LineJoin = LineJoin.Round }; g.DrawPolygon(p, n); } }
            void Kutu(double x0, double y0, double z0, double x1, double y1, double z1, Color ust, Color px, Color py)
            {
                Yuz(py, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1));       // +y yüzü
                Yuz(px, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));       // +x yüzü
                Yuz(ust, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));      // üst
            }
            // beton döşeme
            Kutu(0, 0, -0.9, 10, 8, 0, Fildisi, FildisiOn, FildisiYan);
            // kademeler: uzaktaki en yüksek
            double[] ust = { 4.4, 3.0, 1.6 };
            for (int k = 0; k < 3; k++)
            {
                double x0 = 1.0 + k * 2.6, x1 = x0 + 2.6, y0 = 1.2, y1 = 6.8, zt = ust[k], zk = zt - 0.30, zb = zk - 0.42, kb = 0.36;
                // kolonlar (arkadan öne) ve taban levhaları
                foreach (var (kx, ky) in new[] { (x0, y0), (x1 - kb, y0), (x0, y1 - kb), (x1 - kb, y1 - kb) })
                {
                    Kutu(kx - 0.14, ky - 0.14, 0, kx + kb + 0.14, ky + kb + 0.14, 0.10, Turuncu, TuruncuKoyu, TuruncuKoyu);
                    Kutu(kx, ky, 0.10, kx + kb, ky + kb, zb, KobaltAcik, Kobalt, KobaltKoyu);
                }
                // öndeki yüzde çapraz (yalnız en yüksek kademe ve büyük boyutlarda)
                if (boy >= 32 && k == 0)
                {
                    using var cp = new Pen(KobaltKoyu, Math.Max(1.5f, boy / 40f)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                    g.DrawLine(cp, P(x0 + kb, y1, 0.15), P(x1 - kb, y1, zb - 0.05)); g.DrawLine(cp, P(x1 - kb, y1, 0.15), P(x0 + kb, y1, zb - 0.05));
                }
                Kutu(x0, y0, zb, x1, y1, zk, KobaltAcik, Kobalt, KobaltKoyu);                // kiriş çerçevesi
                Kutu(x0, y0, zk, x1, y1, zt, Fildisi, Turuncu, FildisiYan);                  // kademe levhası: rıht kenarı turuncu
            }
            return bmp;
        }

        public static void Yaz(string icoYolu, string pngYolu = null)
        {
            int[] boylar = { 256, 64, 48, 32, 24, 16 };
            var veri = new List<byte[]>();
            foreach (int b in boylar)
            {
                // küçük boyutlar büyük çizimden küçültülür (kenar yumuşatma)
                using var buyuk = Ciz(Math.Max(b, 256));
                using var bmp = new Bitmap(b, b, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(buyuk, new Rectangle(0, 0, b, b)); }
                using var ms = new MemoryStream(); bmp.Save(ms, ImageFormat.Png); veri.Add(ms.ToArray());
                if (b == 256 && pngYolu != null) bmp.Save(pngYolu, ImageFormat.Png);
            }
            using var fs = File.Create(icoYolu); using var w = new BinaryWriter(fs);
            w.Write((short)0); w.Write((short)1); w.Write((short)boylar.Length);
            int ofs = 6 + 16 * boylar.Length;
            for (int i = 0; i < boylar.Length; i++)
            {
                w.Write((byte)(boylar[i] >= 256 ? 0 : boylar[i])); w.Write((byte)(boylar[i] >= 256 ? 0 : boylar[i])); w.Write((byte)0); w.Write((byte)0);
                w.Write((short)1); w.Write((short)32); w.Write(veri[i].Length); w.Write(ofs);
                ofs += veri[i].Length;
            }
            foreach (var v in veri) w.Write(v);
        }
    }
}
