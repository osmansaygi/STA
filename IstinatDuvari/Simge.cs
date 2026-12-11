using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace IstinatDuvari
{
    /// <summary>
    /// Program simgesi (Monolit ailesi): fildişi beton konsol istinat duvarı (temel + gövde), arkasında turuncu dolgu zemin, gövdede kobalt donatı çubukları.
    /// İzometrik, şeffaf zemin. "--simge" ile .ico (256/64/48/32/24/16) üretilir.
    /// </summary>
    internal static class Simge
    {
        private static readonly Color Fildisi = Color.FromArgb(247, 240, 222), FildisiYan = Color.FromArgb(226, 215, 190), FildisiOn = Color.FromArgb(206, 194, 166);
        private static readonly Color Kobalt = Color.FromArgb(38, 99, 184), KobaltKoyu = Color.FromArgb(26, 70, 140), KobaltAcik = Color.FromArgb(86, 140, 214);
        private static readonly Color Turuncu = Color.FromArgb(232, 126, 36), TuruncuKoyu = Color.FromArgb(196, 98, 20), TuruncuAcik = Color.FromArgb(244, 160, 80), Cizgi = Color.FromArgb(40, 52, 76);

        public static Bitmap Ciz(int boy)
        {
            var bmp = new Bitmap(boy, boy, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
            double s = boy / 17.5, cx = boy * 0.47, cy = boy * 0.60, c30 = Math.Cos(Math.PI / 6), s30 = 0.5;
            // x: duvar kesiti doğrultusu (ön → arka), y: duvar boyu, z: yükseklik
            PointF P(double x, double y, double z) => new((float)(cx + (x - y) * c30 * s), (float)(cy + (x + y) * s30 * s - z * s));
            float kalem = Math.Max(1f, boy / 110f);
            void Yuz(Color renk, params PointF[] n) { using var b = new SolidBrush(renk); g.FillPolygon(b, n); if (boy >= 48) { using var p = new Pen(Cizgi, kalem) { LineJoin = LineJoin.Round }; g.DrawPolygon(p, n); } }
            void Kutu(double x0, double y0, double z0, double x1, double y1, double z1, Color ust, Color px, Color py)
            {
                Yuz(py, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1));
                Yuz(px, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));
                Yuz(ust, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));
            }
            const double L = 7.0;
            // temel (ön ampatman + arka ampatman)
            Kutu(0, 0, 0, 7.2, L, 1.3, Fildisi, FildisiOn, FildisiYan);
            // gövde
            Kutu(1.8, 0, 1.3, 3.2, L, 9.4, Fildisi, FildisiOn, FildisiYan);
            // dolgu (gövde arkasında)
            Kutu(3.2, 0, 1.3, 7.2, L, 8.2, TuruncuAcik, TuruncuKoyu, Turuncu);
            // kesit yüzünde (y = L) kobalt donatı: gövde arka yüz çubuğu + temel alt çubuğu
            using (var p = new Pen(Kobalt, Math.Max(1.6f, boy / 30f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLines(p, new[] { P(0.9, L, 0.45), P(2.85, L, 0.45), P(2.85, L, 8.9) });
                g.DrawLines(p, new[] { P(2.15, L, 8.9), P(2.15, L, 0.85), P(6.6, L, 0.85) });
            }
            return bmp;
        }

        public static void Yaz(string icoYolu, string pngYolu = null)
        {
            int[] boylar = { 256, 64, 48, 32, 24, 16 };
            var veri = new List<byte[]>();
            foreach (int b in boylar)
            {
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
