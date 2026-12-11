using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace CelikPlatform
{
    /// <summary>Çelik platform statik hesap raporu (PDF). Görünüm çelik çatı / merdiven / GES raporlarıyla aynı dil.</summary>
    public static class PlatformRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Kot(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Tr);

        private static string ProjeAdi(PlatformGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add($"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.PlatformAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(PlatformHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz kontrol var: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) +
                                                    ". Kesit / çapraz / ankraj seçimini değiştirin veya \"Yeterli Kesitleri Öner\" ya da \"Yetersizleri Çöz\"ü kullanın; yetersiz kontrol içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = "Çelik platform taşıyıcı sistemi   ·   statik hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = Bos(g.Blok, ""),
            };
            p.Belge.Info.Title = $"Çelik Platform Statik Hesap Raporu {g.PlatformAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;

            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(640);
            Konu(p, h);
            Sistem(p, h, pafta);
            Yukler(p, h);
            Cozum(p, h);
            Kesitler(p, h);
            Levha(p, h);
            Elemanlar(p, h);
            Ayak(p, h);
            Kaynak(p, h);
            Stabilite(p, h);
            Titresim(p, h);
            Doseme(p, h);
            Metraj(p, pafta);
            Sonuc(p, h);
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

        private static void Kapak(PdfYazici p, PlatformHesap h, PlatformPafta pafta)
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
            p.Metin("ÇELİK PLATFORM TAŞIYICI SİSTEMİ", PdfYazici.P(24, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("STATİK HESAP RAPORU", PdfYazici.P(24, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(13, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"ÇYTHYE 2016 (YDKT)   ·   TS 498   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;

            double sw = (gen - 6 * mm) / 2;
            double zMin = m.Bloklar.Min(b => b.ZeminEnAlcak), zMax = m.Bloklar.Max(b => b.Kademeler.Max(k => k.K.Z));
            double h1 = Kart(p, "PLATFORM", K, y, sw, new[]
            {
                ("Platform", Bos(Up(g.PlatformAdi))),
                ("Plan alanı", $"{N(m.ToplamAlan, 1)} m²  ({m.Bloklar.Count} parça)"),
                ("Kademe sayısı", string.Join(" + ", m.Bloklar.Select(b => b.Kademeler.Count))),
                ("Zemin kotu / en üst kot", $"{Kot(m.Kot(zMin))} / {Kot(m.Kot(zMax))} m"),
                ("Kullanım", g.Kullanim),
            });
            double h2 = Kart(p, "TAŞIYICI SİSTEM", K + sw + 6 * mm, y, sw, new[]
            {
                ("Kolon", $"{m.TumUyeler.Count(u => u.Tur == ElemanTuru.Kolon)} × {m.Kolon.Ad}"),
                ("Ana kiriş / tali kiriş", $"{m.Ana.Ad} / {m.Tali.Ad}"),
                ("Çapraz", m.TumUyeler.Any(u => u.Tur == ElemanTuru.Capraz) ? $"{m.TumUyeler.Count(u => u.Tur == ElemanTuru.Capraz)} × {m.Capraz.Ad}" : "—"),
                ("Çelik / döşeme betonu", $"{m.Celik.Ad} / {g.Beton}"),
                ("Çelik ağırlığı", $"{N(pafta.CelikKg, 0)} kg  ({N(pafta.CelikKg / m.ToplamAlan, 1)} kg/m²)"),
            });
            y += Math.Max(h1, h2) + 6 * mm;
            double h3 = Kart(p, "PROJE", K, y, gen, new[]
            {
                ("Yapı sahibi", Bos(Up(g.YapiSahibi))),
                ("Yer", string.IsNullOrWhiteSpace(g.Il) ? "—" : $"{Up(g.Il)} / {Up(g.Ilce)}   {(string.IsNullOrWhiteSpace(g.Ada) ? "" : $"{g.Ada} ada {g.Parsel} parsel")}"),
                ("Hazırlayan", $"{Bos(g.Hazirlayan)}{(string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : "  ·  " + g.HazirlayanMuhendis)}"),
            });
            y += h3 + 8 * mm;
            var plan = pafta.Gorunusler["izometri"];
            double kalan = p.Sayfa.Height.Point - y - 22 * mm;
            if (kalan > 60) CizimPdf.Ciz(G, new XRect(K, y, gen, kalan), plan, 0.8);
        }

        private static void Konu(PdfYazici p, PlatformHesap h)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu yapı")} kapsamında mevcut betonarme döşeme üzerine kurulacak kademeli çelik platformun (döşeme yükseltme) taşıyıcı sistem hesabını içerir. " +
                       $"Platform {m.Bloklar.Count} parçadan oluşmakta, toplam {N(m.ToplamAlan, 1)} m² plan alanını kaplamaktadır. Geometri, hazırlanan altlıktaki plan sınırlarından ve kesit çizgisinden okunmuş; " +
                       "her kademenin derinliği ve kotu kesitten, genişliği plandan alınmıştır.");
            p.Baslik("1.1. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                "ÇYTHYE 2016 — Çelik Yapıların Tasarım, Hesap ve Yapımına Dair Esaslar (Yük ve Dayanım Katsayıları ile Tasarım, YDKT)",
                "TS 498 — Yapı Elemanlarının Boyutlandırılmasında Alınacak Yüklerin Hesap Değerleri",
                "TS 500 — Betonarme Yapıların Tasarım ve Yapım Kuralları (döşemede zımbalama)",
                "TS EN 10219 — Soğuk şekillendirilmiş kaynaklı kutu profiller",
                "ACI 318 Bölüm 17 — Betona ankraj (beton koni kopması, aderans, kaldıraçlı kopma)",
                "TS EN 1995-1-1 — Ahşap esaslı levhaların tasarım dayanımı (kmod, γM)",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.2. Malzeme", 11);
            p.Deger("Yapı çeliği akma dayanımı", m.Celik.Ad, N(m.Celik.Fy, 0), "MPa", $"Fu = {N(m.Celik.Fu, 0)} MPa, E = 200 000 MPa");
            p.Deger("Mevcut döşeme betonu", g.Beton, N(h.Fck, 0), "MPa", $"döşeme kalınlığı {N(m.DosemeKalinligi, 0)} mm; ankrajda çatlamış beton kabulü");
            p.Deger("Ankraj saplaması çekme dayanımı", g.AnkrajSinifi, N(h.Fub, 0), "MPa", "kimyasal ankraj");
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); p.Deger("Kimyasal harç aderans dayanımı", "τRk,cr", N(hr.Tau, 1), "MPa", hr.Ad + " (çatlamış beton)"); }
            p.Deger("Kaynak elektrodu dayanımı", "E42", "420", "MPa", "köşe kaynağı a = 0,7·t_min");
            p.Baslik("1.3. Taşıyıcı sistem ve hesap yöntemi", 11);
            foreach (var s in new[]
            {
                "Her rıht hizasında bir enine aks (kolon sırası) bulunur; kolonlar yüksek kademenin altındadır. Kolondan kolona giden kirişler (boyuna ve aks üzerindeki enine kirişler) ana kiriş kesitindedir; ana kirişlerin arasına atılan enine kirişler tali kiriştir. Taşıyıcı döşeme levhası enine kirişlere oturur.",
                $"Enine doğrultuda kolon aralığı en çok {N(g.MaxEnineAralik)} m, boyuna doğrultuda en çok {N(g.MaxBoyunaAralik)} m olacak şekilde eşit bölünmüştür; tali kiriş aralığı en çok {N(h.Levha.D["s"] / 10, 0)} cm'dir{(m.TaliOtomatik ? " (taşıyıcı levhaya göre program seçimi)" : "")}.",
                $"Çelik taşıyıcı, plan sınırının ve kesit çizgisinin içinde kalır: kenar aksları plan sınırından {N(m.KenarE * 1000, 0)} mm içeridedir (taban levhası ve {N(g.KenarPayi, 0)} mm kapama payı); çelik üstü, bitmiş kotun {N(m.KaplamaH * 1000, 0)} mm (kaplama kalınlığı) altındadır.",
                "Her parça ayrı bir uzay çubuk (çerçeve) modeli olarak rijitlik yöntemiyle çözülmüştür; her düğümde 6 serbestlik vardır. Kirişler birbirine ve kolonlara rijit (çevre kaynaklı) bağlıdır; kolon ayakları " + (g.KolonAyagiAnkastre ? "ankastre" : "mafsallı") + " kabul edilmiştir. Alan yükleri tali kirişlere şerit genişlikleriyle, oradan düğümlere aktarılmıştır.",
                $"Yatay yükler: (a) eşdeğer deprem yükü, ağırlığın (G + 0,6Q) {N(g.DepremKatsayisi)} katı; (b) kalabalığın yatay salınım yükü, düşey hareketli yükün %{N(g.KalabalikYatayYuzde, 1)}'i. Her ikisi iki doğrultuda ayrı ayrı uygulanmıştır. Yatay yükler çaprazlar ve çerçeve etkisiyle kolon ayaklarına, oradan ankrajlarla döşemeye aktarılır.",
                "Toplanma amaçlı kullanım nedeniyle doğal titreşim frekansları (düşey ve yatay) ayrıca kontrol edilmiştir.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            var uyari = m.A.Uyarilar.Concat(m.Uyarilar).ToList();
            if (uyari.Count > 0)
            {
                p.Baslik("1.4. Altlık okuma ve yerleşim notları", 11);
                foreach (var u in uyari) p.Paragraf("•  " + u, 10.5, girinti: 6, yasla: false);
            }
        }

        private static void Sistem(PdfYazici p, PlatformHesap h, PlatformPafta pafta)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("2. TAŞIYICI SİSTEM VE GEOMETRİ", 12);
            p.Cizim(300, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["plan"], 0.7));
            p.Bosluk(4);
            p.Baslik("2.1. Parçalar", 11);
            p.Tablo(new[] { "Parça", "Alan (m²)", "Kademe", "Zemin kotu", "Alt kot", "Üst kot", "Enine aks", "Boyuna aks", "Kolon", "Çapraz" },
                m.Bloklar.Select(b => new[] { b.Ad, N(b.A.Alan, 2), b.Kademeler.Count.ToString(), Kot(m.Kot(b.ZeminEnAlcak)), Kot(m.Kot(b.Kademeler.Min(k => k.K.Z))), Kot(m.Kot(b.Kademeler.Max(k => k.K.Z))), $"{b.Ist[0].Ad} – {b.Ist[^1].Ad}", $"{b.Hat[0].Ad} – {b.Hat[^1].Ad}", b.Kolonlar.Count().ToString(), b.Uyeler.Count(u => u.Tur == ElemanTuru.Capraz).ToString() }).ToList(),
                new[] { 42.0, 52, 46, 56, 50, 50, 56, 60, 44, 44 });
            p.Baslik("2.2. Kademeler", 11);
            foreach (var b in m.Bloklar)
                p.Tablo(new[] { $"{b.Ad} kademe", "Derinlik (cm)", "Kot (m)", "Zeminden (cm)", "Alan (m²)", "Akslar", "Tali kiriş adedi", "Tali aralığı (cm)" },
                    b.Kademeler.Select(k =>
                    {
                        var t = k.Tali.OrderBy(q => q.X).ToList(); double ar = 0; for (int i = 0; i + 1 < t.Count; i++) ar = Math.Max(ar, t[i + 1].X - t[i].X);
                        double zem = k.Ist.Select(i => b.Ist[i].Zemin).DefaultIfEmpty(b.ZeminEnAlcak).Max();
                        return new[] { (k.No + 1).ToString(), N(k.K.Derinlik * 100, 1), Kot(m.Kot(k.K.Z)), N((k.K.Z - zem) * 100, 1), N(k.Alan, 2), string.Join(", ", k.Ist.Select(i => b.Ist[i].Ad)), t.Count.ToString(), N(ar * 100, 1) };
                    }).ToList(),
                    new[] { 62.0, 62, 54, 66, 54, 74, 70, 74 });
            p.Baslik("2.3. Aksonometrik görünüş", 11);
            p.Cizim(250, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Gorunusler["izometri"], 0.6));
        }

        private static void Yukler(PdfYazici p, PlatformHesap h)
        {
            var g = h.G; var m = h.M;
            p.YeniSayfa();
            p.Baslik("3. YÜKLER", 12);
            p.Baslik("3.1. Döşeme kaplaması (alttan üste)", 11);
            var sat = m.Katmanlar.Select(k => new[] { k.Ad, k.Tasiyici ? "taşıyıcı levha" : "bitiş katmanı", N(k.Kalinlik, 0), N(k.Yuk, 2) }).ToList();
            if (g.IlaveKaplamaYuku > 0 || g.IlaveKaplamaKalinligi > 0) sat.Add(new[] { "İlave kaplama (girilen)", "bitiş katmanı", N(g.IlaveKaplamaKalinligi, 0), N(g.IlaveKaplamaYuku, 2) });
            sat.Add(new[] { "TOPLAM", "", N(m.KaplamaH * 1000, 0), N(m.KaplamaYuk, 2) });
            p.Tablo(new[] { "Katman", "Görevi", "Kalınlık (mm)", "Ağırlık (kN/m²)" }, sat, new[] { 220.0, 110, 80, 90 }, (i, c) => i == sat.Count - 1);
            p.Baslik("3.2. Sabit yükler (G)", 11);
            p.Deger("Çelik taşıyıcı öz ağırlığı", "g₁", N(m.Bloklar.Sum(b => b.WG1) / m.ToplamAlan, 2), "kN/m²", "profil ağırlıklarından (plan alanına bölünmüş ortalama)");
            p.Deger("Döşeme kaplaması", "g₂", N(m.KaplamaYuk, 2), "kN/m²", "yukarıdaki tablo");
            p.Deger("İlave sabit yük", "g₃", N(g.IlaveSabitYuk, 2), "kN/m²", "sabit koltuk, tesisat, dekor");
            p.Deger("Çevre yükü", "g₄", N(g.CevreYuku, 2), "kN/m", "yan ve alın kapamaları, korkuluk (kenar kirişlerine)");
            p.Baslik("3.3. Hareketli yük (Q) — TS 498", 11);
            p.Deger("Kullanım amacı", "", "", "", g.Kullanim);
            p.Deger("Düşey hareketli yük", "q", N(g.HareketliYuk, 2), "kN/m²", "TS 498 Çizelge 7");
            if (g.SahneHareketliYuk > 0) p.Deger("Düz (tek kademeli) parçalarda", "q", N(g.SahneHareketliYuk, 2), "kN/m²", "sahne / podyum");
            if (g.IlaveHareketliYuk > 0) p.Deger("İlave hareketli yük", "Δq", N(g.IlaveHareketliYuk, 2), "kN/m²", "kullanım yüküne eklenmiştir");
            p.Baslik("3.4. Yatay yükler", 11);
            p.Deger("Eşdeğer deprem katsayısı", "cs", N(g.DepremKatsayisi, 2), "", "E = cs·(G + 0,6Q), iki doğrultuda");
            p.Deger("Kalabalık yatay salınım yükü", "H", N(g.KalabalikYatayYuzde, 1), "% Q", "düşey hareketli yükün yüzdesi, iki doğrultuda");
            p.Baslik("3.5. Yük toplamları", 11);
            p.Tablo(new[] { "Parça", "Alan (m²)", "Çelik (kN)", "Kaplama + ilave (kN)", "Hareketli (kN)", "q (kN/m²)", "Deprem E (kN)", "Kalabalık H (kN)" },
                m.Bloklar.Select(b => new[] { b.Ad, N(b.A.Alan, 2), N(b.WG1, 2), N(b.WG2, 2), N(b.WQ, 2), N(b.Q, 2), N(g.DepremKatsayisi * (b.WG1 + b.WG2 + 0.6 * b.WQ), 2), N(g.KalabalikYatayYuzde / 100 * b.WQ, 2) }).ToList(),
                new[] { 46.0, 56, 58, 86, 68, 58, 70, 74 });
            p.Baslik("3.6. Yük kombinasyonları", 11);
            p.Tablo(new[] { "Kombinasyon", "Tanım", "Tür" }, h.Dayanim.Select(k => new[] { k.Ad, k.Metin, "Dayanım (YDKT)" }).Concat(h.Servis.Select(k => new[] { k.Ad, k.Metin, "Kullanılabilirlik" })).ToList(), new[] { 90.0, 240, 130 }, null, 9);
        }

        private static void Cozum(PdfYazici p, PlatformHesap h)
        {
            var m = h.M;
            p.YeniSayfa();
            p.Baslik("4. ÇÖZÜM VE İÇ KUVVETLER", 12);
            p.Baslik("4.1. Model büyüklüğü ve denge kontrolü", 11);
            p.Tablo(new[] { "Parça", "Düğüm", "Eleman", "ΣG yük (kN)", "ΣG tepki (kN)", "ΣQ yük (kN)", "ΣQ tepki (kN)" },
                m.Bloklar.Select(b =>
                {
                    var bc = h.Cozum[b]; double rg = 0, rq = 0;
                    foreach (var d in b.Dugumler.Where(d => d.Mesnet)) { rg += bc.R[0][d.No * 6 + 2]; rq += bc.R[1][d.No * 6 + 2]; }
                    return new[] { b.Ad, b.Dugumler.Count.ToString(), b.Elemanlar.Count.ToString(), N(b.WG1 + b.WG2, 2), N(rg, 2), N(b.WQ, 2), N(rq, 2) };
                }).ToList(), new[] { 50.0, 60, 60, 84, 84, 84, 84 });
            p.Paragraf("Mesnet tepkilerinin toplamı uygulanan yük toplamına eşittir (denge sağlanmıştır).", 10, italik: true);
            p.Baslik("4.2. Eleman gruplarında en büyük iç kuvvetler", 11);
            var satir = new List<string[]>();
            foreach (var b in m.Bloklar)
                foreach (var (tur, ad) in new[] { (ElemanTuru.Tali, "tali kiriş"), (ElemanTuru.Ana, "ana kiriş"), (ElemanTuru.Kolon, "kolon"), (ElemanTuru.Capraz, "çapraz") })
                {
                    var el = b.Elemanlar.Where(e => e.Tur == tur).ToList(); if (el.Count == 0) continue;
                    double nmin = 0, nmax = 0, v = 0, mx = 0, my = 0, t = 0;
                    foreach (var e in el)
                        foreach (var k in h.Dayanim)
                        {
                            var f = h.Kuvvet(e, k);
                            foreach (bool j in new[] { false, true })
                            {
                                var u = PlatformHesap.Uc(f, j);
                                nmin = Math.Min(nmin, u.N); nmax = Math.Max(nmax, u.N); v = Math.Max(v, Math.Max(u.Vz, u.Vy)); mx = Math.Max(mx, u.My); my = Math.Max(my, u.Mz); t = Math.Max(t, u.T);
                            }
                        }
                    satir.Add(new[] { $"{b.Ad} {ad}", N(nmin, 2), N(nmax, 2), N(v, 2), N(mx, 2), N(my, 2), N(t, 2) });
                }
            p.Tablo(new[] { "Eleman grubu", "N min (kN)", "N maks (kN)", "V maks (kN)", "Mx maks (kN·m)", "My maks (kN·m)", "T maks (kN·m)" }, satir, new[] { 100.0, 66, 66, 66, 76, 76, 66 });
            p.Paragraf("N: eksenel kuvvet (çekme +, basınç −); Mx: güçlü eksen (düşey yük) eğilmesi; My: zayıf eksen eğilmesi; T: burulma. Değerler tüm dayanım kombinasyonlarının zarfıdır.", 10, italik: true);
        }

        private static void Kesitler(PdfYazici p, PlatformHesap h)
        {
            var m = h.M;
            p.Baslik("5. KESİT ÖZELLİKLERİ VE DAYANIMLARI", 12);
            var ks = new[] { m.Kolon, m.Ana, m.Tali }.Concat(m.TumUyeler.Any(u => u.Tur == ElemanTuru.Capraz) ? new[] { m.Capraz } : Array.Empty<Kesit>()).GroupBy(k => k.Ad).Select(x => x.First()).ToList();
            p.Tablo(new[] { "Kesit", "A (cm²)", "G (kg/m)", "Ix (cm⁴)", "Iy (cm⁴)", "Zx (cm³)", "Zy (cm³)", "ix (cm)", "iy (cm)", "J (cm⁴)" },
                ks.Select(k => new[] { k.Ad, N(k.A / 100, 2), N(k.G, 2), N(k.Ix / 1e4, 1), N(k.Iy / 1e4, 1), N(k.Zx / 1e3, 1), N(k.Zy / 1e3, 1), N(k.Rx / 10, 2), N(k.Ry / 10, 2), N(k.J / 1e4, 1) }).ToList(),
                new[] { 80.0, 46, 46, 50, 50, 48, 48, 44, 44, 50 });
            p.Tablo(new[] { "Kesit", "Sınıf", "φMnx (kN·m)", "φMny (kN·m)", "φVnx (kN)", "φVny (kN)", "φTn (kN·m)", "φFy·A (kN)" },
                ks.Select(k => { var d = new KesitDayanim(k, m.Celik); return new[] { k.Ad, d.Sinif, N(0.9 * d.Mnx / 1e6, 2), N(0.9 * d.Mny / 1e6, 2), N(0.9 * d.Vnx / 1e3, 1), N(0.9 * d.Vny / 1e3, 1), N(0.9 * d.Tn / 1e6, 2), N(0.9 * d.Cekme / 1e3, 1) }; }).ToList(),
                new[] { 80.0, 95, 60, 60, 55, 55, 55, 55 });
            p.Paragraf("Dayanım katsayıları: eğilme, kesme, basınç ve çekme akması için φ = 0,90. Kutu kesitte eğilme ÇYTHYE 9.8, kesme 10.2, burulma 11.3, eksenel basınç 8.2 (narin cidarda etkin alan) esaslarına göre hesaplanmıştır.", 10, italik: true);
        }

        private static void KontrolTablosu(PdfYazici p, ElemanSonuc s)
        {
            p.Tablo(new[] { "Kontrol", "İstem", "Kapasite", "Birim", "Komb.", "Oran", "Sonuç" },
                s.Kontroller.Select(k => new[] { k.Ad, N(k.Istem, k.Birim == "" ? 3 : 2), N(k.Kapasite, 2), k.Birim, k.Kombinasyon, N(k.Oran, 2), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 212.0, 52, 55, 45, 58, 40, 54 }, (i, c) => c >= 5 && !s.Kontroller[i].Yeterli, 8.5);
            foreach (var k in s.Kontroller.Where(k => !string.IsNullOrEmpty(k.Not))) p.Paragraf("•  " + k.Not, 9.5, italik: true, girinti: 6, yasla: false);
            foreach (var n in s.Notlar) p.Paragraf("•  " + n.Replace(" (\"Otomatik seç\" ile program seçer)", ""), 9.5, italik: true, girinti: 6, yasla: false);
        }

        private static void Levha(PdfYazici p, PlatformHesap h)
        {
            var m = h.M; var s = h.Levha; var g = h.G;
            p.YeniSayfa();
            p.Baslik("6. DÖŞEME LEVHASI", 12);
            p.Paragraf("Taşıyıcı döşeme levhası tali kirişler üzerinde çok açıklıklı sürekli şerit olarak çalışır (1 m genişlik). Birden fazla taşıyıcı katman varsa eğilme momenti rijitlikleri oranında paylaştırılmıştır. " +
                       "Moment M = (1,2g + 1,6q)·s²/10, sehim δ = 0,0069·(g + q)·s⁴/EI alınmıştır.");
            p.Tablo(new[] { "Taşıyıcı katman", "t (mm)", "E (MPa)", "fm,k (MPa)", "kmod", "γM", "fd (MPa)" },
                m.Katmanlar.Where(k => k.Tasiyici).Select(k => new[] { k.Ad, N(k.Kalinlik, 0), N(k.E, 0), N(k.Fm, 1), N(k.Kmod, 2), N(k.GammaM, 2), N(k.Kmod * k.Fm / k.GammaM, 2) }).ToList(), new[] { 190.0, 50, 60, 64, 46, 46, 60 });
            p.Deger("Tali kiriş aralığı (en büyük)", "s", N(s.D["s"], 0), "mm", m.TaliOtomatik ? "program seçimi" : "girilen değere göre");
            p.Deger("Sabit yük (kaplama + ilave)", "g", N(s.D["g"], 2), "kN/m²");
            p.Deger("Hareketli yük", "q", N(s.D["q"], 2), "kN/m²");
            p.Deger("Tasarım momenti", "M", N(s.D["M"] / 1000, 3), "kN·m/m");
            KontrolTablosu(p, s);
            p.Sonuc($"Döşeme levhası: {s.Kesit} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
            p.Paragraf("Levha malzeme değerleri ürün gruplarının tipik (tutucu) değerleridir; kullanılacak ürünün teknik belgesindeki değerler bunlardan küçük olmamalıdır. Levha tali kirişlere en çok 30 cm aralıkla vidalanır, ekler kiriş üzerine getirilir.", 10, italik: true);
        }

        private static void Elemanlar(PdfYazici p, PlatformHesap h)
        {
            var m = h.M;
            p.YeniSayfa();
            p.Baslik("7. ÇELİK ELEMANLARIN KONTROLÜ", 12);
            p.Paragraf("Her parçada aynı türden elemanlar (tali kiriş, ana kiriş, kolon, çapraz) tek kesittedir; aşağıdaki kontroller grubun en elverişsiz elemanı ve en elverişsiz kombinasyonu içindir. " +
                       "Eğilme + eksenel kuvvet etkileşimi ÇYTHYE 11.1: Pr/Pc ≥ 0,2 ise Pr/Pc + 8/9·(Mrx/Mcx + Mry/Mcy) ≤ 1, değilse Pr/2Pc + (Mrx/Mcx + Mry/Mcy) ≤ 1. " +
                       "Kiriş sehimleri, elemanın uçlarını birleştiren doğruya göre (göreli) hesaplanmıştır.");
            int no = 1;
            foreach (var (b, tali, ana, kolon, capraz) in h.BlokSonuc)
                foreach (var s in new[] { tali, ana, kolon, capraz })
                {
                    if (s == null) continue;
                    p.Baslik($"7.{no++}. {s.Ad} — {s.Kesit}", 11);
                    if (s.D.TryGetValue("N", out var nn))
                        p.Paragraf($"Eleman sayısı {N(s.D["adet"], 0)}; belirleyici kesitte N = {N(nn, 2)} kN, Mx = {N(s.D["Mx"], 2)} kN·m, My = {N(s.D["My"], 2)} kN·m; φMnx = {N(s.D["phiMnx"], 2)} kN·m, φMny = {N(s.D["phiMny"], 2)} kN·m, φPn = {N(s.D["phiPn"], 1)} kN; " +
                                   $"burkulma boyu KL = {N(s.D["KL"], 0)} mm, KL/r = {N(s.D["KLr"], 1)}.", 10);
                    KontrolTablosu(p, s);
                    p.Sonuc($"{s.Ad}: {s.Kesit} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
                }
        }

        private static void Ayak(PdfYazici p, PlatformHesap h)
        {
            var m = h.M; var s = h.Ayak; var z = h.Duzen; var g = h.G;
            p.YeniSayfa();
            p.Baslik("8. KOLON AYAĞI: TABAN LEVHASI, ANKRAJ VE DÖŞEME", 12);
            p.Paragraf($"Tüm kolon ayaklarında aynı taban levhası ve ankraj düzeni kullanılır: {z.Tanim} mm ({z.Nx} × {z.Ny} ankraj, aralık {N(z.Sx, 0)} × {N(z.Sy, 0)} mm, levha kenarına {N(Math.Min(z.KenarX, z.KenarY), 0)} mm). " +
                       $"Düzen, {(g.AnkrajOto ? "tüm kontrolleri sağlayan en ekonomik seçenek olarak program tarafından belirlenmiştir" : "girilen değerlere göre kontrol edilmiştir")}. Gömme derinliği döşeme kalınlığına göre seçilmiştir; beton çatlamış kabul edilmiştir.");
            p.Deger("En büyük basınç (kolon yükü)", "Nmaks", N(s.D["Nmax"], 2), "kN", "dayanım kombinasyonları zarfı");
            p.Deger("En büyük çekme (kalkma)", "Nmin", N(Math.Min(0, s.D["Nmin"]), 2), "kN", s.D["Nmin"] < 0 ? "çaprazlı gözlerde yatay yükten" : "kalkma yok");
            p.Deger("En büyük kesme", "Vmaks", N(s.D["Vmax"], 2), "kN");
            if (g.KolonAyagiAnkastre) p.Deger("En büyük moment", "Mmaks", N(s.D["Mmax"], 2), "kN·m");
            p.Deger("Ankraj kesit alanı", "Ab", N(s.D["Ab"], 0), "mm²", $"M{z.D:0}, Fnt = {N(s.D["Fnt"], 0)} MPa, Fnv = {N(s.D["Fnv"], 0)} MPa");
            p.Deger("Tek ankraj beton koni dayanımı", "Nb", N(s.D["Nb"], 1), "kN", $"kc = 7, hef = {N(s.D["hef"], 0)} mm, fck = {N(s.D["fck"], 0)} MPa");
            p.Deger("Tek ankraj aderans dayanımı", "Nba", N(s.D["Nba"], 1), "kN", $"τ = {N(s.D["tau"], 1)} MPa, cNa = {N(s.D["cNa"], 0)} mm");
            p.Deger("Zımbalama çevresi / faydalı yükseklik", "up / d", $"{N(s.D["up"], 0)} / {N(s.D["dz"], 0)}", "mm", $"fctd = {N(s.D["fctd"], 2)} MPa");
            KontrolTablosu(p, s);
            p.Sonuc($"Kolon ayağı: {z.Tanim} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
            var hr = KimyasalHarclar.Bul(g.KimyasalHarc);
            p.Paragraf($"Kimyasal ankraj harcı: {hr.Ad}. Uygulanacak ürünün ETA belgesindeki çatlamış beton aderans dayanımı τRk,cr ≥ {N(hr.Tau, 1)} MPa olmalıdır (ör. {hr.Urunler}). Delme öncesi döşemede donatı taraması yapılmalıdır.", 10, italik: true);
        }

        private static void Kaynak(PdfYazici p, PlatformHesap h)
        {
            var s = h.Kaynak;
            p.Baslik("9. KAYNAKLI BİRLEŞİMLER", 12);
            p.Paragraf("Tüm birleşimler profil çevresince köşe kaynağıdır. Boğaz kalınlığı birleşen en ince parçaya göre en büyük alınmıştır (a = 0,7·t_min). Kaynak gerilmesi, uç kuvvetlerinden (N, V, M, T) kaynak çizgisi kesit özellikleriyle hesaplanmış; " +
                       $"tasarım dayanımı φ·0,6·FEXX = {N(s.D["fw"], 0)} N/mm² (φ = 0,75, E42) ile karşılaştırılmıştır.");
            KontrolTablosu(p, s);
            p.Sonuc($"Kaynaklar: {s.Kesit} — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
        }

        private static void Stabilite(PdfYazici p, PlatformHesap h)
        {
            var s = h.Stabilite; var m = h.M;
            p.YeniSayfa();
            p.Baslik("10. GENEL STABİLİTE (DEVRİLME VE KAYMA)", 12);
            p.Paragraf("Her parça, yatay yükün elverişsiz olanı (eşdeğer deprem ya da kalabalık salınımı) altında devrilme ve kaymaya karşı kontrol edilmiştir. Devrilmeye karşı koyan moment 0,9·G ile hesaplanmış, ankrajların çekme dayanımı eklenmiştir; " +
                       "kayma, ankrajların kesme dayanımıyla karşılanır. Güvenlik katsayısı 1,5 alınmıştır.");
            p.Tablo(new[] { "Parça", "G (kN)", "Q (kN)", "Yatay yük H (kN)", "Deviren M (kN·m)", "Ankrajsız güvenlik", "Ankrajlı güvenlik" },
                m.Bloklar.Where(b => s.D.ContainsKey(b.Ad + ".W")).Select(b => new[] { b.Ad, N(s.D[b.Ad + ".W"], 2), N(s.D[b.Ad + ".Wq"], 2), N(s.D[b.Ad + ".H"], 2), N(s.D[b.Ad + ".Mdev"], 2), N(s.D[b.Ad + ".FS0"], 2), s.D[b.Ad + ".FSA"] > 50 ? "> 50" : N(s.D[b.Ad + ".FSA"], 2) }).ToList(),
                new[] { 50.0, 64, 64, 86, 90, 84, 78 });
            KontrolTablosu(p, s);
            p.Sonuc($"Genel stabilite — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (oran {N(s.Oran, 2)})", s.Yeterli);
        }

        private static void Titresim(PdfYazici p, PlatformHesap h)
        {
            var s = h.Titresim; var m = h.M; var g = h.G;
            p.Baslik("11. TİTREŞİM VE KULLANILABİLİRLİK", 12);
            if (s != null)
            {
                p.Paragraf($"Toplanma amaçlı döşemelerde kalabalığın ritmik hareketiyle rezonansa girilmemesi için doğal frekanslar kontrol edilmiştir: düşey doğrultuda f ≥ {N(g.DuseyFrekansSiniri, 1)} Hz, yatay doğrultuda f ≥ {N(g.YatayFrekansSiniri, 1)} Hz. " +
                           "Kütle, G + 0,3Q (oturan / ayakta izleyici kütlesi) olarak alınmış; modlar düşey kinetik enerji payına göre düşey / yatay olarak ayrılmıştır.");
                p.Tablo(new[] { "Parça", "1. mod (Hz)", "2. mod (Hz)", "3. mod (Hz)", "4. mod (Hz)", "İlk düşey (Hz)", "İlk yatay (Hz)" },
                    m.Bloklar.Select(b =>
                    {
                        var md = h.Cozum[b].Modlar; string M(int i) => i < md.Count ? $"{N(md[i].F, 2)} ({(md[i].DuseyPay >= 0.5 ? "düşey" : "yatay")})" : "—";
                        bool dv = md.Any(q => q.DuseyPay >= 0.5), yv = md.Any(q => q.DuseyPay < 0.5);
                        return new[] { b.Ad, M(0), M(1), M(2), M(3), (dv ? "" : "> ") + N(s.D[b.Ad + ".fd"], 2), (yv ? "" : "> ") + N(s.D[b.Ad + ".fy"], 2) };
                    }).ToList(), new[] { 44.0, 80, 80, 80, 80, 76, 76 }, null, 8.5);
                KontrolTablosu(p, s);
                p.Sonuc($"Titreşim — {(s.Yeterli ? "YETERLİ" : "YETERSİZ")} (düşey {N(h.FrekansDusey, 1)} Hz, yatay {N(h.FrekansYanal, 1)} Hz)", s.Yeterli);
            }
            p.Deger("En büyük göreli sehim (G + Q)", "δmaks", N(h.SehimMax, 2), "mm", h.SehimYeri);
            p.Paragraf($"Kiriş sehim sınırları: toplam yükte L/{N(g.SehimOrani, 0)}, hareketli yükte L/360 (7. bölümdeki tablolar).", 10, italik: true);
        }

        private static void Doseme(PdfYazici p, PlatformHesap h)
        {
            var m = h.M; var g = h.G;
            p.YeniSayfa();
            p.Baslik("12. MEVCUT DÖŞEMEYE AKTARILAN YÜKLER", 12);
            p.Paragraf("Platform, mevcut betonarme döşemeye kolon ayaklarından tekil yük olarak oturur. Aşağıda her parçanın döşemeye aktardığı toplam yük ve plan alanına bölünmüş eşdeğer yayılı değeri verilmiştir. " +
                       "Platformun getirdiği ilave sabit yük (çelik + kaplama + ilave) ile hareketli yükün, mevcut döşemenin proje yüklerini aşıp aşmadığı ve döşemenin tekil kolon yükleri altındaki eğilme / kesme durumu, yapının statik projesi üzerinden ayrıca değerlendirilmelidir.");
            p.Tablo(new[] { "Parça", "Alan (m²)", "G (kN)", "Q (kN)", "g eşdeğer (kN/m²)", "q (kN/m²)", "Kolon adedi", "En büyük kolon yükü G+Q (kN)", "En büyük 1,2G+1,6Q… (kN)" },
                m.Bloklar.Select(b =>
                {
                    var t = h.Tepkiler.Where(q => q.B == b).ToList();
                    return new[] { b.Ad, N(b.A.Alan, 1), N(b.WG1 + b.WG2, 1), N(b.WQ, 1), N((b.WG1 + b.WG2) / b.A.Alan, 2), N(b.WQ / b.A.Alan, 2), t.Count.ToString(), N(t.Max(q => q.NServis), 2), N(t.Max(q => q.NMax), 2) };
                }).ToList(), new[] { 40.0, 48, 48, 48, 66, 52, 50, 82, 82 }, null, 8.5);
            p.Baslik("12.1. Kolon ayağı tepkileri (aks bazında en büyük değerler)", 11);
            foreach (var b in m.Bloklar)
            {
                var sat = new List<string[]>();
                foreach (var s in b.Ist)
                {
                    var t = h.Tepkiler.Where(q => q.B == b && Math.Abs(q.D.P.X - s.X) < 1e-6).ToList(); if (t.Count == 0) continue;
                    sat.Add(new[] { s.Ad, t.Count.ToString(), N((s.ZUst - s.Zemin) * 100, 0), N(t.Max(q => q.R[0][2]), 2), N(t.Max(q => q.R[1][2]), 2), N(t.Max(q => q.NServis), 2), N(t.Max(q => q.NMax), 2), N(Math.Min(0, t.Min(q => q.NMin)), 2), N(t.Max(q => q.VMax), 2) });
                }
                p.Tablo(new[] { $"{b.Ad} aks", "Kolon", "Kolon boyu (cm)", "G (kN)", "Q (kN)", "G+Q (kN)", "Nmaks (kN)", "Nmin (kN)", "Vmaks (kN)" }, sat, new[] { 50.0, 44, 70, 54, 54, 58, 62, 58, 62 }, null, 8.5);
            }
            p.Paragraf("G, Q: işletme (katsayısız) düşey tepkiler; Nmaks / Nmin / Vmaks: dayanım kombinasyonlarının zarfı (Nmin < 0 kalkma — ankrajla karşılanır).", 10, italik: true);
        }

        private static void Metraj(PdfYazici p, PlatformPafta pafta)
        {
            p.YeniSayfa();
            p.Baslik("13. ÇELİK METRAJI", 12);
            var sat = pafta.Metraj.Select(q => new[] { q.Poz, q.Tanim, q.Adet.ToString(), q.Boy > 0 ? N(q.Boy * 1000, 0) : "—", q.Boy > 0 ? N(q.Adet * q.Boy, 1) : "—", N(q.Kg, 1) }).ToList();
            sat.Add(new[] { "", "TOPLAM (fire ve bağlantı elemanları hariç)", "", "", "", N(pafta.CelikKg, 1) });
            p.Tablo(new[] { "Poz", "Kesit / tanım", "Adet", "Boy (mm)", "Toplam boy (m)", "Ağırlık (kg)" }, sat, new[] { 50.0, 210, 50, 64, 74, 68 }, (i, c) => i == sat.Count - 1, 9);
            p.Deger("Döşeme kaplaması alanı", "", N(pafta.KaplamaAlani, 1), "m²", "plan alanı");
            p.Deger("Yan ve alın kapaması alanı", "", N(pafta.KapamaAlani, 1), "m²", "yaklaşık (rıhtlar + dış yüzler)");
            p.Baslik("BOYA METRAJI (YÜZEY ALANLARI)", 11);
            p.Paragraf("Kutu profillerde birim boy yüzeyi köşe yarıçaplı çevreden hesaplanmıştır (dış ve iç). \"Dış\" sütunu yalnız dış yüzeyi, \"Dış + iç\" sütunu kutu profillerin iç yüzeyi de boyanacaksa toplam yüzeyi verir; levha ve saclarda iki yüz alınmıştır.", 10, italik: true);
            p.Tablo(new[] { "Tanım", "Boy (m)", "Çevre dış / iç (m²/m)", "Dış (m²)", "Dış + iç (m²)" },
                pafta.Boya.Select(b => new[] { b.Tanim, b.Boy > 0 ? N(b.Boy, 1) : "—", b.Boy > 0 ? $"{N(b.DisC, 3)} / {N(b.IcC, 3)}" : "—", N(b.Dis, 1), N(b.IcDis, 1) })
                     .Append(new[] { "TOPLAM BOYA YÜZEYİ", "", "", N(pafta.Boya.Sum(b => b.Dis), 1), N(pafta.Boya.Sum(b => b.IcDis), 1) }).ToList(),
                new[] { 210.0, 60, 110, 65, 70 }, (i, c) => i == pafta.Boya.Count, 9);
        }

        private static void Sonuc(PdfYazici p, PlatformHesap h)
        {
            p.Baslik("14. SONUÇ", 12);
            p.Tablo(new[] { "Kontrol grubu", "Kesit / düzen", "Belirleyici kontrol", "Oran", "Sonuç" },
                h.Tumu.Select(e => new[] { e.Ad, e.Kesit.Length > 44 ? e.Kesit[..44] + "…" : e.Kesit, (e.Belirleyici?.Ad ?? "").Length > 52 ? e.Belirleyici.Ad[..52] + "…" : e.Belirleyici?.Ad ?? "", N(e.Oran, 2), e.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 130.0, 130, 170, 36, 50 }, (i, c) => c >= 3 && !h.Tumu[i].Yeterli, 8);
            p.Sonuc(h.HepsiYeterli ? "Çelik platform taşıyıcı sistemi, seçilen kesit ve bağlantılarla tüm dayanım, stabilite ve kullanılabilirlik kontrollerini sağlamaktadır."
                                   : "Yetersiz kontrol bulunmaktadır; kesit, çapraz ya da bağlantı düzeni değiştirilmelidir.", h.HepsiYeterli);
            p.Paragraf("Mevcut döşemenin platform yüklerini taşıma durumu bu raporun kapsamı dışındadır (12. bölümdeki yükler kullanılarak ayrıca değerlendirilir). İmalattan önce tüm ölçüler yerinde kontrol edilmelidir.", 10, italik: true);
        }
    }

    internal static partial class Program
    {
        static partial void RaporYaz(PlatformHesap h, string pdf, System.Text.StringBuilder log)
        {
            try { PlatformRapor.Uret(h, pdf, false); log.AppendLine("PDF: " + pdf); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
        }
    }
}
