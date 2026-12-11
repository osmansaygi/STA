using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class MsBlk
{
    [CommandMethod("MS_BLK")]
    public void Blk()
    {
        var db = AcApp.DocumentManager.MdiActiveDocument.Database;
        string ad = Environment.GetEnvironmentVariable("MS_BLKAD");
        using (var w = new StreamWriter(Environment.GetEnvironmentVariable("MS_OUT")))
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            void Yaz(ObjectId id, string pre, int der)
            {
                var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                foreach (ObjectId x in b)
                {
                    var e = (Entity)tr.GetObject(x, OpenMode.ForRead);
                    string s = e.GetType().Name + " L=" + e.Layer + " LT=" + e.Linetype;
                    if (e is Circle c) s += " c=" + c.Center + " r=" + c.Radius;
                    if (e is Line l) s += " " + l.StartPoint + "-" + l.EndPoint;
                    if (e is DBText t) s += " '" + t.TextString + "' " + t.Position;
                    if (e is MText m) s += " '" + m.Text + "' " + m.Location;
                    if (e is AttributeDefinition a) s += " tag=" + a.Tag + " const=" + a.Constant + " inv=" + a.Invisible;
                    if (e is BlockReference r) s += " -> " + ((BlockTableRecord)tr.GetObject(r.BlockTableRecord, OpenMode.ForRead)).Name;
                    w.WriteLine(pre + s);
                    if (e is BlockReference r2 && der < 3) Yaz(r2.BlockTableRecord, pre + "  ", der + 1);
                }
            }
            Yaz(bt[ad], "", 0);
            // ilk örnek referansın öznitelikleri
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            int n = 0;
            foreach (ObjectId x in ms)
            {
                var r = tr.GetObject(x, OpenMode.ForRead) as BlockReference;
                if (r == null || ((BlockTableRecord)tr.GetObject(r.DynamicBlockTableRecord, OpenMode.ForRead)).Name != ad) continue;
                w.Write("REF " + r.Position + " sc=" + r.ScaleFactors + " rot=" + r.Rotation + " dyn=" + r.IsDynamicBlock);
                foreach (ObjectId a in r.AttributeCollection) { var ar = (AttributeReference)tr.GetObject(a, OpenMode.ForRead); w.Write(" [" + ar.Tag + "=" + ar.TextString + " inv=" + ar.Invisible + "]"); }
                if (r.IsDynamicBlock) foreach (DynamicBlockReferenceProperty p in r.DynamicBlockReferencePropertyCollection) w.Write(" {" + p.PropertyName + "=" + p.Value + "}");
                w.WriteLine();
                if (++n > 6) break;
            }
            tr.Commit();
        }
    }
}
