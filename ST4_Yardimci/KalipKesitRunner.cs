using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Union;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using K = ST4Yardimci.KalipKesitAnaliz;

namespace ST4Yardimci
{
    /// <summary>
    /// KALIPKESIT: kalıp planı üzerinde verilen hat (iki nokta veya seçilen çizgi) boyunca kesilen kolon, perde, kiriş,
    /// döşeme ve boşlukları çizimden okur; Plan ID kalıp planı A-A kesiti görünümünde (ANSI33 tarama, KESİT ÇİZGİSİ,
    /// KESİT SINIRI, kiriş/kolon/perde isimleri, yükseklik ölçüleri, kot takımı, başlık) kullanıcının gösterdiği yere çizer.
    /// Planda hattın iki ucuna kesit balonu ve kesik kesit çizgisi konur.
    /// </summary>
    internal static class KalipKesitRunner
    {
        private const string LyKiris = "KIRIS (BEYKENT)";
        private const string LyKolon = "KOLON (BEYKENT)";
        private const string LyPerde = "PERDE (BEYKENT)";
        private const string LyBosluk = "KALIP BOSLUK (BEYKENT)";
        private const string LyMerdiven = "MERDIVEN (BEYKENT)";
        private const string LyKatSiniri = "KAT SINIRI (BEYKENT)";
        private const string LyKirisIsmi = "KIRIS ISMI (BEYKENT)";
        private const string LyKolonIsmi = "KOLON ISMI (BEYKENT)";
        private const string LyPerdeIsmi = "PERDE ISMI (BEYKENT)";
        private const string LyDosemeIsmi = "DOSEME ISMI (BEYKENT)";
        private const string LyKotYazi = "KOT YAZI (BEYKENT)";
        private const string LyKotCizgisi = "KOT CIZGISI (BEYKENT)";
        private const string LyTarama = "TARAMA (BEYKENT)";
        private const string LyKesit = "KESIT (BEYKENT)";
        private const string LyKesitCizgisi = "KESIT CIZGISI (BEYKENT)";
        private const string LyKesitIsmi = "KESIT ISMI (BEYKENT)";
        private const string LyKesitSiniri = "KESIT SINIRI (BEYKENT)";
        private const string LyOlcu = "OLCU (BEYKENT)";

        // Plan ID PlanIdDrawingManager.Sections.cs ile aynı ölçüler (1:50; 1:100'de ×1,5).
        private const double SiniriKotTasmasiCm = 50.0;
        private const double SiniriDosemeAltTasmasiCm = 100.0;
        private const double SiniriDosemeUstTasmasiCm = 50.0;
        private const double SiniriBoyunaTasmasiCm = 100.0;
        private const double OlcuOfsetCm = 20.0;
        private const double OlcuKaydirCm = 16.0;
        private const double OlcuCiftAralikCm = 20.0;
        private const double OlcuKesisimMinCm = 5.0;
        private const double KotDatumBosluguCm = 22.0;
        private const double KotKalipSolaCm = 82.0;
        private const double KotUcgenYukCm = 12.0;
        private const double KotUcgenYariEnCm = 12.0;
        private const double KotUzantiKesiteCm = 20.0;
        private const double KotUzantiSagCm = 26.0;
        private const double KotYaziCm = 10.0;
        private const double KotSikisikCm = 13.0;
        private const double KotSikisikKaydirCm = 30.0;
        private const short KotKamaRengi = 250;
        private const double BalonYaricapCm = 20.0;

        public static void Run()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;
            Matrix3d ucs = ed.CurrentUserCoordinateSystem;

            // 1) Kesit hattı
            var po = new PromptPointOptions("\nKesit hattının ilk noktası veya [Nesne]: ", "Nesne");
            PromptPointResult pr = ed.GetPoint(po);
            Point3d a, b;
            ObjectId hatId = ObjectId.Null;
            if (pr.Status == PromptStatus.Keyword)
            {
                var peo = new PromptEntityOptions("\nKesit hattını seçin (çizgi / çoklu çizgi): ");
                peo.SetRejectMessage("\nYalnız çizgi veya çoklu çizgi.");
                peo.AddAllowedClass(typeof(Line), false);
                peo.AddAllowedClass(typeof(Polyline), false);
                PromptEntityResult per = ed.GetEntity(peo);
                if (per.Status != PromptStatus.OK) return;
                using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                {
                    var c = (Curve)tr.GetObject(per.ObjectId, OpenMode.ForRead);
                    a = c.StartPoint; b = c.EndPoint;
                    tr.Commit();
                }
                hatId = per.ObjectId;
            }
            else
            {
                if (pr.Status != PromptStatus.OK) return;
                var po2 = new PromptPointOptions("\nKesit hattının ikinci noktası: ") { UseBasePoint = true, BasePoint = pr.Value };
                PromptPointResult pr2 = ed.GetPoint(po2);
                if (pr2.Status != PromptStatus.OK) return;
                a = pr.Value.TransformBy(ucs);
                b = pr2.Value.TransformBy(ucs);
            }
            a = new Point3d(a.X, a.Y, 0);
            b = new Point3d(b.X, b.Y, 0);
            if (a.DistanceTo(b) < 10)
            {
                ed.WriteMessage("\nKALIPKESIT: kesit hattı çok kısa.");
                return;
            }

            // 2) Planı oku
            var g = new K.Girdi();
            var kullanilanAdlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int olcek;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                olcek = Oku(tr, db, g, kullanilanAdlar);
                tr.Commit();
            }
            if (g.Kiris.Count + g.Kolon.Count + g.Perde.Count == 0)
            {
                ed.WriteMessage("\nKALIPKESIT: çizimde KIRIS / KOLON / PERDE (BEYKENT) katmanında kalıp planı bulunamadı.");
                return;
            }
            var pa = new K.Nokta(a.X, a.Y);
            var pb = new K.Nokta(b.X, b.Y);
            K.Sonuc sonuc = K.Hesapla(g, pa, pb, 0);
            if (!sonuc.KatKotuBulundu)
            {
                var pd = new PromptDoubleOptions("\nKot yazısı bulunamadı. Döşeme üst kotu (m)") { AllowNone = true, DefaultValue = 0, UseDefaultValue = true };
                PromptDoubleResult pdr = ed.GetDouble(pd);
                if (pdr.Status != PromptStatus.OK && pdr.Status != PromptStatus.None) return;
                double kot = pdr.Status == PromptStatus.OK ? pdr.Value : 0;
                sonuc = K.Hesapla(g, pa, pb, kot * 100.0);
            }
            if (!sonuc.Dilimler.Any(d => d.Tur == K.Tur.Kiris || d.Tur == K.Tur.Doseme || d.Tur == K.Tur.Kolon || d.Tur == K.Tur.Perde))
            {
                ed.WriteMessage("\nKALIPKESIT: hat hiçbir kiriş, döşeme, kolon veya perdeyi kesmiyor.");
                return;
            }

            // 3) Kesit adı
            string varsayilanAd = SonrakiAd(kullanilanAdlar);
            var ps = new PromptStringOptions("\nKesit adı") { AllowSpaces = false, DefaultValue = varsayilanAd, UseDefaultValue = true };
            PromptResult psr = ed.GetString(ps);
            if (psr.Status != PromptStatus.OK && psr.Status != PromptStatus.None) return;
            string ad = string.IsNullOrWhiteSpace(psr.StringResult) ? varsayilanAd : psr.StringResult.Trim().ToUpperInvariant();

            // 4) Yer
            ed.WriteMessage(string.Format(CultureInfo.InvariantCulture,
                "\nKesit boyu {0:0} cm; {1} kiriş, {2} döşeme, {3} kolon, {4} perde kesildi.",
                sonuc.Uzunluk, sonuc.Dilimler.Count(d => d.Tur == K.Tur.Kiris), sonuc.Dilimler.Count(d => d.Tur == K.Tur.Doseme),
                sonuc.Dilimler.Count(d => d.Tur == K.Tur.Kolon), sonuc.Dilimler.Count(d => d.Tur == K.Tur.Perde)));
            var pyer = new PromptPointOptions("\nKesitin yeri (hattın başlangıç ucu, döşeme üst kotu hizası): ");
            PromptPointResult pyr = ed.GetPoint(pyer);
            if (pyr.Status != PromptStatus.OK) return;
            Point3d yer = pyr.Value.TransformBy(ucs);

            // 5) Çiz
            using (doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var btr = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                Ciz(tr, db, btr, sonuc, ad, yer.X, yer.Y, olcek);
                PlanaIsle(tr, db, btr, a, b, ad, olcek);
                if (!hatId.IsNull)
                {
                    try { ((Entity)tr.GetObject(hatId, OpenMode.ForWrite)).Erase(); } catch { /* kilitli katman: hat kalır */ }
                }
                tr.Commit();
            }
            ed.WriteMessage("\nKALIPKESIT: " + ad + "-" + ad + " kesiti çizildi (döşeme üst kotu "
                + KotMetni(sonuc.KatKotuCm) + (sonuc.KatKotuBulundu ? "" : ", elle girildi") + ").");
            foreach (string u in sonuc.Uyarilar) ed.WriteMessage("\n  Uyarı: " + u);
        }

        // ------------------------------------------------------------------ okuma

        /// <summary>Model alanındaki kalıp planı katmanlarını okur; dönen değer kesit ölçeği (50/100).</summary>
        internal static int Oku(Transaction tr, Database db, K.Girdi g, HashSet<string> kullanilanAdlar)
        {
            var btr = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            int yuz = 0, elli = 0;
            foreach (ObjectId id in btr)
            {
                string cls = id.ObjectClass.DxfName;
                if (cls != "LINE" && cls != "LWPOLYLINE" && cls != "TEXT" && cls != "MTEXT" && cls != "CIRCLE") continue;
                var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (e == null) continue;
                string ly = e.Layer.ToUpperInvariant();
                switch (e)
                {
                    case Line ln when ly == LyKiris:
                        g.Kiris.Add(new K.Parca(ln.StartPoint.X, ln.StartPoint.Y, ln.EndPoint.X, ln.EndPoint.Y));
                        break;
                    case Polyline pl:
                        {
                            if (ly == LyKiris)
                            {
                                var p = Noktalar(pl);
                                int n = pl.Closed ? p.Count : p.Count - 1;
                                for (int i = 0; i < n; i++)
                                    g.Kiris.Add(new K.Parca(p[i].X, p[i].Y, p[(i + 1) % p.Count].X, p[(i + 1) % p.Count].Y));
                            }
                            else if (ly == LyKolon) g.Kolon.Add(Noktalar(pl));
                            else if (ly == LyPerde) g.Perde.Add(Noktalar(pl));
                            else if (ly == LyBosluk) g.Bosluk.Add(Noktalar(pl));
                            else if (ly == LyMerdiven) g.Merdiven.Add(Noktalar(pl));
                            else if (ly == LyKatSiniri) g.KatSiniri.Add(Noktalar(pl));
                            break;
                        }
                    case Circle ci when ly == LyKolon:
                        {
                            var p = new List<K.Nokta>();
                            for (int i = 0; i < 32; i++)
                            {
                                double t = 2 * Math.PI * i / 32;
                                p.Add(new K.Nokta(ci.Center.X + ci.Radius * Math.Cos(t), ci.Center.Y + ci.Radius * Math.Sin(t)));
                            }
                            g.Kolon.Add(p);
                            break;
                        }
                    case DBText t:
                        {
                            if (ly == LyKesitIsmi)
                            {
                                string s = t.TextString ?? "";
                                if (s.Contains("1:100")) yuz++;
                                else if (s.Contains("1:50")) elli++;
                                string ss = s.Trim();
                                if (ss.Length > 0 && ss.Length <= 2 && ss.All(char.IsLetterOrDigit)) kullanilanAdlar.Add(ss);
                                break;
                            }
                            var y = YaziOku(t);
                            if (ly == LyKirisIsmi) g.KirisIsmi.Add(y);
                            else if (ly == LyKolonIsmi) g.KolonIsmi.Add(y);
                            else if (ly == LyPerdeIsmi) g.PerdeIsmi.Add(y);
                            else if (ly == LyDosemeIsmi) g.DosemeIsmi.Add(y);
                            else if (ly == LyKotYazi) g.KotYazi.Add(y);
                            break;
                        }
                    case MText mt:
                        {
                            List<K.Yazi> hedef = ly == LyKirisIsmi ? g.KirisIsmi : ly == LyKolonIsmi ? g.KolonIsmi
                                : ly == LyPerdeIsmi ? g.PerdeIsmi : ly == LyDosemeIsmi ? g.DosemeIsmi : null;
                            if (hedef == null) break;
                            string s = mt.Text ?? "";
                            var y = new K.Yazi { Metin = s.Replace("\r", " ").Replace("\n", " "), X = mt.Location.X, Y = mt.Location.Y, Rot = mt.Rotation, H = mt.TextHeight };
                            Merkez(mt, y);
                            hedef.Add(y);
                            break;
                        }
                }
            }
            return yuz > elli ? 100 : 50;
        }

        private static K.Yazi YaziOku(DBText t)
        {
            bool sol = t.HorizontalMode == TextHorizontalMode.TextLeft && t.VerticalMode == TextVerticalMode.TextBase;
            Point3d p = sol ? t.Position : t.AlignmentPoint;
            var y = new K.Yazi { Metin = t.TextString, X = p.X, Y = p.Y, Rot = t.Rotation, H = t.Height };
            Merkez(t, y);
            return y;
        }

        private static void Merkez(Entity e, K.Yazi y)
        {
            y.Cx = y.X; y.Cy = y.Y;
            try
            {
                Extents3d ex = e.GeometricExtents;
                y.Cx = (ex.MinPoint.X + ex.MaxPoint.X) * 0.5;
                y.Cy = (ex.MinPoint.Y + ex.MaxPoint.Y) * 0.5;
            }
            catch { /* boş yazı */ }
        }

        /// <summary>Çoklu çizgi köşeleri; yay parçaları 8 parçaya bölünür.</summary>
        private static List<K.Nokta> Noktalar(Polyline pl)
        {
            var p = new List<K.Nokta>();
            int n = pl.NumberOfVertices;
            for (int i = 0; i < n; i++)
            {
                Point2d v = pl.GetPoint2dAt(i);
                p.Add(new K.Nokta(v.X, v.Y));
                double bulge = pl.GetBulgeAt(i);
                if (Math.Abs(bulge) < 1e-9 || (!pl.Closed && i == n - 1)) continue;
                try
                {
                    CircularArc2d arc = pl.GetArcSegment2dAt(i);
                    bool cw = arc.IsClockWise;
                    Point2d sp = pl.GetPoint2dAt(i), ep = pl.GetPoint2dAt((i + 1) % n);
                    double a0 = Math.Atan2(sp.Y - arc.Center.Y, sp.X - arc.Center.X);
                    double a1 = Math.Atan2(ep.Y - arc.Center.Y, ep.X - arc.Center.X);
                    double sweep = a1 - a0;
                    if (cw) { while (sweep > 0) sweep -= 2 * Math.PI; }
                    else { while (sweep < 0) sweep += 2 * Math.PI; }
                    for (int k = 1; k < 8; k++)
                    {
                        double t = a0 + sweep * k / 8;
                        p.Add(new K.Nokta(arc.Center.X + arc.Radius * Math.Cos(t), arc.Center.Y + arc.Radius * Math.Sin(t)));
                    }
                }
                catch { /* düz kabul */ }
            }
            return p;
        }

        private static string SonrakiAd(HashSet<string> kullanilan)
        {
            for (char c = 'A'; c <= 'Z'; c++)
                if (!kullanilan.Contains(c.ToString())) return c.ToString();
            return "K";
        }

        // ------------------------------------------------------------------ çizim

        internal static void Ciz(Transaction tr, Database db, BlockTableRecord btr, K.Sonuc sonuc, string ad, double ox, double oy, int olcek)
        {
            double km = olcek == 100 ? 1.5 : 1.0;
            var dil = sonuc.Dilimler;
            double kat = sonuc.KatKotuCm;
            double X(double aa) => ox + aa;
            double Y(double z) => oy + (z - kat);

            KatmanlariHazirla(tr, db);
            ObjectId yaziStil = BaDimensionStyles.EnsureYazi(tr, db);
            ObjectId olcuStil = BaDimensionStyles.Ensure(tr, db, olcek == 100 ? BeykentOrtak.OlcuStilAdlari.Plan100 : BeykentOrtak.OlcuStilAdlari.Plan50);

            // KESİT SINIRI kutusu (Plan ID TryGetKesitSiniriBounds)
            double minA = dil.Min(d => d.A0), maxA = dil.Max(d => d.A1);
            double aLo = Math.Max(0, minA - SiniriBoyunaTasmasiCm), aHi = Math.Min(sonuc.Uzunluk, maxA + SiniriBoyunaTasmasiCm);
            var kirisler = dil.Where(d => d.Tur == K.Tur.Kiris).ToList();
            var dosemeler = dil.Where(d => d.Tur == K.Tur.Doseme).ToList();
            double zLo, zHi;
            if (kirisler.Count > 0) { zLo = kirisler.Min(d => d.Z0) - SiniriKotTasmasiCm; zHi = kirisler.Max(d => d.Z1) + SiniriKotTasmasiCm; }
            else if (dosemeler.Count > 0) { zLo = dosemeler.Min(d => d.Z0) - SiniriDosemeAltTasmasiCm; zHi = dosemeler.Max(d => d.Z1) + SiniriDosemeUstTasmasiCm; }
            else { zLo = kat - 150; zHi = kat + 50; }

            // Gövde: dilim dikdörtgenleri birleşimi, kutuyla kırpılmış
            var gf = new GeometryFactory(new PrecisionModel(100.0));
            var rects = new List<Geometry>();
            foreach (var d in dil)
            {
                double x0 = X(d.A0), x1 = X(d.A1);
                if (x1 - x0 < 6.0) { double m = (x0 + x1) * 0.5; x0 = m - 4.0; x1 = m + 4.0; }
                double y0 = Y(Math.Max(d.Z0, zLo)), y1 = Y(Math.Min(d.Z1, zHi));
                if (y1 - y0 < 3.0) y1 = y0 + 3.0;
                rects.Add(gf.CreatePolygon(new[] { new Coordinate(x0, y0), new Coordinate(x1, y0), new Coordinate(x1, y1), new Coordinate(x0, y1), new Coordinate(x0, y0) }));
            }
            Geometry govde;
            try { govde = rects.Count == 1 ? rects[0] : CascadedPolygonUnion.Union(rects); }
            catch { govde = gf.BuildGeometry(rects); }
            double bxl = X(aLo), bxr = X(aHi), byb = Y(zLo), byt = Y(zHi);

            var poligonlar = new List<Polygon>();
            for (int i = 0; i < govde.NumGeometries; i++)
                if (govde.GetGeometryN(i) is Polygon pg && !pg.IsEmpty) poligonlar.Add(pg);
            foreach (var pg in poligonlar) Tarama(tr, btr, pg);
            foreach (var pg in poligonlar)
            {
                HalkaCiz(tr, btr, pg.ExteriorRing.Coordinates, bxl, bxr, byb, byt);
                for (int h = 0; h < pg.NumInteriorRings; h++)
                    HalkaCiz(tr, btr, pg.GetInteriorRingN(h).Coordinates, bxl, bxr, byb, byt);
            }

            // Eleman isimleri
            double yaziH = 12.0 * km;
            double enAlt = byb;
            foreach (var d in kirisler.Where(k => !string.IsNullOrEmpty(k.Etiket)))
            {
                double yy = Y(d.Z0) - 5.0 * km;
                Yazi(tr, btr, yaziStil, LyKirisIsmi, d.Etiket, X((d.A0 + d.A1) * 0.5), yy, yaziH, 0, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
                enAlt = Math.Min(enAlt, yy - yaziH);
            }
            double yTaban = byb - 12.0 * km;
            var satirSonu = new List<double>();
            foreach (var grp in dil.Where(d => (d.Tur == K.Tur.Kolon || d.Tur == K.Tur.Perde) && !string.IsNullOrEmpty(d.Etiket))
                         .GroupBy(d => d.Etiket).OrderBy(gr => gr.Min(d => d.A0)))
            {
                string ly = grp.First().Tur == K.Tur.Kolon ? LyKolonIsmi : LyPerdeIsmi;
                double xm = X(grp.Average(d => (d.A0 + d.A1) * 0.5));
                double w = grp.Key.Length * yaziH * 0.62;
                int satir = 0;
                while (satir < satirSonu.Count && satirSonu[satir] > xm - w * 0.5 - 6 * km) satir++;
                if (satir == satirSonu.Count) satirSonu.Add(0);
                satirSonu[satir] = xm + w * 0.5;
                double yy = yTaban - satir * (yaziH + 3.0 * km);
                Yazi(tr, btr, yaziStil, ly, grp.Key, xm, yy, yaziH, 0, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
                enAlt = Math.Min(enAlt, yy - yaziH);
            }

            // Yükseklik ölçüleri (Plan ID A-A kalıp kuralı)
            var kaydir = new Dictionary<long, int>();
            int Sira(double key)
            {
                long k = (long)Math.Round(key * 0.05);
                int n = kaydir.TryGetValue(k, out int v) ? v + 1 : 0;
                kaydir[k] = n;
                return n;
            }
            double aaOff = OlcuOfsetCm * km, stag = OlcuKaydirCm * km, cift = OlcuCiftAralikCm * km;
            double kirisEnSag = kirisler.Count == 0 ? double.NegativeInfinity : kirisler.Max(d => d.A1);
            foreach (var s in kirisler)
            {
                bool olcuSol = s.A1 >= kirisEnSag - 1e-3;
                double xW = olcuSol ? X(s.A0) : X(s.A1);
                int st = Sira(olcuSol ? s.A0 - 1e7 : s.A1);
                double dimIc = olcuSol ? xW - aaOff - st * stag : xW + aaOff + st * stag;
                double dimDis = olcuSol ? -cift : cift;
                double yBot = Y(s.Z0), yTop = Y(s.Z1);
                // Bitişik döşeme (kirişle aynı üst kot): kalınlık + kalan + toplam
                K.Dilim bd = dosemeler.Where(d => (Math.Abs(d.A1 - s.A0) < 1.0 || Math.Abs(d.A0 - s.A1) < 1.0))
                    .OrderByDescending(d => d.Z1 - d.Z0).FirstOrDefault();
                bool yigin = false;
                if (bd != null)
                {
                    double d1 = Math.Min(bd.Z1 - bd.Z0, s.Z1 - Math.Max(s.Z0, bd.Z0));
                    if (Math.Abs(bd.Z1 - s.Z1) < 1.0 && d1 >= OlcuKesisimMinCm - 1e-6 && s.Z1 - d1 - s.Z0 >= OlcuKesisimMinCm - 1e-6)
                    {
                        double ySp = Y(s.Z1 - d1);
                        Olcu(tr, db, btr, olcuStil, xW, yTop, xW, ySp, dimIc, (yTop + ySp) * 0.5);
                        Olcu(tr, db, btr, olcuStil, xW, ySp, xW, yBot, dimIc, (ySp + yBot) * 0.5);
                        Olcu(tr, db, btr, olcuStil, xW, yTop, xW, yBot, dimIc + dimDis, (yTop + yBot) * 0.5);
                        yigin = true;
                    }
                }
                if (!yigin)
                    Olcu(tr, db, btr, olcuStil, xW, yBot, xW, yTop, dimIc, (yBot + yTop) * 0.5);
            }
            foreach (var s in dosemeler)
            {
                if (s.A1 - s.A0 < 30.0) continue;
                double am = (s.A0 + s.A1) * 0.5;
                int st = Sira(am);
                double xm = X(am);
                Olcu(tr, db, btr, olcuStil, xm, Y(s.Z0), xm, Y(s.Z1), xm + aaOff + st * stag, (Y(s.Z0) + Y(s.Z1)) * 0.5);
            }

            // Kotlar: kiriş, döşeme, perde üstleri (Plan ID CollectKesitKotElevationZs)
            var ham = dil.Where(d => d.Tur == K.Tur.Kiris || d.Tur == K.Tur.Doseme || d.Tur == K.Tur.Perde).Select(d => d.Z1).OrderBy(z => z).ToList();
            var zs = new List<double>();
            foreach (double z in ham) if (zs.Count == 0 || z - zs[zs.Count - 1] > 1.5) zs.Add(z);
            double xDatum = X(maxA + SiniriBoyunaTasmasiCm) + KotDatumBosluguCm * km - KotKalipSolaCm;
            for (int i = 0; i < zs.Count; i++)
            {
                double ekstra = i + 1 < zs.Count && zs[i + 1] - zs[i] < KotSikisikCm * km ? KotSikisikKaydirCm * km : 0;
                double ax = xDatum + ekstra, ay = Y(zs[i]);
                KotSembolu(tr, btr, ax, ay, km);
                Yazi(tr, btr, yaziStil, LyKotYazi, KotMetni(zs[i]), ax + KotUcgenYariEnCm * km, ay + KotUcgenYukCm * km,
                    KotYaziCm * km, 0, TextHorizontalMode.TextLeft, TextVerticalMode.TextBottom);
            }

            // Başlık
            double baslikH = olcek == 100 ? 30.0 : 20.0;
            Yazi(tr, btr, yaziStil, LyKesitIsmi, ad + "-" + ad + " KESİTİ (1:" + olcek + ")", (bxl + bxr) * 0.5, enAlt - 40.0 * km,
                baslikH, 0, TextHorizontalMode.TextCenter, TextVerticalMode.TextTop);
        }

        /// <summary>Planda hattın iki ucuna Plan ID kesit balonu (daire + harf + ok) ve aradaki kesik KESİT çizgisi.</summary>
        internal static void PlanaIsle(Transaction tr, Database db, BlockTableRecord btr, Point3d a, Point3d b, string ad, int olcek)
        {
            double km = olcek == 100 ? 1.5 : 1.0;
            double R = BalonYaricapCm * km;
            Vector3d v = b - a;
            if (v.Length < 2 * R + 1) return;
            var u = new Vector2d(v.X, v.Y).GetNormal();
            var n = new Vector2d(-u.Y, u.X); // bakış yönü: hattın soluna (kesit soldan sağa okunur)
            var lt = (LinetypeTable)tr.GetObject(db.LinetypeTableId, OpenMode.ForRead);
            ObjectId dash = lt.Has("DASHED") ? lt["DASHED"] : ObjectId.Null;
            var pl = new Polyline(2);
            pl.SetDatabaseDefaults(db);
            pl.AddVertexAt(0, new Point2d(a.X + u.X * R, a.Y + u.Y * R), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(b.X - u.X * R, b.Y - u.Y * R), 0, 0, 0);
            pl.Layer = LyKesit;
            if (!dash.IsNull) pl.LinetypeId = dash;
            Ekle(tr, btr, pl);
            ObjectId yaziStil = BaDimensionStyles.EnsureYazi(tr, db);
            Balon(tr, btr, yaziStil, a, u, n, false, ad, R, olcek == 100 ? 30.0 : 20.0);
            Balon(tr, btr, yaziStil, b, u, n, true, ad, R, olcek == 100 ? 30.0 : 20.0);
        }

        private static void Balon(Transaction tr, BlockTableRecord btr, ObjectId yaziStil, Point3d c, Vector2d t, Vector2d n, bool ayna, string ad, double R, double yaziH)
        {
            double w = R * Math.Sqrt(2.0);
            double sx = ayna ? -1.0 : 1.0;
            Point3d W(double lx, double ly) => new Point3d(c.X + t.X * lx * sx + n.X * ly, c.Y + t.Y * lx * sx + n.Y * ly, 0);
            Ekle(tr, btr, new Circle(c, Vector3d.ZAxis, R) { Layer = LyKesit, LineWeight = LineWeight.LineWeight060 });
            Yazi(tr, btr, yaziStil, LyKesitIsmi, ad, c.X, c.Y, ad.Length > 1 ? yaziH * 0.7 : yaziH, 0, TextHorizontalMode.TextCenter, TextVerticalMode.TextVerticalMid);
            var p0 = W(R, 0); var p1 = W(w, 0); var apex = W(0, w); var p3 = W(-w, 0); var p4 = W(-R, 0);
            foreach (var (s, e) in new[] { (p0, p1), (p1, apex), (apex, p3), (p3, p4) })
                foreach (var (q0, q1) in DaireDisi(s, e, c, R))
                {
                    var pl = new Polyline(2);
                    pl.AddVertexAt(0, new Point2d(q0.X, q0.Y), 0, 0, 0);
                    pl.AddVertexAt(1, new Point2d(q1.X, q1.Y), 0, 0, 0);
                    pl.Layer = LyKesit;
                    pl.LineWeight = LineWeight.LineWeight060;
                    Ekle(tr, btr, pl);
                }
        }

        /// <summary>p–q parçasının daire dışında kalan kısımları (Plan ID KesitOutlineOutsideCircle).</summary>
        private static List<(Point3d, Point3d)> DaireDisi(Point3d pA, Point3d pB, Point3d o, double R)
        {
            var res = new List<(Point3d, Point3d)>();
            double dx = pB.X - pA.X, dy = pB.Y - pA.Y, fx = pA.X - o.X, fy = pA.Y - o.Y;
            double A = dx * dx + dy * dy;
            if (A < 1e-12) return res;
            double B = 2 * (fx * dx + fy * dy), C = fx * fx + fy * fy - R * R;
            double fbx = pB.X - o.X, fby = pB.Y - o.Y;
            bool outA = fx * fx + fy * fy >= R * R - 0.01, outB = fbx * fbx + fby * fby >= R * R - 0.01;
            double disc = B * B - 4 * A * C;
            if (disc < 1e-8) { if (outA && outB) res.Add((pA, pB)); return res; }
            double sd = Math.Sqrt(disc);
            double t1 = Math.Max(0, Math.Min(1, (-B - sd) / (2 * A))), t2 = Math.Max(0, Math.Min(1, (-B + sd) / (2 * A)));
            if (t2 - t1 < 1e-4) { if (outA && outB) res.Add((pA, pB)); return res; }
            if (t1 > 1e-3) res.Add((pA, new Point3d(pA.X + t1 * dx, pA.Y + t1 * dy, 0)));
            if (t2 < 1 - 1e-3) res.Add((new Point3d(pA.X + t2 * dx, pA.Y + t2 * dy, 0), pB));
            return res;
        }

        private static void KatmanlariHazirla(Transaction tr, Database db)
        {
            BeykentKatmanYukle.Ensure(tr, db, LyTarama, 8, LineWeight.LineWeight015);
            BeykentKatmanYukle.Ensure(tr, db, LyKesitCizgisi, 3, LineWeight.LineWeight050);
            BeykentKatmanYukle.Ensure(tr, db, LyKesitSiniri, 241, LineWeight.LineWeight020, true);
            BeykentKatmanYukle.Ensure(tr, db, LyKesit, 151, LineWeight.LineWeight060);
            BeykentKatmanYukle.Ensure(tr, db, LyKesitIsmi, 6, LineWeight.LineWeight020, true);
            BeykentKatmanYukle.Ensure(tr, db, LyKirisIsmi, 30, LineWeight.LineWeight020);
            BeykentKatmanYukle.Ensure(tr, db, LyKolonIsmi, 3, LineWeight.LineWeight020);
            BeykentKatmanYukle.Ensure(tr, db, LyPerdeIsmi, 1, LineWeight.LineWeight020);
            BeykentKatmanYukle.Ensure(tr, db, LyOlcu, 3, LineWeight.LineWeight030);
            BeykentKatmanYukle.Ensure(tr, db, LyKotYazi, 7, LineWeight.LineWeight020);
            BeykentKatmanYukle.Ensure(tr, db, LyKotCizgisi, 7, LineWeight.LineWeight020);
        }

        private static void Tarama(Transaction tr, BlockTableRecord btr, Polygon pg)
        {
            Hatch h = null;
            try
            {
                h = new Hatch();
                h.SetDatabaseDefaults(btr.Database);
                h.Layer = LyTarama;
                btr.AppendEntity(h);
                tr.AddNewlyCreatedDBObject(h, true);
                h.SetHatchPattern(HatchPatternType.PreDefined, "ANSI33");
                h.PatternAngle = 0;
                h.PatternScale = 1.0;
                h.Associative = false;
                h.AppendLoop(HatchLoopTypes.External, Halka(pg.ExteriorRing.Coordinates), Bulgeler(pg.ExteriorRing.NumPoints));
                for (int i = 0; i < pg.NumInteriorRings; i++)
                    h.AppendLoop(HatchLoopTypes.Default, Halka(pg.GetInteriorRingN(i).Coordinates), Bulgeler(pg.GetInteriorRingN(i).NumPoints));
                try { h.EvaluateHatch(true); } catch { try { h.EvaluateHatch(false); } catch { } }
            }
            catch
            {
                try { h?.Erase(); } catch { }
            }
        }

        private static Point2dCollection Halka(Coordinate[] cs)
        {
            var p = new Point2dCollection();
            foreach (var c in cs) p.Add(new Point2d(c.X, c.Y));
            return p;
        }

        private static DoubleCollection Bulgeler(int n)
        {
            var d = new DoubleCollection();
            for (int i = 0; i < n; i++) d.Add(0);
            return d;
        }

        /// <summary>Halkayı çizer: KESİT SINIRI kutusu kenarına oturan parçalar KESIT SINIRI (kesik), diğerleri KESIT CIZGISI.</summary>
        private static void HalkaCiz(Transaction tr, BlockTableRecord btr, Coordinate[] cs, double xl, double xr, double yb, double yt)
        {
            var pts = cs.ToList();
            if (pts.Count > 1 && pts[0].Equals2D(pts[pts.Count - 1])) pts.RemoveAt(pts.Count - 1);
            int n = pts.Count;
            if (n < 2) return;
            const double tol = 0.45;
            bool Sinir(Coordinate p, Coordinate q)
            {
                if (Math.Abs(p.Y - q.Y) < tol && (Math.Abs(p.Y - yb) < tol || Math.Abs(p.Y - yt) < tol)) return true;
                if (Math.Abs(p.X - q.X) < tol && (Math.Abs(p.X - xl) < tol || Math.Abs(p.X - xr) < tol)) return true;
                return false;
            }
            var tur = new bool[n];
            for (int i = 0; i < n; i++) tur[i] = Sinir(pts[i], pts[(i + 1) % n]);
            int bas = 0;
            bool hepsiAyni = tur.All(x => x == tur[0]);
            if (!hepsiAyni) { while (tur[bas] == tur[(bas - 1 + n) % n]) bas = (bas + 1) % n; }
            if (hepsiAyni)
            {
                var pl = new Polyline(n);
                for (int i = 0; i < n; i++) pl.AddVertexAt(i, new Point2d(pts[i].X, pts[i].Y), 0, 0, 0);
                pl.Closed = true;
                pl.Layer = tur[0] ? LyKesitSiniri : LyKesitCizgisi;
                Ekle(tr, btr, pl);
                return;
            }
            int k = 0;
            while (k < n)
            {
                int i0 = (bas + k) % n;
                bool t0 = tur[i0];
                var zincir = new List<Coordinate> { pts[i0] };
                while (k < n && tur[(bas + k) % n] == t0)
                {
                    zincir.Add(pts[(bas + k + 1) % n]);
                    k++;
                }
                var pl = new Polyline(zincir.Count);
                for (int i = 0; i < zincir.Count; i++) pl.AddVertexAt(i, new Point2d(zincir[i].X, zincir[i].Y), 0, 0, 0);
                pl.Layer = t0 ? LyKesitSiniri : LyKesitCizgisi;
                Ekle(tr, btr, pl);
            }
        }

        /// <summary>Plan ID DrawKesitKotClassicSymbol (A-A, dönüşsüz).</summary>
        private static void KotSembolu(Transaction tr, BlockTableRecord btr, double ax, double ay, double km)
        {
            double h = KotUcgenYukCm * km, w = KotUcgenYariEnCm * km, eSec = KotUzantiKesiteCm * km, eR = KotUzantiSagCm * km;
            Cizgi(tr, btr, LyKotCizgisi, ax - eSec, ay, ax, ay);
            var kama = new Polyline(3);
            kama.AddVertexAt(0, new Point2d(ax, ay), 0, 0, 0);
            kama.AddVertexAt(1, new Point2d(ax - w, ay + h), 0, 0, 0);
            kama.AddVertexAt(2, new Point2d(ax, ay + h), 0, 0, 0);
            kama.Closed = true;
            kama.Layer = LyKotCizgisi;
            Ekle(tr, btr, kama);
            try
            {
                var hc = new Hatch();
                hc.SetDatabaseDefaults(btr.Database);
                hc.Layer = LyKotCizgisi;
                hc.Color = Color.FromColorIndex(ColorMethod.ByAci, KotKamaRengi);
                btr.AppendEntity(hc);
                tr.AddNewlyCreatedDBObject(hc, true);
                hc.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                hc.Associative = false;
                hc.AppendLoop(HatchLoopTypes.Outermost, new ObjectIdCollection { kama.ObjectId });
                try { hc.EvaluateHatch(true); } catch { }
            }
            catch { /* kama taramasız kalır */ }
            Cizgi(tr, btr, LyKotCizgisi, ax - w, ay + h, ax + w, ay + h);
            Cizgi(tr, btr, LyKotCizgisi, ax, ay, ax + w, ay + h);
            Cizgi(tr, btr, LyKotCizgisi, ax + w, ay + h, ax, ay + h);
            Cizgi(tr, btr, LyKotCizgisi, ax + w, ay + h, ax + w + eR, ay + h);
        }

        internal static string KotMetni(double zCm)
        {
            double m = Math.Round(zCm / 100.0, 2, MidpointRounding.AwayFromZero);
            if (Math.Abs(m) < 0.005) return "±0.00";
            return m.ToString("+0.00;-0.00", CultureInfo.InvariantCulture);
        }

        private static void Olcu(Transaction tr, Database db, BlockTableRecord btr, ObjectId stil, double x1, double y1, double x2, double y2, double xd, double yd)
        {
            var dim = new AlignedDimension();
            dim.SetDatabaseDefaults(db);
            dim.XLine1Point = new Point3d(x1, y1, 0);
            dim.XLine2Point = new Point3d(x2, y2, 0);
            dim.DimLinePoint = new Point3d(xd, yd, 0);
            dim.DimensionText = "";
            if (!stil.IsNull) dim.DimensionStyle = stil;
            dim.Layer = LyOlcu;
            BaDimensionStyles.Apply(tr, db, dim, stil);
            Ekle(tr, btr, dim);
        }

        private static void Yazi(Transaction tr, BlockTableRecord btr, ObjectId stil, string ly, string metin, double x, double y, double h, double rot,
            TextHorizontalMode hm, TextVerticalMode vm)
        {
            var t = new DBText();
            t.SetDatabaseDefaults(btr.Database);
            t.Layer = ly;
            t.TextStyleId = stil;
            t.Height = h;
            t.TextString = metin ?? "";
            t.Rotation = rot;
            t.HorizontalMode = hm;
            t.VerticalMode = vm;
            t.Position = new Point3d(x, y, 0);
            t.AlignmentPoint = new Point3d(x, y, 0);
            Ekle(tr, btr, t);
            try { t.AdjustAlignment(btr.Database); } catch { }
        }

        private static void Cizgi(Transaction tr, BlockTableRecord btr, string ly, double x1, double y1, double x2, double y2)
        {
            var l = new Line(new Point3d(x1, y1, 0), new Point3d(x2, y2, 0));
            l.SetDatabaseDefaults(btr.Database);
            l.Layer = ly;
            Ekle(tr, btr, l);
        }

        private static void Ekle(Transaction tr, BlockTableRecord btr, Entity e)
        {
            btr.AppendEntity(e);
            tr.AddNewlyCreatedDBObject(e, true);
        }
    }
}
