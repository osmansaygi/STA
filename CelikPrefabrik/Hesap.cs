using System.Globalization;
using System.Text.RegularExpressions;
using CelikCati;
using GesRaporu;

namespace CelikPrefabrik
{
    public sealed record Komb(string Ad, double G, double S, double Q, double Wb, double We, string Metin);

    /// <summary>Düzlem kafes çözücü (mafsallı düğümler, doğrudan rijitlik). Birimler N, mm.</summary>
    public static class Kafes
    {
        /// <summary>Dönüş: çubuk eksenel kuvvetleri (+ çekme) ve düğüm yer değiştirmeleri (ux, uz).</summary>
        public static (double[] N, double[] U) Coz(IList<(double X, double Z)> d, IList<(int I, int J, double EA)> c, double[] F, IList<int> tutulu)
        {
            int n = d.Count * 2; var K = new double[n, n];
            foreach (var (i, j, ea) in c)
            {
                double dx = d[j].X - d[i].X, dz = d[j].Z - d[i].Z, L = Math.Sqrt(dx * dx + dz * dz), cx = dx / L, cz = dz / L, k = ea / L;
                int[] s = { 2 * i, 2 * i + 1, 2 * j, 2 * j + 1 }; double[] v = { -cx, -cz, cx, cz };
                for (int a = 0; a < 4; a++) for (int b = 0; b < 4; b++) K[s[a], s[b]] += k * v[a] * v[b];
            }
            var serbest = Enumerable.Range(0, n).Where(i => !tutulu.Contains(i)).ToArray(); int m = serbest.Length;
            var A = new double[m, m + 1];
            for (int a = 0; a < m; a++) { for (int b = 0; b < m; b++) A[a, b] = K[serbest[a], serbest[b]]; A[a, m] = F[serbest[a]]; }
            for (int p = 0; p < m; p++)
            {
                int en = p; for (int r = p + 1; r < m; r++) if (Math.Abs(A[r, p]) > Math.Abs(A[en, p])) en = r;
                if (Math.Abs(A[en, p]) < 1e-9) throw new InvalidOperationException("Makas kararsız (kafes çözülemedi).");
                if (en != p) for (int q = p; q <= m; q++) (A[p, q], A[en, q]) = (A[en, q], A[p, q]);
                for (int r = p + 1; r < m; r++) { double f = A[r, p] / A[p, p]; if (f == 0) continue; for (int q = p; q <= m; q++) A[r, q] -= f * A[p, q]; }
            }
            var x = new double[m];
            for (int p = m - 1; p >= 0; p--) { double s = A[p, m]; for (int q = p + 1; q < m; q++) s -= A[p, q] * x[q]; x[p] = s / A[p, p]; }
            var U = new double[n]; for (int a = 0; a < m; a++) U[serbest[a]] = x[a];
            var N = new double[c.Count];
            for (int e = 0; e < c.Count; e++)
            {
                var (i, j, ea) = c[e]; double dx = d[j].X - d[i].X, dz = d[j].Z - d[i].Z, L = Math.Sqrt(dx * dx + dz * dz);
                N[e] = ea / L * ((U[2 * j] - U[2 * i]) * dx / L + (U[2 * j + 1] - U[2 * i + 1]) * dz / L);
            }
            return (N, U);
        }
    }

    /// <summary>Bir makas tipinin çözümü: yük durumlarına göre çubuk kuvvetleri (makas başına), mesnet tepkileri (toplam, kN) ve sehim.</summary>
    public sealed class MakasCozum
    {
        public Makas M; public Dictionary<string, double[]> N = new(); public Dictionary<string, double> R = new(), RSon = new(), Sehim = new();
        public double Kg;
    }

    public sealed class CaprazGoz
    {
        public CelikDuvar D; public double X0, X1, B, Teta, Ld, K, PayRijit, PayEsnek, Vw, Ve, Vtas, Vkap; public string Ad = ""; public bool Yatay; public int Nv = 2; public double PayDik;   // PayDik: dik doğrultu depreminin %30'u, burulma yoluyla   // Nv: bu gözün örgü ucu vidası (D ile büyütülmüş kuvvetten)
    }

    /// <summary>Tek katlı hafif çelik yapı hesabı (AISI S100-16 YDKT; yükler TS 498, TS EN 1991-1-4, TBDY 2018; Hafif Çelik Yönetmeliği taslağı esasları).</summary>
    public sealed partial class PrefabrikHesap
    {
        public readonly PrefabrikGirdi G; public readonly MimariPlan Mim; public readonly TemelAltlik Tem; public YapiModel Y;
        public List<ElemanSonuc> Tumu = new(); public List<string> Uyarilar = new();
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);
        public double HesapSuresi;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private const double E = Sac.E;

        // yükler (kN/m²)
        public double GTavanAsik, GAsik, GCati, GCatiPlan, GTavan, GDisDuvar, GIcDuvar, Sk0, KarArtis, Sk, Mu, Kar, Qcati, AlfaDerece, Kos;
        public EnRuzgar.Sonuc Ruz; public double Qp, Ze, CpBasinc, CpEmme, CpEmmeYerel, CpDuvar = 1.1, CpDuvarKenar = 1.4, CpIc = 0.5;
        public ((double Min, double Max) A, (double Min, double Max) B, (double Min, double Max) C) Cpe;
        public string CpTablo = "";
        // deprem
        public double Sds, Sd1, Ta, Tb, Tl = 6, TpA, Hn, Wdeprem, WCati, WTavan, WMakas, WDuvar, WKar, CatiAlan, FwX, FwY;
        public double TxHesap, TyHesap, Tx, Ty, SaeX, SaeY, RaX, RaY, VtX, VtY, VtMin, KX, KY;
        /// <summary>Kütle merkezi, rijitlik merkezi (plan, mm) ve burulma rijitliği (N·mm).</summary>
        public (double X, double Y) Km; public double RmX, RmY, Ktors;
        public double Vt => Math.Max(VtX, VtY);
        public double OranX, OranY;
        /// <summary>Makas örgü çubuğu ucu başına gereken vida (makas tipi, çubuk no) — çizimde gösterilir.</summary>
        public Dictionary<(string Tip, int No), double> OrguVida = new();
        public List<Komb> Komblar = new(), Servis = new();
        public Dictionary<string, MakasCozum> MakasCozumleri = new();
        public List<CaprazGoz> Gozler = new();
        public double MakasTepkiG, MakasTepkiS, MakasTepkiQ, MakasTepkiWb, MakasTepkiWe;   // tam makasın (M1) bir mesnet tepkisi, kN (karakteristik)
        public double CiftTepki, CiftTepkiG, CiftTepkiS;
        public (double D, double Ase, double Hef, double Fut) AnkrajK, AnkrajC;
        public YapiAyar Duzen = new();
        public Dictionary<string, BoslukAyar> Ayar => Duzen.Bosluk;
        public List<(string Ad, string Duvar, double Gen, bool Kafes, int Adet, int Kenar, double M, double V)> LentoOzet = new();
        public double AsikL;

        public PrefabrikHesap(MimariPlan mim, TemelAltlik tem, PrefabrikGirdi g)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            G = g; Mim = mim; Tem = tem;
            // Düzen (lento türü, kenar dikmesi adedi, çapraz gözü sayısı, kafes hücre sayısı) hesapla belirlenir: yetene kadar göz eklenir.
            // Göz sayısı yön başına ayrı aranır; her yön için en düşük oranı veren (eşitlikte en az gözlü) düzen saklanır, sonunda o kurulur.
            (int Hucre, int X, int Y, double Ox, double Oy)? enIyi = null;
            bool dbg = Environment.GetEnvironmentVariable("PRF_DEBUG") == "1";
            foreach (int hucre in g.KafesCapraz ? new[] { 1, 2 } : new[] { 1 })
            {
                Duzen.Hucre = hucre;
                int bx = 2, by = 2; double ox = double.MaxValue, oy = double.MaxValue;
                // her yön sırayla taranır: öbür yönün göz sayısı sabitken, o yönde oranı 1'i sağlayan en az göz sayısı aranır (gözler her sayıda yeniden
                // dengeli seçildiğinden oran sayıyla tekdüze değişmez; bu yüzden ilk yetene kadar tüm sayılar denenir). Burulma iki yönü bağladığından tur tekrarlanır.
                void Hesapla(int gx, int gy)
                {
                    Duzen.GozX = gx; Duzen.GozY = gy; for (int k = 0; k < 10 && Kur(); k++) { }
                    if (dbg) File.AppendAllText(Path.Combine(Path.GetTempPath(), "prf_debug.txt"), $"hücre {hucre} gözX {gx} gözY {gy}: X {OranX:0.000} Y {OranY:0.000} | {string.Join(" ", Tumu.Where(e => e.Oran > 1).Select(e => e.Anahtar + "=" + e.Oran.ToString("0.00")))} | {string.Join(" ", Gozler.OrderByDescending(q => q.Vtas / q.B).Take(3).Select(q => $"{q.D.Ad}@{q.X0:0}/{q.B:0} r{q.PayRijit:0.00} e{q.PayEsnek:0.00}"))} KM({Km.X:0},{Km.Y:0}) RM({RmX:0},{RmY:0})" + Environment.NewLine);
                    // en iyi: önce yeterlilik (en büyük oran ≤ 1), sonra en az göz; hiçbiri yetmiyorsa en küçük oran
                    double o = Math.Max(OranX, OranY), eo = Math.Max(ox, oy);
                    bool daha = o <= 1 ? (eo > 1 || gx + gy < bx + by) : o < eo - 1e-6;
                    if (daha) { ox = OranX; oy = OranY; bx = gx; by = gy; }
                }
                int sx = 2, sy = 2; Hesapla(sx, sy);
                for (int tur = 0; tur < 4 && Math.Max(OranX, OranY) > 1; tur++)
                {
                    bool degisti = false;
                    foreach (bool yx in new[] { true, false })
                    {
                        Hesapla(sx, sy);
                        double o0 = yx ? OranX : OranY; if (o0 <= 1) continue;
                        int ad = yx ? Y.AdayX : Y.AdayY, bas = yx ? sx : sy, enN = bas; double enO = o0;
                        for (int n = bas + 1; n <= ad; n++)
                        {
                            if (yx) Hesapla(n, sy); else Hesapla(sx, n);
                            double on = yx ? OranX : OranY;
                            if (on < enO - 1e-6) { enO = on; enN = n; }
                            if (on <= 1) break;
                        }
                        if (enN != bas) { degisti = true; if (yx) sx = enN; else sy = enN; }
                    }
                    Hesapla(sx, sy);
                    if (!degisti) break;
                }
                if (enIyi == null || Math.Max(ox, oy) < Math.Max(enIyi.Value.Ox, enIyi.Value.Oy)) enIyi = (hucre, bx, by, ox, oy);
                if (ox <= 1 && oy <= 1) break;
            }
            if (enIyi != null)
            {
                Duzen.Hucre = enIyi.Value.Hucre; Duzen.GozX = enIyi.Value.X; Duzen.GozY = enIyi.Value.Y;
                for (int tur = 0; tur < 20 && Kur(); tur++) { }
            }
            Uyarilar.InsertRange(0, Y.Uyarilar);
            HesapSuresi = sw.Elapsed.TotalMilliseconds;
        }

        private bool Kur()
        {
            Y = new YapiModel(Mim, Tem, G, Duzen);
            Tumu.Clear(); Uyarilar.Clear(); Gozler.Clear(); MakasCozumleri.Clear(); LentoOzet.Clear(); Komblar.Clear(); Servis.Clear();
            MakasTepkiG = 0; CiftTepki = 0; OranX = OranY = 0;
            Yukler(); MakasHesap(); AsikHesap(); TavanAsikHesap(); MarkizHesap(); DikmeHesap();
            bool degisti = LentoHesap();
            YatayHesap(); AnkrajHesap();
            return degisti;
        }

        // ------------------------------------------------------------------ yükler
        private void Yukler()
        {
            Kos = Math.Sqrt(1 + Y.Egim * Y.Egim); AlfaDerece = Math.Atan(Y.Egim) * 180 / Math.PI;
            GAsik = Y.AsikK.G * 9.81e-3 / Math.Max(0.3, G.AsikAralik);
            GCati = Kaplamalar.Bul(Kaplamalar.Cati, G.CatiKaplama).Yuk + GAsik + G.IlaveSabit;
            GCatiPlan = GCati * Kos; GTavanAsik = G.TavanAsikAralik > 0.05 ? Y.TavanK.G * 9.81e-3 / G.TavanAsikAralik : 0; GTavan = Kaplamalar.Bul(Kaplamalar.Tavan, G.Tavan).Yuk + GTavanAsik;
            GDisDuvar = Kaplamalar.Bul(Kaplamalar.DisDuvar, G.DisKaplama).Yuk; GIcDuvar = Kaplamalar.Bul(Kaplamalar.IcDuvar, G.IcKaplama).Yuk;
            Sk0 = KarTablosu.Sk[KarTablosu.Satir(G.Rakim), G.KarBolgesiNo - 1]; KarArtis = KarTablosu.Artis(G.Rakim); Sk = Sk0 * KarArtis;
            Mu = 1.0;   // kar yükü doğrudan Sk (çizelge değeri × rakım katsayısı) alınır; biçim katsayısı ile azaltma yapılmaz (güvenli ve kontrolde açık)
            Kar = Mu * Sk + Math.Max(0, G.BuzYuku); Qcati = G.CatiHareketli;
            double zemin = Tem?.HatilUstKot ?? 0.30;
            Ze = Math.Max(zemin, 0) + (Y.H + Y.MahyaZ) / 1000;
            Ruz = EnRuzgar.Hesapla(Ze, G.RuzgarHizi, G.Arazi); Qp = Ruz.Qp;
            var k = EnRuzgar.Kapali(AlfaDerece, G.Kirma); CpTablo = k.Tablo; Cpe = (k.A, k.B, k.C);
            var a = EnRuzgar.Net(k.A); var b = EnRuzgar.Net(k.B); var c = EnRuzgar.Net(k.C);
            CpBasinc = Math.Max(0, a.Max); CpEmme = Math.Min(0, a.Min); CpEmmeYerel = Math.Min(a.Min, Math.Min(b.Min, c.Min));
            Sds = G.Sds > 0 ? G.Sds : Tem?.Sds ?? 0; Sd1 = G.Sd1 > 0 ? G.Sd1 : Tem?.Sd1 ?? 0;
            if (Sds <= 0) { Sds = 0.60; Sd1 = 0.20; Uyarilar.Add("Deprem parametreleri (SDS, SD1) girilmedi ve temel altlığında bulunamadı; SDS = 0,60, SD1 = 0,20 varsayıldı. AFAD değerlerini girin."); }
            if (Sd1 <= 0) Sd1 = 0.4 * Sds;
            Tb = Sd1 / Sds; Ta = 0.2 * Tb;
            Komblar.AddRange(new[]
            {
                // Hafif Çelik Yönetmeliği 4.3.1 (ÇYTHYE-2018 YDKT): Q (kat hareketli) tek katlı yapıda yok; R (yağmur) kar ile kapsanır (TS 498 kar > yağmur birikmesi)
                new Komb("Y1", 1.4, 0, 0, 0, 0, "1,4G"),
                new Komb("Y2", 1.2, 1.6, 0, 0, 0, "1,2G + 1,6S"),
                new Komb("Y3", 1.2, 1.6, 0, 0.8, 0, "1,2G + 1,6S + 0,8W (basınç)"),
                new Komb("Y4", 1.2, 0, 1.6, 0, 0, "1,2G + 1,6Qr"),
                new Komb("Y5", 1.2, 0.5, 0, 1.6, 0, "1,2G + 1,6W (basınç) + 0,5S"),
                new Komb("Y6", 0.9, 0, 0, 0, 1.6, "0,9G + 1,6W (emme)"),
                new Komb("Y7", 1.2, 0, 1.6, 0.8, 0, "1,2G + 1,6Qr + 0,8W (basınç)"),
                new Komb("Y8", 1.2, 0, 0.5, 1.6, 0, "1,2G + 1,6W (basınç) + 0,5Qr"),
                // deprem (TBDY 4.4.4.1–2, YDKT): 1,2G + 0,2S + E(H) + 0,3E(Z) ve 0,9G + E(H) − 0,3E(Z); E(Z) = (2/3)·SDS·G (TBDY Denk. 4.10) → G katsayısı ±0,2·SDS.
                // Burada düşey (yerçekimi) etkiler; yatay E(H) = ±Ex ± 0,3Ey / ±0,3Ex ± Ey (TBDY 4.4.2.1) yatay yük sisteminde ayrıca (Bölüm 9)
                new Komb("E1", 1.2 + 0.2 * Sds, 0.2, 0, 0, 0, $"(1,2 + 0,2·SDS)G + 0,2S ± E(H) = {(1.2 + 0.2 * Sds).ToString("0.000", Inv).Replace('.', ',')}G + 0,2S ± E(H)"),
                new Komb("E2", 0.9 - 0.2 * Sds, 0, 0, 0, 0, $"(0,9 − 0,2·SDS)G ± E(H) = {(0.9 - 0.2 * Sds).ToString("0.000", Inv).Replace('.', ',')}G ± E(H)"),
            });
            Servis.AddRange(new[] { new Komb("S1", 1, 1, 0, 0, 0, "G + S"), new Komb("S2", 1, 0, 0, 1, 0, "G + W (basınç)"), new Komb("S3", 1, 0, 0, 0, 1, "G + W (emme)") });
        }

        /// <summary>TBDY 2018 Denklem 2.2: yatay elastik tasarım spektral ivmesi Sae(T) (g).</summary>
        public double Sae(double T) => T < Ta ? (0.4 + 0.6 * T / Ta) * Sds : T <= Tb ? Sds : T <= Tl ? Sd1 / T : Sd1 * Tl / (T * T);
        /// <summary>TBDY 2018 Denklem 4.1: deprem yükü azaltma katsayısı Ra(T).</summary>
        public double RaT(double T) => T > Tb ? G.R / G.Ie : G.D + (G.R / G.Ie - G.D) * T / Tb;
        /// <summary>TBDY 10.2.6.1: hafif çelik binalarda eşdeğer deprem yükü, elastik tasarım spektral ivmesi T = 0,2 s alınarak hesaplanır.</summary>
        public const double TTasarim = 0.2;

        private static double KombDeger(Komb k, double g, double s, double q, double wb, double we) => k.G * g + k.S * s + k.Q * q + k.Wb * wb + k.We * we;
        /// <summary>Kombinasyonda plan alanına gelen çatı yükü (kN/m²): sabit + tavan dahil.</summary>
        private double AlanYuku(Komb k) => KombDeger(k, GCatiPlan + GTavan, Kar, Qcati, CpBasinc * Qp, CpEmme * Qp);

        // ------------------------------------------------------------------ makaslar
        private void MakasHesap()
        {
            var bas = Y.MBaslik; var org = Y.MOrgu; var sac = Y.Sac; var vida = Vida();
            var sUst = new ElemanSonuc { Ad = "Makas üst başlığı", Kesit = bas.Gorunen, Anahtar = "MakasUst" };
            var sAlt = new ElemanSonuc { Ad = "Makas alt başlığı", Kesit = bas.Gorunen, Anahtar = "MakasAlt" };
            var sOrg = new ElemanSonuc { Ad = "Makas örgü çubukları (dikme / çapraz)", Kesit = org.Gorunen, Anahtar = "MakasOrgu" };
            var sVid = new ElemanSonuc { Ad = "Makas düğüm vidaları", Kesit = G.Vida, Anahtar = "MakasVida" };
            var sSeh = new ElemanSonuc { Ad = "Makas sehimi", Kesit = "", Anahtar = "MakasSehim" };
            double asikEgik = G.AsikAralik * 1000, altTut = GTavan > 0 ? 600 : 2400;
            double enUst = 0, enAlt = 0, enOrgB = 0, enOrgC = 0, enVid = 0, enSeh = 0;
            Kontrol kUst = null, kAlt = null, kOrgB = null, kOrgC = null, kVid = null, kSeh = null, kKuyruk = null, kNarin = null;
            double pv = Dayanim.VidaKesme(org.T, bas.T, vida.D, sac.Fu, sac.Fu);
            // iç içe giriş kontrolü: örgü (uçta swage ile) başlık dudakları arasından geçebilir mi; geçemiyorsa düğümde başlık dudakları kesilir (dudak çentiği)
            bool centik = !DudakGirisi(bas, org, out double acik, out double gerek);
            var nl = CKesit.Olustur(KesitTuru.C, bas.H, bas.B, 0, bas.T);   // dudakları kesilmiş başlık (düğümde)
            // çentik kısa (düğüm boyu) ve başlık kanatları içine giren örgünün kanatlarına iki yüzden vidalı → çentikte yerel burkulma yok, net kesit akması
            double pnL = Dayanim.PhiC * nl.A * sac.Fy, tnL = Dayanim.Cekme(nl.A, nl.T, sac, 2, vida.D), mnL = Dayanim.PhiB * nl.Sy * sac.Fy;
            Kontrol kCenU = null, kCenA = null;
            foreach (var m in Y.MakasTipleri)
            {
                if (m.Uc) continue;            // kalkan (uç) makası uç duvarın üstünde sürekli mesnetlidir
                var coz = new MakasCozum { M = m };
                double kat = m.Cift ? 2 : 1, kosM = Math.Sqrt(1 + m.Egim * m.Egim);
                var cub = m.Cubuk.Select(c => (c.I, c.J, E * (c.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik ? bas.A : org.A))).ToList();
                double kg = m.Cubuk.Sum(c => Boy(m, c) / 1000 * (c.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik ? bas.G : org.G)) + bas.G * (m.Tek ? 1 : 2) * m.Kuyruk / 1000 * kosM;
                coz.Kg = kg * 1.05;
                double self = coz.Kg * 9.81 / m.Span;          // N/mm (makas başına)
                // düğüm yükleri: alan yükü q (N/mm²) × yük genişliği b(x) / kat
                double[] Yuk(double qUst, double qAlt, double oz, double qTepe)
                {
                    var F = new double[m.Dugum.Count * 2];
                    for (int i = 0; i < m.UstDugumler.Count; i++)
                    {
                        int d = m.UstDugumler[i]; double x = m.Dugum[d].U;
                        double sol = i > 0 ? (x - m.Dugum[m.UstDugumler[i - 1]].U) / 2 : m.Kuyruk, sag = i < m.UstDugumler.Count - 1 ? (m.Dugum[m.UstDugumler[i + 1]].U - x) / 2 : (m.Tek ? 0 : m.Kuyruk);
                        double bx = Math.Max(m.YukGen(x), i == 0 && m.Kirim ? Y.YarimAralik / 2 : 0);
                        F[2 * d + 1] -= (qUst * bx / kat + oz) * (sol + sag);
                    }
                    for (int i = 0; i < m.AltDugumler.Count; i++)
                    {
                        int d = m.AltDugumler[i]; double x = m.Dugum[d].U;
                        double sol = i > 0 ? (x - m.Dugum[m.AltDugumler[i - 1]].U) / 2 : 0, sag = i < m.AltDugumler.Count - 1 ? (m.Dugum[m.AltDugumler[i + 1]].U - x) / 2 : 0;
                        F[2 * d + 1] -= qAlt * m.YukGen(x) / kat * (sol + sag);
                    }
                    if (m.TepeDugum >= 0 && m.TepeAlan > 0) F[2 * m.TepeDugum + 1] -= qTepe * m.TepeAlan / kat;
                    return F;
                }
                var tutulu = new[] { 2 * m.MesnetSol, 2 * m.MesnetSol + 1, 2 * m.MesnetSag + 1 };
                var durum = new Dictionary<string, (double Ust, double Alt, double Oz, double Tepe)>
                {
                    ["G"] = (GCatiPlan * 1e-3, GTavan * 1e-3, self, (GCatiPlan + GTavan + 0.04) * 1e-3), ["S"] = (Kar * 1e-3, 0, 0, Kar * 1e-3), ["Q"] = (Qcati * 1e-3, 0, 0, Qcati * 1e-3),
                    ["Wb"] = (CpBasinc * Qp * 1e-3, 0, 0, CpBasinc * Qp * 1e-3), ["We"] = (CpEmme * Qp * 1e-3, 0, 0, CpEmme * Qp * 1e-3),
                };
                foreach (var (ad, w) in durum)
                {
                    var F = Yuk(w.Ust, w.Alt, w.Oz, w.Tepe); var (N, U) = Kafes.Coz(m.Dugum, cub, F, tutulu);
                    coz.N[ad] = N;
                    double r0 = 0, r1 = 0; for (int i = 0; i < m.Dugum.Count; i++) { double f = -F[2 * i + 1], x = m.Dugum[i].U; r0 += f * (m.Span - x) / m.Span; r1 += f * x / m.Span; }
                    coz.R[ad] = kat * r0 / 1000; coz.RSon[ad] = kat * r1 / 1000;
                    coz.Sehim[ad] = -m.AltDugumler.Min(i => U[2 * i + 1]);
                }
                MakasCozumleri[m.Tip] = coz;
                if (m.Cift) { double rt = 1.2 * coz.R["G"] + 1.6 * coz.R["S"]; if (rt > CiftTepki) { CiftTepki = rt; CiftTepkiG = coz.R["G"]; CiftTepkiS = coz.R["S"]; } }
                if (m.Tip == "M1" || (MakasTepkiG == 0 && !m.Tek)) { MakasTepkiG = coz.R["G"]; MakasTepkiS = coz.R["S"]; MakasTepkiQ = coz.R["Q"]; MakasTepkiWb = coz.R["Wb"]; MakasTepkiWe = coz.R["We"]; }
                // çubuk kontrolleri
                foreach (var kb in Komblar)
                {
                    double qK = KombDeger(kb, GCatiPlan, Kar, Qcati, CpBasinc * Qp, CpEmme * Qp) * 1e-3;
                    for (int e = 0; e < m.Cubuk.Count; e++)
                    {
                        var c = m.Cubuk[e]; double L = Boy(m, c), xm = (m.Dugum[c.I].U + m.Dugum[c.J].U) / 2;
                        double N = KombDeger(kb, coz.N["G"][e], coz.N["S"][e], coz.N["Q"][e], coz.N["Wb"][e], coz.N["We"][e]);
                        bool baslik = c.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik; var ks = baslik ? bas : org;
                        double lp = Math.Abs(m.Dugum[c.J].U - m.Dugum[c.I].U), Mu_ = 0;
                        if (c.Tur == CubukTuru.UstBaslik) Mu_ = Math.Abs(qK * m.YukGen(xm) / kat + kb.G * self) * lp * lp / 10;
                        else if (c.Tur == CubukTuru.AltBaslik) Mu_ = Math.Abs(kb.G * GTavan * 1e-3 * m.YukGen(xm) / kat) * lp * lp / 10;
                        double oran; string ad;
                        if (N < 0)
                        {
                            double Ly = c.Tur == CubukTuru.UstBaslik ? Math.Min(L, asikEgik) : c.Tur == CubukTuru.AltBaslik ? Math.Min(L, altTut) : L;
                            // iç içe makas: başlık düzlem içinde zayıf ekseninde (Ry, boy = düğümler arası), düzlem dışında güçlü ekseninde (Rx, boy = aşık aralığı) burkulur
                            var pn = baslik ? Dayanim.Pn(ks, sac, Ly, L, Math.Min(L, Ly)) : Dayanim.Pn(ks, sac, L, Ly, Ly); double phiPn = Dayanim.PhiC * pn.Pn;
                            if (baslik)
                            {
                                var mn = Dayanim.Mny(ks, sac); double pey = Math.PI * Math.PI * E * ks.Iy / (L * L), b1 = 1 / Math.Max(0.2, 1 - Math.Abs(N) / pey);
                                oran = Math.Abs(N) / phiPn + b1 * Mu_ / (Dayanim.PhiB * mn.Mn);
                                ad = $"{m.Tip} {(c.Tur == CubukTuru.UstBaslik ? "üst" : "alt")} başlık Ç{c.No}: N = {Math.Abs(N) / 1000:0.0} kN basınç (φPn {phiPn / 1000:0.0}), M = {Mu_ / 1e6:0.000} kN·m (φMn {Dayanim.PhiB * mn.Mn / 1e6:0.00}) — etkileşim";
                            }
                            else { oran = Math.Abs(N) / phiPn; ad = $"{m.Tip} örgü Ç{c.No} (L = {L:0} mm): basınç N ≤ φPn ({pn.Mod})"; }
                            if (!baslik && L / Math.Min(ks.Rx, ks.Ry) > 200 && (kNarin == null || L / ks.Ry > kNarin.Istem)) kNarin = new Kontrol($"{m.Tip} örgü Ç{c.No} narinliği KL/r ≤ 200", L / ks.Ry, 200, "", kb.Ad);
                            var kt = baslik ? new Kontrol(ad, oran, 1, "", kb.Ad) : new Kontrol(ad, Math.Abs(N) / 1000, phiPn / 1000, "kN", kb.Ad);
                            if (c.Tur == CubukTuru.UstBaslik) { if (oran > enUst) { enUst = oran; kUst = kt; } }
                            else if (c.Tur == CubukTuru.AltBaslik) { if (oran > enAlt) { enAlt = oran; kAlt = kt; } }
                            else if (oran > enOrgB) { enOrgB = oran; kOrgB = kt; }
                        }
                        else
                        {
                            double phiT = Dayanim.Cekme(ks.A, ks.T, sac, 2, vida.D);
                            if (baslik)
                            {
                                var mn = Dayanim.Mny(ks, sac);
                                oran = N / phiT + Mu_ / (Dayanim.PhiB * mn.Mn);
                                var kt = new Kontrol($"{m.Tip} {(c.Tur == CubukTuru.UstBaslik ? "üst" : "alt")} başlık Ç{c.No}: N = {N / 1000:0.0} kN çekme (φTn {phiT / 1000:0.0}), M = {Mu_ / 1e6:0.000} kN·m — etkileşim", oran, 1, "", kb.Ad);
                                if (c.Tur == CubukTuru.UstBaslik) { if (oran > enUst) { enUst = oran; kUst = kt; } } else if (oran > enAlt) { enAlt = oran; kAlt = kt; }
                            }
                            else { oran = N / phiT; if (oran > enOrgC) { enOrgC = oran; kOrgC = new Kontrol($"{m.Tip} örgü Ç{c.No}: çekme N ≤ φTn (net kesit)", N / 1000, phiT / 1000, "kN", kb.Ad); } }
                        }
                        if (baslik && centik)
                        {
                            double oc = (N < 0 ? -N / pnL : N / tnL) + Mu_ / mnL; bool ust = c.Tur == CubukTuru.UstBaslik;
                            var kc = new Kontrol($"{m.Tip} {(ust ? "üst" : "alt")} başlık Ç{c.No}, düğümde dudak çentiği (dudaksız net kesit {nl.Gorunen.Replace("x0x", "x")}): N = {Math.Abs(N) / 1000:0.0} kN {(N < 0 ? "basınç" : "çekme")} (φ{(N < 0 ? "Pn" : "Tn")} {(N < 0 ? pnL : tnL) / 1000:0.0}), M = {Mu_ / 1e6:0.000} kN·m (φMn {mnL / 1e6:0.00})", oc, 1, "", kb.Ad);
                            if (ust) { if (kCenU == null || oc > kCenU.Oran) kCenU = kc; } else if (kCenA == null || oc > kCenA.Oran) kCenA = kc;
                        }
                        if (!baslik) { double nv = Math.Abs(N) / pv; { var ky = (m.Tip, c.No); OrguVida[ky] = Math.Max(OrguVida.GetValueOrDefault(ky), Math.Ceiling(nv - 1e-9)); } if (nv > enVid) { enVid = nv; kVid = new Kontrol($"{m.Tip} örgü Ç{c.No} ucu: N = {Math.Abs(N) / 1000:0.0} kN → gereken vida {Math.Ceiling(nv - 1e-9):0} adet (φPnv = {pv / 1000:0.00} kN/vida) (iki yüze bölünür) ≤ sığan {(nv > 12 ? "24 (iki yüzde t = 1,5 mm düğüm levhasıyla)" : "12 (iki yüzde 6'şar, doğrudan)")}", Math.Ceiling(nv - 1e-9), nv > 12 ? 24 : 12, "adet", kb.Ad); } }
                    }
                    // saçak kuyruğu (konsol üst başlık)
                    if (m.Kuyruk > 50)
                    {
                        double bk = Math.Max(m.YukGen(0), m.Kirim ? Y.YarimAralik / 2 : 0);
                        double mk = Math.Abs(qK * bk / kat + kb.G * self) * m.Kuyruk * m.Kuyruk / 2, mnK = Dayanim.PhiB * Dayanim.Mny(bas, sac).Mn;
                        if (kKuyruk == null || mk / mnK > kKuyruk.Oran) kKuyruk = new Kontrol($"{m.Tip} saçak kuyruğu (konsol {m.Kuyruk:0} mm) M ≤ φMn", mk / 1e6, mnK / 1e6, "kN·m", kb.Ad);
                    }
                }
                {
                    double sh = coz.Sehim["G"] + coz.Sehim["S"], sin = m.Span / G.MakasSehim;
                    if (sh / sin > enSeh) { enSeh = sh / sin; kSeh = new Kontrol($"{m.Tip} düşey sehim (G + S) ≤ L/{G.MakasSehim:0}", sh, sin, "mm", "S1"); }
                }
            }
            if (kUst != null) sUst.Kontroller.Add(kUst); if (kKuyruk != null) sUst.Kontroller.Add(kKuyruk);
            if (kAlt != null) sAlt.Kontroller.Add(kAlt);
            if (gerek > bas.H - 2 * bas.T) Y.Uyarilar.Add($"Makas örgüsü {org.Gorunen} başlık {bas.Gorunen} kanatlarının arasına sığmaz (örgü başlıktan geniş); örgü gövdesi başlık gövdesinden büyük seçilmemelidir.");
            if (kCenU != null) sUst.Kontroller.Add(kCenU); if (kCenA != null) sAlt.Kontroller.Add(kCenA);
            sUst.Notlar.Add(centik
                ? $"İç içe giriş kontrolü: başlık {bas.Gorunen} dudakları arasındaki açıklık {acik:0} mm, örgü {org.Gorunen} (uçta swage ile) {gerek:0} mm genişlik ister; örgü dudaklar arasından geçemez. Her düğümde başlığın iki dudağı örgü genişliği + 2×10 mm boyunca kesilir (dudak çentiği); düğümde başlık dudaksız net kesitle (çentik kısa ve kanatları örgüye iki yüzden vidalı olduğundan yerel burkulmasız, akma) ayrıca kontrol edilmiştir."
                : $"İç içe giriş kontrolü: başlık {bas.Gorunen} dudakları arasındaki açıklık {acik:0} mm ≥ örgü {org.Gorunen} genişliği {gerek:0} mm; örgü dudak kesmeden başlığın içine girer.");
            if (kOrgB != null) sOrg.Kontroller.Add(kOrgB); if (kOrgC != null) sOrg.Kontroller.Add(kOrgC); if (kNarin != null) sOrg.Kontroller.Add(kNarin);
            if (kVid != null) sVid.Kontroller.Add(kVid);
            if (enVid > 12) sVid.Notlar.Add("Bir uca her yüzde doğrudan en çok 6 vida konur; daha fazla vida gereken düğümlerde (çift makasın tepe ve mesnet çevresi) iki yüze t = 1,5 mm galvanizli düğüm levhası konur; örgü ve başlık levhaya vidalanır.");
            sVid.Notlar.Add($"İç içe makas: örgü ucu başlık kanatlarının arasına girer (swage / dudak çentiği), vidalar başlık kanadından örgü kanadına makasın İKİ YÜZÜNDEN atılır; tüm eksenler makas düzlemindedir (yanal dışmerkezlik yok). Her örgü ucu en az 4 vida (her yüzde 2) ile bağlanır; düğümlerdeki vida adedi pafta makas tablosunda verilmiştir. Vida kesme dayanımı AISI S100 J4.3 (φ = 0,50): {pv / 1000:0.00} kN.");
            sVid.D["Pv"] = pv / 1000;
            if (kSeh != null) sSeh.Kontroller.Add(kSeh);
            sUst.Notlar.Add($"İç içe makas: başlık C gövdesi yatay (üst başlık ağzı aşağı, alt başlık ağzı yukarı). Üst başlık düzlem içinde zayıf ekseninde burkulur ve eğilir (boy düğümler arası, Mny etkin kesitle), düzlem dışında aşıklarla tutulur (tutulma boyu {G.AsikAralik * 1000:0} mm, güçlü eksen); yerel eğilme M = w·l²/10.");
            sAlt.Notlar.Add(GTavan > 0 ? "Alt başlık düzlem dışında tavan çıtalarıyla 600 mm'de bir tutulu kabul edilmiştir." : "Tavan yok: alt başlık 2400 mm'de bir boyuna bağ profiliyle tutulmalıdır.");
            Tumu.AddRange(new[] { sUst, sAlt, sOrg, sVid, sSeh });
        }
        private (string Ad, double D, double Dw) Vida() => Dayanim.VidaBul(G.Vida);
        /// <summary>İç içe giriş: örgünün (uçta swage ile 2t daraltılmış) dış genişliği başlık dudakları arasındaki açıklığa sığıyor mu (2 mm boşlukla).
        /// Sığmıyorsa düğümde başlık dudakları kesilmelidir.</summary>
        public static bool DudakGirisi(CKesit bas, CKesit org, out double acik, out double gerek)
        {
            acik = bas.H - 2 * bas.T - 2 * Math.Max(0, bas.C); gerek = org.H - 2 * org.T;
            return gerek <= acik - 2;
        }
        public static double Boy(Makas m, MakasCubuk c) => Math.Sqrt(Math.Pow(m.Dugum[c.J].U - m.Dugum[c.I].U, 2) + Math.Pow(m.Dugum[c.J].Z - m.Dugum[c.I].Z, 2));

        /// <summary>Makas çubuğunun zarf kuvveti (kN): en büyük çekme ve basınç.</summary>
        public (double Cekme, double Basinc) Zarf(string tip, int e)
        {
            if (!MakasCozumleri.TryGetValue(tip, out var c)) return (0, 0);
            double ck = 0, bs = 0;
            foreach (var kb in Komblar) { double n = KombDeger(kb, c.N["G"][e], c.N["S"][e], c.N["Q"][e], c.N["Wb"][e], c.N["We"][e]) / 1000; ck = Math.Max(ck, n); bs = Math.Min(bs, n); }
            return (ck, bs);
        }
        /// <summary>Panel görünüşündeki kafes çapraz elemanının uç vidası: elemanın bulunduğu göz (duvar + konum) Nv; düğüm yatayı 2 (yatay bileşenler düğümde dengelenir, yatay eleman kuvvet taşımaz).</summary>
        public int CaprazVida(Panel p, Parca q)
        {
            if (Math.Abs(q.Z1 - q.Z0) < 1) return 2;
            double xm = (q.X0 + q.X1) / 2; var c = p.Capraz.FirstOrDefault(k => xm >= k.X0 - 300 && xm <= k.X1 + 300);
            var g = Gozler.Where(g => g.D == p.D).OrderBy(g => Math.Abs(g.X0 - (p.X0 + c.X0))).FirstOrDefault();
            return g?.Nv ?? 4;
        }
        public int VidaAdedi(string tip, int e) { var z = Zarf(tip, e); double pv = Dayanim.VidaKesme(Y.MOrgu.T, Y.MBaslik.T, Vida().D, Y.Sac.Fu, Y.Sac.Fu) / 1000; return Math.Max(4, (int)Math.Ceiling(Math.Max(z.Cekme, -z.Basinc) / pv - 1e-9)); }

        // ------------------------------------------------------------------ aşık (makas aralarında)
        private void AsikHesap()
        {
            var a = Y.AsikK; var sac = Y.Sac; var s = new ElemanSonuc { Ad = "Aşıklar (makas üstünde, sürekli)", Kesit = a.Gorunen, Anahtar = "Asik" };
            double L = Y.AsikAciklik > 100 ? Y.AsikAciklik : Math.Max(400, G.MakasAralik * 1000), ara = G.AsikAralik;   // mm (makaslar arası mesnet aralığı), m (eğik)
            AsikL = L;
            double cos = 1 / Kos, gN = GCati * cos, sN = Kar * cos * cos, qN = Qcati * cos * cos;       // yüzeye dik, kN/m² (eğik alan)
            double wAsagi = Math.Max(1.2 * gN + 1.6 * sN + 0.8 * CpBasinc * Qp, Math.Max(1.2 * gN + 1.6 * qN, 1.2 * gN + 1.6 * CpBasinc * Qp + 0.5 * sN)) * ara;   // kN/m
            double wYukari = Math.Max(0, -(0.9 * gN + 1.6 * CpEmmeYerel * Qp)) * ara;
            double mnA, mnY;
            if (a.Tur == KesitTuru.Sapka) { mnA = Dayanim.PhiB * Dayanim.SapkaMn(a, sac, true); mnY = Dayanim.PhiB * Dayanim.SapkaMn(a, sac, false); }
            else { mnA = Dayanim.PhiB * Dayanim.Mnx(a, sac, 0).Mn; mnY = Dayanim.PhiB * Dayanim.Mnx(a, sac, L).Mn; }
            s.Ekle($"Eğilme, aşağı yük (L = {L:0} mm, aralık {ara * 1000:0} mm) M ≤ φMn", wAsagi * L * L / 8 / 1e6, mnA / 1e6, "kN·m", "Y2–Y5");
            if (wYukari > 0) s.Ekle("Eğilme, rüzgâr emmesi (alt başlık basınçta, tutulmamış) M ≤ φMn", wYukari * L * L / 8 / 1e6, mnY / 1e6, "kN·m", "Y6");
            double wS = (gN + sN) * ara, sehim = 5 * wS * Math.Pow(L, 4) / (384 * E * a.Ix);
            s.Ekle("Sehim (G + S) ≤ L/200", sehim, L / 200, "mm", "S1");
            // aşık – makas bağlantısı: her kesişimde iki vida (şapkanın iki alt kanadından üst başlık gövdesine). Ara mesnet tepkisi 2 açıklıklı sürekli kirişte 1,25·w·L.
            var v = Vida(); double rMes = 1.25 * L / 1000;   // kN/(kN/m)
            double pvA = Dayanim.VidaKesme(a.T, Y.MBaslik.T, v.D, sac.Fu, sac.Fu), ptA = Dayanim.VidaCekme(a.T, Y.MBaslik.T, v.D, v.Dw, sac.Fu, sac.Fu);
            if (wYukari > 0) s.Ekle($"Aşık – makas vidaları, rüzgâr emmesi: mesnet tepkisi 1,25·w·L = {wYukari * rMes:0.00} kN ≤ 2 vida çekip çıkarma / baş sıyrılması 2·φPnt (S100 J4.4)", wYukari * rMes, 2 * ptA / 1000, "kN", "Y6");
            double sinA = Y.Egim / Kos, wPar = Math.Max(1.4 * GCati, 1.2 * GCati + 1.6 * Kar * cos) * sinA * ara;   // çatı düzlemine paralel (eğim aşağı), kN/m
            s.Ekle($"Aşık – makas vidaları, çatı düzleminde kayma: {wPar * rMes:0.00} kN ≤ 2·φPnv (S100 J4.3)", wPar * rMes, 2 * pvA / 1000, "kN", "Y2");
            s.Notlar.Add($"Aşıklar makas üst başlıklarının ÜSTÜNDEN sürekli geçer (sürekli kiriş; mesnet aralığı makas aralığı L = {L:0} mm, moment w·L²/8 güvenli yanda); her makas kesişiminde şapkanın iki alt kanadından birer altıgen başlı matkap uçlu vidayla üst başlığa bağlanır (köşebent yok). Parça boyu {YapiModel.AsikParcaMax:0} mm'yi aşarsa ek bir makasın üstünde, iki parça bindirilip ikisi birlikte vidalanır. Aşağı yükte basınç başlığı çatı kaplamasıyla tutulur; rüzgâr emmesinde alt başlık tutulmamış kabul edilmiştir. İki kanattan vidalı aşık, makas üst başlığını yanal olarak tutar (MiTek GN-78).");
            s.D["wA"] = wAsagi; s.D["wY"] = wYukari; s.D["L"] = L;
            Tumu.Add(s);
        }

        // ------------------------------------------------------------------ tavan aşığı (alt başlıklar arasında)
        private void TavanAsikHesap()
        {
            if (G.TavanAsikAralik <= 0.05 || Y.TavanAsiklar.Count == 0) return;
            var a = Y.TavanK; var sac = Y.Sac; var s = new ElemanSonuc { Ad = "Tavan aşıkları (alt başlıklar arasında)", Kesit = a.Gorunen, Anahtar = "TavanAsik" };
            double L = Y.TavanAsiklar.Select(q => Math.Sqrt(Math.Pow(q.U1 - q.U0, 2) + Math.Pow(q.V1 - q.V0, 2))).Max(), ara = G.TavanAsikAralik;
            double gT = GTavan, w = Math.Max(1.4 * gT, 1.2 * gT + 1.6 * 0.25) * ara;   // kN/m (tavan arası bakım yükü 0,25 kN/m²)
            // yatık C (gövde altta, kanatlar yukarı): zayıf eksende eğilme (Mny, Iy); şapka: kaplama altta, üst kenar tutulmamış
            double mn = Dayanim.PhiB * (a.Tur == KesitTuru.Sapka ? Dayanim.SapkaMn(a, sac, false) : Y.TavanYatik ? Dayanim.Mny(a, sac).Mn : Dayanim.Mnx(a, sac, L).Mn), Ie = Y.TavanYatik ? a.Iy : a.Ix;
            s.Ekle($"Eğilme (L = {L:0} mm, aralık {ara * 1000:0} mm) M ≤ φMn", w * L * L / 8 / 1e6, mn / 1e6, "kN·m", "Y1–Y2");
            double sehim = 5 * gT * ara * Math.Pow(L, 4) / (384 * E * Ie);
            s.Ekle("Sehim (G) ≤ L/250", sehim, L / 250, "mm", "S1");
            // uç bağlantısı: yatık C'de gövde kesilir, iki kanat yanlara açılıp alt başlık kanadına oturur (iki kulak, her birinde 1 vida); şapkada kıvrılmış dil + 2 vida
            var v = Vida(); double pvK = Dayanim.VidaKesme(a.T, Y.MBaslik.T, v.D, sac.Fu, sac.Fu);
            s.Ekle($"Uç kulağı – alt başlık: {(Y.TavanYatik ? "yanlara açılan iki kanat, her birinde 1 vida" : "2 vida")}, uç tepkisi V = w·L/2 ≤ 2·φPnv (S100 J4.3)", w * L / 2000, 2 * pvK / 1000, "kN", "Y1–Y2");
            s.Notlar.Add(Y.TavanYatik
                ? $"Tavan aşıkları makas alt başlıklarının arasında YATIK C: gövde altta yatay, alt yüzü alt başlık alt yüzüyle aynı kotta (tavan levhası buna vidalanır; iç duvar üst raylarıyla çakışmaz), kanatlar yukarı ve kanat yüksekliği alt başlık derinliği ({Y.BasDer:0} mm). Uçta gövde kesilir, iki kanat 90° yanlara açılarak alt başlık kanadının dış yüzüne oturur ve her biri 1 vidayla bağlanır (basit kiriş; ayrı köşebent yok). Gövde genişliği ve sac kalınlığı en hafif yeterli kesit olarak seçilir."
                : $"Tavan aşıkları makas alt başlıklarının arasına, alt yüzleri alt başlık alt yüzüyle aynı hizada konur; yükseklikleri başlık derinliğini ({Y.BasDer:0} mm) aşmaz. Uçları profilden kıvrılmış kulakla alt başlık kanadına 2 vidayla bağlanır.");
            Tumu.Add(s);
        }

        // ------------------------------------------------------------------ duvar dikmeleri
        private (double Oran, string Metin, double Pu, double Mu) DikmeKontrol(CKesit k, double Pu, double wu, double Lbrace, int adet = 1)
        {
            var sac = Y.Sac; double H = Y.H;
            var pn = Dayanim.Pn(k, sac, H, Lbrace, Lbrace); var mn = Dayanim.Mnx(k, sac, Lbrace);
            double Mu_ = wu * H * H / 8, phiPn = adet * Dayanim.PhiC * pn.Pn, phiMn = adet * Dayanim.PhiB * mn.Mn;
            if (Pu <= 0) return (Mu_ / phiMn, $"M = {Mu_ / 1e6:0.00} kN·m ≤ φMn = {phiMn / 1e6:0.00}", Pu, Mu_);
            double pex = adet * Math.PI * Math.PI * E * k.Ix / (H * H), b1 = 1 / Math.Max(0.2, 1 - Pu / pex);
            return (Pu / phiPn + b1 * Mu_ / phiMn, $"P = {Pu / 1000:0.0} kN (φPn {phiPn / 1000:0.0}, {pn.Mod}), M = {Mu_ / 1e6:0.00} kN·m (φMn {phiMn / 1e6:0.00})", Pu, Mu_);
        }
        public int KusakSira => Math.Max(1, (int)Math.Ceiling(Y.H / (G.KusakAralik * 1000) - 1e-9) - 1);

        private void DikmeHesap()
        {
            double H = Y.H, mod = Y.Mod; int ns = KusakSira; double Lb = H / (ns + 1);
            var kd = Y.DisDikme; var s = new ElemanSonuc { Ad = "Dış duvar dikmeleri", Kesit = kd.Gorunen + $" / {mod:0}", Anahtar = "DisDikme" };
            double wDuvar = GDisDuvar * mod / 1000 * H / 1000 / 2;           // üst yarının ağırlığı, kN
            double wW = CpDuvarKenar * Qp * 1e-3 * mod;                    // N/mm
            double enO = 0; Kontrol en = null;
            foreach (var kb in Komblar)
            {
                double P = (KombDeger(kb, MakasTepkiG, MakasTepkiS, MakasTepkiQ, MakasTepkiWb, MakasTepkiWe) + kb.G * wDuvar) * 1000;
                double w = Math.Max(kb.Wb, kb.We) * wW;
                var r = DikmeKontrol(kd, P, w, Lb);
                if (r.Oran > enO) { enO = r.Oran; en = new Kontrol($"Makas altı dikme: {r.Metin} — etkileşim", r.Oran, 1, "", kb.Ad); }
            }
            if (CiftTepki > 0)
            {
                var rc = DikmeKontrol(kd, (CiftTepki + 1.2 * wDuvar) * 1000, 0.8 * wW, Lb, 2);
                s.Ekle($"Çift makas altı çift dikme (2×{kd.Gorunen}): {rc.Metin} — etkileşim", rc.Oran, 1, "", "Y3");
            }
            if (en != null) s.Kontroller.Add(en);
            double sehim = 5 * wW * Math.Pow(H, 4) / (384 * E * kd.Ix);
            s.Ekle($"Rüzgâr sehimi (cp,net {CpDuvarKenar:0.0}) ≤ H/{G.DikmeSehim:0}", sehim, H / G.DikmeSehim, "mm", "W");
            s.Ekle("Narinlik (güçlü eksen) H/rx ≤ 200", H / kd.Rx, 200, "", "");
            s.Notlar.Add($"Dikmeler {ns} sıra yatay kuşakla tutulur (zayıf eksen ve burulma boyu {Lb:0} mm); kaplamanın tutma etkisi hesaba katılmamıştır. Makaslar dikme hizasına oturur; üst ray eğilmeye çalıştırılmaz.");
            s.D["P"] = (1.2 * MakasTepkiG + 1.6 * MakasTepkiS); s.D["wW"] = wW; s.D["Lb"] = Lb;
            Tumu.Add(s);
            var ki = Y.IcDikme; var si = new ElemanSonuc { Ad = "İç duvar dikmeleri", Kesit = ki.Gorunen + $" / {mod:0}", Anahtar = "IcDikme" };
            double wI = Math.Max(CpIc * Qp, 0.25) * 1e-3 * mod, Pi = 1.2 * GIcDuvar * mod / 1000 * H / 1000 / 2 * 1000;
            var ri = DikmeKontrol(ki, Pi, 1.6 * wI, Lb);
            si.Ekle($"İç basınç farkı ({Math.Max(CpIc * Qp, 0.25):0.00} kN/m²) + öz ağırlık: {ri.Metin} — etkileşim", ri.Oran, 1, "", "Y5");
            si.Ekle($"Sehim ≤ H/{G.DikmeSehim:0}", 5 * wI * Math.Pow(H, 4) / (384 * E * ki.Ix), H / G.DikmeSehim, "mm", "W");
            si.Ekle("Narinlik (güçlü eksen) H/rx ≤ 200", H / ki.Rx, 200, "", "");
            si.Notlar.Add("İç duvarlar çatı yükü taşımaz (makaslar dış duvarlar arasında serbest açıklıklıdır); makas alt başlığı ile iç duvar üst rayı arasında düşey hareket payı bırakılır.");
            Tumu.Add(si);
        }

        // ------------------------------------------------------------------ lento ve boşluk kenar dikmeleri
        private bool LentoHesap()
        {
            bool degisti = false; var sac = Y.Sac; double H = Y.H;
            var sl = new ElemanSonuc { Ad = "Lentolar", Kesit = "kutu (2C) / kafes lento", Anahtar = "Lento" };
            var sk = new ElemanSonuc { Ad = "Boşluk kenar ve yastık dikmeleri", Kesit = "", Anahtar = "KenarDikme" };
            Kontrol enL = null, enK = null, enY = null; double enBur = 0; string enBurAd = "";
            double Lb = H / (KusakSira + 1);
            foreach (var d in Y.Duvarlar)
                foreach (var b in d.Bosluklar)
                {
                    var k = d.Dikme; double bf = k.B, L = b.Gen + bf;     // yastık dikmesi eksenleri arası
                    if (!Ayar.TryGetValue(b.Ad, out var ay)) ay = new BoslukAyar();
                    // yükler: boşluğun üstüne oturan makasların mesnet alanları (tekil) + lento üstü duvar; kalkan duvarında çatı şeridi
                    var noktalar = new List<(double X, double Alan)>();
                    for (int i = 0; i < d.MakasX.Count; i++) if (d.MakasX[i] > b.X0 && d.MakasX[i] < b.X1) noktalar.Add((d.MakasX[i] - b.X0 + bf / 2, d.MakasAlan[i] / 1e6));   // m²
                    double gUst = (d.Dis ? GDisDuvar : GIcDuvar) * (H - b.Ust) / 1000;     // kN/m
                    double seritG = 0, seritS = 0;
                    if (d.Dis && !d.Tasiyici) { double ser = (Y.Makaslar.Count > 1 ? Math.Abs(Y.Makaslar[1].Konum - Y.Makaslar[0].Konum) / 2 : 600) + Y.Sacak; seritG = (GCatiPlan + GTavan) * ser / 1000; seritS = Kar * ser / 1000; }
                    double Mu_ = 0, Vu = 0, Ms = 0; string kbAd = "";
                    double Moment(double q, double w, out double v)
                    {
                        double ra = w * L / 2000 + noktalar.Sum(n => q * n.Alan * (L - n.X) / L), rb = w * L / 2000 + noktalar.Sum(n => q * n.Alan * n.X / L), mmax = 0;
                        for (int i = 0; i <= 40; i++) { double x = L * i / 40, m = ra * x - w * x * x / 2e3 - noktalar.Where(n => n.X < x).Sum(n => q * n.Alan * (x - n.X)); mmax = Math.Max(mmax, m); }
                        v = Math.Max(ra, rb); return mmax;
                    }
                    foreach (var kb in Komblar)
                    {
                        double mm = Moment(Math.Max(0, AlanYuku(kb)), kb.G * (gUst + seritG) + kb.S * seritS, out double vv);
                        if (mm > Mu_) { Mu_ = mm; kbAd = kb.Ad; }
                        Vu = Math.Max(Vu, vv);
                    }
                    Ms = Moment(GCatiPlan + GTavan + Kar, gUst + seritG + seritS, out _);
                    double MuN = Mu_ * 1e3, VuN = Vu * 1e3, MsN = Ms * 1e3;       // kN·mm → N·mm
                    var mn = Dayanim.Mnx(k, sac, 0); double vn = Dayanim.Vn(k, sac);
                    double Oran(int adet) => Math.Max(MuN / (adet * Dayanim.PhiB * mn.Mn), Math.Max(VuN / (adet * Dayanim.PhiV * vn), (5.0 / 48) * MsN * L * L / (E * adet * k.Ix) / (L / G.LentoSehim)));
                    double dk = (H - d.Ray.T - bf / 2) - (b.Ust + bf / 2);    // kafes lento başlık eksenleri arası
                    bool kafes = false; int adetL = 2; double oranL;
                    if (Oran(2) <= 1) oranL = Oran(2);
                    else if (dk >= 250)
                    {
                        kafes = true; adetL = 1;
                        double Nb = MuN / dk; var pn = Dayanim.Pn(k, sac, Y.Mod, Y.Mod, Y.Mod); double phiT = Dayanim.Cekme(k.A, k.T, sac, 2, Vida().D);
                        double teta = Math.Atan2(dk, Math.Max(Y.Mod, 1.2 * dk)), Nd = VuN / Math.Sin(teta), Ld = dk / Math.Sin(teta); var pd = Dayanim.Pn(k, sac, Ld, Ld, Ld);
                        // iç içe kafes lento: örgü başlık dudaklarından geçemiyorsa düğümde başlık dudakları kesilir → düğümde dudaksız net kesit
                        var nlk = CKesit.Olustur(KesitTuru.C, k.H, k.B, 0, k.T); bool cenK = !DudakGirisi(k, k, out _, out _);
                        double pnLk = Dayanim.PhiC * nlk.A * sac.Fy, tnLk = Dayanim.Cekme(nlk.A, nlk.T, sac, 2, Vida().D);
                        double OranK(int nb) { double ie = 2 * nb * k.A * dk * dk / 4 * 0.75, sehim = (5.0 / 48) * MsN * L * L / (E * ie); double cen = cenK ? Math.Max(Nb / (nb * pnLk), Nb / (nb * tnLk)) : 0; return Math.Max(cen, Math.Max(Nb / (nb * Dayanim.PhiC * pn.Pn), Math.Max(Nb / (nb * phiT), Math.Max(Nd / (nb * Dayanim.PhiC * pd.Pn), sehim / (L / G.LentoSehim))))); }
                        oranL = OranK(1); if (oranL > 1) { adetL = 2; oranL = OranK(2); }
                    }
                    else { adetL = 3; oranL = Oran(3); }
                    if (ay.Kafes != kafes || ay.LentoAdet != adetL) { ay.Kafes = kafes; ay.LentoAdet = adetL; degisti = true; }
                    var kl = new Kontrol($"{b.Ad} ({d.Ad}, {b.Gen:0} mm) {(kafes ? $"kafes lento (h = {dk:0} mm, başlık ve örgü {adetL}×{k.Gorunen})" : $"{adetL}×{k.Gorunen} kutu lento")}: M = {MuN / 1e6:0.00} kN·m, V = {VuN / 1000:0.0} kN — eğilme / kesme / sehim zarfı", oranL, 1, "", kbAd);
                    if (enL == null || oranL > enL.Oran) enL = kl;
                    LentoOzet.Add((b.Ad, d.Ad, b.Gen, kafes, adetL, ay.Kenar, MuN / 1e6, VuN / 1000));
                    if (!kafes) { double rb = VuN / (adetL * Dayanim.GovdeBurusma(k, sac, true, bf)); if (rb > enBur) { enBur = rb; enBurAd = b.Ad; } }   // S100 G5: uç mesnet, mesnede bağlı, oturma boyu = yastık dikmesi kanadı
                    var pj = Dayanim.Pn(k, sac, b.Ust, Lb, Lb); double oj = VuN / (Dayanim.PhiC * pj.Pn);
                    if (enY == null || oj > enY.Oran) enY = new Kontrol($"{b.Ad} yastık dikmesi: lento tepkisi N = {VuN / 1000:0.0} kN ≤ φPn", VuN / 1000, Dayanim.PhiC * pj.Pn / 1000, "kN", kbAd);
                    // kenar dikmesi: boşluğun yarısından gelen rüzgâr; yastık dikmesi eğilmeye katılır
                    if (d.Dis)
                    {
                        double trib = b.Gen / 2 + Y.Mod / 2, w = 1.6 * CpDuvarKenar * Qp * 1e-3 * trib, M = w * H * H / 8;
                        int gerek = 1; double mnK = Dayanim.PhiB * Dayanim.Mnx(k, sac, Lb).Mn, ws = CpDuvarKenar * Qp * 1e-3 * trib;
                        while (gerek < 6 && (M / ((gerek + 1) * mnK) > 1 || 5 * ws * Math.Pow(H, 4) / (384 * E * (gerek + 1) * k.Ix) > H / G.DikmeSehim)) gerek++;
                        if (ay.Kenar != gerek) { ay.Kenar = gerek; degisti = true; }
                        double ok = Math.Max(M / ((gerek + 1) * mnK), 5 * ws * Math.Pow(H, 4) / (384 * E * (gerek + 1) * k.Ix) / (H / G.DikmeSehim));
                        var kk = new Kontrol($"{b.Ad} ({d.Ad}) kenar dikmesi: {gerek} kenar + 1 yastık {k.Gorunen}, rüzgâr şeridi {trib:0} mm, M = {M / 1e6:0.00} kN·m — eğilme / sehim zarfı", ok, 1, "", "Y5");
                        if (enK == null || ok > enK.Oran) enK = kk;
                    }
                    Ayar[b.Ad] = ay;
                }
            if (enL != null) sl.Kontroller.Add(enL); else sl.Notlar.Add("Boşluk yok.");
            if (enY != null) sk.Kontroller.Add(enY); if (enK != null) sk.Kontroller.Add(enK);
            sl.Notlar.Add("Lentonun üstüne makas oturan yerde ve yastık dikmesi üstünde lento gövdeleri arasına berkitme parçası (kısa C) konur (S100 G7 mesnet berkitmesi)." + (enBur > 0 ? $" Berkitmesiz gövde buruşması (S100 G5, uç mesnet) en elverişsiz lentoda ({enBurAd}) oran {enBur.ToString("0.00", Inv)}{(enBur > 1 ? ": berkitme parçası ŞARTTIR" : ": berkitmesiz de yeterli, berkitme parçası ek güvenliktir")}." : ""));
            sl.Notlar.Add("Lento, yastık dikmelerine basit oturan kiriştir; üstüne oturan makas tepkileri tekil yük, lento üstü duvar yayılı yük alınmıştır. Kutu lento yetmeyen geniş boşluklarda lento üstündeki duvar yüksekliği kafes lento olarak düzenlenir. Kafes lentoda örgü, başlık kanatlarının arasına girer; aynı ölçü profilde örgü başlık dudaklarından geçemediği için her düğümde başlık dudakları örgü genişliği + 2×10 mm boyunca kesilir (dudak çentiği) ve düğümde dudaksız net kesitle kontrol edilir.");
            sk.Notlar.Add("Kenar dikmeleri ile yastık dikmesi birbirine 300 mm'de bir çift vidayla bağlanır ve birlikte çalışır.");
            sk.Kesit = string.Join(", ", Y.Duvarlar.Select(d => d.Dikme.Gorunen).Distinct());
            Tumu.Add(sl); Tumu.Add(sk);
            return degisti;
        }

        // ------------------------------------------------------------------ yatay yük taşıyıcı sistem
        /// <summary>Kafes çapraz gözünün örgü geometrisi: kat sayısı, kat yüksekliği, çapraz boyu.</summary>
        public (int Np, double Hp, double Ld) KafesGeo(CelikDuvar d, double bg)
        {
            double tr = d.Ray.T, bf = d.Dikme.B; var (cap, yat, hp) = YapiModel.KafesDuzen(0, bg, tr, Y.H - tr, bf, 40);
            double ld = cap.Max(q => Math.Sqrt(Math.Pow(q.X1 - q.X0, 2) + Math.Pow(q.Z1 - q.Z0, 2)));
            return (cap.Count, hp, ld);
        }

        private void YatayHesap()
        {
            var sac = Y.Sac; double H = Y.H, ov = Y.Sacak;
            double Lx = Y.Cx1 - Y.Cx0, Ly = Y.Cy1 - Y.Cy0;
            CatiAlan = (Lx + 2 * ov) * (Ly + 2 * ov) / 1e6;
            WDuvar = Y.Duvarlar.Sum(d => d.L / 1000 * H / 1000 / 2 * (d.Dis ? GDisDuvar : GIcDuvar));
            WMakas = Y.Makaslar.Sum(m => (MakasCozumleri.TryGetValue(m.Tip, out var c) ? c.Kg : 60) * (m.Cift ? 2 : 1)) * 9.81e-3;
            WCati = CatiAlan * GCatiPlan; WTavan = Lx * Ly / 1e6 * GTavan; WKar = 0.3 * Kar * CatiAlan;
            Wdeprem = WCati + WTavan + WMakas + WDuvar + WKar + WMarkiz;
            Hn = (H + Y.MahyaZ / 2) / 1000; TpA = 0.07 * Math.Pow(Hn, 0.75);
            VtMin = 0.04 * Wdeprem * G.Ie * Sds;
            // rüzgâr toplam yatay kuvveti: duvarın üst yarısı + topuk (cpe,D − cpe,E = 1,3) + çatı düşey izdüşümü (0,8)
            double hr = (1.3 * (H / 2 + Y.Topuk) + 0.8 * (Y.MahyaZ - Y.Topuk)) / 1000;
            FwX = Qp * (Ly + 2 * ov) / 1000 * hr; FwY = Qp * (Lx + 2 * ov) / 1000 * hr;
            bool kafes = Y.KafesCapraz;
            var sc = new ElemanSonuc { Ad = kafes ? "Kafes çaprazlar (yatay yük)" : "Çapraz şeritler (yatay yük)", Kesit = kafes ? "C örgü, göz genişliği makas aralarına göre" : $"şerit {G.SeritGen:0}×{G.SeritT.ToString("0.0#", Inv)} mm", Anahtar = "Capraz" };
            var su = new ElemanSonuc { Ad = "Çapraz gözü uç dikmeleri", Kesit = "", Anahtar = "UcDikme" };
            var so = new ElemanSonuc { Ad = "Yatay öteleme", Kesit = "", Anahtar = "Otelenme" };
            var v = Vida(); double As = G.SeritGen * G.SeritT;
            double phiTs = Dayanim.Cekme(As, G.SeritT, sac, 2, v.D);   // brüt akma, net kopma ve vidalı uçta J6.2 (φ 0,50, Us 0,9)
            double Lb = H / (KusakSira + 1);
            int gn = 0;
            var gozYon = new Dictionary<bool, List<CaprazGoz>>();
            foreach (bool yatay in new[] { true, false })
            {
                var goz = new List<CaprazGoz>(); gozYon[yatay] = goz;
                foreach (var d in Y.Duvarlar.Where(d => d.Yatay == yatay))
                    foreach (var c in d.Capraz)
                    {
                        double b = c.X1 - c.X0; var q = new CaprazGoz { D = d, X0 = c.X0, X1 = c.X1, B = b, Ad = $"Ç{++gn}", Yatay = yatay };
                        if (kafes)
                        {
                            double bg = b; var (np, hp, ld) = KafesGeo(d, bg); var k = d.Dikme;
                            double I = 2 * k.A * b * b / 2, kf = 3 * E * I / (H * H * H), ks = E * k.A * bg * bg / (np * ld * ld * ld);
                            q.K = 1 / (1 / kf + 1 / ks); q.Ld = ld; q.Teta = Math.Atan2(hp, bg);
                            q.Vkap = 1.1 * Dayanim.Pn(k, sac, ld, ld, ld).Pn * bg / ld / 1000;
                        }
                        else
                        {
                            double ld = Math.Sqrt(b * b + H * H); q.Teta = Math.Atan2(H, b); q.Ld = ld;
                            q.K = E * As * Math.Cos(q.Teta) * Math.Cos(q.Teta) / ld; q.Vkap = 1.1 * As * sac.Fy * Math.Cos(q.Teta) / 1000;
                        }
                        goz.Add(q);
                    }
            }
            // kütle merkezi (gerçek yüklerle) ve rijitlik merkezi; burulma rijitliği iki doğrultudaki gözlerden
            {
                double wDuz = WCati + WTavan + WMakas + WKar + WMarkiz;
                Km = Y.KutleMerkezi(wDuz, GDisDuvar, GIcDuvar);
                var gx = gozYon[true]; var gy = gozYon[false];
                RmY = gx.Count > 0 ? gx.Sum(q => q.K * q.D.Eksen) / gx.Sum(q => q.K) : Km.Y;   // x yönü gözleri (yatay duvarlar) → RM'nin y koordinatı
                RmX = gy.Count > 0 ? gy.Sum(q => q.K * q.D.Eksen) / gy.Sum(q => q.K) : Km.X;
                Ktors = gx.Sum(q => q.K * Math.Pow(q.D.Eksen - RmY, 2)) + gy.Sum(q => q.K * Math.Pow(q.D.Eksen - RmX, 2));
            }
            foreach (bool yatay in new[] { true, false })
            {
                var goz = gozYon[yatay];
                string yon = yatay ? "X" : "Y"; double FwK = yatay ? FwX : FwY, Fw = 1.6 * FwK;
                if (goz.Count == 0)
                {
                    sc.Ekle($"{yon} doğrultusunda çapraz gözü yok", 1, 0, "", "");
                    if (yatay) { OranX = 9; TxHesap = TpA; Tx = TTasarim; SaeX = Sae(Tx); RaX = RaT(Tx); VtX = Math.Max(Wdeprem * SaeX / RaX, VtMin); } else { OranY = 9; TyHesap = TpA; Ty = TTasarim; SaeY = Sae(Ty); RaY = RaT(Ty); VtY = Math.Max(Wdeprem * SaeY / RaY, VtMin); }
                    continue;
                }
                double topK = goz.Sum(q => q.K);
                // doğal titreşim periyodu (bilgi): tek serbestlik dereceli sistem, T = 2π·√(W / (g·K)); TBDY 10.2.6.1: hafif çelikte spektral ivme T = 0,2 s ile alınır
                double Th = 2 * Math.PI * Math.Sqrt(Wdeprem * 1000 / (9810 * topK)), T = TTasarim;
                double sae = Sae(T), ra = RaT(T), Fe = Math.Max(Wdeprem * sae / ra, VtMin);
                if (yatay) { TxHesap = Th; Tx = T; SaeX = sae; RaX = ra; VtX = Fe; KX = topK; } else { TyHesap = Th; Ty = T; SaeY = sae; RaY = ra; VtY = Fe; KY = topK; }
                // esnek diyafram: hatların etki genişliği
                var hatlar = goz.GroupBy(q => Math.Round(q.D.Eksen / 50)).Select(gr => (Eksen: gr.First().D.Eksen, G: gr.ToList())).OrderBy(h => h.Eksen).ToList();
                double a0 = yatay ? Y.Cy0 : Y.Cx0, a1 = yatay ? Y.Cy1 : Y.Cx1;
                for (int i = 0; i < hatlar.Count; i++)
                {
                    double alt = i == 0 ? a0 : (hatlar[i - 1].Eksen + hatlar[i].Eksen) / 2, ust = i == hatlar.Count - 1 ? a1 : (hatlar[i].Eksen + hatlar[i + 1].Eksen) / 2;
                    double pay = (ust - alt) / (a1 - a0), hk = hatlar[i].G.Sum(q => q.K);
                    foreach (var q in hatlar[i].G) q.PayEsnek = pay * q.K / hk;
                }
                double enOran = 0;
                // rijit diyafram: öteleme payı + burulma (dışmerkezlik e = KM − RM, TBDY 4.7.3.2 ek dışmerkezlik ±0,05·L); burulmanın azaltıcı etkisi alınmaz
                double cM = yatay ? Km.Y : Km.X, cR = yatay ? RmY : RmX, lDik = yatay ? Ly : Lx;
                foreach (var q in goz)
                {
                    double t = q.K / topK, di = q.D.Eksen - cR;
                    foreach (double e in new[] { cM - cR + 0.05 * lDik, cM - cR - 0.05 * lDik })
                        if (Ktors > 1e-6 * (KX + KY) * (Lx * Lx + Ly * Ly)) t = Math.Max(t, q.K / topK + q.K * di * e / Ktors);
                    q.PayRijit = t;
                }
                // TBDY 4.4.2.1: E(H) = ±E(öz) ± 0,3·E(dik). Dik doğrultudaki deprem bu doğrultunun gözlerine yalnız burulma yoluyla kuvvet verir:
                // ek pay = 0,3 · K·|d|·(|e_dik| + 0,05·L_dik) / Kθ (dik doğrultu taban kesmesi bu doğrultununkine eşit: T = 0,2 s her iki yönde)
                double cMd = yatay ? Km.X : Km.Y, cRd = yatay ? RmX : RmY, lDik2 = yatay ? Lx : Ly;
                bool burulmaVar = Ktors > 1e-6 * (KX + KY + 1) * (Lx * Lx + Ly * Ly);
                foreach (var q in goz) q.PayDik = burulmaVar ? 0.3 * q.K * Math.Abs(q.D.Eksen - cR) * (Math.Abs(cMd - cRd) + 0.05 * lDik2) / Ktors : 0;
                foreach (var q in goz)
                {
                    double pay = Math.Max(q.PayRijit, q.PayEsnek);
                    q.Vw = Fw * pay; q.Ve = Fe * Math.Max(q.PayRijit + q.PayDik, q.PayEsnek); q.Vtas = Math.Max(q.Vw, Math.Min(G.D * q.Ve, Math.Max(q.Vkap, q.Ve)));
                    Gozler.Add(q);
                }
                void Ek(ElemanSonuc s, string ad, double istem, double kap, string birim, string kb) { s.Ekle(ad, istem, kap, birim, kb); if (kap > 0) enOran = Math.Max(enOran, istem / kap); else enOran = 9; }
                if (kafes)
                {
                    var enW = goz.OrderByDescending(q => Math.Max(q.Vw, q.Ve) / Dayanim.Pn(q.D.Dikme, sac, q.Ld, q.Ld, q.Ld).Pn).First(); var k = enW.D.Dikme;
                    double bgz = enW.B;
                    double Vg = Math.Max(enW.Vw, enW.Ve), Nd = Vg * 1000 * enW.Ld / bgz; var pn = Dayanim.Pn(k, sac, enW.Ld, enW.Ld, enW.Ld);
                    Ek(sc, $"{yon} yönü, {enW.Ad} ({enW.D.Ad}): göz kesmesi V = {Vg:0.0} kN ({(enW.Ve >= enW.Vw ? "deprem" : "rüzgâr")}), örgü çubuğu {k.Gorunen} (L = {enW.Ld:0} mm) basınç N ≤ φPn", Nd / 1000, Dayanim.PhiC * pn.Pn / 1000, "kN", enW.Ve >= enW.Vw ? "E" : "1,6W");
                    double Nbag = enW.Vtas * 1000 * enW.Ld / bgz, pv = Dayanim.VidaKesme(k.T, k.T, v.D, sac.Fu, sac.Fu); int nv = (int)Math.Ceiling(Nbag / pv - 1e-9);
                    Ek(sc, $"{yon} yönü örgü ucu vidaları: N = {Nbag / 1000:0.0} kN (D ile büyütülmüş) → {nv} vida ≤ 12{(nv > 8 ? " (8'den fazlası için uçta t = 1,5 mm düğüm levhası)" : "")}", nv, 12, "adet", "E·D");
                    sc.D[yon + "nv"] = Math.Max(nv, 2);
                    // her göz kendi kuvvetiyle (çizim ve metraj göz başına; en az 2 vida)
                    foreach (var q in goz) { double pvq = Dayanim.VidaKesme(q.D.Dikme.T, q.D.Dikme.T, v.D, sac.Fu, sac.Fu); q.Nv = Math.Max(2, (int)Math.Ceiling(q.Vtas * 1000 * q.Ld / q.B / pvq - 1e-9)); }
                    {
                        // TBDY 10.4.2.1(c): çapraz uç birleşiminde net kesit, P_net = An·Fu ≥ 1,20·P_n,çapraz (P_n,çapraz = φt·Ag·Fy, φt = 0,90); kesitte 2 vida deliği
                        double ag = k.A, an = ag - 2 * (v.D + 0.5) * k.T, pnc = 0.90 * ag * sac.Fy;
                        Ek(sc, $"{yon} yönü örgü çubuğu net kesit (TBDY 10.4.2.1c): 1,20·φt·Ag·Fy ≤ An·Fu (An = {an:0} mm², 2 vida deliği)", 1.2 * pnc / 1000, an * sac.Fu / 1000, "kN", "TBDY");
                    }
                    {
                        // düğüm dış merkezliği: çapraz uçları yatay elemandan ve birbirinden 40 mm uzak → iç uç dikmesi düğümde yerel eğilme alır
                        var kd = Y.UcKesit(enW.D.Dikme); double bfd = kd.B, s0 = (enW.Ld > 0 ? Math.Sqrt(Math.Max(0, enW.Ld * enW.Ld - Math.Pow(bgz, 2))) : 0) / bgz;
                        double hh = bfd / 2 * Math.Sqrt(1 + s0 * s0), e = bfd / 2 + 40 + hh, Hn = enW.Vtas * 1000;   // N
                        // dışmerkezlik duvar düzleminde: dikmenin zayıf ekseninde (gövdeye paralel eksen) eğilme — önceden güçlü eksen Mnx ile kontrol ediliyordu
                        double Me = Hn * e / 2, phiMe = Dayanim.PhiB * Dayanim.Mny(kd, sac).Mn;
                        Ek(sc, $"{yon} yönü düğüm dış merkezliği: çapraz ucu ile düğüm ekseni arası e = {e:0} mm, iç uç dikmesinde duvar düzleminde M = H·e/2 ≤ φMny (zayıf eksen, {kd.Gorunen})", Me / 1e6, phiMe / 1e6, "kN·m", "E·D");
                    }
                    // makası taşıyan göz başlık kirişi (2C, uç dikmelerine mesnetli basit kiriş)
                    foreach (var q in goz)
                    {
                        double bfq = q.D.Dikme.B; var mxl = q.D.MakasX.Where(mx => mx > q.X0 + bfq && mx < q.X1 - bfq).ToList(); if (mxl.Count == 0) continue;
                        double Pm = (1.2 * MakasTepkiG + 1.6 * MakasTepkiS) * 1000, Mb = mxl.Sum(mx => Pm * (mx - q.X0) * (q.X1 - mx) / q.B), phiMb = 2 * Dayanim.PhiB * Dayanim.Mnx(q.D.Dikme, sac, q.B).Mn;
                        Ek(sc, $"{q.Ad} ({q.D.Ad}) göz başlık kirişi 2×{q.D.Dikme.Gorunen}: {mxl.Count} makas tepkisi P = {Pm / 1000:0.0} kN, M ≤ φMn", Mb / 1e6, phiMb / 1e6, "kN·m", "Y3");
                        break;
                    }
                }
                else
                {
                    var enW = goz.OrderByDescending(q => Math.Max(q.Vw, q.Ve) / Math.Cos(q.Teta)).First();
                    double Vg = Math.Max(enW.Vw, enW.Ve), Tu = Vg * 1000 / Math.Cos(enW.Teta);
                    Ek(sc, $"{yon} yönü, {enW.Ad} ({enW.D.Ad}, b = {enW.B:0} mm): göz kesmesi V = {Vg:0.0} kN ({(enW.Ve >= enW.Vw ? "deprem" : "rüzgâr")}), şerit çekmesi T ≤ φTn", Tu / 1000, phiTs / 1000, "kN", enW.Ve >= enW.Vw ? "E" : "1,6W");
                    double Tbag = enW.Vtas * 1000 / Math.Cos(enW.Teta);
                    double pv = Dayanim.VidaKesme(G.SeritT, enW.D.Dikme.T * 2, v.D, sac.Fu, sac.Fu); int nv = (int)Math.Ceiling(Tbag / pv - 1e-9);
                    Ek(sc, $"{yon} yönü şerit ucu vidaları: T = {Tbag / 1000:0.0} kN (D ile büyütülmüş) → {nv} vida ≤ düğüm levhasına sığan 16", nv, 16, "adet", "E·D");
                    sc.D[yon + "nv"] = nv;
                }
                // uç dikmesi (çift): devrilme basıncı + makas tepkisi
                {
                    var enU = goz.OrderByDescending(q => (q.Vtas * H / q.B * 1000 + (q.D.Tasiyici ? ((1.2 + 0.2 * Sds) * MakasTepkiG + 0.2 * MakasTepkiS) * 1000 : 0)) / Dayanim.Pn(Y.UcKesit(q.D.Dikme), sac, H, Lb, Lb).Pn).First(); var kd = Y.UcKesit(enU.D.Dikme);
                    double C = enU.Vtas * H / enU.B * 1000 + (enU.D.Tasiyici ? ((1.2 + 0.2 * Sds) * MakasTepkiG + 0.2 * MakasTepkiS) * 1000 : 0);
                    Ek(su, $"{yon} yönü {enU.Ad} ({enU.D.Ad}) uç dikmesi (2×{kd.Gorunen}): devrilme basıncı + makas tepkisi (E1: (1,2 + 0,2·SDS)G + 0,2S) N = {C / 1000:0.0} kN ≤ φPn", C / 1000, 2 * Dayanim.PhiC * Dayanim.Pn(kd, sac, H, Lb, Lb).Pn / 1000, "kN", "E·D");
                    if (kafes)
                    {
                        // AISI S100 H1.2 / Yönetmelik §8.1: iç uç dikmesinde eksenel kuvvet (çift dikmenin yarısı) ile düğüm dışmerkezlik momenti (zayıf eksen) birlikte;
                        // moment ikinci mertebe etkisiyle α = 1 / (1 − P/Pey) büyütülür (Pey: zayıf eksen Euler yükü, kuşak aralığı Lb)
                        double enO = 0; string enMetin = "";
                        foreach (var q in goz)
                        {
                            var kq = Y.UcKesit(q.D.Dikme); double bfq = kq.B, s0 = q.Ld > 0 ? Math.Sqrt(Math.Max(0, q.Ld * q.Ld - q.B * q.B)) / q.B : 0;
                            double e = bfq / 2 + 40 + bfq / 2 * Math.Sqrt(1 + s0 * s0), Me = q.Vtas * 1000 * e / 2;
                            double P1 = (q.Vtas * H / q.B * 1000 + (q.D.Tasiyici ? ((1.2 + 0.2 * Sds) * MakasTepkiG + 0.2 * MakasTepkiS) * 1000 : 0)) / 2;
                            double pey = Math.PI * Math.PI * E * kq.Iy / (Lb * Lb), al = 1 / Math.Max(0.2, 1 - P1 / pey);
                            double phiP = Dayanim.PhiC * Dayanim.Pn(kq, sac, H, Lb, Lb).Pn, phiM = Dayanim.PhiB * Dayanim.Mny(kq, sac).Mn, o = P1 / phiP + al * Me / phiM;
                            if (o > enO) { enO = o; enMetin = $"{yon} yönü {q.Ad} ({q.D.Ad}) iç uç dikmesi {kq.Gorunen}: N = {P1 / 1000:0.0} kN (φPn {phiP / 1000:0.0}) + düğüm momenti α·M = {al * Me / 1e6:0.00} kN·m (φMny {phiM / 1e6:0.00}) — H1.2 etkileşimi"; }
                        }
                        if (enO > 0) Ek(su, enMetin, enO, 1, "", "E·D");
                    }
                }
                // öteleme
                {
                    var enD = goz.OrderByDescending(q => Math.Max(q.PayRijit, q.PayEsnek) / q.K).First();
                    double pay = Math.Max(enD.PayRijit, enD.PayEsnek), dW = FwK * pay * 1000 / enD.K, dE = Fe * pay * 1000 / enD.K;
                    Ek(so, $"{yon} yönü rüzgâr ötelemesi (karakteristik) ≤ H/{G.Otelenme:0}", dW, H / G.Otelenme, "mm", "W");
                    Ek(so, $"{yon} yönü deprem etkin göreli ötelemesi (R/I)·δ/h ≤ 0,016", G.R / G.Ie * dE / H, 0.016, "", "E");
                }
                sc.D[yon + "Fw"] = FwK; sc.D[yon + "n"] = goz.Count;
                if (yatay) OranX = enOran; else OranY = enOran;
            }
            if (kafes)
            {
                sc.Notlar.Add($"Kafes çapraz gözü: genişliği makas oturma noktalarına göre her yerde ayrı (900–1800 mm), iki uç dikmesi (çift) arasında zigzag C örgü. Göz düşey konsol kafes olarak çalışır: örgü çubukları kesmeyi, uç dikmeleri devrilme momentini (N = V·H/b) taşır. Rijitlik eğilme (uç dikmeleri) ve kayma (örgü) şekil değiştirmelerinden hesaplanmıştır.");
                sc.Notlar.Add("Yönetmelik taslağı çaprazın alt ve üst ray arasında sürekli tek eleman olmasını ister (Bölüm 6, Şekil 6.4); zigzag örgüde süreklilik uç dikmeleriyle sağlanır. Tek parça çapraz istenirse \"X şerit çapraz\" seçilir.");
            }
            else sc.Notlar.Add("Her gözde iki çapraz şerit (X) vardır; yalnız çekmeye çalışan şerit hesaba katılır.");
            var icGoz = Gozler.Where(q => !q.D.Dis).Select(q => q.D.Ad).Distinct().ToList();
            if (icGoz.Count > 0)
                sc.Notlar.Add($"Dış duvarlarda yeterli göz yeri bulunamadığından altında temel hatılı olan iç duvarlara da çapraz gözü konmuştur ({string.Join(", ", icGoz)}). Bu duvarların üst rayı makas alt başlığına / tavan aşıklarına düşeyde oyuklu (hareket payı bırakan), yatayda kesme aktaran bağlantıyla bağlanır; göz uçlarındaki çekme ankrajları temel hatılına yapılır.");
            sc.Notlar.Add($"Kütle merkezi x ={(Km.X - Y.Cx0) / 1000:0.00} m, y = {(Km.Y - Y.Cy0) / 1000:0.00} m; rijitlik merkezi x = {(RmX - Y.Cx0) / 1000:0.00} m, y = {(RmY - Y.Cy0) / 1000:0.00} m (dış köşeden). Dışmerkezlik ex = {Math.Abs(Km.X - RmX) / 1000:0.00} m ({Math.Abs(Km.X - RmX) / Lx * 100:0.#} % Lx), ey = {Math.Abs(Km.Y - RmY) / 1000:0.00} m ({Math.Abs(Km.Y - RmY) / Ly * 100:0.#} % Ly). Gözler, rijitlik merkezi kütle merkezine en yakın ve burulma rijitliği en büyük olacak şekilde seçilmiştir.");
            sc.Notlar.Add("Göz kesmesi, rijit diyafram (rijitlik oranı + burulma: dışmerkezlik ve ±%5 ek dışmerkezlik) ve esnek diyafram (etki genişliği) dağılımlarının büyüğüdür. Çaprazlar yalnız hesabın gerektirdiği kadar göze konmuştur; uç bağlantıları, uç dikmeleri ve çekme ankrajları D ile büyütülmüş deprem kuvvetine (örgünün / şeridin beklenen dayanımını aşmayacak şekilde) göre boyutlandırılmıştır.");
            su.Kesit = "2×" + Y.UcKesit(Y.DisDikme).Gorunen + (Y.UcKesit(Y.DisDikme) != Y.DisDikme ? " (göz uç dikmesi, duvardan kalın)" : "");
            Tumu.Add(sc); Tumu.Add(su); Tumu.Add(so);
        }

        // ------------------------------------------------------------------ ankrajlar
        private static double Ase(double d) => d switch { <= 10 => 58, <= 12 => 84.3, <= 16 => 157, <= 20 => 245, _ => 353 };

        private void AnkrajHesap()
        {
            var sac = Y.Sac; double H = Y.H, fc = Y.Fck, kokFc = Math.Sqrt(fc);
            double fut = G.AnkrajSinifi == "5.8" ? 500 : 800;
            double dk = PrefabrikGirdi.Sayi(G.AnkrajCap, 12), dc = PrefabrikGirdi.Sayi(G.HoldDownCap, 16);
            AnkrajK = (dk, Ase(dk), G.Hef, fut); AnkrajC = (dc, Ase(dc), G.HoldDownHef, fut);
            var harc = KimyasalHarclar.Bul(G.KimyasalHarc);
            double cDis = Y.DisDikme.H / 2 + Math.Max(0, (Y.Tem != null ? (Y.Tem.Gen - (Y.Cx1 - Y.Cx0)) / 2 : 0));
            if (cDis < 30) cDis = Y.DisDikme.H / 2;
            double cIc = Y.HatilGen / 2;
            // ---- çekme ankrajı
            var sc = new ElemanSonuc { Ad = "Çekme ankrajları (çapraz gözü uçları)", Kesit = $"M{dc:0} ({G.AnkrajSinifi}) hef {G.HoldDownHef:0} mm, {(G.Kimyasal ? "kimyasal" : "mekanik")}", Anahtar = "CekmeAnkraj" };
            if (Gozler.Count > 0)
            {
                double Tug(CaprazGoz q) => Math.Max(0, q.Vtas * H / q.B - (0.9 - 0.2 * Sds) * ((q.D.Dis ? GDisDuvar : GIcDuvar) * q.B / 1000 * H / 1000 / 2 + (q.D.Tasiyici ? MakasTepkiG / 2 : 0)));
                var en = Gozler.OrderByDescending(Tug).First();
                double Tu = Tug(en);   // kN
                bool deprem = G.D * en.Ve >= en.Vw; double sis = deprem ? 0.75 : 1.0;
                double c1 = en.D.Dis ? cDis : cIc, hef = G.HoldDownHef;
                double Nsa = 0.75 * AnkrajC.Ase * fut / 1000;
                double Nb = 7 * kokFc * Math.Pow(hef, 1.5) / 1000, c2 = Math.Min(1.5 * hef, Y.HatilGen - c1);
                double ANc = (Math.Min(c1, 1.5 * hef) + c2) * 3 * hef, ANco = 9 * hef * hef, psiEd = c1 < 1.5 * hef ? 0.7 + 0.3 * c1 / (1.5 * hef) : 1;
                double Ncb = 0.65 * sis * ANc / ANco * psiEd * Nb;
                sc.Ekle($"{en.Ad} ({en.D.Ad}): çekme Tu = {Tu:0.0} kN ({(deprem ? "E·D" : "1,6W")} devrilme − (0,9 − 0,2·SDS)G; E2) ≤ çelik φNsa", Tu, Nsa, "kN", deprem ? "E·D" : "Y6");
                if (Tu <= Ncb) sc.Ekle($"Beton koni kopması φNcb (hatıl kenarı ca1 = {c1:0} mm, ANc/ANco = {ANc / ANco:0.00}, ψed = {psiEd:0.00}{(deprem ? ", deprem 0,75" : "")})", Tu, Ncb, "kN", deprem ? "E·D" : "Y6");
                else
                {
                    // dar hatılda koni kopması yetmez: ankrajın iki yanına ilave etriye (ankraj donatısı, ACI 318-19 17.5.2.1)
                    double asGerek = Tu * 1000 / (0.75 * 420); int kol = asGerek <= 4 * 50.3 ? 4 : 8; double asVar = kol * 50.3;
                    sc.Ekle($"Koni kopması φNcb = {Ncb:0.0} kN yetersiz → ankraj donatısı: gerekli As = {asGerek:0} mm² ≤ ankrajın iki yanında {kol / 2} ilave Φ8 etriye ({kol} kol)", asGerek, asVar, "mm²", deprem ? "E·D" : "Y6");
                    sc.Notlar.Add($"Hatıl genişliği ({Y.HatilGen:0} mm) koni kopması için yetersiz olduğundan her çekme ankrajının iki yanına, ankrajdan en çok {0.5 * hef:0} mm uzakta {(kol == 4 ? "birer" : "ikişer")} ilave Φ8 kapalı etriye konur (temel paftasına işlenecek); çekme kuvveti bu etriyelerle hatıl gövdesine aktarılır.");
                    sc.D["AnkrajDonatisi"] = kol / 2;
                }
                if (G.Kimyasal)
                {
                    double cNa = 10 * dc * Math.Sqrt(harc.Tau / 7.6), ANa = (Math.Min(c1, cNa) + Math.Min(cNa, Y.HatilGen - c1)) * 2 * cNa, ANao = 4 * cNa * cNa, psiNa = c1 < cNa ? 0.7 + 0.3 * c1 / cNa : 1;
                    double Na = 0.65 * sis * ANa / ANao * psiNa * harc.Tau * Math.PI * dc * hef / 1000;
                    sc.Ekle($"Aderans (sıyrılma) φNa (τ = {harc.Tau:0.0} MPa, cNa = {cNa:0} mm)", Tu, Na, "kN", deprem ? "E·D" : "Y6");
                }
                var v = Vida(); double pv = Dayanim.VidaKesme(3.0, Y.UcKesit(en.D.Dikme).T * 2, v.D, 360, sac.Fu);
                int nv = (int)Math.Ceiling(Tu * 1000 / pv - 1e-9);
                sc.Ekle($"Çekme elemanı – uç dikmesi vidaları: {nv} vida ≤ 24", nv, 24, "adet", deprem ? "E·D" : "Y6");
                sc.D["Tu"] = Tu; sc.D["nv"] = Math.Max(nv, 6); sc.D["c1"] = c1;
                sc.Notlar.Add("Çekme ankrajı, uç dikmesine vidalanan köşebent / hazır çekme elemanı (hold-down) üzerinden temel hatılına bağlanır.");
                if (!sc.Yeterli)
                {
                    // göz sayısı araması için iki yönün oranı ayrı: öbür yönün en kötü gözü çekme kuvvetiyle orantılı ölçeklenir (kontroller Tu ile doğrusal)
                    foreach (bool yt in new[] { true, false })
                    {
                        var gl = Gozler.Where(q => q.Yatay == yt).ToList(); if (gl.Count == 0 || Tu <= 0) continue;
                        double o = sc.Oran * gl.Max(Tug) / Tu;
                        if (yt) OranX = Math.Max(OranX, o); else OranY = Math.Max(OranY, o);
                    }
                }
            }
            Tumu.Add(sc);
            // ---- kayma ankrajı
            var sk = new ElemanSonuc { Ad = "Ray (kayma) ankrajları", Kesit = $"M{dk:0} ({G.AnkrajSinifi}) hef {G.Hef:0} mm, en çok {G.AnkrajAralik * 1000:0} mm arayla", Anahtar = "KaymaAnkraj" };
            {
                double hef = G.Hef, c1 = cDis;
                double Vsa = 0.65 * 0.6 * AnkrajK.Ase * fut / 1000;
                double Vb = 0.6 * Math.Pow(Math.Min(hef, 8 * dk) / dk, 0.2) * Math.Sqrt(dk) * kokFc * Math.Pow(c1, 1.5) / 1000;      // kenara dik
                double VcbDik = 0.70 * Vb, VcbPar = 0.70 * 2 * Vb;
                double Nb = 7 * kokFc * Math.Pow(hef, 1.5) / 1000, ANc = (Math.Min(c1, 1.5 * hef) + Math.Min(1.5 * hef, Y.HatilGen - c1)) * 3 * hef, ANco = 9 * hef * hef, psiEd = c1 < 1.5 * hef ? 0.7 + 0.3 * c1 / (1.5 * hef) : 1;
                double Vcp = 0.70 * (hef < 65 ? 1 : 2) * ANc / ANco * psiEd * Nb;
                double enV = 0; string enAd = "";
                foreach (var gr in Gozler.GroupBy(q => q.D))
                {
                    int n = Y.Ankrajlar.Count(a => a.D == gr.Key); if (n == 0) continue;   // çekme ankrajları da kesme taşır
                    double V = gr.Sum(q => q.Vtas) / n;
                    if (V > enV) { enV = V; enAd = $"{gr.Key.Ad} ({n} ankraj)"; }
                }
                if (enV > 0)
                {
                    sk.Ekle($"Duvar düzleminde kesme, {enAd}: V ≤ çelik φVsa", enV, Vsa, "kN", "E·D");
                    sk.Ekle($"Duvar düzleminde kesme: kenara paralel beton kopması φVcb (ca1 = {c1:0} mm)", enV, VcbPar, "kN", "E·D");
                    sk.Ekle("Kaldıraçlı kopma φVcp", enV, Vcp, "kN", "E·D");
                }
                double Vr = 1.6 * CpDuvarKenar * Qp * H / 2000 * G.AnkrajAralik;
                sk.Ekle($"Duvara dik rüzgâr tepkisi (ankraj aralığı {G.AnkrajAralik * 1000:0} mm): V ≤ kenara dik beton kopması φVcb", Vr, VcbDik, "kN", "Y5");
                var ray = Y.Duvarlar.First(d => d.Dis).Ray; double ez = Dayanim.BulonEzilme(dk, ray.T, sac.Fu, false) / 1000;   // AISI S100 J3.3.1: C Tablo J3.3.1-1 (d/t), mf = 0,75 (pul yalnız somun altında, alt yüz betona oturur)
                sk.Ekle($"Ray gövdesi ezilmesi (t = {ray.T:0.0#} mm, d/t = {dk / ray.T:0.0}, mf = 0,75: pul yalnız somun altında) V ≤ φPn", Math.Max(enV, Vr), ez, "kN", "E·D");
                sk.D["Vsa"] = Vsa; sk.D["VcbDik"] = VcbDik; sk.D["c1"] = c1;
                sk.Notlar.Add("Ankrajlar ray gövdesinin ortasından, en az 50×50×3 mm pul ile geçirilir; ray uçlarından ve kapı boşluğu kenarlarından 150 mm içeride başlar.");
            }
            Tumu.Add(sk);
        }

        // ------------------------------------------------------------------ öneri
        /// <summary>Yetersiz kontrolleri gidermek için kesitleri büyütür (her deneme tam hesap).</summary>
        public static PrefabrikGirdi Oner(MimariPlan mim, TemelAltlik tem, PrefabrikGirdi g0, out List<string> degisen)
        {
            var g = g0.Kopya(); degisen = new();
            string[] kal = { "1.0", "1.2", "1.5", "2.0", "2.5", "3.0" }; double[] kalD = CKesit.Kalinliklar;
            string Buyut(string ad)
            {
                var k = CKesit.Coz(ad); if (k == null) return null;
                if (k.Tur == KesitTuru.C) return CKesit.KatalogSonraki(k)?.Ad;
                foreach (var t in kalD) if (t > k.T + 1e-9) return CKesit.AdYap(k.Tur, k.H, k.B, k.C, t);
                if (k.Tur == KesitTuru.C) foreach (var b in CKesit.CBoyutlar) if (b.H > k.H) return CKesit.AdYap(KesitTuru.C, b.H, b.B, b.C, 1.15);
                if (k.Tur == KesitTuru.Sapka) foreach (var b in CKesit.SapkaBoyutlar) if (b.H > k.H) return CKesit.AdYap(KesitTuru.Sapka, b.H, b.B, b.C, 0.95);
                return null;
            }
            bool Kalin(bool dis)
            {
                int i = Array.IndexOf(kal, dis ? g.DisT : g.IcT); if (i < 0 || i >= kal.Length - 1) return false;
                if (dis) { g.DisT = kal[i + 1]; g.DisDikme = ""; } else { g.IcT = kal[i + 1]; g.IcDikme = ""; }
                return true;
            }
            for (int tur = 0; tur < 40; tur++)
            {
                var h = new PrefabrikHesap(mim, tem, g);
                var kotu = h.Tumu.Where(e => !e.Yeterli).ToList();
                if (kotu.Count == 0) break;
                bool yap = false;
                foreach (var e in kotu)
                {
                    switch (e.Anahtar)
                    {
                        case "MakasUst": case "MakasAlt": case "MakasSehim": { var y = Buyut(g.MakasBaslik); if (y != null) { g.MakasBaslik = y; yap = true; } } break;
                        case "MakasOrgu": case "MakasVida": { var y = Buyut(g.MakasOrgu); if (y != null) { g.MakasOrgu = y; yap = true; } } break;
                        case "Asik": { var y = Buyut(g.Asik); if (y != null) { g.Asik = y; yap = true; } } break;
                        case "DisDikme": case "KenarDikme": case "Lento": yap = Kalin(true); break;
                        case "IcDikme": yap = Kalin(false); break;
                        case "UcDikme": yap = Kalin(false) || Kalin(true); break;
                        case "Capraz": case "Otelenme":
                            if (g.KafesCapraz) yap = Kalin(false) || Kalin(true);
                            else if (g.SeritGen < 150) { g.SeritGen += 20; yap = true; } else if (g.SeritT < 2.0) { g.SeritT = g.SeritT < 1.5 ? 1.5 : 2.0; g.SeritGen = 80; yap = true; }
                            break;
                        case "CekmeAnkraj": if (g.HoldDownHef < 300) { g.HoldDownHef += 20; yap = true; } else if (g.HoldDownCap != "24") { g.HoldDownCap = g.HoldDownCap == "12" ? "16" : g.HoldDownCap == "16" ? "20" : "24"; yap = true; } break;
                        case "KaymaAnkraj": if (g.AnkrajAralik > 0.45) { g.AnkrajAralik = Math.Round(g.AnkrajAralik - 0.2, 2); yap = true; } else if (g.AnkrajCap != "20") { g.AnkrajCap = g.AnkrajCap == "10" ? "12" : g.AnkrajCap == "12" ? "16" : "20"; yap = true; } break;
                    }
                    if (yap) break;
                }
                if (!yap) break;
            }
            foreach (var p in typeof(PrefabrikGirdi).GetProperties())
            {
                if (!p.CanWrite) continue;
                var a = p.GetValue(g0); var b = p.GetValue(g);
                if (!Equals(a, b)) degisen.Add($"{p.Name}: {a} → {b}");
            }
            return g;
        }

        /// <summary>
        /// Yalnız yetersiz çıkan eleman gruplarını büyütür; yeterli elemanlara dokunmaz. Her grup oranına göre tek adımda
        /// gereken kesite atlanır ve bütün değişiklikler birlikte uygulanır; en çok 4 doğrulama hesabı yapılır (Öner'in tek tek denemesi yerine).
        /// </summary>
        public static PrefabrikGirdi YetersizBuyut(MimariPlan mim, TemelAltlik tem, PrefabrikGirdi g0, out List<string> degisen, out int hesapSayisi, int turSayisi = 4)
        {
            var g = g0.Kopya(); degisen = new(); hesapSayisi = 0;
            string[] kal = { "1.0", "1.2", "1.5", "2.0", "2.5", "3.0" };
            // C kesit: kesit modülü oranı karşılayan ilk katalog kesiti
            string Atla(string ad, double r, bool zayif = false)
            {
                var k = CKesit.Coz(ad); if (k == null || k.Tur != KesitTuru.C) return null;
                var n = k; double S(CKesit q) => zayif ? q.Sy : q.Sx;   // iç içe makas başlığı zayıf ekseninde çalışır
                for (int i = 0; i < 12; i++) { var s = CKesit.KatalogSonraki(n); if (s == null) break; n = s; if (S(n) >= S(k) * r) break; }
                return n == k ? null : n.Ad;
            }
            // şapka aşık: başlık derinliğine sığan, mukavemet momenti oranı karşılayan ilk (hafif) şapka
            string SapkaAtla(CKesit k, double r, double der)
            {
                if (k == null || k.Tur != KesitTuru.Sapka) return null;
                var n = YapiModel.AsikUygunlar(der).Where(q => q.G > k.G + 1e-6).FirstOrDefault(q => q.Sx >= k.Sx * Math.Pow(r, 0.7)) ?? YapiModel.AsikUygunlar(der).Where(q => q.G > k.G + 1e-6).LastOrDefault();
                return n?.Ad;
            }
            // duvar dikmesi kalınlığı: kapasite kalınlıkla yaklaşık t^1,25 artar
            bool Kalin(bool dis, double r)
            {
                string cur = dis ? g.DisT : g.IcT; int i = Array.IndexOf(kal, cur); if (i < 0 || i >= kal.Length - 1) return false;
                double t0 = double.Parse(cur, CultureInfo.InvariantCulture), hedef = t0 * Math.Pow(r, 0.8);
                int j = i + 1; while (j < kal.Length - 1 && double.Parse(kal[j], CultureInfo.InvariantCulture) < hedef - 1e-9) j++;
                if (dis) { g.DisT = kal[j]; g.DisDikme = ""; } else { g.IcT = kal[j]; g.IcDikme = ""; }
                return true;
            }
            // çapraz gözü uç dikmesi kalınlığı (UcT): yalnız göz uçlarındaki çift dikmeler kalınlaşır; t0 = gözlerdeki en kalın uç dikmesi
            bool UcKalin(double r, double t0)
            {
                double hedef = t0 * Math.Pow(r, 0.8);
                foreach (var s in kal) { double t = double.Parse(s, CultureInfo.InvariantCulture); if (t > t0 + 1e-6 && (t >= hedef - 1e-9 || s == kal[^1])) { g.UcT = s; return true; } }
                return false;
            }
            for (int tur = 0; tur < turSayisi; tur++)
            {
                var h = new PrefabrikHesap(mim, tem, g); hesapSayisi++;
                double ucT0 = h.Gozler.Select(q => h.Y.UcKesit(q.D.Dikme).T).DefaultIfEmpty(0).Max();
                var kotu = h.Tumu.Where(e => !e.Yeterli).ToList();
                if (kotu.Count == 0) break;
                // anahtar → grup; her grup bir kez, en büyük oranla
                string Grup(string a) => a switch
                {
                    "MakasUst" or "MakasAlt" or "MakasSehim" => "baslik", "MakasOrgu" or "MakasVida" => "orgu", "Asik" => "asik", "TavanAsik" => "tavan",
                    "DisDikme" or "KenarDikme" or "Lento" => "dis", "IcDikme" => "ic", "UcDikme" => "uc", "Capraz" or "Otelenme" => "capraz",
                    "CekmeAnkraj" => "cekme", "KaymaAnkraj" => "kayma", _ => null
                };
                bool yap = false;
                // çapraz gözü / uç dikmesi yetmediğinde yalnız o gözün bulunduğu duvarın dikme kalınlığı (dış duvar ve dış kalınlıktaki iç duvar: DisT,
                // ince iç duvar: IcT) artırılır — önceden tek göz yüzünden bütün duvarlar kalınlaşıyordu
                (bool Dis, bool Ic) GozDuvari(IEnumerable<ElemanSonuc> gr)
                {
                    bool dis = false, ic = false;
                    foreach (var k in gr.SelectMany(e => e.Kontroller).Where(k => !k.Yeterli))
                        foreach (Match m in Regex.Matches(k.Ad, @"\(((?:DD|İD)\d+)"))
                        {
                            var d = h.Y.Duvarlar.FirstOrDefault(q => q.Ad == m.Groups[1].Value); if (d == null) continue;
                            if (d.Dis || d.Dikme.H >= h.Y.DisDikme.H - 1) dis = true; else ic = true;
                        }
                    return dis || ic ? (dis, ic) : (true, true);
                }
                foreach (var gr in kotu.Where(e => Grup(e.Anahtar) != null).GroupBy(e => Grup(e.Anahtar)))
                {
                    double r = Math.Max(1.0, gr.Max(e => e.Oran)); if (double.IsInfinity(r)) r = 2;
                    switch (gr.Key)
                    {
                        case "baslik": { var y = Atla(g.MakasBaslik, Math.Pow(r, 0.5), true); /* etkin kesit kalınlıkla hızlı büyür */ if (y != null) { g.MakasBaslik = y; yap = true; } } break;
                        case "orgu": { var y = Atla(g.MakasOrgu, gr.Any(e => e.Anahtar == "MakasVida") ? 1.0 : r); if (y != null) { g.MakasOrgu = y; yap = true; } } break;
                        case "asik":
                            { var y = SapkaAtla(h.Y.AsikK, r, 200) ?? Atla(g.Asik, r); if (y != null) { g.Asik = y; yap = true; } }
                            break;
                        case "tavan" when h.Y.TavanYatik:
                            {
                                // yatık C: aralık levha mesnedi olduğundan korunur; önce sac kalınlığı, sonra gövde genişliği bir kademe (kanat = başlık derinliği sabit)
                                var tk = h.Y.TavanK; double[] tl = { 0.75, 1.0, 1.2, 1.5, 2.0 };
                                double tn = tl.FirstOrDefault(q => q > tk.T + 1e-6), hn = tk.H;
                                if (tn == 0 || (r > 1.3 && tk.H < 100)) { hn = Math.Min(100, tk.H + 10); tn = tk.T; }
                                if (tn > 0 && (tn > tk.T + 1e-6 || hn > tk.H + 1e-6)) { g.TavanAsik = CKesit.AdYap(KesitTuru.C, hn, tk.B, tk.C, tn); yap = true; }
                            }
                            break;
                        case "tavan":
                            if (g.TavanAsikAralik > 0.41 && r < 1.35) { g.TavanAsikAralik = Math.Max(0.4, Math.Round(g.TavanAsikAralik / r - 0.05, 1)); yap = true; }
                            else { var y = SapkaAtla(h.Y.TavanK, r, h.Y.BasDer) ?? Atla(g.TavanAsik, r); if (y != null) { g.TavanAsik = y; yap = true; } }
                            break;
                        case "dis": yap |= Kalin(true, r); break;
                        case "ic": yap |= Kalin(false, r); break;
                        case "uc":
                            if (UcKalin(r, ucT0)) yap = true;   // önce yalnız göz uç dikmeleri
                            else { var (dd, ii) = GozDuvari(gr); if (ii) yap |= Kalin(false, r); if (dd) yap |= Kalin(true, r); }
                            break;
                        case "capraz":
                            if (g.KafesCapraz && gr.SelectMany(e => e.Kontroller).Where(k => !k.Yeterli).All(k => k.Ad.Contains("dış merkezliği")) && UcKalin(r, ucT0)) yap = true;   // yalnız düğüm dışmerkezliği: uç dikmesi
                            else if (g.KafesCapraz) { var (dd, ii) = GozDuvari(gr); if (ii) yap |= Kalin(false, r); if (dd) yap |= Kalin(true, r); }
                            else if (g.SeritGen < 150) { g.SeritGen = Math.Min(150, Math.Ceiling(g.SeritGen * r / 10) * 10); yap = true; }
                            else if (g.SeritT < 2.0) { g.SeritT = g.SeritT < 1.5 ? 1.5 : 2.0; g.SeritGen = 80; yap = true; }
                            break;
                        case "cekme":
                            if (g.HoldDownHef < 400) { g.HoldDownHef = Math.Min(400, Math.Ceiling(g.HoldDownHef * Math.Pow(r, 0.67) / 10) * 10); yap = true; }
                            else if (g.HoldDownCap != "24") { g.HoldDownCap = g.HoldDownCap == "12" ? "16" : g.HoldDownCap == "16" ? "20" : "24"; yap = true; }
                            break;
                        case "kayma":
                            if (g.AnkrajAralik > 0.45) { g.AnkrajAralik = Math.Max(0.4, Math.Floor(g.AnkrajAralik / r * 10) / 10); yap = true; }
                            else if (g.AnkrajCap != "20") { g.AnkrajCap = g.AnkrajCap == "10" ? "12" : g.AnkrajCap == "12" ? "16" : "20"; yap = true; }
                            break;
                    }
                }
                if (!yap) break;
            }
            foreach (var p in typeof(PrefabrikGirdi).GetProperties())
            {
                if (!p.CanWrite) continue;
                var a = p.GetValue(g0); var b = p.GetValue(g);
                if (!Equals(a, b)) degisen.Add($"{p.Name}: {a} → {b}");
            }
            return g;
        }

        /// <summary>
        /// Projeyi en hafif kesitlerle çözer: formdaki (önceki büyütmelerle birikmiş olabilecek) kesitler yok sayılır; duvar dikmeleri duvar kalınlığına
        /// sığan gövdede en ince sacla, makas başlık / örgüsü katalogdaki en hafif C, aşık ve tavan aşığı başlık derinliğine sığan en hafif şapka,
        /// aralıklar ve ankrajlar varsayılan değerle başlar. Sonra yalnız yetmeyen gruplar gerektiği kadar büyütülür (YetersizBuyut), en sonda büyütülen
        /// dikme kalınlıkları ve makas başlığı birer kademe geri denenir (oran atlaması fazla büyütmüş olabilir). Geometri, yükler, kaplamalar, ankraj türü
        /// ve diğer proje bilgileri değişmez.
        /// </summary>
        public static PrefabrikGirdi MinimumCoz(MimariPlan mim, TemelAltlik tem, PrefabrikGirdi g0, out List<string> degisen, out int hesapSayisi, out bool yeterli, Action<string> durum = null)
        {
            var v = new PrefabrikGirdi(); var g = g0.Kopya(); int sayac = 0;
            g.DisT = "1.0"; g.IcT = "1.0"; g.DisDikme = ""; g.IcDikme = ""; g.UcT = v.UcT;
            var mk = CKesit.KatalogC(100, 1.0); g.MakasBaslik = mk.Ad; g.MakasOrgu = mk.Ad;
            var sap = YapiModel.AsikUygunlar(mk.B).FirstOrDefault(); g.Asik = sap?.Ad ?? v.Asik;
            g.TavanAsik = CKesit.AdYap(KesitTuru.C, 50, 40, 12, 0.75);   // tavan aşığı: yatık C, kanat = alt başlık derinliği (model ayarlar); en hafif gövde ve sacdan başlar
            // aşık ve tavan aşığı aralıkları kullanıcının (sabit) değeridir: değiştirilmez
            g.SeritGen = v.SeritGen; g.SeritT = v.SeritT;
            g.AnkrajCap = v.AnkrajCap; g.Hef = v.Hef; g.AnkrajAralik = v.AnkrajAralik; g.HoldDownCap = v.HoldDownCap; g.HoldDownHef = v.HoldDownHef;
            bool Yeter(PrefabrikGirdi q) { sayac++; return new PrefabrikHesap(mim, tem, q).HepsiYeterli; }
            void Coz()
            {
                for (int i = 0; i < 6; i++)
                {
                    durum?.Invoke($"En hafif çözüm: büyütme turu {i + 1}…");
                    var y = YetersizBuyut(mim, tem, g, out var dd, out int n, 3); sayac += n; g = y;
                    if (dd.Count == 0) break;
                }
            }
            // iç içe makasta örgü başlığın kanatları arasına girer: örgünün uçta swage'li gövdesi (H − 2t) başlığın iç açıklığını (H − 2t) aşmamalı
            // (MakasHesap uyarısıyla aynı ölçüt); aşıyorsa örgü, kalınlığı azalmadan sığan en hafif katalog C'ye geçer
            static string OrguSigdir(string baslik, string orgu)
            {
                var b = CKesit.Coz(baslik); var o = CKesit.Coz(orgu); if (b == null || o == null) return orgu;
                double ic = b.H - 2 * b.T;
                if (o.H - 2 * o.T <= ic + 1e-6) return orgu;
                var c = CKesit.CListe().Where(k => k.H - 2 * k.T <= ic + 1e-6 && k.T >= o.T - 1e-6).OrderBy(k => k.G).FirstOrDefault();
                return c?.Ad ?? baslik;
            }
            for (int i = 0; i < 3; i++)
            {
                Coz();
                string og = OrguSigdir(g.MakasBaslik, g.MakasOrgu); if (og == g.MakasOrgu) break;
                g.MakasOrgu = og;
            }
            yeterli = Yeter(g);
            if (yeterli)
            {
                // makas başlığı + örgü birlikte: oran atlaması fazla büyütmüş olabilir. Başlık adayları (aynı gövde, şimdikinden ağır olmayan) hafiften
                // ağıra; her birinde başlığa sığan örgüler hafiften ağıra (en çok 4) denenir; ilk yeten çift alınır
                var bas = CKesit.Coz(g.MakasBaslik); var org0 = CKesit.Coz(g.MakasOrgu);
                if (bas != null && org0 != null)
                {
                    bool bulundu = false;
                    foreach (var c in CKesit.CListe().Where(k => Math.Abs(k.H - bas.H) < 0.5 && k.G <= bas.G + 1e-6).OrderBy(k => k.G))
                    {
                        double ic = c.H - 2 * c.T;
                        foreach (var o in CKesit.CListe().Where(k => k.H - 2 * k.T <= ic + 1e-6).OrderBy(k => k.G).Take(4))
                        {
                            if (c.Ad == g.MakasBaslik && o.G >= org0.G - 1e-6) { bulundu = true; break; }   // şimdiki çiftten hafif değil
                            durum?.Invoke($"En hafif çözüm: makas {c.Ad} / örgü {o.Ad} deneniyor…");
                            var q = g.Kopya(); q.MakasBaslik = c.Ad; q.MakasOrgu = o.Ad;
                            if (Yeter(q)) { g = q; bulundu = true; break; }
                        }
                        if (bulundu) break;
                    }
                }
                // geri deneme: oran atlamasıyla fazla büyütülmüş olabilecek ağır kalemler birer kademe inceltilir, yetiyorsa kalır
                string[] kal = { "1.0", "1.2", "1.5", "2.0", "2.5", "3.0" };
                foreach (bool dis in new[] { true, false })
                    for (int k = 0; k < 3; k++)
                    {
                        int i = Array.IndexOf(kal, dis ? g.DisT : g.IcT); if (i <= 0) break;
                        var q = g.Kopya(); if (dis) q.DisT = kal[i - 1]; else q.IcT = kal[i - 1];
                        // duvar inceltilirken göz uç dikmeleri şimdiki kalınlıkta kalsın (uç dikmesi ayrı kalınlıkla taşır)
                        if (PrefabrikGirdi.Sayi(q.UcT, 0) < double.Parse(kal[i], CultureInfo.InvariantCulture) - 1e-6) q.UcT = kal[i];
                        durum?.Invoke($"En hafif çözüm: {(dis ? "dış" : "iç")} dikme {kal[i - 1]} mm deneniyor…");
                        if (Yeter(q)) g = q; else break;
                    }
                // göz uç dikmesi kalınlığı da kademe kademe geri denenir ("Duvarla aynı"ya kadar)
                for (int k = 0; k < 5; k++)
                {
                    int i = Array.IndexOf(kal, g.UcT); if (i < 0) break;
                    var q = g.Kopya(); q.UcT = i == 0 ? new PrefabrikGirdi().UcT : kal[i - 1];
                    durum?.Invoke($"En hafif çözüm: göz uç dikmesi {q.UcT} deneniyor…");
                    if (Yeter(q)) g = q; else break;
                }
            }
            {
                // formda gerçekte kullanılan dikme sac kalınlığı görünsün (katalog, istenen kalınlıktan ince kesit vermeyebilir: ör. C140 en az 1,5 mm)
                var hf = new PrefabrikHesap(mim, tem, g); sayac++; yeterli = hf.HepsiYeterli;
                string T(double t) => t.ToString("0.0", CultureInfo.InvariantCulture);
                g.DisT = T(hf.Y.DisDikme.T);
                var ince = hf.Y.Duvarlar.Where(d => !d.Dis && d.Dikme.H < hf.Y.DisDikme.H - 1).Select(d => d.Dikme.T).DefaultIfEmpty(hf.Y.IcDikme.T);
                g.IcT = T(ince.Max());
            }
            degisen = new(); hesapSayisi = sayac;
            foreach (var p in typeof(PrefabrikGirdi).GetProperties())
            {
                if (!p.CanWrite) continue;
                var a = p.GetValue(g0); var b = p.GetValue(g);
                if (!Equals(a, b)) degisen.Add($"{p.Name}: {a} → {b}");
            }
            return g;
        }
    }
}
