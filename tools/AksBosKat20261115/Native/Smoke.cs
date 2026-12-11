using System;
using System.IO;
using System.Collections.Generic;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class AksSmoke
{
 static string result;
 static void Log(string s){File.AppendAllText(result,s+Environment.NewLine);}
 [CommandMethod("AK_DRAW")]
 public void Draw()
 {
  result=Environment.GetEnvironmentVariable("SF_RESULT");
  try {
   var doc=AcApp.DocumentManager.MdiActiveDocument;
   string source=Environment.GetEnvironmentVariable("SF_SOURCE");
   string mode=Environment.GetEnvironmentVariable("AK_MODE")??"plan";
   var manager=new PlanIdDrawingManager(new St4Parser().Parse(source));
   if(mode=="temel") manager.DrawFoundationPlanWithSections(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="kalip") manager.DrawFormworkPlan50(doc.Database,doc.Editor,Point3d.Origin,source);
   else manager.Draw(doc.Database,doc.Editor,Point3d.Origin,source);
   using(var tr=doc.Database.TransactionManager.StartTransaction()){
    var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForRead);
    var kolon=new List<Curve>(); var aks=new List<Line>();
    foreach(ObjectId id in ms){
     var e=tr.GetObject(id,OpenMode.ForRead);
     if(e is Line l && l.Layer.StartsWith("AKS CIZGISI")) aks.Add(l);
     else if(e is Curve c && (e is Polyline || e is Circle) && (c.Layer.StartsWith("KOLON")||c.Layer.StartsWith("PERDE"))) kolon.Add(c);
    }
    foreach(var l in aks){
     double best=1e9;
     var ext=l.GeometricExtents;
     foreach(var c in kolon){
      var ce=c.GeometricExtents;
      if(ce.MaxPoint.X<ext.MinPoint.X-5||ce.MinPoint.X>ext.MaxPoint.X+5||ce.MaxPoint.Y<ext.MinPoint.Y-5||ce.MinPoint.Y>ext.MaxPoint.Y+5) continue;
      var pts=new Point3dCollection(); l.IntersectWith(c,Intersect.OnBothOperands,pts,IntPtr.Zero,IntPtr.Zero);
      if(pts.Count>0){best=0;break;}
      double d=c.GetClosestPointTo(l.GetClosestPointTo(c.StartPoint,false),false).DistanceTo(l.GetClosestPointTo(c.GetClosestPointTo(l.StartPoint,false),false));
      if(c is Polyline pl) for(int i=0;i<pl.NumberOfVertices;i++){var v=pl.GetPoint3dAt(i); d=Math.Min(d,l.GetClosestPointTo(v,false).DistanceTo(v));}
      best=Math.Min(best,d);
     }
     Log(string.Format("A|{0:0.0}|{1:0.0}|{2:0.0}|{3:0.0}|{4:0.00}",l.StartPoint.X,l.StartPoint.Y,l.EndPoint.X,l.EndPoint.Y,best));
    }
    tr.Commit();
   }
   doc.Database.SaveAs(Environment.GetEnvironmentVariable("SF_DWG"),DwgVersion.Current);
   Log("COMPLETE");
  }catch(System.Exception ex){Log(ex.ToString());}
 }
}
