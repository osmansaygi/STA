// Kalıp iskelesi hesap çekirdeği (AutoCAD'den bağımsız; tools/KalipIskelesi20261210/Test ile sınanır).
// Esas: ÇŞB "Betonarme Bina İnşaatında Kullanılacak Kalıpların ve Taşıyıcı Kalıp İskelelerinin Tasarım, Hesap ve
// Yapım Esasları" Tebliğ taslağı (2020) — docs/kalip-iskelesi/ARASTIRMA.md. Birimler: kN, m; kesit değerleri mm.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ST4PlanIdCiz
{
    public enum KalipSistemi { Endustriyel = 0, Ahsap = 1 }

    /// <summary>Eğilme elemanı (levha şeridi, ızgara kirişi, taşıyıcı kiriş, kuşak). Dayanımlar karakteristik (MPa).</summary>
    public sealed class KiKesit
    {
        public string Ad;
        public double A, I, W;          // mm², mm⁴, mm³
        public double E, Fm, Fv;        // MPa (karakteristik)
        /// <summary>Üretici izin değerleri (varsa ayrıca sınırlar): kNm, kN, kNm².</summary>
        public double MIzin, VIzin, EIIzin;
        public double KgM;              // birim ağırlık (bilgi)
        public double BCm = 8.0;        // planda görünen genişlik (cm)

        public static KiKesit Dikdortgen(string ad, double bMm, double hMm, double e, double fm, double fv)
            => new KiKesit { Ad = ad, BCm = bMm / 10.0, A = bMm * hMm, I = bMm * hMm * hMm * hMm / 12.0, W = bMm * hMm * hMm / 6.0, E = e, Fm = fm, Fv = fv };

        /// <summary>1 m genişlikte levha şeridi.</summary>
        public static KiKesit Levha(string ad, double tMm, double e, double fm, double fv)
            => Dikdortgen(ad, 1000.0, tMm, e, fm, fv);

        public static KiKesit H20()
            => new KiKesit { Ad = "H20", BCm = 8.0, A = 9640, I = 4570e4, W = 457e3, E = 10000, Fm = 30, Fv = 3, MIzin = 5.0, VIzin = 11.0, EIIzin = 450.0, KgM = 5.2 };

        public static KiKesit CiftUpn80()
            => new KiKesit { Ad = "2UPN 80", BCm = 9.0, A = 2211, I = 212.24e4, W = 53.06e3, E = 200000, Fm = 235, Fv = 141, KgM = 17.3 };

        public KiKesit Kopya() => (KiKesit)MemberwiseClone();
    }

    /// <summary>Sürekli kirişte (≥ 3 açıklık) izin verilen açıklık ve hangi koşulun belirlediği.</summary>
    public struct KiAciklik
    {
        public double Egilme, Sehim, Kesme, Mesnet, Sinir; // m (Mesnet/Sinir yoksa +∞)
        public double Secilen;                             // m (5 cm'e aşağı yuvarlanmış)
        public string Belirleyen;
    }

    public sealed class KalipIskelesiAyar
    {
        public KalipSistemi Sistem = KalipSistemi.Endustriyel;
        // Yükler
        public double GammaBeton = 25.0;      // kN/m³ (beton + donatı)
        public double Q = 2.5;                // kN/m² hareketli
        public double GKalip = 0.40;          // kN/m² kalıp öz ağırlığı
        public double MinToplam = 5.0;        // kN/m²
        public double GK = 2.0;               // güvenlik katsayısı
        public double DikmeArtirma = 1.10;    // dikme yükü artırması
        public double SehimOrani = 240.0;     // L / 240
        // Yanal basınç
        public double DokumHizi = 2.0;        // R, m/saat
        public double Sicaklik = 20.0;        // T, °C
        public double RuzgarQ = 1.10;         // kN/m²
        public double RuzgarC = 1.2;
        // Elemanlar
        public KiKesit Levha, Izgara, Tasiyici;      // döşeme/kiriş tabanı
        public KiKesit KolonDikey, Kusak;            // kolon-perde / kiriş yanı
        public string DikmeAd = "Teleskopik çelik dikme (TS EN 1065)";
        public double DikmeNd = 20.0;                // kN (dayanım; GK'ya bölünür)
        public string KuleAd = "Kule (masa) tipi iskele";
        public double KuleNd = 40.0;                 // kN ayak başına
        public double TeleskopikMaksH = 4.0;         // m; üstü kule tipi
        // Ahşap dikme (Ahsap sisteminde)
        public double AhsapDikmeKenarMm = 100.0;     // kare kesit
        public double AhsapFc = 16.0, AhsapE = 4700.0; // C14 (MPa)
        public string AhsapSinif = "C14";
        public double AhsapBagAraligi = 3.0;         // m; dikme serbest boyu bunu aşarsa yatay bağ
        public string GergiAd = "DW15 gergi çubuğu";
        public double GergiNEm = 90.0;               // kN (izin verilen)
        public string PayandaAd = "Ayarlı çelik payanda";
        public double PayandaNEm = 10.0;             // kN (izin verilen)
        // Uygulama üst sınırları (m)
        public double MaksIzgaraAralik = 0.50, MaksTasiyiciAralik = 1.50, MaksDikmeAralik = 1.50;
        public double MaksKolonDikeyAralik = 0.40, MaksKusakAralik = 1.00, MaksGergiAralik = 1.20;
        public double KenarPayi = 0.30;              // m; ilk taşıyıcı hat / ilk dikme kenar mesafesi (en çok)
        // Ahşap taşıyıcı iskele yasağı (Tebliğ 5(2))
        public double AhsapAlanSiniriM2 = 500.0;

        public bool Ahsap => Sistem == KalipSistemi.Ahsap;
        /// <summary>Ahşap kalıp + çelik dikme (karma): 500 m² üstü binalarda ahşap taşıyıcı iskele yasağı için.</summary>
        public bool CelikDikme;
        public bool AhsapDikme => Ahsap && !CelikDikme;
        public bool Karma => Ahsap && CelikDikme;

        /// <summary>EN 338 ahşap sınıfı: fm, fc0, fv, E0,05 (MPa).</summary>
        public static bool AhsapSinifDegerleri(string sinif, out double fm, out double fc, out double fv, out double e)
        {
            switch ((sinif ?? "").Trim().ToUpperInvariant())
            {
                case "C16": fm = 16; fc = 17; fv = 3.2; e = 5400; return true;
                case "C18": fm = 18; fc = 18; fv = 3.4; e = 6000; return true;
                case "C24": fm = 24; fc = 21; fv = 4.0; e = 7400; return true;
                case "C14": fm = 14; fc = 16; fv = 3.0; e = 4700; return true;
            }
            fm = 14; fc = 16; fv = 3.0; e = 4700; return false;
        }

        public static KalipIskelesiAyar Varsayilan(KalipSistemi sistem, string ahsapSinif = "C14", double levhaMm = 0, bool celikDikme = false)
        {
            var a = new KalipIskelesiAyar { Sistem = sistem };
            if (sistem == KalipSistemi.Endustriyel)
            {
                double t = levhaMm > 0 ? levhaMm : 18;
                a.GKalip = 0.40;
                a.Levha = KiKesit.Levha("Plywood " + t.ToString("0", CultureInfo.InvariantCulture) + " mm", t, 8000, 30, 3);
                a.Izgara = KiKesit.H20();
                a.Tasiyici = KiKesit.H20();
                a.KolonDikey = KiKesit.H20();
                a.Kusak = KiKesit.CiftUpn80();
            }
            else
            {
                AhsapSinifDegerleri(ahsapSinif, out double fm, out double fc, out double fv, out double e);
                double t = levhaMm > 0 ? levhaMm : 24;
                a.AhsapSinif = (ahsapSinif ?? "C14").ToUpperInvariant();
                a.AhsapFc = fc; a.AhsapE = e;
                a.GKalip = 0.50;
                a.Levha = Math.Abs(t - 24) < 0.5
                    ? KiKesit.Levha("Kalıp tahtası 2,4 cm (" + a.AhsapSinif + ")", 24, e, fm, fv)
                    : KiKesit.Levha("Plywood " + t.ToString("0", CultureInfo.InvariantCulture) + " mm", t, 8000, 30, 3);
                a.Izgara = KiKesit.Dikdortgen("5x10 kadron (" + a.AhsapSinif + ")", 50, 100, e, fm, fv);
                a.Tasiyici = KiKesit.Dikdortgen("10x10 kadron (" + a.AhsapSinif + ")", 100, 100, e, fm, fv);
                a.KolonDikey = KiKesit.Dikdortgen("5x10 kadron (" + a.AhsapSinif + ")", 50, 100, e, fm, fv);
                a.Kusak = KiKesit.Dikdortgen("2x5x10 kadron kuşak (" + a.AhsapSinif + ")", 100, 100, e, fm, fv);
                a.DikmeAd = "10x10 ahşap dikme (" + a.AhsapSinif + ")";
                a.GergiAd = "Ø16 saplama (S235)";
                a.GergiNEm = 157.0 * 235.0 / 2.0 / 1000.0; // diş dibi alanı × fy / GK
                a.PayandaAd = "10x10 ahşap payanda";
                a.PayandaNEm = 0; // boya göre hesaplanır
                a.MaksIzgaraAralik = 0.50; a.MaksTasiyiciAralik = 1.20; a.MaksDikmeAralik = 1.00;
                a.MaksKolonDikeyAralik = 0.40; a.MaksKusakAralik = 0.80; a.MaksGergiAralik = 0.80;
                a.TeleskopikMaksH = 5.0; // ahşap dikme: üstünde uyarı
                if (celikDikme)
                {
                    var c = new KalipIskelesiAyar();
                    a.CelikDikme = true;
                    a.DikmeAd = c.DikmeAd; a.TeleskopikMaksH = c.TeleskopikMaksH;
                    a.PayandaAd = c.PayandaAd; a.PayandaNEm = c.PayandaNEm;
                }
            }
            return a;
        }
    }

    public sealed class KiDosemeSonuc
    {
        public double TCm, HM;                 // döşeme kalınlığı, kalıp altı yükseklik
        public double G, P;                    // kN/m²
        public KiAciklik Izgara, Tasiyici, Dikme; // a1: ızgara aralığı, a2: taşıyıcı aralığı, a3: dikme aralığı
        public double A1 => Izgara.Secilen;
        public double A2 => Tasiyici.Secilen;
        public double A3 => Dikme.Secilen;
        public string DikmeAd; public bool Kule;
        public double NDikme, NEm;             // kN
        public double DikmeBoyu, EtkinBoy; public int BagSayisi;
        public int AltKatSayisi = 1;           // n
        public List<string> Uyarilar = new List<string>();
        public bool Yeterli => NDikme <= NEm + 1e-6 && Uyarilar.Count == 0;
    }

    public sealed class KiKirisSonuc
    {
        public double BCm, HCm, TDosemeCm, HM;     // kesit, bitişik döşeme, kalıp altı yükseklik
        public double G, P;
        public KiAciklik TabanIzgara;              // enine ızgara aralığı (kiriş boyunca)
        public double TasiyiciAcikligi;            // iki boyuna taşıyıcı arası (m)
        public double IzgaraOran;                  // enine ızgara kullanım oranı (≤ 1)
        public string EnineAd;                     // enine ızgara kesiti
        public KiAciklik Dikme;                    // kiriş boyunca dikme (çift) aralığı
        public string DikmeAd; public bool Kule;
        public double NDikme, NEm, DikmeBoyu, EtkinBoy; public int BagSayisi;
        public double YanYukseklik, PYan;          // m, kN/m²
        public KiAciklik YanDikey;                 // yan kalıp dikey kiriş aralığı
        public int GergiSira; public double GergiAralik, NGergi;
        public List<string> Uyarilar = new List<string>();
        public bool Yeterli => NDikme <= NEm + 1e-6 && IzgaraOran <= 1.0 + 1e-6 && Uyarilar.Count == 0;
    }

    public sealed class KiKolonSonuc
    {
        public double BCm, HCm, YukseklikM;        // kesit (perdede H = uzunluk), kalıp yüksekliği
        public bool Perde;
        public double PMaks, PFormul, PHidro;
        public KiAciklik Dikey, Kusak, Gergi;      // dikey kiriş aralığı, kuşak aralığı, gergi aralığı
        public int KusakAdet;
        public double NGergi;                      // kN
        public int PayandaUzun, PayandaKisa;       // her yüz için
        public double NPayanda, NPayandaEm, PayandaBoy, PayandaTaban, PayandaYukseklik;
        public List<string> Uyarilar = new List<string>();
        public bool Yeterli => NGergi <= GergiNEmKullanilan + 1e-6 && NPayanda <= NPayandaEm + 1e-6 && Uyarilar.Count == 0;
        public double GergiNEmKullanilan;
    }

    public static class KalipIskelesiHesap
    {
        private const double Eps = 1e-9;

        /// <summary>5 cm'e aşağı yuvarlar (en az 0,10 m).</summary>
        public static double Yuvarla(double m) => Math.Max(0.10, Math.Floor(m * 20.0 + 1e-6) / 20.0);

        /// <summary>Taze beton yanal basıncı (kPa): P = 8,5 + 950·R/(T+18) ≤ γ·h.</summary>
        public static double YanalBasinc(KalipIskelesiAyar a, double hM, out double formul, out double hidro)
        {
            formul = 8.5 + 950.0 * a.DokumHizi / (a.Sicaklik + 18.0);
            hidro = a.GammaBeton * Math.Max(0, hM);
            return Math.Min(formul, hidro);
        }

        /// <summary>
        /// Sürekli kiriş açıklığı (m). w: kN/m. Eğilme M = wL²/10, sehim Δ = wL⁴/(145EI) ≤ L/oran, kesme V = 0,6wL (τ = 1,5V/A),
        /// mesnet tepkisi 1,1wL ≤ nMesnet (kN; 0 = yok). Üretici izin değerleri varsa ayrıca sınırlar.
        /// </summary>
        public static KiAciklik Aciklik(KiKesit k, double wKNm, KalipIskelesiAyar a, double nMesnetKN = 0, double ustSinirM = 0)
        {
            double w = Math.Max(wKNm, Eps); // kN/m = N/mm
            double fb = k.Fm / a.GK, fv = k.Fv / a.GK;
            var r = new KiAciklik
            {
                Egilme = 3.16 * Math.Sqrt(fb * k.W / w) / 1000.0,
                Sehim = Math.Pow(145.0 / a.SehimOrani, 1.0 / 3.0) * Math.Pow(k.E * k.I / w, 1.0 / 3.0) / 1000.0,
                Kesme = fv * k.A / (0.9 * w) / 1000.0,
                Mesnet = nMesnetKN > 0 ? nMesnetKN / (a.DikmeArtirma * w) : double.PositiveInfinity,
                Sinir = ustSinirM > 0 ? ustSinirM : double.PositiveInfinity
            };
            if (k.MIzin > 0) r.Egilme = Math.Min(r.Egilme, Math.Sqrt(10.0 * k.MIzin / w));
            if (k.VIzin > 0) r.Kesme = Math.Min(r.Kesme, k.VIzin / (0.6 * w));
            if (k.EIIzin > 0) r.Sehim = Math.Min(r.Sehim, Math.Pow(145.0 / a.SehimOrani, 1.0 / 3.0) * Math.Pow(k.EIIzin / w, 1.0 / 3.0));
            double min = r.Egilme; r.Belirleyen = "eğilme";
            if (r.Sehim < min) { min = r.Sehim; r.Belirleyen = "sehim"; }
            if (r.Kesme < min) { min = r.Kesme; r.Belirleyen = "kesme"; }
            if (r.Mesnet < min) { min = r.Mesnet; r.Belirleyen = "mesnet yükü"; }
            if (r.Sinir < min) { min = r.Sinir; r.Belirleyen = "uygulama sınırı"; }
            r.Secilen = Yuvarla(min);
            return r;
        }

        /// <summary>Ahşap dikme emniyetli yükü (kN), Tebliğ Denk. 5a–b: kare kesit kenarı d (mm), etkin boy le (m).</summary>
        public static double AhsapDikmeNEm(double dMm, double leM, double fcK, double e, double gk)
        {
            double oran = leM * 1000.0 / dMm;
            if (oran > 50.0) return 0; // narinlik sınırı
            double fcs = fcK / gk;
            double fce = 0.822 * e / (oran * oran);
            double alfa = fce / fcs;
            double c = (1.0 + alfa) / 1.6;
            double cp = c - Math.Sqrt(Math.Max(0, c * c - alfa / 0.8));
            return cp * fcs * dMm * dMm / 1000.0;
        }

        /// <summary>Dikme seçimi: ad, emniyetli yük, serbest boy / yatay bağ sayısı.</summary>
        private static void DikmeSec(KalipIskelesiAyar a, double boyM, List<string> uyari,
            out string ad, out bool kule, out double nEm, out double etkin, out int bag)
        {
            kule = false; bag = 0; etkin = boyM;
            if (a.AhsapDikme)
            {
                ad = a.DikmeAd;
                bag = Math.Max(0, (int)Math.Ceiling(boyM / a.AhsapBagAraligi - 1e-6) - 1);
                etkin = boyM / (bag + 1);
                nEm = AhsapDikmeNEm(a.AhsapDikmeKenarMm, etkin, a.AhsapFc, a.AhsapE, a.GK);
                if (boyM > a.TeleskopikMaksH + 1e-6)
                    uyari.Add(string.Format(CultureInfo.InvariantCulture,
                        "Kalıp altı yükseklik {0:0.00} m: eksiz ahşap dikme için fazla; çelik kule tipi iskele kullanılmalı.", boyM));
                return;
            }
            if (boyM > a.TeleskopikMaksH + 1e-6) { kule = true; ad = a.KuleAd; nEm = a.KuleNd / a.GK; }
            else { ad = a.DikmeAd; nEm = a.DikmeNd / a.GK; }
        }

        private static double Toplam(KalipIskelesiAyar a, double g) => Math.Max(g + a.Q, a.MinToplam);

        public static KiDosemeSonuc Doseme(KalipIskelesiAyar a, double tCm, double hM,
            double altKapasiteKNm2 = 0)
        {
            var s = new KiDosemeSonuc { TCm = tCm, HM = hM };
            s.G = a.GammaBeton * tCm / 100.0 + a.GKalip;
            s.P = Toplam(a, s.G);
            DikmeSec(a, hM, s.Uyarilar, out s.DikmeAd, out s.Kule, out s.NEm, out s.EtkinBoy, out s.BagSayisi);
            s.DikmeBoyu = hM;
            s.Izgara = Aciklik(a.Levha, s.P * 1.0, a, 0, a.MaksIzgaraAralik);
            s.Tasiyici = Aciklik(a.Izgara, s.P * s.A1, a, 0, a.MaksTasiyiciAralik);
            s.Dikme = Aciklik(a.Tasiyici, s.P * s.A2, a, s.NEm, a.MaksDikmeAralik);
            s.NDikme = a.DikmeArtirma * s.P * s.A2 * s.A3;
            if (s.NEm <= 0) s.Uyarilar.Add("Dikme narinliği sınırı aşıyor (le/d > 50); yatay bağ aralığı küçültülmeli.");
            // Alt kat: taşıma gücü − öz ağırlık ile karşılanamayan yük bir alt kata aktarılır.
            if (altKapasiteKNm2 > 0)
                s.AltKatSayisi = Math.Max(1, Math.Min(4, (int)Math.Ceiling(s.P / altKapasiteKNm2 - 1e-6)));
            return s;
        }

        public static KiKirisSonuc Kiris(KalipIskelesiAyar a, double bCm, double hCm, double tDosemeCm, double hM)
        {
            var s = new KiKirisSonuc { BCm = bCm, HCm = hCm, TDosemeCm = tDosemeCm, HM = hM };
            double b = bCm / 100.0, h = hCm / 100.0;
            s.G = a.GammaBeton * h + a.GKalip;
            s.P = Toplam(a, s.G);
            DikmeSec(a, hM, s.Uyarilar, out s.DikmeAd, out s.Kule, out s.NEm, out s.EtkinBoy, out s.BagSayisi);
            s.DikmeBoyu = hM;
            s.TabanIzgara = Aciklik(a.Levha, s.P * 1.0, a, 0, a.MaksIzgaraAralik);
            // Enine ızgara: iki boyuna taşıyıcı arasında basit kiriş; yük kiriş genişliğinde.
            s.TasiyiciAcikligi = b + 0.30;
            double a1 = s.TabanIzgara.Secilen;
            // Enine ızgara yetmiyorsa (aralık 30 cm'in altına iniyorsa) taşıyıcı kesitine geçilir (ör. 5x10 yerine 10x10).
            KiKesit enine = a.Izgara;
            if (EnineOran(enine, s.P * Math.Min(a1, 0.30), b, s.TasiyiciAcikligi, a) > 1.0 && a.Tasiyici.W > enine.W) enine = a.Tasiyici;
            s.EnineAd = enine.Ad;
            s.IzgaraOran = EnineOran(enine, s.P * a1, b, s.TasiyiciAcikligi, a);
            while (s.IzgaraOran > 1.0 && a1 > 0.15)
            {
                a1 = Yuvarla(a1 - 0.05);
                s.IzgaraOran = EnineOran(enine, s.P * a1, b, s.TasiyiciAcikligi, a);
                s.TabanIzgara.Secilen = a1; s.TabanIzgara.Belirleyen = "enine ızgara";
            }
            // Boyuna taşıyıcı (2 adet): her biri yükün yarısı; dikmeler çift.
            double wTas = s.P * b / 2.0;
            s.Dikme = Aciklik(a.Tasiyici, wTas, a, s.NEm, a.MaksDikmeAralik);
            s.NDikme = a.DikmeArtirma * wTas * s.Dikme.Secilen;
            if (s.NEm <= 0) s.Uyarilar.Add("Dikme narinliği sınırı aşıyor (le/d > 50); yatay bağ aralığı küçültülmeli.");
            // Yan kalıp
            s.YanYukseklik = Math.Max(0, h - tDosemeCm / 100.0);
            s.PYan = YanalBasinc(a, h, out _, out _);
            s.YanDikey = Aciklik(a.Levha, Math.Max(s.PYan, 1.0), a, 0, a.MaksKolonDikeyAralik + 0.10);
            if (s.YanYukseklik >= 0.70 - 1e-6)
            {
                s.GergiSira = s.YanYukseklik >= 1.20 ? 2 : 1;
                double wGergi = s.PYan * s.YanYukseklik / (s.GergiSira + 1.0); // alt çıta + gergi sıraları
                s.GergiAralik = Yuvarla(Math.Min(a.MaksGergiAralik, a.GergiNEm / (a.DikmeArtirma * Math.Max(wGergi, Eps))));
                s.NGergi = a.DikmeArtirma * wGergi * s.GergiAralik;
            }
            return s;
        }

        /// <summary>Basit mesnetli enine ızgara: ortada b genişliğinde yayılı yük; eğilme/kesme/sehim en büyük oran.</summary>
        private static double EnineOran(KiKesit k, double wKNm, double bM, double lM, KalipIskelesiAyar a)
        {
            double w = wKNm, L = lM * 1000.0, bb = Math.Min(bM, lM) * 1000.0;
            double R = w * bb / 2.0;                         // N
            double M = R * L / 2.0 - w * bb * bb / 8.0;      // N·mm
            double fb = k.Fm / a.GK, fv = k.Fv / a.GK;
            double oranM = M / k.W / fb;
            double oranV = 1.5 * R / k.A / fv;
            double sehim = 5.0 * (w * bb / L) * Math.Pow(L, 4) / (384.0 * k.E * k.I); // eşdeğer yayılı
            double oranS = sehim / (L / a.SehimOrani);
            if (k.MIzin > 0) oranM = Math.Max(oranM, M / 1e6 / k.MIzin);
            if (k.VIzin > 0) oranV = Math.Max(oranV, R / 1000.0 / k.VIzin);
            return Math.Max(oranM, Math.Max(oranV, oranS));
        }

        /// <summary>Kolon (b×h cm) ya da perde (kalınlık b, uzunluk h cm) kalıbı; yukseklikM kalıp yüksekliği.</summary>
        public static KiKolonSonuc Kolon(KalipIskelesiAyar a, double bCm, double hCm, double yukseklikM, bool perde)
        {
            var s = new KiKolonSonuc { BCm = bCm, HCm = hCm, YukseklikM = yukseklikM, Perde = perde };
            s.PMaks = YanalBasinc(a, yukseklikM, out s.PFormul, out s.PHidro);
            double p = Math.Max(s.PMaks, 1.0);
            s.Dikey = Aciklik(a.Levha, p, a, 0, a.MaksKolonDikeyAralik);
            s.Kusak = Aciklik(a.KolonDikey, p * s.Dikey.Secilen, a, 0, a.MaksKusakAralik);
            s.Gergi = Aciklik(a.Kusak, p * s.Kusak.Secilen, a, a.GergiNEm, a.MaksGergiAralik);
            s.GergiNEmKullanilan = a.GergiNEm;
            s.NGergi = a.DikmeArtirma * p * s.Kusak.Secilen * s.Gergi.Secilen;
            s.KusakAdet = Math.Max(2, (int)Math.Ceiling((yukseklikM - 0.30) / s.Kusak.Secilen - 1e-6) + 1);
            // Payanda: rüzgâr (TS 498) — tutulma kalıp üstünde, taban = H/2.
            s.PayandaYukseklik = yukseklikM;
            s.PayandaTaban = yukseklikM / 2.0;
            s.PayandaBoy = Math.Sqrt(s.PayandaYukseklik * s.PayandaYukseklik + s.PayandaTaban * s.PayandaTaban);
            double cosT = s.PayandaTaban / s.PayandaBoy;
            s.NPayandaEm = a.PayandaNEm > 0 ? a.PayandaNEm
                : AhsapDikmeNEm(a.AhsapDikmeKenarMm, s.PayandaBoy, a.AhsapFc, a.AhsapE, a.GK);
            if (s.NPayandaEm <= 0)
            {
                s.Uyarilar.Add("Payanda narinliği sınırı aşıyor; ara tutulu ya da çelik payanda kullanılmalı.");
                s.NPayandaEm = 0;
            }
            double uzun = Math.Max(bCm, hCm) / 100.0, kisa = Math.Min(bCm, hCm) / 100.0;
            int Adet(double yuzM, out double n)
            {
                double wr = a.RuzgarC * a.RuzgarQ * yuzM * yukseklikM;   // kN
                double toplam = wr * (yukseklikM / 2.0) / (s.PayandaYukseklik * cosT);
                int adet = s.NPayandaEm > 0 ? Math.Max(1, (int)Math.Ceiling(toplam / s.NPayandaEm - 1e-6)) : 1;
                if (perde) adet = Math.Max(adet, (int)Math.Ceiling(yuzM / 1.5 - 1e-6));
                adet = Math.Max(adet, perde ? 2 : 1);
                n = toplam / adet;
                return adet;
            }
            s.PayandaUzun = Adet(uzun, out double n1);
            double n2 = 0;
            s.PayandaKisa = perde ? 0 : Adet(kisa, out n2);
            s.NPayanda = Math.Max(n1, n2);
            return s;
        }

        /// <summary>Alt kat döşemesinin kalıp yükü için kullanılabilir kapasitesi: 1,4G + 1,6Q − öz ağırlık (kN/m²).</summary>
        public static double AltKatKapasitesi(double gToplam, double q, double tCm)
        {
            double oz = 25.0 * tCm / 100.0;
            if (gToplam < oz) gToplam = oz;
            return Math.Max(0.5, 1.4 * gToplam + 1.6 * q - oz);
        }

        /// <summary>[0, uzunluk] aralığında, kenardan en çok kenarPayi ve aralarında en çok maksAralik olacak eşit dizilim.</summary>
        public static List<double> Diz(double uzunluk, double maksAralik, double kenarPayi)
        {
            var l = new List<double>();
            if (uzunluk <= 0) return l;
            double kenar = Math.Min(kenarPayi, uzunluk / 2.0);
            double ic = uzunluk - 2.0 * kenar;
            if (ic < 0.05) { l.Add(uzunluk / 2.0); return l; }
            int n = Math.Max(1, (int)Math.Ceiling(ic / Math.Max(maksAralik, 0.05) - 1e-6));
            for (int i = 0; i <= n; i++) l.Add(kenar + ic * i / n);
            return l;
        }
    }
}
