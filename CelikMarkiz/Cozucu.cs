namespace CelikMarkiz
{
    /// <summary>Uzay çubuk elemanı (rijitlik yöntemi). Birimler kN, m. Yerel x: çubuk ekseni; yerel z: "yukarı" (güçlü eksen eğilmesi x–z düzleminde).</summary>
    public sealed class Cubuk3D
    {
        public int I, J;
        public double L, EA, EIy, EIz, GJ;   // EIy: yerel y etrafında (güçlü eksen), EIz: yerel z etrafında (zayıf eksen)
        /// <summary>Uç serbestlikleri (yerel 0–11) serbest bırakılır (mafsal): statik yoğunlaştırma.</summary>
        public int[] Serbest;
        public double[,] R;                  // 3×3: satırlar yerel eksenlerin genel bileşenleri
        private double[,] _kg, _ky;

        public static double[,] Eksenler(P3 a, P3 b)
        {
            var d = b - a; double l = d.Boy;
            double xx = d.X / l, xy = d.Y / l, xz = d.Z / l;
            double zx, zy, zz;
            if (Math.Abs(xz) > 0.999) { zx = 1; zy = 0; zz = 0; }                // düşey çubuk: yerel z = genel X
            else { zx = -xz * xx; zy = -xz * xy; zz = 1 - xz * xz; double n = Math.Sqrt(zx * zx + zy * zy + zz * zz); zx /= n; zy /= n; zz /= n; }
            double yx = zy * xz - zz * xy, yy = zz * xx - zx * xz, yz = zx * xy - zy * xx;   // y = z × x
            return new[,] { { xx, xy, xz }, { yx, yy, yz }, { zx, zy, zz } };
        }

        public double[,] YerelK()
        {
            var k = new double[12, 12];
            double l = L, l2 = l * l, l3 = l2 * l;
            void S(int i, int j, double v) { k[i, j] = v; k[j, i] = v; }
            S(0, 0, EA / l); S(0, 6, -EA / l); S(6, 6, EA / l);
            S(3, 3, GJ / l); S(3, 9, -GJ / l); S(9, 9, GJ / l);
            // x–y düzleminde eğilme (v, θz): EIz
            S(1, 1, 12 * EIz / l3); S(1, 5, 6 * EIz / l2); S(1, 7, -12 * EIz / l3); S(1, 11, 6 * EIz / l2);
            S(5, 5, 4 * EIz / l); S(5, 7, -6 * EIz / l2); S(5, 11, 2 * EIz / l);
            S(7, 7, 12 * EIz / l3); S(7, 11, -6 * EIz / l2); S(11, 11, 4 * EIz / l);
            // x–z düzleminde eğilme (w, θy): EIy
            S(2, 2, 12 * EIy / l3); S(2, 4, -6 * EIy / l2); S(2, 8, -12 * EIy / l3); S(2, 10, -6 * EIy / l2);
            S(4, 4, 4 * EIy / l); S(4, 8, 6 * EIy / l2); S(4, 10, 2 * EIy / l);
            S(8, 8, 12 * EIy / l3); S(8, 10, 6 * EIy / l2); S(10, 10, 4 * EIy / l);
            if (Serbest == null || Serbest.Length == 0) return k;
            foreach (int r in Serbest)
            {
                double krr = k[r, r]; if (Math.Abs(krr) < 1e-30) continue;
                var kk = (double[,])k.Clone();
                for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) kk[i, j] = k[i, j] - k[i, r] * k[r, j] / krr;
                k = kk;
            }
            return k;
        }

        /// <summary>Genel eksenlerde eleman rijitliği: Kg = Tᵀ k T (T = blok köşegen R).</summary>
        public double[,] GenelK()
        {
            if (_kg != null) return _kg;
            var k = YerelK(); var r = R;
            var kt = new double[12, 12];
            for (int i = 0; i < 12; i++)
                for (int b = 0; b < 4; b++)
                    for (int q = 0; q < 3; q++)
                    {
                        double s = 0; for (int p = 0; p < 3; p++) s += k[i, b * 3 + p] * r[p, q];
                        kt[i, b * 3 + q] = s;
                    }
            var kg = new double[12, 12];
            for (int j = 0; j < 12; j++)
                for (int b = 0; b < 4; b++)
                    for (int q = 0; q < 3; q++)
                    {
                        double s = 0; for (int p = 0; p < 3; p++) s += r[p, q] * kt[b * 3 + p, j];
                        kg[b * 3 + q, j] = s;
                    }
            return _kg = kg;
        }

        /// <summary>Genel yer değiştirmelerden yerel uç yer değiştirmeleri (12).</summary>
        public double[] Yerel(double[] u)
        {
            var d = new double[12];
            for (int b = 0; b < 4; b++)
            {
                int g = (b < 2 ? I : J) * 6 + (b % 2) * 3;
                for (int r = 0; r < 3; r++) d[b * 3 + r] = R[r, 0] * u[g] + R[r, 1] * u[g + 1] + R[r, 2] * u[g + 2];
            }
            return d;
        }

        /// <summary>Yerel uç kuvvetleri (elemana etkiyen): [Fx,Fy,Fz,Mx,My,Mz] i ucu, sonra j ucu.</summary>
        public double[] UcKuvvet(double[] u)
        {
            var d = Yerel(u); var k = _ky ??= YerelK(); var f = new double[12];
            for (int i = 0; i < 12; i++) { double s = 0; for (int j = 0; j < 12; j++) s += k[i, j] * d[j]; f[i] = s; }
            return f;
        }
    }

    /// <summary>
    /// Doğrusal elastik uzay çerçeve çözücüsü: değişken bantlı (skyline) Cholesky. Düğümler bant genişliği küçük olacak sırada numaralanmalıdır
    /// (platformda x, sonra y). Doğal titreşim modları alt uzay yinelemesiyle.
    /// </summary>
    public sealed class Cozucu
    {
        public readonly int Dugum; public readonly bool[] Tutulu; public readonly List<Cubuk3D> Cubuklar;
        private int[] _es;          // serbestlik → serbest sıra no (tutulu: −1)
        private int[] _ilk;         // satırın ilk dolu sütunu
        private double[][] _l;      // Cholesky çarpanı, satır i: sütun _ilk[i] … i
        private int _m;

        public Cozucu(int dugum, bool[] tutulu, List<Cubuk3D> cubuklar) { Dugum = dugum; Tutulu = tutulu; Cubuklar = cubuklar; Kur(); }

        private void Kur()
        {
            int n = Dugum * 6;
            _es = new int[n]; _m = 0;
            for (int i = 0; i < n; i++) _es[i] = Tutulu[i] ? -1 : _m++;
            int m = _m;
            _ilk = new int[m]; for (int i = 0; i < m; i++) _ilk[i] = i;
            var g = new int[12];
            foreach (var c in Cubuklar)
            {
                int en = int.MaxValue;
                for (int i = 0; i < 6; i++) { g[i] = _es[c.I * 6 + i]; g[6 + i] = _es[c.J * 6 + i]; }
                for (int i = 0; i < 12; i++) if (g[i] >= 0 && g[i] < en) en = g[i];
                for (int i = 0; i < 12; i++) if (g[i] >= 0 && _ilk[g[i]] > en) _ilk[g[i]] = en;
            }
            _l = new double[m][];
            for (int i = 0; i < m; i++) _l[i] = new double[i - _ilk[i] + 1];
            foreach (var c in Cubuklar)
            {
                var kg = c.GenelK();
                for (int i = 0; i < 6; i++) { g[i] = _es[c.I * 6 + i]; g[6 + i] = _es[c.J * 6 + i]; }
                for (int a = 0; a < 12; a++)
                {
                    int ia = g[a]; if (ia < 0) continue;
                    var row = _l[ia]; int o = _ilk[ia];
                    for (int b = 0; b < 12; b++) { int ib = g[b]; if (ib < 0 || ib > ia) continue; row[ib - o] += kg[a, b]; }
                }
            }
            // sayısal kararlılık: dönme serbestliklerine ihmal edilebilir yay (kendi ekseni etrafında serbest dönen çubuk mekanizmasını önler)
            double kmax = 0; for (int i = 0; i < m; i++) kmax = Math.Max(kmax, _l[i][i - _ilk[i]]);
            for (int d = 0; d < Dugum; d++) for (int r = 3; r < 6; r++) { int e = _es[d * 6 + r]; if (e >= 0) _l[e][e - _ilk[e]] += kmax * 1e-10; }
            for (int i = 0; i < m; i++)
            {
                var li = _l[i]; int oi = _ilk[i];
                for (int j = oi; j <= i; j++)
                {
                    var lj = _l[j]; int oj = _ilk[j];
                    double s = li[j - oi];
                    for (int p = Math.Max(oi, oj); p < j; p++) s -= li[p - oi] * lj[p - oj];
                    if (i == j)
                    {
                        if (s <= kmax * 1e-13) throw new InvalidOperationException("Taşıyıcı sistem kararsız (mekanizma): kolon, kiriş ve çapraz yerleşimini kontrol edin.");
                        li[j - oi] = Math.Sqrt(s);
                    }
                    else li[j - oi] = s / lj[j - oj];
                }
            }
        }

        private double[] ServestCoz(double[] b)
        {
            int m = _m; var y = new double[m];
            for (int i = 0; i < m; i++)
            {
                var li = _l[i]; int o = _ilk[i]; double s = b[i];
                for (int p = o; p < i; p++) s -= li[p - o] * y[p];
                y[i] = s / li[i - o];
            }
            for (int i = m - 1; i >= 0; i--)
            {
                var li = _l[i]; int o = _ilk[i];
                double x = y[i] / li[i - o]; y[i] = x;
                for (int p = o; p < i; p++) y[p] -= li[p - o] * x;
            }
            return y;
        }

        /// <summary>Düğüm yükleri (6n) için yer değiştirmeler (6n).</summary>
        public double[] Coz(double[] f)
        {
            var b = new double[_m];
            for (int i = 0; i < f.Length; i++) if (_es[i] >= 0) b[_es[i]] = f[i];
            var x = ServestCoz(b);
            var u = new double[Dugum * 6];
            for (int i = 0; i < u.Length; i++) if (_es[i] >= 0) u[i] = x[_es[i]];
            return u;
        }

        /// <summary>Mesnet tepkileri (6n; yalnız tutulu serbestliklerde): R = K·u − F.</summary>
        public double[] Tepki(double[] u, double[] f)
        {
            int n = Dugum * 6; var r = new double[n];
            var g = new int[12];
            foreach (var c in Cubuklar)
            {
                for (int i = 0; i < 6; i++) { g[i] = c.I * 6 + i; g[6 + i] = c.J * 6 + i; }
                bool tutuluVar = false; for (int i = 0; i < 12; i++) if (Tutulu[g[i]]) { tutuluVar = true; break; }
                if (!tutuluVar) continue;
                var kg = c.GenelK();
                for (int a = 0; a < 12; a++)
                {
                    if (!Tutulu[g[a]]) continue;
                    double s = 0; for (int b = 0; b < 12; b++) s += kg[a, b] * u[g[b]];
                    r[g[a]] += s;
                }
            }
            for (int i = 0; i < n; i++) if (Tutulu[i]) r[i] -= f[i];
            return r;
        }

        /// <summary>
        /// İlk <paramref name="p"/> doğal titreşim modu: alt uzay yinelemesi (K⁻¹M, Rayleigh–Ritz, Jacobi). Frekans (Hz) ve 6n mod şekli, küçükten büyüğe.
        /// Kütle: düğüm öteleme kütleleri (t), 6n dizisi.
        /// </summary>
        public List<(double F, double[] Mod)> Modlar(double[] kutle, int p = 6, int enCokTur = 40, double tol = 1e-6)
        {
            int m = _m; p = Math.Min(p, Math.Max(1, m));
            int q = Math.Min(m, p + 4);                                    // fazladan vektörle daha hızlı yakınsama
            var mm = new double[m]; var yon = new int[m];
            for (int i = 0; i < kutle.Length; i++) if (_es[i] >= 0) { mm[_es[i]] = Math.Max(kutle[i], 1e-12); yon[_es[i]] = i % 6; }
            var X = new double[q][];
            for (int j = 0; j < q; j++)
            {
                X[j] = new double[m];
                for (int i = 0; i < m; i++) X[j][i] = (yon[i] == j % 3 ? 1.0 : 0.05) * (1 + 0.37 * Math.Sin(0.7 * i * (j + 1)));
            }
            double[] onceki = null; double[] lam = new double[q];
            for (int it = 0; it < enCokTur; it++)
            {
                var Y = new double[q][];
                var Xs = X;
                System.Threading.Tasks.Parallel.For(0, q, j => { var b = new double[m]; for (int i = 0; i < m; i++) b[i] = mm[i] * Xs[j][i]; Y[j] = ServestCoz(b); });
                // indirgenmiş matrisler: Kr = Yᵀ M X, Mr = Yᵀ M Y
                var kr = new double[q, q]; var mr = new double[q, q];
                for (int a = 0; a < q; a++)
                    for (int c = a; c < q; c++)
                    {
                        double s1 = 0, s2 = 0;
                        for (int i = 0; i < m; i++) { s1 += Y[a][i] * mm[i] * X[c][i]; s2 += Y[a][i] * mm[i] * Y[c][i]; }
                        kr[a, c] = kr[c, a] = s1; mr[a, c] = mr[c, a] = s2;
                    }
                var (ev, vec) = GenelOzdeger(kr, mr);
                lam = ev;
                var Xn = new double[q][];
                for (int j = 0; j < q; j++)
                {
                    var x = new double[m];
                    for (int a = 0; a < q; a++) { double v = vec[a, j]; if (v == 0) continue; for (int i = 0; i < m; i++) x[i] += Y[a][i] * v; }
                    Xn[j] = x;
                }
                X = Xn;
                if (onceki != null && Enumerable.Range(0, p).All(j => Math.Abs(lam[j] - onceki[j]) <= tol * Math.Abs(lam[j]))) break;
                onceki = (double[])lam.Clone();
            }
            var r = new List<(double, double[])>();
            for (int j = 0; j < p; j++)
            {
                var mod = new double[Dugum * 6];
                for (int i = 0; i < mod.Length; i++) if (_es[i] >= 0) mod[i] = X[j][_es[i]];
                r.Add((Math.Sqrt(Math.Max(lam[j], 0)) / (2 * Math.PI), mod));
            }
            return r;
        }

        /// <summary>Küçük simetrik genelleştirilmiş özdeğer: K q = λ M q (M pozitif tanımlı). Cholesky ile standarda indirgenip Jacobi ile çözülür; λ küçükten büyüğe, q M-normlu.</summary>
        private static (double[] L, double[,] Q) GenelOzdeger(double[,] k, double[,] mm)
        {
            int n = k.GetLength(0);
            var l = new double[n, n];                                       // M = L Lᵀ
            for (int i = 0; i < n; i++)
                for (int j = 0; j <= i; j++)
                {
                    double s = mm[i, j]; for (int t = 0; t < j; t++) s -= l[i, t] * l[j, t];
                    l[i, j] = i == j ? Math.Sqrt(Math.Max(s, 1e-300)) : s / l[j, j];
                }
            var li = new double[n, n];                                      // L⁻¹ (alt üçgen)
            for (int j = 0; j < n; j++) { li[j, j] = 1 / l[j, j]; for (int i = j + 1; i < n; i++) { double s = 0; for (int t = j; t < i; t++) s -= l[i, t] * li[t, j]; li[i, j] = s / l[i, i]; } }
            var a = new double[n, n];                                       // A = L⁻¹ K L⁻ᵀ
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    double s = 0;
                    for (int t = 0; t < n; t++) { if (li[i, t] == 0) continue; for (int u = 0; u < n; u++) s += li[i, t] * k[t, u] * li[j, u]; }
                    a[i, j] = s;
                }
            var v = new double[n, n]; for (int i = 0; i < n; i++) v[i, i] = 1;
            for (int tur = 0; tur < 100; tur++)
            {
                double dis = 0; for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) dis += a[i, j] * a[i, j];
                if (dis < 1e-22) break;
                for (int pp = 0; pp < n; pp++)
                    for (int qq = pp + 1; qq < n; qq++)
                    {
                        if (Math.Abs(a[pp, qq]) < 1e-300) continue;
                        double th = (a[qq, qq] - a[pp, pp]) / (2 * a[pp, qq]);
                        double t = Math.Sign(th == 0 ? 1 : th) / (Math.Abs(th) + Math.Sqrt(th * th + 1)), c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                        for (int r = 0; r < n; r++) { double arp = a[r, pp], arq = a[r, qq]; a[r, pp] = c * arp - s * arq; a[r, qq] = s * arp + c * arq; }
                        for (int r = 0; r < n; r++) { double apr = a[pp, r], aqr = a[qq, r]; a[pp, r] = c * apr - s * aqr; a[qq, r] = s * apr + c * aqr; }
                        for (int r = 0; r < n; r++) { double vrp = v[r, pp], vrq = v[r, qq]; v[r, pp] = c * vrp - s * vrq; v[r, qq] = s * vrp + c * vrq; }
                    }
            }
            // Kr = Yᵀ M X = Yᵀ K Y olduğundan özdeğerler doğrudan ω²
            var sira = Enumerable.Range(0, n).OrderBy(i => a[i, i]).ToArray();
            var lam = sira.Select(i => a[i, i]).ToArray();
            var qv = new double[n, n];                                      // q = L⁻ᵀ v
            for (int jj = 0; jj < n; jj++)
            {
                int j = sira[jj];
                for (int i = 0; i < n; i++) { double s = 0; for (int t = i; t < n; t++) s += li[t, i] * v[t, j]; qv[i, jj] = s; }
            }
            return (lam, qv);
        }

    }
}
