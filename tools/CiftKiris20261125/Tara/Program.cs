using System; using System.IO; using System.Linq; using ST4AksCizCSharp;
class P{ static void Main(string[] a){ AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{var p=Path.Combine(@"C:Program FilesAutodeskAutoCAD 2027",new System.Reflection.AssemblyName(e.Name).Name+".dll"); return File.Exists(p)?System.Reflection.Assembly.LoadFrom(p):null;}; Run(a);} static void Run(string[] a){
 foreach(var f in Directory.EnumerateFiles(a[0],"*.st4",new EnumerationOptions{RecurseSubdirectories=true,MatchCasing=MatchCasing.CaseInsensitive,IgnoreInaccessible=true})){
  try{
   var m=new St4Parser().Parse(f);
   int step=m.BeamFloorKeyStep;
   Func<int,int> fl=id=> step>0? id/step : (id>=1000? id/1000: id/100);
   int n=0;
   var bs=m.Beams.Where(b=>b.IsWallFlag==0).ToList();
   for(int i=0;i<bs.Count;i++)for(int j=i+1;j<bs.Count;j++){
    var x=bs[i];var y=bs[j];
    if(x.FixedAxisId!=y.FixedAxisId||fl(x.BeamId)!=fl(y.BeamId)||x.BeamId==y.BeamId)continue;
    if(Math.Abs(x.Point1KotCm-y.Point1KotCm)<0.5&&Math.Abs(x.Point2KotCm-y.Point2KotCm)<0.5)continue;
    var sx=new[]{x.StartAxisId,x.EndAxisId}; var sy=new[]{y.StartAxisId,y.EndAxisId};
    if(sx.Intersect(sy).Count()==2) n++;
   }
   if(n>=0 && a.Length>1) Console.WriteLine("B "+bs.Count+" kot "+bs.Count(b=>b.Point1KotCm!=0||b.Point2KotCm!=0)); if(n>0) Console.WriteLine(n+"|"+f);
  }catch(Exception e){Console.WriteLine("ERR "+f+" "+e.GetType().Name+" "+e.Message);}
 }
}}
