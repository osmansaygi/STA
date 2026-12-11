using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using BeykentOrtak;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using G = ST4Yardimci.GenelMetrajDemir;
using Sayfa = ST4Yardimci.GenelMetrajExcel.Sayfa;
using SdFont = System.Drawing.Font;
using SdPoint = System.Drawing.Point;
using SdSize = System.Drawing.Size;
using SdColor = System.Drawing.Color;

namespace ST4Yardimci
{
    /// <summary>
    /// GENELMETRAJ: metrajı çizilmiş projenin özeti.
    /// Demir: seçilen paftalardaki DONATIMETRAJ tablolarından antet adına göre kat kat, çap çap (GenelMetrajDemir).
    /// Beton/kalıp ve iş iskelesi: seçilen ST4'ten BETONKALIP ve KALIPISKELEMETRAJ çekirdekleriyle (aynı hesap, yeni hesap yok).
    /// Form önizleme, CAD'e tablo (BETONKALIP düzeni), Excel (.xlsx) dışa aktarım.
    /// </summary>
    internal static partial class GenelMetrajRunner
    {
        private static Durum _durum;

        // ---------------- komutlar ----------------

        public static void Run()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            string dwg = "";
            try { dwg = doc.Database.Filename ?? ""; } catch { }
            if (_durum == null || !string.Equals(_durum.DwgYolu, dwg, StringComparison.OrdinalIgnoreCase))
            {
                _durum = new Durum { DwgYolu = dwg };
                var ini = BaIni.Read(IniDosya);
                _durum.Kirilim = BaIni.Get(ini, "Kirilim", "1") == "1";
                string son = BaIni.Get(ini, "Proje", "");
                if (!string.IsNullOrEmpty(son) && File.Exists(son) && AyniKlasorAgaci(son, dwg)) St4Yukle(_durum, son);
            }
            while (true)
            {
                Islem islem;
                using (var f = new GenelMetrajForm(_durum))
                {
                    AcApp.ShowModalDialog(f);
                    islem = f.Sonuc;
                }
                KaydetIni();
                if (islem == Islem.PaftaSec)
                {
                    if (PaftaSec(doc, _durum, out var s)) { _durum.Antetler = s.Antetler; _durum.Uyarilar = s.Uyarilar; _durum.ToplamAtlandi = s.ToplamTabloAtlandi; }
                    continue;
                }
                if (islem == Islem.Ciz) NoktaSorVeCiz(doc, Tablolar(_durum, true), "GENELMETRAJ");
                return;
            }
        }

        /// <summary>-GENELMETRAJ: diyalogsuz (betik / Core Console). ST4 yolu (boş: yok), Excel yolu (boş: yok), pafta seçimi, yerleşim noktası.</summary>
        public static void RunKomutSatiri()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            var d = new Durum { CizOzet = true, CizDemir = true, CizAntet = true, CizBeton = true, CizIskele = true };
            try { d.DwgYolu = doc.Database.Filename ?? ""; } catch { }
            var p1 = ed.GetString(new PromptStringOptions("\nGENELMETRAJ: ST4 dosyası (boş: yok): ") { AllowSpaces = true });
            if (p1.Status != PromptStatus.OK) return;
            string st4 = (p1.StringResult ?? "").Trim().Trim('"');
            if (st4.Length > 0)
            {
                if (!File.Exists(st4)) { ed.WriteMessage("\nGENELMETRAJ: ST4 yok: {0}", st4); return; }
                St4Yukle(d, st4);
                if (d.St4Hata != null) ed.WriteMessage("\nGENELMETRAJ: {0}", d.St4Hata);
            }
            var p2 = ed.GetString(new PromptStringOptions("\nGENELMETRAJ: Excel (.xlsx) yolu (boş: yok): ") { AllowSpaces = true });
            if (p2.Status != PromptStatus.OK) return;
            string xlsx = (p2.StringResult ?? "").Trim().Trim('"');
            if (!PaftaSec(doc, d, out var s)) return;
            d.Antetler = s.Antetler; d.Uyarilar = s.Uyarilar; d.ToplamAtlandi = s.ToplamTabloAtlandi;
            foreach (var a in d.Antetler)
                ed.WriteMessage("\nGENELMETRAJ: [{0}] {1} | {2} | {3} kg", a.KatYazisi, a.Eleman, (a.Ad + " " + a.Benzer).Trim(), a.DemirToplam.ToString("0.00", Inv));
            foreach (string u in d.Uyarilar) ed.WriteMessage("\nGENELMETRAJ: {0}", u);
            if (xlsx.Length > 0)
            {
                try { ExcelYaz(d, xlsx); ed.WriteMessage("\nGENELMETRAJ: Excel yazıldı: {0}", xlsx); }
                catch (Exception ex) { ed.WriteMessage("\nGENELMETRAJ: Excel yazılamadı: {0}", ex.Message); }
            }
            NoktaSorVeCiz(doc, Tablolar(d, true), "GENELMETRAJ");
        }

        /// <summary>DONATIMETRAJ "Toplam metraj" kat kat seçeneği: paftaları seç → kat kat demir tablosu.</summary>
        public static void RunDemirKatKat()
        {
            Document doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            // Kat kodu (kapama perde detayı vb.) için son GENELMETRAJ ST4'ü, çizimle aynı proje ağacındaysa.
            var dk = new Durum();
            try
            {
                string son = BaIni.Get(BaIni.Read(IniDosya), "Proje", ""), dwg = doc.Database.Filename ?? "";
                if (!string.IsNullOrEmpty(son) && File.Exists(son) && AyniKlasorAgaci(son, dwg)) dk.KatKodu = KatKoduOku(son);
            }
            catch { }
            if (!PaftaSec(doc, dk, out var s)) return;
            if (s.Antetler.Count == 0)
            {
                doc.Editor.WriteMessage("\nDONATIMETRAJ: Seçimde antetli demir tablosu (çap özeti) bulunamadı. Antet kutularını ve demir tablolarını birlikte seçin.");
                return;
            }
            bool kirilim = BaIni.Get(BaIni.Read(IniDosya), "Kirilim", "1") == "1";
            var d = new Durum { Antetler = s.Antetler, Kirilim = kirilim, CizOzet = false, CizDemir = true };
            foreach (string u in s.Uyarilar) doc.Editor.WriteMessage("\nDONATIMETRAJ: " + u);
            NoktaSorVeCiz(doc, Tablolar(d, true), "DONATIMETRAJ");
        }

        private static void KaydetIni()
        {
            if (_durum == null) return;
            BaIni.Write(IniDosya, "Proje=" + (_durum.St4Yolu ?? ""), "Kirilim=" + (_durum.Kirilim ? "1" : "0"));
        }

        // ---------------- pafta seçimi ----------------

        private static bool PaftaSec(Document doc, Durum d, out G.Sonuc sonuc)
        {
            sonuc = null;
            Editor ed = doc.Editor;
            var peo = new PromptSelectionOptions
            {
                MessageForAdding = "\nMetrajı alınacak paftaları seçin (antet kutuları ve demir tabloları dahil; tümü için ALL): ",
                MessageForRemoval = "\nSeçimden çıkarın: ",
                AllowDuplicates = false,
                RejectObjectsOnLockedLayers = false
            };
            var filter = new SelectionFilter(new[]
            {
                new TypedValue((int)DxfCode.Operator, "<OR"),
                new TypedValue((int)DxfCode.Start, "TEXT"),
                new TypedValue((int)DxfCode.Start, "MTEXT"),
                new TypedValue((int)DxfCode.Operator, "<AND"),
                new TypedValue((int)DxfCode.Start, "LWPOLYLINE"),
                new TypedValue((int)DxfCode.LayerName, "*SheetView*,*IC ANTET*"),
                new TypedValue((int)DxfCode.Operator, "AND>"),
                new TypedValue((int)DxfCode.Operator, "OR>")
            });
            PromptSelectionResult psr = ed.GetSelection(peo, filter);
            if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
            {
                ed.WriteMessage("\nGENELMETRAJ: Seçim yok.");
                return false;
            }
            var yazilar = new List<G.Yazi>();
            var cer = new List<G.Cerceve>();
            using (doc.LockDocument())
            using (var tr = doc.Database.TransactionManager.StartTransaction())
            {
                foreach (SelectedObject so in psr.Value)
                {
                    if (so == null) continue;
                    var ent = tr.GetObject(so.ObjectId, OpenMode.ForRead) as Entity;
                    if (ent == null || ent.IsErased) continue;
                    if (ent is DBText t)
                        yazilar.Add(new G.Yazi { X = t.Position.X, Y = t.Position.Y, H = t.Height, S = t.TextString ?? "", Katman = t.Layer });
                    else if (ent is MText m)
                        yazilar.Add(new G.Yazi { X = m.Location.X, Y = m.Location.Y, H = m.TextHeight, S = DonatiAdetRunner.StripMText(m.Contents ?? "").Trim(), Katman = m.Layer });
                    else if (ent is Polyline pl && pl.NumberOfVertices >= 3)
                    {
                        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                        for (int i = 0; i < pl.NumberOfVertices; i++)
                        {
                            Point2d p = pl.GetPoint2dAt(i);
                            x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y);
                        }
                        cer.Add(new G.Cerceve { MinX = x0, MinY = y0, MaxX = x1, MaxY = y1, Dis = pl.Layer.IndexOf("SheetViewOut", StringComparison.OrdinalIgnoreCase) >= 0, Ic = pl.Layer.IndexOf("IC ANTET", StringComparison.OrdinalIgnoreCase) >= 0 });
                    }
                }
                tr.Commit();
            }
            if (d != null) { d.HamYazilar = yazilar; d.HamCerceveler = cer; }
            sonuc = G.Coz(yazilar, cer, d?.KatKodu);
            double kg = sonuc.Antetler.Sum(a => a.DemirToplam);
            ed.WriteMessage("\nGENELMETRAJ: {0} pafta çerçevesi, {1} antetten demir: {2} kg.{3}", cer.Count, sonuc.Antetler.Count, kg.ToString("0.00", Inv),
                sonuc.ToplamTabloAtlandi > 0 ? " TOPLAM DEMIR METRAJI tablosu sayılmadı." : "");
            return true;
        }

        // ---------------- CAD tablosu ----------------

        private const double SatirH = 20, YaziH = 10, BaslikH = 15, BaslikKutuH = 25, Bosluk = 10, TabloArasi = 40;

        private static void NoktaSorVeCiz(Document doc, List<Sayfa> sayfalar, string etiket)
        {
            Editor ed = doc.Editor;
            if (sayfalar.Count == 0) { ed.WriteMessage("\n{0}: Çizilecek tablo seçilmedi.", etiket); return; }
            var ppr = ed.GetPoint("\n" + etiket + ": Tablo yerleşim noktası (sol üst köşe 25 cm altında): ");
            if (ppr.Status != PromptStatus.OK) return;
            Point3d tik = ppr.Value.TransformBy(ed.CurrentUserCoordinateSystem);
            Database db = doc.Database;
            long ilk = db.Handseed.Value;
            using (doc.LockDocument())
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var ms = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                BeykentKatmanYukle.Ensure(tr, db, SehimTablosuRunner.LayerCizgi, 152, LineWeight.LineWeight030);
                BeykentKatmanYukle.Ensure(tr, db, SehimTablosuRunner.LayerBaslik, 1, LineWeight.LineWeight020);
                BeykentKatmanYukle.Ensure(tr, db, SehimTablosuRunner.LayerIsim, 2, LineWeight.LineWeight020);
                BeykentKatmanYukle.Ensure(tr, db, SehimTablosuRunner.LayerDeger, 3, LineWeight.LineWeight020);
                ObjectId stil = BeykentStilUygula.YaziStili(tr, db, BeykentStilAyar.YaziBeykent, false);
                var c = new SehimTablosuRunner.Cizici(tr, ms, stil);
                double y = tik.Y - 25;
                foreach (var s in sayfalar) y = TabloCiz(c, s, tik.X, y, tik.Z) - TabloArasi;
                tr.Commit();
            }
            BaPaftaOlcek.UygulaNokta(OlcekAnahtar, doc, ilk, tik);
            ed.WriteMessage("\n{0}: {1} tablo çizildi.", etiket, sayfalar.Count);
        }

        /// <summary>BETONKALIP düzeni: başlık kutusu, sütun başlığı kutusu, veri ızgarası. Dönüş: alt kenar Y.</summary>
        private static double TabloCiz(SehimTablosuRunner.Cizici c, Sayfa s, double x0, double y, double z)
        {
            var orta = TextVerticalMode.TextVerticalMid;
            int n = s.Sutunlar.Length;
            // ilk sütun en uzun ada göre (karakter ≈ 0,75 × boy), diğerleri eşit
            int enUzun = Math.Max(s.Sutunlar[0].Length, s.Satirlar.Select(r => Metin(r.Length > 0 ? r[0] : null).Length).DefaultIfEmpty(0).Max());
            double ilk = Math.Max(155, Math.Min(330, enUzun * 0.75 * YaziH + 14));
            // sayı sütunları eşit genişlikte; metin sütunları (pafta dökümünde KAT, ELEMAN) kendi içeriğine göre
            var kolGen = new double[n];
            var sayisal = new bool[n];
            double deger = 70;
            for (int i = 1; i < n; i++)
            {
                int col = i;
                // uzun sütun başlığı iki satıra bölünür; genişliği yarısıyla hesaplanır
                int baslik = s.Sutunlar[col].Contains(" ") ? (s.Sutunlar[col].Length + 1) / 2 + 2 : s.Sutunlar[col].Length;
                int u = Math.Max(baslik, s.Satirlar.Select(r => Metin(col < r.Length ? r[col] : null).Length).DefaultIfEmpty(0).Max());
                kolGen[i] = Math.Max(70, Math.Min(330, u * 0.75 * YaziH + 14));
                sayisal[i] = s.Satirlar.All(r => col >= r.Length || r[col] == null || r[col] is double);
                if (sayisal[i]) deger = Math.Max(deger, kolGen[i]);
            }
            double[] kol = new double[n + 1];
            kol[0] = 0; kol[1] = ilk;
            for (int i = 2; i <= n; i++) kol[i] = kol[i - 1] + (sayisal[i - 1] ? deger : kolGen[i - 1]);
            double w = kol[n];
            double Boy(string t, double gen, double boy) => string.IsNullOrEmpty(t) ? boy : Math.Max(5, Math.Min(boy, (gen - 6) / (t.Length * 0.75)));

            c.Kutu(x0, y - BaslikKutuH, x0 + w, y, z);
            c.Yazi(x0 + w / 2, y - BaslikKutuH / 2, z, s.Baslik, Boy(s.Baslik, w, BaslikH), TextHorizontalMode.TextCenter, orta, SehimTablosuRunner.LayerBaslik);
            y -= BaslikKutuH + Bosluk;

            // sütun başlığı (uzun başlık iki satıra)
            double hh = Enumerable.Range(0, n).Any(i => s.Sutunlar[i].Length * 0.75 * YaziH > kol[i + 1] - kol[i] - 6 && s.Sutunlar[i].Contains(" ")) ? 2 * SatirH : SatirH;
            c.Kutu(x0, y - hh, x0 + w, y, z);
            for (int i = 1; i < n; i++) c.Cizgi(x0 + kol[i], y - hh, x0 + kol[i], y, z, SehimTablosuRunner.LayerCizgi);
            for (int i = 0; i < n; i++)
            {
                string t = s.Sutunlar[i];
                double gen = kol[i + 1] - kol[i], cx = x0 + (kol[i] + kol[i + 1]) / 2;
                if (hh > SatirH && t.Length * 0.75 * YaziH > gen - 6 && t.Contains(" "))
                {
                    int k = t.LastIndexOf(' ', Math.Min(t.Length - 1, t.Length / 2 + 4));
                    if (k <= 0) k = t.IndexOf(' ');
                    string a = t.Substring(0, k), b = t.Substring(k + 1);
                    c.Yazi(cx, y - SatirH / 2 - 2, z, a, Boy(a, gen, YaziH), TextHorizontalMode.TextCenter, orta, SehimTablosuRunner.LayerBaslik);
                    c.Yazi(cx, y - 1.5 * SatirH + 2, z, b, Boy(b, gen, YaziH), TextHorizontalMode.TextCenter, orta, SehimTablosuRunner.LayerBaslik);
                }
                else c.Yazi(cx, y - hh / 2, z, t, Boy(t, gen, YaziH), TextHorizontalMode.TextCenter, orta, SehimTablosuRunner.LayerBaslik);
            }
            y -= hh + Bosluk;

            if (s.Satirlar.Count == 0) return y + Bosluk;
            double ust = y, alt = ust - s.Satirlar.Count * SatirH;
            c.Kutu(x0, alt, x0 + w, ust, z);
            for (int i = 1; i < n; i++) c.Cizgi(x0 + kol[i], alt, x0 + kol[i], ust, z, SehimTablosuRunner.LayerCizgi);
            for (int r = 0; r < s.Satirlar.Count; r++)
            {
                double ys = ust - r * SatirH;
                if (r > 0) c.Cizgi(x0, ys, x0 + w, ys, z, SehimTablosuRunner.LayerCizgi);
                var row = s.Satirlar[r];
                bool kalin = s.Kalin.Contains(r);
                for (int i = 0; i < n && i < row.Length; i++)
                {
                    string t = Metin(row[i]);
                    if (t.Length == 0) continue;
                    double gen = kol[i + 1] - kol[i];
                    if (i == 0) c.Yazi(x0 + 4, ys - SatirH / 2, z, t, Boy(t, gen, YaziH), TextHorizontalMode.TextLeft, orta, kalin ? SehimTablosuRunner.LayerBaslik : SehimTablosuRunner.LayerIsim);
                    else c.Yazi(x0 + (kol[i] + kol[i + 1]) / 2, ys - SatirH / 2, z, t, Boy(t, gen, YaziH), TextHorizontalMode.TextCenter, orta, SehimTablosuRunner.LayerDeger);
                }
            }
            return alt;
        }
    }
}
