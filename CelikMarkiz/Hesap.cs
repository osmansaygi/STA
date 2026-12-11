using System.Globalization;
using CelikCati;

namespace CelikMarkiz
{
    /// <summary>Yük kombinasyonu: yük durumu katsayıları (MarkizModel.DurumAd sırasıyla).</summary>
    public sealed record Komb(string Ad, double[] C, bool Servis = false)
    {
        public string Metin
        {
            get
            {
                var tr = Hesaplar.Tr; var p = new List<string>();
                for (int i = 0; i < C.Length; i++)
                {
                    double k = C[i]; if (Math.Abs(k) < 1e-12) continue;
                    string s = Math.Abs(Math.Abs(k) - 1) < 1e-12 ? "" : Math.Abs(k).ToString("0.0#", tr);
                    p.Add((p.Count == 0 ? (k < 0 ? "−" : "") : (k < 0 ? " − " : " + ")) + s + MarkizModel.DurumAd[i]);
                }
                return string.Concat(p);
            }
        }
    }

    /// <summary>Kolon yüzüne ankrajlı mesnet levhası düzeni (mm): Nc sütun (yatay) × Nr sıra (düşey).</summary>
    public sealed class AnkrajDuzeni
    {
        public double D = 16, Hef = 160, Bp = 500, Hp = 500, T = 15, Sy = 300, Ext = 100; public int Nc = 2, Nr = 2; public double Maliyet;
        /// <summary>Sargı (U) levhası: mesnet levhası kolonun ön ve arka yüzüne dönen iki kanatla kolonu sarar; cepheye dik yatay kuvvet (Vy) beton yüzüne ezilmeyle aktarılır.</summary>
        public bool Sargi; public double SargiB = 150;
        public int Adet => Nc * Nr;
        public static double KenarPayi(double d) => Math.Max(30, Math.Ceiling(1.5 * (d + 2) / 5) * 5);
        public string Tanim => $"PL {Bp:0}×{Hp:0}×{T:0}, {Adet} M{D:0} (hef {Hef:0})" + (Sargi ? $" + sargı kanatları 2 × PL{T:0}×{SargiB:0}×{Hp:0}" : "");
        public IEnumerable<(double Y, double Z)> Konumlar(double hk)
        {
            // y: levha merkezinden yatay; z: levha merkezinden düşey. Sıralar kiriş yüksekliğinin dışında (üst / alt uzantı), 3 sırada ortada ek sıra.
            double e = KenarPayi(D), zz = Hp / 2 - e;
            double s4 = Math.Max(6 * D, 80);
            var zs = Nr == 4 ? new[] { -zz, -zz + s4, zz - s4, zz } : Nr == 3 ? new[] { -zz, 0, zz } : new[] { -zz, zz };
            var ys = Nc == 3 ? new[] { -Sy / 2, 0, Sy / 2 } : new[] { -Sy / 2, Sy / 2 };
            foreach (var z in zs) foreach (var y in ys) yield return (y, z);
        }
    }

    public sealed partial class MarkizHesap
    {
        public readonly Altlik A; public readonly MarkizGirdi G; public readonly MarkizModel M;
        public readonly List<Komb> Dayanim = new(), Servis = new();
        public readonly Dictionary<Komb, double[]> U = new();
        public readonly Dictionary<Komb, double[][]> F = new();
        public readonly Dictionary<Komb, double[]> R = new();
        public readonly Dictionary<Komb, HashSet<int>> GergiDisi = new();   // yalnız çekme çubuğunda basınca geçip modelden çıkarılan gergiler
        public double[][] DurumU, DurumR;                                  // yük durumları (tüm gergiler etkin)
        public List<ElemanSonuc> Tumu { get; } = new();
        public readonly AnkrajDuzeni[] Duzenler = new AnkrajDuzeni[2]; public readonly ElemanSonuc[] Mesnetler = new ElemanSonuc[2];
        /// <summary>Alt kiriş mesnedi (geri uyum); üst kiriş için Duzenler[1] / Mesnetler[1].</summary>
        public AnkrajDuzeni Duzen => Duzenler[0]; public ElemanSonuc Mesnet => Mesnetler[0];
        public double SehimAltZ, SehimUstZ, SehimAltY, SehimUstY, SehimKonsol, SehimAsik, SehimUc; string _ucKomb = "—";
        public double HesapSuresi;
        public List<string> Notlar { get; } = new();
        public double Fck => Hesaplar.BetonFck(G.Beton);
        public double FubAnkraj => Hesaplar.BulonFub(G.AnkrajSinifi);
        public double FubBulon => Hesaplar.BulonFub(G.BulonSinifi);
        public const double Fexx = 420;     // E42 elektrod (çatı / merdiven / platform ile aynı)
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);
        private static readonly CultureInfo Tr = Hesaplar.Tr;

        public MarkizHesap(Altlik a, MarkizGirdi g)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            A = a; G = g; M = new MarkizModel(a, g);
            Kombinasyonlar();
            Coz();
            Kontroller();
            HesapSuresi = sw.Elapsed.TotalMilliseconds;
        }

        // ------------------------------------------------------------------ kombinasyonlar (ÇYTHYE 2016 5.3.1 YDKT; TBDY 2018)
        private void Kombinasyonlar()
        {
            double[] K(double g = 0, double sk = 0, double sb = 0, double wmA = 0, double wmY = 0, double wcB = 0, double wcE = 0, double ex = 0, double ey = 0, double ez = 0) => new[] { g, sk, sb, wmA, wmY, wcB, wcE, ex, ey, ez };
            int n = 0; void D(double[] c) => Dayanim.Add(new Komb("Y" + (++n), c));
            var W = new (double A, double Y, double B, double E)[] { (1, 0, 1, 0), (1, 0, 0, 1), (0, 1, 1, 0), (0, 1, 0, 1) };
            D(K(1.4));
            foreach (var (sk, sb) in new[] { (1.0, 0.0), (0.0, 1.0) })
            {
                D(K(1.2, 1.6 * sk, 1.6 * sb));
                foreach (var w in W) D(K(1.2, 1.6 * sk, 1.6 * sb, 0.8 * w.A, 0.8 * w.Y, 0.8 * w.B, 0.8 * w.E));
                foreach (var w in W) D(K(1.2, 0.5 * sk, 0.5 * sb, 1.6 * w.A, 1.6 * w.Y, 1.6 * w.B, 1.6 * w.E));
            }
            foreach (var w in W) D(K(0.9, 0, 0, 1.6 * w.A, 1.6 * w.Y, 1.6 * w.B, 1.6 * w.E));
            foreach (var (gk, sk) in new[] { (1.2, 0.2), (0.9, 0.0) })
                foreach (var asil in new[] { 0, 1, 2 })
                    foreach (int s1 in new[] { 1, -1 }) foreach (int s2 in new[] { 1, -1 }) foreach (int s3 in new[] { 1, -1 })
                            {
                                double ex = asil == 0 ? s1 : 0.3 * s1, ey = asil == 1 ? s2 : 0.3 * s2, ez = asil == 2 ? s3 : 0.3 * s3;
                                D(K(gk, sk, 0, 0, 0, 0, 0, ex, ey, ez));
                            }
            int s = 0; void Sv(double[] c) => Servis.Add(new Komb("S" + (++s), c, true));
            Sv(K(1, 1)); Sv(K(1, 0, 1)); Sv(K(1, 0, 0, 1)); Sv(K(1, 0, 0, 0, 1)); Sv(K(0, 0, 0, 0, 0, 1)); Sv(K(0, 0, 0, 0, 0, 0, 1));
            Sv(K(1, 1, 0, 0.6)); Sv(K(1, 1, 0, 0, 0.6));   // kar + rüzgâr birlikte (rüzgâr 0,6)
        }

        // ------------------------------------------------------------------ çözüm
        private readonly Dictionary<string, Cozucu> _coz = new();
        private Cozucu Cozucu(HashSet<int> disi)
        {
            string key = string.Join(",", disi.OrderBy(i => i));
            if (_coz.TryGetValue(key, out var c)) return c;
            var tut = M.Tutulu();
            var liste = M.Elemanlar.Select(e => disi.Contains(e.No) ? Zayif(e.C) : e.C).ToList();
            return _coz[key] = new Cozucu(M.N, tut, liste);
        }
        private static Cubuk3D Zayif(Cubuk3D c) => new() { I = c.I, J = c.J, L = c.L, R = c.R, EA = c.EA * 1e-9, EIy = c.EIy, EIz = c.EIz, GJ = c.GJ };

        public static double Eksenel(double[] f) => -f[0];                  // çekme +

        private void Coz()
        {
            var bos = new HashSet<int>();
            var c0 = Cozucu(bos);
            DurumU = new double[10][]; DurumR = new double[10][];
            for (int d = 0; d < 10; d++) { DurumU[d] = c0.Coz(M.Durum[d]); DurumR[d] = c0.Tepki(DurumU[d], M.Durum[d]); }
            bool cubuk = G.Gergi == GergiTuru.Cubuk;
            var cekme = M.Elemanlar.Where(e => e.Tur == Tur.Capraz || (cubuk && e.Tur == Tur.Gergi)).ToList();   // yalnız çekme alan elemanlar
            foreach (var k in Dayanim.Concat(Servis))
            {
                var f = new double[M.N * 6];
                for (int d = 0; d < 10; d++) { double cc = k.C[d]; if (cc == 0) continue; var v = M.Durum[d]; for (int i = 0; i < f.Length; i++) f[i] += cc * v[i]; }
                var disi = new HashSet<int>(); double[] u = null; Cozucu cz = null;
                for (int tur = 0; tur < 6; tur++)
                {
                    cz = Cozucu(disi); u = cz.Coz(f);
                    if (cekme.Count == 0) break;
                    bool degisti = false;
                    foreach (var e in cekme)
                    {
                        double n = Eksenel(e.C.UcKuvvet(u));
                        if (!disi.Contains(e.No) && n < -1e-6) { disi.Add(e.No); degisti = true; }
                    }
                    if (!degisti) break;
                }
                U[k] = u; R[k] = cz.Tepki(u, f); GergiDisi[k] = disi;
                var ff = new double[M.Elemanlar.Count][];
                foreach (var e in M.Elemanlar) { var q = e.C.UcKuvvet(u); if (disi.Contains(e.No)) Array.Clear(q); ff[e.No] = q; }
                F[k] = ff;
            }
        }

        public double Uz(Komb k, Dugum d, int r) => U[k][d.No * 6 + r];

        // ------------------------------------------------------------------ kontroller
        private void Kontroller()
        {
            for (int k = 0; k < 2; k++)
            {
                if (!M.Orme) { var ks = KirisGrup(k); CarpilmaKontrol(ks, k); Tumu.Add(ks); continue; }
                string ad = k == 0 ? "Alt örme kiriş" : "Üst örme kiriş";
                Tumu.Add(KutuGrup($"{ad} – başlıklar", M.Elemanlar.Where(e => e.Tur == Tur.Baslik && e.Kiris == k).ToList(), k == 0 ? "AltBaslik" : "UstBaslik"));
                Tumu.Add(KutuGrup($"{ad} – örgü (dikme, diyagonal, enine)", M.Elemanlar.Where(e => e.Tur == Tur.Orgu && e.Kiris == k).ToList(), k == 0 ? "AltOrgu" : "UstOrgu"));
            }
            KirisSehim();
            Tumu.Add(KonsolKontrol());
            var us = new ElemanSonuc { Ad = "Markiz ucu toplam sehimi (kirişler + konsol + gergi)", Kesit = $"Lk = {M.Geo.Lk.ToString("0.00", Tr)} m", Anahtar = "UcSehim" };
            us.Kontroller.Add(new Kontrol($"Markiz ucu toplam düşey yer değiştirme δ ≤ Lk/{G.UcSehim:0} (servis; kiriş sehim ve dönmeleri dahil)", SehimUc, M.Geo.Lk * 1000 / G.UcSehim, "mm", _ucKomb));
            us.Notlar.Add($"Bileşenler (en elverişsiz servis): alt kiriş δz = {SehimAltZ.ToString("0.0", Tr)} mm, üst kiriş δz = {SehimUstZ.ToString("0.0", Tr)} mm, konsol + gergi (kirişe göre) {SehimKonsol.ToString("0.0", Tr)} mm. Uç çökmesi camın dışa eğimini artırır (drenaj yönünde).");
            Tumu.Add(us);
            var gs = GergiKontrol(); GergiTitresim(gs); Tumu.Add(gs);
            Tumu.Add(AsikKontrol());
            Tumu.Add(AsikBaglanti());
            if (G.YatayCapraz) Tumu.Add(CaprazKontrol());
            Tumu.Add(KonsolBaglanti());
            if (G.GergiPimli) { Tumu.Add(PimUcKontrol(false)); Tumu.Add(PimUcKontrol(true)); }
            else if (G.Gergi == GergiTuru.Boru) { Tumu.Add(GergiUcKontrol(false)); Tumu.Add(GergiUcKontrol(true)); } else Tumu.Add(GergiBaglanti());
            if (M.Orme) Tumu.Add(Kaynaklar()); else if (M.KP[0].KapaliKesit || M.KP[1].KapaliKesit) Tumu.Add(KirisKaynaklari());
            if (!M.Orme) { Tumu.Add(MesnetBaglanti(0)); Tumu.Add(MesnetBaglanti(1)); }
            MesnetTasarla();
            Tumu.Add(Mesnetler[0]); Tumu.Add(Mesnetler[1]);
        }

        public static string KirisAnahtar(int k, bool orme) => orme ? (k == 0 ? "AltBaslik" : "UstBaslik") : (k == 0 ? "AltKiris" : "UstKiris");
        public double Lb => (G.YanalDestek > 0 ? G.YanalDestek : M.Geo.L) * 1000;

        /// <summary>Dolu gövdeli kiriş (2U kutu / HE): iki eksenli eğilme + eksenel kuvvet (11.1), kesme, burulma, burulmalı birleşik etki (11.3).</summary>
        private ElemanSonuc KirisGrup(int k)
        {
            var kp = M.KP[k]; var fy = M.Celik.Fy;
            string tip = kp.Tip == KirisTipi.Kutu2U ? "2U kutu" : kp.Tip.ToString() + (kp.Yatay ? ", gövde yatay" : "");
            var s = new ElemanSonuc { Ad = $"{(k == 0 ? "Alt" : "Üst")} kiriş ({tip})", Kesit = kp.Gorunen, Anahtar = KirisAnahtar(k, false) };
            var liste = M.Elemanlar.Where(e => e.Tur == Tur.Baslik && e.Kiris == k).ToList();
            var (mnx, mny, vnz, vny, tn, sinif) = kp.Dayanim(fy, Lb);
            double pmx = 0.9 * mnx / 1e6, pmy = 0.9 * mny / 1e6, pvz = 0.9 * vnz / 1e3, pvy = 0.9 * vny / 1e3, ptn = 0.9 * tn / 1e6;
            double kl = M.Geo.L * 1000; var (pn, klr) = kp.Basinc(kl, Math.Min(kl, Lb), fy);
            double ppc = 0.9 * pn / 1e3, ppt = 0.9 * fy * kp.A / 1e3;
            double oEt = -1, oVz = -1, oVy = -1, oT = -1, oBir = -1, nMax = 0, nMin = 0; Kontrol kEt = null, kVz = null, kVy = null, kT = null, kBir = null; Eleman eEt = null;
            foreach (var e in liste)
                foreach (var kb in Dayanim)
                    foreach (bool j in new[] { false, true })
                    {
                        var q = Uc(F[kb][e.No], j);
                        nMax = Math.Max(nMax, q.N); nMin = Math.Min(nMin, q.N);
                        double pc = q.N < 0 ? ppc : ppt, pr = Math.Abs(q.N) / pc, mx = q.My / pmx, my = q.Mz / pmy;
                        double et = pr >= 0.2 ? pr + 8.0 / 9 * (mx + my) : pr / 2 + mx + my;
                        if (et > oEt) { oEt = et; eEt = e; kEt = new Kontrol("Eksenel kuvvet + iki eksenli eğilme etkileşimi (ÇYTHYE 11.1)", et, 1, "", kb.Ad); s.D["N"] = q.N; s.D["Mx"] = q.My; s.D["My"] = q.Mz; }
                        if (q.Vz / pvz > oVz) { oVz = q.Vz / pvz; kVz = new Kontrol("Düşey kesme Vu ≤ φVn", q.Vz, pvz, "kN", kb.Ad); }
                        if (q.Vy / pvy > oVy) { oVy = q.Vy / pvy; kVy = new Kontrol("Yatay kesme Vu ≤ φVn", q.Vy, pvy, "kN", kb.Ad); }
                        if (!kp.KapaliKesit)
                        {
                            // açık kesit (AISC H3.3): levha bazında kayma gerilmesi τ = τV + τSV ≤ φ·0,6·Fy (çarpılma kayması küçük, St. Venant tüm burulmayı alır — tutucu)
                            double Tn = q.T * 1e6, hw = (kp.Yatay ? kp.B : kp.H) - 2 * kp.Tf, bf = kp.Yatay ? kp.H : kp.B;
                            double vF = kp.Yatay ? q.Vz : q.Vy, vW = kp.Yatay ? q.Vy : q.Vz;
                            double tf = 1.5 * vF * 1e3 / (2 * bf * kp.Tf) + Tn * kp.Tf / kp.J, tw = vW * 1e3 / (hw * kp.Tw) + Tn * kp.Tw / kp.J, tau = Math.Max(tf, tw);
                            if (tau / (0.54 * fy) > oT) { oT = tau / (0.54 * fy); kT = new Kontrol("Kayma gerilmesi τV + τSV ≤ φ·0,6·Fy (açık kesit, AISC H3.3; başlık / gövde)", tau, 0.54 * fy, "MPa", kb.Ad); }
                        }
                        else if (q.T / ptn > oT) { oT = q.T / ptn; kT = new Kontrol("Burulma Tu ≤ φTn (kapalı kesit)", q.T, ptn, "kN·m", kb.Ad); }
                        if (kp.KapaliKesit && q.T > 0.2 * ptn)
                        {
                            double bir = pr + mx + my + Math.Pow(q.Vz / pvz + q.Vy / pvy + q.T / ptn, 2);
                            if (bir > oBir) { oBir = bir; kBir = new Kontrol("Burulmalı birleşik etki (ÇYTHYE 11.3)", bir, 1, "", kb.Ad); }
                        }
                    }
            s.Kontroller.Add(kEt); s.Kontroller.Add(kVz); s.Kontroller.Add(kVy); s.Kontroller.Add(kT);
            if (kBir != null) s.Kontroller.Add(kBir);
            s.D["phiPn"] = ppc; s.D["phiMnx"] = pmx; s.D["phiMny"] = pmy; s.D["KL"] = kl; s.D["KLr"] = klr; s.D["Nmax"] = nMax; s.D["Nmin"] = nMin; s.D["adet"] = 1; s.D["Lb"] = Lb;
            s.Notlar.Add($"Kesit sınıfı: {sinif}. Yanal burulmalı burkulma boyu Lb = {(Lb / 1000).ToString("0.00", Tr)} m{(G.YanalDestek > 0 ? "" : " (açıklığın tamamı)")}." + (kp.Yatay ? " Gövde yatay: düşey yük zayıf eksende, cephe rüzgârı ve gergi çekmesi güçlü eksende taşınır." : ""));
            if (eEt != null) s.Notlar.Add($"Belirleyici kesit: {Yer(eEt)}");
            return s;
        }

        private static (double N, double Vz, double Vy, double T, double My, double Mz) Uc(double[] f, bool j)
        {
            int o = j ? 6 : 0;
            return (j ? f[6] : -f[0], Math.Abs(f[o + 2]), Math.Abs(f[o + 1]), Math.Abs(f[o + 3]), Math.Abs(f[o + 4]), Math.Abs(f[o + 5]));
        }

        private static string Yer(Eleman e) => $"x = {e.Orta.X.ToString("0.00", Tr)} m";

        private ElemanSonuc KutuGrup(string ad, List<Eleman> liste, string anahtar)
        {
            var s = new ElemanSonuc { Ad = ad, Kesit = string.Join(" / ", liste.Select(e => e.K.Ad).Distinct()), Anahtar = anahtar };
            if (liste.Count == 0) return s;
            var kd = new KesitDayanim(liste[0].K, M.Celik);
            double pmx = KesitDayanim.PhiB * kd.Mnx / 1e6, pmy = KesitDayanim.PhiB * kd.Mny / 1e6, pvz = KesitDayanim.PhiV * kd.Vnx / 1e3, pvy = KesitDayanim.PhiV * kd.Vny / 1e3, ptn = KesitDayanim.PhiT * kd.Tn / 1e6, ppt = KesitDayanim.PhiT * kd.Cekme / 1e3;
            double oEt = -1, oVz = -1, oVy = -1, oT = -1, oNar = 0, nMax = 0, nMin = 0;
            Kontrol kEt = null, kVz = null, kVy = null, kT = null; Eleman eEt = null;
            foreach (var e in liste)
            {
                double kl = e.L * 1000;
                var (pn, fcr, klr) = kd.Basinc(kl, kl);
                double ppc = KesitDayanim.PhiC * pn / 1e3;
                foreach (var k in Dayanim)
                {
                    var f = F[k][e.No];
                    foreach (bool j in new[] { false, true })
                    {
                        var q = Uc(f, j);
                        nMax = Math.Max(nMax, q.N); nMin = Math.Min(nMin, q.N);
                        if (q.N < -1e-3 && klr > oNar) oNar = klr;
                        double pc = q.N < 0 ? ppc : ppt, pr = Math.Abs(q.N) / pc, mx = q.My / pmx, my = q.Mz / pmy;
                        double et = pr >= 0.2 ? pr + 8.0 / 9 * (mx + my) : pr / 2 + mx + my;
                        if (et > oEt)
                        {
                            oEt = et; eEt = e; kEt = new Kontrol("Eksenel kuvvet + eğilme etkileşimi (ÇYTHYE 11.1)", et, 1, "", k.Ad);
                            s.D["N"] = q.N; s.D["Mx"] = q.My; s.D["My"] = q.Mz; s.D["phiPn"] = pc; s.D["phiMnx"] = pmx; s.D["phiMny"] = pmy; s.D["KL"] = kl; s.D["KLr"] = klr; s.D["Fcr"] = fcr; s.D["L"] = e.L;
                        }
                        if (q.Vz / pvz > oVz) { oVz = q.Vz / pvz; kVz = new Kontrol("Kesme Vu ≤ φVn (yerel z)", q.Vz, pvz, "kN", k.Ad); }
                        if (q.Vy / pvy > oVy) { oVy = q.Vy / pvy; kVy = new Kontrol("Kesme Vu ≤ φVn (yerel y)", q.Vy, pvy, "kN", k.Ad); }
                        if (q.T / ptn > oT) { oT = q.T / ptn; kT = new Kontrol("Burulma Tu ≤ φTn", q.T, ptn, "kN·m", k.Ad); }
                    }
                }
            }
            s.Kontroller.Add(kEt); s.Kontroller.Add(kVz); s.Kontroller.Add(kVy); s.Kontroller.Add(kT);
            s.Kontroller.Add(new Kontrol("Basınç çubuğu narinliği KL/r ≤ 200", oNar, 200, "", "—"));
            s.D["Nmax"] = nMax; s.D["Nmin"] = nMin; s.D["adet"] = liste.Count;
            if (eEt != null) s.Notlar.Add($"Belirleyici eleman: {eEt.Alt} {Yer(eEt)}, L = {eEt.L.ToString("0.000", Tr)} m");
            return s;
        }

        private void KirisSehim()
        {
            for (int k = 0; k < 2; k++)
            {
                var d = M.Dugumler.Where(q => q.Kiris == k).ToList();
                double z = 0, y = 0; string kz = "", ky = "";
                foreach (var sv in Servis)
                {
                    foreach (var q in d)
                    {
                        double uz = Math.Abs(Uz(sv, q, 2)) * 1000, uy = Math.Abs(Uz(sv, q, 1)) * 1000;
                        if (sv.C[5] == 0 && sv.C[6] == 0 && uz > z) { z = uz; kz = sv.Ad; }
                        if (uy > y) { y = uy; ky = sv.Ad; }
                    }
                }
                double sinir = M.Geo.L * 1000 / G.KirisSehim;
                var s = Tumu.First(t => t.Anahtar == KirisAnahtar(k, M.Orme));
                s.Kontroller.Add(new Kontrol($"Düşey sehim δz ≤ L/{G.KirisSehim:0}", z, sinir, "mm", kz));
                s.Kontroller.Add(new Kontrol($"Yatay sehim (cephe rüzgârı) δy ≤ L/{G.KirisSehim:0}", y, sinir, "mm", ky));
                if (k == 0) { SehimAltZ = z; SehimAltY = y; } else { SehimUstZ = z; SehimUstY = y; }
            }
        }

        private ElemanSonuc KonsolKontrol()
        {
            var o = M.Geo; var fy = M.Celik.Fy;
            var s = new ElemanSonuc { Ad = "Markiz konsolu (kaynaklı I, değişken yükseklik)", Anahtar = "Konsol" };
            var kok = M.KonsolKesit(o.HKok); var uc = M.KonsolKesit(o.HUc);
            s.Kesit = $"I {o.HKok * 1000:0}…{o.HUc * 1000:0}x{G.KonsolB:0}x{G.KonsolTw:0}x{G.KonsolTf:0}";
            double asikAra = o.AsikY.Count > 1 ? o.AsikY.Zip(o.AsikY.Skip(1), (a, b) => Math.Abs(b - a)).Max() : o.Lk;
            double lb = Math.Max(asikAra, Math.Max(o.SGergi, 2 * (o.Lk - o.SGergi))) * 1000;   // alt başlık tutulmamış; gergi ötesi serbest uç için 2·(Lk − sg)
            double oEt = -1, oV = -1, oDel = -1; Kontrol kEt = null, kV = null, kDel = null;
            foreach (var e in M.Elemanlar.Where(e => e.Tur == Tur.Konsol))
            {
                foreach (bool j in new[] { false, true })
                {
                    var d = j ? e.J : e.I; double h = M.KonsolH(d.S);
                    var ik = M.KonsolKesit(h);
                    var (mn, sinif, lp, lr) = ik.Egilme(fy, lb);
                    double pmx = 0.9 * mn / 1e6, pmy = 0.9 * Math.Min(fy * ik.Zy, 1.6 * fy * ik.Sy) / 1e6;
                    var (pn, klr) = ik.Basinc(o.Lk * 1000, lb, fy);
                    double ppc = 0.9 * pn / 1e3, ppt = 0.9 * fy * ik.A / 1e3;
                    bool delik = o.DelikD > 0 && o.DelikS.Any(q => Math.Abs(q - d.S) < 1e-4);
                    double hNet = h * 1000 - (delik ? o.DelikD * 1000 : 0);
                    double pv = 0.9 * ik.Kesme(fy, h * 1000) / 1e3, pvNet = 0.9 * ik.Kesme(fy, hNet) / 1e3;
                    double zNet = ik.Zx - (delik ? G.KonsolTw * Math.Pow(o.DelikD * 1000, 2) / 4 : 0), pmNet = 0.9 * fy * zNet / 1e6;
                    foreach (var k in Dayanim)
                    {
                        var q = Uc(F[k][e.No], j);
                        double pc = q.N < 0 ? ppc : ppt, pr = Math.Abs(q.N) / pc, mx = q.My / pmx, my = q.Mz / pmy;
                        double et = pr >= 0.2 ? pr + 8.0 / 9 * (mx + my) : pr / 2 + mx + my;
                        if (et > oEt) { oEt = et; kEt = new Kontrol("Eğilme + eksenel kuvvet etkileşimi (ÇYTHYE 11.1)", et, 1, "", k.Ad); s.D["M"] = q.My; s.D["N"] = q.N; s.D["phiMn"] = pmx; s.D["phiPn"] = pc; s.D["h"] = h * 1000; s.D["s"] = d.S; s.D["Lp"] = lp; s.D["Lr"] = lr; s.D["Lb"] = lb; s.Notlar.RemoveAll(n => n.StartsWith("Kesit sınıfı")); s.Notlar.Add($"Kesit sınıfı (belirleyici kesitte): {sinif}"); }
                        if (q.Vz / pv > oV) { oV = q.Vz / pv; kV = new Kontrol("Kesme Vu ≤ φVn", q.Vz, pv, "kN", k.Ad); s.D["V"] = q.Vz; }
                        if (delik)
                        {
                            double r = Math.Pow(q.My / pmNet, 3) + Math.Pow(q.Vz / pvNet, 3);
                            if (r > oDel) { oDel = r; kDel = new Kontrol("Gövde boşluğunda M – V etkileşimi (M/φMn,net)³ + (V/φVn,net)³ ≤ 1", r, 1, "", k.Ad); s.D["Mdel"] = q.My; s.D["Vdel"] = q.Vz; s.D["pmNet"] = pmNet; s.D["pvNet"] = pvNet; s.D["sdel"] = d.S; }
                        }
                    }
                }
            }
            s.Kontroller.Add(kEt); s.Kontroller.Add(kV);
            if (kDel != null)
            {
                s.Kontroller.Add(kDel);
                double hMin = o.DelikS.Min(q => M.KonsolH(q)) * 1000;
                s.Kontroller.Add(new Kontrol("Gövde boşluğu çapı d ≤ 0,6·h (yerel)", o.DelikD * 1000, 0.6 * hMin, "mm", "—"));
                double ara = o.DelikS.Count > 1 ? o.DelikS.Zip(o.DelikS.Skip(1), (a, b) => b - a).Min() * 1000 : double.PositiveInfinity;
                if (!double.IsInfinity(ara)) s.Kontroller.Add(new Kontrol("Boşluklar arası dolu gövde ≥ d", o.DelikD * 1000, ara - o.DelikD * 1000, "mm", "—"));
            }
            // uç sehimi (kök düğümüne göre)


            double en = 0, top = 0; string ks = "";
            foreach (var sv in Servis.Where(q => q.C[5] == 0 && q.C[6] == 0))
                for (int c = 0; c < M.KonsolDugum.Length; c++)
                {
                    // rijit cisim kinematiği: kök (R) ve gergi üst ucunun (U) yer değiştirmeleri, rijit konsol + uzamayan gergi için
                    // konsol dönmesini φ belirler; uçtaki rijit hareket çıkarılınca kalan, konsolun eğilmesi ve gergi uzamasıdır (kirişlerin düşey / yatay sehimi ve dönmeleri hariç).
                    var l = M.KonsolDugum[c]; var gu = M.Gergiler[c].Ust; var ga = M.Gergiler[c].Alt; var R0 = l[0]; var T0 = l[^1];
                    double ey = gu.P.Y - ga.P.Y, ez = gu.P.Z - ga.P.Z, el = Math.Sqrt(ey * ey + ez * ez); ey /= el; ez /= el;
                    double rby = ga.P.Y - R0.P.Y, rbz = ga.P.Z - R0.P.Z, rty = T0.P.Y - R0.P.Y;
                    double uRy = Uz(sv, R0, 1), uRz = Uz(sv, R0, 2), uUy = Uz(sv, gu, 1), uUz = Uz(sv, gu, 2);
                    double phi = ((uUy - uRy) * ey + (uUz - uRz) * ez) / (-rbz * ey + rby * ez);
                    double d = Math.Abs(Uz(sv, T0, 2) - (uRz + phi * rty)) * 1000;
                    if (d > en) { en = d; ks = sv.Ad; }
                    double tu = Math.Abs(Uz(sv, l[^1], 2)) * 1000; if (tu > top) { top = tu; _ucKomb = sv.Ad; }
                }
            SehimKonsol = en; SehimUc = top; s.D["uctoplam"] = top;
            s.Kontroller.Add(new Kontrol($"Konsol uç sehimi (konsol eğilmesi + gergi uzaması; kiriş yer değiştirmeleri hariç) δ ≤ Lk/{G.KonsolSehim:0}", en, o.Lk * 1000 / G.KonsolSehim, "mm", ks));
            s.Notlar.Add($"Markiz ucunun toplam düşey yer değiştirmesi (kiriş sehimleri ve dönmeleri dahil, servis): {top.ToString("0.0", Tr)} mm (ayrıca kontrol edilmiştir).");
            s.Kontroller.Add(new Kontrol("Başlık genişliği / kalınlığı b/2tf ≤ 0,95√(kc·E/FL) (narin olmamalı)", G.KonsolB / (2 * G.KonsolTf), 0.95 * Math.Sqrt(Math.Clamp(4 / Math.Sqrt((o.HUc * 1000 - 2 * G.KonsolTf) / G.KonsolTw), 0.35, 0.76) * Celik.E / (0.7 * fy)), "", "—"));
            s.D["adet"] = M.Geo.KonsolX.Count; s.D["A_kok"] = kok.A; s.D["Ix_kok"] = kok.Ix; s.D["A_uc"] = uc.A; s.D["Ix_uc"] = uc.Ix;
            return s;
        }

        public (double Cekme, double Basinc, string KC, string KB) GergiKuvvet()
        {
            double c = 0, b = 0; string kc = "—", kb = "—";
            foreach (var k in Dayanim)
                foreach (var (_, e, _, _) in M.Gergiler)
                {
                    double n = Eksenel(F[k][e.No]);
                    if (n > c) { c = n; kc = k.Ad; }
                    if (n < b) { b = n; kb = k.Ad; }
                }
            return (c, b, kc, kb);
        }

        private ElemanSonuc GergiKontrol()
        {
            var (c, b, kc, kb) = GergiKuvvet();
            double l = M.Gergiler[0].E.L * 1000, fy = M.Celik.Fy, fu = M.Celik.Fu;
            var s = new ElemanSonuc { Ad = "Gergi", Anahtar = "Gergi" };
            s.D["Nc"] = c; s.D["Nb"] = b; s.D["L"] = l;
            if (G.Gergi == GergiTuru.Boru)
            {
                var p = M.GergiBoru; s.Kesit = "Boru " + p.Ad;
                var (pn, klr) = p.Basinc(l, fy);
                s.Kontroller.Add(new Kontrol("Çekme Nu ≤ φ·Fy·Ag", c, 0.9 * fy * p.A / 1e3, "kN", kc));
                s.Kontroller.Add(new Kontrol("Basınç Nu ≤ φ·Pn (K = 1, uçlar mafsallı)", -b, 0.9 * pn / 1e3, "kN", kb));
                s.Kontroller.Add(new Kontrol("Narinlik KL/r ≤ 200", klr, 200, "", "—"));
                s.D["phiPn"] = 0.9 * pn / 1e3; s.D["KLr"] = klr; s.D["A"] = p.A;
            }
            else
            {
                double d = M.GergiCap, ag = Math.PI * d * d / 4;
                s.Kesit = $"Ø{d:0} çubuk (M{d:0} dişli uçlar, gergi tandeli)";
                s.Kontroller.Add(new Kontrol("Çekme – brüt kesitte akma Nu ≤ 0,90·Fy·Ag", c, 0.9 * fy * ag / 1e3, "kN", kc));
                s.Kontroller.Add(new Kontrol("Çekme – dişli kısım Nu ≤ 0,75·(0,75·Fu)·Ab", c, 0.75 * 0.75 * fu * ag / 1e3, "kN", kc));
                int disi = GergiDisi.Count(q => q.Value.Count > 0 && !q.Key.Servis);
                s.Notlar.Add(disi > 0 ? $"Çubuk gergi yalnız çekmede çalışır: {disi} kombinasyonda (rüzgâr emmesi, düşey deprem) gergi gevşer ve konsol kök momentiyle taşır; bu durumlar modelden gergi çıkarılarak çözülmüştür."
                                      : "Çubuk gergi hiçbir kombinasyonda basınca geçmemiştir.");
                s.D["A"] = ag;
            }
            return s;
        }

        private ElemanSonuc AsikKontrol()
        {
            var s = new ElemanSonuc { Ad = "Cam taşıyıcı aşık", Kesit = M.Asik.Ad, Anahtar = "Asik" };
            var kd = new KesitDayanim(M.Asik, M.Celik);
            double pmx = 0.9 * kd.Mnx / 1e6, pmy = 0.9 * kd.Mny / 1e6, pv = 0.9 * kd.Vnx / 1e3;
            double oM = -1, oV = -1; Kontrol kM = null, kV = null;
            foreach (var e in M.Elemanlar.Where(e => e.Tur == Tur.Asik))
                foreach (var k in Dayanim)
                    foreach (bool j in new[] { false, true })
                    {
                        var q = Uc(F[k][e.No], j);
                        double r = q.My / pmx + q.Mz / pmy;
                        if (r > oM) { oM = r; kM = new Kontrol("Eğilme Mu/φMn (iki eksen)", r, 1, "", k.Ad); s.D["M"] = q.My; s.D["phiMn"] = pmx; }
                        if (q.Vz / pv > oV) { oV = q.Vz / pv; kV = new Kontrol("Kesme Vu ≤ φVn", q.Vz, pv, "kN", k.Ad); }
                    }
            s.Kontroller.Add(kM); s.Kontroller.Add(kV);
            // sehim: konsollar arası göreli; uçta konsola göre
            var kx = M.Geo.KonsolX; double oS = -1; Kontrol kS = null;
            foreach (var sv in Servis.Where(q => q.C[5] == 0 && q.C[6] == 0))
                foreach (var l in M.AsikDugum)
                {
                    double Zd(Dugum d) => Uz(sv, d, 2);
                    var mes = kx.Select(x => l.First(d => Math.Abs(d.P.X - x) < 1e-9)).ToList();
                    foreach (var d in l)
                    {
                        double x = d.P.X, del, sin;
                        if (x < kx[0]) { del = Math.Abs(Zd(d) - Zd(mes[0])); sin = 2 * (kx[0] - x) * 1000 / G.AsikSehim; }
                        else if (x > kx[^1]) { del = Math.Abs(Zd(d) - Zd(mes[^1])); sin = 2 * (x - kx[^1]) * 1000 / G.AsikSehim; }
                        else
                        {
                            int i = Math.Max(0, kx.FindLastIndex(v => v <= x + 1e-9)); if (i >= kx.Count - 1) i = kx.Count - 2; if (i < 0) continue;
                            double t = (x - kx[i]) / (kx[i + 1] - kx[i]);
                            del = Math.Abs(Zd(d) - (Zd(mes[i]) + (Zd(mes[i + 1]) - Zd(mes[i])) * t)); sin = (kx[i + 1] - kx[i]) * 1000 / G.AsikSehim;
                        }
                        del *= 1000;
                        if (sin > 1e-6 && del / sin > oS) { oS = del / sin; kS = new Kontrol($"Sehim (konsollara göre) δ ≤ L/{G.AsikSehim:0}; uçta 2·Lu/{G.AsikSehim:0}", del, sin, "mm", sv.Ad); SehimAsik = del; }
                    }
                }
            if (kS != null) s.Kontroller.Add(kS);
            s.D["uc"] = Math.Max(kx[0] - M.Geo.CamX0, M.Geo.CamX1 - kx[^1]);
            return s;
        }

        // ------------------------------------------------------------------ bağlantılar
        public static double BulonCap(string ad) => double.TryParse((ad ?? "M16").TrimStart('M', 'm'), out var d) ? d : 16;
        /// <summary>Konsol alın levhası yüksekliği (mm): alt kiriş yüksekliği + 2 × 100 (bulon sıraları kirişin altında ve üstünde).</summary>
        public double KonsolLevhaH => M.Orme ? Math.Max(M.Geo.Hk, M.Geo.HKok) * 1000 + 200 : M.Geo.HKok * 1000 + 40;
        public double KonsolLevhaB => M.Orme ? Math.Max(G.KonsolB + 80, 200) : Math.Max(G.KonsolB + 60, 180);
        public double KirisHmax => Math.Max(M.KirisH(0), M.KirisH(1)) * 1000;
        public double KirisBmax => Math.Max(M.KirisB(0), M.KirisB(1)) * 1000;

        /// <summary>Konsol (dolu gövdeli kirişte): alın levhası atölyede konsola, şantiyede kiriş ön yüzüne çevre köşe kaynağıyla; konsol hizasında kirişte diyafram / berkitme.</summary>
        private ElemanSonuc KonsolKaynakli()
        {
            var kp = M.KP[0]; double hp = KonsolLevhaH, bp = KonsolLevhaB, t = G.KonsolLevhaT, hKir = kp.H;
            double lv = Math.Min(hp, hKir - 10), a = Math.Max(5, Math.Min(Math.Floor(0.7 * Math.Min(t, kp.Kapali ? kp.Tw : kp.Tf)), 10));
            var s = new ElemanSonuc { Ad = "Konsol – kiriş bağlantısı (alın levhası, şantiyede çevre kaynağı)", Kesit = $"PL {bp:0}×{hp:0}×{t:0}, kaynak a = {a:0} mm", Anahtar = "KonsolBag" };
            double aw = a * (2 * lv + 2 * bp), sw = a * (bp * lv + lv * lv / 3), swy = a * (bp * lv + bp * bp / 3), cap = 0.75 * 0.6 * Fexx;
            double oK = 0, mMax = 0, nKok = 0, vMax = 0; string kK = "—";
            var kokler = M.Elemanlar.Where(e => e.Tur == Tur.Konsol && e.I.S == 0).ToList();
            foreach (var k in Dayanim)
                foreach (var e in kokler)
                {
                    var f = F[k][e.No];
                    double n = Eksenel(f), m = Math.Abs(f[4]) * 1e6, mz = Math.Abs(f[5]) * 1e6, v = Math.Sqrt(f[1] * f[1] + f[2] * f[2]) * 1e3;
                    double fn = m / sw + mz / swy + Math.Max(0, n) * 1e3 / aw, fv = v / aw, fr = Math.Sqrt(fn * fn + fv * fv) * a;
                    if (fr / (cap * a) > oK) { oK = fr / (cap * a); kK = k.Ad; mMax = m / 1e6; nKok = n; vMax = v / 1e3; }
                }
            s.Kontroller.Add(new Kontrol($"Alın levhası – kiriş çevre kaynağı (a = {a:0} mm, {bp:0}×{lv:0}) √(fM² + fV²) ≤ φ·0,6·FEXX·a", oK * cap * a, cap * a, "N/mm", kK));
            double h = M.Geo.HKok * 1000, af = Math.Max(4, Math.Floor(0.7 * G.KonsolTf)), awb = Math.Max(3, Math.Floor(0.7 * G.KonsolTw));
            double fFl = mMax * 1e3 / (h - G.KonsolTf) + Math.Max(0, nKok) / 2;
            s.Kontroller.Add(new Kontrol($"Konsol başlığı – alın levhası kaynağı (a = {af:0} mm, atölye) Ffl ≤ φ·0,6·FEXX·a·L", fFl, cap * af * (2 * G.KonsolB - G.KonsolTw) / 1e3, "kN", kK));
            s.Kontroller.Add(new Kontrol($"Konsol gövdesi – alın levhası kaynağı (a = {awb:0} mm) V ≤ φ·0,6·FEXX·a·2·hw", vMax, cap * awb * 2 * (h - 2 * G.KonsolTf) / 1e3, "kN", kK));
            var ik = M.KonsolKesit(M.Geo.HKok); double Q = G.KonsolB * G.KonsolTf * (h - G.KonsolTf) / 2, akis = vMax * 1e3 * Q / ik.Ix, ag = Math.Max(3, Math.Floor(0.5 * G.KonsolTw));
            s.Kontroller.Add(new Kontrol($"Başlık – gövde kaynağı (iki yanlı a = {ag:0} mm) q ≤ φ·0,6·FEXX·2a", akis, cap * 2 * ag, "N/mm", "—"));
            double td = 10, bd = kp.Kapali ? kp.B - 2 * kp.Tw : kp.Yatay ? kp.B - 2 * kp.Tf : (kp.B - kp.Tw) / 2;
            s.Kontroller.Add(new Kontrol($"Kirişte konsol hizasında {(kp.Kapali ? "diyafram" : "berkitme")} levhası (t = {td:0}) Ffl ≤ φ·Fy·t·b", fFl, 0.9 * M.Celik.Fy * td * Math.Min(bd, 2 * G.KonsolB) / 1e3, "kN", kK));
            s.Kontroller.Add(new Kontrol("Alın levhası kalınlığı ≥ konsol başlık kalınlığı", G.KonsolTf, t, "mm", "—"));
            if (hp > hKir - 10) s.Notlar.Add($"Alın levhası ({hp:0} mm) kiriş yüksekliğinden ({hKir:0} mm) büyük: düşey kaynaklar kiriş yüksekliği boyunca, yatay kaynaklar kiriş üst / alt köşesinde yapılır.");
            s.D["z"] = (h - G.KonsolTf) / 1000; s.D["af"] = af; s.D["aw"] = awb; s.D["ag"] = ag; s.D["a"] = a; s.D["hp"] = hp; s.D["bp"] = bp; s.D["M"] = mMax; s.D["td"] = td;
            return s;
        }

        /// <summary>Gergi (boru) uçları: boru ucu yarılıp bağlantı levhasına geçirilir ve 4 dikişle kaynatılır; levha konsol üst başlığına / üst kirişin ön yüzüne iki yanlı kaynaklı (pim yok).</summary>
        public double LamaT => G.KulakT;
        /// <summary>Bindirme boyu: L ≥ 1,3·D (AISC 360 Tablo D3.1 durum 5: U = 1,0), ≥ 100 mm, kaynak için gereken boy.</summary>
        public double LamaBoy { get { var (c, b, _, _) = GergiKuvvet(); double n = Math.Max(c, -b), a = KaynakA(M.GergiBoru.T, LamaT), gerek = n * 1e3 / (0.75 * 0.6 * Fexx * a * 4) + 10; return Math.Ceiling(Math.Max(Math.Max(1.3 * M.GergiBoru.D, 100), gerek) / 10) * 10; } }
        /// <summary>Levha genişliği: bindirme sonunda Whitmore genişliği (D + 2·L·tan30°), 10 mm'ye yuvarlanmış.</summary>
        public double LamaGen => Math.Ceiling((M.GergiBoru.D + 2 * LamaBoy * Math.Tan(Math.PI / 6)) / 10) * 10;

        /// <summary>
        /// Gergi ucu geometrisi (y, z; m): W çalışma noktası (gergi ekseninin mesnet yüzünü kestiği nokta), A boru ucu, B bindirme sonu, levha çokgeni, taban (kaynak) boyu.
        /// Alt uç: mesnet konsol üst başlığı (yatay), boru ucu cam üstünden geçer. Üst uç: mesnet kirişin ön yüzü (düşey).
        /// </summary>
        public sealed record GergiUc(bool Ust, (double Y, double Z) W, (double Y, double Z) A, (double Y, double Z) B, List<(double Y, double Z)> Levha, double Taban, double Ey, double Ez, double Serbest, double Dismerkez, string Uyari);
        public GergiUc GergiUcGeo(bool ust)
        {
            var o = M.Geo; var gr = M.Gergiler[0];
            double ya = gr.Alt.P.Y, za = gr.Alt.P.Z, yu = gr.Ust.P.Y, zu = gr.Ust.P.Z, l = Math.Sqrt((yu - ya) * (yu - ya) + (zu - za) * (zu - za));
            double ey = (yu - ya) / l, ez = (zu - za) / l, ny = -ez, nz = ey;                 // e: alttan üste; n: eksene dik
            double D = M.GergiBoru.D / 1000, lw = LamaBoy / 1000, w = LamaGen / 1000; string uy = null;
            (double, double) P((double Y, double Z) p, double t) => (p.Y + ey * t, p.Z + ez * t);
            if (!ust)
            {
                double zt = o.KonsolUst, tW = (zt - za) / ez;
                var W = (ya + ey * tW, zt);
                double camUst = o.CamAlt + o.CamKalinlik, tA = Math.Max((camUst + 0.02 + D / 2 * Math.Abs(ey) - zt) / ez, 0.05);
                var A = P(W, tA); var B = P(A, lw); var C = P(B, 0.015);
                (double Y, double Z) R1 = (C.Item1 + ny * w / 2, C.Item2 + nz * w / 2), R2 = (C.Item1 - ny * w / 2, C.Item2 - nz * w / 2);
                double y0 = new[] { R1.Y, R2.Y, W.Item1 - 0.04 }.Min(), y1 = new[] { R1.Y, R2.Y, W.Item1 + 0.04 }.Max();
                // aşık çakışması: levha aşık kesitine girmez; aşığın yanında tabana iner, aşık üstünde çentikle devam eder
                double ha = M.Asik.H / 1000, ba = M.Asik.B / 1000, zp = o.AsikZ + ha / 2 + 0.015;
                bool cenL = false, cenR = false; var kutu = new List<(double A0, double A1)>();
                foreach (var yr in o.AsikY)
                {
                    double a0 = yr - ba / 2 - 0.015, a1 = yr + ba / 2 + 0.015; kutu.Add((a0, a1));
                    if (a1 > y0 && a0 < y1)
                    {
                        if (yr < W.Item1) { y0 = Math.Max(y0, a1); cenL = true; } else { y1 = Math.Min(y1, a0); cenR = true; }
                        uy = $"Bağlantı levhası y = {yr:0.000} m'deki aşığın üstünden çentikli geçer (aşığa 15 mm boşluk).";
                    }
                }
                (double Y, double Z) Kaldir((double Y, double Z) p) => kutu.Any(k => p.Y > k.A0 && p.Y < k.A1) && p.Z < zp ? (p.Y, zp) : p;
                R1 = Kaldir(R1); R2 = Kaldir(R2);
                var (lo, hi) = R1.Y < R2.Y ? (R1, R2) : (R2, R1);
                var poly = new List<(double, double)> { (y0, zt), (y1, zt) };
                if (cenR && hi.Y > y1 + 1e-6) poly.Add((y1, zp));
                poly.Add(hi); poly.Add(lo);
                if (cenL && lo.Y < y0 - 1e-6) poly.Add((y0, zp));
                return new GergiUc(false, W, A, B, poly, y1 - y0, ey, ez, tA, W.Item1 - (y0 + y1) / 2, uy);
            }
            else
            {
                var W = (o.YOn, zu);
                double g = Math.Max((0.025 + D / 2 * Math.Abs(ez)) / Math.Abs(ey), 0.05);
                var A = P(W, -g); var B = P(A, -lw); var C = P(B, -0.015);
                (double Y, double Z) R1 = (C.Item1 + ny * w / 2, C.Item2 + nz * w / 2), R2 = (C.Item1 - ny * w / 2, C.Item2 - nz * w / 2);
                double z0 = new[] { R1.Z, R2.Z, W.Item2 - 0.04 }.Min(), z1 = new[] { R1.Z, R2.Z, W.Item2 + 0.04 }.Max();
                double kz0 = o.ZUst + 0.005, kz1 = o.ZUst + M.KirisH(1) - 0.005;
                if (z0 < kz0 || z1 > kz1) { uy = $"Bağlantı levhası kiriş yüksekliğini aşıyordu ({z0:0.000}–{z1:0.000}); kiriş sınırında kesildi."; z0 = Math.Max(z0, kz0); z1 = Math.Min(z1, kz1); }
                R1 = (R1.Y, Math.Clamp(R1.Z, z0, z1)); R2 = (R2.Y, Math.Clamp(R2.Z, z0, z1));
                var (lo, hi) = R1.Z < R2.Z ? (R1, R2) : (R2, R1);
                var poly = new List<(double, double)> { (o.YOn, z0), (o.YOn, z1), hi, lo };
                poly = poly.Where((p, i) => i == 0 || Math.Abs(p.Item1 - poly[i - 1].Item1) + Math.Abs(p.Item2 - poly[i - 1].Item2) > 1e-6).ToList();
                return new GergiUc(true, W, A, B, poly, z1 - z0, ey, ez, g, W.Item2 - (z0 + z1) / 2, uy);
            }
        }

        /// <summary>Alt uçta konsol gövdesine berkitme gerekir mi (yerel akma / buruşma yetmiyorsa).</summary>
        public bool GergiBerkitme { get; private set; }
        /// <summary>Gergi levhasında kenar berkitmesi konan kenarın başlangıç köşe indisi (−1: gerekmez).</summary>
        public int KenarBerkitmeAlt { get; private set; } = -1;
        public int KenarBerkitmeUst { get; private set; } = -1;
        public double KirisBaglantiT => M.Orme ? 15 : M.KP[1].Kapali ? M.KP[1].Tw : M.KP[1].Tf;

        private ElemanSonuc GergiUcKontrol(bool ust)
        {
            var b = M.GergiBoru; var u = GergiUcGeo(ust); double t = LamaT, lw = LamaBoy, w = LamaGen, fy = M.Celik.Fy, fu = M.Celik.Fu, D = b.D;
            var (c, bs, kc, kb) = GergiKuvvet(); double n = Math.Max(c, -bs); string kn = c >= -bs ? kc : kb;
            var s = new ElemanSonuc { Ad = ust ? "Gergi üst ucu (üst kiriş ön yüzü)" : "Gergi alt ucu (konsol üst başlığı)", Kesit = $"PL{t:0} levha, taban {u.Taban * 1000:0} mm, bindirme {lw:0} mm", Anahtar = ust ? "GergiBagUst" : "GergiBagAlt" };
            double aB = KaynakA(b.T, t), tMes = ust ? KirisBaglantiT : G.KonsolTf, aL = KaynakA(t, tMes);
            s.Kontroller.Add(new Kontrol($"Boru – levha kaynağı (4 dikiş × {lw:0} mm, a = {aB:0.#}) N ≤ φ·0,6·FEXX·a·L", n, 0.75 * 0.6 * Fexx * aB * 4 * lw / 1e3, "kN", kn));
            double xb = D / Math.PI, U = lw >= 1.3 * D ? 1.0 : Math.Max(0.6, 1 - xb / lw), an = b.A - 2 * b.T * (t + 2);
            s.Kontroller.Add(new Kontrol($"Yarık boruda net kesit kopması N ≤ 0,75·Fu·U·An (U = {U.ToString("0.00", Tr)}, AISC D3.1)", c, 0.75 * fu * U * an / 1e3, "kN", kc));
            s.Kontroller.Add(new Kontrol("Bindirme boyu L ≥ 1,3·D (U = 1,0) ve L ≥ D (kaynak boyu)", 1.3 * D, lw, "mm", "—"));
            s.Kontroller.Add(new Kontrol($"Levha akma, Whitmore genişliği {w:0} mm: N ≤ 0,90·Fy·w·t", n, 0.9 * fy * w * t / 1e3, "kN", kn));
            double blok = 0.75 * (0.6 * fu * 2 * lw * t + fu * D * t) / 1e3, blokY = 0.75 * (0.6 * fy * 2 * lw * t + fu * D * t) / 1e3;
            s.Kontroller.Add(new Kontrol("Levhada blok kopma (dikişler boyunca kesme + uçta çekme) N ≤ φRn", c, Math.Min(blok, blokY), "kN", kc));
            double kl = 1.2 * u.Serbest * 1000, r = t / Math.Sqrt(12), fe = Math.PI * Math.PI * Celik.E / Math.Pow(Math.Max(kl, 1) / r, 2), fcr = fy / fe <= 2.25 ? Math.Pow(0.658, fy / fe) * fy : 0.877 * fe;
            s.Kontroller.Add(new Kontrol($"Levha basınç burkulması (serbest boy {u.Serbest * 1000:0} mm, K = 1,2)", -bs, 0.9 * fcr * w * t / 1e3, "kN", kb));
            // levha serbest kenarı (AISC Manual: Lfg / t ≤ 0,75·√(E/Fy)); aşılırsa en uzun serbest kenara dik PL60×8 kenar berkitmesi
            int ei = -1; double lfg = 0; for (int i = 1; i < u.Levha.Count; i++) { var p1 = u.Levha[i]; var p2 = u.Levha[(i + 1) % u.Levha.Count]; double li = Math.Sqrt(Math.Pow(p2.Y - p1.Y, 2) + Math.Pow(p2.Z - p1.Z, 2)); if (li > lfg) { lfg = li; ei = i; } }
            double lim = 0.75 * Math.Sqrt(Celik.E / fy); bool kb2 = lfg * 1000 / t > lim;
            if (ust) KenarBerkitmeUst = kb2 ? ei : -1; else KenarBerkitmeAlt = kb2 ? ei : -1;
            if (!kb2) s.Kontroller.Add(new Kontrol($"Levha serbest kenarı Lfg / t ≤ 0,75·√(E/Fy) (Lfg = {lfg * 1000:0} mm)", lfg * 1000 / t, lim, "", "—"));
            else s.Kontroller.Add(new Kontrol($"Serbest kenar {lfg * 1000:0} mm > 0,75·√(E/Fy)·t: kenar berkitmesi PL60×8, b/t ≤ 0,56·√(E/Fy)", 60.0 / 8, 0.56 * Math.Sqrt(Celik.E / fy), "", "—", "Levhanın en uzun serbest kenarına dik, iki yanlı köşe kaynaklı PL60×8 kenar berkitmesi konur."));
            // levha – mesnet kaynağı: taban boyunca iki yanlı; dik bileşen + dışmerkezlik momenti, paralel bileşen
            double nDik = n * (ust ? Math.Abs(u.Ey) : Math.Abs(u.Ez)), nPar = n * (ust ? Math.Abs(u.Ez) : Math.Abs(u.Ey)), lb = u.Taban * 1000, e = Math.Abs(u.Dismerkez) * 1000;
            double fN = nDik * 1e3 / (2 * lb) + 6 * nDik * 1e3 * e / (2 * lb * lb), fV = nPar * 1e3 / (2 * lb), fR = Math.Sqrt(fN * fN + fV * fV);
            s.Kontroller.Add(new Kontrol($"Levha – {(ust ? "kiriş ön yüzü" : "konsol üst başlığı")} kaynağı (iki yanlı a = {aL:0.#}, {lb:0} mm, dışmerkezlik {e:0} mm) f ≤ φ·0,6·FEXX·a", fR, 0.75 * 0.6 * Fexx * aL, "N/mm", kn));
            if (!ust)
            {
                // konsol gövdesinde yerel akma (J10.2) ve buruşma (J10.3): gergi düşey bileşeni levha tabanından gövdeye
                double h0 = M.KonsolH(Math.Max(0, u.W.Y - M.Geo.YOn)) * 1000, tw = G.KonsolTw, tf = G.KonsolTf, k = tf + Math.Max(3, Math.Floor(0.5 * tw));
                double ry = fy * tw * (5 * k + lb) / 1e3, rc = 0.75 * 0.80 * tw * tw * (1 + 3 * (lb / h0) * Math.Pow(tw / tf, 1.5)) * Math.Sqrt(Celik.E * fy * tf / tw) / 1e3;
                double nz = n * Math.Abs(u.Ez);
                GergiBerkitme = nz > ry || nz > rc;
                s.Kontroller.Add(new Kontrol("Konsol gövdesi yerel akma (ÇYTHYE 10.2 / AISC J10.2) Rn = Fy·tw·(5k + lb)", nz, ry, "kN", kn));
                s.Kontroller.Add(new Kontrol("Konsol gövdesi buruşma (AISC J10.3)", nz, rc, "kN", kn, GergiBerkitme ? "Gövdeye iki yanlı berkitme levhası konur." : null));
                double bst = (G.KonsolB - tw) / 2 - 10, tst = Math.Max(8, Math.Ceiling(tw / 2) * 2);
                s.Kontroller.Add(new Kontrol($"Gergi altında konsol berkitmesi 2 × PL{bst:0}×{tst:0} (gövdenin iki yanı) ezilme Nz ≤ 0,75·1,8·Fy·Apb", nz, 0.75 * 1.8 * fy * 2 * (bst - 15) * tst / 1e3, "kN", kn));
                s.Notlar.Add($"Cam, bağlantı levhasının geçtiği yerde derzli / delikli kesilir (cam firması); levha cam üstünden {(u.A.Z - (M.Geo.CamAlt + M.Geo.CamKalinlik)) * 1000:0} mm yukarıda biter, boru ucu camdan uzaktadır.");
                s.D["bst"] = bst; s.D["tst"] = tst;
            }
            else
            {
                double tfl = KirisBaglantiT, rf = 0.9 * 6.25 * fy * tfl * tfl / 1e3, ny = n * Math.Abs(u.Ey);
                bool ber = !M.Orme && (M.KP[1].Kapali || M.KP[1].Yatay);
                s.Kontroller.Add(new Kontrol($"Kiriş ön yüzünde yerel eğilme (AISC J10.1, t = {tfl:0}) φ·6,25·Fy·t²", ny, ber ? 2 * rf : rf, "kN", kc, ber ? "Gergi hizasında kirişte berkitme / diyafram levhası vardır (LV7)." : null));
            }
            if (u.Uyari != null) s.Notlar.Add(u.Uyari);
            s.D["w"] = w; s.D["lw"] = lw; s.D["N"] = n; s.D["aB"] = aB; s.D["aL"] = aL; s.D["Lb"] = lb; s.D["e"] = e; s.D["serbest"] = u.Serbest * 1000; s.D["U"] = U;
            return s;
        }

        /// <summary>Dolu gövdeli kiriş kaynakları: 2U birleşim dikişleri (kayma akışı + burulma), kiriş – mesnet levhası çevre kaynağı.</summary>
        private ElemanSonuc KirisKaynaklari()
        {
            var s = new ElemanSonuc { Ad = M.KP[0].Kapali ? "Kiriş kaynakları (2U birleşim dikişi)" : "Kiriş kaynakları (kapak levhaları)", Anahtar = "Kaynak" };
            var parca = new List<string>();
            for (int k = 0; k < 2; k++)
            {
                var kp = M.KP[k]; string ad = k == 0 ? "Alt" : "Üst";
                if (kp.Kapakli)
                {
                    // kapak levhası – başlık kaynağı (dört dikiş): kayma akısı Vz·Q/(2·Ix) + burulma T/(2·A0)
                    double bp = kp.KapakB, zc = kp.H / 2 - kp.KapakT / 2, Q = bp * kp.KapakT * zc, qq = 0; string kq = "—";
                    foreach (var kb in Dayanim)
                        foreach (var e in M.Elemanlar.Where(e => e.Tur == Tur.Baslik && e.Kiris == k))
                            foreach (bool j in new[] { false, true })
                            {
                                var q = Uc(F[kb][e.No], j);
                                double v = q.Vz * 1e3 * Q / kp.Ix / 2 + q.T * 1e6 / (2 * kp.A0);
                                if (v > qq) { qq = v; kq = kb.Ad; }
                            }
                    double aK = Math.Max(5, Math.Min(Math.Floor(0.7 * kp.KapakT), 8));
                    s.Kontroller.Add(new Kontrol($"{ad} kiriş kapak levhası – başlık kaynağı (4 dikiş, sürekli, dış yüzden yarım V, a = {aK:0}) q ≤ φ·0,6·FEXX·a", qq, 0.75 * 0.6 * Fexx * aK, "N/mm", kq));
                    s.D[$"aK{k}"] = aK; parca.Add($"{ad}: kapak levhası dikişi a = {aK:0} mm");
                    continue;
                }
                if (!kp.Kapali) continue;
                double vy = 0; string kv = "—";
                foreach (var kb in Dayanim)
                    foreach (var e in M.Elemanlar.Where(e => e.Tur == Tur.Baslik && e.Kiris == k))
                        foreach (bool j in new[] { false, true })
                        {
                            var q = Uc(F[kb][e.No], j);
                            double v = q.Vy * 1e3 * (kp.A / 2 * (kp.Bu - kp.E0)) / kp.Iy / 2 + q.T * 1e6 / (2 * kp.A0);
                            if (v > vy) { vy = v; kv = kb.Ad; }
                        }
                double aD = Math.Max(4, Math.Floor(0.7 * kp.Tf));
                s.Kontroller.Add(new Kontrol($"{ad} kiriş UPN birleşim dikişi (üst ve alt, sürekli, a = {aD:0}) q ≤ φ·0,6·FEXX·a", vy, 0.75 * 0.6 * Fexx * aD, "N/mm", kv));
                s.D[$"aD{k}"] = aD;
                parca.Add($"{ad}: dikiş a = {aD:0} mm");
            }
            s.Kesit = string.Join("; ", parca);
            return s;
        }

        // ------------------------------------------------------------------ mafsallı konsol bağlantısı: çift köşebent (kirişe atölyede kaynaklı, konsol gövdesine çift tesirli bulon)
        public double FinD => BulonCap(G.KonsolBulon);
        public (double B, double T) Kosebent { get { var s = (G.KonsolKosebent ?? "L80x8").ToUpperInvariant().TrimStart('L').Split('X'); return (double.TryParse(s[0], out var b) ? b : 80, s.Length > 1 && double.TryParse(s[1], out var t) ? t : 8); } }
        public double KosKenar => Math.Max(30, Math.Ceiling(1.5 * (FinD + 2) / 5) * 5);      // delik – kenar (≥ 1,5·d0)
        /// <summary>Bulon hattının kiriş ön yüzünden uzaklığı (köşebent sırtı yüzde): g = b − kenar payı.</summary>
        public double FinE => Kosebent.B - KosKenar;
        public double FinH => Math.Floor((M.Geo.HKok * 1000 - 2 * G.KonsolTf - 20) / 10) * 10;      // köşebent boyu (konsol başlıkları arası)
        public int FinN => Math.Max(2, Math.Min(4, (int)Math.Floor((FinH - 2 * KosKenar) / (3 * FinD)) + 1));
        public double FinP => FinN > 1 ? Math.Floor((FinH - 2 * KosKenar) / (FinN - 1) / 5) * 5 : 0;
        public double FinB => Kosebent.B;
        public bool KosBerkitme { get; private set; }
        private ElemanSonuc KonsolMafsalli()
        {
            var (kb, kt) = Kosebent;
            double d = FinD, d0 = d + 2, ab = Math.PI * d * d / 4, fnv = 0.45 * FubBulon, L = FinH, g = FinE, fy = M.Celik.Fy, fu = M.Celik.Fu, ek = KosKenar;
            int n = FinN; double p = FinP;
            var zs = Enumerable.Range(0, n).Select(i => (i - (n - 1) / 2.0) * p).ToList(); double sz2 = zs.Sum(z => z * z);
            var kokler = M.Elemanlar.Where(q => q.Tur == Tur.Konsol && q.I.S == 0).ToList();
            var s = new ElemanSonuc { Ad = "Konsol – kiriş bağlantısı (mafsallı: çift köşebent + bulon)", Kesit = $"2 × L{kb:0}x{kt:0}, L = {L:0}, {n} {G.KonsolBulon} {G.BulonSinifi} (çift tesirli)", Anahtar = "KonsolBag" };
            double tK = M.Orme ? 15 : M.KP[0].Kapali ? M.KP[0].Tw : M.KP[0].Tf, aw = KaynakA(kt, tK);
            double bMax = 0, vMax = 0, nMax = 0, nCek = 0, wMax = 0, oTor = 0, tTor = 0, qMax = 0; string kbn = "—", kv = "—", kw = "—", kn = "—", kTor = "—", kq = "—";
            foreach (var k in Dayanim)
                foreach (var el in kokler)
                {
                    var f = F[k][el.No];
                    double nn = Eksenel(f), v = Math.Abs(f[2]), vy = Math.Abs(f[1]), me = v * g / 1000;
                    double br = zs.Max(z => Math.Sqrt(Math.Pow(Math.Abs(nn) / n + me * 1000 * Math.Abs(z) / Math.Max(sz2, 1), 2) + Math.Pow(v / n, 2) + Math.Pow(vy / n, 2)));
                    if (br > bMax) { bMax = br; kbn = k.Ad; }
                    if (v > vMax) { vMax = v; kv = k.Ad; }
                    nMax = Math.Max(nMax, Math.Abs(nn)); if (nn > nCek) { nCek = nn; kn = k.Ad; }
                    // dışa dönük kanatların kirişe kaynağı: köşebent başına bir düşey dikiş (kanat ucunda) + üst/alt dönüşler; V, N ve V·b momenti
                    double lw = L + 2 * 0.5 * kb, fn = Math.Abs(nn) * 1e3 / (2 * lw) + 6 * v * 1e3 * kb / (2 * L * L), fv = v * 1e3 / (2 * lw), fw = Math.Sqrt(fn * fn + fv * fv);
                    if (fw > wMax) { wMax = fw; kw = k.Ad; }
                    // konsol burulması (Mx, konsol ekseni): bulon grubunda x doğrultusunda kuvvet çifti → bulon çekmesi, köşebent kanadı eğilmesi
                    double tq = Math.Abs(f[3]), tbt = sz2 > 0 ? tq * 1e3 * zs.Max(z => Math.Abs(z)) / sz2 : tq * 1e3 / Math.Max(p, 60);
                    double frv = br * 1e3 / (2 * ab), fntP = Math.Min(1.3 * 0.75 * FubBulon - 0.75 * FubBulon / (0.75 * fnv) * frv, 0.75 * FubBulon), ot = tbt / (0.75 * Math.Max(fntP, 1) * ab / 1e3);
                    if (ot > oTor) { oTor = ot; kTor = k.Ad; tTor = tbt; }
                    // konsol başlık – gövde kaynağı (kök kesitinde kayma akısı)
                    var ik = M.KonsolKesit(M.Geo.HKok); double qf = v * 1e3 * (G.KonsolB * G.KonsolTf * (ik.H - G.KonsolTf) / 2) / ik.Ix / 2;
                    if (qf > qMax) { qMax = qf; kq = k.Ad; }
                }
            s.Kontroller.Add(new Kontrol("Bulon çift tesirli kesme (V, N ve V·g etkisinde en zorlanan bulon) ≤ 2·φ·Fnv·Ab", bMax, 2 * 0.75 * fnv * ab / 1e3, "kN", kbn));
            s.Kontroller.Add(new Kontrol($"Konsol gövdesinde ezilme (tw = {G.KonsolTw:0}) ≤ φ·2,4·d·t·Fu", bMax, 0.75 * 2.4 * d * G.KonsolTw * fu / 1e3, "kN", kbn));
            s.Kontroller.Add(new Kontrol($"Köşebentlerde ezilme (2 × {kt:0}) ≤ φ·2,4·d·2t·Fu", bMax, 0.75 * 2.4 * d * 2 * kt * fu / 1e3, "kN", kbn));
            s.Kontroller.Add(new Kontrol("Köşebent brüt kesme akması V ≤ 1,0·0,6·Fy·2·L·t", vMax, 0.6 * fy * 2 * L * kt / 1e3, "kN", kv));
            s.Kontroller.Add(new Kontrol("Köşebent net kesme kopması V ≤ 0,75·0,6·Fu·2·(L − n·d0)·t", vMax, 0.75 * 0.6 * fu * 2 * (L - n * d0) * kt / 1e3, "kN", kv));
            double anv = (L - ek - (n - 0.5) * d0) * kt, ant = (ek - 0.5 * d0) * kt, agv = (L - ek) * kt;
            s.Kontroller.Add(new Kontrol("Köşebent blok kopma 2 × φ·[min(0,6·Fu·Anv; 0,6·Fy·Agv) + Fu·Ant]", vMax, 2 * 0.75 * (Math.Min(0.6 * fu * anv, 0.6 * fy * agv) + fu * ant) / 1e3, "kN", kv));
            double mKanat = nCek / 2 * (g - kt) / 1e3, mKap = 0.9 * fy * L * kt * kt / 4 / 1e6;
            KosBerkitme = mKanat > mKap || G.KonsolKosBerkitme;
            if (!KosBerkitme) s.Kontroller.Add(new Kontrol("Köşebent kanadı eğilmesi (eksenel çekme N) N/2·(g − t) ≤ φ·Fy·L·t²/4", mKanat, mKap, "kN·m", kn));
            else
            {
                // köşebentlerin üst ve alt uçlarında üçgen berkitme levhası (kanatlar arası, atölyede kaynaklı): çekme, bulon hattından köşebent gövde kanadı (derin kiriş) ile berkitmelere, oradan kirişe geçer
                double bs = kb - 15, ab2 = KaynakA(kt, tK), lwB = 2 * (bs - 15);
                s.Kontroller.Add(new Kontrol($"Uç berkitmesi PL{kt:0} çekme N/4 ≤ φ·Fy·(b − 15)·t", nCek / 4, 0.9 * fy * bs * kt / 1e3, "kN", kn));
                s.Kontroller.Add(new Kontrol($"Uç berkitmesi kaynakları (iki yanlı, {bs - 15:0} mm, a = {ab2:0.#}) N/4 ≤ φ·0,6·FEXX·a·L", nCek / 4, 0.75 * 0.6 * Fexx * ab2 * lwB / 1e3, "kN", kn));
                s.Kontroller.Add(new Kontrol("Köşebent gövde kanadı eğilmesi (berkitmeler arası, bulon çekmeleri) N/2·L/4 ≤ φ·Fy·t·b²/6", nCek / 2 * L / 4 / 1e3, 0.9 * fy * kt * kb * kb / 6 / 1e6, "kN·m", kn));
                s.Notlar.Add($"Konsolda çekme oluşan kombinasyonlarda (en büyük {nCek:0.0} kN) köşebentlerin dışa dönük kanadı tek başına yetmediğinden köşebent uçlarına üçgen berkitme levhası PL{kt:0} ({bs:0}×{bs:0}) konmuştur (atölyede, kirişe ve iki kanada kaynaklı).");
            }
            s.Kontroller.Add(new Kontrol("Konsol gövdesi net kesme (bulon hattı) V ≤ 0,75·0,6·Fu·(hw − n·d0)·tw", vMax, 0.75 * 0.6 * fu * (M.Geo.HKok * 1000 - 2 * G.KonsolTf - n * d0) * G.KonsolTw / 1e3, "kN", kv));
            s.Kontroller.Add(new Kontrol($"Köşebent – kiriş kaynağı (kanat ucu + dönüşler, a = {aw:0.#}) f ≤ φ·0,6·FEXX·a", wMax, 0.75 * 0.6 * Fexx * aw, "N/mm", kw));
            s.Kontroller.Add(new Kontrol($"Bulon çekmesi (konsol burulması, en büyük {tTor:0.0} kN) + çift tesirli kesme etkileşimi (ÇYTHYE 13.3.7)", oTor, 1, "", kTor));
            s.Kontroller.Add(new Kontrol("Köşebent kanadı eğilmesi (burulmadan bulon çekmesi) T·(g − t) ≤ φ·Fy·p·t²/4", tTor * (g - kt) / 1e3, 0.9 * fy * Math.Max(p, 2 * ek) * kt * kt / 4 / 1e6, "kN·m", kTor));
            double agw = Math.Max(3, Math.Floor(0.5 * G.KonsolTw));
            s.Kontroller.Add(new Kontrol($"Konsol başlık – gövde kaynağı (iki yanlı a = {agw:0}, kökte kayma akısı) q ≤ φ·0,6·FEXX·a", qMax, 0.75 * 0.6 * Fexx * agw, "N/mm", kq));
            s.Kontroller.Add(new Kontrol("Bulon aralığı ≥ 3d", 3 * d, n > 1 ? p : 3 * d, "mm", "—"));
            s.Kontroller.Add(new Kontrol("Delik – kenar uzaklığı ≥ 1,5·d0 (köşebent ucu ve kanat)", 1.5 * d0, Math.Min(ek, (L - (n - 1) * p) / 2), "mm", "—"));
            s.Kontroller.Add(new Kontrol("Bulon – köşebent sırtı ≥ somun / anahtar payı (g − t ≥ 1,25·d)", 1.25 * d, g - kt, "mm", "—"));
            s.Notlar.Add($"Mafsallı bağlantı: konsol kökünde moment aktarılmaz; konsol gergiyle taşınır. Köşebentler atölyede kirişin ön yüzüne kaynaklanır, konsol gövdesi şantiyede {n} {G.KonsolBulon} {G.BulonSinifi} bulonla (pul + somun, çift tesirli) bağlanır. Konsol ucu ile kiriş arasında 10 mm boşluk; delikler Ø{d0:0}.");
            s.D["z"] = g / 1000; s.D["af"] = 0; s.D["aw"] = aw; s.D["ag"] = Math.Max(3, Math.Floor(0.5 * G.KonsolTw)); s.D["n"] = n; s.D["p"] = p; s.D["e"] = g; s.D["hp"] = L; s.D["bp"] = kb; s.D["N"] = nMax; s.D["V"] = vMax;
            return s;
        }

        /// <summary>Mesnet levhası merkezi (y, m): kiriş kolon yüzüne sığıyorsa kolon ortasında (ankrajlar iki kenardan eşit uzakta).</summary>
        public double MesnetYc
        {
            get
            {
                double yc = -M.Geo.KolonD / 2, y0 = M.Geo.YOn - KirisBmax / 1000, y1 = M.Geo.YOn;
                return y0 >= -M.Geo.KolonD + 0.04 && y1 <= 0.0001 ? yc : (y0 + y1) / 2;
            }
        }
        public double BpMin => 2 * Math.Max(Math.Abs(M.Geo.YOn - MesnetYc), Math.Abs(M.Geo.YOn - KirisBmax / 1000 - MesnetYc)) * 1000 + 20;

        private ElemanSonuc KonsolBaglanti() => G.KonsolMafsal ? KonsolMafsalli() : M.Orme ? KonsolBulonlu() : KonsolKaynakli();
        private ElemanSonuc KonsolBulonlu()
        {
            double d = BulonCap(G.KonsolBulon), ab = Math.PI * d * d / 4, fub = FubBulon, fnt = 0.75 * fub, fnv = 0.45 * fub;
            double hp = KonsolLevhaH, bp = KonsolLevhaB, z = (hp - 100) / 1000, g = (bp - 80) / 1000, t = G.KonsolLevhaT;
            var s = new ElemanSonuc { Ad = "Konsol – örme kiriş bağlantısı (alın levhası + 4 bulon)", Kesit = $"PL {bp:0}×{hp:0}×{t:0}, 4 {G.KonsolBulon} {G.BulonSinifi}", Anahtar = "KonsolBag" };
            double tMax = 0, vMax = 0, oEt = 0, mMax = 0, nKok = 0; string kT = "—", kV = "—", kE = "—";
            var kokler = M.Elemanlar.Where(e => e.Tur == Tur.Konsol && e.I.S == 0).ToList();
            foreach (var k in Dayanim)
                foreach (var e in kokler)
                {
                    var f = F[k][e.No];
                    double n = Eksenel(f), m = Math.Abs(f[4]), v = Math.Sqrt(f[1] * f[1] + f[2] * f[2]), mz = Math.Abs(f[5]);
                    double tb = Math.Max(0, (m / z + n / 2) / 2 + mz / g / 2 / 2), vb = v / 4;
                    if (tb > tMax) { tMax = tb; kT = k.Ad; mMax = m; nKok = n; }
                    if (vb > vMax) { vMax = vb; kV = k.Ad; }
                    double frv = vb * 1e3 / ab, fntP = Math.Min(1.3 * fnt - fnt / (0.75 * fnv) * frv, fnt);
                    double o = tb <= 0 ? vb / (0.75 * fnv * ab / 1e3) : tb / (0.75 * Math.Max(fntP, 1e-6) * ab / 1e3);
                    if (o > oEt) { oEt = o; kE = k.Ad; }
                }
            s.Kontroller.Add(new Kontrol("Bulon çekmesi T ≤ φ·Fnt·Ab", tMax, 0.75 * fnt * ab / 1e3, "kN", kT));
            s.Kontroller.Add(new Kontrol("Bulon kesmesi V ≤ φ·Fnv·Ab", vMax, 0.75 * fnv * ab / 1e3, "kN", kV));
            s.Kontroller.Add(new Kontrol("Bulon çekme + kesme etkileşimi (ÇYTHYE 13.3.7)", oEt, 1, "", kE));
            s.Kontroller.Add(new Kontrol("Levhada ezilme V ≤ φ·2,4·d·t·Fu", vMax, 0.75 * 2.4 * d * t * M.Celik.Fu / 1e3, "kN", kV));
            // levha eğilmesi (kaldıraç etkisi olmadan gerekli kalınlık): t ≥ √(4·T·b' / (φ·p·Fu)), b' = bulon – başlık kaynağı, p = bulon başına levha genişliği
            double bb = 50 - d / 2, p = bp / 2, tGer = Math.Sqrt(4 * tMax * 1e3 * bb / (0.9 * p * M.Celik.Fu));
            s.Kontroller.Add(new Kontrol("Alın levhası kalınlığı t ≥ √(4·T·b′/(φ·p·Fu))", tGer, t, "mm", kT));
            // konsol başlık kaynağı: başlık kuvveti M/(h − tf) + N/2, iki yanlı köşe kaynağı
            double h = M.Geo.HKok * 1000, af = Math.Max(4, Math.Floor(0.7 * G.KonsolTf)), aw = Math.Max(3, Math.Floor(0.7 * G.KonsolTw));
            double fFl = mMax * 1e3 / (h - G.KonsolTf) + Math.Max(0, nKok) / 2, cFl = 0.75 * 0.6 * Fexx * af * (2 * G.KonsolB - G.KonsolTw) / 1e3;
            s.Kontroller.Add(new Kontrol($"Başlık – alın levhası kaynağı (a = {af:0} mm) Ffl ≤ φ·0,6·FEXX·a·L", fFl, cFl, "kN", kT));
            double vKok = 0; foreach (var k in Dayanim) foreach (var e in kokler) vKok = Math.Max(vKok, Math.Abs(F[k][e.No][2]));
            s.Kontroller.Add(new Kontrol($"Gövde – alın levhası kaynağı (a = {aw:0} mm) V ≤ φ·0,6·FEXX·a·2·hw", vKok, 0.75 * 0.6 * Fexx * aw * 2 * (h - 2 * G.KonsolTf) / 1e3, "kN", "—"));
            // başlık – gövde kaynağı (kayma akışı) q = V·Q/I
            var ik = M.KonsolKesit(M.Geo.HKok); double Q = G.KonsolB * G.KonsolTf * (h - G.KonsolTf) / 2, akis = vKok * 1e3 * Q / ik.Ix;
            double ag = Math.Max(3, Math.Floor(0.5 * G.KonsolTw));
            s.Kontroller.Add(new Kontrol($"Başlık – gövde kaynağı (iki yanlı a = {ag:0} mm) q ≤ φ·0,6·FEXX·2a", akis, 0.75 * 0.6 * Fexx * 2 * ag, "N/mm", "—"));
            s.D["d"] = d; s.D["z"] = z; s.D["T"] = tMax; s.D["Vb"] = vMax; s.D["M"] = mMax; s.D["af"] = af; s.D["aw"] = aw; s.D["ag"] = ag; s.D["hp"] = hp; s.D["bp"] = bp;
            return s;
        }

        public double KulakGen => Math.Max(3 * BulonCap(G.GergiPim) + 10, 70);
        private ElemanSonuc GergiBaglanti()
        {
            double d = BulonCap(G.GergiPim), d0 = d + 2, ab = Math.PI * d * d / 4, fnv = 0.45 * FubBulon, t = G.KulakT, fu = M.Celik.Fu, w = KulakGen;
            var (c, b, kc, kb) = GergiKuvvet(); double n = Math.Max(c, -b); string kn = c >= -b ? kc : kb;
            var s = new ElemanSonuc { Ad = "Gergi uç bağlantıları (çatal kulak + pim bulonu)", Kesit = $"2 × PL {w:0}×{t:0} kulak, {G.GergiPim} {G.BulonSinifi} pim", Anahtar = "GergiBag" };
            s.Kontroller.Add(new Kontrol("Pim bulonu çift tesirli kesme N ≤ 2·φ·Fnv·Ab", n, 2 * 0.75 * fnv * ab / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Kulaklarda ezilme N ≤ 2·φ·2,4·d·t·Fu", n, 2 * 0.75 * 2.4 * d * t * fu / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Gergi ucu levhasında ezilme N ≤ φ·2,4·d·t·Fu", n, 0.75 * 2.4 * d * t * fu / 1e3, "kN", kn));
            s.Kontroller.Add(new Kontrol("Kulak net kesitte kopma N ≤ 2·φ·Fu·(w − d0)·t", c, 2 * 0.75 * fu * (w - d0) * t / 1e3, "kN", kc));
            s.Kontroller.Add(new Kontrol("Kulak kenar mesafesi ≥ 1,5·d0 (delik – kenar)", 1.5 * d0, w / 2, "mm", "—"));
            double a = Math.Max(4, Math.Floor(0.7 * t)), lk = 2 * (w + 40);
            s.Kontroller.Add(new Kontrol($"Kulak – levha kaynağı (a = {a:0} mm, 2 kulak × 2 yan) N ≤ φ·0,6·FEXX·a·L", n, 0.75 * 0.6 * Fexx * a * 2 * lk / 1e3, "kN", kn));
            if (G.Gergi == GergiTuru.Boru)
            {
                double ar = Math.Max(3, Math.Floor(0.7 * M.GergiBoru.T)), lr = 4 * 2 * M.GergiBoru.D;
                s.Kontroller.Add(new Kontrol($"Boru – uç levhası kaynağı (a = {ar:0} mm, 4 × 2D) N ≤ φ·0,6·FEXX·a·L", n, 0.75 * 0.6 * Fexx * ar * lr / 1e3, "kN", kn));
            }
            s.D["d"] = d; s.D["w"] = w; s.D["N"] = n;
            return s;
        }

        public static double KaynakA(double t1, double t2) => Math.Max(3, Math.Floor(1.4 * Math.Min(t1, t2)) / 2);
        private ElemanSonuc Kaynaklar()
        {
            var s = new ElemanSonuc { Ad = "Örme kiriş kaynakları (atölye, çevre köşe kaynağı)", Anahtar = "Kaynak" };
            var parca = new List<string>();
            for (int k = 0; k < 2; k++)
            {
                string ad = k == 0 ? "Alt" : "Üst";
                var bs = M.Baslik[k].Kutu; var og = M.Orgu[k].Kutu;
                double aO = KaynakA(og.T, bs.T), aB = KaynakA(bs.T, 15);
                double nO = 0, nB = 0; string kO = "—", kB = "—";
                foreach (var kk in Dayanim)
                {
                    foreach (var e in M.Elemanlar.Where(e => e.Tur == Tur.Orgu && e.Kiris == k)) { double v = Math.Abs(Eksenel(F[kk][e.No])) + 0; if (v > nO) { nO = v; kO = kk.Ad; } }
                    foreach (var d in M.Dugumler.Where(d => d.Kiris == k && (d.Ix == 0 || d.Ix == M.KirisX[k].Count - 1)))
                    {
                        var r = R[kk]; double v = Math.Sqrt(Math.Pow(r[d.No * 6], 2) + Math.Pow(r[d.No * 6 + 1], 2) + Math.Pow(r[d.No * 6 + 2], 2));
                        if (v > nB) { nB = v; kB = kk.Ad; }
                    }
                }
                double cevO = 2 * (og.H + og.B) * 1.0, cevB = 2 * (bs.H + bs.B);
                s.Kontroller.Add(new Kontrol($"{ad} kiriş örgü – başlık kaynağı (a = {aO:0.#} mm, çevre) N ≤ φ·0,6·FEXX·a·L", nO, 0.75 * 0.6 * Fexx * aO * cevO / 1e3, "kN", kO));
                s.Kontroller.Add(new Kontrol($"{ad} kiriş başlık – mesnet levhası kaynağı (a = {aB:0.#} mm, çevre) R ≤ φ·0,6·FEXX·a·L", nB, 0.75 * 0.6 * Fexx * aB * cevB / 1e3, "kN", kB));
                s.D[$"aO{k}"] = aO; s.D[$"aB{k}"] = aB;
                parca.Add($"{ad}: örgü a = {aO:0.#}, başlık a = {aB:0.#} mm");
            }
            s.Kesit = string.Join("; ", parca);
            return s;
        }

        // ------------------------------------------------------------------ mesnet: kolon yan yüzüne levha + kimyasal ankraj (ACI 318-19 Bölüm 17)
        public sealed record MesnetKuvvet(string Ad, string Komb, double N, double Vy, double Vz, double Mx, double My, double Mz);

        /// <summary>Dört mesnette (alt / üst kiriş × sol / sağ kolon) levha merkezine indirgenmiş kuvvetler. N: kolondan çekme (+).</summary>
        public List<MesnetKuvvet> MesnetKuvvetleri(IEnumerable<Komb> kombler, Func<Komb, double[]> tepki)
        {
            var r = new List<MesnetKuvvet>();
            for (int k = 0; k < 2; k++)
                foreach (bool sag in new[] { false, true })
                {
                    int ix = sag ? M.KirisX[k].Count - 1 : 0; double yc = MesnetYc, zc = (M.ZBot(k) + M.ZTop(k)) / 2;
                    string ad = $"{(k == 0 ? "Alt" : "Üst")} kiriş – {(sag ? M.Geo.KolonSag : M.Geo.KolonSol)} ({(sag ? "sağ" : "sol")})";
                    foreach (var kb in kombler)
                    {
                        var t = tepki(kb); double n = 0, vy = 0, vz = 0, mx = 0, my = 0, mz = 0;
                        foreach (var d in Enumerable.Range(0, 4).Select(q => M.KirisDugum[k][ix, q]).Distinct())
                        {
                            double rx = t[d.No * 6], ry = t[d.No * 6 + 1], rz = t[d.No * 6 + 2]; mx += t[d.No * 6 + 3];
                            double dy = d.P.Y - yc, dz = d.P.Z - zc;
                            n += sag ? rx : -rx; vy += ry; vz += rz; mx += dy * rz - dz * ry; my += dz * rx; mz += dy * rx;
                        }
                        if (!M.Orme) { double ex = MesnetEx / 1000 * (sag ? -1 : 1); my += vz * ex; mz += vy * ex; }   // yan levha bulon hattı – levha yüzü dış merkezliği
                        r.Add(new MesnetKuvvet(ad, kb.Ad, n, vy, vz, mx, my, mz));
                    }
                }
            return r;
        }

        public double KolonMerkezKaymasi => Math.Abs(MesnetYc - (-M.Geo.KolonD / 2)) * 1000;
        public double KenarMesafe(AnkrajDuzeni z) => M.Geo.KolonD * 1000 / 2 - KolonMerkezKaymasi - z.Sy / 2;
        public static double HefOto(double d) => Math.Clamp(Math.Round(10 * d / 10) * 10, 80, 250);

        public double BpMinK(int k) => 2 * Math.Max(Math.Abs(M.Geo.YOn - MesnetYc), Math.Abs(M.Geo.YOn - M.KirisB(k) - MesnetYc)) * 1000 + 20 + (M.Orme ? 0 : 2 * YanLevhaT + 20);
        private List<AnkrajDuzeni> Adaylar(int k)
        {
            var r = new List<AnkrajDuzeni>(); double hk = M.KirisH(k) * 1000, wk = M.KirisB(k) * 1000;
            foreach (double d in new[] { 12.0, 16, 20, 24 })
                foreach (int nr in new[] { 2, 3, 4 })
                    foreach (int nc in new[] { 2, 3 })
                        foreach (double ext in new[] { 100.0, 150, 200 })
                            foreach (double sy in new[] { 200.0, 250, 300, 350, 400 })
                                foreach (double t in new[] { 12.0, 15, 20, 25, 30 })
                                foreach (double hf in G.Hef > 0 ? new[] { G.Hef } : new[] { HefOto(d), Math.Min(15 * d, 300) })
                                {
                                    double e = AnkrajDuzeni.KenarPayi(d);
                                    var a = new AnkrajDuzeni { D = d, Nr = nr, Nc = nc, Ext = ext, Sy = sy, T = t, Hef = hf };
                                    a.Bp = Math.Max(BpMinK(k), sy + 2 * e); a.Hp = hk + 2 * ext;
                                    if (a.Bp > M.Geo.KolonD * 1000 + 1e-6) continue;
                                    if (nc == 3 && sy / 2 < 6 * d) continue;
                                    if (nr == 4 && ext < e + Math.Max(6 * d, 80) + 25) continue;                         // iki sıra kirişin üstünde / altında
                                    if (nr == 3 && !M.Orme && sy / 2 - AnkrajVidaDetayi.Somun(d).S < wk / 2 + YanLevhaT + 10) continue;   // orta sıra kiriş ucunun arkasında kalmamalı
                                    a.Maliyet = a.Adet * (1.0 + 0.012 * a.Hef * d / 12) + a.Bp * a.Hp * t * 7.85e-6 * 1.5;
                                    r.Add(a);
                                }
            return r.OrderBy(a => a.Maliyet).ToList();
        }

        private void MesnetTasarla()
        {
            for (int k = 0; k < 2; k++)
            {
                var kuv = MesnetKuvvetleri(Dayanim, kb => R[kb]).Where(q => q.Ad.StartsWith(k == 0 ? "Alt" : "Üst")).ToList();
                string ad = k == 0 ? "Alt kiriş mesnetleri (kolon yüzüne levha + kimyasal ankraj)" : "Üst kiriş mesnetleri (kolon yüzüne levha + kimyasal ankraj)";
                AnkrajDuzeni sec = null; ElemanSonuc son = null;
                if (!G.AnkrajOto)
                {
                    double d = BulonCap("M" + G.AnkrajCap); int nr = int.TryParse(G.AnkrajSira, out var v) ? v : 2;
                    sec = new AnkrajDuzeni { D = d, Nr = nr, Nc = 2, T = G.LevhaT, Ext = 100, Hef = G.Hef > 0 ? G.Hef : HefOto(d) };
                    sec.Hp = M.KirisH(k) * 1000 + 200; sec.Bp = Math.Min(M.Geo.KolonD * 1000 - 100, Math.Max(Math.Max(M.KirisB(k) * 1000, BpMinK(k)), 300)); sec.Sy = sec.Bp - 2 * AnkrajDuzeni.KenarPayi(d);
                    son = Ankraj(ad, kuv, sec);
                    if (!son.Yeterli) { var o = Adaylar(k).FirstOrDefault(c => Ankraj(ad, kuv, c).Yeterli); son.Notlar.Add(o != null ? $"Öneri: {o.Tanim}, ankraj aralığı {o.Sy:0} mm yeterlidir (\"Ankraj düzeni otomatik\")." : "Öneri: standart düzenlerin hiçbiri yetmiyor; kolon yüzüne sargı (kuşak) levhası düşünülmelidir."); }
                }
                else
                {
                    var aday = Adaylar(k);
                    foreach (bool sargi in new[] { false, true })
                    {
                        if (sargi && son != null && son.Yeterli) break;
                        foreach (var c0 in aday)
                        {
                            var c = c0;
                            if (sargi) { c = new AnkrajDuzeni { D = c0.D, Nr = c0.Nr, Nc = c0.Nc, Ext = c0.Ext, Sy = c0.Sy, T = c0.T, Hef = c0.Hef, Hp = c0.Hp, Bp = M.Geo.KolonD * 1000, Sargi = true }; }
                            var r = Ankraj(sargi ? ad.Replace("levha + kimyasal ankraj", "sargı levhası + kimyasal ankraj") : ad, kuv, c);
                            if (r.Yeterli) { sec = c; son = r; break; }
                            if (son == null || r.Oran < son.Oran) { sec = c; son = r; }
                        }
                    }
                    if (!son.Yeterli) son.Notlar.Add("Standart levha / ankraj düzenleri ve sargı levhası yetmiyor; kolon ucunda çelik kuşak (dört yüzü saran) gereklidir.");
                }
                son.Anahtar = k == 0 ? "MesnetAlt" : "MesnetUst"; son.D["k"] = k;
                Duzenler[k] = sec; Mesnetler[k] = son;
            }
        }

        private ElemanSonuc Ankraj(string ad, List<MesnetKuvvet> kuv0, AnkrajDuzeni z)
        {
            // sargı levhasında Vy kolon yüzüne ezilmeyle aktarılır; ankrajlar yalnız N, Vz ve momentleri taşır
            var kuv = z.Sargi ? kuv0.Select(q => q with { Vy = 0 }).ToList() : kuv0;
            var s = new ElemanSonuc { Ad = ad, Kesit = z.Tanim };
            double d = z.D, ab = Math.PI * d * d / 4, fub = FubAnkraj, fnt = 0.75 * fub, fnv = 0.45 * fub, fck = Fck, hef = z.Hef, tau = KimyasalHarclar.Bul(G.KimyasalHarc).Tau;
            const double phiS = 0.75, phiN = 0.65, phiV = 0.70, kc = 7;
            var poz = z.Konumlar(KirisHmax).ToList(); int n = poz.Count;
            double sz2 = poz.Sum(p => p.Z * p.Z), sy2 = poz.Sum(p => p.Y * p.Y), sr2 = sz2 + sy2;
            double ca = KenarMesafe(z), caFar = ca + z.Sy, ha = M.Geo.KolonG * 1000, sz = poz.Max(p => p.Z) - poz.Min(p => p.Z);
            int nCol = z.Nc, nRow = z.Nr;
            // çekme: koni (17.6.2) ve aderans (17.6.5), kolonun iki yan kenarı (y) etkili
            double nb = kc * Math.Sqrt(fck) * Math.Pow(hef, 1.5);
            double c15 = 1.5 * hef, wY = Math.Min(c15, ca) * 2 + z.Sy, wZ = 2 * c15 + sz;
            double anc = wY * wZ, anco = 9 * hef * hef, psiEd = ca < c15 ? 0.7 + 0.3 * ca / c15 : 1;
            double ncbg = anc / anco * psiEd * nb / 1e3;
            double cNa = 10 * d * Math.Sqrt(tau / 7.6), nba = tau * Math.PI * d * hef;
            double anaY = Math.Min(cNa, ca) * 2 + Math.Min(z.Sy, 2 * cNa) * 1, anaZ = 2 * cNa + Math.Min(sz, 2 * cNa * (nRow - 1));
            double psiEdNa = ca < cNa ? 0.7 + 0.3 * ca / cNa : 1;
            double nag = Math.Min(anaY * anaZ / (4 * cNa * cNa), n) * psiEdNa * nba / 1e3;
            // kesme: kenara dik (y) — durum 1 yakın sütun (payı), durum 2 uzak sütun (tamamı); kenara paralel (z) 2 × dik (17.7.2.1)
            double le = Math.Min(hef, 8 * d);
            double Vb(double c1) => Math.Min(0.6 * Math.Pow(le / d, 0.2) * Math.Sqrt(d) * Math.Sqrt(fck) * Math.Pow(c1, 1.5), 3.7 * Math.Sqrt(fck) * Math.Pow(c1, 1.5));
            double Vcbg(double c1) { double av = (2 * 1.5 * c1 + sz) * Math.Min(1.5 * c1, ha), avo = 4.5 * c1 * c1; double psiH = Math.Max(1, Math.Sqrt(1.5 * c1 / ha)); return av / avo * psiH * Vb(c1) / 1e3; }
            double vYak = Vcbg(ca), vUzak = Vcbg(caFar);
            double vcp = (hef >= 65 ? 2 : 1) * Math.Min(ncbg, nag);
            double tMax = 0, vMax = 0, oSt = 0, oKoni = 0, oAd = 0, oVy = 0, oVz = 0, oV = 0, oEt = 0, oPr = 0, lev = 0, nGr = 0, vYmax = 0, vZmax = 0;
            string kT = "—", kV = "—", kS = "—", kK = "—", kA = "—", kVy = "—", kVz = "—", kE = "—", kP = "—", kL = "—";
            double ase = 0.78 * ab, futa = Math.Min(fub, 860), phiRnt = 0.75 * ase * futa / 1e3, phiRnv = 0.65 * 0.6 * ase * futa / 1e3;   // ACI 17.6.1 / 17.7.1 (Ase ≈ 0,78·Ab)
            var deprem = new HashSet<string>(Dayanim.Where(c => c.C[7] != 0 || c.C[8] != 0 || c.C[9] != 0).Select(c => c.Ad));
            double phiNba1 = phiN * tau * Math.PI * d * hef / 1e3, tSur = 0; string kSur = "—";
            double ec = Math.Max(z.Ext - AnkrajDuzeni.KenarPayi(d), 20);   // ankraj – kiriş başlığı (levha konsolu)
            foreach (var q in kuv)
            {
                double tg = 0, tm = 0, vm = 0;
                foreach (var p in poz)
                {
                    double t = q.N / n + Math.Abs(q.My) * Math.Abs(p.Z) / Math.Max(sz2, 1e-9) * 1000 + Math.Abs(q.Mz) * Math.Abs(p.Y) / Math.Max(sy2, 1e-9) * 1000;
                    t = Math.Max(0, t); tg += t; tm = Math.Max(tm, t);
                    double vy = q.Vy / n - q.Mx * p.Z / sr2 * 1000, vz = q.Vz / n + q.Mx * p.Y / sr2 * 1000;
                    vm = Math.Max(vm, Math.Sqrt(vy * vy + vz * vz));
                }
                if (tm > tMax) { tMax = tm; kT = q.Komb; }
                if (vm > vMax) { vMax = vm; kV = q.Komb; }
                double o = Math.Pow(tm / phiRnt, 5.0 / 3) + Math.Pow(vm / phiRnv, 5.0 / 3);                 // ACI R17.8 (5/3 üssü)
                if (o > oSt) { oSt = o; kS = q.Komb; }
                double ds = deprem.Contains(q.Komb) ? 0.75 : 1.0;                                             // ACI 17.10.5.4: depremde beton çekme dayanımları × 0,75
                if (q.Komb == "Y1" && tm > tSur) { tSur = tm; kSur = q.Komb; }                                // kalıcı yük (1,4G) altında sürekli çekme
                double ok = tg / (phiN * ds * ncbg), oa = tg / (phiN * ds * nag);
                if (ok > oKoni) { oKoni = ok; kK = q.Komb; nGr = tg; }
                if (oa > oAd) { oAd = oa; kA = q.Komb; }
                double vy1 = Math.Abs(q.Vy) + Math.Abs(q.Mx) * (sz / 2) / Math.Max(sr2, 1e-9) * 1000 * n / 2, vz1 = Math.Abs(q.Vz) + Math.Abs(q.Mx) * (z.Sy / 2) / Math.Max(sr2, 1e-9) * 1000 * n / 2;
                double ry = Math.Max(vy1 / nCol / (phiV * vYak), vy1 / (phiV * vUzak)), rz = vz1 / nCol / (phiV * 2 * vYak);
                if (ry > oVy) { oVy = ry; kVy = q.Komb; vYmax = vy1; }
                if (rz > oVz) { oVz = rz; kVz = q.Komb; vZmax = vz1; }
                double rv = ry + rz; if (rv > oV) oV = rv;
                double rp = Math.Sqrt(q.Vy * q.Vy + q.Vz * q.Vz) / (phiV * vcp); if (rp > oPr) { oPr = rp; kP = q.Komb; }
                double on = Math.Max(ok, oa), ovv = Math.Max(rv, rp);
                double et = on <= 0.2 || ovv <= 0.2 ? Math.Max(on, ovv) : (on + ovv) / 1.2;
                if (et > oEt) { oEt = et; kE = q.Komb; }
                double ml = tm * ec / 1000; if (ml > lev) { lev = ml; kL = q.Komb; }
            }
            double bEff = Math.Min(z.Bp / nCol, 2.5 * ec + d);
            double phiMpl = 0.9 * M.Celik.Fy * bEff * z.T * z.T / 4 / 1e6;
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme Nua ≤ φ·Ase·futa (ACI 17.6.1, φ = 0,75)", tMax, phiRnt, "kN", kT));
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – kesme Vua ≤ φ·0,6·Ase·futa (ACI 17.7.1, φ = 0,65)", vMax, phiRnv, "kN", kV));
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme + kesme (N/φNsa)^5/3 + (V/φVsa)^5/3 ≤ 1 (ACI R17.8)", oSt, 1, "", kS));
            s.Kontroller.Add(new Kontrol("Kalıcı yük altında sürekli çekme Nua,s ≤ 0,55·φ·Nba (ACI 17.5.2.2, 1,4G)", tSur, 0.55 * phiNba1, "kN", kSur));
            s.Notlar.Add("Deprem kombinasyonlarında beton koni ve aderans çekme dayanımları 0,75 ile azaltılmıştır (ACI 17.10.5.4). Ankraj çeliği: Ase ≈ 0,78·Ab, futa ≤ min(Fub; 860 MPa).");
            s.Kontroller.Add(new Kontrol("Beton koni kopması ΣN ≤ φNcbg (ACI 17.6.2, kenar etkili)", oKoni, 1, "", kK));
            s.Kontroller.Add(new Kontrol("Aderans ΣN ≤ φNag (ACI 17.6.5)", oAd, 1, "", kA));
            s.Kontroller.Add(new Kontrol("Kolon kenarına doğru kesme kopması (ACI 17.7.2, yakın / uzak sütun)", oVy, 1, "", kVy));
            s.Kontroller.Add(new Kontrol("Kenara paralel (düşey) kesme kopması (ACI 17.7.2.1c)", oVz, 1, "", kVz));
            s.Kontroller.Add(new Kontrol("Kaldıraçlı kopma V ≤ φVcpg (ACI 17.7.3)", oPr, 1, "", kP));
            s.Kontroller.Add(new Kontrol("Beton çekme + kesme etkileşimi (ACI 17.8)", oEt, 1, "", kE));
            s.Kontroller.Add(new Kontrol("Levha eğilmesi (ankraj çekmesi, konsol kolu)", lev, phiMpl, "kN·m", kL));
            s.Kontroller.Add(new Kontrol("Kolon kenarına uzaklık ca ≥ 6d (ACI 17.9.2)", 6 * d, ca, "mm", "—"));
            s.Kontroller.Add(new Kontrol("Ankraj aralığı ≥ 6d", 6 * d, Math.Min(z.Nc == 3 ? z.Sy / 2 : z.Sy, z.Nr == 3 ? sz / 2 : z.Nr == 4 ? Math.Max(6 * d, 80) : sz), "mm", "—"));
            s.Kontroller.Add(new Kontrol("Gömme derinliği 4d ≤ hef ≤ 20d", Math.Max(4 * d, 60), hef, "mm", "—"));
            if (!z.Sargi) s.Kontroller.Add(new Kontrol("Levha kolon yüzüne sığar B ≤ kolon genişliği", z.Bp, M.Geo.KolonD * 1000, "mm", "—"));
            if (z.Sargi)
            {
                double vyM = 0; string kvy = "—";
                foreach (var q in kuv0) if (Math.Abs(q.Vy) > vyM) { vyM = Math.Abs(q.Vy); kvy = q.Komb; }
                double wc = z.SargiB - 20, a1 = wc * z.Hp, aS = KaynakA(z.T, z.T);
                s.Kontroller.Add(new Kontrol($"Sargı kanadında beton ezilmesi Vy ≤ φ·0,85·fck·A1 (φ = 0,65, A1 = {wc:0}×{z.Hp:0})", vyM, 0.65 * 0.85 * fck * a1 / 1e3, "kN", kvy));
                s.Kontroller.Add(new Kontrol($"Sargı kanadı eğilmesi (yayılı basınç, kol {wc:0} mm) Vy·b/2 ≤ φ·Fy·Hp·t²/4", vyM * wc / 2 / 1e3, 0.9 * M.Celik.Fy * z.Hp * z.T * z.T / 4 / 1e6, "kN·m", kvy));
                s.Kontroller.Add(new Kontrol($"Sargı kanadı – mesnet levhası köşe kaynağı (a = {aS:0.#}, boy {z.Hp:0})", vyM, 0.75 * 0.6 * Fexx * aS * z.Hp / 1e3, "kN", kvy));
                s.Notlar.Add($"Sargı (U) levhası: mesnet levhası kolonun ön ve arka yüzüne {z.SargiB:0} mm dönen iki kanatla kolonu sarar; cepheye dik yatay kuvvet (en büyük {vyM:0.0} kN) kanatlardan beton yüzüne ezilmeyle aktarılır, ankrajlar bu kuvveti taşımaz. Kanatlar ile beton arasına montajda tesviye harcı / şim konur (boşluk bırakılmaz).");
            }
            s.D["ca"] = ca; s.D["caFar"] = caFar; s.D["Nb"] = nb / 1e3; s.D["Ncbg"] = ncbg; s.D["ANc"] = anc; s.D["ANco"] = anco; s.D["psiEd"] = psiEd; s.D["cNa"] = cNa; s.D["Nba"] = nba / 1e3; s.D["Nag"] = nag;
            s.D["Vyak"] = vYak; s.D["Vuzak"] = vUzak; s.D["Vcp"] = vcp; s.D["T"] = tMax; s.D["V"] = vMax; s.D["Ngrup"] = nGr; s.D["Vy"] = vYmax; s.D["Vz"] = vZmax; s.D["hef"] = hef; s.D["tau"] = tau; s.D["fck"] = fck; s.D["ha"] = ha; s.D["ec"] = ec;
            return s;
        }

        // ------------------------------------------------------------------ öneri / çöz
        private static IEnumerable<Kesit> Kutular(double minH, double maxH) => Kesit.Kutular.Where(k => k.Kutu.Kare && k.H >= minH && k.H <= maxH && k.Tw >= 2.5).OrderBy(k => k.G);

        /// <summary>Her eleman grubunda kontrolleri sağlayan en hafif kesit (ikili arama; her deneme tam hesap).</summary>
        public static MarkizGirdi Oner(Altlik a, MarkizGirdi kaynak, out List<string> degisen, bool yalnizYetersiz = false)
        {
            var g = kaynak.Kopya(); var dg = new List<string>(); degisen = dg;
            var ilk = new MarkizHesap(a, g);
            bool Yeter(MarkizHesap h, string anahtar) => h.Tumu.Where(e => e.Anahtar == anahtar).All(e => e.Yeterli);
            void Ara<T>(string ad, string anahtar, List<T> aday, Func<T, string> yaz, Func<MarkizGirdi, string> oku, Action<MarkizGirdi, T> ata, bool artir = false)
            {
                if (aday.Count == 0) return;
                if (artir) { int cur = aday.FindIndex(t => yaz(t) == oku(g)); if (cur >= 0) aday = aday.Skip(cur + 1).ToList(); if (aday.Count == 0) { dg.Add($"{ad}: daha büyük kesit yok"); return; } }
                int lo = 0, hi = aday.Count - 1, iyi = -1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) / 2; var d = g.Kopya(); ata(d, aday[mid]);
                    MarkizHesap h; try { h = new MarkizHesap(a, d); } catch { lo = mid + 1; continue; }
                    if (Yeter(h, anahtar)) { iyi = mid; hi = mid - 1; } else lo = mid + 1;
                }
                if (iyi < 0) { dg.Add($"{ad}: listede yeterli kesit yok"); return; }
                string once = oku(g); ata(g, aday[iyi]);
                if (once != oku(g)) dg.Add($"{ad}: {once} → {oku(g)}");
            }
            double hk = (kaynak.KirisYukseklik > 0 ? kaynak.KirisYukseklik : !double.IsNaN(a.KirisYukseklik) ? a.KirisYukseklik : 0.30) * 1000;
            var bas = Kutular(60, Math.Min(150, hk / 2.5)).ToList(); var org = Kutular(40, 80).ToList();
            var asik = Kesit.Kutular.Where(k => k.H >= 40 && k.H <= 120 && k.Tw >= 2.5).OrderBy(k => k.G).ToList();
            var kons = new List<(double B, double Tf, double Tw)>();
            foreach (var b in new[] { 100.0, 120, 140, 160, 180, 200 }) foreach (var tf in new[] { 8.0, 10, 12, 15, 20 }) foreach (var tw in new[] { 6.0, 8, 10, 12 }) if (b / (2 * tf) <= 12 && tw <= tf && tw >= tf / 2) kons.Add((b, tf, tw));
            kons = kons.OrderBy(k => 2 * k.B * k.Tf + 200 * k.Tw).ToList();
            string KAd((double B, double Tf, double Tw) k) => $"b{k.B:0} tf{k.Tf:0} tw{k.Tw:0}";
            var gruplar = new List<(string Anahtar, Action<bool> Calis)>
            {
                ("AltBaslik", ar => Ara("Alt kiriş başlık", "AltBaslik", bas, k => k.Ad, q => q.AltBaslik, (q, k) => q.AltBaslik = k.Ad, ar)),
                ("AltOrgu", ar => Ara("Alt kiriş örgü", "AltOrgu", org, k => k.Ad, q => q.AltOrgu, (q, k) => q.AltOrgu = k.Ad, ar)),
                ("UstBaslik", ar => Ara("Üst kiriş başlık", "UstBaslik", bas, k => k.Ad, q => q.UstBaslik, (q, k) => q.UstBaslik = k.Ad, ar)),
                ("UstOrgu", ar => Ara("Üst kiriş örgü", "UstOrgu", org, k => k.Ad, q => q.UstOrgu, (q, k) => q.UstOrgu = k.Ad, ar)),
                ("Asik", ar => Ara("Aşık", "Asik", asik, k => k.Ad, q => q.AsikProfil, (q, k) => q.AsikProfil = k.Ad, ar)),
                ("Capraz", ar => { if (g.YatayCapraz) Ara("Yatay çapraz", "Capraz", new[] { "12", "16", "20", "24", "27", "30" }.ToList(), k => k, q => q.CaprazCap, (q, k) => q.CaprazCap = k, ar); }),
                ("Konsol", ar => Ara("Konsol", "Konsol", kons, KAd, q => $"b{q.KonsolB:0} tf{q.KonsolTf:0} tw{q.KonsolTw:0}", (q, k) => { q.KonsolB = k.B; q.KonsolTf = k.Tf; q.KonsolTw = k.Tw; }, ar)),
                ("Gergi", ar => { if (g.Gergi == GergiTuru.Boru) Ara("Gergi borusu", "Gergi", Boru.Liste.ToList(), k => k.Ad, q => q.GergiBoru, (q, k) => q.GergiBoru = k.Ad, ar);
                                  else Ara("Gergi çubuğu", "Gergi", new[] { "16", "20", "24", "27", "30", "36" }.ToList(), k => k, q => q.GergiCubukCap, (q, k) => q.GergiCubukCap = k, ar); }),
            };
            List<KirisProfil> kirListe = null;
            if (!g.Orme)
            {
                // dolu gövdeli kiriş: çizimdeki kiriş zarfı yüksekliğine ve kolon genişliğine sığan profiller (ağırlık sırasıyla)
                double kd = (kaynak.KolonDerinlik > 0 ? kaynak.KolonDerinlik : !double.IsNaN(a.KolonDerinlik) ? a.KolonDerinlik : 0.60) * 1000;
                bool yatay = g.HeYatay && g.Tip != KirisTipi.Kutu2U;
                var kir = KirisProfil.Liste(g.Tip).Select(p => yatay ? p.Dondur() : p).Where(p => p.H <= hk + 1 && p.B <= kd - 100).OrderBy(p => p.G).ToList();
                if (yatay) kir = kir.SelectMany(p => new[] { 0.0, 12, 15, 20 }.Where(t => t == 0 || KirisProfil.KapakUygun(p.KapakB, t, 355)).Select(t => p.Kapat(t))).OrderBy(p => p.G).ToList();
                string KY(KirisProfil p) => p.Ad + "|" + p.KapakT.ToString("0");
                kirListe = kir;
                gruplar.RemoveAll(q => q.Anahtar is "AltBaslik" or "AltOrgu" or "UstBaslik" or "UstOrgu");
                gruplar.Insert(0, ("UstKiris", ar => Ara("Üst kiriş", "UstKiris", kir, KY, q => q.UstKiris + "|" + q.UstKapakT.ToString("0"), (q, k) => { q.UstKiris = k.Ad; q.UstKapakT = k.KapakT; }, ar)));
                gruplar.Insert(0, ("AltKiris", ar => Ara("Alt kiriş", "AltKiris", kir, KY, q => q.AltKiris + "|" + q.AltKapakT.ToString("0"), (q, k) => { q.AltKiris = k.Ad; q.AltKapakT = k.KapakT; }, ar)));
            }
            if (!yalnizYetersiz) for (int tur = 0; tur < 2; tur++) foreach (var q in gruplar) q.Calis(false);
            // gruplar birbirini etkiler (gergi – üst kiriş – konsol): kalan yetersizler yalnız büyütülerek giderilir
            for (int tur = 0; tur < 6; tur++)
            {
                var h = new MarkizHesap(a, g);
                var eksik = gruplar.Where(q => !Yeter(h, q.Anahtar)).ToList();
                if (eksik.Count == 0) break;
                foreach (var q in eksik) q.Calis(true);
            }
            // markiz ucu toplam sehimi: en verimli tek adım büyütme (azalan sehim / artan ağırlık) ile giderilir
            for (int adim = 0; adim < 20; adim++)
            {
                var h = new MarkizHesap(a, g);
                if (h.Tumu.Where(e => e.Anahtar == "UcSehim").All(e => e.Yeterli)) break;
                double w0 = h.M.GCelik, s0 = h.SehimUc, enIyi = 0; MarkizGirdi sec = null; string secAd = null;
                foreach (var q in gruplar.Where(q => q.Anahtar is "Gergi" or "Konsol" or "AltBaslik" or "UstBaslik"))
                {
                    var yedek = g; g = g.Kopya(); var once = dg.Count;
                    q.Calis(true);
                    var aday = g; g = yedek; dg.RemoveRange(once, dg.Count - once);
                    MarkizHesap hh; try { hh = new MarkizHesap(a, aday); } catch { continue; }
                    double fayda = (s0 - hh.SehimUc) / Math.Max(hh.M.GCelik - w0, 0.05);
                    if (fayda > enIyi) { enIyi = fayda; sec = aday; secAd = q.Anahtar; }
                }
                // kirişlerde daha ağır sonraki 8 aday (kapaklı / kapaksız) ayrıca denenir: düşey ve yatay rijitlik ağırlıkla tekdüze artmaz
                if (kirListe != null)
                    foreach (int k in new[] { 0, 1 })
                    {
                        string mevcut = (k == 0 ? g.AltKiris : g.UstKiris) + "|" + (k == 0 ? g.AltKapakT : g.UstKapakT).ToString("0");
                        int i0 = kirListe.FindIndex(p => p.Ad + "|" + p.KapakT.ToString("0") == mevcut);
                        foreach (var p in kirListe.Skip(i0 + 1).Take(8))
                        {
                            var aday = g.Kopya(); if (k == 0) { aday.AltKiris = p.Ad; aday.AltKapakT = p.KapakT; } else { aday.UstKiris = p.Ad; aday.UstKapakT = p.KapakT; }
                            MarkizHesap hh; try { hh = new MarkizHesap(a, aday); } catch { continue; }
                            if (!hh.Tumu.Where(e => e.Anahtar == (k == 0 ? "AltKiris" : "UstKiris")).All(e => e.Yeterli)) continue;
                            double fayda = (s0 - hh.SehimUc) / Math.Max(hh.M.GCelik - w0, 0.05);
                            if (fayda > enIyi) { enIyi = fayda; sec = aday; secAd = (k == 0 ? "alt kiriş " : "üst kiriş ") + p.Gorunen; }
                        }
                    }
                if (sec == null) { dg.Add("Markiz ucu sehimi: büyütme ile giderilemedi"); break; }
                g = sec; dg.Add($"Uç sehimi için {secAd} büyütüldü");
            }
            // bağlantılar: aday takımları maliyet sırasıyla denenir, ilk yeterli olan seçilir
            void Bag(string an, IEnumerable<(string Ad, Action<MarkizGirdi> Ata)> adaylar)
            {
                var h0 = new MarkizHesap(a, g);
                if (h0.Tumu.Where(e => e.Anahtar.StartsWith(an)).All(e => e.Yeterli)) return;
                foreach (var (ad, ata) in adaylar)
                {
                    var d = g.Kopya(); ata(d); MarkizHesap hh; try { hh = new MarkizHesap(a, d); } catch { continue; }
                    if (hh.Tumu.Where(e => e.Anahtar.StartsWith(an)).All(e => e.Yeterli) && hh.Tumu.Where(e => e.Anahtar is "Gergi" or "Konsol" or "AltKiris" or "UstKiris").All(e => e.Yeterli || !h0.Tumu.First(x => x.Anahtar == e.Anahtar).Yeterli))
                    { g = d; dg.Add($"{an}: {ad}"); return; }
                }
                dg.Add($"{an}: aday takımlarının hiçbiri yetmedi");
            }
            if (g.KonsolMafsal)
                Bag("KonsolBag", from k in new[] { "L80x8", "L90x9", "L100x10", "L120x12" } from b in new[] { "M16", "M20", "M24" } select ($"2 × {k}, {b}", (Action<MarkizGirdi>)(q => { q.KonsolKosebent = k; q.KonsolBulon = b; })));
            else
                Bag("KonsolBag", from t in new[] { 10.0, 12, 15, 20, 25, 30 } from b in new[] { "M16", "M20", "M24" } select ($"PL{t:0}, {b}", (Action<MarkizGirdi>)(q => { q.KonsolLevhaT = t; q.KonsolBulon = b; })));
            if (g.GergiPimli)
            {
                var borular = Boru.Liste.Where(b => b.A >= (Boru.Bul(g.GergiBoru)?.A ?? 0) - 1e-6).OrderBy(b => b.G).Take(4).Select(b => b.Ad).ToList();
                Bag("GergiBag", (from bo in borular from p in new[] { "M20", "M24", "M27", "M30" } from kt in new[] { 15.0, 20, 25, 30 } from ct in new[] { 8.0, 10, 12 } from kp in new[] { 15.0, 20, 25 }
                                 let mal = (Boru.Bul(bo)?.G ?? 0) * 5 + kt * 1.0 + ct * 1.6 + kp * 0.3 + double.Parse(p.TrimStart('M')) * 0.4
                                 orderby mal
                                 select ($"boru {bo}, pim {p}, kulak PL{kt:0}, çatal PL{ct:0}, kapak PL{kp:0}", (Action<MarkizGirdi>)(q => { q.GergiBoru = bo; q.GergiPim = p; q.KulakT = kt; q.CatalT = ct; q.GergiKapakT = kp; }))).ToList());
            }
            else Bag("GergiBag", from t in new[] { 10.0, 12, 15, 20, 25, 30 } from p in new[] { "M16", "M20", "M24", "M27" } select ($"PL{t:0}, {p}", (Action<MarkizGirdi>)(q => { q.KulakT = t; q.GergiPim = p; })));
            Bag("AsikBag", new (string, Action<MarkizGirdi>)[0]);
            if (!g.Orme)
                Bag("MesnetBag", from t in new[] { 12.0, 15, 20, 25, 30 } from b in new[] { "M16", "M20", "M24", "M27" } orderby t * 2 + double.Parse(b.TrimStart('M')) * 0.5 select ($"yan levha PL{t:0}, {b}", (Action<MarkizGirdi>)(q => { q.MesnetYanT = t; q.MesnetBulon = b; })));
            var h2 = new MarkizHesap(a, g);
            if (!h2.Mesnetler.All(q => q.Yeterli) && !g.AnkrajOto) { g.AnkrajOto = true; dg.Add("Ankraj düzeni: elle → otomatik"); }
            dg = dg.Distinct().ToList(); degisen = dg;
            return g;
        }
    }
}
