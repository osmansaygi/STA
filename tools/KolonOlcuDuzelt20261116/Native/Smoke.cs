using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class KoSmoke
{
    static string R => Environment.GetEnvironmentVariable("KO_RESULT");
    static void Log(string s) { File.AppendAllText(R, s + Environment.NewLine); }
    static List<(double eski, double yeni, bool dusey, double y0, double y1)> _kayan = new List<(double, double, bool, double, double)>();

    [CommandMethod("KO_DRAW")]
    public void Draw()
    {
        try
        {
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            string src = Environment.GetEnvironmentVariable("KO_SOURCE");
            var scale = Environment.GetEnvironmentVariable("KO_SCALE") == "100" ? KolonApplicationPlanScale.Hundred : KolonApplicationPlanScale.Fifty;
            new PlanIdDrawingManager(new St4Parser().Parse(src)).DrawColumnApplicationPlan(doc.Database, doc.Editor, Point3d.Origin, src, scale);
            Log("DRAW " + Say(doc.Database));
        }
        catch (System.Exception ex) { Log(ex.ToString()); }
    }

    static string Say(Database db)
    {
        int ol = 0, ko = 0, ak = 0;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (e is Dimension && e.Layer == "OLCU (BEYKENT)") ol++;
                else if (e is Polyline && e.Layer == "KOLON (BEYKENT)") ko++;
                else if (e is Line && e.Layer.StartsWith("AKS CIZGISI")) ak++;
            }
            tr.Commit();
        }
        return "olcu=" + ol + " kolon=" + ko + " aks=" + ak;
    }

    // Aksların bir kısmını kaydırır: düşeylerin her 3.'sü +7, yatayların her 4.'sü -12, ilk düşey +60 (kolon dışına).
    [CommandMethod("KO_SHIFT")]
    public void Shift()
    {
        try
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                int iv = 0, ih = 0;
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Line l) || !l.Layer.StartsWith("AKS CIZGISI")) continue;
                    bool dusey = Math.Abs(l.StartPoint.X - l.EndPoint.X) < 1e-6;
                    bool yatay = Math.Abs(l.StartPoint.Y - l.EndPoint.Y) < 1e-6;
                    double d = 0;
                    if (dusey) { d = iv == 0 ? 60 : (iv % 3 == 1 ? 7 : 0); iv++; }
                    else if (yatay) { d = ih % 4 == 1 ? -12 : 0; ih++; }
                    if (d == 0) continue;
                    l.UpgradeOpen();
                    var v = dusey ? new Vector3d(d, 0, 0) : new Vector3d(0, d, 0);
                    l.TransformBy(Matrix3d.Displacement(v));
                    if (dusey) _kayan.Add((l.StartPoint.X - d, l.StartPoint.X, true, Math.Min(l.StartPoint.Y, l.EndPoint.Y), Math.Max(l.StartPoint.Y, l.EndPoint.Y)));
                    else _kayan.Add((l.StartPoint.Y - d, l.StartPoint.Y, false, Math.Min(l.StartPoint.X, l.EndPoint.X), Math.Max(l.StartPoint.X, l.EndPoint.X)));
                }
                tr.Commit();
            }
            Log("SHIFT " + _kayan.Count + " aks");
        }
        catch (System.Exception ex) { Log(ex.ToString()); }
    }

    // Kaydırılan her aks için: ölçü uçlarının eski ve yeni istasyonda kaç kez geçtiği.
    [CommandMethod("KO_CHECK")]
    public void Check()
    {
        try
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            var pts = new List<Point3d>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                    if (tr.GetObject(id, OpenMode.ForRead) is AlignedDimension a && a.Layer == "OLCU (BEYKENT)") { pts.Add(a.XLine1Point); pts.Add(a.XLine2Point); }
                tr.Commit();
            }
            int eskiTop = 0, yeniTop = 0;
            foreach (var k in _kayan)
            {
                Func<Point3d, bool> bant = p => k.dusey ? p.Y >= k.y0 && p.Y <= k.y1 : p.X >= k.y0 && p.X <= k.y1;
                int e = pts.Count(p => bant(p) && Math.Abs((k.dusey ? p.X : p.Y) - k.eski) < 0.05);
                int y = pts.Count(p => bant(p) && Math.Abs((k.dusey ? p.X : p.Y) - k.yeni) < 0.05);
                eskiTop += e; yeniTop += y;
                Log(string.Format("K|{0}|{1:0.0}->{2:0.0}|eski={3}|yeni={4}", k.dusey ? "X" : "Y", k.eski, k.yeni, e, y));
            }
            Log("CHECK eskiToplam=" + eskiTop + " yeniToplam=" + yeniTop + " " + Say(db));
        }
        catch (System.Exception ex) { Log(ex.ToString()); }
    }

    static int _dimsN;
    [CommandMethod("KO_DIMS")]
    public void Dims()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        var l = new List<string>();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms)
                if (tr.GetObject(id, OpenMode.ForRead) is AlignedDimension a && a.Layer == "OLCU (BEYKENT)")
                {
                    var p1 = a.XLine1Point; var p2 = a.XLine2Point;
                    if (p2.X < p1.X - 1e-6 || (Math.Abs(p2.X - p1.X) < 1e-6 && p2.Y < p1.Y)) { var t = p1; p1 = p2; p2 = t; }
                    l.Add(string.Format("{0:0.00},{1:0.00} {2:0.00},{3:0.00} d={4:0.00},{5:0.00} m={6:0.0}", p1.X, p1.Y, p2.X, p2.Y, a.DimLinePoint.X, a.DimLinePoint.Y, a.Measurement));
                }
            tr.Commit();
        }
        l.Sort(StringComparer.Ordinal);
        File.WriteAllLines(R + ".dims" + (_dimsN++) + ".txt", l);
    }

    static int _pngN;
    // KO_VIEW="x0,y0,x1,y1" bölgesini KO_PNG yoluna çizer (ölçüler patlatılarak).
    [CommandMethod("KO_PNG")]
    public void Png()
    {
        try
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            var v = Environment.GetEnvironmentVariable("KO_VIEW").Split(',').Select(double.Parse).ToArray();
            int W = 1600; double k = W / (v[2] - v[0]); int H = (int)((v[3] - v[1]) * k);
            using var bmp = new System.Drawing.Bitmap(W, H);
            using var g = System.Drawing.Graphics.FromImage(bmp);
            g.Clear(System.Drawing.Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            System.Drawing.PointF P(Point3d p) => new System.Drawing.PointF((float)((p.X - v[0]) * k), (float)((v[3] - p.Y) * k));
            using var font = new System.Drawing.Font("Arial", 9f);
            void Ciz(Entity e, System.Drawing.Color c)
            {
                using var pen = new System.Drawing.Pen(c, 1f);
                if (e is Line l) g.DrawLine(pen, P(l.StartPoint), P(l.EndPoint));
                else if (e is Polyline pl) { for (int i = 0; i < pl.NumberOfVertices - (pl.Closed ? 0 : 1); i++) g.DrawLine(pen, P(pl.GetPoint3dAt(i)), P(pl.GetPoint3dAt((i + 1) % pl.NumberOfVertices))); }
                else if (e is MText mt) g.DrawString(mt.Text, font, System.Drawing.Brushes.DarkGreen, P(mt.Location));
                else if (e is DBText t) g.DrawString(t.TextString, font, System.Drawing.Brushes.DarkGreen, P(t.Position));
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (e is Dimension d)
                    {
                        if (d.Layer != "OLCU (BEYKENT)") continue;
                        var col = new DBObjectCollection(); d.Explode(col);
                        foreach (DBObject o in col) { if (o is Entity x) Ciz(x, System.Drawing.Color.DarkOrange); o.Dispose(); }
                    }
                    else if (e.Layer.StartsWith("AKS CIZGISI")) Ciz(e, System.Drawing.Color.Red);
                    else if (e.Layer == "KOLON (BEYKENT)") Ciz(e, System.Drawing.Color.Blue);
                }
                tr.Commit();
            }
            bmp.Save(Environment.GetEnvironmentVariable("KO_PNG") + (_pngN++) + ".png");
        }
        catch (System.Exception ex) { Log(ex.ToString()); }
    }

    [CommandMethod("KO_SAVE")]
    public void Save()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        db.SaveAs(Environment.GetEnvironmentVariable("KO_DWG"), DwgVersion.Current);
        Log("SAVED");
    }
}
