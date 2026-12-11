using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// Açık (gerçek, elle düzeltilmiş) DWG'de KD_KUTU penceresindeki planın donatısını KalipDuzelt.DonatiYenile ile yeniler.
// Önce/sonra PNG + donatı sayıları. DWG kaydedilmez.
public class KdzGercek
{
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static void Log(string s) => File.AppendAllText(Environment.GetEnvironmentVariable("KD_RESULT"), s + Environment.NewLine);

    // KD_BASAMAK="y,xa,xb,yeni": DOSEME/KAT SINIRI kapalı polyline'ın y'deki yatay kenarında [xa,xb] aralığını yeni y'ye basamakla taşır.
    static void Basamak(Database db)
    {
        string bs = Environment.GetEnvironmentVariable("KD_BASAMAK");
        if (string.IsNullOrEmpty(bs)) return;
        double[] b = bs.Split(',').Select(s => double.Parse(s, CI)).ToArray();
        double y = b[0], xa = Math.Min(b[1], b[2]), xb = Math.Max(b[1], b[2]), yn = b[3];
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || !pl.Closed) continue;
                if (!(pl.Layer.StartsWith("DOSEME SINIRI") || pl.Layer.StartsWith("KAT SINIRI"))) continue;
                int n = pl.NumberOfVertices;
                for (int i = 0; i < n; i++)
                {
                    var p0 = pl.GetPoint2dAt(i); var p1 = pl.GetPoint2dAt((i + 1) % n);
                    if (Math.Abs(p0.Y - y) > 1 || Math.Abs(p1.Y - y) > 1) continue;
                    double lo = Math.Min(p0.X, p1.X), hi = Math.Max(p0.X, p1.X);
                    if (xa < lo - 1 || xb > hi + 1) continue;
                    pl.UpgradeOpen();
                    bool ileri = p1.X > p0.X;
                    double x1 = ileri ? xa : xb, x2 = ileri ? xb : xa;
                    var yeni = new List<Autodesk.AutoCAD.Geometry.Point2d>();
                    bool bas = Math.Abs(x1 - p0.X) > 1, son = Math.Abs(x2 - p1.X) > 1;
                    if (bas) { yeni.Add(new Autodesk.AutoCAD.Geometry.Point2d(x1, y)); yeni.Add(new Autodesk.AutoCAD.Geometry.Point2d(x1, yn)); }
                    else pl.SetPointAt(i, new Autodesk.AutoCAD.Geometry.Point2d(p0.X, yn));
                    if (son) { yeni.Add(new Autodesk.AutoCAD.Geometry.Point2d(x2, yn)); yeni.Add(new Autodesk.AutoCAD.Geometry.Point2d(x2, y)); }
                    else pl.SetPointAt((i + 1) % n, new Autodesk.AutoCAD.Geometry.Point2d(p1.X, yn));
                    for (int j = 0; j < yeni.Count; j++) pl.AddVertexAt(i + 1 + j, yeni[j], 0, 0, 0);
                    Log(string.Format(CI, "BASAMAK {0} kenar ({1:0.0},{2:0.0})-({3:0.0},{4:0.0}) +{5}", pl.Layer, p0.X, p0.Y, p1.X, p1.Y, yeni.Count));
                    break;
                }
            }
            tr.Commit();
        }
    }

    [CommandMethod("KDZ_GERCEK")]
    public static void Test()
    {
        try
        {
            var plan = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            var kdT = plan.GetType("ST4PlanIdCiz.KalipDuzelt", true);
            var doc = AcApp.DocumentManager.MdiActiveDocument; var db = doc.Database;
            double[] q = Environment.GetEnvironmentVariable("KD_KUTU").Split(',').Select(s => double.Parse(s, CI)).ToArray();
            string pngBase = Environment.GetEnvironmentVariable("KD_PNG");
            string pngc0 = Environment.GetEnvironmentVariable("KD_PNGC");
            void Png(string ek) { Environment.SetEnvironmentVariable("KD_PNGC", pngc0); Environment.SetEnvironmentVariable("KD_PNG", Path.ChangeExtension(pngBase, null) + "_" + ek + ".png"); try { KdRender.Render(db, Log); } catch (System.Exception pe) { Log("PNG FAIL " + pe.Message); } }
            var ids = new List<ObjectId>();
            SortedDictionary<string, int> Say()
            {
                var d = new SortedDictionary<string, int>(); ids.Clear();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                        Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                        if (ex.MinPoint.X < q[0] || ex.MinPoint.Y < q[1] || ex.MaxPoint.X > q[2] || ex.MaxPoint.Y > q[3]) continue;
                        ids.Add(id);
                        string k = e.Layer + "|" + e.GetType().Name; d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1;
                    }
                    tr.Commit();
                }
                return d;
            }
            Basamak(db);
            var once = Say(); Log("secim=" + ids.Count);
            foreach (var kv in once.Where(k => k.Key.StartsWith("DONATI") || k.Key.StartsWith("MERDIVEN") || k.Key.StartsWith("KALIP BOSLUK") || k.Key.Contains("SINIRI"))) Log("  once " + kv.Key + "=" + kv.Value);
            Png("once");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string msg;
            using (doc.LockDocument())
                msg = (string)kdT.GetMethod("DonatiYenile", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { doc, Environment.GetEnvironmentVariable("KD_ST4"), Environment.GetEnvironmentVariable("KD_YUZ") == "1", ids.ToArray() });
            Log("ms=" + sw.ElapsedMilliseconds); Log(msg);
            var sonra = Say();
            {
                var f0 = new List<string>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    foreach (ObjectId id in ids)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e is DBText t && t.Layer.StartsWith("DONATI YAZISI")) f0.Add(string.Format(CI, "T {0:0} {1:0} {2}", t.Position.X, t.Position.Y, t.TextString));
                        else if (e is Polyline pl && pl.Layer.StartsWith("DONATI (")) f0.Add(string.Format(CI, "P {0:0} {1:0} {2:0} {3}", pl.StartPoint.X, pl.StartPoint.Y, pl.Length, pl.NumberOfVertices));
                    }
                    tr.Commit();
                }
                f0.Sort(StringComparer.Ordinal);
                File.WriteAllLines(Environment.GetEnvironmentVariable("KD_RESULT") + ".f0.txt", f0);
            }
            foreach (var kv in sonra.Where(k => k.Key.StartsWith("DONATI") || k.Key.StartsWith("MERDIVEN") || k.Key.StartsWith("KALIP BOSLUK") || k.Key.Contains("SINIRI"))) Log("  sonra " + kv.Key + "=" + kv.Value);
            Png("sonra");
            try
            {
                string zs = Environment.GetEnvironmentVariable("KD_ZON");
                if (!string.IsNullOrEmpty(zs))
                {
                    double[] z = zs.Split(',').Select(s => double.Parse(s, CI)).ToArray();
                    var katlar = (System.Collections.IEnumerable)kdT.GetField("_onbellekKatlar", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                    string ad = msg.Split(':')[1].Split('(')[0].Trim();
                    double gx = 1e99, gy = 1e99;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (ObjectId id in ids) { if (id.IsErased) continue; if (tr.GetObject(id, OpenMode.ForRead) is Polyline p && (p.Layer.StartsWith("KOLON (") || p.Layer.StartsWith("PERDE (")) && p.NumberOfVertices >= 3) { var ex = p.GeometricExtents; gx = Math.Min(gx, ex.MinPoint.X); gy = Math.Min(gy, ex.MinPoint.Y); } }
                        tr.Commit();
                    }
                    foreach (var kat in katlar)
                    {
                        var kt = kat.GetType();
                        if ((string)kt.GetField("FloorName").GetValue(kat) != ad) continue;
                        double sx = 1e99, sy = 1e99;
                        foreach (var t in (System.Collections.IEnumerable)kt.GetField("Tasiyicilar").GetValue(kat))
                        { var tt = t.GetType(); double cx = (double)tt.GetField("Cx").GetValue(t), cy = (double)tt.GetField("Cy").GetValue(t), w = (double)tt.GetField("W").GetValue(t), h = (double)tt.GetField("H").GetValue(t); sx = Math.Min(sx, cx - w / 2); sy = Math.Min(sy, cy - h / 2); }
                        double dx = gx - sx, dy = gy - sy; Log(string.Format(CI, "kat={0} delta={1:0.0},{2:0.0}", ad, dx, dy));
                        foreach (var r in (System.Collections.IEnumerable)kt.GetField("Kayitlar").GetValue(kat))
                        {
                            var rt = r.GetType(); var quad = (Autodesk.AutoCAD.Geometry.Point2d[])rt.GetProperty("Quad").GetValue(r);
                            double a = quad.Min(p => p.X) + dx, b = quad.Min(p => p.Y) + dy, c = quad.Max(p => p.X) + dx, d = quad.Max(p => p.Y) + dy;
                            if (c < z[0] || a > z[2] || d < z[1] || b > z[3]) continue;
                            Log(string.Format(CI, "  kayit slab={0} [{1:0},{2:0} – {3:0},{4:0}] {5:0}x{6:0} d={7} kot={8} donatiYok={9}", rt.GetProperty("SlabId").GetValue(r), a, b, c, d, c - a, d - b, rt.GetProperty("ThicknessCm").GetValue(r), rt.GetProperty("UstKotM").GetValue(r), rt.GetProperty("DonatiYok").GetValue(r)));
                        }
                    }
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                        foreach (ObjectId id in ms)
                        {
                            var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                            Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                            if (ex.MaxPoint.X < z[0] || ex.MinPoint.X > z[2] || ex.MaxPoint.Y < z[1] || ex.MinPoint.Y > z[3]) continue;
                            string l = e.Layer;
                            if (!(l.StartsWith("MERDIVEN") || l.StartsWith("DOSEME") || l.StartsWith("KALIP BOSLUK") || l.StartsWith("DONATI") || l.StartsWith("KIRIS (") )) continue;
                            Log(string.Format(CI, "  ent {0} {1} [{2:0},{3:0} – {4:0},{5:0}] {6}", l, e.GetType().Name, ex.MinPoint.X, ex.MinPoint.Y, ex.MaxPoint.X, ex.MaxPoint.Y, e is DBText t ? t.TextString : (e is Polyline pp ? "n=" + pp.NumberOfVertices + (pp.Closed ? " kapalı" : "") : "")));
                        }
                        tr.Commit();
                    }
                }
            }
            catch (System.Exception dex) { Log("ZON FAIL " + dex.Message); }
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
}
