// Core Console doğrulaması (ZF_TEST): yüklü Plan DLL'de (yansıma) Merdiven kademesi + RADYEILAVEZARF çizimi
// (ZarfPlanlariCiz) ya da eski DLL'de yalnız kademe. Katman sayıları, lejant/kutu yazıları, PNG.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using SD = System.Drawing;

public class RadyeZarfProbe
{
    const BindingFlags SP = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static string Dir => Environment.GetEnvironmentVariable("RL_DIR");
    static string Ad => Environment.GetEnvironmentVariable("RL_NAME");
    static void Log(string s) => File.AppendAllText(Path.Combine(Dir, Ad + ".txt"), s + Environment.NewLine);

    // OTODONATI (Yardımcı) 1/50 – 1/100: 2000×900 radye/mantar poligonu, OtoDonatiRunner.DrawForPolygon; yazı yükseklikleri, ölçü DIMSCALE.
    [CommandMethod("OD_TEST")]
    public static void OdTest()
    {
        try
        {
            var yard = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
            Log("Yardimci=" + yard.Location);
            var setT = yard.GetType("ST4Yardimci.OtoDonatiSettings", true);
            var tipT = yard.GetType("ST4Yardimci.OtoDonatiTip", true);
            setT.GetMethod("EnsureLoaded", SP).Invoke(null, null);
            bool mantar = Environment.GetEnvironmentVariable("OD_MANTAR") == "1";
            setT.GetProperty("Tip", SP).SetValue(null, Enum.ToObject(tipT, mantar ? 1 : 0));
            bool yuz = Environment.GetEnvironmentVariable("ZF_100") == "1";
            var p100 = setT.GetProperty("Olcek100", SP);
            if (p100 != null) p100.SetValue(null, yuz);
            Log("Tip=" + (mantar ? "mantar" : "radye") + " Olcek100=" + (p100 == null ? "yok" : yuz.ToString()));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            ObjectId pid;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var pl = new Polyline();
                pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(2000, 0), 0, 0, 0);
                pl.AddVertexAt(2, new Point2d(2000, 900), 0, 0, 0); pl.AddVertexAt(3, new Point2d(0, 900), 0, 0, 0);
                pl.Closed = true;
                pid = ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                tr.Commit();
            }
            var runT = yard.GetType("ST4Yardimci.OtoDonatiRunner", true);
            int n = (int)runT.GetMethod("DrawForPolygon", SP).Invoke(null, new object[] { doc, db, pid, new List<ObjectId>() });
            Log("Cubuk=" + n);
            if (Environment.GetEnvironmentVariable("OD_SEHPA") == "1")
            {
                long h0 = db.Handseed.Value;
                var sehT = yard.GetType("ST4Yardimci.OtoDonatiSehpa", true);
                object alan = sehT.GetMethod("ReadAlan", SP).Invoke(null, new object[] { doc, pid });
                var lst = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(alan.GetType()));
                lst.Add(alan);
                sehT.GetMethod("Draw", SP).Invoke(null, new object[] { doc, lst });
                var se = new Extents3d(); bool dolu = false;
                var stiller = new SortedDictionary<string, int>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                    {
                        if (id.Handle.Value < h0) continue;
                        var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                        try { var b = e.GeometricExtents; if (dolu) se.AddExtents(b); else { se = b; dolu = true; } } catch { }
                        string k = e is Dimension d ? string.Format(CI, "Sehpa olcu stil={0} dimscale={1:0.##} dimlfac={2:0.##} geom*lfac={3:0.#} metin={4}", ((DimStyleTableRecord)tr.GetObject(d.DimensionStyle, OpenMode.ForRead)).Name, d.Dimscale, d.Dimlfac, (d is RotatedDimension rd ? rd.XLine1Point.DistanceTo(rd.XLine2Point) : -1) * d.Dimlfac, d.DimensionText)
                            : e is DBText t ? string.Format(CI, "Sehpa yazi h={0:0.##}", t.Height) : null;
                        if (k != null) { stiller.TryGetValue(k, out int c); stiller[k] = c + 1; }
                    }
                    tr.Commit();
                }
                Log(string.Format(CI, "Sehpa kapsam {0:0},{1:0} - {2:0},{3:0} (en {4:0} boy {5:0})", se.MinPoint.X, se.MinPoint.Y, se.MaxPoint.X, se.MaxPoint.Y, se.MaxPoint.X - se.MinPoint.X, se.MaxPoint.Y - se.MinPoint.Y));
                foreach (var kv in stiller) Log(kv.Key + " x" + kv.Value);
            }
            var yazi = new SortedDictionary<string, int>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    string k = null;
                    if (e is DBText t) k = string.Format(CI, "DBText {0} h={1:0.##}", e.Layer, t.Height);
                    else if (e is Dimension d) k = string.Format(CI, "Olcu {0} stil={1} dimscale={2:0.##} dimtxt={3:0.##} olcu={4:0}", e.Layer,
                        ((DimStyleTableRecord)tr.GetObject(d.DimensionStyle, OpenMode.ForRead)).Name, d.Dimscale, d.Dimtxt, d.Measurement);
                    else k = e.GetType().Name + " " + e.Layer;
                    yazi.TryGetValue(k, out int c); yazi[k] = c + 1;
                }
                tr.Commit();
            }
            foreach (var kv in yazi) Log(kv.Key + " x" + kv.Value);
            Render(db, Path.Combine(Dir, Ad + "_od.png"), -150, -150, 2150, 1050, 2400);
            Log("COMPLETE");
        }
        catch (System.Exception ex)
        {
            Log("HATA " + (ex.InnerException ?? ex));
        }
    }

    // RADYEILAVE (Yardımcı) 1/50 – 1/100: TEMEL 2400×1400 + aks çizgileri, X ve Y ısı halkası → DrawRecorded (DrawForJob yolu).
    [CommandMethod("RI_TEST")]
    public static void RiTest()
    {
        try
        {
            var yard = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
            Log("Yardimci=" + yard.Location);
            var setT = yard.GetType("ST4Yardimci.RadyeTemelDonatiSettings", true);
            setT.GetMethod("EnsureLoaded", SP).Invoke(null, null);
            bool yuz = Environment.GetEnvironmentVariable("ZF_100") == "1";
            var p100 = setT.GetProperty("Olcek100", SP);
            if (p100 != null) p100.SetValue(null, yuz);
            Log("Olcek100=" + (p100 == null ? "yok" : yuz.ToString()));
            var pDz = setT.GetProperty("Duzenle", SP);
            if (pDz != null) pDz.SetValue(null, Environment.GetEnvironmentVariable("RI_DUZEN") == "1");
            Log("Duzenle=" + (pDz == null ? "yok" : pDz.GetValue(null).ToString()));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            using (doc.LockDocument())
            {
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
                    foreach (string ad in new[] { "TEMEL (BEYKENT)", "AKS CIZGISI (BEYKENT)" })
                        if (!lt.Has(ad)) { var r = new LayerTableRecord { Name = ad }; lt.Add(r); tr.AddNewlyCreatedDBObject(r, true); }
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    var pl = new Polyline { Layer = "TEMEL (BEYKENT)" };
                    pl.AddVertexAt(0, new Point2d(0, 0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(2400, 0), 0, 0, 0);
                    pl.AddVertexAt(2, new Point2d(2400, 1400), 0, 0, 0); pl.AddVertexAt(3, new Point2d(0, 1400), 0, 0, 0);
                    pl.Closed = true; ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    if (Environment.GetEnvironmentVariable("RI_HATIL") == "1")
                    {
                        // Y bandı (1400..1800) iki yanında düşey hatıl (30 cm) + ortada yatay kolon ismi yazısı (engel).
                        if (!lt.Has("TEMEL HATILI (BEYKENT)")) { var r2 = new LayerTableRecord { Name = "TEMEL HATILI (BEYKENT)" }; lt.Add(r2); tr.AddNewlyCreatedDBObject(r2, true); }
                        if (!lt.Has("KOLON ISMI (BEYKENT)")) { var r3 = new LayerTableRecord { Name = "KOLON ISMI (BEYKENT)" }; lt.Add(r3); tr.AddNewlyCreatedDBObject(r3, true); }
                        foreach (double hx in new[] { 1390.0, 1770 })
                        {
                            var h = new Polyline { Layer = "TEMEL HATILI (BEYKENT)" };
                            h.AddVertexAt(0, new Point2d(hx, 0), 0, 0, 0); h.AddVertexAt(1, new Point2d(hx + 30, 0), 0, 0, 0);
                            h.AddVertexAt(2, new Point2d(hx + 30, 1400), 0, 0, 0); h.AddVertexAt(3, new Point2d(hx, 1400), 0, 0, 0);
                            h.Closed = true; ms.AppendEntity(h); tr.AddNewlyCreatedDBObject(h, true);
                        }
                        foreach (double ty in new[] { 750.0 })
                        {
                            var tx = new DBText { Layer = "KOLON ISMI (BEYKENT)", TextString = "SB-143 (50/50)", Height = 20, Position = new Point3d(1540, ty, 0) };
                            ms.AppendEntity(tx); tr.AddNewlyCreatedDBObject(tx, true);
                        }
                    }
                    if (Environment.GetEnvironmentVariable("RI_CUKUR") == "1")
                    {
                        // Çukur: Y bandı (1400..1800) içinde x 1443..1703 → bant başına göre 43..303.
                        var cu = new Polyline { Layer = "TEMEL (BEYKENT)" };
                        cu.AddVertexAt(0, new Point2d(1443, 200), 0, 0, 0); cu.AddVertexAt(1, new Point2d(1703, 200), 0, 0, 0);
                        cu.AddVertexAt(2, new Point2d(1703, 700), 0, 0, 0); cu.AddVertexAt(3, new Point2d(1443, 700), 0, 0, 0);
                        cu.Closed = true; ms.AppendEntity(cu); tr.AddNewlyCreatedDBObject(cu, true);
                    }
                    foreach (double x in new[] { 300.0, 900, 1500, 2100 }) { var l = new Line(new Point3d(x, -200, 0), new Point3d(x, 1600, 0)) { Layer = "AKS CIZGISI (BEYKENT)" }; ms.AppendEntity(l); tr.AddNewlyCreatedDBObject(l, true); }
                    foreach (double y in new[] { 300.0, 1100 }) { var l = new Line(new Point3d(-200, y, 0), new Point3d(2600, y, 0)) { Layer = "AKS CIZGISI (BEYKENT)" }; ms.AppendEntity(l); tr.AddNewlyCreatedDBObject(l, true); }
                    tr.Commit();
                }
                var jobT = yard.GetType("ST4Yardimci.RadyeIlaveRunner+RecordedJob", true);
                var jobs = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(jobT));
                object Job(bool isY, double x0, double y0, double x1, double y1)
                {
                    object j = Activator.CreateInstance(jobT, true);
                    var ring = new List<Point2d> { new Point2d(x0, y0), new Point2d(x1, y0), new Point2d(x1, y1), new Point2d(x0, y1), new Point2d(x0, y0) };
                    const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
                    jobT.GetField("Ring", I).SetValue(j, ring); jobT.GetField("IsY", I).SetValue(j, isY);
                    jobT.GetField("Upper", I).SetValue(j, false); jobT.GetField("Diameter", I).SetValue(j, 16); jobT.GetField("Spacing", I).SetValue(j, 20);
                    return j;
                }
                jobs.Add(Job(false, 500, 500, 1300, 900));
                jobs.Add(Job(true, 1400, 400, 1800, 1000));
                int n = (int)yard.GetType("ST4Yardimci.RadyeIlaveRunner", true).GetMethod("DrawRecorded", SP).Invoke(null, new object[] { doc, db, jobs });
                Log("Bant=" + n);
            }
            var say = new SortedDictionary<string, int>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    string k = e is DBText t ? string.Format(CI, "DBText {0} h={1:0.##} {2}", e.Layer, t.Height, e.Layer.StartsWith("DONATI YAZISI") ? t.TextString : "")
                        : e is Dimension d ? string.Format(CI, "Olcu {0} stil={1} dimscale={2:0.##} metin={3} olcu={4:0.#}", e.Layer, ((DimStyleTableRecord)tr.GetObject(d.DimensionStyle, OpenMode.ForRead)).Name, d.Dimscale, d.DimensionText, d.Measurement)
                        : e is Polyline p && p.ConstantWidth > 0 ? string.Format(CI, "Halka {0} w={1:0.##}", e.Layer, p.ConstantWidth)
                        : e is Polyline pd && e.Layer.StartsWith("DONATI (") ? string.Format(CI, "Donati x {0:0}..{1:0} y {2:0}..{3:0}", pd.GeometricExtents.MinPoint.X, pd.GeometricExtents.MaxPoint.X, pd.GeometricExtents.MinPoint.Y, pd.GeometricExtents.MaxPoint.Y)
                        : e.GetType().Name + " " + e.Layer;
                    say.TryGetValue(k, out int c); say[k] = c + 1;
                }
                tr.Commit();
            }
            foreach (var kv in say) Log(kv.Key + " x" + kv.Value);
            Render(db, Path.Combine(Dir, Ad + "_ri.png"), -300, -300, 2700, 1700, 2400);
            Log("COMPLETE");
        }
        catch (System.Exception ex)
        {
            Log("HATA " + (ex.InnerException ?? ex));
        }
    }

    // TEMELCEKURUPLAN okuma: Plan DrawFoundationPlanWithSections (1 kopya, ZF_100 → 1/100) + Yardımcı PlanOkuOzet
    // (TEMEL katmanındaki her büyük kapalı poligon dış sınır adayı olarak denenir).
    [CommandMethod("TC_TEST")]
    public static void TcTest()
    {
        try
        {
            var plan = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            var yard = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
            Log("Plan=" + plan.Location); Log("Yardimci=" + yard.Location);
            plan.GetTypes().First(t => t.Name == "CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", SP)?.Invoke(null, null);
            string st4 = Environment.GetEnvironmentVariable("RL_ST4");
            bool yuz = Environment.GetEnvironmentVariable("ZF_100") == "1";
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            string dwgIn = Environment.GetEnvironmentVariable("TC_DWG");
            if (string.IsNullOrEmpty(dwgIn))
            {
                var parserT = plan.GetType("ST4AksCizCSharp.St4Parser", true);
                object model = parserT.GetMethod("Parse").Invoke(Activator.CreateInstance(parserT), new object[] { st4 });
                plan.GetTypes().FirstOrDefault(t => t.Name == "GprYapiAksLabels")?.GetMethod("TryMergeFromGprBesideSt4", SP)?.Invoke(null, new[] { st4, model });
                var mgrT = plan.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
                var layT = plan.GetType("ST4PlanIdCiz.PlanIdDrawingManager+TemelPlanCopyLayout", true);
                var scaleT = plan.GetType("ST4PlanIdCiz.TemelFoundationPlanScale", true);
                object mgr = Activator.CreateInstance(mgrT, model);
                var copies = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(layT));
                var draw = mgrT.GetMethods().First(m => m.Name == "DrawFoundationPlanWithSections" && m.GetParameters().Length == 8);
                using (doc.LockDocument())
                    draw.Invoke(mgr, new object[] { db, doc.Editor, Point3d.Origin, st4, Enum.ToObject(scaleT, yuz ? 2 : 1), 1, copies, null });
                db.SaveAs(Path.Combine(Dir, Ad + "_plan.dwg"), DwgVersion.Current);
            }
            var adaylar = new List<(ObjectId id, double alan)>();
            var kotlar = new List<string>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e is Polyline pl && pl.Closed && e.Layer == "TEMEL (BEYKENT)" && pl.Area > 50000) adaylar.Add((id, pl.Area));
                    if (e is DBText t && e.Layer == "KOT YAZI (BEYKENT)") kotlar.Add(string.Format(CI, "{0}@{1:0},{2:0} h{3:0.#}", t.TextString, t.Position.X, t.Position.Y, t.Height));
                    if (!string.IsNullOrEmpty(dwgIn) && e is Polyline tp && tp.Closed && e.Layer == "TEMEL (BEYKENT)")
                    {
                        var ex = tp.GeometricExtents;
                        Log(string.Format(CI, "  TEMEL pl alan {0:0} {1:0},{2:0}-{3:0},{4:0} n{5}", tp.Area, ex.MinPoint.X, ex.MinPoint.Y, ex.MaxPoint.X, ex.MaxPoint.Y, tp.NumberOfVertices));
                    }
                    if (!string.IsNullOrEmpty(dwgIn) && e is DBText kt && (e.Layer.Contains("KESIT") || e.Layer.Contains("TEMEL ISMI") || e.Layer.Contains("HATIL")))
                        Log(string.Format(CI, "  yazi [{0}] '{1}' @{2:0},{3:0} h{4:0.#}", e.Layer, kt.TextString, kt.AlignmentPoint.X, kt.AlignmentPoint.Y, kt.Height));
                }
                tr.Commit();
            }
            Log("TEMEL poligon adayi=" + adaylar.Count + " KOT yazisi=" + kotlar.Count);
            foreach (string k in kotlar.Take(1000)) Log("  kot " + k);
            var runT = yard.GetType("ST4Yardimci.TemelCekuruRunner", true);
            var oku = runT.GetMethod("PlanOkuOzet", SP);
            using (doc.LockDocument())
                foreach (var a in adaylar.OrderByDescending(a => a.alan).Take(4))
                {
                    var satirlar = (List<string>)oku.Invoke(null, new object[] { doc, a.id });
                    Log(string.Format(CI, "Dis aday alan {0:0}:", a.alan));
                    foreach (string s in satirlar) Log("  " + s);
                }
            string crop = Environment.GetEnvironmentVariable("ZF_CROP");
            if (!string.IsNullOrEmpty(crop)) { var c = crop.Split(',').Select(v => double.Parse(v, CI)).ToArray(); Render(db, Path.Combine(Dir, Ad + "_kesit.png"), c[0], c[1], c[2], c[3], 2400); }
            Log("COMPLETE");
        }
        catch (System.Exception ex)
        {
            Log("HATA " + (ex.InnerException ?? ex));
        }
    }

    // TEMELCEKURUPLAN uçtan uca (istemsiz): açık DWG'de TP_DIS="minX,minY" dış TEMEL poligonu, TP_YER="x,y" yerleşim;
    // RunFromPlan(id, yer) + BaPaftaOlcek.Uygula(..., PlanSembolleri). Yeni yazılar ve PNG'ler.
    [CommandMethod("TP_TEST")]
    public static void TpTest()
    {
        try
        {
            var yard = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
            Log("Yardimci=" + yard.Location);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var dis = Environment.GetEnvironmentVariable("TP_DIS").Split(',').Select(v => double.Parse(v, CI)).ToArray();
            var yer = Environment.GetEnvironmentVariable("TP_YER").Split(',').Select(v => double.Parse(v, CI)).ToArray();
            ObjectId outer = ObjectId.Null;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                    if (tr.GetObject(id, OpenMode.ForRead) is Polyline pl && pl.Closed && pl.Layer == "TEMEL (BEYKENT)" && pl.Area > 1e6)
                    {
                        var e = pl.GeometricExtents;
                        if (Math.Abs(e.MinPoint.X - dis[0]) < 2 && Math.Abs(e.MinPoint.Y - dis[1]) < 2) outer = id;
                    }
                tr.Commit();
            }
            Log("Dis poligon=" + !outer.IsNull);
            string kd = Environment.GetEnvironmentVariable("TP_KOTDEGIS");
            if (!string.IsNullOrEmpty(kd))
            {
                var map = kd.Split(';').Select(s => s.Split('=')).ToDictionary(a => a[0], a => a[1]);
                int deg = 0;
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                        if (tr.GetObject(id, OpenMode.ForRead) is DBText t && t.Layer == "KOT YAZI (BEYKENT)" && map.TryGetValue(t.TextString, out string yeni))
                        { t.UpgradeOpen(); t.TextString = yeni; deg++; }
                    tr.Commit();
                }
                Log("Kot degisti=" + deg);
            }
            var runT = yard.GetType("ST4Yardimci.TemelCekuruRunner", true);
            foreach (string s in (List<string>)runT.GetMethod("PlanOkuOzet", SP).Invoke(null, new object[] { doc, outer })) Log("  " + s);
            long h0 = db.Handseed.Value;
            var run = runT.GetMethods(SP).First(m => m.Name == "RunFromPlan" && m.GetParameters().Length == 2);
            run.Invoke(null, new object[] { (ObjectId?)outer, (Point3d?)new Point3d(yer[0], yer[1], 0) });
            var semb = (IEnumerable)runT.GetField("PlanSembolleri", SP).GetValue(null);
            var haric = new List<ObjectId>(); foreach (object o in semb) haric.Add((ObjectId)o);
            Log("Plan sembol nesnesi=" + haric.Count);
            var paftaT = yard.GetType("ST4Yardimci.BaPaftaOlcek", true);
            paftaT.GetMethods(SP).First(m => m.Name == "Uygula" && m.GetParameters().Length == 5)
                .Invoke(null, new object[] { "temelcekuru", doc, h0, true, haric });
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var hs = new HashSet<ObjectId>(haric);
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                {
                    if (id.Handle.Value < h0) continue;
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (e is DBText t && (hs.Contains(id) || e.Layer.Contains("KOT")))
                        Log(string.Format(CI, "  {0} [{1}] '{2}' @{3:0},{4:0} h{5:0.#}", hs.Contains(id) ? "SEMBOL" : "DETAY", e.Layer, t.TextString, t.AlignmentPoint.X, t.AlignmentPoint.Y, t.Height));
                }
                tr.Commit();
            }
            string crop = Environment.GetEnvironmentVariable("ZF_CROP");
            if (!string.IsNullOrEmpty(crop)) { var c = crop.Split(',').Select(v => double.Parse(v, CI)).ToArray(); Render(db, Path.Combine(Dir, Ad + "_plan.png"), c[0], c[1], c[2], c[3], 2400); }
            string dump = Environment.GetEnvironmentVariable("TP_DUMP");
            if (!string.IsNullOrEmpty(dump))
            {
                var r = dump.Split(',').Select(v => double.Parse(v, CI)).ToArray();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || !pl.Layer.Contains("DONATI")) continue;
                        var e = pl.GeometricExtents;
                        if (e.MaxPoint.X < r[0] || e.MinPoint.X > r[2] || e.MaxPoint.Y < r[1] || e.MinPoint.Y > r[3]) continue;
                        string w; try { w = pl.ConstantWidth.ToString("0.#", CI); } catch { w = "v"; }
                        Log("  PL [" + pl.Layer + "] w" + w + " " + string.Join(" ", Enumerable.Range(0, pl.NumberOfVertices).Select(i => { var q = pl.GetPoint2dAt(i); return q.X.ToString("0", CI) + "," + q.Y.ToString("0", CI); })));
                    }
                    tr.Commit();
                }
            }
            string crop2 = Environment.GetEnvironmentVariable("ZF_CROP2");
            if (!string.IsNullOrEmpty(crop2)) { var c = crop2.Split(',').Select(v => double.Parse(v, CI)).ToArray(); Render(db, Path.Combine(Dir, Ad + "_detay.png"), c[0], c[1], c[2], c[3], 2400); }
            db.SaveAs(Path.Combine(Dir, Ad + ".dwg"), DwgVersion.Current);
            Log("COMPLETE");
        }
        catch (System.Exception ex)
        {
            Log("HATA " + (ex.InnerException ?? ex));
        }
    }

    // DONATIMETRAJ şablon tablosu (InsertPlain → PlaceCloned) + mevcut BETONKALIP çıktısı: yeni nesnelerin kapsamı ve yazı yükseklikleri.
    [CommandMethod("MT_TEST")]
    public static void MtTest()
    {
        try
        {
            var yard = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            Ozet(db, 0, "BETONKALIP (önceki komut)");
            long h0 = db.Handseed.Value;
            var runT = yard.GetType("ST4Yardimci.DonatiMetrajRunner", true);
            string path = (string)runT.GetMethod("EnsureTempDwg", SP).Invoke(null, null);
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                int n = (int)runT.GetMethod("InsertPlain", SP).Invoke(null, new object[] { tr, db, path, new Point3d(10000, 5000, 0), true });
                Log("InsertPlain nesne=" + n);
                tr.Commit();
            }
            Ozet(db, h0, "DONATIMETRAJ tablo (sol üst 10000,5000)");
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("HATA " + (ex.InnerException ?? ex)); }
    }

    static void Ozet(Database db, long h0, string ad)
    {
        var ext = new Extents3d(); bool dolu = false;
        var hs = new SortedDictionary<string, int>();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                if (id.Handle.Value < h0) continue;
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (h0 > 0 && e.GeometricExtents.MinPoint.X < 9000) continue;
                if (h0 == 0 && e.GeometricExtents.MinPoint.X >= 9000) continue;
                try { var b = e.GeometricExtents; if (dolu) ext.AddExtents(b); else { ext = b; dolu = true; } } catch { }
                if (e is DBText t) { string k = "h" + t.Height.ToString("0.#", CI); hs.TryGetValue(k, out int c); hs[k] = c + 1; }
            }
            tr.Commit();
        }
        Log(string.Format(CI, "{0}: kapsam {1:0},{2:0} - {3:0},{4:0} (en {5:0}, boy {6:0}); yazilar {7}", ad,
            ext.MinPoint.X, ext.MinPoint.Y, ext.MaxPoint.X, ext.MaxPoint.Y, ext.MaxPoint.X - ext.MinPoint.X, ext.MaxPoint.Y - ext.MinPoint.Y,
            string.Join(" ", hs.Select(kv => kv.Key + "×" + kv.Value))));
    }

    [CommandMethod("ZF_TEST")]
    public static void Test()
    {
        try
        {
            var plan = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + plan.Location);
            string st4 = Environment.GetEnvironmentVariable("RL_ST4");
            var cmdT = plan.GetType("ST4PlanIdCiz.TemelIlaveDenemeCommands", true);
            // ZF_AKILLI: 1 = akıllı zarf, kademe/boy = yalnız o kısım.
            string ak = Environment.GetEnvironmentVariable("ZF_AKILLI");
            var akF = cmdT.GetField("AkilliZarf", SP);
            if (akF != null)
            {
                akF.SetValue(null, !string.IsNullOrEmpty(ak) && ak != "0");
                cmdT.GetField("AkilliDeneme", SP).SetValue(null, ak == "1" || ak == "0" ? null : ak);
                Log("AkilliZarf=" + akF.GetValue(null) + " deneme=" + ak);
            }
            // Kademe: yeni Merdiven(st4, genel), eski Merdiven(st4).
            var mer = cmdT.GetMethod("Merdiven", SP);
            object genel = null;
            {
                var encT = plan.GetTypes().First(t => t.Name == "WindowsAnsiEncodings");
                var ayirT = plan.GetTypes().First(t => t.Name == "GprRadyeAyir");
                encT.GetMethod("EnsureRegistered", SP).Invoke(null, null);
                var lines = (string[])encT.GetMethod("ReadAllLines", SP, null, new[] { typeof(string) }, null).Invoke(null, new object[] { Path.ChangeExtension(st4, ".GPR") });
                var a3 = new object[] { lines, null, null };
                ayirT.GetMethod("TryReadGenel", SP).Invoke(null, a3);
                genel = a3[1];
            }
            var np = mer.GetParameters().Length; var adimlar = (IEnumerable)(np == 3 ? mer.Invoke(null, new[] { st4, genel, null }) : np == 2 ? mer.Invoke(null, new[] { st4, genel }) : mer.Invoke(null, new object[] { st4 }));
            var yazilar = new List<string>();
            foreach (var a in adimlar) yazilar.Add((string)a.GetType().GetField("Yazi").GetValue(a));
            Log("Kademe: " + string.Join(" ", yazilar));
            var ciz = cmdT.GetMethod("ZarfPlanlariCiz", SP);
            if (ciz == null) { Log("ZarfPlanlariCiz yok (eski DLL)"); Log("COMPLETE"); return; }
            plan.GetTypes().First(t => t.Name == "CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", SP)?.Invoke(null, null);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            bool yuz = Environment.GetEnvironmentVariable("ZF_100") == "1";
            using (doc.LockDocument())
            {
                bool ok = (bool)ciz.Invoke(null, new object[] { db, doc.Editor, st4, Point3d.Origin, yuz, "ZF_TEST" });
                Log("ZarfPlanlariCiz=" + ok + " yuz=" + yuz);
            }
            var say = new SortedDictionary<string, int>();
            var metin = new SortedDictionary<string, int>();
            int hatch = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!e.Layer.StartsWith("TEMEL ILAVE")) continue;
                    say.TryGetValue(e.Layer, out int c); say[e.Layer] = c + 1;
                    if (e is Hatch) hatch++;
                    if (e is DBText t) { string k = e.Layer.Replace(" (BEYKENT)", "") + " | " + t.TextString; metin.TryGetValue(k, out int m); metin[k] = m + 1; }
                }
                tr.Commit();
            }
            foreach (var kv in say) Log("Katman " + kv.Key + ": " + kv.Value);
            Log("ILAVE katmanlarinda tarama: " + hatch);
            foreach (var kv in metin) Log("Yazi " + kv.Key + " x" + kv.Value);
            db.SaveAs(Path.Combine(Dir, Ad + ".dwg"), DwgVersion.Current);
            var ext = new Extents3d();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                bool dolu = false;
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                    try { var b = ((Entity)tr.GetObject(id, OpenMode.ForRead)).GeometricExtents; if (dolu) ext.AddExtents(b); else { ext = b; dolu = true; } } catch { }
                tr.Commit();
            }
            Log(string.Format(CI, "Kapsam {0:0},{1:0} - {2:0},{3:0}", ext.MinPoint.X, ext.MinPoint.Y, ext.MaxPoint.X, ext.MaxPoint.Y));
            Render(db, Path.Combine(Dir, Ad + "_tum.png"), ext.MinPoint.X - 200, ext.MinPoint.Y - 200, ext.MaxPoint.X + 200, ext.MaxPoint.Y + 200, 3000);
            string crop = Environment.GetEnvironmentVariable("ZF_CROP");
            if (!string.IsNullOrEmpty(crop))
            {
                var c = crop.Split(',').Select(v => double.Parse(v, CI)).ToArray();
                Render(db, Path.Combine(Dir, Ad + "_kesit.png"), c[0], c[1], c[2], c[3], 2400);
            }
            Log("COMPLETE");
        }
        catch (System.Exception ex)
        {
            Log("HATA " + (ex.InnerException ?? ex));
        }
    }

    static void Render(Database db, string png, double x0, double y0, double x1, double y1, double px)
    {

        double k = px / (x1 - x0);
        int W = (int)px, H = Math.Max(10, (int)((y1 - y0) * k));
        using (var tr = db.TransactionManager.StartTransaction())
        using (var bmp = new SD.Bitmap(W, H))
        using (var g = SD.Graphics.FromImage(bmp))
        {
            g.Clear(SD.Color.FromArgb(33, 40, 48));
            g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            SD.Color C(Entity e)
            {
                short aci = e.Color.IsByLayer && lt.Has(e.Layer) ? ((LayerTableRecord)tr.GetObject(lt[e.Layer], OpenMode.ForRead)).Color.ColorIndex : e.Color.ColorIndex;
                int rgb = Autodesk.AutoCAD.Colors.EntityColor.LookUpRgb((byte)Math.Max(1, Math.Min(255, (int)aci)));
                return SD.Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            }
            SD.PointF P(double x, double y) => new SD.PointF((float)((x - x0) * k), (float)((y1 - y) * k));
            void Ciz(Entity e, int derin)
            {
                using (var pen = new SD.Pen(C(e), 1.2f))
                {
                    if (e is Line l) g.DrawLine(pen, P(l.StartPoint.X, l.StartPoint.Y), P(l.EndPoint.X, l.EndPoint.Y));
                    else if (e is Polyline pl && pl.NumberOfVertices > 1)
                    {
                        var pts = Enumerable.Range(0, pl.NumberOfVertices).Select(i => pl.GetPoint2dAt(i)).Select(q => P(q.X, q.Y)).ToList();
                        if (pl.Closed) pts.Add(pts[0]);
                        g.DrawLines(pen, pts.ToArray());
                    }
                    else if (e is Circle c)
                    {
                        var a = P(c.Center.X - c.Radius, c.Center.Y + c.Radius);
                        g.DrawEllipse(pen, a.X, a.Y, (float)(2 * c.Radius * k), (float)(2 * c.Radius * k));
                    }
                    else if (e is DBText t)
                    {
                        var q = t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase ? t.Position : t.AlignmentPoint;
                        using (var f = new SD.Font("Arial", (float)Math.Max(6, t.Height * k * 1.2), SD.GraphicsUnit.Pixel))
                        using (var br = new SD.SolidBrush(C(e)))
                        using (var sf = new SD.StringFormat
                        {
                            Alignment = t.HorizontalMode == TextHorizontalMode.TextCenter ? SD.StringAlignment.Center
                                : t.HorizontalMode == TextHorizontalMode.TextRight ? SD.StringAlignment.Far : SD.StringAlignment.Near,
                            LineAlignment = SD.StringAlignment.Far
                        })
                            g.DrawString(t.TextString, f, br, P(q.X, q.Y), sf);
                    }
                    else if (e is Hatch h)
                    {
                        using (var fb = new SD.SolidBrush(SD.Color.FromArgb(150, C(e))))
                            for (int li = 0; li < h.NumberOfLoops; li++)
                            {
                                var lp = h.GetLoopAt(li);
                                if (!lp.IsPolyline) continue;
                                var pts = lp.Polyline.Cast<BulgeVertex>().Select(v => P(v.Vertex.X, v.Vertex.Y)).ToArray();
                                if (pts.Length > 2) g.FillPolygon(fb, pts);
                            }
                    }
                    else if (e is BlockReference br2 && derin < 3)
                    {
                        var col = new DBObjectCollection();
                        try { br2.Explode(col); } catch { }
                        foreach (DBObject o in col) { if (o is Entity ce) Ciz(ce, derin + 1); o.Dispose(); }
                    }
                }
            }
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                try
                {
                    var b = e.GeometricExtents;
                    if (b.MaxPoint.X < x0 || b.MinPoint.X > x1 || b.MaxPoint.Y < y0 || b.MinPoint.Y > y1) continue;
                }
                catch { continue; }
                Ciz(e, 0);
            }
            bmp.Save(png, SD.Imaging.ImageFormat.Png);
            tr.Commit();
        }
}
    [CommandMethod("ZF_ASMAX")]
    public static void ZfAsMax()
    {
        try
        {
            string st4 = Environment.GetEnvironmentVariable("RL_ST4");
            var plan = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            var ayirT = plan.GetTypes().First(t => t.Name == "GprRadyeAyir");
            var encT = plan.GetTypes().First(t => t.Name == "WindowsAnsiEncodings");
            encT.GetMethod("EnsureRegistered", SP).Invoke(null, null);
            string gpr = Path.ChangeExtension(st4, ".GPR");
            var lines = (string[])encT.GetMethod("ReadAllLines", SP, null, new[] { typeof(string) }, null).Invoke(null, new object[] { gpr });
            var a3 = new object[] { lines, null, null };
            ayirT.GetMethod("TryReadGenel", SP).Invoke(null, a3);
            object g = a3[1];
            var a4 = new object[] { lines, null, null };
            ayirT.GetMethod("TryReadMesh", SP).Invoke(null, a4);
            var nodes = ((IEnumerable)a4[1]).Cast<object>().ToList();
            foreach (string f in new[] { "AsXUst", "AsXAlt", "AsYUst", "AsYAlt" })
            {
                double sinir = (double)g.GetType().GetField(f).GetValue(g);
                Log(f + " genel=" + sinir.ToString("0.00", CI) + " dugum=" + nodes.Count);
                foreach (var n in nodes.OrderByDescending(n => (double)n.GetType().GetField(f).GetValue(n)).Take(8))
                {
                    var t = n.GetType();
                    double v = (double)t.GetField(f).GetValue(n);
                    Log(string.Format(CI, "  No={0} X={1:0.00} Y={2:0.00} As={3:0.00} ilave={4:0.00}", t.GetField("No").GetValue(n), t.GetField("X").GetValue(n), t.GetField("Y").GetValue(n), v, v - sinir));
                }
            }
        }
        catch (System.Exception ex) { Log("HATA " + ex); }
        Log("COMPLETE");
    }
}
