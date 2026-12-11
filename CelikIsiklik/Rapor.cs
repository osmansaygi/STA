using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikIsiklik
{
    /// <summary>Çelik çatı ışıklığı statik hesap raporu (PDF); diğer çelik programlarının raporlarıyla aynı görünüm.</summary>
    public static class IsiklikRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Kot(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Tr);

        private static string ProjeAdi(IsiklikGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add($"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.IsiklikAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(IsiklikHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz kontrol var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Kesitleri değiştirin ya da \"Yeterli Kesitleri Öner\"i kullanın; yetersiz kontrol içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Çelik çatı ışıklığı (galeri boşluğu)   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = Bos(g.Blok, ""),
            };
            p.Belge.Info.Title = $"Çelik Işıklık Statik Hesap Raporu {g.IsiklikAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;
            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(560);
            Konu(p, h);
            Sistem(p, h, pafta);
            Yukler(p, h);
            Kombinasyonlar(p, h);
            Kaplama(p, h);
            Elemanlar(p, h);
            Mesnet(p, h, pafta);
            Betonarme(p, h);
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

        private static void Kapak(PdfYazici p, IsiklikHesap h, IsiklikPafta pafta)
        {
            var g = h.G; var o = h.Geo;
            p.YeniSayfa(false);
            var G = p.Gfx; double En = p.Sayfa.Width.Point, K = PdfYazici.Sol, gen = En - 2 * K, mm = PdfYazici.Mm;
            G.DrawRectangle(Renk.F(Renk.Lacivert), 0, 0, En, 6 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoMavi), 0, 6 * mm, En * 0.62, 1.2 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoYesil), En * 0.62, 6 * mm, En * 0.38, 1.2 * mm);
            var logo = Logo.Al();
            if (logo != null) { double lh = 15 * mm, lw = lh * logo.PixelWidth / logo.PixelHeight; G.DrawImage(logo, K, 18 * mm, lw, lh); p.Metin("MÜHENDİSLİK HİZMETLERİ", PdfYazici.P(10), XColor.FromArgb(70, 70, 70), K + 1, 34 * mm); }
            double y = 54 * mm;
            G.DrawRectangle(Renk.F(Renk.Turuncu), K, y + 1.5 * mm, 1.8 * mm, 23 * mm);
            p.Metin("ÇELİK ÇATI IŞIKLIĞI", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(12, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"ÇYTHYE 2016 (YDKT)   ·   TS 498:2021 / TS EN 1991-1-3   ·   TS EN 1991-1-4   ·   TBDY 2018   ·   ACI 318-19 Böl. 17   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;
            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "GEOMETRİ", K, y, sw, new[]
            {
                ("Biçim", g.Bicim.Split('(')[0].Trim()),
                ("Açıklıklar (aks)", $"{N(o.Lx)} × {N(o.Ly)} m"),
                ("Kotlar", $"{Kot(g.AltKot)} / tepe {Kot(h.TepeKot)}"),
                ("Kemer yüksekliği", o.Tur == CatiBicimi.Tonoz ? $"f = {N(o.F)} m, R = {N(o.R)} m" : $"f = {N(o.F)} m, {o.Alfa:0.#}°"),
                ("Kaplama", h.Kap.Ad.Split('(')[0].Trim()),
            });
            double h2 = Kart(p, "TAŞIYICI SİSTEM", K + sw + 6 * mm, y, sw, new[]
            {
                (o.Tur == CatiBicimi.Tonoz ? "Kemer" : "Mertek", $"{o.KemerY.Count} × {h.Kk.Ad}"),
                ("Aşık", h.Ak.Ad),
                ("Taban levhası", FormattableString.Invariant($"PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0}")),
                ("Ankraj", h.Duzen.Tanim),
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
            if (kalan > 60) CizimPdf.Ciz(G, new XRect(K, y, gen, kalan), pafta.Gorunusler["enine"], 0.8);
        }

        private static void Konu(PdfYazici p, IsiklikHesap h)
        {
            var g = h.G; var o = h.Geo;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU, KAPSAMI VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu yapı")} çatısındaki galeri boşluğunun üstüne yapılacak {h.Kap.Ad.ToLower(Tr)} kaplamalı çelik ışıklığın hesabını içerir. " +
                       (g.ParapetVar ? $"Işıklık, boşluğu çevreleyen {N(g.ParapetKalinlik * 100, 0)} cm kalınlığındaki betonarme parapetlerin {Kot(g.AltKot)} kotundaki üst yüzüne oturur; parapet aksları arası {N(o.Lx)} × {N(o.Ly)} m, çelik tepe kotu {Kot(h.TepeKot)}'dir. "
                                     : $"Işıklığın ayakları galeri boşluğu çevresindeki {Kot(g.AltKot)} kotlu betonarme döşemeye doğrudan oturur; aks açıklıkları {N(o.Lx)} × {N(o.Ly)} m, döşeme kenarı her yanda aksın {N(g.DosemeTasma * 100, 0)} cm içinde, çelik tepe kotu {Kot(h.TepeKot)}'dir. ") +
                       $"Biçim: {g.Bicim.ToLower(Tr)}.");
            p.Baslik("1.1. Kapsam", 11);
            foreach (var s in new[]
            {
                $"Hesaplanan elemanlar: kaplama ({(h.Kap.Cam ? "cam panel gerilme ve sehim" : "polikarbon mesnet aralığı")}), aşıklar, {(o.Tur == CatiBicimi.Tonoz ? "kemerler" : "mertekler")}" + (o.Tur == CatiBicimi.Kirma ? ", kırma ve kısa mertekler" : "") + (o.AlinVar ? ", alın dikmeleri" : "") + ", çevre kirişi, kaynaklar ve ankrajlar" + (g.Gergi ? ", gergi çubukları" : "") + ".",
                "Kaplama tutucu sistemi (alüminyum baskı profili, conta, vida) üretici sistemine göre seçilecektir; bu raporda yalnız ağırlığı alınmıştır.",
                "Betonarme parapetlerin ve döşemenin bu yükleri taşıması betonarme projesinde kontrol edilecektir; bunun için kemer ayağı tepkileri Bölüm 8'de verilmiştir.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Baslik("1.2. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                "ÇYTHYE 2016 — Çelik Yapıların Tasarım, Hesap ve Yapımına Dair Esaslar (YDKT)",
                "TS 498:2021 — Yapı elemanlarının boyutlandırılmasında alınacak yüklerin hesap değerleri (kar yükü Çizelge 3)",
                "TS EN 1991-1-3 — Kar yükleri (şekil katsayıları: 5.3.3 beşik, 5.3.5 silindirik çatı)",
                "TS EN 1991-1-4 — Rüzgâr etkileri (tepe hız basıncı 4.5; çatı dış basınç katsayıları Bölüm 7)",
                "TBDY 2018 — Bölüm 13, yapısal olmayan elemanlar için eşdeğer deprem yükleri",
                "DIN 18008-1/-2, EN 16612 — Cam: tasarım dayanımı, yatay / eğik camda lamine iç cam",
                "ACI 318-19 Bölüm 17 — Betona ankraj",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.3. Malzeme", 11);
            p.Deger("Yapı çeliği", h.Celik.Ad, N(h.Celik.Fy, 0), "MPa", $"Fu = {N(h.Celik.Fu, 0)} MPa, E = 200 000 MPa");
            p.Deger("Parapet betonu", g.Beton, N(h.Fck, 0), "MPa", "ankrajda çatlamış beton kabulü");
            p.Deger("Ankraj saplaması", g.AnkrajSinifi, N(h.FubAnkraj, 0), "MPa", g.Kimyasal ? "kimyasal ankraj" : "döküm öncesi gömülü");
            if (g.Kimyasal) { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); p.Deger("Kimyasal harç aderans dayanımı", "τRk,cr", N(hr.Tau, 1), "MPa", hr.Ad); }
            p.Deger("Kaynak elektrodu", "E42", "420", "MPa", "köşe kaynağı, φ = 0,75, Fnw = 0,6·FEXX");
            if (h.Kap.Cam) p.Deger("Cam tasarım dayanımı", h.Kap.Sinif, N(h.CamFd(h.Kap.Sinif), 1), "MPa", h.Kap.Sinif == "TVG" ? "yarı temperli fk = 70 MPa, γM = 1,5" : "temperli fk = 120 MPa, γM = 1,5");
            foreach (var u in h.Uyarilar) p.Paragraf("•  UYARI: " + u, 9.5, italik: true, girinti: 6, yasla: false);
        }

        private static void Sistem(PdfYazici p, IsiklikHesap h, IsiklikPafta pafta)
        {
            var g = h.G; var o = h.Geo;
            p.YeniSayfa();
            p.Baslik("2. GEOMETRİ VE TAŞIYICI SİSTEM", 12);
            p.Cizim(270, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["plan"], 0.7));
            p.Bosluk(4);
            string kemer = o.Tur switch
            {
                CatiBicimi.Tonoz => $"Kemerler ({h.Kk.Ad}) eksen yarıçapı R = {N(o.R, 3)} m olan daire yayıdır; açıklık {N(o.Lx)} m, kemer yüksekliği f = {N(o.F)} m (f/L = {N(o.F / o.Lx, 3)}).",
                CatiBicimi.Duz => $"Mertekler ({h.Kk.Ad}) kısa açıklık boyunca %{N(g.DuzEgim, 1)} eğimlidir; alçak kenar üstü {Kot(g.AltKot + o.H - g.DuzEgim / 100 * o.Lx)}, yüksek kenar üstü {Kot(h.TepeKot)}.",
                CatiBicimi.Besik => $"Mertek çiftleri ({h.Kk.Ad}) mahyada rijit birleşir; eğim {o.Alfa:0.#}°, mahya yüksekliği f = {N(o.F)} m.",
                _ => o.Piramit ? $"Piramit kırma: dört kırma merteği ({h.Km.Ad}) tepede birleşir; eğim {o.Alfa:0.#}°, kısa mertekler kırma merteklerine oturur."
                               : $"Kırma çatı: mahya bölgesinde {o.KemerY.Count} mertek çifti ({h.Kk.Ad}), uçlarda dört kırma merteği ({h.Km.Ad}) ve kısa mertekler; eğim {o.Alfa:0.#}°, mahya boyu {N(o.Lr)} m.",
            };
            foreach (var s in new[]
            {
                kemer,
                $"{(o.Tur == CatiBicimi.Kirma ? "Çerçeve / kısa mertek" : "Kemer")} aralığı {N(h.AsikAciklik)} m. Aşıklar ({h.Ak.Ad}) kemer boyunca en çok {N(h.PanelB)} m aralıkla, kemerler arasına üst yüzleri aynı hizada kaynaklıdır; kaplama kemer ve aşıklar üstünde dört kenarından mesnetlidir.",
                $"Çevre kirişi yoktur: {(o.DikmeSol > 0 ? "yan dikmeler" : "kemer ayakları")} PL{h.LevhaX:0}×{h.LevhaY:0}×{h.LevhaT:0} taban levhasına kaynaklıdır (mafsal kabulü); her levha iki ankrajla {(g.ParapetVar ? "parapete" : "döşemeye")} bağlanır." + (o.DikmeSol > 0 ? $" Taşıyıcı kiriş dikme üstünden kesintisiz geçer (rijit köşe), dikme dış yüzünden {N(g.KirisTasma * 100, 0)} cm taşar." : ""),
                o.Tur == CatiBicimi.Duz ? "Mertekler basit kiriş gibi çalışır: alçak ayak sabit mafsal, yüksek ayak oval delikli kayıcıdır (yatay itki oluşmaz)." : g.Gergi ? $"Kemer itkisi her kemerin altındaki Ø{g.GergiCap} gergi çubuğuyla dengelenir; hesap modelinde bir ayak kayıcıdır. Emme kombinasyonlarında gergi basınca düşerse iki ayak sabit mafsal alınmıştır (itki ankrajlara)."
                        : "Kemer itkisi ve emme kuvvetleri ayaklardaki ankrajlarla betonarmeye aktarılır (iki ayak sabit mafsal).",
                (o.DikmeSol > 0 ? $"Saçakta {N(o.DikmeSol)} m yan düşey yüz vardır; yan dikmeler kemerle rijit birleşir. " : "") + (o.AlinVar ? $"Alın yüzleri {N(o.AlinAralik)} m aralıklı alın dikmeleri ({h.Ad.Ad}){(o.AlinKayit.Count > 0 ? " ve yatay kayıtlarla" : "")} kapatılır." : ""),
            }) if (!string.IsNullOrWhiteSpace(s)) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Cizim(300, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["enine"], 0.7));
        }

        private static void Yukler(PdfYazici p, IsiklikHesap h)
        {
            var g = h.G; var o = h.Geo;
            p.YeniSayfa();
            p.Baslik("3. YÜKLER", 12);
            p.Baslik("3.1. Sabit yükler (G)", 11);
            p.Deger("Kaplama", "gk", N(h.GKap, 3), "kN/m²", h.Kap.Cam ? $"cam {string.Join("+", h.Kap.Dis.Concat(h.Kap.Ic))} mm × 25 kN/m³" : h.Kap.Ad);
            p.Deger("Tutucu / conta", "gt", N(h.GTutucu, 3), "kN/m²", "alüminyum baskı profili, EPDM");
            p.Deger("Aşık (yüzeye dağıtılmış)", "ga", N(h.GAsik, 3), "kN/m²", $"{h.Ak.Ad}, aralık {N(h.PanelB)} m");
            p.Deger("Toplam yüzey yükü", "g", N(h.GAlan, 3), "kN/m²", "kemer öz ağırlığı ayrıca (%10 bağlantı payıyla)");
            p.Baslik("3.2. Kar (S)", 11);
            p.Deger("Kar bölgesi / rakım", "", $"{g.KarBolgesiNo} / {g.Rakim:0}", "m", $"TS 498:2021 Çizelge 3 ({KarTablosu.KotEtiket[KarTablosu.Satir(g.Rakim)]} m satırı)");
            p.Deger("Karakteristik kar yükü", "Sk", N(h.Sk), "kN/m²", h.KarArtis > 1 ? $"{N(h.Sk0)} × {N(h.KarArtis)} (rakım > 1000 m)" : "");
            if (o.Tur == CatiBicimi.Tonoz)
                p.Paragraf($"Silindirik çatı (TS EN 1991-1-3 5.3.5): (i) dengeli μ = 0,8; (ii) dengesiz: bir yarıda μ3 = 0,2 + 10·h/b = {N(h.Mu3)} (≤ 2,0), öbür yarıda 0,5·μ3. Yerel eğimi 60°'yi aşan bölgede kar alınmaz. Yük yatay izdüşüm alanına etkir.", 10);
            else if (o.Tur == CatiBicimi.Duz)
                p.Paragraf($"Tek eğimli çatı (TS EN 1991-1-3 5.3.2): μ1 = {N(h.Mu1)} (α = {o.Alfa:0.#}°).", 10);
            else
                p.Paragraf($"{(o.Tur == CatiBicimi.Besik ? "Beşik" : "Kırma")} çatı (TS EN 1991-1-3 5.3.3): α = {o.Alfa:0.#}°, μ1 = {N(h.Mu1)}; dengesiz durumda bir yüzde 0,5·μ1, öbür yüzde μ1.", 10);
            if (g.KarBirikmesi) p.Paragraf("Çevre parapetleri / üst yapı nedeniyle kar birikmesi seçildiğinden dengeli şekil katsayısı en az 2,0 alınmıştır.", 10, italik: true);
            p.Baslik("3.3. Rüzgâr (W)", 11);
            p.Deger("Temel rüzgâr hızı / arazi", "vb,0", $"{g.RuzgarHizi:0} / {g.Arazi}", "m/s", "cdir = cseason = co = 1");
            p.Deger("Referans yüksekliği (tepe, zeminden)", "ze", N(h.Ze), "m", $"{Kot(h.TepeKot)} − {Kot(g.ZeminKot)}");
            p.Deger("Tepe hız basıncı", "qp(ze)", N(h.Qp, 3), "kN/m²", $"ce = {N(h.Ruz.Ce)}, Iv = {N(h.Ruz.Iv, 3)}");
            p.Paragraf($"Dış basınç katsayıları {h.CpTablo}; iç basınç galeri boşluğu bina içine açık olduğundan cpi = +0,2 / −0,3 (elverişsiz olan). Üç rüzgâr durumu: W1 kısa açıklık doğrultusunda basınç ağırlıklı (cpi = −0,3), W3 aynı doğrultuda emme (cpi = +0,2), W2 uzun doğrultuda tüm çatıda emme. W1 ve W3 iki yönden etkitilmiştir. Kaplama ve aşık yerel kontrolünde net basınç +{N(h.CpBasinc)}, emme {N(h.CpEmme)} alınmıştır.", 10);
            p.Tablo(new[] { "Durum", "Bölge", "cp,net = cpe − cpi" }, h.CpListe.Select(c => new[] { c.Tur, c.Ad, N(c.Deger) }).ToList(), new[] { 230.0, 150, 120 }, null, 8.5);
            p.Baslik("3.4. Deprem (E) ve bakım yükü (Q)", 11);
            p.Paragraf($"TBDY 2018 Bölüm 13: Fe = 0,4·SDS·Ie·(1 + 2z/H)·W, çatıda z/H = 1 → Fe = {N(h.CE, 3)}·W (SDS = {N(g.Sds)}, Ie = {N(g.Ie)}). Kuvvet kemer düzleminde iki yönde etkitilmiş, uzun doğrultudaki payı ankraj kesmesine eklenmiştir. " +
                       $"Bakım yükü Q = {N(g.BakimYuku)} kN/m² (çatıya çıkılmaz, H sınıfı) karla birlikte alınmamıştır.", 10);
            p.Baslik("3.5. Kemer ayağında karakteristik tepkiler (ara kemer)", 11);
            p.Tablo(new[] { "Yük", "Yatay H (kN)", "Düşey V (kN)", "H (kN/m)", "V (kN/m)" },
                h.KarakteristikTepki().Select(t => new[] { YukAdi(t.Tur), N(t.H), N(t.V), N(t.Hm), N(t.Vm) }).ToList(), new[] { 190.0, 75, 75, 75, 75 }, null, 8.5);
            p.Paragraf("Sol ayak; H + içe doğru (kemerin ayağa uyguladığı kuvvetin tersi, mesnet tepkisi), V + yukarı (mesnet tepkisi; kemerden parapete basınç). Metre başına değerler kemer aralığına bölünmüştür.", 9.5, italik: true);
        }

        private static string YukAdi(string t) => t switch
        {
            "G" => "G sabit", "S" => "S kar (dengeli)", "SL" => "S kar (dengesiz)", "W1L" => "W1 rüzgâr (basınç)", "W2" => "W2 rüzgâr (uzun, emme)", "W3L" => "W3 rüzgâr (emme)", "E" => "E deprem", _ => t,
        };

        private static void Kombinasyonlar(PdfYazici p, IsiklikHesap h)
        {
            p.Baslik("4. YÜK KOMBİNASYONLARI", 12);
            p.Paragraf("ÇYTHYE 2016 5.3.1 (YDKT). Rüzgâr iki yönden, deprem iki yönde alınmıştır; kullanılabilirlik için servis kombinasyonları kullanılmıştır.", 10);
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

        private static void Kaplama(PdfYazici p, IsiklikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("5. KAPLAMA KONTROLÜ", 12);
            foreach (var s in h.Tumu.Where(e => e.Anahtar == "Cam")) KontrolTablosu(p, s);
        }

        private static void Elemanlar(PdfYazici p, IsiklikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("6. ÇELİK ELEMANLARIN KONTROLÜ", 12);
            p.Paragraf("Kutu profillerde yerel burkulma ÇYTHYE 9.8, eğilme + eksenel kuvvet etkileşimi ÇYTHYE 11.1 ile (basınçta B1 = 1/(1 − Pr/Pe) büyütmesi) kontrol edilmiştir. Kemer / mertek iç kuvvetleri düzlem çerçeve çözümündendir.", 10);
            int no = 1;
            foreach (var s in h.Tumu.Where(e => e.Anahtar is "Asik" or "Kemer" or "Kirma" or "KisaMertek" or "Alin" or "AlinKayit" or "Gergi"))
            {
                p.Baslik($"6.{no++}. {s.Ad} — {s.Kesit}", 11);
                if (s.Anahtar == "Kemer" && s.D.ContainsKey("N"))
                    p.Paragraf($"Belirleyici kesitte N = {N(s.D["N"])} kN (+ çekme), M = {N(s.D["M"])} kN·m; φMn = {N(s.D["phiMn"])} kN·m, φPn = {N(s.D["phiPn"], 1)} kN (KLx = {N(s.D["KLx"])} m, KLy = {N(s.D["KLy"])} m).", 10);
                if (s.Anahtar == "Asik" && s.D.ContainsKey("L"))
                    p.Paragraf($"Açıklık L = {N(s.D["L"])} m; Mn = {N(s.D["Mn"], 3)} kN·m (kaplamaya dik), Mt = {N(s.D["Mt"], 3)} kN·m (eğim boyunca); φMnx = {N(s.D["phiMnx"])}, φMny = {N(s.D["phiMny"])} kN·m.", 10);
                KontrolTablosu(p, s);
            }
        }

        private static void Mesnet(PdfYazici p, IsiklikHesap h, IsiklikPafta pafta)
        {
            p.YeniSayfa();
            p.Baslik("7. KAYNAKLAR, AYAK TABAN LEVHASI VE ANKRAJLAR", 12);
            p.Cizim(250, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["detay"], 0.75));
            int no = 1;
            foreach (var s in h.Tumu.Where(e => e.Anahtar is "KaynakK" or "KaynakD" or "KaynakA" or "Ankraj" or "Levha"))
            {
                p.Baslik($"7.{no++}. {s.Ad} — {s.Kesit}", 11);
                if (s.Anahtar == "Ankraj")
                    p.Paragraf($"İki ankrajlı grup (aralık {h.Duzen.S:0} mm), parapet yüzlerine c = {N(s.D["c1"], 0)} mm: φ-öncesi koni dayanımı Ncbg = {N(s.D["Ncbg"])} kN" + (h.G.Kimyasal ? $", aderans Nag = {N(s.D["Nag"])} kN" : "") + $", kenar kesme Vcbg = {N(s.D["Vcbg"])} kN, kaldıraçlı kopma Vcpg = {N(s.D["Vcp"])} kN. Ankraj başına en büyük çekme {N(s.D["T"])} kN, kesme {N(s.D["V"])} kN.", 10);
                KontrolTablosu(p, s);
            }
        }

        private static void Betonarme(PdfYazici p, IsiklikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("8. BETONARMEYE AKTARILAN YÜKLER", 12);
            p.Paragraf("Uzun kenarlarda her ayakta (taban levhası) aşağıdaki tekil kuvvetler (karakteristik) etkir; değerler kemer aralığına bölünerek metre başına da verilmiştir. Kısa kenarlara yalnız alın yüzü ağırlığı ve rüzgârı (dikmeler üzerinden) gelir. Parapetin / döşemenin bu kuvvetleri taşıması betonarme projesinde kontrol edilecektir.", 10);
            p.Tablo(new[] { "Yük", "Yatay H (kN)", "Düşey V (kN)", "H (kN/m)", "V (kN/m)" },
                h.KarakteristikTepki().Select(t => new[] { YukAdi(t.Tur), N(t.H), N(t.V), N(t.Hm), N(t.Vm) }).ToList(), new[] { 190.0, 75, 75, 75, 75 }, null, 8.5);
            var ed = h.Taban.OrderByDescending(t => Math.Abs(t.H)).First(); var ev = h.Taban.OrderBy(t => t.V).First();
            p.Paragraf($"Dayanım kombinasyonlarında en büyük yatay tepki {N(Math.Abs(ed.H))} kN ({ed.Komb}), en büyük çekme (emme) {N(Math.Max(0, -ev.V))} kN ({ev.Komb}).", 10);
        }

        private static void Metraj(PdfYazici p, IsiklikPafta pafta)
        {
            p.YeniSayfa();
            p.Baslik("9. METRAJ", 12);
            p.Tablo(new[] { "Poz", "Tanım", "Adet", "Boy (mm)", "Ağırlık (kg)" },
                pafta.Metraj.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString(), q.Boy > 0 ? (q.Boy * 1000).ToString("0", Tr) : "—", N(q.Kg, 1) }).Append(new[] { "", "TOPLAM", "", "", N(pafta.CelikKg, 1) }).ToList(),
                new[] { 40.0, 300, 40, 60, 70 }, null, 8.5);
            p.Tablo(new[] { "Poz", "Bağlantı elemanı / kaplama", "Adet" }, pafta.Baglanti.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString() }).Append(new[] { "KP", "Kaplama alanı (m²)", N(pafta.KaplamaAlan, 1) }).ToList(), new[] { 40.0, 410, 60 }, null, 8.5);
            p.Baslik("Boya metrajı", 11);
            p.Tablo(new[] { "Tanım", "Dış (m²)", "Dış + iç (m²)" },
                pafta.Boya.Select(b => new[] { b.Tanim, N(b.Dis, 1), N(b.IcDis, 1) }).Append(new[] { "TOPLAM", N(pafta.Boya.Sum(b => b.Dis), 1), N(pafta.Boya.Sum(b => b.IcDis), 1) }).ToList(),
                new[] { 330.0, 90, 90 }, null, 8.5);
        }

        private static void Sonuc(PdfYazici p, IsiklikHesap h)
        {
            p.YeniSayfa();
            p.Baslik("10. SONUÇ", 12);
            p.Tablo(new[] { "Kontrol grubu", "Kesit / düzen", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.Tumu.Select(e => new[] { e.Ad, e.Kesit.Length > 44 ? e.Kesit[..44] + "…" : e.Kesit, (e.Belirleyici?.Ad ?? "").Length > 52 ? e.Belirleyici.Ad[..52] + "…" : e.Belirleyici?.Ad ?? "", N(e.Oran, 2), e.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 130.0, 130, 170, 36, 50 }, (i, c) => c >= 3 && !h.Tumu[i].Yeterli, 8);
            p.Sonuc(h.HepsiYeterli ? "Çelik çatı ışıklığı, seçilen kaplama, kesit ve bağlantılarla tüm dayanım ve kullanılabilirlik kontrollerini sağlamaktadır."
                                   : "Yetersiz kontrol bulunmaktadır; kesit ya da bağlantı düzeni değiştirilmelidir.", h.HepsiYeterli);
            p.Paragraf("Kaplama tutucu sistemi üretici sistemine göre, betonarme parapetler betonarme projesinde (Bölüm 8 yükleriyle) kontrol edilecektir. İmalattan önce tüm ölçüler yerinde kontrol edilmelidir.", 10, italik: true);
        }
    }

    internal static partial class Program
    {
        static partial void RaporYaz(IsiklikHesap h, string pdf, System.Text.StringBuilder log)
        {
            try { IsiklikRapor.Uret(h, pdf, false); log.AppendLine("PDF: " + pdf); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
        }
    }
}
