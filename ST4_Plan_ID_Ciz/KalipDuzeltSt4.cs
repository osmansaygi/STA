using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KALIPDUZELT: açık kalıp planı DWG'sine ait ST4 dosyasını bulur. Öncelik: bu DWG için kullanıcının daha önce
    /// seçtiği ST4 → DWG klasöründen yukarı doğru ilk "statik" klasöründeki (ya da DWG yanındaki) ST4'lerden, adı DWG
    /// adıyla en çok baştan eşleşen, yanında DMX olan, en son değiştirilen → son kullanılan ST4.
    /// </summary>
    internal static class KalipDuzeltSt4
    {
        private const string Anahtar = "kalipduzelt";
        /// <summary>DWG klasöründen en çok bu kadar üst klasöre çıkılır (…\proje\CZM_RPR\belediye_3\x.dwg → …\proje\statik).</summary>
        private const int UstKlasorSiniri = 4;

        internal sealed class Sonuc
        {
            public string Yol;
            /// <summary>Formda gösterilen kaynak: "bu çizim için seçtiğiniz", "otomatik bulundu", "son kullanılan".</summary>
            public string Kaynak;
        }

        internal static Sonuc Bul(string dwgYolu)
        {
            string secili = SeciliOku(dwgYolu);
            if (!string.IsNullOrEmpty(secili) && File.Exists(secili))
                return new Sonuc { Yol = secili, Kaynak = "bu çizim için seçtiğiniz" };
            List<string> adaylar = Adaylar(dwgYolu);
            string oto = EnIyi(dwgYolu, adaylar);
            if (oto != null)
                return new Sonuc { Yol = oto, Kaynak = "otomatik bulundu" };
            string son = RememberedFilePrompt.GetLast(RememberedFilePrompt.KindSt4);
            if (!string.IsNullOrEmpty(son) && File.Exists(son))
                return new Sonuc { Yol = son, Kaynak = "son kullanılan" };
            return new Sonuc();
        }

        /// <summary>Kullanıcının bu DWG için elle seçtiği ST4 kalıcı olarak hatırlanır (otomatik seçimden önce gelir).</summary>
        internal static void SeciliYaz(string dwgYolu, string st4)
        {
            string k = Kisa(dwgYolu);
            if (k == null || string.IsNullOrEmpty(st4)) return;
            try { PlanFormSettings.Load(Anahtar).Set(k, st4).Save(); } catch { }
        }

        private static string SeciliOku(string dwgYolu)
        {
            string k = Kisa(dwgYolu);
            if (k == null) return null;
            try { return PlanFormSettings.Load(Anahtar).Text(k); } catch { return null; }
        }

        private static string Kisa(string dwgYolu)
        {
            if (string.IsNullOrWhiteSpace(dwgYolu) || !Path.IsPathRooted(dwgYolu)) return null;
            try { return "st4|" + Path.GetFullPath(dwgYolu).ToLowerInvariant(); } catch { return null; }
        }

        /// <summary>DWG klasörü ve üstlerinde, ST4 bulunan ilk düzeyin "statik" alt klasörü + DWG klasörünün kendisi.</summary>
        internal static List<string> Adaylar(string dwgYolu)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(dwgYolu) || !Path.IsPathRooted(dwgYolu)) return list;
            try
            {
                string klasor = Path.GetDirectoryName(Path.GetFullPath(dwgYolu));
                list.AddRange(St4ler(klasor));
                DirectoryInfo d = new DirectoryInfo(klasor);
                for (int i = 0; d != null && i <= UstKlasorSiniri; i++, d = d.Parent)
                {
                    DirectoryInfo statik = null;
                    try
                    {
                        statik = d.GetDirectories().FirstOrDefault(x => string.Equals(x.Name, "statik", StringComparison.OrdinalIgnoreCase));
                    }
                    catch { }
                    if (statik == null) continue;
                    List<string> bulunan = St4ler(statik.FullName);
                    if (bulunan.Count == 0) continue;
                    list.AddRange(bulunan);
                    break;
                }
            }
            catch { }
            return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static List<string> St4ler(string klasor)
        {
            try
            {
                return Directory.GetFiles(klasor, "*.st4", SearchOption.TopDirectoryOnly)
                    .Where(f => string.Equals(Path.GetExtension(f), ".st4", StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch { return new List<string>(); }
        }

        /// <summary>
        /// Yanında DMX olanlar önce (donatı için gerekir); sonra DWG adıyla baştan eşleşen parça sayısı (MS_A_SU_x ↔ MS_A_03: 2),
        /// herhangi bir yerde ortak parça sayısı (A_AKAY_TD_SU ↔ AA_TD_01: TD), DWG adında olmayan harfli parça azlığı
        /// (A_AKAY_SU için AA_01, AA_TD_01'den önce); eşitlikte en son değiştirilen dosya.
        /// </summary>
        internal static string EnIyi(string dwgYolu, List<string> adaylar)
        {
            if (adaylar == null || adaylar.Count == 0) return null;
            string[] dwgParca = Parcalar(Path.GetFileNameWithoutExtension(dwgYolu ?? string.Empty));
            return adaylar
                .Select(f => new
                {
                    Yol = f,
                    Dmx = File.Exists(Path.ChangeExtension(f, ".DMX")),
                    Eslesme = OrtakBas(dwgParca, Parcalar(Path.GetFileNameWithoutExtension(f))),
                    Ortak = Parcalar(Path.GetFileNameWithoutExtension(f)).Count(p => dwgParca.Contains(p, StringComparer.OrdinalIgnoreCase)),
                    Fazla = Parcalar(Path.GetFileNameWithoutExtension(f)).Count(p => p.Any(char.IsLetter) && !dwgParca.Contains(p, StringComparer.OrdinalIgnoreCase)),
                    Zaman = SonYazma(f)
                })
                .OrderByDescending(a => a.Dmx)
                .ThenByDescending(a => a.Eslesme)
                .ThenByDescending(a => a.Ortak)
                .ThenBy(a => a.Fazla)
                .ThenByDescending(a => a.Zaman)
                .First().Yol;
        }

        private static string[] Parcalar(string ad) =>
            (ad ?? string.Empty).Split(new[] { '_', '-', ' ', '.' }, StringSplitOptions.RemoveEmptyEntries);

        private static int OrtakBas(string[] a, string[] b)
        {
            int n = 0;
            while (n < a.Length && n < b.Length && string.Equals(a[n], b[n], StringComparison.OrdinalIgnoreCase)) n++;
            return n;
        }

        private static DateTime SonYazma(string f)
        {
            try { return File.GetLastWriteTimeUtc(f); } catch { return DateTime.MinValue; }
        }
    }
}
