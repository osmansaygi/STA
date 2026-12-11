using CelikCati;

namespace CelikMarkiz
{
    /// <summary>İnceleme sonrası eklenen kontroller: açık kesit çarpılma burulması, aşık bağlantısı, yatay çapraz, mesnet yan levhaları (kayar mesnet), gergi titreşimi.</summary>
    public sealed partial class MarkizHesap
    {
        // ------------------------------------------------------------------ açık kesitli kirişte çarpılma burulması (AISC H3.3, DG9)
        /// <summary>
        /// Çatal mesnetli, düzgün yayılı burulma momenti t (kN·m/m) altında I kesit: θ'' en büyük açıklık ortasında; bimoment B = E·Cw·θ''.
        /// DG9 durum 3 (pinned–pinned, distributed torque): θ''(L/2) = t/(G·J) · (1 − 1/cosh(L/2a)), a = √(E·Cw/(G·J)).
        /// </summary>
        public (double Sigma, double B, double A, double T) CarpilmaGerilmesi(int k)
        {
            var kp = M.KP[k]; if (kp == null || kp.KapaliKesit || kp.Cw <= 0) return (0, 0, 0, 0);
            double E = Celik.E, Gm = 77000, L = M.Geo.L * 1000, a = Math.Sqrt(E * kp.Cw / (Gm * kp.J));
            double tMax = 0;
            foreach (var kb in Dayanim)
                foreach (var d in M.Dugumler.Where(d => d.Kiris == k && (d.Ix == 0 || d.Ix == M.KirisX[k].Count - 1)))
                    tMax = Math.Max(tMax, Math.Abs(R[kb][d.No * 6 + 3]));
            double t = 2 * tMax * 1e6 / L;                                                 // N·mm/mm (iki mesnet burulma tepkisinden eşdeğer yayılı)
            double th2 = t / (Gm * kp.J) * (1 - 1 / Math.Cosh(L / (2 * a)));
            double B = E * kp.Cw * th2;                                                    // N·mm²
            var asil = kp.Yatay ? kp.Asil : kp;
            double h0 = asil.H - asil.Tf, wn = h0 * asil.B / 4;                            // başlık ucunda normalleştirilmiş çarpılma fonksiyonu
            return (B * wn / kp.Cw, B, a, tMax);
        }

        private void CarpilmaKontrol(ElemanSonuc s, int k)
        {
            var kp = M.KP[k]; if (kp == null || kp.KapaliKesit) return;
            var (sw, B, a, tMax) = CarpilmaGerilmesi(k);
            double fy = M.Celik.Fy, en = 0; string ke = "—";
            foreach (var kb in Dayanim)
                foreach (var e in M.Elemanlar.Where(e => e.Tur == Tur.Baslik && e.Kiris == k))
                    foreach (bool j in new[] { false, true })
                    {
                        var q = Uc(F[kb][e.No], j);
                        double sg = Math.Abs(q.N) * 1e3 / kp.A + q.My * 1e6 / kp.Sx + q.Mz * 1e6 / kp.Sy + sw;
                        if (sg > en) { en = sg; ke = kb.Ad; }
                    }
            s.Kontroller.Add(new Kontrol($"Başlık ucunda normal gerilme σN + σbx + σby + σw ≤ φFy (AISC H3.3; çarpılma σw = {sw:0.0} MPa)", en, 0.9 * fy, "MPa", ke,
                $"Çarpılma burulması (DG9, çatal mesnet, yayılı burulma): a = {a:0} mm, mesnet burulma tepkisi {tMax:0.00} kN·m, bimoment {B / 1e9:0.000} kN·m²; σw = B·Wn/Cw."));
        }

        // ------------------------------------------------------------------ aşık – konsol bağlantısı (aşık altına kaynaklı PL taban + 2 bulon konsol üst başlığına)
        public string AsikBulon => "M12";
        public double AsikTabanT => 10;
        public double AsikTabanB => M.Asik.B + 100;                                               // aşığa dik (y); bulonlar aşık iki yanında
        public double AsikBulonY => M.Asik.B / 2 + 25;                                            // bulon – aşık ekseni (y)
        public double AsikBulonX => Math.Min(G.KonsolB / 2 - 1.5 * (BulonCap(AsikBulon) + 2), Math.Max(G.KonsolTw / 2 + 0.75 * AnkrajVidaDetayi.Somun(BulonCap(AsikBulon)).S + 6, 30));   // gövdeden uzaklık (x)
        private ElemanSonuc AsikBaglanti()
        {
            double d = BulonCap(AsikBulon), ab = Math.PI * d * d / 4, fnt = 0.75 * FubBulon, fnv = 0.45 * FubBulon;
            var s = new ElemanSonuc { Ad = "Aşık – konsol bağlantısı (taban levhası + 2 bulon)", Kesit = $"PL{AsikTabanT:0} taban {AsikTabanB:0}×{G.KonsolB:0}, 2 {AsikBulon} {G.BulonSinifi} (çapraz konumda)", Anahtar = "AsikBag" };
            var dikme = M.Elemanlar.Where(e => e.Tur == Tur.Rijit && e.Alt == "asikmafsal").ToList();
            double tMax = 0, vMax = 0, etk = 0; string kt = "—", kv = "—", ke = "—";
            foreach (var kb in Dayanim)
                foreach (var e in dikme)
                {
                    var f = F[kb][e.No];
                    double n = Eksenel(f), v = Math.Sqrt(f[1] * f[1] + f[2] * f[2]);    // dikme ekseni düşey: N = kalkma (çekme +), v = yatay
                    double tb = Math.Max(0, n) / 2, vb = v / 2;
                    if (tb > tMax) { tMax = tb; kt = kb.Ad; }
                    if (vb > vMax) { vMax = vb; kv = kb.Ad; }
                    double frv = vb * 1e3 / ab, fntP = Math.Min(1.3 * fnt - fnt / (0.75 * fnv) * frv, fnt), o = tb <= 0 ? vb / (0.75 * fnv * ab / 1e3) : tb / (0.75 * Math.Max(fntP, 1) * ab / 1e3);
                    if (o > etk) { etk = o; ke = kb.Ad; }
                }
            double aw = KaynakA(M.Asik.Tw, AsikTabanT);
            s.Kontroller.Add(new Kontrol("Bulon çekmesi (rüzgâr emmesi, kalkma) T ≤ φ·Fnt·Ab", tMax, 0.75 * fnt * ab / 1e3, "kN", kt));
            s.Kontroller.Add(new Kontrol("Bulon kesmesi (yatay) V ≤ φ·Fnv·Ab", vMax, 0.75 * fnv * ab / 1e3, "kN", kv));
            s.Kontroller.Add(new Kontrol("Bulon çekme + kesme etkileşimi (ÇYTHYE 13.3.7)", etk, 1, "", ke));
            s.Kontroller.Add(new Kontrol($"Aşık – taban levhası kaynağı (aşığın iki yanında, 2 × {G.KonsolB:0}, a = {aw:0.#})", Math.Sqrt(Math.Pow(2 * tMax, 2) + vMax * vMax * 4), 0.75 * 0.6 * Fexx * aw * 2 * G.KonsolB / 1e3, "kN", kt));
            double kol = AsikBulonY - M.Asik.B / 2, bef = Math.Min(G.KonsolB, 2 * kol + BulonCap(AsikBulon) * 2);
            s.Kontroller.Add(new Kontrol($"Taban levhası eğilmesi (kalkma, bulon – aşık cidarı kolu {kol:0} mm, etkin genişlik {bef:0} mm)", tMax * kol / 1e3, 0.9 * M.Celik.Fy * bef * AsikTabanT * AsikTabanT / 4 / 1e6, "kN·m", kt));
            s.Kontroller.Add(new Kontrol("Bulon – levha kenarı ≥ 1,5·d0 ve bulon gövdeden uzak (somun payı)", Math.Max(1.5 * (BulonCap(AsikBulon) + 2) / (AsikTabanB / 2 - AsikBulonY), (G.KonsolTw / 2 + 0.5 * AnkrajVidaDetayi.Somun(BulonCap(AsikBulon)).S + 3) / AsikBulonX), 1, "", "—"));
            s.D["aw"] = aw;
            s.Notlar.Add("Aşık konsola mafsallı bağlanır (konsola burulma aktarmaz); aşık konsollar üzerinde süreklidir, ekler konsol üstünde tam nüfuziyetli küt kaynakla yapılır.");
            return s;
        }

        // ------------------------------------------------------------------ yatay çapraz (yalnız çekme çubuğu)
        private ElemanSonuc CaprazKontrol()
        {
            var cl = M.Elemanlar.Where(e => e.Tur == Tur.Capraz).ToList();
            double d = M.CaprazCap, ag = Math.PI * d * d / 4, fy = M.Celik.Fy, fu = M.Celik.Fu, n = 0; string kn = "—";
            foreach (var kb in Dayanim) foreach (var e in cl) { double v = Eksenel(F[kb][e.No]); if (v > n) { n = v; kn = kb.Ad; } }
            var s = new ElemanSonuc { Ad = "Yatay çapraz (aşık düzleminde, yalnız çekme)", Kesit = $"Ø{d:0} çubuk, M{d:0} dişli uçlar + gergi tandeli, {cl.Count} adet", Anahtar = "Capraz" };
            s.Kontroller.Add(new Kontrol("Çekme – brüt kesitte akma Nu ≤ 0,90·Fy·Ag", n, 0.9 * fy * ag / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Çekme – dişli kısım Nu ≤ 0,75·(0,75·Fu)·Ab", n, 0.75 * 0.75 * fu * ag / 1e3, "kN", kn));
            double aK = KaynakA(10, G.KonsolTf);
            s.Kontroller.Add(new Kontrol($"Çapraz bağlantı kulağı PL10 × 60 – konsol üst başlığı kaynağı (2 × 80, a = {aK:0.#})", n, 0.75 * 0.6 * Fexx * aK * 160 / 1e3, "kN", kn));
            s.Notlar.Add("Çaprazlar uç bölmelerde X biçimindedir; basınca geçen çubuk modelden çıkarılarak çözülmüştür. Aşıklar konsolları bu bölmelere bağlar; x yönü deprem ve rüzgâr alt kirişe aktarılır.");
            return s;
        }

        // ------------------------------------------------------------------ gergi titreşimi (girdap kopması, TS EN 1991-1-4 Ek E)
        private void GergiTitresim(ElemanSonuc s)
        {
            if (G.Gergi != GergiTuru.Boru) return;
            var b = M.GergiBoru; double L = M.Gergiler[0].E.L, m = b.G, EI = Celik.E * b.I * 1e-6;   // kg/m, N·m²
            double f1 = Math.PI / (2 * L * L) * Math.Sqrt(EI / m);                                   // eğilme 1. modu (çekme rijitleşmesi ihmal — tutucu)
            double D = b.D / 1000, St = 0.18, vcr = f1 * D / St, vm = M.EnM?.Vm ?? 25;
            double ds = 0.012, Sc = 2 * ds * m / (1.25 * D * D), K = 0.13, Kw = 0.6, clat = 0.7;
            double y = D / (St * St) / Sc * K * Kw * clat;                                       // m (E.1.5.2)
            double dsig = 2 * Celik.E * (D * 1000 / 2) * Math.PI * Math.PI * (y * 1000) / Math.Pow(L * 1000, 2);   // açıklık ortasında gerilme aralığı (MPa)
            // çevrim sayısı (E.1.5.2.6): N = 2·T·n·ε0·(vkr/v0)²·exp(−(vkr/v0)²), T = 50 yıl, ε0 = 0,3, v0 = 0,2·vm
            double v0 = 0.2 * vm, r = vcr / v0, N = 2 * 50 * 3.156e7 * f1 * 0.3 * r * r * Math.Exp(-r * r);
            // ayrıntı: boru gövdesi (boyuna dikişli boru, sınıf 140; mafsallı uçlarda kapak kaynağında eğilme yoktur), γMf = 1,15
            double dc = 140, dD = 0.737 * dc, dL = 0.549 * dD;
            double dR = N <= 5e6 ? dc * Math.Pow(2e6 / Math.Max(N, 1), 1.0 / 3) : N <= 1e8 ? dD * Math.Pow(5e6 / N, 1.0 / 5) : dL;
            bool gerekmez = vcr > 1.25 * vm;
            s.Kontroller.Add(new Kontrol($"Girdap titreşimi (TS EN 1991-1-4 Ek E): Δσ ≤ ΔσR(N)/γMf (f1 = {f1:0.0} Hz, vkr = {vcr:0.0} m/s, genlik {y * 1000:0.0} mm, N = {N:0.0e0})", gerekmez ? 0 : dsig, dR / 1.15, "MPa", "—",
                gerekmez ? "vkr > 1,25·vm: girdap titreşimi kontrolü gerekmez." : "Genlik E.1.5.2 ile (δs = 0,012, K = 0,13, Kw = 0,6, clat = 0,7); boru gövdesi sınıf 140 (TS EN 1993-1-9), γMf = 1,15. Pimli uçlarda eğilme momenti sıfır olduğundan kapak kaynağı belirleyici değildir."));
        }

        // ------------------------------------------------------------------ mesnet: kolona ankrajlı levha + iki yan levha (kanat) + bulon; sağ uçta x yönünde uzun delik (kayar)
        /// <summary>Kapak levhasında çatal levhaları ile boru cidarı arasındaki eğilme kolu ×2 (mm).</summary>
        public double KapakKol => Math.Max(0, M.GergiBoru.D - (G.KulakT + 2 * PimBosluk + G.CatalT));
        public bool YanLevhali(int k) => !M.Orme;
        public double YanLevhaT => G.MesnetYanT > 0 ? G.MesnetYanT : 12;
        public double MesnetBulonD => BulonCap(G.MesnetBulon);
        /// <summary>Yan levha başına bulon sütunu (x yönünde) ve sırası (düşey). Gövde yatay HE'de gövde ortada olduğundan bulonlar gövdenin üstünde ve altında iki sıra × iki sütun.</summary>
        public int MesnetSutun(int k) => 1;
        public int MesnetSira(int k) => M.KP[k] != null && M.KP[k].Yatay ? 2 : M.KirisH(k) * 1000 >= 280 ? 3 : 2;
        public int MesnetBulonN(int k) => MesnetSutun(k) * MesnetSira(k);
        public double MesnetBosluk => 20;                                                        // kiriş ucu – mesnet levhası
        public double MesnetKenar => 45;                                                         // bulon – kiriş ucu / levha kenarı
        public double MesnetSutunAra => 70;
        public double YanLevhaBoyK(int k) => MesnetBosluk + MesnetKenar + (MesnetSutun(k) - 1) * MesnetSutunAra + MesnetKenar + Kayma / 2;
        public double YanLevhaBoy => Math.Max(YanLevhaBoyK(0), YanLevhaBoyK(1));
        public double MesnetEx => MesnetBosluk + MesnetKenar + (Math.Max(MesnetSutun(0), MesnetSutun(1)) - 1) * MesnetSutunAra / 2;   // bulon grubu ağırlık merkezi – levha yüzü
        public double MesnetPz(int k) { var kp = M.KP[k]; int n = MesnetSira(k); return n > 1 ? Math.Floor((kp.H - 2 * MesnetKenar) / (n - 1) / 5) * 5 : 0; }
        public double Kayma => Math.Ceiling(1.2e-5 * 40 * M.Geo.L * 1000 + 6);                  // ΔT = ±40 °C → toplam hareket + montaj payı (mm)

        private ElemanSonuc MesnetBaglanti(int k)
        {
            var kp = M.KP[k]; double d = MesnetBulonD, d0 = d + 2, ab = Math.PI * d * d / 4, fnt = 0.75 * FubBulon, fnv = 0.45 * FubBulon, t = YanLevhaT, fu = M.Celik.Fu, fy = M.Celik.Fy;
            int nb = MesnetBulonN(k), ns = MesnetSira(k); double hb = kp.H, pz = MesnetPz(k), bw = kp.B, lf = YanLevhaBoyK(k), ex = MesnetEx;
            var kuv = MesnetKuvvetleri(Dayanim, kb => R[kb]).Where(q => q.Ad.StartsWith(k == 0 ? "Alt" : "Üst")).ToList();
            var s = new ElemanSonuc { Ad = $"{(k == 0 ? "Alt" : "Üst")} kiriş – mesnet bağlantısı (iki yan levha + bulon; sol sabit, sağ kayar)", Kesit = $"2 × PL{t:0}×{lf:0}×{hb:0}, 2 × {nb} M{d:0} {G.BulonSinifi}; sağ uçta {d0:0}×{d0 + Kayma:0} uzun delik", Anahtar = k == 0 ? "MesnetBagAlt" : "MesnetBagUst" };
            double vMax = 0, tMax = 0, et = 0, fw = 0, mo = 0; string kv = "—", kt = "—", ke = "—", kw = "—", km = "—";
            double tPk = kp.Yatay ? kp.Tf : kp.Tw, aw = KaynakA(t, 15);
            bool cift = !kp.Yatay && !kp.Kapali;                                                     // HE gövde düşey: levhalar gövdenin iki yanında, bulon çift tesirli
            foreach (var q in kuv)
            {
                // levha başına düşey kuvvet: Vz/2 + burulma çifti (levhalar arası kol = kiriş genişliği); Vy: bir levhada temas, diğerinde bulon çekmesi
                double vFin = Math.Abs(q.Vz) / 2 + (cift ? 0 : Math.Abs(q.Mx) / (bw / 1000)), vb = (cift ? Math.Abs(q.Vz) / 2 : vFin) / nb, tb = cift ? 0 : Math.Abs(q.Vy) / nb;
                if (vb > vMax) { vMax = vb; kv = q.Komb; }
                if (tb > tMax) { tMax = tb; kt = q.Komb; }
                double frv = vb * 1e3 / ab, fntP = Math.Min(1.3 * fnt - fnt / (0.75 * fnv) * frv, fnt), o = tb <= 0 ? vb / (0.75 * fnv * ab / 1e3) : tb / (0.75 * Math.Max(fntP, 1) * ab / 1e3);
                if (o > et) { et = o; ke = q.Komb; }
                // yan levha – mesnet levhası kaynağı (levhanın iki yüzünde, boy hb): düzlem içi V + V·ex, düzlem dışı Vy·ex
                double lw = hb, f1 = vFin * 1e3 / (2 * lw), f2 = 6 * vFin * 1e3 * ex / (2 * lw * lw) + Math.Abs(q.Vy) * 1e3 * ex / ((t + 0.7 * aw) * lw) + Math.Abs(q.Vy) * 1e3 / (2 * lw);
                double fr = Math.Sqrt(f1 * f1 + f2 * f2);
                if (fr > fw) { fw = fr; kw = q.Komb; }
                double md = Math.Abs(q.Vy) * ex / 1000; if (md > mo) { mo = md; km = q.Komb; }
            }
            double kap = (cift ? 2 : 1) * 0.75 * fnv * ab / 1e3;
            s.Kontroller.Add(new Kontrol($"Bulon kesmesi (düşey yük + burulma){(cift ? ", çift tesirli" : "")} V ≤ φ·Fnv·Ab", vMax, kap, "kN", kv));
            if (!cift)
            {
                s.Kontroller.Add(new Kontrol("Bulon çekmesi (cepheye dik yatay tepki) T ≤ φ·Fnt·Ab", tMax, 0.75 * fnt * ab / 1e3, "kN", kt));
                s.Kontroller.Add(new Kontrol("Bulon çekme + kesme etkileşimi (ÇYTHYE 13.3.7)", et, 1, "", ke));
                s.Kontroller.Add(new Kontrol($"Yan levha düzlem dışı eğilmesi (Vy, kol {ex:0} mm) ≤ φ·Fy·h·t²/4", mo, 0.9 * fy * hb * t * t / 4 / 1e6, "kN·m", km));
            }
            s.Kontroller.Add(new Kontrol($"Uzun delikte ezilme (yük deliğe dik) ≤ φ·2,0·d·t·Fu (t = {Math.Min(cift ? 2 * t : t, tPk):0})", vMax * (cift ? 2 : 1), 0.75 * 2.0 * d * Math.Min(cift ? 2 * t : t, tPk) * fu / 1e3, "kN", kv));
            s.Kontroller.Add(new Kontrol("Yan levha kesme akması / net kesme kopması (iki levha)", vMax * nb * (cift ? 2 : 1), 2 * Math.Min(0.6 * fy * hb * t, 0.75 * 0.6 * fu * (hb - ns * d0) * t) / 1e3, "kN", kv));
            s.Kontroller.Add(new Kontrol($"Yan levha – mesnet levhası kaynağı (iki yüz, a = {aw:0.#}, boy {hb:0}) f ≤ φ·0,6·FEXX·a", fw, 0.75 * 0.6 * Fexx * aw, "N/mm", kw));
            if (ns > 1) s.Kontroller.Add(new Kontrol("Bulon aralığı ≥ 3d", 3 * d, pz, "mm", "—"));
            s.Kontroller.Add(new Kontrol("Bulon – kenar uzaklığı ≥ 1,5·d0", 1.5 * d0, MesnetKenar, "mm", "—"));
            if (kp.Yatay) s.Kontroller.Add(new Kontrol("Bulon gövdeden uzak (gövde + köşe yarıçapı payı)", kp.Tw / 2 + kp.R + 0.75 * AnkrajVidaDetayi.Somun(d).S, pz / 2, "mm", "—"));
            s.Notlar.Add($"Sol uçta yuvarlak delik Ø{d0:0} (x yönünde tutulu); sağ uçta x yönünde {d0:0}×{d0 + Kayma:0} mm uzun delik (ΔT = ±40 °C → ±{1.2e-5 * 40 * M.Geo.L * 1000:0.0} mm + montaj payı): bulonlar elle sıkılır, kontra somunla emniyete alınır, uzun delik üzerine 8 mm pul levhası konur. Sıcaklık genleşmesi böylece kolonlara kuvvet aktarmaz (modeldeki kabul).");
            if (kp.Kapali) s.Notlar.Add("2U kutu kirişte yan levha bulonları tek taraftan sıkılan kör (akma manşonlu) bulonlardır; kutu içine erişim yoktur.");
            s.Notlar.Add($"Bulon grubu ile mesnet levhası arasındaki dış merkezlik ex = {ex:0} mm, ankraj kontrolünde ek moment (V·ex) olarak alınmıştır.");
            s.D["pz"] = pz; s.D["nb"] = nb; s.D["aw"] = aw; s.D["lf"] = lf;
            return s;
        }
    }
}
