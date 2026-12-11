using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace KaziRaporu
{
    /// <summary>Calibri (Windows yazı tipi) — örnek Word raporuyla aynı görünüm.</summary>
    public sealed class Calibri : IFontResolver
    {
        private static bool _k;
        private static readonly string Win = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        public static void Kur() { if (_k) return; GlobalFontSettings.FontResolver = new Calibri(); _k = true; }
        public FontResolverInfo ResolveTypeface(string aile, bool kalin, bool italik) => new($"cal|{(kalin ? 1 : 0)}|{(italik ? 1 : 0)}");
        public byte[] GetFont(string yuz)
        {
            var p = yuz.Split('|'); bool k = p[1] == "1", i = p[2] == "1";
            string ad = k && i ? "calibriz.ttf" : k ? "calibrib.ttf" : i ? "calibrii.ttf" : "calibri.ttf";
            var yol = Path.Combine(Win, ad);
            if (!File.Exists(yol)) yol = Path.Combine(Win, k ? "arialbd.ttf" : "arial.ttf");
            return File.ReadAllBytes(yol);
        }
    }

    /// <summary>Metin parçası (kalın/altı çizili).</summary>
    public readonly record struct Parca(string Metin, bool Kalin = false, bool AltCizgi = false);

    public static class Rapor
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private const double Mm = 72.0 / 25.4;
        private static readonly double SayfaW = 210 * Mm, SayfaH = 297 * Mm;
        private static readonly double Sol = 25 * Mm, Sag = 25 * Mm, Ust = 25 * Mm, Alt = 22 * Mm;
        private static double Gen => SayfaW - Sol - Sag;
        private const double Punto = 11.5;

        public static string M(double v) => v.ToString("0.00", Tr);

        public static string EkAdi(string yol)
        {
            var ad = Path.GetFileNameWithoutExtension(yol);
            var u = ad.ToUpper(Tr);
            if (u.Contains("ETÜT") || u.Contains("ETUT") || System.Text.RegularExpressions.Regex.IsMatch(u, @"(^|[_\- ])ZE([_\- .]|$)")) return "Zemin ve temel etüt raporu";
            return ad;
        }

        // ------------------------------------------------------------------ metin
        public static List<List<Parca>> Paragraflar(Girdi g, Karar k)
        {
            string yer = $"{g.Il} İli, {g.Ilce} İlçesi, {g.Mahalle} Mahallesi, {g.Ada} Ada, {g.Parsel} Parsel'de";
            var l = new List<List<Parca>>
            {
                new() { new($"Bu Raporu; {yer} yapılması planlanan {g.YapiTanimi} için Veri Raporu, Mimari Proje ve Statik projeler baz alınarak, zemin etüd raporunda verilen bilgiler doğrultusunda, şev stabilitesi çalışmalarını ve kazı destek sistemi gibi çeşitli önerileri içermektedir.") },
            };

            double aci = k.HAlfaJeolojiden ? k.Alfa : 90, h = k.HAlfaJeolojiden ? k.HAlfa : k.H90;
            l.Add(new() { new($"Jeoloji mühendisinden alınan zemin değerlerine göre {aci:0} derece eğimle {M(h)} m.ye kadar palyesiz, daha büyük kazılarda {M(g.PalyeGenisligi)} m. genişliğinde tek palye ile yapılacak kazı şevlerinin yeterli güvenlikte olduğu belirlenmiştir.") });

            string pay = g.CalismaPayi > 0 ? $"çalışma payı var ise ({g.CalismaPayi * 100:0} cm.) eklenerek yok ise temel sınırından" : "temel sınırından";
            var p3 = new List<Parca> { new($"Sahada grobeton dahil en derin yerinde {M(k.D)} m. derinliğinde temel kazısı yapılması planlanmıştır. ") };
            if (k.Dik)
            {
                p3.Add(new($"Bu durumda temel planına göre temel ampatman genişliğinden sonra {pay} "));
                p3.Add(new("dik kazı", true));
                p3.Add(new(" yapılacaktır."));
            }
            else
            {
                string sinir = k.H90Jeolojiden ? $"{M(k.H90)} m. dik kazı sınırını" : $"zemin değerleriyle hesaplanan {M(k.H90)} m. dik kazı sınırını";
                p3.Add(new($"Kazı derinliği {sinir} aştığından, temel planına göre temel ampatman genişliğinden sonra {pay} başlanarak {k.Alfa:0} derece eğimle "));
                p3.Add(new("şevli kazı", true));
                p3.Add(new(" yapılacaktır."));
                if (k.Palye > 0)
                    p3.Add(new($" Kazı derinliği {M(k.HAlfa)} m.yi aştığından şev, {k.Kademe} kademede {(k.Palye == 1 ? "tek" : k.Palye.ToString())} adet {M(g.PalyeGenisligi)} m. genişliğinde palye ile yapılacaktır (kademe yüksekliği {M(k.KademeYuksekligi)} m.)."));
                p3.Add(new(" Şevli kazı kesiti Ek-2'de verilmiştir."));
            }
            l.Add(p3);
            l.Add(new() { new("Yukarıda belirtilen değerlere göre tüm iş güvenliği önlemleri alınarak temel kazısı yapılmasında herhangi bir sakınca öngörülmemektedir.") });
            l.Add(new() { new($"Temel kazısı kazı destek yapıları tasarım ve uygulama esasları “ kriterlerine uygun olarak gerekli stabilite önlemleri ve temel hafriyatı yapılacak alanının çevresi ile ilgili tüm iş güvenliği önlemleri şantiye şefi tarafından alınacak olup; bu çerçevede kazının yapılmasında bir sakınca yoktur. {g.Tarih:dd.MM.yyyy}") });
            return l;
        }

        public static List<string> EkListesi(Girdi g, Karar k)
        {
            var l = new List<string> { "Jeoloji Mühendisinden alınan zemin verileri hesap tablosu" };
            if (!k.Dik) l.Add("Şevli kazı kesiti");
            foreach (var e in g.Ekler.Where(File.Exists)) l.Add(EkAdi(e));
            return l;
        }

        // ------------------------------------------------------------------ PDF
        private sealed class Yazici
        {
            public readonly PdfDocument Doc = new();
            public XGraphics G;
            public double Y;
            public XFont F(double pt, bool kalin = false) => new("Calibri", pt, kalin ? XFontStyleEx.Bold : XFontStyleEx.Regular);

            public void Sayfa()
            {
                G?.Dispose();
                var p = Doc.AddPage(); p.Width = XUnit.FromPoint(SayfaW); p.Height = XUnit.FromPoint(SayfaH);
                G = XGraphics.FromPdfPage(p);
                Y = Ust;
            }

            public void Ortala(string s, double pt, bool kalin, bool alti = false)
            {
                var f = F(pt, kalin);
                var w = G.MeasureString(s, f).Width;
                double x = Sol + (Gen - w) / 2;
                G.DrawString(s, f, XBrushes.Black, x, Y, XStringFormats.TopLeft);
                if (alti) G.DrawLine(new XPen(XColors.Black, 0.7), x, Y + pt * 1.08, x + w, Y + pt * 1.08);
                Y += pt * 1.5;
            }

            /// <summary>İki yana yaslı, ilk satırı girintili paragraf (karışık kalın parçalarla).</summary>
            public void Paragraf(IList<Parca> parcalar, double pt, double girinti, double x0, double genislik, int hiza = 3, double satir = 1.32)
            {
                var kelimeler = new List<(string S, Parca P)>();
                foreach (var p in parcalar)
                    foreach (var w in p.Metin.Split(' ', StringSplitOptions.RemoveEmptyEntries)) kelimeler.Add((w, p));
                double bosluk = G.MeasureString(" ", F(pt)).Width;
                int i = 0; bool ilk = true;
                while (i < kelimeler.Count)
                {
                    double gi = ilk ? girinti : 0, w = 0;
                    var sat = new List<(string S, Parca P, double W)>();
                    while (i < kelimeler.Count)
                    {
                        var (s, p) = kelimeler[i];
                        double ww = G.MeasureString(s, F(pt, p.Kalin)).Width;
                        if (sat.Count > 0 && gi + w + bosluk + ww > genislik) break;
                        w += (sat.Count > 0 ? bosluk : 0) + ww; sat.Add((s, p, ww)); i++;
                    }
                    bool son = i >= kelimeler.Count;
                    double ara = bosluk, x = x0 + gi;
                    if (hiza == 3 && !son && sat.Count > 1) ara = bosluk + (genislik - gi - w) / (sat.Count - 1);
                    else if (hiza == 1) x = x0 + (genislik - w) / 2;
                    else if (hiza == 2) x = x0 + genislik - w;
                    foreach (var (s, p, ww) in sat)
                    {
                        G.DrawString(s, F(pt, p.Kalin), XBrushes.Black, x, Y, XStringFormats.TopLeft);
                        if (p.AltCizgi) G.DrawLine(new XPen(XColors.Black, 0.6), x, Y + pt * 1.08, x + ww, Y + pt * 1.08);
                        x += ww + ara;
                    }
                    Y += pt * satir; ilk = false;
                }
            }

            public double SatirSay(string s, double pt, bool kalin, double genislik)
            {
                if (string.IsNullOrWhiteSpace(s)) return 1;
                double bos = G.MeasureString(" ", F(pt)).Width, w = 0; int n = 1;
                foreach (var k in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    double ww = G.MeasureString(k, F(pt, kalin)).Width;
                    if (w > 0 && w + bos + ww > genislik) { n++; w = ww; } else w += (w > 0 ? bos : 0) + ww;
                }
                return n;
            }

            public void Tablo(List<List<string>> satirlar, double pt, bool kalin)
            {
                int n = satirlar.Max(r => r.Count);
                double[] gw = n switch { 1 => new[] { 1.0 }, 2 => new[] { 0.5, 0.5 }, 3 => new[] { 0.46, 0.30, 0.24 }, _ => Enumerable.Repeat(1.0 / n, n).ToArray() };
                var kalem = new XPen(XColors.Black, 0.6);
                double pad = 1.9 * Mm;
                foreach (var r in satirlar)
                {
                    double h = 0;
                    for (int c = 0; c < n; c++)
                        h = Math.Max(h, SatirSay(c < r.Count ? r[c] : "", pt, kalin, Gen * gw[c] - 2 * pad) * pt * 1.25);
                    h += 2 * pad;
                    double x = Sol;
                    for (int c = 0; c < n; c++)
                    {
                        double cw = Gen * gw[c];
                        G.DrawRectangle(kalem, x, Y, cw, h);
                        double yy = Y; Y += pad;
                        Paragraf(new[] { new Parca(c < r.Count ? r[c] : "", kalin) }, pt, 0, x + pad, cw - 2 * pad, 0, 1.25);
                        Y = yy; x += cw;
                    }
                    Y += h;
                }
                Y += pt * 0.8;
            }
        }

        /// <summary>Raporu üretir; DWG kesiti (şevli kazıda) aynı adla .dwg olarak yazılır.</summary>
        public static void Uret(Girdi g, string pdfYolu, List<string> notlar)
        {
            Calibri.Kur();
            var k = Karar.Ver(g);
            var y = new Yazici();
            var ekler = EkListesi(g, k);

            // ---- Sayfa 1: teknik rapor
            y.Sayfa();
            y.Y += 4 * Mm;
            y.Ortala("TEKNİK RAPOR", 15, true);
            y.Y += 9 * Mm;            foreach (var p in Paragraflar(g, k))
            {
                y.Paragraf(p, Punto, 12 * Mm, Sol, Gen);
                y.Y += 0.25 * Punto;
            }

            // İmza satırı
            y.Y += 18 * Mm;
            static string Sicil(string s) => string.IsNullOrWhiteSpace(s) ? "" : "Oda Sicil No: " + s.Trim();
            var basliklar = new[]
            {
                ("PROJE MÜELLİFİ", new[] { g.ProjeMuellifi, g.MuellifMeslek, Sicil(g.MuellifSicil) }),
                ("ŞANTİYE ŞEFİ", new[] { g.SantiyeSefi, g.SefMeslek, Sicil(g.SefSicil) }),
                ("YAPI DENETİM", new[] { g.YapiDenetim }),
            };
            double sw = Gen / 3;
            for (int i = 0; i < 3; i++)
            {
                var f = y.F(Punto, true); var fn = y.F(Punto);
                double cx = Sol + sw * i + sw / 2;
                var w = y.G.MeasureString(basliklar[i].Item1, f).Width;
                y.G.DrawString(basliklar[i].Item1, f, XBrushes.Black, cx - w / 2, y.Y, XStringFormats.TopLeft);
                y.G.DrawLine(new XPen(XColors.Black, 0.7), cx - w / 2, y.Y + Punto * 1.1, cx + w / 2, y.Y + Punto * 1.1);
                double sy = y.Y + Punto * 1.6;
                foreach (var satir in basliklar[i].Item2.Where(s => !string.IsNullOrWhiteSpace(s)))
                {
                    var wn = y.G.MeasureString(satir.Trim(), fn).Width;
                    y.G.DrawString(satir.Trim(), fn, XBrushes.Black, cx - wn / 2, sy, XStringFormats.TopLeft);
                    sy += Punto * 1.3;
                }
            }

            // Ek listesi (sayfa altı)
            double ey = SayfaH - Alt - ekler.Count * Punto * 1.45;
            for (int i = 0; i < ekler.Count; i++)
            {
                var f = y.F(Punto, true);
                string e = $"Ek-{i + 1}";
                y.G.DrawString(e, f, XBrushes.Black, Sol, ey, XStringFormats.TopLeft);
                double ew = y.G.MeasureString(e, f).Width;
                y.G.DrawLine(new XPen(XColors.Black, 0.7), Sol, ey + Punto * 1.08, Sol + ew, ey + Punto * 1.08);
                double x2 = Sol + 14 * Mm;
                y.G.DrawString(ekler[i], f, XBrushes.Black, x2, ey, XStringFormats.TopLeft);
                double w2 = y.G.MeasureString(ekler[i], f).Width;
                y.G.DrawLine(new XPen(XColors.Black, 0.7), x2, ey + Punto * 1.08, x2 + w2, ey + Punto * 1.08);
                ey += Punto * 1.45;
            }

            // ---- Ek-1: zemin verileri
            y.Sayfa();
            EkBasligi(y, 1, ekler[0]);
            Ek1(y, g);

            // ---- Ek-2: şevli kazı kesiti
            if (!k.Dik)
            {
                y.Sayfa();
                EkBasligi(y, 2, ekler[1]);
                var kesit = KesitCizim.Olustur(g, k);
                y.Y += 4 * Mm + KesitPdf.Ciz(y.G, kesit, Sol, y.Y + 4 * Mm, Gen, 150 * Mm) + 10 * Mm;
                var bilgi = new List<List<string>>
                {
                    new() { "Kazı derinliği (grobeton dahil)", $"{M(k.D)} m" },
                    new() { "Dik kazı emniyetli yüksekliği", $"{M(k.H90)} m{(k.H90Jeolojiden ? "" : " (Taylor, GK " + g.GK.ToString("0.0", Tr) + ")")}" },
                    new() { "Şev açısı", $"{k.Alfa:0}°" },
                    new() { $"{k.Alfa:0}° şevde emniyetli yükseklik", $"{M(k.HAlfa)} m{(k.HAlfaJeolojiden ? "" : " (Taylor)")}" },
                    new() { "Kademe / palye", k.Palye > 0 ? $"{k.Kademe} kademe × {M(k.KademeYuksekligi)} m, {k.Palye} palye × {M(g.PalyeGenisligi)} m" : "Tek kademe, palyesiz" },
                    new() { "Çalışma payı", g.CalismaPayi > 0 ? $"{g.CalismaPayi * 100:0} cm" : "Yok (temel sınırından)" },
                };
                y.Tablo(bilgi, 10, false);
                y.Paragraf(new[] { new Parca("Şev üst kenarından itibaren kazı derinliğinin yarısı kadar mesafe içinde malzeme depolanmayacak, iş makinesi çalıştırılmayacaktır. Şev yüzeyi yağış ve yüzey suyuna karşı korunacak, kazı süresince şevler şantiye şefi tarafından gözlenecektir.") }, 10, 0, Sol, Gen, 3, 1.3);
            }
            y.G?.Dispose(); y.G = null;

            // ---- Diğer ekler (PDF / DOCX)
            int ekNo = k.Dik ? 2 : 3;
            foreach (var e in g.Ekler)
            {
                if (!File.Exists(e)) { notlar.Add("Ek bulunamadı, atlandı: " + e); continue; }
                try
                {
                    string pdf = e;
                    if (!e.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) pdf = WordPdf.Cevir(e);
                    using var src = PdfReader.Open(pdf, PdfDocumentOpenMode.Import);
                    for (int s = 0; s < src.PageCount; s++)
                    {
                        var p = y.Doc.AddPage(src.Pages[s]);
                        if (s == 0)
                        {
                            using var gg = XGraphics.FromPdfPage(p, XGraphicsPdfPageOptions.Append);
                            var f = new XFont("Calibri", 10, XFontStyleEx.Bold);
                            var t = $"Ek-{ekNo}  {EkAdi(e)}";
                            var tw = gg.MeasureString(t, f).Width;
                            gg.DrawRectangle(new XPen(XColors.Black, 0.5), XBrushes.White, 8 * Mm, 5 * Mm, tw + 4 * Mm, 6 * Mm);
                            gg.DrawString(t, f, XBrushes.Black, 10 * Mm, 6.1 * Mm, XStringFormats.TopLeft);
                        }
                    }
                }
                catch (Exception ex) { notlar.Add($"Ek eklenemedi ({Path.GetFileName(e)}): {ex.Message}"); }
                ekNo++;
            }

            y.Doc.Save(pdfYolu);

            if (!k.Dik)
            {
                var dwg = Path.ChangeExtension(pdfYolu, null) + "_KESIT.dwg";
                try { KesitDwg.Yaz(KesitCizim.Olustur(g, k), g, k, dwg); }
                catch (Exception ex) { notlar.Add("Kesit DWG yazılamadı: " + ex.Message); }
            }
        }

        private static void EkBasligi(Yazici y, int no, string ad)
        {
            var f = y.F(Punto, true);
            string e = $"Ek-{no}";
            y.G.DrawString(e, f, XBrushes.Black, Sol, y.Y, XStringFormats.TopLeft);
            double ew = y.G.MeasureString(e, f).Width;
            y.G.DrawLine(new XPen(XColors.Black, 0.7), Sol, y.Y + Punto * 1.08, Sol + ew, y.Y + Punto * 1.08);
            double x2 = Sol + 14 * Mm;
            y.G.DrawString(ad, f, XBrushes.Black, x2, y.Y, XStringFormats.TopLeft);
            y.G.DrawLine(new XPen(XColors.Black, 0.7), x2, y.Y + Punto * 1.08, x2 + y.G.MeasureString(ad, f).Width, y.Y + Punto * 1.08);
            y.Y += 11 * Mm;
        }

        private static void Ek1(Yazici y, Girdi g)
        {
            var bl = g.JeoBloklar.Count > 0 ? g.JeoBloklar : VarsayilanEk1(g);
            for (int i = 0; i < bl.Count; i++)
            {
                var b = bl[i];
                if (y.Y > SayfaH - Alt - 20 * Mm) y.Sayfa();
                if (b.Tablo != null) { y.Tablo(b.Tablo, Punto, true); continue; }
                if (b.Resim != null)
                {
                    // Kaşe/imza: ardından "JEOLOJİ MÜHENDİSİ" geliyorsa önce o yazılır, resim altına sağa konur
                    if (i + 1 < bl.Count && bl[i + 1].Metin != null && JeolojiOku.Anahtar(bl[i + 1].Metin).Contains("MUHENDIS"))
                    {
                        y.Y += 3 * Mm;
                        y.Paragraf(new[] { new Parca(bl[i + 1].Metin, true) }, Punto, 0, Sol, Gen, 2);
                        i++;
                    }
                    Resim(y, b);
                    continue;
                }
                bool imza = JeolojiOku.Anahtar(b.Metin).Contains("JEOLOJIMUHENDIS") && b.Metin.Length < 30;
                if (imza) y.Y += 6 * Mm;
                y.Paragraf(new[] { new Parca(b.Metin, b.Kalin || imza) }, Punto, 0, Sol, Gen, imza ? 2 : b.Hiza == 1 ? 1 : b.Hiza == 2 ? 2 : 3);
                y.Y += 0.5 * Punto;
            }
        }

        private static void Resim(Yazici y, JeoBlok b)
        {
            try
            {
                using var ms = new MemoryStream(b.Resim);
                var img = XImage.FromStream(ms);
                double w = Math.Min(b.ResimEnMm > 0 ? b.ResimEnMm : 55, 80) * Mm;
                double h = b.ResimEnMm > 0 && b.ResimBoyMm > 0 ? w * b.ResimBoyMm / b.ResimEnMm : w * img.PixelHeight / img.PixelWidth;
                double kalan = SayfaH - 8 * Mm - y.Y;    // kaşe alt kenar boşluğuna taşabilir (Word belgesindeki gibi)
                if (h > kalan)
                {
                    if (kalan >= 22 * Mm) { w *= kalan / h; h = kalan; }   // kaşe sığacak kadar küçültülür
                    else y.Sayfa();
                }
                y.G.DrawImage(img, Sol + Gen - w, y.Y, w, h);
                y.Y += h + 4 * Mm;
            }
            catch { }
        }

        private static List<JeoBlok> VarsayilanEk1(Girdi g)
        {
            string pap = $"{(string.IsNullOrWhiteSpace(g.Pafta) ? "-" : g.Pafta)} / {g.Ada} / {g.Parsel}";
            var t = new List<List<string>>
            {
                new() { "MAHALLE", g.Mahalle.ToUpper(Tr) },
                new() { "PAFTA / ADA / PARSEL", pap },
                new() { "ZEMİN BİRİM HACİM AĞIRLIĞI", $"{g.Gamma.ToString("0.00", Tr)} kN/m³" },
                new() { "İÇSEL SÜRTÜNME AÇISI", $"{g.Phi.ToString("0.#", Tr)}°" },
                new() { "ZEMİN KOHEZYON DEĞERİ", $"{g.C.ToString("0.00", Tr)} kPa" },
                new() { "KRİTİK ŞEV YÜKSEKLİĞİ", g.HKritik > 0 ? $"{M(g.HKritik)} m ({g.SevAcisi:0}°)" : "-" },
            };
            return new()
            {
                new JeoBlok { Metin = "ZEMİN VERİLERİ HESAP TABLOSU", Kalin = true },
                new JeoBlok { Tablo = t },
                new JeoBlok { Metin = "Tabloda yer alan zemin değerleri şevli kazı hesabı için verilmiş olup farklı çıkması durumunda doğabilecek sorumluluk tarafıma aittir.", Kalin = true },
                new JeoBlok { Metin = "JEOLOJİ MÜHENDİSİ", Kalin = true, Hiza = 2 },
            };
        }
    }

    /// <summary>DOCX → PDF (kurulu Microsoft Word ile).</summary>
    public static class WordPdf
    {
        public static string Cevir(string docx)
        {
            var cikti = Path.Combine(Path.GetTempPath(), "KaziRaporu_" + Guid.NewGuid().ToString("N")[..8] + ".pdf");
            var t = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException("Microsoft Word kurulu değil; eki PDF olarak verin.");
            dynamic w = Activator.CreateInstance(t);
            try
            {
                w.Visible = false;
                w.DisplayAlerts = 0;
                dynamic d = w.Documents.Open(docx, false, true);
                d.ExportAsFixedFormat(cikti, 17);
                d.Close(false);
            }
            finally { w.Quit(false); }
            return cikti;
        }
    }
}
