namespace CelikPrefabrik
{
    /// <summary>
    /// Kaplama katalogları: her seçenek katman katman tanımlanır (kN/m²); birim ağırlık katmanların toplamıdır. İlk seçenek varsayılandır.
    /// Birim ağırlıklar TS ISO 9194 / TS EN 1991-1-1 yoğunluklarından ve tipik ürün ağırlıklarından alınmıştır.
    /// </summary>
    public static class Kaplamalar
    {
        public sealed record Secenek(string Ad, (string Katman, double Yuk)[] Katmanlar)
        {
            public double Yuk => Math.Round(Katmanlar.Sum(k => k.Yuk), 3);
        }
        private static Secenek S(string ad, params (string, double)[] k) => new(ad, k);

        public static readonly Secenek[] CatiListe =
        {
            S("Sandviç panel 50 mm (çift sac, poliüretan dolgulu)", ("Çift yüzü 0,5 mm boyalı sac, 50 mm poliüretan dolgulu sandviç panel", 0.11), ("Bağlantı elemanları, mahya / saçak sacları", 0.01)),
            S("Yalıtımlı kenet çatı (kenet sac + taş yünü 10 cm + OSB 15 mm)", ("Kenetli boyalı galvaniz / alüminyum sac 0,6 mm + klipsler", 0.07), ("Taş yünü 10 cm (70 kg/m³)", 0.07), ("Buhar kesici ve su yalıtım örtüsü", 0.01), ("OSB 15 mm (650 kg/m³)", 0.10)),
            S("Sandviç panel 80 mm (çift sac, taş yünü dolgulu)", ("Çift yüzü 0,5 mm boyalı sac, 80 mm taş yünü dolgulu sandviç panel", 0.18), ("Bağlantı elemanları, mahya / saçak sacları", 0.02)),
            S("Metal kiremit + OSB 11 mm + su yalıtım örtüsü", ("Metal kiremit 0,5 mm (taş kaplamalı / boyalı)", 0.07), ("Çıta ve bağlantı elemanları", 0.02), ("Su yalıtım örtüsü", 0.01), ("OSB 11 mm (650 kg/m³)", 0.07), ("Bindirme ve aksesuar payı", 0.01)),
            S("Shingle + OSB 15 mm + su yalıtım örtüsü", ("Bitümlü shingle (iki kat bindirmeli)", 0.12), ("Su yalıtım örtüsü", 0.02), ("OSB 15 mm (650 kg/m³)", 0.10), ("Bağlantı ve aksesuar payı", 0.01)),
            S("Trapez sac 0,5 mm + yalıtım şiltesi", ("Trapez sac 0,5 mm", 0.05), ("Cam yünü şilte 10 cm (14 kg/m³) + buhar kesici", 0.03), ("Bağlantı elemanları, aksesuar sacları", 0.02)),
            S("Kil kiremit + çıta + OSB 11 mm", ("Kil kiremit (Marsilya tipi)", 0.45), ("Kiremit çıtası ve baskı çıtası", 0.05), ("Su yalıtım örtüsü", 0.02), ("OSB 11 mm (650 kg/m³)", 0.07), ("Bağlantı payı", 0.01)),
        };
        public static readonly Secenek[] TavanListe =
        {
            S("OSB 11 mm + alçı levha 12,5 mm, üstünde taş yünü 12 cm", ("Taş yünü 12 cm (50 kg/m³), tavan üstüne serili", 0.06), ("OSB 11 mm (650 kg/m³) — yalıtımı taşır, tavana rijitlik verir", 0.07), ("Alçı levha 12,5 mm (≈ 9 kg/m²)", 0.09), ("Tavan çıtası (C / Ω profil, 600 mm)", 0.03), ("Buhar kesici, derz, boya", 0.01), ("Aydınlatma / tesisat payı", 0.02)),
            S("Çift alçı levha 2×12,5 mm, üstünde taş yünü 10 cm", ("Taş yünü 10 cm (50 kg/m³)", 0.05), ("Alçı levha 2 × 12,5 mm (≈ 18 kg/m²)", 0.18), ("Tavan çıtası (C / Ω profil, 400 mm)", 0.04), ("Buhar kesici, derz, boya", 0.01), ("Aydınlatma / tesisat payı", 0.02)),
            S("Alçı levha 12,5 mm, üstünde taş yünü 10 cm", ("Taş yünü 10 cm (50 kg/m³)", 0.05), ("Alçı levha 12,5 mm (≈ 9 kg/m²)", 0.09), ("Tavan çıtası (C / Ω profil, 400 mm)", 0.03), ("Buhar kesici, derz, boya", 0.01), ("Aydınlatma / tesisat payı", 0.02)),
            S("Tavan yok (yalnız makas)", ("Tavan kaplaması yok", 0.0)),
        };
        public static readonly Secenek[] DisDuvarListe =
        {
            S("Betopan 12 mm + taş yünü dolgu + OSB 11 mm + alçı levha 12,5 mm", ("Çimento esaslı yonga levha (betopan) 12 mm (1350 kg/m³) + dış boya", 0.17), ("Nefes alan su yalıtım örtüsü", 0.01), ("Taş yünü, dikme arası dolgu (50 kg/m³)", 0.07), ("OSB 11 mm (iç yüz)", 0.07), ("Alçı levha 12,5 mm + derz + boya", 0.10)),
            S("Fibercement 10 mm + OSB 11 mm + taş yünü dolgu + alçı levha 2×12,5 mm", ("Lifli çimento (fibercement) levha 10 mm + alt çıta", 0.18), ("Nefes alan su yalıtım örtüsü", 0.01), ("OSB 11 mm", 0.07), ("Taş yünü, dikme arası dolgu", 0.06), ("Alçı levha 2 × 12,5 mm", 0.18)),
            S("Sıvalı EPS mantolama + OSB 11 mm + taş yünü dolgu + alçı levha 2×12,5 mm", ("EPS 5 cm + fileli ince sıva + dekoratif kaplama", 0.23), ("Nefes alan su yalıtım örtüsü", 0.01), ("OSB 11 mm", 0.07), ("Taş yünü, dikme arası dolgu", 0.06), ("Alçı levha 2 × 12,5 mm", 0.18)),
            S("Metal cephe kaplaması + OSB 11 mm + taş yünü dolgu + alçı levha", ("Metal cephe kaplaması (sinüs / kaset) + alt konstrüksiyon", 0.14), ("Nefes alan su yalıtım örtüsü", 0.01), ("OSB 11 mm", 0.07), ("Taş yünü, dikme arası dolgu", 0.06), ("Alçı levha 12,5 mm + boya", 0.12)),
            S("Taş / tuğla kaplama (yapıştırma) + betopan 12 mm + taş yünü + alçı levha", ("Yapıştırma taş / tuğla kaplama 2 cm + yapıştırıcı", 0.48), ("Çimento esaslı yonga levha 12 mm", 0.16), ("Taş yünü, dikme arası dolgu", 0.06), ("Alçı levha 12,5 mm + boya", 0.15)),
        };
        public static readonly Secenek[] IcDuvarListe =
        {
            S("İki yüzde OSB 11 mm + alçı levha 12,5 mm, arası taş yünü", ("OSB 2 × 11 mm (iki yüzde)", 0.14), ("Alçı levha 2 × 12,5 mm (iki yüzde birer kat)", 0.18), ("Taş yünü, dikme arası (50 kg/m³)", 0.04), ("Derz, macun, boya", 0.02)),
            S("İki yüzde çift alçı levha 2×12,5 mm, arası taş yünü", ("Alçı levha 4 × 12,5 mm (iki yüzde ikişer kat)", 0.36), ("Taş yünü, dikme arası", 0.05), ("Derz, macun, boya", 0.04)),
            S("İki yüzde tek alçı levha 12,5 mm, arası taş yünü", ("Alçı levha 2 × 12,5 mm (iki yüzde birer kat)", 0.18), ("Taş yünü, dikme arası", 0.05), ("Derz, macun, boya", 0.02)),
            S("İki yüzde betopan 12 mm, arası taş yünü (ıslak hacim)", ("Çimento esaslı yonga levha 2 × 12 mm", 0.32), ("Taş yünü, dikme arası", 0.05), ("Su yalıtımı, yapıştırıcı payı", 0.03)),
        };

        // eski kullanım biçimi (ad, yük)
        public static (string Ad, double Yuk)[] Cati => CatiListe.Select(s => (s.Ad, s.Yuk)).ToArray();
        public static (string Ad, double Yuk)[] Tavan => TavanListe.Select(s => (s.Ad, s.Yuk)).ToArray();
        public static (string Ad, double Yuk)[] DisDuvar => DisDuvarListe.Select(s => (s.Ad, s.Yuk)).ToArray();
        public static (string Ad, double Yuk)[] IcDuvar => IcDuvarListe.Select(s => (s.Ad, s.Yuk)).ToArray();
        public static (string Ad, double Yuk) Bul((string Ad, double Yuk)[] l, string ad) { foreach (var k in l) if (k.Ad == ad) return k; return l[0]; }
        public static string[] Adlar((string Ad, double Yuk)[] l) => l.Select(k => k.Ad).ToArray();
        /// <summary>Seçeneğin katman dökümü (ad bulunamazsa listenin ilk seçeneği).</summary>
        public static Secenek Ayrinti(Secenek[] l, string ad) => l.FirstOrDefault(s => s.Ad == ad) ?? l[0];
    }
}
