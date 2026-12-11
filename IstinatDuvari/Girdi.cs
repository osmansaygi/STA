using System.Globalization;
using System.Text.RegularExpressions;

namespace IstinatDuvari
{
    /// <summary>Form alanı tanımı: grup, etiket, açıklama, seçenekler (açılır liste), birim.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class AlanAttribute : Attribute
    {
        public string Grup, Etiket, Aciklama, Birim; public string[] Secenek;
        /// <summary>İleri ayar: yalnız "Tüm ayarlar" açıkken görünür (yönetmelik katsayıları, yöntem, donatı ayrıntısı).</summary>
        public bool Ileri;
        /// <summary>Kesite özel değer; işaretsiz alanlar tüm kesitlerde ortaktır.</summary>
        public bool Kesit;
        /// <summary>Yalnız bu duvar türlerinde gösterilir (boş: hepsinde).</summary>
        public string[] Turler;
        public AlanAttribute(string grup, string etiket) { Grup = grup; Etiket = etiket; }
    }

    /// <summary>Betonarme konsol (T / L) istinat duvarı girdisi. Uzunluk m, kuvvet kN, açı derece; donatı ayarları cm / mm.</summary>
    public sealed class DuvarGirdi
    {
        public const string DuzlemTopuk = "Topuk düşey düzlemi (ψ = 90°)", DuzlemGovde = "Gövde arka yüz eğimi";

        // ---- proje
        [Alan("Proje", "Proje adı")] public string ProjeAdi { get; set; } = "";
        [Alan("Proje", "Duvar adı", Aciklama = "Paftada ve raporda başlık (ör. İSTİNAT DUVARI – KESİT 1)")] public string DuvarAdi { get; set; } = "İSTİNAT DUVARI";
        [Alan("Proje", "Yapı sahibi")] public string YapiSahibi { get; set; } = "";
        [Alan("Proje", "İl")] public string Il { get; set; } = "";
        [Alan("Proje", "İlçe")] public string Ilce { get; set; } = "";
        [Alan("Proje", "Mahalle", Ileri = true)] public string Mahalle { get; set; } = "";
        [Alan("Proje", "Pafta", Ileri = true)] public string Pafta { get; set; } = "";
        [Alan("Proje", "Ada")] public string Ada { get; set; } = "";
        [Alan("Proje", "Parsel")] public string Parsel { get; set; } = "";
        [Alan("Proje", "Hazırlayan", Ileri = true)] public string Hazirlayan { get; set; } = "BEYKENT PROJE";
        [Alan("Proje", "Mühendis", Ileri = true)] public string HazirlayanMuhendis { get; set; } = "OSMAN SAYGI";

        // ---- duvar türü
        public const string TurKonsol = "Konsol (T / L / ters L)", TurAgirlik = "Ağırlık (donatısız beton)", TurPayanda = "Payandalı (nervürlü)", TurBodrum = "Bodrum perdesi (üstten mesnetli)";
        public const string DisGovde = "Gövde altında", DisTopuk = "Topuk ucunda";
        [Alan("Duvar türü", "Duvar türü", Secenek = new[] { TurKonsol, TurAgirlik, TurPayanda, TurBodrum },
            Aciklama = "Konsol: ön ampatman 0 → L, arka ampatman 0 → ters L (komşu sınırında). Ağırlık: donatısız beton, gövde geniş (arka yüz şevli); alçak duvarlar. " +
                       "Payandalı: arka yüzde payandalar, gövde ve topuk payandalar arasında sürekli döşeme; yüksek duvarlar (≈ 6–7 m üstü). Bodrum perdesi: üstte döşemeyle tutulan, temele ankastre perde; sükûnet basıncı K0, r = 1.", Kesit = true)]
        public string Tur { get; set; } = TurKonsol;
        [Alan("Duvar türü", "Kayma dişi derinliği", Birim = "m", Aciklama = "Temel altına uzanan diş (0 = yok). Önündeki pasif direnç kaymada (pasif katkı oranıyla) hesaba katılır.", Kesit = true, Turler = new[] { TurKonsol, TurAgirlik, TurPayanda })] public double DisDerinlik { get; set; } = 0;
        [Alan("Duvar türü", "Kayma dişi genişliği", Birim = "m", Ileri = true, Kesit = true, Turler = new[] { TurKonsol, TurAgirlik, TurPayanda })] public double DisGen { get; set; } = 0.4;
        [Alan("Duvar türü", "Kayma dişi yeri", Secenek = new[] { DisGovde, DisTopuk }, Ileri = true, Kesit = true, Turler = new[] { TurKonsol, TurAgirlik, TurPayanda })] public string DisYer { get; set; } = DisGovde;
        [Alan("Duvar türü", "Pasif direnç katkı oranı", Aciklama = "Kaymada Vth ≤ Rth + oran·Rpt (TBDY Denk. 16.9: 0,3). Kayma dişinde pasif direnç bu oranla kullanılır.", Ileri = true)] public double PasifOran { get; set; } = 0.3;
        [Alan("Duvar türü", "Payanda aralığı (eksenden eksene)", Birim = "m", Aciklama = "Payandalı duvar: genellikle H/3 – H/2, 2,5 – 3,5 m", Kesit = true, Turler = new[] { TurPayanda })] public double PayandaAra { get; set; } = 3.0;
        [Alan("Duvar türü", "Payanda kalınlığı", Birim = "m", Kesit = true, Turler = new[] { TurPayanda })] public double PayandaKal { get; set; } = 0.30;

        // ---- geometri
        [Alan("Geometri", "Toplam yükseklik H", Birim = "m", Aciklama = "Temel altından duvar tepesine", Kesit = true)] public double H { get; set; } = 4.0;
        [Alan("Geometri", "Gövde tepe kalınlığı", Birim = "m", Kesit = true)] public double TepeKal { get; set; } = 0.25;
        [Alan("Geometri", "Gövde taban kalınlığı", Birim = "m", Aciklama = "Temel kenar üstü hizasında; ön yüz düşey, arka yüz eğimlidir", Kesit = true)] public double TabanKal { get; set; } = 0.35;
        [Alan("Geometri", "Ön ampatman", Birim = "m", Aciklama = "Gövde ön yüzünden temel ön ucuna (0 = L duvar)", Kesit = true)] public double OnAmp { get; set; } = 0.6;
        [Alan("Geometri", "Arka ampatman", Birim = "m", Aciklama = "Gövde arka yüzünden temel arka ucuna", Kesit = true)] public double ArkaAmp { get; set; } = 1.6;
        [Alan("Geometri", "Temel kalınlığı (kenar)", Birim = "m", Kesit = true)] public double TemelKal { get; set; } = 0.40;
        [Alan("Geometri", "Guse (gövde dibinde ek kalınlık)", Birim = "m", Aciklama = "Ampatman üst yüzü gövdeye doğru bu kadar yükselir (0 = düz temel)", Ileri = true, Kesit = true)] public double Guse { get; set; } = 0;
        [Alan("Geometri", "Ön dolgu yüksekliği", Birim = "m", Aciklama = "Duvar önündeki zeminin temel altından yüksekliği", Kesit = true)] public double OnDolgu { get; set; } = 0.9;
        [Alan("Geometri", "Tepe payı", Birim = "m", Aciklama = "Duvar tepesinin arka dolgu üstünde kalan kısmı", Ileri = true, Kesit = true)] public double UstPay { get; set; } = 0;
        [Alan("Geometri", "Arka zemin eğimi β", Birim = "°", Kesit = true)] public double Beta { get; set; } = 0;
        [Alan("Geometri", "Kesitte gösterilen duvar boyu", Birim = "m", Aciklama = "Kesit paftasındaki demir tablosu ve beton / kalıp bu boy için verilir (örnek pafta: 1 m). Toplam metraj kesit listesindeki boylardan hesaplanır.", Ileri = true, Kesit = true)] public double Uzunluk { get; set; } = 1;
        [Alan("Geometri", "Ön zemin kotu", Birim = "m", Aciklama = "Çizimdeki kotlar bu kota göre yazılır", Ileri = true, Kesit = true)] public double OnZeminKot { get; set; } = 0;

        // ---- zemin
        [Alan("Zemin ve yükler", "Dolgu birim hacim ağırlığı γ", Birim = "kN/m³")] public double Gamma { get; set; } = 18;
        [Alan("Zemin ve yükler", "Suya doygun γd", Birim = "kN/m³", Ileri = true)] public double GammaDoygun { get; set; } = 19;
        [Alan("Zemin ve yükler", "Kayma direnci açısı φ′", Birim = "°")] public double Fi { get; set; } = 30;
        [Alan("Zemin ve yükler", "Duvar – zemin sürtünme açısı δ", Birim = "°", Aciklama = "TBDY 16.12.2: en fazla (2/3)·φ′", Ileri = true)] public double Delta { get; set; } = 20;
        [Alan("Zemin ve yükler", "Taban sürtünme katsayısı tan δ", Aciklama = "Zemin etüdündeki değer (çoğunlukla 0,60). TBDY Tablo 16.3: yerinde dökme beton – sıkıştırılmış taban zemini 0,6; beton – kaya 0,5")] public double TanDeltaTaban { get; set; } = 0.60;
        [Alan("Zemin ve yükler", "Drenajsız kayma dayanımı cu", Birim = "kPa", Aciklama = "0: yalnız drenajlı kayma kontrolü", Ileri = true)] public double Cu { get; set; } = 0;
        [Alan("Zemin ve yükler", "Tasarım taşıma gücü qt", Birim = "kPa", Aciklama = "Zemin etüdünden; qt = qk / 1,4 (TBDY 16.8.3). Varsayılan 294 kPa = 30 t/m²")] public double Qt { get; set; } = 294;
        [Alan("Zemin ve yükler", "Sürşarj q", Birim = "kPa", Kesit = true, Aciklama = "Duvar arkasındaki hareketli yük: bahçe 5, yol / otopark 10 kPa (varsayılan 10)")] public double Surjarj { get; set; } = 10;
        [Alan("Zemin ve yükler", "Arkada su yüksekliği", Birim = "m", Aciklama = "Temel altından yeraltı suyu yüksekliği (0 = su yok / drenajlı)", Kesit = true)] public double SuYuk { get; set; } = 0;
        [Alan("Zemin ve yükler", "Zemin dinamik olarak geçirimli", Ileri = true)] public bool Gecirimli { get; set; } = true;

        // ---- deprem
        [Alan("Deprem (TBDY 2018)", "SDS")] public double Sds { get; set; } = 0.6;
        [Alan("Deprem (TBDY 2018)", "SD1", Aciklama = "Yalnız antet ve rapor bilgisi (hesapta kullanılmaz); 0: yazılmaz", Ileri = true)] public double Sd1 { get; set; } = 0;
        [Alan("Deprem (TBDY 2018)", "SS (harita)", Aciklama = "Yalnız antet ve rapor bilgisi; 0: yazılmaz", Ileri = true)] public double Ss { get; set; } = 0;
        [Alan("Deprem (TBDY 2018)", "S1 (harita)", Aciklama = "Yalnız antet ve rapor bilgisi; 0: yazılmaz", Ileri = true)] public double S1 { get; set; } = 0;
        [Alan("Deprem (TBDY 2018)", "PGA (g)", Aciklama = "Yalnız antet ve rapor bilgisi; 0: yazılmaz", Ileri = true)] public double Pga { get; set; } = 0;
        [Alan("Deprem (TBDY 2018)", "Yerel zemin sınıfı", Aciklama = "Antet bilgi tablosuna yazılır (ZA … ZF)")] public string ZeminSinifi { get; set; } = "";
        [Alan("Deprem (TBDY 2018)", "Enlem, boylam", Aciklama = "Antet bilgi tablosuna yazılır (ör. 37.922 / 32.4547)", Ileri = true)] public string Konum { get; set; } = "";
        [Alan("Deprem (TBDY 2018)", "r katsayısı", Secenek = new[] { "1", "1,5", "2" }, Aciklama = "Tablo 16.7: 2 → 120·SDS mm, 1,5 → 80·SDS mm yerdeğiştirmeye izin verilen duvar; 1 → yerdeğiştirmesine izin verilmeyen")] public double R { get; set; } = 1.5;

        // ---- hesap seçenekleri
        [Alan("Hesap seçenekleri", "İtki düzlemi", Secenek = new[] { DuzlemTopuk, DuzlemGovde }, Ileri = true)] public string ItkiDuzlemi { get; set; } = DuzlemTopuk;
        [Alan("Hesap seçenekleri", "İtkinin düşey bileşeni alınsın", Aciklama = "Kapalı: itkinin tamamı yatay etkir, düşey bileşen sıfır alınır", Ileri = true)] public bool DuseyBilesen { get; set; } = true;
        [Alan("Hesap seçenekleri", "Topuk üstü zemine deprem kuvveti", Aciklama = "kh·W arka ampatman üstündeki zemine de uygulanır", Ileri = true)] public bool ZeminEylemsizlik { get; set; } = true;
        [Alan("Hesap seçenekleri", "Düşey deprem ağırlıklara uygulansın", Aciklama = "Ağırlıklar (1 ∓ kv) ile çarpılır", Ileri = true)] public bool KvAgirlik { get; set; } = true;
        [Alan("Hesap seçenekleri", "Topuk tasarımında itkinin düşey bileşeni", Aciklama = "Açık (önerilen): topuk ucuna inen aktif itki düşey bileşeni arka ampatman momentine katılır; taban basıncında da kullanıldığından tutarlı. Kapalı: Sta4CAD gibi topuk yükü sayılmaz (moment küçülür, güvensiz tarafta)", Ileri = true)] public bool TopukPv { get; set; } = true;
        [Alan("Hesap seçenekleri", "Pasif direnç kullanılsın", Aciklama = "Kaymada 0,3·Rpt (TBDY Denk. 16.9)", Ileri = true)] public bool Pasif { get; set; } = false;
        [Alan("Hesap seçenekleri", "Toprak itkisi yük katsayısı", Aciklama = "TS 500 Denk. 6.9 / 6.10: 1,6", Ileri = true)] public double HKatsayi { get; set; } = 1.6;

        // ---- güvenlik
        [Alan("Güvenlik katsayıları", "Devrilme (statik)", Ileri = true)] public double DevStatik { get; set; } = 1.5;
        [Alan("Güvenlik katsayıları", "Devrilme (deprem) γRdev", Aciklama = "TBDY 16.12.1: en az 1,3", Ileri = true)] public double DevDeprem { get; set; } = 1.3;
        [Alan("Güvenlik katsayıları", "Kayma (statik)", Ileri = true)] public double KayStatik { get; set; } = 1.5;
        [Alan("Güvenlik katsayıları", "Kayma (deprem) γRh", Aciklama = "TBDY Tablo 16.2: 1,1", Ileri = true)] public double KayDeprem { get; set; } = 1.1;
        [Alan("Güvenlik katsayıları", "Pasif direnç γRp", Aciklama = "TBDY Tablo 16.2: 1,4", Ileri = true)] public double PasifKat { get; set; } = 1.4;

        // ---- toptan göçme
        [Alan("Toptan göçme", "Toptan göçme tahkiki yapılsın", Aciklama = "Duvarı ve arkasındaki zemini birlikte kesen dairesel kayma yüzeyi (Bishop); kritik daire otomatik aranır")] public bool ToptanGocme { get; set; } = true;
        [Alan("Toptan göçme", "Zemin kayma direnci açısı φ′", Birim = "°", Aciklama = "Temel zemini ve dolgu için tek değer; 0: dolgunun φ′ değeri kullanılır")] public double ToptanFi { get; set; } = 0;
        [Alan("Toptan göçme", "Zemin kohezyonu c′", Birim = "kPa", Aciklama = "Zemin etüdünden; yalnız toptan göçme tahkikinde kullanılır")] public double ToptanC { get; set; } = 0;
        [Alan("Toptan göçme", "Güvenlik sayısı (statik)", Aciklama = "TS 7994: konsol duvar 1,5; ağırlık duvarı 1,25", Ileri = true)] public double ToptanStatikGs { get; set; } = 1.5;
        [Alan("Toptan göçme", "Güvenlik sayısı (deprem)", Aciklama = "Eşdeğer statik kh ile; genel uygulama 1,1 – 1,2", Ileri = true)] public double ToptanDepremGs { get; set; } = 1.1;

        // ---- malzeme ve donatı
        [Alan("Malzeme ve donatı", "Beton", Secenek = new[] { "C25", "C30", "C35", "C40", "C45", "C50" })] public string Beton { get; set; } = "C30";
        [Alan("Malzeme ve donatı", "Donatı", Secenek = new[] { "B420C", "B500C" })] public string Celik { get; set; } = "B420C";
        [Alan("Malzeme ve donatı", "Beton birim ağırlığı", Birim = "kN/m³", Ileri = true)] public double GammaBeton { get; set; } = 25;
        [Alan("Malzeme ve donatı", "Paspayı (net)", Birim = "cm", Ileri = true)] public double Paspayi { get; set; } = 5;
        [Alan("Malzeme ve donatı", "En az çekme donatısı oranı", Aciklama = "Gövde arka yüz, ampatman çekme yüzleri (b·d üzerinden). TS 500: 0,002", Ileri = true)] public double MinOran { get; set; } = 0.003;
        [Alan("Malzeme ve donatı", "Gövde yatay donatı oranı", Aciklama = "İki yüz toplamı, tüm kesit üzerinden. TS 500 12.3: en az 0,0015", Ileri = true)] public double YatayOran { get; set; } = 0.002;
        [Alan("Malzeme ve donatı", "Gövde ön yüz düşey oranı", Aciklama = "Tüm kesit üzerinden. TS 500 12.3: iki yüz toplamı en az 0,0015", Ileri = true)] public double OnDuseyOran { get; set; } = 0.0015;
        [Alan("Malzeme ve donatı", "Ana donatı en büyük aralık", Birim = "cm", Ileri = true)] public double AnaAraMax { get; set; } = 20;
        [Alan("Malzeme ve donatı", "Dağıtma en büyük aralık", Birim = "cm", Aciklama = "TS 500: duvarda 30, temelde 25", Ileri = true)] public double DagAraMax { get; set; } = 25;
        [Alan("Malzeme ve donatı", "Hesapta kullanılacak çaplar", Birim = "mm", Aciklama = "Kutuya tıklayıp seçin. Bütün ana, dağıtma ve boyuna donatılar bu çaplardan seçilir; aralıklar tam sayı ve en az 8 cm, karşılıklı yüzler aynı ya da iki kat aralıkta.")]
        public string CapListesi { get; set; } = "12,14,16,18,20,22,25,28,32";
        /// <summary>Seçilen çaplar (küçükten büyüğe); boşsa 12–32.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public int[] KullanilanCaplar
        {
            get
            {
                var l = (CapListesi ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => int.TryParse(s, out int v) ? v : 0).Where(v => v >= 6 && v <= 40).Distinct().OrderBy(v => v).ToArray();
                return l.Length > 0 ? l : new[] { 12, 14, 16, 18, 20, 22, 25, 28, 32 };
            }
        }
        /// <summary>En küçük çap: seçilen çapların en küçüğü.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public double MinCap => KullanilanCaplar[0];
        [Alan("Malzeme ve donatı", "Kenetlenme / bindirme boyu", Birim = "Ø", Ileri = true)] public double KenetCarpan { get; set; } = 40;
        [Alan("Malzeme ve donatı", "En büyük çubuk boyu", Birim = "m", Ileri = true)] public double MaxBoy { get; set; } = 12;
        [Alan("Malzeme ve donatı", "Filizsiz (tek parça) düşey donatı: gövde yüksekliği ≤", Birim = "m", Aciklama = "Gövde bu yükseklikten kısaysa düşey çubuklar temelden tepeye tek parça; daha yüksekse filiz + bindirmeli ek", Ileri = true)] public double TekParcaH { get; set; } = 3.0;
        [Alan("Malzeme ve donatı", "Barbakan aralığı", Birim = "cm", Ileri = true)] public double BarbakanAra { get; set; } = 200;
        [Alan("Malzeme ve donatı", "Barbakan çapı", Birim = "mm", Aciklama = "Paftadaki barbakan notu (örnek: ø20/200 cm şaşırtmalı)", Ileri = true)] public double BarbakanCap { get; set; } = 20;
        [Alan("Malzeme ve donatı", "Geri dolgu malzemesi", Aciklama = "Paftadaki not: \"Geri dolgu malzemesi ... olacaktır\"", Ileri = true)] public string GeriDolgu { get; set; } = "stabilize dolgu";

        public double B => OnAmp + TabanKal + ArkaAmp;
        public bool Agirlik => Tur == TurAgirlik;
        public bool Payandali => Tur == TurPayanda;
        public bool Bodrum => Tur == TurBodrum;
        public bool Dis => DisDerinlik > 0.005 && DisGen > 0.05 && !Bodrum;
        public double Fck => double.Parse(Beton.TrimStart('C', 'c'), CultureInfo.InvariantCulture);
        public double Fyk => Celik.StartsWith("B500", StringComparison.OrdinalIgnoreCase) ? 500 : 420;

        /// <summary>Elle seçilen donatılar (anahtar → "ø16/15"; "yok" = kademe yok). Kesite özel; boş anahtar hesaplanan donatıyı kullanır.</summary>
        public Dictionary<string, string> ElleDonati { get; set; } = new();

        public DuvarGirdi Kopya() { var k = (DuvarGirdi)MemberwiseClone(); k.ElleDonati = new(ElleDonati ?? new()); return k; }

        private static readonly System.Reflection.PropertyInfo[] Alanlar = typeof(DuvarGirdi).GetProperties()
            .Where(p => p.GetCustomAttributes(typeof(AlanAttribute), false).Length > 0).ToArray();
        private static AlanAttribute A(System.Reflection.PropertyInfo p) => (AlanAttribute)p.GetCustomAttributes(typeof(AlanAttribute), false)[0];

        /// <summary>Tüm kesitlerde ortak alanlar (zemin, deprem, malzeme, hesap ve güvenlik ayarları, proje bilgisi) kaynaktan hedefe kopyalanır.</summary>
        public static void OrtakKopyala(DuvarGirdi kaynak, DuvarGirdi hedef)
        { foreach (var p in Alanlar) if (!A(p).Kesit) p.SetValue(hedef, p.GetValue(kaynak)); }

        /// <summary>İki girdinin ortak alanlarından farklı olanların etiketleri.</summary>
        public static List<string> OrtakFarklar(DuvarGirdi a, DuvarGirdi b)
            => Alanlar.Where(p => !A(p).Kesit && !Equals(p.GetValue(a), p.GetValue(b))).Select(p => A(p).Etiket).ToList();

        public static string VarsayilanYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IstinatDuvari", "varsayilan.json");

        /// <summary>Kullanıcı varsayılanına giren alan: kesite özel olmayan ve projeye özgü bilgi (ad, sahip, yer) olmayan alanlar.</summary>
        public static bool VarsayilanAlani(System.Reflection.PropertyInfo p) => !A(p).Kesit && (A(p).Grup != "Proje" || p.Name.StartsWith("Hazirlayan"));

        /// <summary>Program varsayılanları; kullanıcı "Varsayılan yap" ile kaydettiyse onun ortak ayarları üstüne yazılır.</summary>
        public static DuvarGirdi Varsayilan()
        {
            var g = new DuvarGirdi();
            try
            {
                if (!File.Exists(VarsayilanYolu)) return g;
                var k = System.Text.Json.JsonSerializer.Deserialize<DuvarGirdi>(File.ReadAllText(VarsayilanYolu), IstinatProje.Json);
                foreach (var p in Alanlar) if (VarsayilanAlani(p)) p.SetValue(g, p.GetValue(k));
            }
            catch { }
            return g;
        }

        public static void VarsayilanKaydet(DuvarGirdi g)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(VarsayilanYolu));
            File.WriteAllText(VarsayilanYolu, System.Text.Json.JsonSerializer.Serialize(g, IstinatProje.Json));
        }

        public static void VarsayilanSil() { if (File.Exists(VarsayilanYolu)) File.Delete(VarsayilanYolu); }
    }

    /// <summary>Sta4CAD istinat (.ist) dosyası: düz metin "anahtar değer" satırları; çözüm çıktısı da aynı dosyadadır.</summary>
    public static class IstOku
    {
        private const double G0 = 9.80665;
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;

        public static Dictionary<string, string> Anahtarlar(string yol)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var s in File.ReadLines(yol))
            {
                if (s.Length == 0 || s[0] == '_' || s[0] == ' ') continue;
                int i = s.IndexOf(' '); if (i <= 0) continue;
                d[s[..i]] = s[(i + 1)..].Trim();   // aynı anahtar yinelenirse sondaki (geometri dosya sonunda) geçerli
            }
            return d;
        }

        private static double S(Dictionary<string, string> d, string k, double yedek = 0)
            => d.TryGetValue(k, out var v) && double.TryParse(v.Split(' ')[0], NumberStyles.Float, Tr, out var x) ? x : yedek;

        /// <summary>Girdiyi .ist dosyasından kurar. Yalnız veriler alınır; hesap yöntemi seçenekleri programın varsayılanlarında kalır.</summary>
        public static DuvarGirdi Oku(string yol, DuvarGirdi taban = null)
        {
            var d = Anahtarlar(yol);
            if (!d.ContainsKey("IstinatSaveVer") && !d.ContainsKey("Ht")) throw new InvalidOperationException("Sta4CAD istinat dosyası değil: " + Path.GetFileName(yol));
            if (d.TryGetValue("Program", out var pr) && !pr.StartsWith("Konsol", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Yalnız konsol duvar dosyaları açılır (dosyada: {pr}).");
            var g = taban?.Kopya() ?? new DuvarGirdi();
            double dt = S(d, "dt", 0.4), ht = S(d, "Ht", 3), a1 = S(d, "a1"), dp1 = S(d, "dp1", 0.25), dp2 = S(d, "dp2", 0.25), lt = S(d, "Lt", 2);
            g.H = Math.Round(ht + dt, 3); g.TepeKal = dp1; g.TabanKal = dp2; g.OnAmp = a1; g.ArkaAmp = Math.Round(Math.Max(0, lt - a1 - dp2), 3);
            g.TemelKal = dt; g.Guse = S(d, "Ho"); g.OnDolgu = S(d, "Ht2"); g.UstPay = 0; g.Uzunluk = S(d, "DuvarGen", 10);
            g.Beta = Math.Round(S(d, "sAng") * 180 / Math.PI, 2);
            g.Gamma = Math.Round(S(d, "DenMoist", 1800) * G0 / 1000, 3); g.GammaDoygun = Math.Round(S(d, "DenWet", 1900) * G0 / 1000, 3);
            g.GammaBeton = Math.Round(S(d, "betonYog", 2500) * G0 / 1000, 3);
            g.Fi = Math.Round(S(d, "PhiDry", Math.PI / 6) * 180 / Math.PI, 2); g.Delta = Math.Round(S(d, "DeltaDry", 0) * 180 / Math.PI, 2);
            g.TanDeltaTaban = S(d, "Mu", 0.55); g.Cu = S(d, "cu") / 1000; g.Qt = S(d, "Fzd", 300000) / 1000; g.Surjarj = S(d, "q") / 1000;
            g.SuYuk = S(d, "wl"); g.Sds = S(d, "Ao", 0.6); g.R = S(d, "RSunekKats", 1.5);
            g.Pasif = d.TryGetValue("usepassive", out var up) && up.StartsWith("T", StringComparison.OrdinalIgnoreCase);
            g.DevStatik = S(d, "DevGuvFakOlu", 1.5); g.DevDeprem = S(d, "DevGuvFakDepr", 1.3); g.KayStatik = S(d, "KayGuvFakOlu", 1.5); g.KayDeprem = S(d, "KayGuvFakDepr", 1.1); g.PasifKat = S(d, "KayGuvFakPas", 1.4);
            double fck = S(d, "Fck", 30e6) / 1e6; g.Beton = "C" + new[] { 25, 30, 35, 40, 45, 50 }.OrderBy(x => Math.Abs(x - fck)).First();
            g.Celik = S(d, "Fyk", 420e6) / 1e6 > 460 ? "B500C" : "B420C";
            g.Paspayi = S(d, "PasPayi", 0.05) * 100; g.MinOran = S(d, "PursantajMin", 0.003); g.KenetCarpan = S(d, "KenetBoy", 40); g.MaxBoy = S(d, "MaxDemBoy", 12);
            g.AnaAraMax = S(d, "AnaAraMax", 0.2) * 100;
            g.DuvarAdi = "İSTİNAT DUVARI – " + Path.GetFileNameWithoutExtension(yol).ToUpper(Tr);
            return g;
        }

        /// <summary>Dosyadaki Sta4CAD çözümünden karşılaştırma değerleri (rapor metni satırlarından). Bulunamayan değer sözlükte yer almaz.</summary>
        public static Dictionary<string, double> Sonuclar(string yol)
        {
            var r = new Dictionary<string, double>();
            string m = File.ReadAllText(yol).Replace("<_>", "").Replace("</_>", "").Replace(@"\_", " ");
            void Al(string ad, string desen, int sira = 0)
            {
                var mc = Regex.Matches(m, desen);
                if (mc.Count > sira && double.TryParse(mc[sira].Groups[1].Value, NumberStyles.Float, Inv, out var v)) r[ad] = Math.Abs(v);
            }
            const string n = @"(-?\d+(?:\.\d+)?)";
            Al("DuvarAgirligi", @"Duvar Ağırlığı =" + n);
            Al("ArkaZeminAgirligi", @"Sağ taraf Nemli/S\.doygun parçaların ağırlığı " + n);
            Al("OnZeminAgirligi", @"Sol taraf Nemli/S\.doygun parçaların ağırlığı " + n);
            Al("Kas", @"Statik aktif basınç katsayısı\(1±kv\)Kas,Dry:" + n);
            Al("Kat_yukari", @"Aktif basınç katsayısı\(1±kv\)Kat,Dry:" + n, 0); Al("Kat_asagi", @"Aktif basınç katsayısı\(1±kv\)Kat,Dry:" + n, 1);
            Al("Pas", @"Pas:" + n + "kN"); Al("Pad_yukari", @"Pad:" + n + "kN", 0); Al("Pad_asagi", @"Pad:" + n + "kN", 1);
            Al("Vth_statik", @"Vth\(gq\):" + n + "kN"); Al("Vth_yukari", @"Vth\(gqe\):" + n + "kN", 0); Al("Vth_asagi", @"Vth\(gqe\):" + n + "kN", 1);
            Al("Rth_statik", @"Rth\(gq\):" + n + "kN"); Al("Rth_yukari", @"Rth\(gqe\):" + n + "kN", 0); Al("Rth_asagi", @"Rth\(gqe\):" + n + "kN", 1);
            Al("N_GQ", @"Ptv-gq:" + n + "kN");
            Al("N_14G16Q", @"1,4G  1,6Q yüklemesinde temel tabanında oluşan kuvvetler N:" + n + "kN");
            Al("M_14G16Q", @"1,4G  1,6Q yüklemesinde temel tabanında oluşan kuvvetler N:-?[\d.]+kN, M:" + n + "kN");
            Al("M_GQE_yukari", @"1G  1Q  1E yüklemesinde temel tabanında oluşan kuvvetler N:-?[\d.]+kN, M:" + n + "kN", 0);
            Al("M_GQE_asagi", @"1G  1Q  1E yüklemesinde temel tabanında oluşan kuvvetler N:-?[\d.]+kN, M:" + n + "kN", 2);
            return r;
        }
    }
}
