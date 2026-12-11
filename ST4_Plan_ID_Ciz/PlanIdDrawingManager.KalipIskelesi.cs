// KALIPISKELESI: ST4'ten kalıp iskelesi projesi — eleman çıkarma, hesap, dikme yerleşimi ve plan üstü çizim.
// Hesap: KalipIskelesiHesap.cs; yan panel (tablo, detay, not): PlanIdDrawingManager.KalipIskelesiPanel.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite;
using NetTopologySuite.Algorithm;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        internal const string LayerKiDikme = "KALIP ISKELESI DIKME (BEYKENT)";
        internal const string LayerKiKirisDikme = "KALIP ISKELESI KIRIS DIKME (BEYKENT)";
        internal const string LayerKiTasiyici = "KALIP ISKELESI TASIYICI (BEYKENT)";
        internal const string LayerKiIzgara = "KALIP ISKELESI IZGARA (BEYKENT)";
        internal const string LayerKiIzgaraCerceve = "KALIP ISKELESI IZGARA TIPIK (BEYKENT)";
        internal const string LayerKiTasiyiciGizli = "KALIP ISKELESI TASIYICI GIZLI (BEYKENT)";
        internal const string LayerKiEtiket = "KALIP ISKELESI ETIKET (BEYKENT)";
        internal const string LayerKiTablo = "KALIP ISKELESI TABLO (BEYKENT)";
        internal const string LayerKiYazi = "KALIP ISKELESI YAZI (BEYKENT)";
        internal const string LayerKiDetay = "KALIP ISKELESI DETAY (BEYKENT)";
        internal const string LayerKiDetayInce = "KALIP ISKELESI DETAY INCE (BEYKENT)";
        internal const string LayerKiBeton = "KALIP ISKELESI BETON (BEYKENT)";
        internal const string LayerKiAhsap = "KALIP ISKELESI AHSAP (BEYKENT)";
        internal const string LayerKiCelik = "KALIP ISKELESI CELIK (BEYKENT)";
        internal const string LayerKiPerspektif = "KALIP ISKELESI PERSPEKTIF (BEYKENT)";

        private static void KiKatmanlar(Transaction tr, Database db)
        {
            EnsurePlanLayer(tr, db, LayerKiDikme, 1, LineWeight.LineWeight030);
            EnsurePlanLayer(tr, db, LayerKiKirisDikme, 30, LineWeight.LineWeight030);
            EnsurePlanLayer(tr, db, LayerKiTasiyici, 5, LineWeight.LineWeight030);
            EnsurePlanLayer(tr, db, LayerKiIzgara, 40, LineWeight.LineWeight013);
            EnsurePlanLayer(tr, db, LayerKiIzgaraCerceve, 40, LineWeight.LineWeight013, true);
            EnsurePlanLayer(tr, db, LayerKiTasiyiciGizli, 5, LineWeight.LineWeight013, true);
            EnsurePlanLayer(tr, db, LayerKiEtiket, 3, LineWeight.LineWeight020);
            EnsurePlanLayer(tr, db, LayerKiTablo, 7, LineWeight.LineWeight020);
            EnsurePlanLayer(tr, db, LayerKiYazi, 7, LineWeight.LineWeight020);
            EnsurePlanLayer(tr, db, LayerKiDetay, 7, LineWeight.LineWeight030);
            EnsurePlanLayer(tr, db, LayerKiDetayInce, 8, LineWeight.LineWeight013);
            EnsurePlanLayer(tr, db, LayerKiBeton, 253, LineWeight.LineWeight013);
            EnsurePlanLayer(tr, db, LayerKiAhsap, 40, LineWeight.LineWeight025);
            EnsurePlanLayer(tr, db, LayerKiCelik, 5, LineWeight.LineWeight025);
            EnsurePlanLayer(tr, db, LayerOlcu, 14, LineWeight.LineWeight020, useDashed: false);
            EnsurePlanLayer(tr, db, LayerKiPerspektif, 8, LineWeight.LineWeight013);
        }

        private static IEnumerable<Polygon> KiPoligonlar(Geometry g)
        {
            if (g == null || g.IsEmpty) yield break;
            if (g is Polygon p) { yield return p; yield break; }
            for (int i = 0; i < g.NumGeometries; i++)
                if (g.GetGeometryN(i) is Polygon q && !q.IsEmpty) yield return q;
        }

        private double KiTabanKotu() => _model.HasSubasmanStory ? _model.SubasmanElevationM : 0.0;

        /// <summary>Toplam inşaat alanı (m²): kat eleman birleşimlerinin toplamı. Ahşap sistem sınırı için.</summary>
        internal double KalipIskelesiToplamAlanM2()
        {
            bool gecici = _ntsDrawFactory == null;
            if (gecici) _ntsDrawFactory = NtsGeometryServices.Instance.CreateGeometryFactory();
            try
            {
                double a = 0;
                foreach (FloorInfo f in _model.Floors)
                {
                    try { Geometry g = BuildFloorElementUnionCore(f); if (g != null && !g.IsEmpty) a += g.Area / 1e4; } catch { }
                }
                return a;
            }
            finally { if (gecici) _ntsDrawFactory = null; }
        }

        /// <summary>Tüm katlar: elemanlar, hesap ve plan yerleşimi (model koordinatları). Bir kez çalışır.</summary>
        internal void KalipIskelesiHazirla(KalipIskelesiProje proje)
        {
            if (proje == null || proje.Hazir || proje.Ayar == null) return;
            bool gecici = _ntsDrawFactory == null;
            if (gecici) _ntsDrawFactory = NtsGeometryServices.Instance.CreateGeometryFactory();
            try
            {
                GeometryFactory factory = _ntsDrawFactory;
                int n = _model.Floors.Count;
                var birlesim = new Geometry[n];
                for (int i = 0; i < n; i++)
                {
                    try { birlesim[i] = BuildFloorElementUnion(_model.Floors[i]); } catch { birlesim[i] = null; }
                    if (birlesim[i] != null && !birlesim[i].IsEmpty) proje.ToplamAlanM2 += birlesim[i].Area / 1e4;
                }
                for (int i = 0; i < n; i++)
                {
                    KiKat kat;
                    try { kat = KiKatHazirla(proje, i, birlesim, factory); }
                    catch (System.Exception ex)
                    {
                        kat = new KiKat { FloorIdx = i, Ad = _model.Floors[i].Name };
                        proje.Uyarilar.Add(kat.Ad + ": kat hazırlanamadı (" + ex.Message + ").");
                    }
                    proje.Katlar.Add(kat);
                }
                foreach (KiKat k in proje.Katlar)
                {
                    foreach (string u in k.Dosemeler.SelectMany(d => d.Sonuc.Uyarilar)
                        .Concat(k.Kirisler.SelectMany(d => d.Sonuc.Uyarilar)).Concat(k.Kolonlar.SelectMany(d => d.Sonuc.Uyarilar)).Distinct())
                        proje.Uyarilar.Add(k.Ad + ": " + u);
                }
                proje.Hazir = true;
            }
            finally { if (gecici) _ntsDrawFactory = null; }
        }

        /// <summary>Benzer kat grupları kalıp iskelesi imzasına göre bölünür (yükseklik/aralık farkı ayrı pafta).</summary>
        private List<List<int>> KalipIskelesiGruplariBol(List<List<int>> groups, KalipIskelesiProje proje)
        {
            var yeni = new List<List<int>>();
            foreach (var g in groups)
            {
                if (g == null || g.Count == 0) continue;
                var sira = new List<string>();
                var harita = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                foreach (int fi in g.OrderBy(x => x))
                {
                    string imza = fi < proje.Katlar.Count ? proje.Katlar[fi].Imza() : fi.ToString(CultureInfo.InvariantCulture);
                    if (!harita.TryGetValue(imza, out var l)) { l = new List<int>(); harita[imza] = l; sira.Add(imza); }
                    l.Add(fi);
                }
                foreach (string s in sira) yeni.Add(harita[s]);
            }
            yeni = yeni.OrderBy(l => l.Min()).ToList();
            foreach (var l in yeni)
            {
                KiKat ana = proje.Katlar[l.Min()];
                ana.BenzerKatlar = l.Where(i => i != l.Min()).Select(i => proje.Katlar[i].Ad).ToList();
            }
            return yeni;
        }

        private KiKat KiKatHazirla(KalipIskelesiProje proje, int idx, Geometry[] birlesim, GeometryFactory factory)
        {
            KalipIskelesiAyar a = proje.Ayar;
            FloorInfo floor = _model.Floors[idx];
            double altKot = idx > 0 ? _model.Floors[idx - 1].ElevationM : KiTabanKotu();
            var kat = new KiKat
            {
                FloorIdx = idx, Ad = (floor.Name ?? "").Trim(), KotM = floor.ElevationM,
                KatYuksekligiM = floor.ElevationM - altKot,
                AlanM2 = birlesim[idx] != null && !birlesim[idx].IsEmpty ? birlesim[idx].Area / 1e4 : 0
            };
            int floorNo = floor.FloorNo;

            // Dikmelerin bastığı yer: noktanın altındaki ilk kat (eleman birleşimi içinde); yoksa bina tabanı.
            (double kot, int j) Taban(Coordinate c)
            {
                var pt = factory.CreatePoint(c);
                for (int j = idx - 1; j >= 0; j--)
                {
                    Geometry g = birlesim[j];
                    if (g == null || g.IsEmpty) continue;
                    try { if (g.Distance(pt) <= 10.0) return (_model.Floors[j].ElevationM, j); } catch { }
                }
                return (KiTabanKotu(), -1);
            }
            double AltKapasite(int j, Coordinate c)
            {
                if (j < 0) return 0;
                var pt = factory.CreatePoint(c);
                int fn = _model.Floors[j].FloorNo;
                foreach (SlabInfo s in _model.Slabs)
                {
                    if (GetSlabFloorNo(s.SlabId) != fn) continue;
                    if (!TryGetSlabAxisQuadPolygon(s, 0, 0, factory, out Polygon q) || q == null || q.IsEmpty) continue;
                    try { if (!q.Covers(pt)) continue; } catch { continue; }
                    double t = s.ThicknessCm > 0 ? s.ThicknessCm : 15.0;
                    return KalipIskelesiHesap.AltKatKapasitesi(s.DeadLoadKNm2, s.LiveLoadKNm2, t);
                }
                return 0;
            }

            Geometry kpk = null, kolonPerde = null;
            try { kpk = BuildKolonPerdeKirisUnion(floor, 0, 0); } catch { }
            try { kolonPerde = BuildKolonPerdeUnion(floor, 0, 0); } catch { }
            kat.Taban = birlesim[idx]; kat.KolonGeo = kolonPerde;

            // --- Döşemeler ---
            double tMin = double.MaxValue;
            var adaylar = new List<(SlabInfo slab, Polygon poly, double t, double h, int tj, bool merdiven)>();
            foreach (SlabInfo slab in _model.Slabs.Where(s => GetSlabFloorNo(s.SlabId) == floorNo))
            {
                if (!TryGetSlabGeometry(slab, floorNo, 0, 0, factory, kpk, out Geometry g, out _) || g == null || g.IsEmpty) continue;
                Polygon poly = KiPoligonlar(g).OrderByDescending(p => p.Area).FirstOrDefault();
                if (poly == null || poly.Area < 2500.0) continue; // < 0,25 m²
                bool merdiven = _model.StairSlabIds.Contains(slab.SlabId);
                double t = slab.ThicknessCm > 0 ? slab.ThicknessCm : 15.0;
                Coordinate c = poly.InteriorPoint.Coordinate;
                var (tabanKot, tj) = Taban(c);
                double h = floor.ElevationM + slab.OffsetFromFloorCm / 100.0 - t / 100.0 - tabanKot;
                if (h < 0.50) continue; // zemine oturan / iskele gerektirmeyen
                if (!merdiven) tMin = Math.Min(tMin, t);
                adaylar.Add((slab, poly, t, h, tj, merdiven));
            }

            // Aralarında kiriş olmayan (yalnız döşeme kalınlığındaki mantar kirişi / ortak aks bulunan) bitişik döşemeler:
            // aynı kalınlık, aynı alt kot ve aynı taban → tek döşeme. Izgara ve dikme hatları aradan kesilmez.
            // Derin mantar kirişi (diş) olan sınırlar birleştirilmez.
            var derinMantar = new List<Geometry>();
            if (_model.MushroomBeams != null)
                foreach (BeamInfo mb in _model.MushroomBeams)
                {
                    if (mb == null || GetBeamFloorNo(mb.BeamId) != floorNo) continue;
                    Geometry fp = null;
                    try { fp = BeamFootprintPoly(mb); } catch { }
                    if (fp == null || fp.IsEmpty) continue;
                    if (BuildMushroomBeamDrawGeometry(mb, fp, floorNo, default, default, default, default, 0.0, 0.0, null, _ntsDrawFactory) != null)
                        derinMantar.Add(fp);
                }
            int[] kok = Enumerable.Range(0, adaylar.Count).ToArray();
            int Bul(int i) { while (kok[i] != i) { kok[i] = kok[kok[i]]; i = kok[i]; } return i; }
            for (int i = 0; i < adaylar.Count; i++)
                for (int j = i + 1; j < adaylar.Count; j++)
                {
                    var p = adaylar[i]; var q = adaylar[j];
                    if (p.merdiven || q.merdiven || p.tj != q.tj) continue;
                    if (Math.Abs(p.t - q.t) > 0.5 || Math.Abs(p.h - q.h) > 0.02) continue;
                    try
                    {
                        if (p.poly.Distance(q.poly) > 2.0) continue;
                        Geometry ortak = p.poly.Buffer(2.0).Intersection(q.poly.Buffer(2.0));
                        if (ortak == null || ortak.IsEmpty || ortak.Area < 4.0 * 30.0) continue; // köşe teması değil, ≥ ~30 cm ortak kenar
                        if (derinMantar.Any(m => m.Intersection(ortak).Area > 0.5 * ortak.Area)) continue;
                    }
                    catch { continue; }
                    kok[Bul(j)] = Bul(i);
                }
            foreach (var grup in Enumerable.Range(0, adaylar.Count).GroupBy(Bul))
            {
                var uyeler = grup.Select(i => adaylar[i]).OrderByDescending(x => x.poly.Area).ToList();
                var ana = uyeler[0];
                Polygon poly = ana.poly;
                if (uyeler.Count > 1)
                {
                    try
                    {
                        Geometry bir = factory.BuildGeometry(uyeler.Select(x => (Geometry)x.poly).ToList()).Buffer(2.0).Buffer(-2.0);
                        Polygon bp = KiPoligonlar(bir).OrderByDescending(x => x.Area).FirstOrDefault();
                        if (bp != null && bp.Area > ana.poly.Area) poly = bp;
                    }
                    catch { }
                }
                double t = ana.t, h = uyeler.Max(x => x.h);
                Coordinate c = poly.InteriorPoint.Coordinate;
                int tj = ana.tj;
                var e = new KiDosemeEleman
                {
                    Ad = "D" + ana.slab.SlabId.ToString(CultureInfo.InvariantCulture), SlabId = ana.slab.SlabId, TCm = t, HM = Math.Round(h, 2),
                    Merdiven = ana.merdiven, Poly = poly, AlanM2 = poly.Area / 1e4,
                    TabanAd = tj >= 0 ? _model.Floors[tj].Name : "zemin",
                    Etiket = new Point2d(c.X, c.Y)
                };
                e.Sonuc = KalipIskelesiHesap.Doseme(a, t, e.HM, AltKapasite(tj, c));
                if (tj >= 0) e.Sonuc.AltKatSayisi = Math.Min(e.Sonuc.AltKatSayisi, tj + 1);
                if (!ana.merdiven) KiDosemeYerlesim(e, a, factory);
                kat.Dosemeler.Add(e);
            }
            if (tMin == double.MaxValue) tMin = 0;

            // --- Kirişler ve perdeler ---
            foreach (BeamInfo beam in MergeSameIdBeamsOnFloor(floorNo))
            {
                if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d p1) ||
                    !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d p2)) continue;
                Point2d pa = p1, pb = p2;
                NormalizeBeamDirection(beam.FixedAxisId, ref pa, ref pb);
                Vector2d dir = pb - pa;
                if (dir.Length < 20.0) continue;
                Vector2d u = dir.GetNormal();
                Vector2d perp = new Vector2d(-u.Y, u.X);
                double hw = beam.WidthCm / 2.0;
                if (hw <= 1e-6) continue;
                ComputeBeamEdgeOffsets(beam.OffsetRaw, hw, out double ust, out double alt);
                double orta = (ust + alt) / 2.0;
                Point2d ca = pa + perp.MultiplyBy(orta);

                if (beam.IsWallFlag == 1)
                {
                    if (kat.KatYuksekligiM < 0.50) continue;
                    Point2d m = ca + u.MultiplyBy(dir.Length / 2.0);
                    var pe = new KiKolonEleman
                    {
                        Ad = "P" + beam.BeamId.ToString(CultureInfo.InvariantCulture), Perde = true,
                        BCm = beam.WidthCm, HCm = Math.Round(dir.Length), YukseklikM = Math.Round(kat.KatYuksekligiM, 2),
                        Etiket = m + perp.MultiplyBy(hw + 10.0)
                    };
                    pe.Sonuc = KalipIskelesiHesap.Kolon(a, pe.BCm, pe.HCm, pe.YukseklikM, true);
                    kat.Kolonlar.Add(pe);
                    continue;
                }
                if (beam.HeightCm <= 0) continue;
                if (!TryBuildBeamStripPolygon(beam, 0, 0, factory, out Geometry serit) || serit == null || serit.IsEmpty) continue;
                Geometry net = serit;
                if (kolonPerde != null && !kolonPerde.IsEmpty)
                {
                    try { net = serit.Difference(kolonPerde); } catch { net = serit; }
                }
                var parcalar = new List<(double t0, double t1)>();
                foreach (Polygon pp in KiPoligonlar(net))
                {
                    if (pp.Area < beam.WidthCm * 20.0) continue;
                    double t0 = double.MaxValue, t1 = double.MinValue;
                    foreach (Coordinate cc in pp.ExteriorRing.Coordinates)
                    {
                        double tt = (cc.X - pa.X) * u.X + (cc.Y - pa.Y) * u.Y;
                        t0 = Math.Min(t0, tt); t1 = Math.Max(t1, tt);
                    }
                    if (t1 - t0 >= 20.0) parcalar.Add((t0, t1));
                }
                if (parcalar.Count == 0) continue;
                var uzun = parcalar.OrderByDescending(p => p.t1 - p.t0).First();
                Point2d mid = ca + u.MultiplyBy((uzun.t0 + uzun.t1) / 2.0);
                var (kTaban, _) = Taban(new Coordinate(mid.X, mid.Y));
                double hk = floor.ElevationM + Math.Max(beam.Point1KotCm, beam.Point2KotCm) / 100.0 - beam.HeightCm / 100.0 - kTaban;
                if (hk < 0.50) continue;
                var ke = new KiKirisEleman
                {
                    Ad = "K" + beam.BeamId.ToString(CultureInfo.InvariantCulture), BeamId = beam.BeamId,
                    BCm = beam.WidthCm, HCm = beam.HeightCm, HM = Math.Round(hk, 2),
                    BoyM = parcalar.Sum(p => p.t1 - p.t0) / 100.0,
                    Etiket = mid, AciRad = Math.Atan2(u.Y, u.X)
                };
                ke.Sonuc = KalipIskelesiHesap.Kiris(a, ke.BCm, ke.HCm, Math.Min(tMin, ke.HCm), ke.HM);
                if (!beam.IsArc)
                {
                    double yan = Math.Max(hw - 5.0, Math.Min(hw, 7.5));
                    foreach (var (t0, t1) in parcalar)
                        foreach (double s in KalipIskelesiHesap.Diz((t1 - t0) / 100.0, ke.Sonuc.Dikme.Secilen, 0.25))
                        {
                            Point2d c0 = ca + u.MultiplyBy(t0 + s * 100.0);
                            ke.Dikmeler.Add(c0 + perp.MultiplyBy(yan));
                            ke.Dikmeler.Add(c0 - perp.MultiplyBy(yan));
                        }
                }
                kat.Kirisler.Add(ke);
            }

            // --- Kolonlar ---
            if (kat.KatYuksekligiM >= 0.50)
            {
                foreach (ColumnAxisInfo col in _model.Columns)
                {
                    if (!_axisService.TryIntersect(col.AxisXId, col.AxisYId, out Point2d node)) continue;
                    int sectionId = ResolveColumnSectionId(floorNo, col.ColumnNo);
                    int polyId = ResolvePolygonPositionSectionId(floorNo, col.ColumnNo);
                    if (col.ColumnType == 3)
                    {
                        if (polyId <= 0 || !_model.PolygonColumnSectionByPositionSectionId.ContainsKey(polyId)) continue;
                    }
                    else if (sectionId <= 0 || !_model.ColumnDimsBySectionId.ContainsKey(sectionId)) continue;
                    var dim = sectionId > 0 && _model.ColumnDimsBySectionId.ContainsKey(sectionId) ? _model.ColumnDimsBySectionId[sectionId] : (W: 40.0, H: 40.0);
                    double chw = dim.W / 2.0, chh = dim.H / 2.0;
                    var ofs = col.ColumnType == 2 ? ComputeColumnOffsetCircle(col.OffsetXRaw, col.OffsetYRaw) : ComputeColumnOffset(col.OffsetXRaw, col.OffsetYRaw, chw, chh);
                    var og = Rotate(ofs, col.AngleDeg);
                    var center = new Point2d(node.X + og.X, node.Y + og.Y);
                    double b = dim.W, h = dim.H, ex = chw, ey = chh;
                    if (col.ColumnType == 2) { b = h = 2.0 * Math.Max(chw, chh); ex = ey = b / 2.0; }
                    else if (col.ColumnType == 3 && TryGetPolygonColumn(polyId, center, col.AngleDeg, out Point2d[] pts) && pts != null && pts.Length >= 3)
                    {
                        double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
                        b = x1 - x0; h = y1 - y0; ex = x1 - center.X; ey = y1 - center.Y;
                    }
                    else if (Math.Abs(col.AngleDeg % 180.0) > 1.0)
                    {
                        var r = BuildRect(center, chw, chh, col.AngleDeg);
                        ex = r.Max(p => p.X) - center.X; ey = r.Max(p => p.Y) - center.Y;
                    }
                    double kisa = Math.Min(b, h), uzunK = Math.Max(b, h);
                    int no = col.ColumnNo < 100 ? floorNo * 100 + col.ColumnNo : floorNo * 1000 + col.ColumnNo;
                    var se = new KiKolonEleman
                    {
                        Ad = "S" + no.ToString(CultureInfo.InvariantCulture), BCm = Math.Round(kisa), HCm = Math.Round(uzunK),
                        Perde = uzunK >= 7.0 * kisa - 1e-6, YukseklikM = Math.Round(kat.KatYuksekligiM, 2),
                        Etiket = new Point2d(center.X + ex + 6.0, center.Y + ey + 8.0)
                    };
                    se.Sonuc = KalipIskelesiHesap.Kolon(a, se.BCm, se.HCm, se.YukseklikM, se.Perde);
                    kat.Kolonlar.Add(se);
                }
            }

            // --- Tipler (kat içinde) ---
            int tip = 0;
            foreach (var g in kat.Dosemeler.GroupBy(d => (Math.Round(d.TCm), Math.Round(d.HM * 20.0) / 20.0, d.Merdiven))
                .OrderBy(g => g.Key.Item3).ThenBy(g => g.Key.Item1).ThenBy(g => g.Key.Item2))
            {
                tip++;
                // Grup: en olumsuz (en yüksek) eleman tabloya girer.
                foreach (var d in g.OrderByDescending(x => x.HM)) d.TipNo = tip;
            }
            tip = 0;
            foreach (var g in kat.Kirisler.GroupBy(k => (Math.Round(k.BCm), Math.Round(k.HCm), Math.Round(k.HM * 20.0) / 20.0))
                .OrderBy(g => g.Key.Item1 * g.Key.Item2).ThenBy(g => g.Key.Item2).ThenBy(g => g.Key.Item3))
            {
                tip++;
                foreach (var k in g) k.TipNo = tip;
            }
            tip = 0;
            foreach (var g in kat.Kolonlar.Where(k => !k.Perde).GroupBy(k => (k.BCm, k.HCm)).OrderBy(g => g.Key.Item1 * g.Key.Item2).ThenBy(g => g.Key.Item2))
            {
                tip++;
                foreach (var k in g) k.TipNo = tip;
            }
            foreach (var g in kat.Kolonlar.Where(k => k.Perde).GroupBy(k => k.BCm).OrderBy(g => g.Key))
            {
                tip++;
                foreach (var k in g) k.TipNo = tip;
            }
            // Tip temsilcisi ilk eleman: döşemede en yüksek, perdede en sık payandalı olan öne alınır.
            kat.Dosemeler = kat.Dosemeler.OrderBy(d => d.TipNo).ThenByDescending(d => d.HM).ThenBy(d => d.SlabId).ToList();
            kat.Kolonlar = kat.Kolonlar.OrderBy(k => k.TipNo)
                .ThenBy(k => k.Perde && k.Sonuc.PayandaUzun > 0 ? k.HCm / k.Sonuc.PayandaUzun : 0).ThenBy(k => k.Ad).ToList();
            kat.Kirisler = kat.Kirisler.OrderBy(k => k.TipNo).ThenBy(k => k.BeamId).ToList();
            return kat;
        }

        /// <summary>Döşeme poligonunda taşıyıcı hatlar (uzun doğrultuda), dikmeler ve tipik ızgara bölgesi.</summary>
        private static void KiDosemeYerlesim(KiDosemeEleman e, KalipIskelesiAyar a, GeometryFactory factory)
        {
            Polygon poly = (e.Poly as Polygon) ?? KiPoligonlar(e.Poly).OrderByDescending(p => p.Area).First();
            // Doğrultu: en küçük çevreleyen dikdörtgenin uzun kenarı (aks doğrultusuna yakınsa oturtulur).
            double ux = 1, uy = 0;
            try
            {
                Geometry mr = new MinimumDiameter(poly).GetMinimumRectangle();
                if (mr.Area > 1e-6) e.Dikdortgenlik = poly.Area / mr.Area;
                Coordinate[] rc = mr.Coordinates;
                if (rc.Length >= 4)
                {
                    double d1x = rc[1].X - rc[0].X, d1y = rc[1].Y - rc[0].Y, d2x = rc[2].X - rc[1].X, d2y = rc[2].Y - rc[1].Y;
                    double l1 = Math.Sqrt(d1x * d1x + d1y * d1y), l2 = Math.Sqrt(d2x * d2x + d2y * d2y);
                    if (l1 >= l2 && l1 > 1e-6) { ux = d1x / l1; uy = d1y / l1; }
                    else if (l2 > 1e-6) { ux = d2x / l2; uy = d2y / l2; }
                }
            }
            catch { }
            // Doğrultu döşeme kenarlarından: kenar boylarıyla ağırlıklı baskın açı (mod 90°). Kolon/perde girintisi ya da
            // döşeme kalınlığındaki mantar kirişiyle bölünmüş düzensiz poligonda en küçük dikdörtgen eğik çıkabilir; kalıp
            // ızgarası gerçekte kenarlara paralel kurulur.
            try
            {
                var aciAgirlik = new List<(double aci, double boy)>();
                Coordinate[] rk = poly.ExteriorRing.Coordinates;
                for (int i = 0; i + 1 < rk.Length; i++)
                {
                    double dx = rk[i + 1].X - rk[i].X, dy = rk[i + 1].Y - rk[i].Y, l = Math.Sqrt(dx * dx + dy * dy);
                    if (l < 1.0) continue;
                    double t = Math.Atan2(dy, dx) * 180.0 / Math.PI;
                    t = ((t % 90.0) + 90.0) % 90.0;
                    if (t > 89.5) t -= 90.0;
                    aciAgirlik.Add((t, l));
                }
                if (aciAgirlik.Count > 0)
                {
                    double Fark(double p, double q) { double f = Math.Abs(p - q) % 90.0; return Math.Min(f, 90.0 - f); }
                    double enAci = aciAgirlik.OrderByDescending(c => aciAgirlik.Where(o => Fark(o.aci, c.aci) <= 1.0).Sum(o => o.boy)).First().aci;
                    var kume = aciAgirlik.Where(o => Fark(o.aci, enAci) <= 1.0).ToList();
                    double toplam = kume.Sum(o => o.boy);
                    // Baskın açı çevrenin en az %40'ını taşıyorsa kullanılır (eğri/çok açılı döşemede eski yöntem kalır).
                    if (toplam >= 0.40 * aciAgirlik.Sum(o => o.boy))
                    {
                        double ort = kume.Sum(o => (o.aci + (o.aci - enAci > 45.0 ? -90.0 : o.aci - enAci < -45.0 ? 90.0 : 0.0)) * o.boy) / toplam;
                        double r = ort * Math.PI / 180.0;
                        double ax = Math.Cos(r), ay = Math.Sin(r), bx = -ay, by = ax;
                        double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
                        foreach (Coordinate c in rk)
                        {
                            double pa = c.X * ax + c.Y * ay, pb = c.X * bx + c.Y * by;
                            a0 = Math.Min(a0, pa); a1 = Math.Max(a1, pa); b0 = Math.Min(b0, pb); b1 = Math.Max(b1, pb);
                        }
                        if (a1 - a0 >= b1 - b0) { ux = ax; uy = ay; } else { ux = bx; uy = by; }
                    }
                }
            }
            catch { }
            if (Math.Abs(ux) > 0.9995) { ux = 1; uy = 0; }
            else if (Math.Abs(uy) > 0.9995) { ux = 0; uy = 1; }
            if (ux < -1e-9 || (Math.Abs(ux) <= 1e-9 && uy < 0)) { ux = -ux; uy = -uy; }
            double vx = -uy, vy = ux;
            double umin = double.MaxValue, umax = double.MinValue, vmin = double.MaxValue, vmax = double.MinValue;
            foreach (Coordinate c in poly.ExteriorRing.Coordinates)
            {
                double uu = c.X * ux + c.Y * uy, vv = c.X * vx + c.Y * vy;
                umin = Math.Min(umin, uu); umax = Math.Max(umax, uu); vmin = Math.Min(vmin, vv); vmax = Math.Max(vmax, vv);
            }
            Geometry ic = poly;
            try { Geometry b = poly.Buffer(-8.0); if (b != null && !b.IsEmpty) ic = b; } catch { }
            Point2d W(double uu, double vv) => new Point2d(uu * ux + vv * vx, uu * uy + vv * vy);
            List<(Point2d A, Point2d B)> Kes(Point2d p, Point2d q)
            {
                var l = new List<(Point2d, Point2d)>();
                try
                {
                    Geometry g = factory.CreateLineString(new[] { new Coordinate(p.X, p.Y), new Coordinate(q.X, q.Y) }).Intersection(ic);
                    for (int i = 0; i < g.NumGeometries; i++)
                        if (g.GetGeometryN(i) is LineString ls && ls.NumPoints >= 2)
                        {
                            Coordinate c0 = ls.GetCoordinateN(0), c1 = ls.GetCoordinateN(ls.NumPoints - 1);
                            l.Add((new Point2d(c0.X, c0.Y), new Point2d(c1.X, c1.Y)));
                        }
                }
                catch { }
                return l;
            }
            KiDosemeSonuc s = e.Sonuc;
            foreach (double dv in KalipIskelesiHesap.Diz((vmax - vmin) / 100.0, s.A2, a.KenarPayi))
            {
                double vv = vmin + dv * 100.0;
                foreach (var (pA, pB) in Kes(W(umin - 20.0, vv), W(umax + 20.0, vv)))
                {
                    double len = pA.GetDistanceTo(pB);
                    if (len < 5.0) continue;
                    Vector2d d = (pB - pA).GetNormal();
                    if (len < 40.0) { e.Dikmeler.Add(pA + d.MultiplyBy(len / 2.0)); continue; }
                    e.TasiyiciHatlar.Add((pA, pB));
                    foreach (double du in KalipIskelesiHesap.Diz(len / 100.0, s.A3, Math.Max(0.05, a.KenarPayi - 0.08)))
                        e.Dikmeler.Add(pA + d.MultiplyBy(du * 100.0));
                }
            }
            // Tipik ızgara bölgesi: döşemenin başında, taşıyıcılara dik, a1 aralıklı.
            double boy = umax - umin;
            // Izgara yerleşim planı için tüm ızgara kirişleri (aynı doğrultu, a1 aralıklı, kenardan 10 cm).
            foreach (double du in KalipIskelesiHesap.Diz(boy / 100.0, s.A1, 0.10))
                foreach (var seg in Kes(W(umin + du * 100.0, vmin - 20.0), W(umin + du * 100.0, vmax + 20.0)))
                    if (seg.A.GetDistanceTo(seg.B) >= 10.0) e.IzgaraTam.Add(seg);
            double pencere = Math.Min(Math.Max(3.0 * s.A1 * 100.0, 0.30 * boy), 250.0);
            pencere = Math.Min(pencere, boy - 30.0);
            double uSon = umin;
            if (pencere >= s.A1 * 100.0 && vmax - vmin >= 60.0)
            {
                for (double uu = umin + 15.0; uu <= umin + 15.0 + pencere + 1e-6; uu += s.A1 * 100.0)
                {
                    foreach (var seg in Kes(W(uu, vmin - 20.0), W(uu, vmax + 20.0)))
                        if (seg.A.GetDistanceTo(seg.B) >= 30.0) e.IzgaraOrnek.Add(seg);
                    uSon = uu;
                }
            }
            if (e.IzgaraOrnek.Count > 0)
            {
                // Tipik bölge çerçevesi (kesik çizgi) + açıklama yazısı: çizgilerin ne olduğu planda okunsun.
                double u1 = Math.Min(umax, uSon + 12.0);
                try
                {
                    Geometry r = factory.CreatePolygon(new[] { W(umin, vmin - 30.0), W(u1, vmin - 30.0), W(u1, vmax + 30.0), W(umin, vmax + 30.0), W(umin, vmin - 30.0) }
                        .Select(q => new Coordinate(q.X, q.Y)).ToArray()).Intersection(ic);
                    Polygon rp = KiPoligonlar(r).OrderByDescending(q => q.Area).FirstOrDefault();
                    if (rp != null) e.IzgaraCerceve = rp.ExteriorRing.Coordinates.Select(q => new Point2d(q.X, q.Y)).ToList();
                }
                catch { }
                var hv = KalipIskelesiHesap.Diz((vmax - vmin) / 100.0, s.A2, a.KenarPayi).Select(x => vmin + x * 100.0).ToList();
                var aralik = new List<(double A, double B)>();
                double onceki = vmin;
                foreach (double v in hv) { aralik.Add((onceki, v)); onceki = v; }
                aralik.Add((onceki, vmax));
                double vOrta0 = (vmin + vmax) / 2.0;
                int dEtiket = Enumerable.Range(0, aralik.Count).OrderBy(i => Math.Abs((aralik[i].A + aralik[i].B) / 2.0 - vOrta0)).First();
                string izMetin = "TİPİK IZGARA: " + (a.Izgara.Ad ?? "").Split('(')[0].Trim() + " / " + KiCm(s.A1) + " cm";
                double yaziBoy = izMetin.Length * 10.0 * 0.62 + 10.0;
                foreach (int i in Enumerable.Range(0, aralik.Count).Where(i => i != dEtiket && aralik[i].B - aralik[i].A >= 22.0).OrderBy(i => Math.Abs((aralik[i].A + aralik[i].B) / 2.0 - vOrta0)))
                {
                    double vY = (aralik[i].A + aralik[i].B) / 2.0;
                    Point2d bas = W(u1 + 14.0, vY), son = W(u1 + 14.0 + yaziBoy, vY);
                    bool icerde;
                    try { icerde = ic.Covers(factory.CreateLineString(new[] { new Coordinate(W(u1, vY).X, W(u1, vY).Y), new Coordinate(son.X, son.Y) }).Buffer(6.0)); }
                    catch { icerde = false; }
                    if (!icerde) continue;
                    e.IzgaraYazi = W(u1 + 14.0 + yaziBoy / 2.0, vY);
                    e.IzgaraYaziAci = Math.Atan2(uy, ux);
                    e.IzgaraOk = (bas, W(u1, vY));
                    e.IzgaraYaziVar = true;
                    e.IzgaraYaziMetin = izMetin;
                    break;
                }
            }
            // Etiket: ızgara örneğinin dışında, döşeme ortasına yakın bir iç nokta.
            try
            {
                // Dikine konum: ortaya en yakın iki taşıyıcı hattın arası (yazı hat çizgisine binmez).
                var hatV = KalipIskelesiHesap.Diz((vmax - vmin) / 100.0, s.A2, a.KenarPayi).Select(x => vmin + x * 100.0).ToList();
                double vOrta = (vmin + vmax) / 2.0, vEt = vOrta;
                if (hatV.Count >= 2)
                {
                    int ix = Enumerable.Range(0, hatV.Count - 1).OrderBy(i => Math.Abs((hatV[i] + hatV[i + 1]) / 2.0 - vOrta)).First();
                    vEt = (hatV[ix] + hatV[ix + 1]) / 2.0;
                }
                else if (hatV.Count == 1) vEt = hatV[0] + Math.Min(25.0, (vmax - hatV[0]) / 2.0);
                Point2d aday = W(Math.Min(umax - 40.0, Math.Max((umin + umax) / 2.0, umin + pencere + 70.0)), vEt);
                if (e.IzgaraYaziVar && Math.Abs((e.IzgaraYazi.X - aday.X) * vx + (e.IzgaraYazi.Y - aday.Y) * vy) < 20.0)
                    aday = W(Math.Min(umax - 40.0, Math.Max((umin + umax) / 2.0, uSon + 240.0)), vEt);
                if (ic.Covers(factory.CreatePoint(new Coordinate(aday.X, aday.Y)))) e.Etiket = aday;
            }
            catch { }
        }

        // ---------------------------------------------------------------- plan üstü çizim

        private static string KiCm(double m) => (m * 100.0).ToString("0", CultureInfo.InvariantCulture);
        private static string KiM(double m) => m.ToString("0.00", CultureInfo.GetCultureInfo("tr-TR"));
        private static string KiSayi(double v, string bicim = "0.0") => v.ToString(bicim, CultureInfo.GetCultureInfo("tr-TR"));

        /// <summary>Dolu daire (genişlikli iki yaylı polyline).</summary>
        private static Polyline KiNokta(Point2d c, double r, string layer)
        {
            var pl = new Polyline();
            pl.AddVertexAt(0, new Point2d(c.X - r / 2.0, c.Y), 1.0, r, r);
            pl.AddVertexAt(1, new Point2d(c.X + r / 2.0, c.Y), 1.0, r, r);
            pl.Closed = true;
            pl.Layer = layer;
            return pl;
        }

        /// <summary>Dolu kare (genişlikli tek parça polyline).</summary>
        private static Polyline KiKare(Point2d c, double yari, double aciRad, string layer)
        {
            double cx = Math.Cos(aciRad), sx = Math.Sin(aciRad);
            var pl = new Polyline();
            pl.AddVertexAt(0, new Point2d(c.X - cx * yari, c.Y - sx * yari), 0, 2.0 * yari, 2.0 * yari);
            pl.AddVertexAt(1, new Point2d(c.X + cx * yari, c.Y + sx * yari), 0, 2.0 * yari, 2.0 * yari);
            pl.Layer = layer;
            return pl;
        }

        /// <summary>Kat planının üstüne kalıp iskelesi elemanları: taşıyıcı hatlar, dikmeler, tipik ızgara, tip etiketleri.</summary>
        private void DrawKalipIskelesiOnCopy(Transaction tr, BlockTableRecord btr, Database db, KalipIskelesiProje proje, int floorIdx,
            double offsetX, double offsetY, (double Xmin, double Xmax, double Ymin, double Ymax) ext)
        {
            if (proje == null || floorIdx < 0 || floorIdx >= proje.Katlar.Count) return;
            KiKat kat = proje.Katlar[floorIdx];
            KalipIskelesiAyar a = proje.Ayar;
            kat.Cizildi = true;
            KiKatmanlar(tr, db);
            Point3d P(Point2d p) => new Point3d(p.X + offsetX, p.Y + offsetY, 0);
            Point2d P2(Point2d p) => new Point2d(p.X + offsetX, p.Y + offsetY);

            // Dikme planında ızgara (tipik bölge) çizilmez: ızgaralar ayrı ızgara yerleşim planında.
            foreach (KiDosemeEleman d in kat.Dosemeler)
            {
                if (d.Merdiven) continue;
                foreach (var (pA, pB) in d.TasiyiciHatlar)
                    AppendEntity(tr, btr, new Line(P(pA), P(pB)) { Layer = LayerKiTasiyici });
                foreach (Point2d p in d.Dikmeler)
                    AppendEntity(tr, btr, KiNokta(P2(p), 5.0, LayerKiDikme));
                if (d.Dikmeler.Count == 0) continue;
                // Etiket: tip + hat aralığı x dikme aralığı (cm)
                Point3d e = P(d.Etiket);
                bool dar = d.AlanM2 < 4.0;
                double h = dar ? 10.0 : 14.0;
                KiMaskeliYazi(tr, btr, db, LayerKiEtiket, h, "D" + d.TipNo.ToString(CultureInfo.InvariantCulture), new Point3d(e.X, e.Y + (dar ? 4.0 : 16.0), 0));
                if (!dar) KiMaskeliYazi(tr, btr, db, LayerKiEtiket, 10.0, KiCm(d.Sonuc.A2) + " x " + KiCm(d.Sonuc.A3), new Point3d(e.X, e.Y - 1.0, 0));
                KiMaskeliYazi(tr, btr, db, LayerKiEtiket, dar ? 7.0 : 9.0, KiDikmeEtiket(a, d.Sonuc.Kule), new Point3d(e.X, e.Y + (dar ? -8.0 : -15.0), 0));
            }
            foreach (KiDosemeEleman d in kat.Dosemeler) KiDosemeOlculeri(tr, btr, db, d, offsetX, offsetY, false);
            foreach (KiKirisEleman k in kat.Kirisler)
            {
                foreach (Point2d p in k.Dikmeler)
                    AppendEntity(tr, btr, KiKare(P2(p), 3.5, k.AciRad, LayerKiKirisDikme));
                if (k.Dikmeler.Count == 0) continue;
                double aci = k.AciRad;
                if (aci > Math.PI / 2.0 + 1e-6 || aci < -Math.PI / 2.0 - 1e-6) aci += Math.PI;
                Point3d e = P(k.Etiket);
                // Etiket kirişin dışında (dikmelerin üstüne binmesin): kiriş yüzünden 12 cm.
                double kay = k.BCm / 2.0 + 14.0;
                var t = MakeCenteredText(tr, db, LayerKiEtiket, 10.0, "K" + k.TipNo.ToString(CultureInfo.InvariantCulture) + " – " + KiDikmeEtiket(a, k.Sonuc != null && k.Sonuc.Kule),
                    new Point3d(e.X - Math.Sin(aci) * kay, e.Y + Math.Cos(aci) * kay, 0));
                t.Rotation = aci;
                t.ColorIndex = 30;
                AppendEntity(tr, btr, t);
            }
            foreach (KiKolonEleman s in kat.Kolonlar)
            {
                var t = MakeCenteredText(tr, db, LayerKiEtiket, 10.0, (s.Perde ? "P" : "S") + s.TipNo.ToString(CultureInfo.InvariantCulture), P(s.Etiket));
                t.ColorIndex = 6;
                AppendEntity(tr, btr, t);
            }
            // Başlık
            KiPlanBasligi(tr, btr, db, kat, "KALIP İSKELESİ PLANI", offsetX, offsetY, ext);
        }

        /// <summary>Yazının arkasını kapatan wipeout yerine sade çözüm: aynı yerde arka plan renkli dolu şerit (ACI 255 yerine katman rengi yok) — çizgi kalabalığında okunurluk.</summary>
        private static Entity KiMaske(DBText t, Transaction tr, BlockTableRecord btr)
        {
            double w = Math.Max(1, (t.TextString ?? "").Length) * t.Height * 0.72 + 4.0;
            var pl = new Polyline();
            pl.AddVertexAt(0, new Point2d(t.AlignmentPoint.X - w / 2.0, t.AlignmentPoint.Y), 0, t.Height + 4.0, t.Height + 4.0);
            pl.AddVertexAt(1, new Point2d(t.AlignmentPoint.X + w / 2.0, t.AlignmentPoint.Y), 0, t.Height + 4.0, t.Height + 4.0);
            pl.Layer = LayerKiEtiket;
            pl.Color = Autodesk.AutoCAD.Colors.Color.FromRgb(255, 255, 255);
            return pl;
        }

        /// <summary>
        /// Döşeme ölçüleri (OLCU (BEYKENT), plan ölçü stili): taşıyıcı hat aralıkları; dikme planında bir hat boyunca dikme aralıkları,
        /// ızgara planında ilk üç ızgara aralığı. Küçük döşemelerde çizilmez.
        /// </summary>
        private void KiDosemeOlculeri(Transaction tr, BlockTableRecord btr, Database db, KiDosemeEleman d, double offX, double offY, bool izgaraPlani)
        {
            if (d.Merdiven || d.AlanM2 < 2.0 || d.TasiyiciHatlar.Count == 0) return;
            EnsurePlanLayer(tr, db, LayerOlcu, 14, LineWeight.LineWeight020, useDashed: false);
            ObjectId stil = GetOrCreatePlanOlcuDimStyle(tr, db, 12.0, 1.0);
            Point3d Q(Point2d p) => new Point3d(p.X + offX, p.Y + offY, 0);
            void Olcu(Point2d p1, Point2d p2, Point2d hat)
            {
                if (p1.GetDistanceTo(p2) < 5.0) return;
                AppendEntity(tr, btr, new AlignedDimension(Q(p1), Q(p2), Q(hat), "", stil) { Layer = LayerOlcu });
            }
            Point2d Orta((Point2d A, Point2d B) h) => new Point2d((h.A.X + h.B.X) / 2.0, (h.A.Y + h.B.Y) / 2.0);
            Vector2d u = (d.TasiyiciHatlar[0].B - d.TasiyiciHatlar[0].A).GetNormal(), v = u.GetPerpendicularVector();
            double V(Point2d p) => p.X * v.X + p.Y * v.Y;
            double U(Point2d p) => p.X * u.X + p.Y * u.Y;
            var hatlar = d.TasiyiciHatlar.Select(h => U(h.A) <= U(h.B) ? (A: h.A, B: h.B) : (A: h.B, B: h.A)).OrderBy(h => V(Orta(h))).ToList();
            var h0 = hatlar[0];
            double boy0 = h0.A.GetDistanceTo(h0.B);
            double Ust(Point2d p) => (p - h0.A).DotProduct(u);
            // hat üzerindeki dikmeler
            var d0 = d.Dikmeler.Where(p => Math.Abs((p - h0.A).DotProduct(v)) < 1.0 && Ust(p) > -1.0 && Ust(p) < boy0 + 1.0).OrderBy(Ust).ToList();
            double kay = hatlar.Count >= 2 ? Math.Min(25.0, (V(Orta(hatlar[1])) - V(Orta(h0))) / 2.0) : 25.0;

            // 1) taşıyıcı hat aralıkları: ilk iki dikmenin ortasındaki (yoksa hattın %35'indeki) enine hat üzerinde
            if (hatlar.Count >= 2)
            {
                double t = d0.Count >= 2 ? (Ust(d0[0]) + Ust(d0[1])) / 2.0 : boy0 * 0.35;
                var pts = new List<Point2d>();
                foreach (var h in hatlar)
                {
                    Point2d p = h0.A + u.MultiplyBy(t) + v.MultiplyBy(V(Orta(h)) - V(h0.A));
                    double tt = (p - h.A).DotProduct(u), bb = h.A.GetDistanceTo(h.B);
                    if (tt < -1.0 || tt > bb + 1.0) { if (pts.Count > 0) break; continue; }
                    pts.Add(p);
                }
                for (int i = 0; i + 1 < pts.Count; i++) Olcu(pts[i], pts[i + 1], new Point2d((pts[i].X + pts[i + 1].X) / 2.0, (pts[i].Y + pts[i + 1].Y) / 2.0));
            }
            if (!izgaraPlani)
            {
                // 2) dikme aralıkları: ilk taşıyıcı hat boyunca, hattın biraz içinde
                for (int i = 0; i + 1 < d0.Count; i++)
                {
                    Point2d m = new Point2d((d0[i].X + d0[i + 1].X) / 2.0, (d0[i].Y + d0[i + 1].Y) / 2.0) + v.MultiplyBy(kay);
                    Olcu(d0[i], d0[i + 1], m);
                }
            }
            else if (d.IzgaraTam.Count >= 2)
            {
                // 3) ızgara aralıkları: ilk iki hattın arasında, ilk üç aralık
                var iz = d.IzgaraTam.OrderBy(h => U(Orta(h))).ToList();
                double vSev = V(Orta(h0)) + kay;
                var pts = new List<Point2d>();
                foreach (var h in iz)
                {
                    Vector2d yon = (h.B - h.A); double bb = yon.Length; if (bb < 1.0) continue; yon = yon.GetNormal();
                    double sA = V(h.A), sB = V(h.B);
                    if (vSev < Math.Min(sA, sB) - 1.0 || vSev > Math.Max(sA, sB) + 1.0) { if (pts.Count > 0) break; continue; }
                    double tt = (vSev - sA) / Math.Max(1e-6, sB - sA) * bb;
                    pts.Add(h.A + yon.MultiplyBy(tt));
                    if (pts.Count >= 4) break;
                }
                for (int i = 0; i + 1 < pts.Count; i++) Olcu(pts[i], pts[i + 1], new Point2d((pts[i].X + pts[i + 1].X) / 2.0, (pts[i].Y + pts[i + 1].Y) / 2.0));
            }
        }

        /// <summary>Planda dikme kesiti kısa adı: "10x10 ahşap dikme", "Teleskopik çelik dikme", "Kule iskele".</summary>
        private static string KiDikmeEtiket(KalipIskelesiAyar a, bool kule)
        {
            if (a.AhsapDikme) { string k = (a.AhsapDikmeKenarMm / 10.0).ToString("0", CultureInfo.InvariantCulture); return k + "x" + k + " ahşap dikme"; }
            return kule ? "Kule iskele" : (a.DikmeAd ?? "Dikme").Split('(')[0].Trim();
        }

        private static string KiKesitKisa(KiKesit k) => k == null ? "" : (k.Ad ?? "").Split('(')[0].Trim();

        /// <summary>Arkası maskeli ortalı yazı (çizgi kalabalığında okunur).</summary>
        private static MText KiMaskeliYazi(Transaction tr, BlockTableRecord btr, Database db, string layer, double h, string metin, Point3d p)
        {
            ObjectId stil;
            using (DBText t = MakeCenteredText(tr, db, layer, h, metin, p)) stil = t.TextStyleId;
            var m = new MText { Contents = metin, TextHeight = h, Location = p, Attachment = AttachmentPoint.MiddleCenter, Layer = layer, TextStyleId = stil };
            AppendEntity(tr, btr, m);
            m.BackgroundFill = true; m.UseBackgroundColor = true; m.BackgroundScaleFactor = 1.3;
            return m;
        }

        /// <summary>İkinci plan: ızgara kirişleri gerçek genişlikte (döşemeye kırpılmış), altlarındaki taşıyıcı kirişler kesik çizgiyle.</summary>
        private void DrawKalipIskelesiIzgaraPlani(Transaction tr, BlockTableRecord btr, Database db, KalipIskelesiProje proje, int floorIdx,
            double offsetX, double offsetY, (double Xmin, double Xmax, double Ymin, double Ymax) ext)
        {
            if (proje == null || floorIdx < 0 || floorIdx >= proje.Katlar.Count) return;
            KiKat kat = proje.Katlar[floorIdx];
            KiKatmanlar(tr, db);
            KalipIskelesiAyar a = proje.Ayar;
            var gf = new GeometryFactory();
            void Serit(Geometry sinir, Point2d p, Point2d q, double genislik, string katman)
            {
                Vector2d d = q - p;
                if (d.Length < 1.0) return;
                Vector2d n = d.GetNormal().GetPerpendicularVector().MultiplyBy(genislik / 2.0);
                Point2d[] k = { p + n, q + n, q - n, p - n, p + n };
                Geometry g;
                try
                {
                    g = gf.CreatePolygon(k.Select(c => new Coordinate(c.X, c.Y)).ToArray());
                    if (sinir != null) g = g.Intersection(sinir);
                }
                catch { return; }
                foreach (Polygon pg in KiPoligonlar(g))
                {
                    if (pg.Area < 4.0) continue;
                    var pl = new Polyline();
                    Coordinate[] cs = pg.ExteriorRing.Coordinates;
                    for (int i = 0; i < cs.Length - 1; i++) pl.AddVertexAt(i, new Point2d(cs[i].X + offsetX, cs[i].Y + offsetY), 0, 0, 0);
                    pl.Closed = true; pl.Layer = katman;
                    AppendEntity(tr, btr, pl);
                }
            }
            double wIz = a.Izgara?.BCm ?? 8.0, wTas = a.Tasiyici?.BCm ?? 8.0;
            foreach (KiDosemeEleman d in kat.Dosemeler)
            {
                if (d.Merdiven) continue;
                foreach (var (pA, pB) in d.TasiyiciHatlar) Serit(d.Poly, pA, pB, wTas, LayerKiTasiyiciGizli);
                foreach (var (pA, pB) in d.IzgaraTam) Serit(d.Poly, pA, pB, wIz, LayerKiIzgara);
                if (d.Dikmeler.Count == 0 || d.Sonuc == null) continue;
                Point3d e = new Point3d(d.Etiket.X + offsetX, d.Etiket.Y + offsetY, 0);
                bool dar = d.AlanM2 < 4.0;
                KiMaskeliYazi(tr, btr, db, LayerKiEtiket, dar ? 10.0 : 14.0, "D" + d.TipNo.ToString(CultureInfo.InvariantCulture), new Point3d(e.X, e.Y + (dar ? 8.0 : 16.0), 0));
                double hy = dar ? 7.0 : 9.0;
                KiMaskeliYazi(tr, btr, db, LayerKiEtiket, hy, "ızgara: " + KiKesitKisa(a.Izgara) + " @" + KiCm(d.Sonuc.A1), new Point3d(e.X, e.Y - 1.0, 0));
                KiMaskeliYazi(tr, btr, db, LayerKiEtiket, hy, "taşıyıcı: " + KiKesitKisa(a.Tasiyici) + " @" + KiCm(d.Sonuc.A2), new Point3d(e.X, e.Y - 1.0 - hy * 1.6, 0));
            }
            foreach (KiDosemeEleman d in kat.Dosemeler) KiDosemeOlculeri(tr, btr, db, d, offsetX, offsetY, true);
            string adIz = (a.Izgara?.Ad ?? "").Split('(')[0].Trim(), adTas = (a.Tasiyici?.Ad ?? "").Split('(')[0].Trim();
            double xo = offsetX + (ext.Xmin + ext.Xmax) / 2.0, yo = KiPlanBasligi(tr, btr, db, kat, "IZGARA YERLEŞİM PLANI", offsetX, offsetY, ext);
            AppendEntity(tr, btr, MakeCenteredText(tr, db, LayerKiYazi, 12.0,
                string.Format(CultureInfo.GetCultureInfo("tr-TR"), "Izgara kirişi: {0} (genişlik {1:0.#} cm, sürekli çizgi)  —  Taşıyıcı kiriş: {2} (genişlik {3:0.#} cm, kesik çizgi, ızgaranın altında)  —  aralıklar cm",
                    adIz, wIz, adTas, wTas), new Point3d(xo, yo - 50.0, 0)));
        }

        /// <summary>Plan başlığı planın altında, 30 cm yazı, altı çizili; benzer katlar başlığa katılır (ZEMİN VE 1. NORMAL KAT …). Dönen: başlık y.</summary>
        private double KiPlanBasligi(Transaction tr, BlockTableRecord btr, Database db, KiKat kat, string ad, double offsetX, double offsetY,
            (double Xmin, double Xmax, double Ymin, double Ymax) ext)
        {
            var tr2 = CultureInfo.GetCultureInfo("tr-TR");
            var adlar = new List<string> { (kat.Ad ?? "").Trim().ToUpper(tr2) };
            adlar.AddRange(kat.BenzerKatlar.Select(s => (s ?? "").Trim().ToUpper(tr2)).Where(s => s.Length > 0));
            string katlar = adlar.Count == 1 ? adlar[0] : string.Join(", ", adlar.Take(adlar.Count - 1)) + " VE " + adlar[adlar.Count - 1];
            double y = offsetY + ext.Ymin - AxisExtensionBeyondBoundaryCm - 90.0;
            if (_kiSaKutu.HasValue) y = Math.Min(y, _kiSaKutu.Value.MinPoint.Y - 45.0); // statik projeden gelen aks balonlarının altına
            AppendEntity(tr, btr, MakeCenteredText(tr, db, LayerBaslik, 30.0, "%%u" + KiKatBasligi(katlar) + " " + ad + " (1/50)%%u",
                new Point3d(offsetX + (ext.Xmin + ext.Xmax) / 2.0, y, 0)));
            return y;
        }

        internal static string KiKatBasligi(string katAdi)
        {
            string s = (katAdi ?? "").Trim().ToUpper(CultureInfo.GetCultureInfo("tr-TR"));
            if (s.Length == 0) s = "KAT";
            if (!s.EndsWith("KAT", StringComparison.Ordinal) && !s.EndsWith("KATI", StringComparison.Ordinal)) s += " KAT";
            return s;
        }
    }
}
