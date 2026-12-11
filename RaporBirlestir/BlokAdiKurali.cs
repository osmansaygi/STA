using System.IO;
using System.Text.RegularExpressions;

namespace RaporBirlestir
{
    /// <summary>
    /// Proje kopyalamada blok adının hangi yazılarda değişeceği (PDF, DWG ve dosya adları için ortak; AutoCAD bağımlılığı yok).
    /// Eski ad tek başına (ör. aks balonundaki "A", "A-A KESİTİ") değişmez; yalnız blok adı olduğu belli olan yerlerde değişir:
    ///   - alt çizgiyle bağlı kod: MS_A_RPR, GIAD_A_BLOK, M_SEVINC_A, (GIAD_A_02.ST4), A_TEMEL
    ///   - "BLOK" sözcüğüyle: A BLOK, A-BLOK, A BLOĞU, BLOK A, BLOK ADI : A
    ///   - çağıranın konumdan bildiği tek başına değer (kapakta "BLOK ADI" kutusunun sağındaki "A", etiketi BLOK olan öznitelik).
    /// </summary>
    public static class BlokAdiKurali
    {
        private static readonly Regex SolBlok = new(@"BLO(K|Ğ)(U|NUN)?(\s*(ADI|NO|NUMARASI))?[\s:_\-.=\u0001]*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex SagBlok = new(@"^[\s_\-.\u0001]*BLO(K|Ğ)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex EtiketDeseni = new(@"(?<![\p{L}\p{N}])BLO(K|Ğ)(?![\p{L}\p{N}])|BLOK\s*AD", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Kapak "BLOK ADI" gibi bir etiket mi (sağındaki tek başına değer blok adıdır).</summary>
        public static bool EtiketMi(string s) => !string.IsNullOrEmpty(s) && EtiketDeseni.IsMatch(s);

        private static bool HarfRakam(char c) => char.IsLetterOrDigit(c);

        /// <summary>PDF satırında ayrı metin komutlarının birleşim yeri: sınır kontrolünde görünmez sayılır.</summary>
        public const char Ayrac = (char)1;

        /// <summary>Metindeki değişecek blok adı konumları (karakter indeksi, uzunluk). tekBasina: metin yalnız eski addan oluşuyorsa da değişir.</summary>
        public static List<(int Bas, int Uzunluk)> Eslesmeler(string s, string eski, bool tekBasina = false)
        {
            var l = new List<(int, int)>();
            if (string.IsNullOrEmpty(s) || string.IsNullOrEmpty(eski)) return l;
            if (tekBasina)
            {
                int bas = 0, son = s.Length;
                while (bas < son && char.IsWhiteSpace(s[bas])) bas++;
                while (son > bas && char.IsWhiteSpace(s[son - 1])) son--;
                if (son - bas == eski.Length && string.Compare(s, bas, eski, 0, eski.Length, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    l.Add((bas, eski.Length));
                    return l;
                }
            }
            int i = 0;
            while ((i = s.IndexOf(eski, i, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int j = i + eski.Length;
                int si = i - 1, sj = j;
                while (si >= 0 && s[si] == Ayrac) si--;
                while (sj < s.Length && s[sj] == Ayrac) sj++;
                char? sol = si >= 0 ? s[si] : null, sag = sj < s.Length ? s[sj] : null;
                bool sinirli = (sol == null || !HarfRakam(sol.Value)) && (sag == null || !HarfRakam(sag.Value));
                // Eski adın kendisi harfle bitiyor/başlıyorsa sınır yeterli; alt çizgi de sınırdır (HarfRakam değil).
                if (sinirli && (sol == '_' || sag == '_' || SagBlok.IsMatch(s.AsSpan(j).ToString()) || SolBlok.IsMatch(s[..i])))
                {
                    l.Add((i, eski.Length));
                    i = j;
                }
                else i++;
            }
            return l;
        }

        /// <summary>Yeni adın, eşleşen metnin büyük/küçük harf biçimine uydurulmuşu.</summary>
        public static string Uydur(string eslesen, string yeni)
        {
            bool kucuk = eslesen.Any(char.IsLetter) && eslesen.Where(char.IsLetter).All(char.IsLower);
            return kucuk ? yeni.ToLowerInvariant() : yeni;
        }

        public static string Degistir(string s, string eski, string yeni, out int adet, bool tekBasina = false)
        {
            var e = Eslesmeler(s, eski, tekBasina);
            adet = e.Count;
            if (adet == 0) return s;
            var sb = new System.Text.StringBuilder(s);
            for (int k = e.Count - 1; k >= 0; k--)
            {
                var (b, u) = e[k];
                sb.Remove(b, u).Insert(b, Uydur(s.Substring(b, u), yeni));
            }
            return sb.ToString();
        }

        /// <summary>Dosya adı (uzantısız kısım) için: MS_A_RPR → MS_B_RPR, "KAPAK - A BLOK - …" → "KAPAK - B BLOK - …".</summary>
        public static string DosyaAdi(string dosyaAdi, string eski, string yeni, out int adet)
        {
            var ad = Path.GetFileNameWithoutExtension(dosyaAdi);
            return Degistir(ad, eski, yeni, out adet) + Path.GetExtension(dosyaAdi);
        }

        /// <summary>Dosya adından eski blok adını tahmin eder: MS_A_RPR → A, KAPAK - B BLOK - … → B.</summary>
        public static string Tahmin(string dosyaAdi)
        {
            var ad = Path.GetFileNameWithoutExtension(dosyaAdi);
            var m = Regex.Match(ad, @"(?<![\p{L}\p{N}])([\p{L}\p{N}]{1,3})[\s_\-]*BLO(K|Ğ)", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value.ToUpperInvariant();
            var p = ad.Split('_');
            if (p.Length >= 2 && p[1].Length is >= 1 and <= 3 && !Regex.IsMatch(p[1], @"^(RPR|SU|KAL|ISK|TML|GEO|ZE|MTRJ)$", RegexOptions.IgnoreCase))
                return p[1].ToUpperInvariant();
            return null;
        }
    }
}
