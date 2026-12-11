using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Beykent.Proje;

namespace ST4Yardimci
{
    /// <summary>
    /// KAPAK ↔ proje kartı (PROJE.json, Proje Paneli): açık çizimin klasöründe (ya da en çok 3 üst klasörde) kart varsa
    /// kapak formundaki BOŞ alanlar karttan dolar ve mimari proje yolu karttan gelir; kapak çizilince formda girilen,
    /// kartta olmayan bilgiler karta öneri olarak yazılır. Kart yoksa hiçbir şey değişmez. Dolu alan ezilmez.
    /// </summary>
    internal static class KapakKart
    {
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        private static ProjeKarti _kart;
        private static string _blok;

        /// <summary>Bu çizim için bulunan kartın yolu (yoksa boş).</summary>
        public static string KartYolu => _kart == null ? "" : _kart.Yol;

        /// <summary>Çizimin kartını bulur ve bloğunu belirler (çizim bir bloğun statik projesiyse o blok).</summary>
        public static bool Ac(string cizimYolu)
        {
            _kart = null; _blok = null;
            if (string.IsNullOrWhiteSpace(cizimYolu)) return false;
            try
            {
                _kart = ProjeKarti.Bul(cizimYolu);
                if (_kart == null) return false;
                string tam = Path.GetFullPath(cizimYolu);
                string a = _kart.Dosyalar.Keys.FirstOrDefault(x => ProjeKarti.DosyaBlogu(x).Length > 0
                    && string.Equals(_kart.Dosya(x), tam, StringComparison.OrdinalIgnoreCase));
                if (a != null) _blok = ProjeKarti.DosyaBlogu(a);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is FormatException || ex is ArgumentException)
            {
                _kart = null;
                return false;
            }
        }

        public static void Kapat() { _kart = null; _blok = null; }

        /// <summary>Kart açık mı.</summary>
        public static bool Var => _kart != null;

        /// <summary>Seçili kart bloğu (yoksa null = ortak bilgiler).</summary>
        public static string Blok => _blok;

        /// <summary>Karttaki bloklar (Proje Paneli'nde görünen sırayla, ada göre).</summary>
        public static List<string> Bloklar()
        {
            if (_kart == null) return new List<string>();
            return _kart.Bloklar.Keys.OrderBy(x => x, StringComparer.Create(Tr, true)).ToList();
        }

        /// <summary>
        /// Verilen dosyanın (mimari DWG, PROJE.json) ya da klasörün kartını açar. Aynı kart zaten açıksa blok seçimi korunur.
        /// </summary>
        public static bool KartAc(string dosyaVeyaKlasor)
        {
            if (string.IsNullOrWhiteSpace(dosyaVeyaKlasor)) return false;
            ProjeKarti k = ProjeKarti.Bul(dosyaVeyaKlasor);
            if (k == null) return false;
            if (_kart != null && string.Equals(_kart.Yol, k.Yol, StringComparison.OrdinalIgnoreCase)) return true;
            _kart = k; _blok = null;
            return true;
        }

        /// <summary>Kart bloğunu seçer (null / bilinmeyen ad = ortak).</summary>
        public static void BlokSec(string blok)
        {
            _blok = _kart != null && !string.IsNullOrWhiteSpace(blok) && _kart.Bloklar.ContainsKey(blok) ? blok : null;
        }

        /// <summary>Mimari kapaktaki blok adının karttaki karşılığı ("A" → "A BLOK"); yoksa null.</summary>
        public static string BlokEsle(string ad)
        {
            if (_kart == null || string.IsNullOrWhiteSpace(ad)) return null;
            string b = _kart.BlokAdi(ad.Trim());
            return _kart.Bloklar.ContainsKey(b) ? b : null;
        }

        /// <summary>Karttaki mimari proje (bloğun kendi mimarisi varsa o); yoksa ya da dosya yerinde değilse boş.</summary>
        public static string MimariDwg()
        {
            if (_kart == null) return "";
            string y = _kart.BlokDosyasi("MimariDwg", BlokBul(null));
            return File.Exists(y) ? y : "";
        }

        private static string BlokBul(KapakVeri v)
        {
            if (_blok != null) return _blok;
            if (v == null || string.IsNullOrWhiteSpace(v.Blok)) return null;
            string b = _kart.BlokAdi(v.Blok.Trim());
            return _kart.Bloklar.ContainsKey(b) ? b : null;
        }

        /// <summary>
        /// Kapak verisini karttan doldurur: boş alanlar karttan gelir, kartta ONAYLI alanlar mimariden okunanın önüne geçer.
        /// Dönüş: karttan gelen alan sayısı.
        /// </summary>
        public static int BoslariDoldur(KapakVeri v) => Doldur(v, false);

        /// <summary>Kart / blok elle seçildi: kartta kayıtlı her değer (onaylı olsun olmasın) formdakinin önüne geçer.</summary>
        public static int KarttanAl(KapakVeri v) => Doldur(v, true);

        private static int Doldur(KapakVeri v, bool hepsi)
        {
            if (_kart == null || v == null) return 0;
            string blok = BlokBul(v);
            int n = 0;
            string K(string anahtar) => _kart.Gosterim(anahtar, blok).Trim();
            string B(string anahtar) => K(anahtar).ToUpper(Tr);
            bool Bos(string x) => !Regex.IsMatch(x ?? "", @"[\p{L}\p{N}]");
            bool Onayli(params string[] anahtarlar) => anahtarlar.Any(a => { var x = _kart.Alan(a, blok); return x != null && x.Onay && x.Deger.Length > 0; });
            void Al(string mevcut, string deger, Action<string> koy, params string[] anahtarlar)
            {
                if (Bos(deger) || string.Equals((mevcut ?? "").Trim(), deger, StringComparison.Ordinal)) return;
                if (Bos(mevcut) || hepsi || Onayli(anahtarlar)) { koy(deger); n++; }
            }

            if (_blok != null) Al(v.Blok, _blok.ToUpper(Tr), d => v.Blok = d);
            Al(v.Mahalle, B("Kimlik.Mahalle"), d => v.Mahalle = d, "Kimlik.Mahalle");
            string pafta = K("Kimlik.Pafta"), ada = K("Kimlik.Ada"), parsel = K("Kimlik.Parsel");
            if (Bos(pafta) && !Bos(v.Pap)) pafta = v.Pap.Split('/')[0].Trim();   // kartta pafta yoksa formdaki korunur
            if (!Bos(ada) || !Bos(parsel))
                Al(v.Pap, string.Join(" / ", new[] { pafta, ada, parsel }.Select(x => Bos(x) ? "-" : x)), d => v.Pap = d, "Kimlik.Ada", "Kimlik.Parsel", "Kimlik.Pafta");
            Al(v.Yuzolcumu, K("Kimlik.Yuzolcumu"), d => v.Yuzolcumu = d, "Kimlik.Yuzolcumu");
            Al(v.Sahip, B("Taraflar.YapiSahibi"), d => v.Sahip = d, "Taraflar.YapiSahibi");
            Al(v.Cinsi, B("Yapi.Cinsi"), d => v.Cinsi = d, "Yapi.Cinsi");
            Al(v.Kat, B("Yapi.KatAdedi"), d => v.Kat = d, "Yapi.KatAdedi");
            Al(v.InsaatAlani, K("Yapi.InsaatAlani"), d => v.InsaatAlani = d, "Yapi.InsaatAlani");
            Al(v.Kullanim, B("Yapi.KullanimAmaci"), d => v.Kullanim = d, "Yapi.KullanimAmaci");
            Al(v.Sinif, B("Yapi.YapiSinifi"), d => v.Sinif = d, "Yapi.YapiSinifi");
            Al(v.DenetimFirma, B("Taraflar.YapiDenetim"), d => v.DenetimFirma = d, "Taraflar.YapiDenetim");
            Al(v.DenetimBelge, K("Taraflar.YapiDenetimBelge"), d => v.DenetimBelge = d, "Taraflar.YapiDenetimBelge");
            Al(v.FenniAd, B("Taraflar.StatikDenetci"), d => v.FenniAd = d, "Taraflar.StatikDenetci");
            Al(v.FenniSicil, K("Taraflar.StatikDenetciSicil"), d => v.FenniSicil = d, "Taraflar.StatikDenetciSicil");
            Al(v.MuellifAd, B("Taraflar.Muellif"), d => v.MuellifAd = d, "Taraflar.Muellif");
            Al(v.MuellifSicil, K("Taraflar.MuellifSicil"), d => v.MuellifSicil = d, "Taraflar.MuellifSicil");
            Al(v.MuellifBuro, K("Taraflar.BuroTescil"), d => v.MuellifBuro = d, "Taraflar.BuroTescil");
            return n;
        }

        /// <summary>Kapak çizilince: formdaki bilgiler karta önerilir (dolu / onaylı alan ezilmez) ve kart kaydedilir. Dönüş: karta giren yeni alan sayısı.</summary>
        public static int KartaYaz(KapakVeri v, string mimariDwg)
        {
            if (_kart == null || v == null) return 0;
            try
            {
                string blok = BlokBul(v), kaynak = Kaynaklar.Program("Statik Kapak");
                int once = _kart.DoluSayisi(blok);
                void O(string anahtar, string deger, bool bloga = false)
                {
                    if (string.IsNullOrWhiteSpace(deger)) return;
                    _kart.Oner(anahtar, deger.Trim(), kaynak, "", bloga && _kart.Alan(anahtar, blok) != _kart.Alan(anahtar) ? blok : null);
                }
                O("Kimlik.Mahalle", Tr.TextInfo.ToTitleCase(v.Mahalle.Trim().ToLower(Tr)));
                O("Kimlik.Yuzolcumu", Regex.Replace(v.Yuzolcumu ?? "", @"\s*m\s*[²2]\s*$", "", RegexOptions.IgnoreCase));
                O("Taraflar.YapiSahibi", v.Sahip);
                O("Taraflar.YapiDenetim", v.DenetimFirma);
                O("Taraflar.YapiDenetimBelge", v.DenetimBelge); O("Taraflar.StatikDenetci", v.FenniAd); O("Taraflar.StatikDenetciSicil", v.FenniSicil);
                O("Yapi.Cinsi", v.Cinsi, true); O("Yapi.KatAdedi", v.Kat, true); O("Yapi.KullanimAmaci", v.Kullanim, true);
                O("Yapi.InsaatAlani", v.InsaatAlani, true); O("Yapi.YapiSinifi", v.Sinif, true);
                if (File.Exists(mimariDwg) && _kart.BlokDosyasi("MimariDwg", blok).Length == 0) _kart.Dosyalar["MimariDwg"] = mimariDwg;
                int yeni = _kart.DoluSayisi(blok) - once;
                if (yeni > 0) _kart.Kaydet();
                return Math.Max(0, yeni);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return 0; }
        }
    }
}
