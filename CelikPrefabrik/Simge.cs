using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CelikPrefabrik
{
    /// <summary>
    /// Program simgesi (Monolit ailesi): fildişi beton temel, üstünde kobalt hafif çelik dikmeler ve raylar, kobalt makaslar, turuncu çapraz ve mahya.
    /// İzometrik, şeffaf zemin. "--simge" ile .ico (256/64/48/32/24/16) üretilir.
    /// </summary>
    internal static class Simge
    {
        private static readonly Color Fildisi = Color.FromArgb(247, 240, 222), FildisiYan = Color.FromArgb(226, 215, 190), FildisiOn = Color.FromArgb(206, 194, 166);
        private static readonly Color Kobalt = Color.FromArgb(38, 99, 184), KobaltKoyu = Color.FromArgb(26, 70, 140), KobaltAcik = Color.FromArgb(86, 140, 214);
        private static readonly Color Turuncu = Color.FromArgb(232, 126, 36), Cizgi = Color.FromArgb(40, 52, 76);

        public static Bitmap Ciz(int boy)
        {
            var bmp = new Bitmap(boy, boy, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
            double s = boy / 21.0, cx = boy * 0.47, cy = boy * 0.60, c30 = Math.Cos(Math.PI / 6), s30 = 0.5;
            PointF P(double x, double y, double z) => new((float)(cx + (x - y) * c30 * s), (float)(cy + (x + y) * s30 * s - z * s));
            float kalem = Math.Max(1f, boy / 110f);
            void Yuz(Color renk, params PointF[] n) { using var b = new SolidBrush(renk); g.FillPolygon(b, n); if (boy >= 48) { using var p = new Pen(Cizgi, kalem) { LineJoin = LineJoin.Round }; g.DrawPolygon(p, n); } }
            void Kutu(double x0, double y0, double z0, double x1, double y1, double z1, Color ust, Color px, Color py)
            {
                Yuz(py, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1));
                Yuz(px, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));
                Yuz(ust, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));
            }
            void Cubuk(Color renk, double kal, double x0, double y0, double z0, double x1, double y1, double z1)
            {
                using var p = new Pen(renk, (float)(kal * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawLine(p, P(x0, y0, z0), P(x1, y1, z1));
            }
            const double L = 9, W = 7, H = 5, T = 2.6;
            // fildişi temel
            Kutu(-0.6, -0.6, -1.1, L + 0.6, W + 0.6, 0, Fildisi, FildisiOn, FildisiYan);
            // arka duvarlar (dikmeler), makaslar, ön duvarlar
            for (int i = 0; i <= 3; i++) Cubuk(KobaltKoyu, 0.42, L * i / 3, 0, 0, L * i / 3, 0, H);
            for (int i = 1; i <= 2; i++) Cubuk(KobaltKoyu, 0.42, 0, W * i / 3, 0, 0, W * i / 3, H);
            Cubuk(KobaltKoyu, 0.42, 0, 0, H, L, 0, H); Cubuk(KobaltKoyu, 0.42, 0, 0, H, 0, W, H);
            for (int i = 0; i <= 3; i++)
            {
                double x = L * i / 3;
                Cubuk(Kobalt, 0.36, x, 0, H, x, W, H); Cubuk(Kobalt, 0.36, x, 0, H, x, W / 2, H + T); Cubuk(Kobalt, 0.36, x, W, H, x, W / 2, H + T);
                Cubuk(KobaltAcik, 0.26, x, W / 2, H, x, W / 2, H + T); Cubuk(KobaltAcik, 0.26, x, W / 4, H, x, W / 2, H + T); Cubuk(KobaltAcik, 0.26, x, 3 * W / 4, H, x, W / 2, H + T);
            }
            Cubuk(Turuncu, 0.5, 0, W / 2, H + T, L, W / 2, H + T);
            for (int i = 0; i <= 3; i++) Cubuk(Kobalt, 0.46, L * i / 3, W, 0, L * i / 3, W, H);
            for (int i = 1; i <= 2; i++) Cubuk(Kobalt, 0.46, L, W * i / 3, 0, L, W * i / 3, H);
            Cubuk(Kobalt, 0.46, 0, W, H, L, W, H); Cubuk(Kobalt, 0.46, L, 0, H, L, W, H);
            Cubuk(KobaltAcik, 0.4, 0, W, 0, L, W, 0); Cubuk(KobaltAcik, 0.4, L, 0, 0, L, W, 0);
            // turuncu çapraz (ön duvar ilk gözü)
            Cubuk(Turuncu, 0.34, 0, W, 0, L / 3, W, H); Cubuk(Turuncu, 0.34, 0, W, H, L / 3, W, 0);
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
