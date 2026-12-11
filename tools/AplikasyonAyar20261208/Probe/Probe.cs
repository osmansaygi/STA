using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using SD = System.Drawing;

// KOLONST4 ayar düğmeleri denemesi: üç form PNG + aplikasyon (düşey + kapama) çizimi.
// Ortam: AP_OUT (çıktı öneki), AP_ST4, AP_O25 (1/0), AP_FORM (1/0).
public class AplProbe
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static string Out => Environment.GetEnvironmentVariable("AP_OUT");
    static void Log(string t) => File.AppendAllText(Out + ".txt", t + Environment.NewLine);

    static void FormPng(Assembly asm, string type, object[] args, string ad)
    {
        var t = asm.GetType("ST4PlanIdCiz." + type, true);
        var ctor = t.GetConstructors(All).First(c => c.GetParameters().Length == args.Length);
        using (var form = (Form)ctor.Invoke(args))
        {
            form.StartPosition = FormStartPosition.Manual; form.Location = new SD.Point(0, 0);
            form.Show(); Application.DoEvents();
            using (var bmp = new SD.Bitmap(form.Width, form.Height))
            { form.DrawToBitmap(bmp, new SD.Rectangle(0, 0, bmp.Width, bmp.Height)); bmp.Save(Out + "_" + ad + ".png"); }
            form.Close();
        }
        Log("FORM " + ad + " OK");
    }

    [CommandMethod("APL_TEST")]
    public static void Run()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + asm.Location);
            if (Environment.GetEnvironmentVariable("AP_FORM") == "1")
            {
                FormPng(asm, "KolonApplicationForm", new object[] { true }, "aplikasyon");
                FormPng(asm, "KolonDuseyForm", new object[] { true, false }, "dusey_ayar");
                FormPng(asm, "KapamaPerdeForm", new object[] { true }, "kapama_ayar");
                FormPng(asm, "KolonDuseyForm", new object[0], "dusey_normal");
                FormPng(asm, "KapamaPerdeForm", new object[0], "kapama_normal");
            }
            bool o25 = Environment.GetEnvironmentVariable("AP_O25") == "1";
            asm.GetType("ST4PlanIdCiz.CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", All)?.Invoke(null, null);
            string st4 = Environment.GetEnvironmentVariable("AP_ST4");
            var parser = Activator.CreateInstance(asm.GetType("ST4AksCizCSharp.St4Parser"));
            var model = parser.GetType().GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { st4 });
            var mt = asm.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            var manager = Activator.CreateInstance(mt, model);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            var scaleT = asm.GetType("ST4PlanIdCiz.KolonApplicationPlanScale", true);
            var m = mt.GetMethod("DrawColumnApplicationPlan", All);
            using (doc.LockDocument())
            {
                m.Invoke(manager, new object[] { db, doc.Editor, Point3d.Origin, st4, Enum.Parse(scaleT, "Fifty"), false,
                    true, true, true, true, o25 });
                using (var tr = db.TransactionManager.StartTransaction())
                {
                    var btr = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    int n = 0;
                    foreach (ObjectId id in btr)
                    {
                        n++;
                        var e = tr.GetObject(id, OpenMode.ForRead);
                        string s = e is DBText t ? t.TextString : e is MText mx ? mx.Contents : null;
                        if (s != null && (s.Contains("OLCEK") || s.Contains("ÖLÇEK") || s.Contains("KOLON DETAY")))
                            Log("TXT " + s.Replace("\n", " ") + " @" + ((Entity)e).GeometricExtents.MinPoint.X.ToString("F0", CultureInfo.InvariantCulture));
                    }
                    Log("ENT=" + n);
                    tr.Commit();
                }
            }
            Log("DONE");
        }
        catch (System.Exception ex) { Log("ERR " + ex); }
    }
}
