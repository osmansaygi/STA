// Kalıp iskelesi projesi veri modeli: ST4'ten çıkarılan elemanlar + hesap sonuçları + plan yerleşimi.
// Koordinatlar model (cm, ofsetsiz). Çizim ve PDF raporu aynı nesneyi kullanır.
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite.Geometries;

namespace ST4PlanIdCiz
{
    public sealed class KiDosemeEleman
    {
        public string Ad; public int SlabId;
        public double TCm, HM;
        public bool Merdiven;
        public Geometry Poly;                 // net döşeme (kiriş/kolon düşülmüş)
        public KiDosemeSonuc Sonuc;
        public int TipNo;
        public string TabanAd;                // dikmelerin bastığı yer (kat adı / "zemin")
        // Plan yerleşimi
        public List<(Point2d A, Point2d B)> TasiyiciHatlar = new List<(Point2d, Point2d)>();
        public List<Point2d> Dikmeler = new List<Point2d>();
        public List<(Point2d A, Point2d B)> IzgaraOrnek = new List<(Point2d, Point2d)>();
        public List<(Point2d A, Point2d B)> IzgaraTam = new List<(Point2d, Point2d)>();   // ızgara yerleşim planı: tüm ızgara kirişleri
        public List<Point2d> IzgaraCerceve = new List<Point2d>();   // tipik ızgara bölgesi sınırı
        public Point2d IzgaraYazi; public double IzgaraYaziAci; public bool IzgaraYaziVar;
        public string IzgaraYaziMetin;
        public double Dikdortgenlik;                              // alan / en küçük çevreleyen dikdörtgen alanı
        public (Point2d A, Point2d B) IzgaraOk;
        public Point2d Etiket;
        public double AlanM2;
        public double TasiyiciBoyM => TasiyiciHatlar.Sum(h => h.A.GetDistanceTo(h.B)) / 100.0;
    }

    public sealed class KiKirisEleman
    {
        public string Ad; public int BeamId;
        public double BCm, HCm, HM, BoyM;
        public KiKirisSonuc Sonuc;
        public int TipNo;
        public List<Point2d> Dikmeler = new List<Point2d>();
        public Point2d Etiket; public double AciRad;
    }

    public sealed class KiKolonEleman
    {
        public string Ad;
        public double BCm, HCm, YukseklikM;   // perdede B = kalınlık, H = uzunluk
        public bool Perde;
        public KiKolonSonuc Sonuc;
        public int TipNo;
        public Point2d Etiket;
    }

    public sealed class KiKat
    {
        public int FloorIdx; public string Ad; public double KotM, KatYuksekligiM, AlanM2;
        public List<KiDosemeEleman> Dosemeler = new List<KiDosemeEleman>();
        public List<KiKirisEleman> Kirisler = new List<KiKirisEleman>();
        public List<KiKolonEleman> Kolonlar = new List<KiKolonEleman>();
        public List<string> BenzerKatlar = new List<string>();
        public bool Cizildi;
        public Geometry Taban, KolonGeo;  // rapor bina perspektifi: kat taban izi (eleman birleşimi) ve kolon-perde izleri (cm)

        /// <summary>Benzer kat gruplaması: aynı imzalı katlar tek paftada.</summary>
        public string Imza()
        {
            var ci = CultureInfo.InvariantCulture;
            var p = new List<string>();
            foreach (var d in Dosemeler)
                p.Add(string.Format(ci, "D{0:0}/{1:0.00}/{2:0.00}/{3:0.00}/{4:0.00}/{5}/{6}", d.TCm, d.HM, d.Sonuc?.A1, d.Sonuc?.A2, d.Sonuc?.A3, d.Dikmeler.Count, d.Sonuc?.AltKatSayisi));
            foreach (var k in Kirisler)
                p.Add(string.Format(ci, "K{0:0}/{1:0}/{2:0.00}/{3}", k.BCm, k.HCm, k.HM, k.Dikmeler.Count));
            foreach (var s in Kolonlar)
                p.Add(string.Format(ci, "S{0:0}/{1:0}/{2:0.00}", s.BCm, s.HCm, s.YukseklikM));
            return string.Join(";", p);
        }

        public int DosemeDikmeAdet => Dosemeler.Sum(d => d.Dikmeler.Count);
        public int KirisDikmeAdet => Kirisler.Sum(k => k.Dikmeler.Count);
        public IEnumerable<KiDosemeEleman> DosemeTipleri => Dosemeler.Where(d => d.TipNo > 0).GroupBy(d => d.TipNo).OrderBy(g => g.Key).Select(g => g.First());
        public IEnumerable<KiKirisEleman> KirisTipleri => Kirisler.Where(d => d.TipNo > 0).GroupBy(d => d.TipNo).OrderBy(g => g.Key).Select(g => g.First());
        public IEnumerable<KiKolonEleman> KolonTipleri => Kolonlar.Where(d => d.TipNo > 0).GroupBy(d => d.TipNo).OrderBy(g => g.Key).Select(g => g.First());
    }

    public sealed class KalipIskelesiProje
    {
        public KalipIskelesiAyar Ayar;
        public string St4Path;
        public double ToplamAlanM2;
        public List<KiKat> Katlar = new List<KiKat>();
        public List<string> Uyarilar = new List<string>();
        public bool Hazir;
        public bool AksCiz = true;          // aks çizgisi + balon + aks ölçüleri
        public bool SemaKesitCiz = true;    // antet üstü şematik bina kesitleri (X+Y)
        public bool IzgaraPlani = true;     // her kata ikinci plan: ızgara kirişleri gerçek genişlikte
        public string StatikDwg;            // doluysa akslar bu statik proje DWG'sinden (kata göre) alınır
        public object StatikVeri;           // açılmış DWG dizini (PlanIdDrawingManager.KiStatikAks)
        public List<string> StatikAksBilgi = new List<string>();
        public double? IlkAntetSol, IlkAntetAlt; // kapak bu antetin soluna (dış çerçeve) konur
        public string SistemAdi => Ayar == null || !Ayar.Ahsap ? "ENDÜSTRİYEL KALIP SİSTEMİ" : Ayar.CelikDikme ? "AHŞAP KALIP + ÇELİK DİKME SİSTEMİ" : "AHŞAP KALIP SİSTEMİ";
    }
}
