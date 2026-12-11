// CEPHEISKELESI: bitmiş statik projeden (ST4) tek tuşla cephe iş iskelesi projesi — kat sorulur; plan, görünüş, kesit,
// eleman detayları, tip detaylar, notlar, kapak ("İSKELE PROJESİ") ve PDF hesap raporu üretilir.
// ISKELECIZ / ISKELEKESIT (elle sınır seçilen eski akış) ve KALIPISKELESI komutlarından bağımsızdır.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;
using Font = System.Drawing.Font;

[assembly: CommandClass(typeof(ST4PlanIdCiz.CepheIskelesiCommands))]

namespace ST4PlanIdCiz
{
    public sealed class CepheIskelesiCommands
    {
        private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

        /// <summary>Varsayılan kat: adı "1. NORMAL" olan kat; yoksa verilen (en geniş) kat.</summary>
        internal static int VarsayilanKat(List<(string Ad, double KotM, double AlanM2)> katlar, int yedek)
        {
            for (int i = 0; i < katlar.Count; i++)
            {
                string a = (katlar[i].Ad ?? "").Replace(" ", "").ToUpperInvariant();
                if (a.StartsWith("1.NORMAL", StringComparison.Ordinal) || a.StartsWith("1.NORMALKAT", StringComparison.Ordinal)) return i;
            }
            return yedek;
        }

        [CommandMethod("CEPHEISKELESI")]
        public void CepheIskelesi() => Calistir(true);

        /// <summary>Formsuz sürüm (betik / Core Console).</summary>
        [CommandMethod("-CEPHEISKELESI")]
        public void CepheIskelesiKomutSatiri() => Calistir(false);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string RaporYoluPencere(string varsayilan)
        {
            using (var dlg = new SaveFileDialog
            {
                Title = "Cephe iskelesi hesap raporunu kaydet",
                Filter = "PDF dosyası (*.pdf)|*.pdf",
                DefaultExt = "pdf", AddExtension = true, OverwritePrompt = true,
                InitialDirectory = Path.GetDirectoryName(varsayilan) ?? "",
                FileName = Path.GetFileName(varsayilan)
            })
            {
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
            }
        }

        /// <summary>Form ayrı yöntemde: acmgd türleri Core Console'da komut gövdesine yüklenmesin.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool FormSor(string st4Ad, List<(string Ad, double KotM, double AlanM2)> katlar, CepheIskelesiProje pr, out bool rapor)
        {
            rapor = true;
            using (var f = new CepheIskelesiForm(st4Ad, katlar))
            {
                if (AcApp.ShowModalDialog(f) != DialogResult.OK) return false;
                f.Aktar(pr);
                rapor = f.Rapor;
                return true;
            }
        }

        private static HashSet<ObjectId> ModelIdleri(Database db)
        {
            var s = new HashSet<ObjectId>();
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead)) s.Add(id);
                tr.Commit();
            }
            return s;
        }

        private static void Calistir(bool form)
        {
            if (!PlanLisans.EnsureOrWarn()) return;
            Document doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            Database db = doc.Database;
            try
            {
                string st4Path;
                if (form)
                {
                    if (!RememberedFilePrompt.TryPrompt(ed, "\nCEPHEISKELESI icin ST4 Dosyasi Secin",
                        "ST4 Dosyalari (*.st4)|*.st4|Tum Dosyalar (*.*)|*.*", RememberedFilePrompt.KindSt4, out st4Path))
                        return;
                }
                else
                {
                    PromptResult pr0 = ed.GetString(new PromptStringOptions("\nST4 dosya yolu: ") { AllowSpaces = true });
                    if (pr0.Status != PromptStatus.OK) return;
                    st4Path = (pr0.StringResult ?? "").Trim().Trim('"');
                }
                if (!File.Exists(st4Path)) { ed.WriteMessage("\nCEPHEISKELESI: ST4 dosyası bulunamadı: " + st4Path); return; }

                CommandEntry.ApplyStaDefaultDrawingDisplaySettings(doc);
                CommandEntry.ConfigureNtsNextGenOverlay();
                St4Model model = new St4Parser().Parse(st4Path);
                GprYapiAksLabels.TryMergeFromGprBesideSt4(st4Path, model);
                if (model.Floors.Count == 0) { ed.WriteMessage("\nCEPHEISKELESI: ST4 dosyasında kat bulunamadı."); return; }
                var manager = new PlanIdDrawingManager(model);
                List<(string Ad, double KotM, double AlanM2)> katlar = manager.CiKatListesi();

                var pr = new CepheIskelesiProje { St4Path = st4Path };
                foreach (var k in katlar) pr.Katlar.Add(new CiKatBilgi { Ad = k.Ad, KotM = k.KotM });
                bool rapor = true;
                if (form)
                {
                    ProjeKartiBaglanti.GecerliSt4 = st4Path;   // form statik proje DWG'sini karttan önerir
                    if (!FormSor(Path.GetFileName(st4Path), katlar, pr, out rapor)) return;
                }
                else
                {
                    int enGenis = 0;
                    for (int i = 1; i < katlar.Count; i++) if (katlar[i].AlanM2 > katlar[enGenis].AlanM2 + 1.0) enGenis = i;
                    enGenis = VarsayilanKat(katlar, enGenis);
                    for (int i = 0; i < katlar.Count; i++)
                        ed.WriteMessage(string.Format(Tr, "\n  {0}. {1}  kot {2:+0.00;-0.00}  alan {3:0} m²", i + 1, katlar[i].Ad, katlar[i].KotM, katlar[i].AlanM2));
                    PromptIntegerResult ir = ed.GetInteger(new PromptIntegerOptions("\nİskele hangi kata göre çizilsin (kat no) <" + (enGenis + 1) + ">: ") { AllowNone = true, LowerLimit = 1, UpperLimit = katlar.Count });
                    if (ir.Status != PromptStatus.OK && ir.Status != PromptStatus.None) return;
                    pr.KatIndex = ir.Status == PromptStatus.OK ? ir.Value - 1 : enGenis;
                    double ust = katlar.Max(k => k.KotM);
                    PromptDoubleResult zr = ed.GetDouble(new PromptDoubleOptions("\nZemin (iskele taban) kotu, m <0.00>: ") { AllowNone = true });
                    if (zr.Status != PromptStatus.OK && zr.Status != PromptStatus.None) return;
                    pr.ZeminKotM = zr.Status == PromptStatus.OK ? zr.Value : 0.0;
                    PromptDoubleResult ur = ed.GetDouble(new PromptDoubleOptions(string.Format(CultureInfo.InvariantCulture, "\nBina üst kotu, m <{0:0.00}>: ", ust)) { AllowNone = true });
                    if (ur.Status != PromptStatus.OK && ur.Status != PromptStatus.None) return;
                    pr.UstKotM = ur.Status == PromptStatus.OK ? ur.Value : ust;
                    var so = new PromptKeywordOptions("\nKat sınırını çizimdeki kapalı çizgilerden seç [Evet/Hayir] <Hayir>: ") { AllowNone = true };
                    so.Keywords.Add("Evet"); so.Keywords.Add("Hayir");
                    PromptResult sr = ed.GetKeywords(so);
                    if (sr.Status != PromptStatus.OK && sr.Status != PromptStatus.None) return;
                    pr.SinirCizimden = sr.Status == PromptStatus.OK && sr.StringResult == "Evet";
                    PromptResult dr = ed.GetString(new PromptStringOptions("\nStatik proje DWG yolu - kat planı, akslar ve kapak buradan alınır (boş = ST4'ten çiz, kapak yok): ") { AllowSpaces = true });
                    if (dr.Status != PromptStatus.OK && dr.Status != PromptStatus.None) return;
                    string sd = (dr.StringResult ?? "").Trim().Trim('"');
                    pr.StatikDwg = string.IsNullOrWhiteSpace(sd) ? null : sd;
                    var ao = new PromptKeywordOptions("\nAkslar çizilsin mi [Evet/Hayir] <Evet>: ") { AllowNone = true };
                    ao.Keywords.Add("Evet"); ao.Keywords.Add("Hayir");
                    PromptResult ar = ed.GetKeywords(ao);
                    if (ar.Status != PromptStatus.OK && ar.Status != PromptStatus.None) return;
                    pr.AksCiz = !(ar.Status == PromptStatus.OK && ar.StringResult == "Hayir");
                }
                pr.KatIndex = Math.Max(0, Math.Min(katlar.Count - 1, pr.KatIndex));
                pr.KatAdi = katlar[pr.KatIndex].Ad;
                pr.YukseklikM = Math.Max(2.0, pr.UstKotM - pr.ZeminKotM);
                pr.Ayar.AciklikM = pr.PlanAyar.AciklikCm / 100.0;
                pr.Ayar.GenislikM = pr.PlanAyar.GenCm / 100.0;
                pr.Ayar.CepheMesafeMinCm = pr.PlanAyar.MinCm; pr.Ayar.CepheMesafeMaksCm = pr.PlanAyar.MaksCm;
                pr.Ayar.ServisYukKnM2 = CiAyar.SinifYuku(pr.Ayar.YukSinifi);

                // --- Kat sınırı ---
                Geometry bina; double offX = 0, offY = 0;
                HashSet<ObjectId> once = null; Extents3d? ekKutu = null;
                if (pr.SinirCizimden)
                {
                    var filtre = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LWPOLYLINE") });
                    PromptSelectionResult ss = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = "\nBina / blok sınırlarını (kapalı çizgiler) seçin: " }, filtre);
                    if (ss.Status != PromptStatus.OK) return;
                    ObjectId[] secilen = ss.Value.GetObjectIds();
                    bina = CepheIskelesiCizim.CizimdenBina(db, secilen);
                    if (bina == null || bina.IsEmpty) { ed.WriteMessage("\nCEPHEISKELESI: Seçilen çizgilerden kapalı bir sınır kurulamadı."); return; }
                    Envelope env = bina.EnvelopeInternal;
                    ekKutu = new Extents3d(new Point3d(env.MinX, env.MinY, 0), new Point3d(env.MaxX, env.MaxY, 0));
                    pr.KatAdi = "";
                }
                else
                {
                    bina = manager.CiKatBirlesimi(pr.KatIndex, out double bazX, out double bazY);
                    if (bina == null || bina.IsEmpty) { ed.WriteMessage("\nCEPHEISKELESI: " + pr.KatAdi + " katında eleman bulunamadı."); return; }
                    PromptPointResult ins = ed.GetPoint(new PromptPointOptions("\nCEPHEISKELESI: Paftanın sol-alt köşesi: ") { AllowNone = false });
                    if (ins.Status != PromptStatus.OK) return;
                    var nokta = new Point3d(ins.Value.X + 700.0, ins.Value.Y + 700.0, 0);
                    offX = nokta.X - bazX; offY = nokta.Y - bazY;
                    once = ModelIdleri(db);
                    // Kat planı: statik proje DWG'si verildiyse oradan (merdiven, boşluk, akslar aynen); olmazsa ST4'ten.
                    bool statikPlan = false;
                    if (!string.IsNullOrWhiteSpace(pr.StatikDwg) && File.Exists(pr.StatikDwg))
                    {
                        PlanIdDrawingManager.KiStatikAks sv = PlanIdDrawingManager.KiStatikAksAc(pr.StatikDwg, out string shata);
                        if (sv == null) pr.Uyarilar.Add("Kat planı ST4'ten çizildi: " + (shata ?? "statik DWG'de aks katmanı / kalıp planı başlığı bulunamadı") + ".");
                        else
                            using (sv)
                            {
                                statikPlan = manager.CiStatikPlanKopyala(db, sv, pr.KatIndex, offX, offY, pr.AksCiz, out string sbilgi);
                                if (statikPlan) pr.Bilgiler.Add("Kat planı statik projeden: " + sbilgi);
                                if (statikPlan)
                                {
                                    var yeni = ModelIdleri(db); yeni.ExceptWith(once);
                                    Geometry sb = CepheIskelesiCizim.StatikBina(db, yeni, offX, offY, bina, out string snot);
                                    if (sb != null && !sb.IsEmpty) { bina = sb; pr.Bilgiler.Add("İskele sınırı statik projedeki " + (string.IsNullOrEmpty(snot) ? "taşıyıcı çizgilerden" : snot) + " kuruldu."); }
                                    else pr.Uyarilar.Add("İskele sınırı ST4'ten kuruldu: " + snot + ".");
                                }
                                else pr.Uyarilar.Add("Kat planı ST4'ten çizildi: " + sbilgi + ".");
                            }
                    }
                    if (!statikPlan) manager.CiAltlikCiz(db, ed, nokta, st4Path, pr.KatIndex, pr.AksCiz);
                }

                // --- Yerleşim + hesap ---
                pr.Plan = CepheIskelesiGeometri.Kur(bina, pr.PlanAyar);
                pr.Uyarilar.AddRange(pr.Plan.Uyarilar);
                if (pr.Plan.Dikmeler.Count == 0) { ed.WriteMessage("\nCEPHEISKELESI: İskele yerleşimi kurulamadı. " + string.Join(" ", pr.Uyarilar)); return; }
                if (once != null)
                {
                    var altlik = ModelIdleri(db); altlik.ExceptWith(once);
                    CepheIskelesiCizim.AksUzaklastir(db, altlik, pr.Plan, offX, offY);
                }
                pr.Ayar.AnkrajKotlariM = pr.AnkrajModelKotlariM();
                pr.Hesap = CepheIskelesiHesap.Sec(pr.YukseklikM, pr.Ayar, out pr.Tip1Denemesi);
                foreach (string n in pr.Hesap.Notlar) (n.StartsWith("UYARI") ? pr.Uyarilar : pr.Bilgiler).Add(n);

                if (!CepheIskelesiCizim.Ciz(manager, db, ed, pr, offX, offY, once, ekKutu, out Extents3d pafta))
                { ed.WriteMessage("\nCEPHEISKELESI: Pafta çizilemedi."); return; }

                string projeAdi = null;
                // --- Kapak ---
                if (!string.IsNullOrWhiteSpace(pr.StatikDwg))
                {
                    if (!File.Exists(pr.StatikDwg)) pr.Uyarilar.Add("Kapak: statik proje DWG'si bulunamadı: " + pr.StatikDwg);
                    else
                    {
                        // Kapak için yalnız DWG veritabanı gerekir (aks katmanı aranmaz).
                        PlanIdDrawingManager.KiStatikAks v = null; string hata = null;
                        projeAdi = null;
                        try
                        {
                            v = new PlanIdDrawingManager.KiStatikAks { Yol = pr.StatikDwg, Db = new Database(false, true) };
                            v.Db.ReadDwgFile(pr.StatikDwg, FileOpenMode.OpenForReadAndAllShare, true, "");
                            v.Db.CloseInput(true);
                        }
                        catch (System.Exception ex) { hata = ex.Message; try { v?.Dispose(); } catch { } v = null; }
                        if (v == null) pr.Uyarilar.Add("Kapak: statik proje DWG'si okunamadı: " + hata);
                        else
                            using (v)
                            {
                                projeAdi = CepheIskelesiCizim.KapakProjeAdi(v.Db);
                                if (PlanIdDrawingManager.KiStatikKapakKopyala(db, v, pafta.MinPoint.X - 50.0, pafta.MinPoint.Y, out string bilgi, "İSKELE PROJESİ"))
                                    pr.Bilgiler.Add("Kapak: " + bilgi);
                                else if (!string.IsNullOrEmpty(bilgi)) pr.Uyarilar.Add("Kapak: " + bilgi);
                            }
                    }
                }
                // --- Antet: proje adı + çizim tarihi ---
                if (string.IsNullOrWhiteSpace(projeAdi)) projeAdi = ProjeKartiBaglanti.ProjeAdi(pr.St4Path);   // kapak yoksa proje kartındaki yapı sahibi
                if (string.IsNullOrWhiteSpace(projeAdi) && !string.IsNullOrWhiteSpace(pr.St4Path)) projeAdi = Path.GetFileNameWithoutExtension(pr.St4Path);
                CepheIskelesiCizim.AntetDoldur(db, pafta, projeAdi);
                AcadDocumentViewUtil.ZoomExtentsWithoutNestedCommand(doc);

                CiHesapSonuc h = pr.Hesap;
                ed.WriteMessage(string.Format(Tr,
                    "\nCEPHEISKELESI: {0} — iskele yüksekliği {1:0.00} m ({2} platform katı), çevre {3:0.0} m, {4} dikme aksı, {5} ankraj aksı. Kesit takımı {6} (dikme {7}); en büyük kullanım {8:0.00} → {9}.",
                    string.IsNullOrEmpty(pr.KatAdi) ? "seçilen sınır" : pr.KatAdi, pr.UstCm / 100.0, pr.KatAdedi, pr.Plan.CevreM, pr.Plan.Dikmeler.Count, pr.Plan.AktifAnkrajlar(pr.Hesap.AnkrajAtlamali).Count,
                    h.Set.Ad, h.Set.Dikme.Ad, h.MaksOran, h.Yeterli ? "YETERLİ" : "YETERSİZ"));
                foreach (string b in pr.Bilgiler) ed.WriteMessage("\n  BİLGİ: " + b);
                foreach (string u in pr.Uyarilar) ed.WriteMessage("\n  UYARI: " + u);
#if AUTOCAD2027
                if (rapor)
                {
                    string pdf = Path.Combine(Path.GetDirectoryName(st4Path) ?? "", Path.GetFileNameWithoutExtension(st4Path) + "_ISKELE_HESAP_RAPORU.pdf");
                    if (form) pdf = RaporYoluPencere(pdf);
                    else
                    {
                        PromptResult yr = ed.GetString(new PromptStringOptions("\nCEPHEISKELESI: Hesap raporu kayıt yolu <" + pdf + ">: ") { AllowSpaces = true });
                        if (yr.Status != PromptStatus.OK) pdf = null;
                        else if (!string.IsNullOrWhiteSpace(yr.StringResult))
                        {
                            string y = yr.StringResult.Trim().Trim('"');
                            if (Directory.Exists(y)) y = Path.Combine(y, Path.GetFileName(pdf));
                            if (!y.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) y += ".pdf";
                            pdf = y;
                        }
                    }
                    if (pdf == null) { ed.WriteMessage("\nCEPHEISKELESI: Hesap raporu yazılmadı (kayıt yeri seçilmedi)."); return; }
                    try
                    {
                        CepheIskelesiRaporPdf.Uret(pdf, pr);
                        ed.WriteMessage("\nCEPHEISKELESI: Hesap raporu yazıldı: " + pdf);
                        if (form) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(pdf) { UseShellExecute = true }); } catch { } }
                    }
                    catch (IOException)
                    {
                        ed.WriteMessage("\nCEPHEISKELESI: Rapor yazılamadı; PDF açık olabilir, kapatıp komutu yineleyin: " + pdf);
                    }
                }
#endif
            }
            catch (System.Exception ex)
            {
                CommandEntry.WriteStaCommandError(ed, "CEPHEISKELESI", ex);
            }
        }
    }

    /// <summary>Cephe iskelesi ayarları: kat, kotlar, cepheden mesafe, yük sınıfı, kapak. Son değerler hatırlanır.</summary>
    internal sealed class CepheIskelesiForm : Beykent.Monolit.MonolitForm
    {
        private const string Anahtar = "cepheiskelesi";
        private readonly ComboBox _cbKat, _cbSinif;
        private readonly NumericUpDown _nZemin, _nUst, _nMin, _nMaks, _nAciklik;
        private readonly CheckBox _chkCizim, _chkAvlu, _chkKapak, _chkRapor, _chkAks;
        private readonly TextBox _txtStatik;
        private readonly Label _lblYuk;

        internal bool Rapor => _chkRapor.Checked;

        internal void Aktar(CepheIskelesiProje pr)
        {
            pr.KatIndex = Math.Max(0, _cbKat.SelectedIndex);
            pr.ZeminKotM = (double)_nZemin.Value; pr.UstKotM = (double)_nUst.Value;
            pr.PlanAyar.HedefCm = (double)_nMin.Value; pr.PlanAyar.MinCm = 10.0; pr.PlanAyar.MaksCm = Math.Max((double)_nMin.Value + 5.0, (double)_nMaks.Value);
            pr.PlanAyar.AciklikCm = (double)_nAciklik.Value;
            pr.PlanAyar.IcAvlu = _chkAvlu.Checked;
            pr.Ayar.YukSinifi = _cbSinif.SelectedIndex + 2;
            pr.SinirCizimden = _chkCizim.Checked;
            pr.AksCiz = _chkAks.Checked;
            pr.StatikDwg = _chkKapak.Checked && !string.IsNullOrWhiteSpace(_txtStatik.Text) ? _txtStatik.Text.Trim().Trim('"') : null;
        }

        internal CepheIskelesiForm(string st4Ad, List<(string Ad, double KotM, double AlanM2)> katlar)
        {
            PlanFormSettings k = PlanFormSettings.Load(Anahtar);
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            Text = "Cephe İskelesi Projesi";
            ClientSize = new Size(480, 546);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;

            int y = 14;
            Label Etiket(string metin, int top, bool kalin = false, int sol = 18, int gen = 260) => new Label
            {
                Text = metin, Left = sol, Top = top + 3, Width = gen, Height = 20, BackColor = Color.Transparent,
                Font = kalin ? new Font(Font, FontStyle.Bold) : Font
            };
            NumericUpDown Sayi(decimal deger, decimal min, decimal max, decimal adim, int ondalik, int top) => new NumericUpDown
            {
                Left = 300, Top = top, Width = 160, Minimum = min, Maximum = max, Increment = adim, DecimalPlaces = ondalik,
                Value = Math.Max(min, Math.Min(max, deger)), TextAlign = HorizontalAlignment.Right
            };

            Controls.Add(new Label { Text = st4Ad, Left = 18, Top = y, Width = 444, Height = 20, BackColor = Color.Transparent });
            y += 30;
            Controls.Add(Etiket("İSKELE HANGİ KATA GÖRE ÇİZİLSİN?", y, true, 18, 440)); y += 24;
            _cbKat = new ComboBox { Left = 18, Top = y, Width = 442, DropDownStyle = ComboBoxStyle.DropDownList };
            int enGenis = 0;
            for (int i = 0; i < katlar.Count; i++)
            {
                _cbKat.Items.Add(string.Format(tr, "{0}   (kot {1:+0.00;-0.00} m,  {2:N0} m²)", katlar[i].Ad, katlar[i].KotM, katlar[i].AlanM2));
                if (katlar[i].AlanM2 > katlar[enGenis].AlanM2 + 1.0) enGenis = i;
            }
            _cbKat.SelectedIndex = katlar.Count > 0 ? CepheIskelesiCommands.VarsayilanKat(katlar, enGenis) : -1;
            Controls.Add(_cbKat); y += 28;
            Controls.Add(new Label
            {
                Text = "En geniş kat seçili gelir. İskele, seçilen katın dış sınırını girinti-çıkıntıları sadeleştirerek ve dilatasyonlu blokları birleştirerek çevreler.",
                Left = 18, Top = y, Width = 444, Height = 34, BackColor = Color.Transparent
            });
            y += 38;
            _chkCizim = new CheckBox { Text = "Sınırı çizimden seçeceğim (sonradan birleştirilen projeler: kapalı çizgiler)", Left = 18, Top = y, Width = 444, Height = 22, BackColor = Color.Transparent, Checked = false };
            Controls.Add(_chkCizim); y += 24;
            _chkAvlu = new CheckBox { Text = "İç avlu / ışıklık cephelerine de iskele kur", Left = 18, Top = y, Width = 444, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("Avlu", true) };
            _chkAks = new CheckBox { Text = "Aksları çiz (aks çizgisi, balon ve aks ölçüleri)", Left = 18, Top = y + 24, Width = 444, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("Aks", true) };
            Controls.Add(_chkAks);
            Controls.Add(_chkAvlu); y += 56;

            double ustKot = katlar.Count > 0 ? katlar.Max(q => q.KotM) : 3.0;
            Controls.Add(Etiket("YÜKSEKLİK", y, true)); y += 24;
            Controls.Add(Etiket("Zemin (iskele taban) kotu (m)", y));
            _nZemin = Sayi(0m, -30m, 100m, 0.10m, 2, y); Controls.Add(_nZemin); y += 28;
            Controls.Add(Etiket("Bina üst kotu (m)", y));
            _nUst = Sayi((decimal)ustKot, -20m, 200m, 0.10m, 2, y); Controls.Add(_nUst); y += 28;
            _lblYuk = new Label { Left = 18, Top = y, Width = 444, Height = 34, BackColor = Color.Transparent };
            Controls.Add(_lblYuk); y += 38;

            Controls.Add(Etiket("YERLEŞİM VE YÜK", y, true)); y += 24;
            Controls.Add(Etiket("Cepheden mesafe - esas (cm)", y));
            _nMin = Sayi(k.Decimal("Hedef", 30m, 15m, 45m), 15m, 45m, 5m, 0, y); Controls.Add(_nMin); y += 28;
            Controls.Add(Etiket("Cepheden en çok mesafe (cm)", y));
            _nMaks = Sayi(k.Decimal("Maks", 50m, 25m, 80m), 25m, 80m, 5m, 0, y); Controls.Add(_nMaks); y += 28;
            Controls.Add(Etiket("En büyük dikme açıklığı (cm)", y));
            _nAciklik = Sayi(k.Decimal("Aciklik", 250m, 150m, 300m), 150m, 300m, 50m, 0, y); Controls.Add(_nAciklik); y += 28;
            Controls.Add(Etiket("Yük sınıfı (TS EN 12811-1)", y));
            _cbSinif = new ComboBox { Left = 300, Top = y, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            _cbSinif.Items.AddRange(new object[] { "2  (1,50 kN/m²)", "3  (2,00 kN/m²)", "4  (3,00 kN/m²)", "5  (4,50 kN/m²)", "6  (6,00 kN/m²)" });
            _cbSinif.SelectedIndex = Math.Max(0, Math.Min(4, (int)k.Decimal("Sinif", 4m, 2m, 6m) - 2));
            Controls.Add(_cbSinif); y += 34;

            _chkKapak = new CheckBox { Text = "Kat planı, akslar ve kapağı statik proje DWG'sinden al", Left = 18, Top = y, Width = 444, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("Kapak", false) };
            Controls.Add(_chkKapak); y += 24;
            _txtStatik = new TextBox { Left = 36, Top = y, Width = 382, Text = ProjeKartiBaglanti.StatikDwg(ProjeKartiBaglanti.GecerliSt4, k.Text("StatikDwg", "") ?? "") };
            var btn = new Button { Text = "...", Left = 424, Top = y - 1, Width = 38, Height = 24 };
            btn.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog { Title = "Statik proje DWG'si (kalıp planları ve kapak)", Filter = "AutoCAD çizimi (*.dwg)|*.dwg" })
                {
                    try { if (File.Exists(_txtStatik.Text)) dlg.InitialDirectory = Path.GetDirectoryName(_txtStatik.Text); } catch { }
                    if (dlg.ShowDialog(this) == DialogResult.OK) { _txtStatik.Text = dlg.FileName; _chkKapak.Checked = true; }
                }
            };
            Controls.Add(_txtStatik); Controls.Add(btn); y += 30;
            void KapakDurum() { _txtStatik.Enabled = btn.Enabled = _chkKapak.Checked; }
            _chkKapak.CheckedChanged += (s, e) => KapakDurum(); KapakDurum();
            _chkRapor = new CheckBox { Text = "PDF hesap raporu yaz", Left = 18, Top = y, Width = 444, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("Rapor", true) };
            Controls.Add(_chkRapor); y += 34;

            var ciz = new Button { Text = "Hazırla", Left = 272, Top = y, Width = 92, Height = 30 };
            var iptal = new Button { Text = "İptal", Left = 370, Top = y, Width = 92, Height = 30, DialogResult = DialogResult.Cancel };
            Controls.Add(ciz); Controls.Add(iptal);
            AcceptButton = ciz; CancelButton = iptal;
            ClientSize = new Size(480, y + 44);

            void YukseklikYaz()
            {
                double h = Math.Max(2.0, (double)(_nUst.Value - _nZemin.Value));
                var a = new CiAyar();
                int nk = CepheIskelesiHesap.KatAdedi(h, a);
                double ust = (a.AyarMiliCm + 50.0) / 100.0 + a.KatYukM * (nk - 1) + 1.0;
                _lblYuk.Text = string.Format(tr, "Bina yüksekliği {0:0.00} m → {1} platform katı (2,50 m arayla), iskele üstü zeminden {2:0.00} m. Kesit takımı yüksekliğe göre hesapla seçilir (Tip 1, yetmezse Tip 2).", h, nk, ust);
            }
            _nUst.ValueChanged += (s, e) => YukseklikYaz();
            _nZemin.ValueChanged += (s, e) => YukseklikYaz();
            YukseklikYaz();

            ciz.Click += (s, e) =>
            {
                if (_nUst.Value - _nZemin.Value < 2m)
                {
                    MessageBox.Show(this, "Bina üst kotu zemin kotundan en az 2 m yukarıda olmalıdır.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (_chkKapak.Checked && !File.Exists((_txtStatik.Text ?? "").Trim().Trim('"')))
                {
                    MessageBox.Show(this, "Statik proje DWG dosyası bulunamadı. Dosyayı seçin ya da kapak seçeneğini kaldırın.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                PlanFormSettings.Load(Anahtar).Set("Avlu", _chkAvlu.Checked).Set("Hedef", _nMin.Value).Set("Maks", _nMaks.Value).Set("Aciklik", _nAciklik.Value)
                    .Set("Sinif", (decimal)(_cbSinif.SelectedIndex + 2)).Set("Kapak", _chkKapak.Checked).Set("StatikDwg", _txtStatik.Text ?? "").Set("Rapor", _chkRapor.Checked).Set("Aks", _chkAks.Checked).Save();
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }
}
