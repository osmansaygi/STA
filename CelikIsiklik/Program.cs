using System.Globalization;
using System.Text;

namespace CelikIsiklik
{
    internal static partial class Program
    {
        /// <summary>"Ad=değer;Ad=değer" atamalarını girdiye uygular (form testi ve --test).</summary>
        internal static void Ata(IsiklikGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2); string ad = p[0].Trim();
                var pr = typeof(IsiklikGirdi).GetProperty(ad) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + ad);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        internal static string Dokum(IsiklikHesap h)
        {
            var sb = new StringBuilder(); var o = h.Geo;
            foreach (var s in h.Okunanlar) sb.AppendLine("GEOMETRİ: " + s);
            sb.AppendLine(FormattableString.Invariant($"Profil ({o.Profil.Count} düğüm): {string.Join(" ", o.Profil.Select(p => $"({p.X:0.000},{p.Z:0.000}{(p.Asik ? "*" : "")})"))}"));
            sb.AppendLine(FormattableString.Invariant($"Kemer y ({o.KemerY.Count}): {string.Join(" ", o.KemerY.Select(y => y.ToString("0.000", CultureInfo.InvariantCulture)))} | R {o.R:0.000} alfa {o.Alfa:0.0} dikme {o.DikmeSol:0.00}/{o.DikmeSag:0.00} | alın dikme {o.AlinDikme.Count} kayıt {o.AlinKayit.Count} | kısa mertek {o.UzunKisaMertek.Count}+{o.KisaKisaMertek.Count}"));
            sb.AppendLine(FormattableString.Invariant($"Yükler: GKap {h.GKap:0.000} tutucu {h.GTutucu:0.000} aşık {h.GAsik:0.000} → {h.GAlan:0.000} kN/m² | Sk {h.Sk:0.000} μ1 {h.Mu1:0.00} μ3 {h.Mu3:0.00} | qp {h.Qp:0.000} (ze {h.Ze:0.00}) cp+ {h.CpBasinc:0.00} cp− {h.CpEmme:0.00} | cE {h.CE:0.000}"));
            foreach (var c in h.CpListe) sb.AppendLine(FormattableString.Invariant($"   cp {c.Tur} {c.Ad}: {c.Deger:0.00}"));
            foreach (var t in h.KarakteristikTepki()) sb.AppendLine(FormattableString.Invariant($"   tepki {t.Tur}: H {t.H:0.00} V {t.V:0.00} kN | {t.Hm:0.00} / {t.Vm:0.00} kN/m"));
            sb.AppendLine("Ankraj düzeni: " + h.Duzen?.Tanim + FormattableString.Invariant($" | gergi {h.GergiKuvvet:0.00} kN"));
            foreach (var e in h.Tumu)
            {
                sb.AppendLine($"[{e.Ad}] {e.Kesit} oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                foreach (var k in e.Kontroller) sb.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
                if (e.D.Count > 0) sb.AppendLine("    " + string.Join(" ", e.D.Select(x => $"{x.Key}={x.Value:0.###}")));
                foreach (var n in e.Notlar) sb.AppendLine("    not: " + n);
            }
            foreach (var u in h.Uyarilar) sb.AppendLine("UYARI: " + u);
            sb.AppendLine($"Süre {h.HesapSuresi:0} ms");
            return sb.ToString();
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // Doğrulama: CelikIsiklik.exe --test <cikti.pdf>   (ISK_TEST="Ad=değer;…", ISK_ONER=1)
            if (args.Length >= 2 && args[0] == "--test")
            {
                var log = new StringBuilder();
                try
                {
                    var g = new IsiklikGirdi();
                    Ata(g, Environment.GetEnvironmentVariable("ISK_TEST"));
                    if (Environment.GetEnvironmentVariable("ISK_ONER") == "1" || g.MinimumKesit) { var sw = System.Diagnostics.Stopwatch.StartNew(); g = IsiklikHesap.Oner(g, out var d); log.AppendLine($"ÖNERİ ({sw.Elapsed.TotalSeconds:0.0} s): " + (d.Count == 0 ? "değişiklik yok" : string.Join(" | ", d))); }
                    var h = new IsiklikHesap(g);
                    log.Append(Dokum(h));
                    if (Environment.GetEnvironmentVariable("ISK_YALNIZ_HESAP") != "1") CiktilarEk(h, args[1], log);
                    File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), log.ToString());
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), log + "\n" + ex); return 1; }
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
                        f.TestAta(Environment.GetEnvironmentVariable("ISK_TEST"));
                        await f.Hesapla();
                        f.TestSekme(int.TryParse(Environment.GetEnvironmentVariable("ISK_SEKME"), out var sk) ? sk : 0);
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
