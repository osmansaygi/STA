using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Beykent.Monolit.Girdi;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KALIPDUZELT: elle düzeltilen kalıp planı (Kalıp Deneme 2) için ST4 dosyası ve ölçek. Düzeltmeler (kat sınırı,
    /// merdiven, boşluk) çizimden okunur; formda yalnız donatıyı yenileme vardır. ST4 dosyası ve ölçek hatırlanır.
    /// </summary>
    internal sealed class KalipDuzeltForm : Beykent.Monolit.MonolitForm
    {
        private const string Anahtar = "kalipduzelt";
        private readonly SegmentSecim _olcek;
        private readonly Label _lblSt4;
        private string _st4;
        private string _kaynak;
        private readonly string _dwg;

        internal string St4Yolu => _st4;
        internal bool Yuz => _olcek.Secili == 1;

        internal static bool OlcekYuzKayitli() =>
            PlanFormSettings.Load(Anahtar).Bool("Olcek100", PlanFormSettings.Load("deneme2olcek").Bool("Olcek100", false));

        /// <summary>"Donatıyı yenile" seçilirse true.</summary>
        internal static bool TrySor(string dwgYolu, out string st4, out bool yuz)
        {
            st4 = null; yuz = false;
            using (var f = new KalipDuzeltForm(dwgYolu))
            {
                DialogResult dr;
                try { dr = AcApp.ShowModalDialog(f); }
                catch { dr = f.ShowDialog(); }
                if (dr != DialogResult.OK) return false;
                st4 = f.St4Yolu;
                yuz = f.Yuz;
                return true;
            }
        }

        private KalipDuzeltForm(string dwgYolu)
        {
            Text = "Kalıp Düzelt";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;
            ClientSize = new Size(440, 360);

            _dwg = dwgYolu;
            KalipDuzeltSt4.Sonuc bulunan = KalipDuzeltSt4.Bul(dwgYolu);
            _st4 = bulunan.Yol;
            _kaynak = bulunan.Kaynak;
            _olcek = new SegmentSecim("1/50", "1/100") { Secili = OlcekYuzKayitli() ? 1 : 0 };
            _lblSt4 = new Label
            {
                AutoSize = false,
                Size = new Size(400, 50),
                ForeColor = Beykent.Monolit.StandardFormTheme.Text,
                BackColor = Color.Transparent
            };
            St4Yaz();
            var btnSt4 = new Button { Text = "ST4 dosyası seç…" };
            btnSt4.Click += (s, e) =>
            {
                using (var ofd = new OpenFileDialog())
                {
                    ofd.Title = "Kalıp planının ST4 dosyası";
                    ofd.Filter = "ST4 Dosyalari (*.st4)|*.st4|Tum Dosyalar (*.*)|*.*";
                    try
                    {
                        if (!string.IsNullOrEmpty(_st4) && File.Exists(_st4))
                        {
                            ofd.InitialDirectory = Path.GetDirectoryName(_st4);
                            ofd.FileName = Path.GetFileName(_st4);
                        }
                    }
                    catch { }
                    if (ofd.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(ofd.FileName)) return;
                    _st4 = ofd.FileName;
                    _kaynak = "bu çizim için seçtiğiniz";
                    RememberedFilePrompt.Remember(RememberedFilePrompt.KindSt4, _st4);
                    KalipDuzeltSt4.SeciliYaz(_dwg, _st4);
                    St4Yaz();
                }
            };

            var btnDonati = new Button { Text = "Donatıyı yenile" };
            btnDonati.Click += (s, e) =>
            {
                if (string.IsNullOrEmpty(_st4) || !File.Exists(_st4))
                {
                    MessageBox.Show(this, "Önce kalıp planının ST4 dosyasını seçin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                PlanFormSettings.Load(Anahtar).Set("Olcek100", Yuz).Save();
                RememberedFilePrompt.Remember(RememberedFilePrompt.KindSt4, _st4);
                DialogResult = DialogResult.OK;
                Close();
            };
            var btnKapat = new Button { Text = "Kapat", Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { _lblSt4, btnSt4, btnDonati, btnKapat });
            AcceptButton = btnDonati;
            CancelButton = btnKapat;

            var ui = BeginCompact(420);
            ui.Section("Döşeme donatısını düzeltilmiş plana göre yeniden çiz")
                .Control(_lblSt4, 52)
                .Actions(btnSt4)
                .Field("Plan ölçeği", _olcek)
                .Hint("Planı her zamanki gibi düzeltin: kat sınırı ve merdiven çevresi DOSEME SINIRI, rıhtlar MERDIVEN, şaft KALIP BOSLUK katmanında. Ayrıca işaretleme gerekmez.")
                .Hint("Donatıyı yenile'den sonra donatılı kat planını pencereyle seçin: eski döşeme donatısı silinir, ST4/DMX donatısı yeni hale göre çizilir. Sınır belirgin büyüdüyse ST4'ü de güncelleyin.");
            ui.Footer(btnDonati, btnKapat);
            ui.Finish();
        }

        private void St4Yaz()
        {
            _lblSt4.Text = string.IsNullOrEmpty(_st4) ? "ST4 dosyası bulunamadı; seçin."
                : (File.Exists(_st4) ? "ST4" + (string.IsNullOrEmpty(_kaynak) ? "" : " (" + _kaynak + ")") + ": " + _st4 : "ST4 bulunamadı: " + _st4);
        }
    }
}
