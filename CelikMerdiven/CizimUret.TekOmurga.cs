using CelikCati;

namespace CelikMerdiven
{
    /// <summary>Tek omurga (Faz 3) detayları: kol boyunca basamak kesiti, enine kesit (destek profili + kama guse), kiriş üstü / altı kolon bağlantısı.</summary>
    public static partial class CizimUret
    {
        private static void TekOmurgaDetaylari(MerdivenHesap h, Action<Cizim, string, string> ekle, double tS, double hb, int nb, bool sac)
        {
            var m = h.M; var g = h.G; var L = m.Limon;
            double lb = L.B / 1000, lhh = L.H / 1000, ltw = L.Tw / 1000;
            double b = m.OrtBasamak, hr = m.RihtH, egim = hr / b, cos = 1 / Math.Sqrt(1 + egim * egim);
            var (gh0, gl0, ym0) = h.Guse; double gh = gh0 / 1000, gl = gl0 / 1000, ymin = ym0 / 1000, tk = Math.Max(g.GuseKapakT, 1) / 1000;
            double lc = h.BasamakAciklik().Konsol;

            double eu = m.LimonUstFark;                                                               // ilk rıhtta omurga üstünün rıht kotundan düşüklüğü
            // T1) kol boyunca kesit: basamak, kısa yükseltme, önünde kama guse (yandan), omurga
            {
                var c = new Cizim { S = S10 };
                double Lt(double x) => hr - tS - eu + x * egim;                                       // omurga üst çizgisi (kol boyunca, ilk rıhttan x)
                double xa = -0.10, xb = 3 * b + 0.10;
                var ustC = new[] { (X: xa - 0.2, Y: Lt(xa - 0.2)), (X: xb + 0.2, Y: Lt(xb + 0.2)) };
                c.Coklu(Katmanlar.Mertek, true, Kirp(Kirp(ustC.Concat(Kaydir(ustC, -lhh).Reverse()).ToArray(), 1, 0, xa), -1, 0, -xb));
                for (int i = 0; i < 3; i++)
                {
                    double x0 = i * b, z = (i + 1) * hr, xc = x0 + b / 2;
                    c.Coklu(KBasamak, true, BasamakKesiti(x0, x0 + b, z, tS, hb, nb));
                    double y1 = xc - lhh / 2, y2 = xc + lhh / 2;
                    c.Coklu(Katmanlar.Mertek, true, (y1, Lt(y1)), (y2, Lt(y2)), (y2, z - tS), (y1, z - tS));      // yükseltme
                    c.Dikdortgen(Katmanlar.Levha, xc - lb / 2, z - tS - gh, xc + lb / 2, z - tS);                 // kama guse (yandan; önde)
                    KaynakSimgesi(c, y2, Lt(y2));
                }
                Olc(c, 0, hr, b, hr, 0.10);
                Olc(c, b, hr, b, 2 * hr, -0.12, Mm(hr));
                { double y2 = 1.5 * b + lhh / 2; Olc(c, y2 + 0.02, Lt(y2), y2 + 0.02, 2 * hr - tS, -0.06); }
                c.Etiket(b / 2 + lb / 4, hr - tS - gh / 2, -0.30, hr + 0.12, $"Kama guse {L.Ad} profilden (yükseltme ve omurga yan yüzünde; yandan görünüş)", 9);
                c.Etiket(b / 2 - lhh / 2, (Lt(b / 2) + hr - tS) / 2, -0.30, hr - 0.22, $"Yükseltme {L.Ad} (kısa; B kenarı omurgayla aynı hizada, yokuş yukarı kenarı en az {ym0:0}); omurgaya ve saca kaynak", 9);
                c.Etiket(xb - 0.05, Lt(xb - 0.05) - lhh / 2, xb + 0.12, Lt(xb) - 0.32, $"Omurga (limonluk kirişi) {L.Ad}", 9);
                c.Etiket(2.5 * b, 3 * hr, 3 * b + 0.12, 3 * hr + 0.12, sac ? $"Bükme sac basamak t = {g.BasamakSacT:0}, büküm {g.BasamakBukum:0} mm; alın kapaması yok" : "Hazır basamak", 9);
                ekle(c, "BASAMAK DETAYI (TEK OMURGA, KOL BOYUNCA KESİT)", "1:10");
            }

            // T2) enine kesit: kısa yükseltme, iki yanda kama guse (sacın altında, uca 100 mm kalana kadar), omurga
            {
                var c = new Cizim { S = S10 };
                double zs = -tS, yc = eu - b / 2 * egim, zo = zs - yc;                              // sac altı, omurga üstü (basamak ortasında)
                double ho = lhh / cos;                                                                // omurganın düşey kesit yüksekliği
                c.Coklu(KBasamak, true, (-lc, 0), (lc, 0), (lc, -hb), (lc - tS, -hb), (lc - tS, -tS), (-lc + tS, -tS), (-lc + tS, -hb), (-lc, -hb));
                c.Dikdortgen(Katmanlar.Mertek, -lb / 2, zo, lb / 2, zs);                              // yükseltme
                c.Dikdortgen(Katmanlar.Mertek, -lb / 2, zo - ho, lb / 2, zo);                         // omurga
                c.Dikdortgen(Katmanlar.Mertek, -lb / 2 + ltw, zo - ho + ltw, lb / 2 - ltw, zo - ltw);
                foreach (int sg in new[] { -1, 1 })
                {
                    double x0 = sg * lb / 2, x1 = sg * (lb / 2 + gl);
                    double uc = h.GuseUc / 1000;
                    c.Coklu(Katmanlar.Levha, true, (x0, zs), (x1, zs), (x1, zs - uc), (x0, zs - gh));  // kama guse (uçta uç yüksekliği)
                    double dx = Math.Abs(x1 - x0), dz = gh - uc, ll = Math.Sqrt(dx * dx + dz * dz), nx = dz / ll * sg, nz = -dx / ll;
                    c.Coklu(Katmanlar.Levha, true, (x0, zs - gh), (x1, zs - uc), (x1 + nx * tk, zs - uc + nz * tk), (x0 + nx * tk, zs - gh + nz * tk));   // kapak sacı
                    KaynakSimgesi(c, x0, zs - gh, sg); KaynakSimgesi(c, x0, zo, sg);
                }
                Olc(c, -lc, 0, 0, 0, 0.10); Olc(c, 0, 0, lc, 0, 0.10);
                Olc(c, lb / 2, zs, lb / 2 + gl, zs, -gh - 0.08, $"l = {gl0:0}");
                Olc(c, lb / 2 + gl, zs, lc, zs, -gh - 0.08);
                Olc(c, lb / 2 + 0.01, zs - gh, lb / 2 + 0.01, zs, -0.05, $"h = {gh0:0}");
                Olc(c, lb / 2 + gl + 0.02, zs - h.GuseUc / 1000, lb / 2 + gl + 0.02, zs, -0.06, $"{h.GuseUc:0}");
                Olc(c, -lb / 2 - 0.02, zo, -lb / 2 - 0.02, zs, 0.06);
                c.Etiket(lb / 2 + gl / 3, zs - gh / 3, lc + 0.10, zs - 0.12, $"Kama guse: {L.Ad} profilden kesilmiş (h = {gh0:0}, uç {h.GuseUc:0}, l = {gl0:0}; uca 100 mm), eğik yüze {g.GuseKapakT:0} mm kapak sacı; kökü yükseltme ve omurga yan yüzüne, üstü saca çevre kaynak", 9);
                c.Etiket(-lb / 2, (zo + zs) / 2, -lc - 0.10, zs - 0.10, $"Yükseltme {L.Ad} (kısa)", 9);
                c.Etiket(-lb / 2, zo - ho / 2, -lc - 0.10, zo - ho / 2 - 0.10, $"Omurga (limonluk kirişi) {L.Ad}", 9);
                c.Etiket(lc - 0.05, -tS / 2, lc + 0.10, 0.12, sac ? $"Basamak sacı t = {g.BasamakSacT:0} (ayrı konsol profili yok)" : "Hazır basamak", 9);
                ekle(c, $"TEK OMURGA BASAMAK DESTEĞİ – ENİNE KESİT (sahanlıkta guseler omurga yanında, en çok {Mm(g.SahanlikKonsolAraligi)} mm arayla)", "1:10");
            }
        }

        /// <summary>Kiriş üstü / altı kolon: alt kat kirişi üstünde taban levhası, üst kat kirişinin altında başlık levhası (kiriş enine kesit).</summary>
        private static void KolonKirisDetayi(MerdivenHesap h, KolonB kb, Action<Cizim, string, string> ekle, double bl, double tp, int ny, double sy, double d, double hef, string levha, string ankraj)
        {
            var m = h.M; var g = h.G; var bnt = kb.Bant;
            var c = new Cizim { S = S10 };
            double W = bnt.B, Hk = bnt.H, kbw = kb.K.B / 1000, ktw = kb.K.Tw / 1000;
            double xd = bnt.C1, xc = xd + kb.Kayma;                                     // kirişin 1. yüzü x = 0; çizilen eksen ve (kaydırılmış) kolon merkezi
            double yar = (ny - 1) * sy / 2, kolBoy = 0.35;
            bool temel = g.Baslangic != Baslangic.KatArasi;
            void Uc(double zb, int yon)                                                 // yon +1: kiriş üstü (ayak), −1: kiriş altı (baş)
            {
                if (yon > 0 && temel) c.Cizgi(Katmanlar.Beton, -0.10, zb, W + 0.10, zb);
                else c.Dikdortgen(Katmanlar.Beton, 0, yon > 0 ? zb - Hk : zb, W, yon > 0 ? zb : zb + Hk);
                double zl0 = yon > 0 ? zb : zb - tp, zl1 = zl0 + tp;
                c.Dikdortgen(Katmanlar.Levha, xc - bl / 2, zl0, xc + bl / 2, zl1);
                double zk0 = yon > 0 ? zl1 : zl0 - kolBoy, zk1 = yon > 0 ? zl1 + kolBoy : zl0;
                c.Cizgi(Katmanlar.Kolon, xc - kbw / 2, zk0, xc - kbw / 2, zk1); c.Cizgi(Katmanlar.Kolon, xc + kbw / 2, zk0, xc + kbw / 2, zk1);
                c.Kesikli(Katmanlar.Gizli, xc - kbw / 2 + ktw, zk0, xc - kbw / 2 + ktw, zk1); c.Kesikli(Katmanlar.Gizli, xc + kbw / 2 - ktw, zk0, xc + kbw / 2 - ktw, zk1);
                var sira = Enumerable.Range(0, ny).Select(i => xc - yar + i * sy).ToList();
                foreach (double xa in sira)
                {
                    double zg = yon > 0 ? zb - hef : zb + hef, zu = yon > 0 ? zl1 + 0.022 : zl0 - 0.022;
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d / 2, Math.Min(zg, zu), xa + d / 2, Math.Max(zg, zu));
                }
                KaynakSimgesi(c, xc + kbw / 2, yon > 0 ? zl1 : zl0);
                if (!(yon > 0 && temel))
                {
                    var xs = new List<double> { 0 }; xs.AddRange(sira); xs.Add(W);
                    double zo = yon > 0 ? zb - Hk : zb + Hk;
                    for (int i = 0; i + 1 < xs.Count; i++) Olc(c, xs[i], zo, xs[i + 1], zo, yon > 0 ? -0.08 : 0.08);
                }
                Olc(c, xc - bl / 2, yon > 0 ? zl1 : zl0, xc + bl / 2, yon > 0 ? zl1 : zl0, yon > 0 ? 0.42 : -0.42);
            }
            Uc(0, 1);
            double ust = kolBoy * 2 + 2 * tp + 0.30;
            Uc(ust, -1);
            c.Kesikli(KEksen, xd, (temel ? -0.10 : -Hk) - 0.05, xd, ust + Hk + 0.05);
            c.Yazi(Katmanlar.Yazi, xd + 0.01, ust + Hk + 0.06, 8, "çizilen kolon ekseni", 0, 0);
            if (Math.Abs(kb.Kayma) > 0.0005) c.Yazi(Katmanlar.Yazi, xc + 0.01, ust / 2, 8, $"kolon ekseni {Mm(Math.Abs(kb.Kayma))} mm kiriş içine kaydırıldı", 0, 0);
            string ba = string.IsNullOrWhiteSpace(bnt.Ad) ? "B.A. KİRİŞ" : bnt.Ad;
            if (!temel) c.Yazi(Katmanlar.Yazi, W / 2, -Hk / 2, 9, ba, 0, 1, true);
            c.Yazi(Katmanlar.Yazi, W / 2, ust + Hk / 2, 9, "üst kat " + ba, 0, 1, true);
            c.Etiket(xc + bl / 2, tp / 2, W + 0.12, 0.10, $"Taban levhası {levha} (kiriş enine {Mm(bl)} ≤ kiriş genişliği {Mm(W)}); {ankraj}", 9);
            c.Etiket(xc + bl / 2, ust - tp / 2, W + 0.12, ust - 0.10, $"Başlık levhası {levha}, kiriş alt yüzüne; {ankraj}", 9);
            c.Etiket(xc + kbw / 2, tp + kolBoy / 2, W + 0.12, tp + kolBoy / 2, $"Kolon {kb.K.Ad}, boy {Mm(kb.Boy)} (kat yüksekliği − kiriş yüksekliği); levhalara çevre köşe kaynağı", 9);
            ekle(c, $"KOLON – BETONARME KİRİŞ BAĞLANTISI (kiriş enine kesit; {string.Join(", ", m.Kolonlar.Where(k => k.Bas != null).Select(k => k.Ad))})", "1:10");
        }


        /// <summary>
        /// Kolon – limonluk kirişi çift kesme lamalı (mafsallı) birleşim detayı: kol boyunca görünüş (lama, bulonlar, boşluk, sahanlık sacı) ve A-A plan kesiti.
        /// Kolon kesilmez.
        /// </summary>
        private static void KolonLimonDetayi(MerdivenHesap h, Action<Cizim, string, string> ekle)
        {
            var m = h.M; var g = h.G;
            foreach (var kb in m.Kolonlar.Where(k => k.Bas != null).Take(1))
            {
                if (!h.KolonLama.TryGetValue(kb.Ad, out var ld)) continue;
                var hat = m.Hatlar.FirstOrDefault(x => x.Ana.Count > 0 && (x.Ana[0].D == kb.Ust || x.Ana[^1].D == kb.Ust)); if (hat == null) continue;
                var L = hat.K; var C = kb.K;
                double b0 = C.B / 1000, t0 = C.Tw / 1000, h1 = L.H / 1000, b1 = L.B / 1000, tw = L.Tw / 1000, tS = m.SacT;
                double d = ld.D / 1000, d0 = d + 0.002, tf = ld.Tf / 1000, hf = ld.Hf / 1000, lf = ld.Lf / 1000, eB = ld.E / 1000, bo = ld.Bosluk / 1000, p = ld.P / 1000;
                double lx = 0.55, ust = 0.30, alt = 0.35, zm = -h1 / 2;
                var zs = Enumerable.Range(0, ld.N).Select(i => zm + (ld.N == 1 ? 0 : -p * (ld.N - 1) / 2 + i * p)).ToArray();
                string adlar = string.Join(", ", m.Kolonlar.Where(k => k.Bas != null).Select(k => k.Ad));
                var c = new Cizim { S = S10 };
                // --- görünüş (kol boyunca): kolon x ∈ [−b0, 0] (kesilmez), yüzü x = 0; limonluk kirişi üstü z = 0 (sahanlık sacı altı)
                c.Dikdortgen(KBasamak, -b0 - 0.05, 0, lx, tS);
                if (m.KaplamaH > 0) c.Cizgi(Katmanlar.Mimari, -b0 - 0.05, tS + m.KaplamaH, lx, tS + m.KaplamaH);
                c.Cizgi(Katmanlar.Kolon, -b0, -h1 - alt, -b0, ust); c.Cizgi(Katmanlar.Kolon, 0, -h1 - alt, 0, ust);
                c.Kesikli(Katmanlar.Gizli, -b0 + t0, -h1 - alt, -b0 + t0, ust); c.Kesikli(Katmanlar.Gizli, -t0, -h1 - alt, -t0, ust);
                c.Coklu(Katmanlar.Kolon, false, (-b0, ust), (-b0 * 2 / 3, ust + 0.015), (-b0 / 3, ust - 0.015), (0, ust));
                c.Coklu(Katmanlar.Kolon, false, (-b0, -h1 - alt), (-b0 * 2 / 3, -h1 - alt + 0.015), (-b0 / 3, -h1 - alt - 0.015), (0, -h1 - alt));
                c.Dikdortgen(Katmanlar.Mertek, bo, -h1, lx, 0);
                c.Kesikli(Katmanlar.Gizli, bo, -tw, lx, -tw); c.Kesikli(Katmanlar.Gizli, bo, -h1 + tw, lx, -h1 + tw);
                c.Coklu(Katmanlar.Mertek, false, (lx, 0), (lx - 0.015, -h1 / 3), (lx + 0.015, -2 * h1 / 3), (lx, -h1));
                c.Dikdortgen(Katmanlar.Levha, 0, zm - hf / 2, lf, zm + hf / 2);                         // öndeki kesme laması
                foreach (double z in zs)
                {
                    c.Daire(Katmanlar.Ankraj, eB, z, d0 / 2); c.Cizgi(Katmanlar.Ankraj, eB - d0, z, eB + d0, z); c.Cizgi(Katmanlar.Ankraj, eB, z - d0, eB, z + d0);
                }
                KaynakSimgesi(c, 0, zm + hf / 2); KaynakSimgesi(c, 0, zm - hf / 2);
                Olc(c, 0, -h1 - 0.04, bo, -h1 - 0.04, -0.06, Mm(bo));
                Olc(c, 0, zm + hf / 2 + 0.02, eB, zm + hf / 2 + 0.02, 0.06, Mm(eB));
                Olc(c, 0, -h1 - 0.04, lf, -h1 - 0.04, -0.13, Mm(lf));
                Olc(c, lf + 0.03, zm - hf / 2, lf + 0.03, zm + hf / 2, -0.10, Mm(hf));
                { var zl = new List<double> { zm - hf / 2 }; zl.AddRange(zs); zl.Add(zm + hf / 2); for (int i = 0; i + 1 < zl.Count; i++) Olc(c, lf + 0.03, zl[i], lf + 0.03, zl[i + 1], -0.04, Mm(zl[i + 1] - zl[i])); }
                Olc(c, lx + 0.04, -h1, lx + 0.04, 0, -0.06, Mm(h1));
                Olc(c, -b0, -h1 - alt - 0.02, 0, -h1 - alt - 0.02, -0.06, Mm(b0));
                c.Etiket(-b0 / 2, ust * 0.6, -b0 - 0.30, ust + 0.05, $"Kolon {C.Ad} (kesilmez, sahanlıktan geçer)", 9);
                c.Etiket(lf * 0.4, zm + hf * 0.35, lx * 0.55, ust * 0.7, $"2 × kesme laması PL {Mm(lf)}×{Mm(hf)}×{Mm(tf)} (limonluk kirişinin iki yanında); kolon yüzüne iki yandan köşe kaynağı a = {N(ld.A, 1)} (atölyede)", 9);
                c.Etiket(eB, zs[0], lx + 0.20, -h1 - 0.10, $"{ld.N} × M{ld.D:0} 8.8 bulon + somun + 2 pul (lamalardan ve limonluk kirişinin iki gövdesinden geçer), delik Ø{ld.D + 2:0}", 9);
                c.Etiket(lx * 0.75, -h1 / 2, lx + 0.20, -h1 / 2 + 0.08, $"Limonluk kirişi {L.Ad} (uç kolon yüzünden {Mm(bo)} boşluklu; kapalı uç: {Mm(Math.Max(tw, 0.005))} kapak sacı)", 9);
                c.Etiket(lx * 0.8, tS / 2, lx + 0.20, 0.14, $"Sahanlık sacı t = {g.BasamakSacT:0}", 9);
                // --- A-A plan kesiti (bulon hizasında): kolon kare, iki lama, limonluk kirişi kutusu, bulon
                double oy = -h1 - alt - 0.28 - b0 / 2;
                c.Dikdortgen(Katmanlar.Kolon, -b0, oy - b0 / 2, 0, oy + b0 / 2); c.Dikdortgen(Katmanlar.Kolon, -b0 + t0, oy - b0 / 2 + t0, -t0, oy + b0 / 2 - t0);
                c.Dikdortgen(Katmanlar.Mertek, bo, oy - b1 / 2, lx, oy + b1 / 2); c.Dikdortgen(Katmanlar.Mertek, bo + tw, oy - b1 / 2 + tw, lx, oy + b1 / 2 - tw);
                foreach (int sg in new[] { -1, 1 })
                {
                    double y0 = oy + sg * b1 / 2, y1 = oy + sg * (b1 / 2 + tf);
                    c.Dikdortgen(Katmanlar.Levha, 0, Math.Min(y0, y1), lf, Math.Max(y0, y1));
                    KaynakSimgesi(c, 0, y1, -1); KaynakSimgesi(c, 0, y0 + (sg > 0 ? 0.002 : -0.002), -1);
                }
                double yb = b1 / 2 + tf, kafa = 0.6 * d + 0.003;
                c.Dikdortgen(Katmanlar.Ankraj, eB - d / 2, oy - yb - kafa, eB + d / 2, oy + yb + kafa + 0.006);
                c.Dikdortgen(Katmanlar.Ankraj, eB - 0.9 * d, oy - yb - kafa, eB + 0.9 * d, oy - yb);
                c.Dikdortgen(Katmanlar.Ankraj, eB - 0.9 * d, oy + yb, eB + 0.9 * d, oy + yb + 0.8 * d + 0.003);
                Olc(c, lx + 0.03, oy - b1 / 2, lx + 0.03, oy + b1 / 2, -0.05, Mm(b1));
                Olc(c, lf + 0.02, oy + b1 / 2, lf + 0.02, oy + b1 / 2 + tf, -0.10, Mm(tf));
                Olc(c, -b0 - 0.03, oy - b0 / 2, -b0 - 0.03, oy + b0 / 2, 0.05, Mm(b0));
                c.Yazi(Katmanlar.Yazi, (-b0 + lx) / 2, oy - b0 / 2 - 0.12, 9, "A-A KESİTİ (bulon hizası)", 0, 1, true);
                if (Math.Abs(kb.Kayma) > 0.0005) c.Yazi(Katmanlar.Yazi, (-b0 + lx) / 2, oy - b0 / 2 - 0.18, 8, $"Kolon ekseni çizilen eksenden {Mm(Math.Abs(kb.Kayma))} mm kiriş içine kaydırılmıştır; limonluk kirişi boyu kolon yüzüne göre alınır.", 0, 1);
                var bs = h.KolonBirlesimSonuc.FirstOrDefault(q => q.Anahtar == kb.Ad);
                if (bs != null) c.Yazi(Katmanlar.Yazi, (-b0 + lx) / 2, oy - b0 / 2 - 0.24, 8, $"Mafsallı birleşim: kesme, eksenel kuvvet ve burulma aktarılır, eğilme momenti aktarılmaz; birleşim oranı {N(bs.Oran, 2)}", 0, 1);
                ekle(c, $"KOLON – LİMONLUK KİRİŞİ BİRLEŞİMİ, ÇİFT KESME LAMALI ({adlar})", "1:10");
            }
        }
    }
}
