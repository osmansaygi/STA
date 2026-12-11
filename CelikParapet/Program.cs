using System.Globalization;
using System.Text;

namespace CelikParapet
{
    internal static partial class Program
    {
        /// <summary>"Ad=değer;Ad=değer" atamalarını girdiye uygular (form testi ve --test).</summary>
        internal static void Ata(ParapetGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2); string ad = p[0].Trim();
                var pr = typeof(ParapetGirdi).GetProperty(ad) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + ad);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        internal static string Dokum(ParapetHesap h)
        {
            var sb = new StringBuilder(); var inv = CultureInfo.InvariantCulture;
            foreach (var s in h.A.Okunanlar) sb.AppendLine("OKUNDU: " + s);
            sb.AppendLine(FormattableString.Invariant($"Geometri: baba {h.BabaGen:0.00}x{h.BabaBoy:0.00}x{h.BabaH:0.00}, döşeme {h.DosemeKot:0.00}, dikme {h.Hd:0.00}, kaplama {h.KapAlt:0.00}–{h.KapUst:0.00}, Hp {h.Hp:0.00}, üst kot {h.UstKot:0.00}, ze {h.Ze:0.00} | hat {h.HatL:0.00} m, çıkma {h.BasCikma:0.00}/{h.SonCikma:0.00}, köşeler {string.Join(" ", h.Koseler.Select(x => x.ToString("0.00", inv)))}"));
            sb.AppendLine("Kuşaklar z: " + string.Join(" ", h.Kusaklar.Select(x => x.ToString("0.000", inv))) + " | şerit: " + string.Join(" ", h.KusakTrib.Select(x => x.ToString("0.000", inv))));
            sb.AppendLine(FormattableString.Invariant($"Rüzgâr: qp {h.Qp:0.000} (ce {h.Ce:0.00}), cp A {h.CpA:0.00} B {h.CpB:0.00} C {h.CpC:0.00} D {h.CpD:0.00} | kaplama D {h.GD:0.00} e {h.ED:0.000}, İ {h.GI:0.00} e {h.EI:0.000} | deprem c {h.DepremKatsayi:0.000}"));
            foreach (var d in h.Dikmeler)
                sb.AppendLine(FormattableString.Invariant($"   {d.Ad}: s {d.S:0.00} L1 {d.L1:0.00} L2 {d.L2:0.00} gen {d.Genislik:0.00} cp {d.Cp:0.00} {d.Bolge} | NG {d.NG:0.00} MG {d.MG:0.000} | Vw {d.Vw:0.00} Mw {d.Mw:0.00} | Mq {d.Mq:0.00} | Fe {d.Fe:0.00} Me {d.Me:0.00} | sehim {d.Sehim:0.0}"));
            sb.AppendLine("Ankraj düzeni: " + h.Duzen?.Tanim);
            foreach (var e in h.Tumu)
            {
                sb.AppendLine($"[{e.Ad}] {e.Kesit} oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                foreach (var k in e.Kontroller) sb.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
                if (e.D.Count > 0) sb.AppendLine("    " + string.Join(" ", e.D.Select(x => $"{x.Key}={x.Value:0.###}")));
                foreach (var n in e.Notlar) sb.AppendLine("    not: " + n);
            }
            foreach (var b in h.BabaDonatisi()) sb.AppendLine(FormattableString.Invariant($"   baba {b.D.Ad}: Mu {b.MuBaba:0.00} kNm As {b.AsGerekli:0} mm²"));
            foreach (var u in h.A.Uyarilar.Concat(h.Uyarilar)) sb.AppendLine("UYARI: " + u);
            sb.AppendLine($"Süre {h.HesapSuresi:0} ms");
            return sb.ToString();
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // Doğrulama: CelikParapet.exe --test <altlik.dwg> <cikti.pdf>   (PRP_TEST="Ad=değer;…", PRP_ONER=1)
            if (args.Length >= 3 && args[0] == "--test")
            {
                var log = new StringBuilder();
                try
                {
                    var g = new ParapetGirdi { DwgYolu = args[1] };
                    Ata(g, Environment.GetEnvironmentVariable("PRP_TEST"));
                    var a = Altlik.Oku(args[1]);
                    if (Environment.GetEnvironmentVariable("PRP_ONER") == "1") { var sw = System.Diagnostics.Stopwatch.StartNew(); g = ParapetHesap.Oner(a, g, out var d); log.AppendLine($"ÖNERİ ({sw.Elapsed.TotalSeconds:0.0} s): " + (d.Count == 0 ? "değişiklik yok" : string.Join(" | ", d))); }
                    var h = new ParapetHesap(a, g);
                    log.Append(Dokum(h));
                    CiktilarEk(h, args[2], log);
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log.ToString());
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log + "\n" + ex); return 1; }
            }
            ApplicationConfiguration.Initialize();
            if (args.Length >= 2 && args[0] == "--simge") { Simge.Yaz(args[1], args.Length > 2 ? args[2] : null); return 0; }
            if (args.Length >= 2 && args[0] == "--ekran")
            {
                var f = new AnaForm { Otomatik = true };
                f.Shown += async (s, e) =>
                {
                    try
                    {
                        f.TestAta(Environment.GetEnvironmentVariable("PRP_TEST"));
                        if (args.Length >= 3) await f.DwgYukle(args[2]);
                        f.TestSekme(int.TryParse(Environment.GetEnvironmentVariable("PRP_SEKME"), out var sk) ? sk : 0);
                        for (int i = 0; i < 10; i++) { await Task.Delay(100); Application.DoEvents(); }
                        using var bmp = new Bitmap(f.Width, f.Height);
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(args[1]);
                    }
                    catch (Exception ex) { File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), ex.ToString()); }
                    f.Close();
                };
                Application.Run(f);
                return 0;
            }
            Application.Run(new AnaForm());
            return 0;
        }
    }
}
