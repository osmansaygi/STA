using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikMarkiz
{
    /// <summary>Çelik markiz ve cephe kirişleri statik hesap raporu (PDF); çatı / merdiven / platform raporlarıyla aynı görünüm.</summary>
    public static class MarkizRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Kot(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Tr);

        private static string ProjeAdi(MarkizGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add($"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.MarkizAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(MarkizHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz kontrol var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Kesitleri değiştirin ya da \"Yeterli Kesitleri Öner\"i kullanın; yetersiz kontrol içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Çelik markiz ve cephe kirişleri   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = Bos(g.Blok, ""),
            };
            p.Belge.Info.Title = $"Çelik Markiz Statik Hesap Raporu {g.MarkizAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;
            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(560);
            Konu(p, h);
            Sistem(p, h, pafta);
            Yukler(p, h);
            Kombinasyonlar(p, h);
            Cozum(p, h);
            Elemanlar(p, h);
            Baglantilar(p, h);
            MesnetBolum(p, h);
            KolonYukleri(p, h);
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

        private static void Kapak(PdfYazici p, MarkizHesap h, MarkizPafta pafta)
        {
            var g = h.G; var m = h.M; var o = m.Geo;
            p.YeniSayfa(false);
            var G = p.Gfx; double En = p.Sayfa.Width.Point, K = PdfYazici.Sol, gen = En - 2 * K, mm = PdfYazici.Mm;
            G.DrawRectangle(Renk.F(Renk.Lacivert), 0, 0, En, 6 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoMavi), 0, 6 * mm, En * 0.62, 1.2 * mm);
            G.DrawRectangle(Renk.F(Renk.LogoYesil), En * 0.62, 6 * mm, En * 0.38, 1.2 * mm);
            var logo = Logo.Al();
            if (logo != null) { double lh = 15 * mm, lw = lh * logo.PixelWidth / logo.PixelHeight; G.DrawImage(logo, K, 18 * mm, lw, lh); p.Metin("MÜHENDİSLİK HİZMETLERİ", PdfYazici.P(10), XColor.FromArgb(70, 70, 70), K + 1, 34 * mm); }
            double y = 54 * mm;
            G.DrawRectangle(Renk.F(Renk.Turuncu), K, y + 1.5 * mm, 1.8 * mm, 23 * mm);
            p.Metin("ÇELİK MARKİZ VE CEPHE KİRİŞLERİ", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(12, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"ÇYTHYE 2016 (YDKT)   ·   TS 498   ·   TS EN 1991-1-3 / 1-4   ·   TBDY 2018   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;
            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "GEOMETRİ", K, y, sw, new[]
            {
                ("Kolonlar / açıklık", $"{o.KolonSol} – {o.KolonSag}, {N(o.L, 2)} m"),
                ("Kirişler", m.Orme ? $"{Kot(o.ZAlt)} ve {Kot(o.ZUst)}, örme {o.Wk * 100:0}×{o.Hk * 100:0} cm" : $"{Kot(o.ZAlt)} ve {Kot(o.ZUst)}, {g.KirisTipiAd}"),
                ("Markiz çıkması / genişliği", $"{N(o.Lk, 2)} m / {N(o.CamX1 - o.CamX0, 2)} m"),
                ("Konsol", $"{o.KonsolX.Count} adet, I{o.HKok * 1000:0}…{o.HUc * 1000:0}"),
                ("Cephe (kapsam dışı)", $"{Kot(o.CepheAlt)} – {Kot(o.CepheUst)}"),
            });
            double h2 = Kart(p, "TAŞIYICI SİSTEM", K + sw + 6 * mm, y, sw, new[]
            {
                m.Orme ? ("Başlık AK / ÜK", $"{m.Baslik[0].Ad} / {m.Baslik[1].Ad}") : ("Alt kiriş (AK)", m.KP[0].Gorunen),
                m.Orme ? ("Örgü AK / ÜK", $"{m.Orgu[0].Ad} / {m.Orgu[1].Ad}") : ("Üst kiriş (ÜK)", m.KP[1].Gorunen),
                ("Gergi / aşık", $"{(g.Gergi == GergiTuru.Boru ? m.GergiBoru.Ad : "Ø" + m.GergiCap.ToString("0"))} / {m.Asik.Ad}"),
                ("Mesnet alt / üst", $"{h.Duzenler[0].Tanim} / {h.Duzenler[1].Tanim}"),
                ("Çelik ağırlığı", $"{N(pafta.CelikKg, 0)} kg ({m.Celik.Ad})"),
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

        private static void Konu(PdfYazici p, MarkizHesap h)
        {
            var g = h.G; var m = h.M; var o = m.Geo;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU, KAPSAMI VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu yapı")} bina girişinde {o.KolonSol} ve {o.KolonSag} betonarme kolonları arasındaki {N(o.L, 2)} m'lik açıklığa yapılacak çelik markizin " +
                       $"ve bu açıklıktaki cepheyi rüzgâra karşı tutan iki çelik kirişin ({(m.Orme ? "örme (kafes)" : g.KirisTipiAd + (m.KP[0].Yatay ? ", gövde yatay" : ""))}) taşıyıcı sistem hesabını içerir. Kirişler {Kot(o.ZAlt)} ve {Kot(o.ZUst)} kotlarında, iki uçtan kolon yan yüzlerine kimyasal ankrajla bağlanır.");
            p.Baslik("1.1. Kapsam", 11);
            p.Sonuc("Cephe sistemi (düşey cephe dikmeleri, camlar, kapılar, hava perdesi ve bunların bağlantıları) bu hesabın KAPSAMI DIŞINDADIR; cephe firmasınca hesaplanıp projelendirilecektir.", true, 10);
            foreach (var s in new[]
            {
                "Kirişler: markizin tüm yüklerini (zati, kar, bakım, rüzgâr, deprem) ve cephe dikmelerinden gelen yatay rüzgâr ve deprem tepkilerini karşılar. Cephenin kendi ağırlığı dikmelerce taşınır, kirişlere aktarılmaz.",
                (g.KonsolMafsal ? "Markiz: kaynaklı I kesitli konsollar alt kirişe mafsallı (kaynaklı lama + bulon) bağlanır; konsollar gergiyle üst kirişe asılır ve yükü gergi taşır." : "Markiz: kaynaklı I kesitli konsollar alt kirişe ankastre (alın levhası) bağlanır; konsollar gergiyle üst kirişe asılır.") + " Cam, konsollar üzerindeki aşıklara oturur. Cam ve cam tutucuların hesabı cam firmasınca yapılır.",
                "Mevcut betonarme kolonların bu yükleri taşıması, bu rapordaki \"Kolonlara aktarılan yükler\" (Bölüm 9) kullanılarak betonarme projesinde ayrıca kontrol edilecektir.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Baslik("1.2. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                "ÇYTHYE 2016 — Çelik Yapıların Tasarım, Hesap ve Yapımına Dair Esaslar (YDKT)",
                "TS 498 — Yapı Elemanlarının Boyutlandırılmasında Alınacak Yüklerin Hesap Değerleri (kar yükü: TS 498:2021 Çizelge 3)",
                "TS EN 1991-1-3 — Kar yükleri (yüksek yapıya bitişik çatıda birikme, 5.3.6)",
                "TS EN 1991-1-4 — Rüzgâr etkileri (tepe hız basıncı, sundurma net basınç katsayıları Tablo 7.6, düşey duvarlar 7.2.2)",
                "TBDY 2018 — Bölüm 16, mimari elemanlar ve bağlantıları için eşdeğer deprem yükleri",
                "ACI 318-19 Bölüm 17 — Betona ankraj (koni kopması, aderans, kenar kesme kopması, kaldıraçlı kopma)",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.3. Malzeme", 11);
            p.Deger("Yapı çeliği", m.Celik.Ad, N(m.Celik.Fy, 0), "MPa", $"Fu = {N(m.Celik.Fu, 0)} MPa, E = 200 000 MPa");
            p.Deger("Kolon betonu", g.Beton, N(h.Fck, 0), "MPa", "ankrajda çatlamış beton kabulü");
            p.Deger("Bulon", g.BulonSinifi, N(h.FubBulon, 0), "MPa", "konsol bağlantısı ve gergi pimleri");
            p.Deger("Ankraj saplaması", g.AnkrajSinifi, N(h.FubAnkraj, 0), "MPa", "kimyasal ankraj");
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); p.Deger("Kimyasal harç aderans dayanımı", "τRk,cr", N(hr.Tau, 1), "MPa", hr.Ad); }
            p.Deger("Kaynak elektrodu", "E42", "420", "MPa", "köşe kaynağı, φ = 0,75, Fnw = 0,6·FEXX");
            var uyari = h.A.Uyarilar.Concat(m.Uyarilar).ToList();
            if (h.A.Okunanlar.Count > 0 || uyari.Count > 0)
            {
                p.Baslik("1.4. Altlıktan okunan geometri", 11);
                foreach (var u in h.A.Okunanlar) p.Paragraf("•  " + u, 9.5, girinti: 6, yasla: false);
                foreach (var u in uyari) p.Paragraf("•  UYARI: " + u, 9.5, italik: true, girinti: 6, yasla: false);
            }
        }

        private static void Sistem(PdfYazici p, MarkizHesap h, MarkizPafta pafta)
        {
            var g = h.G; var m = h.M; var o = m.Geo;
            p.YeniSayfa();
            p.Baslik("2. TAŞIYICI SİSTEM VE MODEL", 12);
            p.Cizim(250, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["plan"], 0.7));
            p.Bosluk(4);
            foreach (var s in new[]
            {
                m.Orme ? $"Örme kirişler dört başlıklı uzay kafestir ({o.Wk * 100:0}×{o.Hk * 100:0} cm, dıştan dışa): her düğümde ön ve arka dikme ile üst ve alt enine eleman bir çerçeve oluşturur; dört yüzde Warren diyagonalleri vardır. Göz boyu konsol noktaları arasında en çok {N(g.GozMax)} m'dir."
                       : $"Kirişler dolu gövdelidir: alt kiriş {m.KP[0].Gorunen} ({m.KP[0].B:0}×{m.KP[0].H:0} mm), üst kiriş {m.KP[1].Gorunen} ({m.KP[1].B:0}×{m.KP[1].H:0} mm; genişlik × yükseklik). " + (m.KP[0].Kapali ? "2U kutu kesit iki UPN'nin başlık uçlarından sürekli kaynakla birleştirilmesiyle kapalı kesit olur; burulma rijitliği yüksektir." : m.KP[0].Yatay ? "HE profiller gövdesi yatay yerleştirilmiştir: ön başlık bağlantı yüzüdür, cephe rüzgârı ve gergi çekmesi güçlü eksende, düşey yükler zayıf eksende taşınır." : "HE profiller gövdesi düşey yerleştirilmiştir; açık kesitte burulma yalnız St. Venant rijitliğiyle (çarpılma ihmal, tutucu) hesaba katılmıştır.") + $" Yanal burulmalı burkulma boyu {N(h.Lb / 1000)} m alınmıştır.",
                m.Orme ? "Kirişler kolon yüzlerine mafsallı mesnetlidir: her iki uçta dört başlık düğümü düşey ve yatay (cepheye dik) doğrultuda tutulmuş, kiriş ekseni doğrultusunda yalnız sol uçta bir düğüm tutulmuştur (sıcaklık ve kısalmaya serbest, burulmaya karşı tutulu)."
                       : "Kirişler kolon yüzlerine mafsallı (çatallı) mesnetlidir: iki uçta düşey, yatay ve burulma tutulu, eksen doğrultusunda yalnız sol uç tutulu.",
                (g.KonsolMafsal ? $"Konsollar ({o.KonsolX.Count} adet) alt kirişe mafsallı bağlıdır (kirişe kaynaklı lama + {h.FinN} {g.KonsolBulon} bulon; kökte moment aktarılmaz)" : $"Konsollar ({o.KonsolX.Count} adet) alt kirişin ön yüzüne ankastre bağlıdır") + $"; gergi konsola kiriş yüzünden {N(o.SGergi)} m'de, üst kirişin ön yüzüne {Kot(o.ZGergiUst)} kotunda bağlanır" + (g.Gergi == GergiTuru.Cubuk ? "; çubuk gergi yalnız çekmede çalışır (basınca geçtiği kombinasyonda modelden çıkarılır)." : g.GergiPimli ? "; boru gergi çekme ve basınç taşır, iki ucu pimli (damla kulak + çatal başlık, AISC D5)." : "; boru gergi çekme ve basınç taşır, uçlarından bağlantı levhalarına kaynaklıdır."),
                $"Aşıklar ({o.AsikY.Count} sıra) konsollar üzerinde sürekli kiriştir; uçlarda {N(Math.Max(o.KonsolX[0] - o.CamX0, o.CamX1 - o.KonsolX[^1]))} m konsol yapar.",
                $"Sistem uzay çerçeve olarak rijitlik yöntemiyle çözülmüştür ({m.N} düğüm, {m.Elemanlar.Count} eleman, düğümde 6 serbestlik). Eleman ağırlıkları %10 bağlantı payıyla alınmıştır.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Cizim(330, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["kesit"], 0.7));
        }

        private static void Yukler(PdfYazici p, MarkizHesap h)
        {
            var g = h.G; var m = h.M; var o = m.Geo; var kap = Kaplamalar.Bul(g.Kaplama);
            p.YeniSayfa();
            p.Baslik("3. YÜKLER", 12);
            p.Baslik("3.1. Sabit yükler (G)", 11);
            p.Deger("Kaplama", "gk", N(kap.Yuk), "kN/m²", kap.Ad);
            p.Deger("İlave sabit yük", "g'", N(g.IlaveSabit), "kN/m²", "cam tutucu profil, conta, aydınlatma");
            p.Deger("Markiz kaplama alanı", "A", N(m.CamAlani), "m²", $"{N(o.CamX1 - o.CamX0)} × {N(o.CamY1 - o.CamY0)} m");
            p.Deger("Çelik ağırlığı (%10 bağlantı payı ile)", "Gç", N(m.GCelik), "kN");
            p.Deger("Kaplama + ilave toplamı", "Gk", N(m.GCam), "kN");
            p.Baslik("3.2. Kar yükü (S)", 11);
            p.Deger("Kar bölgesi / rakım", "", $"{g.KarBolgesiNo} / {g.Rakim:0}", "m", $"TS 498:2021 Çizelge 3 ({KarTablosu.KotEtiket[KarTablosu.Satir(g.Rakim)]} m satırı)");
            p.Deger("Karakteristik kar yükü", "Sk", N(m.Sk), "kN/m²", $"{N(m.Sk0)} × {N(m.KarArtis)} (1000 m üstü artış)");
            if (g.KarBirikmesi)
            {
                p.Paragraf($"Markiz, yüksekliği {N(m.Hfark)} m daha fazla olan bina cephesine bitişiktir; TS EN 1991-1-3 5.3.6'ya göre rüzgârla biriken kar alınmıştır: μw = (b1 + b2)/(2h) ≤ γ·h/Sk, 0,8 ≤ μw ≤ 4 (b1 = {N(g.UstCatiGenislik)} m üst çatı, b2 = {N(o.CamY1 - o.CamY0)} m markiz, γ = 2 kN/m³). " +
                           $"Duvar dibinde μ = {N(m.MuW)}, ls = {N(m.Ls)} m boyunca doğrusal azalarak μ1 = 0,8'e iner.", 10);
                p.Deger("Duvar dibinde kar yükü", "s", N(m.MuW * m.Sk), "kN/m²", "μw·Sk");
                p.Deger("Markiz ucunda kar yükü", "s", N(m.Mu(o.CamY1) * m.Sk), "kN/m²");
            }
            else p.Deger("Kar yükü (μ1 = 0,8)", "s", N(0.8 * m.Sk), "kN/m²");
            p.Deger("Bakım (çatı hareketli) yükü", "Q", N(g.BakimYuku), "kN/m²", "kar ile birlikte alınmaz (ayrı kombinasyon)");
            p.Baslik("3.3. Rüzgâr yükü (W)", 11);
            if (g.RuzgarTS498) p.Deger("Emme basıncı (TS 498 Çizelge 4)", "q", $"{N(m.Qp, 2)} / {N(m.QpCephe, 2)}", "kN/m²", "markiz / cephe");
            else
            {
                p.Deger("Temel rüzgâr hızı / arazi", "vb,0", $"{g.RuzgarHizi:0} / {g.Arazi}", "m/s", "cdir = cseason = co = 1");
                p.Deger("Markiz tepe hız basıncı", "qp(ze)", N(m.Qp, 3), "kN/m²", $"ze = {N(m.EnM.Ze)} m, ce = {N(m.EnM.Ce)}");
                p.Deger("Cephe tepe hız basıncı", "qp(ze)", N(m.QpCephe, 3), "kN/m²", $"ze = {N(m.EnC.Ze)} m (cephe üstü), ce = {N(m.EnC.Ce)}");
            }
            var A = Hesaplar.CpNet(0, 1); var B = Hesaplar.CpNet(0, 2); var C = Hesaplar.CpNet(0, 3);
            p.Paragraf($"Markiz: TS EN 1991-1-4 Tablo 7.6 (eğim 0°, altı boş, φ = 0) yerel net basınç katsayıları uygulanmıştır: iç bölge A {N(A.Max, 1)} / {N(A.Min, 1)}, yan kenar şeritleri (b/10) B {N(B.Max, 1)} / {N(B.Min, 1)}, ön ve arka kenar şeritleri (d/10) C {N(C.Max, 1)} / {N(C.Min, 1)}. " +
                       "Aşağı (basınç, Wm+) ve yukarı (emme, Wm−) ayrı yük durumlarıdır. Bina cephesine bitişik markizde bu katsayılar güvenli taraftadır.", 10);
            p.Paragraf($"Cephe: dış basınç cpe = +{N(g.CpeBasinc, 1)} (iç emme −0,3 ile net +{N(g.CpeBasinc + 0.3, 1)}), dış emme cpe = {N(g.CpeEmme, 1)} (iç basınç +{N(g.Cpi, 1)} ile net {N(g.CpeEmme - g.Cpi, 1)}). " +
                       $"Cephe dikmeleri düşeyde sürekli kiriş kabul edilmiş, mesnetler: {string.Join(", ", m.CepheMesnet.Select(z => Kot(z)))}. Birim yayılı yük (1 kN/m) altında mesnet tepkileri: {m.CepheMesnetMetin}. " +
                       $"Buna göre alt kirişe {N(Math.Abs(m.CepheKatsayi[0]), 3)} m, üst kirişe {N(Math.Abs(m.CepheKatsayi[1]), 3)} m genişlikten gelen cephe rüzgârı çizgisel yük olarak ön başlıklara etkitilmiştir (Wc+ basınç, Wc− emme).", 10);
            p.Deger("Alt kirişe cephe rüzgârı (basınç / emme)", "wc", $"{N(m.QpCephe * (g.CpeBasinc + 0.3) * Math.Abs(m.CepheKatsayi[0]))} / {N(m.QpCephe * (Math.Abs(g.CpeEmme) + g.Cpi) * Math.Abs(m.CepheKatsayi[0]))}", "kN/m");
            p.Deger("Üst kirişe cephe rüzgârı (basınç / emme)", "wc", $"{N(m.QpCephe * (g.CpeBasinc + 0.3) * Math.Abs(m.CepheKatsayi[1]))} / {N(m.QpCephe * (Math.Abs(g.CpeEmme) + g.Cpi) * Math.Abs(m.CepheKatsayi[1]))}", "kN/m");
            p.Baslik("3.4. Deprem (E)", 11);
            p.Paragraf($"TBDY 2018 Bölüm 16 (mimari elemanlar) kapsamında eşdeğer deprem yükü: yatay Ex, Ey = {N(g.DepremYatay)}·W, konsol markiz için düşey Ez = ±{N(g.DepremDusey)}·W (W: zati yük). " +
                       $"Cephenin yatay deprem kuvveti ({N(g.CepheAgirlik)} kN/m² cephe ağırlığından) rüzgârdaki tepki katsayılarıyla kirişlere eklenmiştir. Doğrultular %100 + %30 kuralıyla birleştirilmiştir.", 10);
            p.Baslik("3.5. Yük durumu toplamları", 11);
            p.Tablo(new[] { "Durum", "Açıklama", "Toplam (kN)" },
                Enumerable.Range(0, 10).Select(i => new[] { MarkizModel.DurumAd[i], new[] { "Zati (çelik + kaplama)", "Kar (birikme dahil)", "Bakım yükü", "Markiz rüzgârı aşağı", "Markiz rüzgârı yukarı", "Cephe rüzgârı basınç (içe)", "Cephe rüzgârı emme (dışa)", "Deprem x (açıklık)", "Deprem y (cepheye dik, cephe dahil)", "Deprem z (düşey)" }[i], N(m.YukToplam[i], 2) }).ToList(),
                new[] { 60.0, 300, 120 });
        }

        private static void Kombinasyonlar(PdfYazici p, MarkizHesap h)
        {
            p.YeniSayfa();
            p.Baslik("4. YÜK KOMBİNASYONLARI", 12);
            p.Paragraf("ÇYTHYE 2016 5.3.1 (YDKT): 1,4G; 1,2G + 1,6S + 0,8W; 1,2G + 0,5S + 1,6W; 0,9G + 1,6W; 1,2G + 0,2S + E; 0,9G + E. S kar ya da bakım yüküdür. " +
                       "Rüzgârda markiz (aşağı / yukarı) ve cephe (basınç / emme) durumlarının dört birleşimi, depremde üç doğrultunun %100 + %30 birleşimleri işaret değişimleriyle alınmıştır. Kullanılabilirlik için servis kombinasyonları kullanılmıştır.", 10);
            p.Tablo(new[] { "Ad", "Kombinasyon", "Ad", "Kombinasyon" },
                Enumerable.Range(0, (h.Dayanim.Count + h.Servis.Count + 1) / 2).Select(i =>
                {
                    var l = h.Dayanim.Concat(h.Servis).ToList();
                    var a = l[i]; var b = i + (l.Count + 1) / 2 < l.Count ? l[i + (l.Count + 1) / 2] : null;
                    return new[] { a.Ad, a.Metin, b?.Ad ?? "", b?.Metin ?? "" };
                }).ToList(), new[] { 30.0, 225, 30, 225 }, null, 8);
        }

        private static void Cozum(PdfYazici p, MarkizHesap h)
        {
            var m = h.M; var o = m.Geo; var g = h.G;
            p.YeniSayfa();
            p.Baslik("5. ÇÖZÜM SONUÇLARI VE ŞEKİL DEĞİŞTİRMELER", 12);
            p.Paragraf("Her yük durumunda mesnet tepkileri toplamı yük toplamına eşittir (denge kontrolü). Servis kombinasyonlarında bulunan en büyük yer değiştirmeler:", 10);
            p.Deger(m.Orme ? "Alt örme kiriş düşey / yatay sehim" : "Alt kiriş düşey / yatay sehim", "δ", $"{N(h.SehimAltZ, 1)} / {N(h.SehimAltY, 1)}", "mm", $"sınır L/{g.KirisSehim:0} = {N(o.L * 1000 / g.KirisSehim, 1)} mm");
            p.Deger(m.Orme ? "Üst örme kiriş düşey / yatay sehim" : "Üst kiriş düşey / yatay sehim", "δ", $"{N(h.SehimUstZ, 1)} / {N(h.SehimUstY, 1)}", "mm", $"sınır L/{g.KirisSehim:0} = {N(o.L * 1000 / g.KirisSehim, 1)} mm");
            var ks = h.Tumu.First(e => e.Anahtar == "Konsol");
            p.Deger("Konsol uç sehimi (konsol eğilmesi + gergi uzaması)", "δk", N(h.SehimKonsol, 1), "mm", $"sınır Lk/{g.KonsolSehim:0} = {N(o.Lk * 1000 / g.KonsolSehim, 1)} mm");
            p.Deger("Markiz ucu toplam düşey yer değiştirme", "δ", N(h.SehimUc, 1), "mm", $"kiriş yer değiştirmeleri dahil; sınır Lk/{g.UcSehim:0} = {N(o.Lk * 1000 / g.UcSehim, 1)} mm");
            p.Deger("Aşık göreli sehimi", "δa", N(h.SehimAsik, 1), "mm", $"L/{g.AsikSehim:0}, uçta 2·Lu/{g.AsikSehim:0}");
            var gk = h.GergiKuvvet();
            p.Deger("Gergi kuvveti (çekme / basınç)", "N", $"{N(gk.Cekme)} / {N(gk.Basinc)}", "kN", $"{gk.KC} / {gk.KB}");
        }

        private static void KontrolTablosu(PdfYazici p, ElemanSonuc s)
        {
            p.Tablo(new[] { "Kontrol", "İstem", "Kapasite", "Birim", "Komb.", "Oran", "Sonuç" },
                s.Kontroller.Select(k => new[] { k.Ad, N(k.Istem, k.Birim == "" ? 3 : 2), N(k.Kapasite, 2), k.Birim, k.Kombinasyon, N(k.Oran, 2), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 212.0, 52, 55, 45, 58, 40, 54 }, (i, c) => c >= 5 && !s.Kontroller[i].Yeterli, 8.5);
            foreach (var k in s.Kontroller.Where(k => !string.IsNullOrEmpty(k.Not))) p.Paragraf("•  " + k.Not, 9.5, italik: true, girinti: 6, yasla: false);
            foreach (var n in s.Notlar) p.Paragraf("•  " + n, 9.5, italik: true, girinti: 6, yasla: false);
            p.Sonuc($"{s.Ad}: {s.Kesit} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
        }

        private static void Elemanlar(PdfYazici p, MarkizHesap h)
        {
            p.YeniSayfa();
            p.Baslik("6. ÇELİK ELEMANLARIN KONTROLÜ", 12);
            p.Paragraf("Kontroller her grubun en elverişsiz elemanı ve en elverişsiz kombinasyonu içindir. Eğilme + eksenel kuvvet etkileşimi ÇYTHYE 11.1: Pr/Pc ≥ 0,2 ise Pr/Pc + 8/9·(Mrx/Mcx + Mry/Mcy) ≤ 1, değilse Pr/2Pc + (Mrx/Mcx + Mry/Mcy) ≤ 1. " +
                       "Kutu profillerde yerel burkulma (ÇYTHYE 8, 9.8), konsolda yanal burulmalı burkulma (Lb = max(aşık aralığı; gergiye kadar olan bölüm; 2·gergi ötesi serbest uç), Cb = 1) ve gövde boşluklarında net kesit dikkate alınmıştır. Açık kesitli kirişlerde burulma AISC H3.3 (çarpılma normal gerilmesi dahil gerilme kontrolü), kapalı kesitlerde ÇYTHYE 11.3 ile kontrol edilmiştir.", 10);
            int no = 1;
            foreach (var s in h.Tumu.Where(e => e.Anahtar is "AltBaslik" or "AltOrgu" or "UstBaslik" or "UstOrgu" or "AltKiris" or "UstKiris" or "Konsol" or "UcSehim" or "Gergi" or "Asik" or "Capraz"))
            {
                p.Baslik($"6.{no++}. {s.Ad} — {s.Kesit}", 11);
                if (s.D.TryGetValue("KL", out var kl))
                    p.Paragraf($"Eleman sayısı {N(s.D["adet"], 0)}; belirleyici kesitte N = {N(s.D["N"])} kN, Mx = {N(s.D["Mx"])} kN·m, My = {N(s.D["My"])} kN·m; φPn = {N(s.D["phiPn"], 1)} kN, φMnx = {N(s.D["phiMnx"])} kN·m; KL = {N(kl, 0)} mm, KL/r = {N(s.D["KLr"], 1)}. " +
                               $"En büyük çekme {N(s.D["Nmax"])} kN, basınç {N(s.D["Nmin"])} kN.", 10);
                KontrolTablosu(p, s);
            }
        }

        private static void Baglantilar(PdfYazici p, MarkizHesap h)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("7. BAĞLANTILAR VE KAYNAKLAR", 12);
            p.Paragraf("Bulon dayanımları ÇYTHYE 13.3 (φ = 0,75; Fnt = 0,75·Fub, Fnv = 0,45·Fub, diş kesme düzleminde), çekme + kesme etkileşimi 13.3.7; köşe kaynağı φ·0,6·FEXX·a·L (a: kaynak kalınlığı). " +
                       (g.KonsolMafsal ? $"Konsol bağlantısı mafsallıdır: bulon grubu V, N ve V·e (e = {N(h.FinE, 0)} mm) etkisinde kontrol edilmiştir." : m.Orme ? "Konsol alın levhasında bulon sıraları alt kirişin altında ve üstündedir." : "Konsol alın levhası kiriş ön yüzüne çevre köşe kaynağıyla bağlanır (kaynak grubu elastik yöntemle)."), 10);
            int no = 1;
            foreach (var s in h.Tumu.Where(e => e.Anahtar is "KonsolBag" or "Kaynak" or "AsikBag" || e.Anahtar.StartsWith("GergiBag") || e.Anahtar.StartsWith("MesnetBag"))) { p.Baslik($"7.{no++}. {s.Ad}", 11); KontrolTablosu(p, s); }
        }

        private static void MesnetBolum(PdfYazici p, MarkizHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("8. KİRİŞ MESNETLERİ: LEVHA VE KİMYASAL ANKRAJ", 12);
            p.Paragraf("Alt ve üst kiriş mesnetleri kendi kuvvetleriyle ayrı ayrı tasarlanmıştır; her düzen iki kolonda (sol / sağ) aynıdır. Levha kolon yan yüzüne, kolon ortasına oturur; mesnet kuvvetleri kiriş uç düğümlerinin tepkilerinden levha merkezine indirgenmiştir (çekme, iki kesme, burulma). Beton çatlamış kabul edilmiştir.", 10);
            for (int k = 0; k < 2; k++)
            {
                var s = h.Mesnetler[k]; var z = h.Duzenler[k];
                p.Baslik($"8.{k + 1}. {(k == 0 ? "Alt" : "Üst")} kiriş mesnedi — {z.Tanim}", 11);
                p.Paragraf($"{z.Nc} sütun × {z.Nr} sıra ankraj, yatay aralık {N(z.Sy, 0)} mm; kolon kenarına ca = {N(s.D["ca"], 0)} mm, uzak sütun {N(s.D["caFar"], 0)} mm. Düzen {(g.AnkrajOto ? "tüm kontrolleri sağlayan en ekonomik seçenek olarak program tarafından seçilmiştir" : "girilen değerlere göre kontrol edilmiştir")}.", 10);
                p.Deger("Tek ankraj beton koni dayanımı", "Nb", N(s.D["Nb"], 1), "kN", $"kc = 7, hef = {N(s.D["hef"], 0)} mm, fck = {N(s.D["fck"], 0)} MPa");
                p.Deger("Grup koni dayanımı", "Ncbg", N(s.D["Ncbg"], 1), "kN", $"ANc/ANco = {N(s.D["ANc"] / s.D["ANco"])}, ψed,N = {N(s.D["psiEd"])}");
                p.Deger("Grup aderans dayanımı", "Nag", N(s.D["Nag"], 1), "kN", $"τ = {N(s.D["tau"], 1)} MPa, cNa = {N(s.D["cNa"], 0)} mm");
                p.Deger("Kenara doğru kesme kopması (yakın / uzak sütun)", "Vcbg", $"{N(s.D["Vyak"], 1)} / {N(s.D["Vuzak"], 1)}", "kN", $"ca1 = {N(s.D["ca"], 0)} / {N(s.D["caFar"], 0)} mm, ha = {N(s.D["ha"], 0)} mm");
                p.Deger("Kaldıraçlı kopma", "Vcpg", N(s.D["Vcp"], 1), "kN", "kcp = 2");
                KontrolTablosu(p, s);
            }
            var hr = KimyasalHarclar.Bul(g.KimyasalHarc);
            p.Paragraf($"Kimyasal harç: {hr.Ad}; ETA belgesinde çatlamış beton aderans dayanımı τRk,cr ≥ {N(hr.Tau, 1)} MPa olmalıdır (ör. {hr.Urunler}). Delme öncesi kolon donatısı taranmalı, donatı kesilmemelidir.", 10, italik: true);
        }

        private static void KolonYukleri(PdfYazici p, MarkizHesap h)
        {
            var m = h.M;
            p.YeniSayfa();
            p.Baslik("9. KOLONLARA AKTARILAN YÜKLER (KARAKTERİSTİK)", 12);
            p.Paragraf("Yük durumlarına göre her mesnet levhasının merkezinde kolona aktarılan kuvvetler (karakteristik, katsayısız). N: kolondan dışarı çekme (+), Vy: cepheye dik yatay (+ dışarı), düşey yük: kolona aşağı (+), Mx: burulma. Betonarme kolon kontrolünde kullanılacaktır.", 10);
            var sat = new List<string[]>();
            var tum = h.MesnetKuvvetleri(Enumerable.Range(0, 10).Select(i => new Komb(MarkizModel.DurumAd[i], new double[10])), k => h.DurumR[Array.IndexOf(MarkizModel.DurumAd, k.Ad)]);
            foreach (var grp in tum.GroupBy(q => q.Ad))
                foreach (var q in grp) sat.Add(new[] { q.Ad, q.Komb, N(q.N), N(q.Vy), N(q.Vz), N(q.Mx, 3) });
            p.Tablo(new[] { "Mesnet", "Durum", "N (kN)", "Vy (kN)", "Düşey yük ↓ (kN)", "Mx (kN·m)" }, sat, new[] { 170.0, 50, 60, 60, 80, 70 }, null, 8);
        }

        private static void Metraj(PdfYazici p, MarkizPafta pafta)
        {
            p.YeniSayfa();
            p.Baslik("10. METRAJ", 12);
            p.Tablo(new[] { "Poz", "Tanım", "Adet", "Boy (mm)", "Ağırlık (kg)" },
                pafta.Metraj.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString(), q.Boy > 0 ? (q.Boy * 1000).ToString("0", Tr) : "—", N(q.Kg, 1) }).Append(new[] { "", "TOPLAM", "", "", N(pafta.CelikKg, 1) }).ToList(),
                new[] { 40.0, 300, 40, 60, 70 }, null, 8.5);
            p.Tablo(new[] { "Poz", "Bağlantı elemanı", "Adet" }, pafta.Baglanti.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString() }).ToList(), new[] { 40.0, 410, 60 }, null, 8.5);
            p.Baslik("Boya metrajı", 11);
            p.Tablo(new[] { "Tanım", "Dış (m²)", "Dış + iç (m²)" },
                pafta.Boya.Select(b => new[] { b.Tanim, N(b.Dis, 1), N(b.IcDis, 1) }).Append(new[] { "TOPLAM", N(pafta.Boya.Sum(b => b.Dis), 1), N(pafta.Boya.Sum(b => b.IcDis), 1) }).ToList(),
                new[] { 330.0, 90, 90 }, null, 8.5);
        }

        private static void Sonuc(PdfYazici p, MarkizHesap h)
        {
            p.YeniSayfa();
            p.Baslik("11. SONUÇ", 12);
            p.Tablo(new[] { "Kontrol grubu", "Kesit / düzen", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.Tumu.Select(e => new[] { e.Ad, e.Kesit.Length > 44 ? e.Kesit[..44] + "…" : e.Kesit, (e.Belirleyici?.Ad ?? "").Length > 52 ? e.Belirleyici.Ad[..52] + "…" : e.Belirleyici?.Ad ?? "", N(e.Oran, 2), e.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 130.0, 130, 170, 36, 50 }, (i, c) => c >= 3 && !h.Tumu[i].Yeterli, 8);
            p.Sonuc(h.HepsiYeterli ? "Çelik markiz ve cephe kirişleri, seçilen kesit ve bağlantılarla tüm dayanım ve kullanılabilirlik kontrollerini sağlamaktadır."
                                   : "Yetersiz kontrol bulunmaktadır; kesit ya da bağlantı düzeni değiştirilmelidir.", h.HepsiYeterli);
            p.Paragraf("Cephe sistemi (dikmeler, cam, kapılar ve bağlantıları) bu raporun kapsamı dışındadır. Mevcut kolonların Bölüm 9'daki yükleri taşıması betonarme projesinde kontrol edilecektir. İmalattan önce tüm ölçüler yerinde kontrol edilmelidir.", 10, italik: true);
        }
    }

    internal static partial class Program
    {
        static partial void RaporYaz(MarkizHesap h, string pdf, System.Text.StringBuilder log)
        {
            try { MarkizRapor.Uret(h, pdf, false); log.AppendLine("PDF: " + pdf); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
        }
    }
}
