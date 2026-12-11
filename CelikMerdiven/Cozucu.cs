namespace CelikMerdiven
{
    /// <summary>Uzay çubuk elemanı (rijitlik yöntemi). Birimler kN, m. Yerel x: çubuk ekseni; yerel z: "yukarı" (güçlü eksen eğilmesi x–z düzleminde).</summary>
    public sealed class Cubuk3D
    {
        public int I, J;
        public double L, EA, EIy, EIz, GJ;   // EIy: yerel y etrafında (güçlü eksen), EIz: yerel z etrafında (zayıf eksen)
        /// <summary>Uç mafsalı: i / j ucunda eğilme momentleri (yerel y ve z etrafında) serbest; burulma ve kuvvetler aktarılır.</summary>
        public bool MafsalI, MafsalJ;
        public double[,] R;                  // 3×3: satırlar yerel eksenlerin genel bileşenleri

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
            // uç mafsalı: serbest dönme serbestliklerinin statik yoğuşturulması (o uçta moment sıfır)
            var bos = new List<int>(); if (MafsalI) bos.AddRange(new[] { 4, 5 }); if (MafsalJ) bos.AddRange(new[] { 10, 11 });
            foreach (int d in bos)
            {
                double kd = k[d, d]; if (Math.Abs(kd) < 1e-12) continue;
                for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) if (i != d && j != d) k[i, j] -= k[i, d] * k[d, j] / kd;
                for (int i = 0; i < 12; i++) { k[i, d] = 0; k[d, i] = 0; }
            }
            return k;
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
            var d = Yerel(u); var k = YerelK(); var f = new double[12];
            for (int i = 0; i < 12; i++) { double s = 0; for (int j = 0; j < 12; j++) s += k[i, j] * d[j]; f[i] = s; }
            return f;
        }
    }

    /// <summary>Doğrusal elastik uzay çerçeve çözücüsü (yoğun Cholesky) ve en küçük doğal frekans (ters iterasyon).</summary>
    public sealed class Cozucu
    {
        public readonly int Dugum; public readonly bool[] Tutulu; public readonly List<Cubuk3D> Cubuklar;
        private double[][] _k;     // tam rijitlik matrisi
        private double[][] _l;     // serbest serbestlikler için Cholesky çarpanı
        private int[] _serbest;

        public Cozucu(int dugum, bool[] tutulu, List<Cubuk3D> cubuklar) { Dugum = dugum; Tutulu = tutulu; Cubuklar = cubuklar; Kur(); }

        private void Kur()
        {
            int n = Dugum * 6;
            _k = new double[n][]; for (int i = 0; i < n; i++) _k[i] = new double[n];
            foreach (var c in Cubuklar)
            {
                var k = c.YerelK(); var r = c.R;
                // T = blok köşegen (R,R,R,R): Kg = Tᵀ k T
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
                int[] g = new int[12];
                for (int i = 0; i < 6; i++) { g[i] = c.I * 6 + i; g[6 + i] = c.J * 6 + i; }
                for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) _k[g[i]][g[j]] += kg[i, j];
            }
            // sayısal kararlılık: dönme serbestliklerine ihmal edilebilir yay (kendi ekseni etrafında serbest dönen çubuk mekanizmasını önler)
            double kmax = 0; for (int i = 0; i < n; i++) kmax = Math.Max(kmax, _k[i][i]);
            for (int d = 0; d < Dugum; d++) for (int r = 3; r < 6; r++) _k[d * 6 + r][d * 6 + r] += kmax * 1e-10;

            _serbest = Enumerable.Range(0, n).Where(i => !Tutulu[i]).ToArray();
            int m = _serbest.Length;
            _l = new double[m][];
            for (int i = 0; i < m; i++)
            {
                _l[i] = new double[i + 1];
                var ki = _k[_serbest[i]];
                for (int j = 0; j <= i; j++)
                {
                    double s = ki[_serbest[j]];
                    var li = _l[i]; var lj = _l[j];
                    for (int p = 0; p < j; p++) s -= li[p] * lj[p];
                    if (i == j)
                    {
                        if (s <= kmax * 1e-13) throw new InvalidOperationException("Taşıyıcı sistem kararsız (mekanizma): mesnet ve kolon yerleşimini kontrol edin.");
                        li[j] = Math.Sqrt(s);
                    }
                    else li[j] = s / lj[j];
                }
            }
        }

        private double[] ServestCoz(double[] b)
        {
            int m = _serbest.Length; var y = new double[m];
            for (int i = 0; i < m; i++) { double s = b[i]; var li = _l[i]; for (int p = 0; p < i; p++) s -= li[p] * y[p]; y[i] = s / li[i]; }
            for (int i = m - 1; i >= 0; i--) { double s = y[i]; for (int p = i + 1; p < m; p++) s -= _l[p][i] * y[p]; y[i] = s / _l[i][i]; }
            return y;
        }

        /// <summary>Düğüm yükleri (6n) için yer değiştirmeler (6n).</summary>
        public double[] Coz(double[] f)
        {
            var b = _serbest.Select(i => f[i]).ToArray();
            var x = ServestCoz(b);
            var u = new double[Dugum * 6];
            for (int i = 0; i < _serbest.Length; i++) u[_serbest[i]] = x[i];
            return u;
        }

        /// <summary>Mesnet tepkileri (6n; yalnız tutulu serbestliklerde): R = K·u − F.</summary>
        public double[] Tepki(double[] u, double[] f)
        {
            int n = Dugum * 6; var r = new double[n];
            for (int i = 0; i < n; i++)
            {
                if (!Tutulu[i]) continue;
                double s = 0; var ki = _k[i];
                for (int j = 0; j < n; j++) s += ki[j] * u[j];
                r[i] = s - f[i];
            }
            return r;
        }

        /// <summary>
        /// İlk <paramref name="p"/> doğal titreşim modu: alt uzay yinelemesi (K⁻¹M, Rayleigh–Ritz, Jacobi). Frekans (Hz) ve 6n mod şekli, küçükten büyüğe.
        /// Kütle: düğüm öteleme kütleleri (t), 6n dizisi.
        /// </summary>
        public List<(double F, double[] Mod)> Modlar(double[] kutle, int p = 6)
        {
            int m = _serbest.Length; p = Math.Min(p, Math.Max(1, m));
            int q = Math.Min(m, p + 4);                                    // fazladan vektörle daha hızlı yakınsama
            var mm = _serbest.Select(i => Math.Max(kutle[i], 1e-12)).ToArray();
            var X = new double[q][];
            for (int j = 0; j < q; j++)
            {
                X[j] = new double[m];
                for (int i = 0; i < m; i++) { int yon = _serbest[i] % 6; X[j][i] = (yon == j % 3 ? 1.0 : 0.05) * (1 + 0.37 * Math.Sin(0.7 * i * (j + 1))); }
            }
            double[] onceki = null; double[] lam = new double[q];
            for (int it = 0; it < 80; it++)
            {
                var Y = new double[q][];
                for (int j = 0; j < q; j++) { var b = new double[m]; for (int i = 0; i < m; i++) b[i] = mm[i] * X[j][i]; Y[j] = ServestCoz(b); }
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
                for (int j = 0; j < q; j++)
                {
                    var x = new double[m];
                    for (int a = 0; a < q; a++) { double v = vec[a, j]; if (v == 0) continue; for (int i = 0; i < m; i++) x[i] += Y[a][i] * v; }
                    X[j] = x;
                }
                if (onceki != null && Enumerable.Range(0, p).All(j => Math.Abs(lam[j] - onceki[j]) <= 1e-8 * Math.Abs(lam[j]))) break;
                onceki = (double[])lam.Clone();
            }
            var r = new List<(double, double[])>();
            for (int j = 0; j < p; j++)
            {
                var mod = new double[Dugum * 6];
                for (int i = 0; i < m; i++) mod[_serbest[i]] = X[j][i];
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

        /// <summary>En küçük doğal frekans (Hz) ve mod şekli. Kütle: düğüm öteleme kütleleri (t = kN·s²/m), 6n dizisi.</summary>
        public (double F, double[] Mod) Frekans(double[] kutle)
        {
            int m = _serbest.Length;
            var mm = _serbest.Select(i => Math.Max(kutle[i], 1e-9)).ToArray();
            var x = new double[m]; for (int i = 0; i < m; i++) x[i] = 1 + 0.01 * (i % 7);
            double w2 = 0;
            for (int it = 0; it < 200; it++)
            {
                var b = new double[m]; for (int i = 0; i < m; i++) b[i] = mm[i] * x[i];
                var y = ServestCoz(b);
                double pay = 0, payda = 0; for (int i = 0; i < m; i++) { pay += y[i] * b[i]; payda += y[i] * mm[i] * y[i]; }
                double yeni = pay / payda;
                double nrm = Math.Sqrt(payda); for (int i = 0; i < m; i++) x[i] = y[i] / nrm;
                if (it > 5 && Math.Abs(yeni - w2) < 1e-10 * yeni) { w2 = yeni; break; }
                w2 = yeni;
            }
            var mod = new double[Dugum * 6];
            for (int i = 0; i < m; i++) mod[_serbest[i]] = x[i];
            return (Math.Sqrt(Math.Max(w2, 0)) / (2 * Math.PI), mod);
        }
    }
}
