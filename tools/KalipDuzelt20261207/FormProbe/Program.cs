// KALIPDUZELT formu bağımsız host: gerçek form sınıfı → PNG; args[1..] DWG yolları için otomatik ST4 bulma dökümü.
using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
namespace Autodesk.AutoCAD.ApplicationServices { internal static class Application { internal static DialogResult ShowModalDialog(Form f) => f.ShowDialog(); internal static object GetSystemVariable(string n) => 1; } }
namespace ST4PlanIdCiz
{
    internal sealed class PlanFormSettings
    {
        internal static PlanFormSettings Load(string k) => new PlanFormSettings();
        internal bool Bool(string k, bool f) => f;
        internal string Text(string k, string f = null) => f;
        internal PlanFormSettings Set(string k, object v) => this;
        internal void Save() { }
    }
    internal static class RememberedFilePrompt
    {
        internal const string KindSt4 = "st4";
        internal static string Son;
        internal static string GetLast(string k) => Son;
        internal static void Remember(string k, string p) { }
    }
    class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            for (int i = 1; i < args.Length; i++)
            {
                var ad = KalipDuzeltSt4.Adaylar(args[i]);
                var s = KalipDuzeltSt4.Bul(args[i]);
                Console.WriteLine("DWG " + args[i] + "\n  aday=" + ad.Count + " -> " + s.Yol + " [" + s.Kaynak + "]");
            }
            void Ciz(string dwg, string png)
            {
                var f = (Form)Activator.CreateInstance(typeof(KalipDuzeltForm), BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { dwg }, null);
                f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-3000, -3000); f.Show(); Application.DoEvents();
                using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(png); }
                Console.WriteLine(png + " " + f.ClientSize);
                f.Close();
            }
            Ciz("C:/yok/Drawing1.dwg", args[0] + "/form-bos.png");
            Ciz(@"D:\projeler\projeler2026\hakan_yorgun\mehmet_sevic\CZM_RPR\belediye_3\MS_A_SU_20261207.dwg", args[0] + "/form-oto.png");
            return 0;
        }
    }
}
