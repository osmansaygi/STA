using CelikCati;

namespace CelikMerdiven
{
    /// <summary>Başlangıç mesnedi: limonluk kirişinin döşeme / temel üstüne oturduğu ayak (yan görünüş + levha planı).</summary>
    public static partial class CizimUret
    {
        /// <summary>
        /// Döşeme / temel üstü başlangıç mesnedi detayı: limonluk kirişi ayağı yandan (ilk basamaklar, yükseltme, taban levhası, ankrajlar,
        /// beton kalınlığı, kotlar) ve altında taban levhasının planı (delikler, aralıklar, profil izi). Her "Döşeme" mesnet grubu için bir detay.
        /// </summary>
        private static void BaslangicDetayi(MerdivenHesap h, Action<Cizim, string, string> ekle, string onek)
        {
            var m = h.M; var g = h.G;
            bool temel = g.Baslangic == Baslangic.TemelUstu;
            double tb = (temel ? Math.Max(g.TemelKalinligi, 200) : g.DosemeKalinligi) / 1000;
            bool sac = g.BasamakTipi == BasamakTipi.BukmeSac; int nb = sac ? Math.Clamp(g.BasamakBukumSayisi, 0, 2) : 0;
            double tS = m.SacT, hb = nb > 0 ? m.BukumH : tS;
            foreach (var gr in h.MesnetGruplari.Where(q => q.Tur == "Döşeme"))
            {
                var dg = gr.Dugumler[0];
                var hat = m.Hatlar.FirstOrDefault(x => x.Ana[0].D == dg || x.Ana[^1].D == dg); if (hat == null) continue;
                bool basta = hat.Ana[0].D == dg; double boy = hat.L, sg = basta ? 1 : -1, u0 = basta ? 0 : boy, zA = g.AltKot;
                var z = gr.A; var lim = gr.Profil;
                double bp = z.B / 1000, bl = z.L / 1000, tp = z.T / 1000, d = z.D / 1000, d0 = d + 0.002, hef = z.Hef / 1000, sy = z.Sy / 1000, ky0 = z.KenarY0 / 1000;
                var sut = z.Sutunlar.Select(v => v / 1000).ToArray();
                var sira = Enumerable.Range(0, z.Ny).Select(i => bl / 2 - ky0 - i * sy).OrderBy(v => v).ToArray();
                double X(double u) => sg * (u - u0);
                double U(double x) => u0 + sg * x;
                double UstMaks(double u) => Math.Max(hat.Ust(u, -1), hat.Ust(u, 1)) - zA;
                var c = new Cizim { S = S10 };
                double xL = -0.45, xR = 1.25;
                // limonluk kirişi (yandan), pencere içinde; ayağın tabandaki oturma izi
                double t0 = double.MaxValue, t1 = double.MinValue;
                foreach (var p in HatCokgenleri(h, hat))
                {
                    var q = p.Select(v => (X: X(v.X), Y: v.Y - zA)).ToArray();
                    if (sg < 0) q = q.Reverse().ToArray();
                    if (q.Max(v => v.X) < xL || q.Min(v => v.X) > xR) continue;
                    var k = Kirp(Kirp(q, 1, 0, xL), -1, 0, -xR);
                    c.Coklu(KKiris, true, k);
                    foreach (var v in k.Where(v => Math.Abs(v.Y - tp) < 1e-4)) { t0 = Math.Min(t0, v.X); t1 = Math.Max(t1, v.X); }
                }
                if (t0 > t1) { t0 = 0; t1 = 0.20; }
                double mx = (t0 + t1) / 2, yari = Math.Max(bp / 2, (t1 - t0) / 2 + 0.01);
                // beton (döşeme / temel) ve kesme çizgisi
                double bx0 = Math.Min(xL, mx - yari - 0.15), bx1 = xR;
                c.Dikdortgen(Katmanlar.Beton, bx0, -tb, bx1, 0);
                for (double xh = bx0 + 0.06; xh < bx1 - 0.02; xh += 0.12) c.Cizgi(Katmanlar.Beton, xh, -tb, Math.Min(xh + Math.Min(tb, 0.12), bx1), -tb + Math.Min(tb, 0.12));
                c.Yazi(Katmanlar.Yazi, (bx0 + bx1) / 2 + 0.25, -tb / 2, 9, temel ? $"B.A. TEMEL (h = {tb * 1000:0})" : $"B.A. DÖŞEME (d = {tb * 1000:0})", 0, 1, true);
                if (m.KaplamaH > 0) c.Cizgi(Katmanlar.Mimari, bx0, 0, mx - yari - 0.02, 0);
                // taban levhası, ankrajlar (pul + somun), kaynak
                c.Dikdortgen(Katmanlar.Levha, mx - yari, 0, mx + yari, tp);
                double ankX(double s) => mx + s;
                foreach (double s in sut.Distinct())
                {
                    double xa = ankX(s * Math.Min(1, (yari - 0.03) / Math.Max(1e-6, sut.Max(Math.Abs))));
                    c.Kesikli(Katmanlar.Gizli, xa - d0 / 2, 0, xa - d0 / 2, -hef - 0.005); c.Kesikli(Katmanlar.Gizli, xa + d0 / 2, 0, xa + d0 / 2, -hef - 0.005);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d / 2, -hef, xa + d / 2, tp + 0.022);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d * 1.1, tp, xa + d * 1.1, tp + 0.003);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d * 0.85, tp + 0.003, xa + d * 0.85, tp + 0.003 + d * 0.8);
                }
                KaynakSimgesi(c, t1, tp); KaynakSimgesi(c, t0, tp, -1);
                // ilk basamaklar: sac (kaplama altında), kaplama, tek omurgada yükseltme ve kama guse (yandan)
                var kesen = new SortedDictionary<int, double>();
                for (int i = 0; i < m.Rihtlar.Count; i++) { var kk = m.Rihtlar[i].Cizgi.Kesisim(hat.Eksen, 0.03); if (kk != null) kesen[i] = kk.Value.U * boy; }
                foreach (var (i, u) in kesen)
                {
                    if (!kesen.TryGetValue(i + 1, out var u2)) continue;
                    double x1 = X(u), x2 = X(u2); if (Math.Min(x1, x2) > xR - 0.05 || Math.Max(x1, x2) < xL) continue;
                    double zt = m.BaslangicKotu + (i + 1) * m.RihtH - m.KaplamaH - zA;
                    double xa = Math.Max(xL, Math.Min(x1, x2)), xb = Math.Min(xR, Math.Max(x1, x2));
                    if (m.KaplamaH > 0) c.Cizgi(Katmanlar.Mimari, xa, zt + m.KaplamaH, xb, zt + m.KaplamaH);
                    c.Coklu(KBasamak, true, BasamakKesiti(x1, x2, zt, tS, hb, nb).Select(v => (Math.Clamp(v.X, xL, xR), v.Y)).ToArray());
                    if (!m.TekOmurga) continue;
                    double xc = (x1 + x2) / 2, db = m.Limon.B / 2000, dh = m.Limon.H / 1000, gh = m.GuseHmm / 1000;
                    if (xc + dh / 2 > xR) continue;
                    var kose = new List<(double, double)> { (xc - dh / 2, UstMaks(U(xc - dh / 2))), (xc + dh / 2, UstMaks(U(xc + dh / 2))), (xc + dh / 2, zt - tS), (xc - dh / 2, zt - tS) };
                    if (zt - tS - kose.Max(q => q.Item2) > 0.004) c.Coklu(KKiris, true, kose.ToArray());
                    c.Dikdortgen(Katmanlar.Levha, xc - db, zt - tS - GuseKok(h, zt - tS + zA), xc + db, zt - tS);
                }
                // kotlar ve ölçüler
                KotIsareti(c, bx0 + 0.05, 0.02, zA, true);
                if (kesen.Count > 1) { var (i0, uu0) = kesen.First(); double zt0 = m.BaslangicKotu + (i0 + 1) * m.RihtH - zA; KotIsareti(c, X(uu0) + 0.02, zt0 + 0.02, zA + zt0, true); }
                Olc(c, bx0 - 0.02, -tb, bx0 - 0.02, 0, 0.08);
                Olc(c, mx - yari, -tb - 0.02, mx + yari, -tb - 0.02, -0.08);
                double xs = ankX(sut.Max() * Math.Min(1, (yari - 0.03) / Math.Max(1e-6, sut.Max(Math.Abs))));
                Olc(c, xs + d, -hef, xs + d, 0, -0.10);
                // yazılar
                string ad = string.Join(", ", gr.Dugumler.Select(q => q.Ad));
                c.Etiket(xs, -hef * 0.6, xR + 0.05, -hef * 0.6 - 0.05, $"{z.Adet} M{z.D:0} ({g.AnkrajSinifi}) kimyasal ankraj, hef = {z.Hef:0}; delik Ø{z.D + 2:0}, derinlik {z.Hef + 5:0}", 9);
                c.Etiket(mx + yari - 0.01, tp / 2, xR + 0.05, tp + 0.10, $"Taban levhası {z.Levha} (harç / şap altında beton üstüne oturur)", 9);
                double xm = Math.Min(xR - 0.25, t1 + 0.30), zm = UstMaks(U(xm)) - lim.H / 2000;
                c.Etiket(xm, zm, xR + 0.05, zm + 0.30, $"Limonluk kirişi {lim.Ad}: ayakta yatay kesim, levhaya çevre köşe kaynağı a = {N(h.KaynakMesnet(dg), 1)}", 9);
                if (m.TekOmurga && kesen.Count > 1) c.Etiket(X(kesen.First().Value) + 0.05, m.BaslangicKotu + m.RihtH - m.KaplamaH - zA - tS / 2, xR + 0.05, 0.75, "İlk basamaklar: yükseltme + kama guse; guse beton üstünde kesilip oturur (altına harç)", 9);
                // taban levhası planı (altta): x kol boyunca, y enine
                double oy = -tb - 0.30 - bl / 2;
                c.Dikdortgen(Katmanlar.Levha, mx - yari, oy - bl / 2, mx + yari, oy + bl / 2);
                double pb = lim.B / 2000;
                c.Dikdortgen(KKiris, t0, oy - pb, t1, oy + pb);
                if (lim.Tur == KesitTuru.Kutu) { double tw = lim.Tw / 1000; c.Kesikli(Katmanlar.Gizli, t0 + tw, oy - pb + tw, t1 - tw, oy - pb + tw); c.Kesikli(Katmanlar.Gizli, t0 + tw, oy + pb - tw, t1 - tw, oy + pb - tw); }
                var xAnk = sut.Distinct().Select(s => ankX(s * Math.Min(1, (yari - 0.03) / Math.Max(1e-6, sut.Max(Math.Abs))))).OrderBy(v => v).ToList();
                var yAnk = sira.Select(v => oy + v * Math.Min(1, (bl / 2 - 0.03) / Math.Max(1e-6, sira.Max(Math.Abs)))).ToList();
                foreach (double xa in xAnk) foreach (double ya in yAnk) { c.Daire(Katmanlar.Ankraj, xa, ya, d0 / 2); c.Cizgi(Katmanlar.Ankraj, xa - d0, ya, xa + d0, ya); c.Cizgi(Katmanlar.Ankraj, xa, ya - d0, xa, ya + d0); }
                { var xl = new List<double> { mx - yari }; xl.AddRange(xAnk); xl.Add(mx + yari); for (int i = 0; i + 1 < xl.Count; i++) Olc(c, xl[i], oy - bl / 2, xl[i + 1], oy - bl / 2, -0.06); }
                Olc(c, mx - yari, oy - bl / 2, mx + yari, oy - bl / 2, -0.13);
                { var yl = new List<double> { oy - bl / 2 }; yl.AddRange(yAnk); yl.Add(oy + bl / 2); for (int i = 0; i + 1 < yl.Count; i++) Olc(c, mx + yari, yl[i], mx + yari, yl[i + 1], -0.06); }
                Olc(c, mx + yari, oy - bl / 2, mx + yari, oy + bl / 2, -0.13);
                c.Yazi(Katmanlar.Yazi, mx, oy + bl / 2 + 0.05, 8, "LEVHA PLANI", 0, 1, true);
                c.Etiket(mx + yari, oy, xR + 0.05, oy, $"{lim.Ad} oturma izi; kol yönü →", 9);
                ekle(c, $"{onek}BAŞLANGIÇ MESNEDİ DETAYI – {(temel ? "TEMEL" : "DÖŞEME")} ÜSTÜ ({ad})", "1:10");
            }
        }

        /// <summary>Detayı başlığıyla listeye ekler (Detaylar içindeki ekle ile aynı).</summary>
        private static void DetayEkle(List<Cizim> liste, Cizim c, string baslik, string olcek)
        {
            var sn = c.Sinir();
            c.Ox = 0; c.Oy = 0; c.S = 1;
            c.Baslik((sn.X0 + sn.X1) / 2, sn.Y0 - 40, baslik, olcek, 16, Katmanlar.Baslik);
            liste.Add(c);
        }
    }
}
