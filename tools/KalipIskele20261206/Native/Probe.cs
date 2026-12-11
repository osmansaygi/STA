using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Drawing;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using AcApp=Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class ScaffoldProbe
{
    [CommandMethod("KS_CHECK")]
    public void Check()
    {
        var db=AcApp.DocumentManager.MdiActiveDocument.Database;
        using(var tr=db.TransactionManager.StartTransaction())
        {
            var ms=(BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db),OpenMode.ForRead);
            var text=ms.Cast<ObjectId>().Select(id=>tr.GetObject(id,OpenMode.ForRead)).OfType<DBText>().ToList();
            void Assert(bool ok,string msg){if(!ok)throw new System.Exception(msg);}
            bool missing=Environment.GetEnvironmentVariable("KS_EXPECT_PARTIAL")=="1";
            if(missing)
            {
                Assert(text.Any(t=>t.TextString=="İŞ İSKELESİ METRAJI"),"missing input must still draw the table");
                Assert(text.Any(t=>t.TextString=="GENEL TOPLAM") && text.Any(t=>t.TextString=="—"),"unknown total must remain a dash");
                Assert(!text.Any(t=>t.TextString=="0.00"),"unknown quantities must not become zero");
            }
            else
            {
                Assert(text.Any(t=>t.TextString=="İŞ İSKELESİ METRAJI"),"takeoff heading missing");
                Assert(text.Count(t=>t.TextString=="400.00")==2,"floor row and per-tariff general total 400.00, no floor total");
                Assert(text.Count(t=>t.TextString=="15.185.1005")==2 && text.Count(t=>t.TextString=="0,00-4,00")==2,"tariff and height class in floor and total rows");
                Assert(!text.Any(t=>t.TextString.EndsWith("TOPLAMI")),"no floor totals");
                Assert(!text.Any(t=>t.TextString.StartsWith("Çelik borudan") || t.TextString.StartsWith("YFK")),"simple table has no extra explanation");
                Assert(!text.Any(t=>t.TextString=="15.185.1006" || t.TextString=="15.185.1007" || t.TextString=="15.185.1008"),"unused tariffs clutter the simple table");
                Assert(text.Count(t=>t.TextString=="0.00")==0,"unused zero rows should not clutter the simple table");
            }
            Assert(!text.Any(t=>t.TextString=="ÖZEL BÖLGELER / KONTROLLER" || t.TextString=="HESAP DÖKÜMÜ"),"detail rows should require explicit selection");
            var lines=ms.Cast<ObjectId>().Select(id=>tr.GetObject(id,OpenMode.ForRead)).OfType<Line>().ToList();
            Assert(lines.Any(x=>Math.Abs(x.Length-575)<1e-6),"575cm matching table width missing");
            Assert(text.Where(t=>t.TextString=="400.00").All(t=>t.Layer=="DONATI YAZISI (BEYKENT)"),"value layer differs from existing tables");
            File.WriteAllText(Environment.GetEnvironmentVariable("KS_RESULT"),"PASS: real draw command, "+(missing?"missing-base table drawn without blocking, unknown remains dash":"400m3, compact floor/tariff rows, full used title, no unused zero rows")+", 575cm, shared layers, "+text.Count+" texts");
        }
    }
    [CommandMethod("KS_FORM")]
    public void Form()
    {
        var asm=AppDomain.CurrentDomain.GetAssemblies().Single(a=>a.GetName().Name.StartsWith("ST4_Yardimci_2027_",StringComparison.Ordinal));
        var t=asm.GetType("ST4Yardimci.KalipIskeleMetrajForm",true);
        string stage=Environment.GetEnvironmentVariable("KS_FORMPNG")+".stages.txt";
        File.WriteAllText(stage,"before constructor\n");
        using(var f=(Form)Activator.CreateInstance(t,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{Environment.GetEnvironmentVariable("KS_ST4")},null))
        {
            File.AppendAllText(stage,"after constructor\n");
            f.ShowInTaskbar=false; f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-20000,-20000);
            f.Show();Application.DoEvents();
            File.AppendAllText(stage,"after show\n");
            using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(Environment.GetEnvironmentVariable("KS_FORMPNG"));}
            var grid=(DataGridView)t.GetField("_grid",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
            if(grid.Rows.Count!=1) throw new System.Exception("Form did not load the ST4 region");
            f.Close();
            File.AppendAllText(stage,"complete\n");
        }
    }
}
