// CEPHEISKELESI — antet (proje adı, tarih) ve Parametreler tablosu.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace ST4PlanIdCiz
{
    internal static partial class CepheIskelesiCizim
    {
        /// <summary>Şablondaki hazır Parametreler tablosunun bölgesi (şablon koordinatı).</summary>
        private const double SbPrX0 = 26770.0, SbPrX1 = 27375.0, SbPrY0 = 140.0, SbPrY1 = 390.0;

        /// <summary>Parametreler tablosu (Hesap Özeti / Metraj ile aynı biçim), değerler projeden.</summary>
        private static double ParametreTablosu(Ctx c, CepheIskelesiProje pr, double x, double yUst, double gen)
        {
            CiAyar a = pr.Ayar; CiPlan p = pr.Plan;
            double mn = double.IsNaN(p.CepheMinCm) ? p.Ayar.MinCm : p.CepheMinCm, mx = double.IsNaN(p.CepheMaksCm) ? p.Ayar.MaksCm : p.CepheMaksCm;
            var st = new List<string[]>
            {
                new[] { "PARAMETRE", "DEĞER" },
                new[] { "Platform genişliği", p.Ayar.GenCm.ToString("0", Tr) + " cm" },
                new[] { "Platform boyu (en çok)", p.Ayar.AciklikCm.ToString("0", Tr) + " cm" },
                new[] { "Platform aralığı", (a.KatYukM * 100.0).ToString("0", Tr) + " cm" },
                new[] { "İskele yüksekliği", (pr.UstCm / 100.0).ToString("0.00", Tr) + " m" },
                new[] { "Alt ayar mili açıklığı (en çok)", a.AyarMiliCm.ToString("0", Tr) + " cm" },
                new[] { "Yük sınıfı", a.YukSinifi.ToString(Tr) + "  (" + a.ServisYukKnM2.ToString("0.00", Tr) + " kN/m²)" },
                new[] { "Çalışılabilir rüzgâr yükü", a.ServisRuzgarKnM2.ToString("0.00", Tr) + " kN/m²" },
                new[] { "İskelenin cepheden mesafesi", (Math.Round(mn) == Math.Round(mx) ? Math.Round(mn).ToString("0", Tr) : Math.Round(mn).ToString("0", Tr) + " – " + Math.Round(mx).ToString("0", Tr)) + " cm" },
                new[] { "Ankraj", a.AnkrajBoyut + ", her katta (kat seviyesi − 10 cm)" }
            };
            return Tablo(c, x, yUst, "Parametreler", new[] { gen * 0.52, gen * 0.48 }, st, true);
        }

        /// <summary>Statik DWG kapağından proje adı: "PROJE SAHİBİ" / "PROJE ADI" / "İŞİN ADI" etiketinin altındaki yazı.</summary>
        internal static string KapakProjeAdi(Database sdb)
        {
            if (sdb == null) return null;
            try
            {
                using (Transaction tr = sdb.TransactionManager.StartTransaction())
                {
                    var bt = (BlockTable)tr.GetObject(sdb.BlockTableId, OpenMode.ForRead);
                    var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                    var yazi = new List<DBText>();
                    foreach (ObjectId id in ms)
                        if (tr.GetObject(id, OpenMode.ForRead) is DBText t && (t.Layer ?? "").StartsWith("KAPAK", StringComparison.OrdinalIgnoreCase)) yazi.Add(t);
                    string[] etiket = { "ISINADI", "PROJEADI", "PROJESAHIBI", "YAPISAHIBI" };
                    foreach (string et in etiket)
                    {
                        DBText e = yazi.FirstOrDefault(t => PlanIdDrawingManager.KiSaNorm(t.TextString) == et);
                        if (e == null) continue;
                        DBText ad = yazi.Where(t => t != e && t.Position.Y < e.Position.Y - 1 && t.Position.Y > e.Position.Y - 100 && Math.Abs(t.Position.X - e.Position.X) < 300
                                                    && t.Height >= e.Height * 0.95 && !etiket.Contains(PlanIdDrawingManager.KiSaNorm(t.TextString)))
                                        .OrderBy(t => e.Position.Y - t.Position.Y).FirstOrDefault();
                        string s = (ad?.TextString ?? "").Trim();
                        if (s.Length > 1) { tr.Commit(); return s; }
                    }
                    tr.Commit();
                }
            }
            catch { }
            return null;
        }

        /// <summary>Paftanın antetindeki "---" alanları: proje adı (SHEETSUMMARY-40) ve çizim tarihi (SHEETSUMMARY-10).</summary>
        internal static void AntetDoldur(Database db, Extents3d pafta, string projeAdi)
        {
            string tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr);
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                foreach (ObjectId id in ms)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is DBText t) || (t.TextString ?? "").Trim() != "---") continue;
                    Point3d p = t.Position;
                    if (p.X < pafta.MinPoint.X || p.X > pafta.MaxPoint.X || p.Y < pafta.MinPoint.Y || p.Y > pafta.MaxPoint.Y) continue;
                    string ly = (t.Layer ?? "").ToUpperInvariant(), yeni;
                    if (ly == "SHEETSUMMARY-40") { if (string.IsNullOrWhiteSpace(projeAdi)) continue; yeni = projeAdi.Trim().ToUpper(Tr); }
                    else if (ly == "SHEETSUMMARY-10") yeni = tarih;
                    else continue;
                    t.UpgradeOpen();
                    double orta = double.NaN;
                    try { Extents3d x = t.GeometricExtents; orta = (x.MinPoint.X + x.MaxPoint.X) / 2; } catch { }
                    t.TextString = yeni;
                    try
                    {
                        Extents3d x = t.GeometricExtents;
                        double w = x.MaxPoint.X - x.MinPoint.X;
                        if (w > 265.0) { t.WidthFactor *= 265.0 / w; x = t.GeometricExtents; }
                        if (!double.IsNaN(orta)) t.TransformBy(Matrix3d.Displacement(new Vector3d(orta - (x.MinPoint.X + x.MaxPoint.X) / 2, 0, 0)));
                    }
                    catch { }
                }
                tr.Commit();
            }
        }
    }
}
