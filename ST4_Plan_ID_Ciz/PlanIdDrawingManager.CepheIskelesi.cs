// CEPHEISKELESI: ST4 katından tek tuşla cephe iş iskelesi paftası (plan + görünüş + kesit + eleman detayları +
// tip detaylar / notlar / antet şablonu + hesap özeti + metraj). ISKELECIZ / ISKELEKESIT / KALIPISKELESI değişmez;
// çizim primitifleri IskelePlanDrawing'den alınır.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;
using NtsPolygon = NetTopologySuite.Geometries.Polygon;

namespace ST4PlanIdCiz
{
    internal sealed class CiKatBilgi { public string Ad; public double KotM; }

    internal sealed class CiMetrajSatiri { public string Eleman, Kesit, Birim; public double Miktar; }

    /// <summary>Tek bir cephe iskelesi projesinin girdileri ve sonuçları (çizim + rapor ortak).</summary>
    internal sealed class CepheIskelesiProje
    {
        public string St4Path, KatAdi = "", StatikDwg;
        public int KatIndex;
        public CiAyar Ayar = new CiAyar();
        public CiPlanAyar PlanAyar = new CiPlanAyar();
        public double ZeminKotM, UstKotM, YukseklikM;
        public List<CiKatBilgi> Katlar = new List<CiKatBilgi>();
        public CiPlan Plan;
        public CiHesapSonuc Hesap, Tip1Denemesi;
        public bool SinirCizimden, AksCiz = true;
        public readonly List<string> Uyarilar = new List<string>();
        public readonly List<string> Bilgiler = new List<string>();
        public string KesitCephesi = "";
        public double KesitMesafeCm = 20;

        public int KatAdedi => Hesap?.Kat ?? 1;
        /// <summary>k. platformun (0 tabanlı) zeminden yüksekliği, cm: ilk platform 0,80 m, sonra kat yüksekliği kadar.</summary>
        public double PlatformCm(int k) => Ayar.AyarMiliCm + 50.0 + Ayar.KatYukM * 100.0 * k;
        public double UstCm => PlatformCm(KatAdedi - 1) + 100.0;
        /// <summary>Ankraj kotları, zeminden cm (hesapta kullanılan: her bina katında kat seviyesinin 10 cm altı).</summary>
        public List<double> AnkrajCm => (Hesap?.AnkrajZM ?? new List<double>()).Select(z => z * 100.0).ToList();
        /// <summary>Hesap için ankraj kotları (model tabanından, m): zeminin üstündeki her kat seviyesinin 10 cm altı.</summary>
        /// Kat arası 4 m'yi aşan yerlerde (zemin dahil) aralığın ortasına en yakın platform seviyesinde ara ankraj (kolon/perdeye) eklenir.
        public List<double> AnkrajModelKotlariM()
        {
            var z = Katlar.Select(k => ((k.KotM - ZeminKotM) * 100.0 - 10.0) / 100.0).Where(v => v > 0.3).OrderBy(v => v).ToList();
            double ustM = z.Count > 0 ? z[z.Count - 1] : 0;
            var plat = new List<double>();
            for (int k = 0; PlatformCm(k) / 100.0 < ustM + Ayar.KatYukM; k++) plat.Add(PlatformCm(k) / 100.0);
            for (int dongu = 0; dongu < 50; dongu++)
            {
                var l = new List<double> { 0 }; l.AddRange(z);
                int i = Enumerable.Range(1, l.Count - 1).FirstOrDefault(j => l[j] - l[j - 1] > AraAnkrajM + 1e-6);
                if (i == 0) break;
                double orta = (l[i] + l[i - 1]) / 2;
                var aday = plat.Where(p => p > l[i - 1] + 0.5 && p < l[i] - 0.5).OrderBy(p => Math.Abs(p - orta)).ToList();
                double ek = aday.Count > 0 ? aday[0] : orta;
                z.Add(ek); z.Sort(); AraAnkrajlar.Add(ek * 100.0);
            }
            return z;
        }
        /// <summary>Kat arası ankrajlarının kotları (zeminden cm).</summary>
        public readonly List<double> AraAnkrajlar = new List<double>();
        public const double AraAnkrajM = 4.0;
        public string KotYazi(double cm) => (ZeminKotM + cm / 100.0).ToString("+0.00;-0.00", CultureInfo.InvariantCulture);

        /// <summary>Çapraz konan açıklıklar: ilk, son ve aradaki her 5. açıklık.</summary>
        public static SortedSet<int> CaprazAcikliklari(int n)
        {
            var s = new SortedSet<int>();
            if (n <= 0) return s;
            s.Add(0); s.Add(n - 1);
            for (int b = 5; b < n - 1; b += 5) s.Add(b);
            return s;
        }

        public List<CiMetrajSatiri> Metraj()
        {
            var l = new List<CiMetrajSatiri>();
            if (Plan == null || Hesap == null) return l;
            int nk = KatAdedi;
            CiKesitSeti s = Hesap.Set;
            int dikme = Plan.Dikmeler.Count;
            l.Add(new CiMetrajSatiri { Eleman = "Dikme (aks)", Kesit = s.Dikme.Ad, Birim = "adet", Miktar = dikme });
            l.Add(new CiMetrajSatiri { Eleman = "Dikme toplam boyu", Kesit = s.Dikme.Ad, Birim = "m", Miktar = dikme * (UstCm - Ayar.AyarMiliCm) / 100.0 });
            l.Add(new CiMetrajSatiri { Eleman = "Alt ayar mili + taban", Kesit = "ayarlı", Birim = "adet", Miktar = dikme });
            List<int> sinif = Plan.BoySiniflari();
            foreach (int b in sinif)
            {
                int boyuna = Plan.Yataylar.Count(y => y.Tur != 2 && y.BoyCm == b), dis = Plan.Yataylar.Count(y => y.Tur == 1 && y.BoyCm == b), enine = Plan.Yataylar.Count(y => y.Tur == 2 && y.BoyCm == b);
                int adet = nk * (boyuna + enine) + 2 * nk * dis;
                if (adet == 0) continue;
                l.Add(new CiMetrajSatiri { Eleman = Plan.BoyKodu(b, sinif) + " yatay (" + b.ToString(CultureInfo.InvariantCulture) + " cm)", Kesit = enine > 0 && boyuna == 0 ? s.UstEnine.Ad : s.Boyuna.Ad, Birim = "adet", Miktar = adet });
            }
            int capraz = 0;
            foreach (CiCephe c in Plan.Cepheler) capraz += CaprazAcikliklari(Math.Max(0, c.Ist.Count - 1)).Count * Math.Max(1, nk - 1);
            l.Add(new CiMetrajSatiri { Eleman = "Çapraz (diyagonal)", Kesit = s.Capraz.Ad, Birim = "adet", Miktar = capraz });
            double icBoy = Plan.Yataylar.Where(y => y.Tur == 0).Sum(y => y.A.Distance(y.B)), disBoy = Plan.Yataylar.Where(y => y.Tur == 1).Sum(y => y.A.Distance(y.B));
            l.Add(new CiMetrajSatiri { Eleman = "Metal platform (kalas)", Kesit = "70 cm", Birim = "m²", Miktar = (icBoy + disBoy) / 2.0 * Plan.Ayar.GenCm / 1e4 * nk });
            l.Add(new CiMetrajSatiri { Eleman = "Tekmelik", Kesit = "h = 15 cm", Birim = "m", Miktar = disBoy / 100.0 * nk });
            l.Add(new CiMetrajSatiri { Eleman = "Ankraj (" + Ayar.AnkrajBoyut + ")", Kesit = Hesap.AnkrajAtlamali ? "dikme atlamalı" : "her dikmede", Birim = "adet", Miktar = Plan.AktifAnkrajlar(Hesap.AnkrajAtlamali).Count * Math.Max(1, Hesap.AnkrajZM.Count) });
            l.Add(new CiMetrajSatiri { Eleman = "İskele cephe alanı", Kesit = "", Birim = "m²", Miktar = disBoy / 100.0 * UstCm / 100.0 });
            return l;
        }
    }

    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>Kat listesi (form için): ad, kot ve kat eleman birleşiminin alanı (m²).</summary>
        internal List<(string Ad, double KotM, double AlanM2)> CiKatListesi()
        {
            var l = new List<(string, double, double)>();
            GeometryFactory eski = _ntsDrawFactory;
            _ntsDrawFactory = _ntsDrawFactory ?? NtsGeometryServices.Instance.CreateGeometryFactory();
            try
            {
                foreach (FloorInfo f in _model.Floors)
                {
                    double alan = 0;
                    try { Geometry u = BuildFloorElementUnionCore(f); if (u != null) alan = u.Area / 1e4; } catch { }
                    l.Add((f.Name, _model.BuildingBaseKotu + f.ElevationM, alan)); // STA4CAD kotu
                }
            }
            finally { _ntsDrawFactory = eski; }
            return l;
        }

        /// <summary>
        /// Katın eleman birleşimi (model koordinatı, cm) ve kalıp altlığının çizim ötelemesi için aks sınırı sol-alt köşesi.
        /// </summary>
        internal Geometry CiKatBirlesimi(int floorIdx, out double bazX, out double bazY)
        {
            bazX = bazY = 0;
            GeometryFactory eski = _ntsDrawFactory;
            _ntsDrawFactory = _ntsDrawFactory ?? NtsGeometryServices.Instance.CreateGeometryFactory();
            try
            {
                FloorInfo floor = _model.Floors[floorIdx];
                Geometry u = BuildFloorElementUnionCore(floor);
                if (u == null || u.IsEmpty) return null;
                var e0 = GetAksSiniriEnvelope(u, floor);
                bazX = e0.Xmin; bazY = e0.Ymin;
                try
                {
                    Geometry ax = u;
                    List<Geometry> iz = BuildKolonApplicationIzGeoms(floorIdx);
                    if (iz != null && iz.Count > 0)
                    {
                        foreach (Geometry g in iz) ax = ax == null || ax.IsEmpty ? g : ax.Union(g);
                        bazX = GetAksSiniriEnvelope(ax, floor).Xmin;
                    }
                }
                catch { }
                return u;
            }
            finally { _ntsDrawFactory = eski; }
        }

        /// <summary>Klasik kesit işareti (daire + harf + bakış oku, kesikli kesit çizgisi) — kalıp planlarındakiyle aynı.</summary>
        internal void CiKesitIsareti(Transaction tr, BlockTableRecord btr, Database db, Point3d a, Point3d b, Vector2d bakis, string harf)
        {
            Vector2d u = new Vector2d(b.X - a.X, b.Y - a.Y);
            if (u.Length < 1e-6) return;
            u = u.GetNormal();
            var lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            ObjectId dashId = lt.Has("DASHED") ? lt["DASHED"] : ObjectId.Null;
            double r = KesitEtiketRadiusCm;
            AppendDashedCutSegment(tr, btr, dashId, a.X + u.X * r, a.Y + u.Y * r, b.X - u.X * r, b.Y - u.Y * r);
            DrawKesitEtiketDxfStyle(tr, btr, db, a, u, bakis, false, harf);
            DrawKesitEtiketDxfStyle(tr, btr, db, b, u, bakis, true, harf);
        }

        /// <summary>Klasik kot işareti (üçgen + kot yazısı) — kesit şemalarındakiyle aynı.</summary>
        internal void CiKotIsareti(Transaction tr, BlockTableRecord btr, Database db, double x, double y, string metin)
        {
            DrawKesitKotClassicSymbol(tr, btr, x, y, 0.0, 1.0);
            AppendKesitKotElevationDbText(tr, btr, db, GetOrCreateYaziBeykentTextStyle(tr, db), metin,
                x + KesitKotTriHalfWidthCm, y + KesitKotTriHeightCm + KesitKotTextAboveExtensionCm, 0.0);
        }

        internal void CiKatmanlar(Transaction tr, Database db) => EnsureLayers(tr, db);

        /// <summary>Seçilen katın kalıp planını (akslı, kesitsiz, antetsiz) altlık olarak çizer: aks sınırı sol-altı = nokta.</summary>
        internal void CiAltlikCiz(Database db, Editor ed, Point3d nokta, string st4Path, int floorIdx, bool aksCiz = true)
        {
            HashSet<ObjectId> once = CiModelIdleri(db);
            DrawFormworkPlan50(db, ed, nokta, st4Path, KalipPlanScale.Fifty,
                suppressKirisPerdeKolonDosemeLabels: true, completionMessageCmdTag: "CEPHEISKELESI",
                layoutFlags: new Kalip50LayoutFlags(plainInsertPoint: true, singleCopyPerFloor: true, noAntetAndBinaSema: true, noAxes: !aksCiz, noSections: true, yalnizKatIndex: floorIdx));
            // Kat adı / kot açıklaması ("1. NORMAL (10m)") iskele paftasında basılmaz.
            FloorInfo floor = _model.Floors[floorIdx];
            string baslik = string.Format(CultureInfo.InvariantCulture, "{0} ({1}m)", floor.Name, floor.ElevationM.ToString("0", CultureInfo.InvariantCulture));
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (once.Contains(id)) continue;
                    if (tr.GetObject(id, OpenMode.ForRead) is DBText t && string.Equals((t.TextString ?? "").Trim(), baslik, StringComparison.Ordinal)) { t.UpgradeOpen(); t.Erase(); }
                }
                tr.Commit();
            }
        }

        private static readonly string[] CiEtiketKatmanlari = { "KIRIS ISMI", "KOLON ISMI", "PERDE ISMI", "DOSEME ISMI", "YUK YAZISI", "KOT YAZI", "KOT CIZGI",
            "ETIKET CIZGISI", "DOSEME PAFTA", "OLCU (", "KESIT", "POZ ", "DONATI", "YAZI (" };
        private static bool CiEtiketKatmani(string ly)
        {
            foreach (string k in CiEtiketKatmanlari) if (ly.StartsWith(k, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private static HashSet<ObjectId> CiModelIdleri(Database db)
        {
            var s = new HashSet<ObjectId>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead)) s.Add(id);
                tr.Commit();
            }
            return s;
        }

        /// <summary>
        /// Kat planını (kiriş, kolon, döşeme, merdiven, boşluk, yazılar; istenirse akslar) statik proje DWG'sindeki
        /// "… KAT KALIP PLANI" paftasından kopyalar; ST4 akslarıyla çakıştırılır. Başarısızsa false (ST4 altlığı çizilir).
        /// </summary>
        internal bool CiStatikPlanKopyala(Database db, KiStatikAks v, int floorIdx, double offX, double offY, bool aksCiz, out string bilgi)
        {
            bilgi = null;
            if (v?.Db == null) { bilgi = "statik proje DWG'si okunamadı"; return false; }
            FloorInfo floor = _model.Floors[floorIdx];
            KiSaSecim sc;
            try { sc = KiStatikAksSec(new KalipIskelesiProje { StatikVeri = v }, floor); }
            catch (System.Exception ex) { bilgi = "statik DWG'de kat planı aranamadı (" + ex.Message + ")"; return false; }
            if (sc == null || sc.Hata != null || sc.Kutu == null)
            {
                bilgi = (sc?.Hata ?? "statik DWG'de kat planı bulunamadı.").Replace("; ST4 aksları çizildi.", "").Replace(" ST4 aksları çizildi.", "").TrimEnd('.');
                return false;
            }
            const double pay = 12.0;
            Extents3d k = sc.Kutu.Value;
            double x1 = k.MinPoint.X + sc.Kx - pay, x2 = k.MaxPoint.X + sc.Kx + pay, y1 = k.MinPoint.Y + sc.Ky - pay, y2 = k.MaxPoint.Y + sc.Ky + pay;
            var ids = new ObjectIdCollection();
            using (Transaction str = v.Db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)str.GetObject(v.Db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)str.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (!(str.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    string ly = e.Layer ?? "";
                    bool aks = ly.StartsWith("AKS ", StringComparison.OrdinalIgnoreCase);
                    if (!aksCiz && aks) continue;
                    // Etiketler (kiriş/kolon/perde/döşeme adları, yük ve kot yazıları, etiket çerçeveleri) ve ölçüler alınmaz; akslar hariç.
                    if (!aks && (e is Autodesk.AutoCAD.DatabaseServices.Dimension || e is DBText || e is MText || CiEtiketKatmani(ly))) continue;
                    Extents3d x;
                    try { x = e.GeometricExtents; } catch { continue; }
                    if (x.MinPoint.X < x1 || x.MaxPoint.X > x2 || x.MinPoint.Y < y1 || x.MaxPoint.Y > y2) continue;
                    ids.Add(id);
                }
                str.Commit();
            }
            if (ids.Count < 20) { bilgi = "statik DWG'deki kat planı bölgesinde yeterli nesne yok"; return false; }
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                    var map = new IdMapping();
                    db.WblockCloneObjects(ids, bt[BlockTableRecord.ModelSpace], map, DuplicateRecordCloning.Ignore, false);
                    Matrix3d m = Matrix3d.Displacement(new Vector3d(offX - sc.Kx, offY - sc.Ky, 0));
                    foreach (IdPair pr in map)
                    {
                        if (!pr.IsCloned || !pr.IsPrimary || !pr.Value.IsValid) continue;
                        if (tr.GetObject(pr.Value, OpenMode.ForWrite) is Entity e && e.OwnerId == bt[BlockTableRecord.ModelSpace]) e.TransformBy(m);
                    }
                    tr.Commit();
                }
            }
            catch (System.Exception ex) { bilgi = "statik DWG'den kat planı kopyalanamadı (" + ex.Message + ")"; return false; }
            bilgi = string.Format(CultureInfo.InvariantCulture, "\"{0}\" paftasından {1} nesne alındı{2}{3}.", BuildKalipPlanAntetTitle(floor), ids.Count, aksCiz ? " (akslar dahil)" : " (akslar hariç)", sc.Not ?? "");
            return true;
        }
    }

    /// <summary>Cephe iskelesi paftasının çizimi (AutoCAD).</summary>
    internal static partial class CepheIskelesiCizim
    {
        private const string LYazi = "YAZI (BEYKENT)", LDetay = "ISKELE DETAY (BEYKENT)", LOlcu = "OLCU (BEYKENT)", LCapraz = "ISKELE CAPRAZ (BEYKENT)",
            LGizli = "ISKELE DETAY GIZLI (BEYKENT)", LFlans = "ISKELE FLANS (BEYKENT)", LYatay = "ISKELE YATAY (BEYKENT)", LBolt = "ISKELE BOLT (BEYKENT)",
            LAnkraj = "ISKELE ANKRAJ (BEYKENT)", LKesit = "KESIT ISMI (BEYKENT)", LBina = "DOSEME SINIRI (BEYKENT)";
        private const string SablonKaynak = "ST4PlanIdCiz.CepheIskelesi.ISKELE_PAFTA.dwg";
        // Şablon (ISKELE_PAFTA.dwg) ölçüleri
        private const double SbIcSol = 19650.4, SbIcSag = 26759.3, SbIcAlt = -175.5, SbIcUst = 4224.5, SbDisPay = 50.0;
        private const double SbTipDetayGen = 1376.0, SbTipDetayAlt = 2733.5;
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        private sealed class Ctx
        {
            public Transaction Tr; public BlockTableRecord Ms; public Database Db;
            public ObjectId Yazi, DimPlan, DimDetay;
            public PlanIdDrawingManager Mgr;
        }

        // ---------------- primitifler ----------------
        private static void Ekle(Ctx c, Entity e) => IskelePlanDrawing.Append(c.Tr, c.Ms, e);
        private static void Cizgi(Ctx c, double x1, double y1, double x2, double y2, string ly) => Ekle(c, new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0)) { Layer = ly });
        private static void Kutu(Ctx c, double x1, double y1, double x2, double y2, string ly)
        {
            var pl = new Polyline { Layer = ly, Closed = true };
            pl.AddVertexAt(0, new Point2d(x1, y1), 0, 0, 0); pl.AddVertexAt(1, new Point2d(x2, y1), 0, 0, 0);
            pl.AddVertexAt(2, new Point2d(x2, y2), 0, 0, 0); pl.AddVertexAt(3, new Point2d(x1, y2), 0, 0, 0);
            Ekle(c, pl);
        }
        private static void Daire(Ctx c, double x, double y, double r, string ly) => Ekle(c, new Circle(new Point3d(x, y, 0), Vector3d.ZAxis, r) { Layer = ly });
        /// <summary>hiza: 0 sol-taban, 1 orta-orta, 2 sağ-taban, 3 sol-orta.</summary>
        private static DBText Yaz(Ctx c, double x, double y, string metin, double h, string ly = LYazi, int hiza = 1, double aci = 0)
        {
            var t = new DBText { Layer = ly, TextString = metin ?? "", Height = h, Rotation = aci, TextStyleId = c.Yazi };
            var p = new Point3d(x, y, 0);
            if (hiza == 0) t.Position = p;
            else
            {
                t.HorizontalMode = hiza == 2 ? TextHorizontalMode.TextRight : hiza == 3 ? TextHorizontalMode.TextLeft : TextHorizontalMode.TextCenter;
                t.VerticalMode = hiza == 2 ? TextVerticalMode.TextBase : TextVerticalMode.TextVerticalMid;
                t.AlignmentPoint = p;
            }
            Ekle(c, t);
            try { if (hiza != 0) t.AdjustAlignment(c.Db); } catch { }
            return t;
        }
        private static void Baslik(Ctx c, double xOrta, double y, string metin, string alt = null)
        {
            DBText t = Yaz(c, xOrta, y, metin, 20, LKesit);
            double w = 0;
            try { Extents3d x = t.GeometricExtents; w = x.MaxPoint.X - x.MinPoint.X; } catch { w = metin.Length * 14; }
            Cizgi(c, xOrta - w / 2 - 10, y - 16, xOrta + w / 2 + 10, y - 16, LKesit);
            if (!string.IsNullOrEmpty(alt)) Yaz(c, xOrta, y - 34, alt, 10);
        }
        private static void OlcuHizali(Ctx c, double x1, double y1, double x2, double y2, double ox, double oy)
        {
            if (Math.Abs(x2 - x1) + Math.Abs(y2 - y1) < 5) return;
            var d = new AlignedDimension(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0), new Point3d((x1 + x2) / 2 + ox, (y1 + y2) / 2 + oy, 0), "", c.DimPlan) { Layer = LOlcu };
            Ekle(c, d);
        }
        private static void KotIsareti(Ctx c, double x, double y, string metin)
        {
            Cizgi(c, x - 60, y, x - 20, y, LOlcu);
            c.Mgr.CiKotIsareti(c.Tr, c.Ms, c.Db, x, y, metin);
        }
        private static void Boru(Ctx c, double x1, double y1, double x2, double y2, double yari, string ly)
        {
            double dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy);
            if (l < 1e-6) return;
            double nx = -dy / l * yari, ny = dx / l * yari;
            Cizgi(c, x1 + nx, y1 + ny, x2 + nx, y2 + ny, ly);
            Cizgi(c, x1 - nx, y1 - ny, x2 - nx, y2 - ny, ly);
        }
        private static void Zemin(Ctx c, double x1, double x2, double y)
        {
            Cizgi(c, x1, y, x2, y, LBina);
            for (double x = x1 + 10; x <= x2; x += 20) Cizgi(c, x, y, x - 12, y - 12, LGizli);
        }
        private static void AyarMili(Ctx c, double x, double y, double h)
        {
            Kutu(c, x - 7.5, y, x + 7.5, y + 1.5, LFlans);
            Cizgi(c, x - 1.6, y + 1.5, x - 1.6, y + h, LFlans); Cizgi(c, x + 1.6, y + 1.5, x + 1.6, y + h, LFlans);
            Kutu(c, x - 4.5, y + h - 4, x + 4.5, y + h, LFlans);
        }

        private static HashSet<ObjectId> Idler(BlockTableRecord ms) { var s = new HashSet<ObjectId>(); foreach (ObjectId id in ms) s.Add(id); return s; }

        private static bool YeniKutu(Transaction tr, BlockTableRecord ms, HashSet<ObjectId> once, out Extents3d kutu)
        {
            kutu = new Extents3d(); bool var = false;
            foreach (ObjectId id in ms)
            {
                if (once != null && once.Contains(id)) continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                try
                {
                    Extents3d x = e.GeometricExtents;
                    if (double.IsNaN(x.MinPoint.X) || Math.Abs(x.MinPoint.X) > 1e9) continue;
                    if (!var) { kutu = x; var = true; } else kutu.AddExtents(x);
                }
                catch { }
            }
            return var;
        }

        /// <summary>Çizimdeki kapalı çizgilerden bina birleşimi (birleştirilmiş / dilatasyonlu projeler).</summary>
        internal static Geometry CizimdenBina(Database db, IEnumerable<ObjectId> idler)
        {
            GeometryFactory gf = NtsGeometryServices.Instance.CreateGeometryFactory();
            var polys = new List<Geometry>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in idler)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || pl.NumberOfVertices < 3) continue;
                    var cs = new List<Coordinate>();
                    int n = pl.NumberOfVertices;
                    for (int i = 0; i < n; i++)
                    {
                        Point2d p = pl.GetPoint2dAt(i);
                        cs.Add(new Coordinate(p.X, p.Y));
                        if (Math.Abs(pl.GetBulgeAt(i)) > 1e-6 && (i < n - 1 || pl.Closed))
                            for (int k = 1; k < 8; k++)
                            {
                                try { Point3d q = pl.GetPointAtParameter(i + k / 8.0); cs.Add(new Coordinate(q.X, q.Y)); } catch { }
                            }
                    }
                    if (cs[0].Distance(cs[cs.Count - 1]) > 1e-6) cs.Add(new Coordinate(cs[0].X, cs[0].Y));
                    if (cs.Count < 4) continue;
                    try
                    {
                        Geometry g = gf.CreatePolygon(gf.CreateLinearRing(cs.ToArray()));
                        if (!g.IsValid) g = g.Buffer(0);
                        if (!g.IsEmpty) polys.Add(g);
                    }
                    catch { }
                }
                tr.Commit();
            }
            if (polys.Count == 0) return null;
            Geometry u = polys[0];
            for (int i = 1; i < polys.Count; i++) u = u.Union(polys[i]);
            return u;
        }

        /// <summary>
        /// Statik projeden kopyalanan kat planının taşıyıcı çizgilerinden (kiriş, kolon, perde, döşeme sınırı) kat dış sınırını kurar.
        /// Çizgiler 1,5 cm şişirilip birleştirilir, dış kabuklar doldurulur; iç avlular ST4 birleşiminden alınır. Sonuç model koordinatında.
        /// </summary>
        internal static Geometry StatikBina(Database db, IEnumerable<ObjectId> idler, double offX, double offY, Geometry st4Bina, out string not)
        {
            // Önce kat sınırı çizgisi (KAT SINIRI), sonra döşeme sınırı (DOSEME SINIRI); kurulamazsa taşıyıcı çizgiler (kiriş, kolon, perde, döşeme).
            var liste = idler.ToList();
            Geometry b = StatikBinaKatman(db, liste, offX, offY, st4Bina, new[] { "KAT SINIRI" }, out not);
            if (b == null || b.IsEmpty) b = StatikBinaKatman(db, liste, offX, offY, st4Bina, new[] { "DOSEME SINIRI" }, out not);
            if (b == null || b.IsEmpty) b = StatikBinaKatman(db, liste, offX, offY, st4Bina, new[] { "KIRIS (", "KOLON (", "PERDE (", "DOSEME SINIRI", "DOSEME (" }, out not);
            else not = "kat sınırı (KAT SINIRI / DOSEME SINIRI) çizgisinden";
            if (b == null || b.IsEmpty) return b;
            // 40 cm'den küçük girinti/çıkıntıları (kiriş ucu, kolon dişi) sadeleştir; köşeler keskin kalır.
            try
            {
                var bp = new NetTopologySuite.Operation.Buffer.BufferParameters { JoinStyle = NetTopologySuite.Operation.Buffer.JoinStyle.Mitre, MitreLimit = 10 };
                Geometry s = b.Buffer(20, bp).Buffer(-20, bp).Buffer(-20, bp).Buffer(20, bp);
                if (!s.IsEmpty && Math.Abs(s.Area - b.Area) < 0.05 * b.Area) b = s;
            }
            catch { }
            return b;
        }

        private static Geometry StatikBinaKatman(Database db, List<ObjectId> idler, double offX, double offY, Geometry st4Bina, string[] katman, out string not)
        {
            not = null;
            GeometryFactory gf = NtsGeometryServices.Instance.CreateGeometryFactory();
            var cizgi = new List<Geometry>();
            void Ekle(List<Coordinate> cs) { if (cs.Count >= 2) try { cizgi.Add(gf.CreateLineString(cs.ToArray())); } catch { } }
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in idler)
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    string ly = e.Layer ?? "";
                    if (!katman.Any(k => ly.StartsWith(k, StringComparison.OrdinalIgnoreCase))) continue;
                    var cs = new List<Coordinate>();
                    if (e is Line l) { cs.Add(new Coordinate(l.StartPoint.X - offX, l.StartPoint.Y - offY)); cs.Add(new Coordinate(l.EndPoint.X - offX, l.EndPoint.Y - offY)); }
                    else if (e is Arc a)
                        for (int k = 0; k <= 12; k++) { double t = a.StartAngle + (a.TotalAngle * k / 12.0); cs.Add(new Coordinate(a.Center.X + a.Radius * Math.Cos(t) - offX, a.Center.Y + a.Radius * Math.Sin(t) - offY)); }
                    else if (e is Polyline pl)
                    {
                        int n = pl.NumberOfVertices, son = pl.Closed ? n : n - 1;
                        for (int i = 0; i < n; i++)
                        {
                            Point2d p = pl.GetPoint2dAt(i); cs.Add(new Coordinate(p.X - offX, p.Y - offY));
                            if (i < son && Math.Abs(pl.GetBulgeAt(i)) > 1e-6)
                                for (int k = 1; k < 8; k++) { try { Point3d q = pl.GetPointAtParameter(i + k / 8.0); cs.Add(new Coordinate(q.X - offX, q.Y - offY)); } catch { } }
                        }
                        if (pl.Closed && n > 1) cs.Add(new Coordinate(cs[0].X, cs[0].Y));
                    }
                    Ekle(cs);
                }
                tr.Commit();
            }
            if (cizgi.Count < 1) { not = "statik planda kiriş/kolon çizgisi bulunamadı"; return null; }
            Geometry kutle;
            try { kutle = NetTopologySuite.Operation.Union.UnaryUnionOp.Union(cizgi.Select(g => g.Buffer(1.5, 2)).ToList()); }
            catch (System.Exception ex) { not = "statik plan çizgileri birleştirilemedi (" + ex.Message + ")"; return null; }
            var dolu = new List<Geometry>();
            for (int i = 0; i < kutle.NumGeometries; i++)
                if (kutle.GetGeometryN(i) is NtsPolygon pg && pg.Shell != null) dolu.Add(gf.CreatePolygon(pg.Shell.Coordinates));
            if (dolu.Count == 0) { not = "statik planın dış sınırı kurulamadı"; return null; }
            Geometry b = NetTopologySuite.Operation.Union.UnaryUnionOp.Union(dolu).Buffer(-1.5, 2);
            // Ufak parçaları (yazı çerçevesi, merdiven parçası vb.) at: en büyük parçanın %2'sinden küçükler
            double enb = 0; for (int i = 0; i < b.NumGeometries; i++) enb = Math.Max(enb, b.GetGeometryN(i).Area);
            var parca = new List<Geometry>();
            for (int i = 0; i < b.NumGeometries; i++) if (b.GetGeometryN(i).Area >= enb * 0.02) parca.Add(b.GetGeometryN(i));
            b = parca.Count == 1 ? parca[0] : gf.BuildGeometry(parca).Union();
            double st4Alan = st4Bina?.Area ?? 0;
            if (st4Alan > 0 && (b.Area < 0.6 * st4Alan || b.Area > 1.8 * st4Alan))
            { not = string.Format(CultureInfo.InvariantCulture, "statik plandan kurulan sınır ST4 katıyla uyuşmadı ({0:0} / {1:0} m²)", b.Area / 1e4, st4Alan / 1e4); return null; }
            // İç avlu / ışıklıklar: ST4 birleşiminin iç halkaları
            if (st4Bina != null)
                for (int i = 0; i < st4Bina.NumGeometries; i++)
                    if (st4Bina.GetGeometryN(i) is NtsPolygon sp)
                        foreach (LineString h in sp.Holes)
                            try { b = b.Difference(gf.CreatePolygon(h.Coordinates)); } catch { }
            return b;
        }

        // ---------------- ana akış ----------------
        /// <summary>
        /// Paftayı çizer. offX/offY: Plan (model koordinatı) → çizim ötelemesi. altlikOnce: altlık çiziminden önceki model uzayı
        /// kimlikleri (altlığın kutusu yeni nesnelerden bulunur); null ise yalnız iskele kutusu kullanılır.
        /// </summary>
        internal static bool Ciz(PlanIdDrawingManager mgr, Database db, Editor ed, CepheIskelesiProje pr, double offX, double offY, HashSet<ObjectId> tumOnce, Extents3d? ekKutu, out Extents3d paftaDis)
        {
            paftaDis = new Extents3d();
            CiPlan plan = pr.Plan;
            if (plan == null || plan.Dikmeler.Count == 0) return false;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                IskelePlanRunner.EnsureLayers(tr, db);
                mgr.CiKatmanlar(tr, db);
                var c = new Ctx { Tr = tr, Ms = ms, Db = db, Mgr = mgr };
                c.Yazi = IskelePlanRunner.EnsureYaziTextStyle(tr, db);
                c.DimPlan = IskelePlanRunner.EnsurePlanOlcuDimStyle(tr, db, c.Yazi);
                c.DimDetay = IskelePlanRunner.EnsurePlanOlcuDetayDimStyle(tr, db, c.Yazi);

                // Plan kutusu: altlık (yeni nesneler) + ek kutu (seçilen çizgiler) + iskele
                Extents3d kutu; bool kutuVar = false;
                if (tumOnce != null) kutuVar = YeniKutu(tr, ms, tumOnce, out kutu); else kutu = new Extents3d();
                if (ekKutu.HasValue) { if (kutuVar) kutu.AddExtents(ekKutu.Value); else { kutu = ekKutu.Value; kutuVar = true; } }
                double gen = plan.Ayar.GenCm;
                foreach (Coordinate d in plan.Dikmeler)
                {
                    var p = new Point3d(d.X + offX, d.Y + offY, 0);
                    var ek = new Extents3d(new Point3d(p.X - 70, p.Y - 70, 0), new Point3d(p.X + 70, p.Y + 70, 0));
                    if (kutuVar) kutu.AddExtents(ek); else { kutu = ek; kutuVar = true; }
                }

                // B-B görünüş işareti de plan kutusuna girer
                {
                    CiCephe gc = GorunusCephesi(plan);
                    GorunusPenceresi(gc, out int gs0, out int gn0, out _, out _);
                    if (gn0 > 0)
                        foreach (double gt in new[] { gc.Ist[gs0] - 60, gc.Ist[gs0 + gn0] + 60 })
                        {
                            Coordinate q = gc.Dis(gt, gen + 200.0);
                            kutu.AddPoint(new Point3d(q.X + offX, q.Y + offY, 0));
                        }
                }
                PlanCiz(c, pr, offX, offY);
                double planOrtaX = (kutu.MinPoint.X + kutu.MaxPoint.X) / 2;
                double yb = kutu.MinPoint.Y - 150.0;
                List<int> sinif = plan.BoySiniflari();
                Baslik(c, planOrtaX, kutu.MinPoint.Y - 70, (string.IsNullOrWhiteSpace(pr.KatAdi) ? "" : pr.KatAdi.ToUpper(Tr) + " ") + "İSKELE PLANI (1:50)",
                    string.Format(Tr, "İskele çevresi {0:0.0} m  •  dikme {1} aks  •  ankraj {2} aks ({5})  •  cepheden mesafe {3:0}–{4:0} cm",
                        plan.CevreM, plan.Dikmeler.Count, plan.AktifAnkrajlar(pr.Hesap.AnkrajAtlamali).Count, double.IsNaN(plan.CepheMinCm) ? plan.Ayar.MinCm : Math.Round(plan.CepheMinCm), double.IsNaN(plan.CepheMaksCm) ? plan.Ayar.MaksCm : Math.Round(plan.CepheMaksCm), pr.Hesap.AnkrajAtlamali ? "her katta, birer dikme atlamalı" : "her katta, her dikmede"));

                // Görünüş + kesit (R1)
                double zemY = yb + 250.0;
                double x1 = kutu.MaxPoint.X + 300.0;
                double gorGen = GorunusCiz(c, pr, ed, x1, zemY);
                double kesXi = x1 + gorGen + 420.0 + 210.0 + pr.KesitMesafeCm;
                KesitCiz(c, pr, ed, kesXi, zemY);
                double r1Son = kesXi + gen + 400.0;

                // Eleman detayları (R2)
                double r2Bas = r1Son + 180.0;
                double detGen = DetayCiz(c, pr, sinif, r2Bas + 130.0, yb + 170.0);
                double r2Gen = Math.Max(detGen + 160.0, SbTipDetayGen + 20.0);
                double icSag = r2Bas + r2Gen + 50.0;
                double icSol = kutu.MinPoint.X - 150.0, icAlt = yb - 50.0;

                // Pafta yüksekliği: 4500 (iç 4400); sığmazsa 500 adım
                double gerekUst = Math.Max(kutu.MaxPoint.Y + 120.0, zemY + Math.Max(pr.UstCm, (pr.UstKotM - pr.ZeminKotM) * 100.0) + 200.0);
                double ekYuk = 0;
                if (gerekUst - icAlt > SbIcUst - SbIcAlt) ekYuk = Math.Ceiling((gerekUst - icAlt - (SbIcUst - SbIcAlt)) / 500.0) * 500.0;
                double icUst = icAlt + (SbIcUst - SbIcAlt) + ekYuk;

                bool sablon = SablonYerlestir(c, pr, ed, icSol, icSag, icAlt, ekYuk);
                if (sablon)
                {
                    // Hesap özeti + metraj: sağ sütunda, notların altı ile Parametreler tablosunun üstü arası (Parametreler biçiminde)
                    double ty = icAlt - SbIcAlt, sx = icSag + 24.7, sw = 575.0;
                    double yUst = 2210.0 + ty + ekYuk;
                    yUst = HesapTablosu(c, pr, sx, yUst, sw, true) - 45.0;
                    yUst = MetrajTablosu(c, pr, sx, yUst, sw, true) - 45.0;
                    ParametreTablosu(c, pr, sx, yUst, sw);
                    TipDetayCiz(c, pr, SbTdX0 + (icSag - SbIcSag), SbTdY0 + ty + ekYuk);
                }
                else
                {
                    double tabloUst = icUst - (SbIcUst - SbTipDetayAlt) - 60.0, tx = icSag - 50.0 - SbTipDetayGen;
                    HesapTablosu(c, pr, tx, tabloUst, 560.0, false);
                    MetrajTablosu(c, pr, tx + 600.0, tabloUst, 620.0, false);
                }
                if (!sablon)
                {
                    Kutu(c, icSol, icAlt, icSag, icUst, LKesit);
                    Kutu(c, icSol - SbDisPay, icAlt - SbDisPay, icSag + SbDisPay, icUst + SbDisPay, LKesit);
                    pr.Uyarilar.Add("Pafta şablonu (ISKELE_PAFTA.dwg) DLL içinde bulunamadı; tip detaylar, notlar ve antet çizilmedi.");
                    paftaDis = new Extents3d(new Point3d(icSol - SbDisPay, icAlt - SbDisPay, 0), new Point3d(icSag + SbDisPay, icUst + SbDisPay, 0));
                }
                else
                    paftaDis = new Extents3d(new Point3d(icSol - SbDisPay, icAlt - SbDisPay, 0), new Point3d(icSag + (27409.3 - SbIcSag), icUst + SbDisPay, 0));
                tr.Commit();
            }
            return true;
        }

        // ---------------- plan ----------------
        private static void PlanCiz(Ctx c, CepheIskelesiProje pr, double ox, double oy)
        {
            CiPlan plan = pr.Plan;
            Point3d P(Coordinate k) => new Point3d(k.X + ox, k.Y + oy, 0);
            foreach (CiYatay y in plan.Yataylar) IskelePlanDrawing.DrawYatay(c.Tr, c.Ms, P(y.A), P(y.B), LYatay);
            foreach (Coordinate d in plan.Dikmeler) IskelePlanDrawing.DrawDikme(c.Tr, c.Ms, P(d), LFlans);
            foreach (var a in plan.AktifAnkrajlar(pr.Hesap.AnkrajAtlamali))
            {
                IskelePlanDrawing.DrawAnkraj(c.Tr, c.Ms, P(a.Dikme), P(a.Bina), LAnkraj, LBolt);
                AnkrajYazisi(c, P(a.Dikme), P(a.Bina), plan.Ayar.GenCm);
            }

            // Dış boyuna elemanlar: boy kodu + ölçü (dış tarafta)
            List<int> sinif = plan.BoySiniflari();
            foreach (CiYatay y in plan.Yataylar.Where(q => q.Tur == 1))
            {
                double dx = y.B.X - y.A.X, dy = y.B.Y - y.A.Y, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 30) continue;
                double nx = dy / l, ny = -dx / l; // dış taraf (halka yönünün sağı)
                double mx = (y.A.X + y.B.X) / 2 + ox, my = (y.A.Y + y.B.Y) / 2 + oy;
                double aci = Math.Atan2(dy, dx);
                if (aci > Math.PI / 2 + 1e-6 || aci <= -Math.PI / 2 + 1e-6) aci += Math.PI;
                string kod = KodProfil(plan, sinif, y.BoyCm, pr.Hesap.Set.Boyuna.Ad);
                IskelePlanDrawing.AddOuterSegmentLabel(c.Tr, c.Ms, new Point3d(mx + nx * 13, my + ny * 13, 0), aci, kod, c.Yazi, LYazi);
                OlcuHizali(c, y.A.X + ox, y.A.Y + oy, y.B.X + ox, y.B.Y + oy, nx * 34, ny * 34);
            }

            // Her cephede bir yerde: kat sınırı–iskele aralığı ve iskele genişliği ölçüsü (orta açıklığın yanındaki açıklıkta)
            foreach (CiCephe cp in plan.Cepheler.Where(q => q.Boy >= 300.0 && q.Ist.Count >= 2))
            {
                int na = cp.Ist.Count - 1, k = Math.Max(0, Math.Min(na - 1, na / 2 - 1));
                if (na >= 2 && k == (cp.Ist.Count - 1) / 2) k = Math.Max(0, k - 1);
                double t = cp.Ist[k] + (cp.Ist[k + 1] - cp.Ist[k]) * 0.5;
                Coordinate ic = cp.Ic(t), dis = cp.Dis(t, plan.Ayar.GenCm);
                Coordinate uc = new Coordinate(ic.X - cp.Nx * 150.0, ic.Y - cp.Ny * 150.0);
                Coordinate bina = null;
                try
                {
                    Geometry kes = plan.Bina.Factory.CreateLineString(new[] { ic, uc }).Intersection(plan.Bina);
                    if (kes != null && !kes.IsEmpty) bina = NetTopologySuite.Operation.Distance.DistanceOp.NearestPoints(kes, plan.Bina.Factory.CreatePoint(ic))[0];
                }
                catch { bina = null; }
                double ara = bina == null ? -1 : bina.Distance(ic);
                if (ara >= 5.0 && ara <= plan.Ayar.MaksCm + 15.0) OlcuHizali(c, bina.X + ox, bina.Y + oy, ic.X + ox, ic.Y + oy, 0, 0);
                OlcuHizali(c, ic.X + ox, ic.Y + oy, dis.X + ox, dis.Y + oy, 0, 0);
            }

            // A-A kesit işareti: en uzun dış cephenin orta açıklığı
            CiCephe cep = plan.Cepheler.Where(q => !q.Avlu && q.Ist.Count >= 2).OrderByDescending(q => q.Boy).FirstOrDefault()
                          ?? plan.Cepheler.Where(q => q.Ist.Count >= 2).OrderByDescending(q => q.Boy).FirstOrDefault();
            if (cep != null)
            {
                int m = (cep.Ist.Count - 1) / 2;
                double t = (cep.Ist[m] + cep.Ist[Math.Min(m + 1, cep.Ist.Count - 1)]) / 2;
                Coordinate ic = cep.Ic(t);
                double gen = plan.Ayar.GenCm;
                double ax = ic.X - cep.Nx * 110 + ox, ay = ic.Y - cep.Ny * 110 + oy, bx = ic.X + cep.Nx * (gen + 110) + ox, by = ic.Y + cep.Ny * (gen + 110) + oy;
                c.Mgr.CiKesitIsareti(c.Tr, c.Ms, c.Db, new Point3d(ax, ay, 0), new Point3d(bx, by, 0), new Vector2d(cep.Dx, cep.Dy), "A");
                // kesit yerindeki cephe mesafesi
                var yakin = plan.AktifAnkrajlar(pr.Hesap.AnkrajAtlamali).OrderBy(q => q.Dikme.Distance(ic)).FirstOrDefault();
                if (yakin.Dikme != null) pr.KesitMesafeCm = Math.Max(10, Math.Min(150, yakin.Dikme.Distance(yakin.Bina)));
                else pr.KesitMesafeCm = plan.Ayar.HedefCm;
                // B-B görünüş işareti: görünüşü çizilen açıklıklar boyunca, iskelenin dışında
                GorunusPenceresi(cep, out int gs, out int gn, out _, out _);
                if (gn > 0)
                {
                    const double bPay = 170.0;
                    Coordinate ba = cep.Dis(cep.Ist[gs], gen + bPay), bb = cep.Dis(cep.Ist[gs + gn], gen + bPay);
                    c.Mgr.CiKesitIsareti(c.Tr, c.Ms, c.Db, new Point3d(ba.X - cep.Dx * (gen + 40) + ox, ba.Y - cep.Dy * (gen + 40) + oy, 0), new Point3d(bb.X + cep.Dx * (gen + 40) + ox, bb.Y + cep.Dy * (gen + 40) + oy, 0), new Vector2d(-cep.Nx, -cep.Ny), "B");
                }
            }
        }

        /// <summary>"ANKRAJ" yazısı kat sınırına girmez: dikme ile bina arasındaki boşlukta (dar ise platform içinde), cepheye paralel ve ankrajın yanında.</summary>
        private static void AnkrajYazisi(Ctx c, Point3d dikme, Point3d bina, double gen)
        {
            double dx = bina.X - dikme.X, dy = bina.Y - dikme.Y, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < 1e-6) return;
            double ux = dx / d, uy = dy / d, px = -uy, py = ux;          // u: binaya doğru, p: cepheye paralel
            double derin = d >= 18.0 ? (2.5 + d) / 2.0 : -gen / 2.0;      // boşluk ortası ya da platform ortası
            const double yan = 28.0;
            var t = new Point3d(dikme.X + ux * derin + px * yan, dikme.Y + uy * derin + py * yan, 0);
            double aci = Math.Atan2(py, px);
            if (aci > Math.PI / 2 + 1e-6 || aci <= -Math.PI / 2 + 1e-6) aci += Math.PI;
            Yaz(c, t.X, t.Y, "ANKRAJ", d >= 18.0 ? Math.Min(8.0, d - 8.0) : 8.0, LYazi, 1, aci);
        }

        /// <summary>
        /// Altlığın aks çizgisi, balon, aks yazısı ve aks ölçülerini iskelenin dış ölçülerinden uzaklaştırır: her yanda
        /// iskele kutusunun en az <paramref name="pay"/> cm dışına ötelenir, aks çizgileri o yönde uzatılır.
        /// </summary>
        internal static void AksUzaklastir(Database db, HashSet<ObjectId> altlik, CiPlan plan, double ox, double oy, double pay = 110.0)
        {
            if (altlik == null || altlik.Count == 0 || plan == null || plan.Dikmeler.Count == 0) return;
            double eX0 = plan.Dikmeler.Min(q => q.X) + ox, eX1 = plan.Dikmeler.Max(q => q.X) + ox, eY0 = plan.Dikmeler.Min(q => q.Y) + oy, eY1 = plan.Dikmeler.Max(q => q.Y) + oy;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var cizgi = new List<Entity>(); var tasinan = new List<(Entity e, Extents3d x)>();
                foreach (ObjectId id in altlik)
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    string ly = e.Layer ?? "";
                    if (!ly.StartsWith("AKS ", StringComparison.OrdinalIgnoreCase)) continue;
                    if (ly.StartsWith("AKS CIZGISI", StringComparison.OrdinalIgnoreCase)) { cizgi.Add(e); continue; }
                    try { tasinan.Add((e, e.GeometricExtents)); } catch { }
                }
                // Yan: 0 sol, 1 sağ, 2 alt, 3 üst; nesne merkezinin iskele kutusunun en çok dışında kaldığı yan.
                int Yan(double x, double y)
                {
                    double[] dis = { eX0 - x, x - eX1, eY0 - y, y - eY1 };
                    int b = -1; double m = 0;
                    for (int i = 0; i < 4; i++) if (dis[i] > m) { m = dis[i]; b = i; }
                    return b;
                }
                var delta = new double[4];
                foreach (var (e, x) in tasinan)
                {
                    int s = Yan((x.MinPoint.X + x.MaxPoint.X) / 2, (x.MinPoint.Y + x.MaxPoint.Y) / 2);
                    if (s == 0) delta[0] = Math.Max(delta[0], x.MaxPoint.X - (eX0 - pay));
                    else if (s == 1) delta[1] = Math.Max(delta[1], (eX1 + pay) - x.MinPoint.X);
                    else if (s == 2) delta[2] = Math.Max(delta[2], x.MaxPoint.Y - (eY0 - pay));
                    else if (s == 3) delta[3] = Math.Max(delta[3], (eY1 + pay) - x.MinPoint.Y);
                }
                Vector3d Yon(int s) => s == 0 ? new Vector3d(-1, 0, 0) : s == 1 ? new Vector3d(1, 0, 0) : s == 2 ? new Vector3d(0, -1, 0) : new Vector3d(0, 1, 0);
                foreach (var (e, x) in tasinan)
                {
                    int s = Yan((x.MinPoint.X + x.MaxPoint.X) / 2, (x.MinPoint.Y + x.MaxPoint.Y) / 2);
                    if (s < 0 || delta[s] <= 0) continue;
                    e.UpgradeOpen(); e.TransformBy(Matrix3d.Displacement(Yon(s) * delta[s]));
                }
                Point3d Uzat(Point3d p, Point3d q)
                {
                    int s = Yan(p.X, p.Y);
                    if (s < 0 || delta[s] <= 0) return p;
                    Vector3d u = (p - q); if (u.Length < 1e-6) return p; u = u.GetNormal();
                    double bil = s < 2 ? Math.Abs(u.X) : Math.Abs(u.Y);
                    double isr = s == 0 ? -u.X : s == 1 ? u.X : s == 2 ? -u.Y : u.Y;
                    if (bil < 0.3 || isr <= 0) return p;
                    return p + u * (delta[s] / bil);
                }
                foreach (Entity e in cizgi)
                {
                    if (e is Line l) { e.UpgradeOpen(); Point3d a = l.StartPoint, b = l.EndPoint; l.StartPoint = Uzat(a, b); l.EndPoint = Uzat(b, a); }
                    else if (e is Polyline pl && pl.NumberOfVertices == 2)
                    {
                        e.UpgradeOpen(); Point3d a = pl.GetPoint3dAt(0), b = pl.GetPoint3dAt(1);
                        Point3d a2 = Uzat(a, b), b2 = Uzat(b, a);
                        pl.SetPointAt(0, new Point2d(a2.X, a2.Y)); pl.SetPointAt(1, new Point2d(b2.X, b2.Y));
                    }
                }
                tr.Commit();
            }
        }

        // ---------------- görünüş / kesit ortak ----------------
        /// <summary>Hesap adı (P48.3x3.2) → çizim etiketi (D48.3/3.2); ISKELECIZ / ISKELEKESIT yazımıyla aynı.</summary>
        internal static string ProfilEtiketi(string ad)
        {
            if (string.IsNullOrEmpty(ad)) return "";
            return ad.StartsWith("P", StringComparison.Ordinal) && ad.Length > 1 && char.IsDigit(ad[1]) ? "D" + ad.Substring(1).Replace('x', '/') : ad;
        }
        private static string KodProfil(CiPlan plan, List<int> sinif, double boyCm, string profilAd)
        {
            string kod = plan.BoyKodu((int)Math.Round(boyCm), sinif);
            string pe = "(" + ProfilEtiketi(profilAd) + ")";
            return string.IsNullOrEmpty(kod) ? pe : kod + " " + pe;
        }
        /// <summary>Görünüş ve kesitteki kat çizgileri: zemin + zemin üstündeki ST4 kat kotları + bina üst kotu (m).</summary>
        private static List<double> Kotlar(CepheIskelesiProje pr)
        {
            var l = new List<double> { pr.ZeminKotM };
            foreach (CiKatBilgi k in pr.Katlar) if (k.KotM > pr.ZeminKotM + 0.05 && k.KotM <= pr.UstKotM + 0.005) l.Add(k.KotM);
            if (pr.UstKotM > pr.ZeminKotM + 0.05) l.Add(pr.UstKotM);
            return l.Select(z => Math.Round(z, 3)).Distinct().OrderBy(z => z).ToList();
        }
        /// <summary>Şablonlardan gelen D1/D2/C1 etiketlerindeki profili seçilen kesit takımına çevirir.</summary>
        /// <summary>Eleman detaylarındaki sabit "(D48.3/3.2)" etiketini ve "48.3" çap ölçüsünü hesapta seçilen profile göre yazar.</summary>
        private static void DetayProfili(Ctx c, HashSet<ObjectId> once, string profilAd)
        {
            string pe = "(" + ProfilEtiketi(profilAd) + ")";
            string cap = pe.Substring(2, Math.Max(0, pe.IndexOf('/') - 2));   // "(D60.3/3.2)" → "60.3"
            foreach (ObjectId id in c.Ms)
            {
                if (once.Contains(id) || id.IsErased) continue;
                DBObject o = c.Tr.GetObject(id, OpenMode.ForRead);
                if (o is DBText t)
                {
                    string s = (t.TextString ?? "").Trim();
                    int i = s.IndexOf('(');
                    if (i < 1 || !s.EndsWith(")", StringComparison.Ordinal) || s.Substring(i) == pe) continue;
                    t.UpgradeOpen(); t.TextString = s.Substring(0, i) + pe;
                }
                else if (o is Autodesk.AutoCAD.DatabaseServices.Dimension dm && dm.DimensionText == "48.3" && cap.Length > 0 && cap != "48.3")
                { dm.UpgradeOpen(); dm.DimensionText = cap; }
            }
        }
        private static void ProfilYazilariniDuzelt(Ctx c, HashSet<ObjectId> once, CepheIskelesiProje pr)
        {
            string dk = "(" + ProfilEtiketi(pr.Hesap.Set.Dikme.Ad) + ")", cp = "(" + ProfilEtiketi(pr.Hesap.Set.Capraz.Ad) + ")";
            foreach (ObjectId id in c.Ms)
            {
                if (once.Contains(id) || id.IsErased) continue;
                if (!(c.Tr.GetObject(id, OpenMode.ForRead) is DBText t)) continue;
                string s = (t.TextString ?? "").Trim();
                int i = s.IndexOf('(');
                if (i < 1 || !s.EndsWith(")", StringComparison.Ordinal)) continue;
                string yeni = s[0] == 'D' ? dk : s[0] == 'C' ? cp : null;
                if (yeni == null || s.Substring(i) == yeni) continue;
                t.UpgradeOpen();
                t.TextString = s.Substring(0, i) + yeni;
            }
        }
        private static void AnkrajIsareti(Ctx c, double x, double y)
        {
            Daire(c, x, y, 4.5, LAnkraj);
            Cizgi(c, x - 3.2, y - 3.2, x + 3.2, y + 3.2, LAnkraj);
            Cizgi(c, x - 3.2, y + 3.2, x + 3.2, y - 3.2, LAnkraj);
        }
        private static string AnkrajDuzeniYazisi(CepheIskelesiProje pr) => pr.Hesap.AnkrajAtlamali
            ? "ANKRAJLAR: HER KATTA KAT SEVİYESİNİN 10 CM ALTINDA, BİRER DİKME ATLAMALI; CEPHE UÇLARINDAKİ DİKMELER HEP ANKRAJLI (" + pr.Ayar.AnkrajBoyut + ")"
            : "ANKRAJLAR: HER DİKMEDE, HER KATTA KAT SEVİYESİNİN 10 CM ALTINDA (" + pr.Ayar.AnkrajBoyut + ")";

        // ---------------- görünüş ----------------
        /// <summary>
        /// En uzun cephenin (en çok 8 açıklık) görünüşü; ISKELEKESIT çizimiyle aynı (taban, D1/D2 dikme, yatay, çapraz şablonları).
        /// (x0, zemY) = ilk dikme ekseni, zemin. Dönüş: görünüş genişliği (ilk–son dikme).
        /// </summary>
        private static double GorunusCiz(Ctx c, CepheIskelesiProje pr, Editor ed, double x0, double zemY)
        {
            CiPlan plan = pr.Plan;
            CiCephe cep = GorunusCephesi(plan);
            double gen = plan.Ayar.GenCm;
            // açıklıklar (cephe doğrultusunda) ve her dikmenin cephedeki sıra no'su (-1: köşe hücresinin dış dikmesi)
            var acik = new List<double>(); var dno = new List<int>();
            int tumAciklik = 0, gs = 0, gn = 0, gm = 0; bool ters = false, kesik = false;
            int kesitAciklik = -1;
            if (cep != null)
            {
                tumAciklik = cep.Ist.Count - 1;
                GorunusPenceresi(cep, out gs, out gn, out gm, out ters);
                kesik = gn < tumAciklik;
                bool Dikme(Coordinate q) => plan.Dikmeler.Any(dk => dk.Distance(q) < 5.0);
                // pencere cephe ucuna ulaşıyorsa köşe hücresi (genişlik kadar) de gösterilir
                bool basKose = gs == 0 && Dikme(cep.Ic(cep.Ist[0] - gen));
                bool sonKose = gs + gn == tumAciklik && Dikme(cep.Ic(cep.Ist[tumAciklik] + gen));
                if (basKose) { acik.Add(gen); dno.Add(-1); }
                for (int i = gs; i < gs + gn; i++) { acik.Add(Math.Round(cep.Ist[i + 1] - cep.Ist[i])); dno.Add(i); }
                dno.Add(gs + gn);
                if (sonKose) { acik.Add(gen); dno.Add(-1); }
                kesitAciklik = gm - gs + (basKose ? 1 : 0);
                if (ters) { acik.Reverse(); dno.Reverse(); kesitAciklik = acik.Count - 1 - kesitAciklik; }
            }
            if (acik.Count == 0) { acik.Add(plan.Ayar.AciklikCm); acik.Add(plan.Ayar.AciklikCm); dno.AddRange(new[] { 0, 1, 2 }); }
            var xs = new List<double> { 0 };
            foreach (double a in acik) xs.Add(xs[xs.Count - 1] + a);
            double X = xs[xs.Count - 1];
            int nk = pr.KatAdedi;
            double ust = pr.UstCm;
            List<int> sinif = plan.BoySiniflari();
            List<string> etiket = acik.Select(a => KodProfil(plan, sinif, a, pr.Hesap.Set.Boyuna.Ad)).ToList();

            HashSet<ObjectId> once = Idler(c.Ms);
            IskeleKesitRunner.CiGorunusCiz(c.Tr, c.Db, new Point3d(x0 - 20.0, zemY, 0), Kotlar(pr), acik, pr.ZeminKotM, etiket, ed, "B-B İSKELE GÖRÜNÜŞÜ (1:50)", nk, false);
            ProfilYazilariniDuzelt(c, once, pr);

            // ankrajlar (cephe tarafı dikmelerinde, her katta kat seviyesinin 10 cm altında); köşe hücresinin dış dikmesinde yok
            List<double> ankCm = pr.AnkrajCm;
            for (int i = 0; i < xs.Count && i < dno.Count; i++)
            {
                if (dno[i] < 0) continue;
                foreach (double za in ankCm)
                    if (CepheIskelesiHesap.AnkrajVar(dno[i], 1, nk, pr.Hesap.AnkrajAtlamali, tumAciklik)) AnkrajIsareti(c, x0 + xs[i] - 9.0, zemY + za);
            }
            // A-A kesitinin yeri (planla aynı açıklık), klasik kesit işareti
            if (kesitAciklik >= 0 && kesitAciklik + 1 < xs.Count)
            {
                double kx = x0 + (xs[kesitAciklik] + xs[kesitAciklik + 1]) / 2, ky = zemY + Math.Max(ust, (pr.UstKotM - pr.ZeminKotM) * 100.0);
                c.Mgr.CiKesitIsareti(c.Tr, c.Ms, c.Db, new Point3d(kx, ky + 110, 0), new Point3d(kx, zemY - 150, 0), new Vector2d(ters ? -1 : 1, 0), "A");
            }
            Yaz(c, x0 + X / 2, zemY - 208,
                string.Format(Tr, "{0:0.0} m'lik cephe{1}  •  kat yüksekliği {2:0.00} m  •  {3} platform katı", (cep?.Boy ?? X) / 100.0,
                    kesik ? " (A-A kesiti çevresindeki " + gn.ToString(Tr) + " açıklık; toplam " + tumAciklik.ToString(Tr) + " açıklık, devamı aynı düzende)" : "", pr.Ayar.KatYukM, nk), 10);
            return X;
        }

        /// <summary>Görünüş penceresi: en uzun cephede A-A kesit açıklığı (gm) çevresinde en çok 12 açıklık (gs'den gn adet). ters: dışarıdan bakışta cephe doğrultusu sağdan sola.</summary>
        private static void GorunusPenceresi(CiCephe cep, out int gs, out int gn, out int gm, out bool ters)
        {
            gs = 0; gn = 0; gm = 0; ters = false;
            if (cep == null || cep.Ist.Count < 2) return;
            int n = cep.Ist.Count - 1;
            gm = Math.Min((cep.Ist.Count - 1) / 2, n - 1);
            gn = Math.Min(12, n);
            gs = Math.Max(0, Math.Min(n - gn, gm - (gn - 1) / 2));
            ters = cep.Dx * -cep.Ny + cep.Dy * cep.Nx < 0;
        }
        private static CiCephe GorunusCephesi(CiPlan plan) =>
            plan.Cepheler.Where(q => !q.Avlu && q.Ist.Count >= 2).OrderByDescending(q => q.Boy).FirstOrDefault()
            ?? plan.Cepheler.Where(q => q.Ist.Count >= 2).OrderByDescending(q => q.Boy).FirstOrDefault();
        /// <summary>Görünüşte kesit yeri işareti: daire + harf, çizime doğru kısa kesit çizgisi (yon: +1 yukarı, −1 aşağı).</summary>
        private static void KesitUcu(Ctx c, double x, double y, int yon, string harf)
        {
            Daire(c, x, y, 12, LKesit);
            Yaz(c, x, y, harf, 13, LKesit);
            Cizgi(c, x, y + yon * 12, x, y + yon * 55, LKesit);
            Cizgi(c, x + 12, y, x + 30, y, LKesit);
            Cizgi(c, x + 30, y, x + 22, y + 4, LKesit); Cizgi(c, x + 30, y, x + 22, y - 4, LKesit);
        }

        // ---------------- A-A kesiti ----------------
        /// <summary>
        /// Enine kesit; iskele ISKELEKESIT çizimiyle aynı elemanlarla çizilir, bina ve ankrajlar eklenir.
        /// (xi, zemY) = cephe tarafındaki dikme ekseni, zemin.
        /// </summary>
        private static void KesitCiz(Ctx c, CepheIskelesiProje pr, Editor ed, double xi, double zemY)
        {
            int nk = pr.KatAdedi;
            double d = pr.KesitMesafeCm, gen = pr.Plan.Ayar.GenCm, ust = pr.UstCm;
            double x0 = xi - d, xd = xi + gen;
            double Lv(int k) => pr.PlatformCm(k);
            double binaUst = Math.Max(100.0, (pr.UstKotM - pr.ZeminKotM) * 100.0);
            List<int> sinif = pr.Plan.BoySiniflari();

            HashSet<ObjectId> once = Idler(c.Ms);
            IskeleKesitRunner.CiGorunusCiz(c.Tr, c.Db, new Point3d(xi - 20.0, zemY, 0), Kotlar(pr), new List<double> { gen }, pr.ZeminKotM,
                new List<string> { pr.Plan.BoyKodu((int)Math.Round(gen), sinif) }, ed, "A-A KESİTİ (1:50)", nk, true);
            ProfilYazilariniDuzelt(c, once, pr);

            // bina: cephe duvarı + döşemeler
            Cizgi(c, x0, zemY, x0, zemY + binaUst, LBina);
            Cizgi(c, x0 - 25, zemY, x0 - 25, zemY + binaUst, LBina);
            Cizgi(c, x0 - 25, zemY + binaUst, x0, zemY + binaUst, LBina);
            foreach (CiKatBilgi k in pr.Katlar)
            {
                double z = (k.KotM - pr.ZeminKotM) * 100.0;
                if (z < 20 || z > binaUst + 1) continue;
                Cizgi(c, x0 - 170, zemY + z, x0 - 25, zemY + z, LBina);
                Cizgi(c, x0 - 170, zemY + z - 15, x0 - 25, zemY + z - 15, LBina);
                Cizgi(c, x0 - 170, zemY + z - 15, x0 - 170, zemY + z, LBina);
                Yaz(c, x0 - 165, zemY + z + 9, k.Ad, 8, LYazi, 3);
            }
            // platform, tekmelik, boyuna elemanlar (kesilen borular), ankrajlar
            for (int k = 0; k < nk; k++)
            {
                double z = zemY + Lv(k);
                Kutu(c, xi + 2.4, z + 2.5, xd - 2.4, z + 7.5, LDetay);          // platform
                Kutu(c, xd - 5.4, z + 7.5, xd - 2.4, z + 22.5, LDetay);         // tekmelik
                Daire(c, xi, z, 2.4, LYatay); Daire(c, xd, z, 2.4, LYatay);             // boyuna elemanlar
                Daire(c, xd, z + 50, 2.4, LYatay); Daire(c, xd, z + 100, 2.4, LYatay);  // dış korkuluklar
                if (d > 30.0) { Daire(c, xi, z + 50, 2.4, LYatay); Daire(c, xi, z + 100, 2.4, LYatay); } // iç korkuluk (boşluk > 30 cm)
            }
            foreach (double zc in pr.AnkrajCm)
            {
                {
                    double za = zemY + zc;   // kat seviyesinin 10 cm altı
                    Boru(c, x0 + 1.5, za, xi - 2.4, za, 1.5, LAnkraj);
                    Kutu(c, x0, za - 8, x0 + 1.5, za + 8, LAnkraj);
                    Cizgi(c, x0 - 12, za, x0, za, LBolt);
                    Yaz(c, x0 - 30, za + 9, "ANKRAJ " + pr.Ayar.AnkrajBoyut, 8, LYazi, 2);
                }
            }
            // cepheden mesafe ölçüsü (ISKELEKESIT aks ölçüsü satırında)
            ObjectId aksOlcu = PlanIdDrawingManager.GetOrCreateAksOlcuDimStyle(c.Tr, c.Db, 12.0);
            var dm = new AlignedDimension(new Point3d(x0, zemY - 70, 0), new Point3d(xi, zemY - 70, 0), new Point3d((x0 + xi) / 2, zemY - 70, 0), "", aksOlcu) { Layer = "AKS OLCU (BEYKENT)" };
            PlanIdDrawingManager.ApplyOlcuDimPrecisionToEntity(dm);
            Ekle(c, dm);
            // kılavuz yazıları (ikinci platformda)
            if (nk >= 1)
            {
                double z = zemY + Lv(Math.Min(1, nk - 1)), yx = xd + 12;
                Yaz(c, yx, z + 108, "ÜST KORKULUK", 8, LYazi, 3);
                Yaz(c, yx, z + 58, "ARA KORKULUK", 8, LYazi, 3);
                Yaz(c, yx, z + 28, "TEKMELİK", 8, LYazi, 3);
                Yaz(c, yx, z - 12, "METAL PLATFORM", 8, LYazi, 3);
            }
            Yaz(c, xi + gen / 2, zemY - 208, string.Format(Tr, "Cepheden mesafe {0:0} cm  •  platform {1:0} cm  •  enine {2}", d, gen, ProfilEtiketi(pr.Hesap.Set.UstEnine.Ad)), 10);
        }

        // ---------------- eleman detayları ----------------
        private static double DetayCiz(Ctx c, CepheIskelesiProje pr, List<int> sinif, double x0, double y0)
        {
            double x = x0;
            CiKesitSeti ks = pr.Hesap.Set;
            HashSet<ObjectId> once = Idler(c.Ms);
            IskelePlanDrawing.DrawDikmeDetay(c.Tr, c.Ms, new Point3d(x, y0, 0), 1370, 5, new[] { 250.0, 500, 750, 1000, 1250 }, true, "D1", c.DimDetay, c.Yazi, LDetay, LGizli, LOlcu, LYazi);
            x += 250;
            IskelePlanDrawing.DrawDikmeDetay(c.Tr, c.Ms, new Point3d(x, y0, 0), 1250, 0, new[] { 125.0, 375, 625, 875, 1125 }, false, "D2", c.DimDetay, c.Yazi, LDetay, LGizli, LOlcu, LYazi);
            DetayProfili(c, once, ks.Dikme.Ad); once = Idler(c.Ms);
            x += 230;
            IskelePlanDrawing.DrawCaprazDetay(c.Tr, c.Ms, new Point3d(x, y0, 0), "C1", c.DimDetay, c.Yazi, LDetay, LGizli, LOlcu, LYazi);
            DetayProfili(c, once, ks.Capraz.Ad); once = Idler(c.Ms);
            x += 200;
            for (int i = 0; i < sinif.Count; i++)
            {
                IskelePlanDrawing.DrawYatayDetay(c.Tr, c.Ms, new Point3d(x, y0, 0), sinif[i], "Y" + (i + 1).ToString(CultureInfo.InvariantCulture), c.DimDetay, c.Yazi, LDetay, LGizli, LOlcu, LYazi);
                x += 160;
            }
            DetayProfili(c, once, ks.Boyuna.Ad);
            double gen = x - x0;
            CiKesitSeti s = pr.Hesap.Set;
            Baslik(c, x0 - 80 + gen / 2, y0 - 70, "İSKELE ELEMAN DETAYLARI (1:10)");
            return gen;
        }

        // ---------------- tablolar ----------------
        private static double Tablo(Ctx c, double x, double yUst, string baslik, double[] gen, IList<string[]> satirlar, bool antet = false)
        {
            if (antet) return TabloAntet(c, x, yUst, baslik, gen, satirlar);
            const double sh = 24.0;
            double w = gen.Sum(), y = yUst;
            Kutu(c, x, y - sh, x + w, y, LKesit);
            Yaz(c, x + w / 2, y - sh / 2, baslik, 12, LKesit);
            y -= sh;
            for (int i = 0; i < satirlar.Count; i++)
            {
                double xx = x;
                for (int k = 0; k < gen.Length; k++)
                {
                    string m = k < satirlar[i].Length ? satirlar[i][k] : "";
                    if (!string.IsNullOrEmpty(m)) Yaz(c, k == 0 ? xx + 6 : xx + gen[k] / 2, y - sh / 2, m, i == 0 ? 9 : 9, LYazi, k == 0 ? 3 : 1);
                    xx += gen[k];
                    if (k < gen.Length - 1) Cizgi(c, xx, y, xx, y - sh, LDetay);
                }
                y -= sh;
                Cizgi(c, x, y, x + w, y, LDetay);
            }
            Cizgi(c, x, yUst - sh, x, y, LDetay); Cizgi(c, x + w, yUst - sh, x + w, y, LDetay);
            return y;
        }

        /// <summary>Paftanın Parametreler tablosu biçiminde tablo (ANTET katmanları, satır 26,7 cm). Dönüş: alt y.</summary>
        private static double TabloAntet(Ctx c, double x, double yUst, string baslik, double[] gen, IList<string[]> satirlar)
        {
            const double sh = 26.7, bh = 30.0;
            const string LC = "ANTET CIZGI (BEYKENT)", LY = "ANTET YAZI (BEYKENT)", LB = "ANTET BASLIK 1 (BEYKENT)";
            double w = gen.Sum(), y = yUst - bh;
            Yaz(c, x + w / 2, yUst - bh / 2, baslik, 11.0, LB);
            for (int i = 0; i < satirlar.Count; i++)
            {
                double xx = x;
                for (int k = 0; k < gen.Length; k++)
                {
                    string m = k < satirlar[i].Length ? satirlar[i][k] : "";
                    if (!string.IsNullOrEmpty(m)) Yaz(c, k == 0 ? xx + 8 : xx + gen[k] / 2, y - sh / 2, m, 8.0, i == 0 ? LB : LY, k == 0 ? 3 : 1);
                    xx += gen[k];
                    if (k < gen.Length - 1) Cizgi(c, xx, y, xx, y - sh, LC);
                }
                y -= sh;
                Cizgi(c, x + 4, y, x + w - 4, y, LC);
            }
            Cizgi(c, x + 4, yUst - bh, x + w - 4, yUst - bh, LC);
            Kutu(c, x, y - 4, x + w, yUst, LC);
            return y - 4;
        }

        private static double HesapTablosu(Ctx c, CepheIskelesiProje pr, double x, double yUst, double gen, bool antet)
        {
            CiHesapSonuc h = pr.Hesap; CiKesitSeti s = h.Set;
            string O(CiElemanTuru t)
            {
                double o = 0;
                foreach (CiKontrolSatiri r in h.Burkulma.Concat(h.Cekme).Concat(h.Egilme).Concat(h.Kesme))
                {
                    bool bu = t == CiElemanTuru.Dikme ? r.Eleman.Contains("Dikme") : t == CiElemanTuru.Capraz ? r.Eleman.Contains("Çapraz") : t == CiElemanTuru.Enine ? r.Eleman.Contains("Çerçeve") : t == CiElemanTuru.Boyuna ? r.Eleman.Contains("Boyuna") : r.Eleman.Contains("Korkuluk");
                    if (!bu) continue;
                    double oran = r.Sinir > 0 ? r.Oran / r.Sinir : (r.SigEm > 0 ? r.Sig / r.SigEm : 0);
                    if (oran > o) o = oran;
                }
                return o > 0 ? o.ToString("0.00", Tr) : "—";
            }
            var st = new List<string[]>
            {
                new[] { "ELEMAN", "KESİT", "KULLANIM" },
                new[] { "Dikme", s.Dikme.Ad, O(CiElemanTuru.Dikme) },
                new[] { "Çapraz", s.Capraz.Ad, O(CiElemanTuru.Capraz) },
                new[] { "Enine (çerçeve)", s.UstEnine.Ad, O(CiElemanTuru.Enine) },
                new[] { "Boyuna", s.Boyuna.Ad, O(CiElemanTuru.Boyuna) },
                new[] { "Korkuluk", s.Korkuluk.Ad, O(CiElemanTuru.Korkuluk) },
                new[] { "Ankraj " + pr.Ayar.AnkrajBoyut, h.MaksAnkrajKn.ToString("0.00", Tr) + " kN", (h.MaksAnkrajKn / pr.Ayar.AnkrajKapasiteKn).ToString("0.00", Tr) },
                new[] { "Dikme taban yükü", h.MaksTabanKn.ToString("0.0", Tr) + " kN", "" },
                new[] { "Yük sınıfı " + pr.Ayar.YukSinifi.ToString(Tr), pr.Ayar.ServisYukKnM2.ToString("0.00", Tr) + " kN/m²", "" },
                new[] { "Sonuç (" + s.Ad + ")", h.Yeterli ? "YETERLİ" : "YETERSİZ", h.MaksOran.ToString("0.00", Tr) }
            };
            double alt = Tablo(c, x, yUst, antet ? "Hesap Özeti (TS EN 12811-1 / TS 648)" : "HESAP ÖZETİ — TS EN 12811-1 / TS 648", new[] { gen * 0.45, gen * 0.33, gen * 0.22 }, st, antet);
            Yaz(c, x + 4, alt - 12, "Kullanım = gerilme / emniyet gerilmesi (≤ 1,00). Ayrıntı: hesap raporu.", antet ? 7.0 : 8, antet ? "ANTET YAZI (BEYKENT)" : LYazi, 3);
            return alt - 20;
        }

        private static double MetrajTablosu(Ctx c, CepheIskelesiProje pr, double x, double yUst, double gen, bool antet)
        {
            var st = new List<string[]> { new[] { "ELEMAN", "KESİT", "MİKTAR" } };
            foreach (CiMetrajSatiri m in pr.Metraj().Take(24))
                st.Add(new[] { m.Eleman, m.Kesit, m.Miktar.ToString(m.Birim == "adet" ? "N0" : "N1", Tr) + " " + m.Birim });
            return Tablo(c, x, yUst, antet ? "Yaklaşık Metraj" : "YAKLAŞIK METRAJ", new[] { gen * 0.48, gen * 0.28, gen * 0.24 }, st, antet);
        }

        // ---------------- şablon (çerçeve + tip detaylar + notlar + parametreler + antet) ----------------
        private static string _sablonYol;
        private static string SablonDosyasi()
        {
            if (!string.IsNullOrEmpty(_sablonYol) && File.Exists(_sablonYol)) return _sablonYol;
            Assembly asm = typeof(CepheIskelesiCizim).Assembly;
            using (Stream s = asm.GetManifestResourceStream(SablonKaynak))
            {
                if (s == null) return null;
                string yol = Path.Combine(Path.GetTempPath(), "ST4PlanIdCiz_iskelepafta_" + asm.ManifestModule.ModuleVersionId.ToString("N") + ".dwg");
                if (!File.Exists(yol) || new FileInfo(yol).Length != s.Length)
                {
                    string tmp = yol + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.Read)) s.CopyTo(fs);
                    try { if (File.Exists(yol)) File.Delete(yol); File.Move(tmp, yol); } catch { yol = tmp; }
                }
                return _sablonYol = yol;
            }
        }

        private static bool SablonYerlestir(Ctx c, CepheIskelesiProje pr, Editor ed, double icSol, double icSag, double icAlt, double ekYuk)
        {
            // antet tablolarının katmanları (şablondaki hazır tablo alınmadığı için önceden)
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, "ANTET YAZI (BEYKENT)", 253, LineWeight.LineWeight018);
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, "ANTET CIZGI (BEYKENT)", 163, LineWeight.LineWeight018);
            KirisDuzeltRunner.EnsureLayer(c.Tr, c.Db, "ANTET BASLIK 1 (BEYKENT)", 1, LineWeight.LineWeight025);
            string yol;
            try { yol = SablonDosyasi(); } catch { yol = null; }
            if (yol == null) return false;
            try
            {
                using (var src = new Database(false, true))
                {
                    src.ReadDwgFile(yol, FileOpenMode.OpenForReadAndAllShare, true, null);
                    var ids = new ObjectIdCollection();
                    ObjectId srcMs;
                    using (Transaction ts = src.TransactionManager.StartTransaction())
                    {
                        var bt = (BlockTable)ts.GetObject(src.BlockTableId, OpenMode.ForRead);
                        srcMs = bt[BlockTableRecord.ModelSpace];
                        foreach (ObjectId id in (BlockTableRecord)ts.GetObject(srcMs, OpenMode.ForRead))
                        {
                            if (!id.IsValid || id.IsErased) continue;
                            // hazır tip detaylar alınmaz (programdan çizilir)
                            try
                            {
                                if (ts.GetObject(id, OpenMode.ForRead) is Entity se)
                                {
                                    Extents3d sx = se.GeometricExtents;
                                    double mx = (sx.MinPoint.X + sx.MaxPoint.X) / 2, my = (sx.MinPoint.Y + sx.MaxPoint.Y) / 2;
                                    if (mx > SbTdX0 - 6 && mx < SbTdX1 + 6 && my > SbTdY0 - 6 && my < SbTdY1 + 6) continue;
                                    if (mx > SbPrX0 && mx < SbPrX1 && my > SbPrY0 && my < SbPrY1) continue;   // hazır Parametreler tablosu (programdan çizilir)
                                }
                            }
                            catch { }
                            ids.Add(id);
                        }
                        ts.Commit();
                    }
                    if (ids.Count == 0) return false;
                    var map = new IdMapping();
                    c.Db.WblockCloneObjects(ids, c.Ms.ObjectId, map, DuplicateRecordCloning.Ignore, false);
                    double tx = icSag - SbIcSag, ty = icAlt - SbIcAlt;
                    double dSol = icSol - (SbIcSol + tx);
                    Matrix3d m = Matrix3d.Displacement(new Vector3d(tx, ty, 0));
                    double xBol = 20000.0 + tx, yBol = 2000.0 + ty;
                    string ustYazi = (pr.UstCm / 100.0).ToString("0.00", Tr) + " mt";
                    foreach (IdPair ip in map)
                    {
                        if (!ip.IsCloned || !ip.IsPrimary || !ip.Value.IsValid) continue;
                        if (!(c.Tr.GetObject(ip.Value, OpenMode.ForWrite) is Entity e)) continue;
                        if (e.OwnerId != c.Ms.ObjectId) continue;
                        e.TransformBy(m);
                        if (e is Polyline pl)
                        {
                            for (int i = 0; i < pl.NumberOfVertices; i++)
                            {
                                Point2d p = pl.GetPoint2dAt(i);
                                double nx = p.X + (p.X < xBol ? dSol : 0), ny = p.Y + (p.Y > yBol ? ekYuk : 0);
                                if (nx != p.X || ny != p.Y) pl.SetPointAt(i, new Point2d(nx, ny));
                            }
                        }
                        else if (e is Line ln)
                        {
                            Point3d a = ln.StartPoint, b = ln.EndPoint;
                            ln.StartPoint = new Point3d(a.X + (a.X < xBol ? dSol : 0), a.Y + (a.Y > yBol ? ekYuk : 0), 0);
                            ln.EndPoint = new Point3d(b.X + (b.X < xBol ? dSol : 0), b.Y + (b.Y > yBol ? ekYuk : 0), 0);
                        }
                        else if (ekYuk > 0)
                        {
                            double cy;
                            if (e is DBText t0) cy = t0.Position.Y;
                            else if (e is MText mt) cy = mt.Location.Y;
                            else if (e is BlockReference br) cy = br.Position.Y;
                            else { try { Extents3d x = e.GeometricExtents; cy = (x.MinPoint.Y + x.MaxPoint.Y) / 2; } catch { continue; } }
                            if (cy > yBol) e.TransformBy(Matrix3d.Displacement(new Vector3d(0, ekYuk, 0)));
                        }
                        // sağ sütundaki notlar antet yazı renginde (tablolarla aynı)
                        if (e is MText nm && string.Equals(nm.Layer, LYazi, StringComparison.OrdinalIgnoreCase) && nm.Location.X > icSag) nm.Layer = "ANTET YAZI (BEYKENT)";
                        if (e is DBText t) ParametreYaz(c, pr, t, ustYazi);
                    }
                }
                return true;
            }
            catch (System.Exception ex)
            {
                ed?.WriteMessage("\nCEPHEISKELESI: pafta şablonu yerleştirilemedi: " + ex.Message);
                return false;
            }
        }

        /// <summary>Şablondaki Parametreler tablosu değerlerini projeye göre yazar (yazı ortası korunur).</summary>
        private static void ParametreYaz(Ctx c, CepheIskelesiProje pr, DBText t, string ustYazi)
        {
            string s = (t.TextString ?? "").Trim(), yeni = null;
            CiAyar a = pr.Ayar;
            if (s == "8,20 mt") yeni = ustYazi;
            else if (s == "70 CM") yeni = pr.Plan.Ayar.GenCm.ToString("0", Tr) + " CM";
            else if (s == "200 CM / 250 CM / 300 CM") yeni = "EN ÇOK " + pr.Plan.Ayar.AciklikCm.ToString("0", Tr) + " CM";
            else if (s == "YÜK SINIFI 3 İÇİN") yeni = "YÜK SINIFI " + a.YukSinifi.ToString(Tr) + " İÇİN";
            else if (s == "2 kN/m2") yeni = a.ServisYukKnM2.ToString("0.##", Tr) + " kN/m2";
            else if (s == "0,20 kN/m2") yeni = a.ServisRuzgarKnM2.ToString("0.00", Tr) + " kN/m2";
            else if (s == "30 CM") yeni = a.AyarMiliCm.ToString("0", Tr) + " CM";
            else if (s == "10 CM - 50 CM") yeni = pr.Plan.Ayar.MinCm.ToString("0", Tr) + " CM - " + pr.Plan.Ayar.MaksCm.ToString("0", Tr) + " CM";
            if (yeni == null || yeni == s) return;
            double eskiOrta = double.NaN;
            try { Extents3d x = t.GeometricExtents; eskiOrta = (x.MinPoint.X + x.MaxPoint.X) / 2; } catch { }
            t.TextString = yeni;
            try
            {
                if (!double.IsNaN(eskiOrta))
                {
                    Extents3d x = t.GeometricExtents;
                    double kay = eskiOrta - (x.MinPoint.X + x.MaxPoint.X) / 2;
                    if (Math.Abs(kay) > 0.01) t.TransformBy(Matrix3d.Displacement(new Vector3d(kay, 0, 0)));
                }
            }
            catch { }
        }
    }
}
