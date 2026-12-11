using System.Globalization;

namespace CelikCati
{
    /// <summary>Çatı kaplama katmanı: malzeme, kalınlık (mm) ve hesaplanan birim alan ağırlığı (kg/m²).</summary>
    public sealed class KaplamaKatmani
    {
        public string Malzeme { get; set; } = "";
        public double Kalinlik { get; set; }      // mm (sabit ağırlıklı malzemede bilgi amaçlı)
        public double Agirlik { get; set; }       // kg/m² (kullanıcı tanımlıda girilen değer)

        public override string ToString()
        {
            var m = KaplamaKatalogu.Bul(Malzeme);
            string t = m != null && m.Sabit ? "" : $"  t = {Kalinlik.ToString("0.##", CultureInfo.CurrentCulture)} mm";
            return $"{Malzeme}{t}  →  {KaplamaKatalogu.Agirlik(this).ToString("0.0#", CultureInfo.CurrentCulture)} kg/m²";
        }
    }

    /// <summary>
    /// Kaplama malzemesi. Yoğunluk esaslı olanlarda ağırlık = ρ · t · k (k: oluk/profil katsayısı);
    /// sabit olanlarda m² ağırlığı doğrudan (TS 498 Çizelge 1 ve üretici katalogları).
    /// </summary>
    public sealed record KaplamaMalzemesi(string Ad, double Deger, bool Sabit, double Katsayi, double VarsayilanT, string Aciklama)
    {
        public double Hesapla(double tMm) => Sabit ? Deger : Deger * tMm / 1000 * Katsayi;
        public string Formul(double tMm) => Sabit
            ? $"{Deger:0.#} kg/m² (sabit)"
            : $"{Deger:0} kg/m³ × {tMm / 1000:0.####} m" + (Katsayi != 1 ? $" × {Katsayi:0.##}" : "");
    }

    public static class KaplamaKatalogu
    {
        public const string Kullanici = "Kullanıcı tanımlı (kg/m²)";

        public static readonly KaplamaMalzemesi[] Liste =
        {
            new("Trapez sac (çelik)", 7850, false, 1.20, 0.50, "çelik ρ = 7850 kg/m³, trapez profil açınım katsayısı 1,20"),
            new("Oluklu / trapez alüminyum sac", 2700, false, 1.20, 0.70, "alüminyum ρ = 2700 kg/m³, profil katsayısı 1,20"),
            new("Sandviç panel – poliüretan (PUR/PIR)", 0, false, 1, 40, "0,50 + 0,40 mm çelik sac (×1,10 profil) + 40 kg/m³ köpük"),
            new("Sandviç panel – taşyünü", 0, false, 1, 50, "0,50 + 0,40 mm çelik sac (×1,10 profil) + 110 kg/m³ taşyünü"),
            new("GES paneli + taşıyıcı ray", 15, true, 1, 0, "≈ 24,5 kg / (2,095 × 1,039 m) + ray ve bağlantılar"),
            new("Kiremit (Marsilya, çıtalarla)", 45, true, 1, 0, "TS 498 Çizelge 1 kiremit örtü"),
            new("Kiremit (Alaturka, harçsız)", 60, true, 1, 0, "TS 498 Çizelge 1"),
            new("Shingle (bitümlü kiremit)", 11, true, 1, 0, "üretici katalog değeri"),
            new("Beton kiremit (çıtalarla)", 50, true, 1, 0, "üretici katalog değeri"),
            new("Metal kiremit (taş kaplamalı çelik)", 7, true, 1, 0, "üretici katalog değeri"),
            new("Doğal arduvaz (kayrak taşı)", 2800, false, 1.80, 6, "ρ ≈ 2800 kg/m³, bindirme katsayısı 1,80"),
            new("Onduline (bitümlü oluklu levha)", 3.5, true, 1, 0, "üretici katalog değeri"),
            new("Titanyum çinko sac (kenet)", 7200, false, 1.10, 0.70, "ρ = 7200 kg/m³, kenet katsayısı 1,10"),
            new("Bakır sac (kenet)", 8900, false, 1.10, 0.60, "ρ = 8900 kg/m³, kenet katsayısı 1,10"),
            new("Alüminyum sac (kenet)", 2700, false, 1.10, 0.70, "alüminyum ρ = 2700 kg/m³, kenet katsayısı 1,10 (0,70–1,00 mm)"),
            new("Galvaniz / boyalı çelik sac (kenet)", 7850, false, 1.10, 0.50, "çelik ρ = 7850 kg/m³, kenet katsayısı 1,10 (0,50–0,70 mm)"),
            new("Paslanmaz çelik sac (kenet)", 7900, false, 1.10, 0.50, "paslanmaz ρ = 7900 kg/m³, kenet katsayısı 1,10 (0,40–0,60 mm)"),
            new("Kenet klips + taşıyıcı ızgara / ayırıcı keçe", 3, true, 1, 0, "kenet klipsleri, Z / omega ızgara ve ayırıcı keçe payı"),
            new("Cam (temperli / lamine)", 2500, false, 1, 10, "ρ = 2500 kg/m³"),
            new("TPO / PVC membran", 1300, false, 1, 1.5, "ρ ≈ 1300 kg/m³"),
            new("Buhar kesici / su yalıtım örtüsü", 0.3, true, 1, 0, "üretici katalog değeri"),
            new("Ahşap çıta / kadron", 5, true, 1, 0, "çam çıta–kadron ortalaması"),
            new("Çakıl / mıcır koruma tabakası", 1700, false, 1, 50, "ρ ≈ 1700 kg/m³"),
            new("Yeşil çatı (ekstansif, suya doygun)", 1400, false, 1, 100, "bitki toprağı + drenaj, doygun ρ ≈ 1400 kg/m³"),
            new("Kaplama tahtası (çam)", 550, false, 1, 20, "çam ρ ≈ 550 kg/m³ (TS 498)"),
            new("OSB levha", 650, false, 1, 18, "OSB ρ ≈ 650 kg/m³"),
            new("Plywood (kontrplak)", 600, false, 1, 18, "ρ ≈ 600 kg/m³"),
            new("Fibercement levha (düz)", 1700, false, 1, 8, "lifli çimento ρ ≈ 1700 kg/m³"),
            new("Fibercement levha (oluklu)", 1700, false, 1.20, 6, "lifli çimento ρ ≈ 1700 kg/m³, oluk katsayısı 1,20"),
            new("Polikarbonat (kanallı)", 170, false, 1, 10, "kanallı levha eşdeğer ρ ≈ 170 kg/m³"),
            new("Bitümlü su yalıtım membranı", 1150, false, 1, 4, "ρ ≈ 1150 kg/m³"),
            new("Isı yalıtımı – taşyünü", 150, false, 1, 50, "ρ ≈ 150 kg/m³ (sert levha)"),
            new("Isı yalıtımı – XPS", 35, false, 1, 50, "ρ ≈ 35 kg/m³"),
            new("Isı yalıtımı – EPS", 20, false, 1, 50, "ρ ≈ 20 kg/m³"),
            new("Asma tavan / tesisat", 15, true, 1, 0, "alçıpan asma tavan + tesisat payı"),
            new("Kar tutucu, bağlantı ve vida payı", 3, true, 1, 0, "ek elemanlar"),
            new(Kullanici, 0, true, 1, 0, "kullanıcının girdiği değer"),
        };

        public static KaplamaMalzemesi Bul(string ad) => Liste.FirstOrDefault(m => m.Ad == ad);

        public static double Agirlik(KaplamaKatmani k)
        {
            var m = Bul(k.Malzeme);
            if (m == null || m.Ad == Kullanici) return k.Agirlik;
            if (m.Ad.StartsWith("Sandviç panel"))
            {
                double sac = (0.50 + 0.40) / 1000 * 7850 * 1.10;
                double cekirdek = (m.Ad.Contains("taşyünü") ? 110 : 40) * k.Kalinlik / 1000;
                return sac + cekirdek;
            }
            return m.Hesapla(k.Kalinlik);
        }

        public static string Formul(KaplamaKatmani k)
        {
            var m = Bul(k.Malzeme);
            if (m == null || m.Ad == Kullanici) return "kullanıcı tanımlı";
            if (m.Ad.StartsWith("Sandviç panel"))
                return $"0,90 mm sac × 7850 × 1,10 + {(m.Ad.Contains("taşyünü") ? 110 : 40)} kg/m³ × {k.Kalinlik / 1000:0.###} m";
            return m.Formul(k.Kalinlik);
        }

        public static double Toplam(IEnumerable<KaplamaKatmani> l) => (l ?? Enumerable.Empty<KaplamaKatmani>()).Sum(Agirlik);
    }
}
