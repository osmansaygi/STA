using System.Globalization;

namespace IstinatDuvari
{
    /// <summary>Plan DWG katman seçimi: hangi katman hangi yükseklikte duvar, hangisi parsel sınırı; çizim biriminin metre karşılığı.</summary>
    internal sealed class PlanPenceresi : Form
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private readonly DataGridView _tablo = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.CellSelect };
        private readonly TextBox _birim = new() { Width = 110 };
        private readonly Label _toplam = new() { AutoSize = true, Padding = new Padding(10, 6, 0, 0) };
        private readonly List<PlanKatman> _k;
        public PlanVeri Sonuc { get; private set; }

        public PlanPenceresi(string dosya, List<PlanKatman> k, double birim)
        {
            _k = k;
            Text = "Plan DWG — istinat duvarı katmanları"; Width = 860; Height = 620; StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 9f);
            var ust = new Label
            {
                Dock = DockStyle.Top, Height = 54, Padding = new Padding(8, 6, 8, 0),
                Text = "Duvar katmanlarına görünen yüksekliği (ön zeminden duvar tepesine, m) yazın; \"3m_ist\" gibi adlardan otomatik dolduruldu. " +
                       "Parsel / arsa sınırı katmanlarını \"Bağlam\" olarak işaretleyin (paftadaki vaziyet planında çizilir).",
            };
            var birimPn = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(6, 4, 6, 0) };
            birimPn.Controls.Add(new Label { Text = "1 çizim birimi =", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            _birim.Text = birim.ToString("0.######", Tr); birimPn.Controls.Add(_birim);
            birimPn.Controls.Add(new Label { Text = "m", AutoSize = true, Padding = new Padding(0, 6, 8, 0) });
            foreach (var (ad, v) in new[] { ("m", 1.0), ("cm", 0.01), ("mm", 0.001) })
            {
                var b = new Button { Text = ad, Width = 46, Height = 26 }; b.Click += (s, e) => { _birim.Text = v.ToString("0.######", Tr); Guncelle(); }; birimPn.Controls.Add(b);
            }
            birimPn.Controls.Add(_toplam);
            _birim.TextChanged += (s, e) => Guncelle();
            _tablo.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Duvar", FillWeight = 12 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Katman", ReadOnly = true, FillWeight = 40 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Öğe", ReadOnly = true, FillWeight = 10 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Toplam boy (m)", ReadOnly = true, FillWeight = 18 });
            _tablo.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Görünen yükseklik (m)", FillWeight = 20 });
            _tablo.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Bağlam", FillWeight = 12 });
            foreach (var p in k) _tablo.Rows.Add(p.Yuk.HasValue, p.Ad, p.Adet, "", p.Yuk?.ToString("0.##", Tr) ?? "", p.Baglam && !p.Yuk.HasValue);
            _tablo.CellValueChanged += (s, e) => Guncelle();
            _tablo.CurrentCellDirtyStateChanged += (s, e) => { if (_tablo.IsCurrentCellDirty) _tablo.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var tamam = new Button { Text = "Kesitleri oluştur", AutoSize = true, Height = 30 }; var iptal = new Button { Text = "Vazgeç", AutoSize = true, Height = 30, DialogResult = DialogResult.Cancel };
            tamam.Click += (s, e) => Tamam(dosya);
            alt.Controls.Add(tamam); alt.Controls.Add(iptal);
            Controls.Add(_tablo); Controls.Add(birimPn); Controls.Add(ust); Controls.Add(alt);
            AcceptButton = tamam; CancelButton = iptal;
            Guncelle();
        }

        private double Birim() => double.TryParse(_birim.Text.Replace('.', ','), NumberStyles.Float, Tr, out var v) && v > 0 ? v : double.NaN;

        private void Guncelle()
        {
            double b = Birim(); double top = 0;
            for (int i = 0; i < _k.Count; i++)
            {
                _tablo.Rows[i].Cells[3].Value = double.IsNaN(b) ? "" : (_k[i].Boy * b).ToString("N2", Tr);
                if (_tablo.Rows[i].Cells[0].Value is true && !double.IsNaN(b)) top += _k[i].Boy * b;
            }
            _toplam.Text = $"Seçili duvarların toplam boyu: {top.ToString("N1", Tr)} m";
        }

        private void Tamam(string dosya)
        {
            double b = Birim();
            if (double.IsNaN(b)) { MessageBox.Show(this, "Çizim biriminin metre karşılığını girin.", Text); return; }
            var secim = new List<(PlanKatman, double, bool)>();
            for (int i = 0; i < _k.Count; i++)
            {
                var r = _tablo.Rows[i]; bool duvar = r.Cells[0].Value is true, baglam = r.Cells[5].Value is true;
                if (!duvar && !baglam) continue;
                double y = 0;
                if (duvar && !double.TryParse((r.Cells[4].Value?.ToString() ?? "").Replace('.', ','), NumberStyles.Float, Tr, out y))
                { MessageBox.Show(this, $"\"{_k[i].Ad}\" katmanının görünen yüksekliğini girin.", Text); return; }
                secim.Add((_k[i], y, !duvar));
            }
            if (!secim.Any(s => !s.Item3)) { MessageBox.Show(this, "En az bir duvar katmanı seçin.", Text); return; }
            Sonuc = PlanOku.Veri(dosya, secim, b);
            DialogResult = DialogResult.OK;
        }
    }

    /// <summary>Zemin etüdünden okunan değerler: işaretlenenler tüm kesitlere yazılır.</summary>
    internal sealed class ZeminPenceresi : Form
    {
        private readonly ListView _l = new() { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, GridLines = true };
        public List<ZeminDegeri> Secilen { get; } = new();

        public ZeminPenceresi(string dosya, List<ZeminDegeri> d)
        {
            Text = "Zemin etüdü — " + Path.GetFileName(dosya); Width = 1100; Height = 520; StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 9f);
            _l.Columns.Add("Girdi", 230); _l.Columns.Add("Okunan", 140); _l.Columns.Add("Not", 330); _l.Columns.Add("Rapordaki satır", 380);
            foreach (var z in d)
            {
                bool bilgi = string.IsNullOrEmpty(z.Ozellik);
                _l.Items.Add(new ListViewItem(new[] { z.Ad, z.Metin, z.Not ?? "", z.Kaynak }) { Checked = z.Sec && !bilgi, Tag = z, ForeColor = bilgi ? Color.Gray : SystemColors.WindowText });
            }
            _l.ItemCheck += (s, e) => { if (string.IsNullOrEmpty(((ZeminDegeri)_l.Items[e.Index].Tag).Ozellik)) e.NewValue = CheckState.Unchecked; };
            var ust = new Label { Dock = DockStyle.Top, Height = 40, Padding = new Padding(8, 6, 8, 0), Text = d.Count == 0 ? "Raporda tanınan değer bulunamadı." : "İşaretli değerler tüm kesitlerin girdisine yazılır; gri satırlar yalnız bilgidir. Rapordaki φ ve γ doğal zemine aittir: duvar arkası seçilmiş dolgu ile doldurulacaksa \"Dolgu\" satırlarını işaretlemeyin." };
            var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var tamam = new Button { Text = "Forma yaz", AutoSize = true, Height = 30 }; var iptal = new Button { Text = "Vazgeç", AutoSize = true, Height = 30, DialogResult = DialogResult.Cancel };
            tamam.Click += (s, e) => { foreach (ListViewItem it in _l.Items) if (it.Checked) Secilen.Add((ZeminDegeri)it.Tag); DialogResult = DialogResult.OK; };
            alt.Controls.Add(tamam); alt.Controls.Add(iptal);
            Controls.Add(_l); Controls.Add(ust); Controls.Add(alt);
            CancelButton = iptal;
        }
    }

    /// <summary>Hesapta kullanılacak donatı çaplarının seçimi.</summary>
    internal sealed class CapPenceresi : Form
    {
        private readonly List<CheckBox> _kutu = new();
        public string Sonuc { get; private set; }

        public CapPenceresi(string secili)
        {
            Text = "Hesapta kullanılacak çaplar"; Width = 470; Height = 340; StartPosition = FormStartPosition.CenterParent; Font = new Font("Segoe UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            var sec = new HashSet<int>(new DuvarGirdi { CapListesi = secili }.KullanilanCaplar);
            var ust = new Label { Dock = DockStyle.Top, Height = 92, Padding = new Padding(10, 8, 10, 0),
                Text = "Ana, dağıtma ve boyuna donatılar yalnız işaretli çaplardan seçilir (en az alan veren çap / aralık).\n" +
                       "Aralık kuralları: aralıklar tam sayı ve en az 8 cm (8, 10, 12, 15, 20, 25, 30 cm); karşılıklı yüzler (gövde arka / ön, temel alt / üst) aynı aralıkta ya da biri diğerinin iki katı (ör. 10 / 20). Çirozlar bu ortak ızgaradaki çubuklara denk gelir." };
            var orta = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10, 4, 10, 0) };
            foreach (int c in DuvarHesap.TumCaplar)
            {
                var k = new CheckBox { Text = "ø" + c, Checked = sec.Contains(c), Width = 64, Tag = c };
                _kutu.Add(k); orta.Controls.Add(k);
            }
            var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var tamam = new Button { Text = "Tamam", AutoSize = true, Height = 30 }; var iptal = new Button { Text = "Vazgeç", AutoSize = true, Height = 30, DialogResult = DialogResult.Cancel };
            var olagan = new Button { Text = "Olağan (12 – 32)", AutoSize = true, Height = 30 };
            olagan.Click += (s, e) => { foreach (var k in _kutu) k.Checked = (int)k.Tag >= 12; };
            tamam.Click += (s, e) =>
            {
                var l = _kutu.Where(k => k.Checked).Select(k => (int)k.Tag).ToList();
                if (l.Count < 2) { MessageBox.Show(this, "En az iki çap seçin.", Text); return; }
                if (l.Max() < 16) { MessageBox.Show(this, "En az bir çap 16 mm ya da daha büyük olmalı (ana donatı).", Text); return; }
                Sonuc = string.Join(",", l); DialogResult = DialogResult.OK;
            };
            alt.Controls.Add(tamam); alt.Controls.Add(iptal); alt.Controls.Add(olagan);
            Controls.Add(orta); Controls.Add(ust); Controls.Add(alt);
            AcceptButton = tamam; CancelButton = iptal;
        }
    }

    /// <summary>Basit değer sorma penceresi.</summary>
    internal static class Sor
    {
        public static string[] Degerler(IWin32Window sahip, string baslik, params (string Etiket, string Deger)[] alanlar)
        {
            using var f = new Form { Text = baslik, Width = 420, Height = 110 + alanlar.Length * 34, StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, Font = new Font("Segoe UI", 9f) };
            var kutular = new List<TextBox>();
            for (int i = 0; i < alanlar.Length; i++)
            {
                f.Controls.Add(new Label { Text = alanlar[i].Etiket, Left = 12, Top = 16 + i * 34, Width = 210 });
                var t = new TextBox { Left = 228, Top = 12 + i * 34, Width = 160, Text = alanlar[i].Deger }; f.Controls.Add(t); kutular.Add(t);
            }
            var ok = new Button { Text = "Tamam", Left = 228, Top = 20 + alanlar.Length * 34, Width = 76, DialogResult = DialogResult.OK };
            var ip = new Button { Text = "Vazgeç", Left = 312, Top = 20 + alanlar.Length * 34, Width = 76, DialogResult = DialogResult.Cancel };
            f.Controls.Add(ok); f.Controls.Add(ip); f.AcceptButton = ok; f.CancelButton = ip;
            return f.ShowDialog(sahip) == DialogResult.OK ? kutular.Select(k => k.Text).ToArray() : null;
        }
    }
}
