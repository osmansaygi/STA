using System;
using System.Drawing;
using System.Windows.Forms;
using Beykent.Monolit.Girdi;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ST4PlanIdCiz
{
    /// <summary>Temel/Kalıp planı ve kalıp denemeleri için 1/50 – 1/100 seçimi. Son seçim komut başına korunur.</summary>
    internal sealed class PlanOlcekForm : Beykent.Monolit.MonolitForm
    {
        private readonly SegmentSecim _olcek;
        private readonly CheckBox _chkHerKat;
        private bool Yuz => _olcek.Secili == 1;
        private bool HerKatAyri => _chkHerKat != null && _chkHerKat.Checked;

        /// <summary>Kalıp planı formlarındaki "benzer katları da çiz" seçimi (kayıt: HerKatAyri; varsayılan kapalı = benzer katlar birleşir).</summary>
        internal static bool HerKatAyriKayitli(string anahtar) => PlanFormSettings.Load(anahtar).Bool("HerKatAyri", false);

        /// <summary>Kalıp planları: ölçek + "benzer katları da çiz (her katı ayrı çiz)" seçimi.</summary>
        internal static bool TrySorKalip(string anahtar, string baslik, string ipucu, out bool yuz, out bool herKatAyri)
        {
            yuz = false; herKatAyri = false;
            using (var form = new PlanOlcekForm(anahtar, baslik, ipucu, katSecimi: true))
            {
                if (AcApp.ShowModalDialog(form) != DialogResult.OK) return false;
                yuz = form.Yuz;
                herKatAyri = form.HerKatAyri;
                return true;
            }
        }

        /// <param name="anahtar">PlanFormSettings bölümü (komut başına ayrı hatırlanır).</param>
        internal static bool TrySor(string anahtar, string baslik, string ipucu, out bool yuz)
        {
            yuz = false;
            using (var form = new PlanOlcekForm(anahtar, baslik, ipucu))
            {
                if (AcApp.ShowModalDialog(form) != DialogResult.OK) return false;
                yuz = form.Yuz;
                return true;
            }
        }

        private PlanOlcekForm(string anahtar, string baslik, string ipucu, bool katSecimi = false)
        {
            bool sonYuz = PlanFormSettings.Load(anahtar).Bool("Olcek100", false);
            Text = baslik;
            ClientSize = new Size(360, 170);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;

            // Plan ölçeği segment seçimi (kayıt anahtarı ve anlamı aynı: Olcek100). Plan 1/100 ayrı çizim
            // yoludur (×2 büyütme değil), bu yüzden etiket "1/100 pafta (×2)" değil düz "1/100".
            _olcek = new SegmentSecim("1/50", "1/100") { Secili = sonYuz ? 1 : 0 };
            var draw = new Button { Text = "Çiz", Left = 160, Top = 120, Width = 90, Height = 30 };
            var cancel = new Button { Text = "İptal", Left = 258, Top = 120, Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
            if (katSecimi)
            {
                _chkHerKat = new CheckBox
                {
                    Text = "Benzer katları da çiz (her katı ayrı çiz)",
                    AutoSize = true,
                    ForeColor = Beykent.Monolit.StandardFormTheme.Text,
                    BackColor = Color.Transparent,
                    Checked = HerKatAyriKayitli(anahtar)
                };
                Controls.Add(_chkHerKat);
            }
            draw.Click += (s, e) =>
            {
                var kayit = PlanFormSettings.Load(anahtar).Set("Olcek100", Yuz);
                if (_chkHerKat != null) kayit = kayit.Set("HerKatAyri", HerKatAyri);
                kayit.Save();
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.AddRange(new Control[] { draw, cancel });
            AcceptButton = draw;
            CancelButton = cancel;

            var ui = BeginCompact(300);
            ui.Section("Ölçek").Control(_olcek);
            if (_chkHerKat != null)
            {
                ui.Section("Katlar").Options(_chkHerKat);
                ui.Tip(_chkHerKat, "İşaretsiz: aynı kalıplı katlar tek planda çizilir (BENZER KATLAR satırıyla).\nİşaretli: her kat kendi planı ve antetiyle ayrı çizilir.");
            }
            if (!string.IsNullOrEmpty(ipucu)) ui.Section(null).Hint(ipucu);
            ui.Footer(draw, cancel);
            ui.Finish();
        }
    }
}
