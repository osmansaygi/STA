using System.Globalization;
using CelikCati;

namespace CelikPlatform
{
    /// <summary>Yük kombinasyonu (ÇYTHYE 2016 5.3.1 YDKT / TS 498): G, Q, eşdeğer deprem Ex / Ey ve kalabalığın yatay salınım yükü Hx / Hy.</summary>
    public sealed record Kombinasyon(string Ad, double G, double Q, double Ex = 0, double Ey = 0, double Hx = 0, double Hy = 0)
    {
        public double[] Kat => new[] { G, Q, Ex, Ey, Hx, Hy };
        public string Metin
        {
            get
            {
                var tr = CultureInfo.GetCultureInfo("tr-TR");
                var p = new List<string>();
                void E(double k, string s) { if (k != 0) p.Add((p.Count > 0 ? (k < 0 ? "− " : "+ ") : (k < 0 ? "−" : "")) + (Math.Abs(k) == 1 ? "" : Math.Abs(k).ToString("0.0#", tr)) + s); }
                E(G, "G"); E(Q, "Q"); E(Ex, "Ex"); E(Ey, "Ey"); E(Hx, "Hx"); E(Hy, "Hy");
                return string.Join(" ", p);
            }
        }
    }

    /// <summary>Kolon ayağı tepkisi (kN, kN·m): yük durumlarına göre ve en elverişsiz tasarım değerleri.</summary>
    public sealed class Tepki
    {
        public Dugum D; public Blok B;
        public double[][] R = new double[6][];
        public double NMax, NMin, VMax, MMax, NServis;
    }

    public sealed class BlokCozum
    {
        public Blok B; public Cozucu C;
        public double[][] U = new double[6][];
        public double[][] R = new double[6][];
        public Dictionary<Eleman, double[][]> F = new();
        public List<(double F, double DuseyPay)> Modlar = new();
        public double KolonK = 1;
    }

    public sealed class PlatformHesap
    {
        public PlatformModel M { get; private set; }
        public readonly PlatformGirdi G; public readonly Altlik A;
        public readonly List<Kombinasyon> Dayanim = new(), Servis = new();
        public readonly Dictionary<Blok, BlokCozum> Cozum = new();
        public readonly List<Tepki> Tepkiler = new();
        public readonly List<ElemanSonuc> Tumu = new();
        public ElemanSonuc Levha, Ayak, Kaynak, Stabilite, Titresim;
        public readonly List<(Blok B, ElemanSonuc Tali, ElemanSonuc Ana, ElemanSonuc Kolon, ElemanSonuc Capraz)> BlokSonuc = new();
        public AnkrajDuzeni Duzen = new();
        public double FrekansDusey = double.NaN, FrekansYanal = double.NaN, SehimMax; public string SehimYeri = "";
        public double KaynakKolon, KaynakKiris, KaynakTali, KaynakCapraz;
        /// <summary>Eleman türüne göre uç kaynağı kontrolü.</summary>
        public readonly Dictionary<ElemanTuru, Kontrol> KaynakTur = new();
        public double HesapSuresi;
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);
        /// <summary>Kirişin sığabileceği en büyük yükseklik (mm): en alçak kademede zemin ile kaplama altı arası.</summary>
        public double KirisYuksekligiSiniri => M.Bloklar.Min(b => b.Kademeler.Min(q => q.ZUst - q.Ist.Select(i => b.Ist[i].Zemin).DefaultIfEmpty(b.ZeminEnAlcak).Max())) * 1000;
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
        private readonly bool _modlar;

        public PlatformHesap(Altlik a, PlatformGirdi g, bool modlar = true)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            A = a; G = g; _modlar = modlar;
            double cs = Math.Max(0, g.DepremKatsayisi);
            Dayanim.Add(new("Y1", 1.4, 0));
            Dayanim.Add(new("Y2", 1.2, 1.6));
            if (g.KalabalikYatayYuzde > 0)
            {
                Dayanim.Add(new("Y3", 1.2, 1.6, Hx: 1.6)); Dayanim.Add(new("Y4", 1.2, 1.6, Hx: -1.6));
                Dayanim.Add(new("Y5", 1.2, 1.6, Hy: 1.6)); Dayanim.Add(new("Y6", 1.2, 1.6, Hy: -1.6));
            }
            if (cs > 0)
            {
                Dayanim.Add(new("Y7", 1.2, 1.0, Ex: 1)); Dayanim.Add(new("Y8", 1.2, 1.0, Ex: -1));
                Dayanim.Add(new("Y9", 1.2, 1.0, Ey: 1)); Dayanim.Add(new("Y10", 1.2, 1.0, Ey: -1));
                Dayanim.Add(new("Y11", 0.9, 0, Ex: 1)); Dayanim.Add(new("Y12", 0.9, 0, Ex: -1));
                Dayanim.Add(new("Y13", 0.9, 0, Ey: 1)); Dayanim.Add(new("Y14", 0.9, 0, Ey: -1));
            }
            Servis.Add(new("S1", 1, 1)); Servis.Add(new("S2", 0, 1));

            // kenar aksları taban levhası plan sınırını aşmayacak kadar içeride: levha boyutu ankraj tasarımından sonra kesinleşir (en çok 2 tur)
            var kolon = Kesit.Bul(g.KolonProfil) ?? throw new InvalidOperationException("Kolon kesiti bulunamadı: " + g.KolonProfil);
            double lb = g.AnkrajOto ? SxOto(kolon, 12) + 2 * AnkrajDuzeni.KenarPayi(12) : Math.Max(g.LevhaB, g.LevhaL), lt = g.AnkrajOto ? 10 : g.LevhaT;
            for (int tur = 0; tur < 2; tur++)
            {
                M = new PlatformModel(a, g, lb, lt);
                Cozum.Clear(); Tepkiler.Clear();
                foreach (var b in M.Bloklar) Coz(b);
                AyakTasarla();
                double yeni = Math.Max(Duzen.B, Duzen.L);
                if (Math.Abs(yeni - lb) < 1 && Math.Abs(Duzen.T - lt) < 0.5) break;
                lb = yeni; lt = Duzen.T;
            }
            LevhaKontrol();
            Tumu.Add(Levha);
            foreach (var b in M.Bloklar)
            {
                var t = UyeKontrol(b, ElemanTuru.Tali, "tali kirişler"); var an = UyeKontrol(b, ElemanTuru.Ana, "ana kirişler");
                var k = UyeKontrol(b, ElemanTuru.Kolon, "kolonlar"); var c = UyeKontrol(b, ElemanTuru.Capraz, "çaprazlar");
                BlokSonuc.Add((b, t, an, k, c));
                foreach (var s in new[] { t, an, k, c }) if (s != null) Tumu.Add(s);
            }
            Tumu.Add(Ayak);
            KaynakKontrol(); Tumu.Add(Kaynak);
            StabiliteKontrol(); Tumu.Add(Stabilite);
            TitresimKontrol(); if (Titresim != null) Tumu.Add(Titresim);
            HesapSuresi = sw.Elapsed.TotalMilliseconds;
        }

        // ------------------------------------------------------------------ çözüm
        private void Coz(Blok b)
        {
            int n = b.Dugumler.Count * 6;
            var tutulu = new bool[n];
            foreach (var d in b.Dugumler.Where(d => d.Mesnet))
                for (int r = 0; r < (G.KolonAyagiAnkastre ? 6 : 3); r++) tutulu[d.No * 6 + r] = true;
            var c = new Cozucu(b.Dugumler.Count, tutulu, b.Elemanlar.Select(e => { e.C.I = e.I.No; e.C.J = e.J.No; return e.C; }).ToList());
            var bc = new BlokCozum { B = b, C = c };
            double cs = Math.Max(0, G.DepremKatsayisi), ky = Math.Max(0, G.KalabalikYatayYuzde) / 100;
            var f = new double[6][]; for (int i = 0; i < 6; i++) f[i] = new double[n];
            for (int i = 0; i < b.Dugumler.Count; i++)
            {
                double gz = b.FG1[i * 6 + 2] + b.FG2[i * 6 + 2], qz = b.FQ[i * 6 + 2];
                f[0][i * 6 + 2] = gz; f[1][i * 6 + 2] = qz;
                double w = -(gz + 0.6 * qz);
                f[2][i * 6] = cs * w; f[3][i * 6 + 1] = cs * w;
                f[4][i * 6] = -ky * qz; f[5][i * 6 + 1] = -ky * qz;
            }
            for (int i = 0; i < 6; i++) { bc.U[i] = c.Coz(f[i]); bc.R[i] = c.Tepki(bc.U[i], f[i]); }
            foreach (var e in b.Elemanlar)
            {
                var fe = new double[6][]; for (int i = 0; i < 6; i++) fe[i] = e.C.UcKuvvet(bc.U[i]);
                bc.F[e] = fe;
            }
            bool capX = b.Paneller.Any(p => p.Yon == 'X' && p.Tip != CaprazTipi.Yok), capY = b.Paneller.Any(p => p.Yon == 'Y' && p.Tip != CaprazTipi.Yok);
            bc.KolonK = capX && capY ? 1.0 : G.KolonAyagiAnkastre ? 1.2 : 2.0;
            Cozum[b] = bc;
            foreach (var d in b.Dugumler.Where(d => d.Mesnet))
            {
                var t = new Tepki { D = d, B = b, NMin = double.MaxValue, NMax = double.MinValue };
                for (int i = 0; i < 6; i++) t.R[i] = Enumerable.Range(0, 6).Select(q => bc.R[i][d.No * 6 + q]).ToArray();
                foreach (var k in Dayanim)
                {
                    var (nn, v, m) = AyakKuvveti(t, k);
                    t.NMax = Math.Max(t.NMax, nn); t.NMin = Math.Min(t.NMin, nn); t.VMax = Math.Max(t.VMax, v); t.MMax = Math.Max(t.MMax, m);
                }
                t.NServis = t.R[0][2] + t.R[1][2];
                Tepkiler.Add(t);
            }
        }

        public double[] Kuvvet(Eleman e, Kombinasyon k)
        {
            var fe = Cozum[e.U.B].F[e]; var kat = k.Kat; var f = new double[12];
            for (int c = 0; c < 6; c++) { double a = kat[c]; if (a == 0) continue; var fc = fe[c]; for (int q = 0; q < 12; q++) f[q] += a * fc[q]; }
            return f;
        }

        public double U(Blok b, Dugum d, int yon, Kombinasyon k)
        {
            var u = Cozum[b].U; var kat = k.Kat; int i = d.No * 6 + yon; double s = 0;
            for (int c = 0; c < 6; c++) s += kat[c] * u[c][i];
            return s;
        }

        /// <summary>Kolon ayağı kuvveti: N basınç (+) / çekme (−), bileşke kesme, bileşke moment.</summary>
        public static (double N, double V, double M) AyakKuvveti(Tepki t, Kombinasyon k)
        {
            var kat = k.Kat; var r = new double[6];
            for (int c = 0; c < 6; c++) for (int q = 0; q < 6; q++) r[q] += kat[c] * t.R[c][q];
            return (r[2], Math.Sqrt(r[0] * r[0] + r[1] * r[1]), Math.Sqrt(r[3] * r[3] + r[4] * r[4]));
        }

        /// <summary>Uç iç kuvvetleri (mutlak değer; N çekme +): N, Vz (düşey / güçlü), Vy, T, My (güçlü eksen), Mz.</summary>
        public static (double N, double Vz, double Vy, double T, double My, double Mz) Uc(double[] f, bool j)
        {
            int o = j ? 6 : 0;
            return (j ? f[6] : -f[0], Math.Abs(f[o + 2]), Math.Abs(f[o + 1]), Math.Abs(f[o + 3]), Math.Abs(f[o + 4]), Math.Abs(f[o + 5]));
        }

        // ------------------------------------------------------------------ döşeme levhası
        private void LevhaKontrol()
        {
            var tas = M.Katmanlar.Where(k => k.Tasiyici).ToList();
            double qEn = M.Bloklar.Max(b => b.Q), g = M.KaplamaYuk + Math.Max(0, G.IlaveSabitYuk);
            // gerçek en büyük tali aralığı
            double s = 0;
            foreach (var b in M.Bloklar) foreach (var km in b.Kademeler) { var t = km.Tali.OrderBy(q => q.X).ToList(); for (int i = 0; i + 1 < t.Count; i++) s = Math.Max(s, t[i + 1].X - t[i].X); }
            var r = LevhaHesap.Kontrol(M.Katmanlar, s, g, qEn);
            Levha = new ElemanSonuc { Ad = "Döşeme levhası (tali kirişler arasında)", Kesit = string.Join(" + ", tas.Select(k => k.Ad)) };
            Levha.Kontroller.Add(new Kontrol($"Eğilme gerilmesi σ ≤ kmod·fm/γM ({r.Katman})", r.Sigma, r.Fd, "N/mm²", "Y2"));
            Levha.Kontroller.Add(new Kontrol("Sehim (G+Q) δ ≤ s/300", r.Sehim, r.SehimSinir, "mm", "S1"));
            Levha.D["s"] = s * 1000; Levha.D["g"] = g; Levha.D["q"] = qEn; Levha.D["M"] = r.M; Levha.D["sig"] = r.Sigma; Levha.D["fd"] = r.Fd;
        }

        // ------------------------------------------------------------------ çubuk elemanlar
        public string Yer(Uye u)
        {
            var b = u.B;
            return u.Tur switch
            {
                ElemanTuru.Kolon => $"{u.Poz}, {b.Ist[u.Ist].Ad}/{b.Hat[u.Hat].Ad} aksı",
                ElemanTuru.Ana => u.Enine ? $"{u.Poz}, {b.Ist[u.Ist].Ad} aksı, {b.Hat[u.Hat].Ad}–{b.Hat[u.Hat + 1].Ad} arası" : $"{u.Poz}, {b.Hat[u.Hat].Ad} aksı, {b.Ist[u.Ist].Ad} aksından sonra",
                ElemanTuru.Tali => $"{u.Poz}, {KotYazi(M.Kot(b.Kademeler[u.Kad].K.Z))} kademesi, {b.Hat[u.Hat].Ad}–{b.Hat[u.Hat + 1].Ad}",
                _ => $"{u.Poz}, {(u.Panel.Yon == 'X' ? $"{b.Hat[u.Hat].Ad} aksı {b.Ist[u.Ist].Ad} sonrası" : $"{b.Ist[u.Ist].Ad} aksı {b.Hat[u.Hat].Ad}–{b.Hat[u.Hat + 1].Ad}")}",
            };
        }
        public static string KotYazi(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", CultureInfo.InvariantCulture);

        private ElemanSonuc UyeKontrol(Blok b, ElemanTuru tur, string ad)
        {
            var uyeler = b.Uyeler.Where(u => u.Tur == tur).ToList();
            if (uyeler.Count == 0) return null;
            var bc = Cozum[b];
            var s = new ElemanSonuc { Ad = $"{b.Ad} {ad}", Kesit = string.Join(" / ", uyeler.Select(u => u.K.Ad).Distinct()), Anahtar = tur.ToString() };
            double oEt = -1, oVz = -1, oVy = -1, oT = -1, oBir = -1, oNar = 0, oS1 = -1, oS2 = -1;
            Kontrol kEt = null, kVz = null, kVy = null, kT = null, kBir = null, kS1 = null, kS2 = null; Uye uEt = null, uNar = null;
            var kdler = new Dictionary<Kesit, KesitDayanim>();
            foreach (var u in uyeler)
            {
                if (!kdler.TryGetValue(u.K, out var kd)) kdler[u.K] = kd = new KesitDayanim(u.K, M.Celik);
                double kl = (tur == ElemanTuru.Kolon ? bc.KolonK : 1.0) * u.L * 1000;
                var (pn, fcr, klr) = kd.Basinc(kl, kl);
                double pmx = KesitDayanim.PhiB * kd.Mnx / 1e6, pmy = KesitDayanim.PhiB * kd.Mny / 1e6, ppc = KesitDayanim.PhiC * pn / 1e3, ppt = KesitDayanim.PhiT * kd.Cekme / 1e3;
                double pvz = KesitDayanim.PhiV * kd.Vnx / 1e3, pvy = KesitDayanim.PhiV * kd.Vny / 1e3, ptn = KesitDayanim.PhiT * kd.Tn / 1e6;
                if (klr > oNar) { oNar = klr; uNar = u; }
                foreach (var e in u.E)
                    foreach (var k in Dayanim)
                    {
                        var f = Kuvvet(e, k);
                        foreach (bool j in new[] { false, true })
                        {
                            var q = Uc(f, j);
                            double pc = q.N < 0 ? ppc : ppt, pr = Math.Abs(q.N) / pc, mx = q.My / pmx, my = q.Mz / pmy;
                            double et = pr >= 0.2 ? pr + 8.0 / 9 * (mx + my) : pr / 2 + mx + my;
                            if (et > oEt)
                            {
                                oEt = et; uEt = u; kEt = new Kontrol((tur is ElemanTuru.Kolon or ElemanTuru.Capraz ? "Eksenel kuvvet + eğilme etkileşimi" : "Eğilme + eksenel kuvvet etkileşimi") + " (ÇYTHYE 11.1)", et, 1, "", k.Ad);
                                s.D["N"] = q.N; s.D["Mx"] = q.My; s.D["My"] = q.Mz; s.D["phiMnx"] = pmx; s.D["phiMny"] = pmy; s.D["phiPn"] = pc; s.D["KL"] = kl; s.D["KLr"] = klr; s.D["Fcr"] = fcr; s.D["etTip"] = pr >= 0.2 ? 1 : 2; s.D["L"] = u.L;
                            }
                            if (q.Vz / pvz > oVz) { oVz = q.Vz / pvz; kVz = new Kontrol(tur == ElemanTuru.Kolon ? "Kesme (x) Vu ≤ φVn" : "Kesme (düşey) Vu ≤ φVn", q.Vz, pvz, "kN", k.Ad); }
                            if (q.Vy / pvy > oVy) { oVy = q.Vy / pvy; kVy = new Kontrol(tur == ElemanTuru.Kolon ? "Kesme (y) Vu ≤ φVn" : "Kesme (yatay) Vu ≤ φVn", q.Vy, pvy, "kN", k.Ad); }
                            if (q.T / ptn > oT) { oT = q.T / ptn; kT = new Kontrol("Burulma Tu ≤ φTn", q.T, ptn, "kN·m", k.Ad); }
                            if (q.T > 0.2 * ptn)
                            {
                                double bir = pr + mx + my + Math.Pow(q.Vz / pvz + q.Vy / pvy + q.T / ptn, 2);
                                if (bir > oBir) { oBir = bir; kBir = new Kontrol("Burulmalı birleşik etki (ÇYTHYE 11.3)", bir, 1, "", k.Ad); }
                            }
                        }
                    }
                if (tur is ElemanTuru.Ana or ElemanTuru.Tali && u.D.Count > 2)
                {
                    // göreli sehim: uçları birleştiren doğruya göre
                    double Gorel(Kombinasyon k)
                    {
                        double ua = U(b, u.D[0], 2, k), ub = U(b, u.D[^1], 2, k), en = 0, l = (u.D[^1].P - u.D[0].P).Boy;
                        for (int i = 1; i + 1 < u.D.Count; i++)
                        {
                            double t = (u.D[i].P - u.D[0].P).Boy / l;
                            en = Math.Max(en, Math.Abs(U(b, u.D[i], 2, k) - (ua + (ub - ua) * t)));
                        }
                        return en * 1000;
                    }
                    double d1 = Gorel(Servis[0]), d2 = Gorel(Servis[1]), l1 = u.L * 1000 / G.SehimOrani, l2 = u.L * 1000 / 360;
                    if (d1 / l1 > oS1) { oS1 = d1 / l1; kS1 = new Kontrol($"Sehim (G+Q) δ ≤ L/{G.SehimOrani:0}", d1, l1, "mm", "S1"); s.D["Lsehim"] = u.L; }
                    if (d2 / l2 > oS2) { oS2 = d2 / l2; kS2 = new Kontrol("Sehim (Q) δ ≤ L/360", d2, l2, "mm", "S2"); }
                    if (d1 > SehimMax) { SehimMax = d1; SehimYeri = $"{b.Ad} {Yer(u)}"; }
                }
            }
            s.Kontroller.Add(kEt); s.Kontroller.Add(kVz); s.Kontroller.Add(kVy);
            if (tur != ElemanTuru.Capraz) s.Kontroller.Add(kT);
            if (kBir != null) s.Kontroller.Add(kBir);
            s.Kontroller.Add(new Kontrol("Narinlik KL/r ≤ 200", oNar, 200, "", "—"));
            if (kS1 != null) { s.Kontroller.Add(kS1); s.Kontroller.Add(kS2); }
            if (tur is ElemanTuru.Ana or ElemanTuru.Tali)
            {
                // kiriş, en alçak kademede zemin ile kaplama altı arasına sığmalı (çelik kesit çizgisinin dışına çıkmaz)
                var km = b.Kademeler.OrderBy(q => q.ZUst - q.Ist.Select(i => b.Ist[i].Zemin).DefaultIfEmpty(b.ZeminEnAlcak).Max()).First();
                double bosluk = (km.ZUst - km.Ist.Select(i => b.Ist[i].Zemin).DefaultIfEmpty(b.ZeminEnAlcak).Max()) * 1000, hk = uyeler.Max(u => u.K.H);
                s.Kontroller.Add(new Kontrol("Kiriş yüksekliği H ≤ en alçak kademede zemin – kaplama altı", hk, bosluk, "mm", "—",
                    hk <= bosluk + 1e-6 ? null : $"{KotYazi(M.Kot(km.K.Z))} kotlu kademede zemin ile kaplama altı arası {bosluk.ToString("0", Tr)} mm; kiriş sığmıyor (daha alçak kiriş kesiti ya da ince kaplama seçin)."));
            }
            if (uEt != null) s.Notlar.Add("Belirleyici eleman: " + Yer(uEt));
            if (tur == ElemanTuru.Kolon) { s.D["K"] = bc.KolonK; s.Notlar.Add(bc.KolonK == 1.0 ? "Her iki doğrultuda çapraz bulunduğundan kolon burkulma boyu katsayısı K = 1,0 alınmıştır." : $"Çaprazsız (ötelenmesi önlenmemiş) doğrultu bulunduğundan kolon burkulma boyu katsayısı K = {bc.KolonK.ToString("0.0", Tr)} alınmıştır ({(G.KolonAyagiAnkastre ? "ankastre" : "mafsallı")} kolon ayağı)."); }
            s.D["adet"] = uyeler.Count;
            return s;
        }

        // ------------------------------------------------------------------ kolon ayağı: levha + ankraj + döşeme
        public static double SxOto(Kesit profil, double d) => Math.Ceiling(Math.Max(6 * d, Math.Min(profil.B, profil.H) + 2 * d + 30) / 10) * 10;
        /// <summary>Gömme derinliği döşeme kalınlığına göre: kalınlığın %70'i (10 mm'ye yuvarlanır), arkada en az 2·d0 beton, en çok 250 mm, en az max(60; 4d).</summary>
        public static double HefSec(double ha, double d, bool genis = false) =>
            Math.Max(Math.Max(60, 4 * d), Math.Min(genis ? 20 * d : 250, Math.Floor(Math.Min(0.7 * ha, ha - 2 * (d + 2)) / 10) * 10));
        public static double MaxA(double t1, double t2) => Math.Max(2.5, Math.Floor(1.4 * Math.Min(t1, t2)) / 2);

        private List<AnkrajDuzeni> Adaylar(Kesit profil, double ha)
        {
            var r = new List<AnkrajDuzeni>();
            double minB = Math.Max(profil.B, profil.H) + 40;
            foreach (double d in new[] { 12.0, 16, 20 })
            {
                double e = AnkrajDuzeni.KenarPayi(d), sx = SxOto(profil, d);
                foreach (int ny in new[] { 2, 3 })
                    foreach (double sy in new[] { sx, 100.0, 120, 150, 180 }.Distinct())
                        foreach (double t in new[] { 8.0, 10, 12, 15, 20 })
                        {
                            if (sy < 6 * d) continue;
                            if (ny == 2 && Math.Abs(sy - sx) > 0.1) continue;              // 4 ankrajda kare düzen
                            double hef = G.Hef > 0 ? G.Hef : HefSec(ha, d);
                            var a = new AnkrajDuzeni { D = d, Nx = 2, Ny = ny, Sx = sx, Sy = sy, Hef = hef, T = t };
                            a.B = Math.Max(sx + 2 * e, minB); a.L = Math.Max((ny - 1) * sy + 2 * e, minB);
                            a.Maliyet = a.Adet * (1.0 + 0.012 * hef * d / 12) + a.B * a.L * t * 7.85e-6;
                            r.Add(a);
                        }
            }
            return r.OrderBy(a => a.Maliyet).ToList();
        }

        private void AyakTasarla()
        {
            double ha = M.DosemeKalinligi;
            var kuvvet = new List<(string K, double N, double V, double M)>();
            foreach (var t in Tepkiler) foreach (var k in Dayanim) { var (n, v, m) = AyakKuvveti(t, k); kuvvet.Add((k.Ad, n, v, m)); }
            // aynı kombinasyonda zarf dışında kalanlar elenir (hız): her kombinasyonda en büyük N, en küçük N, en büyük V, en büyük M
            var zarf = kuvvet.GroupBy(q => q.K).SelectMany(grp => new[] { grp.MaxBy(q => q.N), grp.MinBy(q => q.N), grp.MaxBy(q => q.V), grp.MaxBy(q => q.M), grp.MaxBy(q => q.V - q.N * 0.3) }).Distinct().ToList();
            string ad = "Kolon ayağı (taban levhası + kimyasal ankraj)";
            if (!G.AnkrajOto)
            {
                double d = G.AnkrajCapi, e = AnkrajDuzeni.KenarPayi(d); int ny = Math.Max(2, G.AnkrajAdet / 2);
                var dz = new AnkrajDuzeni { D = d, Nx = 2, Ny = ny, B = G.LevhaB, L = G.LevhaL, T = G.LevhaT, Sx = Math.Max(G.LevhaB - 2 * e, 10), Sy = Math.Max((G.LevhaL - 2 * e) / (ny - 1), 10), Hef = G.Hef > 0 ? G.Hef : HefSec(ha, d) };
                Duzen = dz; Ayak = Ankraj(ad, zarf, M.Kolon, dz, ha);
                if (!Ayak.Yeterli)
                {
                    var oneri = Adaylar(M.Kolon, ha).FirstOrDefault(c => Ankraj(ad, zarf, M.Kolon, c, ha).Yeterli);
                    Ayak.Notlar.Add(oneri != null ? $"Öneri: {oneri.Tanim} yeterlidir (\"Otomatik seç\" ile program seçer)." : "Öneri: hiçbir standart düzen yetmiyor; kolon aralığını küçültün ya da çapraz yerleşimini değiştirin.");
                }
            }
            else
            {
                AnkrajDuzeni secim = null; ElemanSonuc sonuc = null;
                foreach (var c in Adaylar(M.Kolon, ha))
                {
                    var r = Ankraj(ad, zarf, M.Kolon, c, ha);
                    if (r.Yeterli) { secim = c; sonuc = r; break; }
                    if (sonuc == null || r.Oran < sonuc.Oran) { secim = c; sonuc = r; }
                }
                Duzen = secim; Ayak = sonuc;
                if (!Ayak.Yeterli) Ayak.Notlar.Add("Öneri: standart levha / ankraj düzenlerinin hiçbiri yetmiyor; kolon aralığını küçültün, çapraz yerleşimini değiştirin ya da döşeme kalınlığını kontrol edin.");
            }
            Ayak.Anahtar = "Ayak";
            // döşemede zımbalama (TS 500 8.3.1): en büyük kolon yükü, levha çevresinden d/2 uzakta
            double fck = Fck, dd = Math.Max(ha - 25, 40), up = 2 * (Duzen.B + dd) + 2 * (Duzen.L + dd), fctd = 0.35 * Math.Sqrt(fck) / 1.5;
            var enB = Tepkiler.OrderByDescending(t => t.NMax).First();
            Ayak.Kontroller.Add(new Kontrol("Döşemede zımbalama Vpd ≤ Vpr = fctd·up·d (TS 500 8.3.1)", Math.Max(0, enB.NMax), fctd * up * dd / 1e3, "kN", "—"));
            Ayak.D["Vpd"] = enB.NMax; Ayak.D["up"] = up; Ayak.D["dz"] = dd; Ayak.D["fctd"] = fctd;
            Ayak.D["Nmax"] = Tepkiler.Max(t => t.NMax); Ayak.D["Nmin"] = Tepkiler.Min(t => t.NMin); Ayak.D["Vmax"] = Tepkiler.Max(t => t.VMax); Ayak.D["Mmax"] = Tepkiler.Max(t => t.MMax);
        }

        public double Fck => double.TryParse((G.Beton ?? "C25").TrimStart('C', 'c').Split('/')[0], out var fv) ? fv : 25;
        public double Fub => G.AnkrajSinifi switch { "4.6" => 400, "8.8" => 800, "10.9" => 1000, _ => 500 };

        /// <summary>
        /// Levha + 2 × Ny ankraj (döşemede, kenardan uzak). Ankraj çeliği ÇYTHYE 13.3; beton ACI 318-19 Bölüm 17 (çatlamış beton):
        /// koni kopması, kimyasal ankrajda aderans, kaldıraçlı kopma, çekme–kesme etkileşimi. N basınç (+) / çekme (−), V, M (kN, kN·m). ha: döşeme kalınlığı (mm).
        /// </summary>
        private ElemanSonuc Ankraj(string ad, List<(string K, double N, double V, double M)> kuvvet, Kesit p, AnkrajDuzeni dz, double ha)
        {
            var a = new ElemanSonuc { Ad = ad, Kesit = dz.Tanim };
            double d = dz.D, ab = Math.PI * d * d / 4, fub = Fub;
            double fnt = 0.75 * fub, fnv = 0.45 * fub, phiB = 0.75;
            double sx = dz.Sx, sy = dz.Sy, hef = dz.Hef, tp = dz.T; int nx = dz.Nx, ny = dz.Ny, nA = dz.Adet;
            double fck = Fck, tau = KimyasalHarclar.Bul(G.KimyasalHarc).Tau;
            const double phiN = 0.65, phiV = 0.70, kc = 7;                                             // sonradan takılan ankraj, çatlamış beton
            // --- çekme: beton koni kopması (17.6.2), kenar etkisi yok
            double c15 = 1.5 * hef;
            double nb = kc * Math.Sqrt(fck) * Math.Pow(hef, 1.5);                                   // N
            double anco = 9 * hef * hef;
            double ancT = (2 * c15 + Math.Min(sx, 3 * hef)) * (2 * c15 + (ny - 1) * Math.Min(sy, 3 * hef));
            double anc2 = (2 * c15 + Math.Min(sx, 3 * hef)) * (2 * c15);                             // tek sıra (momentte çekilen sıra)
            double ncbT = ancT / anco * nb / 1e3, ncb2 = anc2 / anco * nb / 1e3;                     // kN
            // --- çekme: aderans (17.6.5)
            double cNa = 10 * d * Math.Sqrt(Math.Max(tau * 2, 6.9) / 7.6);
            double nba = tau * Math.PI * d * hef;                                                  // N
            double anao = 4 * cNa * cNa;
            double nagT = Math.Min((2 * cNa + Math.Min(sx, 2 * cNa)) * (2 * cNa + (ny - 1) * Math.Min(sy, 2 * cNa)) / anao, nA) * nba / 1e3;
            double nag2 = Math.Min((2 * cNa + Math.Min(sx, 2 * cNa)) * (2 * cNa) / anao, nx) * nba / 1e3;
            // --- kesme: kaldıraçlı kopma (17.7.3)
            double vcp = (hef >= 65 ? 2 : 1) * Math.Min(ncbT, nagT);

            double zS = (ny - 1) * sy / 1000, zC = sx / 1000, fp = 0.65 * 0.85 * fck, e = Math.Max((sx - Math.Min(p.B, p.H)) / 2, 0);
            double bMin = Math.Min(dz.B, dz.L), bMax = Math.Max(dz.B, dz.L);
            double phiMpl = 0.9 * M.Celik.Fy * bMin * tp * tp / 4 / 1e6, mBas = Math.Max(Math.Max((bMax - 0.95 * p.H) / 2, (bMin - 0.95 * p.B) / 2), 0);
            double tMax = 0, vMax = 0, oranBK = 0, oKoni = 0, oAder = 0, oEtk = 0, plMax = 0, basMax = 0, levBas = 0, vTop = 0;
            string kT = "—", kV = "—", kC = "—", kG = "—", kA = "—", kE = "—", kP = "—", kBas = "—";
            double phiRnt = phiB * fnt * ab / 1e3, phiRnv = phiB * fnv * ab / 1e3;
            foreach (var (k, n, v, m) in kuvvet)
            {
                // momentten en çok çekilen ankrajın çekmesi: yön belirsiz → elverişsiz olan kol
                double tM = m / Math.Min(zS * nx, zC * ny); int nCek = zS * nx <= zC * ny ? nx : ny;
                double t = Math.Max(0, tM - n / nA);                                               // ankraj başına çekme (n < 0 çekme)
                double vb1 = v / nA;
                if (t > tMax) { tMax = t; kT = k; }
                if (vb1 > vMax) { vMax = vb1; kV = k; vTop = v; }
                double frv = vb1 * 1e3 / ab, fntP = Math.Min(1.3 * fnt - fnt / (phiB * fnv) * frv, fnt);
                double o = t <= 1e-9 ? 0 : fntP > 0 ? t / (phiB * fntP * ab / 1e3) : 9.99;
                if (o > oranBK) { oranBK = o; kC = k; }
                bool hepsi = n < 0 && tM <= -n / nA;                                               // tüm ankrajlar çekmede
                double grup = hepsi ? nA * t : nCek * t;
                double capKoni = phiN * (hepsi ? ncbT : ncb2), capAder = phiN * (hepsi ? nagT : nag2);
                double ok = grup / capKoni, oa = grup / capAder;
                if (ok > oKoni) { oKoni = ok; kG = k; a.D["Ngrup"] = grup; a.D["phiNcbg"] = capKoni; }
                if (oa > oAder) { oAder = oa; kA = k; a.D["phiNag"] = capAder; }
                // beton çekme – kesme etkileşimi (17.8): her biri > 0,2 ise N/φNn + V/φVn ≤ 1,2
                double on = Math.Max(ok, oa), ov = v / (phiV * vcp);
                double et = on <= 0.2 || ov <= 0.2 ? Math.Max(on, ov) : (on + ov) / 1.2;
                if (et > oEtk) { oEtk = et; kE = k; }
                double mpl = 2 * e * t / 1000;
                if (mpl > plMax) { plMax = mpl; kP = k; }
                double sig = Math.Max(0, n) * 1e3 / (dz.B * dz.L) + 6 * m * 1e6 / (bMax * bMin * bMin);
                if (sig > basMax) { basMax = sig; kBas = k; }
                levBas = Math.Max(levBas, sig * mBas * mBas / 2);
            }
            a.D["Ab"] = ab; a.D["Fnt"] = fnt; a.D["Fnv"] = fnv; a.D["Nb"] = nb / 1e3; a.D["Ncb4"] = ncbT; a.D["Ncb2"] = ncb2; a.D["fck"] = fck; a.D["kc"] = kc; a.D["hef"] = hef; a.D["tau"] = tau;
            a.D["ANc"] = ancT; a.D["ANco"] = anco; a.D["cNa"] = cNa; a.D["Nba"] = nba / 1e3; a.D["Nag4"] = nagT; a.D["Vcp"] = vcp; a.D["ha"] = ha;
            a.D["T"] = tMax; a.D["Vb"] = vMax; a.D["V"] = vTop; a.D["sig"] = basMax; a.D["e"] = e; a.D["m"] = mBas;
            a.D["TcapGrup"] = Math.Min(phiN * Math.Min(ncbT, nagT), nA * phiRnt);
            a.D["VcapGrup"] = Math.Min(phiV * vcp, nA * phiRnv);
            a.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme T ≤ φFnt·Ab", tMax, phiRnt, "kN", kT));
            a.Kontroller.Add(new Kontrol("Ankraj çeliği – kesme V ≤ φFnv·Ab", vMax, phiRnv, "kN", kV));
            a.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme + kesme (ÇYTHYE 13.3.7)", oranBK, 1, "", kC));
            a.Kontroller.Add(new Kontrol("Beton koni kopması N ≤ φNcbg (ACI 17.6.2)", oKoni, 1, "", kG));
            a.Kontroller.Add(new Kontrol("Aderans (yapışma) N ≤ φNag (ACI 17.6.5)", oAder, 1, "", kA));
            a.Kontroller.Add(new Kontrol("Beton kaldıraçlı kopma V ≤ φVcpg (ACI 17.7.3)", vTop, phiV * vcp, "kN", kV));
            a.Kontroller.Add(new Kontrol("Beton çekme + kesme etkileşimi (ACI 17.8)", oEtk, 1, "", kE));
            a.Kontroller.Add(new Kontrol("Levha eğilmesi (ankraj çekmesi)", plMax, phiMpl, "kN·m", kP));
            a.Kontroller.Add(new Kontrol("Beton ezilmesi σ ≤ φc·0,85·fck", basMax, fp, "N/mm²", kBas));
            a.Kontroller.Add(new Kontrol("Levha eğilmesi (beton basıncı)", levBas, 0.9 * M.Celik.Fy * tp * tp / 4, "N·mm/mm", kBas));
            a.Kontroller.Add(new Kontrol("Gömme derinliği hef ≥ max(60; 4d)", Math.Max(60, 4 * d), hef, "mm", "—"));
            a.Kontroller.Add(new Kontrol("Levha kenar uzaklığı e ≥ 1,2·d0", 1.2 * (d + 2), Math.Min(dz.KenarX, dz.KenarY), "mm", "—"));
            a.Kontroller.Add(new Kontrol("Ankraj aralığı s ≥ 6d", 6 * d, Math.Min(sx, sy), "mm", "—"));
            a.Kontroller.Add(new Kontrol("Levha boyutu ≥ kolon + 40 mm", Math.Max(p.B, p.H) + 40, bMin, "mm", "—"));
            a.Kontroller.Add(new Kontrol("Döşeme kalınlığı ha ≥ hef + 2·d0 (≥ 100)", Math.Max(hef + 2 * (d + 2), 100), ha, "mm", "—"));
            return a;
        }

        // ------------------------------------------------------------------ kaynak
        private void KaynakKontrol()
        {
            var w = Kaynak = new ElemanSonuc { Ad = "Kaynaklar (çevre köşe kaynağı)", Anahtar = "Kaynak" };
            double fw = 0.75 * 0.6 * 420, aMin = double.MaxValue, aMax = 0;
            KaynakKolon = MaxA(M.Kolon.Tw, Duzen.T);
            KaynakKiris = MaxA(M.Ana.Tw, M.Kolon.Tw); KaynakTali = MaxA(M.Tali.Tw, M.Ana.Tw); KaynakCapraz = MaxA(M.Capraz.Tw, M.Kolon.Tw);
            foreach (var (tur, ad) in new[] { (ElemanTuru.Kolon, "Kolon – taban levhası"), (ElemanTuru.Ana, "Ana kiriş – kolon"), (ElemanTuru.Tali, "Tali kiriş – ana kiriş"), (ElemanTuru.Capraz, "Çapraz uçları") })
            {
                double fr = -1, aYer = 0; string kk = "—"; Uye yer = null;
                foreach (var u in M.TumUyeler.Where(u => u.Tur == tur))
                {
                    var k = u.K;
                    double karsi = tur switch { ElemanTuru.Kolon => Duzen.T, ElemanTuru.Ana => M.Kolon.Tw, ElemanTuru.Tali => M.Ana.Tw, _ => M.Kolon.Tw };
                    double aw = MaxA(k.Tw, karsi), lw = 2 * (k.H + k.B), swx = k.H * k.B + k.H * k.H / 3, swy = k.H * k.B + k.B * k.B / 3;
                    aMin = Math.Min(aMin, aw); aMax = Math.Max(aMax, aw);
                    foreach (var (e, j) in tur == ElemanTuru.Kolon ? new[] { (u.E[0], false) } : new[] { (u.E[0], false), (u.E[^1], true) })
                        foreach (var kb in Dayanim)
                        {
                            var q = Uc(Kuvvet(e, kb), j);
                            double sig = Math.Abs(q.N) * 1e3 / (aw * lw) + q.My * 1e6 / (aw * swx) + q.Mz * 1e6 / (aw * swy);
                            double tau = Math.Sqrt(q.Vz * q.Vz + q.Vy * q.Vy) * 1e3 / (aw * lw) + q.T * 1e6 / (2 * aw * (k.H - k.Tw) * (k.B - k.Tw));
                            double r = Math.Sqrt(sig * sig + tau * tau);
                            if (r > fr) { fr = r; kk = kb.Ad; yer = u; aYer = aw; }
                        }
                }
                if (fr >= 0)
                {
                    var kn = new Kontrol($"{ad} (a = {aYer.ToString("0.#", Tr)} mm)", fr, fw, "N/mm²", kk);
                    w.Kontroller.Add(kn); KaynakTur[tur] = kn;
                    if (!kn.Yeterli) w.Notlar.Add($"Öneri – {ad.ToLower(Tr)} ({yer.B.Ad} {Yer(yer)}): en büyük köşe kaynağı a = {aYer.ToString("0.#", Tr)} mm (0,7·t) yetmiyor; daha kalın cidarlı profil seçin ya da bu uçta tam nüfuziyetli küt kaynak kullanın.");
                }
            }
            if (aMax == 0) aMin = 0;
            w.D["fw"] = fw; w.D["a"] = aMax; w.D["amin"] = aMin;
            w.Kesit = aMin == aMax ? $"a = {aMax.ToString("0.#", Tr)} mm (0,7·t)" : $"a = {aMin.ToString("0.#", Tr)}–{aMax.ToString("0.#", Tr)} mm (0,7·t)";
        }

        // ------------------------------------------------------------------ genel stabilite (devrilme, kayma)
        private void StabiliteKontrol()
        {
            var s = Stabilite = new ElemanSonuc { Ad = "Genel stabilite (devrilme ve kayma)", Kesit = "her parça ayrı", Anahtar = "Stabilite" };
            double cs = Math.Max(0, G.DepremKatsayisi), ky = Math.Max(0, G.KalabalikYatayYuzde) / 100;
            double tKap = Ayak.D.TryGetValue("TcapGrup", out var tk) ? tk : 0, vKap = Ayak.D.TryGetValue("VcapGrup", out var vk) ? vk : 0;
            foreach (var b in M.Bloklar)
            {
                double wg = 0, wq = 0, mgz = 0, mqz = 0, mgx = 0, mgy = 0;
                foreach (var d in b.Dugumler)
                {
                    double g = -(b.FG1[d.No * 6 + 2] + b.FG2[d.No * 6 + 2]), q = -b.FQ[d.No * 6 + 2];
                    wg += g; wq += q; mgz += g * (d.P.Z - b.ZeminEnAlcak); mqz += q * (d.P.Z - b.ZeminEnAlcak); mgx += g * d.P.X; mgy += g * d.P.Y;
                }
                if (wg <= 0) continue;
                // iki yatay etki: deprem cs·(G + 0,6Q) ve kalabalık salınımı ky·Q — elverişsiz olanı
                double hE = cs * (wg + 0.6 * wq), mE = cs * (mgz + 0.6 * mqz), hK = ky * wq, mK = ky * mqz;
                double hYuk = Math.Max(hE, hK), mdev = Math.Max(mE, mK);
                var mesnet = b.Dugumler.Where(d => d.Mesnet).ToList();
                double enKotu0 = double.MaxValue, enKotuA = double.MaxValue, mkarA = 0; string yon = "";
                foreach (var (ad, dx, dy) in new[] { ("+x", 1.0, 0.0), ("−x", -1.0, 0.0), ("+y", 0.0, 1.0), ("−y", 0.0, -1.0) })
                {
                    double uc = mesnet.Max(d => d.P.X * dx + d.P.Y * dy), kol = uc - (mgx / wg * dx + mgy / wg * dy);
                    double m0 = 0.9 * wg * kol, mA = m0 + mesnet.Sum(d => tKap * (uc - (d.P.X * dx + d.P.Y * dy)));
                    if (mdev > 0 && mA / mdev < enKotuA) { enKotuA = mA / mdev; enKotu0 = m0 / mdev; mkarA = mA; yon = ad; }
                }
                s.D[b.Ad + ".W"] = wg; s.D[b.Ad + ".Wq"] = wq; s.D[b.Ad + ".H"] = hYuk; s.D[b.Ad + ".Mdev"] = mdev; s.D[b.Ad + ".FS0"] = mdev > 0 ? enKotu0 : 99; s.D[b.Ad + ".FSA"] = mdev > 0 ? enKotuA : 99;
                if (mdev > 0)
                    s.Kontroller.Add(new Kontrol($"{b.Ad} devrilme ({yon}): 1,5·Mdev ≤ Mkar", 1.5 * mdev, mkarA, "kN·m", hE >= hK ? "0,9G + E" : "0,9G + Hkalabalık",
                        enKotu0 >= 1.5 ? null : $"{b.Ad} parçası yalnız kendi ağırlığıyla devrilmeye karşı güvenli değildir; devrilme ankrajlarla karşılanmaktadır."));
                if (hYuk > 0) s.Kontroller.Add(new Kontrol($"{b.Ad} kayma: 1,5·H ≤ ΣφVn (ankrajlar)", 1.5 * hYuk, vKap * mesnet.Count, "kN", hE >= hK ? "E" : "Hkalabalık"));
            }
            s.D["cs"] = cs; s.D["ky"] = ky;
            if (s.Kontroller.Count == 0) s.Kontroller.Add(new Kontrol("Yatay yük tanımlanmadı", 0, 1, "", "—"));
        }

        // ------------------------------------------------------------------ titreşim
        private void TitresimKontrol()
        {
            if (!_modlar) return;
            var s = Titresim = new ElemanSonuc { Ad = "Titreşim (kalabalık etkisi)", Kesit = "doğal frekanslar", Anahtar = "Titresim" };
            foreach (var b in M.Bloklar)
            {
                var bc = Cozum[b]; int n = b.Dugumler.Count * 6;
                var kutle = new double[n];
                for (int i = 0; i < b.Dugumler.Count; i++)
                {
                    double m = -(b.FG1[i * 6 + 2] + b.FG2[i * 6 + 2] + 0.3 * b.FQ[i * 6 + 2]) / 9.81;
                    kutle[i * 6] = kutle[i * 6 + 1] = kutle[i * 6 + 2] = Math.Max(m, 1e-9);
                }
                foreach (var (f, mod) in bc.C.Modlar(kutle, 8, 30, 1e-5))
                {
                    double dz = 0, tum = 0;
                    for (int i = 0; i < b.Dugumler.Count; i++) { double m = kutle[i * 6]; dz += m * mod[i * 6 + 2] * mod[i * 6 + 2]; tum += m * (mod[i * 6] * mod[i * 6] + mod[i * 6 + 1] * mod[i * 6 + 1] + mod[i * 6 + 2] * mod[i * 6 + 2]); }
                    bc.Modlar.Add((f, tum > 0 ? dz / tum : 0));
                }
                var dus = bc.Modlar.Where(q => q.DuseyPay >= 0.5).Select(q => q.F).DefaultIfEmpty(double.NaN).First();
                var yan = bc.Modlar.Where(q => q.DuseyPay < 0.5).Select(q => q.F).DefaultIfEmpty(double.NaN).First();
                // ilk modlarda bulunmayan tür, hesaplanan en yüksek moddan da yüksektir
                double enYuksek = bc.Modlar.Max(q => q.F);
                if (double.IsNaN(dus)) dus = enYuksek; if (double.IsNaN(yan)) yan = enYuksek;
                s.D[b.Ad + ".fd"] = dus; s.D[b.Ad + ".fy"] = yan;
                if (double.IsNaN(FrekansDusey) || dus < FrekansDusey) FrekansDusey = dus;
                if (double.IsNaN(FrekansYanal) || yan < FrekansYanal) FrekansYanal = yan;
                s.Kontroller.Add(new Kontrol($"{b.Ad} düşey doğal frekans f ≥ {G.DuseyFrekansSiniri.ToString("0.#", Tr)} Hz", G.DuseyFrekansSiniri, dus, "Hz", "G + 0,3Q"));
                s.Kontroller.Add(new Kontrol($"{b.Ad} yatay doğal frekans f ≥ {G.YatayFrekansSiniri.ToString("0.#", Tr)} Hz", G.YatayFrekansSiniri, yan, "Hz", "G + 0,3Q"));
            }
            if (s.Kontroller.Any(k => !k.Yeterli && k.Ad.Contains("yatay"))) s.Notlar.Add("Öneri: yatay doğal frekansı artırmak için önizlemede ilgili parçaya her iki doğrultuda çapraz ekleyin (özellikle yüksek akslarda).");
            if (s.Kontroller.Any(k => !k.Yeterli && k.Ad.Contains("düşey"))) s.Notlar.Add("Öneri: düşey doğal frekansı artırmak için tali / ana kiriş kesitini büyütün ya da enine kolon aralığını küçültün.");
        }

        // ------------------------------------------------------------------ kesit önerisi
        private static IEnumerable<Kesit> AdayKesitler(ElemanTuru tur) => tur switch
        {
            ElemanTuru.Kolon => Kesit.Kutular.Where(k => k.H == k.B && k.H >= 60 && k.H <= 150 && k.Tw >= 3 && k.Tw <= 6),   // kaynaklı imalat: et kalınlığı en az 3 mm
            ElemanTuru.Capraz => Kesit.Kutular.Where(k => k.H == k.B && k.H >= 40 && k.H <= 100 && k.Tw >= 3 && k.Tw <= 5),
            _ => Kesit.Kutular.Where(k => k.H >= 50 && k.H <= 160 && k.B >= 40 && k.Tw >= 3 && k.Tw <= 6),
        };

        private static string Profil(PlatformGirdi g, ElemanTuru t) => t switch { ElemanTuru.Kolon => g.KolonProfil, ElemanTuru.Ana => g.AnaProfil, ElemanTuru.Tali => g.TaliProfil, _ => g.CaprazProfil };
        private static void ProfilAta(PlatformGirdi g, ElemanTuru t, string ad) { switch (t) { case ElemanTuru.Kolon: g.KolonProfil = ad; break; case ElemanTuru.Ana: g.AnaProfil = ad; break; case ElemanTuru.Tali: g.TaliProfil = ad; break; default: g.CaprazProfil = ad; break; } }
        private bool TurYeterli(ElemanTuru t) => Tumu.Where(e => e.Anahtar == t.ToString()).All(e => e.Yeterli) && (!KaynakTur.TryGetValue(t, out var kn) || kn.Yeterli);
        private static string TurAdi(ElemanTuru t) => t switch { ElemanTuru.Kolon => "Kolon", ElemanTuru.Ana => "Ana kiriş", ElemanTuru.Tali => "Tali kiriş", _ => "Çapraz" };

        /// <summary>Her eleman grubu için tüm kontrolleri sağlayan en hafif kutu kesiti arar (ağırlığa göre ikili arama; gruplar sırayla, iki tur).</summary>
        public static PlatformGirdi Oner(Altlik a, PlatformGirdi kaynak, out List<string> degisen)
        {
            var g = kaynak.Kopya(); degisen = new List<string>();
            var turler = new[] { ElemanTuru.Tali, ElemanTuru.Ana, ElemanTuru.Kolon, ElemanTuru.Capraz };
            double hMaks = new PlatformHesap(a, g, false).KirisYuksekligiSiniri;
            for (int tur = 0; tur < 2; tur++)
            {
                bool degisti = false;
                foreach (var t in turler)
                {
                    var aday = AdayKesitler(t).Where(k => t is ElemanTuru.Kolon or ElemanTuru.Capraz || k.H <= hMaks + 1e-6).OrderBy(k => k.G).ThenBy(k => k.H).ToList();
                    if (aday.Count == 0) continue;
                    string onceki = Profil(g, t);
                    bool Gecer(int i) { ProfilAta(g, t, aday[i].Ad); try { return new PlatformHesap(a, g, false).TurYeterli(t); } catch { return false; } }
                    int lo = 0, hi = aday.Count - 1;
                    if (!Gecer(hi)) { ProfilAta(g, t, onceki); continue; }
                    while (lo < hi) { int mid = (lo + hi) / 2; if (Gecer(mid)) hi = mid; else lo = mid + 1; }
                    // ikili arama ağırlık sırasında tekdüze olmayabilir: bulunan kesitin altındaki birkaç adayı da dene
                    int en = hi; for (int i = Math.Max(0, hi - 6); i < hi; i++) if (Gecer(i)) { en = i; break; }
                    ProfilAta(g, t, aday[en].Ad);
                    if (aday[en].Ad != onceki) degisti = true;
                }
                if (!degisti) break;
            }
            foreach (var t in turler) if (Profil(g, t) != Profil(kaynak, t)) degisen.Add($"{TurAdi(t)}: {Profil(kaynak, t)} → {Profil(g, t)}");
            return g;
        }

        /// <summary>
        /// Yetersiz kalan kısımları giderir (yeterli kesitler küçültülmez): yetmeyen grup → aynı türde bir üst yeterli kesit (birleşim kaynağı dahil; gruplar birbirini
        /// etkilediği için en çok üç tur); elle levha / ankraj yetmiyorsa otomatik; yatay frekans düşükse çapraz düzeni.
        /// </summary>
        public static PlatformGirdi YetersizleriCoz(Altlik a, PlatformGirdi kaynak, out List<string> degisen)
        {
            var g = kaynak.Kopya(); degisen = new List<string>();
            var h = new PlatformHesap(a, g, false);
            if (!h.Ayak.Yeterli && !g.AnkrajOto) { g.AnkrajOto = true; degisen.Add("Kolon ayağı levhası / ankrajı: girilen düzen yetmediği için otomatik seçime alındı."); h = new PlatformHesap(a, g, false); }
            var turler = new[] { ElemanTuru.Tali, ElemanTuru.Ana, ElemanTuru.Kolon, ElemanTuru.Capraz };
            var cozulemeyen = new HashSet<ElemanTuru>();
            for (int tur = 0; tur < 3; tur++)
            {
                bool degisti = false;
                foreach (var t in turler)
                {
                    if (h.TurYeterli(t)) { cozulemeyen.Remove(t); continue; }
                    var mevcut = Kesit.Bul(Profil(g, t)); string onceki = mevcut.Ad; bool oldu = false;
                    foreach (var k in AdayKesitler(t).Where(k => k.G > mevcut.G).OrderBy(k => k.G))
                    {
                        ProfilAta(g, t, k.Ad);
                        try { h = new PlatformHesap(a, g, false); } catch { continue; }
                        if (h.TurYeterli(t)) { oldu = true; break; }
                    }
                    if (oldu) { degisti = true; cozulemeyen.Remove(t); }
                    else { ProfilAta(g, t, onceki); h = new PlatformHesap(a, g, false); cozulemeyen.Add(t); }
                }
                if (!degisti) break;
            }
            // kiriş / çapraz uç kaynağı kolon cidarına bağlı: yetmiyorsa daha kalın cidarlı kolon
            if (turler.Any(t => t != ElemanTuru.Kolon && h.KaynakTur.TryGetValue(t, out var kn) && !kn.Yeterli))
            {
                var mevcut = Kesit.Bul(g.KolonProfil); string onceki = mevcut.Ad; bool oldu = false;
                foreach (var k in AdayKesitler(ElemanTuru.Kolon).Where(k => k.Tw > mevcut.Tw && k.H >= mevcut.H).OrderBy(k => k.G))
                {
                    g.KolonProfil = k.Ad;
                    try { h = new PlatformHesap(a, g, false); } catch { continue; }
                    if (turler.All(t => h.TurYeterli(t))) { oldu = true; break; }
                }
                if (oldu) cozulemeyen.Clear(); else { g.KolonProfil = onceki; h = new PlatformHesap(a, g, false); }
            }
            foreach (var t in turler)
            {
                if (Profil(g, t) != Profil(kaynak, t)) degisen.Add($"{TurAdi(t)}: {Profil(kaynak, t)} → {Profil(g, t)}");
                if (!h.TurYeterli(t)) degisen.Add($"{TurAdi(t)}: listedeki kesitlerle yeterli çözüm bulunamadı; kolon aralığını küçültün ya da çapraz ekleyin.");
            }
            var son = new PlatformHesap(a, g, true);
            if (son.Titresim != null && !son.Titresim.Yeterli)
            {
                if (son.Titresim.Kontroller.Any(k => !k.Yeterli && k.Ad.Contains("yatay")) && g.CaprazDuzeni == 2)
                {
                    g.CaprazDuzeni = 0;
                    if (new PlatformHesap(a, g, true).Titresim.Yeterli) degisen.Add("Çapraz düzeni: yok → otomatik (yatay doğal frekans için)."); else { g.CaprazDuzeni = 2; degisen.Add("Bilgi: yatay doğal frekans sınırın altında; çapraz ekleyin."); }
                }
                else degisen.Add("Bilgi: doğal frekans sınırın altında (" + string.Join("; ", son.Titresim.Kontroller.Where(k => !k.Yeterli).Select(k => $"{k.Ad.Split(" f ≥")[0]} {k.Kapasite.ToString("0.0", Tr)} Hz")) + "); çapraz ekleyin ya da kesitleri büyütün.");
            }
            return g;
        }
    }
}
