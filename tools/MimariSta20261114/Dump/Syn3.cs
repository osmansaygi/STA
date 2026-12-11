using System;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
// Sentetik kırık aks uçları (kullanıcı resmi 02.12.2026): balonlar sığmadığı için A', B, M, L', M' akslarının ucu bükülüp
// yandaki balona gider. Beklenen: akslar düz, balon aksın doğrultusunda, adlar aynen.
public class MsSyn3
{
    [CommandMethod("MS_SYN3")]
    public void Syn()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
            foreach (string ad in new[] { "A-KOLON", "A-AKS", "A-YAZI" })
            { var l = new LayerTableRecord { Name = ad }; lt.Add(l); tr.AddNewlyCreatedDBObject(l, true); }
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            void Ekle(Entity e, string k) { e.Layer = k; ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
            void C(double x0, double y0, double x1, double y1) => Ekle(new Line(new Point3d(x0, y0, 0), new Point3d(x1, y1, 0)), "A-AKS");
            void B(double x, double y, string s)
            {
                Ekle(new Circle(new Point3d(x, y, 0), Vector3d.ZAxis, 35), "A-AKS");
                var t = new DBText { TextString = s, Height = 30, HorizontalMode = TextHorizontalMode.TextCenter, VerticalMode = TextVerticalMode.TextVerticalMid, AlignmentPoint = new Point3d(x, y, 0) };
                Ekle(t, "A-YAZI"); t.AdjustAlignment(db);
            }
            void PL(params double[] p) { var pl = new Polyline(); for (int i = 0; i < p.Length / 2; i++) pl.AddVertexAt(i, new Point2d(p[2 * i], p[2 * i + 1]), 0, 0, 0); Ekle(pl, "A-AKS"); }
            // düşey akslar 1-3, üstte düz balon
            double[] xs = { 0, 500, 1000 };
            for (int i = 0; i < 3; i++) { C(xs[i], -150, xs[i], 1665); B(xs[i], 1700, (i + 1).ToString()); }
            // A' kırık (ayrı çizgiler): ana y=1500, çapraz, kısa düz uç, balon (-300,1560)
            C(1200, 1500, -150, 1500); C(-150, 1500, -200, 1560); C(-200, 1560, -265, 1560); B(-300, 1560, "A'");
            // A düz
            C(1200, 1480, -265, 1480); B(-300, 1480, "A");
            // B kırık (çoklu çizgi) aşağı: balon (-300,1400)
            PL(1200, 1430, -150, 1430, -200, 1400, -265, 1400); B(-300, 1400, "B");
            // C düz
            C(1200, 1000, -265, 1000); B(-300, 1000, "C");
            // alt: L kırık yukarı (230), M kırık aşağı (150), L' (70), M' (-10) — çoklu çizgi / çizgi karışık
            PL(1200, 200, -150, 200, -200, 230, -265, 230); B(-300, 230, "L");
            C(1200, 185, -150, 185); C(-150, 185, -200, 150); C(-200, 150, -265, 150); B(-300, 150, "M");
            PL(1200, 165, -150, 165, -200, 70, -265, 70); B(-300, 70, "L'");
            C(1200, 150, -150, 150); C(-150, 150, -200, -10); C(-200, -10, -265, -10); B(-300, -10, "M'");
            // kolonlar aks kesişimlerinde
            foreach (double x in xs) foreach (double y in new[] { 1500.0, 1000, 200 })
            { var pl = new Polyline(); pl.AddVertexAt(0, new Point2d(x - 15, y - 15), 0, 0, 0); pl.AddVertexAt(1, new Point2d(x + 15, y - 15), 0, 0, 0); pl.AddVertexAt(2, new Point2d(x + 15, y + 15), 0, 0, 0); pl.AddVertexAt(3, new Point2d(x - 15, y + 15), 0, 0, 0); pl.Closed = true; Ekle(pl, "A-KOLON"); }
            tr.Commit();
        }
    }
}
