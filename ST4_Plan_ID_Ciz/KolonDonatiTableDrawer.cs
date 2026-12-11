using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.GraphicsInterface;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>Kolon donatı tablosu: GPR/PRN'den veri okur, ST4 kat isimleriyle tabloyu çizer. Birim: cm.</summary>
    public sealed class KolonDonatiTableDrawer
    {
        private const string LayerGrid = "donatiplus.com";
        private const string LayerPenc4 = "PENC4";
        private const string LayerPenc2 = "PENC2";
        private const string LayerHeader = "PENC4";
        private const string LayerYazi = "YAZI (BEYKENT)";
        private const string LayerDonatiYazisi = "DONATI YAZISI (BEYKENT)";
        private const string LayerKolonIsmi = "KOLON ISMI (BEYKENT)";
        private const string LayerSubasman = "SUBASMAN (BEYKENT)";
        private const string LayerCizgi = "CIZGI (BEYKENT)";
        private const string LayerKot = "KOT (BEYKENT)";
        private const string LayerKirisIsmi = "KIRIS ISMI (BEYKENT)";
        private const short AciThinLine = 251;
        private const short AciLabelGray = 252;
        private const double ColWidthKatNo = 50;
        private const double ColWidthSubHeader = 100;
        private const double ColWidthFloor = 150;
        private const double RowHeightHeader = 50;
        private const double RowHeightDataBlock = 75;  // 3 x 25
        private const double TextHeightMain = 11.5;
        private const double TextHeightSmall = 9.0;
        private const double TextWidthFactor = 0.7;
        private const double Penc4TextShiftRightCm = 5.0;
        private const string TextStyleYazi = "YAZI (BEYKENT)";
        private const string FontName = "Bahnschrift Light Condensed";
        /// <summary>Bx satırı 9. sütun boyuna donatı — boyutun 25 cm altı, DONATI YAZISI.</summary>
        private const double DonatiBoyunaBoyutAltinaCm = 25.0;
        /// <summary>By satırı 9. sütun etriye — boyutun 50 cm altı, DONATI YAZISI.</summary>
        private const double EtriyeBoyutAltinaCm = 50.0;

        /// <summary>Donatı notasyonunda fi / φ → ø (U+00F8, Alt+0248).</summary>
        public static string NormalizeDiameterSymbol(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = s.Replace("\uFB01", "\u00F8");
            s = s.Replace("\u03C6", "\u00F8").Replace("\u03A6", "\u00F8");
            s = Regex.Replace(s, @"(?<=\d)\s*fi\s*(?=\d)", "\u00F8", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"(?<=\d)fi(?=\d)", "\u00F8", RegexOptions.IgnoreCase);
            return s;
        }

        private static string StripGovdeSuffix(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return Regex.Replace(s.Trim(), @"\s*\(govde\)\s*$", "", RegexOptions.IgnoreCase).Trim();
        }

        private static readonly Regex GprColumnIdInDonatiCell = new Regex(@"^(?:SB|SZ|SA|SC)\d+$|^(?:SB|SZ|SA|SC)-\d+$|^(?:S\d+)-\d+$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>UTF-8 ¡ (C2 A1) yanlış okunduysa tek ¡ yap.</summary>
        private static string NormalizeGprTableLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            return line.Replace("\u00C2\u00A1", "\u00A1");
        }

        /// <summary>GPR: ¡ sütun ayırıcı; 1-tabanlı sütun no (9 = donatı metni).</summary>
        private static string GetGprColumnByInvertedExclamation(string line, int oneBasedColumn)
        {
            if (string.IsNullOrEmpty(line) || oneBasedColumn < 1) return null;
            var parts = line.Split('\u00A1');
            if (parts.Length <= oneBasedColumn) return null;
            string p = parts[oneBasedColumn].Trim();
            return string.IsNullOrEmpty(p) ? null : p;
        }

        private static bool LooksLikeGprDonatiOrEtriyeText(string t)
        {
            if (string.IsNullOrWhiteSpace(t)) return false;
            string s = t.Trim();
            if (GprColumnIdInDonatiCell.IsMatch(s)) return false;
            if (s.IndexOf("(govde)", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf("(etriye)", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (s.IndexOf('\u00F8') >= 0 || s.IndexOf('\u00D8') >= 0) return true;
            if (s.IndexOf("ø", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (Regex.IsMatch(s, @"\d+\s*[x×\u00D7]\s*\d+")) return true;
            if (Regex.IsMatch(s, @"\d+\s*/\s*\d+")) return true;
            if (Regex.IsMatch(s, @"\d+\s*fi\s*\d+", RegexOptions.IgnoreCase)) return true;
            return false;
        }

        private static string GetGprDonatiCell(string line, bool isGpr)
        {
            if (!isGpr)
                return StripGovdeSuffix(GetLastTableColumn(line).Trim());
            line = NormalizeGprTableLine(line ?? string.Empty);
            string c9 = GetGprColumnByInvertedExclamation(line, 9);
            c9 = string.IsNullOrEmpty(c9) ? null : StripGovdeSuffix(c9.Trim());
            if (!string.IsNullOrEmpty(c9) && LooksLikeGprDonatiOrEtriyeText(c9))
                return c9;
            var parts = line.Split('\u00A1');
            for (int i = parts.Length - 1; i >= 1; i--)
            {
                string t = StripGovdeSuffix(parts[i].Trim());
                if (string.IsNullOrEmpty(t)) continue;
                if (LooksLikeGprDonatiOrEtriyeText(t))
                    return t;
            }
            if (!string.IsNullOrEmpty(c9) && !GprColumnIdInDonatiCell.IsMatch(c9))
                return c9;
            return StripGovdeSuffix(GetLastTableColumn(line).Trim());
        }

        /// <summary>GPR döşeme / kolon tablo satırından donatı hücresi (¡ sütunları, kolon tablosu ile aynı mantık).</summary>
        public static string ExtractGprDonatiCellFromLine(string line)
        {
            return GetGprDonatiCell(line ?? string.Empty, true);
        }

        /// <summary>GPR tablo satırı: ¡ hem UTF-8 (C2 A1) hem tek bayt A1 olabilir; string bölme güvenilmez. Ham bayıttan hücreler ayrılır.</summary>
        private static int IndexAfterGprCoordinatePrefix(ReadOnlySpan<byte> line)
        {
            if (line.Length < 11) return 0;
            if (line[0] < (byte)'0' || line[0] > (byte)'9') return 0;
            int i = 0;
            for (int part = 0; part < 6; part++)
            {
                if (part == 4 && i < line.Length && line[i] == (byte)'-') i++;
                if (i >= line.Length || line[i] < (byte)'0' || line[i] > (byte)'9') return 0;
                while (i < line.Length && line[i] >= (byte)'0' && line[i] <= (byte)'9') i++;
                if (part < 5)
                {
                    if (i >= line.Length || line[i] != (byte)',') return 0;
                    i++;
                }
            }
            while (i < line.Length && (line[i] == (byte)' ' || line[i] == (byte)'\t')) i++;
            return i;
        }

        private static List<byte[]> SplitGprRowCellsRaw(ReadOnlySpan<byte> content)
        {
            var cells = new List<byte[]>();
            int segStart = 0;
            int i = 0;
            while (i < content.Length)
            {
                if (i + 1 < content.Length && content[i] == 0xC2 && content[i + 1] == 0xA1)
                {
                    cells.Add(content.Slice(segStart, i - segStart).ToArray());
                    i += 2;
                    segStart = i;
                    continue;
                }
                if (content[i] == 0xA1 && (i == 0 || content[i - 1] != 0xC2))
                {
                    cells.Add(content.Slice(segStart, i - segStart).ToArray());
                    i += 1;
                    segStart = i;
                    continue;
                }
                i++;
            }
            cells.Add(content.Slice(segStart).ToArray());
            return cells;
        }

        private static int ScoreGprDonatiCellCandidate(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            string t = s.Trim();
            if (GprColumnIdInDonatiCell.IsMatch(t)) return -100;
            int sc = 0;
            if (t.IndexOf("(govde)", StringComparison.OrdinalIgnoreCase) >= 0) sc += 25;
            if (t.IndexOf("(etriye)", StringComparison.OrdinalIgnoreCase) >= 0) sc += 25;
            if (t.IndexOf('\uFFFD') >= 0) sc -= 30;
            if (Regex.IsMatch(t, @"[øØ\u00F8].*\d|\d.*[øØ\u00F8]")) sc += 10;
            if (Regex.IsMatch(t, @"\d+\s*[x×\u00D7]\s*\d+")) sc += 8;
            if (Regex.IsMatch(t, @"/\s*\d+")) sc += 4;
            return sc;
        }

        private static string DecodeGprDonatiCellBytes(byte[] seg)
        {
            if (seg == null || seg.Length == 0) return string.Empty;
            var utf8 = new UTF8Encoding(false, false);
            if (!WindowsAnsiEncodings.TryGet(1252, out Encoding w1252))
                w1252 = utf8;
            Encoding w1254 = WindowsAnsiEncodings.TryGet(1254, out Encoding e1254) ? e1254 : w1252;
            string best = utf8.GetString(seg);
            int bestSc = ScoreGprDonatiCellCandidate(best);
            foreach (var enc in new[] { w1252, w1254 })
            {
                string c = enc.GetString(seg);
                int sc = ScoreGprDonatiCellCandidate(c);
                if (sc > bestSc) { bestSc = sc; best = c; }
            }
            return best;
        }

        private static string GprDonatiRegexFallback(ReadOnlySpan<byte> content)
        {
            byte[] arr = content.Length == 0 ? Array.Empty<byte>() : content.ToArray();
            var utf8 = new UTF8Encoding(false, false);
            var tryEnc = new List<Encoding> { utf8 };
            if (WindowsAnsiEncodings.TryGet(1252, out Encoding e1252)) tryEnc.Add(e1252);
            if (WindowsAnsiEncodings.TryGet(1254, out Encoding e1254fb)) tryEnc.Add(e1254fb);
            foreach (var enc in tryEnc)
            {
                string s = enc.GetString(arr);
                var m = Regex.Match(s, @"([\d\s+x×\u00D7\u00F8Ø/\.\[\]\(\)]+)\(govde\)", RegexOptions.IgnoreCase);
                if (m.Success && m.Groups[1].Value.Trim().Length >= 3)
                    return m.Groups[1].Value.Trim() + "(govde)";
                m = Regex.Match(s, @"([\d\s+x×\u00D7\u00F8Ø/\.\[\]\(\)]+)\(etriye\)", RegexOptions.IgnoreCase);
                if (m.Success && m.Groups[1].Value.Trim().Length >= 2)
                    return m.Groups[1].Value.Trim() + "(etriye)";
            }
            return null;
        }

        private static string ExtractGprDonatiCellFromRawLine(byte[] lineBytes)
        {
            if (lineBytes == null || lineBytes.Length == 0) return null;
            int off = IndexAfterGprCoordinatePrefix(lineBytes);
            ReadOnlySpan<byte> content = lineBytes.AsSpan(off);
            while (content.Length > 0 && (content[0] == (byte)' ' || content[0] == (byte)'\t'))
                content = content.Slice(1);
            if (content.Length == 0) return null;
            var cells = SplitGprRowCellsRaw(content);
            if (cells.Count < 4)
                return GprDonatiRegexFallback(content);
            int[] tryIdx = { 9, 10, 8, 11, 7, 6 };
            string best = null;
            int bestSc = int.MinValue;
            foreach (int idx in tryIdx)
            {
                if (idx >= cells.Count) continue;
                string dec = DecodeGprDonatiCellBytes(cells[idx]).Trim();
                int sc = ScoreGprDonatiCellCandidate(dec);
                if (sc > bestSc) { bestSc = sc; best = dec; }
            }
            if (!string.IsNullOrEmpty(best) && (bestSc >= 8 || LooksLikeGprDonatiOrEtriyeText(best)))
                return best;
            string fb = GprDonatiRegexFallback(content);
            if (!string.IsNullOrEmpty(fb)) return fb;
            return string.IsNullOrEmpty(best) ? null : best;
        }

        private static string ReplaceTimesWithAsciiX(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return s.Replace("\u00D7", "x");
        }

        public static string FormatDonatiDisplay(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            return ReplaceTimesWithAsciiX(NormalizeDiameterSymbol(StripGovdeSuffix(raw)));
        }

        /// <summary>
        /// Perde GPR: 2x8ø14+2x4ø12(govde) → uç katman adedi/çap ve gövde katman adedi/çap.
        /// 2x8ø14: iki sıra, her sırada 8 (iki uca bölünür).
        /// </summary>
        public static bool TryParsePerdeUcGovdeDonati(
            string raw,
            out int ucPerLayer,
            out int ucDia,
            out int govdePerLayer,
            out int govdeDia)
        {
            ucPerLayer = 0;
            ucDia = 14;
            govdePerLayer = 0;
            govdeDia = 12;
            string s = FormatDonatiDisplay(raw);
            if (string.IsNullOrEmpty(s)) return false;
            var rx = new Regex(@"^(?:(\d+)\s*[x×*]\s*)?(\d+)\s*[\u00F8ØøφΦ]\s*(\d{1,2})$", RegexOptions.IgnoreCase);
            bool ParsePart(string part, out int perLayer, out int dia)
            {
                perLayer = 0;
                dia = 0;
                if (string.IsNullOrWhiteSpace(part)) return false;
                var m = rx.Match(part.Trim());
                if (!m.Success) return false;
                if (!int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ||
                    !int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out dia))
                    return false;
                if (n <= 0 || dia < 6 || dia > 40) return false;
                if (m.Groups[1].Success &&
                    int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int layers) &&
                    layers > 0)
                    perLayer = n;
                else
                    perLayer = n;
                return perLayer > 0;
            }
            var parts = s.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return false;
            if (!ParsePart(parts[0], out ucPerLayer, out ucDia)) return false;
            if (parts.Length > 1)
                ParsePart(parts[1], out govdePerLayer, out govdeDia);
            return true;
        }

        /// <summary>Kesit etiketi: 2×5ø14+2×2ø14 → 14ø14 (aynı çaplar toplanır).</summary>
        public static string FormatKolonKesitDuseyDonatiOzet(string raw)
        {
            if (!TryParseKolonKesitDuseyDonatiByDia(raw, out var byDia) || byDia.Count == 0)
            {
                if (string.IsNullOrWhiteSpace(raw)) return null;
                return StripGovdeSuffix(NormalizeDiameterSymbol(raw.Trim()));
            }
            var sb = new StringBuilder();
            foreach (var kv in byDia)
            {
                if (sb.Length > 0) sb.Append('+');
                sb.Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                sb.Append('\u00F8');
                sb.Append(kv.Key.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static bool TryParseKolonKesitDuseyDonatiByDia(string raw, out SortedDictionary<int, int> byDia)
        {
            byDia = new SortedDictionary<int, int>(Comparer<int>.Create((a, b) => b.CompareTo(a)));
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = StripGovdeSuffix(NormalizeDiameterSymbol(raw.Trim()));
            if (string.IsNullOrWhiteSpace(s)) return false;
            var rx = new Regex(@"(\d+)\s*[x×*]\s*(\d+)\s*[\u00F8ØøφΦ]\s*(\d{1,2})|(\d+)\s*[\u00F8ØøφΦ]\s*(\d{1,2})", RegexOptions.IgnoreCase);
            foreach (Match m in rx.Matches(s))
            {
                int count, dia;
                if (m.Groups[1].Success)
                {
                    if (!int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a) ||
                        !int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int b) ||
                        !int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out dia))
                        continue;
                    count = a * b;
                }
                else
                {
                    if (!int.TryParse(m.Groups[4].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) ||
                        !int.TryParse(m.Groups[5].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out dia))
                        continue;
                }
                if (count <= 0 || dia < 6 || dia > 40) continue;
                if (byDia.ContainsKey(dia)) byDia[dia] += count;
                else byDia[dia] = count;
            }
            return byDia.Count > 0;
        }

        public static int SumKolonKesitDuseyDonatiAdet(string raw, out int maxDiaMm)
        {
            maxDiaMm = 14;
            if (!TryParseKolonKesitDuseyDonatiByDia(raw, out var byDia) || byDia.Count == 0) return 0;
            int n = 0;
            maxDiaMm = 0;
            foreach (var kv in byDia)
            {
                n += kv.Value;
                if (kv.Key > maxDiaMm) maxDiaMm = kv.Key;
            }
            if (maxDiaMm < 6) maxDiaMm = 14;
            return n;
        }

        /// <summary>GPR düşey çaplarının küçüğü (gövde). Yoksa 12.</summary>
        public static int MinKolonKesitDuseyDonatiCapMm(string raw)
        {
            if (!TryParseKolonKesitDuseyDonatiByDia(raw, out var byDia) || byDia.Count == 0) return 12;
            int min = int.MaxValue;
            foreach (var kv in byDia)
            {
                if (kv.Key >= 6 && kv.Key < min) min = kv.Key;
            }
            return min == int.MaxValue ? 12 : min;
        }

        /// <summary>Düşey donatı toplam alanı (cm²): n × π × φ² / 400.</summary>
        public static double SumKolonKesitDuseyDonatiAlanCm2(string raw)
        {
            if (!TryParseKolonKesitDuseyDonatiByDia(raw, out var byDia) || byDia.Count == 0) return 0;
            double a = 0;
            foreach (var kv in byDia)
                a += kv.Value * Math.PI * kv.Key * kv.Key / 400.0;
            return a;
        }

        /// <summary>
        /// STA4CAD çoklu bodrum GPR: S4B-01 (kısaltma 4B-). Eski/alternatif: SB4-01. Tek bodrum: SB-01 ↔ S1B/SB1.
        /// </summary>
        private static List<string> GprDataKeysForFloorColumn(string storyPrefix, bool hyphenBeforeColNo, int colNo)
        {
            var keys = new List<string>();
            if (string.IsNullOrEmpty(storyPrefix)) return keys;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string k) { if (seen.Add(k)) keys.Add(k); }
            void AddForPrefix(string p)
            {
                if (string.IsNullOrEmpty(p)) return;
                string n = colNo.ToString(CultureInfo.InvariantCulture);
                string d2 = colNo.ToString("D2", CultureInfo.InvariantCulture);
                string d3 = colNo.ToString("D3", CultureInfo.InvariantCulture);
                if (hyphenBeforeColNo)
                {
                    Add(p + "-" + n);
                    Add(p + "-" + d2);
                    if (colNo < 1000) Add(p + "-" + d3);
                }
                else
                {
                    Add(p + n);
                    Add(p + d2);
                    Add(p + d3);
                }
            }
            AddForPrefix(storyPrefix);
            var mSnb = Regex.Match(storyPrefix, @"^S(\d+)B$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mSnb.Success)
                AddForPrefix("SB" + mSnb.Groups[1].Value);
            var mSbn = Regex.Match(storyPrefix, @"^SB(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mSbn.Success)
                AddForPrefix("S" + mSbn.Groups[1].Value + "B");
            if (storyPrefix.Equals("S1B", StringComparison.OrdinalIgnoreCase) ||
                storyPrefix.Equals("SB1", StringComparison.OrdinalIgnoreCase))
                AddForPrefix("SB");
            return keys;
        }

        private static bool TryGetDonatiForFloorColumn(Dictionary<string, (string ebat, string donati, string etriye)> data, string storyPrefix, bool hyphenBeforeColNo, int colNo, out string donati)
        {
            donati = null;
            if (data == null || data.Count == 0) return false;
            foreach (var key in GprDataKeysForFloorColumn(storyPrefix, hyphenBeforeColNo, colNo))
            {
                if (data.TryGetValue(key, out var t) && !string.IsNullOrWhiteSpace(t.donati))
                {
                    donati = t.donati;
                    return true;
                }
            }
            return false;
        }

        private static bool TryGetEtriyeForFloorColumn(Dictionary<string, (string ebat, string donati, string etriye)> data, string storyPrefix, bool hyphenBeforeColNo, int colNo, out string etriye)
        {
            etriye = null;
            if (data == null || data.Count == 0) return false;
            foreach (var key in GprDataKeysForFloorColumn(storyPrefix, hyphenBeforeColNo, colNo))
            {
                if (data.TryGetValue(key, out var t) && !string.IsNullOrWhiteSpace(t.etriye))
                {
                    etriye = t.etriye;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Kolon data tablosu yazısından kolon no (S15, S2B-15, SB-15).</summary>
        public static bool TryParseColumnPickText(string text, out int columnNo)
        {
            columnNo = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim().ToUpperInvariant().Replace(" ", "");
            s = Regex.Replace(s, @"\([^)]*\)", "");
            if (TryParseGprStoryKey(s, out _, out columnNo) && columnNo > 0)
                return true;
            var m = Regex.Match(s, @"^S(\d+)$");
            if (m.Success)
                return int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out columnNo) && columnNo > 0;
            return false;
        }

        /// <summary>İlk kattaki GPR kolon kodu (ör. S2B-15).</summary>
        public static string FormatStoryColumnId(IReadOnlyList<FloorInfo> floors, int floorIndex, int colNo)
        {
            var fmt = BuildGprFloorKeyFormats(floors);
            if (fmt == null || fmt.Length == 0 || floorIndex < 0 || floorIndex >= fmt.Length)
                return "S-" + colNo.ToString("D2", CultureInfo.InvariantCulture);
            var keys = GprDataKeysForFloorColumn(fmt[floorIndex].StoryPrefix, fmt[floorIndex].HyphenBeforeColNo, colNo);
            return keys.Count > 0 ? keys[0] : "S-" + colNo.ToString("D2", CultureInfo.InvariantCulture);
        }

        public static bool TryGetKolonBetonarmeCell(
            Dictionary<string, (string ebat, string donati, string etriye)> data,
            IReadOnlyList<FloorInfo> floors,
            int floorIndex,
            int colNo,
            out string ebat,
            out string donati,
            out string etriye)
        {
            ebat = donati = etriye = null;
            if (data == null || floors == null || floorIndex < 0 || floorIndex >= floors.Count) return false;
            var fmt = BuildGprFloorKeyFormats(floors);
            if (floorIndex >= fmt.Length) return false;
            var fk = fmt[floorIndex];
            foreach (var key in GprDataKeysForFloorColumn(fk.StoryPrefix, fk.HyphenBeforeColNo, colNo))
            {
                if (!data.TryGetValue(key, out var t)) continue;
                if (string.IsNullOrWhiteSpace(ebat) && !string.IsNullOrWhiteSpace(t.ebat)) ebat = t.ebat;
                if (string.IsNullOrWhiteSpace(donati) && !string.IsNullOrWhiteSpace(t.donati)) donati = t.donati;
                if (string.IsNullOrWhiteSpace(etriye) && !string.IsNullOrWhiteSpace(t.etriye)) etriye = t.etriye;
            }
            return !string.IsNullOrWhiteSpace(donati) || !string.IsNullOrWhiteSpace(etriye) || !string.IsNullOrWhiteSpace(ebat);
        }

        /// <summary>Kat/kolon hücresinin düşey donatı yazısını değiştirir (donatının okunduğu anahtar).</summary>
        public static bool TrySetKolonBetonarmeDonati(
            Dictionary<string, (string ebat, string donati, string etriye)> data,
            IReadOnlyList<FloorInfo> floors,
            int floorIndex,
            int colNo,
            string donati)
        {
            if (data == null || floors == null || floorIndex < 0 || floorIndex >= floors.Count) return false;
            var fmt = BuildGprFloorKeyFormats(floors);
            if (floorIndex >= fmt.Length) return false;
            var fk = fmt[floorIndex];
            foreach (var key in GprDataKeysForFloorColumn(fk.StoryPrefix, fk.HyphenBeforeColNo, colNo))
            {
                if (!data.TryGetValue(key, out var t) || string.IsNullOrWhiteSpace(t.donati)) continue;
                data[key] = (t.ebat, donati, t.etriye);
                return true;
            }
            return false;
        }

        /// <summary>GPR kiriş betonarme anahtar adayları (ör. KB-001, K1-01); kolonun S öneki yerine K.</summary>
        public static List<string> GprKirisAnahtarlari(IReadOnlyList<FloorInfo> floors, int floorIndex, int beamNo)
        {
            var list = new List<string>();
            if (floors == null || floorIndex < 0 || floorIndex >= floors.Count) return list;
            var fmt = BuildGprFloorKeyFormats(floors);
            if (floorIndex >= fmt.Length) return list;
            var fk = fmt[floorIndex];
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var k in GprDataKeysForFloorColumn(fk.StoryPrefix, fk.HyphenBeforeColNo, beamNo))
            {
                if (string.IsNullOrEmpty(k) || char.ToUpperInvariant(k[0]) != 'S') continue;
                string kk = "K" + k.Substring(1);
                if (seen.Add(kk)) list.Add(kk);
            }
            return list;
        }

        /// <summary>Kat/kolon düşey donatısının okunduğu GPR anahtarı (ör. S1-03).</summary>
        public static bool TryGetKolonBetonarmeDonatiKey(
            Dictionary<string, (string ebat, string donati, string etriye)> data,
            IReadOnlyList<FloorInfo> floors,
            int floorIndex,
            int colNo,
            out string key,
            out string donati)
        {
            key = null;
            donati = null;
            if (data == null || floors == null || floorIndex < 0 || floorIndex >= floors.Count) return false;
            var fmt = BuildGprFloorKeyFormats(floors);
            if (floorIndex >= fmt.Length) return false;
            var fk = fmt[floorIndex];
            foreach (var k in GprDataKeysForFloorColumn(fk.StoryPrefix, fk.HyphenBeforeColNo, colNo))
            {
                if (!data.TryGetValue(k, out var t) || string.IsNullOrWhiteSpace(t.donati)) continue;
                key = k;
                donati = t.donati;
                return true;
            }
            return false;
        }

        /// <summary>
        /// GPR KOLON BETONARME satırında sol hücre "Hcr" ise o kat/eleman kritik perde yüksekliği içindedir
        /// (TBDY 2018 7.6.2.2 / 7.13.2.4).
        /// </summary>
        public static bool TryGetKolonBetonarmeHcr(
            HashSet<string> hcrKeys,
            IReadOnlyList<FloorInfo> floors,
            int floorIndex,
            int colNo)
        {
            if (hcrKeys == null || hcrKeys.Count == 0 || floors == null || floorIndex < 0 || floorIndex >= floors.Count)
                return false;
            var fmt = BuildGprFloorKeyFormats(floors);
            if (floorIndex >= fmt.Length) return false;
            var fk = fmt[floorIndex];
            foreach (var key in GprDataKeysForFloorColumn(fk.StoryPrefix, fk.HyphenBeforeColNo, colNo))
            {
                if (hcrKeys.Contains(key)) return true;
            }
            return false;
        }

        private static readonly Regex SarilmaKolSatirRx = new Regex(
            @"^[^A-Za-z0-9]*(S[A-Z0-9]*-?\d+)\s*[^A-Za-z0-9]+Malz.*?b/d\s*=\s*(\d+(?:[.,]\d+)?)\s*[^\d\s]\s*(\d+(?:[.,]\d+)?).*?X/Y\s*kol\s*:\s*(\d+)\s*/\s*(\d+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
        private static readonly Regex SarilmaBkRx = new Regex(
            @"^[^A-Za-z0-9]*([XY])\s*yonu\s*[^A-Za-z0-9]*bk\s*=\s*(\d+(?:[.,]\d+)?)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// GPR "KOLON SARILMA BÖLGESİ ENİNE DONATI KONTROLU TBDY2018-7.3.4" tablosu:
        /// eleman → X/Y kol (etriye + çiroz kol adedi) ve bk (kolların dizildiği çekirdek boyu, cm).
        /// bk satırı yoksa X yönü kolları d, Y yönü kolları b boyunca dizilir.
        /// </summary>
        public static Dictionary<string, (int xKol, int yKol, double bkX, double bkY)> ParseKolonSarilmaKolFromLines(string[] lines)
        {
            var result = new Dictionary<string, (int xKol, int yKol, double bkX, double bkY)>(StringComparer.OrdinalIgnoreCase);
            if (lines == null) return result;
            double Num(string s) => double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
            int son = GprRadyeAyir.IlkRaporSatiri(lines);
            if (son < 0) son = lines.Length;
            for (int i = 0; i < son; i++)
            {
                string ln = lines[i];
                if (string.IsNullOrEmpty(ln) || ln.IndexOf("kol:", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var m = SarilmaKolSatirRx.Match(ln);
                if (!m.Success) continue;
                string key = m.Groups[1].Value.Trim().ToUpperInvariant();
                if (result.ContainsKey(key)) continue;
                double b = Num(m.Groups[2].Value), d = Num(m.Groups[3].Value);
                int.TryParse(m.Groups[4].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int xKol);
                int.TryParse(m.Groups[5].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int yKol);
                if (xKol <= 0 || yKol <= 0) continue;
                double bkX = Math.Max(0, d - 8.0), bkY = Math.Max(0, b - 8.0);
                for (int j = i + 1; j < Math.Min(lines.Length, i + 8); j++)
                {
                    string lj = lines[j];
                    if (string.IsNullOrEmpty(lj)) continue;
                    if (SarilmaKolSatirRx.IsMatch(lj)) break;
                    var mb = SarilmaBkRx.Match(lj);
                    if (!mb.Success) continue;
                    double bk = Num(mb.Groups[2].Value);
                    if (bk <= 0) continue;
                    if (char.ToUpperInvariant(mb.Groups[1].Value[0]) == 'X') bkX = bk;
                    else bkY = bk;
                }
                result[key] = (xKol, yKol, bkX, bkY);
            }
            return result;
        }

        public static bool TryGetKolonSarilmaKol(
            Dictionary<string, (int xKol, int yKol, double bkX, double bkY)> data,
            IReadOnlyList<FloorInfo> floors,
            int floorIndex,
            int colNo,
            out (int xKol, int yKol, double bkX, double bkY) kol)
        {
            kol = default;
            if (data == null || data.Count == 0 || floors == null || floorIndex < 0 || floorIndex >= floors.Count)
                return false;
            var fmt = BuildGprFloorKeyFormats(floors);
            if (floorIndex >= fmt.Length) return false;
            var fk = fmt[floorIndex];
            foreach (var key in GprDataKeysForFloorColumn(fk.StoryPrefix, fk.HyphenBeforeColNo, colNo))
            {
                if (data.TryGetValue(key, out kol)) return true;
            }
            return false;
        }

        /// <summary>GPR anahtarından kat öneği ve kolon no (S4B-01 STA4CAD, SB01, SB2-01, SB-21, S1-02).</summary>
        private static bool TryParseGprStoryKey(string key, out string storyPrefix, out int columnNo)
        {
            storyPrefix = null;
            columnNo = 0;
            if (string.IsNullOrWhiteSpace(key)) return false;
            key = key.Trim().ToUpperInvariant();
            var m = Regex.Match(key, @"^(S\d+)B-(\d+)$");
            if (m.Success)
            {
                storyPrefix = m.Groups[1].Value + "B";
                return int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out columnNo);
            }
            // Çoklu bodrum / kat: SB2-01 → önek SB2 (önce tireli çok haneli biçim)
            m = Regex.Match(key, @"^(SB|SZ|SA|SC)(\d+)-(\d+)$");
            if (m.Success)
            {
                storyPrefix = m.Groups[1].Value + m.Groups[2].Value;
                return int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out columnNo);
            }
            m = Regex.Match(key, @"^(SB|SZ|SA|SC)(\d+)$");
            if (m.Success)
            {
                storyPrefix = m.Groups[1].Value;
                return int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out columnNo);
            }
            m = Regex.Match(key, @"^(SB|SZ|SA|SC)-(\d+)$");
            if (m.Success)
            {
                storyPrefix = m.Groups[1].Value;
                return int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out columnNo);
            }
            m = Regex.Match(key, @"^(S\d+)-(\d+)$");
            if (m.Success)
            {
                storyPrefix = m.Groups[1].Value;
                return int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out columnNo);
            }
            return false;
        }

        /// <summary>GPR 9. sütun etriye: (etriye) ve [ ] kaldırılır; başta rakam+ø ise araya x → 3xø8/15/8.</summary>
        public static string FormatEtriyeForTableDisplay(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            string s = raw.Trim();
            s = Regex.Replace(s, @"\s*\(etriye\)\s*$", "", RegexOptions.IgnoreCase).Trim();
            s = s.Replace("[", string.Empty).Replace("]", string.Empty);
            s = NormalizeDiameterSymbol(s.Trim());
            s = Regex.Replace(s, @"^(\d+)(\u00F8|\u03C6|\u03A6)", "$1x$2");
            s = ReplaceTimesWithAsciiX(s);
            return string.IsNullOrEmpty(s) ? null : s;
        }

        private static int CountGprInvertedExclamationColumns(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            return s.Split('\u00A1').Length;
        }

        private static byte[][] SplitFileIntoRawLines(byte[] b)
        {
            var lines = new List<byte[]>(Math.Max(256, b.Length / 64));
            int start = 0;
            for (int i = 0; i <= b.Length; i++)
            {
                if (i < b.Length && b[i] != (byte)'\n' && b[i] != (byte)'\r')
                    continue;
                int len = i - start;
                ReadOnlySpan<byte> span = len <= 0 ? ReadOnlySpan<byte>.Empty : new ReadOnlySpan<byte>(b, start, len);
                while (span.Length > 0 && span[span.Length - 1] == (byte)'\r')
                    span = span.Slice(0, span.Length - 1);
                lines.Add(span.Length == 0 ? Array.Empty<byte>() : span.ToArray());
                if (i < b.Length && b[i] == (byte)'\r' && i + 1 < b.Length && b[i + 1] == (byte)'\n')
                    i++;
                start = i + 1;
            }
            return lines.ToArray();
        }

        /// <summary>GPR: satır metni (başlık, Panel); donatı hücresi ayrıca ham bayıttan okunur.</summary>
        private static void LoadGprFileLines(string filePath, out string[] textLines, out byte[][] rawLines)
        {
            byte[] b = File.ReadAllBytes(filePath);
            rawLines = SplitFileIntoRawLines(b);
            var utf8 = new UTF8Encoding(false, false);
            if (!WindowsAnsiEncodings.TryGet(1252, out Encoding win1252))
                win1252 = utf8;
            textLines = new string[rawLines.Length];
            for (int k = 0; k < rawLines.Length; k++)
            {
                byte[] lb = rawLines[k];
                string u = utf8.GetString(lb);
                string w = win1252.GetString(lb);
                int cu = CountGprInvertedExclamationColumns(u);
                int cw = CountGprInvertedExclamationColumns(w);
                bool uBad = u.IndexOf('\uFFFD') >= 0;
                textLines[k] = (uBad || cu < 8) && cw >= 10 ? w : u;
            }
        }

        private static string[] ReadGprPrnLines(string filePath)
        {
            byte[] b = File.ReadAllBytes(filePath);
            int n = Math.Min(b.Length, 600000);
            int utf8Delim = 0;
            int winDelim = 0;
            for (int i = 0; i < n - 1; i++)
            {
                if (b[i] == 0xC2 && b[i + 1] == 0xA1)
                {
                    utf8Delim++;
                    i++;
                }
                else if (b[i] == 0xA1 && (i == 0 || b[i - 1] != 0xC2))
                    winDelim++;
            }
            Encoding enc;
            if (utf8Delim >= 25 && utf8Delim >= winDelim)
                enc = new UTF8Encoding(false, false);
            else if (winDelim >= 25 || winDelim > utf8Delim * 2)
                enc = WindowsAnsiEncodings.TryGet(1252, out Encoding e1252a) ? e1252a : new UTF8Encoding(false, false);
            else
                enc = new UTF8Encoding(false, false);
            return enc.GetString(b).Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        }

        /// <summary>GPR: "… Kolon Moment büyütme katsayısı" dipnotu — bundan sonrası (temel vb.) kolon donatısı değildir.</summary>
        private static bool IsGprKolonMomentBuyutmeFootnoteLine(string rawLine, byte[] rawBytes)
        {
            if (string.IsNullOrEmpty(rawLine)) return false;
            string s = rawLine.Trim();
            if (s.IndexOf("BETONARME HESAP", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            int ik = s.IndexOf("Kolon", StringComparison.OrdinalIgnoreCase);
            int im = s.IndexOf("Moment", StringComparison.OrdinalIgnoreCase);
            if (ik < 0 || im < 0 || im < ik)
            {
                if (rawBytes == null || rawBytes.Length < 20) return false;
                if (!GprRawLineContainsAscii(rawBytes, "MOMENT")) return false;
                if (GprRawLineContainsAscii(rawBytes, "BETONARME HESAP")) return false;
                s = WindowsAnsiEncodings.TryGet(1252, out Encoding e1252n) ? e1252n.GetString(rawBytes) : Encoding.UTF8.GetString(rawBytes);
                ik = s.IndexOf("Kolon", StringComparison.OrdinalIgnoreCase);
                im = s.IndexOf("Moment", StringComparison.OrdinalIgnoreCase);
                if (ik < 0 || im < 0 || im < ik) return false;
            }
            int p = im + 6;
            while (p < s.Length && char.IsWhiteSpace(s[p])) p++;
            if (p < s.Length && (s[p] == 'b' || s[p] == 'B')) return true;
            if (s.IndexOf("katsay", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (rawBytes != null && GprRawLineContainsAscii(rawBytes, "KATSAY")) return true;
            return false;
        }

        /// <summary>
        /// Ardışık GPR kolon tablolarında hep SB-01 kullanılıyorsa bir önceki bloğun SB-* anahtarlarını SB{n}-* olarak saklar (üzerine yazılmadan önce).
        /// </summary>
        private static void GprPromoteGenericSbKeysToIndexedBasement(
            Dictionary<string, (string ebat, string donati, string etriye)> result,
            int previousSectionIndex,
            HashSet<string> hcrKeys = null,
            Dictionary<string, (int donLine, int asLine)> konum = null)
        {
            if (result == null || result.Count == 0 || previousSectionIndex < 1) return;
            string idx = previousSectionIndex.ToString(CultureInfo.InvariantCulture);
            foreach (var kv in result.ToList())
            {
                var m = Regex.Match(kv.Key ?? string.Empty, @"^SB-(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                if (!m.Success) continue;
                string nk = "SB" + idx + "-" + m.Groups[1].Value;
                if (result.ContainsKey(nk)) continue;
                result[nk] = kv.Value;
                if (hcrKeys != null && hcrKeys.Contains(kv.Key))
                    hcrKeys.Add(nk);
                if (konum != null && konum.TryGetValue(kv.Key, out var kn))
                    konum[nk] = kn;
            }
        }

        /// <summary>
        /// GPR kolon betonarme tablosu: anahtar → donatı hücresinin ve ΣAs/Ac hücresinin ham satır indeksi
        /// (<see cref="ParseKolonBetonarmeFromFile(string, out string, out HashSet{string})"/> ile aynı anahtarlar).
        /// </summary>
        public static Dictionary<string, (string ebat, string donati, string etriye)> ParseKolonBetonarmeKonumlari(
            string filePath, out Dictionary<string, (int donLine, int asLine)> konum, out string error)
        {
            konum = new Dictionary<string, (int donLine, int asLine)>(StringComparer.OrdinalIgnoreCase);
            return ParseKolonBetonarmeFromFile(filePath, out error, out _, konum);
        }

        /// <summary>Kolon id (örn. SB-01) -> (ebat, donati, etriye). GPR: birden fazla bodrumda ardışık KOLON BETONARME blokları; her blok ayrı okunur (.prn ile aynı mantık).</summary>
        public static Dictionary<string, (string ebat, string donati, string etriye)> ParseKolonBetonarmeFromFile(string filePath, out string error)
        {
            return ParseKolonBetonarmeFromFile(filePath, out error, out _);
        }

        public static Dictionary<string, (string ebat, string donati, string etriye)> ParseKolonBetonarmeFromFile(string filePath, out string error, out HashSet<string> hcrKeys)
        {
            return ParseKolonBetonarmeFromFile(filePath, out error, out hcrKeys, null);
        }

        private static Dictionary<string, (string ebat, string donati, string etriye)> ParseKolonBetonarmeFromFile(
            string filePath, out string error, out HashSet<string> hcrKeys,
            Dictionary<string, (int donLine, int asLine)> konum)
        {
            error = null;
            hcrKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase);
            bool isGpr = filePath.EndsWith(".gpr", StringComparison.OrdinalIgnoreCase);
            string[] lines;
            byte[][] gprRawLines = null;
            try
            {
                if (isGpr)
                    LoadGprFileLines(filePath, out lines, out gprRawLines);
                else
                    lines = ReadGprPrnLines(filePath);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return result;
            }

            if (isGpr && gprRawLines != null)
            {
                int gprSearchFrom = 0;
                int gprSectionCount = 0;
                Dictionary<(int i, int j), string> gprNodeNames = null;
                while (gprSearchFrom < lines.Length)
                {
                    int iKolon = -1;
                    for (int j = gprSearchFrom; j < lines.Length; j++)
                    {
                        string c = StripGprLinePrefix(lines[j] ?? string.Empty);
                        if (c.IndexOf("KOLON BETONARME HESAP", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            iKolon = j;
                            break;
                        }
                        if (j < gprRawLines.Length && GprRawLineContainsKolonHeader(gprRawLines[j]))
                        {
                            iKolon = j;
                            break;
                        }
                    }
                    if (iKolon < 0)
                    {
                        if (gprSectionCount == 0)
                            error = "KOLON BETONARME HESAP SONUCLARI bolumu bulunamadi.";
                        break;
                    }
                    gprSectionCount++;
                    if (gprSectionCount >= 2)
                        GprPromoteGenericSbKeysToIndexedBasement(result, gprSectionCount - 1, null, konum);
                    int iEnd = lines.Length;
                    bool foundEnd = false;
                    for (int j = iKolon + 1; j < lines.Length; j++)
                    {
                        byte[] rb = j < gprRawLines.Length ? gprRawLines[j] : null;
                        string raw = lines[j] ?? string.Empty;
                        string c = StripGprLinePrefix(raw);
                        if (GprRadyeAyir.RaporBaslangici(c) || GprRadyeAyir.RaporBaslangici(raw))
                        {
                            iEnd = j;
                            foundEnd = true;
                            break;
                        }
                        if (IsGprKolonMomentBuyutmeFootnoteLine(raw, rb))
                        {
                            iEnd = j;
                            foundEnd = true;
                            break;
                        }
                        // İkinci ve sonraki bodrum tabloları: yeni başlık (dipnottan önce de gelebilir)
                        if (j > iKolon + 1 &&
                            (c.IndexOf("KOLON BETONARME HESAP", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             (rb != null && GprRawLineContainsKolonHeader(rb))))
                        {
                            iEnd = j;
                            foundEnd = true;
                            break;
                        }
                    }
                    if (!foundEnd)
                    {
                        for (int j = iKolon + 1; j < lines.Length; j++)
                        {
                            string c = StripGprLinePrefix(lines[j] ?? string.Empty);
                            byte[] rb = j < gprRawLines.Length ? gprRawLines[j] : null;
                            if (IsGprTemelBetonarmeSectionHeader(c, rb))
                            {
                                iEnd = j;
                                break;
                            }
                        }
                    }
                    if (gprSectionCount == 1)
                        gprNodeNames = LoadGprKolonNodeNumbers(filePath);
                    AppendKolonBetonarmeSection(lines, iKolon + 1, isGpr, result, hcrKeys, gprRawLines, iEnd, true, gprNodeNames, konum);
                    int nextFrom = iEnd;
                    if (nextFrom <= iKolon)
                        nextFrom = iKolon + 1;
                    gprSearchFrom = nextFrom;
                }
                if (gprSectionCount > 0)
                    GprPromoteGenericSbKeysToIndexedBasement(result, gprSectionCount, hcrKeys, konum);
                return result;
            }

            int searchFrom = 0;
            int sectionCount = 0;
            while (searchFrom < lines.Length)
            {
                int headerIdx = -1;
                for (int j = searchFrom; j < lines.Length; j++)
                {
                    string c = StripGprLinePrefix(lines[j] ?? string.Empty);
                    if (c.IndexOf("KOLON BETONARME HESAP", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        headerIdx = j;
                        break;
                    }
                }
                if (headerIdx < 0)
                    break;
                sectionCount++;
                searchFrom = AppendKolonBetonarmeSection(lines, headerIdx + 1, isGpr, result, hcrKeys, null, int.MaxValue, false);
            }

            if (sectionCount == 0)
            {
                error = "KOLON BETONARME HESAP SONUCLARI bolumu bulunamadi.";
                return result;
            }

            return result;
        }

        /// <summary>GPR satırında ASCII alt dize (kodlama bozuk olsa bile bayt düzeyinde).</summary>
        private static bool GprRawLineContainsAscii(byte[] line, string asciiNeedle)
        {
            if (line == null || string.IsNullOrEmpty(asciiNeedle)) return false;
            byte[] n = Encoding.ASCII.GetBytes(asciiNeedle);
            if (line.Length < n.Length) return false;
            for (int i = 0; i <= line.Length - n.Length; i++)
            {
                bool ok = true;
                for (int j = 0; j < n.Length && ok; j++)
                {
                    byte a = line[i + j];
                    byte b = n[j];
                    if (a >= (byte)'a' && a <= (byte)'z') a = (byte)(a - 32);
                    if (b >= (byte)'a' && b <= (byte)'z') b = (byte)(b - 32);
                    if (a != b) ok = false;
                }
                if (ok) return true;
            }
            return false;
        }

        private static bool GprRawLineContainsKolonHeader(byte[] line)
        {
            return line != null && line.Length >= 22 && GprRawLineContainsAscii(line, "KOLON BETONARME HESAP");
        }

        /// <summary>
        /// GPR sayfa çerçevesi: "38,10,84" / "54,10,94" / "3,10,67" — KOLON tablosu bu satırdan önce biter;
        /// sonraki sayfada tekrar KOLON BETONARME ile devam eder (a_klc, ia_c_blk_td, SL_09 ortak desen).
        /// </summary>
        private static bool IsGprKolonTablePageBreakLine(string rawLine)
        {
            if (string.IsNullOrWhiteSpace(rawLine)) return false;
            string s = rawLine.Trim();
            var m = Regex.Match(s, @"^(\d{1,3}),(10),(\d{1,4})\s*$", RegexOptions.CultureInvariant);
            if (!m.Success) return false;
            if (!int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a))
                return false;
            if (!int.TryParse(m.Groups[3].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int c))
                return false;
            if (a >= 130) return false;
            if (a < 1 || a > 250) return false;
            if (c < 8 || c > 500) return false;
            return true;
        }

        /// <summary>KOLON BETONARME tablosu biter (TEMEL BETONARME = bağ kirişi vb.; kolon donatısı buradan okunmaz).</summary>
        private static bool IsGprTemelBetonarmeSectionHeader(string content, byte[] rawLine)
        {
            if (!string.IsNullOrEmpty(content) &&
                content.IndexOf("TEMEL BETONARME", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            return rawLine != null && GprRawLineContainsAscii(rawLine, "TEMEL BETONARME");
        }

        private static string GetGprDonatiCellForRow(string content, bool isGpr, byte[] rawLine)
        {
            if (!isGpr || rawLine == null || rawLine.Length == 0)
                return GetGprDonatiCell(content, isGpr);
            string fromBytes = ExtractGprDonatiCellFromRawLine(rawLine);
            if (!string.IsNullOrWhiteSpace(fromBytes) && LooksLikeGprDonatiOrEtriyeText(fromBytes))
                return fromBytes.Trim();
            string fallback = GetGprDonatiCell(content, isGpr);
            if (!string.IsNullOrWhiteSpace(fallback) && LooksLikeGprDonatiOrEtriyeText(fallback))
                return fallback.Trim();
            return string.IsNullOrWhiteSpace(fromBytes) ? fallback : fromBytes.Trim();
        }

        /// <summary>
        /// Sol hücre Hcr (MS_A_01 SB-20: kutu içinde " Hcr", satır başı).
        /// TBDY 2018 kritik perde yüksekliği.
        /// </summary>
        private static bool GprKolonBlockLineHasHcr(string content, byte[] rawBytes)
        {
            if (!string.IsNullOrEmpty(content))
            {
                int i = content.IndexOf("Hcr", StringComparison.OrdinalIgnoreCase);
                if (i >= 0 && i < 40)
                {
                    int cut = content.IndexOf("X-(", StringComparison.OrdinalIgnoreCase);
                    if (cut < 0) cut = content.IndexOf("x =", StringComparison.OrdinalIgnoreCase);
                    if (cut < 0 || i < cut)
                        return true;
                }
            }
            if (rawBytes == null || rawBytes.Length < 3) return false;
            int n = Math.Min(rawBytes.Length, 96);
            for (int i = 0; i <= n - 3; i++)
            {
                byte a = rawBytes[i];
                if ((a == (byte)'H' || a == (byte)'h') &&
                    rawBytes[i + 1] == (byte)'c' &&
                    rawBytes[i + 2] == (byte)'r')
                    return true;
            }
            return false;
        }

        private static readonly Regex GprKolonNodeRx = new Regex(
            @"(?<![A-Za-z])([IJ]):\s*(\d+)", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        /// <summary>
        /// GPR yanındaki .COL (900 bayt; +0/+2 int16 üst/alt düğüm) ve .ST4 /Columns Data/ (aynı sıra):
        /// (I, J) → kolon numarası metni (adım 1000 ise "014", 100 ise "14"). Dosya yoksa null.
        /// </summary>
        private static Dictionary<(int i, int j), string> LoadGprKolonNodeNumbers(string gprPath)
        {
            try
            {
                string st4 = Path.ChangeExtension(gprPath, ".st4");
                string col = Path.ChangeExtension(gprPath, ".COL");
                if (!File.Exists(st4) || !File.Exists(col)) return null;
                string[] l = File.ReadAllLines(st4, Encoding.ASCII);
                int step = 0;
                for (int k = 4; k <= 5 && k < l.Length && step == 0; k++)
                {
                    string[] p = l[k].Split(',');
                    if (p.Length >= 5 && int.TryParse(p[4].Trim(), out int s) && (s == 100 || s == 1000)) step = s;
                }
                var ids = new List<int>();
                int at = Array.FindIndex(l, x => x.StartsWith("/Columns Data/", StringComparison.OrdinalIgnoreCase));
                if (at < 0) return null;
                for (int k = at + 1; k + 2 < l.Length && !l[k].StartsWith("/"); k += 3)
                {
                    if (!int.TryParse(l[k].Split(',')[0].Trim(), out int id) || id == 0) break;
                    ids.Add(id);
                }
                if (ids.Count == 0) return null;
                // Poligon kolonlar COL'de normal kolonlardan sonra, /Polygon columns/ sırasıyla (2 satır).
                int pat = Array.FindIndex(l, x => x.StartsWith("/Polygon columns/", StringComparison.OrdinalIgnoreCase));
                if (pat >= 0)
                    for (int k = pat + 1; k + 1 < l.Length && !l[k].StartsWith("/"); k += 2)
                    {
                        if (!int.TryParse(l[k].Split(',')[0].Trim(), out int id) || id == 0) break;
                        ids.Add(id);
                    }
                if (step == 0) step = ids.Max() >= 10000 ? 1000 : 100;
                byte[] b = File.ReadAllBytes(col);
                int rec = BeykentOrtak.Sta4KayitDuzeni.Col(b.Length, st4, ids.Count).Boy;   // V14 900, V15 1124; +0/+2 yerinde
                if (b.Length / rec < ids.Count) return null;
                var map = new Dictionary<(int i, int j), string>();
                for (int r = 0; r < ids.Count; r++)
                {
                    int ni = BitConverter.ToInt16(b, r * rec), nj = BitConverter.ToInt16(b, r * rec + 2);
                    if (ni <= 0 || nj <= 0) continue;
                    map[(ni, nj)] = (ids[r] % step).ToString(step == 1000 ? "000" : "00", CultureInfo.InvariantCulture);
                }
                return map;
            }
            catch
            {
                return null;
            }
        }

        private static int AppendKolonBetonarmeSection(
            string[] lines,
            int startIdx,
            bool isGpr,
            Dictionary<string, (string ebat, string donati, string etriye)> result,
            HashSet<string> hcrKeys = null,
            byte[][] gprRawLines = null,
            int lineEndExclusive = int.MaxValue,
            bool gprKolonWindowOnly = false,
            Dictionary<(int i, int j), string> nodeNames = null,
            Dictionary<string, (int donLine, int asLine)> konum = null)
        {
            // Çoklu bodrum: SB2-01 önce yakalanmalı; aksi halde S[BZAC]\d{1,4} yalnızca SB2 (kolon 2 sanılır).
            // S2B-01: STA4CAD çoklu bodrum; S2-01 normal kat — S\d+B-\d+ önce olmalı
            var colIdRegex = new Regex(@"\b(S\d+B-\d+|S[BZAC]\d+-\d+|S\d+-\d+|S[BZAC]-\d+|S[BZAC]\d{1,4})\b", RegexOptions.IgnoreCase);
            var bxRegex = new Regex(@"Bx[=\s]*(\d+)", RegexOptions.IgnoreCase);
            var byRegex = new Regex(@"By[=\s]*(\d+)", RegexOptions.IgnoreCase);
            var polygonRegex = new Regex(@"Polygon", RegexOptions.IgnoreCase);

            int end = lineEndExclusive >= lines.Length ? lines.Length : lineEndExclusive;
            if (end < startIdx) end = startIdx;

            string currentId = null;
            string currentBx = null, currentBy = null;
            string currentDonati = null, currentEtriye = null;
            bool inBlock = false;
            bool currentHcr = false;
            int currentNodeI = 0, currentNodeJ = 0;
            int currentDonLine = -1, currentAsLine = -1;

            void FlushCurrent()
            {
                if (currentId != null && (currentDonati != null || currentEtriye != null))
                {
                    // STA kolon adını 6 karaktere keser (S3B-014 → S3B-01); I/J düğümüyle gerçek ada dön.
                    int tire = currentId.IndexOf('-');
                    if (nodeNames != null && tire > 0 && currentNodeI > 0 && currentNodeJ > 0 &&
                        nodeNames.TryGetValue((currentNodeI, currentNodeJ), out string kolonNo))
                    {
                        string tamAd = currentId.Substring(0, tire + 1) + kolonNo;
                        if (tamAd.Length > currentId.Length &&
                            tamAd.StartsWith(currentId, StringComparison.OrdinalIgnoreCase))
                            currentId = tamAd;
                    }
                    string ebat = GetEbatString(currentBx, currentBy, currentBx != null && currentBx.Equals("Polygon", StringComparison.OrdinalIgnoreCase));
                    result[currentId] = (NormalizeDiameterSymbol(ebat ?? ""), NormalizeDiameterSymbol(currentDonati ?? ""), NormalizeDiameterSymbol(currentEtriye ?? ""));
                    if (currentHcr && hcrKeys != null)
                        hcrKeys.Add(currentId);
                    if (konum != null && currentDonLine >= 0)
                        konum[currentId] = (currentDonLine, currentAsLine);
                }
                currentHcr = false;
                currentDonLine = -1;
                currentAsLine = -1;
                currentNodeI = 0;
                currentNodeJ = 0;
            }

            for (int i = startIdx; i < end; i++)
            {
                string raw = lines[i] ?? string.Empty;
                string content = StripGprLinePrefix(raw).Trim();
                if (content.Length == 0) continue;
                byte[] rawForHeader = (gprRawLines != null && i < gprRawLines.Length) ? gprRawLines[i] : null;
                if (isGpr && IsGprKolonTablePageBreakLine(raw))
                {
                    FlushCurrent();
                    currentId = null;
                    currentBx = null;
                    currentBy = null;
                    currentDonati = null;
                    currentEtriye = null;
                    inBlock = false;
                    continue;
                }
                if (IsGprTemelBetonarmeSectionHeader(content, rawForHeader))
                {
                    FlushCurrent();
                    if (gprKolonWindowOnly) break;
                    return i + 1;
                }
                if (content.IndexOf("KOLON BETONARME HESAP", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    FlushCurrent();
                    currentId = null;
                    currentBx = null;
                    currentBy = null;
                    currentDonati = null;
                    currentEtriye = null;
                    inBlock = false;
                    continue;
                }
                if (GprRawLineContainsKolonHeader(rawForHeader) && rawForHeader != null)
                {
                    FlushCurrent();
                    currentId = null;
                    currentBx = null;
                    currentBy = null;
                    currentDonati = null;
                    currentEtriye = null;
                    inBlock = false;
                    continue;
                }
                if (content.StartsWith("Panel ", StringComparison.OrdinalIgnoreCase) ||
                    content.IndexOf("POLIGON KOLON", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    FlushCurrent();
                    if (gprKolonWindowOnly)
                    {
                        currentId = null;
                        inBlock = false;
                        continue;
                    }
                    return i + 1;
                }

                var idMatch = colIdRegex.Match(content);
                if (idMatch.Success && idMatch.Index < 20)
                {
                    FlushCurrent();
                    currentId = idMatch.Groups[1].Value.Trim().ToUpperInvariant();
                    currentBx = null; currentBy = null; currentDonati = null; currentEtriye = null;
                    inBlock = true;
                    currentHcr = false;

                    var bx = bxRegex.Match(content);
                    if (bx.Success) currentBx = bx.Groups[1].Value;
                    var by = byRegex.Match(content);
                    if (by.Success) currentBy = by.Groups[1].Value;
                    if (polygonRegex.IsMatch(content)) { currentBx = "Polygon"; currentBy = null; }

                    byte[] rawBytes = (gprRawLines != null && i < gprRawLines.Length) ? gprRawLines[i] : null;
                    string donatiCell = GetGprDonatiCellForRow(content, isGpr, rawBytes);
                    SplitDonatiEtriye(donatiCell, out string don, out string et);
                    if (!string.IsNullOrEmpty(don) && !GprColumnIdInDonatiCell.IsMatch(don.Trim()))
                    {
                        currentDonati = don;
                        currentDonLine = i;
                    }
                    if (!string.IsNullOrEmpty(et)) currentEtriye = et;
                }
                else if (inBlock && currentId != null)
                {
                    if (nodeNames != null)
                    {
                        var mNode = GprKolonNodeRx.Match(content);
                        if (mNode.Success && int.TryParse(mNode.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int node))
                        {
                            if (mNode.Groups[1].Value == "I") currentNodeI = node; else currentNodeJ = node;
                        }
                    }
                    if (GprKolonBlockLineHasHcr(content, (gprRawLines != null && i < gprRawLines.Length) ? gprRawLines[i] : null))
                        currentHcr = true;
                    var by = byRegex.Match(content);
                    if (by.Success) currentBy = by.Groups[1].Value;
                    if (polygonRegex.IsMatch(content)) { currentBx = "Polygon"; currentBy = null; }
                    byte[] rawBytes2 = (gprRawLines != null && i < gprRawLines.Length) ? gprRawLines[i] : null;
                    string donatiCell = GetGprDonatiCellForRow(content, isGpr, rawBytes2);
                    SplitDonatiEtriye(donatiCell, out string don, out string et);
                    if (!string.IsNullOrEmpty(et)) currentEtriye = et;
                    if (!string.IsNullOrEmpty(don) && !GprColumnIdInDonatiCell.IsMatch(don.Trim()) && currentDonati == null)
                    {
                        currentDonati = don;
                        currentDonLine = i;
                    }
                    if (currentAsLine < 0 && content.IndexOf("As/Ac", StringComparison.OrdinalIgnoreCase) >= 0)
                        currentAsLine = i;
                }
            }
            FlushCurrent();
            return lines.Length;
        }

        private static string StripGprLinePrefix(string line)
        {
            if (string.IsNullOrEmpty(line)) return line;
            var m = Regex.Match(line.Trim(), @"^\d+,\d+,\d+,\d+,-?\d+,\d+\s*");
            return m.Success ? line.Trim().Substring(m.Length) : line.Trim();
        }

        private static string GetLastTableColumn(string line)
        {
            char[] sep = { '\u00a7', '\u00c0', '\u00c1', '\u00c2', '\u00c3', '\u00c4', '\u00c5', '\u00c6', '\u00c7', '\u00d9', '\u00da', '\u00db', '\u00dc', '\u00dd', '\u00de', '\u00df', '\u00b5', '\u00b6', '\u00b7', '\u00af', '\u00b0', '\u00b1', '\u00b2', '\u00b3', '\u00b4', '¡', '¦', '|', '\t' };
            string s = line.Trim();
            int maxLast = -1;
            foreach (char c in sep)
            {
                int last = s.LastIndexOf(c);
                if (last > maxLast) maxLast = last;
            }
            if (maxLast >= 0 && maxLast < s.Length - 1)
                s = s.Substring(maxLast + 1).Trim();
            return s.Trim();
        }

        private static void SplitDonatiEtriye(string cell, out string donati, out string etriye)
        {
            donati = null; etriye = null;
            if (string.IsNullOrWhiteSpace(cell)) return;
            int idx = cell.IndexOf("(etriye)", StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                etriye = cell.Substring(0, idx).Trim();
                if (etriye.StartsWith("ø", StringComparison.Ordinal) || etriye.StartsWith("Ã¸", StringComparison.Ordinal))
                    etriye = "ø" + etriye.TrimStart('ø', 'Ã', '¸');
                string rest = cell.Substring(idx + 8).Trim();
                if (rest.Length > 0) donati = rest;
            }
            else
                donati = cell;
        }

        private static string GetEbatString(string bx, string by, bool isPolygon)
        {
            if (isPolygon || (bx != null && bx.Equals("Polygon", StringComparison.OrdinalIgnoreCase)))
                return "Polygon";
            if (string.IsNullOrEmpty(bx) && string.IsNullOrEmpty(by)) return "";
            int bxi = 0, byi = 0;
            int.TryParse(bx, NumberStyles.Integer, CultureInfo.InvariantCulture, out bxi);
            int.TryParse(by, NumberStyles.Integer, CultureInfo.InvariantCulture, out byi);
            if (bxi == byi && bxi > 0) return "R= " + bxi.ToString(CultureInfo.InvariantCulture);
            if (bxi > 0 && byi > 0) return bxi.ToString(CultureInfo.InvariantCulture) + "/" + byi.ToString(CultureInfo.InvariantCulture);
            if (bxi > 0) return bxi.ToString(CultureInfo.InvariantCulture);
            if (byi > 0) return byi.ToString(CultureInfo.InvariantCulture);
            return bx ?? by ?? "";
        }

        /// <summary>B→SB + SB01 veya B-→SB-21. 1-→S1-02. Rakamsal katlarda kolondan önce daima tire.</summary>
        private struct GprFloorKeyFmt
        {
            public string StoryPrefix;
            public bool HyphenBeforeColNo;
        }

        private static GprFloorKeyFmt[] BuildGprFloorKeyFormats(IReadOnlyList<FloorInfo> floors)
        {
            if (floors == null || floors.Count == 0) return Array.Empty<GprFloorKeyFmt>();
            var arr = new GprFloorKeyFmt[floors.Count];
            for (int i = 0; i < floors.Count; i++)
                arr[i] = GetGprFloorKeyFormat(floors[i].ShortName, floors[i].Name);
            return arr;
        }

        private static GprFloorKeyFmt GetGprFloorKeyFormat(string shortName, string floorName)
        {
            string sn = (shortName ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(sn))
                return new GprFloorKeyFmt { StoryPrefix = GprPrefixFromFloorNameFallback(floorName), HyphenBeforeColNo = true };
            bool endsWithDash = sn.EndsWith("-", StringComparison.Ordinal);
            string token = endsWithDash ? sn.Substring(0, sn.Length - 1).Trim() : sn;
            if (token.Length == 0)
                return new GprFloorKeyFmt { StoryPrefix = GprPrefixFromFloorNameFallback(floorName), HyphenBeforeColNo = true };
            if (token.Length == 1 && char.IsLetter(token[0]))
            {
                char c = char.ToUpperInvariant(token[0]);
                string p = c == 'B' ? "SB" : c == 'Z' ? "SZ" : c == 'A' ? "SA" : c == 'C' ? "SC" : "S1";
                return new GprFloorKeyFmt { StoryPrefix = p, HyphenBeforeColNo = endsWithDash };
            }
            var mBodIdx = Regex.Match(token, @"^B(\d+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mBodIdx.Success && int.TryParse(mBodIdx.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bLev) && bLev > 0)
                return new GprFloorKeyFmt { StoryPrefix = "S" + bLev.ToString(CultureInfo.InvariantCulture) + "B", HyphenBeforeColNo = true };
            mBodIdx = Regex.Match(token, @"^(\d+)B$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mBodIdx.Success && int.TryParse(mBodIdx.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bLev2) && bLev2 > 0)
                return new GprFloorKeyFmt { StoryPrefix = "S" + bLev2.ToString(CultureInfo.InvariantCulture) + "B", HyphenBeforeColNo = true };
            if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0)
                return new GprFloorKeyFmt { StoryPrefix = "S" + n.ToString(CultureInfo.InvariantCulture), HyphenBeforeColNo = true };
            return new GprFloorKeyFmt { StoryPrefix = GprPrefixFromFloorNameFallback(floorName), HyphenBeforeColNo = true };
        }

        /// <summary>Kesit üstü etiket: SB-08 (80/35).</summary>
        public static string FormatKolonPerdeKesitEtiket(
            IReadOnlyList<FloorInfo> floors, int floorIndex, int colNo, double widthCm, double heightCm)
        {
            GprFloorKeyFmt fk;
            if (floors != null && floorIndex >= 0 && floorIndex < floors.Count)
                fk = GetGprFloorKeyFormat(floors[floorIndex].ShortName, floors[floorIndex].Name);
            else
                fk = new GprFloorKeyFmt { StoryPrefix = "S1", HyphenBeforeColNo = true };
            string prefix = string.IsNullOrEmpty(fk.StoryPrefix) ? "S1" : fk.StoryPrefix;
            string n = colNo.ToString("D2", CultureInfo.InvariantCulture);
            string id = prefix + "-" + n;
            int w = (int)Math.Round(Math.Abs(widthCm));
            int h = (int)Math.Round(Math.Abs(heightCm));
            if (w < 1) w = 1;
            if (h < 1) h = 1;
            return id + " (" + w.ToString(CultureInfo.InvariantCulture) + "/"
                + h.ToString(CultureInfo.InvariantCulture) + ")";
        }

        /// <summary>Poligon kat kesit üstü: S7-36 (POLIGON) — yalnızca küçük kolon no.</summary>
        public static string FormatPoligonKolonKesitEtiket(
            IReadOnlyList<FloorInfo> floors, int floorIndex, IReadOnlyList<int> colNos)
        {
            int first = 0;
            if (colNos != null)
            {
                foreach (int n in colNos)
                {
                    if (n < 1) continue;
                    if (first < 1 || n < first) first = n;
                }
            }
            if (first < 1) first = 1;
            string one = FormatKolonPerdeKesitEtiket(floors, floorIndex, first, 1, 1);
            int par = one.LastIndexOf(" (", StringComparison.Ordinal);
            string head = par > 0 ? one.Substring(0, par) : one;
            return head + " (POLIGON)";
        }

        private static string GprPrefixFromFloorNameFallback(string floorName)
        {
            string nu = (floorName ?? string.Empty).Trim().ToUpperInvariant();
            var mBod = Regex.Match(nu, @"(\d+)\s*\.\s*BODRUM", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mBod.Success && int.TryParse(mBod.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bodNo) && bodNo > 0)
                return "S" + bodNo.ToString(CultureInfo.InvariantCulture) + "B";
            mBod = Regex.Match(nu, @"(\d+)\s*\.\s*NORMAL\s*BODRUM", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mBod.Success && int.TryParse(mBod.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bn2) && bn2 > 0)
                return "S" + bn2.ToString(CultureInfo.InvariantCulture) + "B";
            mBod = Regex.Match(nu, @"(\d+)\s*\.\s*N\s*BODRUM", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mBod.Success && int.TryParse(mBod.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bn3) && bn3 > 0)
                return "S" + bn3.ToString(CultureInfo.InvariantCulture) + "B";
            mBod = Regex.Match(nu, @"BODRUM\D*(\d+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (mBod.Success && int.TryParse(mBod.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int bn4) && bn4 > 0)
                return "S" + bn4.ToString(CultureInfo.InvariantCulture) + "B";
            if (nu.IndexOf("BODRUM", StringComparison.Ordinal) >= 0) return "SB";
            if (nu.IndexOf("ZEMIN", StringComparison.Ordinal) >= 0 || nu.IndexOf("ZEMİN", StringComparison.Ordinal) >= 0) return "SZ";
            if (nu.Equals("ASMA", StringComparison.OrdinalIgnoreCase) || nu.StartsWith("ASMA ", StringComparison.OrdinalIgnoreCase)) return "SA";
            if (nu.IndexOf("CATI", StringComparison.Ordinal) >= 0 || nu.IndexOf("ÇATI", StringComparison.Ordinal) >= 0) return "SC";
            var m = Regex.Match(nu, @"^(\d+)\s*\.\s*N");
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int storyNum) && storyNum > 0)
                return "S" + storyNum.ToString(CultureInfo.InvariantCulture);
            return "S1";
        }

        /// <summary>GPR kat önek dikey sırası: SB &lt; SZ &lt; SA &lt; S1 &lt; S2 &lt; … &lt; SC.</summary>
        private static int GprStoryRank(string prefix)
        {
            if (string.IsNullOrEmpty(prefix)) return 50;
            // Tüm bodrum önekleri (SB, SB1…SB4) aynı bant: aksi halde GPR'de yalnızca SB-01 varken SB2 katı minGprRank ile yanlış atlanırdı.
            if (prefix.Equals("SB", StringComparison.OrdinalIgnoreCase)) return 0;
            if (prefix.Length > 2 && prefix.StartsWith("SB", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(prefix.Substring(2), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sbN) && sbN > 0)
                return 0;
            if (Regex.IsMatch(prefix, @"^S\d+B$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return 0;
            if (prefix.Equals("SZ", StringComparison.OrdinalIgnoreCase)) return 1;
            if (prefix.Equals("SA", StringComparison.OrdinalIgnoreCase)) return 2;
            if (prefix.Equals("SC", StringComparison.OrdinalIgnoreCase)) return 200;
            if (prefix.Length >= 2 && prefix[0] == 'S' && char.IsDigit(prefix[1]))
            {
                if (int.TryParse(prefix.Substring(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0)
                    return 2 + n;
            }
            return 50;
        }

        /// <summary>Bu kolon no için GPR'de geçen en alt kat kodu. SB01 ile SB-01 aynı hiyerarşi.</summary>
        private static int GetMinGprStoryRankForColumn(Dictionary<string, (string ebat, string donati, string etriye)> data, int colNo)
        {
            if (data == null || data.Count == 0) return int.MaxValue;
            int min = int.MaxValue;
            foreach (var k in data.Keys)
            {
                if (!TryParseGprStoryKey(k, out string sp, out int num) || num != colNo) continue;
                int r = GprStoryRank(sp);
                if (r < min) min = r;
            }
            return min;
        }

        /// <summary>Kolon donatı tablosu genişliği (cm); yerleşim hesabı için. <see cref="Draw"/> ile aynı sütun sayısı kuralı.</summary>
        public static double EstimateTableWidthCm(St4Model model)
        {
            if (model?.Floors == null || model.Floors.Count == 0)
                return ColWidthKatNo + ColWidthSubHeader + ColWidthFloor;
            int n = model.Floors.Count;
            return ColWidthKatNo + ColWidthSubHeader + n * ColWidthFloor;
        }

        /// <summary>Kolon donatı tablosu toplam yüksekliği (cm); yerleşim hesabı için. <see cref="Draw"/> ile aynı satır sayısı kuralı.</summary>
        public static double EstimateTableHeightCm(St4Model model, Dictionary<string, (string ebat, string donati, string etriye)> columnData)
        {
            if (model == null || model.Floors == null || model.Floors.Count == 0)
                return RowHeightHeader + RowHeightDataBlock;
            var rowColumnNumbers = new List<int>();
            foreach (var k in columnData?.Keys ?? Enumerable.Empty<string>())
            {
                if (TryParseGprStoryKey(k, out _, out int colNo) && !rowColumnNumbers.Contains(colNo))
                    rowColumnNumbers.Add(colNo);
            }
            rowColumnNumbers.Sort();
            if (rowColumnNumbers.Count == 0) rowColumnNumbers.Add(1);
            return RowHeightHeader + rowColumnNumbers.Count * RowHeightDataBlock;
        }

        public static bool Draw(St4Model model, Dictionary<string, (string ebat, string donati, string etriye)> columnData,
            Point3d insertPoint, Database db, Editor ed, Transaction tr, BlockTableRecord btr,
            Dictionary<int, (double? temelCm, double? hatilCm)> columnFoundationHeights = null,
            List<Dictionary<int, (int columnType, double W, double H)>> columnDimsByFloor = null,
            List<Dictionary<int, (double altKotCm, double yukseklikCm, double? kirisUstAltFarkCm)>> columnTableExtraByFloor = null,
            HashSet<(int floorIndex, int columnNo)> columnActiveCells = null,
            bool echoCompletionMessage = true)
        {
            if (model == null || model.Floors == null || model.Floors.Count == 0)
            {
                ed.WriteMessage("\nKOLONDATA: ST4'te kat bulunamadi.");
                return false;
            }
            int numFloors = model.Floors.Count;
            var floorNames = model.Floors.Select(f => f.Name ?? "").ToList();

            var floorKeyFmt = BuildGprFloorKeyFormats(model.Floors);

            var columnIds = new HashSet<string>(columnData?.Keys ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var rowColumnNumbers = new List<int>();
            foreach (var k in columnData?.Keys ?? Enumerable.Empty<string>())
            {
                if (TryParseGprStoryKey(k, out _, out int colNo) && !rowColumnNumbers.Contains(colNo))
                    rowColumnNumbers.Add(colNo);
            }
            rowColumnNumbers.Sort();
            if (rowColumnNumbers.Count == 0) rowColumnNumbers.Add(1);

            double totalWidth = ColWidthKatNo + ColWidthSubHeader + numFloors * ColWidthFloor;
            double totalHeight = RowHeightHeader + rowColumnNumbers.Count * RowHeightDataBlock;

            EnsureLayers(tr, db);
            EnsureTextStyle(tr, db, TextStyleYazi);

            double x0 = insertPoint.X;
            double y0 = insertPoint.Y;
            double yTop = y0 + totalHeight;

            DrawGrid(tr, btr, x0, yTop, numFloors, rowColumnNumbers.Count);
            DrawHeaderRow(tr, btr, db, x0, yTop, floorNames);
            DrawDataRows(tr, btr, db, x0, yTop - RowHeightHeader, numFloors, floorNames, rowColumnNumbers, columnData ?? new Dictionary<string, (string, string, string)>(StringComparer.OrdinalIgnoreCase), columnFoundationHeights, columnDimsByFloor, columnTableExtraByFloor, columnActiveCells, floorKeyFmt);
            int gprKeys = columnData?.Count ?? 0;
            if (echoCompletionMessage)
                ed.WriteMessage("\nKOLONDATA tamam: {0} kat sutunu, {1} kolon satiri, veri dosyasinda {2} kolon kodu (SB-01, S1-02, SC-39, ...).",
                    numFloors, rowColumnNumbers.Count, gprKeys);
            return true;
        }

        private static void EnsureLayers(Transaction tr, Database db)
        {
            LayerService.EnsureLayer(tr, db, LayerGrid, 7);
            LayerService.EnsureLayer(tr, db, LayerPenc4, 7);
            LayerService.EnsureLayer(tr, db, LayerPenc2, 7);
            LayerService.EnsureLayer(tr, db, LayerHeader, 7);
            LayerService.EnsureLayer(tr, db, LayerYazi, 140);
            LayerService.EnsureLayer(tr, db, LayerDonatiYazisi, 3, LineWeight.LineWeight020);
            LayerService.EnsureLayer(tr, db, LayerKolonIsmi, 91);
            LayerService.EnsureLayer(tr, db, LayerSubasman, 197);
            LayerService.EnsureLayer(tr, db, LayerCizgi, 1, LineWeight.LineWeight020);
            LayerService.EnsureLayer(tr, db, LayerKot, 7);
            LayerService.EnsureLayer(tr, db, LayerKirisIsmi, 40);
        }

        private static void EnsureTextStyle(Transaction tr, Database db, string styleName)
        {
            var ts = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            if (ts.Has(styleName)) return;
            ts.UpgradeOpen();
            var str = new TextStyleTableRecord { Name = styleName };
            try { str.Font = new FontDescriptor(FontName, false, false, 0, 0); }
            catch { try { str.Font = new FontDescriptor("Bahnschrift", false, false, 0, 0); } catch { } }
            ts.Add(str);
            tr.AddNewlyCreatedDBObject(str, true);
        }

        /// <summary>Sol ust (0,0), Y asagi negatif. User (ux,uy) -> cizim (x0+ux, yTop+uy).</summary>
        private static Point3d U(double x0, double yTop, double ux, double uy)
        {
            return new Point3d(x0 + ux, yTop + uy, 0);
        }

        private static void DrawGrid(Transaction tr, BlockTableRecord btr, double x0, double yTop, int numFloors, int numRows)
        {
            const double wLeft = 150; // 50 Kat no + 100 ebat/donati/etriye
            double totalWidth = wLeft + numFloors * ColWidthFloor; // 150 + numFloors*150
            double bottomY = -RowHeightHeader - numRows * RowHeightDataBlock; // -50 - numRows*75

            // --- PENC4: Ana tablo çizgileri ---
            // Kat no alanı: LINE 0,0/150,0 - 0,0/0,-50 - 150,0/150,-50 - 0,-50/150,-50
            AppendLine(tr, btr, U(x0, yTop, 0, 0), U(x0, yTop, totalWidth, 0), LayerPenc4);
            AppendLine(tr, btr, U(x0, yTop, 0, 0), U(x0, yTop, 0, -50), LayerPenc4);
            AppendLine(tr, btr, U(x0, yTop, 150, 0), U(x0, yTop, 150, -50), LayerPenc4);
            AppendLine(tr, btr, U(x0, yTop, 0, -50), U(x0, yTop, totalWidth, -50), LayerPenc4);

            // İlk kat alanı: yatay çizgiler tek parça, dikeyler ayrı
            for (int f = 0; f < numFloors; f++)
            {
                double xL = 150 + f * 150;
                double xR = 150 + (f + 1) * 150;
                AppendLine(tr, btr, U(x0, yTop, xR, 0), U(x0, yTop, xR, -50), LayerPenc4);
            }

            // İlk kolon alanı (her kolon için 75 aşağı): LINE 0,-50/0,-125 - 50,-50/50,-125 - 0,-125/150,-125 - 150,-50/150,-125
            for (int r = 0; r < numRows; r++)
            {
                double yT = -50 - r * 75;
                double yB = -125 - r * 75;
                AppendLine(tr, btr, U(x0, yTop, 0, yT), U(x0, yTop, 0, yB), LayerPenc4);
                AppendLine(tr, btr, U(x0, yTop, 50, yT), U(x0, yTop, 50, yB), LayerPenc4);
                AppendLine(tr, btr, U(x0, yTop, 150, yT), U(x0, yTop, 150, yB), LayerPenc4);
                AppendLine(tr, btr, U(x0, yTop, 0, yB), U(x0, yTop, totalWidth, yB), LayerPenc4);
            }

            // İlk kolon ile kat kesişimi: LINE 150,-125/300,-125 - 300,-50/300,-125 (kata göre 150 sağa, kolon sayısına 75 aşağı)
            for (int r = 0; r < numRows; r++)
            {
                double yT = -50 - r * 75;
                double yB = -125 - r * 75;
                for (int f = 0; f < numFloors; f++)
                {
                    double xL = 150 + f * 150;
                    double xR = 150 + (f + 1) * 150;
                    AppendLine(tr, btr, U(x0, yTop, xR, yT), U(x0, yTop, xR, yB), LayerPenc4);
                }
            }

            // Tablo alt ve sağ dış çizgi
            AppendLine(tr, btr, U(x0, yTop, 0, bottomY), U(x0, yTop, totalWidth, bottomY), LayerPenc4);
            AppendLine(tr, btr, U(x0, yTop, totalWidth, 0), U(x0, yTop, totalWidth, bottomY), LayerPenc4);

            // --- PENC2: Kolon alanı içi ince çizgiler (ebat-donati, donati-etriye) ---
            // İlk kolon alanı: LINE 50,-75/150,-75 - 50,-100/150,-100 (kolon sayısına 75 aşağı)
            for (int r = 0; r < numRows; r++)
            {
                double y75 = -75 - r * 75;
                double y100 = -100 - r * 75;
                AppendLine(tr, btr, U(x0, yTop, 50, y75), U(x0, yTop, totalWidth, y75), LayerPenc2);
                AppendLine(tr, btr, U(x0, yTop, 50, y100), U(x0, yTop, totalWidth, y100), LayerPenc2);
            }
        }

        private static void AppendLine(Transaction tr, BlockTableRecord btr, Point3d from, Point3d to, string layer, short? colorIndex = null)
        {
            var line = new Line(from, to) { Layer = layer };
            if (colorIndex.HasValue)
                line.Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex.Value);
            btr.AppendEntity(line);
            tr.AddNewlyCreatedDBObject(line, true);
        }

        private static void DrawHeaderRow(Transaction tr, BlockTableRecord btr, Database db, double x0, double yTop, List<string> floorNames)
        {
            DrawTextLeftBottom(tr, btr, db, x0 + 15 + Penc4TextShiftRightCm, yTop - 20, "Kat no", TextHeightMain, LayerHeader, TextStyleYazi, null);
            double cellLeft = x0 + ColWidthKatNo + ColWidthSubHeader;
            for (int i = 0; i < floorNames.Count; i++)
            {
                string name = string.IsNullOrEmpty(floorNames[i]) ? (i + 1).ToString(CultureInfo.InvariantCulture) + ". NORMAL" : floorNames[i];
                DrawTextLeftBottom(tr, btr, db, cellLeft + 40 + Penc4TextShiftRightCm, yTop - 25, name, TextHeightMain, LayerHeader, TextStyleYazi, null);
                cellLeft += ColWidthFloor;
            }
        }

        private static double EstimateTextWidthCm(string text, double heightCm)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return text.Length * heightCm * TextWidthFactor * 0.65;
        }

        private static void DrawDataRows(Transaction tr, BlockTableRecord btr, Database db, double x0, double yRowTop, int numFloors, List<string> floorNames, List<int> rowColumnNumbers, Dictionary<string, (string ebat, string donati, string etriye)> columnData, Dictionary<int, (double? temelCm, double? hatilCm)> columnFoundationHeights, List<Dictionary<int, (int columnType, double W, double H)>> columnDimsByFloor, List<Dictionary<int, (double altKotCm, double yukseklikCm, double? kirisUstAltFarkCm)>> columnTableExtraByFloor, HashSet<(int floorIndex, int columnNo)> columnActiveCells, GprFloorKeyFmt[] floorKeyFmt)
        {
            const double labelX = 5;
            double ebadDonatiX = x0 + ColWidthKatNo + 10;
            double temelTextX = ebadDonatiX + 40;
            double hatilTextX = ebadDonatiX + 70;
            const double cizgiLengthCm = 15.0;
            const double cizgiYOffsetCm = 7.5;
            const double cellBoyutOffset = 10;
            const double cellKotOffset = 50;
            const double cellYukseklikOffset = 85;
            const double cellKirisOffset = 120;

            for (int r = 0; r < rowColumnNumbers.Count; r++)
            {
                int colNo = rowColumnNumbers[r];
                double rowTop = yRowTop - r * RowHeightDataBlock;

                DrawTextLeftBottom(tr, btr, db, ebadDonatiX, rowTop - 20, "ebad", TextHeightSmall, LayerGrid, TextStyleYazi, AciLabelGray);
                DrawTextLeftBottom(tr, btr, db, ebadDonatiX, rowTop - 45, "donati", TextHeightSmall, LayerGrid, TextStyleYazi, AciLabelGray);
                DrawTextLeftBottom(tr, btr, db, ebadDonatiX, rowTop - 70, "etriye", TextHeightSmall, LayerGrid, TextStyleYazi, AciLabelGray);

                if (columnFoundationHeights != null && columnFoundationHeights.TryGetValue(colNo, out var heights))
                {
                    if (heights.temelCm.HasValue)
                        DrawTextLeftBottom(tr, btr, db, temelTextX, rowTop - 20, ((int)Math.Round(heights.temelCm.Value)).ToString(CultureInfo.InvariantCulture), TextHeightMain, LayerYazi, TextStyleYazi, null);
                    if (heights.temelCm.HasValue && heights.hatilCm.HasValue)
                    {
                        // hatilCm = ST4 sürekli temel 13. sütun (HatilLabelHeightCm) veya bağ kirişi yüksekliği; temelCm = sürekli temel kesit yüksekliği (HeightCm).
                        // İkisini çıkarmak (örn. 130−50=80) yanlış; SUBASMAN sütununda hatıl yüksekliği doğrudan yazılır.
                        DrawTextLeftBottom(tr, btr, db, hatilTextX, rowTop - 20, ((int)Math.Round(heights.hatilCm.Value)).ToString(CultureInfo.InvariantCulture), TextHeightMain, LayerSubasman, TextStyleYazi, null);
                    }
                }

                int minGprRank = GetMinGprStoryRankForColumn(columnData, colNo);

                for (int f = 0; f < numFloors; f++)
                {
                    if (columnActiveCells != null && !columnActiveCells.Contains((f, colNo)))
                        continue;
                    var fk = f < floorKeyFmt.Length ? floorKeyFmt[f] : new GprFloorKeyFmt { StoryPrefix = "S1", HyphenBeforeColNo = true };
                    string fp = fk.StoryPrefix;
                    if (minGprRank < int.MaxValue && GprStoryRank(fp) < minGprRank)
                        continue;

                    double cellLeft = x0 + ColWidthKatNo + ColWidthSubHeader + f * ColWidthFloor + 5;
                    var dimsForFloor = columnDimsByFloor != null && f < columnDimsByFloor.Count ? columnDimsByFloor[f] : null;
                    var extraForFloor = columnTableExtraByFloor != null && f < columnTableExtraByFloor.Count ? columnTableExtraByFloor[f] : null;

                    double boyutX = cellLeft + cellBoyutOffset;
                    double kotX = cellLeft + cellKotOffset;
                    double yukX = cellLeft + cellYukseklikOffset;
                    double kirisX = cellLeft + cellKirisOffset;

                    if (dimsForFloor != null && dimsForFloor.TryGetValue(colNo, out var dims))
                    {
                        if (dims.columnType == 3)
                        {
                            if (TryGetDonatiForFloorColumn(columnData, fp, fk.HyphenBeforeColNo, colNo, out string donRawP))
                            {
                                string donDisp = FormatDonatiDisplay(donRawP);
                                if (!string.IsNullOrEmpty(donDisp))
                                    DrawDonatiTextUnderBoyut(tr, btr, db, boyutX, rowTop - 20 - DonatiBoyunaBoyutAltinaCm, donDisp);
                            }
                            if (TryGetEtriyeForFloorColumn(columnData, fp, fk.HyphenBeforeColNo, colNo, out string etRawP))
                            {
                                string etDisp = FormatEtriyeForTableDisplay(etRawP);
                                if (!string.IsNullOrEmpty(etDisp))
                                    DrawDonatiTextUnderBoyut(tr, btr, db, boyutX, rowTop - 20 - EtriyeBoyutAltinaCm, etDisp, 30);
                            }
                        }
                        else
                        {
                            string dimStr;
                            bool drawCizgi = false;
                            if (dims.columnType == 2 && dims.W > 0)
                            {
                                dimStr = "R= " + ((int)Math.Round(dims.W)).ToString(CultureInfo.InvariantCulture);
                                drawCizgi = dims.W < 30;
                            }
                            else if (dims.W > 0 && dims.H > 0)
                            {
                                int wi = (int)Math.Round(dims.W);
                                int hi = (int)Math.Round(dims.H);
                                dimStr = wi.ToString(CultureInfo.InvariantCulture) + "/" + hi.ToString(CultureInfo.InvariantCulture);
                                bool kenar25 = wi == 25 || hi == 25;
                                if (kenar25)
                                {
                                    int diger = wi == 25 ? hi : wi;
                                    drawCizgi = diger <= 149;
                                }
                                else
                                    drawCizgi = wi < 30 || hi < 30;
                            }
                            else
                                dimStr = null;
                            if (dimStr != null)
                            {
                                DrawTextLeftBottom(tr, btr, db, boyutX, rowTop - 20, dimStr, TextHeightMain, LayerKolonIsmi, TextStyleYazi, null);
                                if (drawCizgi)
                                {
                                    double textW = EstimateTextWidthCm(dimStr, TextHeightMain);
                                    double lineX0 = boyutX + textW;
                                    double lineY = rowTop - 20 + cizgiYOffsetCm;
                                    AppendLine(tr, btr, new Point3d(lineX0, lineY, 0), new Point3d(lineX0 + cizgiLengthCm, lineY, 0), LayerCizgi);
                                }
                                if (TryGetDonatiForFloorColumn(columnData, fp, fk.HyphenBeforeColNo, colNo, out string donRaw))
                                {
                                    string donDisp = FormatDonatiDisplay(donRaw);
                                    if (!string.IsNullOrEmpty(donDisp))
                                        DrawDonatiTextUnderBoyut(tr, btr, db, boyutX, rowTop - 20 - DonatiBoyunaBoyutAltinaCm, donDisp);
                                }
                                if (TryGetEtriyeForFloorColumn(columnData, fp, fk.HyphenBeforeColNo, colNo, out string etRaw))
                                {
                                    string etDisp = FormatEtriyeForTableDisplay(etRaw);
                                    if (!string.IsNullOrEmpty(etDisp))
                                        DrawDonatiTextUnderBoyut(tr, btr, db, boyutX, rowTop - 20 - EtriyeBoyutAltinaCm, etDisp, 30);
                                }
                            }
                        }
                    }

                    if (extraForFloor != null && extraForFloor.TryGetValue(colNo, out var extra))
                    {
                        DrawTextLeftBottom(tr, btr, db, kotX, rowTop - 20, ((int)Math.Round(extra.altKotCm)).ToString(CultureInfo.InvariantCulture), TextHeightMain, LayerKot, TextStyleYazi, null);
                        double yukGosterCm = extra.yukseklikCm;
                        if (f == 0 && columnFoundationHeights != null && columnFoundationHeights.TryGetValue(colNo, out var fh))
                        {
                            if (fh.temelCm.HasValue && fh.hatilCm.HasValue)
                                yukGosterCm -= fh.hatilCm.Value - fh.temelCm.Value;
                            else if (fh.hatilCm.HasValue)
                                yukGosterCm -= fh.hatilCm.Value;
                        }
                        if (yukGosterCm < 0) yukGosterCm = 0;
                        DrawTextLeftBottom(tr, btr, db, yukX, rowTop - 20, ((int)Math.Round(yukGosterCm)).ToString(CultureInfo.InvariantCulture), TextHeightMain, LayerYazi, TextStyleYazi, null);
                        if (extra.kirisUstAltFarkCm.HasValue)
                            DrawTextLeftBottom(tr, btr, db, kirisX, rowTop - 20, ((int)Math.Round(extra.kirisUstAltFarkCm.Value)).ToString(CultureInfo.InvariantCulture), TextHeightMain, LayerKirisIsmi, TextStyleYazi, null);
                    }
                }

                DrawTextLeftBottom(tr, btr, db, x0 + labelX + Penc4TextShiftRightCm, rowTop - 45, "S" + (r + 1).ToString(CultureInfo.InvariantCulture), TextHeightMain, LayerHeader, TextStyleYazi, null);
            }
        }

        private static void DrawDonatiTextUnderBoyut(Transaction tr, BlockTableRecord btr, Database db, double x, double y, string text, short? colorIndex = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            var ts = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            ObjectId styleId = ts.Has(TextStyleYazi) ? ts[TextStyleYazi] : db.Textstyle;
            var txt = new DBText
            {
                Position = new Point3d(x - 5, y, 0),
                Height = TextHeightMain,
                TextString = text,
                Layer = LayerDonatiYazisi,
                TextStyleId = styleId,
                HorizontalMode = TextHorizontalMode.TextLeft,
                WidthFactor = TextWidthFactor,
                LineWeight = LineWeight.LineWeight020
            };
            if (colorIndex.HasValue)
                txt.Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex.Value);
            btr.AppendEntity(txt);
            tr.AddNewlyCreatedDBObject(txt, true);
        }

        /// <summary>Referans DXF ile uyumlu: sol-alt (baseline) yerleşim, genişlik 0.7, isteğe bağlı ACI renk.</summary>
        private static void DrawTextLeftBottom(Transaction tr, BlockTableRecord btr, Database db, double x, double y, string text, double height, string layer, string styleName, short? colorIndex)
        {
            if (string.IsNullOrEmpty(text)) return;
            var ts = (TextStyleTable)tr.GetObject(db.TextStyleTableId, OpenMode.ForRead);
            ObjectId styleId = ts.Has(styleName) ? ts[styleName] : db.Textstyle;
            var txt = new DBText
            {
                Position = new Point3d(x - 5, y, 0),
                Height = height,
                TextString = text,
                Layer = layer,
                TextStyleId = styleId,
                HorizontalMode = TextHorizontalMode.TextLeft,
                WidthFactor = TextWidthFactor
            };
            if (colorIndex.HasValue)
                txt.Color = Color.FromColorIndex(ColorMethod.ByAci, colorIndex.Value);
            btr.AppendEntity(txt);
            tr.AddNewlyCreatedDBObject(txt, true);
        }
    }
}
