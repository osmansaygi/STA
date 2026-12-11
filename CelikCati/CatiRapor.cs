using System.Globalization;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikCati
{
    /// <summary>Çelik çatı statik hesap raporu (PDF). Görünüm GES raporu / StatikRaporClaude ile aynı dil.</summary>
    public static class CatiRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Yuzde(double o) => "%" + N(o * 100, 0);

        public static void Uret(CatiGirdi g, MimariCati plan, string yol, string dwgYolu = null)
        {
            var h = new CatiHesap(g);
            if (!h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz eleman var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Profil/ankraj seçimini değiştirin veya \"Yeterli kesitleri öner\"i kullanın; yetersiz eleman içeren rapor oluşturulmaz.");
            var pafta = CizimUretici.Uret(h, plan);
            string blok = DwgBilgi.Etiketle(g.Blok);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Çelik çatı taşıyıcı sistemi   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = blok,
            };
            p.Belge.Info.Title = $"Çelik Çatı Statik Hesap Raporu {blok}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;

            Kapak(p, g, h, blok);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(230);
            IsinKonusu(p, g, h, dwgYolu);
            Kriterler(p, g, h);
            Sistem(p, g, h, pafta);
            Yukler(p, g, h);
            Kesitler(p, h);
            Asik(p, g, h);
            Mertek(p, g, h);
            Kirim(p, h);
            Kolon(p, g, h);
            Ayak(p, g, h);
            Metraj(p, h, pafta);
            Sonuc(p, g, h);
            Ek(p, pafta, g);
            p.Kaydet(yol);
        }

        private static string EgimMetni(CatiHesap h) => h.HesapEgimleri.Count > 0
            ? "%" + string.Join(" / %", h.HesapEgimleri.Select(e => N(e, 1)))
            : $"%{N(h.G.EgimYuzde, 1)}";

        private static string YuzeyEgimCumlesi(CatiHesap h) => h.HesapEgimleri.Count == 0 ? "" :
            $"; bazı yüzeyler farklı eğimlidir ({EgimMetni(h)}), kırım ve mahya çizgileri yüzey eğimlerine göre yerleşmiştir; yük hesabı her eğim için yapılmış, en elverişsiz olan %{N(h.Geo.HesapEgimYuzde, 1)} eğim esas alınmıştır";

        private static string TipAdi(Geometri geo) => geo.Kirma ? "Kırma" : geo.Besik ? "Beşik" : "Tek eğimli";
        private static string Boyut(Geometri geo) => $"{N(geo.X1 - geo.X0, 2)} x {N(geo.Y1 - geo.Y0, 2)} m";

        public static string ProjeAdi(CatiGirdi g)
        {
            var s = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Ada)) s.Add($"{g.Ada} ADA {Bos(g.Parsel, "-")} PARSEL");
            if (!string.IsNullOrWhiteSpace(g.Mahalle)) s.Add($"{Up(g.Mahalle)} MAH.");
            if (!string.IsNullOrWhiteSpace(g.Blok)) s.Add(DwgBilgi.Etiketle(g.Blok));
            return s.Count > 0 ? string.Join("  ·  ", s) : "ÇELİK ÇATI HESABI";
        }

        // ------------------------------------------------------------------ kapak
        private static void Kapak(PdfYazici p, CatiGirdi g, CatiHesap h, string blok)
        {
            p.YeniSayfa(false);
            var G = p.Gfx;
            double En = p.Sayfa.Width.Point, Boy = p.Sayfa.Height.Point, K = PdfYazici.Sol, gen = En - 2 * K, mm = PdfYazici.Mm;
            G.DrawRectangle(Renk.F(Renk.Lacivert), 0, 0, En, 6 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoMavi), 0, 6 * mm, En * 0.62, 1.2 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoYesil), En * 0.62, 6 * mm, En * 0.38, 1.2 * mm);
            var logo = Logo.Al();
            if (logo != null)
            {
                double lh = 15 * mm, lw = lh * logo.PixelWidth / logo.PixelHeight;
                G.DrawImage(logo, K, 18 * mm, lw, lh);
                p.Metin("MÜHENDİSLİK HİZMETLERİ", PdfYazici.P(10), XColor.FromArgb(70, 70, 70), K + 1, 34 * mm);
            }
            if (!string.IsNullOrEmpty(blok))
            {
                var f = PdfYazici.P(blok.Length > 8 ? 13 : 20, true);
                double bw = Math.Max(G.MeasureString(blok, f).Width + 28, 80), bh = 15 * mm;
                var r = new XRect(En - K - bw, 18 * mm, bw, bh);
                G.DrawRoundedRectangle(Renk.F(Renk.Kobalt), r, new XSize(10, 10));
                G.DrawString(blok, f, XBrushes.White, new XRect(r.X, r.Y - 4, r.Width, r.Height), XStringFormats.Center);
                G.DrawString("RAPORU HAZIRLANAN BLOK", PdfYazici.P(6.5), Renk.F(Renk.Gri), new XRect(r.X, r.Bottom + 2, r.Width, 9), XStringFormats.TopCenter);
            }
            double y = 54 * mm;
            G.DrawRectangle(Renk.F(Renk.Turuncu), K, y + 1.5 * mm, 1.8 * mm, 23 * mm);
            p.Metin("ÇELİK ÇATI TAŞIYICI SİSTEMİ", PdfYazici.P(24, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(24, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(13, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"ÇYTHYE 2016 (YDKT)   ·   TS 498:2021   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;

            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "ARSA", K, y, sw, new[]
            {
                ("İl / ilçe", $"{Bos(Up(g.Il))} / {Bos(Up(g.Ilce))}"), ("Mahalle", Bos(Up(g.Mahalle))),
                ("Pafta - ada - parsel", $"{Bos(g.Pafta, "-")} / {Bos(g.Ada)} / {Bos(g.Parsel)}"), ("Rakım", $"{N(g.Rakim, 0)} m"),
            });
            double h2 = Kart(p, "BİNA", K + sw + 6 * mm, y, sw, new[]
            {
                ("Blok", Bos(blok)), ("Cinsi", Bos(Up(g.YapiCinsi))), ("Kat adedi", Bos(Up(g.KatAdedi))),
                ("Kullanım amacı", Bos(Up(g.KullanimAmaci))), ("Çatı döşemesi kotu", $"{N(g.BinaYuksekligi, 2)} m"),
            });
            y += Math.Max(h1, h2) + 7 * mm;

            double mw = gen * 0.6;
            var geo = h.Geo;
            double h3 = Kart(p, "ÇELİK ÇATI", K, y, mw, new[]
            {
                ("Çatı", $"{TipAdi(geo)}  {Boyut(geo)}  ·  {EgimMetni(h)}"),
                ("Aşık", $"{geo.AsikP.Ad}  ·  aralık {N(geo.AsikAraligiEgik * 100, 1)} cm"),
                ("Mertek / kırım / mahya", $"{geo.MertekP.Ad}  ·  ızgara ≤ {N(geo.IzgaraMaks * 100, 0)} cm"),
                ("Dikme", $"{geo.KolonP.Ad}  ·  {geo.Dikmeler.Count} adet, h ≤ {N(geo.KolonMaksBoy * 100, 0)} cm"),
                ("Çelik / ağırlık", $"{h.Celik.Ad}  ·  ≈ {N(geo.CelikKg, 0)} kg"),
            });
            var sr = new XRect(K + mw + 6 * mm, y, gen - mw - 6 * mm, h3);
            G.DrawRectangle(Renk.F(XColor.FromArgb(236, 246, 239)), sr);
            G.DrawRectangle(Renk.F(Renk.Uygun), sr.X, sr.Y, sr.Width, 0.8 * mm);
            p.Metin("SONUÇ", PdfYazici.P(8, true), Renk.Uygun, sr.X + 3 * mm, sr.Y + 2.6 * mm);
            p.Metin("YETERLİ", PdfYazici.P(20, true), Renk.Uygun, sr.X, sr.Y + 9 * mm, sr.Width, XStringFormats.TopCenter);
            double ty = sr.Y + 20 * mm;
            foreach (var m in new[] { "Aşıklar", "Mertekler", "Kolonlar", "Kolon ayağı / ankraj", "Kaynaklar" })
            {
                var pen = new XPen(Renk.Uygun, 1.4) { LineCap = XLineCap.Round };
                G.DrawLines(pen, new[] { new XPoint(sr.X + 4 * mm, ty + 4.5), new XPoint(sr.X + 4 * mm + 3, ty + 7.5), new XPoint(sr.X + 4 * mm + 8, ty + 1.5) });
                p.Metin(m, PdfYazici.P(8), Renk.Koyu, sr.X + 4 * mm + 13, ty - 0.5);
                ty += 5.0 * mm;
            }
            y += h3 + 7 * mm;
            double h4 = Kart(p, "HAZIRLAYAN", K, y, gen, new[]
            {
                ("Firma", Bos(g.Hazirlayan)), ("Mühendis", Bos(g.HazirlayanMuhendis)), ("Tarih", DateTime.Now.ToString("dd.MM.yyyy", Tr)),
            });
            y += h4 + 7 * mm;
            Kart(p, "YAPI SAHİBİ", K, y, gen, new[] { ("", Bos(Up(g.YapiSahibi))) });
            G.DrawRectangle(Renk.F(Renk.Lacivert), 0, Boy - 8 * mm, En, 8 * mm);
            p.Metin("BEYKENT PROJE  ·  Mühendislik Hizmetleri", PdfYazici.P(7.5, true), XColors.White, K, Boy - 5.8 * mm);
            p.Metin("Çelik çatı statik hesap raporu", PdfYazici.P(7.5), XColor.FromArgb(185, 200, 225), K, Boy - 5.8 * mm, gen, XStringFormats.TopRight);
        }

        private static double Kart(PdfYazici p, string baslik, double x, double y, double w, (string Etiket, string Deger)[] satirlar)
        {
            var G = p.Gfx;
            double mm = PdfYazici.Mm, sh = 6.4 * mm;
            double h = 8 * mm + satirlar.Length * sh + 2 * mm;
            G.DrawRectangle(Renk.F(Renk.Serit), x, y, w, h);
            G.DrawRectangle(Renk.F(Renk.Kobalt), x, y, w, 0.8 * mm);
            p.Metin(baslik, PdfYazici.P(8, true), Renk.Kobalt, x + 3 * mm, y + 2.4 * mm);
            double yy = y + 8.5 * mm;
            foreach (var (e, d) in satirlar)
            {
                if (e.Length > 0)
                {
                    p.Metin(e, PdfYazici.P(7.4), Renk.Gri, x + 3 * mm, yy + 0.4);
                    var f = PdfYazici.P(8.6, true);
                    while (f.Size > 6.5 && G.MeasureString(d, f).Width > w * 0.66 - 3 * mm) f = PdfYazici.P(f.Size - 0.3, true);
                    p.Metin(d, f, Renk.Koyu, x + w * 0.32, yy, w * 0.66 - 3 * mm);
                }
                else p.Metin(d, PdfYazici.P(10, true), Renk.Koyu, x + 3 * mm, yy - 0.5, w - 6 * mm);
                yy += sh;
                if (e.Length > 0) G.DrawLine(new XPen(Renk.Cizgi, 0.5), x + 3 * mm, yy - 1.4 * mm, x + w - 3 * mm, yy - 1.4 * mm);
            }
            return h;
        }

        // ------------------------------------------------------------------ 1
        private static void IsinKonusu(PdfYazici p, CatiGirdi g, CatiHesap h, string dwgYolu)
        {
            p.Baslik("1. İŞİN KONUSU");
            string yer = $"{Up(g.Il)} ili {Up(g.Ilce)} ilçesi {Up(g.Mahalle)} Mah. " + (string.IsNullOrWhiteSpace(g.Ada) ? "" : $"{g.Ada} ada, {Bos(g.Parsel, "-")} parselde ");
            string blok = string.IsNullOrWhiteSpace(g.Blok) ? "binanın" : $"{DwgBilgi.Etiketle(g.Blok)} binasının";
            string sahip = string.IsNullOrWhiteSpace(g.YapiSahibi) ? "" : $"{Up(g.YapiSahibi)} adına ";
            var geo = h.Geo;
            p.Paragraf($"Bu teknik rapor, {Bos(g.Hazirlayan)} tarafından {yer}bulunan {blok} mevcut betonarme çatı döşemesi üzerine {sahip}yapılacak çelik çatı taşıyıcı sisteminin yapısal analiz ve boyutlandırma hesaplarını içermektedir.", girinti: 0);
            p.Bosluk(4);
            p.Paragraf($"Çatı, {Boyut(geo)} plan boyutlarında ({N(geo.CatiAlaniYatay, 1)} m²), %{N(g.EgimYuzde, 1)}" + (h.HesapEgimleri.Count > 0 ? " genel" : "") + $" (α = {N(Math.Atan(g.EgimYuzde / 100) * 180 / Math.PI, 2)}°) eğimli {TipAdi(geo).ToLower(Tr)} çatıdır" + YuzeyEgimCumlesi(h) + (geo.Kirma ? "; saçak çokgeni, mahya, kırım ve dere çizgileri mimari çatı planından alınmıştır. " : ". ") +
                       $"Çatı kaplaması ve üzerindeki ekipmanın yükü {N(g.KaplamaToplami, 1)} kg/m² olarak alınmıştır" + (g.Katmanlar.Count > 0 ? $" ({string.Join(" + ", g.Katmanlar.Select(k => k.Malzeme))})" : "") + $". Kaplama, eğim boyunca en çok {N(g.AsikAraligi * 100, 0)} cm aralıklı aşıklara, aşıklar en çok {N(geo.AsikAciklik * 100, 0)} cm aralıklı merteklere (kırım ve derelerde kırım/dere merteğine), mertekler ise en çok {N(geo.IzgaraMaks * 100, 0)} cm aralıklı dikmelere oturmaktadır. Dikmeler taban levhası ve ankrajlarla mevcut döşemeye bağlanmaktadır.");
            p.Paragraf("Kesitler soğuk şekillendirilmiş kare ve dikdörtgen kutu profillerden (TS EN 10219) seçilmiş; tüm elemanlar Çelik Yapıların Tasarım, Hesap ve Yapım Esasları 2016 (ÇYTHYE) Yük ve Dayanım Katsayıları ile Tasarım (YDKT) yöntemine göre tahkik edilmiştir. Proje çizimleri raporla birlikte DWG paftası olarak ayrıca hazırlanmıştır.");
            if (!string.IsNullOrWhiteSpace(dwgYolu))
                p.Paragraf($"Çizim dosyası: {Path.GetFileName(dwgYolu)}", 9.5, italik: true, yasla: false);
        }

        // ------------------------------------------------------------------ 2
        private static void Kriterler(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            p.Baslik("2. TASARIM KRİTERLERİ");
            p.Baslik("2.1. ARSA VE YAPI BİLGİSİ", 11);
            p.Deger("İli / İlçesi", "=", $"{Up(g.Il)} / {Up(g.Ilce)}", xDeger: 330);
            p.Deger("Mahalle", "=", Up(g.Mahalle), xDeger: 330);
            p.Deger("Pafta / Ada / Parsel", "=", $"{Bos(g.Pafta, "-")} / {Bos(g.Ada)} / {Bos(g.Parsel)}", xDeger: 330);
            p.Deger("Rakım", "=", N(g.Rakim, 0), "m");
            p.Deger("Kar bölgesi (TS 498:2021)", "=", h.KarBolge.ToString(), "");
            p.Deger("Çatı döşemesi kotu (zeminden)", "Hd =", N(g.BinaYuksekligi, 2), "m");
            p.Deger("Çelik çatı en üst kotu (zeminden)", "H =", N(h.Yukseklik, 2), "m");

            p.Baslik("2.2. MALZEME", 11);
            p.Deger($"Yapı çeliği {h.Celik.Ad} (TS EN 10219)", "Fy =", N(h.Celik.Fy, 0), "N/mm²", $"Fu = {N(h.Celik.Fu, 0)} N/mm²");
            p.Deger("Elastisite modülü", "E =", N(Celik.E, 0), "N/mm²", "ρ = 7850 kg/m³");
            p.Deger($"Ankraj M{g.AnkrajCapi:0} — {g.AnkrajSinifi}", "Fub =", N(Hesaplar.BulonFub(g.AnkrajSinifi), 0), "N/mm²", g.KimyasalAnkraj ? "kimyasal (sonradan) ankraj" : "döküm içi ankraj");
            p.Deger($"Mevcut döşeme betonu {g.Beton}", "fck =", N(Hesaplar.BetonFck(g.Beton), 0), "N/mm²", "çatlamış beton kabulü");
            p.Deger("Kaynak elektrodu (TS EN ISO 2560)", "FEXX =", "420", "N/mm²", "güvenli tarafta");

            p.Baslik("2.3. KULLANILAN YÖNETMELİK VE STANDARTLAR", 11);
            foreach (var s in new[]
            {
                "* Çelik Yapıların Tasarım, Hesap ve Yapım Esasları (ÇYTHYE), 2016 — YDKT",
                "* TS 498 \"Yapı Elemanlarının Boyutlandırılmasında Alınacak Yüklerin Hesap Değerleri\", 2021",
                h.En != null
                    ? "* TS EN 1991-1-4 Rüzgar etkileri — tepe hız basıncı qp(z) (4.5), " + (h.Mafsalli ? $"kapalı yapı çatısı {h.CpeTablo}, iç basınç cpi = +0,2 / −0,3" : "Tablo 7.6 sundurma çatısı net basınç katsayıları")
                    : h.Mafsalli ? "* TS 498 Çizelge 4 ve eğik çatılı kapalı yapı rüzgar katsayıları" : "* TS 498 Çizelge 4 hız basıncı; TS EN 1991-1-4 Tablo 7.6 sundurma çatısı net basınç katsayıları",
                "* TS EN 10219 Soğuk şekillendirilmiş kaynaklı yapısal boru profiller",
                "* TS EN 1090-2 Çelik yapıların imalatı ve montajı",
                "* ACI 318-14 Bölüm 17 Betona ankraj (beton koni kopması)",
            }) p.Paragraf(s, 10.5, yasla: false);
        }

        // ------------------------------------------------------------------ 3
        private static void Sistem(PdfYazici p, CatiGirdi g, CatiHesap h, Pafta pafta)
        {
            var geo = h.Geo;
            p.Yer(320);
            p.Baslik("3. TAŞIYICI SİSTEM VE GEOMETRİ");
            p.Paragraf("Yük aktarımı: kaplama, kar ve rüzgar yükleri aşıklar tarafından taşınır; aşıklar stok boyunda uç uca tam dayanımlı küt kaynakla eklenerek mertekler üzerinde sürekli kiriş olarak çalışır. Aşıkların mesnet tepkileri merteklere kendi konumlarında tekil yük olarak etkir; mertekler dikmeler üzerinde sürekli kiriş (uçlarda konsol) olarak çözülür. Merteklerin mesnet tepkileri dikmelere aktarılır. " + (h.Mafsalli
                ? "Mertekler saçakta döşemeye mesnetlendiğinden çatı, mertek ve dikmelerden oluşan üçgen sistem olarak çalışır; dikmeler iki ucu mafsallı basınç çubuğudur, yatay yükler (rüzgar) merteklerin eksenel kuvvetiyle saçak mesnetlerine ve ankrajlara iner. Kırma çatıda dört yöne eğimli yüzeyler sistemi iki doğrultuda da stabil kılar."
                : "Dikmeler taban levhası ve dört ankrajla döşemeye ankastre bağlanmış konsol elemanlar olarak modellenmiştir; yatay yükler (rüzgar) dikmelerin konsol eğilmesiyle taşınmaktadır.") +
                (geo.Kirma ? " Kırım (eğik mahya), dere ve mahya boyunca mertek kesitinde kirişler düzenlenmiş; aşıklar her yüzeyde saçağa paralel ve tüm çatıda aynı kotlarda yerleştirilerek köşelerde kırım merteği üzerinde birleştirilmiştir." : ""));
            p.Tablo(new[] { "Büyüklük", "Değer", "Büyüklük", "Değer" }, new List<string[]>
            {
                new[] { "Plan boyutları", Boyut(geo), "Çatı tipi", TipAdi(geo) },
                new[] { "Eğim", h.HesapEgimleri.Count > 0 ? $"{EgimMetni(h)} · hesap %{N(geo.HesapEgimYuzde, 1)} (α = {N(h.AlfaDerece, 2)}°)" : $"%{N(g.EgimYuzde, 1)} · α = {N(h.AlfaDerece, 2)}°", "Mahya yüksekliği", $"{N(geo.AsikUstuMahya, 2)} m aşık üstü ({N(geo.MahyaYuksekligi, 2)} m mertek altı)" },
                new[] { "Parapet bandı", geo.BantVar ? $"%{N(geo.BantEgimYuzde, 1)} ters eğim, genişlik {N(geo.Yuzey.DMaxBant, 2)} m" : "yok", "Parapet üst kotu", geo.BantVar ? $"{N(geo.ParapetYuksekligi, 2)} m (dere kenarı {N(geo.Z0B, 2)} m)" : "—" },
                new[] { "Aşık aralığı (eğik)", $"{N(geo.AsikAraligiEgik * 100, 1)} cm ({N(geo.AsikToplamM, 1)} m)", "Aşık açıklığı", $"{N(geo.AsikAciklik * 100, 1)} cm" },
                new[] { "Dikme ızgarası", $"{geo.GX.Count} x {geo.GY.Count} aks, ≤ {N(geo.IzgaraMaks * 100, 1)} cm", "Mertek / kırım / dere / mahya", $"{N(geo.Toplam(CubukTuru.Mertek), 1)} / {N(geo.Toplam(CubukTuru.Kirim), 1)} / {N(geo.Toplam(CubukTuru.Dere), 1)} / {N(geo.Toplam(CubukTuru.Mahya), 1)} m" },
                new[] { "Dikme sayısı", $"{geo.Dikmeler.Count} adet (+ {geo.Mesnetler.Count} mesnet pabucu)", "Dikme boyları", $"{N(geo.KolonMinBoy * 100, 1)} – {N(geo.KolonMaksBoy * 100, 1)} cm" },
                new[] { "Çatı alanı", $"{N(geo.CatiAlaniYatay, 2)} m² (izdüşüm)", "Çelik ağırlığı", $"≈ {N(geo.CelikKg, 0)} kg ({N(geo.CelikKg / geo.CatiAlaniYatay, 1)} kg/m²)" },
            }, new[] { 110.0, 150, 105, 150 });
            p.Bosluk(4);
            if (h.Geo.Dilatasyonlar.Count > 0)
                p.Paragraf($"Dilatasyon: binadaki derz hizasında çatı {string.Join(", ", h.Geo.Dilatasyonlar.Select(d => $"{(d.Dusey ? "x" : "y")} = {N(d.C, 2)} m"))} hattında {N(h.Geo.Dilatasyonlar[0].G * 1000, 0)} mm derzle bağımsız parçalara ayrılmıştır. " +
                    $"Derzi geçen aşıklar derz yüzünde, mertek, kırım ve mahya kirişleri derzin iki yanındaki dilatasyon merteklerinde ({h.Geo.MertekP.Ad}) son bulur; dilatasyon mertekleri kendi dikmeleriyle taşınır, iki parça arasında hiçbir taşıyıcı bağlantı yoktur. " +
                    "Kaplama derz üzerinde esnek dilatasyon profiliyle geçilmelidir. Her parça yatay yükü kendi çaprazlarıyla taşır (çapraz kuvvetleri parça bazında hesaplanmıştır)." +
                    (h.CaprazUyarilari.Count > 0 ? " UYARI: " + string.Join(" ", h.CaprazUyarilari.Distinct()) : ""));
            Sekil(p, pafta.Gorunusler["plan"], 330, "Şekil 1 – Çatı planı (mimari çatı planı altlık olarak gri çizilmiştir)");
            Sekil(p, pafta.Gorunusler["kesitA"], 170, "Şekil 2 – Kesit A-A (en yüksek noktadan geçen aks)");
            Sekil(p, pafta.Gorunusler["perspektif"], 260, "Şekil 3 – Perspektif");
        }

        private static void Sekil(PdfYazici p, Cizim c, double yuk, string alt)
        {
            var b = c.Sinir();
            double oran = (b.Y1 - b.Y0) / Math.Max(b.X1 - b.X0, 1e-9);
            yuk = Math.Min(yuk, p.Genislik * oran + 4);
            p.Yer(yuk + 24);
            p.Cizim(yuk, (gx, r) => CizimPdf.Ciz(gx, r, c, 0.7));
            p.Paragraf(alt, 9.5, italik: true, yasla: false);
            p.Bosluk(4);
        }

        // ------------------------------------------------------------------ 4
        private static void Yukler(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            var geo = h.Geo;
            p.Yer(260);
            p.Baslik("4. YÜK ANALİZİ");
            p.Kutucuklar(new (string, string, XColor?)[]
            {
                ($"{N(h.GKaplama, 3)} kN/m²", "Kaplama + ekipman G", null),
                ($"{N(h.Kar, 2)} kN/m²", $"Kar s = μ·Sk · {h.KarBolge}. bölge", null),
                ($"{N(h.Q, 2)} kN/m²", "Rüzgar basıncı q", null),
                ($"{N(h.SdYuk, 2)} kN/m²", "Tasarım S = max(kar, hareketli)", Renk.Lacivert),
            });
            p.Baslik("4.1. ÖLÜ YÜKLER (G)", 11);
            if (g.Katmanlar.Count > 0)
            {
                p.Paragraf("Çatı kaplaması katmanları ve birim alan ağırlıkları (çatı yüzeyinde):", 10, true, yasla: false);
                var sat = g.Katmanlar.Select((k, i) =>
                {
                    var m = KaplamaKatalogu.Bul(k.Malzeme);
                    return new[] { (i + 1).ToString(), k.Malzeme, m != null && m.Sabit ? "—" : N(k.Kalinlik, 2), KaplamaKatalogu.Formul(k), N(KaplamaKatalogu.Agirlik(k), 2) };
                }).ToList();
                sat.Add(new[] { "", "TOPLAM KAPLAMA YÜKÜ", "", "", N(g.KaplamaToplami, 2) });
                p.Tablo(new[] { "No", "Katman", "t (mm)", "Hesap", "kg/m²" }, sat, new[] { 25.0, 175, 45, 200, 60 }, (r, c) => r == sat.Count - 1 && c == 4, 8.8);
            }
            p.Deger("Kaplama + ekipman", "g =", N(g.KaplamaToplami, 1), "kg/m²", $"= {N(h.GKaplama, 3)} kN/m² (çatı yüzeyinde)");
            p.Deger($"Aşık {geo.AsikP.Ad}", "g =", N(geo.AsikP.G, 2), "kg/m", $"→ {N(h.GAsikAlan, 3)} kN/m² (aralık {N(geo.AsikAraligiEgik, 3)} m)");
            p.Deger($"Mertek {geo.MertekP.Ad}", "g =", N(geo.MertekP.G, 2), "kg/m", $"→ {N(h.GMertekAlan, 3)} kN/m²");
            p.Deger($"Kolon {geo.KolonP.Ad}", "g =", N(geo.KolonP.G, 2), "kg/m");

            p.Baslik("4.2. KAR YÜKÜ (TS 498:2021)", 11);
            p.Deger("Rakım", "=", N(g.Rakim, 0), "m", $"Kar bölgesi = {h.KarBolge}");
            p.Deger("Çizelge 3 karakteristik kar yükü", "Sk0 =", N(h.SkTablo, 2), "kN/m²", $"({KarTablosu.KotEtiket[h.KarSatir]} m satırı)");
            if (h.KarArtis > 1) p.Deger("1000 m üstü artış", "", $"x {N(h.KarArtis, 2)}", "", g.Rakim <= 1500 ? "(1500 m'ye kadar %10)" : "(1500 m üstü %15)");
            p.Deger("Karakteristik kar yükü", "Sk =", N(h.Sk, 2), "kN/m²");
            p.Deger($"Çatı şekil katsayısı (α = {N(h.AlfaDerece, 1)}° ≤ 30°)", "μ1 =", N(h.Mu1, 2), "");
            p.Deger("Çatı kar yükü (yatay izdüşüm)", "s =", N(h.Kar, 3), "kN/m²", $"= {N(h.Kar * Hesaplar.KgKn, 1)} kg/m²", true);
            p.Deger("Çatı bakım hareketli yükü", "Lr =", N(h.CatiHareketliKn, 3), "kN/m²", $"= {N(g.CatiHareketli, 0)} kg/m²");
            p.Paragraf($"Kar ve çatı hareketli yükü birlikte etkimez; büyük olanı S = {N(h.SdYuk, 3)} kN/m² ({(h.KarBelirleyici ? "kar" : "çatı hareketli yükü")}) kombinasyonlarda S olarak kullanılmıştır." +
                       (!h.Geo.G.Tip.Equals(CatiTipi.TekEgimli) ? " Mahyalı çatıda dengesiz kar yüklemesi, her eleman yüzeyin tamamında tam kar yükü alınarak güvenli tarafta karşılanmıştır." : ""), 10.5);
            var satir = new List<string[]>();
            for (int i = 0; i < KarTablosu.Kotlar.Length; i++)
            {
                var s = new string[10];
                s[0] = KarTablosu.KotEtiket[i];
                for (int b = 0; b < 9; b++) s[b + 1] = N(KarTablosu.Sk[i, b], 2);
                satir.Add(s);
            }
            p.Paragraf("Çizelge 3 — Karakteristik kar yükü Sk değerleri (kN/m²)", 10, true, yasla: false);
            p.Tablo(new[] { "m", "1", "2", "3", "4", "5", "6", "7", "8", "9" }, satir, new[] { 70.0, 42, 42, 42, 42, 42, 42, 42, 42, 42 },
                (r, c) => r == h.KarSatir && c == h.KarBolge, 9.5, new[] { "Rakım", "BÖLGELER" });

            p.Yer(330);
            p.Baslik("4.3. RÜZGAR YÜKÜ", 11);
            if (h.En != null) RuzgarEn(p, h); else {
            p.Paragraf(h.Mafsalli
                ? "Rüzgar hız basıncı TS 498 Çizelge 4'ten, çelik çatının zeminden en üst kotuna göre alınmıştır. Çatı, döşemeye oturan ve kaplamayla kapatılan eğik çatı olduğundan TS 498'deki eğik çatılı kapalı yapı katsayıları kullanılmıştır: rüzgar yönündeki yüzeyde c = 1,2·sinα − 0,4 (basınç; eksi çıkarsa sıfır alınmıştır), diğer yüzeylerde c = −0,4 (emme). Kırma çatıda rüzgar her yönden esebileceğinden tüm yüzeyler iki durum için de tahkik edilmiştir."
                : "Rüzgar hız basıncı TS 498 Çizelge 4'ten, çelik çatının zeminden en üst kotuna göre alınmıştır. Çatı dikmeler üzerinde yükseltilmiş, altı açık sundurma tipinde olduğundan rüzgar üst ve alt yüzeylere birlikte etkir; net basınç katsayıları TS EN 1991-1-4 Tablo 7.6'dan (altı boş, φ = 0) alınmıştır.");
            p.Tablo(new[] { "Zeminden yükseklik (m)", "Rüzgar hızı v (m/s)", "Hız basıncı q (kN/m²)" },
                RuzgarTablosu.Satirlar.Select(s => new[] { s.Aralik, N(s.Hiz, 0), N(s.Q, 1) }).ToList(),
                new[] { 140.0, 130, 140 }, (r, c) => r == h.RuzgarSatir, 9.5);
            p.Deger("Çatı en üst kotu", "H =", N(h.Yukseklik, 2), "m", $"→ q = {N(h.Q, 2)} kN/m²", true);
            if (h.Mafsalli)
            {
                p.Deger("Basınç katsayısı (1,2·sinα − 0,4 ≥ 0)", "c =", "+" + N(h.CpA.Max, 3), "", $"w = {N(h.CpA.Max * h.Q, 3)} kN/m²");
                p.Deger("Emme katsayısı", "c =", N(h.CpA.Min, 2), "", $"w = {N(h.CpA.Min * h.Q, 3)} kN/m²");
            }
            else
            {
            var cp = new List<string[]>();
            for (int i = 0; i < 7; i++)
            {
                var v = Hesaplar.CpSatir(i);
                cp.Add(new[] { $"{i * 5}°", $"+{N(v[0], 1)} / {N(v[1], 1)}", $"+{N(v[2], 1)} / {N(v[3], 1)}", $"+{N(v[4], 1)} / {N(v[5], 1)}", $"+{N(v[6], 1)} / {N(v[7], 1)}" });
            }
            cp.Add(new[] { $"α = {N(h.AlfaDerece, 2)}°", $"+{N(h.Cf.Max, 2)} / {N(h.Cf.Min, 2)}", $"+{N(h.CpA.Max, 2)} / {N(h.CpA.Min, 2)}", $"+{N(h.CpB.Max, 2)} / {N(h.CpB.Min, 2)}", $"+{N(h.CpC.Max, 2)} / {N(h.CpC.Min, 2)}" });
            p.Paragraf("TS EN 1991-1-4 Tablo 7.6 — tek eğimli sundurma: cf ve cp,net (en büyük / en küçük, φ = 0)", 10, true, yasla: false);
            p.Tablo(new[] { "Eğim", "cf (genel)", "Bölge A", "Bölge B", "Bölge C" }, cp, new[] { 90.0, 95, 95, 95, 95 }, (r, c) => r == 7, 9.5);
            p.Paragraf("Bölge A çatı iç bölgesi; B saçak ve mahya şeritleri (d/10); C yan kenar şeritleri (b/10). Aşıklar iç bölgede A, kenar açıklıkta A–C ağırlıklı, saçak/mahya aşığı B; iç mertekler A, kenar mertekler C; kolon ve ankrajlar yük alanında A katsayısıyla tahkik edilmiştir. Artı değer aşağı (basınç), eksi değer yukarı (emme) etkidir. Rüzgarın eğim doğrultusundaki sürtünme kuvveti için cfr = 0,04 (oluklu kaplama) alınmıştır.", 9.5, italik: true);
            }
            }

            p.Yer(200);
            p.Baslik("4.4. YÜK KOMBİNASYONLARI (ÇYTHYE 2016, YDKT)", 11);
            p.Paragraf("Hafif çelik çatı için deprem yüklemesi bu hesapta yapılmamıştır; kombinasyonlar ölü, kar / çatı hareketli ve rüzgar yüklerinden oluşur.");
            p.Tablo(new[] { "No", "Kombinasyon", "Kullanım" },
                Hesaplar.Kombinasyonlar.Select(k => new[] { k.Ad, k.Metin, "tüm elemanlar" })
                .Concat(Hesaplar.Servis.Select(k => new[] { k.Ad, k.Metin, "sehim / yerdeğiştirme (servis)" })).ToList(),
                new[] { 50.0, 260, 180 }, null, 9.5);
            p.Paragraf("S: kar veya çatı hareketli yükünden büyük olanı; W(basınç): aşağı yönlü net rüzgar (cp,max); W(emme): yukarı yönlü net rüzgar (cp,min).", 9.5, italik: true);
        }

        // ------------------------------------------------------------------ 5
        private static void Kesitler(PdfYazici p, CatiHesap h)
        {
            p.Yer(220);
            p.Baslik("5. KESİT ÖZELLİKLERİ");
            p.Paragraf($"Kesit özellikleri köşe yarıçapları (TS EN 10219-2: dış yarıçap 2t) dikkate alınarak hesaplanmıştır. Yerel burkulma sınıflandırması ÇYTHYE 2016 Tablo 5.1 ve 5.2'ye göre yapılmıştır (λp = 1,12√(E/Fy) = {N(h.DA.LamPf, 1)}, λr = 1,40√(E/Fy) = {N(h.DA.LamRf, 1)} başlık; gövde λp = 2,42√(E/Fy) = {N(h.DA.LamPw, 1)}).");
            var sat = new List<string[]>();
            foreach (var (ad, d) in new[] { ("Aşık", h.DA), ("Mertek", h.DM), ("Kolon", h.DK) })
            {
                var pr = d.P;
                sat.Add(new[] { ad, pr.Ad, N(pr.G, 2), N(pr.A / 100, 2), N(pr.Ix / 1e4, 1), N(pr.Iy / 1e4, 1), N(pr.Sx / 1e3, 2), N(pr.Zx / 1e3, 2), N(pr.Rx / 10, 2), N(pr.Ry / 10, 2), $"{N(pr.DuzB / pr.T, 1)} / {N(pr.DuzH / pr.T, 1)}", d.SinifX });
            }
            p.Tablo(new[] { "Eleman", "Profil", "kg/m", "A cm²", "Ix cm⁴", "Iy cm⁴", "Wx cm³", "Zx cm³", "ix cm", "iy cm", "b/t / h/t", "Sınıf" }, sat,
                new[] { 40.0, 62, 30, 34, 38, 38, 36, 36, 30, 30, 50, 82 }, null, 8);
        }

        // ------------------------------------------------------------------ ortak tahkik tablosu
        private static void Kontroller(PdfYazici p, ElemanSonuc e)
        {
            p.Tablo(new[] { "Kontrol", "İstem", "Kapasite", "Birim", "Komb.", "Oran" },
                e.Kontroller.Select(k => new[] { k.Ad, N(k.Istem, 3), N(k.Kapasite, 3), k.Birim, k.Kombinasyon, Yuzde(k.Oran) }).ToList(),
                new[] { 205.0, 60, 60, 50, 50, 50 }, (r, c) => c == 5 && !e.Kontroller[r].Yeterli, 8.8);
            foreach (var n in e.Kontroller.Where(k => k.Not != null).Select(k => k.Not).Concat(e.Notlar).Distinct())
                p.Paragraf("Not: " + n, 9.5, italik: true);
            p.Sonuc(e.Yeterli ? $"{e.Ad}: tüm kontroller sağlanmaktadır (en büyük oran {Yuzde(e.Oran)})." : $"{e.Ad}: YETERSİZ ({e.Belirleyici?.Ad}).", e.Yeterli);
        }

        // ------------------------------------------------------------------ 6
        private static void Asik(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            var geo = h.Geo; var d = h.DA;
            p.Yer(340);
            p.Baslik("6. AŞIK TAHKİKİ");
            p.Paragraf($"Aşık {geo.AsikP.Ad}, güçlü ekseni çatı yüzeyine dik yerleştirilmiştir. Yüzeye dik yükler güçlü eksende (Mx), eğim boyunca bileşenler zayıf eksende (My) eğilme oluşturur. Kutu kesitte yanal burulmalı burkulma oluşmaz.");
            var su = h.AsikSur;
            p.Paragraf(su.Surekli
                ? $"Aşıklar mertek aralığına göre kesilmez; stok boyunda uç uca tam dayanımlı küt kaynakla eklenerek mertekler, kırım ve dere elemanları üzerinde sürekli kiriş olarak çalışır. {su.Sayi} aşık hattının her biri kestiği elemanların gerçek konumlarında mesnetli ({su.NMin}–{su.NMax} açıklık, uçlarda konsol) sürekli kiriş olarak çözülmüş; birim yayılı yük (w = 1 kN/m) için en elverişsiz katsayılar alınmıştır: M = {N(su.M, 3)}·w, V = {N(su.V, 3)}·w, R = {N(su.R, 3)}·w, δ = {N(su.D * 1e3, 4)}·w/EI (en büyük açıklık L = {N(geo.AsikAciklik, 3)} m; basit kirişte wL²/8 = {N(geo.AsikAciklik * geo.AsikAciklik / 8, 3)}·w). Merteklere gelen en büyük aşık tepkisi, mertek aralığıyla hesaplanan basit kiriş tepkisinin {N(su.RKat, 2)} katı olduğundan iç merteğe gelen aşık yükleri bu oranla büyütülmüştür."
                : $"Aşık mertekler arasında basit mesnetli alınmıştır (L = {N(geo.AsikAciklik, 3)} m).", 10);
            p.Deger("Güçlü eksen eğilme dayanımı", "φMnx =", N(h.Asik.D["phiMnx"], 3), "kN·m", $"φb = 0,90 · {d.SinifX}");
            p.Deger("Zayıf eksen eğilme dayanımı", "φMny =", N(h.Asik.D["phiMny"], 3), "kN·m", $"φb = 0,90 · {d.SinifY}");
            p.Deger("Kesme dayanımı (Aw = 2ht)", "φVn =", N(h.Asik.D["phiVn"], 2), "kN", "φv = 0,90");
            foreach (var e in new[] { h.Asik, h.AsikKenar, h.AsikSacak })
            {
                p.Yer(170);
                p.Baslik(e.Ad, 11, true);
                p.Deger("Yük genişliği (eğik)", "b =", N(e.D["b"], 3), "m", $"cp,net = +{N(e.D["cpMax"], 2)} / {N(e.D["cpMin"], 2)}");
                p.Deger("Yükler (yüzeye dik / eğim boyunca)", "wn/wt =", $"{N(e.D["wn"], 3)} / {N(e.D["wt"], 3)}", "kN/m", $"Mx = {N(e.D["Mx"], 3)} · My = {N(e.D["My"], 3)} kN·m");
                p.Deger(h.AsikSur.Surekli ? "Servis sehimi (sürekli kiriş, cD·w/EI)" : "Servis sehimi (5wL⁴/384EI)", "δ =", N(e.D["f"], 2), "mm", $"wS = {N(e.D["wS"], 3)} kN/m ≤ L/200 = {N(e.D["L"] * 5, 1)} mm");
                Kontroller(p, e);
            }
        }

        // ------------------------------------------------------------------ 7
        private static void Mertek(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            var geo = h.Geo;
            p.Yer(320);
            p.Baslik("7. MERTEK TAHKİKİ");
            p.Paragraf($"Mertek {geo.MertekP.Ad} tek parça (stok boyu ekleri tam dayanımlı küt kaynak) olduğundan dikmeler üzerinde sürekli kiriş olarak hesaplanmıştır: en büyük eğik açıklık L = {N(h.Mertek.D["L"], 3)} m, saçakta e = {N(h.Mertek.D["e"], 2)} m konsol. Moment, kesme, sehim ve dikme tepkileri tekil aşık yükleri ve öz ağırlıkla sonlu eleman (kiriş) çözümünden alınmıştır. Merteğe yük yalnızca aşıklardan gelir: her aşığın mesnet tepkisi P = (aşık yükü) × (aşığın eğik yük genişliği) × (merteğin yük genişliği b){(h.AsikSur.RKat > 1.001 ? $" × {N(h.AsikSur.RKat, 2)} (hesaba esas merteği kesen sürekli aşıkların bu mertekteki mesnet tepkisi / basit kiriş tepkisi, yalnız iç mertekte)" : "")} aşığın gerçek konumunda tekil yük olarak uygulanmış; moment, kesme ve kolon tepkileri bu tekil yükler ve mertek öz ağırlığı ile hesaplanmıştır. Tekil yüklerin eğim boyunca bileşenleri eksenel kuvvet oluşturur. Basınç başlığı aşıklarla {N(geo.AsikAraligiEgik * 100, 1)} cm aralıkla tutulmuştur." +
                       (geo.KritikUstMahya ? " Mertek üst ucu mahya kirişine ve mahya dikmesine oturmaktadır." : ""));
            p.Deger("Mertek başına aşık sayısı (bir yüz)", "n =", N(h.Mertek.D["nAsik"], 0), "adet", $"aşık aralığı (eğik) {N(geo.AsikAraligiEgik * 100, 1)} cm");
            p.Deger("Eksenel basınç dayanımı", "φPn =", N(h.Mertek.D["phiPn"], 2), "kN", $"KL/r = {N(h.Mertek.D["KLr"], 1)} · Fcr = {N(h.Mertek.D["Fcr"], 1)} N/mm²");
            p.Deger("Eğilme dayanımı", "φMnx =", N(h.Mertek.D["phiMnx"], 3), "kN·m", h.DM.SinifX);
            p.Deger("Kesme dayanımı", "φVn =", N(h.Mertek.D["phiVn"], 2), "kN");
            foreach (var e in new[] { h.Mertek, h.MertekKenar })
            {
                p.Yer(170);
                p.Baslik(e.Ad, 11, true);
                p.Deger("Yük genişliği", "b =", N(e.D["b"], 3), "m", $"cp,net = +{N(e.D["cpMax"], 2)} / {N(e.D["cpMin"], 2)}");
                p.Deger("En büyük aşık tepkisi / moment / eksenel", "Pmax =", N(e.D["Pmax"], 3), "kN", $"M = {N(e.D["M"], 3)} kN·m · N = {N(e.D["N"], 2)} kN");
                p.Deger("Etkileşim (Pr/Pc ≥ 0,2: Pr/Pc + 8/9·Mr/Mc; aksi: Pr/2Pc + Mr/Mc)", "", "", "", null, false, 175, 300, 345, 10);
                p.Deger("Servis sehimi (sürekli kiriş)", "δ =", N(e.D["f"], 2), "mm", $"≤ L/200 = {N(e.D["L"] * 5, 1)} mm");
                Kontroller(p, e);
            }
        }

        private static void Kirim(PdfYazici p, CatiHesap h)
        {
            var e = h.Kirim; var geo = h.Geo;
            p.Yer(220);
            p.Baslik("7.1. KIRIM, DERE MERTEĞİ VE MAHYA KİRİŞİ", 11);
            p.Paragraf($"Kırım (eğik mahya), dere ve mahya boyunca mertek kesitinde ({geo.MertekP.Ad}) kirişler düzenlenmiştir" + (geo.KirimVar ? "" : " (bu çatıda yalnız mahya kirişi vardır)") + $". Bu kirişler dikmeler arasında basit mesnetli kabul edilmiştir (güvenli taraf); mertekler dikme üzerindeki düğümlerde birleştiğinden kirişe yalnız iki yandaki aşık uçlarının yükü gelir. " +
                "Kırım / derede dikmeler arası açıklık bir ızgara gözünün köşegenidir; iki yandaki üçgen gözlerde aşıklar bir uçta kırıma, öbür uçta merteğe oturduğundan her üçgenin yükünün yarısı kırıma gelir: A = ax·ay/2 ≤ Lp²/4. " +
                "Mahya kirişi en üst aşık gibi çalışır: iki yanda yarım aşık aralığı şerit, A = L·a_aşık. İki durumdan elverişsiz olanı rapor edilmiştir. Rüzgarda saçak/kırım şeridi katsayısı (bölge B) kullanılmıştır.");
            p.Deger(e.D["Mahya"] > 0 ? "Mahya kirişi açıklığı" : "Kırım açıklığı (plan / eğik)", "L =", e.D["Mahya"] > 0 ? N(e.D["L"], 3) : $"{N(e.D["Lp"], 3)} / {N(e.D["L"], 3)}", "m",
                $"yük alanı A = {N(e.D["A"], 2)} m² · kullanım kırım %{N(e.D.GetValueOrDefault("KirimOran") * 100, 0)}" + (e.D.ContainsKey("MahyaOran") ? $", mahya %{N(e.D["MahyaOran"] * 100, 0)}" : ""));
            p.Deger("Tasarım yayılı yükü", "w =", N(e.D["w"], 3), "kN/m", $"M = wL²/8 = {N(e.D["M"], 3)} kN·m");
            Kontroller(p, e);
            CerceveRapor(p, h);
        }

        // ------------------------------------------------------------------ 8
        private static void Kolon(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            var geo = h.Geo; var k = h.Kolon;
            p.Yer(360);
            p.Baslik("8. KOLON TAHKİKİ");
            p.Paragraf((h.Mafsalli
                ? $"Mertekler saçakta döşemeye oturduğundan çatı, mertek ve dikmelerden oluşan üçgen sistem olarak çalışır: yatay yükler (rüzgar) merteklerin eksenel kuvvetiyle saçak mesnetlerine iner; dikme {geo.KolonP.Ad} iki ucu mafsallı basınç çubuğudur (K = 1,0) ve en uzun dikme boyu h = {N(k.D["h"], 3)} m ile tahkik edilmiştir. Yatay kuvvetin tamamı güvenli tarafta ayrıca ankraj kesmesine de uygulanmıştır."
                : $"Dikme {geo.KolonP.Ad}, taban levhasıyla ankastre bağlı konsol olarak (K = 2,1) en uzun boy h = {N(k.D["h"], 3)} m ile tahkik edilmiştir.") + $" Kolon yükleri, iç ve kenar merteklerin bu kolona aktardığı en büyük mesnet tepkileridir (yük durumu bazında, sürekli mertek çözümünden; iç mesnet tepki artışı bu tepkilerde yer alır). Rüzgarın yatay bileşeni mertek tepkilerinin yatay bileşeni ve yüzey sürtünmesinden (cfr = 0,04) oluşur. Rüzgar iki doğrultudan da etkiyebileceğinden zayıf eksen dayanımı kullanılmıştır. İkinci mertebe etkisi B1 = 1/(1 − Pr/Pe) ile alınmıştır.");
            p.Deger("Kolona yük aktaran alan (izdüşüm, ×1,25)", "A =", N(k.D["A"], 3), "m²");
            p.Deger("Mertek tepkisi: ölü yük (+ kolon)", "G =", N(k.D["Gk"], 3), "kN");
            p.Deger("Mertek tepkisi: kar / hareketli", "S =", N(k.D["Sk"], 3), "kN");
            p.Deger("Mertek tepkisi: rüzgar (basınç / emme)", "Wv =", $"{N(k.D["Wv"], 2)} / {N(k.D["WvEmme"], 2)}", "kN");
            p.Deger("Rüzgar yatay (çatı + sürtünme)", "Wh =", $"{N(k.D["Wh"], 3)} / {N(k.D["WhEmme"], 3)}", "kN", $"kolona doğrudan: {N(k.D["Wkendi"], 3)} kN (cf = 2,0)");
            p.Deger("Rüzgar taban momenti", "Mw =", $"{N(k.D["Mw"], 3)} / {N(k.D["MwEmme"], 3)}", "kN·m");
            p.Deger("Basınç dayanımı", "φPn =", N(k.D["phiPn"], 2), "kN", $"KL/r = {N(k.D["KLr"], 1)} · Fcr = {N(k.D["Fcr"], 1)} N/mm² · Q = {N(k.D["Q"], 2)}");
            p.Deger("Çekme dayanımı", "φTn =", N(k.D["phiTn"], 2), "kN");
            p.Deger("Eğilme dayanımı (zayıf eksen)", "φMn =", N(k.D["phiMn"], 3), "kN·m", $"Pe = {N(k.D["Pe"], 1)} kN");
            p.Yer(160);
            p.Paragraf("Kombinasyonlara göre kolon taban kuvvetleri (N: + basınç; M: B1 ile büyütülmüş):", 10, true, yasla: false);
            p.Tablo(new[] { "Komb.", "Tanım", "N (kN)", "V (kN)", "M (kN·m)" },
                h.KolonKuvvetleri.Select(x => new[] { x.K.Ad, x.K.Metin, N(x.N, 2), N(x.V, 2), N(x.M, 3) }).ToList(),
                new[] { 45.0, 220, 70, 70, 80 }, (r, c) => h.KolonKuvvetleri[r].K.Ad == k.Kontroller[1].Kombinasyon, 9);
            Kontroller(p, k);
            if (h.Capraz is { } cz)
            {
                p.Yer(260);
                p.Baslik("8.1. ÇAPRAZ TAHKİKİ", 11);
                p.Paragraf($"Seçilen dikme hatlarında komşu dikmeler arasına {h.Geo.CaprazP.Ad} {(cz.D["Tekli"] > 0 ? "tekli" : "X")} çaprazlar konmuştur ({N(cz.D["n"], 0)} göz). Her doğrultuda çatının yatay rüzgar kuvveti H = q·(1,0·A_silüet + 0,04·A_çatı) + dikmelere gelen rüzgarın yarısı, o doğrultudaki çapraz gözlerine eşit dağıtılmıştır. " +
                    (cz.D["Tekli"] > 0 ? "Her gözde tek çubuk (kısa dikmenin ayağından uzun dikmenin tepesine) vardır; rüzgar iki yönden etkiyebileceğinden çubuk hem çekmede hem basınçta göz kuvvetinin tamamını alır, basınç burkulma boyu çubuk boyudur. "
                                     : "X çaprazda güvenli tarafta çekme çubuğu göz kuvvetinin tamamını, basınç çubuğu yarısını alır; çubuklar kesişimde kaynaklı olduğundan basınç burkulma boyu d/2 alınmıştır. ") +
                    (h.CaprazTutulu ? "İki doğrultuda da çapraz bulunduğundan yatay yükler çaprazlarla döşemeye iner: dikmeler tutulu (K = 1,0) çalışır, çapraz kuvvetinin düşey bileşeni dikme eksenel kuvvetine, göz kesmesi ankraj kesmesine eklenmiştir."
                                    : "Çapraz yalnız bir doğrultuda olduğundan dikmeler öbür doğrultuda konsol çalışır; dikme hesabı konsol kabulüyle yapılmıştır."));
                p.Deger("Yatay rüzgar kuvveti x / y", "H =", $"{N(cz.D["Hx"], 1)} / {N(cz.D["Hy"], 1)}", "kN", $"çapraz gözü x / y: {N(cz.D["nx"], 0)} / {N(cz.D["ny"], 0)}");
                p.Deger("Göz yatay kuvveti (birim rüzgar)", "V =", N(cz.D["V"], 3), "kN");
                p.Deger("Çapraz çubuk kuvveti", "F = V·d/L =", N(cz.D["F"], 3), "kN", $"en uzun çubuk d = {N(cz.D["d"], 2)} m");
                p.Deger("Dikmeye düşey bileşen", "Fv = V·h/L =", N(cz.D["Fv"], 3), "kN");
                p.Deger("Basınç / çekme dayanımı", "φPn / φTn =", $"{N(cz.D["phiPn"], 2)} / {N(cz.D["phiTn"], 2)}", "kN", $"KL/r = {N(cz.D["KLr"], 1)}");
                Kontroller(p, cz);
            }
        }

        private static void CerceveRapor(PdfYazici p, CatiHesap h)
        {
            if (h.Cerceve is not { } cr) return;
            p.Yer(200);
            p.Baslik("7.2. BACA / DELİK ÇERÇEVESİ", 11);
            p.Paragraf($"Çatıyı kesen {N(cr.D["n"], 0)} baca / hacim çevresinde çatı {N(cr.D["pay"] * 100, 0)} cm pay bırakılarak açılmıştır. Açıklıktaki aşık ve mertekler kesilir; " +
                "kesilen aşık uçları açıklığın iki yanındaki yan çerçevelere bağlanır: bacada aşık profili (komşu sağlam aşıklara oturan basit kiriş), çatıyı kesen hacimde mertek profili (açıklık köşelerinin 10 cm dışındaki dikmelere oturan basit kiriş); alt ve üst kenarda kenar aşığı bulunur. " +
                "Çatı döşemeye oturduğundan kesilen merteklerin uçlarına, açıklığın 10 cm dışında dikme konur. Yan çerçeve yükü: kesilen aşıkların uç tepkileri, yük genişliği aşık açıklığının yarısı.");
            if (cr.D.ContainsKey("Myan")) p.Deger("Yan çerçeve yayılı yük", "w =", N(cr.D["wYan"], 3), "kN/m", $"L = {N(cr.D["Lyan"], 2)} m");
            if (cr.D.ContainsKey("Mboy")) p.Deger("Hacim yan çerçevesi yayılı yük", "w =", N(cr.D["P"], 3), "kN/m", $"L = {N(cr.D["Lboy"], 2)} m");
            Kontroller(p, cr);
        }

        // ------------------------------------------------------------------ 9
        private static void Ayak(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            var a = h.Ankraj; var w = h.Kaynak; var geo = h.Geo;
            p.Yer(360);
            p.Baslik("9. KOLON AYAĞI, ANKRAJ VE KAYNAK TAHKİKLERİ");
            p.Paragraf($"Taban levhası P1 #{g.TabanLevhaB:0}x{g.TabanLevhaT:0}-{g.TabanLevhaB:0} ({h.Celik.Ad}), 4 adet M{g.AnkrajCapi:0} {g.AnkrajSinifi} {(g.KimyasalAnkraj ? "kimyasal" : "döküm içi")} ankraj, ankraj aralığı {g.AnkrajAraligi:0} mm, etkin gömme derinliği hef = {g.AnkrajDerinligi:0} mm. Moment, ankraj sıraları arasındaki kuvvet çiftiyle (z = {g.AnkrajAraligi:0} mm, güvenli tarafta) karşılanmıştır.");
            p.Baslik("Ankraj ve beton", 11, true);
            p.Deger("Ankraj kesit alanı", "Ab =", N(a.D["Ab"], 1), "mm²", $"Fnt = 0,75·Fub = {N(a.D["Fnt"], 0)} · Fnv = 0,45·Fub = {N(a.D["Fnv"], 0)} N/mm²");
            p.Deger("Ankraj başına en büyük çekme / kesme", "T / V =", $"{N(a.D["T"], 2)} / {N(a.D["Vb"], 2)}", "kN", "φ = 0,75");
            p.Deger("Tek ankraj beton koni dayanımı (kc√fck·hef^1,5)", "Nb =", N(a.D["Nb"], 2), "kN", $"kc = {N(a.D["kc"], 0)} · ψc,N = 1,0 (çatlamış)");
            p.Deger("Grup koni alanı oranı", "ANc/ANco =", N(a.D["ANc"] / a.D["ANco"], 3), "", $"Ncb (4 ankraj) = {N(a.D["Ncb4"], 2)} kN · φ = 0,65");
            p.Deger("Beton basıncı (N/A + 6M/B³)", "σ =", N(a.D["sig"], 2), "N/mm²", $"≤ φc·0,85·fck = {N(a.D["fpMax"], 2)} N/mm²");
            p.Deger("Levha: ankraj – kolon yüzü / basınç konsolu", "e / m =", $"{N(a.D["e"], 0)} / {N(a.D["m"], 0)}", "mm", $"φMp = 0,9·Fy·B·t²/4 = {N(a.D["phiMpl"], 3)} kN·m");
            Kontroller(p, a);
            p.Yer(200);
            p.Baslik("Kaynaklar", 11, true);
            p.Paragraf($"Köşe kaynağı boğaz kalınlığı a = {g.KaynakA:0} mm, kaynak dayanımı φ·0,6·FEXX = 0,75·0,6·420 = {N(w.D["fw"], 0)} N/mm². Kolon çevre kaynağı Lw = {N(w.D["Lw"], 0)} mm, kaynak hattı mukavemet momenti Sw = H·B + B²/3 = {N(w.D["Sw"], 0)} mm². Aşık – mertek kaynağında en büyük mesnet tepkisi R = {N(w.D["RAsik"], 2)} kN, aşığın iki yan yüzünde Lw = {N(w.D["LwA"], 0)} mm.");
            Kontroller(p, w);
        }

        // ------------------------------------------------------------------ 10
        private static void Metraj(PdfYazici p, CatiHesap h, Pafta pafta)
        {
            p.Yer(260);
            p.Baslik("10. ÇELİK METRAJI");
            double top = 0;
            var sat = new List<string[]>();
            foreach (var (poz, tanim, adet, boy, kg) in pafta.Metraj)
            {
                double t = boy > 0 ? adet * boy * kg : adet * kg;
                top += t;
                sat.Add(new[] { poz, tanim, adet.ToString(), boy > 0 ? N(boy, 2) : "-", kg > 0 ? N(kg, 2) : "-", kg > 0 ? N(t, 1) : "-" });
            }
            sat.Add(new[] { "", "TOPLAM (kaynak ve fire hariç)", "", "", "", N(top, 0) });
            p.Tablo(new[] { "Poz", "Tanım", "Adet", "Boy (m)", "kg/m · kg/ad", "Ağırlık (kg)" }, sat, new[] { 35.0, 225, 45, 60, 70, 75 }, (r, c) => r == sat.Count - 1 && c == 5, 9);
            p.Paragraf($"Birim alan çelik ağırlığı ≈ {N(top / h.Geo.CatiAlaniYatay, 1)} kg/m² (izdüşüm alanı {N(h.Geo.CatiAlaniYatay, 2)} m²).", 10, italik: true);
            p.Yer(200);
            p.Baslik("10.1. BOYA METRAJI (PROFİL YÜZEY ALANLARI)", 11);
            p.Paragraf("Kutu profillerde birim boy yüzeyi köşe yarıçaplı çevreden hesaplanmıştır: dış çevre = 2(H + B) − (8 − 2π)·Ro, iç çevre = 2(H + B − 4t) − (8 − 2π)·Ri. Dış yüzey yalnız dış boyamayı, iç + dış yüzey iç yüzü de boyanan (daldırma / galvaniz) durumu verir; levhalarda iki yüz ve kenarlar alınmıştır.", 9.5, italik: true);
            var bs = pafta.Boya.Select(b => new[] { b.Poz, b.Tanim, b.Boy > 0 ? N(b.Boy, 1) : "-", b.Boy > 0 ? $"{N(b.DisC, 3)} / {N(b.IcC, 3)}" : "-", N(b.Dis, 1), N(b.IcDis, 1) }).ToList();
            bs.Add(new[] { "", "TOPLAM", "", "", N(pafta.Boya.Sum(b => b.Dis), 1), N(pafta.Boya.Sum(b => b.IcDis), 1) });
            p.Tablo(new[] { "Poz", "Tanım", "Toplam boy (m)", "Çevre dış / iç (m²/m)", "Dış yüzey (m²)", "İç + dış (m²)" }, bs, new[] { 35.0, 190, 60, 85, 70, 70 }, (r, c) => r == bs.Count - 1 && c >= 4, 9);
            if (pafta.Oluk.Count > 0)
            {
                p.Yer(160);
                p.Baslik("10.2. SAC OLUK METRAJI", 11);
                p.Paragraf("Oluk galvaniz sacdan, ilk aşık üstündeki flanştan 8 cm düzeltme şapı (su yalıtımlı, inişlere eğimli) üstüne iner; parapet tarafında parapet iç yüzünde aşık üstü kotunun 10 cm üstüne kadar çıkar (parapet sarılmaz; dübel + mastik). Sac kalınlığı açınıma göre seçilmiştir (≤500 mm 0,50; ≤800 mm 0,60; ≤1200 mm 0,70; üstü 0,80 mm). Bu kalemler çelik metraj toplamına katılmamıştır.", 9.5, italik: true);
                var os = pafta.Oluk.Select(o => new[] { o.Poz, o.Tanim, N(o.Miktar, o.Birim == "adet" ? 0 : 1), o.Birim, o.Kg > 0 ? N(o.Kg, 0) : "-" }).ToList();
                p.Tablo(new[] { "Poz", "Tanım", "Miktar", "Birim", "Ağırlık (kg)" }, os, new[] { 35.0, 270, 70, 50, 85 }, (r, c) => false, 9);
            }
        }

        // ------------------------------------------------------------------ 11
        private static void Sonuc(PdfYazici p, CatiGirdi g, CatiHesap h)
        {
            p.Yer(300);
            p.Baslik("11. DEĞERLENDİRME VE SONUÇ");
            double oA = new[] { h.Asik, h.AsikKenar, h.AsikSacak }.Max(e => e.Oran), oM = Math.Max(h.Mertek.Oran, h.MertekKenar.Oran);
            p.Kutucuklar(new (string, string, XColor?)[]
            {
                (Yuzde(oA), $"Aşık {h.Geo.AsikP.Ad}", Renk.Uygun),
                (Yuzde(oM), $"Mertek {h.Geo.MertekP.Ad}", Renk.Uygun),
                (Yuzde(h.Kolon.Oran), $"Kolon {h.Geo.KolonP.Ad}", Renk.Uygun),
                (Yuzde(Math.Max(h.Ankraj.Oran, h.Kaynak.Oran)), "Kolon ayağı / kaynak", Renk.Uygun),
            });
            p.Tablo(new[] { "Eleman", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.Tumu.Select(e => new[] { e.Ad, e.Belirleyici?.Ad ?? "", Yuzde(e.Oran), e.Yeterli ? "YETERLİ" : "YETERSİZ" }).ToList(),
                new[] { 170.0, 215, 50, 70 }, (r, c) => c == 3 && !h.Tumu.ElementAt(r).Yeterli, 8.8);
            p.Bosluk(4);
            string yer = $"{Up(g.Il)} ili, {Up(g.Ilce)} ilçesi {Up(g.Mahalle)} Mahallesi" + (string.IsNullOrWhiteSpace(g.Ada) ? "" : $" {g.Ada} ada {Bos(g.Parsel, "-")} parselde");
            p.Paragraf($"{yer} bulunan yapının çatısına yapılacak çelik çatı için hazırlanan bu raporda, yapı ve parsel bilgileri ile çatı planı mimari projeden alınmış; kaplama yükü, aşık aralığı, kolon ve mertek aralıkları ile kesitler proje müellifinin belirlediği şekilde kullanılmıştır. Tüm tahkikler ÇYTHYE 2016 YDKT esaslarına göre en elverişsiz yükleme durumları için yapılmıştır.");
            p.Paragraf("Yapılan hesaplar sonucunda aşık, mertek, kolon, kolon ayağı (taban levhası, ankraj, beton) ve kaynak bağlantılarının gelen yükleri güvenle taşıdığı görülmüştür. Mevcut betonarme döşemenin bu yükleri taşıyabildiği ve ankraj bölgesinde yeterli kalınlık ile kenar mesafesi bulunduğu uygulamadan önce yerinde kontrol edilmelidir.", kalin: true);
            p.Yer(110);
            p.Bosluk(30);
            p.SeritAcik = false;
            p.Sutunlar(11, true, (300, "HAZIRLAYAN"));
            if (!string.IsNullOrWhiteSpace(g.HazirlayanMuhendis)) p.Sutunlar(10.5, false, (300, g.HazirlayanMuhendis));
            p.Paragraf(Bos(g.Hazirlayan, ""), 9.5, girinti: 300, yasla: false);
            p.Sutunlar(10.5, false, (300, DateTime.Now.ToString("dd.MM.yyyy", Tr)));
            p.SeritAcik = true;
        }

        // ------------------------------------------------------------------ ek: pafta
        private static void Ek(PdfYazici p, Pafta pafta, CatiGirdi g)
        {
            // çizim paftası rapora eklenmez (DWG olarak ayrıca teslim); kullanıcı ekleri EK-1'den başlar
            foreach (var e in (g.EkPdfler ?? new()).Where(File.Exists).Select((y, i) => (y, i)))
            {
                try { p.EkGom($"EK-{e.i + 1}  {Path.GetFileNameWithoutExtension(e.y).ToUpper(Tr)}", e.y, 0, 0); }
                catch (Exception ex) { p.YeniSayfa(); p.Paragraf($"EK-{e.i + 1} eklenemedi: {ex.Message}", italik: true); }
            }
        }

        /// <summary>4.3 rüzgar yükü — TS EN 1991-1-4: qp(z) adımları ve kapalı çatı / sundurma katsayıları.</summary>
        private static void RuzgarEn(PdfYazici p, CatiHesap h)
        {
            static string Is(double x, int d) => (x >= 0 ? "+" : "") + N(x, d);
            var e = h.En; var ar = EnRuzgar.Araziler[EnRuzgar.AraziIndeks(e.Kategori)];
            p.Paragraf("Rüzgar yükü TS EN 1991-1-4'e göre hesaplanmıştır. Esas rüzgar hızı vb = cdir·cseason·vb,0 (cdir = cseason = 1), ortalama hız vm(z) = cr(z)·co(z)·vb (co = 1, düz arazi), " +
                "türbülans şiddeti Iv(z) = 1 / ln(z/z0) ve tepe hız basıncı qp(z) = [1 + 7·Iv(z)]·½·ρ·vm²(z) (ρ = 1,25 kg/m³). Referans yükseklik ze çelik çatının zeminden en üst kotudur.");
            p.Paragraf($"Temel rüzgar hızı vb,0 yapı yerine göre Millî Ek / il değerinden kontrol edilmelidir. Arazi kategorisi {e.Kategori}: {ar.Aciklama} (TS EN 1991-1-4 Tablo 4.1).", 9.5, italik: true);
            p.Deger("Temel rüzgar hızı", "vb,0 =", N(e.Vb, 1), "m/s");
            p.Deger($"Arazi kategorisi {e.Kategori}", "z0 =", N(e.Z0, 3), "m", $"zmin = {N(ar.Zmin, 0)} m");
            p.Deger("Referans yükseklik (çatı en üst kotu)", "ze =", N(e.Z, 2), "m", e.Ze > e.Z + 1e-9 ? $"zmin alındı: {N(e.Ze, 2)} m" : null);
            p.Deger("Arazi katsayısı kr = 0,19·(z0/0,05)^0,07", "kr =", N(e.Kr, 4), "");
            p.Deger("Pürüzlülük katsayısı cr = kr·ln(ze/z0)", "cr =", N(e.Cr, 4), "");
            p.Deger("Ortalama rüzgar hızı vm = cr·vb", "vm =", N(e.Vm, 2), "m/s");
            p.Deger("Türbülans şiddeti Iv = 1/ln(ze/z0)", "Iv =", N(e.Iv, 4), "");
            p.Deger("Tepe hız basıncı qp = (1 + 7Iv)·½ρvm²", "qp =", N(e.Qp, 3), "kN/m²", $"ce = qp/qb = {N(e.Ce, 3)}", true);
            if (h.Mafsalli)
            {
                p.Paragraf($"Çatı, döşemeye oturan ve kaplamayla kapatılan eğik çatı olduğundan kapalı yapı çatısı dış basınç katsayıları ({h.CpeTablo}, cpe,10) kullanılmıştır; rüzgar iki doğrultudan da (θ = 0° ve 90°) esebileceğinden " +
                    "her bölge için en elverişsiz değerler alınmıştır. Çatı arası açıklıkları bilinmediğinden iç basınç cpi = +0,2 ve −0,3 (TS EN 1991-1-4 7.2.9 not 2) ile net katsayı cp,net = cpe − cpi bulunmuştur: aşağı yönlü durumda cpi = −0,3, yukarı yönlü durumda cpi = +0,2.");
                var t = new List<string[]>
                {
                    new[] { "A — iç alan (H, I" + (h.Geo.Kirma ? ", M, N" : "") + ")", $"{N(h.CpeA.Min, 2)} / {Is(h.CpeA.Max, 2)}", $"{Is(h.CpA.Max, 2)} / {N(h.CpA.Min, 2)}", $"{Is(h.CpA.Max * h.Q, 3)} / {N(h.CpA.Min * h.Q, 3)}" },
                    new[] { "B — saçak / mahya şeridi (F, G, J)", $"{N(h.CpeB.Min, 2)} / {Is(h.CpeB.Max, 2)}", $"{Is(h.CpB.Max, 2)} / {N(h.CpB.Min, 2)}", $"{Is(h.CpB.Max * h.Q, 3)} / {N(h.CpB.Min * h.Q, 3)}" },
                    new[] { "C — yan kenar / kırım şeridi (" + (h.Geo.Kirma ? "K, L" : "θ=90° F, G") + ")", $"{N(h.CpeC.Min, 2)} / {Is(h.CpeC.Max, 2)}", $"{Is(h.CpC.Max, 2)} / {N(h.CpC.Min, 2)}", $"{Is(h.CpC.Max * h.Q, 3)} / {N(h.CpC.Min * h.Q, 3)}" },
                };
                p.Paragraf($"Eğim α = {N(h.AlfaDerece, 2)}° için (tablo eğimleri arasında doğrusal ara değer):", 10, true, yasla: false);
                p.Tablo(new[] { "Bölge", "cpe,10 (en küçük / en büyük)", "cp,net (aşağı / yukarı)", "w = qp·cp,net (kN/m²)" }, t, new[] { 165.0, 110, 105, 110 }, null, 9.5);
                p.Paragraf("Aşıklar iç bölgede A, kenar açıklıkta A–C ağırlıklı, saçak/mahya aşığı B; iç mertekler A, kenar mertekler C; kolon ve ankrajlar yük alanında A katsayısıyla tahkik edilmiştir. Artı değer aşağı (basınç), eksi değer yukarı (emme) etkidir. " +
                    "Yük alanı 10 m²'den küçük elemanlarda (kaplama bağlantısı, aşık uç bölgeleri) cpe,1 değerleri daha elverişsiz olabilir; kaplama ve bağlantı seçimi üretici tablolarıyla ayrıca kontrol edilmelidir. Rüzgarın eğim doğrultusundaki sürtünme kuvveti için cfr = 0,04 (oluklu kaplama) alınmıştır.", 9.5, italik: true);
            }
            else
            {
                p.Paragraf("Çatı dikmeler üzerinde yükseltilmiş, altı açık sundurma tipinde olduğundan rüzgar üst ve alt yüzeylere birlikte etkir; net basınç katsayıları TS EN 1991-1-4 Tablo 7.6'dan (altı boş, φ = 0) alınmıştır.");
                p.Deger("Bölge A / B / C cp,net (aşağı / yukarı)", "", $"{Is(h.CpA.Max, 2)}/{N(h.CpA.Min, 2)}  ·  {Is(h.CpB.Max, 2)}/{N(h.CpB.Min, 2)}  ·  {Is(h.CpC.Max, 2)}/{N(h.CpC.Min, 2)}", "", $"α = {N(h.AlfaDerece, 2)}°");
            }
        }
    }
}
