using System.Globalization;
using CelikCati;

namespace CelikMerdiven
{
    /// <summary>Yük kombinasyonu (ÇYTHYE 2016 5.3.1 YDKT / TS 498): G, Q ve yatay eşdeğer deprem yükü Ex, Ey.</summary>
    public sealed record Kombinasyon(string Ad, double G, double Q, double Ex = 0, double Ey = 0, double Qa = 0, double Qb = 0)
    {
        public string Metin
        {
            get
            {
                var tr = CultureInfo.GetCultureInfo("tr-TR");
                var p = new List<string>();
                void E(double k, string s) { if (k != 0) p.Add((p.Count > 0 ? (k < 0 ? "− " : "+ ") : (k < 0 ? "−" : "")) + (Math.Abs(k) == 1 ? "" : Math.Abs(k).ToString("0.0#", tr)) + s); }
                E(G, "G"); E(Q, "Q"); E(Qa, "Q(sol)"); E(Qb, "Q(sağ)"); E(Ex, "Ex"); E(Ey, "Ey");
                return string.Join(" ", p);
            }
        }
    }

    /// <summary>Mesnet tepkisi (kN, kN·m): yük durumlarına göre ve en elverişsiz tasarım değerleri.</summary>
    public sealed class Tepki
    {
        public Dugum D; public double[] G = new double[6], Q = new double[6];
        public double NMax, NMin, VMax, MMax;   // tasarım: yüzeye dik (basınç +), yüzeye paralel, moment
    }

    /// <summary>Çelik merdiven statik hesabı: uzay çerçeve çözümü + ÇYTHYE 2016 (YDKT) kesit, sehim, bağlantı kontrolleri.</summary>
    public sealed partial class MerdivenHesap
    {
        public readonly MerdivenModel M; public readonly MerdivenGirdi G; public readonly Cozucu Coz;
        public readonly double[] UG, UQ, UEx, UEy, UQa, UQb;
        private readonly double[] _rG, _rQ, _rEx, _rEy, _rQa, _rQb;
        private readonly double[][] _fG, _fQ, _fEx, _fEy, _fQa, _fQb;   // eleman yerel uç kuvvetleri
        public readonly Kombinasyon[] Dayanim, Servis;
        public readonly List<ElemanSonuc> HatSonuc = new(), KolonSonuc = new();
        public ElemanSonuc Basamak, KolonAyagi, UstMesnet, AltMesnet, Kaynak, Stabilite;
        public readonly List<Tepki> Tepkiler = new();
        public double Frekans, SehimMax; public string SehimYeri = "";
        public const double FrekansSiniri = 5.0;
        /// <summary>Yanal (yatay) titreşim için alt sınır (Hz): yürüyüşün yanal etkisi yaklaşık 1 Hz; Sétra / ISO 10137 yaklaşımıyla 2,5 Hz.</summary>
        public const double YanalFrekansSiniri = 2.5;
        /// <summary>İlk modlar: frekans (Hz), düşey kinetik enerji payı (0–1) ve türü.</summary>
        public readonly List<(double F, double DuseyPay, bool Dusey)> Modlar = new();
        /// <summary>En düşük düşey ve en düşük yanal (yatay) mod frekansı (Hz); hesaplanan modlarda yoksa NaN.</summary>
        public double FrekansDusey = double.NaN, FrekansYanal = double.NaN;
        /// <summary>Titreşim kontrolü: düşey modlar ≥ 5 Hz, yanal modlar ≥ 2,5 Hz.</summary>
        public bool TitresimUygun => (double.IsNaN(FrekansDusey) || FrekansDusey >= FrekansSiniri) && (double.IsNaN(FrekansYanal) || FrekansYanal >= YanalFrekansSiniri);
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        public IEnumerable<ElemanSonuc> Tumu => KendiSonuclari.Concat(Zemin?.KendiSonuclari ?? Enumerable.Empty<ElemanSonuc>());
        /// <summary>Bu hesabın (zemin hariç) sonuçları.</summary>
        public IEnumerable<ElemanSonuc> KendiSonuclari => HatSonuc.Concat(KolonSonuc).Concat(new[] { Basamak }).Concat(KolonBirlesimSonuc).Concat(MesnetGruplari.Select(x => x.S)).Concat(new[] { Kaynak, Stabilite }.Where(e => e != null));
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);

        /// <summary>
        /// Çok katlı merdivende (KatSayisi > 1) başlangıç seçimi yalnız en alt katı belirler: ana hesap tip kat (kat arası), Zemin en alt kat
        /// (temel / döşeme üstü). Zeminin sonuçları "Zemin kat – " önekiyle Tumu'ya ve uyarılara katılır.
        /// </summary>
        public MerdivenHesap(Altlik a, MerdivenGirdi g) : this(new MerdivenModel(a, TipGirdi(g)))
        {
            IlkBaslangic = g.Baslangic;
            if (g.KatSayisi > 1)
            {
                // en alt katın altında kat yok: "kat arası" seçilmişse döşeme üstü kabul edilir
                var gz = g.Kopya(); gz.KatSayisi = 1; if (gz.Baslangic == Baslangic.KatArasi) gz.Baslangic = Baslangic.DosemeUstu;
                IlkBaslangic = gz.Baslangic;
                Zemin = new MerdivenHesap(a, gz);
                foreach (var e in Zemin.Tumu.Where(x => x != null)) { e.Ad = "Zemin kat – " + e.Ad; e.Anahtar = null; }
                foreach (var u in Zemin.M.Uyarilar.Concat(Zemin.M.A.Uyarilar).Where(u => !M.Uyarilar.Contains(u) && !M.A.Uyarilar.Contains(u))) M.Uyarilar.Add("Zemin kat: " + u);
            }
        }
        private static MerdivenGirdi TipGirdi(MerdivenGirdi g) { if (g.KatSayisi <= 1) return g; var t = g.Kopya(); t.Baslangic = Baslangic.KatArasi; return t; }
        /// <summary>Çok katlı merdivende en alt katın (temel / döşeme üstü) hesabı; yoksa null.</summary>
        public MerdivenHesap Zemin;
        /// <summary>Formdaki başlangıç seçimi (en alt kat).</summary>
        public Baslangic IlkBaslangic;

        public MerdivenHesap(MerdivenModel m)
        {
            M = m; G = m.G;
            int n = m.Dugumler.Count;
            var tutulu = new bool[n * 6];
            foreach (var d in m.Dugumler.Where(d => d.Mesnet != null))
                for (int i = 0; i < 6; i++) tutulu[d.No * 6 + i] = i < 3 || d.Ankastre;
            const double E = 2e8, Gk = E / 2.6;   // kN/m²
            var cubuk = m.Elemanlar.Select(e => new Cubuk3D
            {
                I = e.I.No, J = e.J.No, L = e.L, R = e.R,
                EA = E * e.K.A * 1e-6, EIy = E * e.K.Ix * 1e-12, EIz = E * e.K.Iy * 1e-12, GJ = Gk * e.K.J * 1e-12, MafsalI = e.MafsalI, MafsalJ = e.MafsalJ,
            }).ToList();
            Coz = new Cozucu(n, tutulu, cubuk);

            var fg = new double[n * 6]; var fex = new double[n * 6]; var fey = new double[n * 6]; var kutle = new double[n * 6];
            for (int i = 0; i < n; i++)
            {
                double g1 = m.FG1[i * 6 + 2] + m.FG2[i * 6 + 2], q = m.FQ[i * 6 + 2];
                fg[i * 6 + 2] = g1;
                double w = -(g1 + 0.3 * q);
                fex[i * 6] = YatayKatsayi * w; fey[i * 6 + 1] = YatayKatsayi * w;
                double kt = -(g1 + 0.1 * q) / MerdivenModel.G0;
                kutle[i * 6] = kutle[i * 6 + 1] = kutle[i * 6 + 2] = kt;
            }
            UG = Coz.Coz(fg); UQ = Coz.Coz(m.FQ); _rG = Coz.Tepki(UG, fg); _rQ = Coz.Tepki(UQ, m.FQ);
            bool deprem = true;   // yatay yük her zaman uygulanır (deprem katsayısı ya da en az ağırlığın %10'u)
            UEx = deprem ? Coz.Coz(fex) : new double[n * 6]; UEy = deprem ? Coz.Coz(fey) : new double[n * 6];
            _rEx = deprem ? Coz.Tepki(UEx, fex) : new double[n * 6]; _rEy = deprem ? Coz.Tepki(UEy, fey) : new double[n * 6];
            _fG = cubuk.Select(c => c.UcKuvvet(UG)).ToArray(); _fQ = cubuk.Select(c => c.UcKuvvet(UQ)).ToArray();
            _fEx = cubuk.Select(c => c.UcKuvvet(UEx)).ToArray(); _fEy = cubuk.Select(c => c.UcKuvvet(UEy)).ToArray();
            bool tekYan = m.TekOmurga;   // tek omurga: hareketli yük omurganın yalnız bir yanında (burulma)
            UQa = tekYan ? Coz.Coz(m.FQA) : new double[n * 6]; UQb = tekYan ? Coz.Coz(m.FQB) : new double[n * 6];
            _rQa = tekYan ? Coz.Tepki(UQa, m.FQA) : new double[n * 6]; _rQb = tekYan ? Coz.Tepki(UQb, m.FQB) : new double[n * 6];
            _fQa = cubuk.Select(c => c.UcKuvvet(UQa)).ToArray(); _fQb = cubuk.Select(c => c.UcKuvvet(UQb)).ToArray();

            var day = new List<Kombinasyon> { new("Y1", 1.4, 0), new("Y2", 1.2, 1.6) };
            if (deprem)
            {
                int no = 3;
                foreach (var (ex, ey) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0) }) day.Add(new("Y" + no++, 1.2, 1.0, ex, ey));
                foreach (var (ex, ey) in new[] { (1.0, 0.0), (-1.0, 0.0), (0.0, 1.0), (0.0, -1.0) }) day.Add(new("Y" + no++, 0.9, 0, ex, ey));
            }
            if (tekYan) { int no = day.Count + 1; day.Add(new("Y" + no++, 1.2, 0, Qa: 1.6)); day.Add(new("Y" + no, 1.2, 0, Qb: 1.6)); }
            Dayanim = day.ToArray();
            Servis = tekYan
                ? new[] { new Kombinasyon("S1", 1, 1), new Kombinasyon("S2", 0, 1), new Kombinasyon("S3", 1, 0, Qa: 1), new Kombinasyon("S4", 1, 0, Qb: 1) }
                : new[] { new Kombinasyon("S1", 1, 1), new Kombinasyon("S2", 0, 1) };

            try
            {
                // ilk 6 mod; her modun düşey (z) ve yatay (x, y) kinetik enerji payına göre düşey / yanal ayrımı
                foreach (var (f, mod) in Coz.Modlar(kutle, 6))
                {
                    double ez = 0, eh = 0;
                    for (int d = 0; d < mod.Length / 6; d++) { ez += kutle[6 * d + 2] * mod[6 * d + 2] * mod[6 * d + 2]; eh += kutle[6 * d] * mod[6 * d] * mod[6 * d] + kutle[6 * d + 1] * mod[6 * d + 1] * mod[6 * d + 1]; }
                    double pay = ez + eh > 0 ? ez / (ez + eh) : 0;
                    Modlar.Add((f, pay, pay >= 0.5));
                }
                Frekans = Modlar.Count > 0 ? Modlar[0].F : 0;
                FrekansDusey = Modlar.Where(q => q.Dusey).Select(q => q.F).DefaultIfEmpty(double.NaN).First();
                FrekansYanal = Modlar.Where(q => !q.Dusey).Select(q => q.F).DefaultIfEmpty(double.NaN).First();
                if (double.IsNaN(FrekansDusey) && Modlar.Count > 0) FrekansDusey = Modlar[^1].F;   // ilk 6 modda düşey yok: en az son mod kadar (güvenli yanda)
            }
            catch { Frekans = 0; }
            HatKontrol(); KolonKontrol(); BasamakKontrol(); TepkileriTopla(); BaglantiKontrol(); KaynakKontrol(); KolonBirlesimKontrol(); StabiliteKontrol(); OnerileriEkle();
        }

        /// <summary>
        /// Yetersiz kalan her eleman için (zaten önerisi yoksa) belirleyici kontrole göre somut çözüm önerisi: kesit büyütme sınırı, mesnet / kolon ekleme,
        /// sac ve guse ölçüleri. Form altındaki listede ve raporda gösterilir.
        /// </summary>
        private void OnerileriEkle()
        {
            string En(IEnumerable<Kesit> l) => l.OrderByDescending(k => k.Ix).Select(k => k.Ad).FirstOrDefault() ?? "";
            foreach (var e in Tumu.Where(x => x != null && !x.Yeterli).ToList())
            {
                if (M.Uyarilar.Any(u => u.StartsWith("Öneri") && e.Anahtar != null && u.Contains(e.Anahtar + ":"))) continue;
                var k = e.Belirleyici; if (k == null) continue;
                string ad = k.Ad, o;
                if (HatSonuc.Contains(e))
                {
                    var h = M.Hatlar.FirstOrDefault(x => x.Ad == e.Anahtar);
                    bool enBuyuk = h != null && Kesit.Kutular.Where(q => q.H >= q.B).All(q => q.Ix <= h.K.Ix + 1);
                    o = ad.StartsWith("Sehim")
                        ? $"sehim belirleyici — kesiti büyütün{(enBuyuk ? $" (katalogdaki en büyük kutu {h.K.Ad}; ölçüyü elle yazın, ör. 300x200x10)" : "")} ya da açıklığa ara kolon / askı (MERDIVEN KOLON) ya da betona mesnet (MERDIVEN MESNET) ekleyin"
                        : ad.StartsWith("Burulma") || ad.StartsWith("Burulmalı")
                        ? "burulma belirleyici — daha geniş / kalın cidarlı kutu kesit seçin; tek omurgada sahanlık kirişleriyle omurgaları birbirine bağlayın"
                        : $"dayanım belirleyici — kesiti büyütün{(enBuyuk ? $" (katalogdaki en büyük kutu {h.K.Ad}; ölçüyü elle yazın, ör. 300x200x10)" : "")} ya da mesnet / kolon ekleyerek açıklığı kısaltın";
                }
                else if (KolonBirlesimSonuc.Contains(e))
                    o = "kolon cidarını kalınlaştırın ya da daha büyük kolon seçin (panel kayması); limonluk kirişi – kolon birleşimini mafsallı yapmak da momenti kaldırır (açıklık momenti artar)";
                else if (KolonSonuc.Contains(e))
                    o = $"kolon kesitini büyütün (en büyük kare: {En(Kesit.Kutular.Where(q => q.H == q.B))}; daha büyüğü elle yazılabilir, ör. 250x250x8) ya da kolon boyunu kısaltacak ara bağ ekleyin";
                else if (e == Basamak)
                    o = M.TekOmurga
                        ? (ad.Contains("guse") || ad.Contains("Konsol") ? "kama guse kök yüksekliğini h artırın (0 = profil yüksekliği), guse boyunu l = 0 (uca 10 cm kalana kadar) yapın; sahanlıkta konsol aralığını azaltın"
                           : ad.Contains("sacı") ? "basamak sacı kalınlığını artırın (ör. 6–8 mm) ya da büküm yüksekliğini artırın" : "limonluk kirişi (yükseltme) kesitini büyütün")
                        : "basamak sacı kalınlığını / büküm yüksekliğini artırın ya da basamak altı destek profili ekleyin";
                else if (e == Kaynak) o = "ilgili uçta tam nüfuziyetli küt kaynak ya da daha kalın cidarlı profil kullanın";
                else if (e == Stabilite) o = "ankraj sayısını / gömme derinliğini artırın ya da ek mesnet verin";
                else o = "levha ve ankraj düzenini programa bırakın (otomatik seç); yetmiyorsa daha geniş beton eleman ya da kirişi saran bulonlu bağlantı";
                M.Uyarilar.Add($"Öneri – {e.Ad}: {ad} oranı {k.Oran.ToString("0.00", Tr)} — {o}.");
            }
        }

        // ------------------------------------------------------------------ kuvvet / yer değiştirme erişimi
        public double[] Kuvvet(Eleman e, Kombinasyon k)
        {
            var f = new double[12]; int i = e.No;
            for (int q = 0; q < 12; q++) f[q] = k.G * _fG[i][q] + k.Q * _fQ[i][q] + k.Ex * _fEx[i][q] + k.Ey * _fEy[i][q] + k.Qa * _fQa[i][q] + k.Qb * _fQb[i][q];
            return f;
        }

        public double U(Dugum d, int yon, Kombinasyon k) { int i = d.No * 6 + yon; return k.G * UG[i] + k.Q * UQ[i] + k.Ex * UEx[i] + k.Ey * UEy[i] + k.Qa * UQa[i] + k.Qb * UQb[i]; }
        public double R(Dugum d, int yon, Kombinasyon k) { int i = d.No * 6 + yon; return k.G * _rG[i] + k.Q * _rQ[i] + k.Ex * _rEx[i] + k.Ey * _rEy[i] + k.Qa * _rQa[i] + k.Qb * _rQb[i]; }

        /// <summary>Uç iç kuvvetleri (mutlak değer; N çekme +): N, Vz (düşey / güçlü), Vy, T, My (güçlü eksen), Mz.</summary>
        public static (double N, double Vz, double Vy, double T, double My, double Mz) Uc(double[] f, bool j)
        {
            int o = j ? 6 : 0;
            return (j ? f[6] : -f[0], Math.Abs(f[o + 2]), Math.Abs(f[o + 1]), Math.Abs(f[o + 3]), Math.Abs(f[o + 4]), Math.Abs(f[o + 5]));
        }

        // ------------------------------------------------------------------ kiriş hatları
        private void HatKontrol()
        {
            foreach (var h in M.Hatlar)
            {
                var s = new ElemanSonuc { Ad = $"{h.Ad} {(h.Egimli ? "limonluk kirişi" : "sahanlık kirişi")}", Anahtar = h.Ad, Kesit = string.Join(" / ", h.Elemanlar.Select(e => e.K.Ad).Distinct()) };
                // burkulma boyu: tutulu noktalar arası (mesnet, kolon, başka kirişin bağlandığı düğüm) — kırık (gönye) noktası tutulu sayılmaz
                bool Tutulu(Dugum d) => d.Mesnet != null || M.Kolonlar.Any(k => k.Ust == d) || M.Elemanlar.Any(x => x.Tur != ElemanTuru.Basamak && x.Hat != h.No && (x.I == d || x.J == d));
                var tutBoy = new Dictionary<Eleman, double>();
                {
                    var grup = new List<Eleman>(); double l0 = 0;
                    foreach (var e in h.Elemanlar)
                    {
                        grup.Add(e); l0 += e.L;
                        if (Tutulu(e.J) || e == h.Elemanlar[^1]) { foreach (var x in grup) tutBoy[x] = l0; grup.Clear(); l0 = 0; }
                    }
                }
                double oEt = -1, oVz = -1, oVy = -1, oT = -1, oBir = -1, oNar = 0;
                Kontrol kEt = null, kVz = null, kVy = null, kT = null, kBir = null;
                foreach (var e in h.Elemanlar)
                {
                    var kd = new KesitDayanim(e.K, M.Celik);
                    double kl = tutBoy[e] * 1000;
                    // yanal burulmalı burkulma: basamaklar iki limonluk kirişini bağlıyorsa basamak aralığı; tek omurgada basamaklar yanal tutmaz → tutulu noktalar arası
                    double lb = e.Tur == ElemanTuru.Limon && !M.TekOmurga ? Math.Min(kl, BasamakAraligi(e) * 1000) : kl;
                    double pex = Math.PI * Math.PI * Celik.E * e.K.Ix / (kl * kl) / 1e3, pey = Math.PI * Math.PI * Celik.E * e.K.Iy / (kl * kl) / 1e3;   // kN (Euler)
                    var (mn, lp, lr) = kd.Egilme(lb);
                    var (pn, fcr, klr) = kd.Basinc(kl, kl);
                    double pmx = KesitDayanim.PhiB * mn / 1e6, pmy = KesitDayanim.PhiB * kd.Mny / 1e6, ppc = KesitDayanim.PhiC * pn / 1e3, ppt = KesitDayanim.PhiT * kd.Cekme / 1e3;
                    double pvz = KesitDayanim.PhiV * kd.Vnx / 1e3, pvy = KesitDayanim.PhiV * kd.Vny / 1e3, ptn = KesitDayanim.PhiT * kd.Tn / 1e6;
                    oNar = Math.Max(oNar, klr);
                    foreach (var k in Dayanim)
                    {
                        var f = Kuvvet(e, k);
                        foreach (bool j in new[] { false, true })
                        {
                            var u = Uc(f, j);
                            // ikinci mertebe (ÇYTHYE 6 / AISC App. 8 yaklaşık): basınçta B1 = Cm / (1 − Pr/Pe1), Cm = 1 (güvenli yanda)
                            double b1x = u.N < 0 ? 1 / Math.Max(0.05, 1 - Math.Abs(u.N) / pex) : 1, b1y = u.N < 0 ? 1 / Math.Max(0.05, 1 - Math.Abs(u.N) / pey) : 1;
                            double pc = u.N < 0 ? ppc : ppt, pr = Math.Abs(u.N) / pc, mx = b1x * u.My / pmx, my = b1y * u.Mz / pmy;
                            double et = pr >= 0.2 ? pr + 8.0 / 9 * (mx + my) : pr / 2 + mx + my;
                            if (et > oEt)
                            {
                                oEt = et; kEt = new Kontrol("Eğilme + eksenel kuvvet etkileşimi (ÇYTHYE 11.1, B1 dahil)", et, 1, "", k.Ad); s.D["B1"] = Math.Max(b1x, b1y);
                                s.D["N"] = u.N; s.D["Mx"] = u.My; s.D["My"] = u.Mz; s.D["phiMnx"] = pmx; s.D["phiMny"] = pmy; s.D["phiPn"] = pc; s.D["Lb"] = lb; s.D["Lp"] = lp; s.D["Lr"] = lr; s.D["KL"] = kl; s.D["KLr"] = klr;
                                s.D["etTip"] = pr >= 0.2 ? 1 : 2;
                            }
                            if (u.Vz / pvz > oVz) { oVz = u.Vz / pvz; kVz = new Kontrol("Kesme (düşey) Vu ≤ φVn", u.Vz, pvz, "kN", k.Ad); }
                            if (u.Vy / pvy > oVy) { oVy = u.Vy / pvy; kVy = new Kontrol("Kesme (yatay) Vu ≤ φVn", u.Vy, pvy, "kN", k.Ad); }
                            if (u.T / ptn > oT) { oT = u.T / ptn; kT = new Kontrol("Burulma Tu ≤ φTn", u.T, ptn, "kN·m", k.Ad, e.K.Tur == KesitTuru.UPN ? "Açık kesit: yalnız St. Venant burulması ile yaklaşık kontrol." : null); }
                            if (e.K.Tur == KesitTuru.Kutu && u.T > 0.2 * ptn)
                            {
                                double bir = pr + mx + my + Math.Pow(u.Vz / pvz + u.Vy / pvy + u.T / ptn, 2);
                                if (bir > oBir) { oBir = bir; kBir = new Kontrol("Burulmalı birleşik etki (ÇYTHYE 11.3)", bir, 1, "", k.Ad); }
                            }
                        }
                    }
                }
                s.Kontroller.Add(kEt); s.Kontroller.Add(kVz); s.Kontroller.Add(kVy); s.Kontroller.Add(kT);
                if (kBir != null) s.Kontroller.Add(kBir);
                s.Kontroller.Add(new Kontrol("Narinlik KL/r ≤ 200", oNar, 200, "", "—"));

                // sehim: mesnetler (kolon, betona mesnet, hat uçları) arası en büyük açıklığa göre
                var konum = new List<double> { 0 }; double yol = 0;
                foreach (var e in h.Elemanlar)
                {
                    yol += e.L;
                    if (e.J.Mesnet != null || M.Kolonlar.Any(k => k.Ust == e.J)) konum.Add(yol);
                }
                konum.Add(yol);
                double lref = 0; for (int i = 1; i < konum.Count; i++) lref = Math.Max(lref, konum[i] - konum[i - 1]);
                s.D["Lref"] = lref;
                // kirişin kendi içindeki (göreli) sehimi: her açıklıkta uç düğümlerin çökmesini birleştiren doğruya göre — bağlandığı limonun / kirişin
                // sehimi eklenmez. Açıklık uçları: hat uçları, mesnetler, kolon üstleri (uçta ayrıca başka kirişe bağlanma). Serbest uç (konsol): mesnet ucuna göre.
                var sira = new List<(double S, Dugum D)> { (0, h.Elemanlar[0].I) }; double sy0 = 0;
                foreach (var e in h.Elemanlar) { sy0 += e.L; sira.Add((sy0, e.J)); }
                bool Baska(Dugum d) => M.Elemanlar.Any(x => x.Tur != ElemanTuru.Basamak && x.Hat != h.No && (x.I == d || x.J == d));
                bool Sinir(Dugum d) => d.Mesnet != null || M.Kolonlar.Any(k => k.Ust == d) || Baska(d);
                double Gorel(Kombinasyon k)
                {
                    var uc = Enumerable.Range(0, sira.Count).Where(i => i == 0 || i == sira.Count - 1 || sira[i].D.Mesnet != null || M.Kolonlar.Any(k => k.Ust == sira[i].D)).ToList();   // ara düğümde yalnız mesnet / kolon
                    double en = 0;
                    for (int q = 0; q + 1 < uc.Count; q++)
                    {
                        var (sa, da) = sira[uc[q]]; var (sb, db) = sira[uc[q + 1]];
                        bool aS = Sinir(da), bS = Sinir(db);
                        double ua = U(da, 2, k), ub = U(db, 2, k);
                        if (!aS && bS) ua = ub; else if (aS && !bS) ub = ua;              // konsol
                        for (int i = uc[q]; i <= uc[q + 1]; i++)
                        {
                            double t = sb - sa > 1e-9 ? (sira[i].S - sa) / (sb - sa) : 0;
                            en = Math.Max(en, Math.Abs(U(sira[i].D, 2, k) - (ua + (ub - ua) * t)));
                        }
                    }
                    return en * 1000;
                }
                double d1 = Gorel(Servis[0]), d2 = Gorel(Servis[1]);
                s.Kontroller.Add(new Kontrol($"Sehim (G+Q) δ ≤ L/{G.SehimOrani:0}", d1, lref * 1000 / G.SehimOrani, "mm", "S1"));
                s.Kontroller.Add(new Kontrol("Sehim (Q) δ ≤ L/360", d2, lref * 1000 / 360, "mm", "S2"));
                if (M.Arasinda && h.Egimli)
                {
                    // yanak: limonun düşey yüksekliği basamağı örtmeli — üst pay + rıht + basamak derinliği (büküm) + alt pay 20 mm
                    var f0 = h.Kollar[0]; double cos = 1 / Math.Sqrt(1 + f0.Egim * f0.Egim);
                    double gerek = G.LimonUstPayi + M.RihtH * 1000 + M.BukumH * 1000 + 20;
                    s.Kontroller.Add(new Kontrol("Yanak yüksekliği H/cosα ≥ pay + rıht + basamak + 20", gerek, h.H * 1000 / cos, "mm", "—", "Basamaklar limonluk kirişlerinin arasındadır: limonluk kirişi basamağı alttan ve üstten örtmelidir."));
                }
                if (d1 > SehimMax) { SehimMax = d1; SehimYeri = h.Ad; }
                HatSonuc.Add(s);
            }
        }

        /// <summary>Limonun yanal tutulu boyu: basamak aralığı (eğik boyda).</summary>
        private double BasamakAraligi(Eleman e)
        {
            double b = M.Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Max();
            double cos = Math.Sqrt(Math.Pow(e.J.P.X - e.I.P.X, 2) + Math.Pow(e.J.P.Y - e.I.P.Y, 2)) / e.L;
            return b / Math.Max(cos, 0.3);
        }

        // ------------------------------------------------------------------ kolonlar
        private void KolonKontrol()
        {
            foreach (var kb in M.Kolonlar)
            {
                var s = new ElemanSonuc { Ad = $"{kb.Ad} kolonu", Kesit = kb.K.Ad, Anahtar = kb.Ad };
                var kd = new KesitDayanim(kb.K, M.Celik);
                double kl = G.KolonK * kb.Boy * 1000;
                var (pn, fcr, klr) = kd.Basinc(kl, kl);
                double pmx = KesitDayanim.PhiB * kd.Egilme(kb.Boy * 1000).Mn / 1e6, pmy = KesitDayanim.PhiB * kd.Mny / 1e6, ppc = KesitDayanim.PhiC * pn / 1e3, ppt = KesitDayanim.PhiT * kd.Cekme / 1e3;
                double pv = KesitDayanim.PhiV * Math.Min(kd.Vnx, kd.Vny) / 1e3;
                double oEt = -1, oV = -1; Kontrol kEt = null, kV = null;
                foreach (var e in kb.Elemanlar)
                    foreach (var k in Dayanim)
                    {
                        var f = Kuvvet(e, k);
                        foreach (bool j in new[] { false, true })
                        {
                            var u = Uc(f, j);
                            double pe = Math.PI * Math.PI * Celik.E * Math.Min(kb.K.Ix, kb.K.Iy) / (kl * kl) / 1e3, b1 = u.N < 0 ? 1 / Math.Max(0.05, 1 - Math.Abs(u.N) / pe) : 1;   // ikinci mertebe B1 (Cm = 1)
                            double pc = u.N < 0 ? ppc : ppt, pr = Math.Abs(u.N) / pc, mx = b1 * u.My / pmx, my = b1 * u.Mz / pmy;
                            double et = pr >= 0.2 ? pr + 8.0 / 9 * (mx + my) : pr / 2 + mx + my;
                            if (et > oEt)
                            {
                                oEt = et; kEt = new Kontrol("Basınç + eğilme etkileşimi (ÇYTHYE 11.1, B1 dahil)", et, 1, "", k.Ad); s.D["B1"] = b1;
                                s.D["N"] = u.N; s.D["Mx"] = u.My; s.D["My"] = u.Mz; s.D["phiMnx"] = pmx; s.D["phiMny"] = pmy; s.D["phiPn"] = pc; s.D["etTip"] = pr >= 0.2 ? 1 : 2;
                            }
                            double v = Math.Sqrt(u.Vz * u.Vz + u.Vy * u.Vy);
                            if (v / pv > oV) { oV = v / pv; kV = new Kontrol("Kesme Vu ≤ φVn", v, pv, "kN", k.Ad); }
                        }
                    }
                s.D["KL"] = kl; s.D["KLr"] = klr; s.D["Fcr"] = fcr; s.D["phiPnc"] = ppc; s.D["Boy"] = kb.Boy;
                s.Kontroller.Add(kEt); s.Kontroller.Add(kV);
                s.Kontroller.Add(new Kontrol("Narinlik KL/r ≤ 200", klr, 200, "", "—"));
                KolonSonuc.Add(s);
            }
        }

        // ------------------------------------------------------------------ basamak
        /// <summary>Basamak açıklıkları (m): limonlar arası en büyük açıklık ve en büyük konsol boyu.</summary>
        public (double Aciklik, double Konsol) BasamakAciklik()
        {
            double aciklik = 0, konsol = 0;
            foreach (var kol in M.Kollar.Where(k => k.BasamakSayisi > 0))
            {
                var r = M.Rihtlar[(kol.IlkRiht + kol.SonRiht) / 2].Cizgi;
                var t = new List<double>();
                foreach (var h in M.Hatlar) { var k = r.Kesisim(h.Eksen, 0.01); if (k != null) t.Add(k.Value.T * r.Boy); }
                t = t.OrderBy(x => x).Where((x, i) => true).ToList();
                var tek = new List<double>(); foreach (var x in t) if (tek.Count == 0 || x - tek[^1] > 0.02) tek.Add(x);
                if (tek.Count == 0) continue;
                for (int i = 1; i < tek.Count; i++) aciklik = Math.Max(aciklik, tek[i] - tek[i - 1]);
                konsol = Math.Max(konsol, Math.Max(tek[0], r.Boy - tek[^1]));
            }
            if (G.BasamakYeri == BasamakYeri.LimonArasinda) { aciklik = Math.Max(0, aciklik - M.Limon.B / 1000); konsol = 0; }
            return (aciklik, konsol);
        }

        private void BasamakKontrol()
        {
            if (G.BasamakTipi != BasamakTipi.BukmeSac) return;
            var s = Basamak = new ElemanSonuc { Ad = "Basamak (bükme sac)" };
            double b = M.Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Max() * 1000;   // mm
            double t = G.BasamakSacT, hb = Math.Max(G.BasamakBukum, t); int nb = Math.Clamp(G.BasamakBukumSayisi, 0, 2);
            s.Kesit = $"{b:0}×{t:0} sac, {nb} büküm {hb:0} mm";
            if (M.TekOmurga) { TekOmurgaKontrol(s); SahanlikSacKontrol(s); s.Notlar.Add("Bükme sac basamak ince cidarlı elemandır; elastik kesit (akma) ile kontrol edilmiştir."); return; }
            // kesit: üstte b×t levha, altta nb adet (hb−t)×t büküm
            // basamak altı destek profili (varsa): sacın altına, basamak boyunca kaynaklı kutu profil — kesite katılır
            var dp = string.IsNullOrWhiteSpace(G.BasamakDestekProfil) ? null : Profiller.Bul(G.BasamakDestekProfil);
            int nd = dp != null && G.BasamakDestekCift ? 2 : 1;
            double a3 = nd * (dp?.A ?? 0), y3 = t + (dp?.H ?? 0) / 2, i3 = nd * (dp?.Ix ?? 0), altLif = Math.Max(hb, t + (dp?.H ?? 0));
            if (dp != null) s.Kesit += $" + alt destek {(nd > 1 ? "2 × " : "")}{dp.Ad}";
            double a1 = b * t, y1 = t / 2, a2 = nb * (hb - t) * t, y2 = t + (hb - t) / 2, alan = a1 + a2 + a3;
            double yb = (a1 * y1 + a2 * y2 + a3 * y3) / alan;
            double i = b * t * t * t / 12 + a1 * Math.Pow(yb - y1, 2) + nb * t * Math.Pow(hb - t, 3) / 12 + a2 * Math.Pow(y2 - yb, 2) + i3 + a3 * Math.Pow(y3 - yb, 2);
            double sUst = i / yb, sAlt = i / Math.Max(altLif - yb, t - yb);
            double fy = M.Celik.Fy, E = Celik.E;
            // üst levha basınçta: elastik levha burkulması (k = 4: iki kenarı bükümle tutulu, k = 0,43: bir kenarı serbest)
            double kb = nb >= 2 ? 4.0 : 0.43, fcr = Math.Min(fy, kb * Math.PI * Math.PI * E / (12 * (1 - 0.09) * Math.Pow(b / t, 2)));
            double mn = Math.Min(fy * sAlt, fcr * sUst) / 1e6;                    // kN·m
            var (ls, lc) = BasamakAciklik();
            double g = (M.BasamakG + G.KaplamaYuku) * b / 1000, q = G.HareketliYuk * b / 1000;   // kN/m
            double wu = Math.Max(1.4 * g, 1.2 * g + 1.6 * q), ws = g + q;
            double mu = Math.Max(wu * ls * ls / 8, wu * lc * lc / 2);
            s.D["b"] = b; s.D["t"] = t; s.D["hb"] = hb; s.D["I"] = i; s.D["Sust"] = sUst; s.D["Salt"] = sAlt; s.D["Fcr"] = fcr; s.D["Ls"] = ls; s.D["Lc"] = lc; s.D["g"] = g; s.D["q"] = q; s.D["wu"] = wu; s.D["Mn"] = mn;
            s.Kontroller.Add(new Kontrol("Eğilme Mu ≤ φMn (yayılı yük)", mu, 0.9 * mn, "kN·m", "Y2"));
            if (G.BasamakTekilYuk > 0)
            {
                double mp = 1.2 * g * ls * ls / 8 + 1.6 * G.BasamakTekilYuk * ls / 4, mpc = 1.2 * g * lc * lc / 2 + 1.6 * G.BasamakTekilYuk * lc;
                s.Kontroller.Add(new Kontrol($"Eğilme Mu ≤ φMn (tekil yük {G.BasamakTekilYuk.ToString("0.0#", Tr)} kN)", Math.Max(mp, mpc), 0.9 * mn, "kN·m", "1,2G + 1,6P"));
            }
            double ei = E * i;   // N·mm²
            double d = ls > 0 ? 5 * ws * Math.Pow(ls * 1000, 4) / (384 * ei) : 0, dc = lc > 0 ? ws * Math.Pow(lc * 1000, 4) / (8 * ei) : 0;
            if (ls > 0) s.Kontroller.Add(new Kontrol("Sehim (G+Q) δ ≤ L/300", d, ls * 1000 / 300, "mm", "S1"));
            if (lc > 0.05) s.Kontroller.Add(new Kontrol("Konsol sehimi (G+Q) δ ≤ L/150", dc, lc * 1000 / 150, "mm", "S1"));
            if (M.Arasinda && G.KosebentsizBaglanti)
            {
                // köşebent yok: basamak altı destek profil(ler)inin uçları limon gövdesine çevre kaynaklı; basamak sacının uçları da limona köşe kaynaklı.
                // Uç tepkisi ve basamağın bağ çubuğu kuvvetleri (limonları birbirine bağlayan çubuk: N, V, M) yalnız destek profili uç kaynaklarına verilir (sac kaynağı ihmal, güvenli yanda).
                var dpK = Profiller.Bul(G.BasamakDestekProfil); int ndK = G.BasamakDestekCift ? 2 : 1;
                double ru = wu * ls / 2 + (G.BasamakTekilYuk > 0 ? 1.6 * G.BasamakTekilYuk : 0);    // kN (basamak ucu düşey tepkisi)
                double bD = dpK.B, hD = dpK.H, tD = dpK.T, aw = MaxA(tD, M.Limon.Tw), fw = 0.75 * 0.6 * 420;
                double lwD = 2 * (bD + hD), swy = bD * hD + hD * hD / 3, swz = bD * hD + bD * bD / 3;   // tek profil uç kaynağı: boy, kesit modülleri (mm, mm²)
                double nB = 0, vB = 0, mB = 0; string kB = "Y2";
                foreach (var e in M.Elemanlar.Where(x => x.Tur == ElemanTuru.Basamak))
                    foreach (var k in Dayanim)
                    {
                        var f = Kuvvet(e, k);
                        foreach (bool j in new[] { false, true })
                        {
                            var u = Uc(f, j);
                            double sg = Math.Abs(u.N) * 1e3 / (ndK * aw * lwD) + u.My * 1e6 / (ndK * aw * swy) + u.Mz * 1e6 / (ndK * aw * swz);
                            if (sg > nB) { nB = sg; vB = Math.Sqrt(u.Vy * u.Vy + u.Vz * u.Vz); mB = Math.Max(u.My, u.Mz); kB = k.Ad; }
                        }
                    }
                double tau = (ru + vB) * 1e3 / (ndK * aw * lwD);
                s.Kontroller.Add(new Kontrol($"Destek profili – limonluk kirişi uç kaynağı ({(ndK > 1 ? "2 × " : "")}{dpK.Ad}, çevre a = {aw.ToString("0.#", Tr)})", Math.Sqrt(nB * nB + tau * tau), fw, "N/mm²", kB));
                s.D["Ru"] = ru; s.D["Lw"] = lwD;
                s.Notlar.Add($"Basamaklar limonluk kirişlerinin arasındadır; köşebent kullanılmamıştır: basamak altı destek profil{(ndK > 1 ? "leri" : "i")} ({(ndK > 1 ? "2 × " : "")}{dpK.Ad}) uçlarından limonluk kirişi gövdesine çevre köşe kaynağıyla (a = {aw.ToString("0.#", Tr)} mm), basamak sacı uçlarından limonluk kirişine köşe kaynağıyla bağlanır. "
                    + $"Uç tepkisi {ru.ToString("0.0", Tr)} kN ve basamağın limonluk kirişlerini bağlama kuvvetleri (en büyük moment {mB.ToString("0.00", Tr)} kN·m) yalnız destek profili kaynaklarıyla karşılanmıştır.");
            }
            else if (M.Arasinda)
            {
                // basamak uçları limon gövdesine köşebentle bağlanır: uç tepkisi köşebent – limon kaynağına
                double ru = wu * ls / 2 + (G.BasamakTekilYuk > 0 ? 1.6 * G.BasamakTekilYuk : 0);    // kN
                double lw = Math.Max(b - 40, 60), aw = KaynakKosebent, fw = 0.75 * 0.6 * 420;
                double ex = 25;                                                                       // köşebent kolu ortası – limon yüzü (mm)
                double sig = ru * 1e3 * ex / (aw * lw * lw / 6), tau = ru * 1e3 / (aw * lw);          // tek kaynak hattı (köşebent kolu boyunca)
                s.Kontroller.Add(new Kontrol($"Köşebent – limonluk kirişi kaynağı ({G.BasamakKosebent}, a = {aw:0}, L = {lw:0})", Math.Sqrt(sig * sig + tau * tau), fw, "N/mm²", "Y2"));
                s.D["Ru"] = ru; s.D["Lw"] = lw;
                s.Notlar.Add($"Basamaklar limonluk kirişlerinin arasındadır: her basamak ucu limonluk kirişi gövdesine {G.BasamakKosebent} köşebentle (boy {lw:0} mm) kaynaklıdır; basamak sacı köşebente kaynaklıdır.");
            }
            SahanlikSacKontrol(s);
            s.Notlar.Add("Bükme sac basamak ince cidarlı elemandır; elastik kesit (akma) ve üst levhanın elastik burkulma gerilmesi ile kontrol edilmiştir.");
        }

        /// <summary>
        /// Sahanlık sacı: düz sac, mesnetleri kiriş eksenleri (tek omurgada ayrıca sahanlık guseleri). Sahanlığın her noktasının en yakın mesnede uzaklığı d
        /// için en elverişsiz açıklık L = 2·d (basit kiriş şerit; kenardaki konsol bölgesi de güvenli yanda bu açıklıkla). Gerilme ≤ 0,9·fy, sehim ≤ L/200.
        /// </summary>
        private void SahanlikSacKontrol(ElemanSonuc s)
        {
            var sah = M.Bolgeler.Where(b => b.Sahanlik && !b.Beton && b.Alan > 0.05).ToList(); if (sah.Count == 0) return;
            var mes = M.Hatlar.Select(x => x.Eksen).ToList();
            mes.AddRange(M.KenarDestekleri);
            if (M.TekOmurga)
                foreach (var kn in CizimUret.SahanlikKonsollari(this))
                {
                    mes.Add(new Seg(kn.P, kn.P + kn.N * (M.Limon.B / 2000 + GuseBoyu(kn.L1) / 1000)));
                    if (kn.L2 > 0.10) mes.Add(new Seg(kn.P, kn.P - kn.N * (M.Limon.B / 2000 + GuseBoyu(kn.L2) / 1000)));
                }
            double dMax = 0;
            foreach (var b in sah)
            {
                double x0 = b.Kose.Min(k => k.X), x1 = b.Kose.Max(k => k.X), y0 = b.Kose.Min(k => k.Y), y1 = b.Kose.Max(k => k.Y);
                for (double x = x0 + 0.025; x < x1; x += 0.05)
                    for (double y = y0 + 0.025; y < y1; y += 0.05)
                    {
                        var p = new P2(x, y); if (!b.Icinde(p)) continue;
                        double dq = mes.Min(q => q.Yakin(p).D); if (dq > dMax) dMax = dq;
                    }
            }
            double L = Math.Max(0.05, 2 * dMax) * 1000, t = G.BasamakSacT, fy = M.Celik.Fy;               // mm
            double pg = 78.5 * t / 1000 + G.KaplamaYuku, pq = G.HareketliYuk;                              // kN/m²
            double pu = Math.Max(1.4 * pg, 1.2 * pg + 1.6 * pq) / 1000, ps = (pg + pq) / 1000;              // N/mm² (1 mm şerit: N/mm)
            double sig = pu * L * L / 8 / (t * t / 6), del = 5 * ps * Math.Pow(L, 4) / (384 * Celik.E * t * t * t / 12);
            if (!M.TekOmurga)
            {
                // limonluk kirişleri arası / üstü sahanlıkta ara profiller modelde yok: yalnız uyarı
                if (sig > 0.9 * fy || del > L / 200)
                    M.Uyarilar.Add($"Sahanlık sacı t = {t:0} mm, kirişler arası en büyük açıklık {L:0} mm: gerilme {sig:0} N/mm² (sınır {0.9 * fy:0}), sehim {del:0.0} mm (sınır L/200 = {L / 200:0.0}). Sahanlık altına en çok {Math.Floor(Math.Pow(384 * Celik.E * t * t * t / 12 / (5 * ps * 200), 1.0 / 3) / 50) * 50:0} mm arayla ara profil (lama / kutu) konmalı ya da sac kalınlaştırılmalı.");
                return;
            }
            s.Kontroller.Add(new Kontrol($"Sahanlık sacı t = {t:0} eğilme (açıklık {L:0} mm)", sig, 0.9 * fy, "N/mm²", "Y2"));
            s.Kontroller.Add(new Kontrol($"Sahanlık sacı sehimi δ ≤ L/200 (açıklık {L:0} mm)", del, L / 200, "mm", "S1"));
            s.D["SahanlikL"] = L; s.Ad = "Basamak ve sahanlık sacı";
        }

        /// <summary>
        /// Tek omurga kama guse ölçüleri (mm): h kök yüksekliği (≤ profil H; 0 = profil H), l üst kenar boyu (yükseltme yüzünden; 0 = basamak / sahanlık ucuna 100 mm kalana kadar),
        /// yükseltmenin en kısa kenarı. Guse sacın altındadır; kökü yükseltmenin ve onunla aynı hizadaki omurganın yan yüzüne kaynaklıdır.
        /// </summary>
        public (double H, double L, double YukMin) Guse
        {
            get
            {
                double hp = M.Limon.H, h = G.GuseH > 0 ? Math.Min(G.GuseH, hp) : hp;
                return (h, GuseBoyu(BasamakAciklik().Konsol), G.YukseltmeMin);
            }
        }

        /// <summary>Kama guse uç yüksekliği (mm): uç sıfırda bitmez; kök yüksekliğini aşmaz.</summary>
        public double GuseUc => Math.Clamp(G.GuseUcH, 0, Guse.H);

        /// <summary>Kama guse üst kenar boyu (mm): eksenden uca konsol boyu lc (m) için; uçta 100 mm kalır, elle girilen değer bunu aşamaz.</summary>
        public double GuseBoyu(double lc)
        {
            double enCok = Math.Max(50, (lc - M.Limon.B / 2000 - 0.10) * 1000);
            return G.GuseL > 0 ? Math.Min(G.GuseL, enCok) : enCok;
        }

        /// <summary>
        /// Tek omurga: basamak sacı omurga üstündeki kısa yükseltmeye ve yükseltmenin iki yan yüzünden çıkan kama guselere oturur (ayrı konsol profili yok).
        /// Kontroller: basamak sacının guse üstünden ön / arka konsolu; kama guse boyunca (sac ile birlikte, değişken derinlik) eğilme ve sehim; guse uç dışındaki sac;
        /// tek yan yüklemede yükseltme eğilmesi; yükseltme – omurga ve guse kök kaynakları.
        /// </summary>
        private void TekOmurgaKontrol(ElemanSonuc s)
        {
            var L = M.Limon; double fy = M.Celik.Fy, E = Celik.E, fw = 0.75 * 0.6 * 420;
            double b = M.OrtBasamak * 1000, t = G.BasamakSacT, hb = Math.Max(G.BasamakBukum, t); int nb = Math.Clamp(G.BasamakBukumSayisi, 0, 2);
            var (ls, lc) = BasamakAciklik();
            double ar = Math.Max(b, G.SahanlikKonsolAraligi * 1000);                              // guse başına yük genişliği (mm): basamak / sahanlık konsol aralığı
            double pg = M.BasamakG + G.KaplamaYuku, pq = G.HareketliYuk;                         // kN/m²
            double gl = pg * ar / 1000, ql = pq * ar / 1000, wu = Math.Max(1.4 * gl, 1.2 * gl + 1.6 * ql), ws = gl + ql;   // kN/m (guse boyunca)
            var (gh, glu, ymin) = Guse;
            double yYuz = L.B / 2000, lk = Math.Max(0.05, lc - yYuz), luc = Math.Max(0, lk - glu / 1000);   // kök – uç (m), guse ucu dışında kalan sac
            double tk = Math.Max(G.GuseKapakT, 1), bw = L.B, tw = L.Tw;
            s.Kesit += $", kama guse {L.Ad} h = {gh:0} / uç {GuseUc:0} / l = {glu:0}";

            // 1) basamak sacı guse üstünden öne / arkaya konsol (bükümsüz şerit, güvenli yanda)
            double c = Math.Max(0, (b - bw) / 2);                                                // mm
            double pu = Math.Max(1.4 * pg, 1.2 * pg + 1.6 * pq) / 1000;                           // N/mm²·m → kN/m per m genişlik: kN/m² ×1e-3 = N/mm²
            double mSac = pu * c * c / 2, sSac = t * t / 6;                                       // N·mm/mm
            s.Kontroller.Add(new Kontrol($"Basamak sacı guse üstünden konsol ({c:0} mm, şerit)", mSac / sSac, 0.9 * fy, "N/mm²", "Y2"));

            // 2) kama guse boyunca: uçtan a uzaklıkta derinlik d(a) = h·(a − e)/l, kesit = sac (genişlik ar, en çok b) + guse kutusu (gövdeler tw, alt kapak tk)
            double bSac = Math.Min(b, ar);
            (double I, double Sa, double Su) Kesit(double d)
            {
                double a1 = bSac * t, y1 = t / 2;
                double a2 = nb * (hb - t) * t * (ar <= b ? 1 : 0), y2 = t + (hb - t) / 2;      // bükümler yalnız basamakta
                double hw = Math.Max(0, d - tk), a3 = d > 0 ? 2 * tw * hw : 0, y3 = t + hw / 2, a4 = d > 0 ? bw * tk : 0, y4 = t + d - tk / 2;
                double A = a1 + a2 + a3 + a4, yb = (a1 * y1 + a2 * y2 + a3 * y3 + a4 * y4) / A;
                double I = bSac * t * t * t / 12 + a1 * Math.Pow(yb - y1, 2) + (a2 > 0 ? nb * t * Math.Pow(hb - t, 3) / 12 + a2 * Math.Pow(y2 - yb, 2) : 0)
                         + 2 * tw * Math.Pow(hw, 3) / 12 + a3 * Math.Pow(y3 - yb, 2) + bw * Math.Pow(tk, 3) / 12 + a4 * Math.Pow(y4 - yb, 2);
                double alt = Math.Max(t + d, a2 > 0 ? hb : t);
                return (I, I / Math.Max(alt - yb, 1e-6), I / yb);
            }
            double enOran = 0, enM = 0, enMn = 1, enA = 0, sehim = 0; int n = 60;
            double lToplam = lk;                                                                  // uçtan köke (m)
            for (int i = 1; i <= n; i++)
            {
                double a = lToplam * i / n, d = a < luc - 1e-9 ? 0 : Math.Min(gh, GuseUc + (gh - GuseUc) * (a - luc) / Math.Max(glu / 1000, 1e-6));
                var (I, Sa, Su) = Kesit(d);
                double mu = wu * a * a / 2, mn = 0.9 * fy * Math.Min(Sa, Su) / 1e6;
                if (mu / mn > enOran) { enOran = mu / mn; enM = mu; enMn = mn; enA = a; }
                sehim += ws * a * a / 2 * 1e6 * (a * 1000) / (E * I) * (lToplam * 1000 / n);   // birim yük yöntemi: ∫ M·m / EI
            }
            s.Kontroller.Add(new Kontrol($"Kama guse + sac eğilmesi Mu ≤ φMn (en elverişsiz: uçtan {enA * 1000:0} mm)", enM, enMn, "kN·m", "Y2"));
            s.Kontroller.Add(new Kontrol("Konsol sehimi (G+Q) δ ≤ L/150", sehim, lc * 1000 / 150, "mm", "S1"));

            // 3) tek yan yükleme: bir yan 1,2G + 1,6Q, öbür yan 1,2G → yükseltmede dengelenmemiş moment
            double mun = 1.6 * ql * lc * lc / 2 + (G.BasamakTekilYuk > 0 ? 1.6 * G.BasamakTekilYuk * lc : 0), vu = 2 * wu * lc;
            s.Kontroller.Add(new Kontrol("Yükseltme eğilmesi (tek yan yükleme) Mu ≤ φMn", mun, 0.9 * fy * L.Zy / 1e6, "kN·m", "1,2G + 1,6Q tek yan"));
            double aw = MaxA(L.Tw, L.Tw);
            double lw = 2 * (L.H + L.B), sw = L.H * L.B + L.B * L.B / 3;
            double sig = mun * 1e6 / (aw * sw), tau = vu * 1e3 / (aw * lw);
            s.Kontroller.Add(new Kontrol($"Yükseltme – omurga çevre kaynağı (a = {aw.ToString("0.#", Tr)})", Math.Sqrt(sig * sig + tau * tau), fw, "N/mm²", "Y2 / tek yan"));
            // 4) guse kökü: yükseltme / omurga yan yüzüne çevre kaynak (h derinliğinde, B genişliğinde kutu çevresi); sac da yükseltme üstüne kaynaklı (ihmal)
            double muk = wu * lk * lk / 2, lwk = 2 * (gh + bw), swk = bw * gh + gh * gh / 3;
            double sigk = muk * 1e6 / (aw * swk), tauk = wu * lk * 1e3 / (aw * lwk);
            s.Kontroller.Add(new Kontrol($"Kama guse kökü – yükseltme / omurga yan yüzü kaynağı (a = {aw.ToString("0.#", Tr)})", Math.Sqrt(sigk * sigk + tauk * tauk), fw, "N/mm²", "Y2"));
            // 4b) boyuna kaynaklar: kesme akışı q ≈ V / h (kök kesitte kaldıraç kolu ≈ guse yüksekliği) — guse gövdeleri – basamak sacı (iki kaynak) ve kapak sacı – guse gövdeleri (iki kaynak)
            {
                double q = wu * lk * 1e3 / Math.Max(gh, 1);                                       // N/mm
                double aS = MaxA(tw, t), aK = MaxA(tk, tw);
                s.Kontroller.Add(new Kontrol($"Kama guse – basamak sacı boyuna köşe kaynağı (2 × a = {aS.ToString("0.#", Tr)})", q / (2 * aS), fw, "N/mm²", "Y2"));
                s.Kontroller.Add(new Kontrol($"Kapak sacı – guse gövdesi boyuna köşe kaynağı (2 × a = {aK.ToString("0.#", Tr)})", q / (2 * aK), fw, "N/mm²", "Y2"));
            }
            // 5) kama guse kesiti: gövde (profil cidarları) kesmesi, gövde narinliği, basınçtaki kapak sacının yerel burkulması
            double vk = wu * lk;
            s.Kontroller.Add(new Kontrol("Kama guse kökünde kesme Vu ≤ φ·0,6·fy·2·h·tw", vk, 0.9 * 0.6 * fy * 2 * gh * tw / 1e3, "kN", "Y2"));
            double lr = 5.70 * Math.Sqrt(E / fy), lf = 1.40 * Math.Sqrt(E / fy);
            s.Kontroller.Add(new Kontrol("Kama guse gövde narinliği h/tw ≤ 5,70·√(E/fy)", (gh - tk) / tw, lr, "", "—"));
            s.Kontroller.Add(new Kontrol("Kapak sacı (basınç başlığı) b/t ≤ 1,40·√(E/fy)", bw / tk, lf, "", "—"));
            // 6) basamak ucu çökmesi: omurganın burulma dönmesi × konsol boyu + guse sehimi (tek yan hareketli yük; servis)
            double donme = 0; string dk = "—";
            foreach (var kmb in Servis.Where(k => k.Qa > 0 || k.Qb > 0))
                foreach (var hat in M.Hatlar.Where(x => x.Egimli))
                    foreach (var e in hat.Elemanlar.Where(x => x.Tur == ElemanTuru.Limon))
                    {
                        var ax = (e.J.P - e.I.P); double lx = ax.Boy; if (lx < 1e-6) continue;
                        foreach (var d in new[] { e.I, e.J })
                        {
                            double th = Math.Abs((U(d, 3, kmb) * ax.X + U(d, 4, kmb) * ax.Y + U(d, 5, kmb) * ax.Z) / lx);
                            if (th > donme) { donme = th; dk = kmb.Ad; }
                        }
                    }
            double ucCokme = donme * lc * 1000 + sehim;
            s.Kontroller.Add(new Kontrol("Basamak ucu çökmesi (dönme + guse) ≤ L/150", ucCokme, lc * 1000 / 150, "mm", dk, "Tek yan yüklemede basamağın yüklü ucunun omurgaya göre çökmesi (yürürken sallantı hissi)."));
            s.D["Guse h"] = gh; s.D["Guse l"] = glu; s.D["Lc"] = lc; s.D["Mun"] = mun; s.D["Aralik"] = ar; s.D["Donme"] = donme;
            s.Notlar.Add($"Tek omurga: her basamakta limonluk kirişi (omurga) üstüne kısa {L.Ad} yükseltme kaynaklıdır (yokuş yukarı kenarı en az {ymin:0} mm). Basamak sacı yükseltmeye ve yükseltmenin iki yan yüzünden çıkan kama guselere oturur; ayrı konsol / destek profili yoktur. "
                + $"Kama guse aynı profilden kesilir (kök yüksekliği h = {gh:0} mm, uç yüksekliği {GuseUc:0} mm, üst kenar l = {glu:0} mm; basamak ucuna 100 mm kalır), eğik yüzünde {tk:0} mm kapak sacı vardır; kökü yükseltmenin ve onunla aynı hizadaki omurganın yan yüzüne kaynaklıdır. "
                + $"Sahanlıklarda kama guseler en çok {G.SahanlikKonsolAraligi * 100:0} cm arayla doğrudan omurganın yan yüzünden çıkar. "
                + "Hareketli yükün omurganın yalnız bir yanında bulunduğu yüklemeler (tek yan yükleme) omurgada burulma, yükseltmede dengelenmemiş moment oluşturur; her ikisi de hesaba katılmıştır.");
        }

        // ------------------------------------------------------------------ mesnet tepkileri ve bağlantılar
        private void TepkileriTopla()
        {
            foreach (var d in M.Dugumler.Where(d => d.Mesnet != null))
            {
                var t = new Tepki { D = d };
                for (int i = 0; i < 6; i++) { t.G[i] = _rG[d.No * 6 + i]; t.Q[i] = _rQ[d.No * 6 + i]; }
                t.NMax = double.MinValue; t.NMin = double.MaxValue;
                foreach (var k in Dayanim)
                {
                    var (nn, v, mm) = MesnetKuvveti(d, k);
                    t.NMax = Math.Max(t.NMax, nn); t.NMin = Math.Min(t.NMin, nn); t.VMax = Math.Max(t.VMax, v); t.MMax = Math.Max(t.MMax, mm);
                }
                Tepkiler.Add(t);
            }
        }

        /// <summary>Mesnet yüzeyine göre tasarım kuvvetleri: N (beton yüzeyine dik; basınç +, çekme −), V (yüzeye paralel), M.</summary>
        public (double N, double V, double M) MesnetKuvveti(Dugum d, Kombinasyon k)
        {
            double rx = R(d, 0, k), ry = R(d, 1, k), rz = R(d, 2, k);
            double mm = Math.Sqrt(Math.Pow(R(d, 3, k), 2) + Math.Pow(R(d, 4, k), 2) + Math.Pow(R(d, 5, k), 2));
            if (d.Mesnet == "Betonarme")
            {
                // kirişin / perdenin yan yüzüne alın levhası: yüzey normali limon doğrultusu
                double nn = rx * d.IcYon.X + ry * d.IcYon.Y, tt = -rx * d.IcYon.Y + ry * d.IcYon.X;
                return (nn, Math.Sqrt(rz * rz + tt * tt), mm);
            }
            return (d.Tavan ? -rz : rz, Math.Sqrt(rx * rx + ry * ry), mm);   // kolon başı (kiriş altı): aşağı çeken tepki ankrajda çekme
        }

        /// <summary>
        /// Betonarme yan yüz levhasında momentin levha eksenlerine ayrışımı (kN·m): Ms yatay eksen etrafında (sıralar arası kolla, üst sıra çekmede),
        /// Mc düşey eksen etrafında (sütunlar arası kolla), Tor levhaya dik eksen etrafında (ankrajlarda kesme). Döşeme / kolon ayağında yön belirsiz: NaN.
        /// </summary>
        public (double Ms, double Mc, double Tor) MesnetMoment(Dugum d, Kombinasyon k)
        {
            if (d.Mesnet != "Betonarme") return (double.NaN, double.NaN, 0);
            double mx = R(d, 3, k), my = R(d, 4, k), mz = R(d, 5, k);
            double nx = d.IcYon.X, ny = d.IcYon.Y;
            return (Math.Abs(-mx * ny + my * nx), Math.Abs(mz), Math.Abs(mx * nx + my * ny));
        }

        /// <summary>Köşe kaynağında birleşen iki parçanın kalınlığına göre en büyük boğaz kalınlığı: a = 0,7·t_min (0,5 mm'ye aşağı yuvarlanır).</summary>
        public static double MaxA(double t1, double t2) => Math.Max(2.5, Math.Floor(1.4 * Math.Min(t1, t2)) / 2);
        /// <summary>Köşebent kol kalınlığı (mm), ör. "L50x50x5" → 5.</summary>
        public static double KosebentT(string ad)
        {
            var p = (ad ?? "L50x50x5").ToUpperInvariant().TrimStart('L').Split('X', '*');
            return p.Length >= 3 && double.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t) ? t : 5;
        }
        /// <summary>Kolon ayağı levhası – kolon kaynağı.</summary>
        public double KaynakKolonAyagi => MaxA(M.Kolon.Tw, Duzen("Kolon ayağı").T);
        /// <summary>Mesnet düğümünde profil – levha kaynağı (a = 0,7·t_min).</summary>
        public double KaynakMesnet(Dugum d) => MaxA(MesnetProfili(d).Tw, Duzen(d).T);
        /// <summary>Limon – betonarme alın levhası kaynağı.</summary>
        public double KaynakAlin => MaxA(M.Limon.Tw, Duzen("Betonarme").T);
        /// <summary>Limon ayağı – döşeme taban levhası kaynağı.</summary>
        public double KaynakTaban => MaxA(M.Limon.Tw, Duzen("Döşeme").T);
        /// <summary>Kolon başlık levhası – kiriş / kolon kaynağı.</summary>
        public double KaynakBaslik => MaxA(Math.Min(M.Kolon.Tw, M.Limon.Tw), Duzen("Kolon ayağı").T);
        /// <summary>Basamak köşebendi – limon gövdesi kaynağı.</summary>
        public double KaynakKosebent => MaxA(KosebentT(G.BasamakKosebent), M.Limon.Tw);

        /// <summary>Mesnet türüne göre seçilen levha + ankraj düzeni ("Kolon ayağı", "Betonarme", "Döşeme").</summary>
        public AnkrajDuzeni Duzen(string tur) => _duzen.TryGetValue(tur, out var d) ? d : new AnkrajDuzeni();
        /// <summary>Mesnet düğümünün levha + ankraj düzeni (elle ayarlı ya da grubunun).</summary>
        public AnkrajDuzeni Duzen(Dugum d) => d != null && _duzenD.TryGetValue(d, out var a) ? a : Duzen(d?.Mesnet ?? "");
        private readonly Dictionary<Dugum, AnkrajDuzeni> _duzenD = new();
        private readonly Dictionary<Dugum, (double T, double V)> _kapD = new();
        private readonly Dictionary<string, AnkrajDuzeni> _duzen = new();
        private readonly Dictionary<string, (double T, double V)> _grupKapasite = new();   // mesnet türüne göre grup çekme / kesme tasarım dayanımı (kN)

        /// <summary>Betonarme kiriş mesnedinde üst ankraj sırasının kat kotundan derinliği (m): limon ucunun gerçek kotundan; en az kenar mesafesi sağlanır.</summary>
        public double UstAnkrajDerinligi(Dugum d, AnkrajDuzeni a = null)
        {
            a ??= Duzen(d);
            var hat = M.Hatlar.First(x => x.Ana[0].D == d || x.Ana[^1].D == d);
            bool basta = hat.Ana[0].D == d;
            double ust = hat.Ust(basta ? 0 : hat.L, basta ? 1 : -1);
            return AlinUstDerinligi(d, a) + a.KenarY0 / 1000;
        }

        /// <summary>
        /// Alın levhası üst kenarının kat kotundan (kiriş üstü) derinliği (m): levha limon ucuna ortalanır, kiriş üstünü aşmaz (gerekirse aşağı kaydırılır).
        /// </summary>
        public double AlinUstDerinligi(Dugum d, AnkrajDuzeni a = null)
        {
            a ??= Duzen(d);
            var hat = M.Hatlar.First(x => x.Ana[0].D == d || x.Ana[^1].D == d);
            bool basta = hat.Ana[0].D == d;
            double ust = hat.Ust(basta ? 0 : hat.L, basta ? 1 : -1);
            double merkez = M.MesnetKotu(d.P.Plan) - (ust - hat.H / 2);                    // limon ucu merkezinin kat kotundan derinliği
            return Math.Max(0, merkez - a.L / 2000);
        }

        /// <summary>Aday levha + ankraj düzenleri, ucuzdan pahalıya (ankraj sayısı ve boyu + levha ağırlığı).</summary>
        /// <summary>Gömme derinliği beton elemanın kalınlığına göre: kalınlığın %70'i (10 mm'ye yuvarlanır), arkada en az 2·d0 beton, en çok 250 mm, en az max(60; 4d).</summary>
        public static double HefSec(double ha, double d, bool genis = false) =>
            Math.Max(Math.Max(60, 4 * d), Math.Min(genis ? 20 * d : 250, Math.Floor(Math.Min(0.7 * ha, ha - 2 * (d + 2)) / 10) * 10));

        /// <summary>Formdan girilen levha (B × L × T), ankraj çapı ve adedinden düzen; aralıklar levha kenar payından, hef eleman kalınlığından.</summary>
        private static AnkrajDuzeni ElleDuzen(double b, double l, double t, double d, int adet, double ha)
        {
            double e = AnkrajDuzeni.KenarPayi(d); int ny = Math.Max(2, adet / 2);
            return new AnkrajDuzeni { D = d, Ny = ny, B = b, L = l, T = t, Sx = Math.Max(b - 2 * e, 10), Sy = Math.Max((l - 2 * e) / (ny - 1), 10), Hef = HefSec(ha, d) };
        }

        /// <summary>
        /// Aday levha + ankraj düzenleri, ucuzdan pahalıya: M12–M24; profilin iki yanında 2 sütun (gerekirse her yanda ikişer, 4 sütun) × 2–5 sıra;
        /// ankraj sayısı 4'ten 20'ye kadar artar.
        /// </summary>
                /// <summary>Orta açıklık (profilin iki yanındaki sütunlar arası, mm): profil genişliği + her yanda somun / pul ve kaynak payı; en az 6d, 10 mm'ye yukarı yuvarlanır.</summary>
        public static double SxOto(Kesit profil, double d) => Math.Ceiling(Math.Max(6 * d, Math.Min(profil.B, profil.H) + 2 * d + 30) / 10) * 10;

        /// <summary>
        /// Seçilen çap, sütun ve sıra sayısına göre önerilen levha ve aralıklar (mm): orta açıklık kesitten, dış sütun aralığı 6d,
        /// sıra aralığı en az 6d ve levha boyu profilden en az 40 mm büyük olacak şekilde; levha kenarı delik kenar payı kadar.
        /// </summary>
        public static (double B, double L, double Sx, double Sx2, double Sy) OnerilenOlculer(Kesit profil, string tur, double d, int nx, int ny, double kirisH = 0)
        {
            double e = AnkrajDuzeni.KenarPayi(d), sx = SxOto(profil, d), sx2 = nx > 2 ? Math.Ceiling(6 * d / 10) * 10 : 0;
            double minB = Math.Min(profil.B, profil.H) + 40, minL = tur == "Kolon ayağı" ? minB : Math.Max(profil.B, profil.H) + 40;
            ny = Math.Max(ny, 2);
            double et = tur == "Betonarme" ? Math.Max(e, Math.Max(6 * d, 80)) : e;        // betonarme: levha üstü kiriş üstünde, üst sıra kiriş üstünden ≥ 6d
            double l = Math.Ceiling(Math.Max((ny - 1) * 6 * d + et + e, minL) / 10) * 10;
            double eb = e;
            if (tur == "Betonarme" && kirisH > 0) { l = Math.Min(l, kirisH); eb = Math.Max(e, Math.Max(6 * d, 80) - (kirisH - l)); }   // alt sıra kiriş altından ≥ 6d
            double sy = Math.Floor((l - et - eb) / (ny - 1) / 5) * 5;
            double b = Math.Ceiling(Math.Max(sx + 2 * sx2 + 2 * e, minB) / 10) * 10;
            return (b, l, sx, sx2, sy);
        }

        private static List<AnkrajDuzeni> Adaylar(Kesit profil, double ha, bool genis = false, double[] caplar = null)
        {
            var r = new List<AnkrajDuzeni>();
            foreach (double d in caplar ?? new[] { 12.0, 16, 20, 24 })
            {
                double e = AnkrajDuzeni.KenarPayi(d);                       // delik – levha kenarı
                double sx = SxOto(profil, d);                                                    // orta açıklık: kesite göre (ankraj profilin yanında, somun / kaynak erişimi)
                foreach (int nx in new[] { 2, 4 })
                    foreach (double s2 in nx > 2 ? new[] { Math.Ceiling(6 * d / 10) * 10, Math.Ceiling(6 * d / 10) * 10 + 50 } : new[] { 0.0 })
                    foreach (int ny in new[] { 2, 3, 4, 5 })
                            foreach (double sy in new[] { sx, 100.0, 120, 150, 180, 220 }.Distinct())
                                foreach (double t in new[] { 12.0, 15, 20, 25 })
                                {
                                    double hef = HefSec(ha, d, genis);
                                    if (sy < 6 * d) continue;
                                    var a = new AnkrajDuzeni { D = d, Nx = nx, Ny = ny, Sx = sx, Sx2 = nx > 2 ? s2 : 0, Sy = sy, Hef = hef, T = t };
                                    a.B = a.Genislik + 2 * e; a.L = (ny - 1) * sy + 2 * e;
                                    a.Maliyet = a.Adet * (1.0 + 0.012 * hef * d / 12) + a.B * a.L * t * 7.85e-6;
                                    r.Add(a);
                                }
            }
            return r.OrderBy(a => a.Maliyet).ToList();
        }

        /// <summary>Mesnet grubu: aynı levha / ankraj düzenini paylaşan mesnet düğümleri (program seçimi) ya da elle ayarlı tek düğüm.</summary>
        public sealed class MesnetGrup { public string Tur; public List<Dugum> Dugumler = new(); public ElemanSonuc S; public AnkrajDuzeni A; public bool Elle; public Kesit Profil; }
        public readonly List<MesnetGrup> MesnetGruplari = new();

        /// <summary>Mesnet düğümünün bağlandığı hat (limon / kiriş).</summary>
        public Hat HatOf(Dugum d) => M.Hatlar.FirstOrDefault(x => x.Ana[0].D == d || x.Ana[^1].D == d || x.AyakDugum == d);
        /// <summary>Mesnet düğümüne bağlanan profil: hattın kesiti ya da kolon kesiti.</summary>
        public Kesit MesnetProfili(Dugum d) => d.Mesnet == "Kolon ayağı" ? (KolonOf(d)?.K ?? M.Kolon) : (HatOf(d)?.K ?? M.Limon);

        /// <summary>Kolon ayağı / kolon başı düğümünün kolonu.</summary>
        public KolonB KolonOf(Dugum d) => M.Kolonlar.FirstOrDefault(k => k.Alt == d || k.Bas == d);
        /// <summary>Düğümün levhası betonarme kiriş üstünde (ayak) / altında (baş) mı: kirişin bandı.</summary>
        public Altlik.KirisBant KirisBandi(Dugum d) { var k = KolonOf(d); return k?.Bant != null && (d.Tavan || G.Baslangic == Baslangic.KatArasi) ? k.Bant : null; }

        private void BaglantiKontrol()
        {
            double sonsuz = double.PositiveInfinity;
            double kenar = G.KenarMesafesi > 0 ? G.KenarMesafesi : sonsuz;
            var (bkB, bkH) = M.A.BetonKirisBoyut();
            string tabanAd = G.Baslangic == Baslangic.TemelUstu ? "temelde" : "döşemede"; double tabanT = G.Baslangic == Baslangic.TemelUstu ? Math.Max(G.TemelKalinligi, 200) : G.DosemeKalinligi;
            string doseme = G.KenarMesafesi > 0
                ? $"Ankrajlar {tabanT:0} mm kalınlığındaki {tabanAd}; en yakın kenara uzaklık {G.KenarMesafesi:0} mm alınmıştır."
                : $"Ankrajlar {tabanT:0} mm kalınlığındaki {tabanAd}; kenardan uzak (kenar etkisi yok) kabul edilmiştir.";

            // formdaki genel elle düzen (otomatik seç kapalıysa) → kısıt
            ElemanAyar Form(bool oto, double b, double l, double t, double d, int adet, double hef) =>
                oto ? (hef > 0 ? new ElemanAyar { Hef = hef } : null)
                    : new ElemanAyar { LevhaB = b, LevhaL = l, LevhaT = t, Cap = d, Sutun = 2, Sira = Math.Max(2, adet / 2), Hef = hef > 0 ? hef : null };

            foreach (var tur in new[] { "Kolon ayağı", "Döşeme", "Betonarme" })
            {
                var tum = M.Dugumler.Where(d => d.Mesnet == tur).ToList();
                if (tum.Count == 0) continue;
                bool kolonTur = tur == "Kolon ayağı";
                var genel = kolonTur ? Form(G.KolonAnkrajOto, G.KolonLevhaB, G.KolonLevhaL, G.KolonLevhaT, G.KolonAnkrajCapi, G.KolonAnkrajAdet, G.KolonHef)
                                     : Form(G.KirisAnkrajOto, G.KirisLevhaB, G.KirisLevhaL, G.KirisLevhaT, G.KirisAnkrajCapi, G.KirisAnkrajAdet, G.KirisHef);
                // gruplar: elle ayarlı düğüm tek başına; diğerleri bağlanan profile göre
                var gruplar = new List<MesnetGrup>();
                foreach (var d in tum.Where(d => G.ElleAyar(d.Ad)?.AnkrajVar == true)) gruplar.Add(new MesnetGrup { Tur = tur, Dugumler = { d }, Elle = true, Profil = MesnetProfili(d) });
                foreach (var gp in tum.Where(d => G.ElleAyar(d.Ad)?.AnkrajVar != true).GroupBy(d => (MesnetProfili(d).Ad, KirisBandi(d) != null)))
                    gruplar.Add(new MesnetGrup { Tur = tur, Dugumler = gp.ToList(), Profil = MesnetProfili(gp.First()) });
                foreach (var gr in gruplar)
                {
                    var kisit = gr.Elle ? G.ElleAyar(gr.Dugumler[0].Ad) : genel;
                    string adlar = string.Join(", ", gr.Dugumler.Select(d => d.Ad));
                    string ad = (tur switch { "Kolon ayağı" => "Kolon ayağı", "Döşeme" => "Döşeme mesnedi", _ => "Betonarme mesnedi" }) + $" {adlar}"
                              + (tur switch { "Kolon ayağı" => " (taban levhası ve ankraj)", "Döşeme" => " (limonluk kirişi ayağı ve ankraj)", _ => " (alın levhası ve ankraj)" });
                    double ha = tur == "Betonarme" ? bkB * 1000 : G.Baslangic == Baslangic.TemelUstu ? Math.Max(G.TemelKalinligi, 200) : G.DosemeKalinligi;   // temel üstünde temel kalınlığı
                    var dg = gr.Dugumler;
                    var bant = dg.Select(KirisBandi).FirstOrDefault(x => x != null);
                    if (bant != null) { ha = dg.Select(KirisBandi).Min(x => x.H) * 1000; ad = ad.Replace("taban levhası", "taban / başlık levhası"); }
                    (double, double, double) Kenarlar(AnkrajDuzeni a)
                    {
                        if (bant != null)
                        {
                            // kiriş üstü / altı levha: sıralar kiriş enine (L), ankrajlar kiriş yan yüzlerinden ≥ max(6d; 80); levha kiriş dışına çıkmaz,
                            // gerekirse kolon ekseni kiriş içine kaydırılır (yalnız gerektiği kadar)
                            double c1 = sonsuz, c2 = sonsuz;
                            foreach (var d in dg)
                            {
                                var (k1, k2, _) = KolonKenar(d, a);
                                c1 = Math.Min(c1, k1); c2 = Math.Min(c2, k2);
                            }
                            return (c1, c2, Math.Min(c1, c2));
                        }
                        if (tur != "Betonarme") return (kenar, sonsuz, kenar);
                        double cUst = dg.Min(d => UstAnkrajDerinligi(d, a)) * 1000, cAlt = bkH * 1000 - cUst - (a.Ny - 1) * a.Sy;
                        if (dg.Max(d => AlinUstDerinligi(d, a)) * 1000 + a.L > bkH * 1000 + 1e-6) cAlt = Math.Min(cAlt, 0);   // levha kirişin altından taşıyor
                        return (cUst, cAlt, cAlt);
                    }
                    string Yer(AnkrajDuzeni a)
                    {
                        if (bant != null)
                        {
                            var (k1, k2, ky) = KolonKenar(dg[0], a);
                            var kb = KolonOf(dg[0]);
                            return $"Levhalar {bant.B * 100:0}/{bant.H * 100:0} cm betonarme kirişin ({bant.Ad}) üst yüzünde (kolon ayağı) ve üst kattaki aynı kesitli kirişin alt yüzündedir (kolon başı); levha kiriş genişliğini aşmaz, ankraj sıraları kiriş enine dizilir: kiriş yan yüzlerine uzaklık {Math.Min(k1, k2):0} / {Math.Max(k1, k2):0} mm (en az max(6d; 80))."
                                 + (Math.Abs(ky) > 0.5 ? $" Bunun için kolon ekseni kiriş içine {Math.Abs(ky):0} mm kaydırılmıştır." : " Kolon ekseni çizildiği yerdedir.");
                        }
                        if (tur != "Betonarme") return doseme;
                        var (cu, ca, _) = Kenarlar(a);
                        return $"Alın levhası {bkB * 100:0}/{bkH * 100:0} cm betonarme kirişin yan yüzündedir: üst ankraj sırası kiriş üstünden {cu:0} mm, alt sıra kiriş altından {ca:0} mm uzaktadır; düşey kesme kirişin alt kenarına doğru etkir.";
                    }
                    Tasarla(gr, ad, ha, Kenarlar, Yer, kisit);
                    if (bant != null) foreach (var d in dg) { var kb = KolonOf(d); double ky = KolonKenar(d, gr.A).Kayma / 1000; if (Math.Abs(ky) > Math.Abs(kb.Kayma)) kb.Kayma = ky; }
                    MesnetGruplari.Add(gr);
                }
                var ilk = gruplar.FirstOrDefault(x => !x.Elle) ?? gruplar[0];
                _duzen[tur] = ilk.A;
                if (tur == "Kolon ayağı") KolonAyagi = ilk.S; else if (tur == "Döşeme") AltMesnet = ilk.S; else UstMesnet = ilk.S;
            }
        }

        /// <summary>
        /// Kiriş üstü / altı kolon levhasında ankraj sıralarının kiriş yan yüzlerine uzaklıkları (mm) ve gereken eksen kaydırması (mm):
        /// kolon ekseni çizildiği yerde kalır; levha ya da ankraj kenar mesafesi (max(6d; 80)) kirişe sığmıyorsa yalnız gerektiği kadar kirişin içine kayar.
        /// </summary>
        public (double C1, double C2, double Kayma) KolonKenar(Dugum d, AnkrajDuzeni a)
        {
            var b = KirisBandi(d); if (b == null) return (double.PositiveInfinity, double.PositiveInfinity, 0);
            double yari = (a.Ny - 1) * a.Sy / 2, cMin = Math.Max(6 * a.D, 80), gerek = Math.Max(a.L / 2, yari + cMin);
            double n1 = b.C1 * 1000, n2 = b.C2 * 1000, kay = 0;                       // n1: 1. yüze, n2: 2. yüze (mm)
            if (n1 < gerek) kay = gerek - n1; else if (n2 < gerek) kay = -(gerek - n2);
            n1 += kay; n2 -= kay;
            if (n1 < a.L / 2 - 1e-6 || n2 < a.L / 2 - 1e-6) return (-1, -1, kay);    // levha kirişe sığmıyor
            return (n1 - yari, n2 - yari, kay);
        }

        /// <summary>Kısıta uyan aday düzenler: verilen çap / sütun / sıra süzülür, verilen levha ölçüsü, aralık ve hef uygulanır.</summary>
        private static List<AnkrajDuzeni> KisitliAdaylar(Kesit profil, double ha, ElemanAyar k, bool genis)
        {
            var caplar = k?.Cap is double c0 ? new[] { c0 } : null;
            var l = Adaylar(profil, ha, genis, caplar);
            if (k == null) return l;
            var r = new List<AnkrajDuzeni>();
            foreach (var a in l)
            {
                if (k.Sutun is int nx && a.Nx != nx) continue;
                if (k.Sira is int ny && a.Ny != ny) continue;
                double e = AnkrajDuzeni.KenarPayi(a.D);
                if (k.AralikX is double sx2 && a.Nx > 2) a.Sx2 = sx2;                         // dış sütun aralığı (orta açıklık kesitten)
                if (k.AralikY is double sy) a.Sy = sy;
                if (k.LevhaB is double b) a.B = b;
                else a.B = Math.Max(a.B, a.Genislik + 2 * e);
                if (k.LevhaL is double ll) { a.L = ll; if (k.AralikY == null) a.Sy = Math.Max((ll - 2 * e) / Math.Max(a.Ny - 1, 1), 10); }
                else a.L = Math.Max(a.L, (a.Ny - 1) * a.Sy + 2 * e);
                if (k.LevhaT is double t) a.T = t;
                if (k.Hef is double hf) a.Hef = hf;
                r.Add(a);
            }
            // sütun / sıra verilip listede yoksa (ör. 6 sıra): tek aday üret
            if (r.Count == 0)
            {
                double d = k.Cap ?? 16, e = AnkrajDuzeni.KenarPayi(d);
                var a = new AnkrajDuzeni { D = d, Nx = k.Sutun ?? 2, Ny = Math.Max(k.Sira ?? 2, 2), T = k.LevhaT ?? 15, Hef = k.Hef ?? HefSec(ha, d) };
                a.Sx2 = a.Nx > 2 ? Math.Ceiling(6 * d / 10) * 10 : 0;
                a.Sx = SxOto(profil, d); if (a.Nx > 2 && k.AralikX is double s2k) a.Sx2 = s2k;
                a.Sy = k.AralikY ?? (k.LevhaL is double ll ? Math.Max((ll - 2 * e) / (a.Ny - 1), 10) : Math.Max(6 * d, 100));
                a.B = k.LevhaB ?? a.Genislik + 2 * e; a.L = k.LevhaL ?? (a.Ny - 1) * a.Sy + 2 * e;
                r.Add(a);
            }
            return r;
        }

        private void Tasarla(MesnetGrup gr, string ad, double ha, Func<AnkrajDuzeni, (double C1, double C2, double Kesme)> kenarlar, Func<AnkrajDuzeni, string> yer, ElemanAyar kisit)
        {
            double sonsuz = double.PositiveInfinity;
            string tur = gr.Tur; var profil = gr.Profil;
            var kuvvet = gr.Dugumler.SelectMany(d => Dayanim.Select(k => { var (n, v, m) = MesnetKuvveti(d, k); var (ms, mc, tor) = MesnetMoment(d, k); return (K: $"{k.Ad} ({d.Ad})", N: n, V: v, M: m, Ms: ms, Mc: mc, Tor: tor); })).ToList();
            double minB = Math.Min(profil.B, profil.H) + 40, minL = Math.Max(profil.B, profil.H) + 40;
            if (tur == "Döşeme" && !M.Hatlar.Any(x => x.AyakDugum != null))
            {
                // eğik limon ayağı yatay kesimle levhaya oturur: kol boyunca (B) oturma izi H / sin α, enine (L) profil genişliği
                double tg = M.OrtBasamak > 0 ? M.RihtH / M.OrtBasamak : 0.6, sn = tg / Math.Sqrt(1 + tg * tg);
                minB = Math.Max(minB, profil.H / Math.Max(sn, 0.2) + 40); minL = profil.B + 40;
            }
            if (tur == "Kolon ayağı") minL = minB;
            List<AnkrajDuzeni> Buyut(List<AnkrajDuzeni> l, ElemanAyar k)
            {
                foreach (var x in l) { if (k?.LevhaB == null && x.B < minB) x.B = minB; if (k?.LevhaL == null && x.L < minL) x.L = minL; }
                return l;
            }
            // önce hef ≤ 250, sonra (hef verilmemişse) kesit müsaitse daha derin gömme
            var liste = Buyut(KisitliAdaylar(profil, ha, kisit, false), kisit);
            if (kisit?.Hef == null) liste.AddRange(Buyut(KisitliAdaylar(profil, ha, kisit, true), kisit).Where(x => x.Hef > HefSec(ha, x.D) + 1));
            foreach (var a in liste) Dagit(a, kisit);
            // ankrajları levhaya yay: kenarlarda yönetmelik payı (1,5·d0), betonarme yan yüzde üst sıra kiriş üstünden en az 6d;
            // verilmemiş aralıklar kalan boyu eşit böler (4 sütunda dış sütunlar levha enine yayılır)
            void Dagit(AnkrajDuzeni a, ElemanAyar k)
            {
                double e = AnkrajDuzeni.KenarPayi(a.D);
                if (a.Nx > 2 && k?.AralikX == null) a.Sx2 = Math.Max(Math.Floor((a.B - a.Sx - 2 * e) / 2 / 5) * 5, 10);
                double et = e, eb = e;
                if (tur == "Betonarme")
                {
                    // ankrajlar kirişin betonuna girer: üst sıra kiriş üstünden, alt sıra kiriş altından en az max(6d; 80) uzakta
                    double cMin = Math.Max(6 * a.D, 80), hK = M.A.BetonKirisBoyut().H * 1000;
                    double ustD = gr.Dugumler.Min(d => AlinUstDerinligi(d, a)) * 1000, altD = gr.Dugumler.Max(d => AlinUstDerinligi(d, a)) * 1000 + a.L;
                    et = Math.Max(e, cMin - ustD);
                    eb = Math.Max(e, cMin - (hK - altD));
                }
                if (a.Ny < 2) return;
                if (k?.AralikY == null) a.Sy = Math.Max(Math.Floor((a.L - et - eb) / (a.Ny - 1) / 5) * 5, 10);
                double bos = a.L - (a.Ny - 1) * a.Sy;
                a.UstKenar = Math.Max(et, Math.Min(bos - eb, bos / 2));
            }
            ElemanSonuc enIyi = null; AnkrajDuzeni enIyiA = null;
            foreach (bool filtre in new[] { true, false })
            {
                foreach (var a in liste)
                {
                    var (c1, c2, kes) = kenarlar(a);
                    if (filtre && (c1 < 6 * a.D || c2 < 6 * a.D)) continue;
                    var s = Ankraj(ad, kuvvet, profil, a, sonsuz, sonsuz, c1, c2, kes, ha);
                    if (enIyi == null || s.Oran < enIyi.Oran) { enIyi = s; enIyiA = a; }
                    if (s.Yeterli) { enIyi = s; enIyiA = a; break; }
                }
                if (enIyi != null) break;
            }
            if (enIyi == null) { enIyiA = new AnkrajDuzeni(); var (c1, c2, kes) = kenarlar(enIyiA); enIyi = Ankraj(ad, kuvvet, profil, enIyiA, sonsuz, sonsuz, c1, c2, kes, ha); }
            string adlar = string.Join(", ", gr.Dugumler.Select(d => d.Ad));
            if (!enIyi.Yeterli)
            {
                // çözüm önerisi: kısıtlı (elle) düzen yetmiyorsa kısıtsız ilk yeterli aday; hiçbiri yetmiyorsa sebep ve yapılacak
                AnkrajDuzeni cozum = null;
                if (kisit != null)
                    foreach (var a in Buyut(Adaylar(profil, ha), null).Concat(Buyut(Adaylar(profil, ha, true), null).Where(x => x.Hef > HefSec(ha, x.D) + 1)))
                    {
                        var (c1, c2, kes) = kenarlar(a);
                        if (c1 < 6 * a.D || c2 < 6 * a.D) continue;
                        if (Ankraj(ad, kuvvet, profil, a, sonsuz, sonsuz, c1, c2, kes, ha).Yeterli) { cozum = a; break; }
                    }
                string oneri;
                if (cozum != null)
                    oneri = $"Öneri – {adlar}: girilen düzen ({enIyiA.Tanim}) yetmiyor; {cozum.Tanim} ({cozum.Nx} sütun × {cozum.Ny} sıra) yeterli. Elle değerleri silerseniz (\"Programa bırak\") program bunu kullanır.";
                else
                {
                    double mMax = kuvvet.Max(q => q.M);
                    var neden = new List<string>();
                    bool ank = gr.Dugumler.Any(d => d.Ankastre);
                    if (tur == "Betonarme" && ank) neden.Add($"ankastre mesnet momenti {mMax:0.0} kN·m ankrajları çekmeye zorluyor → mesnedi mafsallı yapın (moment limonluk kirişi açıklığına geçer)");
                    if (tur == "Kolon ayağı" && ank) neden.Add($"kolon ayağı momenti {mMax:0.0} kN·m → kolon ayağını mafsallı yapın");
                    if (tur == "Betonarme") neden.Add($"beton kiriş {(string.IsNullOrWhiteSpace(M.A.BetonKirisAdi) ? "" : M.A.BetonKirisAdi + " ")}{ha:0} mm genişliğinde: gömme derinliği en çok {HefSec(ha, 24, true):0} mm olabiliyor → daha geniş kiriş / perde ya da kirişi saran (bulonlu karşı levhalı) bağlantı");
                    else if (gr.Dugumler.Any(x => KirisBandi(x) != null)) neden.Add($"levha {M.A.KirisBandi(gr.Dugumler[0].P.Plan)?.Ad ?? "kiriş"} genişliğine sığmak zorunda (enine en çok kiriş genişliği) → kolon kesitini / kolon yükünü azaltın (ara sahanlığa ek mesnet), levhayı kiriş boyunca uzatın ya da kirişi saran bulonlu kelepçe bağlantı");
                    else neden.Add($"döşeme {ha:0} mm kalınlığında: gömme derinliği sınırlı → döşemede kalınlaştırma (başlık) ya da ayağı kiriş üstüne oturtma");
                    if (KimyasalHarclar.Bul(G.KimyasalHarc).Tau < 7) neden.Add("aderans belirleyiciyse epoksi enjeksiyon harcı seçin");
                    oneri = $"Öneri – {adlar}: en çok 20 ankrajlı (4 sütun × 5 sıra, M24'e kadar) düzenler de yetmiyor. Seçenekler: " + string.Join("  ", neden.Select((x, i) => $"({i + 1}) {x}")) + ". \"Yetersizleri Çöz\" düğmesi uygun olanı uygular.";
                }
                M.Uyarilar.Add(oneri);
                enIyi.Notlar.Add(oneri.Replace(" Elle değerleri silerseniz (\"Programa bırak\") program bunu kullanır.", "").Replace("girilen düzen", "seçilen düzen").Replace(" \"Yetersizleri Çöz\" düğmesi uygun olanı uygular.", ""));
            }
            enIyi.Anahtar = gr.Dugumler[0].Ad;
            gr.S = enIyi; gr.A = enIyiA;
            foreach (var d in gr.Dugumler) { _duzenD[d] = enIyiA; _kapD[d] = (enIyi.D["TcapGrup"], enIyi.D["VcapGrup"]); }
            enIyi.Notlar.Add(yer(enIyiA));
            enIyi.Notlar.Add((kisit == null ? "Levha ve ankraj düzeni, tüm kontrolleri sağlayan en ekonomik seçenek olarak belirlenmiştir. " : "")
                + (kisit?.Hef != null ? $"Gömme derinliği hef = {enIyiA.Hef:0} mm alınmıştır (beton eleman kalınlığı {ha:0} mm)." : enIyiA.Hef > 250 ? $"hef = 250 mm ile yeterli düzen bulunamadığından gömme derinliği beton eleman kalınlığının ({ha:0} mm) izin verdiği hef = {enIyiA.Hef:0} mm'ye çıkarılmıştır (kalınlığın en çok %70'i, arkada en az 2·d0 beton, en çok 20d)." : $"Gömme derinliği beton eleman kalınlığına ({ha:0} mm) göre hef = {enIyiA.Hef:0} mm seçilmiştir (kalınlığın %70'i, en çok 250 mm)."));
        }

        /// <summary>
        /// Levha + 2 × Ny ankraj. Ankraj çeliği ÇYTHYE 13.3; beton ACI 318-19 Bölüm 17 (çatlamış beton):
        /// koni kopması (kenar etkili), kimyasal ankrajda aderans, kesmede kenar kopması, kaldıraçlı kopma, çekme–kesme etkileşimi.
        /// N basınç (+) / çekme (−), V, M (kN, kN·m). cx*, cy*: en dış ankraj sırasından beton kenarına uzaklık (mm; sonsuz = kenar yok);
        /// kesmeKenar: kesme yönündeki kenara ön sıranın uzaklığı; ha: beton eleman kalınlığı (mm).
        /// </summary>
        private ElemanSonuc Ankraj(string ad, List<(string K, double N, double V, double M, double Ms, double Mc, double Tor)> kuvvet, Kesit p, AnkrajDuzeni dz, double cx1, double cx2, double cy1, double cy2, double kesmeKenar, double ha)
        {
            var a = new ElemanSonuc { Ad = ad, Kesit = dz.Tanim };
            double d = dz.D, ab = Math.PI * d * d / 4, fub = G.AnkrajSinifi switch { "4.6" => 400, "8.8" => 800, "10.9" => 1000, _ => 500 };
            double fnt = 0.75 * fub, fnv = 0.45 * fub, phiB = 0.75;
            double sx = dz.Sx, sx2 = dz.Nx > 2 ? dz.Sx2 : 0, wT = dz.Genislik, sy = dz.Sy, hef = dz.Hef, tp = dz.T; int nx = dz.Nx, ny = dz.Ny, nA = dz.Adet;
            double Gen(double sinir) => Math.Min(sx, sinir) + 2 * Math.Min(sx2, sinir);      // sütunlar arası izdüşüm (her aralık sınırlı)
            double fck = double.TryParse((G.Beton ?? "C25").TrimStart('C', 'c').Split('/')[0], out var fv) ? fv : 25;
            double tau = KimyasalHarclar.Bul(G.KimyasalHarc).Tau;
            const double phiN = 0.65, phiV = 0.70, kc = 7;                                             // sonradan takılan ankraj, çatlamış beton
            bool Sonlu(double x) => !double.IsInfinity(x);
            // --- çekme: beton koni kopması (17.6.2)
            double c15 = 1.5 * hef;
            double nb = kc * Math.Sqrt(fck) * Math.Pow(hef, 1.5);                                   // N
            double X = Math.Min(cx1, c15) + Gen(3 * hef) + Math.Min(cx2, c15), Y = Math.Min(cy1, c15) + (ny - 1) * Math.Min(sy, 3 * hef) + Math.Min(cy2, c15);
            double anco = 9 * hef * hef, ancT = X * Y, anc2 = Math.Min(ancT, X * (Math.Min(Math.Min(cy1, cy2), c15) + c15));
            double cmin = Math.Min(Math.Min(cx1, cx2), Math.Min(cy1, cy2));
            double psiN = cmin < c15 ? 0.7 + 0.3 * cmin / c15 : 1;
            double ncbT = ancT / anco * psiN * nb / 1e3, ncb2 = anc2 / anco * psiN * nb / 1e3;       // kN
            // --- çekme: aderans (17.6.5)
            double cNa = 10 * d * Math.Sqrt(Math.Max(tau * 2, 6.9) / 7.6);
            double nba = tau * Math.PI * d * hef;                                                  // N
            double xa = Math.Min(cx1, cNa) + Gen(2 * cNa) + Math.Min(cx2, cNa), ya = Math.Min(cy1, cNa) + (ny - 1) * Math.Min(sy, 2 * cNa) + Math.Min(cy2, cNa), anao = 4 * cNa * cNa;
            double psiNa = cmin < cNa ? 0.7 + 0.3 * cmin / cNa : 1;
            double nagT = Math.Min(xa * ya / anao, nA) * psiNa * nba / 1e3;
            double nag2 = Math.Min(xa * (Math.Min(Math.Min(cy1, cy2), cNa) + cNa) / anao, nx) * psiNa * nba / 1e3;
            // --- kesme: kenar kopması (17.7.2) — ön sıra payına düşen kesme (ca1 = ön sıra), tüm kesme (ca1 = arka sıra)
            double Vcbg(double ca1)
            {
                double le = Math.Min(hef, 8 * d);
                double vb = Math.Min(0.6 * Math.Pow(le / d, 0.2) * Math.Sqrt(d), 3.7) * Math.Sqrt(fck) * Math.Pow(ca1, 1.5);
                double c1 = 1.5 * ca1, avc = (Math.Min(cx1, c1) + Gen(3 * ca1) + Math.Min(cx2, c1)) * Math.Min(ha, c1), avco = 4.5 * ca1 * ca1;
                double cyan = Math.Min(cx1, cx2), psiE = cyan < c1 ? 0.7 + 0.3 * cyan / c1 : 1, psiH = ha < c1 ? Math.Sqrt(c1 / ha) : 1;
                return avc / avco * psiE * psiH * vb / 1e3;
            }
            bool kenarVar = Sonlu(kesmeKenar);
            double vcbOn = kenarVar ? Vcbg(kesmeKenar) : double.PositiveInfinity, vcbArka = kenarVar ? Vcbg(kesmeKenar + (ny - 1) * sy) : double.PositiveInfinity;
            // --- kesme: kaldıraçlı kopma (17.7.3)
            double vcp = (hef >= 65 ? 2 : 1) * Math.Min(ncbT, nagT);

            double zS = (ny - 1) * sy / 1000, zC = wT / 1000, fp = 0.65 * 0.85 * fck, e = Math.Max((sx - Math.Min(p.B, p.H)) / 2, 0);
            double bMin = Math.Min(dz.B, dz.L), bMax = Math.Max(dz.B, dz.L);
            double phiMpl = 0.9 * M.Celik.Fy * bMin * tp * tp / 4 / 1e6, mBas = Math.Max(Math.Max((bMax - 0.95 * p.H) / 2, (bMin - 0.80 * p.B) / 2), 0);
            double tMax = 0, vMax = 0, oranBK = 0, oKoni = 0, oAder = 0, oKenar = 0, oEtk = 0, plMax = 0, basMax = 0, levBas = 0, vTop = 0;
            string kT = "—", kV = "—", kC = "—", kG = "—", kA = "—", kK = "—", kE = "—", kP = "—", kBas = "—";
            double phiRnt = phiB * fnt * ab / 1e3, phiRnv = phiB * fnv * ab / 1e3;
            foreach (var (k, n, v0, m, ms, mc, tor) in kuvvet)
            {
                // momentten en çok çekilen ankrajın çekmesi: betonarme yan yüzde moment levha eksenlerine ayrılır (yatay eksen → sıralar arası kol,
                // nx ankraj çekmede; düşey eksen → sütunlar arası kol, ny ankraj); döşemede yön belirsiz → elverişsiz olan kol.
                double tM; int nCek;
                if (!double.IsNaN(ms)) { tM = ms / (zS * nx) + mc / (zC * ny); nCek = ms / zS >= mc / zC ? nx : ny; }
                else { tM = m / Math.Min(zS * nx, zC * ny); nCek = zS * nx <= zC * ny ? nx : ny; }
                double v = v0 + tor / (0.5 * Math.Sqrt(zS * zS + zC * zC));                     // burulma: ankraj grubunda kesme
                double t = Math.Max(0, tM - n / nA);                                               // ankraj başına çekme (n < 0 çekme)
                double vb1 = v / nA;
                if (t > tMax) { tMax = t; kT = k; }
                if (vb1 > vMax) { vMax = vb1; kV = k; vTop = v; }
                double frv = vb1 * 1e3 / ab, fntP = Math.Min(1.3 * fnt - fnt / (phiB * fnv) * frv, fnt);
                double o = t <= 1e-9 ? 0 : fntP > 0 ? t / (phiB * fntP * ab / 1e3) : 9.99;   // çekme yoksa etkileşim yok; kesme tek başına aşıyorsa kesme kontrolü belirler
                if (o > oranBK) { oranBK = o; kC = k; }
                bool hepsi = n < 0 && tM <= -n / nA;                                               // tüm ankrajlar çekmede
                double grup = hepsi ? nA * t : nCek * t;
                double capKoni = phiN * (hepsi ? ncbT : ncb2), capAder = phiN * (hepsi ? nagT : nag2);
                double ok = grup / capKoni, oa = grup / capAder;
                if (ok > oKoni) { oKoni = ok; kG = k; a.D["Ngrup"] = grup; a.D["phiNcbg"] = capKoni; }
                if (oa > oAder) { oAder = oa; kA = k; a.D["phiNag"] = capAder; }
                double okn = kenarVar ? Math.Max(v * nx / nA / (phiV * vcbOn), v / (phiV * vcbArka)) : 0;
                if (okn > oKenar) { oKenar = okn; kK = k; }
                // beton çekme – kesme etkileşimi (17.8): her biri > 0,2 ise N/φNn + V/φVn ≤ 1,2
                double on = Math.Max(ok, oa), ov = Math.Max(okn, v / (phiV * vcp));
                double et = on <= 0.2 || ov <= 0.2 ? Math.Max(on, ov) : (on + ov) / 1.2;
                if (et > oEtk) { oEtk = et; kE = k; }
                double mpl = (nx > 2 ? 4 * e + 2 * sx2 : 2 * e) * t / 1000;
                if (mpl > plMax) { plMax = mpl; kP = k; }
                double sig = Math.Max(0, n) * 1e3 / (dz.B * dz.L) + 6 * m * 1e6 / (bMax * bMin * bMin);
                if (sig > basMax) { basMax = sig; kBas = k; }
                levBas = Math.Max(levBas, sig * mBas * mBas / 2);
            }
            a.D["Ab"] = ab; a.D["Fnt"] = fnt; a.D["Fnv"] = fnv; a.D["Nb"] = nb / 1e3; a.D["Ncb4"] = ncbT; a.D["Ncb2"] = ncb2; a.D["fck"] = fck; a.D["kc"] = kc; a.D["hef"] = hef; a.D["tau"] = tau;
            a.D["ANc"] = ancT; a.D["ANco"] = anco; a.D["psiN"] = psiN; a.D["cNa"] = cNa; a.D["Nba"] = nba / 1e3; a.D["Nag4"] = nagT;
            a.D["Vcb1"] = Sonlu(vcbOn) ? vcbOn : 0; a.D["Vcb2"] = Sonlu(vcbArka) ? vcbArka : 0; a.D["Vcp"] = vcp; a.D["ca1"] = kenarVar ? kesmeKenar : 0; a.D["ha"] = ha;
            a.D["T"] = tMax; a.D["Vb"] = vMax; a.D["V"] = vTop; a.D["sig"] = basMax; a.D["e"] = e; a.D["m"] = mBas; a.D["cmin"] = Sonlu(cmin) ? cmin : 0; a.D["cUst"] = Sonlu(cy1) ? cy1 : 0; a.D["cAlt"] = Sonlu(cy2) ? cy2 : 0;
            a.D["TcapGrup"] = Math.Min(phiN * Math.Min(ncbT, nagT), nA * phiRnt);
            a.D["VcapGrup"] = Math.Min(Math.Min(phiV * vcp, nA * phiRnv), kenarVar ? phiV * vcbArka : double.MaxValue);
            a.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme T ≤ φFnt·Ab", tMax, phiRnt, "kN", kT));
            a.Kontroller.Add(new Kontrol("Ankraj çeliği – kesme V ≤ φFnv·Ab", vMax, phiRnv, "kN", kV));
            a.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme + kesme (ÇYTHYE 13.3.7)", oranBK, 1, "", kC));
            a.Kontroller.Add(new Kontrol("Beton koni kopması N ≤ φNcbg (ACI 17.6.2)", oKoni, 1, "", kG));
            a.Kontroller.Add(new Kontrol("Aderans (yapışma) N ≤ φNag (ACI 17.6.5)", oAder, 1, "", kA));
            if (kenarVar) a.Kontroller.Add(new Kontrol("Beton kenar kopması – kesme V ≤ φVcbg (ACI 17.7.2)", oKenar, 1, "", kK));
            a.Kontroller.Add(new Kontrol("Beton kaldıraçlı kopma V ≤ φVcpg (ACI 17.7.3)", vTop, phiV * vcp, "kN", kV));
            a.Kontroller.Add(new Kontrol("Beton çekme + kesme etkileşimi (ACI 17.8)", oEtk, 1, "", kE));
            a.Kontroller.Add(new Kontrol("Levha eğilmesi (ankraj çekmesi)", plMax, phiMpl, "kN·m", kP));
            a.Kontroller.Add(new Kontrol("Beton ezilmesi σ ≤ φc·0,85·fck", basMax, fp, "N/mm²", kBas));
            a.Kontroller.Add(new Kontrol("Levha eğilmesi (beton basıncı)", levBas, 0.9 * M.Celik.Fy * tp * tp / 4, "N·mm/mm", kBas));
            a.Kontroller.Add(new Kontrol("Gömme derinliği hef ≥ max(60; 4d)", Math.Max(60, 4 * d), hef, "mm", "—"));
            { double eKen = Math.Min(dz.Kenar, Math.Min(dz.KenarY0, dz.KenarY1)); a.Kontroller.Add(new Kontrol("Levha kenar uzaklığı e ≥ 1,2·d0", 1.2 * (d + 2), eKen, "mm", "—")); }
            a.Kontroller.Add(new Kontrol("Ankraj aralığı s ≥ 6d", 6 * d, Math.Min(Math.Min(sx, sy), nx > 2 ? sx2 : double.MaxValue), "mm", "—"));
            if (Sonlu(cmin)) a.Kontroller.Add(new Kontrol("Kenar mesafesi c ≥ 6d", 6 * d, cmin, "mm", "—"));
            a.Kontroller.Add(new Kontrol("Beton kalınlığı ha ≥ hef + 2·d0 (≥ 100)", Math.Max(hef + 2 * (d + 2), 100), ha, "mm", "—"));
            return a;
        }

        // ------------------------------------------------------------------ genel stabilite (devrilme, kayma)
        /// <summary>Stabilite için yatay yük katsayısı: deprem katsayısı girilmişse o, girilmemişse ağırlığın %10'u (kabul).</summary>
        public double YatayKatsayi => Math.Max(G.DepremKatsayisi, 0.10);
        /// <summary>TS 498 korkuluk yatay yükü (kN/m): konut 0,5 – diğer yapılar 1,0; korkuluk üstünde (basamaktan 1,0 m yukarıda).</summary>
        public double KorkulukYatay => G.HareketliYuk >= 4.5 ? 1.0 : 0.5;

        private void StabiliteKontrol()
        {
            var s = Stabilite = new ElemanSonuc { Ad = "Genel stabilite (devrilme ve kayma)", Kesit = "tüm sistem" };
            double wg = 0, wq = 0, sx = 0, sy = 0, sz = 0, wt = 0;
            foreach (var d in M.Dugumler)
            {
                double g = -(M.FG1[d.No * 6 + 2] + M.FG2[d.No * 6 + 2]), q = -M.FQ[d.No * 6 + 2], w = g + 0.3 * q;
                wg += g; wq += q; wt += w; sx += w * d.P.X; sy += w * d.P.Y; sz += w * d.P.Z;
            }
            var cg = new P3(sx / wt, sy / wt, sz / wt);
            double cs = YatayKatsayi, hYuk = cs * wt, qh = KorkulukYatay;
            var mesnet = M.Dugumler.Where(d => d.Mesnet != null).ToList();
            s.D["W"] = wg; s.D["Wq"] = wq; s.D["cs"] = cs; s.D["H"] = hYuk; s.D["zcg"] = cg.Z - G.AltKot; s.D["qh"] = qh;
            double vTop = mesnet.Sum(d => _kapD.TryGetValue(d, out var k) ? k.V : 0);
            foreach (var (ad, dx, dy) in new[] { ("+X", 1.0, 0.0), ("−X", -1.0, 0.0), ("+Y", 0.0, 1.0), ("−Y", 0.0, -1.0) })
            {
                // korkuluk yatay yükü: yöne dik kenar kirişlerde, basamak üstünden 1,0 m yukarıda
                double fk = 0, mk = 0;
                foreach (var e in M.Elemanlar.Where(e => e.Kenar))
                {
                    double ex = e.J.P.X - e.I.P.X, ey = e.J.P.Y - e.I.P.Y, lp = Math.Sqrt(ex * ex + ey * ey);
                    if (lp < 1e-9) continue;
                    double f = qh * lp * Math.Abs((-ey * dx + ex * dy) / lp);
                    fk += f; mk += f * ((e.I.P.Z + e.J.P.Z) / 2 + 1.0 - G.AltKot);
                }
                double mdev = hYuk * (cg.Z - G.AltKot) + mk;
                double uc = mesnet.Max(d => d.P.X * dx + d.P.Y * dy);                                // devrilme ekseni: yöndeki en uç mesnet
                double kol = uc - (cg.X * dx + cg.Y * dy);
                double mkar0 = 0.9 * wg * kol;
                double mkarA = mkar0 + mesnet.Sum(d => (_kapD.TryGetValue(d, out var k) ? k.T : 0) * (uc - (d.P.X * dx + d.P.Y * dy)));
                s.D["FS0" + ad] = mdev > 0 ? mkar0 / mdev : 99; s.D["FSA" + ad] = mdev > 0 ? mkarA / mdev : 99; s.D["Mdev" + ad] = mdev; s.D["Fk" + ad] = fk;
                s.Kontroller.Add(new Kontrol($"Devrilme {ad}: 1,5·Mdev ≤ Mkar (ankraj dahil)", 1.5 * mdev, mkarA, "kN·m", $"0,9G + {cs.ToString("0.00", Tr)}W",
                    mkar0 >= 1.5 * mdev ? null : $"{ad} yönünde merdiven yalnız kendi ağırlığıyla devrilmeye karşı güvenli değildir (güvenlik {(mdev > 0 ? mkar0 / mdev : 0).ToString("0.00", Tr)}); devrilme ankrajlarla karşılanmaktadır."));
                s.Kontroller.Add(new Kontrol($"Kayma {ad}: 1,5·H ≤ ΣφVn (ankrajlar)", 1.5 * (hYuk + fk), vTop, "kN", $"{cs.ToString("0.00", Tr)}W + korkuluk"));
            }
        }

        private void KaynakKontrol()
        {
            var w = Kaynak = new ElemanSonuc { Ad = "Kaynaklar (çevre köşe kaynağı)" };
            double fw = 0.75 * 0.6 * 420, aMin = double.MaxValue, aMax = 0;
            // boğaz kalınlığı her birleşimde, birleşen parçaların incesine göre en büyük: a = 0,7·t_min (levha, başlık levhası ya da ana kiriş gövdesi)
            double KarsiT(Eleman e, Dugum d)
            {
                if (d.Mesnet != null) return Duzen(d).T;
                if (M.Kolonlar.FirstOrDefault(k => k.Ust == d) is KolonB kb) return kb.Bas != null ? kb.K.Tw : Duzen(kb.Alt).T;   // kolon başlık levhası / sürekli kolonda kolon cidarı
                var diger = M.Elemanlar.Where(x => x != e && x.Tur != ElemanTuru.Basamak && (x.I == d || x.J == d) && (x.Hat != e.Hat || x.Kolon != e.Kolon)).ToList();
                return diger.Count > 0 ? diger.Max(x => x.K.Tw) : e.K.Tw;
            }
            // köşe kaynağı yalnız gerçek uç birleşimlerinde: hat uçları (mesnet levhası, ayak tabanı, ana kirişe bağlanan tali uç) ve kolon uçları.
            // Limonun kırık (gönye) noktaları ve ayakla birleşimi tam nüfuziyetli küt kaynaktır (taban metali dayanımında) — burada sayılmaz.
            // (hat / kolon, düğüm) çiftleri: başka kirişin saplandığı ara düğüm, sürekli kirişin kendisi için uç değildir
            var ana = new HashSet<(int, int, Dugum)>(M.Hatlar.SelectMany(h => new[] { (h.No, -1, h.AyakDugum ?? h.Ana[0].D), (h.No, -1, h.Ana[^1].D) }).Concat(M.Kolonlar.SelectMany(k => new[] { (-1, k.No, k.Alt), (-1, k.No, k.Bas ?? k.Ust) })));
            // sahanlıktan geçen kolona bağlanan limonluk kirişi ucu: moment aktaran birleşim — tam nüfuziyetli küt kaynak + kolon içinde diyafram levhaları (köşe kaynağı kontrolü dışında)
            var gecen = M.Kolonlar.Where(k => k.Bas != null).Select(k => k.Ust).ToHashSet();
            ana.RemoveWhere(q => q.Item1 >= 0 && gecen.Contains(q.Item3));
            if (gecen.Count > 0) w.Notlar.Add("Limonluk kirişlerinin sahanlıktan geçen kolonlara bağlandığı uçlar moment aktaran birleşimdir: limonluk kirişi kolon yüzüne tam nüfuziyetli küt kaynakla (kaynak dayanımı esas metal dayanımında) bağlanır; kolonun içine limonluk kirişinin üst ve alt başlığı hizasında, kolon cidarı kalınlığında diyafram (berkitme) levhaları konur. Bu uçlarda köşe kaynağı kontrolü yapılmamıştır.");
            (double Lw, double Swx, double Swy) Hat(Kesit k) => k.Tur == KesitTuru.Kutu
                ? (2 * (k.H + k.B), k.H * k.B + k.H * k.H / 3, k.H * k.B + k.B * k.B / 3)
                : (k.H + 2 * k.B, k.B * k.H + k.H * k.H / 6, k.B * k.B / 3);
            foreach (var grup in new[] { (Ad: "Kiriş / limonluk kirişi uç birleşimi", Tur: false), (Ad: "Kolon uç birleşimi", Tur: true) })
            {
                double fr = -1, aYer = 0; string kk = "—"; string yer = "";
                foreach (var e in M.Elemanlar.Where(e => e.Tur != ElemanTuru.Basamak && (e.Tur == ElemanTuru.Kolon) == grup.Tur))
                {
                    var (lw, swx, swy) = Hat(e.K);
                    foreach (var k in Dayanim)
                    {
                        var f = Kuvvet(e, k);
                        foreach (bool j in new[] { false, true })
                        {
                            if (!ana.Contains((e.Hat, e.Hat >= 0 ? -1 : e.Kolon, j ? e.J : e.I))) continue;
                            double aw = MaxA(e.K.Tw, KarsiT(e, j ? e.J : e.I)); aMin = Math.Min(aMin, aw); aMax = Math.Max(aMax, aw);
                            var u = Uc(f, j);
                            double sig = Math.Abs(u.N) * 1e3 / (aw * lw) + u.My * 1e6 / (aw * swx) + u.Mz * 1e6 / (aw * swy);
                            double tau = Math.Sqrt(u.Vz * u.Vz + u.Vy * u.Vy) * 1e3 / (aw * lw);
                            if (e.K.Tur == KesitTuru.Kutu) tau += u.T * 1e6 / (2 * aw * (e.K.H - e.K.Tw) * (e.K.B - e.K.Tw));
                            double r = Math.Sqrt(sig * sig + tau * tau);
                            if (r > fr) { fr = r; kk = k.Ad; yer = e.Hat >= 0 ? M.Hatlar[e.Hat].Ad : M.Kolonlar[e.Kolon].Ad; aYer = aw; }
                        }
                    }
                }
                if (fr >= 0)
                {
                    w.Kontroller.Add(new Kontrol($"{grup.Ad} ({yer}, a = {aYer.ToString("0.#", Tr)})", fr, fw, "N/mm²", kk));
                    if (fr > fw) M.Uyarilar.Add($"Öneri – {grup.Ad.ToLower(Tr)} ({yer}): en büyük köşe kaynağı a = {aYer.ToString("0.#", Tr)} mm (0,7·t) de yetmiyor (oran {(fr / fw).ToString("0.00", Tr)}); "
                        + (G.MesnetAnkastre && !grup.Tur ? "beton mesnedini mafsallı alın ya da " : "") + "bu uçta tam nüfuziyetli küt kaynak / daha kalın cidarlı profil kullanın.");
                }
            }
            if (aMax == 0) aMin = aMax = 0;
            w.D["fw"] = fw; w.D["a"] = aMax; w.D["amin"] = aMin;
            w.Kesit = aMin == aMax ? $"a = {aMax.ToString("0.#", Tr)} mm (0,7·t)" : $"a = {aMin.ToString("0.#", Tr)}–{aMax.ToString("0.#", Tr)} mm (0,7·t)";
        }

        // ------------------------------------------------------------------ yetersizleri çöz
        /// <summary>
        /// Yetersiz kalan kısımlar için çözümü uygular (seçilen kesitler küçültülmez):
        /// 1) ankrajla taşınamayan ankastre mesnet / kolon ayağı → mafsallı; 2) elle girilen ve yetmeyen levha / ankraj → otomatik seçim;
        /// 3) yetmeyen limon / kolon → aynı türde bir üst yeterli kesit. Doğal frekans 5 Hz'in altındaysa yalnız bilgi verir.
        /// </summary>
        /// <summary>
        /// Çöz için kutu adayları: katalog + katalog dışı yaygın büyük kutular (TS EN 10219 üretici listelerinde bulunan; kesitten hesaplanır).
        /// Katalog yetmezse program bunlara geçer ve kullanıcıya hangisini seçtiğini yazar.
        /// </summary>
        private static bool HatYeter(MerdivenHesap x) => x.HatSonuc.All(s => s.Yeterli) && (x.Zemin?.HatSonuc.All(s => s.Yeterli) ?? true);
        private static bool KolonYeter(MerdivenHesap x) => x.KolonSonuc.All(s => s.Yeterli) && (x.Zemin?.KolonSonuc.All(s => s.Yeterli) ?? true);

        private static IEnumerable<Kesit> GenisKutular() => Kesit.Kutular.Concat(new[]
        {
            "RH300x100x10", "RH300x150x8", "RH300x150x10", "RH300x200x8", "RH300x200x10", "RH300x200x12,5", "RH350x150x10", "RH350x250x10", "RH400x200x10", "RH400x200x12,5",
            "R220x220x8", "R220x220x10", "R250x250x8", "R250x250x10", "R300x300x10",
        }.Select(Kesit.Bul).Where(k => k != null)).GroupBy(k => k.Ad).Select(q => q.First());

        /// <summary>
        /// Minimumda çöz (en hafif): formdaki (önceki büyütmelerle birikmiş olabilecek) kesitler yok sayılır — limonluk kirişi, sahanlık kirişi ve kolon
        /// katalogdaki en hafif uygun kutudan, basamak sacı / büküm, guse ölçüleri, sahanlık guse aralığı ve levha / ankraj (otomatik) varsayılandan başlar;
        /// sonra Yetersizleri Çöz yalnız yetmeyenleri gerektiği kadar büyütür. En sonda limonluk kirişi ve kolon daha hafif adaylarla geri denenir
        /// (büyütme sırası fazla büyütmüş olabilir). Geometri, yükler, kaplama, mesnet kabulleri ve eleman bazındaki elle ayarlar değişmez.
        /// </summary>
        public static MerdivenGirdi MinimumCoz(Altlik a, MerdivenGirdi g0, out List<string> degisen, out bool yeterli)
        {
            var v = new MerdivenGirdi(); var g = g0.Kopya();
            MerdivenHesap H(MerdivenGirdi x) { try { return new MerdivenHesap(a, x); } catch { return null; } }
            bool Yeter(MerdivenGirdi x) => H(x)?.HepsiYeterli == true;
            var l0 = Kesit.Bul(g.LimonProfil);
            g.LimonProfil = l0?.Tur == KesitTuru.UPN ? Kesit.Upnler.OrderBy(k => k.G).First().Ad : Kesit.Kutular.Where(k => k.H >= 80 && k.H >= k.B && k.Tw >= 3).OrderBy(k => k.G).First().Ad;
            g.SahanlikProfil = "";
            g.KolonProfil = Kesit.Kutular.Where(k => k.H == k.B && k.H >= 60 && k.Tw >= 3).OrderBy(k => k.G).First().Ad;
            g.BasamakSacT = v.BasamakSacT; g.BasamakBukum = v.BasamakBukum; g.GuseH = 0; g.GuseL = 0; g.SahanlikKonsolAraligi = v.SahanlikKonsolAraligi;
            g.KolonAnkrajOto = true; g.KirisAnkrajOto = true; g.KolonHef = 0; g.KirisHef = 0;
            g = YetersizleriCoz(a, g, out var adim);
            yeterli = Yeter(g);
            // geri denemede titreşim sınırları da korunur (Çöz sonucu sağlıyorsa)
            bool titresim = H(g)?.TitresimUygun == true;
            bool Yeter2(MerdivenGirdi x) { var hx = H(x); return hx?.HepsiYeterli == true && (!titresim || hx.TitresimUygun); }
            if (yeterli)
            {
                // geri deneme: daha hafif limonluk kirişi / kolon (her biri hafiften ağıra, ilk yeten)
                var lim = Kesit.Bul(g.LimonProfil);
                if (lim != null)
                    foreach (var k in (lim.Tur == KesitTuru.UPN ? Kesit.Upnler : GenisKutular().Where(k => k.H >= k.B && k.Tw >= 3)).Where(k => k.G < lim.G - 1e-6).OrderBy(k => k.G))
                    { var q = g.Kopya(); q.LimonProfil = k.Ad; if (Yeter2(q)) { g = q; break; } }
                var kol = Kesit.Bul(g.KolonProfil);
                if (kol != null && H(g)?.M.Kolonlar.Count > 0)
                    foreach (var k in GenisKutular().Where(k => k.H == k.B && k.Tw >= 3 && k.G < kol.G - 1e-6).OrderBy(k => k.G))
                    { var q = g.Kopya(); q.KolonProfil = k.Ad; if (Yeter2(q)) { g = q; break; } }
                foreach (double t in new[] { 4.0, 5, 6, 8 }.Where(t => t < g.BasamakSacT))
                { var q = g.Kopya(); q.BasamakSacT = t; if (Yeter2(q)) { g = q; break; } }
            }
            yeterli = Yeter(g);
            degisen = new();
            foreach (var p in typeof(MerdivenGirdi).GetProperties())
            {
                if (!p.CanWrite || p.Name == "Elle" || (p.Name is "KaplamaYuku" or "KaplamaKalinligi" && KaplamaTurleri.Yuk(g.KaplamaTuru) != null)) continue;
                var x = p.GetValue(g0); var y = p.GetValue(g);
                if (!Equals(x, y)) degisen.Add($"{p.Name}: {(x is string sx && sx.Length == 0 ? "(aynı)" : x)} → {(y is string sy && sy.Length == 0 ? "(aynı)" : y)}");
            }
            foreach (var pr in new[] { g.LimonProfil, g.KolonProfil }) if (Kesit.Bul(pr) is Kesit kk && kk.Tur == KesitTuru.Kutu && !Kesit.Kutular.Any(q => q.Ad == kk.Ad)) degisen.Add($"{pr}: katalog dışı yaygın kutu — piyasada bulunurluğunu kontrol edin");
            if (!yeterli) degisen.AddRange(adim.Where(s => s.StartsWith("Hâlâ") || s.StartsWith("Öneri")));
            return g;
        }

        /// <summary>Çözüm adımları birbirini etkilediğinden (ör. kolon büyüyünce limonluk kirişi yetebilir) en çok üç tur tekrarlanır.</summary>
        public static MerdivenGirdi YetersizleriCoz(Altlik a, MerdivenGirdi kaynak, out List<string> degisen)
        {
            MerdivenGirdi Turlar(out List<string> dg)
            {
                var g = kaynak; dg = new List<string>();
                for (int tur = 0; tur < 3; tur++)
                {
                    var g2 = YetersizleriCozTur(a, g, out var d);
                    var oneri = d.Where(x => x.StartsWith("Hâlâ") || x.StartsWith("Öneri") || x.StartsWith("Bilgi")).ToList();
                    var adim = d.Except(oneri).ToList();
                    dg.AddRange(adim); g = g2;
                    if (adim.Count == 0 || oneri.Count == 0 || tur == 2) { dg.AddRange(oneri); break; }
                }
                return g;
            }
            MerdivenHesap H(MerdivenGirdi x) { try { return new MerdivenHesap(a, x); } catch { return null; } }
            var sonuc = Turlar(out degisen);
            // kiriş üstü kolonda limonluk kirişi genişledikçe kolon (lamalar kolon yüzüne sığsın) ve kolon ayağı levhası büyür; levha alttaki
            // betonarme kirişin genişliğine sığmayınca kolon ayağı çözülemez. O durumda limonluk kirişi genişliği bir alt kademeyle sınırlanıp yeniden çözülür.
            var hs = H(sonuc);
            if (hs != null && !hs.HepsiYeterli && hs.M.Kolonlar.Any(k => k.Bas != null) && Kesit.Bul(sonuc.LimonProfil) is Kesit lb && lb.Tur == KesitTuru.Kutu
                && hs.Tumu.Any(e => !e.Yeterli && e.Ad.Contains("Kolon ayağı")))
            {
                foreach (double bmax in GenisKutular().Where(k => k.H >= k.B && k.B >= 80).Select(k => k.B).Where(b => b < lb.B - 1e-6).Distinct().OrderByDescending(b => b).Take(3))
                {
                    double eski = _limonBmax; _limonBmax = bmax;
                    try
                    {
                        var g3 = Turlar(out var d3); var h3 = H(g3);
                        if (h3?.HepsiYeterli == true)
                        {
                            sonuc = g3; degisen = d3;
                            degisen.Add($"Limonluk kirişi genişliği ≤ {bmax:0} mm tutuldu: daha geniş kesitte kolon ve kolon ayağı levhası alttaki betonarme kirişe sığmıyordu");
                            break;
                        }
                    }
                    finally { _limonBmax = eski; }
                }
            }
            return sonuc;
        }

        /// <summary>Çöz sırasında limonluk kirişi için en büyük genişlik (mm); sınırsız = +∞.</summary>
        [ThreadStatic] private static double _limonBmax;
        private static bool LimonGenislikUygun(Kesit k) => _limonBmax <= 0 || k.B <= _limonBmax + 1e-6;

        private static MerdivenGirdi YetersizleriCozTur(Altlik a, MerdivenGirdi kaynak, out List<string> degisen)
        {
            var g = kaynak.Kopya(); degisen = new List<string>();
            MerdivenHesap H(MerdivenGirdi x) { try { return new MerdivenHesap(a, x); } catch { return null; } }
            var h = H(g); if (h == null) return g;
            // elemana özel elle ayar yetmiyorsa programa bırakılır (elle kesit / levha / ankraj); yeterli elle ayarlara dokunulmaz
            {
                var bosalt = new List<string>();
                foreach (var e in h.HatSonuc.Concat(h.KolonSonuc).Where(e => !e.Yeterli && e.Anahtar != null))
                    if (g.ElleAyar(e.Anahtar)?.Profil is string pr && !string.IsNullOrWhiteSpace(pr)) { g.Elle[e.Anahtar].Profil = null; bosalt.Add($"{e.Anahtar} kesiti {pr}"); }
                foreach (var gr in h.MesnetGruplari.Where(q => q.Elle && !q.S.Yeterli))
                {
                    var ea = g.ElleAyar(gr.Dugumler[0].Ad); if (ea == null) continue;
                    ea.LevhaB = ea.LevhaL = ea.LevhaT = ea.Cap = ea.AralikX = ea.AralikY = ea.Hef = null; ea.Sutun = ea.Sira = null;
                    bosalt.Add($"{gr.Dugumler[0].Ad} levha / ankraj");
                }
                if (bosalt.Count > 0) { degisen.Add("Yetmeyen elle ayarlar programa bırakıldı: " + string.Join(", ", bosalt)); h = H(g) ?? h; }
            }
            bool AnkrajYetmez(MerdivenHesap x, string tur) => x.MesnetGruplari.Any(q => q.Tur == tur && !q.Elle && !q.S.Yeterli);
            if ((AnkrajYetmez(h, "Betonarme") || h.Kaynak.Yeterli == false) && g.MesnetAnkastre)
            {
                var d = h.M.Dugumler.Where(q => q.Mesnet == "Betonarme").Select(q => h.Dayanim.Max(k => h.MesnetKuvveti(q, k).M)).DefaultIfEmpty(0).Max();
                g.MesnetAnkastre = false; degisen.Add($"Beton mesnedi ankastre → mafsallı (ankastre moment {d:0.0} kN·m ankrajlarla kiriş yan yüzüne aktarılamıyor; alın levhası kesme ve eksenel kuvvet için boyutlandırılır)");
                h = H(g) ?? h;
            }
            if (AnkrajYetmez(h, "Kolon ayağı") && g.KolonAyagiAnkastre) { g.KolonAyagiAnkastre = false; degisen.Add("Kolon ayağı ankastre → mafsallı"); h = H(g) ?? h; }
            if ((AnkrajYetmez(h, "Betonarme") || AnkrajYetmez(h, "Döşeme")) && !g.KirisAnkrajOto) { g.KirisAnkrajOto = true; degisen.Add("Kiriş / limonluk kirişi mesnedi levha ve ankrajı → otomatik seçim"); h = H(g) ?? h; }
            if (AnkrajYetmez(h, "Kolon ayağı") && !g.KolonAnkrajOto) { g.KolonAnkrajOto = true; degisen.Add("Kolon ayağı levha ve ankrajı → otomatik seçim"); h = H(g) ?? h; }
            // sahanlıktan geçen (kiriş üstü) kolona limonluk kirişi kolon cidarına kaynaklıdır: kaynak kalınlığını kolon cidarı sınırlar → önce kolon cidarı
            var kol0 = Kesit.Bul(g.KolonProfil);
            if (kol0 != null && h.M.Kolonlar.Any(k => k.Bas != null) && h.Kaynak.Kontroller.Any(c => c.Ad.StartsWith("Kiriş") && !c.Yeterli))
            {
                string eski = g.KolonProfil;
                foreach (var k in Kesit.Kutular.Where(k => k.H == k.B && k.Tw > kol0.Tw && k.H >= kol0.H).OrderBy(k => k.G))
                {
                    g.KolonProfil = k.Ad; var x = H(g);
                    if (x != null && KolonYeter(x) && x.Kaynak.Kontroller.Where(c => c.Ad.StartsWith("Kiriş")).All(c => c.Yeterli)) { h = x; break; }
                }
                var son = H(g); if (son != null && !son.Kaynak.Kontroller.Where(c => c.Ad.StartsWith("Kiriş")).All(c => c.Yeterli)) { g.KolonProfil = eski; }
                else if (g.KolonProfil != eski) { h = son ?? h; degisen.Add($"Kolon {eski} → {g.KolonProfil} (limonluk kirişi kolon cidarına kaynaklı: kaynak kalınlığı için)"); }
            }
            // basamak ucu çökmesi omurganın burulma dönmesinden: limonluk kirişi kesitiyle çözülür
            static bool Cokme(MerdivenHesap x) => x.Basamak?.Kontroller.Any(c => c.Ad.StartsWith("Basamak ucu çökmesi") && !c.Yeterli) == true;
            var lim = Kesit.Bul(g.LimonProfil);
            if (lim != null && (!HatYeter(h) || Cokme(h) || h.Kaynak.Kontroller.Any(c => c.Ad.StartsWith("Kiriş") && !c.Yeterli)))
            {
                string eski = g.LimonProfil; string ilkHat = null; bool tam = false;
                // kiriş üstü kolona lamalı birleşim varsa önce genişliği artmayan kesitler (kolon ve ayak levhası büyümesin), sonra genişler
                bool dar = h.M.Kolonlar.Any(k => k.Bas != null);
                foreach (var k in (lim.Tur == KesitTuru.UPN ? Kesit.Upnler : GenisKutular().Where(k => k.H >= k.B && k.Tw >= 3)).Where(k => k.G > lim.G && LimonGenislikUygun(k)).OrderBy(k => dar && k.B > lim.B + 1e-6 ? 1 : 0).ThenBy(k => k.G))
                {
                    g.LimonProfil = k.Ad; var x = H(g);
                    if (x != null && HatYeter(x) && !Cokme(x)) ilkHat ??= k.Ad;
                    if (x != null && HatYeter(x) && !Cokme(x) && x.Kaynak.Kontroller.Where(c => c.Ad.StartsWith("Kiriş")).All(c => c.Yeterli)) { h = x; tam = true; break; }
                }
                if (!tam) { g.LimonProfil = ilkHat ?? eski; h = H(g) ?? h; }   // kaynak kiriş büyütmekle çözülmüyorsa (ör. kolon cidarı sınırlıyor) en hafif yeterli kesit
                if (!tam && h.M.Kolonlar.Any(k => k.Bas != null) && h.Kaynak.Kontroller.Any(c => c.Ad.StartsWith("Kiriş") && !c.Yeterli))
                {
                    var kc = Kesit.Bul(g.KolonProfil); string ek = g.KolonProfil;
                    if (kc != null) foreach (var k in Kesit.Kutular.Where(k => k.H == k.B && k.Tw > kc.Tw && k.H >= kc.H).OrderBy(k => k.G))
                    { g.KolonProfil = k.Ad; var x = H(g); if (x != null && KolonYeter(x) && x.Kaynak.Kontroller.Where(c => c.Ad.StartsWith("Kiriş")).All(c => c.Yeterli)) { h = x; break; } }
                    if (!h.Kaynak.Kontroller.Where(c => c.Ad.StartsWith("Kiriş")).All(c => c.Yeterli)) { g.KolonProfil = ek; h = H(g) ?? h; }
                    else if (g.KolonProfil != ek) degisen.Add($"Kolon {ek} → {g.KolonProfil} (limonluk kirişi kolon cidarına kaynaklı: kaynak kalınlığı için)");
                }
                if (g.LimonProfil != eski) degisen.Add($"Limonluk kirişi {eski} → {g.LimonProfil}" + (Kesit.Kutular.Any(k => k.Ad == g.LimonProfil) ? "" : " (katalog dışı yaygın kutu; piyasada bulunurluğunu kontrol edin)"));
            }
            var kol = Kesit.Bul(g.KolonProfil);
            if (kol != null && !KolonYeter(h))
            {
                string eski = g.KolonProfil;
                foreach (var k in GenisKutular().Where(k => k.H == k.B && k.Tw >= 3 && k.G > kol.G).OrderBy(k => k.G)) { g.KolonProfil = k.Ad; var x = H(g); if (x != null && KolonYeter(x)) { h = x; break; } }
                if (g.KolonProfil != eski) degisen.Add($"Kolon {eski} → {g.KolonProfil}");
            }
            // kolon – limonluk kirişi birleşimi (kolon yan cidarı / kayma paneli): kolon cidarı ve kesiti büyür
            if (h.KolonBirlesimSonuc.Any(s => !s.Yeterli) && Kesit.Bul(g.KolonProfil) is Kesit kb0)
            {
                string eski = g.KolonProfil;
                foreach (var k in GenisKutular().Where(k => k.H == k.B && k.H >= kb0.H && k.G > kb0.G).OrderBy(k => k.G))
                { g.KolonProfil = k.Ad; var x = H(g); if (x != null && KolonYeter(x) && x.KolonBirlesimSonuc.All(s => s.Yeterli)) { h = x; break; } }
                if (!h.KolonBirlesimSonuc.All(s => s.Yeterli)) { g.KolonProfil = eski; h = H(g) ?? h; }
                else if (g.KolonProfil != eski) degisen.Add($"Kolon {eski} → {g.KolonProfil} (kolon – limonluk kirişi birleşimi: lamalar kolon yüzüne sığsın / kolon yüzü dayanımı)");
            }
            if (h.Basamak != null && h.Basamak.Kontroller.Any(c => !c.Yeterli && !c.Ad.StartsWith("Basamak ucu çökmesi")))
            {
                double t00 = g.BasamakSacT, b00 = g.BasamakBukum;
                // basamak: önce tek omurgada guse ölçüleri (en büyük), sonra sac kalınlığı / büküm
                if (g.BasamakYeri == BasamakYeri.TekOmurga && (g.GuseH != 0 || g.GuseL != 0)) { g.GuseH = 0; g.GuseL = 0; degisen.Add("Kama guse h ve l → en büyük (profil yüksekliği, uca 10 cm)"); h = H(g) ?? h; }
                if (g.BasamakYeri == BasamakYeri.TekOmurga && !h.Basamak.Yeterli && h.Basamak.Kontroller.Any(c => c.Ad.StartsWith("Sahanlık sacı") && !c.Yeterli))
                    foreach (double ar in new[] { 0.50, 0.40 })
                    {
                        if (g.SahanlikKonsolAraligi <= ar + 1e-9) continue;
                        var g2 = g.Kopya(); g2.SahanlikKonsolAraligi = ar; var x = H(g2); if (x == null) continue;
                        if (x.Basamak.Kontroller.Where(c => c.Ad.StartsWith("Sahanlık sacı")).Max(c => c.Oran) < h.Basamak.Kontroller.Where(c => c.Ad.StartsWith("Sahanlık sacı")).Max(c => c.Oran) - 0.01)
                        { degisen.Add($"Sahanlık guse aralığı {g.SahanlikKonsolAraligi * 100:0} → {ar * 100:0} cm"); g = g2; h = x; }
                        if (h.Basamak.Yeterli) break;
                    }
                foreach (var (t, bk) in new[] { (6.0, 30.0), (6.0, 40.0), (8.0, 40.0), (8.0, 50.0), (10.0, 50.0) })
                {
                    if (!h.Basamak.Kontroller.Any(c => !c.Yeterli && c.Ad.Contains("sacı")) || t < g.BasamakSacT) continue;
                    string eski = $"{g.BasamakSacT:0} mm / büküm {g.BasamakBukum:0}";
                    g.BasamakSacT = t; g.BasamakBukum = Math.Max(bk, g.BasamakBukum); var x = H(g); if (x == null) continue; h = x;
                }
                if (g.BasamakSacT != t00 || g.BasamakBukum != b00) degisen.Add($"Basamak ve sahanlık sacı {t00:0} mm / büküm {b00:0} → {g.BasamakSacT:0} mm / büküm {g.BasamakBukum:0}");
            }
            if (!h.HepsiYeterli) degisen.Add("Hâlâ yetersiz: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)) + " — program bunları otomatik çözemedi; yapılabilecekler aşağıda.");
            if (!h.HepsiYeterli) degisen.AddRange(h.M.Uyarilar.Where(u => u.StartsWith("Öneri")).Distinct());
            if (!h.TitresimUygun)
            {
                // bilgi: 5 Hz için gereken limon (uygulanmaz)
                var g2 = g.Kopya(); var l2 = Kesit.Bul(g.LimonProfil); string bul = null;
                if (l2 != null) foreach (var k in (l2.Tur == KesitTuru.UPN ? Kesit.Upnler : Kesit.Kutular.Where(k => k.H >= k.B && k.Tw >= 3)).Where(k => k.G > l2.G).OrderBy(k => k.G).Take(25))
                    { g2.LimonProfil = k.Ad; var x = H(g2); if (x != null && x.TitresimUygun && x.HepsiYeterli) { bul = $"{k.Ad} (düşey {x.FrekansDusey:0.0} Hz, yanal {x.FrekansYanal:0.0} Hz)"; break; } }
                degisen.Add($"Bilgi: titreşim — düşey {h.FrekansDusey:0.0} Hz (sınır 5), yanal {h.FrekansYanal:0.0} Hz (sınır 2,5). " + (bul != null ? $"Sınırları sağlamak için limonluk kirişi {bul} gerekir; uygulanmadı, isterseniz limonluk kirişini elle değiştirin." : "Limonluk kirişini büyütmek ya da ara kolon / askı eklemek frekansı yükseltir."));
            }
            return g;
        }

        // ------------------------------------------------------------------ kesit önerisi
        /// <summary>Tüm kontrolleri sağlayan en hafif limon / kolon kesitini ve yeterli ayak boyutlarını arar.</summary>
        public static MerdivenGirdi Oner(Altlik a, MerdivenGirdi kaynak, out List<string> degisen)
        {
            var g = kaynak.Kopya(); degisen = new List<string>();
            MerdivenHesap H(MerdivenGirdi x) { try { return new MerdivenHesap(a, x); } catch { return null; } }
            var ilk = Kesit.Bul(g.LimonProfil);
            if (ilk != null)
            {
                var adaylar = (ilk.Tur == KesitTuru.UPN ? Kesit.Upnler : Kesit.Kutular.Where(k => k.H >= 80 && k.H >= k.B && k.Tw >= 3)).OrderBy(k => k.G).ToList();
                foreach (var k in adaylar)
                {
                    g.LimonProfil = k.Ad;
                    var h = H(g);
                    if (h != null && h.HatSonuc.All(s => s.Yeterli) && h.Kaynak.Kontroller.Where(c => c.Ad.StartsWith("Kiriş")).All(c => c.Yeterli)) break;
                }
                if (g.LimonProfil != kaynak.LimonProfil) degisen.Add($"Limonluk kirişi {kaynak.LimonProfil} → {g.LimonProfil}");
            }
            var kol0 = Kesit.Bul(g.KolonProfil);
            if (kol0 != null && a.Kolonlar.Count > 0)
            {
                foreach (var k in Kesit.Kutular.Where(k => k.H == k.B && k.H >= 60 && k.Tw >= 3).OrderBy(k => k.G))
                {
                    g.KolonProfil = k.Ad;
                    var h = H(g);
                    if (h != null && h.KolonSonuc.All(s => s.Yeterli) && h.HatSonuc.All(s => s.Yeterli) && h.Kaynak.Yeterli) break;
                }
                if (g.KolonProfil != kaynak.KolonProfil) degisen.Add($"Kolon {kaynak.KolonProfil} → {g.KolonProfil}");
            }
            return g;
        }
    }
}
