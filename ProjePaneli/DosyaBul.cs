using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ProjePaneli
{
    /// <summary>
    /// Proje klasöründeki ST4, mimari / statik DWG ve zemin etüdü PDF'ini dosya ve klasör adlarından tahmin eder (mühendis panelde değiştirebilir).
    /// Büro adlandırması: statik uygulama "…_SU_tarih.dwg", zemin etüdü "…_ZE.pdf", geoteknik "…_GEO.pdf"; mimari adında "MİMARİ" geçer.
    /// </summary>
    public static class DosyaBul
    {
        private static readonly CultureInfo Tr = new("tr-TR");

        /// <param name="blokAdi">Dosya adından çıkan blok kodunu karttaki blok adına çevirir ("A" → "A BLOK"); null ise kod kullanılır.</param>
        public static Dictionary<string, string> Tara(string klasor, Func<string, string> blokAdi = null)
        {
            var sonuc = new Dictionary<string, string>();
            var dosyalar = new List<FileInfo>();
            Topla(new DirectoryInfo(klasor), 0, dosyalar);
            int kokBoy = klasor.TrimEnd('\\', '/').Length;
            string Goreli(FileInfo f) => Sade(f.FullName.Substring(Math.Min(f.FullName.Length, kokBoy)));
            string Ad(FileInfo f) => Sade(Path.GetFileNameWithoutExtension(f.Name));
            static bool Var(string s, params string[] p) => p.Any(s.Contains);
            static bool Sozcuk(string s, string k) => Regex.IsMatch(s, @"(^|[_ \\.])" + k + @"($|[_ \\.])");
            FileInfo EnIyi(IEnumerable<FileInfo> l, Func<FileInfo, int> puan) =>
                l.Select(f => (f, p: puan(f))).Where(x => x.p > 0).OrderByDescending(x => x.p).ThenByDescending(x => x.f.LastWriteTimeUtc).Select(x => x.f).FirstOrDefault();

            var st4 = dosyalar.Where(f => f.Extension.Equals(".st4", StringComparison.OrdinalIgnoreCase)).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
            if (st4 != null) sonuc["St4"] = st4.FullName;

            var dwg = dosyalar.Where(f => f.Extension.Equals(".dwg", StringComparison.OrdinalIgnoreCase) && f.Length > 20_000
                                          && !Var(Ad(f), "YEDEK", "RECOVER", "KESIT")).ToList();
            var mimari = EnIyi(dwg, f =>
            {
                string a = Ad(f), g = Goreli(f);
                if (Var(a, "KONTROL", "STATIK")) return 0;
                return Var(a, "MIMARI") ? 3 : Var(g, "MIMARI", "\\MIM") ? 1 : 0;
            });
            if (mimari != null) sonuc["MimariDwg"] = mimari.FullName;

            var statik = EnIyi(dwg.Where(f => f != mimari), f =>
            {
                string a = Ad(f);
                if (Var(a, "MIMARI")) return 0;
                if (Sozcuk(a, "SU")) return 6;                                   // statik uygulama paftası
                if (Var(a, "STATIK") && !Var(a, "KONT")) return 4;
                if (Var(a, "BETONARME")) return 3;
                if (Sozcuk(a, "ISK") || Sozcuk(a, "KAL") || Sozcuk(a, "AKS") || Regex.IsMatch(a, @"_TE(M)?\d*$") || Var(a, "MATTEM")) return 0;   // iskele, kalıp, aks, STA4CAD temel çıktıları
                if (Var(a, "STATIK")) return 2;
                return Var(Goreli(f), "\\STATIK\\") ? 1 : 0;
            });
            if (statik != null) sonuc["StatikDwg"] = statik.FullName;

            var etut = EnIyi(dosyalar.Where(f => f.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)), f =>
            {
                string a = Ad(f);
                if (Var(a, "RPR", "RAPOR") && !Var(a, "ZEMIN", "ETUT", "ETUD")) return 0;   // kendi hesap raporlarımız
                if (Sozcuk(a, "ZE") || Var(a, "ZEMIN", "ETUT", "ETUD")) return 5;
                if (Sozcuk(a, "GEO") || Var(a, "GEOTEKNIK", "JEOLOJI")) return 3;
                return Var(Goreli(f), "\\ZEMIN", "\\ETUT") ? 1 : 0;
            });
            if (etut != null) sonuc["ZeminEtudu"] = etut.FullName;

            // AFAD "Sismik Tehlike Haritası Detay Raporu" çıktısı
            var sismik = EnIyi(dosyalar.Where(f => f.Extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase) && f != etut), f =>
            {
                string a = Ad(f);
                return Var(a, "SISMIK TEHLIKE", "DEPREM TEHLIKE") ? 5 : Var(a, "SISMIK", "TEHLIKE HARITA") || Sozcuk(a, "AFAD") || Sozcuk(a, "TDTH") ? 3 : 0;
            });
            if (sismik != null) sonuc["SismikHarita"] = sismik.FullName;

            // ---- çok bloklu iş: statik uygulama paftaları "PROJE_BLOK_SU_tarih.dwg" (MS_A_SU_…, MS_B_SU_…, MS_OTP_SU_…)
            var kokler = dwg.Select(f => (f, m: Regex.Match(Ad(f), @"^(.+?)_SU(_|$)"))).Where(x => x.m.Success && !Var(Ad(x.f), "MIMARI", "KONTROL"))
                .GroupBy(x => x.m.Groups[1].Value).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.f.LastWriteTimeUtc).First().f);
            if (kokler.Count >= 2)
            {
                var parca = kokler.Keys.Select(x => x.Split('_')).ToList();
                int ortak = 0;
                while (parca.All(p => p.Length > ortak + 1) && parca.All(p => p[ortak] == parca[0][ortak])) ortak++;
                var st4ler = dosyalar.Where(f => f.Extension.Equals(".st4", StringComparison.OrdinalIgnoreCase)).ToList();
                var mimariler = dwg.Where(f => Var(Ad(f), "MIMARI") && !Var(Ad(f), "KONTROL", "STATIK")).ToList();
                foreach (var kv in kokler)
                {
                    string kod = string.Join("_", kv.Key.Split('_').Skip(ortak));
                    string etiket = GesRaporu.DwgBilgi.Etiketle(kod);   // "A" → "A BLOK" (kapak adlarıyla aynı yazım)
                    string blok = blokAdi == null ? etiket : blokAdi(etiket);
                    sonuc["StatikDwg@" + blok] = kv.Value.FullName;
                    // ST4: "MS_A_03.ST4" → kök "MS_A"
                    var s = st4ler.Where(f => Regex.Replace(Ad(f), @"_\d{1,2}$", "") == kv.Key).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                    if (s != null) sonuc["St4@" + blok] = s.FullName;
                    // Mimari blok blok ayrı çizildiyse: adında blok kodu ayrı sözcük olarak geçen mimari çizim ("…A BLOK MİMARİ…")
                    if (mimariler.Count >= 2)
                    {
                        var mm = mimariler.Where(f => Regex.IsMatch(Ad(f), @"(^|[_ .])" + Regex.Escape(kod) + @"($|[_ .])")).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                        if (mm != null) sonuc["MimariDwg@" + blok] = mm.FullName;
                    }
                }
            }
            else
            {
                // Statik pafta adı bloklara göre değilse: ST4 adlarından (MD_A_01.ST4, MD_C_01.ST4 → A, C).
                // Yalnız kısa harfle başlayan kodlar blok sayılır (CK_13P / CK_13P_GK gibi sürüm adları blok değildir).
                var st4Kok = dosyalar.Where(f => f.Extension.Equals(".st4", StringComparison.OrdinalIgnoreCase))
                    .GroupBy(f => Regex.Replace(Ad(f), @"_\d{1,2}$", "")).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.LastWriteTimeUtc).First());
                if (st4Kok.Count >= 2)
                {
                    var parca = st4Kok.Keys.Select(x => x.Split('_')).ToList();
                    int ortak = 0;
                    while (parca.All(p => p.Length > ortak + 1) && parca.All(p => p[ortak] == parca[0][ortak])) ortak++;
                    var kodlar = st4Kok.ToDictionary(kv => kv.Key, kv => string.Join("_", kv.Key.Split('_').Skip(ortak)));
                    if (ortak > 0 && kodlar.Values.All(c => Regex.IsMatch(c, @"^[A-Z][A-Z0-9]{0,3}$")) && kodlar.Values.Distinct().Count() == kodlar.Count)
                        foreach (var kv in st4Kok)
                            { string etiket = GesRaporu.DwgBilgi.Etiketle(kodlar[kv.Key]); sonuc["St4@" + (blokAdi == null ? etiket : blokAdi(etiket))] = kv.Value.FullName; }
                }
            }
            return sonuc;
        }


        /// <summary>
        /// Kart son okunduğundan beri kaynaklarda ne değişti: klasöre yeni gelen dosya (proje başında yoktu),
        /// daha yeni tarihli sürüm ya da aynı adla üzerine kaydedilmiş dosya.
        /// </summary>
        public static List<(string Anahtar, string Yol, string Neden)> Degisenler(Beykent.Proje.ProjeKarti k)
        {
            var l = new List<(string, string, string)>();
            var bulunan = Tara(k.Klasor, k.BlokAdi);
            var anahtarlar = Beykent.Proje.AlanKatalogu.Dosyalar.Select(d => d[0])
                .Concat(bulunan.Keys.Concat(k.Dosyalar.Keys).Where(x => x.Contains((char)64))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var a in anahtarlar)
            {
                string kayitli = k.Dosya(a);
                string yeni = bulunan.GetValueOrDefault(a, ""), yoksay = k.Yoksayilan.GetValueOrDefault(a, "");
                bool kayitliVar = File.Exists(kayitli);
                if (yeni.Length > 0 && !string.Equals(yeni, kayitli, StringComparison.OrdinalIgnoreCase) && !string.Equals(yeni, yoksay, StringComparison.OrdinalIgnoreCase)
                    && (!kayitliVar || File.GetLastWriteTimeUtc(yeni) > File.GetLastWriteTimeUtc(kayitli)))
                    l.Add((a, yeni, kayitli.Length == 0 ? "yeni geldi" : kayitliVar ? "daha yeni sürüm" : "eskisi yerinde yok"));
                else if (kayitliVar && k.DosyaDegisti(a))
                    l.Add((a, kayitli, "içeriği değişti"));
            }
            return l;
        }

        /// <summary>
        /// Bir proje dosyasından proje kök klasörünü bulur (kart orada oluşturulur): dosyanın klasöründen yukarı doğru,
        /// içinde mimari proje ile en az bir kaynak daha (ya da ST4 + statik proje) bulunan en alt klasör. Bulunamazsa null.
        /// Masaüstü / Belgeler / sürücü kökü gibi karışık klasörler proje sayılmaz.
        /// </summary>
        public static string KokBul(string dosyaVeyaKlasor)
        {
            try
            {
                string k = Directory.Exists(dosyaVeyaKlasor) ? Path.GetFullPath(dosyaVeyaKlasor) : Path.GetDirectoryName(Path.GetFullPath(dosyaVeyaKlasor));
                var yasak = new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.UserProfile }
                    .Select(Environment.GetFolderPath).Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))
                    .Select(x => x.TrimEnd('\\')).ToHashSet(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < 4 && !string.IsNullOrEmpty(k); i++)
                {
                    if (Path.GetPathRoot(k) == k || yasak.Contains(k.TrimEnd('\\'))) break;
                    var b = Tara(k);
                    if ((b.ContainsKey("MimariDwg") && b.Count >= 2) || (b.ContainsKey("St4") && b.ContainsKey("StatikDwg"))) return k;   // mimari + bir kaynak daha, ya da ST4 + statik
                    k = Path.GetDirectoryName(k);
                }
            }
            catch { }
            return null;
        }
        private static void Topla(DirectoryInfo d, int derinlik, List<FileInfo> l)
        {
            if (l.Count > 4000) return;
            try
            {
                foreach (var f in d.EnumerateFiles())
                {
                    var u = f.Extension.ToLowerInvariant();
                    if (u is ".st4" or ".dwg" or ".pdf") l.Add(f);
                }
                if (derinlik >= 3) return;
                foreach (var a in d.EnumerateDirectories())
                {
                    if ((a.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    if (Sade(a.Name) is "DENEME" or "YEDEK" or "ESKI") continue;
                    Topla(a, derinlik + 1, l);
                }
            }
            catch { }
        }

        /// <summary>Büyük harf, Türkçe harfler ASCII (MİMARİ → MIMARI, ETÜT → ETUT).</summary>
        public static string Sade(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").ToUpper(Tr))
                sb.Append(c switch { 'İ' or 'I' or 'ı' => 'I', 'Ş' => 'S', 'Ğ' => 'G', 'Ü' => 'U', 'Ö' => 'O', 'Ç' => 'C', '/' => '\\', '-' => '_', _ => c });
            return sb.ToString();
        }
    }
}
