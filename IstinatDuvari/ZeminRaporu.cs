using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace IstinatDuvari
{
    /// <summary>Zemin etüdü raporundan okunan bir değer: hangi girdiye yazılacağı, değer, kaynak satır ve varsayılan seçim.</summary>
    public sealed class ZeminDegeri
    {
        public string Ozellik, Ad, Metin, Kaynak, Not; public double Sayi = double.NaN; public bool Sec;
    }

    /// <summary>Metinli (taranmamış) zemin etüdü PDF'inden istinat duvarı girdileri: SDS, qt, tan δ, c, φ, γ, yeraltı suyu, il / ilçe / ada / parsel, yapı sahibi.</summary>
    public static class ZeminRaporu
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private const string Sy = @"(\d{1,3}(?:\.\d{3})*(?:,\d+)?|\d+(?:[.,]\d+)?)";   // 1.120,00 / 20,00 / 0.488

        /// <summary>
        /// Raporun satır satır metni. Metinli sayfalar PdfPig ile okunur; metni olmayan (taranmış) sayfalar Windows'un Türkçe OCR'ı ile.
        /// Aynı dosya için sonuç önbellekte tutulur (OCR uzun sürer).
        /// </summary>
        public static string Metin(string pdf, Action<string> durum = null)
        {
            var fi = new FileInfo(pdf); string anahtar = fi.FullName + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks;
            string onbellek = Path.Combine(Path.GetTempPath(), "IstinatDuvari", "zemin_" + (uint)anahtar.GetHashCode() + "_" + fi.Length + ".txt");
            try { if (File.Exists(onbellek)) return File.ReadAllText(onbellek); } catch { }
            var sayfalar = new SortedDictionary<int, List<string>>(); var bos = new List<int>();
            using (var d = UglyToad.PdfPig.PdfDocument.Open(pdf))
                foreach (var s in d.GetPages())
                {
                    // satırlar: kelimeleri y'ye göre grupla
                    var kel = s.GetWords().OrderByDescending(w => Math.Round(w.BoundingBox.Bottom / 3)).ThenBy(w => w.BoundingBox.Left).ToList();
                    var l = new List<string>(); double? y = null; var satir = new StringBuilder();
                    foreach (var w in kel)
                    {
                        double wy = Math.Round(w.BoundingBox.Bottom / 3);
                        if (y != null && wy != y) { l.Add(satir.ToString()); satir.Clear(); }
                        if (satir.Length > 0) satir.Append(' ');
                        satir.Append(w.Text); y = wy;
                    }
                    if (satir.Length > 0) l.Add(satir.ToString());
                    sayfalar[s.Number] = l;
                    if (l.Sum(x => x.Length) < 40) bos.Add(s.Number);
                }
            if (bos.Count > 0 && ZeminOcr.Var)
                foreach (var (n, l) in ZeminOcr.Oku(pdf, bos, (i, t) => durum?.Invoke($"Taranmış sayfalar okunuyor (OCR): {i} / {t}")))
                    if (l.Count > 0) sayfalar[n] = l.Prepend("[OCR]").ToList();
            var sb = new StringBuilder();
            foreach (var (n, l) in sayfalar) { sb.AppendLine("=====SAYFA " + n); foreach (var x in l) sb.AppendLine(x); }
            string t = sb.ToString();
            try { Directory.CreateDirectory(Path.GetDirectoryName(onbellek)); File.WriteAllText(onbellek, t); } catch { }
            return t;
        }

        private static double S(string m)
        {
            m = m.Trim();
            if (m.Contains(',')) m = m.Replace(".", "").Replace(',', '.');
            return double.Parse(m, CultureInfo.InvariantCulture);
        }

        public static List<ZeminDegeri> Oku(string pdf, Action<string> durum = null) => Coz(Metin(pdf, durum));

        // ------------------------------------------------------------------ çözümleme
        // Eşleme Türkçe harfleri sadeleştirilmiş BÜYÜK harf kopyada yapılır (her karakter bire bir: dizinler asıl satıra karşılık gelir).
        private static string Norm(string s)
        {
            var c = s.ToCharArray();
            for (int i = 0; i < c.Length; i++)
            {
                char u = char.ToUpper(c[i], Tr);
                c[i] = u switch
                {
                    'İ' or 'I' or 'ı' => 'I', 'Ş' => 'S', 'Ğ' => 'G', 'Ü' => 'U', 'Ö' => 'O', 'Ç' => 'C', 'Â' => 'A', 'Î' => 'I', 'Û' => 'U',
                    '²' => '2', '³' => '3', 'Φ' or 'Ф' or 'ϕ' or '∅' or 'Ø' or 'ᶲ' => 'Φ', ' ' => ' ', '−' or '–' or '—' => '-',
                    _ => u,
                };
            }
            return new string(c);
        }

        private const string Say = @"(\d{1,3}(?:\.\d{3})+,\d+|\d+(?:[.,]\d+)?)";
        // birimler (sadeleştirilmiş): t/m², tf/m², tn/m², ton/m², kN/m², kPa, kg/cm², kgf/cm² (OCR'da üs kaybolabilir)
        private const string Gerilme = @"(TF|TN|TON|T|KN|KPA|KGF|KG)(?:\s*/\s*(M2|M|CM2|CM))?\b";

        private static double Kpa(double v, string birim)
        {
            birim = birim.ToUpperInvariant();
            if (birim.StartsWith("KPA") || birim.StartsWith("KN")) return v;
            if (birim.StartsWith("KG")) return v * 98.0665;
            return v * 9.80665;   // t, tf, tn, ton / m²
        }

        public static List<ZeminDegeri> Coz(string t)
        {
            var r = new List<ZeminDegeri>();
            var sat = t.Split('\n').Select(s => s.TrimEnd('\r').Replace(' ', ' ')).ToList();
            var nor = sat.Select(Norm).ToList();
            bool ocr = t.Contains("[OCR]");
            // içindekiler (noktalı) satırları ve sayfa başlıkları atlanır
            var atla = new bool[sat.Count];
            for (int i = 0; i < sat.Count; i++) atla[i] = Regex.IsMatch(sat[i], @"\.{6,}|(?:\. ){5,}|…{3,}") || sat[i].StartsWith("=====SAYFA");
            // özet sayfası: Tebliğ'deki "Rapor Sonuç ve Öneriler Sayfası" ya da "Geoteknik Rapor Sonuç Özeti" — değerler önce burada aranır
            var ozet = new List<int>();
            for (int i = 0; i < sat.Count; i++)
                if (sat[i].Trim().Length < 70 && !atla[i] && Regex.IsMatch(nor[i],
                    @"^\s*(?:RAPOR\s+)?SONUC\s+VE\s+ONERILER\s+SAYFASI|^\s*(?:GEOTEKNIK\s+)?RAPOR\s+SONUC\s+OZETI|^\s*SONUC\s+OZETI\s*$|^\s*ZEMIN\s+(?:VE\s+TEMEL\s+)?ETUDU?\s+(?:RAPORU\s+)?SONUC\s+FORMU"))
                {
                    int sayfa = 0;
                    for (int j = i; j < sat.Count && j < i + 120; j++) { if (sat[j].StartsWith("=====SAYFA") && ++sayfa >= 2) break; if (!ozet.Contains(j)) ozet.Add(j); }
                }
            var ozetK = new HashSet<int>(ozet);
            var sira = ozet.Concat(Enumerable.Range(0, sat.Count).Where(i => !ozetK.Contains(i))).Where(i => !atla[i]).ToList();

            // desen: sadeleştirilmiş metinde; iki satır birleşik de denenir (değer alt satıra kaymış olabilir)
            IEnumerable<(Match M, string Asil, int I)> Hepsi(string desen, bool yalnizOzet = false, bool ikiSatir = true)
            {
                var re = new Regex(desen, RegexOptions.CultureInvariant);
                foreach (int i in yalnizOzet ? ozet.Where(j => !atla[j]) : sira)
                {
                    foreach (Match m in re.Matches(nor[i])) yield return (m, sat[i], i);
                    if (ikiSatir && i + 1 < sat.Count && !atla[i + 1])
                    {
                        string n2 = nor[i] + " " + nor[i + 1], a2 = sat[i] + " " + sat[i + 1];
                        foreach (Match m in re.Matches(n2)) if (m.Index < nor[i].Length && m.Index + m.Length > nor[i].Length) yield return (m, a2, i);
                    }
                }
            }
            string G((Match M, string Asil, int I) x, int g) => x.M.Groups[g].Success ? x.Asil.Substring(x.M.Groups[g].Index, x.M.Groups[g].Length).Trim() : "";
            double Sy(string s) => S(s);
            void Ekle(string oz, string ad, double v, string kaynak, bool sec = true, string not = null, string metin = null)
            {
                if (!string.IsNullOrEmpty(oz) && r.Any(x => x.Ozellik == oz)) return;
                if (string.IsNullOrEmpty(oz) && r.Any(x => x.Ad == ad)) return;
                r.Add(new ZeminDegeri { Ozellik = oz, Ad = ad, Sayi = v, Metin = metin ?? v.ToString("0.###", Tr), Kaynak = (kaynak ?? "").Trim(), Sec = sec, Not = not });
            }
            void EkleM(string oz, string ad, string v, string kaynak, bool sec = true, string not = null)
            {
                v = v?.Trim().Trim(',', ';', ':', '·', '-', '.').Trim();
                if (string.IsNullOrWhiteSpace(v)) return;
                if (!string.IsNullOrEmpty(oz) && r.Any(x => x.Ozellik == oz)) return;
                if (string.IsNullOrEmpty(oz) && r.Any(x => x.Ad == ad)) return;
                r.Add(new ZeminDegeri { Ozellik = oz, Ad = ad, Metin = v, Kaynak = (kaynak ?? "").Trim(), Sec = sec, Not = not });
            }
            /// <summary>Sayısal değer: önce özet sayfası; özetteki değer yuvarlanmışsa (ör. 0,48) metindeki daha hassas yazımı (0,485) alınır.</summary>
            (double V, string Kaynak) Sayi(string desen, double min, double max, int grup = 1)
            {
                (double V, int D, string K)? ilk = null; var tum = new List<(double V, int D, string K)>();
                int Ond(string s) { int p = s.LastIndexOfAny(new[] { ',', '.' }); return p < 0 || s.Length - p - 1 == 3 && s.IndexOf(',') < 0 && s.Count(ch => ch == '.') > 1 ? 0 : s.Length - p - 1; }
                foreach (var x in Hepsi(desen))
                {
                    string ham = G(x, grup); double v; try { v = Sy(ham); } catch { continue; }
                    if (v < min || v > max) continue;
                    tum.Add((v, Ond(ham), x.Asil));
                    ilk ??= (v, Ond(ham), x.Asil);
                }
                if (ilk == null) return (double.NaN, null);
                var (v0, d0, k0) = ilk.Value;
                foreach (var (v, d, k) in tum)
                    if (d > d0 && d0 <= 2 && Math.Abs(v - v0) < Math.Pow(10, -d0) * 0.5 + 1e-9) { v0 = v; d0 = d; k0 = k; }
                return (v0, k0);
            }

            // ---------------- konum: il / ilçe / mahalle, pafta / ada / parsel
            const string Ad1 = @"([A-Z][A-Z]+(?:\s[A-Z][A-Z]+)?)";
            const string Ad1m = @"([A-Z][A-Z]+(?:[\s-](?:[A-Z][A-Z]+|\d{1,2}))?)";   // mahalle: "ALAYLAR 2", "ALAYLAR-2"
            foreach (var x in Hepsi(@"\bIL\s*[-·/,]\s*ILCE\s*[-·/,]\s*MAHALLE\s*:?\s*(.+)$", true, false))
            {
                var p = Regex.Split(G(x, 1), @"\s*[-–·/,]\s*").Where(s => s.Length > 0).ToArray();
                if (p.Length >= 2) { EkleM("Il", "İl", BasHarf(p[0]), x.Asil); EkleM("Ilce", "İlçe", BasHarf(p[1]), x.Asil); if (p.Length >= 3) EkleM("Mahalle", "Mahalle", BasHarf(p[2]), x.Asil); break; }
            }
            foreach (var x in Hepsi(@"\bIL\s*:\s*" + Ad1 + @"\s*[,;·]\s*ILCE\s*:\s*" + Ad1 + @"(?:\s*[,;·]\s*MAHALLE\s*:\s*" + Ad1 + ")?"))
            { EkleM("Il", "İl", BasHarf(G(x, 1)), x.Asil); EkleM("Ilce", "İlçe", BasHarf(G(x, 2)), x.Asil); EkleM("Mahalle", "Mahalle", BasHarf(G(x, 3)), x.Asil); break; }
            foreach (var x in Hepsi(Ad1 + @"\s+ILI\s*[,;]?\s*" + Ad1 + @"\s+ILCESI(?:\s*[,;]?\s*" + Ad1m + @"\s+(?:MAHALLESI(?:NDE)?|MAH\.?|MH\.?)\b)?"))
            { EkleM("Il", "İl", BasHarf(G(x, 1).Split(' ').Last()), x.Asil); EkleM("Ilce", "İlçe", BasHarf(G(x, 2)), x.Asil); EkleM("Mahalle", "Mahalle", BasHarf(G(x, 3)), x.Asil); if (G(x, 3) != "") break; }
            foreach (var x in Hepsi(@"^\s*(IL|ILCE|MAHALLE(?:/KOY)?)\s*:\s*" + Ad1 + @"\b", false, false))
            {
                string ne = G(x, 1).ToUpperInvariant(), v = G(x, 2);
                if (Regex.IsMatch(Norm(v), @"^(SONDAJ|ILCE|MAHALLE|PAFTA|ADA|PARSEL|BASLAMA|BITIS)")) continue;
                if (ne == "IL") EkleM("Il", "İl", BasHarf(v), x.Asil); else if (ne == "ILCE") EkleM("Ilce", "İlçe", BasHarf(v), x.Asil); else EkleM("Mahalle", "Mahalle", BasHarf(v), x.Asil);
            }
            foreach (var x in Hepsi(@"\bPAFTA\s*[-·/]\s*ADA\s*[-·/]\s*PARSEL(?:\s*NO)?\s*:?\s*(\S.*)$", true, false))
            {
                var p = G(x, 1).Split('/').Select(s => s.Trim()).ToArray();
                if (p.Length >= 3) { EkleM("Pafta", "Pafta", PaftaAyikla(p[0]), x.Asil); EkleM("Ada", "Ada", p[1], x.Asil); EkleM("Parsel", "Parsel", Regex.Match(p[2], @"\d+").Value, x.Asil); break; }
            }
            foreach (var x in Hepsi(@"\bPAFTA\s*:\s*(.+?)\s*[·,;]\s*ADA\s*:\s*(\d+)\s*[·,;]\s*PARSEL\s*:\s*(\d+)"))
            { EkleM("Pafta", "Pafta", PaftaAyikla(G(x, 1)), x.Asil); EkleM("Ada", "Ada", G(x, 2), x.Asil); EkleM("Parsel", "Parsel", G(x, 3), x.Asil); break; }
            foreach (var x in Hepsi(@"(?:^|[,:]\s*)([^,:]*?)\s*\bPAFTA\b\s*[·,.\-]?\s*(\d+)\s*ADA\b\s*[·,.\-]?\s*(\d+)\s*PARSEL"))
            { EkleM("Pafta", "Pafta", PaftaAyikla(G(x, 1)), x.Asil); EkleM("Ada", "Ada", G(x, 2), x.Asil); EkleM("Parsel", "Parsel", G(x, 3), x.Asil); break; }
            foreach (var x in Hepsi(@"\bADA\s*(?:NO)?\s*[:=]?\s*(\d{1,6})\b", false, false)) { if (Regex.IsMatch(G(x, 1), @"^\d+$")) { EkleM("Ada", "Ada", G(x, 1), x.Asil); break; } }
            foreach (var x in Hepsi(@"\bPARSEL\s*(?:NO)?\s*[:=]?\s*(\d{1,5})\b", false, false)) { EkleM("Parsel", "Parsel", G(x, 1), x.Asil); break; }

            // ---------------- yapı (proje) sahibi: özet sayfasındaki "Proje adı / Proje sahibi" önce
            foreach (var x in Hepsi(@"^\s*PROJE\s+ADI\s*:?\s*(.*)$|\b(?:PROJE|YAPI|MAL|IS|PARSEL)\s+SAHIBI\s*[:=]?\s*(.*)$", false, false))
            {
                string v = x.M.Groups[1].Success ? G(x, 1) : G(x, 2);
                if (v.Length < 4 && x.I + 1 < sat.Count) v = sat[x.I + 1].Trim();
                v = Regex.Replace(v, @"\s*[·\-–]\s*[A-ZÇĞİÖŞÜ]{0,2}\s*-?\s*BLOK.*$", "", RegexOptions.IgnoreCase).Trim();
                v = Regex.Replace(v, @"\s+BU\s+RAPOR.*$", "", RegexOptions.IgnoreCase);
                // ikinci satıra bölünmüş şirket adı (…SAN.VE / TİC.LTD.ŞTİ)
                if (Regex.IsMatch(Norm(v), @"(\bVE|SAN\.?|TIC\.?|INS\.?|NAK\.?|MAK\.?)$") && x.I + 1 < sat.Count && sat[x.I + 1].Trim().Length < 40
                    && !Regex.IsMatch(nor[x.I + 1], @"^\s*(IL|ILCE|PAFTA|ADA|PARSEL|IMAR|RAPOR|TARIH|ADRES)\b")) v += " " + sat[x.I + 1].Trim();
                if (v.Length < 4 || Regex.IsMatch(Norm(v), @"^(ADI|RAPOR|TARIH|ONAY|YAPI\s+DENETIM|IMZA|:)|ONAYI$")) continue;
                EkleM("YapiSahibi", "Yapı sahibi", v, x.Asil); break;
            }

            // ---------------- koordinat
            var en = Sayi(@"\bENLEM\s*(?:\(.*?\))?\s*[:=]?\s*(\d{2}[.,]\d{2,})", 35, 43); var boy = Sayi(@"\bBOYLAM\s*(?:\(.*?\))?\s*[:=]?\s*(\d{2}[.,]\d{2,})", 25, 46);
            if (!double.IsNaN(en.V) && !double.IsNaN(boy.V))
                EkleM("Konum", "Enlem, boylam", $"{en.V.ToString("0.0#####", CultureInfo.InvariantCulture)} / {boy.V.ToString("0.0#####", CultureInfo.InvariantCulture)}", en.Kaynak == boy.Kaynak ? en.Kaynak : en.Kaynak + " · " + boy.Kaynak);

            // ---------------- deprem (DD-2)
            string Ivme(string ad) => @"(?<![≤≥].*)(?<![≤<>≥]\s{0,3})\(?\b" + ad + @"\b\)?\s*(?:\(DD-?2\))?\s*[:=]?\s*" + Say + @"(?![\d])(?!\s*[<≤>≥])(?![A-Z])(?!.*[≤≥])";
            var sds = Sayi(Ivme("SDS"), 0.05, 3); if (!double.IsNaN(sds.V)) Ekle("Sds", "SDS", sds.V, sds.Kaynak);
            var sd1 = Sayi(Ivme("SD1"), 0.01, 2); if (!double.IsNaN(sd1.V)) Ekle("Sd1", "SD1 (bilgi)", sd1.V, sd1.Kaynak);
            var ss = Sayi(Ivme("SS"), 0.05, 3); if (!double.IsNaN(ss.V)) Ekle("Ss", "SS harita (bilgi)", ss.V, ss.Kaynak);
            var s1 = Sayi(Ivme("S1"), 0.01, 1.5); if (!double.IsNaN(s1.V)) Ekle("S1", "S1 harita (bilgi)", s1.V, s1.Kaynak);
            var pga = Sayi(@"\bPGA\s*(?:\(G\))?\s*[/·]\s*PGV[^0-9]*?" + Say, 0.01, 2);
            if (double.IsNaN(pga.V)) pga = Sayi(@"\bPGA\s*(?:\(G\))?\s*[:=]\s*" + Say, 0.01, 2);
            if (!double.IsNaN(pga.V)) Ekle("Pga", "PGA (g) (bilgi)", pga.V, pga.Kaynak);
            foreach (var x in Hepsi(@"\bZEMIN\s+SINIFI\s*(?:\(.*?\))?\s*[:=]?\s*(?:ISE\s+)?(Z[A-F])\b|\b(Z[A-F])\s+(?:TURU|SINIFI)\b"))
            { string z = G(x, 1); if (z == "") z = G(x, 2); EkleM("ZeminSinifi", "Yerel zemin sınıfı", z.ToUpperInvariant(), x.Asil); break; }
            // SDS / SD1 raporda yoksa Ss, S1 ve yerel zemin sınıfından (TBDY 2018 Tablo 2.1, 2.2)
            {
                var zs = r.FirstOrDefault(x => x.Ozellik == "ZeminSinifi")?.Metin; var sx = r.FirstOrDefault(x => x.Ozellik == "Ss"); var s1x = r.FirstOrDefault(x => x.Ozellik == "S1");
                if (zs != null && sx != null && !r.Any(x => x.Ozellik == "Sds") && Fs(zs, sx.Sayi) is double fs)
                    Ekle("Sds", "SDS (Ss × Fs ile hesaplandı)", Math.Round(sx.Sayi * fs, 3), sx.Kaynak, true, $"Raporda SDS yok: Ss {sx.Metin} × Fs {fs.ToString("0.###", Tr)} ({zs}, TBDY Tablo 2.1)");
                if (zs != null && s1x != null && !r.Any(x => x.Ozellik == "Sd1") && F1(zs, s1x.Sayi) is double f1)
                    Ekle("Sd1", "SD1 (S1 × F1 ile hesaplandı, bilgi)", Math.Round(s1x.Sayi * f1, 3), s1x.Kaynak, true, $"S1 {s1x.Metin} × F1 {f1.ToString("0.###", Tr)} ({zs}, TBDY Tablo 2.2)");
            }
            // 2007 yönetmeliği raporu (Z1–Z4, A0): TBDY 2018 değerleri yok
            if (!r.Any(x => x.Ozellik == "Sds"))
                foreach (var x in Hepsi(@"YEREL\s+ZEMIN\s+SINIFI\s*[:=]?\s*(?:ISE\s+)?(Z\s*-?\s*[1-4])\b|\b(Z\s*-\s*[1-4])\s+YEREL\s+ZEMIN\s+SINIFI"))
                {
                    string z = (G(x, 1) + G(x, 2)).Replace(" ", "").Replace("-", "");
                    EkleM("", "Eski yönetmelik zemin sınıfı (bilgi)", z, x.Asil, false,
                          "Rapor DBYBHY 2007'ye göre hazırlanmış: SDS ve TBDY 2018 yerel zemin sınıfı (ZA–ZF) yok. Bunları AFAD Deprem Tehlike Haritası'ndan alıp elle girin.");
                    break;
                }

            // ---------------- taşıma gücü: özet sayfasında "taşıma gücü" satırı; şerit / sürekli / mütemadi temel değeri yeğlenir (istinat temeli)
            {
                var aday = new List<(double Kpa, string Ham, string K, bool Serit, bool Oz)>();
                foreach (var x in Hepsi(@"TASIMA\s+GUCU(?!\s*(?:ILE|KONTROL|KARSILAS|ANALIZ|HESAB|FAKTOR|DEGERLERI\s+ISE))(.*)$", false, true))
                {
                    string kn = Norm(x.Asil);
                    if (Regex.IsMatch(kn, @"KARSILASTIR|KONTROL|[<≤]|\bVS\b|DIKKATE|EMNIYET\s+TASIMA\s+GUCU\s+[\d,. ]+$|SONUCLARI\s+TABLO|TABLO-?\s*\d")) continue;
                    foreach (Match m in Regex.Matches(kn, Say + @"\s*" + Gerilme))
                    {
                        string b = m.Groups[2].Value + (m.Groups[3].Success ? "/" + m.Groups[3].Value : "");
                        if (!m.Groups[3].Success && m.Groups[2].Value is "T" or "TF" or "TN" or "TON" or "KG" or "KGF") continue;   // "30 t" vb. birimsiz kalmış: atla
                        double v; try { v = S(m.Groups[1].Value); } catch { continue; }
                        double kpa = Kpa(v, b);
                        if (kpa < 30 || kpa > 1500) continue;
                        string once = kn[..m.Index];
                        bool serit = Regex.IsMatch(once, @"(SUREKLI|MUTEMADI|SERIT|TEKIL)\s*(TEMEL)?[^\d]{0,25}$");
                        aday.Add((kpa, x.Asil.Substring(m.Index, Math.Min(m.Length, x.Asil.Length - m.Index)), x.Asil, serit, ozetK.Contains(x.I)));
                    }
                }
                var sec = aday.FirstOrDefault(a => a.Oz && a.Serit); if (sec.K == null) sec = aday.FirstOrDefault(a => a.Oz);
                if (sec.K == null) sec = aday.FirstOrDefault(a => a.Serit); if (sec.K == null) sec = aday.FirstOrDefault();
                if (sec.K == null)
                    foreach (var x in Hepsi(@"(?<![<≤]\s{0,3})(?:ONERILEN\s+)?\bQ\s*[TA]\b\s*[:=]?\s*" + Say + @"\s*" + Gerilme))
                    {
                        string b = G(x, 2) + (x.M.Groups[3].Success ? "/" + G(x, 3) : "");
                        double v; try { v = Sy(G(x, 1)); } catch { continue; }
                        double kpa = Kpa(v, Norm(b)); if (kpa < 30 || kpa > 1500) continue;
                        sec = (kpa, G(x, 1) + " " + b, x.Asil, false, false); break;
                    }
                if (sec.K != null)
                {
                    string diger = string.Join("; ", aday.Where(a => Math.Abs(a.Kpa - sec.Kpa) > 0.5).Select(a => a.Ham).Distinct().Take(3));
                    Ekle("Qt", "Tasarım taşıma gücü qt (kPa)", Math.Round(sec.Kpa, 1), sec.K, true,
                         $"{sec.Ham} → {sec.Kpa.ToString("0.#", Tr)} kPa" + (sec.Serit ? " (sürekli / şerit temel)" : "") + (diger.Length > 0 ? $"; raporda ayrıca: {diger}" : ""));
                }
            }
            // ---------------- taban sürtünmesi
            var td = Sayi(@"\bTAN\s*Δ\s*(?:\(.*?\))?\s*[:=]?\s*" + Say, 0.2, 1.0);
            if (!double.IsNaN(td.V)) Ekle("TanDeltaTaban", "Taban sürtünme katsayısı tan δ", td.V, td.Kaynak);

            // ---------------- zemin dayanım parametreleri (temel seviyesindeki birim)
            ZeminParametreleri((d, o, i) => Hepsi(d, o, i), G, (a, b, c, d, e, f, h) => Ekle(a, b, c, d, e, f, h), sat, nor);

            // ---------------- yeraltı suyu
            {
                string yasK = null; double yas = double.NaN;
                foreach (var x in Hepsi(@"(?<!\d)" + Say + @"\s*(?:M|METRE)(?:DE|DEN|'DE|'DEN)?\b[^.]{0,40}?YERALTI\s+SU(?:YU|YUNA)?\s+(?:SEVIYESINE\s+)?(?:RASTLANMIS|RASTLANILMIS|GOZLENMIS|TESPIT\s+EDILMIS)"))
                { try { yas = Sy(G(x, 1)); yasK = x.Asil; break; } catch { } }
                if (yasK == null)
                    foreach (var x in Hepsi(@"\b(?:YERALTI\s+SU(?:YU)?\s+SEVIYESI|YASS?)\b\s*(?:\(M\))?\s*[:=]?\s*" + Say + @"\s*M\b"))
                    { try { double v = Sy(G(x, 1)); if (v > 0 && v < 60) { yas = v; yasK = x.Asil; break; } } catch { } }
                bool yok = false; string yokK = null;
                foreach (var x in Hepsi(@"YERALTI\s+SU(?:YU)?\s+SEVIYESI\s*[:=]?\s*(YOK|RASTLANMADI|GORULMEDI|-\s*$)|YERALTI\s+SUYUNA\s+(?:RASTLANMAMIS|RASTLANILMAMIS)|YERALTI\s+SUYU\s+(?:GOZLENMEMIS|TESPIT\s+EDILMEMIS|BULUNMAMAK|YOKTUR)|YASS?\s*[:=]?\s*(?:YOK|-\s*$)"))
                { yok = true; yokK = x.Asil; break; }
                if (yasK != null)
                    Ekle("", "Yeraltı suyu derinliği (zemin yüzünden, m)", yas, yasK, false,
                         "Raporda yeraltı suyu var. Duvar hesabındaki \"Arkada su yüksekliği\" temel altından ölçülür: temel altı kotuna göre elle girin." + (yok ? " (Raporda \"rastlanmamıştır\" ifadesi de geçiyor: kuyulara göre değişebilir.)" : ""));
                else if (yok) Ekle("SuYuk", "Arkada su yüksekliği (m)", 0, yokK, true, "Raporda yeraltı suyu yok");
            }

            // ---------------- bilgi (forma yazılmaz)
            foreach (var x in Hepsi(@"ONERILEN\s+TEMEL\s+SISTEMI\s*:?\s*(.+)$", false, false)) { EkleM("", "Önerilen temel sistemi (bilgi)", G(x, 1), x.Asil, false); break; }
            {
                var kd = Sayi(@"TEMEL\s+KAZI(?:\s+DERINLIGI)?\s*:?\s*" + Say + @"\s*M\b", 0.3, 40);
                if (double.IsNaN(kd.V)) kd = Sayi(@"(?:TEMEL\s+DERINLIGI|\bDF)\s*(?:\(M\))?\s*[:=]\s*" + Say + @"\s*M?\b", 0.3, 40);
                if (!double.IsNaN(kd.V)) Ekle("", "Temel kazı derinliği (bilgi, m)", kd.V, kd.Kaynak, false);
            }
            foreach (var x in Hepsi(@"(?:TEMELIN\s+OTURACAGI|TEMEL\s+SEVIYESINDEKI)\s+(?:YAS\s+VE\s+)?BIRIM(?:I)?\s*:?\s*(.+)$", true, false)) { EkleM("", "Temelin oturacağı birim (bilgi)", G(x, 1), x.Asil, false); break; }
            foreach (var x in Hepsi(@"YATAK\s+KATSAYISI[^\d]{0,40}?" + Say + @"\s*(TF|TN|TON|T|KN)\s*/\s*M3?"))
            {
                double v; string ham = G(x, 1); try { v = Regex.IsMatch(ham, @"^\d{1,3}\.\d{3}(,\d+)?$") ? S(ham.Replace(".", "")) : S(ham); } catch { continue; }
                string b = G(x, 2); double kn = b.ToUpperInvariant().StartsWith("KN") ? v : v * 9.80665;
                if (kn < 1000 || kn > 1e6) continue;
                Ekle("", "Düşey yatak katsayısı (bilgi, kN/m³)", Math.Round(kn), x.Asil, false, $"{ham} {b}/m³"); break;
            }
            { var ot = Sayi(@"OTURMA\s+MIKTARI\s*:?\s*" + Say + @"\s*CM", 0, 100); if (!double.IsNaN(ot.V)) Ekle("", "Oturma miktarı (bilgi, cm)", ot.V, ot.Kaynak, false); }
            foreach (var x in Hepsi(@"SIVILASMA\s+(?:RISKI|DEGERLENDIRMESI|POTANSIYELI)\s*:?\s*(.+)$", true, false)) { EkleM("", "Sıvılaşma (bilgi)", G(x, 1), x.Asil, false); break; }
            if (r.Any(x => x.Ad.StartsWith("Eski yönetmelik")) && r.FirstOrDefault(x => x.Ozellik == "Qt") is ZeminDegeri q)
            { q.Sec = false; q.Not = (q.Not ?? "") + " · Eski yönetmelik emniyet gerilmesi: TBDY qt ile aynı değil, kontrol edip elle seçin"; }
            if (ocr) foreach (var z in r) z.Not = string.IsNullOrEmpty(z.Not) ? "Taranmış sayfadan (OCR) okundu: kontrol edin" : z.Not + " · OCR: kontrol edin";
            return r;
        }

        /// <summary>Temel seviyesindeki birimin c, φ, γ değerleri. Önce raporun tasarımda kullandığı çift
        /// ("Kohezyon c 0,40 kgf/cm² = 39,23 kPa / İçsel sürtünme açısı φ 7,44°"), sonra liste ya da cümle, en son laboratuvar tablosunun ilk satırı.</summary>
        private static void ZeminParametreleri(Func<string, bool, bool, IEnumerable<(Match M, string Asil, int I)>> hepsi, Func<(Match M, string Asil, int I), int, string> g,
            Action<string, string, double, string, bool, string, string> ekle, List<string> sat, List<string> nor)
        {
            double c = double.NaN, fi = double.NaN, gam = double.NaN; string kc = null, kf = null, kg = null;
            double Cev(string v, string b) { double x = S(v); b = b.ToUpperInvariant(); return b.StartsWith("KG") ? x * 98.0665 : b.StartsWith("T") ? x * 9.80665 : x; }
            double Gev(string v, string b) { double x = S(v); b = b.ToUpperInvariant(); return b.StartsWith("KN") ? x : x * 9.80665; }
            const string N = @"(\d+(?:[.,]\d+)?)";
            // 1) tasarım çifti (azaltılmış değerler değil)
            foreach (var x in hepsi(@"^\s*KOHEZYON\s+C\s+" + N + @"\s*(KGF?/CM2?|T/M2|KPA|KN/M2)(?:\s*=\s*" + N + @"\s*KPA)?", false, false))
            { try { c = g(x, 3) != "" ? S(g(x, 3)) : Cev(g(x, 1), g(x, 2)); kc = x.Asil; break; } catch { } }
            foreach (var x in hepsi(@"^\s*ICSEL\s+SURTUNME\s+ACISI\s+Φ\s+" + N + @"\s*°", false, false)) { try { fi = S(g(x, 1)); kf = x.Asil; break; } catch { } }
            foreach (var x in hepsi(@"^\s*BIRIM\s+HACIM\s+AGIRLIK\s+Γ\s+" + N + @"\s*(KN/M3|T/M3|TF/M3|GR/CM3)", false, false)) { try { gam = Gev(g(x, 1), g(x, 2)); kg = x.Asil; break; } catch { } }
            // 2) liste: "Kohezyon 40.24 kN/m2 / Sürtünme açısı 8 derece / Birim hacim ağırlık 16.62 kN/m3"
            if (double.IsNaN(c))
                foreach (var x in hepsi(@"^\s*KOHEZYON\s*(?:\(C\))?\s*[:=]?\s*" + N + @"\s*(KGF?/CM2?|T/M2|KPA|KN/M2)", false, false)) { try { c = Cev(g(x, 1), g(x, 2)); kc = x.Asil; break; } catch { } }
            if (double.IsNaN(fi))
                foreach (var x in hepsi(@"^\s*(?:ICSEL\s+)?(?:SURTUNME|KAYMA\s+MUKAVEMETI)\s+ACISI\s*(?:\(?Φ\)?)?\s*[:=]?\s*" + N + @"\s*(?:DERECE|°)", false, false)) { try { fi = S(g(x, 1)); kf = x.Asil; break; } catch { } }
            if (double.IsNaN(gam))
                foreach (var x in hepsi(@"^\s*(?:DOGAL\s+)?BIRIM\s+HACIM\s+AGIRLI(?:K|GI)\s*(?:\(?Γ[N]?\)?)?\s*[:=]?\s*" + N + @"\s*(KN/M3|T/M3|TF/M3|GR/CM3)", false, false)) { try { gam = Gev(g(x, 1), g(x, 2)); kg = x.Asil; break; } catch { } }
            // 3) cümle: "kesme kutusu deneyinde kohezyon (c) değeri 0.11 kg/cm² olarak, içsel sürtünme açısı ise 20 derece"
            if (double.IsNaN(c))
                foreach (var x in hepsi(@"KOHEZYON\s*\(?\s*C\s*\)?\s*DEGERI\s+" + N + @"\s*(KGF?/CM2?|T/M2|KPA|KN/M2)", false, true)) { try { c = Cev(g(x, 1), g(x, 2)); kc = x.Asil; break; } catch { } }
            if (double.IsNaN(fi))
                foreach (var x in hepsi(@"SURTUNME\s+ACISI\s+(?:ISE\s+)?(?:\(?Φ\)?\s*)?" + N + @"\s*(?:DERECE|°)", false, true)) { try { fi = S(g(x, 1)); kf = x.Asil; break; } catch { } }
            // 4) laboratuvar tablosu: başlıkta kohezyon ve kayma mukavemeti / sürtünme açısı; ilk sondaj satırı
            if (double.IsNaN(c) || double.IsNaN(fi))
                for (int i = 0; i < nor.Count; i++)
                {
                    int pc = nor[i].IndexOf("KOHEZYON"), pf = Math.Max(nor[i].IndexOf("KAYMA MUKAVEMETI"), nor[i].IndexOf("SURTUNME ACISI"));
                    if (pc < 0 || pf < 0 || nor[i].Contains("....")) continue;
                    for (int j = i + 1; j < Math.Min(nor.Count, i + 8); j++)
                    {
                        if (!Regex.IsMatch(nor[j], @"^\s*(?:SK|SONDAJ|BH|K)\s*-?\s*\d")) continue;
                        string sat2 = Regex.Replace(nor[j], @"^\s*\S+\s*-?\s*\d+\s*", "");
                        sat2 = Regex.Replace(sat2, @"\d+(?:[.,]\d+)?\s*(?:-\s*\d+(?:[.,]\d+)?\s*)?M\b", " ");   // derinlik
                        var say = Regex.Matches(sat2, @"\d+(?:[.,]\d+)?").Select(m => { try { return S(m.Value); } catch { return double.NaN; } }).Where(v => !double.IsNaN(v)).ToList();
                        if (say.Count < 2) break;
                        double a1 = pc < pf ? say[0] : say[1], a2 = pc < pf ? say[1] : say[0];
                        if (double.IsNaN(c)) { c = a1; kc = sat[i] + " · " + sat[j]; }
                        if (double.IsNaN(fi) && a2 < 50) { fi = a2; kf = sat[i] + " · " + sat[j]; }
                        if (double.IsNaN(gam)) { var gg = say.Skip(2).LastOrDefault(v => v > 12 && v < 25); if (gg > 0) { gam = gg; kg = sat[j]; } }
                        break;
                    }
                    if (!double.IsNaN(c)) break;
                }
            const string Not = "Raporda temel seviyesindeki zemin için verilen değer";
            if (!double.IsNaN(fi) && fi > 0 && fi < 50)
            {
                ekle("ToptanFi", "Toptan göçme: zemin φ′ (°)", Math.Round(fi, 2), kf, true, Not, null);
                ekle("Fi", "Dolgu φ′ (°)", Math.Round(fi, 2), kf, false,
                     "Rapordaki doğal zemin değeri. Duvar arkası seçilmiş granüler dolgu ile doldurulacaksa (genelde 30–35°) bunu seçmeyin", null);
            }
            if (!double.IsNaN(c) && c >= 0 && c < 500) ekle("ToptanC", "Toptan göçme: zemin c′ (kPa)", Math.Round(c, 2), kc, true, Not, null);
            if (!double.IsNaN(gam) && gam > 12 && gam < 25)
                ekle("Gamma", "Dolgu birim hacim ağırlığı γ (kN/m³)", Math.Round(gam, 2), kg, false, "Rapordaki doğal zemin değeri; dolgu farklıysa seçmeyin", null);
        }

        /// <summary>"KARAHÜYÜK M28B18C3B", "… HAZİNESİ'NE AİT 19 K II A" → pafta kodu (sondaki, rakam içeren kısa parçalar).</summary>
        private static string PaftaAyikla(string s)
        {
            var p = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); var al = new List<string>();
            for (int i = p.Length - 1; i >= 0; i--)
            {
                string w = p[i].Trim(',', ';', '·');
                if (w.Length >= 3 && !w.Any(char.IsDigit) && !Regex.IsMatch(w, "^[IVX]+$")) break;
                al.Insert(0, w);
            }
            string r = string.Join(" ", al).Trim(' ', '-');
            return r.Any(char.IsDigit) ? r : "";
        }

        private static double? Ara(double[] x, double[] y, double v) { if (v <= x[0]) return y[0]; for (int i = 1; i < x.Length; i++) if (v <= x[i]) return y[i - 1] + (y[i] - y[i - 1]) * (v - x[i - 1]) / (x[i] - x[i - 1]); return y[^1]; }
        /// <summary>TBDY 2018 Tablo 2.1 kısa periyot yerel zemin etki katsayısı.</summary>
        private static double? Fs(string z, double ss) => z switch
        {
            "ZA" => 0.8, "ZB" => 0.9,
            "ZC" => Ara(new[] { 0.25, 0.5, 0.75, 1.0, 1.25, 1.5 }, new[] { 1.3, 1.3, 1.2, 1.2, 1.2, 1.2 }, ss),
            "ZD" => Ara(new[] { 0.25, 0.5, 0.75, 1.0, 1.25, 1.5 }, new[] { 1.6, 1.4, 1.2, 1.1, 1.0, 1.0 }, ss),
            "ZE" => Ara(new[] { 0.25, 0.5, 0.75, 1.0, 1.25, 1.5 }, new[] { 2.4, 1.7, 1.3, 1.1, 0.9, 0.8 }, ss),
            _ => null,
        };
        /// <summary>TBDY 2018 Tablo 2.2 1,0 s periyot yerel zemin etki katsayısı.</summary>
        private static double? F1(string z, double s1) => z switch
        {
            "ZA" => 0.8, "ZB" => 0.8,
            "ZC" => Ara(new[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 }, new[] { 1.5, 1.5, 1.5, 1.5, 1.5, 1.4 }, s1),
            "ZD" => Ara(new[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 }, new[] { 2.4, 2.2, 2.0, 1.9, 1.8, 1.7 }, s1),
            "ZE" => Ara(new[] { 0.1, 0.2, 0.3, 0.4, 0.5, 0.6 }, new[] { 4.2, 3.3, 2.8, 2.4, 2.2, 2.0 }, s1),
            _ => null,
        };

        private static string BasHarf(string s) => string.Join(" ", s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Length == 0 ? w : char.ToUpper(w[0], Tr) + w[1..].ToLower(Tr)));
    }
}
