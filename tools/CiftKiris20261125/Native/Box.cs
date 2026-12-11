using System; using System.IO;
using Autodesk.AutoCAD.Runtime; using Autodesk.AutoCAD.DatabaseServices;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class CkBox {
 [CommandMethod("CK_BOX")]
 public void Box(){
  string result=Environment.GetEnvironmentVariable("SF_RESULT");
  var db=AcApp.DocumentManager.MdiActiveDocument.Database;
  var b=Environment.GetEnvironmentVariable("CK_BOX").Split(',');
  double x0=double.Parse(b[0]),y0=double.Parse(b[1]),x1=double.Parse(b[2]),y1=double.Parse(b[3]);
  using(var tr=db.TransactionManager.StartTransaction()){
   var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
   foreach(ObjectId id in ms){ var e=tr.GetObject(id,OpenMode.ForRead) as Entity; if(e==null) continue;
    Extents3d ex; try{ex=e.GeometricExtents;}catch{continue;}
    if(ex.MaxPoint.X<x0||ex.MinPoint.X>x1||ex.MaxPoint.Y<y0||ex.MinPoint.Y>y1) continue;
    string t=e is DBText d? d.TextString : "";
    File.AppendAllText(result,$"E|{e.GetType().Name}|{e.Layer}|{ex.MinPoint.X:0.0},{ex.MinPoint.Y:0.0}|{ex.MaxPoint.X:0.0},{ex.MaxPoint.Y:0.0}|{t}\n");
   }
   tr.Commit();
  }
 }
}
