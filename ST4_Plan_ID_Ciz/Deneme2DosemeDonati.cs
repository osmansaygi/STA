using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using ST4Yardimci;

namespace ST4PlanIdCiz
{
    /// <summary>DENEME2: donatılı kopyada bir döşemenin eksen artısı merkezi ve X / Y donatı doğrultuları (rad, WCS).</summary>
    public readonly struct Deneme2EksenKaydi
    {
        public Deneme2EksenKaydi(int copyNo, int slabId, double x, double y, double angleX, double angleY, double areaCm2, Point2d[] quad,
            double thicknessCm = 0, double? ustKotM = null, bool donatiYok = false)
        {
            DonatiYok = donatiYok;
            AreaCm2 = areaCm2;
            Quad = quad;
            ThicknessCm = thicknessCm;
            UstKotM = ustKotM;
            CopyNo = copyNo;
            SlabId = slabId;
            X = x;
            Y = y;
            AngleX = angleX;
            AngleY = angleY;
        }
        public int CopyNo { get; }
        public int SlabId { get; }
        public double X { get; }
        public double Y { get; }
        public double AngleX { get; }
        public double AngleY { get; }
        /// <summary>Döşeme ham eksen dörtgeni alanı: büyük döşemenin şeridi önce çizilir (sıra çizgisi merkezinden geçsin).</summary>
        public double AreaCm2 { get; }
        /// <summary>Döşeme ham eksen dörtgeni (aks–aks, kapalı halka): çizilmiş döşemeye sonraki şeritler girmez.</summary>
        public Point2d[] Quad { get; }
        /// <summary>ST4 döşeme kalınlığı (cm).</summary>
        public double ThicknessCm { get; }
        /// <summary>ST4 döşeme üst kotu (m): süreklilik (L/4) etiket/kot yazısı yerine bununla.</summary>
        public double? UstKotM { get; }
        /// <summary>Merdivene bağlı ara sahanlık: donatı çizilmez, şeritler bu döşemede durur.</summary>
        public bool DonatiYok { get; }
    }

    /// <summary>
    /// DENEME2: kalıp planı commit edildikten sonra Yardımcı DOSEMEDONATI çekirdeği ile gerçek döşeme donatısı.
    /// Her kopya ve yön için döşemeler sırayla gezilir; artı merkezinden geçen çizgi kat sınırı içinde kat boyunca uzatılır,
    /// önceki şeritlerde çizilen ve eksen doğrultusu farklı döşemelerin aks dörtgeninde kesilir. Sonra GPR yazı/kılavuz çizgileri silinir.
    /// </summary>
    internal static class Deneme2DosemeDonati
    {
        private const string LayerDosemeIsmi = "DOSEME ISMI (BEYKENT)";
        private const string LayerAltDuzAlan = "ALT DUZ ALAN (BEYKENT)";
        private const string LayerKatSiniri = "KAT SINIRI (BEYKENT)";
        private const string LayerDonati = "DONATI (BEYKENT)";
        private const string LayerDonatiYazisi = "DONATI YAZISI (BEYKENT)";
        /// <summary>Konsol/kenar düzü kat sınırına kadar ulaşsın: çizgi kat sınırından bu kadar taşar (cm).</summary>
        private const double KatSiniriTasmaCm = 30.0;
        /// <summary>Çizilmiş açıklık yüzünden bu kadar önce durulur: kiriş geçilir, komşu açıklığa girilmez (cm).</summary>
        private const double CizilmisYuzPayCm = 2.0;
        /// <summary>Yardımcı DosemeDonatiRunner.MinSpanCm ile aynı.</summary>
        private const double MinCizgiCm = 40.0;
        /// <summary>Yardımcı ParkBelowCm: eşleşmeyen ilave bu kadar aşağı taşınır; burada yerine geri alınır.</summary>
        private const double ParkCm = 10000.0;
        /// <summary>Tanı satırları yalnız ST4_DENEME2_TANI=1 ortam değişkeniyle (komut satırını doldurmasın).</summary>
        private static bool Tani => Environment.GetEnvironmentVariable("ST4_DENEME2_TANI") == "1";

        private sealed class Ring
        {
            public Point2d[] Pts;
            public double MinX, MinY, MaxX, MaxY;

            public bool Contains(double x, double y)
            {
                if (x < MinX || x > MaxX || y < MinY || y > MaxY) return false;
                bool inside = false;
                for (int i = 0, j = Pts.Length - 1; i < Pts.Length; j = i++)
                {
                    Point2d a = Pts[i], b = Pts[j];
                    if ((a.Y > y) != (b.Y > y) && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X)
                        inside = !inside;
                }
                return inside;
            }

            /// <summary>Çizgi (p + t·u) ile kenar kesişimlerinin sıralı t değerleri.</summary>
            public List<double> Crossings(Point2d p, Vector2d u)
            {
                var ts = new List<double>();
                for (int i = 0, j = Pts.Length - 1; i < Pts.Length; j = i++)
                {
                    Point2d a = Pts[j], b = Pts[i];
                    Vector2d e = b - a;
                    double den = u.X * e.Y - u.Y * e.X;
                    if (Math.Abs(den) < 1e-12) continue;
                    Vector2d w = a - p;
                    double t = (w.X * e.Y - w.Y * e.X) / den;
                    double s = (w.X * u.Y - w.Y * u.X) / den;
                    if (s < -1e-9 || s > 1 + 1e-9) continue;
                    ts.Add(t);
                }
                ts.Sort();
                return ts;
            }
        }

        internal static void Run(Document doc, IReadOnlyList<Deneme2EksenKaydi> kayitlar, long startHandle,
            IReadOnlyDictionary<int, (DmxDosemeDonati.Rec Rec, double? UstKotM)> dmxBySlabId = null, double yaziCarpani = 1.0)
            => Run(doc, kayitlar, startHandle, dmxBySlabId, yaziCarpani, -1);

        /// <summary>KALIPDUZELT: okuma (kat sınırı, kiriş, döşeme adı) <paramref name="okumaHandle"/> ve sonrası nesnelerden; GPR/park temizliği yalnız <paramref name="startHandle"/> sonrası.</summary>
        internal static void Run(Document doc, IReadOnlyList<Deneme2EksenKaydi> kayitlar, long startHandle,
            IReadOnlyDictionary<int, (DmxDosemeDonati.Rec Rec, double? UstKotM)> dmxBySlabId, double yaziCarpani, long okumaHandle)
        {
            // Şeritler boyunca model alanı dizini bir kez (taramalar yalnız ilgili katman/kutu); hata olsa da bırakılır.
            DosemeDonatiRunner.BeginAutoSession();
            DosemeDonatiRunner.AutoYaziCarpani = yaziCarpani;
            using KalipIlerleme ilerleme = KalipIlerleme.BaslatYoksa("DENEME2 donati", doc?.Editor);
            try { RunCore(doc, kayitlar, startHandle, dmxBySlabId, okumaHandle >= 0 ? okumaHandle : startHandle); }
            finally
            {
                DosemeDonatiRunner.AutoYaziCarpani = 1.0;
                DosemeDonatiRunner.EndAutoSession();
                DosemeDonatiRunner.AutoAdaBoslukIds.Clear();
                DosemeDonatiRunner.AutoTimes = null;
                _govdeler = null;
                _tasiyiciSeg = null;
            }
        }

        private static void RunCore(Document doc, IReadOnlyList<Deneme2EksenKaydi> kayitlar, long startHandle,
            IReadOnlyDictionary<int, (DmxDosemeDonati.Rec Rec, double? UstKotM)> dmxBySlabId, long okumaHandle)
        {
            if (doc == null || kayitlar == null || kayitlar.Count == 0) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;
            if (!DosemeDonatiRunner.PreloadForAuto(ed))
            {
                ed.WriteMessage("\nDENEME2: Doseme donatisi icin geometri kutuphaneleri yuklenemedi; donati cizilmedi.");
                return;
            }

            DosemeDonatiRunner.AutoTimes = Tani ? new long[11] : null;
            DosemeDonatiRunner.AutoGenislikOnbellekTemizle();
            List<Ring> katAll = ReadRings(db, LayerKatSiniri, okumaHandle);
            _govdeler = ReadKirisGovdeleri(db, okumaHandle);
            List<(string Name, Point2d Pos)> etiketler = ReadSlabLabels(db, okumaHandle);
            // Döşeme içi ada boşluk (elle eklenen şaft): adet bandını kesmez, şerit çizgisi boşluktan kaçırılır.
            List<Ring> adaBosluk = ReadAdaBosluklar(db, okumaHandle, kayitlar);
            // KALIPDUZELT: elle dışarı taşınan kat sınırı (serbest kenarda) döşeme dörtgenine katılır; derinlik kenar boyunca
            // değişiyorsa döşeme sanal parçalara bölünür (çıkıntı bandı girinti/çıkıntı kuralıyla ayrı dağıtma alır). Yalnız taşan kenara
            // paralel (dağıtma) yönde; dik (konsol çubuğu) yönde döşeme ST4'teki gibi tektir, çubuklar zaten kat sınırına uzar.
            IReadOnlyList<Deneme2EksenKaydi> kayitX = kayitlar, kayitY = kayitlar;
            if (okumaHandle != startHandle)
            {
                var dmxYeni = dmxBySlabId?.ToDictionary(kv => kv.Key, kv => kv.Value);
                KatSinirUzantisi(db, okumaHandle, kayitlar, katAll, dmxYeni, out List<Deneme2EksenKaydi> ux, out List<Deneme2EksenKaydi> uy,
                    out int uzayan, out int parca);
                if (uzayan > 0)
                {
                    kayitX = ux;
                    kayitY = uy;
                    dmxBySlabId = dmxYeni;
                    ed.WriteMessage("\nKALIPDUZELT: kat siniri disari tasinan {0} doseme genisletildi ({1} parca).", uzayan, parca);
                }
            }
            int seritSayisi = 0, aciklikSayisi = 0;
            int ilerlemeToplam = Math.Max(1, kayitlar.Count * 2), ilerlemeIslenen = 0;
            var atlanan = new List<string>();
            var cizilmeyen = new List<string>();
            var kirinti = new List<string>();
            foreach (int kopyaNo in kayitlar.Select(k => k.CopyNo).Distinct().OrderBy(c => c))
            foreach (DosemeDonatiRunner.DonatiYonu yon in new[] { DosemeDonatiRunner.DonatiYonu.X, DosemeDonatiRunner.DonatiYonu.Y })
            {
                List<Deneme2EksenKaydi> kopya = (yon == DosemeDonatiRunner.DonatiYonu.X ? kayitX : kayitY).Where(k => k.CopyNo == kopyaNo).ToList();
                List<Ring> katRings = katAll.Where(r => kopya.Any(k => r.Contains(k.X, k.Y))).ToList();
                // Döşeme adı (DOSEME ISMI): Yardımcı çekirdeği çizdiği açıklığı bu adla bildirir.
                var adlar = new Dictionary<int, string>();
                var halka = new Dictionary<int, Ring>();
                foreach (Deneme2EksenKaydi k in kopya)
                {
                    Ring r = ToRing(k.Quad);
                    if (r == null) continue;
                    halka[k.SlabId] = r;
                    string ad = etiketler
                        .Where(e => r.Contains(e.Pos.X, e.Pos.Y))
                        .OrderBy(e => e.Pos.GetDistanceTo(new Point2d(k.X, k.Y)))
                        .Select(e => e.Name)
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(ad)) adlar[k.SlabId] = ad;
                }
                // Kimlik: etiket adı yalnız tekse; etiketsiz / aynı adı paylaşan döşeme "#id" (döşeme etiketten değil ST4 alanından tanınır).
                var adSayisi = adlar.Values.GroupBy(v => v, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
                foreach (int sid in adlar.Keys.ToList())
                    if (adSayisi[adlar[sid]] > 1) adlar.Remove(sid);
                foreach (Deneme2EksenKaydi k in kopya)
                    if (!adlar.ContainsKey(k.SlabId)) adlar[k.SlabId] = "#" + k.SlabId;
                string AdOf(Deneme2EksenKaydi k) => adlar.TryGetValue(k.SlabId, out string s) ? s : "#" + k.SlabId;

                if (Tani)
                    foreach (Deneme2EksenKaydi k in kopya)
                    {
                        halka.TryGetValue(k.SlabId, out Ring tr0);
                        ed.WriteMessage("\nDENEME2_TANI kayit kopya={0} id={1} ad={2} x={3:0} y={4:0} kutu={5:0},{6:0},{7:0},{8:0}", k.CopyNo, k.SlabId, AdOf(k), k.X, k.Y,
                            tr0?.MinX ?? 0, tr0?.MinY ?? 0, tr0?.MaxX ?? 0, tr0?.MaxY ?? 0);
                    }
                var alanlar = new List<DosemeDonatiRunner.AutoSlabArea>();
                foreach (Deneme2EksenKaydi k in kopya)
                {
                    if (!halka.TryGetValue(k.SlabId, out Ring hr)) continue;
                    alanlar.Add(new DosemeDonatiRunner.AutoSlabArea
                    {
                        Ring = hr.Pts,
                        Name = AdOf(k),
                        ThicknessCm = k.ThicknessCm,
                        UstKotM = k.UstKotM,
                        MinX = hr.MinX,
                        MinY = hr.MinY,
                        MaxX = hr.MaxX,
                        MaxY = hr.MaxY,
                        Area = k.AreaCm2,
                        DonatiYok = k.DonatiYok
                    });
                }

                // DMX donatısı döşeme adına göre (çekirdek açıklığı DOSEME ISMI adıyla tanır). Yoksa GPR yazısı yolu.
                Dictionary<string, DosemeDonatiRunner.AutoSlabSteel> celikX = null, celikY = null;
                if (dmxBySlabId != null && dmxBySlabId.Count > 0)
                {
                    celikX = new Dictionary<string, DosemeDonatiRunner.AutoSlabSteel>(StringComparer.OrdinalIgnoreCase);
                    celikY = new Dictionary<string, DosemeDonatiRunner.AutoSlabSteel>(StringComparer.OrdinalIgnoreCase);
                    var donatisiz = new HashSet<int>(kopya.Where(k => k.DonatiYok).Select(k => k.SlabId));
                    foreach (var kv in adlar)
                    {
                        if (donatisiz.Contains(kv.Key) || !dmxBySlabId.TryGetValue(kv.Key, out var d)) continue;
                        celikX[kv.Value] = ToSteel(d.Rec.X, d.UstKotM);
                        celikY[kv.Value] = ToSteel(d.Rec.Y, d.UstKotM);
                    }
                }

                // (yön döngüsü yukarıda: KALIPDUZELT parçaları yöne göre farklı kayıt listesi kullanır)
                {
                    bool xYon = yon == DosemeDonatiRunner.DonatiYonu.X;
                    var cizilenAd = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var cizilmis = new List<Ring>();
                    // Girinti/çıkıntı bandı ayrı çizilen konsol: ortak bandı komşunun şeridi geçer, halkası engel değildir.
                    var girintiHalka = new HashSet<Ring>();
                    // Bu yönde çizilmiş açıklıklar (şerit çizgisi noktası, doğrultu, iç yüzler arası aralık): kirişin öbür yanındaki döşeme hizayı sürdürür.
                    var hatlar = new List<(Point2d Q, double Ang, double Lo, double Hi)>();
                    // Merdivene bağlı ara sahanlık: çizilmiş sayılır (donatı yok), şeritler aks dörtgeninde durur.
                    foreach (Deneme2EksenKaydi k in kopya)
                    {
                        if (!k.DonatiYok) continue;
                        cizilenAd.Add(AdOf(k));
                        if (halka.TryGetValue(k.SlabId, out Ring ar)) cizilmis.Add(ar);
                    }
                    // Büyük döşeme önce: sıra çizgisi ana döşemelerin artı merkezinden geçer, küçükler kalan boşlukları doldurur.
                    IEnumerable<Deneme2EksenKaydi> sirali = kopya
                        .OrderByDescending(k => Math.Round(k.AreaCm2 / 10000.0, 1))
                        .ThenBy(k => xYon ? k.Y : k.X)
                        .ThenBy(k => xYon ? k.X : k.Y);
                    // Çizilmiş adlı açıklık, henüz çizilmemiş (küçük kırıntı olmayan) bir döşemenin merkezinden geçmiyorsa tekrar çizilmez.
                    bool TekrarMi(string ad, Point3d li, Point3d ri)
                    {
                        if (!cizilenAd.Contains(ad)) return false;
                        foreach (Deneme2EksenKaydi o in kopya)
                        {
                            if (o.AreaCm2 < KirintiAlanCm2 || cizilenAd.Contains(AdOf(o)) || !halka.TryGetValue(o.SlabId, out Ring orr)) continue;
                            if (AciklikMerkezdenGecer(li, ri, orr, new Point2d(o.X, o.Y), xYon)) return false;
                        }
                        return true;
                    }
                    foreach (Deneme2EksenKaydi k in sirali)
                    {
                        KalipIlerleme.Bildir((double)ilerlemeIslenen++ / ilerlemeToplam, "donati " + (xYon ? "X " : "Y ") + AdOf(k));
                        if (cizilenAd.Contains(AdOf(k))) continue;
                        double ang = xYon ? k.AngleX : k.AngleY;
                        var p = new Point2d(k.X, k.Y);
                        var u = new Vector2d(Math.Cos(ang), Math.Sin(ang));
                        var nrm = new Vector2d(-u.Y, u.X);
                        // 1/6 ve 1/2 hizası alt düz (90° üstü eğik Y: ilave) çubuğa göre: çekirdek alt düzü şerit çizgisinden bu kadar kaydırır.
                        Vector2d duzK = AltDuzKaymasi(u, xYon);
                        bool seritAcildi = false;
                        // Şerit yalnız aynı eksen doğrultusundaki döşemelerden geçer: farklı doğrultulu döşemenin kirişinde durur.
                        // merkezEngeli: çizgi döşemenin hiza bandından (alt/sağ kenardan 0,10–0,35) geçmiyorsa o döşemeye girilmez;
                        // köşesinden geçilen döşeme kendi şeridiyle çizilir.
                        List<Ring> Engeller(Point2d q0, bool merkezEngeli)
                        {
                            var engel = new List<Ring>(cizilmis);
                            foreach (Deneme2EksenKaydi o in kopya)
                            {
                                if (o.SlabId == k.SlabId || !halka.TryGetValue(o.SlabId, out Ring orr)) continue;
                                if (!AyniDogrultu(ang, xYon ? o.AngleX : o.AngleY)) { engel.Add(orr); continue; }
                                if (!merkezEngeli || cizilenAd.Contains(AdOf(o))) continue;
                                if (!HizaBandinda(orr, new Point2d(o.X, o.Y), q0 + duzK, HedefYonu(nrm, xYon))) engel.Add(orr);
                            }
                            return engel;
                        }
                        // 1. deneme: sıra hizası — çizgi bu döşemenin orta bandı içinde, aynı sıradaki en çok döşemeyi kendi bandından geçirecek ofsete kayar
                        // (komşu döşemelerin donatısı tek hatta; tercih alt/sağ 1/6 hizası). 2. deneme (çizilemediyse): kendi 1/6 hizası, 3. deneme: merkez;
                        // 2–3. denemede yalnız çizilmiş ve farklı doğrultulu döşeme engel.
                        bool merkezDenendi = false;
                        // 90° üstü eğik Y (hiza ilaveye göre): üçü de açıklık vermezse 4. deneme alt düz 1/6 hizası (yamuk döşemede ilave hizası kenara çarpabilir).
                        Vector2d altDuzK = AltDuzKaymasiDuz(u, xYon);
                        int denemeSayisi = (duzK - altDuzK).Length > 1e-6 ? 4 : 3;
                        for (int deneme = 0; deneme < denemeSayisi && !cizilenAd.Contains(AdOf(k)); deneme++)
                        {
                            bool merkezEngeli = deneme == 0;
                            Point2d pc = p;
                            Vector2d hedefYon = HedefYonu(nrm, xYon);
                            if (deneme == 3)
                            {
                                if (!halka.TryGetValue(k.SlabId, out Ring kr3)) break;
                                pc = p + nrm * (HedefOfset(kr3, p, p, nrm, hedefYon) - altDuzK.DotProduct(nrm));
                                if (!kr3.Contains(pc.X, pc.Y)) break;
                            }
                            if (deneme == 1 && halka.TryGetValue(k.SlabId, out Ring kr1))
                            {
                                // 2. deneme: kendi alt/sağ 1/6 hizası (döşeme içindeyse ve şerit açılıyorsa), yoksa merkez.
                                Point2d ph = p + nrm * (HedefOfset(kr1, p, p, nrm, hedefYon) - duzK.DotProduct(nrm));
                                if (kr1.Contains(ph.X, ph.Y) && TrySerit(ph, u, katRings, Engeller(ph, false), out _, out _)) pc = ph;
                            }
                            // Girintili konsol (komşu konsollardan derin): dağıtma hattı girinti bandında, paralel kiriş yüzleri arasındaki
                            // en temiz konumda (aks ortasından ±GirintiAramaCm); adet (dik genişlik) girintideki açıklıkta girinti bandından,
                            // dış açıklıkta kalan banttan sayılır.
                            Ring krG = null;
                            Point2d pgEn = p;
                            double gIc = 0, gSinir = 0, gAcik = -1;
                            if (merkezEngeli && halka.TryGetValue(k.SlabId, out krG)
                                && KonsolGirintiCizgisi(krG, p, u, hedefYon, duzK, katRings,
                                    kopya.Where(o => o.SlabId != k.SlabId && halka.ContainsKey(o.SlabId)).Select(o => halka[o.SlabId]).ToList(),
                                    out Point2d pg, out gIc, out gSinir))
                            {
                                Vector2d gDuz = AltDuzKaymasiDuz(u, xYon);
                                for (double dl = 0; dl <= GirintiAramaCm + 1e-6; dl += 2.5)
                                    for (int sg = 0; sg < (dl == 0 ? 1 : 2); sg++)
                                    {
                                        Point2d q = pg + hedefYon * (sg == 0 ? dl : -dl);
                                        if (!krG.Contains(q.X, q.Y)) continue;
                                        if (!TrySerit(q, u, katRings, Engeller(q, true), out double gLo, out double gHi)) continue;
                                        double a = KirisAcikligi(q, u, gLo, gHi, gDuz);
                                        if (a > gAcik + 0.5) { gAcik = a; pgEn = q; }
                                    }
                                if (Tani) ed.WriteMessage("\nDENEME2_TANI girinti-aday {0} acik={1:0.0}", AdOf(k), gAcik);
                            }
                            // Dar bant (< 1 m, ör. 50 cm kiriş aralığı): takım kiriş açıklığını sağlayamaz; bant ortası yeter.
                            if (gAcik >= GirintiKirisAcikMinCm || (gAcik >= 0 && Math.Abs(gSinir - gIc) < GirintiBantMinCm))
                            {
                                pc = pgEn;
                                girintiHalka.Add(krG);
                                DosemeDonatiRunner.AutoGirintiler.Add(new DosemeDonatiRunner.AutoGirinti
                                {
                                    Ring = krG.Pts,
                                    MinX = krG.MinX, MinY = krG.MinY, MaxX = krG.MaxX, MaxY = krG.MaxY,
                                    O = p, W = hedefYon, Ic = gIc, Sinir = gSinir
                                });
                                if (Tani)
                                    ed.WriteMessage("\nDENEME2_TANI girinti {0} {1} ofset={2:0}", xYon ? "X" : "Y", AdOf(k), (pgEn - p).DotProduct(nrm));
                            }
                            else if (merkezEngeli && halka.TryGetValue(k.SlabId, out Ring kr))
                            {
                                // Hiza devamı: kirişin hemen öbür yanında bu yönde çizilmiş açıklığın hattı aday (uygunsa tercih edilir).
                                List<(double T, bool Komsu)> hizaTs = HizaDevamAdaylari(kr, p, u, nrm, ang, katRings,
                                    kopya.Where(o => o.SlabId != k.SlabId && !AyniDogrultu(ang, xYon ? o.AngleX : o.AngleY) && halka.ContainsKey(o.SlabId))
                                        .Select(o => halka[o.SlabId]).ToList(), hatlar);
                                double t = EnIyiSiraOfseti(kr, p, u, nrm, hedefYon, duzK, xYon, katRings, q0 => Engeller(q0, true),
                                    kopya.Where(o => o.SlabId != k.SlabId && o.AreaCm2 >= KirintiAlanCm2 && !cizilenAd.Contains(AdOf(o))
                                            && AyniDogrultu(ang, xYon ? o.AngleX : o.AngleY) && halka.ContainsKey(o.SlabId))
                                        .Select(o => (halka[o.SlabId], new Point2d(o.X, o.Y))).ToList(),
                                    out int sirada, hizaTs, k.AreaCm2 < KirintiAlanCm2);
                                pc = p + nrm * t;
                                if (Tani && Math.Abs(t) > 0.5)
                                    ed.WriteMessage("\nDENEME2_TANI hiza {0} {1} ofset={2:0} sirada={3}{4}", xYon ? "X" : "Y", AdOf(k), t, sirada,
                                        hizaTs.Any(h => Math.Abs(h.T - t) < 0.5) ? " devam" : "");
                            }
                            if (!merkezEngeli)
                            {
                                // Merkez (engelsiz) bir kez denenir: 2. denemede 1/6 hizası açılmadıysa 3. deneme tekrar etmez.
                                bool merkezde = pc.GetDistanceTo(p) < 0.5;
                                if (merkezde && merkezDenendi) continue;
                                if (merkezde) merkezDenendi = true;
                            }
                            List<Ring> engel = Engeller(pc, merkezEngeli);
                            if (!TrySerit(pc, u, katRings, engel, out double lo, out double hi)) continue;
                            // Şerit çizgisi (donatı takımı bandıyla) bir ada boşluktan geçiyorsa boşluğun yanına kaydırılır;
                            // kaydırılamıyorsa çizgi yerinde kalır (açıklık boşluk kenarında bölünür).
                            if (adaBosluk.Count > 0 && AdaBoslukCakisir(pc, u, nrm, lo, hi, adaBosluk, out double sArti, out double sEksi))
                            {
                                halka.TryGetValue(k.SlabId, out Ring krA);
                                foreach (double s in Math.Abs(sArti) <= Math.Abs(sEksi) ? new[] { sArti, sEksi } : new[] { sEksi, sArti })
                                {
                                    // Uzak kayma (üst üste şaft kümesi): çizgi döşemenin başka bölümüne taşınmasın, yerinde kalıp boşluk kenarında kesilsin.
                                    if (Math.Abs(s) > AdaBoslukKaymaMaxCm) continue;
                                    Point2d q = pc + nrm * s;
                                    if (krA != null && !krA.Contains(q.X, q.Y)) continue;
                                    List<Ring> eq = Engeller(q, merkezEngeli);
                                    if (!TrySerit(q, u, katRings, eq, out double qlo, out double qhi)) continue;
                                    if (AdaBoslukCakisir(q, u, nrm, qlo, qhi, adaBosluk, out _, out _)) continue;
                                    if (Tani) ed.WriteMessage("\nDENEME2_TANI ada-bosluk {0} {1} kayma={2:0}", xYon ? "X" : "Y", AdOf(k), s);
                                    pc = q; engel = eq; lo = qlo; hi = qhi;
                                    break;
                                }
                            }
                            Point2d a2 = pc + u * lo, b2 = pc + u * hi;
                            var cizilen = new List<string>();
                            var acikliklar = new List<(string Name, Point3d LeftInner, Point3d RightInner)>();
                            int n;
                            try
                            {
                                n = DosemeDonatiRunner.PlaceStripAuto(doc, new Point3d(a2.X, a2.Y, 0), new Point3d(b2.X, b2.Y, 0), yon, cizilen,
                                    xYon ? celikX : celikY, alanlar, TekrarMi, acikliklar, cizilenAd);
                            }
                            catch (System.Exception ex)
                            {
                                ed.WriteMessage("\nDENEME2: doseme {0} {1} seridi hata: {2}", AdOf(k), xYon ? "X" : "Y", ex.Message);
                                break;
                            }
                            seritAcildi = true;
                            foreach (var sp in acikliklar)
                            {
                                double tl = (new Point2d(sp.LeftInner.X, sp.LeftInner.Y) - pc).DotProduct(u);
                                double tr = (new Point2d(sp.RightInner.X, sp.RightInner.Y) - pc).DotProduct(u);
                                hatlar.Add((pc, ang, Math.Min(tl, tr), Math.Max(tl, tr)));
                            }
                            seritSayisi++;
                            aciklikSayisi += n;
                            if (Tani)
                                ed.WriteMessage("\nDENEME2_TANI serit {0} {1} deneme={5} lo={2:0} hi={3:0} cizilen=[{4}]",
                                    xYon ? "X" : "Y", AdOf(k), lo, hi, string.Join(",", cizilen), deneme + 1);
                            foreach (string ad in cizilen.Where(s => !string.IsNullOrEmpty(s)))
                            {
                                if (!cizilenAd.Add(ad)) continue;
                                foreach (var kv in adlar)
                                    if (string.Equals(kv.Value, ad, StringComparison.OrdinalIgnoreCase) && halka.TryGetValue(kv.Key, out Ring hr)
                                        && !girintiHalka.Contains(hr))
                                        cizilmis.Add(hr);
                            }
                            // Kirişsiz komşu (yalnız aksla ayrılan) döşeme: çizilen açıklık merkezinden geçiyorsa kapsanmış sayılır.
                            foreach (Deneme2EksenKaydi o in kopya)
                            {
                                if (cizilenAd.Contains(AdOf(o)) || !halka.TryGetValue(o.SlabId, out Ring orr)) continue;
                                if (!AyniDogrultu(ang, xYon ? o.AngleX : o.AngleY)) continue;
                                if (!acikliklar.Any(sp => AciklikMerkezdenGecer(sp.LeftInner, sp.RightInner, orr, new Point2d(o.X, o.Y), xYon))) continue;
                                cizilenAd.Add(AdOf(o));
                                cizilmis.Add(orr);
                                if (Tani) ed.WriteMessage("\nDENEME2_TANI kapsandi {0} {1}", xYon ? "X" : "Y", AdOf(o));
                            }
                        }
                        if (!seritAcildi)
                        {
                            atlanan.Add((xYon ? "X:" : "Y:") + AdOf(k));
                            cizilenAd.Add(AdOf(k));
                            continue;
                        }
                        // Kendi şeridinde çizilemeyen döşeme tekrar denenmesin (sonraki şeritler yine buradan geçmez).
                        if (!cizilenAd.Contains(AdOf(k)))
                        {
                            (k.AreaCm2 < KirintiAlanCm2 ? kirinti : cizilmeyen).Add((xYon ? "X:" : "Y:") + AdOf(k));
                            cizilenAd.Add(AdOf(k));
                        }
                    }
                }
            }

            DosemeDonatiRunner.AutoGenislikOnbellekTemizle();
            if (DosemeDonatiRunner.AutoTimes != null)
            {
                double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                string[] adSlot = { "tarama-diger", "NTS-model", "aciklik-cizim", "ilave+poligon", "commit",
                    "kesisim+mesnet", "sinir-kenar", "kot-cache", "sinir-egri", "gpr", "genislik" };
                ed.WriteMessage("\nDENEME2_TANI sure(ms): " + string.Join(" ",
                    DosemeDonatiRunner.AutoTimes.Select((t, i) => adSlot[i] + "=" + (t * f).ToString("0"))));
                DosemeDonatiRunner.AutoTimes = null;
            }
            KalipIlerleme.Bildir(1.0, "temizlik");
            // KALIPDUZELT (okuma tüm çizimden): park geri alma eşiği yalnız bu planın kat sınırlarından; DENEME2'de tüm halkalar bu komutundur.
            List<Ring> katTemizlik = okumaHandle == startHandle ? katAll
                : katAll.Where(r => kayitlar.Any(k => r.Contains(k.X, k.Y))).ToList();
            TemizleGprVeParki(db, startHandle, katTemizlik, out int silinenGpr, out int geriAlinan);
            ed.WriteMessage(
                "\nDENEME2: doseme donatisi {0} seritte {1} aciklik; GPR yazi/cizgi ve kontrol poligonu {2} silindi; eslesmeyen {3} nesne asagidan yerine alindi (kirmizi).",
                seritSayisi, aciklikSayisi, silinenGpr, geriAlinan);
            if (cizilmeyen.Count > 0)
                ed.WriteMessage("\nDENEME2: {0} doseme/yon icin donati acikligi olusmadi: {1}",
                    cizilmeyen.Count, string.Join(" ", cizilmeyen.Take(40)));
            if (kirinti.Count > 0)
                ed.WriteMessage("\nDENEME2: {0} kucuk (<1,5 m2, kiris kesisimi altinda) doseme/yon acikliksiz: {1}",
                    kirinti.Count, string.Join(" ", kirinti.Take(40)));
            if (atlanan.Count > 0)
                ed.WriteMessage("\nDENEME2: {0} serit kat siniri disinda/kisa kaldi: {1}",
                    atlanan.Count, string.Join(" ", atlanan.Take(40)));
        }

        /// <summary>Aynı eksen doğrultusu sayılan en büyük açı farkı (rad, 1°). Grup artıları aynı açıyı paylaşır.</summary>
        private const double AyniDogrultuTolRad = Math.PI / 180.0;
        /// <summary>
        /// Hiza bandı (alt/sağ kenardan, şerite dik genişliğe oranla): çizgi döşemenin bu aralığından geçmiyorsa o döşemeye girilmez
        /// (köşeden geçilmez; hizalanınca 0,35'i aşan döşeme hizaya katılmaz, kendi şeridiyle çizilir). Tercih 1/6.
        /// </summary>
        private const double HizaMinOrani = 0.10;
        // 0,50 iken uzun zincir için hat yüksek döşemelerde ortaya kayıp komşunun paralel kirişine yaklaşıyordu (18171_3 D1-08..11 / K1-07);
        // 0,35: her döşeme kendi alt/sağ 1/6 hizasına yakın kalır, uymayan komşu kendi hattıyla çizilir.
        private const double HizaMaxOrani = 0.35;
        /// <summary>Sıra hizası ofset arama adımı (cm).</summary>
        private const double SiraOfsetAdimCm = 5.0;
        /// <summary>Bundan küçük (cm², 1,5 m²) döşeme kiriş kesişimi altındaki kırıntı sayılır: başka döşemenin açıklığını yeniden çizdirmez.</summary>
        private const double KirintiAlanCm2 = 15000.0;

        /// <summary>
        /// Çizilen açıklık (iç yüzler arası) döşemenin içinden, döşemenin açıklık yönündeki uzunluğunun en az %30'u boyunca
        /// ve hiza bandından (<see cref="HizaMinOrani"/>–<see cref="HizaMaxOrani"/>, alt/sağ kenardan) geçiyor mu.
        /// </summary>
        private static bool AciklikMerkezdenGecer(Point3d a3, Point3d b3, Ring ring, Point2d merkez, bool xYon)
        {
            var a = new Point2d(a3.X, a3.Y);
            Vector2d ab = new Point2d(b3.X, b3.Y) - a;
            double len = ab.Length;
            if (len < 1.0) return false;
            Vector2d u = ab / len;
            var nrm = new Vector2d(-u.Y, u.X);
            double uMin = double.MaxValue, uMax = double.MinValue;
            foreach (Point2d q in ring.Pts)
            {
                double du = (q - a).DotProduct(u);
                if (du < uMin) uMin = du;
                if (du > uMax) uMax = du;
            }
            if (!HizaBandinda(ring, merkez, a + AltDuzKaymasi(u, xYon), HedefYonu(nrm, xYon))) return false;
            List<double> ts = ring.Crossings(a, u);
            double icte = 0;
            for (int i = 0; i + 1 < ts.Count; i += 2)
                icte += Math.Max(0, Math.Min(ts[i + 1], len) - Math.Max(ts[i], 0));
            return icte >= 0.3 * (uMax - uMin);
        }

        /// <summary>
        /// Döşemenin artı merkezinden <paramref name="hedefYon"/> doğrultusundaki yerel genişliği: merkezden geriye (lo ≤ 0) ve
        /// hedef (alt/sağ) kenara (hi &gt; 0) uzaklık. Eğik/yamuk döşemede zarf yerine merkez kesiti (kenar eğikse çizgi döşeme dışına taşmaz).
        /// </summary>
        private static void YerelKesit(Ring ring, Point2d merkez, Vector2d hedefYon, out double lo, out double hi)
        {
            List<double> ts = ring.Crossings(merkez, hedefYon);
            lo = ts.Where(t => t <= 0).DefaultIfEmpty(double.NaN).Max();
            hi = ts.Where(t => t > 0).DefaultIfEmpty(double.NaN).Min();
            if (!double.IsNaN(lo) && !double.IsNaN(hi) && hi - lo >= 1.0) return;
            double mn = double.MaxValue, mx = double.MinValue;
            foreach (Point2d q in ring.Pts)
            {
                double d = (q - merkez).DotProduct(hedefYon);
                if (d < mn) mn = d;
                if (d > mx) mx = d;
            }
            lo = mn;
            hi = Math.Max(mx, mn + 1.0);
        }

        /// <summary>
        /// <paramref name="q0"/> noktasından geçen çizgi döşemenin hiza bandında mı: merkez kesitinde <paramref name="hedefYon"/> (alt/sağ)
        /// kenarından uzaklık / kesit genişliği ∈ [<see cref="HizaMinOrani"/>, <see cref="HizaMaxOrani"/>].
        /// </summary>
        private static bool HizaBandinda(Ring ring, Point2d merkez, Point2d q0, Vector2d hedefYon, double maxOran = HizaMaxOrani)
        {
            YerelKesit(ring, merkez, hedefYon, out double lo, out double hi);
            double f = (hi - (q0 - merkez).DotProduct(hedefYon)) / (hi - lo);
            return f >= HizaMinOrani - 1e-6 && f <= maxOran + 1e-6;
        }

        /// <summary>
        /// Sıra hizası: çizgi döşemenin (<paramref name="kr"/>, merkez <paramref name="p"/>) hiza bandında kaydırılır; aynı doğrultulu,
        /// henüz çizilmemiş komşulardan en çoğunu kendi hiza bandından geçiren ofset seçilir (eşitlikte 1/6 sapma toplamı, sonra kendi 1/6'sına yakınlık).
        /// </summary>
        private static double EnIyiSiraOfseti(Ring kr, Point2d p, Vector2d u, Vector2d nrm, Vector2d hedefYon, Vector2d duzK, bool xYon, List<Ring> katRings,
            Func<Point2d, List<Ring>> engelFn, List<(Ring Ring, Point2d Merkez)> adaylar, out int sirada,
            List<(double T, bool Komsu)> hizaTs = null, bool kirinti = false)
        {
            sirada = 0;
            YerelKesit(kr, p, hedefYon, out double kLo, out double kHi);
            double kW = kHi - kLo;
            // Ofsetler şerit çizgisi içindir; hiza (1/6 hedef, 0,10–0,35 bandı) alt düz (90° üstü eğik Y: ilave) çubukta (çizgi + duzK) ölçülür.
            double dk = duzK.DotProduct(nrm);
            double kHedef = HedefOfset(kr, p, p, nrm, hedefYon) - dk;
            double s = hedefYon.DotProduct(nrm);
            double t1 = kHedef + s * (HedefKenarOrani - HizaMinOrani) * kW;
            double t2 = kHedef + s * (HedefKenarOrani - HizaMaxOrani) * kW;
            double tLo = Math.Min(t1, t2), tHi = Math.Max(t1, t2);
            var ts = new List<double> { kHedef, 0.0 };
            for (double t = tLo; t <= tHi + 1e-6; t += SiraOfsetAdimCm) ts.Add(t);
            foreach (var a in adaylar)
            {
                double h = HedefOfset(a.Ring, a.Merkez, p, nrm, hedefYon) - dk;
                if (h >= tLo && h <= tHi) ts.Add(h);
            if (hizaTs != null) ts.AddRange(hizaTs.Select(h => h.T));
            }
            double bestT = kHedef, bestPen = double.MaxValue, bestAcik = -1;
            int bestN = -1;
            // Takım bandı (alt düz … ilave üstü) için paralel kiriş açıklığı: aynı sayıda döşemeyi birleştiren adaylardan
            // kirişlere en uzak olanı (KirisAcikTavanCm'e kadar) seçilir; tavanın üstünde eski 1/6 tercihi geçerli.
            Vector2d duzYon = AltDuzKaymasiDuz(u, xYon);
            foreach (double t in ts)
            {
                Point2d q0 = p + nrm * t;
                bool hizali = hizaTs != null && hizaTs.Any(h => Math.Abs(h.T - t) < 0.5);
                bool komsuHiza = hizaTs != null && hizaTs.Any(h => h.Komsu && Math.Abs(h.T - t) < 0.5);
                if (!kr.Contains(q0.X, q0.Y)) continue;
                // Hiza devamı: kirişin öbür yanındaki çizilmiş hat (komşu) bandı 0,60’a genişletir (kırıntıda sınırsız; hat kenarlara en az KirintiKenarPayiCm uzak);
                // aynı sıradaki uzak hat yalnız olağan bantta aday olur.
                if (!HizaBandinda(kr, p, q0 + duzK, hedefYon)
                    && !(komsuHiza && KenarPayi(kr, p, q0 + duzK, hedefYon) >= KirintiKenarPayiCm && (kirinti || HizaBandinda(kr, p, q0 + duzK, hedefYon, HizaDevamMaxOrani)))) continue;
                if (!TrySerit(q0, u, katRings, engelFn(q0), out double lo, out double hi)) continue;
                var a3 = new Point3d(q0.X + u.X * lo, q0.Y + u.Y * lo, 0);
                var b3 = new Point3d(q0.X + u.X * hi, q0.Y + u.Y * hi, 0);
                int n = 0;
                // Ceza: her döşemede çizginin alt/sağ 1/6 hizasına uzaklığı (merkez kesit genişliğine oranla).
                double pen = Math.Abs(t - kHedef) / kW;
                foreach (var a in adaylar)
                {
                    if (!AciklikMerkezdenGecer(a3, b3, a.Ring, a.Merkez, xYon)) continue;
                    YerelKesit(a.Ring, a.Merkez, hedefYon, out double aLo, out double aHi);
                    n++;
                    pen += Math.Abs(HedefOfset(a.Ring, a.Merkez, q0 + duzK, nrm, hedefYon)) / (aHi - aLo);
                }
                // Hiza devamı kiriş açıklığına HizaDevamBonusCm eklenmiş sayılır: açıklık yetiyorsa komşu hattı seçilir.
                double acik = KirisAcikligi(q0, u, lo, hi, duzYon) + (hizali ? HizaDevamBonusCm : 0.0);
                bool better = n > bestN
                    || (n == bestN && acik > bestAcik + 1.0)
                    || (n == bestN && Math.Abs(acik - bestAcik) <= 1.0 && pen < bestPen - 1e-9)
                    || (n == bestN && Math.Abs(acik - bestAcik) <= 1.0 && Math.Abs(pen - bestPen) <= 1e-9 && Math.Abs(t - kHedef) < Math.Abs(bestT - kHedef));
                if (!better) continue;
                bestAcik = acik;
                bestN = n;
                bestPen = pen;
                bestT = t;
            }
            sirada = Math.Max(bestN, 0);
            return bestT;
        }

        /// <summary>Hiza devamı: kiriş açıklığı karşılaştırmasında komşu hattına verilen pay; kırıntı döşemede hattın kenarlara en az uzaklığı;
        /// komşu açıklığın iç yüzü ile bu döşemenin açıklık ucu arasındaki en büyük kiriş genişliği (cm).</summary>
        private const double HizaDevamBonusCm = 10.0, KirintiKenarPayiCm = 15.0, HizaKomsuKirisCm = 80.0, HizaDevamMaxOrani = 0.60;

        /// <summary>
        /// Hiza devamı adayları: bu yönde çizilmiş ve hattı döşemenin içinden geçen açıklıkların ofsetleri (p'ye göre, nrm ekseninde).
        /// Komsu: açıklık, döşemenin (o hatta) açıklık ucundaki kirişin hemen öbür yanında bitiyor (iç yüzler arası ≤ <see cref="HizaKomsuKirisCm"/>);
        /// değilse aynı sırada (hat boyunca kat sınırı ya da farklı doğrultulu döşeme araya girmeden ulaşılan) açıklık.
        /// </summary>
        private static List<(double T, bool Komsu)> HizaDevamAdaylari(Ring kr, Point2d p, Vector2d u, Vector2d nrm, double ang, List<Ring> katRings,
            List<Ring> farkliDogrultu, List<(Point2d Q, double Ang, double Lo, double Hi)> hatlar)
        {
            var list = new List<(double T, bool Komsu)>();
            if (hatlar == null || hatlar.Count == 0) return list;
            foreach (var h in hatlar)
            {
                if (!AyniDogrultu(h.Ang, ang)) continue;
                double t = (h.Q - p).DotProduct(nrm);
                int var = list.FindIndex(x => Math.Abs(x.T - t) < 0.5);
                if (var >= 0 && list[var].Komsu) continue;
                Point2d q0 = p + nrm * t;
                if (!kr.Contains(q0.X, q0.Y)) continue;
                if (!TrySerit(q0, u, katRings, farkliDogrultu, out double fLo, out double fHi)) continue;
                double s0 = (h.Q - q0).DotProduct(u);
                double hLo = s0 + h.Lo, hHi = s0 + h.Hi;
                if (hHi < fLo - 1.0 || hLo > fHi + 1.0) continue;
                AciklikUclari(q0, u, fLo, fHi, out double tL, out double tR);
                bool solda = hHi <= tL + 10.0 && hHi >= tL - HizaKomsuKirisCm;
                bool sagda = hLo >= tR - 10.0 && hLo <= tR + HizaKomsuKirisCm;
                if (var >= 0) { if (solda || sagda) list[var] = (list[var].T, true); continue; }
                list.Add((t, solda || sagda));
            }
            return list;
        }

        /// <summary>Hat (q0 + u·t) üzerinde t = 0'ın iki yanındaki en yakın dik kiriş gövdesinin iç yüzleri; kiriş yoksa [lo, hi].</summary>
        private static void AciklikUclari(Point2d q0, Vector2d u, double lo, double hi, out double tL, out double tR)
        {
            tL = lo;
            tR = hi;
            if (_govdeler == null) return;
            foreach (KirisGovde g in _govdeler)
            {
                if (Math.Abs(g.D.DotProduct(u)) > 0.0175) continue;
                double sD = q0.GetAsVector().DotProduct(g.D);
                if (sD < g.SLo - 1.0 || sD > g.SHi + 1.0) continue;
                double sg = g.M.DotProduct(u) >= 0 ? 1.0 : -1.0;
                double qm = q0.GetAsVector().DotProduct(g.M);
                double m1 = (g.CLo - qm) * sg, m2 = (g.CHi - qm) * sg;
                if (m1 > m2) { double x = m1; m1 = m2; m2 = x; }
                if (m2 <= 0 && m2 > tL) tL = m2;
                else if (m1 >= 0 && m1 < tR) tR = m1;
            }
        }

        /// <summary>Çubuk hattının (<paramref name="q"/>) döşeme kesitinde <paramref name="hedefYon"/> ekseninde iki kenara en küçük uzaklığı (cm).</summary>
        private static double KenarPayi(Ring ring, Point2d merkez, Point2d q, Vector2d hedefYon)
        {
            YerelKesit(ring, merkez, hedefYon, out double lo, out double hi);
            double d = (q - merkez).DotProduct(hedefYon);
            return Math.Min(d - lo, hi - d);
        }

        /// <summary>Tercih edilen donatı hizası: döşemenin <paramref name="hedefYon"/> tarafındaki kenarından kesit genişliğinin 1/6'sı içeride.</summary>
        private const double HedefKenarOrani = 1.0 / 6.0;

        /// <summary>
        /// <paramref name="p"/> noktasından geçen çizgiye göre (dik yön <paramref name="nrm"/> ofseti) döşemenin alt/sağ 1/6 hizası
        /// (merkez kesitinde). <paramref name="hedefYon"/>: X donatısında aşağı, Y donatısında sağ (±nrm).
        /// </summary>
        private static double HedefOfset(Ring ring, Point2d merkez, Point2d p, Vector2d nrm, Vector2d hedefYon)
        {
            YerelKesit(ring, merkez, hedefYon, out double lo, out double hi);
            double hedef = hi - HedefKenarOrani * (hi - lo);
            Point2d h = merkez + hedefYon * hedef;
            return (h - p).DotProduct(nrm);
        }


        /// <summary>1/6 hizası ölçülen çubuğun şerit çizgisinden kayması (cm): alt düz; 90° üstü eğik Y donatısında mesnet ilavesi.</summary>
        private static Vector2d AltDuzKaymasi(Vector2d u, bool xYon)
        {
            Vector3d k = DosemeDonatiRunner.AutoHizaKaymasi(new Vector3d(u.X, u.Y, 0),
                xYon ? DosemeDonatiRunner.DonatiYonu.X : DosemeDonatiRunner.DonatiYonu.Y);
            return new Vector2d(k.X, k.Y);
        }

        /// <summary>Çekirdeğin alt düz çubuğunun şerit çizgisinden kayması (cm); ilave hizası açıklık vermezse son deneme.</summary>
        private static Vector2d AltDuzKaymasiDuz(Vector2d u, bool xYon)
        {
            Vector3d k = DosemeDonatiRunner.AutoAltDuzKaymasi(new Vector3d(u.X, u.Y, 0),
                xYon ? DosemeDonatiRunner.DonatiYonu.X : DosemeDonatiRunner.DonatiYonu.Y);
            return new Vector2d(k.X, k.Y);
        }

        /// <summary>X donatısında döşeme altı (−Y tarafı), Y donatısında sağı (+X tarafı) gösteren birim dik.</summary>
        private static Vector2d HedefYonu(Vector2d nrm, bool xYon)
        {
            if (xYon) return nrm.Y > 0 ? -nrm : nrm;
            return nrm.X < 0 ? -nrm : nrm;
        }

        /// <summary>İki doğrultu (yönsüz çizgi, mod π) aynı mı.</summary>
        private static bool AyniDogrultu(double a, double b)
        {
            double d = Math.Abs(a - b) % Math.PI;
            return Math.Min(d, Math.PI - d) <= AyniDogrultuTolRad;
        }

        /// <summary>DMX çubuk listesi (tek yön) → çekirdek çeliği; aynı türden ilk kayıt.</summary>
        private static DosemeDonatiRunner.AutoSlabSteel ToSteel(List<DmxDosemeDonati.Bar> bars, double? ustKotM)
        {
            var s = new DosemeDonatiRunner.AutoSlabSteel { UstKotM = ustKotM };
            if (bars == null) return s;
            foreach (DmxDosemeDonati.Bar b in bars)
            {
                switch (b.Kind)
                {
                    case DosemeDonatiKind.Duz: if (s.DuzCap == 0) { s.DuzCap = b.Dia; s.DuzAr = b.Spacing; } break;
                    case DosemeDonatiKind.Pilye: if (s.PilCap == 0) { s.PilCap = b.Dia; s.PilAr = b.Spacing; } break;
                    case DosemeDonatiKind.SolIlave: if (s.SolCap == 0) { s.SolCap = b.Dia; s.SolAr = b.Spacing; } break;
                    case DosemeDonatiKind.SagIlave: if (s.SagCap == 0) { s.SagCap = b.Dia; s.SagAr = b.Spacing; } break;
                    case DosemeDonatiKind.Montaj: if (s.MonCap == 0) { s.MonCap = b.Dia; s.MonAr = b.Spacing; } break;
                }
            }
            return s;
        }

        private static Ring ToRing(Point2d[] pts)
        {
            if (pts == null || pts.Length < 3) return null;
            return new Ring
            {
                Pts = pts,
                MinX = pts.Min(q => q.X),
                MinY = pts.Min(q => q.Y),
                MaxX = pts.Max(q => q.X),
                MaxY = pts.Max(q => q.Y)
            };
        }

        /// <summary>Yardımcı CollectSlabLabelTexts ile aynı ad kuralı: DOSEME ISMI metninin başındaki D..-nn.</summary>
        private static readonly System.Text.RegularExpressions.Regex RxSlabName =
            new System.Text.RegularExpressions.Regex(@"^\s*(D[A-Za-z]?-?\d+(?:-\d+)?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private static List<(string Name, Point2d Pos)> ReadSlabLabels(Database db, long minHandle)
        {
            var list = new List<(string, Point2d)>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < minHandle) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is DBText t) || t.IsErased) continue;
                    if (!string.Equals(t.Layer, LayerDosemeIsmi, StringComparison.OrdinalIgnoreCase)) continue;
                    var m = RxSlabName.Match(t.TextString ?? string.Empty);
                    if (!m.Success) continue;
                    Point2d pos;
                    try
                    {
                        Extents3d ex = t.GeometricExtents;
                        pos = new Point2d(0.5 * (ex.MinPoint.X + ex.MaxPoint.X), 0.5 * (ex.MinPoint.Y + ex.MaxPoint.Y));
                    }
                    catch { pos = new Point2d(t.Position.X, t.Position.Y); }
                    list.Add((m.Groups[1].Value, pos));
                }
                tr.Commit();
            }
            return list;
        }

        /// <summary>Artı merkezinden geçen çizginin kat sınırı içindeki aralığı; çizilmiş açıklıklara girmeden.</summary>
        private static bool TrySerit(Point2d p, Vector2d u, List<Ring> katRings, List<Ring> cizilmis, out double lo, out double hi)
        {
            lo = double.NegativeInfinity;
            hi = double.PositiveInfinity;
            bool found = false;
            foreach (Ring r in katRings)
            {
                if (!r.Contains(p.X, p.Y)) continue;
                List<double> ts = r.Crossings(p, u);
                double l = ts.Where(t => t <= 0).DefaultIfEmpty(double.NaN).Max();
                double h = ts.Where(t => t > 0).DefaultIfEmpty(double.NaN).Min();
                if (double.IsNaN(l) || double.IsNaN(h)) continue;
                lo = l - KatSiniriTasmaCm;
                hi = h + KatSiniriTasmaCm;
                found = true;
                break;
            }
            if (!found) return false;
            foreach (Ring r in cizilmis)
            {
                List<double> ts = r.Crossings(p, u);
                if (ts.Count == 0) continue;
                double first = ts[0], last = ts[ts.Count - 1];
                if (last <= 0) lo = Math.Max(lo, last + CizilmisYuzPayCm);
                else if (first >= 0) hi = Math.Min(hi, first - CizilmisYuzPayCm);
                else
                {
                    // Merkez çizilmiş açıklığın dışında ama çizgi içinden geçiyor (girintili poligon): merkeze en yakın kenarlarda dur.
                    double neg = ts.Where(t => t <= 0).Max();
                    double pos = ts.Where(t => t > 0).Min();
                    lo = Math.Max(lo, neg + CizilmisYuzPayCm);
                    hi = Math.Min(hi, pos - CizilmisYuzPayCm);
                }
            }
            return hi - lo >= MinCizgiCm && lo < 0 && hi > 0;
        }

        /// <summary>Girinti sayılan en küçük derinlik farkı ve girinti bandı genişliği (cm).</summary>
        private const double GirintiFarkMinCm = 30.0, GirintiBantMinCm = 100.0;
        /// <summary>Bandı örttüğü sayılan komşu konsolun şerit doğrultusundaki en az boyu (cm); kısa komşunun şeridi açılmayabilir.</summary>
        private const double KomsuKonsolMinBoyCm = 200.0;
        /// <summary>Girinti hattında takımın paralel kirişlere en az açıklığı (cm); sağlanmazsa olağan hat seçimi.</summary>
        private const double GirintiKirisAcikMinCm = 10.0;
        /// <summary>Girinti hattının aks ortasından aranacağı en büyük kayma (cm).</summary>
        private const double GirintiAramaCm = 30.0;

        /// <summary>
        /// Girintili/çıkıntılı konsol: döşemenin <paramref name="hedefYon"/> ekseninde bir kenarı kat sınırında (serbest kenar) ve şerit
        /// doğrultusundaki konsol komşuları derinliğin bir ucunda en az <see cref="GirintiFarkMinCm"/> bandı örtmüyorsa, donatı takımı
        /// bu örtülmeyen bandın (iç uçta girinti, serbest uçta çıkıntı) ortasına alınır; ortak bant komşu şeridiyle tek çubuktur.
        /// </summary>
        private static bool KonsolGirintiCizgisi(Ring kr, Point2d p, Vector2d u, Vector2d hedefYon, Vector2d duzK, List<Ring> katRings,
            List<Ring> komsular, out Point2d pc, out double icOut, out double sinirOut)
        {
            pc = p;
            icOut = sinirOut = double.NaN;
            if (katRings == null || katRings.Count == 0) return false;
            YerelKesit(kr, p, hedefYon, out double lo, out double hi);
            if (double.IsNaN(lo) || double.IsNaN(hi) || hi - lo < GirintiBantMinCm) return false;
            double dLo = KatSinirUzakligi(katRings, p + hedefYon * lo), dHi = KatSinirUzakligi(katRings, p + hedefYon * hi);
            double dis, ic;
            if (dHi < 3.0 && dHi <= dLo) { dis = hi; ic = lo; }
            else if (dLo < 3.0) { dis = lo; ic = hi; }
            else return false;
            double s = dis > ic ? 1.0 : -1.0;
            YerelKesit(kr, p, u, out double uLo, out double uHi);
            if (double.IsNaN(uLo) || double.IsNaN(uHi)) return false;
            // Konsol çalışması: serbest kenar boyu konsol derinliğinden kısaysa döşeme şerit doğrultusunda taşır, çubuk ana donatıdır (köşe/dar konsol).
            if (uHi - uLo < hi - lo) return false;
            // Serbest kenar boyunca paralel kiriş varsa döşeme konsol değildir (kenar kirişine oturur).
            if (SerbestKenardaKiris(p + hedefYon * dis, u, uLo, uHi)) return false;
            // İç kenar taşıyıcıya oturmalı: yoksa döşeme bu doğrultuda konsol değildir (köşe konsolunda çubuk ana donatıdır).
            if (!SerbestKenardaKiris(p + hedefYon * ic, u, uLo, uHi)) return false;
            // Köşe konsolu (şerit doğrultusunda bir ucu taşıyıcıda, öbürü boşta): bu doğrultuda çubuk ana donatıdır, bant ayrımı yok.
            // (Taşıyıcı uç: kenara paralel ≥ 1 m kiriş; boş uç: hiç taşıyıcı yok ve kat sınırında. Köşe kolonlu uç ikisi de değil.)
            {
                Point2d mLo = p + u * uLo + hedefYon * (0.5 * (lo + hi)), mHi = p + u * uHi + hedefYon * (0.5 * (lo + hi));
                bool bosLo = KenarTasiyiciNoktasi(p + u * uLo, hedefYon, lo, hi) == 0 && KatSinirUzakligi(katRings, mLo) < 3.0;
                bool bosHi = KenarTasiyiciNoktasi(p + u * uHi, hedefYon, lo, hi) == 0 && KatSinirUzakligi(katRings, mHi) < 3.0;
                if ((bosHi && KenarParalelKiris(p + u * uLo, hedefYon, lo, hi)) || (bosLo && KenarParalelKiris(p + u * uHi, hedefYon, lo, hi))) return false;
            }
            // Şerit doğrultusundaki komşu konsolların (serbest kenarı da kat sınırında) örttüğü derinlik bandı: döşemenin bir ucunda
            // örtülmeyen bant (girinti: iç uçta, çıkıntı: serbest uçta) ayrı dağıtma çubuğu alır; ortak bant komşularla tek çubuktur.
            const double adim = 5.0;
            int m = (int)Math.Floor((hi - lo) / adim);
            if (m < 2) return false;
            var ortu = new bool[m];
            var kenarIc = new double[m];
            var kenarDis = new double[m];
            for (int j = 0; j < m; j++)
            {
                double w = ic + s * (adim * (j + 0.5));
                foreach (double yan in new[] { uLo - 30.0, uHi + 30.0 })
                {
                    Point2d q = p + u * yan + hedefYon * w;
                    Ring nr = komsular.FirstOrDefault(r => r != kr && r.Contains(q.X, q.Y));
                    if (nr == null) continue;
                    YerelKesit(nr, q, hedefYon, out double nlo, out double nhi);
                    if (double.IsNaN(nlo) || double.IsNaN(nhi)) continue;
                    double nDis = (s > 0 ? nhi : nlo) + w, nIc = (s > 0 ? nlo : nhi) + w;
                    Point2d qDis = p + u * yan + hedefYon * nDis;
                    if (KatSinirUzakligi(katRings, qDis) >= 3.0) continue;
                    // Komşu da bu yönde konsol olmalı: serbest kenarı kirişe oturuyorsa (kenar kirişli döşeme) örtmez.
                    YerelKesit(nr, q, u, out double nuLo, out double nuHi);
                    if (double.IsNaN(nuLo) || double.IsNaN(nuHi) || nuHi - nuLo < KomsuKonsolMinBoyCm) continue;
                    if (SerbestKenardaKiris(qDis, u, nuLo, nuHi)) continue;
                    ortu[j] = true;
                    kenarIc[j] = nIc;
                    kenarDis[j] = nDis;
                    break;
                }
            }
            int f = Array.IndexOf(ortu, true), l = Array.LastIndexOf(ortu, true);
            if (f < 0) return false;
            for (int j = f; j <= l; j++) if (!ortu[j]) return false;
            bool icUc = f > 0, disUc = l < m - 1;
            if (icUc == disUc) return false;
            double sinir = icUc ? kenarIc[f] : kenarDis[l];
            double bantUc = icUc ? ic : dis;
            if (Math.Abs(sinir - bantUc) < GirintiFarkMinCm || (l - f + 1) * adim < GirintiFarkMinCm) return false;
            ic = bantUc;
            double orta = (ic + sinir) * 0.5;
            double d = duzK.DotProduct(hedefYon);
            double bantMerkez = d >= 0 ? (d - TakimIlaveTarafCm) * 0.5 : (d + TakimIlaveTarafCm) * 0.5;
            pc = p + hedefYon * (orta - bantMerkez);
            icOut = ic;
            sinirOut = sinir;
            return kr.Contains(pc.X, pc.Y);
        }

        /// <summary>
        /// Kenar (q + u·[uLo,uHi]) gerçekten serbest mi: kenar üzerindeki üç noktadan (çeyrek, orta, üç çeyrek) herhangi birine
        /// 30 cm'den yakın taşıyıcı (KIRIS çizgisi, PERDE/KOLON kenarı) varsa döşeme o kenarda oturur, konsol değildir.
        /// </summary>
        private static bool SerbestKenardaKiris(Point2d q, Vector2d u, double uLo, double uHi) =>
            KenarTasiyiciNoktasi(q, u, uLo, uHi) > 0;

        /// <summary>Kenarın çeyrek/orta/üç çeyrek noktalarından birine 30 cm'den yakın, kenara paralel ve en az 1 m boyunda taşıyıcı çizgisi (kiriş) var mı.</summary>
        private static bool KenarParalelKiris(Point2d q, Vector2d u, double uLo, double uHi)
        {
            if (_tasiyiciSeg == null || _tasiyiciSeg.Count == 0) return false;
            double L = uHi - uLo;
            foreach (var (a, b) in _tasiyiciSeg)
            {
                Vector2d e = b - a;
                double Le = e.Length;
                if (Le < 100.0 || Math.Abs(e.X * u.Y - e.Y * u.X) > 0.05 * Le) continue;
                double L2 = Le * Le;
                foreach (double f in new[] { 0.25, 0.5, 0.75 })
                {
                    Point2d s = q + u * (uLo + f * L);
                    double t = Math.Max(0, Math.Min(1, (s - a).DotProduct(e) / L2));
                    if ((a + e * t).GetDistanceTo(s) < 30.0) return true;
                }
            }
            return false;
        }

        /// <summary>Kenarın çeyrek/orta/üç çeyrek noktalarından kaçına 30 cm'den yakın taşıyıcı var (0–3).</summary>
        private static int KenarTasiyiciNoktasi(Point2d q, Vector2d u, double uLo, double uHi)
        {
            if (_tasiyiciSeg == null || _tasiyiciSeg.Count == 0) return 0;
            double L = uHi - uLo;
            int say = 0;
            foreach (double f in new[] { 0.25, 0.5, 0.75 })
            {
                Point2d s = q + u * (uLo + f * L);
                foreach (var (a, b) in _tasiyiciSeg)
                {
                    if (s.X < Math.Min(a.X, b.X) - 30.0 || s.X > Math.Max(a.X, b.X) + 30.0
                        || s.Y < Math.Min(a.Y, b.Y) - 30.0 || s.Y > Math.Max(a.Y, b.Y) + 30.0) continue;
                    Vector2d e = b - a;
                    double L2 = e.DotProduct(e);
                    double t = L2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, (s - a).DotProduct(e) / L2));
                    if ((a + e * t).GetDistanceTo(s) < 30.0) { say++; break; }
                }
            }
            return say;
        }

        private static double KatSinirUzakligi(List<Ring> katRings, Point2d q)
        {
            double best = double.MaxValue;
            foreach (Ring r in katRings)
                for (int i = 0, j = r.Pts.Length - 1; i < r.Pts.Length; j = i++)
                {
                    Point2d a = r.Pts[j], b = r.Pts[i];
                    Vector2d e = b - a;
                    double L2 = e.DotProduct(e);
                    double t = L2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, (q - a).DotProduct(e) / L2));
                    double dd = (a + e * t).GetDistanceTo(q);
                    if (dd < best) best = dd;
                }
            return best;
        }

        /// <summary>Kiriş gövdesi (KIRIS çizgi çifti): doğrultu D, dik M; boy aralığı [SLo,SHi], dik aralık [CLo,CHi].</summary>
        private struct KirisGovde
        {
            public Vector2d D, M;
            public double SLo, SHi, CLo, CHi;
        }

        private const string LayerKiris = "KIRIS (BEYKENT)";
        private const double KirisGenMinCm = 12.0, KirisGenMaxCm = 80.0;
        /// <summary>Takım bandı şerit çizgisine göre: düz tarafına alt düz kayması, öbür tarafa pilye kırımı + ilave (cm).</summary>
        private const double TakimDuzTarafCm = 20.0, TakimIlaveTarafCm = 35.0;
        /// <summary>Şerit uçlarından öte L/4 uzantıları için bakılan boy (cm).</summary>
        private const double TakimUzantiCm = 150.0;
        /// <summary>Bu açıklığın üstü (cm) "temiz" sayılır; adaylar arasında fark gözetilmez.</summary>
        private const double KirisAcikTavanCm = 40.0;
        private static List<KirisGovde> _govdeler;
        /// <summary>Taşıyıcı kenar parçaları (KIRIS çizgileri, PERDE ve KOLON polyline kenarları): konsol serbest kenar denetimi.</summary>
        private static List<(Point2d A, Point2d B)> _tasiyiciSeg;

        /// <summary>Bu komutla çizilen KIRIS çizgilerinden paralel çiftler (aralık 12–80 cm, örtüşme ≥ 20 cm) = kiriş gövdeleri.</summary>
        private static List<KirisGovde> ReadKirisGovdeleri(Database db, long minHandle)
        {
            var cizgi = new List<(Point2d A, Point2d B)>();
            var tasiyici = new List<(Point2d A, Point2d B)>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < minHandle) continue;
                    DBObject o = tr.GetObject(id, OpenMode.ForRead);
                    if (o is Line ln && ln.Layer == LayerKiris)
                    {
                        var a = new Point2d(ln.StartPoint.X, ln.StartPoint.Y);
                        var b = new Point2d(ln.EndPoint.X, ln.EndPoint.Y);
                        tasiyici.Add((a, b));
                        if (a.GetDistanceTo(b) >= 20.0) cizgi.Add((a, b));
                    }
                    else if (o is Polyline pl && (pl.Layer == "PERDE (BEYKENT)" || pl.Layer == "KOLON (BEYKENT)"))
                    {
                        int nv = pl.NumberOfVertices;
                        for (int i = 0; i < (pl.Closed ? nv : nv - 1); i++)
                        {
                            Point2d a = pl.GetPoint2dAt(i), b = pl.GetPoint2dAt((i + 1) % nv);
                            if (a.GetDistanceTo(b) > 1e-6) tasiyici.Add((a, b));
                        }
                    }
                }
                tr.Commit();
            }
            _tasiyiciSeg = tasiyici;
            var list = new List<KirisGovde>();
            for (int i = 0; i < cizgi.Count; i++)
            {
                Vector2d d = (cizgi[i].B - cizgi[i].A).GetNormal();
                Vector2d m = new Vector2d(-d.Y, d.X);
                double s1 = 0, s2 = (cizgi[i].B - cizgi[i].A).Length;
                double c1 = 0;
                for (int j = i + 1; j < cizgi.Count; j++)
                {
                    Vector2d dj = (cizgi[j].B - cizgi[j].A).GetNormal();
                    if (Math.Abs(d.X * dj.Y - d.Y * dj.X) > 0.0175) continue;
                    double c2 = (cizgi[j].A - cizgi[i].A).DotProduct(m);
                    double gen = Math.Abs(c2 - c1);
                    if (gen < KirisGenMinCm || gen > KirisGenMaxCm) continue;
                    double t1 = (cizgi[j].A - cizgi[i].A).DotProduct(d), t2 = (cizgi[j].B - cizgi[i].A).DotProduct(d);
                    double lo = Math.Max(s1, Math.Min(t1, t2)), hi = Math.Min(s2, Math.Max(t1, t2));
                    if (hi - lo < 20.0) continue;
                    double o = cizgi[i].A.GetAsVector().DotProduct(d), oc = cizgi[i].A.GetAsVector().DotProduct(m);
                    list.Add(new KirisGovde { D = d, M = m, SLo = o + lo, SHi = o + hi, CLo = oc + Math.Min(c1, c2), CHi = oc + Math.Max(c1, c2) });
                }
            }
            return list;
        }

        /// <summary>
        /// Şerit (çizgi q0 + u·[lo,hi], uçlardan <see cref="TakimUzantiCm"/> öte de) donatı takımı bandının paralel kiriş gövdelerine
        /// en küçük dik uzaklığı (cm; bant gövdeye giriyorsa 0); kiriş yoksa ya da uzaksa <see cref="KirisAcikTavanCm"/>.
        /// </summary>
        private static double KirisAcikligi(Point2d q0, Vector2d u, double lo, double hi, Vector2d duzYon)
        {
            double acik = KirisAcikTavanCm;
            if (_govdeler == null || _govdeler.Count == 0 || duzYon.Length < 1e-9) return acik;
            Vector2d w = duzYon.GetNormal();
            double uLo = lo - TakimUzantiCm, uHi = hi + TakimUzantiCm;
            foreach (KirisGovde g in _govdeler)
            {
                if (Math.Abs(g.D.X * u.Y - g.D.Y * u.X) > 0.0175) continue;
                double sg = g.D.DotProduct(u) >= 0 ? 1.0 : -1.0;
                double q0s = q0.GetAsVector().DotProduct(g.D);
                double gu1 = (g.SLo - q0s) * sg, gu2 = (g.SHi - q0s) * sg;
                if (gu1 > gu2) { double x = gu1; gu1 = gu2; gu2 = x; }
                if (Math.Min(gu2, uHi) - Math.Max(gu1, uLo) < 10.0) continue;
                // Gövdenin w (düz yönü) ekseninde aralığı, çizgiye göre; takım bandı [−İlave, +Düz].
                double q0m = q0.GetAsVector().DotProduct(g.M);
                double wm = w.DotProduct(g.M) >= 0 ? 1.0 : -1.0;
                double g1 = (g.CLo - q0m) * wm, g2 = (g.CHi - q0m) * wm;
                if (g1 > g2) { double x = g1; g1 = g2; g2 = x; }
                double b1 = -TakimIlaveTarafCm, b2 = TakimDuzTarafCm;
                double ara = g2 < b1 ? b1 - g2 : (g1 > b2 ? g1 - b2 : 0.0);
                if (ara < acik) acik = ara;
            }
            return Math.Max(acik, 0.0);
        }

        /// <summary>KALIPDUZELT uzantısı: bundan sığ taşma (kiriş dış yüzü, çizim payı) yok sayılır; en çok bu kadar aranır;
        /// bundan kısa kenar parçası ayrı döşeme olmaz, komşu parçaya katılır (cm).</summary>
        private const double UzantiMinCm = 30.0, UzantiMaxCm = 400.0, UzantiParcaMinCm = 100.0, UzantiDerinlikTolCm = 10.0;

        /// <summary>
        /// KALIPDUZELT: kullanıcı kat sınırını bir ST4 döşemesinin taşıyıcısız (serbest) kenarından dışarı taşıdıysa döşeme dörtgeni
        /// yeni kat sınırına kadar uzatılır. Taşma kenar boyunca değişiyorsa (basamak) döşeme kenar boyunca eşit derinlikli sanal
        /// parçalara bölünür; parçalar aynı DMX donatısını taşır, komşu konsol gibi davranır (çıkıntı bandı ayrı dağıtma alır).
        /// Arama kat sınırı dışında, başka döşeme dörtgeninde, KALIP BOSLUK içinde ya da MERDIVEN çizgisinde durur.
        /// Dikdörtgen olmayan ve donatısız döşemeler, ayrıca birden çok kenarı taşan döşemenin en büyük taşma dışındaki kenarları değişmez.
        /// </summary>
        private static void KatSinirUzantisi(Database db, long okumaHandle, IReadOnlyList<Deneme2EksenKaydi> kayitlar,
            List<Ring> katAll, Dictionary<int, (DmxDosemeDonati.Rec Rec, double? UstKotM)> dmx, out List<Deneme2EksenKaydi> sonX, out List<Deneme2EksenKaydi> sonY,
            out int uzayan, out int parcaSayisi)
        {
            uzayan = 0;
            parcaSayisi = 0;
            var sx = new List<Deneme2EksenKaydi>(kayitlar.Count);
            var sy = new List<Deneme2EksenKaydi>(kayitlar.Count);
            sonX = sx;
            sonY = sy;
            if (katAll == null || katAll.Count == 0) { sx.AddRange(kayitlar); sy.AddRange(kayitlar); return; }
            List<Ring> bosluk = ReadRings(db, LayerKalipBosluk, okumaHandle);
            List<(Point2d A, Point2d B)> merdiven = ReadSegments(db, "MERDIVEN (BEYKENT)", okumaHandle);
            int yeniId = kayitlar.Max(k => k.SlabId) + 100000;
            foreach (var kopya in kayitlar.GroupBy(k => k.CopyNo).OrderBy(g => g.Key))
            {
                var dortgen = new List<(int Id, Ring R)>();
                foreach (Deneme2EksenKaydi k in kopya)
                {
                    Ring r = ToRing(k.Quad);
                    if (r != null) dortgen.Add((k.SlabId, r));
                }
                foreach (Deneme2EksenKaydi k in kopya)
                {
                    Ring kat = katAll.FirstOrDefault(r => r.Contains(k.X, k.Y));
                    Point2d[] Q = Dikdortgen4(k.Quad);
                    if (k.DonatiYok || kat == null || Q == null) { sx.Add(k); sy.Add(k); continue; }
                    var merkez = new Point2d(Q.Average(q => q.X), Q.Average(q => q.Y));
                    bool Durur(Point2d q)
                    {
                        if (!kat.Contains(q.X, q.Y)) return true;
                        foreach (var (id, r) in dortgen) if (id != k.SlabId && r.Contains(q.X, q.Y)) return true;
                        foreach (Ring b in bosluk) if (b.Contains(q.X, q.Y)) return true;
                        foreach (var (a, b) in merdiven) if (SegUzaklik(q, a, b) < 5.0) return true;
                        return false;
                    }
                    double Derinlik(Point2d q0, Vector2d o)
                    {
                        double tIc = 0, tDis = -1;
                        for (double t = 2.5; t <= UzantiMaxCm; t += 5.0)
                        {
                            if (Durur(q0 + o * t)) { tDis = t; break; }
                            tIc = t;
                        }
                        if (tDis < 0) return tIc < UzantiMinCm ? 0 : tIc;
                        if (tIc <= 0) return 0;
                        for (int it = 0; it < 6; it++)
                        {
                            double m = 0.5 * (tIc + tDis);
                            if (Durur(q0 + o * m)) tDis = m; else tIc = m;
                        }
                        return tIc < UzantiMinCm ? 0 : tIc;
                    }
                    int enKenar = -1;
                    double enAlan = 0;
                    List<(double S0, double S1, double D)> enParca = null;
                    for (int i = 0; i < 4; i++)
                    {
                        Point2d a = Q[i], b = Q[(i + 1) % 4];
                        double L = a.GetDistanceTo(b);
                        if (L < UzantiParcaMinCm) continue;
                        Vector2d eu = (b - a) / L;
                        var o = new Vector2d(-eu.Y, eu.X);
                        if ((merkez - a).DotProduct(o) > 0) o = -o;
                        // Taşıyıcılı kenar (kiriş/perde): ötesi yeni bir döşemedir, bu döşemeye katılmaz.
                        if (KenarTasiyiciNoktasi(a, eu, 0, L) > 0) continue;
                        int m = (int)Math.Floor(L / 5.0);
                        if (m < 2) continue;
                        var D = new double[m];
                        for (int j = 0; j < m; j++) D[j] = Derinlik(a + eu * ((j + 0.5) * L / m), o);
                        if (D.All(v => v <= 0)) continue;
                        // Eşit derinlikli ardışık örnek grupları; kısa grup derinliği yakın komşusuna katılır.
                        var grup = new List<(int J0, int J1, double D)>();
                        for (int j = 0; j < m; j++)
                        {
                            if (grup.Count > 0 && Math.Abs(D[j] - grup[grup.Count - 1].D) <= UzantiDerinlikTolCm)
                            {
                                var g = grup[grup.Count - 1];
                                grup[grup.Count - 1] = (g.J0, j, Math.Min(g.D, D[j]));
                            }
                            else grup.Add((j, j, D[j]));
                        }
                        double adimL = L / m;
                        while (grup.Count > 1)
                        {
                            int kisa = -1;
                            for (int g = 0; g < grup.Count; g++)
                                if ((grup[g].J1 - grup[g].J0 + 1) * adimL < UzantiParcaMinCm && (kisa < 0 || grup[g].J1 - grup[g].J0 < grup[kisa].J1 - grup[kisa].J0)) kisa = g;
                            if (kisa < 0) break;
                            int kom = kisa == 0 ? 1 : kisa == grup.Count - 1 ? kisa - 1
                                : (Math.Abs(grup[kisa - 1].D - grup[kisa].D) <= Math.Abs(grup[kisa + 1].D - grup[kisa].D) ? kisa - 1 : kisa + 1);
                            int lo = Math.Min(kisa, kom), hi = Math.Max(kisa, kom);
                            grup[lo] = (grup[lo].J0, grup[hi].J1, grup[kom].D);
                            grup.RemoveAt(hi);
                        }
                        // Komşu gruplar arası sınır ikiye bölmeyle (~0,3 cm).
                        var parca = new List<(double S0, double S1, double D)>();
                        double s0 = 0;
                        for (int g = 0; g < grup.Count; g++)
                        {
                            double s1 = L;
                            if (g + 1 < grup.Count)
                            {
                                double lo = (grup[g].J1 + 0.5) * adimL, hi = (grup[g + 1].J0 + 0.5) * adimL;
                                double dA = grup[g].D, dB = grup[g + 1].D;
                                for (int it = 0; it < 6; it++)
                                {
                                    double mm = 0.5 * (lo + hi);
                                    double dm = Derinlik(a + eu * mm, o);
                                    if (Math.Abs(dm - dA) <= Math.Abs(dm - dB)) lo = mm; else hi = mm;
                                }
                                s1 = 0.5 * (lo + hi);
                            }
                            parca.Add((s0, s1, grup[g].D));
                            s0 = s1;
                        }
                        double alan = parca.Sum(p => (p.S1 - p.S0) * p.D);
                        if (alan > enAlan) { enAlan = alan; enKenar = i; enParca = parca; }
                    }
                    if (enKenar < 0) { sx.Add(k); sy.Add(k); continue; }
                    {
                        Point2d a = Q[enKenar], b = Q[(enKenar + 1) % 4];
                        double L = a.GetDistanceTo(b);
                        Vector2d eu = (b - a) / L;
                        var o = new Vector2d(-eu.Y, eu.X);
                        if ((merkez - a).DotProduct(o) > 0) o = -o;
                        double H = Math.Abs((Q[(enKenar + 2) % 4] - a).DotProduct(o));
                        // Taşan kenar X donatısına paralelse parçalar X (dağıtma) yönünde; öbür yönde döşeme ST4 dörtgeniyle tektir.
                        bool xParalel = Math.Abs(eu.X * Math.Cos(k.AngleX) + eu.Y * Math.Sin(k.AngleX)) > 0.7;
                        (xParalel ? sy : sx).Add(k);
                        int asil = Enumerable.Range(0, enParca.Count).OrderByDescending(g => enParca[g].S1 - enParca[g].S0).First();
                        for (int g = 0; g < enParca.Count; g++)
                        {
                            var p = enParca[g];
                            var pq = new[]
                            {
                                a + eu * p.S0 - o * H, a + eu * p.S1 - o * H, a + eu * p.S1 + o * p.D, a + eu * p.S0 + o * p.D
                            };
                            int id = g == asil ? k.SlabId : yeniId++;
                            if (id != k.SlabId && dmx != null && dmx.TryGetValue(k.SlabId, out var dv)) dmx[id] = dv;
                            (xParalel ? sx : sy).Add(new Deneme2EksenKaydi(k.CopyNo, id, pq.Average(q => q.X), pq.Average(q => q.Y), k.AngleX, k.AngleY,
                                (p.S1 - p.S0) * (H + p.D), pq, k.ThicknessCm, k.UstKotM, k.DonatiYok));
                        }
                        uzayan++;
                        parcaSayisi += enParca.Count;
                    }
                }
            }
        }

        /// <summary>Dörtgen noktalarından yinelenen/kapanış ve doğrusal ara noktalar atılır; dört köşeli dikdörtgen değilse null.</summary>
        private static Point2d[] Dikdortgen4(Point2d[] ham)
        {
            if (ham == null || ham.Length < 4) return null;
            var p = new List<Point2d>();
            foreach (Point2d x in ham)
                if (p.Count == 0 || p[p.Count - 1].GetDistanceTo(x) > 0.5) p.Add(x);
            if (p.Count > 1 && p[0].GetDistanceTo(p[p.Count - 1]) <= 0.5) p.RemoveAt(p.Count - 1);
            for (bool degisti = true; degisti && p.Count > 3;)
            {
                degisti = false;
                for (int i = 0; i < p.Count; i++)
                {
                    Point2d a = p[(i + p.Count - 1) % p.Count], b = p[i], c = p[(i + 1) % p.Count];
                    Vector2d e1 = b - a, e2 = c - b;
                    if (Math.Abs(e1.X * e2.Y - e1.Y * e2.X) <= 0.01 * e1.Length * e2.Length) { p.RemoveAt(i); degisti = true; break; }
                }
            }
            Point2d[] q = p.ToArray();
            return Dikdortgen(q) ? q : null;
        }

        private static bool Dikdortgen(Point2d[] q)
        {
            if (q == null || q.Length != 4) return false;
            for (int i = 0; i < 4; i++)
            {
                Vector2d e1 = q[(i + 1) % 4] - q[i], e2 = q[(i + 2) % 4] - q[(i + 1) % 4];
                double l1 = e1.Length, l2 = e2.Length;
                if (l1 < 1.0 || l2 < 1.0 || Math.Abs(e1.DotProduct(e2)) > 0.02 * l1 * l2) return false;
            }
            return true;
        }

        private static double SegUzaklik(Point2d q, Point2d a, Point2d b)
        {
            Vector2d e = b - a;
            double L2 = e.DotProduct(e);
            double t = L2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, (q - a).DotProduct(e) / L2));
            return (a + e * t).GetDistanceTo(q);
        }

        /// <summary>Katmandaki çizgi ve polyline parçaları (<paramref name="minHandle"/> ve sonrası).</summary>
        private static List<(Point2d A, Point2d B)> ReadSegments(Database db, string layer, long minHandle)
        {
            var list = new List<(Point2d, Point2d)>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < minHandle) continue;
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null || e.IsErased || !string.Equals(e.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                    if (e is Line ln) list.Add((new Point2d(ln.StartPoint.X, ln.StartPoint.Y), new Point2d(ln.EndPoint.X, ln.EndPoint.Y)));
                    else if (e is Polyline pl)
                    {
                        int n = pl.NumberOfVertices, son = pl.Closed ? n : n - 1;
                        for (int i = 0; i < son; i++) list.Add((pl.GetPoint2dAt(i), pl.GetPoint2dAt((i + 1) % n)));
                    }
                }
                tr.Commit();
            }
            return list;
        }

        private const string LayerKalipBosluk = "KALIP BOSLUK (BEYKENT)";
        /// <summary>Ada boşluk: alanı döşeme aks dörtgeninin en çok bu oranı kadar olan, tümüyle tek döşemenin içindeki boşluk.</summary>
        private const double AdaBoslukAlanOrani = 0.30;
        /// <summary>Şerit çizgisinin ada boşluk kenarına en az uzaklığı (cm): takım bandı (pilye tarafı ~45) + pay.</summary>
        private const double AdaBoslukAcikCm = 50.0;
        /// <summary>Ada boşluktan kurtulmak için şerit çizgisinin en çok kayacağı uzaklık (cm).</summary>
        private const double AdaBoslukKaymaMaxCm = 120.0;

        /// <summary>
        /// Tüm köşeleri tek bir döşeme aks dörtgeninin içinde kalan küçük KALIP BOSLUK halkaları (elle eklenen şaft). ST4 boşlukları
        /// kiriş yüzleriyle çevrili olduğundan aks dörtgeninin içinde kalmaz; bunlar etkilenmez. Kimlikler Yardımcı çekirdeğine bildirilir.
        /// </summary>
        private static List<Ring> ReadAdaBosluklar(Database db, long minHandle, IReadOnlyList<Deneme2EksenKaydi> kayitlar)
        {
            var list = new List<Ring>();
            DosemeDonatiRunner.AutoAdaBoslukIds.Clear();
            var dortgenler = new List<(Ring R, double Alan)>();
            foreach (Deneme2EksenKaydi k in kayitlar)
            {
                if (k.DonatiYok) continue;
                Ring r = ToRing(k.Quad);
                if (r != null) dortgenler.Add((r, k.AreaCm2));
            }
            if (dortgenler.Count == 0) return list;
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < minHandle) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || pl.IsErased || pl.NumberOfVertices < 3) continue;
                    if (!string.Equals(pl.Layer, LayerKalipBosluk, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!pl.Closed && pl.GetPoint2dAt(0).GetDistanceTo(pl.GetPoint2dAt(pl.NumberOfVertices - 1)) > 0.5) continue;
                    var pts = new Point2d[pl.NumberOfVertices];
                    for (int i = 0; i < pts.Length; i++) pts[i] = pl.GetPoint2dAt(i);
                    double alan;
                    try { alan = pl.Area; } catch { continue; }
                    foreach (var d in dortgenler)
                    {
                        if (alan > AdaBoslukAlanOrani * d.Alan) continue;
                        if (!pts.All(p => d.R.Contains(p.X, p.Y))) continue;
                        list.Add(new Ring
                        {
                            Pts = pts,
                            MinX = pts.Min(q => q.X),
                            MinY = pts.Min(q => q.Y),
                            MaxX = pts.Max(q => q.X),
                            MaxY = pts.Max(q => q.Y)
                        });
                        DosemeDonatiRunner.AutoAdaBoslukIds.Add(id);
                        break;
                    }
                }
                tr.Commit();
            }
            return list;
        }

        /// <summary>
        /// Şerit (pc + u·[lo,hi]) çizgisi bir ada boşluğa <see cref="AdaBoslukAcikCm"/>'den yakınsa true; çakışan boşlukların
        /// tümünden kurtaran +nrm (<paramref name="sArti"/>) ve −nrm (<paramref name="sEksi"/>) kaymaları.
        /// </summary>
        private static bool AdaBoslukCakisir(Point2d pc, Vector2d u, Vector2d nrm, double lo, double hi, List<Ring> adalar,
            out double sArti, out double sEksi)
        {
            sArti = 0; sEksi = 0;
            bool cakisir = false;
            foreach (Ring r in adalar)
            {
                double tMin = double.MaxValue, tMax = double.MinValue, sMin = double.MaxValue, sMax = double.MinValue;
                foreach (Point2d p in r.Pts)
                {
                    Vector2d d = p - pc;
                    double t = d.DotProduct(u), s = d.DotProduct(nrm);
                    if (t < tMin) tMin = t;
                    if (t > tMax) tMax = t;
                    if (s < sMin) sMin = s;
                    if (s > sMax) sMax = s;
                }
                if (tMax < lo || tMin > hi) continue;
                if (sMin - AdaBoslukAcikCm >= -1e-6 || sMax + AdaBoslukAcikCm <= 1e-6) continue;
                cakisir = true;
                sArti = Math.Max(sArti, sMax + AdaBoslukAcikCm);
                sEksi = Math.Min(sEksi, sMin - AdaBoslukAcikCm);
            }
            return cakisir;
        }

        /// <summary>Bu komutla oluşturulan (handle ≥ <paramref name="minHandle"/>) kapalı polyline halkaları.</summary>
        private static List<Ring> ReadRings(Database db, string layer, long minHandle)
        {
            var list = new List<Ring>();
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < minHandle) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || pl.IsErased) continue;
                    if (!string.Equals(pl.Layer, layer, StringComparison.OrdinalIgnoreCase)) continue;
                    if (pl.NumberOfVertices < 3) continue;
                    if (!pl.Closed && pl.GetPoint2dAt(0).GetDistanceTo(pl.GetPoint2dAt(pl.NumberOfVertices - 1)) > 0.5) continue;
                    var pts = new Point2d[pl.NumberOfVertices];
                    for (int i = 0; i < pts.Length; i++) pts[i] = pl.GetPoint2dAt(i);
                    list.Add(new Ring
                    {
                        Pts = pts,
                        MinX = pts.Min(q => q.X),
                        MinY = pts.Min(q => q.Y),
                        MaxX = pts.Max(q => q.X),
                        MaxY = pts.Max(q => q.Y)
                    });
                }
                tr.Commit();
            }
            return list;
        }

        /// <summary>
        /// Bu komutun GPR yazı ve kılavuz çizgilerini siler (kullanıcı kararı: donatı çizildikten sonra GPR kalmaz).
        /// Yardımcı'nın GPR'de eşleşmeyen ilaveyi 10000 cm aşağı park etmesi geri alınır: kırmızı olarak yerinde kalır.
        /// </summary>
        private static void TemizleGprVeParki(Database db, long minHandle, List<Ring> katRings, out int silinen, out int geriAlinan)
        {
            silinen = 0;
            geriAlinan = 0;
            double katMinY = katRings.Count > 0 ? katRings.Min(r => r.MinY) : double.NaN;
            var up = Matrix3d.Displacement(new Vector3d(0, ParkCm, 0));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < minHandle) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || ent.IsErased) continue;
                    string lyr = ent.Layer ?? string.Empty;
                    // GPR yazı/kılavuz ve Yardımcı kontrol poligonları (ALT DUZ ALAN) bu çizimde kalmaz.
                    if (lyr.IndexOf("GPR", StringComparison.OrdinalIgnoreCase) >= 0
                        || string.Equals(lyr, LayerAltDuzAlan, StringComparison.OrdinalIgnoreCase))
                    {
                        ent.UpgradeOpen();
                        ent.Erase();
                        silinen++;
                        continue;
                    }
                    if (double.IsNaN(katMinY)) continue;
                    if (!string.Equals(lyr, LayerDonati, StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(lyr, LayerDonatiYazisi, StringComparison.OrdinalIgnoreCase))
                        continue;
                    Extents3d ex;
                    try { ex = ent.GeometricExtents; }
                    catch { continue; }
                    if (ex.MaxPoint.Y >= katMinY - 0.5 * ParkCm) continue;
                    ent.UpgradeOpen();
                    ent.TransformBy(up);
                    geriAlinan++;
                }
                tr.Commit();
            }
        }
    }
}
