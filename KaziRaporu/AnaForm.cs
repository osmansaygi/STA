using System.Globalization;

namespace KaziRaporu
{
    public sealed class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly TextBox _dwg = new() { Width = 520 }, _jeo = new() { Width = 520 };
        private readonly ListBox _ekler = new() { Width = 520, Height = 54 };
        private readonly Dictionary<string, Control> _a = new();
        private readonly CheckBox _gbDahil = new() { Text = "En alt kot grobeton altı (dahil)", AutoSize = true };
        private readonly Label _sonuc = new() { AutoSize = false, Height = 64, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(22, 40, 72) };
        private readonly TextBox _notlar = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = 90, Dock = DockStyle.Fill };
        private Girdi _g = new();
        private readonly Label _kart = new() { AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 5, 8, 0), ForeColor = Color.DimGray };

        public AnaForm()
        {
            Text = "Kazı Teknik Raporu 1.0 — BEYKENT";
            Font = new Font("Segoe UI", 9f);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Width = 900; Height = 960;
            try
            {
                using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("KaziRaporu.Simge");
                if (s != null) Icon = new Icon(s);
            }
            catch { }

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Padding = new Padding(10) };
            Controls.Add(ana);

            // Proje kartı şeridi (PROJE.json): ortak bilgiler karttan gelir
            var kartP = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, WrapContents = false, Margin = new Padding(3, 0, 3, 4) };
            var panelAc = Dugme("Proje Paneli…", () => { if (!KartBaglantisi.PaneliAc(_g.KartYolu)) MessageBox.Show(this, "Proje Paneli bulunamadı.", Text); });
            panelAc.Width = 110;
            kartP.Controls.Add(_kart); kartP.Controls.Add(panelAc);
            ana.Controls.Add(kartP);
            KartGoster();

            // Dosyalar
            var dosya = Grup("Dosyalar", out var td, 3);
            Satir(td, "Statik proje (DWG):", _dwg, Dugme("Seç…", () => Sec(_dwg, "AutoCAD çizimi|*.dwg")));
            Satir(td, "Jeoloji zemin verileri:", _jeo, Dugme("Seç…", () => Sec(_jeo, "Word / PDF|*.docx;*.pdf")));
            var ekP = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown };
            ekP.Controls.Add(Dugme("Ekle…", EkEkle)); ekP.Controls.Add(Dugme("Kaldır", () => { if (_ekler.SelectedIndex >= 0) _ekler.Items.RemoveAt(_ekler.SelectedIndex); }));
            Satir(td, "Ekler (zemin etüt vb.):", _ekler, ekP);
            var oku = Dugme("Dosyalardan oku", async () => await Oku());
            oku.Width = 160;
            td.Controls.Add(new Label()); td.Controls.Add(oku);
            ana.Controls.Add(dosya);

            // Proje
            var proje = Grup("Proje", out var tp, 4);
            foreach (var (k, e) in new[] { ("Il", "İl"), ("Ilce", "İlçe"), ("Mahalle", "Mahalle"), ("Pafta", "Pafta"), ("Ada", "Ada"), ("Parsel", "Parsel") })
                Alan(tp, k, e, 150);
            Alan(tp, "YapiTanimi", "Yapı tanımı", 420, 3);
            Alan(tp, "ProjeMuellifi", "Proje müellifi", 150); Alan(tp, "SantiyeSefi", "Şantiye şefi", 150);
            Alan(tp, "MuellifMeslek", "Müellif mesleği", 150, meslek: true); Alan(tp, "SefMeslek", "Şef mesleği", 150, meslek: true);
            Alan(tp, "MuellifSicil", "Müellif oda sicil no", 150); Alan(tp, "SefSicil", "Şef oda sicil no", 150);
            Alan(tp, "YapiDenetim", "Yapı denetim", 150); Alan(tp, "Tarih", "Tarih", 150);
            ana.Controls.Add(proje);

            // Zemin
            var zemin = Grup("Zemin değerleri (jeoloji mühendisi)", out var tz, 4);
            Alan(tz, "Gamma", "γ (kN/m³)", 80); Alan(tz, "Phi", "φ (°)", 80);
            Alan(tz, "C", "c (kPa)", 80); Alan(tz, "GK", "Güvenlik katsayısı", 80);
            Alan(tz, "SevAcisi", "Kritik yükseklik açısı (°)", 80); Alan(tz, "HKritik", "Kritik şev yüksekliği (m)", 80);
            ana.Controls.Add(zemin);

            // Kazı
            var kazi = Grup("Kazı", out var tk, 4);
            Alan(tk, "TabiiZemin", "Tabii zemin kotu (m)", 80); Alan(tk, "EnDerinKot", "Temel en alt kotu (m)", 80);
            tk.Controls.Add(new Label()); tk.Controls.Add(_gbDahil); tk.SetColumnSpan(_gbDahil, 3);
            Alan(tk, "Grobeton", "Grobeton (m)", 80); Alan(tk, "TemelKalinligi", "Temel kalınlığı (m)", 80);
            Alan(tk, "CalismaPayi", "Çalışma payı (m)", 80); Alan(tk, "PalyeGenisligi", "Palye genişliği (m)", 80);
            Alan(tk, "SevliKaziAcisi", "Şevli kazı açısı (°) *", 80);
            var not = new Label { Text = "* Jeolog yalnız 90° kritik yükseklik verdiyse kullanılır.", AutoSize = true, ForeColor = Color.DimGray };
            tk.Controls.Add(not); tk.SetColumnSpan(not, 2);
            ana.Controls.Add(kazi);
            _gbDahil.CheckedChanged += (_, _) => Guncelle();

            var sonuc = Grup("Sonuç", out var ts, 1);
            ts.Controls.Add(_sonuc); ts.Controls.Add(_notlar);
            ana.Controls.Add(sonuc);

            var uret = new Button { Text = "Raporu oluştur (PDF)", Width = 220, Height = 36, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            uret.Click += (_, _) => Uret();
            ana.Controls.Add(uret);

            var kisi = Girdi.SonKisiler();
            if (!string.IsNullOrWhiteSpace(kisi.ElementAtOrDefault(0)))
            { _g.ProjeMuellifi = kisi[0]; _g.MuellifMeslek = kisi.ElementAtOrDefault(1) ?? ""; _g.MuellifSicil = kisi.ElementAtOrDefault(2) ?? ""; }
            Ver();
        }

        // ------------------------------------------------------------ yerleşim
        private static GroupBox Grup(string ad, out TableLayoutPanel t, int sutun)
        {
            var g = new GroupBox { Text = ad, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(8) };
            t = new TableLayoutPanel { ColumnCount = sutun, AutoSize = true, Dock = DockStyle.Fill };
            g.Controls.Add(t);
            return g;
        }

        private static void Satir(TableLayoutPanel t, string etiket, Control c, Control sag)
        {
            t.Controls.Add(new Label { Text = etiket, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 0, 0) });
            t.Controls.Add(c); t.Controls.Add(sag);
        }

        private static readonly string[] Meslekler = { "İnşaat Mühendisi", "Mimar", "İnşaat Teknikeri", "Yapı Teknikeri", "Makine Mühendisi", "Elektrik Mühendisi" };

        private void Alan(TableLayoutPanel t, string anahtar, string etiket, int gen, int yayil = 1, bool meslek = false)
        {
            t.Controls.Add(new Label { Text = etiket + ":", AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 0, 0) });
            Control tb = meslek ? new ComboBox { Width = gen, DropDownStyle = ComboBoxStyle.DropDown } : new TextBox { Width = gen };
            if (tb is ComboBox cb) cb.Items.AddRange(Meslekler);
            tb.TextChanged += (_, _) => Guncelle();
            t.Controls.Add(tb);
            if (yayil > 1) t.SetColumnSpan(tb, yayil);
            _a[anahtar] = tb;
        }

        private static Button Dugme(string s, Action a) { var b = new Button { Text = s, Width = 90 }; b.Click += (_, _) => a(); return b; }

        private void Sec(TextBox tb, string filtre)
        {
            using var d = new OpenFileDialog { Filter = filtre };
            if (File.Exists(tb.Text)) d.InitialDirectory = Path.GetDirectoryName(tb.Text);
            else if (File.Exists(_dwg.Text)) d.InitialDirectory = Path.GetDirectoryName(_dwg.Text);
            if (d.ShowDialog(this) == DialogResult.OK) tb.Text = d.FileName;
        }

        private void EkEkle()
        {
            using var d = new OpenFileDialog { Filter = "PDF / Word|*.pdf;*.docx", Multiselect = true };
            if (File.Exists(_dwg.Text)) d.InitialDirectory = Path.GetDirectoryName(_dwg.Text);
            if (d.ShowDialog(this) == DialogResult.OK) foreach (var f in d.FileNames) _ekler.Items.Add(f);
        }

        // ------------------------------------------------------------ veri
        private bool _yukleniyor;
        private string S(string k) => _a[k].Text.Trim();
        private double D(string k, double v)
        {
            var s = S(k).Replace('.', ',');
            return double.TryParse(s, NumberStyles.Float, Tr, out var x) ? x : v;
        }

        private void Ver()
        {
            _yukleniyor = true;
            var g = _g;
            _dwg.Text = g.StatikDwg; if (string.IsNullOrEmpty(_jeo.Text)) _jeo.Text = g.JeolojiDosya;
            _ekler.Items.Clear(); foreach (var e in g.Ekler) _ekler.Items.Add(e);
            void T(string k, string v) => _a[k].Text = v ?? "";
            void N(string k, double v) => _a[k].Text = v.ToString("0.###", Tr);
            T("Il", g.Il); T("Ilce", g.Ilce); T("Mahalle", g.Mahalle); T("Pafta", g.Pafta); T("Ada", g.Ada); T("Parsel", g.Parsel);
            T("YapiTanimi", g.YapiTanimi); T("ProjeMuellifi", g.ProjeMuellifi); T("SantiyeSefi", g.SantiyeSefi); T("YapiDenetim", g.YapiDenetim);
            T("MuellifMeslek", g.MuellifMeslek); T("MuellifSicil", g.MuellifSicil); T("SefMeslek", g.SefMeslek); T("SefSicil", g.SefSicil);
            T("Tarih", g.Tarih.ToString("dd.MM.yyyy"));
            N("Gamma", g.Gamma); N("Phi", g.Phi); N("C", g.C); N("GK", g.GK); N("SevAcisi", g.SevAcisi); N("HKritik", g.HKritik);
            N("TabiiZemin", g.TabiiZemin); N("EnDerinKot", g.EnDerinKot); N("Grobeton", g.Grobeton); N("TemelKalinligi", g.TemelKalinligi);
            N("CalismaPayi", g.CalismaPayi); N("PalyeGenisligi", g.PalyeGenisligi); N("SevliKaziAcisi", g.SevliKaziAcisi);
            _gbDahil.Checked = g.GrobetonDahil;
            _yukleniyor = false;
            Guncelle();
        }

        private void Al()
        {
            var g = _g;
            g.StatikDwg = _dwg.Text.Trim(); g.JeolojiDosya = _jeo.Text.Trim();
            g.Ekler = _ekler.Items.Cast<string>().ToList();
            g.Il = S("Il"); g.Ilce = S("Ilce"); g.Mahalle = S("Mahalle"); g.Pafta = S("Pafta"); g.Ada = S("Ada"); g.Parsel = S("Parsel");
            g.YapiTanimi = S("YapiTanimi"); g.ProjeMuellifi = S("ProjeMuellifi"); g.SantiyeSefi = S("SantiyeSefi"); g.YapiDenetim = S("YapiDenetim");
            g.MuellifMeslek = S("MuellifMeslek"); g.MuellifSicil = S("MuellifSicil"); g.SefMeslek = S("SefMeslek"); g.SefSicil = S("SefSicil");
            if (DateTime.TryParse(S("Tarih"), Tr, DateTimeStyles.None, out var t)) g.Tarih = t;
            g.Gamma = D("Gamma", g.Gamma); g.Phi = D("Phi", g.Phi); g.C = D("C", g.C); g.GK = D("GK", g.GK);
            g.SevAcisi = D("SevAcisi", g.SevAcisi); g.HKritik = D("HKritik", g.HKritik);
            g.TabiiZemin = D("TabiiZemin", g.TabiiZemin); g.EnDerinKot = D("EnDerinKot", g.EnDerinKot);
            g.Grobeton = D("Grobeton", g.Grobeton); g.TemelKalinligi = D("TemelKalinligi", g.TemelKalinligi);
            g.CalismaPayi = D("CalismaPayi", g.CalismaPayi); g.PalyeGenisligi = D("PalyeGenisligi", g.PalyeGenisligi);
            g.SevliKaziAcisi = D("SevliKaziAcisi", g.SevliKaziAcisi);
            g.GrobetonDahil = _gbDahil.Checked;
        }

        private void Guncelle()
        {
            if (_yukleniyor) return;
            Al();
            if (_g.C <= 0 && _g.HKritik <= 0)
            {
                _sonuc.Text = "Zemin değerlerini (c, φ, γ veya kritik şev yüksekliği) girin ya da jeoloji belgesini seçip \"Dosyalardan oku\"ya basın.";
                _sonuc.ForeColor = Color.DimGray;
                return;
            }
            var k = Karar.Ver(_g);
            string ust = $"Kazı derinliği {Rapor.M(k.D)} m  —  dik kazı sınırı {Rapor.M(k.H90)} m{(k.H90Jeolojiden ? "" : " (Taylor)")}";
            string alt = k.Dik ? "→ DİK KAZI (şevli kesit gerekmez)"
                : $"→ ŞEVLİ KAZI {k.Alfa:0}°, emniyetli yükseklik {Rapor.M(k.HAlfa)} m{(k.HAlfaJeolojiden ? "" : " (Taylor)")}"
                  + (k.Palye > 0 ? $", {k.Kademe} kademe / {k.Palye} palye" : ", palyesiz") + " — Ek-2 kesit çizilir";
            _sonuc.Text = ust + "\r\n" + alt + (k.Uyarilar.Count > 0 ? "\r\n⚠ " + string.Join("  ", k.Uyarilar) : "");
            _sonuc.ForeColor = k.Uyarilar.Count > 0 ? Color.FromArgb(190, 80, 0) : Color.FromArgb(22, 40, 72);
        }

        private void KartGoster()
        {
            bool var = !string.IsNullOrEmpty(_g.KartYolu);
            _kart.Text = var ? "Proje kartı: " + _g.KartYolu + "  — ortak bilgiler karttan alınır" : "Proje kartı: \"Dosyalardan oku\" ile kendiliğinden oluşur ve güncellenir.";
            _kart.ForeColor = var ? Color.FromArgb(31, 79, 163) : Color.DimGray;
        }

        private async Task Oku()
        {
            var dwg = _dwg.Text.Trim(); var jeo = _jeo.Text.Trim();
            if (!File.Exists(dwg) && !File.Exists(jeo)) { MessageBox.Show(this, "Statik DWG veya jeoloji belgesi seçin.", Text); return; }
            UseWaitCursor = true; Enabled = false;
            var notlar = new List<string>();
            try
            {
                var ekler = _ekler.Items.Cast<string>().ToList();
                _g = await Task.Run(() => Program.Doldur(File.Exists(dwg) ? dwg : null, File.Exists(jeo) ? jeo : null, notlar));
                if (_g.Ekler.Count == 0) _g.Ekler = ekler;
                if (string.IsNullOrEmpty(_g.StatikDwg)) _g.StatikDwg = dwg;
                _jeo.Text = jeo;
                Ver();
                KartGoster();
                _notlar.Text = string.Join("\r\n", notlar.Prepend("Okundu: " + DateTime.Now.ToString("HH:mm:ss")));
            }
            catch (Exception ex) { MessageBox.Show(this, "Okuma hatası: " + ex.Message, Text); }
            finally { UseWaitCursor = false; Enabled = true; }
        }

        private void Uret()
        {
            Al();
            if (_g.JeoBloklar.Count == 0 && File.Exists(_g.JeolojiDosya) && _g.JeolojiDosya.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
                try { var tmp = new List<string>(); var kopya = new Girdi(); JeolojiOku.Oku(_g.JeolojiDosya, kopya, tmp); _g.JeoBloklar = kopya.JeoBloklar; } catch { }
            using var d = new SaveFileDialog { Filter = "PDF|*.pdf", FileName = "KAZI_TEKNIK_RAPOR.pdf" };
            if (File.Exists(_g.StatikDwg)) d.InitialDirectory = Path.GetDirectoryName(_g.StatikDwg);
            if (d.ShowDialog(this) != DialogResult.OK) return;
            var notlar = new List<string>();
            try
            {
                UseWaitCursor = true;
                Rapor.Uret(_g, d.FileName, notlar);
                _g.Kaydet();
                KartBaglantisi.KartaYaz(_g, notlar);
                _notlar.Text = string.Join("\r\n", notlar.Prepend("Rapor: " + d.FileName));
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d.FileName) { UseShellExecute = true });
            }
            catch (IOException ex) { MessageBox.Show(this, "PDF yazılamadı (dosya açık olabilir): " + ex.Message, Text); }
            catch (Exception ex) { MessageBox.Show(this, "Rapor hatası: " + ex.Message, Text); }
            finally { UseWaitCursor = false; }
        }
    }
}
