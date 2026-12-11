using CelikCati;

namespace IstinatDuvari
{
    /// <summary>Desenli tarama (EARTH, GRAVEL): DWG'ye gerçek HATCH yazılır; önizleme ve PDF için desen çizgilere açılır.</summary>
    public sealed record OTarama(Katman K, (double X, double Y)[][] Halkalar, string Desen, double Olcek) : Oge(K);

    public static class Tarama
    {
        /// <summary>Desen çizgisi (dünya ölçeğinde, desen ölçeği 1): açı (derece), taban noktası, ötele vektörü, kesik boyları.</summary>
        public sealed record Hat(double Aci, double Bx, double By, double Ox, double Oy, double[] Kesik);

        /// <summary>Örnek paftadaki (IA_IST_SU.dwg) tanımlar: EARTH ölçek 1 açı 45°, GRAVEL ölçek 0,3 (değerler ölçek 1'e çevrildi).</summary>
        public static readonly Dictionary<string, Hat[]> Desenler = new()
        {
            ["EARTH"] = new[]
            {
                new Hat(45, 0, 0, 0, 8.98026, new[] { 6.35, -6.35 }),
                new Hat(45, -1.6838, 1.6838, 0, 8.98026, new[] { 6.35, -6.35 }),
                new Hat(45, -3.3676, 3.36759, 0, 8.98026, new[] { 6.35, -6.35 }),
                new Hat(135, -3.3676, 4.49013, -8.98026, 0, new[] { 6.35, -6.35 }),
                new Hat(135, -1.6838, 6.17392, -8.98026, 0, new[] { 6.35, -6.35 }),
                new Hat(135, 0, 7.85772, -8.98026, 0, new[] { 6.35, -6.35 }),
            },
            ["GRAVEL"] = Gravel(),
        };

        private static Hat[] Gravel()
        {
            // örnekte ölçek 0,3 ile yazılmış dünya değerleri; ölçek 1'e 1/0,3 ile çevrilir
            double[][] v =
            {
                new[]{228.01,-19539.33027,1756.41062,-60.96,-68.58,1.02516,-101.49145}, new[]{184.97,-19540.01607,1755.64862,91.44,7.62,1.75921,-174.16215},
                new[]{132.51,-19541.76867,1755.49622,76.2,-83.82,1.24044,-122.80417}, new[]{267.27,-19544.74047,1753.59122,7.62,152.4,1.60201,-158.59931},
                new[]{292.83,-19544.81667,1751.99102,-38.1,91.44,1.5709,-155.51942}, new[]{357.27,-19544.20707,1750.54322,-152.4,7.62,1.60201,-158.59931},
                new[]{37.69,-19542.60687,1750.46702,-99.06,-76.2,2.11858,-209.73935}, new[]{72.26,-19540.93047,1751.76242,53.34,167.64,2.00016,-198.01577},
                new[]{121.43,-19540.32087,1753.66742,-60.96,99.06,1.60744,-159.13664}, new[]{175.24,-19541.15907,1755.03902,83.82,-7.62,1.83514,-89.92181},
                new[]{222.4,-19542.98787,1755.19142,-91.44,-83.82,2.37323,-234.95032}, new[]{138.81,-19537.19667,1753.51502,-53.34,45.72,0.81001,-80.1917},
                new[]{171.47,-19537.80627,1754.04842,99.06,-15.24,1.54105,-152.56392}, new[]{225,-19539.33027,1754.27702,0,-7.62,1.07763,-9.69868},
                new[]{203.2,-19539.86367,1755.19142,38.1,15.24,0.58032,-57.45187}, new[]{291.8,-19540.39707,1754.96282,-7.62,22.86,0.8207,-40.21426},
                new[]{30.96,-19540.09227,1754.20082,22.86,15.24,1.33296,-43.09889}, new[]{161.57,-19538.94927,1754.88662,15.24,-7.62,0.96386,-23.13269},
                new[]{16.39,-19544.81667,1754.96282,76.2,22.86,1.35026,-133.67648}, new[]{70.35,-19543.52127,1755.34382,-30.48,-83.82,1.1328,-112.14665},
                new[]{293.2,-19538.94927,1756.41062,-15.24,38.1,1.16064,-56.87155}, new[]{343.61,-19538.49207,1755.34382,-76.2,22.86,1.35026,-133.67648},
                new[]{339.44,-19544.81667,1750.23842,-38.1,15.24,1.30211,-63.8032}, new[]{294.78,-19543.59747,1749.78122,-38.1,83.82,1.09102,-108.01078},
                new[]{66.8,-19538.87307,1748.79062,15.24,38.1,1.16064,-56.87155}, new[]{17.35,-19538.41587,1749.85742,-99.06,-30.48,1.27735,-126.45713},
                new[]{69.44,-19542.60687,1748.79062,-15.24,-38.1,0.65105,-64.45426}, new[]{101.31,-19539.33027,1748.79062,-7.62,30.48,0.38854,-38.46598},
                new[]{165.96,-19539.40647,1749.17162,22.86,-7.62,1.5709,-29.84716}, new[]{186.01,-19540.93047,1749.55262,76.2,7.62,1.4558,-144.12409},
                new[]{303.69,-19540.09227,1753.51502,-7.62,15.24,1.09897,-26.37533}, new[]{353.16,-19539.48267,1752.60062,129.54,-15.24,1.91867,-189.94803},
                new[]{60.95,-19537.57767,1752.37202,-30.48,-53.34,0.78452,-77.66818}, new[]{90,-19537.19667,1753.05782,-7.62,7.62,0.4572,-7.1628},
                new[]{120.26,-19541.08287,1749.78122,30.48,-53.34,1.0586,-104.80182}, new[]{48.01,-19541.61627,1750.69562,60.96,68.58,2.05033,-100.46629},
                new[]{0,-19540.24467,1752.21962,7.62,7.62,1.9812,-5.6388}, new[]{325.3,-19538.26347,1752.21962,76.2,-53.34,1.20483,-119.27795},
                new[]{254.05,-19537.27287,1751.53382,-7.62,-30.48,1.10949,-54.36495}, new[]{207.65,-19537.57767,1750.46702,-144.78,-76.2,1.80644,-178.83739},
                new[]{175.43,-19539.17787,1749.62882,-99.06,7.62,1.91109,-189.19754},
            };
            const double k = 1 / 0.3, x0 = -19540, y0 = 1752;
            return v.Select(a => new Hat(a[0], (a[1] - x0) * k, (a[2] - y0) * k, a[3] * k, a[4] * k, new[] { a[5] * k, a[6] * k })).ToArray();
        }

        /// <summary>Ölçeklenmiş desen çizgileri (DWG HATCH ve önizleme aynı tanımı kullanır).</summary>
        public static IEnumerable<Hat> Cizgiler(string desen, double olcek)
            => (Desenler.TryGetValue(desen, out var d) ? d : Array.Empty<Hat>())
                .Select(h => new Hat(h.Aci, h.Bx * olcek, h.By * olcek, h.Ox * olcek, h.Oy * olcek, h.Kesik.Select(x => x * olcek).ToArray()));

        public static void Ekle(Cizim c, Katman k, string desen, double olcek, params (double X, double Y)[][] halkalar)
        {
            var t = halkalar.Select(h => h.Select(p => (c.Ox + c.S * p.X, c.Oy + c.S * p.Y)).ToArray()).ToArray();
            c.Ogeler.Add(new OTarama(k, t, desen, olcek));
        }

        /// <summary>Taramaları çizgilere açılmış kopya (GDI önizleme ve PDF ortak çizicisi desen bilmez).</summary>
        public static Cizim Acik(Cizim c)
        {
            if (!c.Ogeler.Any(o => o is OTarama || o is OYazi { Metin: var m } && m.StartsWith("%%U"))) return c;
            var r = new Cizim { S = c.S };
            foreach (var o in c.Ogeler)
            {
                if (o is OYazi y && y.Metin.StartsWith("%%U")) { r.Ogeler.Add(y with { Metin = y.Metin[3..] }); continue; }
                if (o is not OTarama t) { r.Ogeler.Add(o); continue; }
                foreach (var (x1, y1, x2, y2) in Parcalar(t)) r.Ogeler.Add(new OCizgi(t.K, x1, y1, x2, y2));
            }
            return r;
        }

        /// <summary>Desen çizgilerini çok halkalı sınır içinde (tek-çift kuralı) kırpar.</summary>
        public static List<(double, double, double, double)> Parcalar(OTarama t, int enCok = 20000)
        {
            var sonuc = new List<(double, double, double, double)>();
            var kenar = new List<(double X1, double Y1, double X2, double Y2)>();
            foreach (var h in t.Halkalar) for (int i = 0; i < h.Length; i++) { var a = h[i]; var b = h[(i + 1) % h.Length]; kenar.Add((a.X, a.Y, b.X, b.Y)); }
            if (kenar.Count == 0) return sonuc;
            double bx0 = kenar.Min(e => Math.Min(e.X1, e.X2)), bx1 = kenar.Max(e => Math.Max(e.X1, e.X2)), by0 = kenar.Min(e => Math.Min(e.Y1, e.Y2)), by1 = kenar.Max(e => Math.Max(e.Y1, e.Y2));
            var kose = new[] { (bx0, by0), (bx1, by0), (bx1, by1), (bx0, by1) };
            foreach (var h in Cizgiler(t.Desen, t.Olcek))
            {
                double a = h.Aci * Math.PI / 180, dx = Math.Cos(a), dy = Math.Sin(a), nx = -dy, ny = dx;
                double ara = h.Ox * nx + h.Oy * ny, kay = h.Ox * dx + h.Oy * dy;
                if (Math.Abs(ara) < 1e-9) continue;
                double n0 = kose.Min(p => (p.Item1 - h.Bx) * nx + (p.Item2 - h.By) * ny), n1 = kose.Max(p => (p.Item1 - h.Bx) * nx + (p.Item2 - h.By) * ny);
                int k0 = (int)Math.Floor(Math.Min(n0 / ara, n1 / ara)) - 1, k1 = (int)Math.Ceiling(Math.Max(n0 / ara, n1 / ara)) + 1;
                double desenBoy = h.Kesik.Sum(Math.Abs);
                for (int k = k0; k <= k1; k++)
                {
                    double px = h.Bx + k * h.Ox, py = h.By + k * h.Oy;   // bu çizginin taban noktası (desen evresi burada başlar)
                    // çizgi ile sınır kesişimleri (parametre t: p + t·d)
                    var ts = new List<double>();
                    foreach (var e in kenar)
                    {
                        double ex = e.X2 - e.X1, ey = e.Y2 - e.Y1, den = dx * ey - dy * ex;
                        if (Math.Abs(den) < 1e-12) continue;
                        double wx = e.X1 - px, wy = e.Y1 - py, tt = (wx * ey - wy * ex) / den, s = (wx * dy - wy * dx) / den;
                        if (s >= 0 && s < 1) ts.Add(tt);
                    }
                    if (ts.Count < 2) continue;
                    ts.Sort();
                    for (int i = 0; i + 1 < ts.Count; i += 2)
                    {
                        double ta = ts[i], tb = ts[i + 1];
                        if (h.Kesik.Length == 0 || desenBoy < 1e-9) { sonuc.Add((px + dx * ta, py + dy * ta, px + dx * tb, py + dy * tb)); continue; }
                        double bas = Math.Floor(ta / desenBoy) * desenBoy;
                        for (double u = bas; u < tb; u += desenBoy)
                            foreach (var (u0, u1) in Kesikler(h.Kesik, u))
                            {
                                double s0 = Math.Max(u0, ta), s1 = Math.Min(u1, tb);
                                if (s1 - s0 > -1e-9 && u1 >= ta && u0 <= tb)
                                {
                                    if (s1 - s0 < 1e-6) s1 = s0 + desenBoy * 0.004;   // nokta
                                    sonuc.Add((px + dx * s0, py + dy * s0, px + dx * s1, py + dy * s1));
                                    if (sonuc.Count >= enCok) return sonuc;
                                }
                            }
                    }
                }
            }
            return sonuc;
        }

        private static IEnumerable<(double, double)> Kesikler(double[] kesik, double u)
        {
            foreach (var l in kesik)
            {
                if (l >= 0) yield return (u, u + l);
                u += Math.Abs(l);
            }
        }
    }
}
