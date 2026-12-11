using System.Text;
using Beykent.Proje;

namespace ProjePaneli
{
    internal static class Program
    {
        /// <summary>
        /// ProjePaneli.exe [klasör|dosya]            → paneli o proje klasörüyle açar
        /// ProjePaneli.exe --test &lt;klasör&gt; &lt;cikti.txt&gt; [--kaydet] → arayüzsüz: dosyaları bulur, kaynakları okur, özeti yazar
        /// ProjePaneli.exe --formpng &lt;png&gt; [klasör]  → form görüntüsü
        /// ProjePaneli.exe --simge &lt;ico&gt; [png]       → program simgesi
        /// </summary>
        [STAThread]
        private static int Main(string[] a)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            if (a.Length >= 2 && a[0] == "--simge") { Simge.Yaz(a[1], a.Length > 2 ? a[2] : null); return 0; }
            if (a.Length >= 3 && a[0] == "--pdfmetin") { File.WriteAllText(a[2], IstinatDuvari.ZeminRaporu.Metin(a[1]), new UTF8Encoding(false)); return 0; }   // tanılama: PDF metni
            if (a.Length >= 3 && a[0] == "--test") return Test(a[1], a[2], a.Contains("--kaydet"));
            // --guncelle <dosya|klasör> [notlar.txt]: arayüzsüz; kartı oluşturur / değişen kaynakları okur. Diğer programlar çağırır. 0: kart var, 2: proje kökü bulunamadı
            if (a.Length >= 2 && a[0] == "--guncelle")
            {
                var notlar = new List<string>(); int kod = 1;
                try { kod = Okuyucular.Guncelle(a[1], notlar) != null ? 0 : 2; }
                catch (Exception ex) { notlar.Add("Proje kartı güncellenemedi: " + ex.Message); }
                if (a.Length > 2) try { File.WriteAllLines(a[2], notlar, new UTF8Encoding(false)); } catch { }
                return kod;
            }

            ApplicationConfiguration.Initialize();
            if (a.Length >= 2 && a[0] == "--formpng")
            {
                using var f = new AnaForm(a.Length > 2 ? a[2] : null) { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000) };
                f.Show();
                var son = DateTime.Now.AddSeconds(a.Length > 2 ? 120 : 1);
                while (DateTime.Now < son) { Application.DoEvents(); Thread.Sleep(50); if (a.Length > 2 && f.Enabled && DateTime.Now > son.AddSeconds(-117) && f.Hazir) break; }
                Application.DoEvents();
                using var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(a[1], System.Drawing.Imaging.ImageFormat.Png);
                f.KirliSil();
                return 0;
            }
            Application.Run(new AnaForm(a.Length > 0 ? a[0] : null));
            return 0;
        }

        private static int Test(string klasor, string cikti, bool kaydet)
        {
            var sb = new StringBuilder();
            try
            {
                string yol = ProjeKarti.KartYolu(klasor);
                var k = File.Exists(yol) ? ProjeKarti.Yukle(yol) : ProjeKarti.Yeni(klasor);
                sb.AppendLine("Kart: " + yol + (File.Exists(yol) ? " (mevcut)" : " (yeni)"));
                foreach (var kv in DosyaBul.Tara(klasor, k.BlokAdi))
                    if (k.Dosya(kv.Key).Length == 0) { k.Dosyalar[kv.Key] = kv.Value; k.BlokEkle(ProjeKarti.DosyaBlogu(kv.Key)); }
                foreach (var d in AlanKatalogu.Dosyalar.Select(x => x[0]).Concat(k.Dosyalar.Keys.OrderBy(x => x)).Distinct()) sb.AppendLine($"  {d,-16}: {k.Dosya(d)}");
                var notlar = new List<string>();
                Okuyucular.HepsiniOku(k, notlar);
                sb.AppendLine("--- notlar");
                foreach (var n in notlar) sb.AppendLine("  " + n);
                foreach (var blok in new string[] { null }.Concat(k.Bloklar.Keys))
                {
                    sb.AppendLine("--- alanlar" + (blok == null ? "" : " [" + blok + "]"));
                    foreach (var t in AlanKatalogu.Alanlar)
                    {
                        var al = k.Alan(t.Anahtar, blok);
                        string durum = k.Eksik(t.Anahtar, blok) ? "EKSİK" : k.Celiski(t.Anahtar, blok) ? "ÇELİŞKİ" : "";
                        if (al == null || al.Deger.Length == 0) { if (durum.Length > 0) sb.AppendLine($"  {t.Anahtar,-22} {durum}"); continue; }
                        sb.AppendLine($"  {t.Anahtar,-22} {k.Gosterim(t.Anahtar, blok),-34} [{al.Kaynak}] {durum}"
                                      + (durum == "ÇELİŞKİ" ? "  adaylar: " + string.Join(" | ", al.Adaylar.Select(x => x.Deger + " (" + x.Kaynak + ")")) : ""));
                    }
                }
                sb.AppendLine($"--- {k.DoluSayisi()} dolu, {k.Eksikler().Count} eksik, {k.Celiskiler().Count} çelişki");
                if (kaydet) { k.Kaydet(); sb.AppendLine("Kaydedildi: " + k.Yol); }
                File.WriteAllText(cikti, sb.ToString(), new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                sb.AppendLine("HATA: " + ex);
                File.WriteAllText(cikti, sb.ToString(), new UTF8Encoding(false));
                return 1;
            }
        }
    }
}
