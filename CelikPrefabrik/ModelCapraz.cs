namespace CelikPrefabrik
{
    public sealed partial class YapiModel
    {
        /// <summary>
        /// Kafes çapraz gözlerini makas oturma noktalarına hizalar: gözün içine makas (dolayısıyla dikme) düşmez; göz uçları makas altındaki
        /// dikmelere ya da dolu bölüm kenarlarına oturur. Göz genişlikleri birbirinden farklı olabilir (en az 900, en çok 1800 mm).
        /// </summary>
        private void CaprazHizala()
        {
            if (!KafesCapraz) return;
            const double bMin = 900, bMax = 1800;   // dar gözde uç çekmesi (V·H/b) büyür
            foreach (var d in Duvarlar.Where(d => d.Capraz.Count > 0))
            {
                double bf = d.Dikme.B, hedef = Hucre * Mod;
                var dolu = new List<(double X0, double X1)>(); double pr = 0;
                foreach (var b in d.Bosluklar) { dolu.Add((pr + bf, b.X0 - (1 + b.KenarAdet) * bf)); pr = b.X1 + (1 + b.KenarAdet) * bf; }
                dolu.Add((pr + bf, d.L - bf));
                var yeni = new List<(double X0, double X1)>();
                foreach (var c in d.Capraz)
                {
                    bool Icinde(double a, double b) => d.MakasX.Any(mx => mx > a + bf + 1 && mx < b - bf - 1);
                    if (!Icinde(c.X0, c.X1)) { yeni.Add(c); continue; }
                    var seg = dolu.FirstOrDefault(s => c.X0 >= s.X0 - 1 && c.X1 <= s.X1 + 1);
                    if (seg == default) seg = dolu.OrderBy(s => Math.Abs((s.X0 + s.X1) / 2 - (c.X0 + c.X1) / 2)).First();
                    var noktalar = new List<double> { seg.X0, seg.X1 };
                    noktalar.AddRange(d.MakasX.Where(mx => mx >= seg.X0 - 1 && mx <= seg.X1 + 1));
                    noktalar = noktalar.Select(q => Math.Clamp(q, seg.X0, seg.X1)).Distinct().OrderBy(q => q).ToList();
                    (double X0, double X1)? en = null; double enP = double.MaxValue;
                    for (int i = 0; i < noktalar.Count; i++)
                        for (int j = i + 1; j < noktalar.Count; j++)
                        {
                            double a = noktalar[i], b = noktalar[j], w = b - a;
                            if (w < bMin - 1 || w > bMax + 1 || Icinde(a, b)) continue;
                            if (yeni.Any(q => a < q.X1 + bf && b > q.X0 - bf)) continue;
                            if (!HatilUstunde(d, a, b)) continue;
                            double p = Math.Abs(w - hedef) + 0.5 * Math.Abs((a + b) / 2 - (c.X0 + c.X1) / 2);   // istenen genişliğe ve eski yere yakın
                            if (p < enP) { enP = p; en = (a, b); }
                        }
                    if (en != null) yeni.Add(en.Value);
                    else if (!yeni.Any(q => c.X0 < q.X1 + bf && c.X1 > q.X0 - bf)) yeni.Add(c);   // uygun hizalı göz yok: göz yerinde kalır, üstüne 2C başlık kirişi konur (makas başlığa oturur)
                }
                d.Capraz = yeni.OrderBy(q => q.X0).ToList();
            }
        }
    }
}
