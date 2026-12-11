using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using GesRaporu;

namespace CelikCati
{
    public sealed class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static readonly Color DwgRenk = Color.FromArgb(222, 235, 255), OneriRenk = Color.FromArgb(255, 226, 170);
        private readonly Dictionary<string, Control> _alanlar = new();
        private readonly HashSet<string> _dwgAlanlari = new();
        private readonly Dictionary<string, Label> _oranlar = new();
        private readonly TextBox _dwg = new() { Dock = DockStyle.Fill };
        private readonly ComboBox _blok = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
        private readonly ComboBox _planBaslik = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label _durum = new() { Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label _ozet = new() { Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
        private readonly ListBox _ekler = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };
        private readonly ListBox _katman = new() { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true };
        private readonly ComboBox _malzeme = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 320, MaxDropDownItems = 25 };
        private readonly TextBox _kalinlik = new() { Dock = DockStyle.Fill };
        private readonly PictureBox _onizleme = new() { Dock = DockStyle.Fill, BackColor = Color.White, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
        private readonly ComboBox _onizSecim = new() { Dock = DockStyle.Top, DropDownStyle = ComboBoxStyle.DropDownList };
        private DwgBilgi _bilgi;
        private KatmanliCati _katmanli;   // BEYKENT katmanlı sade çatı planı (varsa)
        private Yazi _katmanliBaslik;
        private DwgBilgi.PlanCizimi _plan;
        private MimariCati _mim;
        private readonly TextBox _cokgen = new() { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Font = new Font("Consolas", 8.5f) };
        private readonly List<Yazi> _planListesi = new();
        private CatiGirdi _g;
        private bool _yukleniyor;
        private readonly System.Windows.Forms.Timer _gecikme = new() { Interval = 350 };

        private Label _karBilgi;
        private SplitContainer _ayrac;
        private readonly ToolTip _ipucu = new();
        private readonly Label _projeAdi = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8f), AutoEllipsis = true };
        private string _projeYolu;
        private readonly List<string> _gecmis = new(); private int _gecmisI = -1; private bool _gecmisUyg;
        private readonly ComboBox _dilSecim = new() { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly TextBox _dilMm = new() { Width = 70, TextAlign = HorizontalAlignment.Right };
        private readonly Label _dilYon = new() { AutoSize = true, Margin = new Padding(2, 7, 2, 0), ForeColor = Color.DimGray };
        private CatiGirdi _acilanGirdi;
        private readonly ComboBox _secimModu = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        // önizleme yakınlaştırma / kaydırma: görünüm başına dünya sınırı
        private readonly Dictionary<string, (double X0, double Y0, double X1, double Y1)> _gorunum = new();
        private readonly TextBox _delik = new() { Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = false, Font = new Font("Consolas", 8.5f) };
        private bool _delikElle, _delikYaziliyor;
        private (double X, double Y)? _delikIlk;
        // farklı eğimli yüzeyler: önizlemede (çatı planı) tıklanarak seçilir
        private List<YuzeyEgim> _yuzeyEgim = new();
        private List<CaprazHat> _capraz = new();
        private readonly List<Duzlem> _seciliYuzey = new();
        private readonly Label _yuzeyBilgi = new() { Dock = DockStyle.Fill, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Segoe UI", 8.75f) };
        private readonly TextBox _yuzeyEgimKutu = new() { Width = 56, TextAlign = HorizontalAlignment.Right };
        private readonly TextBox _yuzeyKotKutu = new() { Width = 56, TextAlign = HorizontalAlignment.Right };
        private RectangleF _onizAlan;
        private static readonly (string Ad, string[] Secenek)[] Secimler =
        {
            (nameof(CatiGirdi.Tip), new[] { "Tek eğimli", "Beşik (iki yöne akıntılı)", "Kırma (her cepheye akıntılı)" }),
            (nameof(CatiGirdi.EgimYDogrultusunda), new[] { "Planda yatay (X)", "Planda düşey (Y)" }),
            (nameof(CatiGirdi.KimyasalAnkraj), new[] { "Döküm içi", "Kimyasal (sonradan)" }),
            (nameof(CatiGirdi.MimariAltlik), new[] { "Çizilmesin", "Çizilsin" }),
            (nameof(CatiGirdi.CaprazTekli), new[] { "Çift (X)", "Tekli" }),
            (nameof(CatiGirdi.RuzgarTS498), new[] { "TS EN 1991-1-4 (Eurocode)", "TS 498" }),
            (nameof(CatiGirdi.YuzeyBazliMertek), new[] { "Tek ızgara (eski)", "Kırımda buluşan (yüzey bazlı)" }),
        };

        public AnaForm()
        {
            Text = "Çelik Çatı Statik Hesap Raporu";
            Font = new Font("Segoe UI", 9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1360, 920);
            MinimumSize = new Size(1100, 700);
            WindowState = FormWindowState.Maximized;   // her zaman tam ekran
            try { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("CelikCati.Simge"); if (s != null) Icon = new Icon(s); } catch { }
            // açılışta boş proje: önceki projenin girdileri yüklenmez (yalnız firma / mühendis adı korunur); proje DWG okununca kaydından gelir
            _g = YeniGirdi(CatiDepo.SonGirdiyiOku());

            var kok = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 106));
            kok.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            kok.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            Controls.Add(kok);

            var ust = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 3 };
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            ust.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430));
            {
                // proje dosyası (.cati) ve geri al / ileri al
                var pf = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = new Padding(8, 0, 0, 0) };
                for (int i = 0; i < 3; i++) pf.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
                Button PB(string t, EventHandler h, string ipucu) { var b = new Button { Text = t, Dock = DockStyle.Fill, Margin = new Padding(2) }; b.Click += h; _ipucu.SetToolTip(b, ipucu); return b; }
                pf.Controls.Add(PB("Proje aç…", (s, e) => ProjeAc(), "Kaydedilmiş çelik çatı projesini (.cati) açar"), 0, 0);
                pf.Controls.Add(PB("Kaydet", (s, e) => ProjeKaydet(false), "Projeyi kaydeder (Ctrl+S)"), 1, 0);
                pf.Controls.Add(PB("Farklı kaydet…", (s, e) => ProjeKaydet(true), "Projeyi yeni bir dosyaya kaydeder"), 2, 0);
                pf.Controls.Add(PB("↶ Geri al", (s, e) => GeriAl(), "Son değişikliği geri alır (Ctrl+Z)"), 0, 1);
                pf.Controls.Add(PB("↷ İleri al", (s, e) => IleriAl(), "Geri alınanı yeniden uygular (Ctrl+Y)"), 1, 1);
                pf.Controls.Add(_projeAdi, 2, 1);
                ust.Controls.Add(pf, 4, 0); ust.SetRowSpan(pf, 3);
            }
            ust.Controls.Add(Etiket("Mimari DWG:"), 0, 0);
            ust.Controls.Add(_dwg, 1, 0);
            var gozat = new Button { Text = "Gözat...", Dock = DockStyle.Fill };
            gozat.Click += (s, e) => DwgSec();
            ust.Controls.Add(gozat, 2, 0);
            var oku = new Button { Text = "DWG'yi Oku", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            oku.Click += async (s, e) => await DwgYukle(_dwg.Text);
            ust.Controls.Add(oku, 3, 0);
            ust.Controls.Add(Etiket("Blok:"), 0, 1);
            ust.Controls.Add(_blok, 1, 1); ust.SetColumnSpan(_blok, 3);
            _blok.SelectedIndexChanged += (s, e) => { if (!_yukleniyor) BlokUygula(_blok.SelectedItem as DwgBilgi.Blok); };
            ust.Controls.Add(Etiket("Çatı planı:"), 0, 2);
            ust.Controls.Add(_planBaslik, 1, 2); ust.SetColumnSpan(_planBaslik, 3);
            _planBaslik.SelectedIndexChanged += (s, e) => { PlaniYenile(true); };
            kok.Controls.Add(ust, 0, 0);

            // orta: solda girdiler (2 sütun, kaydırmalı), sağda önizleme
            // girdiler | önizleme: sürüklenebilir ayraç; önizleme geniş başlar, "Büyüt" girdileri gizler
            var orta = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 6, FixedPanel = FixedPanel.None };
            _ayrac = orta;
            kok.Controls.Add(orta, 0, 1);
            Shown += (s, e) => { try { orta.SplitterDistance = Math.Max(420, Math.Min(620, (int)(orta.Width * 0.34))); } catch { } };
            var akis = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true };
            akis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            akis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            orta.Panel1.Controls.Add(_sekmeler);   // girdiler sekmelerde (Proje, Yükler, Geometri, Kesitler, Ayak, Ekler)
            var sag = new Panel { Dock = DockStyle.Fill, Padding = new Padding(6, 0, 0, 0) };
            var ustOn = new TableLayoutPanel { Dock = DockStyle.Top, Height = 30, ColumnCount = 5, Margin = new Padding(0) };
            ustOn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); ustOn.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ustOn.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            ustOn.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); ustOn.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            _onizSecim.Dock = DockStyle.Fill;
            ustOn.Controls.Add(_onizSecim, 0, 0);
            ustOn.Controls.Add(new Label { Text = "Tıklayınca:", AutoSize = true, Margin = new Padding(8, 7, 2, 0) }, 1, 0);
            _secimModu.Items.AddRange(new object[] { "Yüzey eğimi seç", "Çapraz hattı seç", "Baca / delik ekle-sil", "Dilatasyon (düşey hat)", "Dilatasyon (yatay hat)", "Seç / düzenle (dilatasyon, boşluk, çapraz)" });
            _secimModu.SelectedIndex = 0;
            _secimModu.SelectedIndexChanged += (s, e) =>
            {
                _delikIlk = null;
                _yuzeyBilgi.Text = _secimModu.SelectedIndex switch
                {
                    1 => "Çapraz: çatı planında veya kolon ankraj planında dikme aks hattına tıklayın (tekrar tık kaldırır).",
                    2 => "Delik: çatı planında iki köşeye tıklayın; deliğin içine tıklamak siler.",
                    5 => "Seç / düzenle: çatı planında dilatasyon çizgisine, baca / boşluğa ya da çapraz hattına tıklayın; özellik penceresi açılır.",
                    3 or 4 => "Dilatasyon: mor çizgiler mimari akslar; derzin bulunduğu iki aksın arasına tıklayın (\"aks 11-12\" yazılır); hatta tekrar tık siler.",
                    _ => "Yüzey: çatı planında yüzeye tıklayın (Ctrl+tık çoklu), eğimi aşağıdan verin.",
                };
                if (_secimModu.SelectedIndex == 1 && _onizSecim.SelectedIndex != 0 && _onizSecim.SelectedIndex != 4) _onizSecim.SelectedIndex = 4;
                if (_secimModu.SelectedIndex != 1 && _onizSecim.SelectedIndex != 0) _onizSecim.SelectedIndex = 0;
                Onizle();
            };
            ustOn.Controls.Add(_secimModu, 2, 0);
            var tamami = new Button { Text = "Tamamı", AutoSize = true, Height = 26, Margin = new Padding(4, 0, 0, 0) };
            tamami.Click += (s, e) => { _gorunum.Remove(GorunumAnahtari()); Onizle(); };
            var buyut = new Button { Text = "⛶ Büyüt", AutoSize = true, Height = 26, Margin = new Padding(4, 0, 0, 0) };
            buyut.Click += (s, e) => { _ayrac.Panel1Collapsed = !_ayrac.Panel1Collapsed; buyut.Text = _ayrac.Panel1Collapsed ? "⛶ Küçült" : "⛶ Büyüt"; Onizle(); };
            ustOn.Controls.Add(tamami, 3, 0); ustOn.Controls.Add(buyut, 4, 0);
            sag.Controls.Add(_onizleme); sag.Controls.Add(YuzeyPaneli()); sag.Controls.Add(ustOn);
            OnizlemeFare();
            orta.Panel2.Controls.Add(sag);
            _onizSecim.Items.AddRange(new object[] { "Çatı planı", "Kesit A-A", "Kesit B-B", "Perspektif", "Kolon ankraj planı", "Birleşim detayları", "Pafta (tümü)" });
            _onizSecim.SelectedIndex = 0;
            _onizSecim.SelectedIndexChanged += (s, e) => { if (_onizSecim.SelectedIndex == 3 || _onizSecim.SelectedIndex == 6) Hesapla(); else Onizle(); };

            var proje = Grup("Proje / kapak (mavi alanlar DWG'den)", akis, 0, 0);
            Satir(proje, "Yapı sahibi", nameof(CatiGirdi.YapiSahibi), true);
            Satir(proje, "İl / İlçe", nameof(CatiGirdi.Il), true, combo: BolgeDeposu.Iller, ek: new[] { nameof(CatiGirdi.Ilce) });
            Satir(proje, "Mahalle", nameof(CatiGirdi.Mahalle), true);
            Satir(proje, "Pafta / Ada / Parsel", nameof(CatiGirdi.Pafta), true, ek: new[] { nameof(CatiGirdi.Ada), nameof(CatiGirdi.Parsel) });
            Satir(proje, "Blok / Kullanım", nameof(CatiGirdi.Blok), true, ek: new[] { nameof(CatiGirdi.KullanimAmaci) });
            Satir(proje, "Yapı cinsi / Kat adedi", nameof(CatiGirdi.YapiCinsi), true, ek: new[] { nameof(CatiGirdi.KatAdedi) });
            Satir(proje, "Hazırlayan firma", nameof(CatiGirdi.Hazirlayan));
            Satir(proje, "Hazırlayan mühendis", nameof(CatiGirdi.HazirlayanMuhendis));
            DugmeSatiri(proje, "Mimari projeden kapak oku...", "Ayrı bir mimari proje DWG'sindeki kapaktan yapı sahibi, il / ilçe, mahalle, pafta / ada / parsel, blok, cinsi, kat adedi ve rakımı alır.", (s, e) => _ = KapakOku());

            var yuk = Grup("Yükler (kar TS 498:2021; rüzgar TS EN 1991-1-4 veya TS 498)", akis, 1, 0);
            Satir(yuk, "Kaplama yükü (kg/m²)", nameof(CatiGirdi.KaplamaYuku));
            KaplamaPaneli(yuk);
            Satir(yuk, "Çatı hareketli (kg/m²)", nameof(CatiGirdi.CatiHareketli));
            Satir(yuk, "Rakım (m) / Kar bölgesi", nameof(CatiGirdi.Rakim), true, ek: new[] { nameof(CatiGirdi.KarBolgesi) });
            Satir(yuk, "Çatı döşemesi kotu H (m)", nameof(CatiGirdi.BinaYuksekligi), true);
            Satir(yuk, "Rüzgar yönetmeliği", nameof(CatiGirdi.RuzgarTS498), combo: Secimler[5].Secenek, liste: true);
            Satir(yuk, "EN: vb,0 (m/s) / arazi kat.", nameof(CatiGirdi.RuzgarHizi), ek: new[] { nameof(CatiGirdi.AraziKategorisi) });
            {
                // kar yükü kontrol amaçlı gösterilir (rakım ve kar bölgesinden, TS 498:2021)
                int r = yuk.RowCount++;
                yuk.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
                yuk.Controls.Add(Etiket("Kar yükü (kontrol)"), 0, r);
                _karBilgi = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(20, 60, 140) };
                yuk.Controls.Add(_karBilgi, 1, r);
            }

            var geo = Grup("Geometri (saçak çokgeni ve eğim mimariden; aralıkları siz belirleyin)", akis, 0, 1);
            Satir(geo, "Çatı tipi", nameof(CatiGirdi.Tip), combo: Secimler[0].Secenek, liste: true);
            Satir(geo, "Eğim doğrultusu", nameof(CatiGirdi.EgimYDogrultusunda), combo: Secimler[1].Secenek, liste: true);
            Satir(geo, "Çatı X x Y (m)", nameof(CatiGirdi.PlanX), true, ek: new[] { nameof(CatiGirdi.PlanY) });
            CokgenSatiri(geo);
            DelikSatiri(geo);
            Satir(geo, "Delik çevre payı (m)", nameof(CatiGirdi.DelikPayi));
            Satir(geo, "Dilatasyon (aks 11-12 / x=… m) / derz (mm)", nameof(CatiGirdi.Dilatasyon), ek: new[] { nameof(CatiGirdi.DilatasyonDerzMm) });
            Satir(geo, "Eğim (%)", nameof(CatiGirdi.EgimYuzde), true);
            Satir(geo, "Mahya kotu, aşık üstü (m)", nameof(CatiGirdi.MahyaKotu), true);
            Satir(geo, "İlk aşık üst kotu (m) — 0: mahyadan", nameof(CatiGirdi.IlkAsikKotu));
            // dış (bant) yüzeylerinin kotu ve eğimi önizlemede yüzey seçilerek verilir
            Satir(geo, "Aşık aralığı en çok (m)", nameof(CatiGirdi.AsikAraligi));
            Satir(geo, "Mertek (makas) aralığı en çok (m)", nameof(CatiGirdi.MertekMaksAraligi));
            Satir(geo, "Dikme aralığı en çok (m)", nameof(CatiGirdi.KolonMaksAraligi));
            Satir(geo, "Kırma çatıda mertek düzeni", nameof(CatiGirdi.YuzeyBazliMertek), combo: Secimler[6].Secenek, liste: true);
            Satir(geo, "Mimari altlık (çatı planında)", nameof(CatiGirdi.MimariAltlik), combo: Secimler[3].Secenek, liste: true);
            Satir(geo, "Parapet üst kotu (m)", nameof(CatiGirdi.ParapetKotu), true);
            Satir(geo, "Oluk sacı (mm) — 0: açınıma göre", nameof(CatiGirdi.OlukSacKalinligi));

            var kes = Grup("Kesitler (kare / dikdörtgen kutu, TS EN 10219)", akis, 1, 1);
            var adlar = Profiller.Liste.Select(p => p.Ad).ToArray();
            Satir(kes, "Çelik sınıfı", nameof(CatiGirdi.Celik), combo: Celik.Liste.Select(c => c.Ad).ToArray(), liste: true);
            Satir(kes, "Aşık", nameof(CatiGirdi.AsikProfil), combo: adlar, oran: "asik");
            Satir(kes, "Mertek / kırım / mahya", nameof(CatiGirdi.MertekProfil), combo: adlar, oran: "mertek");
            Satir(kes, "Dikme", nameof(CatiGirdi.KolonProfil), combo: adlar, oran: "kolon");
            // çaprazda kare ve dikdörtgen (RH) kutu birlikte, hafiften ağıra (hesap zayıf eksen yarıçapıyla)
            Satir(kes, "Çapraz (□ / ▭ kutu)", nameof(CatiGirdi.CaprazProfil), combo: Profiller.Liste.OrderBy(p => p.G).ThenBy(p => p.H).Select(p => p.Ad).ToArray(), oran: "capraz");
            Satir(kes, "Çapraz tipi", nameof(CatiGirdi.CaprazTekli), combo: Secimler[4].Secenek, liste: true);
            Satir(kes, "Kaynak a (mm)", nameof(CatiGirdi.KaynakA), oran: "kaynak");
            DugmeSatiri(kes, "Minimumda çöz", "Aşık, mertek, çapraz ve dikmeyi katalogdaki yeterli en hafif kesite indirir (yeterli olanlar da küçültülür); kaynak a en küçük yeterli değere çekilir.", (s, e) => Oner(true));

            var ayak = Grup("Kolon ayağı ve ankraj", akis, 1, 2);
            Satir(ayak, "Taban levhası B / t (mm)", nameof(CatiGirdi.TabanLevhaB), ek: new[] { nameof(CatiGirdi.TabanLevhaT) }, oran: "ankraj");
            Satir(ayak, "Ankraj Ø (mm) / sınıf", nameof(CatiGirdi.AnkrajCapi), ek: new[] { nameof(CatiGirdi.AnkrajSinifi) });
            Satir(ayak, "Ankraj aralığı / hef (mm)", nameof(CatiGirdi.AnkrajAraligi), ek: new[] { nameof(CatiGirdi.AnkrajDerinligi) });
            Satir(ayak, "Ankraj türü", nameof(CatiGirdi.KimyasalAnkraj), combo: Secimler[2].Secenek, liste: true);
            Satir(ayak, "Döşeme kalınlığı (mm) / beton", nameof(CatiGirdi.DosemeKalinligi), ek: new[] { nameof(CatiGirdi.Beton) });

            var ek = Grup("İlave ekler (PDF) — raporun sonuna EK-1, EK-2 … olarak eklenir", akis, 0, 2);
            var ekT = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Height = 80 };
            ekT.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ekT.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
            ekT.Controls.Add(_ekler, 0, 0); ekT.SetRowSpan(_ekler, 2);
            var ekle = new Button { Text = "Ekle...", Dock = DockStyle.Fill };
            var cikar = new Button { Text = "Çıkar", Dock = DockStyle.Fill };
            ekle.Click += (s, e) => { using var d = new OpenFileDialog { Filter = "PDF|*.pdf", Multiselect = true }; if (d.ShowDialog(this) == DialogResult.OK) _ekler.Items.AddRange(d.FileNames); };
            cikar.Click += (s, e) => { if (_ekler.SelectedIndex >= 0) _ekler.Items.RemoveAt(_ekler.SelectedIndex); };
            ekT.Controls.Add(ekle, 1, 0); ekT.Controls.Add(cikar, 1, 1);
            ek.Controls.Add(ekT);

            kok.Controls.Add(_ozet, 0, 2);
            var alt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3 };
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
            alt.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
            alt.Controls.Add(_durum, 0, 0);
            var oner = new Button { Text = "Yeterli en hafif kesitleri öner", Dock = DockStyle.Fill };
            oner.Click += (s, e) => Oner();
            alt.Controls.Add(oner, 1, 0);
            var rapor = new Button { Text = "DWG ÇİZİM + PDF RAPOR", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11f, FontStyle.Bold), BackColor = Color.FromArgb(22, 52, 110), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            rapor.Click += (s, e) => Olustur();
            alt.Controls.Add(rapor, 2, 0);
            kok.Controls.Add(alt, 0, 3);

            Doldur(_g);
            _dwg.Text = _g.DwgYolu;
            _durum.Text = "Mimari DWG'yi seçip \"DWG'yi Oku\"ya basın. Mavi alanlar DWG'den gelir; kaplama yükü, aralıklar ve kesitleri siz belirleyin.";
            // kırma çatıda ızgara iki yönde aynı (dikme aralığı) ve eğim her cepheye: bu iki alan kullanılmaz
            var tipKutu = (ComboBox)_alanlar[nameof(CatiGirdi.Tip)];
            void TipeGore() { bool kirma = tipKutu.SelectedIndex == (int)CatiTipi.Kirma; _alanlar[nameof(CatiGirdi.MertekMaksAraligi)].Enabled = !kirma; _alanlar[nameof(CatiGirdi.EgimYDogrultusunda)].Enabled = !kirma; }
            tipKutu.SelectedIndexChanged += (s, e) => TipeGore();
            TipeGore();
            _alanlar[nameof(CatiGirdi.Dilatasyon)].TextChanged += (s, e) => DilatasyonListesi();
            Bagla(nameof(CatiGirdi.Il), (s, e) => BolgeGuncelle());
            Bagla(nameof(CatiGirdi.Ilce), (s, e) => BolgeGuncelle());
            _gecikme.Tick += (s, e) => { _gecikme.Stop(); Hesapla(); };
            foreach (var c in _alanlar.Values) { c.TextChanged += (s, e) => Tetikle(); if (c is ComboBox cb) cb.SelectedIndexChanged += (s, e) => Tetikle(); }
            Hesapla();
        }

        // ------------------------------------------------------------------ yerleşim
        private static Label Etiket(string m) => new() { Text = m, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false };

        /// <summary>Girdi grubu: her grup ayrı sekme (kompakt düzen); başlığın ilk kısmı sekme adı, devamı sekmenin üstünde açıklama.</summary>
        private TableLayoutPanel Grup(string baslik, TableLayoutPanel ana, int sutun, int satir)
        {
            string ad = baslik.Split(new[] { " (", " —" }, 2, StringSplitOptions.None)[0];
            string aciklama = baslik.Length > ad.Length ? baslik[ad.Length..].Trim(' ', '(', ')', '—') : "";
            var sayfa = new TabPage(ad) { Padding = new Padding(6), UseVisualStyleBackColor = true };
            var kap = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            var t = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            kap.Controls.Add(t);
            if (aciklama.Length > 0) kap.Controls.Add(new Label { Text = aciklama, Dock = DockStyle.Top, Height = 22, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8.5f) });
            sayfa.Controls.Add(kap);
            _sekmeler.TabPages.Add(sayfa);
            return t;
        }
        private readonly TabControl _sekmeler = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Padding = new Point(12, 5) };

        /// <summary>Kaplama katmanları: malzeme + kalınlık → listeye ekle; toplam kaplama yükü alanına yazılır.</summary>
        private void KaplamaPaneli(TableLayoutPanel t)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            t.Controls.Add(Etiket("Katman / t (mm)"), 0, r);
            var ic = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = new Padding(0) };
            ic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ic.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
            ic.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
            _malzeme.Items.AddRange(KaplamaKatalogu.Liste.Select(m => (object)m.Ad).ToArray());
            _malzeme.SelectedIndexChanged += (s, e) =>
            {
                var m = KaplamaKatalogu.Bul(_malzeme.SelectedItem as string);
                if (m == null) return;
                _kalinlik.Enabled = true;
                _kalinlik.Text = m.Ad == KaplamaKatalogu.Kullanici ? "" : m.Sabit ? "-" : m.VarsayilanT.ToString("0.##", Tr);
                _kalinlik.Enabled = !m.Sabit || m.Ad == KaplamaKatalogu.Kullanici;
            };
            var ekle = new Button { Text = "Ekle", Dock = DockStyle.Fill };
            ekle.Click += (s, e) =>
            {
                var m = KaplamaKatalogu.Bul(_malzeme.SelectedItem as string);
                if (m == null) return;
                double.TryParse(_kalinlik.Text.Replace('.', ','), NumberStyles.Float, Tr, out var v);
                var k = new KaplamaKatmani { Malzeme = m.Ad, Kalinlik = m.Sabit ? 0 : v, Agirlik = m.Ad == KaplamaKatalogu.Kullanici ? v : 0 };
                if (!m.Sabit && v <= 0 || m.Ad == KaplamaKatalogu.Kullanici && v <= 0) { MessageBox.Show(this, m.Ad == KaplamaKatalogu.Kullanici ? "kg/m² değeri girin." : "Kalınlığı (mm) girin.", Text); return; }
                k.Agirlik = KaplamaKatalogu.Agirlik(k);
                _katman.Items.Add(k);
                KatmanToplami();
            };
            ic.Controls.Add(_malzeme, 0, 0); ic.Controls.Add(_kalinlik, 1, 0); ic.Controls.Add(ekle, 2, 0);
            t.Controls.Add(ic, 1, r);
            _malzeme.SelectedIndex = 0;

            r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 96));
            var silP = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, Margin = new Padding(0) };
            silP.Controls.Add(new Label { Text = "Katmanlar (toplamı\nyukarı yazılır)", Dock = DockStyle.Fill, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8f) }, 0, 0);
            var sil = new Button { Text = "Seçileni sil", Width = 100, Height = 26 };
            sil.Click += (s, e) => { if (_katman.SelectedIndex >= 0) { _katman.Items.RemoveAt(_katman.SelectedIndex); KatmanToplami(); } };
            silP.Controls.Add(sil, 0, 1);
            t.Controls.Add(silP, 0, r);
            t.Controls.Add(_katman, 1, r);
        }

        private void KatmanToplami()
        {
            var c = _alanlar.GetValueOrDefault(nameof(CatiGirdi.KaplamaYuku));
            if (c == null) return;
            if (_katman.Items.Count > 0)
            {
                c.Text = KaplamaKatalogu.Toplam(_katman.Items.Cast<KaplamaKatmani>()).ToString("0.##", Tr);
                ((TextBox)c).ReadOnly = true;
                c.BackColor = Color.FromArgb(232, 245, 234);
            }
            else { ((TextBox)c).ReadOnly = false; c.BackColor = SystemColors.Window; }
            Tetikle();
        }

        private void Satir(TableLayoutPanel t, string etiket, string ozellik, bool dwg = false, string[] combo = null, bool liste = false, string[] ek = null, string oran = null)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            t.Controls.Add(Etiket(etiket), 0, r);
            var adlar = new[] { ozellik }.Concat(ek ?? Array.Empty<string>()).ToArray();
            var ic = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = adlar.Length + (oran != null ? 1 : 0), Margin = new Padding(0) };
            for (int i = 0; i < adlar.Length; i++)
            {
                ic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / adlar.Length));
                Control c = combo != null && i == 0
                    ? new ComboBox { Dock = DockStyle.Fill, DropDownStyle = liste ? ComboBoxStyle.DropDownList : ComboBoxStyle.DropDown, MaxDropDownItems = 20 }
                    : new TextBox { Dock = DockStyle.Fill };
                if (c is ComboBox cb) { cb.Items.AddRange(combo); if (!liste) { cb.AutoCompleteMode = AutoCompleteMode.SuggestAppend; cb.AutoCompleteSource = AutoCompleteSource.ListItems; } }
                _alanlar[adlar[i]] = c;
                if (dwg) _dwgAlanlari.Add(adlar[i]);
                ic.Controls.Add(c, i, 0);
            }
            if (oran != null)
            {
                ic.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
                var l = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                _oranlar[oran] = l;
                ic.Controls.Add(l, adlar.Length, 0);
            }
            t.Controls.Add(ic, 1, r);
        }

        /// <summary>Sekmeye tam satır düğme ekler (ikinci sütunda).</summary>
        private void DugmeSatiri(TableLayoutPanel t, string metin, string ipucu, EventHandler h)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            var b = new Button { Text = metin, Dock = DockStyle.Left, Width = 260, Height = 30, Margin = new Padding(3, 6, 3, 2), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            b.Click += h; _ipucu.SetToolTip(b, ipucu);
            t.Controls.Add(b, 1, r);
        }

        /// <summary>Ayrı bir mimari proje DWG'sinin kapağını okur ve proje alanlarını doldurur (boş gelen alanlar değiştirilmez).</summary>
        private async Task KapakOku()
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = "Mimari proje (kapağı okunacak)" };
            try { if (File.Exists(_dwg.Text.Trim().Trim('"'))) d.InitialDirectory = Path.GetDirectoryName(_dwg.Text.Trim().Trim('"')); } catch { }
            if (d.ShowDialog(this) != DialogResult.OK) return;
            _durum.Text = "Mimari kapak okunuyor...";
            UseWaitCursor = true;
            DwgBilgi b;
            try { b = await Task.Run(() => DwgBilgi.Oku(d.FileName)); }
            catch (Exception ex) { UseWaitCursor = false; _durum.Text = "Kapak okunamadı: " + ex.Message; return; }
            UseWaitCursor = false;
            if (b.Bloklar.Count == 0) { _durum.Text = "Çizimde kapak bulunamadı."; return; }
            var blok = b.Bloklar.Count > 1 ? BlokSor(b.Bloklar, Path.GetFileName(d.FileName)) : b.Bloklar[0];
            if (blok == null) { _durum.Text = "Blok seçilmedi."; return; }
            b.BlokSec(blok);
            _rakimDwg = b.SifirKotu != null;
            string Kp(string a) => b.Kapak.TryGetValue(a, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
            var alinan = new List<string>();
            void Al(string ad, string v, string etiket) { if (string.IsNullOrWhiteSpace(v)) return; Yaz(ad, v); alinan.Add(etiket); }
            Al(nameof(CatiGirdi.YapiSahibi), Kp("YAPI SAHİBİ"), "yapı sahibi");
            Al(nameof(CatiGirdi.Il), b.Il, "il");
            Al(nameof(CatiGirdi.Ilce), b.Ilce, "ilçe");
            Al(nameof(CatiGirdi.Mahalle), Kp("MAHALLE"), "mahalle");
            Al(nameof(CatiGirdi.Pafta), Kp("PAFTA"), "pafta");
            Al(nameof(CatiGirdi.Ada), Kp("ADA"), "ada");
            Al(nameof(CatiGirdi.Parsel), Kp("PARSEL"), "parsel");
            Al(nameof(CatiGirdi.Blok), Kp("BLOK") ?? (b.Bloklar.Count > 1 ? blok.Ad : null), "blok");
            Al(nameof(CatiGirdi.YapiCinsi), Kp("CİNSİ"), "yapı cinsi");
            Al(nameof(CatiGirdi.KatAdedi), Kp("KAT ADEDİ"), "kat adedi");
            Al(nameof(CatiGirdi.KullanimAmaci), Kp("KULLANIM AMACI"), "kullanım");
            if (b.SifirKotu != null) { Al(nameof(CatiGirdi.Rakim), Math.Round(b.SifirKotu.Value).ToString(Tr), "rakım"); _rakimDwg = true; }
            BolgeGuncelle();
            _durum.Text = alinan.Count > 0 ? $"Mimari kapaktan alındı ({Path.GetFileName(d.FileName)}): " + string.Join(", ", alinan) + "." : "Kapakta okunabilen bilgi bulunamadı.";
        }

        private void Bagla(string ad, EventHandler h)
        {
            var c = _alanlar[ad];
            c.TextChanged += h;
            if (c is ComboBox cb) cb.SelectedIndexChanged += h;
        }

        // ------------------------------------------------------------------ girdi ↔ form
        private static string[] SecimListesi(string ad) => Secimler.FirstOrDefault(s => s.Ad == ad).Secenek;

        private void Doldur(CatiGirdi g)
        {
            _yukleniyor = true;
            foreach (var (ad, c) in _alanlar)
            {
                var v = typeof(CatiGirdi).GetProperty(ad).GetValue(g);
                var sec = SecimListesi(ad);
                if (sec != null && c is ComboBox sb)
                {
                    sb.SelectedIndex = Math.Min(sb.Items.Count - 1, v switch { CatiTipi t => (int)t, bool b => b ? 1 : 0, _ => 0 });
                    continue;
                }
                string s = v switch { double d => d.ToString("0.###", Tr), int i => i.ToString(Tr), _ => v?.ToString() ?? "" };
                if (c is ComboBox cb && cb.DropDownStyle == ComboBoxStyle.DropDownList)
                {
                    int idx = cb.Items.IndexOf(s);
                    cb.SelectedIndex = idx >= 0 ? idx : (cb.Items.Count > 0 ? 0 : -1);
                }
                else c.Text = s;
            }
            _katman.Items.Clear();
            _katman.Items.AddRange((g.Katmanlar ?? new()).Cast<object>().ToArray());
            KatmanToplami();
            _cokgenYaziliyor = true; _cokgen.Text = MimariYerlesim.CokgenMetni(g.Cokgenler, g.IcSacaklar); _cokgenYaziliyor = false; _cokgenElle = g.CokgenElle;
            DelikMetniYaz(g.Delikler ?? new()); _delikElle = g.DelikElle;
            _capraz = (g.CaprazHatlari ?? new()).Select(c => new CaprazHat { XBoyunca = c.XBoyunca, C = c.C }).ToList();
            _yuzeyEgim = (g.YuzeyEgimleri ?? new()).Select(y => new YuzeyEgim { Eksen = y.Eksen, C = y.C, Isaret = y.Isaret, Egim = y.Egim, Bant = y.Bant }).ToList();
            _seciliYuzey.Clear();
            YuzeyBilgiYaz();
            _ekler.Items.Clear();
            _ekler.Items.AddRange(g.EkPdfler.Where(File.Exists).Cast<object>().ToArray());
            _yukleniyor = false;
        }

        private CatiGirdi Topla(out string hata)
        {
            hata = null;
            var g = _g.Kopya();
            foreach (var (ad, c) in _alanlar)
            {
                var p = typeof(CatiGirdi).GetProperty(ad);
                var s = c.Text.Trim();
                try
                {
                    if (p.PropertyType == typeof(CatiTipi)) p.SetValue(g, (CatiTipi)Math.Max(0, ((ComboBox)c).SelectedIndex));
                    else if (p.PropertyType == typeof(bool)) p.SetValue(g, ((ComboBox)c).SelectedIndex == 1);
                    else if (p.PropertyType == typeof(double)) p.SetValue(g, double.Parse(s.Replace('.', ','), Tr));
                    else if (p.PropertyType == typeof(int)) p.SetValue(g, string.IsNullOrEmpty(s) ? 0 : int.Parse(s, Tr));
                    else p.SetValue(g, s);
                }
                catch { hata ??= $"Geçersiz değer: {ad} = \"{s}\""; }
            }
            g.DwgYolu = _dwg.Text.Trim().Trim('"');
            g.CatiPlaniBasligi = _planBaslik.SelectedItem?.ToString() ?? "";
            g.EkPdfler = _ekler.Items.Cast<string>().ToList();
            g.CokgenElle = _cokgenElle;
            try { g.Delikler = DelikBul.Oku(_delik.Text); } catch (Exception ex) { hata ??= "Delik listesi okunamadı: " + ex.Message; }
            g.DelikElle = _delikElle;
            g.CaprazHatlari = _capraz.Select(c => new CaprazHat { XBoyunca = c.XBoyunca, C = c.C }).ToList();
            g.YuzeyEgimleri = _yuzeyEgim.Select(y => new YuzeyEgim { Eksen = y.Eksen, C = y.C, Isaret = y.Isaret, Egim = y.Egim, Bant = y.Bant }).ToList();
            try { g.Cokgenler = MimariYerlesim.CokgenOku(_cokgen.Text, out var icS); g.IcSacaklar = icS; } catch (Exception ex) { hata ??= "Saçak çokgeni okunamadı: " + ex.Message; }
            g.Katmanlar = _katman.Items.Cast<KaplamaKatmani>().ToList();
            if (g.Katmanlar.Count > 0) g.KaplamaYuku = Math.Round(g.KaplamaToplami, 2);
            return g;
        }

        private void Yaz(string ad, string deger, Color? renk = null)
        {
            if (string.IsNullOrWhiteSpace(deger)) return;
            var c = _alanlar[ad];
            if (c is ComboBox cb && cb.DropDownStyle == ComboBoxStyle.DropDownList)
            {
                int i = cb.Items.IndexOf(deger);
                if (i >= 0) cb.SelectedIndex = i;
            }
            else c.Text = deger;
            c.BackColor = renk ?? DwgRenk;
        }

        /// <summary>Rakım DWG'deki ±0,00 mutlak kotundan geldi (ilçe tablosu üstüne yazmaz).</summary>
        private bool _rakimDwg;

        private void BolgeGuncelle()
        {
            if (_yukleniyor) return;
            var b = BolgeDeposu.Bolge(_alanlar[nameof(CatiGirdi.Il)].Text, _alanlar[nameof(CatiGirdi.Ilce)].Text);
            if (b != null) Yaz(nameof(CatiGirdi.KarBolgesi), b.Value.ToString());
            if (!_rakimDwg && RakimDeposu.Rakim(_alanlar[nameof(CatiGirdi.Il)].Text, _alanlar[nameof(CatiGirdi.Ilce)].Text) is double r) Yaz(nameof(CatiGirdi.Rakim), r.ToString("0", Tr));
        }

        // ------------------------------------------------------------------ hesap ve önizleme
        private void Tetikle() { if (!_yukleniyor) { _gecikme.Stop(); _gecikme.Start(); } }

        private CatiHesap _h;
        private Pafta _pafta;

        private void Hesapla()
        {
            var g = Topla(out var hata);
            if (hata == null) GecmisEkle(g);
            foreach (var l in _oranlar.Values) l.Text = "";
            if (_karBilgi != null) _karBilgi.Text = "";
            if (hata != null) { _ozet.ForeColor = Color.DarkRed; _ozet.Text = hata; return; }
            try
            {
                var h = new CatiHesap(g);
                _h = h;
                _karBilgi.Text = $"Sk = {h.Sk:0.00} kN/m² · μ1 = {h.Mu1:0.00} · s = {h.Kar:0.00} kN/m² ({h.Kar * Hesaplar.KgKn:0} kg/m²)" + (h.KarBelirleyici ? "" : " · hareketli yük belirleyici");
                void O(string k, double oran)
                {
                    var l = _oranlar[k];
                    l.Text = double.IsInfinity(oran) ? "—" : $"%{oran * 100:0}";
                    l.ForeColor = oran <= 1 ? Color.FromArgb(20, 120, 50) : Color.FromArgb(190, 30, 30);
                }
                O("asik", new[] { h.Asik, h.AsikKenar, h.AsikSacak }.Max(e => e.Oran));
                O("mertek", Math.Max(Math.Max(h.Mertek.Oran, h.MertekKenar.Oran), h.Kirim.Oran));
                O("kolon", h.Kolon.Oran);
                if (h.Capraz != null) O("capraz", h.Capraz.Oran); else _oranlar["capraz"].Text = "—";
                O("ankraj", h.Ankraj.Oran);
                O("kaynak", h.Kaynak.Oran);
                var geo = h.Geo;
                _ozet.ForeColor = h.HepsiYeterli ? Color.FromArgb(20, 110, 50) : Color.FromArgb(180, 30, 30);
                _ozet.Text = $"Kar s = {h.Kar:0.00} · rüzgar q = {h.Q:0.00} kN/m² · α = {h.AlfaDerece:0.0}°  |  {geo.Dikmeler.Count} dikme ({geo.GX.Count}x{geo.GY.Count} aks, h ≤ {geo.KolonMaksBoy * 100:0} cm), mahya +{geo.AsikUstuMahya:0.00} m, ilk aşık +{geo.IlkAsikUstu:0.00} m (aşık üstü), " +
                             $"aşık {geo.AsikAraligiEgik * 100:0.#} cm, ızgara ≤ {geo.IzgaraMaks * 100:0.#} cm  |  çelik ≈ {geo.CelikKg:0} kg" +
                             (geo.MahyaYuksekligi > 5.0 ? "  |  DİKKAT: mahya 5,00 m sınırını aşıyor (PAİY md. 40)" : "") +
                             (h.CaprazUyarilari.Count > 0 ? "  |  UYARI: " + string.Join(" ", h.CaprazUyarilari.Distinct()) : "") +
                             (h.HepsiYeterli ? "  |  TÜMÜ YETERLİ" : "  |  YETERSİZ: " + string.Join(", ", h.Tumu.Where(e => !e.Yeterli).Select(e => $"{e.Ad} ({e.Belirleyici?.Ad})")));
                _pafta = CizimUretici.Uret(h, _mim, _onizSecim.SelectedIndex == 3 || _onizSecim.SelectedIndex == 6);
                Onizle();
            }
            catch (Exception ex) { _ozet.ForeColor = Color.DarkRed; _ozet.Text = ex.Message; _pafta = null; Onizle(); }
        }

        private void Onizle()
        {
            if (_pafta == null) { _onizleme.Image = null; return; }
            string k = GorunumAnahtari();
            if (!_pafta.Gorunusler.TryGetValue(k, out var c)) return;
            int w = Math.Max(_onizleme.Width, 400) * 2, hgt = Math.Max(_onizleme.Height, 300) * 2;
            var bmp = new Bitmap(w, hgt);
            _onizAlan = new RectangleF(10, 10, w - 20, hgt - 20);
            using (var gr = Graphics.FromImage(bmp))
            {
                gr.Clear(Color.White);
                if (k == "plan") YuzeyBoya(gr, c);
                CizimGdi.Ciz(gr, _onizAlan, c, Sinir(k));
                if (k == "plan" || k == "ankraj") SecimVurgula(gr, c, Sinir(k));
            }
            var eski = _onizleme.Image;
            _onizleme.Image = bmp;
            eski?.Dispose();
        }

        /// <summary>Seçili çapraz hatları (kırmızı) ve yarım kalmış delik köşesi önizlemede gösterilir.</summary>
        private void SecimVurgula(Graphics gr, Cizim c, (double X0, double Y0, double X1, double Y1)? sinir)
        {
            if (_h == null) return;
            var don = CizimGdi.Donusum(_onizAlan, c, sinir); if (don == null) return;
            var geo = _h.Geo;
            PointF P(double x, double y) => don.Value.Ileri(c.Ox + c.S * x, c.Oy + c.S * y);
            using var kalem = new Pen(Color.FromArgb(170, 220, 30, 30), 5f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            foreach (var h in _capraz)
            {
                var a = h.XBoyunca ? P(geo.X0 - 0.5, h.C) : P(h.C, geo.Y0 - 0.5); var b = h.XBoyunca ? P(geo.X1 + 0.5, h.C) : P(h.C, geo.Y1 + 0.5);
                gr.DrawLine(kalem, a, b);
            }
            if (_delikIlk is { } d) { var p = P(d.X, d.Y); gr.FillEllipse(Brushes.OrangeRed, p.X - 6, p.Y - 6, 12, 12); }
            if (_secimModu.SelectedIndex is 3 or 4)
            {
                using var akalem = new Pen(Color.FromArgb(150, 170, 40, 170), 1.2f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                using var yfont = new Font("Segoe UI", 8f, FontStyle.Bold);
                foreach (var a in _g.MimariAkslar ?? new())
                {
                    var p1 = a.Dusey ? P(a.C, geo.Y0 - 0.6) : P(geo.X0 - 0.6, a.C); var p2 = a.Dusey ? P(a.C, geo.Y1 + 0.6) : P(geo.X1 + 0.6, a.C);
                    gr.DrawLine(akalem, p1, p2);
                    var e = a.Dusey ? P(a.C, geo.Y1 + 0.9) : P(geo.X0 - 1.0, a.C);
                    gr.DrawString(a.Ad, yfont, Brushes.Purple, e.X - 6, e.Y - 7);
                }
            }
            using var dkalem = new Pen(Color.FromArgb(200, 20, 90, 210), 4f) { DashStyle = System.Drawing.Drawing2D.DashStyle.DashDot };
            foreach (var h in geo.Dilatasyonlar)
            {
                var a = h.Dusey ? P(h.C, geo.Y0 - 0.8) : P(geo.X0 - 0.8, h.C); var b = h.Dusey ? P(h.C, geo.Y1 + 0.8) : P(geo.X1 + 0.8, h.C);
                gr.DrawLine(dkalem, a, b);
            }
        }

        private string GorunumAnahtari() => _onizSecim.SelectedIndex switch { 1 => "kesitA", 2 => "kesitB", 3 => "perspektif", 4 => "ankraj", 5 => "detay", 6 => "pafta1", _ => "plan" };
        private (double X0, double Y0, double X1, double Y1)? Sinir(string k) => _gorunum.TryGetValue(k, out var b) ? b : null;

        /// <summary>Önizleme noktası (kontrol pikseli) → çizim dünya koordinatı.</summary>
        private (double X, double Y)? DunyaNoktasi(Point p)
        {
            if (_pafta == null || _onizleme.Image == null || !_pafta.Gorunusler.TryGetValue(GorunumAnahtari(), out var c)) return null;
            var img = _onizleme.Image;
            float z = Math.Min((float)_onizleme.ClientSize.Width / img.Width, (float)_onizleme.ClientSize.Height / img.Height);
            float ox = (_onizleme.ClientSize.Width - img.Width * z) / 2, oy = (_onizleme.ClientSize.Height - img.Height * z) / 2;
            var don = CizimGdi.Donusum(_onizAlan, c, Sinir(GorunumAnahtari()));
            if (don == null) return null;
            return don.Value.Geri(new PointF((p.X - ox) / z, (p.Y - oy) / z));
        }

        /// <summary>Tekerlek: imleç çevresinde yakınlaştır / uzaklaştır; sağ tuşla sürükle: kaydır.</summary>
        private void OnizlemeFare()
        {
            Point? surukBas = null; (double X0, double Y0, double X1, double Y1) surukSinir = default; (double X, double Y) surukDunya = default;
            _onizleme.MouseEnter += (s, e) => _onizleme.Focus();
            _onizleme.MouseWheel += (s, e) =>
            {
                if (_pafta == null || !_pafta.Gorunusler.TryGetValue(GorunumAnahtari(), out var c)) return;
                var p = DunyaNoktasi(e.Location); if (p == null) return;
                var b = Sinir(GorunumAnahtari()) ?? c.Sinir();
                double f = e.Delta > 0 ? 0.8 : 1.25, px = p.Value.X, py = p.Value.Y;
                var yeni = (px + (b.X0 - px) * f, py + (b.Y0 - py) * f, px + (b.X1 - px) * f, py + (b.Y1 - py) * f);
                var tum = c.Sinir();
                if (yeni.Item3 - yeni.Item1 > (tum.X1 - tum.X0) * 1.2 && yeni.Item4 - yeni.Item2 > (tum.Y1 - tum.Y0) * 1.2) _gorunum.Remove(GorunumAnahtari());
                else _gorunum[GorunumAnahtari()] = yeni;
                Onizle();
            };
            _onizleme.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Right || _pafta == null || !_pafta.Gorunusler.TryGetValue(GorunumAnahtari(), out var c)) return;
                var p = DunyaNoktasi(e.Location); if (p == null) return;
                surukBas = e.Location; surukSinir = Sinir(GorunumAnahtari()) ?? c.Sinir(); surukDunya = p.Value;
            };
            _onizleme.MouseMove += (s, e) =>
            {
                if (surukBas == null || e.Button != MouseButtons.Right) return;
                var simdi = DunyaNoktasi(e.Location); if (simdi == null) return;
                double dx = surukDunya.X - simdi.Value.X, dy = surukDunya.Y - simdi.Value.Y;
                var b = Sinir(GorunumAnahtari()) ?? surukSinir;
                _gorunum[GorunumAnahtari()] = (b.X0 + dx, b.Y0 + dy, b.X1 + dx, b.Y1 + dy);
                Onizle();
            };
            _onizleme.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) surukBas = null; };
            // boyut değişince yerleşim bittikten sonra yeniden çiz (olay içinde çizmek yerleşimi bozuyordu)
            _onizleme.SizeChanged += (s, e) => { if (IsHandleCreated) BeginInvoke(new Action(Onizle)); };
        }

        // ------------------------------------------------------------------ bacalar / çatıyı kesen hacimler
        private void DelikSatiri(TableLayoutPanel t)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
            var sol = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Margin = new Padding(0) };
            sol.Controls.Add(new Label { Text = "Bacalar / delikler (m)\nbaca: x0,y0; x1,y1  ·  hacim: …\nplanda Shift+tık: iki köşe / sil", Dock = DockStyle.Fill, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 7.75f) }, 0, 0);
            var bul = new Button { Text = "Mimariden bul", Dock = DockStyle.Fill, Height = 24 };
            bul.Click += (s, e) => DelikleriBul(true);
            sol.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); sol.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
            sol.Controls.Add(bul, 0, 1);
            t.Controls.Add(sol, 0, r);
            t.Controls.Add(_delik, 1, r);
            _delik.TextChanged += (s, e) => { if (!_delikYaziliyor && !_yukleniyor) _delikElle = true; Tetikle(); };
        }

        private void DelikMetniYaz(IEnumerable<CatiDeligi> l)
        {
            _delikYaziliyor = true; _delik.Text = DelikBul.Metin(l); _delikYaziliyor = false;
        }

        /// <summary>Mimari çatı planındaki baca / hacim dikdörtgenleri.</summary>
        private void DelikleriBul(bool zorla)
        {
            if (_mim == null) return;
            try
            {
                var g = Topla(out _);
                var l = DelikBul.Mimariden(_mim, Geometri.YuzeyKur(g));
                // her okumada mimariden yeniden bulunur; elle eklenmiş olup mimaridekilerle çakışmayanlar korunur ("Mimariden bul" yalnız mimaridekileri bırakır)
                int elle = 0;
                if (!zorla && _delikElle)
                {
                    List<CatiDeligi> eski; try { eski = DelikBul.Oku(_delik.Text); } catch { eski = new(); }
                    foreach (var d in eski.Where(d => !l.Any(m => d.X0 < m.X1 && d.X1 > m.X0 && d.Y0 < m.Y1 && d.Y1 > m.Y0))) { l.Add(d); elle++; }
                }
                DelikMetniYaz(l);
                _delikElle = elle > 0;
                _ozet.Text = $"Mimariden {l.Count(d => d.Baca)} baca, {l.Count(d => !d.Baca)} çatıyı kesen hacim bulundu" + (elle > 0 ? $" ({elle} elle eklenen korundu)." : ".");
                Tetikle();
            }
            catch (Exception ex) { _ozet.Text = "Delikler okunamadı: " + ex.Message; }
        }

        // ------------------------------------------------------------------ seç / düzenle (dilatasyon, baca / boşluk, çapraz hattı)
        /// <summary>Basit özellik penceresi: alanlar (ad, değer, seçenekler veya null); Tamam → yeni değerler, Sil → "SİL" anahtarı, Vazgeç → null.</summary>
        private Dictionary<string, string> OzellikPenceresi(string baslik, List<(string Ad, string Deger, string[] Secenek)> alanlar, string aciklama)
        {
            using var f = new Form { Text = baslik, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, Font = Font, Icon = Icon, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(10) };
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230)); t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200));
            if (!string.IsNullOrEmpty(aciklama)) { var a = new Label { Text = aciklama, AutoSize = true, MaximumSize = new Size(430, 0), ForeColor = Color.DimGray, Margin = new Padding(0, 0, 0, 8) }; t.Controls.Add(a, 0, 0); t.SetColumnSpan(a, 2); }
            var kontrol = new Dictionary<string, Control>();
            foreach (var (ad, deger, sec) in alanlar)
            {
                int r = t.RowCount++;
                t.Controls.Add(new Label { Text = ad, AutoSize = true, Margin = new Padding(0, 6, 4, 0) }, 0, r);
                Control c = sec != null ? new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 } : new TextBox { Width = 190, Text = deger };
                if (c is ComboBox cb) { cb.Items.AddRange(sec); cb.SelectedItem = sec.Contains(deger) ? deger : sec[0]; }
                kontrol[ad] = c; t.Controls.Add(c, 1, r);
            }
            var alt = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Dock = DockStyle.Bottom, Margin = new Padding(0, 10, 0, 0) };
            var tamam = new Button { Text = "Uygula", DialogResult = DialogResult.OK, AutoSize = true };
            var iptal = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel, AutoSize = true };
            var sil = new Button { Text = "Sil", DialogResult = DialogResult.Abort, AutoSize = true, ForeColor = Color.DarkRed };
            alt.Controls.Add(tamam); alt.Controls.Add(iptal); alt.Controls.Add(sil);
            int ar = t.RowCount++; t.Controls.Add(alt, 0, ar); t.SetColumnSpan(alt, 2);
            f.Controls.Add(t); f.AcceptButton = tamam; f.CancelButton = iptal;
            var sonuc = f.ShowDialog(this);
            if (sonuc == DialogResult.Abort) return new Dictionary<string, string> { ["SİL"] = "1" };
            if (sonuc != DialogResult.OK) return null;
            return kontrol.ToDictionary(k => k.Key, k => k.Value.Text.Trim());
        }

        private static bool SayiOku(string s, out double v) => double.TryParse((s ?? "").Trim().Replace('.', ','), NumberStyles.Float, Tr, out v);

        /// <summary>Çatı planında tıklanan noktaya en yakın dilatasyon, baca / boşluk ya da çapraz hattı seçilir ve özellikleri düzenlenir.</summary>
        private void SecDuzenle(double x, double y)
        {
            var g = Topla(out _);
            var adaylar = new List<(double Uzak, string Tur, int Indeks)>();
            List<CatiDeligi> del; try { del = DelikBul.Oku(_delik.Text); } catch { del = new(); }
            for (int i = 0; i < del.Count; i++)
            {
                var d = del[i];
                double dx = Math.Max(0, Math.Max(d.X0 - x, x - d.X1)), dy = Math.Max(0, Math.Max(d.Y0 - y, y - d.Y1));
                double u = Math.Sqrt(dx * dx + dy * dy); if (u < 0.3) adaylar.Add((u * 0.5, "delik", i));
            }
            var dp = DilParcalar();
            for (int i = 0; i < dp.Count; i++)
            {
                List<(bool Dusey, double C)> h; try { h = Geometri.DilatasyonOku(dp[i], g.MimariAkslar, () => Geometri.AksReferans(g)); } catch { continue; }
                if (h.Count != 1) continue;
                double u = Math.Abs((h[0].Dusey ? x : y) - h[0].C); if (u < 0.5) adaylar.Add((u, "dil", i));
            }
            for (int i = 0; i < _capraz.Count; i++)
            {
                double u = Math.Abs((_capraz[i].XBoyunca ? y : x) - _capraz[i].C); if (u < 0.5) adaylar.Add((u + 0.01, "capraz", i));
            }
            if (adaylar.Count == 0) { _yuzeyBilgi.Text = "Tıklanan yerde dilatasyon, baca / boşluk ya da çapraz hattı yok (30–50 cm içinde)."; return; }
            var (_, tur, k) = adaylar.OrderBy(a => a.Uzak).First();
            if (tur == "delik")
            {
                var d = del[k];
                var r = OzellikPenceresi("Baca / boşluk", new()
                {
                    ("Tür", d.Baca ? "Baca" : "Çatıyı kesen hacim", new[] { "Baca", "Çatıyı kesen hacim" }),
                    ("Sol kenar x (m)", d.X0.ToString("0.###", Tr), null), ("Alt kenar y (m)", d.Y0.ToString("0.###", Tr), null),
                    ("Genişlik (m)", d.En.ToString("0.###", Tr), null), ("Derinlik (m)", d.Boy.ToString("0.###", Tr), null),
                    ("Çevre payı (m, tümü için)", g.DelikPayi.ToString("0.###", Tr), null),
                }, "Nesnenin plandaki dikdörtgeni (çatı yerel ekseni, m). Çatı bu dikdörtgen + çevre payı kadar açılır.");
                if (r == null) return;
                if (r.ContainsKey("SİL")) del.RemoveAt(k);
                else
                {
                    if (!SayiOku(r["Sol kenar x (m)"], out var x0) || !SayiOku(r["Alt kenar y (m)"], out var y0) || !SayiOku(r["Genişlik (m)"], out var en) || !SayiOku(r["Derinlik (m)"], out var boy) || en <= 0.05 || boy <= 0.05)
                    { _yuzeyBilgi.Text = "Baca / boşluk ölçüleri okunamadı."; return; }
                    del[k] = new CatiDeligi { X0 = x0, Y0 = y0, X1 = x0 + en, Y1 = y0 + boy, Baca = r["Tür"] == "Baca" };
                    if (SayiOku(r["Çevre payı (m, tümü için)"], out var pay) && pay >= 0) Yaz(nameof(CatiGirdi.DelikPayi), pay.ToString("0.###", Tr), SystemColors.Window);
                }
                DelikMetniYaz(del); _delikElle = true;
                _yuzeyBilgi.Text = r.ContainsKey("SİL") ? "Baca / boşluk silindi." : "Baca / boşluk güncellendi.";
            }
            else if (tur == "dil")
            {
                var m = DilParcaMm(dp[k]); if (m == null) return;
                var r = OzellikPenceresi("Dilatasyon", new()
                {
                    ("Doğrultu", m.Value.Dusey ? "Düşey (x sabit)" : "Yatay (y sabit)", new[] { "Düşey (x sabit)", "Yatay (y sabit)" }),
                    (m.Value.Dusey ? "Konum: ilk sol akstan (mm)" : "Konum: üst akstan (mm)", m.Value.Mm.ToString("0.#", Tr), null),
                    ("Derz genişliği (mm, tümü için)", g.DilatasyonDerzMm.ToString("0.#", Tr), null),
                }, "Konum çizimdeki aks ölçüsüne göredir: düşey derz ilk (sol) aksdan sağa, yatay derz üst aksdan aşağı.");
                if (r == null) return;
                if (r.ContainsKey("SİL")) dp.RemoveAt(k);
                else
                {
                    string konum = r.Keys.First(a => a.StartsWith("Konum"));
                    if (!SayiOku(r[konum], out var mm)) { _yuzeyBilgi.Text = "Dilatasyon konumu okunamadı."; return; }
                    dp[k] = (r["Doğrultu"].StartsWith("Düşey") ? "sol=" : "ust=") + mm.ToString("0.#", Tr);
                    if (SayiOku(r["Derz genişliği (mm, tümü için)"], out var dz) && dz >= 10) Yaz(nameof(CatiGirdi.DilatasyonDerzMm), dz.ToString("0.#", Tr), SystemColors.Window);
                }
                DilParcalarYaz(dp);
                _yuzeyBilgi.Text = r.ContainsKey("SİL") ? "Dilatasyon silindi." : "Dilatasyon güncellendi.";
            }
            else
            {
                var h = _capraz[k];
                var tipler = SecimListesi(nameof(CatiGirdi.CaprazTekli));
                var pk = (ComboBox)_alanlar[nameof(CatiGirdi.CaprazProfil)];
                var r = OzellikPenceresi("Çapraz hattı", new()
                {
                    (h.XBoyunca ? "Hat y (m) — x doğrultusunda" : "Hat x (m) — y doğrultusunda", h.C.ToString("0.###", Tr), null),
                    ("Çapraz tipi (tümü)", tipler[g.CaprazTekli ? 1 : 0], tipler),
                    ("Çapraz profili (tümü)", g.CaprazProfil, pk.Items.Cast<object>().Select(o => o.ToString()).ToArray()),
                }, "Hat, 15 cm içindeki en yakın dikme sırasına oturur.");
                if (r == null) return;
                if (r.ContainsKey("SİL")) _capraz.RemoveAt(k);
                else
                {
                    string konum = r.Keys.First(a => a.StartsWith("Hat"));
                    if (SayiOku(r[konum], out var cv)) _capraz[k] = new CaprazHat { XBoyunca = h.XBoyunca, C = cv };
                    ((ComboBox)_alanlar[nameof(CatiGirdi.CaprazTekli)]).SelectedIndex = Array.IndexOf(tipler, r["Çapraz tipi (tümü)"]);
                    pk.Text = r["Çapraz profili (tümü)"];
                }
                _yuzeyBilgi.Text = r.ContainsKey("SİL") ? "Çapraz hattı silindi." : "Çapraz hattı güncellendi.";
            }
            Tetikle();
        }

        // ------------------------------------------------------------------ dilatasyon listesi (mm ile konum)
        private List<string> DilParcalar() => _alanlar[nameof(CatiGirdi.Dilatasyon)].Text.Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        private void DilParcalarYaz(List<string> l) => _alanlar[nameof(CatiGirdi.Dilatasyon)].Text = string.Join("; ", l);

        /// <summary>Parçanın doğrultusu ve aks ölçüsüne göre mm konumu (düşey: ilk sol akstan, yatay: üst akstan).</summary>
        private (bool Dusey, double Mm)? DilParcaMm(string parca)
        {
            try
            {
                var g = Topla(out _);
                var h = Geometri.DilatasyonOku(parca, g.MimariAkslar, () => Geometri.AksReferans(g));
                if (h.Count != 1) return null;
                var rf = Geometri.AksReferans(g);
                return (h[0].Dusey, Math.Round((h[0].Dusey ? h[0].C - rf.Sol : rf.Ust - h[0].C) * 1000, 1));
            }
            catch { return null; }
        }

        private void DilatasyonListesi()
        {
            int sec = _dilSecim.SelectedIndex;
            var l = DilParcalar();
            _dilSecim.Items.Clear();
            for (int i = 0; i < l.Count; i++)
            {
                var m = DilParcaMm(l[i]);
                _dilSecim.Items.Add(m == null ? $"{i + 1}: {l[i]}" : $"{i + 1}: {(m.Value.Dusey ? "düşey" : "yatay")} {m.Value.Mm:0} mm");
            }
            if (_dilSecim.Items.Count > 0) _dilSecim.SelectedIndex = Math.Clamp(sec, 0, _dilSecim.Items.Count - 1);
            else { _dilMm.Text = ""; _dilYon.Text = ""; }
        }

        private void DilatasyonSecimYaz()
        {
            var l = DilParcalar(); int i = _dilSecim.SelectedIndex;
            if (i < 0 || i >= l.Count) { _dilMm.Text = ""; _dilYon.Text = ""; return; }
            var m = DilParcaMm(l[i]);
            _dilYon.Text = m == null ? "" : m.Value.Dusey ? "ilk sol akstan" : "üst akstan";
            _dilMm.Text = m == null ? "" : m.Value.Mm.ToString("0.#", Tr);
        }

        /// <summary>Seçili dilatasyonu kutudaki mm değerine (delta null) ya da delta mm kadar kaydırır; parça "sol=…" / "ust=…" biçimine çevrilir.</summary>
        private void DilatasyonMmUygula(int? delta)
        {
            var l = DilParcalar(); int i = _dilSecim.SelectedIndex;
            if (i < 0 || i >= l.Count) { _yuzeyBilgi.Text = "Önce bir dilatasyon seçin veya ekleyin."; return; }
            var m = DilParcaMm(l[i]); if (m == null) { _yuzeyBilgi.Text = "Dilatasyon satırı okunamadı."; return; }
            double v;
            if (delta == null) { if (!double.TryParse(_dilMm.Text.Trim().Replace('.', ','), NumberStyles.Float, Tr, out v)) { _yuzeyBilgi.Text = "Konumu mm olarak yazın."; return; } }
            else v = m.Value.Mm + delta.Value;
            l[i] = (m.Value.Dusey ? "sol=" : "ust=") + v.ToString("0.#", Tr);
            DilParcalarYaz(l);
            _dilSecim.SelectedIndex = i;
            _yuzeyBilgi.Text = $"Dilatasyon {i + 1}: {(m.Value.Dusey ? "ilk sol akstan" : "üst akstan")} {v:0.#} mm.";
            Tetikle();
        }

        private void DilatasyonYeni(bool dusey)
        {
            var l = DilParcalar();
            double v = double.TryParse(_dilMm.Text.Trim().Replace('.', ','), NumberStyles.Float, Tr, out var t) ? t : 10000;
            l.Add((dusey ? "sol=" : "ust=") + v.ToString("0.#", Tr));
            DilParcalarYaz(l);
            _dilSecim.SelectedIndex = _dilSecim.Items.Count - 1;
            _yuzeyBilgi.Text = $"Yeni {(dusey ? "düşey" : "yatay")} dilatasyon {v:0.#} mm; konumu düzeltip \"Konumu uygula\" deyin.";
            Tetikle();
        }

        private void DilatasyonSil()
        {
            var l = DilParcalar(); int i = _dilSecim.SelectedIndex;
            if (i < 0 || i >= l.Count) return;
            l.RemoveAt(i); DilParcalarYaz(l);
            _yuzeyBilgi.Text = "Dilatasyon silindi.";
            Tetikle();
        }

        // ------------------------------------------------------------------ geri al / ileri al
        private static readonly System.Text.Json.JsonSerializerOptions _gecmisJs = new();
        private void GecmisEkle(CatiGirdi g)
        {
            if (_gecmisUyg) return;
            var j = System.Text.Json.JsonSerializer.Serialize(g, _gecmisJs);
            if (_gecmisI >= 0 && _gecmis[_gecmisI] == j) return;
            if (_gecmisI < _gecmis.Count - 1) _gecmis.RemoveRange(_gecmisI + 1, _gecmis.Count - _gecmisI - 1);
            _gecmis.Add(j);
            if (_gecmis.Count > 100) _gecmis.RemoveAt(0);
            _gecmisI = _gecmis.Count - 1;
        }

        private void GecmisUygula(int i)
        {
            _gecmisUyg = true;
            try
            {
                _gecmisI = i;
                _g = System.Text.Json.JsonSerializer.Deserialize<CatiGirdi>(_gecmis[i]);
                Doldur(_g);
                Hesapla();
                _gecmis[i] = System.Text.Json.JsonSerializer.Serialize(Topla(out _), _gecmisJs);   // form biçimine göre olağanlaştır
            }
            finally { _gecmisUyg = false; }
            _gecikme.Stop();
        }

        private void GeriAl()
        {
            if (_gecmisI <= 0) { _durum.Text = "Geri alınacak değişiklik yok."; return; }
            GecmisUygula(_gecmisI - 1); _durum.Text = $"Geri alındı ({_gecmisI + 1}/{_gecmis.Count}).";
        }

        private void IleriAl()
        {
            if (_gecmisI >= _gecmis.Count - 1) { _durum.Text = "İleri alınacak değişiklik yok."; return; }
            GecmisUygula(_gecmisI + 1); _durum.Text = $"İleri alındı ({_gecmisI + 1}/{_gecmis.Count}).";
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            bool metin = ActiveControl is TextBoxBase || (ActiveControl is ComboBox cb && cb.DropDownStyle == ComboBoxStyle.DropDown);
            if (keyData == (Keys.Control | Keys.S)) { ProjeKaydet(false); return true; }
            if (keyData == (Keys.Control | Keys.O)) { ProjeAc(); return true; }
            if (!metin && keyData == (Keys.Control | Keys.Z)) { GeriAl(); return true; }
            if (!metin && (keyData == (Keys.Control | Keys.Y) || keyData == (Keys.Control | Keys.Shift | Keys.Z))) { IleriAl(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ------------------------------------------------------------------ proje dosyası (.cati: girdilerin JSON kaydı)
        private void ProjeKaydet(bool farkli)
        {
            var g = Topla(out var hata);
            if (hata != null) { MessageBox.Show(this, hata, Text); return; }
            string yol = _projeYolu;
            if (farkli || string.IsNullOrEmpty(yol))
            {
                using var d = new SaveFileDialog { Filter = "Çelik çatı projesi (*.cati)|*.cati", DefaultExt = "cati", AddExtension = true,
                    FileName = Path.GetFileNameWithoutExtension(string.IsNullOrEmpty(g.DwgYolu) ? "celik_cati" : g.DwgYolu) + (string.IsNullOrEmpty(g.Blok) ? "" : "_" + g.Blok) + ".cati",
                    InitialDirectory = File.Exists(g.DwgYolu) ? Path.GetDirectoryName(g.DwgYolu) : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) };
                if (d.ShowDialog(this) != DialogResult.OK) return;
                yol = d.FileName;
            }
            try
            {
                File.WriteAllText(yol, System.Text.Json.JsonSerializer.Serialize(g, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                _projeYolu = yol; _projeAdi.Text = Path.GetFileName(yol); _ipucu.SetToolTip(_projeAdi, yol);
                if (!_otomatik) { CatiDepo.SonGirdiyiYaz(g); CatiDepo.ProjeYaz(g); }   // test (ekran) kipinde kullanıcı kayıtlarına yazılmaz
                _durum.Text = "Proje kaydedildi: " + yol;
            }
            catch (Exception ex) { MessageBox.Show(this, "Kaydedilemedi: " + ex.Message, Text); }
        }

        private async void ProjeAc()
        {
            using var d = new OpenFileDialog { Filter = "Çelik çatı projesi (*.cati)|*.cati|Tüm dosyalar|*.*" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            await ProjeAcYol(d.FileName);
        }

        internal async Task ProjeAcYol(string yol)
        {
            CatiGirdi g;
            try { g = System.Text.Json.JsonSerializer.Deserialize<CatiGirdi>(File.ReadAllText(yol)) ?? throw new InvalidDataException("boş dosya"); }
            catch (Exception ex) { MessageBox.Show(this, "Proje açılamadı: " + ex.Message, Text); return; }
            _projeYolu = yol; _projeAdi.Text = Path.GetFileName(yol); _ipucu.SetToolTip(_projeAdi, yol);
            _gecmis.Clear(); _gecmisI = -1;
            if (File.Exists(g.DwgYolu))
            {
                // mimari DWG yeniden okunur; girdiler kayıt yerine bu dosyadan
                _acilanGirdi = g;
                await DwgYukle(g.DwgYolu, g.Blok);
                _acilanGirdi = null;
            }
            else
            {
                _g = g; Doldur(_g); _dwg.Text = g.DwgYolu ?? "";
                _durum.Text = "Proje açıldı; mimari DWG bulunamadı (" + g.DwgYolu + "), çatı girdilerdeki çokgenden kuruldu.";
                Hesapla();
            }
            _durum.Text = "Proje açıldı: " + yol + "  ·  " + _durum.Text;
        }

        /// <summary>Plan önizlemesinde dilatasyon hattı ekler (x = tıklanan x veya y = tıklanan y, 1 cm yuvarlak); 30 cm içindeki hatta tıklanırsa siler.</summary>
        private void DilatasyonTikla(double x, double y, bool dusey)
        {
            var kutu = _alanlar[nameof(CatiGirdi.Dilatasyon)];
            double c = Math.Round(dusey ? x : y, 2);
            var parca = kutu.Text.Split(new[] { ';', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            // var olan hatta (30 cm) tık siler
            for (int k = 0; k < parca.Count; k++)
            {
                List<(bool Dusey, double C)> h1; try { h1 = Geometri.DilatasyonOku(parca[k], _g.MimariAkslar); } catch { continue; }
                if (h1.Count == 1 && h1[0].Dusey == dusey && Math.Abs(h1[0].C - c) < 0.30)
                { parca.RemoveAt(k); kutu.Text = string.Join("; ", parca); _yuzeyBilgi.Text = "Dilatasyon hattı silindi."; Tetikle(); return; }
            }
            // mimari akslar: tıklanan yerin iki yanındaki komşu akslar 1,0 m'den yakınsa (çift kolon hattı) "aks A-B", yoksa 0,4 m içindeki aks
            var ak = (_g.MimariAkslar ?? new()).Where(a => a.Dusey == dusey).OrderBy(a => a.C).ToList();
            var sol = ak.LastOrDefault(a => a.C <= c); var sag = ak.FirstOrDefault(a => a.C > c);
            // iki yakın mimari aksın arasıysa tam ortası; konum aks ölçüsüne göre mm olarak yazılır (10 mm yuvarlak)
            double cc = sol != null && sag != null && sag.C - sol.C <= 1.0 ? (sol.C + sag.C) / 2 : c;
            var rf = Geometri.AksReferans(Topla(out _));
            double mm = Math.Round((dusey ? cc - rf.Sol : rf.Ust - cc) * 100) * 10;
            string yeni = (dusey ? "sol=" : "ust=") + mm.ToString("0", Tr);
            parca.Add(yeni);
            kutu.Text = string.Join("; ", parca);
            _dilSecim.SelectedIndex = _dilSecim.Items.Count - 1;
            _yuzeyBilgi.Text = $"Dilatasyon eklendi: {(dusey ? "ilk sol akstan" : "üst akstan")} {mm:0} mm" + (cc != c ? $" (mimari aks {sol.Ad}–{sag.Ad} arası)" : "") + ". Aşağıdan mm ile düzeltip kaydırabilirsiniz.";
            Tetikle();
        }

        /// <summary>Plan önizlemesinde Shift+tık: iki köşe ile delik ekler; deliğin içine tıklanırsa siler.</summary>
        private void DelikTikla(double x, double y)
        {
            List<CatiDeligi> l;
            try { l = DelikBul.Oku(_delik.Text); } catch { l = new(); }
            int i = l.FindIndex(d => x >= d.X0 && x <= d.X1 && y >= d.Y0 && y <= d.Y1);
            if (i >= 0) { l.RemoveAt(i); _delikIlk = null; _yuzeyBilgi.Text = "Delik silindi."; }
            else if (_delikIlk == null) { _delikIlk = (x, y); _yuzeyBilgi.Text = "Deliğin karşı köşesine Shift+tıklayın."; return; }
            else
            {
                var a = _delikIlk.Value; _delikIlk = null;
                var d = new CatiDeligi { X0 = Math.Round(Math.Min(a.X, x), 3), Y0 = Math.Round(Math.Min(a.Y, y), 3), X1 = Math.Round(Math.Max(a.X, x), 3), Y1 = Math.Round(Math.Max(a.Y, y), 3) };
                if (d.En < 0.05 || d.Boy < 0.05) { _yuzeyBilgi.Text = "Delik çok küçük."; return; }
                d.Baca = Math.Min(d.En, d.Boy) <= 1.2;
                l.Add(d);
                _yuzeyBilgi.Text = $"{(d.Baca ? "Baca" : "Hacim")} eklendi: {d.En * 1000:0} x {d.Boy * 1000:0} mm.";
            }
            _delikElle = true;
            DelikMetniYaz(l);
            Tetikle();
        }

        // ------------------------------------------------------------------ farklı eğimli yüzeyler
        private Control YuzeyPaneli()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 116, ColumnCount = 6, RowCount = 4, Padding = new Padding(0, 4, 0, 0) };
            for (int i = 0; i < 5; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 20)); t.RowStyles.Add(new RowStyle(SizeType.Absolute, 22)); t.RowStyles.Add(new RowStyle(SizeType.Absolute, 34)); t.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            {
                // dilatasyon: seçili hattın konumu aks ölçüsüne göre (düşey: ilk sol akstan, yatay: üst akstan, mm); kaydırma ve silme
                var dp = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
                dp.Controls.Add(new Label { Text = "Dilatasyon", AutoSize = true, Margin = new Padding(4, 7, 2, 0), Font = new Font("Segoe UI", 9f, FontStyle.Bold) });
                dp.Controls.Add(_dilSecim); dp.Controls.Add(_dilYon); dp.Controls.Add(_dilMm);
                dp.Controls.Add(new Label { Text = "mm", AutoSize = true, Margin = new Padding(2, 7, 4, 0) });
                Button DB(string s0, EventHandler h) { var b = new Button { Text = s0, AutoSize = true, Height = 27, Margin = new Padding(2, 1, 0, 0) }; b.Click += h; return b; }
                dp.Controls.Add(DB("Konumu uygula", (s, a) => DilatasyonMmUygula(null)));
                foreach (var d0 in new[] { -100, -10, 10, 100 }) { int d1 = d0; dp.Controls.Add(DB((d1 > 0 ? "+" : "−") + Math.Abs(d1), (s, a) => DilatasyonMmUygula(d1))); }
                dp.Controls.Add(DB("Yeni düşey", (s, a) => DilatasyonYeni(true)));
                dp.Controls.Add(DB("Yeni yatay", (s, a) => DilatasyonYeni(false)));
                dp.Controls.Add(DB("Sil", (s, a) => DilatasyonSil()));
                _dilSecim.SelectedIndexChanged += (s, a) => DilatasyonSecimYaz();
                _dilMm.KeyDown += (s, a) => { if (a.KeyCode == Keys.Enter) { a.SuppressKeyPress = true; DilatasyonMmUygula(null); } };
                t.Controls.Add(dp, 0, 3); t.SetColumnSpan(dp, 6);
            }
            var bas = new Label { Text = "Yüzey eğimi: çatı planında yüzeye tıklayın (Ctrl+tık: çoklu)  ·  Çapraz: kolon ankraj planında dikme aks hattına tıklayın (tekrar tık: kaldır)", Dock = DockStyle.Fill, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8.5f), TextAlign = ContentAlignment.MiddleLeft };
            t.Controls.Add(bas, 0, 0); t.SetColumnSpan(bas, 5);
            t.Controls.Add(_yuzeyBilgi, 0, 1); t.SetColumnSpan(_yuzeyBilgi, 5);
            var e = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            e.Controls.Add(new Label { Text = "Eğim %", AutoSize = true, Margin = new Padding(4, 7, 2, 0) });
            e.Controls.Add(_yuzeyEgimKutu);
            { var eb = new Button { Text = "Eğimi uygula", AutoSize = true, Height = 27, Margin = new Padding(3, 1, 0, 0) }; eb.Click += (s, a) => YuzeyEgimUygula(false); e.Controls.Add(eb); }
            e.Controls.Add(new Label { Text = "İlk aşık üst kotu (m)", AutoSize = true, Margin = new Padding(10, 7, 2, 0) });
            e.Controls.Add(_yuzeyKotKutu);
            var kb = new Button { Text = "Kotu uygula", AutoSize = true, Height = 27, Margin = new Padding(3, 1, 0, 0) }; kb.Click += (s, a) => YuzeyKotUygula();
            e.Controls.Add(kb);
            _yuzeyKotKutu.KeyDown += (s, a) => { if (a.KeyCode == Keys.Enter) { a.SuppressKeyPress = true; YuzeyKotUygula(); } };
            t.Controls.Add(e, 0, 2);
            Button B(string s, EventHandler h) { var b = new Button { Text = s, AutoSize = true, Height = 27, Margin = new Padding(3, 1, 0, 0) }; b.Click += h; return b; }
            t.Controls.Add(B("Genel eğime döndür", (s, a) => YuzeyEgimUygula(true)), 2, 2);
            t.Controls.Add(B("Tümünü sıfırla", (s, a) => { _yuzeyEgim.Clear(); _seciliYuzey.Clear(); YuzeyBilgiYaz(); Tetikle(); }), 3, 2);
            t.Controls.Add(B("Tümüne uygula", (s, a) => TopluEgim()), 4, 2);
            t.Controls.Add(B("Çaprazları sil", (s, a) => { _capraz.Clear(); _yuzeyBilgi.Text = "Çapraz hatları silindi."; Tetikle(); }), 5, 2);
            _yuzeyEgimKutu.KeyDown += (s, a) => { if (a.KeyCode == Keys.Enter) { a.SuppressKeyPress = true; YuzeyEgimUygula(false); } };
            _onizleme.MouseClick += (s, a) => YuzeyTikla(a);
            _onizleme.Cursor = Cursors.Hand;
            return t;
        }

        private static bool AyniYuzey(Duzlem a, string eksen, double c, int isaret) => a.Eksen.ToString() == eksen && a.Isaret == isaret && Math.Abs(a.C - c) < 1e-3;
        private YuzeyEgim Kayit(Duzlem d) => _yuzeyEgim.FirstOrDefault(y => AyniYuzey(d, y.Eksen, y.C, y.Isaret));
        /// <summary>Yüzeyin kayıtsız (varsayılan) eğimi: parapet bandında bant eğimi, diğerlerinde genel eğim.</summary>
        private double VarsayilanEgim(Duzlem d)
        {
            if (_h == null || !_h.Geo.BantVar || !_h.Geo.Yuzey.BantDuzlemi(d)) return GenelEgim();
            return _g.BantEgimYuzde > 0.5 ? _g.BantEgimYuzde : GenelEgim();
        }
        private double GenelEgim() => double.TryParse(_alanlar[nameof(CatiGirdi.EgimYuzde)].Text.Trim().Replace('.', ','), NumberStyles.Float, Tr, out var v) ? v : 0;

        private static string YuzeyAdi(Duzlem d) =>
            (d.Eksen == 'x' ? (d.Isaret > 0 ? "batı" : "doğu") : (d.Isaret > 0 ? "güney" : "kuzey")) + $" saçaklı yüzey ({d.Eksen} = {d.C.ToString("0.##", Tr)} m)";

        /// <summary>
        /// Seçili yüzeylere ilk aşık üst kotu: ana yüzeyler ortak kot (İlk aşık üst kotu alanı), dış (bant) yüzeyleri ortak kot alır —
        /// aynı gruptaki yüzeyler kırım / mahya çizgilerinde birleştiğinden kotları birlikte değişir.
        /// </summary>
        private void YuzeyKotUygula()
        {
            if (_h == null || _seciliYuzey.Count == 0) { _yuzeyBilgi.Text = "Önce çatı planında yüzey seçin."; return; }
            if (!double.TryParse(_yuzeyKotKutu.Text.Trim().Replace('.', ','), NumberStyles.Float, Tr, out var v) || v < 0 || v > 10)
            { _yuzeyBilgi.Text = "Kot 0 – 10 m arasında olmalı (döşeme üstünden, aşık üstü)."; return; }
            bool bant = _seciliYuzey.Any(d => _h.Geo.BantVar && _h.Geo.Yuzey.BantDuzlemi(d));
            bool ana = _seciliYuzey.Any(d => !(_h.Geo.BantVar && _h.Geo.Yuzey.BantDuzlemi(d)));
            if (bant) _g.BantIlkAsikKotu = v;
            if (ana) { Yaz(nameof(CatiGirdi.IlkAsikKotu), v.ToString("0.###", Tr), SystemColors.Window); if (v > 0) Yaz(nameof(CatiGirdi.MahyaKotu), "0", SystemColors.Window); }
            _yuzeyBilgi.Text = (bant && ana ? "Ana ve dış yüzeyler" : bant ? "Dış (bant) yüzeyleri" : "Ana yüzeyler") + $": ilk aşık üst kotu +{v:0.00} m.";
            Tetikle();
        }

        private void YuzeyBilgiYaz()
        {
            string kayit = _yuzeyEgim.Count == 0 ? "tüm yüzeyler genel eğimde" : $"{_yuzeyEgim.Count} yüzey farklı eğimli";
            if (_seciliYuzey.Count == 0) { _yuzeyBilgi.Text = $"Seçili yüzey yok · {kayit}"; return; }
            var egimler = _seciliYuzey.Select(d => Kayit(d)?.Egim ?? VarsayilanEgim(d)).Distinct().ToList();
            string ad = _seciliYuzey.Count == 1 ? YuzeyAdi(_seciliYuzey[0]) : $"{_seciliYuzey.Count} yüzey";
            var kotlar = _h == null ? new List<double>() : _seciliYuzey.Select(d => Math.Round(_h.Geo.BantVar && _h.Geo.Yuzey.BantDuzlemi(d) ? _h.Geo.BantIlkAsikUstu : _h.Geo.IlkAsikUstu, 2)).Distinct().ToList();
            _yuzeyBilgi.Text = $"Seçili: {ad} · %{string.Join(" / %", egimler.Select(v => v.ToString("0.#", Tr)))}" + (kotlar.Count > 0 ? $" · ilk aşık üstü +{string.Join(" / +", kotlar.Select(k => k.ToString("0.00", Tr)))} m" : "") + $" · {kayit}";
            if (kotlar.Count == 1) _yuzeyKotKutu.Text = kotlar[0].ToString("0.00", Tr);
            if (egimler.Count == 1) _yuzeyEgimKutu.Text = egimler[0].ToString("0.#", Tr);
        }

        private void YuzeyTikla(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && (_onizSecim.SelectedIndex == 4 || (_secimModu.SelectedIndex == 1 && _onizSecim.SelectedIndex == 0))) { CaprazTikla(e); return; }
            if (e.Button != MouseButtons.Left || _onizSecim.SelectedIndex != 0 || _h == null || _pafta == null || _onizleme.Image == null) return;
            if (!_pafta.Gorunusler.TryGetValue("plan", out var c)) return;
            var img = _onizleme.Image;
            float z = Math.Min((float)_onizleme.ClientSize.Width / img.Width, (float)_onizleme.ClientSize.Height / img.Height);
            float ox = (_onizleme.ClientSize.Width - img.Width * z) / 2, oy = (_onizleme.ClientSize.Height - img.Height * z) / 2;
            var don = CizimGdi.Donusum(_onizAlan, c, Sinir(GorunumAnahtari()));
            if (don == null) return;
            var (wx, wy) = don.Value.Geri(new PointF((e.X - ox) / z, (e.Y - oy) / z));
            double x = (wx - c.Ox) / c.S, y = (wy - c.Oy) / c.S;
            if ((ModifierKeys & Keys.Shift) != 0 || _secimModu.SelectedIndex == 2) { DelikTikla(x, y); return; }
            if (_secimModu.SelectedIndex is 3 or 4) { DilatasyonTikla(x, y, _secimModu.SelectedIndex == 3); return; }
            if (_secimModu.SelectedIndex == 5) { SecDuzenle(x, y); return; }
            var yz = _h.Geo.Yuzey;
            bool ctrl = (ModifierKeys & Keys.Control) != 0;
            if (!yz.Icinde(x, y)) { if (!ctrl) { _seciliYuzey.Clear(); YuzeyBilgiYaz(); Onizle(); } return; }
            if (yz.OlukIcinde(x, y) && !(_h.Geo.BantVar && yz.Bantta(x, y))) return;
            var d = yz.Uzaklik(x, y).Duzlem;
            d = new Duzlem(d.Eksen, Math.Round(d.C, 4), d.Isaret);
            int i = _seciliYuzey.FindIndex(q => AyniYuzey(q, d.Eksen.ToString(), d.C, d.Isaret));
            if (ctrl) { if (i >= 0) _seciliYuzey.RemoveAt(i); else _seciliYuzey.Add(d); }
            else { _seciliYuzey.Clear(); _seciliYuzey.Add(d); }
            YuzeyBilgiYaz();
            Onizle();
            _yuzeyEgimKutu.Focus(); _yuzeyEgimKutu.SelectAll();
        }

        /// <summary>Ekran testi: model noktasını önizleme pikseline çevirip tıklar (dönüşümün iki yönünü de sınar), eğimi uygular.</summary>
        /// <summary>Test: formdaki güncel girdi (ekran testinde JSON olarak yazılır).</summary>
        internal CatiGirdi TestGirdi() => Topla(out _);
        /// <summary>Test: "kaydir:100", "geri", "ileri", "kaydet:yol", "ac:yol" işlemleri sırayla.</summary>
        internal async Task TestIslem(string islem)
        {
            foreach (var t in islem.Split('|', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = t.Split(':', 2);
                switch (p[0])
                {
                    case "kaydir": DilatasyonMmUygula(int.Parse(p[1])); break;
                    case "geri": GeriAl(); break;
                    case "ileri": IleriAl(); break;
                    case "kaydet": _projeYolu = p[1]; ProjeKaydet(false); break;
                    case "ac": await ProjeAcYol(p[1]); break;
                }
                await Task.Delay(1200); Application.DoEvents(); Hesapla();
                Console.Error.WriteLine($"{t}: Dilatasyon=\"{Topla(out _).Dilatasyon}\" geçmiş {_gecmisI + 1}/{_gecmis.Count}");
            }
        }
        /// <summary>Test: dilatasyon modunda (x, y) noktasına tıklama.</summary>
        internal async Task TestDilatasyonTikla(double x, double y, bool dusey) { _secimModu.SelectedIndex = dusey ? 3 : 4; DilatasyonTikla(x, y, dusey); await Task.Delay(1500); Hesapla(); Onizle(); }

        internal async Task TestYuzeyTikla(double x, double y, double egim, bool ctrlYok = true)
        {
            Hesapla();
            if (_pafta == null || !_pafta.Gorunusler.TryGetValue("plan", out var c) || _onizleme.Image == null) return;
            var don = CizimGdi.Donusum(_onizAlan, c, Sinir(GorunumAnahtari())).Value;
            var ip = don.Ileri(c.Ox + c.S * x, c.Oy + c.S * y);
            var img = _onizleme.Image;
            float z = Math.Min((float)_onizleme.ClientSize.Width / img.Width, (float)_onizleme.ClientSize.Height / img.Height);
            float ox = (_onizleme.ClientSize.Width - img.Width * z) / 2, oy = (_onizleme.ClientSize.Height - img.Height * z) / 2;
            YuzeyTikla(new MouseEventArgs(MouseButtons.Left, 1, (int)Math.Round(ip.X * z + ox), (int)Math.Round(ip.Y * z + oy), 0));
            if (egim > 0) { _yuzeyEgimKutu.Text = egim.ToString("0.#", Tr); YuzeyEgimUygula(false); Hesapla(); }
            await Task.Delay(100);
        }

        /// <summary>Toplu eğim: kutudaki eğim tüm yüzeylere (genel eğim ve parapet bandı) verilir, yüzeye özel eğimler silinir.</summary>
        private void TopluEgim()
        {
            if (!double.TryParse(_yuzeyEgimKutu.Text.Trim().Replace('.', ','), NumberStyles.Float, Tr, out var v) || v < 1 || v > 100)
            { _yuzeyBilgi.Text = "Eğim %1 – %100 arasında olmalı."; return; }
            _yuzeyEgim.Clear();
            Yaz(nameof(CatiGirdi.EgimYuzde), v.ToString("0.#", Tr), SystemColors.Window);
            if (_g.BantEgimYuzde > 0.5) _g.BantEgimYuzde = v;
            YuzeyBilgiYaz();
            Tetikle();
        }

        /// <summary>Kolon ankraj planında tıklanan noktaya en yakın dikme aks hattı çapraz hattı olarak eklenir / kaldırılır.</summary>
        private void CaprazTikla(MouseEventArgs e)
        {
            if (_h == null || _pafta == null || _onizleme.Image == null || !_pafta.Gorunusler.TryGetValue(GorunumAnahtari(), out var c)) return;
            var img = _onizleme.Image;
            float z = Math.Min((float)_onizleme.ClientSize.Width / img.Width, (float)_onizleme.ClientSize.Height / img.Height);
            float ox = (_onizleme.ClientSize.Width - img.Width * z) / 2, oy = (_onizleme.ClientSize.Height - img.Height * z) / 2;
            var don = CizimGdi.Donusum(_onizAlan, c, Sinir(GorunumAnahtari()));
            if (don == null) return;
            var (wx, wy) = don.Value.Geri(new PointF((e.X - ox) / z, (e.Y - oy) / z));
            double x = (wx - c.Ox) / c.S, y = (wy - c.Oy) / c.S;
            var geo = _h.Geo;
            if (x < geo.X0 - 0.5 || x > geo.X1 + 0.5 || y < geo.Y0 - 0.5 || y > geo.Y1 + 0.5) return;
            double ex = geo.AksX.Count > 0 ? geo.AksX.OrderBy(v => Math.Abs(v - x)).First() : double.NaN;
            double ey = geo.AksY.Count > 0 ? geo.AksY.OrderBy(v => Math.Abs(v - y)).First() : double.NaN;
            double dx = Math.Abs(ex - x), dy = Math.Abs(ey - y);
            if (!(Math.Min(dx, dy) < 0.40)) { _yuzeyBilgi.Text = "Çapraz için dikme aks hattının üzerine tıklayın."; return; }
            bool xB = dy < dx;                              // y = sabit hattı (x doğrultusunda dikme sırası)
            double cc = xB ? ey : ex;
            int i = _capraz.FindIndex(q => q.XBoyunca == xB && Math.Abs(q.C - cc) < 0.03);
            if (i >= 0) _capraz.RemoveAt(i); else _capraz.Add(new CaprazHat { XBoyunca = xB, C = Math.Round(cc, 3) });
            _yuzeyBilgi.Text = $"Çapraz hatları: {_capraz.Count} · " + (i >= 0 ? "kaldırıldı" : "eklendi") + (xB ? $" (y = {cc.ToString("0.##", Tr)} m hattı)" : $" (x = {cc.ToString("0.##", Tr)} m hattı)");
            Tetikle();
        }

        private void YuzeyEgimUygula(bool genele)
        {
            if (_seciliYuzey.Count == 0) { _yuzeyBilgi.Text = "Önce çatı planında bir yüzeye tıklayın."; return; }
            double v = 0;
            if (!genele && (!double.TryParse(_yuzeyEgimKutu.Text.Trim().Replace('.', ','), NumberStyles.Float, Tr, out v) || v < 1 || v > 100))
            { _yuzeyBilgi.Text = "Yüzey eğimi %1 – %100 arasında olmalı."; return; }
            foreach (var d in _seciliYuzey)
            {
                _yuzeyEgim.RemoveAll(y => AyniYuzey(d, y.Eksen, y.C, y.Isaret));
                bool bant = _h != null && _h.Geo.BantVar && _h.Geo.Yuzey.BantDuzlemi(d);
                if (!genele && Math.Abs(v - VarsayilanEgim(d)) > 1e-6) _yuzeyEgim.Add(new YuzeyEgim { Eksen = d.Eksen.ToString(), C = d.C, Isaret = d.Isaret, Egim = Math.Round(v, 2), Bant = bant });
            }
            YuzeyBilgiYaz();
            Tetikle();
        }

        /// <summary>Çatı planı önizlemesinde farklı eğimli (yeşil) ve seçili (turuncu) yüzeyleri boyar.</summary>
        private void YuzeyBoya(Graphics gr, Cizim c)
        {
            if (_h == null || (_seciliYuzey.Count == 0 && _yuzeyEgim.Count == 0)) return;
            var don = CizimGdi.Donusum(_onizAlan, c, Sinir(GorunumAnahtari()));
            if (don == null) return;
            var geo = _h.Geo; var yz = geo.Yuzey;
            double adim = Math.Max(Math.Max(geo.X1 - geo.X0, geo.Y1 - geo.Y0) / 160, 0.04);
            using var secB = new SolidBrush(Color.FromArgb(150, 255, 170, 60));
            using var farkB = new SolidBrush(Color.FromArgb(120, 120, 205, 110));
            PointF P(double x, double y) => don.Value.Ileri(c.Ox + c.S * x, c.Oy + c.S * y);
            for (double x = geo.X0 + adim / 2; x < geo.X1; x += adim)
                for (double y = geo.Y0 + adim / 2; y < geo.Y1; y += adim)
                {
                    if (!yz.Icinde(x, y) || (yz.OlukIcinde(x, y) && !(geo.BantVar && yz.Bantta(x, y)))) continue;
                    var d = yz.Uzaklik(x, y).Duzlem;
                    bool sec = _seciliYuzey.Any(q => AyniYuzey(q, d.Eksen.ToString(), d.C, d.Isaret));
                    if (!sec && Kayit(d) == null) continue;
                    var a = P(x - adim / 2, y + adim / 2); var b = P(x + adim / 2, y - adim / 2);
                    gr.FillRectangle(sec ? secB : farkB, a.X, a.Y, b.X - a.X + 0.6f, b.Y - a.Y + 0.6f);
                }
        }

        // ------------------------------------------------------------------ DWG
        private void DwgSec()
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = "Mimari DWG seç" };
            try { if (File.Exists(_dwg.Text)) d.InitialDirectory = Path.GetDirectoryName(_dwg.Text); } catch { }
            if (d.ShowDialog(this) == DialogResult.OK) { _dwg.Text = d.FileName; _ = DwgYukle(d.FileName); }
        }

        public async Task DwgYukle(string yol, string blokAdi = null)
        {
            yol = (yol ?? "").Trim().Trim('"');
            if (!File.Exists(yol)) { MessageBox.Show(this, "DWG dosyası bulunamadı.", Text); return; }
            _dwg.Text = yol;
            _durum.Text = "DWG okunuyor...";
            UseWaitCursor = true;
            try
            {
                _bilgi = await Task.Run(() => DwgBilgi.Oku(yol));
                _katmanli = await Task.Run(() => { try { return KatmanliCati.Bul(_bilgi); } catch { return null; } });
                _katmanliBaslik = _katmanli != null ? new Yazi(KatmanliCati.Baslik, 0, 0, 0, "") : null;
            }
            catch (Exception ex) { UseWaitCursor = false; _durum.Text = "DWG okunamadı: " + ex.Message; return; }
            UseWaitCursor = false;
            _yukleniyor = true;
            _blok.Items.Clear();
            foreach (var bk in _bilgi.Bloklar) _blok.Items.Add(bk);
            _blok.Enabled = _bilgi.Bloklar.Count > 1;
            _yukleniyor = false;
            var secilen = _bilgi.Bloklar.FirstOrDefault(b => blokAdi != null && string.Equals(b.Ad, blokAdi, StringComparison.OrdinalIgnoreCase)) ?? _bilgi.Bloklar[0];
            if (_bilgi.Bloklar.Count > 1 && !_otomatik && blokAdi == null)
            {
                secilen = BlokSor(_bilgi.Bloklar, Path.GetFileName(yol));
                if (secilen == null) { _durum.Text = "Blok seçilmedi."; return; }
            }
            _yukleniyor = true;
            _blok.SelectedItem = secilen;
            _yukleniyor = false;
            BlokUygula(secilen);
        }

        internal bool _otomatik;

        private DwgBilgi.Blok BlokSor(List<DwgBilgi.Blok> bloklar, string dosya)
        {
            using var f = new Form { Text = "Blok seçimi", StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, ClientSize = new Size(440, 300), Font = Font, Icon = Icon };
            var l = new Label { Text = $"\"{dosya}\" çiziminde {bloklar.Count} ayrı kapak (blok) bulundu.\nHangi bloğun çelik çatısı hesaplanacak?", Dock = DockStyle.Top, Height = 52, Padding = new Padding(10, 10, 10, 0) };
            var lb = new ListBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 11f, FontStyle.Bold), IntegralHeight = false };
            foreach (var b in bloklar) lb.Items.Add(b);
            var onceki = bloklar.FindIndex(b => string.Equals(b.Ad, _g.Blok, StringComparison.OrdinalIgnoreCase));
            lb.SelectedIndex = onceki >= 0 ? onceki : 0;
            var tamam = new Button { Text = "Seç", DialogResult = DialogResult.OK, Dock = DockStyle.Right, Width = 110 };
            var iptal = new Button { Text = "Vazgeç", DialogResult = DialogResult.Cancel, Dock = DockStyle.Right, Width = 110 };
            var alt = new Panel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(8) };
            alt.Controls.Add(tamam); alt.Controls.Add(iptal);
            var orta = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 4, 10, 4) };
            orta.Controls.Add(lb);
            f.Controls.Add(orta); f.Controls.Add(alt); f.Controls.Add(l);
            f.AcceptButton = tamam; f.CancelButton = iptal;
            lb.DoubleClick += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
            return f.ShowDialog(this) == DialogResult.OK ? lb.SelectedItem as DwgBilgi.Blok : null;
        }

        /// <summary>Boş proje girdisi; önceki girdiden yalnız hazırlayan firma ve mühendis alınır.</summary>
        private static CatiGirdi YeniGirdi(CatiGirdi onceki) => new()
        {
            Hazirlayan = string.IsNullOrWhiteSpace(onceki?.Hazirlayan) ? new CatiGirdi().Hazirlayan : onceki.Hazirlayan,
            HazirlayanMuhendis = string.IsNullOrWhiteSpace(onceki?.HazirlayanMuhendis) ? new CatiGirdi().HazirlayanMuhendis : onceki.HazirlayanMuhendis,
        };

        private void BlokUygula(DwgBilgi.Blok blok)
        {
            if (_bilgi == null || blok == null) return;
            var b = _bilgi;
            var yol = _dwg.Text.Trim().Trim('"');
            b.BlokSec(blok);
            _rakimDwg = b.SifirKotu != null;
            foreach (var ad in _dwgAlanlari) _alanlar[ad].BackColor = SystemColors.Window;
            var kayitli = _acilanGirdi ?? CatiDepo.ProjeOku(yol, blok.Ad); _acilanGirdi = null;
            if (kayitli != null) { _g = kayitli; Doldur(_g); }
            // yeni proje: önceki projenin girdileri (baca, çapraz, yüzey eğimleri, kotlar, kesitler …) taşınmaz
            else { _g = YeniGirdi(Topla(out _)); _g.DwgYolu = yol; Doldur(_g); }
            string Kp(string a) => b.Kapak.TryGetValue(a, out var v) ? v : null;
            if (kayitli == null)
            {
                foreach (var ad in new[] { nameof(CatiGirdi.Mahalle), nameof(CatiGirdi.Pafta), nameof(CatiGirdi.Ada), nameof(CatiGirdi.Parsel), nameof(CatiGirdi.Blok), nameof(CatiGirdi.YapiCinsi), nameof(CatiGirdi.KatAdedi), nameof(CatiGirdi.KullanimAmaci), nameof(CatiGirdi.Ilce), nameof(CatiGirdi.YapiSahibi) })
                    _alanlar[ad].Text = "";
                Yaz(nameof(CatiGirdi.Il), b.Il);
                Yaz(nameof(CatiGirdi.Mahalle), Kp("MAHALLE"));
                Yaz(nameof(CatiGirdi.Pafta), Kp("PAFTA"));
                Yaz(nameof(CatiGirdi.Ada), Kp("ADA"));
                Yaz(nameof(CatiGirdi.Parsel), Kp("PARSEL"));
                Yaz(nameof(CatiGirdi.Blok), string.IsNullOrWhiteSpace(Kp("BLOK")) ? blok.Ad : Kp("BLOK"));
                Yaz(nameof(CatiGirdi.YapiCinsi), Kp("CİNSİ"));
                Yaz(nameof(CatiGirdi.KatAdedi), Kp("KAT ADEDİ"));
                Yaz(nameof(CatiGirdi.KullanimAmaci), Kp("KULLANIM AMACI"));
                Yaz(nameof(CatiGirdi.YapiSahibi), Kp("YAPI SAHİBİ") ?? Path.GetFileNameWithoutExtension(yol));
                Yaz(nameof(CatiGirdi.Ilce), b.Ilce);
                if (b.SifirKotu != null) Yaz(nameof(CatiGirdi.Rakim), Math.Round(b.SifirKotu.Value).ToString(Tr));
                BolgeGuncelle();
            }
            _yukleniyor = true;
            _planListesi.Clear();
            if (_katmanliBaslik != null) _planListesi.Add(_katmanliBaslik);
            _planListesi.AddRange(blok.Planlar.Count > 0 ? blok.Planlar : b.PlanBasliklari);
            _planBaslik.Items.Clear();
            foreach (var y in _planListesi) _planBaslik.Items.Add(y.Metin);
            var vars = _katmanliBaslik ?? b.VarsayilanCatiBasligi(_planListesi);
            _plan = null; _mim = null;
            int idx = vars != null ? _planListesi.IndexOf(vars) : -1;
            if (kayitli != null && _planBaslik.Items.Contains(kayitli.CatiPlaniBasligi)) idx = _planBaslik.Items.IndexOf(kayitli.CatiPlaniBasligi);
            if (idx >= 0) _planBaslik.SelectedIndex = idx;
            _yukleniyor = false;
            // saçak çokgeni, eğim ve kotlar her okumada mimariden yenilenir; yalnız kullanıcı çokgeni elle düzelttiyse kayıtlı hali korunur
            // rakım her okumada DWG'deki ±0,00 mutlak kotundan (kayıtlı projede de; bulunamazsa girilen değer kalır)
            if (kayitli != null && b.SifirKotu != null) Yaz(nameof(CatiGirdi.Rakim), Math.Round(b.SifirKotu.Value).ToString(Tr));
            PlaniYenile(kayitli == null || !kayitli.CokgenElle);

            var eksik = new List<string>();
            if (_plan == null) eksik.Add("çatı planı bulunamadı (boyutları elle girin)");
            _rakimDwg = b.SifirKotu != null;
            if (b.SifirKotu == null)
            {
                var rt = RakimDeposu.Rakim(_alanlar[nameof(CatiGirdi.Il)].Text, _alanlar[nameof(CatiGirdi.Ilce)].Text);
                if (rt != null && (kayitli == null || Math.Abs(kayitli.Rakim - new CatiGirdi().Rakim) < 0.5)) { Yaz(nameof(CatiGirdi.Rakim), rt.Value.ToString("0", Tr)); eksik.Add($"rakım DWG'de yok → ilçe tablosundan {rt:0} m"); }
                else if (rt == null) eksik.Add("rakım (DWG'de ±0,00 mutlak kotu yok, ilçe tablosunda da yok; elle girin — rapor oluşturulunca ilçe için hatırlanır)");
            }
            if (string.IsNullOrWhiteSpace(_alanlar[nameof(CatiGirdi.Ilce)].Text)) eksik.Add("ilçe");
            _durum.Text = $"{blok.Gorunen} okundu. " + (kayitli != null ? "Kayıtlı girdiler yüklendi. " : "") +
                          (eksik.Count > 0 ? "Eksik: " + string.Join(", ", eksik) + ". " : "") + _catiNotu + " " + _egimNotu + " " + _kotNotu + " " + _aksNotu + " " + string.Join(" ", b.Notlar);
            Hesapla();
        }

        private string _egimNotu = "", _catiNotu = "", _kotNotu = "", _aksNotu = "";
        private bool _cokgenYaziliyor, _cokgenElle;

        private void CokgenSatiri(TableLayoutPanel t)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, 74));
            t.Controls.Add(new Label { Text = "Saçak çokgeni (m)\nx,y; x,y; …  her satır\nbir çokgen (avlu ayrı)", Dock = DockStyle.Fill, ForeColor = Color.DimGray, Font = new Font("Segoe UI", 8f) }, 0, r);
            t.Controls.Add(_cokgen, 1, r);
            _cokgen.TextChanged += (s, e) => { if (!_cokgenYaziliyor && !_yukleniyor) _cokgenElle = true; Tetikle(); };
        }

        /// <summary>Seçilen çatı planını okur; yeniyse plan boyutlarını, eğimi ve bina yüksekliğini forma yazar.</summary>
        private void PlaniYenile(bool degerleriYaz)
        {
            if (_yukleniyor || _bilgi == null || _planBaslik.SelectedIndex < 0 || _planBaslik.SelectedIndex >= _planListesi.Count) return;
            bool katmanli = _katmanli != null && ReferenceEquals(_planListesi[_planBaslik.SelectedIndex], _katmanliBaslik);
            if (katmanli) _plan = _katmanli.Plan;
            else try { _plan = _bilgi.PlanCiz(_planListesi[_planBaslik.SelectedIndex], 2.095, 1.039); } catch { _plan = null; }
            var g = Topla(out _);
            var gy = degerleriYaz ? g : g.Kopya();
            double? katEgim = katmanli ? _katmanli.Egim(out _) : null;
            try { _mim = _plan != null ? MimariYerlesim.Uygula(gy, _plan, katmanli ? MimariCati.Katmanli(_katmanli, katEgim ?? g.EgimYuzde) : null) : null; } catch { _mim = null; }
            // mimari akslar (kat planından çatıya taşınır; dilatasyonu "aks 11-12" ile vermek için)
            try { _g.MimariAkslar = _plan != null ? MimariAksOku.Bul(_bilgi, _plan, _planListesi[_planBaslik.SelectedIndex].Metin, out _aksNotu) : new(); }
            catch (Exception ex) { _g.MimariAkslar = new(); _aksNotu = "Mimari akslar okunamadı: " + ex.Message; }
            if (!degerleriYaz) { Tetikle(); return; }
            if (_plan != null && _mim != null)
            {
                _g.PlanOrjinX = g.PlanOrjinX; _g.PlanOrjinY = g.PlanOrjinY; _g.Dosemeler = g.Dosemeler; _g.Parapetler = g.Parapetler; _g.ParapetKotlari = g.ParapetKotlari; _g.Oluklar = g.Oluklar; _g.Inisler = g.Inisler;
                ((ComboBox)_alanlar[nameof(CatiGirdi.Tip)]).SelectedIndex = (int)g.Tip;
                _cokgenYaziliyor = true; _cokgen.Text = MimariYerlesim.CokgenMetni(g.Cokgenler, g.IcSacaklar); _cokgenYaziliyor = false; _cokgenElle = false;
                _cokgen.BackColor = g.Cokgenler.Count > 0 ? DwgRenk : SystemColors.Window;
                _catiNotu = g.Cokgenler.Count > 0
                    ? $"Mimariden {g.Cokgenler.Count} saçak çokgeni okundu; mimarideki kırım/dere çizgileriyle uyum %{_mim.Uyum * 100:0}. " + string.Join(" ", _mim.Notlar)
                    : string.Join(" ", _mim.Notlar);
                Yaz(nameof(CatiGirdi.PlanX), g.PlanX.ToString("0.##", Tr));
                Yaz(nameof(CatiGirdi.PlanY), g.PlanY.ToString("0.##", Tr));
                ((ComboBox)_alanlar[nameof(CatiGirdi.EgimYDogrultusunda)]).SelectedIndex = g.EgimYDogrultusunda ? 1 : 0;
                string kaynak = null;
                var e = katmanli ? _katmanli.Egim(out kaynak) : MimariYerlesim.Egim(_bilgi, _plan, out kaynak);
                if (e != null) { Yaz(nameof(CatiGirdi.EgimYuzde), e.Value.ToString("0.#", Tr)); _egimNotu = $"Eğim %{e:0.#}: {kaynak}."; }
                else _egimNotu = "Çatı planında eğim bulunamadı; eğimi girin.";
                if (katmanli)
                {
                    _yuzeyEgim = _mim.YuzeyEgimleri.Select(y => new YuzeyEgim { Eksen = y.Eksen, C = y.C, Isaret = y.Isaret, Egim = y.Egim }).ToList();
                    if (_yuzeyEgim.Count > 0) _egimNotu += $" {_yuzeyEgim.Count} yüzeyde farklı eğim: " + string.Join(", ", _yuzeyEgim.Select(y => $"%{y.Egim:0.#}")) + ".";
                }
                var gk = Topla(out _);
                _kotNotu = katmanli ? MimariYerlesim.KotlariUygula(gk, _katmanli) : MimariYerlesim.KotlariUygula(gk, _bilgi);
                Yaz(nameof(CatiGirdi.ParapetKotu), (katmanli ? gk.ParapetKotu : 0).ToString("0.00", Tr));
                if (_kotNotu.Contains("alındı"))
                {
                    _g.KolonMinBoy = gk.KolonMinBoy;
                    Yaz(nameof(CatiGirdi.MahyaKotu), gk.MahyaKotu.ToString("0.00", Tr));
                    Yaz(nameof(CatiGirdi.BinaYuksekligi), gk.BinaYuksekligi.ToString("0.00", Tr));
                    if (_kotNotu.Contains("Parapet bandı")) { _g.BantEgimYuzde = gk.BantEgimYuzde; _g.BantBaslangic = gk.BantBaslangic; }
                }
            }
            var hb = _bilgi.BinaYuksekligi(_plan, out var hk);
            if (hb != null && !_kotNotu.Contains("alındı")) Yaz(nameof(CatiGirdi.BinaYuksekligi), hb.Value.ToString("0.00", Tr));
            DelikleriBul(false);   // bacalar / çatıyı kesen hacimler (mimariden yeniden; elle eklenenler korunur)
            Tetikle();
        }

        // ------------------------------------------------------------------ öneri ve çıktı
        private void Oner(bool minimum = false)
        {
            var g = Topla(out var hata);
            if (hata != null) { MessageBox.Show(this, hata, Text); return; }
            UseWaitCursor = true; Cursor.Current = Cursors.WaitCursor;
            CatiGirdi y; List<string> degisen;
            try { y = CatiHesap.Oner(g, out degisen, minimum); } finally { UseWaitCursor = false; Cursor.Current = Cursors.Default; }
            if (degisen.Count == 0)
            {
                var h = new CatiHesap(g);
                MessageBox.Show(this, h.HepsiYeterli ? (minimum ? "Seçili kesitler zaten yeterli en hafif kesitler; değişiklik gerekmiyor." : "Tüm elemanlar seçtiğiniz kesitlerle yeterli; değişiklik gerekmiyor.") : "Katalogdaki kesitlerle çözüm bulunamadı; aralıkları küçültün.", Text);
                return;
            }
            var eski = g;
            foreach (var (ad, c) in _alanlar)
            {
                var p = typeof(CatiGirdi).GetProperty(ad);
                if (Equals(p.GetValue(eski), p.GetValue(y))) continue;
                var v = p.GetValue(y);
                if (c is ComboBox cb && cb.DropDownStyle == ComboBoxStyle.DropDown) cb.Text = Convert.ToString(v, Tr);
                else c.Text = v is double dd ? dd.ToString("0.###", Tr) : Convert.ToString(v, Tr);
                c.BackColor = OneriRenk;
            }
            MessageBox.Show(this, (minimum ? "Katalogdaki yeterli en hafif kesitler uygulandı (turuncu):\n\n• " : "Yetersiz elemanlar için katalogdaki en hafif yeterli seçenekler uygulandı (turuncu):\n\n• ") + string.Join("\n• ", degisen), Text);
        }

        private void Olustur()
        {
            var g = Topla(out var hata);
            if (hata != null) { MessageBox.Show(this, hata, Text); return; }
            CatiHesap h;
            try { h = new CatiHesap(g); } catch (Exception ex) { MessageBox.Show(this, ex.Message, Text); return; }
            if (!h.HepsiYeterli)
            {
                if (MessageBox.Show(this, "Yetersiz eleman var:\n• " + string.Join("\n• ", h.Tumu.Where(e => !e.Yeterli).Select(e => $"{e.Ad}: {e.Belirleyici?.Ad} (%{e.Oran * 100:0})")) +
                    "\n\nYeterli en hafif kesitler önerilsin mi? (Yetersiz elemanlı rapor üretilmez.)", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) Oner();
                return;
            }
            string klasor = File.Exists(g.DwgYolu) ? Path.GetDirectoryName(g.DwgYolu) : Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string ek = string.IsNullOrWhiteSpace(g.Blok) ? "" : "_" + DwgBilgi.Etiketle(g.Blok).Replace(' ', '_').Replace(".", "");
            using var d = new SaveFileDialog { Filter = "PDF rapor|*.pdf", InitialDirectory = klasor, FileName = "CELIK_CATI_HESAP_RAPORU" + ek + ".pdf", Title = "Raporu kaydet (çizim aynı adla .dwg olarak yazılır)" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string dwg = Path.Combine(Path.GetDirectoryName(d.FileName), "CELIK_CATI_PLANI" + ek + ".dwg");
            try
            {
                UseWaitCursor = true;
                var pafta = CizimUretici.Uret(h, _mim);
                DwgYazici.Yaz(pafta, dwg);
                CatiRapor.Uret(g, _mim, d.FileName, dwg);
                UseWaitCursor = false;
                _g = g;
                CatiDepo.SonGirdiyiYaz(g);
                CatiDepo.ProjeYaz(g);
                BolgeDeposu.Ogren(g.Il, g.Ilce, g.Mahalle, g.KarBolgesi);
                if (!_rakimDwg && Math.Abs(g.Rakim - new CatiGirdi().Rakim) > 0.5) RakimDeposu.Ogren(g.Il, g.Ilce, g.Rakim);
                _durum.Text = $"Oluşturuldu: {Path.GetFileName(d.FileName)} ve {Path.GetFileName(dwg)}";
                Process.Start(new ProcessStartInfo(d.FileName) { UseShellExecute = true });
            }
            catch (IOException ex) { UseWaitCursor = false; MessageBox.Show(this, "Dosya yazılamadı (PDF veya DWG açık olabilir):\n" + ex.Message, Text); }
            catch (Exception ex) { UseWaitCursor = false; MessageBox.Show(this, "Oluşturulamadı:\n" + ex, Text); }
        }
    }
}
