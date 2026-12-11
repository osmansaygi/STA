namespace CelikMerdiven
{
    /// <summary>Basamağın limona göre konumu.</summary>
    public enum BasamakYeri
    {
        /// <summary>Basamaklar limonların üstüne oturur (limon basamak altında kalır).</summary>
        LimonUstunde,
        /// <summary>Basamaklar iki limonun arasına yandan bağlanır (limon yanak görevi görür).</summary>
        LimonArasinda,
        /// <summary>Tek omurga: basamak ortasında tek limonluk kirişi; her basamakta yükseltme + basamak boyunca destek profili (limonluk kirişiyle aynı) + iki yanda kama guse.</summary>
        TekOmurga,
    }

    /// <summary>Merdivenin alt ucu: kat arası (alt kat sahanlığındaki betonarme mesnetlere bağlanır) ya da temel üstü (ilk rıhtta temele oturur).</summary>
    public enum Baslangic { KatArasi, TemelUstu, DosemeUstu }

    public enum BasamakTipi
    {
        /// <summary>Bükme sac basamak (hesabı yapılır).</summary>
        BukmeSac,
        /// <summary>Izgara / ahşap / hazır basamak: yalnız ağırlığı alınır, kesiti üretici tablosundan seçilir.</summary>
        Hazir,
    }

    /// <summary>Merdiven kaplama türleri ve yatay alan başına ağırlıkları (kN/m²; birim hacim ağırlıkları TS ISO 9194 / TS 498).</summary>
    public static class KaplamaTurleri
    {
        public const string Elle = "Elle giriş";
        /// <summary>Kaplama türü, yükü (kN/m²) ve toplam kalınlığı (mm; yapıştırıcı / harç dahil).</summary>
        public static readonly (string Ad, double Yuk, double Kalinlik)[] Liste =
        {
            (Elle, 0, 0),
            ("Kaplamasız (baklavalı sac / ızgara)", 0.00, 0),
            ("PVC / kauçuk / halı", 0.10, 5),
            ("Ahşap 3 cm", 0.20, 30),
            ("Ahşap 4 cm", 0.25, 40),
            ("Lamine cam 2×10 mm", 0.50, 20),
            ("Seramik + yapıştırıcı", 0.35, 15),
            ("Traverten 3 cm (yapıştırma)", 0.80, 35),
            ("Mermer 2 cm (yapıştırma)", 0.65, 25),
            ("Mermer 3 cm (yapıştırma)", 0.90, 35),
            ("Granit 3 cm (yapıştırma)", 0.95, 35),
            ("Mermer 3 cm + 3 cm harç", 1.50, 60),
            ("Beton dolgu 5 cm + seramik", 1.50, 65),
        };
        public static double? Yuk(string ad) { foreach (var (a, y, _) in Liste) if (a == ad && a != Elle) return y; return null; }
        public static double? Kalinlik(string ad) { foreach (var (a, _, k) in Liste) if (a == ad && a != Elle) return k; return null; }
    }

    /// <summary>
    /// Kimyasal ankraj harcı sınıfları. Tau: hesapta kullanılan karakteristik aderans dayanımı (çatlamış beton, MPa) — sınıf için tutucu değer;
    /// uygulanacak ürünün ETA belgesindeki çatlamış beton değeri (τRk,cr) bundan küçük olmamalıdır (çizimde ve raporda yazılır).
    /// </summary>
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

    /// <summary>
    /// Levha + ankraj düzeni (mm): Nx sütun × Ny sıra ankraj, levha B (sütun doğrultusu) × L (sıra doğrultusu) × T. Program tarafından seçilir.
    /// Nx = 2: sütunlar ±Sx/2 (profilin iki yanında). Nx = 4: her yanda ikişer sütun, iç sütunlar ±Sx/2, dış sütunlar ±(Sx/2 + Sx2).
    /// </summary>
    public sealed class AnkrajDuzeni
    {
        public double D = 12, Hef = 110, B = 300, L = 300, T = 12, Sx = 230, Sy = 230, Sx2 = 0, Maliyet; public int Ny = 2, Nx = 2;
        public int Adet => Nx * Ny;
        /// <summary>En dış sütunlar arası (mm).</summary>
        public double Genislik => Sx + (Nx > 2 ? 2 * Sx2 : 0);
        /// <summary>Sütun konumları (levha ortasından, mm).</summary>
        public double[] Sutunlar => Nx > 2 ? new[] { -Sx / 2 - Sx2, -Sx / 2, Sx / 2, Sx / 2 + Sx2 } : new[] { -Sx / 2, Sx / 2 };
        public double Kenar => (B - Genislik) / 2;
        /// <summary>Levha üst (betonarme yan yüzde) / bir ucundan ilk sıraya uzaklık (mm); NaN = sıralar levhada ortalı.</summary>
        public double UstKenar = double.NaN;
        public double KenarY0 => double.IsNaN(UstKenar) ? (L - (Ny - 1) * Sy) / 2 : UstKenar;
        public double KenarY1 => L - KenarY0 - (Ny - 1) * Sy;
        /// <summary>Delik ekseni – levha kenarı en küçük uzaklığı (mm): 1,5·d0 (ÇYTHYE / EN 1993-1-8 önerilen; en az 1,2·d0), 5 mm'ye yukarı.</summary>
        public static double KenarPayi(double d) => Math.Max(25, Math.Ceiling(1.5 * (d + 2) / 5) * 5);
        public string Levha => $"PL {B:0}x{L:0}x{T:0}";
        public string Tanim => $"PL {B:0}×{L:0}×{T:0}, {Adet} M{D:0}, hef {Hef:0}";
    }

    /// <summary>Formdan girilen tüm veriler. Uzunluklar m, kesit ölçüleri mm, yükler kN/m² – kN/m.</summary>
    /// <summary>
    /// Tek bir elemanın elle ayarı. null = program seçer. Kiriş / kolon: Profil. Mesnet (M, A) ve kolon ayağı (S): mesnet tipi, levha, ankraj.
    /// </summary>
    public sealed class ElemanAyar
    {
        public string Profil { get; set; }
        public bool? Ankastre { get; set; }
        public double? LevhaB { get; set; }
        public double? LevhaL { get; set; }
        public double? LevhaT { get; set; }
        public double? Cap { get; set; }
        public int? Sutun { get; set; }
        public int? Sira { get; set; }
        public double? AralikX { get; set; }
        public double? AralikY { get; set; }
        public double? Hef { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public bool Bos => string.IsNullOrWhiteSpace(Profil) && Ankastre == null && !AnkrajVar;
        [System.Text.Json.Serialization.JsonIgnore]
        public bool AnkrajVar => LevhaB != null || LevhaL != null || LevhaT != null || Cap != null || Sutun != null || Sira != null || AralikX != null || AralikY != null || Hef != null;
        public ElemanAyar Kopya() => (ElemanAyar)MemberwiseClone();
    }

    public sealed class MerdivenGirdi
    {
        // proje
        public string DwgYolu { get; set; } = "";
        public string MerdivenAdi { get; set; } = "MERDİVEN 1";
        public string ProjeAdi { get; set; } = "";
        public string YapiSahibi { get; set; } = "";
        public string Il { get; set; } = "";
        public string Ilce { get; set; } = "";
        public string Ada { get; set; } = "";
        public string Parsel { get; set; } = "";
        public string Blok { get; set; } = "";
        public string Hazirlayan { get; set; } = "BEYKENT MÜHENDİSLİK";
        public string HazirlayanMuhendis { get; set; } = "";

        // geometri
        public double AltKot { get; set; } = 0.00;
        public double KatYuksekligi { get; set; } = 3.00;
        /// <summary>Altlık planının simetriği alınarak hesap ve çizim (altlık değişmez).</summary>
        public Simetri Simetri { get; set; } = Simetri.Yok;
        /// <summary>true: MERDIVEN KIRIS çizgisi kirişin dış yüzüdür (basamak kenarı hizası); kiriş merdiven içine doğru kalınlaşır. false: çizgi kiriş eksenidir.</summary>
        public bool KirisCizgisiDisYuz { get; set; } = false;
        /// <summary>Çelik olmayan (betonarme) ilk rıht sayısı: bu basamaklar çelik sisteme yük vermez; limon başında rıhtları karşılayan düşey ayakla döşemeye oturur.</summary>
        public int BetonRihtSayisi { get; set; } = 0;
        /// <summary>Kat arası: altlıktaki tüm mesnetler kullanılır. Temel üstü: alt kat seviyesindeki betonarme mesnetler ve ilk rıhtın gerisindeki kiriş uzantıları yok sayılır, limonluk kirişi ilk rıhtta temele oturur.</summary>
        public Baslangic Baslangic { get; set; } = Baslangic.KatArasi;
        /// <summary>Aynı (tip) merdivenin tekrarlandığı kat sayısı: hesap bir kat için yapılır, metraj kat sayısıyla çarpılır.</summary>
        public int KatSayisi { get; set; } = 1;
        /// <summary>Temel üstü başlangıçta temel (radye / sürekli temel) kalınlığı (mm): limonluk kirişi ve kolon ayağı ankrajları bu kalınlığa göre.</summary>
        public double TemelKalinligi { get; set; } = 600;
        /// <summary>Sahanlıktan geçen kolona limonluk kirişi çift kesme lamalı bulonlu (mafsallı) bağlanır; kapalıysa kolon yüzüne rijit kaynaklı.</summary>
        public bool KolonLimonMafsalli { get; set; } = true;

        // kesitler
        public string LimonProfil { get; set; } = "RH200x100x5";
        /// <summary>Boş: limon profiliyle aynı.</summary>
        public string SahanlikProfil { get; set; } = "";
        public string KolonProfil { get; set; } = "R100x5";
        public string Celik { get; set; } = "S235";
        public string Beton { get; set; } = "C25";

        // basamak
        public BasamakYeri BasamakYeri { get; set; } = BasamakYeri.LimonUstunde;
        public BasamakTipi BasamakTipi { get; set; } = BasamakTipi.BukmeSac;
        public double BasamakSacT { get; set; } = 5;        // mm
        public double BasamakBukum { get; set; } = 30;      // mm (büküm yüksekliği)
        public int BasamakBukumSayisi { get; set; } = 2;    // 1: yalnız ön, 2: ön + arka
        public double HazirBasamakAgirligi { get; set; } = 0.40;   // kN/m² (hazır basamak)
        public double BasamakTekilYuk { get; set; } = 0;    // kN (0: kontrol edilmez)
        /// <summary>Basamak ayağı (limon üstü ile basamak arası dikme) profili: kutu, U ya da I profil adı.</summary>
        public string BasamakAyagiProfil { get; set; } = "RH60x40x3";
        /// <summary>true: her basamakta limon başına tek geniş profil (ör. 200x60); false: iki ayak.</summary>
        public bool BasamakAyagiTek { get; set; } = false;
        /// <summary>Basamaklar limonların arasındayken limon üst kenarının basamak burun çizgisinden (sahanlıkta sahanlık yüzeyinden) yüksekliği (mm).</summary>
        public double LimonUstPayi { get; set; } = 50;
        /// <summary>Limonlar arasındaki basamak / sahanlık sacını limon gövdesine bağlayan köşebent.</summary>
        public string BasamakKosebent { get; set; } = "L50x50x5";
        /// <summary>Basamak sacının altına, basamak boyunca kaynaklanan destek (takviye) profili; boş: yok.</summary>
        public string BasamakDestekProfil { get; set; } = "";
        /// <summary>Basamak altında iki destek profili (bükümlerin hemen içinde, iki yanda); işaretsizse tek profil ortada.</summary>
        public bool BasamakDestekCift { get; set; }
        /// <summary>Tek omurga: kama guse kesim yüksekliği h (mm; 0 = profil yüksekliği, en çok profil yüksekliği).</summary>
        public double GuseH { get; set; } = 0;
        /// <summary>Tek omurga: kama guse üst kenar boyu l (mm, yükseltme yüzünden; 0 = basamak ucuna 100 mm kalana kadar, en çok bu).</summary>
        public double GuseL { get; set; } = 0;
        /// <summary>Tek omurga: kama gusenin uç yüksekliği (mm; uç sıfırda bitmez).</summary>
        public double GuseUcH { get; set; } = 50;
        /// <summary>Tek omurga: kama gusenin eğik kesim yüzüne kaynaklanan kapak sacı kalınlığı (mm).</summary>
        public double GuseKapakT { get; set; } = 5;
        /// <summary>Tek omurga: yükseltmenin en kısa (yokuş yukarı) kenarının boyu (mm).</summary>
        public double YukseltmeMin { get; set; } = 50;
        /// <summary>Tek omurga: sahanlıklarda guseli konsol (destek) profillerinin en büyük aralığı (m).</summary>
        public double SahanlikKonsolAraligi { get; set; } = 0.60;
        /// <summary>Merdiven konturundaki 45° eşit kollu pahlar radyuslu köşe (yay) kabul edilir.</summary>
        public bool PahYay { get; set; } = true;
        /// <summary>Limonlar arasındaki basamakta destek profili varsa köşebent kullanılmaz: destek profili uçları ve sac uçları limona kaynaklıdır.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public bool KosebentsizBaglanti => BasamakYeri == BasamakYeri.LimonArasinda && BasamakTipi == BasamakTipi.BukmeSac && !string.IsNullOrWhiteSpace(BasamakDestekProfil) && CelikCati.Profiller.Bul(BasamakDestekProfil) != null;

        // yükler
        /// <summary>Kaplama türü (KaplamaTurleri.Liste); "Elle giriş" dışında kaplama yükü listeden gelir.</summary>
        public string KaplamaTuru { get; set; } = KaplamaTurleri.Elle;
        public double KaplamaYuku { get; set; } = 0.60;     // kN/m² (basamak / sahanlık yatay alanı başına)
        /// <summary>Kaplama kalınlığı (mm, yapıştırıcı / harç dahil). Kotlar bitmiş döşeme kotudur; çelik basamak / sahanlık sacı üstü bu kadar aşağıdadır.</summary>
        public double KaplamaKalinligi { get; set; } = 0;
        /// <summary>Rıht yüzleri de kaplanıyorsa kollarda kaplama yükü (basamak + rıht) / basamak oranında artar.</summary>
        public bool RihtKapli { get; set; } = false;
        public double HareketliYuk { get; set; } = 3.50;    // kN/m² (TS 498: konut 3,5 – diğer 5,0)
        public double KorkulukYuku { get; set; } = 0.30;    // kN/m (kenar limonlarda)
        /// <summary>Yatay eşdeğer deprem yükü katsayısı (ağırlığın oranı). 0: deprem yüklemesi yapılmaz.</summary>
        public double DepremKatsayisi { get; set; } = 0;

        // mesnet kabulleri
        public bool KolonAyagiAnkastre { get; set; } = false;
        public bool MesnetAnkastre { get; set; } = false;
        public double KolonK { get; set; } = 1.0;
        public double SehimOrani { get; set; } = 300;       // L / 300
        public double AgBoyu { get; set; } = 0.25;          // m (çubuk bölme boyu)

        // bağlantı: gömme derinliği beton kalınlığından otomatik; levha ve ankraj düzeni otomatik ya da elle (kolon ve kiriş ayrı)
        public string AnkrajSinifi { get; set; } = "5.6";
        public bool KolonAnkrajOto { get; set; } = true;
        public double KolonLevhaB { get; set; } = 250;      // mm
        public double KolonLevhaL { get; set; } = 250;
        public double KolonLevhaT { get; set; } = 12;
        public double KolonAnkrajCapi { get; set; } = 12;
        public int KolonAnkrajAdet { get; set; } = 4;
        /// <summary>Kolon ayağı ankraj gömme derinliği (mm); 0 = program seçer.</summary>
        public double KolonHef { get; set; } = 0;
        /// <summary>Kiriş / limon uçlarının (betonarme kiriş mesnedi ve döşeme ayağı) levha ve ankrajı.</summary>
        public bool KirisAnkrajOto { get; set; } = true;
        public double KirisLevhaB { get; set; } = 250;      // mm (yatay)
        public double KirisLevhaL { get; set; } = 300;      // mm (düşey)
        public double KirisLevhaT { get; set; } = 12;
        public double KirisAnkrajCapi { get; set; } = 12;
        public int KirisAnkrajAdet { get; set; } = 4;
        /// <summary>Kiriş / limon mesnedi ankraj gömme derinliği (mm); 0 = program seçer.</summary>
        public double KirisHef { get; set; } = 0;
        /// <summary>Kimyasal ankraj harcı sınıfı (KimyasalHarclar.Liste).</summary>
        public string KimyasalHarc { get; set; } = KimyasalHarclar.Liste[1].Ad;
        /// <summary>Kullanılmıyor (eski kayıt uyumu): köşe kaynağı boğaz kalınlığı program tarafından birleşen parçalara göre en büyük alınır.</summary>
        public double KaynakA { get; set; } = 4;
        public double DosemeKalinligi { get; set; } = 150;  // mm
        /// <summary>Döşemedeki ayakların en yakın döşeme kenarına uzaklığı (mm). 0: kenardan uzak (kenar etkisi yok).</summary>
        public double KenarMesafesi { get; set; } = 0;

        /// <summary>Eleman bazında elle ayarlar: anahtar eleman adı (K1 kiriş, S1 kolon ve ayağı, M1 / A1 mesnet). Boş alan = program seçer.</summary>
        public Dictionary<string, ElemanAyar> Elle { get; set; } = new();
        /// <summary>Eleman adının elle ayarı (yoksa null).</summary>
        public ElemanAyar ElleAyar(string ad) => ad != null && Elle != null && Elle.TryGetValue(ad, out var e) && !e.Bos ? e : null;

        public MerdivenGirdi Kopya()
        {
            var g = (MerdivenGirdi)MemberwiseClone();
            g.Elle = (Elle ?? new()).ToDictionary(k => k.Key, k => k.Value.Kopya());
            return g;
        }
    }
}
