using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Beykent.Proje;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// Plan ID ↔ proje kartı (PROJE.json, Proje Paneli). ST4'ün klasöründe (ya da en çok 3 üst klasörde) kart varsa:
    /// antet proje adı karttaki yapı sahibinden, iskele formlarındaki statik proje DWG'si karttan önerilir.
    /// ST4 bir bloğun dosyasıysa o bloğun değerleri kullanılır. Kart yoksa boş döner (davranış değişmez). Karta yazmaz.
    /// </summary>
    internal static class ProjeKartiBaglanti
    {
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        /// <summary>Komutun üzerinde çalıştığı ST4 (formlar kartı bununla bulur).</summary>
        internal static string GecerliSt4;

        private static ProjeKarti Ac(string st4Yolu, out string blok)
        {
            blok = null;
            if (string.IsNullOrWhiteSpace(st4Yolu)) return null;
            try
            {
                ProjeKarti k = ProjeKarti.Bul(st4Yolu);
                if (k == null) return null;
                string tam = Path.GetFullPath(st4Yolu);
                string a = k.Dosyalar.Keys.FirstOrDefault(x => ProjeKarti.DosyaBlogu(x).Length > 0 && ProjeKarti.DosyaTuru(x) == "St4"
                    && string.Equals(k.Dosya(x), tam, StringComparison.OrdinalIgnoreCase));
                if (a != null) blok = ProjeKarti.DosyaBlogu(a);
                return k;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Antet proje adı: karttaki yapı sahibi [+ " - A BLOK"]; kart ya da değer yoksa boş.</summary>
        internal static string ProjeAdi(string st4Yolu)
        {
            ProjeKarti k = Ac(st4Yolu, out string blok);
            if (k == null) return "";
            string ad = (k.Al("Taraflar.YapiSahibi", blok) ?? "").Trim().ToUpper(Tr);
            if (ad.Length == 0) return "";
            if (!string.IsNullOrEmpty(blok) && blok.Length <= 8 && ad.Length <= 40)
                ad += " - " + blok.ToUpper(Tr) + (blok.ToUpper(Tr).Contains("BLOK") ? "" : " BLOK");
            return ad;
        }

        /// <summary>Karttaki statik proje DWG'si (bloğunki varsa o); kart yoksa ya da dosya yerinde değilse <paramref name="yoksa"/>.</summary>
        internal static string StatikDwg(string st4Yolu, string yoksa)
        {
            ProjeKarti k = Ac(st4Yolu, out string blok);
            if (k == null) return yoksa ?? "";
            string y = k.BlokDosyasi("StatikDwg", blok);
            return File.Exists(y) ? y : (yoksa ?? "");
        }
    }
}
