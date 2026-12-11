using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// Açık DWG dökümü: katman sayımı, tüm yazılar (konum + katman), kapalı/açık pline özetleri.
public class MiDump
{
    [CommandMethod("MI_DUMP")]
    public static void Dump()
    {
        string outp = Environment.GetEnvironmentVariable("MI_DUMP_OUT");
        var ci = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder();
        try
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            var say = new SortedDictionary<string, int>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                    string k = e.Layer + "|" + e.GetType().Name;
                    say[k] = say.TryGetValue(k, out int n) ? n + 1 : 1;
                    if (e is DBText t)
                        sb.AppendLine(string.Format(ci, "T\t{0}\t{1:0}\t{2:0}\t{3:0.#}\t{4:0}\t{5}", e.Layer, t.Position.X, t.Position.Y, t.Height, t.Rotation * 180 / Math.PI, t.TextString));
                    else if (e is MText m)
                        sb.AppendLine(string.Format(ci, "M\t{0}\t{1:0}\t{2:0}\t{3:0.#}\t{4:0}\t{5}", e.Layer, m.Location.X, m.Location.Y, m.TextHeight, m.Rotation * 180 / Math.PI, m.Text.Replace("\r", " ").Replace("\n", " ")));
                    else if (e is Polyline p)
                    {
                        Extents3d x; try { x = p.GeometricExtents; } catch { continue; }
                        sb.AppendLine(string.Format(ci, "P\t{0}\t{1:0}\t{2:0}\t{3:0}\t{4:0}\t{5}\t{6}\t{7:0}", e.Layer, x.MinPoint.X, x.MinPoint.Y, x.MaxPoint.X, x.MaxPoint.Y, p.NumberOfVertices, p.Closed ? "C" : "O", p.Length));
                    }
                    else if (e is Line l)
                        sb.AppendLine(string.Format(ci, "L\t{0}\t{1:0}\t{2:0}\t{3:0}\t{4:0}", e.Layer, l.StartPoint.X, l.StartPoint.Y, l.EndPoint.X, l.EndPoint.Y));
                    else if (e is Dimension d)
                    {
                        Extents3d x; try { x = d.GeometricExtents; } catch { continue; }
                        sb.AppendLine(string.Format(ci, "D\t{0}\t{1:0}\t{2:0}\t{3:0}\t{4:0}\t{5:0.#}\t{6}", e.Layer, x.MinPoint.X, x.MinPoint.Y, x.MaxPoint.X, x.MaxPoint.Y, d.Measurement, d.DimensionText));
                    }
                }
                tr.Commit();
            }
            var head = new System.Text.StringBuilder();
            foreach (var kv in say) head.AppendLine("S\t" + kv.Key + "\t" + kv.Value);
            File.WriteAllText(outp, head.ToString() + sb.ToString());
        }
        catch (System.Exception ex) { File.WriteAllText(outp, "HATA " + ex); }
    }
}
