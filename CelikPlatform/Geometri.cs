namespace CelikPlatform
{
    public readonly record struct P2(double X, double Y)
    {
        public static P2 operator +(P2 a, P2 b) => new(a.X + b.X, a.Y + b.Y);
        public static P2 operator -(P2 a, P2 b) => new(a.X - b.X, a.Y - b.Y);
        public static P2 operator *(P2 a, double k) => new(a.X * k, a.Y * k);
        public double Boy => Math.Sqrt(X * X + Y * Y);
        public double Uzaklik(P2 b) => (this - b).Boy;
    }

    public readonly record struct P3(double X, double Y, double Z)
    {
        public static P3 operator +(P3 a, P3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static P3 operator -(P3 a, P3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static P3 operator *(P3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
        public double Boy => Math.Sqrt(X * X + Y * Y + Z * Z);
        public P2 Plan => new(X, Y);
    }

    /// <summary>Düzlem çokgen yardımcıları (plan sınırı).</summary>
    public static class Cokgen
    {
        public static double Alan(IReadOnlyList<P2> p)
        {
            double a = 0;
            for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.X * v.Y - v.X * u.Y; }
            return a / 2;
        }

        public static bool Icinde(IReadOnlyList<P2> p, P2 q)
        {
            bool ic = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if ((p[i].Y > q.Y) != (p[j].Y > q.Y) && q.X < (p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) ic = !ic;
            return ic;
        }

        public static double KenaraUzaklik(IReadOnlyList<P2> p, P2 q)
        {
            double en = double.MaxValue;
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count]; var d = b - a; double l2 = d.X * d.X + d.Y * d.Y;
                double t = l2 < 1e-18 ? 0 : Math.Clamp(((q.X - a.X) * d.X + (q.Y - a.Y) * d.Y) / l2, 0, 1);
                en = Math.Min(en, q.Uzaklik(a + d * t));
            }
            return en;
        }

        /// <summary>Nokta çokgenin içinde ve kenarlardan en az <paramref name="pay"/> kadar uzakta mı (pay negatifse o kadar dışarıda da kabul).</summary>
        public static bool IcindePayli(IReadOnlyList<P2> p, P2 q, double pay)
        {
            double d = KenaraUzaklik(p, q);
            return Icinde(p, q) ? d >= pay - 1e-9 : d <= -pay + 1e-9;
        }

        /// <summary>Çokgenin x ∈ [x0, x1] şeridinde kalan parçası (Sutherland–Hodgman, iki düşey doğruyla).</summary>
        public static List<P2> Serit(IReadOnlyList<P2> p, double x0, double x1)
        {
            List<P2> Kes(IReadOnlyList<P2> g, double x, bool sagTut)
            {
                var r = new List<P2>();
                for (int i = 0; i < g.Count; i++)
                {
                    var a = g[i]; var b = g[(i + 1) % g.Count];
                    bool ia = sagTut ? a.X >= x - 1e-12 : a.X <= x + 1e-12, ib = sagTut ? b.X >= x - 1e-12 : b.X <= x + 1e-12;
                    if (ia) r.Add(a);
                    if (ia != ib) { double t = (x - a.X) / (b.X - a.X); r.Add(new P2(x, a.Y + (b.Y - a.Y) * t)); }
                }
                return r;
            }
            var s = Kes(p, x0, true);
            return s.Count < 3 ? new List<P2>() : Kes(s, x1, false);
        }

        /// <summary>Düşey doğru x = sabit ile çokgenin kesiştiği y aralıkları (içeride kalan parçalar).</summary>
        public static List<(double Y0, double Y1)> DuseyKesit(IReadOnlyList<P2> p, double x)
        {
            var ys = new List<double>();
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                if ((a.X > x) != (b.X > x)) ys.Add(a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X));
            }
            ys.Sort();
            var r = new List<(double, double)>();
            for (int i = 0; i + 1 < ys.Count; i += 2) r.Add((ys[i], ys[i + 1]));
            return r;
        }

        public static List<(double X0, double X1)> YatayKesit(IReadOnlyList<P2> p, double y) =>
            DuseyKesit(p.Select(q => new P2(q.Y, q.X)).ToList(), y);
    }
}
