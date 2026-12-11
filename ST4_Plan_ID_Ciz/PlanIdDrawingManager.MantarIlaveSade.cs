using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetTopologySuite.Geometries;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>12 m çubuğun fire vermeyen boyları (cm); 600'den uzun boy yuvarlanmaz.</summary>
        private static readonly double[] MantarBoyKademe = { 100, 120, 150, 200, 240, 300, 400, 600 };

        private static double MantarBoyYuvarla(double v, bool kademe)
        {
            if (kademe)
                foreach (double k in MantarBoyKademe)
                    if (k + 0.5 >= v) return k;
            return Math.Ceiling(v / 10.0 - 1e-6) * 10.0;
        }

        private static MantarIlaveKutu MantarKutuKopya(MantarIlaveKutu k, double x0, double y0, double x1, double y1) =>
            new MantarIlaveKutu
            {
                X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Yatay = k.Yatay, Ust = k.Ust, Ihtiyac = k.Ihtiyac,
                CapMm = k.CapMm, AralikCm = k.AralikCm, Yetmez = k.Yetmez, CapDisi = k.CapDisi, KalinlikCm = k.KalinlikCm, Kaynak = k.Kaynak, Serit = k.Serit, Parca = k.Parca
            };

        /// <summary>
        /// Üst ilave sadeleştirme: her mesnet (kolon / perde; bitişik kolon + perde tek mesnet) için merkezli tek zarf.
        /// Zarf boyu = mesnet boyutu + iki yana oran × komşu mesnede net açıklık (komşu yoksa konstrüktif boy), 1200'ün
        /// bölenlerine yukarı yuvarlanır. Zarfa giren (alanının yarısı içinde) aynı doğrultulu kutular tek kutu olur; ihtiyaç
        /// en büyüğüdür. Uzun perdede yalnız perdeye dik doğrultu toplanır. Zarf dışında kalan kutular zarfa göre kırpılır.
        /// </summary>
        private void MantarUstSadelestir(MantarIlaveAyar ayar, MantarIlaveSonuc sonuc)
        {
            var ci = CultureInfo.InvariantCulture;
            var gr = new List<(Envelope e, bool uzun)>();
            foreach (Geometry p in _sonKolonPerdeParca)
            {
                if (p == null || p.IsEmpty) continue;
                Envelope e = p.EnvelopeInternal;
                if (e.Area < 1.0 || p.Area < 0.5 * e.Area) continue; // eğik mesnet: kutuları olduğu gibi kalır
                gr.Add((new Envelope(e), false));
            }
            bool Uzun(Envelope e) => Math.Max(e.Width, e.Height) >= 3.0 * Math.Min(e.Width, e.Height) && Math.Max(e.Width, e.Height) > 300.0;
            for (bool degisti = true; degisti;)
            {
                degisti = false;
                for (int i = 0; i < gr.Count && !degisti; i++)
                    for (int j = i + 1; j < gr.Count; j++)
                    {
                        Envelope a = gr[i].e, b = gr[j].e;
                        if (a.Distance(b) > 150.0) continue;
                        bool ua = Uzun(a), ub = Uzun(b);
                        if (ua && ub) continue; // iki perde ayrı mesnet kalır
                        var u = new Envelope(a);
                        u.ExpandToInclude(b);
                        if (ua || ub)
                        {
                            // Perde + ucundaki kolon: yalnız bitişikse ve birleşim hâlâ çubuk biçimindeyse.
                            if (a.Distance(b) > 5.0 || Math.Min(u.Width, u.Height) > 130.0) continue;
                        }
                        else if (Math.Max(u.Width, u.Height) > 600.0) continue; // yakın kolon/kısa perde kümesi (çekirdek, şaft) tek mesnet
                        gr[i] = (u, false);
                        gr.RemoveAt(j);
                        degisti = true;
                        break;
                    }
            }
            for (int i = 0; i < gr.Count; i++) gr[i] = (gr[i].e, Uzun(gr[i].e));

            double oran = Math.Max(0.05, ayar.UstBoyOrani);
            double kons = Math.Max(30.0, ayar.KonstruktifBoyCm);
            // Mesnetten bir yöne ışın: 1/4, 1/2, 3/4 noktalarından komşu mesnede net mesafenin ortancası.
            double Uzanti(int self, int yon)
            {
                Envelope e = gr[self].e;
                bool xdir = yon < 2;
                var hits = new List<double>();
                foreach (double f in new[] { 0.25, 0.5, 0.75 })
                {
                    double t = xdir ? e.MinY + f * e.Height : e.MinX + f * e.Width;
                    double best = double.MaxValue;
                    for (int k = 0; k < gr.Count; k++)
                    {
                        if (k == self) continue;
                        Envelope o = gr[k].e;
                        double dd;
                        if (xdir)
                        {
                            if (t < o.MinY || t > o.MaxY) continue;
                            dd = yon == 0 ? o.MinX - e.MaxX : e.MinX - o.MaxX;
                        }
                        else
                        {
                            if (t < o.MinX || t > o.MaxX) continue;
                            dd = yon == 2 ? o.MinY - e.MaxY : e.MinY - o.MaxY;
                        }
                        if (dd >= 30.0 && dd < best) best = dd;
                    }
                    hits.Add(best);
                }
                hits.Sort();
                double ln = hits[1];
                return ln <= 1200.0 ? oran * ln : kons;
            }

            var tuketilen = new HashSet<MantarIlaveKutu>();
            var zarflar = new List<MantarIlaveKutu>();
            for (int g = 0; g < gr.Count; g++)
            {
                Envelope e = gr[g].e;
                double cx = (e.MinX + e.MaxX) / 2.0, cy = (e.MinY + e.MaxY) / 2.0;
                double extX = Math.Max(50.0, Math.Max(Uzanti(g, 0), Uzanti(g, 1)));
                double extY = Math.Max(50.0, Math.Max(Uzanti(g, 2), Uzanti(g, 3)));
                double hamX = e.Width + 2.0 * extX, hamY = e.Height + 2.0 * extY;
                double lx = MantarBoyYuvarla(hamX, ayar.BoyKademe && hamX <= 600.0);
                double ly = MantarBoyYuvarla(hamY, ayar.BoyKademe && hamY <= 600.0);
                var z = new Envelope(cx - lx / 2.0, cx + lx / 2.0, cy - ly / 2.0, cy + ly / 2.0);
                foreach (bool yt in new[] { true, false })
                {
                    // Uzun perdede perdeye paralel çubuklar toplanmaz.
                    if (gr[g].uzun && (e.Width > e.Height) == yt) continue;
                    var uyeler = new List<MantarIlaveKutu>();
                    double ihtiyac = 0, kal = double.MaxValue;
                    double yari = yt ? e.Height / 2.0 : e.Width / 2.0;
                    double yariMax = yt ? ly / 2.0 : lx / 2.0;
                    foreach (MantarIlaveKutu b in sonuc.Ust)
                    {
                        if (b.Yatay != yt) continue;
                        double w = Math.Min(b.X1, z.MaxX) - Math.Max(b.X0, z.MinX), h = Math.Min(b.Y1, z.MaxY) - Math.Max(b.Y0, z.MinY);
                        if (w <= 0 || h <= 0) continue;
                        double ov = w * h, alan = (b.X1 - b.X0) * (b.Y1 - b.Y0);
                        bool icinde = ov >= 0.5 * alan;
                        if (!icinde && ov < 0.25 * z.Area) continue;
                        ihtiyac = Math.Max(ihtiyac, b.Ihtiyac);
                        kal = Math.Min(kal, b.KalinlikCm);
                        if (!icinde) continue;
                        uyeler.Add(b);
                        double t0 = yt ? b.Y0 - cy : b.X0 - cx, t1 = yt ? b.Y1 - cy : b.X1 - cx;
                        yari = Math.Max(yari, Math.Min(yariMax, Math.Max(Math.Abs(t0), Math.Abs(t1))));
                    }
                    if (uyeler.Count == 0) continue;
                    yari = Math.Min(yariMax, Math.Ceiling(yari / 5.0 - 1e-6) * 5.0);
                    var kutu = new MantarIlaveKutu
                    {
                        X0 = yt ? z.MinX : cx - yari, X1 = yt ? z.MaxX : cx + yari,
                        Y0 = yt ? cy - yari : z.MinY, Y1 = yt ? cy + yari : z.MaxY,
                        Yatay = yt, Ust = true, Ihtiyac = ihtiyac, KalinlikCm = kal < 1e9 ? kal : 20.0,
                        Kaynak = "zarf " + uyeler.Count + " kutu"
                    };
                    kutu.Parca = uyeler.SelectMany(b => b.Parcalar()).ToList();
                    MantarKademeSec(ayar, kutu);
                    zarflar.Add(kutu);
                    foreach (MantarIlaveKutu b in uyeler) tuketilen.Add(b);
                }
            }
            int once = sonuc.Ust.Count;
            sonuc.Ust.RemoveAll(tuketilen.Contains);

            // Kırpma: en az aynı ihtiyaçlı zarfın bir eksende tümüyle örttüğü kısım kesilir.
            List<double[]> Kes(MantarIlaveKutu b, IEnumerable<MantarIlaveKutu> kesenler)
            {
                var parcalar = new List<double[]> { new[] { b.X0, b.Y0, b.X1, b.Y1 } };
                foreach (MantarIlaveKutu zk in kesenler)
                {
                    if (zk.Yatay != b.Yatay || zk.Ihtiyac + 1e-6 < b.Ihtiyac) continue;
                    var yeni = new List<double[]>();
                    foreach (double[] p in parcalar)
                    {
                        double w = Math.Min(p[2], zk.X1) - Math.Max(p[0], zk.X0), h = Math.Min(p[3], zk.Y1) - Math.Max(p[1], zk.Y0);
                        if (w <= 1.0 || h <= 1.0) { yeni.Add(p); continue; }
                        if (zk.X0 <= p[0] + 2.0 && zk.X1 >= p[2] - 2.0)
                        {
                            if (zk.Y0 - p[1] >= 40.0) yeni.Add(new[] { p[0], p[1], p[2], zk.Y0 });
                            if (p[3] - zk.Y1 >= 40.0) yeni.Add(new[] { p[0], zk.Y1, p[2], p[3] });
                        }
                        else if (zk.Y0 <= p[1] + 2.0 && zk.Y1 >= p[3] - 2.0)
                        {
                            if (zk.X0 - p[0] >= 40.0) yeni.Add(new[] { p[0], p[1], zk.X0, p[3] });
                            if (p[2] - zk.X1 >= 40.0) yeni.Add(new[] { zk.X1, p[1], p[2], p[3] });
                        }
                        else yeni.Add(p);
                    }
                    parcalar = yeni;
                    if (parcalar.Count == 0) break;
                }
                return parcalar;
            }

            // Zarflar birbirini örtmesin: büyük ihtiyaçlı (eşitse büyük alanlı) zarf önce yerleşir, sonrakiler ona göre kırpılır.
            var yerlesen = new List<MantarIlaveKutu>();
            foreach (MantarIlaveKutu zk in zarflar.OrderByDescending(q => q.Ihtiyac).ThenByDescending(q => (q.X1 - q.X0) * (q.Y1 - q.Y0)))
                foreach (double[] p in Kes(zk, yerlesen.ToList()))
                    yerlesen.Add(MantarKutuKopya(zk, p[0], p[1], p[2], p[3]));
            zarflar = yerlesen;

            // Zarf dışında kalan kutular: en az aynı ihtiyaçlı zarfın bir eksende tümüyle örttüğü kısım kesilir.
            var kalan = new List<MantarIlaveKutu>();
            foreach (MantarIlaveKutu b in sonuc.Ust)
            {
                List<double[]> parcalar = Kes(b, zarflar);
                foreach (double[] p in parcalar) kalan.Add(MantarKutuKopya(b, p[0], p[1], p[2], p[3]));
            }
            sonuc.Ust.Clear();
            sonuc.Ust.AddRange(zarflar);
            sonuc.Ust.AddRange(kalan);
            sonuc.Gunluk.Add(string.Format(ci, "Sadelestirme: {0} mesnet, ust {1} kutu -> {2} ({3} zarf + {4} zarf disi)",
                gr.Count, once, sonuc.Ust.Count, zarflar.Count, kalan.Count));
        }

        /// <summary>
        /// Kutuları plak sınırının paspayı içine (boşluklar dahil) tam oturan dikdörtgenlere böler: kesişim dikdörtgen değilse
        /// çubuk doğrultusuna dik dilimlenir; her dilimde çubuk boyu sınırdan sınıra olur. Sınır dışına taşan kutu kalmaz.
        /// </summary>
        private void MantarSinirIciKirp(MantarIlaveSonuc sonuc, GeometryFactory factory, Geometry sinir, double paspayi)
        {
            if (sinir == null || sinir.IsEmpty) return;
            // Eleman birleşimindeki ince yarıklar (≤10 cm) kutuyu bölmesin: köşeleri koruyan kapama, sonra paspayı kadar içeri.
            var bp = new NetTopologySuite.Operation.Buffer.BufferParameters { JoinStyle = NetTopologySuite.Operation.Buffer.JoinStyle.Mitre, MitreLimit = 5.0 };
            Geometry ic;
            try { ic = NetTopologySuite.Operation.Buffer.BufferOp.Buffer(NetTopologySuite.Operation.Buffer.BufferOp.Buffer(sinir, 5.0, bp), -5.0 - paspayi, bp); }
            catch { ic = sinir.Buffer(-paspayi); }
            if (ic == null || ic.IsEmpty) return;
            int bolunen = 0;
            foreach (List<MantarIlaveKutu> liste in new[] { sonuc.Alt, sonuc.Ust })
            {
                var yeni = new List<MantarIlaveKutu>();
                foreach (MantarIlaveKutu k in liste)
                {
                    Geometry g;
                    try { g = factory.ToGeometry(new Envelope(k.X0, k.X1, k.Y0, k.Y1)).Intersection(ic); }
                    catch { yeni.Add(k); continue; }
                    if (g == null || g.IsEmpty) continue;
                    Envelope ge = g.EnvelopeInternal;
                    if (g.Area >= 0.985 * ge.Area)
                    {
                        if (ge.Width >= 20.0 && ge.Height >= 20.0) yeni.Add(MantarKutuKopya(k, ge.MinX, ge.MinY, ge.MaxX, ge.MaxY));
                        continue;
                    }
                    // Dilim sınırları: çubuğa dik eksendeki köşe koordinatları.
                    var kes = new SortedSet<double>();
                    foreach (Coordinate c in g.Coordinates) kes.Add(Math.Round(k.Yatay ? c.Y : c.X, 1));
                    List<double> s = kes.ToList();
                    if (s.Count > 40)
                    {
                        if (ge.Width >= 20.0 && ge.Height >= 20.0) yeni.Add(MantarKutuKopya(k, ge.MinX, ge.MinY, ge.MaxX, ge.MaxY));
                        continue;
                    }
                    var dik = new List<double[]>(); // çubuk ekseni a0..a1, dik eksen t0..t1
                    for (int i = 0; i + 1 < s.Count; i++)
                    {
                        double t0 = s[i], t1 = s[i + 1];
                        if (t1 - t0 < 1.0) continue;
                        double tm = (t0 + t1) / 2.0;
                        Geometry cizgi = k.Yatay
                            ? factory.CreateLineString(new[] { new Coordinate(ge.MinX - 1, tm), new Coordinate(ge.MaxX + 1, tm) })
                            : factory.CreateLineString(new[] { new Coordinate(tm, ge.MinY - 1), new Coordinate(tm, ge.MaxY + 1) });
                        Geometry ks;
                        try { ks = cizgi.Intersection(g); } catch { continue; }
                        for (int n = 0; n < ks.NumGeometries; n++)
                        {
                            if (!(ks.GetGeometryN(n) is LineString ls) || ls.IsEmpty) continue;
                            Envelope le = ls.EnvelopeInternal;
                            double a0 = k.Yatay ? le.MinX : le.MinY, a1 = k.Yatay ? le.MaxX : le.MaxY;
                            double[] onceki = dik.FirstOrDefault(d => Math.Abs(d[3] - t0) < 0.2 && Math.Abs(d[0] - a0) < 1.0 && Math.Abs(d[1] - a1) < 1.0);
                            if (onceki != null) onceki[3] = t1; else dik.Add(new[] { a0, a1, t0, t1 });
                        }
                    }
                    // Komşu dilimler: çubuk aralıkları yakınsa (≤30 cm) ya da ince dilim (<40 cm) komşusunu kapsıyorsa ortak aralıkla birleşir.
                    for (bool birlesti = true; birlesti;)
                    {
                        birlesti = false;
                        for (int i = 0; i < dik.Count && !birlesti; i++)
                            for (int j = 0; j < dik.Count; j++)
                            {
                                if (i == j) continue;
                                double[] A = dik[i], B = dik[j];
                                if (Math.Abs(A[3] - B[2]) > 0.2) continue;
                                double i0 = Math.Max(A[0], B[0]), i1 = Math.Min(A[1], B[1]);
                                if (i1 - i0 < 50.0) continue;
                                bool yakin = Math.Abs(A[0] - B[0]) <= 30.0 && Math.Abs(A[1] - B[1]) <= 30.0;
                                bool inceA = A[3] - A[2] < 40.0 && A[0] <= B[0] + 2.0 && A[1] >= B[1] - 2.0;
                                bool inceB = B[3] - B[2] < 40.0 && B[0] <= A[0] + 2.0 && B[1] >= A[1] - 2.0;
                                if (!yakin && !inceA && !inceB) continue;
                                dik[i] = new[] { i0, i1, A[2], B[3] };
                                dik.RemoveAt(j);
                                birlesti = true;
                                break;
                            }
                    }
                    int eklenen = 0;
                    foreach (double[] d in dik)
                    {
                        if (d[1] - d[0] < 50.0 || d[3] - d[2] < 30.0) continue;
                        yeni.Add(k.Yatay ? MantarKutuKopya(k, d[0], d[2], d[1], d[3]) : MantarKutuKopya(k, d[2], d[0], d[3], d[1]));
                        eklenen++;
                    }
                    if (eklenen != 1) bolunen++;
                }
                liste.Clear();
                liste.AddRange(yeni);
            }
            sonuc.Gunluk.Add("Sinir kirpma: " + bolunen + " kutu sinira gore bolundu/atildi");
        }
    }
}
