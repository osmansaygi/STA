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

public class CirozProbe
{
    const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static string Out => Environment.GetEnvironmentVariable("KC_OUT");
    static void Log(string t) => File.AppendAllText(Out + ".txt", t + Environment.NewLine);
    static string F(double v) => v.ToString("F4", CultureInfo.InvariantCulture);

    [CommandMethod("KC_TEST")]
    public static void Run()
    {
        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().Last(a => a.GetName().Name.StartsWith("ST4_Plan_ID_Ciz"));
            Log("Plan=" + asm.Location);
            var mt = asm.GetType("ST4PlanIdCiz.PlanIdDrawingManager", true);
            asm.GetType("ST4PlanIdCiz.CommandEntry").GetMethod("ConfigureNtsNextGenOverlay", All)?.Invoke(null, null);
            string st4 = Environment.GetEnvironmentVariable("KC_ST4");
            bool ciroz = Environment.GetEnvironmentVariable("KC_CIROZ") == "1";
            var parser = Activator.CreateInstance(asm.GetType("ST4AksCizCSharp.St4Parser"));
            var model = parser.GetType().GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { st4 });
            var manager = Activator.CreateInstance(mt, model);
            var ot = asm.GetType("ST4PlanIdCiz.KirisAcilimSecenekleri", true);
            var opt = Activator.CreateInstance(ot, true);
            ot.GetField("Antetli").SetValue(opt, false);
            var fc = ot.GetField("CirozEkle");
            if (fc != null)
            {
                fc.SetValue(opt, ciroz);
                // Birim testleri
                var sir = mt.GetMethod("KirisCirozSiralari", All);
                string S(int n, double h, double d) => string.Join(",", (List<int>)sir.Invoke(null, new object[] { n, h, 5.0, d }));
                Log("SIRA 2gov h60=" + S(2, 60, 40) + " 6gov h60=" + S(6, 60, 40) + " 8gov h100=" + S(8, 100, 40) + " 8gov h100 d15=" + S(8, 100, 15) + " 4gov h70=" + S(4, 70, 40));
                var ad = mt.GetMethod("KirisCirozBoyunaAdet", All);
                Log("ADET ln410/40=" + ad.Invoke(null, new object[] { 410.0, 40.0 }) + " ln400/40=" + ad.Invoke(null, new object[] { 400.0, 40.0 }));
                if (Environment.GetEnvironmentVariable("KC_FORM") == "1")
                    using (var form = (Form)Activator.CreateInstance(asm.GetType("ST4PlanIdCiz.KirisAcilimForm"), All, null, new[] { model }, null))
                    {
                        var ft = form.GetType();
                        ((CheckBox)ft.GetField("_ciroz", All).GetValue(form)).Checked = true;
                        form.Show(); Application.DoEvents();
                        using (var bmp = new SD.Bitmap(form.Width, form.Height))
                        { form.DrawToBitmap(bmp, new SD.Rectangle(0, 0, bmp.Width, bmp.Height)); bmp.Save(Out + "_form.png"); }
                        form.Close();
                    }
            }
            var doc = AcApp.DocumentManager.MdiActiveDocument;
            bool ok = (bool)mt.GetMethod("DrawKirisAcilimlariSecenekli", All).Invoke(manager, new object[] { doc.Database, doc.Editor, Point3d.Origin, st4, opt });
            Log("DRAW=" + ok);
            Dump(doc.Database);
            Log("COMPLETE");
        }
        catch (System.Exception ex) { Log("FAIL " + ex); }
    }

    static void Dump(Database db)
    {
        var rows = new List<string>();
        var ents = new List<Entity>();
        using (var tr = db.TransactionManager.StartTransaction())
        {
            string P(Point3d p) => F(p.X) + "," + F(p.Y);
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                string s = e.GetType().Name + "|" + e.Layer + "|" + e.ColorIndex;
                if (e is Line l) s += "|" + P(l.StartPoint) + "|" + P(l.EndPoint);
                else if (e is Polyline pl) for (int i = 0; i < pl.NumberOfVertices; i++) s += "|" + P(pl.GetPoint3dAt(i)) + ":" + F(pl.GetBulgeAt(i));
                else if (e is DBText t) s += "|" + t.TextString + "|" + P(t.Position) + "|" + F(t.Height);
                else if (e is MText m) s += "|" + m.Contents + "|" + P(m.Location);
                else if (e is RotatedDimension d) s += "|" + P(d.XLine1Point) + "|" + P(d.XLine2Point) + "|" + P(d.DimLinePoint);
                rows.Add(s);
            }
            var texts = new List<DBText>();
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
                if (tr.GetObject(id, OpenMode.ForRead) is DBText t && t.TextString.Contains("ÇİROZ")) texts.Add(t);
            int nCiz = rows.Count(r => r.Contains("|CIROZ (BEYKENT)|"));
            Log("CIROZ_YAZI=" + texts.Count + " CIROZ_PLINE=" + nCiz);
            foreach (var t in texts.Take(40)) Log("  " + t.TextString + " @" + F(t.Position.X) + "," + F(t.Position.Y));
            // PNG: ilk görünüş çiroz etiketi ve ilk kesit çirozu çevresi
            var gor = texts.FirstOrDefault(t => t.TextString.Contains("L="));
            var kes = texts.FirstOrDefault(t => !t.TextString.Contains("L="));
            if (gor != null) Png(tr, db, gor.Position.X, gor.Position.Y + 60, 900, 360, Out + "_gorunus.png");
            if (kes != null) Png(tr, db, kes.Position.X, kes.Position.Y + double.Parse(Environment.GetEnvironmentVariable("KC_KDY") ?? "330", CultureInfo.InvariantCulture), 200, 200, Out + "_kesit.png");
            tr.Commit();
        }
        rows.Sort(StringComparer.Ordinal);
        File.WriteAllLines(Out + ".entities", rows);
        Log("ENTITIES=" + rows.Count + " SHA256=" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", rows)))));
    }

    static void Png(Transaction tr, Database db, double cx, double cy, double w, double h, string file)
    {
        double x0 = cx - w / 2, x1 = cx + w / 2, y0 = cy - h / 2, y1 = cy + h / 2;
        double k = 2000.0 / w; int W = 2000, H = (int)(h * k);
        using (var bmp = new SD.Bitmap(W, H))
        using (var g = SD.Graphics.FromImage(bmp))
        {
            g.Clear(SD.Color.FromArgb(33, 40, 48));
            SD.PointF P(double x, double y) => new SD.PointF((float)((x - x0) * k), (float)((y1 - y) * k));
            SD.Color C(Entity e)
            {
                string l = e.Layer.ToUpperInvariant();
                if (l.StartsWith("CIROZ")) return SD.Color.OrangeRed;
                if (l.Contains("ETRIYE")) return SD.Color.DodgerBlue;
                if (l.Contains("YAZI")) return SD.Color.LightGreen;
                if (l.Contains("DONATI")) return SD.Color.Cyan;
                if (l.Contains("KIRIS")) return SD.Color.Yellow;
                if (l.Contains("OLCU")) return SD.Color.Brown;
                return SD.Color.Gray;
            }
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                var e = (Entity)tr.GetObject(id, OpenMode.ForRead);
                Extents3d ex; try { ex = e.GeometricExtents; } catch { continue; }
                if (ex.MaxPoint.X < x0 || ex.MinPoint.X > x1 || ex.MaxPoint.Y < y0 || ex.MinPoint.Y > y1) continue;
                using (var pen = new SD.Pen(C(e), e.Layer.StartsWith("CIROZ") ? 3f : 1.5f))
                {
                    if (e is Line ln) g.DrawLine(pen, P(ln.StartPoint.X, ln.StartPoint.Y), P(ln.EndPoint.X, ln.EndPoint.Y));
                    else if (e is Polyline pl)
                        for (int i = 1; i < pl.NumberOfVertices + (pl.Closed ? 1 : 0); i++)
                        { var a = pl.GetPoint2dAt(i - 1); var b = pl.GetPoint2dAt(i % pl.NumberOfVertices); g.DrawLine(pen, P(a.X, a.Y), P(b.X, b.Y)); }
                    else if (e is Circle c) g.DrawEllipse(pen, P(c.Center.X - c.Radius, c.Center.Y + c.Radius).X, P(c.Center.X - c.Radius, c.Center.Y + c.Radius).Y, (float)(2 * c.Radius * k), (float)(2 * c.Radius * k));
                    else if (e is DBText t)
                    {
                        float fh = Math.Max(6f, (float)(t.Height * k));
                        using (var f = new SD.Font("Arial", fh, SD.GraphicsUnit.Pixel))
                        using (var br = new SD.SolidBrush(C(e)))
                            g.DrawString(t.TextString, f, br, P(ex.MinPoint.X, ex.MaxPoint.Y));
                    }
                }
            }
            bmp.Save(file, SD.Imaging.ImageFormat.Png);
        }
    }
}
