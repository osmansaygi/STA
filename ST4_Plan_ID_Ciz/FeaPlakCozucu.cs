using System;
using System.Collections.Generic;
using System.Linq;

namespace ST4PlanIdCiz
{
    /// <summary>Plak çözümü sonucu; diziler düğüm indeksiyle (sıfır tabanlı). Moment t·m/m (pozitif = altta çekme), As cm²/m.</summary>
    internal sealed class FeaPlakSonuc
    {
        public double[] W, Mx, My, Mxy, AsxAlt, AsyAlt, AsxUst, AsyUst;
        /// <summary>En az bir plak elemanına bağlı düğüm.</summary>
        public bool[] Aktif;
        public double ToplamYuk;
        public int Denklem, SifirPivot, KirisParca;
        /// <summary>Mesnet düğümü tepkisi (t, yük yönünde pozitif = kolona aktarılan) ve dönme yayı momentleri (tm).</summary>
        public double[] Tepki, TepkiKiris, YayMx, YayMy;
        /// <summary>Eleman başına düzgün yayılı tasarım yükü (t/m²).</summary>
        public double[] ElYuk;
    }

    /// <summary>
    /// Düşey yük altında kalın plak (Mindlin, MITC4 dörtgen) çözümü: K.FEA ağı, 1,4G+1,6Q.
    /// Mesnet düğümlerinde yalnız çökme tutulur. Sarkan kirişler eğilme çubuğu olarak eklenir.
    /// Donatı momentleri burulma dahil (Wood–Armer) hesaplanır.
    /// </summary>
    internal static class FeaPlakCozucu
    {
        private static readonly double[] Xi = { -1, 1, 1, -1 }, Eta = { -1, -1, 1, 1 };

        public static FeaPlakSonuc Coz(FeaPlakModel m, out string hata, double gKat = 1.4, double qKat = 1.6, double paspayiCm = 3.0, double nu = 0.2, double E = 3.2e6)
        {
            hata = null;
            int nn = m.Dugumler.Count;
            var s = new FeaPlakSonuc
            {
                W = new double[nn], Mx = new double[nn], My = new double[nn], Mxy = new double[nn],
                AsxAlt = new double[nn], AsyAlt = new double[nn], AsxUst = new double[nn], AsyUst = new double[nn], Aktif = new bool[nn]
            };
            var kom = new HashSet<int>[nn];
            double[] dugumKal = new double[nn];
            foreach (var e in m.Elemanlar)
            {
                foreach (int a in e.N)
                {
                    if (a < 0 || a >= nn) { hata = "Eleman düğüm numarası geçersiz."; return null; }
                    s.Aktif[a] = true;
                    dugumKal[a] = Math.Max(dugumKal[a], e.KalinlikM);
                    if (kom[a] == null) kom[a] = new HashSet<int>();
                    foreach (int b in e.N) if (b != a) kom[a].Add(b);
                }
            }
            if (!m.Mesnet.Any(i => s.Aktif[i])) { hata = "Plak ağında mesnet düğümü yok."; return null; }

            // Sarkan kirişler: uç noktaları arasındaki doğru üzerindeki düğümler sırayla bağlanır.
            var kirisParca = new List<double[]>(); // n1, n2, EI
            foreach (var k in m.Kirisler)
            {
                double dx = k.X2 - k.X1, dy = k.Y2 - k.Y1, L2 = dx * dx + dy * dy;
                if (L2 < 1e-6) continue;
                var zincir = new List<KeyValuePair<double, int>>();
                for (int i = 0; i < nn; i++)
                {
                    if (!s.Aktif[i]) continue;
                    double px = m.Dugumler[i].X - k.X1, py = m.Dugumler[i].Y - k.Y1;
                    double t = (px * dx + py * dy) / L2;
                    if (t < -0.01 || t > 1.01) continue;
                    double uz = Math.Abs(px * dy - py * dx) / Math.Sqrt(L2);
                    if (uz <= 0.02) zincir.Add(new KeyValuePair<double, int>(t, i));
                }
                if (zincir.Count < 2) continue;
                zincir.Sort((a, b) => a.Key.CompareTo(b.Key));
                double tPlak = dugumKal[zincir[0].Value], D = k.DCm / 100.0, B = k.BCm / 100.0;
                if (D <= tPlak + 0.01) continue; // döşeme kalınlığında şerit (fiktif kiriş): plak zaten taşıyor
                double hw = D - tPlak;
                double I = B * hw * hw * hw / 12.0 + B * hw * (D / 2.0) * (D / 2.0);
                for (int i = 1; i < zincir.Count; i++)
                {
                    int a = zincir[i - 1].Value, b = zincir[i].Value;
                    if (a == b) continue;
                    kirisParca.Add(new[] { a, b, E * I, E / (2.0 * (1 + nu)) * 0.5 * BurulmaJ(B, D) });
                    kom[a].Add(b); kom[b].Add(a);
                }
            }
            s.KirisParca = kirisParca.Count;

            // Bant daraltma (ters Cuthill–McKee) ve denklem numaraları.
            int[] sira = Rcm(kom, s.Aktif);
            int[] eq = new int[3 * nn];
            for (int i = 0; i < eq.Length; i++) eq[i] = -1;
            int neq = 0;
            foreach (int n in sira)
            {
                if (!m.Mesnet.Contains(n)) eq[3 * n] = neq++;
                eq[3 * n + 1] = neq++;
                eq[3 * n + 2] = neq++;
            }
            s.Denklem = neq;
            int[] ilk = new int[neq];
            for (int i = 0; i < neq; i++) ilk[i] = i;
            Action<int[]> profil = dof =>
            {
                int mn = int.MaxValue;
                foreach (int d in dof) if (d >= 0 && d < mn) mn = d;
                foreach (int d in dof) if (d >= 0 && mn < ilk[d]) ilk[d] = mn;
            };
            var elDof = new List<int[]>();
            foreach (var e in m.Elemanlar)
            {
                var d = new int[12];
                for (int a = 0; a < 4; a++) for (int c = 0; c < 3; c++) d[3 * a + c] = eq[3 * e.N[a] + c];
                elDof.Add(d); profil(d);
            }
            var kirDof = new List<int[]>();
            foreach (var kp in kirisParca)
            {
                int a = (int)kp[0], b = (int)kp[1];
                var d = new[] { eq[3 * a], eq[3 * a + 1], eq[3 * a + 2], eq[3 * b], eq[3 * b + 1], eq[3 * b + 2] };
                kirDof.Add(d); profil(d);
            }
            double[][] A = new double[neq][];
            for (int j = 0; j < neq; j++) A[j] = new double[j - ilk[j] + 1];
            double[] F = new double[neq];
            Action<int[], double[,]> ekle = (dof, K) =>
            {
                int nd = dof.Length;
                for (int a = 0; a < nd; a++)
                {
                    int ja = dof[a]; if (ja < 0) continue;
                    for (int b = 0; b < nd; b++)
                    {
                        int ib = dof[b]; if (ib < 0 || ib > ja) continue;
                        A[ja][ib - ilk[ja]] += K[b, a];
                    }
                }
            };

            for (int ei = 0; ei < m.Elemanlar.Count; ei++)
            {
                var e = m.Elemanlar[ei];
                double[] x, y; int[] nd;
                Koordinat(m, e, out x, out y, out nd);
                double t = e.KalinlikM > 0.01 ? e.KalinlikM : 0.2;
                double[,] K = ElemanRijitlik(x, y, t, E, nu);
                int[] dof = new int[12];
                for (int a = 0; a < 4; a++) for (int c = 0; c < 3; c++) dof[3 * a + c] = eq[3 * nd[a] + c];
                ekle(dof, K);
                double p = 0;
                if (e.DosemeSira >= 0 && e.DosemeSira < m.Dosemeler.Count)
                    p = gKat * m.Dosemeler[e.DosemeSira].G + qKat * m.Dosemeler[e.DosemeSira].Q;
                double g = 1.0 / Math.Sqrt(3.0);
                for (int gp = 0; gp < 4; gp++)
                {
                    double xi = Xi[gp] * g, et = Eta[gp] * g;
                    double[] N, dNx, dNy; double det;
                    Sekil(x, y, xi, et, out N, out dNx, out dNy, out det);
                    for (int a = 0; a < 4; a++)
                    {
                        double f = N[a] * p * Math.Abs(det);
                        s.ToplamYuk += f;
                        if (dof[3 * a] >= 0) F[dof[3 * a]] += f;
                    }
                }
            }
            for (int i = 0; i < kirisParca.Count; i++)
            {
                int a = (int)kirisParca[i][0], b = (int)kirisParca[i][1];
                double dx = m.Dugumler[b].X - m.Dugumler[a].X, dy = m.Dugumler[b].Y - m.Dugumler[a].Y;
                double L = Math.Sqrt(dx * dx + dy * dy);
                if (L < 1e-4) continue;
                ekle(kirDof[i], KirisRijitlik(kirisParca[i][2], kirisParca[i][3], L, dx / L, dy / L));
            }
            foreach (double[] yay in m.DonmeYayi)
            {
                int yn = (int)yay[0];
                if (yn < 0 || yn >= nn || !s.Aktif[yn]) continue;
                int e1 = eq[3 * yn + 1], e2 = eq[3 * yn + 2];
                A[e1][e1 - ilk[e1]] += E * yay[1];
                A[e2][e2 - ilk[e2]] += E * yay[2];
            }
            foreach (var dy in m.DugumYukleri)
            {
                s.ToplamYuk += gKat * dy.P;
                if (eq[3 * dy.N] >= 0) F[eq[3 * dy.N]] += gKat * dy.P;
            }

            // LDLᵀ (profil saklama).
            double enBuyuk = 0;
            for (int j = 0; j < neq; j++) enBuyuk = Math.Max(enBuyuk, Math.Abs(A[j][j - ilk[j]]));
            double esik = enBuyuk * 1e-12;
            double[] dg = new double[neq];
            for (int j = 0; j < neq; j++)
            {
                double[] cj = A[j]; int fj = ilk[j];
                for (int i = fj; i < j; i++)
                {
                    double[] ci = A[i]; int fi = ilk[i];
                    double t = cj[i - fj];
                    for (int k = Math.Max(fi, fj); k < i; k++) t -= ci[k - fi] * cj[k - fj];
                    cj[i - fj] = t;
                }
                double d = cj[j - fj];
                for (int i = fj; i < j; i++)
                {
                    double l = cj[i - fj] / dg[i];
                    d -= l * cj[i - fj];
                    cj[i - fj] = l;
                }
                if (Math.Abs(d) < esik || double.IsNaN(d)) { d = enBuyuk > 0 ? enBuyuk : 1.0; s.SifirPivot++; }
                dg[j] = d;
            }
            for (int j = 0; j < neq; j++)
            {
                double[] cj = A[j]; int fj = ilk[j];
                double t = F[j];
                for (int i = fj; i < j; i++) t -= cj[i - fj] * F[i];
                F[j] = t;
            }
            for (int j = 0; j < neq; j++) F[j] /= dg[j];
            for (int j = neq - 1; j >= 0; j--)
            {
                double[] cj = A[j]; int fj = ilk[j];
                for (int i = fj; i < j; i++) F[i] -= cj[i - fj] * F[j];
            }
            double[] U = new double[3 * nn];
            for (int i = 0; i < U.Length; i++) U[i] = eq[i] >= 0 ? F[eq[i]] : 0.0;
            for (int i = 0; i < nn; i++) s.W[i] = U[3 * i];
            try { Tepkiler(m, s, U, kirisParca, gKat, qKat, E, nu); } catch { s.Tepki = null; }

            // Düğüm momentleri: elemanların köşe değerlerinin ortalaması.
            int[] adet = new int[nn];
            foreach (var e in m.Elemanlar)
            {
                double[] x, y; int[] nd;
                Koordinat(m, e, out x, out y, out nd);
                double t = e.KalinlikM > 0.01 ? e.KalinlikM : 0.2;
                double Db = E * t * t * t / (12.0 * (1 - nu * nu));
                double alan = 0;
                for (int a = 0; a < 4; a++) { int b = (a + 1) % 4; alan += x[a] * y[b] - x[b] * y[a]; }
                alan = Math.Abs(alan) / 2.0;
                bool ucgen = nd[2] == nd[3];
                for (int a = 0; a < 4; a++)
                {
                    if (ucgen && a == 3) continue;
                    // Köşede (üçgende birleşik köşeye yakın) türevler tanımsız olabildiği için biraz içeriden alınır.
                    double xi = Xi[a] * 0.98, et = Eta[a] * 0.98;
                    double[] N, dNx, dNy; double det;
                    Sekil(x, y, xi, et, out N, out dNx, out dNy, out det);
                    if (Math.Abs(det) < 1e-9 * Math.Max(alan, 1e-9)) continue;
                    double k1 = 0, k2 = 0, k3 = 0;
                    for (int b = 0; b < 4; b++)
                    {
                        double bx = U[3 * nd[b] + 1], by = U[3 * nd[b] + 2];
                        k1 += dNx[b] * bx; k2 += dNy[b] * by; k3 += dNy[b] * bx + dNx[b] * by;
                    }
                    int n = nd[a];
                    s.Mx[n] += -Db * (k1 + nu * k2);
                    s.My[n] += -Db * (k2 + nu * k1);
                    s.Mxy[n] += -Db * (1 - nu) / 2.0 * k3;
                    adet[n]++;
                }
            }
            double fcd = m.Fck / 1.5 * 10.0, fyd = m.Fyk / 1.15 * 10.0;
            for (int i = 0; i < nn; i++)
            {
                if (adet[i] == 0) continue;
                s.Mx[i] /= adet[i]; s.My[i] /= adet[i]; s.Mxy[i] /= adet[i];
                double mxA, myA, mxU, myU;
                WoodArmer(s.Mx[i], s.My[i], s.Mxy[i], out mxA, out myA, out mxU, out myU);
                double h = dugumKal[i] > 0.01 ? dugumKal[i] : 0.2;
                s.AsxAlt[i] = As(mxA, h, paspayiCm, fcd, fyd);
                s.AsyAlt[i] = As(myA, h, paspayiCm, fcd, fyd);
                s.AsxUst[i] = As(mxU, h, paspayiCm, fcd, fyd);
                s.AsyUst[i] = As(myU, h, paspayiCm, fcd, fyd);
            }
            return s;
        }

        /// <summary>Burulma momentini donatı momentine katar; çıkışlar mutlak değer (alt ve üst donatı için).</summary>
        internal static void WoodArmer(double mx, double my, double mxy, out double mxAlt, out double myAlt, out double mxUst, out double myUst)
        {
            double a = Math.Abs(mxy);
            mxAlt = mx + a; myAlt = my + a;
            if (mxAlt < 0 && myAlt < 0) { mxAlt = 0; myAlt = 0; }
            else if (mxAlt < 0) { mxAlt = 0; myAlt = Math.Abs(mx) > 1e-12 ? my + Math.Abs(mxy * mxy / mx) : my; if (myAlt < 0) myAlt = 0; }
            else if (myAlt < 0) { myAlt = 0; mxAlt = Math.Abs(my) > 1e-12 ? mx + Math.Abs(mxy * mxy / my) : mx; if (mxAlt < 0) mxAlt = 0; }
            double xu = mx - a, yu = my - a;
            if (xu > 0 && yu > 0) { xu = 0; yu = 0; }
            else if (xu > 0) { xu = 0; yu = Math.Abs(mx) > 1e-12 ? my - Math.Abs(mxy * mxy / mx) : my; if (yu > 0) yu = 0; }
            else if (yu > 0) { yu = 0; xu = Math.Abs(my) > 1e-12 ? mx - Math.Abs(mxy * mxy / my) : mx; if (xu > 0) xu = 0; }
            mxUst = -xu; myUst = -yu;
        }

        /// <summary>1 m genişlikte dikdörtgen kesit; M t·m/m, h m, sonuç cm²/m. Kesit yetmezse 999.</summary>
        internal static double As(double M, double h, double paspayiCm, double fcd, double fyd)
        {
            if (M <= 1e-9) return 0;
            double d = h - paspayiCm / 100.0;
            if (d <= 0.01) return 999;
            double kok = d * d - 2.0 * M / (0.85 * fcd);
            if (kok < 0) return 999;
            double a = d - Math.Sqrt(kok);
            return M / (fyd * (d - a / 2.0)) * 1e4;
        }

        private static void Koordinat(FeaPlakModel m, FeaPlakModel.Eleman e, out double[] x, out double[] y, out int[] nd)
        {
            nd = (int[])e.N.Clone();
            x = new double[4]; y = new double[4];
            for (int a = 0; a < 4; a++) { x[a] = m.Dugumler[nd[a]].X; y[a] = m.Dugumler[nd[a]].Y; }
            double alan = 0;
            for (int a = 0; a < 4; a++) { int b = (a + 1) % 4; alan += x[a] * y[b] - x[b] * y[a]; }
            if (alan < 0)
            {
                // Saat yönünde verilmiş: 2. ve 4. düğüm yer değiştirir.
                int tn = nd[1]; nd[1] = nd[3]; nd[3] = tn;
                double tx = x[1]; x[1] = x[3]; x[3] = tx;
                double ty = y[1]; y[1] = y[3]; y[3] = ty;
            }
        }

        private static void Sekil(double[] x, double[] y, double xi, double et, out double[] N, out double[] dNx, out double[] dNy, out double det)
        {
            N = new double[4]; dNx = new double[4]; dNy = new double[4];
            double[] dxi = new double[4], det_ = new double[4];
            double xXi = 0, yXi = 0, xEt = 0, yEt = 0;
            for (int a = 0; a < 4; a++)
            {
                N[a] = 0.25 * (1 + Xi[a] * xi) * (1 + Eta[a] * et);
                dxi[a] = 0.25 * Xi[a] * (1 + Eta[a] * et);
                det_[a] = 0.25 * Eta[a] * (1 + Xi[a] * xi);
                xXi += dxi[a] * x[a]; yXi += dxi[a] * y[a]; xEt += det_[a] * x[a]; yEt += det_[a] * y[a];
            }
            det = xXi * yEt - yXi * xEt;
            double inv = Math.Abs(det) > 1e-14 ? 1.0 / det : 0.0;
            for (int a = 0; a < 4; a++)
            {
                dNx[a] = (yEt * dxi[a] - yXi * det_[a]) * inv;
                dNy[a] = (-xEt * dxi[a] + xXi * det_[a]) * inv;
            }
        }

        /// <summary>Doğal koordinatta kayma şekil değiştirmesi satırı (12 serbestlik): yon 0 = ξ, 1 = η.</summary>
        private static double[] KaymaSatiri(double[] x, double[] y, double xi, double et, int yon)
        {
            var r = new double[12];
            double xd = 0, yd = 0;
            double[] dN = new double[4], N = new double[4];
            for (int a = 0; a < 4; a++)
            {
                N[a] = 0.25 * (1 + Xi[a] * xi) * (1 + Eta[a] * et);
                dN[a] = yon == 0 ? 0.25 * Xi[a] * (1 + Eta[a] * et) : 0.25 * Eta[a] * (1 + Xi[a] * xi);
                xd += dN[a] * x[a]; yd += dN[a] * y[a];
            }
            for (int a = 0; a < 4; a++)
            {
                r[3 * a] = dN[a];
                r[3 * a + 1] = -N[a] * xd;
                r[3 * a + 2] = -N[a] * yd;
            }
            return r;
        }

        private static double[,] ElemanRijitlik(double[] x, double[] y, double t, double E, double nu)
        {
            var K = new double[12, 12];
            double Db = E * t * t * t / (12.0 * (1 - nu * nu));
            double Gs = E / (2.0 * (1 + nu)) * t * 5.0 / 6.0;
            double[] gA = KaymaSatiri(x, y, 0, -1, 0), gC = KaymaSatiri(x, y, 0, 1, 0);
            double[] gD = KaymaSatiri(x, y, -1, 0, 1), gB = KaymaSatiri(x, y, 1, 0, 1);
            double g = 1.0 / Math.Sqrt(3.0);
            for (int gp = 0; gp < 4; gp++)
            {
                double xi = Xi[gp] * g, et = Eta[gp] * g;
                double[] N, dNx, dNy; double det;
                Sekil(x, y, xi, et, out N, out dNx, out dNy, out det);
                double w = Math.Abs(det);
                if (w < 1e-14) continue;
                var B = new double[3, 12];
                for (int a = 0; a < 4; a++)
                {
                    B[0, 3 * a + 1] = dNx[a];
                    B[1, 3 * a + 2] = dNy[a];
                    B[2, 3 * a + 1] = dNy[a];
                    B[2, 3 * a + 2] = dNx[a];
                }
                double[,] C = { { Db, Db * nu, 0 }, { Db * nu, Db, 0 }, { 0, 0, Db * (1 - nu) / 2.0 } };
                for (int i = 0; i < 12; i++)
                    for (int j = 0; j < 12; j++)
                    {
                        double v = 0;
                        for (int p = 0; p < 3; p++)
                            for (int q = 0; q < 3; q++)
                                v += B[p, i] * C[p, q] * B[q, j];
                        K[i, j] += v * w;
                    }
                // Kayma: kenar orta noktalarından ara değer (MITC4), sonra kartezyene dönüşüm.
                double xXi = 0, yXi = 0, xEt = 0, yEt = 0;
                for (int a = 0; a < 4; a++)
                {
                    double dxi = 0.25 * Xi[a] * (1 + Eta[a] * et), de = 0.25 * Eta[a] * (1 + Xi[a] * xi);
                    xXi += dxi * x[a]; yXi += dxi * y[a]; xEt += de * x[a]; yEt += de * y[a];
                }
                double inv = 1.0 / det;
                var gx = new double[12]; var gy = new double[12];
                for (int i = 0; i < 12; i++)
                {
                    double gxi = 0.5 * (1 - et) * gA[i] + 0.5 * (1 + et) * gC[i];
                    double get = 0.5 * (1 - xi) * gD[i] + 0.5 * (1 + xi) * gB[i];
                    gx[i] = (yEt * gxi - yXi * get) * inv;
                    gy[i] = (-xEt * gxi + xXi * get) * inv;
                }
                for (int i = 0; i < 12; i++)
                    for (int j = 0; j < 12; j++)
                        K[i, j] += Gs * (gx[i] * gx[j] + gy[i] * gy[j]) * w;
            }
            return K;
        }

        /// <summary>Eğilme çubuğu; serbestlikler düğüm başına (w, βx, βy), eksen dönmesi β = βx·c + βy·s.</summary>
        /// <summary>Dikdörtgen kesit burulma sabiti (m⁴).</summary>
        private static double BurulmaJ(double b, double h)
        {
            double a = Math.Max(b, h), c = Math.Min(b, h);
            if (c <= 0) return 0;
            return a * c * c * c * (1.0 / 3.0 - 0.21 * c / a * (1 - c * c * c * c / (12 * a * a * a * a)));
        }

        /// <summary>Mesnet tepkileri: R = f − K·u (çökme serbestliği tutulan düğümlerde), yay momentleri M = k·θ.</summary>
        private static void Tepkiler(FeaPlakModel m, FeaPlakSonuc s, double[] U, List<double[]> kirisParca, double gKat, double qKat, double E, double nu)
        {
            int nn = m.Dugumler.Count;
            double[] R = new double[nn], RK = new double[nn];
            s.ElYuk = new double[m.Elemanlar.Count];
            double g = 1.0 / Math.Sqrt(3.0);
            for (int ei = 0; ei < m.Elemanlar.Count; ei++)
            {
                var e = m.Elemanlar[ei];
                double[] x, y; int[] nd;
                Koordinat(m, e, out x, out y, out nd);
                if (!nd.Any(n => m.Mesnet.Contains(n)) && !(e.DosemeSira >= 0)) continue;
                double p = 0;
                if (e.DosemeSira >= 0 && e.DosemeSira < m.Dosemeler.Count)
                    p = gKat * m.Dosemeler[e.DosemeSira].G + qKat * m.Dosemeler[e.DosemeSira].Q;
                s.ElYuk[ei] = p;
                if (!nd.Any(n => m.Mesnet.Contains(n))) continue;
                double t = e.KalinlikM > 0.01 ? e.KalinlikM : 0.2;
                double[,] K = ElemanRijitlik(x, y, t, E, nu);
                double[] fe = new double[4];
                for (int gp = 0; gp < 4; gp++)
                {
                    double[] N, dNx, dNy; double det;
                    Sekil(x, y, Xi[gp] * g, Eta[gp] * g, out N, out dNx, out dNy, out det);
                    for (int a = 0; a < 4; a++) fe[a] += N[a] * p * Math.Abs(det);
                }
                for (int a = 0; a < 4; a++)
                {
                    if (!m.Mesnet.Contains(nd[a])) continue;
                    double ku = 0;
                    for (int b = 0; b < 4; b++) for (int c = 0; c < 3; c++) ku += K[3 * a, 3 * b + c] * U[3 * nd[b] + c];
                    R[nd[a]] += fe[a] - ku;
                }
            }
            foreach (var kp in kirisParca)
            {
                int a = (int)kp[0], b = (int)kp[1];
                if (!m.Mesnet.Contains(a) && !m.Mesnet.Contains(b)) continue;
                double dx = m.Dugumler[b].X - m.Dugumler[a].X, dy = m.Dugumler[b].Y - m.Dugumler[a].Y;
                double L = Math.Sqrt(dx * dx + dy * dy);
                if (L < 1e-4) continue;
                double[,] K = KirisRijitlik(kp[2], kp[3], L, dx / L, dy / L);
                int[] dof = { 3 * a, 3 * a + 1, 3 * a + 2, 3 * b, 3 * b + 1, 3 * b + 2 };
                for (int r = 0; r < 6; r += 3)
                {
                    int n = r == 0 ? a : b;
                    if (!m.Mesnet.Contains(n)) continue;
                    double ku = 0;
                    for (int c = 0; c < 6; c++) ku += K[r, c] * U[dof[c]];
                    R[n] -= ku;
                    RK[n] -= ku;
                }
            }
            foreach (var dy in m.DugumYukleri) if (m.Mesnet.Contains(dy.N)) R[dy.N] += gKat * dy.P;
            s.Tepki = R;
            s.TepkiKiris = RK;
            s.YayMx = new double[nn]; s.YayMy = new double[nn];
            foreach (double[] yay in m.DonmeYayi)
            {
                int n = (int)yay[0];
                if (n < 0 || n >= nn) continue;
                s.YayMx[n] += E * yay[1] * U[3 * n + 1];
                s.YayMy[n] += E * yay[2] * U[3 * n + 2];
            }
        }

        private static double[,] KirisRijitlik(double EI, double GJ, double L, double c, double sn)
        {
            double k = EI / (L * L * L);
            double[,] kb =
            {
                { 12 * k, 6 * L * k, -12 * k, 6 * L * k },
                { 6 * L * k, 4 * L * L * k, -6 * L * k, 2 * L * L * k },
                { -12 * k, -6 * L * k, 12 * k, -6 * L * k },
                { 6 * L * k, 2 * L * L * k, -6 * L * k, 4 * L * L * k }
            };
            var T = new double[4, 6];
            T[0, 0] = 1; T[1, 1] = c; T[1, 2] = sn; T[2, 3] = 1; T[3, 4] = c; T[3, 5] = sn;
            var K = new double[6, 6];
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                {
                    double v = 0;
                    for (int p = 0; p < 4; p++)
                        for (int q = 0; q < 4; q++)
                            v += T[p, i] * kb[p, q] * T[q, j];
                    K[i, j] = v;
                }
            // Burulma: kiriş eksenine dik plak eğimi βn = -βx·s + βy·c.
            double kt = GJ / L;
            double[] tn = { 0, -sn, c, 0, sn, -c };
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 6; j++)
                    K[i, j] += kt * tn[i] * tn[j];
            return K;
        }

        private static int[] Rcm(HashSet<int>[] kom, bool[] aktif)
        {
            int nn = aktif.Length;
            var sira = new List<int>();
            var gorulen = new bool[nn];
            var adaylar = Enumerable.Range(0, nn).Where(i => aktif[i]).OrderBy(i => kom[i].Count).ToList();
            foreach (int bas in adaylar)
            {
                if (gorulen[bas]) continue;
                var q = new Queue<int>();
                q.Enqueue(bas); gorulen[bas] = true;
                while (q.Count > 0)
                {
                    int n = q.Dequeue();
                    sira.Add(n);
                    foreach (int b in kom[n].Where(b => !gorulen[b]).OrderBy(b => kom[b].Count))
                    {
                        gorulen[b] = true; q.Enqueue(b);
                    }
                }
            }
            sira.Reverse();
            return sira.ToArray();
        }
    }
}
