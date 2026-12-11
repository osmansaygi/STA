using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.ApplicationServices.Core;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;

public class KatmanSmoke
{
    // Yardımcı NETLOAD edildikten sonra: katalogdan Yukle(db) çağırır, MERDIVEN katmanlarını listeler. Ara adımlar dosyaya eklenir.
    [CommandMethod("KM_TEST")]
    public static void Test()
    {
        var sonuc = Environment.GetEnvironmentVariable("KM_RESULT") ?? @"C:\Users\BEYKENT\Documents\CURSOR\Osman_donusum\tools\KatmanMerdiven20261126\km.txt";
        void Y(string m) => File.AppendAllText(sonuc, m + Environment.NewLine);
        try
        {
            Y("basla");
            var asm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetName().Name.StartsWith("ST4_Yardimci_2027"));
            Y("Yardimci: " + asm.GetName().Name);
            var uygula = asm.GetType("BeykentOrtak.BeykentStilUygula", true);
            var doc = Application.DocumentManager.MdiActiveDocument;
            var db = doc.Database;
            Y("db hazir");
            var onceki = HostApplicationServices.WorkingDatabase;
            HostApplicationServices.WorkingDatabase = db;
            object r;
            using (doc.LockDocument())
                r = uygula.GetMethod("Yukle", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { db });
            HostApplicationServices.WorkingDatabase = onceki;
            Y("Yukle: " + string.Join(" ", r.GetType().GetFields().Select(f => f.Name + "=" + f.GetValue(r))));
            using (var tr = db.TransactionManager.StartTransaction())
            {
                var lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                foreach (ObjectId id in lt)
                {
                    var l = (LayerTableRecord)tr.GetObject(id, OpenMode.ForRead);
                    if (l.Name.StartsWith("MERDIVEN")) Y($"{l.Name} | renk {l.Color.ColorIndex} | kalinlik {(int)l.LineWeight}");
                }
                tr.Commit();
            }
            Y("bitti");
        }
        catch (System.Exception ex) { Y("HATA " + ex); }
    }
}
