// GENELMETRAJ formu bağımsız host: gerçek form sınıfı + gerçek ST4 (BETONKALIP / KALIPISKELE çekirdekleri) + örnek antetler → PNG ve düğme davranışı.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
namespace Autodesk.AutoCAD.ApplicationServices { internal static class Application { internal static object GetSystemVariable(string n) => 1; } }
namespace ST4Yardimci
{
    internal static class BaIni
    {
        static readonly Dictionary<string, Dictionary<string, string>> data = new Dictionary<string, Dictionary<string, string>>();
        internal static Dictionary<string, string> Read(string n) => data.TryGetValue(n, out var d) ? d : new Dictionary<string, string>();
        internal static string Get(Dictionary<string, string> d, string k, string f) => d.TryGetValue(k, out var v) ? v : f;
        internal static void Write(string n, params string[] l) => data[n] = l.Select(s => s.Split('=', 2)).ToDictionary(f => f[0], f => f[1]);
    }
    internal static class BaPaftaOlcek
    {
        internal static RadioButton[] Secenekler(string key) => new[] { new RadioButton { Text = "1/50 pafta", AutoSize = true, Checked = true }, new RadioButton { Text = "1/100 pafta (×2)", AutoSize = true } };
    }
    internal static class RadyeOtomatikSource { internal static string ReadRadText(string p) => Encoding.GetEncoding(1254).GetString(File.ReadAllBytes(p)); }
    internal static class KalipIskeleMetrajRunner { internal static KalipIskeleMetraj Oku(string p) => KalipIskeleMetraj.Oku(p, RadyeOtomatikSource.ReadRadText(p)); }
    internal sealed class KalipIskeleMetrajForm { internal static void AyarlariOku(KalipIskeleMetraj p) { } }
    internal static class BetonKalipRunner
    {
        internal sealed class Satir { public string Ad; public BetonKalip Deger; public bool Toplam; }
        // Probe: kat başına tek satır (gerçek Satirlar AutoCAD dosyasında; Core Console'da doğrulandı).
        internal static List<Satir> Satirlar(BetonKalipProjesi p, bool k)
        {
            var r = p.Katlar.Select(x => new Satir { Ad = x.Ad, Deger = x.Toplam }).ToList();
            var g = new BetonKalip(); foreach (var s in r) g.Ekle(s.Deger);
            r.Add(new Satir { Ad = "GENEL TOPLAM", Deger = g, Toplam = true });
            return r;
        }
    }
    class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Application.EnableVisualStyles();
            var d = new GenelMetrajRunner.Durum { DwgYolu = "D:/x/HHO_SU.dwg" };
            GenelMetrajDemir.Antet Antet(string ad, string benzer, params (int c, double kg)[] kg)
            {
                var a = new GenelMetrajDemir.Antet { Ad = ad, Benzer = benzer };
                GenelMetrajDemir.AdCoz(a);
                foreach (var p in kg) a.Kg[p.c] = p.kg;
                d.Antetler.Add(a);
                return a;
            }
            Antet("SÜREKLİ TEMEL AÇILIMLARI", "", (8, 1780.57), (10, 2305.85), (12, 1951.09), (14, 731.92));
            Antet("ZEMIN KAT KALIP PLANI", "(BENZER KATLAR: 1.KAT, 2.KAT)", (8, 3510.87), (10, 566.86), (14, 1832.52));
            Antet("ZEMIN KİRİŞ AÇILIMLARI", "", (8, 397.21), (12, 605.68));
            Antet("MERDİVEN DETAYI", "", (10, 100));
            GenelMetrajRunner.St4Yukle(d, args[0]);
            if (d.St4Hata != null) { Console.WriteLine("ST4: " + d.St4Hata); return 2; }
            int fail = 0;
            void Kontrol(bool ok, string m) { if (!ok) { fail++; Console.WriteLine("FAIL " + m); } }
            using (var f = new GenelMetrajForm(d))
            {
                f.ShowInTaskbar = false; f.StartPosition = FormStartPosition.Manual; f.Location = new System.Drawing.Point(-20000, -20000); f.Show(); Application.DoEvents();
                var tabs = f.Controls.OfType<TabControl>().Single();
                Kontrol(tabs.TabPages.Cast<TabPage>().Select(t => t.Text).SequenceEqual(new[] { "Özet", "Demir", "Demir (pafta)", "Beton Kalıp", "İş İskelesi" }), "sekmeler: " + string.Join(",", tabs.TabPages.Cast<TabPage>().Select(t => t.Text)));
                using (var b = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new System.Drawing.Rectangle(System.Drawing.Point.Empty, f.Size)); b.Save(args[1]); }
                // pafta sekmesinde tanınmayan kat (MERDİVEN) → kullanıcı "ZEMİN KAT" yazar
                tabs.SelectedIndex = 2; Application.DoEvents();
                var g = (DataGridView)typeof(GenelMetrajForm).GetField("_antetGrid", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(f);
                var row = g.Rows.Cast<DataGridViewRow>().Single(r => ((GenelMetrajDemir.Antet)r.Tag).Ad.StartsWith("MERDİVEN"));
                Kontrol(row.Cells[2].Style.BackColor.R == 255, "tanınmayan kat vurgusu");
                row.Cells[2].Value = "zemin kat"; Application.DoEvents();
                var a = (GenelMetrajDemir.Antet)row.Tag;
                Kontrol(a.Katlar.SequenceEqual(new[] { "Z" }), "kat düzenleme: " + string.Join(",", a.Katlar));
                Kontrol(a.Eleman == "Merdiven", "eleman merdiven: " + a.Eleman);
                // ZEMIN kat demiri: döşeme payı 5910.25/3 + kiriş 1002.89 + merdiven 100
                var kk = GenelMetrajDemir.KatKat(d.Antetler).Single(k => k.Kat == "Z");
                Kontrol(Math.Abs(kk.Toplam - (5910.25 / 3 + 1002.89 + 100)) < 0.01, "zemin toplam " + kk.Toplam);
                using (var b = new System.Drawing.Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new System.Drawing.Rectangle(System.Drawing.Point.Empty, f.Size)); b.Save(Path.ChangeExtension(args[1], ".pafta.png")); }
                string x = Path.ChangeExtension(args[1], ".xlsx");
                GenelMetrajRunner.ExcelYaz(d, x);
                Kontrol(new FileInfo(x).Length > 2000, "xlsx");
                f.Controls.OfType<Button>().Single(b => b.Text == "Tabloları çiz").PerformClick();
                Kontrol(f.Sonuc == GenelMetrajRunner.Islem.Ciz, "çiz düğmesi");
            }
            using (var f = new GenelMetrajForm(d))
            {
                f.Show(); Application.DoEvents();
                f.Controls.OfType<Button>().Single(b => b.Text == "Paftaları seç…").PerformClick();
                Kontrol(f.Sonuc == GenelMetrajRunner.Islem.PaftaSec, "pafta seç düğmesi");
            }
            Console.WriteLine(fail == 0 ? "PASS form: 5 sekme, kat düzenleme, eleman, kat kat dağıtım, Excel, düğmeler" : "FAIL " + fail);
            return fail;
        }
    }
}
