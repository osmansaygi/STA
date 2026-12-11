using System.Globalization;
using System.Text.RegularExpressions;

namespace CelikPrefabrik
{
    /// <summary>Mimari çatı planından okunan markiz: hangi dış duvarın önünde (Yatay + DisYon), duvar boyunca A0–A1 (mm, plan yerel), duvar dış yüzünden çıkma (mm).</summary>
    public sealed class MarkizOkuma
    {
        public bool Yatay; public int DisYon; public double A0, A1, Cikma;
        public double Gen => A1 - A0;
    }

    public sealed partial class MimariPlan
    {
        /// <summary>Çatı planındaki "EĞİM: %…" yazısı (yoksa null).</summary>
        /// <summary>Mimari kotlar (m, kesit / görünüş yazılarından): döşeme (su basman), saçak, mahya.</summary>
        public double? KotDoseme, KotSacak, KotMahya;
        public double? CatiEgim;
        /// <summary>Çatı planındaki saçak çıkması (duvar dış yüzünden, mm; yoksa null).</summary>
        public double? CatiSacak;
        public List<MarkizOkuma> Markizler = new();

        /// <summary>
        /// Çatı planı okuma: "EĞİM: %…" yazılarının çevresinde, ölçüleri bina + 2 × saçak olan dikdörtgen aranır (plan 1/100, vaziyet 1/200 vb. ölçekli
        /// ve 90° dönük olabilir). Dikdörtgenin dışına taşan, iki ucundan dikdörtgene bağlı kenarlar markizdir; plan yönü markizin altındaki dış kapıya göre seçilir.
        /// </summary>
        private void CatiOku(List<Seg> segler, List<MimariYazi> yazilar)
        {
            // mimari kotlar: "+0.20 Su Basman Kotu", "+3.50 Saçak Kotu", "+5.00 Mahya Kotu" (en sık yazılan değer)
            {
                var rxK = new Regex(@"([±+-]?)\s*(\d+[.,]\d{2})");
                double? Kot(string anahtar)
                {
                    var l = yazilar.Where(y => Regex.IsMatch(y.Metin ?? "", anahtar, RegexOptions.IgnoreCase)).Select(y => rxK.Match(y.Metin)).Where(m => m.Success)
                        .Select(m => (m.Groups[1].Value == "-" ? -1 : 1) * double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture)).Where(v => Math.Abs(v) < 100).ToList();   // mutlak kotlar (1243.59) değil, bağıl kotlar
                    return l.Count == 0 ? null : l.GroupBy(v => v).OrderByDescending(g => g.Count()).First().Key;
                }
                KotDoseme = Kot(@"su\s*basman|s\.\s*b\.\s*k\.?\s*=|döşeme\s*kotu|bitmiş\s*döşeme"); KotSacak = Kot(@"saçak\s*kotu|sacak\s*kotu"); KotMahya = Kot(@"mahya\s*kotu");
                if (KotSacak != null || KotDoseme != null) Okunanlar.Add($"Mimari kesit kotları: döşeme (su basman) {(KotDoseme ?? 0):+0.00;-0.00;±0.00}" + (KotSacak != null ? $", saçak {KotSacak:+0.00}" : ", saçak etiketi yok") + (KotMahya != null ? $", mahya {KotMahya:+0.00}" : "") + " m.");
            }
            try
            {
                double b = BirimMm / 10;   // çizim birimi → cm
                var rxE = new Regex(@"(?:E[ĞG][İIi]M\s*:?|^\s*E)\s*%\s*(\d+(?:[.,]\d+)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);   // "EĞİM: %30" ya da "E %30"
                var egim = new List<(double X, double Y, double V)>();
                foreach (var t in yazilar) { var m = rxE.Match(t.Metin ?? ""); if (m.Success) egim.Add((t.X * b, t.Y * b, double.Parse(m.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture))); }
                if (egim.Count == 0) return;
                // eksenlere paralel çizgiler, aynı doğru üstündekiler birleştirilir
                List<(double C, double A, double B)> Birlestir(IEnumerable<(double C, double A, double B)> l)
                {
                    var s = new List<(double C, double A, double B)>();
                    foreach (var g in l.GroupBy(q => Math.Round(q.C)))
                    {
                        (double C, double A, double B)? son = null;
                        foreach (var q in g.OrderBy(q => q.A))
                        {
                            if (son != null && q.A <= son.Value.B + 1.5) son = (son.Value.C, son.Value.A, Math.Max(son.Value.B, q.B));
                            else { if (son != null) s.Add(son.Value); son = q; }
                        }
                        if (son != null) s.Add(son.Value);
                    }
                    return s;
                }
                double ex0 = egim.Min(e => e.X) - 6000, ex1 = egim.Max(e => e.X) + 6000, ey0 = egim.Min(e => e.Y) - 6000, ey1 = egim.Max(e => e.Y) + 6000;
                var yat = Birlestir(segler.Where(s => !s.Yay && Math.Abs(s.Y1 - s.Y2) * b < 0.3 && Math.Abs(s.X1 - s.X2) * b > 20).Select(s => (s.Y1 * b, Math.Min(s.X1, s.X2) * b, Math.Max(s.X1, s.X2) * b)).Where(q => q.Item2 > ex0 && q.Item3 < ex1));
                var dus = Birlestir(segler.Where(s => !s.Yay && Math.Abs(s.X1 - s.X2) * b < 0.3 && Math.Abs(s.Y1 - s.Y2) * b > 20).Select(s => (s.X1 * b, Math.Min(s.Y1, s.Y2) * b, Math.Max(s.Y1, s.Y2) * b)).Where(q => q.Item2 > ey0 && q.Item3 < ey1));
                double W = Gen / 10, H = Boy / 10;
                (double X0, double Y0, double X1, double Y1, double K, bool Donuk, double Ov, int Yazi)? en = null;
                foreach (double k in new[] { 1, 0.5, 0.25, 0.2, 0.1 })
                    foreach (bool donuk in new[] { false, true })
                    {
                        double we = donuk ? H : W, he = donuk ? W : H, tol = 4 * k + 0.6;
                        foreach (var h1 in yat)
                        {
                            double ov2 = (h1.B - h1.A) / k - we; if (ov2 < -3 || ov2 > 320) continue;
                            double dy = (he + ov2) * k;
                            foreach (var h2 in yat)
                            {
                                if (Math.Abs(h2.C - h1.C - dy) > tol || Math.Abs(h2.A - h1.A) > tol || Math.Abs(h2.B - h1.B) > tol) continue;
                                if (!dus.Any(v => Math.Abs(v.C - h1.A) < tol && v.A < h1.C + tol && v.B > h2.C - tol) || !dus.Any(v => Math.Abs(v.C - h1.B) < tol && v.A < h1.C + tol && v.B > h2.C - tol)) continue;
                                int ny = egim.Count(e => e.X > h1.A && e.X < h1.B && e.Y > h1.C && e.Y < h2.C); if (ny < 2) continue;
                                if (en == null || ny > en.Value.Yazi || (ny == en.Value.Yazi && k > en.Value.K)) en = (h1.A, h1.C, h1.B, h2.C, k, donuk, Math.Max(0, ov2 / 2), ny);
                            }
                        }
                    }
                if (en == null) { CatiEgim = egim.GroupBy(e => e.V).OrderByDescending(g => g.Count()).First().Key; Okunanlar.Add($"Mimari çatı planı: eğim %{CatiEgim:0.#} (yazıdan); çatı dış hattı bulunamadı."); return; }
                var r = en.Value; double kk = r.K;
                CatiEgim = egim.Where(e => e.X > r.X0 && e.X < r.X1 && e.Y > r.Y0 && e.Y < r.Y1).GroupBy(e => e.V).OrderByDescending(g => g.Count()).First().Key;
                CatiSacak = Math.Round(r.Ov) * 10;
                // çatı planı kotları (yalnız çatı dikdörtgeni içindeki salt kot yazıları; kesit kotlarıyla karıştırılmaz): en büyüğü mahya
                {
                    var rxP = new Regex(@"(?:^|;|\s)([±+-])\s*(\d+[.,]\d{2})\s*$");
                    var pk = new List<double>();
                    foreach (var t in yazilar)
                    {
                        double tx = t.X * b, ty = t.Y * b; double pay = 60 * kk; if (tx < r.X0 - pay || tx > r.X1 + pay || ty < r.Y0 - pay || ty > r.Y1 + pay) continue;
                        var m = rxP.Match(t.Metin ?? ""); if (!m.Success) continue;
                        pk.Add((m.Groups[1].Value == "-" ? -1 : 1) * double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture));
                    }
                    if (pk.Count > 0)
                    {
                        double pm = pk.Max();
                        Okunanlar.Add($"Çatı planı kotları: {string.Join(", ", pk.Distinct().OrderBy(v => v).Select(v => v.ToString("+0.00;-0.00", CultureInfo.InvariantCulture)))} (mahya {pm:+0.00}, saçak ucu {pk.Min():+0.00}).");
                        if (KotSacak == null && pk.Min() < pm - 0.3) { KotSacak = pk.Min(); Okunanlar.Add($"Kesitte etiketli saçak kotu yok; saçak kotu çatı planından {KotSacak:+0.00} alındı."); }
                        if (KotMahya == null) KotMahya = pm;
                        else if (Math.Abs(KotMahya.Value - pm) > 0.005) Uyarilar.Add($"Kesitteki mahya kotu ({KotMahya:+0.00}) ile çatı planındaki mahya kotu ({pm:+0.00}) farklı; kesitteki alındı.");
                    }
                }
                // markiz: dikdörtgenin dışında, kenara paralel ve iki ucundan kenara bağlı çizgi
                var ham = new List<(int Nx, int Ny, double Cx, double Cy, double Gen, double Cik)>();   // çatı dikdörtgeni merkezli gerçek cm; (Cx, Cy): markizin duvar tarafındaki orta noktası
                double mx = (r.X0 + r.X1) / 2, my = (r.Y0 + r.Y1) / 2, tl = 4 * kk + 0.6;
                foreach (var h in yat)
                {
                    double L = (h.B - h.A) / kk; if (L < 80 || L > 700 || h.A < r.X0 - tl || h.B > r.X1 + tl) continue;
                    foreach (int yon in new[] { -1, 1 })
                    {
                        double kenar = yon < 0 ? r.Y0 : r.Y1, c = (h.C - kenar) * yon / kk; if (c < 30 || c > 450) continue;
                        double lo = Math.Min(h.C, kenar), hi = Math.Max(h.C, kenar);
                        if (!dus.Any(v => Math.Abs(v.C - h.A) < tl && v.A < lo + tl && v.B > hi - tl) || !dus.Any(v => Math.Abs(v.C - h.B) < tl && v.A < lo + tl && v.B > hi - tl)) continue;
                        ham.Add((0, yon, ((h.A + h.B) / 2 - mx) / kk, (kenar - my) / kk, L, c));
                    }
                }
                foreach (var v in dus)
                {
                    double L = (v.B - v.A) / kk; if (L < 80 || L > 700 || v.A < r.Y0 - tl || v.B > r.Y1 + tl) continue;
                    foreach (int yon in new[] { -1, 1 })
                    {
                        double kenar = yon < 0 ? r.X0 : r.X1, c = (v.C - kenar) * yon / kk; if (c < 30 || c > 450) continue;
                        double lo = Math.Min(v.C, kenar), hi = Math.Max(v.C, kenar);
                        if (!yat.Any(q => Math.Abs(q.C - v.A) < tl && q.A < lo + tl && q.B > hi - tl) || !yat.Any(q => Math.Abs(q.C - v.B) < tl && q.A < lo + tl && q.B > hi - tl)) continue;
                        ham.Add((yon, 0, (kenar - mx) / kk, ((v.A + v.B) / 2 - my) / kk, L, c));
                    }
                }
                // aynı yerdeki iç içe çizgilerden en dıştaki
                ham = ham.GroupBy(q => (q.Nx, q.Ny, Math.Round(q.Cx / 30), Math.Round(q.Cy / 30))).Select(g => g.OrderByDescending(q => q.Cik).First()).ToList();
                // plan yönü: 0 / 180 (ya da 90 / 270); markizin altında dış kapı olan yön seçilir
                List<MarkizOkuma> Cevir(int ceyrek)
                {
                    var s = new List<MarkizOkuma>();
                    foreach (var q in ham)
                    {
                        double x = q.Cx, y = q.Cy; int nx = q.Nx, ny = q.Ny;
                        for (int i = 0; i < ceyrek; i++) { (x, y) = (-y, x); (nx, ny) = (-ny, nx); }
                        double boyuna = (ny != 0 ? x + W / 2 : y + H / 2) * 10;
                        s.Add(new MarkizOkuma { Yatay = ny != 0, DisYon = ny != 0 ? ny : nx, A0 = boyuna - q.Gen * 5, A1 = boyuna + q.Gen * 5, Cikma = (q.Cik + r.Ov) * 10 });
                    }
                    return s;
                }
                double Puan(List<MarkizOkuma> l)
                {
                    double p = 0;
                    foreach (var m in l)
                    {
                        double enYakin = 1e6;
                        foreach (var d in Duvarlar.Where(d => d.Dis && d.Yatay == m.Yatay && d.DisYon == m.DisYon))
                            foreach (var bo in d.Bosluklar.Where(bo => bo.Kapi))
                                enYakin = Math.Min(enYakin, Math.Abs(d.A0 + (bo.S0 + bo.S1) / 2 - (m.A0 + m.A1) / 2));
                        p += enYakin;
                    }
                    return p;
                }
                var secenek = (r.Donuk ? new[] { 1, 3 } : new[] { 0, 2 }).Select(c => Cevir(c)).OrderBy(Puan).ToList();
                if (Math.Abs(W - H) < 5) secenek = new[] { 0, 1, 2, 3 }.Select(c => Cevir(c)).OrderBy(Puan).ToList();
                Markizler = secenek[0];
                string olcek = kk == 1 ? "1/1" : $"1/{1 / kk:0.#}";
                Okunanlar.Add($"Mimari çatı planı (plana göre {olcek} ölçekli{(r.Donuk ? ", 90° dönük" : "")}): eğim %{CatiEgim:0.#}, saçak {CatiSacak / 10:0} cm" +
                              (Markizler.Count > 0 ? "; " + string.Join("; ", Markizler.Select(m => $"markiz {m.Gen / 10:0} × {m.Cikma / 10:0} cm ({(m.Yatay ? (m.DisYon < 0 ? "alt" : "üst") : (m.DisYon < 0 ? "sol" : "sağ"))} cephe{(Puan(new List<MarkizOkuma> { m }) < 1500 ? ", dış kapının üstünde" : "")})")) : "; markiz yok") + ".");
                if (Markizler.Count > 0 && Puan(Markizler) > 1500) Uyarilar.Add("Çatı planındaki markizin altında dış kapı bulunamadı; markizin cephesi çatı planının yönüne göre varsayıldı, kontrol edin.");
            }
            catch (Exception ex) { Uyarilar.Add("Çatı planı okunamadı: " + ex.Message); }
        }
    }
}
