using System.Globalization;
using System.Text.Json;
using CelikCati;

namespace CelikMerdiven
{
    /// <summary>Çelik merdiven: altlık DWG + form girdileri → anlık hesap, önizleme, PDF rapor ve DWG pafta.</summary>
    public sealed partial class AnaForm : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly Dictionary<string, Control> _alan = new();
        private readonly TableLayoutPanel _girdi = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(6) };
        private readonly TabControl _sekme = new() { Dock = DockStyle.Fill };
        private readonly ListView _sonuc = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
        // durum + uyarı / öneri kutusu: çok satırlı, kaydırılabilir (uzun öneriler okunabilsin)
        private readonly TextBox _durum = new() { Dock = DockStyle.Bottom, Height = 118, Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = SystemColors.Control, Font = new Font("Segoe UI", 9.5f) };
        private readonly System.Windows.Forms.Timer _zaman = new() { Interval = 450 };
        private Altlik _altlik; private MerdivenHesap _hesap; private MerdivenPafta _pafta;
        private bool _yukleniyor; private int _sira;
        internal bool Otomatik;
        private const string Ayni = "(limonluk kirişi ile aynı)";
        private const string DestekYok = "(yok)";

        private static string AyarYolu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CelikMerdiven", "son.json");

        public AnaForm()
        {
            Text = "Çelik Merdiven — Statik Hesap ve Çizim";
            Width = 1500; Height = 950; StartPosition = FormStartPosition.CenterScreen; Font = new Font("Segoe UI", 9f);
            try { using var s = typeof(AnaForm).Assembly.GetManifestResourceStream("CelikMerdiven.Simge"); if (s != null) Icon = new Icon(s); } catch { }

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
            B("Minimumda Çöz (en hafif)", (s, e) => MinimumCoz());
            B("Hesap Raporu (PDF)…", (s, e) => RaporYaz(), true);
            B("Çizim (DWG)…", (s, e) => DwgYaz(), true);
            B("Girdiyi Kaydet…", (s, e) => GirdiKaydet());
            B("Girdi Aç…", (s, e) => GirdiAc());

            var sol = new Panel { Dock = DockStyle.Left, Width = 400, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle };
            _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190)); _girdi.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sol.Controls.Add(_girdi);
            GirdileriKur();

            foreach (var (ad, baslik) in new[] { ("plan", "Plan"), ("gorunus", "Kiriş / limonluk kirişi görünüşleri"), ("izometri", "İzometrik"), ("detay", "Detaylar"), ("tablo", "Notlar ve metraj"), ("pafta", "Pafta") })
            {
                var sayfa = new TabPage(baslik) { BackColor = Color.White };
                var pn = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Tag = ad };
                typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(pn, true);
                pn.Paint += (s, e) =>
                {
                    if (_pafta == null) { TextRenderer.DrawText(e.Graphics, "Altlık DWG seçin (Altlık DWG Aç…).", Font, pn.ClientRectangle, Color.Gray, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); return; }
                    var c = (string)pn.Tag == "pafta" ? _pafta.Tum : _pafta.Gorunusler[(string)pn.Tag];
                    CizimGdi.Ciz(e.Graphics, new RectangleF(30, 20, pn.Width - 60, pn.Height - 40), c);
                    if ((string)pn.Tag == "plan") SecimCiz(e.Graphics, pn, c);
                };
                pn.Resize += (s, e) => pn.Invalidate();
                if (ad == "plan") { pn.MouseClick += (s, e) => PlanTikla(pn, e.Location); pn.Cursor = Cursors.Hand; _planPanel = pn; }
                sayfa.Controls.Add(pn); _sekme.TabPages.Add(sayfa);
            }
            _sonuc.Columns.Add("Eleman", 250); _sonuc.Columns.Add("Kesit", 190); _sonuc.Columns.Add("Belirleyici kontrol", 330); _sonuc.Columns.Add("Oran", 70, HorizontalAlignment.Right); _sonuc.Columns.Add("Durum", 90);
            var alt = new Panel { Dock = DockStyle.Bottom, Height = 300 };
            alt.Controls.Add(_sonuc); alt.Controls.Add(_durum);
            var orta = new Panel { Dock = DockStyle.Fill };
            orta.Controls.Add(_sekme); orta.Controls.Add(new Splitter { Dock = DockStyle.Bottom, Height = 5 }); orta.Controls.Add(alt);
            Controls.Add(orta); Controls.Add(ElleKur()); Controls.Add(sol); Controls.Add(ust);
            _sonuc.SelectedIndexChanged += (s, e) => { if (_sonuc.SelectedItems.Count > 0 && _sonuc.SelectedItems[0].Tag is string k) ElemanSec(k); };

            _zaman.Tick += async (s, e) => { _zaman.Stop(); await Hesapla(); };
            Shown += async (s, e) =>
            {
                if (Otomatik) return;
                try { if (File.Exists(AyarYolu)) { var g = JsonSerializer.Deserialize<MerdivenGirdi>(File.ReadAllText(AyarYolu)); FormaYaz(g); if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu); } } catch { }
            };
            FormClosing += (s, e) => { try { Directory.CreateDirectory(Path.GetDirectoryName(AyarYolu)); File.WriteAllText(AyarYolu, JsonSerializer.Serialize(Oku(), new JsonSerializerOptions { WriteIndented = true })); } catch { } };
        }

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

        private readonly Dictionary<string, Label> _bilgi = new();
        /// <summary>Değiştirilemeyen bilgi satırı (iki sütun boyunca, gri).</summary>
        private void Bilgi(string ad, string metin)
        {
            var l = new Label { Text = metin, AutoSize = true, MaximumSize = new Size(360, 0), ForeColor = Color.FromArgb(95, 100, 110), Font = new Font("Segoe UI", 8.25f, FontStyle.Italic), Margin = new Padding(2, 2, 0, 6) };
            _girdi.Controls.Add(l); _girdi.SetColumnSpan(l, 2); _bilgi[ad] = l;
        }

        private static readonly string[] AnkrajEk = { "LevhaB", "LevhaL", "LevhaT", "AnkrajCapi", "AnkrajAdet" };
        /// <summary>"Otomatik seç" işaretliyse levha / ankraj alanları kilitlenir ve programın seçtiği değerleri gösterir.</summary>
        private void AnkrajAlanlari()
        {
            foreach (var on in new[] { "Kolon", "Kiris" })
            {
                bool oto = ((CheckBox)_alan[on + "AnkrajOto"]).Checked;
                foreach (var ek in AnkrajEk) _alan[on + ek].Enabled = !oto;
                if (!oto || _hesap == null) continue;
                var z = on == "Kolon" ? _hesap.Duzen("Kolon ayağı") : _hesap.M.Dugumler.Any(d => d.Mesnet == "Betonarme") ? _hesap.Duzen("Betonarme") : _hesap.Duzen("Döşeme");
                bool onceki = _yukleniyor; _yukleniyor = true;
                try
                {
                    ((TextBox)_alan[on + "LevhaB"]).Text = z.B.ToString("0", Tr); ((TextBox)_alan[on + "LevhaL"]).Text = z.L.ToString("0", Tr); ((TextBox)_alan[on + "LevhaT"]).Text = z.T.ToString("0", Tr);
                    var c1 = (ComboBox)_alan[on + "AnkrajCapi"]; c1.SelectedItem = c1.Items.Cast<string>().FirstOrDefault(x => x == z.D.ToString("0")) ?? c1.SelectedItem;
                    var c2 = (ComboBox)_alan[on + "AnkrajAdet"]; c2.SelectedItem = z.Adet.ToString();
                }
                finally { _yukleniyor = onceki; }
            }
        }

        private void HarcBilgi()
        {
            if (!_bilgi.TryGetValue("harc", out var l)) return;
            var hr = KimyasalHarclar.Bul(((ComboBox)_alan["KimyasalHarc"]).Text);
            l.Text = $"Hesap aderans dayanımı τRk,cr = {hr.Tau.ToString("0.0", Tr)} MPa (çatlamış beton). Uygun ürünler: {hr.Urunler}. Seçim çizime ve rapora yazılır.";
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
            var kutu = Kesit.Kutular.Where(k => k.H >= 80 && k.Tw >= 3).Select(k => k.Ad).ToList();
            var upn = Kesit.Upnler.Select(k => k.Ad).ToList();
            Baslik("ALTLIK VE KOTLAR");
            Metin("Altlık DWG", "DwgYolu"); ((TextBox)_alan["DwgYolu"]).ReadOnly = true;
            Metin("Merdiven adı", "MerdivenAdi");
            Metin("Alt kot (m)", "AltKot");
            Metin("Kat yüksekliği (m)", "KatYuksekligi");
            Sec("Merdiven başlangıcı (en alt kat)", "Baslangic", new[] { "Kat arası (alt kat sahanlığındaki mesnetlere)", "Temel üstü (ilk rıhtta temele oturur)", "Döşeme üstü (ilk rıhtta döşemeye oturur)" });
            Metin("Kat sayısı (aynı merdiven)", "KatSayisi");
            Bilgi("katsayi", "Kat sayısı 1'den büyükse başlangıç seçimi yalnız en alt katı belirler; üst katlar aynı (tip) kat arası merdivendir. Temel / döşeme üstünde zemin kat ayrıca hesaplanır ve çizilir (zemin kat görünüşleri, n katlı genel aksonometri); metraj zemin + (n − 1) tip kattır.");
            Onay("Pahlı köşeler radyuslu (yay)", "PahYay");
            Sec("Simetri", "Simetri", new[] { "Yok (çizildiği gibi)", "Sağ – sol simetriği", "Alt – üst simetriği" });
            Onay("Kiriş çizgisi kirişin dış yüzü", "KirisCizgisiDisYuz");
            Bilgi("disyuz", "İşaretliyse MERDIVEN KIRIS çizgisi basamak kenarı hizasıdır; kiriş merdiven içine doğru kalınlaşır (eksene ortalı değil).");
            Metin("Betonarme ilk rıht sayısı", "BetonRihtSayisi");
            Bilgi("beton", "Altlıkta çizilmeyen, betonarme yapılacak ilk rıht sayısı (0 = yok). Çelik merdiven bu rıhtların üstünden başlar; limonluk kirişi ilk çelik rıhtın gerisinde düşey ayakla döşemeye iner.");
            Baslik("KESİTLER");
            Sec("Limonluk kirişi", "LimonProfil", kutu.Concat(upn), true);
            Bilgi("elle", "Listede olmayan kutu kesit elle yazılabilir: yükseklik x genişlik x et, ör. 400x100x10 (mm).");
            Sec("Sahanlık kirişi", "SahanlikProfil", new[] { Ayni }.Concat(kutu).Concat(upn), true);
            Sec("Kolon", "KolonProfil", Kesit.Kutular.Where(k => k.H == k.B && k.H >= 60 && k.Tw >= 3).Select(k => k.Ad), true);
            Sec("Çelik", "Celik", Celik.Liste.Select(c => c.Ad));
            Sec("Beton (mesnet)", "Beton", new[] { "C20", "C25", "C30", "C35", "C40" });
            Baslik("BASAMAK");
            Sec("Basamak konumu", "BasamakYeri", new[] { "Limonluk kirişlerinin üstünde", "Limonluk kirişlerinin arasında (yandan)", "Tek omurga (yükseltme + iki yanda kama guse)" });
            Metin("Kama guse kesim yüksekliği h (mm; 0 = profil)", "GuseH");
            Metin("Kama guse boyu l (mm; 0 = uca 10 cm kalana kadar)", "GuseL");
            Metin("Kama guse uç yüksekliği (mm)", "GuseUcH");
            Metin("Guse kapak sacı (mm)", "GuseKapakT");
            Metin("Yükseltme en kısa kenarı (mm)", "YukseltmeMin");
            Metin("Sahanlık konsol aralığı (m)", "SahanlikKonsolAraligi");
            Bilgi("tekomurga", "Tek omurga: her basamakta omurga (limonluk kirişi) üstüne kısa yükseltme (aynı profil); basamak sacı yükseltmeye ve iki yanındaki kama guselere oturur. Guse aynı profilden kesilir (h ≤ profil yüksekliği), kökü yükseltme ve omurga yan yüzüne kaynaklıdır, l = 0 ise basamak ucuna 10 cm kalana kadar uzanır. Sahanlıkta guseler omurga yanından çıkar.");
            Metin("Limonluk kirişi üst payı – arasında (mm)", "LimonUstPayi");
            Sec("Basamak köşebendi – arasında", "BasamakKosebent", new[] { "L40x40x4", "L50x50x5", "L60x60x6" }, true);
            Sec("Basamak tipi", "BasamakTipi", new[] { "Bükme sac", "Hazır (ızgara / ahşap)" });
            Metin("Sac kalınlığı (mm)", "BasamakSacT");
            Metin("Büküm yüksekliği (mm)", "BasamakBukum");
            Sec("Büküm sayısı", "BasamakBukumSayisi", new[] { "0", "1", "2" });
            Metin("Hazır basamak ağırlığı (kN/m²)", "HazirBasamakAgirligi");
            Metin("Basamak tekil yükü (kN; 0 = yok)", "BasamakTekilYuk");
            Sec("Basamak ayağı profili", "BasamakAyagiProfil", Profiller.Liste.Where(p => p.H >= 30 && p.H <= 200 && p.T >= 2 && p.T <= 5).Select(p => p.Ad).Concat(new[] { "RH200x60x3", "RH200x60x4", "RH180x60x3", "UPN80", "UPN100", "IPE80", "IPE100" }), true);
            Onay("Tek profil ayak (ör. 200x60)", "BasamakAyagiTek");
            Sec("Basamak altı destek profili", "BasamakDestekProfil", new[] { DestekYok }.Concat(Profiller.Liste.Where(p => p.H >= 20 && p.H <= 80 && p.B >= 20 && p.T >= 2 && p.T <= 4).Select(p => p.Ad)), true);
            Onay("Çift destek (iki yanda)", "BasamakDestekCift");
            Baslik("YÜKLER");
            Sec("Kaplama türü", "KaplamaTuru", KaplamaTurleri.Liste.Select(k => k.Ad));
            Metin("Kaplama yükü (kN/m²)", "KaplamaYuku");
            Metin("Kaplama kalınlığı (mm)", "KaplamaKalinligi");
            Bilgi("kaplama", "Kotlar bitmiş döşeme kotudur; çelik basamak ve sahanlık sacının üstü kaplama kalınlığı kadar aşağıdadır.");
            Onay("Rıht yüzleri de kaplı", "RihtKapli");
            ((ComboBox)_alan["KaplamaTuru"]).SelectedIndexChanged += (s, e) => KaplamaUygula();
            ((ComboBox)_alan["BasamakYeri"]).SelectedIndexChanged += (s, e) => GirdiKilit();
            ((ComboBox)_alan["BasamakTipi"]).SelectedIndexChanged += (s, e) => GirdiKilit();
            ((ComboBox)_alan["BasamakDestekProfil"]).TextChanged += (s, e) => GirdiKilit();
            Metin("Hareketli yük (kN/m²)", "HareketliYuk");
            Metin("Korkuluk (kN/m)", "KorkulukYuku");
            Metin("Yatay deprem katsayısı (0 = yok)", "DepremKatsayisi");
            Baslik("MESNET VE BAĞLANTI");
            Onay("Kolon ayağı ankastre", "KolonAyagiAnkastre");
            Onay("Beton mesnedi ankastre", "MesnetAnkastre");
            Metin("Kolon burkulma katsayısı K", "KolonK");
            Metin("Sehim sınırı L /", "SehimOrani");
            Sec("Kimyasal ankraj harcı", "KimyasalHarc", KimyasalHarclar.Liste.Select(k => k.Ad));
            Bilgi("harc", "");
            Metin("Döşeme kalınlığı (mm)", "DosemeKalinligi");
            Metin("Temel kalınlığı (mm; temel üstü)", "TemelKalinligi");
            Metin("Döşeme kenar mesafesi (mm; 0 = uzak)", "KenarMesafesi");
            Bilgi("kaynak", "Köşe kaynağı boğaz kalınlığını program her birleşimde birleşen en ince parçaya göre en büyük seçer: a = 0,7·t_min (ör. 10 mm cidar + 25 mm levha → a = 7 mm).");
            Sec("Ankraj saplaması sınıfı", "AnkrajSinifi", new[] { "4.6", "5.6", "8.8", "10.9" });
            Bilgi("ankraj", "Gömme derinliğini program beton kalınlığına göre seçer (kalınlığın %70'i, en çok 250 mm; 250 mm ile yetmezse ve kesit müsaitse daha derin, en çok 20d). Beton çatlamış kabul edilir.");
            foreach (var (on, ad) in new[] { ("Kolon", "KOLON AYAĞI LEVHASI VE ANKRAJI"), ("Kiris", "KİRİŞ / LİMON MESNEDİ LEVHASI VE ANKRAJI") })
            {
                Baslik(ad);
                Onay("Otomatik seç", on + "AnkrajOto");
                Metin(on == "Kolon" ? "Levha eni (mm)" : "Levha eni – yatay (mm)", on + "LevhaB");
                Metin(on == "Kolon" ? "Levha boyu (mm)" : "Levha boyu – düşey (mm)", on + "LevhaL");
                Metin("Levha kalınlığı (mm)", on + "LevhaT");
                Sec("Ankraj çapı (mm)", on + "AnkrajCapi", new[] { "10", "12", "16", "20", "24" });
                Sec("Ankraj adedi", on + "AnkrajAdet", new[] { "4", "6", "8", "10", "12", "16", "20" });
                Metin("Gömme derinliği hef (mm; 0 = otomatik)", on + "Hef");
                string o2 = on;
                ((CheckBox)_alan[o2 + "AnkrajOto"]).CheckedChanged += (s, e) => AnkrajAlanlari();
            }
            ((ComboBox)_alan["KimyasalHarc"]).SelectedIndexChanged += (s, e) => HarcBilgi();
            Baslik("PROJE BİLGİLERİ");
            Metin("Proje adı", "ProjeAdi"); Metin("Yapı sahibi", "YapiSahibi"); Metin("İl", "Il"); Metin("İlçe", "Ilce"); Metin("Ada", "Ada"); Metin("Parsel", "Parsel"); Metin("Blok", "Blok");
            Metin("Hazırlayan", "Hazirlayan"); Metin("Mühendis", "HazirlayanMuhendis");
            FormaYaz(new MerdivenGirdi());
        }

        /// <summary>Seçime göre kullanılmayan girdileri kapatır: basamak konumu (üstünde: ayak profili; arasında: üst pay, köşebent) ve basamak tipi (sac / hazır).</summary>
        private void GirdiKilit()
        {
            bool arasinda = ((ComboBox)_alan["BasamakYeri"]).SelectedIndex == 1, tek = ((ComboBox)_alan["BasamakYeri"]).SelectedIndex == 2, sac = ((ComboBox)_alan["BasamakTipi"]).SelectedIndex != 1;
            void K(string ad, bool acik) { if (_alan.TryGetValue(ad, out var c)) c.Enabled = acik; }
            K("BasamakAyagiProfil", !arasinda && !tek); K("BasamakAyagiTek", !arasinda && !tek);
            foreach (var a in new[] { "GuseH", "GuseL", "GuseUcH", "GuseKapakT", "YukseltmeMin", "SahanlikKonsolAraligi" }) K(a, tek);
            K("BasamakDestekProfil", !tek);
            bool destek = _alan.TryGetValue("BasamakDestekProfil", out var dc) && !string.IsNullOrWhiteSpace(dc.Text) && dc.Text != DestekYok;
            K("LimonUstPayi", arasinda); K("BasamakKosebent", arasinda && !(destek && sac));   // destek profili varsa köşebent yok
            K("BasamakSacT", sac); K("BasamakBukum", sac); K("BasamakBukumSayisi", sac); K("HazirBasamakAgirligi", !sac); K("BasamakDestekCift", sac && !tek);
        }

        /// <summary>Kaplama türü listeden seçildiyse yükü otomatik yazar ve kutuyu kilitler; "Elle giriş"te kutu serbesttir.</summary>
        private void KaplamaUygula()
        {
            var t = (TextBox)_alan["KaplamaYuku"]; var y = KaplamaTurleri.Yuk(((ComboBox)_alan["KaplamaTuru"]).Text);
            t.ReadOnly = y != null;
            if (y != null) t.Text = y.Value.ToString("0.###", Tr);
            var tk = (TextBox)_alan["KaplamaKalinligi"]; var k = KaplamaTurleri.Kalinlik(((ComboBox)_alan["KaplamaTuru"]).Text);
            tk.ReadOnly = k != null;
            if (k != null) tk.Text = k.Value.ToString("0", Tr);
        }

        private string Deger(string ad) => _alan[ad] switch { TextBox t => t.Text, ComboBox c => c.Text, _ => "" };

        private void FormaYaz(MerdivenGirdi g)
        {
            _yukleniyor = true;
            _elle.Clear(); foreach (var (k, v) in g.Elle ?? new()) if (!v.Bos) _elle[k] = v.Kopya();
            try
            {
                foreach (var (ad, c) in _alan)
                {
                    var pr = typeof(MerdivenGirdi).GetProperty(ad); var v = pr.GetValue(g);
                    string m = v switch { double d => d.ToString("0.###", Tr), bool => "", Enum e => "", _ => v?.ToString() ?? "" };
                    switch (c)
                    {
                        case CheckBox ch: ch.Checked = (bool)v; break;
                        case ComboBox cb when pr.PropertyType.IsEnum: cb.SelectedIndex = (int)v; break;
                        case ComboBox cb:
                            if (ad == "SahanlikProfil" && string.IsNullOrWhiteSpace(m)) m = Ayni;
                            if (ad == "BasamakDestekProfil" && string.IsNullOrWhiteSpace(m)) m = DestekYok;
                            if (cb.DropDownStyle == ComboBoxStyle.DropDownList) cb.SelectedItem = cb.Items.Cast<string>().FirstOrDefault(x => x == m) ?? cb.Items[0]; else cb.Text = m;
                            break;
                        case TextBox t: t.Text = m; break;
                    }
                }
                HarcBilgi();
                AnkrajAlanlari();
                GirdiKilit();
                KaplamaUygula();   // listeden seçili kaplamada yük kutusu listedeki değeri gösterir
            }
            finally { _yukleniyor = false; }
        }

        internal MerdivenGirdi Oku()
        {
            var g = new MerdivenGirdi();
            foreach (var (ad, c) in _alan)
            {
                var pr = typeof(MerdivenGirdi).GetProperty(ad);
                object v;
                if (c is CheckBox ch) v = ch.Checked;
                else if (pr.PropertyType.IsEnum) v = Enum.ToObject(pr.PropertyType, Math.Max(0, ((ComboBox)c).SelectedIndex));
                else
                {
                    string m = Deger(ad).Trim();
                    if (ad == "SahanlikProfil" && m == Ayni) m = "";
                    if (ad == "BasamakDestekProfil" && m == DestekYok) m = "";
                    if (pr.PropertyType == typeof(double)) { if (!double.TryParse(m.Replace('.', ','), NumberStyles.Float, Tr, out var d)) continue; v = d; }
                    else if (pr.PropertyType == typeof(int)) { if (!int.TryParse(m, out var i)) continue; v = i; }
                    else v = m;
                }
                pr.SetValue(g, v);
            }
            g.Elle = _elle.ToDictionary(k => k.Key, k => k.Value.Kopya());
            return g;
        }

        private void Degisti() { if (_yukleniyor) return; _zaman.Stop(); _zaman.Start(); }

        // ------------------------------------------------------------------ işlemler
        private void DwgSec()
        {
            using var d = new OpenFileDialog { Filter = "AutoCAD çizimi (*.dwg)|*.dwg", Title = "Merdiven altlık planı" };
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
                var (h, p) = await Task.Run(() => { var hh = new MerdivenHesap(a, g); return (hh, CizimUret.Uret(hh)); });
                if (sira != _sira) return;
                _hesap = h; _pafta = p;
                AnkrajAlanlari();
                _sonuc.BeginUpdate(); _sonuc.Items.Clear();
                foreach (var e in h.Tumu)
                {
                    var it = new ListViewItem(new[] { e.Ad, e.Kesit, e.Belirleyici?.Ad ?? "", e.Oran.ToString("0.00", Tr), e.Yeterli ? "YETERLİ" : "YETERSİZ" });
                    it.Tag = e.Anahtar;
                    if (e.Anahtar != null && _elle.ContainsKey(e.Anahtar)) it.Text = "✎ " + e.Ad;
                    if (!e.Yeterli) { it.ForeColor = Color.FromArgb(190, 40, 40); it.Font = new Font(Font, FontStyle.Bold); }
                    _sonuc.Items.Add(it);
                }
                _sonuc.EndUpdate();
                ElleGoster();
                var m = h.M;
                string ozet = $"{m.Rihtlar.Count} rıht × {m.RihtH * 100:0.00} cm  ·  {m.Kollar.Count(k => k.BasamakSayisi > 0)} kol  ·  {m.Hatlar.Count} kiriş, {m.Kolonlar.Count} kolon  ·  çelik {p.CelikKg:0} kg  ·  en büyük sehim {h.SehimMax:0.0} mm  ·  f düşey {h.FrekansDusey:0.0} / yanal {h.FrekansYanal:0.0} Hz";
                var uyari = m.A.Uyarilar.Concat(m.Uyarilar).ToList();
                if (!h.TitresimUygun) uyari.Add($"titreşim: " + string.Join("; ", new[] { h.FrekansDusey < MerdivenHesap.FrekansSiniri ? $"düşey mod {h.FrekansDusey:0.0} Hz < 5 Hz" : null, h.FrekansYanal < MerdivenHesap.YanalFrekansSiniri ? $"yanal mod {h.FrekansYanal:0.0} Hz < 2,5 Hz" : null }.Where(s => s != null)));
                Durum((h.HepsiYeterli ? "TÜM KONTROLLER YETERLİ.  " : "YETERSİZ ELEMAN VAR.  ") + ozet + (uyari.Count > 0 ? "\r\n" + string.Join("\r\n", uyari.OrderBy(u => u.StartsWith("Öneri") ? 0 : 1).Select(u => "•  " + u)) : ""), h.HepsiYeterli);
            }
            catch (Exception ex)
            {
                if (sira != _sira) return;
                _hesap = null; _pafta = null; _sonuc.Items.Clear();
                Durum("Hesap yapılamadı: " + ex.Message, false);
            }
            foreach (TabPage t in _sekme.TabPages) t.Controls[0].Invalidate();
        }

        /// <summary>Formdaki kesitleri yok sayıp en hafif kesitlerden başlar, tüm kontroller sağlanana kadar yalnız gerekeni büyütür.</summary>
        private async void MinimumCoz()
        {
            if (_altlik == null) return;
            try
            {
                Cursor = Cursors.WaitCursor; Durum("En hafif çözüm aranıyor (her deneme tam hesap; biraz sürebilir)…", true);
                var g0 = Oku(); var a = _altlik; double eskiKg = _pafta?.CelikKg ?? 0;
                var (g, d, ok) = await Task.Run(() => { var r = MerdivenHesap.MinimumCoz(a, g0, out var dd, out bool yy); return (r, dd, yy); });
                FormaYaz(g);
                await Hesapla();
                double yeniKg = _pafta?.CelikKg ?? 0;
                string agir = eskiKg > 0 && yeniKg > 0 ? $"\r\n\r\nÇelik: {eskiKg:N0} kg → {yeniKg:N0} kg ({yeniKg - eskiKg:+#,0;-#,0;0} kg)" : "";
                string sonuc = ok ? "Tüm kontroller sağlanıyor." : "DİKKAT: bazı kontroller en hafif çözümde de sağlanmıyor; öneriler aşağıda.";
                MessageBox.Show(this, sonuc + agir + "\r\n\r\nDeğişen girdiler:\r\n" + (d.Count == 0 ? "(yok)" : string.Join("\r\n", d.Select(x => "•  " + x))), "Minimumda Çöz", MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Minimumda Çöz", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { Cursor = Cursors.Default; }
        }

        private async void Oner(bool coz = false)
        {
            if (_altlik == null) return;
            try
            {
                Cursor = Cursors.WaitCursor; Durum("Yeterli en hafif kesitler aranıyor…", true);
                var g0 = Oku(); var a = _altlik;
                var (g, degisen) = await Task.Run(() => { var r = coz ? MerdivenHesap.YetersizleriCoz(a, g0, out var d) : MerdivenHesap.Oner(a, g0, out d); return (r, d); });
                FormaYaz(g);
                await Hesapla();
                MessageBox.Show(this, degisen.Count == 0 ? (coz ? "Yetersiz kısım yok." : "Seçili kesitler zaten yeterli en hafif kesitler.") : "Uygulanan değişiklikler:\r\n\r\n" + string.Join("\r\n\r\n", degisen.Select(x => "•  " + x)), coz ? "Yetersizleri çöz" : "Kesit önerisi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Kesit önerisi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            finally { Cursor = Cursors.Default; }
        }

        private string VarsayilanAd(string uzanti)
        {
            string dwg = Deger("DwgYolu");
            string ad = string.IsNullOrWhiteSpace(dwg) ? "CELIK_MERDIVEN" : Path.GetFileNameWithoutExtension(dwg) + (uzanti == ".pdf" ? "_STATIK_RAPOR" : "_CELIK");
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
                await Task.Run(() => MerdivenRapor.Uret(h, d.FileName));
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
            using var d = new SaveFileDialog { Filter = "Merdiven girdisi (*.json)|*.json", FileName = Path.ChangeExtension(VarsayilanAd(".json"), ".json"), InitialDirectory = Klasor() };
            if (d.ShowDialog(this) == DialogResult.OK) File.WriteAllText(d.FileName, JsonSerializer.Serialize(Oku(), new JsonSerializerOptions { WriteIndented = true }));
        }

        private async void GirdiAc()
        {
            using var d = new OpenFileDialog { Filter = "Merdiven girdisi (*.json)|*.json" };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var g = JsonSerializer.Deserialize<MerdivenGirdi>(File.ReadAllText(d.FileName));
                FormaYaz(g);
                if (File.Exists(g.DwgYolu)) await DwgYukle(g.DwgYolu); else await Hesapla();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Girdi", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        internal void TestAta(string atamalar) { var g = Oku(); Program.Ata(g, atamalar); FormaYaz(g); }
        internal void TestSec(string ad)
        {
            ElemanSec(ad);
            // test: MER_SEC_KOMBO="Sutun=4;Sira=3;Cap=20" seçimleri panelde yapar
            foreach (var kv in (Environment.GetEnvironmentVariable("MER_SEC_KOMBO") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
            { var p = kv.Split('='); if (_selKutu.TryGetValue(p[0], out var c) && c is ComboBox cb) cb.SelectedItem = p[1]; }
        }
    }
}
