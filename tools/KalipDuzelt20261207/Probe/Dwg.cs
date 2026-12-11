using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;

// Kullanıcının elle düzelttiği kalıp planı DWG'sini okur: katman/tip dökümü, merdiven-boşluk-kat sınırı kümeleri, PNG.
public class KdzDwg
{
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static void Log(string s) => File.AppendAllText(Environment.GetEnvironmentVariable("KD_RESULT"), s + Environment.NewLine);

    [CommandMethod("KDZ_DWG")]
    public static void Dump()
    {
        try
        {
            string dwg = Environment.GetEnvironmentVariable("KD_DWG");
            using (var db = new Database(false, true))
            {
                db.ReadDwgFile(dwg, FileOpenMode.OpenForReadAndAllShare, true, null);
                var say = new SortedDictionary<string, int>();
                var merd = new List<(Extents3d Ex, string Tip, string Lyr, int Renk, string Lt)>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                        string tip = e.GetType().Name; if (e is Polyline p) tip += p.Closed ? "(kapalı)" : "(açık)";
                        string k = e.Layer + " | " + tip;
                        say[k] = say.TryGetValue(k, out int n) ? n + 1 : 1;
                        string u = e.Layer.ToUpperInvariant();
                        if (u.Contains("MERD") || u.Contains("BOSLUK") || u.Contains("BOŞLUK") || u.Contains("KAT SINIRI"))
                        {
                            Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                            merd.Add((ex, tip, e.Layer, e.ColorIndex, e.Linetype));
                        }
                    }
                    foreach (var kv in say) Log(kv.Value.ToString().PadLeft(6) + "  " + kv.Key);
                    // Kümeler: katman başına, 60 cm yakınlıkla birleşen kutular.
                    foreach (var grp in merd.GroupBy(m => m.Lyr))
                    {
                        var kutular = new List<(double x0, double y0, double x1, double y1, int n, Dictionary<string, int> tip)>();
                        foreach (var m in grp)
                        {
                            double a = m.Ex.MinPoint.X, b = m.Ex.MinPoint.Y, c = m.Ex.MaxPoint.X, d = m.Ex.MaxPoint.Y; int n = 1;
                            var tp = new Dictionary<string, int> { [m.Tip + "/r" + m.Renk + "/" + m.Lt] = 1 };
                            bool deg = true;
                            while (deg)
                            {
                                deg = false;
                                for (int i = kutular.Count - 1; i >= 0; i--)
                                {
                                    var q = kutular[i];
                                    if (q.x1 < a - 60 || q.x0 > c + 60 || q.y1 < b - 60 || q.y0 > d + 60) continue;
                                    a = Math.Min(a, q.x0); b = Math.Min(b, q.y0); c = Math.Max(c, q.x1); d = Math.Max(d, q.y1); n += q.n;
                                    foreach (var t in q.tip) tp[t.Key] = tp.TryGetValue(t.Key, out int v) ? v + t.Value : t.Value;
                                    kutular.RemoveAt(i); deg = true;
                                }
                            }
                            kutular.Add((a, b, c, d, n, tp));
                        }
                        Log("== " + grp.Key + " kümeleri: " + kutular.Count);
                        foreach (var q in kutular.OrderBy(q => q.x0).ThenBy(q => q.y0))
                            Log(string.Format(CI, "  [{0:0},{1:0} – {2:0},{3:0}] {4:0}x{5:0} n={6} {7}", q.x0, q.y0, q.x1, q.y1, q.x1 - q.x0, q.y1 - q.y0, q.n,
                                string.Join(", ", q.tip.Select(t => t.Key + ":" + t.Value))));
                    }
                    tr.Commit();
                }
                string pngc = Environment.GetEnvironmentVariable("KD_PNGC");
                if (!string.IsNullOrEmpty(pngc)) KdRender.Render(db, Log);
            }
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
}
