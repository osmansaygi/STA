using System.Drawing.Imaging;
using System.Text;
using CelikCati;

namespace CelikPlatform
{
    internal static partial class Program
    {
        /// <summary>Test çıktıları: DWG pafta, görünüş PNG'leri (PLT_PNG_KAT ile büyütme), PDF rapor.</summary>
        static partial void CiktilarEk(PlatformHesap h, string pdf, StringBuilder log)
        {
            var p = CizimUret.Uret(h);
            string dwg = Path.ChangeExtension(pdf, ".dwg");
            try { DwgYazici.Yaz(p.Tum, dwg); log.AppendLine("DWG: " + dwg); } catch (Exception ex) { log.AppendLine("DWG HATASI: " + ex); }
            double kat = double.TryParse(Environment.GetEnvironmentVariable("PLT_PNG_KAT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var k) ? k : 1;
            foreach (var (ad, c) in p.Gorunusler.Append(new KeyValuePair<string, Cizim>("pafta", p.Tum)).Select(q => (q.Key, q.Value)))
            {
                try
                {
                    var s = c.Sinir(); double w = s.X1 - s.X0, hh = s.Y1 - s.Y0; if (w <= 0 || hh <= 0) continue;
                    double olcek = Math.Min(2400 * kat / w, 1700 * kat / hh);
                    using var bmp = new Bitmap((int)(w * olcek) + 40, (int)(hh * olcek) + 40);
                    using (var gr = Graphics.FromImage(bmp)) { gr.Clear(Color.White); CizimGdi.Ciz(gr, new RectangleF(20, 20, bmp.Width - 40, bmp.Height - 40), c); }
                    bmp.Save(Path.Combine(Path.GetDirectoryName(pdf), Path.GetFileNameWithoutExtension(pdf) + "_" + ad + ".png"), ImageFormat.Png);
                }
                catch (Exception ex) { log.AppendLine($"PNG HATASI ({ad}): " + ex.Message); }
            }
            log.AppendLine($"Metraj: çelik {p.CelikKg:0} kg ({p.CelikKg / h.M.ToplamAlan:0.0} kg/m²), kaplama {p.KaplamaAlani:0.0} m², kapama {p.KapamaAlani:0.0} m²");
            foreach (var mt in p.Metraj) log.AppendLine($"   {mt.Poz}: {mt.Tanim} × {mt.Adet}, boy {mt.Boy * 1000:0} mm, {mt.Kg:0.0} kg");
            RaporYaz(h, pdf, log);
        }
        static partial void RaporYaz(PlatformHesap h, string pdf, StringBuilder log);
    }
}
