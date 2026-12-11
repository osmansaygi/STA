using System.Globalization;
using System.Text;

namespace CelikMarkiz
{
    internal static partial class Program
    {
        /// <summary>"Ad=değer;Ad=değer" atamalarını girdiye uygular (form testi ve --test).</summary>
        internal static void Ata(MarkizGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2); string ad = p[0].Trim();
                var pr = typeof(MarkizGirdi).GetProperty(ad) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + ad);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        internal static string Dokum(MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var sb = new StringBuilder(); var inv = CultureInfo.InvariantCulture;
            foreach (var s in h.A.Okunanlar) sb.AppendLine("OKUNDU: " + s);
            sb.AppendLine(FormattableString.Invariant($"Geometri: L {o.L:0.000} | kolon {o.KolonG:0.00}x{o.KolonD:0.00} {o.KolonSol}/{o.KolonSag} | kirişler alt {o.ZAlt:0.000} üst {o.ZUst:0.000} | H {o.Hk:0.00} W {o.Wk:0.00} ön yüz {o.YOn:0.000}"));
            sb.AppendLine(FormattableString.Invariant($"Konsol: x = {string.Join(" ", o.KonsolX.Select(x => x.ToString("0.000", inv)))} | Lk {o.Lk:0.000} üst {o.KonsolUst:0.000} kök {o.HKok * 1000:0} uç {o.HUc * 1000:0} eğim s {o.SEgim:0.000} | delik Ø{o.DelikD * 1000:0} s = {string.Join(" ", o.DelikS.Select(x => x.ToString("0.000", inv)))}"));
            sb.AppendLine(FormattableString.Invariant($"Gergi: s {o.SGergi:0.000} alt kot {o.ZGergiAlt:0.000} üst kot {o.ZGergiUst:0.000} | cam x {o.CamX0:0.000}–{o.CamX1:0.000} y {o.CamY0:0.000}–{o.CamY1:0.000} alt {o.CamAlt:0.000} | aşık y {string.Join(" ", o.AsikY.Select(x => x.ToString("0.000", inv)))} z {o.AsikZ:0.000}"));
            sb.AppendLine(FormattableString.Invariant($"Cephe: y {o.CepheY:0.000} {o.CepheAlt:0.00}–{o.CepheUst:0.00} | mesnetler {m.CepheMesnetMetin} | c alt {m.CepheKatsayi[0]:0.000} üst {m.CepheKatsayi[1]:0.000} m"));
            sb.AppendLine(FormattableString.Invariant($"Yük: Sk0 {m.Sk0:0.00} ×{m.KarArtis:0.00} = {m.Sk:0.00} | μw {m.MuW:0.00} ls {m.Ls:0.00} h {m.Hfark:0.00} | qp markiz {m.Qp:0.000} cephe {m.QpCephe:0.000} | G çelik {m.GCelik:0.00} cam {m.GCam:0.00} kN, cam alanı {m.CamAlani:0.00} m²"));
            sb.AppendLine("Yük toplamları: " + string.Join(" | ", Enumerable.Range(0, 10).Select(i => $"{MarkizModel.DurumAd[i]} {m.YukToplam[i].ToString("0.00", inv)}")));
            sb.AppendLine($"Model: {m.N} düğüm, {m.Elemanlar.Count} eleman; {h.Dayanim.Count} dayanım + {h.Servis.Count} servis kombinasyonu; {h.HesapSuresi:0} ms");
            // denge: her durumda tepki toplamı = − yük toplamı
            for (int d = 0; d < 10; d++)
            {
                double[] r = h.DurumR[d]; double rx = 0, ry = 0, rz = 0;
                for (int i = 0; i < m.N; i++) { rx += r[i * 6]; ry += r[i * 6 + 1]; rz += r[i * 6 + 2]; }
                double fx = 0, fy = 0, fz = 0; var f = m.Durum[d];
                for (int i = 0; i < m.N; i++) { fx += f[i * 6]; fy += f[i * 6 + 1]; fz += f[i * 6 + 2]; }
                sb.AppendLine(FormattableString.Invariant($"   denge {MarkizModel.DurumAd[d]}: ΣF ({fx:0.000}, {fy:0.000}, {fz:0.000}) + ΣR ({rx:0.000}, {ry:0.000}, {rz:0.000})"));
            }
            sb.AppendLine(FormattableString.Invariant($"Sehim: alt z {h.SehimAltZ:0.0} y {h.SehimAltY:0.0} | üst z {h.SehimUstZ:0.0} y {h.SehimUstY:0.0} | konsol {h.SehimKonsol:0.0} | aşık {h.SehimAsik:0.0} mm"));
            if (h.G.Gergi == GergiTuru.Boru) foreach (bool ust in new[] { false, true }) { var u = h.GergiUcGeo(ust); sb.AppendLine(FormattableString.Invariant($"GergiUc {(ust ? "üst" : "alt")}: e ({u.Ey:0.000},{u.Ez:0.000}) W ({u.W.Y:0.000},{u.W.Z:0.000}) A ({u.A.Y:0.000},{u.A.Z:0.000}) B ({u.B.Y:0.000},{u.B.Z:0.000}) levha ") + string.Join(" ", u.Levha.Select(p => FormattableString.Invariant($"({p.Y:0.000},{p.Z:0.000})")))); }
            var gk = h.GergiKuvvet(); sb.AppendLine(FormattableString.Invariant($"Gergi: çekme {gk.Cekme:0.00} ({gk.KC}) basınç {gk.Basinc:0.00} ({gk.KB}) kN"));
            sb.AppendLine("Mesnet: " + h.Duzen?.Tanim + FormattableString.Invariant($", ankraj aralığı {h.Duzen?.Sy:0} mm, kenara {h.KenarMesafe(h.Duzen):0} mm"));
            foreach (var mk in h.MesnetKuvvetleri(new[] { h.Servis[0] }, k => h.R[k])) sb.AppendLine(FormattableString.Invariant($"   {mk.Ad} (G+Sk): N {mk.N:0.00} Vy {mk.Vy:0.00} Vz {mk.Vz:0.00} Mx {mk.Mx:0.000}"));
            foreach (var e in h.Tumu)
            {
                sb.AppendLine($"[{e.Ad}] {e.Kesit} oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                foreach (var k in e.Kontroller) sb.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
                if (e.D.Count > 0) sb.AppendLine("    " + string.Join(" ", e.D.Select(x => $"{x.Key}={x.Value:0.###}")));
                foreach (var n in e.Notlar) sb.AppendLine("    not: " + n);
            }
            foreach (var u in h.A.Uyarilar.Concat(m.Uyarilar)) sb.AppendLine("UYARI: " + u);
            return sb.ToString();
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // Doğrulama: CelikMarkiz.exe --test <altlik.dwg> <cikti.pdf>   (MRK_TEST="Ad=değer;…", MRK_ONER=1)
            if (args.Length >= 3 && args[0] == "--test")
            {
                var log = new StringBuilder();
                try
                {
                    var g = new MarkizGirdi { DwgYolu = args[1] };
                    Ata(g, Environment.GetEnvironmentVariable("MRK_TEST"));
                    var a = Altlik.Oku(args[1]);
                    if (Environment.GetEnvironmentVariable("MRK_ONER") == "1") { var sw = System.Diagnostics.Stopwatch.StartNew(); g = MarkizHesap.Oner(a, g, out var d); log.AppendLine($"ÖNERİ ({sw.Elapsed.TotalSeconds:0.0} s): " + (d.Count == 0 ? "değişiklik yok" : string.Join(" | ", d))); }
                    var h = new MarkizHesap(a, g);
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
                        f.TestAta(Environment.GetEnvironmentVariable("MRK_TEST"));
                        if (args.Length >= 3) await f.DwgYukle(args[2]);
                        f.TestSekme(int.TryParse(Environment.GetEnvironmentVariable("MRK_SEKME"), out var sk) ? sk : 0);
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
