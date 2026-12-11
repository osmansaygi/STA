using System;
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

public class TakProbe
{
    static string Out => Environment.GetEnvironmentVariable("KS_OUT");
    static void Log(string t) => File.AppendAllText(Out + ".txt", t + Environment.NewLine);
    static string F(double v) => v.ToString("F1", CultureInfo.InvariantCulture);

    [CommandMethod("TAK_TEST")]
    public static void Run()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + asm.Location);
            asm.GetType("ST4PlanIdCiz.CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            string st4 = Environment.GetEnvironmentVariable("KS_ST4");
            var parser = Activator.CreateInstance(asm.GetType("ST4AksCizCSharp.St4Parser"));
            var model = parser.GetType().GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { st4 });
            var mt = asm.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            var mgr = Activator.CreateInstance(mt, model);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            string mod = Environment.GetEnvironmentVariable("KS_MOD") ?? ""; bool apl = mod == "apl"; bool kal = mod == "kalip";
            var m = mt.GetMethods().First(x => x.Name == (kal ? "DrawFormworkPlan50" : apl ? "DrawColumnApplicationPlan" : "DrawFoundationPlanWithSections") && (apl || kal || x.GetParameters().Length == 4));
            var args = m.GetParameters().Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray(); args[0] = doc.Database; args[1] = doc.Editor; args[2] = new Point3d(0, 0, 0); args[3] = st4;
            m.Invoke(mgr, args);
            var db = doc.Database;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var btr = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                int n = 0; var rows = new List<string>();
                foreach (ObjectId id in btr)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead); n++;
                    if (e.Layer.StartsWith("KOLON") && e is Polyline pl)
                    { var ex = pl.GeometricExtents; rows.Add("KOLON " + F((ex.MinPoint.X + ex.MaxPoint.X) / 2) + "," + F((ex.MinPoint.Y + ex.MaxPoint.Y) / 2) + " " + F(ex.MaxPoint.X - ex.MinPoint.X) + "x" + F(ex.MaxPoint.Y - ex.MinPoint.Y)); }
                    if (e is DBText t && e.Layer.ToUpperInvariant().Contains("KOLON")) rows.Add("YAZI " + e.Layer + " " + t.TextString + " @" + F(t.Position.X) + "," + F(t.Position.Y));
                }
                rows.Sort(StringComparer.Ordinal);
                foreach (var g in btr.Cast<ObjectId>().Select(i => (Entity)tr.GetObject(i, OpenMode.ForRead)).GroupBy(x => x.Layer + "|" + x.GetType().Name).OrderBy(x => x.Key)) Log("L " + g.Key + "=" + g.Count());
                Png(tr, btr, Out + ".png");
                Log("ENTITIES=" + n);
                foreach (var r in rows) Log(r);
                tr.Commit();
            }
            db.SaveAs(Out + ".dwg", DwgVersion.Current);
        }
        catch (System.Exception ex) { Log("HATA " + (ex.InnerException ?? ex)); }
    }

    static void Png(Transaction tr, BlockTableRecord btr, string file)
    {
        var ents = btr.Cast<ObjectId>().Select(i => (Entity)tr.GetObject(i, OpenMode.ForRead)).ToList();
        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
        foreach (var e in ents) { try { var ex = e.GeometricExtents; x0 = Math.Min(x0, ex.MinPoint.X); y0 = Math.Min(y0, ex.MinPoint.Y); x1 = Math.Max(x1, ex.MaxPoint.X); y1 = Math.Max(y1, ex.MaxPoint.Y); } catch { } }
        double k = 3000.0 / (x1 - x0); int W = 3000, H = (int)((y1 - y0) * k) + 1;
        using (var bmp = new SD.Bitmap(W, H)) using (var g = SD.Graphics.FromImage(bmp))
        {
            g.Clear(SD.Color.FromArgb(33, 40, 48));
            SD.PointF P(double x, double y) => new SD.PointF((float)((x - x0) * k), (float)((y1 - y) * k));
            foreach (var e in ents)
            {
                var col = e.Layer.StartsWith("KOLON") ? SD.Color.Lime : (e.Layer.Contains("TEMEL") || e.Layer.Contains("RADYE")) ? SD.Color.Yellow : SD.Color.Gray;
                using (var pen = new SD.Pen(col, 1f))
                {
                    if (e is Line l) g.DrawLine(pen, P(l.StartPoint.X, l.StartPoint.Y), P(l.EndPoint.X, l.EndPoint.Y));
                    else if (e is Polyline pl) { int n = pl.NumberOfVertices; for (int i = 1; i < n + (pl.Closed ? 1 : 0); i++) { var a = pl.GetPoint2dAt(i - 1); var b = pl.GetPoint2dAt(i % n); g.DrawLine(pen, P(a.X, a.Y), P(b.X, b.Y)); } }
                    else if (e is DBText t)
                        using (var f = new SD.Font("Arial", Math.Max(5f, (float)(t.Height * k)), SD.GraphicsUnit.Pixel))
                        using (var br = new SD.SolidBrush(col)) { var q = P(t.Position.X, t.Position.Y); g.DrawString(t.TextString, f, br, q.X, q.Y - (float)(t.Height * k)); }
                }
            }
            bmp.Save(file);
        }
    }
}
