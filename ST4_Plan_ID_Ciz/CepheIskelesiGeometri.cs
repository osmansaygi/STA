// CEPHEISKELESI yerleşim geometrisi: kat sınırından iskele iç hattı (cepheden min–maks cm, kademeler sadeleştirilmiş,
// dilatasyonlu bloklar birleşik), dikme çiftleri, açıklıklar, köşe hücreleri ve ankraj noktaları. AutoCAD türü kullanmaz.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Buffer;
using NetTopologySuite.Operation.Distance;

namespace ST4PlanIdCiz
{
    internal sealed class CiPlanAyar
    {
        public double MinCm = 10, HedefCm = 30, MaksCm = 50, GenCm = 70, AciklikCm = 250;
        /// <summary>İç avlu / ışıklık boşluklarına da iskele kurulsun (boşluk yeterince genişse).</summary>
        public bool IcAvlu = true;
        /// <summary>İç avluda iskele için en küçük net boşluk genişliği (iskele bandı düşüldükten sonra, cm).</summary>
        public double AvluNetMinCm = 100;
    }

    /// <summary>Bir iskele cephesi (iç hattın bir kenarı): istasyonlar iç hat üzerinde, dış hat normal yönünde GenCm ötede.</summary>
    internal sealed class CiCephe
    {
        public Coordinate A, B;          // iç hat kenarının köşeleri
        public double Dx, Dy, Nx, Ny;    // birim doğrultu ve iskele tarafına bakan birim normal
        public List<double> Ist = new List<double>(); // A'dan uzaklıklar (cm)
        public bool Avlu;
        public int Halka;
        public double Boy => Math.Sqrt((B.X - A.X) * (B.X - A.X) + (B.Y - A.Y) * (B.Y - A.Y));
        public Coordinate Ic(double t) => new Coordinate(A.X + Dx * t, A.Y + Dy * t);
        public Coordinate Dis(double t, double gen) => new Coordinate(A.X + Dx * t + Nx * gen, A.Y + Dy * t + Ny * gen);
    }

    internal sealed class CiYatay { public Coordinate A, B; public int Tur; public int BoyCm; } // Tur: 0 iç boyuna, 1 dış boyuna, 2 enine

    internal sealed class CiPlan
    {
        public Geometry Bina, IcHat;                 // bina birleşimi; iskele iç hattının çevrelediği alan (avlular delik)
        public List<Coordinate> Dikmeler = new List<Coordinate>();
        public List<CiYatay> Yataylar = new List<CiYatay>();
        public List<(Coordinate Dikme, Coordinate Bina)> Ankrajlar = new List<(Coordinate, Coordinate)>();
        /// <summary>Ankrajlar ile aynı sırada: birer dikme atlamalı düzende bu ankraj atlanır (cephe uçları hiç atlanmaz).</summary>
        public List<bool> AnkrajAtlanir = new List<bool>();
        /// <summary>Kurulacak ankrajlar: atlamalı düzende her cephede birer dikme atlanır.</summary>
        public List<(Coordinate Dikme, Coordinate Bina)> AktifAnkrajlar(bool atlamali) =>
            Ankrajlar.Where((a, i) => !atlamali || i >= AnkrajAtlanir.Count || !AnkrajAtlanir[i]).ToList();
        public List<CiCephe> Cepheler = new List<CiCephe>();
        public List<string> Uyarilar = new List<string>();
        public CiPlanAyar Ayar;
        public double CepheMinCm = double.NaN, CepheMaksCm = double.NaN; // gerçekleşen ankraj boyu aralığı
        public double CevreM;

        /// <summary>Yatay eleman boy sınıfları (cm): Y1 = enine (genişlik), Y2 = tam açıklık, diğerleri büyükten küçüğe.</summary>
        public List<int> BoySiniflari()
        {
            int gen = (int)Math.Round(Ayar.GenCm), ac = (int)Math.Round(Ayar.AciklikCm);
            var l = new List<int> { gen, ac };
            l.AddRange(Yataylar.Select(y => y.BoyCm).Where(b => b != gen && b != ac && b > 13).Distinct().OrderByDescending(b => b));
            return l;
        }

        public string BoyKodu(int boyCm, List<int> siniflar)
        {
            int i = siniflar.IndexOf(boyCm);
            return i < 0 ? "" : "Y" + (i + 1).ToString(CultureInfo.InvariantCulture);
        }
    }

    internal static class CepheIskelesiGeometri
    {
        private static readonly BufferParameters Gonye = new BufferParameters { JoinStyle = JoinStyle.Mitre, MitreLimit = 5.0, EndCapStyle = EndCapStyle.Flat };
        private static Geometry Tampon(Geometry g, double d) => BufferOp.Buffer(g, d, Gonye);

        public static CiPlan Kur(Geometry bina, CiPlanAyar a)
        {
            var p = new CiPlan { Ayar = a };
            if (bina == null || bina.IsEmpty) { p.Uyarilar.Add("Kat sınırı bulunamadı."); return p; }
            GeometryFactory gf = bina.Factory;
            if (!bina.IsValid) bina = bina.Buffer(0);
            // Küçük dilatasyon / birleşim aralıkları: 2,5 cm şişir–büz ile kapat (ST4 yuvarlama aralıkları dahil).
            p.Bina = bina;

            // 1) Cepheden en az MinCm uzakta gönyeli zarf + dar çentikleri kapat (dilatasyon boşlukları dahil).
            double hedef = Math.Min(a.MaksCm, Math.Max(a.MinCm, a.HedefCm));
            double r = Math.Max(5.0, (a.MaksCm - hedef) / 2.0 + 5.0);
            Geometry z = Tampon(Tampon(Tampon(bina, hedef), r), -r);
            Geometry altSinir = Tampon(bina, a.MinCm), ustSinir = Tampon(bina, a.MaksCm + 0.5);
            if (z == null || z.IsEmpty) { p.Uyarilar.Add("Kat sınırı zarfı kurulamadı."); return p; }

            // 2) Parçalar: her parça dış halka + (yeterince geniş) avlular.
            var parcalar = new List<Polygon>();
            for (int i = 0; i < z.NumGeometries; i++)
            {
                if (!(z.GetGeometryN(i) is Polygon pg) || pg.IsEmpty) continue;
                if (pg.Area < 4.0e4) continue; // 4 m²'den küçük kopuk parça (tek kolon vb.) iskelelenmez
                var delikler = new List<LinearRing>();
                foreach (LineString hr in pg.InteriorRings)
                {
                    Polygon h = gf.CreatePolygon(gf.CreateLinearRing(hr.Coordinates));
                    Geometry net = a.IcAvlu ? h.Buffer(-(a.GenCm + a.AvluNetMinCm / 2.0)) : null;
                    if (net != null && !net.IsEmpty && net.Area > 1.0) delikler.Add((LinearRing)h.ExteriorRing);
                }
                parcalar.Add(gf.CreatePolygon((LinearRing)gf.CreateLinearRing(pg.ExteriorRing.Coordinates), delikler.ToArray()));
            }
            if (parcalar.Count == 0) { p.Uyarilar.Add("İskele kurulacak kat sınırı bulunamadı."); return p; }
            if (parcalar.Count > 1) p.Uyarilar.Add(parcalar.Count.ToString(CultureInfo.InvariantCulture) + " ayrı blok bulundu; her birine ayrı iskele çevresi kuruldu.");

            // 3) Kademeleri sadeleştir (yalnız dışa doğru, MaksCm sınırı içinde).
            var son = new List<Polygon>();
            foreach (Polygon pg in parcalar)
            {
                Polygon s = pg;
                try { s = Sadelestir(pg, altSinir, ustSinir.Union(pg), a.MaksCm - a.MinCm, Math.Max(a.GenCm, 120.0), gf); } catch { s = pg; }
                son.Add(s);
            }
            p.IcHat = son.Count == 1 ? (Geometry)son[0] : gf.CreateMultiPolygon(son.ToArray());

            // 4) Yerleşim
            int halkaNo = 0;
            var dikmeKume = new List<Coordinate>();
            foreach (Polygon pg in son)
            {
                HalkaYerlestir(p, Yonlu(pg.ExteriorRing.Coordinates, true), false, halkaNo++, dikmeKume);
                foreach (LineString hr in pg.InteriorRings)
                    HalkaYerlestir(p, Yonlu(hr.Coordinates, false), true, halkaNo++, dikmeKume);
            }
            p.Dikmeler = dikmeKume;
            p.CevreM = p.Cepheler.Sum(c => c.Boy) / 100.0;

            // 5) Ankrajlar: iç dikmeden cepheye dik; bina yüzüne en çok 1,5 m.
            double mn = double.MaxValue, mx = 0;
            foreach (CiCephe c in p.Cepheler)
                for (int ti = 0; ti < c.Ist.Count; ti++)
                {
                    Coordinate ic = c.Ic(c.Ist[ti]);
                    Coordinate uc = new Coordinate(ic.X - c.Nx * 150.0, ic.Y - c.Ny * 150.0);
                    Geometry kes;
                    try { kes = gf.CreateLineString(new[] { ic, uc }).Intersection(bina); } catch { continue; }
                    if (kes == null || kes.IsEmpty) continue;
                    Coordinate yakin = DistanceOp.NearestPoints(kes, gf.CreatePoint(ic))[0];
                    double d = yakin.Distance(ic);
                    if (d < 8.0) continue;
                    // köşe hücresinin içinden geçip uzaktaki kat sınırına giden ankraj alınmaz (cepheden en çok MaksCm)
                    if (d > a.MaksCm + 15.0) continue;
                    // aynı dikmede iki cephe varsa kısa olan ankraj kalır
                    int var = p.Ankrajlar.FindIndex(q => q.Dikme.Distance(ic) < 1.0);
                    if (var >= 0)
                    {
                        if (p.Ankrajlar[var].Dikme.Distance(p.Ankrajlar[var].Bina) <= d) continue;
                        p.Ankrajlar[var] = (ic, yakin);
                        continue;
                    }
                    p.Ankrajlar.Add((ic, yakin));
                    p.AnkrajAtlanir.Add(ti % 2 == 1 && ti != c.Ist.Count - 1);
                }
            foreach (var an in p.Ankrajlar) { double d = an.Dikme.Distance(an.Bina); mn = Math.Min(mn, d); mx = Math.Max(mx, d); }
            if (p.Ankrajlar.Count > 0) { p.CepheMinCm = mn; p.CepheMaksCm = mx; }
            return p;
        }

        /// <summary>Halkayı istenen yönde verir (kapanış noktası olmadan). saatTersi: bina solda kalır (dış halka).</summary>
        private static List<Coordinate> Yonlu(Coordinate[] cs, bool saatTersi)
        {
            var l = cs.Take(cs.Length - 1).Select(c => new Coordinate(c.X, c.Y)).ToList();
            double alan = 0;
            for (int i = 0; i < l.Count; i++) { Coordinate u = l[i], v = l[(i + 1) % l.Count]; alan += u.X * v.Y - v.X * u.Y; }
            if ((alan > 0) != saatTersi) l.Reverse();
            return Temizle(l);
        }

        private static List<Coordinate> Temizle(List<Coordinate> l)
        {
            bool degisti = true;
            while (degisti && l.Count > 3)
            {
                degisti = false;
                for (int i = 0; i < l.Count; i++)
                {
                    Coordinate a = l[(i + l.Count - 1) % l.Count], b = l[i], c = l[(i + 1) % l.Count];
                    double ab = a.Distance(b), bc = b.Distance(c);
                    if (ab < 0.5) { l.RemoveAt(i); degisti = true; break; }
                    double capraz = (b.X - a.X) * (c.Y - b.Y) - (b.Y - a.Y) * (c.X - b.X);
                    double nokta = (b.X - a.X) * (c.X - b.X) + (b.Y - a.Y) * (c.Y - b.Y);
                    // doğrusal: b'nin a–c doğrusuna uzaklığı < 0,5 cm ve yön aynı
                    double ac = a.Distance(c);
                    if (ac > 1e-9 && nokta > 0 && Math.Abs(capraz) / ac < 0.5) { l.RemoveAt(i); degisti = true; break; }
                }
            }
            return l;
        }

        private static Polygon Cokgen(GeometryFactory gf, List<Coordinate> dis, List<List<Coordinate>> delikler)
        {
            LinearRing H(List<Coordinate> l) { var cs = l.Concat(new[] { l[0] }).ToArray(); return gf.CreateLinearRing(cs); }
            return gf.CreatePolygon(H(dis), delikler.Select(H).ToArray());
        }

        private static bool Kesisim(Coordinate p, double dx, double dy, Coordinate q, double ex, double ey, out Coordinate s)
        {
            s = null;
            double det = dx * ey - dy * ex;
            if (Math.Abs(det) < 1e-9) return false;
            double t = ((q.X - p.X) * ey - (q.Y - p.Y) * ex) / det;
            s = new Coordinate(p.X + dx * t, p.Y + dy * t);
            return true;
        }

        /// <summary>
        /// Kısa kademeleri (iki paralel kenar arasında ≤ tol cm'lik basamak) dışa doğru kaydırarak giderir.
        /// Sonuç ilk çokgeni içerir (cepheden en az MinCm) ve ilk çokgenin tol kadar şişirilmişinin içinde kalır (en çok MaksCm).
        /// </summary>
        private static readonly (double, double)[] Kaydirmalar = KaydirmaListesi();
        private static (double, double)[] KaydirmaListesi()
        {
            double[] k = { 0, 10, -10, 20, -20 };
            return (from x in k from y in k orderby Math.Abs(x) + Math.Abs(y) select (x, y)).ToArray();
        }

        private static Polygon Sadelestir(Polygon pg, Geometry alt, Geometry ust, double tol, double kisa, GeometryFactory gf)
        {
            if (tol < 1.0) return pg;
            var dis = Temizle(pg.ExteriorRing.Coordinates.Take(pg.ExteriorRing.NumPoints - 1).Select(c => new Coordinate(c.X, c.Y)).ToList());
            var delik = pg.InteriorRings.Select(h => Temizle(h.Coordinates.Take(h.NumPoints - 1).Select(c => new Coordinate(c.X, c.Y)).ToList())).ToList();
            Polygon simdi = Cokgen(gf, dis, delik);

            for (int tur = 0; tur < 600; tur++)
            {
                bool degisti = false;
                for (int h = -1; h < delik.Count && !degisti; h++)
                {
                    List<Coordinate> l = h < 0 ? dis : delik[h];
                    int n = l.Count;
                    if (n < 5) continue;
                    for (int i = 0; i < n && !degisti; i++)
                    {
                        Coordinate a = l[i], b = l[(i + 1) % n], c = l[(i + 2) % n], d = l[(i + 3) % n];
                        double s = b.Distance(c);
                        if (s > Math.Max(tol, kisa) + 0.5) continue;
                        double l1 = a.Distance(b), l2 = c.Distance(d);
                        if (l1 < 1e-6 || l2 < 1e-6) continue;
                        double d1x = (b.X - a.X) / l1, d1y = (b.Y - a.Y) / l1, d2x = (d.X - c.X) / l2, d2y = (d.Y - c.Y) / l2;

                        bool paralel = d1x * d2x + d1y * d2y >= 0.985; // aynı yöne paralel (±10°)
                        if (!paralel || s > tol + 0.5)
                        {
                            // Kısa kenar dizisi (pah, köşe kolonu çıkıntısı vb.): iki komşu kenar (gerekirse ±10/±20 cm paralel
                            // kaydırılarak) uzatılıp kesiştirilir, aradaki kısa kenarlar atılır. Cepheden en az MinCm korunur;
                            // en çok MaksCm koşulu yalnız yeni köşenin yakınında aranmaz (sivri köşede gönye uzar).
                            bool oldu = false;
                            Coordinate onceK = l[(i + n - 1) % n];
                            for (int m = 1; m <= Math.Min(8, n - 5) && !oldu; m++)
                            {
                                bool kisaDizi = true;
                                for (int q = 1; q <= m && kisaDizi; q++)
                                    if (l[(i + q) % n].Distance(l[(i + q + 1) % n]) > kisa + 0.5) kisaDizi = false;
                                if (!kisaDizi) break;
                                Coordinate cc = l[(i + m + 1) % n], dd2 = l[(i + m + 2) % n], sonraK = l[(i + m + 3) % n];
                                double l3 = cc.Distance(dd2);
                                if (l3 < 1e-6) continue;
                                double ex = (dd2.X - cc.X) / l3, ey = (dd2.Y - cc.Y) / l3;
                                if (d1x * ex + d1y * ey >= 0.985) continue;
                                if (l1 <= kisa + 0.5 || l3 <= kisa + 0.5) continue; // yalnız uzun komşu kenarlar uzatılır
                                bool sivriKose = d1x * ex + d1y * ey < -0.17; // dönüş > 100°
                                foreach ((double k1, double k2) in Kaydirmalar)
                                {
                                    var p1 = new Coordinate(a.X + d1y * k1, a.Y - d1x * k1);
                                    var p2 = new Coordinate(dd2.X + ey * k2, dd2.Y - ex * k2);
                                    Coordinate a1 = a, d1 = dd2;
                                    if (k1 != 0 && (!Kesisim(onceK, a.X - onceK.X, a.Y - onceK.Y, p1, d1x, d1y, out a1) || a1.Distance(a) > Math.Abs(k1) * 4 + 1)) continue;
                                    if (k2 != 0 && (!Kesisim(sonraK, dd2.X - sonraK.X, dd2.Y - sonraK.Y, p2, ex, ey, out d1) || d1.Distance(dd2) > Math.Abs(k2) * 4 + 1)) continue;
                                    if (!Kesisim(p1, d1x, d1y, p2, ex, ey, out Coordinate kx)) continue;
                                    if ((kx.X - a1.X) * d1x + (kx.Y - a1.Y) * d1y < 0.5 || (d1.X - kx.X) * ex + (d1.Y - kx.Y) * ey < 0.5) continue;
                                    if (kx.Distance(b) > 250 || kx.Distance(cc) > 250) continue;
                                    var sil = new HashSet<int>();
                                    for (int q = 1; q <= m + 1; q++) sil.Add((i + q) % n);
                                    var y = new List<Coordinate>();
                                    for (int q = 0; q < n; q++)
                                    {
                                        if (q == i) y.Add(a1);
                                        else if (q == (i + 1) % n) y.Add(kx);
                                        else if (q == (i + m + 2) % n) y.Add(d1);
                                        else if (!sil.Contains(q)) y.Add(l[q]);
                                    }
                                    y = Temizle(y);
                                    if (y.Count < 3) continue;
                                    Polygon aday = null;
                                    try { aday = h < 0 ? Cokgen(gf, y, delik) : Cokgen(gf, dis, delik.Select((qq, k) => k == h ? y : qq).ToList()); } catch { }
                                    bool uygun = false;
                                    try
                                    {
                                        uygun = aday != null && aday.IsValid && aday.Covers(alt)
                                            && (sivriKose ? aday.Difference(ust).Coordinates.All(q => q.Distance(kx) <= Math.Max(300.0, kx.Distance(b) + kx.Distance(cc))) : ust.Covers(aday));
                                    }
                                    catch { }
                                    if (!uygun) continue;
                                    if (h < 0) dis = y; else delik[h] = y;
                                    simdi = aday;
                                    degisti = true; oldu = true;
                                    if (sivriKose) { try { ust = ust.Union(aday); } catch { } }
                                    break;
                                }
                            }
                            continue;
                        }
                        Coordinate once = l[(i + n - 1) % n], sonra = l[(i + 4) % n];
                        var adaylar = new List<List<Coordinate>>();
                        // A: birinci kenarı ikincinin doğrusuna taşı (a → a', b silinir)
                        if (Kesisim(a, a.X - once.X, a.Y - once.Y, c, d2x, d2y, out Coordinate a2) && a2.Distance(a) < tol * 3)
                        {
                            var y = new List<Coordinate>(l); y[i] = a2; y.RemoveAt((i + 1) % n); adaylar.Add(y);
                        }
                        // B: ikinci kenarı birincinin doğrusuna taşı (d → d', c silinir)
                        if (Kesisim(d, sonra.X - d.X, sonra.Y - d.Y, b, d1x, d1y, out Coordinate dd) && dd.Distance(d) < tol * 3)
                        {
                            var y = new List<Coordinate>(l); y[(i + 3) % n] = dd; y.RemoveAt((i + 2) % n); adaylar.Add(y);
                        }
                        foreach (List<Coordinate> y0 in adaylar)
                        {
                            List<Coordinate> y = Temizle(y0);
                            if (y.Count < 3) continue;
                            Polygon aday;
                            try { aday = h < 0 ? Cokgen(gf, y, delik) : Cokgen(gf, dis, delik.Select((q, k) => k == h ? y : q).ToList()); }
                            catch { continue; }
                            if (!aday.IsValid) continue;
                            bool uygun;
                            try { uygun = aday.Covers(alt) && ust.Covers(aday); } catch { uygun = false; }
                            if (!uygun) continue;
                            if (h < 0) dis = y; else delik[h] = y;
                            simdi = aday;
                            degisti = true;
                            break;
                        }
                    }
                }
                if (!degisti) break;
            }
            return simdi;
        }

        private static void DikmeEkle(List<Coordinate> kume, Coordinate c)
        {
            foreach (Coordinate k in kume) if (Math.Abs(k.X - c.X) < 1.0 && Math.Abs(k.Y - c.Y) < 1.0) return;
            kume.Add(c);
        }

        /// <summary>Açıklık bölme: tam açıklıklar + artık; artık 70 cm'den kısaysa son iki açıklık eşitlenir.</summary>
        internal static List<double> Bol(double boy, double aciklik)
        {
            var l = new List<double>();
            if (boy < 10.0) return l;
            int n = (int)Math.Ceiling(boy / aciklik - 1e-6);
            if (n <= 1) { l.Add(boy); return l; }
            double artik = boy - (n - 1) * aciklik;
            if (artik < 70.0)
            {
                for (int i = 0; i < n - 2; i++) l.Add(aciklik);
                double yarim = (aciklik + artik) / 2.0;
                l.Add(yarim); l.Add(yarim);
            }
            else
            {
                for (int i = 0; i < n - 1; i++) l.Add(aciklik);
                l.Add(artik);
            }
            return l;
        }

        private static void HalkaYerlestir(CiPlan p, List<Coordinate> v, bool avlu, int halkaNo, List<Coordinate> dikmeler)
        {
            int n = v.Count;
            if (n < 3) return;
            double gen = p.Ayar.GenCm;
            const double DuzEsik = 30.0 * Math.PI / 180.0;
            var dx = new double[n]; var dy = new double[n]; var nx = new double[n]; var ny = new double[n]; var boy = new double[n];
            for (int i = 0; i < n; i++)
            {
                Coordinate a = v[i], b = v[(i + 1) % n];
                boy[i] = a.Distance(b);
                dx[i] = (b.X - a.X) / boy[i]; dy[i] = (b.Y - a.Y) / boy[i];
                nx[i] = dy[i]; ny[i] = -dx[i]; // sağ taraf: bina solda, iskele sağda
            }
            // Köşe i: (i-1). kenar ile i. kenar arasında. tur: 0 düz, 1 dış köşe (sola dönüş), -1 iç köşe (sağa dönüş)
            var tur = new int[n]; var geri = new double[n]; var gonye = new Coordinate[n]; var sivri = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int o = (i + n - 1) % n;
                double capraz = dx[o] * dy[i] - dy[o] * dx[i], nokta = dx[o] * dx[i] + dy[o] * dy[i];
                double aci = Math.Atan2(capraz, nokta);
                double payda = 1.0 + nx[o] * nx[i] + ny[o] * ny[i];
                gonye[i] = payda > 1e-6
                    ? new Coordinate(v[i].X + gen * (nx[o] + nx[i]) / payda, v[i].Y + gen * (ny[o] + ny[i]) / payda)
                    : new Coordinate(v[i].X + gen * nx[i], v[i].Y + gen * ny[i]);
                if (Math.Abs(aci) < DuzEsik) tur[i] = 0;
                else if (aci > 0) { tur[i] = 1; sivri[i] = aci > 100.0 * Math.PI / 180.0; }
                else { tur[i] = -1; geri[i] = gen * Math.Tan(Math.Abs(aci) / 2.0); }
            }
            // İç köşe geri çekmeleri kenara sığmıyorsa köşeyi düz (gönyeli) kabul et.
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (boy[i] - geri[i] - geri[j] < -1.0)
                {
                    if (geri[i] >= geri[j]) { tur[i] = 0; geri[i] = 0; } else { tur[j] = 0; geri[j] = 0; }
                    p.Uyarilar.Add(string.Format(CultureInfo.InvariantCulture, "Kısa kenar ({0:0} cm): iç köşe hücresi sığmadı, köşe gönyeli geçildi.", boy[i]));
                }
            }

            var icSira = new List<Coordinate>(); var disSira = new List<Coordinate>();
            void Ic(Coordinate c) { if (icSira.Count == 0 || icSira[icSira.Count - 1].Distance(c) > 1.0) icSira.Add(c); DikmeEkle(dikmeler, c); }
            void Dis(Coordinate c) { if (disSira.Count == 0 || disSira[disSira.Count - 1].Distance(c) > 1.0) disSira.Add(c); DikmeEkle(dikmeler, c); }
            void Enine(Coordinate a, Coordinate b)
            {
                if (p.Yataylar.Any(y => y.Tur == 2 && ((y.A.Distance(a) < 1 && y.B.Distance(b) < 1) || (y.A.Distance(b) < 1 && y.B.Distance(a) < 1)))) return;
                p.Yataylar.Add(new CiYatay { A = a, B = b, Tur = 2, BoyCm = (int)Math.Round(a.Distance(b)) });
            }

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var c = new CiCephe { A = v[i], B = v[j], Dx = dx[i], Dy = dy[i], Nx = nx[i], Ny = ny[i], Avlu = avlu, Halka = halkaNo };
                double t0 = geri[i], t1 = boy[i] - geri[j];
                var ist = new List<double> { t0 };
                if (t1 - t0 >= 10.0) { double t = t0; foreach (double b in Bol(t1 - t0, p.Ayar.AciklikCm)) { t += b; ist.Add(t); } ist[ist.Count - 1] = t1; }
                else if (t1 - t0 > 1.0) ist.Add(t1);

                // Kenar başı köşesi
                if (tur[i] == -1) { /* iç köşe: köşe dikmesi iç hatta, dış nokta gönye */ Ic(v[i]); }
                for (int k = 0; k < ist.Count; k++)
                {
                    bool bas = k == 0, sonK = k == ist.Count - 1;
                    Coordinate ic = c.Ic(ist[k]);
                    Coordinate dis = c.Dis(ist[k], gen);
                    if (bas && tur[i] == 0) dis = gonye[i];
                    if (bas && tur[i] == -1) dis = gonye[i];
                    if (sonK && ist.Count > 1 && tur[j] == 0) break;     // düz köşe: sonraki kenarın ilk istasyonu çizer
                    if (sonK && tur[j] == -1) dis = gonye[j];
                    Ic(ic); Dis(dis); Enine(ic, dis);
                    c.Ist.Add(ist[k]);
                }
                if (tur[j] == 0 && ist.Count > 1) c.Ist.Add(ist[ist.Count - 1]); // ölçü / görünüş için kenar ucu
                if (tur[j] == 1 && !sivri[j]) Dis(gonye[j]); // sivri köşede (dönüş > 100°) gönye dikmesi yok: üçgen (kama) hücre
                                   // dış köşe hücresi: gönye dikmesi
                p.Cepheler.Add(c);
            }
            void Kapat(List<Coordinate> sira, int t)
            {
                if (sira.Count > 1 && sira[0].Distance(sira[sira.Count - 1]) < 1.0) sira.RemoveAt(sira.Count - 1);
                for (int k = 0; k < sira.Count; k++)
                {
                    Coordinate a = sira[k], b = sira[(k + 1) % sira.Count];
                    double d = a.Distance(b);
                    if (d < 1.0) continue;
                    p.Yataylar.Add(new CiYatay { A = a, B = b, Tur = t, BoyCm = (int)Math.Round(d) });
                }
            }
            Kapat(icSira, 0); Kapat(disSira, 1);
        }
    }
}
