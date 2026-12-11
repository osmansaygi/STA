using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ST4PlanIdCiz
{
    /// <summary>STA4CAD kat plak sonlu eleman ağı (&lt;AD&gt;-K&lt;n&gt;.FEA). Birimler: m, t, t/m².</summary>
    internal sealed class FeaPlakModel
    {
        public sealed class Doseme { public int Id; public double KalinlikM, G, Q; public double[] Kose = new double[8]; }
        public sealed class Eleman { public int DosemeSira; public int[] N = new int[4]; public double KalinlikM; }
        public sealed class Dugum { public double X, Y, Z; public int DosemeId; }
        public sealed class Kiris { public int N1, N2; public double BCm, DCm; public double X1, Y1, X2, Y2; }
        public sealed class DugumYuk { public int N; public double P; }

        public string Yol;
        public int KatNo;
        /// <summary>kg/cm².</summary>
        public double Fck = 300, Fyk = 4200;
        public List<Doseme> Dosemeler = new List<Doseme>();
        public List<Eleman> Elemanlar = new List<Eleman>();
        /// <summary>Sıfır tabanlı; dosyadaki düğüm no = indeks + 1.</summary>
        public List<Dugum> Dugumler = new List<Dugum>();
        /// <summary>Düşey yer değiştirmesi tutulan düğümler (kolon/perde düğümleri ve rijit bağlı kolon yüzü düğümleri), sıfır tabanlı.</summary>
        public HashSet<int> Mesnet = new HashSet<int>();
        public List<Kiris> Kirisler = new List<Kiris>();
        public List<DugumYuk> DugumYukleri = new List<DugumYuk>();
        /// <summary>Kolon/perde dönme yayları: { düğüm, kx, ky }; rijitlik = E × değer (βx, βy serbestlikleri).</summary>
        public List<double[]> DonmeYayi = new List<double[]>();

        /// <summary>ST4 yanındaki kat ağ dosyası: &lt;ST4 adı&gt;-K&lt;katNo&gt;.FEA.</summary>
        public static string DosyaYolu(string st4Path, int katNo)
        {
            if (string.IsNullOrEmpty(st4Path)) return null;
            string p = Path.Combine(Path.GetDirectoryName(st4Path) ?? "", Path.GetFileNameWithoutExtension(st4Path) + "-K" + katNo.ToString(CultureInfo.InvariantCulture) + ".FEA");
            return File.Exists(p) ? p : null;
        }

        private static double D(string s)
        {
            double v;
            return double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0.0;
        }

        private static int I(string s) { return (int)Math.Round(D(s)); }

        /// <summary>Bu boydan kısa kesitli bağlar mesnet aktarımında rijit kol sayılır (m).</summary>
        private const double KisaBagM = 0.35;

        public static FeaPlakModel Oku(string yol, out string hata)
        {
            hata = null;
            try
            {
                Encoding enc;
                try { enc = Encoding.GetEncoding(1254); } catch { enc = Encoding.Default; }
                string[] L = File.ReadAllLines(yol, enc);
                if (L.Length < 8) { hata = "FEA dosyası kısa."; return null; }
                var m = new FeaPlakModel { Yol = yol };
                string[] h = L[1].Split(',');
                int ns = I(h[0]), nn = I(h[1]), ne = I(h[2]);
                string[] mal = L[3].Split(',');
                if (mal.Length >= 2) { if (D(mal[0]) > 50) m.Fck = D(mal[0]); if (D(mal[1]) > 500) m.Fyk = D(mal[1]); }
                string[] s6 = L[5].Split(',');
                m.KatNo = I(s6[0]);
                int nPerde = s6.Length > 3 ? I(s6[3]) : 0, nBag = s6.Length > 4 ? I(s6[4]) : 0, nMes = s6.Length > 5 ? I(s6[5]) : 0, nKir = s6.Length > 7 ? I(s6[7]) : 0;
                int r = 6;
                if (L.Length < r + 3 * ns + ne + nn) { hata = "FEA dosyası eksik (başlık sayıları tutmuyor)."; return null; }
                for (int i = 0; i < ns; i++, r += 3)
                {
                    string[] a = L[r].Split(','), b = L[r + 1].Split(',');
                    var d = new Doseme { Id = I(a[0]), KalinlikM = a.Length > 3 ? D(a[3]) : 0, G = D(b[0]), Q = D(b[1]) };
                    for (int k = 0; k < 8 && k + 2 < b.Length; k++) d.Kose[k] = D(b[k + 2]);
                    m.Dosemeler.Add(d);
                }
                for (int i = 0; i < ne; i++, r++)
                {
                    string[] a = L[r].Split(',');
                    var e = new Eleman { DosemeSira = I(a[0]) - 1, KalinlikM = D(a[6]) };
                    for (int k = 0; k < 4; k++) e.N[k] = I(a[k + 1]) - 1;
                    if (e.N[3] < 0) e.N[3] = e.N[2];
                    m.Elemanlar.Add(e);
                }
                for (int i = 0; i < nn; i++, r++)
                {
                    string[] a = L[r].Split(',');
                    m.Dugumler.Add(new Dugum { DosemeId = I(a[0]), X = D(a[1]), Y = D(a[2]), Z = D(a[3]) });
                }
                Func<int, bool> gecerli = n => n >= 0 && n < nn;
                for (int i = 0; i < nPerde && r < L.Length; i++, r++)
                {
                    string[] a = L[r].Split(',');
                    if (a.Length < 3) continue;
                    foreach (int n in new[] { I(a[1]) - 1, I(a[2]) - 1 }) if (gecerli(n)) m.Mesnet.Add(n);
                }
                var rijit = new List<int[]>();
                for (int i = 0; i < nBag && r < L.Length; i++, r++)
                {
                    string[] a = L[r].Split(',');
                    if (a.Length < 7) continue;
                    // Kesit ölçüsü olmayan bağ = kolon düğümünü plak düğümüne bağlayan rijit kol.
                    if (D(a[5]) == 0 && D(a[6]) == 0) rijit.Add(new[] { I(a[2]) - 1, I(a[3]) - 1 });
                    else
                    {
                        // Kesitli bağ = iki düğüm arasında kiriş parçası (b/h cm).
                        int k1 = I(a[2]) - 1, k2 = I(a[3]) - 1;
                        // Kısa kesitli bağ (kolon/perde düğümünü çakışık ya da yakın plak düğümüne bağlayan çubuk, ör. 30/50 L=0,
                        // 50/20 L=0,29 m): mesnet aktarımı ve düğüm eşlemesi için rijit kol gibi de sayılır; yoksa kolon plağı taşımaz.
                        if (gecerli(k1) && gecerli(k2) && k1 != k2)
                        {
                            double ux = m.Dugumler[k1].X - m.Dugumler[k2].X, uy = m.Dugumler[k1].Y - m.Dugumler[k2].Y;
                            if (Math.Sqrt(ux * ux + uy * uy) <= KisaBagM) rijit.Add(new[] { k1, k2 });
                        }
                        if (gecerli(k1) && gecerli(k2) && k1 != k2)
                            m.Kirisler.Add(new Kiris { N1 = k1, N2 = k2, BCm = D(a[5]), DCm = D(a[6]), X1 = m.Dugumler[k1].X, Y1 = m.Dugumler[k1].Y, X2 = m.Dugumler[k2].X, Y2 = m.Dugumler[k2].Y });
                    }
                }
                for (int i = 0; i < nKir && r < L.Length; i++, r++)
                {
                    string[] a = L[r].Split(',');
                    if (a.Length < 16) continue;
                    m.Kirisler.Add(new Kiris { N1 = I(a[0]) - 1, N2 = I(a[1]) - 1, BCm = D(a[2]), DCm = D(a[3]), X1 = D(a[12]), Y1 = D(a[13]), X2 = D(a[14]), Y2 = D(a[15]) });
                }
                for (int i = 0; i < nMes && r < L.Length; i++, r++)
                {
                    string[] a = L[r].Split(',');
                    if (a.Length < 4) continue;
                    int n = I(a[3]) - 1;
                    if (gecerli(n)) m.Mesnet.Add(n);
                }
                bool degisti = true;
                while (degisti)
                {
                    degisti = false;
                    foreach (int[] b in rijit)
                    {
                        if (!gecerli(b[0]) || !gecerli(b[1])) continue;
                        bool a0 = m.Mesnet.Contains(b[0]), a1 = m.Mesnet.Contains(b[1]);
                        if (a0 != a1) { m.Mesnet.Add(a0 ? b[1] : b[0]); degisti = true; }
                    }
                }
                for (; r < L.Length; r++)
                {
                    string[] a = L[r].Split(',');
                    if (a.Length != 4) break;
                    int n = I(a[0]) - 1;
                    if (n < 0) break;
                    if (gecerli(n) && D(a[3]) != 0) m.DugumYukleri.Add(new DugumYuk { N = n, P = D(a[3]) });
                }
                // Plak ağına girmeyen düğümler (kiriş/kolon eksen düğümleri) rijit kolla bağlı oldukları plak düğümüne taşınır.
                var plakta = new bool[nn];
                foreach (Eleman e in m.Elemanlar) foreach (int n in e.N) if (gecerli(n)) plakta[n] = true;
                var es = new int[nn];
                for (int i = 0; i < nn; i++) es[i] = i;
                foreach (int[] b in rijit)
                {
                    if (!gecerli(b[0]) || !gecerli(b[1])) continue;
                    if (!plakta[b[0]] && plakta[b[1]] && es[b[0]] == b[0]) es[b[0]] = b[1];
                    else if (!plakta[b[1]] && plakta[b[0]] && es[b[1]] == b[1]) es[b[1]] = b[0];
                }
                // Bağı olmayan kiriş ucu (kolon eksen düğümü vb.): 30 cm içindeki en yakın plak düğümü.
                foreach (Kiris k in m.Kirisler)
                    foreach (int n in new[] { k.N1, k.N2 })
                    {
                        if (!gecerli(n) || plakta[n] || es[n] != n) continue;
                        double enIyi = 0.30; int hedef = -1;
                        for (int i = 0; i < nn; i++)
                        {
                            if (!plakta[i]) continue;
                            double dx = m.Dugumler[i].X - m.Dugumler[n].X, dy = m.Dugumler[i].Y - m.Dugumler[n].Y;
                            double d = Math.Sqrt(dx * dx + dy * dy);
                            if (d < enIyi) { enIyi = d; hedef = i; }
                        }
                        if (hedef >= 0) es[n] = hedef;
                    }
                foreach (Kiris k in m.Kirisler)
                {
                    if (!gecerli(k.N1) || !gecerli(k.N2)) continue;
                    k.N1 = es[k.N1]; k.N2 = es[k.N2];
                    k.X1 = m.Dugumler[k.N1].X; k.Y1 = m.Dugumler[k.N1].Y; k.X2 = m.Dugumler[k.N2].X; k.Y2 = m.Dugumler[k.N2].Y;
                }
                foreach (DugumYuk y in m.DugumYukleri) y.N = es[y.N];
                return m;
            }
            catch (Exception ex)
            {
                hata = "FEA okunamadı: " + ex.Message;
                return null;
            }
        }
    }
}
