using Beykent.Proje;

namespace KaziRaporu
{
    /// <summary>
    /// Proje kartı (PROJE.json) bağlantısı. Kart varsa ortak bilgiler (yer, yapı denetim, şantiye şefi, müellif) karttan gelir;
    /// kart yoksa program eskisi gibi çalışır. Kazıya özel girdiler (kotlar, şev, çalışma payı) kartta tutulmaz.
    /// </summary>
    public static class KartBaglantisi
    {
        public const string ProgramAdi = "Kazı Raporu";

        /// <summary>Karttaki dolu ortak alanları girdiye uygular (öncelik: kart &gt; DWG okuması &gt; eski kayıt).</summary>
        public static void KarttanAl(Girdi g, string dosya, List<string> notlar)
        {
            g.KartYolu = "";
            KartiGuncelle(dosya, notlar);
            var k = ProjeKarti.Bul(dosya);
            if (k == null) return;
            g.KartYolu = k.Yol;
            int n = 0;
            void Al(string anahtar, Action<string> ver) { var v = k.Al(anahtar); if (v.Length > 0) { ver(v); n++; } }
            Al("Kimlik.Il", v => g.Il = v); Al("Kimlik.Ilce", v => g.Ilce = v); Al("Kimlik.Mahalle", v => g.Mahalle = v);
            Al("Kimlik.Pafta", v => g.Pafta = v); Al("Kimlik.Ada", v => g.Ada = v); Al("Kimlik.Parsel", v => g.Parsel = v);
            Al("Taraflar.YapiDenetim", v => g.YapiDenetim = v);
            Al("Taraflar.SantiyeSefi", v => g.SantiyeSefi = v); Al("Taraflar.SefMeslek", v => g.SefMeslek = v); Al("Taraflar.SefSicil", v => g.SefSicil = v);
            Al("Taraflar.Muellif", v => g.ProjeMuellifi = v); Al("Taraflar.MuellifMeslek", v => g.MuellifMeslek = v); Al("Taraflar.MuellifSicil", v => g.MuellifSicil = v);
            notlar.Add($"Proje kartı: {n} ortak bilgi karttan alındı ({k.Yol}).");
            // Kart başka (eski) bir statik projeden okunmuşsa haber ver: bilgiler eski sürümden kalmış olabilir
            // Çok bloklu işte açık çizim bir bloğun kendi statik projesi olabilir
            string dwgAnahtar = dosya == null ? null : k.Dosyalar.Keys.FirstOrDefault(a => ProjeKarti.DosyaTuru(a) == "StatikDwg" && string.Equals(k.Dosya(a), Path.GetFullPath(dosya), StringComparison.OrdinalIgnoreCase));
            string kartDwg = k.Dosya(dwgAnahtar ?? "StatikDwg");
            if (dosya != null && dosya.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase) && kartDwg.Length > 0
                && !string.Equals(Path.GetFullPath(dosya), kartDwg, StringComparison.OrdinalIgnoreCase))
                notlar.Add($"Dikkat: kart {Path.GetFileName(kartDwg)} dosyasından okunmuş, burada {Path.GetFileName(dosya)} açık. Proje Paneli'nde kaynakları yenileyin.");
            else if (k.DosyaDegisti(dwgAnahtar ?? "StatikDwg"))
                notlar.Add("Dikkat: statik proje karttan sonra değişmiş. Proje Paneli'nde kaynakları yenileyin.");

            // Zemin: yalnız jeoloji belgesi değer vermediyse ve kartta mühendis ONAYLADIYSA (kazı güvenliği hesabına girer)
            if (g.Phi == 0 && g.C == 0)
            {
                bool Onayli(string a) => k.Alan(a) is { Onay: true, Deger.Length: > 0 };
                var z = new List<string>();
                if (Onayli("Zemin.C")) { g.C = k.Sayi("Zemin.C") ?? 0; z.Add("c"); }
                if (Onayli("Zemin.Phi")) { g.Phi = k.Sayi("Zemin.Phi") ?? 0; z.Add("φ"); }
                if (z.Count > 0 && Onayli("Zemin.Gamma")) { g.Gamma = k.Sayi("Zemin.Gamma") ?? g.Gamma; z.Add("γ"); }
                if (z.Count > 0) notlar.Add($"Proje kartı: onaylı zemin değerleri alındı ({string.Join(", ", z)}). Jeoloji belgesiyle karşılaştırın.");
            }
        }

        /// <summary>
        /// Rapor üretilince: kartta boş olan ortak alanlar bu rapordaki değerle dolar; dolu ve farklıysa
        /// "program: Kazı Raporu" adayı olarak kaydedilir (panelde çelişki görünür). Karttaki değer ezilmez.
        /// </summary>
        public static bool KartaYaz(Girdi g, List<string> notlar)
        {
            try
            {
                if (string.IsNullOrEmpty(g.KartYolu) || !File.Exists(g.KartYolu)) return false;
                var k = ProjeKarti.Yukle(g.KartYolu);
                string kaynak = Kaynaklar.Program(ProgramAdi);
                int once = k.DoluSayisi(), celiskiOnce = k.Celiskiler().Count;
                void Yaz(string anahtar, string v) => k.Oner(anahtar, v, kaynak);
                Yaz("Kimlik.Il", g.Il); Yaz("Kimlik.Ilce", g.Ilce); Yaz("Kimlik.Mahalle", g.Mahalle);
                Yaz("Kimlik.Pafta", g.Pafta); Yaz("Kimlik.Ada", g.Ada); Yaz("Kimlik.Parsel", g.Parsel);
                Yaz("Taraflar.YapiDenetim", g.YapiDenetim);
                Yaz("Taraflar.SantiyeSefi", g.SantiyeSefi); Yaz("Taraflar.SefMeslek", g.SefMeslek); Yaz("Taraflar.SefSicil", g.SefSicil);
                k.Kaydet();
                int yeni = k.DoluSayisi() - once, celiski = k.Celiskiler().Count - celiskiOnce;
                if (yeni > 0) notlar.Add($"Proje kartı: {yeni} boş alan bu rapordaki bilgiyle dolduruldu.");
                if (celiski > 0) notlar.Add($"Proje kartı: {celiski} alan karttakinden farklı girildi; Proje Paneli'nde çelişki olarak görünür.");
                return true;
            }
            catch (Exception ex) { notlar.Add("Proje kartı güncellenemedi: " + ex.Message); return false; }
        }

        private static string PanelExe => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "ProjePaneli", "bin", "Uygulama", "ProjePaneli.exe"));

        /// <summary>
        /// Kartı kendiliğinden güncel tutar: kart yoksa proje kökünde oluşturulur, yeni gelen / yenilenen kaynak (ST4, DWG, etüt) varsa
        /// yeniden okunur. Proje Paneli arayüzsüz çalıştırılır; mühendisin bir şey yapması gerekmez. Panel yoksa ya da proje kökü
        /// bulunamazsa sessizce geçilir (program kartsız çalışır).
        /// </summary>
        public static void KartiGuncelle(string dosya, List<string> notlar)
        {
            try
            {
                if (string.IsNullOrEmpty(dosya) || !File.Exists(PanelExe) || Environment.GetEnvironmentVariable("KAZI_KART_OTO") == "0") return;
                string cikti = Path.Combine(Path.GetTempPath(), "projekarti_" + Guid.NewGuid().ToString("N") + ".txt");
                var psi = new System.Diagnostics.ProcessStartInfo(PanelExe) { UseShellExecute = false, CreateNoWindow = true };
                psi.ArgumentList.Add("--guncelle"); psi.ArgumentList.Add(dosya); psi.ArgumentList.Add(cikti);
                using var p = System.Diagnostics.Process.Start(psi);
                if (!p.WaitForExit(180_000)) { notlar.Add("Proje kartı güncellemesi uzun sürdü; karttaki mevcut bilgiler kullanıldı."); return; }
                if (File.Exists(cikti))
                {
                    foreach (var s in File.ReadAllLines(cikti)) if (s.Trim().Length > 0) notlar.Add("Proje kartı: " + s);
                    File.Delete(cikti);
                }
            }
            catch (Exception ex) { notlar.Add("Proje kartı güncellenemedi: " + ex.Message); }
        }

        /// <summary>Proje Paneli'ni açar (kart varsa o klasörle).</summary>
        public static bool PaneliAc(string kartYolu)
        {
            // …\KaziRaporu\bin\Uygulama\ → …\ProjePaneli\bin\Uygulama\ProjePaneli.exe
            string exe = PanelExe;
            if (!File.Exists(exe)) return false;
            var psi = new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false };
            if (!string.IsNullOrEmpty(kartYolu)) psi.ArgumentList.Add(Path.GetDirectoryName(kartYolu));
            System.Diagnostics.Process.Start(psi);
            return true;
        }
    }
}
