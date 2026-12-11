// KALIPISKELESI: ST4 projesinden kalıp ve kalıp iskelesi (dikme sistemi) paftası + PDF hesap raporu.
// Cephe iş iskelesi (ISKELECIZ) ve kalıp iskele metrajı (KALIPISKELEMETRAJ) komutlarından bağımsızdır.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Font = System.Drawing.Font;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using ST4AksCizCSharp;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using AcCore = Autodesk.AutoCAD.ApplicationServices.Core.Application;

[assembly: CommandClass(typeof(ST4PlanIdCiz.KalipIskelesiCommands))]

namespace ST4PlanIdCiz
{
    public sealed class KalipIskelesiCommands
    {
        [CommandMethod("KALIPISKELESI")]
        public void KalipIskelesi() => Calistir(true);

        /// <summary>Formsuz sürüm (betik / Core Console): ST4 yolu, sistem (E/A) ve yerleşim noktası komut satırından.</summary>
        [CommandMethod("-KALIPISKELESI")]
        public void KalipIskelesiKomutSatiri() => Calistir(false);

        /// <summary>Form ayrı yöntemde: acmgd (pencereli AutoCAD) türleri Core Console'da komut gövdesine yüklenmesin.</summary>
        /// <summary>Form modunda rapor kayıt yerini Kaydet penceresiyle sorar; vazgeçilirse null.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string RaporYoluPencere(string varsayilan)
        {
            using (var dlg = new SaveFileDialog
            {
                Title = "Kalıp iskelesi hesap raporunu kaydet",
                Filter = "PDF dosyası (*.pdf)|*.pdf",
                DefaultExt = "pdf", AddExtension = true, OverwritePrompt = true,
                InitialDirectory = Path.GetDirectoryName(varsayilan) ?? "",
                FileName = Path.GetFileName(varsayilan)
            })
            {
                return dlg.ShowDialog() == DialogResult.OK ? dlg.FileName : null;
            }
        }

        private static HashSet<ObjectId> ModelUzayiIdleri(Database db)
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

        /// <summary>Statik projenin kapağını yeni çizilen paftaların soluna (taban hizası) koyar.</summary>
        private static void KapakYerlestir(Database db, KalipIskelesiProje proje, HashSet<ObjectId> onceki)
        {
            var v = proje.StatikVeri as PlanIdDrawingManager.KiStatikAks;
            if (v == null) return;
            double minX = double.MaxValue, minY = double.MaxValue, cerceveAltY = double.MaxValue;
            double antetSol = proje.IlkAntetSol ?? double.NaN;
            using (Transaction tr = db.TransactionManager.StartTransaction())
            {
                var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                foreach (ObjectId id in (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForRead))
                {
                    if (onceki.Contains(id)) continue;
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity e)) continue;
                    try
                    {
                        Extents3d x = e.GeometricExtents;
                        minX = Math.Min(minX, x.MinPoint.X); minY = Math.Min(minY, x.MinPoint.Y);
                        // İlk antetin dış çerçevesi: sol kenarı antet solunda başlayan nesnelerin en altı.
                        if (!double.IsNaN(antetSol) && Math.Abs(x.MinPoint.X - antetSol) < 1.0) cerceveAltY = Math.Min(cerceveAltY, x.MinPoint.Y);
                    }
                    catch { }
                }
                tr.Commit();
            }
            if (!double.IsNaN(antetSol))
            {
                minX = antetSol;
                minY = cerceveAltY < double.MaxValue ? cerceveAltY : (proje.IlkAntetAlt ?? minY);
            }
            if (minX == double.MaxValue) return;
            if (PlanIdDrawingManager.KiStatikKapakKopyala(db, v, minX - 50.0, minY, out string bilgi))
                proje.StatikAksBilgi.Add("Kapak: " + bilgi);
            else if (!string.IsNullOrEmpty(bilgi))
                proje.Uyarilar.Add("Kapak: " + bilgi);
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool FormSor(string st4Ad, double alan, out KalipIskelesiAyar ayar, out bool rapor, out bool herKat, out bool aks, out bool sema, out bool izgPlan, out string statikDwg)
        {
            ayar = null; rapor = true; herKat = false; aks = true; sema = true; izgPlan = true; statikDwg = null;
            using (var f = new KalipIskelesiForm(st4Ad, alan))
            {
                if (AcApp.ShowModalDialog(f) != DialogResult.OK) return false;
                ayar = f.Ayar; rapor = f.Rapor; herKat = f.HerKatAyri; aks = f.AksCiz; sema = f.SemaKesitCiz; izgPlan = f.IzgaraPlani; statikDwg = f.StatikDwg;
                return true;
            }
        }

        private static void Calistir(bool form)
        {
            if (!PlanLisans.EnsureOrWarn()) return;
            Document doc = AcCore.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            Editor ed = doc.Editor;
            try
            {
                string st4Path;
                if (form)
                {
                    if (!RememberedFilePrompt.TryPrompt(ed, "\nKALIPISKELESI icin ST4 Dosyasi Secin",
                        "ST4 Dosyalari (*.st4)|*.st4|Tum Dosyalar (*.*)|*.*", RememberedFilePrompt.KindSt4, out st4Path))
                        return;
                }
                else
                {
                    PromptResult pr = ed.GetString(new PromptStringOptions("\nST4 dosya yolu: ") { AllowSpaces = true });
                    if (pr.Status != PromptStatus.OK) return;
                    st4Path = (pr.StringResult ?? "").Trim().Trim('"');
                }
                if (!File.Exists(st4Path)) { ed.WriteMessage("\nKALIPISKELESI: ST4 dosyası bulunamadı: " + st4Path); return; }

                CommandEntry.ApplyStaDefaultDrawingDisplaySettings(doc);
                CommandEntry.ConfigureNtsNextGenOverlay();
                St4Model model = new St4Parser().Parse(st4Path);
                GprYapiAksLabels.TryMergeFromGprBesideSt4(st4Path, model);
                var manager = new PlanIdDrawingManager(model);
                double alan = manager.KalipIskelesiToplamAlanM2();

                KalipIskelesiAyar ayar;
                bool rapor = true, herKat = false, aks = true, sema = true, izgPlan = true;
                string statikDwg = null;
                if (form)
                {
                    ProjeKartiBaglanti.GecerliSt4 = st4Path;   // form statik proje DWG'sini karttan önerir
                    if (!FormSor(Path.GetFileName(st4Path), alan, out ayar, out rapor, out herKat, out aks, out sema, out izgPlan, out statikDwg)) return;
                }
                else
                {
                    var ko = new PromptKeywordOptions("\nKalıp sistemi [Endustriyel/Karma/Ahsap] <Endustriyel>: ") { AllowNone = true };
                    ko.Keywords.Add("Endustriyel"); ko.Keywords.Add("Karma"); ko.Keywords.Add("Ahsap");
                    PromptResult kr = ed.GetKeywords(ko);
                    if (kr.Status != PromptStatus.OK && kr.Status != PromptStatus.None) return;
                    bool karma = kr.Status == PromptStatus.OK && string.Equals(kr.StringResult, "Karma", StringComparison.OrdinalIgnoreCase);
                    bool ahsap = karma || (kr.Status == PromptStatus.OK && string.Equals(kr.StringResult, "Ahsap", StringComparison.OrdinalIgnoreCase));
                    ayar = KalipIskelesiAyar.Varsayilan(ahsap ? KalipSistemi.Ahsap : KalipSistemi.Endustriyel, celikDikme: karma);
                    var co = new PromptKeywordOptions("\nAks ve şematik kesit [Hepsi/AksYok/KesitYok/Sade] <Hepsi>: ") { AllowNone = true };
                    co.Keywords.Add("Hepsi"); co.Keywords.Add("AksYok"); co.Keywords.Add("KesitYok"); co.Keywords.Add("Sade");
                    PromptResult cr = ed.GetKeywords(co);
                    if (cr.Status != PromptStatus.OK && cr.Status != PromptStatus.None) return;
                    string cs = cr.Status == PromptStatus.OK ? cr.StringResult : "Hepsi";
                    aks = cs == "Hepsi" || cs == "KesitYok";
                    sema = cs == "Hepsi" || cs == "AksYok";
                    var io = new PromptKeywordOptions("\nIzgara yerleşim planı da çizilsin mi [Evet/Hayir] <Evet>: ") { AllowNone = true };
                    io.Keywords.Add("Evet"); io.Keywords.Add("Hayir");
                    PromptResult ir = ed.GetKeywords(io);
                    if (ir.Status != PromptStatus.OK && ir.Status != PromptStatus.None) return;
                    izgPlan = !(ir.Status == PromptStatus.OK && ir.StringResult == "Hayir");
                    if (aks)
                    {
                        var so = new PromptKeywordOptions("\nAksları çizilmiş statik proje DWG'sinden al [Evet/Hayir] <Hayir>: ") { AllowNone = true };
                        so.Keywords.Add("Evet"); so.Keywords.Add("Hayir");
                        PromptResult sr = ed.GetKeywords(so);
                        if (sr.Status != PromptStatus.OK && sr.Status != PromptStatus.None) return;
                        if (sr.Status == PromptStatus.OK && sr.StringResult == "Evet")
                        {
                            PromptResult yr0 = ed.GetString(new PromptStringOptions("\nStatik proje DWG yolu: ") { AllowSpaces = true });
                            if (yr0.Status != PromptStatus.OK) return;
                            statikDwg = (yr0.StringResult ?? "").Trim().Trim('"');
                        }
                    }
                }
                if (ayar.AhsapDikme && alan > ayar.AhsapAlanSiniriM2)
                {
                    ed.WriteMessage(string.Format(CultureInfo.GetCultureInfo("tr-TR"),
                        "\nKALIPISKELESI: Toplam inşaat alanı {0:0} m² > {1:0} m². Bu binada ahşap dikme kullanılamaz; endüstriyel sistemi ya da ahşap kalıp + çelik dikmeyi (Karma) seçin.",
                        alan, ayar.AhsapAlanSiniriM2));
                    return;
                }

                PromptPointResult ins = ed.GetPoint(new PromptPointOptions("\nKALIPISKELESI: İlk paftanın sol-alt köşesi: ") { AllowNone = false });
                if (ins.Status != PromptStatus.OK) return;

                var proje = new KalipIskelesiProje { Ayar = ayar, St4Path = st4Path, AksCiz = aks, SemaKesitCiz = sema, IzgaraPlani = izgPlan };
                if (aks && !string.IsNullOrWhiteSpace(statikDwg))
                {
                    if (!File.Exists(statikDwg)) { ed.WriteMessage("\nKALIPISKELESI: Statik proje DWG'si bulunamadı: " + statikDwg + " (ST4 aksları çizilecek)."); }
                    else
                    {
                        proje.StatikDwg = statikDwg;
                        proje.StatikVeri = PlanIdDrawingManager.KiStatikAksAc(statikDwg, out string sh);
                        if (proje.StatikVeri == null) ed.WriteMessage("\nKALIPISKELESI: Statik proje DWG'si okunamadı: " + sh + " (ST4 aksları çizilecek).");
                    }
                }
                HashSet<ObjectId> onceki = proje.StatikVeri != null ? ModelUzayiIdleri(doc.Database) : null;
                try
                {
                    manager.DrawFormworkPlan50(doc.Database, ed, ins.Value, st4Path, KalipPlanScale.Fifty,
                        suppressKirisPerdeKolonDosemeLabels: true, completionMessageCmdTag: "KALIPISKELESI",
                        layoutFlags: new Kalip50LayoutFlags(singleCopyPerFloor: true, noAxes: !aks, noSections: true, kalipIskelesi: proje),
                        herKatAyri: herKat);
                    if (onceki != null) KapakYerlestir(doc.Database, proje, onceki);
                }
                finally { (proje.StatikVeri as IDisposable)?.Dispose(); proje.StatikVeri = null; }
                foreach (string sb in proje.StatikAksBilgi) ed.WriteMessage("\n  AKS: " + sb);
                AcadDocumentViewUtil.ZoomExtentsWithoutNestedCommand(doc);

                foreach (string u in proje.Uyarilar) ed.WriteMessage("\n  UYARI: " + u);
#if AUTOCAD2027
                if (rapor && proje.Hazir)
                {
                    string pdf = Path.Combine(Path.GetDirectoryName(st4Path) ?? "",
                        Path.GetFileNameWithoutExtension(st4Path) + "_KALIP_ISKELESI_" + (ayar.Karma ? "AHSAP_CELIK_DIKME" : ayar.Ahsap ? "AHSAP" : "ENDUSTRIYEL") + ".pdf");
                    if (form) pdf = RaporYoluPencere(pdf);
                    else
                    {
                        PromptResult yr = ed.GetString(new PromptStringOptions("\nKALIPISKELESI: Hesap raporu kayıt yolu <" + pdf + ">: ") { AllowSpaces = true });
                        if (yr.Status != PromptStatus.OK) pdf = null;
                        else if (!string.IsNullOrWhiteSpace(yr.StringResult))
                        {
                            string y = yr.StringResult.Trim().Trim('"');
                            if (Directory.Exists(y)) y = Path.Combine(y, Path.GetFileName(pdf));
                            if (!y.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) y += ".pdf";
                            pdf = y;
                        }
                    }
                    if (pdf == null) { ed.WriteMessage("\nKALIPISKELESI: Hesap raporu yazılmadı (kayıt yeri seçilmedi)."); return; }
                    try
                    {
                        KalipIskelesiRaporPdf.Uret(pdf, proje);
                        ed.WriteMessage("\nKALIPISKELESI: Hesap raporu yazıldı: " + pdf);
                        if (form) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(pdf) { UseShellExecute = true }); } catch { } }
                    }
                    catch (IOException)
                    {
                        ed.WriteMessage("\nKALIPISKELESI: Rapor yazılamadı; PDF açık olabilir, kapatıp komutu yineleyin: " + pdf);
                    }
                }
#endif
            }
            catch (System.Exception ex)
            {
                CommandEntry.WriteStaCommandError(ed, "KALIPISKELESI", ex);
            }
        }
    }

    /// <summary>Kalıp iskelesi ayarları: sistem, malzeme, yükler. Son değerler hatırlanır.</summary>
    internal sealed class KalipIskelesiForm : Beykent.Monolit.MonolitForm
    {
        private const string Anahtar = "kalipiskelesi";
        private readonly double _alan;
        private readonly RadioButton _rbEnd, _rbKarma, _rbAhsap;
        private readonly ComboBox _cbLevha, _cbSinif;
        private readonly NumericUpDown _nQ, _nR, _nT, _nDikme, _nKule, _nH;
        private readonly CheckBox _chkRapor, _chkHerKat, _chkAks, _chkSema, _chkIzg;
        private readonly CheckBox _chkStatik;
        private readonly TextBox _txtStatik;
        private readonly Label _lblBilgi;

        internal KalipIskelesiAyar Ayar { get; private set; }
        internal bool Rapor => _chkRapor.Checked;
        internal bool HerKatAyri => _chkHerKat.Checked;
        internal bool AksCiz => _chkAks.Checked;
        internal bool SemaKesitCiz => _chkSema.Checked;
        internal bool IzgaraPlani => _chkIzg.Checked;
        internal string StatikDwg => _chkAks.Checked && _chkStatik.Checked && !string.IsNullOrWhiteSpace(_txtStatik.Text) ? _txtStatik.Text.Trim().Trim('"') : null;

        internal KalipIskelesiForm(string st4Ad, double toplamAlanM2)
        {
            _alan = toplamAlanM2;
            PlanFormSettings k = PlanFormSettings.Load(Anahtar);
            var tr = CultureInfo.GetCultureInfo("tr-TR");
            bool ahsapYasak = _alan > 500.0;

            Text = "Kalıp İskelesi Projesi";
            ClientSize = new Size(470, 478);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;

            int y = 14;
            Label Etiket(string metin, int top, bool kalin = false) => new Label
            {
                Text = metin, Left = 18, Top = top + 3, Width = 250, Height = 20, BackColor = Color.Transparent,
                Font = kalin ? new Font(Font, FontStyle.Bold) : Font
            };
            NumericUpDown Sayi(decimal deger, decimal min, decimal max, decimal adim, int ondalik, int top) => new NumericUpDown
            {
                Left = 290, Top = top, Width = 160, Minimum = min, Maximum = max, Increment = adim, DecimalPlaces = ondalik,
                Value = Math.Max(min, Math.Min(max, deger)), TextAlign = HorizontalAlignment.Right
            };

            Controls.Add(new Label
            {
                Text = st4Ad + "   —   toplam inşaat alanı " + _alan.ToString("N0", tr) + " m²", Left = 18, Top = y, Width = 434, Height = 20, BackColor = Color.Transparent
            });
            y += 30;
            Controls.Add(Etiket("KALIP SİSTEMİ", y, true)); y += 24;
            _rbEnd = new RadioButton { Text = "Endüstriyel: plywood + H20 kiriş + çelik dikme", Left = 18, Top = y, Width = 430, Height = 22, BackColor = Color.Transparent, Checked = true };
            _rbKarma = new RadioButton { Text = "Ahşap kalıp + çelik dikme: tahta / kadron + teleskopik dikme", Left = 18, Top = y + 24, Width = 430, Height = 22, BackColor = Color.Transparent };
            _rbAhsap = new RadioButton { Text = "Ahşap: tahta / kadron + ahşap dikme (yalnız 500 m²'ye kadar)", Left = 18, Top = y + 48, Width = 430, Height = 22, BackColor = Color.Transparent, Enabled = !ahsapYasak };
            string sonSistem = k.Text("Sistem", k.Bool("Ahsap", false) ? "Ahsap" : "Endustriyel");
            if (sonSistem == "Karma" || (sonSistem == "Ahsap" && ahsapYasak)) _rbKarma.Checked = true;
            else if (sonSistem == "Ahsap") _rbAhsap.Checked = true;
            Controls.Add(_rbEnd); Controls.Add(_rbKarma); Controls.Add(_rbAhsap);
            y += 74;
            _lblBilgi = new Label { Left = 18, Top = y, Width = 434, Height = 34, BackColor = Color.Transparent, ForeColor = Beykent.Monolit.StandardFormTheme.Text };
            Controls.Add(_lblBilgi);
            y += 40;

            Controls.Add(Etiket("Kalıp yüzeyi", y));
            _cbLevha = new ComboBox { Left = 290, Top = y, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            Controls.Add(_cbLevha); y += 28;
            Controls.Add(Etiket("Ahşap dayanım sınıfı (TS EN 338)", y));
            _cbSinif = new ComboBox { Left = 290, Top = y, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            _cbSinif.Items.AddRange(new object[] { "C14", "C16", "C18", "C24" });
            _cbSinif.SelectedItem = k.Text("Sinif", "C14");
            if (_cbSinif.SelectedIndex < 0) _cbSinif.SelectedIndex = 0;
            Controls.Add(_cbSinif); y += 36;

            Controls.Add(Etiket("YÜKLER VE DÖKÜM", y, true)); y += 24;
            Controls.Add(Etiket("Hareketli yük q (kN/m²)", y));
            _nQ = Sayi(k.Decimal("Q", 2.5m, 1.5m, 10m), 1.5m, 10m, 0.5m, 2, y); Controls.Add(_nQ); y += 28;
            Controls.Add(Etiket("Döküm hızı R (m/saat)", y));
            _nR = Sayi(k.Decimal("R", 2.0m, 0.5m, 10m), 0.5m, 10m, 0.5m, 1, y); Controls.Add(_nR); y += 28;
            Controls.Add(Etiket("Beton sıcaklığı T (°C)", y));
            _nT = Sayi(k.Decimal("T", 20m, 5m, 35m), 5m, 35m, 1m, 0, y); Controls.Add(_nT); y += 36;

            Controls.Add(Etiket("DİKMELER (ENDÜSTRİYEL)", y, true)); y += 24;
            Controls.Add(Etiket("Teleskopik dikme dayanımı Nd (kN)", y));
            _nDikme = Sayi(k.Decimal("DikmeNd", 20m, 10m, 60m), 10m, 60m, 1m, 1, y); Controls.Add(_nDikme); y += 28;
            Controls.Add(Etiket("Kule tipi iskele ayak dayanımı Nd (kN)", y));
            _nKule = Sayi(k.Decimal("KuleNd", 40m, 20m, 120m), 20m, 120m, 5m, 1, y); Controls.Add(_nKule); y += 28;
            Controls.Add(Etiket("Teleskopik dikme en büyük yüksekliği (m)", y));
            _nH = Sayi(k.Decimal("TelH", 4.0m, 2.5m, 5.5m), 2.5m, 5.5m, 0.1m, 2, y); Controls.Add(_nH); y += 36;

            _chkRapor = new CheckBox { Text = "PDF hesap raporu yaz (ST4 dosyasının yanına)", Left = 18, Top = y, Width = 430, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("Rapor", true) };
            Controls.Add(_chkRapor); y += 24;
            _chkHerKat = new CheckBox { Text = "Benzer katları da ayrı ayrı çiz", Left = 18, Top = y, Width = 430, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("HerKatAyri", false) };
            Controls.Add(_chkHerKat); y += 24;
            _chkAks = new CheckBox { Text = "Aksları çiz (aks çizgisi, balon, aks ölçüleri)", Left = 18, Top = y, Width = 430, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("AksCiz", true) };
            Controls.Add(_chkAks); y += 24;
            _chkStatik = new CheckBox { Text = "Aksları çizilmiş statik projeden al (DWG, kata göre)", Left = 36, Top = y, Width = 412, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("StatikAks", false) };
            Controls.Add(_chkStatik); y += 24;
            _txtStatik = new TextBox { Left = 36, Top = y, Width = 372, Text = ProjeKartiBaglanti.StatikDwg(ProjeKartiBaglanti.GecerliSt4, k.Text("StatikDwg", "") ?? "") };
            var btnStatik = new Button { Text = "...", Left = 414, Top = y - 1, Width = 38, Height = 24 };
            btnStatik.Click += (s, e) =>
            {
                using (var dlg = new OpenFileDialog { Title = "Statik proje DWG'si (kalıp planları çizilmiş)", Filter = "AutoCAD çizimi (*.dwg)|*.dwg" })
                {
                    try { if (System.IO.File.Exists(_txtStatik.Text)) dlg.InitialDirectory = System.IO.Path.GetDirectoryName(_txtStatik.Text); } catch { }
                    if (dlg.ShowDialog(this) == DialogResult.OK) { _txtStatik.Text = dlg.FileName; _chkStatik.Checked = true; }
                }
            };
            Controls.Add(_txtStatik); Controls.Add(btnStatik); y += 30;
            void StatikDurum() { _chkStatik.Enabled = _chkAks.Checked; _txtStatik.Enabled = btnStatik.Enabled = _chkAks.Checked && _chkStatik.Checked; }
            _chkAks.CheckedChanged += (s, e) => StatikDurum();
            _chkStatik.CheckedChanged += (s, e) => StatikDurum();
            StatikDurum();
            _chkSema = new CheckBox { Text = "Şematik bina kesitlerini çiz (antet üstü, X ve Y)", Left = 18, Top = y, Width = 430, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("SemaKesit", true) };
            Controls.Add(_chkSema); y += 24;
            _chkIzg = new CheckBox { Text = "Izgara yerleşim planı da çiz (kirişler gerçek genişlikte)", Left = 18, Top = y, Width = 430, Height = 22, BackColor = Color.Transparent, Checked = k.Bool("IzgaraPlani", true) };
            Controls.Add(_chkIzg); y += 34;

            var ciz = new Button { Text = "Hazırla", Left = 262, Top = y, Width = 92, Height = 30 };
            var iptal = new Button { Text = "İptal", Left = 360, Top = y, Width = 92, Height = 30, DialogResult = DialogResult.Cancel };
            Controls.Add(ciz); Controls.Add(iptal);
            AcceptButton = ciz; CancelButton = iptal;
            ClientSize = new Size(470, y + 44);

            string sonLevha = k.Text("Levha", null);
            void SistemDegisti()
            {
                bool karma = _rbKarma.Checked, ahsap = karma || _rbAhsap.Checked;
                _cbLevha.Items.Clear();
                if (ahsap) _cbLevha.Items.AddRange(new object[] { "Kalıp tahtası 2,4 cm", "Plywood 18 mm", "Plywood 21 mm" });
                else _cbLevha.Items.AddRange(new object[] { "Plywood 18 mm", "Plywood 21 mm" });
                _cbLevha.SelectedItem = sonLevha;
                if (_cbLevha.SelectedIndex < 0) _cbLevha.SelectedIndex = 0;
                _cbSinif.Enabled = ahsap;
                _nDikme.Enabled = _nKule.Enabled = _nH.Enabled = !ahsap || karma;
                _lblBilgi.Text = karma
                    ? "Kalıp tahtası / plywood, 5x10 ızgara ve 10x10 taşıyıcı kadron; dikmeler çelik (teleskopik, yüksek katta kule tipi)." + (ahsapYasak ? " Bina 500 m²'yi aştığı için ahşap dikme kullanılamaz." : "")
                    : ahsap ? "Kalıp tahtası / plywood, 5x10 ızgara, 10x10 taşıyıcı ve 10x10 ahşap dikme; kolonlarda kadron kuşak ve saplama."
                            : "Plywood, H20 ızgara ve taşıyıcı kiriş, teleskopik dikme (yüksek katta kule tipi); kolonlarda çelik kuşak ve DW15 gergi.";
            }
            _rbEnd.CheckedChanged += (s, e) => SistemDegisti();
            _rbKarma.CheckedChanged += (s, e) => SistemDegisti();
            SistemDegisti();

            ciz.Click += (s, e) =>
            {
                if (_chkAks.Checked && _chkStatik.Checked && !System.IO.File.Exists((_txtStatik.Text ?? "").Trim().Trim('"')))
                {
                    MessageBox.Show(this, "Statik proje DWG dosyası bulunamadı. Dosyayı seçin ya da seçeneği kaldırın.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                bool karma = _rbKarma.Checked;
                bool ahsap = karma || (_rbAhsap.Checked && !ahsapYasak);
                string levha = _cbLevha.SelectedItem as string ?? "";
                double mm = levha.Contains("21") ? 21 : levha.Contains("18") ? 18 : 24;
                KalipIskelesiAyar a = KalipIskelesiAyar.Varsayilan(ahsap ? KalipSistemi.Ahsap : KalipSistemi.Endustriyel, _cbSinif.SelectedItem as string ?? "C14", mm, karma);
                a.Q = (double)_nQ.Value; a.DokumHizi = (double)_nR.Value; a.Sicaklik = (double)_nT.Value;
                if (!ahsap || karma) { a.DikmeNd = (double)_nDikme.Value; a.KuleNd = (double)_nKule.Value; a.TeleskopikMaksH = (double)_nH.Value; }
                Ayar = a;
                PlanFormSettings.Load(Anahtar).Set("Sistem", karma ? "Karma" : ahsap ? "Ahsap" : "Endustriyel").Set("Levha", levha).Set("Sinif", _cbSinif.SelectedItem as string ?? "C14")
                    .Set("Q", _nQ.Value).Set("R", _nR.Value).Set("T", _nT.Value).Set("DikmeNd", _nDikme.Value).Set("KuleNd", _nKule.Value).Set("TelH", _nH.Value)
                    .Set("Rapor", _chkRapor.Checked).Set("HerKatAyri", _chkHerKat.Checked).Set("AksCiz", _chkAks.Checked).Set("SemaKesit", _chkSema.Checked).Set("IzgaraPlani", _chkIzg.Checked).Set("StatikAks", _chkStatik.Checked).Set("StatikDwg", _txtStatik.Text ?? "").Save();
                DialogResult = DialogResult.OK;
                Close();
            };
        }
    }
}
