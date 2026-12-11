// Kesit döngülerinden uzatılmış prizmanın aksonometrik görünüşü; görünmeyen çizgiler örnekleme ile gizlenir.
using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

public static class GizliCizgi
{
    // Blok kesit eğrilerinden kapalı döngüler (mm). ofs/k: blok -> mm dönüşümü
    public static List<List<Point2d>> Donguler(IEnumerable<Entity> ents, Point2d ofs, double k, List<string> log)
    {
        var zincir = new List<List<Point2d>>();
        Point2d M(Point3d p) => new Point2d((p.X - ofs.X) / k, (p.Y - ofs.Y) / k);
        foreach (var e in ents)
        {
            if (e is Polyline pl)
            {
                for (int i = 0; i < pl.NumberOfVertices - (pl.Closed ? 0 : 1); i++)
                {
                    var seg = new List<Point2d>();
                    if (pl.GetSegmentType(i) == SegmentType.Arc)
                    {
                        for (int j = 0; j <= 18; j++) seg.Add(M(pl.GetPointAtParameter(i + j / 18.0)));
                    }
                    else { seg.Add(M(pl.GetPoint3dAt(i))); seg.Add(M(pl.GetPoint3dAt((i + 1) % pl.NumberOfVertices))); }
                    if (seg.First().GetDistanceTo(seg.Last()) > 1e-6) zincir.Add(seg);
                }
            }
            else if (e is Arc ar)
            {
                double s = ar.StartAngle, t = ar.EndAngle; if (t < s) t += 2 * Math.PI;
                int n = Math.Max(2, (int)Math.Ceiling((t - s) / (Math.PI / 36)));
                var seg = new List<Point2d>();
                for (int j = 0; j <= n; j++) { double a = s + (t - s) * j / n; seg.Add(M(new Point3d(ar.Center.X + ar.Radius * Math.Cos(a), ar.Center.Y + ar.Radius * Math.Sin(a), 0))); }
                zincir.Add(seg);
            }
            else if (e is Line l) { var seg = new List<Point2d> { M(l.StartPoint), M(l.EndPoint) }; if (seg[0].GetDistanceTo(seg[1]) > 1e-6) zincir.Add(seg); }
        }
        var donguler = new List<List<Point2d>>();
        const double tol = 0.25;
        var kalan = new List<List<Point2d>>(zincir);
        while (kalan.Count > 0)
        {
            var d = new List<Point2d>(kalan[0]); kalan.RemoveAt(0);
            bool kapandi = false;
            for (int guard = 0; guard < 100000; guard++)
            {
                if (d.Count > 2 && d.Last().GetDistanceTo(d[0]) < tol) { kapandi = true; d.RemoveAt(d.Count - 1); break; }
                int en = -1; bool ters = false; double best = tol;
                for (int i = 0; i < kalan.Count; i++)
                {
                    double a = kalan[i][0].GetDistanceTo(d.Last()), b = kalan[i].Last().GetDistanceTo(d.Last());
                    if (a < best) { best = a; en = i; ters = false; }
                    if (b < best) { best = b; en = i; ters = true; }
                }
                if (en < 0) break;
                var z = kalan[en]; kalan.RemoveAt(en);
                if (ters) z = Enumerable.Reverse(z).ToList();
                d.AddRange(z.Skip(1));
            }
            if (kapandi && d.Count >= 3) donguler.Add(d);
            else log.Add("acik zincir n=" + d.Count + " bas=" + d[0] + " son=" + d.Last());
        }
        // yön: en büyük dış döngü CCW, diğerleri CW (boşluk)
        double Alan(List<Point2d> p) { double s = 0; for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; s += a.X * b.Y - b.X * a.Y; } return s / 2; }
        donguler = donguler.OrderByDescending(p => Math.Abs(Alan(p))).ToList();
        for (int i = 0; i < donguler.Count; i++)
        {
            bool ccw = Alan(donguler[i]) > 0;
            if ((i == 0) != ccw) donguler[i].Reverse();
        }
        log.Add("dongu=" + donguler.Count + " " + string.Join(",", donguler.Select(p => p.Count + "/" + Math.Abs(Alan(p)).ToString("0"))));
        return donguler;
    }

    class Yuz { public Point2d[][] Ekran; public Vector3d N; public Point3d P0; public double X0, Y0, X1, Y1; }

    // Görünür çizgi parçaları (ekran koordinatı, mm)
    public static List<(Point2d, Point2d)> Uret(List<List<Point2d>> loops, double L, double thetaDeg, double phiDeg)
    {
        double th = thetaDeg * Math.PI / 180, ph = phiDeg * Math.PI / 180;
        double ct = Math.Cos(th), st = Math.Sin(th), cp = Math.Cos(ph), sp = Math.Sin(ph);
        Point3d V(double x, double y, double z)
        {
            double x1 = x * ct + z * st, z1 = -x * st + z * ct;
            return new Point3d(x1, y * cp - z1 * sp, y * sp + z1 * cp);
        }
        Vector3d VN(double x, double y, double z) { var a = V(x, y, z); var o = V(0, 0, 0); return a - o; }

        var yuzler = new List<Yuz>();
        void Ekle(Point3d[][] halkalar, Vector3d n)
        {
            if (n.Z <= 1e-9) return; // arkaya bakan / kenardan
            var y = new Yuz { N = n, P0 = halkalar[0][0], Ekran = halkalar.Select(h => h.Select(p => new Point2d(p.X, p.Y)).ToArray()).ToArray() };
            y.X0 = y.Ekran.SelectMany(q => q).Min(q => q.X); y.X1 = y.Ekran.SelectMany(q => q).Max(q => q.X);
            y.Y0 = y.Ekran.SelectMany(q => q).Min(q => q.Y); y.Y1 = y.Ekran.SelectMany(q => q).Max(q => q.Y);
            yuzler.Add(y);
        }
        // kapaklar
        Ekle(loops.Select(lp => lp.Select(p => V(p.X, p.Y, 0)).ToArray()).ToArray(), VN(0, 0, -1));
        Ekle(loops.Select(lp => lp.Select(p => V(p.X, p.Y, L)).ToArray()).ToArray(), VN(0, 0, 1));
        // yan yüzler + ön yüz durumu
        var onde = loops.Select(lp => new bool[lp.Count]).ToList();
        for (int k = 0; k < loops.Count; k++)
        {
            var lp = loops[k];
            for (int i = 0; i < lp.Count; i++)
            {
                var a = lp[i]; var b = lp[(i + 1) % lp.Count];
                var n = VN(b.Y - a.Y, -(b.X - a.X), 0);
                onde[k][i] = n.Z > 1e-9;
                Ekle(new[] { new[] { V(a.X, a.Y, 0), V(b.X, b.Y, 0), V(b.X, b.Y, L), V(a.X, a.Y, L) } }, n);
            }
        }

        bool Icinde(Point2d s, Point2d[][] h)
        {
            bool ic = false;
            foreach (var r in h)
                for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
                    if (((r[i].Y > s.Y) != (r[j].Y > s.Y)) && (s.X < (r[j].X - r[i].X) * (s.Y - r[i].Y) / (r[j].Y - r[i].Y) + r[i].X)) ic = !ic;
            return ic;
        }
        bool Gorunur(Point3d p)
        {
            foreach (var y in yuzler)
            {
                if (p.X < y.X0 || p.X > y.X1 || p.Y < y.Y0 || p.Y > y.Y1) continue;
                var s = new Point2d(p.X, p.Y);
                if (!Icinde(s, y.Ekran)) continue;
                double z = y.P0.Z - (y.N.X * (p.X - y.P0.X) + y.N.Y * (p.Y - y.P0.Y)) / y.N.Z;
                if (z > p.Z + 0.02) return false;
            }
            return true;
        }
        var sonuc = new List<(Point2d, Point2d)>();
        void Kenar(Point3d a, Point3d b)
        {
            double len = new Point2d(a.X, a.Y).GetDistanceTo(new Point2d(b.X, b.Y));
            int n = Math.Max(2, (int)Math.Ceiling(len / 0.2));
            int bas = -1;
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n; var p = a + (b - a) * t;
                bool g = Gorunur(p);
                if (g && bas < 0) bas = i;
                if ((!g || i == n) && bas >= 0)
                {
                    int son = g ? i : i - 1;
                    if (son > bas) { var p0 = a + (b - a) * ((double)bas / n); var p1 = a + (b - a) * ((double)son / n); sonuc.Add((new Point2d(p0.X, p0.Y), new Point2d(p1.X, p1.Y))); }
                    bas = -1;
                }
            }
        }
        for (int k = 0; k < loops.Count; k++)
        {
            var lp = loops[k];
            for (int i = 0; i < lp.Count; i++)
            {
                var a = lp[i]; var b = lp[(i + 1) % lp.Count];
                Kenar(V(a.X, a.Y, 0), V(b.X, b.Y, 0));
                Kenar(V(a.X, a.Y, L), V(b.X, b.Y, L));
                // boyuna kenar: keskin köşe veya siluet
                var p = lp[(i - 1 + lp.Count) % lp.Count];
                var d1 = (a - p).GetNormal(); var d2 = (b - a).GetNormal();
                double aci = Math.Acos(Math.Max(-1, Math.Min(1, d1.DotProduct(d2)))) * 180 / Math.PI;
                bool siluet = onde[k][i] != onde[k][(i - 1 + lp.Count) % lp.Count];
                if (aci > 20 || siluet) Kenar(V(a.X, a.Y, 0), V(a.X, a.Y, L));
            }
        }
        return sonuc;
    }
}
