using System.Globalization;
using Beykent.Proje;

namespace ProjePaneli
{
    /// <summary>
    /// Proje Paneli: proje klasörünün kartını (PROJE.json) gösterir. Kaynaklardan doldurur, eksikleri ve çelişkileri işaretler,
    /// mühendis onayını alır. Diğer programlar ortak bilgiyi bu karttan okur.
    /// </summary>
    public sealed class AnaForm : Form
    {
        public const string Surum = "1.0";
        private static readonly CultureInfo Tr = new("tr-TR");
        // Monolit paleti: fildişi zemin, kobalt başlık, turuncu vurgu
        private static readonly Color Fildisi = Color.FromArgb(246, 241, 231), Beton = Color.FromArgb(233, 226, 211), Kobalt = Color.FromArgb(31, 79, 163),
            Turuncu = Color.FromArgb(224, 122, 31), Koyu = Color.FromArgb(29, 36, 48), Gri = Color.FromArgb(91, 100, 114),
            EksikRenk = Color.FromArgb(253, 230, 226), CeliskiRenk = Color.FromArgb(253, 234, 208), OnayRenk = Color.FromArgb(226, 243, 232);

        private sealed class Satir
        {
            public AlanTanimi T; public Panel P; public TextBox Kutu; public Label Kaynak; public CheckBox Onay; public Button Aday; public Label Durum;
        }

        private ProjeKarti _kart;
        private GenelAyar _genel = GenelAyar.Yukle();
        private string _blok;            // seçili blok (null: ortak)
        private bool _kirli, _yukleniyor, _mesgul;
        /// <summary>Kaynak okuma sürmüyor (form görüntüsü almak için).</summary>
        public bool Hazir => !_mesgul && _kart != null;
        public void KirliSil() { _kirli = false; }
        private readonly List<Satir> _satirlar = new();
        private readonly Dictionary<string, TextBox> _dosyaKutu = new();
        private readonly Label _klasor = new() { AutoSize = false, ForeColor = Color.White, Font = new Font("Segoe UI", 9f), AutoEllipsis = true };
        private readonly Label _ozet = new() { AutoSize = false, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Koyu, TextAlign = ContentAlignment.MiddleLeft };
        private readonly TextBox _notlar = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
        private readonly ComboBox _blokSec = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170, Visible = false };
        private readonly Label _blokEtiket = new() { Text = "Blok:", AutoSize = true, Visible = false, Padding = new Padding(12, 7, 0, 0) };
        private readonly Panel _alanlar = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Fildisi };
        private readonly ToolTip _ipucu = new();
        private Button _doldur, _kaydet, _onayla;
        // Değişen kaynak dosyalar şeridi (yeni gelen, yeni sürüm, üzerine kaydedilmiş)
        private readonly FlowLayoutPanel _yeniSerit = new() { AutoSize = true, WrapContents = true, Visible = false, BackColor = Color.FromArgb(253, 234, 208), Dock = DockStyle.Fill, Padding = new Padding(6, 4, 6, 4), Margin = new Padding(0, 6, 0, 0) };
        private readonly Label _yeniYazi = new() { AutoSize = true, MaximumSize = new Size(880, 0), ForeColor = Color.FromArgb(120, 60, 0), Padding = new Padding(0, 4, 8, 2) };
        private List<(string Anahtar, string Yol, string Neden)> _degisen = new();
        private DateTime _sonDenetim = DateTime.MinValue;

        public AnaForm(string baslangic = null)
        {
            Text = $"Proje Paneli {Surum} — BEYKENT";
            Font = new Font("Segoe UI", 9f);
            AutoScaleMode = AutoScaleMode.Dpi; AutoScaleDimensions = new SizeF(96, 96);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(980, 900); MinimumSize = new Size(900, 600);
            BackColor = Fildisi; KeyPreview = true; AllowDrop = true;
            try { using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("ProjePaneli.Simge"); if (s != null) Icon = new Icon(s); } catch { }

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
            ana.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.Absolute, 118));
            Controls.Add(ana);

            // ---- başlık
            var bas = new Panel { Dock = DockStyle.Fill, BackColor = Kobalt, Margin = Padding.Empty };
            var serit = new Panel { Dock = DockStyle.Bottom, Height = 4, BackColor = Turuncu };
            var ad = new Label { Text = "Proje Paneli", ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 15f), AutoSize = true, Location = new Point(14, 4) };
            _klasor.SetBounds(16, 33, 600, 18); _klasor.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
            var sec = BasDugme("Klasör seç…", () => KlasorSec()); sec.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            var son = BasDugme("Son projeler ▾", null); son.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            son.Click += (_, _) => SonProjeler(son);
            bas.Controls.AddRange(new Control[] { ad, _klasor, sec, son, serit });
            bas.Resize += (_, _) => { son.Location = new Point(bas.Width - son.Width - 12, 12); sec.Location = new Point(son.Left - sec.Width - 8, 12); _klasor.Width = sec.Left - 30; };
            ana.Controls.Add(bas, 0, 0);

            // ---- dosyalar
            var dosyaGrup = new GroupBox { Text = "Proje dosyaları (kaynaklar)", Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(10, 8, 10, 0), Padding = new Padding(8, 4, 8, 6) };
            var dt = new TableLayoutPanel { ColumnCount = 4, AutoSize = true, Dock = DockStyle.Top };
            dt.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170)); dt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            dt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); dt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            foreach (var d in AlanKatalogu.Dosyalar)
            {
                string anahtar = d[0], filtre = d[2];
                var tb = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, BackColor = Color.White, Margin = new Padding(3, 3, 3, 2) };
                _dosyaKutu[anahtar] = tb;
                var b = new Button { Text = "Seç…", Width = 64, Height = 24, Margin = new Padding(3, 2, 0, 0) };
                b.Click += (_, _) => DosyaSec(Etkin(anahtar), filtre);
                var x = new Button { Text = "✕", Width = 28, Height = 24, Margin = new Padding(3, 2, 0, 0) };
                x.Click += (_, _) => DosyaAta(Etkin(anahtar), "");
                _ipucu.SetToolTip(x, "Bu dosyayı karttan çıkar");
                dt.Controls.Add(new Label { Text = d[1] + ":", AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 3, 0, 0) });
                dt.Controls.Add(tb); dt.Controls.Add(b); dt.Controls.Add(x);
            }
            var kullan = Dugme("Yenilerini oku", () => { _ = YenileriKullan(); }, true);
            var yoksay = Dugme("Şimdilik eskisi kalsın", Yoksay);
            _yeniSerit.Controls.AddRange(new Control[] { _yeniYazi, kullan, yoksay });
            _yeniSerit.SetFlowBreak(_yeniYazi, true);
            dt.Controls.Add(_yeniSerit); dt.SetColumnSpan(_yeniSerit, 4);
            Activated += (_, _) => { if ((DateTime.Now - _sonDenetim).TotalSeconds > 20) Denetle(); };   // AutoCAD/STA4CAD'den dönünce
            dosyaGrup.Controls.Add(dt);
            ana.Controls.Add(dosyaGrup, 0, 1);

            // ---- araç çubuğu
            var arac = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(10, 6, 10, 4), WrapContents = false };
            _doldur = Dugme("Kaynaklardan doldur", async () => await Doldur(), true);
            _onayla = Dugme("Tümünü onayla", TumunuOnayla);
            _kaydet = Dugme("Kaydet", () => Kaydet());
            var muellif = Dugme("Müellif bilgisi…", MuellifAyar);
            var goster = Dugme("Klasörü aç", () => { if (_kart != null && Directory.Exists(_kart.Klasor)) System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(_kart.Klasor) { UseShellExecute = true }); });
            arac.Controls.AddRange(new Control[] { _doldur, _onayla, _kaydet, muellif, goster, _blokEtiket, _blokSec });
            _blokSec.Margin = new Padding(4, 5, 0, 0);
            _blokSec.SelectedIndexChanged += (_, _) => { if (_yukleniyor) return; _blok = _blokSec.SelectedIndex <= 0 ? null : (string)_blokSec.SelectedItem; Goster(); };
            _ipucu.SetToolTip(_doldur, "Mimari / statik DWG kapağı, ST4 ve zemin etüdünden bilgileri okur. Dolu alanları ezmez; farklı değer çelişki olarak görünür.");
            _ipucu.SetToolTip(_onayla, "Dolu ve çelişkisiz bütün alanları onaylar.");
            ana.Controls.Add(arac, 0, 2);

            // ---- alanlar
            var cerceve = new Panel { Dock = DockStyle.Fill, Margin = new Padding(10, 0, 10, 0), BorderStyle = BorderStyle.FixedSingle, BackColor = Fildisi };
            cerceve.Controls.Add(_alanlar);
            ana.Controls.Add(cerceve, 0, 3);
            AlanlariKur();

            // ---- durum
            var alt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(10, 4, 10, 8) };
            alt.RowStyles.Add(new RowStyle(SizeType.Absolute, 26)); alt.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            alt.Controls.Add(_ozet, 0, 0); alt.Controls.Add(_notlar, 0, 1);
            ana.Controls.Add(alt, 0, 4);

            KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.S) { e.SuppressKeyPress = true; Kaydet(); } };
            DragEnter += (_, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            DragDrop += (_, e) =>
            {
                var f = (e.Data.GetData(DataFormats.FileDrop) as string[])?.FirstOrDefault();
                if (f != null) BeginInvoke(() => KlasorAc(Directory.Exists(f) ? f : Path.GetDirectoryName(f)));
            };
            FormClosing += (_, e) =>
            {
                if (!_kirli || _kart == null) return;
                var c = MessageBox.Show(this, "Kartta kaydedilmemiş değişiklik var. Kaydedilsin mi?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (c == DialogResult.Cancel) e.Cancel = true;
                else if (c == DialogResult.Yes && !Kaydet()) e.Cancel = true;
            };

            Goster();
            Shown += (_, _) =>
            {
                string k = baslangic;
                if (!string.IsNullOrEmpty(k) && !Directory.Exists(k) && File.Exists(k)) k = Path.GetDirectoryName(Path.GetFullPath(k));
                if (!string.IsNullOrEmpty(k) && Directory.Exists(k)) KlasorAc(k);
            };
        }

        // ------------------------------------------------------------------ yerleşim
        private Button BasDugme(string s, Action a)
        {
            var b = new Button { Text = s, AutoSize = true, Height = 28, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(47, 102, 201), Padding = new Padding(8, 0, 8, 0) };
            b.FlatAppearance.BorderColor = Color.FromArgb(120, 160, 230);
            if (a != null) b.Click += (_, _) => a();
            return b;
        }

        private Button Dugme(string s, Action a, bool vurgu = false)
        {
            var b = new Button { Text = s, AutoSize = true, Height = 30, Padding = new Padding(8, 0, 8, 0), Margin = new Padding(0, 0, 8, 0), FlatStyle = FlatStyle.Flat, BackColor = vurgu ? Turuncu : Color.White, ForeColor = vurgu ? Color.White : Koyu };
            b.FlatAppearance.BorderColor = vurgu ? Turuncu : Color.FromArgb(190, 182, 164);
            if (vurgu) b.Font = new Font("Segoe UI Semibold", 9f);
            b.Click += (_, _) => a();
            return b;
        }

        private void AlanlariKur()
        {
            const int EtiketX = 14, KutuX = 232, KutuW = 300, BirimX = 538, KaynakX = 600, OnayX = 786, AdayX = 862, SatirH = 29;
            int y = 6;
            foreach (var grup in AlanKatalogu.Gruplar)
            {
                var gb = new Label { Text = grup.ToUpper(Tr), Font = new Font("Segoe UI Semibold", 9.5f), ForeColor = Kobalt, AutoSize = true, Location = new Point(EtiketX - 4, y + 6) };
                var cz = new Panel { BackColor = Turuncu, Location = new Point(EtiketX - 4, y + 26), Size = new Size(920, 2) };
                _alanlar.Controls.Add(gb); _alanlar.Controls.Add(cz);
                if (y < 10)
                {
                    foreach (var (bx, bt) in new[] { (KaynakX, "Kaynak"), (OnayX, "Onay") })
                        _alanlar.Controls.Add(new Label { Text = bt, AutoSize = true, ForeColor = Gri, Font = new Font("Segoe UI", 8.25f), Location = new Point(bx, y + 9) });
                }
                y += 32;
                foreach (var t in AlanKatalogu.Alanlar.Where(a => a.Grup == grup))
                {
                    var s = new Satir { T = t };
                    s.P = new Panel { Location = new Point(4, y), Size = new Size(936, SatirH - 2), BackColor = Fildisi };
                    var et = new Label { Text = t.Etiket + (t.Zorunlu ? " *" : ""), AutoSize = false, Location = new Point(EtiketX - 4, 5), Size = new Size(KutuX - EtiketX - 4, 18), ForeColor = Koyu };
                    s.Kutu = new TextBox { Location = new Point(KutuX - 4, 2), Width = KutuW, BorderStyle = BorderStyle.FixedSingle };
                    var birim = new Label { Text = t.Birim, AutoSize = true, Location = new Point(BirimX - 4, 5), ForeColor = Gri };
                    s.Kaynak = new Label { AutoSize = false, Location = new Point(KaynakX - 4, 5), Size = new Size(OnayX - KaynakX - 6, 18), ForeColor = Gri, AutoEllipsis = true };
                    s.Onay = new CheckBox { Location = new Point(OnayX + 6, 4), Size = new Size(18, 18) };
                    s.Durum = new Label { AutoSize = true, Location = new Point(OnayX + 28, 5), Font = new Font("Segoe UI Semibold", 8.25f) };
                    s.Aday = new Button { Text = "Adaylar ▾", Location = new Point(AdayX - 4, 1), Size = new Size(74, 24), FlatStyle = FlatStyle.Flat, BackColor = Color.White, Visible = false };
                    s.Aday.FlatAppearance.BorderColor = Turuncu;
                    s.P.Controls.AddRange(new Control[] { et, s.Kutu, birim, s.Kaynak, s.Onay, s.Durum, s.Aday });
                    _alanlar.Controls.Add(s.P);
                    var ss = s;
                    s.Kutu.Leave += (_, _) => KutudanAl(ss);
                    s.Kutu.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; KutudanAl(ss); SelectNextControl(ss.Kutu, true, true, true, true); } };
                    s.Onay.CheckedChanged += (_, _) => { if (_yukleniyor || _kart == null) return; _kart.Onayla(ss.T.Anahtar, ss.Onay.Checked, _blok); _kirli = true; SatirGoster(ss); OzetGoster(); };
                    s.Aday.Click += (_, _) => AdayMenusu(ss);
                    _satirlar.Add(s);
                    y += SatirH;
                }
                y += 6;
            }
            _alanlar.Controls.Add(new Panel { Location = new Point(0, y), Size = new Size(1, 8) });   // alt boşluk
        }

        // ------------------------------------------------------------------ gösterim
        private string YazmaBlogu(AlanTanimi t)
        {
            if (_blok == null || _kart == null) return null;
            bool bloktaVar = _kart.Bloklar.TryGetValue(_blok, out var d) && d.TryGetValue(t.Anahtar, out var a) && a.Deger.Length > 0;
            return t.BlokOzel || bloktaVar ? _blok : null;
        }

        private void Goster()
        {
            _yukleniyor = true;
            bool var = _kart != null;
            _klasor.Text = var ? _kart.Klasor + (File.Exists(_kart.Yol) ? "" : "   (yeni kart — henüz kaydedilmedi)") : "Proje klasörünü seçin ya da pencereye sürükleyin.";
            foreach (var kv in _dosyaKutu)
            {
                // Blok seçiliyken ST4 / mimari / statik satırı bloğun kendi dosyasını gösterir; yoksa ortak dosya gri görünür
                string ek = Etkin(kv.Key), y = var ? _kart.Dosya(ek) : "";
                bool ortaktan = var && y.Length == 0 && ek != kv.Key && (y = _kart.Dosya(kv.Key)).Length > 0;
                kv.Value.Text = y.Length == 0 ? "" : Kisalt(y) + (ortaktan ? "   (ortak dosya — bu bloğun ayrı dosyası varsa Seç…)" : "");
                kv.Value.ForeColor = y.Length > 0 && !File.Exists(y) ? Color.Firebrick : ortaktan ? Color.Gray : Koyu;
                _ipucu.SetToolTip(kv.Value, y.Length > 0 && !File.Exists(y) ? "Dosya bulunamadı: " + y : y);
            }
            _doldur.Enabled = _kaydet.Enabled = _onayla.Enabled = var;
            bool blokVar = var && _kart.Bloklar.Count > 0;
            _blokSec.Visible = _blokEtiket.Visible = blokVar;
            if (blokVar)
            {
                var liste = new[] { "(ortak bilgiler)" }.Concat(_kart.Bloklar.Keys.OrderBy(x => x, StringComparer.Create(Tr, true))).ToArray();
                if (!liste.SequenceEqual(_blokSec.Items.Cast<string>())) { _blokSec.Items.Clear(); _blokSec.Items.AddRange(liste); }
                int i = _blok == null ? 0 : Array.IndexOf(liste, _blok);
                _blokSec.SelectedIndex = Math.Max(0, i);
                if (i < 0) _blok = null;
            }
            else _blok = null;
            foreach (var s in _satirlar) SatirGoster(s);
            _yukleniyor = false;
            OzetGoster();
        }

        private void SatirGoster(Satir s)
        {
            bool eski = _yukleniyor; _yukleniyor = true;
            var a = _kart?.Alan(s.T.Anahtar, _blok);
            s.Kutu.Enabled = _kart != null;
            s.Kutu.Text = _kart == null ? "" : _kart.Gosterim(s.T.Anahtar, _blok);
            bool dolu = a != null && a.Deger.Length > 0;
            bool celiski = _kart != null && _kart.Celiski(s.T.Anahtar, _blok), eksik = _kart != null && _kart.Eksik(s.T.Anahtar, _blok);
            bool bloktan = dolu && _blok != null && _kart.Bloklar.TryGetValue(_blok, out var bd) && bd.TryGetValue(s.T.Anahtar, out var ba) && ReferenceEquals(ba, a);
            s.Kaynak.Text = dolu ? a.Kaynak + (bloktan ? " · blok" : "") : "";
            _ipucu.SetToolTip(s.Kaynak, dolu && !string.IsNullOrEmpty(a.Ayrinti) ? a.Kaynak + ": " + a.Ayrinti : "");
            s.Onay.Enabled = dolu; s.Onay.Checked = dolu && a.Onay;
            s.Aday.Visible = dolu && a.Adaylar.Any(x => !ProjeKarti.Esit(s.T.Anahtar, x.Deger, a.Deger));
            var renk = eksik ? EksikRenk : celiski ? CeliskiRenk : dolu && a.Onay ? OnayRenk : Fildisi;
            s.P.BackColor = renk;
            s.Durum.Text = eksik ? "eksik" : celiski ? "çelişki" : "";
            s.Durum.ForeColor = eksik ? Color.Firebrick : Color.FromArgb(170, 85, 0);
            _yukleniyor = eski;
        }

        private void OzetGoster()
        {
            if (_kart == null) { _ozet.Text = ""; return; }
            int toplam = AlanKatalogu.Alanlar.Length, dolu = _kart.DoluSayisi(_blok), onayli = _kart.OnayliSayisi(_blok);
            int eksik = _kart.Eksikler(_blok).Count, celiski = _kart.Celiskiler(_blok).Count;
            _ozet.Text = $"{toplam} alandan {dolu} dolu · {onayli} onaylı · {eksik} eksik · {celiski} çelişki" + (_kirli ? "   — kaydedilmedi" : "");
            _ozet.ForeColor = eksik > 0 ? Color.Firebrick : celiski > 0 ? Color.FromArgb(170, 85, 0) : Color.FromArgb(34, 110, 70);
        }

        private string Kisalt(string yol)
        {
            try
            {
                string kok = _kart.Klasor.TrimEnd('\\') + "\\";
                return yol.StartsWith(kok, StringComparison.OrdinalIgnoreCase) ? yol.Substring(kok.Length) : yol;
            }
            catch { return yol; }
        }

        // ------------------------------------------------------------------ düzenleme
        private void KutudanAl(Satir s)
        {
            if (_yukleniyor || _kart == null) return;
            string yeni = s.Kutu.Text.Trim(), eski = _kart.Gosterim(s.T.Anahtar, _blok);
            if (yeni == eski) return;
            _kart.Yaz(s.T.Anahtar, yeni, YazmaBlogu(s.T));
            _kirli = true;
            SatirGoster(s); OzetGoster();
        }

        private void AdayMenusu(Satir s)
        {
            var a = _kart?.Alan(s.T.Anahtar, _blok);
            if (a == null) return;
            var m = new ContextMenuStrip();
            foreach (var x in a.Adaylar)
            {
                var aday = x;
                bool gecerli = ProjeKarti.Esit(s.T.Anahtar, x.Deger, a.Deger);
                string v = s.T.Sayi && ProjeKarti.SayiCoz(x.Deger, out var d) ? d.ToString("0.#####", Tr) : x.Deger;
                var it = new ToolStripMenuItem($"{v}   —   {x.Kaynak}{(string.IsNullOrEmpty(x.Ayrinti) ? "" : " (" + x.Ayrinti + ")")}") { Checked = gecerli };
                it.Click += (_, _) => { _kart.AdaySec(s.T.Anahtar, aday, _blok); _kirli = true; SatirGoster(s); OzetGoster(); };
                m.Items.Add(it);
            }
            m.Show(s.Aday, new Point(0, s.Aday.Height));
        }

        private void TumunuOnayla()
        {
            if (_kart == null) return;
            foreach (var s in _satirlar) s.Kutu.Parent?.Focus();
            int n = 0;
            foreach (var t in AlanKatalogu.Alanlar)
            {
                var a = _kart.Alan(t.Anahtar, _blok);
                if (a == null || a.Deger.Length == 0 || a.Onay || _kart.Celiski(t.Anahtar, _blok)) continue;
                a.Onay = true; n++;
            }
            if (n > 0) _kirli = true;
            Goster();
            int c = _kart.Celiskiler(_blok).Count;
            NotEkle($"{n} alan onaylandı." + (c > 0 ? $" {c} çelişkili alan onaylanmadı: \"Adaylar\" düğmesinden doğru değeri seçin." : ""));
        }

        private void MuellifAyar()
        {
            using var f = new Form { Text = "Müellif bilgisi (bütün projeler için)", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(430, 200), MaximizeBox = false, MinimizeBox = false, Font = Font, BackColor = Fildisi };
            var alanlar = new (string Etiket, Func<string> Al, Action<string> Ver)[]
            {
                ("Statik proje müellifi:", () => _genel.Muellif, v => _genel.Muellif = v),
                ("Mesleği:", () => _genel.MuellifMeslek, v => _genel.MuellifMeslek = v),
                ("Oda sicil no:", () => _genel.MuellifSicil, v => _genel.MuellifSicil = v),
                ("Büro tescil no:", () => _genel.BuroTescil, v => _genel.BuroTescil = v),
            };
            var kutular = new List<TextBox>();
            for (int i = 0; i < alanlar.Length; i++)
            {
                f.Controls.Add(new Label { Text = alanlar[i].Etiket, Location = new Point(16, 20 + i * 32), AutoSize = true });
                var tb = new TextBox { Location = new Point(170, 17 + i * 32), Width = 240, Text = alanlar[i].Al() };
                f.Controls.Add(tb); kutular.Add(tb);
            }
            var tamam = new Button { Text = "Kaydet", DialogResult = DialogResult.OK, Location = new Point(240, 156), Size = new Size(80, 28) };
            var vazgec = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel, Location = new Point(330, 156), Size = new Size(80, 28) };
            f.Controls.Add(tamam); f.Controls.Add(vazgec); f.AcceptButton = tamam; f.CancelButton = vazgec;
            if (f.ShowDialog(this) != DialogResult.OK) return;
            for (int i = 0; i < alanlar.Length; i++) alanlar[i].Ver(kutular[i].Text.Trim());
            _genel.Kaydet();
            if (_kart == null) return;
            // Kartta genel ayardan gelen (ya da boş) müellif alanları yeni bilgiyle güncellenir; elle yazılmış olana dokunulmaz
            foreach (var (anahtar, v) in new[] { ("Taraflar.Muellif", _genel.Muellif), ("Taraflar.MuellifMeslek", _genel.MuellifMeslek), ("Taraflar.MuellifSicil", _genel.MuellifSicil), ("Taraflar.BuroTescil", _genel.BuroTescil) })
            {
                var a = _kart.Alan(anahtar);
                if (a == null || a.Deger.Length == 0 || a.Kaynak == Kaynaklar.GenelAyar) { _kart.Yaz(anahtar, v, null, Kaynaklar.GenelAyar); _kirli = true; }
            }
            Goster();
        }

        // ------------------------------------------------------------------ dosyalar
        private static readonly Dictionary<string, string> DosyaKaynagi = new()
        {
            ["St4"] = Kaynaklar.St4, ["MimariDwg"] = Kaynaklar.MimariDwg, ["StatikDwg"] = Kaynaklar.StatikDwg, ["ZeminEtudu"] = Kaynaklar.Etut, ["SismikHarita"] = Kaynaklar.Sismik,
        };

        /// <summary>Blok seçiliyken bloğa özel dosya anahtarı ("St4@A"); değilse türün kendisi.</summary>
        private string Etkin(string tur) => _kart != null && _blok != null && AlanKatalogu.BlokDosyalari.Contains(tur) ? ProjeKarti.DosyaAnahtari(tur, _blok) : tur;

        private void DosyaSec(string anahtar, string filtre)
        {
            if (_kart == null) { MessageBox.Show(this, "Önce proje klasörünü seçin.", Text); return; }
            using var d = new OpenFileDialog { Filter = filtre + "|Tüm dosyalar|*.*" };
            string y = _kart.Dosya(anahtar); if (y.Length == 0) y = _kart.Dosya(ProjeKarti.DosyaTuru(anahtar));
            d.InitialDirectory = File.Exists(y) ? Path.GetDirectoryName(y) : _kart.Klasor;
            if (d.ShowDialog(this) == DialogResult.OK) DosyaAta(anahtar, d.FileName);
        }

        private void DosyaAta(string anahtar, string yol)
        {
            if (_kart == null) return;
            if (string.Equals(_kart.Dosya(anahtar), yol, StringComparison.OrdinalIgnoreCase)) return;
            _kart.Dosyalar[anahtar] = yol;
            _kart.Yoksayilan.Remove(anahtar);
            if (yol.Length > 0) _kart.ElleSecilen.Add(anahtar); else _kart.ElleSecilen.Remove(anahtar);   // elle seçilen kendiliğinden değiştirilmez
            _kart.AdaylariSil(DosyaKaynagi[ProjeKarti.DosyaTuru(anahtar)], ProjeKarti.DosyaBlogu(anahtar));   // eski dosyanın önerileri geçersiz
            _kirli = true;
            Goster();
            if (yol.Length > 0) NotEkle($"{Path.GetFileName(yol)} seçildi. Bilgileri almak için \"Kaynaklardan doldur\"a basın.");
        }

        // ------------------------------------------------------------------ klasör / kart
        private void KlasorSec()
        {
            using var d = new FolderBrowserDialog { Description = "Proje klasörünü seçin", UseDescriptionForTitle = true };
            if (_kart != null && Directory.Exists(_kart.Klasor)) d.SelectedPath = _kart.Klasor;
            else if (_genel.SonKlasorler.Count > 0 && Directory.Exists(Path.GetDirectoryName(_genel.SonKlasorler[0]) ?? "")) d.SelectedPath = Path.GetDirectoryName(_genel.SonKlasorler[0]);
            if (d.ShowDialog(this) == DialogResult.OK) KlasorAc(d.SelectedPath);
        }

        private void SonProjeler(Control c)
        {
            var m = new ContextMenuStrip();
            foreach (var k in _genel.SonKlasorler.Where(Directory.Exists))
            {
                string kk = k;
                m.Items.Add(k, null, (_, _) => KlasorAc(kk));
            }
            if (m.Items.Count == 0) m.Items.Add("(henüz açılmış proje yok)").Enabled = false;
            m.Show(c, new Point(0, c.Height));
        }

        public void KlasorAc(string klasor)
        {
            if (_kirli && _kart != null)
            {
                var c = MessageBox.Show(this, "Açık kartta kaydedilmemiş değişiklik var. Kaydedilsin mi?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (c == DialogResult.Cancel || (c == DialogResult.Yes && !Kaydet())) return;
            }
            try
            {
                string yol = ProjeKarti.KartYolu(klasor);
                bool yeni = !File.Exists(yol);
                _kart = yeni ? ProjeKarti.Yeni(klasor) : ProjeKarti.Yukle(yol);
                _blok = null; _kirli = false; _notlar.Clear();
                // Kartta kayıtlı olmayan dosyalar klasörden tahmin edilir
                var bulunan = yeni ? DosyaBul.Tara(klasor) : new Dictionary<string, string>();   // mevcut kartta değişiklikler şeritte sorulur
                foreach (var kv in bulunan)
                    { _kart.Dosyalar[kv.Key] = kv.Value; _kart.BlokEkle(ProjeKarti.DosyaBlogu(kv.Key)); }
                _genel.SonKlasorEkle(klasor); _genel.Kaydet();
                Goster();
                if (yeni)
                {
                    NotEkle("Bu klasörde kart yok: kaynak dosyalar bulundu. Okumak için \"Kaynaklardan doldur\" düğmesine basın.");
                }
                else { NotEkle($"Kart açıldı (son kayıt {_kart.Guncelleme:dd.MM.yyyy HH:mm})."); Denetle(); }
            }
            catch (Exception ex) { MessageBox.Show(this, "Kart açılamadı: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        // ------------------------------------------------------------------ değişen kaynaklar
        /// <summary>Klasörü tarar: yeni gelen, yeni sürümü çıkan ya da üzerine kaydedilen kaynak dosya varsa şeridi gösterir.</summary>
        private async void Denetle()
        {
            if (_kart == null || _mesgul || !Directory.Exists(_kart.Klasor)) return;
            var kart = _kart; _sonDenetim = DateTime.Now;
            List<(string Anahtar, string Yol, string Neden)> l;
            try { l = await Task.Run(() => DosyaBul.Degisenler(kart)); } catch { return; }
            if (kart != _kart || _mesgul || IsDisposed) return;
            // Kendiliğinden okuma yok: değişiklik yalnız şeritte bildirilir, mühendis isterse okutur
            _degisen = l;
            _yeniSerit.Visible = l.Count > 0;
            if (l.Count > 0)
                _yeniYazi.Text = "Kaynak dosyalar değişmiş:   " + string.Join("   ·   ", l.Select(x => $"{AlanKatalogu.DosyaEtiketi(x.Anahtar)} → {Path.GetFileName(x.Yol)} ({x.Neden})"));
        }

        private async Task YenileriKullan()
        {
            if (_kart == null || _degisen.Count == 0) return;
            var once = AlanKatalogu.Alanlar.ToDictionary(t => t.Anahtar, t => _kart.Gosterim(t.Anahtar));
            int celiskiOnce = _kart.Celiskiler().Count;
            var yalniz = _degisen.Select(x => x.Anahtar).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var (a, yol, _) in _degisen) { _kart.Dosyalar[a] = yol; _kart.Yoksayilan.Remove(a); _kart.BlokEkle(ProjeKarti.DosyaBlogu(a)); _kart.AdaylariSil(DosyaKaynagi[ProjeKarti.DosyaTuru(a)], ProjeKarti.DosyaBlogu(a)); }
            _degisen = new(); _yeniSerit.Visible = false;
            await Doldur(yalniz);
            var deg = AlanKatalogu.Alanlar.Where(t => once[t.Anahtar] != _kart.Gosterim(t.Anahtar))
                .Select(t => $"{t.Etiket}: {(once[t.Anahtar].Length == 0 ? "(boş)" : once[t.Anahtar])} → {_kart.Gosterim(t.Anahtar)}").ToList();
            NotEkle(deg.Count == 0 ? "Yeni dosyalar okundu: değerlerde değişiklik yok." : "Değişen alanlar: " + string.Join("; ", deg));
            int c = _kart.Celiskiler().Count - celiskiOnce;
            if (c > 0) NotEkle($"{c} alanda yeni dosya karttakinden farklı değer veriyor : turuncu satırlarda \"Adaylar\"dan seçin.");
        }

        private void Yoksay()
        {
            if (_kart == null) return;
            foreach (var (a, yol, _) in _degisen)
            {
                if (string.Equals(yol, _kart.Dosya(a), StringComparison.OrdinalIgnoreCase)) _kart.DosyaOkundu(a);   // üzerine kaydedilmiş: bu hâli kabul
                else _kart.Yoksayilan[a] = yol;
            }
            _degisen = new(); _yeniSerit.Visible = false; _kirli = true; OzetGoster();
        }

        private async Task Doldur(HashSet<string> yalniz = null)
        {
            if (_kart == null) return;
            ActiveControl = null;
            var kart = _kart; var notlar = new List<string>();
            UseWaitCursor = true; Enabled = false; _mesgul = true;
            try
            {
                await Task.Run(() => Okuyucular.HepsiniOku(kart, notlar, d => { try { BeginInvoke(() => _ozet.Text = d); } catch { } }, yalniz));
                _kirli = true;
                foreach (var n in notlar) NotEkle(n);
                if (!AlanKatalogu.Dosyalar.Any(d => File.Exists(kart.Dosya(d[0])))) NotEkle("Hiç kaynak dosya seçili değil: yukarıdan ST4, DWG veya zemin etüdünü seçin.");
            }
            catch (Exception ex) { NotEkle("Okuma hatası: " + ex.Message); }
            finally { UseWaitCursor = false; Enabled = true; _mesgul = false; Goster(); }
        }

        private bool Kaydet()
        {
            if (_kart == null) return false;
            ActiveControl = null;   // düzenlenen kutu karta işlensin
            try
            {
                _kart.Kaydet();
                _kirli = false;
                Goster();
                NotEkle("Kaydedildi: " + _kart.Yol);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Kart kaydedilemedi: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }

        private void NotEkle(string s)
        {
            _notlar.AppendText((_notlar.TextLength > 0 ? "\r\n" : "") + DateTime.Now.ToString("HH:mm:ss") + "  " + s);
        }
    }
}
