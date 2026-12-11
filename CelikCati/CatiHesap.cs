using GesRaporu;

namespace CelikCati
{
    /// <summary>Yük kombinasyonu katsayıları (ÇYTHYE 2016, 5.3.1 YDKT): G, S (kar veya çatı hareketli yükü), W, E.</summary>
    public sealed record Kombinasyon(string Ad, double G, double S, double W, double E, bool WEmme)
    {
        public string Metin
        {
            get
            {
                var p = new List<string>();
                void E_(double k, string s) { if (k != 0) p.Add((k == 1 ? "" : k.ToString("0.0#", Hesaplar.Tr)) + s); }
                E_(G, "G"); E_(S, "S"); E_(W, WEmme ? "W(emme)" : "W(basınç)"); E_(E, "E");
                return string.Join(" + ", p);
            }
        }
    }

    public static class Hesaplar
    {
        public static readonly System.Globalization.CultureInfo Tr = new("tr-TR");
        public const double KgKn = 101.97;   // 1 kN = 101,97 kgf
        public const double Gr = 9.80665e-3; // kg → kN

        /// <summary>Taşıyıcı elemanlar için YDKT kombinasyonları (hafif çatı: deprem yüklemesi yapılmaz).</summary>
        public static readonly Kombinasyon[] Kombinasyonlar =
        {
            new("Y1", 1.4, 0, 0, 0, false),
            new("Y2", 1.2, 1.6, 0, 0, false),
            new("Y3", 1.2, 1.6, 0.8, 0, false),
            new("Y4", 1.2, 0.5, 1.6, 0, false),
            new("Y5", 0.9, 0, 1.6, 0, true),
        };

        public static readonly Kombinasyon[] Servis =
        {
            new("S1", 1, 1, 0, 0, false), new("S2", 1, 0, 1, 0, false), new("S3", 1, 0, 1, 0, true),
        };

        /// <summary>
        /// TS EN 1991-1-4 Tablo 7.6 tek eğimli sundurma çatısı net basınç katsayıları (φ = 0, altı boş).
        /// Satır: eğim 0,5,10,15,20,25,30°; sütun: cf max, cf min, A max, A min, B max, B min, C max, C min.
        /// </summary>
        private static readonly double[,] Cp =
        {
            { 0.2, -0.5, 0.5, -0.6, 1.8, -1.3, 1.1, -1.4 },
            { 0.4, -0.7, 0.8, -1.1, 2.1, -1.7, 1.3, -1.8 },
            { 0.5, -0.9, 1.2, -1.5, 2.4, -2.0, 1.6, -2.1 },
            { 0.7, -1.1, 1.4, -1.8, 2.7, -2.4, 1.8, -2.5 },
            { 0.8, -1.3, 1.7, -2.2, 2.9, -2.8, 2.1, -2.9 },
            { 1.0, -1.6, 2.0, -2.6, 3.1, -3.2, 2.3, -3.2 },
            { 1.2, -1.8, 2.2, -3.0, 3.2, -3.8, 2.4, -3.6 },
        };
        public static readonly string[] CpSutun = { "cf", "A", "B", "C" };

        public static (double Max, double Min) CpNet(double alfaDerece, int sutun)
        {
            double a = Math.Clamp(alfaDerece, 0, 30) / 5;
            int i = Math.Min((int)Math.Floor(a), 5);
            double t = a - i;
            double L(int c) => Cp[i, c] + (Cp[i + 1, c] - Cp[i, c]) * t;
            return (L(2 * sutun), L(2 * sutun + 1));
        }

        public static double[] CpSatir(int i) => Enumerable.Range(0, 8).Select(c => Cp[i, c]).ToArray();

        public static double BetonFck(string sinif) => double.TryParse((sinif ?? "C25").TrimStart('C', 'c').Split('/')[0], out var v) ? v : 25;
        public static double BulonFub(string sinif) => sinif switch { "4.6" => 400, "5.6" => 500, "10.9" => 1000, _ => 800 };
    }

    /// <summary>Tek bir sınır durumu kontrolü: istem / kapasite.</summary>
    public sealed record Kontrol(string Ad, double Istem, double Kapasite, string Birim, string Kombinasyon, string Not = null)
    {
        public double Oran => Kapasite > 0 ? Istem / Kapasite : double.PositiveInfinity;
        public bool Yeterli => Oran <= 1.0 + 1e-9;
    }

    /// <summary>Kutu kesit (HSS) dayanımları — ÇYTHYE 2016 (AISC 360-10 ile aynı esaslar), YDKT φ katsayıları.</summary>
    public sealed class KesitDayanim
    {
        public Profil P; public Celik C;
        public double LamF, LamW, LamPf, LamRf, LamPw, LamRw;   // eğilme (güçlü eksen) narinlikleri
        public double Mpx, Mnx, Mpy, Mny, Vnx, Vny, Pny0;
        public string SinifX, SinifY;
        public const double PhiB = 0.90, PhiV = 0.90, PhiC = 0.90, PhiT = 0.90;

        public KesitDayanim(Profil p, Celik c)
        {
            P = p; C = c;
            double e = Celik.E, fy = c.Fy, k = Math.Sqrt(e / fy);
            LamPf = 1.12 * k; LamRf = 1.40 * k; LamPw = 2.42 * k; LamRw = 5.70 * k;
            (Mpx, Mnx, SinifX) = Moment(p.DuzB / p.T, p.DuzH / p.T, p.Zx, p.Sx, p.B, p.H);
            (Mpy, Mny, SinifY) = Moment(p.DuzH / p.T, p.DuzB / p.T, p.Zy, p.Sy, p.H, p.B);
            LamF = p.DuzB / p.T; LamW = p.DuzH / p.T;
            Vnx = Kesme(p.DuzH); Vny = Kesme(p.DuzB);
        }

        /// <summary>Kutu profil eğilme (ÇYTHYE 9.8 / AISC F7): başlık ve gövde yerel burkulması. N·mm.</summary>
        private (double Mp, double Mn, string Sinif) Moment(double bt, double ht, double z, double s, double bBas, double hGov)
        {
            double fy = C.Fy, e = Celik.E, mp = fy * z;
            double mn = mp; string sinif = "kompakt";
            double kfy = Math.Sqrt(fy / e);
            if (bt > LamPf && bt <= LamRf) { mn = Math.Min(mn, mp - (mp - fy * s) * (3.57 * bt * kfy - 4.0)); sinif = "kompakt olmayan başlık"; }
            else if (bt > LamRf)
            {
                // narin başlık: etkin genişlik be = 1,92 t √(E/Fy) [1 − 0,38/(b/t) √(E/Fy)] ≤ b
                double t = P.T, b = bt * t;
                double be = Math.Min(b, 1.92 * t * Math.Sqrt(e / fy) * (1 - 0.38 / bt * Math.Sqrt(e / fy)));
                double kayip = (b - be) * t, yb = hGov / 2 - t / 2;               // basınç başlığından düşülen alan
                double a = P.A - kayip;
                double ybar = kayip * yb / a;                                     // tarafsız eksen çekme tarafına kayar
                double i = s * hGov / 2 - kayip * yb * yb - a * ybar * ybar;
                double seff = i / (hGov / 2 + ybar);
                mn = Math.Min(mn, fy * seff); sinif = "narin başlık";
            }
            if (ht > LamPw && ht <= LamRw) { mn = Math.Min(mn, mp - (mp - fy * s) * (0.305 * ht * kfy - 0.738)); sinif = sinif == "kompakt" ? "kompakt olmayan gövde" : sinif; }
            else if (ht > LamRw) { mn = Math.Min(mn, fy * s * 0.5); sinif = "narin gövde (kullanılmamalı)"; }
            return (mp, Math.Min(mn, mp), sinif);
        }

        /// <summary>Kesme (ÇYTHYE 10.2 / AISC G5): Aw = 2ht, kv = 5. N.</summary>
        private double Kesme(double h)
        {
            double t = P.T, ht = h / t, e = Celik.E, fy = C.Fy, kv = 5;
            double cv = ht <= 1.10 * Math.Sqrt(kv * e / fy) ? 1.0
                      : ht <= 1.37 * Math.Sqrt(kv * e / fy) ? 1.10 * Math.Sqrt(kv * e / fy) / ht
                      : 1.51 * kv * e / (ht * ht * fy);
            return 0.6 * fy * 2 * h * t * cv;
        }

        /// <summary>Eksenel basınç (ÇYTHYE 8 / AISC E3, E7 narin elemanlı kesit). KL mm, N.</summary>
        public (double Pn, double Fcr, double KLr, double Q, double Fe) Basinc(double klx, double kly)
        {
            double e = Celik.E, fy = C.Fy;
            double klr = Math.Max(klx / P.Rx, kly / P.Ry);
            double fe = Math.PI * Math.PI * e / (klr * klr);
            // E7: narin duvar (b/t > 1,40 √(E/Fy)) etkin alan — f = Fy alınarak (güvenli taraf)
            double lr = 1.40 * Math.Sqrt(e / fy);
            double Ae(double b) { double bt = b / P.T; if (bt <= lr) return b * P.T; double be = Math.Min(b, 1.92 * P.T * Math.Sqrt(e / fy) * (1 - 0.38 / bt * Math.Sqrt(e / fy))); return be * P.T; }
            double kayip = 2 * (P.DuzB * P.T - Ae(P.DuzB)) + 2 * (P.DuzH * P.T - Ae(P.DuzH));
            double q = (P.A - kayip) / P.A;
            double fcr = q * fy / fe <= 2.25 ? q * Math.Pow(0.658, q * fy / fe) * fy : 0.877 * fe;
            return (fcr * P.A, fcr, klr, q, fe);
        }

        public double Cekme => C.Fy * P.A; // N (akma)
    }

    /// <summary>Elemanın tüm kontrolleri ve rapora yazılacak ara değerleri.</summary>
    public sealed class ElemanSonuc
    {
        public string Ad = "";
        public List<Kontrol> Kontroller { get; } = new();
        public Dictionary<string, double> D { get; } = new();
        public List<string> Notlar { get; } = new();
        public string Durum = "";   // belirleyici durum açıklaması
        public Kontrol Belirleyici => Kontroller.OrderByDescending(k => k.Oran).FirstOrDefault();
        public double Oran => Kontroller.Count == 0 ? 0 : Kontroller.Max(k => k.Oran);
        public bool Yeterli => Kontroller.All(k => k.Yeterli);
    }

    /// <summary>Çelik çatı statik hesabı. İç birimler: kN, m (kesit: N, mm).</summary>
    public sealed class CatiHesap
    {
        public CatiGirdi G { get; }
        public Geometri Geo { get; }
        public Celik Celik { get; }
        public KesitDayanim DA, DM, DK;

        // Yükler
        public double AlfaDerece, Yukseklik;
        public int KarSatir, KarBolge; public double SkTablo, KarArtis, Sk, Mu1 = 0.8, Kar;
        public double CatiHareketliKn, SdYuk; public bool KarBelirleyici;
        public int RuzgarSatir; public double Q;
        /// <summary>TS EN 1991-1-4 hız basıncı ayrıntısı (TS 498 seçiliyse null) ve kapalı çatı dış basınç zarfları (en küçük, en büyük).</summary>
        public EnRuzgar.Sonuc En;
        public (double Min, double Max) CpeA, CpeB, CpeC; public string CpeTablo = "";
        public (double Max, double Min) CpA, CpB, CpC, Cf;
        public double GKaplama, GAsikAlan, GMertekAlan; // kN/m² (eğik yüzey)
        public const double Surtunme = 0.04;            // TS EN 1991-1-4 Tablo 7.10, çok pürüzlü (oluklu sac)
        public const double KolonCf = 2.0;              // kare kesitli eleman kuvvet katsayısı (TS EN 1991-1-4 7.6, güvenli)

        public ElemanSonuc Asik, AsikKenar, AsikSacak, Mertek, MertekKenar, Kirim, Kolon, Ankraj, Kaynak;
        public ElemanSonuc Capraz, Cerceve;
        public IEnumerable<ElemanSonuc> Tumu => new[] { Asik, AsikKenar, AsikSacak, Mertek, MertekKenar, Kirim, Kolon, Ankraj, Kaynak }
            .Concat(Capraz != null ? new[] { Capraz } : Array.Empty<ElemanSonuc>()).Concat(Cerceve != null ? new[] { Cerceve } : Array.Empty<ElemanSonuc>());
        /// <summary>İki doğrultuda da çaprazlı dikme hattı var: yatay yükü çaprazlar alır, dikmeler tutulu (mafsallı gibi) çalışır.</summary>
        public bool CaprazTutulu => Geo.Caprazlar.Any(c => c.XBoyunca) && Geo.Caprazlar.Any(c => !c.XBoyunca);
        public bool Tutulu => Mafsalli || CaprazTutulu;
        /// <summary>Birim rüzgar katsayısı için çapraz kuvvetleri (kN): göz kesmesi, çubuk kuvveti, dikmeye düşey bileşen.</summary>
        public double CaprazV, CaprazF, CaprazFv, CaprazHx, CaprazHy; public int CaprazNx, CaprazNy;
        /// <summary>Dilatasyon parçalarından çaprazı olmayanlar (rapor ve özet uyarısı).</summary>
        public List<string> CaprazUyarilari { get; } = new();
        public KesitDayanim DC;
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);

        /// <summary>Sürekli aşık analizi (birim yük w = 1 kN/m, EI = 1 kN·m²): en büyük |M| (kN·m), |V| (kN), mesnet tepkisi (kN), iç mesnet tepki büyütmesi, sehim (m); açıklık sayıları.</summary>
        public (double M, double V, double R, double RKat, double D, int NMin, int NMax, int Sayi, bool Surekli) AsikSur;
        /// <summary>Aşık iç mesnet tepki büyütmesi: tüm hatların en büyüğü, hesaba esas merteği kesen hatların en büyüğü ve o hat sayısı.</summary>
        public double RKatTum = 1, RKatKritik = 1; public int RKatHat;

        public double OkAsik, OkMertek, OkKolon; // sehim sınır payları (L/200, L/200, h/150)

        /// <summary>Farklı eğimli yüzeyler varsa denenen eğimler (%); hesap en elverişsiz olanla (Geo.HesapEgimYuzde) yapılır.</summary>
        public List<double> HesapEgimleri { get; } = new();

        public CatiHesap(CatiGirdi g)
        {
            if (g.HesapEgimi == null && (g.YuzeyEgimleri?.Count ?? 0) > 0)
            {
                // geometri değiştiyse artık var olmayan yüzeylerin kayıtları hesaba katılmaz
                List<Duzlem> duz;
                try { duz = Geometri.YuzeyKur(g).Duzlemler; } catch { duz = new(); }
                var egimler = g.YuzeyEgimleri.Where(y => duz.Any(d => d.Eksen.ToString() == y.Eksen && d.Isaret == y.Isaret && Math.Abs(d.C - y.C) < 1e-3)).Select(y => y.Egim).Append(g.EgimYuzde).Select(e => Math.Round(e, 2)).Distinct().OrderBy(e => e).ToList();
                if (egimler.Count > 1)
                {
                    // yük bileşenleri eğime bağlı (cos/sin, rüzgar katsayısı, kar şekil katsayısı): her eğim denenir, en büyük kullanım oranını veren alınır
                    double enKotu = double.MinValue, sec = g.EgimYuzde;
                    foreach (var e in egimler)
                    {
                        var k = g.Kopya(); k.HesapEgimi = e;
                        double o;
                        try { o = new CatiHesap(k).Tumu.Max(x => x.Oran); } catch { continue; }
                        if (o > enKotu + 1e-9) { enKotu = o; sec = e; }
                    }
                    g = g.Kopya(); g.HesapEgimi = sec;
                    HesapEgimleri.AddRange(egimler);
                }
            }
            G = g;
            Geo = new Geometri(g);
            Celik = Celik.Bul(g.Celik);
            DA = new KesitDayanim(Geo.AsikP, Celik);
            DM = new KesitDayanim(Geo.MertekP, Celik);
            DK = new KesitDayanim(Geo.KolonP, Celik);
            DC = new KesitDayanim(Geo.CaprazP, Celik);
            Yukler();
            AsikSur = AsikSureklilik();
            Asik = AsikHesap("Aşık (iç bölge A)", Geo.AsikAraligiEgik, CpA, "A");
            var cpAC = (Max: Agirlik(CpA.Max, CpC.Max), Min: Agirlik(CpA.Min, CpC.Min));
            AsikKenar = AsikHesap("Aşık (kenar açıklık, bölge C)", Geo.AsikAraligiEgik, cpAC, "A/C");
            AsikSacak = AsikHesap("Saçak / mahya aşığı (bölge B)", Geo.AsikAraligiEgik / 2, CpB, "B");
            Mertek = MertekHesap("Mertek (iç)", Geo.KritikGenislik, CpA, "A");
            MertekKenar = MertekHesap("Kenar mertek (bölge C)", Geo.KritikGenislik / 2, CpC, "C");
            KolonVeAyak();
            CerceveHesap();
        }

        /// <summary>
        /// Baca / delik çerçevesi: yan çerçeve (aşık profili) basit kiriş, kesilen aşık uçlarının yükü yayılı (yük genişliği = aşık açıklığının yarısı);
        /// boyunduruk (mertek profili) basit kiriş, kesilen merteklerin uç tepkileri tekil yük (her biri q·a·L/2).
        /// </summary>
        private void CerceveHesap()
        {
            Cerceve = null;
            if (Geo.Cerceveler.Count == 0) return;
            var r = Cerceve = new ElemanSonuc { Ad = "Delik (baca) çerçevesi" };            var yanA = Geo.YanCerceveler.Where(c => c.C.Tur == CubukTuru.Asik).OrderByDescending(c => c.Aciklik).FirstOrDefault();
            var yanM = Geo.YanCerceveler.Where(c => c.C.Tur == CubukTuru.Mertek).OrderByDescending(c => c.Aciklik).FirstOrDefault();
            var yan = yanA.C == null ? null : yanA.C with { Boy = yanA.Aciklik };
            var boy = yanM.C == null ? null : yanM.C with { Boy = yanM.Aciklik };
            double mYan = 0, mBoy = 0; string kY = "", kB = "";
            foreach (var k in Hesaplar.Kombinasyonlar.Where(x => x.E == 0))
            {
                double qn = Math.Abs(Alan(k, GKaplama + GAsikAlan, CpA).N);
                if (yan != null)
                {
                    double w = qn * Geo.AsikAciklik / 2 + k.G * Geo.AsikP.G * Hesaplar.Gr, L = yan.Boy, m = w * L * L / 8;
                    if (m > mYan) { mYan = m; kY = k.Ad; r.D["wYan"] = w; }
                }
                if (boy != null)
                {
                    double w = qn * Geo.AsikAciklik / 2 + k.G * Geo.MertekP.G * Hesaplar.Gr, L = boy.Boy, m = w * L * L / 8;
                    if (m > mBoy) { mBoy = m; kB = k.Ad; r.D["P"] = w; }
                }
            }
            r.D["n"] = Geo.DelikNesneleri.Count; r.D["pay"] = G.DelikPayi;
            if (yan != null)
            {
                r.D["Lyan"] = yan.Boy; r.D["Myan"] = mYan;
                r.Kontroller.Add(new Kontrol($"Yan çerçeve {Geo.AsikP.Ad} (L = {yan.Boy:0.00} m) M ≤ φMn", mYan, KesitDayanim.PhiB * DA.Mnx / 1e6, "kN·m", kY));
            }
            if (boy != null)
            {
                r.D["Lboy"] = boy.Boy; r.D["Mboy"] = mBoy;
                r.Kontroller.Add(new Kontrol($"Hacim yan çerçevesi {Geo.MertekP.Ad} (L = {boy.Boy:0.00} m, dikmeler arası) M ≤ φMn", mBoy, KesitDayanim.PhiB * DM.Mnx / 1e6, "kN·m", kB));
            }
        }

        // ------------------------------------------------------------------ yükler
        private void Yukler()
        {
            AlfaDerece = Geo.HAlfa * 180 / Math.PI;
            KarBolge = Math.Clamp(G.KarBolgesi, 1, 9);
            KarSatir = KarTablosu.Satir(G.Rakim);
            SkTablo = KarTablosu.Sk[KarSatir, KarBolge - 1];
            KarArtis = KarTablosu.Artis(G.Rakim);
            Sk = SkTablo * KarArtis;
            Mu1 = AlfaDerece <= 30 ? 0.8 : AlfaDerece < 60 ? 0.8 * (60 - AlfaDerece) / 30 : 0;
            Kar = Mu1 * Sk;
            CatiHareketliKn = G.CatiHareketli / Hesaplar.KgKn;
            KarBelirleyici = Kar >= CatiHareketliKn;
            SdYuk = Math.Max(Kar, CatiHareketliKn);

            Yukseklik = G.BinaYuksekligi + Geo.KolonMaksBoy + Geo.MertekP.H / 1000 + Geo.AsikP.H / 1000;
            RuzgarSatir = RuzgarTablosu.Satir(Yukseklik);
            if (G.RuzgarTS498) { Q = RuzgarTablosu.Satirlar[RuzgarSatir].Q; En = null; }
            else { En = EnRuzgar.Hesapla(Yukseklik, G.RuzgarHizi, G.AraziKategorisi); Q = En.Qp; }   // tepe hız basıncı qp(ze), ze = çatı en üst kotu
            Cf = Hesaplar.CpNet(AlfaDerece, 0);
            CpA = Hesaplar.CpNet(AlfaDerece, 1);
            CpB = Hesaplar.CpNet(AlfaDerece, 2);
            CpC = Hesaplar.CpNet(AlfaDerece, 3);
            if (Mafsalli)
            {
                if (En != null)
                {
                    // TS EN 1991-1-4: kapalı yapı çatısı cpe,10 zarfları (bölgeler A / B / C), net = cpe − cpi (cpi = +0,2 / −0,3)
                    var k = EnRuzgar.Kapali(AlfaDerece, Geo.Kirma);
                    CpeA = k.A; CpeB = k.B; CpeC = k.C; CpeTablo = k.Tablo;
                    CpA = EnRuzgar.Net(k.A); CpB = EnRuzgar.Net(k.B); CpC = EnRuzgar.Net(k.C); Cf = CpA;
                }
                else
                {
                    // döşemeye oturan kapalı çatı: TS 498 eğik çatılı kapalı yapı katsayıları (rüzgar yönü yüzeyi 1,2·sinα − 0,4; diğer yüzey −0,4)
                    var kapali = (Max: Math.Max(1.2 * Geo.HSin - 0.4, 0), Min: -0.4);
                    Cf = CpA = CpB = CpC = kapali;
                }
            }

            GKaplama = G.KaplamaToplami / Hesaplar.KgKn;
            GAsikAlan = Geo.AsikP.G * Hesaplar.Gr / Geo.AsikAraligiEgik;
            GMertekAlan = Geo.MertekP.G * Hesaplar.Gr / Geo.KritikGenislik;
        }

        /// <summary>Kenar açıklığı için bölge C şeridi (b/10) ile bölge A'nın açıklık boyunca ağırlıklı ortalaması.</summary>
        private double Agirlik(double a, double c)
        {
            double L = Geo.AsikAciklik, serit = Math.Min(Math.Min(Geo.X1 - Geo.X0, Geo.Y1 - Geo.Y0) / 10, L);
            return (c * serit + a * (L - serit)) / L;
        }

        /// <summary>Eğik yüzeyde birim alan yükünün yüzeye dik (n) ve eğim boyunca (t) bileşenleri, kN/m².</summary>
        private (double N, double T) Alan(Kombinasyon k, double gYuzey, (double Max, double Min) cp)
        {
            double c = Geo.HCos, s = Geo.HSin;
            double dusey = k.G * gYuzey + k.S * SdYuk * c;     // kar yatay izdüşümde → yüzeyde ×cos α
            double w = k.W * Q * (k.WEmme ? cp.Min : cp.Max);
            return (dusey * c + w, dusey * s);
        }

        // ------------------------------------------------------------------ aşık
        /// <summary>
        /// Sürekli kiriş (birim yayılı yük w = 1, EI = 1; uçlar konsol olabilir): en büyük |M|, |V|, mesnet tepkisi,
        /// iç mesnet tepkisinin yük alanına oranı (tepki büyütmesi) ve en büyük sehim. x: düğüm konumları (artan), mesnet: v = 0 olan düğümler.
        /// </summary>
        public static (double M, double V, double R, double RKat, double D) SurekliKiris(double[] x, bool[] mesnet, double[] tepki = null)
        {
            int n = x.Length, dof = 2 * n;
            var K = new double[dof, dof]; var F = new double[dof];
            for (int e = 0; e < n - 1; e++)
            {
                double l = x[e + 1] - x[e], l2 = l * l, l3 = l2 * l;
                double[,] k = { { 12 / l3, 6 / l2, -12 / l3, 6 / l2 }, { 6 / l2, 4 / l, -6 / l2, 2 / l }, { -12 / l3, -6 / l2, 12 / l3, -6 / l2 }, { 6 / l2, 2 / l, -6 / l2, 4 / l } };
                double[] f = { l / 2, l2 / 12, l / 2, -l2 / 12 };
                for (int i = 0; i < 4; i++) { F[2 * e + i] += f[i]; for (int j = 0; j < 4; j++) K[2 * e + i, 2 * e + j] += k[i, j]; }
            }
            var sb = Enumerable.Range(0, dof).Where(i => !(i % 2 == 0 && mesnet[i / 2])).ToArray();
            int m = sb.Length;
            var A = new double[m, m + 1];
            for (int i = 0; i < m; i++) { for (int j = 0; j < m; j++) A[i, j] = K[sb[i], sb[j]]; A[i, m] = F[sb[i]]; }
            for (int c = 0; c < m; c++)
            {
                int pv = c; for (int i = c + 1; i < m; i++) if (Math.Abs(A[i, c]) > Math.Abs(A[pv, c])) pv = i;
                if (Math.Abs(A[pv, c]) < 1e-14) throw new InvalidOperationException("Aşık sürekli kiriş modeli kararsız.");
                if (pv != c) for (int j = c; j <= m; j++) (A[c, j], A[pv, j]) = (A[pv, j], A[c, j]);
                for (int i = 0; i < m; i++)
                {
                    if (i == c || A[i, c] == 0) continue;
                    double t = A[i, c] / A[c, c];
                    for (int j = c; j <= m; j++) A[i, j] -= t * A[c, j];
                }
            }
            var d = new double[dof];
            for (int i = 0; i < m; i++) d[sb[i]] = A[i, m] / A[i, i];
            double mMax = 0, vMax = 0, dMax = 0, rMax = 0, kat = 0;
            for (int i = 0; i < n; i++)
            {
                if (!mesnet[i]) continue;
                double ri = -F[2 * i]; for (int j = 0; j < dof; j++) ri += K[2 * i, j] * d[j];
                rMax = Math.Max(rMax, Math.Abs(ri));
                if (tepki != null) tepki[i] = Math.Abs(ri);
                // iç mesnet (iki yanı da mesnetli açıklık) tepki büyütmesi: R / ortalama bitişik açıklık
                // (eşit açıklıklı kirişte iki açıklık 1,25, üç açıklık 1,10); iç mertek yüklerine uygulanır
                if (i > 0 && i < n - 1 && mesnet[i - 1] && mesnet[i + 1])
                    kat = Math.Max(kat, Math.Abs(ri) / ((x[i + 1] - x[i - 1]) / 2));
            }
            for (int e = 0; e < n - 1; e++)
            {
                double l = x[e + 1] - x[e], l2 = l * l, l3 = l2 * l;
                double v1 = d[2 * e], t1 = d[2 * e + 1], v2 = d[2 * e + 2], t2 = d[2 * e + 3];
                for (int s = 0; s <= 20; s++)
                {
                    double z = l * s / 20, z2 = z * z, z3 = z2 * z;
                    double defl = v1 * (1 - 3 * z2 / l2 + 2 * z3 / l3) + t1 * (z - 2 * z2 / l + z3 / l2) + v2 * (3 * z2 / l2 - 2 * z3 / l3) + t2 * (-z2 / l + z3 / l2) + z2 * (l - z) * (l - z) / 24;
                    double egr = v1 * (-6 / l2 + 12 * z / l3) + t1 * (-4 / l + 6 * z / l2) + v2 * (6 / l2 - 12 * z / l3) + t2 * (-2 / l + 6 * z / l2) + (l2 - 6 * l * z + 6 * z2) / 12;
                    double kes = v1 * 12 / l3 + t1 * 6 / l2 - v2 * 12 / l3 + t2 * 6 / l2 + (-6 * l + 12 * z) / 12;
                    dMax = Math.Max(dMax, Math.Abs(defl)); mMax = Math.Max(mMax, Math.Abs(egr)); vMax = Math.Max(vMax, Math.Abs(kes));
                }
            }
            return (mMax, vMax, rMax, Math.Max(kat, 1), dMax);
        }

        /// <summary>
        /// Sürekli kiriş, düğümlerde tekil yük P (kN) + tüm boyda yayılı q (kN/m), EI = 1 kN·m²; uçlar konsol olabilir.
        /// En büyük |M| (kN·m), |V| (kN), düğüm mesnet tepkileri (kN, yük yönüne karşı pozitif) ve en büyük sehim (EI = 1 için m).
        /// </summary>
        public static (double M, double V, double[] R, double D) SurekliKirisTekil(double[] x, bool[] mesnet, double[] P, double q)
        {
            int n = x.Length, dof = 2 * n;
            var K = new double[dof, dof]; var F = new double[dof];
            for (int i = 0; i < n; i++) F[2 * i] += P[i];
            for (int e = 0; e < n - 1; e++)
            {
                double l = x[e + 1] - x[e], l2 = l * l, l3 = l2 * l;
                double[,] k = { { 12 / l3, 6 / l2, -12 / l3, 6 / l2 }, { 6 / l2, 4 / l, -6 / l2, 2 / l }, { -12 / l3, -6 / l2, 12 / l3, -6 / l2 }, { 6 / l2, 2 / l, -6 / l2, 4 / l } };
                double[] f = { q * l / 2, q * l2 / 12, q * l / 2, -q * l2 / 12 };
                for (int i = 0; i < 4; i++) { F[2 * e + i] += f[i]; for (int j = 0; j < 4; j++) K[2 * e + i, 2 * e + j] += k[i, j]; }
            }
            var sb = Enumerable.Range(0, dof).Where(i => !(i % 2 == 0 && mesnet[i / 2])).ToArray();
            int m = sb.Length;
            var A = new double[m, m + 1];
            for (int i = 0; i < m; i++) { for (int j = 0; j < m; j++) A[i, j] = K[sb[i], sb[j]]; A[i, m] = F[sb[i]]; }
            for (int c = 0; c < m; c++)
            {
                int pv = c; for (int i = c + 1; i < m; i++) if (Math.Abs(A[i, c]) > Math.Abs(A[pv, c])) pv = i;
                if (Math.Abs(A[pv, c]) < 1e-14) throw new InvalidOperationException("Mertek sürekli kiriş modeli kararsız.");
                if (pv != c) for (int j = c; j <= m; j++) (A[c, j], A[pv, j]) = (A[pv, j], A[c, j]);
                for (int i = 0; i < m; i++)
                {
                    if (i == c || A[i, c] == 0) continue;
                    double t = A[i, c] / A[c, c];
                    for (int j = c; j <= m; j++) A[i, j] -= t * A[c, j];
                }
            }
            var d = new double[dof];
            for (int i = 0; i < m; i++) d[sb[i]] = A[i, m] / A[i, i];
            var R = new double[n];
            for (int i = 0; i < n; i++)
            {
                if (!mesnet[i]) continue;
                double ri = -F[2 * i]; for (int j = 0; j < dof; j++) ri += K[2 * i, j] * d[j];
                R[i] = -ri;
            }
            double mMax = 0, vMax = 0, dMax = 0;
            for (int e = 0; e < n - 1; e++)
            {
                double l = x[e + 1] - x[e], l2 = l * l, l3 = l2 * l;
                double v1 = d[2 * e], t1 = d[2 * e + 1], v2 = d[2 * e + 2], t2 = d[2 * e + 3];
                for (int s = 0; s <= 10; s++)
                {
                    double z = l * s / 10, z2 = z * z, z3 = z2 * z;
                    double defl = v1 * (1 - 3 * z2 / l2 + 2 * z3 / l3) + t1 * (z - 2 * z2 / l + z3 / l2) + v2 * (3 * z2 / l2 - 2 * z3 / l3) + t2 * (-z2 / l + z3 / l2) + q * z2 * (l - z) * (l - z) / 24;
                    double egr = v1 * (-6 / l2 + 12 * z / l3) + t1 * (-4 / l + 6 * z / l2) + v2 * (6 / l2 - 12 * z / l3) + t2 * (-2 / l + 6 * z / l2) + q * (l2 - 6 * l * z + 6 * z2) / 12;
                    double kes = v1 * 12 / l3 + t1 * 6 / l2 - v2 * 12 / l3 + t2 * 6 / l2 + q * (-6 * l + 12 * z) / 12;
                    dMax = Math.Max(dMax, Math.Abs(defl)); mMax = Math.Max(mMax, Math.Abs(egr)); vMax = Math.Max(vMax, Math.Abs(kes));
                }
            }
            return (mMax, vMax, R, dMax);
        }

        /// <summary>
        /// Aşıklar stok boyunda uç uca eklenerek (tam dayanımlı küt kaynak) yapılır: her aşık hattı, kestiği mertek / kırım / dere
        /// elemanlarında mesnetli sürekli kiriş olarak çözülür; tüm hatların zarfı alınır. Hat bulunamazsa basit kiriş (L = aşık açıklığı).
        /// </summary>
        private (double M, double V, double R, double RKat, double D, int NMin, int NMax, int Sayi, bool Surekli) AsikSureklilik()
        {
            double mM = 0, vM = 0, rM = 0, kM = 1, dM = 0, kKritik = 1; int nMin = int.MaxValue, nMax = 0, say = 0, kritikSay = 0;
            foreach (var a in Geo.Asiklar)
            {
                double dx = a.X2 - a.X1, dy = a.Y2 - a.Y1, L = Math.Sqrt(dx * dx + dy * dy);
                if (L < 0.20) continue;
                var ms = new List<(double S, bool Mertek)>();
                double sKritik = double.NaN;   // bu hat hesaba esas merteği kesiyorsa o mesnedin konumu
                foreach (var m in Geo.Mertekler.Concat(Geo.Cerceveler))   // delik çerçeveleri de kesik aşığa mesnet
                {
                    double ex = m.X2 - m.X1, ey = m.Y2 - m.Y1, den = dx * ey - dy * ex;
                    if (Math.Abs(den) < 1e-9) continue;
                    double qx = m.X1 - a.X1, qy = m.Y1 - a.Y1;
                    double t = (qx * ey - qy * ex) / den, u = (qx * dy - qy * dx) / den;
                    if (t < -0.15 / L || t > 1 + 0.15 / L || u < -0.02 || u > 1.02) continue;   // uçtan ≤ 15 cm dışarıdaki kenar merteği de mesnettir (aşık uç payı)
                    ms.Add((Math.Clamp(t, 0, 1) * L, m.Tur == CubukTuru.Mertek));
                    if (ReferenceEquals(m, Geo.KritikMertek)) sKritik = Math.Clamp(t, 0, 1) * L;
                }
                ms.Sort();
                // ≤ 30 cm yakın mesnetler (aynı düğümdeki mertek + kırım ucu gibi) tek mesnet
                var mes = new List<double>(); var mer = new List<bool>();
                foreach (var (s, mt) in ms)
                    if (mes.Count == 0 || s - mes[^1] > 0.30) { mes.Add(s); mer.Add(mt); }
                    else mer[^1] |= mt;
                if (mes.Count < 2) continue;
                var x = new List<double>(); var b = new List<bool>();
                int ilk = mes[0] > 0.01 ? 1 : 0;
                if (mes[0] > 0.01) { x.Add(0); b.Add(false); }
                foreach (var s in mes) { x.Add(s); b.Add(true); }
                if (L - mes[^1] > 0.01) { x.Add(L); b.Add(false); }
                var tp = new double[x.Count];
                var r = SurekliKiris(x.ToArray(), b.ToArray(), tp);
                mM = Math.Max(mM, r.M); vM = Math.Max(vM, r.V); rM = Math.Max(rM, r.R); dM = Math.Max(dM, r.D);
                // iç merteğe gelen aşık yükü büyütmesi: mertek üzerindeki en büyük aşık tepkisi / basit kiriş tepkisi (mertek yük genişliği)
                for (int i = 0; i < mes.Count; i++) if (mer[i]) kM = Math.Max(kM, tp[ilk + i] / Geo.KritikGenislik);
                // hesaba esas merteğe gelen aşık tepkisi büyütmesi (yalnız o merteği kesen hatlardan)
                if (!double.IsNaN(sKritik))
                {
                    int j = mes.FindIndex(v => Math.Abs(v - sKritik) <= 0.30 + 1e-9);
                    if (j >= 0) { kKritik = Math.Max(kKritik, tp[ilk + j] / Geo.KritikGenislik); kritikSay++; }
                }
                nMin = Math.Min(nMin, mes.Count - 1); nMax = Math.Max(nMax, mes.Count - 1); say++;
            }
            if (say == 0)
            {
                double L = Geo.AsikAciklik;
                return (L * L / 8, L / 2, L, 1, 5 * Math.Pow(L, 4) / 384, 1, 1, 0, false);
            }
            RKatTum = kM; RKatKritik = kKritik; RKatHat = kritikSay;
            return (mM, vM, rM, kritikSay > 0 ? kKritik : kM, dM, nMin, nMax, say, true);
        }

        private ElemanSonuc AsikHesap(string ad, double genislik, (double Max, double Min) cp, string bolge)
        {
            var r = new ElemanSonuc { Ad = ad };
            var p = Geo.AsikP; var d = DA;
            double L = Geo.AsikAciklik, e = 0;
            double gOz = p.G * Hesaplar.Gr;                 // kN/m
            r.D["b"] = genislik; r.D["L"] = L; r.D["e"] = e; r.D["gOz"] = gOz; r.D["cpMax"] = cp.Max; r.D["cpMin"] = cp.Min;
            r.Durum = bolge;
            double mxMax = 0, myMax = 0, vMax = 0; string kM = "", kV = "";
            double best = -1;
            foreach (var k in Hesaplar.Kombinasyonlar.Where(x => x.E == 0))
            {
                var (n, t) = Alan(k, GKaplama, cp);
                double wn = n * genislik + k.G * gOz * Geo.HCos, wt = t * genislik + k.G * gOz * Geo.HSin;
                // aşık uç uca eklenmiş sürekli kiriş: katsayılar gerçek mesnet konumlarıyla bulunan zarf (AsikSur)
                double mx = Math.Abs(wn) * AsikSur.M, my = Math.Abs(wt) * AsikSur.M;
                double v = Math.Abs(wn) * AsikSur.V;
                r.D["R"] = Math.Max(r.D.GetValueOrDefault("R"), Math.Abs(wn) * AsikSur.R);
                double oran = mx * 1e6 / (KesitDayanim.PhiB * d.Mnx) + my * 1e6 / (KesitDayanim.PhiB * d.Mny);
                if (oran > best) { best = oran; mxMax = mx; myMax = my; kM = k.Ad; r.D["wn"] = wn; r.D["wt"] = wt; }
                if (v > vMax) { vMax = v; kV = k.Ad; }
            }
            r.D["Mx"] = mxMax; r.D["My"] = myMax; r.D["V"] = vMax;
            r.D["cM"] = AsikSur.M; r.D["cV"] = AsikSur.V; r.D["cR"] = AsikSur.R; r.D["cD"] = AsikSur.D;
            r.D["phiMnx"] = KesitDayanim.PhiB * d.Mnx / 1e6; r.D["phiMny"] = KesitDayanim.PhiB * d.Mny / 1e6; r.D["phiVn"] = KesitDayanim.PhiV * d.Vnx / 1e3;
            r.Kontroller.Add(new Kontrol("Eğilme etkileşimi Mx/φMnx + My/φMny", best, 1.0, "", kM));
            r.Kontroller.Add(new Kontrol("Kesme V ≤ φVn", vMax, KesitDayanim.PhiV * d.Vnx / 1e3, "kN", kV));
            // Sehim (servis): yüzeye dik
            double wServ = 0; string kS = "";
            foreach (var k in Hesaplar.Servis)
            {
                var (n, _) = Alan(k, GKaplama, cp);
                double wn = Math.Abs(n * genislik + gOz * Geo.HCos);
                if (wn > wServ) { wServ = wn; kS = k.Ad; }
            }
            double f = AsikSur.D * wServ * 1e12 / (Celik.E * p.Ix);     // δ = cD·w/EI (m) → mm
            r.D["wS"] = wServ; r.D["f"] = f;
            r.Kontroller.Add(new Kontrol("Sehim δ ≤ L/200", f, L * 1000 / 200, "mm", kS));
            return r;
        }

        // ------------------------------------------------------------------ mertek (aşık mesnet tepkileri → tekil yükler)
        /// <summary>Mertek ekseni boyunca (eğik, m) aşık konumları, aşık yük genişlikleri, kolon konumları ve yüz sonu.</summary>
        private (double[] As, double[] Bw, double[] Ks, double Son) MertekModeli()
        {
            double c = Geo.HCos;
            double son = Geo.KritikBoy;
            var a = Geo.KritikAsik;
            var bw = new double[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                double sol = i == 0 ? a[0] : (a[i] - a[i - 1]) / 2;
                double sag = i == a.Length - 1 ? son - a[i] : (a[i + 1] - a[i]) / 2;
                bw[i] = sol + sag;
            }
            var ks = Geo.KritikMesnet;
            return (a, bw, ks, son);
        }

        /// <summary>
        /// Bir yük durumunda aşıkların merteğe aktardığı tekil yükler (yüzeye dik n, eğim boyunca t; kN) ve mertek öz ağırlığı (kN/m).
        /// tur: G, S, W+, W-, A (birim dik basınç → yük alanı). trib: merteğin aşık doğrultusundaki yük genişliği (m).
        /// </summary>
        private (double[] N, double[] T, double Qn, double Qt) MertekYuku(string tur, double trib, (double Max, double Min) cp)
        {
            var (a, bw, _, _) = MertekModeli();
            double c = Geo.HCos, s = Geo.HSin;
            var n = new double[a.Length]; var t = new double[a.Length];
            double gAsik = Geo.AsikP.G * Hesaplar.Gr, gMer = Geo.MertekP.G * Hesaplar.Gr;
            for (int i = 0; i < a.Length; i++)
            {
                // bu aşığın bu merteğe aktardığı çatı yüzeyi alanı; iç mertekte sürekli aşığın iç mesnet tepkisi büyütmesi (≥ 1)
                double kat = trib >= Geo.KritikGenislik - 1e-9 ? AsikSur.RKat : 1;
                double alan = bw[i] * trib * kat;
                (n[i], t[i]) = tur switch
                {
                    "G" => ((GKaplama * alan + gAsik * trib * kat) * c, (GKaplama * alan + gAsik * trib * kat) * s),
                    "S" => (SdYuk * c * alan * c, SdYuk * c * alan * s),
                    "W+" => (Q * cp.Max * alan, 0),
                    "W-" => (Q * cp.Min * alan, 0),
                    _ => (alan, 0),
                };
            }
            return tur == "G" ? (n, t, gMer * c, gMer * s) : (n, t, 0, 0);
        }

        /// <summary>Kolonlar arasında basit mesnetli mertek + uç konsollar: en büyük moment, kesme, eksenel kuvvet ve kolon tepkileri.</summary>
        private (double M, double V, double Nx, double[] Rn, double[] Rt) MertekAnaliz(double[] pn, double[] pt, double qn, double qt)
        {
            var (a, _, ks, son) = MertekModeli();
            var rn = new double[ks.Length]; var rt = new double[ks.Length];
            var atandi = new bool[a.Length];
            double mMax = 0, vMax = 0, nMax = 0;
            for (int i = 0; i < a.Length; i++)
                for (int j = 0; j < ks.Length; j++)
                    if (Math.Abs(a[i] - ks[j]) < 1e-6) { rn[j] += pn[i]; rt[j] += pt[i]; atandi[i] = true; }
            for (int j = 0; j + 1 < ks.Length; j++)
            {
                double x0 = ks[j], x1 = ks[j + 1], L = x1 - x0;
                double ra = qn * L / 2, rb = qn * L / 2, ta = qt * L / 2, tb = qt * L / 2, nAc = qt * L;
                var ic = new List<(double X, double P)>();
                for (int i = 0; i < a.Length; i++)
                {
                    if (atandi[i] || a[i] <= x0 || a[i] >= x1) continue;
                    double u = (a[i] - x0) / L;
                    ra += pn[i] * (1 - u); rb += pn[i] * u; ta += pt[i] * (1 - u); tb += pt[i] * u; nAc += pt[i];
                    ic.Add((a[i], pn[i]));
                }
                rn[j] += ra; rn[j + 1] += rb; rt[j] += ta; rt[j + 1] += tb;
                vMax = Math.Max(vMax, Math.Max(Math.Abs(ra), Math.Abs(rb)));
                nMax = Math.Max(nMax, Math.Abs(nAc));
                foreach (var x in ic.Select(q => q.X).Append(x0 + L / 2))
                {
                    double m = ra * (x - x0) - qn * (x - x0) * (x - x0) / 2 - ic.Where(q => q.X < x - 1e-9).Sum(q => q.P * (x - q.X));
                    mMax = Math.Max(mMax, Math.Abs(m));
                }
            }
            void Konsol(double kolon, IEnumerable<int> yukler, double e, int ki)
            {
                double m = qn * e * e / 2, v = qn * e, tt = qt * e;
                foreach (var i in yukler) { m += pn[i] * Math.Abs(kolon - a[i]); v += pn[i]; tt += pt[i]; }
                rn[ki] += v; rt[ki] += tt;
                mMax = Math.Max(mMax, Math.Abs(m)); vMax = Math.Max(vMax, Math.Abs(v)); nMax = Math.Max(nMax, Math.Abs(tt));
            }
            Konsol(ks[0], Enumerable.Range(0, a.Length).Where(i => !atandi[i] && a[i] < ks[0]), ks[0], 0);
            var sondakiler = Enumerable.Range(0, a.Length).Where(i => !atandi[i] && a[i] > ks[^1]).ToList();
            Konsol(ks[^1], sondakiler, son - ks[^1], ks.Length - 1);
            // eğilme, kesme ve dikme tepkileri: mertek dikmeler üzerinde sürekli kiriş (tek parça; stok boyu ekleri tam dayanımlı küt kaynak);
            // eksenel kuvvet ve tepkilerin eğim boyunca bileşeni yukarıdaki açıklık bazlı dağılımdan
            var sur = MertekSurekli(pn, qn);
            return (sur.M, sur.V, nMax, sur.Rn, rt);
        }

        /// <summary>Mertek sürekli kiriş modeli: düğümler mertek uçları, aşık ve dikme konumları; dikmeler mesnet.</summary>
        private (double M, double V, double[] Rn, double D) MertekSurekli(double[] pn, double qn)
        {
            var (a, _, ks, son) = MertekModeli();
            var xs = new List<double> { 0, son }; xs.AddRange(ks); xs.AddRange(a);
            var x = xs.Select(v => Math.Round(Math.Clamp(v, 0, son), 6)).Distinct().OrderBy(v => v).ToList();
            var P = new double[x.Count]; var mes = new bool[x.Count];
            int Bul(double v) { int b = 0; for (int i = 1; i < x.Count; i++) if (Math.Abs(x[i] - v) < Math.Abs(x[b] - v)) b = i; return b; }
            for (int i = 0; i < a.Length; i++) P[Bul(a[i])] += pn[i];
            foreach (var k in ks) mes[Bul(k)] = true;
            var r = SurekliKirisTekil(x.ToArray(), mes, P, qn);
            var rn = ks.Select(k => r.R[Bul(k)]).ToArray();
            return (r.M, r.V, rn, r.D);
        }


        private ElemanSonuc MertekHesap(string ad, double genislik, (double Max, double Min) cp, string bolge)
        {
            var r = new ElemanSonuc { Ad = ad, Durum = bolge };
            var p = Geo.MertekP; var d = DM;
            var (aS, _, ks, _) = MertekModeli();
            double L = ks.Zip(ks.Skip(1), (x, y) => y - x).DefaultIfEmpty(0).Max(), e = ks[0];
            double gOz = p.G * Hesaplar.Gr;
            r.D["b"] = genislik; r.D["L"] = L; r.D["e"] = e; r.D["gOz"] = gOz; r.D["cpMax"] = cp.Max; r.D["cpMin"] = cp.Min; r.D["nAsik"] = aS.Length;
            var bas = d.Basinc(L * 1000, Geo.AsikAraligiEgik * 1000);
            double pc = KesitDayanim.PhiC * bas.Pn / 1e3, pt = KesitDayanim.PhiT * d.Cekme / 1e3;
            r.D["phiPn"] = pc; r.D["KLr"] = bas.KLr; r.D["Fcr"] = bas.Fcr; r.D["Q"] = bas.Q;
            double mcx = KesitDayanim.PhiB * d.Mnx / 1e6;
            r.D["phiMnx"] = mcx; r.D["phiVn"] = KesitDayanim.PhiV * d.Vnx / 1e3;
            var dG = MertekYuku("G", genislik, cp); var dS = MertekYuku("S", genislik, cp);
            var dWp = MertekYuku("W+", genislik, cp); var dWm = MertekYuku("W-", genislik, cp);
            static double[] Bir(double[] g, double[] s, double[] w, double kg, double ks_, double kw) => g.Select((x, i) => kg * x + ks_ * s[i] + kw * w[i]).ToArray();
            double best = -1, vMax = 0; string kM = "", kV = "";
            foreach (var k in Hesaplar.Kombinasyonlar.Where(x => x.E == 0))
            {
                var w = k.WEmme ? dWm : dWp;
                var pnK = Bir(dG.N, dS.N, w.N, k.G, k.S, k.W); var ptK = Bir(dG.T, dS.T, w.T, k.G, k.S, k.W);
                var (m, v, nEks, _, _) = MertekAnaliz(pnK, ptK, k.G * dG.Qn, k.G * dG.Qt);
                bool basinc = ptK.Sum() + k.G * dG.Qt >= 0;
                double pr = nEks / (basinc ? pc : pt);
                double oran = pr >= 0.2 ? pr + 8.0 / 9 * m / mcx : pr / 2 + m / mcx;
                if (oran > best) { best = oran; kM = k.Ad; r.D["M"] = m; r.D["N"] = basinc ? nEks : -nEks; r.D["Pmax"] = pnK.Max(Math.Abs); }
                if (v > vMax) { vMax = v; kV = k.Ad; }
            }
            r.D["V"] = vMax;
            r.Kontroller.Add(new Kontrol("Eksenel + eğilme etkileşimi (ÇYTHYE 11.1)", best, 1.0, "", kM));
            r.Kontroller.Add(new Kontrol("Kesme V ≤ φVn", vMax, KesitDayanim.PhiV * d.Vnx / 1e3, "kN", kV));
            // sehim: servis yükünün açıklık momentine eşdeğer yayılı yükü ile
            // sehim: servis yükünde sürekli kirişin en büyük düşey yerdeğiştirmesi
            double dServ = 0, wServ = 0; string kS = "";
            foreach (var k in Hesaplar.Servis)
            {
                var w = k.WEmme ? dWm : dWp;
                var pnK = Bir(dG.N, dS.N, w.N, k.G, k.S, k.W);
                var sur = MertekSurekli(pnK, dG.Qn);
                if (sur.D > dServ) { dServ = sur.D; wServ = 8 * sur.M / Math.Max(L * L, 1e-9); kS = k.Ad; }
            }
            double f = dServ * 1e12 / (Celik.E * p.Ix);     // EI = 1 kN·m² çözümünden mm
            r.D["wS"] = wServ; r.D["f"] = f;
            r.Kontroller.Add(new Kontrol("Sehim δ ≤ L/200", f, L * 1000 / 200, "mm", kS));

            // kolonlara aktarılan en büyük düşey tepki ve yatay bileşeni (yük durumu bazında)
            (double V, double H) Tepki((double[] N, double[] T, double Qn, double Qt) y)
            {
                var (_, _, _, rn, rt) = MertekAnaliz(y.N, y.T, y.Qn, y.Qt);
                double c = Geo.HCos, s = Geo.HSin, v = 0, hh = 0;
                for (int i = 0; i < rn.Length; i++)
                {
                    bool mahya = Geo.KritikUstMahya && i == rn.Length - 1;   // mahya kolonu iki yüzden yük alır, yatay bileşenler dengelenir
                    double rv = (rn[i] * c + rt[i] * s) * (mahya ? 2 : 1), rh = mahya ? 0 : Math.Abs(rn[i] * s - rt[i] * c);
                    if (Math.Abs(rv) > Math.Abs(v)) { v = rv; hh = rh; }
                }
                return (v, hh);
            }
            var tg = Tepki(dG); var ts = Tepki(dS); var twp = Tepki(dWp); var twm = Tepki(dWm); var ta = Tepki(MertekYuku("A", genislik, cp));
            r.D["RG"] = tg.V; r.D["RS"] = ts.V; r.D["RWp"] = twp.V; r.D["RWm"] = twm.V; r.D["HWp"] = twp.H; r.D["HWm"] = twm.H; r.D["Ayuk"] = ta.V / Geo.HCos;
            return r;
        }

        // ------------------------------------------------------------------ kolon ve kolon ayağı
        public double KolonAlan, KolonH, KolonGk, KolonSk, KolonWv, KolonWh, KolonWhEmme, KolonWkendi, KolonMw, KolonMwEmme;
        public List<(Kombinasyon K, double N, double V, double M)> KolonKuvvetleri { get; } = new();

        /// <summary>Mertekler saçakta döşemeye oturuyorsa çatı üçgen (mertek + dikme) çalışır: dikmeler iki ucu mafsallı, yatay yük merteklerle saçak mesnetine iner.</summary>
        public bool Mafsalli => Geo.Kirma || Geo.Z0 <= 0.151;

        private void KolonVeAyak()
        {
            var p = Geo.KolonP; var d = DK;
            var r = Kolon = new ElemanSonuc { Ad = "Kolon" };
            // Kolon yükleri = mertek mesnet tepkileri (iç ve kenar mertekten büyük olanı); mertek sürekli kiriş çözüldüğünden
            // iç mesnet tepki artışı doğrudan tepkide yer alır (ayrıca büyütme yok).
            const double sureklilik = 1.0;
            double Bm(string k) => Math.Max(Mertek.D[k], MertekKenar.D[k]);
            KolonH = Geo.KolonMaksBoy;
            double h = KolonH;
            double aYuzey = Bm("Ayuk") * sureklilik;               // kolona yük aktaran çatı yüzeyi alanı (m²)
            KolonAlan = aYuzey * Geo.HCos;                          // yatay izdüşüm
            KolonGk = Bm("RG") * sureklilik + p.G * Hesaplar.Gr * h;
            KolonSk = Bm("RS") * sureklilik;
            KolonWv = Bm("RWp") * sureklilik;
            double wvEmme = Math.Min(Mertek.D["RWm"], MertekKenar.D["RWm"]) * sureklilik;
            KolonWh = Bm("HWp") * sureklilik + Q * aYuzey * Surtunme;
            KolonWhEmme = Bm("HWm") * sureklilik + Q * aYuzey * Surtunme;
            KolonWkendi = Mafsalli ? 0 : KolonCf * Q * p.H / 1000 * h;   // açık sistemde kolonun kendisine gelen rüzgar (kN)
            KolonMw = KolonWh * h + KolonWkendi * h / 2;
            KolonMwEmme = KolonWhEmme * h + KolonWkendi * h / 2;
            CaprazKuvvetleri();
            r.D["A"] = KolonAlan; r.D["h"] = h; r.D["Gk"] = KolonGk; r.D["Sk"] = KolonSk; r.D["Wv"] = KolonWv; r.D["WvEmme"] = wvEmme;
            r.D["Wh"] = KolonWh; r.D["WhEmme"] = KolonWhEmme; r.D["Wkendi"] = KolonWkendi; r.D["Mw"] = KolonMw; r.D["MwEmme"] = KolonMwEmme;

            double kl = (Tutulu ? 1.0 : 2.1) * h * 1000;           // mafsallı / çaprazla tutulu dikme K = 1,0; konsol kolon K = 2,1
            var bas = d.Basinc(kl, kl);
            double pc = KesitDayanim.PhiC * bas.Pn / 1e3, pt = KesitDayanim.PhiT * d.Cekme / 1e3;
            double mc = KesitDayanim.PhiB * Math.Min(d.Mnx, d.Mny) / 1e6; // en zayıf eksen (rüzgar iki yönden)
            double iMin = Math.Min(p.Ix, p.Iy);
            double pe = Math.PI * Math.PI * Celik.E * iMin / (kl * kl) / 1e3;
            r.D["phiPn"] = pc; r.D["phiTn"] = pt; r.D["phiMn"] = mc; r.D["KLr"] = bas.KLr; r.D["Fcr"] = bas.Fcr; r.D["Q"] = bas.Q; r.D["Pe"] = pe;
            r.D["phiVn"] = KesitDayanim.PhiV * Math.Min(d.Vnx, d.Vny) / 1e3;

            double best = -1, vMax = 0; string kB = "", kV = "";
            foreach (var k in Hesaplar.Kombinasyonlar)
            {
                double n = k.G * KolonGk + k.S * KolonSk + k.W * (k.WEmme ? wvEmme : KolonWv);
                double v = k.W * (k.WEmme ? KolonWhEmme : KolonWh) + k.W * KolonWkendi;
                if (CaprazTutulu) { n += k.W * CaprazFv * (n < 0 ? -1 : 1); v = Math.Max(v, k.W * CaprazV); }   // çapraz düşey bileşeni ve göz kesmesi dikme ayağına
                double m = Tutulu ? k.W * KolonWkendi * h / 8 : k.W * (k.WEmme ? KolonMwEmme : KolonMw);
                double b1 = n > 0 ? 1 / Math.Max(1 - n / pe, 0.05) : 1;     // ikinci mertebe (Cm = 1)
                double mr = m * b1;
                KolonKuvvetleri.Add((k, n, v, Tutulu ? 0 : mr));
                double pr = n >= 0 ? n / pc : -n / pt;
                double oran = pr >= 0.2 ? pr + 8.0 / 9 * mr / mc : pr / 2 + mr / mc;
                if (oran > best) { best = oran; kB = k.Ad; r.D["N"] = n; r.D["M"] = m; r.D["B1"] = b1; r.D["Mr"] = mr; }
                if (v > vMax) { vMax = v; kV = k.Ad; }
            }
            r.D["V"] = vMax;
            r.Kontroller.Add(new Kontrol("Narinlik KL/r ≤ 200", bas.KLr, 200, "", "—"));
            r.Kontroller.Add(new Kontrol("Eksenel + eğilme etkileşimi (ÇYTHYE 11.1)", best, 1.0, "", kB));
            r.Kontroller.Add(new Kontrol("Kesme V ≤ φVn", vMax, r.D["phiVn"], "kN", kV));
            // Tepe yatay yerdeğiştirmesi (servis rüzgarı): konsol
            double ei = Celik.E * iMin; // N·mm²
            double hh = h * 1000;
            double qk = KolonWkendi / h;  // kN/m = N/mm
            double delta = Math.Max(KolonWh, KolonWhEmme) * 1e3 * hh * hh * hh / (3 * ei) + qk * Math.Pow(hh, 4) / (8 * ei);
            r.D["delta"] = delta;
            if (!Tutulu) r.Kontroller.Add(new Kontrol("Tepe yerdeğiştirmesi δ ≤ h/150", delta, hh / 150, "mm", "S2/S3"));
            CaprazHesap();
            KirimHesap();

            AyakHesap();
        }

        /// <summary>
        /// Çapraz kuvvetleri: çatının yatay rüzgar yükü (birim alan yatay bileşeni × plan alanı + dikmelere gelen rüzgarın yarısı) o doğrultudaki
        /// çapraz gözlerine eşit dağıtılır; göz kesmesi V → çubuk F = V·d/L, dikmeye düşey Fv = V·h/L (en elverişsiz göz).
        /// </summary>
        private void CaprazKuvvetleri()
        {
            CaprazV = CaprazF = CaprazFv = 0;
            if (Geo.Caprazlar.Count == 0) return;
            foreach (var grp in Geo.Caprazlar.GroupBy(c => c.XBoyunca))
            {
                // x doğrultusundaki çapraz hatları x yönündeki rüzgarı alır: silüet alanı (cf = 1,0) + yüzey sürtünmesi + dikmelere gelen rüzgarın yarısı
                double hTop = Q * (1.0 * Geo.SiluetAlan(grp.Key) + Surtunme * Geo.CatiAlaniEgik) + 0.5 * KolonWkendi * Geo.Dikmeler.Count;
                if (grp.Key) { CaprazHx = hTop; CaprazNx = grp.Count(); } else { CaprazHy = hTop; CaprazNy = grp.Count(); }
                // dilatasyonla ayrılan her parça kendi yükünü kendi çapraz gözleriyle taşır (parça payı dikme sayısı oranında)
                var parcalar = Geo.Dikmeler.GroupBy(d => Geo.DilTaraf(d.X, d.Y)).ToDictionary(q => q.Key, q => q.Count());
                foreach (var (parca, nDikme) in parcalar)
                {
                    var gozler = grp.Where(c => { var (mx, my) = c.P((c.T1 + c.T2) / 2); return Geo.DilTaraf(mx, my) == parca; }).ToList();
                    if (gozler.Count == 0)
                    {
                        if (parcalar.Count > 1) CaprazUyarilari.Add($"Dilatasyon parçasında ({nDikme} dikme) {(grp.Key ? "x" : "y")} doğrultusunda çapraz yok.");
                        continue;
                    }
                    double v = hTop * nDikme / Geo.Dikmeler.Count / gozler.Count;
                    foreach (var c in gozler)
                    {
                        double f = v * c.Diag / c.L, fv = v * c.Hp / c.L;
                        if (f > CaprazF) CaprazF = f;
                        if (fv > CaprazFv) CaprazFv = fv;
                        if (v > CaprazV) CaprazV = v;
                    }
                }
            }
        }

        /// <summary>
        /// Çapraz çubuğu: X çaprazda iki çubuk birlikte çalışır; güvenli tarafta çekme çubuğu tüm göz kuvvetini (F), basınç çubuğu yarısını (F/2)
        /// alır; basınç çubuğu kesişimde kaynaklı olduğundan burkulma boyu d/2. Çekme narinliği d/r ≤ 300, basınç KL/r ≤ 200.
        /// </summary>
        private void CaprazHesap()
        {
            Capraz = null;
            if (Geo.Caprazlar.Count == 0) return;
            var r = Capraz = new ElemanSonuc { Ad = "Çapraz" };
            var p = Geo.CaprazP;
            double dMax = Geo.Caprazlar.Max(c => c.Diag) * 1000, rMin = Math.Min(p.Rx, p.Ry);
            bool tekli = G.CaprazTekli;
            var bas = tekli ? DC.Basinc(dMax, dMax) : DC.Basinc(dMax / 2, dMax / 2);
            double pc = KesitDayanim.PhiC * bas.Pn / 1e3, pt = KesitDayanim.PhiT * DC.Cekme / 1e3;
            double wMax = Hesaplar.Kombinasyonlar.Max(k => k.W);
            string kW = Hesaplar.Kombinasyonlar.First(k => k.W == wMax).Ad;
            r.D["V"] = CaprazV; r.D["F"] = CaprazF; r.D["Fv"] = CaprazFv; r.D["d"] = dMax / 1000; r.D["phiPn"] = pc; r.D["phiTn"] = pt; r.D["KLr"] = bas.KLr;
            r.D["n"] = Geo.Caprazlar.Count; r.D["Tutulu"] = CaprazTutulu ? 1 : 0;
            r.D["Hx"] = CaprazHx; r.D["Hy"] = CaprazHy; r.D["nx"] = CaprazNx; r.D["ny"] = CaprazNy;
            r.Kontroller.Add(new Kontrol("Çekme N = F ≤ φTn", wMax * CaprazF, pt, "kN", kW));
            // tekli çubuk rüzgarın iki yönünde de çalışır: çekme ve basınçta tam kuvvet, burkulma boyu d
            if (tekli) r.Kontroller.Add(new Kontrol("Basınç N = F ≤ φPn (KL = d, tekli)", wMax * CaprazF, pc, "kN", kW));
            else r.Kontroller.Add(new Kontrol("Basınç N = F/2 ≤ φPn (KL = d/2)", wMax * CaprazF / 2, pc, "kN", kW));
            r.D["Tekli"] = tekli ? 1 : 0;
            r.Kontroller.Add(new Kontrol("Basınç narinliği KL/r ≤ 200", bas.KLr, 200, "", "—"));
            r.Kontroller.Add(new Kontrol("Çekme narinliği d/r ≤ 300", dMax / rMin, 300, "", "—"));
        }

        /// <summary>Kırım (eğik mahya) / dere merteği ve mahya kirişi: dikmeler arasında basit kiriş; bir ızgara gözünün yükü (a²) açıklığa yayılı (güvenli taraf).</summary>
        private void KirimHesap()
        {
            var r = Kirim = new ElemanSonuc { Ad = "Kırım / dere merteği ve mahya kirişi" };
            var p = Geo.MertekP; var d = DM;
            double mc = KesitDayanim.PhiB * d.Mnx / 1e6, vc = KesitDayanim.PhiV * d.Vnx / 1e3;
            double gYuz = (GKaplama + GAsikAlan + GMertekAlan) / Geo.HCos, gOz = p.G * Hesaplar.Gr * 1.1;
            r.D["phiMn"] = mc; r.D["phiVn"] = vc;
            // kırım / dere: dikmeler arası açıklık bir ızgara gözünün köşegeni; iki yandaki üçgen gözlerde aşıklar kırıma ve merteğe oturur,
            // her üçgenin yarısı kırıma gelir → A = ax·ay/2 ≤ Lp²/4 (kare gözde eşit). Mahya kirişi en üst aşık gibi: iki yanda yarım aşık aralığı şerit.
            var durumlar = new List<(string Ad, double Lp, double A, double L)>();
            double tanK = Geo.HSin / Geo.HCos / Math.Sqrt(2);   // kırım hattı eğimi (eşit eğimli iki yüzeyin 45° kesişimi)
            if (Geo.KirimAciklik > 0.01) durumlar.Add(("kırım / dere", Geo.KirimAciklik, Geo.KirimAciklik * Geo.KirimAciklik / 4, Geo.KirimAciklik * Math.Sqrt(1 + tanK * tanK)));
            if (Geo.MahyaAciklik > 0.01) durumlar.Add(("mahya kirişi", Geo.MahyaAciklik, Geo.MahyaAciklik * Geo.AsikAraligiYatay, Geo.MahyaAciklik));
            if (durumlar.Count == 0) durumlar.Add(("kırım / dere", Geo.IzgaraMaks, Geo.IzgaraMaks * Geo.IzgaraMaks / 4, Geo.IzgaraMaks));
            double enKotu = -1;
            foreach (var (ad, Lp, alan, L) in durumlar)
            {
                double mMax = 0, vMax = 0, wM = 0; string kM = "";
                foreach (var k in Hesaplar.Kombinasyonlar.Where(x => x.E == 0))
                {
                    double q = k.G * gYuz + k.S * SdYuk + k.W * Q * (k.WEmme ? CpB.Min : CpB.Max);   // kN/m² (plan), kırım şeridi bölge B
                    double w = Math.Abs(q) * alan / L + k.G * gOz;
                    double m = w * L * L / 8, v = w * L / 2;
                    if (m > mMax) { mMax = m; vMax = v; kM = k.Ad; wM = w; }
                }
                double ws = (gYuz + SdYuk) * alan / L + gOz;
                double f = 5 * ws * Math.Pow(L * 1000, 4) / (384 * Celik.E * p.Ix);
                double oran = Math.Max(Math.Max(mMax / mc, vMax / vc), f / (L * 1000 / 200));
                r.D[ad == "mahya kirişi" ? "MahyaOran" : "KirimOran"] = oran;
                if (oran <= enKotu) continue;
                enKotu = oran;
                r.Kontroller.Clear();
                r.D["a"] = Geo.IzgaraMaks; r.D["L"] = L; r.D["Lp"] = Lp; r.D["A"] = alan; r.D["w"] = wM; r.D["M"] = mMax; r.D["V"] = vMax; r.D["f"] = f;
                r.D["Mahya"] = ad == "mahya kirişi" ? 1 : 0;
                r.Durum = ad;
                r.Kontroller.Add(new Kontrol($"Eğilme M ≤ φMn ({ad})", mMax, mc, "kN·m", kM));
                r.Kontroller.Add(new Kontrol($"Kesme V ≤ φVn ({ad})", vMax, vc, "kN", kM));
                r.Kontroller.Add(new Kontrol($"Sehim δ ≤ L/200 ({ad})", f, L * 1000 / 200, "mm", "S1"));
            }
        }

        private void AyakHesap()
        {
            var a = Ankraj = new ElemanSonuc { Ad = "Kolon ayağı (taban levhası ve ankraj)" };
            var w = Kaynak = new ElemanSonuc { Ad = "Kaynaklar" };
            var p = Geo.KolonP;
            double d = G.AnkrajCapi, ab = Math.PI * d * d / 4, fub = Hesaplar.BulonFub(G.AnkrajSinifi);
            double fnt = 0.75 * fub, fnv = 0.45 * fub;             // ÇYTHYE Tablo 13.9 (diş kesme düzleminde)
            double phiB = 0.75;
            double s = G.AnkrajAraligi, bp = G.TabanLevhaB, tp = G.TabanLevhaT;
            double fck = Hesaplar.BetonFck(G.Beton), hef = G.AnkrajDerinligi;
            double kc = G.KimyasalAnkraj ? 7 : 10;
            double nb = kc * Math.Sqrt(fck) * Math.Pow(hef, 1.5) / 1e3;   // kN (ACI 318-14 17.4.2.2, çatlamış beton)
            double anco = 9 * hef * hef;
            double anc = Math.Pow(Math.Min(s, 3 * hef) + 3 * hef, 2);
            double ncb4 = anc / anco * nb;                                // 4 ankraj grubu
            double ancTek = Math.Pow(Math.Min(s, 3 * hef) + 3 * hef, 1) * 3 * hef; // çekme tarafı 2 ankraj
            double ncb2 = Math.Min(ancTek, anc) / anco * nb;
            const double phiBeton = 0.65;
            a.D["Ab"] = ab; a.D["Fnt"] = fnt; a.D["Fnv"] = fnv; a.D["Nb"] = nb; a.D["Ncb4"] = ncb4; a.D["Ncb2"] = ncb2; a.D["ANc"] = anc; a.D["ANco"] = anco;
            a.D["fck"] = fck; a.D["kc"] = kc;

            double zKol = s / 1000;                                       // kuvvet çifti kolu (m), güvenli taraf
            double fp = 0.65 * 0.85 * fck;                                // φc·0,85 f'c (A2/A1 = 1)
            double e = Math.Max((s - p.B) / 2, 0);                        // ankraj — kolon yüzü
            double phiMpl = 0.9 * Celik.Fy * bp * tp * tp / 4 / 1e6;      // kN·m (levha genişliği boyunca)
            double mBas = Math.Max((bp - 0.95 * p.H) / 2, 0);
            a.D["fpMax"] = fp; a.D["e"] = e; a.D["phiMpl"] = phiMpl; a.D["m"] = mBas;

            double tMax = 0, vMax = 0, oranBK = 0, grupMax = 0, plMax = 0, basMax = 0, levBas = 0, nTek = 0;
            string kT = "", kV = "", kC = "", kG = "", kP = "", kBas = "";
            double phiRnt = phiB * fnt * ab / 1e3, phiRnv = phiB * fnv * ab / 1e3;
            foreach (var (k, n, v, m) in KolonKuvvetleri)
            {
                // ankraj başına çekme: moment kuvvet çifti (2 ankraj) + çekme kuvveti (4 ankraj)
                double tRow = m / zKol - n / 2;                          // kN (çekme tarafı 2 ankraj toplamı)
                double t = Math.Max(0, n < 0 ? -n / 4 + m / zKol / 2 : tRow / 2);
                double vb = v / 4;
                if (t > tMax) { tMax = t; kT = k.Ad; }
                if (vb > vMax) { vMax = vb; kV = k.Ad; }
                double frv = vb * 1e3 / ab;
                double fntP = Math.Min(1.3 * fnt - fnt / (phiB * fnv) * frv, fnt);
                double o = t / (phiB * fntP * ab / 1e3);
                if (o > oranBK) { oranBK = o; kC = k.Ad; }
                double grup = n < 0 ? 4 * t : 2 * t;
                double grupCap = phiBeton * (n < 0 ? ncb4 : ncb2);
                if (grupCap > 0 && grup / grupCap > grupMax) { grupMax = grup / grupCap; kG = k.Ad; a.D["Tgrup"] = grup; a.D["phiNcb"] = grupCap; }
                double mpl = 2 * t * e / 1000;                            // kN·m
                if (mpl > plMax) { plMax = mpl; kP = k.Ad; }
                // beton ezilmesi ve levhanın basınç tarafı
                double sig = Math.Max(0, n) * 1e3 / (bp * bp) + 6 * m * 1e6 / Math.Pow(bp, 3); // N/mm²
                if (sig > basMax) { basMax = sig; kBas = k.Ad; }
                double mb = sig * mBas * mBas / 2;                        // N·mm/mm
                levBas = Math.Max(levBas, mb);
                nTek = Math.Max(nTek, Math.Max(0, n));
            }
            a.D["T"] = tMax; a.D["Vb"] = vMax; a.D["Mpl"] = plMax; a.D["sig"] = basMax; a.D["mb"] = levBas;
            a.Kontroller.Add(new Kontrol("Ankraj çekmesi T ≤ φFnt·Ab", tMax, phiRnt, "kN", kT));
            a.Kontroller.Add(new Kontrol("Ankraj kesmesi V ≤ φFnv·Ab", vMax, phiRnv, "kN", kV));
            a.Kontroller.Add(new Kontrol("Çekme + kesme etkileşimi (ÇYTHYE 13.3.7)", oranBK, 1, "", kC));
            a.Kontroller.Add(new Kontrol("Beton koni kopması φNcb", grupMax, 1, "", kG, G.KimyasalAnkraj ? "Kimyasal ankrajda yapıştırıcı aderans dayanımı üretici (ETA) değerleriyle ayrıca sağlanmalıdır." : null));
            double vcp = (hef >= 65 ? 2 : 1) * ncb4;
            a.Kontroller.Add(new Kontrol("Beton kaldıraçlı kopma (pryout) φVcp", vMax * 4, phiBeton * vcp, "kN", kV));
            a.Kontroller.Add(new Kontrol("Taban levhası eğilmesi (ankraj çekmesi)", plMax, phiMpl, "kN·m", kP));
            a.Kontroller.Add(new Kontrol("Beton ezilmesi σ ≤ φc·0,85·fck", basMax, fp, "N/mm²", kBas));
            a.Kontroller.Add(new Kontrol("Taban levhası eğilmesi (beton basıncı)", levBas, 0.9 * Celik.Fy * tp * tp / 4, "N·mm/mm", kBas));
            double d0 = d + 2, hmin = Math.Max(Math.Max(hef + 30, hef + 2 * d0), 100);
            a.D["hmin"] = hmin; a.D["d0"] = d0;
            a.Kontroller.Add(new Kontrol("Gömme derinliği hef ≥ max(60; 4d)", Math.Max(60, 4 * d), hef, "mm", "—"));
            a.Kontroller.Add(new Kontrol("Döşeme kalınlığı h ≥ hef + max(30; 2d0) (≥ 100)", hmin, G.DosemeKalinligi, "mm", "—", "Ankraj deliği döşemeyi delmemeli; alt yüzde en az 30 mm / 2d0 beton kalmalıdır (TS EN 1992-4, ETA)."));
            a.D["Vcp"] = vcp;

            // Kaynaklar (köşe kaynağı, boğaz kalınlığı a): kolon – taban levhası çevre kaynağı
            double aw = G.KaynakA, fexx = 420, phiW = 0.75;
            double lw = 2 * (p.H + p.B);
            double sw = p.H * p.B + p.B * p.B / 3;                        // zayıf eksen eğilmesinde kaynak hattı mukavemet momenti (mm²)
            double fw = phiW * 0.6 * fexx;
            w.D["a"] = aw; w.D["Lw"] = lw; w.D["Sw"] = sw; w.D["fw"] = fw;
            double fr = 0; string kW = "";
            foreach (var (k, n, v, m) in KolonKuvvetleri)
            {
                double f = Math.Abs(n) * 1e3 / (aw * lw) + m * 1e6 / (aw * sw);
                double vv = v * 1e3 / (aw * lw);
                double r = Math.Sqrt(f * f + vv * vv);
                if (r > fr) { fr = r; kW = k.Ad; w.D["N"] = n; w.D["M"] = m; w.D["V"] = v; }
            }
            w.Kontroller.Add(new Kontrol("Kolon – taban levhası kaynağı", fr, fw, "N/mm²", kW));
            // Kolon başlığı (mertek mesnedi, mafsallı kabul): eksenel kuvvet + kesme
            double frTepe = 0; string kTe = "";
            foreach (var (k, n, v, _) in KolonKuvvetleri)
            {
                double f = Math.Abs(n) * 1e3 / (aw * lw), vv = v * 1e3 / (aw * lw);
                double r = Math.Sqrt(f * f + vv * vv);
                if (r > frTepe) { frTepe = r; kTe = k.Ad; }
            }
            w.Kontroller.Add(new Kontrol("Kolon – başlık levhası kaynağı", frTepe, fw, "N/mm²", kTe));
            // Aşık – mertek kaynağı: emmede aşık mesnet tepkisi, aşık iki yan yüzü boyunca
            var asik = new[] { Asik, AsikKenar, AsikSacak }.Max(x => x.D.GetValueOrDefault("R"));
            double lwA = 2 * Geo.AsikP.B;
            double fA = asik * 1e3 / (aw * lwA);
            w.D["RAsik"] = asik; w.D["LwA"] = lwA;
            w.Kontroller.Add(new Kontrol("Aşık – mertek kaynağı (mesnet tepkisi)", fA, fw, "N/mm²", "Y2–Y5"));
        }

        /// <summary>Yetersiz elemanlar için katalogdaki en hafif yeterli profili / ankrajı önerir.</summary>
        /// <param name="minimum">true: yeterli olanlar da dahil her profil katalogdaki yeterli en hafif kesite indirilir, kaynak a en küçük yeterli değere çekilir.</param>
        public static CatiGirdi Oner(CatiGirdi kaynak, out List<string> degisiklik, bool minimum = false)
        {
            var g = kaynak.Kopya();
            var liste = new List<string>(); degisiklik = liste;
            CatiHesap H(CatiGirdi x) { try { return new CatiHesap(x); } catch { return null; } }
            var adaylar = Profiller.Liste.OrderBy(p => p.G).ThenBy(p => p.H).ToList();

            bool degisti = false;
            void Profil(string ad, Func<CatiGirdi, string> al, Action<CatiGirdi, string> yaz, Func<CatiHesap, bool> yeter)
            {
                var h = H(g);
                if (h == null || (!minimum && yeter(h))) return;
                string eski = al(g);
                foreach (var p in adaylar)
                {
                    // en küçükte: en hafiften başlanır, diğer elemanların o anki kesitleriyle ilk yeterli olan alınır (mevcut kesit dahil)
                    yaz(g, p.Ad);
                    var hh = H(g);
                    if (hh != null && yeter(hh)) { if (!minimum) liste.Add($"{ad}: {eski} → {p.Ad}"); if (p.Ad != eski) degisti = true; return; }
                }
                yaz(g, eski);
            }
            // en küçükte: elemanlar birbirinin yükünü / boyunu etkiler (mertek yüksekliği dikme boyunu değiştirir): değişiklik kalmayana dek tekrar
            for (int tur = 0; tur < (minimum ? 6 : 1); tur++)
            {
                degisti = false;
                Profil("Aşık", x => x.AsikProfil, (x, v) => x.AsikProfil = v, h => h.Asik.Yeterli && h.AsikKenar.Yeterli && h.AsikSacak.Yeterli);
                Profil("Mertek", x => x.MertekProfil, (x, v) => x.MertekProfil = v, h => h.Mertek.Yeterli && h.MertekKenar.Yeterli && h.Kirim.Yeterli);
                Profil("Çapraz", x => x.CaprazProfil, (x, v) => x.CaprazProfil = v, h => h.Capraz == null || h.Capraz.Yeterli);
                Profil("Kolon", x => x.KolonProfil, (x, v) => x.KolonProfil = v, h => h.Kolon.Yeterli);
                if (minimum && !degisti && H(g)?.Tumu.Where(e => e != null && !e.Ad.StartsWith("Ankraj") && !e.Ad.Contains("aynak")).All(e => e.Yeterli) == true) break;
            }
            if (minimum)
                foreach (var (ad, e, y) in new[] { ("Aşık", kaynak.AsikProfil, g.AsikProfil), ("Mertek", kaynak.MertekProfil, g.MertekProfil), ("Çapraz", kaynak.CaprazProfil, g.CaprazProfil), ("Dikme", kaynak.KolonProfil, g.KolonProfil) })
                    if (e != y) liste.Add($"{ad}: {e} → {y}");

            var h0 = H(g);
            if (h0 != null && !h0.Ankraj.Yeterli)
            {
                var e0 = (g.AnkrajCapi, g.AnkrajDerinligi, g.TabanLevhaT, g.TabanLevhaB, g.AnkrajAraligi);
                bool ok = false;
                var bps = new[] { e0.TabanLevhaB, 250.0, 300, 350 }.Where(x => x >= e0.TabanLevhaB).Distinct().ToArray();
                var hefs = new[] { e0.AnkrajDerinligi }.Concat(new[] { 70.0, 80, 90, 100, 110, 120, 150, 180, 200 }).Distinct().ToArray();
                var ds = new[] { e0.AnkrajCapi, 12.0, 16, 20, 24 }.Where(x => x >= e0.AnkrajCapi).Distinct().ToArray();
                var tps = new[] { e0.TabanLevhaT, 12.0, 15, 20, 25 }.Where(x => x >= e0.TabanLevhaT).Distinct().ToArray();
                foreach (var bp in bps)
                    foreach (var hef in hefs)
                        foreach (var dd in ds)
                            foreach (var tp in tps)
                            {
                                if (ok) break;
                                g.TabanLevhaB = bp; g.AnkrajAraligi = Math.Max(e0.AnkrajAraligi, bp - 50); g.AnkrajDerinligi = hef; g.AnkrajCapi = dd; g.TabanLevhaT = tp;
                                var hh = H(g);
                                if (hh != null && hh.Ankraj.Yeterli) ok = true;
                            }
                if (ok)
                {
                    if (g.TabanLevhaB != e0.TabanLevhaB) degisiklik.Add($"Taban levhası {e0.TabanLevhaB:0} → {g.TabanLevhaB:0} mm (ankraj aralığı {g.AnkrajAraligi:0} mm)");
                    if (g.AnkrajDerinligi != e0.AnkrajDerinligi) degisiklik.Add($"Ankraj gömme derinliği {e0.AnkrajDerinligi:0} → {g.AnkrajDerinligi:0} mm");
                    if (g.AnkrajCapi != e0.AnkrajCapi) degisiklik.Add($"Ankraj M{e0.AnkrajCapi:0} → M{g.AnkrajCapi:0}");
                    if (g.TabanLevhaT != e0.TabanLevhaT) degisiklik.Add($"Taban levhası kalınlığı {e0.TabanLevhaT:0} → {g.TabanLevhaT:0} mm");
                }
                else (g.AnkrajCapi, g.AnkrajDerinligi, g.TabanLevhaT, g.TabanLevhaB, g.AnkrajAraligi) = e0;
            }
            var h1 = H(g);
            if (h1 != null && (minimum || !h1.Kaynak.Yeterli))
            {
                double a0 = g.KaynakA;
                foreach (var a in new[] { 3.0, 4, 5, 6 }.Where(x => minimum || x > a0))
                {
                    g.KaynakA = a;
                    if (H(g)?.Kaynak.Yeterli == true) break;
                }
                if (g.KaynakA != a0) degisiklik.Add($"Köşe kaynağı a = {a0:0} → {g.KaynakA:0} mm");
            }
            return g;
        }
    }
}
