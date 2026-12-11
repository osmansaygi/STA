using CelikCati;
namespace CelikMarkiz
{
    /// <summary>
    /// Pimli gergi ucu (estetik mafsallı birleşim): mesnette tek damla kulak (taban ekseni gergi ekseni üzerinde, eğilmesiz), boru ucunda
    /// kapak levhası + iki damla çatal levhası, kubbe somunlu pim. Ölçüler AISC 360 D5 (pim bağlantılı eleman) kurallarından.
    /// </summary>
    public sealed partial class MarkizHesap
    {
        public sealed record PimUc(bool Ust, (double Y, double Z) W, (double Y, double Z) P, (double Y, double Z) Kapak, (double Y, double Z) BoruUcu,
            List<(double Y, double Z)> Kulak, List<(double Y, double Z)> Catal, double Taban, double Rl, double Rf, double Ey, double Ez, double Dismerkez, double TabanMerkez, string Uyari);

        public double PimD => BulonCap(G.GergiPim);
        public double PimDelik => PimD + 1;
        public const double PimBosluk = 2;
        public double KapakT => G.GergiKapakT > 0 ? G.GergiKapakT : 15;
        public double KulakBeff => 2 * G.KulakT + 16;
        public double CatalBeff => 2 * G.CatalT + 16;
        private static double Yuk5(double v) => Math.Ceiling(v / 5) * 5;
        /// <summary>Kulak ucu yarıçapı (mm): a = R − d0/2 ≥ 1,33·beff ve w = 2R ≥ 2·beff + d (AISC D5.2).</summary>
        public double KulakR => Yuk5(Math.Max(PimDelik / 2 + 1.33 * KulakBeff, (2 * KulakBeff + PimD) / 2));
        public double CatalR => Yuk5(Math.Max(PimDelik / 2 + 1.33 * CatalBeff, (2 * CatalBeff + PimD) / 2));
        public double KulakTaban => Yuk5(2 * KulakR + 40);

        private static List<(double Y, double Z)> Zarf(IEnumerable<(double Y, double Z)> nokta)
        {
            var p = nokta.Distinct().OrderBy(q => q.Y).ThenBy(q => q.Z).ToList();
            if (p.Count < 3) return p;
            double Cr((double Y, double Z) o, (double Y, double Z) a, (double Y, double Z) b) => (a.Y - o.Y) * (b.Z - o.Z) - (a.Z - o.Z) * (b.Y - o.Y);
            var h = new List<(double, double)>();
            foreach (var q in p) { while (h.Count >= 2 && Cr(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
            int alt = h.Count + 1;
            for (int i = p.Count - 2; i >= 0; i--) { var q = p[i]; while (h.Count >= alt && Cr(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
            h.RemoveAt(h.Count - 1);
            return h;
        }
        private static IEnumerable<(double, double)> Daire((double Y, double Z) m, double r, int n = 48) => Enumerable.Range(0, n).Select(i => (m.Y + r * Math.Cos(2 * Math.PI * i / n), m.Z + r * Math.Sin(2 * Math.PI * i / n)));

        private static bool Kesisir(List<(double Y, double Z)> pl, double y0, double z0, double y1, double z1)
        {
            // çokgen (dışbükey) dikdörtgenle çakışıyor mu: köşe içeride ya da kenar kesişimi (örnekleme ile)
            for (int i = 0; i < pl.Count; i++)
            {
                var a = pl[i]; var b = pl[(i + 1) % pl.Count];
                for (int k = 0; k <= 20; k++) { double y = a.Y + (b.Y - a.Y) * k / 20, z = a.Z + (b.Z - a.Z) * k / 20; if (y > y0 && y < y1 && z > z0 && z < z1) return true; }
            }
            return false;
        }

        public PimUc PimUcGeo(bool ust)
        {
            var o = M.Geo; var gr = M.Gergiler[0];
            double ya = gr.Alt.P.Y, za = gr.Alt.P.Z, yu = gr.Ust.P.Y, zu = gr.Ust.P.Z, l = Math.Sqrt((yu - ya) * (yu - ya) + (zu - za) * (zu - za));
            double ey = (yu - ya) / l, ez = (zu - za) / l, ny = -ez, nz = ey;
            double D = M.GergiBoru.D / 1000, rl = KulakR / 1000, rf = CatalR / 1000, lb = KulakTaban / 1000; string uy = null;
            (double, double) P((double Y, double Z) p, double t) => (p.Y + ey * t, p.Z + ez * t);
            List<(double, double)> Catal((double Y, double Z) pp, (double Y, double Z) kap) => Zarf(Daire(pp, rf).Concat(new[] { (kap.Y + ny * D / 2, kap.Z + nz * D / 2), (kap.Y - ny * D / 2, kap.Z - nz * D / 2) }));
            if (!ust)
            {
                double zt = o.KonsolUst, tW = (zt - za) / ez; var W = (ya + ey * tW, zt);
                double camUst = o.CamAlt + o.CamKalinlik, s = Math.Max((camUst + rf + 0.012 - zt) / ez, rl / ez + 0.01);
                double ha = M.Asik.H / 1000, ba = M.Asik.B / 1000, zp = o.AsikZ + ha / 2 + 0.015;
                List<(double Y, double Z)> kulak = null; (double, double) pin = default;
                for (int it = 0; it < 40; it++)
                {
                    pin = P(W, s);
                    kulak = Zarf(Daire(pin, rl).Concat(new[] { (W.Item1 - lb / 2, zt), (W.Item1 + lb / 2, zt) }));
                    var ct0 = Catal(pin, P(pin, rf + 0.015));
                    bool carp = o.AsikY.Any(yr => Kesisir(kulak, yr - ba / 2 - 0.015, zt - 0.01, yr + ba / 2 + 0.015, zp) || Kesisir(ct0, yr - ba / 2 - 0.015, zt - 0.01, yr + ba / 2 + 0.015, zp + 0.01));
                    if (!carp) break;
                    s += 0.01; uy = "Kulak / çatal aşığa yaklaştığı için pim gergi ekseni boyunca yukarı kaydırıldı.";
                }
                var kap = P(pin, rf + 0.015); var bu = P(kap, KapakT / 1000);
                return new PimUc(false, W, pin, kap, bu, kulak, Catal(pin, kap), lb, rl, rf, ey, ez, 0, W.Item1, uy);
            }
            else
            {
                var W = (o.YOn, zu);
                double s = Math.Max((rf + 0.012) / Math.Abs(ey), rl + 0.01);
                var pin = P(W, -s);
                double zc = zu, z0 = o.ZUst + 0.005, z1 = o.ZUst + M.KirisH(1) - 0.005;
                if (zc - lb / 2 < z0) zc = z0 + lb / 2; if (zc + lb / 2 > z1) zc = z1 - lb / 2;
                if (lb > z1 - z0) { lb = z1 - z0; zc = (z0 + z1) / 2; uy = "Kulak tabanı kiriş yüksekliğiyle sınırlandı."; }
                var kulak = Zarf(Daire(pin, rl).Concat(new[] { (o.YOn, zc - lb / 2), (o.YOn, zc + lb / 2) }));
                var kap = P(pin, -(rf + 0.015)); var bu = P(kap, -KapakT / 1000);
                return new PimUc(true, W, pin, kap, bu, kulak, Catal(pin, kap), lb, rl, rf, ey, ez, zu - zc, zc, uy);
            }
        }

        private ElemanSonuc PimUcKontrol(bool ust)
        {
            var u = PimUcGeo(ust); var b = M.GergiBoru;
            double fy = M.Celik.Fy, fu = M.Celik.Fu, d = PimD, d0 = PimDelik, tl = G.KulakT, tf = G.CatalT, rl = KulakR, rf = CatalR, lb = u.Taban * 1000;
            var (c, bs, kc, kb) = GergiKuvvet(); double n = Math.Max(c, -bs); string kn = c >= -bs ? kc : kb;
            var s = new ElemanSonuc { Ad = ust ? "Gergi üst ucu – pimli (üst kiriş ön yüzü)" : "Gergi alt ucu – pimli (konsol üst başlığı)", Kesit = $"kulak PL{tl:0} R{rl:0}, çatal 2×PL{tf:0} R{rf:0}, pim {G.GergiPim} {G.BulonSinifi}", Anahtar = ust ? "GergiBagUst" : "GergiBagAlt" };
            // kulak (AISC D5.1, J7)
            double be = Math.Min(KulakBeff, rl - d0 / 2), a = rl - d0 / 2;
            s.Kontroller.Add(new Kontrol($"Kulak net kesit çekme kopması φ·Fu·2·t·beff (beff = {be:0})", c, 0.75 * fu * 2 * tl * be / 1e3, "kN", kc));
            s.Kontroller.Add(new Kontrol("Kulak pim arkası kesme kopması φ·0,6·Fu·Asf, Asf = 2t(a + d/2)", c, 0.75 * 0.6 * fu * 2 * tl * (a + d / 2) / 1e3, "kN", kc));
            s.Kontroller.Add(new Kontrol("Kulakta pim ezilmesi φ·1,8·Fy·t·d", n, 0.75 * 1.8 * fy * tl * d / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Kulak boyutu a ≥ 1,33·beff ve w ≥ 2·beff + d (AISC D5.2)", Math.Max(1.33 * KulakBeff / a, (2 * KulakBeff + d) / (2 * rl)), 1, "", "—"));
            // kulak tabanı: kuvvet çizgisi taban ortasından geçer (alt uç); üstte kiriş sınırıyla oluşan dışmerkezlik
            double nDik = n * (ust ? Math.Abs(u.Ey) : Math.Abs(u.Ez)), nPar = n * (ust ? Math.Abs(u.Ez) : Math.Abs(u.Ey)), e = Math.Abs(u.Dismerkez) * 1000;
            double sig = nDik * 1e3 / (tl * lb) + 6 * nDik * 1e3 * e / (tl * lb * lb), tau = nPar * 1e3 / (tl * lb);
            s.Kontroller.Add(new Kontrol("Kulak taban kesiti (σ/φFy)² + (τ/φ0,6Fy)² ≤ 1", Math.Pow(sig / (0.9 * fy), 2) + Math.Pow(tau / (0.9 * 0.6 * fy), 2), 1, "", kn));
            bool Taban((double Y, double Z) q) => ust ? Math.Abs(q.Y - M.Geo.YOn) < 1e-6 : Math.Abs(q.Z - M.Geo.KonsolUst) < 1e-6;
            double lfg = 0; for (int i = 0; i < u.Kulak.Count; i++) { var p1 = u.Kulak[i]; var p2 = u.Kulak[(i + 1) % u.Kulak.Count]; if (Taban(p1) && Taban(p2)) continue; lfg = Math.Max(lfg, Math.Sqrt(Math.Pow(p2.Y - p1.Y, 2) + Math.Pow(p2.Z - p1.Z, 2))); }
            {
                double hk = (ust ? Math.Abs(u.P.Y - M.Geo.YOn) : u.P.Z - M.Geo.KonsolUst) * 1000, klk = 1.2 * hk, rk = tl / Math.Sqrt(12), fek = Math.PI * Math.PI * Celik.E / Math.Pow(klk / rk, 2), fck = fy / fek <= 2.25 ? Math.Pow(0.658, fy / fek) * fy : 0.877 * fek;
                double pBurk = 0.9 * fck * 2 * rl * tl / 1e3;
                s.Kontroller.Add(new Kontrol($"Kulak basınç burkulması (pim – taban {hk:0} mm, K = 1,2, genişlik 2R)", -bs, pBurk, "kN", kb));
                if (-bs > 0.2 * pBurk) s.Kontroller.Add(new Kontrol($"Kulak serbest kenarı Lfg / t ≤ 0,75·√(E/Fy) (Lfg = {lfg * 1000:0} mm; kenar berkitmesi yok)", lfg * 1000 / tl, 0.75 * Math.Sqrt(Celik.E / fy), "", "—"));
                else s.Notlar.Add($"Kulak serbest kenarı ({lfg * 1000:0} mm): Lfg/t ≤ 0,75√(E/Fy) ölçütü belirgin basınç taşıyan bağlantı levhaları içindir; gergideki en büyük basınç ({-bs:0.0} kN) kulağın burkulma dayanımının ({pBurk:0} kN) %20'sinden küçük olduğundan kulak doğrudan burkulmaya karşı kontrol edilmiş, kenar berkitmesi gerekmemiştir.");
            }
            double tMes = ust ? KirisBaglantiT : G.KonsolTf, aL = KaynakA(tl, tMes);
            double fN = nDik * 1e3 / (2 * lb) + 6 * nDik * 1e3 * e / (2 * lb * lb), fV = nPar * 1e3 / (2 * lb);
            s.Kontroller.Add(new Kontrol($"Kulak – {(ust ? "kiriş ön yüzü" : "konsol üst başlığı")} kaynağı (iki yanlı a = {aL:0.#}, {lb:0} mm)", Math.Sqrt(fN * fN + fV * fV), 0.75 * 0.6 * Fexx * aL, "N/mm", kn));
            // çatal (iki levha)
            double bf = Math.Min(CatalBeff, rf - d0 / 2), af = rf - d0 / 2;
            s.Kontroller.Add(new Kontrol($"Çatal levhaları net kesit kopması 2 × φ·Fu·2·t·beff (beff = {bf:0})", c, 2 * 0.75 * fu * 2 * tf * bf / 1e3, "kN", kc));
            s.Kontroller.Add(new Kontrol("Çatal levhaları pim arkası kesme kopması 2 × φ·0,6·Fu·2t(a + d/2)", c, 2 * 0.75 * 0.6 * fu * 2 * tf * (af + d / 2) / 1e3, "kN", kc));
            s.Kontroller.Add(new Kontrol("Çatal levhalarında pim ezilmesi 2 × φ·1,8·Fy·t·d", n, 2 * 0.75 * 1.8 * fy * tf * d / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Çatal boyutu a ≥ 1,33·beff ve w ≥ 2·beff + d (AISC D5.2)", Math.Max(1.33 * CatalBeff / af, (2 * CatalBeff + d) / (2 * rf)), 1, "", "—"));
            double aC = KaynakA(tf, KapakT), lC = 2 * 2 * b.D, aP = KaynakA(b.T, KapakT);
            s.Kontroller.Add(new Kontrol($"Çatal – kapak kaynağı (2 levha × 2 yan × {b.D:0}, a = {aC:0.#})", n, 0.75 * 0.6 * Fexx * aC * lC / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol($"Kapak – boru çevre kaynağı (π·D, a = {aP:0.#})", n, 0.75 * 0.6 * Fexx * aP * Math.PI * b.D / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol($"Boru cidarı kesme kopması (kapak kaynağı hizası) φ·0,6·Fu·t·π·D (t = {b.T:0.#})", n, 0.75 * 0.6 * fu * b.T * Math.PI * b.D / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol($"Kapak levhası eğilmesi (çatal levhaları arası kol, PL{KapakT:0})", n * KapakKol / 4 / 1e3, 0.9 * fy * b.D * KapakT * KapakT / 4 / 1e6, "kN·m", kn));
            // pim
            double ab = Math.PI * d * d / 4, fyb = 0.8 * FubBulon, mPim = n / 2 * (tf / 2 + PimBosluk + tl / 4) / 1e3;
            s.Kontroller.Add(new Kontrol("Pim çift tesirli kesme 2·φ·0,45·Fub·Ab", n, 2 * 0.75 * 0.45 * FubBulon * ab / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Pim eğilmesi M = N/2·(tç/2 + boşluk + tk/4) ≤ φ·Fy·d³/6", mPim, 0.9 * fyb * d * d * d / 6 / 1e6, "kN·m", kn));
            if (!ust)
            {
                double h0 = M.KonsolH(Math.Max(0, u.W.Y - M.Geo.YOn)) * 1000, tw = G.KonsolTw, tff = G.KonsolTf, k = tff + Math.Max(3, Math.Floor(0.5 * tw));
                double ry = fy * tw * (5 * k + lb) / 1e3, rc = 0.75 * 0.80 * tw * tw * (1 + 3 * (lb / h0) * Math.Pow(tw / tff, 1.5)) * Math.Sqrt(Celik.E * fy * tff / tw) / 1e3, nz = n * Math.Abs(u.Ez);
                GergiBerkitme = nz > ry || nz > rc;
                s.Kontroller.Add(new Kontrol("Konsol gövdesi yerel akma (AISC J10.2)", nz, ry, "kN", kn));
                s.Kontroller.Add(new Kontrol("Konsol gövdesi buruşma (AISC J10.3)", nz, rc, "kN", kn));
                double camAlt = M.Geo.CamAlt, kulakUst = u.Kulak.Max(q => q.Z);
                s.Notlar.Add($"Cam, kulağın geçtiği yerde {tl + 6:0} mm genişliğinde derzli kesilir (cam firması). Çatal ve boru camın tamamen üstündedir (çatal altı camdan {(u.P.Z - u.Rf - (camAlt + M.Geo.CamKalinlik)) * 1000:0} mm yukarıda).");
                s.D["bst"] = (G.KonsolB - tw) / 2 - 10; s.D["tst"] = Math.Max(8, Math.Ceiling(tw / 2) * 2);
            }
            else
            {
                double tfl = KirisBaglantiT, rf2 = 0.9 * 6.25 * fy * tfl * tfl / 1e3, ny = n * Math.Abs(u.Ey);
                bool ber = !M.Orme && (M.KP[1].Kapali || M.KP[1].Yatay);
                s.Kontroller.Add(new Kontrol($"Kiriş ön yüzünde yerel eğilme (AISC J10.1, t = {tfl:0})", ny, ber ? 2 * rf2 : rf2, "kN", kc, ber ? "Gergi hizasında kirişte berkitme / diyafram levhası vardır (LV7)." : null));
            }
            s.Notlar.Add($"Pim {G.GergiPim} {G.BulonSinifi} (delik Ø{d0:0}), iki ucunda kubbe (şapkalı) somun DIN 1587 + pul; somunlar sıkıldıktan sonra kilitlenir. Kulak – çatal arası boşluk {PimBosluk:0} mm, çatal iç açıklığı {tl + 2 * PimBosluk:0} mm.");
            if (u.Uyari != null) s.Notlar.Add(u.Uyari);
            s.D["N"] = n; s.D["aL"] = aL; s.D["aC"] = aC; s.D["aP"] = aP; s.D["Lb"] = lb; s.D["e"] = e; s.D["rl"] = rl; s.D["rf"] = rf;
            return s;
        }
    }
}
