using System.Drawing.Imaging;
using System.Text;
using CelikCati;

namespace IstinatDuvari
{
    internal static partial class Program
    {
        /// <summary>Test çıktıları: DWG pafta, görünüş PNG'leri (IST_PNG_KAT ile büyütme), PDF rapor.</summary>
        static void CiktilarEk(DuvarHesap h, string pdf, StringBuilder log) => CiktilarEk(CizimUret.Uret(h), h, pdf, log);

        static void CiktilarEk(DuvarPafta p, DuvarHesap h, string pdf, StringBuilder log)
        {
            string dwg = Path.ChangeExtension(pdf, ".dwg");
            try { DwgYazici.Yaz(p.Tum, dwg); log.AppendLine("DWG: " + dwg); } catch (Exception ex) { log.AppendLine("DWG HATASI: " + ex); }
            double kat = double.TryParse(Environment.GetEnvironmentVariable("IST_PNG_KAT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var k) ? k : 1;
            foreach (var ad in p.Gorunusler.Keys.Append("pafta").ToList())
            {
                try
                {
                    var c = p.Acik(ad);
                    var s = c.Sinir(); double w = s.X1 - s.X0, hh = s.Y1 - s.Y0; if (w <= 0 || hh <= 0) continue;
                    double olcek = Math.Min(2400 * kat / w, 1700 * kat / hh);
                    using var bmp = new Bitmap((int)(w * olcek) + 40, (int)(hh * olcek) + 40);
                    using (var gr = Graphics.FromImage(bmp)) { gr.Clear(Color.White); CizimGdi.Ciz(gr, new RectangleF(20, 20, bmp.Width - 40, bmp.Height - 40), c); }
                    bmp.Save(Path.Combine(Path.GetDirectoryName(pdf), Path.GetFileNameWithoutExtension(pdf) + "_" + ad + ".png"), ImageFormat.Png);
                }
                catch (Exception ex) { log.AppendLine($"PNG HATASI ({ad}): " + ex.Message); }
            }
            if (h != null) RaporYaz(h, pdf, log);
        }
        static partial void RaporYaz(DuvarHesap h, string pdf, StringBuilder log);

        /// <summary>--plan &lt;dwg&gt; &lt;cikti.pdf&gt; [taban.ist]: plan katmanlarından kesitler, öneri, çok kesitli pafta, metraj.</summary>
        static int PlanTesti(string dwg, string pdf, string ist)
        {
            var log = new StringBuilder();
            try
            {
                var (kat, birim) = PlanOku.Oku(dwg);
                foreach (var k in kat) log.AppendLine($"katman {k.Ad}: {k.Adet} öğe, {k.Boy * birim:0.00} m, yük {k.Yuk?.ToString() ?? "-"}, bağlam {k.Baglam}");
                log.AppendLine($"birim → m: {birim}");
                var veri = PlanOku.Veri(dwg, kat.Where(k => k.Yuk.HasValue || k.Baglam).Select(k => (k, k.Yuk ?? 0, k.Baglam && !k.Yuk.HasValue)), birim);
                var sablon = ist != null ? IstOku.Oku(ist) : new DuvarGirdi();
                Ata(sablon, Environment.GetEnvironmentVariable("IST_TEST"));
                var ks = new List<(KesitKaydi, DuvarHesap)>();
                foreach (var (yuk, boy) in veri.Boylar())
                {
                    var kk = new KesitKaydi { Ad = IstinatProje.KesitAdi(yuk), Boy = boy, GorunenYuk = yuk, G = IstinatProje.KesitGirdisi(sablon, yuk) };
                    var h = new DuvarHesap(kk.G); ks.Add((kk, h));
                    log.AppendLine($"{kk.Ad}: boy {boy:0.0} m, H {kk.G.H:0.00}, gövde {kk.G.TepeKal:0.00}, temel {kk.G.TemelKal:0.00}, ön {kk.G.OnAmp:0.00}, arka {kk.G.ArkaAmp:0.00}, yeterli {h.HepsiYeterli} ({h.EnBuyukOran:0.00})");
                    foreach (var p in h.Pozlar) log.AppendLine(FormattableString.Invariant($"    poz {p.No} {p.Ad}: {p.Etiket} L={p.Boy:0.00}"));
                }
                var pf = CizimUret.Uret(ks, int.TryParse(Environment.GetEnvironmentVariable("IST_SECILI"), out var sc) ? sc : 0, veri);
                CiktilarEk(pf, null, pdf, log);
                File.WriteAllText(Path.ChangeExtension(pdf, ".json"), new IstinatProje { Kesitler = ks.Select(t => t.Item1).ToList(), Plan = veri }.Kaydet());
            }
            catch (Exception ex) { log.AppendLine(ex.ToString()); }
            File.WriteAllText(Path.ChangeExtension(pdf, ".txt"), log.ToString());
            return 0;
        }

        static int ZeminTesti(string pdf, string cikti)
        {
            var sb = new StringBuilder();
            try { foreach (var d in ZeminRaporu.Oku(pdf)) sb.AppendLine($"{d.Ozellik} | {d.Ad} = {d.Metin} | seç {d.Sec} | {d.Not} | kaynak: {d.Kaynak}"); }
            catch (Exception ex) { sb.AppendLine(ex.ToString()); }
            File.WriteAllText(cikti, sb.ToString());
            return 0;
        }
    }
}
