using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Autodesk.AutoCAD.EditorInput;

namespace ST4PlanIdCiz
{
    /// <summary>MANTARDOSEME hesap raporu: çizim bitince kat seçtirilir, PDF üretilir (yalnız AutoCAD 2027 derlemesi).</summary>
    public sealed partial class PlanIdDrawingManager
    {
        private List<MantarRaporKat> _mantarRaporKatlar;

        private void MantarRaporHazirla(string st4Path, MantarIlaveAyar ayar, Editor ed)
        {
            List<MantarRaporKat> katlar = _mantarRaporKatlar;
            _mantarRaporKatlar = null;
            string testYol = Environment.GetEnvironmentVariable("MI_RAPOR");
            if (ayar == null || katlar == null || (!ayar.HesapRaporu && string.IsNullOrEmpty(testYol))) return;
            katlar = katlar.Where(k => k != null && k.Yuzler.Count + k.Seritler.Count > 0 || k?.Dugum != null).ToList();
            if (katlar.Count == 0)
            {
                ed?.WriteMessage("\nMANTARDOSEME: hesap raporu için veri yok (ısı haritası kapalı ya da plak ağı bulunamadı).");
                return;
            }
#if AUTOCAD2027
            try
            {
                string yol = testYol;
                if (string.IsNullOrEmpty(yol))
                {
                    katlar = KatSec(katlar);
                    if (katlar == null || katlar.Count == 0) { ed?.WriteMessage("\nMANTARDOSEME: hesap raporu iptal edildi."); return; }
                    string ad = Path.GetFileNameWithoutExtension(st4Path ?? "PROJE");
                    using (var sfd = new SaveFileDialog
                    {
                        Title = "Mantar ilave donatı hesap raporu",
                        Filter = "PDF (*.pdf)|*.pdf",
                        FileName = ad + "_MANTAR_ILAVE_HESAP_RAPORU.pdf",
                        InitialDirectory = string.IsNullOrEmpty(st4Path) ? "" : Path.GetDirectoryName(st4Path)
                    })
                    {
                        if (sfd.ShowDialog() != DialogResult.OK) { ed?.WriteMessage("\nMANTARDOSEME: hesap raporu iptal edildi."); return; }
                        yol = sfd.FileName;
                    }
                }
                MantarRaporPdf.Uret(yol, new MantarRaporGenel { St4Path = st4Path, Ayar = ayar, Kural = ayar.GprKural }, katlar);
                ed?.WriteMessage("\nMANTARDOSEME: hesap raporu yazıldı: {0}", yol);
                if (string.IsNullOrEmpty(testYol))
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(yol) { UseShellExecute = true }); } catch { }
                }
            }
            catch (Exception ex)
            {
                ed?.WriteMessage("\nMANTARDOSEME: hesap raporu yazılamadı: {0}", ex.Message);
            }
#else
            ed?.WriteMessage("\nMANTARDOSEME: hesap raporu yalnız AutoCAD 2027 sürümünde hazırlanır.");
#endif
        }

        /// <summary>Raporlanacak katları sorar (hepsi işaretli gelir).</summary>
        private static List<MantarRaporKat> KatSec(List<MantarRaporKat> katlar)
        {
            using (var f = new Form
            {
                Text = "Hesap raporu · katlar",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                ClientSize = new Size(380, 330),
                Font = new Font("Segoe UI", 9f)
            })
            {
                var lbl = new Label { Text = "Rapora girecek katları işaretleyin:", AutoSize = true, Location = new Point(12, 12) };
                var liste = new CheckedListBox { Location = new Point(12, 36), Size = new Size(356, 240), CheckOnClick = true };
                foreach (MantarRaporKat k in katlar)
                {
                    string ad = string.IsNullOrWhiteSpace(k.KatAdi) ? "KAT " + k.FloorNo : k.KatAdi.Trim();
                    if (k.BenzerKatlar.Count > 0) ad += "  (+ " + string.Join(", ", k.BenzerKatlar) + ")";
                    liste.Items.Add(ad, true);
                }
                var tamam = new Button { Text = "Raporu hazırla", Location = new Point(176, 288), Size = new Size(110, 30), DialogResult = DialogResult.OK };
                var iptal = new Button { Text = "İptal", Location = new Point(292, 288), Size = new Size(76, 30), DialogResult = DialogResult.Cancel };
                f.Controls.AddRange(new Control[] { lbl, liste, tamam, iptal });
                f.AcceptButton = tamam; f.CancelButton = iptal;
                if (Autodesk.AutoCAD.ApplicationServices.Application.ShowModalDialog(f) != DialogResult.OK) return null;
                var secili = new List<MantarRaporKat>();
                for (int i = 0; i < katlar.Count; i++) if (liste.GetItemChecked(i)) secili.Add(katlar[i]);
                return secili;
            }
        }
    }
}
