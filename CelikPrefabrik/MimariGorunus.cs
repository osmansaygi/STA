using System.Globalization;
using System.Text.RegularExpressions;

namespace CelikPrefabrik
{
    public sealed partial class MimariPlan
    {
        /// <summary>
        /// Cephe görünüşlerinden boşluk ölçüsü: görünüşlerdeki kapalı dikdörtgenler (pencere / kapı kasaları) toplanır, kümelere (görünüşlere) ayrılır;
        /// her kümede kot yazıları ve altlarındaki kot çizgisinden döşeme kotu (su basman ya da ±0,00) bulunur. Her plan cephesi (dış duvar yüzü)
        /// görünüşle, boşluk merkezleri ve genişlikleri üzerinden (ayna dahil) eşlenir; eşleşen boşluğun alt kotu, yüksekliği ve kapı / pencere
        /// türü görünüşten alınır. Etiketi olmayan boşluklar böylece tamamlanır.
        /// </summary>
        private void GorunusOku(List<Seg> segler, List<MimariYazi> yazilar, List<(double X0, double Y0, double X1, double Y1)> dik, (double X0, double Y0, double X1, double Y1) plan)
        {
            try
            {
                double u = BirimMm;                                               // çizim birimi → mm
                var rxK = new Regex(@"^\s*(±|\+|-)?\s*(\d+[.,]\d{2})\b");
                var kotlar = new List<(double X, double Y, double V, bool Doseme)>();
                foreach (var t in yazilar)
                {
                    var m = rxK.Match(t.Metin ?? ""); if (!m.Success) continue;
                    double v = double.Parse(m.Groups[2].Value.Replace(',', '.'), CultureInfo.InvariantCulture); if (m.Groups[1].Value == "-") v = -v;
                    bool dos = Regex.IsMatch(t.Metin, "su\\s*basman|döşeme|doseme|bitmiş", RegexOptions.IgnoreCase);
                    kotlar.Add((t.X * u, t.Y * u, v, dos));
                }
                if (kotlar.Count == 0) return;
                double px0 = plan.X0 * u - 500, px1 = plan.X1 * u + 500, py0 = plan.Y0 * u - 500, py1 = plan.Y1 * u + 500;
                var aday = dik.Select(r => (X0: r.X0 * u, Y0: r.Y0 * u, X1: r.X1 * u, Y1: r.Y1 * u))
                    .Where(r => r.X1 - r.X0 >= 300 && r.X1 - r.X0 <= 4000 && r.Y1 - r.Y0 >= 300 && r.Y1 - r.Y0 <= 3200)
                    .Where(r => !(r.X0 > px0 && r.X1 < px1 && r.Y0 > py0 && r.Y1 < py1)).ToList();
                // en dıştaki kasalar (iç kanat dikdörtgenleri atılır), yinelenenler tek
                aday = aday.Where(r => !aday.Any(o => o != r && o.X0 <= r.X0 + 5 && o.Y0 <= r.Y0 + 5 && o.X1 >= r.X1 - 5 && o.Y1 >= r.Y1 - 5 && (o.X1 - o.X0) * (o.Y1 - o.Y0) > (r.X1 - r.X0) * (r.Y1 - r.Y0) + 1))
                           .GroupBy(r => (Math.Round(r.X0 / 20), Math.Round(r.Y0 / 20), Math.Round(r.X1 / 20), Math.Round(r.Y1 / 20))).Select(g => g.First()).ToList();
                // yan yana çizilmiş kanatlar (aynı alt / üst kot, birbirine değen) tek boşluk
                for (bool degisti = true; degisti;)
                {
                    degisti = false;
                    for (int i = 0; i < aday.Count && !degisti; i++)
                        for (int j = 0; j < aday.Count && !degisti; j++)
                        {
                            if (i == j) continue; var a = aday[i]; var c2 = aday[j];
                            if (Math.Abs(a.Y0 - c2.Y0) < 30 && Math.Abs(a.Y1 - c2.Y1) < 30 && c2.X0 - a.X1 > -30 && c2.X0 - a.X1 < 30 && c2.X0 > a.X0)
                            { aday[i] = (a.X0, Math.Min(a.Y0, c2.Y0), Math.Max(a.X1, c2.X1), Math.Max(a.Y1, c2.Y1)); aday.RemoveAt(j); degisti = true; }
                        }
                }
                if (aday.Count == 0) return;
                // kümeler (görünüşler): 3 m'den yakın dikdörtgenler aynı görünüş
                var kume = Enumerable.Range(0, aday.Count).ToArray();
                int Kok(int i) { while (kume[i] != i) i = kume[i] = kume[kume[i]]; return i; }
                for (int i = 0; i < aday.Count; i++)
                    for (int j = i + 1; j < aday.Count; j++)
                    {
                        var a = aday[i]; var b = aday[j];
                        if (a.X0 - 3000 < b.X1 && b.X0 - 3000 < a.X1 && a.Y0 - 1500 < b.Y1 && b.Y0 - 1500 < a.Y1) kume[Kok(i)] = Kok(j);
                    }
                var yatayCizgi = segler.Where(s => !s.Yay && Math.Abs(s.Y1 - s.Y2) * u < 1 && Math.Abs(s.X1 - s.X2) * u > 150).Select(s => (Y: s.Y1 * u, A: Math.Min(s.X1, s.X2) * u, B: Math.Max(s.X1, s.X2) * u)).ToList();
                var egik = segler.Where(s => !s.Yay && Math.Abs(s.Y1 - s.Y2) * u > 5 && Math.Abs(s.X1 - s.X2) * u > 5 && Math.Sqrt(Math.Pow(s.X1 - s.X2, 2) + Math.Pow(s.Y1 - s.Y2, 2)) * u < 400)
                    .Select(s => s.Y1 < s.Y2 ? (X: s.X1 * u, Y: s.Y1 * u) : (X: s.X2 * u, Y: s.Y2 * u)).ToList();
                var gorunusler = new List<(List<(double X0, double Y0, double X1, double Y1)> R, double Doseme, double Olcek)>();
                foreach (var g in Enumerable.Range(0, aday.Count).GroupBy(Kok))
                {
                    var r = g.Select(i => aday[i]).ToList();
                    double gx0 = r.Min(q => q.X0) - 3000, gx1 = r.Max(q => q.X1) + 3000, gy0 = r.Min(q => q.Y0) - 2500, gy1 = r.Max(q => q.Y1) + 4000;
                    var kk = kotlar.Where(k => k.X > gx0 && k.X < gx1 && k.Y > gy0 && k.Y < gy1).ToList(); if (kk.Count < 2) continue;
                    // kot yazısını altındaki kot çizgisine oturt
                    var cift = new List<(double Y, double V, bool D)>();
                    foreach (var k in kk)
                    {
                        // kot üçgeninin tepesi (eğik kısa çizgilerin en alt ucu) kot çizgisidir; yoksa yazının altındaki en yakın yatay çizgi
                        var tepe = egik.Where(l => l.X > k.X - 450 && l.X < k.X + 450 && l.Y <= k.Y + 1 && l.Y > k.Y - 600).OrderByDescending(l => l.Y).Select(l => (double?)l.Y).FirstOrDefault();
                        var c = tepe ?? yatayCizgi.Where(l => l.Y <= k.Y + 1 && l.Y > k.Y - 600 && l.A < k.X + 400 && l.B > k.X - 400).OrderByDescending(l => l.Y).Select(l => (double?)l.Y).FirstOrDefault();
                        cift.Add((c ?? k.Y, k.V, k.Doseme));
                    }
                    // ölçek: kot farkı / çizim farkı (1:1 beklenir)
                    var ol = new List<double>();
                    for (int i = 0; i < cift.Count; i++) for (int j = i + 1; j < cift.Count; j++) if (Math.Abs(cift[i].V - cift[j].V) > 0.5) ol.Add((cift[i].Y - cift[j].Y) / ((cift[i].V - cift[j].V) * 1000));
                    double olcek = ol.Count > 0 ? ol.OrderBy(q => q).ElementAt(ol.Count / 2) : 1; if (olcek < 0.2 || olcek > 5) olcek = 1;
                    var dk = cift.Where(q => q.D).ToList(); double vDos = dk.Count > 0 ? dk[0].V : 0;
                    var ofs = cift.Select(q => q.Y - (q.V - vDos) * 1000 * olcek).OrderBy(q => q).ToList();
                    double yDos = ofs[ofs.Count / 2];
                    gorunusler.Add((r, yDos, olcek));
                }
                if (Environment.GetEnvironmentVariable("PRF_DEBUG") == "1") foreach (var gg in gorunusler) File.AppendAllText(Path.Combine(Path.GetTempPath(), "prf_gorunus.txt"), $"görünüş döşeme {gg.Doseme:0} ölçek {gg.Olcek:0.00}: " + string.Join(" ", gg.R.OrderBy(q => q.X0).Select(q => $"[{q.X0:0}+{(q.X1 - q.X0) / gg.Olcek:0} alt {(q.Y0 - gg.Doseme) / gg.Olcek:0} y {(q.Y1 - q.Y0) / gg.Olcek:0}]")) + Environment.NewLine);
                if (gorunusler.Count == 0) return;
                // plan cepheleri: dış duvarlar (yön + doğrultu), boşluk merkezleri ve genişlikleri
                var cepheler = Duvarlar.Where(d => d.Dis).GroupBy(d => (d.Yatay, d.DisYon)).ToList();
                var eslesme = new List<(double Puan, int G, (bool, int) C, int Ayna, double Ofs)>();
                for (int gi = 0; gi < gorunusler.Count; gi++)
                {
                    var gr = gorunusler[gi]; double ol = gr.Olcek;
                    var el = gr.R.Select(q => (C: (q.X0 + q.X1) / 2 / ol, W: (q.X1 - q.X0) / ol)).ToList();
                    foreach (var ce in cepheler)
                    {
                        var pl = ce.SelectMany(d => d.Bosluklar.Select(b => (C: d.A0 + (b.S0 + b.S1) / 2, W: b.Gen))).ToList(); if (pl.Count == 0) continue;
                        foreach (int ay in new[] { 1, -1 })
                            foreach (var p0 in pl) foreach (var e0 in el)
                                {
                                    if (Math.Abs(p0.W - e0.W) > 150) continue;
                                    double of = p0.C - ay * e0.C; int n = 0; double hata = 0;
                                    foreach (var p1 in pl)
                                    {
                                        var en = el.Select(e1 => (e1, Fark: Math.Abs(p1.C - (ay * e1.C + of)))).Where(q => Math.Abs(q.e1.W - p1.W) < 150 && q.Fark < 120).OrderBy(q => q.Fark).FirstOrDefault();
                                        if (en.e1.W > 0) { n++; hata += en.Fark; }
                                    }
                                    eslesme.Add((n - hata / 1e4, gi, ce.Key, ay, of));
                                }
                    }
                }
                var kullanilanG = new HashSet<int>(); var kullanilanC = new HashSet<(bool, int)>(); int toplam = 0; var ozet = new List<string>();
                foreach (var es in eslesme.OrderByDescending(q => q.Puan))
                {
                    if (es.Puan < 0.99 || kullanilanG.Contains(es.G) || kullanilanC.Contains(es.C)) continue;
                    kullanilanG.Add(es.G); kullanilanC.Add(es.C);
                    var gr = gorunusler[es.G]; double ol = gr.Olcek; int n = 0;
                    foreach (var d in cepheler.First(c => c.Key.Equals(es.C)))
                        foreach (var b in d.Bosluklar)
                        {
                            if (b.Kaynak.StartsWith("işaretli")) continue;   // işaretli boşluk kullanıcının verdiği ölçüdür
                            double cp = d.A0 + (b.S0 + b.S1) / 2;
                            var r = gr.R.Select(q => (q, Fark: Math.Abs(cp - (es.Ayna * (q.X0 + q.X1) / 2 / ol + es.Ofs)))).Where(q => Math.Abs((q.q.X1 - q.q.X0) / ol - b.Gen) < 150 && q.Fark < 120).OrderBy(q => q.Fark).Select(q => q.q).FirstOrDefault();
                            if (r.X1 <= r.X0) continue;
                            double alt = (r.Y0 - gr.Doseme) / ol, ust = (r.Y1 - gr.Doseme) / ol;
                            if (ust < 600 || ust > 3300 || alt < -200) continue;   // duvar yüksekliği dışı (çatı menfezi, baca vb.)
                            bool kapi = alt < 150;
                            b.Kapi = kapi; b.Alt = kapi ? 0 : Math.Round(alt / 10) * 10; b.Ust = Math.Round((kapi ? ust : ust - alt) / 10) * 10;
                            b.Kaynak += $" + görünüş {(kapi ? "kapı" : "pencere")} {b.Gen / 10:0}×{b.Ust / 10:0}{(kapi ? "" : $", denizlik {b.Alt / 10:0}")} cm";
                            n++;
                        }
                    toplam += n;
                    ozet.Add($"{(es.C.Item1 ? (es.C.Item2 < 0 ? "alt" : "üst") : (es.C.Item2 < 0 ? "sol" : "sağ"))} cephe {n} boşluk");
                }
                if (toplam > 0) Okunanlar.Add($"Cephe görünüşlerinden {toplam} boşluğun türü, alt kotu ve yüksekliği alındı ({string.Join(", ", ozet)}; {gorunusler.Count} görünüş / kesit bulundu).");
            }
            catch (Exception ex) { Uyarilar.Add("Görünüşler okunamadı: " + ex.Message); }
        }
    }
}
