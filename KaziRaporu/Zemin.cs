using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace KaziRaporu
{
    /// <summary>Taylor (1937) şev stabilite sayısı m = c/(F·γ·H), topuk dairesi; β şev açısı, φ içsel sürtünme.</summary>
    public static class Taylor
    {
        private static readonly double[] Betalar = { 15, 30, 45, 60, 75, 90 };
        private static readonly double[] Philer = { 0, 5, 10, 15, 20, 25 };
        // satır φ, sütun β (15…90)
        private static readonly double[,] M =
        {
            { 0.145, 0.156, 0.170, 0.191, 0.219, 0.261 },
            { 0.068, 0.110, 0.136, 0.162, 0.195, 0.239 },
            { 0.023, 0.075, 0.108, 0.138, 0.173, 0.218 },
            { 0.000, 0.046, 0.083, 0.116, 0.152, 0.199 },
            { 0.000, 0.025, 0.062, 0.097, 0.134, 0.182 },
            { 0.000, 0.009, 0.044, 0.079, 0.117, 0.166 },
        };

        private static (int, double) Ara(double[] d, double v)
        {
            v = Math.Clamp(v, d[0], d[^1]);
            for (int i = 0; i < d.Length - 1; i++)
                if (v <= d[i + 1]) return (i, (v - d[i]) / (d[i + 1] - d[i]));
            return (d.Length - 2, 1);
        }

        public static double Sayi(double beta, double phi)
        {
            var (i, a) = Ara(Philer, phi); // φ > 25° için 25° (güvenli taraf)
            var (j, b) = Ara(Betalar, beta);
            double m0 = M[i, j] * (1 - b) + M[i, j + 1] * b;
            double m1 = M[i + 1, j] * (1 - b) + M[i + 1, j + 1] * b;
            return m0 * (1 - a) + m1 * a;
        }

        /// <summary>Emniyetli şev yüksekliği H = c / (m·γ·F) (m). m≈0 ise sınırsız (double.PositiveInfinity).</summary>
        public static double Yukseklik(double beta, double phi, double c, double gamma, double gk)
        {
            double m = Sayi(beta, phi);
            if (m < 1e-4 || gamma <= 0 || gk <= 0) return double.PositiveInfinity;
            return c / (m * gamma * gk);
        }
    }

    /// <summary>Jeoloji mühendisinin "zemin verileri" belgesini (DOCX) okur.</summary>
    public static class JeolojiOku
    {
        private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        private static readonly XNamespace WP = "http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing";
        private static readonly XNamespace PR = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Anahtar(string s)
        {
            var sb = new StringBuilder();
            foreach (var ch in (s ?? "").ToUpper(new CultureInfo("tr-TR")))
            {
                char c = ch switch { 'Ç' => 'C', 'Ğ' => 'G', 'İ' => 'I', 'I' => 'I', 'Ö' => 'O', 'Ş' => 'S', 'Ü' => 'U', 'Â' => 'A', 'Î' => 'I', 'Û' => 'U', _ => ch };
                if (c is >= 'A' and <= 'Z') sb.Append(c);
            }
            return sb.ToString();
        }

        private static string RunMetni(XElement r)
        {
            var sb = new StringBuilder();
            foreach (var t in r.Elements())
            {
                if (t.Name == W + "t") sb.Append(t.Value);
                else if (t.Name == W + "tab") sb.Append(' ');
                else if (t.Name == W + "br") sb.Append(' ');
            }
            var s = sb.ToString();
            var va = r.Element(W + "rPr")?.Element(W + "vertAlign")?.Attribute(W + "val")?.Value;
            if (va == "superscript")
            {
                var u = s.Trim();
                if (u is "0" or "o" or "O" or "°") return "°";
                if (u == "2") return "²";
                if (u == "3") return "³";
            }
            return s;
        }

        private static bool KalinMi(XElement r)
        {
            var b = r.Element(W + "rPr")?.Element(W + "b");
            if (b == null) return false;
            var v = b.Attribute(W + "val")?.Value;
            return v == null || v == "1" || v == "true";
        }

        private static string ParagrafMetni(XElement p) =>
            Regex.Replace(string.Concat(p.Descendants(W + "r").Where(r => r.Ancestors(W + "p").First() == p).Select(RunMetni)), @"[ \t]+", " ").Trim();

        public static void Oku(string yol, Girdi g, List<string> notlar)
        {
            g.JeoBloklar.Clear();
            using var fs = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var z = new ZipArchive(fs, ZipArchiveMode.Read);
            XDocument Xml(string ad) { var e = z.GetEntry(ad); if (e == null) return null; using var s = e.Open(); return XDocument.Load(s); }
            var doc = Xml("word/document.xml") ?? throw new InvalidDataException("word/document.xml yok");
            var rels = Xml("word/_rels/document.xml.rels");
            var hedef = rels?.Root?.Elements(PR + "Relationship").ToDictionary(e => (string)e.Attribute("Id"), e => (string)e.Attribute("Target")) ?? new();

            byte[] Medya(string rid)
            {
                if (rid == null || !hedef.TryGetValue(rid, out var t)) return null;
                var e = z.GetEntry("word/" + t.TrimStart('/').Replace("word/", ""));
                if (e == null) return null;
                using var s = e.Open(); using var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray();
            }

            var govde = doc.Root.Element(W + "body");
            var bloklar = new List<JeoBlok>();
            foreach (var el in govde.Elements())
            {
                if (el.Name == W + "p")
                {
                    var runlar = el.Descendants(W + "r").Where(r => RunMetni(r).Trim().Length > 0).ToList();
                    var jc = el.Element(W + "pPr")?.Element(W + "jc")?.Attribute(W + "val")?.Value;
                    var b = new JeoBlok
                    {
                        Metin = ParagrafMetni(el),
                        Kalin = runlar.Count > 0 && runlar.All(KalinMi),
                        Hiza = jc == "center" ? 1 : jc is "right" or "end" ? 2 : 0,
                    };
                    if (b.Metin.Length > 0) bloklar.Add(b);
                    foreach (var d in el.Descendants(W + "drawing"))
                    {
                        var rid = (string)d.Descendants(A + "blip").FirstOrDefault()?.Attribute(R + "embed");
                        var res = Medya(rid);
                        var ext = d.Descendants(WP + "extent").FirstOrDefault();
                        if (res == null || ext == null) continue;
                        bloklar.Add(new JeoBlok
                        {
                            Resim = res,
                            ResimEnMm = double.Parse((string)ext.Attribute("cx"), Inv) / 36000.0,
                            ResimBoyMm = double.Parse((string)ext.Attribute("cy"), Inv) / 36000.0,
                            Hiza = 2,
                        });
                    }
                }
                else if (el.Name == W + "tbl")
                {
                    var satirlar = el.Elements(W + "tr").Select(tr => tr.Elements(W + "tc")
                        .Select(tc => string.Join(" ", tc.Elements(W + "p").Select(ParagrafMetni).Where(x => x.Length > 0))).ToList())
                        .Where(s => s.Any(x => x.Length > 0)).ToList();
                    if (satirlar.Count > 0) bloklar.Add(new JeoBlok { Tablo = satirlar });
                }
            }

            // Ek-1: "ZEMİN VERİLERİ" başlığından (yoksa ilk tablonun öncesindeki başlıktan) sonuna kadar
            int bas = bloklar.FindIndex(b => b.Metin != null && Anahtar(b.Metin).Contains("ZEMINVERILERI") && !Anahtar(b.Metin).StartsWith("EK"));
            if (bas < 0)
            {
                bas = bloklar.FindIndex(b => b.Tablo != null);
                if (bas > 0 && bloklar[bas - 1].Metin != null && bloklar[bas - 1].Metin.Length < 60) bas--;
            }
            if (bas >= 0) g.JeoBloklar.AddRange(bloklar.Skip(bas));
            else notlar.Add("Jeoloji belgesinde tablo bulunamadı; Ek-1 girilen değerlerden oluşturulacak.");

            Degerler(g, bloklar, notlar);
        }

        private static readonly Regex SayiBirim = new(@"(\d+(?:[.,]\d+)?)\s*([A-Za-z/²³]*)");

        private static List<(double V, string B)> Sayilar(string s) =>
            SayiBirim.Matches(s ?? "").Select(m => (double.Parse(m.Groups[1].Value.Replace(',', '.'), Inv), m.Groups[2].Value.ToLowerInvariant())).ToList();

        private static double? Ilk(string s) { var l = Sayilar(s); return l.Count > 0 ? l[0].V : null; }

        private static void Degerler(Girdi g, List<JeoBlok> bloklar, List<string> notlar)
        {
            double? aci = null, hEmn = null, hKr = null;
            foreach (var t in bloklar.Where(b => b.Tablo != null))
                foreach (var row in t.Tablo.Where(r => r.Count >= 2))
                {
                    string k = Anahtar(row[0]), v = string.Join(" ", row.Skip(1));
                    if (k.Contains("BIRIMHACIM"))
                    {
                        var l = Sayilar(v);
                        var kn = l.FirstOrDefault(x => x.B.StartsWith("kn"));
                        if (kn.B != null) g.Gamma = kn.V;
                        else if (l.Count > 0) g.Gamma = l[0].B.StartsWith("t") || l[0].B.StartsWith("gr") || l[0].V < 3 ? Math.Round(l[0].V * 9.80665, 2) : l[0].V;
                    }
                    else if (k.Contains("SURTUNME")) { var x = Ilk(v); if (x != null && (g.Phi == 0 || k.Contains("ICSEL"))) g.Phi = x.Value; }
                    else if (k.Contains("KOHEZYON"))
                    {
                        var l = Sayilar(v);
                        var kp = l.FirstOrDefault(x => x.B.StartsWith("kpa") || x.B.StartsWith("kn"));
                        if (kp.B != null) g.C = kp.V;
                        else if (l.Count > 0)
                            g.C = l[0].B.StartsWith("kg") || (l[0].B.Length == 0 && l[0].V < 2) ? Math.Round(l[0].V * 98.0665, 2)
                                : l[0].B.StartsWith("t") ? Math.Round(l[0].V * 9.80665, 2) : l[0].V;
                    }
                    else if (k.Contains("EMNIYET")) hEmn = Ilk(v);
                    else if (k.Contains("KRITIKSEV")) hKr = Ilk(v);
                    else if (k.StartsWith("ACI")) aci = Ilk(v);
                    else if (k.Contains("STABILITE")) g.Ns = Ilk(v);
                    else if (k.Contains("GUVENLIK")) { var x = Ilk(v); if (x is > 1 and < 3) g.GK = x.Value; }
                    else if (k == "MAHALLE") g.Mahalle = row[1].Trim();
                    else if (k.Contains("ADA") && k.Contains("PARSEL"))
                    {
                        var p = row[1].Split('/').Select(x => x.Trim()).ToArray();
                        if (p.Length >= 3) { g.Pafta = p[^3].Trim('-', ' '); g.Ada = p[^2]; g.Parsel = p[^1]; }
                        else if (p.Length == 2) { g.Ada = p[0]; g.Parsel = p[1]; }
                    }
                }

            // "70 derece açı kullanılarak oluşturulacak şevin ... 5,44 metredir" gibi notlar
            if (aci == null)
                foreach (var b in bloklar.Where(b => b.Metin != null && Anahtar(b.Metin).Contains("SEV")))
                {
                    var m = Regex.Match(b.Metin, @"(\d{2})\s*(?:derece|°)", RegexOptions.IgnoreCase);
                    if (m.Success && !Anahtar(b.Metin).Contains("RAPORU")) { aci = double.Parse(m.Groups[1].Value, Inv); break; }
                }
            g.SevAcisi = aci is > 20 and <= 90 ? aci.Value : 90;
            g.HKritik = hEmn ?? hKr ?? 0;
            if (g.HKritik <= 0) notlar.Add("Jeoloji belgesinde kritik şev yüksekliği bulunamadı; Taylor yöntemiyle hesaplanan değer kullanılacak.");
        }
    }
}
