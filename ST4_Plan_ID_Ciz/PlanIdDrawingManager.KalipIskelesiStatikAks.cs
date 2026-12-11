using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// Kalıp iskelesi: aksları çizilmiş statik proje DWG'sinden alma.
    /// Her kat için DWG'de "… KAT KALIP PLANI" antet başlıklı pafta bulunur; o paftadaki ilk plan kopyasının
    /// aks çizgileri, balonları, adları ve aks ölçüleri olduğu gibi kopyalanır (sonradan yapılan aks düzenlemeleri korunur).
    /// Konum: DWG'deki düz aksların ST4 akslarıyla en çok örtüştüğü kaydırma.
    /// </summary>
    public sealed partial class PlanIdDrawingManager
    {
        private const string KiSaAksCizgi = "AKS CIZGISI (BEYKENT)";
        private const string KiSaAksBalon = "AKS BALONU (BEYKENT)";
        private const string KiSaAksYazi = "AKS YAZISI (BEYKENT)";
        private const string KiSaAksOlcu = "AKS OLCU (BEYKENT)";

        /// <summary>Son plan kopyasına statik DWG'den kopyalanan aks nesnelerinin dünya sınırı (yoksa null).</summary>
        private Extents3d? _kiSaKutu;

        internal sealed class KiStatikAks : IDisposable
        {
            public Database Db;
            public string Yol;
            public readonly List<(string norm, double x, double y)> Basliklar = new List<(string, double, double)>();
            public readonly List<(double x, double y)> Ayiricilar = new List<(double, double)>();
            public readonly List<(ObjectId id, Point2d a, Point2d b)> Cizgiler = new List<(ObjectId, Point2d, Point2d)>();
            public readonly List<(ObjectId id, Point2d c, double r)> Balonlar = new List<(ObjectId, Point2d, double)>();
            public readonly List<(ObjectId id, Point2d p)> Yazilar = new List<(ObjectId, Point2d)>();
            public readonly List<(ObjectId id, Point2d p1, Point2d p2)> Olculer = new List<(ObjectId, Point2d, Point2d)>();
            public readonly Dictionary<string, KiSaSecim> Secimler = new Dictionary<string, KiSaSecim>();
            public void Dispose() { try { Db?.Dispose(); } catch { } Db = null; }
        }

        internal static string KiSaNorm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"%%[uUoOdDcCpP]", "");
            var sb = new StringBuilder();
            foreach (char ch in s.ToUpper(CultureInfo.GetCultureInfo("tr-TR")))
            {
                char c = ch;
                switch (c) { case 'İ': c = 'I'; break; case 'Ş': c = 'S'; break; case 'Ğ': c = 'G'; break; case 'Ü': c = 'U'; break; case 'Ö': c = 'O'; break; case 'Ç': c = 'C'; break; }
                if (char.IsLetterOrDigit(c)) sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Statik proje DWG'sini okur ve aks nesnelerini/pafta başlıklarını dizinler. Hata olursa null.</summary>
        internal static KiStatikAks KiStatikAksAc(string yol, out string hata)
        {
            hata = null;
            var v = new KiStatikAks { Yol = yol };
            try
            {
                v.Db = new Database(false, true);
                v.Db.ReadDwgFile(yol, FileOpenMode.OpenForReadAndAllShare, true, "");
                v.Db.CloseInput(true);
                var baslikKatman = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var tumYazi = new List<(string layer, string metin, double x, double y)>();
                using (Transaction tr = v.Db.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(v.Db.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    foreach (ObjectId id in ms)
                    {
                        Entity e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (e == null) continue;
                        string ly = e.Layer ?? "";
                        if (e is Line ln && ly.Equals(KiSaAksCizgi, StringComparison.OrdinalIgnoreCase))
                            v.Cizgiler.Add((id, new Point2d(ln.StartPoint.X, ln.StartPoint.Y), new Point2d(ln.EndPoint.X, ln.EndPoint.Y)));
                        else if (e is Circle ci && ly.Equals(KiSaAksBalon, StringComparison.OrdinalIgnoreCase))
                            v.Balonlar.Add((id, new Point2d(ci.Center.X, ci.Center.Y), ci.Radius));
                        else if (e is DBText t)
                        {
                            if (ly.Equals(KiSaAksYazi, StringComparison.OrdinalIgnoreCase)) v.Yazilar.Add((id, new Point2d(t.Position.X, t.Position.Y)));
                            else tumYazi.Add((ly, t.TextString ?? "", t.Position.X, t.Position.Y));
                        }
                        else if (e is MText mt)
                        {
                            if (ly.Equals(KiSaAksYazi, StringComparison.OrdinalIgnoreCase)) v.Yazilar.Add((id, new Point2d(mt.Location.X, mt.Location.Y)));
                            else tumYazi.Add((ly, mt.Text ?? "", mt.Location.X, mt.Location.Y));
                        }
                        else if (e is AlignedDimension ad && ly.Equals(KiSaAksOlcu, StringComparison.OrdinalIgnoreCase))
                            v.Olculer.Add((id, new Point2d(ad.XLine1Point.X, ad.XLine1Point.Y), new Point2d(ad.XLine2Point.X, ad.XLine2Point.Y)));
                        else if (e is RotatedDimension rd && ly.Equals(KiSaAksOlcu, StringComparison.OrdinalIgnoreCase))
                            v.Olculer.Add((id, new Point2d(rd.XLine1Point.X, rd.XLine1Point.Y), new Point2d(rd.XLine2Point.X, rd.XLine2Point.Y)));
                    }
                    tr.Commit();
                }
                // Antet başlıkları: "... KALIP PLANI" (kalıp iskelesi değil); aynı katmandaki tüm "... PLANI" yazıları pafta ayırıcıdır.
                foreach (var y in tumYazi)
                {
                    string n = KiSaNorm(y.metin);
                    if (n.EndsWith("KALIPPLANI", StringComparison.Ordinal) && !n.Contains("ISKELE"))
                    {
                        v.Basliklar.Add((n, y.x, y.y));
                        baslikKatman.Add(y.layer);
                    }
                }
                foreach (var y in tumYazi)
                    if (baslikKatman.Contains(y.layer) && KiSaNorm(y.metin).EndsWith("PLANI", StringComparison.Ordinal))
                        v.Ayiricilar.Add((y.x, y.y));
                if (v.Cizgiler.Count == 0) { hata = "DWG'de \"" + KiSaAksCizgi + "\" katmanında aks çizgisi yok."; v.Dispose(); return null; }
                if (v.Basliklar.Count == 0) { hata = "DWG'de \"… KAT KALIP PLANI\" başlıklı pafta bulunamadı."; v.Dispose(); return null; }
                return v;
            }
            catch (System.Exception ex)
            {
                hata = ex.Message;
                v.Dispose();
                return null;
            }
        }

        internal sealed class KiSaSecim
        {
            public readonly ObjectIdCollection Ids = new ObjectIdCollection();
            public double Kx, Ky;
            public int Aks, Balon, Olcu;
            public string Not;
            public Extents3d? Kutu;   // ST4 plan koordinatında (öteleme 0) kopyalanacak nesnelerin sınırı
            public string Hata;
        }

        /// <summary>Statik aksların ST4 plan koordinatındaki sınırı (çizimden önce yerleşim için); yoksa null.</summary>
        internal Extents3d? KiStatikAksKutu(KalipIskelesiProje proje, FloorInfo floor)
        {
            var sc = KiStatikAksSec(proje, floor);
            return sc == null || sc.Hata != null || sc.Ids.Count == 0 ? null : sc.Kutu;
        }

        /// <summary>
        /// Katın aks nesnelerini statik DWG'den bu plan kopyasına kopyalar. Başarılıysa true (ST4 aksları çizilmez).
        /// </summary>
        private bool KiStatikAksKopyala(Transaction tr, BlockTableRecord btr, KalipIskelesiProje proje, FloorInfo floor, double offsetX, double offsetY)
        {
            var sc = KiStatikAksSec(proje, floor);
            if (sc == null) return false;
            if (sc.Hata != null) { KiSaRapor(proje, floor, sc.Hata); return false; }
            var ids = new ObjectIdCollection();
            foreach (ObjectId id in sc.Ids) ids.Add(id);
            double kx = sc.Kx, ky = sc.Ky;
            Extents3d? kutu = null;
            try
            {
                var map = new IdMapping();
                btr.Database.WblockCloneObjects(ids, btr.ObjectId, map, DuplicateRecordCloning.Ignore, false);
                Matrix3d m = Matrix3d.Displacement(new Vector3d(offsetX - kx, offsetY - ky, 0));
                foreach (IdPair pr in map)
                {
                    if (!pr.IsCloned || !pr.IsPrimary || !pr.Value.IsValid) continue;
                    if (tr.GetObject(pr.Value, OpenMode.ForWrite) is Entity e)
                    {
                        e.TransformBy(m);
                        try { Extents3d x = e.GeometricExtents; if (kutu == null) kutu = x; else { var k0 = kutu.Value; k0.AddExtents(x); kutu = k0; } } catch { }
                    }
                }
            }
            catch (System.Exception ex)
            {
                KiSaRapor(proje, floor, "DWG aksları kopyalanamadı (" + ex.Message + "); ST4 aksları çizildi.");
                return false;
            }
            _kiSaKutu = kutu;
            KiSaRapor(proje, floor, string.Format(CultureInfo.InvariantCulture, "statik projeden {0} aks, {1} balon, {2} ölçü alındı{3}.", sc.Aks, sc.Balon, sc.Olcu, sc.Not ?? ""), uyari: false);
            return true;
        }

        /// <summary>Katın statik DWG aks nesnelerini seçer (kat başına bir kez; sonuç önbelleğe alınır).</summary>
        private KiSaSecim KiStatikAksSec(KalipIskelesiProje proje, FloorInfo floor)
        {
            var v = proje?.StatikVeri as KiStatikAks;
            if (v == null || v.Db == null || floor == null) return null;
            string aranan = KiSaNorm(BuildKalipPlanAntetTitle(floor));
            if (v.Secimler.TryGetValue(aranan, out KiSaSecim onceki)) return onceki;
            var sc = new KiSaSecim();
            v.Secimler[aranan] = sc;
            var bas = v.Basliklar.Where(b => b.norm == aranan).OrderBy(b => b.x).ToList();
            if (bas.Count == 0) { sc.Hata = "DWG'de \"" + BuildKalipPlanAntetTitle(floor) + "\" paftası yok; ST4 aksları çizildi."; return sc; }
            var b0 = bas[0];
            // Pafta bölgesi: aynı sıradaki bir önceki pafta başlığından bu başlığa kadar (başlık antetin sağ altında).
            double xSol = v.Ayiricilar.Where(a => Math.Abs(a.y - b0.y) < 3000.0 && a.x < b0.x - 1.0).Select(a => a.x).DefaultIfEmpty(double.MinValue).Max();
            bool Bolgede(Point2d p) => p.X > xSol && p.X <= b0.x + 50.0 && p.Y > b0.y - 1500.0 && p.Y < b0.y + 12000.0;
            var cizgi = v.Cizgiler.Where(c => Bolgede(new Point2d((c.a.X + c.b.X) / 2.0, (c.a.Y + c.b.Y) / 2.0))).ToList();
            if (cizgi.Count < 2) { sc.Hata = "DWG paftasında aks çizgisi yok; ST4 aksları çizildi."; return sc; }

            // Kaydırma: düz aksların ST4 aks değerleriyle en çok örtüştüğü öteleme (sol kopya tercih edilir)
            var sX = _model.AxisX.Where(a => Math.Abs(a.Slope) < 1e-9).Select(a => a.ValueCm).ToList();
            var sY = _model.AxisY.Where(a => Math.Abs(a.Slope) < 1e-9).Select(a => -a.ValueCm).ToList(); // çizimde y = -değer
            var dX = cizgi.Where(c => Math.Abs(c.a.X - c.b.X) < 0.5).Select(c => c.a.X).ToList();
            var dY = cizgi.Where(c => Math.Abs(c.a.Y - c.b.Y) < 0.5).Select(c => c.a.Y).ToList();
            // Pafta genelde aynı planın birden çok kopyasını taşır: yataylar her kopyada aynı y'de. Eşik kopya başına aks sayısıyla.
            int dYFarkli = KiSaFarkliSay(dY);
            int kopyaSay = Math.Max(1, (int)Math.Round((double)dY.Count / Math.Max(1, dYFarkli)));
            bool okX = KiSaKaydirma(sX, dX, Math.Max(1, dX.Count / kopyaSay), out double kx, out int nx), okY = KiSaKaydirma(sY, dY, dYFarkli, out double ky, out int ny);
            if (!okX || !okY)
            { sc.Hata = string.Format(CultureInfo.InvariantCulture, "DWG aksları ST4 akslarıyla eşleşmedi (X {0}/{1}/{2}, Y {3}/{4}/{5}); ST4 aksları çizildi.", nx, sX.Count, dX.Count / kopyaSay, ny, sY.Count, dYFarkli); return sc; }
            sc.Kx = kx; sc.Ky = ky;
            int dXk = Math.Max(1, dX.Count / kopyaSay);
            if (nx < 0.8 * dXk || ny < 0.8 * dYFarkli)
                sc.Not = string.Format(CultureInfo.InvariantCulture, " (DWG akslarının X {0}/{1}, Y {2}/{3} kadarı ST4 aksına oturuyor; statik DWG farklı revizyon olabilir)", nx, dXk, ny, dYFarkli);

            // Kopya: eşleşen akslardan başlayıp kesişen aks çizgileriyle büyüyen küme
            const double tol = 1.0;
            var secili = new HashSet<int>();
            var esYList = new List<int>();
            var kuyruk = new Queue<int>();
            for (int i = 0; i < cizgi.Count; i++)
            {
                var c = cizgi[i];
                bool esX = Math.Abs(c.a.X - c.b.X) < 0.5 && sX.Any(s => Math.Abs(c.a.X - (s + kx)) < tol);
                bool esY = Math.Abs(c.a.Y - c.b.Y) < 0.5 && sY.Any(s => Math.Abs(c.a.Y - (s + ky)) < tol);
                if (esX) { secili.Add(i); kuyruk.Enqueue(i); }
                else if (esY) esYList.Add(i);
            }
            // Yatay akslar iki kopyada aynı y'de: başlangıç kümesi düşey eşleşmelerden; yoksa yataylardan.
            if (secili.Count == 0) foreach (int i in esYList) { secili.Add(i); kuyruk.Enqueue(i); }
            while (kuyruk.Count > 0)
            {
                int i = kuyruk.Dequeue();
                for (int j = 0; j < cizgi.Count; j++)
                {
                    if (secili.Contains(j)) continue;
                    if (KiSaKesisir(cizgi[i].a, cizgi[i].b, cizgi[j].a, cizgi[j].b)) { secili.Add(j); kuyruk.Enqueue(j); }
                }
            }
            var kopyaCizgi = secili.Select(i => cizgi[i]).ToList();
            double minX = kopyaCizgi.Min(c => Math.Min(c.a.X, c.b.X)), maxX = kopyaCizgi.Max(c => Math.Max(c.a.X, c.b.X));
            double minY = kopyaCizgi.Min(c => Math.Min(c.a.Y, c.b.Y)), maxY = kopyaCizgi.Max(c => Math.Max(c.a.Y, c.b.Y));
            var uclar = kopyaCizgi.SelectMany(c => new[] { c.a, c.b }).ToList();
            var balon = v.Balonlar.Where(bl => uclar.Any(u => u.GetDistanceTo(bl.c) < bl.r * 1.6 + 5.0)).ToList();
            var yazi = v.Yazilar.Where(y => balon.Any(bl => bl.c.GetDistanceTo(y.p) < bl.r * 1.5)).ToList();
            bool Kutuda(Point2d p) => p.X >= minX - 10.0 && p.X <= maxX + 10.0 && p.Y >= minY - 10.0 && p.Y <= maxY + 10.0;
            var olcu = v.Olculer.Where(o => Kutuda(o.p1) && Kutuda(o.p2)).ToList();

            var ids = sc.Ids;
            foreach (var c in kopyaCizgi) ids.Add(c.id);
            foreach (var bl in balon) ids.Add(bl.id);
            foreach (var y in yazi) ids.Add(y.id);
            foreach (var o in olcu) ids.Add(o.id);
            sc.Aks = kopyaCizgi.Count; sc.Balon = balon.Count; sc.Olcu = olcu.Count;
            using (Transaction str = v.Db.TransactionManager.StartTransaction())
            {
                foreach (ObjectId id in ids)
                {
                    try
                    {
                        Extents3d x = ((Entity)str.GetObject(id, OpenMode.ForRead)).GeometricExtents;
                        x = new Extents3d(new Point3d(x.MinPoint.X - kx, x.MinPoint.Y - ky, 0), new Point3d(x.MaxPoint.X - kx, x.MaxPoint.Y - ky, 0));
                        if (sc.Kutu == null) sc.Kutu = x; else { var k0 = sc.Kutu.Value; k0.AddExtents(x); sc.Kutu = k0; }
                    }
                    catch { }
                }
                str.Commit();
            }
            return sc;
        }

        /// <summary>
        /// Statik projenin kapağını (KAPAK… katmanları) hedef çizime kopyalar: sağ alt köşesi (sagX, altY).
        /// Başlık ("STATİK PROJE" vb.) "KALIP İSKELESİ PROJESİ" yapılır; diğer bilgiler aynen kalır.
        /// </summary>
        internal static bool KiStatikKapakKopyala(Database hedef, KiStatikAks v, double sagX, double altY, out string bilgi, string baslikMetni = null)
        {
            bilgi = null;
            if (v?.Db == null) return false;
            var ids = new ObjectIdCollection();
            Extents3d cerceve;
            using (Transaction tr = v.Db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(v.Db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var aday = new List<(ObjectId id, Extents3d x, bool sinir)>();
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    string ly = e.Layer ?? "";
                    if (!ly.StartsWith("KAPAK", StringComparison.OrdinalIgnoreCase)) continue;
                    Extents3d x;
                    try { x = e.GeometricExtents; } catch { continue; }
                    aday.Add((id, x, ly.StartsWith("KAPAK SINIR", StringComparison.OrdinalIgnoreCase)));
                }
                tr.Commit();
                if (aday.Count == 0) { bilgi = "statik projede kapak (KAPAK katmanları) yok."; return false; }
                // Çerçeve: en büyük KAPAK SINIR nesnesi; yoksa tüm kapak nesneleri
                var sinirlar = aday.Where(a => a.sinir).OrderByDescending(a => (a.x.MaxPoint.X - a.x.MinPoint.X) * (a.x.MaxPoint.Y - a.x.MinPoint.Y)).ToList();
                if (sinirlar.Count > 0) cerceve = sinirlar[0].x;
                else { cerceve = aday[0].x; foreach (var a in aday) cerceve.AddExtents(a.x); }
                const double pay = 5.0;
                foreach (var a in aday)
                    if (a.x.MinPoint.X >= cerceve.MinPoint.X - pay && a.x.MaxPoint.X <= cerceve.MaxPoint.X + pay
                        && a.x.MinPoint.Y >= cerceve.MinPoint.Y - pay && a.x.MaxPoint.Y <= cerceve.MaxPoint.Y + pay)
                        ids.Add(a.id);
            }
            if (ids.Count == 0) return false;
            double gen = cerceve.MaxPoint.X - cerceve.MinPoint.X;
            double ortaX = sagX - gen / 2.0;
            bool baslik = false;
            using (Transaction tr = hedef.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(hedef.BlockTableId, OpenMode.ForRead);
                ObjectId msId = bt[BlockTableRecord.ModelSpace];
                var map = new IdMapping();
                hedef.WblockCloneObjects(ids, msId, map, DuplicateRecordCloning.Ignore, false);
                Matrix3d m = Matrix3d.Displacement(new Vector3d(sagX - cerceve.MaxPoint.X, altY - cerceve.MinPoint.Y, 0));
                foreach (IdPair pr in map)
                {
                    if (!pr.IsCloned || !pr.IsPrimary || !pr.Value.IsValid) continue;
                    if (!(tr.GetObject(pr.Value, OpenMode.ForWrite) is Entity e)) continue;
                    e.TransformBy(m);
                    if (e is DBText t && !baslik)
                    {
                        string n = KiSaNorm(t.TextString);
                        if (n == "STATIKPROJE" || n == "STATIKPROJESI" || n == "BETONARMEPROJE" || n == "BETONARMEPROJESI" || n == "STATIKBETONARMEPROJE" || n == "STATIKBETONARMEPROJESI")
                        {
                            double tabanY = t.Position.Y;
                            t.TextString = baslikMetni ?? "KALIP İSKELESİ PROJESİ";
                            t.HorizontalMode = TextHorizontalMode.TextCenter;
                            t.VerticalMode = TextVerticalMode.TextBase;
                            t.AlignmentPoint = new Point3d(ortaX, tabanY, 0);
                            t.AdjustAlignment(hedef);
                            try
                            {
                                Extents3d x = t.GeometricExtents;
                                double w = x.MaxPoint.X - x.MinPoint.X, sinir = gen * 0.82;
                                if (w > sinir && w > 1e-6) { t.WidthFactor = t.WidthFactor * sinir / w; t.AdjustAlignment(hedef); }
                            }
                            catch { }
                            baslik = true;
                        }
                    }
                }
                tr.Commit();
            }
            bilgi = baslik ? "statik projenin kapağı alındı (başlık: " + (baslikMetni ?? "KALIP İSKELESİ PROJESİ") + ")." : "statik projenin kapağı alındı; \"STATİK PROJE\" başlığı bulunamadığı için başlık değiştirilmedi.";
            return true;
        }

        private static HashSet<ObjectId> KiModelIdleri(BlockTableRecord btr)
        {
            var s = new HashSet<ObjectId>();
            foreach (ObjectId id in btr) s.Add(id);
            return s;
        }

        /// <summary>once kümesinde olmayan (yeni çizilen) nesnelerin dünya sınırı.</summary>
        private static Extents3d? KiYeniKutu(Transaction tr, BlockTableRecord btr, HashSet<ObjectId> once)
        {
            Extents3d? kutu = null;
            foreach (ObjectId id in btr)
            {
                if (once.Contains(id)) continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                try { Extents3d x = e.GeometricExtents; if (kutu == null) kutu = x; else { var k0 = kutu.Value; k0.AddExtents(x); kutu = k0; } } catch { }
            }
            return kutu;
        }

        /// <summary>
        /// ST4 akslarının (balon kaydırmaları ve ölçüler dahil) öteleme 0'daki sınırı: akslar geçici çizilip ölçülür, sonra silinir.
        /// </summary>
        private Extents3d? KiSt4AksKutu(Transaction tr, BlockTableRecord btr, (double Xmin, double Xmax, double Ymin, double Ymax) ext, FloorInfo floor)
        {
            var once = KiModelIdleri(btr);
            DrawAxes(tr, btr, 0.0, 0.0, ext, floor);
            Extents3d? kutu = KiYeniKutu(tr, btr, once);
            var sil = new List<ObjectId>();
            foreach (ObjectId id in btr) if (!once.Contains(id)) sil.Add(id);
            foreach (ObjectId id in sil) { try { tr.GetObject(id, OpenMode.ForWrite).Erase(); } catch { } }
            return kutu;
        }

        /// <summary>
        /// Antetin üstüne çizilen şematik bina kesitlerini (önce kümesinde olmayan yeni nesneler), sığıyorsa antet içindeki
        /// sol üst boşluğa taşır: sol kenar solX, üst kenar ustY; alt sınır altY (planların üstü), sağ sınır sagX (yan panel).
        /// </summary>
        private static bool KiSemaKesitAntetIcineAl(Transaction tr, BlockTableRecord btr, HashSet<ObjectId> once, double solX, double ustY, double altY, double sagX)
        {
            var yeni = new List<Entity>();
            Extents3d? kutu = null;
            foreach (ObjectId id in btr)
            {
                if (once.Contains(id)) continue;
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                yeni.Add(e);
                try { Extents3d x = e.GeometricExtents; if (kutu == null) kutu = x; else { var k0 = kutu.Value; k0.AddExtents(x); kutu = k0; } } catch { }
            }
            if (yeni.Count == 0 || kutu == null) return false;
            double gen = kutu.Value.MaxPoint.X - kutu.Value.MinPoint.X, yuk = kutu.Value.MaxPoint.Y - kutu.Value.MinPoint.Y;
            if (double.IsNaN(sagX) || gen > sagX - solX || yuk > ustY - altY) return false;
            Matrix3d m = Matrix3d.Displacement(new Vector3d(solX - kutu.Value.MinPoint.X, ustY - kutu.Value.MaxPoint.Y, 0));
            foreach (Entity e in yeni) { e.UpgradeOpen(); e.TransformBy(m); }
            return true;
        }

        private static void KiSaRapor(KalipIskelesiProje p, FloorInfo f, string m, bool uyari = true)
        {
            string s = (f?.Name ?? "Kat") + ": " + m;
            if (uyari) { if (!p.Uyarilar.Contains(s)) p.Uyarilar.Add(s); }
            else if (!p.StatikAksBilgi.Contains(s)) p.StatikAksBilgi.Add(s);
        }

        /// <summary>ST4 değerleri s, DWG değerleri d: s + k ≈ d olacak k (en çok eşleşme; eşitlikte küçük k = soldaki/alttaki kopya).</summary>
        private static int KiSaFarkliSay(List<double> d)
        {
            int n = 0; double onceki = double.NaN;
            foreach (double x in d.OrderBy(v => v)) { if (double.IsNaN(onceki) || x - onceki > 0.5) n++; onceki = x; }
            return n;
        }

        private static bool KiSaKaydirma(List<double> s, List<double> d, int dKopya, out double k, out int n)
        {
            k = 0; n = 0;
            if (s.Count == 0 || d.Count == 0) return false;
            var aday = new List<double>();
            foreach (double a in s) foreach (double b in d) aday.Add(b - a);
            double enK = 0; int enN = 0;
            foreach (double c in aday.Distinct().OrderBy(x => x))
            {
                int say = s.Count(a => d.Any(b => Math.Abs(b - a - c) < 1.0));
                if (say > enN) { enN = say; enK = c; }
            }
            k = enK; n = enN;
            // ST4'te kolonsuz (çizilmeyen) akslar da olabilir: en az 2 ve küçük kümenin yarısı
            return enN >= Math.Max(2, Math.Min(s.Count, dKopya) / 2);
        }

        private static bool KiSaKesisir(Point2d p1, Point2d p2, Point2d q1, Point2d q2)
        {
            double Cr(Point2d a, Point2d b, Point2d c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            double d1 = Cr(q1, q2, p1), d2 = Cr(q1, q2, p2), d3 = Cr(p1, p2, q1), d4 = Cr(p1, p2, q2);
            const double e = 1e-6;
            if (((d1 > e && d2 < -e) || (d1 < -e && d2 > e)) && ((d3 > e && d4 < -e) || (d3 < -e && d4 > e))) return true;
            // uç noktada değme (1 cm)
            double Uz(Point2d a, Point2d b, Point2d p)
            {
                Vector2d ab = b - a; double L2 = ab.DotProduct(ab); if (L2 < 1e-9) return p.GetDistanceTo(a);
                double t = Math.Max(0, Math.Min(1, (p - a).DotProduct(ab) / L2));
                return p.GetDistanceTo(a + ab.MultiplyBy(t));
            }
            return Uz(q1, q2, p1) < 1.0 || Uz(q1, q2, p2) < 1.0 || Uz(p1, p2, q1) < 1.0 || Uz(p1, p2, q2) < 1.0;
        }
    }
}
