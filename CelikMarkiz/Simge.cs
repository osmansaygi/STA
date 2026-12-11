using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CelikMarkiz
{
    /// <summary>
    /// Program simgesi (Monolit ailesi): fildişi beton kolon önünde iki kobalt örme kiriş, turuncu gergiler ve kobalt konsollar üzerinde cam markiz.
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
            double s = boy / 20.0, cx = boy * 0.36, cy = boy * 0.50, c30 = Math.Cos(Math.PI / 6), s30 = 0.5;
            PointF P(double x, double y, double z) => new((float)(cx + (x - y) * c30 * s), (float)(cy + (x + y) * s30 * s - z * s));
            float kalem = Math.Max(1f, boy / 110f);
            void Yuz(Color renk, params PointF[] n) { using var b = new SolidBrush(renk); g.FillPolygon(b, n); if (boy >= 48) { using var p = new Pen(Cizgi, kalem) { LineJoin = LineJoin.Round }; g.DrawPolygon(p, n); } }
            void Kutu(double x0, double y0, double z0, double x1, double y1, double z1, Color ust, Color px, Color py)
            {
                Yuz(py, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1));
                Yuz(px, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));
                Yuz(ust, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));
            }
            // fildişi beton kolon (arkada, sol) ve duvar
            Kutu(0, 0, 0, 1.6, 1.6, 8.0, Fildisi, FildisiOn, FildisiYan);
            // üst örme kiriş (kobalt) ve alt örme kiriş
            Kutu(1.6, 0.2, 6.0, 10.5, 1.4, 7.0, KobaltAcik, Kobalt, KobaltKoyu);
            Kutu(1.6, 0.2, 3.0, 10.5, 1.4, 4.0, KobaltAcik, Kobalt, KobaltKoyu);
            // turuncu gergiler ve konsollar, fildişi cam
            using (var gp = new Pen(Turuncu, Math.Max(1.5f, boy / 36f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                foreach (var x in new[] { 4.0, 8.0 }) g.DrawLine(gp, P(x, 1.4, 6.3), P(x, 5.5, 4.2));
            foreach (var x in new[] { 3.6, 7.6 }) Kutu(x, 1.4, 3.2, x + 0.7, 8.0, 3.9, KobaltAcik, Kobalt, KobaltKoyu);
            Kutu(2.0, 1.4, 3.9, 10.5, 8.4, 4.25, Color.FromArgb(225, 236, 246), FildisiOn, Turuncu);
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
