using System; using System.IO; using System.Linq;
using Autodesk.AutoCAD.Runtime; using Autodesk.AutoCAD.DatabaseServices; using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp; using ST4PlanIdCiz;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class CkProbe {
 static string result; static void Log(string s){File.AppendAllText(result,s+Environment.NewLine);}
 [CommandMethod("CK_TARA")]
 public void Tara(){
  result=Environment.GetEnvironmentVariable("SF_RESULT");
  foreach(var f in Directory.EnumerateFiles(Environment.GetEnvironmentVariable("SF_SOURCE"),"*.st4",new EnumerationOptions{RecurseSubdirectories=true,MatchCasing=MatchCasing.CaseInsensitive,IgnoreInaccessible=true})){
   try{
    var m=new St4Parser().Parse(f); int step=m.BeamFloorKeyStep;
    Func<int,int> fl=id=> step>0? id/step : (id>=1000? id/1000: id/100);
    var bs=m.Beams.Where(b=>b.IsWallFlag==0).ToList(); int n=0; string ex="";
    for(int i=0;i<bs.Count;i++)for(int j=i+1;j<bs.Count;j++){
     var x=bs[i];var y=bs[j];
     if(x.FixedAxisId!=y.FixedAxisId||fl(x.BeamId)!=fl(y.BeamId)||x.BeamId==y.BeamId)continue;
     if(Math.Abs(x.Point1KotCm-y.Point1KotCm)<0.5&&Math.Abs(x.Point2KotCm-y.Point2KotCm)<0.5)continue;
     if(new[]{x.StartAxisId,x.EndAxisId}.Intersect(new[]{y.StartAxisId,y.EndAxisId}).Count()==2){n++; if(ex.Length<200) ex+=$" {x.BeamId}({x.Point1KotCm})/{y.BeamId}({y.Point1KotCm})";}
    }
    if(n>0) Log(n+"|"+f+"|"+ex);
   }catch(System.Exception e){Log("ERR|"+f+"|"+e.Message);}
  }
  Log("COMPLETE");
 }
 [CommandMethod("CK_DRAW")]
 public void Draw(){
  result=Environment.GetEnvironmentVariable("SF_RESULT");
  try{
   var doc=AcApp.DocumentManager.MdiActiveDocument; string source=Environment.GetEnvironmentVariable("SF_SOURCE");
   var manager=new PlanIdDrawingManager(new St4Parser().Parse(source));
   string mode=Environment.GetEnvironmentVariable("AK_MODE")??"kalip";
   if(mode=="kalip") manager.DrawFormworkPlan50(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="temel") manager.DrawFoundationPlanWithSections(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="kolon") manager.DrawColumnApplicationPlan50(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="acilim") manager.DrawKirisAcilimlari(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="kapama"){ using(var tr=doc.Database.TransactionManager.StartTransaction()){ var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForWrite); bool ok=manager.DrawKapamaDetayFromSt4(Point3d.Origin,doc.Database,doc.Editor,tr,ms,source); Log("kapama ok="+ok); tr.Commit(); } }
   else manager.Draw(doc.Database,doc.Editor,Point3d.Origin,source);
   using(var tr=doc.Database.TransactionManager.StartTransaction()){
    var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForRead);
    foreach(ObjectId id in ms){ var e=tr.GetObject(id,OpenMode.ForRead);
     if(e is DBText t && (t.Layer.StartsWith("KIRIS ISMI")||t.TextString=="CIFT KIRIS"))
      Log($"T|{t.Layer}|{t.TextString}|{t.Position.X:0.0}|{t.Position.Y:0.0}|{t.AlignmentPoint.X:0.0}|{t.AlignmentPoint.Y:0.0}|{t.Height:0.0}|{t.Rotation*180/Math.PI:0}");
    }
    tr.Commit();
   }
   doc.Database.SaveAs(Environment.GetEnvironmentVariable("SF_DWG"),DwgVersion.Current);
   Log("COMPLETE");
  }catch(System.Exception ex){Log(ex.ToString());}
 }
}
