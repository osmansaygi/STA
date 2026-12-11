using System.Globalization;
using CelikCati;
using GesRaporu;
using PdfSharp.Drawing;

namespace IstinatDuvari
{
    /// <summary>Betonarme konsol istinat duvarı hesap raporu (PDF); çelik programlarının raporlarıyla aynı görünüm.</summary>
    public static class DuvarRapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string N(double x, int d = 2) => double.IsInfinity(x) || double.IsNaN(x) ? "—" : x.ToString("N" + d, Tr);
        private static string Up(string s) => (s ?? "").Trim().ToUpper(Tr);
        private static string Bos(string s, string yedek = "—") => string.IsNullOrWhiteSpace(s) ? yedek : s.Trim();
        private static string Derece(double rad) => N(rad * 180 / Math.PI) + "°";

        private static string ProjeAdi(DuvarGirdi g)
        {
            if (!string.IsNullOrWhiteSpace(g.ProjeAdi)) return g.ProjeAdi.Trim();
            var p = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.Il)) p.Add($"{Up(g.Il)} / {Up(g.Ilce)}");
            if (!string.IsNullOrWhiteSpace(g.Ada)) p.Add((string.IsNullOrWhiteSpace(g.Pafta) ? "" : $"{g.Pafta} PAFTA ") + $"{g.Ada} ADA {g.Parsel} PARSEL");
            p.Add(Up(g.DuvarAdi));
            return string.Join("  ·  ", p);
        }

        public static void Uret(DuvarHesap h, string yol, bool yetersizdeDur = true)
        {
            var g = h.G;
            if (yetersizdeDur && !h.HepsiYeterli)
                throw new InvalidOperationException("Yetersiz kontrol var: " + string.Join("; ", h.Kontroller.Where(k => !k.Yeterli).Select(k => k.Ad)) +
                                                    ". Boyutları değiştirin ya da \"Boyut Öner\"i kullanın; yetersiz kontrol içeren rapor oluşturulmaz.");
            var pafta = CizimUret.Uret(h);
            var p = new PdfYazici
            {
                ProjeAdi = ProjeAdi(g),
                AltBaslik = (g.Agirlik ? "Ağırlık (donatısız beton)" : g.Payandali ? "Payandalı betonarme" : g.Bodrum ? "Bodrum perdesi" : "Betonarme konsol") + " istinat duvarı   ·   hesap raporu",
                Firma = Bos(g.Hazirlayan, ""),
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = "",
            };
            p.Belge.Info.Title = $"İstinat Duvarı Hesap Raporu {g.DuvarAdi}".Trim();
            p.Belge.Info.Author = g.Hazirlayan;
            Kapak(p, h, pafta);
            p.YeniSayfa();
            p.Baslik("İÇİNDEKİLER", 12);
            p.IcindekilerYeri(420);
            Konu(p, h);
            Geometri(p, h, pafta);
            Itki(p, h);
            Stabilite(p, h);
            Betonarme(p, h);
            Donati(p, h, pafta);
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

        private static void Kapak(PdfYazici p, DuvarHesap h, DuvarPafta pafta)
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
            p.Metin("BETONARME KONSOL İSTİNAT DUVARI", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 11 * mm;
            p.Metin("HESAP RAPORU", PdfYazici.P(22, true), Renk.Lacivert, K + 5 * mm, y);
            y += 13 * mm;
            p.Metin(ProjeAdi(g), PdfYazici.P(12, true), Renk.Kobalt, K + 5 * mm, y, gen - 5 * mm);
            y += 7 * mm;
            p.Metin($"TBDY 2018 Bölüm 16   ·   TS 500   ·   {DateTime.Now.ToString("dd.MM.yyyy", Tr)}", PdfYazici.P(8.5), Renk.Gri, K + 5 * mm, y);
            y += 13 * mm;
            double sw = (gen - 6 * mm) / 2;
            double h1 = Kart(p, "GEOMETRİ", K, y, sw, new[]
            {
                ("Toplam yükseklik", $"{N(g.H)} m"),
                ("Temel genişliği", $"{N(h.B)} m ({N(g.OnAmp)} + {N(g.TabanKal)} + {N(g.ArkaAmp)})"),
                ("Gövde kalınlığı", $"{N(g.TepeKal * 100, 0)} / {N(g.TabanKal * 100, 0)} cm"),
                ("Temel kalınlığı", g.Guse > 0 ? $"{N(g.TemelKal * 100, 0)} – {N(h.Hk * 100, 0)} cm" : $"{N(g.TemelKal * 100, 0)} cm"),
                ("Duvar uzunluğu", $"{N(g.Uzunluk)} m"),
            });
            double h2 = Kart(p, "ZEMİN VE DEPREM", K + sw + 6 * mm, y, sw, new[]
            {
                ("Arka dolgu", $"γ = {N(g.Gamma, 1)} kN/m³, φ′ = {N(g.Fi, 1)}°"),
                ("Sürşarj / eğim", $"q = {N(g.Surjarj, 1)} kN/m², β = {N(g.Beta, 1)}°"),
                ("Taşıma gücü", $"qt = {N(g.Qt, 0)} kPa, tan δ = {N(g.TanDeltaTaban)}"),
                ("Deprem", $"SDS = {N(g.Sds, 3)}, r = {N(g.R, 1)}, kh = {N(h.Kh, 3)}"),
                ("Malzeme", $"{g.Beton} / {g.Celik}"),
            });
            y += Math.Max(h1, h2) + 6 * mm;
            double h3 = Kart(p, "PROJE", K, y, gen, new[]
            {
                ("Yapı sahibi", Bos(Up(g.YapiSahibi))),
                ("Yer", string.IsNullOrWhiteSpace(g.Il) ? "—" : $"{Up(g.Il)} / {Up(g.Ilce)}{(string.IsNullOrWhiteSpace(g.Mahalle) ? "" : " / " + Up(g.Mahalle))}   {(string.IsNullOrWhiteSpace(g.Pafta) ? "" : g.Pafta + " pafta ")}{(string.IsNullOrWhiteSpace(g.Ada) ? "" : $"{g.Ada} ada {g.Parsel} parsel")}"),
                ("Hazırlayan", $"{Bos(g.Hazirlayan)}{(string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : "  ·  " + g.HazirlayanMuhendis)}"),
            });
            y += h3 + 8 * mm;
            double kalan = p.Sayfa.Height.Point - y - 22 * mm;
            if (kalan > 60) CizimPdf.Ciz(G, new XRect(K, y, gen, kalan), pafta.Acik("kalip"), 0.8);
        }

        private static string TurAdi(DuvarGirdi g) =>
            (g.Agirlik ? "donatısız beton ağırlık istinat duvarının" : g.Payandali ? "betonarme payandalı (nervürlü) istinat duvarının" : g.Bodrum ? "üstten döşemeyle mesnetli betonarme bodrum perdesinin" : "betonarme konsol istinat duvarının")
            + (g.Dis ? " (kayma dişli)" : "");

        /// <summary>Türe özgü hesap kabulleri (1.2'ye eklenir).</summary>
        private static IEnumerable<string> TurKabulleri(DuvarHesap h)
        {
            var g = h.G;
            if (g.Agirlik)
            {
                yield return "Ağırlık duvarı donatısız betondur; dış yüklere kendi ağırlığıyla karşı koyar. Gövdenin üç kesitinde (taban, 1/3 ve 2/3 yükseklik) ve temel çıkıntılarında eğilme çekme gerilmesi fctd ile, basınç gerilmesi 0,85·fcd ile, kesme 0,65·fctd·b·d ile karşılaştırılmıştır (TS 500 donatısız beton yaklaşımı).";
                yield return "Temel çıkıntıları kalınlığı kadar ya da daha kısa tutulmalıdır; daha uzun çıkıntıda ayrıca donatı gerekir.";
            }
            if (g.Payandali)
            {
                yield return $"Payandalar {N(g.PayandaAra)} m aralıklı ve {N(g.PayandaKal * 100, 0)} cm kalınlıktadır. Hesap bir payanda aralığı (kesit boyu) için yapılmış, payanda betonu ve üstündeki zemin hacmi metre başına dağıtılarak stabiliteye katılmıştır.";
                yield return "Gövde plağı payandalar arasında yatay doğrultuda sürekli plak gibi çalışır: payanda mesnedinde M = p·s²/12 (arka yüz), açıklıkta M = p·s²/16 (ön yüz); gövde tabanında düşey moment p·s²/16 alınmıştır. Topuk plağı payandalar arasında boyuna doğrultuda w·s²/12 ve w·s²/16 ile hesaplanmıştır.";
                yield return "Payanda, gövdeyle birlikte T kesitli konsol kiriş olarak çalışır; çekme donatısı eğik yüze paralel yerleştirilir (z = 0,9·d). Gövde ve topuk plaklarını payandaya bağlayan yatay ve düşey bağlar plak tepkilerini (p·s ve w·s) taşıyacak şekilde iki kollu U olarak boyutlandırılmıştır.";
            }
            if (g.Bodrum)
            {
                yield return "Bodrum perdesi tepede döşemeyle tutulduğundan yerdeğiştirmesi engellenmiştir: statik durumda sükûnetteki toprak basıncı K0 = (1 − sin φ′)·(1 + sin β) kullanılmış, deprem artımı Mononobe – Okabe ile r = 1 (TBDY Tablo 16.7) alınarak eklenmiştir.";
                yield return "Perde altta temele ankastre, üstte döşemeye mafsallı bağlı tek açıklıklı kiriş olarak çözülmüştür. Devrilme, kayma ve taban basıncı yapının bütününde (radye / temel hesabında) karşılandığından bu raporda tahkik edilmemiştir.";
            }
            if (g.Dis)
                yield return $"Kayma dişi ({N(g.DisGen * 100, 0)} × {N(g.DisDerinlik * 100, 0)} cm, {g.DisYer.ToLower(Tr)}) pasif direnç derinliğini artırır: pasif yükseklik ön dolgu + diş derinliği alınmış, katkısı {N(g.PasifOran, 1)}·Rpt ile sınırlanmıştır. Diş kökü, 1,4 katsayılı azaltılmamış pasif kuvvetle konsol olarak boyutlandırılmıştır.";
        }

        private static void Konu(PdfYazici p, DuvarHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("1. İŞİN KONUSU VE HESAP ESASLARI", 12);
            p.Paragraf($"Bu rapor, {Bos(ProjeAdi(g), "söz konusu proje")} kapsamındaki {N(g.H)} m yüksekliğindeki (temel altından duvar tepesine) {TurAdi(g)} " +
                       "toprak itkisi, stabilite (devrilme, kayma, taban basıncı) ve betonarme kesit hesaplarını içerir. Hesap duvarın 1 m boyu için yapılmıştır.");
            p.Baslik("1.1. Yönetmelik ve standartlar", 11);
            foreach (var s in new[]
            {
                "TBDY 2018 — Türkiye Bina Deprem Yönetmeliği, Bölüm 16: 16.8 (yüzeysel temeller, kayma ve taşıma gücü), 16.12 (istinat duvarları; Denk. 16.21 – 16.26, Tablo 16.2, 16.3, 16.7)",
                "TS 500 — Betonarme Yapıların Tasarım ve Yapım Kuralları (yük birleşimleri 6.2.6, eğilme, kesme 8.1, donatı koşulları)",
                "TS 498 — Yapı Elemanlarının Boyutlandırılmasında Alınacak Yüklerin Hesap Değerleri",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6, yasla: false);
            p.Baslik("1.2. Hesap yöntemi ve kabuller", 11);
            foreach (var s in new[]
            {
                $"Toprak itkisi, temelin arka ucundan (topuktan) geçen düşey düzleme etkitilmiştir. Bu düzlemin yüksekliği Hv = {N(h.Hv)} m'dir; düzlem ile gövde arasındaki zemin duvarla birlikte hareket eden ağırlık olarak alınmıştır.",
                $"Aktif basınç katsayıları Coulomb / Mononobe – Okabe bağıntılarıyla (TBDY Denk. 16.24) ψ = {Derece(h.Psi)}, δ = {N(g.Delta, 1)}° için hesaplanmıştır." + (g.DuseyBilesen ? " İtkinin düşey bileşeni hesaba katılmıştır." : " İtkinin tamamı yatay etkitilmiş, düşey bileşen güvenli tarafta kalınarak sıfır alınmıştır."),
                $"Deprem durumunda toplam itki Pt = K·(1 ∓ kv)·(½·γ·H² + q·H) (Denk. 16.23) alınmış; statik itkiyi aşan dinamik artım yüksekliğin ortasına etkitilmiştir. Düşey deprem iki yönde de (yukarı / aşağı) incelenmiştir.",
                "Deprem durumunda duvarın kendi kütlesine" + (g.ZeminEylemsizlik ? " ve arka ampatman üstündeki zemin kütlesine" : "") + " kh katsayısıyla yatay eylemsizlik kuvveti" + (g.KvAgirlik ? ", ağırlıklara kv katsayısıyla düşey deprem etkisi" : "") + " uygulanmıştır.",
                g.Pasif ? $"Duvar önündeki zeminin pasif direnci kaymada {N(g.PasifOran, 1)}·Rpt ile sınırlı olarak hesaba katılmıştır (Denk. 16.9, γRp = {N(g.PasifKat, 1)})." : "Duvar önündeki zeminin pasif direnci güvenli tarafta kalınarak ihmal edilmiştir.",
                h.Hw > 1e-6 ? $"Arka dolguda temel altından {N(h.Hw)} m yükseklikte yeraltı suyu alınmış; su itkisi, taban altı kaldırma kuvveti" + (g.Gecirimli ? " ve dinamik su basıncı (Westergaard)" : "") + " hesaba katılmıştır." : "Duvar arkasında drenaj sağlandığı, su basıncı oluşmadığı kabul edilmiştir.",
                $"Betonarme hesapta TS 500 yük birleşimleri kullanılmış, toprak itkisi yük katsayısı {N(g.HKatsayi, 1)} alınmıştır.",
            }) p.Paragraf("•  " + s, 10.5, girinti: 6);
            foreach (var s in TurKabulleri(h)) p.Paragraf("•  " + s, 10.5, girinti: 6);
            p.Baslik("1.3. Malzeme", 11);
            p.Deger("Beton", g.Beton, N(g.Fck, 0), "MPa", $"fcd = {N(h.Fcd, 1)} MPa, fctd = {N(h.Fctd)} MPa");
            p.Deger("Donatı çeliği", g.Celik, N(g.Fyk, 0), "MPa", $"fyd = {N(h.Fyd, 1)} MPa");
            p.Deger("Beton birim hacim ağırlığı", "γb", N(g.GammaBeton, 1), "kN/m³");
            p.Deger("Net paspayı", "c", N(g.Paspayi, 1), "cm");
            if (h.Uyarilar.Count > 0)
            {
                p.Baslik("1.4. Uyarılar", 11);
                foreach (var u in h.Uyarilar) p.Paragraf("•  " + u, 9.5, italik: true, girinti: 6, yasla: false);
            }
        }

        private static void Geometri(PdfYazici p, DuvarHesap h, DuvarPafta pafta)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("2. GEOMETRİ, ZEMİN VE AĞIRLIKLAR", 12);
            p.Cizim(300, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Acik("kalip"), 0.7));
            p.Bosluk(4);
            p.Baslik("2.1. Zemin ve yük verileri", 11);
            p.Deger("Dolgu birim hacim ağırlığı", "γ", N(g.Gamma, 1), "kN/m³", h.Hw > 1e-6 ? $"suya doygun γd = {N(g.GammaDoygun, 1)} kN/m³" : null);
            p.Deger("Kayma direnci açısı", "φ′", N(g.Fi, 1), "°");
            p.Deger("Duvar – zemin sürtünme açısı", "δ", N(g.Delta, 1), "°", $"(2/3)·φ′ = {N(g.Fi * 2 / 3, 1)}°");
            p.Deger("Arka zemin eğimi", "β", N(g.Beta, 1), "°");
            p.Deger("Sürşarj", "q", N(g.Surjarj, 1), "kN/m²");
            p.Deger("Taban sürtünme katsayısı", "tan δ", N(g.TanDeltaTaban), "", "TBDY Tablo 16.3");
            p.Deger("Tasarım taşıma gücü", "qt", N(g.Qt, 0), "kPa", "qt = qk / γRv (zemin etüdü)");
            if (g.Cu > 0) p.Deger("Drenajsız kayma dayanımı", "cu", N(g.Cu, 1), "kPa");
            p.Baslik("2.2. Ağırlıklar (1 m duvar boyu)", 11);
            var st = h.Statik.Kuvvetler.Where(k => k.Tur is 'G' or 'Q' or 'U').ToList();
            p.Tablo(new[] { "Parça", "Ağırlık W (kN/m)", "x (m)", "W·x (kN·m/m)" },
                st.Select(k => new[] { k.Ad, N(k.Fv), N(k.X, 3), N(k.Fv * k.X) }).Append(new[] { "TOPLAM", N(st.Sum(k => k.Fv)), "", N(st.Sum(k => k.Fv * k.X)) }).ToList(),
                new[] { 230.0, 100, 70, 110 }, null, 9);
            p.Paragraf("x: ağırlık merkezinin temel ön ucuna (devrilme noktası) yatay uzaklığı.", 9, italik: true);
        }

        private static void Itki(PdfYazici p, DuvarHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("3. DEPREM KATSAYILARI VE TOPRAK İTKİSİ", 12);
            p.Baslik("3.1. Eşdeğer deprem katsayıları (TBDY 16.12.1)", 11);
            if (g.Ss > 0) p.Deger("Harita spektral ivme katsayıları (DD-2)", "SS / S1", $"{N(g.Ss, 3)} / {N(g.S1, 3)}", "", "zemin etüdü");
            p.Deger("Kısa periyot tasarım spektral ivme katsayısı", "SDS", N(g.Sds, 3));
            if (g.Sd1 > 0) p.Deger("1 sn periyot tasarım spektral ivme katsayısı", "SD1", N(g.Sd1, 3), "", "bilgi");
            if (g.Pga > 0) p.Deger("En büyük yer ivmesi (DD-2)", "PGA", N(g.Pga, 3), "g", "bilgi");
            p.Deger("Duvar tipi katsayısı", "r", N(g.R, 1), "", "Tablo 16.7");
            p.Deger("Yatay eşdeğer deprem katsayısı", "kh", N(h.Kh, 4), "", "kh = 0,4·SDS / r");
            p.Deger("Düşey eşdeğer deprem katsayısı", "kv", N(h.Kv, 4), "", "kv = 0,5·kh");
            p.Baslik("3.2. Basınç katsayıları (TBDY Denk. 16.24, 16.26)", 11);
            p.Tablo(new[] { "Durum", "θ = atan(kh / (1 ± kv))", "K (aktif)", "K·(1 ± kv)", "Kp (pasif)" },
                h.Durumlar.Select(d => new[] { d.Ad, d.Kv == 0 ? "—" : Derece(d.Teta), N(d.Kat, 4), N(d.Kat * (1 - d.Kv * h.Kv), 4), N(d.Kp, 3) }).ToList(),
                new[] { 150.0, 120, 80, 80, 80 }, null, 9);
            p.Baslik("3.3. Kuvvetler (1 m duvar boyu)", 11);
            p.Paragraf("Fh: yatay (öne doğru +), Fv: düşey (aşağı +); x: temel ön ucundan, y: temel altından uygulama noktası. Mdev = Fh·y devirici, Mkor = Fv·x koruyucu momenttir.", 9, italik: true);
            var dep = h.Durumlar.Where(d => d.Kv != 0).OrderByDescending(d => d.Edev).FirstOrDefault();
            var lej = new List<string>();
            p.Cizim(270, (gx, r) =>
            {
                double w = dep != null ? r.Width / 2 - 3 : r.Width;
                lej.AddRange(RaporSekil.Kuvvetler(gx, new XRect(r.X, r.Y, w, r.Height), h, h.Statik));
                if (dep != null) lej.AddRange(RaporSekil.Kuvvetler(gx, new XRect(r.X + w + 6, r.Y, w, r.Height), h, dep));
            });
            p.Paragraf("Şekil 3.1 – Duvara etkiyen kuvvetler (kN/m) ve topuk ucundan geçen düşey düzlemde toprak basıncı dağılımı (mavi: statik aktif, yeşil: sürşarj, turuncu: deprem artımı). Ok uçları uygulama noktalarıdır; O devrilme noktasıdır. Düşey deprem etkileri şekilde gösterilmemiştir. " + string.Join("; ", lej.Distinct()) + ".", 8.5, italik: true);
            foreach (var d in h.Durumlar)
            {
                p.Yer(50 + 14.5 * (d.Kuvvetler.Count + 2));   // başlık tablosundan ayrılmasın
                p.Baslik(d.Ad, 10.5);
                p.Tablo(new[] { "Kuvvet", "Fh (kN)", "Fv (kN)", "x (m)", "y (m)", "Fh·y", "Fv·x" },
                    d.Kuvvetler.Select(k => new[] { k.Ad, k.Fh == 0 ? "—" : N(k.Fh), k.Fv == 0 ? "—" : N(k.Fv), N(k.X), N(k.Y), k.Fh == 0 ? "—" : N(k.Fh * k.Y), k.Fv == 0 ? "—" : N(k.Fv * k.X) })
                        .Append(new[] { "TOPLAM", N(d.Vth), N(d.Ptv), "", "", N(d.Kuvvetler.Sum(k => k.Fh * k.Y)), N(d.Kuvvetler.Sum(k => k.Fv * k.X)) }).ToList(),
                    new[] { 196.0, 54, 54, 44, 44, 60, 60 }, null, 8.5);
            }
        }

        private static void Stabilite(PdfYazici p, DuvarHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("4. STABİLİTE TAHKİKLERİ", 12);
            if (g.Bodrum)
            {
                p.Paragraf("Bodrum perdesi tepede döşemeyle tutulmakta ve yapının temeline bağlı bulunmaktadır; devrilme, kayma ve taban basıncı yapı bütününde (radye / temel hesabında) karşılanır. " +
                           $"Döşemeye aktarılan yatay tepki R = {N(h.BodrumR)} kN/m (belirleyici birleşimde) olup döşeme ve yapı hesabında dikkate alınmalıdır.");
                return;
            }
            p.Baslik("4.1. Devrilme (TBDY Denk. 16.21)", 11);
            p.Paragraf($"Temel ön ucuna göre devirici moment Edev, koruyucu moment Rdev: Edev ≤ Rdev / γRdev. Güvenlik katsayısı statik durumda {N(g.DevStatik, 1)}, deprem durumunda {N(g.DevDeprem, 1)} alınmıştır.");
            p.Tablo(new[] { "Durum", "Edev (kN·m/m)", "Rdev (kN·m/m)", "γRdev", "Rdev / γ", "Oran", "Sonuç" },
                h.Durumlar.Select(d => { double gm = d.Kv == 0 ? g.DevStatik : g.DevDeprem; return new[] { d.Ad, N(d.Edev), N(d.Rdev), N(gm, 1), N(d.Rdev / gm), N(d.Edev / (d.Rdev / gm)), d.Edev <= d.Rdev / gm ? "Uygun" : "YETERSİZ" }; }).ToList(),
                new[] { 150.0, 76, 76, 44, 66, 44, 56 }, (i, c) => c >= 5 && h.Durumlar.ElementAt(i) is var d && d.Edev > d.Rdev / (d.Kv == 0 ? g.DevStatik : g.DevDeprem), 9);
            p.Baslik("4.2. Kayma (TBDY 16.8.4, Denk. 16.9)", 11);
            p.Paragraf($"Vth ≤ Rth + {N(g.PasifOran, 1)}·Rpt; drenajlı durumda Rth = Ptv·tan δ / γRh (tan δ = {N(g.TanDeltaTaban)}; γRh statik {N(g.KayStatik, 1)}, deprem {N(g.KayDeprem, 1)})." + (g.Cu > 0 ? $" Drenajsız durumda Rth = Ac·cu / γRh (cu = {N(g.Cu, 1)} kPa, Ac basınç altındaki taban alanı)." : ""));
            p.Tablo(new[] { "Durum", "Vth (kN/m)", "Ptv (kN/m)", "Rth (kN/m)", $"{N(g.PasifOran, 1)}·Rpt", "Oran", "Sonuç" },
                h.Durumlar.Select(d => { double r = d.Rth + g.PasifOran * d.Rpt; return new[] { d.Ad, N(d.Vth), N(d.Ptv), N(d.Rth), N(g.PasifOran * d.Rpt), N(d.Vth / r), d.Vth <= r ? "Uygun" : "YETERSİZ" }; }).ToList(),
                new[] { 150.0, 70, 70, 70, 56, 44, 52 }, (i, c) => c >= 5 && h.Durumlar.ElementAt(i) is var d && d.Vth > d.Rth + g.PasifOran * d.Rpt, 9);
            p.Baslik("4.3. Bileşkenin yeri ve taban basıncı", 11);
            p.Paragraf($"N: taban düşey bileşkesi, M: taban ortasına göre moment, e = M / N. e ≤ B/6 = {N(h.B / 6, 3)} m ise taban basıncı yamuk; aşılırsa zemin çekme almadığından basınç üçgen dağıtılır (temas boyu 3·(B/2 − e)). " +
                       $"Statik durumda bileşkenin çekirdek içinde kalması (e ≤ B/6), deprem durumunda e ≤ B/3 = {N(h.B / 3, 3)} m aranmıştır. Taban basıncı tasarım taşıma gücü qt = {N(g.Qt, 0)} kPa ile karşılaştırılmıştır.");
            p.Tablo(new[] { "Yük birleşimi", "N (kN/m)", "M (kN·m/m)", "e (m)", "qmax (kPa)", "qmin (kPa)", "Temas (m)", "qmax / qt" },
                h.TabanGerilmeleri.Select(t => new[] { t.K.Ad, N(t.N), N(t.M), N(t.E, 3), N(t.Qmax, 1), N(t.Qmin, 1), N(t.Temas), N(t.Qmax / g.Qt) }).ToList(),
                new[] { 136.0, 56, 64, 46, 58, 56, 50, 50 }, (i, c) => c == 7 && h.TabanGerilmeleri[i].Qmax > g.Qt, 8.5);
            p.Tablo(new[] { "Durum (G + Q ± E)", "N (kN/m)", "M (kN·m/m)", "e (m)", "Sınır (m)", "Sonuç" },
                h.Durumlar.Select(d => { double s = d.Kv == 0 ? h.B / 6 : h.B / 3; return new[] { d.Ad, N(d.N), N(d.M), N(d.E, 3), N(s, 3), Math.Abs(d.E) <= s ? "Uygun" : "YETERSİZ" }; }).ToList(),
                new[] { 170.0, 70, 80, 60, 70, 66 }, (i, c) => c == 5 && h.Durumlar.ElementAt(i) is var d && Math.Abs(d.E) > (d.Kv == 0 ? h.B / 6 : h.B / 3), 9);
            p.Cizim(165, (gx, r) =>
            {
                var ds = h.Durumlar.ToList(); double w = (r.Width - 12) / ds.Count;
                for (int i = 0; i < ds.Count; i++) RaporSekil.Taban(gx, new XRect(r.X + i * (w + 6), r.Y, w, r.Height), h, ds[i], ds[i].Kv == 0 ? h.B / 6 : h.B / 3);
            });
            p.Paragraf("Şekil 4.1 – Servis birleşimlerinde (G + Q ± E) taban basıncı dağılımı, bileşkenin yeri ve dışmerkezlik sınırı (noktalı). Kırmızı kesikli çizgi tasarım taşıma gücü qt.", 8.5, italik: true);
            if (h.ToptanStatik != null)
            {
                p.Baslik("4.4. Toptan göçme (genel stabilite)", 11);
                double fiT = g.ToptanFi > 0 ? g.ToptanFi : g.Fi;
                p.Paragraf("Duvarı ve arkasındaki zemini birlikte kesen, temelin altından geçen dairesel kayma yüzeyleri basitleştirilmiş Bishop dilim yöntemiyle incelenmiştir: " +
                           "Gs = Σ[(c′·b + W·tan φ′) / mα] / Σ[W·sin α + kh·W·a / R], mα = cos α + sin α·tan φ′ / Gs. W dilim ağırlığı (zemin, beton ve sürşarj), α dilim tabanının eğimi, a deprem kuvvetinin daire merkezine düşey uzaklığı. " +
                           $"Daire merkezi ve yarıçapı taranarak en küçük güvenlik sayısını veren daire bulunmuştur. Zemin: φ′ = {N(fiT, 1)}°, c′ = {N(g.ToptanC, 1)} kPa, γ = {N(g.Gamma, 1)} kN/m³. Yeraltı suyu ve zemin tabakalanması dikkate alınmamıştır.");
                var sat = new List<(string Ad, DuvarHesap.KaymaDairesi K, double Sinir, double Kh)> { ("Statik", h.ToptanStatik, g.ToptanStatikGs, 0) };
                if (h.ToptanDeprem != null) sat.Add(("Deprem", h.ToptanDeprem, g.ToptanDepremGs, h.Kh));
                p.Tablo(new[] { "Durum", "kh", "Merkez x (m)", "Merkez y (m)", "R (m)", "Çıkış x", "Giriş x", "Gs", "Sınır", "Sonuç" },
                    sat.Select(s => new[] { s.Ad, N(s.Kh, 3), N(s.K.Xo), N(s.K.Yo), N(s.K.R), N(s.K.XCikis), N(s.K.XGiris), N(s.K.Gs), N(s.Sinir), s.K.Gs + 1e-9 >= s.Sinir ? "Uygun" : "YETERSİZ" }).ToList(),
                    new[] { 56.0, 40, 62, 62, 46, 50, 50, 44, 44, 62 }, (i, c) => c >= 7 && sat[i].K.Gs + 1e-9 < sat[i].Sinir, 8.5);
                p.Paragraf("Koordinatlar: x temel ön ucundan arkaya, y temel altından yukarı. Çıkış: dairenin ön zemini kestiği nokta; giriş: arka zemini kestiği nokta.");
                p.Cizim(230, (gx, r) => RaporSekil.Toptan(gx, r, h));
                p.Paragraf("Şekil 4.2 – Kritik kayma daireleri (statik ve deprem); nokta daire merkezi.", 8.5, italik: true);
            }
        }

        private static void Betonarme(PdfYazici p, DuvarHesap h)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("5. BETONARME HESAP", 12);
            p.Baslik("5.1. Yük birleşimleri (TS 500 6.2.6)", 11);
            p.Paragraf("G: duvar ve zemin ağırlıkları, Q: sürşarj, H: toprak (ve su) itkisi, E: deprem etkileri (dinamik itki artımı, eylemsizlik kuvvetleri). Sürşarjın yatay itkisi hareketli yük katsayısıyla alınmıştır.");
            p.Tablo(new[] { "Birleşim", "G", "Q", "H", "Sürşarj itkisi", "E" },
                h.Birlesimler.Select(b => new[] { b.Ad, N(b.FG, 1), N(b.FQ, 1), N(b.FH, 1), N(b.FS, 1), b.FE > 0 ? (b.Kv > 0 ? "1,0 (düşey yukarı)" : "1,0 (düşey aşağı)") : "—" }).ToList(),
                new[] { 170.0, 50, 50, 50, 80, 116 }, null, 9);
            void KontrolTablosu(Func<Kontrol, bool> sec)
            {
                var kl = h.Kontroller.Where(sec).ToList(); if (kl.Count == 0) return;
                p.Tablo(new[] { "Kontrol", "Etki", "Dayanım", "Birim", "Oran", "Sonuç" },
                    kl.Select(k => new[] { k.Ad, N(k.Istem), N(k.Kapasite), k.Birim, N(k.Oran), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                    new[] { 256.0, 58, 58, 50, 40, 54 }, (i, c) => c >= 4 && !kl[i].Yeterli, 8);
            }
            if (g.Agirlik)
            {
                p.Baslik("5.2. Donatısız beton gerilme tahkikleri (1 m şerit)", 11);
                p.Paragraf("Kesitte σ = N / A ± 6·M / t² ile çekme ve basınç gerilmeleri hesaplanmış; çekme gerilmesi fctd, basınç gerilmesi 0,85·fcd, kesme kuvveti 0,65·fctd·b·t ile karşılaştırılmıştır. Gövde kesitlerinde N, kesit üstündeki beton ağırlığı ve itkinin düşey bileşenidir; temel çıkıntıları taban basıncıyla yüklü konsoldur.");
                p.Tablo(new[] { "Kesit", "y (m)", "t (cm)", "σçekme (kPa)", "σbasınç (kPa)", "Vd (kN/m)", "Belirleyici birleşim" },
                    h.DonatisizKesitler.Select(d => new[] { d.Ad, N(d.Y), N(d.T * 100, 0), N(d.SigCekme, 0), N(d.SigBasinc, 0), N(d.V), d.KombC }).ToList(),
                    new[] { 150.0, 40, 40, 62, 62, 54, 108 }, null, 8.5);
                KontrolTablosu(k => k.Grup == "Donatısız beton");
                return;
            }
            if (g.Payandali || g.Bodrum)
            {
                p.Baslik(g.Payandali ? "5.2. Gövde, topuk ve payanda hesapları" : "5.2. Perde hesabı (altta ankastre, üstte mafsallı)", 11);
                p.Paragraf($"Eğilme: As = 0,85·fcd·b·a / fyd; kesme: Vd ≤ Vcr = 0,65·fctd·b·d; en az çekme donatısı oranı ρmin = {N(g.MinOran, 4)}." +
                    (g.Payandali ? $" Payanda aralığı s = {N(g.PayandaAra)} m; payanda T kesitli konsol kiriş olarak eğik yüze paralel donatıyla, kesme etkisi yatay bağları etriye sayarak (Vcr + Vw ≤ 0,22·fcd·b·d) tahkik edilmiştir."
                                 : $" Belirleyici birleşimde mesnet (temel) momenti {N(h.BodrumMmesnet)} kN·m/m, açıklık momenti {N(h.BodrumMaciklik)} kN·m/m (temel üstünden {N(h.BodrumYaciklik)} m), mesnet kesmesi {N(h.BodrumVmesnet)} kN/m, döşeme tepkisi {N(h.BodrumR)} kN/m'dir."));
                KontrolTablosu(k => k.Grup == "Betonarme");
                p.Baslik("5.3. Dağıtma ve yapısal donatılar", 11);
                p.Deger("Gövde yatay donatısı (arka / ön yüz)", "", $"{h.GovdeYatayArka} / {h.GovdeYatayOn}");
                p.Deger("Temel alt / üst enine donatısı", "", $"{h.TemelAlt} / {h.TemelUst}");
                p.Deger("Gövde çirozu", "", h.CirozX > 0 ? $"ø8, {h.CirozX:0} × {h.CirozY:0} cm" : "ø8, 4 adet/m²", "", "≥ 4 adet/m², çubuk kesişimlerinde");
                ElleTablosu(p, h);
                return;
            }
            p.Baslik("5.2. Kesit hesapları (1 m şerit)", 11);
            p.Paragraf($"Eğilme: As = 0,85·fcd·b·a / fyd, a = d − √(d² − 2·Md / (0,85·fcd·b)). Kesme: Vd ≤ Vcr = 0,65·fctd·b·d (kesme donatısı kullanılmamıştır). En az çekme donatısı oranı ρmin = {N(g.MinOran, 4)}. " +
                       "Gövde, temele ankastre konsol olarak; ön ampatman taban basıncıyla (alt lif çekme), arka ampatman üstündeki zemin, sürşarj ve öz ağırlık ile taban basıncının farkıyla (üst lif çekme) hesaplanmıştır." + (g.TopukPv ? " Taban basıncında kullanılan aktif itki düşey bileşeni, topuk ucuna inen yük olarak arka ampatman momentine de katılmıştır." : " Aktif itkinin düşey bileşeni arka ampatman yükü olarak alınmamıştır (kullanıcı seçimi).") + " Kesme, mesnet yüzünden d uzaklıktaki kesitte alınmıştır.");
            var ks = new List<KesitSonuc> { h.Govde };
            if (g.OnAmp > 1e-6) ks.Add(h.OnAmpKesit);
            if (h.B - h.Xb(h.Hk) > 1e-6) { ks.Add(h.ArkaAmpUst); if (h.ArkaAmpAlt.Md > 1e-6) ks.Add(h.ArkaAmpAlt); }
            p.Tablo(new[] { "Kesit", "h (cm)", "d (cm)", "Md (kN·m)", "As (cm²)", "As,min", "Seçilen", "As,mevcut" },
                ks.Select(s => new[] { $"{s.Ad} ({s.Yuz})", N(s.H * 100, 0), N(s.D * 100, 1), N(s.Md), N(s.AsHesap), N(s.AsMin), s.Don?.ToString() ?? "—", s.Don != null ? N(s.Don.As) : "—" }).ToList(),
                new[] { 170.0, 40, 44, 62, 52, 48, 56, 44 }, (i, c) => c >= 6 && (ks[i].Don == null || ks[i].Don.As + 1e-6 < ks[i].AsGerekli), 8.5);
            p.Tablo(new[] { "Kesit", "Belirleyici birleşim (moment)", "Vd (kN)", "Vcr (kN)", "Vd / Vcr", "Belirleyici birleşim (kesme)" },
                ks.Select(s => new[] { s.Ad, s.KombM, N(s.Vd), N(s.Vcr), N(s.Vd / s.Vcr), s.KombV }).ToList(),
                new[] { 130.0, 124, 50, 50, 44, 118 }, (i, c) => c == 4 && ks[i].Vd > ks[i].Vcr, 8.5);
            if (!h.TekParca && h.GovdeUstDonati != null && h.UstDonatiAlt > h.Hk + 1e-6)
                p.Paragraf($"Gövde arka yüz donatısı kademelendirilmiştir: temel altından {N(h.UstDonatiAlt)} m yukarıdan itibaren {h.GovdeUstDonati} (gerekli {N(h.GovdeAsGerekli(h.UstDonatiAlt, h.GovdeUstDonati.Cap))} cm²/m, mevcut {N(h.GovdeUstDonati.As)} cm²/m); filizler {N(h.FilizUst)} m kotuna kadar uzatılmıştır (çekme yüzünde bindirme {N(h.BindirmeCekme(h.GovdeUstDonati.Cap) * 100, 0)} cm = 1,5·lb, TS 500 9.2).");
            if (!h.TekParca && h.GovdeUst2Donati != null)
                p.Paragraf($"İkinci kademe: temel altından {N(h.Ust2DonatiAlt)} m yukarıdan itibaren {h.GovdeUst2Donati} (gerekli {N(h.GovdeAsGerekli(h.Ust2DonatiAlt, h.GovdeUst2Donati.Cap))} cm²/m, mevcut {N(h.GovdeUst2Donati.As)} cm²/m). Aynı çapta aralığın iki katına çıkması, iki çubuktan birinin o kotta kesildiği anlamına gelir.");
            p.Cizim(210, (gx, r) => RaporSekil.Ampatman(gx, r, h));
            p.Paragraf("Şekil 5.1 – Arka ampatman için belirleyici birleşimde topuk üstündeki yükler, itkinin topuk ucuna inen düşey bileşeni ve taban basıncı (yukarı); kesikli çizgiler eğilme momentinin alındığı gövde yüzleridir.", 8.5, italik: true);
            p.Baslik("5.3. Gövde boyunca moment ve gerekli donatı", 11);
            p.Cizim(200, (gx, r) => RaporSekil.Govde(gx, r, h));
            p.Paragraf("Şekil 5.2 – Gövde boyunca tasarım momenti zarfı ile gerekli ve konulan arka yüz donatısı (kesim: donatının azaltıldığı kot).", 8.5, italik: true);
            var sat = new List<string[]>();
            for (int i = 0; i <= 5; i++)
            {
                double y = h.Hk + (h.Ys - h.Hk) * i / 5; if (i == 5) break;
                double md = h.Birlesimler.Max(b => h.GovdeTesir(y, b).M), vd = h.Birlesimler.Max(b => h.GovdeTesir(y, b).V);
                sat.Add(new[] { N(y), N(h.GovdeKal(y) * 100, 1), N(md), N(vd), h.GovdeAna != null ? N(h.GovdeAsGerekli(y, h.GovdeAna.Cap)) : "—" });
            }
            p.Tablo(new[] { "Kot (temel altından, m)", "Kalınlık (cm)", "Md (kN·m/m)", "Vd (kN/m)", "As,gerekli (cm²/m)" }, sat, new[] { 130.0, 90, 100, 90, 106 }, null, 9);
            p.Baslik("5.4. Dağıtma ve yapısal donatılar", 11);
            p.Deger("Gövde yatay donatısı (arka / ön yüz)", "", $"{h.GovdeYatayArka} / {h.GovdeYatayOn}", "", $"iki yüz toplamı ≥ {N(g.YatayOran, 4)}; arka ≥ ana / 5");
            p.Deger("Gövde ön yüz düşey donatısı", "", h.GovdeOnDusey?.ToString() ?? "—", "", $"oran ≥ {N(g.OnDuseyOran, 4)}");
            p.Deger("Temel alt / üst enine donatısı", "", $"{h.TemelAlt} / {h.TemelUst}");
            p.Deger("Temel boyuna (dağıtma) donatısı alt / üst", "", $"{h.TemelBoyunaAlt} / {h.TemelBoyunaUst}", "", "her yüz ≥ 0,001·b·h ve ana / 5");
            p.Deger("Gövde çirozu", "", h.CirozX > 0 ? $"ø8, {h.CirozX:0} × {h.CirozY:0} cm" : "ø8, 4 adet/m²", "", "≥ 4 adet/m², çubuk kesişimlerinde");
            ElleTablosu(p, h);
            if (g.Dis) { p.Baslik("5.5. Kayma dişi", 11); KontrolTablosu(k => k.Ad.StartsWith("Kayma dişi")); }
        }

        /// <summary>Elle seçilen donatılar (hesaplanan ile karşılaştırmalı).</summary>
        private static void ElleTablosu(PdfYazici p, DuvarHesap h)
        {
            var elle = DuvarHesap.ElleAlanlar.Where(a => h.ElleVar(a.Anahtar)).ToList();
            if (elle.Count > 0)
            {
                p.Paragraf("Aşağıdaki donatılar tasarımcı tarafından elle seçilmiştir; kesit kontrolleri seçilen donatıyla yapılmıştır.", 9, italik: true);
                p.Tablo(new[] { "Donatı", "Hesaplanan", "Elle seçilen", "Gerekli As (cm²/m)", "Mevcut As (cm²/m)" },
                    elle.Select(a => { var k = h.KullanilanDonati(a.Anahtar); var o = h.Otomatik.GetValueOrDefault(a.Anahtar); double ger = a.Anahtar == "GovdeUst" && k != null ? h.GovdeAsGerekli(h.UstDonatiAlt, k.Cap) : k?.Gerekli ?? 0;
                        return new[] { a.Ad, o?.ToString() ?? "kademe yok", k?.ToString() ?? "kademe yok", k != null && ger > 0 ? N(ger) : "—", k != null ? N(k.As) : "—" }; }).ToList(),
                    new[] { 180.0, 76, 76, 90, 90 }, (i, c) => c == 4 && h.KullanilanDonati(elle[i].Anahtar) is Donati k && k.Gerekli > k.As + 1e-6, 9);
            }
        }

        private static void Donati(PdfYazici p, DuvarHesap h, DuvarPafta pafta)
        {
            var g = h.G;
            p.YeniSayfa();
            p.Baslik("6. DONATI YERLEŞİMİ VE METRAJ", 12);
            p.Cizim(430, (gx, r) => CizimPdf.Ciz(gx, r, pafta.Acik("kesit"), 0.7));
            p.Bosluk(4);
            p.Tablo(new[] { "Poz", "Yer", "Donatı", "Adet", "Boy (cm)", "Toplam (m)", "Ağırlık (kg)" },
                h.Pozlar.Select(q => new[] { q.No.ToString(), q.Ad, q.Ciroz ? $"ø{q.Cap}" : $"ø{q.Cap}/{q.Ara.ToString("0.#", Tr)}", q.Adet.ToString(), N(q.Boy * 100, 0), N(q.Adet * q.Boy, 1), N(q.Kg, 1) })
                    .Append(new[] { "", "TOPLAM (fire hariç)", "", "", "", "", N(h.DemirKg, 0) }).ToList(),
                new[] { 36.0, 190, 64, 44, 56, 62, 64 }, null, 8.5);
            p.Deger("Beton", g.Beton, N(h.BetonM3, 1), "m³", $"{N(h.AlanBeton, 3)} m²/m × {N(g.Uzunluk)} m");
            p.Deger("Kalıp", "", N(h.KalipM2, 1), "m²");
            p.Deger("Donatı", g.Celik, N(h.DemirKg, 0), "kg", $"{N(h.DemirKg / Math.Max(1e-9, h.BetonM3), 0)} kg/m³");
        }

        private static void Sonuc(PdfYazici p, DuvarHesap h)
        {
            p.YeniSayfa();
            p.Baslik("7. SONUÇ", 12);
            p.Tablo(new[] { "Kontrol", "Etki", "Dayanım", "Birim", "Oran", "Sonuç" },
                h.Kontroller.Select(k => new[] { k.Ad, N(k.Istem), N(k.Kapasite), k.Birim, N(k.Oran), k.Yeterli ? "Uygun" : "YETERSİZ" }).ToList(),
                new[] { 256.0, 58, 58, 50, 40, 54 }, (i, c) => c >= 4 && !h.Kontroller[i].Yeterli, 8);
            p.Sonuc(h.HepsiYeterli ? "İstinat duvarı, seçilen boyut ve donatılarla devrilme, kayma, taban basıncı ve betonarme kesit kontrollerinin tümünü sağlamaktadır."
                                   : "Yetersiz kontrol bulunmaktadır; duvar boyutları değiştirilmelidir.", h.HepsiYeterli);
            p.Baslik("Uygulama notları", 11);
            foreach (var n in CizimUret.Notlar(h)) p.Paragraf("•  " + n, 9.5, girinti: 6);
            p.Paragraf("Toptan göçme (şev stabilitesi) ve oturma tahkikleri bu raporun kapsamı dışındadır; gerekli durumlarda zemin etüdü çerçevesinde ayrıca değerlendirilmelidir.", 9.5, italik: true);
        }
    }

    internal static partial class Program
    {
        static partial void RaporYaz(DuvarHesap h, string pdf, System.Text.StringBuilder log)
        {
            try { DuvarRapor.Uret(h, pdf, false); log.AppendLine("PDF: " + pdf); } catch (Exception ex) { log.AppendLine("PDF HATASI: " + ex); }
        }
    }
}
