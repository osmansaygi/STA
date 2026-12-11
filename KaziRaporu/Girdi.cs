using System.Text.Json;

namespace KaziRaporu
{
    /// <summary>Jeoloji raporundan okunan bir blok (paragraf, tablo veya resim) — Ek-1 aynen bu sırayla basılır.</summary>
    public sealed class JeoBlok
    {
        public string Metin { get; set; }            // paragraf
        public bool Kalin { get; set; }
        public int Hiza { get; set; }                // 0 sol/iki yana, 1 orta, 2 sağ
        public List<List<string>> Tablo { get; set; } // tablo satırları
        public byte[] Resim { get; set; }            // kaşe/imza
        public double ResimEnMm { get; set; }
        public double ResimBoyMm { get; set; }
    }

    public sealed class Girdi
    {
        // Dosyalar
        public string StatikDwg { get; set; } = "";
        public string JeolojiDosya { get; set; } = "";
        public List<string> Ekler { get; set; } = new();   // zemin etüt raporu vb. (PDF/DOCX)

        // Proje
        public string Il { get; set; } = "Konya";
        public string Ilce { get; set; } = "";
        public string Mahalle { get; set; } = "";
        public string Pafta { get; set; } = "";
        public string Ada { get; set; } = "";
        public string Parsel { get; set; } = "";
        public string YapiTanimi { get; set; } = "";
        public string ProjeMuellifi { get; set; } = "Osman Saygı";
        public string MuellifMeslek { get; set; } = "İnşaat Mühendisi";
        public string MuellifSicil { get; set; } = "60637";
        public string SantiyeSefi { get; set; } = "";
        public string SefMeslek { get; set; } = "";
        public string SefSicil { get; set; } = "";
        public string YapiDenetim { get; set; } = "";
        public DateTime Tarih { get; set; } = DateTime.Today;

        // Zemin (jeoloji mühendisi)
        public double Gamma { get; set; } = 18.0;   // kN/m³
        public double Phi { get; set; } = 0;        // °
        public double C { get; set; } = 0;          // kPa
        public double GK { get; set; } = 1.5;
        public double SevAcisi { get; set; } = 90;  // jeoloğun kritik yükseklik verdiği şev açısı
        public double HKritik { get; set; }         // o açıdaki emniyetli yükseklik (m)
        public double? Ns { get; set; }             // jeoloğun stabilite katsayısı (bilgi)

        // Kazı
        public double TabiiZemin { get; set; } = 0.0;  // m (±0.00'a göre)
        public double EnDerinKot { get; set; } = -3.0; // temel paftasındaki en alt kot
        public bool GrobetonDahil { get; set; }        // en alt kot grobeton altı mı
        public double Grobeton { get; set; } = 0.10;
        public double TemelKalinligi { get; set; } = 0.60;
        public double CalismaPayi { get; set; } = 0.80;
        public double PalyeGenisligi { get; set; } = 1.00;
        public double SevliKaziAcisi { get; set; } = 70; // jeolog yalnız 90° verdiyse şevli kazı açısı

        public double KaziDerinligi => Math.Round(TabiiZemin - EnDerinKot + (GrobetonDahil ? 0 : Grobeton), 2);

        // Ek-1 jeoloji blokları (kayda girmez, dosyadan okunur)
        [System.Text.Json.Serialization.JsonIgnore] public List<JeoBlok> JeoBloklar { get; set; } = new();
        /// <summary>Bu girdinin okunduğu proje kartı (PROJE.json); yoksa boş. Kaydedilmez.</summary>
        [System.Text.Json.Serialization.JsonIgnore] public string KartYolu { get; set; } = "";

        // ------------------------------------------------------------ kayıt
        private static readonly string Klasor = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KaziRaporu");
        private static readonly JsonSerializerOptions Js = new() { WriteIndented = true };

        private static string ProjeYolu(string dwg)
        {
            var h = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes((dwg ?? "").ToUpperInvariant())))[..16];
            return Path.Combine(Klasor, "projeler", h + ".json");
        }

        public void Kaydet()
        {
            try
            {
                Directory.CreateDirectory(Path.Combine(Klasor, "projeler"));
                File.WriteAllText(ProjeYolu(StatikDwg), JsonSerializer.Serialize(this, Js));
                // Kişi bilgileri sonraki projeler için hatırlanır
                File.WriteAllText(Path.Combine(Klasor, "muellif.json"), JsonSerializer.Serialize(new[] { ProjeMuellifi, MuellifMeslek, MuellifSicil }, Js));
            }
            catch { }
        }

        public static Girdi Yukle(string dwg)
        {
            try
            {
                var p = ProjeYolu(dwg);
                if (File.Exists(p)) return JsonSerializer.Deserialize<Girdi>(File.ReadAllText(p));
            }
            catch { }
            return null;
        }

        public static string[] SonKisiler()
        {
            try
            {
                var p = Path.Combine(Klasor, "muellif.json");
                if (File.Exists(p)) return JsonSerializer.Deserialize<string[]>(File.ReadAllText(p));
            }
            catch { }
            return new[] { "", "", "" };
        }
    }
}
