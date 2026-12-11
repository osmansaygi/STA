using System.Globalization;
using System.Text;

namespace IstinatDuvari
{
    internal static partial class Program
    {
        /// <summary>"Ad=değer;Ad=değer" atamalarını girdiye uygular (form testi ve --test).</summary>
        internal static void Ata(DuvarGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2); string ad = p[0].Trim();
                if (ad.StartsWith("Elle.")) { g.ElleDonati[ad[5..]] = p[1].Trim(); continue; }   // Elle.GovdeArka=ø20/12
                var pr = typeof(DuvarGirdi).GetProperty(ad) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + ad);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        internal static string Dokum(DuvarHesap h)
        {
            var sb = new StringBuilder(); var g = h.G;
            sb.AppendLine(FormattableString.Invariant($"Geometri: H {g.H:0.00} B {h.B:0.00} ön {g.OnAmp:0.00} gövde {g.TepeKal:0.00}/{g.TabanKal:0.00} arka {g.ArkaAmp:0.00} temel {g.TemelKal:0.00}+{g.Guse:0.00} | Hv {h.Hv:0.000} ψ {h.Psi * 180 / Math.PI:0.00}° kh {h.Kh:0.0000} kv {h.Kv:0.0000}"));
            sb.AppendLine(FormattableString.Invariant($"Ağırlık: beton {h.Wc:0.00} (x {h.Xc:0.000} y {h.Yc:0.000}) arka zemin {h.Ws:0.00} (x {h.Xws:0.000}) ön zemin {h.Wt:0.00} sürşarj {h.Wq:0.00}"));
            foreach (var d in h.Durumlar)
            {
                sb.AppendLine(FormattableString.Invariant($"[{d.Ad}] θ {d.Teta * 180 / Math.PI:0.00}° Ka {d.Ka:0.0000} Kat {d.Kat:0.0000} Kp {d.Kp:0.000} | Edev {d.Edev:0.00} Rdev {d.Rdev:0.00} | Vth {d.Vth:0.00} Ptv {d.Ptv:0.00} Rth {d.Rth:0.00} Rpt {d.Rpt:0.00} | N {d.N:0.00} M {d.M:0.00} e {d.E:0.000} q {d.Qmax:0.0}/{d.Qmin:0.0} temas {d.Temas:0.00}"));
                foreach (var k in d.Kuvvetler) sb.AppendLine(FormattableString.Invariant($"    {k.Tur} {k.Ad}: Fh {k.Fh:0.00} Fv {k.Fv:0.00} x {k.X:0.000} y {k.Y:0.000} {k.Aciklama}"));
            }
            foreach (var t in h.TabanGerilmeleri) sb.AppendLine(FormattableString.Invariant($"  taban {t.K.Ad}: N {t.N:0.00} M {t.M:0.00} e {t.E:0.000} qmax {t.Qmax:0.0} qmin {t.Qmin:0.0} temas {t.Temas:0.00}"));
            foreach (var s in new[] { h.Govde, h.OnAmpKesit, h.ArkaAmpUst, h.ArkaAmpAlt })
                sb.AppendLine(FormattableString.Invariant($"  kesit {s.Ad}: h {s.H:0.00} d {s.D:0.000} Md {s.Md:0.00} ({s.KombM}) Vd {s.Vd:0.00} ({s.KombV}) Vcr {s.Vcr:0.00} As {s.AsHesap:0.00} min {s.AsMin:0.00} → {s.Don}"));
            sb.AppendLine($"  gövde yatay {h.GovdeYatayArka}/{h.GovdeYatayOn} ön düşey {h.GovdeOnDusey} | temel alt {h.TemelAlt} üst {h.TemelUst} boyuna {h.TemelBoyunaAlt}/{h.TemelBoyunaUst} | üst {h.GovdeUstDonati} y0 {h.UstDonatiAlt:0.00} filiz {h.FilizUst:0.00}");
            foreach (var k in h.Kontroller) sb.AppendLine($"  {(k.Yeterli ? "✓" : "✗")} {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Durum}) → {k.Oran:0.000}");
            foreach (var p in h.Pozlar) sb.AppendLine(FormattableString.Invariant($"  poz {p.No} {p.Ad}: {p.Etiket} L={p.Boy:0.00} {p.Kg:0.0} kg"));
            sb.AppendLine(FormattableString.Invariant($"Metraj: beton {h.BetonM3:0.00} m³ kalıp {h.KalipM2:0.00} m² demir {h.DemirKg:0} kg"));
            foreach (var u in h.Uyarilar) sb.AppendLine("UYARI: " + u);
            return sb.ToString();
        }

        /// <summary>Sta4CAD çözümüyle karşılaştırma: yöntem seçenekleri Sta4CAD'e uydurulur.</summary>
        internal static string Karsilastir(string ist)
        {
            var g = IstOku.Oku(ist); var r = IstOku.Sonuclar(ist);
            g.ItkiDuzlemi = DuvarGirdi.DuzlemGovde; g.KvAgirlik = false;
            g.DuseyBilesen = false;
            var h = new DuvarHesap(g); var sb = new StringBuilder();
            sb.AppendLine("== " + Path.GetFileName(ist));
            void S(string ad, double bizim)
            {
                if (r.TryGetValue(ad, out var s)) sb.AppendLine(FormattableString.Invariant($"  {ad,-20} Sta4CAD {s,10:0.000}  program {bizim,10:0.000}  fark % {(s != 0 ? (bizim - s) / s * 100 : 0),7:0.00}"));
                else sb.AppendLine(FormattableString.Invariant($"  {ad,-20} Sta4CAD          —  program {bizim,10:0.000}"));
            }
            double Pad(Durum d) => d.Kuvvetler.Where(k => k.Ad.Contains("inamik")).Sum(k => Math.Sqrt(k.Fh * k.Fh + k.Fv * k.Fv));
            var st = h.Statik; var pas = st.Kuvvetler.First(k => k.Tur == 'H');
            S("DuvarAgirligi", h.Wc); S("ArkaZeminAgirligi", h.Ws); S("OnZeminAgirligi", h.Wt);
            S("Kas", st.Ka); S("Kat_yukari", h.DepremYukari.Kat * (1 - h.Kv)); S("Kat_asagi", h.DepremAsagi.Kat * (1 + h.Kv));
            S("Pas", st.Kuvvetler.Where(k => k.Tur is (char)72 or (char)83).Sum(k => Math.Sqrt(k.Fh * k.Fh + k.Fv * k.Fv))); S("Pad_yukari", Pad(h.DepremYukari)); S("Pad_asagi", Pad(h.DepremAsagi));
            S("Vth_statik", st.Vth); S("Vth_yukari", h.DepremYukari.Vth); S("Vth_asagi", h.DepremAsagi.Vth);
            S("Rth_statik", st.Rth); S("Rth_yukari", h.DepremYukari.Rth); S("Rth_asagi", h.DepremAsagi.Rth);
            S("N_GQ", st.N); S("N_14G16Q", h.TabanGerilmeleri[0].N); S("M_14G16Q", Math.Abs(h.TabanGerilmeleri[0].M));
            S("M_GQE_yukari", Math.Abs(h.DepremYukari.M)); S("M_GQE_asagi", Math.Abs(h.DepremAsagi.M));
            sb.Append(Dokum(h));
            return sb.ToString();
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // IstinatDuvari.exe --cikti <cikti.pdf> [dosya.ist]   (IST_TEST="Ad=değer;…"): DWG + PNG + PDF + txt
            if (args.Length >= 5 && args[0] == "--daire")
            {
                // toptan göçme denemesi: --daire <çıktı.txt> xo yo R [ist]  (IST_TEST ile girdi)
                var g = args.Length >= 6 ? IstOku.Oku(args[5]) : new DuvarGirdi();
                Ata(g, Environment.GetEnvironmentVariable("IST_TEST"));
                var h = new DuvarHesap(g); var inv = System.Globalization.CultureInfo.InvariantCulture;
                double xo = double.Parse(args[2], inv), yo = double.Parse(args[3], inv), r = double.Parse(args[4], inv);
                double fi = g.ToptanFi > 0 ? g.ToptanFi : g.Fi;
                var f = h.DaireGs(xo, yo, r, 0, fi, g.ToptanC, false, 400); var b = h.DaireGs(xo, yo, r, 0, fi, g.ToptanC, true, 400);
                var sb = new StringBuilder();
                sb.AppendLine(string.Format(inv, "Fellenius Gs={0:0.0000} direnen={1:0.00} kaydiran={2:0.00} cikis={3:0.000} giris={4:0.000}", f?.Gs, f?.Direnen, f?.Kaydiran, f?.XCikis, f?.XGiris));
                sb.AppendLine(string.Format(inv, "Bishop    Gs={0:0.0000}", b?.Gs));
                foreach (var (ad, k) in new[] { ("kritik statik", h.ToptanStatik), ("kritik deprem", h.ToptanDeprem) })
                    if (k != null) sb.AppendLine(string.Format(inv, "{0}: Gs={1:0.000} xo={2:0.00} yo={3:0.00} R={4:0.00} cikis={5:0.00} giris={6:0.00}", ad, k.Gs, k.Xo, k.Yo, k.R, k.XCikis, k.XGiris));
                File.WriteAllText(args[1], sb.ToString());
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--cikti")
            {
                var log = new StringBuilder();
                try
                {
                    var g = args.Length >= 3 ? IstOku.Oku(args[2]) : new DuvarGirdi();
                    Ata(g, Environment.GetEnvironmentVariable("IST_TEST"));
                    var h = new DuvarHesap(g);
                    log.Append(Dokum(h));
                    CiktilarEk(h, args[1], log);
                    File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), log.ToString());
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), log + Environment.NewLine + ex); return 1; }
            }
            // Doğrulama: IstinatDuvari.exe --test <cikti.txt> [dosya.ist]   (IST_TEST="Ad=değer;…")
            if (args.Length >= 2 && args[0] == "--test")
            {
                try
                {
                    var g = args.Length >= 3 ? IstOku.Oku(args[2]) : new DuvarGirdi();
                    Ata(g, Environment.GetEnvironmentVariable("IST_TEST"));
                    double r = Math.PI / 180, te = Math.Atan(0.1 / 0.95);
                    string afad = FormattableString.Invariant($"AFAD Örnek 1 formül denetimi: Ka {DuvarHesap.KaHesap(90 * r, 30 * r, 0, 10 * r, 0):0.0000} (0,374) θ {te / r:0.00}° (6,01) Kat {DuvarHesap.KaHesap(90 * r, 30 * r, 0, 10 * r, te):0.0000} (0,462)") + Environment.NewLine;
                    File.WriteAllText(args[1], afad + Dokum(new DuvarHesap(g)));
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(args[1], ex.ToString()); return 1; }
            }
            if (args.Length >= 3 && args[0] == "--plan") return PlanTesti(args[1], args[2], args.Length > 3 ? args[3] : null);
            if (args.Length >= 3 && args[0] == "--zemin") return ZeminTesti(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "--zemincoz") { File.WriteAllText(args[2], string.Join(Environment.NewLine, ZeminRaporu.Coz(File.ReadAllText(args[1])).Select(d => $"{d.Ozellik} | {d.Ad} = {d.Metin} | seç {d.Sec} | {d.Not} | kaynak: {d.Kaynak}"))); return 0; }
            if (args.Length >= 3 && args[0] == "--zeminmetin") { File.WriteAllText(args[2], ZeminRaporu.Metin(args[1])); return 0; }
            // IstinatDuvari.exe --karsilastir <cikti.txt> <a.ist> [b.ist …]
            if (args.Length >= 3 && args[0] == "--karsilastir")
            {
                var sb = new StringBuilder();
                foreach (var f in args.Skip(2)) { try { sb.AppendLine(Karsilastir(f)); } catch (Exception ex) { sb.AppendLine(f + "\n" + ex); } }
                File.WriteAllText(args[1], sb.ToString());
                return 0;
            }
            // IstinatDuvari.exe --oner <cikti.txt> [dosya.ist]: boyut önerisi ve süresi
            if (args.Length >= 2 && args[0] == "--oner")
            {
                try
                {
                    var g = args.Length >= 3 ? IstOku.Oku(args[2]) : new DuvarGirdi();
                    Ata(g, Environment.GetEnvironmentVariable("IST_TEST"));
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var y = DuvarHesap.Oner(g, out var d);
                    File.WriteAllText(args[1], $"ÖNERİ ({sw.Elapsed.TotalSeconds:0.0} s): " + (d.Count == 0 ? "değişiklik yok" : string.Join(" | ", d)) + Environment.NewLine + Dokum(new DuvarHesap(y)));
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(args[1], ex.ToString()); return 1; }
            }
            ApplicationConfiguration.Initialize();
            if (args.Length >= 2 && args[0] == "--simge") { Simge.Yaz(args[1], args.Length > 2 ? args[2] : null); return 0; }
            // IstinatDuvari.exe --ekran <cikti.png> [dosya.ist]   (IST_TEST, IST_SEKME): form ekran görüntüsü
            if (args.Length >= 2 && args[0] == "--ekran")
            {
                var f = new AnaForm { Otomatik = true };
                f.Shown += async (s, e) =>
                {
                    try
                    {
                        if (args.Length >= 3 && args[2].EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                            f.TestProje(IstinatProje.Oku(File.ReadAllText(args[2])), int.TryParse(Environment.GetEnvironmentVariable("IST_SECILI"), out var sc) ? sc : 0);
                        else if (args.Length >= 3) f.TestIst(args[2]);
                        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("IST_TEST"))) f.TestAta(Environment.GetEnvironmentVariable("IST_TEST"));
                        await f.Hesapla();
                        f.TestSekme(int.TryParse(Environment.GetEnvironmentVariable("IST_SEKME"), out var sk) ? sk : 0);
                        for (int i = 0; i < 10; i++) { await Task.Delay(100); Application.DoEvents(); }
                        using var bmp = new Bitmap(f.Width, f.Height);
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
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
