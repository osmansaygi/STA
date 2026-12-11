using System.Text.RegularExpressions;

namespace IstinatDuvari
{
    /// <summary>Elle donatı: kullanıcının seçtiği çap / aralık hesaplanan donatının yerine geçer; kontroller seçilen donatıyla yapılır.</summary>
    public sealed partial class DuvarHesap
    {
        /// <summary>Elle değiştirilebilen donatılar (anahtar, görünen ad).</summary>
        public static readonly (string Anahtar, string Ad)[] ElleAlanlar =
        {
            ("GovdeArka", "Gövde arka yüz düşey (taban / filiz)"),
            ("GovdeUst", "Gövde arka yüz düşey (üst bölüm)"),
            ("GovdeOn", "Gövde ön yüz düşey"),
            ("GovdeYatay", "Gövde yatay (iki yüz)"),
            ("TemelAlt", "Temel alt enine"),
            ("TemelUst", "Temel üst enine"),
            ("TemelBoyunaAlt", "Temel alt boyuna"),
            ("TemelBoyunaUst", "Temel üst boyuna"),
        };

        /// <summary>Programın hesapladığı donatılar (elle seçim yapılmasaydı kullanılacak olanlar). "GovdeUst" için null: kademe yok.</summary>
        public readonly Dictionary<string, Donati> Otomatik = new();

        /// <summary>Hesapta kullanılan (elle ya da hesaplanan) donatı; "GovdeUst" kademe yoksa null.</summary>
        public Donati KullanilanDonati(string key) => key switch
        {
            "GovdeArka" => Govde?.Don,
            "GovdeUst" => UstDonatiAlt > Hk + 1e-6 ? GovdeUstDonati : null,
            "GovdeOn" => GovdeOnDusey,
            "GovdeYatay" => GovdeYatayArka,
            "TemelAlt" => TemelAlt,
            "TemelUst" => TemelUst,
            "TemelBoyunaAlt" => TemelBoyunaAlt,
            "TemelBoyunaUst" => TemelBoyunaUst,
            _ => null,
        };

        /// <summary>"ø16/15", "16/15", "Ø 16 / 15" → donatı; çözülemezse null.</summary>
        public static Donati Coz(string s)
        {
            var m = Regex.Match(s ?? "", @"^\s*[øØΦφ]?\s*(\d{1,2})\s*/\s*(\d{1,2}(?:[.,]\d)?)\s*$");
            if (!m.Success) return null;
            int cap = int.Parse(m.Groups[1].Value); double ara = double.Parse(m.Groups[2].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
            if (Array.IndexOf(TumCaplar, cap) < 0 || ara < 5 || ara > 50) return null;
            return new Donati(cap, ara);
        }

        public bool ElleVar(string anahtar) => G.ElleDonati != null && G.ElleDonati.TryGetValue(anahtar, out var s) && !string.IsNullOrWhiteSpace(s);

        /// <summary>Hesaplanan donatıyı kaydeder; elle seçim varsa onu döndürür (gerekli alan ve en büyük aralık hesaplanandan).</summary>
        private Donati Elle(string anahtar, Donati hesap)
        {
            if (hesap == null || !hesap.Elle) Otomatik[anahtar] = hesap;
            if (!ElleVar(anahtar)) return hesap;
            var d = Coz(G.ElleDonati[anahtar]);
            if (d == null) { Uyarilar.Add($"Elle donatı okunamadı: {G.ElleDonati[anahtar]} ({anahtar}); hesaplanan kullanıldı."); return hesap; }
            var o = Otomatik.GetValueOrDefault(anahtar);
            d.Gerekli = o?.Gerekli ?? 0; d.AraMax = o?.AraMax ?? 30; d.Elle = true;
            return d;
        }

        /// <summary>Tür hesapları ve aralık uyumu sonrası son geçiş: elle seçimler yeniden uygulanır, dağıtma donatıları için alan kontrolü eklenir.</summary>
        private void ElleUygula()
        {
            GovdeOnDusey = Elle("GovdeOn", GovdeOnDusey);
            var y = Elle("GovdeYatay", Buyuk(GovdeYatayArka, GovdeYatayOn));
            if (y != null && y.Elle) GovdeYatayArka = GovdeYatayOn = y;
            TemelBoyunaAlt = Elle("TemelBoyunaAlt", TemelBoyunaAlt);
            TemelBoyunaUst = Elle("TemelBoyunaUst", TemelBoyunaUst);
            TemelAlt = Elle("TemelAlt", TemelAlt);
            TemelUst = Elle("TemelUst", TemelUst);
            foreach (var (d, ad) in new[] { (GovdeOnDusey, "gövde ön yüz düşey"), (GovdeYatayArka, "gövde yatay (her yüz)"), (TemelBoyunaAlt, "temel alt boyuna"), (TemelBoyunaUst, "temel üst boyuna") })
                if (d != null && d.Elle)
                {
                    Kontroller.Add(new Kontrol("Betonarme", $"Elle donatı: {ad} {d} — en az donatı", d.Gerekli, d.As, "cm²/m", "yönetmelik alt sınırı"));
                    if (d.Ara > d.AraMax + 1e-9) Uyarilar.Add($"Elle donatı: {ad} {d} aralığı en büyük aralığı ({d.AraMax:0} cm) aşıyor.");
                }
            foreach (var (d, ad) in new[] { (Govde?.Don, "gövde arka yüz düşey"), (TemelAlt, "temel alt enine"), (TemelUst, "temel üst enine") })
                if (d != null && d.Elle && d.Ara > d.AraMax + 1e-9) Uyarilar.Add($"Elle donatı: {ad} {d} aralığı en büyük aralığı ({d.AraMax:0} cm) aşıyor.");
            // aralık uyumu ya da elle seçim temel enine donatısını değiştirdiyse ampatman eğilme kontrolleri seçilen çubukla yenilenir
            if (G.Payandali || G.Bodrum) return;
            if (Xf > 1e-6) EgilmeYenile(OnAmpKesit, TemelAlt);
            if (B - Xb(Hk) > 1e-6) { EgilmeYenile(ArkaAmpUst, TemelUst); if (ArkaAmpAlt != null && ArkaAmpAlt.Md > 1e-6) EgilmeYenile(ArkaAmpAlt, TemelAlt); }
        }

        private void EgilmeYenile(KesitSonuc s, Donati d)
        {
            if (s == null || d == null || s.Asiri || ReferenceEquals(s.Don, d)) return;
            int i = Kontroller.FindIndex(k => k.Ad.StartsWith(s.Ad + ": eğilme donatısı", StringComparison.Ordinal));
            s.Don = d;
            if (i >= 0) Kontroller[i] = new Kontrol("Betonarme", $"{s.Ad}: eğilme donatısı {d} ({s.Yuz})", s.AsGerekli, d.As, "cm²/m", s.KombM);
        }

        /// <summary>Gövde üst bölüm (kademe) donatısı elle seçildiyse: "yok" kademeyi kaldırır; çap / aralık verildiyse yeterli olduğu en alçak kot aranır.</summary>
        private bool ElleKademe(Donati ana, ref Donati ustD, ref double y0, ref Donati ust2, ref double y1)
        {
            Otomatik["GovdeUst"] = y0 > Hk + 1e-9 ? ustD : null;
            if (!ElleVar("GovdeUst")) return false;
            string s = G.ElleDonati["GovdeUst"].Trim();
            ust2 = null; y1 = double.NaN;
            if (s.Equals("yok", StringComparison.OrdinalIgnoreCase) || s == "-" || s == "—") { ustD = ana; y0 = Hk; return true; }
            var d = Coz(s);
            if (d == null) { Uyarilar.Add($"Elle donatı okunamadı: {s} (gövde üst bölüm); kademe yapılmadı."); ustD = ana; y0 = Hk; return true; }
            d.Elle = true;
            double hs = G.H - Hk;
            for (double y = Hk + 1.0; y <= G.H - 1.0 + 1e-9; y += 0.25)
                if (d.As + 1e-9 >= GovdeAsGerekli(y, d.Cap)) { ustD = d; y0 = y; d.Gerekli = GovdeAsGerekli(y, d.Cap); return true; }
            Uyarilar.Add($"Elle donatı: gövde üst bölüm {d} hiçbir kotta yetmiyor (gövde {hs:0.00} m); kademe yapılmadı.");
            ustD = ana; y0 = Hk; return true;
        }
    }
}
