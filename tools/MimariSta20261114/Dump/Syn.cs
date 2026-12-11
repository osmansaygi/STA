using System;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
// Sentetik mimari: çizgilerden kolon, bina içinden geçmeyen aks uç parçaları + balon (blok içinde), numarasız merdiven, ölçü yok.
public class MsSyn
{
    [CommandMethod("MS_SYN")]
    public void Syn()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForWrite);
            foreach (string ad in new[] { "A-KOLON", "A-AKS", "A-DUVAR", "A-MERDIVEN", "A-TEFRIS" })
            { var l = new LayerTableRecord { Name = ad }; lt.Add(l); tr.AddNewlyCreatedDBObject(l, true); }
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForWrite);
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
            void Ekle(BlockTableRecord r, Entity e, string k) { e.Layer = k; r.AppendEntity(e); tr.AddNewlyCreatedDBObject(e, true); }
            void Cizgi(BlockTableRecord r, double x0, double y0, double x1, double y1, string k) => Ekle(r, new Line(new Point3d(x0, y0, 0), new Point3d(x1, y1, 0)), k);
            // Plan bir blok içinde (iç içe: balon ayrı blok)
            var balon = new BlockTableRecord { Name = "BALON" }; bt.Add(balon); tr.AddNewlyCreatedDBObject(balon, true);
            Ekle(balon, new Circle(Point3d.Origin, Vector3d.ZAxis, 30), "0");
            var ad1 = new AttributeDefinition(new Point3d(-8, -10, 0), "?", "AD", "", db.Textstyle) { Height = 20 }; Ekle(balon, ad1, "0");
            var plan = new BlockTableRecord { Name = "PLAN" }; bt.Add(plan); tr.AddNewlyCreatedDBObject(plan, true);
            void Balon(double x, double y, string ad)
            {
                var br = new BlockReference(new Point3d(x, y, 0), balon.ObjectId); Ekle(plan, br, "A-AKS");
                var ar = new AttributeReference(); ar.SetAttributeFromBlock(ad1, br.BlockTransform); ar.TextString = ad;
                br.AttributeCollection.AppendAttribute(ar); tr.AddNewlyCreatedDBObject(ar, true);
            }
            // düşey akslar 1,2,3: yalnız uç parçaları
            double[] xs = { 0, 500, 1100 };
            for (int i = 0; i < 3; i++)
            {
                Cizgi(plan, xs[i], -300, xs[i], -100, "A-AKS"); Cizgi(plan, xs[i], 900, xs[i], 1100, "A-AKS");
                Balon(xs[i], -330, (i + 1).ToString()); Balon(xs[i], 1130, (i + 1).ToString());
            }
            // yatay akslar A,B: tam çizgi, yalnız sol uçta balon
            double[] ys = { 0, 800 };
            for (int i = 0; i < 2; i++) { Cizgi(plan, -200, ys[i], 1300, ys[i], "A-AKS"); Balon(-230, ys[i], ((char)('A' + i)).ToString()); }
            // kolonlar: 4 çizgiden 30x60
            foreach (double x in xs) foreach (double y in ys)
            { Cizgi(plan, x - 15, y - 30, x + 15, y - 30, "A-KOLON"); Cizgi(plan, x + 15, y - 30, x + 15, y + 30, "A-KOLON"); Cizgi(plan, x + 15, y + 30, x - 15, y + 30, "A-KOLON"); Cizgi(plan, x - 15, y + 30, x - 15, y - 30, "A-KOLON"); }
            // duvar
            Cizgi(plan, 0, 0, 1100, 0, "A-DUVAR"); Cizgi(plan, 0, 20, 1100, 20, "A-DUVAR");
            // numarasız merdiven: 10 rıht, 28 cm, kol genişliği 120
            for (int i = 0; i < 10; i++) Cizgi(plan, 600, 200 + i * 28, 720, 200 + i * 28, "A-MERDIVEN");
            // numarasız çift çizgili merdiven (rıht + 4 cm basamak burnu), Selçuklu gibi
            for (int i = 0; i < 9; i++) { Cizgi(plan, 200, 200 + i * 30, 320, 200 + i * 30, "A-MERDIVEN"); Cizgi(plan, 204, 204 + i * 30, 316, 204 + i * 30, "A-MERDIVEN"); }
            Ekle(plan, new Circle(new Point3d(300, 400, 0), Vector3d.ZAxis, 25), "A-TEFRIS");
            var pr = new BlockReference(new Point3d(10000, 5000, 0), plan.ObjectId); Ekle(ms, pr, "0");
            tr.Commit();
        }
    }
}
