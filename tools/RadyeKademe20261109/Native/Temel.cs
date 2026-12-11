using System;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class TemelProbe
{
    static string result;
    static void Log(string s) { File.AppendAllText(result, s + Environment.NewLine); }

    [CommandMethod("TEMEL_DRAW")]
    public void Draw()
    {
        result = Environment.GetEnvironmentVariable("KD_RESULT");
        string src = Environment.GetEnvironmentVariable("KD_SOURCE");
        string dxf = Path.ChangeExtension(Environment.GetEnvironmentVariable("KD_DWG"), ".dxf");
        bool yuz = Environment.GetEnvironmentVariable("KD_100") == "1";
        File.WriteAllText(result, "START\r\n");
        try
        {
            typeof(PlanIdDrawingManager).Assembly.GetType("ST4PlanIdCiz.CommandEntry")?
                .GetMethod("ConfigureNtsNextGenOverlay", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            var model = new St4Parser().Parse(src);
            Log("BaseKotu=" + model.BuildingBaseKotu);
            foreach (var sf in model.SlabFoundations)
                Log(string.Format("RADYE {0} t={1} bot={2} ax {3}-{4} / {5}-{6}", sf.Name, sf.ThicknessCm, sf.BottomLevelM, sf.AxisX1, sf.AxisX2, sf.AxisY1, sf.AxisY2));
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            using (doc.LockDocument())
                new PlanIdDrawingManager(model).DrawFoundationPlanWithSections(db, doc.Editor, Point3d.Origin, src,
                    yuz ? TemelFoundationPlanScale.Hundred : TemelFoundationPlanScale.Fifty);
            db.DxfOut(dxf, 16, DwgVersion.Current);
            Log("DXF " + dxf);
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }
}
