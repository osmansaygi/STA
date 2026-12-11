using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices; using Autodesk.AutoCAD.DatabaseServices; using Autodesk.AutoCAD.Geometry; using Autodesk.AutoCAD.Runtime;
[assembly: CommandClass(typeof(SasProbe))]
public class SasProbe {
  [CommandMethod("SASPROBE")]
  public void Run() {
    var doc = Application.DocumentManager.MdiActiveDocument; var db = doc.Database;
    var asm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name.StartsWith("ST4_Yardimci_2027"));
    var m = asm.GetType("ST4Yardimci.OtoDonatiRunner").GetMethod("DrawForPolygon", BindingFlags.NonPublic | BindingFlags.Static);
    var outp = Environment.GetEnvironmentVariable("SAS_OUT");
    var w = new StreamWriter(outp);
    double y0 = 0;
    foreach (double L in new[] { 1500.0, 2000, 2300, 2600, 3000, 3500, 4200 }) {
      ObjectId id; double H = 300;
      using (doc.LockDocument()) using (var tr = db.TransactionManager.StartTransaction()) {
        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        var pl = new Polyline(); pl.AddVertexAt(0, new Point2d(0, y0), 0, 0, 0); pl.AddVertexAt(1, new Point2d(L, y0), 0, 0, 0);
        pl.AddVertexAt(2, new Point2d(L, y0 + H), 0, 0, 0); pl.AddVertexAt(3, new Point2d(0, y0 + H), 0, 0, 0); pl.Closed = true;
        id = ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true); tr.Commit();
      }
      var before = new HashSet<ObjectId>(All(db));
      int n = (int)m.Invoke(null, new object[] { doc, db, id, new List<ObjectId>() });
      w.WriteLine($"L={L} n={n}");
      using (var tr = db.TransactionManager.StartTransaction()) {
        var rows = new List<(double y, double a, double b)>();
        foreach (var e in All(db).Where(x => !before.Contains(x))) {
          var p = tr.GetObject(e, OpenMode.ForRead) as Polyline; if (p == null || p.Layer != "DONATI (BEYKENT)") continue;
          var ex = p.GeometricExtents; if (ex.MaxPoint.X - ex.MinPoint.X < ex.MaxPoint.Y - ex.MinPoint.Y) continue;
          rows.Add((Math.Round(p.GetPoint2dAt(p.NumberOfVertices/2).Y - y0), ex.MinPoint.X, ex.MaxPoint.X));
        }
        foreach (var g in rows.GroupBy(r => r.y).OrderBy(g => g.Key))
          w.WriteLine($"  y={g.Key}: " + string.Join(" ", g.OrderBy(r => r.a).Select(r => $"[{r.a:0}-{r.b:0}]")));
        tr.Commit();
      }
      y0 += 1000;
    }
    w.Close();
  }
  static List<ObjectId> All(Database db) { var l = new List<ObjectId>(); using (var tr = db.TransactionManager.StartTransaction()) { foreach (ObjectId i in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead)) l.Add(i); tr.Commit(); } return l; }
}
