using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace IstinatDuvari
{
    /// <summary>
    /// Taranmış (metinsiz) zemin etüdü sayfaları için Windows'un yerleşik Türkçe OCR'ı: sayfa Windows.Data.Pdf ile görüntüye çevrilir,
    /// Windows.Media.Ocr ile okunur; kelimeler metinli sayfalardaki gibi satırlara (y'ye göre) dizilir.
    /// </summary>
    public static class ZeminOcr
    {
        public static bool Var => Motor() != null;

        private static OcrEngine Motor()
        {
            try { return OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("tr")) ?? OcrEngine.TryCreateFromUserProfileLanguages(); }
            catch { return null; }
        }

        /// <summary>İstenen sayfaların (1'den başlar) OCR metni; sayfa no → satırlar.</summary>
        public static Dictionary<int, List<string>> Oku(string pdf, IEnumerable<int> sayfalar, Action<int, int> ilerleme = null)
        {
            var sonuc = new Dictionary<int, List<string>>();
            var motor = Motor(); if (motor == null) return sonuc;
            var dosya = StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdf)).AsTask().GetAwaiter().GetResult();
            var belge = Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(dosya).AsTask().GetAwaiter().GetResult();
            var liste = sayfalar.Where(n => n >= 1 && n <= belge.PageCount).ToList(); int i = 0;
            foreach (int n in liste)
            {
                ilerleme?.Invoke(++i, liste.Count);
                try
                {
                    using var sayfa = belge.GetPage((uint)(n - 1));
                    using var akis = new InMemoryRandomAccessStream();
                    // ~300 dpi A4 genişliği; OCR'ın sınırını (OcrEngine.MaxImageDimension) aşmaz
                    uint gen = (uint)Math.Min(OcrEngine.MaxImageDimension, 2400);
                    sayfa.RenderToStreamAsync(akis, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = gen }).AsTask().GetAwaiter().GetResult();
                    var coz = BitmapDecoder.CreateAsync(akis).AsTask().GetAwaiter().GetResult();
                    using var bmp = coz.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask().GetAwaiter().GetResult();
                    var r = motor.RecognizeAsync(bmp).AsTask().GetAwaiter().GetResult();
                    var kel = r.Lines.SelectMany(l => l.Words).Select(w => (w.Text, X: w.BoundingRect.X, Y: w.BoundingRect.Y + w.BoundingRect.Height / 2, H: w.BoundingRect.Height)).ToList();
                    sonuc[n] = Satirla(kel);
                }
                catch { sonuc[n] = new List<string>(); }
            }
            return sonuc;
        }

        /// <summary>Kelimeleri satırlara dizer: dikey merkezi bir öncekinin yarım yazı boyu içinde kalanlar aynı satırdır.</summary>
        private static List<string> Satirla(List<(string Text, double X, double Y, double H)> kel)
        {
            var satirlar = new List<List<(string Text, double X, double Y, double H)>>();
            foreach (var w in kel.OrderBy(k => k.Y))
            {
                var s = satirlar.LastOrDefault();
                if (s != null && Math.Abs(s.Average(k => k.Y) - w.Y) <= Math.Max(4, 0.5 * Math.Max(w.H, s.Average(k => k.H)))) s.Add(w);
                else satirlar.Add(new() { w });
            }
            return satirlar.Select(s => string.Join(" ", s.OrderBy(k => k.X).Select(k => k.Text))).ToList();
        }
    }
}
