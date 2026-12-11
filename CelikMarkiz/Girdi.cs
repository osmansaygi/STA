namespace CelikMarkiz
{
    /// <summary>Form alanı tanımı: kategori, etiket, açıklama, seçenekler (açılır liste), birim.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class AlanAttribute : Attribute
    {
        public string Grup, Etiket, Aciklama, Birim; public string[] Secenek; public bool Serbest;
        public AlanAttribute(string grup, string etiket) { Grup = grup; Etiket = etiket; }
    }

    /// <summary>Markiz kaplaması: ad, birim ağırlık (kN/m²), kalınlık (mm).</summary>
    public static class Kaplamalar
    {
        public static readonly (string Ad, double Yuk, double Kalinlik)[] Liste =
        {
            ("Lamine temperli cam 6+6 mm", 0.32, 13),
            ("Lamine temperli cam 8+8 mm", 0.42, 17),
            ("Lamine temperli cam 10+10 mm", 0.52, 21),
            ("Lamine temperli cam 12+12 mm", 0.62, 25),
            ("Kompozit panel 4 mm", 0.08, 4),
            ("Alüminyum sandviç / petek panel 25 mm", 0.15, 25),
            ("Polikarbonat 16 mm", 0.03, 16),
        };
        public static (string Ad, double Yuk, double Kalinlik) Bul(string ad) { foreach (var k in Liste) if (k.Ad == ad) return k; return Liste[2]; }
        public static string[] Adlar => Liste.Select(k => k.Ad).ToArray();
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

    public enum GergiTuru { Boru, Cubuk }

    /// <summary>
    /// Formdan girilen tüm veriler. Uzunluklar m, kesit ölçüleri mm, yükler kN/m². Geometri alanlarında 0 (ya da boş) = altlıktan okunan değer.
    /// Koordinatlar: x açıklık boyunca sol kolon yüzünden; y kolon dış yüzünden dışarı (markiz yönü) pozitif; z kot (±0,00 = 0).
    /// </summary>
    public sealed class MarkizGirdi
    {
        // ---------------------------------------------------------------- proje
        public string DwgYolu { get; set; } = "";
        [Alan("Proje", "Proje adı")] public string ProjeAdi { get; set; } = "";
        [Alan("Proje", "Eleman adı")] public string MarkizAdi { get; set; } = "BİNA GİRİŞİ ÇELİK MARKİZ VE CEPHE KİRİŞLERİ";
        [Alan("Proje", "Yapı sahibi")] public string YapiSahibi { get; set; } = "";
        [Alan("Proje", "İl")] public string Il { get; set; } = "KONYA";
        [Alan("Proje", "İlçe")] public string Ilce { get; set; } = "SELÇUKLU";
        [Alan("Proje", "Ada")] public string Ada { get; set; } = "";
        [Alan("Proje", "Parsel")] public string Parsel { get; set; } = "";
        [Alan("Proje", "Blok")] public string Blok { get; set; } = "";
        [Alan("Proje", "Hazırlayan")] public string Hazirlayan { get; set; } = "BEYKENT MÜHENDİSLİK";
        [Alan("Proje", "Hazırlayan mühendis")] public string HazirlayanMuhendis { get; set; } = "";

        // ---------------------------------------------------------------- geometri (0 = altlıktan)
        [Alan("Geometri (0 = çizimden)", "Kolonlar arası net açıklık", Birim = "m")] public double Aciklik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kolon genişliği (cepheye dik)", Birim = "m")] public double KolonDerinlik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Alt kiriş alt kotu", Birim = "m")] public double AltKirisKot { get; set; }
        [Alan("Geometri (0 = çizimden)", "Üst kiriş alt kotu", Birim = "m")] public double UstKirisKot { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kiriş zarfı yüksekliği (çizimden)", Birim = "m")] public double KirisYukseklik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kiriş zarfı genişliği (çizimden)", Birim = "m")] public double KirisGenislik { get; set; }
        [Alan("Geometri (0 = çizimden)", "Kiriş ön yüzü – kolon dış yüzü", Birim = "m", Aciklama = "Pozitif: kiriş ön yüzü kolon dış yüzünün dışında; negatif: içeride.")] public double KirisOnYuz { get; set; } = double.NaN;
        [Alan("Geometri (0 = çizimden)", "Konsol sayısı", Aciklama = "0 = mimari plandaki konsol (saçak profili) yerleri.")] public int KonsolAdet { get; set; }
        [Alan("Geometri (0 = çizimden)", "Konsol aralığı", Birim = "m")] public double KonsolAralik { get; set; }
        [Alan("Geometri (0 = çizimden)", "İlk konsol – sol kolon yüzü", Birim = "m")] public double KonsolIlk { get; set; }
        [Alan("Geometri (0 = çizimden)", "Konsol boyu (kiriş ön yüzünden)", Birim = "m")] public double KonsolBoy { get; set; }
        [Alan("Geometri (0 = çizimden)", "Konsol üst kotu", Birim = "m")] public double KonsolUstKot { get; set; }
        [Alan("Geometri (0 = çizimden)", "Gergi konsol bağlantısı (kiriş yüzünden)", Birim = "m")] public double GergiKonsolMesafe { get; set; }
        [Alan("Geometri (0 = çizimden)", "Gergi üst bağlantı kotu", Birim = "m")] public double GergiUstKot { get; set; }
        [Alan("Geometri (0 = çizimden)", "Cam taşıyıcı aşık sayısı")] public int AsikAdet { get; set; }
        [Alan("Geometri (0 = çizimden)", "Cam kaplama x başı / sonu taşması", Birim = "m", Aciklama = "Camın kolon yüzlerini geçen (+) ya da yüzlerden içeride kalan (−) kısmı; NaN = çizimden.")] public double CamTasma { get; set; } = double.NaN;
        [Alan("Geometri (0 = çizimden)", "Cephe üst mesnet kotu", Birim = "m")] public double CepheUstKot { get; set; }

        // ---------------------------------------------------------------- kesitler
        [Alan("Kesitler", "Kiriş tipi", Secenek = new[] { "2U kutu (iki UPN kaynaklı)", "HEB", "HEA", "Örme kiriş (4 başlıklı kafes)" })] public string KirisTipiAd { get; set; } = "HEB";
        [Alan("Kesitler", "HE profil yerleşimi", Secenek = new[] { "Gövde düşey", "Gövde yatay" }, Aciklama = "Gövde yatay: ör. HEA500 kesiti 300 yüksek × 490 geniş olur; düşey yük zayıf eksende taşınır.")] public string KirisYonu { get; set; } = "Gövde yatay";
        [Alan("Kesitler", "Alt kiriş profili (2U / HE)", Serbest = true)] public string AltKiris { get; set; } = "HEB260";
        [Alan("Kesitler", "Üst kiriş profili (2U / HE)", Serbest = true)] public string UstKiris { get; set; } = "HEB450";
        [Alan("Kesitler", "Üst kiriş kapak levhası", Birim = "mm", Aciklama = "Gövde yatay HE: üst ve alt açık yüzler başlıklar arasına kaynaklı iki levhayla kapatılır (kapalı kutu, burulma ve düşey rijitlik). 0 = yok.")] public double UstKapakT { get; set; } = 12;
        [Alan("Kesitler", "Alt kiriş kapak levhası", Birim = "mm", Aciklama = "0 = yok.")] public double AltKapakT { get; set; }
        [Alan("Kesitler", "Kiriş yanal destek aralığı", Birim = "m", Aciklama = "Yanal burulmalı burkulma boyu; 0 = açıklığın tamamı (tutucu).")] public double YanalDestek { get; set; }
        [Alan("Kesitler", "Örme: alt kiriş başlık profili", Serbest = true)] public string AltBaslik { get; set; } = "R80x5";
        [Alan("Kesitler", "Örme: alt kiriş örgü profili", Serbest = true, Aciklama = "Dikme, diyagonal ve enine bağlantılar.")] public string AltOrgu { get; set; } = "R40x4";
        [Alan("Kesitler", "Örme: üst kiriş başlık profili", Serbest = true)] public string UstBaslik { get; set; } = "R120x6";
        [Alan("Kesitler", "Örme: üst kiriş örgü profili", Serbest = true)] public string UstOrgu { get; set; } = "R70x2.5";
        [Alan("Kesitler", "Örme: en büyük örgü gözü", Birim = "m", Aciklama = "Konsol noktaları arası bu değeri aşmayacak eşit gözlere bölünür.")] public double GozMax { get; set; } = 0.55;
        [Alan("Kesitler", "Konsol başlık genişliği", Birim = "mm")] public double KonsolB { get; set; } = 120;
        [Alan("Kesitler", "Konsol başlık kalınlığı", Birim = "mm")] public double KonsolTf { get; set; } = 8;
        [Alan("Kesitler", "Konsol gövde kalınlığı", Birim = "mm")] public double KonsolTw { get; set; } = 6;
        [Alan("Kesitler", "Konsol kök yüksekliği", Birim = "mm", Aciklama = "0 = çizimden.")] public double KonsolKokH { get; set; }
        [Alan("Kesitler", "Konsol uç yüksekliği", Birim = "mm", Aciklama = "0 = çizimden.")] public double KonsolUcH { get; set; }
        [Alan("Kesitler", "Konsol gövde boşluk çapı", Birim = "mm", Aciklama = "Hafifletme delikleri; 0 = delik yok, NaN = çizimden.")] public double KonsolDelik { get; set; } = double.NaN;
        [Alan("Kesitler", "Gergi türü", Secenek = new[] { "Boru (çekme + basınç)", "Çubuk (yalnız çekme)" })] public string GergiTuruAd { get; set; } = "Boru (çekme + basınç)";
        [Alan("Kesitler", "Gergi borusu", Serbest = true, Aciklama = "Ör. Ø60.3x4")] public string GergiBoru { get; set; } = "Ø76.1x3.2";
        [Alan("Kesitler", "Gergi çubuğu çapı", Birim = "mm", Secenek = new[] { "16", "20", "24", "27", "30", "36" })] public string GergiCubukCap { get; set; } = "20";
        [Alan("Kesitler", "Cam taşıyıcı aşık profili", Serbest = true)] public string AsikProfil { get; set; } = "R120x8";
        [Alan("Kesitler", "Yatay çapraz (uç bölmelerde X, aşık düzleminde)", Aciklama = "Konsolların yanal tutulması ve x yönü deprem / rüzgâr; yalnız çekme çubuğu.")] public bool YatayCapraz { get; set; } = true;
        [Alan("Kesitler", "Yatay çapraz çubuğu çapı", Birim = "mm", Secenek = new[] { "12", "16", "20", "24", "27", "30" })] public string CaprazCap { get; set; } = "24";
        [Alan("Kesitler", "Yapı çeliği", Secenek = new[] { "S235", "S275", "S355" })] public string Celik { get; set; } = "S235";

        // ---------------------------------------------------------------- yükler
        [Alan("Yükler", "Markiz kaplaması")] public string Kaplama { get; set; } = "Lamine temperli cam 10+10 mm";
        [Alan("Yükler", "İlave sabit yük (profil, conta, aydınlatma)", Birim = "kN/m²")] public double IlaveSabit { get; set; } = 0.10;
        [Alan("Yükler", "Rakım", Birim = "m")] public double Rakim { get; set; } = 1044;
        [Alan("Yükler", "Kar bölgesi (TS 498:2021)", Secenek = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9" })] public string KarBolgesi { get; set; } = "7";
        [Alan("Yükler", "Kar birikmesi (bina cephesine bitişik)", Aciklama = "TS EN 1991-1-3 5.3.6: üst yapıdan rüzgârla biriken kar.")] public bool KarBirikmesi { get; set; } = true;
        [Alan("Yükler", "Üst çatı genişliği b1", Birim = "m", Aciklama = "Markizin bitiştiği yüksek yapının çatı genişliği (birikme hesabı).")] public double UstCatiGenislik { get; set; } = 15;
        [Alan("Yükler", "Bakım (çatı hareketli) yükü", Birim = "kN/m²")] public double BakimYuku { get; set; } = 0.75;
        [Alan("Yükler", "Kar saçağı (ön kenar, rakım > 800 m)", Aciklama = "TS EN 1991-1-3 6.3: se = k·s²/γ.")] public bool KarSacagi { get; set; } = true;
        [Alan("Yükler", "Rüzgâr yöntemi", Secenek = new[] { "TS EN 1991-1-4", "TS 498 (q tablosu)" })] public string RuzgarYontemi { get; set; } = "TS EN 1991-1-4";
        [Alan("Yükler", "Temel rüzgâr hızı vb,0", Birim = "m/s")] public double RuzgarHizi { get; set; } = 28;
        [Alan("Yükler", "Arazi kategorisi", Secenek = new[] { "0", "I", "II", "III", "IV" })] public string Arazi { get; set; } = "III";
        [Alan("Yükler", "Markiz altı engellilik φ (emme)", Aciklama = "TS EN 1991-1-4 Tablo 7.6: 0 = altı boş, 1 = altı tamamen tıkalı (cepheye bitişik markiz).")] public double Engellilik { get; set; } = 1.0;
        [Alan("Yükler", "Cephe dış basınç katsayısı cpe (+)", Aciklama = "Rüzgâr alan yüz, D bölgesi.")] public double CpeBasinc { get; set; } = 0.8;
        [Alan("Yükler", "Cephe dış emme katsayısı cpe (−)", Aciklama = "A bölgesi (köşeye yakın, tutucu).")] public double CpeEmme { get; set; } = -1.2;
        [Alan("Yükler", "İç basınç katsayısı cpi (+ / −)", Aciklama = "+0,2 / −0,3 (TS EN 1991-1-4 7.2.9).")] public double Cpi { get; set; } = 0.2;
        [Alan("Yükler", "Cephe ağırlığı (yalnız deprem kütlesi)", Birim = "kN/m²")] public double CepheAgirlik { get; set; } = 0.60;
        [Alan("Yükler", "Cephe dikmeleri ±0,00'da mesnetli")] public bool CepheAltMesnet { get; set; } = true;
        [Alan("Yükler", "Cephe dikmeleri üst kotta mesnetli")] public bool CepheUstMesnet { get; set; } = true;
        [Alan("Yükler", "Yatay deprem katsayısı", Aciklama = "Eşdeğer yatay yük = katsayı × ağırlık (TBDY 2018 Bölüm 16, mimari eleman).")] public double DepremYatay { get; set; } = 0.50;
        [Alan("Yükler", "Düşey deprem katsayısı", Aciklama = "Konsol markiz için düşey deprem (± ağırlığın katı).")] public double DepremDusey { get; set; } = 0.30;

        // ---------------------------------------------------------------- kullanılabilirlik
        [Alan("Kullanılabilirlik", "Örme kiriş sehim sınırı L /")] public double KirisSehim { get; set; } = 300;
        [Alan("Kullanılabilirlik", "Konsol uç sehim sınırı Lk /", Aciklama = "Konsolda 2·Lk/300 = Lk/150.")] public double KonsolSehim { get; set; } = 150;
        [Alan("Kullanılabilirlik", "Markiz ucu toplam sehim sınırı Lk /", Aciklama = "Kiriş sehimleri ve dönmeleri dahil, servis yükünde markiz ucunun toplam çökmesi (görünüş, cam).")] public double UcSehim { get; set; } = 75;
        [Alan("Kullanılabilirlik", "Aşık sehim sınırı L /")] public double AsikSehim { get; set; } = 200;

        // ---------------------------------------------------------------- bağlantı / mesnet
        [Alan("Bağlantı ve ankraj", "Kolon betonu", Secenek = new[] { "C20", "C25", "C30", "C35", "C40" })] public string Beton { get; set; } = "C25";
        [Alan("Bağlantı ve ankraj", "Ankraj saplaması sınıfı", Secenek = new[] { "4.6", "5.6", "8.8" })] public string AnkrajSinifi { get; set; } = "5.6";
        [Alan("Bağlantı ve ankraj", "Kimyasal harç")] public string KimyasalHarc { get; set; } = KimyasalHarclar.Liste[0].Ad;
        [Alan("Bağlantı ve ankraj", "Ankraj düzeni otomatik")] public bool AnkrajOto { get; set; } = true;
        [Alan("Bağlantı ve ankraj", "Ankraj çapı (elle)", Birim = "mm", Secenek = new[] { "12", "16", "20", "24" })] public string AnkrajCap { get; set; } = "16";
        [Alan("Bağlantı ve ankraj", "Ankraj sıra sayısı (düşeyde, elle)", Secenek = new[] { "2", "3", "4" })] public string AnkrajSira { get; set; } = "2";
        [Alan("Bağlantı ve ankraj", "Mesnet levhası kalınlığı (elle)", Birim = "mm")] public double LevhaT { get; set; } = 15;
        [Alan("Bağlantı ve ankraj", "Gömme derinliği hef", Birim = "mm", Aciklama = "0 = program seçer.")] public double Hef { get; set; }
        [Alan("Bağlantı ve ankraj", "Konsol kökü", Secenek = new[] { "Mafsallı (çift köşebent + bulon, konsolu gergi taşır)", "Ankastre (kaynaklı alın levhası)" }, Aciklama = "Çubuk gergide (yalnız çekme) emme durumu için konsol kökü otomatik ankastre yapılır.")] public string KonsolKoku { get; set; } = "Mafsallı (çift köşebent + bulon, konsolu gergi taşır)";
        [Alan("Bağlantı ve ankraj", "Konsol bağlantı bulonu", Secenek = new[] { "M12", "M16", "M20", "M24" })] public string KonsolBulon { get; set; } = "M16";
        [Alan("Bağlantı ve ankraj", "Konsol bağlantı köşebendi (çift)", Secenek = new[] { "L60x6", "L70x7", "L80x8", "L90x9", "L100x10", "L120x12" })] public string KonsolKosebent { get; set; } = "L90x9";
        [Alan("Bağlantı ve ankraj", "Köşebent uç berkitmesi", Aciklama = "Konsolda çekme varsa köşebent uçlarına üçgen berkitme levhası (gerekirse program kendisi ekler).")] public bool KonsolKosBerkitme { get; set; }
        [Alan("Bağlantı ve ankraj", "Bulon sınıfı", Secenek = new[] { "8.8", "10.9" })] public string BulonSinifi { get; set; } = "8.8";
        [Alan("Bağlantı ve ankraj", "Konsol alın levhası kalınlığı", Birim = "mm")] public double KonsolLevhaT { get; set; } = 15;
        [Alan("Bağlantı ve ankraj", "Gergi pimi (bulon)", Secenek = new[] { "M16", "M20", "M24", "M27" })] public string GergiPim { get; set; } = "M24";
        [Alan("Bağlantı ve ankraj", "Gergi uç birleşimi", Secenek = new[] { "Pimli (damla kulak + çatal başlık)", "Kaynaklı levha (yarık boru)" }, Aciklama = "Pimli: mesnette tek kulak, boru ucunda kapak + iki çatal levhası, kubbe somunlu pim; kenar berkitmesi yok.")] public string GergiUcTipi { get; set; } = "Pimli (damla kulak + çatal başlık)";
        [Alan("Bağlantı ve ankraj", "Gergi kulak levhası kalınlığı", Birim = "mm")] public double KulakT { get; set; } = 15;
        [Alan("Bağlantı ve ankraj", "Çatal levhası kalınlığı", Birim = "mm")] public double CatalT { get; set; } = 8;
        [Alan("Bağlantı ve ankraj", "Gergi uç kapak levhası kalınlığı", Birim = "mm")] public double GergiKapakT { get; set; } = 20;
        [Alan("Bağlantı ve ankraj", "Kiriş mesnet yan levhası kalınlığı", Birim = "mm", Aciklama = "Kolon yüzündeki mesnet levhasına kaynaklı iki yan levha; kiriş bunlara bulonlanır (sağ uçta uzun delik).")] public double MesnetYanT { get; set; } = 25;
        [Alan("Bağlantı ve ankraj", "Kiriş mesnet bulonu", Secenek = new[] { "M16", "M20", "M24", "M27" })] public string MesnetBulon { get; set; } = "M20";

        public KirisTipi Tip => KirisTipiAd switch { var s when s != null && s.StartsWith("2U") => KirisTipi.Kutu2U, "HEA" => KirisTipi.HEA, "HEB" => KirisTipi.HEB, _ => KirisTipi.Orme };
        public bool Orme => Tip == KirisTipi.Orme;
        public bool GergiPimli => Gergi == GergiTuru.Boru && (GergiUcTipi == null || GergiUcTipi.StartsWith("Pimli"));
        public bool KonsolMafsal => KonsolKoku != null && KonsolKoku.StartsWith("Mafsal") && Gergi == GergiTuru.Boru;
        public bool HeYatay => KirisYonu != null && KirisYonu.EndsWith("yatay");
        public GergiTuru Gergi => GergiTuruAd != null && GergiTuruAd.StartsWith("Çubuk") ? GergiTuru.Cubuk : GergiTuru.Boru;
        public bool RuzgarTS498 => RuzgarYontemi != null && RuzgarYontemi.StartsWith("TS 498");
        public int KarBolgesiNo => int.TryParse(KarBolgesi, out var b) ? Math.Clamp(b, 1, 9) : 7;

        public MarkizGirdi Kopya() => (MarkizGirdi)MemberwiseClone();
    }
}
