namespace CelikParapet
{
    /// <summary>Form alanı tanımı: kategori, etiket, açıklama, seçenekler (açılır liste), birim.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class AlanAttribute : Attribute
    {
        public string Grup, Etiket, Aciklama, Birim; public string[] Secenek; public bool Serbest;
        public AlanAttribute(string grup, string etiket) { Grup = grup; Etiket = etiket; }
    }

    /// <summary>Kaplama: ad, birim ağırlık (kN/m², askı / alt konstrüksiyon dahil), kalınlık (mm), önerilen sehim sınırı (L /).</summary>
    public static class Kaplamalar
    {
        /// <summary>Dış (mekanik) kaplama tarafı.</summary>
        public static readonly (string Ad, double Yuk, double Kalinlik, double Sehim)[] Dis =
        {
            ("Doğal taş (granit / mermer) 30 mm, mekanik askılı", 0.95, 30, 300),
            ("Doğal taş (granit / mermer) 20 mm, mekanik askılı", 0.70, 20, 300),
            ("Traverten / kalker 30 mm, mekanik askılı", 0.85, 30, 300),
            ("Porselen seramik (granit seramik) 10–12 mm, mekanik askılı", 0.40, 12, 300),
            ("Kompakt laminat (HPL) 8 mm, alüminyum alt konstrüksiyonlu", 0.20, 8, 200),
            ("Kompozit alüminyum panel 4 mm, kasetli", 0.15, 4, 200),
            ("Lif takviyeli beton (GRC) 15 mm", 0.50, 15, 250),
            ("Lifli çimento (fibercement) cephe levhası 12 mm", 0.30, 12, 200),
            ("Alüminyum levha 3 mm", 0.12, 3, 200),
        };

        /// <summary>Arka (iç) yüz: suya dayanıklı örtü.</summary>
        public static readonly (string Ad, double Yuk, double Kalinlik, double Sehim)[] Ic =
        {
            ("Lifli çimento (fibercement) levha 12 mm", 0.25, 12, 200),
            ("Lifli çimento (fibercement) levha 10 mm", 0.21, 10, 200),
            ("Lifli çimento (fibercement) levha 8 mm", 0.17, 8, 200),
            ("Çimento esaslı yonga levha (betopan) 12 mm", 0.20, 12, 200),
            ("Kompozit alüminyum panel 4 mm", 0.10, 4, 200),
            ("Kompakt laminat (HPL) 6 mm", 0.13, 6, 200),
            ("Trapez / düz galvaniz boyalı sac 0,7 mm", 0.08, 1, 150),
            ("Yok (arka yüz açık)", 0.0, 0, 150),
        };

        public static (string Ad, double Yuk, double Kalinlik, double Sehim) Bul((string Ad, double Yuk, double Kalinlik, double Sehim)[] l, string ad)
        { foreach (var k in l) if (k.Ad == ad) return k; return l[0]; }
        public static string[] DisAdlar => Dis.Select(k => k.Ad).ToArray();
        public static string[] IcAdlar => Ic.Select(k => k.Ad).ToArray();
    }

    /// <summary>Kimyasal ankraj harcı sınıfları (diğer çelik programlarıyla aynı). Tau: çatlamış betonda karakteristik aderans (MPa), tutucu değer.</summary>
    public static class KimyasalHarclar
    {
        public static readonly (string Ad, double Tau, string Urunler)[] Liste =
        {
            ("Epoksi enjeksiyon harcı", 7.0, "Hilti HIT-RE 500 V4, Fischer FIS EM Plus, Sika AnchorFix-3030, Würth WIT-PE 1000 veya eşdeğeri"),
            ("Vinilester / hibrit enjeksiyon harcı", 5.0, "Hilti HIT-HY 200, Fischer FIS V Plus, Sika AnchorFix-2+, Mapei Mapefix VE SF veya eşdeğeri"),
            ("Ürün belirsiz (ACI 318 alt sınırı)", 2.1, "çatlamış beton için ETA belgeli herhangi bir kimyasal ankraj harcı"),
        };
        public static (string Ad, double Tau, string Urunler) Bul(string ad) { foreach (var k in Liste) if (k.Ad == ad) return k; return Liste[0]; }
        public static string[] Adlar => Liste.Select(k => k.Ad).ToArray();
    }

    /// <summary>
    /// Formdan girilen tüm veriler. Uzunluklar m, kesit ölçüleri mm, yükler kN/m². Geometri alanlarında 0 = altlıktan okunan değer.
    /// Kesit koordinatı: baba üst yüzü = 0, yukarı pozitif (m).
    /// </summary>
    public sealed class ParapetGirdi
    {
        public string DwgYolu { get; set; } = "";
        [Alan("Proje", "Proje adı")] public string ProjeAdi { get; set; } = "";
        [Alan("Proje", "Eleman adı")] public string ParapetAdi { get; set; } = "ÇATI ÇELİK PARAPETİ";
        [Alan("Proje", "Yapı sahibi")] public string YapiSahibi { get; set; } = "";
        [Alan("Proje", "İl")] public string Il { get; set; } = "KONYA";
        [Alan("Proje", "İlçe")] public string Ilce { get; set; } = "SELÇUKLU";
        [Alan("Proje", "Ada")] public string Ada { get; set; } = "";
        [Alan("Proje", "Parsel")] public string Parsel { get; set; } = "";
        [Alan("Proje", "Blok")] public string Blok { get; set; } = "";
        [Alan("Proje", "Hazırlayan")] public string Hazirlayan { get; set; } = "BEYKENT MÜHENDİSLİK";
        [Alan("Proje", "Hazırlayan mühendis")] public string HazirlayanMuhendis { get; set; } = "";

        // ---------------------------------------------------------------- geometri (0 = çizimden)
        [Alan("Geometri (0 = çizimden)", "Baba genişliği (parapete dik)", Birim = "m", Aciklama = "Dikme + iki yüz kuşağın toplam genişliği bu değeri aşmaz.")] public double BabaGenislik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Baba boyu (parapet boyunca)", Birim = "m")] public double BabaBoy { get; set; }
        [Alan("Geometri (0 = çizimden)", "Baba yüksekliği (döşeme üstünden)", Birim = "m")] public double BabaYukseklik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Döşeme (çatı) üst kotu", Birim = "m", Aciklama = "Altlıktaki kot yazısı; NaN = çizimden.")] public double DosemeKot { get; set; } = double.NaN;
        [Alan("Geometri (0 = çizimden)", "Dikme boyu (baba üstünden)", Birim = "m")] public double DikmeBoy { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kaplama alt ucu (baba üstünden)", Birim = "m", Aciklama = "NaN = çizimden.")] public double KaplamaAlt { get; set; } = double.NaN;
        [Alan("Geometri (0 = çizimden)", "Kaplama üst ucu (baba üstünden)", Birim = "m")] public double KaplamaUst { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kuşak sırası (her yüzde)", Aciklama = "0 = kesitteki kuşaklar.")] public int KusakAdet { get; set; }
        [Alan("Geometri (0 = çizimden)", "İlk kuşak ekseni (baba üstünden)", Birim = "m")] public double KusakIlk { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kuşak aralığı", Birim = "m")] public double KusakAralik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Parapet uçları serbest", Aciklama = "Açık hattın iki ucu serbest (rüzgâr uç bölgesi A, B, C). Uçlar bina duvarına bitişikse kaldırın.")] public bool UclarSerbest { get; set; } = true;
        [Alan("Geometri (0 = çizimden)", "Köşelerde de uç bölgesi", Aciklama = "TS EN 1991-1-4 Tablo 7.9 son satırı (dönüşlü köşe): köşe noktasından itibaren A, B, C bölgeleri.")] public bool KoseBolgesi { get; set; } = true;

        // ---------------------------------------------------------------- kesitler
        [Alan("Kesitler", "Dikme profili (parapete dik × boyunca × et)", Serbest = true, Aciklama = "Ör. RH200x100x5: 200 mm parapete dik (rüzgâr yönü), 100 mm parapet boyunca.")] public string Dikme { get; set; } = "RH200x100x6";
        [Alan("Kesitler", "Kuşak profili (düşey × parapete dik × et)", Serbest = true, Aciklama = "Ör. RH100x50x3: 100 mm düşey, 50 mm parapete dik. Dikme + 2 kuşak ≤ baba genişliği.")] public string Kusak { get; set; } = "RH100x50x3";
        [Alan("Kesitler", "Yayda kuşak", Secenek = new[] { "Silindirle bükülmüş (yay boyunca)", "Dikmeler arası düz (poligon)" })] public string YaydaKusak { get; set; } = "Silindirle bükülmüş (yay boyunca)";
        [Alan("Kesitler", "Yapı çeliği", Secenek = new[] { "S235", "S275", "S355" })] public string Celik { get; set; } = "S235";

        // ---------------------------------------------------------------- kaplama
        [Alan("Kaplama", "Dış (kaplama tarafı) kaplama")] public string DisKaplama { get; set; } = Kaplamalar.Dis[0].Ad;
        [Alan("Kaplama", "Dış kaplama: kuşak yüzü – kaplama arkası boşluğu", Birim = "mm", Aciklama = "Alt konstrüksiyon / askı boşluğu (kesitte ≈ 80 mm).")] public double DisBosluk { get; set; } = 80;
        [Alan("Kaplama", "Arka yüz kaplaması (suya dayanıklı)")] public string IcKaplama { get; set; } = Kaplamalar.Ic[0].Ad;
        [Alan("Kaplama", "Arka kaplama: kuşak yüzü – kaplama arkası boşluğu", Birim = "mm")] public double IcBosluk { get; set; } = 0;
        [Alan("Kaplama", "İlave sabit yük (her yüz, alt konstrüksiyon / yalıtım)", Birim = "kN/m²")] public double IlaveSabit { get; set; } = 0.05;
        [Alan("Kaplama", "Harpuşta (üst örtü) ağırlığı", Birim = "kN/m", Aciklama = "Parapet üstündeki sac / taş harpuşta; dikmelere düşey yük.")] public double Harpusta { get; set; } = 0.10;

        // ---------------------------------------------------------------- yükler
        [Alan("Yükler", "Temel rüzgâr hızı vb,0", Birim = "m/s", Aciklama = "TS EN 1991-1-4 (Türkiye ulusal eki yoksa 28 m/s).")] public double RuzgarHizi { get; set; } = 28;
        [Alan("Yükler", "Arazi kategorisi", Secenek = new[] { "0", "I", "II", "III", "IV" })] public string Arazi { get; set; } = "III";
        [Alan("Yükler", "Zemin (arazi) kotu", Birim = "m", Aciklama = "Rüzgâr yüksekliği ze = parapet üst kotu − zemin kotu.")] public double ZeminKot { get; set; } = 0;
        [Alan("Yükler", "Rüzgâr katsayısı arttırma", Aciklama = "cp,net × katsayı (yerel etkiler / güven payı; 1,0 = tablo değeri).")] public double CpArtis { get; set; } = 1.0;
        [Alan("Yükler", "İnsan itme yükü (üst kenarda yatay)", Birim = "kN/m", Aciklama = "TS EN 1991-1-1 Tablo 6.12: yalnız bakıma çıkılan çatı 0,5; kullanılan teras 1,0.")] public double InsanYuku { get; set; } = 0.5;
        [Alan("Yükler", "Kısa periyot tasarım spektral ivmesi SDS", Aciklama = "TBDY 2018, AFAD deprem haritası.")] public double Sds { get; set; } = 0.40;
        [Alan("Yükler", "Bina önem katsayısı Ie")] public double Ie { get; set; } = 1.0;
        [Alan("Yükler", "Kat yükseklik oranı z / H", Aciklama = "Parapet çatıda: 1,0.")] public double ZH { get; set; } = 1.0;

        // ---------------------------------------------------------------- kullanılabilirlik
        [Alan("Kullanılabilirlik", "Dikme üst ucu sehim sınırı H /", Aciklama = "Konsol dikmede H/150 (= 2H/300). Taş kaplamada daha sıkı seçilebilir.")] public double DikmeSehim { get; set; } = 150;
        [Alan("Kullanılabilirlik", "Kuşak sehim sınırı (rüzgâr) L /", Aciklama = "0 = kaplama türünden.")] public double KusakSehim { get; set; }
        [Alan("Kullanılabilirlik", "Kuşak düşey sehim sınırı (zati) L /")] public double KusakDuseySehim { get; set; } = 300;

        // ---------------------------------------------------------------- dikme ayağı
        [Alan("Dikme ayağı ve ankraj", "Ankraj türü", Secenek = new[] { "Kimyasal ankraj (mevcut babaya)", "Döküm öncesi gömülü ankraj (filiz, baba donatısına bindirmeli)" })] public string AnkrajTuru { get; set; } = "Döküm öncesi gömülü ankraj (filiz, baba donatısına bindirmeli)";
        [Alan("Dikme ayağı ve ankraj", "Baba betonu", Secenek = new[] { "C20", "C25", "C30", "C35", "C40" })] public string Beton { get; set; } = "C30";
        [Alan("Dikme ayağı ve ankraj", "Ankraj saplaması sınıfı", Secenek = new[] { "4.6", "5.6", "8.8" })] public string AnkrajSinifi { get; set; } = "8.8";
        [Alan("Dikme ayağı ve ankraj", "Kimyasal harç")] public string KimyasalHarc { get; set; } = KimyasalHarclar.Liste[0].Ad;
        [Alan("Dikme ayağı ve ankraj", "Ankraj düzeni otomatik", Aciklama = "Çap, gömme derinliği ve levha kalınlığını program seçer.")] public bool AnkrajOto { get; set; } = true;
        [Alan("Dikme ayağı ve ankraj", "Ankraj çapı (elle)", Birim = "mm", Secenek = new[] { "10", "12", "16", "20", "24" })] public string AnkrajCap { get; set; } = "16";
        [Alan("Dikme ayağı ve ankraj", "Gömme derinliği hef (elle)", Birim = "mm", Aciklama = "0 = program seçer.")] public double Hef { get; set; }
        [Alan("Dikme ayağı ve ankraj", "Taban levhası kalınlığı (elle)", Birim = "mm")] public double LevhaT { get; set; } = 20;
        [Alan("Dikme ayağı ve ankraj", "Taban levhası – baba kenarı payı", Birim = "mm")] public double LevhaKenar { get; set; } = 20;
        [Alan("Dikme ayağı ve ankraj", "Babada boyuna donatı akma dayanımı", Birim = "MPa")] public double Fyk { get; set; } = 420;

        public bool Kimyasal => AnkrajTuru == null || AnkrajTuru.StartsWith("Kimyasal");
        public bool YaydaBukulu => YaydaKusak == null || YaydaKusak.StartsWith("Silindir");
        public ParapetGirdi Kopya() => (ParapetGirdi)MemberwiseClone();
    }
}
