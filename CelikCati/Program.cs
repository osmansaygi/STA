using GesRaporu;

namespace CelikCati
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Çatı yüzeyi denetimi: CelikCati.exe --yuzey <mimari.dwg> <cikti.png>
            if (args.Length >= 3 && args[0] == "--yuzey")
            {
                var sb = new System.Text.StringBuilder();
                try
                {
                    var b = DwgBilgi.Oku(args[1]);
                    var blok = b.Bloklar[0]; b.BlokSec(blok);
                    var baslik = b.VarsayilanCatiBasligi(blok.Planlar.Count > 0 ? blok.Planlar : b.PlanBasliklari);
                    var plan = b.PlanCiz(baslik, 2.095, 1.039);
                    var m = MimariCati.Bul(plan);
                    sb.AppendLine($"plan={baslik?.Metin} çizgi={m.Cizgiler.Count} köşegen={m.Kosegenler.Count} çokgen={m.Cokgenler.Count} açı={m.AciDerece}");
                    foreach (var c in m.IcSacaklar) sb.AppendLine("  iç saçak: " + string.Join(" ", c.Select(p => $"({p.X:0.00},{p.Y:0.00})")));
                    foreach (var c in m.Cokgenler) sb.AppendLine("  " + string.Join(" ", c.Select(p => $"({p.X:0.00},{p.Y:0.00})")));
                    CatiYuzey y = null;
                    if (m.Cokgenler.Count > 0)
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        y = CatiYuzey.Olustur(m.Cokgenler, null, m.IcSacaklar);
                        sb.AppendLine($"yüzey: alan={y.Alan:0.0} m² Dmax={y.DMax:0.00} düzlem={y.Duzlemler.Count} kırık={y.Kiriklar.Count} ({sw.ElapsedMilliseconds} ms) uyum={m.UyumHesapla(y):0.00}");
                        foreach (var k in y.Kiriklar) sb.AppendLine($"  {k.Tur} ({k.X1:0.00},{k.Y1:0.00})-({k.X2:0.00},{k.Y2:0.00})");
                    }
                    sb.AppendLine(string.Join(" | ", m.Notlar));
                    double w = m.Cizgiler.Max(c => Math.Max(c.X1, c.X2)), h = m.Cizgiler.Max(c => Math.Max(c.Y1, c.Y2)), o = 1500 / Math.Max(w, h);
                    using var bmp = new System.Drawing.Bitmap((int)(w * o) + 20, (int)(h * o) + 20);
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.Clear(System.Drawing.Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                        System.Drawing.PointF P(double x, double yy) => new((float)(x * o + 10), (float)((h - yy) * o + 10));
                        using var gri = new System.Drawing.Pen(System.Drawing.Color.Silver, 1);
                        foreach (var c in m.Cizgiler) g.DrawLine(gri, P(c.X1, c.Y1), P(c.X2, c.Y2));
                        using var mavi = new System.Drawing.Pen(System.Drawing.Color.Blue, 3);
                        foreach (var c in m.Cokgenler) g.DrawPolygon(mavi, c.Select(p => P(p.X, p.Y)).ToArray());
                        foreach (var k in m.Koseler) { using var br = new System.Drawing.SolidBrush(k.Kullanildi ? System.Drawing.Color.Blue : k.Dis ? System.Drawing.Color.OrangeRed : System.Drawing.Color.Purple); var q = P(k.X, k.Y); g.FillEllipse(br, q.X - 6, q.Y - 6, 12, 12); g.DrawLine(System.Drawing.Pens.Black, q.X, q.Y, q.X + k.Hx * 16, q.Y); g.DrawLine(System.Drawing.Pens.Black, q.X, q.Y, q.X, q.Y - k.Vy * 16); }
                        if (y != null)
                            foreach (var k in y.Kiriklar)
                            {
                                using var pen = new System.Drawing.Pen(k.Tur == KirikTuru.Mahya ? System.Drawing.Color.Red : k.Tur == KirikTuru.Kirim ? System.Drawing.Color.Green : k.Tur == KirikTuru.IcSacak ? System.Drawing.Color.DodgerBlue : System.Drawing.Color.Magenta, 2.5f);
                                g.DrawLine(pen, P(k.X1, k.Y1), P(k.X2, k.Y2));
                            }
                    }
                    bmp.Save(args[2]);
                }
                catch (Exception ex) { sb.AppendLine(ex.ToString()); }
                File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), sb.ToString());
                return 0;
            }

            // Doğrulama: CelikCati.exe --test <mimari.dwg|-> <cikti.pdf>  (arayüzsüz; DWG ve PDF yan yana üretilir)
            if (args.Length >= 3 && args[0] == "--test")
            {
                var log = new System.Text.StringBuilder();
                try
                {
                    var gj = Environment.GetEnvironmentVariable("CATI_GIRDI");   // kayıtlı girdi JSON (form kaydı)
                    var g = string.IsNullOrEmpty(gj) ? new CatiGirdi() : System.Text.Json.JsonSerializer.Deserialize<CatiGirdi>(File.ReadAllText(gj));
                    var ortam = Environment.GetEnvironmentVariable("CATI_TEST");
                    if (!string.IsNullOrEmpty(ortam))
                        foreach (var kv in ortam.Split(';', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var p = kv.Split('=', 2);
                            var pr = typeof(CatiGirdi).GetProperty(p[0].Trim());
                            object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture)
                                     : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1])
                                     : pr.PropertyType == typeof(CatiTipi) ? Enum.Parse<CatiTipi>(p[1]) : p[1];
                            pr.SetValue(g, v);
                        }
                    var yuzey = Environment.GetEnvironmentVariable("CATI_YUZEY");     // "eksen,C,işaret,eğim|…" (farklı eğimli yüzeyler)
                    if (!string.IsNullOrEmpty(yuzey))
                        foreach (var k in yuzey.Split('|', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var p = k.Split(',');
                            var ic = System.Globalization.CultureInfo.InvariantCulture;
                            g.YuzeyEgimleri.Add(new YuzeyEgim { Eksen = p[0], C = double.Parse(p[1], ic), Isaret = int.Parse(p[2]), Egim = double.Parse(p[3], ic), Bant = p.Length > 4 && p[4] == "b" });
                        }
                    var dl = Environment.GetEnvironmentVariable("CATI_DELIK");      // "baca: x0,y0; x1,y1|hacim: …"
                    if (!string.IsNullOrEmpty(dl)) g.Delikler = DelikBul.Oku(dl.Replace('|', '\n'));
                    var cap = Environment.GetEnvironmentVariable("CATI_CAPRAZ");     // "y,C|x,C" (y = C: x doğrultusunda dikme sırası)
                    if (!string.IsNullOrEmpty(cap))
                        foreach (var k in cap.Split('|', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var p = k.Split(',');
                            g.CaprazHatlari.Add(new CaprazHat { XBoyunca = p[0] == "y", C = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) });
                        }
                    var katman = Environment.GetEnvironmentVariable("CATI_KATMAN");   // "Malzeme:t|Malzeme:t"
                    if (!string.IsNullOrEmpty(katman))
                        foreach (var k in katman.Split('|', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var p = k.Split(':');
                            var kk = new KaplamaKatmani { Malzeme = p[0], Kalinlik = double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) };
                            kk.Agirlik = KaplamaKatalogu.Agirlik(kk);
                            g.Katmanlar.Add(kk);
                        }
                    DwgBilgi.PlanCizimi plan = null; MimariCati mim = null;
                    if (args[1] != "-")
                    {
                        g.DwgYolu = args[1];
                        var b = DwgBilgi.Oku(args[1]);
                        var blok = b.Bloklar[0];
                        b.BlokSec(blok);
                        string K(string a) => b.Kapak.TryGetValue(a, out var v) ? v : "";
                        g.Il = b.Il ?? ""; g.Ilce = b.Ilce ?? ""; g.Mahalle = K("MAHALLE"); g.Pafta = K("PAFTA"); g.Ada = K("ADA"); g.Parsel = K("PARSEL");
                        g.Blok = K("BLOK"); g.YapiCinsi = K("CİNSİ"); g.KatAdedi = K("KAT ADEDİ"); g.KullanimAmaci = K("KULLANIM AMACI"); g.YapiSahibi = K("YAPI SAHİBİ");
                        if (b.SifirKotu != null) g.Rakim = Math.Round(b.SifirKotu.Value);
                        else if (RakimDeposu.Rakim(g.Il, g.Ilce) is double rt) { g.Rakim = rt; log.AppendLine($"Rakım ilçe tablosundan: {g.Il}/{g.Ilce} {rt:0} m"); }
                        log.AppendLine($"Rakım: {(b.SifirKotu != null ? $"DWG ±0,00 = {b.SifirKotu:0.00} m" : "DWG'de ±0,00 mutlak kotu bulunamadı")} → {g.Rakim} m");
                        g.KarBolgesi = BolgeDeposu.Bolge(g.Il, g.Ilce) ?? g.KarBolgesi;
                        log.AppendLine($"Kapak: sahibi '{g.YapiSahibi}', {g.Il}/{g.Ilce}, mah. '{g.Mahalle}', pafta '{g.Pafta}', ada '{g.Ada}', parsel '{g.Parsel}', kat '{g.KatAdedi}', cinsi '{g.YapiCinsi}'");
                        var kat = KatmanliCati.Bul(b);
                        if (kat?.KapakVar == true) log.AppendLine("Çizimde mimari kapak bulundu: kapak bölgesi çatı okumasından hariç tutuldu.");
                        var baslik = b.VarsayilanCatiBasligi(blok.Planlar.Count > 0 ? blok.Planlar : b.PlanBasliklari);
                        g.CatiPlaniBasligi = kat != null ? KatmanliCati.Baslik : baslik?.Metin ?? "";
                        plan = kat != null ? kat.Plan : b.PlanCiz(baslik, 2.095, 1.039);
                        var bh = b.BinaYuksekligi(plan, out _); if (bh != null) g.BinaYuksekligi = bh.Value;
                        if (kat != null)
                        {
                            var eg = kat.Egim(out var ek_); if (eg != null) { g.EgimYuzde = eg.Value; log.AppendLine("Eğim: %" + eg + " " + ek_); }
                            mim = MimariYerlesim.Uygula(g, plan, MimariCati.Katmanli(kat, g.EgimYuzde));
                            g.YuzeyEgimleri = mim.YuzeyEgimleri.ToList();
                            log.AppendLine($"Katmanlı çatı: {kat.Sinirlar.Count} sınır, {kat.Oklar.Count} eğim oku ({string.Join(" ", kat.Oklar.Select(o => $"%{o.Egim:0.#}({o.Dx:0},{o.Dy:0})"))}), mahya {kat.MahyaKotu}, döşeme {kat.DosemeKotu}; yüzey eğimleri {g.YuzeyEgimleri.Count}");
                            log.AppendLine($"Mimari: {mim?.Cokgenler.Count} saçak çokgeni, uyum {mim?.Uyum:0.00}; " + string.Join(" | ", mim?.Notlar ?? new()));
                            log.AppendLine(MimariYerlesim.KotlariUygula(g, kat));
                        }
                        else if (plan != null) { var tip0 = g.Tip; var gy = string.IsNullOrEmpty(ortam) ? g : g.Kopya(); mim = MimariYerlesim.Uygula(gy, plan); if (!string.IsNullOrEmpty(ortam)) g.Tip = tip0; log.AppendLine($"Mimari: {mim?.Cokgenler.Count} saçak çokgeni, uyum {mim?.Uyum:0.00}; " + string.Join(" | ", mim?.Notlar ?? new())); var eg = MimariYerlesim.Egim(b, plan, out var ek_); if (eg != null) { g.EgimYuzde = eg.Value; log.AppendLine("Eğim: %" + eg + " " + ek_); } if (string.IsNullOrEmpty(ortam)) log.AppendLine(MimariYerlesim.KotlariUygula(g, b)); if (Environment.GetEnvironmentVariable("CATI_BESIK") == "1") g.Tip = CatiTipi.Besik; }
                        log.AppendLine($"Plan: {g.CatiPlaniBasligi} {plan?.Genislik * plan?.BirimMetre:0.00}x{plan?.Yukseklik * plan?.BirimMetre:0.00} m; H={g.BinaYuksekligi}");
                        if (plan != null && (g.MimariAkslar == null || g.MimariAkslar.Count == 0)) { g.MimariAkslar = MimariAksOku.Bul(b, plan, g.CatiPlaniBasligi, out var an); log.AppendLine("Mimari aks: " + an + " " + string.Join(" ", g.MimariAkslar.Select(a => $"{a.Ad}{(a.Dusey ? "x" : "y")}={a.C:0.###}"))); }
                        if (plan != null) log.AppendLine($"Plan dönüşümü: yerel x = (mimari x − {plan.MinX:0.###}) × {plan.BirimMetre}; yerel y = (mimari y − {plan.MinY:0.###}) × {plan.BirimMetre}");
                    }
                    var degisen = new List<string>();
                    var oneri = Environment.GetEnvironmentVariable("CATI_ONERME") == "1" ? g : CatiHesap.Oner(g, out degisen, Environment.GetEnvironmentVariable("CATI_MIN") == "1");
                    var h = new CatiHesap(oneri);
                    log.AppendLine("Öneri: " + string.Join(" ; ", degisen));
                    log.AppendLine($"Geo: GX={string.Join(",", h.Geo.GX.Select(x => x.ToString("0.00")))} GY={string.Join(",", h.Geo.GY.Select(x => x.ToString("0.00")))}");
                    log.AppendLine($"     dikme={h.Geo.Dikmeler.Count} mesnet={h.Geo.Mesnetler.Count} mertek={h.Geo.Mertekler.Count(m => m.Tur == CubukTuru.Mertek)} kırım={h.Geo.Mertekler.Count(m => m.Tur == CubukTuru.Kirim)} dere={h.Geo.Mertekler.Count(m => m.Tur == CubukTuru.Dere)} mahya={h.Geo.Mertekler.Count(m => m.Tur == CubukTuru.Mahya)} aşık={h.Geo.Asiklar.Count} a={h.Geo.AsikAraligiEgik:0.000} mahyaH={h.Geo.MahyaYuksekligi:0.00} kritik: boy={h.Geo.KritikBoy:0.00} mesnet=[{string.Join(" ", h.Geo.KritikMesnet.Select(v => v.ToString("0.00")))}] aşık={h.Geo.KritikAsik.Length} mafsallı={h.Mafsalli}");
                    log.AppendLine($"Kolon tipleri: {string.Join(", ", h.Geo.KolonTipleri.Select(t => $"{t.Etiket}={t.Boy:0.000}m x{t.Adet}"))}; çelik {h.Geo.CelikKg:0} kg");
                    { var k2 = CatiHesap.SurekliKiris(new[] { 0.0, 1, 2 }, new[] { true, true, true }); var k3 = CatiHesap.SurekliKiris(new[] { 0.0, 1, 2, 3 }, new[] { true, true, true, true }); var k1 = CatiHesap.SurekliKiris(new[] { 0.0, 1 }, new[] { true, true });
                      log.AppendLine($"Sürekli kiriş doğrulama: 1 açıklık M={k1.M:0.0000} D={k1.D:0.00000}; 2 açıklık M={k2.M:0.0000} R={k2.R:0.000} V={k2.V:0.000} D={k2.D:0.00000}; 3 açıklık M={k3.M:0.0000} R={k3.R:0.000} D={k3.D:0.00000}"); }
                    { var t2 = CatiHesap.SurekliKirisTekil(new[] { 0.0, 1, 2 }, new[] { true, true, true }, new double[3], 1); var t1 = CatiHesap.SurekliKirisTekil(new[] { 0.0, 0.5, 1 }, new[] { true, false, true }, new[] { 0.0, 1, 0 }, 0);
                      log.AppendLine($"Tekil sürekli doğrulama: 2 açıklık q=1 M={t2.M:0.0000} Rorta={t2.R[1]:0.0000} D={t2.D:0.00000}; tek açıklık P=1 ortada M={t1.M:0.0000} D={t1.D:0.000000} (beklenen 0,125 / 1,25 / 0,00540; 0,25 / 0,020833)"); }
                    log.AppendLine($"Aşık sürekli: {h.AsikSur}"); log.AppendLine($"RKat tüm={h.RKatTum:0.000} kritik={h.RKatKritik:0.000} hat={h.RKatHat} genişlik={h.Geo.KritikGenislik:0.000}");
                    log.AppendLine($"Delikler: {h.Geo.Delikler.Count} çerçeve {h.Geo.Cerceveler.Count}: " + string.Join(" ", h.Geo.Cerceveler.Select(q => $"{q.Tur}({q.X1:0.##},{q.Y1:0.##})-({q.X2:0.##},{q.Y2:0.##})")));
                    if (mim != null) log.AppendLine("Mimariden delik: " + DelikBul.Metin(DelikBul.Mimariden(mim, h.Geo.Yuzey)).Replace(Environment.NewLine, " | "));
                    log.AppendLine("Izgara dışı dikmeler: " + string.Join(" ", h.Geo.Dikmeler.Where(d => !h.Geo.GX.Any(x => Math.Abs(x - d.X) < 0.005) || !h.Geo.GY.Any(y => Math.Abs(y - d.Y) < 0.005)).Select(d => $"({d.X:0.###},{d.Y:0.###})")));
                    if (h.Geo.Dilatasyonlar.Count > 0) log.AppendLine($"Dilatasyon: {string.Join(" ", h.Geo.Dilatasyonlar.Select(d => (d.Dusey ? "x=" : "y=") + d.C.ToString("0.###")))}; mertek {h.Geo.DilatasyonMertekleri.Count}: {string.Join(" ", h.Geo.DilatasyonMertekleri.Select(q => $"({q.X1:0.###},{q.Y1:0.###})-({q.X2:0.###},{q.Y2:0.###})"))}; dikme: {string.Join(" ", h.Geo.Dikmeler.Where(d => h.Geo.Dilatasyonlar.Any(l => Math.Abs((l.Dusey ? d.X : d.Y) - l.C) < 0.5)).Select(d => $"({d.X:0.###},{d.Y:0.###})"))}");
                    log.AppendLine($"Yüzeyler: {string.Join(" ", h.Geo.Yuzey.Duzlemler.Select(d => $"{d.Eksen}{d.C:0.##}{(d.Isaret > 0 ? "+" : "-")}=%{h.Geo.TanAt(d) * 100:0.#}"))}; hesap eğimleri [{string.Join(" ", h.HesapEgimleri)}] → %{h.Geo.HesapEgimYuzde:0.##}; eğik alan {h.Geo.CatiAlaniEgik:0.00} m²");
                    log.AppendLine($"Kırıklar: {string.Join(" ; ", h.Geo.Yuzey.Kiriklar.Select(k => $"{k.Tur} ({k.X1:0.##},{k.Y1:0.##})-({k.X2:0.##},{k.Y2:0.##})"))}");
                    log.AppendLine($"Sk={h.Sk:0.00} s={h.Kar:0.00} Sd={h.SdYuk:0.00} q={h.Q:0.00} α={h.AlfaDerece:0.00} cpA={h.CpA} cpB={h.CpB} cpC={h.CpC}");
                    foreach (var e in h.Tumu)
                    {
                        log.AppendLine($"[{e.Ad}] oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                        foreach (var k in e.Kontroller) log.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
                        log.AppendLine("    " + string.Join(" ", e.D.Select(x => $"{x.Key}={x.Value:0.###}")));
                    }
                    var dwg = Path.ChangeExtension(args[2], ".dwg");
                    var cizim = CizimUretici.Uret(h, mim);
                    DwgYazici.Yaz(cizim, dwg);
                    log.AppendLine($"DWG: {dwg} ({cizim.Tum.Ogeler.Count} öğe)");
                    var pngGen = Environment.GetEnvironmentVariable("CATI_PNG");   // görünüşleri PNG olarak da yaz (genişlik, piksel)
                    if (int.TryParse(pngGen, out var pw) && pw > 200)
                        foreach (var (ad, gc) in cizim.Gorunusler)
                        {
                            var sb = gc.Sinir();
                            double gw = sb.X1 - sb.X0, gh = sb.Y1 - sb.Y0; if (gw <= 0 || gh <= 0) continue;
                            using var bmp = new System.Drawing.Bitmap(pw, Math.Max(50, (int)(pw * gh / gw)));
                            using (var gr = System.Drawing.Graphics.FromImage(bmp)) { gr.Clear(System.Drawing.Color.White); CizimGdi.Ciz(gr, new System.Drawing.RectangleF(0, 0, bmp.Width, bmp.Height), gc); }
                            bmp.Save(Path.Combine(Path.GetDirectoryName(args[2]), Path.GetFileNameWithoutExtension(args[2]) + "_" + ad + ".png"));
                        }
                    CatiRapor.Uret(oneri, mim, args[2]);
                    log.AppendLine("PDF: " + args[2]);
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
            if (args.Length >= 2 && args[0] == "--ekran")
            {
                var f = new AnaForm { _otomatik = true };
                f.Shown += async (s, e) =>
                {
                    await Task.Delay(800);
                    var once = Environment.GetEnvironmentVariable("CATI_EKRAN_ONCE");   // önce başka bir proje (taşınma testi)
                    if (!string.IsNullOrEmpty(once)) { await f.DwgYukle(once); await Task.Delay(1500); Application.DoEvents(); }
                    if (args.Length >= 3) await f.DwgYukle(args[2]);
                    var dtik = Environment.GetEnvironmentVariable("CATI_EKRAN_DILATASYON");   // "x,y" düşey hat tıklaması
                    if (!string.IsNullOrEmpty(dtik)) { var q = dtik.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); await f.TestDilatasyonTikla(q[0], q[1], true); }
                    var isl = Environment.GetEnvironmentVariable("CATI_EKRAN_ISLEM"); if (!string.IsNullOrEmpty(isl)) await f.TestIslem(isl);
                    var tik = Environment.GetEnvironmentVariable("CATI_EKRAN_YUZEY");   // "x,y,eğim|x,y,eğim|…" (son nokta yalnız seçilir: eğim 0)
                    if (!string.IsNullOrEmpty(tik))
                        foreach (var t in tik.Split('|', StringSplitOptions.RemoveEmptyEntries))
                        {
                            var p = t.Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                            await f.TestYuzeyTikla(p[0], p[1], p[2]);
                        }
                    if (int.TryParse(Environment.GetEnvironmentVariable("CATI_EKRAN_BEKLE"), out var bekle)) { await Task.Delay(bekle); Application.DoEvents(); }   // ms: gecikmeli hesap bitsin
                    var gy = Environment.GetEnvironmentVariable("CATI_EKRAN_GIRDI");   // formdaki girdiyi JSON olarak yaz
                    if (!string.IsNullOrEmpty(gy)) { File.WriteAllText(gy, System.Text.Json.JsonSerializer.Serialize(f.TestGirdi(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); var hh = new CatiHesap(f.TestGirdi()); File.WriteAllText(gy + ".txt", string.Join(" | ", hh.Tumu.Select(e => $"{e.Ad} {e.Oran:0.000} {e.Belirleyici?.Ad}")) + $" | mahya {hh.Geo.AsikUstuMahya:0.00} delik {hh.Geo.Delikler.Count} egim {hh.Geo.HAlfa}"); }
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
