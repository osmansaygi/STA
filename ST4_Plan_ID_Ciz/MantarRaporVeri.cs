using System;
using System.Collections.Generic;
using NetTopologySuite.Geometries;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// MANTARDOSEME hesap raporu verisi (kurum onayı için PDF). Çizim sırasında toplanır; koordinatlar model (cm, y yukarı, ofsetsiz).
    /// </summary>
    internal sealed class MantarRaporKat
    {
        public string KatAdi;
        public int FloorNo;
        /// <summary>Aynı çizimi paylaşan benzer katlar (ad).</summary>
        public readonly List<string> BenzerKatlar = new List<string>();
        /// <summary>Gruptaki katların ST4 kısa adları (GPR zımbalama eşleşmesi için).</summary>
        public readonly List<string> KisaAdlar = new List<string>();
        public Geometry Sinir;
        /// <summary>Isı haritası düğümleri (m, y ters) ve ağı (1 tabanlı No).</summary>
        public List<GprRadyeDugumAs> Dugum;
        public List<int[]> Ag;
        public readonly List<double> Kalinliklar = new List<double>();
        public readonly List<MantarRaporSerit> Seritler = new List<MantarRaporSerit>();
        public readonly List<MantarRaporYuz> Yuzler = new List<MantarRaporYuz>();
        /// <summary>Plak sonlu eleman çözümü (her grup katı için bir satır).</summary>
        public readonly List<MantarRaporFea> Fea = new List<MantarRaporFea>();
        public int KonstruktifKutu, DosemeGprKutu;
        public int DerinKiris, EgikKiris, GprsizKiris;
    }

    internal sealed class MantarRaporFea
    {
        public string Dosya, Kat;
        public int Dugum, Eleman, Mesnet, DonmeYayi;
        public double KatYuksekligiM, ToplamYukT, WmaxMm, Fck, Fyk;
        public bool UstKatVar;
        /// <summary>Tekil mesnet düğümleri (değeri mesnet yüzündeki komşulardan alınan).</summary>
        public List<string> Tekil = new List<string>();
        /// <summary>Plak çözümünden kolon zımbalama kontrolü (TS500 8.3.1).</summary>
        public List<MantarRaporZim> Zim = new List<MantarRaporZim>();
    }

    /// <summary>Döşeme kalınlığındaki mantar kirişi (GPR fiktif şerit) — sol üst, açıklık alt, sağ üst.</summary>
    internal sealed class MantarRaporZim
    {
        public string Ad, Kat, Kaynak, Konum, Donati;
        public int KolonNo;
        public double D, d, Up, Vd, Vdq, VKiris, Mx, My, Gam, GamX, GamY, Vpr, VprX, VprY, Asb, VprDonatili, Fctd;
        public bool Yeterli, Deprem;
        /// <summary>Perde ya da kirişle birleşik (çizgisel mesnet): zımbalama kontrolü gerekmez.</summary>
        public bool Birlesik;
        /// <summary>TS500: zımbalama donatısı yalnız plak kalınlığı ≥ 25 cm iken kullanılabilir.</summary>
        public const double DonatiMinKalinlikCm = 25.0;
        /// <summary>Beton yetmiyor ama zımbalama donatısıyla karşılanabilir (Vpr &lt; Vd ≤ 1,5·Vpr ve h ≥ 25 cm).</summary>
        public bool DonatiGerekli => !Yeterli && Vpr > 0 && Vd <= 1.5 * Vpr && D >= DonatiMinKalinlikCm - 0.01;
        /// <summary>Gerekli toplam düşey donatı Asb = (Vd − 0,5·Vpr)/fyd (cm²; fyd kg/cm²).</summary>
        public double AsbGerekli(double fydKg) => Math.Max(0.0, (Vd - 0.5 * Vpr) * 1000.0 / fydKg);
        /// <summary>Etriye aralığı: ≤ 0,6·d ve ≤ 15 cm, 5 cm katı (en az 10).</summary>
        public int EtriyeAralik => (int)Math.Max(10.0, Math.Floor(Math.Min(15.0, 0.6 * d) / 5.0) * 5.0);
        /// <summary>Donatılı bölgenin dışındaki çevrede beton dayanımı yetecek kadar kol boyu (kolon yüzünden, cm; en az 100).</summary>
        public double KolBoyuCm
        {
            get
            {
                double upGerek = Gam > 0 && Fctd > 0 && d > 0 ? Vd / (Gam * Fctd * d / 100.0) * 100.0 : 0.0;
                double k = 2.0 * Math.PI * (Konum == "iç" ? 1.0 : Konum == "kenar" ? 0.75 : 0.5);
                return Math.Max(100.0, Math.Ceiling(((upGerek - Up) / k + d / 2.0) / 5.0) * 5.0);
            }
        }
        public double Oran => Math.Max(Vpr > 0 ? Vd / Vpr : 0, Math.Max(VprX > 0 ? Vd / VprX : 0, VprY > 0 ? Vd / VprY : 0));
    }

    internal sealed class MantarRaporSerit
    {
        public string Ad;
        public bool Yatay;
        public double BCm, DCm, LnCm;
        /// <summary>0 sol üst, 1 açıklık alt, 2 sağ üst.</summary>
        public readonly double[] M = new double[3];
        public readonly double[] AsSta = new double[3];
        public readonly double[] AsKural = new double[3];
        public readonly double[] AsFe = new double[3];
        public readonly double[] AsGerek = new double[3];
        public readonly bool[] Var = new bool[3];
        /// <summary>Bölge dikdörtgenleri (X0, Y0, X1, Y1).</summary>
        public readonly double[][] Bolge = new double[3][];
    }

    internal sealed class MantarRaporAdim
    {
        public string Yazi;
        public double Alan;
        public short Renk;
    }

    internal sealed class MantarRaporKutu
    {
        public List<Coordinate[]> Halkalar = new List<Coordinate[]>();
        public string Yazi;
        public double Alan;
        public bool Yetmez;
        public double X0, Y0, X1, Y1;
    }

    /// <summary>Bir ısı yüzü (0 ALT X, 1 ALT Y, 2 ÜST X, 3 ÜST Y): kademe lejantı, çizilen zarf kutuları ve düğüm kontrolü.</summary>
    internal sealed class MantarRaporYuz
    {
        public int Yuz;
        public double Ana;
        public string AnaYazi;
        public readonly List<MantarRaporAdim> Adimlar = new List<MantarRaporAdim>();
        public readonly List<MantarRaporKutu> Kutular = new List<MantarRaporKutu>();
        public int KontrolDugum, KontrolEksik;
    }

    internal sealed class MantarRaporGenel
    {
        public string St4Path;
        public MantarIlaveAyar Ayar;
        public GprMomentKural Kural;
    }
}
