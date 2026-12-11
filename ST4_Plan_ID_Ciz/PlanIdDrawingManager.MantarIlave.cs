using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>MANTARDOSEME alt/üst ilave kopyaları için ayarlar (form + GPR mantar fiktif kiriş sonuçları).</summary>
    public sealed class MantarIlaveAyar
    {
        public int AltCapMm = 12;
        public int AltAralikCm = 20;
        public int UstCapMm = 10;
        public int UstAralikCm = 20;
        /// <summary>Üst ilave: kolon/perde yüzünden açıklığa ln × oran (varsayılan ln/4).</summary>
        public double UstBoyOrani = 0.25;
        /// <summary>Alt ilave kutusunun mesnet içine girişi (cm, en çok mesnet derinliği).</summary>
        public double AltMesnetGirisCm = 30.0;
        public double PaspayiCm = 3.0;
        /// <summary>İlave kademelerinde kullanılacak çaplar (mm, küçükten büyüğe).</summary>
        public List<int> Caplar = new List<int> { 10, 12, 14, 16, 20 };
        public List<GprMantarKiris> Kirisler = new List<GprMantarKiris>();
        /// <summary>Kat plak ağı (&lt;AD&gt;-K&lt;n&gt;.FEA) bu ST4 yanında aranır.</summary>
        public string St4Path;
        /// <summary>Şerit ihtiyacı GPR ile plak sonlu eleman sonucunun büyüğü alınır.</summary>
        public bool FeaKullan = true;
        /// <summary>İhtiyaç olmasa da kolon ve perdelerde en küçük kademe üst ilave.</summary>
        public bool KonstruktifUst = true;
        /// <summary>Konstrüktif üst ilavenin kolon/perde yüzünden açıklığa boyu (cm).</summary>
        public double KonstruktifBoyCm = 120.0;
        /// <summary>GPR "DÖŞEME BETONARME HESAP SONUÇLARI" kayıtları (seçenek kapalıysa boş): döşeme kenarı üst ve açıklık alt ilaveleri.</summary>
        public List<GprDosemeAs> DosemeAs = new List<GprDosemeAs>();
        /// <summary>Üst ilave kutuları mesnet (kolon/perde) başına tek zarfta toplanır.</summary>
        public bool Sadelestir = true;
        /// <summary>Zarf çubuk boyu 1200 cm bölenlerine (100…600) yukarı yuvarlanır.</summary>
        public bool BoyKademe = true;
        /// <summary>İlave kopyaları radye ilave zarf gibi: 4 kopya (ALT X/Y, ÜST X/Y), ısı haritası + lejant + zarf kutuları.</summary>
        public bool IsiHaritasi = true;
        /// <summary>Isı haritasında FE ihtiyacına minimum donatı alt sınırı (STA4CAD gibi: üst 0,8·fctd/fyd, alt 0,002).</summary>
        public bool MinAs = false;
        /// <summary>Isı kipinde zarf kutuları radyedeki akıllı zarf kurallarıyla sadeleştirilir (ortak boy, bitişik kutu birleştirme, en az genişlik).</summary>
        public bool AkilliZarf = true;
        /// <summary>GPR şeritlerinde STA4CAD kiriş minimumu yerine rapordaki momentten As (doğrulanırsa).</summary>
        public bool GprMomentAs = true;
        /// <summary>Isı haritasında GPR kutu değeri kutuya yayılmaz: tepe GPR, dağılım plak sonlu eleman.</summary>
        public bool GprFeDagilim = true;
        /// <summary>İlave çubuk aralığı (cm). 0: ana donatı aralığı kullanılır (eski davranış).</summary>
        public int IlaveAralikCm = 0;
        /// <summary>İlave kademesinin ana aralığı: seçenek açıksa sabit değer, değilse ilgili yüzün ana donatı aralığı.</summary>
        public int IlaveAralik(bool ust) => IlaveAralikCm >= 5 ? IlaveAralikCm : (ust ? UstAralikCm : AltAralikCm);
        internal bool GprMomentDenendi;
        internal string GprMomentOzet;
        internal GprMomentKural GprKural;
        /// <summary>Çizimden sonra kat seçtirilip ilave donatı hesap raporu (PDF) hazırlanır.</summary>
        public bool HesapRaporu = false;
    }

    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>RADYEILAVE'nin okuduğu zarf katmanları (TEMELDONATI ile aynı).</summary>
        private const string LayerMantarKutuX = "TEMEL ILAVE KUTU X (BEYKENT)";
        private const string LayerMantarKutuY = "TEMEL ILAVE KUTU Y (BEYKENT)";
        /// <summary>
        /// GPR "DÖŞEME BETONARME HESAP SONUÇLARI" (seçenek): mantar plağı kalınlığındaki döşemelerde mesnet As'ı üst ana donatıyı
        /// aşan kenara, kenarın iki yanına ln×oran üst kutu; açıklık As'ı alt ana donatıyı aşan döşemeye tüm döşeme alt kutu.
        /// X: sol = küçük x, sağ = büyük x. Y: sol = planda alt (küçük y), sağ = üst; komşu döşemelerin ortak kenar momentleri eşleşmesiyle doğrulandı (brn.GPR DB-03/DB-06).
        /// Aynı ya da daha büyük ihtiyaçlı kutunun kapsadığı yere yeniden konmaz.
        /// </summary>
        private void MantarDosemeGprKutulari(IList<FloorInfo> katlar, MantarIlaveAyar ayar, MantarIlaveSonuc sonuc,
            GeometryFactory factory, Geometry ic, double baseAlt, double baseUst)
        {
            var ci = CultureInfo.InvariantCulture;
            var zarf = new Dictionary<int, (SlabInfo slab, GprDosemeAs g)>();
            var sira = new List<int>();
            foreach (FloorInfo f in katlar)
            {
                if (f == null) continue;
                string kat = MantarKatNorm(f.ShortName);
                if (kat.Length == 0) continue;
                var kalinlik = (_model.MushroomBeams ?? new List<BeamInfo>())
                    .Where(b => GetBeamFloorNo(b.BeamId) == f.FloorNo).Select(b => b.HeightCm).Distinct().ToList();
                if (kalinlik.Count == 0) continue;
                foreach (SlabInfo s in _model.Slabs)
                {
                    if (GetSlabFloorNo(s.SlabId) != f.FloorNo || s.StairKind != 0) continue;
                    if (!kalinlik.Any(h => Math.Abs(h - s.ThicknessCm) <= MantarDosemeHeightTolCm)) continue;
                    int no = GetSlabNumero(s.SlabId);
                    GprDosemeAs g = ayar.DosemeAs.FirstOrDefault(q => q.No == no && string.Equals(q.Kat, kat, StringComparison.OrdinalIgnoreCase));
                    if (g == null) continue;
                    if (zarf.TryGetValue(no, out var e))
                    {
                        e.g.XSol = Math.Max(e.g.XSol, g.XSol); e.g.XAc = Math.Max(e.g.XAc, g.XAc); e.g.XSag = Math.Max(e.g.XSag, g.XSag);
                        e.g.YSol = Math.Max(e.g.YSol, g.YSol); e.g.YAc = Math.Max(e.g.YAc, g.YAc); e.g.YSag = Math.Max(e.g.YSag, g.YSag);
                    }
                    else
                    {
                        zarf[no] = (s, new GprDosemeAs { Kat = g.Kat, No = g.No, KalinlikCm = g.KalinlikCm, XSol = g.XSol, XAc = g.XAc, XSag = g.XSag, YSol = g.YSol, YAc = g.YAc, YSag = g.YSag });
                        sira.Add(no);
                    }
                }
            }
            int ustSay = 0, altSay = 0;
            foreach (int no in sira)
            {
                var (slab, g) = zarf[no];
                if (!TryGetSlabAxisQuadPolygon(slab, 0, 0, factory, out Polygon poly) || poly == null || poly.IsEmpty) continue;
                Envelope e = poly.EnvelopeInternal;
                if (e.Width < 50.0 || e.Height < 50.0) continue;
                sonuc.Gunluk.Add(string.Format(ci, "DOSEME {0}: x {1:0}..{2:0} y {3:0}..{4:0} | X sol/ac/sag {5:0.00}/{6:0.00}/{7:0.00} Y sol/ac/sag {8:0.00}/{9:0.00}/{10:0.00}",
                    g.Ad, e.MinX, e.MaxX, e.MinY, e.MaxY, g.XSol, g.XAc, g.XSag, g.YSol, g.YAc, g.YSag));

                List<Envelope> Kirp(Envelope r)
                {
                    var l = new List<Envelope>();
                    if (ic == null || ic.IsEmpty) { l.Add(r); return l; }
                    try
                    {
                        Geometry kg = factory.ToGeometry(r).Intersection(ic);
                        for (int i = 0; i < kg.NumGeometries; i++)
                            if (kg.GetGeometryN(i) is Polygon pp && !pp.IsEmpty) l.Add(pp.EnvelopeInternal);
                    }
                    catch { }
                    return l;
                }
                void Ekle(Envelope r, bool yt, bool ust, double iht, string kaynak)
                {
                    if (r.Width < 20.0 || r.Height < 20.0) return;
                    var k = new MantarIlaveKutu
                    {
                        X0 = r.MinX, X1 = r.MaxX, Y0 = r.MinY, Y1 = r.MaxY, Yatay = yt, Ust = ust, Ihtiyac = iht,
                        KalinlikCm = slab.ThicknessCm > 1.0 ? slab.ThicknessCm : 20.0, Kaynak = kaynak
                    };
                    MantarKademeSec(ayar, k);
                    (ust ? sonuc.Ust : sonuc.Alt).Add(k);
                    if (ust) ustSay++; else altSay++;
                }
                void Ust(bool yt, double kenar, double asDeger, string yan)
                {
                    double iht = asDeger - baseUst;
                    if (iht <= MantarIlaveTol(ayar)) return;
                    double boy = Math.Max(0.05, ayar.UstBoyOrani) * (yt ? e.Width : e.Height);
                    Envelope hedef = yt ? new Envelope(kenar - boy, kenar + boy, e.MinY, e.MaxY) : new Envelope(e.MinX, e.MaxX, kenar - boy, kenar + boy);
                    foreach (Envelope r in Kirp(hedef))
                    {
                        // Kenar boyunca, en az bu kadar ihtiyaçlı kutuların kapsamadığı aralıklar.
                        double a0 = yt ? r.MinY : r.MinX, a1 = yt ? r.MaxY : r.MaxX;
                        double en0 = yt ? r.MinX : r.MinY, en1 = yt ? r.MaxX : r.MaxY;
                        var dolu = new List<double[]>();
                        foreach (MantarIlaveKutu k in sonuc.Ust)
                        {
                            if (k.Yatay != yt || k.Ihtiyac + 1e-6 < iht) continue;
                            double ke0 = yt ? k.X0 : k.Y0, ke1 = yt ? k.X1 : k.Y1;
                            if (Math.Min(ke1, en1) - Math.Max(ke0, en0) < 0.5 * (en1 - en0)) continue;
                            dolu.Add(new[] { yt ? k.Y0 : k.X0, yt ? k.Y1 : k.X1 });
                        }
                        dolu.Sort((p, q) => p[0].CompareTo(q[0]));
                        double bas = a0;
                        void Aralik(double b0, double b1)
                        {
                            if (b1 - b0 < 60.0) return;
                            Ekle(yt ? new Envelope(en0, en1, b0, b1) : new Envelope(b0, b1, en0, en1), yt, true, iht, g.Ad + " " + yan);
                        }
                        foreach (double[] d in dolu)
                        {
                            Aralik(bas, Math.Min(d[0], a1));
                            bas = Math.Max(bas, d[1]);
                        }
                        Aralik(bas, a1);
                    }
                }
                void Alt(bool yt, double asDeger)
                {
                    double iht = asDeger - baseAlt;
                    if (iht <= MantarIlaveTol(ayar)) return;
                    foreach (Envelope r in Kirp(new Envelope(e.MinX, e.MaxX, e.MinY, e.MaxY)))
                    {
                        double ortuk = 0;
                        foreach (MantarIlaveKutu k in sonuc.Alt)
                        {
                            if (k.Yatay != yt || k.Ihtiyac + 1e-6 < iht) continue;
                            double w = Math.Min(k.X1, r.MaxX) - Math.Max(k.X0, r.MinX), hgt = Math.Min(k.Y1, r.MaxY) - Math.Max(k.Y0, r.MinY);
                            if (w > 0 && hgt > 0) ortuk += w * hgt;
                        }
                        if (ortuk >= 0.6 * r.Area) continue;
                        Ekle(r, yt, false, iht, g.Ad + " aciklik");
                    }
                }
                Ust(true, e.MinX, g.XSol, "X sol");
                Ust(true, e.MaxX, g.XSag, "X sag");
                Ust(false, e.MinY, g.YSol, "Y sol");
                Ust(false, e.MaxY, g.YSag, "Y sag");
                Alt(true, g.XAc);
                Alt(false, g.YAc);
            }
            sonuc.Gunluk.Add(string.Format(ci, "GPR doseme tablosu: {0} doseme eslesti -> ust {1}, alt {2} kutu", sira.Count, ustSay, altSay));
        }

        /// <summary>İlave kopyasında döşeme plağı sınırı (dış + boşluklar); RADYEILAVE mantar kipinde çubuk kırpma/gönye sınırı. Yazdırılmaz.</summary>
        internal const string LayerMantarIlaveSinir = "MANTAR ILAVE SINIR (BEYKENT)";
        /// <summary>Kutu polyline XData: (1070 üst=1/alt=0)(1040 plak kalınlığı cm)(1040 paspayı cm).</summary>
        internal const string MantarIlaveRegApp = "BEYKENT_MANTAR_ILAVE";
        /// <summary>GPR As yuvarlaması: bundan küçük eksik ilave sayılmaz (cm²/m).</summary>
        private const double MantarIlaveAsTolCm2 = 0.10;
        /// <summary>Isı kipinde ihtiyaç toleranssız taşınır (hesap raporunda gereken ≤ çizilen her noktada sağlanmalı); kutu kipinde 0,10.</summary>
        private static double MantarIlaveTol(MantarIlaveAyar ayar) => ayar != null && ayar.IsiHaritasi ? 0.005 : MantarIlaveAsTolCm2;

        internal sealed class MantarIlaveKutu
        {
            public double X0, Y0, X1, Y1;
            /// <summary>true: çubuklar X doğrultusunda (KUTU X).</summary>
            public bool Yatay;
            public bool Ust;
            /// <summary>Eksik donatı (cm²/m).</summary>
            public double Ihtiyac;
            public int CapMm, AralikCm;
            public bool Yetmez;
            /// <summary>Proje çapları yetmedi; daha büyük standart çap seçildi.</summary>
            public bool CapDisi;
            public double KalinlikCm;
            public string Kaynak;
            /// <summary>GPR mantar şeridinden (değer şerit genişliği ortalaması).</summary>
            public bool Serit;
            /// <summary>Birleşmiş kutunun özgün parçaları (ısı haritasında her parça kendi GPR tepesiyle dağıtılır).</summary>
            public List<MantarIlaveKutu> Parca;
            internal List<MantarIlaveKutu> Parcalar() => Parca ?? new List<MantarIlaveKutu> { (MantarIlaveKutu)MemberwiseClone() };
            public string Yazi => string.Format(CultureInfo.InvariantCulture, "ø{0}/{1}", CapMm, AralikCm);
        }

        internal sealed class MantarIlaveSonuc
        {
            public readonly List<MantarIlaveKutu> Alt = new List<MantarIlaveKutu>();
            public readonly List<MantarIlaveKutu> Ust = new List<MantarIlaveKutu>();
            /// <summary>Plak sınırı (model koordinatı; dış halka + boşluklar).</summary>
            public Geometry Sinir;
            public int EslesenKiris, DerinKiris, EgikKiris, GprsizKiris;
            public readonly List<string> Gunluk = new List<string>();
            /// <summary>Şerit kutularının kapsamadığı sonlu eleman ihtiyaç noktaları.</summary>
            public readonly List<MantarFeaIsaret> FeaIsaret = new List<MantarFeaIsaret>();
            public bool FeaVar;
            /// <summary>Isı haritası düğümleri (m, y ters) ve ağı; yoksa null.</summary>
            public List<GprRadyeDugumAs> IsiDugum;
            public List<int[]> IsiAg;
            public double IsiKalinlik;
            /// <summary>Ana donatı seçenekleri için yaklaşık metraj karşılaştırması (bilgi satırları).</summary>
            public readonly List<string> AnaOneri = new List<string>();
            /// <summary>Hesap raporu verisi (kat grubu).</summary>
            public MantarRaporKat Rapor;
        }

        private static string MantarKatNorm(string s) =>
            (s ?? string.Empty).Trim().TrimEnd('-').Replace("-", string.Empty).Replace(" ", string.Empty);

        /// <summary>GPR kirişi (ad gövdesi = kat kısa adı + numara) ↔ ST4 mantar kirişi (kat + numara).</summary>
        private GprMantarKiris MantarGprKirisBul(MantarIlaveAyar ayar, FloorInfo floor, BeamInfo beam)
        {
            string kat = MantarKatNorm(floor.ShortName);
            if (kat.Length == 0) return null;
            int no = GetBeamNumero(beam.BeamId);
            foreach (GprMantarKiris k in ayar.Kirisler)
            {
                string g = k.Govde ?? string.Empty;
                if (g.Length <= kat.Length || !g.StartsWith(kat, StringComparison.OrdinalIgnoreCase)) continue;
                string rest = g.Substring(kat.Length);
                if (!rest.All(char.IsDigit)) continue;
                if (int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n == no) return k;
            }
            return null;
        }

        /// <summary>Kirişin plakla aynı kalınlıkta (gizli/fiktif şerit) olup olmadığı: katta aynı kalınlıkta döşeme var.</summary>
        private bool MantarKirisPlakIcinde(BeamInfo beam, int floorNo)
        {
            foreach (SlabInfo slab in _model.Slabs)
            {
                if (GetSlabFloorNo(slab.SlabId) != floorNo) continue;
                if (Math.Abs(slab.ThicknessCm - beam.HeightCm) <= MantarDosemeHeightTolCm) return true;
            }
            return false;
        }

        /// <summary>
        /// İhtiyacı karşılayan en küçük kademe. Önce projede kullanılan çaplar: ana aralık s, sonra s/2 (ana çubuk arasına
        /// iki ilave). Bunlar yetmezse daha büyük standart çaplara çıkılır (CapDisi); o da yetmezse Yetmez.
        /// </summary>
        private static void MantarKademeSec(MantarIlaveAyar ayar, MantarIlaveKutu k)
        {
            int s = ayar.IlaveAralik(k.Ust);
            if (s < 5) s = 20;
            var araliklar = new List<int> { s };
            if (s % 2 == 0 && s / 2 >= 8) araliklar.Add(s / 2);
            else if (s > 10) araliklar.Add(10);
            List<int[]> Aday(IEnumerable<int> caplar)
            {
                var l = new List<int[]>();
                foreach (int cap in caplar) foreach (int ar in araliklar) l.Add(new[] { cap, ar });
                l.Sort((a, b) =>
                {
                    // Önce ana aralıkta çap büyütülür; yetmezse yarı aralığa inilir.
                    int c = b[1].CompareTo(a[1]);
                    return c != 0 ? c : GprRadyeAyir.AlanCm2Pm(a[0], a[1]).CompareTo(GprRadyeAyir.AlanCm2Pm(b[0], b[1]));
                });
                return l;
            }
            List<int> proje = ayar.Caplar != null && ayar.Caplar.Count > 0 ? ayar.Caplar : new List<int> { 10, 12 };
            k.Yetmez = false; k.CapDisi = false;
            List<int[]> adaylar = Aday(proje);
            foreach (int[] a in adaylar)
                if (GprRadyeAyir.AlanCm2Pm(a[0], a[1]) + 1e-6 >= k.Ihtiyac) { k.CapMm = a[0]; k.AralikCm = a[1]; return; }
            int max = proje.Max();
            List<int[]> buyuk = Aday(new[] { 14, 16, 18, 20, 22, 25 }.Where(c => c > max));
            foreach (int[] a in buyuk)
                if (GprRadyeAyir.AlanCm2Pm(a[0], a[1]) + 1e-6 >= k.Ihtiyac) { k.CapMm = a[0]; k.AralikCm = a[1]; k.CapDisi = true; return; }
            int[] son = buyuk.Count > 0 ? buyuk[buyuk.Count - 1] : adaylar[adaylar.Count - 1];
            k.CapMm = son[0]; k.AralikCm = son[1]; k.Yetmez = true; k.CapDisi = buyuk.Count > 0;
        }

        /// <summary>
        /// Kat grubunun (benzer katlar dahil; aynı akslardaki kirişte en büyük As) GPR mantar fiktif kiriş sonuçlarından
        /// alt/üst ilave kutuları. Model koordinatı (ofsetsiz). Yalnız plakla aynı kalınlıktaki, aksa paralel kirişler.
        /// Üst: mesnet (kolon/perde) dış yüzünden açıklığa ln×oran; aynı mesnedin iki yanı tek kutu (büyük ihtiyaç).
        /// Alt: yüzden yüze tüm açıklık (+ mesnet içine giriş).
        /// </summary>
        internal MantarIlaveSonuc MantarIlaveHesapla(IList<FloorInfo> katlar, Geometry elemUnion, MantarIlaveAyar ayar)
        {
            var sonuc = new MantarIlaveSonuc();
            if (katlar == null || katlar.Count == 0 || ayar == null || _model == null)
                return sonuc;
            if (ayar.Kirisler == null) ayar.Kirisler = new List<GprMantarKiris>();
            if (ayar.GprMomentAs && !ayar.GprMomentDenendi)
            {
                ayar.GprMomentDenendi = true;
                GprMantarKirisParser.MomenttenAsUygula(ayar.Kirisler, 4200.0, out ayar.GprMomentOzet);
                ayar.GprKural = GprMantarKirisParser.SonKural;
            }
            if (!string.IsNullOrEmpty(ayar.GprMomentOzet)) sonuc.Gunluk.Add(ayar.GprMomentOzet);
            var factory = _ntsDrawFactory ?? NtsGeometryServices.Instance.CreateGeometryFactory();
            FloorInfo floor = katlar[0];
            var rapor = new MantarRaporKat { KatAdi = floor?.Name ?? "", FloorNo = floor?.FloorNo ?? 0 };
            for (int i = 1; i < katlar.Count; i++) if (katlar[i] != null) rapor.BenzerKatlar.Add(katlar[i].Name ?? "");
            foreach (FloorInfo kf in katlar) if (kf != null) rapor.KisaAdlar.Add((kf.ShortName ?? "").Trim().TrimEnd('-'));
            sonuc.Rapor = rapor;
            // Rapor: STA4CAD özgün As ve |M| (grup katlarının büyüğü): sol üst, açıklık, sağ üst.
            var staZarf = new Dictionary<(int, int, int), double[]>();
            double baseAlt = GprRadyeAyir.AlanCm2Pm(ayar.AltCapMm, ayar.AltAralikCm);
            double baseUst = GprRadyeAyir.AlanCm2Pm(ayar.UstCapMm, ayar.UstAralikCm);
            var ci = CultureInfo.InvariantCulture;

            // Aynı aks üçlüsünde grup katlarının en büyük As'ı.
            var zarf = new Dictionary<(int, int, int), (BeamInfo beam, double ustSol, double altSol, double ac, double ustSag, double altSag, string ad)>();
            var sira = new List<(int, int, int)>();
            foreach (FloorInfo f in katlar)
            {
                if (f == null) continue;
                foreach (BeamInfo b in _model.MushroomBeams ?? new List<BeamInfo>())
                {
                    if (GetBeamFloorNo(b.BeamId) != f.FloorNo) continue;
                    if (!MantarKirisPlakIcinde(b, f.FloorNo)) { if (ReferenceEquals(f, floor)) sonuc.DerinKiris++; continue; }
                    GprMantarKiris g = MantarGprKirisBul(ayar, f, b);
                    if (g == null) { if (ReferenceEquals(f, floor)) sonuc.GprsizKiris++; continue; }
                    var key = (b.FixedAxisId, b.StartAxisId, b.EndAxisId);
                    if (!staZarf.TryGetValue(key, out double[] st)) staZarf[key] = st = new double[6];
                    st[0] = Math.Max(st[0], g.OzgunUstSol); st[1] = Math.Max(st[1], g.OzgunAciklik); st[2] = Math.Max(st[2], g.OzgunUstSag);
                    st[3] = Math.Max(st[3], Math.Abs(g.MUstSol)); st[4] = Math.Max(st[4], Math.Abs(g.MAciklik)); st[5] = Math.Max(st[5], Math.Abs(g.MUstSag));
                    if (zarf.TryGetValue(key, out var e))
                        zarf[key] = (e.beam, Math.Max(e.ustSol, g.AsUstSol), Math.Max(e.altSol, g.AsAltSol), Math.Max(e.ac, g.AsAciklik),
                            Math.Max(e.ustSag, g.AsUstSag), Math.Max(e.altSag, g.AsAltSag), e.ad);
                    else
                    {
                        zarf[key] = (b, g.AsUstSol, g.AsAltSol, g.AsAciklik, g.AsUstSag, g.AsAltSag, g.Ad);
                        sira.Add(key);
                    }
                }
            }
            // GPR şerit sonucu yoksa da devam edilir: kutular yalnız plak sonlu eleman çözümünden çıkar.

            Geometry kolonPerde = null;
            try { kolonPerde = BuildKolonPerdeUnion(floor, 0, 0); } catch { kolonPerde = null; }

            // Plak sonlu eleman çözümü (varsa): grup katlarının her biri; şeritte en büyüğü alınır.
            var feaAlanlar = new List<MantarFeaAlan>();
            foreach (FloorInfo f in katlar)
            {
                if (f == null) continue;
                MantarFeaAlan fa = MantarFeaCoz(f, ayar, kolonPerde, ReferenceEquals(f, floor) ? sonuc.Gunluk : null);
                if (fa != null)
                {
                    feaAlanlar.Add(fa);
                    if (fa.Rapor != null) { fa.Rapor.Kat = f.Name; rapor.Fea.Add(fa.Rapor); }
                }
            }
            sonuc.FeaVar = feaAlanlar.Count > 0;

            // Plak sınırı: kat eleman birleşimi + mantar şeritleri.
            var plak = new List<Geometry>();
            if (elemUnion != null && !elemUnion.IsEmpty) plak.Add(elemUnion);

            var ham = new List<MantarIlaveKutu>();
            foreach (var key in sira)
            {
                var e = zarf[key];
                BeamInfo beam = e.beam;
                if (TryBuildBeamStripPolygon(beam, 0, 0, factory, out Geometry serit) && serit != null && !serit.IsEmpty)
                    plak.Add(serit);
                if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d pStart)) continue;
                if (!_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d pEnd)) continue;
                Point2d a = pStart, b = pEnd;
                NormalizeBeamDirection(beam.FixedAxisId, ref a, ref b);
                bool ters = a.GetDistanceTo(pStart) > 1e-6;
                double asUstA = ters ? e.ustSag : e.ustSol, asUstB = ters ? e.ustSol : e.ustSag;
                double asAltA = ters ? e.altSag : e.altSol, asAltB = ters ? e.altSol : e.altSag;
                Vector2d dir = b - a;
                double L = dir.Length;
                if (L < 30.0) continue;
                Vector2d u = dir / L;
                bool yatay = Math.Abs(u.X) > 0.9995;
                bool dusey = Math.Abs(u.Y) > 0.9995;
                if (!yatay && !dusey || beam.IsArc) { sonuc.EgikKiris++; continue; }
                sonuc.EslesenKiris++;
                Vector2d perp = new Vector2d(-u.Y, u.X);
                double hw = beam.WidthCm / 2.0;
                ComputeBeamEdgeOffsets(beam.OffsetRaw, hw, out double upperEdge, out double lowerEdge);
                Point2d ca = a + perp * ((upperEdge + lowerEdge) / 2.0);

                // Mesnetler: şerit genişliği (b) boyunca kolon/perde ile örtülen aralıklar. Tek eksen çizgisi yerine bant
                // kullanılır: kolon şerit eksenine göre kaymış (karşılıklı olmayan) olsa da şeride değiyorsa mesnet sayılır;
                // yüz, kolonun şerit doğrultusundaki izdüşümüdür.
                const double Uzat = 400.0;
                List<(double t0, double t1)> Ortulu(Geometry kesici)
                {
                    var l = new List<(double t0, double t1)>();
                    if (kolonPerde == null || kolonPerde.IsEmpty || kesici == null) return l;
                    try
                    {
                        Geometry kes = kesici.Intersection(kolonPerde);
                        for (int i = 0; i < kes.NumGeometries; i++)
                        {
                            Geometry gi = kes.GetGeometryN(i);
                            if (gi == null || gi.IsEmpty) continue;
                            double t0 = double.MaxValue, t1 = double.MinValue;
                            foreach (Coordinate c in gi.Coordinates)
                            {
                                double t = (c.X - ca.X) * u.X + (c.Y - ca.Y) * u.Y;
                                t0 = Math.Min(t0, t); t1 = Math.Max(t1, t);
                            }
                            if (t1 - t0 > 1.0) l.Add((t0, t1));
                        }
                    }
                    catch { l.Clear(); }
                    return l;
                }
                Point2d q0 = ca - u * Uzat, q1 = ca + u * (L + Uzat);
                double yb = Math.Max(1.0, (upperEdge - lowerEdge) / 2.0 - 1.0);
                Geometry bant = factory.CreatePolygon(new[]
                {
                    new Coordinate(q0.X + perp.X * yb, q0.Y + perp.Y * yb), new Coordinate(q1.X + perp.X * yb, q1.Y + perp.Y * yb),
                    new Coordinate(q1.X - perp.X * yb, q1.Y - perp.Y * yb), new Coordinate(q0.X - perp.X * yb, q0.Y - perp.Y * yb),
                    new Coordinate(q0.X + perp.X * yb, q0.Y + perp.Y * yb)
                });
                var ortulu = Ortulu(bant);
                var cizgiOrt = Ortulu(factory.CreateLineString(new[] { new Coordinate(q0.X, q0.Y), new Coordinate(q1.X, q1.Y) }));
                ortulu.Sort((p, q) => p.t0.CompareTo(q.t0));
                // Bitişik/örtüşen aralıkları birleştir (kolon + perde yan yana).
                for (int i = 0; i + 1 < ortulu.Count;)
                {
                    if (ortulu[i + 1].t0 <= ortulu[i].t1 + 2.0)
                    {
                        ortulu[i] = (ortulu[i].t0, Math.Max(ortulu[i].t1, ortulu[i + 1].t1));
                        ortulu.RemoveAt(i + 1);
                    }
                    else i++;
                }
                const double DugumTol = 40.0;
                (double t0, double t1)? mesA = null, mesB = null;
                foreach (var o in ortulu)
                {
                    if (o.t0 <= DugumTol && o.t1 >= -DugumTol && o.t1 < L * 0.5) mesA = o;
                    if (o.t1 >= L - DugumTol && o.t0 <= L + DugumTol && o.t0 > L * 0.5) mesB = o;
                }
                bool cizgiA = cizgiOrt.Any(o => o.t0 <= DugumTol && o.t1 >= -DugumTol && o.t1 < L * 0.5);
                bool cizgiB = cizgiOrt.Any(o => o.t1 >= L - DugumTol && o.t0 <= L + DugumTol && o.t0 > L * 0.5);
                double faceA = mesA.HasValue ? Math.Max(0.0, mesA.Value.t1) : 0.0;
                double faceB = mesB.HasValue ? Math.Min(L, mesB.Value.t0) : L;
                double ln = faceB - faceA;
                if (ln < 50.0)
                {
                    sonuc.Gunluk.Add(string.Format(ci, "{0}: net aciklik {1:0} cm (<50), atlandi", e.ad, ln));
                    continue;
                }
                double disA = mesA.HasValue ? mesA.Value.t0 : 0.0;
                double disB = mesB.HasValue ? mesB.Value.t1 : L;

                MantarIlaveKutu Kutu(double t0, double t1, bool ust, double ihtiyac, string kaynak)
                {
                    Point2d p0 = ca + u * t0, p1 = ca + u * t1;
                    double c0 = lowerEdge - (upperEdge + lowerEdge) / 2.0, c1 = upperEdge - (upperEdge + lowerEdge) / 2.0;
                    Point2d k0 = p0 + perp * c0, k1 = p1 + perp * c1;
                    return new MantarIlaveKutu
                    {
                        X0 = Math.Min(k0.X, k1.X), X1 = Math.Max(k0.X, k1.X), Y0 = Math.Min(k0.Y, k1.Y), Y1 = Math.Max(k0.Y, k1.Y),
                        Yatay = yatay, Ust = ust, Ihtiyac = ihtiyac, KalinlikCm = beam.HeightCm, Kaynak = kaynak, Serit = true
                    };
                }

                double ustBoy = Math.Max(0.05, ayar.UstBoyOrani) * ln;
                double feUstA = 0, feUstB = 0, feAlt = 0;
                if (feaAlanlar.Count > 0)
                {
                    double Ser(double t, bool ust) => MantarFeaSeritOrt(feaAlanlar, ca.X + u.X * t, ca.Y + u.Y * t, perp.X, perp.Y, beam.WidthCm, yatay, ust);
                    for (double t = 0; t <= ustBoy + 0.5; t += 20.0)
                    {
                        feUstA = Math.Max(feUstA, Ser(faceA + 1.0 + t, true));
                        feUstB = Math.Max(feUstB, Ser(faceB - 1.0 - t, true));
                    }
                    double adim = Math.Max(20.0, ln / 30.0);
                    for (double t = faceA + 1.0; t <= faceB - 1.0; t += adim) feAlt = Math.Max(feAlt, Ser(t, false));
                    sonuc.Gunluk.Add(string.Format(ci, "{0}: FEA ust sol/sag {1:0.00}/{2:0.00} alt {3:0.00} | GPR ust {4:0.00}/{5:0.00} alt {6:0.00}",
                        e.ad, ters ? feUstB : feUstA, ters ? feUstA : feUstB, feAlt, ters ? asUstB : asUstA, ters ? asUstA : asUstB, Math.Max(e.ac, Math.Max(asAltA, asAltB))));
                    asUstA = Math.Max(asUstA, feUstA); asUstB = Math.Max(asUstB, feUstB);
                }
                {
                    // Hesap raporu: sol üst (0), açıklık alt (1), sağ üst (2) — GPR adlandırması.
                    staZarf.TryGetValue(key, out double[] st);
                    st = st ?? new double[6];
                    var rs = new MantarRaporSerit { Ad = e.ad, Yatay = yatay, BCm = beam.WidthCm, DCm = beam.HeightCm, LnCm = ln };
                    double gA = mesA.HasValue ? Math.Min(ayar.AltMesnetGirisCm, faceA - disA) : 0.0;
                    double gB = mesB.HasValue ? Math.Min(ayar.AltMesnetGirisCm, disB - faceB) : 0.0;
                    MantarIlaveKutu bA = Kutu(disA, faceA + ustBoy, true, 0, ""), bB = Kutu(faceB - ustBoy, disB, true, 0, ""), bAlt = Kutu(faceA - gA, faceB + gB, false, 0, "");
                    double[] R(MantarIlaveKutu q) => new[] { q.X0, q.Y0, q.X1, q.Y1 };
                    rs.M[0] = st[3]; rs.M[1] = st[4]; rs.M[2] = st[5];
                    rs.AsSta[0] = st[0]; rs.AsSta[1] = st[1]; rs.AsSta[2] = st[2];
                    rs.AsKural[0] = e.ustSol; rs.AsKural[1] = Math.Max(e.ac, Math.Max(e.altSol, e.altSag)); rs.AsKural[2] = e.ustSag;
                    rs.AsFe[0] = ters ? feUstB : feUstA; rs.AsFe[1] = feAlt; rs.AsFe[2] = ters ? feUstA : feUstB;
                    rs.AsGerek[0] = ters ? asUstB : asUstA; rs.AsGerek[1] = Math.Max(rs.AsKural[1], feAlt); rs.AsGerek[2] = ters ? asUstA : asUstB;
                    rs.Bolge[0] = R(ters ? bB : bA); rs.Bolge[1] = R(bAlt); rs.Bolge[2] = R(ters ? bA : bB);
                    for (int i = 0; i < 3; i++) rs.Var[i] = rs.AsSta[i] > 0.01 || rs.AsGerek[i] > 0.01;
                    rapor.Seritler.Add(rs);
                }
                if (asUstA - baseUst > MantarIlaveTol(ayar))
                    ham.Add(Kutu(disA, faceA + ustBoy, true, asUstA - baseUst, e.ad + (ters ? " sag" : " sol")));
                if (asUstB - baseUst > MantarIlaveTol(ayar))
                    ham.Add(Kutu(faceB - ustBoy, disB, true, asUstB - baseUst, e.ad + (ters ? " sol" : " sag")));
                double asAlt = Math.Max(e.ac, Math.Max(asAltA, asAltB));
                asAlt = Math.Max(asAlt, feAlt);
                if (asAlt - baseAlt > MantarIlaveTol(ayar))
                {
                    double gA = mesA.HasValue ? Math.Min(ayar.AltMesnetGirisCm, faceA - disA) : 0.0;
                    double gB = mesB.HasValue ? Math.Min(ayar.AltMesnetGirisCm, disB - faceB) : 0.0;
                    ham.Add(Kutu(faceA - gA, faceB + gB, false, asAlt - baseAlt, e.ad));
                }
                sonuc.Gunluk.Add(string.Format(ci,
                    "{0}: ln={1:0} ust sol/sag {2:0.00}/{3:0.00} (ana {4:0.00}) alt {5:0.00} (ana {6:0.00}) | mesnet sol/sag {7}/{8}{9}",
                    e.ad, ln, ters ? asUstB : asUstA, ters ? asUstA : asUstB, baseUst, asAlt, baseAlt,
                    (ters ? mesB : mesA).HasValue ? "kolon" : "YOK", (ters ? mesA : mesB).HasValue ? "kolon" : "YOK",
                    (mesA.HasValue != cizgiA || mesB.HasValue != cizgiB) ? " (KAYIK KOLON: eksen cizgisi kolonu kesmiyor)" : ""));
            }

            foreach (MantarIlaveKutu k in ham) MantarKademeSec(ayar, k);

            // Birleştirme: aynı tür + doğrultu, enine ≥ %50 örtüşen ve boyuna değen/örtüşen kutular.
            // Üst: her zaman (büyük ihtiyaç); alt: yalnız aynı kademe (komşu açıklık gereksiz büyümesin).
            bool degisti = true;
            while (degisti)
            {
                degisti = false;
                for (int i = 0; i < ham.Count && !degisti; i++)
                {
                    for (int j = i + 1; j < ham.Count; j++)
                    {
                        MantarIlaveKutu p = ham[i], q = ham[j];
                        if (p.Ust != q.Ust || p.Yatay != q.Yatay) continue;
                        if (!p.Ust && (p.CapMm != q.CapMm || p.AralikCm != q.AralikCm)) continue;
                        double pa0 = p.Yatay ? p.X0 : p.Y0, pa1 = p.Yatay ? p.X1 : p.Y1, pc0 = p.Yatay ? p.Y0 : p.X0, pc1 = p.Yatay ? p.Y1 : p.X1;
                        double qa0 = q.Yatay ? q.X0 : q.Y0, qa1 = q.Yatay ? q.X1 : q.Y1, qc0 = q.Yatay ? q.Y0 : q.X0, qc1 = q.Yatay ? q.Y1 : q.X1;
                        double enOrt = Math.Min(pc1, qc1) - Math.Max(pc0, qc0);
                        if (enOrt < 0.5 * Math.Min(pc1 - pc0, qc1 - qc0)) continue;
                        if (Math.Max(pa0, qa0) - Math.Min(pa1, qa1) > 5.0) continue;
                        p.Parca = p.Parcalar().Concat(q.Parcalar()).ToList();
                        p.X0 = Math.Min(p.X0, q.X0); p.X1 = Math.Max(p.X1, q.X1);
                        p.Y0 = Math.Min(p.Y0, q.Y0); p.Y1 = Math.Max(p.Y1, q.Y1);
                        p.Ihtiyac = Math.Max(p.Ihtiyac, q.Ihtiyac);
                        p.KalinlikCm = Math.Min(p.KalinlikCm, q.KalinlikCm);
                        p.Kaynak = p.Kaynak + "+" + q.Kaynak;
                        MantarKademeSec(ayar, p);
                        ham.RemoveAt(j);
                        degisti = true;
                        break;
                    }
                }
            }

            // Plak sınırı (paspayı içi) ile kırp.
            Geometry sinir = null;
            try
            {
                if (plak.Count > 0)
                {
                    Geometry birlesim = NetTopologySuite.Operation.Union.UnaryUnionOp.Union(plak);
                    // Şerit–döşeme arası kıl payı yarıkları kapat.
                    sinir = birlesim.Buffer(1.0).Buffer(-1.0);
                }
            }
            catch { sinir = null; }
            sonuc.Sinir = sinir;
            Geometry ic = null;
            try { if (sinir != null && !sinir.IsEmpty) ic = sinir.Buffer(-Math.Max(0.0, ayar.PaspayiCm)); } catch { ic = null; }
            foreach (MantarIlaveKutu k in ham)
            {
                if (ic != null && !ic.IsEmpty)
                {
                    try
                    {
                        Geometry kg = factory.ToGeometry(new Envelope(k.X0, k.X1, k.Y0, k.Y1)).Intersection(ic);
                        if (kg == null || kg.IsEmpty) continue;
                        Envelope env = kg.EnvelopeInternal;
                        k.X0 = env.MinX; k.X1 = env.MaxX; k.Y0 = env.MinY; k.Y1 = env.MaxY;
                    }
                    catch { }
                }
                if (k.X1 - k.X0 < 20.0 || k.Y1 - k.Y0 < 20.0) continue;
                (k.Ust ? sonuc.Ust : sonuc.Alt).Add(k);
            }

            if (ayar.DosemeAs != null && ayar.DosemeAs.Count > 0)
            {
                try { MantarDosemeGprKutulari(katlar, ayar, sonuc, factory, ic, baseAlt, baseUst); }
                catch (System.Exception ex) { sonuc.Gunluk.Add("GPR doseme tablosu atlandi: " + ex.Message); }
            }

            // Şerit kutularının kapsamadığı sonlu eleman ihtiyacı: düğümde ana donatıyı aşan değerler işaretlenir.
            if (feaAlanlar.Count > 0)
            {
                MantarFeaAlan fa = feaAlanlar[0];
                bool Kapsar(List<MantarIlaveKutu> liste, bool yt, double x, double y) =>
                    liste.Any(k => k.Yatay == yt && x >= k.X0 - 10 && x <= k.X1 + 10 && y >= k.Y0 - 10 && y <= k.Y1 + 10);
                for (int i = 0; i < fa.X.Length; i++)
                {
                    if (!fa.Aktif[i]) continue;
                    double x = fa.X[i], y = fa.Y[i];
                    try
                    {
                        var pt = factory.CreatePoint(new Coordinate(x, y));
                        if (ic != null && !ic.IsEmpty && !ic.Contains(pt)) continue;
                        if (kolonPerde != null && !kolonPerde.IsEmpty && kolonPerde.Distance(pt) < 5.0) continue;
                    }
                    catch { continue; }
                    void Isaret(double deger, double ana, bool ust, bool yt)
                    {
                        if (deger - ana <= MantarIlaveAsTolCm2 || Kapsar(ust ? sonuc.Ust : sonuc.Alt, yt, x, y)) return;
                        sonuc.FeaIsaret.Add(new MantarFeaIsaret { X = x, Y = y, Deger = deger, Ust = ust, Yatay = yt, Dugum = i });
                    }
                    Isaret(fa.AsxAlt[i], baseAlt, false, true);
                    Isaret(fa.AsyAlt[i], baseAlt, false, false);
                    Isaret(fa.AsxUst[i], baseUst, true, true);
                    Isaret(fa.AsyUst[i], baseUst, true, false);
                }
                // İşaretli düğümler komşuluğa göre kümelenir; her küme bir ilave kutusu olur (ihtiyaç = kümenin en büyüğü).
                int isaretOnce = sonuc.FeaIsaret.Count, feaKutu = 0;
                foreach (bool ustTur in new[] { false, true })
                    foreach (bool yt in new[] { true, false })
                    {
                        var dg = sonuc.FeaIsaret.Where(q => q.Ust == ustTur && q.Yatay == yt).ToDictionary(q => q.Dugum, q => q.Deger);
                        if (dg.Count == 0) continue;
                        var kok = dg.Keys.ToDictionary(n => n, n => n);
                        int Bul(int n) { while (kok[n] != n) { kok[n] = kok[kok[n]]; n = kok[n]; } return n; }
                        foreach (int[] el in fa.El)
                        {
                            int ilkDugum = -1;
                            foreach (int n in el)
                            {
                                if (!dg.ContainsKey(n)) continue;
                                if (ilkDugum < 0) ilkDugum = n; else kok[Bul(n)] = Bul(ilkDugum);
                            }
                        }
                        double ana = ustTur ? baseUst : baseAlt;
                        foreach (var kume in dg.Keys.GroupBy(Bul))
                        {
                            double ihtiyac = kume.Max(n => dg[n]) - ana;
                            if (ihtiyac < 0.30) continue; // tek tük küçük aşım: işaret olarak kalır
                            double x0 = kume.Min(n => fa.X[n]) - 40, x1 = kume.Max(n => fa.X[n]) + 40;
                            double y0 = kume.Min(n => fa.Y[n]) - 40, y1 = kume.Max(n => fa.Y[n]) + 40;
                            // Çubuk boyu en az 150 cm, bant en az 60 cm.
                            double boyEk = (150.0 - (yt ? x1 - x0 : y1 - y0)) / 2.0, enEk = (60.0 - (yt ? y1 - y0 : x1 - x0)) / 2.0;
                            if (boyEk > 0) { if (yt) { x0 -= boyEk; x1 += boyEk; } else { y0 -= boyEk; y1 += boyEk; } }
                            if (enEk > 0) { if (yt) { y0 -= enEk; y1 += enEk; } else { x0 -= enEk; x1 += enEk; } }
                            if (ic != null && !ic.IsEmpty)
                            {
                                try
                                {
                                    Geometry kg = factory.ToGeometry(new Envelope(x0, x1, y0, y1)).Intersection(ic);
                                    if (kg == null || kg.IsEmpty) continue;
                                    Envelope env = kg.EnvelopeInternal;
                                    x0 = env.MinX; x1 = env.MaxX; y0 = env.MinY; y1 = env.MaxY;
                                }
                                catch { }
                            }
                            if (x1 - x0 < 20.0 || y1 - y0 < 20.0) continue;
                            double kal = kume.Max(n => fa.Kal[n]);
                            var kutu = new MantarIlaveKutu
                            {
                                X0 = x0, X1 = x1, Y0 = y0, Y1 = y1, Yatay = yt, Ust = ustTur, Ihtiyac = ihtiyac,
                                KalinlikCm = kal > 1.0 ? kal : 20.0, Kaynak = "FEA " + kume.Count() + " dugum"
                            };
                            MantarKademeSec(ayar, kutu);
                            (ustTur ? sonuc.Ust : sonuc.Alt).Add(kutu);
                            feaKutu++;
                        }
                    }
                // Üst: kolon çevresinde örtüşen (şerit + sonlu eleman) aynı doğrultulu kutular tek kutu olur; büyük ihtiyaç geçerli.
                for (bool birlesti = true; birlesti;)
                {
                    birlesti = false;
                    for (int i = 0; i < sonuc.Ust.Count && !birlesti; i++)
                        for (int j = i + 1; j < sonuc.Ust.Count; j++)
                        {
                            MantarIlaveKutu p = sonuc.Ust[i], q = sonuc.Ust[j];
                            if (p.Yatay != q.Yatay) continue;
                            if (Math.Min(p.X1, q.X1) - Math.Max(p.X0, q.X0) < -50.0 || Math.Min(p.Y1, q.Y1) - Math.Max(p.Y0, q.Y0) < -50.0) continue;
                            // Birleşik kutu kolon bölgesi ölçüsünü aşmasın (zincirleme büyüme olmasın).
                            if (Math.Max(p.X1, q.X1) - Math.Min(p.X0, q.X0) > 500.0 || Math.Max(p.Y1, q.Y1) - Math.Min(p.Y0, q.Y0) > 500.0) continue;
                            p.Parca = p.Parcalar().Concat(q.Parcalar()).ToList();
                            p.X0 = Math.Min(p.X0, q.X0); p.X1 = Math.Max(p.X1, q.X1);
                            p.Y0 = Math.Min(p.Y0, q.Y0); p.Y1 = Math.Max(p.Y1, q.Y1);
                            p.Ihtiyac = Math.Max(p.Ihtiyac, q.Ihtiyac);
                            p.KalinlikCm = Math.Min(p.KalinlikCm, q.KalinlikCm);
                            p.Kaynak = p.Kaynak + "+" + q.Kaynak;
                            MantarKademeSec(ayar, p);
                            sonuc.Ust.RemoveAt(j);
                            birlesti = true;
                            break;
                        }
                }
                sonuc.FeaIsaret.RemoveAll(q => Kapsar(q.Ust ? sonuc.Ust : sonuc.Alt, q.Yatay, q.X, q.Y));
                sonuc.Gunluk.Add("FEA: serit disi " + isaretOnce + " nokta -> " + feaKutu + " kutu");
                sonuc.Gunluk.Add("FEA: serit disi isaret alt=" + sonuc.FeaIsaret.Count(q => !q.Ust) + " ust=" + sonuc.FeaIsaret.Count(q => q.Ust));
            }
            // Konstrüktif üst ilave (seçenek): ihtiyaç olmasa da her kolonun çevresine iki doğrultuda, her perdeye dik
            // doğrultuda en küçük kademe (ana aralıkla en küçük çap). Var olan üst kutunun kapsadığı yere yeniden konmaz.
            if (ayar.KonstruktifUst && _sonKolonPerdeParca != null && _sonKolonPerdeParca.Count > 0)
            {
                double c = Math.Max(30.0, ayar.KonstruktifBoyCm);
                double kal = sonuc.Ust.Concat(sonuc.Alt).Select(k => k.KalinlikCm).DefaultIfEmpty(0).Max();
                if (kal < 1.0 && feaAlanlar.Count > 0) kal = feaAlanlar[0].Kal.Max();
                if (kal < 1.0) kal = 20.0;
                int eklenen = 0;
                void Ekle(double x0, double y0, double x1, double y1, bool yt)
                {
                    if (x1 - x0 < 20.0 || y1 - y0 < 20.0) return;
                    var kutu = new MantarIlaveKutu { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1, Yatay = yt, Ust = true, Ihtiyac = 0.01, KalinlikCm = kal, Kaynak = "konstruktif" };
                    MantarKademeSec(ayar, kutu);
                    sonuc.Ust.Add(kutu);
                    eklenen++;
                }
                foreach (Geometry parca in _sonKolonPerdeParca)
                {
                    if (parca == null || parca.IsEmpty) continue;
                    Envelope e = parca.EnvelopeInternal;
                    bool perdeY = e.Height >= 3.0 * e.Width, perdeX = e.Width >= 3.0 * e.Height;
                    foreach (bool yt in new[] { true, false })
                    {
                        // Perdede yalnız perdeye dik çubuklar.
                        if (perdeY && !yt || perdeX && yt) continue;
                        bool perde = perdeX || perdeY;
                        var hedef = new Envelope(
                            perde && !yt ? e.MinX : e.MinX - c, perde && !yt ? e.MaxX : e.MaxX + c,
                            perde && yt ? e.MinY : e.MinY - c, perde && yt ? e.MaxY : e.MaxY + c);
                        var parcalar = new List<Envelope>();
                        try
                        {
                            Geometry g = ic != null && !ic.IsEmpty ? factory.ToGeometry(hedef).Intersection(ic) : factory.ToGeometry(hedef);
                            for (int i = 0; i < g.NumGeometries; i++)
                                if (g.GetGeometryN(i) is Polygon pp && !pp.IsEmpty) parcalar.Add(pp.EnvelopeInternal);
                        }
                        catch { continue; }
                        foreach (Envelope r in parcalar)
                        {
                            var ortusen = sonuc.Ust.Where(k => k.Yatay == yt
                                && Math.Min(k.X1, r.MaxX) - Math.Max(k.X0, r.MinX) > 5.0 && Math.Min(k.Y1, r.MaxY) - Math.Max(k.Y0, r.MinY) > 5.0).ToList();
                            if (!perde)
                            {
                                if (ortusen.Count == 0 || ayar.Sadelestir) { Ekle(r.MinX, r.MinY, r.MaxX, r.MaxY, yt); continue; }
                                // Kolonda ilave zaten var: kutu konstrüktif bölgeyi de kapsayacak kadar büyür.
                                MantarIlaveKutu v = ortusen.OrderByDescending(k => k.Ihtiyac).First();
                                v.X0 = Math.Min(v.X0, r.MinX); v.X1 = Math.Max(v.X1, r.MaxX);
                                v.Y0 = Math.Min(v.Y0, r.MinY); v.Y1 = Math.Max(v.Y1, r.MaxY);
                                continue;
                            }
                            // Perde: perde boyunca, var olan kutuların (enine en az yarı yarıya) kapsamadığı aralıklar.
                            bool boyY = yt; // çubuk X ise perde Y boyunca uzanır
                            double a0 = boyY ? r.MinY : r.MinX, a1 = boyY ? r.MaxY : r.MaxX;
                            double en0 = boyY ? r.MinX : r.MinY, en1 = boyY ? r.MaxX : r.MaxY;
                            var dolu = new List<double[]>();
                            foreach (MantarIlaveKutu k in ortusen)
                            {
                                double ke0 = boyY ? k.X0 : k.Y0, ke1 = boyY ? k.X1 : k.Y1;
                                if (Math.Min(ke1, en1) - Math.Max(ke0, en0) < 0.5 * (en1 - en0)) continue;
                                dolu.Add(new[] { boyY ? k.Y0 : k.X0, boyY ? k.Y1 : k.X1 });
                            }
                            dolu.Sort((p, q) => p[0].CompareTo(q[0]));
                            double bas = a0;
                            foreach (double[] d in dolu)
                            {
                                if (d[0] - bas >= 60.0) { if (boyY) Ekle(en0, bas, en1, d[0], yt); else Ekle(bas, en0, d[0], en1, yt); }
                                bas = Math.Max(bas, d[1]);
                            }
                            if (a1 - bas >= 60.0) { if (boyY) Ekle(en0, bas, en1, a1, yt); else Ekle(bas, en0, a1, en1, yt); }
                        }
                    }
                }
                sonuc.FeaIsaret.RemoveAll(q => q.Ust && sonuc.Ust.Any(k => k.Yatay == q.Yatay && q.X >= k.X0 - 10 && q.X <= k.X1 + 10 && q.Y >= k.Y0 - 10 && q.Y <= k.Y1 + 10));
                sonuc.Gunluk.Add("Konstruktif ust: " + eklenen + " kutu (boy " + c.ToString("0", ci) + " cm)");
            }

            if (ayar.IsiHaritasi && feaAlanlar.Count > 0)
            {
                try { MantarIsiVerisi(sonuc, feaAlanlar[0], baseAlt, baseUst, ayar); MantarAnaOneri(sonuc, ayar); }
                catch (System.Exception ex) { sonuc.Gunluk.Add("Isi haritasi atlandi: " + ex.Message); }
            }
            if (ayar.Sadelestir && _sonKolonPerdeParca != null && _sonKolonPerdeParca.Count > 0)
            {
                try { MantarUstSadelestir(ayar, sonuc); }
                catch (System.Exception ex) { sonuc.Gunluk.Add("Sadelestirme atlandi: " + ex.Message); }
            }
            try { MantarSinirIciKirp(sonuc, factory, sinir, Math.Max(0.0, ayar.PaspayiCm)); }
            catch (System.Exception ex) { sonuc.Gunluk.Add("Sinir kirpma atlandi: " + ex.Message); }
            rapor.Sinir = sonuc.Sinir; rapor.Dugum = sonuc.IsiDugum; rapor.Ag = sonuc.IsiAg;
            if (sonuc.IsiKalinlik > 1.0) rapor.Kalinliklar.Add(sonuc.IsiKalinlik);
            rapor.DerinKiris = sonuc.DerinKiris; rapor.EgikKiris = sonuc.EgikKiris; rapor.GprsizKiris = sonuc.GprsizKiris;
            int capDisi = sonuc.Ust.Concat(sonuc.Alt).Count(q => q.CapDisi), yetmezSay = sonuc.Ust.Concat(sonuc.Alt).Count(q => q.Yetmez);
            if (capDisi + yetmezSay > 0) sonuc.Gunluk.Add("Cap: proje caplari disina cikan " + capDisi + " kutu, yetmeyen " + yetmezSay + " kutu");

            return sonuc;
        }

        /// <summary>İlave kopyası: başlık, plak sınırı (yazdırılmaz katman) ve kutular + ø/aralık yazıları.</summary>
        private int DrawMantarIlaveOnCopy(Transaction tr, BlockTableRecord btr, Database db, MantarIlaveSonuc sonuc, bool ust,
            MantarIlaveAyar ayar, double offsetX, double offsetY, (double Xmin, double Xmax, double Ymin, double Ymax) ext, bool benzerKatVar)
        {
            double mul = TemelFoundationAnnotMul;
            string baslik = string.Format(CultureInfo.InvariantCulture, "{0} ILAVE DONATI (ANA DONATI ø{1}/{2})",
                ust ? "UST" : "ALT", ust ? ayar.UstCapMm : ayar.AltCapMm, ust ? ayar.UstAralikCm : ayar.AltAralikCm);
            var pos = new Point3d(offsetX + (ext.Xmin + ext.Xmax) / 2.0, offsetY + ext.Ymax + 85.0 + (benzerKatVar ? 10.0 : 0.0), 0);
            AppendEntity(tr, btr, MakeCenteredText(tr, db, LayerBaslik, 20 * mul, baslik, pos));

            MantarIlaveKatmanHazirla(tr, db);
            if (sonuc.Sinir != null && !sonuc.Sinir.IsEmpty)
            {
                for (int i = 0; i < sonuc.Sinir.NumGeometries; i++)
                {
                    if (!(sonuc.Sinir.GetGeometryN(i) is Polygon pg) || pg.IsEmpty) continue;
                    MantarIlaveHalkaCiz(tr, btr, pg.ExteriorRing.Coordinates, offsetX, offsetY);
                    for (int h = 0; h < pg.NumInteriorRings; h++)
                        MantarIlaveHalkaCiz(tr, btr, pg.GetInteriorRingN(h).Coordinates, offsetX, offsetY);
                }
            }

            List<MantarIlaveKutu> kutular = ust ? sonuc.Ust : sonuc.Alt;
            foreach (MantarIlaveKutu k in kutular)
            {
                string katman = k.Yatay ? LayerMantarKutuX : LayerMantarKutuY;
                var pl = new Polyline();
                pl.AddVertexAt(0, new Point2d(k.X0 + offsetX, k.Y0 + offsetY), 0, 0, 0);
                pl.AddVertexAt(1, new Point2d(k.X1 + offsetX, k.Y0 + offsetY), 0, 0, 0);
                pl.AddVertexAt(2, new Point2d(k.X1 + offsetX, k.Y1 + offsetY), 0, 0, 0);
                pl.AddVertexAt(3, new Point2d(k.X0 + offsetX, k.Y1 + offsetY), 0, 0, 0);
                pl.Closed = true;
                pl.Layer = katman;
                pl.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
                AppendEntity(tr, btr, pl);
                pl.XData = new ResultBuffer(
                    new TypedValue((int)DxfCode.ExtendedDataRegAppName, MantarIlaveRegApp),
                    new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(k.Ust ? 1 : 0)),
                    new TypedValue((int)DxfCode.ExtendedDataReal, k.KalinlikCm),
                    new TypedValue((int)DxfCode.ExtendedDataReal, ayar.PaspayiCm));

                // X ve Y kutuları üst üste geldiğinde yazılar çakışmasın: X yazısı yukarı, Y yazısı sola kayar.
                var orta = new Point3d(
                    (k.X0 + k.X1) / 2.0 + offsetX - (k.Yatay ? 0.0 : Math.Min(40.0, (k.X1 - k.X0) / 4.0)),
                    (k.Y0 + k.Y1) / 2.0 + offsetY + (k.Yatay ? Math.Min(40.0, (k.Y1 - k.Y0) / 4.0) : 0.0), 0);
                string yazi = k.Yetmez
                    ? string.Format(CultureInfo.InvariantCulture, "{0} yetmez ({1:0.0} cm2/m)", k.Yazi, k.Ihtiyac)
                    : k.Yazi;
                var t = new DBText
                {
                    Layer = katman,
                    Color = Color.FromColorIndex(ColorMethod.ByLayer, 256),
                    Height = 20.0 * mul,
                    WidthFactor = 0.85,
                    TextString = yazi,
                    Rotation = k.Yatay ? 0.0 : Math.PI / 2.0,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                    Position = orta,
                    AlignmentPoint = orta
                };
                AppendEntity(tr, btr, t);
                try { t.AdjustAlignment(db); } catch { }
            }
            // Şerit dışı sonlu eleman ihtiyacı: düğümde gereken toplam As (cm²/m), çubuk doğrultusunda yazılır.
            foreach (MantarFeaIsaret q in sonuc.FeaIsaret)
            {
                if (q.Ust != ust) continue;
                var np = new Point3d(q.X + offsetX, q.Y + offsetY, 0);
                var ft = new DBText
                {
                    Layer = LayerMantarIlaveFea,
                    Color = Color.FromColorIndex(ColorMethod.ByLayer, 256),
                    Height = 7.0 * mul,
                    WidthFactor = 0.85,
                    TextString = q.Deger.ToString("0.0", CultureInfo.InvariantCulture),
                    Rotation = q.Yatay ? 0.0 : Math.PI / 2.0,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = q.Yatay ? TextVerticalMode.TextBottom : TextVerticalMode.TextTop,
                    Position = np,
                    AlignmentPoint = np
                };
                AppendEntity(tr, btr, ft);
                try { ft.AdjustAlignment(db); } catch { }
            }
            return kutular.Count;
        }

        private static void MantarIlaveHalkaCiz(Transaction tr, BlockTableRecord btr, Coordinate[] halka, double offsetX, double offsetY)
        {
            if (halka == null || halka.Length < 4) return;
            var pl = new Polyline();
            int n = halka.Length;
            if (halka[0].Equals2D(halka[n - 1])) n--;
            for (int i = 0; i < n; i++)
                pl.AddVertexAt(i, new Point2d(halka[i].X + offsetX, halka[i].Y + offsetY), 0, 0, 0);
            pl.Closed = true;
            pl.Layer = LayerMantarIlaveSinir;
            pl.Color = Color.FromColorIndex(ColorMethod.ByLayer, 256);
            AppendEntity(tr, btr, pl);
        }

        private static void MantarIlaveKatmanHazirla(Transaction tr, Database db)
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            void Ac(string ad, short aci, bool yazdir)
            {
                if (lt.Has(ad)) return;
                if (!lt.IsWriteEnabled) lt.UpgradeOpen();
                var rec = new LayerTableRecord
                {
                    Name = ad,
                    Color = Color.FromColorIndex(ColorMethod.ByAci, aci),
                    LineWeight = LineWeight.LineWeight020,
                    IsPlottable = yazdir
                };
                lt.Add(rec);
                tr.AddNewlyCreatedDBObject(rec, true);
            }
            // KUTU X/Y: Rd. Temel Planı ile aynı katman; yoksa TEMELDONATI renkleriyle açılır.
            if (!lt.Has(LayerMantarKutuX))
            {
                if (!lt.IsWriteEnabled) lt.UpgradeOpen();
                var rec = new LayerTableRecord { Name = LayerMantarKutuX, Color = TemelIlaveDonatiFromPdf.BoxColor(TemelIlaveDonatiFromPdf.Yon.XAlt), LineWeight = LineWeight.LineWeight020 };
                lt.Add(rec); tr.AddNewlyCreatedDBObject(rec, true);
            }
            if (!lt.Has(LayerMantarKutuY))
            {
                if (!lt.IsWriteEnabled) lt.UpgradeOpen();
                var rec = new LayerTableRecord { Name = LayerMantarKutuY, Color = TemelIlaveDonatiFromPdf.BoxColor(TemelIlaveDonatiFromPdf.Yon.YAlt), LineWeight = LineWeight.LineWeight020 };
                lt.Add(rec); tr.AddNewlyCreatedDBObject(rec, true);
            }
            Ac(LayerMantarIlaveSinir, 8, false);
            Ac(LayerMantarIlaveFea, 30, false);
            var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
            if (!rat.Has(MantarIlaveRegApp))
            {
                rat.UpgradeOpen();
                var app = new RegAppTableRecord { Name = MantarIlaveRegApp };
                rat.Add(app);
                tr.AddNewlyCreatedDBObject(app, true);
            }
        }

        /// <summary>Test/inceleme: MI_LOG ortam değişkeni bir dosya yolu ise kiriş ve kutu dökümü eklenir.</summary>
        private static void MantarIlaveGunlukYaz(FloorInfo floor, MantarIlaveSonuc s)
        {
            string yol = Environment.GetEnvironmentVariable("MI_LOG");
            if (string.IsNullOrEmpty(yol) || s == null) return;
            try
            {
                var ci = CultureInfo.InvariantCulture;
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("KAT " + floor.Name + " eslesen=" + s.EslesenKiris + " derin=" + s.DerinKiris + " egik=" + s.EgikKiris + " gprsiz=" + s.GprsizKiris);
                foreach (string g in s.Gunluk) sb.AppendLine("  " + g);
                foreach (MantarIlaveKutu k in s.Alt.Concat(s.Ust))
                    sb.AppendLine(string.Format(ci, "  KUTU {0} {1} x {2:0}..{3:0} y {4:0}..{5:0} ihtiyac {6:0.00} -> {7}{8} [{9}]",
                        k.Ust ? "UST" : "ALT", k.Yatay ? "X" : "Y", k.X0, k.X1, k.Y0, k.Y1, k.Ihtiyac, k.Yazi, k.Yetmez ? " YETMEZ" : "", k.Kaynak));
                System.IO.File.AppendAllText(yol, sb.ToString());
            }
            catch { }
        }
    }
}
