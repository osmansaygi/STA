using System.Globalization;
using System.Text;

namespace CelikPlatform
{
    internal static partial class Program
    {
        /// <summary>Formdaki / test ortamındaki "Ad=değer;Ad=değer" atamalarını girdiye uygular. Çapraz: "Capraz.X|A|3-4=X", kaplama: "Kaplamalar=ad1,ad2".</summary>
        internal static void Ata(PlatformGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2); string ad = p[0].Trim();
                if (ad.StartsWith("Capraz.")) { g.Caprazlar[ad[7..]] = Enum.Parse<CaprazTipi>(p[1]); continue; }
                if (ad == "Kaplamalar") { g.Kaplamalar = p[1].Split(',').Select(x => x.Trim()).ToList(); continue; }
                var pr = typeof(PlatformGirdi).GetProperty(ad) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + ad);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1])
                         : pr.PropertyType.IsEnum ? Enum.Parse(pr.PropertyType, p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        internal static string Dokum(PlatformHesap h)
        {
            var m = h.M; var sb = new StringBuilder();
            sb.AppendLine($"Birim {m.A.Birim} | kot sıfırı {m.KotSifir:0.000} ({(m.A.KotOkundu ? "çizimden" : "okunamadı")}) | döşeme {m.DosemeKalinligi:0} mm | kaplama {m.KaplamaH * 1000:0} mm, {m.KaplamaYuk:0.00} kN/m² | tali aralığı ≤ {m.TaliS * 100:0} cm{(m.TaliOtomatik ? " (otomatik)" : "")} | kenar payı {m.KenarE * 1000:0} mm");
            foreach (var b in m.Bloklar)
            {
                sb.AppendLine($"{b.Ad}: x {b.A.X0:0.000}–{b.A.X1:0.000}, y {b.A.Y0:0.000}–{b.A.Y1:0.000}, alan {b.A.Alan:0.00} m², q {b.Q:0.00} kN/m², zemin {b.ZeminEnAlcak:0.000}");
                foreach (var k in b.Kademeler) sb.AppendLine($"   kademe {k.No + 1}: x {k.K.X0:0.000}–{k.K.X1:0.000} ({k.K.Derinlik * 100:0.0} cm), kot {m.Kot(k.K.Z):0.000} (z {k.K.Z:0.000}), çelik üstü z {k.ZUst:0.000}, alan {k.Alan:0.00}, akslar {string.Join(",", k.Ist.Select(i => b.Ist[i].Ad))}, tali x: {string.Join(" ", k.Tali.Select(t => t.X.ToString("0.000")))}");
                sb.AppendLine("   akslar: " + string.Join("  ", b.Ist.Select(s => $"{s.Ad}@{s.X:0.000}{(s.Riht ? "r" : "")}")));
                sb.AppendLine("   hatlar: " + string.Join("  ", b.Hat.Select(s => $"{s.Ad}@{s.Y:0.000}")));
                sb.AppendLine($"   düğüm {b.Dugumler.Count}, eleman {b.Elemanlar.Count}, kolon {b.Uyeler.Count(u => u.Tur == ElemanTuru.Kolon)}, ana {b.Uyeler.Count(u => u.Tur == ElemanTuru.Ana)}, tali {b.Uyeler.Count(u => u.Tur == ElemanTuru.Tali)}, çapraz {b.Uyeler.Count(u => u.Tur == ElemanTuru.Capraz)}");
                sb.AppendLine("   çaprazlı gözler: " + string.Join(" ", b.Paneller.Where(p => p.Tip != CaprazTipi.Yok).Select(p => $"{p.Anahtar}={p.Tip}")));
                var bc = h.Cozum[b];
                double rg = 0, rq = 0, rex = 0, rey = 0;
                foreach (var d in b.Dugumler.Where(d => d.Mesnet)) { rg += bc.R[0][d.No * 6 + 2]; rq += bc.R[1][d.No * 6 + 2]; rex += bc.R[2][d.No * 6]; rey += bc.R[3][d.No * 6 + 1]; }
                sb.AppendLine($"   yük: çelik {b.WG1:0.00}, kaplama+ilave {b.WG2:0.00}, hareketli {b.WQ:0.00} kN (q·alan {b.Q * b.A.Alan:0.00}) | tepki G {rg:0.000}, Q {rq:0.000}, Ex {rex:0.000}, Ey {rey:0.000}");
                sb.AppendLine("   modlar: " + string.Join(" | ", bc.Modlar.Select((q, i) => $"{i + 1}: {q.F:0.00} Hz düşey %{q.DuseyPay * 100:0}")));
                // sınır denetimi: taban levhası köşeleri plan sınırı içinde, çelik üstü bitmiş kotun altında, çelik rıht düzlemini aşmıyor
                {
                    var z = h.Duzen; double enAz = double.MaxValue; int disarida = 0;
                    foreach (var u in b.Kolonlar)
                        foreach (var (dx, dy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                        {
                            var q = new P2(u.D[0].P.X + dx * z.B / 2000, u.D[0].P.Y + dy * z.L / 2000);
                            if (!Cokgen.Icinde(b.A.Plan, q)) disarida++; else enAz = Math.Min(enAz, Cokgen.KenaraUzaklik(b.A.Plan, q));
                        }
                    double bk = Math.Max(m.Kolon.H, m.Kolon.B) / 1000, ustFark = b.Kademeler.Min(k => k.K.Z - k.ZUst), rihtAsim = 0;
                    foreach (var s in b.Ist.Where(s => s.Riht)) rihtAsim = Math.Max(rihtAsim, bk / 2 - Math.Abs(s.X - s.DuzlemX));
                    sb.AppendLine($"   sınır: plan dışında levha köşesi {disarida}, levha – plan sınırı en az {enAz * 1000:0} mm, çelik üstü bitmiş kotun {ustFark * 1000:0} mm altında, kolonun rıht düzlemini aşması {Math.Max(0, rihtAsim) * 1000:0} mm");
                }
            }
            sb.AppendLine($"Kolon ayağı: {h.Duzen.Tanim} | kaynak a kolon {h.KaynakKolon:0.#}, kiriş {h.KaynakKiris:0.#}");
            sb.AppendLine($"Frekans düşey {h.FrekansDusey:0.00} Hz, yatay {h.FrekansYanal:0.00} Hz | en büyük sehim {h.SehimMax:0.00} mm ({h.SehimYeri}) | süre {h.HesapSuresi:0} ms");
            foreach (var e in h.Tumu)
            {
                sb.AppendLine($"[{e.Ad}] {e.Kesit} oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                foreach (var k in e.Kontroller) sb.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
                if (e.D.Count > 0) sb.AppendLine("    " + string.Join(" ", e.D.Select(x => $"{x.Key}={x.Value:0.###}")));
                foreach (var n in e.Notlar) sb.AppendLine("    not: " + n);
            }
            foreach (var u in m.A.Uyarilar.Concat(m.Uyarilar)) sb.AppendLine("UYARI: " + u);
            return sb.ToString();
        }

        /// <summary>Çözücü doğrulaması: kapalı çözümü bilinen sistemler.</summary>
        internal static string CozucuTesti()
        {
            var sb = new StringBuilder();
            const double EI = 1000, EA = 1e6, GJ = 500;
            Cubuk3D C(int i, int j, P3 a, P3 b) => new() { I = i, J = j, L = (b - a).Boy, R = Cubuk3D.Eksenler(a, b), EA = EA, EIy = EI, EIz = EI, GJ = GJ };
            {
                var p = new[] { new P3(0, 0, 0), new P3(2, 0, 0), new P3(4, 0, 0) };
                var t = new bool[18]; t[0] = t[1] = t[2] = t[3] = true; t[13] = t[14] = true;
                var c = new Cozucu(3, t, new() { C(0, 1, p[0], p[1]), C(1, 2, p[1], p[2]) });
                var f = new double[18]; f[6 + 2] = -10;
                var u = c.Coz(f); var uf = c.Cubuklar[0].UcKuvvet(u);
                sb.AppendLine($"Basit kiriş: δ = {-u[8]:0.000000} (0,013333), M = {Math.Abs(uf[10]):0.000} (10), mesnet {c.Tepki(u, f)[2]:0.000} (5)");
            }
            {
                var p = new[] { new P3(0, 0, 0), new P3(3, 0, 0) };
                var t = new bool[12]; for (int i = 0; i < 6; i++) t[i] = true;
                var c = new Cozucu(2, t, new() { C(0, 1, p[0], p[1]) });
                var f = new double[12]; f[6 + 1] = 5; f[6 + 3] = 2;
                var u = c.Coz(f);
                sb.AppendLine($"Konsol: δy = {u[7]:0.000000} (0,045), φx = {u[9]:0.000000} (0,012), ankastre M = {Math.Abs(c.Tepki(u, f)[5]):0.000} (15)");
            }
            {
                int n = 20; var p = Enumerable.Range(0, n + 1).Select(i => new P3(4.0 * i / n, 0, 0)).ToArray();
                var t = new bool[(n + 1) * 6]; t[0] = t[1] = t[2] = t[3] = true; t[n * 6 + 1] = t[n * 6 + 2] = true;
                for (int i = 0; i <= n; i++) t[i * 6 + 1] = true;
                var c = new Cozucu(n + 1, t, Enumerable.Range(0, n).Select(i => C(i, i + 1, p[i], p[i + 1])).ToList());
                double mBirim = 0.1; var kutle = new double[(n + 1) * 6];
                for (int i = 0; i <= n; i++) { double mm = mBirim * 4.0 / n * (i == 0 || i == n ? 0.5 : 1); kutle[i * 6] = kutle[i * 6 + 1] = kutle[i * 6 + 2] = mm; }
                double beklenen = Math.PI / 2 / 16 * Math.Sqrt(EI / mBirim);
                var md = c.Modlar(kutle, 3, 60, 1e-9).Where(q => q.F > 0.1).Select(q => q.F).ToList();
                sb.AppendLine($"Basit kiriş modları: {string.Join(" / ", md.Select(f => f.ToString("0.000")))} Hz (eğilme: {beklenen:0.000} / {4 * beklenen:0.000} / {9 * beklenen:0.000})");
            }
            {
                var p = new[] { new P3(0, 0, 0), new P3(2, 0, 1.5), new P3(4, 0, 3) };
                var t = new bool[18]; t[0] = t[1] = t[2] = t[3] = true; t[13] = t[14] = true;
                var c = new Cozucu(3, t, new() { C(0, 1, p[0], p[1]), C(1, 2, p[1], p[2]) });
                var f = new double[18]; f[6 + 2] = -12;
                var u = c.Coz(f); var r = c.Tepki(u, f); var uf = c.Cubuklar[0].UcKuvvet(u);
                sb.AppendLine($"Eğik kiriş: Rz = {r[2]:0.000} + {r[14]:0.000} (6 + 6), Rx = {r[0]:0.000} (0), M orta = {Math.Abs(uf[10]):0.000} (12), N alt = {-uf[0]:0.000} (−3,6)");
            }
            return sb.ToString();
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // Doğrulama: CelikPlatform.exe --test <altlik.dwg> <cikti.pdf>   (PLT_TEST="Ad=değer;…", PLT_ONER=1, PLT_COZ=1)
            if (args.Length >= 3 && args[0] == "--test")
            {
                var log = new StringBuilder();
                try
                {
                    var g = new PlatformGirdi { DwgYolu = args[1] };
                    Ata(g, Environment.GetEnvironmentVariable("PLT_TEST"));
                    var a = Altlik.Oku(args[1]);
                    log.Append(CozucuTesti());
                    if (Environment.GetEnvironmentVariable("PLT_ONER") == "1") { var sw = System.Diagnostics.Stopwatch.StartNew(); g = PlatformHesap.Oner(a, g, out var d); log.AppendLine($"ÖNERİ ({sw.Elapsed.TotalSeconds:0.0} s): " + (d.Count == 0 ? "değişiklik yok" : string.Join(" | ", d))); }
                    if (Environment.GetEnvironmentVariable("PLT_COZ") == "1") { g = PlatformHesap.YetersizleriCoz(a, g, out var d); log.AppendLine("ÇÖZ: " + (d.Count == 0 ? "değişiklik yok" : string.Join(" | ", d))); }
                    var h = new PlatformHesap(a, g);
                    log.Append(Dokum(h));
                    Ciktilar(h, args[2], log);
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log.ToString());
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log + "\n" + ex);
                    return 1;
                }
            }
            return Calistir(args);
        }

        static partial void CiktilarEk(PlatformHesap h, string pdf, StringBuilder log);
        private static void Ciktilar(PlatformHesap h, string pdf, StringBuilder log) => CiktilarEk(h, pdf, log);
        private static int Calistir(string[] args)
        {
            ApplicationConfiguration.Initialize();
            // Simge üretimi: CelikPlatform.exe --simge <platform.ico> [onizleme.png]
            if (args.Length >= 2 && args[0] == "--simge") { Simge.Yaz(args[1], args.Length > 2 ? args[2] : null); return 0; }
            // Ekran denetimi: CelikPlatform.exe --ekran <cikti.png> [altlik.dwg]   (PLT_TEST="Ad=değer;…", PLT_SEKME=0..7, PLT_TIKLA="P2|X|A|7-8;…")
            if (args.Length >= 2 && args[0] == "--ekran")
            {
                var f = new AnaForm { Otomatik = true };
                f.Shown += async (s, e) =>
                {
                    try
                    {
                        f.TestAta(Environment.GetEnvironmentVariable("PLT_TEST"));
                        if (args.Length >= 3) await f.DwgYukle(args[2]); else await f.Hesapla();
                        f.TestSekme(int.TryParse(Environment.GetEnvironmentVariable("PLT_SEKME"), out var sk) ? sk : 0);
                        Application.DoEvents();
                        var log = new StringBuilder();
                        foreach (var a in (Environment.GetEnvironmentVariable("PLT_TIKLA") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
                        {
                            bool ok = f.TestTikla(a.Trim());
                            for (int i = 0; i < 40; i++) { await Task.Delay(100); Application.DoEvents(); }
                            log.AppendLine($"{a}: {(ok ? "tıklandı" : "BULUNAMADI")} → {(f.Oku().Caprazlar.TryGetValue(a.Trim(), out var t) ? t.ToString() : "kayıt yok")}");
                        }
                        if (log.Length > 0) File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), log.ToString());
                        await Task.Delay(400); Application.DoEvents();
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
