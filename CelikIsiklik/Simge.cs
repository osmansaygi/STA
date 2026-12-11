using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace CelikIsiklik
{
    /// <summary>
    /// Program simgesi (Monolit ailesi): fildişi beton döşeme ve galeri boşluğu çevresindeki parapet, üstünde turuncu çevre kirişi,
    /// kobalt tonoz kemerleri ve aralarında açık mavi yarı saydam cam. İzometrik, şeffaf zemin. "--simge" ile .ico (256/64/48/32/24/16).
    /// </summary>
    internal static class Simge
    {
        private static readonly Color Fildisi = Color.FromArgb(247, 240, 222), FildisiYan = Color.FromArgb(226, 215, 190), FildisiOn = Color.FromArgb(206, 194, 166);
        private static readonly Color Kobalt = Color.FromArgb(38, 99, 184), KobaltKoyu = Color.FromArgb(26, 70, 140);
        private static readonly Color Turuncu = Color.FromArgb(232, 126, 36), TuruncuKoyu = Color.FromArgb(196, 98, 20), Cizgi = Color.FromArgb(40, 52, 76);
        private static readonly Color Cam = Color.FromArgb(150, 170, 214, 245), CamAcik = Color.FromArgb(170, 214, 236, 252);

        public static Bitmap Ciz(int boy)
        {
            var bmp = new Bitmap(boy, boy, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.Transparent);
            double s = boy / 17.5, cx = boy * 0.47, cy = boy * 0.50, c30 = Math.Cos(Math.PI / 6), s30 = 0.5;
            PointF P(double x, double y, double z) => new((float)(cx + (x - y) * c30 * s), (float)(cy + (x + y) * s30 * s - z * s));
            float kalem = Math.Max(1f, boy / 110f);
            void Yuz(Color renk, params PointF[] n) { using var b = new SolidBrush(renk); g.FillPolygon(b, n); if (boy >= 48) { using var p = new Pen(Cizgi, kalem) { LineJoin = LineJoin.Round }; g.DrawPolygon(p, n); } }
            void Kutu(double x0, double y0, double z0, double x1, double y1, double z1, Color ust, Color px, Color py)
            {
                Yuz(py, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1));
                Yuz(px, P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1), P(x1, y0, z1));
                Yuz(ust, P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));
            }
            // fildişi döşeme
            Kutu(-6.2, -4.6, -1.1, 6.2, 4.6, 0, Fildisi, FildisiOn, FildisiYan);
            // galeri boşluğu çevresinde parapet (arka ve sol önce)
            double ax = 2.6, ay = 3.6, t = 0.7, hp = 1.3;
            Yuz(Color.FromArgb(120, 112, 92), P(-ax, -ay, 0.01), P(ax, -ay, 0.01), P(ax, ay, 0.01), P(-ax, ay, 0.01));
            Kutu(-ax - t, -ay - t, 0, ax + t, -ay, hp, Fildisi, FildisiOn, FildisiYan);
            Kutu(-ax - t, -ay, 0, -ax, ay, hp, Fildisi, FildisiOn, FildisiYan);
            Kutu(ax, -ay, 0, ax + t, ay, hp, Fildisi, FildisiOn, FildisiYan);
            Kutu(-ax - t, ay, 0, ax + t, ay + t, hp, Fildisi, FildisiOn, FildisiYan);
            // turuncu çevre kirişi
            double r0 = ax + t / 2, zk = hp + 0.35;
            Kutu(-r0 - 0.25, -ay - 0.6, hp, -r0 + 0.25, ay + 0.6, zk, Turuncu, TuruncuKoyu, Turuncu);
            Kutu(r0 - 0.25, -ay - 0.6, hp, r0 + 0.25, ay + 0.6, zk, Turuncu, TuruncuKoyu, Turuncu);
            // tonoz: yarıçap ve kemer noktaları
            double f = 2.4, R = (r0 * r0 + f * f) / (2 * f), t0 = Math.Asin(r0 / R);
            const int n = 12;
            (double X, double Z)[] Kemer() => Enumerable.Range(0, n + 1).Select(i => { double a = -t0 + 2 * t0 * i / n; return (R * Math.Sin(a), zk + R * Math.Cos(a) - R * Math.Cos(t0)); }).ToArray();
            var k = Kemer();
            double[] ys = { -ay - 0.3, -ay / 2 - 0.15, 0, ay / 2 + 0.15, ay + 0.3 };
            // cam yüzeyler (arkadan öne), sonra kemerler
            for (int j = 0; j + 1 < ys.Length; j++)
                for (int i = 0; i < n; i++)
                    Yuz(i < n / 2 ? CamAcik : Cam, P(k[i].X, ys[j], k[i].Z), P(k[i + 1].X, ys[j], k[i + 1].Z), P(k[i + 1].X, ys[j + 1], k[i + 1].Z), P(k[i].X, ys[j + 1], k[i].Z));
            using (var pk = new Pen(KobaltKoyu, Math.Max(1.6f, boy / 34f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var pa = new Pen(Kobalt, Math.Max(1.2f, boy / 50f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                foreach (int i in new[] { 3, 6, 9 }) g.DrawLine(pa, P(k[i].X, ys[0], k[i].Z), P(k[i].X, ys[^1], k[i].Z));
                foreach (var y in ys) g.DrawLines(pk, k.Select(q => P(q.X, y, q.Z)).ToArray());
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
