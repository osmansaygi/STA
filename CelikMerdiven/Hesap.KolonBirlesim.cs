using CelikCati;

namespace CelikMerdiven
{
    /// <summary>
    /// Sahanlıktan geçen (kesilmeyen) kolona limonluk kirişi (omurga) bağlantısı.
    /// Varsayılan: çift kesme lamalı bulonlu mafsallı birleşim — kolon yüzüne atölyede iki düşey lama kaynaklıdır, limonluk kirişi lamaların arasına girer,
    /// yatay bulonlar lamalardan ve limonluk kirişinin iki gövdesinden geçer (iki kesme düzlemi). Eğilme momenti aktarılmaz (modelde uç mafsalı);
    /// kesme, eksenel kuvvet ve burulma (lamalarda zıt yönlü düşey kuvvet çifti) aktarılır.
    /// Kontroller ÇYTHYE 2016 Bölüm 13 (bulon kesme, çekme, etkileşim, ezilme, kenar yırtılması; lama gerilmesi; köşe kaynağı) ve
    /// EN 1993-1-8 Tablo 7.13 (kutu kolon yüzüne boyuna levha: yüz dayanımı; lama kalınlığı ≤ t0·fu0/fyp).
    /// Rijit seçenekte (KolonLimonMafsalli = false) yalnız kolon yüzü dayanımı (EN 1993-1-8 Tb. 7.14) kontrol edilir; kolon kesilmez.
    /// </summary>
    public sealed partial class MerdivenHesap
    {
        public readonly List<ElemanSonuc> KolonBirlesimSonuc = new();

        /// <summary>Çift kesme lamalı birleşim düzeni (mm): bulon çapı, adet (düşey sıra), aralık p, uç mesafesi e1 (üst/alt), kenar e2, lama kalınlığı tf, yüksekliği hf, boyu lf, bulon ekseninin kolon yüzünden uzaklığı e, boşluk, lama eksenleri arası s, kaynak a.</summary>
        public sealed record LamaDuzeni(double D, int N, double P, double E1, double E2, double Tf, double Hf, double Lf, double E, double Bosluk, double S, double A);
        public readonly Dictionary<string, LamaDuzeni> KolonLama = new();

        private void KolonBirlesimKontrol()
        {
            foreach (var kb in M.Kolonlar.Where(k => k.Bas != null))
            {
                var d = kb.Ust;
                foreach (var hat in M.Hatlar.Where(h => h.Ana.Count > 0 && (h.Ana[0].D == d || h.Ana[^1].D == d)))
                {
                    var e = hat.Elemanlar.First(x => x.I == d || x.J == d); bool j = e.J == d;
                    if (G.KolonLimonMafsalli) LamaliBirlesim(kb, hat, e, j); else RijitYuz(kb, hat, e, j);
                }
            }
        }

        /// <summary>Kolon yüzü dayanımı (EN 1993-1-8 Tablo 7.14, β ≤ 0,85): limonluk kirişi kolon yüzüne rijit kaynaklı.</summary>
        private void RijitYuz(KolonB kb, Hat hat, Eleman e, bool j)
        {
            var L = hat.K; var c0 = kb.K; double b0 = c0.B, t0 = c0.Tw, fy0 = M.Celik.Fy, h1 = L.H, b1 = L.B;
            double beta = Math.Min(b1 / b0, 0.85), eta = h1 / b0, kn = 1;
            double MipRd = kn * fy0 * t0 * t0 * h1 * (1 / (2 * eta) + 2 / Math.Sqrt(1 - beta) + eta / (1 - beta)) / 1e6;
            double MopRd = kn * fy0 * t0 * t0 * (h1 * (1 + beta) / (2 * (1 - beta)) + Math.Sqrt(2 * b1 * b0 * (1 + beta) / (1 - beta))) / 1e6;
            double NRd = kn * fy0 * t0 * t0 / (1 - beta) * (2 * eta + 4 * Math.Sqrt(1 - beta)) / 1e3;
            var s = new ElemanSonuc { Ad = $"Kolon – limonluk kirişi birleşimi {kb.Ad} / {hat.Ad} (rijit kaynaklı)", Anahtar = kb.Ad, Kesit = $"{L.Ad} → {c0.Ad}" };
            double en = 0; string kk = "Y2";
            foreach (var k in Dayanim) { var u = Uc(Kuvvet(e, k), j); double o = Math.Abs(u.N) / NRd + u.My / MipRd + u.Mz / MopRd; if (o > en) { en = o; kk = k.Ad; } }
            s.Kontroller.Add(new Kontrol("Kolon yüzü N/NRd + Mip/MipRd + Mop/MopRd ≤ 1 (EN 1993-1-8 Tb. 7.14)", en, 1, "", kk));
            s.D["MipRd"] = MipRd; s.D["MopRd"] = MopRd; s.D["NRd"] = NRd;
            s.Notlar.Add($"Limonluk kirişi {L.Ad} kolon {c0.Ad} yüzüne tam nüfuziyetli küt kaynaklıdır; kolon kesilmez. Kolon yüzü yetmiyorsa birleşimi mafsallı (çift kesme lamalı) seçin.");
            KolonBirlesimSonuc.Add(s);
        }

        private void LamaliBirlesim(KolonB kb, Hat hat, Eleman e, bool j)
        {
            var L = hat.K; var c0 = kb.K;
            double b0 = c0.B, t0 = c0.Tw, fy0 = M.Celik.Fy, fu0 = 360, h1 = L.H, b1 = L.B, tw1 = L.Tw;
            double fy = M.Celik.Fy, fu = 360, fw = 0.75 * 0.6 * 420; const double fub = 800, bosluk = 10;
            var kuv = Dayanim.Select(k => (K: k, U: Uc(Kuvvet(e, k), j))).ToList();
            double tfMax = Math.Floor(t0 * fu0 / fy), tf0 = Math.Max(6, Math.Min(tfMax, Math.Max(8, tw1 + 2)));
            ElemanSonuc enIyi = null; LamaDuzeni enIyiD = null;
            foreach (double dd in new[] { 16.0, 20, 24 })
            {
                foreach (int n in new[] { 2, 3 })
                {
                    foreach (double tf in new[] { tf0, tf0 + 2, tf0 + 4 }.Where(t => t <= Math.Max(tfMax, tf0)).Distinct())
                    {
                        double d0 = dd + 2, e1 = Math.Ceiling(Math.Max(1.5 * d0, 2 * tw1 + d0) / 5) * 5, e2 = Math.Ceiling(Math.Max(1.5 * d0, 2 * dd) / 5) * 5;
                        double hf = h1 - 2 * Math.Max(tw1, 5);
                        double p = n > 1 ? Math.Floor((hf - 2 * e1) / (n - 1) / 5) * 5 : 0;
                        if (n > 1 && p < 3 * dd) continue;
                        double eB = bosluk + e2, lf = bosluk + 2 * e2, sL = b1 + tf, aW = MaxA(tf, t0);
                        var sn = Kontrolleri(kb, hat, kuv, dd, n, p, e1, e2, tf, hf, lf, eB, sL, aW, tfMax, fub, fy, fu, fy0, fu0, fw, b0, t0, tw1, d0);
                        if (enIyi == null || sn.Oran < enIyi.Oran) { enIyi = sn; enIyiD = new LamaDuzeni(dd, n, p, e1, e2, tf, hf, lf, eB, bosluk, sL, aW); }
                        if (sn.Yeterli) { enIyi = sn; enIyiD = new LamaDuzeni(dd, n, p, e1, e2, tf, hf, lf, eB, bosluk, sL, aW); goto bitti; }
                    }
                }
            }
            bitti:
            if (enIyi == null) return;
            KolonBirlesimSonuc.Add(enIyi);
            KolonLama[kb.Ad] = enIyiD;
        }

        private ElemanSonuc Kontrolleri(KolonB kb, Hat hat, List<(Kombinasyon K, (double N, double Vz, double Vy, double T, double My, double Mz) U)> kuv,
            double d, int n, double p, double e1, double e2, double tf, double hf, double lf, double eB, double sL, double aW, double tfMax,
            double fub, double fy, double fu, double fy0, double fu0, double fw, double b0, double t0, double tw1, double d0)
        {
            var L = hat.K;
            var s = new ElemanSonuc { Ad = $"Kolon – limonluk kirişi birleşimi {kb.Ad} / {hat.Ad} (çift kesme lamalı, mafsallı)", Anahtar = kb.Ad, Kesit = $"2 × PL {lf:0}×{hf:0}×{tf:0}, {n} M{d:0} 8.8" };
            double ab = Math.PI * d * d / 4, phi = 0.75, fnv = 0.45 * fub, fnt = 0.75 * fub;
            double mxRb = 0, mxTb = 0, mxEt = 0, mxFin = 0, mxWeld = 0, mxYuz = 0, mxOp = 0; string kRb = "Y2", kTb = "Y2", kEt = "Y2", kF = "Y2", kW = "Y2", kY = "Y2", kO = "Y2";
            double n1Rd = fy0 * t0 * t0 / (1 - tf / b0) * (2 * hf / b0 + 4 * Math.Sqrt(1 - tf / b0)) / 1e3;   // kN (boyuna levha, EN 1993-1-8 Tb. 7.13)
            double mipRd = 0.5 * n1Rd * hf / 1e3;                                                               // kN·m
            foreach (var (k, u) in kuv)
            {
                // her lamaya: düşey Vz/2 ± T/s (burulma kuvvet çifti), yatay N/2, enine Vy/2
                double vF = u.Vz / 2 + u.T * 1e3 / sL, nF = Math.Abs(u.N) / 2, yF = u.Vy / 2;
                double rb = Math.Sqrt(Math.Pow(vF / n, 2) + Math.Pow(nF / n, 2)), tb = Math.Abs(u.Vy) / n;
                if (rb > mxRb) { mxRb = rb; kRb = k.Ad; }
                if (tb > mxTb) { mxTb = tb; kTb = k.Ad; }
                double frv = rb * 1e3 / ab, fntp = Math.Min(fnt, 1.3 * fnt - fnt / (phi * fnv) * frv);
                double et = tb * 1e3 / ab / (phi * Math.Max(fntp, 1));
                if (et > mxEt) { mxEt = et; kEt = k.Ad; }
                double mF = vF * eB / 1e3;                                                                      // kN·m (düzlem içi, kolon yüzünde)
                double sig = nF * 1e3 / (tf * hf) + mF * 1e6 / (tf * hf * hf / 6), tau = vF * 1e3 / (tf * hf);
                double fin = Math.Sqrt(sig * sig + 3 * tau * tau) / (0.9 * fy);
                if (fin > mxFin) { mxFin = fin; kF = k.Ad; }
                double op = Math.Abs(yF) * eB * 1e3 / (0.9 * fy * hf * tf * tf / 4);
                if (op > mxOp) { mxOp = op; kO = k.Ad; }
                double lw = 2 * hf;
                double sN = nF * 1e3 / (aW * lw), sM = mF * 1e6 / (2 * aW * hf * hf / 6), tV = vF * 1e3 / (aW * lw);
                double sOp = Math.Abs(yF) * eB * 1e3 / (aW * hf * (tf + aW)), tY = Math.Abs(yF) * 1e3 / (aW * lw);
                double w = Math.Sqrt(Math.Pow(sN + sM + sOp, 2) + tV * tV + tY * tY) / fw;
                if (w > mxWeld) { mxWeld = w; kW = k.Ad; }
                double yz = nF / n1Rd + mF / mipRd;
                if (yz > mxYuz) { mxYuz = yz; kY = k.Ad; }
            }
            double rnv = phi * fnv * ab / 1e3, rnt = phi * fnt * ab / 1e3;
            s.Kontroller.Add(new Kontrol($"Bulon kesmesi (düzlem başına, M{d:0} 8.8)", mxRb, rnv, "kN", kRb));
            s.Kontroller.Add(new Kontrol("Bulon çekmesi (enine kuvvet)", mxTb, rnt, "kN", kTb));
            s.Kontroller.Add(new Kontrol("Bulon çekme + kesme (ÇYTHYE 13.3.7)", mxEt, 1, "", kEt));
            s.Kontroller.Add(new Kontrol($"Ezilme – limonluk kirişi gövdesi (t = {tw1:0})", mxRb, phi * 2.4 * d * tw1 * fu / 1e3, "kN", kRb));
            s.Kontroller.Add(new Kontrol($"Ezilme – kesme laması (t = {tf:0})", mxRb, phi * 2.4 * d * tf * fu / 1e3, "kN", kRb));
            double lc = e2 - d0 / 2;
            s.Kontroller.Add(new Kontrol($"Kenar yırtılması (e2 = {e2:0})", mxRb, phi * 1.2 * lc * Math.Min(tf, tw1) * fu / 1e3, "kN", kRb));
            s.Kontroller.Add(new Kontrol($"Lama gerilmesi kolon yüzünde (e = {eB:0})", mxFin, 1, "", kF));
            s.Kontroller.Add(new Kontrol("Lama düzlem dışı eğilmesi", mxOp, 1, "", kO));
            s.Kontroller.Add(new Kontrol($"Lama – kolon köşe kaynağı (2 yan, a = {aW:0.#})", mxWeld, 1, "", kW));
            s.Kontroller.Add(new Kontrol("Kolon yüzü (EN 1993-1-8 Tb. 7.13)", mxYuz, 1, "", kY));
            s.Kontroller.Add(new Kontrol("Lama kalınlığı tf ≤ t0·fu0/fyp", tf, Math.Max(tfMax, 1), "mm", "—"));
            if (n > 1) s.Kontroller.Add(new Kontrol("Bulon aralığı 3d ≤ p", 3 * d, p, "mm", "—"));
            // lamalar kolon yüzünün düz kısmına sığmalı: b1 + 2·tf + 2 dış kaynak (a·√2) ≤ b0 − 4·t0 (köşe yarıçapları)
            s.Kontroller.Add(new Kontrol("Lamalar kolon yüzüne sığar: b1 + 2·tf + 2·√2·a ≤ b0 − 4·t0", L.B + 2 * tf + 2 * Math.Sqrt(2) * aW, Math.Max(b0 - 4 * t0, 1), "mm", "—"));
            s.D["d"] = d; s.D["n"] = n; s.D["p"] = p; s.D["e1"] = e1; s.D["e2"] = e2; s.D["tf"] = tf; s.D["hf"] = hf; s.D["lf"] = lf; s.D["e"] = eB; s.D["a"] = aW; s.D["N1Rd"] = n1Rd; s.D["MipRd"] = mipRd;
            s.Notlar.Add($"Birleşim mafsallıdır; kolon {kb.K.Ad} kesilmez. Kolon yüzüne atölyede limonluk kirişinin iki yanını saran 2 × PL {lf:0}×{hf:0}×{tf:0} kesme laması iki yandan köşe kaynaklıdır (a = {aW:0.#}). "
                + $"Limonluk kirişi {L.Ad} lamaların arasına girer (kolon yüzüyle 10 mm boşluk); {n} adet M{d:0} 8.8 bulon lamalardan ve limonluk kirişinin iki gövdesinden geçer (bulon ekseni kolon yüzünden {eB:0} mm, aralık {p:0} mm). "
                + "Eğilme momenti aktarılmaz (modelde uç mafsalı); kesme, eksenel kuvvet ve burulma (lamalarda zıt yönlü düşey kuvvet çifti T/s) aktarılır.");
            return s;
        }
    }
}
