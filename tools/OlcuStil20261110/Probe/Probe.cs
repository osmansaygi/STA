using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Globalization;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// Ölçü stili adlandırma regresyonu (Core Console). Sonuç OS_RESULT dosyasına.
public class OlcuStilProbe
{
    const BindingFlags SP = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
    static readonly CultureInfo IC = CultureInfo.InvariantCulture;
    static void Log(string s) => File.AppendAllText(Environment.GetEnvironmentVariable("OS_RESULT"), s + Environment.NewLine);
    static Assembly Asm(string p) => AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith(p));

    [CommandMethod("OS_KIRIS")]
    public static void Kiris()
    {
        try
        {
            var plan = Asm("ST4_Plan_ID_Ciz");
            var doc = AcApp.DocumentManager.MdiActiveDocument; var db = doc.Database;
            Log("Plan=" + plan.GetName().Name + " p100=" + Environment.GetEnvironmentVariable("OS_P100"));
            var parserT = plan.GetType("ST4AksCizCSharp.St4Parser", true);
            var mgrT = plan.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            var optT = plan.GetType("ST4PlanIdCiz.KirisAcilimSecenekleri", true);
            plan.GetTypes().First(t => t.Name == "CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", SP)?.Invoke(null, null);
            string st4 = Environment.GetEnvironmentVariable("OS_ST4");
            object model = parserT.GetMethod("Parse").Invoke(Activator.CreateInstance(parserT), new object[] { st4 });
            object mgr = Activator.CreateInstance(mgrT, model);
            object opt = Activator.CreateInstance(optT, true);
            optT.GetField("Antetli")?.SetValue(opt, false);
            long h0 = db.Handseed.Value;
            using (doc.LockDocument())
            {
                object ok = mgrT.GetMethod("DrawKirisAcilimlariSecenekli", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(mgr, new object[] { db, doc.Editor, Point3d.Origin, st4, opt });
                Log("ok=" + ok);
                if (Environment.GetEnvironmentVariable("OS_P100") == "1")
                {
                    var po = plan.GetType("BeykentOrtak.PaftaOlcek", true);
                    object n = po.GetMethod("BuyutYeni", SP).Invoke(null, new object[] { db, h0, Point3d.Origin, 2.0, null });
                    Log("buyutulen=" + n);
                }
            }
            DumpDims(db);
            DumpStyles(db);
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }

    static void DumpDims(Database db)
    {
        var dimClass = RXObject.GetClass(typeof(Dimension));
        var rows = new List<string>(); var adet = new SortedDictionary<string, int>();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in ms)
            {
                if (!id.ObjectClass.IsDerivedFrom(dimClass)) continue;
                var d = (Dimension)tr.GetObject(id, OpenMode.ForRead);
                string st = d.DimensionStyleName;
                adet[st] = adet.TryGetValue(st, out int k) ? k + 1 : 1;
                double deger = d.Measurement * d.Dimlfac;
                rows.Add(string.Format(IC, "{0:F2}|txt={1:F2}|asz={2:F2}|exe={3:F2}|x={4:F0},y={5:F0}", deger, d.Dimtxt * d.Dimscale,
                    d.Dimasz * d.Dimscale, d.Dimexe * d.Dimscale, d.TextPosition.X, d.TextPosition.Y));
            }
            tr.Commit();
        }
        foreach (var p in adet) Log("STIL " + p.Key + " x" + p.Value);
        rows.Sort(StringComparer.Ordinal);
        File.WriteAllLines(Environment.GetEnvironmentVariable("OS_RESULT") + ".dims", rows);
        Log("dims=" + rows.Count);
    }

    static void DumpStyles(Database db)
    {
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var t = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            foreach (ObjectId id in t)
            {
                var r = (DimStyleTableRecord)tr.GetObject(id, OpenMode.ForRead);
                Log(string.Format(IC, "DIMSTYLE {0} lfac={1} scale={2} txt={3} asz={4} tsz={5}", r.Name, r.Dimlfac, r.Dimscale, r.Dimtxt, r.Dimasz, r.Dimtsz));
            }
            var ts = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            foreach (ObjectId id in ts) Log("TEXTSTYLE " + ((TextStyleTableRecord)tr.GetObject(id, OpenMode.ForRead)).Name);
            tr.Commit();
        }
    }

    /// <summary>Eski adlı stiller + ölçü; Plan'daki OlcuStilAdlari.CizimiTasi sonrası adlar ve ölçünün stili.</summary>
    [CommandMethod("OS_TASI")]
    public static void Tasi()
    {
        try
        {
            var plan = Asm("ST4_Plan_ID_Ciz");
            var doc = AcApp.DocumentManager.MdiActiveDocument; var db = doc.Database;
            ObjectId dimId;
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var t = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForWrite);
                ObjectId s25 = ObjectId.Null;
                foreach (string n in new[] { "PLAN_OLCU_25", "PLAN_OLCU 25", "AKS_OLCU", "PLAN_OLCU_DETAY", "DONATI OKU (BEYKENT)", "OZEL_STIL" })
                {
                    var r = new DimStyleTableRecord { Name = n, Dimtxt = 7 };
                    ObjectId id = t.Add(r); tr.AddNewlyCreatedDBObject(r, true);
                    if (n == "PLAN_OLCU_25") s25 = id;
                }
                var tst = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForWrite);
                var tr0 = new TextStyleTableRecord { Name = "ETRIYE_OLCU_YAZI" }; tst.Add(tr0); tr.AddNewlyCreatedDBObject(tr0, true);
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                var dim = new AlignedDimension(new Point3d(0, 0, 0), new Point3d(100, 0, 0), new Point3d(50, 20, 0), "", s25);
                dimId = ms.AppendEntity(dim); tr.AddNewlyCreatedDBObject(dim, true);
                tr.Commit();
            }
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                plan.GetType("BeykentOrtak.OlcuStilAdlari", true).GetMethod("CizimiTasi", SP).Invoke(null, new object[] { tr, db });
                tr.Commit();
            }
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var d = (Dimension)tr.GetObject(dimId, OpenMode.ForRead);
                Log("dim stili=" + d.DimensionStyleName + " dimtxt=" + d.Dimtxt.ToString(IC));
                tr.Commit();
            }
            DumpStyles(db);
            var ad = plan.GetType("BeykentOrtak.OlcuStilAdlari", true);
            foreach (string n in new[] { "OLCU ACILIM 50-25 (BEYKENT)", "OLCU DONATI 50 (BEYKENT)", "OLCU AKS 100 (BEYKENT)", "OLCU ISKELE 50-100 (BEYKENT)", "PLAN_OLCU_DONATI 25", "OZEL" })
                Log("P100 " + n + " -> " + (ad.GetMethod("Pafta100", SP).Invoke(null, new object[] { n }) ?? "null")
                    + " | D25 -> " + ad.GetMethod("Detay25", SP).Invoke(null, new object[] { n })
                    + " | 50-25? " + ad.GetMethod("Pafta50Detay25", SP).Invoke(null, new object[] { n }));
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }

    /// <summary>Yardımcı: standart stiller + 1/100 stilleri ayardan; eski adlı ayar kaydının taşınması.</summary>
    [CommandMethod("OS_YARD")]
    public static void Yard()
    {
        try
        {
            var y = Asm("ST4_Yardimci");
            var doc = AcApp.DocumentManager.MdiActiveDocument; var db = doc.Database;
            var bds = y.GetType("ST4Yardimci.BaDimensionStyles", true);
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                bds.GetMethod("EnsureStandards", SP).Invoke(null, new object[] { tr, db });
                foreach (string n in new[] { "OLCU ACILIM 100-25 (BEYKENT)", "OLCU DETAY 100-25 (BEYKENT)", "OLCU DONATI 100-50 (BEYKENT)", "OLCU ETRIYE 100-25 (BEYKENT)", "PLAN_OLCU_25" })
                    Log("Ensure " + n + " -> " + (((ObjectId)bds.GetMethod("Ensure", SP).Invoke(null, new object[] { tr, db, n })).IsNull ? "NULL" : "ok"));
                tr.Commit();
            }
            DumpStyles(db);
            var dosyaT = y.GetType("BeykentOrtak.BeykentStilDosya", true);
            var olcuT = y.GetType("BeykentOrtak.OlcuAyar", true);
            object dosya = Activator.CreateInstance(dosyaT, true);
            object o = Activator.CreateInstance(olcuT, true);
            olcuT.GetField("Ad").SetValue(o, "PLAN_OLCU_25"); olcuT.GetField("YaziYuksekligi").SetValue(o, 11.0);
            olcuT.GetField("YaziStili").SetValue(o, "ETRIYE_OLCU_YAZI");
            var liste = dosyaT.GetField("OlcuStilleri").GetValue(dosya); liste.GetType().GetMethod("Add").Invoke(liste, new[] { o });
            object sonuc = y.GetType("BeykentOrtak.BeykentStilAyar", true).GetMethod("Tamamla", SP).Invoke(null, new[] { dosya });
            int say = 0;
            foreach (object x in (System.Collections.IEnumerable)dosyaT.GetField("OlcuStilleri").GetValue(sonuc))
            {
                say++;
                Log(string.Format(IC, "AYAR {0} yazi={1} olcek={2} buyutme={3} yaziStili={4}", olcuT.GetField("Ad").GetValue(x),
                    olcuT.GetField("YaziYuksekligi").GetValue(x), olcuT.GetField("Olcek").GetValue(x), olcuT.GetField("Buyutme").GetValue(x),
                    olcuT.GetField("YaziStili").GetValue(x)));
            }
            Log("ayar adet=" + say);
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
}
