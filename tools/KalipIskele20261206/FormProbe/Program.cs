using System.Globalization;
using System.Reflection;
using System.IO;
using System.Windows.Forms;
namespace Autodesk.AutoCAD.ApplicationServices { internal static class Application { internal static object GetSystemVariable(string n)=>1; } }
namespace ST4Yardimci
{
    internal static class BaIni
    {
        static Dictionary<string,Dictionary<string,string>> data=new();
        internal static Dictionary<string,string> Read(string n)=>data.TryGetValue(n,out var d)?d:new();
        internal static string Get(Dictionary<string,string>d,string k,string fallback)=>d.TryGetValue(k,out var v)?v:fallback;
        internal static void Write(string n,params string[] l)=>data[n]=l.Select(s=>s.Split('=',2)).ToDictionary(f=>f[0],f=>f[1]);
    }
    internal static class BaPaftaOlcek
    {
        internal static RadioButton[] Secenekler(string key)=>new[]{new RadioButton{Text="1/50 pafta",AutoSize=true,Checked=true},new RadioButton{Text="1/100 pafta",AutoSize=true}};
    }
    internal static class KalipIskeleMetrajRunner
    {
        internal const string OlcekAnahtar="kalipiskelemetraj";
        internal static KalipIskeleMetraj Oku(string p)=>KalipIskeleMetraj.Oku(p,File.ReadAllText(p));
        internal static List<string> Hatalar(KalipIskeleMetraj p)=>p.Bolgeler.Where(b=>b.Hata()!=null).Select(b=>b.Kimlik+": "+b.Hata()).Concat(p.Uyarilar).ToList();
    }
    class Program
    {
        [STAThread] static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            using(var f=new KalipIskeleMetrajForm(Path.GetFullPath(args[0])))
            {
                f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new(-20000,-20000);f.Show();Application.DoEvents();
                var grid=(DataGridView)typeof(KalipIskeleMetrajForm).GetField("_grid",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
                var ozet=(DataGridView)typeof(KalipIskeleMetrajForm).GetField("_ozet",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
                var tabs=f.Controls.OfType<TabControl>().Single();
                if(tabs.SelectedIndex!=0 || ozet.Rows.Count!=1)throw new Exception("Simple floor summary must be the default view");
                if(grid.Rows.Count!=1)throw new Exception("ST4 load failed");
                // Actual form edit path: change rectangle to a 10m x 2m triangular falsework, H=4m.
                var row=grid.Rows[0];row.Cells["Tur"].Value=KalipIskeleMetraj.Ucgen;row.Cells["L"].Value="10";row.Cells["B"].Value="2";
                row.Cells["Onay"].Value=true;
                var update=typeof(KalipIskeleMetrajForm).GetMethod("Guncelle",BindingFlags.Instance|BindingFlags.NonPublic);
                if(!(bool)update.Invoke(f,new object[]{false}) || Math.Abs(f.Proje.Bolgeler.Single().Hacim-40)>1e-6)throw new Exception("Form triangle calculation failed");
                var save=typeof(KalipIskeleMetrajForm).GetMethod("Kaydet",BindingFlags.Static|BindingFlags.NonPublic);save.Invoke(null,new object[]{f.Proje});
                var reloaded=KalipIskeleMetrajRunner.Oku(Path.GetFullPath(args[0]));KalipIskeleMetrajForm.AyarlariOku(reloaded);
                if(Math.Abs(reloaded.Bolgeler.Single().Hacim-40)>1e-6)throw new Exception("Decision persistence failed");
                using(var b=new System.Drawing.Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new System.Drawing.Rectangle(System.Drawing.Point.Empty,f.Size));b.Save(args[1]);}
                f.Controls.OfType<Button>().Single(b=>b.Text=="Metrajı çiz").PerformClick();
                if(f.DialogResult!=DialogResult.OK)throw new Exception("Draw button did not return the drawing request");
                Console.WriteLine("PASS: simple floor summary, triangle 40m3, decision roundtrip, actual draw button, preview");
            }
            var missing=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[0])),"missing-base.st4");
            File.WriteAllText(missing,File.ReadAllText(args[0]).Split("/Slab foundations/")[0]);
            using(var f=new KalipIskeleMetrajForm(missing))
            {
                f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new(-20000,-20000);f.Show();Application.DoEvents();
                if(KalipIskeleMetrajRunner.Hatalar(f.Proje).Count==0)throw new Exception("Missing-base regression fixture has no error");
                var ozet=(DataGridView)typeof(KalipIskeleMetrajForm).GetField("_ozet",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
                if((string)ozet.Rows[0].Cells["Miktar"].Value!="—")throw new Exception("Unknown quantity must not be presented as zero");
                f.Controls.OfType<Button>().Single(b=>b.Text=="Metrajı çiz").PerformClick();
                if(f.DialogResult!=DialogResult.OK)throw new Exception("Unresolved regions still block the draw button");
                Console.WriteLine("PASS: missing base remains unknown, actual draw button proceeds without modal approval");
            }
        }
    }
}
