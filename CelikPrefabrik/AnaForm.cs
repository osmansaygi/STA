using System.Globalization;
using System.Reflection;
using System.Text.Json;
using CelikCati;

namespace CelikPrefabrik
{
    /// <summary>Tek katlı hafif çelik yapı: mimari DWG + betonarme temel altlığı + form girdileri → anlık hesap, önizleme, PDF rapor ve DWG pafta.</summary>
    public sealed class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private readonly Dictionary<string, Control> _alan = new();
        private readonly TableLayoutPanel _girdi = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(6) };
        private readonly TabControl _sekme = new() { Dock = DockStyle.Fill };
        private readonly ListView _sonuc = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        private readonly TextBox _durum = new() { Dock = DockStyle.Bottom, Height = 128, Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control, Font = new Font("Segoe UI", 9.5f) };
        private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 500 };
        private Label _okunan;
        private MimariPlan _mim; private TemelAltlik _tem; private PrefabrikHesap _hesap; private PrefabrikPafta _pafta;
        private bool _yukleniyor; private int _sira;
        internal bool Otomatik;
        private string _dwg = "", _temel = "", _okunanKatman = null; private int _okunanPlan = -1;
        private static string AyarYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CelikPrefabrik", "son.json");
        private static readonly PropertyInfo[] Ozellikler = typeof(PrefabrikGirdi).GetProperties().Where(p => p.GetCustomAttribute<AlanAttribute>() != null).ToArray();

        public AnaForm()
        {
            Text = "Hafif Çelik Yapı — Statik Hesap ve Çizim";
            Width = 1600; Height = 980; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9f);
            try { using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("CelikPrefabrik.Simge"); if (s != null) Icon = new Icon(s); } catch { }
            var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6, 6, 6, 0) };
            void B(string m, EventHandler e, bool vurgu = false)
            {
                var b = new Button { Text = m, AutoSize = true, Height = 30, Padding = new Padding(8, 0, 8, 0), FlatStyle = FlatStyle.System };
                if (vurgu) b.Font = new Font(Font, FontStyle.Bold);
                b.Click += e; ust.Controls.Add(b);
            }
            B("Mimari DWG Aç…", (s, e) => DwgSec(true), true);
            B("Temel Altlığı Aç…", (s, e) => DwgSec(false), true);
            B("Yeniden Oku", async (s, e) => { if (File.Exists(_dwg)) await DwgYukle(_dwg, _temel, false); });
            B("Minimumda Çöz (en hafif)", (s, e) => MinimumCoz());
            B("Yalnız Yetersizleri Büyüt", (s, e) => YetersizBuyut());
            B("Yeterli Kesitleri Öner", (s, e) => Oner());
            B("Hesap Raporu (PDF)…", (s, e) => RaporYaz(), true);
            B("Çizim (DWG)…", (s, e) => DwgYaz(), true);
            B("Girdiyi Kaydet…", (s, e) => GirdiKaydet());
            B("Girdi Aç…", (s, e) => GirdiAc());

            var sol = new System.Windows.Forms.Panel { Dock = DockStyle.Left, Width = 450, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };
            _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 225)); _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sol.Controls.Add(_girdi);
            GirdileriKur();

            foreach (var (ad, baslik) in new[] { ("montaj", "Montaj planı (mimari üstünde)"), ("ankraj", "Ankraj planı"), ("duvar", "Duvar görünüşleri"), ("makas", "Makaslar"), ("cati", "Çatı üst planı"), ("catialt", "Çatı alt planı"), ("perspektif", "Perspektif"), ("detay", "Detaylar"), ("tablo", "Notlar ve metraj"), ("pafta", "Pafta") })
            {
                var sayfa = new TabPage(baslik) { BackColor = Color.White };
                var pn = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = ad };
                typeof(System.Windows.Forms.Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(pn, true);
                pn.Paint += (s, e) =>
                {
                    if (_pafta == null) { TextRenderer.DrawText(e.Graphics, "Mimari DWG seçin (Mimari DWG Aç…), ardından betonarme temel paftasını seçin (Temel Altlığı Aç…). Mimaride duvarların iki yüzü duvar katmanında çizilmiş olmalı; kapı ve pencere ölçüleri plandaki yazılardan (ör. 160 x150, 210 / 100) okunur. Temel paftasından hatıllar ve antetteki deprem parametreleri alınır.", Font, pn.ClientRectangle, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak); return; }
                    var c = (string)pn.Tag == "pafta" ? _pafta.Tum : _pafta.Gorunusler[(string)pn.Tag];
                    CizimGdi.Ciz(e.Graphics, new RectangleF(30, 20, pn.Width - 60, pn.Height - 40), c);
                };
                pn.Resize += (s, e) => pn.Invalidate();
                sayfa.Controls.Add(pn); _sekme.TabPages.Add(sayfa);
            }
            _sonuc.Columns.Add("Kontrol grubu", 300); _sonuc.Columns.Add("Kesit / düzen", 250); _sonuc.Columns.Add("Belirleyici kontrol", 400); _sonuc.Columns.Add("Oran", 70, HorizontalAlignment.Right); _sonuc.Columns.Add("Durum", 90);
            var alt = new System.Windows.Forms.Panel { Dock = DockStyle.Bottom, Height = 330 };
            alt.Controls.Add(_sonuc); alt.Controls.Add(_durum);
            var orta = new System.Windows.Forms.Panel { Dock = DockStyle.Fill };
            orta.Controls.Add(_sekme); orta.Controls.Add(new Splitter { Dock = DockStyle.Bottom, Height = 5 }); orta.Controls.Add(alt);
            Controls.Add(orta); Controls.Add(sol); Controls.Add(ust);

            _zaman.Tick += async (s, e) => { _zaman.Stop(); await Hesapla(); };
            Shown += async (s, e) =>
            {
                if (Otomatik) return;
                try { if (File.Exists(AyarYolu)) { var g = JsonSerializer.Deserialize<PrefabrikGirdi>(File.ReadAllText(AyarYolu), JsonAyar); FormaYaz(g); if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu, g.TemelYolu, false); } } catch { }
            };
            FormClosing += (s, e) => { if (Otomatik) return; try { Directory.CreateDirectory(Path.GetDirectoryName(AyarYolu)); File.WriteAllText(AyarYolu, JsonSerializer.Serialize(Oku(), JsonAyar)); } catch { } };
        }

        private static readonly JsonSerializerOptions JsonAyar = new() { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };

        // ------------------------------------------------------------------ girdi alanları (öznitelikten)
        private static string[] Secenekler(PropertyInfo p, AlanAttribute a) => a.Secenek ?? p.Name switch
        {
            "CatiKaplama" => Kaplamalar.Adlar(Kaplamalar.Cati), "Tavan" => Kaplamalar.Adlar(Kaplamalar.Tavan), "DisKaplama" => Kaplamalar.Adlar(Kaplamalar.DisDuvar), "IcKaplama" => Kaplamalar.Adlar(Kaplamalar.IcDuvar),
            "KimyasalHarc" => KimyasalHarclar.Adlar, _ => null,
        };

        private void GirdileriKur()
        {
            _girdi.SuspendLayout();
            string grup = null; var v = new PrefabrikGirdi();
            foreach (var p in Ozellikler)
            {
                var a = p.GetCustomAttribute<AlanAttribute>();
                if (a.Grup != grup)
                {
                    grup = a.Grup;
                    var l = new Label { Text = grup.ToUpper(Tr), AutoSize = false, Height = 26, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(38, 99, 184), TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 8, 0, 2) };
                    _girdi.Controls.Add(l); _girdi.SetColumnSpan(l, 2);
                    if (grup.StartsWith("Mimari"))
                    {
                        _okunan = new Label { AutoSize = true, MaximumSize = new Size(410, 0), ForeColor = Color.FromArgb(95, 100, 110), Font = new Font("Segoe UI", 8.25f, FontStyle.Italic), Margin = new Padding(2, 2, 0, 6), Text = "Altlıklar okunduğunda okunan değerler burada listelenir." };
                        _girdi.Controls.Add(_okunan); _girdi.SetColumnSpan(_okunan, 2);
                    }
                }
                Control c; var sec = Secenekler(p, a);
                if (p.PropertyType == typeof(bool)) c = new CheckBox { Text = "", AutoSize = true };
                else if (sec != null) { var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 420 }; cb.Items.AddRange(sec); c = cb; }
                else if (a.Serbest)
                {
                    var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDown };
                    if (p.Name == "Asik") cb.Items.AddRange(CKesit.SapkaListe().Select(k => (object)k.Ad).ToArray());
                    else { if (p.Name.EndsWith("Dikme")) cb.Items.Add(""); cb.Items.AddRange(CKesit.CListe().Select(k => (object)k.Ad).ToArray()); }
                    c = cb;
                }
                else c = new TextBox();
                string etiket = a.Etiket + (string.IsNullOrEmpty(a.Birim) ? "" : $" ({a.Birim})");
                var lb = new Label { Text = etiket, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Height = 25 };
                if (!string.IsNullOrEmpty(a.Aciklama)) { var tt = new ToolTip { AutoPopDelay = 20000 }; tt.SetToolTip(lb, a.Aciklama); tt.SetToolTip(c, a.Aciklama); }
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

        private void FormaYaz(PrefabrikGirdi g)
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
                _dwg = g.DwgYolu ?? ""; _temel = g.TemelYolu ?? "";
            }
            finally { _yukleniyor = false; }
        }

        internal PrefabrikGirdi Oku()
        {
            var g = new PrefabrikGirdi { DwgYolu = _dwg, TemelYolu = _temel };
            foreach (var p in Ozellikler)
            {
                var c = _alan[p.Name];
                try
                {
                    if (p.PropertyType == typeof(bool)) p.SetValue(g, ((CheckBox)c).Checked);
                    else if (p.PropertyType == typeof(double))
                    {
                        var t = c.Text.Trim();
                        if (t == "") { p.SetValue(g, 0.0); continue; }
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
        /// <summary>Altlıkları okur. kapak: mimari ilk kez açıldığında kapak bilgileri (il, ilçe, ada / parsel, kar bölgesi) forma yazılır.</summary>
        internal async Task DwgYukle(string mimari, string temel, bool kapak)
        {
            _durum.Text = "Altlıklar okunuyor: " + mimari;
            var g = Oku();
            try
            {
                var (mim, tem, kapakNot) = await Task.Run(() =>
                {
                    var notlar = new List<string>();
                    if (kapak) notlar = Program.KapakOku(g, mimari);
                    var m = MimariPlan.Oku(mimari, g.DuvarKatmani, g.PlanNo);
                    var t = File.Exists(temel) ? TemelAltlik.Oku(temel) : null;
                    return (m, t, notlar);
                });
                _mim = mim; _tem = tem; _dwg = mimari; _temel = File.Exists(temel) ? temel : ""; _okunanKatman = g.DuvarKatmani; _okunanPlan = g.PlanNo;
                if (kapak) { g.DwgYolu = _dwg; g.TemelYolu = _temel; FormaYaz(g); }
                _okunan.Text = "Okunan: " + string.Join("\n", _mim.Okunanlar.Concat(_tem?.Okunanlar ?? new()).Concat(kapakNot)) +
                               (_mim.Uyarilar.Count + (_tem?.Uyarilar.Count ?? 0) > 0 ? "\nUyarı: " + string.Join("\n", _mim.Uyarilar.Concat(_tem?.Uyarilar ?? new())) : "") +
                               (_tem == null ? "\nTemel altlığı seçilmedi: deprem parametreleri ve hatıl genişliği formdan alınır." : "");
            }
            catch (Exception ex) { _durum.Text = "Altlık okunamadı: " + ex.Message; return; }
            Text = "Hafif Çelik Yapı — " + Path.GetFileName(mimari);
            await Hesapla();
        }

        internal async Task Hesapla()
        {
            if (_mim == null) return;
            var g = Oku(); int no = ++_sira;
            // duvar katmanı ya da plan seçimi değiştiyse mimari yeniden okunur
            if (File.Exists(_dwg) && (g.DuvarKatmani != _okunanKatman || g.PlanNo != _okunanPlan)) { await DwgYukle(_dwg, _temel, false); return; }
            _durum.Text = "Hesaplanıyor…";
            PrefabrikHesap h; PrefabrikPafta p;
            try { (h, p) = await Task.Run(() => { var hh = new PrefabrikHesap(_mim, _tem, g); return (hh, CizimUret.Uret(hh)); }); }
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
            var y = h.Y; var uy = h.Uyarilar.Concat(y.Notlar).ToList();
            _durum.Text = $"{(h.HepsiYeterli ? "TÜM KONTROLLER YETERLİ" : "YETERSİZ KONTROL VAR — \"Yeterli Kesitleri Öner\"i kullanın")}.  " +
                          $"Çelik dış ölçüsü {(y.Cx1 - y.Cx0) / 1000:0.00} × {(y.Cy1 - y.Cy0) / 1000:0.00} m; {y.Paneller.Count} panel, {y.Makaslar.Count} makas konumu, {h.Gozler.Count} çapraz gözü, {y.Ankrajlar.Count(a => !a.Cekme)} + {y.Ankrajlar.Count(a => a.Cekme)} ankraj; çelik {p.CelikKg.ToString("0", Tr)} kg. " +
                          $"Kar {h.Kar.ToString("0.00", Tr)} kN/m², qp {h.Qp.ToString("0.000", Tr)} kN/m², Vt {h.Vt.ToString("0.0", Tr)} kN (SDS {h.Sds.ToString("0.000", Tr)}). ({h.HesapSuresi:0} ms)" +
                          (uy.Count > 0 ? "\r\n" + string.Join("\r\n", uy.Select(u => "• " + u)) : "");
            foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate();
        }

        // yalnız yetersiz eleman grupları büyütülür (yeterli kesitlere dokunulmaz, en çok 4 hesap)
        /// <summary>Formdaki kesitleri yok sayıp duvar kalınlıklarına uyan en hafif kesitlerden başlar, tüm kontroller sağlanana kadar yalnız gerekeni büyütür.</summary>
        private async void MinimumCoz()
        {
            if (_mim == null) { MessageBox.Show(this, "Önce mimari DWG açın.", Text); return; }
            Cursor = Cursors.WaitCursor; _durum.Text = "En hafif çözüm aranıyor (her deneme tam hesap; bir dakika kadar sürebilir)…";
            try
            {
                var g = Oku(); double eskiKg = _pafta?.CelikKg ?? 0;
                void Durum(string s) { try { BeginInvoke(() => _durum.Text = s); } catch { } }
                var (yeni, d, n, ok) = await Task.Run(() => { var r = PrefabrikHesap.MinimumCoz(_mim, _tem, g, out var dd, out int nn, out bool yy, Durum); return (r, dd, nn, yy); });
                yeni.DwgYolu = _dwg; yeni.TemelYolu = _temel;
                FormaYaz(yeni);
                await Hesapla();
                double yeniKg = _pafta?.CelikKg ?? 0;
                string agir = eskiKg > 0 && yeniKg > 0 ? $"\n\nÇelik: {eskiKg:N0} kg → {yeniKg:N0} kg ({yeniKg - eskiKg:+#,0;-#,0;0} kg)" : "";
                string sonuc = ok ? "Tüm kontroller sağlanıyor." : "DİKKAT: en kalın kesitlere çıkıldığı hâlde bazı kontroller sağlanmıyor; yetersiz kalemleri hesap ekranında inceleyin.";
                MessageBox.Show(this, sonuc + agir + "\n\nDeğişen girdiler:\n" + (d.Count == 0 ? "(yok)" : string.Join("\n", d)) + $"\n\n{n} hesap yapıldı.", "Minimumda Çöz");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
            finally { Cursor = Cursors.Default; }
        }

        private async void YetersizBuyut()
        {
            if (_mim == null) { MessageBox.Show(this, "Önce mimari DWG açın.", Text); return; }
            Cursor = Cursors.WaitCursor; _durum.Text = "Yalnız yetersiz kesitler büyütülüyor…";
            try
            {
                var g = Oku();
                var (yeni, d, n) = await Task.Run(() => { var r = PrefabrikHesap.YetersizBuyut(_mim, _tem, g, out var dd, out int nn); return (r, dd, nn); });
                yeni.DwgYolu = _dwg; yeni.TemelYolu = _temel;
                FormaYaz(yeni);
                await Hesapla();
                MessageBox.Show(this, (d.Count == 0 ? "Yetersiz kesit yok; değişiklik yapılmadı." : "Değişen (yalnız yetersiz gruplar):\n" + string.Join("\n", d)) + $"\n\n{n} hesap yapıldı.", "Yalnız Yetersizleri Büyüt");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
            finally { Cursor = Cursors.Default; }
        }

        private async void Oner()
        {
            if (_mim == null) { MessageBox.Show(this, "Önce mimari DWG açın.", Text); return; }
            Cursor = Cursors.WaitCursor; _durum.Text = "Kesitler aranıyor (her deneme tam hesap)…";
            try
            {
                var g = Oku();
                var (yeni, d) = await Task.Run(() => { var r = PrefabrikHesap.Oner(_mim, _tem, g, out var dd); return (r, dd); });
                yeni.DwgYolu = _dwg; yeni.TemelYolu = _temel;
                FormaYaz(yeni);
                await Hesapla();
                MessageBox.Show(this, d.Count == 0 ? "Değişiklik gerekmedi." : string.Join("\n", d), "Yeterli Kesitleri Öner");
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
            finally { Cursor = Cursors.Default; }
        }

        // ------------------------------------------------------------------ dosyalar
        private async void DwgSec(bool mimari)
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = mimari ? "Mimari proje (kat planı ve kapak)" : "Betonarme temel paftası (temel hatılları ve antet)" };
            string eski = mimari ? _dwg : (File.Exists(_temel) ? _temel : _dwg);
            if (File.Exists(eski)) d.InitialDirectory = Path.GetDirectoryName(eski);
            if (d.ShowDialog(this) != DialogResult.OK) return;
            if (mimari) await DwgYukle(d.FileName, _temel, true);
            else if (File.Exists(_dwg)) await DwgYukle(_dwg, d.FileName, false);
            else { _temel = d.FileName; _durum.Text = "Temel altlığı seçildi; mimari DWG'yi de açın."; }
        }

        private string Kaydet(string filtre, string ek)
        {
            using var d = new SaveFileDialog { Filter = filtre, FileName = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(_dwg) ? "HAFIF CELIK" : _dwg) + ek };
            if (File.Exists(_dwg)) d.InitialDirectory = Path.GetDirectoryName(_dwg);
            return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        private void RaporYaz()
        {
            if (_hesap == null) return;
            var y = Kaydet("PDF (*.pdf)|*.pdf", " HAFIF CELIK STATIK HESAP.pdf"); if (y == null) return;
            try { PrefabrikRapor.Uret(_hesap, y); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(y) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Rapor"); }
        }

        private void DwgYaz()
        {
            if (_pafta == null) return;
            var y = Kaydet("AutoCAD çizimi (*.dwg)|*.dwg", " HAFIF CELIK PROJE.dwg"); if (y == null) return;
            foreach (var kaynak in new[] { _dwg, _temel })
                if (File.Exists(kaynak) && string.Equals(Path.GetFullPath(y), Path.GetFullPath(kaynak), StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, "Altlık dosyasının üzerine yazılamaz; başka bir ad seçin.", "DWG"); return; }
            try { DwgYazici.Yaz(_pafta.Tum, y); MessageBox.Show(this, "Çizim kaydedildi:\n" + y, "DWG"); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "DWG"); }
        }

        private void GirdiKaydet()
        {
            var y = Kaydet("Hafif çelik girdisi (*.json)|*.json", " girdi.json"); if (y == null) return;
            File.WriteAllText(y, JsonSerializer.Serialize(Oku(), JsonAyar));
        }

        private async void GirdiAc()
        {
            using var d = new OpenFileDialog { Filter = "Hafif çelik girdisi (*.json)|*.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try { var g = JsonSerializer.Deserialize<PrefabrikGirdi>(File.ReadAllText(d.FileName), JsonAyar); FormaYaz(g); if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu, g.TemelYolu, false); else await Hesapla(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Girdi"); }
        }
    }

    internal static partial class Program
    {
        static partial void AnaUygulama(string[] args)
        {
            ApplicationConfiguration.Initialize();
            if (args.Length >= 2 && args[0] == "--simge") { Simge.Yaz(args[1], args.Length > 2 ? args[2] : null); return; }
            if (args.Length >= 2 && args[0] == "--ekran")
            {
                var f = new AnaForm { Otomatik = true };
                f.Shown += async (s, e) =>
                {
                    try
                    {
                        f.TestAta(Environment.GetEnvironmentVariable("PRF_TEST"));
                        if (args.Length >= 3) await f.DwgYukle(args[2], Environment.GetEnvironmentVariable("PRF_TEMEL") ?? "", true);
                        f.TestSekme(int.TryParse(Environment.GetEnvironmentVariable("PRF_SEKME"), out var sk) ? sk : 0);
                        for (int i = 0; i < 12; i++) { await Task.Delay(100); Application.DoEvents(); }
                        using var bmp = new Bitmap(f.Width, f.Height);
                        f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                        bmp.Save(args[1]);
                    }
                    catch (Exception ex) { File.WriteAllText(Path.ChangeExtension(args[1], ".txt"), ex.ToString()); }
                    f.Close();
                };
                Application.Run(f);
                return;
            }
            Application.Run(new AnaForm());
        }
    }
}
