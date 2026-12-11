// GES detay DWG incelemesi: model/paper alanı, bloklar, ölçüler, yazılar -> GES_TXT dosyası.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;

public class GesDump
{
    static readonly CultureInfo ci = CultureInfo.InvariantCulture;
    static string F(double v) => v.ToString("0.###", ci);
    static string P(Point3d p) => F(p.X) + "," + F(p.Y);
    static string Ext(Entity e) { try { var b = e.GeometricExtents; return "[" + P(b.MinPoint) + " " + P(b.MaxPoint) + "]"; } catch { return "[?]"; } }

    [CommandMethod("GES_DUMP")]
    public void Dump()
    {
        Database db = AcApp.DocumentManager.MdiActiveDocument.Database;
        string txt = Environment.GetEnvironmentVariable("GES_TXT");
        var o = new List<string>();
        o.Add("INSUNITS=" + db.Insunits + " DIMSCALE=" + F(db.Dimscale) + " LTSCALE=" + F(db.Ltscale) + " PSLTSCALE=" + db.Psltscale + " MEASUREMENT=" + db.Measurement + " EXTMIN=" + P(db.Extmin) + " EXTMAX=" + P(db.Extmax));
        using (var tr = db.TransactionManager.StartTransaction())
        {
            var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            foreach (ObjectId id in lt)
            {
                var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                var ltr = (LinetypeTableRecord)tr.GetObject(l.LinetypeObjectId, OpenMode.ForRead);
                o.Add("LAYER " + l.Name + " c=" + l.Color.ColorIndex + " lt=" + ltr.Name + " lw=" + l.LineWeight + (l.IsOff ? " OFF" : "") + (l.IsFrozen ? " FRZ" : ""));
            }
            var ts = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            foreach (ObjectId id in ts) { var s = (TextStyleTableRecord)tr.GetObject(id, OpenMode.ForRead); o.Add("TSTYLE " + s.Name + " font=" + s.FileName + " big=" + s.BigFontFileName + " h=" + F(s.TextSize) + " w=" + F(s.XScale)); }
            var ds = (DimStyleTable)tr.GetObject(db.DimStyleTableId, OpenMode.ForRead);
            foreach (ObjectId id in ds) { var s = (DimStyleTableRecord)tr.GetObject(id, OpenMode.ForRead); o.Add("DSTYLE " + s.Name + " dimscale=" + F(s.Dimscale) + " txt=" + F(s.Dimtxt) + " asz=" + F(s.Dimasz) + " lfac=" + F(s.Dimlfac) + " dec=" + s.Dimdec); }

            var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            // Layouts
            var ld = (DBDictionary)tr.GetObject(db.LayoutDictionaryId, OpenMode.ForRead);
            foreach (DBDictionaryEntry de in ld)
            {
                var lay = (Layout)tr.GetObject(de.Value, OpenMode.ForRead);
                var btr = (BlockTableRecord)tr.GetObject(lay.BlockTableRecordId, OpenMode.ForRead);
                int n = btr.Cast<ObjectId>().Count();
                o.Add("LAYOUT " + lay.LayoutName + " tab=" + lay.TabOrder + " ents=" + n + " paper=" + lay.CanonicalMediaName + " dev=" + lay.PlotConfigurationName);
                if (!lay.ModelType)
                    foreach (ObjectId id in btr)
                    {
                        var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                        if (e is Viewport vp) o.Add("  VP c=" + P(vp.CenterPoint) + " w=" + F(vp.Width) + " h=" + F(vp.Height) + " scale=" + F(vp.CustomScale) + " vc=" + F(vp.ViewCenter.X) + "," + F(vp.ViewCenter.Y) + " vh=" + F(vp.ViewHeight));
                        else o.Add("  " + Desc(tr, e));
                    }
            }
            // Model space
            var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            o.Add("=== MODEL");
            var used = new HashSet<ObjectId>();
            foreach (ObjectId id in ms)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                o.Add(Desc(tr, e));
                if (e is BlockReference br) used.Add(br.BlockTableRecord);
            }
            // Block definitions (used ones, recursive)
            var queue = new Queue<ObjectId>(used); var seen = new HashSet<ObjectId>();
            while (queue.Count > 0)
            {
                var bid = queue.Dequeue(); if (!seen.Add(bid)) continue;
                var b = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                var list = b.Cast<ObjectId>().ToList();
                o.Add("=== BLOCK " + b.Name + " base=" + P(b.Origin) + " n=" + list.Count + (b.IsAnonymous ? " ANON" : "") + (b.IsDynamicBlock ? " DYN" : ""));
                foreach (var id in list)
                {
                    var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                    o.Add("  " + Desc(tr, e));
                    if (e is BlockReference br2) queue.Enqueue(br2.BlockTableRecord);
                }
            }
            tr.Commit();
        }
        File.WriteAllLines(txt, o);
    }

    static string Desc(Transaction tr, Entity e)
    {
        string h = e.GetType().Name + " L=" + e.Layer + " c=" + e.Color.ColorIndex + " lt=" + e.Linetype + " ";
        switch (e)
        {
            case Line l: return h + P(l.StartPoint) + " -> " + P(l.EndPoint) + " len=" + F(l.Length);
            case Polyline pl:
                {
                    var pts = Enumerable.Range(0, pl.NumberOfVertices).Select(i => { var q = pl.GetPoint2dAt(i); var bu = pl.GetBulgeAt(i); return F(q.X) + "," + F(q.Y) + (bu != 0 ? "b" + F(bu) : ""); });
                    return h + (pl.Closed ? "CLOSED " : "") + "n=" + pl.NumberOfVertices + " w=" + F(pl.ConstantWidth) + " " + string.Join(" ", pts.Take(40));
                }
            case Circle c: return h + "c=" + P(c.Center) + " r=" + F(c.Radius);
            case Arc a: return h + "c=" + P(a.Center) + " r=" + F(a.Radius) + " a=" + F(a.StartAngle * 180 / Math.PI) + ".." + F(a.EndAngle * 180 / Math.PI);
            case DBText t: return h + "'" + t.TextString + "' @" + P(t.Position) + " h=" + F(t.Height) + " rot=" + F(t.Rotation * 180 / Math.PI) + " w=" + F(t.WidthFactor) + " st=" + ((TextStyleTableRecord)tr.GetObject(t.TextStyleId, OpenMode.ForRead)).Name;
            case MText m: return h + "'" + m.Contents.Replace("\n", "\\n") + "' @" + P(m.Location) + " h=" + F(m.TextHeight) + " W=" + F(m.Width) + " rot=" + F(m.Rotation * 180 / Math.PI) + " st=" + ((TextStyleTableRecord)tr.GetObject(m.TextStyleId, OpenMode.ForRead)).Name;
            case Dimension d:
                {
                    string extra = "";
                    if (d is RotatedDimension rd) extra = " x1=" + P(rd.XLine1Point) + " x2=" + P(rd.XLine2Point) + " dl=" + P(rd.DimLinePoint) + " rot=" + F(rd.Rotation * 180 / Math.PI);
                    else if (d is AlignedDimension ad) extra = " x1=" + P(ad.XLine1Point) + " x2=" + P(ad.XLine2Point) + " dl=" + P(ad.DimLinePoint);
                    return h + "meas=" + F(d.Measurement) + " txt='" + d.DimensionText + "' style=" + d.DimensionStyleName + " dimscale=" + F(d.Dimscale) + " dimtxt=" + F(d.Dimtxt) + " lfac=" + F(d.Dimlfac) + extra + " " + Ext(e);
                }
            case BlockReference br:
                {
                    var b = (BlockTableRecord)tr.GetObject(br.BlockTableRecord, OpenMode.ForRead);
                    string name = b.Name;
                    if (br.IsDynamicBlock) { var dyn = (BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead); name = dyn.Name + "(" + b.Name + ")"; }
                    string atts = "";
                    foreach (ObjectId aid in br.AttributeCollection) { var a = (AttributeReference)tr.GetObject(aid, OpenMode.ForRead); atts += " {" + a.Tag + "=" + a.TextString + "}"; }
                    return h + "BLK " + name + " @" + P(br.Position) + " s=" + F(br.ScaleFactors.X) + "/" + F(br.ScaleFactors.Y) + " rot=" + F(br.Rotation * 180 / Math.PI) + atts + " " + Ext(e);
                }
            case Hatch ha: return h + "pat=" + ha.PatternName + " sc=" + F(ha.PatternScale) + " ang=" + F(ha.PatternAngle * 180 / Math.PI) + " loops=" + ha.NumberOfLoops + " " + Ext(e);
            case Leader le: return h + "n=" + le.NumVertices + " " + Ext(e);
            case MLeader ml: return h + "'" + (ml.MText?.Contents ?? "") + "' " + Ext(e);
            case Spline sp: return h + Ext(e);
            case Ellipse el: return h + "c=" + P(el.Center) + " " + Ext(e);
            default: return h + Ext(e);
        }
    }
}
