using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Beykent.Proje
{
    /// <summary>
    /// STA4CAD ST4 dosyasının 14. satırındaki deprem parametreleri:
    /// D, Sds, Sd1, Ss, S1, —, enlem, boylam (Statik Rapor'daki St4Model ile aynı eşleme; N_ULK_02, CP_03, VKF_01, K_BLG_03 GPR raporlarıyla doğrulanmıştı).
    /// </summary>
    public sealed class St4Deprem
    {
        public double Sds, Sd1, Ss, S1, Enlem, Boylam;

        public static St4Deprem Oku(string yol)
        {
            string[] l;
            using (var fs = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.ASCII))   // yalnız sayısal satır okunur; Türkçe harf gerekmez
                l = Enumerable.Range(0, 14).Select(_ => sr.ReadLine()).ToArray();
            if (l.Length < 14 || l[13] == null) return null;
            var d = l[13].Split(',');
            if (d.Length < 5) return null;
            var m = new St4Deprem { Sds = D(d, 1), Sd1 = D(d, 2), Ss = D(d, 3), S1 = D(d, 4), Enlem = D(d, 6), Boylam = D(d, 7) };
            // Akla yatkınlık: deprem satırı değilse (çok eski/bozuk dosya) hiçbir şey önerme
            if (m.Sds <= 0 || m.Sds > 5 || m.Ss < 0 || m.Ss > 5) return null;
            return m;
        }

        private static double D(string[] a, int i)
        {
            double v;
            return i < a.Length && double.TryParse(a[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        /// <summary>Okunan değerleri karta önerir.</summary>
        public void KartaOner(ProjeKarti k, string dosyaAdi, string blok = null)
        {
            // Blokta yalnız ortak değerden farklı olan tutulur
            Action<string, double, string> o = (a, v, b) =>
            {
                if (v <= 0) return;
                string s = v.ToString(b, CultureInfo.InvariantCulture);
                if (!string.IsNullOrEmpty(blok) && k.Alan(a, blok) == k.Alan(a) && ProjeKarti.Esit(a, k.Al(a), s)) return;
                k.Oner(a, s, Kaynaklar.St4, dosyaAdi, blok);
            };
            o("Deprem.Sds", Sds, "0.####"); o("Deprem.Sd1", Sd1, "0.####"); o("Deprem.Ss", Ss, "0.####"); o("Deprem.S1", S1, "0.####");
            // Türkiye sınırları dışındaysa koordinat değildir
            if (Enlem > 35 && Enlem < 43 && Boylam > 25 && Boylam < 46) { o("Deprem.Enlem", Enlem, "0.######"); o("Deprem.Boylam", Boylam, "0.######"); }
        }
    }
}
