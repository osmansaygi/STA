using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.Runtime;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
public class MsDump
{
    static StreamWriter w;
    static void L(string f, params object[] a) { w.WriteLine(a.Length == 0 ? f : string.Format(System.Globalization.CultureInfo.InvariantCulture, f, a)); }
    [CommandMethod("MS_DUMP")]
    public void Dump()
    {
        using (w = new StreamWriter(Environment.GetEnvironmentVariable("MS_OUT"), false, System.Text.Encoding.UTF8))
        try
        {
            var db = AcApp.DocumentManager.MdiActiveDocument.Database;
            L("INSUNITS={0} EXTMIN={1} EXTMAX={2} LTSCALE={3}", db.Insunits, db.Extmin, db.Extmax, db.Ltscale);
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                var layLt = new Dictionary<string, string>();
                foreach (ObjectId id in lt) { var r = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead); var l = (LinetypeTableRecord)tr.GetObject(r.LinetypeObjectId, OpenMode.ForRead); layLt[r.Name] = l.Name + (r.IsOff ? " OFF" : "") + (r.IsFrozen ? " FRZ" : ""); }
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                var ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead);
                var cnt = new Dictionary<string, Dictionary<string, int>>();
                var ltUse = new Dictionary<string, int>();
                var brefs = new Dictionary<string, int>();
                var dims = new List<string>(); var texts = new List<string>(); var circles = new List<string>(); var longLines = new List<string>();
                int n = 0;
                foreach (ObjectId id in ms)
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity; if (e == null) continue; n++;
                    string ty = e.GetType().Name;
                    if (!cnt.TryGetValue(e.Layer, out var d)) cnt[e.Layer] = d = new Dictionary<string, int>();
                    d[ty] = d.TryGetValue(ty, out int c) ? c + 1 : 1;
                    string k = e.Layer + " | " + e.Linetype; ltUse[k] = ltUse.TryGetValue(k, out int c2) ? c2 + 1 : 1;
                    if (e is BlockReference br) { var bd = (BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord, OpenMode.ForRead); string bn = bd.Name + (bd.IsFromExternalReference ? " [XREF]" : "") + " @" + e.Layer; brefs[bn] = brefs.TryGetValue(bn, out int c3) ? c3 + 1 : 1; }
                    else if (e is Dimension dm) { if (dims.Count < 40) dims.Add(string.Format("{0} {1} meas={2:0.###} lfac={3} txt='{4}' style={5}", ty, e.Layer, dm.Measurement, dm.Dimlfac, dm.DimensionText, dm.DimensionStyleName)); }
                    else if (e is DBText t) { if (texts.Count < 4000) texts.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "T|{0}|{1:0.####}|{2:0.####}|{3:0.####}|{4}", e.Layer, t.Position.X, t.Position.Y, t.Height, t.TextString)); }
                    else if (e is MText mt) { if (texts.Count < 4000) texts.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M|{0}|{1:0.####}|{2:0.####}|{3:0.####}|{4}", e.Layer, mt.Location.X, mt.Location.Y, mt.TextHeight, mt.Text.Replace("\r", "").Replace("\n", "\n"))); }
                    else if (e is Circle ci) { circles.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "C|{0}|{1:0.####}|{2:0.####}|{3:0.####}", e.Layer, ci.Center.X, ci.Center.Y, ci.Radius)); }
                    else if (e is Line ln && ln.Length > 0) { longLines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "L|{0}|{1}|{2:0.####}|{3:0.####}|{4:0.####}|{5:0.####}|{6:0.####}", e.Layer, e.Linetype, ln.StartPoint.X, ln.StartPoint.Y, ln.EndPoint.X, ln.EndPoint.Y, ln.Length)); }
                    else if (e is Polyline pl) { longLines.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "P|{0}|{1}|{2}|{3}|{4:0.####}|{5:0.####}|{6:0.####}|{7:0.####}|{8:0.####}", e.Layer, e.Linetype, pl.NumberOfVertices, pl.Closed ? 1 : 0, pl.StartPoint.X, pl.StartPoint.Y, pl.EndPoint.X, pl.EndPoint.Y, pl.Length)); }
                }
                L("MODELSPACE entities={0}", n);
                L("== LAYERS (layer [linetype]: types)");
                foreach (var kv in cnt.OrderByDescending(x => x.Value.Values.Sum())) L("{0} [{1}]: {2}", kv.Key, layLt.TryGetValue(kv.Key, out var s) ? s : "?", string.Join(", ", kv.Value.OrderByDescending(x => x.Value).Select(x => x.Key + "=" + x.Value)));
                L("== ENTITY LINETYPE != ByLayer");
                foreach (var kv in ltUse.Where(x => !x.Key.EndsWith("ByLayer")).OrderByDescending(x => x.Value)) L("{0}: {1}", kv.Key, kv.Value);
                L("== BLOCKREFS in modelspace ({0} distinct)", brefs.Count);
                foreach (var kv in brefs.OrderByDescending(x => x.Value).Take(80)) L("{0}: {1}", kv.Key, kv.Value);
                L("== BLOCK DEFS");
                foreach (ObjectId id in bt) { var b = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead); if (b.IsLayout) continue; int c = 0, nb = 0; foreach (ObjectId x in b) { c++; if (x.ObjectClass.Name == "AcDbBlockReference") nb++; } L("{0} ents={1} nestedRefs={2} xref={3} dyn={4} anon={5}", b.Name, c, nb, b.IsFromExternalReference, b.IsDynamicBlock, b.IsAnonymous); }
                L("== DIMS sample"); foreach (var s in dims) L(s);
                L("== RAW"); foreach (var s in circles) L(s); foreach (var s in texts) L(s); foreach (var s in longLines) L(s);
                tr.Commit();
            }
            L("COMPLETE");
        }
        catch (System.Exception ex) { L(ex.ToString()); }
    }
}

