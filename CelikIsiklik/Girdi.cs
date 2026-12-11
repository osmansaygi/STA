namespace CelikIsiklik
{
    /// <summary>Form alanı tanımı: kategori, etiket, açıklama, seçenekler (açılır liste), birim.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class AlanAttribute : Attribute
    {
        public string Grup, Etiket, Aciklama, Birim; public string[] Secenek; public bool Serbest;
        public AlanAttribute(string grup, string etiket) { Grup = grup; Etiket = etiket; }
    }

    public enum CatiBicimi { Duz, Tonoz, Besik, Kirma }

    /// <summary>
    /// Kaplama türü. Cam: katmanlar (mm; lamine katlar "+" ile, ısıcam dış / iç bölme), dayanım sınıfı. Polikarbon: kalınlık, birim ağırlık,
    /// izin verilen aşık aralığı (tipik üretici yük tablosu, 1,05 m panel genişliği, 4 kenar mesnetli) ve soğuk bükme yarıçapı.
    /// </summary>
    public sealed record Kaplama(string Ad, bool Cam, double[] Dis, double[] Ic, string Sinif, double Agirlik, double Kalinlik, double[] PcAralik, double PcRmin)
    {
        /// <summary>Kaplama toplam kalınlığı (mm), kesit çiziminde.</summary>
        public double ToplamT => Cam ? Dis.Sum() + (Ic.Length > 0 ? 16 + Ic.Sum() : 0) + (Dis.Length - 1 + Math.Max(0, Ic.Length - 1)) * 1.52 : Kalinlik;
        public bool Isicam => Cam && Ic.Length > 0;
    }

    public static class Kaplamalar
    {
        // PcAralik: tasarım (servis) yükü 0,75 / 1,00 / 1,50 / 2,00 kN/m² için izin verilen aşık aralığı (m) — tipik değerler, ürün föyünden teyit edilir
        public static readonly double[] PcYukler = { 0.75, 1.00, 1.50, 2.00 };
        public static readonly Kaplama[] Liste =
        {
            new("Lamine temperli cam 8+8 mm (ESG-VSG, PVB 1,52)", true, new double[] { 8, 8 }, Array.Empty<double>(), "ESG", 0, 0, null, 0),
            new("Lamine temperli cam 6+6 mm (ESG-VSG, PVB 1,52)", true, new double[] { 6, 6 }, Array.Empty<double>(), "ESG", 0, 0, null, 0),
            new("Lamine temperli cam 10+10 mm (ESG-VSG, PVB 1,52)", true, new double[] { 10, 10 }, Array.Empty<double>(), "ESG", 0, 0, null, 0),
            new("Lamine yarı temperli cam 8+8 mm (TVG-VSG, PVB 1,52)", true, new double[] { 8, 8 }, Array.Empty<double>(), "TVG", 0, 0, null, 0),
            new("Lamine yarı temperli cam 10+10 mm (TVG-VSG, PVB 1,52)", true, new double[] { 10, 10 }, Array.Empty<double>(), "TVG", 0, 0, null, 0),
            new("Isıcam: 8 temperli + 16 + 6+6 lamine temperli", true, new double[] { 8 }, new double[] { 6, 6 }, "ESG", 0, 0, null, 0),
            new("Isıcam: 10 temperli + 16 + 8+8 lamine temperli", true, new double[] { 10 }, new double[] { 8, 8 }, "ESG", 0, 0, null, 0),
            new("Kanallı (petek) polikarbon 10 mm", false, null, null, "PC", 0.017, 10, new[] { 1.05, 0.90, 0.75, 0.60 }, 1.75),
            new("Kanallı (petek) polikarbon 16 mm", false, null, null, "PC", 0.028, 16, new[] { 1.40, 1.20, 1.00, 0.80 }, 2.80),
            new("Kanallı (petek) polikarbon 20 mm", false, null, null, "PC", 0.031, 20, new[] { 1.60, 1.40, 1.15, 0.95 }, 3.50),
            new("Kanallı (petek) polikarbon 25 mm", false, null, null, "PC", 0.034, 25, new[] { 1.80, 1.60, 1.30, 1.10 }, 4.40),
            new("Kompakt (dolu) polikarbon 8 mm", false, null, null, "PC", 0.096, 8, new[] { 1.00, 0.85, 0.70, 0.60 }, 1.20),
            new("Kompakt (dolu) polikarbon 10 mm", false, null, null, "PC", 0.120, 10, new[] { 1.20, 1.05, 0.85, 0.70 }, 1.50),
        };
        public static Kaplama Bul(string ad) => Liste.FirstOrDefault(k => k.Ad == ad) ?? Liste[0];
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

    /// <summary>
    /// Formdan girilen tüm veriler. Uzunluklar m, kesit ölçüleri mm, yükler kN/m².
    /// Açıklıklar betonarme parapet (baba duvarı) akslarından; alt kot parapet üstü = çevre kirişinin oturduğu kot.
    /// </summary>
    public sealed class IsiklikGirdi
    {
        [Alan("Proje", "Proje adı")] public string ProjeAdi { get; set; } = "";
        [Alan("Proje", "Eleman adı")] public string IsiklikAdi { get; set; } = "GALERİ BOŞLUĞU ÇATI IŞIKLIĞI";
        [Alan("Proje", "Yapı sahibi")] public string YapiSahibi { get; set; } = "";
        [Alan("Proje", "İl")] public string Il { get; set; } = "KONYA";
        [Alan("Proje", "İlçe")] public string Ilce { get; set; } = "SELÇUKLU";
        [Alan("Proje", "Ada")] public string Ada { get; set; } = "";
        [Alan("Proje", "Parsel")] public string Parsel { get; set; } = "";
        [Alan("Proje", "Blok")] public string Blok { get; set; } = "";
        [Alan("Proje", "Hazırlayan")] public string Hazirlayan { get; set; } = "BEYKENT MÜHENDİSLİK";
        [Alan("Proje", "Hazırlayan mühendis")] public string HazirlayanMuhendis { get; set; } = "";

        // ---------------------------------------------------------------- geometri
        [Alan("Geometri", "Çatı biçimi", Secenek = new[] { "Tonoz (beşik kemer)", "Düz (tek yöne eğimli)", "Beşik (iki yöne eğimli)", "Kırma (dört yöne eğimli)" })] public string Bicim { get; set; } = "Tonoz (beşik kemer)";
        [Alan("Geometri", "Alt kot (parapet / döşeme üstü)", Birim = "m", Aciklama = "Taban levhalarının oturduğu betonarme parapet üstü; parapet yoksa döşeme üstü.")] public double AltKot { get; set; } = 23.78;
        [Alan("Geometri", "Yükseklik (alt kottan tepe)", Birim = "m", Aciklama = "Alt kottan çelik tepe noktasına (kemer / mahya / yüksek kenar üstü). Kaplama bunun üstündedir.")] public double Yukseklik { get; set; } = 1.20;
        [Alan("Geometri", "Kısa açıklık (aks – aks)", Birim = "m", Aciklama = "Kemer / mertek bu doğrultuda açıklık geçer.")] public double KisaAciklik { get; set; } = 4.00;
        [Alan("Geometri", "Uzun açıklık (aks – aks)", Birim = "m")] public double UzunAciklik { get; set; } = 12.00;
        [Alan("Geometri", "Düz çatıda eğim", Birim = "%", Aciklama = "Düz biçimde kısa açıklık boyunca su eğimi (camda en az %5 önerilir).")] public double DuzEgim { get; set; } = 5;
        [Alan("Geometri", "Yan düşey yüz yüksekliği", Birim = "m", Aciklama = "Tonoz / beşik / kırmada saçak altında düşey (camlı) yüz; 0 = kemer ayağı taban levhasına oturur.")] public double YanYuz { get; set; } = 0;
        [Alan("Geometri", "Parapet (baba duvarı) kalınlığı", Birim = "m", Aciklama = "Parapet yüksekliği 0 ise kullanılmaz.")] public double ParapetKalinlik { get; set; } = 0.20;
        [Alan("Geometri", "Parapet yüksekliği (döşeme üstünden)", Birim = "m", Aciklama = "0 = parapet yok: dikmeler / kemer ayakları doğrudan döşemeye oturur (alt kot = döşeme üstü).")] public double ParapetYukseklik { get; set; } = 0.70;
        [Alan("Geometri", "Döşeme kalınlığı", Birim = "m", Aciklama = "Parapetsiz mesnette ankraj beton derinliği ve çizim.")] public double DosemeKalinlik { get; set; } = 0.20;
        [Alan("Geometri", "Döşeme kenarı aksın içinde", Birim = "m", Aciklama = "Parapetsiz mesnette galeri boşluğu kenarı verilen akstan bu kadar içeridedir (açıklıklar her yandan bu kadar fazla verilir).")] public double DosemeTasma { get; set; } = 0.10;
        [Alan("Geometri", "Kiriş taşması (dikme dış yüzünden)", Birim = "m", Aciklama = "Yan dikmeli biçimde taşıyıcı kiriş dikmenin dış yüzünden en az bu kadar dışarı uzar.")] public double KirisTasma { get; set; } = 0.05;
        [Alan("Geometri", "Kemer / mertek aralığı (en çok)", Birim = "m", Aciklama = "Uzun doğrultuda kemer (mertek) eksen aralığı; polikarbonda panel genişliği (1,05 m).")] public double KemerAralik { get; set; } = 1.20;
        [Alan("Geometri", "Aşık aralığı (en çok, eğim boyunca)", Birim = "m", Aciklama = "Kaplamanın mesnet aralığı; cam panel kısa kenarı.")] public double AsikAralik { get; set; } = 1.20;

        // ---------------------------------------------------------------- kaplama
        [Alan("Kaplama", "Kaplama türü")] public string Kaplama { get; set; } = Kaplamalar.Liste[0].Ad;
        [Alan("Kaplama", "Kaplama tutucu / conta ağırlığı", Birim = "kN/m²", Aciklama = "Alüminyum baskı profili, EPDM conta, vida.")] public double TutucuYuk { get; set; } = 0.10;

        // ---------------------------------------------------------------- kesitler
        [Alan("Kesitler", "Kemer / mertek profili", Serbest = true, Aciklama = "Kutu profil, büyük kenar düşey (kemer düzleminde).")] public string Kemer { get; set; } = "RH120x80x4";
        [Alan("Kesitler", "Aşık profili", Serbest = true, Aciklama = "Kemerler arasında, üstü kemer üstüyle aynı hizada (kaplama ikisine birden oturur).")] public string Asik { get; set; } = "RH80x60x3";
        [Alan("Kesitler", "Kırma (köşe) mertek profili", Serbest = true, Aciklama = "Yalnız kırma biçimde: köşeden mahya ucuna çapraz mertek.")] public string KirmaMertek { get; set; } = "RH150x100x5";
        [Alan("Kesitler", "Alın / yan yüz dikmesi profili", Serbest = true, Aciklama = "Alın üçgeni / yan düşey yüz cam dikmeleri.")] public string AlinDikme { get; set; } = "RH80x60x3";
        [Alan("Kesitler", "Taban levhası kalınlığı", Birim = "mm", Aciklama = "Dikme / kemer ayağı levhası; döşemeye (parapete) ankrajlı.")] public double LevhaT { get; set; } = 15;
        [Alan("Kesitler", "Minimum kesitlerle hesapla", Aciklama = "İşaretliyse her hesapta kemer, aşık, dikme ve levha yeterli en hafif kesitlere kendiliğinden indirilir.")] public bool MinimumKesit { get; set; } = false;
        [Alan("Kesitler", "Yapı çeliği", Secenek = new[] { "S235", "S275", "S355" })] public string Celik { get; set; } = "S235";

        // ---------------------------------------------------------------- yükler
        [Alan("Yükler", "Rakım", Birim = "m")] public double Rakim { get; set; } = 1044;
        [Alan("Yükler", "Kar bölgesi (TS 498:2021)", Secenek = new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9" })] public string KarBolgesi { get; set; } = "7";
        [Alan("Yükler", "Kar birikmesi (çevre parapet / üst yapı)", Aciklama = "Işıklık daha yüksek bir yapının dibindeyse işaretleyin: TS EN 1991-1-3 5.3.6, şekil katsayısı en az 2,0 alınır.")] public bool KarBirikmesi { get; set; } = false;
        [Alan("Yükler", "Temel rüzgâr hızı vb,0", Birim = "m/s", Aciklama = "TS EN 1991-1-4 (Türkiye ulusal eki yoksa 28 m/s).")] public double RuzgarHizi { get; set; } = 28;
        [Alan("Yükler", "Arazi kategorisi", Secenek = new[] { "0", "I", "II", "III", "IV" })] public string Arazi { get; set; } = "III";
        [Alan("Yükler", "Zemin (arazi) kotu", Birim = "m", Aciklama = "Rüzgâr yüksekliği ze = ışıklık tepe kotu − zemin kotu.")] public double ZeminKot { get; set; } = 0;
        [Alan("Yükler", "Bakım yükü (çatıya çıkılmaz)", Birim = "kN/m²", Aciklama = "TS EN 1991-1-1 H sınıfı: kar ile birlikte alınmaz (kar büyükse etkisiz).")] public double BakimYuku { get; set; } = 0.40;
        [Alan("Yükler", "Kısa periyot tasarım spektral ivmesi SDS", Aciklama = "TBDY 2018, AFAD deprem haritası.")] public double Sds { get; set; } = 0.40;
        [Alan("Yükler", "Bina önem katsayısı Ie")] public double Ie { get; set; } = 1.0;

        // ---------------------------------------------------------------- kullanılabilirlik
        [Alan("Kullanılabilirlik", "Kemer / mertek sehim sınırı L /")] public double KemerSehim { get; set; } = 250;
        [Alan("Kullanılabilirlik", "Aşık sehim sınırı L /", Aciklama = "Cam mesnet kenarı: L/200 önerilir.")] public double AsikSehim { get; set; } = 200;
        [Alan("Kullanılabilirlik", "Cam panel sehim sınırı (kısa kenar) /", Aciklama = "DIN 18008-2: 4 kenar mesnetli yatay camda l/100.")] public double CamSehim { get; set; } = 100;

        // ---------------------------------------------------------------- mesnet
        [Alan("Mesnet ve ankraj", "Yatay itki", Secenek = new[] { "Ankrajlarla parapete", "Kemer altında gergi çubuğu" }, Aciklama = "Gergi: her kemerde iki mesnet arası çelik çubuk; yalnız çekmede çalışır (emmede itki ankrajlara).")] public string Itki { get; set; } = "Ankrajlarla parapete";
        [Alan("Mesnet ve ankraj", "Gergi çubuğu çapı", Birim = "mm", Secenek = new[] { "12", "16", "20", "24" })] public string GergiCap { get; set; } = "16";
        [Alan("Mesnet ve ankraj", "Ankraj türü", Secenek = new[] { "Kimyasal ankraj (mevcut parapete)", "Döküm öncesi gömülü ankraj (filiz)" })] public string AnkrajTuru { get; set; } = "Kimyasal ankraj (mevcut parapete)";
        [Alan("Mesnet ve ankraj", "Parapet betonu", Secenek = new[] { "C20", "C25", "C30", "C35", "C40" })] public string Beton { get; set; } = "C30";
        [Alan("Mesnet ve ankraj", "Ankraj saplaması sınıfı", Secenek = new[] { "4.6", "5.6", "8.8" })] public string AnkrajSinifi { get; set; } = "8.8";
        [Alan("Mesnet ve ankraj", "Kimyasal harç")] public string KimyasalHarc { get; set; } = KimyasalHarclar.Liste[0].Ad;
        [Alan("Mesnet ve ankraj", "Ankraj düzeni otomatik", Aciklama = "Çap ve gömme derinliğini program seçer.")] public bool AnkrajOto { get; set; } = true;
        [Alan("Mesnet ve ankraj", "Ankraj çapı (elle)", Birim = "mm", Secenek = new[] { "10", "12", "16", "20" })] public string AnkrajCap { get; set; } = "12";
        [Alan("Mesnet ve ankraj", "Gömme derinliği hef (elle)", Birim = "mm", Aciklama = "0 = program seçer.")] public double Hef { get; set; }

        public CatiBicimi Tur => Bicim switch
        {
            string s when s.StartsWith("Düz") => CatiBicimi.Duz,
            string s when s.StartsWith("Beşik") => CatiBicimi.Besik,
            string s when s.StartsWith("Kırma") => CatiBicimi.Kirma,
            _ => CatiBicimi.Tonoz,
        };
        public bool Kimyasal => AnkrajTuru == null || AnkrajTuru.StartsWith("Kimyasal");
        public bool Gergi => Itki != null && Itki.StartsWith("Kemer altında");
        /// <summary>Betonarme parapet üstüne mi (aksi halde doğrudan döşemeye) oturur.</summary>
        public bool ParapetVar => ParapetYukseklik > 0.01 && ParapetKalinlik > 0.05;
        public int KarBolgesiNo => int.TryParse(KarBolgesi, out var b) ? Math.Clamp(b, 1, 9) : 7;
        public IsiklikGirdi Kopya() => (IsiklikGirdi)MemberwiseClone();
    }

    /// <summary>TS 498:2021 Çizelge 3 — karakteristik kar yükü Sk (kN/m²) (GES raporu / Çelik Markiz ile aynı tablo).</summary>
    public static class KarTablosu
    {
        public static readonly int[] Kotlar = { 200, 300, 400, 500, 600, 700, 800, 900, 1000 };
        public static readonly string[] KotEtiket = { "0-200", "300", "400", "500", "600", "700", "800", "900", "1000" };
        public static readonly double[,] Sk =
        {
            { 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.80, 0.85 },
            { 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.85, 0.90 },
            { 0.75, 0.75, 0.75, 0.75, 0.75, 0.75, 0.80, 0.90, 0.95 },
            { 0.75, 0.75, 0.75, 0.80, 0.80, 0.80, 0.85, 0.95, 1.00 },
            { 0.75, 0.75, 0.80, 0.85, 0.85, 0.85, 0.90, 1.00, 1.10 },
            { 0.75, 0.80, 0.85, 0.90, 0.90, 0.90, 0.95, 1.10, 1.20 },
            { 0.80, 0.90, 0.95, 0.95, 0.95, 0.95, 1.10, 1.20, 1.30 },
            { 0.80, 0.95, 1.05, 1.10, 1.10, 1.10, 1.25, 1.30, 1.40 },
            { 0.80, 1.05, 1.10, 1.20, 1.30, 1.35, 1.40, 1.50, 1.60 },
        };
        public static int Satir(double rakim) { for (int i = 0; i < Kotlar.Length; i++) if (rakim <= Kotlar[i] + 1e-9) return i; return Kotlar.Length - 1; }
        public static double Artis(double rakim) => rakim <= 1000 ? 1.0 : rakim <= 1500 ? 1.10 : 1.15;
    }
}
