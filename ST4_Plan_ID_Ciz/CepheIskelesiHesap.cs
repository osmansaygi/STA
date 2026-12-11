// CEPHEISKELESI hesap çekirdeği: tipik cephe iskelesi şeridinin (açıklık × kat) 3B çubuk modeli,
// TS EN 12811-1 yükleri ve TS 648 emniyet gerilmesi kontrolleri. AutoCAD türü kullanmaz (konsol testine girer).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ST4PlanIdCiz
{
    internal enum CiElemanTuru { Dikme, Capraz, Boyuna, Enine, Korkuluk, Platform }

    /// <summary>Çelik kesit (mm, mm², mm⁴). Güçlü eksen: düşey düzlemde eğilme.</summary>
    internal sealed class CiKesit
    {
        public string Ad;
        public double A, IGuclu, IZayif, WGuclu, WZayif, IMin, J, KgM;

        public static CiKesit Boru(double d, double t)
        {
            double di = d - 2 * t;
            double a = Math.PI / 4 * (d * d - di * di);
            double i = Math.PI / 64 * (Math.Pow(d, 4) - Math.Pow(di, 4));
            return new CiKesit
            {
                Ad = "P" + d.ToString("0.0", CultureInfo.InvariantCulture) + "x" + t.ToString("0.0", CultureInfo.InvariantCulture),
                A = a, IGuclu = i, IZayif = i, WGuclu = i / (d / 2), WZayif = i / (d / 2), IMin = Math.Sqrt(i / a), J = 2 * i, KgM = a * 7850e-6
            };
        }

        public static CiKesit Kutu(double h, double b, double t)
        {
            double hi = h - 2 * t, bi = b - 2 * t;
            double a = h * b - hi * bi;
            double ig = (b * h * h * h - bi * hi * hi * hi) / 12, iz = (h * b * b * b - hi * bi * bi * bi) / 12;
            double hm = h - t, bm = b - t;
            return new CiKesit
            {
                Ad = "RH" + h.ToString("0", CultureInfo.InvariantCulture) + "x" + b.ToString("0", CultureInfo.InvariantCulture) + "x" + t.ToString("0", CultureInfo.InvariantCulture),
                A = a, IGuclu = ig, IZayif = iz, WGuclu = ig / (h / 2), WZayif = iz / (b / 2), IMin = Math.Sqrt(Math.Min(ig, iz) / a),
                J = 2 * t * hm * hm * bm * bm / (hm + bm), KgM = a * 7850e-6
            };
        }
    }

    /// <summary>Tip kesit takımı: Tip 1 = İskele_RPR, Tip 2 = iskele_rapor_13k.</summary>
    internal sealed class CiKesitSeti
    {
        public string Ad;
        public CiKesit Dikme, Capraz, UstEnine, AltEnine, Korkuluk, Boyuna;
        public int AciklikAdedi;

        public static CiKesitSeti Tip1() => new CiKesitSeti
        {
            Ad = "TİP 1", AciklikAdedi = 4,
            Dikme = CiKesit.Boru(48.3, 3.2), Capraz = CiKesit.Boru(48.3, 2.6),
            UstEnine = CiKesit.Kutu(40, 30, 2), AltEnine = CiKesit.Kutu(40, 30, 2),
            Korkuluk = CiKesit.Boru(48.3, 3.2), Boyuna = CiKesit.Boru(48.3, 3.2)
        };

        public static CiKesitSeti Tip2() => new CiKesitSeti
        {
            Ad = "TİP 2", AciklikAdedi = 5,
            Dikme = CiKesit.Boru(60.3, 3.2), Capraz = CiKesit.Boru(48.3, 3.2),
            UstEnine = CiKesit.Boru(48.3, 3.2), AltEnine = CiKesit.Boru(48.3, 3.2),
            Korkuluk = CiKesit.Boru(48.3, 3.2), Boyuna = CiKesit.Boru(48.3, 3.2)
        };
    }

    internal sealed class CiAyar
    {
        public double KatYukM = 2.5, GenislikM = 0.70, AciklikM = 2.5;
        public int YukSinifi = 4;
        public double ServisYukKnM2 = 3.0;
        public double PlatformKg = 18.0, TekmelikKg = 8.0;
        public double Cf = 1.3, CsDik = 0.75, CsPar = 1.0, DolulukOrani = 0.4;
        public double ServisRuzgarKnM2 = 0.20;
        public double RuzgarTabanKnM2 = 0.80, RuzgarArtisKnM2M = 0.01256;
        public double AnkrajKapasiteKn = 7.5;
        /// <summary>Ankrajlar her katta kat seviyesinin 10 cm altında, planda birer dikme atlamalı (cephe uçlarındaki dikmeler hep ankrajlı).</summary>
        public bool AnkrajAtlamali = true;
        /// <summary>Ankraj kotları, model tabanından (m). Boşsa ankrajlar platform kotlarında. Bina katında kat seviyesinin 10 cm altı.</summary>
        public List<double> AnkrajKotlariM;
        public string AnkrajBoyut = "M16";
        public double Fy = 235, Fu = 360, E = 206182;
        public string Malzeme = "S235";
        public double CepheMesafeMinCm = 20, CepheMesafeMaksCm = 50;
        public double AyarMiliCm = 30;

        public static double SinifYuku(int sinif)
        {
            switch (sinif) { case 1: return 0.75; case 2: return 1.5; case 3: return 2.0; case 4: return 3.0; case 5: return 4.5; default: return 6.0; }
        }
    }

    internal sealed class CiDugum { public double X, Y, Z; public bool[] Tutulu = new bool[6]; }

    internal sealed class CiEleman
    {
        public string Ad; public CiElemanTuru Tur; public CiKesit Kesit; public int I, J; public bool Kafes;
        public double L;
        /// <summary>Burkulma boyu (mm); 0 ise L. Ankraj ara düğümü bulunan dikmelerde platform aralığı.</summary>
        public double LBurk;
        /// <summary>Yük durumu başına yerel uç kuvvetleri (12) ve yerel z yayılı yükü.</summary>
        public double[][] Uc; public double[] Wz;
    }

    internal sealed class CiKontrolSatiri
    {
        public string Eleman, Komb;
        public double N, Mx, My;         // kN, kN·mm
        public double SigEb, SigBem, SigBx, SigBy, SigB, Oran, Sinir, Lambda;
        public double Deger, A, W, Sig, SigEm; // çekme / eğilme / kesme tabloları
        public bool Uygun, LambdaUygun = true;
    }

    internal sealed class CiAnkrajSatiri { public int Dugum; public string Komb; public double Cekme, Kapasite; public bool Uygun; }

    internal sealed class CiRuzgarSatiri { public int Kat; public double Qs, FsDik, FsPar, Qd, FdDik, FdPar; }

    internal sealed class CiHesapSonuc
    {
        public CiAyar Ayar; public CiKesitSeti Set;
        public double Hs; public int Kat, Aciklik;
        public double ARefDik, ARefPar, AEkSDik, AEkSPar, AEkDDik, AEkDPar, YatayCalismaKn;
        public List<CiRuzgarSatiri> Ruzgar = new List<CiRuzgarSatiri>();
        public List<CiKontrolSatiri> Burkulma = new List<CiKontrolSatiri>(), Cekme = new List<CiKontrolSatiri>(),
            Egilme = new List<CiKontrolSatiri>(), Kesme = new List<CiKontrolSatiri>();
        public List<CiAnkrajSatiri> Ankraj = new List<CiAnkrajSatiri>();
        public List<CiDugum> Dugumler; public List<CiEleman> Elemanlar;
        public bool Yeterli; public double MaksOran; public string MaksEleman = "";
        public double MaksDikmeKn, MaksAnkrajKn, MaksTabanKn;
        public bool AnkrajAtlamali;
        /// <summary>Kullanılan ankraj kotları, model tabanından (m).</summary>
        public List<double> AnkrajZM = new List<double>();
        public List<string> Notlar = new List<string>();
    }

    internal static class CepheIskelesiHesap
    {
        public static readonly string[] KombAd = { "G+Q", "G+Q+Nx", "G+Q+Ny", "G+Q+Wsx", "G+Q+Wsy", "G+Q+Wx", "G+Q+Wy" };
        // Yük durumları: 0 G, 1 Q, 2 Nx, 3 Ny, 4 Wsx, 5 Wsy, 6 Wx, 7 Wy
        private const int YdSay = 8;

        /// <summary>Kat adedi: iskele yüksekliği kat yüksekliğine yukarı yuvarlanır.</summary>
        public static int KatAdedi(double hM, CiAyar a) => Math.Max(1, (int)Math.Ceiling(hM / a.KatYukM - 1e-6));

        /// <summary>Ankraj düzeni: f = dikme aksı sırası (0 = cephe başı), m = platform katı (1 = ilk). Her katta; atlamalı düzende
        /// tek sıralı dikmeler atlanır, cephe sonundaki dikme (f = ns) hep ankrajlıdır. ns &lt; 0: cephe sonu bilinmiyor.</summary>
        public static bool AnkrajVar(int f, int m, int nk, bool atlamali, int ns = -1)
        {
            if (m < 1 || m > nk) return false;
            return !atlamali || f % 2 == 0 || f == ns;
        }

        /// <summary>
        /// Önce Tip 1 (İskele_RPR) kesitleri; kurtarmazsa Tip 2 (13k) kesitleri. Ankrajlar önce birer atlamalı denenir;
        /// kurtarmazsa aynı kesitle her dikmede ankraja dönülür.
        /// </summary>
        public static CiHesapSonuc Sec(double hM, CiAyar a, out CiHesapSonuc tip1Denemesi)
        {
            var trk = CultureInfo.GetCultureInfo("tr-TR");
            bool istenen = a.AnkrajAtlamali;
            CiHesapSonuc Dene(CiKesitSeti set)
            {
                a.AnkrajAtlamali = istenen;
                CiHesapSonuc r = Hesapla(hM, a, set);
                if (r.Yeterli || !istenen) return r;
                a.AnkrajAtlamali = false;
                CiHesapSonuc sik = Hesapla(hM, a, set);
                if (!sik.Yeterli) { a.AnkrajAtlamali = istenen; return r; }
                sik.Notlar.Add(string.Format(trk, "Birer dikme atlamalı ankraj düzeni bu yükseklikte yeterli değildir (en büyük oran {0:0.00}, {1}); ankrajlar her dikmede, her katta (kat seviyesinin 10 cm altında) yapılacaktır.", r.MaksOran, r.MaksEleman));
                return sik;
            }
            tip1Denemesi = Dene(CiKesitSeti.Tip1());
            if (tip1Denemesi.Yeterli) return tip1Denemesi;
            CiHesapSonuc t2 = Dene(CiKesitSeti.Tip2());
            t2.Notlar.Add(string.Format(CultureInfo.GetCultureInfo("tr-TR"),
                "Tip 1 kesitleri (dikme {0}) bu yükseklikte yeterli değildir (en büyük oran {1:0.00}, {2}); Tip 2 kesitleri kullanılmıştır.",
                tip1Denemesi.Set.Dikme.Ad, tip1Denemesi.MaksOran, tip1Denemesi.MaksEleman));
            if (!t2.Yeterli)
                t2.Notlar.Add(string.Format(CultureInfo.GetCultureInfo("tr-TR"),
                    "UYARI: Tip 2 kesitleri de bu yükseklikte yeterli değildir (en büyük oran {0:0.00}, {1}). İskele özel olarak projelendirilmelidir.",
                    t2.MaksOran, t2.MaksEleman));
            return t2;
        }

        public static CiHesapSonuc Hesapla(double hM, CiAyar a, CiKesitSeti set)
        {
            int nk = KatAdedi(hM, a), ns = set.AciklikAdedi;
            double hl = a.KatYukM * 1000, ls = a.AciklikM * 1000, bs = a.GenislikM * 1000;
            var s = new CiHesapSonuc { Ayar = a, Set = set, Kat = nk, Aciklik = ns, Hs = nk * a.KatYukM, AnkrajAtlamali = a.AnkrajAtlamali };

            // --- Düğümler: sıra 0 = cephe (iç) tarafı, 1 = dış taraf ---
            var dg = new List<CiDugum>();
            // Düğüm kotları: platform kotları + ankraj kotları (bina katında kat seviyesinin 10 cm altı).
            var zl = new List<double>();
            // Platform kotları çizimle aynı: ilk platform ayar mili + 50 cm, sonra kat yüksekliği aralığıyla.
            double Pz(int k) => k == 0 ? 0 : (a.AyarMiliCm + 50.0) * 10.0 + (k - 1) * hl;
            for (int k = 0; k <= nk; k++) zl.Add(Pz(k));
            var akz = (a.AnkrajKotlariM ?? new List<double>()).Select(z => z * 1000).Where(z => z > 300 && z <= Pz(nk) + 950).OrderBy(z => z).ToList();
            if (akz.Count == 0) akz = Enumerable.Range(1, nk).Select(k => Pz(k)).ToList();
            foreach (double z in akz) if (!zl.Any(t => Math.Abs(t - z) < 50)) zl.Add(z);
            zl.Sort();
            int nl = zl.Count - 1;
            int Yakin(double z) { int b = 0; for (int i = 1; i <= nl; i++) if (Math.Abs(zl[i] - z) < Math.Abs(zl[b] - z)) b = i; return b; }
            var plat = new int[nk + 1];
            for (int k = 0; k <= nk; k++) plat[k] = Yakin(Pz(k));
            var ankL = new SortedSet<int>(akz.Select(Yakin).Where(L => L > 0));
            s.AnkrajZM = ankL.Select(L => zl[L] / 1000.0).ToList();
            // Dikme parçasının burkulma boyu: içinde bulunduğu platform aralığı (taban–ilk platform dahil).
            double PlatAralik(int L) { double lo = 0, hi = zl[nl]; for (int k = 0; k <= nk; k++) { double p = zl[plat[k]]; if (p <= zl[L] + 1e-6) lo = Math.Max(lo, p); if (p >= zl[L + 1] - 1e-6) hi = Math.Min(hi, p); } return hi - lo; }
            int Nd(int r, int f, int L) => (f * 2 + r) * (nl + 1) + L;
            int Id(int r, int f, int k) => Nd(r, f, plat[k]);
            for (int f = 0; f <= ns; f++)
                for (int r = 0; r < 2; r++)
                    for (int L = 0; L <= nl; L++)
                    {
                        var d = new CiDugum { X = f * ls, Y = r * bs, Z = zl[L] };
                        if (L == 0) { d.Tutulu[0] = d.Tutulu[1] = d.Tutulu[2] = true; }
                        else if (r == 0 && ankL.Contains(L) && AnkrajVar(f, 1, nk, a.AnkrajAtlamali, ns)) { d.Tutulu[0] = true; d.Tutulu[1] = true; } // ankraj: cepheye dik ve paralel öteleme tutulu
                        dg.Add(d);
                    }

            // --- Elemanlar ---
            var el = new List<CiEleman>();
            CiEleman Ekle(string ad, CiElemanTuru t, CiKesit ks, int i, int j, bool kafes)
            {
                double dx = dg[j].X - dg[i].X, dy = dg[j].Y - dg[i].Y, dz = dg[j].Z - dg[i].Z;
                var e = new CiEleman { Ad = ad, Tur = t, Kesit = ks, I = i, J = j, Kafes = kafes, L = Math.Sqrt(dx * dx + dy * dy + dz * dz), Uc = new double[YdSay][], Wz = new double[YdSay] };
                el.Add(e); return e;
            }
            int no = 0;
            for (int f = 0; f <= ns; f++)
                for (int r = 0; r < 2; r++)
                    for (int L = 0; L < nl; L++)
                        Ekle("D" + (++no) + "-Dikme " + set.Dikme.Ad, CiElemanTuru.Dikme, set.Dikme, Nd(r, f, L), Nd(r, f, L + 1), false).LBurk = PlatAralik(L);
            // Çaprazlar: dış yüzde ilk ve son açıklıkta (ve her 5 açıklıkta bir) zikzak.
            no = 0;
            var caprazAciklik = new SortedSet<int> { 0, ns - 1 };
            for (int b = 4; b < ns - 1; b += 4) caprazAciklik.Add(b);
            foreach (int b in caprazAciklik)
                for (int k = 0; k < nk; k++)
                {
                    bool sagaYukari = (k % 2 == 0) == (b < ns / 2 || ns == 1);
                    int i = sagaYukari ? Id(1, b, k) : Id(1, b + 1, k), j = sagaYukari ? Id(1, b + 1, k + 1) : Id(1, b, k + 1);
                    Ekle("C" + (++no) + "-Çapraz " + set.Capraz.Ad, CiElemanTuru.Capraz, set.Capraz, i, j, true);
                }
            no = 0;
            for (int k = 1; k <= nk; k++)
                for (int b = 0; b < ns; b++)
                    for (int r = 0; r < 2; r++)
                        Ekle("B" + (++no) + "-Boyuna " + set.Boyuna.Ad, CiElemanTuru.Boyuna, set.Boyuna, Id(r, b, k), Id(r, b + 1, k), true);
            // Metal platformların yatay düzlemdeki diyafram etkisi: her açıklıkta platform düzleminde eşdeğer köşegen çubuk.
            // Birer atlamalı ankrajda ankrajsız düğümlerin cepheye dik yükü bu yolla komşu ankrajlara aktarılır.
            {
                CiKesit pk = CiKesit.Boru(48.3, 3.2); pk.Ad = "Platform diyaframı (eşdeğer)"; pk.KgM = 0;
                no = 0;
                for (int k = 1; k <= nk; k++)
                    for (int b = 0; b < ns; b++)
                        Ekle("P" + (++no) + "-Platform", CiElemanTuru.Platform, pk, (b + k) % 2 == 0 ? Id(0, b, k) : Id(1, b, k), (b + k) % 2 == 0 ? Id(1, b + 1, k) : Id(0, b + 1, k), true);
            }
            no = 0;
            var enine = new List<(CiEleman e, int f, int k)>();
            for (int f = 0; f <= ns; f++)
                for (int k = 1; k <= nk; k++)
                    enine.Add((Ekle("E" + (++no) + "-Çerçeve " + set.UstEnine.Ad, CiElemanTuru.Enine, set.UstEnine, Id(0, f, k), Id(1, f, k), false), f, k));

            // Ankraj borusu: platform dışındaki ankraj kotlarında iç ve dış dikmeyi birleştirir (dikmelere kelepçeli, rijit).
            no = 0;
            var platL = new HashSet<int>(plat);
            for (int f = 0; f <= ns; f++)
                foreach (int L in ankL)
                    if (!platL.Contains(L) && AnkrajVar(f, 1, nk, a.AnkrajAtlamali, ns))
                        Ekle("A" + (++no) + "-Ankraj borusu " + set.Boyuna.Ad, CiElemanTuru.Enine, set.Boyuna, Nd(0, f, L), Nd(1, f, L), false);
            // Ankraj kotunda cephe tarafı boyuna bağlantı borusu (ankrajları dikme düğümünde birleştirir).
            foreach (int L in ankL)
                if (!platL.Contains(L))
                    for (int b = 0; b < ns; b++)
                        for (int r = 0; r < 2; r++)
                            Ekle("A" + (++no) + "-Ankraj kuşağı " + set.Boyuna.Ad, CiElemanTuru.Boyuna, set.Boyuna, Nd(r, b, L), Nd(r, b + 1, L), true);

            // --- Yükler ---
            int nd = dg.Count * 6;
            var F = new double[YdSay][];
            for (int c = 0; c < YdSay; c++) F[c] = new double[nd];
            const double g = 9.81;
            double Pay(int f) => (f == 0 || f == ns) ? 0.5 : 1.0;   // çerçevenin boyuna yük payı (açıklık cinsinden)

            // G: eleman öz ağırlığı düğümlere; alt enine ve korkuluk ağırlığı düğüm yükü; platform + tekmelik enineye yayılı.
            foreach (var e in el)
            {
                double w = e.Kesit.KgM * g * e.L / 1000.0; // N
                F[0][e.I * 6 + 2] -= w / 2; F[0][e.J * 6 + 2] -= w / 2;
            }
            for (int f = 0; f <= ns; f++)
                for (int k = 1; k <= nk; k++)
                {
                    double altEnine = set.AltEnine.KgM * g * bs / 1000.0;
                    F[0][Id(0, f, k) * 6 + 2] -= altEnine / 2; F[0][Id(1, f, k) * 6 + 2] -= altEnine / 2;
                    F[0][Id(1, f, k) * 6 + 2] -= 2 * set.Korkuluk.KgM * g * ls / 1000.0 * Pay(f); // iki sıra korkuluk
                }
            foreach (var (e, f, k) in enine)
            {
                e.Wz[0] = -(a.PlatformKg + a.TekmelikKg) * g * Pay(f) / bs;                 // N/mm
                double q = a.ServisYukKnM2 * 1e-3 * ls * Pay(f);                            // N/mm (tam yük)
                if (k == nk) e.Wz[1] = -q;                                                 // çalışma katı %100
                else if (k == nk - 1) e.Wz[1] = -0.5 * q;                                  // alt kat %50
            }

            // Yatay çalışma yükü: açıklık başına düşey yükün %2,5'i (platform net genişliği bs − 6 cm), çalışma katında.
            double nAciklik = 0.025 * a.ServisYukKnM2 * (a.GenislikM - 0.06) * a.AciklikM * 1000.0; // N
            s.YatayCalismaKn = nAciklik * ns / 1000.0;
            for (int f = 0; f <= ns; f++)
                for (int r = 0; r < 2; r++)
                {
                    F[2][Id(r, f, nk) * 6 + 0] += nAciklik * Pay(f) / 2;
                    F[3][Id(r, f, nk) * 6 + 1] += nAciklik * Pay(f) / 2;
                }

            // Rüzgar (TS EN 12811-1 6.2.7): referans alan = doluluk × cephe alanı; çalışma katı ek anma alanı 0,40 m / 0,20 m.
            double lx = ns * a.AciklikM;
            s.ARefDik = a.DolulukOrani * lx * s.Hs; s.ARefPar = a.DolulukOrani * a.GenislikM * s.Hs;
            s.AEkSDik = 0.40 * lx * nk; s.AEkSPar = 0.40 * a.GenislikM * nk;
            s.AEkDDik = 0.20 * lx * nk; s.AEkDPar = 0.20 * a.GenislikM * nk;
            var rsK = new CiRuzgarSatiri[nk + 1];
            for (int k = nk; k >= 1; k--)
            {
                double qd = a.RuzgarTabanKnM2 + a.RuzgarArtisKnM2M * k * a.KatYukM;
                var rs = new CiRuzgarSatiri
                {
                    Kat = k, Qs = a.ServisRuzgarKnM2, Qd = qd,
                    FsDik = a.Cf * a.ServisRuzgarKnM2 * (s.ARefDik + s.AEkSDik) / nk,
                    FsPar = a.Cf * a.CsPar * a.ServisRuzgarKnM2 * s.ARefPar / nk,
                    FdDik = a.Cf * qd * (a.CsDik * s.ARefDik + s.AEkDDik) / nk,
                    FdPar = a.Cf * a.CsPar * qd * s.ARefPar / nk
                };
                s.Ruzgar.Add(rs); rsK[k] = rs;
            }
            // Rüzgâr kuvveti iskele yüksekliği boyunca yayılı etkir: her düğüm kotuna yük yüksekliği (komşu kotlara yarı mesafe) oranında
            // dağıtılır; toplam, platform katı başına hesaplanan kuvvetlerin toplamına eşittir. Cepheye dik kuvvet iki sıraya eşit paylaşılır.
            {
                var trib = new double[nl + 1]; double topT = 0;
                for (int L = 1; L <= nl; L++) { trib[L] = ((L < nl ? zl[L + 1] : zl[L]) - zl[L - 1]) / 2; topT += trib[L]; }
                for (int L = 1; L <= nl; L++)
                {
                    int kk = nk; for (int k = 1; k <= nk; k++) if (zl[plat[k]] >= zl[L] - 1e-6) { kk = k; break; }
                    CiRuzgarSatiri rs = rsK[kk]; double oran = trib[L] / topT * nk;
                    for (int f = 0; f <= ns; f++)
                    {
                        double pay = Pay(f) / ns * oran;
                        for (int r = 0; r < 2; r++)
                        {
                            F[5][Nd(r, f, L) * 6 + 1] += rs.FsDik * 1000 * pay / 2;
                            F[7][Nd(r, f, L) * 6 + 1] += rs.FdDik * 1000 * pay / 2;
                            F[4][Nd(r, f, L) * 6 + 0] += rs.FsPar * 1000 * pay / 2;
                            F[6][Nd(r, f, L) * 6 + 0] += rs.FdPar * 1000 * pay / 2;
                        }
                    }
                }
            }

            // --- Çözüm ---
            double[][] U = Coz(dg, el, F, a.E, out double[][] tepki);
            s.Dugumler = dg; s.Elemanlar = el;

            // Kombinasyonlar: G+Q ± yatay etki (işaret çift yönlü; en elverişsizi alınır).
            var komb = new List<(string ad, bool ruzgar, double[] k)>();
            komb.Add((KombAd[0], false, Kat(1, 1)));
            for (int c = 2; c < YdSay; c++)
                foreach (double isaret in new[] { 1.0, -1.0 })
                {
                    double[] kk = Kat(1, 1); kk[c] = isaret;
                    komb.Add((KombAd[c - 1], c >= 4, kk));
                }
            double[] Kat(double gk, double qk) { var k = new double[YdSay]; k[0] = gk; k[1] = qk; return k; }

            double sigA = a.Fy, sigEm = 0.6 * sigA, tauEm = sigEm / Math.Sqrt(3.0);
            double lambdaP = Math.Sqrt(2 * Math.PI * Math.PI * a.E / sigA);
            double SigBem(double lam)
            {
                if (lam >= lambdaP) return Math.PI * Math.PI * a.E / (2.5 * lam * lam);
                double o = lam / lambdaP, n = Math.Max(1.67, 1.5 + 1.2 * o - 0.2 * o * o * o);
                return (1 - 0.5 * o * o) * sigA / n;
            }

            double maksOran = 0; string maksEl = "";
            void Not(double oran, string ad) { if (oran > maksOran) { maksOran = oran; maksEl = ad; } }

            foreach (var e in el)
            {
                if (e.Tur == CiElemanTuru.Platform) continue;
                CiKontrolSatiri enB = null, enC = null, enE = null, enK = null;
                double lam = (e.LBurk > 0 ? e.LBurk : e.L) / e.Kesit.IMin, sbem = SigBem(lam);
                foreach (var (ad, ruzgar, kk) in komb)
                {
                    var u = new double[12]; double wz = 0;
                    for (int c = 0; c < YdSay; c++)
                    {
                        if (kk[c] == 0) continue;
                        for (int i = 0; i < 12; i++) u[i] += kk[c] * e.Uc[c][i];
                        wz += kk[c] * e.Wz[c];
                    }
                    double carp = ruzgar ? 1.15 : 1.0;
                    double N = -u[0];                                   // + çekme
                    double my = Math.Max(Math.Abs(u[4]), Math.Abs(u[10])); // düşey düzlem eğilmesi (güçlü)
                    if (Math.Abs(wz) > 1e-12)
                    {
                        double xs = -u[2] / wz;
                        if (xs > 0 && xs < e.L) my = Math.Max(my, Math.Abs(u[4] + xs * u[2] + wz * xs * xs / 2));
                    }
                    double mz = Math.Max(Math.Abs(u[5]), Math.Abs(u[11]));
                    double v = Math.Max(Math.Max(Math.Abs(u[2]), Math.Abs(u[8])), Math.Max(Math.Abs(u[1]), Math.Abs(u[7])));
                    double sbx = my / e.Kesit.WGuclu, sby = mz / e.Kesit.WZayif;

                    if (N < -1e-6 && e.Tur != CiElemanTuru.Enine)
                    {
                        double seb = -N / e.Kesit.A;
                        double sigE = Math.PI * Math.PI * a.E / (2.5 * lam * lam);
                        double buyut = seb / sbem > 0.15 ? 0.85 / Math.Max(0.05, 1 - seb / (sigE * carp)) : 1.0;
                        double oran = Math.Max(seb / sbem + buyut * (sbx + sby) / sigEm, seb / sigEm + (sbx + sby) / sigEm);
                        if (enB == null || oran / carp > enB.Oran / enB.Sinir)
                            enB = new CiKontrolSatiri { Eleman = e.Ad, Komb = ad, N = N / 1000, Mx = my / 1000, My = mz / 1000, SigEb = seb, SigBem = sbem * carp, SigBx = sbx, SigBy = sby, SigB = sigEm, Oran = oran, Sinir = carp, Lambda = lam };
                    }
                    if (N > 1e-6 && e.Tur != CiElemanTuru.Enine)
                    {
                        double sig = N / e.Kesit.A;
                        if (enC == null || sig / carp > enC.Sig / (enC.SigEm / sigEm))
                            enC = new CiKontrolSatiri { Eleman = e.Ad, Komb = ad, Deger = N / 1000, A = e.Kesit.A, Sig = sig, SigEm = sigEm * carp };
                    }
                    if (e.Tur == CiElemanTuru.Enine)
                    {
                        double sig = sbx + sby + Math.Abs(N) / e.Kesit.A;
                        if (enE == null || sig / carp > enE.Sig / (enE.SigEm / sigEm))
                            enE = new CiKontrolSatiri { Eleman = e.Ad, Komb = ad, Deger = my / 1000, W = e.Kesit.WGuclu, Sig = sig, SigEm = sigEm * carp };
                    }
                    double tau = v / (e.Kesit.A / 2);
                    if (enK == null || tau / carp > enK.Sig / (enK.SigEm / tauEm))
                        enK = new CiKontrolSatiri { Eleman = e.Ad, Komb = ad, Deger = v / 1000, Sig = tau, SigEm = tauEm * carp };
                }
                if (enB != null)
                {
                    enB.LambdaUygun = lam <= 250; enB.Uygun = enB.Oran < enB.Sinir && enB.LambdaUygun;
                    s.Burkulma.Add(enB); Not(enB.Oran / enB.Sinir, e.Ad);
                    if (!enB.LambdaUygun) Not(lam / 250, e.Ad);
                    if (e.Tur == CiElemanTuru.Dikme) s.MaksDikmeKn = Math.Max(s.MaksDikmeKn, -enB.N);
                }
                if (enC != null) { enC.Uygun = enC.Sig < enC.SigEm; s.Cekme.Add(enC); Not(enC.Sig / enC.SigEm, e.Ad); }
                if (enE != null) { enE.Uygun = enE.Sig < enE.SigEm; s.Egilme.Add(enE); Not(enE.Sig / enE.SigEm, e.Ad); }
                if (enK != null) { enK.Uygun = enK.Sig < enK.SigEm; s.Kesme.Add(enK); Not(enK.Sig / enK.SigEm, e.Ad); }
            }

            // Korkuluk: TS EN 12811-1 6.2.5.1 — açıklık ortasında 0,30 kN tekil yük.
            {
                double m = 0.30 * 1000 * ls / 4;
                double sig = m / set.Korkuluk.WGuclu;
                var k = new CiKontrolSatiri { Eleman = "K-Korkuluk " + set.Korkuluk.Ad, Komb = "0,30 kN tekil", Deger = m / 1000, W = set.Korkuluk.WGuclu, Sig = sig, SigEm = sigEm, Uygun = sig < sigEm };
                s.Egilme.Add(k); Not(sig / sigEm, k.Eleman);
            }

            // Ankraj: cephe tarafı düğümlerinde cepheye dik tepki (çekme/basınç mutlak değeri).
            for (int f = 0; f <= ns; f++)
                foreach (int L in ankL)
                {
                    if (!AnkrajVar(f, 1, nk, a.AnkrajAtlamali, ns)) continue;
                    int id = Nd(0, f, L); double en = 0; string enAd = KombAd[0];
                    foreach (var (ad, _, kk) in komb)
                    {
                        double r = 0;
                        for (int c = 0; c < YdSay; c++) r += kk[c] * tepki[c][id * 6 + 1];
                        if (Math.Abs(r) > en) { en = Math.Abs(r); enAd = ad; }
                    }
                    var st = new CiAnkrajSatiri { Dugum = id + 1, Komb = enAd, Cekme = en / 1000, Kapasite = a.AnkrajKapasiteKn, Uygun = en / 1000 < a.AnkrajKapasiteKn };
                    s.Ankraj.Add(st); s.MaksAnkrajKn = Math.Max(s.MaksAnkrajKn, st.Cekme); Not(st.Cekme / st.Kapasite, "Ankraj düğüm " + st.Dugum);
                }
            for (int f = 0; f <= ns; f++)
                for (int r = 0; r < 2; r++)
                    foreach (var (_, _, kk) in komb)
                    {
                        double rz = 0;
                        for (int c = 0; c < YdSay; c++) rz += kk[c] * tepki[c][Id(r, f, 0) * 6 + 2];
                        s.MaksTabanKn = Math.Max(s.MaksTabanKn, rz / 1000);
                    }

            s.MaksOran = maksOran; s.MaksEleman = maksEl; s.Yeterli = maksOran < 1.0;
            return s;
        }

        // ------------------------------------------------------------------ 3B çubuk çözücü
        private static double[][] Coz(List<CiDugum> dg, List<CiEleman> el, double[][] F, double E, out double[][] tepki)
        {
            int nd = dg.Count * 6, ny = F.Length;
            var harita = new int[nd]; int ns = 0;
            for (int i = 0; i < nd; i++) harita[i] = dg[i / 6].Tutulu[i % 6] ? -1 : ns++;
            var K = new double[ns][];
            for (int i = 0; i < ns; i++) K[i] = new double[i + 1]; // alt üçgen
            var Kg = new List<(CiEleman e, double[,] k, double[,] T, int[] dof)>(el.Count);
            double G = E / 2.6;
            var yuk = new double[ny][];
            for (int c = 0; c < ny; c++) yuk[c] = (double[])F[c].Clone();

            foreach (var e in el)
            {
                var a = dg[e.I]; var b = dg[e.J];
                double[] x = { (b.X - a.X) / e.L, (b.Y - a.Y) / e.L, (b.Z - a.Z) / e.L };
                double[] y, z;
                if (Math.Abs(x[2]) > 0.999) { y = new[] { 0.0, 1.0, 0.0 }; z = Capraz(x, y); }
                else { y = Birim(Capraz(new[] { 0.0, 0.0, 1.0 }, x)); z = Capraz(x, y); }
                var T = new double[12, 12];
                for (int blk = 0; blk < 4; blk++)
                    for (int j = 0; j < 3; j++) { T[blk * 3 + 0, blk * 3 + j] = x[j]; T[blk * 3 + 1, blk * 3 + j] = y[j]; T[blk * 3 + 2, blk * 3 + j] = z[j]; }
                var k = new double[12, 12];
                double L = e.L, ea = E * e.Kesit.A / L;
                Ata(k, 0, 0, ea); Ata(k, 0, 6, -ea); Ata(k, 6, 6, ea);
                if (!e.Kafes)
                {
                    double eiz = E * e.Kesit.IZayif, eiy = E * e.Kesit.IGuclu, gj = G * e.Kesit.J / L;
                    Ata(k, 3, 3, gj); Ata(k, 3, 9, -gj); Ata(k, 9, 9, gj);
                    // x-y düzlemi (v, θz)
                    Ata(k, 1, 1, 12 * eiz / (L * L * L)); Ata(k, 1, 5, 6 * eiz / (L * L)); Ata(k, 1, 7, -12 * eiz / (L * L * L)); Ata(k, 1, 11, 6 * eiz / (L * L));
                    Ata(k, 5, 5, 4 * eiz / L); Ata(k, 5, 7, -6 * eiz / (L * L)); Ata(k, 5, 11, 2 * eiz / L);
                    Ata(k, 7, 7, 12 * eiz / (L * L * L)); Ata(k, 7, 11, -6 * eiz / (L * L)); Ata(k, 11, 11, 4 * eiz / L);
                    // x-z düzlemi (w, θy)
                    Ata(k, 2, 2, 12 * eiy / (L * L * L)); Ata(k, 2, 4, -6 * eiy / (L * L)); Ata(k, 2, 8, -12 * eiy / (L * L * L)); Ata(k, 2, 10, -6 * eiy / (L * L));
                    Ata(k, 4, 4, 4 * eiy / L); Ata(k, 4, 8, 6 * eiy / (L * L)); Ata(k, 4, 10, 2 * eiy / L);
                    Ata(k, 8, 8, 12 * eiy / (L * L * L)); Ata(k, 8, 10, 6 * eiy / (L * L)); Ata(k, 10, 10, 4 * eiy / L);
                }
                var dof = new int[12];
                for (int i = 0; i < 6; i++) { dof[i] = e.I * 6 + i; dof[6 + i] = e.J * 6 + i; }
                // Kg = Tᵀ k T
                var kT = new double[12, 12];
                for (int i = 0; i < 12; i++) for (int j = 0; j < 12; j++) { double t = 0; for (int m = 0; m < 12; m++) t += k[i, m] * T[m, j]; kT[i, j] = t; }
                for (int i = 0; i < 12; i++)
                {
                    int gi = harita[dof[i]]; if (gi < 0) continue;
                    for (int j = 0; j < 12; j++)
                    {
                        int gj2 = harita[dof[j]]; if (gj2 < 0 || gj2 > gi) continue;
                        double t = 0; for (int m = 0; m < 12; m++) t += T[m, i] * kT[m, j];
                        K[gi][gj2] += t;
                    }
                }
                Kg.Add((e, k, T, dof));
                // Yayılı yük eşdeğer düğüm yükleri (yerel z).
                for (int c = 0; c < ny; c++)
                {
                    double w = e.Wz[c]; if (w == 0) continue;
                    double[] fl = new double[12];
                    fl[2] = w * L / 2; fl[4] = -w * L * L / 12; fl[8] = w * L / 2; fl[10] = w * L * L / 12;
                    for (int i = 0; i < 12; i++) { double t = 0; for (int m = 0; m < 12; m++) t += T[m, i] * fl[m]; yuk[c][dof[i]] += t; }
                }
            }
            // Dönme serbestliği yalnız kafes elemanlara bağlı düğüm kalmasın diye küçük yay (sayısal kararlılık).
            for (int i = 0; i < ns; i++) if (K[i][i] < 1e-6) K[i][i] = 1e-6;

            // Cholesky (alt üçgen, yerinde).
            for (int j = 0; j < ns; j++)
            {
                double[] kj = K[j]; double d = kj[j];
                for (int m = 0; m < j; m++) d -= kj[m] * kj[m];
                if (d <= 0) throw new InvalidOperationException("Cephe iskelesi çubuk modeli kararsız (rijitlik matrisi pozitif tanımlı değil).");
                d = Math.Sqrt(d); kj[j] = d;
                for (int i = j + 1; i < ns; i++)
                {
                    double[] ki = K[i]; double t = ki[j];
                    for (int m = 0; m < j; m++) t -= ki[m] * kj[m];
                    ki[j] = t / d;
                }
            }
            var U = new double[ny][]; tepki = new double[ny][];
            for (int c = 0; c < ny; c++)
            {
                var bv = new double[ns];
                for (int i = 0; i < nd; i++) if (harita[i] >= 0) bv[harita[i]] = yuk[c][i];
                for (int i = 0; i < ns; i++) { double t = bv[i]; double[] ki = K[i]; for (int m = 0; m < i; m++) t -= ki[m] * bv[m]; bv[i] = t / ki[i]; }
                for (int i = ns - 1; i >= 0; i--) { double t = bv[i]; for (int m = i + 1; m < ns; m++) t -= K[m][i] * bv[m]; bv[i] = t / K[i][i]; }
                var u = new double[nd];
                for (int i = 0; i < nd; i++) if (harita[i] >= 0) u[i] = bv[harita[i]];
                U[c] = u;
                var r = new double[nd];
                foreach (var (e, k, T, dof) in Kg)
                {
                    var ul = new double[12];
                    for (int i = 0; i < 12; i++) { double t = 0; for (int m = 0; m < 12; m++) t += T[i, m] * u[dof[m]]; ul[i] = t; }
                    var fl = new double[12];
                    for (int i = 0; i < 12; i++) { double t = 0; for (int m = 0; m < 12; m++) t += k[i, m] * ul[m]; fl[i] = t; }
                    double w = e.Wz[c];
                    if (w != 0) { fl[2] -= w * e.L / 2; fl[4] += w * e.L * e.L / 12; fl[8] -= w * e.L / 2; fl[10] -= w * e.L * e.L / 12; }
                    e.Uc[c] = fl;
                    for (int i = 0; i < 12; i++) { double t = 0; for (int m = 0; m < 12; m++) t += T[m, i] * fl[m]; r[dof[i]] += t; }
                }
                for (int i = 0; i < nd; i++) r[i] -= F[c][i];
                tepki[c] = r; // tutulu serbestliklerde mesnet tepkisi; serbestlerde ≈ 0 (denge artığı)
            }
            return U;
        }

        private static void Ata(double[,] k, int i, int j, double v) { k[i, j] = v; k[j, i] = v; }
        private static double[] Capraz(double[] a, double[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        private static double[] Birim(double[] a) { double n = Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]); return new[] { a[0] / n, a[1] / n, a[2] / n }; }
    }
}
