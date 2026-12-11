using System.Globalization;
using System.Text.Json;
using CelikCati;

namespace CelikPlatform
{
    /// <summary>Çelik platform: altlık DWG (plan sınırları + kesit) + form girdileri → anlık hesap, önizleme, PDF rapor ve DWG pafta.</summary>
    public sealed class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly Dictionary<string, Control> _alan = new();
        private readonly TableLayoutPanel _girdi = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(6) };
        private readonly TabControl _sekme = new() { Dock = DockStyle.Fill };
        private readonly ListView _sonuc = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        private readonly TextBox _durum = new() { Dock = DockStyle.Bottom, Height = 118, Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control, Font = new Font("Segoe UI", 9.5f) };
        private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 450 };
        private readonly CheckedListBox _kaplama = new() { CheckOnClick = true, IntegralHeight = false, Height = 250, BorderStyle = BorderStyle.FixedSingle };
        private readonly Dictionary<string, Label> _bilgi = new();
        private Altlik _altlik; private PlatformHesap _hesap; private PlatformPafta _pafta;
        private bool _yukleniyor; private int _sira;
        internal bool Otomatik;
        private const string TaliOto = "Otomatik (levhaya göre)";
        // çapraz seçimi (plan önizlemesi)
        private Dictionary<string, CaprazTipi> _capraz = new();
        private System.Windows.Forms.Panel _planPanel; private Bitmap _planResim; private PlatformPafta _planResimPafta; private Size _planResimBoy;
        private CelikPlatform.Panel _uzerinde;
        private readonly RadioButton _rX = new() { Text = "X çapraz", AutoSize = true, Checked = true }, _rT1 = new() { Text = "Tek çapraz  ⟋", AutoSize = true }, _rT2 = new() { Text = "Tek çapraz  ⟍", AutoSize = true }, _rSil = new() { Text = "Çaprazı kaldır", AutoSize = true };
        private readonly Label _caprazBilgi = new() { AutoSize = true, ForeColor = Color.FromArgb(95, 100, 110), Margin = new Padding(12, 7, 0, 0) };

        private static string AyarYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CelikPlatform", "son.json");

        public AnaForm()
        {
            Text = "Çelik Platform — Statik Hesap ve Çizim";
            Width = 1560; Height = 960; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9f);
            try { using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("CelikPlatform.Simge"); if (s != null) Icon = new Icon(s); } catch { }

            var ust = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(6, 6, 6, 0) };
            Button B(string m, EventHandler e, bool vurgu = false)
            {
                var b = new Button { Text = m, AutoSize = true, Height = 30, Padding = new Padding(8, 0, 8, 0), FlatStyle = FlatStyle.System };
                if (vurgu) b.Font = new Font(Font, FontStyle.Bold);
                b.Click += e; ust.Controls.Add(b); return b;
            }
            B("Altlık DWG Aç…", (s, e) => DwgSec(), true);
            B("Yeniden Oku", async (s, e) => { if (!string.IsNullOrEmpty(Deger("DwgYolu"))) await DwgYukle(Deger("DwgYolu")); });
            B("Yeterli Kesitleri Öner", (s, e) => Oner());
            B("Yetersizleri Çöz", (s, e) => Oner(true));
            B("Hesap Raporu (PDF)…", (s, e) => RaporYaz(), true);
            B("Çizim (DWG)…", (s, e) => DwgYaz(), true);
            B("Girdiyi Kaydet…", (s, e) => GirdiKaydet());
            B("Girdi Aç…", (s, e) => GirdiAc());

            var sol = new System.Windows.Forms.Panel { Dock = DockStyle.Left, Width = 420, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };
            _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 200)); _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sol.Controls.Add(_girdi);
            GirdileriKur();

            foreach (var (ad, baslik) in new[] { ("plan", "Plan"), ("ankraj", "Kolon ayağı planı ve çapraz seçimi"), ("boyuna", "Boyuna görünüşler"), ("enine", "Enine görünüşler"), ("izometri", "Aksonometri"), ("detay", "Detaylar"), ("tablo", "Notlar ve metraj"), ("pafta", "Pafta") })
            {
                var sayfa = new TabPage(baslik) { BackColor = Color.White };
                var pn = new System.Windows.Forms.Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = ad };
                typeof(System.Windows.Forms.Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(pn, true);
                if (ad == "ankraj")
                {
                    _planPanel = pn; pn.Cursor = Cursors.Hand;
                    pn.Paint += (s, e) => PlanCiz(e.Graphics);
                    pn.MouseMove += (s, e) => { var g = GozBul(e.Location); if (g != _uzerinde) { _uzerinde = g; GozBilgi(); pn.Invalidate(); } };
                    pn.MouseLeave += (s, e) => { if (_uzerinde != null) { _uzerinde = null; GozBilgi(); pn.Invalidate(); } };
                    pn.MouseClick += (s, e) => PlanTikla(e.Location, e.Button);
                    pn.Resize += (s, e) => pn.Invalidate();
                    var arac = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 62, Padding = new Padding(8, 4, 8, 0), BackColor = Color.FromArgb(246, 248, 251), WrapContents = true };
                    arac.Controls.Add(new Label { Text = "Tıklanan göze:", AutoSize = true, Margin = new Padding(0, 7, 6, 0), Font = new Font(Font, FontStyle.Bold) });
                    foreach (var r in new[] { _rX, _rT1, _rT2, _rSil }) { r.Margin = new Padding(0, 5, 10, 0); arac.Controls.Add(r); }
                    Button A(string m, EventHandler h) { var b = new Button { Text = m, AutoSize = true, Height = 26, FlatStyle = FlatStyle.System, Margin = new Padding(6, 2, 0, 0) }; b.Click += h; arac.Controls.Add(b); return b; }
                    A("Elle seçimleri sil (düzene dön)", (s, e) => { _capraz.Clear(); Degisti(true); });
                    A("Tüm çaprazları kaldır", (s, e) => { _capraz.Clear(); ((ComboBox)_alan["CaprazDuzeni"]).SelectedIndex = 2; Degisti(true); });
                    A("Otomatik düzen", (s, e) => { _capraz.Clear(); ((ComboBox)_alan["CaprazDuzeni"]).SelectedIndex = 0; Degisti(true); });
                    arac.SetFlowBreak(arac.Controls[^1], true);
                    _caprazBilgi.Margin = new Padding(0, 4, 0, 0);
                    _caprazBilgi.Text = "Planda iki kolon arasındaki göze tıklayın: seçili çapraz eklenir, aynı çapraz varsa kaldırılır (sağ tık: kaldır). Kırmızı: çaprazlı göz, mavi nokta: elle belirlenen göz.";
                    arac.Controls.Add(_caprazBilgi);
                    sayfa.Controls.Add(pn); sayfa.Controls.Add(arac);
                }
                else
                {
                    pn.Paint += (s, e) =>
                    {
                        if (_pafta == null) { BosCiz(e.Graphics, pn); return; }
                        var c = (string)pn.Tag == "pafta" ? _pafta.Tum : _pafta.Gorunusler[(string)pn.Tag];
                        CizimGdi.Ciz(e.Graphics, new RectangleF(30, 20, pn.Width - 60, pn.Height - 40), c);
                    };
                    pn.Resize += (s, e) => pn.Invalidate();
                    sayfa.Controls.Add(pn);
                }
                _sekme.TabPages.Add(sayfa);
            }
            _sonuc.Columns.Add("Kontrol grubu", 250); _sonuc.Columns.Add("Kesit / düzen", 230); _sonuc.Columns.Add("Belirleyici kontrol", 330); _sonuc.Columns.Add("Oran", 70, HorizontalAlignment.Right); _sonuc.Columns.Add("Durum", 90);
            var alt = new System.Windows.Forms.Panel { Dock = DockStyle.Bottom, Height = 300 };
            alt.Controls.Add(_sonuc); alt.Controls.Add(_durum);
            var orta = new System.Windows.Forms.Panel { Dock = DockStyle.Fill };
            orta.Controls.Add(_sekme); orta.Controls.Add(new Splitter { Dock = DockStyle.Bottom, Height = 5 }); orta.Controls.Add(alt);
            Controls.Add(orta); Controls.Add(sol); Controls.Add(ust);

            _zaman.Tick += async (s, e) => { _zaman.Stop(); await Hesapla(); };
            Shown += async (s, e) =>
            {
                if (Otomatik) return;
                try { if (File.Exists(AyarYolu)) { var g = JsonSerializer.Deserialize<PlatformGirdi>(File.ReadAllText(AyarYolu)); FormaYaz(g); if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu); } } catch { }
            };
            FormClosing += (s, e) => { if (Otomatik) return; try { Directory.CreateDirectory(Path.GetDirectoryName(AyarYolu)); File.WriteAllText(AyarYolu, JsonSerializer.Serialize(Oku(), new JsonSerializerOptions { WriteIndented = true })); } catch { } };
        }

        private void BosCiz(Graphics g, Control pn) => TextRenderer.DrawText(g, "Altlık DWG seçin (Altlık DWG Aç…).", Font, pn.ClientRectangle, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

        // ------------------------------------------------------------------ girdi alanları
        private void Baslik(string m)
        {
            var l = new Label { Text = m, AutoSize = false, Height = 26, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(38, 99, 184), TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(0, 8, 0, 2) };
            _girdi.Controls.Add(l); _girdi.SetColumnSpan(l, 2);
        }

        private void Satir(string etiket, string ad, Control c)
        {
            _girdi.Controls.Add(new Label { Text = etiket, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Height = 25 });
            c.Dock = DockStyle.Fill; c.Margin = new Padding(0, 1, 0, 1);
            _girdi.Controls.Add(c); _alan[ad] = c;
            switch (c)
            {
                case TextBox t: t.TextChanged += (s, e) => Degisti(); break;
                case ComboBox cb: cb.SelectedIndexChanged += (s, e) => Degisti(); cb.TextChanged += (s, e) => Degisti(); break;
                case CheckBox ch: ch.CheckedChanged += (s, e) => Degisti(); break;
            }
        }

        /// <summary>Değiştirilemeyen bilgi satırı (iki sütun boyunca, gri).</summary>
        private void Bilgi(string ad, string metin)
        {
            var l = new Label { Text = metin, AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Color.FromArgb(95, 100, 110), Font = new Font("Segoe UI", 8.25f, FontStyle.Italic), Margin = new Padding(2, 2, 0, 6) };
            _girdi.Controls.Add(l); _girdi.SetColumnSpan(l, 2); _bilgi[ad] = l;
        }

        private void Metin(string etiket, string ad) => Satir(etiket, ad, new TextBox());
        private void Sec(string etiket, string ad, IEnumerable<string> liste, bool yazilabilir = false)
        {
            var cb = new ComboBox { DropDownStyle = yazilabilir ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList, DropDownHeight = 420 };
            cb.Items.AddRange(liste.Cast<object>().ToArray());
            Satir(etiket, ad, cb);
        }
        private void Onay(string etiket, string ad) => Satir(etiket, ad, new CheckBox());

        private void GirdileriKur()
        {
            var kare = Kesit.Kutular.Where(k => k.H == k.B && k.H >= 40 && k.H <= 150 && k.Tw >= 2 && k.Tw <= 6).Select(k => k.Ad).ToList();
            var kiris = Kesit.Kutular.Where(k => k.H >= 40 && k.H <= 160 && k.B >= 30 && k.Tw >= 2 && k.Tw <= 6).Select(k => k.Ad).ToList();
            Baslik("ALTLIK VE KOTLAR");
            Metin("Altlık DWG", "DwgYolu"); ((TextBox)_alan["DwgYolu"]).ReadOnly = true;
            Bilgi("altlik", "Altlıkta MERDIVEN (BEYKENT) ya da PLATFORM katmanında: plan sınırları kapalı, kesit açık çoklu çizgi (planın altında, aynı x hizasında). DOSEME katmanı kesitte mevcut döşeme, KOT katmanları kot işaretidir.");
            Metin("Platform adı", "PlatformAdi");
            Onay("Kotu çizimdeki kot işaretinden al", "KotCizimden");
            Metin("En alçak zemin kotu (m)", "ZeminKotu");
            Bilgi("kot", "");
            Baslik("YERLEŞİM");
            Metin("Enine en büyük kolon aralığı (m)", "MaxEnineAralik");
            Metin("Boyuna en büyük kolon aralığı (m)", "MaxBoyunaAralik");
            Bilgi("aralik", "Program açıklıkları bu değerleri aşmayacak eşit aralıklara böler. Her rıht hizasında bir kolon aksı bulunur; boyuna değer kademe derinliği büyükse (sahne, sahanlık) ara aks ekler.");
            Sec("Tali kiriş aralığı (cm)", "TaliAralik", new[] { TaliOto, "20", "25", "30", "40", "50", "60", "80" }, true);
            Metin("Kapama payı (mm)", "KenarPayi");
            Onay("Kot değişiminde alt kiriş kolon aksında", "RihtKirisiAksta");
            Bilgi("riht", "Kot değişen her aksta çift kiriş vardır: üst kademenin ön kirişi kolon başında, alt kademenin arka kirişi alt kotta. Varsayılan: alt kiriş kolon yüzünün önündedir (kaplama kenarı tam oturur). İşaretlenirse alt kiriş de kolon aksına alınır (kolondan kolona); rıht kiriş yüksekliğinden alçaksa yine öne alınır.");
            Bilgi("kenar", "Çelik, plan sınırının ve kesit çizgisinin dışına çıkmaz: kenar aksları taban levhası + bu pay kadar içeridedir; çelik üstü kaplama kalınlığı kadar aşağıdadır.");
            Baslik("KESİTLER");
            Sec("Kolon", "KolonProfil", kare.Where(a => Kesit.Bul(a).H >= 60), true);
            Sec("Ana kiriş (kolondan kolona)", "AnaProfil", kiris, true);
            Sec("Tali kiriş (ana kirişler arası)", "TaliProfil", kiris, true);
            Sec("Çapraz", "CaprazProfil", kare, true);
            Bilgi("elle", "Listede olmayan kutu kesit yazılabilir: yükseklik x genişlik x et, ör. 100x60x4 (mm).");
            Sec("Çelik", "Celik", Celik.Liste.Select(c => c.Ad));
            Sec("Mevcut döşeme betonu", "Beton", new[] { "C16", "C20", "C25", "C30", "C35", "C40" });
            Baslik("DÖŞEME KAPLAMASI (ÇOKLU SEÇİM)");
            foreach (var k in Kaplamalar.Liste) _kaplama.Items.Add($"{k.Ad}   ({k.Yuk.ToString("0.00", Tr)} kN/m²){(k.Tasiyici ? "  ▪ taşıyıcı" : "")}");
            _kaplama.Dock = DockStyle.Fill; _kaplama.Margin = new Padding(0, 1, 0, 1);
            _girdi.Controls.Add(_kaplama); _girdi.SetColumnSpan(_kaplama, 2);
            _kaplama.ItemCheck += (s, e) => { if (!_yukleniyor && IsHandleCreated) BeginInvoke(new Action(() => Degisti())); };
            Bilgi("kaplama", "");
            Metin("İlave kaplama yükü (kN/m²)", "IlaveKaplamaYuku");
            Metin("İlave kaplama kalınlığı (mm)", "IlaveKaplamaKalinligi");
            Baslik("YÜKLER (TS 498)");
            Sec("Kullanım amacı", "Kullanim", Kullanimlar.Liste.Select(k => k.Ad));
            Metin("Hareketli yük (kN/m²)", "HareketliYuk");
            Metin("Sahne / düz parça yükü (kN/m²; 0 = aynı)", "SahneHareketliYuk");
            Metin("İlave hareketli yük (kN/m²)", "IlaveHareketliYuk");
            Metin("İlave sabit yük (kN/m²)", "IlaveSabitYuk");
            Bilgi("ilave", "İlave sabit yük: sabit koltuk, tesisat, dekor. İlave hareketli yük: ekipman, depolama vb. (kullanım yüküne eklenir).");
            Metin("Çevre yükü – kapama / korkuluk (kN/m)", "CevreYuku");
            Metin("Yatay deprem katsayısı", "DepremKatsayisi");
            Metin("Kalabalık yatay yükü (% Q)", "KalabalikYatayYuzde");
            Bilgi("yatay", "Deprem: ağırlığın (G + 0,6Q) katı. Kalabalık salınımı: düşey hareketli yükün yüzdesi (tribün / toplanma yapılarında %5 kabul edilir). İkisi de iki doğrultuda uygulanır.");
            ((ComboBox)_alan["Kullanim"]).SelectedIndexChanged += (s, e) => KullanimUygula();
            Baslik("ÇAPRAZLAR");
            Sec("Çapraz düzeni", "CaprazDuzeni", new[] { "Otomatik (kenar akslar, aralıklı)", "Tüm uygun gözler", "Yok" });
            Metin("Otomatik düzende göz adımı", "CaprazAdimi");
            Metin("Çapraz için en küçük yükseklik (m)", "CaprazMinYukseklik");
            Metin("Çapraz uç payı (cm)", "CaprazUcPayi");
            Bilgi("ucpay", "Çapraz, kolona taban levhasından ve üst kirişten bu kadar içeride bağlanır (levhaya ve kirişe değmez).");
            Bilgi("capraz", "Çapraz yerleri \"Kolon ayağı planı ve çapraz seçimi\" sekmesinde gözlere tıklanarak belirlenir; seçimler bu düzenin üzerine uygulanır.");
            Baslik("KULLANILABİLİRLİK");
            Metin("Sehim sınırı L /", "SehimOrani");
            Metin("Düşey frekans alt sınırı (Hz)", "DuseyFrekansSiniri");
            Metin("Yatay frekans alt sınırı (Hz)", "YatayFrekansSiniri");
            Baslik("KOLON AYAĞI VE ANKRAJ");
            Onay("Kolon ayağı ankastre", "KolonAyagiAnkastre");
            Sec("Kimyasal ankraj harcı", "KimyasalHarc", KimyasalHarclar.Liste.Select(k => k.Ad));
            Bilgi("harc", "");
            Sec("Ankraj saplaması sınıfı", "AnkrajSinifi", new[] { "4.6", "5.6", "8.8", "10.9" });
            Metin("Döşeme kalınlığı (mm; 0 = çizimden)", "DosemeKalinligi");
            Onay("Levha ve ankrajı otomatik seç", "AnkrajOto");
            Metin("Levha eni (mm)", "LevhaB");
            Metin("Levha boyu (mm)", "LevhaL");
            Metin("Levha kalınlığı (mm)", "LevhaT");
            Sec("Ankraj çapı (mm)", "AnkrajCapi", new[] { "10", "12", "16", "20", "24" });
            Sec("Ankraj adedi", "AnkrajAdet", new[] { "4", "6" });
            Metin("Gömme derinliği hef (mm; 0 = otomatik)", "Hef");
            Bilgi("ankraj", "Gömme derinliğini program döşeme kalınlığına göre seçer (kalınlığın %70'i, en çok 250 mm). Köşe kaynağı boğaz kalınlığı her birleşimde a = 0,7·t_min alınır.");
            ((CheckBox)_alan["AnkrajOto"]).CheckedChanged += (s, e) => AnkrajAlanlari();
            ((ComboBox)_alan["KimyasalHarc"]).SelectedIndexChanged += (s, e) => HarcBilgi();
            Baslik("PROJE BİLGİLERİ");
            Metin("Proje adı", "ProjeAdi"); Metin("Yapı sahibi", "YapiSahibi"); Metin("İl", "Il"); Metin("İlçe", "Ilce"); Metin("Ada", "Ada"); Metin("Parsel", "Parsel"); Metin("Blok", "Blok");
            Metin("Hazırlayan", "Hazirlayan"); Metin("Mühendis", "HazirlayanMuhendis");
            FormaYaz(new PlatformGirdi());
        }

        private static readonly string[] AnkrajEk = { "LevhaB", "LevhaL", "LevhaT", "AnkrajCapi", "AnkrajAdet" };
        /// <summary>"Otomatik seç" işaretliyse levha / ankraj alanları kilitlenir ve programın seçtiği değerleri gösterir.</summary>
        private void AnkrajAlanlari()
        {
            bool oto = ((CheckBox)_alan["AnkrajOto"]).Checked;
            foreach (var ek in AnkrajEk) _alan[ek].Enabled = !oto;
            if (!oto || _hesap == null) return;
            var z = _hesap.Duzen;
            bool onceki = _yukleniyor; _yukleniyor = true;
            try
            {
                ((TextBox)_alan["LevhaB"]).Text = z.B.ToString("0", Tr); ((TextBox)_alan["LevhaL"]).Text = z.L.ToString("0", Tr); ((TextBox)_alan["LevhaT"]).Text = z.T.ToString("0", Tr);
                var c1 = (ComboBox)_alan["AnkrajCapi"]; c1.SelectedItem = c1.Items.Cast<string>().FirstOrDefault(x => x == z.D.ToString("0")) ?? c1.SelectedItem;
                var c2 = (ComboBox)_alan["AnkrajAdet"]; c2.SelectedItem = z.Adet.ToString();
            }
            finally { _yukleniyor = onceki; }
        }

        private void HarcBilgi()
        {
            if (!_bilgi.TryGetValue("harc", out var l)) return;
            var hr = KimyasalHarclar.Bul(((ComboBox)_alan["KimyasalHarc"]).Text);
            l.Text = $"Hesap aderans dayanımı τRk,cr = {hr.Tau.ToString("0.0", Tr)} MPa (çatlamış beton). Uygun ürünler: {hr.Urunler}. Seçim çizime ve rapora yazılır.";
        }

        /// <summary>Kullanım listeden seçildiyse hareketli yükü yazar ve kutuyu kilitler; "Elle giriş"te kutu serbesttir.</summary>
        private void KullanimUygula()
        {
            var t = (TextBox)_alan["HareketliYuk"]; var q = Kullanimlar.Yuk(((ComboBox)_alan["Kullanim"]).Text);
            t.ReadOnly = q != null;
            if (q != null) t.Text = q.Value.ToString("0.###", Tr);
        }

        private void KaplamaBilgi()
        {
            if (!_bilgi.TryGetValue("kaplama", out var l)) return;
            var sec = SeciliKaplamalar().Select(Kaplamalar.Bul).Where(k => k != null).ToList();
            string ek = _hesap != null ? $" Tali kiriş aralığı en çok {(_hesap.Levha.D["s"] / 10).ToString("0", Tr)} cm; levha oranı {_hesap.Levha.Oran.ToString("0.00", Tr)}." : "";
            l.Text = sec.Count == 0 ? "Katman seçilmedi." : $"Toplam {sec.Sum(k => k.Kalinlik).ToString("0", Tr)} mm, {sec.Sum(k => k.Yuk).ToString("0.00", Tr)} kN/m²." + (sec.Any(k => k.Tasiyici) ? "" : " Taşıyıcı levha (▪) seçilmedi!") + ek;
            l.ForeColor = sec.Any(k => k.Tasiyici) ? Color.FromArgb(95, 100, 110) : Color.FromArgb(190, 40, 40);
        }

        private List<string> SeciliKaplamalar() => Enumerable.Range(0, _kaplama.Items.Count).Where(i => _kaplama.GetItemChecked(i)).Select(i => Kaplamalar.Liste[i].Ad).ToList();

        private string Deger(string ad) => _alan[ad] switch { TextBox t => t.Text, ComboBox c => c.Text, _ => "" };

        private void FormaYaz(PlatformGirdi g)
        {
            _yukleniyor = true;
            try
            {
                _capraz = new Dictionary<string, CaprazTipi>(g.Caprazlar ?? new());
                foreach (var (ad, c) in _alan)
                {
                    var pr = typeof(PlatformGirdi).GetProperty(ad); var v = pr.GetValue(g);
                    string m = v switch { double d => d.ToString("0.###", Tr), bool => "", _ => v?.ToString() ?? "" };
                    switch (c)
                    {
                        case CheckBox ch: ch.Checked = (bool)v; break;
                        case ComboBox cb when ad == "CaprazDuzeni": cb.SelectedIndex = Math.Clamp((int)v, 0, cb.Items.Count - 1); break;
                        case ComboBox cb when ad == "TaliAralik": cb.Text = (double)v <= 0 ? TaliOto : m; break;
                        case ComboBox cb:
                            if (cb.DropDownStyle == ComboBoxStyle.DropDownList) cb.SelectedItem = cb.Items.Cast<string>().FirstOrDefault(x => x == m) ?? cb.Items[0]; else cb.Text = m;
                            break;
                        case TextBox t: t.Text = m; break;
                    }
                }
                for (int i = 0; i < _kaplama.Items.Count; i++) _kaplama.SetItemChecked(i, g.Kaplamalar != null && g.Kaplamalar.Contains(Kaplamalar.Liste[i].Ad));
                HarcBilgi(); AnkrajAlanlari(); KullanimUygula(); KaplamaBilgi();
            }
            finally { _yukleniyor = false; }
        }

        internal PlatformGirdi Oku()
        {
            var g = new PlatformGirdi();
            foreach (var (ad, c) in _alan)
            {
                var pr = typeof(PlatformGirdi).GetProperty(ad);
                object v;
                if (c is CheckBox ch) v = ch.Checked;
                else if (ad == "CaprazDuzeni") v = Math.Max(0, ((ComboBox)c).SelectedIndex);
                else
                {
                    string m = Deger(ad).Trim();
                    if (ad == "TaliAralik" && (m == TaliOto || m.StartsWith("Oto", StringComparison.OrdinalIgnoreCase) || m == "")) m = "0";
                    if (pr.PropertyType == typeof(double)) { if (!double.TryParse(m.Replace('.', ','), NumberStyles.Float, Tr, out var d)) continue; v = d; }
                    else if (pr.PropertyType == typeof(int)) { if (!int.TryParse(m, out var i)) continue; v = i; }
                    else v = m;
                }
                pr.SetValue(g, v);
            }
            g.Kaplamalar = SeciliKaplamalar();
            g.Caprazlar = new Dictionary<string, CaprazTipi>(_capraz);
            return g;
        }

        private void Degisti(bool hemen = false)
        {
            if (_yukleniyor) return;
            KaplamaBilgi();
            _zaman.Stop();
            if (hemen) _ = Hesapla(); else _zaman.Start();
        }

        // ------------------------------------------------------------------ plan önizlemesi ve çapraz seçimi
        private RectangleF PlanAlani => new(30, 20, _planPanel.Width - 60, _planPanel.Height - 40);

        private void PlanCiz(Graphics g)
        {
            if (_pafta == null) { BosCiz(g, _planPanel); return; }
            var c = _pafta.Gorunusler["ankraj"];
            // plan görüntüsü önbellekte (fare hareketinde yalnız vurgular yeniden çizilir)
            if (_planResim == null || _planResimPafta != _pafta || _planResimBoy != _planPanel.ClientSize)
            {
                _planResim?.Dispose();
                _planResim = new Bitmap(Math.Max(1, _planPanel.ClientSize.Width), Math.Max(1, _planPanel.ClientSize.Height));
                using var gb = Graphics.FromImage(_planResim);
                gb.Clear(Color.White);
                CizimGdi.Ciz(gb, PlanAlani, c);
                _planResimPafta = _pafta; _planResimBoy = _planPanel.ClientSize;
            }
            g.DrawImageUnscaled(_planResim, 0, 0);
            var d = CizimGdi.Donusum(PlanAlani, c); if (d == null) return;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var elle = new SolidBrush(Color.FromArgb(38, 99, 184));
            using var uygun = new Pen(Color.FromArgb(70, 226, 122, 36), 5f);
            using var vurgu = new Pen(Color.FromArgb(226, 122, 36), 5f);
            using var alcak = new Pen(Color.FromArgb(150, 150, 150), 4f) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
            foreach (var (p, x1, y1, x2, y2) in _pafta.PlanGozleri)
            {
                var a = d.Value.Ileri(x1, y1); var b = d.Value.Ileri(x2, y2);
                if (p == _uzerinde) g.DrawLine(p.Uygun ? vurgu : alcak, a, b);
                if (p.Elle) g.FillEllipse(elle, (a.X + b.X) / 2 - 4, (a.Y + b.Y) / 2 - 4, 8, 8);
            }
        }

        private CelikPlatform.Panel GozBul(Point fare)
        {
            if (_pafta == null) return null;
            var c = _pafta.Gorunusler["ankraj"]; var d = CizimGdi.Donusum(PlanAlani, c); if (d == null) return null;
            CelikPlatform.Panel en = null; double enUz = 9;
            foreach (var (p, x1, y1, x2, y2) in _pafta.PlanGozleri)
            {
                var a = d.Value.Ileri(x1, y1); var b = d.Value.Ileri(x2, y2);
                double dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy; if (l2 < 1) continue;
                double t = Math.Clamp(((fare.X - a.X) * dx + (fare.Y - a.Y) * dy) / l2, 0.12, 0.88);      // uçlar (kolonlar) komşu gözlerle karışmasın
                double uz = Math.Sqrt(Math.Pow(fare.X - (a.X + dx * t), 2) + Math.Pow(fare.Y - (a.Y + dy * t), 2));
                if (uz < enUz) { enUz = uz; en = p; }
            }
            return en;
        }

        private void GozBilgi()
        {
            var p = _uzerinde;
            if (p == null) { _caprazBilgi.Text = "Planda iki kolon arasındaki göze tıklayın: seçili çapraz eklenir, aynı çapraz varsa kaldırılır (sağ tık: kaldır). Kırmızı: çaprazlı göz, mavi nokta: elle belirlenen göz."; return; }
            var q = p.Anahtar.Split('|');
            string yer = p.Yon == 'X' ? $"{q[0]} parçası, {q[2]} aksı üzerinde {q[3].Replace("-", " – ")} arası (boyuna)" : $"{q[0]} parçası, {q[2]} aksı üzerinde {q[3].Replace("-", " – ")} arası (enine)";
            string tip = p.Tip switch { CaprazTipi.X => "X çapraz", CaprazTipi.Tek1 or CaprazTipi.Tek2 => "tek çapraz", _ => "çapraz yok" };
            _caprazBilgi.Text = $"{yer}: göz {(p.L * 100).ToString("0", Tr)} × {(p.H * 100).ToString("0", Tr)} cm, {tip}{(p.Elle ? " (elle)" : "")}" + (p.Uygun ? "" : " — çapraz için alçak (en küçük yükseklik değerinin altında)");
        }

        private void PlanTikla(Point fare, MouseButtons dugme)
        {
            var p = GozBul(fare); if (p == null) return;
            var istenen = dugme == MouseButtons.Right || _rSil.Checked ? CaprazTipi.Yok : _rX.Checked ? CaprazTipi.X : _rT1.Checked ? CaprazTipi.Tek1 : CaprazTipi.Tek2;
            if (istenen != CaprazTipi.Yok && !p.Uygun) { Durum($"Bu göz çapraz için alçak ({(p.H * 100).ToString("0", Tr)} cm). Gerekirse \"Çapraz için en küçük yükseklik\" değerini küçültün.", false); return; }
            if (istenen != CaprazTipi.Yok && p.Tip == istenen) istenen = CaprazTipi.Yok;         // aynı çapraza tekrar tıklama: kaldır
            _capraz[p.Anahtar] = istenen;
            Degisti(true);
        }

        // ------------------------------------------------------------------ işlemler
        private void DwgSec()
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = "Platform altlığı (plan sınırları + kesit)" };
            if (d.ShowDialog(this) == DialogResult.OK) _ = DwgYukle(d.FileName);
        }

        internal async Task DwgYukle(string yol)
        {
            try
            {
                Cursor = Cursors.WaitCursor;
                _altlik = await Task.Run(() => Altlik.Oku(yol));
                _yukleniyor = true; ((TextBox)_alan["DwgYolu"]).Text = yol; _yukleniyor = false;
                await Hesapla();
            }
            catch (Exception ex) { _altlik = null; _hesap = null; _pafta = null; Durum("Altlık okunamadı: " + ex.Message, false); foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate(); }
            finally { Cursor = Cursors.Default; }
        }

        private void Durum(string m, bool iyi) { _durum.Text = m; _durum.ForeColor = iyi ? Color.FromArgb(20, 120, 60) : Color.FromArgb(190, 40, 40); }

        internal async Task Hesapla()
        {
            if (_altlik == null) return;
            int sira = ++_sira; var g = Oku(); var a = _altlik;
            try
            {
                var (h, p) = await Task.Run(() => { var hh = new PlatformHesap(a, g); return (hh, CizimUret.Uret(hh)); });
                if (sira != _sira) return;
                _hesap = h; _pafta = p; _uzerinde = null;
                AnkrajAlanlari(); KaplamaBilgi();
                var m = h.M;
                if (_bilgi.TryGetValue("kot", out var kl)) kl.Text = m.A.KotOkundu ? $"Çizimdeki kot işaretine göre en alçak zemin {PlatformHesap.KotYazi(m.A.KotSifir)} m." + (g.KotCizimden ? "" : " (kullanılmıyor)") : "Çizimde kot işareti bulunamadı; girilen zemin kotu kullanılır.";
                _sonuc.BeginUpdate(); _sonuc.Items.Clear();
                foreach (var e in h.Tumu)
                {
                    var it = new ListViewItem(new[] { e.Ad, e.Kesit, e.Belirleyici?.Ad ?? "", e.Oran.ToString("0.00", Tr), e.Yeterli ? "YETERLİ" : "YETERSİZ" });
                    if (!e.Yeterli) { it.ForeColor = Color.FromArgb(190, 40, 40); it.Font = new Font(Font, FontStyle.Bold); }
                    _sonuc.Items.Add(it);
                }
                _sonuc.EndUpdate();
                int nk = m.TumUyeler.Count(u => u.Tur == ElemanTuru.Kolon), nc = m.Bloklar.Sum(b => b.Paneller.Count(q => q.Tip != CaprazTipi.Yok));
                string ozet = $"{m.Bloklar.Count} parça, {m.ToplamAlan.ToString("0.0", Tr)} m²  ·  {nk} kolon, {nc} çaprazlı göz  ·  çelik {p.CelikKg.ToString("0", Tr)} kg ({(p.CelikKg / m.ToplamAlan).ToString("0.0", Tr)} kg/m²)  ·  kolon ayağı {h.Duzen.Tanim}  ·  " +
                              $"en büyük sehim {h.SehimMax.ToString("0.0", Tr)} mm  ·  f düşey {h.FrekansDusey.ToString("0.0", Tr)} / yatay {h.FrekansYanal.ToString("0.0", Tr)} Hz  ·  hesap {h.HesapSuresi.ToString("0", Tr)} ms";
                var uyari = m.A.Uyarilar.Concat(m.Uyarilar).Concat(h.Tumu.SelectMany(e => e.Notlar.Where(n => n.StartsWith("Öneri")))).ToList();
                Durum((h.HepsiYeterli ? "TÜM KONTROLLER YETERLİ.  " : "YETERSİZ KONTROL VAR.  ") + ozet + (uyari.Count > 0 ? "\r\n" + string.Join("\r\n", uyari.OrderBy(u => u.StartsWith("Öneri") ? 0 : 1).Select(u => "•  " + u)) : ""), h.HepsiYeterli);
            }
            catch (Exception ex)
            {
                if (sira != _sira) return;
                _hesap = null; _pafta = null; _sonuc.Items.Clear();
                Durum("Hesap yapılamadı: " + ex.Message, false);
            }
            foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate();
        }

        private async void Oner(bool coz = false)
        {
            if (_altlik == null) return;
            try
            {
                Cursor = Cursors.WaitCursor; Durum(coz ? "Yetersiz kısımlar için çözüm aranıyor…" : "Yeterli en hafif kesitler aranıyor (birkaç on saniye sürebilir)…", true);
                var g0 = Oku(); var a = _altlik;
                var (g, degisen) = await Task.Run(() => { var r = coz ? PlatformHesap.YetersizleriCoz(a, g0, out var d) : PlatformHesap.Oner(a, g0, out d); return (r, d); });
                FormaYaz(g);
                await Hesapla();
                MessageBox.Show(this, degisen.Count == 0 ? (coz ? "Yetersiz kısım yok." : "Seçili kesitler zaten yeterli en hafif kesitler.") : "Sonuç:\r\n\r\n" + string.Join("\r\n\r\n", degisen.Select(x => "•  " + x)), coz ? "Yetersizleri çöz" : "Kesit önerisi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Kesit önerisi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { Cursor = Cursors.Default; }
        }

        private string VarsayilanAd(string uzanti)
        {
            string dwg = Deger("DwgYolu");
            string ad = string.IsNullOrWhiteSpace(dwg) ? "CELIK_PLATFORM" : Path.GetFileNameWithoutExtension(dwg) + (uzanti == ".pdf" ? "_STATIK_RAPOR" : "_CELIK");
            return ad + uzanti;
        }

        private async void RaporYaz()
        {
            if (_hesap == null) { MessageBox.Show(this, "Önce altlık DWG seçin.", Text); return; }
            using var d = new SaveFileDialog { Filter = "PDF (*.pdf)|*.pdf", FileName = VarsayilanAd(".pdf"), InitialDirectory = Klasor() };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                Cursor = Cursors.WaitCursor; var h = _hesap;
                await Task.Run(() => PlatformRapor.Uret(h, d.FileName));
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d.FileName) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Rapor", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { Cursor = Cursors.Default; }
        }

        private async void DwgYaz()
        {
            if (_pafta == null) { MessageBox.Show(this, "Önce altlık DWG seçin.", Text); return; }
            using var d = new SaveFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", FileName = VarsayilanAd(".dwg"), InitialDirectory = Klasor() };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            if (string.Equals(Path.GetFullPath(d.FileName), Path.GetFullPath(Deger("DwgYolu")), StringComparison.OrdinalIgnoreCase)) { MessageBox.Show(this, "Altlık dosyasının üzerine yazılamaz; başka bir ad seçin.", "Çizim"); return; }
            try
            {
                Cursor = Cursors.WaitCursor; var p = _pafta;
                await Task.Run(() => DwgYazici.Yaz(p.Tum, d.FileName));
                Durum("Çizim yazıldı: " + d.FileName, true);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Çizim", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { Cursor = Cursors.Default; }
        }

        private string Klasor() { string dwg = Deger("DwgYolu"); return File.Exists(dwg) ? Path.GetDirectoryName(dwg) : Environment.GetFolderPath(Environment.SpecialFolder.Desktop); }

        private void GirdiKaydet()
        {
            using var d = new SaveFileDialog { Filter = "Platform girdisi (*.json)|*.json", FileName = Path.ChangeExtension(VarsayilanAd(".json"), ".json"), InitialDirectory = Klasor() };
            if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllText(d.FileName, JsonSerializer.Serialize(Oku(), new JsonSerializerOptions { WriteIndented = true }));
        }

        private async void GirdiAc()
        {
            using var d = new OpenFileDialog { Filter = "Platform girdisi (*.json)|*.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var g = JsonSerializer.Deserialize<PlatformGirdi>(File.ReadAllText(d.FileName));
                FormaYaz(g);
                if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu); else await Hesapla();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Girdi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        internal void TestAta(string atamalar) { var g = Oku(); Program.Ata(g, atamalar); FormaYaz(g); }
        internal void TestSekme(int i) { if (i >= 0 && i < _sekme.TabPages.Count) _sekme.SelectedIndex = i; }
        /// <summary>Test: plan önizlemesinde verilen gözün ortasına tıklar (fare eşlemesi ve seçim akışı denenir).</summary>
        internal bool TestTikla(string anahtar)
        {
            var c = _pafta?.Gorunusler["ankraj"]; if (c == null) return false;
            var d = CizimGdi.Donusum(PlanAlani, c); if (d == null) return false;
            var q = _pafta.PlanGozleri.FirstOrDefault(x => x.P.Anahtar == anahtar); if (q.P == null) return false;
            var a = d.Value.Ileri(q.X1, q.Y1); var b = d.Value.Ileri(q.X2, q.Y2);
            var nokta = new Point((int)Math.Round((a.X + b.X) / 2), (int)Math.Round((a.Y + b.Y) / 2));
            if (GozBul(nokta) != q.P) return false;
            PlanTikla(nokta, MouseButtons.Left);
            return true;
        }
    }
}
