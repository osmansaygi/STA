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

// MERDIVEN plan 1/25 rıht numarası başlangıç değeri probu (23.11.2026).
public class MerdivenRihtProbe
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
    static Polyline Pl(params double[] xy)
    {
        var p = new Polyline();
        for (int i = 0; i < xy.Length / 2; i++) p.AddVertexAt(i, new Point2d(xy[2 * i], xy[2 * i + 1]), 0, 0, 0);
        return p;
    }

    [CommandMethod("MERRIHT_PROBE")]
    public static void Run()
    {
        result = Environment.GetEnvironmentVariable("MK_RESULT");
        try { RunCore(); } catch (System.Exception ex) { Log("FAIL exception " + ex); }
    }

    static void RunCore()
    {
        var asm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
        Log("Yardimci=" + asm.GetName().Name + " " + asm.Location);
        var R = asm.GetType("ST4Yardimci.MerdivenRunner", true);
        var S = asm.GetType("ST4Yardimci.MerdivenSettings", true);
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        var ids = new List<ObjectId>();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
            foreach (var n in new[] { "MERDIVEN YAZI (BEYKENT)", "MERDIVEN (BEYKENT)" }) Lyr(tr, db, n);
            var before = new HashSet<ObjectId>(); foreach (ObjectId id in ms) before.Add(id);
            Add(tr, ms, Pl(60, -100, 60, 380), "MERDIVEN YAZI (BEYKENT)");
            Add(tr, ms, new Circle(new Point3d(60, -100, 0), Vector3d.ZAxis, 5), "MERDIVEN YAZI (BEYKENT)");
            var tri = Pl(55, 375, 65, 375, 60, 385); tri.Closed = true; Add(tr, ms, tri, "MERDIVEN YAZI (BEYKENT)");
            for (int i = 0; i < 10; i++) Add(tr, ms, new Line(new Point3d(0, 30 * i, 0), new Point3d(120, 30 * i, 0)), "MERDIVEN (BEYKENT)");
            foreach (ObjectId id in ms) if (!before.Contains(id)) ids.Add(id);
            tr.Commit();
        }
        S.GetMethod("EnsureLoaded").Invoke(null, null);
        Log("ini_RihtBaslangicNo=" + S.GetProperty("RihtBaslangicNo").GetValue(null));
        foreach (int bas in new[] { 1, 7, 0 })
        {
            S.GetProperty("RihtBaslangicNo").SetValue(null, bas);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bArgs = new object[] { tr, ids.ToArray(), null, null, null, null };
                bool ok = (bool)R.GetMethod("TryBuildOrientedPath", SP).Invoke(null, bArgs);
                if (!ok) { Log("TryBuildOrientedPath=False err=" + bArgs[5]); tr.Commit(); return; }
                var path = bArgs[2]; var rihtSegs = bArgs[3];
                var hits = R.GetMethod("CollectHitsAlongPath", SP).Invoke(null, new[] { path, rihtSegs });
                R.GetMethod("EnsureEndpointRihtNumbers", SP).Invoke(null, new[] { path, hits });
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var before = new HashSet<ObjectId>(); foreach (ObjectId id in ms) before.Add(id);
                R.GetMethod("AnnotatePlan125RihtNos", SP).Invoke(null, new object[] { tr, db, path, hits, Matrix3d.Identity });
                var nums = new List<(double y, string s)>();
                foreach (ObjectId id in ms)
                {
                    if (before.Contains(id)) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is DBText t) nums.Add((t.AlignmentPoint.Y, t.TextString));
                }
                Log("bas=" + bas + " adet=" + ((IList)hits).Count + " numaralar=" + string.Join(" ", nums.OrderBy(n => n.y).Select(n => n.s)));
                tr.Abort();
            }
        }
        S.GetProperty("RihtBaslangicNo").SetValue(null, 12);
        S.GetMethod("Save").Invoke(null, null);
        var ini = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ST4_Yardimci", "merdiven.ini");
        Log("ini_satir=" + (File.Exists(ini) ? File.ReadAllLines(ini).FirstOrDefault(l => l.StartsWith("RihtBaslangicNo")) : "ini yok " + ini));
        Log("COMPLETE");
    }
}
