using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikParapet
{
    /// <summary>Çelik parapet statik hesap raporu (PDF); diğer çelik programlarının raporlarıyla aynı görünüm.</summary>
    public static class ParapetRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Kot(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Tr);

        private static string ProjeAdi(ParapetGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add($"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.ParapetAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(ParapetHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz kontrol var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Kesitleri değiştirin ya da \"Yeterli Kesitleri Öner\"i kullanın; yetersiz kontrol içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Çelik parapet dikme ve kuşakları   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = Bos(g.Blok, ""),
            };
            p.Belge.Info.Title = $"Çelik Parapet Statik Hesap Raporu {g.ParapetAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;
            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(560);
            Konu(p, h);
            Sistem(p, h, pafta);
            Yukler(p, h);
            Kombinasyonlar(p, h);
            Elemanlar(p, h);
            Taban(p, h);
            BabaYukleri(p, h);
            Metraj(p, pafta);
            Sonuc(p, h);
            p.Kaydet(yol);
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
                while (f.Size > 6.5 && G.MeasureString(d, f).Width > w * 0.60 - 3 * mm) f = PdfYazici.P(f.Size - 0.3, true);
                p.Metin(d, f, Renk.Koyu, x + w * 0.40, yy, w * 0.60 - 3 * mm);
                yy += sh;
                G.DrawLine(new XPen(Renk.Cizgi, 0.5), x + 3 * mm, yy - 1.4 * mm, x + w - 3 * mm, yy - 1.4 * mm);
            }
            return h;
        }

        private static void Kapak(PdfYazici p, ParapetHesap h, ParapetPafta pafta)
        {
            var g = h.G;
            p.YeniSayfa(false);
            var G = p.Gfx; double En = p.Sayfa.Width.Point, K = PdfYazici.Sol, gen = En - 2 * K, mm = PdfYazici.Mm;
            G.DrawRectangle(Renk.F(Renk.Lacivert), 0, 0, En, 6 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoMavi), 0, 6 * mm, En * 0.62, 1.2 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoYesil), En * 0.62, 6 * mm, En * 0.38, 1.2 * mm);
            var logo = Logo.Al();
            if (logo != null) { double lh = 15 * mm, lw = lh * logo.PixelWidth / logo.PixelHeight; G.DrawImage(logo, K, 18 * mm, lw, lh); p.Metin("MÜHENDİSLİK HİZMETLERİ", PdfYazici.P(10), XColor.FromArgb(70, 70, 70), K + 1, 34 * mm); }
            double y = 54 * mm;
            G.DrawRectangle(Renk.F(Renk.Turuncu), K, y + 1.5 * mm, 1.8 * mm, 23 * mm);
            p.Metin("ÇELİK PARAPET DİKME VE KUŞAKLARI", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(12, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"ÇYTHYE 2016 (YDKT)   ·   TS EN 1991-1-4   ·   TBDY 2018   ·   ACI 318-19 Böl. 17   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;
            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "GEOMETRİ", K, y, sw, new[]
            {
                ("Parapet hattı", $"{N(h.HatL)} m, {h.A.Hat.Parcalar.Count(q => q.Yay)} yay"),
                ("Baba / dikme", $"{h.Dikmeler.Count} adet, {N(h.BabaGen * 100, 0)}×{N(h.BabaBoy * 100, 0)} cm"),
                ("Kotlar", $"{Kot(h.DosemeKot)} / üst {Kot(h.UstKot)}"),
                ("Parapet yüksekliği", $"{N(h.Hp)} m (çelik {N(h.Hd)} m)"),
                ("Kaplama", h.KapD.Ad.Split(',')[0]),
            });
            double h2 = Kart(p, "TAŞIYICI SİSTEM", K + sw + 6 * mm, y, sw, new[]
            {
                ("Dikme", h.Dk.Gorunen),
                ("Kuşak", $"{h.Kusaklar.Count} sıra × 2 yüz {h.Kk.Gorunen}"),
                ("Dikme ayağı", h.Duzen.Tanim),
                ("Rüzgâr qp", $"{N(h.Qp, 3)} kN/m², cp ≤ {N(h.Dikmeler.Max(d => d.Cp))}"),
                ("Çelik ağırlığı", $"{N(pafta.CelikKg, 0)} kg ({h.Celik.Ad})"),
            });
            y += Math.Max(h1, h2) + 6 * mm;
            double h3 = Kart(p, "PROJE", K, y, gen, new[]
            {
                ("Yapı sahibi", Bos(Up(g.YapiSahibi))),
                ("Yer", string.IsNullOrWhiteSpace(g.Il) ? "—" : $"{Up(g.Il)} / {Up(g.Ilce)}   {(string.IsNullOrWhiteSpace(g.Ada) ? "" : $"{g.Ada} ada {g.Parsel} parsel")}"),
                ("Hazırlayan", $"{Bos(g.Hazirlayan)}{(string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : "  ·  " + g.HazirlayanMuhendis)}"),
            });
            y += h3 + 8 * mm;
            double kalan = p.Sayfa.Height.Point - y - 22 * mm;
            if (kalan > 60) CizimPdf.Ciz(G, new XRect(K, y, gen, kalan), pafta.Gorunusler["kesit"], 0.8);
        }

        private static void Konu(PdfYazici p, ParapetHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU, KAPSAMI VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu yapı")} çatısında {Kot(h.DosemeKot)} kotundaki döşeme üzerinde yer alan {N(h.HatL)} m uzunluğundaki parapetin çelik taşıyıcı sisteminin hesabını içerir. " +
                       $"Parapet hattı boyunca {N(h.BabaGen * 100, 0)}×{N(h.BabaBoy * 100, 0)} cm kesitli, {N(h.BabaH * 100, 0)} cm yüksekliğinde {h.Dikmeler.Count} betonarme baba vardır. Her babanın ortasına bir çelik dikme taban levhası ve ankrajla bağlanır; dikmelerin iki yan yüzünden geçen yatay çelik kuşaklar kaplamaları taşır.");
            p.Baslik("1.1. Kapsam", 11);
            foreach (var s in new[]
            {
                $"Kaplama tarafı: {h.KapD.Ad} (mekanik askılı). Arka yüz: {h.KapI.Ad}. Kaplamaların kendisi ve alt konstrüksiyonu (askı, ankraj, profil) kaplama firmasınca hesaplanacaktır; bu raporda yalnız ağırlık ve rüzgâr yükü olarak dikme ve kuşaklara etkitilmiştir.",
                "Hesaplanan elemanlar: kuşaklar (iki yüz), dikmeler, kuşak – dikme ve dikme – taban levhası kaynakları, taban levhası ve ankrajlar.",
                "Betonarme babaların ve döşemenin bu yükleri taşıması betonarme projesinde kontrol edilecektir; bunun için dikme taban kuvvetleri ve babada gerekli boyuna donatı Bölüm 7'de verilmiştir.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Baslik("1.2. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                "ÇYTHYE 2016 — Çelik Yapıların Tasarım, Hesap ve Yapımına Dair Esaslar (YDKT)",
                "TS EN 1991-1-4 — Rüzgâr etkileri (tepe hız basıncı 4.5; serbest duvar ve parapetler 7.4.1, Tablo 7.9)",
                "TS EN 1991-1-1 — Yapılar üzerindeki etkiler (korkuluk / parapet yatay çizgisel yükü, Tablo 6.12)",
                "TBDY 2018 — Bölüm 13, yapısal olmayan elemanlar için eşdeğer deprem yükleri",
                "ACI 318-19 Bölüm 17 — Betona ankraj (koni kopması, aderans, kenar kesme kopması, kaldıraçlı kopma)",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.3. Malzeme", 11);
            p.Deger("Yapı çeliği", h.Celik.Ad, N(h.Celik.Fy, 0), "MPa", $"Fu = {N(h.Celik.Fu, 0)} MPa, E = 200 000 MPa");
            p.Deger("Baba betonu", g.Beton, N(h.Fck, 0), "MPa", "ankrajda çatlamış beton kabulü");
            p.Deger("Ankraj saplaması", g.AnkrajSinifi, N(h.FubAnkraj, 0), "MPa", g.Kimyasal ? "kimyasal ankraj" : "döküm öncesi gömülü");
            if (g.Kimyasal) { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); p.Deger("Kimyasal harç aderans dayanımı", "τRk,cr", N(hr.Tau, 1), "MPa", hr.Ad); }
            p.Deger("Kaynak elektrodu", "E42", "420", "MPa", "köşe kaynağı, φ = 0,75, Fnw = 0,6·FEXX");
            var uyari = h.A.Uyarilar.Concat(h.Uyarilar).ToList();
            p.Baslik("1.4. Altlıktan okunan geometri", 11);
            foreach (var u in h.A.Okunanlar) p.Paragraf("•  " + u, 9.5, girinti: 6, yasla: false);
            foreach (var u in uyari) p.Paragraf("•  UYARI: " + u, 9.5, italik: true, girinti: 6, yasla: false);
        }

        private static void Sistem(PdfYazici p, ParapetHesap h, ParapetPafta pafta)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("2. TAŞIYICI SİSTEM", 12);
            p.Cizim(260, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["plan"], 0.7));
            p.Bosluk(4);
            foreach (var s in new[]
            {
                $"Dikmeler ({h.Dk.Gorunen}) babaya ankastre bağlı konsoldur; boy {N(h.Hd)} m (baba üstünden). Profilin {h.Dk.H:0} mm'lik kenarı parapete dik (rüzgâr doğrultusu), {h.Dk.B:0} mm'lik kenarı parapet boyuncadır.",
                $"Kuşaklar ({h.Kk.Gorunen}) her iki yüzde {h.Kusaklar.Count} sıradır (eksen kotları baba üstünden {string.Join(", ", h.Kusaklar.Select(z => N(z * 100, 0)))} cm). Profilin {h.Kk.H:0} mm'lik kenarı düşey, {h.Kk.B:0} mm'lik kenarı parapete diktir; dikme + 2 kuşak = {h.Dk.H + 2 * h.Kk.B:0} mm ≤ baba genişliği {N(h.BabaGen * 1000, 0)} mm.",
                $"Kuşaklar dikmelerin yan yüzlerinden sürekli geçer. Kuşaklar dikmelerde mesnetli sürekli kiriş olarak çözülmüş (uçlarda konsol), dikmelere gelen rüzgâr ve insan yükleri bu çözümün mesnet tepkilerinden alınmıştır.",
                h.A.Hat.Parcalar.Any(q => q.Yay) ? (g.YaydaBukulu ? "Yaylı bölgelerde kuşaklar silindirle bükülür; açıklık yay boyu alınmıştır." : "Yaylı bölgelerde kuşaklar dikmeler arasında düz parçalardır; açıklık kiriş boyu alınmıştır.") : "Parapet hattı düz parçalardan oluşur.",
                "Kaplama ağırlıkları dikme ekseninden dışmerkezdir: kuşaklarda burulma, dikmede sabit moment oluşturur. Ağır taş kaplama tarafı belirleyicidir.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Cizim(330, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["kesit"], 0.7));
        }

        private static void Yukler(PdfYazici p, ParapetHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("3. YÜKLER", 12);
            p.Baslik("3.1. Sabit yükler (G)", 11);
            p.Deger("Dış kaplama", "gD", N(h.KapD.Yuk), "kN/m²", h.KapD.Ad);
            p.Deger("Arka kaplama", "gA", N(h.KapI.Yuk), "kN/m²", h.KapI.Ad);
            p.Deger("İlave sabit yük (her yüz)", "g'", N(g.IlaveSabit), "kN/m²", "alt konstrüksiyon, yalıtım");
            p.Deger("Kaplama yüksekliği", "hk", N(h.KapUst - h.KapAlt), "m", $"baba üstünden {N(h.KapAlt)} – {N(h.KapUst)} m");
            p.Deger("Dış kaplama dışmerkezliği", "eD", N(h.ED * 1000, 0), "mm", "dikme ekseninden kaplama ağırlık merkezine");
            p.Deger("Arka kaplama dışmerkezliği", "eA", N(-h.EI * 1000, 0), "mm");
            p.Deger("Harpuşta", "gh", N(g.Harpusta), "kN/m");
            p.Paragraf("Çelik eleman ağırlıkları %10 bağlantı payıyla alınmıştır.", 10);
            p.Baslik("3.2. Rüzgâr (W)", 11);
            p.Deger("Temel rüzgâr hızı / arazi", "vb,0", $"{g.RuzgarHizi:0} / {g.Arazi}", "m/s", "cdir = cseason = co = 1");
            p.Deger("Referans yüksekliği (parapet üstü, zeminden)", "ze", N(h.Ze), "m", $"{Kot(h.UstKot)} − {Kot(g.ZeminKot)}");
            p.Deger("Tepe hız basıncı", "qp(ze)", N(h.Qp, 3), "kN/m²", $"ce = {N(h.Ce)}, Iv = {N(h.Ruz.Iv, 3)}");
            p.Paragraf($"Parapet, TS EN 1991-1-4 7.4.1'e göre serbest duvar olarak alınmıştır (doluluk φ = 1, h = {N(h.Hp)} m döşemeden parapet üstüne, l = {N(h.HatL)} m, l/h = {N(h.HatL / h.Hp, 1)}). " +
                       $"Tablo 7.9 net basınç katsayıları serbest uçtan uzaklığa göre: A (0–0,3h) {N(h.CpA)}, B (0,3h–2h) {N(h.CpB)}, C (2h–4h) {N(h.CpC)}, D (> 4h) {N(h.CpD)}" +
                       (g.UclarSerbest && !h.A.Hat.Kapali ? "; hattın iki ucu serbest" : "; uçlar serbest değil (D bölgesi)") +
                       (g.KoseBolgesi && h.Koseler.Count > 0 ? $"; {h.Koseler.Count} köşede dönüşlü köşe değerleri (A 2,1, B 1,8, C 1,4) köşeden itibaren uygulanmıştır" : "") +
                       (Math.Abs(g.CpArtis - 1) > 1e-6 ? $"; katsayılar {N(g.CpArtis)} ile arttırılmıştır" : "") +
                       ". Rüzgâr her iki yönden (kaplama tarafından ve arka yüzden) etkitilmiştir. Her yüzün kuşakları net basıncın tamamını taşıyacak şekilde boyutlandırılmıştır; dikmeye net basınç bir kez etkir.", 10);
            p.Baslik("3.3. Deprem (E)", 11);
            p.Paragraf($"TBDY 2018 Bölüm 13 (yapısal olmayan elemanlar): Fe = 0,4·SDS·Ie·(1 + 2z/H)·(Be/Re)·W, 0,3·SDS·Ie·W ≤ Fe ≤ 1,6·SDS·Ie·W; parapet (konsol duvar) için Be = 2,5, Re = 2,5. " +
                       $"SDS = {N(g.Sds)}, Ie = {N(g.Ie)}, z/H = {N(g.ZH)} → Fe = {N(h.DepremKatsayi, 3)}·W. Kuvvet ağırlık merkezinde, parapete dik ve parapet boyunca ayrı ayrı (%100 + %30) etkitilmiştir.", 10);
            p.Baslik("3.4. İnsan itme yükü (Q)", 11);
            p.Paragraf($"Parapet üst kenarında {N(g.InsanYuku)} kN/m yatay çizgisel yük (TS EN 1991-1-1 Tablo 6.12), her iki yönde. Rüzgârla birlikte 0,5 katsayısıyla alınmıştır.", 10);
            p.Baslik("3.5. Dikmelere gelen yükler", 11);
            p.Tablo(new[] { "Dikme", "s (m)", "Gen. (m)", "Bölge", "cp,net", "NG (kN)", "MG (kN·m)", "Mw (kN·m)", "Mq (kN·m)", "Me (kN·m)" },
                h.Dikmeler.Select(d => new[] { d.Ad, N(d.S), N(d.Genislik), d.Bolge, N(d.Cp), N(d.NG), N(d.MG, 3), N(d.Mw), N(d.Mq), N(d.Me) }).ToList(),
                new[] { 38.0, 45, 45, 40, 45, 55, 60, 60, 60, 60 }, null, 8);
            p.Paragraf("Momentler baba üstünde (taban levhası), karakteristik; + işareti kaplama tarafına doğrudur. Rüzgâr momenti kuşak kotlarındaki tepkilerden (kuşak sürekli kiriş mesnet tepkileri) hesaplanmıştır.", 9.5, italik: true);
        }

        private static void Kombinasyonlar(PdfYazici p, ParapetHesap h)
        {
            p.Baslik("4. YÜK KOMBİNASYONLARI", 12);
            p.Paragraf("ÇYTHYE 2016 5.3.1 (YDKT). Rüzgâr, insan ve deprem yükleri her iki yönde (±) alınmıştır; Edik parapete dik, Eboy parapet boyunca deprem etkisidir. Kullanılabilirlik için servis kombinasyonları kullanılmıştır.", 10);
            var l = h.Dayanim.Concat(h.Servis).ToList(); int yari = (l.Count + 1) / 2;
            p.Tablo(new[] { "Ad", "Kombinasyon", "Ad", "Kombinasyon" },
                Enumerable.Range(0, yari).Select(i => { var a = l[i]; var b = i + yari < l.Count ? l[i + yari] : null; return new[] { a.Ad, a.Metin, b?.Ad ?? "", b?.Metin ?? "" }; }).ToList(),
                new[] { 30.0, 225, 30, 225 }, null, 8);
        }

        private static void KontrolTablosu(PdfYazici p, ElemanSonuc s)
        {
            p.Tablo(new[] { "Kontrol", "İstem", "Kapasite", "Birim", "Komb.", "Oran", "Sonuç" },
                s.Kontroller.Select(k => new[] { k.Ad, N(k.Istem, k.Birim == "" ? 3 : 2), N(k.Kapasite, 2), k.Birim, k.Kombinasyon, N(k.Oran, 2), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 212.0, 52, 55, 45, 58, 40, 54 }, (i, c) => c >= 5 && !s.Kontroller[i].Yeterli, 8.5);
            foreach (var n in s.Notlar) p.Paragraf("•  " + n, 9.5, italik: true, girinti: 6, yasla: false);
            p.Sonuc($"{s.Ad}: {s.Kesit} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
        }

        private static void Elemanlar(PdfYazici p, ParapetHesap h)
        {
            p.YeniSayfa();
            p.Baslik("5. ÇELİK ELEMANLARIN KONTROLÜ", 12);
            p.Paragraf("Kutu profillerde yerel burkulma ÇYTHYE 9.8 ile, eğilme + eksenel kuvvet etkileşimi ÇYTHYE 11.1, burulmalı birleşik etki AISC H3.2 ile kontrol edilmiştir. Dikme burkulma boyu K = 2 (konsol).", 10);
            int no = 1;
            foreach (var s in h.Tumu.Where(e => e.Anahtar is "KusakD" or "KusakI" or "Dikme" or "KaynakK" or "KaynakT"))
            {
                p.Baslik($"5.{no++}. {s.Ad} — {s.Kesit}", 11);
                if (s.Anahtar.StartsWith("Kusak") && s.D.ContainsKey("L"))
                    p.Paragraf($"Belirleyici açıklık L = {N(s.D["L"])} m; rüzgâr yükü wW = {N(s.D["wW"])} kN/m, düşey yük wG = {N(s.D["wG"])} kN/m, burulma t = {N(s.D["t"], 3)} kN·m/m (dışmerkezlik {N(s.D["ek"] * 1000, 0)} mm). " +
                               $"φMnx = {N(0.9 * s.D["Mnx"])} kN·m (düşey), φMny = {N(0.9 * s.D["Mny"])} kN·m (yatay), φTn = {N(0.9 * s.D["Tn"])} kN·m.", 10);
                if (s.Anahtar == "Dikme")
                    p.Paragraf($"Belirleyici kombinasyonda N = {N(s.D["N"])} kN, Mn = {N(s.D["Mn"])} kN·m (parapete dik), Mt = {N(s.D["Mt"])} kN·m (parapet boyunca); φMnx = {N(s.D["phiMnx"])} kN·m, φMny = {N(s.D["phiMny"])} kN·m, φPn = {N(s.D["phiPn"], 1)} kN, KL/r = {N(s.D["KLr"], 1)}.", 10);
                KontrolTablosu(p, s);
            }
        }

        private static void Taban(PdfYazici p, ParapetHesap h)
        {
            var g = h.G; var z = h.Duzen;
            p.YeniSayfa();
            p.Baslik("6. DİKME AYAĞI: TABAN LEVHASI VE ANKRAJLAR", 12);
            p.Paragraf($"Taban levhası {z.Bn:0}×{z.Bt:0}×{z.T:0} mm, babanın kenarlarından {g.LevhaKenar:0} mm içeridedir. 4 ankraj (M{z.D:0}, {g.AnkrajSinifi}) levha kenarından {z.Ea:0} mm, aralıklar {z.Sn:0} mm (parapete dik) ve {z.St:0} mm (parapet boyunca). " +
                       "Moment altında levha altında dikdörtgen basınç bloğu (φ·0,85·fc, φ = 0,65) ve çekme tarafında iki ankraj kabul edilmiştir; iki doğrultudaki çekmeler köşe ankrajında toplanır.", 10);
            p.Cizim(250, (gx, r) => CizimPdf.Ciz(gx, r, CizimUret.Uret(h).Gorunusler["detay"], 0.75));
            foreach (var s in h.Tumu.Where(e => e.Anahtar is "Levha" or "Ankraj"))
            {
                p.Baslik($"6.{(s.Anahtar == "Levha" ? 1 : 2)}. {s.Ad} — {s.Kesit}", 11);
                if (s.Anahtar == "Ankraj")
                    p.Paragraf($"Koni kopması: Nb = {N(s.D["Nb"])} kN, ANc/ANco = {N(s.D["ANc"] / s.D["ANco"], 3)}, ψed = {N(s.D["psiEd"], 3)} → Ncbg = {N(s.D["Ncbg"])} kN (iki ankraj, baba kenarı ca = {N(s.D["ca"], 0)} mm)" +
                               (g.Kimyasal ? $"; aderans: cNa = {N(s.D["cNa"], 0)} mm, τ = {N(s.D["tau"], 1)} MPa → Nag = {N(s.D["Nag"])} kN" : "") + $". Kenar kesme kopması Vcbg (ön sıra) = {N(s.D["Vcb"])} kN, kaldıraçlı kopma Vcpg = {N(s.D["Vcp"])} kN.", 10);
                KontrolTablosu(p, s);
            }
        }

        private static void BabaYukleri(PdfYazici p, ParapetHesap h)
        {
            p.YeniSayfa();
            p.Baslik("7. BABALARA AKTARILAN YÜKLER", 12);
            p.Paragraf("Baba üstünde (taban levhası) karakteristik kuvvetler Bölüm 3.5'te verilmiştir. Aşağıda en elverişsiz dayanım kombinasyonunda baba tabanındaki (döşeme üstü) moment Mu = |Mn| + |Vn|·hbaba ve bu momenti karşılamak için babanın her iki yüzünde gerekli boyuna donatı (As = Mu / (fyd·0,9·d), bilgi amaçlı) verilmiştir. Baba ve döşeme bağlantısı betonarme projesinde kontrol edilecektir.", 10);
            p.Tablo(new[] { "Dikme", "Mu baba tabanı (kN·m)", "As gerekli, her yüz (mm²)", "Öneri" },
                h.BabaDonatisi().Select(b => new[] { b.D.Ad, N(b.MuBaba), N(b.AsGerekli, 0), Oneri(Math.Max(b.AsGerekli, 0)) }).ToList(),
                new[] { 60.0, 140, 160, 150 }, null, 8.5);
        }

        private static string Oneri(double a)
        {
            foreach (var (n, f) in new[] { (2, 12), (3, 12), (2, 14), (3, 14), (2, 16), (3, 16), (4, 16), (3, 20), (4, 20) })
                if (n * Math.PI * f * f / 4 >= a) return $"{n}Φ{f} ({n * Math.PI * f * f / 4:0} mm²)";
            return "baba kesiti büyütülmeli";
        }

        private static void Metraj(PdfYazici p, ParapetPafta pafta)
        {
            p.YeniSayfa();
            p.Baslik("8. METRAJ", 12);
            p.Tablo(new[] { "Poz", "Tanım", "Adet", "Boy (mm)", "Ağırlık (kg)" },
                pafta.Metraj.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString(), q.Boy > 0 ? (q.Boy * 1000).ToString("0", Tr) : "—", N(q.Kg, 1) }).Append(new[] { "", "TOPLAM", "", "", N(pafta.CelikKg, 1) }).ToList(),
                new[] { 40.0, 300, 40, 60, 70 }, null, 8.5);
            p.Tablo(new[] { "Poz", "Bağlantı elemanı", "Adet" }, pafta.Baglanti.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString() }).ToList(), new[] { 40.0, 410, 60 }, null, 8.5);
            p.Baslik("Boya metrajı", 11);
            p.Tablo(new[] { "Tanım", "Dış (m²)", "Dış + iç (m²)" },
                pafta.Boya.Select(b => new[] { b.Tanim, N(b.Dis, 1), N(b.IcDis, 1) }).Append(new[] { "TOPLAM", N(pafta.Boya.Sum(b => b.Dis), 1), N(pafta.Boya.Sum(b => b.IcDis), 1) }).ToList(),
                new[] { 330.0, 90, 90 }, null, 8.5);
        }

        private static void Sonuc(PdfYazici p, ParapetHesap h)
        {
            p.YeniSayfa();
            p.Baslik("9. SONUÇ", 12);
            p.Tablo(new[] { "Kontrol grubu", "Kesit / düzen", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.Tumu.Select(e => new[] { e.Ad, e.Kesit.Length > 44 ? e.Kesit[..44] + "…" : e.Kesit, (e.Belirleyici?.Ad ?? "").Length > 52 ? e.Belirleyici.Ad[..52] + "…" : e.Belirleyici?.Ad ?? "", N(e.Oran, 2), e.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 130.0, 130, 170, 36, 50 }, (i, c) => c >= 3 && !h.Tumu[i].Yeterli, 8);
            p.Sonuc(h.HepsiYeterli ? "Çelik parapet dikme ve kuşakları, seçilen kesit ve bağlantılarla tüm dayanım ve kullanılabilirlik kontrollerini sağlamaktadır."
                                   : "Yetersiz kontrol bulunmaktadır; kesit ya da bağlantı düzeni değiştirilmelidir.", h.HepsiYeterli);
            p.Paragraf("Kaplamalar ve alt konstrüksiyonları kaplama firmasınca, betonarme babalar betonarme projesinde (Bölüm 7 yükleriyle) kontrol edilecektir. İmalattan önce tüm ölçüler yerinde kontrol edilmelidir.", 10, italik: true);
        }
    }

    internal static partial class Program
    {
        static partial void RaporYaz(ParapetHesap h, string pdf, System.Text.StringBuilder log)
        {
            try { ParapetRapor.Uret(h, pdf, false); log.AppendLine("PDF: " + pdf); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
        }
    }
}
