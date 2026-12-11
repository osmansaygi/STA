namespace CelikIsiklik
{
    /// <summary>
    /// Düzlem çerçeve (rijitlik yöntemi). Birimler kN, m. Düğüm serbestlikleri: u (x), w (z, yukarı), θ (saat yönü tersi).
    /// Çubuk yükleri yerel eksende düzgün yayılı: qx eksen boyunca, qy eksene dik (yerel y = eksen yönü 90° saat yönü tersi).
    /// </summary>
    public sealed class Cerceve
    {
        public sealed class Cubuk
        {
            public int I, J; public double EA, EI; public bool MafsalI, MafsalJ;
            public string Grup = "";      // "K" kemer, "D" yan dikme, "G" gergi …
            public bool YalnizCekme;
        }

        public readonly List<(double X, double Z)> Dugum = new();
        public readonly List<Cubuk> Cubuklar = new();
        public readonly List<(int D, bool U, bool W, bool T)> Mesnet = new();

        public int DugumEkle(double x, double z) { Dugum.Add((x, z)); return Dugum.Count - 1; }
        public Cubuk CubukEkle(int i, int j, double ea, double ei, string grup = "", bool mi = false, bool mj = false)
        { var c = new Cubuk { I = i, J = j, EA = ea, EI = ei, Grup = grup, MafsalI = mi, MafsalJ = mj }; Cubuklar.Add(c); return c; }

        public (double L, double C, double S) Yon(Cubuk c)
        {
            var a = Dugum[c.I]; var b = Dugum[c.J];
            double dx = b.X - a.X, dz = b.Z - a.Z, l = Math.Sqrt(dx * dx + dz * dz);
            return (l, dx / l, dz / l);
        }

        /// <summary>Bir yükleme: düğüm kuvvetleri (Fx, Fz, M) ve çubuk yayılı yükleri (yerel qx, qy).</summary>
        public sealed class Yukleme
        {
            public readonly Dictionary<int, (double Fx, double Fz, double M)> Dugum = new();
            public readonly Dictionary<int, (double Qx, double Qy)> Cubuk = new();
            public void D(int d, double fx, double fz, double m = 0) { Dugum.TryGetValue(d, out var v); Dugum[d] = (v.Fx + fx, v.Fz + fz, v.M + m); }
            public void C(int c, double qx, double qy) { Cubuk.TryGetValue(c, out var v); Cubuk[c] = (v.Qx + qx, v.Qy + qy); }
            /// <summary>Genel eksende yayılı (birim çubuk boyuna) yükü yerel eksene çevirir.</summary>
            public void Genel(Cerceve f, int c, double gx, double gz) { var (_, co, si) = f.Yon(f.Cubuklar[c]); C(c, gx * co + gz * si, -gx * si + gz * co); }
            public Yukleme Carp(double k)
            {
                var y = new Yukleme();
                foreach (var kv in Dugum) y.Dugum[kv.Key] = (kv.Value.Fx * k, kv.Value.Fz * k, kv.Value.M * k);
                foreach (var kv in Cubuk) y.Cubuk[kv.Key] = (kv.Value.Qx * k, kv.Value.Qy * k);
                return y;
            }
            public static Yukleme Topla(IEnumerable<(Yukleme Y, double K)> l)
            {
                var t = new Yukleme();
                foreach (var (y, k) in l)
                {
                    if (y == null || Math.Abs(k) < 1e-12) continue;
                    foreach (var kv in y.Dugum) t.D(kv.Key, kv.Value.Fx * k, kv.Value.Fz * k, kv.Value.M * k);
                    foreach (var kv in y.Cubuk) t.C(kv.Key, kv.Value.Qx * k, kv.Value.Qy * k);
                }
                return t;
            }
        }

        /// <summary>Çözüm: düğüm yer değiştirmeleri, çubuk uç kuvvetleri (yerel, çubuğa etkiyen), mesnet tepkileri.</summary>
        public sealed class Sonuc
        {
            public double[] U;
            public (double Ni, double Vi, double Mi, double Nj, double Vj, double Mj)[] Uc;
            public (double Qx, double Qy)[] Q;
            public Dictionary<int, (double Rx, double Rz, double M)> Tepki = new();
            public bool[] Pasif;
        }

        private double[,] YerelK(Cubuk c, double l)
        {
            double ea = c.EA / l, ei = c.EI, l2 = l * l, l3 = l2 * l;
            var k = new double[6, 6];
            k[0, 0] = ea; k[0, 3] = -ea; k[3, 0] = -ea; k[3, 3] = ea;
            double[,] b = { { 12 * ei / l3, 6 * ei / l2, -12 * ei / l3, 6 * ei / l2 }, { 6 * ei / l2, 4 * ei / l, -6 * ei / l2, 2 * ei / l }, { -12 * ei / l3, -6 * ei / l2, 12 * ei / l3, -6 * ei / l2 }, { 6 * ei / l2, 2 * ei / l, -6 * ei / l2, 4 * ei / l } };
            int[] m = { 1, 2, 4, 5 };
            for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) k[m[i], m[j]] = b[i, j];
            return k;
        }

        /// <summary>Yerel rijitlik ve ankastre uç kuvvetleri (mafsallar statik yoğunlaştırma ile).</summary>
        private (double[,] K, double[] F) Eleman(Cubuk c, double qx, double qy)
        {
            var (l, _, _) = Yon(c);
            var k = YerelK(c, l);
            var f = new double[] { -qx * l / 2, -qy * l / 2, -qy * l * l / 12, -qx * l / 2, -qy * l / 2, qy * l * l / 12 };
            foreach (var r in new[] { c.MafsalI ? 2 : -1, c.MafsalJ ? 5 : -1 })
            {
                if (r < 0 || Math.Abs(k[r, r]) < 1e-14) continue;
                double krr = k[r, r], fr = f[r];
                var kk = new double[6, 6]; var ff = new double[6];
                for (int i = 0; i < 6; i++) { ff[i] = f[i] - k[i, r] * fr / krr; for (int j = 0; j < 6; j++) kk[i, j] = k[i, j] - k[i, r] * k[r, j] / krr; }
                k = kk; f = ff;
            }
            return (k, f);
        }

        private static double[,] T(double co, double si) => new double[,]
        {
            { co, si, 0, 0, 0, 0 }, { -si, co, 0, 0, 0, 0 }, { 0, 0, 1, 0, 0, 0 },
            { 0, 0, 0, co, si, 0 }, { 0, 0, 0, -si, co, 0 }, { 0, 0, 0, 0, 0, 1 },
        };

        public Sonuc Coz(Yukleme y)
        {
            var pasif = new bool[Cubuklar.Count];
            for (int tur = 0; tur < 6; tur++)
            {
                var s = Coz1(y, pasif);
                bool degisti = false;
                for (int i = 0; i < Cubuklar.Count; i++)
                    if (Cubuklar[i].YalnizCekme && !pasif[i] && -s.Uc[i].Ni < -1e-6) { pasif[i] = true; degisti = true; }
                if (!degisti) { s.Pasif = pasif; return s; }
            }
            var son = Coz1(y, pasif); son.Pasif = pasif; return son;
        }

        private Sonuc Coz1(Yukleme y, bool[] pasif)
        {
            int n = Dugum.Count * 3;
            var K = new double[n, n]; var F = new double[n];
            foreach (var kv in y.Dugum) { F[kv.Key * 3] += kv.Value.Fx; F[kv.Key * 3 + 1] += kv.Value.Fz; F[kv.Key * 3 + 2] += kv.Value.M; }
            var el = new (double[,] K, double[] F, double[,] T)[Cubuklar.Count];
            for (int e = 0; e < Cubuklar.Count; e++)
            {
                var c = Cubuklar[e]; var (_, co, si) = Yon(c);
                y.Cubuk.TryGetValue(e, out var q);
                var (k, f) = Eleman(c, q.Qx, q.Qy);
                if (pasif[e]) { k = new double[6, 6]; f = new double[6]; }
                var t = T(co, si);
                el[e] = (k, f, t);
                int[] d = { c.I * 3, c.I * 3 + 1, c.I * 3 + 2, c.J * 3, c.J * 3 + 1, c.J * 3 + 2 };
                // Kg = Tᵀ k T, Fg = Tᵀ f
                for (int i = 0; i < 6; i++)
                {
                    double fg = 0; for (int a = 0; a < 6; a++) fg += t[a, i] * f[a];
                    F[d[i]] -= fg;
                    for (int j = 0; j < 6; j++)
                    {
                        double s = 0;
                        for (int a = 0; a < 6; a++) { if (t[a, i] == 0) continue; for (int b = 0; b < 6; b++) s += t[a, i] * k[a, b] * t[b, j]; }
                        K[d[i], d[j]] += s;
                    }
                }
            }
            var sabit = new bool[n];
            foreach (var m in Mesnet) { if (m.U) sabit[m.D * 3] = true; if (m.W) sabit[m.D * 3 + 1] = true; if (m.T) sabit[m.D * 3 + 2] = true; }
            // bağlantısız dönme serbestliklerini (yalnız mafsallı uçlar) küçük yay ile tut
            for (int i = 0; i < n; i++) if (Math.Abs(K[i, i]) < 1e-9) K[i, i] += 1e-6;
            var A = (double[,])K.Clone(); var B = (double[])F.Clone();
            for (int i = 0; i < n; i++) if (sabit[i]) { for (int j = 0; j < n; j++) { A[i, j] = 0; A[j, i] = 0; } A[i, i] = 1; B[i] = 0; }
            var u = Gauss(A, B);
            var r = new Sonuc { U = u, Uc = new (double, double, double, double, double, double)[Cubuklar.Count], Q = new (double, double)[Cubuklar.Count] };
            for (int e = 0; e < Cubuklar.Count; e++)
            {
                var c = Cubuklar[e]; var (k, f, t) = el[e];
                int[] d = { c.I * 3, c.I * 3 + 1, c.I * 3 + 2, c.J * 3, c.J * 3 + 1, c.J * 3 + 2 };
                var ul = new double[6];
                for (int i = 0; i < 6; i++) { double s = 0; for (int j = 0; j < 6; j++) s += t[i, j] * u[d[j]]; ul[i] = s; }
                var p = new double[6];
                for (int i = 0; i < 6; i++) { double s = f[i]; for (int j = 0; j < 6; j++) s += k[i, j] * ul[j]; p[i] = s; }
                r.Uc[e] = (p[0], p[1], p[2], p[3], p[4], p[5]);
                y.Cubuk.TryGetValue(e, out var q); r.Q[e] = pasif[e] ? (0, 0) : (q.Qx, q.Qy);
            }
            // mesnet tepkileri: K·u − F (yalnız sabit serbestlikler)
            foreach (var m in Mesnet)
            {
                double R(int i) { if (!sabit[i]) return 0; double s = -F[i]; for (int j = 0; j < n; j++) s += K[i, j] * u[j]; return s; }
                r.Tepki[m.D] = (R(m.D * 3), R(m.D * 3 + 1), R(m.D * 3 + 2));
            }
            return r;
        }

        private static double[] Gauss(double[,] a, double[] b)
        {
            int n = b.Length;
            for (int c = 0; c < n; c++)
            {
                int p = c; for (int i = c + 1; i < n; i++) if (Math.Abs(a[i, c]) > Math.Abs(a[p, c])) p = i;
                if (p != c) { for (int j = 0; j < n; j++) (a[c, j], a[p, j]) = (a[p, j], a[c, j]); (b[c], b[p]) = (b[p], b[c]); }
                double d = a[c, c]; if (Math.Abs(d) < 1e-14) throw new InvalidOperationException("Çerçeve modeli kararsız (mesnet / mafsal düzeni).");
                for (int i = c + 1; i < n; i++)
                {
                    double m = a[i, c] / d; if (m == 0) continue;
                    for (int j = c; j < n; j++) a[i, j] -= m * a[c, j];
                    b[i] -= m * b[c];
                }
            }
            var x = new double[n];
            for (int i = n - 1; i >= 0; i--) { double s = b[i]; for (int j = i + 1; j < n; j++) s -= a[i, j] * x[j]; x[i] = s / a[i, i]; }
            return x;
        }

        /// <summary>Çubuk iç kuvvetleri (çekme +, sehim yönünde pozitif moment) t ∈ [0, 1] noktasında.</summary>
        public (double N, double V, double M) Ic(Sonuc s, int e, double t)
        {
            var (l, _, _) = Yon(Cubuklar[e]); double x = t * l;
            var u = s.Uc[e]; var q = s.Q[e];
            return (-u.Ni - q.Qx * x, u.Vi + q.Qy * x, -u.Mi + u.Vi * x + q.Qy * x * x / 2);
        }

        /// <summary>Çubuk boyunca en büyük |M| ve o çubuktaki en büyük basınç / çekme.</summary>
        public (double Mmax, double Nbas, double Ncek, double Vmax) Zarf(Sonuc s, int e)
        {
            double mm = 0, nb = 0, nc = 0, vm = 0;
            for (int i = 0; i <= 10; i++)
            {
                var (n, v, m) = Ic(s, e, i / 10.0);
                mm = Math.Max(mm, Math.Abs(m)); vm = Math.Max(vm, Math.Abs(v));
                nb = Math.Max(nb, -n); nc = Math.Max(nc, n);
            }
            return (mm, nb, nc, vm);
        }
    }
}
