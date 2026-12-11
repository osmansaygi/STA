using System.Globalization;
using System.Reflection;
using CelikCati;

namespace IstinatDuvari
{
    /// <summary>
    /// Betonarme konsol istinat duvarı: kesit listesi (plan DWG'den ya da elle), her kesit için form girdileri → anlık hesap, önizleme
    /// (kalıp görünüşünde ölçü / kot / yük yazısına tıklayıp değiştirme), zemin etüdü okuma, PDF rapor, çok kesitli DWG pafta ve metraj.
    /// </summary>
    public sealed class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly Dictionary<string, Control> _alan = new();
        private readonly TableLayoutPanel _girdi = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(6) };
        private readonly TabControl _sekme = new() { Dock = DockStyle.Fill };
        private readonly ListView _sonuc = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        private readonly ListView _kesit = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true, HideSelection = false, MultiSelect = false };
        private readonly TextBox _durum = new() { Dock = DockStyle.Bottom, Height = 96, Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control, Font = new Font("Segoe UI", 9.5f) };
        private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 450 };
        private readonly TextBox _duzenKutu = new() { Visible = false, BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 10f, FontStyle.Bold), TextAlign = HorizontalAlignment.Center };
        private readonly ToolTip _ipucu = new();
        private Panel _kalipPanel;
        private Duzen _duzen, _uzerinde;
        private IstinatProje _proje = new() { Kesitler = { new KesitKaydi { Ad = "3M", G = DuvarGirdi.Varsayilan() } } };
        private readonly CheckBox _tumAyar = new() { Text = "Tüm ayarları göster", AutoSize = true, Margin = new Padding(3, 6, 3, 2) };
        private readonly Dictionary<string, (Label Etiket, Control Kutu, AlanAttribute A)> _satir = new();
        private readonly List<(Label Baslik, string Grup)> _baslik = new();
        private DuvarGirdi _varsayilan = DuvarGirdi.Varsayilan();
        private int _secili;
        private DuvarHesap _hesap; private DuvarPafta _pafta; private List<(KesitKaydi K, DuvarHesap H)> _hepsi;
        private bool _yukleniyor; private int _sira;
        internal bool Otomatik;
        private string _dosyaAdi = "ISTINAT";
        private static string AyarYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "IstinatDuvari", "son.json");
        private static readonly PropertyInfo[] Ozellikler = typeof(DuvarGirdi).GetProperties().Where(p => p.GetCustomAttribute<AlanAttribute>() != null).ToArray();

        public AnaForm()
        {
            Text = "İstinat Duvarı — Hesap ve Çizim";
            Width = 1600; Height = 980; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9f);
            try { using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("IstinatDuvari.Simge"); if (s != null) Icon = new Icon(s); } catch { }
            var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6, 6, 6, 0) };
            void B(Control kap, string m, EventHandler e, bool vurgu = false)
            {
                var b = new Button { Text = m, AutoSize = true, Height = 30, Padding = new Padding(6, 0, 6, 0), FlatStyle = FlatStyle.System };
                if (vurgu) b.Font = new Font(Font, FontStyle.Bold);
                b.Click += e; kap.Controls.Add(b);
            }
            B(ust, "Plan DWG Aç…", (s, e) => PlanAc(), true);
            B(ust, "Zemin Etüdü Oku…", (s, e) => ZeminOku(), true);
            B(ust, "Boyut Öner", (s, e) => Oner(), true);
            B(ust, "Çizim (DWG)…", (s, e) => DwgYaz(), true);
            B(ust, "Hesap Raporu (PDF)…", (s, e) => RaporYaz(), true);
            B(ust, "Sta4CAD .ist Aç…", (s, e) => IstAc());
            B(ust, "Projeyi Kaydet…", (s, e) => GirdiKaydet());
            B(ust, "Proje Aç…", (s, e) => GirdiAc());

            // sol: kesit listesi + girdiler
            var sol = new Panel { Dock = DockStyle.Left, Width = 450 };
            var kesitKutu = new GroupBox { Text = "Kesitler (her yükseklik bir kesit; boy metraj ve başlık için)", Dock = DockStyle.Top, Height = 232, Padding = new Padding(6) };
            _kesit.Columns.Add("Kesit", 70); _kesit.Columns.Add("Görünen h (m)", 95, HorizontalAlignment.Right); _kesit.Columns.Add("H (m)", 60, HorizontalAlignment.Right); _kesit.Columns.Add("Boy (m)", 70, HorizontalAlignment.Right); _kesit.Columns.Add("Durum", 110);
            _kesit.SelectedIndexChanged += async (s, e) => { if (_yukleniyor || _kesit.SelectedIndices.Count == 0) return; int i = _kesit.SelectedIndices[0]; if (i != _secili) await KesitSec(i); };
            _kesit.DoubleClick += async (s, e) => await KesitDuzenle();
            var kdug = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 36 };
            B(kdug, "+ Kesit", async (s, e) => await KesitEkle());
            B(kdug, "Sil", async (s, e) => await KesitSil());
            B(kdug, "Ad / boy…", async (s, e) => await KesitDuzenle());
            kesitKutu.Controls.Add(_kesit); kesitKutu.Controls.Add(kdug);
            var girdiKap = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };
            _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 235)); _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            girdiKap.Controls.Add(_girdi);
            // girdi üst çubuğu: tüm ayarlar / varsayılana dön / varsayılan yap
            var ayar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(4, 2, 4, 0) };
            _tumAyar.CheckedChanged += (s, e) => Gorunurluk();
            ayar.Controls.Add(_tumAyar); ayar.SetFlowBreak(_tumAyar, true);
            B(ayar, "Ayarları varsayılana döndür", async (s, e) => await AyarSifirla());
            B(ayar, "Bu ayarları varsayılan yap", (s, e) => VarsayilanYap());
            _ipucu.SetToolTip(_tumAyar, "Kapalıyken yalnız sık değişen girdiler görünür. Gizli ayarlar (yönetmelik katsayıları, hesap yöntemi, donatı ayrıntısı) varsayılanından farklıysa burada sayısı yazılır ve etiketi turuncu görünür.");
            sol.Controls.Add(girdiKap); sol.Controls.Add(ayar); sol.Controls.Add(kesitKutu);
            GirdileriKur();

            foreach (var (ad, baslik) in new[] { ("kalip", "Kalıp kesiti — yazılara tıklayıp değiştirin"), ("kesit", "Kesit paftası (1/25)"), ("plan", "Vaziyet planı"), ("metraj", "Metraj özeti"), ("pafta", "Pafta") })
            {
                var sayfa = new TabPage(baslik) { BackColor = Color.White };
                var pn = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = ad };
                typeof(Panel).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(pn, true);
                pn.Paint += (s, e) => Ciz(pn, e.Graphics);
                pn.Resize += (s, e) => { pn.Invalidate(); _duzenKutu.Visible = false; };
                if (ad == "kalip")
                {
                    _kalipPanel = pn;
                    pn.MouseMove += (s, e) =>
                    {
                        var d = DuzenBul(e.Location); if (d == _uzerinde) return;
                        _uzerinde = d; pn.Cursor = d != null ? Cursors.Hand : Cursors.Default;
                        _ipucu.SetToolTip(pn, d != null ? $"{d.Ad}: {d.Deger.ToString("0.###", Tr)} {d.Birim} — tıklayıp değiştirin" : "");
                        pn.Invalidate();
                    };
                    pn.MouseClick += (s, e) => DuzenAc(DuzenBul(e.Location));
                    pn.Controls.Add(_duzenKutu);
                    _duzenKutu.KeyDown += async (s, e) =>
                    {
                        if (e.KeyCode == Keys.Escape) { _duzenKutu.Visible = false; e.SuppressKeyPress = true; }
                        else if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await DuzenUygula(); }
                    };
                    _duzenKutu.LostFocus += (s, e) => _duzenKutu.Visible = false;
                }
                sayfa.Controls.Add(pn); _sekme.TabPages.Add(sayfa);
            }
            DonatiSekmesiKur();
            _sonuc.Columns.Add("Kontrol", 520); _sonuc.Columns.Add("Etki", 110, HorizontalAlignment.Right); _sonuc.Columns.Add("Dayanım", 110, HorizontalAlignment.Right);
            _sonuc.Columns.Add("Birim", 80); _sonuc.Columns.Add("Oran", 70, HorizontalAlignment.Right); _sonuc.Columns.Add("Durum", 90); _sonuc.Columns.Add("Belirleyici durum", 200);
            var alt = new Panel { Dock = DockStyle.Bottom, Height = 300 };
            alt.Controls.Add(_sonuc); alt.Controls.Add(_durum);
            var orta = new Panel { Dock = DockStyle.Fill };
            orta.Controls.Add(_sekme); orta.Controls.Add(new Splitter { Dock = DockStyle.Bottom, Height = 5 }); orta.Controls.Add(alt);
            Controls.Add(orta); Controls.Add(sol); Controls.Add(ust);

            _zaman.Tick += async (s, e) => { _zaman.Stop(); await Hesapla(); };
            Shown += async (s, e) =>
            {
                if (Otomatik) { KesitListesi(); return; }
                try { if (File.Exists(AyarYolu)) _proje = IstinatProje.Oku(File.ReadAllText(AyarYolu)); } catch { }
                _secili = 0; Ortakla(); FormaYaz(_proje.Kesitler[0].G); KesitListesi();
                await Hesapla();
            };
            FormClosing += (s, e) => { if (Otomatik) return; try { Kaydet(); Directory.CreateDirectory(Path.GetDirectoryName(AyarYolu)); File.WriteAllText(AyarYolu, _proje.Kaydet()); } catch { } };
        }

        // ------------------------------------------------------------------ çizim paneli ve tıklayarak düzenleme
        private static RectangleF Alan(Panel pn) => new(30, 20, pn.Width - 60, pn.Height - 40);

        private void Ciz(Panel pn, Graphics g)
        {
            string ad = (string)pn.Tag;
            if (_pafta == null) { TextRenderer.DrawText(g, "Girdiler geçerli olduğunda duvar burada çizilir.", Font, new Rectangle(30, 30, pn.Width - 60, 60), Color.Gray, TextFormatFlags.WordBreak); return; }
            if (ad != "pafta" && !_pafta.Gorunusler.ContainsKey(ad))
            {
                string m = ad == "plan" ? "Vaziyet planı yok. \"Plan DWG Aç…\" ile istinat duvarlarının çizildiği planı yükleyin: katman adlarından (ör. 3m_ist) yükseklik, çizgilerden boy okunur, her yükseklik için kesit oluşturulur."
                                        : "Metraj için kesitlere boy girin (\"Ad / boy…\") ya da plan DWG'si yükleyin.";
                TextRenderer.DrawText(g, m, Font, new Rectangle(30, 30, pn.Width - 60, 120), Color.Gray, TextFormatFlags.WordBreak); return;
            }
            var c = _pafta.Acik(ad);
            CizimGdi.Ciz(g, Alan(pn), c);
            if (ad != "kalip") return;
            var t = CizimGdi.Donusum(Alan(pn), c); if (t == null) return;
            using var kalem = new Pen(Color.FromArgb(120, 38, 99, 184)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
            using var dolgu = new SolidBrush(Color.FromArgb(60, 255, 200, 60));
            foreach (var d in _pafta.Duzenler)
            {
                var r = Ekran(d, t.Value.Ileri);
                if (d == _uzerinde) g.FillRectangle(dolgu, r);
                g.DrawRectangle(kalem, r.X, r.Y, r.Width, r.Height);
            }
        }

        private static RectangleF Ekran(Duzen d, Func<double, double, PointF> ileri)
        {
            var a = ileri(d.X0, d.Y1); var b = ileri(d.X1, d.Y0);
            return RectangleF.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
        }

        private Duzen DuzenBul(Point p)
        {
            if (_pafta == null || _kalipPanel == null) return null;
            var t = CizimGdi.Donusum(Alan(_kalipPanel), _pafta.Acik("kalip")); if (t == null) return null;
            return _pafta.Duzenler.LastOrDefault(d => { var r = Ekran(d, t.Value.Ileri); r.Inflate(2, 2); return r.Contains(p); });
        }

        private void DuzenAc(Duzen d)
        {
            if (d == null) { _duzenKutu.Visible = false; return; }
            var t = CizimGdi.Donusum(Alan(_kalipPanel), _pafta.Acik("kalip")); if (t == null) return;
            var r = Ekran(d, t.Value.Ileri);
            _duzen = d;
            _duzenKutu.Width = Math.Max(80, (int)r.Width + 24); _duzenKutu.Left = (int)(r.X + r.Width / 2 - _duzenKutu.Width / 2); _duzenKutu.Top = (int)(r.Y + r.Height / 2 - _duzenKutu.Height / 2);
            _duzenKutu.Text = d.Deger.ToString("0.###", Tr);
            _duzenKutu.Visible = true; _duzenKutu.BringToFront(); _duzenKutu.Focus(); _duzenKutu.SelectAll();
            _ipucu.SetToolTip(_duzenKutu, $"{d.Ad} ({d.Birim}) — Enter: uygula, Esc: vazgeç");
        }

        private async Task DuzenUygula()
        {
            var d = _duzen; _duzenKutu.Visible = false; if (d == null) return;
            try
            {
                double v = Sayi(_duzenKutu.Text, d.Ad);
                var g = Oku(); d.Uygula(g, v); FormaYaz(g); await Hesapla();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        // ------------------------------------------------------------------ girdi alanları (öznitelikten)
        private void GirdileriKur()
        {
            _girdi.SuspendLayout();
            string grup = null;
            foreach (var p in Ozellikler)
            {
                var a = p.GetCustomAttribute<AlanAttribute>();
                if (a.Grup != grup)
                {
                    grup = a.Grup;
                    bool hepsiKesit = Ozellikler.Where(q => q.GetCustomAttribute<AlanAttribute>().Grup == grup && !q.GetCustomAttribute<AlanAttribute>().Ileri).All(q => q.GetCustomAttribute<AlanAttribute>().Kesit);
                    var l = new Label { Text = grup.ToUpper(Tr) + (hepsiKesit ? "  (bu kesite özel)" : ""), AutoSize = false, Height = 26, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(38, 99, 184), TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 8, 0, 2) };
                    _girdi.Controls.Add(l); _girdi.SetColumnSpan(l, 2); _baslik.Add((l, grup));
                }
                Control c;
                if (p.PropertyType == typeof(bool)) c = new CheckBox { Text = "", AutoSize = true };
                else if (a.Secenek != null) { var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList }; cb.Items.AddRange(a.Secenek); c = cb; }
                else if (p.Name == nameof(DuvarGirdi.CapListesi))
                {
                    var t = new TextBox { ReadOnly = true, Cursor = Cursors.Hand, BackColor = SystemColors.Window };
                    t.Click += (s, e) =>
                    {
                        using var f = new CapPenceresi(t.Text);
                        if (f.ShowDialog(this) == DialogResult.OK) t.Text = f.Sonuc;
                    };
                    c = t;
                }
                else c = new TextBox();
                bool grupKesit = Ozellikler.Where(q => q.GetCustomAttribute<AlanAttribute>().Grup == a.Grup && !q.GetCustomAttribute<AlanAttribute>().Ileri).All(q => q.GetCustomAttribute<AlanAttribute>().Kesit);
                string etiket = a.Etiket + (string.IsNullOrEmpty(a.Birim) ? "" : $" ({a.Birim})") + (a.Kesit && !grupKesit ? " · bu kesit" : !a.Kesit && grupKesit ? " · tüm kesitler" : "");
                var lb = new Label { Text = etiket, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Height = 25 };
                if (!string.IsNullOrEmpty(a.Aciklama)) { var tt = new ToolTip { AutoPopDelay = 20000 }; tt.SetToolTip(lb, a.Aciklama); tt.SetToolTip(c, a.Aciklama); }
                _girdi.Controls.Add(lb);
                c.Dock = DockStyle.Fill; c.Margin = new Padding(0, 1, 0, 1);
                _girdi.Controls.Add(c); _alan[p.Name] = c; _satir[p.Name] = (lb, c, a);
                switch (c)
                {
                    case CheckBox ch: ch.CheckedChanged += (s, e) => Degisti(); break;
                    case ComboBox cb: cb.SelectedIndexChanged += (s, e) => { if (p.Name == nameof(DuvarGirdi.Tur)) Gorunurluk(); Degisti(); }; break;
                    default: c.TextChanged += (s, e) => Degisti(); break;
                }
            }
            _girdi.ResumeLayout();
            FormaYaz(_varsayilan);
        }

        private static string Metni(object v) => v is double d ? Yaz(d) : v is bool b ? (b ? "1" : "0") : v?.ToString() ?? "";
        private static string KutuMetni(Control c) => c switch { CheckBox ch => ch.Checked ? "1" : "0", ComboBox cb => cb.SelectedItem?.ToString() ?? "", _ => c.Text.Trim() };

        /// <summary>Alanların görünürlüğü: ileri ayarlar yalnız "Tüm ayarlar" açıkken; türe özel alanlar yalnız o türde.</summary>
        private void Gorunurluk()
        {
            if (_satir.Count == 0) return;
            string tur = KutuMetni(_alan[nameof(DuvarGirdi.Tur)]);
            _girdi.SuspendLayout();
            foreach (var (lb, c, a) in _satir.Values)
            {
                bool gor = (!a.Ileri || _tumAyar.Checked) && (a.Turler == null || a.Turler.Contains(tur));
                lb.Visible = gor; c.Visible = gor;
            }
            foreach (var (l, grup) in _baslik) l.Visible = _satir.Values.Any(s => s.A.Grup == grup && s.Etiket.Visible);
            _girdi.ResumeLayout();
            FarkGoster();
        }

        /// <summary>İleri ayarlardan varsayılandan farklı olanlar turuncu; gizliyse sayısı onay kutusunda.</summary>
        private void FarkGoster()
        {
            int gizli = 0;
            foreach (var p in Ozellikler)
            {
                var (lb, c, a) = _satir[p.Name]; if (!a.Ileri || a.Kesit) continue;
                bool fark = !string.Equals(KutuMetni(c).Replace('.', ','), Metni(p.GetValue(_varsayilan)), StringComparison.Ordinal);
                lb.ForeColor = fark ? Color.FromArgb(200, 100, 0) : SystemColors.ControlText;
                if (fark && !lb.Visible) gizli++;
            }
            _tumAyar.Text = "Tüm ayarları göster" + (gizli > 0 ? $"  ({gizli} gizli ayar varsayılandan farklı)" : "");
            _tumAyar.ForeColor = gizli > 0 ? Color.FromArgb(200, 100, 0) : SystemColors.ControlText;
        }

        /// <summary>İleri (ortak) ayarları varsayılana döndürür; proje, zemin, deprem ve geometri değerlerine dokunmaz.</summary>
        private async Task AyarSifirla()
        {
            DuvarGirdi g; try { g = Oku(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); return; }
            var degisen = Ozellikler.Where(p => { var a = _satir[p.Name].A; return a.Ileri && !a.Kesit && !Equals(p.GetValue(g), p.GetValue(_varsayilan)); }).ToList();
            if (degisen.Count == 0) { MessageBox.Show(this, "Bütün ayarlar zaten varsayılan değerinde.", Text); return; }
            string liste = string.Join(Environment.NewLine, degisen.Select(p => $"• {_satir[p.Name].A.Etiket}: {Metni(p.GetValue(g))} → {Metni(p.GetValue(_varsayilan))}"));
            if (MessageBox.Show(this, "Şu ayarlar varsayılana dönecek (tüm kesitlerde):" + Environment.NewLine + Environment.NewLine + liste, Text, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            foreach (var p in degisen) p.SetValue(g, p.GetValue(_varsayilan));
            FormaYaz(g); Kaydet(); await Hesapla();
        }

        /// <summary>Formdaki ortak ayarları (zemin, deprem, malzeme, hesap ve güvenlik ayarları, hazırlayan) yeni projeler için varsayılan yapar.</summary>
        private void VarsayilanYap()
        {
            DuvarGirdi g; try { g = Oku(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); return; }
            var r = MessageBox.Show(this, "Formdaki zemin, deprem, malzeme, donatı, hesap ve güvenlik ayarları ile hazırlayan bilgisi bundan sonra yeni projelerin ve \"varsayılana döndür\"ün değeri olsun mu?\n\n" +
                "Evet: kaydet   ·   Hayır: kendi varsayılanımı sil, programın varsayılanlarına dön   ·   İptal: vazgeç", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return;
            try { if (r == DialogResult.Yes) DuvarGirdi.VarsayilanKaydet(g); else DuvarGirdi.VarsayilanSil(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); return; }
            _varsayilan = DuvarGirdi.Varsayilan(); FarkGoster();
        }

        /// <summary>Ortak alanlar kesitler arasında farklıysa ilk kesitinkiler tüm kesitlere yazılır (eski projeler); farklar bildirilir.</summary>
        private void Ortakla()
        {
            var k0 = _proje.Kesitler[0].G; var fark = new HashSet<string>();
            foreach (var k in _proje.Kesitler.Skip(1)) { foreach (var f in DuvarGirdi.OrtakFarklar(k0, k.G)) fark.Add(f); DuvarGirdi.OrtakKopyala(k0, k.G); }
            if (fark.Count > 0)
                MessageBox.Show(this, $"Bu projede kesitler arasında farklı ortak değerler vardı ({string.Join(", ", fark.Take(8))}{(fark.Count > 8 ? " …" : "")}). " +
                    $"Zemin, deprem, malzeme ve hesap ayarları artık bütün kesitlerde ortaktır; \"{_proje.Kesitler[0].Ad}\" kesitinin değerleri hepsine yazıldı. Kontrol edin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static string Yaz(double v) => v.ToString("0.#####", Tr);

        private void FormaYaz(DuvarGirdi g)
        {
            _yukleniyor = true;
            try
            {
                foreach (var p in Ozellikler)
                {
                    var c = _alan[p.Name]; object v = p.GetValue(g);
                    switch (c)
                    {
                        case CheckBox ch: ch.Checked = (bool)v; break;
                        case ComboBox cb:
                            {
                                string m = v is double d ? Yaz(d) : v?.ToString() ?? "";
                                int i = cb.Items.IndexOf(m); if (i < 0) { cb.Items.Add(m); i = cb.Items.Count - 1; }
                                cb.SelectedIndex = i;
                            }
                            break;
                        default: c.Text = v is double x ? Yaz(x) : v?.ToString() ?? ""; break;
                    }
                }
            }
            finally { _yukleniyor = false; }
            Gorunurluk();
        }

        private static double Sayi(string m, string etiket)
        {
            m = (m ?? "").Trim().Replace('.', ',');
            if (!double.TryParse(m, NumberStyles.Float, Tr, out var v)) throw new InvalidOperationException($"\"{etiket}\" alanına geçerli bir sayı girin.");
            return v;
        }

        internal DuvarGirdi Oku()
        {
            var g = new DuvarGirdi { ElleDonati = new(_proje.Kesitler[_secili].G?.ElleDonati ?? new()) };   // elle donatı formda değil, kesitte saklanır
            foreach (var p in Ozellikler)
            {
                var c = _alan[p.Name]; var a = p.GetCustomAttribute<AlanAttribute>();
                string m = c is ComboBox cb ? cb.SelectedItem?.ToString() ?? "" : c.Text;
                if (p.PropertyType == typeof(bool)) p.SetValue(g, ((CheckBox)c).Checked);
                else if (p.PropertyType == typeof(double)) p.SetValue(g, Sayi(m, a.Etiket));
                else p.SetValue(g, m);
            }
            return g;
        }

        /// <summary>Formdaki girdiyi seçili kesite yazar (geçersizse dokunmaz).</summary>
        private void Kaydet()
        {
            try
            {
                var g = Oku(); _proje.Kesitler[_secili].G = g;
                foreach (var k in _proje.Kesitler) if (k.G != g) DuvarGirdi.OrtakKopyala(g, k.G);   // zemin, deprem, malzeme, ayarlar: tüm kesitlerde ortak
            }
            catch { }
        }

        internal void TestAta(string atamalar) { var g = Oku(); Program.Ata(g, atamalar); _proje.Kesitler[_secili].G.ElleDonati = g.ElleDonati; FormaYaz(g); }
        internal void TestSekme(int i) { if (i >= 0 && i < _sekme.TabCount) _sekme.SelectedIndex = i; }
        internal void TestIst(string yol) { FormaYaz(IstOku.Oku(yol, Oku())); _dosyaAdi = Path.GetFileNameWithoutExtension(yol); }
        internal void TestProje(IstinatProje p, int secili) { _proje = p; _secili = Math.Clamp(secili, 0, p.Kesitler.Count - 1); FormaYaz(p.Kesitler[_secili].G); KesitListesi(); }

        private void Degisti() { if (_yukleniyor) return; FarkGoster(); _zaman.Stop(); _zaman.Start(); }

        // ------------------------------------------------------------------ kesit listesi
        private void KesitListesi()
        {
            _yukleniyor = true;
            try
            {
                _kesit.BeginUpdate(); _kesit.Items.Clear();
                for (int i = 0; i < _proje.Kesitler.Count; i++)
                {
                    var k = _proje.Kesitler[i]; var h = _hepsi != null && i < _hepsi.Count && _hepsi[i].K == k ? _hepsi[i].H : null;
                    var it = new ListViewItem(new[] { k.Ad, (k.G.H - k.G.OnDolgu).ToString("0.00", Tr), k.G.H.ToString("0.00", Tr), k.Boy.ToString("0.0", Tr), h == null ? "" : h.HepsiYeterli ? $"uygun ({h.EnBuyukOran.ToString("0.00", Tr)})" : "YETERSİZ" });
                    if (h != null && !h.HepsiYeterli) it.ForeColor = Color.FromArgb(190, 40, 40);
                    _kesit.Items.Add(it);
                }
                if (_secili < _kesit.Items.Count) { _kesit.Items[_secili].Selected = true; _kesit.Items[_secili].Focused = true; }
                _kesit.EndUpdate();
            }
            finally { _yukleniyor = false; }
        }

        private async Task KesitSec(int i)
        {
            Kaydet();
            _secili = Math.Clamp(i, 0, _proje.Kesitler.Count - 1);
            FormaYaz(_proje.Kesitler[_secili].G);
            await Hesapla();
        }

        private async Task KesitEkle()
        {
            Kaydet();
            var r = Sor.Degerler(this, "Yeni kesit", ("Görünen yükseklik (m)", "3"), ("Toplam duvar boyu (m)", "0"));
            if (r == null) return;
            try
            {
                double yuk = Sayi(r[0], "Görünen yükseklik"), boy = Sayi(r[1], "Boy");
                UseWaitCursor = true;
                var sablon = _proje.Kesitler[_secili].G;
                var g = await Task.Run(() => IstinatProje.KesitGirdisi(sablon, yuk));
                var kk = new KesitKaydi { Ad = IstinatProje.KesitAdi(yuk), GorunenYuk = yuk, Boy = boy, G = g };
                _proje.Kesitler.Add(kk);
                _proje.Kesitler = _proje.Kesitler.OrderBy(k => k.G.H - k.G.OnDolgu).ToList();
                _secili = _proje.Kesitler.IndexOf(kk);
                FormaYaz(g); await Hesapla();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { UseWaitCursor = false; }
        }

        private async Task KesitSil()
        {
            if (_proje.Kesitler.Count <= 1) { MessageBox.Show(this, "En az bir kesit kalmalı.", Text); return; }
            if (MessageBox.Show(this, $"\"{_proje.Kesitler[_secili].Ad}\" kesiti silinsin mi?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _proje.Kesitler.RemoveAt(_secili); _secili = Math.Max(0, _secili - 1);
            FormaYaz(_proje.Kesitler[_secili].G); await Hesapla();
        }

        private async Task KesitDuzenle()
        {
            var k = _proje.Kesitler[_secili];
            var r = Sor.Degerler(this, "Kesit", ("Kesit adı", k.Ad), ("Toplam duvar boyu (m)", k.Boy.ToString("0.##", Tr)));
            if (r == null) return;
            try { k.Ad = r[0].Trim(); k.Boy = Sayi(r[1], "Boy"); await Hesapla(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); }
        }

        // ------------------------------------------------------------------ elle donatı sekmesi
        private readonly DataGridView _donGrid = new()
        {
            Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, EditMode = DataGridViewEditMode.EditOnEnter,
        };
        private bool _donYukleniyor;
        private static readonly string[] ElleAralar = { "", "8", "10", "12", "14", "15", "16", "18", "20", "22", "24", "25", "30" };
        private const string HesapSecimi = "hesap", KademeYok = "kademe yok";

        private void DonatiSekmesiKur()
        {
            var sayfa = new TabPage("Donatı (elle değiştir)") { BackColor = Color.White };
            var kap = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(6, 6, 6, 0) };
            var geri = new Button { Text = "Tümünü hesaplanana döndür", AutoSize = true, Height = 28, FlatStyle = FlatStyle.System };
            geri.Click += async (s, e) =>
            {
                var g = _proje.Kesitler[_secili].G; if (g.ElleDonati.Count == 0) return;
                g.ElleDonati.Clear(); await Hesapla();
            };
            ust.Controls.Add(geri);
            ust.Controls.Add(new Label
            {
                AutoSize = false, Width = 860, Height = 44, ForeColor = Color.FromArgb(70, 76, 86),
                Text = "Çap ya da aralık seçince hesaplananın yerine geçer ve bütün kontroller bu donatıyla yapılır (yetersizse kırmızı). Yalnız çap seçilirse hesaplanan aralık, yalnız aralık seçilirse hesaplanan çap alınır; karşı yüz elle seçilene uyar. Seçim bu kesite özeldir, projeyle kaydedilir.",
            });
            var c1 = new DataGridViewTextBoxColumn { HeaderText = "Donatı", Width = 250, ReadOnly = true };
            var c2 = new DataGridViewTextBoxColumn { HeaderText = "Hesaplanan", Width = 100, ReadOnly = true };
            var c3 = new DataGridViewTextBoxColumn { HeaderText = "Gerekli As (cm²/m)", Width = 120, ReadOnly = true };
            var c4 = new DataGridViewComboBoxColumn { HeaderText = "Çap (elle)", Width = 100, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox };
            c4.Items.Add(HesapSecimi); c4.Items.Add(KademeYok); foreach (int c in DuvarHesap.TumCaplar) c4.Items.Add("ø" + c);
            var c5 = new DataGridViewComboBoxColumn { HeaderText = "Aralık cm (elle)", Width = 110, FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.ComboBox };
            foreach (var a in ElleAralar) c5.Items.Add(a);
            var c6 = new DataGridViewTextBoxColumn { HeaderText = "Kullanılan", Width = 100, ReadOnly = true };
            var c7 = new DataGridViewTextBoxColumn { HeaderText = "Mevcut As (cm²/m)", Width = 120, ReadOnly = true };
            var c8 = new DataGridViewTextBoxColumn { HeaderText = "Durum", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, ReadOnly = true };
            _donGrid.Columns.AddRange(c1, c2, c3, c4, c5, c6, c7, c8);
            _donGrid.DataError += (s, e) => e.ThrowException = false;
            _donGrid.CurrentCellDirtyStateChanged += (s, e) => { if (_donGrid.IsCurrentCellDirty) _donGrid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            _donGrid.CellValueChanged += async (s, e) =>
            {
                if (_donYukleniyor || e.RowIndex < 0 || (e.ColumnIndex != 3 && e.ColumnIndex != 4)) return;
                var row = _donGrid.Rows[e.RowIndex]; string key = row.Tag as string; if (key == null || _hesap == null) return;
                string cap = row.Cells[3].Value as string ?? HesapSecimi, ara = row.Cells[4].Value as string ?? "";
                var oto = _hesap.Otomatik.GetValueOrDefault(key);
                var d = _proje.Kesitler[_secili].G.ElleDonati;
                if (cap == KademeYok) { if (key == "GovdeUst") d[key] = "yok"; else d.Remove(key); }
                else if (cap == HesapSecimi && ara == "") d.Remove(key);
                else
                {
                    int c = cap == HesapSecimi ? (oto?.Cap ?? _hesap.Govde?.Don?.Cap ?? 12) : int.Parse(cap.TrimStart('ø'));
                    string a = ara != "" ? ara : (oto?.Ara ?? 20).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    d[key] = $"ø{c}/{a}";
                }
                await Hesapla();
            };
            kap.Controls.Add(_donGrid); kap.Controls.Add(ust);
            sayfa.Controls.Add(kap); _sekme.TabPages.Add(sayfa);
        }

        private void DonatiGoster()
        {
            _donYukleniyor = true;
            try
            {
                _donGrid.Rows.Clear();
                var h = _hesap; if (h == null || h.G.Agirlik) return;
                var elle = _proje.Kesitler[_secili].G.ElleDonati;
                foreach (var (key, ad) in DuvarHesap.ElleAlanlar)
                {
                    if (!h.Otomatik.ContainsKey(key)) continue;
                    var oto = h.Otomatik[key]; var kul = h.KullanilanDonati(key);
                    bool var = elle.TryGetValue(key, out var s) && !string.IsNullOrWhiteSpace(s);
                    var ed = var ? DuvarHesap.Coz(s) : null;
                    string cap = !var ? HesapSecimi : s.Trim() == "yok" ? KademeYok : ed != null ? "ø" + ed.Cap : HesapSecimi;
                    string ara = var && ed != null ? ed.Ara.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "";
                    if (ara != "" && Array.IndexOf(ElleAralar, ara) < 0) ara = "";
                    string gerekli = key == "GovdeUst" ? (kul != null ? h.GovdeAsGerekli(h.UstDonatiAlt, kul.Cap).ToString("N2", Tr) + $" ({h.UstDonatiAlt.ToString("0.00", Tr)} m'de)" : "—") : kul != null && kul.Gerekli > 0 ? kul.Gerekli.ToString("N2", Tr) : "—";
                    string durum;
                    if (key == "GovdeUst") durum = kul == null ? (var ? "elle: kademe yok" : "kademe yok") : (var ? "elle — " : "") + $"temel altından {h.UstDonatiAlt.ToString("0.00", Tr)} m yukarıdan itibaren";
                    else if (!var || kul == null || !kul.Elle) durum = "hesaplanan";
                    else durum = kul.As + 1e-6 >= kul.Gerekli ? "elle — yeterli" : $"elle — YETERSİZ (eksik {(kul.Gerekli - kul.As).ToString("N2", Tr)} cm²/m)";
                    int i = _donGrid.Rows.Add(ad, oto?.ToString() ?? (key == "GovdeUst" ? "kademe yok" : "—"), gerekli, cap, ara, kul?.ToString() ?? "—", kul != null ? kul.As.ToString("N2", Tr) : "—", durum);
                    var r = _donGrid.Rows[i]; r.Tag = key;
                    if (var) { r.Cells[5].Style.Font = new Font(_donGrid.Font, FontStyle.Bold); r.Cells[5].Style.ForeColor = Color.FromArgb(200, 100, 0); }
                    if (durum.Contains("YETERSİZ")) r.Cells[7].Style.ForeColor = Color.FromArgb(190, 40, 40);
                }
            }
            finally { _donYukleniyor = false; }
        }

        // ------------------------------------------------------------------ hesap
        internal async Task Hesapla()
        {
            int sira = ++_sira;
            DuvarGirdi g;
            try { g = Oku(); } catch (Exception ex) { BosGoster(ex.Message); return; }
            _proje.Kesitler[_secili].G = g;
            var kesitler = _proje.Kesitler.ToList(); int sec = _secili; var plan = _proje.Plan;
            try
            {
                var (hepsi, p) = await Task.Run(() =>
                {
                    var l = new List<(KesitKaydi, DuvarHesap)>();
                    foreach (var k in kesitler) l.Add((k, new DuvarHesap(k.G)));
                    return (l, CizimUret.Uret(l, sec, plan));
                });
                if (sira != _sira) return;
                _hepsi = hepsi; _hesap = hepsi[sec].Item2; _pafta = p; Goster(); KesitListesi();
            }
            catch (Exception ex) { if (sira == _sira) BosGoster(ex is InvalidOperationException ? ex.Message : "Hesap yapılamadı: " + ex.Message); }
        }

        private void BosGoster(string mesaj)
        {
            _hesap = null; _pafta = null; _sonuc.Items.Clear(); _durum.ForeColor = Color.FromArgb(190, 40, 40); _durum.Text = mesaj;
            foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate();
        }

        private void Goster()
        {
            var h = _hesap;
            _sonuc.BeginUpdate(); _sonuc.Items.Clear();
            foreach (var k in h.Kontroller)
            {
                var it = new ListViewItem(new[] { k.Ad, k.Istem.ToString("N2", Tr), k.Kapasite.ToString("N2", Tr), k.Birim, k.Oran.ToString("N2", Tr), k.Yeterli ? "Uygun" : "YETERSİZ", k.Durum });
                if (!k.Yeterli) { it.ForeColor = Color.FromArgb(190, 40, 40); it.Font = new Font(_sonuc.Font, FontStyle.Bold); }
                _sonuc.Items.Add(it);
            }
            _sonuc.EndUpdate();
            var sb = new System.Text.StringBuilder();
            var kk = _proje.Kesitler[_secili];
            sb.AppendLine($"{kk.Ad}: " + (h.HepsiYeterli ? $"tüm kontroller sağlanıyor (en büyük oran {h.EnBuyukOran.ToString("N2", Tr)})." : $"YETERSİZ kontrol var ({h.Kontroller.Count(k => !k.Yeterli)} adet). Boyutları değiştirin ya da \"Boyut Öner\"i kullanın."));
            sb.AppendLine($"Temel genişliği B = {h.B.ToString("N2", Tr)} m; kh = {h.Kh.ToString("N3", Tr)}, Ka = {h.Statik.Ka.ToString("N3", Tr)}; {h.G.Uzunluk.ToString("0.##", Tr)} m için beton {h.BetonM3.ToString("N2", Tr)} m³, kalıp {h.KalipM2.ToString("N2", Tr)} m², donatı {h.DemirKg.ToString("N1", Tr)} kg.");
            var m = _hepsi.Select(t => CizimUret.Metraj(t.K, t.H)).ToList();
            if (m.Any(x => x.Boy > 0))
                sb.AppendLine($"PROJE METRAJI ({m.Sum(x => x.Boy).ToString("N1", Tr)} m duvar): beton {m.Sum(x => x.Beton).ToString("N2", Tr)} m³, kalıp {m.Sum(x => x.Kalip).ToString("N1", Tr)} m², donatı {m.Sum(x => x.Demir).ToString("N0", Tr)} kg." + (_hepsi.Any(t => !t.H.HepsiYeterli) ? "  Dikkat: yetersiz kesit var." : ""));
            foreach (var u in h.Uyarilar) sb.AppendLine("Uyarı: " + u);
            _durum.ForeColor = h.HepsiYeterli ? Color.FromArgb(25, 110, 55) : Color.FromArgb(190, 40, 40);
            _durum.Text = sb.ToString();
            foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate();
            DonatiGoster();
        }

        private async void Oner()
        {
            DuvarGirdi g;
            try { g = Oku(); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            UseWaitCursor = true;
            try
            {
                var (yeni, degisen) = await Task.Run(() => { var y = DuvarHesap.Oner(g, out var d); return (y, d); });
                FormaYaz(yeni); await Hesapla();
                if (!Otomatik) MessageBox.Show(this, degisen.Count == 0 ? "Mevcut boyutlar önerilenle aynı." : "Önerilen boyutlar forma yazıldı:\n\n" + string.Join("\n", degisen), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { if (!Otomatik) MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { UseWaitCursor = false; }
        }
        internal async Task TestOner() { var y = DuvarHesap.Oner(Oku(), out _); FormaYaz(y); await Hesapla(); }

        // ------------------------------------------------------------------ plan DWG ve zemin etüdü
        private async void PlanAc()
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = "İstinat duvarlarının çizildiği plan (vaziyet / bahçe planı)" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Kaydet();
                UseWaitCursor = true;
                var (kat, birim) = await Task.Run(() => PlanOku.Oku(d.FileName));
                UseWaitCursor = false;
                if (kat.Count == 0) { MessageBox.Show(this, "Çizimde çizgi / çoklu çizgi / yay bulunamadı.", Text); return; }
                using var f = new PlanPenceresi(d.FileName, kat, birim);
                if (f.ShowDialog(this) != DialogResult.OK) return;
                var veri = f.Sonuc; var boylar = veri.Boylar();
                UseWaitCursor = true;
                var sablon = _proje.Kesitler[_secili].G; var eski = _proje.Kesitler.ToList();
                var yeni = await Task.Run(() =>
                {
                    var l = new List<KesitKaydi>();
                    foreach (var (yuk, boy) in boylar)
                    {
                        var vr = eski.FirstOrDefault(k => Math.Abs((k.GorunenYuk > 0 ? k.GorunenYuk : k.G.H - k.G.OnDolgu) - yuk) < 0.005);
                        if (vr != null) { vr.Boy = boy; vr.GorunenYuk = yuk; l.Add(vr); }
                        else l.Add(new KesitKaydi { Ad = IstinatProje.KesitAdi(yuk), GorunenYuk = yuk, Boy = boy, G = IstinatProje.KesitGirdisi(sablon, yuk) });
                    }
                    return l;
                });
                // planda olmayan kesitlerden boyu girilmiş olanlar korunur
                foreach (var k in eski.Where(k => !yeni.Contains(k) && k.Boy > 0)) yeni.Add(k);
                _proje.Kesitler = yeni.OrderBy(k => k.G.H - k.G.OnDolgu).ToList();
                _proje.Plan = veri; _secili = 0; _dosyaAdi = Path.GetFileNameWithoutExtension(d.FileName);
                FormaYaz(_proje.Kesitler[0].G); await Hesapla();
                UseWaitCursor = false;
                TestSekme(4);
                MessageBox.Show(this, $"{boylar.Count} kesit oluşturuldu / güncellendi (toplam {boylar.Values.Sum().ToString("N1", Tr)} m duvar). Boyutlar her kesit için \"Boyut Öner\" ile seçildi; kesitleri listeden seçip kontrol edin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { UseWaitCursor = false; MessageBox.Show(this, "Plan okunamadı: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private async void ZeminOku()
        {
            using var d = new OpenFileDialog { Filter = "Zemin etüdü raporu (*.pdf)|*.pdf", Title = "Zemin ve temel etüdü raporu (PDF; taranmış sayfalar OCR ile okunur)" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Kaydet();
                UseWaitCursor = true;
                _durum.ForeColor = SystemColors.ControlText; _durum.Text = "Zemin etüdü okunuyor…";
                var deg = await Task.Run(() => ZeminRaporu.Oku(d.FileName, m => BeginInvoke(() => _durum.Text = m)));
                UseWaitCursor = false;
                using var f = new ZeminPenceresi(d.FileName, deg);
                if (f.ShowDialog(this) != DialogResult.OK || f.Secilen.Count == 0) return;
                foreach (var k in _proje.Kesitler)
                    foreach (var z in f.Secilen)
                    {
                        if (string.IsNullOrEmpty(z.Ozellik)) continue;
                        var p = typeof(DuvarGirdi).GetProperty(z.Ozellik); if (p == null) continue;
                        if (p.PropertyType == typeof(double) && !double.IsNaN(z.Sayi)) p.SetValue(k.G, z.Sayi);
                        else if (p.PropertyType == typeof(string)) p.SetValue(k.G, z.Metin);
                    }
                FormaYaz(_proje.Kesitler[_secili].G); await Hesapla();
                if (_hepsi != null && _hepsi.Any(t => !t.H.HepsiYeterli))
                    MessageBox.Show(this, "Zemin verileri yazıldı. Yetersiz kesit var: kesiti seçip \"Boyut Öner\"i kullanın.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { UseWaitCursor = false; MessageBox.Show(this, "Rapor okunamadı: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        // ------------------------------------------------------------------ dosyalar
        private string KayitYolu(string filtre, string ek)
        {
            using var d = new SaveFileDialog { Filter = filtre, FileName = _dosyaAdi + ek };
            return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        private void RaporYaz()
        {
            if (_hesap == null) { MessageBox.Show(this, "Önce girdileri tamamlayın.", Text); return; }
            string y = KayitYolu("PDF|*.pdf", $"_{_proje.Kesitler[_secili].Ad}_ISTINAT_RAPOR.pdf"); if (y == null) return;
            try { DuvarRapor.Uret(_hesap, y); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(y) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void DwgYaz()
        {
            if (_pafta == null) { MessageBox.Show(this, "Önce girdileri tamamlayın.", Text); return; }
            var yetersiz = _hepsi.Where(t => !t.H.HepsiYeterli).Select(t => t.K.Ad).ToList();
            if (yetersiz.Count > 0 && MessageBox.Show(this, $"Yetersiz kontrolü olan kesit var ({string.Join(", ", yetersiz)}). Çizim yine de oluşturulsun mu?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            string y = KayitYolu("AutoCAD DWG|*.dwg", "_ISTINAT.dwg"); if (y == null) return;
            try { DwgYazici.Yaz(_pafta.Tum, y); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(y) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private async void IstAc()
        {
            using var d = new OpenFileDialog { Filter = "Sta4CAD istinat (*.ist)|*.ist|Tüm dosyalar|*.*" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                FormaYaz(IstOku.Oku(d.FileName, Oku())); _dosyaAdi = Path.GetFileNameWithoutExtension(d.FileName);
                await Hesapla();
                MessageBox.Show(this, "Sta4CAD dosyasından geometri, zemin, deprem ve malzeme verileri seçili kesite alındı. Hesap yöntemi seçenekleri bu programın ayarlarında kaldı; sonuçlar Sta4CAD'den bir miktar farklı olabilir.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private void GirdiKaydet()
        {
            try
            {
                Kaydet(); string y = KayitYolu("İstinat duvarı projesi (*.json)|*.json", "_ISTINAT.json"); if (y == null) return;
                File.WriteAllText(y, _proje.Kaydet());
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        private async void GirdiAc()
        {
            using var d = new OpenFileDialog { Filter = "İstinat duvarı projesi / girdisi (*.json)|*.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                _proje = IstinatProje.Oku(File.ReadAllText(d.FileName)); _secili = 0;
                _dosyaAdi = Path.GetFileNameWithoutExtension(d.FileName).Replace("_ISTINAT", "");
                Ortakla(); FormaYaz(_proje.Kesitler[0].G); await Hesapla();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
