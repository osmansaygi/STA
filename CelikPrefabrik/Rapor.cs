using System.Text.RegularExpressions;
using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikPrefabrik
{
    /// <summary>Tek katlı hafif çelik yapı statik hesap raporu (PDF); diğer çelik programlarının raporlarıyla aynı görünüm.</summary>
    public static class PrefabrikRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private const string Yonetmelik = "Hafif Çelik Binaların Tasarım, Hesap ve Yapım Esaslarına Dair Yönetmelik (taslak)";

        private static string ProjeAdi(PrefabrikGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add($"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.YapiAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(PrefabrikHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz kontrol var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Kesitleri değiştirin ya da \"Yeterli Kesitleri Öner\"i kullanın; yetersiz kontrol içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Tek katlı hafif çelik yapı   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = Bos(g.Blok, ""),
            };
            p.Belge.Info.Title = $"Hafif Çelik Yapı Statik Hesap Raporu {g.YapiAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;
            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(560);
            Konu(p, h);
            Sistem(p, h, pafta);
            DuseyYukler(p, h);
            Ruzgar(p, h);
            Deprem(p, h);
            Kesitler(p, h);
            Makaslar(p, h, pafta);
            Duvarlar(p, h);
            Yatay(p, h);
            Ankraj(p, h, pafta);
            Metraj(p, pafta, h);
            Sonuc(p, h);
            p.Kaydet(yol);
        }

        /// <summary>Çizimi 220 dpi görüntü olarak gömer: binlerce vektör çizgi yerine tek görüntü, PDF okuyucuda hızlı açılır.</summary>
        private static void Resim(XGraphics gx, XRect r, Cizim c, double dpi = 220)
        {
            int w = Math.Max(10, (int)(r.Width / 72 * dpi)), hh = Math.Max(10, (int)(r.Height / 72 * dpi));
            using var bmp = new System.Drawing.Bitmap(w, hh);
            bmp.SetResolution((float)dpi, (float)dpi);
            using (var g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.Clear(System.Drawing.Color.White);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                CizimGdi.Ciz(g, new System.Drawing.RectangleF(0, 0, w, hh), c);
            }
            var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); ms.Position = 0;
            gx.DrawImage(XImage.FromStream(ms), r);
        }

        /// <summary>
        /// Hücre içinde satır kaydıran tablo (uzun kontrol metinleri sütun dışına taşmaz). İlk sütun ve metin sütunları sola, sayılar ortaya hizalanır;
        /// satır yüksekliği en uzun hücreye göre. Sayfa sonunda başlık satırı yeni sayfada tekrarlanır.
        /// </summary>
        private static void STablo(PdfYazici p, string[] basliklar, IList<string[]> satirlar, double[] genislikler, Func<int, int, bool> vurgula = null, double boy = 8.5, bool[] sola = null)
        {
            var G0 = p.Gfx; double toplam = genislikler.Sum(), x0 = PdfYazici.Sol + (p.Genislik - toplam) / 2, sh = boy * 1.35, pad = 2.5;
            var fb = PdfYazici.P(boy, true); var fn = PdfYazici.P(boy); var lac = new XPen(Renk.Lacivert, 0.8); var ince = new XPen(Renk.Ince, 0.4);
            bool Sola(int c) => sola != null ? c < sola.Length && sola[c] : c == 0;
            List<string> Sar(string m, XFont f, double w)
            {
                var l = new List<string>(); if (string.IsNullOrEmpty(m)) { l.Add(""); return l; }
                string satir = "";
                foreach (var k in m.Split(' '))
                {
                    string aday = satir.Length == 0 ? k : satir + " " + k;
                    if (p.Gfx.MeasureString(aday, f).Width <= w || satir.Length == 0) satir = aday; else { l.Add(satir); satir = k; }
                }
                l.Add(satir); return l;
            }
            void Baslik()
            {
                double hh = sh + 2 * pad;
                p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
                p.Gfx.DrawRectangle(Renk.F(Renk.BaslikZemin), x0, p.Y, toplam, hh);
                double x = x0;
                for (int c = 0; c < genislikler.Length; c++) { p.Metin(c < basliklar.Length ? basliklar[c] : "", fb, Renk.Koyu, x + 2, p.Y + pad, genislikler[c] - 4, XStringFormats.TopCenter); x += genislikler[c]; }
                p.Y += hh; p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
            }
            p.Yer(3 * (sh + 2 * pad)); Baslik();
            for (int i = 0; i < satirlar.Count; i++)
            {
                var hucre = new List<List<string>>(); int n = 1;
                for (int c = 0; c < genislikler.Length; c++)
                {
                    bool v = vurgula != null && vurgula(i, c);
                    var l = Sar(c < satirlar[i].Length ? satirlar[i][c] : "", v || c == 0 ? fb : fn, genislikler[c] - 6); hucre.Add(l); n = Math.Max(n, l.Count);
                }
                double hh = n * sh + 2 * pad;
                if (p.Y + hh > p.AltSinir) { p.YeniSayfa(); Baslik(); }
                if (i % 2 == 1) p.Gfx.DrawRectangle(Renk.F(Renk.Serit), x0, p.Y, toplam, hh);
                double x = x0;
                for (int c = 0; c < genislikler.Length; c++)
                {
                    bool v = vurgula != null && vurgula(i, c);
                    if (v) p.Gfx.DrawRectangle(Renk.F(Renk.Vurgu), x, p.Y, genislikler[c], hh);
                    var f = v || c == 0 ? fb : fn; var renk = v ? Renk.Turuncu : (c == 0 ? Renk.Lacivert : Renk.Koyu);
                    double yy = p.Y + pad + (n - hucre[c].Count) * sh / 2;
                    foreach (var s in hucre[c]) { p.Metin(s, f, renk, x + 3, yy, genislikler[c] - 6, Sola(c) ? XStringFormats.TopLeft : XStringFormats.TopCenter); yy += sh; }
                    x += genislikler[c];
                }
                p.Y += hh; p.Gfx.DrawLine(ince, x0, p.Y, x0 + toplam, p.Y);
            }
            p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
            p.Y += 6;
        }

        private static double Kart(PdfYazici p, string baslik, double x, double y, double w, (string Etiket, string Deger)[] satirlar)
        {
            var G = p.Gfx; double mm = PdfYazici.Mm, sh = 6.4 * mm, h = 8 * mm + satirlar.Length * sh + 2 * mm;
            G.DrawRectangle(Renk.F(Renk.Serit), x, y, w, h);
            G.DrawRectangle(Renk.F(Renk.Kobalt), x, y, w, 0.8 * mm);
            p.Metin(baslik, PdfYazici.P(8, true), Renk.Kobalt, x + 3 * mm, y + 2.4 * mm);
            double yy = y + 8.5 * mm;
            foreach (var (e, d) in satirlar)
            {
                p.Metin(e, PdfYazici.P(7.4), Renk.Gri, x + 3 * mm, yy + 0.4);
                var f = PdfYazici.P(8.6, true);
                while (f.Size > 6.0 && G.MeasureString(d, f).Width > w * 0.62 - 3 * mm) f = PdfYazici.P(f.Size - 0.3, true);
                p.Metin(d, f, Renk.Koyu, x + w * 0.38, yy, w * 0.62 - 3 * mm);
                yy += sh;
                G.DrawLine(new XPen(Renk.Cizgi, 0.5), x + 3 * mm, yy - 1.4 * mm, x + w - 3 * mm, yy - 1.4 * mm);
            }
            return h;
        }

        private static void Kapak(PdfYazici p, PrefabrikHesap h, PrefabrikPafta pafta)
        {
            var g = h.G; var y0 = h.Y;
            p.YeniSayfa(false);
            var G = p.Gfx; double En = p.Sayfa.Width.Point, K = PdfYazici.Sol, gen = En - 2 * K, mm = PdfYazici.Mm;
            G.DrawRectangle(Renk.F(Renk.Lacivert), 0, 0, En, 6 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoMavi), 0, 6 * mm, En * 0.62, 1.2 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoYesil), En * 0.62, 6 * mm, En * 0.38, 1.2 * mm);
            var logo = Logo.Al();
            if (logo != null) { double lh = 15 * mm, lw = lh * logo.PixelWidth / logo.PixelHeight; G.DrawImage(logo, K, 18 * mm, lw, lh); p.Metin("MÜHENDİSLİK HİZMETLERİ", PdfYazici.P(10), XColor.FromArgb(70, 70, 70), K + 1, 34 * mm); }
            double y = 54 * mm;
            G.DrawRectangle(Renk.F(Renk.Turuncu), K, y + 1.5 * mm, 1.8 * mm, 23 * mm);
            p.Metin("TEK KATLI HAFİF ÇELİK YAPI", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(12, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"AISI S100-16 (YDKT)   ·   TS 498   ·   TS EN 1991-1-4   ·   TBDY 2018   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;
            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "YAPI", K, y, sw, new[]
            {
                ("Çelik dış ölçüsü", $"{N((y0.Cx1 - y0.Cx0) / 1000)} × {N((y0.Cy1 - y0.Cy0) / 1000)} m"),
                ("Duvar yüksekliği", $"{N(y0.H / 1000)} m"),
                ("Duvar panelleri", $"{y0.Paneller.Count} adet ({y0.Duvarlar.Count(d => d.Dis)} dış, {y0.Duvarlar.Count(d => !d.Dis)} iç duvar)"),
                ("Çatı", $"{g.CatiTipi}, %{N(y0.Egim * 100, 0)}, saçak {N(y0.Sacak / 1000)} m"),
                ("Makaslar", $"{y0.Makaslar.Count} adet, açıklık {N(y0.Aciklik / 1000)} m"),
            });
            double h2 = Kart(p, "TAŞIYICI SİSTEM", K + sw + 6 * mm, y, sw, new[]
            {
                ("Dış / iç dikme", $"{y0.DisDikme.Gorunen} / {y0.IcDikme.Gorunen}"),
                ("Makas başlık / örgü", $"{y0.MBaslik.Gorunen} / {y0.MOrgu.Gorunen}"),
                ("Yatay yük sistemi", $"{h.Gozler.Count} {(y0.KafesCapraz ? "kafes çapraz" : "şerit çapraz")} gözü"),
                ("Sac", y0.Sac.Ad),
                ("Çelik ağırlığı", $"{N(pafta.CelikKg, 0)} kg"),
            });
            y += Math.Max(h1, h2) + 6 * mm;
            double h3 = Kart(p, "PROJE VE YÜKLER", K, y, gen, new[]
            {
                ("Yapı sahibi", Bos(Up(g.YapiSahibi))),
                ("Yer", string.IsNullOrWhiteSpace(g.Il) ? "—" : $"{Up(g.Il)} / {Up(g.Ilce)}   {Bos(g.Mahalle, "")}   {(string.IsNullOrWhiteSpace(g.Ada) ? "" : $"{g.Ada} ada {g.Parsel} parsel")}"),
                ("Kar / rüzgâr", $"kar {N(h.Kar)} kN/m² ({g.KarBolgesiNo}. bölge, {g.Rakim:0} m)   ·   qp {N(h.Qp, 3)} kN/m² ({g.RuzgarHizi:0} m/s, arazi {g.Arazi})"),
                ("Deprem", $"SDS {N(h.Sds, 3)}, SD1 {N(h.Sd1, 3)}, R = {N(g.R, 0)}, D = {N(g.D, 0)}; T = 0,2 s (TBDY 10.2.6.1); Vt = {N(h.VtX, 1)} / {N(h.VtY, 1)} kN"),
                ("Hazırlayan", $"{Bos(g.Hazirlayan)}{(string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : "  ·  " + g.HazirlayanMuhendis)}"),
            });
            y += h3 + 8 * mm;
            double kalan = p.Sayfa.Height.Point - y - 22 * mm;
            if (kalan > 60) Resim(G, new XRect(K, y, gen, kalan), pafta.Gorunusler["perspektif"]);
        }

        private static void Konu(PdfYazici p, PrefabrikHesap h)
        {
            var g = h.G; var y = h.Y;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU, KAPSAMI VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu yapı")} için tasarlanan tek katlı hafif çelik (soğuk şekillendirilmiş galvanizli C / U profil) taşıyıcı sistemin hesabını içerir. " +
                       $"Yapı, betonarme temel hatılları üstüne ankrajlanan {y.Paneller.Count} duvar panelinden, bunların üstüne oturan {y.Makaslar.Count} makastan ve makasların üstünden sürekli geçen aşıklardan oluşur. Duvar eksenleri, kapı ve pencere boşlukları mimari projeden; temel hatılları ve deprem parametreleri betonarme temel paftasından okunmuştur.");
            p.Baslik("1.1. Kapsam", 11);
            foreach (var s in new[]
            {
                "Hesaplanan elemanlar: makaslar (başlık, örgü, düğüm vidaları, sehim), aşıklar, duvar dikmeleri, boşluk kenar dikmeleri ve lentolar, çaprazlar, çapraz gözü uç dikmeleri, çekme ve kayma ankrajları, yatay öteleme.",
                "Dikme gövdesi mimari duvar kalınlığına eşittir (100 mm duvarda C100, 140 mm duvarda C140, 80 mm duvarda C80); çelik dış yüzü mimari duvar yüzündedir, kaplamalar duvar kalınlığının dışındadır. Katalogda o gövde yoksa aynı ölçüde rulo şekillendirme profili kullanılır.",
                "Kaplamaların (OSB, betopan, alçı levha vb.) taşıyıcı katkısı hesaba katılmamıştır; yatay yükler yalnız çaprazlı gözlerle taşınır.",
                "Betonarme temel ve hatıllar bu raporun kapsamı dışındadır; temele aktarılan yükler ankraj bölümünde verilmiştir.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Baslik("1.2. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                Yonetmelik + " — malzeme, kesit koşulları, taşıyıcı sistem (R, D), sehim sınırları",
                "AISI S100-16 — Soğuk şekillendirilmiş çelik yapı elemanları (YDKT / LRFD; etkin genişlik yöntemi, çarpılma burkulması Ek 2)",
                "TS 498 — Yapı elemanlarının boyutlandırılmasında alınacak yüklerin hesap değerleri (kar)",
                "TS EN 1991-1-4 — Rüzgâr etkileri (tepe hız basıncı, çatı ve duvar basınç katsayıları)",
                "TBDY 2018 — Türkiye Bina Deprem Yönetmeliği (tasarım spektrumu Bölüm 2, eşdeğer deprem yükü Bölüm 4)",
                "ACI 318-19 Bölüm 17 — Betona ankraj",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.3. Malzeme", 11);
            p.Deger("Galvanizli yapısal sac (TS EN 10346)", y.Sac.Ad, N(y.Sac.Fy, 0), "MPa", $"Fu = {N(y.Sac.Fu, 0)} MPa, E = 200 000 MPa, kaplama en az Z275");
            p.Deger("Temel betonu", $"C{y.Fck:0}", N(y.Fck, 0), "MPa", "ankrajda çatlamış beton kabulü");
            p.Deger("Ankraj saplaması", g.AnkrajSinifi, g.AnkrajSinifi == "5.8" ? "500" : "800", "MPa", g.Kimyasal ? KimyasalHarclar.Bul(g.KimyasalHarc).Ad : "mekanik dübel");
            p.Deger("Vida", g.Vida, N(Dayanim.VidaBul(g.Vida).D, 1), "mm", "matkap uçlu; kesme / çekme AISI S100 J4, φ = 0,50");
            p.Baslik("1.4. Mimari ve temel projesinden alınan veriler", 11);
            // raporda yalnız proje verisi: okuma süreci notları ve uyarılar (eksik yazı, varsayılan değer vb.) programda / kayıt dosyasında kalır
            foreach (var u in h.Mim.Okunanlar.Concat(h.Tem?.Okunanlar ?? new()).Concat(y.Notlar).Select(RaporMetni).Where(u => u != null)) p.Paragraf("•  " + u, 9.5, girinti: 6, yasla: false);
        }

        private static readonly Regex[] RaporDisi =
        {
            new(@"plan kümesi|İşaretli plan|etiketli saçak kotu yok|hatıl çizimi .*bulundu|^Formdaki|varsay|bulunamad|yazısı yok|kontrol edin|eşleş|aşıyordu", RegexOptions.IgnoreCase),
        };
        /// <summary>Rapora girecek veri satırı (okuma süreci notları çıkarılır, süreç ifadeleri silinir); rapora girmeyecekse null.</summary>
        private static string RaporMetni(string u)
        {
            if (string.IsNullOrWhiteSpace(u) || RaporDisi.Any(r => r.IsMatch(u))) return null;
            u = Regex.Replace(u, @"\s*\(formdaki [^)]*yerine\)", "");
            u = Regex.Replace(u, @"\s*\(mimari kenar kotları esas alınmadı\)", "");
            u = Regex.Replace(u, @"\s*\(plana göre[^)]*\)", "");
            u = Regex.Replace(u, @",\s*saçak etiketi yok", "");
            u = Regex.Replace(u, @",\s*saçak ucu [+−-]?\d+[.,]\d+\)", ")");   // çatı planı kenar kotu esas alınmadı (saçak ucu hesaptan)
            u = Regex.Replace(u, @",\s*çizim birimi \w+", "");
            u = Regex.Replace(u, @"\b([A-Za-zÇĞİÖŞÜçğıöşü]+) = \1 = ", "$1 = ");   // antetteki "DTS = DTS = 3" gibi tekrarlar
            u = u.Replace("Duvar yüksekliği mimari kotlardan alındı: ", "Duvar yüksekliği: ").Replace(" m m.", " m.");
            return u.Trim();
        }

        private static void Sistem(PdfYazici p, PrefabrikHesap h, PrefabrikPafta pafta)
        {
            var g = h.G; var y = h.Y;
            p.YeniSayfa();
            p.Baslik("2. TAŞIYICI SİSTEM", 12);
            p.Cizim(330, (gx, r) => Resim(gx, r, pafta.Gorunusler["montaj"]));
            foreach (var s in new[]
            {
                $"Duvarlar: {y.Mod:0} mm aralıklı C dikmeler, alt ve üst U ray, {h.KusakSira} sıra yatay kuşak. Dış duvar dikmesi {y.DisDikme.Gorunen}, iç duvar dikmesi {y.IcDikme.Gorunen}. Duvarlar taşıma için en çok {N(g.PanelBoy)} m boyunda panellere bölünmüştür.",
                "Boşluklar: her boşluğun iki yanında kenar dikmesi + lento altı (yastık) dikmesi, üstünde kutu lento (2C); kutu lentonun yetmediği geniş boşluklarda lento üstündeki duvar bölümü kafes lento olarak düzenlenir.",
                $"Çatı: {g.CatiTipi.ToLower(Tr)}, eğim %{N(y.Egim * 100, 0)}. Tam makaslar {N(y.Aciklik / 1000)} m açıklıkla {(y.AciklikX ? "x" : "y")} doğrultusunda, en çok {N(g.MakasAralik)} m arayla yerleştirilmiştir; mesnetler dış duvarlardır, iç duvarlar çatı yükü taşımaz." +
                (g.Kirma ? $" Kırma uçlarında mahya uçlarına çift makas (MÇ) konmuş, köşelerden çift makasın tepesine kırım makasları (KM), uç ve yan duvarlardan kırıma {N(y.YarimAralik, 0)} mm arayla yarım makaslar (YM) yerleştirilmiştir." : ""),
                $"Makaslar iç içe (inline) düzendedir: başlık C'lerin gövdesi yatay (üst başlık ağzı aşağı, alt başlık ağzı yukarı), dikme ve çaprazlar başlık kanatlarının arasına girer (düğümde başlık dudakları kesilir — dudak çentiği; örgü ucunda swage) ve iki yüzden vidalanır; tüm eksenler makas düzlemindedir, yanal dışmerkezlik yoktur. Başlık düzlem içinde zayıf ekseninde, düzlem dışında güçlü ekseninde hesaplanmıştır.",
                $"Aşıklar ({y.AsikK.Gorunen}) makasların arasına, üst başlık hizasında, en çok {N(g.AsikAralik * 1000, 0)} mm (eğik) arayla yerleştirilir ve uçlarından iki yanda köşebentle bağlanır.",
                y.KafesCapraz ? $"Yatay yükler: kafes çaprazlı duvar gözleri (iki çift uç dikmesi arasında, arada dikme olmadan zigzag C örgü ve düğüm hizalarında yatay elemanlar; göz genişliği makas oturma noktalarına göre {string.Join(" / ", h.Gozler.Select(q => q.B.ToString("0")).Distinct())} mm). Hesabın gerektirdiği kadar göz kullanılmıştır ({h.Gozler.Count} göz: x {h.Gozler.Count(q => q.Yatay)}, y {h.Gozler.Count(q => !q.Yatay)}). Göz uçlarında temel hatılına çekme ankrajı vardır; çaprazlar yalnız temel hatılı üstündeki duvarlara konmuştur."
                              : $"Yatay yükler: X şerit çaprazlı duvar gözleri ({h.Gozler.Count} göz). Göz uçlarında çift dikme ve temel hatılına çekme ankrajı vardır.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.YeniSayfa();
            p.Cizim(640, (gx, r) => Resim(gx, r, pafta.Gorunusler["cati"]));
            p.YeniSayfa();
            p.Cizim(640, (gx, r) => Resim(gx, r, pafta.Gorunusler["perspektif"]));
        }

        private static void KatmanTablosu(PdfYazici p, string baslik, Kaplamalar.Secenek s, IEnumerable<(string, double)> ek = null, string toplamAd = "Toplam")
        {
            p.Baslik(baslik, 11);
            var satir = s.Katmanlar.Select(k => new[] { k.Katman, N(k.Yuk, 3) }).ToList();
            double top = s.Yuk;
            if (ek != null) foreach (var (ad, yuk) in ek) { satir.Add(new[] { ad, N(yuk, 3) }); top += yuk; }
            satir.Add(new[] { toplamAd, N(top, 3) });
            STablo(p, new[] { "Katman", "kN/m²" }, satir, new[] { 420.0, 90 }, (i, c) => i == satir.Count - 1, 9);
        }

        private static void DuseyYukler(PdfYazici p, PrefabrikHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("3. DÜŞEY YÜKLER", 12);
            p.Paragraf("Kaplama yükleri seçilen kaplama türünün katmanlarından hesaplanmıştır; birim ağırlıklar TS ISO 9194 / TS EN 1991-1-1 yoğunlukları ve tipik ürün ağırlıklarıdır.", 10);
            KatmanTablosu(p, "3.1. Çatı kaplaması — " + g.CatiKaplama, Kaplamalar.Ayrinti(Kaplamalar.CatiListe, g.CatiKaplama),
                new[] { ($"Aşıklar {h.Y.AsikK.Gorunen} ({N(h.Y.AsikK.G)} kg/m, {N(g.AsikAralik * 1000, 0)} mm arayla)", h.GAsik), ("İlave sabit yük (tesisat, GES vb.)", g.IlaveSabit) }, "Çatı sabit yükü gç (eğik alan)");
            p.Deger("Çatı sabit yükü (plan izdüşümü)", "gç,p", N(h.GCatiPlan, 3), "kN/m²", $"gç / cos α; α = {N(h.AlfaDerece, 1)}°");
            KatmanTablosu(p, "3.2. Çatı altı (tavan) kaplaması — " + g.Tavan, Kaplamalar.Ayrinti(Kaplamalar.TavanListe, g.Tavan), h.GTavanAsik > 0 ? new[] { ($"Tavan aşıkları {h.Y.TavanK.Gorunen} ({N(g.TavanAsikAralik * 1000, 0)} mm arayla, alt başlıklar arasında)", h.GTavanAsik) } : null, "Tavan sabit yükü gt (makas alt başlığına)");
            KatmanTablosu(p, "3.3. Dış duvar — " + g.DisKaplama, Kaplamalar.Ayrinti(Kaplamalar.DisDuvarListe, g.DisKaplama), null, "Dış duvar gd (çelik hariç)");
            KatmanTablosu(p, "3.4. İç duvar — " + g.IcKaplama, Kaplamalar.Ayrinti(Kaplamalar.IcDuvarListe, g.IcKaplama), null, "İç duvar gi (çelik hariç)");
            p.Paragraf("Makas öz ağırlıkları eleman boylarından hesaplanmış, %5 bağlantı payıyla üst başlığa yayılmıştır. Duvar çeliği ağırlığı duvar kaplama yüklerine göre küçüktür ve metrajdan alınarak deprem ağırlığına katılmıştır.", 10);
            p.Baslik("3.5. Kar (S) ve çatı bakım yükü (Qr)", 11);
            p.Deger("Kar bölgesi / rakım", "", $"{g.KarBolgesiNo}. bölge / {g.Rakim:0} m", "", "TS 498 Çizelge 3");
            p.Deger("Kar yükü", "Pk", N(h.Sk), "kN/m²", $"{N(h.Sk0)} × {N(h.KarArtis)} = {N(h.Sk)} (çizelge değeri × rakım katsayısı)");
            p.Deger("Çatı kar yükü (plan izdüşümü)", "s", N(h.Kar), "kN/m²", g.BuzYuku > 0 ? $"Pk + buz {N(g.BuzYuku)}" : "s = Pk (azaltma yapılmamıştır)");
            p.Deger("Çatı bakım (hareketli) yükü", "Qr", N(h.Qcati), "kN/m²", "kar ile birlikte alınmaz");
        }

        private static void Ruzgar(PdfYazici p, PrefabrikHesap h)
        {
            var g = h.G; var r = h.Ruz; var y = h.Y;
            p.YeniSayfa();
            p.Baslik("4. RÜZGÂR YÜKLERİ (TS EN 1991-1-4)", 12);
            p.Baslik("4.1. Tepe hız basıncı", 11);
            p.Deger("Temel rüzgâr hızı", "vb", N(r.Vb, 1), "m/s", "vb = cdir·cseason·vb,0; cdir = cseason = 1");
            p.Deger("Arazi kategorisi", "", g.Arazi, "", $"z0 = {N(r.Z0, 3)} m (Tablo 4.1)");
            p.Deger("Referans yüksekliği", "ze", N(h.Ze), "m", $"mahya kotu (zeminden); hesapta z = {N(r.Ze)} m ≥ zmin");
            p.Deger("Arazi katsayısı", "kr", N(r.Kr, 3), "", "0,19·(z0 / 0,05)^0,07");
            p.Deger("Pürüzlülük katsayısı", "cr(z)", N(r.Cr, 3), "", "kr·ln(z / z0)");
            p.Deger("Ortalama rüzgâr hızı", "vm(z)", N(r.Vm, 2), "m/s", "cr·co·vb; co = 1");
            p.Deger("Türbülans şiddeti", "Iv(z)", N(r.Iv, 3), "", "1 / ln(z / z0)");
            p.Deger("Temel hız basıncı", "qb", N(r.Qb, 3), "kN/m²", "½·ρ·vb²; ρ = 1,25 kg/m³");
            p.Deger("Tepe hız basıncı", "qp(ze)", N(h.Qp, 3), "kN/m²", $"[1 + 7·Iv]·½·ρ·vm²; ce = qp / qb = {N(r.Ce)}", true);
            p.Baslik("4.2. Çatı basınç katsayıları", 11);
            p.Paragraf($"{h.CpTablo}, çatı eğimi {N(h.AlfaDerece, 1)}°. Dış basınç katsayıları cpe,10 bölge zarfı olarak; iç basınç cpi = +0,2 / −0,3 (açıklık oranı bilinmiyor). Net katsayı: basınçta cpe,max − (−0,3), emmede cpe,min − (+0,2).", 10);
            STablo(p, new[] { "Bölge", "cpe,10 en küçük", "cpe,10 en büyük", "Net emme", "Net basınç", "Kullanım" }, new List<string[]>
            {
                new[] { "A — iç alan (H, I / M, N)", N(h.Cpe.A.Min), N(h.Cpe.A.Max), N(h.Cpe.A.Min - 0.2), N(h.Cpe.A.Max + 0.3), "makaslar" },
                new[] { "B — saçak / mahya şeritleri (F, G, J)", N(h.Cpe.B.Min), N(h.Cpe.B.Max), N(h.Cpe.B.Min - 0.2), N(h.Cpe.B.Max + 0.3), "aşık, bağlantı" },
                new[] { "C — yan kenar / kırım şeritleri", N(h.Cpe.C.Min), N(h.Cpe.C.Max), N(h.Cpe.C.Min - 0.2), N(h.Cpe.C.Max + 0.3), "aşık, bağlantı" },
            }, new[] { 170.0, 70, 70, 60, 60, 80 }, null, 8.5);
            p.Deger("Makas hesabında net katsayı (basınç / emme)", "cp,net", $"{N(h.CpBasinc)} / {N(h.CpEmme)}", "", $"çatı yükü {N(h.CpBasinc * h.Qp)} / {N(h.CpEmme * h.Qp)} kN/m²");
            p.Deger("Aşık ve bağlantılarda yerel emme", "cp,net", N(h.CpEmmeYerel), "", $"{N(h.CpEmmeYerel * h.Qp)} kN/m²");
            p.Baslik("4.3. Duvar basınç katsayıları", 11);
            p.Deger("Rüzgâr alan yüz + iç emme", "cp,net", N(h.CpDuvar, 1), "", "cpe,D = +0,8; cpi = −0,3");
            p.Deger("Köşe bölgesi A + iç basınç", "cp,net", N(h.CpDuvarKenar, 1), "", "cpe,A = −1,2; cpi = +0,2 — dikme ve kenar dikmesi hesabında kullanılan");
            p.Deger("Dikmeye gelen rüzgâr yükü", "w", N(h.CpDuvarKenar * h.Qp * y.Mod / 1000), "kN/m", $"{N(h.CpDuvarKenar, 1)} × {N(h.Qp, 3)} × {N(y.Mod / 1000)} m");
            p.Baslik("4.4. Yapıya gelen toplam yatay rüzgâr kuvveti", 11);
            double hr = (1.3 * (y.H / 2 + y.Topuk) + 0.8 * (y.MahyaZ - y.Topuk)) / 1000;
            p.Paragraf($"Duvarın üst yarısına ve topuk yüksekliğine gelen rüzgâr (rüzgâr alan + rüzgâr altı yüz: cpe,D − cpe,E = 0,8 + 0,5 = 1,3) ile çatının düşey izdüşümüne gelen rüzgâr (katsayı 0,8) çatı düzlemi üzerinden çapraz gözlerine aktarılır; duvarın alt yarısı doğrudan temele gider. " +
                       $"Eşdeğer yükseklik: 1,3 × ({N(y.H / 2000)} + {N(y.Topuk / 1000)}) + 0,8 × {N((y.MahyaZ - y.Topuk) / 1000)} = {N(hr)} m.", 10);
            p.Deger("x doğrultusunda rüzgâr (karakteristik)", "Fw,x", N(h.FwX, 1), "kN", $"qp × {N((y.Cy1 - y.Cy0 + 2 * y.Sacak) / 1000)} m × {N(hr)} m; tasarım 1,6·Fw = {N(1.6 * h.FwX, 1)} kN");
            p.Deger("y doğrultusunda rüzgâr (karakteristik)", "Fw,y", N(h.FwY, 1), "kN", $"qp × {N((y.Cx1 - y.Cx0 + 2 * y.Sacak) / 1000)} m × {N(hr)} m; tasarım 1,6·Fw = {N(1.6 * h.FwY, 1)} kN");
            p.Paragraf("Rüzgâr dört doğrultudan (+x, −x, +y, −y) esilmiştir. Plan ve çatı iki eksene göre simetrik yüklendiğinden +x ile −x (ve +y ile −y) aynı büyüklükte, ters yönlü kuvvet verir; çapraz gözleri, ankrajlar ve " +
                       "dikmeler her iki işaret için (çekme ve basınç) ayrı ayrı kontrol edilmiştir. Çatı için rüzgârın mahyaya dik (θ = 0°) ve mahyaya paralel (θ = 90°) esmesindeki katsayıların zarfı, duvarlar için her duvarın rüzgâr alan yüz (D), rüzgâr altı yüz (E) ve yan duvar (A, B, C) olduğu durumların en elverişsizi alınmıştır.", 10);
            p.Baslik("4.5. Rüzgâr yük şemaları", 11);
            p.Paragraf($"Aşağıdaki şekillerde rüzgârın mahyaya dik estiği durum gösterilmiştir (qp = {N(h.Qp, 3)} kN/m²; değerler karakteristik, cpe·qp). Mavi oklar yüzeye bastıran basıncı, turuncu oklar yüzeyi çeken emmeyi; kesikli oklar iç basıncı gösterir. Ok boyu katsayıyla orantılıdır.", 10);
            p.Cizim(170, (gx, r) =>
            {
                double ara = 12, w = (r.Width - ara) / 2;
                RuzgarKesitCiz(gx, new XRect(r.Left, r.Top, w, r.Height), h, true);
                RuzgarKesitCiz(gx, new XRect(r.Left + w + ara, r.Top, w, r.Height), h, false);
            });
            p.Cizim(285, (gx, r) => RuzgarPlanCiz(gx, r, h));
            double hTepe = (y.H + y.MahyaZ) / 1000, bx = (y.AciklikX ? y.Cy1 - y.Cy0 : y.Cx1 - y.Cx0) / 1000;
            STablo(p, new[] { "Yüzey", "cpe", "cpe·qp (kN/m²)", "Net (cpi ile) (kN/m²)", "Hesapta kullanıldığı yer" }, new List<string[]>
            {
                new[] { "D — rüzgâr alan duvar", "+0,80", N(0.8 * h.Qp), N(1.1 * h.Qp), "toplam yatay kuvvet (D − E), duvar dikmesi" },
                new[] { "E — rüzgâr altı duvar", "−0,50", N(-0.5 * h.Qp), N(-0.7 * h.Qp), "toplam yatay kuvvet (D − E)" },
                new[] { "A — yan duvar, köşe şeridi (e/5)", "−1,20", N(-1.2 * h.Qp), N(-1.4 * h.Qp), "bütün dikmeler, kenar dikmeleri, duvara dik ankraj (güvenli yanda her yerde)" },
                new[] { "B — yan duvar (e/5 … e)", "−0,80", N(-0.8 * h.Qp), N(-1.0 * h.Qp), "A ile kapsanır" },
                new[] { "C — yan duvar (e'den sonra)", "−0,50", N(-0.5 * h.Qp), N(-0.7 * h.Qp), "A ile kapsanır" },
                new[] { "Çatı iç bölge (H, I …)", $"{N(h.Cpe.A.Min)} / {N(h.Cpe.A.Max)}", $"{N(h.Cpe.A.Min * h.Qp)} / {N(h.Cpe.A.Max * h.Qp)}", $"{N(h.CpEmme * h.Qp)} / {N(h.CpBasinc * h.Qp)}", "makaslar (Y3, Y5, Y6)" },
                new[] { "Çatı kenar şeritleri (F, G, J …)", $"{N(Math.Min(h.Cpe.B.Min, h.Cpe.C.Min))} / {N(Math.Max(h.Cpe.B.Max, h.Cpe.C.Max))}", N(Math.Min(h.Cpe.B.Min, h.Cpe.C.Min) * h.Qp), N(h.CpEmmeYerel * h.Qp), "aşıklar, aşık–makas vidaları, makas–ray bağlantısı" },
            }, new[] { 135.0, 60, 70, 75, 170 }, null, 8);
            p.Paragraf($"Duvar katsayıları TS EN 1991-1-4 Tablo 7.1'den h/d ≥ 1 için (güvenli yanda) alınmıştır; e = min(b; 2h), h = {N(hTepe)} m (mahya), rüzgâra dik genişlik b = {N(bx)} m için e = {N(Math.Min(bx, 2 * hTepe))} m. İç basınç cpi = +0,2 / −0,3 (açıklık oranı bilinmiyor) her yüzeyde elverişsiz işaretle eklenmiştir.", 9.5);
        }

        private static string Isaret(double v) => (v > 0.0049 ? "+" : v < -0.0049 ? "−" : "") + Math.Abs(v).ToString("0.00", Tr);

        private static void OkCiz(XGraphics gx, XColor c, double w, double x1, double y1, double x2, double y2, bool kesik = false)
        {
            var pen = new XPen(c, w); if (kesik) pen.DashStyle = XDashStyle.Dash;
            double a = Math.Atan2(y2 - y1, x2 - x1), s = 3.4 + w;
            gx.DrawLine(pen, x1, y1, x2 - 0.7 * s * Math.Cos(a), y2 - 0.7 * s * Math.Sin(a));
            gx.DrawPolygon(new XSolidBrush(c), new[] { new XPoint(x2, y2), new XPoint(x2 - s * Math.Cos(a - 0.42), y2 - s * Math.Sin(a - 0.42)), new XPoint(x2 - s * Math.Cos(a + 0.42), y2 - s * Math.Sin(a + 0.42)) }, XFillMode.Winding);
        }

        /// <summary>Rüzgâr mahyaya dik: kesitte duvar (D, E) ve çatı (H rüzgâr yüzü, I rüzgâr altı) dış basınçları ile iç basınç. basinc: çatıda en büyük basınç durumu, değilse en büyük emme.</summary>
        private static void RuzgarKesitCiz(XGraphics gx, XRect r, PrefabrikHesap h, bool basinc)
        {
            var y = h.Y; var tab = h.G.Kirma ? EnRuzgar.Kirma : EnRuzgar.Besik0;
            var zH = EnRuzgar.Ara(tab["H"], h.AlfaDerece); var zI = EnRuzgar.Ara(tab["I"], h.AlfaDerece);
            double cH = basinc ? zH.Max : zH.Min, cI = basinc ? zI.Max : zI.Min, cpi = basinc ? -0.3 : 0.2, qp = h.Qp;
            double W = y.AciklikX ? y.Cx1 - y.Cx0 : y.Cy1 - y.Cy0, S = y.Sacak, Hw = y.H, tp = y.Topuk, k = y.Egim;
            double zMah = Hw + tp + k * W / 2, zUc = Hw + tp - k * S, Wt = W + 2 * S;
            var f = PdfYazici.P(6.6); var fk = PdfYazici.P(7.4, true);
            var mavi = Renk.Kobalt; var tur = Renk.Turuncu;
            gx.DrawRectangle(new XPen(XColor.FromArgb(215, 220, 228), 0.6), new XSolidBrush(XColor.FromArgb(251, 252, 254)), r);
            gx.DrawString(basinc ? "Durum 1 — çatıda en büyük basınç (cpi = −0,3)" : "Durum 2 — çatıda en büyük emme (cpi = +0,2)", fk, XBrushes.Black, new XRect(r.Left + 6, r.Top + 4, r.Width - 12, 10), XStringFormats.TopLeft);
            double sol = 40, sag = 38, ust = 34, alt = 36;
            double sc = Math.Min((r.Width - sol - sag) / Wt, (r.Height - ust - alt) / zMah);
            double ox = r.Left + sol + ((r.Width - sol - sag) - Wt * sc) / 2 + S * sc, gz = r.Top + ust + ((r.Height - ust - alt) + zMah * sc) / 2;
            double X(double x) => ox + x * sc; double Z(double z) => gz - z * sc;
            // zemin, bina
            gx.DrawLine(new XPen(XColor.FromArgb(120, 120, 120), 0.9), X(-S) - 30, gz, X(W + S) + 30, gz);
            var gov = new[] { new XPoint(X(0), Z(0)), new XPoint(X(0), Z(Hw + tp)), new XPoint(X(W / 2), Z(zMah)), new XPoint(X(W), Z(Hw + tp)), new XPoint(X(W), Z(0)) };
            gx.DrawPolygon(new XPen(XColor.FromArgb(90, 90, 90), 0.9), new XSolidBrush(XColor.FromArgb(246, 240, 228)), gov, XFillMode.Winding);
            gx.DrawLine(new XPen(XColor.FromArgb(150, 150, 150), 0.5) { DashStyle = XDashStyle.Dash }, X(0), Z(Hw), X(W), Z(Hw));
            var cati = new XPen(XColor.FromArgb(50, 50, 50), 1.6);
            gx.DrawLine(cati, X(-S), Z(zUc), X(W / 2), Z(zMah)); gx.DrawLine(cati, X(W / 2), Z(zMah), X(W + S), Z(zUc));
            // rüzgâr oku
            double ym = r.Top + 24;
            OkCiz(gx, XColor.FromArgb(70, 70, 70), 1.6, r.Left + 8, ym, r.Left + 40, ym);
            gx.DrawString($"Rüzgâr (qp = {N(qp, 3)} kN/m²)", f, XBrushes.DimGray, new XRect(r.Left + 46, ym - 4.5, 140, 9), XStringFormats.TopLeft);
            double L(double c) => 6 + 20 * Math.Abs(c);
            void Yuzey(XPoint a, XPoint b, double c, int adet, string ad, double etiketKay, bool altta = false)
            {
                double dx = b.X - a.X, dy = b.Y - a.Y, l = Math.Sqrt(dx * dx + dy * dy); double tx = dx / l, ty = dy / l, nx = ty, ny = -tx;   // n: dış normal
                var renk = c >= 0 ? mavi : tur; double ll = L(c);
                if (Math.Abs(c) > 0.004)
                    for (int i = 0; i < adet; i++)
                    {
                        double t = (i + 0.5) / adet, px = a.X + dx * t, py = a.Y + dy * t;
                        if (c > 0) OkCiz(gx, renk, 0.9, px + nx * (ll + 2), py + ny * (ll + 2), px + nx * 1.5, py + ny * 1.5);
                        else OkCiz(gx, renk, 0.9, px + nx * 1.5, py + ny * 1.5, px + nx * (ll + 2), py + ny * (ll + 2));
                    }
                double mx = (a.X + b.X) / 2 + nx * (ll + etiketKay), my = (a.Y + b.Y) / 2 + ny * (ll + etiketKay);
                if (altta) { mx = a.X + nx * (ll / 2 + 2); my = gz + 12; }
                var br = new XSolidBrush(Math.Abs(c) > 0.004 ? renk : XColor.FromArgb(110, 110, 110));
                gx.DrawString($"{ad}: cpe {Isaret(c)}", PdfYazici.P(6.8, true), br, new XRect(mx - 45, my - 9, 90, 9), XStringFormats.TopCenter);
                gx.DrawString($"{Isaret(c * qp)} kN/m²", f, br, new XRect(mx - 45, my, 90, 9), XStringFormats.TopCenter);
            }
            Yuzey(new XPoint(X(0), Z(0.05 * Hw)), new XPoint(X(0), Z(0.95 * Hw)), 0.8, 5, "D", 14, true);
            Yuzey(new XPoint(X(W), Z(0.95 * Hw)), new XPoint(X(W), Z(0.05 * Hw)), -0.5, 5, "E", 18, true);
            Yuzey(new XPoint(X(-S), Z(zUc)), new XPoint(X(W / 2), Z(zMah)), cH, 5, "H", 8);
            Yuzey(new XPoint(X(W / 2), Z(zMah)), new XPoint(X(W + S), Z(zUc)), cI, 5, "I", 8);
            // iç basınç: kesikli oklar (iç basınçta dışa, iç emmede içe)
            var ic = XColor.FromArgb(120, 120, 120); double cx = X(W / 2), cz = Z(Hw * 0.45), dl = 14;
            foreach (var (ux, uy, ex, ey) in new[] { (X(0) + 4, cz, X(0) + 4 + dl, cz), (X(W) - 4, cz, X(W) - 4 - dl, cz), (cx, Z(Hw) + 3, cx, Z(Hw) + 3 + dl) })
                if (cpi > 0) OkCiz(gx, ic, 0.7, ex, ey, ux, uy, true); else OkCiz(gx, ic, 0.7, ux, uy, ex, ey, true);
            gx.DrawString($"cpi = {Isaret(cpi)}", f, XBrushes.DimGray, new XRect(cx - 40, cz + 4, 80, 9), XStringFormats.TopCenter);
            gx.DrawString($"{(cpi > 0 ? "iç basınç" : "iç emme")} {Isaret(cpi * qp)} kN/m²", f, XBrushes.DimGray, new XRect(cx - 50, cz + 12, 100, 9), XStringFormats.TopCenter);
            double netH = (cH - cpi) * qp, netI = (cI - cpi) * qp;
            gx.DrawString($"Çatıya net (cpe − cpi)·qp: rüzgâr yüzü {Isaret(netH)}, rüzgâr altı {Isaret(netI)} kN/m² (+ aşağı)", f, XBrushes.Black, new XRect(r.Left + 6, r.Bottom - 14, r.Width - 12, 9), XStringFormats.TopLeft);
        }

        /// <summary>Planda rüzgâr bölgeleri: çatı F, G, H, I, J (θ = 0°) ve duvar A, B, C, D, E; dört rüzgâr doğrultusu.</summary>
        private static void RuzgarPlanCiz(XGraphics gx, XRect r, PrefabrikHesap h)
        {
            var y = h.Y; bool ax = y.AciklikX; double S = y.Sacak, qp = h.Qp;
            double dW = ax ? y.Cx1 - y.Cx0 : y.Cy1 - y.Cy0, bW = ax ? y.Cy1 - y.Cy0 : y.Cx1 - y.Cx0;   // rüzgâr doğrultusunda d, dik b
            double hT = y.H + y.MahyaZ, dR = dW + 2 * S, bR = bW + 2 * S, eR = Math.Min(bR, 2 * hT), eW = Math.Min(bW, 2 * hT);
            var tab = h.G.Kirma ? EnRuzgar.Kirma : EnRuzgar.Besik0;
            (double Min, double Max) Z(string a) => EnRuzgar.Ara(tab[a], h.AlfaDerece);
            var f = PdfYazici.P(6.6); var fk = PdfYazici.P(7.4, true);
            gx.DrawRectangle(new XPen(XColor.FromArgb(215, 220, 228), 0.6), new XSolidBrush(XColor.FromArgb(251, 252, 254)), r);
            string yon = ax ? "+x" : "+y";
            gx.DrawString($"Plan — rüzgâr mahyaya dik ({yon} yönünden; −{yon.Substring(1)} ve diğer eksen aynı şekilde)", fk, XBrushes.Black, new XRect(r.Left + 6, r.Top + 4, r.Width - 12, 10), XStringFormats.TopLeft);
            double sol = 70, sag = 170, ust = 40, alt = 40;
            double sc = Math.Min((r.Width - sol - sag) / dR, (r.Height - ust - alt) / bR);
            double ox = r.Left + sol + ((r.Width - sol - sag) - dR * sc) / 2, oy = r.Top + ust + ((r.Height - ust - alt) - bR * sc) / 2;
            double X(double u) => ox + u * sc; double Yp(double v) => oy + v * sc;
            XColor Emme(double c) => XColor.FromArgb((int)Math.Clamp(40 + 120 * Math.Abs(c) / 1.7, 30, 170), Renk.Turuncu.R, Renk.Turuncu.G, Renk.Turuncu.B);
            XColor Bas(double c) => XColor.FromArgb((int)Math.Clamp(40 + 120 * Math.Abs(c) / 1.0, 30, 170), Renk.Kobalt.R, Renk.Kobalt.G, Renk.Kobalt.B);
            var ince = new XPen(XColor.FromArgb(90, 90, 90), 0.5);
            void Bolge(double u0, double v0, double u1, double v1, string ad)
            {
                if (u1 - u0 < 1 || v1 - v0 < 1) return;
                var c = Z(ad); var rr = new XRect(X(u0), Yp(v0), (u1 - u0) * sc, (v1 - v0) * sc);
                gx.DrawRectangle(ince, new XSolidBrush(Emme(c.Min)), rr);
                if (rr.Width < 16 || rr.Height < 14) { gx.DrawString(ad, PdfYazici.P(6.4, true), XBrushes.Black, rr, XStringFormats.Center); return; }
                gx.DrawString(ad, PdfYazici.P(8, true), XBrushes.Black, new XRect(rr.X, rr.Y + rr.Height / 2 - 12, rr.Width, 10), XStringFormats.TopCenter);
                string v = Math.Abs(c.Max - c.Min) < 0.005 ? Isaret(c.Min) : $"{Isaret(c.Min)} / {Isaret(c.Max)}";
                if (rr.Width >= 44) gx.DrawString(v, f, XBrushes.Black, new XRect(rr.X, rr.Y + rr.Height / 2 - 1, rr.Width, 9), XStringFormats.TopCenter);
            }
            double e10 = Math.Min(eR / 10, dR / 2), e4 = Math.Min(eR / 4, bR / 2), m = dR / 2;
            Bolge(0, 0, e10, e4, "F"); Bolge(0, bR - e4, e10, bR, "F"); Bolge(0, e4, e10, bR - e4, "G");
            Bolge(e10, 0, m, bR, "H"); Bolge(m, 0, Math.Min(m + e10, dR), bR, "J"); Bolge(Math.Min(m + e10, dR), 0, dR, bR, "I");
            var cizgi = new XPen(XColor.FromArgb(40, 40, 40), 1.2);
            gx.DrawRectangle(cizgi, new XRect(X(0), Yp(0), dR * sc, bR * sc));
            if (h.G.Kirma) { double kb = Math.Min(m, bR / 2); gx.DrawLine(cizgi, X(0), Yp(0), X(kb), Yp(kb)); gx.DrawLine(cizgi, X(0), Yp(bR), X(kb), Yp(bR - kb)); gx.DrawLine(cizgi, X(dR), Yp(0), X(dR - kb), Yp(kb)); gx.DrawLine(cizgi, X(dR), Yp(bR), X(dR - kb), Yp(bR - kb)); gx.DrawLine(cizgi, X(kb), Yp(kb), X(dR - kb), Yp(kb)); }
            else gx.DrawLine(new XPen(XColor.FromArgb(40, 40, 40), 1.0) { DashStyle = XDashStyle.DashDot }, X(m), Yp(0), X(m), Yp(bR));
            gx.DrawRectangle(new XPen(XColor.FromArgb(60, 60, 60), 0.6) { DashStyle = XDashStyle.Dash }, new XRect(X(S), Yp(S), dW * sc, bW * sc));   // duvarlar (çatı altında)
            // duvar bölgeleri: çatı dış çizgisinin dışında şerit
            double bant = 8, off = 4;
            void Serit(double x0, double y0, double w, double hh, double c, string ad, bool yatayYazi)
            {
                var rr = new XRect(x0, y0, w, hh); gx.DrawRectangle(new XPen(XColor.FromArgb(80, 80, 80), 0.4), new XSolidBrush(c >= 0 ? Bas(c) : Emme(c)), rr);
                gx.DrawString(ad, PdfYazici.P(6.4, true), XBrushes.Black, rr, XStringFormats.Center);
            }
            Serit(X(0) - off - bant, Yp(S), bant, bW * sc, 0.8, "D", false);
            Serit(X(dR) + off, Yp(S), bant, bW * sc, -0.5, "E", false);
            foreach (bool ustYan in new[] { true, false })
            {
                double yy = ustYan ? Yp(0) - off - bant : Yp(bR) + off;
                double a1 = Math.Min(eW / 5, dW), b1 = Math.Min(eW, dW);
                Serit(X(S), yy, a1 * sc, bant, -1.2, "A", true);
                if (b1 > a1 + 1) Serit(X(S + a1), yy, (b1 - a1) * sc, bant, -0.8, "B", true);
                if (dW > b1 + 1) Serit(X(S + b1), yy, (dW - b1) * sc, bant, -0.5, "C", true);
            }
            // rüzgâr okları (sol) ve dört yön simgesi
            for (int i = 0; i < 3; i++) { double yy = Yp(bR * (0.25 + 0.25 * i)); OkCiz(gx, XColor.FromArgb(70, 70, 70), 1.4, r.Left + 8, yy, X(0) - off - bant - 6, yy); }
            gx.DrawString("Rüzgâr", fk, XBrushes.DimGray, new XRect(r.Left + 6, Yp(bR * 0.25) - 13, 50, 9), XStringFormats.TopLeft);
            gx.DrawString($"qp = {N(qp, 3)} kN/m²", f, XBrushes.DimGray, new XRect(r.Left + 6, Yp(bR * 0.5) - 11, 60, 9), XStringFormats.TopLeft);
            gx.DrawString($"e = {N(eW / 1000)} m", f, XBrushes.DimGray, new XRect(X(S), Yp(bR) + off + bant + 3, 80, 9), XStringFormats.TopLeft);
            double lx = r.Right - sag + 14, ly = r.Top + 12;
            // dört yön
            double kx = lx + 40, ky = ly + 30, kr = 22;
            foreach (var (dx, dy, ad) in new[] { (1, 0, "+x"), (-1, 0, "−x"), (0, -1, "+y"), (0, 1, "−y") })
            {
                OkCiz(gx, XColor.FromArgb(60, 60, 60), 1.1, kx + dx * 5, ky + dy * 5, kx + dx * kr, ky + dy * kr);
                gx.DrawString(ad, f, XBrushes.Black, new XRect(kx + dx * (kr + 9) - 10, ky + dy * (kr + 7) - 4.5, 20, 9), XStringFormats.Center);
            }
            gx.DrawString("dört doğrultu ayrı ayrı", f, XBrushes.DimGray, new XRect(lx, ky + kr + 14, 140, 9), XStringFormats.TopLeft);
            gx.DrawString("hesaplanmıştır", f, XBrushes.DimGray, new XRect(lx, ky + kr + 22, 140, 9), XStringFormats.TopLeft);
            // açıklama
            double ay = ky + kr + 40;
            void Kutu(XColor c, string t) { gx.DrawRectangle(new XPen(XColor.FromArgb(90, 90, 90), 0.4), new XSolidBrush(c), lx, ay, 12, 8); gx.DrawString(t, f, XBrushes.Black, new XRect(lx + 16, ay, 140, 9), XStringFormats.TopLeft); ay += 12; }
            Kutu(Bas(0.8), "basınç (yüzeye doğru)"); Kutu(Emme(0.6), "emme (yüzeyden dışa)"); Kutu(Emme(1.6), "güçlü emme (kenar / köşe)");
            ay += 4;
            gx.DrawString("Duvar cpe:", PdfYazici.P(6.8, true), XBrushes.Black, new XRect(lx, ay, 140, 9), XStringFormats.TopLeft); ay += 9;
            foreach (var (ad, c) in new[] { ("D", 0.8), ("E", -0.5), ("A", -1.2), ("B", -0.8), ("C", -0.5) })
            { gx.DrawString($"{ad}  {Isaret(c)}  →  {Isaret(c * qp)} kN/m²", f, XBrushes.Black, new XRect(lx + 4, ay, 150, 9), XStringFormats.TopLeft); ay += 8.5; }
            ay += 4;
            gx.DrawString($"Çatı cpe (en küçük / en büyük):", PdfYazici.P(6.8, true), XBrushes.Black, new XRect(lx, ay, 150, 9), XStringFormats.TopLeft); ay += 9;
            foreach (var ad in new[] { "F", "G", "H", "I", "J" })
            { var c = Z(ad); gx.DrawString($"{ad}  {Isaret(c.Min)} / {Isaret(c.Max)}  →  {Isaret(c.Min * qp)} / {Isaret(c.Max * qp)}", f, XBrushes.Black, new XRect(lx + 4, ay, 160, 9), XStringFormats.TopLeft); ay += 8.5; }
            if (h.G.Kirma) gx.DrawString("Kırma çatı: kırım yüzleri K, L, M, N (4.2)", f, XBrushes.DimGray, new XRect(lx, ay + 2, 160, 9), XStringFormats.TopLeft);
        }

        /// <summary>TBDY 2018 yatay elastik tasarım spektrumu ve azaltılmış spektrum; binanın x / y periyotları işaretli.</summary>
        private static void SpektrumCiz(XGraphics gx, XRect r, PrefabrikHesap h)
        {
            double Tmax = Math.Max(1.0, Math.Ceiling(2.5 * h.Tb * 4) / 4), Smax = Math.Ceiling(h.Sds * 1.2 * 10) / 10;
            double sol = r.Left + 44, alt = r.Bottom - 30, sag = r.Right - 14, ust = r.Top + 16;
            double X(double t) => sol + (sag - sol) * t / Tmax; double Y(double s) => alt - (alt - ust) * s / Smax;
            var f = PdfYazici.P(7.2); var fk = PdfYazici.P(7.6, true);
            gx.DrawRectangle(new XSolidBrush(XColor.FromArgb(250, 251, 253)), sol, ust, sag - sol, alt - ust);
            var ince = new XPen(XColor.FromArgb(222, 226, 233), 0.4); var orta = new XPen(XColor.FromArgb(200, 205, 214), 0.6);
            for (double t = 0; t <= Tmax + 1e-9; t += 0.05) gx.DrawLine(Math.Abs(t * 10 - Math.Round(t * 10)) < 1e-6 && Math.Round(t * 10) % 5 == 0 ? orta : ince, X(t), ust, X(t), alt);
            for (double s = 0; s <= Smax + 1e-9; s += 0.05) gx.DrawLine(Math.Abs(s * 10 - Math.Round(s * 10)) < 1e-6 ? orta : ince, sol, Y(s), sag, Y(s));
            for (double t = 0; t <= Tmax + 1e-9; t += 0.1) gx.DrawString(t.ToString("0.0", Tr), f, XBrushes.DimGray, new XRect(X(t) - 15, alt + 3, 30, 9), XStringFormats.TopCenter);
            for (double s = 0; s <= Smax + 1e-9; s += 0.1) gx.DrawString(s.ToString("0.0", Tr), f, XBrushes.DimGray, new XRect(sol - 32, Y(s) - 5, 28, 10), XStringFormats.CenterRight);
            var eksen = new XPen(XColor.FromArgb(60, 60, 60), 0.9);
            gx.DrawLine(eksen, sol, alt, sag, alt); gx.DrawLine(eksen, sol, ust, sol, alt);
            gx.DrawString("Periyot T (s)", fk, XBrushes.DimGray, new XRect(sag - 120, alt + 14, 120, 10), XStringFormats.TopRight);
            gx.DrawString("Spektral ivme (g)", fk, XBrushes.DimGray, new XRect(sol, ust - 13, 120, 10), XStringFormats.TopLeft);
            // eğriler: elastik (dolgulu) ve azaltılmış
            var el = new List<XPoint>(); var az = new List<XPoint>();
            for (int i = 0; i <= 800; i++) { double t = Tmax * i / 800; el.Add(new XPoint(X(t), Y(h.Sae(t)))); az.Add(new XPoint(X(t), Y(h.Sae(t) / h.RaT(t)))); }
            var dolgu = new List<XPoint>(el) { new XPoint(X(Tmax), alt), new XPoint(X(0), alt) };
            gx.DrawPolygon(new XSolidBrush(XColor.FromArgb(28, 30, 90, 200)), dolgu.ToArray(), XFillMode.Winding);
            gx.DrawLines(new XPen(Renk.Kobalt, 1.8) { LineJoin = XLineJoin.Round }, el.ToArray());
            gx.DrawLines(new XPen(Renk.Turuncu, 1.6) { LineJoin = XLineJoin.Round }, az.ToArray());
            // köşe periyotları
            var kes = new XPen(XColor.FromArgb(130, 130, 130), 0.6) { DashStyle = XDashStyle.Dash };
            foreach (var (t, ad) in new[] { (h.Ta, "TA"), (h.Tb, "TB") })
            {
                gx.DrawLine(kes, X(t), Y(h.Sae(t)), X(t), alt);
                gx.DrawString($"{ad} = {t.ToString("0.000", Tr)} s", f, XBrushes.DimGray, new XRect(X(t) + 3, alt - (ad == "TA" ? 22 : 11), 90, 9), XStringFormats.TopLeft);
            }
            gx.DrawString($"SDS = {h.Sds.ToString("0.000", Tr)}", f, XBrushes.DimGray, new XRect(X(h.Tb) - 84, Y(h.Sds) - 12, 80, 9), XStringFormats.TopCenter);
            // hesaplanan yapı periyotları (bilgi): ince kesikli çizgi
            foreach (var (tb, ad) in new[] { (h.TxHesap, "Tx hesap"), (h.TyHesap, "Ty hesap") }.Where(q => q.Item1 > 0 && q.Item1 < Tmax).OrderBy(q => q.Item1).Select((q, i) => (q.Item1, q.Item2 + (i == 0 ? "" : ""))))
            {
                gx.DrawLine(new XPen(XColor.FromArgb(150, 150, 150), 0.6) { DashStyle = XDashStyle.Dash }, X(tb), Y(Smax * 0.9), X(tb), alt);
                gx.DrawString($"{ad} = {tb.ToString("0.000", Tr)} s", f, XBrushes.DimGray, new XRect(X(tb) + 2, Y(Smax * 0.9) - 10 + (ad.StartsWith("Ty") ? 9 : 0), 90, 9), XStringFormats.TopLeft);
            }
            // tasarım periyodu T = 0,2 s (TBDY 10.2.6.1): düşey çizgi, iki eğri üzerinde nokta, değer kutusu
            {
                double t = PrefabrikHesap.TTasarim, sae = h.SaeX, ra = h.RaX; var renk = XColor.FromArgb(16, 130, 70); var br = new XSolidBrush(renk);
                gx.DrawLine(new XPen(renk, 1.2), X(t), Y(Smax * 0.98), X(t), alt);
                foreach (double s in new[] { sae, sae / ra }) { gx.DrawEllipse(XBrushes.White, X(t) - 3.4, Y(s) - 3.4, 6.8, 6.8); gx.DrawEllipse(new XPen(renk, 1.4), X(t) - 3.4, Y(s) - 3.4, 6.8, 6.8); }
                gx.DrawString("T = 0,2 s", fk, br, new XRect(X(t) - 52, Y(Smax * 0.98) - 1, 50, 9), XStringFormats.TopRight);
                double bw = 170, bh = 34, bx = X(t) + 18, by = Y(sae / ra) - 50;
                if (bx + bw > sag) bx = X(t) - bw - 8;
                gx.DrawRectangle(new XPen(renk, 0.8), new XSolidBrush(XColor.FromArgb(245, 255, 255, 255)), bx, by, bw, bh);
                gx.DrawString("T = 0,200 s (TBDY 10.2.6.1, x ve y)", fk, br, new XRect(bx + 4, by + 3, bw - 8, 9), XStringFormats.TopLeft);
                gx.DrawString($"Sae = {sae.ToString("0.000", Tr)} g   Ra = {ra.ToString("0.00", Tr)}", f, XBrushes.Black, new XRect(bx + 4, by + 13, bw - 8, 9), XStringFormats.TopLeft);
                gx.DrawString($"SaR = Sae / Ra = {(sae / ra).ToString("0.000", Tr)} g", f, XBrushes.Black, new XRect(bx + 4, by + 22, bw - 8, 9), XStringFormats.TopLeft);
            }
            // açıklama
            double lx = sag - 205, ly = ust + 8;
            gx.DrawRectangle(new XPen(XColor.FromArgb(200, 205, 214), 0.6), new XSolidBrush(XColor.FromArgb(240, 255, 255, 255)), lx - 6, ly - 4, 205, 30);
            gx.DrawLine(new XPen(Renk.Kobalt, 1.8), lx, ly + 4, lx + 22, ly + 4); gx.DrawString("Yatay elastik tasarım spektrumu Sae(T) (DD-2)", f, XBrushes.Black, new XRect(lx + 27, ly, 175, 9), XStringFormats.TopLeft);
            gx.DrawLine(new XPen(Renk.Turuncu, 1.6), lx, ly + 16, lx + 22, ly + 16); gx.DrawString($"Azaltılmış spektrum SaR(T) = Sae(T) / Ra(T), R = {h.G.R:0.#}, D = {h.G.D:0.#}", f, XBrushes.Black, new XRect(lx + 27, ly + 12, 175, 9), XStringFormats.TopLeft);
        }

        private static void Deprem(PdfYazici p, PrefabrikHesap h)
        {
            var g = h.G; var y = h.Y; var t = h.Tem;
            p.YeniSayfa();
            p.Baslik("5. DEPREM HESABI (TBDY 2018)", 12);
            p.Baslik("5.1. Deprem parametreleri", 11);
            string kaynak = t?.Sds != null && g.Sds <= 0 ? "betonarme temel paftasının anteti" : "form";
            if (t?.Enlem != null) p.Deger("Koordinat (enlem / boylam)", "", $"{t.Enlem.Value.ToString("0.0000", Tr)}° / {t.Boylam.Value.ToString("0.0000", Tr)}°", "", "temel paftası anteti");
            if (t?.Ss != null) p.Deger("Harita spektral ivme katsayıları (DD-2)", "SS / S1", $"{N(t.Ss.Value, 3)} / {N(t.S1.Value, 3)}", "", "AFAD Türkiye Deprem Tehlike Haritası");
            if (t?.ZeminSinifi != null) p.Deger("Yerel zemin sınıfı", "", t.ZeminSinifi, "", "zemin etüdü");
            p.Deger("Tasarım spektral ivme katsayıları", "SDS / SD1", $"{N(h.Sds, 3)} / {N(h.Sd1, 3)}", "", $"SS·FS, S1·F1 ({(kaynak == "form" ? "form" : "temel anteti")})");
            if (t?.Antet.ContainsKey("BKS") == true) p.Deger("Bina kullanım sınıfı / önem katsayısı", "BKS / I", $"{t.Antet["BKS"].Replace("BKS = ", "")} / {N(g.Ie, 1)}", "", "TBDY Tablo 3.1 (konut)");
            else p.Deger("Bina önem katsayısı", "I", N(g.Ie, 1), "");
            if (t?.Dts != null) p.Deger("Deprem tasarım sınıfı", "DTS", t.Dts.Replace("DTS = ", ""), "", "TBDY Tablo 3.2 (SDS ve BKS'ye göre)");
            if (t?.Antet.ContainsKey("BYS") == true) p.Deger("Bina yükseklik sınıfı", "BYS", t.Antet["BYS"].Replace("BYS = ", ""), "", $"TBDY Tablo 3.3; HN = {N(h.Hn)} m");
            p.Baslik("5.2. Yatay elastik tasarım spektrumu (TBDY 2.3.4)", 11);
            p.Paragraf($"Köşe periyotları: TA = 0,2·SD1 / SDS = {N(h.Ta, 3)} s, TB = SD1 / SDS = {N(h.Tb, 3)} s, TL = {N(h.Tl, 0)} s. " +
                       "Sae(T) = (0,4 + 0,6·T / TA)·SDS (0 ≤ T ≤ TA);  SDS (TA ≤ T ≤ TB);  SD1 / T (TB ≤ T ≤ TL);  SD1·TL / T² (T ≥ TL).", 10);
            p.Cizim(270, (gx, r) => SpektrumCiz(gx, r, h));
            p.Baslik("5.3. Taşıyıcı sistem, davranış katsayısı R ve dayanım fazlalığı katsayısı D", 11);
            p.Paragraf($"Yatay yük taşıyıcı sistem: {(y.KafesCapraz ? "kafes çaprazlı" : "şerit çaprazlı")} soğuk şekillendirilmiş çelik duvar panelleri. Deprem etkilerinin tamamı çaprazlı panellerle karşılandığından sistem TBDY 10.2.1.2'ye göre süneklik düzeyi sınırlıdır; TBDY Tablo 4.1, D2 satırı (\"çaprazlı panellerle karşılandığı süneklik düzeyi sınırlı hafif çelik binalar\"): " +
                       $"R = {N(g.R, 0)}, D = {N(g.D, 0)}, izin verilen bina yükseklik sınıfı BYS = 8 (HN ≤ 10,5 m; yapı yüksekliği {N(h.Hn)} m)" + (Math.Abs(g.R - 3) > 1e-6 || Math.Abs(g.D - 2) > 1e-6 ? $" — formda girilen R / D, Tablo 4.1 D2 değerlerinden (R = 3, D = 2) farklıdır" : "") + ". Süneklik düzeyi sınırlı sistemler DTS = 1a, 2a, 3a, 4a binalarda (I = 1,5 önemli binalar) kullanılamaz (TBDY 4.3.4.1a)." +
                       (t?.SistemTipi != null ? $" Betonarme temel paftasının antetinde taşıyıcı sistem \"{t.SistemTipi}\" olarak yazılıdır; aynı değerler kullanılmıştır." : ""), 10);
            p.Paragraf($"Deprem yükü azaltma katsayısı (TBDY Denklem 4.1): Ra(T) = R / I (T > TB);  Ra(T) = D + (R / I − D)·T / TB (T ≤ TB). TBDY 10.2.6.1 uyarınca hafif çelik binalarda elastik tasarım spektral ivmesi T = 0,2 s alınarak Eşdeğer Deprem Yükü Yöntemi uygulanır; Sae ve Ra bu periyotta hesaplanır. " +
                       "Sünek olmayan göçmeyi önlemek için çapraz uç bağlantıları, çapraz gözü uç dikmeleri ve çekme ankrajları D ile büyütülmüş deprem etkisine (E·D) göre boyutlandırılmıştır (TBDY 4.4.4.2); büyütülmüş kuvvet, çaprazın beklenen dayanımıyla sınırlanmıştır.", 10);
            p.Baslik("5.4. Deprem hesabına esas ağırlık (TBDY 4.5.9)", 11);
            STablo(p, new[] { "Bileşen", "Hesap", "kN" }, new List<string[]>
            {
                new[] { "Çatı kaplaması + aşık + ilave", $"{N(h.CatiAlan, 1)} m² × {N(h.GCatiPlan, 3)} kN/m²", N(h.WCati, 1) },
                new[] { "Tavan", $"{N((y.Cx1 - y.Cx0) * (y.Cy1 - y.Cy0) / 1e6, 1)} m² × {N(h.GTavan, 3)} kN/m²", N(h.WTavan, 1) },
                new[] { "Makaslar", $"{y.Makaslar.Count} makas (çift makaslar iki kat)", N(h.WMakas, 1) },
                new[] { "Duvarların üst yarısı", $"dış {N(y.Duvarlar.Where(d => d.Dis).Sum(d => d.L) / 1000, 1)} m × {N(h.GDisDuvar)}; iç {N(y.Duvarlar.Where(d => !d.Dis).Sum(d => d.L) / 1000, 1)} m × {N(h.GIcDuvar)}; × H/2 = {N(y.H / 2000)} m", N(h.WDuvar, 1) },
                new[] { "Kar yükünün %30'u", $"0,30 × {N(h.Kar)} × {N(h.CatiAlan, 1)} m²", N(h.WKar, 1) },
                new[] { "Markiz", h.WMarkiz > 0 ? "çatı + tavan kaplaması ve %30 kar (ana saçak dışındaki alan)" : "yok", N(h.WMarkiz, 1) },
                new[] { "Deprem ağırlığı W", "", N(h.Wdeprem, 1) },
            }, new[] { 150.0, 290, 70 }, (i, c) => i == 6, 8.5);
            p.Baslik("5.5. Doğal titreşim periyotları ve taban kesme kuvveti", 11);
            p.Paragraf($"Tek katlı yapı, çatı düzleminde toplanmış kütleli tek serbestlik dereceli sistem olarak ele alınmıştır: T = 2π·√(W / (g·K)); K, ilgili doğrultudaki çapraz gözlerinin yatay rijitlikleri toplamıdır " +
                       $"({(y.KafesCapraz ? "kafes gözde uç dikmelerinin eksenel şekil değiştirmesinden gelen eğilme ve örgü çubuklarından gelen kayma rijitliği" : "çekmeye çalışan şeridin rijitliği E·A·cos²θ / L")}). " +
                       $"Hesaplanan periyot bilgi içindir; TBDY 10.2.6.1 uyarınca spektral ivme T = 0,2 s ile alınmıştır (tabloda \"T (s)\" sütunu). Ampirik periyot TpA = 0,07 × {N(h.Hn)}^0,75 = {N(h.TpA, 3)} s.", 10);
            STablo(p, new[] { "Doğrultu", "Göz", "K (kN/mm)", "T hesap (s)", "T (s)", "Sae(T) (g)", "Ra(T)", "SaR = Sae / Ra", "Vt (kN)", "Vt / W" }, new List<string[]>
            {
                new[] { "x", h.Gozler.Count(q => q.Yatay).ToString(), N(h.KX / 1000, 2), N(h.TxHesap, 3), N(h.Tx, 3), N(h.SaeX, 3), N(h.RaX), N(h.SaeX / h.RaX, 3), N(h.VtX, 1), N(h.VtX / h.Wdeprem, 3) },
                new[] { "y", h.Gozler.Count(q => !q.Yatay).ToString(), N(h.KY / 1000, 2), N(h.TyHesap, 3), N(h.Ty, 3), N(h.SaeY, 3), N(h.RaY), N(h.SaeY / h.RaY, 3), N(h.VtY, 1), N(h.VtY / h.Wdeprem, 3) },
            }, new[] { 48.0, 34, 56, 56, 44, 56, 44, 66, 52, 50 }, null, 8.5);
            p.Paragraf($"Taban kesme kuvveti (TBDY Denklem 4.19): Vt = W·SaR(T) ≥ 0,04·W·I·SDS = {N(h.VtMin, 1)} kN. Tek katlı yapıda Vt çatı düzlemine etkir. Çapraz gözlerine dağıtım Bölüm 9'dadır.", 10);
            p.Baslik("5.6. Yük kombinasyonları (YDKT)", 11);
            p.Paragraf("Yükler: G sabit (kaplama + profil öz ağırlığı), S kar, Qr çatı bakım (hareketli) yükü, W rüzgâr (basınç / emme), E deprem. Deprem birleşimlerinde " +
                       $"E(H) = ±Ex ± 0,3Ey ve ±0,3Ex ± Ey (TBDY 4.4.2.1), düşey deprem E(Z) = (2/3)·SDS·G = {N(2.0 / 3 * h.Sds, 3)}·G (TBDY 4.4.3.2, Denk. 4.10) ile 0,3E(Z) birleşime katılır; " +
                       "bu nedenle G katsayısı 1,2 + 0,2·SDS ve 0,9 − 0,2·SDS olur (TBDY 4.4.4.1–4.4.4.2(a)).", 9.5);
            string Sd(double v) => N(v, 3);
            var satir = new List<string[]>
            {
                new[] { "Y1", "1,4G", "Yön. 4.3.1 (1)", "makas, aşık, tavan aşığı, dikme, lento" },
                new[] { "Y2", "1,2G + 1,6S", "Yön. 4.3.1 (2a)", "makas, aşık, dikme, lento (kar belirleyici)" },
                new[] { "Y4", "1,2G + 1,6Qr", "Yön. 4.3.1 (2a)", "makas, aşık, dikme, lento" },
                new[] { "Y3", "1,2G + 1,6S + 0,8W (basınç)", "Yön. 4.3.1 (3)", "makas, aşık, dikme (rüzgâr + kar)" },
                new[] { "Y7", "1,2G + 1,6Qr + 0,8W (basınç)", "Yön. 4.3.1 (3)", "makas, aşık, dikme" },
                new[] { "Y5", "1,2G + 1,6W (basınç) + 0,5S", "Yön. 4.3.1 (4)", "dikme (duvara dik rüzgâr), makas, çapraz (rüzgâr)" },
                new[] { "Y8", "1,2G + 1,6W (basınç) + 0,5Qr", "Yön. 4.3.1 (4)", "dikme, makas" },
                new[] { "Y6", "0,9G + 1,6W (emme)", "Yön. 4.3.1 (6)", "aşık / makas ters yük, aşık–makas vidaları, makas–ray bağlantısı, ankraj kalkması" },
                new[] { "E1", $"(1,2 + 0,2·SDS)G + 0,2S ± E(H) = {Sd(1.2 + 0.2 * h.Sds)}G + 0,2S ± E(H)", "Yön. 4.3.1 (5); TBDY Denk. 4.11", "çapraz gözleri, makas ve dikme (düşey etki), uç dikmeleri" },
                new[] { "E2", $"(0,9 − 0,2·SDS)G ± E(H) = {Sd(0.9 - 0.2 * h.Sds)}G ± E(H)", "Yön. 4.3.1 (7); TBDY Denk. 4.12", "çapraz gözleri, devrilme ve ankraj çekmesi" },
                new[] { "E1·D", $"{Sd(1.2 + 0.2 * h.Sds)}G + 0,2S ± D·E(H) (D = {N(h.G.D, 1)})", "TBDY 4.3.4 / Tablo 4.1 (D)", "çapraz uç birleşimleri, uç dikmesi devrilme basıncı, düğüm dışmerkezliği" },
                new[] { "E2·D", $"{Sd(0.9 - 0.2 * h.Sds)}G ± D·E(H)", "TBDY 4.3.4 / Tablo 4.1 (D)", "çekme ankrajı (hold-down), ray kayma ankrajı" },
                new[] { "S1", "G + S", "ÇYTHYE 15.1 (kullanılabilirlik)", "makas, aşık sehimi" },
                new[] { "S2", "G + W (basınç)", "ÇYTHYE 15.1", "dikme rüzgâr sehimi, rüzgâr ötelemesi" },
                new[] { "S3", "G + W (emme)", "ÇYTHYE 15.1", "aşık / makas ters sehim" },
            };
            STablo(p, new[] { "Ad", "Yük birleşimi", "Dayanak", "Kullanıldığı kontroller" }, satir, new[] { 34.0, 190, 110, 176 }, null, 8);
            p.Yer(150); p.Baslik("Kullanılmayan yükler ve nedenleri", 10);
            STablo(p, new[] { "Yük / birleşim", "Durum" }, new List<string[]>
            {
                new[] { "Q (kat hareketli yükü), (2b), (4) ve (5)'teki 1,0Q", "Tek katlı yapı, döşeme yok: Q = 0. Çatı bakım yükü Qr ayrıca Y4, Y7, Y8'de." },
                new[] { "R (yağmur yükü)", $"Eğimli çatıda su birikmez; kar yükü (S = {N(h.Kar, 2)} kN/m²) yağmur yükünden büyüktür, R'li birleşimler S'li birleşimlerle kapsanır." },
                new[] { "F, H, T (akışkan, zemin itkisi, sıcaklık)", "Yapıda bulunmaz; zemin itkisi H betonarme temel projesindedir." },
                new[] { "1,2G + 1,6S + 0,8W (emme)", "Rüzgâr emmesi düşey yükü azaltır; makas / aşık için Y3 (basınç) ve Y6 (emme) zarfla kapsanır." },
                new[] { "GKT (güvenlik katsayıları) birleşimleri", "Tasarım YDKT ile yapılmıştır (TBDY 4.4.4.2(a))." },
            }, new[] { 170.0, 340 }, null, 8);
        }

        private static void Kesitler(PdfYazici p, PrefabrikHesap h)
        {
            var y = h.Y; var sac = y.Sac;
            p.YeniSayfa();
            p.Baslik("6. KESİT ÖZELLİKLERİ VE DAYANIMLAR", 12);
            p.Paragraf("Brüt kesit özellikleri orta çizgi modeliyle geometriden hesaplanmıştır. Basınçta etkin alan ve eğilmede etkin mukavemet momenti AISI S100-16 Ek 1 etkin genişlik yöntemiyle (dudaklı başlık: kenar berkitmeli eleman), çarpılma burkulması Ek 2 ile bulunmuştur. Aşağıdaki dayanımlar H = " + N(y.H / 1000) + " m boy ve yatay kuşak aralığı tutulma boyu içindir.", 10);
            double Lb = y.H / (h.KusakSira + 1);
            var liste = new[] { y.DisDikme, y.IcDikme, y.MBaslik, y.MOrgu, y.AsikK }.Where(k => k.Tur == KesitTuru.C).GroupBy(k => k.Ad).Select(gr => gr.First()).ToList();
            STablo(p, new[] { "Profil", "A (mm²)", "Ix (cm⁴)", "Iy (cm⁴)", "Sx (cm³)", "rx / ry (mm)", "x0 (mm)", "Cw (cm⁶)", "G (kg/m)" },
                liste.Select(k => new[] { k.Gorunen, N(k.A, 0), N(k.Ix / 1e4, 1), N(k.Iy / 1e4, 2), N(k.Sx / 1e3, 2), $"{N(k.Rx, 1)} / {N(k.Ry, 1)}", N(k.X0, 1), N(k.Cw / 1e6, 0), N(k.G, 2) }).ToList(),
                new[] { 110.0, 45, 48, 48, 48, 68, 42, 52, 45 }, null, 8);
            STablo(p, new[] { "Profil", "Ae (mm²)", "Fn (MPa)", "φPn (kN)", "Burkulma", "Se (cm³)", "φMn (kN·m)", "Eğilme modu", "φVn (kN)" },
                liste.Select(k => { var pn = Dayanim.Pn(k, sac, y.H, Lb, Lb); var mn = Dayanim.Mnx(k, sac, Lb); return new[] { k.Gorunen, N(pn.Ae, 0), N(pn.Fn, 0), N(Dayanim.PhiC * pn.Pn / 1000, 1), pn.Mod.Split(' ')[0], N(mn.Se / 1e3, 2), N(Dayanim.PhiB * mn.Mn / 1e6, 2), mn.Mod.Split(' ')[0], N(Dayanim.PhiV * Dayanim.Vn(k, sac) / 1000, 1) }; }).ToList(),
                new[] { 110.0, 45, 45, 48, 70, 45, 52, 60, 45 }, null, 8);
            var v = Dayanim.VidaBul(h.G.Vida);
            p.Deger("Vida kesme dayanımı (örgü – başlık)", "φPnv", N(Dayanim.VidaKesme(y.MOrgu.T, y.MBaslik.T, v.D, sac.Fu, sac.Fu) / 1000), "kN", $"t1 = {N(y.MOrgu.T, 1)}, t2 = {N(y.MBaslik.T, 1)} mm; yatma / ezilme (J4.3), φ = 0,50");
            p.Deger("Vida kesme dayanımı (dış dikme – dikme)", "φPnv", N(Dayanim.VidaKesme(y.DisDikme.T, y.DisDikme.T, v.D, sac.Fu, sac.Fu) / 1000), "kN", $"t = {N(y.DisDikme.T, 1)} mm");
        }

        private static void KontrolTablosu(PdfYazici p, ElemanSonuc s)
        {
            STablo(p, new[] { "Kontrol", "İstem", "Kapasite", "Birim", "Komb.", "Oran", "Sonuç" },
                s.Kontroller.Select(k => new[] { k.Ad, N(k.Istem, k.Birim == "" ? 3 : 2), N(k.Kapasite, 2), k.Birim, k.Kombinasyon, N(k.Oran, 2), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 250.0, 45, 48, 38, 45, 36, 54 }, (i, c) => c >= 5 && !s.Kontroller[i].Yeterli, 8);
            foreach (var n in s.Notlar) p.Paragraf("•  " + n, 9.5, italik: true, girinti: 6, yasla: false);
            p.Sonuc($"{s.Ad}: {s.Kesit} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
        }

        private static void Grup(PdfYazici p, PrefabrikHesap h, string no, params string[] anahtarlar)
        {
            int i = 1;
            foreach (var a in anahtarlar)
            {
                var s = h.Tumu.FirstOrDefault(e => e.Anahtar == a); if (s == null) continue;
                p.Baslik($"{no}.{i++}. {s.Ad}" + (string.IsNullOrEmpty(s.Kesit) ? "" : $" — {s.Kesit}"), 11);
                KontrolTablosu(p, s);
            }
        }

        private static void Makaslar(PdfYazici p, PrefabrikHesap h, PrefabrikPafta pafta)
        {
            var y = h.Y;
            p.YeniSayfa();
            p.Baslik("7. MAKASLAR VE ÇATI ELEMANLARI", 12);
            p.Paragraf("Makaslar mafsallı düzlem kafes olarak (doğrudan rijitlik yöntemi) her yük durumu için ayrı çözülmüş, çubuk kuvvetleri kombinasyonlarla birleştirilmiştir. Başlıklar süreklidir: düğümler arası yayılı yükten yerel eğilme M = w·l²/10 eksenel kuvvetle birlikte kontrol edilmiştir (etkileşim, P–δ büyütmesiyle). " +
                       "Yük genişlikleri: tam makas makas aralığı; yarım makas yarım makas aralığı; kırım makası köşeden tepeye doğrusal artan genişlik (iki yanındaki yarım makasların yarı yükü); çift makas kendi şeridi + tepe düğümünde iki kırım makasının ve ortadaki yarım makasın uç tepkileri (iki makasa eşit paylaştırılır).", 10);
            STablo(p, new[] { "Tip", "Adet", "Açıklık (mm)", "Yükseklik (mm)", "Yük genişliği (mm)", "kg / makas", "Duvar tepkisi G / S (kN)", "Uç tepkisi G / S (kN)", "Sehim G + S (mm)" },
                y.MakasTipleri.Where(m => h.MakasCozumleri.ContainsKey(m.Tip)).OrderByDescending(m => m.Span).Select(m => { var c = h.MakasCozumleri[m.Tip]; return new[] { m.Tip + (m.Cift ? " (çift)" : ""), y.MakasAdet(m.Tip).ToString(), N(m.Span, 0), N(m.Yukseklik, 0), m.Kirim ? $"0 – {N(m.B1, 0)}" : N(m.Yayili, 0), N(c.Kg, 0), $"{N(c.R["G"])} / {N(c.R["S"])}", m.Tek ? $"{N(c.RSon["G"])} / {N(c.RSon["S"])}" : "simetrik", N(c.Sehim["G"] + c.Sehim["S"], 1) }; }).ToList(),
                new[] { 50.0, 30, 55, 60, 70, 48, 85, 80, 62 }, null, 8);
            p.Paragraf("Tepkiler karakteristiktir (çift makasta iki makasın toplamı). Çubuk kuvvetleri zarfı ve uç vidası adetleri paftadaki makas tablolarında verilmiştir.", 9.5, italik: true);
            p.Cizim(300, (gx, r) => Resim(gx, r, pafta.Gorunusler["makas"]));
            Grup(p, h, "7", "MakasUst", "MakasAlt", "MakasOrgu", "MakasVida", "MakasSehim", "Asik", "Markiz");
        }

        private static void Duvarlar(PdfYazici p, PrefabrikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("8. DUVAR DİKMELERİ, BOŞLUKLAR VE LENTOLAR", 12);
            p.Paragraf("Dikmeler iki ucu mafsallı; makas tepkisi eksenel yük, rüzgâr yüzeye dik yayılı yük olarak alınmış, eksenel kuvvet + eğilme etkileşimi kontrol edilmiştir. Zayıf eksen ve burulma burkulma boyu yatay kuşak aralığıdır.", 10);
            Grup(p, h, "8", "DisDikme", "IcDikme", "Lento", "KenarDikme");
            if (h.LentoOzet.Count > 0)
            {
                p.Baslik("Boşluk ve lento çizelgesi", 11);
                STablo(p, new[] { "Boşluk", "Duvar", "Genişlik (mm)", "Lento", "Kenar dikmesi", "M (kN·m)", "V (kN)" },
                    h.LentoOzet.Select(l => new[] { l.Ad, l.Duvar, N(l.Gen, 0), l.Kafes ? $"kafes lento ({l.Adet}C başlık)" : $"{l.Adet}C kutu", $"{l.Kenar} kenar + 1 yastık", N(l.M), N(l.V, 1) }).ToList(),
                    new[] { 55.0, 55, 75, 110, 100, 55, 50 }, null, 8.5);
            }
        }

        private static void Yatay(PdfYazici p, PrefabrikHesap h)
        {
            var y = h.Y;
            p.YeniSayfa();
            p.Baslik("9. YATAY YÜK TAŞIYICI SİSTEM", 12);
            p.Paragraf($"Yatay yükler (rüzgâr 1,6W: x {N(1.6 * h.FwX, 1)} / y {N(1.6 * h.FwY, 1)} kN; deprem Vt: x {N(h.VtX, 1)} / y {N(h.VtY, 1)} kN) çatı düzlemi üzerinden çaprazlı duvar gözlerine aktarılır. Her göz için kesme kuvveti, rijit diyafram (göz rijitliği oranı + burulma) ve esnek diyafram (duvar hattının etki genişliği) dağılımlarının büyüğü alınmıştır. " +
                       "Çaprazlar yalnız gereken yerlere konmuştur: göz sayısı bütün kontroller sağlanana kadar artırılır; her adımda gözler, rijitlik merkezi kütle merkezine en yakın (yapı dengeli, burulma en az) ve gözler planda olabildiğince yayılmış olacak şekilde aday bölümler arasından seçilir. " +
                       $"Kütle merkezi (dış köşeden) x = {N((h.Km.X - y.Cx0) / 1000)} m, y = {N((h.Km.Y - y.Cy0) / 1000)} m; rijitlik merkezi x = {N((h.RmX - y.Cx0) / 1000)} m, y = {N((h.RmY - y.Cy0) / 1000)} m; " +
                       $"dışmerkezlik ex = {N(Math.Abs(h.Km.X - h.RmX) / 1000)} m, ey = {N(Math.Abs(h.Km.Y - h.RmY) / 1000)} m. Burulmada bu dışmerkezliğe ±%5 ek dışmerkezlik eklenmiş, burulmanın azaltıcı etkisi alınmamıştır.", 10);
            p.Paragraf("Yön: rüzgâr ve deprem x ve y doğrultularının her birinde iki işaretle (+ ve −) etki ettirilmiştir. Kafes çapraz gözünün örgüsü ve uç dikmeleri bir işarette çekme, öbüründe basınç alır; her eleman iki işaretin elverişsiz olanıyla kontrol edilmiştir. " +
                       "Depremde TBDY 4.4.2.1 gereği bir doğrultudaki depremin %100'üne dik doğrultudaki depremin %30'u eklenir (E(H) = ±Ex ± 0,3Ey ve ±0,3Ex ± Ey). Dik doğrultudaki deprem, bu doğrultunun gözlerine yalnız burulma yoluyla kuvvet verir; bu pay rijit diyafram dağılımına eklenmiştir (Pay rijit + 0,3·burulma). " +
                       "Ek dışmerkezlik her iki işaretle (+%5 ve −%5) denenmiş, her göz için büyük olan alınmıştır.", 10);
            STablo(p, new[] { "Göz", "Duvar", "Yön", "b (mm)", "K (kN/mm)", "Pay rijit", "Pay esnek", "V 1,6W (kN)", "V deprem (kN)", "V tasarım E·D (kN)" },
                h.Gozler.Select(q => new[] { q.Ad, q.D.Ad, q.Yatay ? "x" : "y", N(q.B, 0), N(q.K / 1000, 2), N(q.PayRijit, 3), N(q.PayEsnek, 3), N(q.Vw), N(q.Ve), N(q.Vtas) }).ToList(),
                new[] { 36.0, 44, 30, 46, 56, 50, 52, 62, 66, 78 }, null, 8.5);
            Grup(p, h, "9", "Capraz", "UcDikme", "Otelenme");
        }

        private static void Ankraj(PdfYazici p, PrefabrikHesap h, PrefabrikPafta pafta)
        {
            var y = h.Y; var g = h.G;
            p.YeniSayfa();
            p.Baslik("10. ANKRAJLAR VE TEMELE AKTARILAN YÜKLER", 12);
            p.Paragraf($"Alt raylar temel hatılına en çok {N(g.AnkrajAralik * 1000, 0)} mm arayla kayma ankrajlarıyla, çapraz gözlerinin uç dikmeleri çekme ankrajlarıyla bağlanır. Çelik dış yüzü hatıl dış yüzündedir; ankraj kenar mesafeleri buna göre alınmıştır (hatıl genişliği {N(y.HatilGen, 0)} mm). " +
                       $"Toplam {y.Ankrajlar.Count(a => !a.Cekme)} kayma ve {y.Ankrajlar.Count(a => a.Cekme)} çekme ankrajı vardır" + (y.Ankrajlar.Any(a => !a.HatilUstunde) ? $"; {y.Ankrajlar.Count(a => !a.HatilUstunde)} ankraj hatıl dışında, zemin betonundadır (taşıyıcı olmayan iç duvarlar)." : "."), 10);
            p.Cizim(300, (gx, r) => Resim(gx, r, pafta.Gorunusler["ankraj"]));
            Grup(p, h, "10", "CekmeAnkraj", "KaymaAnkraj");
            p.Baslik("10.3. Temele aktarılan yükler (karakteristik)", 11);
            double hs = y.H / 1000;
            p.Deger("Tam makas mesnedi (dış duvar)", "G / S", $"{N(h.MakasTepkiG)} / {N(h.MakasTepkiS)}", "kN", $"her makas mesnedinde (≈ {N(h.MakasTepkiG / Math.Max(0.6, g.MakasAralik))} / {N(h.MakasTepkiS / Math.Max(0.6, g.MakasAralik))} kN/m)");
            if (h.CiftTepki > 0) p.Deger("Çift makas mesnedi", "G / S", $"{N(h.CiftTepkiG)} / {N(h.CiftTepkiS)}", "kN", "tekil");
            p.Deger("Dış duvar öz ağırlığı", "g", N(h.GDisDuvar * hs), "kN/m", $"{N(h.GDisDuvar)} kN/m² × {N(hs)} m");
            p.Deger("İç duvar öz ağırlığı", "g", N(h.GIcDuvar * hs), "kN/m");
            p.Deger("Toplam düşey yük", "ΣG / ΣS", $"{N(h.WCati + h.WTavan + h.WMakas + 2 * h.WDuvar, 0)} / {N(h.CatiAlan * h.Kar, 0)}", "kN");
            p.Deger("Taban kesme kuvveti", "Vt / 1,6Fw", $"{N(h.Vt, 1)} / {N(1.6 * Math.Max(h.FwX, h.FwY), 1)}", "kN");
            var sc = h.Tumu.FirstOrDefault(e => e.Anahtar == "CekmeAnkraj");
            if (sc != null && sc.D.ContainsKey("Tu")) p.Deger("Çekme ankrajı tasarım kuvveti", "Tu", N(sc.D["Tu"], 1), "kN", "en elverişsiz çapraz gözü ucu (D ile büyütülmüş)");
        }

        private static void Metraj(PdfYazici p, PrefabrikPafta pafta, PrefabrikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("11. METRAJ VE BAĞLANTI ÇİZELGESİ", 12);
            STablo(p, new[] { "Profil", "Kullanım", "Toplam boy (m)", "Ağırlık (kg)" },
                pafta.Metraj.Select(q => new[] { q.Profil, q.Tanim, N(q.Boy, 1), N(q.Kg, 1) }).Append(new[] { "TOPLAM", "fire hariç", "", N(pafta.CelikKg, 1) }).ToList(),
                new[] { 110.0, 260, 70, 70 }, null, 8.5);
            p.Deger("Galvanizli yüzey (iki yüz)", "A", N(pafta.GalvanizM2, 0), "m²", "rötuş / boya metrajı için");
            STablo(p, new[] { "Poz", "Bağlantı elemanı", "Adet" }, pafta.Baglanti.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString() }).ToList(), new[] { 40.0, 410, 60 }, null, 8.5);
            p.Baslik("Bağlantı çizelgesi", 11);
            STablo(p, new[] { "Birleşim", "Bağlantı elemanı", "Adet / aralık" }, pafta.BaglantiCizelgesi.Select(q => new[] { q.Birlesim, q.Eleman, q.Adet }).ToList(), new[] { 200.0, 140, 170 }, null, 8.5);
            p.Baslik("Panel listesi", 11);
            STablo(p, new[] { "Panel", "Boy (mm)", "kg", "Parça listesi (kod adet×boy mm)" },
                pafta.PanelListe.Select(q => new[] { q.Ad, N(q.L, 0), N(q.Kg, 0), q.Kesim }).ToList(), new[] { 45.0, 45, 30, 390 }, null, 7);
            p.Baslik("Makas listesi", 11);
            var ml = h.Y.MakasListe();
            STablo(p, new[] { "Makas", "Adet", "Açıklık (mm)", "kg / makas", "Toplam (kg)" },
                ml.Select(q => new[] { q.Tip, q.Adet.ToString(), N(q.Span, 0), N(q.Kg, 0), N(q.Toplam, 0) }).Append(new[] { "TOPLAM", ml.Sum(q => q.Adet).ToString(), "", "", N(ml.Sum(q => q.Toplam), 0) }).ToList(),
                new[] { 90.0, 50, 90, 80, 90 }, null, 8.5);
            p.Paragraf("Makas ağırlıkları profil ağırlığıdır (başlıklar, örgü, saçak kuyruğu); düğüm levhası ve bağlantı elemanları metraj tablosunda ayrıca verilmiştir.", 9, italik: true);
        }

        private static void Sonuc(PdfYazici p, PrefabrikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("12. SONUÇ", 12);
            STablo(p, new[] { "Kontrol grubu", "Kesit / düzen", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.Tumu.Select(e => new[] { e.Ad.Length > 40 ? e.Ad[..40] + "…" : e.Ad, e.Kesit.Length > 40 ? e.Kesit[..40] + "…" : e.Kesit, (e.Belirleyici?.Ad ?? "").Length > 56 ? e.Belirleyici.Ad[..56] + "…" : e.Belirleyici?.Ad ?? "", N(e.Oran, 2), e.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 130.0, 120, 180, 36, 50 }, (i, c) => c >= 3 && !h.Tumu[i].Yeterli, 8);
            p.Sonuc(h.HepsiYeterli ? "Hafif çelik taşıyıcı sistem, seçilen kesit ve bağlantılarla tüm dayanım ve kullanılabilirlik kontrollerini sağlamaktadır."
                                   : "Yetersiz kontrol bulunmaktadır; kesit ya da düzen değiştirilmelidir.", h.HepsiYeterli);
            p.Paragraf("Kaplamalar, doğramalar ve betonarme temel bu raporun kapsamı dışındadır. İmalattan önce temel hatılı ölçüleri yerinde kontrol edilmeli, profil üreticisinin kesit ölçüleri bu rapordaki kesitlerle karşılaştırılmalıdır.", 10, italik: true);
        }
    }

    internal static partial class Program
    {
        static partial void RaporYaz(PrefabrikHesap h, string pdf, System.Text.StringBuilder log)
        {
            try { PrefabrikRapor.Uret(h, pdf, false); log.AppendLine("PDF: " + pdf); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
        }
    }
}
