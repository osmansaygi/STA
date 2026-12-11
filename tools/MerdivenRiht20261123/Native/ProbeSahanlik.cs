using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// U merdiven: yatay sahanlık (B-B) kesiti — kesit hattı doğrultusunda perde-perde 360 cm beklenir.
public class MerdivenSahanlikProbe
{
    static string result;
    static void Log(string s) { File.AppendAllText(result, s + Environment.NewLine); }
    const BindingFlags SP = BindingFlags.NonPublic | BindingFlags.Static;
    static void Add(Transaction tr, BlockTableRecord ms, Entity e, string layer)
    { e.SetDatabaseDefaults(); e.Layer = layer; ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
    static void Lyr(Transaction tr, Database db, string n)
    {
        var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (lt.Has(n)) return; lt.UpgradeOpen();
        var r = new LayerTableRecord { Name = n }; lt.Add(r); tr.AddNewlyCreatedDBObject(r, true);
    }
    static Polyline Pl(bool closed, params double[] xy)
    {
        var p = new Polyline();
        for (int i = 0; i < xy.Length / 2; i++) p.AddVertexAt(i, new Point2d(xy[2 * i], xy[2 * i + 1]), 0, 0, 0);
        p.Closed = closed; return p;
    }
    static Polyline Rect(double x0, double y0, double x1, double y1) => Pl(true, x0, y0, x1, y0, x1, y1, x0, y1);

    [CommandMethod("MERSAH_PROBE")]
    public static void Run()
    {
        result = Environment.GetEnvironmentVariable("MK_RESULT");
        try { RunCore(); } catch (System.Exception ex) { Log("FAIL exception " + ex); }
    }

    static void RunCore()
    {
        var asm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
        Log("Yardimci=" + asm.Location);
        var R = asm.GetType("ST4Yardimci.MerdivenRunner", true);
        var S = asm.GetType("ST4Yardimci.MerdivenSettings", true);
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        var ids = new List<ObjectId>();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            foreach (var n in new[] { "MERDIVEN YAZI (BEYKENT)", "MERDIVEN (BEYKENT)", "PERDE (BEYKENT)" }) Lyr(tr, db, n);
            var before = new HashSet<ObjectId>(); foreach (ObjectId id in ms) before.Add(id);
            Add(tr, ms, Pl(false, 60, -100, 60, 360, 300, 360, 300, -100), "MERDIVEN YAZI (BEYKENT)");
            Add(tr, ms, new Circle(new Point3d(60, -100, 0), Vector3d.ZAxis, 5), "MERDIVEN YAZI (BEYKENT)");
            Add(tr, ms, Pl(true, 295, -95, 305, -95, 300, -105), "MERDIVEN YAZI (BEYKENT)");
            for (int i = 0; i < 10; i++) Add(tr, ms, new Line(new Point3d(0, 30 * i, 0), new Point3d(120, 30 * i, 0)), "MERDIVEN (BEYKENT)");
            for (int i = 0; i < 10; i++) Add(tr, ms, new Line(new Point3d(240, 270 - 30 * i, 0), new Point3d(360, 270 - 30 * i, 0)), "MERDIVEN (BEYKENT)");
            Add(tr, ms, Rect(-25, 300, 0, 420), "PERDE (BEYKENT)");      // sol perde
            Add(tr, ms, Rect(360, 300, 385, 420), "PERDE (BEYKENT)");    // sağ perde
            Add(tr, ms, Rect(-25, 420, 385, 445), "PERDE (BEYKENT)");    // arka perde
            Add(tr, ms, Rect(150, 250, 210, 275), "PERDE (BEYKENT)");    // göz perdesi
            foreach (ObjectId id in ms) if (!before.Contains(id)) ids.Add(id);
            tr.Commit();
        }
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var bArgs = new object[] { tr, ids.ToArray(), null, null, null, null };
            bool ok = (bool)R.GetMethod("TryBuildOrientedPath", SP).Invoke(null, bArgs);
            Log("TryBuildOrientedPath=" + ok + " err=" + bArgs[5]);
            if (!ok) { tr.Commit(); return; }
            var path = bArgs[2]; var rihtSegs = bArgs[3]; var supports = (IList)bArgs[4];
            Log("supports=" + supports.Count);
            foreach (var fi in R.GetFields(SP).Where(f => f.IsLiteral && f.FieldType == typeof(string) && f.Name.StartsWith("Layer")))
                Lyr(tr, db, (string)fi.GetRawConstantValue());
            S.GetMethod("EnsureLoaded").Invoke(null, null);
            S.GetProperty("TemelVar").SetValue(null, false);
            var hits = R.GetMethod("CollectHitsAlongPath", SP).Invoke(null, new[] { path, rihtSegs });
            R.GetMethod("EnsureEndpointRihtNumbers", SP).Invoke(null, new[] { path, hits });
            var groups = (IList)R.GetMethod("BuildCikisHattiGroups", SP).Invoke(null, new[] { path });
            Log("gruplar=" + groups.Count + " rihtlar=" + ((IList)hits).Count);
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            var before = new HashSet<ObjectId>(); foreach (ObjectId id in ms) before.Add(id);
            var sectionIds = new List<HashSet<ObjectId>>();
            int drawn = (int)R.GetMethod("DrawKesitlerForGroups", SP).Invoke(null, new object[] {
                tr, db, new Point3d(5000, 0, 0), path, hits, groups, supports, rihtSegs,
                30.0, 15.0, 15.0, sectionIds, before });
            Log("kesit=" + drawn);
            for (int k = 0; k < sectionIds.Count; k++)
            {
                var dims = new List<double>(); var txt = new List<string>();
                double xMin = double.MaxValue, xMax = double.MinValue;
                foreach (var id in sectionIds[k])
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead);
                    if (ent is Dimension d) dims.Add(Math.Round(d.Measurement / 2.0, 1));
                    if (ent is DBText t && t.TextString.Contains("KES")) txt.Add(t.TextString);
                    if (ent is Curve c && c.Layer.IndexOf("KESIT", StringComparison.OrdinalIgnoreCase) >= 0)
                    { var e = c.GeometricExtents; xMin = Math.Min(xMin, e.MinPoint.X); xMax = Math.Max(xMax, e.MaxPoint.X); }
                }
                dims.Sort();
                Log("kesit[" + k + "] " + string.Join(",", txt) + " olculer(cm)=" + string.Join(" ", dims)
                    + " genislik(cm)=" + Math.Round((xMax - xMin) / 2.0, 1));
            }
            tr.Commit();
        }
        Log("COMPLETE");
    }
}
