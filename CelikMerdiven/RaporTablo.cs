using GesRaporu;
using PdfSharp.Drawing;

namespace CelikMerdiven
{
    /// <summary>
    /// Rapor tablosu (PdfYazici.Tablo ile aynı görünüm): hücreye sığmayan yazı kelime kelime alt satıra geçer, satır yüksekliği en uzun hücreye göre artar.
    /// Ortak PdfYazici diğer çelik programlarında da kullanıldığından değiştirilmez; bu yöntem yalnız Çelik Merdiven raporunda.
    /// </summary>
    internal static class RaporTablo
    {
        private static List<string> Bol(XGraphics g, string s, XFont f, double gen)
        {
            var r = new List<string>();
            foreach (var parca in (s ?? "").Split('\n'))
            {
                var cur = "";
                foreach (var kel in parca.Split(' '))
                {
                    string d = cur.Length == 0 ? kel : cur + " " + kel;
                    if (cur.Length > 0 && g.MeasureString(d, f).Width > gen) { r.Add(cur); cur = kel; }
                    else cur = d;
                }
                r.Add(cur);
            }
            return r;
        }

        public static void TabloS(this PdfYazici p, string[] basliklar, IList<string[]> satirlar, double[] genislikler, Func<int, int, bool> vurgula = null, double boy = 9.5, string[] ustBaslik = null)
        {
            if (p.Gfx == null) p.YeniSayfa();
            double sh = boy * 1.8, toplam = genislikler.Sum(), x0 = PdfYazici.Sol + (p.Genislik - toplam) / 2;
            var lac = new XPen(Renk.Lacivert, 0.8);
            var ince = new XPen(Renk.Ince, 0.4);
            var fb = PdfYazici.F(boy, true);
            double satirAra = fb.Size * 1.3;
            // satır yükseklikleri (hücre metni satırlara bölünmüş)
            var bolunmus = new List<List<List<string>>>(); var yuk = new List<double>();
            for (int i = 0; i < satirlar.Count; i++)
            {
                var hs = new List<List<string>>(); int n = 1;
                for (int c = 0; c < genislikler.Length; c++)
                {
                    bool v = vurgula != null && vurgula(i, c);
                    var f = PdfYazici.F(boy, v || c == 0);
                    var l = Bol(p.Gfx, c < satirlar[i].Length ? satirlar[i][c] : "", f, genislikler[c] - 6);
                    hs.Add(l); n = Math.Max(n, l.Count);
                }
                bolunmus.Add(hs); yuk.Add(Math.Max(sh, n * satirAra + (sh - satirAra)));
            }
            p.Yer(Math.Min(sh * (1 + (ustBaslik != null ? 1 : 0)) + (yuk.Count > 0 ? yuk[0] : 0) + 6, p.AltSinir - PdfYazici.Ust));
            void BaslikSatiri(string[] h1)
            {
                p.Gfx.DrawRectangle(Renk.F(Renk.BaslikZemin), x0, p.Y, toplam, sh);
                double x = x0;
                for (int c = 0; c < genislikler.Length; c++)
                {
                    p.Metin(c < h1.Length ? h1[c] : "", fb, Renk.Koyu, x + 2, p.Y + (sh - fb.Size * 1.3) / 2, genislikler[c] - 4, XStringFormats.TopCenter);
                    x += genislikler[c];
                }
                p.Y += sh;
            }
            if (ustBaslik != null)
            {
                p.Yer(sh * 3);
                p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
                p.Gfx.DrawRectangle(Renk.F(Renk.BaslikZemin), x0, p.Y, toplam, sh);
                p.Metin(ustBaslik[0], fb, Renk.Koyu, x0, p.Y + (sh - fb.Size * 1.3) / 2, genislikler[0], XStringFormats.TopCenter);
                p.Metin(ustBaslik[1], fb, Renk.Kobalt, x0 + genislikler[0], p.Y + (sh - fb.Size * 1.3) / 2, toplam - genislikler[0], XStringFormats.TopCenter);
                p.Y += sh;
                p.Gfx.DrawLine(ince, x0 + genislikler[0], p.Y, x0 + toplam, p.Y);
            }
            else p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
            BaslikSatiri(basliklar);
            p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
            for (int i = 0; i < satirlar.Count; i++)
            {
                double rh = yuk[i];
                if (p.Y + rh > p.AltSinir)
                {
                    // yeni sayfada başlık satırı yinelenir
                    p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
                    p.YeniSayfa();
                    p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y); BaslikSatiri(basliklar); p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
                }
                if (i % 2 == 1) p.Gfx.DrawRectangle(Renk.F(Renk.Serit), x0, p.Y, toplam, rh);
                double x = x0;
                for (int c = 0; c < genislikler.Length; c++)
                {
                    bool v = vurgula != null && vurgula(i, c);
                    if (v) p.Gfx.DrawRectangle(Renk.F(Renk.Vurgu), x, p.Y, genislikler[c], rh);
                    var f = PdfYazici.F(boy, v || c == 0);
                    var l = bolunmus[i][c];
                    double y = p.Y + (rh - l.Count * satirAra) / 2 + (satirAra - f.Size * 1.3) / 2;
                    foreach (var s in l)
                    {
                        p.Metin(s, f, v ? Renk.Turuncu : (c == 0 ? Renk.Lacivert : Renk.Koyu), x + 2, y, genislikler[c] - 4, XStringFormats.TopCenter);
                        y += satirAra;
                    }
                    x += genislikler[c];
                }
                p.Y += rh;
                p.Gfx.DrawLine(ince, x0, p.Y, x0 + toplam, p.Y);
            }
            p.Gfx.DrawLine(lac, x0, p.Y, x0 + toplam, p.Y);
            p.Y += 6;
        }
    }
}
