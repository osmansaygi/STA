using System.Text;

namespace KaziRaporu
{
    internal static class Program
    {
        /// <summary>Statik DWG + jeoloji belgesinden girdiyi doldurur (form ve --test ortak).</summary>
        public static Girdi Doldur(string dwg, string jeo, List<string> notlar)
        {
            var g = Girdi.Yukle(dwg) ?? new Girdi();
            g.StatikDwg = dwg ?? "";
            var kisi = Girdi.SonKisiler();
            // Müellif: son kullanılan (yoksa Osman Saygı, İnşaat Mühendisi, 60637)
            if (!string.IsNullOrWhiteSpace(kisi.ElementAtOrDefault(0)) && Girdi.Yukle(dwg) == null)
            {
                g.ProjeMuellifi = kisi[0];
                g.MuellifMeslek = kisi.ElementAtOrDefault(1) ?? g.MuellifMeslek;
                g.MuellifSicil = kisi.ElementAtOrDefault(2) ?? g.MuellifSicil;
            }
            if (string.IsNullOrWhiteSpace(g.ProjeMuellifi)) { g.ProjeMuellifi = "Osman Saygı"; g.MuellifMeslek = "İnşaat Mühendisi"; g.MuellifSicil = "60637"; }

            if (!string.IsNullOrEmpty(jeo) && File.Exists(jeo))
            {
                g.JeolojiDosya = jeo;
                if (jeo.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
                {
                    try { JeolojiOku.Oku(jeo, g, notlar); }
                    catch (Exception ex) { notlar.Add("Jeoloji belgesi okunamadı: " + ex.Message); }
                }
                else notlar.Add("Jeoloji PDF'inden değer okunmaz; zemin değerlerini elle girin (PDF ek olarak eklenir).");
            }

            if (!string.IsNullOrEmpty(dwg) && File.Exists(dwg))
            {
                var s = StatikBilgi.Oku(dwg);
                notlar.AddRange(s.Notlar);
                string K(string a) => s.Kapak.TryGetValue(a, out var v) ? v.Trim() : "";
                static string Bas(string v) => string.IsNullOrEmpty(v) ? v : System.Globalization.CultureInfo.GetCultureInfo("tr-TR").TextInfo.ToTitleCase(v.ToLower(new System.Globalization.CultureInfo("tr-TR")));
                if (!string.IsNullOrEmpty(s.Il)) g.Il = Bas(s.Il);
                if (!string.IsNullOrEmpty(s.Ilce)) g.Ilce = Bas(s.Ilce);
                if (K("MAHALLE").Length > 0) g.Mahalle = Bas(K("MAHALLE"));
                if (K("ADA").Length > 0) g.Ada = K("ADA");
                if (K("PARSEL").Length > 0) g.Parsel = K("PARSEL");
                if (K("PAFTA").Length > 0) g.Pafta = K("PAFTA");
                if (string.IsNullOrEmpty(g.YapiDenetim) && !string.IsNullOrEmpty(s.YapiDenetim)) g.YapiDenetim = Bas(s.YapiDenetim);
                if (string.IsNullOrEmpty(g.YapiTanimi))
                {
                    var kat = K("KAT ADEDİ"); var kul = K("KULLANIM AMACI").ToLower(new System.Globalization.CultureInfo("tr-TR"));
                    var blok = K("BLOK");
                    g.YapiTanimi = ((blok.Length > 0 ? blok + " blok " : "") + (kat.Length > 0 ? $"({kat}) " : "") + (kul.Length > 0 ? kul + " yapı" : "yapı")).Trim();
                }
                if (s.EnDerinKot != null)
                {
                    g.EnDerinKot = s.EnDerinKot.Value;
                    g.GrobetonDahil = s.GrobetonDahil;
                    if (s.TemelUstKot != null && s.TemelAltKot != null && s.TemelUstKot > s.TemelAltKot)
                        g.TemelKalinligi = Math.Round(s.TemelUstKot.Value - s.TemelAltKot.Value, 2);
                }
            }
            else
            {
                g.Il = string.IsNullOrEmpty(g.Il) ? "Konya" : g.Il;
            }
            if (g.Mahalle.Length > 0) g.Mahalle = System.Globalization.CultureInfo.GetCultureInfo("tr-TR").TextInfo.ToTitleCase(g.Mahalle.ToLower(new System.Globalization.CultureInfo("tr-TR")));
            KartBaglantisi.KarttanAl(g, !string.IsNullOrEmpty(dwg) ? dwg : jeo, notlar);
            return g;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            // Doğrulama: KaziRaporu.exe --test <statik.dwg|-> <jeoloji.docx|-> <cikti.pdf> [ek.pdf …]
            if (args.Length >= 4 && args[0] == "--test")
            {
                var sb = new StringBuilder();
                try
                {
                    var notlar = new List<string>();
                    var g = Doldur(args[1] == "-" ? null : args[1], args[2] == "-" ? null : args[2], notlar);
                    g.Ekler = args.Skip(4).ToList();
                    // Test: KAZI_SEF="Ad|Meslek|Sicil" şantiye şefi
                    var sef = Environment.GetEnvironmentVariable("KAZI_SEF")?.Split('|');
                    if (sef?.Length == 3) { g.SantiyeSefi = sef[0]; g.SefMeslek = sef[1]; g.SefSicil = sef[2]; }
                    // Test: KAZI_ALTKOT=-7.20 → palyeli kesit denemesi
                    if (double.TryParse(Environment.GetEnvironmentVariable("KAZI_ALTKOT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var ak))
                    { g.EnDerinKot = ak; g.GrobetonDahil = true; }
                    var k = Karar.Ver(g);
                    sb.AppendLine($"Yer: {g.Il}/{g.Ilce}/{g.Mahalle} {g.Pafta} {g.Ada}/{g.Parsel}  Yapı: {g.YapiTanimi}  YD: {g.YapiDenetim}");
                    sb.AppendLine($"Zemin: γ={g.Gamma} φ={g.Phi} c={g.C} GK={g.GK} α={g.SevAcisi} Hkr={g.HKritik} Ns={g.Ns}  Ek-1 blok={g.JeoBloklar.Count}");
                    sb.AppendLine($"Kot: en alt {g.EnDerinKot:0.00} GB dahil={g.GrobetonDahil} temel t={g.TemelKalinligi:0.00}  D={g.KaziDerinligi:0.00}");
                    sb.AppendLine($"Karar: dik={k.Dik} H90={k.H90:0.00}(jeo {k.H90Jeolojiden}) α={k.Alfa} Hα={k.HAlfa:0.00}(jeo {k.HAlfaJeolojiden}) kademe={k.Kademe} Taylor90={k.TaylorH90:0.00} TaylorA={k.TaylorHAlfa:0.00}");
                    foreach (var u in k.Uyarilar) sb.AppendLine("Uyarı: " + u);
                    Rapor.Uret(g, args[3], notlar);
                    if (Environment.GetEnvironmentVariable("KAZI_KARTA_YAZ") == "1") KartBaglantisi.KartaYaz(g, notlar);
                    foreach (var n in notlar) sb.AppendLine("Not: " + n);
                    sb.AppendLine("PDF: " + args[3]);
                }
                catch (Exception ex) { sb.AppendLine("HATA: " + ex); }
                File.WriteAllText(Path.ChangeExtension(args[3], ".txt"), sb.ToString());
                return 0;
            }

            ApplicationConfiguration.Initialize();
            // Doğrulama: KaziRaporu.exe --formpng <cikti.png>  (form görünümü)
            if (args.Length >= 2 && args[0] == "--formpng")
            {
                using var f = new AnaForm();
                f.Show(); Application.DoEvents();
                using var bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(args[1]);
                return 0;
            }
            Application.Run(new AnaForm());
            return 0;
        }
    }
}
