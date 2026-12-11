using System.Drawing.Imaging;
using System.Text;
using CelikCati;

namespace CelikPrefabrik
{
    internal static partial class Program
    {
        /// <summary>Test çıktıları: DWG pafta, görünüş PNG'leri (PRF_PNG_KAT ile büyütme), PDF rapor.</summary>
        static partial void CiktiYaz(PrefabrikHesap h, string pdf, StringBuilder log)
        {
            var p = CizimUret.Uret(h);
            string dwg = Path.ChangeExtension(pdf, ".dwg");
            try { DwgYazici.Yaz(p.Tum, dwg); log.AppendLine("DWG: " + dwg); } catch (Exception ex) { log.AppendLine("DWG HATASI: " + ex); }
            double kat = double.TryParse(Environment.GetEnvironmentVariable("PRF_PNG_KAT"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var k) ? k : 1;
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
            log.AppendLine("Öğe sayıları: " + string.Join(", ", p.Gorunusler.Select(q => $"{q.Key} {q.Value.Ogeler.Count} (yazı {q.Value.Ogeler.Count(o => o is OYazi)})")) + $"; pafta {p.Tum.Ogeler.Count}");
            log.AppendLine($"Metraj: çelik {p.CelikKg:0} kg, galvaniz {p.GalvanizM2:0} m²");
            log.AppendLine("Pafta: " + p.Yerlesim);
            foreach (var mt in p.Metraj) log.AppendLine($"   {mt.Profil}: {mt.Tanim}, {mt.Boy:0.0} m, {mt.Kg:0.0} kg");
            foreach (var b in p.Baglanti) log.AppendLine($"   {b.Poz}: {b.Tanim} × {b.Adet}");
            RaporYaz(h, pdf, log);
        }
        static partial void RaporYaz(PrefabrikHesap h, string pdf, StringBuilder log);
    }
}
