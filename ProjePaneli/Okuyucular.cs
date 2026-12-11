using System.Globalization;
using System.Text.RegularExpressions;
using Beykent.Proje;
using GesRaporu;
using IstinatDuvari;

namespace ProjePaneli
{
    /// <summary>
    /// Proje dosyalarından kartı dolduran okuyucular. Hepsi "önerir": dolu ve farklı bir alanı ezmez, çelişki olarak gösterir.
    /// Okuma sırası önceliktir: mimari DWG → statik DWG → ST4 → zemin etüdü → tablolar → genel ayar.
    /// </summary>
    public static class Okuyucular
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <param name="yalniz">Yalnız bu dosya türleri yeniden okunur (null: hepsi). Etüt OCR uzun sürdüğü için değişmeyen kaynak atlanır.</param>
        public static void HepsiniOku(ProjeKarti k, List<string> notlar, Action<string> durum = null, HashSet<string> yalniz = null)
        {
            Dene("Mimari DWG", notlar, () => { var y = k.Dosya("MimariDwg"); if ((yalniz == null || yalniz.Contains("MimariDwg")) && File.Exists(y)) { durum?.Invoke("Mimari proje okunuyor…"); DwgOku(k, y, Kaynaklar.MimariDwg, notlar); } });
            Dene("Statik DWG", notlar, () => { var y = k.Dosya("StatikDwg"); if ((yalniz == null || yalniz.Contains("StatikDwg")) && File.Exists(y)) { durum?.Invoke("Statik proje okunuyor…"); DwgOku(k, y, Kaynaklar.StatikDwg, notlar); } });
            Dene("ST4", notlar, () => { var y = k.Dosya("St4"); if ((yalniz == null || yalniz.Contains("St4")) && File.Exists(y)) { durum?.Invoke("ST4 okunuyor…"); St4Oku(k, y, notlar); } });
            Dene("Sismik tehlike haritası", notlar, () => { var y = k.Dosya("SismikHarita"); if ((yalniz == null || yalniz.Contains("SismikHarita")) && File.Exists(y)) { durum?.Invoke("Sismik tehlike haritası okunuyor…"); SismikOku(k, y, notlar); } });
            Dene("Zemin etüdü", notlar, () => { var y = k.Dosya("ZeminEtudu"); if ((yalniz == null || yalniz.Contains("ZeminEtudu")) && File.Exists(y)) { durum?.Invoke("Zemin etüdü okunuyor…"); EtutOku(k, y, notlar, durum); } });
            Dene("Tablolar", notlar, () => TablolardanTamamla(k, notlar));
            GenelAyar.Yukle().KartaUygula(k);
            // Bloğa özel dosyalar (blok başına ayrı ST4 / statik / mimari)
            foreach (var a in k.Dosyalar.Keys.Where(x => x.Contains((char)64)).OrderBy(x => x).ToList())
            {
                string tur = ProjeKarti.DosyaTuru(a), blok = ProjeKarti.DosyaBlogu(a), y = k.Dosya(a);
                if ((yalniz != null && !yalniz.Contains(a)) || !File.Exists(y)) continue;
                k.BlokEkle(blok);
                Dene(AlanKatalogu.DosyaEtiketi(a), notlar, () =>
                {
                    durum?.Invoke($"{blok}: {Path.GetFileName(y)} okunuyor…");
                    if (tur == "St4") St4Oku(k, y, notlar, blok); else DwgOku(k, y, DosyaKaynagi[tur], notlar, blok);
                });
            }
            foreach (var a in AlanKatalogu.Dosyalar.Select(d => d[0]).Concat(k.Dosyalar.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToList()) k.DosyaOkundu(a);   // sonradan değişirse panel fark eder
        }


        public static readonly Dictionary<string, string> DosyaKaynagi = new()
        {
            ["St4"] = Kaynaklar.St4, ["MimariDwg"] = Kaynaklar.MimariDwg, ["StatikDwg"] = Kaynaklar.StatikDwg, ["ZeminEtudu"] = Kaynaklar.Etut, ["SismikHarita"] = Kaynaklar.Sismik,
        };

        /// <summary>
        /// Kartı kendiliğinden güncel tutar (arayüzsüz; diğer programlar "--guncelle" ile çağırır):
        /// kart yoksa proje kökünde oluşturur; yeni gelen / yenilenen kaynak varsa yeniden okur ve kaydeder.
        /// Mühendisin elle seçtiği dosya türüne dokunmaz. Dönüş: kart (bulunamadı ve oluşturulamadıysa null).
        /// </summary>
        public static ProjeKarti Guncelle(string dosyaVeyaKlasor, List<string> notlar)
        {
            var k = ProjeKarti.Bul(dosyaVeyaKlasor);
            if (k == null)
            {
                string kok = DosyaBul.KokBul(dosyaVeyaKlasor);
                if (kok == null) return null;
                k = ProjeKarti.Yeni(kok);
                foreach (var kv in DosyaBul.Tara(kok)) { k.Dosyalar[kv.Key] = kv.Value; k.BlokEkle(ProjeKarti.DosyaBlogu(kv.Key)); }
                HepsiniOku(k, notlar);
                k.Kaydet();
                notlar.Insert(0, "Proje kartı oluşturuldu: " + k.Yol);
                return k;
            }
            var deg = DosyaBul.Degisenler(k).Where(x => !k.ElleSecilen.Contains(x.Anahtar)).ToList();
            if (deg.Count == 0) return k;
            DegisikligiUygula(k, deg, notlar);
            k.Kaydet();
            return k;
        }

        /// <summary>Değişen kaynakları karta işler ve yeniden okur; neyin değiştiğini notlara yazar.</summary>
        public static void DegisikligiUygula(ProjeKarti k, List<(string Anahtar, string Yol, string Neden)> deg, List<string> notlar, Action<string> durum = null)
        {
            var once = AlanKatalogu.Alanlar.ToDictionary(t => t.Anahtar, t => k.Gosterim(t.Anahtar));
            int celiskiOnce = k.Celiskiler().Count;
            foreach (var (a, yol, neden) in deg)
            {
                k.Dosyalar[a] = yol; k.Yoksayilan.Remove(a); k.BlokEkle(ProjeKarti.DosyaBlogu(a)); k.AdaylariSil(DosyaKaynagi[ProjeKarti.DosyaTuru(a)], ProjeKarti.DosyaBlogu(a));
                notlar.Add($"{AlanKatalogu.DosyaEtiketi(a)}: {Path.GetFileName(yol)} ({neden})");
            }
            HepsiniOku(k, notlar, durum, deg.Select(x => x.Anahtar).ToHashSet(StringComparer.OrdinalIgnoreCase));
            var fark = AlanKatalogu.Alanlar.Where(t => once[t.Anahtar] != k.Gosterim(t.Anahtar))
                .Select(t => $"{t.Etiket}: {(once[t.Anahtar].Length == 0 ? "(boş)" : once[t.Anahtar])} → {k.Gosterim(t.Anahtar)}").ToList();
            notlar.Add(fark.Count == 0 ? "Yeni dosyalar okundu: değerlerde değişiklik yok." : "Değişen alanlar: " + string.Join("; ", fark));
            int c = k.Celiskiler().Count - celiskiOnce;
            if (c > 0) notlar.Add($"{c} alanda yeni dosya karttakinden farklı değer veriyor: Proje Paneli'nde turuncu satırlara bakın.");
        }
        private static void Dene(string ad, List<string> notlar, Action a)
        {
            try { a(); }
            catch (Exception ex) { notlar.Add($"{ad} okunamadı: {ex.Message}"); }
        }

        // ------------------------------------------------------------------ DWG kapağı
        /// <summary>Mimari ya da statik proje kapağı (GES / Kazı raporlarıyla aynı okuyucu). Çok kapaklı çizimde bloklar ayrılır.</summary>
        public static void DwgOku(ProjeKarti k, string yol, string kaynak, List<string> notlar, string zorBlok = null)
        {
            var b = DwgBilgi.Oku(yol);
            string dosya = Path.GetFileName(yol);
            var kapaklar = new List<(string Blok, Dictionary<string, string> Deger)>();
            if (b.Bloklar.Count <= 1)
            {
                if (b.Bloklar.Count == 1) b.BlokSec(b.Bloklar[0]);
                kapaklar.Add(("", KapakDegerleri(b)));
            }
            else
            {
                // Adı okunamayan kapak ("Kapak 2"): diğerleri tek harfse ve dizide tek boşluk varsa o harf (A, C, D + adsız → B)
                var harfler = b.Bloklar.Select(x => DwgBilgi.Etiketle(x.Ad)).Select(x => Regex.Match(x, @"^([A-ZÇĞİÖŞÜ]) BLOK$")).Where(m => m.Success).Select(m => m.Groups[1].Value[0]).ToList();
                var adsiz = b.Bloklar.Where(x => Regex.IsMatch(x.Ad ?? "", @"^Kapak \d+$", RegexOptions.IgnoreCase)).ToList();
                string tahmin = null;
                if (adsiz.Count == 1 && harfler.Count >= 2 && harfler.All(c => c >= 'A' && c <= 'Z'))
                {
                    var bos = Enumerable.Range(harfler.Min(), harfler.Max() - harfler.Min() + 1).Select(i => (char)i).Except(harfler).ToList();
                    if (bos.Count == 1) tahmin = bos[0] + " BLOK";
                }
                foreach (var bl in b.Bloklar)
                {
                    b.BlokSec(bl);
                    string ad = adsiz.Contains(bl) && tahmin != null ? tahmin : bl.Gorunen;
                    if (adsiz.Contains(bl) && tahmin != null) notlar.Add($"{Path.GetFileName(yol)}: bir kapağın blok adı okunamadı; sıradaki boşluğa göre \"{tahmin}\" sayıldı (Panel'de kontrol edin).");
                    kapaklar.Add((k.BlokAdi(ad), KapakDegerleri(b)));
                }
                // Bilgiler her kapakta aynı olsa da bloklar kartta görünsün
                foreach (var kp in kapaklar) k.BlokEkle(kp.Blok);
            }

            // Yapı denetim firması: etiket olmayan "… YAPI DENETİM" yazısı (Kazı Raporu'ndaki kural)
            var yd = b.Yazilar.Select(y => DwgBilgi.Duz(y.Metin)).FirstOrDefault(t =>
            {
                var u = t.ToUpper(Tr);
                return u.Contains("YAPI DENET") && u.Length < 60 && !u.Contains("FİRMA") && !u.Contains("YETKİL") && !u.Contains("ONAY") && !u.StartsWith("YAPI DENET");
            });
            if (!string.IsNullOrWhiteSpace(yd)) k.Oner("Taraflar.YapiDenetim", Tr.TextInfo.ToTitleCase(yd.Trim().ToLower(Tr)), kaynak, dosya);

            int adet = 0;
            foreach (var anahtar in kapaklar.SelectMany(x => x.Deger.Keys).Distinct().ToList())
            {
                var degerler = kapaklar.Select(x => (x.Blok, V: x.Deger.GetValueOrDefault(anahtar, ""))).Where(x => x.V.Length > 0).ToList();
                if (degerler.Count == 0) continue;
                bool hepsiAyni = degerler.All(x => ProjeKarti.Esit(anahtar, x.V, degerler[0].V));
                if (kapaklar.Count == 1 && !string.IsNullOrEmpty(zorBlok))
                {   // bloğun kendi çizimi: yalnız ortak değerden farklı olan bloğa yazılır
                    if (!(k.Alan(anahtar, zorBlok) == k.Alan(anahtar) && ProjeKarti.Esit(anahtar, k.Al(anahtar), degerler[0].V))) k.Oner(anahtar, degerler[0].V, kaynak, dosya, zorBlok);
                }
                else if (kapaklar.Count == 1 || (hepsiAyni && degerler.Count == kapaklar.Count))
                    k.Oner(anahtar, degerler[0].V, kaynak, dosya);
                else
                    foreach (var (blok, v) in degerler) k.Oner(anahtar, v, kaynak, dosya, blok);
                adet++;
            }
            if (kapaklar.Count > 1) notlar.Add($"{dosya}: {kapaklar.Count} kapak (blok) bulundu: {string.Join(", ", kapaklar.Select(x => x.Blok))}.");
            notlar.Add(adet > 0 ? $"{dosya}: kapaktan {adet} alan okundu." : $"{dosya}: kapak bilgisi bulunamadı.");
        }

        private static Dictionary<string, string> KapakDegerleri(DwgBilgi b)
        {
            var d = new Dictionary<string, string>();
            string K(string a) => b.Kapak.TryGetValue(a, out var v) ? DwgBilgi.Duz(v).Trim() : "";
            string il = b.Il ?? "", ilce = b.Ilce ?? "", mah = K("MAHALLE");
            // Kapakta "KONYA / SELÇUKLU / YAZIR" gibi birleşik mahalle
            if (mah.Contains('/'))
            {
                var p = mah.Split('/').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                if (p.Length > 0) mah = p[^1];
                if (p.Length >= 3) { if (il.Length == 0) il = p[0]; if (ilce.Length == 0) ilce = p[1]; }
            }
            if (mah.Length > 0) mah = DwgBilgi.MahalleSade(mah);
            void E(string anahtar, string v) { if (!string.IsNullOrWhiteSpace(v)) d[anahtar] = v.Trim(); }
            E("Kimlik.Il", il); E("Kimlik.Ilce", ilce); E("Kimlik.Mahalle", mah);
            E("Kimlik.Pafta", K("PAFTA")); E("Kimlik.Ada", K("ADA")); E("Kimlik.Parsel", K("PARSEL"));
            E("Kimlik.Yuzolcumu", Regex.Replace(K("YÜZÖLÇÜMÜ"), @"\s*m\s*[²2]\s*$", "", RegexOptions.IgnoreCase));
            string sahip = K("YAPI SAHİBİ");
            if (!Regex.IsMatch(sahip.ToUpper(Tr), "MÜTEAHH|MÜELLİF|^FİRMA|YAPI DENET")) E("Taraflar.YapiSahibi", sahip);   // komşu hücrenin etiketi değer sanılmasın
            E("Yapi.Cinsi", K("CİNSİ")); E("Yapi.KatAdedi", K("KAT ADEDİ")); E("Yapi.KullanimAmaci", K("KULLANIM AMACI"));
            return d;
        }

        // ------------------------------------------------------------------ ST4
        public static void St4Oku(ProjeKarti k, string yol, List<string> notlar, string blok = null)
        {
            var s = St4Deprem.Oku(yol);
            if (s == null) { notlar.Add($"{Path.GetFileName(yol)}: deprem parametreleri okunamadı."); return; }
            s.KartaOner(k, Path.GetFileName(yol), blok);
            notlar.Add($"{Path.GetFileName(yol)}: SDS={s.Sds.ToString("0.###", Tr)}, SD1={s.Sd1.ToString("0.###", Tr)}, Ss={s.Ss.ToString("0.###", Tr)}, S1={s.S1.ToString("0.###", Tr)}.");
        }

        // ------------------------------------------------------------------ sismik tehlike haritası
        /// <summary>
        /// AFAD "Türkiye Deprem Tehlike Haritaları İnteraktif Web Uygulaması" çıktısı (özet ya da "Detay Raporu").
        /// Birden çok deprem düzeyi varsa DD-2 bölümü okunur: enlem, boylam, zemin sınıfı, Ss, S1, PGA, SDS, SD1.
        /// </summary>
        public static void SismikOku(ProjeKarti k, string yol, List<string> notlar)
        {
            string dosya = Path.GetFileName(yol);
            string t = ZeminRaporu.Metin(yol);
            if (!Regex.IsMatch(t, @"Deprem\s+Tehlike\s+Harita", RegexOptions.IgnoreCase)) { notlar.Add($"{dosya}: sismik tehlike haritası çıktısı değil, okunmadı."); return; }
            // Her "Kullanıcı Girdileri" bir deprem düzeyidir; DD-2 olan (yoksa ilk) bölüm
            var bolumler = Regex.Split(t, @"Kullanıcı\s+Girdileri").Skip(1).ToList();
            if (bolumler.Count == 0) bolumler.Add(t);
            string b = bolumler.FirstOrDefault(x => Regex.IsMatch(x, @"DD\s*-\s*2")) ?? bolumler[0];
            string duzey = Regex.Match(b, @"DD\s*-\s*(\d)") is { Success: true } dm ? "DD-" + dm.Groups[1].Value : "";
            const string N = @"(\d+[.,]\d+)";
            int adet = 0;
            void O(string anahtar, string v) { if (!string.IsNullOrEmpty(v)) { k.Oner(anahtar, v.Replace(',', '.'), Kaynaklar.Sismik, dosya + (duzey.Length > 0 ? " · " + duzey : "")); adet++; } }
            string G(string desen) { var m = Regex.Match(b, desen, RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : ""; }
            O("Deprem.Enlem", G(@"Enlem\s*:?\s*" + N)); O("Deprem.Boylam", G(@"Boylam\s*:?\s*" + N));
            // Zemin sınıfı girdilerde (tablolardan önce) tek başına duran ZA…ZF
            string girdi = Regex.Split(b, @"Çıktılar")[0];
            O("Deprem.ZeminSinifi", Regex.Match(girdi, @"\bZ[A-F]\b").Value);
            // Çıktılar satırı: "S = 0.310 S = 0.074 [S = SDS S = SD1] PGA = …"
            var cik = Regex.Match(b, @"Çıktılar([\s\S]*?)(?:S\s*S?\s*:\s*Kısa|PGA\s*:)");
            var s = Regex.Matches(cik.Groups[1].Value, @"\bS\s*=\s*" + N).Select(m => m.Groups[1].Value).ToList();
            if (s.Count >= 2) { O("Deprem.Ss", s[0]); O("Deprem.S1", s[1]); }
            O("Deprem.Pga", Regex.Match(cik.Groups[1].Value, @"PGA\s*=\s*" + N).Groups[1].Value);
            // Detay raporu: "S = S F = 0.310 x 1.552 = 0.481" (SDS), ardından SD1
            var tas = Regex.Matches(b, N + @"\s*x\s*" + N + @"\s*=\s*" + N).Select(m => m.Groups[3].Value).ToList();
            if (tas.Count >= 2) { O("Deprem.Sds", tas[0]); O("Deprem.Sd1", tas[1]); }
            else if (s.Count >= 4) { O("Deprem.Sds", s[2]); O("Deprem.Sd1", s[3]); }
            notlar.Add(adet > 0 ? $"{dosya}: sismik tehlike haritasından {adet} değer okundu{(duzey.Length > 0 ? " (" + duzey + ")" : "")}." : $"{dosya}: değer okunamadı.");
        }

        // ------------------------------------------------------------------ zemin etüdü
        private static readonly Dictionary<string, string> EtutAlani = new()
        {
            ["Sds"] = "Deprem.Sds", ["Sd1"] = "Deprem.Sd1", ["Ss"] = "Deprem.Ss", ["S1"] = "Deprem.S1", ["ZeminSinifi"] = "Deprem.ZeminSinifi",
            ["Qt"] = "Zemin.Qt", ["TanDeltaTaban"] = "Zemin.TanDelta", ["ToptanC"] = "Zemin.C", ["ToptanFi"] = "Zemin.Phi", ["Gamma"] = "Zemin.Gamma",
            ["Il"] = "Kimlik.Il", ["Ilce"] = "Kimlik.Ilce", ["Mahalle"] = "Kimlik.Mahalle", ["Pafta"] = "Kimlik.Pafta", ["Ada"] = "Kimlik.Ada", ["Parsel"] = "Kimlik.Parsel",
            ["YapiSahibi"] = "Taraflar.YapiSahibi",
        };

        /// <summary>Zemin etüdü PDF'i (İstinat Duvarı'ndaki okuyucu; taranmış sayfalarda Türkçe OCR).</summary>
        public static void EtutOku(ProjeKarti k, string yol, List<string> notlar, Action<string> durum = null)
        {
            string dosya = Path.GetFileName(yol);
            if (!yol.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) { notlar.Add($"{dosya}: yalnız PDF zemin etüdü okunur."); return; }
            var degerler = ZeminRaporu.Oku(yol, durum);
            int adet = 0;
            var gorulen = new HashSet<string>();
            foreach (var z in degerler)
            {
                // Yatak katsayısı okuyucuda "bilgi" satırıdır (kN/m³) → t/m³
                if ((z.Ad ?? "").StartsWith("Düşey yatak katsayısı") && !double.IsNaN(z.Sayi) && z.Sayi > 0)
                {
                    k.Oner("Zemin.YatakKatsayisi", Math.Round(z.Sayi / ProjeKarti.TonKn).ToString("0", Inv), Kaynaklar.Etut, dosya + (string.IsNullOrEmpty(z.Not) ? "" : " · " + z.Not));
                    adet++;
                    continue;
                }
                if (z.Ozellik == "Konum")
                {
                    var m = Regex.Matches(z.Metin ?? "", @"\d{2}[.,]\d{3,}");
                    if (m.Count >= 2)
                    {
                        k.Oner("Deprem.Enlem", m[0].Value, Kaynaklar.Etut, dosya);
                        k.Oner("Deprem.Boylam", m[1].Value, Kaynaklar.Etut, dosya);
                    }
                    continue;
                }
                if (!EtutAlani.TryGetValue(z.Ozellik ?? "", out var anahtar) || !gorulen.Add(anahtar)) continue;   // ilk (özet sayfası) değeri geçerli
                // SD1 her zaman SDS değerinden küçüktür: büyük/eşit okunan değer başlıktaki "1" rakamıdır, önerilmez
                if (anahtar == "Deprem.Sd1")
                {
                    double sdsV = k.Sayi("Deprem.Sds") ?? degerler.FirstOrDefault(x => x.Ozellik == "Sds")?.Sayi ?? double.NaN;
                    if (!double.IsNaN(sdsV) && !(z.Sayi < sdsV)) { gorulen.Remove(anahtar); continue; }
                }
                string v = double.IsNaN(z.Sayi) ? z.Metin : z.Sayi.ToString("0.######", Inv);
                if (anahtar == "Zemin.Qt" && !double.IsNaN(z.Sayi)) v = Math.Round(z.Sayi / ProjeKarti.TonKn, 2).ToString("0.######", Inv);   // okuyucu kPa verir → t/m²
                if (anahtar == "Kimlik.Mahalle" && !string.IsNullOrEmpty(v)) v = DwgBilgi.MahalleSade(v);
                k.Oner(anahtar, v, Kaynaklar.Etut, dosya);
                adet++;
            }
            notlar.Add(adet > 0 ? $"{dosya}: etütten {adet} alan okundu." : $"{dosya}: etütten değer okunamadı (taranmış ve OCR yoksa elle girin).");
        }

        // ------------------------------------------------------------------ tablolar
        /// <summary>İlçe boşsa mahalleden, kar bölgesi il/ilçeden (GES raporunun öğrenen tabloları).</summary>
        public static void TablolardanTamamla(ProjeKarti k, List<string> notlar)
        {
            string il = k.Al("Kimlik.Il"), ilce = k.Al("Kimlik.Ilce"), mah = k.Al("Kimlik.Mahalle");
            if (il.Length > 0 && ilce.Length == 0 && mah.Length > 0)
            {
                var b = BolgeDeposu.Ilce(il, mah);
                if (!string.IsNullOrEmpty(b)) { k.Oner("Kimlik.Ilce", b, Kaynaklar.Tablo, "mahalle → ilçe"); ilce = k.Al("Kimlik.Ilce"); }
            }
            if (il.Length > 0)
            {
                var bolge = BolgeDeposu.Bolge(il, ilce);
                if (bolge != null) k.Oner("Iklim.KarBolgesi", bolge.Value.ToString(Inv), Kaynaklar.Tablo, "TS 498 kar bölgeleri");
            }
        }
    }
}
