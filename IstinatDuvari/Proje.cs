using System.Text.Json;

namespace IstinatDuvari
{
    /// <summary>Bir duvar kesiti (ör. "3M"): kendi girdisi ve plandaki toplam boyu.</summary>
    public sealed class KesitKaydi
    {
        public string Ad { get; set; } = "1";
        /// <summary>Plandaki toplam duvar boyu (m); metraj ve kesit başlığı için.</summary>
        public double Boy { get; set; }
        /// <summary>Plandaki görünen yükseklik (ön zeminden duvar tepesine, m); plan katmanından gelir.</summary>
        public double GorunenYuk { get; set; }
        public DuvarGirdi G { get; set; } = new();
    }

    /// <summary>Proje: kesitler ve (varsa) vaziyet planı. JSON olarak kaydedilir.</summary>
    public sealed class IstinatProje
    {
        public List<KesitKaydi> Kesitler { get; set; } = new();
        public PlanVeri Plan { get; set; }

        public static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IncludeFields = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };

        public string Kaydet() => JsonSerializer.Serialize(this, Json);

        /// <summary>Proje dosyası ya da (eski) tek kesit girdisi okunur.</summary>
        public static IstinatProje Oku(string metin)
        {
            using (var d = JsonDocument.Parse(metin))
                if (d.RootElement.TryGetProperty("Kesitler", out _))
                {
                    var p = JsonSerializer.Deserialize<IstinatProje>(metin, Json);
                    if (p.Kesitler.Count == 0) p.Kesitler.Add(new KesitKaydi());
                    return p;
                }
            var g = JsonSerializer.Deserialize<DuvarGirdi>(metin, Json);
            return new IstinatProje { Kesitler = { new KesitKaydi { Ad = KesitAdi(g.H - g.OnDolgu), G = g } } };
        }

        public static string KesitAdi(double gorunen) => $"{gorunen.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}M";

        /// <summary>
        /// Plandan gelen yükseklik için kesit girdisi: şablondaki zemin / malzeme verileri korunur, ön dolgu = temel + 50 cm (örnek pafta),
        /// H = görünen yükseklik + ön dolgu; boyutlar "Boyut Öner" ile bulunur.
        /// </summary>
        public static DuvarGirdi KesitGirdisi(DuvarGirdi sablon, double gorunen)
        {
            var g = sablon.Kopya();
            g.TepeKal = Math.Max(0.25, Math.Ceiling(gorunen / 15 * 20 - 1e-9) / 20);
            g.TabanKal = g.TepeKal;
            g.Guse = 0; g.UstPay = 0;
            for (int i = 0; i < 3; i++)
            {
                g.OnDolgu = g.TemelKal + 0.5;
                g.H = Math.Round(gorunen + g.OnDolgu, 3);
                try { g = DuvarHesap.Oner(g, out _); g.TepeKal = g.TabanKal; } catch { break; }   // örnek pafta: sabit kalınlıklı gövde
                if (Math.Abs(g.OnDolgu - (g.TemelKal + 0.5)) < 1e-6) break;
            }
            g.OnDolgu = g.TemelKal + 0.5; g.H = Math.Round(gorunen + g.OnDolgu, 3);
            g.OnZeminKot = 0;
            return g;
        }
    }
}
