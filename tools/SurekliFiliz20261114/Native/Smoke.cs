using System;
using System.IO;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class SurekliFilizSmoke
{
 static string result;
 static void Log(string s){File.AppendAllText(result,s+Environment.NewLine);}
 [CommandMethod("SF_DRAW")]
 public void Draw()
 {
  result=Environment.GetEnvironmentVariable("SF_RESULT");
  try {
   var doc=AcApp.DocumentManager.MdiActiveDocument;
   string source=Environment.GetEnvironmentVariable("SF_SOURCE");
   var manager=new PlanIdDrawingManager(new St4Parser().Parse(source));
   var optionType=typeof(PlanIdDrawingManager).Assembly.GetType("ST4PlanIdCiz.KirisAcilimSecenekleri");
   var options=Activator.CreateInstance(optionType,true);
   var draw=typeof(PlanIdDrawingManager).GetMethod("DrawSurekliTemelAcilimlariSecenekli",BindingFlags.NonPublic|BindingFlags.Instance);
   Log("draw="+draw.Invoke(manager,new object[]{doc.Database,doc.Editor,Point3d.Origin,source,options}));
   using(var tr=doc.Database.TransactionManager.StartTransaction()){
    var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForRead);
    foreach(ObjectId id in ms){
     var e=tr.GetObject(id,OpenMode.ForRead);
     if(e is DBText t) Log(string.Format("T|{0}|{1:0.0}|{2:0.0}|{3:0.0}|{4}",t.Layer,t.AlignmentPoint.X,t.AlignmentPoint.Y,t.Height,t.TextString));
     else if(e is Line l && l.Layer.StartsWith("KOLON")) Log(string.Format("K|{0:0.00}|{1:0.00}|{2:0.00}|{3:0.00}",l.StartPoint.X,l.StartPoint.Y,l.EndPoint.X,l.EndPoint.Y));
    }
    tr.Commit();
   }
   doc.Database.SaveAs(Environment.GetEnvironmentVariable("SF_DWG"),DwgVersion.Current);
   Log("COMPLETE");
  }catch(System.Exception ex){Log(ex.ToString());}
 }
}
