using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using SdFont = System.Drawing.Font;

namespace ST4PlanIdCiz
{
    /// <summary>GPRDOSEMEDEGISTIR: döşeme donatısı ikinci (kirişli) çözümden alınacak katların seçimi.</summary>
    internal sealed class GprDosemeDegistirForm : Beykent.Monolit.MonolitForm
    {
        internal sealed class Satir
        {
            public string Kat;      // "2B", "B", "Z", "1"
            public string Ad;       // ST4 kat adı (bilinmiyorsa boş)
            public int AnaAdet;     // mantar GPR'deki döşeme sayısı
            public int IkinciAdet;  // kirişli GPR'deki döşeme sayısı
            public override string ToString()
            {
                string ad = string.IsNullOrWhiteSpace(Ad) ? "" : "  " + Ad;
                return string.Format("D{0}-{1}   (mantar {2} → kirişli {3} döşeme)", Kat, ad, AnaAdet, IkinciAdet);
            }
        }

        private readonly CheckedListBox _liste;
        private readonly List<Satir> _satirlar;

        public List<string> SeciliKatlar =>
            _liste.CheckedIndices.Cast<int>().Select(i => _satirlar[i].Kat).ToList();

        private GprDosemeDegistirForm(List<Satir> satirlar, string anaAd, string ikinciAd)
        {
            _satirlar = satirlar;
            Text = "GPR Döşeme Değiştir";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;
            Font = new SdFont("Segoe UI", 8.5f);
            KeyPreview = true;
            DialogResult = DialogResult.Cancel;

            var lblDosya = new Label
            {
                Text = "Değişecek (mantar): " + anaAd + "\nDonatının alınacağı (kirişli): " + ikinciAd,
                AutoSize = false,
                Size = new Size(380, 34),
                ForeColor = Beykent.Monolit.StandardFormTheme.TextMuted,
                BackColor = Color.Transparent
            };
            _liste = new CheckedListBox
            {
                CheckOnClick = true,
                IntegralHeight = false,
                Size = new Size(380, Math.Min(260, 20 + 17 * Math.Max(3, satirlar.Count))),
                BackColor = Beykent.Monolit.StandardFormTheme.InputBg,
                ForeColor = Beykent.Monolit.StandardFormTheme.Text,
                BorderStyle = BorderStyle.FixedSingle
            };
            foreach (var s in satirlar) _liste.Items.Add(s, false);

            var btnOk = MkBtn("Değiştir", true);
            btnOk.Click += (s, e) =>
            {
                if (_liste.CheckedIndices.Count == 0)
                {
                    MessageBox.Show(this, "En az bir kat seçin.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            var btnCancel = MkBtn("İptal", false);
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(lblDosya);
            Controls.Add(_liste);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;

            var ui = BeginCompact(400);
            ui.Section(null).Control(lblDosya, 36);
            ui.Section("Döşeme donatısı kirişli çözümden alınacak katlar").Control(_liste, _liste.Height)
                .Hint("Seçilen katların DÖŞEME BETONARME satırları değişir; diğer katlar ve bölümler aynen kalır.");
            ui.Footer(btnOk, btnCancel);
            ui.Finish();
        }

        /// <summary>Seçim yapılırsa true ve kat kodları.</summary>
        public static bool TrySec(List<Satir> satirlar, string anaAd, string ikinciAd, out List<string> katlar)
        {
            katlar = null;
            using (var f = new GprDosemeDegistirForm(satirlar, anaAd, ikinciAd))
            {
                DialogResult dr;
                try { dr = AcApp.ShowModalDialog(f); }
                catch { dr = f.ShowDialog(); }
                if (dr != DialogResult.OK) return false;
                katlar = f.SeciliKatlar;
                return katlar.Count > 0;
            }
        }

        private static Button MkBtn(string text, bool accent)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(100, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Beykent.Monolit.StandardFormTheme.BgAlt,
                ForeColor = accent ? Beykent.Monolit.StandardFormTheme.Accent : Beykent.Monolit.StandardFormTheme.Text,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Beykent.Monolit.StandardFormTheme.InputBorder;
            b.FlatAppearance.MouseOverBackColor = Beykent.Monolit.StandardFormTheme.BgHover;
            return b;
        }
    }
}
