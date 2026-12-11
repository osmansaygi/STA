using System;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class BinaProbe
{
    [CommandMethod("BINA_DRAW")]
    public void Draw()
    {
        string result = Environment.GetEnvironmentVariable("KD_RESULT");
        string src = Environment.GetEnvironmentVariable("KD_SOURCE");
        string dxf = Path.ChangeExtension(Environment.GetEnvironmentVariable("KD_DWG"), ".dxf");
        File.WriteAllText(result, "START\r\n");
        try
        {
            typeof(PlanIdDrawingManager).Assembly.GetType("ST4PlanIdCiz.CommandEntry")?
                .GetMethod("ConfigureNtsNextGenOverlay", BindingFlags.NonPublic | BindingFlags.Static)?.Invoke(null, null);
            var model = new St4Parser().Parse(src);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            bool ok;
            using (doc.LockDocument())
                ok = new PlanIdDrawingManager(model).DrawBinaGorunusHepsi(db, doc.Editor, Point3d.Origin, src);
            File.AppendAllText(result, "ok=" + ok + "\r\n");
            db.DxfOut(dxf, 16, DwgVersion.Current);
            File.AppendAllText(result, "COMPLETE\r\n");
        }
        catch (System.Exception ex) { File.AppendAllText(result, "FAIL " + ex + "\r\n"); }
    }
}
