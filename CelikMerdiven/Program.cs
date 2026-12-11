using System.Globalization;
using System.Text;

namespace CelikMerdiven
{
    internal static class Program
    {
        /// <summary>Formdaki / test ortamındaki "Ad=değer;Ad=değer" atamalarını girdiye uygular.</summary>
        internal static void Ata(MerdivenGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2);
                if (p[0].Trim().StartsWith("Elle."))
                {
                    // eleman bazında elle ayar: Elle.<eleman>.<alan>=<değer>   (ör. Elle.M2.Hef=300, Elle.K3.Profil=RH200x100x5)
                    var q = p[0].Trim().Split('.');
                    if (!g.Elle.TryGetValue(q[1], out var ea)) g.Elle[q[1]] = ea = new ElemanAyar();
                    var ep = typeof(ElemanAyar).GetProperty(q[2]) ?? throw new InvalidOperationException("Bilinmeyen elle alan: " + q[2]);
                    var t = Nullable.GetUnderlyingType(ep.PropertyType) ?? ep.PropertyType;
                    ep.SetValue(ea, t == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture) : t == typeof(int) ? int.Parse(p[1]) : t == typeof(bool) ? bool.Parse(p[1]) : p[1]);
                    continue;
                }
                var pr = typeof(MerdivenGirdi).GetProperty(p[0].Trim()) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + p[0]);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1])
                         : pr.PropertyType.IsEnum ? Enum.Parse(pr.PropertyType, p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        internal static string Dokum(MerdivenHesap h)
        {
            var m = h.M; var sb = new StringBuilder();
            sb.AppendLine($"Birim {m.A.Birim} | rıht {m.Rihtlar.Count} × {m.RihtH * 100:0.00} cm | yol {m.YolBoy:0.00} m | alan {m.ToplamAlan:0.00} m²");
            foreach (var k in m.Kollar) sb.AppendLine($"  Kol {k.No}: rıht {k.IlkRiht + 1}–{k.SonRiht + 1}, {k.BasamakSayisi} basamak × {k.BasamakGen * 100:0.0} cm, genişlik {k.Genislik * 100:0} cm, kot {k.Z0:0.000} → {k.Z1:0.000}, eğim {k.EgimDerece:0.0}°");
            foreach (var b in m.Bolgeler.Where(b => b.Sahanlik)) sb.AppendLine($"  {b.Ad}: kot {b.Kot:0.000}, alan {b.Alan:0.000} m², köşe {string.Join(" ", b.Kose.Select(p => $"({p.X:0.00},{p.Y:0.00})"))}");
            sb.AppendLine($"Düğüm {m.Dugumler.Count}, eleman {m.Elemanlar.Count}, hat {m.Hatlar.Count}, kolon {m.Kolonlar.Count}");
            foreach (var x in m.Hatlar) sb.AppendLine($"  {x.Ad}: ({x.Eksen.A.X:0.00},{x.Eksen.A.Y:0.00})→({x.Eksen.B.X:0.00},{x.Eksen.B.Y:0.00}) boy {x.Boy:0.000} m, ana düğüm: {string.Join(" ", x.Ana.Select(a => $"({a.D.P.X:0.00},{a.D.P.Y:0.00}) z{a.D.P.Z:0.000}{(a.D.Mesnet != null ? "[" + a.D.Mesnet + "]" : "")}"))}; G {x.YukG:0.00} Q {x.YukQ:0.00} kN");
            foreach (var k in m.Kolonlar) sb.AppendLine($"  {k.Ad}: ({k.P.X:0.00},{k.P.Y:0.00}) boy {k.Boy:0.000} m");
            sb.AppendLine($"Yük toplamları (kN): öz ağırlık {m.WG1:0.00}, basamak {m.WBasamak:0.00} ({m.BasamakG:0.000} kN/m²), kaplama {m.WKaplama:0.00}, korkuluk {m.WKorkuluk:0.00}, hareketli {m.WQ:0.00}");
            double rg = h.Tepkiler.Sum(t => t.G[2]), rq = h.Tepkiler.Sum(t => t.Q[2]);
            sb.AppendLine($"Tepki toplamı: G {rg:0.000} (yük {m.WG1 + m.WBasamak + m.WKaplama + m.WKorkuluk:0.000}), Q {rq:0.000} (yük {m.WQ:0.000})");
            foreach (var t in h.Tepkiler) sb.AppendLine($"  {t.D.Ad} {t.D.Mesnet} ({t.D.P.X:0.00},{t.D.P.Y:0.00},{t.D.P.Z:0.00}): G[{string.Join(" ", t.G.Take(3).Select(v => v.ToString("0.00")))}] Q[{string.Join(" ", t.Q.Take(3).Select(v => v.ToString("0.00")))}] N {t.NMin:0.00}…{t.NMax:0.00} V {t.VMax:0.00} M {t.MMax:0.00}");
            sb.AppendLine($"Frekans {h.Frekans:0.00} Hz | en büyük sehim {h.SehimMax:0.00} mm ({h.SehimYeri})");
            sb.AppendLine("Modlar: " + string.Join(" | ", h.Modlar.Select((q, i) => $"{i + 1}: {q.F:0.00} Hz düşey %{q.DuseyPay * 100:0}")) + $" → düşey {h.FrekansDusey:0.00}, yanal {h.FrekansYanal:0.00} Hz");
            foreach (var dd in m.Dugumler.Where(q => q.Mesnet == "Betonarme")) { var hh = h.HatOf(dd); bool bs = hh.Ana[0].D == dd; sb.AppendLine($"  {dd.Ad}: mesnet kotu {m.MesnetKotu(dd.P.Plan):0.000}, Kot {m.Kot(dd.P.Plan):0.000}, limon üstü uçta {hh.Ust(bs ? 0 : hh.L, bs ? 1 : -1):0.000}, 3 cm içeride {hh.Ust(bs ? 0.03 : hh.L - 0.03, bs ? 1 : -1):0.000}, alın üst derinliği {h.AlinUstDerinligi(dd, h.Duzen(dd)):0.000}"); }
            foreach (var e in h.Tumu)
            {
                sb.AppendLine($"[{e.Ad}] {e.Kesit} oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                foreach (var k in e.Kontroller) sb.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
                if (e.D.Count > 0) sb.AppendLine("    " + string.Join(" ", e.D.Select(x => $"{x.Key}={x.Value:0.###}")));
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
            // 1) basit kiriş L = 4, ortada P = 10: δ = PL³/48EI = 0,013333; M = 10
            {
                var p = new[] { new P3(0, 0, 0), new P3(2, 0, 0), new P3(4, 0, 0) };
                var t = new bool[18]; t[0] = t[1] = t[2] = t[3] = true; t[13] = t[14] = true;
                var c = new Cozucu(3, t, new() { C(0, 1, p[0], p[1]), C(1, 2, p[1], p[2]) });
                var f = new double[18]; f[6 + 2] = -10;
                var u = c.Coz(f); var uf = c.Cubuklar[0].UcKuvvet(u);
                sb.AppendLine($"Basit kiriş: δ = {-u[8]:0.000000} (0,013333), M = {Math.Abs(uf[10]):0.000} (10), mesnet {c.Tepki(u, f)[2]:0.000} (5)");
            }
            // 2) konsol L = 3, uçta P = 5 (yatay y yönünde): δ = PL³/3EI = 0,045; uçta burulma T = 2: φ = TL/GJ = 0,012
            {
                var p = new[] { new P3(0, 0, 0), new P3(3, 0, 0) };
                var t = new bool[12]; for (int i = 0; i < 6; i++) t[i] = true;
                var c = new Cozucu(2, t, new() { C(0, 1, p[0], p[1]) });
                var f = new double[12]; f[6 + 1] = 5; f[6 + 3] = 2;
                var u = c.Coz(f);
                sb.AppendLine($"Konsol: δy = {u[7]:0.000000} (0,045), φx = {u[9]:0.000000} (0,012), ankastre M = {Math.Abs(c.Tepki(u, f)[5]):0.000} (15)");
            }
            // 3) basit kirişin birinci doğal frekansı: f = (π/2L²)·√(EI/m)
            {
                int n = 20; var p = Enumerable.Range(0, n + 1).Select(i => new P3(4.0 * i / n, 0, 0)).ToArray();
                var t = new bool[(n + 1) * 6]; t[0] = t[1] = t[2] = t[3] = true; t[n * 6 + 1] = t[n * 6 + 2] = true;
                for (int i = 0; i <= n; i++) t[i * 6 + 1] = true;   // düzlem dışı tutulu
                var c = new Cozucu(n + 1, t, Enumerable.Range(0, n).Select(i => C(i, i + 1, p[i], p[i + 1])).ToList());
                double mBirim = 0.1; var kutle = new double[(n + 1) * 6];
                for (int i = 0; i <= n; i++) { double mm = mBirim * 4.0 / n * (i == 0 || i == n ? 0.5 : 1); kutle[i * 6] = kutle[i * 6 + 1] = kutle[i * 6 + 2] = mm; }
                double beklenen = Math.PI / 2 / 16 * Math.Sqrt(EI / mBirim);
                sb.AppendLine($"Basit kiriş frekansı: {c.Frekans(kutle).F:0.0000} Hz ({beklenen:0.0000})");
                var md = c.Modlar(kutle, 3).Where(q => q.F > 0.1).Select(q => q.F).ToList();   // düşey eğilme modları f·n² (eksenel mod da çıkabilir)
                sb.AppendLine($"Basit kiriş modları: {string.Join(" / ", md.Select(f => f.ToString("0.000")))} Hz (eğilme: {beklenen:0.000} / {4 * beklenen:0.000} / {9 * beklenen:0.000})");
            }
            // 4) eğik (3-4-5) çubuk, alt uç mafsal, üst uç düşey kayıcı; düşey P = 12 ortada: düşey tepkiler 6 + 6, yatay tepki 0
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
            // Doğrulama: CelikMerdiven.exe --test <altlik.dwg> <cikti.pdf>   (MER_TEST="Ad=değer;…")
            if (args.Length >= 3 && args[0] == "--test")
            {
                var log = new StringBuilder();
                try
                {
                    var g = new MerdivenGirdi { DwgYolu = args[1] };
                    Ata(g, Environment.GetEnvironmentVariable("MER_TEST"));
                    var a = Altlik.Oku(args[1]);
                    // test: altlığa ek kiriş (model koordinatı, m): MER_EK_KIRIS="x1,y1,x2,y2;…"
                    foreach (var s in (Environment.GetEnvironmentVariable("MER_EK_KIRIS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries)) { var v = s.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray(); a.Kirisler.Add(new Seg(new P2(v[0], v[1]), new P2(v[2], v[3]))); }
                    if (Environment.GetEnvironmentVariable("MER_ONER") == "1") { g = MerdivenHesap.Oner(a, g, out var deg); log.AppendLine("Öneri: " + string.Join(" ; ", deg)); }
                    if (Environment.GetEnvironmentVariable("MER_MIN") == "1") { var sw2 = System.Diagnostics.Stopwatch.StartNew(); g = MerdivenHesap.MinimumCoz(a, g, out var dm, out bool okm); log.AppendLine($"Minimum ({sw2.Elapsed.TotalSeconds:0} s, {(okm ? "yeterli" : "YETERSİZ")}): " + string.Join(" ; ", dm)); }
                    if (Environment.GetEnvironmentVariable("MER_COZ") == "1") { g = MerdivenHesap.YetersizleriCoz(a, g, out var deg2); log.AppendLine("Çöz: " + string.Join(" ; ", deg2)); }
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var h = new MerdivenHesap(a, g);
                    log.AppendLine($"Hesap süresi {sw.ElapsedMilliseconds} ms");
                    log.Append(CozucuTesti());
                    log.Append(Dokum(h));
                    var pafta = CizimUret.Uret(h);
                    string dwg = Path.ChangeExtension(args[2], ".dwg");
                    DwgYazici.Yaz(pafta.Tum, dwg);
                    log.AppendLine($"DWG: {dwg} ({pafta.Tum.Ogeler.Count} öğe)");
                    foreach (var (ad, c) in pafta.Gorunusler.Append(new KeyValuePair<string, CelikCati.Cizim>("pafta", pafta.Tum)).Select(k => (k.Key, k.Value)))
                    {
                        var b = c.Sinir(); double kat = double.TryParse(Environment.GetEnvironmentVariable("MER_PNG_KAT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var kk) ? kk : 1; double o = kat * Math.Min(2600 / Math.Max(b.X1 - b.X0, 1), 2000 / Math.Max(b.Y1 - b.Y0, 1));
                        using var bmp = new System.Drawing.Bitmap((int)((b.X1 - b.X0) * o) + 40, (int)((b.Y1 - b.Y0) * o) + 40);
                        using (var gr = System.Drawing.Graphics.FromImage(bmp)) { gr.Clear(System.Drawing.Color.White); CelikCati.CizimGdi.Ciz(gr, new System.Drawing.RectangleF(20, 20, bmp.Width - 40, bmp.Height - 40), c); }
                        bmp.Save(Path.Combine(Path.GetDirectoryName(args[2]), Path.GetFileNameWithoutExtension(args[2]) + "_" + ad + ".png"));
                    }
                    try { MerdivenRapor.Uret(h, args[2], false); log.AppendLine("PDF: " + args[2]); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log.ToString());
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log + "\n" + ex);
                    return 1;
                }
            }
            ApplicationConfiguration.Initialize();
            // Ekran denetimi: CelikMerdiven.exe --ekran <cikti.png> [altlik.dwg]   (MER_TEST="Ad=değer;…", MER_SEKME=0..5)
            if (args.Length >= 2 && args[0] == "--ekran")
            {
                var f = new AnaForm { Otomatik = true };
                f.Shown += async (s, e) =>
                {
                    await Task.Delay(500);
                    f.TestAta(Environment.GetEnvironmentVariable("MER_TEST"));
                    if (args.Length >= 3) await f.DwgYukle(args[2]);
                    await Task.Delay(1500); Application.DoEvents();
                    if (Environment.GetEnvironmentVariable("MER_SEC") is string sec && sec.Length > 0) { f.TestSec(sec); await Task.Delay(300); Application.DoEvents(); }
                    using var bmp = new System.Drawing.Bitmap(f.Width, f.Height);
                    f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                    bmp.Save(args[1]);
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
