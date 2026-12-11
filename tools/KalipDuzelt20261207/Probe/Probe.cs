using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// KALIPDUZELT Core Console denemesi: DENEME2 çizer; (A) değişiklik yokken donatı yenileme birebir aynı mı,
// (B) kat sınırı genişletme/kırpma + boşluk ekleme sonrası donatı yenileme. Sonuç KD_RESULT dosyasına.
public class KdzProbe
{
    const BindingFlags SP = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
    static readonly CultureInfo CI = CultureInfo.InvariantCulture;
    static void Log(string s) => File.AppendAllText(Environment.GetEnvironmentVariable("KD_RESULT"), s + Environment.NewLine);

    [CommandMethod("KDZ_TEST")]
    public static void Test()
    {
        try
        {
            var plan = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + plan.Location);
            var parserT = plan.GetType("ST4AksCizCSharp.St4Parser", true);
            var mgrT = plan.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            var flagsT = plan.GetType("ST4PlanIdCiz.Kalip50LayoutFlags", true);
            var scaleT = plan.GetType("ST4PlanIdCiz.KalipPlanScale", true);
            var kdT = plan.GetType("ST4PlanIdCiz.KalipDuzelt", false);
            plan.GetTypes().First(t => t.Name == "CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", SP).Invoke(null, null);
            string st4 = Environment.GetEnvironmentVariable("KD_ST4");
            int kopyaSira = int.Parse(Environment.GetEnvironmentVariable("KD_KOPYA") ?? "1");
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            object model = parserT.GetMethod("Parse").Invoke(Activator.CreateInstance(parserT), new object[] { st4 });
            plan.GetTypes().FirstOrDefault(t => t.Name == "GprYapiAksLabels")?.GetMethod("TryMergeFromGprBesideSt4", SP)?.Invoke(null, new[] { st4, model });
            plan.GetType("ST4AksCizCSharp.SlabAxesDirections", true).GetMethod("PopulateCornerAxisDirections", SP).Invoke(null, new[] { model });
            object mgr = Activator.CreateInstance(mgrT, model);
            var ctor = flagsT.GetConstructors().Single(c => c.GetParameters().Length > 0);
            object flags = ctor.Invoke(ctor.GetParameters().Select(p => p.Name == "drawDeneme1EksenOnDonatiCopy" ? (object)true : p.DefaultValue).ToArray());
            long startHandle = db.Handseed.Value;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            using (doc.LockDocument())
                mgrT.GetMethod("DrawFormworkPlan50").Invoke(mgr, new object[] { db, doc.Editor, Point3d.Origin, st4, Enum.Parse(scaleT, "Fifty"), 0, false, "DENEME2", flags, false });
            var runT = plan.GetType("ST4PlanIdCiz.Deneme2DosemeDonati", true);
            var kayit = mgrT.GetProperty("Deneme2EksenKayitlari").GetValue(mgr);
            var run5 = runT.GetMethods(SP).Single(m => m.Name == "Run" && m.GetParameters().Length == 5);
            using (doc.LockDocument())
                run5.Invoke(null, new object[] { doc, kayit, startHandle, mgrT.GetProperty("Deneme2DmxBySlabId").GetValue(mgr), 1.0 });
            Log("DENEME2 ms=" + sw.ElapsedMilliseconds + " kayit=" + ((System.Collections.ICollection)kayit).Count);

            // Seçilen donatılı kopyanın kutusu (kayıt dörtgenlerinden).
            var kopyalar = new SortedDictionary<int, double[]>();
            var merkezler = new SortedDictionary<int, List<(double X, double Y, double A, double[] Q)>>();
            foreach (var r in (System.Collections.IEnumerable)kayit)
            {
                var rt = r.GetType();
                int cn = (int)rt.GetProperty("CopyNo").GetValue(r);
                var quad = (Point2d[])rt.GetProperty("Quad").GetValue(r);
                if (!kopyalar.TryGetValue(cn, out var b)) kopyalar[cn] = b = new[] { 1e99, 1e99, -1e99, -1e99 };
                foreach (var q in quad) { b[0] = Math.Min(b[0], q.X); b[1] = Math.Min(b[1], q.Y); b[2] = Math.Max(b[2], q.X); b[3] = Math.Max(b[3], q.Y); }
                if (!merkezler.TryGetValue(cn, out var ml)) merkezler[cn] = ml = new List<(double, double, double, double[])>();
                ml.Add(((double)rt.GetProperty("X").GetValue(r), (double)rt.GetProperty("Y").GetValue(r), (double)rt.GetProperty("AreaCm2").GetValue(r),
                    new[] { quad.Min(q => q.X), quad.Min(q => q.Y), quad.Max(q => q.X), quad.Max(q => q.Y) }));
            }
            int cno = kopyalar.Keys.ElementAt(Math.Min(kopyaSira, kopyalar.Count) - 1);
            double[] box = kopyalar[cno];
            Log(string.Format(CI, "kopya={0}/{1} kutu={2:0},{3:0},{4:0},{5:0}", cno, kopyalar.Count, box[0], box[1], box[2], box[3]));
            Environment.SetEnvironmentVariable("KD_PNGC", string.Format(CI, "{0:0},{1:0},{2:0},{3:0}", 0.5 * (box[0] + box[2]), 0.5 * (box[1] + box[3]), box[2] - box[0] + 500, box[3] - box[1] + 500));
            string pngBase = Environment.GetEnvironmentVariable("KD_PNG");
            void Png(string ek) { Environment.SetEnvironmentVariable("KD_PNG", Path.ChangeExtension(pngBase, null) + "_" + ek + ".png"); try { KdRender.Render(db, Log); } catch (System.Exception pe) { Log("PNG FAIL " + pe.Message); } }

            ObjectId[] Secim()
            {
                var l = new List<ObjectId>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                        Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                        double cx = 0.5 * (ex.MinPoint.X + ex.MaxPoint.X), cy = 0.5 * (ex.MinPoint.Y + ex.MaxPoint.Y);
                        if (cx >= box[0] - 150 && cx <= box[2] + 150 && cy >= box[1] - 150 && cy <= box[3] + 150) l.Add(id);
                    }
                    tr.Commit();
                }
                return l.ToArray();
            }
            List<string> Parmak()
            {
                var fp = new List<string>();
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue;
                        if (e.Layer == "DONATI (BEYKENT)" && e is Polyline pl)
                        {
                            var sb = new System.Text.StringBuilder("P " + e.ColorIndex + " ");
                            for (int v = 0; v < pl.NumberOfVertices; v++) { var q = pl.GetPoint2dAt(v); sb.Append(Math.Round(q.X).ToString(CI)).Append(',').Append(Math.Round(q.Y).ToString(CI)).Append(' '); }
                            fp.Add(sb.ToString());
                        }
                        else if (e.Layer == "DONATI YAZISI (BEYKENT)" && e is DBText t)
                            fp.Add("T " + t.ColorIndex + " " + t.TextString + " @" + Math.Round(t.Position.X).ToString(CI) + "," + Math.Round(t.Position.Y).ToString(CI) + " r" + Math.Round(t.Rotation * 180 / Math.PI).ToString(CI));
                        else if (e.Layer.StartsWith("DONATI") || e.Layer.Contains("GPR") || e.Layer.StartsWith("ALT DUZ"))
                            fp.Add("X " + e.Layer + " " + e.GetType().Name);
                    }
                    tr.Commit();
                }
                fp.Sort(StringComparer.Ordinal);
                return fp;
            }
            void Fark(string ad, List<string> a, List<string> b)
            {
                var sa = new HashSet<string>(a); var sbb = new HashSet<string>(b);
                var eksik = a.Where(x => !sbb.Contains(x)).ToList(); var fazla = b.Where(x => !sa.Contains(x)).ToList();
                Log(string.Format("FARK {0}: once={1} sonra={2} kaybolan={3} yeni={4}", ad, a.Count, b.Count, eksik.Count, fazla.Count));
                foreach (var s in eksik.Take(25)) Log("  - " + s);
                foreach (var s in fazla.Take(25)) Log("  + " + s);
            }
            string Yenile()
            {
                var m = kdT.GetMethod("DonatiYenile", SP);
                sw.Restart();
                string r;
                using (doc.LockDocument()) r = (string)m.Invoke(null, new object[] { doc, st4, false, Secim() });
                Log("YENILE ms=" + sw.ElapsedMilliseconds + " -> " + r.Replace("\n", " | "));
                return r;
            }
            ObjectId Ciz(params double[] xy)
            {
                using (doc.LockDocument())
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    var pl = new Polyline();
                    for (int i = 0; i < xy.Length / 2; i++) pl.AddVertexAt(i, new Point2d(xy[2 * i], xy[2 * i + 1]), 0, 0, 0);
                    pl.Layer = "0";
                    ObjectId id = ms.AppendEntity(pl); tr.AddNewlyCreatedDBObject(pl, true);
                    tr.Commit();
                    return id;
                }
            }
            string Cagir(string metot, params ObjectId[] ids)
            {
                string r;
                using (doc.LockDocument()) r = (string)kdT.GetMethod(metot, SP).Invoke(null, new object[] { doc, ids });
                Log(metot + " -> " + r);
                return r;
            }
            int Say(string katman)
            {
                int n = 0;
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in ms) { var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e != null && e.Layer == katman) n++; }
                    tr.Commit();
                }
                return n;
            }

            long seed0 = db.Handseed.Value;
            int toplam0 = Say("KIRIS (BEYKENT)");
            var f0 = Parmak();
            File.WriteAllLines(Environment.GetEnvironmentVariable("KD_RESULT") + ".f0.txt", f0);
            if (Environment.GetEnvironmentVariable("KD_KAYDET") is string kd && kd.Length > 0) db.SaveAs(kd, DwgVersion.Current);
            if (Environment.GetEnvironmentVariable("KD_PNGZ") is string pz && pz.Length > 0) { if (pz != "kutu") Environment.SetEnvironmentVariable("KD_PNGC", pz); Png("z"); }
            if (kdT == null || Environment.GetEnvironmentVariable("KD_YALNIZ_F0") == "1") { Log("COMPLETE (yalniz DENEME2)"); return; }
            Png("0");
            // A) Değişiklik yok: yenileme birebir aynı olmalı.
            Yenile();
            var f1 = Parmak();
            Fark("A(degisiklik yok)", f0, f1);
            Log("A kiris ayni=" + (toplam0 == Say("KIRIS (BEYKENT)")) + " katSiniri=" + Say("KAT SINIRI (BEYKENT)") + " bosluk=" + Say("KALIP BOSLUK (BEYKENT)"));
            // İkinci kez (önbellekten): yine aynı.
            Yenile();
            Fark("A2(onbellek)", f1, Parmak());

            // B) Kat sınırı: kopyanın kat sınırı halkası (en büyük alanlı, kutu içindeki).
            Point2d[] halka = null; double halkaAlan = 0;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                    if (tr.GetObject(id, OpenMode.ForRead) is Polyline pl && pl.Layer == "KAT SINIRI (BEYKENT)" && pl.Closed)
                    {
                        var ex = pl.GeometricExtents; double cx = 0.5 * (ex.MinPoint.X + ex.MaxPoint.X), cy = 0.5 * (ex.MinPoint.Y + ex.MaxPoint.Y);
                        if (cx < box[0] - 100 || cx > box[2] + 100 || cy < box[1] - 100 || cy > box[3] + 100) continue;
                        if (pl.Area > halkaAlan) { halkaAlan = pl.Area; halka = Enumerable.Range(0, pl.NumberOfVertices).Select(i => pl.GetPoint2dAt(i)).ToArray(); }
                    }
                tr.Commit();
            }
            Log(string.Format(CI, "kat siniri halka kose={0} alan={1:0.00} m2", halka?.Length ?? 0, halkaAlan / 10000));
            // En uzun yatay ve düşey kenar: yatayda dışarı 80 cm çıkma (U biçimli açık çizgi), düşeyde 60 cm içeri kırpma (tek çizgi çifti).
            int n = halka.Length; int iy = -1, id2 = -1; double ly = 0, ld = 0;
            for (int i = 0; i < n; i++)
            {
                Point2d a = halka[i], b = halka[(i + 1) % n];
                if (Math.Abs(a.Y - b.Y) < 0.5 && Math.Abs(a.X - b.X) > ly) { ly = Math.Abs(a.X - b.X); iy = i; }
                if (Math.Abs(a.X - b.X) < 0.5 && Math.Abs(a.Y - b.Y) > ld) { ld = Math.Abs(a.Y - b.Y); id2 = i; }
            }
            double mx0 = halka.Average(p => p.X), my0 = halka.Average(p => p.Y);
            {
                Point2d a = halka[iy], b = halka[(iy + 1) % n];
                double xa = Math.Min(a.X, b.X) + 0.25 * ly, xb = Math.Min(a.X, b.X) + 0.75 * ly, y = a.Y;
                double dis = y > my0 ? 1 : -1;
                Log(string.Format(CI, "cikma: yatay kenar y={0:0} x={1:0}..{2:0} disari={3}", y, xa, xb, dis));
                // U: kenardan başlar, 80 cm dışarı, geri kenara (uçlar kenarda).
                ObjectId u = Ciz(xa, y, xa, y + dis * 80, xb, y + dis * 80, xb, y);
                Cagir("KatSiniriYap", u);
            }
            {
                Point2d a = halka[id2], b = halka[(id2 + 1) % n];
                double ya = Math.Min(a.Y, b.Y) + 0.3 * ld, yb = Math.Min(a.Y, b.Y) + 0.7 * ld, x = a.X;
                double ic = x > mx0 ? -1 : 1;
                Log(string.Format(CI, "kirpma: dusey kenar x={0:0} y={1:0}..{2:0} iceri={3}", x, ya, yb, ic));
                // İçeri 60 cm girinti: uçlar kenarın 1 cm gerisinde (uzatma payı sınaması).
                ObjectId u = Ciz(x - ic * 1.0, ya, x + ic * 60, ya, x + ic * 60, yb, x - ic * 1.0, yb);
                Cagir("KatSiniriYap", u);
            }
            // Boşluk: en büyük döşemenin aks kutusunun ortasında 150x100 (dört ayrı çizgi).
            var enb = merkezler[cno].OrderByDescending(t => t.A).First();
            double fy = double.Parse(Environment.GetEnvironmentVariable("KD_BOSY") ?? "0.5", CI);
            double bx = 0.5 * (enb.Q[0] + enb.Q[2]), by = enb.Q[1] + fy * (enb.Q[3] - enb.Q[1]);
            Log(string.Format(CI, "bosluk merkez={0:0},{1:0} doseme kutu={2:0}x{3:0}", bx, by, enb.Q[2] - enb.Q[0], enb.Q[3] - enb.Q[1]));
            Cagir("BoslukYap",
                Ciz(bx - 75, by - 50, bx + 75, by - 50), Ciz(bx + 75, by - 50, bx + 75, by + 50),
                Ciz(bx + 75, by + 50, bx - 75, by + 50), Ciz(bx - 75, by + 50, bx - 75, by - 50));
            Log("B katSiniri=" + Say("KAT SINIRI (BEYKENT)") + " bosluk=" + Say("KALIP BOSLUK (BEYKENT)") + " katman0=" + Say("0"));
            Yenile();
            var f2 = Parmak();
            Fark("B(sinir+bosluk)", f1, f2);
            Png("B");
            // Diğer planların donatısı etkilenmedi mi: kutu dışındaki parmak izi.
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
}
