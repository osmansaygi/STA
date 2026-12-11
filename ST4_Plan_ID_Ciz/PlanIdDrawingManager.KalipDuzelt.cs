using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;

namespace ST4PlanIdCiz
{
    /// <summary>KALIPDUZELT: bir katın (donatılı kopya) DENEME2 döşeme kayıtları ve hizalama çapaları, sanal çizim koordinatında.</summary>
    internal sealed class KalipDuzeltKat
    {
        public int CopyNo;
        public int FloorIndex;
        public string FloorName;
        public List<Deneme2EksenKaydi> Kayitlar = new List<Deneme2EksenKaydi>();
        /// <summary>Donatılı kopyadaki döşeme adları (DOSEME ISMI metninin başındaki D..-nn).</summary>
        public HashSet<string> DosemeAdlari = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Donatılı kopyadaki kolon/perde kapalı çizgilerinin kutuları (hizalama çapası).</summary>
        public List<KalipDuzeltKutu> Tasiyicilar = new List<KalipDuzeltKutu>();
        /// <summary>ST4 kalıp planının bu kattaki özgün kat sınırı halkaları (elle değiştirilen sınırla karşılaştırma).</summary>
        public List<Point2d[]> KatSinirlari = new List<Point2d[]>();
        public double MinX, MinY, MaxX, MaxY;
    }

    internal struct KalipDuzeltKutu
    {
        public double Cx, Cy, W, H;
    }

    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>KALIPDUZELT kayıt modu açıkken dolu: (kopya no, kat indeksi, kat adı). Açıkken plan çizimi commit edilmez.</summary>
        private List<(int CopyNo, int FloorIndex, string FloorName)> _kalipDuzeltKopyalar;
        private List<(string Ad, Point2d Pos)> _kalipDuzeltDosemeAdlari;
        private List<KalipDuzeltKutu> _kalipDuzeltTasiyicilar;
        private List<Point2d[]> _kalipDuzeltKatSinirlari;
        private long _kalipDuzeltStartHandle;

        private static readonly System.Text.RegularExpressions.Regex RxKalipDuzeltDosemeAdi =
            new System.Text.RegularExpressions.Regex(@"^\s*(D[A-Za-z]?-?\d+(?:-\d+)?)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// KALIPDUZELT: DENEME2 kalıp planını her kat ayrı olacak biçimde sanal çizer (transaction geri alınır, çizime nesne eklenmez)
        /// ve her katın donatılı kopyasındaki döşeme kayıtlarını + hizalama çapalarını döndürür. DMX donatısı
        /// <see cref="Deneme2DmxBySlabId"/> içinde kalır (boşsa DMX yok).
        /// </summary>
        internal List<KalipDuzeltKat> KalipDuzeltKayitlariHesapla(Database db, Editor ed, string st4Path, KalipPlanScale olcek)
        {
            _kalipDuzeltKopyalar = new List<(int, int, string)>();
            _kalipDuzeltDosemeAdlari = new List<(string, Point2d)>();
            _kalipDuzeltTasiyicilar = new List<KalipDuzeltKutu>();
            _kalipDuzeltKatSinirlari = new List<Point2d[]>();
            _kalipDuzeltStartHandle = db.Handseed.Value;
            Deneme2EksenKayitlari.Clear();
            List<(int CopyNo, int FloorIndex, string FloorName)> kopyalar;
            try
            {
                DrawFormworkPlan50(db, ed, Point3d.Origin, st4Path, olcek,
                    completionMessageCmdTag: "KALIPDUZELT",
                    layoutFlags: new Kalip50LayoutFlags(noAntetAndBinaSema: true, noSections: true, drawDeneme1EksenOnDonatiCopy: true),
                    herKatAyri: true);
            }
            finally
            {
                kopyalar = _kalipDuzeltKopyalar;
                _kalipDuzeltKopyalar = null;
            }

            var sonuc = new List<KalipDuzeltKat>();
            foreach (var kp in kopyalar)
            {
                var kat = new KalipDuzeltKat { CopyNo = kp.CopyNo, FloorIndex = kp.FloorIndex, FloorName = kp.FloorName };
                kat.Kayitlar.AddRange(Deneme2EksenKayitlari.Where(k => k.CopyNo == kp.CopyNo));
                if (kat.Kayitlar.Count == 0) continue;
                kat.MinX = kat.Kayitlar.Min(k => k.Quad.Min(q => q.X));
                kat.MinY = kat.Kayitlar.Min(k => k.Quad.Min(q => q.Y));
                kat.MaxX = kat.Kayitlar.Max(k => k.Quad.Max(q => q.X));
                kat.MaxY = kat.Kayitlar.Max(k => k.Quad.Max(q => q.Y));
                // Aynı katın ölçü kopyası en az plan genişliği + 150 cm uzakta: 100 cm paylı kutu yalnız donatılı kopyayı kapsar.
                const double pay = 100.0;
                foreach (var e in _kalipDuzeltDosemeAdlari)
                    if (e.Pos.X >= kat.MinX - pay && e.Pos.X <= kat.MaxX + pay && e.Pos.Y >= kat.MinY - pay && e.Pos.Y <= kat.MaxY + pay)
                        kat.DosemeAdlari.Add(e.Ad);
                foreach (KalipDuzeltKutu t in _kalipDuzeltTasiyicilar)
                    if (t.Cx >= kat.MinX - pay && t.Cx <= kat.MaxX + pay && t.Cy >= kat.MinY - pay && t.Cy <= kat.MaxY + pay)
                        kat.Tasiyicilar.Add(t);
                foreach (Point2d[] h in _kalipDuzeltKatSinirlari)
                    if (kat.Kayitlar.Any(k => KalipDuzeltHalkaIcinde(h, k.X, k.Y)))
                        kat.KatSinirlari.Add(h);
                sonuc.Add(kat);
            }
            _kalipDuzeltDosemeAdlari = null;
            _kalipDuzeltTasiyicilar = null;
            _kalipDuzeltKatSinirlari = null;
            return sonuc;
        }

        /// <summary>KALIPDUZELT: kat sınırı, kalıp boşluk ve merdiven katmanları (kalıp planı renk/kalınlıklarıyla) yoksa açılır.</summary>
        internal static void KalipDuzeltKatmanlariHazirla(Transaction tr, Database db)
        {
            EnsurePlanLayer(tr, db, LayerKatSiniri, 91, LineWeight.LineWeight025, useDashed: false);
            EnsurePlanLayer(tr, db, LayerKalipBosluk, 30, LineWeight.LineWeight025, useDashed: false);
            EnsurePlanLayer(tr, db, LayerMerdiven, 5, LineWeight.LineWeight030, useDashed: false);
        }

        /// <summary>Kayıt modunda (transaction geri alınmadan hemen önce) bu çizimin döşeme adlarını ve kolon/perde kutularını toplar.</summary>
        private void KalipDuzeltEtiketleriTopla(Transaction tr, BlockTableRecord btr)
        {
            if (_kalipDuzeltDosemeAdlari == null || _kalipDuzeltTasiyicilar == null) return;
            foreach (ObjectId id in btr)
            {
                if (!id.IsValid || id.IsErased || id.Handle.Value < _kalipDuzeltStartHandle) continue;
                Entity ent;
                try { ent = tr.GetObject(id, OpenMode.ForRead, false, false) as Entity; }
                catch { continue; }
                if (ent == null) continue;
                KalipDuzeltCapaOku(ent, _kalipDuzeltDosemeAdlari, _kalipDuzeltTasiyicilar);
                if (ent is Polyline kp && kp.Closed && kp.NumberOfVertices >= 3
                    && string.Equals(kp.Layer, LayerKatSiniri, StringComparison.OrdinalIgnoreCase))
                {
                    var pts = new Point2d[kp.NumberOfVertices];
                    for (int i = 0; i < pts.Length; i++) pts[i] = kp.GetPoint2dAt(i);
                    _kalipDuzeltKatSinirlari.Add(pts);
                }
            }
        }

        private static bool KalipDuzeltHalkaIcinde(Point2d[] h, double x, double y)
        {
            bool ic = false;
            for (int i = 0, j = h.Length - 1; i < h.Length; j = i++)
                if ((h[i].Y > y) != (h[j].Y > y) && x < (h[j].X - h[i].X) * (y - h[i].Y) / (h[j].Y - h[i].Y) + h[i].X)
                    ic = !ic;
            return ic;
        }

        /// <summary>Hizalama çapası: DOSEME ISMI adı (yazı kutusu merkezi) ya da KOLON/PERDE kapalı çizgisinin kutusu.</summary>
        internal static void KalipDuzeltCapaOku(Entity ent, List<(string Ad, Point2d Pos)> adlar, List<KalipDuzeltKutu> tasiyicilar)
        {
            string lyr = ent.Layer ?? string.Empty;
            if (ent is DBText t && string.Equals(lyr, LayerDosemeIsmi, StringComparison.OrdinalIgnoreCase))
            {
                var m = RxKalipDuzeltDosemeAdi.Match(t.TextString ?? string.Empty);
                if (!m.Success) return;
                Point2d pos;
                try
                {
                    Extents3d ex = t.GeometricExtents;
                    pos = new Point2d(0.5 * (ex.MinPoint.X + ex.MaxPoint.X), 0.5 * (ex.MinPoint.Y + ex.MaxPoint.Y));
                }
                catch { pos = new Point2d(t.Position.X, t.Position.Y); }
                adlar.Add((m.Groups[1].Value, pos));
            }
            else if (ent is Polyline pl && pl.NumberOfVertices >= 3
                && (string.Equals(lyr, LayerKolon, StringComparison.OrdinalIgnoreCase) || string.Equals(lyr, LayerPerde, StringComparison.OrdinalIgnoreCase)))
            {
                double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                for (int i = 0; i < pl.NumberOfVertices; i++)
                {
                    Point2d p = pl.GetPoint2dAt(i);
                    if (p.X < x0) x0 = p.X;
                    if (p.Y < y0) y0 = p.Y;
                    if (p.X > x1) x1 = p.X;
                    if (p.Y > y1) y1 = p.Y;
                }
                tasiyicilar.Add(new KalipDuzeltKutu { Cx = 0.5 * (x0 + x1), Cy = 0.5 * (y0 + y1), W = x1 - x0, H = y1 - y0 });
            }
        }
    }
}
