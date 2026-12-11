// GES bloğu içindeki nesneleri bölge kutularına göre (katman|renk|tür) özetler. GES_BOLGE="ad:x1,y1,x2,y2;..."
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class GesBolge
{
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;

    [CommandMethod("GES_BOLGE")]
    public void Bolge()
    {
        Database db = AcApp.DocumentManager.MdiActiveDocument.Database;
        var o = new List<string>();
        var bolgeler = Environment.GetEnvironmentVariable("GES_BOLGE").Split(';').Select(s => { var p = s.Split(':'); var v = p[1].Split(',').Select(x => double.Parse(x, ci)).ToArray(); return (p[0], v); }).ToList();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var bt = (BlockTableRecord)tr.GetObject(((BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead))["GES"], OpenMode.ForRead);
            var ents = new List<(Entity e, double x0, double y0, double x1, double y1)>();
            foreach (ObjectId id in bt)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                try { var b = e.GeometricExtents; ents.Add((e, b.MinPoint.X, b.MinPoint.Y, b.MaxPoint.X, b.MaxPoint.Y)); }
                catch { o.Add("NOEXT " + e.GetType().Name + " " + e.Layer); }
            }
            foreach (var x in ents.Where(q => q.x1 - q.x0 > 5000 || q.y1 - q.y0 > 5000 || q.x0 < -100 || q.y0 < -100))
                o.Add("UZAK " + x.e.GetType().Name + " L=" + x.e.Layer + " [" + x.x0.ToString("0", ci) + "," + x.y0.ToString("0", ci) + " " + x.x1.ToString("0", ci) + "," + x.y1.ToString("0", ci) + "]");
            var atanmis = new HashSet<Entity>();
            foreach (var (ad, v) in bolgeler)
            {
                o.Add("=== " + ad);
                var sec = ents.Where(q => !atanmis.Contains(q.e) && q.x0 >= v[0] && q.y0 >= v[1] && q.x1 <= v[2] && q.y1 <= v[3]).ToList();
                foreach (var s in sec) atanmis.Add(s.e);
                foreach (var gr in sec.GroupBy(q => q.e.GetType().Name + " | " + q.e.Layer + " | c" + q.e.Color.ColorIndex + " | " + q.e.Linetype).OrderBy(g => g.Key))
                    o.Add(string.Format(ci, "  {0,-55} n={1,5} [{2:0.0},{3:0.0} - {4:0.0},{5:0.0}]", gr.Key, gr.Count(), gr.Min(q => q.x0), gr.Min(q => q.y0), gr.Max(q => q.x1), gr.Max(q => q.y1)));
            }
            o.Add("=== ATANMAMIS");
            foreach (var s in ents.Where(q => !atanmis.Contains(q.e)))
                o.Add(string.Format(ci, "  {0} L={1} c{2} [{3:0.0},{4:0.0} - {5:0.0},{6:0.0}]", s.e.GetType().Name, s.e.Layer, s.e.Color.ColorIndex, s.x0, s.y0, s.x1, s.y1));
            tr.Commit();
        }
        File.WriteAllLines(Environment.GetEnvironmentVariable("GES_TXT"), o);
    }
}
