using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using RaporBirlestir;

[assembly: CommandClass(typeof(RaporBirlestirAcad.Komutlar))]

namespace RaporBirlestirAcad
{
    /// <summary>
    /// RBMETINDEGISTIR: açık çizimdeki blok adını değiştirir ve RB_HEDEF yoluna kaydeder.
    /// Parametreler ortam değişkenlerinden: RB_ESKI, RB_YENI, RB_HEDEF, RB_RAPOR (satırlar: DEGISTI/UYARI/KAYDEDILDI, sekmeyle ayrılmış).
    /// Kurallar <see cref="BlokAdiKurali"/> ile PDF tarafıyla aynı; tek başına "A" (aks balonu, kesit adı) değişmez,
    /// yalnız "BLOK ADI" etiketinin sağındaki değer ve etiketi BLOK içeren öznitelik tek başına değişir.
    /// </summary>
    public class Komutlar
    {
        private sealed class Oge
        {
            public ObjectId Id;
            public string Duz;          // biçim kodsuz metin
            public double Cx, Cy, H;
            public bool Konumlu;
        }

        private StreamWriter _rapor;
        private string _eski, _yeni;

        [CommandMethod("RBMETINDEGISTIR", CommandFlags.Modal)]
        public void MetinDegistir()
        {
            _eski = Environment.GetEnvironmentVariable("RB_ESKI") ?? "";
            _yeni = Environment.GetEnvironmentVariable("RB_YENI") ?? "";
            var hedef = Environment.GetEnvironmentVariable("RB_HEDEF");
            var raporYolu = Environment.GetEnvironmentVariable("RB_RAPOR");
            using (_rapor = new StreamWriter(raporYolu ?? Path.Combine(Path.GetTempPath(), "rb_acad_rapor.txt"), false, new UTF8Encoding(false)))
            {
                try
                {
                    if (_eski.Length == 0 || _yeni.Length == 0 || string.IsNullOrEmpty(hedef)) throw new InvalidOperationException("RB_ESKI / RB_YENI / RB_HEDEF eksik");
                    var db = HostApplicationServices.WorkingDatabase;
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        foreach (ObjectId bid in bt)
                        {
                            var btr = (BlockTableRecord)tr.GetObject(bid, OpenMode.ForRead);
                            if (btr.IsFromExternalReference || btr.IsFromOverlayReference || btr.IsDependent) continue;
                            if (btr.IsAnonymous && btr.Name.StartsWith("*D", StringComparison.OrdinalIgnoreCase)) continue;   // ölçü blokları
                            try { BlokIsle(tr, btr); }
                            catch (System.Exception ex) { Yaz("UYARI", $"{btr.Name}: {ex.Message}"); }
                        }
                        tr.Commit();
                    }
                    try { db.SaveAs(hedef, db.OriginalFileVersion); }
                    catch (System.Exception ex)
                    {
                        Yaz("UYARI", $"özgün DWG sürümüyle kaydedilemedi ({ex.Message}), güncel sürümle kaydedildi");
                        db.SaveAs(hedef, DwgVersion.Current);
                    }
                    Yaz("KAYDEDILDI", hedef);
                }
                catch (System.Exception ex) { Yaz("UYARI", "HATA " + ex.Message); }
            }
        }

        private void Yaz(string tur, params string[] s)
        {
            _rapor.WriteLine(tur + "\t" + string.Join("\t", s.Select(x => (x ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '))));
            _rapor.Flush();
        }

        private static bool Esit(string s, string eski) => string.Equals((s ?? "").Trim(), eski, StringComparison.OrdinalIgnoreCase);

        private void BlokIsle(Transaction tr, BlockTableRecord btr)
        {
            // 1. konum için düz metinler (aynı satırda "BLOK ADI" etiketi + sağında tek başına değer)
            var ogeler = new List<Oge>();
            foreach (ObjectId id in btr)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                switch (ent)
                {
                    case AttributeDefinition: break;
                    case DBText t: ogeler.Add(OgeYap(id, t, t.TextString, t.Height)); break;
                    case MText m: ogeler.Add(OgeYap(id, m, m.Text, m.TextHeight)); break;
                    case Table: break;
                    case BlockReference br:
                        foreach (ObjectId aid in br.AttributeCollection)
                            if (tr.GetObject(aid, OpenMode.ForRead) is AttributeReference ar && !ar.Invisible)
                                ogeler.Add(OgeYap(aid, ar, ar.IsMTextAttribute ? ar.MTextAttribute.Text : ar.TextString, ar.Height));
                        break;
                }
            }
            if (Environment.GetEnvironmentVariable("RB_DOKUM") == "1")
                foreach (var o in ogeler)
                    if (o.Duz.IndexOf("BLOK", StringComparison.OrdinalIgnoreCase) >= 0 || Regex.IsMatch(o.Duz, @"(?<![\p{L}\p{N}])" + Regex.Escape(_eski) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase))
                        Yaz("ADAY", o.Duz, $"{o.Cx:F0},{o.Cy:F0} h={o.H:F1}", btr.Name);
            var tekBasina = new HashSet<ObjectId>();
            foreach (var e in ogeler.Where(x => x.Konumlu && BlokAdiKurali.EtiketMi(x.Duz)))
                foreach (var v in ogeler)
                {
                    if (v == e || !v.Konumlu || !Esit(v.Duz, _eski)) continue;
                    double h = Math.Max(e.H, v.H);
                    if (v.Cx > e.Cx && Math.Abs(v.Cy - e.Cy) <= 0.6 * h && v.Cx - e.Cx <= 80 * h) tekBasina.Add(v.Id);
                }

            // 2. değiştir
            foreach (ObjectId id in btr)
            {
                var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                if (ent == null) continue;
                try
                {
                    switch (ent)
                    {
                        case AttributeDefinition ad:
                            DegistirText(tr, ad, false);
                            break;
                        case DBText t:
                            DegistirText(tr, t, tekBasina.Contains(id));
                            break;
                        case MText m:
                            if (Alanli(m)) break;
                            var yeniM = MTextDegistir(m.Contents, tekBasina.Contains(id));
                            if (yeniM != null) { var eskiM = m.Text; m.UpgradeOpen(); m.Contents = yeniM; Yaz("DEGISTI", eskiM, m.Text); }
                            break;
                        case Table tb:
                            for (int r = 0; r < tb.Rows.Count; r++)
                                for (int c = 0; c < tb.Columns.Count; c++)
                                {
                                    string s;
                                    try { s = tb.Cells[r, c].TextString; } catch { continue; }
                                    if (string.IsNullOrEmpty(s)) continue;
                                    var yeniT = MTextDegistir(s, false);
                                    if (yeniT == null) continue;
                                    if (!tb.IsWriteEnabled) tb.UpgradeOpen();
                                    tb.Cells[r, c].TextString = yeniT;
                                    Yaz("DEGISTI", s, yeniT);
                                }
                            break;
                        case BlockReference br:
                            foreach (ObjectId aid in br.AttributeCollection)
                            {
                                if (tr.GetObject(aid, OpenMode.ForRead) is not AttributeReference ar || Alanli(ar)) continue;
                                bool tek = tekBasina.Contains(aid) || ((ar.Tag ?? "").IndexOf("BLOK", StringComparison.OrdinalIgnoreCase) >= 0 && Esit(ar.TextString, _eski));
                                if (ar.IsMTextAttribute)
                                {
                                    var mt = ar.MTextAttribute;
                                    var yeniA = MTextDegistir(mt.Contents, tek);
                                    if (yeniA == null) continue;
                                    var eskiA = mt.Text;
                                    ar.UpgradeOpen();
                                    mt.Contents = yeniA;
                                    ar.MTextAttribute = mt;
                                    ar.UpdateMTextAttribute();
                                    Yaz("DEGISTI", eskiA, mt.Text);
                                }
                                else DegistirText(tr, ar, tek);
                            }
                            break;
                        case Dimension d when !string.IsNullOrEmpty(d.DimensionText) && d.DimensionText != "<>":
                            var yeniD = MTextDegistir(d.DimensionText, false);
                            if (yeniD != null) { var eskiD = d.DimensionText; d.UpgradeOpen(); d.DimensionText = yeniD; Yaz("DEGISTI", eskiD, yeniD); }
                            break;
                        case MLeader ml when ml.ContentType == ContentType.MTextContent && ml.MText != null:
                            var mm = ml.MText;
                            var yeniL = MTextDegistir(mm.Contents, false);
                            if (yeniL == null) break;
                            var eskiL = mm.Text;
                            ml.UpgradeOpen();
                            mm.Contents = yeniL;
                            ml.MText = mm;
                            Yaz("DEGISTI", eskiL, mm.Text);
                            break;
                    }
                }
                catch (System.Exception ex) { Yaz("UYARI", $"{btr.Name} {ent.GetType().Name}: {ex.Message}"); }
            }
        }

        private static bool Alanli(DBObject o)
        {
            try { return o.HasFields; } catch { return false; }
        }

        private void DegistirText(Transaction tr, DBText t, bool tek)
        {
            if (Alanli(t)) return;
            var s = t.TextString;
            var yeni = BlokAdiKurali.Degistir(s, _eski, _yeni, out int n, tek);
            if (n == 0) return;
            t.UpgradeOpen();
            t.TextString = yeni;
            Yaz("DEGISTI", s, yeni);
        }

        /// <summary>MText içeriği (biçim kodlu). Tek başına değer: görünen metin eski addan ibaretse, biçim kodu dışındaki tek geçiş değişir.</summary>
        private string MTextDegistir(string icerik, bool tek)
        {
            if (string.IsNullOrEmpty(icerik)) return null;
            var yeni = BlokAdiKurali.Degistir(icerik, _eski, _yeni, out int n);
            if (n > 0) return yeni;
            if (!tek) return null;
            var rx = new Regex(@"(?<=^|[;}\s])" + Regex.Escape(_eski) + @"(?=$|[}\\\s])", RegexOptions.IgnoreCase);
            var ms = rx.Matches(icerik);
            if (ms.Count != 1) return null;
            var m = ms[0];
            return icerik[..m.Index] + BlokAdiKurali.Uydur(m.Value, _yeni) + icerik[(m.Index + m.Length)..];
        }

        private static Oge OgeYap(ObjectId id, Entity e, string duz, double h)
        {
            var o = new Oge { Id = id, Duz = duz ?? "", H = h > 0 ? h : 1 };
            try
            {
                var ext = e.GeometricExtents;
                o.Cx = (ext.MinPoint.X + ext.MaxPoint.X) / 2;
                o.Cy = (ext.MinPoint.Y + ext.MaxPoint.Y) / 2;
                o.Konumlu = true;
            }
            catch { }
            return o;
        }
    }
}
