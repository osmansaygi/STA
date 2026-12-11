using GesRaporu;

namespace CelikCati
{
    /// <summary>Mimari çatı planı ile çelik çatının yerel ekseni (x eğim, y aşık doğrultusu, m) arasındaki dönüşüm.</summary>
    public static class MimariYerlesim
    {
        /// <summary>
        /// Mimari çatı planından saçak çokgenlerini bulur ve girdiye yazar (kırma çatı). Çokgen bulunamazsa çatı tipi değiştirilmez,
        /// plan sınır dikdörtgeni önerilir (eğim kısa kenar doğrultusunda). Dönen MimariCati altlık çizimi ve denetim içindir.
        /// </summary>
        public static MimariCati Uygula(CatiGirdi g, DwgBilgi.PlanCizimi plan, MimariCati hazir = null)
        {
            var mim = hazir ?? MimariCati.Bul(plan);
            if (mim == null) return null;
            g.Dosemeler = mim.Dosemeler.Select(c => c.Select(p => new[] { p.X, p.Y }).ToList()).ToList();
            g.Parapetler = mim.Parapetler.Select(c => c.Select(p => new[] { p.X, p.Y }).ToList()).ToList();
            g.ParapetKotlari = mim.ParapetKotlari.Select(q => q is { } z ? new[] { z.V, z.X, z.Y } : new double[0]).ToList();
            g.Oluklar = mim.Oluklar.Select(c => c.Select(p => new[] { p.X, p.Y }).ToList()).ToList();
            g.Inisler = mim.Inisler.Select(p => new[] { p.X, p.Y }).ToList();
            if (mim.Cokgenler.Count > 0)
            {
                g.Tip = CatiTipi.Kirma;
                g.Cokgenler = mim.Cokgenler.Select(c => c.Select(p => new[] { p.X, p.Y }).ToList()).ToList();
                g.IcSacaklar = mim.IcSacaklar.Select(c => c.Select(p => new[] { p.X, p.Y }).ToList()).ToList();
                double x0 = mim.Cokgenler.SelectMany(c => c).Min(p => p.X), x1 = mim.Cokgenler.SelectMany(c => c).Max(p => p.X);
                double y0 = mim.Cokgenler.SelectMany(c => c).Min(p => p.Y), y1 = mim.Cokgenler.SelectMany(c => c).Max(p => p.Y);
                g.PlanX = Math.Round(x1 - x0, 2); g.PlanY = Math.Round(y1 - y0, 2); g.PlanOrjinX = Math.Round(x0, 2); g.PlanOrjinY = Math.Round(y0, 2);
                try { mim.UyumHesapla(CatiYuzey.Olustur(mim.Cokgenler, null, mim.IcSacaklar)); } catch { }
            }
            else
            {
                g.Cokgenler = new(); g.IcSacaklar = new();
                double w = mim.Cizgiler.Max(c => Math.Max(c.X1, c.X2)), h = mim.Cizgiler.Max(c => Math.Max(c.Y1, c.Y2));
                g.PlanX = Math.Round(w, 2); g.PlanY = Math.Round(h, 2); g.PlanOrjinX = 0; g.PlanOrjinY = 0;
                g.EgimYDogrultusunda = h < w;
                mim.Notlar.Add("Mimari çatı planında kırım/dere çizgilerinden kapalı bir saçak çokgeni çıkarılamadı; çatı tipini ve boyutlarını elle belirleyin.");
            }
            return mim;
        }

        /// <summary>Mimari kesit/görünüşlerdeki etiketli kotlar: "+26.65(MAHYA)", "+23.90(SAÇAK)", "+24.60(PARAPET)".</summary>
        public static (double? Mahya, double? Sacak, double? Parapet) Kotlar(DwgBilgi b)
        {
            var rx = new System.Text.RegularExpressions.Regex(@"([+\-]?)\s*(\d{1,3}[.,]\d{1,2})\s*\(?\s*(MAHYA|SAÇAK|SACAK|PARAPET)");
            var bul = new Dictionary<string, List<double>>();
            foreach (var y in b.Yazilar)
            {
                var m = rx.Match((y.Metin ?? "").ToUpper(new System.Globalization.CultureInfo("tr-TR")));
                if (!m.Success) continue;
                double v = double.Parse(m.Groups[2].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * (m.Groups[1].Value == "-" ? -1 : 1);
                string ad = m.Groups[3].Value == "SACAK" ? "SAÇAK" : m.Groups[3].Value;
                if (!bul.TryGetValue(ad, out var l)) bul[ad] = l = new List<double>();
                l.Add(v);
            }
            double? Sik(string ad) => bul.TryGetValue(ad, out var l) ? l.GroupBy(v => v).OrderByDescending(x => x.Count()).ThenByDescending(x => x.Key).First().Key : null;
            return (bul.TryGetValue("MAHYA", out var mh) ? mh.Max() : null, Sik("SAÇAK"), Sik("PARAPET"));
        }

        /// <summary>
        /// Kesitteki mahya ve saçak kotlarından saçakta mertek alt kotunu belirler: z0 = (mahya − saçak) − eğim × en uzak saçak mesafesi.
        /// Sonuç 0–1,20 m aralığında ise girdiye yazılır; değilse eğim/kot uyuşmazlığı notu döner.
        /// </summary>
        public static string KotlariUygula(CatiGirdi g, DwgBilgi b)
        {
            var (mahya, sacak, parapet) = Kotlar(b);
            if (mahya == null || sacak == null) return "Kesitte etiketli MAHYA/SAÇAK kotu bulunamadı; saçakta mertek alt kotunu girin.";
            return KotlariUygula(g, mahya, sacak, parapet, "Kesit kotları: mahya", "saçak");
        }

        /// <summary>BEYKENT katmanlı çatı planındaki mahya ve alt döşeme kotları.</summary>
        public static string KotlariUygula(CatiGirdi g, KatmanliCati k)
        {
            if (k == null) return "";
            g.ParapetKotu = k.ParapetKotu ?? 0;
            if (k.OlukDerinligi is double od) g.OlukDerinligi = od;
            string po = "";
            if (k.Parapetler.Count > 0 || k.Oluklar.Count > 0)
                po = $" Parapet: {k.Parapetler.Count} çizgi" + (k.ParapetKotu != null ? $" (üst kotu +{k.ParapetKotu:0.00})" : " (üst kotu yazılmamış)") + $"; sac oluk: {k.Oluklar.Count} çizgi, {k.Inisler.Count} iniş borusu.";
            if (k.MahyaKotu == null || k.DosemeKotu == null) return "Çatı planında mahya ve alt döşeme kotu (KOT YAZI katmanı) bulunamadı; saçakta mertek alt kotunu girin." + po;
            return KotlariUygula(g, k.MahyaKotu, k.DosemeKotu, k.ParapetKotu, "Çatı planı kotları: mahya", "alt döşeme") + po;
        }

        private static string KotlariUygula(CatiGirdi g, double? mahya, double? sacak, double? parapet, string bas, string sacakAdi)
        {
            double dMax;
            try { dMax = Geometri.YuzeyKur(g).DMax; } catch { return ""; }
            // mimari mahya kotu = aşık üstünden geçen hattın mahyadaki kesişimi: mertek altı, (mertek + aşık) / cos α kadar aşağıdadır
            double pay = ((Profiller.Bul(g.MertekProfil)?.H ?? 0) + (Profiller.Bul(g.AsikProfil)?.H ?? 0)) / 1000 / Math.Cos(Math.Atan(g.EgimYuzde / 100));
            double fark = mahya.Value - sacak.Value, z0 = fark - pay - g.EgimYuzde / 100 * dMax;
            string kot = $"{bas} +{mahya:0.00}, {sacakAdi} +{sacak:0.00}" + (parapet != null ? $", parapet +{parapet:0.00}" : "") + $" (mahya − {sacakAdi} = {fark:0.00} m). ";
            if (z0 < -0.05 || z0 > 1.20)
                return kot + $"UYUŞMAZLIK: %{g.EgimYuzde:0.#} eğim ve {dMax:0.00} m saçak–mahya mesafesi {g.EgimYuzde / 100 * dMax:0.00} m yükselme veriyor; eğimi veya saçak çokgenini kontrol edin.";
            g.KolonMinBoy = Math.Round(Math.Max(z0, 0), 2);
            g.MahyaKotu = Math.Round(fark, 2);
            g.BinaYuksekligi = sacak.Value;   // döşeme üst kotu = kesitteki saçak kotu (kotlar bu değere göre yazılır)
            string bant = "";
            if (parapet != null && g.IcSacaklar.Count > 0)
            {
                // parapet bandı: üst kotu kesitteki parapet kotu; önce çatı eğimiyle dene, başlangıç kotu eksi çıkarsa 10 cm başlangıçla eğimi hesapla
                double db = Geometri.YuzeyKur(g).DMaxBant, hp = parapet.Value - sacak.Value;
                if (db > 0.05 && hp > 0)
                {
                    double zb = hp - g.EgimYuzde / 100 * db;
                    if (zb >= 0.05) { g.BantEgimYuzde = g.EgimYuzde; g.BantBaslangic = Math.Round(zb, 2); }
                    else { g.BantBaslangic = Math.Min(0.10, Math.Round(hp / 2, 2)); g.BantEgimYuzde = Math.Round((hp - g.BantBaslangic) / db * 100, 1); }
                    bant = $" Parapet bandı: genişlik {db:0.00} m, dere kenarında {g.BantBaslangic:0.00} m, eğim %{g.BantEgimYuzde:0.#} → üst kot kesitteki parapetle aynı (+{hp:0.00} m).";
                }
            }
            return kot + $"Mahya kotu +{g.MahyaKotu:0.00} m aşık üstü hattının mahyadaki kesişimi alındı; saçakta mertek alt kotu {g.KolonMinBoy:0.00} m (kesitler değişince yeniden hesaplanır)." +
                   bant;
        }

        private static string Satir(List<double[]> p) => string.Join("; ", p.Select(q => FormattableString.Invariant($"{q[0]:0.##},{q[1]:0.##}")));

        /// <summary>Her satır bir çokgen; "ic:" ile başlayan satır iç saçak hattıdır (gizli dere, dışı ters eğimli parapet bandı).</summary>
        public static string CokgenMetni(List<List<double[]>> c, List<List<double[]>> ic = null) =>
            string.Join(Environment.NewLine, (c ?? new()).Select(Satir).Concat((ic ?? new()).Select(p => "ic: " + Satir(p))));

        /// <summary>"x,y; x,y; …" satırlarından çokgenler (her satır bir çokgen; iç avlu ayrı satır).</summary>
        public static List<List<double[]>> CokgenOku(string metin, out List<List<double[]>> icSacak)
        {
            var sonuc = new List<List<double[]>>();
            icSacak = new List<List<double[]>>();
            foreach (var ham in (metin ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                bool ic = ham.TrimStart().StartsWith("ic:", StringComparison.OrdinalIgnoreCase);
                var satir = ic ? ham.TrimStart()[3..] : ham;
                var c = new List<double[]>();
                foreach (var n in satir.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var p = n.Trim().Split(',');
                    if (p.Length != 2) continue;
                    c.Add(new[] { double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) });
                }
                if (c.Count >= 4) (ic ? icSacak : sonuc).Add(c); else if (c.Count > 0) throw new FormatException("Çokgen en az 4 köşeli olmalı.");
            }
            return sonuc;
        }

        /// <summary>
        /// Mimari çatı planından eğim (%): pafta içindeki "%8", "% 33", "8%", "EĞİM %10", "30°" yazılarının en sık geçeni;
        /// bulunamazsa mahya kotu ile en düşük kot farkından (DwgBilgi.EgimTahmini). Kaynak açıklaması döner.
        /// </summary>
        public static double? Egim(DwgBilgi b, DwgBilgi.PlanCizimi plan, out string kaynak)
        {
            kaynak = null;
            if (b == null || plan == null) return null;
            var yuzde = new List<double>();
            var derece = new List<double>();
            var rx = new System.Text.RegularExpressions.Regex(@"%\s*(\d{1,3}(?:[.,]\d{1,2})?)(?!\d)|(?<![\d.,])(\d{1,3}(?:[.,]\d{1,2})?)\s*%(?!%)");
            var rd = new System.Text.RegularExpressions.Regex(@"(?<![\d.,])(\d{1,2}(?:[.,]\d)?)\s*(?:°|%%[dD])");
            foreach (var y in b.Yazilar)
            {
                if (y.X < plan.MinX || y.X > plan.MaxX || y.Y < plan.MinY || y.Y > plan.MaxY) continue;
                var m = (y.Metin ?? "").Replace("%%d", "°").Replace("%%D", "°");
                if (m.Contains("%%")) m = m.Replace("%%U", "").Replace("%%u", "").Replace("%%O", "").Replace("%%o", "");
                foreach (System.Text.RegularExpressions.Match k in rx.Matches(m))
                {
                    var s = (k.Groups[1].Success ? k.Groups[1].Value : k.Groups[2].Value).Replace(',', '.');
                    if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v >= 1 && v <= 100) yuzde.Add(v);
                }
                foreach (System.Text.RegularExpressions.Match k in rd.Matches(m))
                    if (double.TryParse(k.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) && v >= 1 && v <= 45) derece.Add(v);
            }
            if (yuzde.Count > 0)
            {
                var en = yuzde.GroupBy(v => v).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).First();
                kaynak = $"çatı planındaki eğim yazısı (%{en.Key:0.##}, {en.Count()} yerde)";
                return en.Key;
            }
            if (derece.Count > 0)
            {
                var en = derece.GroupBy(v => v).OrderByDescending(x => x.Count()).First();
                kaynak = $"çatı planındaki açı yazısı ({en.Key:0.#}°)";
                return Math.Round(Math.Tan(en.Key * Math.PI / 180) * 100, 1);
            }
            var a = b.EgimTahmini(plan);
            if (a != null) { kaynak = "mahya ve saçak kotlarından"; return Math.Round(Math.Tan(a.Value * Math.PI / 180) * 100, 1); }
            return null;
        }

        /// <summary>Mimari çizgileri çatı yerel eksenine (m) taşır.</summary>
        public static IEnumerable<(double X1, double Y1, double X2, double Y2, bool Kalin)> Cizgiler(CatiGirdi g, DwgBilgi.PlanCizimi plan)
        {
            if (plan == null) yield break;
            double bm = plan.BirimMetre;
            (double, double) T(double x, double y) => g.EgimYDogrultusunda
                ? ((y - plan.MinY) * bm - g.PlanOrjinX, (plan.MaxX - x) * bm - g.PlanOrjinY)
                : ((x - plan.MinX) * bm - g.PlanOrjinX, (y - plan.MinY) * bm - g.PlanOrjinY);
            foreach (var c in plan.Cizgiler)
            {
                var (a, b) = T(c.X1, c.Y1); var (d, e) = T(c.X2, c.Y2);
                yield return (a, b, d, e, c.Kalin);
            }
        }
    }
}
