using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikMerdiven
{
    /// <summary>Çelik merdiven statik hesap raporu (PDF). Görünüm çelik çatı / GES raporlarıyla aynı dil.</summary>
    public static class MerdivenRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Kot(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Tr);

        private static string ProjeAdi(MerdivenGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add($"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.MerdivenAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(MerdivenHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz eleman var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Kesit / ankraj seçimini değiştirin veya \"Yeterli kesitleri öner\"i kullanın; yetersiz eleman içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Çelik merdiven taşıyıcı sistemi   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = Bos(g.Blok, ""),
            };
            p.Belge.Info.Title = $"Çelik Merdiven Statik Hesap Raporu {g.MerdivenAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;

            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(230);
            Konu(p, h);
            Sistem(p, h, pafta);
            Yukler(p, h);
            Cozum(p, h);
            Kesitler(p, h);
            Kirisler(p, h);
            Kolonlar(p, h);
            Basamak(p, h);
            Baglantilar(p, h);
            Stabilite(p, h);
            Kullanilabilirlik(p, h);
            Metraj(p, pafta);
            Sonuc(p, h);   // görünüş / detay ekleri rapora konmaz (çizimler paftada)
            p.Kaydet(yol);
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
                p.Metin(e, PdfYazici.P(7.4), Renk.Gri, x + 3 * mm, yy + 0.4);
                var f = PdfYazici.P(8.6, true);
                while (f.Size > 6.5 && G.MeasureString(d, f).Width > w * 0.60 - 3 * mm) f = PdfYazici.P(f.Size - 0.3, true);
                p.Metin(d, f, Renk.Koyu, x + w * 0.40, yy, w * 0.60 - 3 * mm);
                yy += sh;
                G.DrawLine(new XPen(Renk.Cizgi, 0.5), x + 3 * mm, yy - 1.4 * mm, x + w - 3 * mm, yy - 1.4 * mm);
            }
            return h;
        }

        private static void Kapak(PdfYazici p, MerdivenHesap h, MerdivenPafta pafta)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa(false);
            var G = p.Gfx;
            double En = p.Sayfa.Width.Point, K = PdfYazici.Sol, gen = En - 2 * K, mm = PdfYazici.Mm;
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
            double y = 54 * mm;
            G.DrawRectangle(Renk.F(Renk.Turuncu), K, y + 1.5 * mm, 1.8 * mm, 23 * mm);
            p.Metin("ÇELİK MERDİVEN TAŞIYICI SİSTEMİ", PdfYazici.P(24, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(24, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(13, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"ÇYTHYE 2016 (YDKT)   ·   TS 498   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;

            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "MERDİVEN", K, y, sw, new[]
            {
                ("Merdiven", Bos(Up(g.MerdivenAdi))),
                ("Alt kot / üst kot", $"{Kot(g.AltKot)} / {Kot(g.AltKot + g.KatYuksekligi)} m"),
                ("Rıht", $"{m.Rihtlar.Count} × {N(m.RihtH * 100, 2)} cm"),
                ("Kol sayısı / sahanlık", $"{m.Kollar.Count(k => k.BasamakSayisi > 0)} kol / {m.Bolgeler.Count(b => b.Sahanlik && b.Ad.StartsWith("Sahanlık"))} sahanlık"),
                ("Kol genişliği", $"{N(m.Kollar.Max(k => k.Genislik) * 100, 0)} cm"),
            });
            double h2 = Kart(p, "TAŞIYICI SİSTEM", K + sw + 6 * mm, y, sw, new[]
            {
                ("Limonluk kirişi", m.Limon.Ad),
                ("Sahanlık kirişi", m.Sahanlik.Ad),
                ("Kolon", m.Kolonlar.Count > 0 ? $"{m.Kolonlar.Count} × {m.Kolon.Ad}" : "—"),
                ("Çelik / beton", $"{m.Celik.Ad} / {g.Beton}"),
                ("Çelik ağırlığı", $"{N(pafta.CelikKg, 0)} kg"),
            });
            y += Math.Max(h1, h2) + 6 * mm;
            double h3 = Kart(p, "PROJE", K, y, gen, new[]
            {
                ("Yapı sahibi", Bos(Up(g.YapiSahibi))),
                ("Yer", string.IsNullOrWhiteSpace(g.Il) ? "—" : $"{Up(g.Il)} / {Up(g.Ilce)}   {(string.IsNullOrWhiteSpace(g.Ada) ? "" : $"{g.Ada} ada {g.Parsel} parsel")}"),
                ("Hazırlayan", $"{Bos(g.Hazirlayan)}{(string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : "  ·  " + g.HazirlayanMuhendis)}"),
            });
            y += h3 + 8 * mm;
            // plan görünüşü
            var plan = pafta.Gorunusler["plan"];
            double kalan = p.Sayfa.Height.Point - y - 22 * mm;
            if (kalan > 60) CizimPdf.Ciz(G, new XRect(K, y, gen, kalan), plan, 0.8);
        }

        private static void Konu(PdfYazici p, MerdivenHesap h)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu yapı")} kapsamındaki çelik merdivenin taşıyıcı sistem hesabını içerir. Merdiven {Kot(g.AltKot)} m kotundan " +
                       $"{Kot(g.AltKot + g.KatYuksekligi)} m kotuna {m.Rihtlar.Count} rıht ({N(m.RihtH * 100, 2)} cm) ile çıkmaktadır. Geometri, hazırlanan altlık planından " +
                       "(basamak çizgileri, çıkış yolu, limonluk kirişi / kiriş eksenleri, kolon ve mesnet noktaları) okunmuş; kotlar kat yüksekliğinin rıht sayısına bölünmesiyle elde edilmiştir.");
            p.Baslik("1.1. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                "ÇYTHYE 2016 — Çelik Yapıların Tasarım, Hesap ve Yapımına Dair Esaslar (Yük ve Dayanım Katsayıları ile Tasarım, YDKT)",
                "TS 498 — Yapı Elemanlarının Boyutlandırılmasında Alınacak Yüklerin Hesap Değerleri",
                "TS EN 10219 / TS EN 10279 — Soğuk şekillendirilmiş kutu profiller / sıcak haddelenmiş U profiller",
                "ACI 318 Bölüm 17 — Betona ankraj (beton koni kopması, kaldıraçlı kopma)",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.2. Malzeme", 11);
            p.Deger("Yapı çeliği akma dayanımı", m.Celik.Ad, N(m.Celik.Fy, 0), "MPa", $"Fu = {N(m.Celik.Fu, 0)} MPa, E = 200 000 MPa");
            p.Deger("Beton (mesnet)", g.Beton, "", "", "ankraj hesabında çatlamış beton kabulü");
            p.Deger("Ankraj saplaması çekme dayanımı", g.AnkrajSinifi, g.AnkrajSinifi switch { "4.6" => "400", "8.8" => "800", "10.9" => "1000", _ => "500" }, "MPa", "kimyasal ankraj; gömme derinliği beton kalınlığına göre");
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); p.Deger("Kimyasal harç aderans dayanımı", "τRk,cr", N(hr.Tau, 1), "MPa", hr.Ad + " (çatlamış beton)"); }
            p.Deger("Kaynak elektrodu dayanımı", "E42", "420", "MPa", $"köşe kaynağı a = 0,7·t_min ({h.Kaynak.Kesit.Replace(" (0,7·t)", "").Replace("a = ", "")})");
            p.Baslik("1.3. Hesap yöntemi ve kabuller", 11);
            foreach (var s in new[]
            {
                "Taşıyıcı sistem uzay çubuk (çerçeve) modeli olarak rijitlik yöntemiyle çözülmüştür; her düğümde 6 serbestlik vardır. Çubuklar yaklaşık " + N(g.AgBoyu * 100, 0) + " cm'lik parçalara bölünmüş, yükler düğümlere aktarılmıştır.",
                "Limonluk kirişi ve sahanlık kirişleri birbirine ve kolonlara rijit (çevre kaynaklı) bağlıdır. " + (g.KolonAyagiAnkastre ? "Kolon ayakları ankastre" : "Kolon ayakları mafsallı") + ", betona mesnetlenen kiriş uçları " + (g.MesnetAnkastre ? "ankastre" : "mafsallı") + " kabul edilmiştir.",
                "Limonluk kirişi çalışma hattı, kolun ilk rıhtında alt sahanlık (ya da döşeme), son rıhtında üst sahanlık kotundadır; sahanlık kirişleri yataydır.",
                (g.KirisCizgisiDisYuz ? "Altlıktaki kiriş çizgileri kirişin dış yüzüdür (basamak kenarı hizası); kirişler merdiven içine doğru yarım genişlik kaydırılarak modellenmiştir. " : "") + (g.BetonRihtSayisi > 0 ? $"Altlıkta çizilmeyen ilk {g.BetonRihtSayisi} rıht betonarmedir; çelik merdiven bu rıhtların üstünden başlar. Limonluk kirişleri, ilk çelik rıhtın hemen gerisinde, beton rıhtları karşılayan ve limonluk kirişiyle aynı kesitteki düşey ayakla döşemeye mesnetlenir. " : "") + (g.BasamakYeri == BasamakYeri.LimonArasinda ? "Limonluk kirişinin betonarme kirişe bağlandığı uçta limonluk kirişi üst kenarı kiriş üstü hizasında yatay kırılır; alın ve taban levhaları limonluk kirişi kesitinden her yanda en az 20 mm büyüktür (çevre kaynağı). Limonluk kirişi kırık noktaları tam nüfuziyetli küt kaynaklıdır; köşe kaynağı kontrolü yalnız uç birleşimlerinde yapılmıştır. " : "") + (g.BasamakYeri == BasamakYeri.LimonArasinda ? "Çelik basamaklar köşebentlerle iki limonluk kirişine kaynaklı olduğundan limonluk kirişlerini birbirine bağlayan çubuklar olarak modele girmiştir (yükleri yüzey yükü olarak ayrıca alınmıştır). " : "") + (g.BasamakYeri == BasamakYeri.LimonArasinda ? $"Basamaklar ve sahanlık sacı limonluk kirişlerinin arasındadır (yanak): kiriş üst kenarı basamak burun çizgisinin / sahanlık yüzeyinin {g.LimonUstPayi:0} mm üstündedir; basamak uçları limonluk kirişi gövdesine {g.BasamakKosebent} köşebentle bağlıdır. Yük limonluk kirişinin iç yüzüne etkidiğinden kayma merkezine göre dışmerkezlik burulması düğüm momenti olarak modele eklenmiştir. " : "") + (g.BasamakYeri == BasamakYeri.TekOmurga ? "Tek omurga: her kolun ortasında tek limonluk kirişi (omurga) vardır; basamak ve sahanlık yükleri kama guseler ve yükseltmeyle omurga eksenine taşınır, yükün eksene uzaklığından doğan burulma düğüm momenti olarak modele eklenmiştir. Hareketli yük ayrıca omurganın yalnız bir yanında (tek yan yükleme) ayrı yük durumları olarak alınmıştır (Y: 1,2G + 1,6Q tek yan; S: G + Q tek yan). " : "")
                + (h.Zemin != null
                    ? $"Merdiven {g.KatSayisi} kattır: en alt kat {(h.IlkBaslangic == Baslangic.DosemeUstu ? "döşeme" : "temel")} üstünden başlar (limonluk kirişi ilk rıhtta taban levhasıyla oturur; alt kat sahanlığı yoktur), üstteki {g.KatSayisi - 1} kat aynı (tip) kat arası merdivendir. Tip kat ve zemin kat ayrı ayrı hesaplanmış; zemin kat sonuçları \"Zemin kat –\" önekiyle verilmiştir. Metraj zemin kat + {g.KatSayisi - 1} tip kattır. "
                    : (h.IlkBaslangic != Baslangic.KatArasi ? $"Merdiven {(h.IlkBaslangic == Baslangic.DosemeUstu ? "döşeme" : "temel")} üstünden başlar: limonluk kirişi ilk rıhtta taban levhasıyla oturur. " : "Merdiven kat arasıdır: alt kat sahanlığındaki betonarme mesnetler kullanılmıştır. ")
                      + (g.KatSayisi > 1 ? $"Aynı (tip) merdiven {g.KatSayisi} katta tekrarlanır; hesap bir kat için yapılmış, metraj {g.KatSayisi} kat için verilmiştir. " : ""))
                + (m.Kolonlar.Any(k => k.Bas != null) ? "Ara sahanlık kolonları alt kat betonarme kirişinin üstüne oturur, sahanlıktan geçerek üst kattaki aynı kesitli kirişin altına mesnetlenir (boy = kat yüksekliği − kiriş yüksekliği); iki uç da mafsallıdır, levhalar kiriş genişliğini aşmaz. " : "")
                + "Basamak ve sahanlık yükleri, yüzeyin her noktasından en yakın kirişe aktarılmıştır" + (g.BasamakYeri == BasamakYeri.TekOmurga ? "." : " (basamaklar iki limonluk kirişi arasında basit kiriş olarak çalışır)."),
                "Hareketli yük ve kaplama yükü yatay izdüşüm alanı üzerinden alınmıştır.",
                g.DepremKatsayisi > 0 ? $"Deprem etkisi, ağırlığın (G + 0,3Q) {N(g.DepremKatsayisi, 2)} katı yatay eşdeğer yük olarak iki doğrultuda ayrı ayrı uygulanmıştır." : "Deprem katsayısı girilmemiştir; stabilite ve yatay yük etkisi için ağırlığın (G + 0,3Q) %10'u yatay yük olarak iki doğrultuda ayrı ayrı uygulanmıştır (yatay kuvvetler mesnet ankrajlarıyla betonarme sisteme aktarılır).",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            var uyari = m.A.Uyarilar.Concat(m.Uyarilar).ToList();
            if (uyari.Count > 0)
            {
                p.Baslik("1.4. Altlık okuma notları", 11);
                foreach (var u in uyari) p.Paragraf("•  " + u, 10.5, girinti: 6, yasla: false);
            }
        }

        private static void Sistem(PdfYazici p, MerdivenHesap h, MerdivenPafta pafta)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("2. TAŞIYICI SİSTEM VE GEOMETRİ", 12);
            p.Cizim(330, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["plan"], 0.8));
            p.Bosluk(4);
            p.Baslik("2.1. Kollar ve sahanlıklar", 11);
            p.TabloS(new[] { "Kol", "Rıht no", "Basamak", "Basamak gen. (cm)", "Kol gen. (cm)", "Alt kot", "Üst kot", "Eğim (°)" },
                m.Kollar.Select(k => new[] { k.No.ToString(), $"{k.IlkRiht + 1} – {k.SonRiht + 1}", k.BasamakSayisi.ToString(), N(k.BasamakGen * 100, 1), N(k.Genislik * 100, 0), Kot(k.Z0), Kot(k.Z1), N(k.EgimDerece, 1) }).ToList(),
                new[] { 40.0, 65, 55, 85, 70, 60, 60, 60 });
            p.TabloS(new[] { "Sahanlık", "Kot (m)", "Alan (m²)" },
                m.Bolgeler.Where(b => b.Sahanlik).Select(b => new[] { b.Ad, Kot(b.Kot), N(b.Alan, 2) }).ToList(), new[] { 150.0, 90, 90 });
            double hb = m.RihtH * 100, bb = m.Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Average() * 100;
            p.Deger("Rıht yüksekliği", "h", N(hb, 2), "cm", $"{N(g.KatYuksekligi, 2)} m / {m.Rihtlar.Count}");
            p.Deger("Adım bağıntısı", "2h + b", N(2 * hb + bb, 1), "cm", "uygun aralık 60 – 65 cm" + (2 * hb + bb is < 59.5 or > 65.5 ? "  (aralık dışında)" : ""));
            p.YeniSayfa();
            p.Baslik("2.2. Çubuk elemanlar", 11);
            p.Cizim(300, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["izometri"], 0.8));
            p.TabloS(new[] { "Eleman", "Tür", "Kesit", "Boy (m)", "Kalıcı yük (kN)", "Hareketli yük (kN)" },
                m.Hatlar.Select(x => new[] { x.Ad, x.Egimli ? "Limonluk kirişi" : "Sahanlık kirişi", string.Join(" / ", x.Elemanlar.Select(e => e.K.Ad).Distinct()), N(x.Boy, 2), N(x.YukG, 2), N(x.YukQ, 2) })
                 .Concat(m.Kolonlar.Select(k => new[] { k.Ad, "Kolon", k.K.Ad, N(k.Boy, 2), "—", "—" })).ToList(),
                new[] { 55.0, 90, 100, 65, 95, 95 });
            p.Paragraf("Kalıcı ve hareketli yük sütunları, basamak / sahanlık yüzeylerinden ve korkuluktan ilgili kirişe aktarılan toplam yüktür (kiriş öz ağırlığı hariç).", 10, italik: true);
            p.TabloS(new[] { "Mesnet", "Tür", "x (m)", "y (m)", "Kot (m)", "Bağlantı" },
                m.Dugumler.Where(d => d.Mesnet != null).Select(d => new[] { d.Ad, d.Mesnet, N(d.P.X, 2), N(d.P.Y, 2), Kot(d.P.Z), d.Ankastre ? "ankastre" : "mafsallı" }).ToList(),
                new[] { 55.0, 110, 65, 65, 70, 90 });
        }

        private static void Yukler(PdfYazici p, MerdivenHesap h)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("3. YÜKLER VE KOMBİNASYONLAR", 12);
            p.Baslik("3.1. Kalıcı yükler (G)", 11);
            p.Deger("Çelik profil öz ağırlığı", "G1", N(m.WG1, 2), "kN", "kesit kataloğundaki birim ağırlıklardan");
            p.Deger(g.BasamakTipi == BasamakTipi.BukmeSac ? "Basamak sacı" : "Hazır basamak", "g_b", N(m.BasamakG, 3), "kN/m²",
                    g.BasamakTipi == BasamakTipi.BukmeSac ? $"78,5 kN/m³ × {N(g.BasamakSacT, 0)} mm × (basamak + büküm) / basamak" : "girilen değer");
            p.Deger("Kaplama", "g_k", N(g.KaplamaYuku, 2), "kN/m²", (g.KaplamaTuru ?? "") + (g.RihtKapli ? "; rıhtlar da kaplı" : "") + (g.KaplamaKalinligi > 0 ? $"; kalınlık {N(g.KaplamaKalinligi, 0)} mm (çelik sac üstü bitmiş kotun bu kadar altında)" : ""));
            p.Deger("Korkuluk (kenar kirişlerde)", "g_kor", N(g.KorkulukYuku, 2), "kN/m");
            p.Deger("Basamak + kaplama + korkuluk toplamı", "G2", N(m.WBasamak + m.WKaplama + m.WKorkuluk, 2), "kN", $"{N(m.WBasamak, 2)} + {N(m.WKaplama, 2)} + {N(m.WKorkuluk, 2)}");
            p.Deger("Toplam kalıcı yük", "G", N(m.WG1 + m.WBasamak + m.WKaplama + m.WKorkuluk, 2), "kN", "", true);
            p.Baslik("3.2. Hareketli yük (Q)", 11);
            p.Deger("Merdiven hareketli yükü", "q", N(g.HareketliYuk, 2), "kN/m²", "TS 498 (konut 3,5 – diğer yapılar 5,0 kN/m²)");
            p.Deger("Yüklü alan (yatay izdüşüm)", "A", N(m.ToplamAlan, 2), "m²", "basamaklar + sahanlıklar");
            p.Deger("Toplam hareketli yük", "Q", N(m.WQ, 2), "kN", "", true);
            {
                p.Baslik("3.3. Yatay yük (E)", 11);
                p.Deger("Yatay yük katsayısı", "c", N(h.YatayKatsayi, 2), "", "E = c · (G + 0,3Q); x ve y doğrultularında ayrı ayrı");
                p.Deger("Toplam yatay yük", "E", N(h.YatayKatsayi * (m.WG1 + m.WBasamak + m.WKaplama + m.WKorkuluk + 0.3 * m.WQ), 2), "kN");
            }
            p.Baslik("3.4. Yük kombinasyonları", 11);
            p.TabloS(new[] { "Kombinasyon", "Tanım", "Kullanım" },
                h.Dayanim.Select(k => new[] { k.Ad, k.Metin, "dayanım (ÇYTHYE 5.3.1)" }).Concat(h.Servis.Select(k => new[] { k.Ad, k.Metin, "kullanılabilirlik (sehim)" })).ToList(),
                new[] { 90.0, 200, 170 });
        }

        private static void Cozum(PdfYazici p, MerdivenHesap h)
        {
            var m = h.M;
            p.Baslik("4. ÇÖZÜM SONUÇLARI", 12);
            p.Deger("Düğüm sayısı", "", m.Dugumler.Count.ToString(), "", "uzay çerçeve, rijitlik yöntemi");
            p.Deger("Çubuk sayısı", "", m.Elemanlar.Count.ToString(), "");
            double rg = h.Tepkiler.Sum(t => t.G[2]), rq = h.Tepkiler.Sum(t => t.Q[2]);
            p.Deger("Denge kontrolü (G)", "ΣRz", N(rg, 2), "kN", $"toplam yük {N(m.WG1 + m.WBasamak + m.WKaplama + m.WKorkuluk, 2)} kN");
            p.Deger("Denge kontrolü (Q)", "ΣRz", N(rq, 2), "kN", $"toplam yük {N(m.WQ, 2)} kN");
            p.Baslik("4.1. Mesnet tepkileri", 11);
            p.TabloS(new[] { "Mesnet", "Rx", "Ry", "Rz", "Rx", "Ry", "Rz", "N min", "N maks", "V maks" },
                h.Tepkiler.Select(t => new[] { $"{t.D.Ad}", N(t.G[0], 2), N(t.G[1], 2), N(t.G[2], 2), N(t.Q[0], 2), N(t.Q[1], 2), N(t.Q[2], 2), N(t.NMin, 2), N(t.NMax, 2), N(t.VMax, 2) }).ToList(),
                new[] { 55.0, 48, 48, 48, 48, 48, 48, 55, 55, 55 }, null, 9, new[] { "", "G (kN)          ·          Q (kN)          ·          tasarım değerleri (kN)" });
            p.Paragraf("Rx, Ry, Rz: yük durumlarına göre mesnet tepkileri (Rz yukarı +). N: beton yüzeyine dik tasarım kuvveti (basınç +, çekme −); V: yüzeye paralel tasarım kuvveti. " +
                       "Döşemeye ve kolon ayağına oturan mesnetlerde yüzey yatay, betonarme kiriş / perde mesnedinde düşeydir.", 10, italik: true);
            p.Baslik("4.2. Eleman iç kuvvetleri (zarf)", 11);
            var satir = new List<string[]>();
            foreach (var grup in m.Hatlar.Select(x => (Ad: x.Ad, E: x.Elemanlar)).Concat(m.Kolonlar.Select(k => (Ad: k.Ad, E: k.Elemanlar))))
            {
                double nmin = 0, nmax = 0, v = 0, mx = 0, my = 0, t = 0;
                foreach (var e in grup.E)
                    foreach (var k in h.Dayanim)
                    {
                        var f = h.Kuvvet(e, k);
                        foreach (bool j in new[] { false, true })
                        {
                            var u = MerdivenHesap.Uc(f, j);
                            nmin = Math.Min(nmin, u.N); nmax = Math.Max(nmax, u.N); v = Math.Max(v, Math.Max(u.Vz, u.Vy)); mx = Math.Max(mx, u.My); my = Math.Max(my, u.Mz); t = Math.Max(t, u.T);
                        }
                    }
                satir.Add(new[] { grup.Ad, N(nmin, 2), N(nmax, 2), N(v, 2), N(mx, 2), N(my, 2), N(t, 2) });
            }
            p.TabloS(new[] { "Eleman", "N min (kN)", "N maks (kN)", "V maks (kN)", "Mx maks (kN·m)", "My maks (kN·m)", "T maks (kN·m)" }, satir, new[] { 60.0, 70, 70, 70, 80, 80, 80 });
            p.Paragraf("N: eksenel kuvvet (çekme +, basınç −); Mx: güçlü eksen (düşey yük) eğilmesi; My: zayıf eksen eğilmesi; T: burulma. Değerler tüm dayanım kombinasyonlarının zarfıdır.", 10, italik: true);
        }

        private static void Kesitler(PdfYazici p, MerdivenHesap h)
        {
            var m = h.M;
            p.Baslik("5. KESİT ÖZELLİKLERİ VE DAYANIMLARI", 12);
            var ks = new[] { m.Limon, m.Sahanlik, m.Kolon }.Concat(m.Hatlar.Select(x => x.K)).Concat(m.Kolonlar.Select(x => x.K)).GroupBy(k => k.Ad).Select(x => x.First()).ToList();
            p.TabloS(new[] { "Kesit", "A (cm²)", "G (kg/m)", "Ix (cm⁴)", "Iy (cm⁴)", "Zx (cm³)", "Zy (cm³)", "ix (cm)", "iy (cm)", "J (cm⁴)" },
                ks.Select(k => new[] { k.Ad, N(k.A / 100, 2), N(k.G, 2), N(k.Ix / 1e4, 1), N(k.Iy / 1e4, 1), N(k.Zx / 1e3, 1), N(k.Zy / 1e3, 1), N(k.Rx / 10, 2), N(k.Ry / 10, 2), N(k.J / 1e4, 1) }).ToList(),
                new[] { 80.0, 46, 46, 50, 50, 48, 48, 44, 44, 50 });
            p.TabloS(new[] { "Kesit", "Sınıf", "φMnx (kN·m)", "φMny (kN·m)", "φVnx (kN)", "φVny (kN)", "φTn (kN·m)", "φFy·A (kN)" },
                ks.Select(k => { var d = new KesitDayanim(k, m.Celik); return new[] { k.Ad, d.Sinif, N(0.9 * d.Mnx / 1e6, 2), N(0.9 * d.Mny / 1e6, 2), N(0.9 * d.Vnx / 1e3, 1), N(0.9 * d.Vny / 1e3, 1), N(0.9 * d.Tn / 1e6, 2), N(0.9 * d.Cekme / 1e3, 1) }; }).ToList(),
                new[] { 80.0, 95, 60, 60, 55, 55, 55, 55 });
            p.Paragraf("Dayanım katsayıları: eğilme, kesme, basınç ve çekme akması için φ = 0,90. Kutu kesitte eğilme ÇYTHYE 9.8, kesme 10.2, burulma 11.3; U profilde eğilme 9.2 (yanal burulmalı burkulma dahil) ve 9.6, kesme 10.2'ye göre hesaplanmıştır. " +
                       "U profil limonluk kirişlerinde yanal tutulu boy basamak aralığıdır.", 10, italik: true);
        }

        private static void KontrolTablosu(PdfYazici p, ElemanSonuc s)
        {
            p.TabloS(new[] { "Kontrol", "İstem", "Kapasite", "Birim", "Komb.", "Oran", "Sonuç" },
                s.Kontroller.Select(k => new[] { k.Ad, N(k.Istem, k.Birim == "" ? 3 : 2), N(k.Kapasite, k.Birim == "" ? 2 : 2), k.Birim, k.Kombinasyon, N(k.Oran, 2), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 212.0, 52, 55, 45, 58, 40, 54 }, (i, c) => c >= 5 && !s.Kontroller[i].Yeterli, 8.5);
            foreach (var k in s.Kontroller.Where(k => !string.IsNullOrEmpty(k.Not))) p.Paragraf("•  " + k.Not, 9.5, italik: true, girinti: 6, yasla: false);
        }

        private static void Kirisler(PdfYazici p, MerdivenHesap h)
        {
            p.YeniSayfa();
            p.Baslik("6. LİMON VE SAHANLIK KİRİŞLERİ", 12);
            p.TabloS(new[] { "Eleman", "Kesit", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.HatSonuc.Select(s => new[] { s.Ad, s.Kesit, s.Belirleyici?.Ad ?? "", N(s.Oran, 2), s.Yeterli ? "YETERLİ" : "YETERSİZ" }).ToList(),
                new[] { 105.0, 95, 190, 50, 70 }, (i, c) => c >= 3 && !h.HatSonuc[i].Yeterli);
            int no = 1;
            foreach (var s in h.HatSonuc)
            {
                p.Baslik($"6.{no++}. {s.Ad}  —  {s.Kesit}", 11);
                double D(string k) => s.D.GetValueOrDefault(k);
                p.TabloS(new[] { "Nu (kN)", "Mux (kN·m)", "Muy (kN·m)", "φPn (kN)", "φMnx (kN·m)", "φMny (kN·m)", "KL (mm)", "Lb (mm)", "L sehim (m)" },
                    new List<string[]> { new[] { N(D("N"), 2), N(D("Mx"), 2), N(D("My"), 2), N(D("phiPn"), 1), N(D("phiMnx"), 2), N(D("phiMny"), 2), N(D("KL"), 0), N(D("Lb"), 0), N(D("Lref"), 2) } },
                    new[] { 55.0, 60, 60, 55, 62, 62, 52, 52, 57 }, null, 9);
                p.Paragraf("Belirleyici kesitteki tesirler (N: çekme +) ve tasarım dayanımları; " + (D("etTip") == 1 ? "Pu/φPn ≥ 0,2 → (11.1a)" : "Pu/φPn < 0,2 → (11.1b)") + (D("Lr") > 0 ? $"; Lp = {N(D("Lp"), 0)} mm, Lr = {N(D("Lr"), 0)} mm." : "; kutu kesitte yanal burulmalı burkulma yoktur."), 9.5, italik: true, yasla: false);
                KontrolTablosu(p, s);
            }
        }

        private static void Kolonlar(PdfYazici p, MerdivenHesap h)
        {
            if (h.KolonSonuc.Count == 0) return;
            p.YeniSayfa();
            p.Baslik("7. KOLONLAR", 12);
            p.TabloS(new[] { "Kolon", "Kesit", "Boy (m)", "KL/r", "Nu (kN)", "φPn (kN)", "Oran", "Sonuç" },
                h.KolonSonuc.Select(s => new[] { s.Ad, s.Kesit, N(s.D["Boy"], 2), N(s.D["KLr"], 1), N(-s.D["N"], 2), N(s.D["phiPnc"], 1), N(s.Oran, 2), s.Yeterli ? "YETERLİ" : "YETERSİZ" }).ToList(),
                new[] { 75.0, 80, 55, 50, 60, 65, 50, 70 }, (i, c) => c >= 6 && !h.KolonSonuc[i].Yeterli);
            p.Paragraf($"Burkulma boyu katsayısı K = {N(h.G.KolonK, 2)} (merdiven, döşeme ve betonarme mesnetlerle yatayda tutuludur). Nu: belirleyici kombinasyondaki eksenel basınç.", 10, italik: true);
            int no = 1;
            foreach (var s in h.KolonSonuc)
            {
                p.Baslik($"7.{no++}. {s.Ad}  —  {s.Kesit}", 11);
                double D(string k) => s.D.GetValueOrDefault(k);
                p.TabloS(new[] { "Nu (kN)", "Mux (kN·m)", "Muy (kN·m)", "KL (mm)", "KL/r", "Fcr (MPa)", "φPn (kN)", "φMnx (kN·m)" },
                    new List<string[]> { new[] { N(D("N"), 2), N(D("Mx"), 2), N(D("My"), 2), N(D("KL"), 0), N(D("KLr"), 1), N(D("Fcr"), 1), N(D("phiPnc"), 1), N(D("phiMnx"), 2) } },
                    new[] { 60.0, 65, 65, 60, 55, 65, 65, 70 }, null, 9);
                KontrolTablosu(p, s);
            }
        }

        private static void Basamak(PdfYazici p, MerdivenHesap h)
        {
            var g = h.G; var m = h.M;
            p.Baslik("8. BASAMAK", 12);
            var (ls, lc) = h.BasamakAciklik();
            p.Paragraf("Basamaklar " + (g.BasamakYeri == BasamakYeri.TekOmurga ? "omurga üstündeki kısa yükseltmeye ve iki yanındaki kama guselere oturur (ayrı konsol / destek profili yoktur). Hesap konsol boyu omurga ekseninden basamak ucuna kadardır." : g.BasamakYeri == BasamakYeri.LimonUstunde ? "limonluk kirişlerinin üstüne oturur; hesap açıklığı limonluk kirişi eksen aralığıdır." : "iki limonluk kirişinin arasına yandan bağlanır; hesap açıklığı limonluk kirişleri arası net aralıktır."), 10.5, yasla: false);
            if (g.BasamakYeri != BasamakYeri.TekOmurga) p.Deger("Hesap açıklığı", "L", N(ls * 1000, 0), "mm", lc > 0.01 ? $"konsol {N(lc * 1000, 0)} mm" : "");
            if (g.BasamakYeri == BasamakYeri.TekOmurga && h.Basamak != null)
            {
                var st = h.Basamak; double Dt(string k) => st.D.GetValueOrDefault(k);
                p.Paragraf("Kesit: " + st.Kesit, 10.5, yasla: false);
                p.Deger("Konsol boyu (omurga ekseninden basamak ucuna)", "lc", N(lc * 1000, 0), "mm");
                p.Deger("Kama guse kök / uç yüksekliği", "h / hu", N(Dt("Guse h"), 0) + " / " + N(h.GuseUc, 0), "mm", "kökü yükseltme ve omurga yan yüzünde");
                p.Deger("Kama guse üst kenar boyu", "l", N(Dt("Guse l"), 0), "mm", "basamak ucuna 100 mm kalır");
                p.Deger("Guse başına yük genişliği", "b", N(Dt("Aralik"), 0), "mm", "basamak genişliği / sahanlık guse aralığı (büyüğü)");
                p.Deger("Tek yan yüklemede dengelenmemiş moment", "Mun", N(Dt("Mun"), 2), "kN·m", "1,6·q·b·lc²/2");
                p.Deger("Omurganın en büyük burulma dönmesi (servis, tek yan)", "θ", N(Dt("Donme") * 1000, 2), "mrad");
                if (Dt("SahanlikL") > 0) p.Deger("Sahanlık sacı en büyük açıklığı", "L", N(Dt("SahanlikL"), 0), "mm", "mesnet: kirişler ve guseler; L = 2 × en uzak noktanın mesnede uzaklığı");
                p.Paragraf("Kama guse boyunca kesit (basamak sacı + guse kutusu: iki gövde, kapak sacı) uçtan köke doğrusal derinleşir; eğilme 60 kesitte, sehim birim yük yöntemiyle hesaplanmıştır. Basamak ucu çökmesine omurganın burulma dönmesi × konsol boyu eklenmiştir.", 10, italik: true);
                KontrolTablosu(p, st);
                foreach (var n in st.Notlar) p.Paragraf(n, 10, italik: true);
                return;
            }
            if (h.Basamak == null)
            {
                p.Paragraf("Hazır basamak (ızgara / ahşap vb.) kullanılmaktadır; basamak kesiti, yukarıdaki açıklık ve " + N(g.HareketliYuk, 2) + " kN/m² hareketli yük için üretici tablosundan seçilecektir. " +
                           "Hesapta basamak öz ağırlığı " + N(g.HazirBasamakAgirligi, 2) + " kN/m² alınmıştır.", 10.5);
                return;
            }
            var s = h.Basamak; double D(string k) => s.D.GetValueOrDefault(k);
            p.Paragraf("Kesit: " + s.Kesit, 10.5, yasla: false);
            p.Deger("Atalet momenti", "I", N(D("I") / 1e4, 2), "cm⁴");
            p.Deger("Mukavemet momenti (alt lif)", "S alt", N(D("Salt") / 1e3, 2), "cm³");
            p.Deger("Mukavemet momenti (üst lif)", "S üst", N(D("Sust") / 1e3, 2), "cm³");
            p.Deger("Üst levha burkulma gerilmesi", "Fcr", N(D("Fcr"), 1), "MPa", "k·π²E / [12(1−ν²)(b/t)²] ≤ Fy");
            p.Deger("Kalıcı yük (basamak başına)", "g", N(D("g"), 3), "kN/m");
            p.Deger("Hareketli yük (basamak başına)", "q", N(D("q"), 3), "kN/m", $"wu = {N(D("wu"), 3)} kN/m");
            p.Deger("Karakteristik eğilme dayanımı", "Mn", N(D("Mn"), 3), "kN·m", "min(Fy·S_alt ; Fcr·S_üst)");
            KontrolTablosu(p, s);
            foreach (var n in s.Notlar) p.Paragraf(n, 10, italik: true);
        }

        private static void Baglantilar(PdfYazici p, MerdivenHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("9. MESNET VE BAĞLANTILAR", 12);
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc);
              p.Paragraf($"Mesnetlerde kimyasal ankrajlı çelik levha kullanılmıştır. Levha ve ankraj düzeni kolon ayakları ve kiriş / limonluk kirişi mesnetleri için ayrı ayrı belirlenmiştir (otomatik seçimde tüm kontrolleri sağlayan en ekonomik seçenek). Gömme derinliği beton eleman kalınlığına göre seçilmiştir (kalınlığın %70'i, en çok 250 mm; bu derinlikle yeterli düzen bulunamazsa kesit kalınlığının izin verdiği ölçüde, en çok 20d). Ankraj saplaması {g.AnkrajSinifi} sınıfıdır. Kimyasal harç: {hr.Ad}; hesapta çatlamış beton karakteristik aderans dayanımı τRk,cr = {N(hr.Tau, 1)} MPa alınmıştır. Uygulanacak ürünün ETA belgesindeki değer bundan küçük olmamalıdır (uygun ürünler: {hr.Urunler}).", 10.5); }
            p.Paragraf("Ankraj çeliği ÇYTHYE 13.3'e (φ = 0,75); betonla ilgili göçme biçimleri ACI 318-19 Bölüm 17'ye göre, çatlamış beton kabulüyle kontrol edilmiştir: beton koni kopması (kenar mesafesi etkisi ψed ve izdüşüm alanı ANc/ANco ile, φ = 0,65), kimyasal ankrajda aderans (yapışma) göçmesi (φ = 0,65), kesme yönünde beton kenarı varsa kenar kopması (ön sıra V/2 ve arka sıra V için ayrı ayrı, φ = 0,70), kaldıraçlı kopma (φ = 0,70) ve betonda çekme – kesme etkileşimi (N/φNn + V/φVn ≤ 1,2). " +
                       "Ankraj kuvvetleri: eksenel çekme dört ankraja eşit, moment iki ankrajlık çekme sırasına, kesme dört ankraja eşit dağıtılmıştır.", 10.5);
            int no = 1;
            foreach (var s in h.MesnetGruplari.Select(x => x.S))
            {
                p.Baslik($"9.{no++}. {s.Ad}", 11);
                double D(string k) => s.D.GetValueOrDefault(k);
                foreach (var nt in s.Notlar) p.Paragraf(nt, 10, italik: true, yasla: false);
                p.TabloS(new[] { "Ab (mm²)", "Fnt (MPa)", "Fnv (MPa)", "T / ankraj (kN)", "V / ankraj (kN)", "ΣN çekme (kN)", "ΣV (kN)" },
                    new List<string[]> { new[] { N(D("Ab"), 1), N(D("Fnt"), 0), N(D("Fnv"), 0), N(D("T"), 2), N(D("Vb"), 2), N(D("Ngrup"), 2), N(D("V"), 2) } },
                    new[] { 65.0, 65, 65, 80, 80, 80, 70 }, null, 9, new[] { "", "Ankraj çeliği ve en elverişsiz kuvvetler" });
                p.TabloS(new[] { "hef (mm)", "Nb (kN)", "ANc/ANco", "ψed", "Ncbg (kN)", "cNa (mm)", "Nba (kN)", "Nag (kN)" },
                    new List<string[]> { new[] { N(D("hef"), 0), N(D("Nb"), 2), N(D("ANco") > 0 ? D("ANc") / D("ANco") : 0, 2), N(D("psiN"), 2), N(D("Ncb4"), 2), D("cNa") > 0 ? N(D("cNa"), 0) : "—", D("Nba") > 0 ? N(D("Nba"), 2) : "—", D("Nag4") > 0 ? N(D("Nag4"), 2) : "—" } },
                    new[] { 55.0, 60, 65, 50, 70, 60, 65, 70 }, null, 9, new[] { "", "Çekme: beton koni (Nb = kc·√fck·hef^1,5) ve aderans (Nba = τcr·π·d·hef), ankraj grubu" });
                p.TabloS(new[] { "ca1 (mm)", "ha (mm)", "Vcbg ön sıra (kN)", "Vcbg arka sıra (kN)", "Vcpg (kN)", "c min (mm)" },
                    new List<string[]> { new[] { D("ca1") > 0 ? N(D("ca1"), 0) : "kenar yok", N(D("ha"), 0), D("Vcb1") > 0 ? N(D("Vcb1"), 2) : "—", D("Vcb2") > 0 ? N(D("Vcb2"), 2) : "—", N(D("Vcp"), 2), D("cmin") > 0 ? N(D("cmin"), 0) : "—" } },
                    new[] { 75.0, 65, 100, 105, 80, 75 }, null, 9, new[] { "", "Kesme: kenar kopması ve kaldıraçlı kopma (karakteristik dayanımlar)" });
                KontrolTablosu(p, s);
            }
            foreach (var s in h.KolonBirlesimSonuc)
            {
                p.Baslik($"9.{no++}. {s.Ad}", 11);
                double D(string k) => s.D.GetValueOrDefault(k);
                if (D("hf") > 0)
                {
                    p.Paragraf("Limonluk kirişi, sahanlıktan geçen (kesilmeyen) kolona çift kesme lamalı bulonlu mafsallı birleşimle bağlanır. Her lamaya düşey Vz/2 ± T/s (burulma kuvvet çifti, s: lama eksenleri arası), yatay N/2 ve enine Vy/2 etkir; "
                        + "bulon başına kesme düzlemi kuvveti √[(Vlama/n)² + (N/2n)²], enine kuvvet bulonda çekmedir. Lama ve kaynakları kolon yüzünde V·e momentiyle, kolon yüzü EN 1993-1-8 Tablo 7.13 (boyuna levha) ile kontrol edilmiştir: N1Rd = fy0·t0²/(1 − t1/b0)·(2h1/b0 + 4√(1 − t1/b0)), MipRd = 0,5·N1Rd·h1.", 10);
                    p.TabloS(new[] { "Bulon", "Adet", "p (mm)", "e1 / e2 (mm)", "Lama (mm)", "e (mm)", "a (mm)", "N1Rd (kN)", "MipRd (kN·m)" },
                        new List<string[]> { new[] { $"M{D("d"):0} 8.8", N(D("n"), 0), N(D("p"), 0), $"{D("e1"):0} / {D("e2"):0}", $"{D("lf"):0}×{D("hf"):0}×{D("tf"):0}", N(D("e"), 0), N(D("a"), 1), N(D("N1Rd"), 1), N(D("MipRd"), 2) } },
                        new[] { 55.0, 35, 45, 60, 85, 40, 40, 55, 60 }, null, 9, new[] { "", "Birleşim düzeni" });
                }
                foreach (var nt in s.Notlar) p.Paragraf(nt, 10, italik: true, yasla: false);
                KontrolTablosu(p, s);
            }
            p.Baslik($"9.{no}. {h.Kaynak.Ad}", 11);
            p.Deger("Köşe kaynağı tasarım gerilmesi", "φ·0,6·FEXX", N(h.Kaynak.D["fw"], 0), "N/mm²", $"φ = 0,75; a = 0,7·t_min, birleşen en ince parçaya göre en büyük ({h.Kaynak.Kesit.Replace(" (0,7·t)", "").Replace("a = ", "")})");
            KontrolTablosu(p, h.Kaynak);
            p.Paragraf("Kaynak gerilmesi, profilin çevre kaynak hattının alan ve mukavemet momentleriyle, uç kuvvetlerinin (N, Mx, My, V, T) bileşkesinden hesaplanmıştır.", 10, italik: true);
        }

        private static void Stabilite(PdfYazici p, MerdivenHesap h)
        {
            var s = h.Stabilite; if (s == null) return;
            double D(string k) => s.D.GetValueOrDefault(k);
            p.Baslik("GENEL STABİLİTE (DEVRİLME VE KAYMA)", 11);
            p.Paragraf($"Merdivenin bütün olarak devrilmeye ve kaymaya karşı güvenliği dört yatay doğrultuda kontrol edilmiştir. Yatay yük: ağırlığın (G + 0,3Q) {N(D("cs"), 2)} katı" + (h.G.DepremKatsayisi > 0 ? " (girilen deprem katsayısı)" : " (deprem katsayısı girilmediğinden en az %10 kabulü)") + $" ağırlık merkezinde, ayrıca TS 498 korkuluk yatay yükü {N(D("qh"), 1)} kN/m kenar kirişlerde basamak üstünden 1,0 m yukarıda. Devrilme ekseni, ilgili yöndeki en uç mesnetten geçer; karşı koyan moment 0,9G ile hesaplanmış, güvenlik katsayısı 1,5 alınmıştır.", 10.5);
            p.Deger("Kalıcı yük", "G", N(D("W"), 2), "kN");
            p.Deger("Yatay yük", "H", N(D("H"), 2), "kN", $"ağırlık merkezi yüksekliği {N(D("zcg"), 2)} m");
            var yon = new[] { "+X", "−X", "+Y", "−Y" };
            p.TabloS(new[] { "Yön", "Mdev (kN·m)", "Güvenlik (ankrajsız)", "Güvenlik (ankrajlı)", "Korkuluk yükü (kN)" },
                yon.Select(y => new[] { y, N(D("Mdev" + y), 2), N(D("FS0" + y), 2), N(D("FSA" + y), 2), N(D("Fk" + y), 2) }).ToList(), new[] { 60.0, 100, 120, 120, 110 }, (i, c) => c == 2 && D("FS0" + yon[i]) < 1.5);
            p.Paragraf("Güvenlik = karşı koyan moment / devirici moment. Ankrajsız değer 1,5'ten küçükse merdiven yalnız kendi ağırlığıyla dengede değildir; devrilme mesnet ankrajlarının çekme dayanımıyla karşılanır (ankrajlı güvenlik).", 10, italik: true);
            KontrolTablosu(p, s);
        }

        private static void Kullanilabilirlik(PdfYazici p, MerdivenHesap h)
        {
            p.Baslik("10. SEHİM VE TİTREŞİM", 12);
            p.TabloS(new[] { "Eleman", "Açıklık (m)", "δ (G+Q) mm", "Sınır mm", "δ (Q) mm", "Sınır mm", "Sonuç" },
                h.HatSonuc.Select(s =>
                {
                    var k1 = s.Kontroller.First(k => k.Kombinasyon == "S1"); var k2 = s.Kontroller.First(k => k.Kombinasyon == "S2");
                    return new[] { s.Ad, N(s.D["Lref"], 2), N(k1.Istem, 2), N(k1.Kapasite, 2), N(k2.Istem, 2), N(k2.Kapasite, 2), k1.Yeterli && k2.Yeterli ? "Uygun" : "YETERSİZ" };
                }).ToList(), new[] { 110.0, 70, 70, 65, 70, 65, 55 });
            p.Paragraf($"Sehim sınırları: (G+Q) için L/{N(h.G.SehimOrani, 0)}, Q için L/360. Sehimler kirişin kendi açıklığındaki göreli sehimidir (açıklık uçlarının — mesnet, kolon, bağlandığı kiriş — çökmesi çıkarılmıştır).", 10, italik: true);
            p.Deger("En büyük düşey yer değiştirme", "δmaks", N(h.SehimMax, 2), "mm", h.SehimYeri);
            p.TabloS(new[] { "Mod", "Frekans (Hz)", "Düşey hareket payı", "Tür" },
                h.Modlar.Select((q, i) => new[] { (i + 1).ToString(), N(q.F, 2), $"%{q.DuseyPay * 100:0}", q.Dusey ? "düşey" : "yanal / burulma" }).ToList(), new[] { 60.0, 90, 120, 120 });
            p.Paragraf("Modlar alt uzay yinelemesiyle bulunmuştur (kütle: G + 0,1Q). Mod türü, kinetik enerjinin düşey (z) ve yatay (x, y) paylarına göre belirlenir. "
                + $"Yürüyüş kaynaklı titreşimde düşey modlar için ≥ {N(MerdivenHesap.FrekansSiniri, 0)} Hz, yanal modlar için ≥ {N(MerdivenHesap.YanalFrekansSiniri, 1)} Hz alınmıştır (yürüyüşün yanal etkisi yaklaşık 1 Hz; Sétra / ISO 10137 yaklaşımı).", 10, italik: true);
            p.Deger("En düşük düşey mod", "fV", N(h.FrekansDusey, 2), "Hz", $"sınır {N(MerdivenHesap.FrekansSiniri, 0)} Hz");
            p.Deger("En düşük yanal mod", "fL", N(h.FrekansYanal, 2), "Hz", $"sınır {N(MerdivenHesap.YanalFrekansSiniri, 1)} Hz");
            p.Sonuc(h.TitresimUygun
                ? $"Düşey mod {N(h.FrekansDusey, 2)} Hz ≥ 5 Hz ve yanal mod {N(h.FrekansYanal, 2)} Hz ≥ 2,5 Hz: yürüyüş kaynaklı titreşim açısından uygundur."
                : $"Titreşim sınırı aşılıyor (düşey {N(h.FrekansDusey, 2)} Hz / 5 Hz, yanal {N(h.FrekansYanal, 2)} Hz / 2,5 Hz): " + (h.FrekansDusey < MerdivenHesap.FrekansSiniri ? "limonluk kirişi kesitinin büyütülmesi ya da sahanlık altına ara kolon önerilir." : "limonluk kirişlerinin yanal rijitliğinin artırılması (daha geniş kesit, sahanlığın yan duvara bağlanması) önerilir."), h.TitresimUygun);
        }

        private static void Metraj(PdfYazici p, MerdivenPafta pafta)
        {
            p.Baslik("11. ÇELİK METRAJI", 12);
            p.TabloS(new[] { "Poz", "Kesit / tanım", "Adet", "Boy (m)", "Ağırlık (kg)" },
                pafta.Metraj.Select(m => new[] { m.Poz, m.Tanim, m.Adet.ToString(), m.Boy > 0 ? N(m.Boy, 2) : "—", N(m.Kg, 1) })
                     .Append(new[] { "TOPLAM", "", "", "", N(pafta.CelikKg, 1) }).ToList(),
                new[] { 80.0, 230, 50, 70, 80 }, (i, c) => i == pafta.Metraj.Count);
            p.Baslik("BOYA METRAJI (YÜZEY ALANLARI)", 11);
            p.Paragraf("Kutu profillerde birim boy yüzeyi köşe yarıçaplı çevreden hesaplanmıştır (dış ve iç). \"Dış\" sütunu yalnız dış yüzeyi, \"Dış + iç\" sütunu kutu profillerin iç yüzeyi de boyanacaksa toplam yüzeyi verir; levha ve saclarda iki yüz alınmıştır.", 10, italik: true);
            p.TabloS(new[] { "Tanım", "Boy (m)", "Çevre dış / iç (m²/m)", "Dış (m²)", "Dış + iç (m²)" },
                pafta.Boya.Select(b => new[] { b.Tanim, b.Boy > 0 ? N(b.Boy, 1) : "—", b.Boy > 0 ? $"{N(b.DisC, 3)} / {N(b.IcC, 3)}" : "—", N(b.Dis, 1), N(b.IcDis, 1) })
                     .Append(new[] { "TOPLAM BOYA YÜZEYİ", "", "", N(pafta.Boya.Sum(b => b.Dis), 1), N(pafta.Boya.Sum(b => b.IcDis), 1) }).ToList(),
                new[] { 210.0, 60, 110, 65, 70 }, (i, c) => i == pafta.Boya.Count, 9);
            p.Paragraf("Metraj net boylar üzerindendir; fire, bağlantı lamaları, korkuluk ve ankrajlar dahil değildir.", 10, italik: true);
        }

        private static void Sonuc(PdfYazici p, MerdivenHesap h)
        {
            p.Baslik("12. SONUÇ", 12);
            var tum = h.Tumu.ToList();
            p.TabloS(new[] { "Eleman", "Kesit", "En büyük oran", "Sonuç" },
                tum.Select(s => new[] { s.Ad, s.Kesit, N(s.Oran, 2), s.Yeterli ? "YETERLİ" : "YETERSİZ" }).ToList(),
                new[] { 200.0, 170, 70, 70 }, (i, c) => c >= 2 && !tum[i].Yeterli);
            p.Sonuc(h.HepsiYeterli
                ? "Çelik merdivenin tüm elemanları, bağlantıları ve mesnetleri ÇYTHYE 2016 (YDKT) dayanım ve kullanılabilirlik koşullarını sağlamaktadır."
                : "Yetersiz eleman vardır: " + string.Join(", ", tum.Where(e => !e.Yeterli).Select(e => e.Ad)) + ".", h.HepsiYeterli);
        }

        private static void Ek(PdfYazici p, MerdivenPafta pafta)
        {
            foreach (var (ad, baslik) in new[] { ("gorunus", "EK 1 — KİRİŞ / LİMON GÖRÜNÜŞLERİ"), ("detay", "EK 2 — DETAYLAR") })
            {
                p.YeniSayfa();
                p.Baslik(baslik, 12);
                double hh = p.AltSinir - p.Y - 6;
                p.Cizim(hh, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler[ad], 0.8));
            }
        }
    }
}
