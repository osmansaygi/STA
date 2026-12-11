using System.Text;

namespace RaporBirlestir
{
    /// <summary>
    /// "PROJE KOPYALA" sekmesi: tamamlanmış bir bloğun (ör. A) rapor PDF'leri ve çizim DWG'leri, adları ve içlerindeki
    /// blok adı yeni blokla (ör. B) değiştirilerek hedef klasöre kopyalanır. Kaynak dosyalar değişmez.
    /// </summary>
    internal sealed class ProjeKopyalaPaneli : UserControl
    {
        private sealed class Satir
        {
            public string Yol;
            public string YeniAd;
            public bool AdElle;
            public string Durum = "";
            public Color DurumRengi = Color.DimGray;
        }

        private readonly List<Satir> _satirlar = new();
        private readonly TextBox _eski = new() { Width = 70, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Center, CharacterCasing = CharacterCasing.Upper };
        private readonly TextBox _yeni = new() { Width = 70, Font = new Font("Segoe UI Semibold", 12f), TextAlign = HorizontalAlignment.Center, CharacterCasing = CharacterCasing.Upper };
        private readonly TextBox _hedef = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 4, 0) };
        private readonly CheckBox _bitinceAc = new() { Text = "Bitince klasörü aç", AutoSize = true, Checked = true, Margin = new Padding(12, 8, 3, 3) };
        private readonly Label _durum = new() { AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(0, 4, 0, 0) };
        private readonly DataGridView _tablo = new();
        private readonly Button _kopyala;
        private bool _hedefElle, _hedefAyarlaniyor, _calisiyor;

        public ProjeKopyalaPaneli()
        {
            BackColor = AnaForm.Fildisi;
            Padding = new Padding(10, 8, 10, 0);

            // --- üst: blok adları + açıklama
            var ust = new TableLayoutPanel { Dock = DockStyle.Top, Height = 92, ColumnCount = 6, RowCount = 2, BackColor = Color.White, Padding = new Padding(12, 8, 12, 6) };
            for (int i = 0; i < 5; i++) ust.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Label Etiket(string t) => new() { Text = t, AutoSize = true, Font = new Font("Segoe UI Semibold", 10.5f), Margin = new Padding(0, 8, 8, 0) };
            ust.Controls.Add(Etiket("Eski blok adı:"), 0, 0);
            ust.Controls.Add(_eski, 1, 0);
            ust.Controls.Add(new Label { Text = "→", AutoSize = true, Font = new Font("Segoe UI Semibold", 14f), ForeColor = AnaForm.Turuncu, Margin = new Padding(10, 2, 10, 0) }, 2, 0);
            ust.Controls.Add(Etiket("Yeni blok adı:"), 3, 0);
            ust.Controls.Add(_yeni, 4, 0);
            var aciklama = new Label
            {
                AutoSize = true,
                ForeColor = Color.FromArgb(70, 76, 88),
                Margin = new Padding(0, 6, 0, 0),
                Text = "Değişen yerler: dosya adı (MS_A_RPR → MS_B_RPR), kapakta \"BLOK ADI\" değeri ve \"A BLOK\" yazıları, antetteki blok adı " +
                       "(GIAD_A_BLOK), STA4CAD rapor başlığındaki \"PROJE : …_A\" ve \"(…_A_02.ST4)\". Tek başına \"A\" (aks, A-A kesiti) değişmez."
            };
            aciklama.MaximumSize = new Size(1000, 0);
            ust.Controls.Add(aciklama, 0, 1);
            ust.SetColumnSpan(aciklama, 6);
            _eski.TextChanged += (_, _) => AdlariYenile();
            _yeni.TextChanged += (_, _) => AdlariYenile();

            // --- düğmeler
            var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, Padding = new Padding(0, 6, 0, 0), BackColor = AnaForm.Fildisi };
            Button Dugme(string t, Action a)
            {
                var b = new Button { Text = t, AutoSize = true, Height = 28, BackColor = Color.White, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 6, 0) };
                b.FlatAppearance.BorderColor = Color.FromArgb(200, 192, 172);
                b.Click += (_, _) => a();
                dugmeler.Controls.Add(b);
                return b;
            }
            Dugme("Dosya ekle…", DosyaSec);
            Dugme("Klasör ekle…", KlasorEkleSec);
            Dugme("Kaldır", Kaldir);
            Dugme("Temizle", () => { _satirlar.Clear(); Yenile(); });
            dugmeler.Controls.Add(new Label
            {
                AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(12, 6, 0, 0),
                Text = "PDF ve DWG'leri (ya da klasörü) buraya sürükleyin. \"Yeni ad\" sütunu elle değiştirilebilir."
            });

            // --- tablo
            _tablo.Dock = DockStyle.Fill;
            _tablo.AllowUserToAddRows = false;
            _tablo.AllowUserToDeleteRows = false;
            _tablo.AllowUserToResizeRows = false;
            _tablo.RowHeadersVisible = false;
            _tablo.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _tablo.BackgroundColor = Color.White;
            _tablo.BorderStyle = BorderStyle.FixedSingle;
            _tablo.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _tablo.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _tablo.ColumnHeadersHeight = 28;
            _tablo.EnableHeadersVisualStyles = false;
            _tablo.ColumnHeadersDefaultCellStyle.BackColor = AnaForm.Kobalt;
            _tablo.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
            _tablo.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5f);
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kaynak dosya", ReadOnly = true, FillWeight = 34 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Klasör", ReadOnly = true, FillWeight = 22 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Yeni ad", FillWeight = 30 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Durum", ReadOnly = true, FillWeight = 30 });
            _tablo.Columns[2].DefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5f);
            _tablo.Columns[2].DefaultCellStyle.ForeColor = AnaForm.Kobalt;
            _tablo.CellValueChanged += (_, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= _satirlar.Count || e.ColumnIndex != 2 || _yenileniyor) return;
                var s = _satirlar[e.RowIndex];
                var ad = (_tablo.Rows[e.RowIndex].Cells[2].Value as string ?? "").Trim();
                if (ad.Length == 0) { s.AdElle = false; AdlariYenile(); return; }
                if (!Path.HasExtension(ad)) ad += Path.GetExtension(s.Yol);
                s.YeniAd = ad;
                s.AdElle = true;
            };
            _tablo.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex < 2) AnaForm.Ac(_satirlar[e.RowIndex].Yol); };
            _tablo.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete && !_tablo.IsCurrentCellInEditMode) Kaldir(); };
            _tablo.DataError += (_, e) => e.ThrowException = false;
            AllowDrop = true;
            _tablo.AllowDrop = true;
            foreach (Control c in new Control[] { this, _tablo })
            {
                c.DragEnter += (_, e) => e.Effect = e.Data!.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                c.DragDrop += (_, e) => { if (e.Data!.GetData(DataFormats.FileDrop) is string[] y) Ekle(y, true); };
            }

            // --- alt: hedef klasör + kopyala
            var alt = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 84, ColumnCount = 5, RowCount = 2, Padding = new Padding(12, 8, 12, 6), BackColor = Color.FromArgb(236, 229, 212) };
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            alt.Controls.Add(new Label { Text = "Hedef klasör:", AutoSize = true, Margin = new Padding(0, 8, 6, 0), Font = new Font("Segoe UI Semibold", 9.5f) }, 0, 0);
            alt.Controls.Add(_hedef, 1, 0);
            var gozat = new Button { Text = "…", Width = 34, Height = 27, Margin = new Padding(0, 3, 0, 0) };
            gozat.Click += (_, _) => HedefSec();
            alt.Controls.Add(gozat, 2, 0);
            alt.Controls.Add(_bitinceAc, 3, 0);
            _kopyala = new Button
            {
                Text = "KOPYALA",
                Width = 220,
                Height = 44,
                BackColor = AnaForm.Turuncu,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI Semibold", 12f),
                Margin = new Padding(14, 0, 0, 0)
            };
            _kopyala.FlatAppearance.BorderSize = 0;
            _kopyala.Click += async (_, _) => await Kopyala();
            alt.Controls.Add(_kopyala, 4, 0);
            alt.SetRowSpan(_kopyala, 2);
            alt.Controls.Add(_durum, 1, 1);
            alt.SetColumnSpan(_durum, 3);
            _hedef.TextChanged += (_, _) => { if (!_hedefAyarlaniyor) _hedefElle = _hedef.Text.Trim().Length > 0; AdlariYenile(); };

            var orta = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 0, 8) };
            orta.Controls.Add(_tablo);
            Controls.Add(orta);
            Controls.Add(dugmeler);
            Controls.Add(ust);
            Controls.Add(alt);
            Yenile();
        }

        // ---------------------------------------------------------------- liste

        private static readonly string[] KlasorUzantilari = { ".pdf", ".dwg" };

        private void DosyaSec()
        {
            using var d = new OpenFileDialog
            {
                Title = "Kopyalanacak rapor ve çizimler",
                Filter = "Rapor ve çizimler (*.pdf;*.dwg)|*.pdf;*.dwg|Tüm dosyalar (*.*)|*.*",
                Multiselect = true,
                InitialDirectory = AnaForm.BolumKlasoru("kopyala") ?? AnaForm.SonKlasor
            };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            AnaForm.BolumKlasoruKaydet("kopyala", Path.GetDirectoryName(d.FileNames[0]));
            Ekle(d.FileNames, false);
        }

        private void KlasorEkleSec()
        {
            using var d = new FolderBrowserDialog
            {
                Description = "Klasördeki PDF ve DWG'ler eklenir (alt klasörler hariç)",
                UseDescriptionForTitle = true,
                InitialDirectory = AnaForm.BolumKlasoru("kopyala") ?? AnaForm.SonKlasor
            };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            AnaForm.BolumKlasoruKaydet("kopyala", d.SelectedPath);
            Ekle(new[] { d.SelectedPath }, false);
        }

        public void Ekle(IEnumerable<string> yollar, bool surukle)
        {
            var eklenecek = new List<string>();
            foreach (var y in yollar)
            {
                if (Directory.Exists(y))
                    eklenecek.AddRange(Directory.GetFiles(y).Where(f => KlasorUzantilari.Contains(Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase));
                else if (File.Exists(y)) eklenecek.Add(y);
            }
            foreach (var y in eklenecek)
                if (!_satirlar.Any(s => string.Equals(s.Yol, y, StringComparison.OrdinalIgnoreCase)))
                    _satirlar.Add(new Satir { Yol = y });
            if (_eski.Text.Trim().Length == 0)
                foreach (var s in _satirlar)
                {
                    var t = BlokAdiKurali.Tahmin(Path.GetFileName(s.Yol));
                    if (t != null) { _eski.Text = t; break; }
                }
            Yenile();
        }

        private void Kaldir()
        {
            if (_calisiyor) return;
            var sec = _tablo.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).OrderByDescending(i => i).ToList();
            foreach (var i in sec) _satirlar.RemoveAt(i);
            Yenile();
        }

        private string Eski => _eski.Text.Trim();
        private string Yeni => _yeni.Text.Trim();

        /// <summary>Hedef klasör önerisi: kaynak klasör adında blok adı varsa yanındaki yeni blok klasörü (A_BLOK → B_BLOK), yoksa aynı klasör.</summary>
        private string HedefOner()
        {
            if (_satirlar.Count == 0) return "";
            var kaynak = Path.GetDirectoryName(_satirlar[0].Yol)!;
            if (Eski.Length == 0 || Yeni.Length == 0) return kaynak;
            var ad = Path.GetFileName(kaynak);
            var yeniAd = BlokAdiKurali.Degistir(ad, Eski, Yeni, out int n);
            if (n == 0 && string.Equals(ad, Eski, StringComparison.OrdinalIgnoreCase)) { yeniAd = BlokAdiKurali.Uydur(ad, Yeni); n = 1; }   // klasör adı yalnız "A"
            return n > 0 ? Path.Combine(Path.GetDirectoryName(kaynak) ?? kaynak, yeniAd) : kaynak;
        }

        private string HedefKlasor => _hedef.Text.Trim();

        private void AdlariYenile()
        {
            if (!_hedefElle)
            {
                _hedefAyarlaniyor = true;
                _hedef.Text = HedefOner();
                _hedefAyarlaniyor = false;
            }
            foreach (var s in _satirlar)
            {
                if (s.AdElle) continue;
                var ad = Path.GetFileName(s.Yol);
                s.YeniAd = Eski.Length > 0 && Yeni.Length > 0 ? BlokAdiKurali.DosyaAdi(ad, Eski, Yeni, out _) : ad;
            }
            Yenile();
        }

        private bool _yenileniyor;

        private void Yenile()
        {
            _yenileniyor = true;
            int secili = _tablo.CurrentCell?.RowIndex ?? -1;
            _tablo.Rows.Clear();
            foreach (var s in _satirlar)
            {
                s.YeniAd ??= Path.GetFileName(s.Yol);
                int i = _tablo.Rows.Add(Path.GetFileName(s.Yol), Path.GetDirectoryName(s.Yol), s.YeniAd, s.Durum.Length > 0 ? s.Durum : AdNotu(s));
                var r = _tablo.Rows[i];
                r.Cells[3].Style.ForeColor = s.Durum.Length > 0 ? s.DurumRengi : (AdNotu(s).StartsWith("!") ? AnaForm.Turuncu : Color.DimGray);
            }
            if (secili >= 0 && secili < _tablo.Rows.Count) _tablo.CurrentCell = _tablo.Rows[secili].Cells[0];
            _yenileniyor = false;
            int dwg = _satirlar.Count(s => s.Yol.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase));
            int pdf = _satirlar.Count(s => s.Yol.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));
            if (!_calisiyor)
                _durum.Text = _satirlar.Count == 0 ? "Liste boş."
                    : $"{_satirlar.Count} dosya ({pdf} PDF, {dwg} DWG)" +
                      (dwg > 0 && ProjeKopyala.CoreConsole() == null ? "  —  UYARI: AutoCAD 2027 Core Console bulunamadı, DWG'ler kopyalanamaz." : "");
        }

        /// <summary>Kopyalamadan önceki ad notu ("!" ile başlayan: dikkat).</summary>
        private string AdNotu(Satir s)
        {
            if (Eski.Length == 0 || Yeni.Length == 0) return "! eski ve yeni blok adını yazın";
            var hedef = HedefYolu(s);
            if (hedef != null && string.Equals(Path.GetFullPath(hedef), Path.GetFullPath(s.Yol), StringComparison.OrdinalIgnoreCase))
                return "! adda blok adı yok — yeni adı yazın ya da başka hedef klasör seçin";
            var uz = Path.GetExtension(s.Yol).ToLowerInvariant();
            return uz is ".pdf" or ".dwg" ? "hazır" : "yalnız adı değişir (içerik aynen kopyalanır)";
        }

        private string HedefYolu(Satir s)
        {
            var k = HedefKlasor;
            if (k.Length == 0 || string.IsNullOrEmpty(s.YeniAd)) return null;
            try { return Path.Combine(k, s.YeniAd); } catch { return null; }
        }

        private void HedefSec()
        {
            using var d = new FolderBrowserDialog
            {
                Description = "Kopyaların yazılacağı klasör",
                UseDescriptionForTitle = true,
                InitialDirectory = Directory.Exists(HedefKlasor) ? HedefKlasor : (_satirlar.Count > 0 ? Path.GetDirectoryName(_satirlar[0].Yol) : AnaForm.SonKlasor)
            };
            if (d.ShowDialog(this) == DialogResult.OK) _hedef.Text = d.SelectedPath;
        }

        // ---------------------------------------------------------------- kopyalama

        private async Task Kopyala()
        {
            if (_calisiyor) return;
            _tablo.EndEdit();
            if (_satirlar.Count == 0) { MessageBox.Show("Listede dosya yok.", "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (Eski.Length == 0 || Yeni.Length == 0) { MessageBox.Show("Eski ve yeni blok adını yazın.", "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (string.Equals(Eski, Yeni, StringComparison.OrdinalIgnoreCase)) { MessageBox.Show("Eski ve yeni blok adı aynı.", "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            if (HedefKlasor.Length == 0) { MessageBox.Show("Hedef klasörü seçin.", "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            var isler = new List<(Satir S, string Hedef)>();
            foreach (var s in _satirlar)
            {
                var h = HedefYolu(s);
                if (h == null || string.Equals(Path.GetFullPath(h), Path.GetFullPath(s.Yol), StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show($"\"{Path.GetFileName(s.Yol)}\" kendi üzerine yazılır: adında blok adı yok.\nYeni adı elle yazın ya da başka bir hedef klasör seçin.",
                        "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                isler.Add((s, h));
            }
            var cift = isler.GroupBy(x => x.Hedef, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (cift != null) { MessageBox.Show($"Birden fazla dosya aynı ada yazılacak:\n{Path.GetFileName(cift.Key)}", "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (isler.Any(x => x.S.Yol.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase)) && (ProjeKopyala.CoreConsole() == null || !File.Exists(ProjeKopyala.AcadDll())))
            {
                MessageBox.Show("DWG kopyalamak için AutoCAD 2027 (Core Console) ve programın yanında RaporBirlestirAcad.dll gerekir.", "Proje Kopyala", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var var_ = isler.Where(x => File.Exists(x.Hedef)).Select(x => Path.GetFileName(x.Hedef)).ToList();
            if (var_.Count > 0 && MessageBox.Show("Hedef klasörde şu dosyalar zaten var, üzerine yazılsın mı?\n\n" + string.Join("\n", var_.Take(20)) + (var_.Count > 20 ? $"\n… {var_.Count - 20} dosya daha" : ""),
                    "Proje Kopyala", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            _calisiyor = true;
            _kopyala.Enabled = false;
            foreach (var s in _satirlar) { s.Durum = "bekliyor"; s.DurumRengi = Color.DimGray; }
            Yenile();
            string eski = Eski, yeni = Yeni, klasor = HedefKlasor;
            var gunluk = new StringBuilder($"PROJE KOPYALA  {DateTime.Now:dd.MM.yyyy HH:mm}   {eski} → {yeni}\r\nHedef: {klasor}\r\n\r\n");
            int basarili = 0, hatali = 0, uyarili = 0;
            for (int i = 0; i < isler.Count; i++)
            {
                var (s, hedef) = isler[i];
                s.Durum = "kopyalanıyor…";
                s.DurumRengi = AnaForm.Kobalt;
                Yenile();
                _durum.Text = $"{i + 1}/{isler.Count}  {Path.GetFileName(s.Yol)}";
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var sonuc = await Task.Run(() => ProjeKopyala.DosyaKopyala(s.Yol, hedef, eski, yeni,
                        m => BeginInvoke(() => _durum.Text = $"{i + 1}/{isler.Count}  {Path.GetFileName(s.Yol)}  —  {m}")));
                    s.Durum = "✓ " + sonuc.Ozet();
                    s.DurumRengi = sonuc.Uyarilar.Count > 0 || sonuc.Degisen == 0 ? AnaForm.Turuncu : Color.FromArgb(30, 130, 60);
                    if (sonuc.Uyarilar.Count > 0 || sonuc.Degisen == 0) uyarili++;
                    basarili++;
                    gunluk.AppendLine($"== {s.Yol}\r\n   → {hedef}  ({sw.Elapsed.TotalSeconds:0.0} sn)\r\n{sonuc.Rapor(200)}\r\n");
                }
                catch (Exception ex)
                {
                    s.Durum = "HATA: " + ex.Message.Split('\n')[0];
                    s.DurumRengi = Color.Firebrick;
                    hatali++;
                    gunluk.AppendLine($"== {s.Yol}\r\n   HATA: {ex.Message}\r\n");
                }
                Yenile();
            }
            string gunlukYolu = null;
            try
            {
                Directory.CreateDirectory(klasor);
                gunlukYolu = Path.Combine(klasor, $"PROJE_KOPYALA_{eski}_{yeni}_{DateTime.Now:yyyyMMdd_HHmm}.txt");
                File.WriteAllText(gunlukYolu, gunluk.ToString(), new UTF8Encoding(true));
            }
            catch { gunlukYolu = null; }
            _calisiyor = false;
            _kopyala.Enabled = true;
            _durum.Text = $"Tamamlandı {DateTime.Now:HH:mm} — {basarili} dosya kopyalandı" + (hatali > 0 ? $", {hatali} hata" : "") + $" → {klasor}";
            MessageBox.Show($"{basarili} dosya kopyalandı" + (hatali > 0 ? $", {hatali} dosyada hata" : "") +
                            (uyarili > 0 ? $"\n{uyarili} dosyada uyarı var (Durum sütununa bakın)." : "") +
                            (gunlukYolu != null ? $"\n\nAyrıntılı liste: {Path.GetFileName(gunlukYolu)}" : ""),
                "Proje Kopyala", MessageBoxButtons.OK, hatali > 0 || uyarili > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            if (_bitinceAc.Checked && Directory.Exists(klasor)) AnaForm.Ac(klasor);
        }
    }
}
