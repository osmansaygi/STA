using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

// Mantar ilave: yüklü Plan DLL'iyle MANTARDOSEME (formsuz) + GPR mantar kiriş okuma dökümü.
public class MiRun
{
    static void Log(string s) => File.AppendAllText(Environment.GetEnvironmentVariable("MI_RESULT"), s + Environment.NewLine);

    [CommandMethod("MI_RUN")]
    public static void Run()
    {
        try
        {
            var plan = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + plan.Location);
            string st4 = Environment.GetEnvironmentVariable("MI_ST4");
            bool ilavesiz = Environment.GetEnvironmentVariable("MI_ILAVESIZ") == "1";
            var bfS = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
            plan.GetTypes().First(t => t.Name == "CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", bfS)?.Invoke(null, null);

            var parserT = plan.GetType("ST4AksCizCSharp.St4Parser", true);
            var model = parserT.GetMethod("Parse").Invoke(Activator.CreateInstance(parserT), new object[] { st4 });
            plan.GetType("ST4PlanIdCiz.GprYapiAksLabels", true).GetMethod("TryMergeFromGprBesideSt4", bfS)?.Invoke(null, new object[] { st4, model });

            var zimT = plan.GetType("ST4PlanIdCiz.GprZimbalamaParser", true);
            var zim = (IList)zimT.GetMethod("TryReadMantar").Invoke(null, new object[] { st4, null });

            object ayar = null;
            var kirT = plan.GetType("ST4PlanIdCiz.GprMantarKirisParser", false);
            if (kirT != null && !ilavesiz)
            {
                var kir = (IList)kirT.GetMethod("TryRead").Invoke(null, new object[] { st4, null });
                Log("gprKiris=" + kir.Count);
                foreach (var k in kir)
                {
                    var t = k.GetType(); Func<string, object> f = n => t.GetField(n).GetValue(k);
                    Log(string.Format(System.Globalization.CultureInfo.InvariantCulture, "  {0} kat={1} no={2} D={3} B={4} ustSol={5} altSol={6} ac={7} ustSag={8} altSag={9} | {10}",
                        f("Ad"), f("KatKisa"), f("No"), f("DCm"), f("BCm"), f("AsUstSol"), f("AsAltSol"), f("AsAciklik"), f("AsUstSag"), f("AsAltSag"), f("Donati")));
                }
                var formT = plan.GetType("ST4PlanIdCiz.MantarIlaveAyarForm", true);
                ayar = formT.GetMethod("KayitliAyar", bfS).Invoke(null, new object[] { kir, st4 });
                var at = ayar.GetType();
                void Set(string n, string env) { string v = Environment.GetEnvironmentVariable(env); if (!string.IsNullOrEmpty(v)) at.GetField(n).SetValue(ayar, int.Parse(v)); }
                foreach (string cift in (Environment.GetEnvironmentVariable("MI_BOOL") ?? "").Split(new[] { (char)44 }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] kv = cift.Split((char)61);
                    at.GetField(kv[0]).SetValue(ayar, kv[1] == "1");
                }
                foreach (string alanAdi in (Environment.GetEnvironmentVariable("MI_NULL") ?? "").Split(new[] { (char)44 }, StringSplitOptions.RemoveEmptyEntries))
                    at.GetField(alanAdi).SetValue(ayar, null);
{ string iar = Environment.GetEnvironmentVariable("MI_ILAVEAR"); if (!string.IsNullOrEmpty(iar)) at.GetField("IlaveAralikCm").SetValue(ayar, int.Parse(iar)); }
                                Set("AltCapMm", "MI_ALTCAP"); Set("AltAralikCm", "MI_ALTAR"); Set("UstCapMm", "MI_USTCAP"); Set("UstAralikCm", "MI_USTAR");
                Log(string.Format("ayar alt ø{0}/{1} ust ø{2}/{3} oran {4} caplar {5}", at.GetField("AltCapMm").GetValue(ayar), at.GetField("AltAralikCm").GetValue(ayar),
                    at.GetField("UstCapMm").GetValue(ayar), at.GetField("UstAralikCm").GetValue(ayar), at.GetField("UstBoyOrani").GetValue(ayar),
                    string.Join(",", ((System.Collections.Generic.List<int>)at.GetField("Caplar").GetValue(ayar)))));
            }

            var flagsT = plan.GetType("ST4PlanIdCiz.Kalip50LayoutFlags", true);
            var ctor = flagsT.GetConstructors().OrderByDescending(c => c.GetParameters().Length).First();
            var ps = ctor.GetParameters();
            var vals = ps.Select(p => p.DefaultValue == DBNull.Value ? null : p.DefaultValue).ToArray();
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].Name == "includeMushroomBeams") vals[i] = true;
                if (ps[i].Name == "copiesPerFloor") vals[i] = 3;
                if (ps[i].Name == "mantarZimbalama") vals[i] = zim;
                if (ps[i].Name == "mantarIlave") vals[i] = ayar;
            }
            object flags = ctor.Invoke(vals);

            var mgrT = plan.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            var mgr = Activator.CreateInstance(mgrT, model);
            var scaleT = plan.GetType("ST4PlanIdCiz.KalipPlanScale", true);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var draw = mgrT.GetMethod("DrawFormworkPlan50");
            var dps = draw.GetParameters();
            var dv = dps.Select(p => p.HasDefaultValue ? p.DefaultValue : null).ToArray();
            dv[0] = doc.Database; dv[1] = doc.Editor; dv[2] = new Point3d(0, 0, 0); dv[3] = st4; dv[4] = Enum.Parse(scaleT, "Fifty");
            for (int i = 0; i < dps.Length; i++)
            {
                if (dps[i].Name == "completionMessageCmdTag") dv[i] = "MANTARDOSEME";
                if (dps[i].Name == "layoutFlags") dv[i] = flags;
            }
            draw.Invoke(mgr, dv);

            var say = new System.Collections.Generic.SortedDictionary<string, int>();
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    string k = e.Layer + "|" + e.GetType().Name;
                    say[k] = say.TryGetValue(k, out int n) ? n + 1 : 1;
                }
                tr.Commit();
            }
            foreach (var kv in say) Log("say " + kv.Key + "=" + kv.Value);
            Log("OK");
        }
        catch (System.Exception ex)
        {
            Log("HATA " + (ex.InnerException ?? ex));
        }
    }
}

// Mantar ilave kutularını Yardımcı RADYEILAVE ile çubuğa çevirir (MI_WIN="x0,y0,x1,y1" penceresindeki KUTU nesneleri).
public class MiCubuk
{
    [CommandMethod("MI_CUBUK")]
    public static void Cubuk()
    {
        string res = Environment.GetEnvironmentVariable("MI_RESULT");
        try
        {
            var yard = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Yardimci"));
            File.AppendAllText(res, "Yardimci=" + yard.Location + Environment.NewLine);
            var bf = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public;
            var setT = yard.GetType("ST4Yardimci.RadyeTemelDonatiSettings", true);
            setT.GetMethod("EnsureLoaded", bf).Invoke(null, null);
            setT.GetProperty("Duzenle", bf)?.SetValue(null, Environment.GetEnvironmentVariable("MI_DUZEN") == "1");
            setT.GetProperty("Olcek100", bf)?.SetValue(null, false);
            setT.GetProperty("IlaveGonye", bf)?.SetValue(null, true);
            var w = Environment.GetEnvironmentVariable("MI_WIN").Split(',').Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var ids = new System.Collections.Generic.List<ObjectId>();
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    if (!e.Layer.StartsWith("TEMEL ILAVE KUTU")) continue;
                    Extents3d x; try { x = e.GeometricExtents; } catch { continue; }
                    if (x.MinPoint.X < w[0] || x.MinPoint.Y < w[1] || x.MaxPoint.X > w[2] || x.MaxPoint.Y > w[3]) continue;
                    ids.Add(id);
                }
                tr.Commit();
            }
            File.AppendAllText(res, "kutuNesne=" + ids.Count + Environment.NewLine);
            var runT = yard.GetType("ST4Yardimci.RadyeIlaveRunner", true);
            runT.GetField("TestIds", bf).SetValue(null, ids);
            runT.GetMethod("RunInteractive", bf).Invoke(null, null);
            File.AppendAllText(res, "CUBUK OK" + Environment.NewLine);
        }
        catch (System.Exception ex) { File.AppendAllText(res, "CUBUK HATA " + (ex.InnerException ?? ex) + Environment.NewLine); }
    }
}
