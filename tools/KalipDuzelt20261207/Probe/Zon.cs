using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

// KD_ARA: virgülle ayrılmış metinler (DBText içinde arar, konum yazar). KD_ZON: x0,y0,x1,y1 kutusundaki nesneler (katman süzgeci KD_KATMAN).
public class KdzZon
{
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static void Log(string s) => File.AppendAllText(Environment.GetEnvironmentVariable("KD_RESULT"), s + Environment.NewLine);

    [CommandMethod("KDZ_ZON")]
    public static void Zon()
    {
        try
        {
            var db = Autodesk.AutoCAD.ApplicationServices.Core.Application.DocumentManager.MdiActiveDocument.Database;
            string[] ara = (Environment.GetEnvironmentVariable("KD_ARA") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            string zs = Environment.GetEnvironmentVariable("KD_ZON");
            string[] kat = (Environment.GetEnvironmentVariable("KD_KATMAN") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            double[] z = string.IsNullOrEmpty(zs) ? null : zs.Split(';')[0].Split(',').Select(s => double.Parse(s, CI)).ToArray();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                    if (ara.Length > 0 && e is DBText t && ara.Any(a => (t.TextString ?? "").StartsWith(a, StringComparison.OrdinalIgnoreCase)))
                        Log(string.Format(CI, "BUL {0} '{1}' {2:0.0},{3:0.0}", e.Layer, t.TextString, t.Position.X, t.Position.Y));
                    if (z == null) continue;
                    Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                    if (ex.MaxPoint.X < z[0] || ex.MinPoint.X > z[2] || ex.MaxPoint.Y < z[1] || ex.MinPoint.Y > z[3]) continue;
                    if (kat.Length > 0 && !kat.Any(k => e.Layer.StartsWith(k, StringComparison.OrdinalIgnoreCase))) continue;
                    string ek = "";
                    if (e is DBText tt) ek = "'" + tt.TextString + "'";
                    else if (e is Line ln) ek = string.Format(CI, "({0:0.0},{1:0.0})-({2:0.0},{3:0.0})", ln.StartPoint.X, ln.StartPoint.Y, ln.EndPoint.X, ln.EndPoint.Y);
                    else if (e is Polyline pl) ek = (pl.Closed ? "kapalı " : "") + string.Join(" ", Enumerable.Range(0, Math.Min(pl.NumberOfVertices, 400)).Select(i => string.Format(CI, "{0:0.0},{1:0.0}", pl.GetPoint2dAt(i).X, pl.GetPoint2dAt(i).Y)));
                    Log(string.Format(CI, "ZON {0} {1} [{2:0},{3:0} – {4:0},{5:0}] {6}", e.Layer, e.GetType().Name, ex.MinPoint.X, ex.MinPoint.Y, ex.MaxPoint.X, ex.MaxPoint.Y, ek));
                }
                tr.Commit();
            }
            if (Environment.GetEnvironmentVariable("KD_PNGC") is string p && p.Length > 0) KdRender.Render(db, Log);
            Log("BITTI");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
}
