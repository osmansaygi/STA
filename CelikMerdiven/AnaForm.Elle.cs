using System.Globalization;
using CelikCati;

namespace CelikMerdiven
{
    /// <summary>
    /// Eleman bazında elle ayar: plan önizlemesinde tıklanan ya da sonuç tablosunda seçilen elemanın (kiriş, kolon, mesnet)
    /// kesiti, mesnet tipi, levha ve ankraj değerleri yalnız o eleman için değiştirilir. Boş alan = program seçer.
    /// </summary>
    public sealed partial class AnaForm
    {
        private readonly Dictionary<string, ElemanAyar> _elle = new();
        private string _secili;
        private Panel _planPanel;
        private readonly Label _selBaslik = new() { AutoSize = true, MaximumSize = new Size(290, 0), Font = new Font("Segoe UI", 10f, FontStyle.Bold), Margin = new Padding(2, 2, 2, 4) };
        private readonly Label _selBilgi = new() { AutoSize = true, MaximumSize = new Size(290, 0), ForeColor = Color.FromArgb(70, 75, 85), Margin = new Padding(2, 0, 2, 6) };
        private readonly TableLayoutPanel _selAlan = new() { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Top, Padding = new Padding(0, 2, 0, 2) };
        private readonly Dictionary<string, Control> _selKutu = new();
        private readonly Label _selBilgiEk = new() { AutoSize = true, MaximumSize = new Size(290, 0), ForeColor = Color.FromArgb(38, 99, 184), Font = new Font("Segoe UI", 8.25f), Margin = new Padding(2, 2, 2, 4) };
        private readonly FlowLayoutPanel _selDugme = new() { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Dock = DockStyle.Top };
        private const string Genel = "(genel ayar)";

        private Control ElleKur()
        {
            var sag = new Panel { Dock = DockStyle.Right, Width = 320, AutoScroll = true, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(8) };
            var akis = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            akis.Controls.Add(new Label { Text = "SEÇİLİ ELEMAN (ELLE AYAR)", AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(38, 99, 184), Margin = new Padding(2, 4, 2, 6) });
            akis.Controls.Add(_selBaslik); akis.Controls.Add(_selBilgi);
            _selAlan.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160)); _selAlan.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            akis.Controls.Add(_selAlan);
            akis.Controls.Add(_selBilgiEk);
            akis.Controls.Add(_selDugme);
            Button D(string m, EventHandler e) { var b = new Button { Text = m, Width = 290, Height = 30, FlatStyle = FlatStyle.System, Margin = new Padding(2, 3, 2, 3) }; b.Click += e; _selDugme.Controls.Add(b); return b; }
            D("Uygula (yalnız bu eleman)", (s, e) => ElleUygula()).Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            D("Programa bırak (bu elemanın elle ayarını sil)", (s, e) => { if (_secili != null && _elle.Remove(_secili)) Degisti(); ElleGoster(); });
            D("Tüm elle değişiklikleri sil", (s, e) =>
            {
                if (_elle.Count == 0) return;
                if (MessageBox.Show(this, $"{_elle.Count} elemanın elle ayarı silinecek ({string.Join(", ", _elle.Keys)}). Devam edilsin mi?", "Elle ayarlar", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                _elle.Clear(); Degisti(); ElleGoster();
            });
            akis.Controls.Add(new Label
            {
                Text = "Plan sekmesinde bir kirişe, kolona ya da mesnede (M, A) tıklayın veya alttaki tablodan seçin. Boş bırakılan alanı program seçer; "
                     + "girdiğiniz değer yalnız bu eleman için kullanılır ve hesapta kontrol edilir. Elle ayarlı elemanlar tabloda ✎ ile, planda mavi işaretle görünür.",
                AutoSize = true, MaximumSize = new Size(290, 0), ForeColor = Color.FromArgb(95, 100, 110), Font = new Font("Segoe UI", 8.25f, FontStyle.Italic), Margin = new Padding(2, 8, 2, 2)
            });
            sag.Controls.Add(akis);
            ElleGoster();
            return sag;
        }

        private enum SecTur { Yok, Hat, Kolon, Mesnet }

        private (SecTur Tur, Hat H, KolonB K, Dugum D) Bul(string ad)
        {
            var m = _hesap?.M;
            if (m == null || ad == null) return (SecTur.Yok, null, null, null);
            var h = m.Hatlar.FirstOrDefault(x => x.Ad == ad); if (h != null) return (SecTur.Hat, h, null, null);
            var k = m.Kolonlar.FirstOrDefault(x => x.Ad == ad); if (k != null) return (SecTur.Kolon, null, k, k.Alt);
            var d = m.Dugumler.FirstOrDefault(x => x.Mesnet != null && x.Ad == ad); if (d != null) return (SecTur.Mesnet, null, null, d);
            return (SecTur.Yok, null, null, null);
        }

        private void ElemanSec(string ad)
        {
            if (ad == _secili) return;
            _secili = ad; ElleGoster(); _planPanel?.Invalidate();
            // tabloda da seç
            foreach (ListViewItem it in _sonuc.Items) if (it.Tag as string == ad && !it.Selected) { it.Selected = true; it.EnsureVisible(); break; }
        }

        private static string S(double? v) => v?.ToString("0.###", CultureInfo.GetCultureInfo("tr-TR")) ?? "";

        /// <summary>Seçili elemanın alanlarını kurar: elle değer kutuda, programın seçtiği değer soluk ipucu olarak.</summary>
        private void ElleGoster()
        {
            _selAlan.SuspendLayout(); _selAlan.Controls.Clear(); _selAlan.RowStyles.Clear(); _selKutu.Clear(); _selBilgiEk.Text = "";
            var (tur, h, k, d) = Bul(_secili);
            _selDugme.Visible = tur != SecTur.Yok;
            if (tur == SecTur.Yok)
            {
                _selBaslik.Text = _secili == null ? "Eleman seçilmedi" : $"{_secili} bulunamadı";
                _selBilgi.Text = _elle.Count > 0 ? "Elle ayarlı elemanlar: " + string.Join(", ", _elle.Keys) : "Elle ayarlı eleman yok.";
                _selAlan.ResumeLayout(); return;
            }
            _elle.TryGetValue(_secili, out var ea); ea ??= new ElemanAyar();
            var sonuc = _hesap.Tumu.FirstOrDefault(s => s.Anahtar == _secili)
                     ?? (d != null ? _hesap.MesnetGruplari.FirstOrDefault(q => q.Dugumler.Contains(d))?.S : null);
            string durum = sonuc == null ? "" : $"\r\n{sonuc.Ad}\r\nOran {sonuc.Oran.ToString("0.00", Tr)} – {(sonuc.Yeterli ? "YETERLİ" : "YETERSİZ")} ({sonuc.Belirleyici?.Ad})";
            var kutular = Kesit.Kutular.Where(x => x.H >= 60 && x.Tw >= 3).Select(x => x.Ad).Concat(Kesit.Upnler.Select(x => x.Ad)).ToArray();
            if (tur == SecTur.Hat)
            {
                _selBaslik.Text = $"{h.Ad} – {(h.Egimli ? "limonluk kirişi" : "sahanlık kirişi")}";
                _selBilgi.Text = $"Şu anki kesit: {h.K.Ad}" + (h.ElleKesit ? " (elle)" : " (genel)") + durum;
                Kombo("Kesit", "Profil", new[] { Genel }.Concat(kutular), string.IsNullOrWhiteSpace(ea.Profil) ? Genel : ea.Profil, true);
            }
            else
            {
                var z = _hesap.Duzen(d);
                var gr = _hesap.MesnetGruplari.FirstOrDefault(q => q.Dugumler.Contains(d));
                if (tur == SecTur.Kolon)
                {
                    _selBaslik.Text = $"{k.Ad} – kolon ve kolon ayağı";
                    _selBilgi.Text = $"Kolon {k.K.Ad}; ayak {z.Tanim}" + durum;
                    Kombo("Kolon kesiti", "Profil", new[] { Genel }.Concat(Kesit.Kutular.Where(x => x.H == x.B && x.Tw >= 3).Select(x => x.Ad)), string.IsNullOrWhiteSpace(ea.Profil) ? Genel : ea.Profil, true);
                }
                else
                {
                    string tn = d.Mesnet switch { "Betonarme" => "betonarme mesnet (alın levhası)", "Döşeme" => "döşeme mesnedi (limonluk kirişi ayağı)", _ => d.Mesnet };
                    _selBaslik.Text = $"{d.Ad} – {tn}";
                    _selBilgi.Text = $"Şu an: {z.Tanim} ({z.Nx} sütun × {z.Ny} sıra), {(d.Ankastre ? "ankastre" : "mafsallı")}" + $"\r\nOrta açıklık Sx = {z.Sx:0} mm (profile göre otomatik)"
                                   + (gr != null && gr.Dugumler.Count > 1 ? $"\r\nAynı düzen: {string.Join(", ", gr.Dugumler.Select(q => q.Ad))} — burada değiştirirseniz yalnız {d.Ad} ayrılır." : "") + durum;
                }
                Kombo("Mesnet tipi", "Ankastre", new[] { Genel, "Mafsallı", "Ankastre" }, ea.Ankastre == null ? Genel : ea.Ankastre.Value ? "Ankastre" : "Mafsallı", false);
                Kutu("Levha eni B (mm)", "LevhaB", ea.LevhaB, z.B);
                Kutu("Levha boyu L (mm)", "LevhaL", ea.LevhaL, z.L);
                Kutu("Levha kalınlığı (mm)", "LevhaT", ea.LevhaT, z.T);
                Kombo("Ankraj çapı (mm)", "Cap", new[] { "", "10", "12", "16", "20", "24", "27", "30" }, S(ea.Cap), false, z.D.ToString("0"));
                Kombo("Sütun sayısı", "Sutun", new[] { "", "2", "4" }, ea.Sutun?.ToString() ?? "", false, z.Nx.ToString());
                Kombo("Sıra sayısı", "Sira", new[] { "", "2", "3", "4", "5", "6", "7", "8" }, ea.Sira?.ToString() ?? "", false, z.Ny.ToString());
                Kutu("Dış sütun aralığı Sx2", "AralikX", ea.AralikX, z.Nx > 2 ? z.Sx2 : Math.Ceiling(6 * z.D / 10) * 10);
                Kutu("Sıra aralığı Sy (mm)", "AralikY", ea.AralikY, z.Sy);
                Kutu("Gömme derinliği hef (mm)", "Hef", ea.Hef, z.Hef);
                // çap / sütun / sıra değişince levha ve aralıklar önerilen değerlerle dolar (üzerine yazılabilir)
                var prf = _hesap.MesnetProfili(d); var zz = z; var tr = d.Mesnet;
                foreach (var ad in new[] { "Cap", "Sutun", "Sira" }) ((ComboBox)_selKutu[ad]).SelectedIndexChanged += (s, e) => OtoDoldur(prf, tr, zz);
            }
            _selAlan.ResumeLayout();
        }

        /// <summary>Seçilen çap / sütun / sıra (seçilmemişse programın) için levha eni, boyu, dış sütun ve sıra aralığını kutulara yazar.</summary>
        private void OtoDoldur(Kesit profil, string tur, AnkrajDuzeni z)
        {
            int Sec(string ad, int prog) { var c = (ComboBox)_selKutu[ad]; return c.SelectedIndex > 0 && int.TryParse(c.Text, out var v) ? v : prog; }
            var cc = (ComboBox)_selKutu["Cap"]; double d = cc.SelectedIndex > 0 && double.TryParse(cc.Text, out var dv) ? dv : z.D;
            int nx = Sec("Sutun", z.Nx), ny = Sec("Sira", z.Ny);
            double hK = tur == "Betonarme" ? _hesap.M.A.BetonKirisBoyut().H * 1000 : 0;
            var o = MerdivenHesap.OnerilenOlculer(profil, tur, d, nx, ny, hK);
            void Yaz(string ad, double v) { var t = (TextBox)_selKutu[ad]; t.Text = v.ToString("0", Tr); t.BackColor = Color.FromArgb(232, 244, 255); }
            Yaz("LevhaB", o.B); Yaz("LevhaL", o.L); Yaz("AralikY", o.Sy);
            if (nx > 2) Yaz("AralikX", o.Sx2); else { var t = (TextBox)_selKutu["AralikX"]; t.Text = ""; t.BackColor = SystemColors.Window; }
            _selBilgiEk.Text = $"Önerilen: orta açıklık Sx = {o.Sx:0} mm (kesitten), levha {o.B:0}×{o.L:0} mm. Değerleri değiştirebilirsiniz; \"Uygula\" ile hesaplanır.";
            if (tur == "Betonarme")
            {
                double cMin = Math.Max(6 * d, 80); int nMax = (int)Math.Floor((hK - 2 * cMin) / (6 * d)) + 1;
                _selBilgiEk.Text += $"\r\nKiriş {hK:0} mm: ankrajlar kiriş üstünden ve altından en az {cMin:0} mm uzakta (6d); bu çapla en çok {nMax} sıra sığar.";
                if (ny > nMax) _selBilgiEk.ForeColor = Color.FromArgb(190, 40, 40); else _selBilgiEk.ForeColor = Color.FromArgb(38, 99, 184);
            }
        }

        private void Etiket(string m) => _selAlan.Controls.Add(new Label { Text = m, AutoSize = false, Width = 158, Height = 25, TextAlign = ContentAlignment.MiddleLeft });

        private void Kutu(string etiket, string ad, double? deger, double program)
        {
            Etiket(etiket);
            var t = new TextBox { Width = 128, Text = S(deger), PlaceholderText = $"program: {program.ToString("0.#", Tr)}" };
            if (deger != null) t.BackColor = Color.FromArgb(255, 246, 214);
            _selAlan.Controls.Add(t); _selKutu[ad] = t;
        }

        private void Kombo(string etiket, string ad, IEnumerable<string> liste, string secili, bool yazilabilir, string program = null)
        {
            Etiket(etiket);
            var c = new ComboBox { Width = 128, DropDownStyle = yazilabilir ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList, DropDownHeight = 400 };
            var l = liste.ToList(); if (program != null) l[0] = $"(program: {program})";
            c.Items.AddRange(l.Cast<object>().ToArray());
            int i = l.IndexOf(secili);
            if (i >= 0) c.SelectedIndex = i; else if (yazilabilir) c.Text = secili; else c.SelectedIndex = 0;
            if (c.SelectedIndex > 0 || (yazilabilir && secili != Genel)) c.BackColor = Color.FromArgb(255, 246, 214);
            _selAlan.Controls.Add(c); _selKutu[ad] = c;
        }

        private void ElleUygula()
        {
            if (_secili == null) return;
            var (tur, _, _, _) = Bul(_secili);
            if (tur == SecTur.Yok) return;
            var ea = new ElemanAyar();
            double? Sayi(string ad)
            {
                if (!_selKutu.TryGetValue(ad, out var c)) return null;
                var m = (c is ComboBox cb && cb.SelectedIndex == 0 && cb.DropDownStyle == ComboBoxStyle.DropDownList ? "" : c.Text).Trim();
                if (m.Length == 0) return null;
                if (double.TryParse(m.Replace('.', ','), NumberStyles.Float, Tr, out var v) && v > 0) return v;
                throw new FormatException($"{ad}: '{m}' sayı değil.");
            }
            try
            {
                if (_selKutu.TryGetValue("Profil", out var pc))
                {
                    string pr = pc.Text.Trim();
                    if (pr.Length > 0 && pr != Genel)
                    {
                        if (Kesit.Bul(pr) == null) throw new FormatException($"Kesit tanınmadı: {pr} (ör. RH300x100x10, 300x100x10, UPN200).");
                        ea.Profil = pr;
                    }
                }
                if (_selKutu.TryGetValue("Ankastre", out var ac) && ac is ComboBox acb && acb.SelectedIndex > 0) ea.Ankastre = acb.SelectedIndex == 2;
                ea.LevhaB = Sayi("LevhaB"); ea.LevhaL = Sayi("LevhaL"); ea.LevhaT = Sayi("LevhaT"); ea.Cap = Sayi("Cap");
                ea.Sutun = Sayi("Sutun") is double sx ? (int)sx : null; ea.Sira = Sayi("Sira") is double sy ? (int)sy : null;
                ea.AralikX = Sayi("AralikX"); ea.AralikY = Sayi("AralikY"); ea.Hef = Sayi("Hef");
            }
            catch (FormatException ex) { MessageBox.Show(this, ex.Message, "Elle ayar", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (ea.Bos) _elle.Remove(_secili); else _elle[_secili] = ea;
            Degisti();
        }

        // ------------------------------------------------------------------ plan önizlemesinde seçim
        private RectangleF PlanAlani(Panel pn) => new(30, 20, pn.Width - 60, pn.Height - 40);
        private const double PlanOlcek = 200;   // CizimUret.S25: 1 m = 200 çizim birimi

        private void PlanTikla(Panel pn, Point p)
        {
            if (_pafta == null || _hesap == null) return;
            var don = CizimGdi.Donusum(PlanAlani(pn), _pafta.Gorunusler["plan"]);
            if (don == null) return;
            var (wx, wy) = don.Value.Geri(p);
            var q = new P2(wx / PlanOlcek, wy / PlanOlcek);
            // ekranda ~14 piksel tolerans (modele çevrilmiş)
            var p2 = don.Value.Geri(new PointF(p.X + 14, p.Y));
            double tol = Math.Max(Math.Abs(p2.X - wx) / PlanOlcek, 0.08);
            var m = _hesap.M;
            string en = null; double enD = double.MaxValue;
            foreach (var d in m.Dugumler.Where(x => x.Mesnet is "Betonarme" or "Döşeme")) { double u = d.P.Plan.Uzaklik(q); if (u < tol * 1.6 && u < enD) { enD = u; en = d.Ad; } }
            foreach (var k in m.Kolonlar) { double u = k.P.Uzaklik(q); if (u < tol * 1.6 && u < enD) { enD = u; en = k.Ad; } }
            if (en == null)
                foreach (var h in m.Hatlar) { double u = h.Eksen.Yakin(q).D; if (u < h.B / 2 + tol && u < enD) { enD = u; en = h.Ad; } }
            if (en != null) ElemanSec(en);
        }

        private void SecimCiz(Graphics g, Panel pn, Cizim c)
        {
            if (_hesap == null) return;
            var don = CizimGdi.Donusum(PlanAlani(pn), c);
            if (don == null) return;
            PointF P(P2 p) => don.Value.Ileri(p.X * PlanOlcek, p.Y * PlanOlcek);
            var m = _hesap.M;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var elleK = new SolidBrush(Color.FromArgb(200, 38, 99, 184));
            void Isaret(P2 p) { var a = P(p); g.FillEllipse(elleK, a.X - 5, a.Y - 5, 10, 10); }
            foreach (var key in _elle.Keys)
            {
                var (tur, h, k, d) = Bul(key);
                if (tur == SecTur.Hat) Isaret(h.Eksen.Nokta(0.5)); else if (tur == SecTur.Kolon) Isaret(k.P); else if (tur == SecTur.Mesnet) Isaret(d.P.Plan);
            }
            var (st, sh, sk, sd) = Bul(_secili);
            using var kalem = new Pen(Color.FromArgb(170, 255, 120, 0), 7f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
            if (st == SecTur.Hat) g.DrawLine(kalem, P(sh.Eksen.A), P(sh.Eksen.B));
            else if (st != SecTur.Yok) { var a = P(st == SecTur.Kolon ? sk.P : sd.P.Plan); g.DrawEllipse(kalem, a.X - 13, a.Y - 13, 26, 26); }
        }
    }
}
