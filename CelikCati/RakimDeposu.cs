using System.Globalization;
using System.Text;
using GesRaporu;

namespace CelikCati
{
    /// <summary>
    /// İlçe rakımları (m): DWG'de ±0,00 mutlak kotu yoksa kar yükü için ilçe rakımı buradan alınır.
    /// Tablo kullanıcı klasöründe (ilce-rakim.csv); elle girilen rakım rapor oluşturulurken öğrenilir.
    /// Yalnız kullanıcının verdiği / onayladığı değerler tutulur (tahmini değer gömülmez).
    /// </summary>
    public static class RakimDeposu
    {
        private static readonly CultureInfo Ic = CultureInfo.InvariantCulture;
        private static string Yol => Path.Combine(Depo.Klasor, "ilce-rakim.csv");

        private static void Tohumla()
        {
            if (!File.Exists(Yol))
                File.WriteAllText(Yol, "# İL;İLÇE;RAKIM (m) — ilçe merkezi; yapı yeri farklıysa projede elle girin\nKONYA;SEYDİŞEHİR;1123\n", Encoding.UTF8);
        }

        public static double? Rakim(string il, string ilce)
        {
            if (string.IsNullOrWhiteSpace(il) || string.IsNullOrWhiteSpace(ilce)) return null;
            try
            {
                Tohumla();
                var r = File.ReadAllLines(Yol, Encoding.UTF8)
                    .Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#'))
                    .Select(l => l.Split(';').Select(BolgeDeposu.B).ToArray())
                    .LastOrDefault(p => p.Length >= 3 && p[0] == BolgeDeposu.B(il) && p[1] == BolgeDeposu.B(ilce));
                return r != null && double.TryParse(r[2].Replace(',', '.'), NumberStyles.Float, Ic, out var v) && v > 0 ? v : null;
            }
            catch { return null; }
        }

        /// <summary>Elle girilen ilçe rakımını kaydeder (aynısı varsa yazmaz).</summary>
        public static void Ogren(string il, string ilce, double rakim)
        {
            if (string.IsNullOrWhiteSpace(il) || string.IsNullOrWhiteSpace(ilce) || rakim <= 0) return;
            try
            {
                if (Rakim(il, ilce) is double v && Math.Abs(v - rakim) < 0.5) return;
                File.AppendAllText(Yol, $"{BolgeDeposu.B(il)};{BolgeDeposu.B(ilce)};{rakim.ToString("0", Ic)}\n", Encoding.UTF8);
            }
            catch { }
        }
    }
}
