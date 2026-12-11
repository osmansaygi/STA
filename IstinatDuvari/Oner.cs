namespace IstinatDuvari
{
    public sealed partial class DuvarHesap
    {
        /// <summary>
        /// Boyut önerisi: yükseklik, tepe kalınlığı ve zemin verileri sabit; gövde taban kalınlığı, temel kalınlığı, temel genişliği ve
        /// ön / arka ampatman paylaşımı tüm kontroller sağlanacak şekilde (en küçük temel genişliği, o genişlikte en düşük stabilite oranı) aranır.
        /// Ağırlık duvarında gövde geniş (taban ≈ 0,4·H), temel çıkıntıları kısa; payandalı duvarda payanda kalınlığı da artırılır.
        /// </summary>
        public static DuvarGirdi Oner(DuvarGirdi g0, out List<string> degisen)
        {
            static double Y5(double x) => Math.Ceiling(x * 20 - 1e-9) / 20;
            var g = g0.Kopya(); var liste = new List<string>(); degisen = liste;
            g.ElleDonati = new();   // boyut aranırken elle donatı dikkate alınmaz
            if (g.Agirlik) { g.TabanKal = Math.Max(g.TepeKal, Y5(0.35 * g.H)); g.TemelKal = Math.Max(0.40, Y5(g.H / 8)); }
            else { g.TabanKal = Math.Max(g.TepeKal, Y5(g.H / 12)); g.TemelKal = Math.Max(0.40, Y5(g.H / 12)); }
            if (g.Payandali) { g.TabanKal = Math.Max(g.TepeKal, 0.30); g.TemelKal = Math.Max(0.40, Y5(g.H / 15)); }
            double[] paylar = g.Agirlik ? new[] { 0.0, 0.10, 0.20, 0.30 } : new[] { 0, 0.15, 0.25, 1.0 / 3, 0.4 };
            // L / ters L: kullanıcı bir ampatmanı sıfır verdiyse (komşu sınırı) öneride de sıfır kalır
            bool sifirOn = g0.OnAmp < 0.005 && !g.Bodrum, sifirArka = g0.ArkaAmp < 0.005 && !g.Bodrum && !sifirOn;
            if (sifirOn) paylar = new[] { 0.0 };
            if (sifirArka) paylar = new[] { -1.0 };
            DuvarHesap en = null;
            for (int tur = 0; tur < 30 && en == null; tur++)
            {
                DuvarHesap bulunan = null;
                double bMin = g.Agirlik ? g.TabanKal : Math.Max(g.TabanKal + 0.3, 0.35 * g.H);
                if (g.Payandali) bMin = Math.Max(bMin, g.TabanKal + 0.6);
                for (double b = Y5(bMin); b <= 1.5 * g.H + 1e-9 && bulunan == null; b += 0.10)
                {
                    double enOran = double.MaxValue;
                    foreach (double o in paylar)
                    {
                        var t = g.Kopya();
                        // ağırlık duvarında pay temel çıkıntısı (m), diğerlerinde temel genişliğine oran
                        t.OnAmp = g.Agirlik ? o : Math.Round(o * b * 20) / 20;
                        if (o < 0) t.OnAmp = Math.Round(b - t.TabanKal, 2);
                        t.ArkaAmp = Math.Round(b - t.OnAmp - t.TabanKal, 2);
                        if (t.ArkaAmp < -1e-9 || (g.Agirlik && t.ArkaAmp > 0.5)) continue;
                        if (g.Bodrum) { t.OnAmp = g0.OnAmp; t.ArkaAmp = g0.ArkaAmp; }
                        DuvarHesap h; ToptanAtla = true; try { h = new DuvarHesap(t); } catch { continue; } finally { ToptanAtla = false; }
                        var st = h.Kontroller.Where(k => k.Grup != "Betonarme" && k.Grup != "Donatısız beton").ToList();
                        if (!st.All(k => k.Yeterli)) continue;
                        double oran = st.Count == 0 ? 0 : st.Max(k => k.Oran);
                        if (oran < enOran)
                        {
                            // toptan göçme yalnız aday seçilirken hesaplanır (tarama hızı)
                            try { h = new DuvarHesap(t); } catch { continue; }
                            if (!h.Kontroller.Where(k => k.Ad.StartsWith("Toptan göçme")).All(k => k.Yeterli)) continue;
                            enOran = oran; bulunan = h;
                        }
                    }
                    if (g.Bodrum) break;
                }
                if (bulunan == null) { if (g.Agirlik) { g.TabanKal += 0.05; continue; } break; }
                if (bulunan.HepsiYeterli) { en = bulunan; break; }
                var yet = bulunan.Kontroller.Where(k => !k.Yeterli).ToList();
                bool govde = yet.Any(k => k.Ad.StartsWith("Gövde") || k.Ad.StartsWith("Perde"));
                bool temel = yet.Any(k => k.Ad.StartsWith("Ön amp") || k.Ad.StartsWith("Arka amp") || k.Ad.StartsWith("Topuk") || k.Ad.Contains("temel çıkıntısı"));
                bool payanda = yet.Any(k => k.Ad.StartsWith("Payanda"));
                if (govde) g.TabanKal += 0.05;
                if (payanda) g.PayandaKal += 0.05;
                if (temel || (!govde && !payanda)) g.TemelKal += 0.05;
            }
            if (en == null) throw new InvalidOperationException("Bu veriyle tüm kontrolleri sağlayan boyut bulunamadı. Taşıma gücü, sürtünme katsayısı ya da deprem verilerini gözden geçirin; kayma dişi ya da pasif direnç seçeneğini deneyin.");
            var y = en.G; var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            void F(string ad, double eski, double yeni) { if (Math.Abs(eski - yeni) > 1e-6) liste.Add($"{ad}: {eski.ToString("0.##", tr)} → {yeni.ToString("0.##", tr)} m"); }
            F("Gövde taban kalınlığı", g0.TabanKal, y.TabanKal); F("Temel kalınlığı", g0.TemelKal, y.TemelKal); F("Ön ampatman", g0.OnAmp, y.OnAmp); F("Arka ampatman", g0.ArkaAmp, y.ArkaAmp);
            if (sifirArka && y.OnAmp + y.TabanKal > 0.8 * y.H) liste.Add("Arka ampatmansız (komşu sınırında) duvar kaymada zorlanıyor: kayma dişi (diş derinliği) ekleyerek ön ampatmanı kısaltabilirsiniz");
            if (g0.Payandali) F("Payanda kalınlığı", g0.PayandaKal, y.PayandaKal);
            var sonuc = g0.Kopya();   // payandalı duvarda kesit boyu (bir aralık) kullanıcının girdisinde kalır
            sonuc.TabanKal = y.TabanKal; sonuc.TemelKal = y.TemelKal; sonuc.OnAmp = y.OnAmp; sonuc.ArkaAmp = y.ArkaAmp; sonuc.PayandaKal = y.PayandaKal;
            return sonuc;
        }
    }
}
