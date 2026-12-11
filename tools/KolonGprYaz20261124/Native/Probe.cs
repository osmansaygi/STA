using System; using System.IO; using System.Linq; using System.Reflection; using System.Collections;
using Autodesk.AutoCAD.Runtime; using Autodesk.AutoCAD.DatabaseServices; using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp; using ST4PlanIdCiz;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class GprDuzeltProbe
{
    static string result;
    static void Log(string s) { File.AppendAllText(result, s + Environment.NewLine); }

    /// <summary>GPRDUZELT ile aynÄ± akÄ±ÅŸ (onay sorusu yok).</summary>
    [CommandMethod("GPRDUZELT_TEST")]
    public void Run()
    {
        result = Environment.GetEnvironmentVariable("KG_RESULT");
        File.WriteAllText(result, "START\r\n");
        try
        {
            var asm = typeof(PlanIdDrawingManager).Assembly;
            var ce = asm.GetType("ST4PlanIdCiz.CommandEntry");
            ce.GetMethod("ConfigureNtsNextGenOverlay", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            var doc = AcApp.DocumentManager.MdiActiveDocument; var db = doc.Database;
            foreach (string src in Environment.GetEnvironmentVariable("KG_SOURCES").Split(';'))
            {
                int n0 = Count(db); var t0 = DateTime.Now;
                var model = new St4Parser().Parse(src);
                object[] ak = { doc, src, model, null, null };
                IList kolon, kiris;
                using (doc.LockDocument())
                {
                    kolon = (IList)ce.GetMethod("GprDuzeltKolon", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, ak);
                    object[] ab = { doc, src, null };
                    kiris = (IList)ce.GetMethod("GprDuzeltKiris", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, ab);
                    Log($"{Path.GetFileName(src)} sure={(DateTime.Now - t0).TotalSeconds:0.0}s msNesne {n0}->{Count(db)} kolon={kolon.Count} kiris={kiris.Count} yolK={ak[4]} yolB={ab[2]}");
                    var ozet = typeof(PlanIdDrawingManager).GetMethod("KirisDegisiklikOzet", BindingFlags.NonPublic | BindingFlags.Static);
                    foreach (var d in kiris) Log("  KIRIS " + d.GetType().GetField("Etiket").GetValue(d) + ": " + ozet.Invoke(null, new[] { d }));
                    foreach (var d in kolon) Log("  KOLON " + d.GetType().GetField("Anahtar").GetValue(d) + ": " + d.GetType().GetField("EskiDonati").GetValue(d) + " -> " + d.GetType().GetField("YeniDonati").GetValue(d));
                    typeof(PlanIdDrawingManager).GetMethod("GprDegisiklikUygula", BindingFlags.NonPublic | BindingFlags.Static)
                        .Invoke(null, new object[] { null, (string)ak[4] ?? (string)ab[2], kolon, kiris });
                }
            }
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
    static int Count(Database db)
    {
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            int n = btr.Cast<ObjectId>().Count(); tr.Commit(); return n;
        }
    }
}

