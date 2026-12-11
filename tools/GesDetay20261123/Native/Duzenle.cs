// GES detay paftasını BEYKENT düzenine göre yeniden kurar (Core Console).
// Kaynak: tek "GES" blok referansı (blok içi koordinatlar). Birim cm, pafta 1/50.
// Detay ölçekleri: A detayı 1/1 (5 br/mm), P1 1/2 (2,5 br/mm), P2-P3 2/1 (10 br/mm).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class GesDuzenle
{
    const string LKesit = "KESIT (BEYKENT)", LGorOn = "GORUNUS ON (BEYKENT)", LGorOrta = "GORUNUS ORTA (BEYKENT)",
        LGorArka = "GORUNUS ARKA (BEYKENT)", LAks = "AKS CIZGISI (BEYKENT)", LYazi = "YAZI (BEYKENT)",
        LEtiket = "ETIKET CIZGISI (BEYKENT)", LIsim = "KESIT ISMI (BEYKENT)", LSinir = "KESIT SINIRI (BEYKENT)",
        LCerceve = "IC ANTET (BEYKENT)", LOlcu = "OLCU (BEYKENT)";
    const string Stil = "YAZI (BEYKENT)";
    const double HEtiket = 12, HBaslik = 22, HAlt = 13, HGorunus = 11, HNot = 11;

    Database db; Transaction tr; BlockTableRecord ms; ObjectId stilId;
    readonly List<string> log = new List<string>();
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;

    class Grup
    {
        public readonly List<Entity> E = new List<Entity>();
        public Extents3d Kutu()
        {
            var k = new Extents3d(); bool ilk = true;
            foreach (var e in E) { try { var b = e.GeometricExtents; if (ilk) { k = b; ilk = false; } else k.AddExtents(b); } catch { } }
            return k;
        }
        public void Tasi(Vector3d v) { var m = Matrix3d.Displacement(v); foreach (var e in E) e.TransformBy(m); }
    }

    [CommandMethod("GES_DUZENLE")]
    public void Calistir()
    {
        db = AcApp.DocumentManager.MdiActiveDocument.Database;
        try
        {
            using (tr = db.TransactionManager.StartTransaction())
            {
                Kur();
                tr.Commit();
            }
        }
        catch (System.Exception ex) { log.Add("HATA " + ex); }
        File.WriteAllLines(Environment.GetEnvironmentVariable("GES_TXT"), log);
    }

    // ---------- yardımcılar ----------
    void Katman(string ad, short aci, int lw, string lt = "Continuous")
    {
        var lt0 = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
        if (lt0.Has(ad)) return;
        var ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
        if (!ltt.Has(lt)) { try { db.LoadLineTypeFile(lt, "acadiso.lin"); } catch { } ltt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead); }
        var r = new LayerTableRecord { Name = ad, Color = Color.FromColorIndex(ColorMethod.ByAci, aci), LineWeight = (LineWeight)lw };
        if (ltt.Has(lt)) r.LinetypeObjectId = ltt[lt];
        lt0.UpgradeOpen(); lt0.Add(r); tr.AddNewlyCreatedDBObject(r, true);
    }

    void Hazirla(Entity e, string katman)
    {
        e.Layer = katman; e.ColorIndex = 256; e.Linetype = "ByLayer"; e.LineWeight = LineWeight.ByLayer;
    }

    T Ekle<T>(T e) where T : Entity { ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); return e; }

    DBText Yazi(Grup g, string s, double x, double y, double h, string katman = LYazi, TextHorizontalMode hm = TextHorizontalMode.TextLeft, TextVerticalMode vm = TextVerticalMode.TextBase)
    {
        var t = new DBText { TextString = s, Height = h, TextStyleId = stilId, WidthFactor = 1 };
        Hazirla(t, katman);
        if (hm == TextHorizontalMode.TextLeft && vm == TextVerticalMode.TextBase) t.Position = new Point3d(x, y, 0);
        else { t.HorizontalMode = hm; t.VerticalMode = vm; t.AlignmentPoint = new Point3d(x, y, 0); }
        Ekle(t);
        if (!(hm == TextHorizontalMode.TextLeft && vm == TextVerticalMode.TextBase)) t.AdjustAlignment(db);
        g?.E.Add(t);
        return t;
    }

    static double Gen(Entity e) { var b = e.GeometricExtents; return b.MaxPoint.X - b.MinPoint.X; }

    Polyline Cizgi(Grup g, string katman, bool kapali, params Point2d[] p)
    {
        var pl = new Polyline();
        for (int i = 0; i < p.Length; i++) pl.AddVertexAt(i, p[i], 0, 0, 0);
        pl.Closed = kapali; Hazirla(pl, katman); Ekle(pl); g?.E.Add(pl); return pl;
    }

    void Nokta(Grup g, Point2d c, double r = 2.5)
    {
        var pl = new Polyline();
        pl.AddVertexAt(0, new Point2d(c.X - r / 2, c.Y), 1, r, r);
        pl.AddVertexAt(1, new Point2d(c.X + r / 2, c.Y), 1, r, r);
        pl.Closed = true; Hazirla(pl, LEtiket); Ekle(pl); g.E.Add(pl);
    }

    ObjectId OlcuStili(string ad, double lfac, short dec = 1)
    {
        var dt = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
        if (dt.Has(ad)) return dt[ad];
        var kaynak = (DimStyleTableRecord)tr.GetObject(dt["OLCU DETAY 50-25 (BEYKENT)"], OpenMode.ForRead);
        var r = new DimStyleTableRecord();
        r.CopyFrom(kaynak);
        r.Name = ad; r.Dimlfac = lfac; r.Dimdec = dec; r.Dimzin = 8; r.Dimrnd = 0; r.Dimtxt = 12; r.Dimtxsty = stilId;
        dt.UpgradeOpen(); var id = dt.Add(r); tr.AddNewlyCreatedDBObject(r, true);
        return id;
    }

    void Olcu(Grup g, ObjectId stil, Matrix3d m, double rotDeg, Point3d a, Point3d b, Point3d dl)
    {
        var d = new RotatedDimension(rotDeg * Math.PI / 180, a.TransformBy(m), b.TransformBy(m), dl.TransformBy(m), "", stil);
        Hazirla(d, LOlcu); Ekle(d); g.E.Add(d); try { log.Add("OLCU " + d.DimensionStyleName + " = " + (d.Measurement * ((DimStyleTableRecord)tr.GetObject(stil, OpenMode.ForRead)).Dimlfac).ToString("0.##", ci)); } catch { }
    }

    // ---------- ana akış ----------
    void Kur()
    {
        ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
        var st = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
        stilId = st[Stil];

        Katman(LKesit, 151, 60); Katman(LGorOn, 150, 25); Katman(LGorOrta, 116, 20); Katman(LGorArka, 251, 18);
        Katman(LAks, 252, 20, "DASHED"); Katman(LYazi, 4, 20); Katman(LEtiket, 64, 15); Katman(LIsim, 6, 20, "DASHED");
        Katman(LSinir, 241, 20, "DASHED"); Katman(LCerceve, 151, 25); Katman(LOlcu, 14, 20);

        BlockReference br = null;
        foreach (ObjectId id in ms) { var e = tr.GetObject(id, OpenMode.ForRead) as BlockReference; if (e != null && e.Name == "GES") br = e; }
        if (br == null) { log.Add("GES bloğu yok"); return; }
        var blk = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);

        // Grup tanımları (blok koordinatı)
        double sA = 5.0 / 4.53, s1 = 2.5 / 2.125;
        var cA = new Point3d(2688.694, 3260.769, 0);
        var mA = Matrix3d.Scaling(sA, cA) * Matrix3d.Identity;
        var gA = new Grup(); var gP1 = new Grup(); var gP2 = new Grup(); var gP3 = new Grup(); var gAntet = new Grup();
        var p1Sec = new Grup(); var p1Side = new Grup(); var p1Plan = new Grup(); var p1Iso = new Grup();
        var p2Sec = new Grup(); var p2Iso = new Grup(); var p3Sec = new Grup(); var p3Iso = new Grup();
        Polyline outer = null, summary = null, view = null;
        var p1Kaynak = new List<Entity>();
        int silinen = 0;

        foreach (ObjectId id in blk)
        {
            var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
            Extents3d k; try { k = e.GeometricExtents; } catch { silinen++; continue; }
            double x0 = k.MinPoint.X, y0 = k.MinPoint.Y, x1 = k.MaxPoint.X, y1 = k.MaxPoint.Y;
            string L = e.Layer; short c = e.Color.ColorIndex;
            bool In(double a, double b, double cc, double d) => x0 >= a && y0 >= b && x1 <= cc && y1 <= d;

            // pafta/antet
            if (L.StartsWith("SheetView") || L.StartsWith("SHEETSUMMARY") || L == "TEXT-175" || (e is BlockReference && x0 > 3400))
            {
                var kopya = (Entity)e.Clone();
                if (kopya is Polyline pl && pl.Closed && pl.NumberOfVertices == 4 && y1 > 4000)
                {
                    if (L == "SheetViewOut") outer = pl; else if (L == "SheetView") view = pl; else summary = pl;
                }
                Ekle(kopya); gAntet.E.Add(kopya); continue;
            }
            if (e is DBText || e is MText) { silinen++; continue; }
            if (L == "OLCU" || L == "Defpoints" || L == "TARAMA" || L == "GENEL YAZI" || L == "MASALIYAPI CERCEVE" || L == "MASALI YAPI İŞARET" || c == 136) { silinen++; continue; }

            // A detayı
            if (In(2075, 2645, 3305, 3875))
            {
                string hedef = L == "MASALIYAPI PROFİL" ? LGorOn : L == "ON" ? LGorOrta : L == "LEVHA" ? LGorArka
                    : e.Linetype == "CENTER" ? LAks : LKesit;
                Kopyala(e, mA, hedef, gA); continue;
            }
            // P1
            if (In(150, 2300, 1950, 4020))
            {
                if (x1 < 330 || y1 < 2560) { silinen++; continue; } // eski patlatılmış ölçüler
                string hedef = c == 255 ? LGorArka : null;
                if (In(330, 2560, 530, 2800))
                {
                    if (c == 2 && (e is Polyline || e is Arc || e is Line)) p1Kaynak.Add(e);
                    Kopyala(e, Matrix3d.Scaling(s1, new Point3d(365.1, 2584.8, 0)), hedef ?? LKesit, p1Sec);
                }
                else if (In(640, 2560, 1830, 2800)) Kopyala(e, Matrix3d.Scaling(s1, new Point3d(655.6, 2584.8, 0)), hedef ?? LGorOn, p1Side);
                else if (In(330, 2800, 530, 4020))
                    Kopyala(e, Matrix3d.Scaling(s1, new Point3d(365.1, 2845.7, 0)) * Matrix3d.Rotation(-Math.PI / 2, Vector3d.ZAxis, new Point3d(365.1, 2845.7, 0)), hedef ?? LGorOn, p1Plan);
                else if (In(530, 2800, 1950, 3500)) silinen++; // eski tel kafes perspektif; gizli çizgisiz yeniden üretilir
                else { log.Add("P1 atanmadı " + e.GetType().Name + " " + L + " " + x0.ToString("0", ci) + "," + y0.ToString("0", ci)); silinen++; }
                continue;
            }
            if (In(440, 1700, 910, 2100)) { Kopyala(e, Matrix3d.Identity, LKesit, p3Sec); continue; }
            if (In(920, 1700, 1600, 2270)) { Kopyala(e, Matrix3d.Identity, LGorOn, p3Iso); continue; }
            if (In(1890, 1630, 2560, 2275)) { Kopyala(e, Matrix3d.Identity, LGorOn, p2Iso); continue; }
            if (In(2560, 1700, 2940, 2160)) { Kopyala(e, Matrix3d.Identity, LKesit, p2Sec); continue; }
            log.Add("ATANMADI " + e.GetType().Name + " " + L + " c" + c + " [" + x0.ToString("0", ci) + "," + y0.ToString("0", ci) + " " + x1.ToString("0", ci) + "," + y1.ToString("0", ci) + "]");
            silinen++;
        }
        log.Add("silinen/atlanan=" + silinen + " A=" + gA.E.Count + " P1=" + (p1Sec.E.Count + p1Side.E.Count + p1Plan.E.Count + p1Iso.E.Count) + " P2=" + (p2Sec.E.Count + p2Iso.E.Count) + " P3=" + (p3Sec.E.Count + p3Iso.E.Count) + " antet=" + gAntet.E.Count);

        // P1 perspektif: kesit döngüleri 540 mm uzatılır, görünmeyen çizgiler gizlenir
        var loops = GizliCizgi.Donguler(p1Kaynak, new Point2d(365.1, 2584.8), 2.125, log);
        const double isoK = 1.45;
        foreach (var (a, b) in GizliCizgi.Uret(loops, 540, 135, 30))
        {
            var ln = new Line(new Point3d(a.X * isoK, a.Y * isoK, 0), new Point3d(b.X * isoK, b.Y * isoK, 0));
            Hazirla(ln, LGorOn); Ekle(ln); p1Iso.E.Add(ln);
        }
        log.Add("P1 perspektif cizgi=" + p1Iso.E.Count);

        br.UpgradeOpen(); br.Erase();

        AKur(gA, mA, cA, sA);
        P1Kur(gP1, p1Sec, p1Side, p1Plan, p1Iso, s1);
        P2P3Kur(gP3, p3Sec, p3Iso, true);
        P2P3Kur(gP2, p2Sec, p2Iso, false);
        Yerlesim(gA, gP1, gP3, gP2, gAntet, outer, summary, view);
        db.Insunits = UnitsValue.Centimeters;
    }

    void Kopyala(Entity e, Matrix3d m, string katman, Grup g)
    {
        var k = (Entity)e.Clone();
        k.TransformBy(m);
        Hazirla(k, katman);
        Ekle(k); g.E.Add(k);
    }

    // ---------- A detayı ----------
    void AKur(Grup g, Matrix3d m, Point3d c, double s)
    {
        var daire = new Circle(c, Vector3d.ZAxis, 608.634 * s); Hazirla(daire, LSinir); daire.LinetypeScale = 1; Ekle(daire); g.E.Add(daire);
        Point2d P(double x, double y) { var p = new Point3d(x, y, 0).TransformBy(m); return new Point2d(p.X, p.Y); }

        Etiket(g, P(2679.887, 3631.47), P(2603.837, 3663.765), -1, "M8x40 ALYAN BAŞLI CİVATA", "5.6 KALİTE");
        Etiket(g, P(2639.955, 3520.584), P(2618.34, 3447.754), -1, "P2 KENAR PANEL TUTUCU", "(AL 6063-T66)");
        Etiket(g, P(2434.53, 3345.684), P(2412.915, 3272.854), -1, "P1 ALÜMİNYUM AŞIK", "(AL 6063-T66)");
        Etiket(g, P(2475.737, 3005.016), P(2446.152, 3125.648), -1, "MEVCUT SANDVİÇ PANEL", null);
        Etiket(g, P(2722.36, 3270.399), P(2826.663, 3304.663), 1, "M6x50 SAÇ VİDASI", "SU YALITIMLI");
        // çift oklu etiket
        var e1 = P(2601.428, 3023.896); var e2 = P(2803.04, 3023.896);
        Nokta(g, P(2622.503, 3184.995)); Nokta(g, P(2771.199, 3191.461));
        Cizgi(g, LEtiket, false, P(2622.503, 3184.995), e1); Cizgi(g, LEtiket, false, P(2771.199, 3191.461), e2);
        Cizgi(g, LEtiket, false, e1, e2);
        double cx = (e1.X + e2.X) / 2;
        Yazi(g, "M6,3x20 CİVATA", cx, e1.Y + 4, HEtiket, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextBottom);
        Yazi(g, "5.6 KALİTE", cx, e1.Y - 4, HEtiket, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        var pv = new Point3d(2786.16, 3626.279, 0).TransformBy(m);
        Yazi(g, "PV PANEL", pv.X, pv.Y, HEtiket);

        double r = 608.634 * s;
        Baslik(g, c.X, c.Y - r - 40, "A DETAYI", "ÖLÇEK: 1/1", "PANEL - AŞIK - ÇATI BAĞLANTISI");
    }

    void Etiket(Grup g, Point2d t, Point2d e, int yon, string s1, string s2)
    {
        const double gap = 6;
        var a = Yazi(g, s1, 0, 0, HEtiket);
        DBText b = s2 != null ? Yazi(g, s2, 0, 0, HEtiket) : null;
        double w = Math.Max(Gen(a), b != null ? Gen(b) : 0) + 2 * gap;
        double xUc = e.X + yon * w;
        double xBas = yon < 0 ? xUc + gap : e.X + gap;
        a.Position = new Point3d(xBas, e.Y + 4, 0);
        if (b != null) b.Position = new Point3d(xBas, e.Y - 4 - HEtiket, 0);
        Cizgi(g, LEtiket, false, t, e, new Point2d(xUc, e.Y));
        Nokta(g, t);
    }

    void Baslik(Grup g, double cx, double yUst, string baslik, string olcek, string alt)
    {
        Yazi(g, baslik, cx, yUst, HBaslik, LIsim, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        double y = yUst - HBaslik - 10;
        Yazi(g, olcek, cx, y, HAlt, LIsim, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        if (alt != null) Yazi(g, alt, cx, y - HAlt - 8, HAlt, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
    }

    // ---------- P1 ----------
    void P1Kur(Grup g, Grup sec, Grup side, Grup plan, Grup iso, double s)
    {
        // kesit: sol-alt (0,0); yan görünüş sağında; üst görünüş yan görünüşün üstünde; perspektif en üstte
        Hizala(sec, 0, 0);
        var ks = sec.Kutu(); double secW = ks.MaxPoint.X - ks.MinPoint.X, secH = ks.MaxPoint.Y - ks.MinPoint.Y;
        double sideX = secW + 170;
        Hizala(side, sideX, 0);
        var kd = side.Kutu(); double sideW = kd.MaxPoint.X - kd.MinPoint.X;
        Hizala(plan, sideX, secH + 190);
        var kp = plan.Kutu(); double planH = kp.MaxPoint.Y - kp.MinPoint.Y;
        var ki = iso.Kutu();
        Hizala(iso, sideX + sideW - (ki.MaxPoint.X - ki.MinPoint.X), kp.MaxPoint.Y + 130);
        foreach (var x in new[] { sec, side, plan, iso }) g.E.AddRange(x.E);

        var st = OlcuStili("OLCU DETAY 50-2 (BEYKENT)", 0.4, 0);
        var I = Matrix3d.Identity;
        Olcu(g, st, I, 90, new Point3d(0, 0, 0), new Point3d(0, secH, 0), new Point3d(-55, 0, 0));
        Olcu(g, st, I, 0, new Point3d(0, 0, 0), new Point3d(secW, 0, 0), new Point3d(0, -55, 0));
        Olcu(g, st, I, 0, new Point3d(sideX, 0, 0), new Point3d(sideX + sideW, 0, 0), new Point3d(0, -55, 0));
        Olcu(g, st, I, 0, new Point3d(sideX, kp.MinPoint.Y, 0), new Point3d(sideX + sideW, kp.MinPoint.Y, 0), new Point3d(0, kp.MinPoint.Y - 55, 0));

        Yazi(g, "KESİT", secW / 2, -100, HGorunus, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        Yazi(g, "YAN GÖRÜNÜŞ", sideX + sideW / 2, -100, HGorunus, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        Yazi(g, "ÜST GÖRÜNÜŞ", sideX + sideW / 2, kp.MaxPoint.Y + 12, HGorunus, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextBottom);
        var ki2 = iso.Kutu();
        Yazi(g, "PERSPEKTİF (ÖLÇEKSİZ)", (ki2.MinPoint.X + ki2.MaxPoint.X) / 2, ki2.MinPoint.Y - 25, HGorunus, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);

        Baslik(g, (sideX + sideW) / 2, -150, "(P1) ALÜMİNYUM AŞIK PROFİLİ", "ÖLÇEK: 1/2  (ÖLÇÜLER mm)", "MALZEME: ALÜMİNYUM 6063-T66");
    }

    static void Hizala(Grup g, double x, double y)
    {
        var k = g.Kutu(); g.Tasi(new Vector3d(x - k.MinPoint.X, y - k.MinPoint.Y, 0));
    }

    // ---------- P2 / P3 (2/1, geometri ölçeği korunur) ----------
    void P2P3Kur(Grup g, Grup sec, Grup iso, bool orta)
    {
        // kaynak 10 br/mm (2/1) -> 5/1 = 25 br/mm; perspektif ölçeksiz 1.5 kat
        var k0 = sec.Kutu();
        var mS = Matrix3d.Scaling(2.5, new Point3d((k0.MinPoint.X + k0.MaxPoint.X) / 2, (k0.MinPoint.Y + k0.MaxPoint.Y) / 2, 0));
        foreach (var e in sec.E) e.TransformBy(mS);
        var ki0 = iso.Kutu();
        var mI = Matrix3d.Scaling(1.5, ki0.MinPoint);
        foreach (var e in iso.E) e.TransformBy(mI);
        var ks = sec.Kutu(); var kiso = iso.Kutu();
        double secW = ks.MaxPoint.X - ks.MinPoint.X, isoW = kiso.MaxPoint.X - kiso.MinPoint.X;
        double secCy = (ks.MinPoint.Y + ks.MaxPoint.Y) / 2, isoCy = (kiso.MinPoint.Y + kiso.MaxPoint.Y) / 2;
        // yan yana: P3 kesit solda, P2 perspektif solda; araya 300
        Vector3d vS, vI;
        if (orta) { vS = new Vector3d(-ks.MinPoint.X, -secCy, 0); vI = new Vector3d(secW + 300 - kiso.MinPoint.X, -isoCy, 0); }
        else { vI = new Vector3d(-kiso.MinPoint.X, -isoCy, 0); vS = new Vector3d(isoW + 300 - ks.MinPoint.X, -secCy, 0); }
        var tS = Matrix3d.Displacement(vS) * mS;
        foreach (var e in sec.E) e.TransformBy(Matrix3d.Displacement(vS));
        foreach (var e in iso.E) e.TransformBy(Matrix3d.Displacement(vI));
        g.E.AddRange(sec.E); g.E.AddRange(iso.E);
        ks = sec.Kutu(); kiso = iso.Kutu();

        var st = OlcuStili("OLCU DETAY 50-5-1 (BEYKENT)", 0.04);
        var I = Matrix3d.Identity;
        Point3d T(double x, double y) => new Point3d(x, y, 0).TransformBy(tS);
        double ust = ks.MaxPoint.Y, alt = ks.MinPoint.Y, sag = ks.MaxPoint.X;
        if (orta)
        {
            Olcu(g, st, I, 0, T(455.142, 1990), T(835.142, 1990), new Point3d(0, ust + 150, 0));
            Olcu(g, st, I, 0, T(575.142, 1990), T(715.142, 1990), new Point3d(0, ust + 75, 0));
            Olcu(g, st, I, 0, T(545.142, 1815.618), T(745.142, 1815.618), new Point3d(0, alt - 75, 0));
            Olcu(g, st, I, 90, T(745.142, 1815.618), T(835.142, 1995.619), new Point3d(sag + 80, 0, 0));
            var a = T(545.142, 1928.361); var b = T(575.142, 1928.361);
            Olcu(g, st, I, 0, a, b, a);
        }
        else
        {
            Olcu(g, st, I, 90, T(2840, 2149.47), T(2590.962, 1719.469), new Point3d(sag + 80, 0, 0));
            var a = T(2696.959, 1894.47); var b = T(2696.959, 1924.47);
            Olcu(g, st, I, 90, a, b, a);
        }
        double yAlt = Math.Min(alt - (orta ? 130 : 40), kiso.MinPoint.Y - 30);
        Yazi(g, "KESİT", (ks.MinPoint.X + ks.MaxPoint.X) / 2, yAlt, HGorunus, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        Yazi(g, "PERSPEKTİF (ÖLÇEKSİZ)", (kiso.MinPoint.X + kiso.MaxPoint.X) / 2, yAlt, HGorunus, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        var k = g.Kutu();
        Baslik(g, (k.MinPoint.X + k.MaxPoint.X) / 2, k.MinPoint.Y - 45, orta ? "(P3) ORTA PANEL TUTUCU" : "(P2) KENAR PANEL TUTUCU",
            "ÖLÇEK: 5/1  (ÖLÇÜLER mm)", "AĞIRLIK: 0.075 kg/m");
    }

    // ---------- yerleşim ----------
    void Yerlesim(Grup gA, Grup gP1, Grup gP3, Grup gP2, Grup gAntet, Polyline outer, Polyline summary, Polyline view)
    {
        const double X0 = 100, X1 = 3446.878, M = 30, Pad = 35, Ust = 140;
        Extents3d kA = gA.Kutu(), kP1 = gP1.Kutu(), kP3 = gP3.Kutu(), kP2 = gP2.Kutu();
        double W(Extents3d k) => k.MaxPoint.X - k.MinPoint.X; double Hh(Extents3d k) => k.MaxPoint.Y - k.MinPoint.Y;
        // satır 1: A | P1, satır 2: P3, satır 3: P2 (pafta yüksekliği 4500; yetmezse 500'lük adımla büyür)
        double s1 = Math.Max(Hh(kA), Hh(kP1)) + 2 * Pad, s2 = Hh(kP3) + 2 * Pad, s3 = Hh(kP2) + 2 * Pad;
        double gerekli = 50 + Ust + s1 + M + s2 + M + s3 + M + 50;
        double H = Math.Max(4500, Math.Ceiling(gerekli / 500.0) * 500);
        double ek = (H - gerekli) / 3; s1 += ek; s2 += ek; s3 += ek;
        log.Add(string.Format(ci, "A {0:0}x{1:0} P1 {2:0}x{3:0} P3 {4:0}x{5:0} P2 {6:0}x{7:0} gerekli={8:0} H={9:0}", W(kA), Hh(kA), W(kP1), Hh(kP1), W(kP3), Hh(kP3), W(kP2), Hh(kP2), gerekli, H));

        // pafta yüksekliği
        void Ust_(Polyline p, double y) { if (p == null) return; for (int i = 0; i < 4; i++) { var v = p.GetPoint2dAt(i); if (v.Y > 4000) p.SetPointAt(i, new Point2d(v.X, y)); } }
        Ust_(outer, H); Ust_(summary, H - 25); Ust_(view, H - 50);

        double tam = X1 - X0 - 2 * M, genis = X1 - X0 - 3 * M;
        double wA = W(kA) + 2 * Pad, wP1 = genis - wA;
        double y1Alt = H - 50 - Ust - s1;
        Kutu(gA, X0 + M, y1Alt, wA, s1);
        Kutu(gP1, X0 + 2 * M + wA, y1Alt, wP1, s1);
        double y2Alt = y1Alt - M - s2;
        Kutu(gP3, X0 + M, y2Alt, tam, s2);
        double y3Alt = y2Alt - M - s3;
        Kutu(gP2, X0 + M, y3Alt, tam, s3);
        // üst açıklama
        double cx = (X0 + X1) / 2;
        Yazi(null, "MİMARİ PROJEDE VERİLEN NOTA İSTİNADEN ÇATIYA YENİLENEBİLİR ENERJİ SİSTEMİ (GES) YAPILMASI DURUMUNDA", cx, H - 50 - 45, 20, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        Yazi(null, "PANEL BİRLEŞİMLERİ BU PAFTADA VERİLEN DETAYLARA GÖRE YAPILACAKTIR.", cx, H - 50 - 80, 20, LYazi, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);

        // notlar (sağ sütun, antetin üstü)
        double nx0 = 3471.878, nx1 = 4046.878, nUst = H - 50;
        Yazi(null, "GENEL NOTLAR", (nx0 + nx1) / 2, nUst - 15, 18, LIsim, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        var mt = new MText
        {
            Location = new Point3d(nx0 + 20, nUst - 65, 0), Width = nx1 - nx0 - 40, TextHeight = HNot, TextStyleId = stilId,
            Attachment = AttachmentPoint.TopLeft, LineSpacingFactor = 1.25,
            Contents = string.Join("\\P", new[]
            {
                "1. Ölçüler aksi belirtilmedikçe mm'dir. Perspektif görünüşler ölçeksizdir.",
                "2. Aşık ve panel tutucu profilleri alüminyum 6063-T66, civatalar 5.6 kalitedir.",
                "\\P3. TBDY 2018 Bölüm 10.2.3'e göre:",
                "(e) Panellerin kaplamaları yapılırken birleşim vidalarının kaplamanın içine gömülmesine izin verilmeyecek ve vidaların profil/sac içine en az 3 vida adımı ilerlemesi sağlanacaktır. Uygulamada vida önce kaplamaya, sonra sac malzemeye girecektir (Şekil 10.8).",
                "\\P4. Vidalar uygulandığı yüzeyde havşa yapmayan cinsten olacaktır.",
                "\\P5. Mevcut çatı kaplaması ve taşıyıcı sistemde eskiyen, çürüyen veya özelliğini kaybeden elemanlar varsa yenisiyle değiştirilecek ya da güçlendirilecektir.",
                "\\P6. Binalarda Enerji Performansı Yönetmeliği Madde 23:",
                "Toplam yapı inşaat alanı 2000 m²'den fazla olduğundan, enerji ihtiyacının en az %10'u oranında yenilenebilir enerji kullanımına sahip olması ile ilgili gerekli projeler mekanik veya elektrik projelerinde gösterilecektir."
            })
        };
        Hazirla(mt, LYazi); Ekle(mt);
        var kmt = mt.GeometricExtents;
        Cizgi(null, LCerceve, true, new Point2d(nx0, kmt.MinPoint.Y - 30), new Point2d(nx1, kmt.MinPoint.Y - 30), new Point2d(nx1, H - 50), new Point2d(nx0, H - 50));
        Cizgi(null, LCerceve, false, new Point2d(nx0, nUst - 50), new Point2d(nx1, nUst - 50));

        // antet ölçek alanı
        Yazi(null, "BELİRTİLDİ", (3759.378 + 3837.503) / 2, 58, 9, "SHEETSUMMARY-10", TextHorizontalMode.TextCenter, TextVerticalMode.TextBase);
    }

    void Kutu(Grup g, double x, double y, double w, double h)
    {
        var k = g.Kutu();
        double cx = (k.MinPoint.X + k.MaxPoint.X) / 2, cy = (k.MinPoint.Y + k.MaxPoint.Y) / 2;
        g.Tasi(new Vector3d(x + w / 2 - cx, y + h / 2 - cy, 0));
        Cizgi(null, LCerceve, true, new Point2d(x, y), new Point2d(x + w, y), new Point2d(x + w, y + h), new Point2d(x, y + h));
    }
}
