using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class MsTest
{
    static double[] Win(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    [CommandMethod("MS_TEST")]
    public void Test()
    {
        string o = Environment.GetEnvironmentVariable("MS_OUT");
        try
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ST4Yardimci.MimariStaRunner")).First(x => x != null);
            var m = t.GetMethod("Test", BindingFlags.NonPublic | BindingFlags.Static);
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string r = (string)m.Invoke(null, new object[] { db, Win(Environment.GetEnvironmentVariable("MS_WIN")), Environment.GetEnvironmentVariable("MS_DWG"), Environment.GetEnvironmentVariable("MS_SINIF") });
            File.WriteAllText(o, r + Environment.NewLine + "sure=" + sw.Elapsed.TotalSeconds.ToString("0.0") + "s" + Environment.NewLine + "COMPLETE");
        }
        catch (System.Exception ex) { File.WriteAllText(o, ex.ToString()); }
    }

    static readonly Color Gri = Color.FromArgb(190, 190, 190);
    static Color Renk(string lay) => lay.StartsWith("AKS OLCU") ? Color.DarkOrange : lay.StartsWith("AKS") ? Color.Red : lay.StartsWith("KOLON") ? Color.Blue : lay.StartsWith("DUVAR") ? Color.Black : lay.StartsWith("MERDIVEN YAZI") ? Color.DarkCyan : lay.StartsWith("MERDIVEN") ? Color.Green : lay.StartsWith("DOSEME SINIRI") ? Color.Magenta : lay == "__BLOCK" ? Color.Magenta : Gri;

    [CommandMethod("MS_PNG")]
    public void Png()
    {
        string o = Environment.GetEnvironmentVariable("MS_PNG");
        try
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            double[] w = Win(Environment.GetEnvironmentVariable("MS_VIEW"));
            int W = int.Parse(Environment.GetEnvironmentVariable("MS_W") ?? "2400");
            var segs = new List<(double x0, double y0, double x1, double y1, string lay)>();
            var txt = new List<(double x, double y, double h, string s, string lay)>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                    if (e is Line l) segs.Add((l.StartPoint.X, l.StartPoint.Y, l.EndPoint.X, l.EndPoint.Y, e.Layer));
                    else if (e is Polyline pl) { int n = pl.NumberOfVertices; for (int i = 0; i < (pl.Closed ? n : n - 1); i++) { var a = pl.GetPoint2dAt(i); var b = pl.GetPoint2dAt((i + 1) % n); segs.Add((a.X, a.Y, b.X, b.Y, e.Layer)); } }
                    else if (e is Circle c) { for (int i = 0; i < 24; i++) { double a0 = i * Math.PI / 12, a1 = (i + 1) * Math.PI / 12; segs.Add((c.Center.X + c.Radius * Math.Cos(a0), c.Center.Y + c.Radius * Math.Sin(a0), c.Center.X + c.Radius * Math.Cos(a1), c.Center.Y + c.Radius * Math.Sin(a1), e.Layer)); } }
                    else if (e is Arc ar) { double sa = ar.StartAngle, ea = ar.EndAngle; if (ea < sa) ea += 2 * Math.PI; int k = Math.Max(2, (int)((ea - sa) / 0.3)); for (int i = 0; i < k; i++) { double a0 = sa + (ea - sa) * i / k, a1 = sa + (ea - sa) * (i + 1) / k; segs.Add((ar.Center.X + ar.Radius * Math.Cos(a0), ar.Center.Y + ar.Radius * Math.Sin(a0), ar.Center.X + ar.Radius * Math.Cos(a1), ar.Center.Y + ar.Radius * Math.Sin(a1), e.Layer)); } }
                    else if (e is DBText t) { try { var x = t.GeometricExtents; txt.Add((x.MinPoint.X, x.MinPoint.Y, t.Height, t.TextString, e.Layer)); } catch { } }
                    else if (e is MText mt) { try { var x = mt.GeometricExtents; txt.Add((x.MinPoint.X, x.MinPoint.Y, mt.TextHeight, mt.Text, e.Layer)); } catch { } }
                    else if (e is BlockReference br) { try { var x = br.GeometricExtents; segs.Add((x.MinPoint.X, x.MinPoint.Y, x.MaxPoint.X, x.MaxPoint.Y, "__BLOCK")); segs.Add((x.MinPoint.X, x.MaxPoint.Y, x.MaxPoint.X, x.MinPoint.Y, "__BLOCK")); } catch { } }
                }
                tr.Commit();
            }
            double x0, y0, x1, y1;
            if (w != null) { x0 = w[0]; y0 = w[1]; x1 = w[2]; y1 = w[3]; }
            else { x0 = segs.Min(s => Math.Min(s.x0, s.x1)); x1 = segs.Max(s => Math.Max(s.x0, s.x1)); y0 = segs.Min(s => Math.Min(s.y0, s.y1)); y1 = segs.Max(s => Math.Max(s.y0, s.y1)); }
            double k2 = W / (x1 - x0); int H = Math.Max(50, (int)((y1 - y0) * k2));
            using (var bmp = new Bitmap(W, H)) using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var grp in segs.GroupBy(s => s.lay).OrderBy(gp => Renk(gp.Key) == Gri ? 0 : 1))
                    using (var p = new Pen(Renk(grp.Key), grp.Key == "KOLON" ? 2.5f : 1f))
                        foreach (var s in grp) g.DrawLine(p, (float)((s.x0 - x0) * k2), (float)(H - (s.y0 - y0) * k2), (float)((s.x1 - x0) * k2), (float)(H - (s.y1 - y0) * k2));
                foreach (var t in txt)
                {
                    float fh = (float)(t.h * k2); if (fh < 5) continue;
                    using (var f = new System.Drawing.Font("Arial", Math.Min(fh, 60) * 0.75f, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Renk(t.lay) == Gri ? Color.Gray : Renk(t.lay)))
                        g.DrawString(t.s.Length > 30 ? t.s.Substring(0, 30) : t.s, f, b, (float)((t.x - x0) * k2), (float)(H - (t.y - y0) * k2 - fh));
                }
                bmp.Save(o, System.Drawing.Imaging.ImageFormat.Png);
            }
            File.WriteAllText(o + ".txt", string.Format(System.Globalization.CultureInfo.InvariantCulture, "view {0:0.#},{1:0.#},{2:0.#},{3:0.#} segs={4} txt={5}", x0, y0, x1, y1, segs.Count, txt.Count));
        }
        catch (System.Exception ex) { File.WriteAllText(o + ".txt", ex.ToString()); }
    }
}

