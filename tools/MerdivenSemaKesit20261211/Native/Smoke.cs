using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;
using ST4PlanIdCiz;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;

// Eğimli döşeme kesiti sınaması: KALIP50 / plan çizer, tüm varlıkları (blok içleri dünya koordinatında) döker, istenen bölgelerin PNG'sini alır.
public class EgSmoke
{
 static string result;
 static void Log(string s){File.AppendAllText(result,s+Environment.NewLine);}
 static readonly CultureInfo IC=CultureInfo.InvariantCulture;
 static string F(double v)=>Math.Round(v,1).ToString("0.0",IC);

 static void Collect(Transaction tr, BlockTableRecord btr, Matrix3d xf, List<Entity> outList, int depth)
 {
  foreach(ObjectId id in btr){
   var e=tr.GetObject(id,OpenMode.ForRead) as Entity; if(e==null) continue;
   if(e is BlockReference br && depth<6){
    var def=(BlockTableRecord)tr.GetObject(br.BlockTableRecord,OpenMode.ForRead);
    if(!def.IsLayout){ Collect(tr,def,xf*br.BlockTransform,outList,depth+1); continue; }
   }
   if(xf.IsEqualTo(Matrix3d.Identity)) outList.Add(e);
   else { try{ var c=e.GetTransformedCopy(xf); outList.Add(c);}catch{} }
  }
 }

 static string Key(Entity e)
 {
  string t=e.GetType().Name, l=e.Layer;
  switch(e){
   case Line ln: return $"{t}|{l}|{F(ln.StartPoint.X)},{F(ln.StartPoint.Y)}|{F(ln.EndPoint.X)},{F(ln.EndPoint.Y)}";
   case Polyline pl: { var s=string.Join(";",Enumerable.Range(0,pl.NumberOfVertices).Select(i=>{var p=pl.GetPoint2dAt(i);return F(p.X)+","+F(p.Y);})); return $"{t}|{l}|{s}"; }
   case DBText tx: return $"{t}|{l}|{tx.TextString}|{F(tx.Position.X)},{F(tx.Position.Y)}";
   case MText mt: return $"{t}|{l}|{mt.Contents}|{F(mt.Location.X)},{F(mt.Location.Y)}";
   case Circle c: return $"{t}|{l}|{F(c.Center.X)},{F(c.Center.Y)}|{F(c.Radius)}";
   case Dimension d: return $"{t}|{l}|{d.DimensionText}|{F(d.TextPosition.X)},{F(d.TextPosition.Y)}";
   default: try{ var x=e.GeometricExtents; return $"{t}|{l}|{F(x.MinPoint.X)},{F(x.MinPoint.Y)}|{F(x.MaxPoint.X)},{F(x.MaxPoint.Y)}";}catch{return $"{t}|{l}";}
  }
 }

 [CommandMethod("EG_DRAW")]
 public void Draw()
 {
  result=Environment.GetEnvironmentVariable("SF_RESULT");
  try {
   var doc=AcApp.DocumentManager.MdiActiveDocument;
   string source=Environment.GetEnvironmentVariable("SF_SOURCE");
   string mode=Environment.GetEnvironmentVariable("EG_MODE")??"kalip";
   var manager=new PlanIdDrawingManager(new St4Parser().Parse(source));
   if(mode=="kalip100"){ manager.DrawFormworkPlan50(doc.Database,doc.Editor,Point3d.Origin,source,KalipPlanScale.Hundred); }
   else if(mode=="kalip") manager.DrawFormworkPlan50(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="temel") manager.DrawFoundationPlanWithSections(doc.Database,doc.Editor,Point3d.Origin,source);
   else if(mode=="gorunus") manager.DrawBinaGorunusHepsi(doc.Database,doc.Editor,Point3d.Origin,source);
   else manager.Draw(doc.Database,doc.Editor,Point3d.Origin,source);
   var ents=new List<Entity>();
   using(var tr=doc.Database.TransactionManager.StartTransaction()){
    var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(doc.Database),OpenMode.ForRead);
    Collect(tr,ms,Matrix3d.Identity,ents,0);
    var keys=ents.Select(Key).OrderBy(k=>k,StringComparer.Ordinal).ToList();
    File.WriteAllLines(Environment.GetEnvironmentVariable("SF_DUMP"),keys);
    Log("ENT "+keys.Count);
    // Kesit çizgisi kümeleri (bölge seçimi için)
    foreach(var e in ents.Where(x=>x.Layer.ToUpperInvariant().Contains("KESIT CIZGISI"))){
     try{var x=e.GeometricExtents; Log($"KC|{F(x.MinPoint.X)},{F(x.MinPoint.Y)}|{F(x.MaxPoint.X)},{F(x.MaxPoint.Y)}");}catch{}
    }
    string png=Environment.GetEnvironmentVariable("EG_PNG");
    if(!string.IsNullOrEmpty(png)) foreach(var spec in png.Split('|')) Render(ents,spec);
    tr.Commit();
   }
   doc.Database.SaveAs(Environment.GetEnvironmentVariable("SF_DWG"),DwgVersion.Current);
   Log("COMPLETE");
  }catch(System.Exception ex){Log(ex.ToString());}
 }

 static void Render(List<Entity> ents, string spec)
 {
  var p=spec.Split(',');
  double x0=double.Parse(p[0],IC),y0=double.Parse(p[1],IC),x1=double.Parse(p[2],IC),y1=double.Parse(p[3],IC);
  string file=p[4];
  const double px=2400; double k=px/(x1-x0); int W=(int)px, H=Math.Max(50,(int)((y1-y0)*k));
  using var bmp=new System.Drawing.Bitmap(W,H);
  using var g=System.Drawing.Graphics.FromImage(bmp);
  g.Clear(System.Drawing.Color.FromArgb(33,40,48));
  System.Drawing.PointF P(double x,double y)=>new System.Drawing.PointF((float)((x-x0)*k),(float)((y1-y)*k));
  System.Drawing.Color C(Entity e){
   string l=e.Layer.ToUpperInvariant();
   if(l.Contains("KESIT CIZGISI")) return System.Drawing.Color.White;
   if(l.Contains("TARAMA")) return System.Drawing.Color.FromArgb(90,90,90);
   if(l.Contains("KOLON")) return System.Drawing.Color.LimeGreen;
   if(l.Contains("KIRIS")) return System.Drawing.Color.Yellow;
   if(l.Contains("DOSEME")) return System.Drawing.Color.Orange;
   if(l.Contains("OLCU")||l.Contains("KOT")) return System.Drawing.Color.IndianRed;
   if(l.Contains("AKS")) return System.Drawing.Color.SteelBlue;
   return System.Drawing.Color.Gray;
  }
  foreach(var e in ents){
   Extents3d ex; try{ex=e.GeometricExtents;}catch{continue;}
   if(ex.MaxPoint.X<x0||ex.MinPoint.X>x1||ex.MaxPoint.Y<y0||ex.MinPoint.Y>y1) continue;
   if(e is Hatch) continue;
   using var pen=new System.Drawing.Pen(C(e),1f);
   if(e is Line ln) g.DrawLine(pen,P(ln.StartPoint.X,ln.StartPoint.Y),P(ln.EndPoint.X,ln.EndPoint.Y));
   else if(e is Polyline pl) for(int i=1;i<pl.NumberOfVertices+(pl.Closed?1:0);i++){var a=pl.GetPoint2dAt(i-1);var b=pl.GetPoint2dAt(i%pl.NumberOfVertices);g.DrawLine(pen,P(a.X,a.Y),P(b.X,b.Y));}
   else if(e is Circle c){var q=P(c.Center.X-c.Radius,c.Center.Y+c.Radius); g.DrawEllipse(pen,q.X,q.Y,(float)(2*c.Radius*k),(float)(2*c.Radius*k));}
   else if(e is DBText t){
    float fh=Math.Max(6f,(float)(t.Height*k));
    using var f=new System.Drawing.Font("Arial",fh,System.Drawing.GraphicsUnit.Pixel);
    using var br=new System.Drawing.SolidBrush(System.Drawing.Color.LightGreen);
    var c0=P(0.5*(ex.MinPoint.X+ex.MaxPoint.X),0.5*(ex.MinPoint.Y+ex.MaxPoint.Y));
    var st=g.Save(); g.TranslateTransform(c0.X,c0.Y); g.RotateTransform((float)(-t.Rotation*180.0/Math.PI));
    var sz=g.MeasureString(t.TextString,f); g.DrawString(t.TextString,f,br,-sz.Width/2f,-sz.Height/2f); g.Restore(st);
   }
   else if(e is MText mt){
    float fh=Math.Max(6f,(float)(mt.TextHeight*k));
    using var f=new System.Drawing.Font("Arial",fh,System.Drawing.GraphicsUnit.Pixel);
    using var br=new System.Drawing.SolidBrush(System.Drawing.Color.LightGreen);
    g.DrawString(mt.Text,f,br,P(ex.MinPoint.X,ex.MaxPoint.Y));
   }
   else if(e is Dimension){ try{ using var exp=new DBObjectCollection(); e.Explode(exp); foreach(DBObject o in exp){ if(o is Line l2) g.DrawLine(pen,P(l2.StartPoint.X,l2.StartPoint.Y),P(l2.EndPoint.X,l2.EndPoint.Y)); else if(o is MText m2){ using var f=new System.Drawing.Font("Arial",Math.Max(6f,(float)(m2.TextHeight*k)),System.Drawing.GraphicsUnit.Pixel); using var br=new System.Drawing.SolidBrush(System.Drawing.Color.IndianRed); g.DrawString(m2.Text,f,br,P(m2.Location.X,m2.Location.Y)); } o.Dispose(); } }catch{} }
  }
  bmp.Save(file,System.Drawing.Imaging.ImageFormat.Png);
  Log("PNG "+file);
 }
}
