using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using SD = System.Drawing;

public class KdsProbe
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static string Out => Environment.GetEnvironmentVariable("KS_OUT");
    static void Log(string t) => File.AppendAllText(Out + ".txt", t + Environment.NewLine);
    static string F(double v) => v.ToString("F3", CultureInfo.InvariantCulture);

    [CommandMethod("KDS_TEST")]
    public static void Run()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + asm.Location);
            var mt = asm.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            asm.GetType("ST4PlanIdCiz.CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", All)?.Invoke(null, null);
            var st = asm.GetType("ST4PlanIdCiz.KolonDuseySettings", true);
            st.GetMethod("EnsureLoaded").Invoke(null, null);
            void Set(string prop, object v) { var p = st.GetProperty(prop); if (p != null) p.SetValue(null, v); else Log("YOK " + prop); }
            // Kullanıcının ini'sinden bağımsız sabit taban.
            Set("BaslikGecisAktif", false); Set("KirisBolgesiSiklastir", false); Set("TumKolonSiklastir", false); Set("Pafta100", false);
            foreach (var n in new[] { "AralikDengele", "NetAralikAktif", "GovdeMaxAralikAktif", "CirozIzGoster", "PerdeAlinDonati", "KareIcEtriye", "PerdeBagliKolonFiliz", "GovdeYatayMaxAktif", "BaslikMaxAralikAktif", "EtriyeFarkiTiple" })
                st.GetProperty(n)?.SetValue(null, false);
            foreach (string kv in (Environment.GetEnvironmentVariable("KS_OPT") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var a = kv.Split('='); double v = double.Parse(a[1], CultureInfo.InvariantCulture);
                switch (a[0])
                {
                    case "dengele": Set("AralikDengele", v > 0); break;
                    case "net": Set("NetAralikAktif", true); Set("NetAralikCm", v); break;
                    case "govde": Set("GovdeMaxAralikAktif", true); Set("GovdeMaxAralikCm", v); break;
                    case "iz": Set("CirozIzGoster", v > 0); break;
                    case "alin": Set("PerdeAlinDonati", v > 0); break;
                    case "kare": Set("KareIcEtriye", v > 0); break;
                    case "filiz": Set("PerdeBagliKolonFiliz", v > 0); break;
                    case "yatay": Set("GovdeYatayMaxAktif", true); Set("GovdeYatayMaxCm", v); break;
                    case "baslik": Set("BaslikMaxAralikAktif", true); Set("BaslikMaxAralikCm", v); break;
                    case "etip": Set("EtriyeFarkiTiple", v > 0); break;
                    case "gecis": Set("BaslikGecisAktif", true); Set("BaslikGecisKatSayisi", (int)v); break;
                }
            }
            string st4 = Environment.GetEnvironmentVariable("KS_ST4");
            var parser = Activator.CreateInstance(asm.GetType("ST4AksCizCSharp.St4Parser"));
            var model = parser.GetType().GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { st4 });
            if (Environment.GetEnvironmentVariable("KS_FORM") == "1")
                using (var form = (Form)Activator.CreateInstance(asm.GetType("ST4PlanIdCiz.KolonDuseyForm"), true))
                {
                    form.Show(); Application.DoEvents();
                    using (var bmp = new SD.Bitmap(form.Width, form.Height))
                    { form.DrawToBitmap(bmp, new SD.Rectangle(0, 0, bmp.Width, bmp.Height)); bmp.Save(Out + "_form.png"); }
                    form.Close();
                }
            var manager = Activator.CreateInstance(mt, model);
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            bool kat = Environment.GetEnvironmentVariable("KS_KAT") == "1";
            using (doc.LockDocument())
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var btr = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                var m = mt.GetMethod("DrawKolonDuseyFromSt4", All);
                object ok = m.Invoke(manager, new object[] { Point3d.Origin, db, doc.Editor, tr, btr, st4, true, kat, false, null, null });
                Log("DRAW=" + ok);
                Dump(tr, btr);
                string kolEnv = Environment.GetEnvironmentVariable("KS_KOLON");
                if (!string.IsNullOrEmpty(kolEnv)) KolonKirisDokum(mt, manager, model, int.Parse(kolEnv));
                tr.Commit();
            }
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }

    public static void KirisLog(object beam, object poly, double zb, double zt)
    {
        var t = beam.GetType();
        Log("  KIRIS " + t.GetProperty("BeamId")?.GetValue(beam) + " wall=" + t.GetProperty("IsWallFlag")?.GetValue(beam)
            + " h=" + t.GetProperty("HeightCm")?.GetValue(beam) + " zb=" + F(zb) + " zt=" + F(zt));
    }

    static void KolonKirisDokum(Type mt, object manager, object model, int no)
    {
        model = mt.GetField("_model", All)?.GetValue(manager) ?? model;
        var floors = (System.Collections.IList)model.GetType().GetProperty("Floors").GetValue(model);
        var cols = (System.Collections.IList)model.GetType().GetProperty("Columns").GetValue(model);
        object col = null;
        foreach (var c in cols) if ((int)c.GetType().GetProperty("ColumnNo").GetValue(c) == no) { col = c; break; }
        if (col == null) { Log("KOLON yok " + no); return; }
        var fac = mt.GetField("_ntsDrawFactory", All).GetValue(manager);
        var hasCol = mt.GetMethod("HasColumnOnFloor", All);
        var getPoly = mt.GetMethod("GetColumnPolygonForTable", All);
        var each = mt.GetMethod("ForEachKolonBagliKiris", All);
        object poly = null;
        foreach (var fl in floors)
        {
            bool h = (bool)hasCol.Invoke(manager, new[] { fl, col });
            Log("KAT " + fl.GetType().GetProperty("ShortName")?.GetValue(fl) + " no=" + fl.GetType().GetProperty("FloorNo")?.GetValue(fl)
                + " elev=" + fl.GetType().GetProperty("ElevationM")?.GetValue(fl) + " kolon=" + h);
            if (h && poly == null) poly = getPoly.Invoke(manager, new[] { fl, col, 0.0, 0.0, fac });
        }
        if (poly == null) return;
        {
            var mb = mt.GetMethod("TryBuildKolonDuseyStoriesForFiliz", All);
            var ar = new object[] { col, null, null, null, null };
            Log("STORIES ok=" + mb.Invoke(manager, ar));
            foreach (var o in (System.Collections.IEnumerable)ar[1]) Log("  ST " + o.ToString().Replace("POLYGON", "P").Substring(0, Math.Min(60, o.ToString().Length)));
            foreach (var o in (System.Collections.IEnumerable)ar[2]) Log("  RUN " + o);
        }
        Log("AXIS=" + (mt.GetField("_axisService", All)?.GetValue(manager) != null) + " POLY=" + poly);
        var actT = each.GetParameters()[3].ParameterType;
        var args = actT.GetGenericArguments().Select((a, i) => System.Linq.Expressions.Expression.Parameter(a, "p" + i)).ToArray();
        var call = System.Linq.Expressions.Expression.Call(typeof(KdsProbe).GetMethod("KirisLog"),
            System.Linq.Expressions.Expression.Convert(args[0], typeof(object)), System.Linq.Expressions.Expression.Convert(args[1], typeof(object)), args[2], args[3]);
        var del = System.Linq.Expressions.Expression.Lambda(actT, call, args).Compile();
        foreach (var fl in floors)
        {
            var raw = (System.Collections.ICollection)mt.GetMethod("GetRawBeamsOnFloor", All).Invoke(manager, new object[] { (int)fl.GetType().GetProperty("FloorNo").GetValue(fl) });
            Log("RAW=" + raw.Count);
            var sap = Activator.CreateInstance(mt.GetMethod("CollectKolonSaplananKirisSpans", All).GetParameters()[3].ParameterType);
            mt.GetMethod("CollectKolonSaplananKirisSpans", All).Invoke(manager, new[] { fl, poly, null, sap });
            foreach (var o in (System.Collections.IEnumerable)sap) Log("  SAP " + o);
            Log("KAT " + fl.GetType().GetProperty("ShortName")?.GetValue(fl) + " kirisleri:");
            each.Invoke(manager, new[] { fl, poly, (object)false, del });
            each.Invoke(manager, new[] { fl, poly, (object)true, del });
        }
    }

    static void Dump(Transaction tr, BlockTableRecord btr)
    {
        var rows = new List<string>();
        var texts = new List<DBText>();
        string P(Point3d p) => F(p.X) + "," + F(p.Y);
        foreach (ObjectId id in btr)
        {
            var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
            string s = e.GetType().Name + "|" + e.Layer + "|" + e.ColorIndex;
            if (e is Line l) s += "|" + P(l.StartPoint) + "|" + P(l.EndPoint);
            else if (e is Polyline pl) for (int i = 0; i < pl.NumberOfVertices; i++) s += "|" + P(pl.GetPoint3dAt(i)) + ":" + F(pl.GetBulgeAt(i));
            else if (e is DBText t) { s += "|" + t.TextString + "|" + P(t.Position) + "|" + F(t.Height); texts.Add(t); }
            else if (e is MText mx) s += "|" + mx.Contents + "|" + P(mx.Location);
            else if (e is Dimension d) { try { var ex = d.GeometricExtents; s += "|" + P(ex.MinPoint) + "|" + P(ex.MaxPoint); } catch { } }
            rows.Add(s);
        }
        Log("IZ_PLINE=" + rows.Count(r => r.Contains("|CIROZ IZ (BEYKENT)|")) + " CIROZ_PLINE=" + rows.Count(r => r.Contains("|CIROZ (BEYKENT)|")));
        int k = 0;
        foreach (string pat in (Environment.GetEnvironmentVariable("KS_PNG") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            if (pat.StartsWith("#"))
            {
                var q = pat.Substring(1).Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                Png(tr, btr, q[0], q[1], q[2], q[3], Out + "_" + (++k) + ".png");
                continue;
            }
            var a = pat.Split('@'); double w = a.Length > 1 ? double.Parse(a[1], CultureInfo.InvariantCulture) : 260;
            var t = texts.Where(x => a[0].StartsWith("=") ? x.TextString == a[0].Substring(1) : x.TextString.Contains(a[0])).OrderBy(x => x.Position.Y).ThenBy(x => x.Position.X).FirstOrDefault();
            if (t == null) { Log("PNG yok: " + a[0]); continue; }
            Log("PNG " + a[0] + " -> " + t.TextString + " @" + P(t.Position));
            Png(tr, btr, t.Position.X + 30, t.Position.Y - w * 0.32, w, w * 0.8, Out + "_" + (++k) + ".png");
        }
        rows.Sort(StringComparer.Ordinal);
        File.WriteAllLines(Out + ".entities", rows);
        Log("ENTITIES=" + rows.Count + " SHA256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", rows)))));
    }

    static void Png(Transaction tr, BlockTableRecord btr, double cx, double cy, double w, double h, string file)
    {
        double x0 = cx - w / 2, x1 = cx + w / 2, y0 = cy - h / 2, y1 = cy + h / 2;
        double k = 2000.0 / w; int W = 2000, H = (int)(h * k);
        using (var bmp = new SD.Bitmap(W, H))
        using (var g = SD.Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SD.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(SD.Color.FromArgb(33, 40, 48));
            SD.PointF P(double x, double y) => new SD.PointF((float)((x - x0) * k), (float)((y1 - y) * k));
            SD.Color C(Entity e)
            {
                string l = e.Layer.ToUpperInvariant();
                if (l.StartsWith("CIROZ IZ")) return SD.Color.Orange;
                if (l.StartsWith("CIROZ")) return SD.Color.DeepSkyBlue;
                if (l.Contains("ETRIYE")) return SD.Color.DodgerBlue;
                if (l.Contains("YAZI")) return SD.Color.LightGreen;
                if (l.Contains("DONATI")) return e.ColorIndex == 1 ? SD.Color.Red : SD.Color.Cyan;
                if (l.Contains("OLCU")) return SD.Color.Brown;
                return SD.Color.Gray;
            }
            foreach (ObjectId id in btr)
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                if (ex.MaxPoint.X < x0 || ex.MinPoint.X > x1 || ex.MaxPoint.Y < y0 || ex.MinPoint.Y > y1) continue;
                bool iz = e.Layer.StartsWith("CIROZ IZ");
                using (var pen = new SD.Pen(C(e), iz ? 3f : 1.5f))
                {
                    if (iz) pen.DashStyle = SD.Drawing2D.DashStyle.Dash;
                    if (e is Line ln) g.DrawLine(pen, P(ln.StartPoint.X, ln.StartPoint.Y), P(ln.EndPoint.X, ln.EndPoint.Y));
                    else if (e is Polyline pl)
                    {
                        int n = pl.NumberOfVertices;
                        bool daire = pl.Closed && n == 2;
                        if (daire)
                        {
                            var a = pl.GetPoint2dAt(0); var b = pl.GetPoint2dAt(1);
                            double r = a.GetDistanceTo(b) / 2; var c = P((a.X + b.X) / 2 - r, (a.Y + b.Y) / 2 + r);
                            using (var br = new SD.SolidBrush(C(e))) g.FillEllipse(br, c.X, c.Y, (float)(2 * r * k), (float)(2 * r * k));
                        }
                        else
                            for (int i = 1; i < n + (pl.Closed ? 1 : 0); i++)
                            { var a = pl.GetPoint2dAt(i - 1); var b = pl.GetPoint2dAt(i % n); g.DrawLine(pen, P(a.X, a.Y), P(b.X, b.Y)); }
                    }
                    else if (e is DBText t)
                    {
                        float fh = Math.Max(6f, (float)(t.Height * k));
                        using (var f = new SD.Font("Arial", fh, SD.GraphicsUnit.Pixel))
                        using (var br = new SD.SolidBrush(C(e)))
                        {
                            var st = g.Save();
                            var o = P(t.Position.X, t.Position.Y);
                            g.TranslateTransform(o.X, o.Y); g.RotateTransform((float)(-t.Rotation * 180 / Math.PI));
                            g.DrawString(t.TextString, f, br, 0, -fh * 1.15f);
                            g.Restore(st);
                        }
                    }
                }
            }
            bmp.Save(file, SD.Imaging.ImageFormat.Png);
        }
    }
}
