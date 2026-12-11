using System;
using System.Collections.Generic;
using System.Linq;

namespace Beykent.Proje
{
    /// <summary>Kartta tutulan bir alanın tanımı (anahtar "Grup.Ad" biçimindedir: "Kimlik.Il").</summary>
    public sealed class AlanTanimi
    {
        public string Anahtar, Grup, Etiket, Birim;
        /// <summary>Sayısal alan: karşılaştırma sayı olarak yapılır, kartta nokta ondalıkla saklanır.</summary>
        public bool Sayi;
        /// <summary>Boşsa panelde "eksik" olarak işaretlenir.</summary>
        public bool Zorunlu;
        /// <summary>Çok bloklu projede bloğa göre değişebilir (kat adedi, inşaat alanı…).</summary>
        public bool BlokOzel;
        /// <summary>Yazım: 0 olduğu gibi, 1 Baş Harfler Büyük, 2 BÜYÜK HARF.</summary>
        public int Yazim;
    }

    /// <summary>Kaynak adları (kartta ve panelde aynen görünür).</summary>
    public static class Kaynaklar
    {
        public const string Elle = "elle";
        public const string MimariDwg = "mimari DWG";
        public const string StatikDwg = "statik DWG";
        public const string St4 = "ST4";
        public const string Etut = "zemin etüdü";
        public const string Sismik = "sismik tehlike haritası";
        public const string Tablo = "tablo";
        public const string GenelAyar = "genel ayar";
        public static string Program(string ad) { return "program: " + ad; }
    }

    /// <summary>Kartın bildiği alanlar. Yeni alan buraya bir satır eklenerek tanımlanır; eski kartlar bozulmaz.</summary>
    public static class AlanKatalogu
    {
        public const string Kimlik = "Kimlik", Taraflar = "Taraflar", Yapi = "Yapı", Deprem = "Deprem", Zemin = "Zemin", Iklim = "İklim";

        public static readonly AlanTanimi[] Alanlar =
        {
            A("Kimlik.Il", Kimlik, "İl", zorunlu: true, yazim: 1),
            A("Kimlik.Ilce", Kimlik, "İlçe", zorunlu: true, yazim: 1),
            A("Kimlik.Mahalle", Kimlik, "Mahalle", zorunlu: true, yazim: 1),
            A("Kimlik.Pafta", Kimlik, "Pafta"),
            A("Kimlik.Ada", Kimlik, "Ada", zorunlu: true),
            A("Kimlik.Parsel", Kimlik, "Parsel", zorunlu: true),
            A("Kimlik.Yuzolcumu", Kimlik, "Parsel yüzölçümü", birim: "m²"),

            A("Taraflar.YapiSahibi", Taraflar, "Yapı sahibi", zorunlu: true),
            A("Taraflar.YapiDenetim", Taraflar, "Yapı denetim"),
            A("Taraflar.YapiDenetimBelge", Taraflar, "Yapı denetim izin belge no"),
            A("Taraflar.YapiDenetimYetkili", Taraflar, "Yapı denetim yetkilisi"),
            A("Taraflar.StatikDenetci", Taraflar, "Yapı denetim statik denetçisi"),
            A("Taraflar.StatikDenetciSicil", Taraflar, "Statik denetçi oda sicil no"),
            A("Taraflar.SantiyeSefi", Taraflar, "Şantiye şefi"),
            A("Taraflar.SefMeslek", Taraflar, "Şantiye şefi mesleği"),
            A("Taraflar.SefSicil", Taraflar, "Şantiye şefi oda sicil no"),
            A("Taraflar.Muellif", Taraflar, "Statik proje müellifi", zorunlu: true),
            A("Taraflar.MuellifMeslek", Taraflar, "Müellif mesleği"),
            A("Taraflar.MuellifSicil", Taraflar, "Müellif oda sicil no", zorunlu: true),
            A("Taraflar.BuroTescil", Taraflar, "Büro tescil no"),

            A("Yapi.Cinsi", Yapi, "Yapı cinsi", blok: true),
            A("Yapi.KatAdedi", Yapi, "Kat adedi", zorunlu: true, blok: true),
            A("Yapi.KullanimAmaci", Yapi, "Kullanım amacı", blok: true),
            A("Yapi.InsaatAlani", Yapi, "İnşaat alanı", birim: "m²", blok: true),
            A("Yapi.YapiSinifi", Yapi, "Yapı sınıfı", blok: true),

            A("Deprem.Ss", Deprem, "Ss", sayi: true),
            A("Deprem.S1", Deprem, "S1", sayi: true),
            A("Deprem.Sds", Deprem, "SDS", sayi: true),
            A("Deprem.Sd1", Deprem, "SD1", sayi: true),
            A("Deprem.Pga", Deprem, "PGA", birim: "g", sayi: true),
            A("Deprem.ZeminSinifi", Deprem, "Yerel zemin sınıfı", yazim: 2),
            A("Deprem.Enlem", Deprem, "Enlem", birim: "°", sayi: true),
            A("Deprem.Boylam", Deprem, "Boylam", birim: "°", sayi: true),

            // Büro alışkanlığı: taşıma gücü ve yatak katsayısı ton-metre biriminde (STA4CAD girdisi)
            A("Zemin.Qt", Zemin, "Tasarım taşıma gücü qt", birim: "t/m²", sayi: true),
            A("Zemin.YatakKatsayisi", Zemin, "Düşey yatak katsayısı k", birim: "t/m³", sayi: true),
            A("Zemin.TanDelta", Zemin, "Taban sürtünme katsayısı tan δ", sayi: true),
            A("Zemin.C", Zemin, "Kohezyon c", birim: "kPa", sayi: true),
            A("Zemin.Phi", Zemin, "İçsel sürtünme açısı φ", birim: "°", sayi: true),
            A("Zemin.Gamma", Zemin, "Birim hacim ağırlık γ", birim: "kN/m³", sayi: true),
            A("Zemin.YeraltiSuyu", Zemin, "Yeraltı suyu derinliği", birim: "m"),

            A("Iklim.Rakim", Iklim, "Rakım", birim: "m", sayi: true),
            A("Iklim.KarBolgesi", Iklim, "Kar bölgesi (TS 498)", sayi: true),
        };

        /// <summary>Kartta yolu tutulan proje dosyaları.</summary>
        public static readonly string[][] Dosyalar =
        {
            new[] { "St4", "STA4CAD dosyası (ST4)", "STA4CAD|*.st4" },
            new[] { "MimariDwg", "Mimari proje (DWG)", "AutoCAD çizimi|*.dwg" },
            new[] { "StatikDwg", "Statik proje (DWG)", "AutoCAD çizimi|*.dwg" },
            new[] { "ZeminEtudu", "Zemin etüdü (PDF)", "PDF|*.pdf" },
            new[] { "SismikHarita", "Sismik tehlike haritası (PDF)", "PDF|*.pdf" },
        };

        /// <summary>Çok bloklu işte blok başına ayrı olabilen dosya türleri.</summary>
        public static readonly string[] BlokDosyalari = { "St4", "MimariDwg", "StatikDwg" };

        /// <summary>"St4@A" → "STA4CAD dosyası (ST4) — A".</summary>
        public static string DosyaEtiketi(string anahtar)
        {
            string tur = ProjeKarti.DosyaTuru(anahtar), blok = ProjeKarti.DosyaBlogu(anahtar);
            var d = Dosyalar.FirstOrDefault(x => x[0] == tur);
            return (d == null ? tur : d[1]) + (blok.Length > 0 ? " — " + blok : "");
        }

        private static readonly Dictionary<string, AlanTanimi> Dizin = Alanlar.ToDictionary(a => a.Anahtar, StringComparer.OrdinalIgnoreCase);

        public static AlanTanimi Bul(string anahtar)
        {
            AlanTanimi t;
            return anahtar != null && Dizin.TryGetValue(anahtar, out t) ? t : null;
        }

        public static IEnumerable<string> Gruplar { get { return Alanlar.Select(a => a.Grup).Distinct(); } }

        private static AlanTanimi A(string anahtar, string grup, string etiket, string birim = "", bool sayi = false, bool zorunlu = false, bool blok = false, int yazim = 0)
        {
            return new AlanTanimi { Anahtar = anahtar, Grup = grup, Etiket = etiket, Birim = birim, Sayi = sayi, Zorunlu = zorunlu, BlokOzel = blok, Yazim = yazim };
        }
    }
}
