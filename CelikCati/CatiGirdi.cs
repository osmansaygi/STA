using System.Text.Json;

namespace CelikCati
{
    public enum CatiTipi { TekEgimli = 0, Besik = 1, Kirma = 2 }

    /// <summary>Çelik çatı raporu girdileri. Uzunluklar m, yükler kg/m² (formda) — hesapta kN'a çevrilir.</summary>
    public sealed class CatiGirdi
    {
        // --- Proje / kapak (mimari DWG'den)
        public string DwgYolu { get; set; } = "";
        public string CatiPlaniBasligi { get; set; } = "";
        public string YapiSahibi { get; set; } = "";
        public string Il { get; set; } = "";
        public string Ilce { get; set; } = "";
        public string Mahalle { get; set; } = "";
        public string Pafta { get; set; } = "";
        public string Ada { get; set; } = "";
        public string Parsel { get; set; } = "";
        public string Blok { get; set; } = "";
        public string YapiCinsi { get; set; } = "";
        public string KatAdedi { get; set; } = "";
        public string KullanimAmaci { get; set; } = "";
        public string Hazirlayan { get; set; } = "BEYKENT PROJE MİM. MÜH. İNŞ. DAN. SAN. TİC. LTD. ŞTİ.";
        public string HazirlayanMuhendis { get; set; } = "";

        // --- Çevre / yük
        public double Rakim { get; set; } = 1000;           // m
        public int KarBolgesi { get; set; } = 7;             // TS 498:2021
        public double BinaYuksekligi { get; set; } = 10;     // m (çatı döşemesi kotu, zeminden)
        public double KaplamaYuku { get; set; } = 30;        // kg/m² (çatı yüzeyinde: kaplama + panel + bağlantı)
        public double CatiHareketli { get; set; } = 50;      // kg/m² (bakım yükü; kar ile birlikte alınmaz)
        public double Sds { get; set; } = 0.60;
        /// <summary>Rüzgar yönetmeliği: false TS EN 1991-1-4 (Eurocode, varsayılan), true TS 498.</summary>
        public bool RuzgarTS498 { get; set; }
        /// <summary>TS EN 1991-1-4 temel rüzgar hızı vb,0 (m/s; cdir = cseason = 1). Millî Ek / il değeri kontrol edilmeli.</summary>
        public double RuzgarHizi { get; set; } = 28;
        /// <summary>TS EN 1991-1-4 Tablo 4.1 arazi kategorisi: 0, I, II, III, IV.</summary>
        public string AraziKategorisi { get; set; } = "II";              // TBDY 2018 kısa periyot tasarım spektral ivme katsayısı

        // --- Geometri
        public double PlanX { get; set; } = 10;              // m, eğim doğrultusundaki boy (mertek doğrultusu)
        public double PlanY { get; set; } = 6;               // m, dik doğrultu (aşık doğrultusu)
        public CatiTipi Tip { get; set; } = CatiTipi.Kirma;
        /// <summary>Saçak çokgenleri (mimariden; yerel eksen m). Boşsa PlanX × PlanY dikdörtgeni kullanılır.</summary>
        public List<List<double[]>> Cokgenler { get; set; } = new();
        /// <summary>İç saçak hatları (gizli dere): çatı bu çokgenden içeri ve dışarı (parapet bandı) doğru yükselir.</summary>
        public List<List<double[]>> IcSacaklar { get; set; } = new();
        /// <summary>Çatı altı betonarme döşeme sınırları (katmanlı çizimin DOSEME katmanından; yerel eksen m). Planlarda gösterilir.</summary>
        public List<List<double[]>> Dosemeler { get; set; } = new();
        /// <summary>Parapet kapalı çizgileri (yerel m; iç ve dış yüz, aradaki şerit parapet duvarı).</summary>
        public List<List<double[]>> Parapetler { get; set; } = new();
        /// <summary>Her parapet çizgisinin içine yazılmış üst kotu: { kot (mutlak m), x, y } (yerel m); boş dizi: yazılmamış (genel parapet kotu kullanılır).</summary>
        public List<double[]> ParapetKotlari { get; set; } = new();
        /// <summary>Sac oluk kapalı çizgileri (yerel m; iki kenar, aradaki şerit oluk).</summary>
        public List<List<double[]>> Oluklar { get; set; } = new();
        /// <summary>Yağmur iniş borusu yerleri (yerel m).</summary>
        public List<double[]> Inisler { get; set; } = new();
        /// <summary>Parapet üst kotu (mutlak m; 0: yok).</summary>
        public double ParapetKotu { get; set; }
        /// <summary>Sac oluk derinliği (m).</summary>
        public double OlukDerinligi { get; set; } = 0.15;
        /// <summary>Oluk ve harpuşta galvaniz sac kalınlığı (mm).</summary>
        public double OlukSacKalinligi { get; set; }   // 0: açınıma göre otomatik
        /// <summary>Saçak çokgeni kullanıcı tarafından elle düzeltildi (mimariden yeniden okunmaz).</summary>
        public bool CokgenElle { get; set; }
        public double EgimYuzde { get; set; } = 8;           // %
        /// <summary>Genel eğimden farklı eğimli çatı yüzeyleri (formda önizlemeden seçilir). Yüzey, saçak hattıyla tanımlanır.</summary>
        public List<YuzeyEgim> YuzeyEgimleri { get; set; } = new();
        /// <summary>Hesapta kullanılacak eğim (farklı eğimli yüzeylerde en elverişsizi seçilir; kaydedilmez).</summary>
        [System.Text.Json.Serialization.JsonIgnore] public double? HesapEgimi { get; set; }
        public double KolonMinBoy { get; set; } = 0.10;      // m, saçakta mertek alt kotu (döşeme üstünden)
        /// <summary>Mahya kotu (m, döşeme üstünden): aşık üstünden geçen hattın mahyadaki kesişimi (mimari kesitteki mahya). 0: saçak kotundan.</summary>
        public double MahyaKotu { get; set; }
        /// <summary>İlk (saçak) aşığının üst kotu (m, döşeme üstünden). Verilirse çatı yüksekliğini bu belirler (mahya kotundan önce gelir). 0: kullanılmaz.</summary>
        public double IlkAsikKotu { get; set; }
        public double BantEgimYuzde { get; set; } = 0;        // %, parapet bandı eğimi (0 = çatı eğimiyle aynı)
        public double BantBaslangic { get; set; } = 0.10;
        /// <summary>Dış (bant) yüzeylerinde ilk aşık üst kotu (m, döşeme üstünden); 0: ana yüzeylerin ilk aşık kotu, o da yoksa BantBaslangic.</summary>
        public double BantIlkAsikKotu { get; set; }     // m, parapet bandının dere kenarındaki mertek alt kotu
        public double SacakX { get; set; } = 0.10;           // m, mertek uç çıkması (saçak)
        public double SacakY { get; set; } = 0.10;           // m, aşık uç çıkması (kenar mertekten)
        public double AsikAraligi { get; set; } = 0.60;      // m, eğim boyunca en çok
        public double KolonMaksAraligi { get; set; } = 3.00; // m, mertek boyunca kolon aralığı en çok
        public double MertekMaksAraligi { get; set; } = 3.00;// m, mertek (makas) aralığı en çok
        /// <summary>Kırma çatıda yüzey bazlı düzen: kısa mertekler kırımda aynı düğümde buluşur, dikme sıraları saçağa paralel halkalardadır (false: eski tek ızgara).</summary>
        public bool YuzeyBazliMertek { get; set; } = true;
        public double PlanOrjinX { get; set; } = 0;          // mimari plan koordinatına göre çatı sol-alt köşesi (çizim birimi)
        public double PlanOrjinY { get; set; } = 0;
        public bool MimariAltlik { get; set; } = true;          // çatı planında mimari altlık çizilsin mi
        public bool EgimYDogrultusunda { get; set; }         // true: mertekler planın Y doğrultusunda

        // --- Kesitler (Profiller.Ad)
        public string Celik { get; set; } = "S235";
        public string AsikProfil { get; set; } = "RH60x40x2.5";
        public string MertekProfil { get; set; } = "RH120x80x3";
        public string KolonProfil { get; set; } = "R80x3";
        public string CaprazProfil { get; set; } = "R40x2";
        /// <summary>Tekli çapraz: her gözde tek çubuk (kısa dikmenin ayağından uzun dikmenin tepesine); false: X (çift) çapraz.</summary>
        public bool CaprazTekli { get; set; } = true;
        /// <summary>Çapraz atılan dikme hatları (formda dikme planında aks hattına tıklanarak seçilir).</summary>
        public List<CaprazHat> CaprazHatlari { get; set; } = new();
        /// <summary>Çatıyı kesen bacalar / hacimler (mimariden okunur, formda düzenlenir).</summary>
        public List<CatiDeligi> Delikler { get; set; } = new();
        /// <summary>Dilatasyon hatları: "aks 11-12" (iki mimari aksın ortası), "aks 11+0,16" (aksa göre), "x=34,55" / "y=12,00" (yerel eksen, m).</summary>
        public string Dilatasyon { get; set; } = "";
        /// <summary>Mimari akslar (kat planından çatı yerel eksenine taşınmış; dilatasyonu "aks 11-12" ile vermek için).</summary>
        public List<MimariAksi> MimariAkslar { get; set; } = new();
        /// <summary>Dilatasyon derz genişliği (mm).</summary>
        public double DilatasyonDerzMm { get; set; } = 50;
        /// <summary>Delik çevresinde çatının açık bırakılacağı pay (m).</summary>
        public double DelikPayi { get; set; } = 0.10;
        /// <summary>Delikler kullanıcı tarafından düzenlendi (mimariden yeniden okunmaz).</summary>
        public bool DelikElle { get; set; }

        // --- Kolon ayağı
        public double TabanLevhaB { get; set; } = 200;       // mm (kare)
        public double TabanLevhaT { get; set; } = 10;        // mm
        public double AnkrajCapi { get; set; } = 12;         // mm
        public string AnkrajSinifi { get; set; } = "8.8";
        public double AnkrajAraligi { get; set; } = 150;     // mm (kare düzen, 4 adet)
        public double AnkrajDerinligi { get; set; } = 120;   // mm, etkin gömme hef
        public bool KimyasalAnkraj { get; set; } = true;
        public string Beton { get; set; } = "C25";
        public double DosemeKalinligi { get; set; } = 150; // mm, mevcut betonarme döşeme (ankraj için)
        public double StokBoyu { get; set; } = 6.0;       // m, kutu profil ticari boyu (aşık ekleri mertek üzerinde)
        public double KaynakA { get; set; } = 3;             // mm, köşe kaynağı kalınlığı (boğaz)

        public List<string> EkPdfler { get; set; } = new();
        /// <summary>Kaplama katmanları; boş değilse KaplamaYuku bunların toplamıdır.</summary>
        public List<KaplamaKatmani> Katmanlar { get; set; } = new();
        public double KaplamaToplami => Katmanlar.Count > 0 ? KaplamaKatalogu.Toplam(Katmanlar) : KaplamaYuku;

        public CatiGirdi Kopya() => JsonSerializer.Deserialize<CatiGirdi>(JsonSerializer.Serialize(this));
    }

    /// <summary>Çapraz hattı: XBoyunca = true → y = C aks hattı (x doğrultusunda dikme sırası); false → x = C.</summary>
    public sealed class CaprazHat
    {
        public bool XBoyunca { get; set; }
        public double C { get; set; }
    }

    /// <summary>Bir çatı yüzeyinin eğimi: yüzey, saçak çizgisi Eksen = C olan ve Isaret yönünde yükselen düzlemdir.</summary>
    public sealed class YuzeyEgim
    {
        public string Eksen { get; set; } = "x";
        public double C { get; set; }
        public int Isaret { get; set; } = 1;
        public double Egim { get; set; }   // %
        /// <summary>Parapet bandı yüzeyi (eğim oranı bant eğimine göre).</summary>
        public bool Bant { get; set; }
    }

    /// <summary>%APPDATA%\CelikCati altında son girdiler ve proje bazında kayıtlar.</summary>
    public static class CatiDepo
    {
        public static string Klasor
        {
            get
            {
                var k = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CelikCati");
                Directory.CreateDirectory(k);
                return k;
            }
        }

        private static readonly JsonSerializerOptions Js = new() { WriteIndented = true };
        private static string SonYol => Path.Combine(Klasor, "son-girdi.json");

        public static CatiGirdi SonGirdiyiOku()
        {
            try { if (File.Exists(SonYol)) return JsonSerializer.Deserialize<CatiGirdi>(File.ReadAllText(SonYol)) ?? new CatiGirdi(); } catch { }
            return new CatiGirdi();
        }

        public static void SonGirdiyiYaz(CatiGirdi g)
        {
            try { File.WriteAllText(SonYol, JsonSerializer.Serialize(g, Js)); } catch { }
        }

        public static string ProjeYolu(string dwg, string blok)
        {
            var b = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(dwg).ToUpperInvariant() + "|" + (blok ?? "").Trim().ToUpperInvariant()));
            var k = Path.Combine(Klasor, "projeler");
            Directory.CreateDirectory(k);
            return Path.Combine(k, Convert.ToHexString(b)[..16] + ".json");
        }

        public static CatiGirdi ProjeOku(string dwg, string blok)
        {
            try { var y = ProjeYolu(dwg, blok); if (File.Exists(y)) return JsonSerializer.Deserialize<CatiGirdi>(File.ReadAllText(y)); } catch { }
            return null;
        }

        public static void ProjeYaz(CatiGirdi g)
        {
            if (string.IsNullOrWhiteSpace(g.DwgYolu) || !File.Exists(g.DwgYolu)) return;
            try { File.WriteAllText(ProjeYolu(g.DwgYolu, g.Blok), JsonSerializer.Serialize(g, Js)); } catch { }
        }
    }
}
