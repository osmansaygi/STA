using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using G = ST4Yardimci.GenelMetrajDemir;
using Sayfa = ST4Yardimci.GenelMetrajExcel.Sayfa;
using SdFont = System.Drawing.Font;
using SdPoint = System.Drawing.Point;
using SdSize = System.Drawing.Size;
using SdColor = System.Drawing.Color;

namespace ST4Yardimci
{
    /// <summary>GENELMETRAJ formu: kaynaklar, sekmeli önizleme, Excel ve çizim.</summary>
    internal sealed class GenelMetrajForm : Beykent.Monolit.MonolitForm
    {
        private readonly GenelMetrajRunner.Durum _d;
        private readonly TextBox _txtSt4;
        private readonly Label _lblDemir, _lblSt4;
        private readonly TabControl _tabs;
        private readonly CheckBox _chkKirilim, _chkOzet, _chkDemir, _chkAntet, _chkBeton, _chkIskele;
        private DataGridView _antetGrid;
        private bool _yukleniyor;

        public GenelMetrajRunner.Islem Sonuc { get; private set; } = GenelMetrajRunner.Islem.Kapat;

        public GenelMetrajForm(GenelMetrajRunner.Durum d)
        {
            _d = d;
            Text = "Genel Metraj";
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MinimizeBox = false;
            Font = new SdFont("Segoe UI", 9f);
            ClientSize = new SdSize(980, 620);
            MinimumSize = new SdSize(760, 480);

            int y = 10;
            var btnPafta = new Button { Text = "Paftaları seç…", Location = new SdPoint(10, y), Size = new SdSize(130, 28) };
            btnPafta.Click += (s, e) => { Sonuc = GenelMetrajRunner.Islem.PaftaSec; Close(); };
            _lblDemir = new Label { Location = new SdPoint(150, y + 6), Size = new SdSize(810, 20), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(btnPafta);
            Controls.Add(_lblDemir);
            y += 36;

            var lbl = new Label { Text = "ST4 (beton/kalıp, iş iskelesi):", Location = new SdPoint(10, y + 5), AutoSize = true };
            _txtSt4 = new TextBox { Location = new SdPoint(190, y + 2), Size = new SdSize(560, 24), ReadOnly = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            var btnSt4 = new Button { Text = "Seç…", Location = new SdPoint(756, y), Size = new SdSize(70, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            var btnSt4Sil = new Button { Text = "Kaldır", Location = new SdPoint(832, y), Size = new SdSize(70, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnSt4.Click += (s, e) => St4Sec();
            btnSt4Sil.Click += (s, e) => { _d.St4Yolu = null; _d.Beton = null; _d.Iskele = null; _d.St4Hata = null; Yenile(); };
            Controls.AddRange(new Control[] { lbl, _txtSt4, btnSt4, btnSt4Sil });
            y += 32;
            _lblSt4 = new Label { Location = new SdPoint(10, y), Size = new SdSize(950, 20), ForeColor = SdColor.DimGray, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(_lblSt4);
            y += 24;

            _tabs = new TabControl { Location = new SdPoint(10, y), Size = new SdSize(960, 620 - y - 84), Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(_tabs);

            int by = 620 - 76;
            _chkKirilim = new CheckBox { Text = "Eleman kırılımı (döşeme / kiriş / kolon)", Location = new SdPoint(10, by), AutoSize = true, Checked = d.Kirilim, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            _chkKirilim.CheckedChanged += (s, e) => { _d.Kirilim = _chkKirilim.Checked; Yenile(); };
            Controls.Add(_chkKirilim);
            var olcek = BaPaftaOlcek.Secenekler(GenelMetrajRunner.OlcekAnahtar);
            var olcekPanel = new Panel { Location = new SdPoint(300, by - 3), Size = new SdSize(260, 24), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            olcek[0].Location = new SdPoint(2, 2);
            olcek[1].Location = new SdPoint(110, 2);
            olcekPanel.Controls.AddRange(olcek);
            Controls.Add(olcekPanel);
            by += 26;
            Controls.Add(new Label { Text = "Çizilecek tablolar:", Location = new SdPoint(10, by + 2), AutoSize = true, Anchor = AnchorStyles.Bottom | AnchorStyles.Left });
            CheckBox Cb(string t, int x, bool v, Action<bool> set)
            {
                var cb = new CheckBox { Text = t, Location = new SdPoint(x, by), AutoSize = true, Checked = v, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
                cb.CheckedChanged += (s, e) => set(cb.Checked);
                Controls.Add(cb);
                return cb;
            }
            _chkOzet = Cb("Özet", 130, d.CizOzet, v => d.CizOzet = v);
            _chkDemir = Cb("Demir", 195, d.CizDemir, v => d.CizDemir = v);
            _chkAntet = Cb("Pafta dökümü", 265, d.CizAntet, v => d.CizAntet = v);
            _chkBeton = Cb("Beton / kalıp", 375, d.CizBeton, v => d.CizBeton = v);
            _chkIskele = Cb("İş iskelesi", 485, d.CizIskele, v => d.CizIskele = v);

            var btnExcel = new Button { Text = "Excel'e aktar", Size = new SdSize(110, 30), Location = new SdPoint(980 - 10 - 76 - 6 - 110 - 6 - 110, 620 - 40), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var btnCiz = new Button { Text = "Tabloları çiz", Size = new SdSize(110, 30), Location = new SdPoint(980 - 10 - 76 - 6 - 110, 620 - 40), Anchor = AnchorStyles.Bottom | AnchorStyles.Right };
            var btnKapat = new Button { Text = "Kapat", Size = new SdSize(76, 30), Location = new SdPoint(980 - 10 - 76, 620 - 40), Anchor = AnchorStyles.Bottom | AnchorStyles.Right, DialogResult = DialogResult.Cancel };
            btnExcel.Click += (s, e) => ExcelAktar();
            btnCiz.Click += (s, e) => { Sonuc = GenelMetrajRunner.Islem.Ciz; Close(); };
            Controls.AddRange(new Control[] { btnExcel, btnCiz, btnKapat });
            CancelButton = btnKapat;

            Yenile();
        }

        private void St4Sec()
        {
            using (var dlg = new OpenFileDialog { Title = "STA4CAD projesi", Filter = "STA4CAD proje (*.st4)|*.st4", CheckFileExists = true })
            {
                string k = !string.IsNullOrEmpty(_d.St4Yolu) ? Path.GetDirectoryName(_d.St4Yolu) : (string.IsNullOrEmpty(_d.DwgYolu) ? null : Path.GetDirectoryName(_d.DwgYolu));
                if (!string.IsNullOrEmpty(k) && Directory.Exists(k)) dlg.InitialDirectory = k;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                Cursor = Cursors.WaitCursor;
                try { GenelMetrajRunner.St4Yukle(_d, dlg.FileName); }
                finally { Cursor = Cursors.Default; }
                Yenile();
            }
        }

        private void Yenile()
        {
            int secili = _tabs.SelectedIndex;
            double kg = _d.Antetler.Where(a => a.Dahil).Sum(a => a.DemirToplam);
            _lblDemir.Text = _d.Antetler.Count == 0
                ? "Demir: henüz pafta seçilmedi. Antet kutuları ve DONATIMETRAJ demir tablolarıyla birlikte paftaları seçin."
                : string.Format(Inv, "Demir: {0} paftadan {1:#,##0.00} kg.{2}{3}", _d.Antetler.Count(a => a.Dahil), kg,
                    _d.ToplamAtlandi > 0 ? " TOPLAM DEMIR METRAJI tablosu sayılmadı." : "",
                    _d.Uyarilar.Count > 0 ? "  ⚠ " + string.Join(" ", _d.Uyarilar) : "");
            _txtSt4.Text = _d.St4Yolu ?? "";
            _lblSt4.Text = _d.St4Hata ?? (_d.Beton == null && _d.Iskele == null ? "ST4 seçilmezse yalnız demir özeti çıkar. Beton/kalıp BETONKALIP, iş iskelesi KALIPISKELEMETRAJ hesabıyla alınır."
                : string.Format(Inv, "Beton/kalıp: {0} kat · İş iskelesi: {1} bölge (KALIPISKELEMETRAJ kayıtlı kararlarıyla).",
                    _d.Beton?.Katlar.Count ?? 0, _d.Iskele?.Bolgeler.Count ?? 0));
            _chkBeton.Enabled = _d.Beton != null;
            _chkIskele.Enabled = _d.Iskele != null;

            _tabs.SuspendLayout();
            _tabs.TabPages.Clear();
            var sayfalar = GenelMetrajRunner.Tablolar(_d, false);
            foreach (var s in sayfalar)
            {
                var tp = new TabPage(s.Ad);
                if (s.Ad == "Demir (pafta)") tp.Controls.Add(AntetGrid());
                else tp.Controls.Add(Grid(s));
                _tabs.TabPages.Add(tp);
            }
            if (secili >= 0 && secili < _tabs.TabPages.Count) _tabs.SelectedIndex = secili;
            _tabs.ResumeLayout();
        }

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static DataGridView YeniGrid() => new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
            BackgroundColor = SdColor.White,
            ClipboardCopyMode = DataGridViewClipboardCopyMode.EnableAlwaysIncludeHeaderText
        };

        private static DataGridView Grid(Sayfa s)
        {
            var g = YeniGrid();
            g.ReadOnly = true;
            foreach (string c in s.Sutunlar) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = c, SortMode = DataGridViewColumnSortMode.NotSortable });
            for (int i = 1; i < g.Columns.Count; i++) g.Columns[i].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            var kalin = new SdFont("Segoe UI", 9f, System.Drawing.FontStyle.Bold);
            for (int r = 0; r < s.Satirlar.Count; r++)
            {
                var row = s.Satirlar[r];
                int idx = g.Rows.Add(row.Select(v => (object)(v is double d ? d.ToString("#,##0.00", Inv) : v)).ToArray());
                if (s.Kalin.Contains(r)) { g.Rows[idx].DefaultCellStyle.Font = kalin; g.Rows[idx].DefaultCellStyle.BackColor = SdColor.FromArgb(0xE7, 0xE6, 0xE1); }
            }
            return g;
        }

        /// <summary>Pafta dökümü: Dahil, Kat (virgülle; ör. "ZEMİN KAT, 1. NORMAL KAT"), Eleman düzenlenebilir.</summary>
        private DataGridView AntetGrid()
        {
            var g = YeniGrid();
            _antetGrid = g;
            g.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Dahil", Width = 50 });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pafta (antet adı)", ReadOnly = true });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kat(lar)" });
            var el = new DataGridViewComboBoxColumn { HeaderText = "Eleman", FlatStyle = FlatStyle.Flat, MinimumWidth = 115 };
            el.Items.AddRange(G.Elemanlar);
            g.Columns.Add(el);
            var caplar = _d.Antetler.SelectMany(a => a.Kg.Keys).Distinct().OrderBy(c => c).ToList();
            bool hasir = _d.Antetler.Any(a => a.Hasir > 0);
            foreach (int c in caplar) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ø" + c, ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            if (hasir) g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "HASIR", ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            g.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "TOPLAM", ReadOnly = true, DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleRight } });
            _yukleniyor = true;
            foreach (var a in _d.Antetler)
            {
                if (!G.Elemanlar.Contains(a.Eleman)) a.Eleman = "Diğer";
                var r = new List<object> { a.Dahil, (a.Ad + " " + a.Benzer).Trim(), a.KatYazisi, a.Eleman };
                foreach (int c in caplar) r.Add((a.Kg.TryGetValue(c, out double v) ? v : 0).ToString("#,##0.00", Inv));
                if (hasir) r.Add(a.Hasir.ToString("#,##0.00", Inv));
                r.Add(a.DemirToplam.ToString("#,##0.00", Inv));
                int i = g.Rows.Add(r.ToArray());
                g.Rows[i].Tag = a;
                if (a.Katlar.Any(k => k.StartsWith("?", StringComparison.Ordinal))) g.Rows[i].Cells[2].Style.BackColor = SdColor.FromArgb(255, 236, 200);
            }
            _yukleniyor = false;
            g.CurrentCellDirtyStateChanged += (s, e) => { if (g.IsCurrentCellDirty && !(g.CurrentCell is DataGridViewTextBoxCell)) g.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            g.CellValueChanged += (s, e) =>
            {
                if (_yukleniyor || e.RowIndex < 0 || !(g.Rows[e.RowIndex].Tag is G.Antet a)) return;
                var cell = g.Rows[e.RowIndex].Cells[e.ColumnIndex];
                if (e.ColumnIndex == 0) a.Dahil = cell.Value is bool b && b;
                else if (e.ColumnIndex == 2)
                {
                    var katlar = (Convert.ToString(cell.Value) ?? "").Split(new[] { ',', ';', '+' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => G.KatAnahtari(x)).Where(x => x != "?").Distinct().ToList();
                    if (katlar.Count > 0) a.Katlar = katlar;
                }
                else if (e.ColumnIndex == 3) a.Eleman = Convert.ToString(cell.Value) ?? "Diğer";
                else return;
                BeginInvoke(new Action(Yenile));
            };
            g.DataError += (s, e) => { e.ThrowException = false; };
            return g;
        }

        private void ExcelAktar()
        {
            if (_d.Antetler.Count == 0 && _d.Beton == null && _d.Iskele == null)
            {
                MessageBox.Show(this, "Önce paftaları seçin veya ST4 projesini gösterin.", "Genel Metraj", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string klasor = !string.IsNullOrEmpty(_d.DwgYolu) ? Path.GetDirectoryName(_d.DwgYolu) : (!string.IsNullOrEmpty(_d.St4Yolu) ? Path.GetDirectoryName(_d.St4Yolu) : null);
            string ad = !string.IsNullOrEmpty(_d.DwgYolu) ? Path.GetFileNameWithoutExtension(_d.DwgYolu) : (!string.IsNullOrEmpty(_d.St4Yolu) ? Path.GetFileNameWithoutExtension(_d.St4Yolu) : "PROJE");
            using (var dlg = new SaveFileDialog { Title = "Excel'e aktar", Filter = "Excel çalışma kitabı (*.xlsx)|*.xlsx", FileName = ad + "_GENEL_METRAJ.xlsx", OverwritePrompt = true })
            {
                if (!string.IsNullOrEmpty(klasor) && Directory.Exists(klasor)) dlg.InitialDirectory = klasor;
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    GenelMetrajRunner.ExcelYaz(_d, dlg.FileName);
                }
                catch (IOException ex)
                {
                    MessageBox.Show(this, "Dosya yazılamadı (Excel'de açık olabilir):\n" + ex.Message, "Genel Metraj", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                catch (UnauthorizedAccessException ex)
                {
                    MessageBox.Show(this, "Dosya yazılamadı:\n" + ex.Message, "Genel Metraj", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try { Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(this, "Excel dosyası kaydedildi ama açılamadı:\n" + dlg.FileName + "\n" + ex.Message, "Genel Metraj"); }
            }
        }
    }
}
