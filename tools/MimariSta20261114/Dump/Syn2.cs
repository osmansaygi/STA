using System;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
// Sentetik dönen merdiven (kullanıcı resmi 1): U merdiven, alt kol sola (1–7), dönüşte 5 ışınsal çift rıht (numarasız, 8–13 beklenir),
// üst kol sağa (14–21); göz çevresinde korkuluk, kolu kesen kırık çizgi; akslar ve kolonlar.
public class MsSyn2
{
    [CommandMethod("MS_SYN2")]
    public void Syn()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
            foreach (string ad in new[] { "A-KOLON", "A-AKS", "A-DUVAR", "A-MERDIVEN", "A-YAZI" })
            { var l = new LayerTableRecord { Name = ad }; lt.Add(l); tr.AddNewlyCreatedDBObject(l, true); }
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            void Ekle(Entity e, string k) { e.Layer = k; ms.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
            void C(double x0, double y0, double x1, double y1, string k) => Ekle(new Line(new Point3d(x0, y0, 0), new Point3d(x1, y1, 0)), k);
            void T(double x, double y, string s) { var t = new DBText { TextString = s, Height = 10, Position = new Point3d(x - 4, y - 5, 0) }; Ekle(t, "A-YAZI"); }
            // duvarlar
            C(0, -20, 0, 280, "A-DUVAR"); C(0, -20, 600, -20, "A-DUVAR"); C(0, 280, 600, 280, "A-DUVAR");
            // alt kol: y 0..120, sola çıkış, 8 rıht x 400..204 (rıht + 4 cm basamak burnu)
            for (int i = 0; i < 8; i++) { double x = 400 - 28 * i; C(x, 0, x, 120, "A-MERDIVEN"); C(x - 4, 0, x - 4, 120, "A-MERDIVEN"); }
            for (int i = 0; i < 7; i++) T(400 - 28 * i - 14, 20, (i + 1).ToString());
            // üst kol: y 140..260, sağa çıkış, 9 rıht x 210..434
            for (int i = 0; i < 9; i++) { double x = 210 + 28 * i; C(x, 140, x, 260, "A-MERDIVEN"); C(x + 4, 140, x + 4, 260, "A-MERDIVEN"); }
            for (int i = 0; i < 8; i++) T(210 + 28 * i + 14, 240, (14 + i).ToString());
            // dönüş: merkez (204,130), 5 ışınsal çift çizgi, duvara (x=0) ya da kat kenarına (y=-?) kadar
            double px = 204, py = 130;
            foreach (double derece in new[] { 240.0, 210, 180, 150, 120 })
            {
                double a = derece * Math.PI / 180, dx = Math.Cos(a), dy = Math.Sin(a);
                double t = Math.Min(dx < 0 ? (0 - px) / dx : 1e9, dy < 0 ? (0 - py) / dy : dy > 0 ? (260 - py) / dy : 1e9);
                double ox = -dy * 4, oy = dx * 4;
                C(px, py, px + dx * t, py + dy * t, "A-MERDIVEN");
                C(px + ox, py + oy, px + dx * t + ox, py + dy * t + oy, "A-MERDIVEN");
            }
            // göz çevresinde korkuluk (merdiven katmanında, göz uçlarından taşar)
            C(190, 122, 450, 122, "A-MERDIVEN"); C(190, 138, 450, 138, "A-MERDIVEN"); C(190, 122, 190, 138, "A-MERDIVEN"); C(450, 122, 450, 138, "A-MERDIVEN");
            // kolu kesen kırık çizgi (çift)
            C(250, -5, 330, 125, "A-MERDIVEN"); C(254, -5, 334, 125, "A-MERDIVEN");
            // akslar + kolonlar (köşelerde)
            foreach (double x in new[] { 0.0, 600 }) { C(x, -150, x, 410, "A-AKS"); }
            foreach (double y in new[] { -20.0, 280 }) { C(-130, y, 730, y, "A-AKS"); }
            foreach (double x in new[] { 0.0, 600 }) foreach (double y in new[] { -20.0, 280 })
            { var pl = new Polyline(); pl.AddVertexAt(0, new Point2d(x - 15, y - 15), 0, 0, 0); pl.AddVertexAt(1, new Point2d(x + 15, y - 15), 0, 0, 0); pl.AddVertexAt(2, new Point2d(x + 15, y + 15), 0, 0, 0); pl.AddVertexAt(3, new Point2d(x - 15, y + 15), 0, 0, 0); pl.Closed = true; Ekle(pl, "A-KOLON"); }
            // aks dışı kolon: yatay ve düşey aks istenir
            { var pl = new Polyline(); pl.AddVertexAt(0, new Point2d(285, 120), 0, 0, 0); pl.AddVertexAt(1, new Point2d(315, 120), 0, 0, 0); pl.AddVertexAt(2, new Point2d(315, 140), 0, 0, 0); pl.AddVertexAt(3, new Point2d(285, 140), 0, 0, 0); pl.Closed = true; }
            tr.Commit();
        }
    }
}
