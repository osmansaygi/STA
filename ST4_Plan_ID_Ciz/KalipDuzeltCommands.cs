using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Polygonize;
using NetTopologySuite.Operation.Union;
using ST4AksCizCSharp;
using NtsPolygon = NetTopologySuite.Geometries.Polygon;

// Derlemede CommandClass öznitelikleri var: AutoCAD yalnız listelenen sınıflardaki komutları kaydeder.
[assembly: CommandClass(typeof(ST4PlanIdCiz.KalipDuzeltCommands))]

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KALIPDUZELT: Kalıp Deneme 2 planında kat sınırı, merdiven ve boşluklar elle (her zamanki katmanlarında) düzeltildikten
    /// sonra döşeme donatısını ST4/DMX'ten yeni hale göre yeniden çizer.
    /// </summary>
    public class KalipDuzeltCommands
    {
        [CommandMethod("KALIPDUZELT")]
        public void KalipDuzeltKomut()
        {
            if (!PlanLisans.EnsureOrWarn()) return;
            if (!KalipDuzeltForm.TrySor(Application.DocumentManager.MdiActiveDocument?.Name, out string st4, out bool yuz)) return;
            Tek(d => KalipDuzelt.DonatiKomut(d, st4, yuz));
        }

        /// <summary>Formsuz: son ST4 dosyası ve kayıtlı ölçekle döşeme donatısını yeniler.</summary>
        [CommandMethod("KALIPDUZELTDONATI")]
        public void DonatiKomut() => Tek(d =>
        {
            string st4 = KalipDuzeltSt4.Bul(d.Name).Yol;
            if (string.IsNullOrEmpty(st4) || !File.Exists(st4))
            {
                if (!RememberedFilePrompt.TryPrompt(d.Editor, "\nKALIPDUZELT icin ST4 Dosyasi Secin",
                    "ST4 Dosyalari (*.st4)|*.st4|Tum Dosyalar (*.*)|*.*", RememberedFilePrompt.KindSt4, out st4))
                    return null;
                KalipDuzeltSt4.SeciliYaz(d.Name, st4);
            }
            else d.Editor.WriteMessage("\nKALIPDUZELT: ST4 = {0}", st4);
            return KalipDuzelt.DonatiKomut(d, st4, KalipDuzeltForm.OlcekYuzKayitli());
        });

        private static void Tek(Func<Document, string> islem)
        {
            if (!PlanLisans.EnsureOrWarn()) return;
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                string son = islem(doc);
                if (!string.IsNullOrEmpty(son)) doc.Editor.WriteMessage("\nKALIPDUZELT: {0}", son.Replace("\n", " "));
            }
            catch (System.Exception ex)
            {
                CommandEntry.WriteStaCommandError(doc.Editor, "KALIPDUZELT", ex);
            }
        }
    }

    internal static class KalipDuzelt
    {
        private const string LayerKatSiniri = "KAT SINIRI (BEYKENT)";
        private const string LayerMerdiven = "MERDIVEN (BEYKENT)";
        private const string LayerDosemeSiniri = "DOSEME SINIRI (BEYKENT)";
        /// <summary>Kapalı kat sınırı yokken sınır çizgisi arama payı (cm): çıkma/balkon ST4 döşeme kutusunu aşabilir.</summary>
        private const double SinirAramaPayCm = 400.0;
        private const string LayerDonati = "DONATI (BEYKENT)";
        private const string LayerDonatiYazisi = "DONATI YAZISI (BEYKENT)";

        /// <summary>Çizgi uçlarının birbirine / eski sınıra değmesi için uzatma payı (cm).</summary>
        private const double UzatmaCm = 1.5;
        /// <summary>Yay parçası örnekleme adımı (derece).</summary>
        private const double YayAdimDerece = 7.5;
        /// <summary>Eski donatı silme ve çapa kutusu payı (cm): çubuk kat sınırını 30 cm aşar, komşu kopya ≥ 150 cm uzakta.</summary>
        private const double BolgePayCm = 100.0;
        /// <summary>Kat sınırı ST4 özgün sınırından bu alandan (cm²) fazla farklıysa ST4 uyarısı.</summary>
        private const double St4FarkUyariCm2 = 2500.0;

        // ───────────────────────── Komut sarmalayıcıları (seçim) ─────────────────────────

        internal static string DonatiKomut(Document doc, string st4Path, bool yuz)
        {
            ObjectId[] ids = Sec(doc.Editor, "\nDonatısı yenilenecek kat planını pencereyle seçin (donatılı kopya): ");
            return ids == null ? "Donatı: seçim yapılmadı." : DonatiYenile(doc, st4Path, yuz, ids);
        }

        private static ObjectId[] Sec(Editor ed, string mesaj)
        {
            var opt = new PromptSelectionOptions { MessageForAdding = mesaj };
            PromptSelectionResult r = ed.GetSelection(opt);
            if (r.Status != PromptStatus.OK || r.Value == null || r.Value.Count == 0) return null;
            return r.Value.GetObjectIds();
        }

        // ───────────────────────── Donatı yenileme ─────────────────────────

        private static string _onbellekAnahtar;
        private static PlanIdDrawingManager _onbellekManager;
        private static List<KalipDuzeltKat> _onbellekKatlar;

        private static string OnbellekAnahtari(string st4Path, bool yuz)
        {
            string Zaman(string p)
            {
                try { return string.IsNullOrEmpty(p) || !File.Exists(p) ? "-" : File.GetLastWriteTimeUtc(p).Ticks.ToString(); }
                catch { return "?"; }
            }
            string dmx = null;
            try { dmx = DmxDosemeDonati.ResolvePath(st4Path); } catch { }
            return string.Join("|", Path.GetFullPath(st4Path).ToUpperInvariant(), Zaman(st4Path), Zaman(dmx), yuz ? "100" : "50");
        }

        /// <summary>
        /// Seçilen (donatılı) kat planının döşeme donatısını siler ve ST4/DMX'ten, çizimdeki güncel KAT SINIRI /
        /// KALIP BOSLUK / MERDIVEN nesnelerine göre yeniden çizer. Plan, ST4 kat planına döşeme adları (kat) ve
        /// kolon/perde çizgileri (konum) ile hizalanır.
        /// </summary>
        internal static string DonatiYenile(Document doc, string st4Path, bool yuz, ObjectId[] ids)
        {
            if (string.IsNullOrEmpty(st4Path) || !File.Exists(st4Path)) return "Donatı: ST4 dosyası bulunamadı.";
            Editor ed = doc.Editor;
            Database db = doc.Database;
            CommandEntry.ApplyStaDefaultDrawingDisplaySettings(doc);
            CommandEntry.ConfigureNtsNextGenOverlay();
            using KalipIlerleme ilerleme = KalipIlerleme.BaslatYoksa("KALIPDUZELT", ed);

            // 1) ST4 kat kayıtları (sanal çizim; aynı ST4/DMX/ölçek için oturumda bir kez).
            KalipIlerleme.Bolum(0.0, 0.5);
            string anahtar = OnbellekAnahtari(st4Path, yuz);
            if (_onbellekAnahtar != anahtar || _onbellekManager == null || _onbellekKatlar == null)
            {
                _onbellekAnahtar = null;
                var parser = new St4Parser();
                St4Model model = parser.Parse(st4Path);
                GprYapiAksLabels.TryMergeFromGprBesideSt4(st4Path, model);
                SlabAxesDirections.PopulateCornerAxisDirections(model);
                var manager = new PlanIdDrawingManager(model);
                List<KalipDuzeltKat> katlar = manager.KalipDuzeltKayitlariHesapla(db, ed, st4Path, yuz ? KalipPlanScale.Hundred : KalipPlanScale.Fifty);
                _onbellekManager = manager;
                _onbellekKatlar = katlar;
                _onbellekAnahtar = anahtar;
            }
            if (_onbellekKatlar.Count == 0) return "Donatı: ST4 dosyasında donatı kaydı olan kat yok.";
            if (_onbellekManager.Deneme2DmxBySlabId.Count == 0)
                return "Donatı: ST4 ile aynı adlı DMX dosyası yok ya da döşeme sayısı uyuşmuyor; donatı yenilenemez (ST4'te döşeme betonarmesini çalıştırın).";

            // 2) Seçimdeki çapalar.
            var adlar = new List<(string Ad, Point2d Pos)>();
            var kutular = new List<KalipDuzeltKutu>();
            var donatiMerkez = new List<Point2d>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in ids)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent)) continue;
                    PlanIdDrawingManager.KalipDuzeltCapaOku(ent, adlar, kutular);
                    if (DonatiKatmani(ent.Layer) && Merkez(ent, out Point2d m)) donatiMerkez.Add(m);
                }
                tr.Commit();
            }
            if (kutular.Count < 2) return "Donatı: seçimde kolon/perde çizgisi yok; kat planının tamamını pencereyle seçin.";

            // 3) Kat ve konum.
            var adSet = new HashSet<string>(adlar.Select(a => a.Ad), StringComparer.OrdinalIgnoreCase);
            var adaylar = _onbellekKatlar
                .Select(k => (Kat: k, Ad: k.DosemeAdlari.Count(adSet.Contains)))
                .ToList();
            int enAd = adaylar.Max(a => a.Ad);
            if (enAd > 0) adaylar = adaylar.Where(a => a.Ad >= Math.Max(1.0, 0.8 * enAd)).ToList();
            KalipDuzeltKat secKat = null;
            Vector2d delta = default;
            int secOy = 0, secDonati = -1, secAd = -1;
            foreach (var a in adaylar)
            {
                if (!Hizala(a.Kat, kutular, donatiMerkez, out Vector2d d, out int oy, out int don)) continue;
                double oran = (double)oy / Math.Max(1, a.Kat.Tasiyicilar.Count);
                double secOran = secKat == null ? -1 : (double)secOy / Math.Max(1, secKat.Tasiyicilar.Count);
                bool iyi = secKat == null || oran > secOran + 1e-9
                    || (Math.Abs(oran - secOran) <= 1e-9 && (a.Ad > secAd || (a.Ad == secAd && don > secDonati)));
                if (!iyi) continue;
                secKat = a.Kat; delta = d; secOy = oy; secDonati = don; secAd = a.Ad;
            }
            if (secKat == null)
                return "Donatı: seçilen plan ST4 kat planlarıyla hizalanamadı. ST4 dosyasını ve ölçeği kontrol edin; planın tamamını seçin.";
            double eslesme = (double)secOy / Math.Max(1, secKat.Tasiyicilar.Count);
            if (eslesme < 0.5)
                return string.Format("Donatı: plan ST4 ile uyuşmuyor ({0}: kolon/perdelerin yalnız %{1:0}'i eşleşti). Doğru ST4 dosyasını seçin.",
                    secKat.FloorName, 100.0 * eslesme);

            var kayitlar = new List<Deneme2EksenKaydi>(secKat.Kayitlar.Count);
            foreach (Deneme2EksenKaydi k in secKat.Kayitlar)
                kayitlar.Add(new Deneme2EksenKaydi(k.CopyNo, k.SlabId, k.X + delta.X, k.Y + delta.Y, k.AngleX, k.AngleY, k.AreaCm2,
                    k.Quad.Select(q => new Point2d(q.X + delta.X, q.Y + delta.Y)).ToArray(), k.ThicknessCm, k.UstKotM, k.DonatiYok));

            // 4) Kat sınırı denetimi + bölge.
            double minX = secKat.MinX + delta.X, minY = secKat.MinY + delta.Y, maxX = secKat.MaxX + delta.X, maxY = secKat.MaxY + delta.Y;
            var geciciSinir = new List<List<Point2d>>();
            int sinirSayisi = 0, disarida = 0;
            double st4Eklenen = 0.0, st4Cikan = 0.0;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                var halkalar = new List<Point2d[]>();
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || !KapaliKatmanCizgisi(pl, LayerKatSiniri)) continue;
                    var pts = new Point2d[pl.NumberOfVertices];
                    for (int i = 0; i < pts.Length; i++) pts[i] = pl.GetPoint2dAt(i);
                    if (!kayitlar.Any(k => Icinde(pts, k.X, k.Y))) continue;
                    halkalar.Add(pts);
                }
                if (halkalar.Count == 0)
                {
                    // Kapalı KAT SINIRI yok: kullanıcı sınırı DOSEME SINIRI / KAT SINIRI katmanında tek tek çizgilerle çizmiş olabilir.
                    // Bölgedeki bu çizgilerin kapattığı alan geçici kat sınırı sayılır (çizim değişmez).
                    try
                    {
                        var seg = new List<(Coordinate A, Coordinate B)>();
                        foreach (ObjectId id in ms)
                        {
                            if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent)) continue;
                            string lyr = ent.Layer ?? string.Empty;
                            if (!string.Equals(lyr, LayerKatSiniri, StringComparison.OrdinalIgnoreCase)
                                && !string.Equals(lyr, LayerDosemeSiniri, StringComparison.OrdinalIgnoreCase)) continue;
                            if (!Merkez(ent, out Point2d m)) continue;
                            if (m.X < minX - SinirAramaPayCm || m.X > maxX + SinirAramaPayCm || m.Y < minY - SinirAramaPayCm || m.Y > maxY + SinirAramaPayCm) continue;
                            ParcalariEkle(ent, seg);
                        }
                        if (seg.Count >= 3)
                        {
                            var gf2 = NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory();
                            List<NtsPolygon> yuzler = Poligonla(gf2, seg, null);
                            if (yuzler.Count > 0)
                                foreach (NtsPolygon p in Poligonlar(Birlestir(yuzler)))
                                {
                                    List<Point2d> hp = HalkaTemizle(p.ExteriorRing.Coordinates);
                                    if (hp.Count < 3) continue;
                                    Point2d[] pts = hp.ToArray();
                                    if (!kayitlar.Any(k => Icinde(pts, k.X, k.Y))) continue;
                                    halkalar.Add(pts);
                                    geciciSinir.Add(hp);
                                }
                        }
                    }
                    catch { }
                }
                tr.Commit();
                sinirSayisi = halkalar.Count;
                disarida = kayitlar.Count(k => !halkalar.Any(h => Icinde(h, k.X, k.Y)));
                foreach (Point2d[] h in halkalar)
                    foreach (Point2d p in h)
                    {
                        if (p.X < minX) minX = p.X;
                        if (p.Y < minY) minY = p.Y;
                        if (p.X > maxX) maxX = p.X;
                        if (p.Y > maxY) maxY = p.Y;
                    }
                // ST4 özgün kat sınırıyla alan karşılaştırması (uyarı için).
                try
                {
                    var gf = NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory();
                    Geometry yeni = HalkaBirlesimi(gf, halkalar, 0, 0);
                    Geometry ozgun = HalkaBirlesimi(gf, secKat.KatSinirlari, delta.X, delta.Y);
                    if (yeni != null && ozgun != null)
                    {
                        st4Eklenen = yeni.Difference(ozgun).Area;
                        st4Cikan = ozgun.Difference(yeni).Area;
                    }
                }
                catch { }
            }
            if (sinirSayisi == 0)
                return string.Format("Donatı: {0} planında döşemeleri içine alan kapalı KAT SINIRI çizgisi yok. DOSEME SINIRI çizgileri de kapalı bir çevre oluşturmuyor. Formdaki \"Kat sınırı yap\" ile yeni sınırı kapalı çizgi yapın.",
                    secKat.FloorName);

            // 5) Eski donatıyı sil.
            int silinenCubuk = 0, silinenYazi = 0;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || !DonatiKatmani(ent.Layer)) continue;
                    if (!Merkez(ent, out Point2d m)) continue;
                    if (m.X < minX - BolgePayCm || m.X > maxX + BolgePayCm || m.Y < minY - BolgePayCm || m.Y > maxY + BolgePayCm) continue;
                    if (ent is DBText || ent is MText) silinenYazi++; else silinenCubuk++;
                    ent.UpgradeOpen();
                    ent.Erase();
                }
                tr.Commit();
            }

            // 6) Yeniden çiz (okuma: tüm çizim; GPR/park temizliği: yalnız bu çalıştırmanın nesneleri).
            KalipIlerleme.Bolum(0.5, 1.0);
            var geciciIds = new List<ObjectId>();
            if (geciciSinir.Count > 0)
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    PlanIdDrawingManager.KalipDuzeltKatmanlariHazirla(tr, db);
                    foreach (List<Point2d> h in geciciSinir) geciciIds.Add(KapaliCiz(tr, ms, h, LayerKatSiniri));
                    tr.Commit();
                }
            // Merdiven içine DOSEME SINIRI ile çizilmiş kol sınırı çizgileri: çizim süresince MERDIVEN sayılır (konsol döşeme sanılmasın).
            List<ObjectId> merdivenSinir = MerdivenSinirCizgileri(db, minX - SinirAramaPayCm, minY - SinirAramaPayCm, maxX + SinirAramaPayCm, maxY + SinirAramaPayCm);
            KatmanDegistir(db, merdivenSinir, LayerMerdiven);
            long startHandle = db.Handseed.Value;
            try
            {
                Deneme2DosemeDonati.Run(doc, kayitlar, startHandle, _onbellekManager.Deneme2DmxBySlabId, yuz ? 1.5 : 1.0, 0);
            }
            finally
            {
                KatmanDegistir(db, merdivenSinir, LayerDosemeSiniri);
                if (geciciIds.Count > 0)
                    using (Transaction tr = db.TransactionManager.StartTransaction())
                    {
                        foreach (ObjectId id in geciciIds) Sil(tr, id);
                        tr.Commit();
                    }
            }

            int yeniCubuk = 0, yeniYazi = 0;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (id.Handle.Value < startHandle) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity ent) || ent.IsErased || !DonatiKatmani(ent.Layer)) continue;
                    if (ent is DBText || ent is MText) yeniYazi++; else yeniCubuk++;
                }
                tr.Commit();
            }
            try { ed.Regen(); } catch { }

            var sb = new System.Text.StringBuilder();
            sb.AppendFormat("Donatı yenilendi: {0} ({1} döşeme, kolon/perde eşleşmesi %{2:0}).\nEski {3} çubuk + {4} yazı silindi; yeni {5} çubuk + {6} yazı çizildi.",
                secKat.FloorName, kayitlar.Count, 100.0 * eslesme, silinenCubuk, silinenYazi, yeniCubuk, yeniYazi);
            if (geciciSinir.Count > 0)
                sb.Append("\nKat sınırı DOSEME SINIRI çizgilerinin kapattığı alandan alındı (kapalı KAT SINIRI çizgisi yoktu).");
            if (merdivenSinir.Count > 0)
                sb.AppendFormat("\nMerdiven içindeki {0} DOSEME SINIRI çizgisi merdiven sınırı sayıldı (konsol döşeme değil).", merdivenSinir.Count);
            if (disarida > 0)
                sb.AppendFormat("\n{0} ST4 döşemesi yeni kat sınırının dışında kaldı (donatısı çizilmedi).", disarida);
            if (st4Eklenen > St4FarkUyariCm2 || st4Cikan > St4FarkUyariCm2)
                sb.AppendFormat("\nUYARI: kat sınırı ST4'e göre +{0:0.0} m² / −{1:0.0} m² değişmiş; büyüyen kısım hesapta yok, ST4'ü de güncelleyin.",
                    st4Eklenen / 10000.0, st4Cikan / 10000.0);
            return sb.ToString();
        }

        /// <summary>
        /// Sanal kat planını seçimdeki kolon/perde kutularıyla öteleme oylamasıyla hizalar. Eşit oyda donatısı olan
        /// (donatılı) kopya seçilir. <paramref name="oy"/>: eşleşen sanal kolon/perde sayısı.
        /// </summary>
        private static bool Hizala(KalipDuzeltKat kat, List<KalipDuzeltKutu> gercek, List<Point2d> donatiMerkez,
            out Vector2d delta, out int oy, out int donati)
        {
            delta = default; oy = 0; donati = 0;
            if (kat.Tasiyicilar.Count < 2 || gercek.Count < 2) return false;
            var say = new Dictionary<(long, long), int>();
            foreach (KalipDuzeltKutu s in kat.Tasiyicilar)
                foreach (KalipDuzeltKutu g in gercek)
                {
                    if (Math.Abs(s.W - g.W) > 0.6 || Math.Abs(s.H - g.H) > 0.6) continue;
                    var key = ((long)Math.Round(g.Cx - s.Cx), (long)Math.Round(g.Cy - s.Cy));
                    say[key] = say.TryGetValue(key, out int c) ? c + 1 : 1;
                }
            if (say.Count == 0) return false;
            int enCok = say.Values.Max();
            if (enCok < 2) return false;
            bool bulundu = false;
            foreach (var kv in say.Where(kv => kv.Value >= 0.9 * enCok).OrderByDescending(kv => kv.Value).Take(6))
            {
                // İnce öteleme: bu kutudaki (±1,5 cm) çiftlerin ortalaması; oy = 0,5 cm içinde eşleşen sanal kutu sayısı.
                double sx = 0, sy = 0; int n = 0;
                foreach (KalipDuzeltKutu s in kat.Tasiyicilar)
                    foreach (KalipDuzeltKutu g in gercek)
                    {
                        if (Math.Abs(s.W - g.W) > 0.6 || Math.Abs(s.H - g.H) > 0.6) continue;
                        double dx = g.Cx - s.Cx, dy = g.Cy - s.Cy;
                        if (Math.Abs(dx - kv.Key.Item1) > 1.5 || Math.Abs(dy - kv.Key.Item2) > 1.5) continue;
                        sx += dx; sy += dy; n++;
                    }
                if (n == 0) continue;
                var d = new Vector2d(sx / n, sy / n);
                int eslesen = 0;
                foreach (KalipDuzeltKutu s in kat.Tasiyicilar)
                    if (gercek.Any(g => Math.Abs(s.W - g.W) <= 0.6 && Math.Abs(s.H - g.H) <= 0.6
                        && Math.Abs(g.Cx - s.Cx - d.X) <= 0.5 && Math.Abs(g.Cy - s.Cy - d.Y) <= 0.5))
                        eslesen++;
                double x0 = kat.MinX + d.X - BolgePayCm, x1 = kat.MaxX + d.X + BolgePayCm;
                double y0 = kat.MinY + d.Y - BolgePayCm, y1 = kat.MaxY + d.Y + BolgePayCm;
                int don = donatiMerkez.Count(m => m.X >= x0 && m.X <= x1 && m.Y >= y0 && m.Y <= y1);
                if (!bulundu || eslesen > oy || (eslesen == oy && don > donati))
                {
                    bulundu = true; delta = d; oy = eslesen; donati = don;
                }
            }
            return bulundu && oy >= 2;
        }

        // ───────────────────────── Geometri yardımcıları ─────────────────────────

        private static bool DonatiKatmani(string lyr) =>
            string.Equals(lyr, LayerDonati, StringComparison.OrdinalIgnoreCase)
            || string.Equals(lyr, LayerDonatiYazisi, StringComparison.OrdinalIgnoreCase);

        private static void KatmanDegistir(Database db, List<ObjectId> ids, string katman)
        {
            if (ids == null || ids.Count == 0) return;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                PlanIdDrawingManager.KalipDuzeltKatmanlariHazirla(tr, db);
                foreach (ObjectId id in ids)
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForWrite) is Entity ent)) continue;
                    try { ent.Layer = katman; } catch { }
                }
                tr.Commit();
            }
        }

        /// <summary>
        /// Merdiven kolunun sınırını göstermek için DOSEME SINIRI katmanında çizilmiş düz çizgiler: bir MERDIVEN (rıht) çizgisine
        /// paralel, bir basamak aralığında (10–45 cm) ve boyca örtüşen çizgi (ilk/son rıht) ya da en az iki rıhtın ucuna değen
        /// dik çizgi (kol yan kenarı). Kapalı/çok köşeli sınır çizgilerine dokunulmaz.
        /// </summary>
        private static List<ObjectId> MerdivenSinirCizgileri(Database db, double x0, double y0, double x1, double y1)
        {
            var sonuc = new List<ObjectId>();
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    var riht = new List<(Point2d A, Point2d B)>();
                    var aday = new List<(ObjectId Id, Point2d A, Point2d B)>();
                    foreach (ObjectId id in ms)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Line ln)) continue;
                        string lyr = ln.Layer ?? string.Empty;
                        bool m = string.Equals(lyr, LayerMerdiven, StringComparison.OrdinalIgnoreCase);
                        if (!m && !string.Equals(lyr, LayerDosemeSiniri, StringComparison.OrdinalIgnoreCase)) continue;
                        var a = new Point2d(ln.StartPoint.X, ln.StartPoint.Y);
                        var b = new Point2d(ln.EndPoint.X, ln.EndPoint.Y);
                        if (Math.Max(a.X, b.X) < x0 || Math.Min(a.X, b.X) > x1 || Math.Max(a.Y, b.Y) < y0 || Math.Min(a.Y, b.Y) > y1) continue;
                        if (a.GetDistanceTo(b) < 5.0) continue;
                        if (m) riht.Add((a, b)); else aday.Add((id, a, b));
                    }
                    tr.Commit();
                    if (riht.Count == 0) return sonuc;
                    foreach (var c in aday)
                    {
                        Vector2d u = (c.B - c.A).GetNormal();
                        double boy = c.A.GetDistanceTo(c.B);
                        bool merdiven = false;
                        int ucDegen = 0;
                        foreach (var r in riht)
                        {
                            Vector2d ru = (r.B - r.A).GetNormal();
                            double cos = Math.Abs(u.DotProduct(ru));
                            if (cos > 0.9994)
                            {
                                // Paralel: dik uzaklık bir basamak, boyca örtüşme.
                                double dik = Math.Abs((r.A - c.A).X * u.Y - (r.A - c.A).Y * u.X);
                                if (dik < 10.0 || dik > 45.0) continue;
                                double t0 = (r.A - c.A).DotProduct(u), t1 = (r.B - c.A).DotProduct(u);
                                double ort = Math.Min(boy, Math.Max(t0, t1)) - Math.Max(0.0, Math.Min(t0, t1));
                                if (ort >= 0.6 * Math.Min(boy, r.A.GetDistanceTo(r.B))) { merdiven = true; break; }
                            }
                            else if (cos < 0.035)
                            {
                                // Dik: rıht ucu çizginin üstünde.
                                foreach (Point2d p in new[] { r.A, r.B })
                                {
                                    double t = (p - c.A).DotProduct(u);
                                    double dik = Math.Abs((p - c.A).X * u.Y - (p - c.A).Y * u.X);
                                    if (dik <= 2.0 && t >= -2.0 && t <= boy + 2.0) { ucDegen++; break; }
                                }
                                if (ucDegen >= 2) { merdiven = true; break; }
                            }
                        }
                        if (merdiven) sonuc.Add(c.Id);
                    }
                }
            }
            catch { }
            return sonuc;
        }

        private static bool Merkez(Entity ent, out Point2d m)
        {
            try
            {
                Extents3d ex = ent.GeometricExtents;
                m = new Point2d(0.5 * (ex.MinPoint.X + ex.MaxPoint.X), 0.5 * (ex.MinPoint.Y + ex.MaxPoint.Y));
                return true;
            }
            catch { m = default; return false; }
        }

        private static bool KapaliKatmanCizgisi(Entity ent, string katman)
        {
            if (!(ent is Polyline pl) || pl.NumberOfVertices < 3) return false;
            if (!string.Equals(pl.Layer, katman, StringComparison.OrdinalIgnoreCase)) return false;
            return pl.Closed || pl.GetPoint2dAt(0).GetDistanceTo(pl.GetPoint2dAt(pl.NumberOfVertices - 1)) <= 0.5;
        }

        private static void Sil(Transaction tr, ObjectId id)
        {
            if (!(tr.GetObject(id, OpenMode.ForWrite, false, true) is DBObject o) || o.IsErased) return;
            o.Erase();
        }

        private static ObjectId KapaliCiz(Transaction tr, BlockTableRecord ms, List<Point2d> pts, string katman)
        {
            var pl = new Polyline();
            for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, pts[i], 0, 0, 0);
            pl.Closed = true;
            pl.Layer = katman;
            ms.AppendEntity(pl);
            tr.AddNewlyCreatedDBObject(pl, true);
            return pl.ObjectId;
        }

        /// <summary>Çizgi, polyline (yay parçaları örneklenir), yay ve çemberi düz parçalara ayırır.</summary>
        private static void ParcalariEkle(Entity ent, List<(Coordinate A, Coordinate B)> seg)
        {
            void Ekle(Point2d a, Point2d b)
            {
                if (a.GetDistanceTo(b) < 1e-6) return;
                seg.Add((new Coordinate(a.X, a.Y), new Coordinate(b.X, b.Y)));
            }
            void Yay(Point2d merkez, double r, double a0, double a1)
            {
                // a0 → a1 saat yönünün tersine.
                while (a1 < a0) a1 += 2 * Math.PI;
                int n = Math.Max(2, (int)Math.Ceiling((a1 - a0) / (YayAdimDerece * Math.PI / 180.0)));
                Point2d once = new Point2d(merkez.X + r * Math.Cos(a0), merkez.Y + r * Math.Sin(a0));
                for (int i = 1; i <= n; i++)
                {
                    double a = a0 + (a1 - a0) * i / n;
                    var p = new Point2d(merkez.X + r * Math.Cos(a), merkez.Y + r * Math.Sin(a));
                    Ekle(once, p);
                    once = p;
                }
            }
            switch (ent)
            {
                case Line ln:
                    Ekle(new Point2d(ln.StartPoint.X, ln.StartPoint.Y), new Point2d(ln.EndPoint.X, ln.EndPoint.Y));
                    break;
                case Polyline pl:
                {
                    int nv = pl.NumberOfVertices;
                    int ns = pl.Closed ? nv : nv - 1;
                    for (int i = 0; i < ns; i++)
                    {
                        if (pl.GetSegmentType(i) == SegmentType.Arc)
                        {
                            CircularArc2d arc = pl.GetArcSegment2dAt(i);
                            Point2d s = arc.StartPoint, e = arc.EndPoint, c = arc.Center;
                            double a0 = Math.Atan2(s.Y - c.Y, s.X - c.X), a1 = Math.Atan2(e.Y - c.Y, e.X - c.X);
                            if (arc.IsClockWise) Yay(c, arc.Radius, a1, a0); else Yay(c, arc.Radius, a0, a1);
                        }
                        else Ekle(pl.GetPoint2dAt(i), pl.GetPoint2dAt((i + 1) % nv));
                    }
                    break;
                }
                case Arc arc3:
                    Yay(new Point2d(arc3.Center.X, arc3.Center.Y), arc3.Radius, arc3.StartAngle, arc3.EndAngle);
                    break;
                case Circle ci:
                    Yay(new Point2d(ci.Center.X, ci.Center.Y), ci.Radius, 0, 2 * Math.PI);
                    break;
            }
        }

        private static LineString Uzat(GeometryFactory gf, Coordinate a, Coordinate b, double uzatma)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, L = Math.Sqrt(dx * dx + dy * dy);
            if (uzatma <= 0 || L < 1e-9) return gf.CreateLineString(new[] { a, b });
            double ux = dx / L * uzatma, uy = dy / L * uzatma;
            return gf.CreateLineString(new[] { new Coordinate(a.X - ux, a.Y - uy), new Coordinate(b.X + ux, b.Y + uy) });
        }

        /// <summary>
        /// Çizgileri düğümleyip kapalı yüzleri çıkarır. Önce uçlar olduğu gibi; yüz çıkmazsa (ya da <paramref name="sabit"/>
        /// verildiyse her zaman) serbest çizgiler <see cref="UzatmaCm"/> uzatılır. <paramref name="sabit"/> parçaları uzatılmaz.
        /// </summary>
        private static List<NtsPolygon> Poligonla(GeometryFactory gf, List<(Coordinate A, Coordinate B)> seg, List<(Coordinate A, Coordinate B)> sabit)
        {
            foreach (double uz in sabit != null ? new[] { UzatmaCm } : new[] { 0.0, UzatmaCm })
            {
                try
                {
                    var ls = new List<Geometry>(seg.Count + (sabit?.Count ?? 0));
                    foreach (var s in seg) ls.Add(Uzat(gf, s.A, s.B, uz));
                    if (sabit != null)
                        foreach (var s in sabit) ls.Add(gf.CreateLineString(new[] { s.A, s.B }));
                    Geometry dugumlu = UnaryUnionOp.Union(ls);
                    var pz = new Polygonizer();
                    pz.Add(dugumlu);
                    List<NtsPolygon> yuzler = pz.GetPolygons().OfType<NtsPolygon>().Where(p => p.Area > 1.0).ToList();
                    if (yuzler.Count > 0) return yuzler;
                }
                catch { }
            }
            return new List<NtsPolygon>();
        }

        private static Geometry Birlestir(IEnumerable<Geometry> parcalar)
        {
            List<Geometry> l = parcalar.Where(g => g != null && !g.IsEmpty).ToList();
            if (l.Count == 1) return l[0];
            return UnaryUnionOp.Union(l);
        }

        private static IEnumerable<NtsPolygon> Poligonlar(Geometry g)
        {
            if (g == null || g.IsEmpty) yield break;
            if (g is NtsPolygon p) { yield return p; yield break; }
            for (int i = 0; i < g.NumGeometries; i++)
            {
                Geometry c = g.GetGeometryN(i);
                if (c is NtsPolygon cp && !cp.IsEmpty) yield return cp;
                else if (c is GeometryCollection && !ReferenceEquals(c, g))
                    foreach (NtsPolygon ic in Poligonlar(c)) yield return ic;
            }
        }

        /// <summary>Halka köşeleri: kapanış tekrarı, çakışık ve doğrusal (0,05 cm) köşeler atılır.</summary>
        private static List<Point2d> HalkaTemizle(Coordinate[] c)
        {
            var pts = new List<Point2d>(c.Length);
            for (int i = 0; i < c.Length; i++)
            {
                var p = new Point2d(c[i].X, c[i].Y);
                if (pts.Count > 0 && pts[pts.Count - 1].GetDistanceTo(p) < 0.01) continue;
                pts.Add(p);
            }
            if (pts.Count > 1 && pts[0].GetDistanceTo(pts[pts.Count - 1]) < 0.01) pts.RemoveAt(pts.Count - 1);
            bool degisti = true;
            while (degisti && pts.Count > 3)
            {
                degisti = false;
                for (int i = 0; i < pts.Count; i++)
                {
                    Point2d a = pts[(i + pts.Count - 1) % pts.Count], b = pts[i], d = pts[(i + 1) % pts.Count];
                    double L = a.GetDistanceTo(d);
                    double sapma = L < 1e-9 ? b.GetDistanceTo(a)
                        : Math.Abs((d.X - a.X) * (a.Y - b.Y) - (a.X - b.X) * (d.Y - a.Y)) / L;
                    // Geri dönen uç (b, a–d doğrusunun dışına taşıyorsa) köşe sayılır.
                    double t = L < 1e-9 ? 0 : ((b.X - a.X) * (d.X - a.X) + (b.Y - a.Y) * (d.Y - a.Y)) / (L * L);
                    if (sapma > 0.05 || t < -1e-6 || t > 1 + 1e-6) continue;
                    pts.RemoveAt(i);
                    degisti = true;
                    break;
                }
            }
            return pts;
        }

        private static bool Icinde(Point2d[] h, double x, double y)
        {
            bool ic = false;
            for (int i = 0, j = h.Length - 1; i < h.Length; j = i++)
                if ((h[i].Y > y) != (h[j].Y > y) && x < (h[j].X - h[i].X) * (y - h[i].Y) / (h[j].Y - h[i].Y) + h[i].X)
                    ic = !ic;
            return ic;
        }

        /// <summary>Kapalı halkaların (ötelenmiş) birleşim alanı; kurulamazsa null.</summary>
        private static Geometry HalkaBirlesimi(GeometryFactory gf, List<Point2d[]> halkalar, double dx, double dy)
        {
            var l = new List<Geometry>();
            foreach (Point2d[] h in halkalar)
            {
                if (h == null || h.Length < 3) continue;
                var c = new Coordinate[h.Length + 1];
                for (int i = 0; i < h.Length; i++) c[i] = new Coordinate(h[i].X + dx, h[i].Y + dy);
                c[h.Length] = c[0].Copy();
                Geometry p = gf.CreatePolygon(c);
                if (!p.IsValid) p = p.Buffer(0);
                if (!p.IsEmpty) l.Add(p);
            }
            return l.Count == 0 ? null : Birlestir(l);
        }
    }
}
