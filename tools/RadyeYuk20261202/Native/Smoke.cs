using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class RadyeYukSmoke
{
 [CommandMethod("RY_DRAW")]
 public void Draw()
 {
  string result=Environment.GetEnvironmentVariable("SF_RESULT");
  void Log(string s){File.AppendAllText(result,s+Environment.NewLine);}
  try {
   var doc=AcApp.DocumentManager.MdiActiveDocument;
   string source=Environment.GetEnvironmentVariable("SF_SOURCE");
   var manager=new PlanIdDrawingManager(new St4Parser().Parse(source));
   manager.DrawFoundationPlanWithSections(doc.Database,doc.Editor,Point3d.Origin,source);
   using(var tr=doc.Database.TransactionManager.StartTransaction()){
    var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForRead);
    foreach(ObjectId id in ms){
     if(tr.GetObject(id,OpenMode.ForRead) is DBText t && (t.TextString.StartsWith("RD-")||t.TextString.Contains("kN/m")))
      Log(t.Layer+"|"+t.TextString+"|"+t.Position.X.ToString("0")+","+t.Position.Y.ToString("0"));
    }
    tr.Commit();
   }
   doc.Database.SaveAs(Environment.GetEnvironmentVariable("SF_DWG"),DwgVersion.Current);
   Log("COMPLETE");
  }catch(System.Exception ex){Log(ex.ToString());}
 }
}
