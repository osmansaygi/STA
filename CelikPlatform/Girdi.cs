namespace CelikPlatform
{
    /// <summary>
    /// Döşeme kaplaması katmanı. Kalınlık mm, yük kN/m². Taşıyıcı katmanlar (levha) tali kirişler arasında açıklık geçer:
    /// E ve Fm (karakteristik eğilme dayanımı, MPa), GammaM ve Kmod (TS EN 1995-1-1; çelik sacda Kmod = 1, GammaM = 1/0,9) ile kontrol edilir.
    /// Değerler ürün gruplarının tipik / tutucu değerleridir; kullanılacak ürünün belgesiyle doğrulanmalıdır.
    /// </summary>
    public sealed record KaplamaKatmani(string Ad, double Kalinlik, double Yuk, bool Tasiyici = false, double E = 0, double Fm = 0, double GammaM = 1.2, double Kmod = 0.8);

    public static class Kaplamalar
    {
        public static readonly KaplamaKatmani[] Liste =
        {
            new("Plywood (kontrplak) 18 mm", 18, 0.11, true, 7000, 23, 1.2, 0.8),
            new("Plywood (kontrplak) 21 mm", 21, 0.13, true, 7000, 23, 1.2, 0.8),
            new("Plywood (kontrplak) 25 mm", 25, 0.15, true, 7000, 23, 1.2, 0.8),
            new("Plywood (kontrplak) 30 mm", 30, 0.18, true, 7000, 23, 1.2, 0.8),
            new("OSB/3 18 mm", 18, 0.11, true, 4930, 16.4, 1.2, 0.7),
            new("OSB/3 22 mm", 22, 0.14, true, 4930, 14.8, 1.2, 0.7),
            new("Çimentolu yonga levha (Betopan) 18 mm", 18, 0.24, true, 4500, 9, 1.3, 0.65),
            new("Ahşap kaplama tahtası 22 mm (C24)", 22, 0.11, true, 11000, 24, 1.3, 0.8),
            new("Ahşap kaplama tahtası 28 mm (C24)", 28, 0.14, true, 11000, 24, 1.3, 0.8),
            new("Baklavalı çelik sac 4 mm", 4, 0.33, true, 200000, 235, 1.0 / 0.9, 1.0),
            new("Ses / darbe yalıtım şiltesi 5 mm", 5, 0.02),
            new("Lamine parke 8 mm + şilte", 10, 0.09),
            new("Masif ahşap parke 15 mm", 15, 0.11),
            new("Halı (yapıştırma) 8 mm", 8, 0.03),
            new("PVC / vinil / linolyum 3 mm", 3, 0.05),
            new("Kauçuk zemin kaplaması 4 mm", 4, 0.06),
            new("Seramik / porselen karo + yapıştırıcı 20 mm", 20, 0.44),
        };
        public static KaplamaKatmani Bul(string ad) => Liste.FirstOrDefault(k => k.Ad == ad);
    }

    /// <summary>Kullanım amacına göre düşey hareketli yük (TS 498 Çizelge 7 sınıfları; kN/m²).</summary>
    public static class Kullanimlar
    {
        public const string Elle = "Elle giriş";
        public static readonly (string Ad, double Q)[] Liste =
        {
            ("Konferans / toplantı salonu, tiyatro, sinema", 5.0),
            ("Derslik, amfi", 3.5),
            ("Tribün – oturma yerleri sabit", 5.0),
            ("Tribün – ayakta / oturma yerleri sabit değil", 7.5),
            ("Sahne, podyum", 5.0),
            ("Spor, dans ve sergi salonu", 5.0),
            ("Mağaza, lokanta, kütüphane", 5.0),
            ("Büro, ofis (yükseltilmiş döşeme)", 2.0),
            (Elle, 5.0),
        };
        public static double? Yuk(string ad) { foreach (var (a, q) in Liste) if (a == ad && a != Elle) return q; return null; }
    }

    /// <summary>Kimyasal ankraj harcı sınıfları (çelik merdiven programıyla aynı). Tau: çatlamış betonda karakteristik aderans dayanımı (MPa), sınıf için tutucu değer.</summary>
    public static class KimyasalHarclar
    {
        public static readonly (string Ad, double Tau, string Urunler)[] Liste =
        {
            ("Epoksi enjeksiyon harcı", 7.0, "Hilti HIT-RE 500 V4, Fischer FIS EM Plus, Sika AnchorFix-3030, Würth WIT-PE 1000 veya eşdeğeri"),
            ("Vinilester / hibrit enjeksiyon harcı", 5.0, "Hilti HIT-HY 200, Fischer FIS V Plus, Sika AnchorFix-2+, Mapei Mapefix VE SF veya eşdeğeri"),
            ("Ürün belirsiz (ACI 318 alt sınırı)", 2.1, "çatlamış beton için ETA belgeli herhangi bir kimyasal ankraj harcı"),
        };
        public static (string Ad, double Tau, string Urunler) Bul(string ad) { foreach (var k in Liste) if (k.Ad == ad) return k; return Liste[1]; }
    }

    /// <summary>Kolon ayağı levhası + ankraj düzeni (mm): Nx sütun × Ny sıra ankraj, levha B × L × T.</summary>
    public sealed class AnkrajDuzeni
    {
        public double D = 12, Hef = 110, B = 200, L = 200, T = 10, Sx = 150, Sy = 150, Maliyet; public int Ny = 2, Nx = 2;
        public int Adet => Nx * Ny;
        public double KenarX => (B - (Nx - 1) * Sx) / 2;
        public double KenarY => (L - (Ny - 1) * Sy) / 2;
        /// <summary>Delik ekseni – levha kenarı en küçük uzaklığı (mm): 1,5·d0, 5 mm'ye yukarı; en az 25.</summary>
        public static double KenarPayi(double d) => Math.Max(25, Math.Ceiling(1.5 * (d + 2) / 5) * 5);
        public string Levha => $"PL {B:0}x{L:0}x{T:0}";
        public string Tanim => $"PL {B:0}×{L:0}×{T:0}, {Adet} M{D:0}, hef {Hef:0}";
    }

    public enum CaprazTipi { Yok = 0, X = 1, Tek1 = 2, Tek2 = 3 }

    /// <summary>Formdan girilen tüm veriler. Uzunluklar m, kesit ölçüleri mm, yükler kN/m².</summary>
    public sealed class PlatformGirdi
    {
        // proje
        public string DwgYolu { get; set; } = "";
        public string PlatformAdi { get; set; } = "ÇELİK PLATFORM";
        public string ProjeAdi { get; set; } = "";
        public string YapiSahibi { get; set; } = "";
        public string Il { get; set; } = "";
        public string Ilce { get; set; } = "";
        public string Ada { get; set; } = "";
        public string Parsel { get; set; } = "";
        public string Blok { get; set; } = "";
        public string Hazirlayan { get; set; } = "BEYKENT MÜHENDİSLİK";
        public string HazirlayanMuhendis { get; set; } = "";

        // kotlar
        /// <summary>true: kot, altlıktaki kot işaretinden okunur; false (ya da işaret yoksa): en alçak zemin = ZeminKotu.</summary>
        public bool KotCizimden { get; set; } = true;
        public double ZeminKotu { get; set; } = 0.00;

        // yerleşim
        /// <summary>Enine (kademeye paralel) doğrultuda en büyük kolon aralığı (m).</summary>
        public double MaxEnineAralik { get; set; } = 2.50;
        /// <summary>Boyuna (kademeye dik) doğrultuda en büyük kolon aralığı (m); kademe derinliği bunu aşarsa eşit bölünür.</summary>
        public double MaxBoyunaAralik { get; set; } = 1.50;
        /// <summary>Tali kiriş aralığı (cm); 0 = otomatik (taşıyıcı levhaya göre en büyük uygun aralık).</summary>
        public double TaliAralik { get; set; } = 0;
        /// <summary>Yan yüz ve alın (rıht) kaplaması için bırakılan pay (mm): çelik, plan ve kesit sınırlarından bu kadar içeridedir.</summary>
        public double KenarPayi { get; set; } = 20;
        /// <summary>Kot değişen aksta alt kademenin arka kirişi kolon aksında (kolondan kolona, alt kotta). false: kolon yüzünün önünde, boyuna kirişlerin arasında.</summary>
        public bool RihtKirisiAksta { get; set; } = false;

        // kesitler
        public string KolonProfil { get; set; } = "R80x4";
        public string AnaProfil { get; set; } = "R80x4";
        public string TaliProfil { get; set; } = "R80x3";
        public string CaprazProfil { get; set; } = "R60x3";
        public string Celik { get; set; } = "S235";
        public string Beton { get; set; } = "C25";

        // kaplama
        public List<string> Kaplamalar { get; set; } = new() { "Plywood (kontrplak) 18 mm", "Halı (yapıştırma) 8 mm" };
        public double IlaveKaplamaYuku { get; set; } = 0;       // kN/m² (listede olmayan katman)
        public double IlaveKaplamaKalinligi { get; set; } = 0;  // mm

        // yükler
        public string Kullanim { get; set; } = Kullanimlar.Liste[0].Ad;
        public double HareketliYuk { get; set; } = 5.0;
        /// <summary>Tek kademeli (düz) blokların – sahne – hareketli yükü (kN/m²); 0 = ana kullanım ile aynı.</summary>
        public double SahneHareketliYuk { get; set; } = 0;
        /// <summary>İlave sabit yük (kN/m²): sabit koltuk, tesisat, dekor vb.</summary>
        public double IlaveSabitYuk { get; set; } = 0.15;
        /// <summary>İlave hareketli yük (kN/m²): kullanım yüküne eklenir (ekipman, depolama vb.).</summary>
        public double IlaveHareketliYuk { get; set; } = 0;
        /// <summary>Yan / alın kapamaları ve korkuluk için çevre çizgisel yükü (kN/m).</summary>
        public double CevreYuku { get; set; } = 0.20;
        /// <summary>Yatay eşdeğer deprem katsayısı (ağırlığın katı; G + 0,6Q).</summary>
        public double DepremKatsayisi { get; set; } = 0.20;
        /// <summary>Kalabalığın yatay salınım yükü: düşey hareketli yükün yüzdesi, her iki doğrultuda.</summary>
        public double KalabalikYatayYuzde { get; set; } = 5;

        // kullanılabilirlik
        public double SehimOrani { get; set; } = 300;           // L / 300 (G + Q)
        public double DuseyFrekansSiniri { get; set; } = 5.0;   // Hz
        public double YatayFrekansSiniri { get; set; } = 2.5;   // Hz

        // çaprazlar
        /// <summary>0 = otomatik (kenar akslarda, aralıklı), 1 = tüm uygun gözler, 2 = yok.</summary>
        public int CaprazDuzeni { get; set; } = 0;
        public int CaprazAdimi { get; set; } = 3;
        /// <summary>Çapraz atılabilecek en küçük göz yüksekliği (m).</summary>
        public double CaprazMinYukseklik { get; set; } = 0.45;
        /// <summary>Çapraz uçlarının taban levhasına ve üst kirişe uzaklığı (cm): çapraz kolona bu kadar içeride bağlanır.</summary>
        public double CaprazUcPayi { get; set; } = 15;
        /// <summary>Önizlemede elle belirlenen gözler: anahtar "X|A|3-4" (A aksında 3–4 arası boyuna göz) ya da "Y|3|A-B"; değer çapraz tipi.</summary>
        public Dictionary<string, CaprazTipi> Caprazlar { get; set; } = new();

        // mesnet ve bağlantı
        public bool KolonAyagiAnkastre { get; set; } = false;
        public string AnkrajSinifi { get; set; } = "5.6";
        public bool AnkrajOto { get; set; } = true;
        public double LevhaB { get; set; } = 200;
        public double LevhaL { get; set; } = 200;
        public double LevhaT { get; set; } = 10;
        public double AnkrajCapi { get; set; } = 12;
        public int AnkrajAdet { get; set; } = 4;
        /// <summary>Gömme derinliği (mm); 0 = program seçer.</summary>
        public double Hef { get; set; } = 0;
        public string KimyasalHarc { get; set; } = KimyasalHarclar.Liste[1].Ad;
        /// <summary>Döşeme kalınlığı (mm); 0 = altlıktaki DOSEME kesitinden okunur.</summary>
        public double DosemeKalinligi { get; set; } = 0;

        public PlatformGirdi Kopya()
        {
            var g = (PlatformGirdi)MemberwiseClone();
            g.Kaplamalar = new List<string>(Kaplamalar ?? new());
            g.Caprazlar = new Dictionary<string, CaprazTipi>(Caprazlar ?? new());
            return g;
        }
    }
}
