using System;
using System.Globalization;
using System.Linq;
using ST4PlanIdCiz;

static class P
{
    static FeaPlakModel Kare(int n, double a, double t, double q, bool ankastre)
    {
        var m = new FeaPlakModel();
        m.Dosemeler.Add(new FeaPlakModel.Doseme { G = q, Q = 0, KalinlikM = t });
        for (int j = 0; j <= n; j++) for (int i = 0; i <= n; i++)
        {
            m.Dugumler.Add(new FeaPlakModel.Dugum { X = a * i / n, Y = a * j / n });
            if (i == 0 || j == 0 || i == n || j == n) m.Mesnet.Add(j * (n + 1) + i);
        }
        for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
        {
            int b = j * (n + 1) + i;
            m.Elemanlar.Add(new FeaPlakModel.Eleman { DosemeSira = 0, KalinlikM = t, N = new[] { b, b + 1, b + n + 2, b + n + 1 } });
        }
        return m;
    }
    static void Main(string[] a)
    {
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        string h;
        if (a.Length == 0)
        {
            foreach (int n in new[] { 8, 16, 32 })
            {
                double L = 8, t = 0.2, q = 1, E = 3.2e6, nu = 0.2;
                var m = Kare(n, L, t, q, false);
                var s = FeaPlakCozucu.Coz(m, out h, 1, 0, 3, nu, E);
                int c = (n / 2) * (n + 1) + n / 2;
                double D = E * t * t * t / (12 * (1 - nu * nu));
                Console.WriteLine($"n={n} w/(qL4/D)={s.W[c] / (q * L * L * L * L / D):0.00000} (0.00406)  Mx/(qL2)={s.Mx[c] / (q * L * L):0.00000} My={s.My[c] / (q * L * L):0.00000} (0.0442)  kose Mxy/(qL2)={s.Mxy[0] / (q * L * L):0.0000} (0.0371=0.0325*(1-nu)/0.7) yuk={s.ToplamYuk:0.00} sifirPivot={s.SifirPivot}");
            }
            return;
        }
        var md = FeaPlakModel.Oku(a[0], out h);
        if (md == null) { Console.WriteLine(h); return; }
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = FeaPlakCozucu.Coz(md, out h);
        if (r == null) { Console.WriteLine(h); return; }
        Console.WriteLine($"kat={md.KatNo} dugum={md.Dugumler.Count} eleman={md.Elemanlar.Count} mesnet={md.Mesnet.Count} kiris={md.Kirisler.Count} kirisParca={r.KirisParca} dugumYuk={md.DugumYukleri.Count} denklem={r.Denklem} sifirPivot={r.SifirPivot} yuk={r.ToplamYuk:0.0} t  sure={sw.ElapsedMilliseconds} ms");
        Console.WriteLine($"wmax={r.W.Max() * 1000:0.00} mm wmin={r.W.Min() * 1000:0.00} mm  Mx[{r.Mx.Min():0.00}..{r.Mx.Max():0.00}] My[{r.My.Min():0.00}..{r.My.Max():0.00}] tm/m");
        Console.WriteLine($"As max: xAlt={r.AsxAlt.Max():0.00} yAlt={r.AsyAlt.Max():0.00} xUst={r.AsxUst.Max():0.00} yUst={r.AsyUst.Max():0.00} cm2/m");
        if (a.Length > 1)
        {
            using var w = new System.IO.StreamWriter(a[1]);
            w.WriteLine("n;x;y;mesnet;w_mm;Mx;My;Mxy;AsxAlt;AsyAlt;AsxUst;AsyUst");
            for (int i = 0; i < md.Dugumler.Count; i++)
                if (r.Aktif[i]) w.WriteLine($"{i + 1};{md.Dugumler[i].X:0.###};{md.Dugumler[i].Y:0.###};{(md.Mesnet.Contains(i) ? 1 : 0)};{r.W[i] * 1000:0.00};{r.Mx[i]:0.000};{r.My[i]:0.000};{r.Mxy[i]:0.000};{r.AsxAlt[i]:0.00};{r.AsyAlt[i]:0.00};{r.AsxUst[i]:0.00};{r.AsyUst[i]:0.00}");
        }
    }
}
