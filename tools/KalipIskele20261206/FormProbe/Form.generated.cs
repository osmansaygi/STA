using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
namespace ST4Yardimci {
    internal sealed class KalipIskeleMetrajForm : Beykent.Monolit.MonolitForm
    {
        internal KalipIskeleMetraj Proje;
        internal bool Ayrinti => _ayrinti.Checked;
        private readonly DataGridView _grid, _ozet;
        private readonly TabControl _sekmeler;
        private readonly Label _bilgi;
        private readonly CheckBox _ayrinti;
        private readonly Button _ciz;
        private readonly TextBox _yol;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private readonly Dictionary<KalipIskeleMetraj.Bolge, double> _ilkTavan = new Dictionary<KalipIskeleMetraj.Bolge, double>();
        internal KalipIskeleMetrajForm(string son)
        {
            Text = "Kalıp İskele Metrajı";
            ClientSize = new System.Drawing.Size(960, 580);
            MinimumSize = new System.Drawing.Size(900, 540);
            StartPosition = FormStartPosition.CenterScreen;
            _yol = new TextBox { Left = 12, Top = 14, Width = 810, ReadOnly = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var sec = new Button { Text = "ST4 seç…", Left = 830, Top = 12, Width = 118, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            sec.Click += (s, e) => { using (var d = new OpenFileDialog { Filter = "STA4CAD (*.st4)|*.st4", CheckFileExists = true }) { if (File.Exists(_yol.Text)) d.InitialDirectory = Path.GetDirectoryName(_yol.Text); if (d.ShowDialog(this) == DialogResult.OK) Yukle(d.FileName); } };
            Controls.Add(_yol); Controls.Add(sec);
            _sekmeler = new TabControl { Left = 12, Top = 50, Width = 936, Height = 416, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            var ozetSayfa = new TabPage("Kat özeti");
            var ayarSayfa = new TabPage("Bölge ayarları");
            _sekmeler.TabPages.Add(ozetSayfa); _sekmeler.TabPages.Add(ayarSayfa);
            Controls.Add(_sekmeler);
            _ozet = new DataGridView { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
            foreach (var x in new[] { new[] { "Kat", "KAT" }, new[] { "Poz", "POZ NO" }, new[] { "Miktar", "İSKELE (m³)" }, new[] { "Durum", "DURUM" } })
                _ozet.Columns.Add(new DataGridViewTextBoxColumn { Name = x[0], HeaderText = x[1], SortMode = DataGridViewColumnSortMode.NotSortable });
            _ozet.Columns["Miktar"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            _ozet.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            ozetSayfa.Controls.Add(_ozet);
            ayarSayfa.Controls.Add(new Label { Left = 8, Top = 8, Width = 900, Height = 32, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = "Kotlar metre, bina tabanına göredir. Saçak/konsolda gerçek kurulumu seçin. Üçgen: net L, yatay b ≤ H/2." });
            _grid = new DataGridView { Left = 6, Top = 43, Width = 916, Height = 290, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells,
                SelectionMode = DataGridViewSelectionMode.CellSelect, EditMode = DataGridViewEditMode.EditOnEnter };
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Sec", HeaderText = "Al", Width = 35 });
            void Col(string n, string title, int width, bool read = false) { _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = n, HeaderText = title, Width = width, ReadOnly = read }); }
            Col("Ad", "Bölge / Kat", 145, true); Col("Alan", "Alan m²", 70, true); Col("Tavan", "Kalıp altı m", 75); Col("Taban", "Taban m", 75);
            _grid.Columns.Add(new DataGridViewComboBoxColumn { Name = "Tur", HeaderText = "Kurulum", Width = 125, DataSource = KalipIskeleMetraj.Turler });
            Col("L", "Üçgen L m", 70); Col("B", "Üçgen b m", 70);
            _grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Onay", HeaderText = "İncelendi", Width = 65 });
            Col("Not", "Durum / kaynak", 220, true);
            _grid.Columns["Not"].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            _grid.DataError += (s, e) => { e.ThrowException = false; _bilgi.Text = "Bölge ayarlarında geçerli kurulum türü veya sayı girin."; };
            ayarSayfa.Controls.Add(_grid);
            var topluTur = new ComboBox { Left = 8, Top = 345, Width = 175, DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            topluTur.Items.AddRange(KalipIskeleMetraj.Turler); topluTur.SelectedIndex = 0;
            var topluTaban = new TextBox { Left = 195, Top = 345, Width = 80, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var toplu = new Button { Left = 287, Top = 343, Width = 205, Text = "Seçili bölgelere uygula", Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var kontrol = new Button { Left = 505, Top = 343, Width = 145, Text = "Özeti güncelle", Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var ipucu = new ToolTip(); ipucu.SetToolTip(topluTaban, "Taban kotu (m). Boşsa mevcut taban korunur.");
            Disposed += (s, e) => ipucu.Dispose();
            toplu.Click += (s, e) =>
            {
                try
                {
                    _grid.EndEdit();
                    var secili = _grid.SelectedCells.Cast<DataGridViewCell>().Select(x => x.OwningRow).Distinct().ToList();
                    double? tab = topluTaban.Text.Trim().Length == 0 ? (double?)null : Sayi(topluTaban.Text);
                    foreach (var row in secili) { row.Cells["Tur"].Value = topluTur.SelectedItem; row.Cells["Onay"].Value = true; if (tab.HasValue) row.Cells["Taban"].Value = tab.Value.ToString("R", Inv); }
                    Guncelle(false);
                }
                catch (Exception ex) { _bilgi.Text = ex.Message; }
            };
            kontrol.Click += (s, e) => { if (Guncelle(false)) _sekmeler.SelectedIndex = 0; };
            ayarSayfa.Controls.Add(topluTur); ayarSayfa.Controls.Add(topluTaban); ayarSayfa.Controls.Add(toplu); ayarSayfa.Controls.Add(kontrol);
            _bilgi = new Label { Left = 12, Top = 478, Width = 936, Height = 44, Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                Text = "ST4 seçin, Metrajı çiz düğmesine basın ve çizimde yerini tıklayın." };
            Controls.Add(_bilgi);
            var scale = new Panel { Left = 12, Top = 538, Width = 245, Height = 28, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            var radios = BaPaftaOlcek.Secenekler(KalipIskeleMetrajRunner.OlcekAnahtar);
            radios[0].Location = new System.Drawing.Point(0, 2); radios[1].Location = new System.Drawing.Point(115, 2); scale.Controls.AddRange(radios); Controls.Add(scale);
            _ayrinti = new CheckBox { Left = 270, Top = 540, Width = 235, Text = "Ayrıntılı hesap dökümü", Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            Controls.Add(_ayrinti);
            _ciz = new Button { Text = "Metrajı çiz", Left = 680, Top = 536, Width = 145, Enabled = false, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            _ciz.Click += (s, e) => { if (Guncelle(false)) { Kaydet(Proje); DialogResult = DialogResult.OK; Close(); } };
            var iptal = new Button { Text = "İptal", Left = 837, Top = 536, Width = 110, DialogResult = DialogResult.Cancel, Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            Controls.Add(_ciz); Controls.Add(iptal); AcceptButton = _ciz; CancelButton = iptal;
            _sekmeler.SelectedIndexChanged += (s, e) => { if (_sekmeler.SelectedIndex == 0) Guncelle(false); };
            if (File.Exists(son)) Yukle(son);
        }
        private void Yukle(string yol)
        {
            Proje = null; _ciz.Enabled = false; _grid.Rows.Clear(); _ozet.Rows.Clear(); _ilkTavan.Clear(); _yol.Text = yol;
            try
            {
                Cursor = Cursors.WaitCursor;
                Proje = KalipIskeleMetrajRunner.Oku(yol); AyarlariOku(Proje);
                foreach (var b in Proje.Bolgeler)
                {
                    int i = _grid.Rows.Add(b.Secili, b.Kimlik + " " + b.Kaynak + " / " + b.KatAdi, b.AlanM2.ToString("0.###", Inv), b.TavanKot.ToString("0.######", Inv),
                        b.TabanKot?.ToString("0.######", Inv) ?? "", b.Tur, b.UcgenBoy.ToString("0.###", Inv), b.UcgenEn.ToString("0.###", Inv), b.Incelendi, b.Not);
                    _grid.Rows[i].Tag = b; _ilkTavan[b] = Math.Round(b.TavanKot, 6);
                }
                _ciz.Enabled = Proje.Bolgeler.Count > 0;
                Guncelle(false);
            }
            catch (Exception ex) { _bilgi.Text = "ST4 okunamadı: " + ex.Message; Proje = null; _ciz.Enabled = false; }
            finally { Cursor = Cursors.Default; }
        }
        private static double Sayi(object obj)
        {
            string s = Convert.ToString(obj, Inv).Trim();
            if ((!double.TryParse(s, NumberStyles.Float, Inv, out double n) && !double.TryParse(s, NumberStyles.Float, new CultureInfo("tr-TR"), out n)) || double.IsNaN(n) || double.IsInfinity(n))
                throw new FormatException("Geçerli sayı girin: " + s);
            return n;
        }
        private bool Guncelle(bool ciz)
        {
            if (Proje == null) return false;
            try
            {
                if (_grid.IsCurrentCellDirty) _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
                if (!_grid.EndEdit()) { _bilgi.Text = "Düzenlenen hücreye geçerli bir değer girin."; return false; }
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    var b = (KalipIskeleMetraj.Bolge)row.Tag;
                    b.Secili = Convert.ToBoolean(row.Cells["Sec"].Value);
                    if (!b.Secili) { row.Cells["Not"].Value = "Kapsam dışı"; continue; }
                    b.Tur = Convert.ToString(row.Cells["Tur"].Value, Inv);
                    b.Incelendi = Convert.ToBoolean(row.Cells["Onay"].Value);
                    string taban = Convert.ToString(row.Cells["Taban"].Value, Inv);
                    if (taban.Trim().Length == 0) b.ElleTaban = null;
                    else { double z = Sayi(taban); if (!b.TabanKot.HasValue || Math.Abs(z - b.TabanKot.Value) > 0.000001) b.ElleTaban = z; }
                    double tav = Sayi(row.Cells["Tavan"].Value);
                    if (Math.Abs(tav - _ilkTavan[b]) > 0.000001) { b.Tavan = new KalipIskeleMetraj.Duzlem { C = tav }; _ilkTavan[b] = tav; }
                    b.UcgenBoy = Sayi(row.Cells["L"].Value); b.UcgenEn = Sayi(row.Cells["B"].Value);
                    row.Cells["Not"].Value = b.Hata() ?? (b.Hacim > 0 ? KalipIskeleMetraj.Poz(b.Yukseklik.Value) + " / " + b.Hacim.ToString("0.00", Inv) + " m³" : b.Tur);
                    var poz = b.Yukseklik.HasValue ? KalipIskeleMetraj.Pozlar.FirstOrDefault(x => x.No == KalipIskeleMetraj.Poz(b.Yukseklik.Value)) : null;
                    row.Cells["Not"].ToolTipText = b.Not + (poz == null ? "" : "\r\n" + poz.No + " — " + poz.Aciklama + " [" + poz.Birim + "]");
                }
                var err = KalipIskeleMetrajRunner.Hatalar(Proje);
                _ozet.Rows.Clear();
                foreach (var kat in Proje.Bolgeler.Where(b => b.Secili).GroupBy(b => new { b.Kat, b.KatAdi }).OrderBy(g => g.Key.Kat))
                {
                    int eksik = kat.Count(b => b.Hata() != null);
                    var miktar = kat.Sum(b => b.Hacim);
                    string pozlar = string.Join(", ", kat.Where(b => b.Hacim > 0).Select(b => KalipIskeleMetraj.Poz(b.Yukseklik.Value)).Distinct().OrderBy(x => x));
                    _ozet.Rows.Add(kat.Key.KatAdi, pozlar.Length == 0 ? "—" : pozlar, miktar == 0 && eksik > 0 ? "—" : miktar.ToString("0.00", Inv),
                        eksik > 0 ? eksik + " bölge eksik" : "Hazır");
                }
                _bilgi.Text = string.Format(Inv, "Hesaplanan toplam: {0:0.00} m³. {1}", Proje.Bolgeler.Sum(b => b.Hacim),
                    err.Count == 0 ? "Metrajı çiz düğmesine basın, çizimde yerini tıklayın." : err.Count + " kontrol / eksik var. Metraj çizilir; eksik miktarlar — olarak gösterilir.");
                return true;
            }
            catch (Exception ex) { _bilgi.Text = ex.Message; return false; }
        }
        private static string AyarDosyasi(KalipIskeleMetraj p)
        {
            using (var sha = SHA256.Create())
                return "kalipiskele-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(p.Dosya).ToUpperInvariant() + "|" + File.GetLastWriteTimeUtc(p.Dosya).Ticks + "|" + new FileInfo(p.Dosya).Length))).Replace("-", "").Substring(0, 20) + ".ini";
        }
        internal static void AyarlariOku(KalipIskeleMetraj p)
        {
            var a = BaIni.Read(AyarDosyasi(p));
            foreach (var b in p.Bolgeler)
            {
                string s = BaIni.Get(a, b.Kimlik, ""); if (s.Length == 0) continue;
                var f = s.Split('|'); if (f.Length != 7 || !KalipIskeleMetraj.Turler.Contains(f[1])) continue;
                b.Secili = f[0] == "1"; b.Tur = f[1]; b.Incelendi = f[2] == "1";
                if (double.TryParse(f[3], NumberStyles.Float, Inv, out double z)) b.ElleTaban = z;
                if (double.TryParse(f[4], NumberStyles.Float, Inv, out double t)) b.Tavan = new KalipIskeleMetraj.Duzlem { C = t };
                if (double.TryParse(f[5], NumberStyles.Float, Inv, out double len)) b.UcgenBoy = len;
                if (double.TryParse(f[6], NumberStyles.Float, Inv, out double en)) b.UcgenEn = en;
            }
        }
        private static void Kaydet(KalipIskeleMetraj p)
        {
            BaIni.Write(AyarDosyasi(p), p.Bolgeler.Select(b => b.Kimlik + "=" + (b.Secili ? "1" : "0") + "|" + b.Tur + "|" + (b.Incelendi ? "1" : "0") + "|" +
                (b.ElleTaban?.ToString("R", Inv) ?? "") + "|" + (b.Tavan.X == 0 && b.Tavan.Y == 0 ? b.Tavan.C.ToString("R", Inv) : "") + "|" + b.UcgenBoy.ToString("R", Inv) + "|" + b.UcgenEn.ToString("R", Inv)).ToArray());
        }
    }
}

