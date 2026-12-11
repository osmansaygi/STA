namespace CelikPrefabrik
{
    /// <summary>Form alanı tanımı: kategori, etiket, açıklama, seçenekler (açılır liste), birim.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class AlanAttribute : Attribute
    {
        public string Grup, Etiket, Aciklama, Birim; public string[] Secenek; public bool Serbest;
        public AlanAttribute(string grup, string etiket) { Grup = grup; Etiket = etiket; }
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

    /// <summary>Formdan girilen tüm veriler. Uzunluklar m (aksi yazılmadıkça), kesit ölçüleri mm, yükler kN/m². "0 / boş = çizimden / otomatik".</summary>
    public sealed class PrefabrikGirdi
    {
        public string DwgYolu { get; set; } = "";
        public string TemelYolu { get; set; } = "";
        [Alan("Proje", "Proje adı")] public string ProjeAdi { get; set; } = "";
        [Alan("Proje", "Yapı adı")] public string YapiAdi { get; set; } = "TEK KATLI HAFİF ÇELİK YAPI";
        [Alan("Proje", "Yapı sahibi")] public string YapiSahibi { get; set; } = "";
        [Alan("Proje", "İl")] public string Il { get; set; } = "KONYA";
        [Alan("Proje", "İlçe")] public string Ilce { get; set; } = "SELÇUKLU";
        [Alan("Proje", "Mahalle")] public string Mahalle { get; set; } = "";
        [Alan("Proje", "Ada")] public string Ada { get; set; } = "";
        [Alan("Proje", "Parsel")] public string Parsel { get; set; } = "";
        [Alan("Proje", "Blok")] public string Blok { get; set; } = "";
        [Alan("Proje", "Hazırlayan")] public string Hazirlayan { get; set; } = "BEYKENT MÜHENDİSLİK";
        [Alan("Proje", "Hazırlayan mühendis")] public string HazirlayanMuhendis { get; set; } = "";

        // ---------------------------------------------------------------- mimari okuma
        [Alan("Mimari okuma", "Duvar katmanı (ad parçası)", Aciklama = "Mimaride duvarların çizildiği katman adının bir parçası (büyük / küçük harf ayrımı yok). Boş = \"duvar\".")] public string DuvarKatmani { get; set; } = "duvar";
        [Alan("Mimari okuma", "Plan no (birden çok plan varsa)", Aciklama = "0 = en büyük plan kümesi.")] public int PlanNo { get; set; }
        /// <summary>Kaplama payı kaldırıldı: dikme gövdesi her zaman duvar kalınlığına eşittir (100 mm duvar → C100, 140 → C140, 80 → C80); kaplama duvar kalınlığının dışındadır. Eski girdi dosyalarındaki değer yok sayılır.</summary>
        public double DisPay { get => 0; set { } }
        /// <summary>Kaplama payı kaldırıldı (bkz. DisPay).</summary>
        public double IcPay { get => 0; set { } }
        [Alan("Mimari okuma", "Duvar (panel) yüksekliği", Birim = "m", Aciklama = "Alt ray altından üst ray üstüne.")] public double DuvarYukseklik { get; set; } = 3.00;
        [Alan("Mimari okuma", "Pencere üst kotu (döşemeden)", Birim = "m", Aciklama = "Pencere denizliği = üst kot − mimarideki pencere yüksekliği.")] public double PencereUst { get; set; } = 2.20;
        [Alan("Mimari okuma", "Kapı yüksekliği (yazı yoksa)", Birim = "m")] public double KapiYukseklik { get; set; } = 2.10;
        [Alan("Mimari okuma", "Pencere yüksekliği (yazı yoksa)", Birim = "m")] public double PencereYukseklik { get; set; } = 1.50;
        [Alan("Mimari okuma", "Doğrama montaj payı (her kenarda)", Birim = "mm", Aciklama = "Çelik kaba boşluk = doğrama ölçüsü + 2 × pay.")] public double BoslukPay { get; set; } = 10;

        // ---------------------------------------------------------------- çatı
        [Alan("Çatı", "Çatı tipi", Secenek = new[] { "Kırma çatı", "Beşik çatı" })] public string CatiTipi { get; set; } = "Kırma çatı";
        [Alan("Çatı", "Eğim, saçak ve markizi mimari çatı planından al", Aciklama = "Mimaride çatı planı (EĞİM: %… yazılı) bulunursa eğim, saçak çıkması ve markiz oradan alınır; kapatılırsa aşağıdaki değerler kullanılır, markiz çizilmez.")] public bool CatiMimariden { get; set; } = true;
        [Alan("Çatı", "Çatı eğimi", Birim = "%")] public double Egim { get; set; } = 33;
        [Alan("Çatı", "Saçak çıkması (duvar dış yüzünden)", Birim = "m")] public double Sacak { get; set; } = 0.50;
        [Alan("Çatı", "Makas aralığı (en çok)", Birim = "m", Aciklama = "Dikme modülünün katı olarak düzenlenir; makaslar dikme hizasına oturur.")] public double MakasAralik { get; set; } = 1.20;
        [Alan("Çatı", "Aşık aralığı (eğimli yönde, sabit)", Birim = "m", Aciklama = "Aşıklar saçak ucundan başlayıp çatı eğimi boyunca bu aralıkla dizilir; mahyadaki son aralık kalan kadardır. Hesap aralığı değiştirmez, gerekirse aşık kesitini büyütür.")] public double AsikAralik { get; set; } = 0.61;
        [Alan("Çatı", "Tavan aşığı aralığı (sabit)", Birim = "m", Aciklama = "Makas alt başlıkları arasına, tavan kotunda konan tavan aşıklarının aralığı; duvar yüzünden başlayıp bu aralıkla dizilir, son aralık kalan kadardır. Tavan kaplaması bunlara ve alt başlıklara vidalanır. 0: tavan aşığı konmaz.")] public double TavanAsikAralik { get; set; } = 0.61;
        [Alan("Çatı", "Makas doğrultusu", Secenek = new[] { "Otomatik (kısa açıklık)", "X doğrultusunda açıklık", "Y doğrultusunda açıklık" })] public string MakasYonu { get; set; } = "Otomatik (kısa açıklık)";

        // ---------------------------------------------------------------- kesitler
        [Alan("Kesitler", "Sac (galvanizli)", Secenek = new[] { "S280GD+Z275", "S320GD+Z275", "S350GD+Z275" })] public string Celik { get; set; } = "S350GD+Z275";
        [Alan("Kesitler", "Dikme modülü", Birim = "mm", Secenek = new[] { "400", "600" })] public string Modul { get; set; } = "600";
        [Alan("Kesitler", "Dış duvar dikme kalınlığı", Birim = "mm", Secenek = new[] { "1.0", "1.2", "1.5", "2.0", "2.5", "3.0" }, Aciklama = "Gövde yüksekliği duvar kalınlığından otomatik seçilir (en büyük sığan standart C).")] public string DisT { get; set; } = "1.5";
        [Alan("Kesitler", "İç duvar dikme kalınlığı", Birim = "mm", Secenek = new[] { "1.0", "1.2", "1.5", "2.0", "2.5", "3.0" })] public string IcT { get; set; } = "1.2";
        [Alan("Kesitler", "Çapraz gözü uç dikmesi kalınlığı", Birim = "mm", Secenek = new[] { "Duvarla aynı", "1.0", "1.2", "1.5", "2.0", "2.5", "3.0" }, Aciklama = "Kafes çapraz gözünün çift uç dikmeleri (devrilme basıncı + düğüm dışmerkezliği, hold-down vidaları) duvar dikmesinden kalın olabilir; gövde duvarla aynı, yalnız sac kalınlığı. Duvar dikmesinden ince alınmaz.")] public string UcT { get; set; } = "Duvarla aynı";
        [Alan("Kesitler", "Dış duvar dikme profili (boş = otomatik)", Serbest = true, Aciklama = "Ör. C140x70x16x1.5 (Hekim Profil kataloğu). Boş bırakılırsa duvar kalınlığına sığan en büyük gövde seçilir.")] public string DisDikme { get; set; } = "";
        [Alan("Kesitler", "İç duvar dikme profili (boş = otomatik)", Serbest = true)] public string IcDikme { get; set; } = "";
        [Alan("Kesitler", "Makas başlık profili", Serbest = true)] public string MakasBaslik { get; set; } = "C100x50x15x1.5";
        [Alan("Kesitler", "Makas örgü profili", Serbest = true)] public string MakasOrgu { get; set; } = "C100x50x15x1.2";
        [Alan("Kesitler", "Tavan aşığı profili (alt başlıklar arasında)", Serbest = true)] public string TavanAsik { get; set; } = "C60x50x12x1";
        [Alan("Kesitler", "Aşık profili (makas aralarında)", Serbest = true, Aciklama = "Makaslar arasına, üst başlık hizasında köşebentle bağlanan aşık. C profil (ör. C100x60x15x1) ya da şapka Ω (OM yükseklik × üst başlık × alt kanat × kalınlık).")] public string Asik { get; set; } = "C100x60x15x1";
        [Alan("Kesitler", "Çapraz türü", Secenek = new[] { "Kafes çapraz (C profil, zigzag)", "X şerit çapraz" }, Aciklama = "Kafes çapraz: iki uç dikmesi arasında zigzag C örgülü dar göz (uygulamada yaygın). X şerit: geniş gözde çapraz iki şerit. Çaprazlar yalnız hesabın gerektirdiği kadar göze konur.")] public string CaprazTuru { get; set; } = "Kafes çapraz (C profil, zigzag)";
        [Alan("Kesitler", "Çapraz şerit genişliği (X şeritte)", Birim = "mm")] public double SeritGen { get; set; } = 80;
        [Alan("Kesitler", "Çapraz şerit kalınlığı (X şeritte)", Birim = "mm")] public double SeritT { get; set; } = 1.2;
        [Alan("Kesitler", "Vida", Secenek = new[] { "No.8 (4,2 mm)", "No.10 (4,8 mm)", "No.12 (5,5 mm)", "1/4\" (6,3 mm)" })] public string Vida { get; set; } = "No.10 (4,8 mm)";
        [Alan("Kesitler", "Panel boyu (en çok)", Birim = "m", Aciklama = "Taşıma / montaj için panel bölme boyu.")] public double PanelBoy { get; set; } = 3.60;
        [Alan("Kesitler", "Yatay kuşak aralığı (en çok)", Birim = "m", Aciklama = "Dikmelerin zayıf eksen ve burulma tutulması.")] public double KusakAralik { get; set; } = 1.20;
        [Alan("Kesitler", "İç duvarlarda da çapraz", Aciklama = "Dış duvarlardaki gözler yetmezse temel hatılı üstündeki iç duvarlara da çapraz gözü konur.")] public bool IcCapraz { get; set; } = true;

        // ---------------------------------------------------------------- yükler
        [Alan("Yükler", "Çatı kaplaması")] public string CatiKaplama { get; set; } = Kaplamalar.Cati[0].Ad;
        [Alan("Yükler", "Tavan")] public string Tavan { get; set; } = Kaplamalar.Tavan[0].Ad;
        [Alan("Yükler", "Dış duvar kaplaması")] public string DisKaplama { get; set; } = Kaplamalar.DisDuvar[0].Ad;
        [Alan("Yükler", "İç duvar kaplaması")] public string IcKaplama { get; set; } = Kaplamalar.IcDuvar[0].Ad;
        [Alan("Yükler", "İlave çatı sabit yükü (tesisat, GES vb.)", Birim = "kN/m²")] public double IlaveSabit { get; set; } = 0.10;
        [Alan("Yükler", "Çatı bakım (hareketli) yükü", Birim = "kN/m²", Aciklama = "Kar ile birlikte alınmaz.")] public double CatiHareketli { get; set; } = 0.60;
        [Alan("Yükler", "Rakım", Birim = "m")] public double Rakim { get; set; } = 1050;
        [Alan("Yükler", "Kar bölgesi (TS 498:2021)", Secenek = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9" })] public string KarBolgesi { get; set; } = "7";
        [Alan("Yükler", "İlave buz yükü", Birim = "kN/m²", Aciklama = "Hafif Çelik Yönetmeliği: rakımı 400 m'den yüksek yerlerde kar yüküne ek buz yükü dikkate alınır. Değer idarece / mühendisçe belirlenir.")] public double BuzYuku { get; set; } = 0.0;
        [Alan("Yükler", "Temel rüzgâr hızı vb,0", Birim = "m/s")] public double RuzgarHizi { get; set; } = 28;
        [Alan("Yükler", "Arazi kategorisi", Secenek = new[] { "0", "I", "II", "III", "IV" })] public string Arazi { get; set; } = "III";
        [Alan("Yükler", "Kısa periyot tasarım spektral ivmesi SDS", Aciklama = "0 = temel altlığının antetinden.")] public double Sds { get; set; }
        [Alan("Yükler", "1 s periyot tasarım spektral ivmesi SD1", Aciklama = "0 = temel altlığının antetinden.")] public double Sd1 { get; set; }
        [Alan("Yükler", "Bina önem katsayısı I")] public double Ie { get; set; } = 1.0;
        [Alan("Yükler", "Taşıyıcı sistem davranış katsayısı R", Aciklama = "Çaprazlı (şeritli) hafif çelik panel, sınırlı süneklik: R = 3.")] public double R { get; set; } = 3;
        [Alan("Yükler", "Dayanım fazlalığı katsayısı D", Aciklama = "Çapraz bağlantıları, uç dikmeleri ve ankrajlar D ile büyütülmüş deprem kuvvetine göre kontrol edilir.")] public double D { get; set; } = 2;

        // ---------------------------------------------------------------- temel ve ankraj
        [Alan("Temel ve ankraj", "Temel hatılı genişliği", Birim = "cm", Aciklama = "0 = temel altlığından.")] public double HatilGen { get; set; }
        [Alan("Temel ve ankraj", "Temel betonu", Secenek = new[] { "Altlıktan", "C20", "C25", "C30", "C35", "C40" })] public string Beton { get; set; } = "Altlıktan";
        [Alan("Temel ve ankraj", "Ankraj türü", Secenek = new[] { "Kimyasal ankraj (dişli saplama)", "Mekanik (genişleyen) dübel" })] public string AnkrajTuru { get; set; } = "Kimyasal ankraj (dişli saplama)";
        [Alan("Temel ve ankraj", "Kimyasal harç")] public string KimyasalHarc { get; set; } = KimyasalHarclar.Liste[1].Ad;
        [Alan("Temel ve ankraj", "Ankraj çapı", Birim = "mm", Secenek = new[] { "10", "12", "16", "20" })] public string AnkrajCap { get; set; } = "12";
        [Alan("Temel ve ankraj", "Ankraj saplaması sınıfı", Secenek = new[] { "5.8", "8.8" })] public string AnkrajSinifi { get; set; } = "8.8";
        [Alan("Temel ve ankraj", "Gömme derinliği hef", Birim = "mm")] public double Hef { get; set; } = 110;
        [Alan("Temel ve ankraj", "Kayma ankrajı aralığı (en çok)", Birim = "m")] public double AnkrajAralik { get; set; } = 1.20;
        [Alan("Temel ve ankraj", "Çekme ankrajı (hold-down) çapı", Birim = "mm", Secenek = new[] { "12", "16", "20", "24" })] public string HoldDownCap { get; set; } = "20";
        [Alan("Temel ve ankraj", "Çekme ankrajı gömme derinliği", Birim = "mm")] public double HoldDownHef { get; set; } = 330;

        // ---------------------------------------------------------------- kullanılabilirlik
        [Alan("Kullanılabilirlik", "Duvar dikmesi sehim sınırı H /", Aciklama = "Kırılgan kaplamada (alçı levha, sıva) 300.")] public double DikmeSehim { get; set; } = 300;
        [Alan("Kullanılabilirlik", "Makas sehim sınırı L /")] public double MakasSehim { get; set; } = 250;
        [Alan("Kullanılabilirlik", "Lento sehim sınırı L /")] public double LentoSehim { get; set; } = 300;
        [Alan("Kullanılabilirlik", "Kat ötelemesi sınırı H /")] public double Otelenme { get; set; } = 300;

        public bool KafesCapraz => CaprazTuru == null || CaprazTuru.StartsWith("Kafes");
        public bool Kirma => CatiTipi == null || CatiTipi.StartsWith("Kırma");
        public bool Kimyasal => AnkrajTuru == null || AnkrajTuru.StartsWith("Kimyasal");
        public int KarBolgesiNo => int.TryParse(KarBolgesi, out var b) ? Math.Clamp(b, 1, 9) : 7;
        public double ModulMm => double.TryParse(Modul, out var m) && m > 100 ? m : 600;
        public static double Sayi(string s, double yedek) => double.TryParse((s ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : yedek;
        public PrefabrikGirdi Kopya() => (PrefabrikGirdi)MemberwiseClone();
    }
}
