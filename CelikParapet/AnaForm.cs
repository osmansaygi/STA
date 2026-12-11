using System.Globalization;
using System.Reflection;
using System.Text.Json;
using CelikCati;

namespace CelikParapet
{
    /// <summary>Çelik parapet: altlık DWG (parapet hattı + babalar + kesit) + form girdileri → anlık hesap, önizleme, PDF rapor ve DWG pafta.</summary>
    public sealed class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private readonly Dictionary<string, Control> _alan = new();
        private readonly TableLayoutPanel _girdi = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(6) };
        private readonly TabControl _sekme = new() { Dock = DockStyle.Fill };
        private readonly ListView _sonuc = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        private readonly TextBox _durum = new() { Dock = DockStyle.Bottom, Height = 118, Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control, Font = new Font("Segoe UI", 9.5f) };
        private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 450 };
        private Label _okunan;
        private Altlik _altlik; private ParapetHesap _hesap; private ParapetPafta _pafta;
        private bool _yukleniyor; private int _sira;
        internal bool Otomatik;
        private string _dwg = "";
        private static string AyarYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CelikParapet", "son.json");
        private static readonly PropertyInfo[] Ozellikler = typeof(ParapetGirdi).GetProperties().Where(p => p.GetCustomAttribute<AlanAttribute>() != null).ToArray();

        public AnaForm()
        {
            Text = "Çelik Parapet — Statik Hesap ve Çizim";
            Width = 1560; Height = 960; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9f);
            try { using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("CelikParapet.Simge"); if (s != null) Icon = new Icon(s); } catch { }
            var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6, 6, 6, 0) };
            void B(string m, EventHandler e, bool vurgu = false)
            {
                var b = new Button { Text = m, AutoSize = true, Height = 30, Padding = new Padding(8, 0, 8, 0), FlatStyle = FlatStyle.System };
                if (vurgu) b.Font = new Font(Font, FontStyle.Bold);
                b.Click += e; ust.Controls.Add(b);
            }
            B("Altlık DWG Aç…", (s, e) => DwgSec(), true);
            B("Yeniden Oku", async (s, e) => { if (File.Exists(_dwg)) await DwgYukle(_dwg); });
            B("Yeterli Kesitleri Öner", (s, e) => Oner(false));
            B("Yetersizleri Çöz", (s, e) => Oner(true));
            B("Hesap Raporu (PDF)…", (s, e) => RaporYaz(), true);
            B("Çizim (DWG)…", (s, e) => DwgYaz(), true);
            B("Girdiyi Kaydet…", (s, e) => GirdiKaydet());
            B("Girdi Aç…", (s, e) => GirdiAc());

            var sol = new Panel { Dock = DockStyle.Left, Width = 440, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };
            _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 215)); _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sol.Controls.Add(_girdi);
            GirdileriKur();

            foreach (var (ad, baslik) in new[] { ("plan", "Plan"), ("kesit", "Tipik kesit"), ("acilim", "Açınım (arka yüz)"), ("detay", "Dikme ayağı ve birleşimler"), ("tablo", "Notlar ve metraj"), ("pafta", "Pafta") })
            {
                var sayfa = new TabPage(baslik) { BackColor = Color.White };
                var pn = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = ad };
                typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(pn, true);
                pn.Paint += (s, e) =>
                {
                    if (_pafta == null) { TextRenderer.DrawText(e.Graphics, "Altlık DWG seçin (Altlık DWG Aç…). Altlıkta PARAPET katmanında parapet hattı (bir ya da iki çoklu çizgi, yaylı olabilir), hat içinde babalar (kapalı dörtgen), \"KAPLAMA TARAFI\" yazısı ve kot işaretli tipik kesit bulunmalıdır.", Font, pn.ClientRectangle, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak); return; }
                    var c = (string)pn.Tag == "pafta" ? _pafta.Tum : _pafta.Gorunusler[(string)pn.Tag];
                    CizimGdi.Ciz(e.Graphics, new RectangleF(30, 20, pn.Width - 60, pn.Height - 40), c);
                };
                pn.Resize += (s, e) => pn.Invalidate();
                sayfa.Controls.Add(pn); _sekme.TabPages.Add(sayfa);
            }
            _sonuc.Columns.Add("Kontrol grubu", 300); _sonuc.Columns.Add("Kesit / düzen", 260); _sonuc.Columns.Add("Belirleyici kontrol", 360); _sonuc.Columns.Add("Oran", 70, HorizontalAlignment.Right); _sonuc.Columns.Add("Durum", 90);
            var alt = new Panel { Dock = DockStyle.Bottom, Height = 300 };
            alt.Controls.Add(_sonuc); alt.Controls.Add(_durum);
            var orta = new Panel { Dock = DockStyle.Fill };
            orta.Controls.Add(_sekme); orta.Controls.Add(new Splitter { Dock = DockStyle.Bottom, Height = 5 }); orta.Controls.Add(alt);
            Controls.Add(orta); Controls.Add(sol); Controls.Add(ust);

            _zaman.Tick += async (s, e) => { _zaman.Stop(); await Hesapla(); };
            Shown += async (s, e) =>
            {
                if (Otomatik) return;
                try { if (File.Exists(AyarYolu)) { var g = JsonSerializer.Deserialize<ParapetGirdi>(File.ReadAllText(AyarYolu), JsonAyar); FormaYaz(g); if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu); } } catch { }
            };
            FormClosing += (s, e) => { if (Otomatik) return; try { Directory.CreateDirectory(Path.GetDirectoryName(AyarYolu)); File.WriteAllText(AyarYolu, JsonSerializer.Serialize(Oku(), JsonAyar)); } catch { } };
        }

        private static readonly JsonSerializerOptions JsonAyar = new() { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };

        // ------------------------------------------------------------------ girdi alanları (öznitelikten)
        private void GirdileriKur()
        {
            _girdi.SuspendLayout();
            string grup = null; var v = new ParapetGirdi();
            foreach (var p in Ozellikler)
            {
                var a = p.GetCustomAttribute<AlanAttribute>();
                if (a.Grup != grup)
                {
                    grup = a.Grup;
                    var l = new Label { Text = grup.ToUpper(Tr), AutoSize = false, Height = 26, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(38, 99, 184), TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 8, 0, 2) };
                    _girdi.Controls.Add(l); _girdi.SetColumnSpan(l, 2);
                    if (grup.StartsWith("Geometri"))
                    {
                        _okunan = new Label { AutoSize = true, MaximumSize = new Size(400, 0), ForeColor = Color.FromArgb(95, 100, 110), Font = new Font("Segoe UI", 8.25f, FontStyle.Italic), Margin = new Padding(2, 2, 0, 6), Text = "Altlık okunduğunda okunan değerler burada listelenir; 0 (boş) bırakılan alanlar çizimden alınır." };
                        _girdi.Controls.Add(_okunan); _girdi.SetColumnSpan(_okunan, 2);
                    }
                }
                Control c;
                string[] sec = a.Secenek ?? (p.Name == "DisKaplama" ? Kaplamalar.DisAdlar : p.Name == "IcKaplama" ? Kaplamalar.IcAdlar : p.Name == "KimyasalHarc" ? KimyasalHarclar.Adlar : null);
                if (p.PropertyType == typeof(bool)) c = new CheckBox { Text = "", AutoSize = true };
                else if (sec != null) { var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }; cb.Items.AddRange(sec); c = cb; }
                else if (a.Serbest)
                {
                    var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
                    if (p.Name == "Dikme") cb.Items.AddRange(Kesit.Kutular.Where(k => k.H >= 80 && k.H <= 250 && k.Tw >= 3).OrderBy(k => k.H).ThenBy(k => k.B).ThenBy(k => k.Tw).Select(k => (object)k.Ad).ToArray());
                    else cb.Items.AddRange(Kesit.Kutular.Where(k => k.H >= 40 && k.H <= 160).OrderBy(k => k.H).ThenBy(k => k.B).ThenBy(k => k.Tw).Select(k => (object)k.Ad).ToArray());
                    c = cb;
                }
                else c = new TextBox();
                string etiket = a.Etiket + (string.IsNullOrEmpty(a.Birim) ? "" : $" ({a.Birim})");
                var lb = new Label { Text = etiket, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Height = 25 };
                if (!string.IsNullOrEmpty(a.Aciklama)) new ToolTip().SetToolTip(lb, a.Aciklama);
                _girdi.Controls.Add(lb);
                c.Dock = DockStyle.Fill; c.Margin = new Padding(0, 1, 0, 1);
                _girdi.Controls.Add(c); _alan[p.Name] = c;
                switch (c)
                {
                    case TextBox t: t.TextChanged += (s, e) => Degisti(); break;
                    case ComboBox cb: cb.SelectedIndexChanged += (s, e) => Degisti(); cb.TextChanged += (s, e) => Degisti(); break;
                    case CheckBox ch: ch.CheckedChanged += (s, e) => Degisti(); break;
                }
            }
            FormaYaz(v);
            _girdi.ResumeLayout();
        }

        private static string Yaz(object v) => v switch
        {
            double d when double.IsNaN(d) => "",
            double d => d.ToString("0.###", Tr),
            int i => i.ToString(Inv),
            _ => v?.ToString() ?? "",
        };

        private void FormaYaz(ParapetGirdi g)
        {
            _yukleniyor = true;
            try
            {
                foreach (var p in Ozellikler)
                {
                    var c = _alan[p.Name]; var v = p.GetValue(g);
                    switch (c)
                    {
                        case CheckBox ch: ch.Checked = (bool)v; break;
                        case ComboBox cb when cb.DropDownStyle == ComboBoxStyle.DropDownList: { int i = cb.Items.IndexOf(Yaz(v)); cb.SelectedIndex = i >= 0 ? i : cb.Items.Count > 0 ? 0 : -1; } break;
                        default: c.Text = Yaz(v); break;
                    }
                }
                _dwg = g.DwgYolu ?? "";
            }
            finally { _yukleniyor = false; }
        }

        internal ParapetGirdi Oku()
        {
            var g = new ParapetGirdi { DwgYolu = _dwg };
            foreach (var p in Ozellikler)
            {
                var c = _alan[p.Name];
                try
                {
                    if (p.PropertyType == typeof(bool)) p.SetValue(g, ((CheckBox)c).Checked);
                    else if (p.PropertyType == typeof(double))
                    {
                        var t = c.Text.Trim();
                        if (t == "") { p.SetValue(g, double.IsNaN((double)p.GetValue(new ParapetGirdi())) ? double.NaN : 0.0); continue; }
                        if (double.TryParse(t.Replace('.', ','), NumberStyles.Float, Tr, out var d)) p.SetValue(g, d);
                    }
                    else if (p.PropertyType == typeof(int)) { if (int.TryParse(c.Text.Trim(), out var i)) p.SetValue(g, i); else p.SetValue(g, 0); }
                    else p.SetValue(g, c.Text.Trim());
                }
                catch { }
            }
            return g;
        }

        internal void TestAta(string atamalar) { var g = Oku(); Program.Ata(g, atamalar); FormaYaz(g); }
        internal void TestSekme(int i) { if (i >= 0 && i < _sekme.TabCount) _sekme.SelectedIndex = i; }

        private void Degisti() { if (_yukleniyor) return; _zaman.Stop(); _zaman.Start(); }

        // ------------------------------------------------------------------ hesap
        internal async Task DwgYukle(string yol)
        {
            _durum.Text = "Altlık okunuyor: " + yol;
            try { _altlik = await Task.Run(() => Altlik.Oku(yol)); _dwg = yol; }
            catch (Exception ex) { _durum.Text = "Altlık okunamadı: " + ex.Message; return; }
            _okunan.Text = "Okunan: " + string.Join("\n", _altlik.Okunanlar) + (_altlik.Uyarilar.Count > 0 ? "\nUyarı: " + string.Join("\n", _altlik.Uyarilar) : "");
            Text = "Çelik Parapet — " + Path.GetFileName(yol);
            await Hesapla();
        }

        internal async Task Hesapla()
        {
            if (_altlik == null) return;
            var g = Oku(); int no = ++_sira;
            _durum.Text = "Hesaplanıyor…";
            ParapetHesap h; ParapetPafta p;
            try { (h, p) = await Task.Run(() => { var hh = new ParapetHesap(_altlik, g); return (hh, CizimUret.Uret(hh)); }); }
            catch (Exception ex) { if (no == _sira) _durum.Text = "Hesap hatası: " + ex.Message; return; }
            if (no != _sira) return;
            _hesap = h; _pafta = p;
            _sonuc.BeginUpdate(); _sonuc.Items.Clear();
            foreach (var e in h.Tumu)
            {
                var it = new ListViewItem(new[] { e.Ad, e.Kesit, e.Belirleyici?.Ad ?? "", e.Oran.ToString("0.00", Tr), e.Yeterli ? "Uygun" : "YETERSİZ" });
                it.ForeColor = e.Yeterli ? (e.Oran > 0.9 ? Color.DarkOrange : Color.FromArgb(20, 110, 50)) : Color.Firebrick;
                _sonuc.Items.Add(it);
            }
            _sonuc.EndUpdate();
            var uy = _altlik.Uyarilar.Concat(h.Uyarilar).ToList();
            _durum.Text = $"{(h.HepsiYeterli ? "TÜM KONTROLLER YETERLİ" : "YETERSİZ KONTROL VAR — \"Yeterli Kesitleri Öner\" ya da \"Yetersizleri Çöz\" kullanın")}.  " +
                          $"Hat {h.HatL.ToString("0.00", Tr)} m, {h.Dikmeler.Count} dikme, parapet {h.Hp.ToString("0.00", Tr)} m (üst {Altlik.Kot(h.UstKot)}); çelik {p.CelikKg.ToString("0", Tr)} kg. " +
                          $"qp = {h.Qp.ToString("0.000", Tr)} kN/m², cp,net en çok {h.Dikmeler.Max(d => d.Cp).ToString("0.00", Tr)}; deprem Fe = {h.DepremKatsayi.ToString("0.00", Tr)}·W. " +
                          $"Dikme üst ucu sehimi en çok {h.Dikmeler.Max(d => d.Sehim).ToString("0.0", Tr)} mm. Ayak: {h.Duzen.Tanim}. ({h.HesapSuresi:0} ms)" +
                          (uy.Count > 0 ? "\r\nUyarı: " + string.Join(" | ", uy) : "");
            foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate();
        }

        private async void Oner(bool yalnizYetersiz)
        {
            if (_altlik == null) { MessageBox.Show(this, "Önce altlık DWG açın.", Text); return; }
            Cursor = Cursors.WaitCursor; _durum.Text = "Kesitler aranıyor (her deneme tam hesap)…";
            try
            {
                var g = Oku();
                var (yeni, d) = await Task.Run(() => { var r = ParapetHesap.Oner(_altlik, g, out var dd, yalnizYetersiz); return (r, dd); });
                FormaYaz(yeni);
                await Hesapla();
                MessageBox.Show(this, d.Count == 0 ? "Değişiklik gerekmedi." : string.Join("\n", d), yalnizYetersiz ? "Yetersizleri Çöz" : "Yeterli Kesitleri Öner");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
            finally { Cursor = Cursors.Default; }
        }

        // ------------------------------------------------------------------ dosyalar
        private async void DwgSec()
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = "Parapet altlığı (parapet hattı, babalar, kesit)" };
            if (File.Exists(_dwg)) d.InitialDirectory = Path.GetDirectoryName(_dwg);
            if (d.ShowDialog(this) == DialogResult.OK) await DwgYukle(d.FileName);
        }

        private string Kaydet(string filtre, string ek)
        {
            using var d = new SaveFileDialog { Filter = filtre, FileName = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(_dwg) ? "PARAPET" : _dwg) + ek };
            if (File.Exists(_dwg)) d.InitialDirectory = Path.GetDirectoryName(_dwg);
            return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        private void RaporYaz()
        {
            if (_hesap == null) return;
            var y = Kaydet("PDF (*.pdf)|*.pdf", " STATIK HESAP.pdf"); if (y == null) return;
            try { ParapetRapor.Uret(_hesap, y); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(y) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Rapor"); }
        }

        private void DwgYaz()
        {
            if (_pafta == null) return;
            var y = Kaydet("AutoCAD çizimi (*.dwg)|*.dwg", " CELIK PROJE.dwg"); if (y == null) return;
            if (string.Equals(Path.GetFullPath(y), Path.GetFullPath(_dwg), StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, "Altlık dosyasının üzerine yazılamaz; başka bir ad seçin.", "DWG"); return; }
            try { DwgYazici.Yaz(_pafta.Tum, y); MessageBox.Show(this, "Çizim kaydedildi:\n" + y, "DWG"); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "DWG"); }
        }

        private void GirdiKaydet()
        {
            var y = Kaydet("Parapet girdisi (*.json)|*.json", " girdi.json"); if (y == null) return;
            File.WriteAllText(y, JsonSerializer.Serialize(Oku(), JsonAyar));
        }

        private async void GirdiAc()
        {
            using var d = new OpenFileDialog { Filter = "Parapet girdisi (*.json)|*.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { var g = JsonSerializer.Deserialize<ParapetGirdi>(File.ReadAllText(d.FileName), JsonAyar); FormaYaz(g); if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu); else await Hesapla(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Girdi"); }
        }
    }
}
