namespace KaziRaporu
{
    public enum Kalem { Zemin, Kazi, Temel, Grobeton, Kesik, Olcu, Yazi, TabiiZemin }

    public readonly record struct KCizgi(double X1, double Y1, double X2, double Y2, Kalem K);
    public readonly record struct KYazi(double X, double Y, string Metin, double H, int Hiza, double Aci = 0); // Hiza: 0 sol, 1 orta, 2 sağ
    public sealed record KAlan(List<(double X, double Y)> Noktalar, Kalem K);
    /// <summary>Ölçü: iki nokta, öteleme yönü (dx,dy birim), yazı.</summary>
    public readonly record struct KOlcu(double X1, double Y1, double X2, double Y2, double Ox, double Oy, string Metin);

    /// <summary>Şevli kazı kesiti (m, y yukarı; orijin kazı tabanında temel kenarı).</summary>
    public sealed class KesitCizim
    {
        public List<KCizgi> Cizgiler = new();
        public List<KYazi> Yazilar = new();
        public List<KAlan> Alanlar = new();
        public List<KOlcu> Olculer = new();
        public double MinX, MinY, MaxX, MaxY;
        public double YaziH;

        private static string M(double v) => v.ToString("0.00", new System.Globalization.CultureInfo("tr-TR"));
        private static string Kot(double v) => (Math.Abs(v) < 0.005 ? "±" : v > 0 ? "+" : "-") + Math.Abs(v).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        public static KesitCizim Olustur(Girdi g, Karar k)
        {
            var c = new KesitCizim();
            double D = k.D, g0 = Math.Max(0.05, g.Grobeton), t = Math.Max(0.3, g.TemelKalinligi);
            double w = Math.Max(0, g.CalismaPayi), p = g.PalyeGenisligi;
            int n = Math.Max(1, k.Kademe);
            double hs = D / n, a = k.Alfa * Math.PI / 180, run = hs / Math.Tan(a);
            double L = Math.Max(2.5, 0.6 * D);           // gösterilen temel boyu
            double yh = Math.Max(0.11, D / 32);          // yazı boyu
            c.YaziH = yh;

            // Kazı sınırı
            var sinir = new List<(double, double)> { (-L, 0), (w, 0) };
            double x = w, y = 0;
            for (int i = 0; i < n; i++)
            {
                double xs = x, ys = y;
                x += run; y += hs;
                sinir.Add((x, y));
                c.Olculer.Add(new KOlcu(xs, ys, x, ys, 0, -1, M(run)));       // kademe yatay izdüşümü (alt)
                c.Yazilar.Add(new KYazi(xs + 0.2 * run + 2.2 * yh, ys + 0.2 * hs, $"{k.Alfa:0}°", yh * 1.1, 0));
                if (i < n - 1)
                {
                    c.Olculer.Add(new KOlcu(x, y, x + p, y, 0, 1, M(p)));
                    c.Yazilar.Add(new KYazi(x + p / 2, y + 0.5 * yh, "PALYE", yh * 0.8, 1));
                    x += p;
                    sinir.Add((x, y));
                }
            }
            double xTop = x, xR = xTop + Math.Max(2.0, 0.5 * D);
            sinir.Add((xR, D));

            // Zemin kütlesi (tarama) ve kazı çizgisi
            double alt = -Math.Max(0.6, 8 * yh);
            var zemin = new List<(double, double)>(sinir) { (xR, alt), (-L, alt) };
            c.Alanlar.Add(new KAlan(zemin, Kalem.Zemin));
            for (int i = 0; i < sinir.Count - 1; i++)
                c.Cizgiler.Add(new KCizgi(sinir[i].Item1, sinir[i].Item2, sinir[i + 1].Item1, sinir[i + 1].Item2, Kalem.Kazi));

            // Grobeton ve temel
            var gb = new List<(double, double)> { (-L, 0), (0.10, 0), (0.10, g0), (-L, g0) };
            c.Alanlar.Add(new KAlan(gb, Kalem.Grobeton));
            var tm = new List<(double, double)> { (-L, g0), (0, g0), (0, g0 + t), (-L, g0 + t) };
            c.Alanlar.Add(new KAlan(tm, Kalem.Temel));
            c.Yazilar.Add(new KYazi(-L / 2, g0 + t / 2 - yh / 2, "TEMEL", yh, 1));
            c.Yazilar.Add(new KYazi(-L / 2, -1.5 * yh, $"GROBETON ({g0 * 100:0} cm)", yh * 0.8, 1));

            // Kesik (temel devam ediyor)
            double zz = yh * 0.8;
            c.Cizgiler.Add(new KCizgi(-L, alt, -L, g0 + t * 0.4, Kalem.Kesik));
            c.Cizgiler.Add(new KCizgi(-L, g0 + t * 0.4, -L - zz, g0 + t * 0.55, Kalem.Kesik));
            c.Cizgiler.Add(new KCizgi(-L - zz, g0 + t * 0.55, -L + zz, g0 + t * 0.7, Kalem.Kesik));
            c.Cizgiler.Add(new KCizgi(-L + zz, g0 + t * 0.7, -L, g0 + t * 0.85, Kalem.Kesik));
            c.Cizgiler.Add(new KCizgi(-L, g0 + t * 0.85, -L, g0 + t + 0.3, Kalem.Kesik));

            // Tabii zemin (kazı öncesi) kesikli
            c.Cizgiler.Add(new KCizgi(-L, D, xTop, D, Kalem.TabiiZemin));
            double xk = xR + 4.2 * yh; // kot yazıları düşey ölçünün sağında
            c.Yazilar.Add(new KYazi(xk, D - 0.5 * yh, $"TABİİ ZEMİN  {Kot(g.TabiiZemin)}", yh, 0));
            c.Yazilar.Add(new KYazi(xk, -0.5 * yh, $"KAZI TABANI  {Kot(g.TabiiZemin - D)}", yh, 0));
            c.Yazilar.Add(new KYazi(-L + 0.1, D + 0.9 * yh, "KAZI ÖNCESİ ZEMİN", yh * 0.8, 0));

            // Ölçüler
            if (w > 0)
            {
                c.Olculer.Add(new KOlcu(0, 0, w, 0, 0, -1, M(w)));
                c.Yazilar.Add(new KYazi(w / 2, -6.3 * yh, "ÇALIŞMA PAYI", yh * 0.75, 1));
            }
            c.Olculer.Add(new KOlcu(xR, 0, xR, D, 1, 0, M(D)));
            if (n > 1)
            {
                double yy = 0;
                for (int i = 0; i < n; i++, yy += hs)
                    c.Olculer.Add(new KOlcu(w + (i + 1) * run + i * p, yy, w + (i + 1) * run + i * p, yy + hs, 1, 0, M(hs)));
            }

            c.MinX = -L - 0.5; c.MaxX = xk + 13 * yh; c.MinY = alt - 0.8; c.MaxY = D + 1.0;
            c.Yazilar.RemoveAll(q => string.IsNullOrEmpty(q.Metin));
            return c;
        }
    }
}
