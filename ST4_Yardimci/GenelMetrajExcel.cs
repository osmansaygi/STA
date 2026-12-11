using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace ST4Yardimci
{
    /// <summary>
    /// Bağımlılıksız .xlsx yazıcı (Office Open XML, satır içi metin). Excel kurulumu gerekmez; dosya Excel'de açılır.
    /// Hücre: string → metin, double/int → sayı (0.00), null → boş; Sayfa.Formuller → formül (önbellek değeriyle, açılışta yeniden hesap).
    /// </summary>
    internal static class GenelMetrajExcel
    {
        internal sealed class Sayfa
        {
            public string Ad;
            public string Baslik;
            public string[] Sutunlar;
            public readonly List<object[]> Satirlar = new List<object[]>();
            public readonly HashSet<int> Kalin = new HashSet<int>();
            public double[] Genislik;
            public void Ekle(bool kalin, params object[] hucre) { if (kalin) Kalin.Add(Satirlar.Count); Satirlar.Add(hucre); }
            /// <summary>Yalnız Excel: hücre formülü (= olmadan); hücredeki sayı önbellek değeri olarak yazılır. CAD/form değeri kullanır.</summary>
            public readonly Dictionary<long, string> Formuller = new Dictionary<long, string>();
            public void F(int satir, int sutun, string formul) { if (!string.IsNullOrEmpty(formul)) Formuller[((long)satir << 16) | (uint)sutun] = formul; }
            /// <summary>Veri satırının (0 tabanlı) Excel satır numarası.</summary>
            public int ExcelSatir(int satir) => (string.IsNullOrEmpty(Baslik) ? 0 : 2) + (Sutunlar != null ? 1 : 0) + 1 + satir;
            public string Ref(int satir, int sutun) => Sutun(sutun) + ExcelSatir(satir).ToString(Inv);
            public string DisRef(int satir, int sutun) => "'" + (Ad ?? "").Replace("'", "''") + "'!" + Ref(satir, sutun);
            /// <summary>Aynı sütunda satır aralığı toplamı.</summary>
            public string Topla(int sutun, IEnumerable<int> satirlar) { var l = new List<string>(); foreach (int r in satirlar) l.Add(Ref(r, sutun)); return l.Count == 0 ? null : "SUM(" + string.Join(",", l) + ")"; }
        }

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        internal static void Yaz(string yol, IList<Sayfa> sayfalar)
        {
            string gecici = yol + ".tmp";
            if (File.Exists(gecici)) File.Delete(gecici);
            using (var fs = new FileStream(gecici, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var ct = new StringBuilder();
                ct.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">");
                ct.Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/>");
                ct.Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>");
                ct.Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
                for (int i = 0; i < sayfalar.Count; i++)
                    ct.Append("<Override PartName=\"/xl/worksheets/sheet" + (i + 1) + ".xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
                ct.Append("</Types>");
                Parca(zip, "[Content_Types].xml", ct.ToString());
                Parca(zip, "_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");

                var wb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>");
                var rel = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
                var adlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < sayfalar.Count; i++)
                {
                    string ad = SayfaAdi(sayfalar[i].Ad, i, adlar);
                    wb.Append("<sheet name=\"" + X(ad) + "\" sheetId=\"" + (i + 1) + "\" r:id=\"rId" + (i + 1) + "\"/>");
                    rel.Append("<Relationship Id=\"rId" + (i + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet" + (i + 1) + ".xml\"/>");
                }
                wb.Append("</sheets><calcPr calcId=\"191029\" fullCalcOnLoad=\"1\"/></workbook>");
                rel.Append("<Relationship Id=\"rId" + (sayfalar.Count + 1) + "\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/></Relationships>");
                Parca(zip, "xl/workbook.xml", wb.ToString());
                Parca(zip, "xl/_rels/workbook.xml.rels", rel.ToString());
                // 0 normal, 1 başlık (kalın, gri dolgu, kenarlı), 2 sayı, 3 kalın sayı, 4 kalın metin, 5 tablo başlığı (kalın 13 pt), 6 metin (kenarlı)
                Parca(zip, "xl/styles.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                    "<numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"#,##0.00\"/></numFmts>" +
                    "<fonts count=\"3\"><font><sz val=\"10\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"10\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"13\"/><name val=\"Calibri\"/></font></fonts>" +
                    "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill><fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFE7E6E1\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                    "<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border><border><left style=\"thin\"><color rgb=\"FF9A9A9A\"/></left><right style=\"thin\"><color rgb=\"FF9A9A9A\"/></right><top style=\"thin\"><color rgb=\"FF9A9A9A\"/></top><bottom style=\"thin\"><color rgb=\"FF9A9A9A\"/></bottom><diagonal/></border></borders>" +
                    "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"7\">" +
                    "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                    "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>" +
                    "<xf numFmtId=\"164\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\"/>" +
                    "<xf numFmtId=\"164\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
                    "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\"/>" +
                    "<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>" +
                    "<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\"/>" +
                    "</cellXfs></styleSheet>");
                for (int i = 0; i < sayfalar.Count; i++) Parca(zip, "xl/worksheets/sheet" + (i + 1) + ".xml", SayfaXml(sayfalar[i]));
            }
            if (File.Exists(yol)) File.Delete(yol);
            File.Move(gecici, yol);
        }

        private static string SayfaXml(Sayfa s)
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            int ust = string.IsNullOrEmpty(s.Baslik) ? 0 : 2; // başlık + boş satır
            int ilkVeri = ust + 2;                              // sütun başlığı satırından sonra (1 tabanlı)
            sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"" + (ilkVeri - 1) + "\" topLeftCell=\"A" + ilkVeri + "\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            int sutun = s.Sutunlar?.Length ?? 0;
            foreach (var r in s.Satirlar) sutun = Math.Max(sutun, r.Length);
            if (sutun > 0)
            {
                sb.Append("<cols>");
                for (int c = 0; c < sutun; c++)
                {
                    double w = s.Genislik != null && c < s.Genislik.Length ? s.Genislik[c] : (c == 0 ? 28 : 13);
                    sb.Append("<col min=\"" + (c + 1) + "\" max=\"" + (c + 1) + "\" width=\"" + w.ToString("0.##", Inv) + "\" customWidth=\"1\"/>");
                }
                sb.Append("</cols>");
            }
            sb.Append("<sheetData>");
            int satir = 1;
            if (ust > 0)
            {
                sb.Append("<row r=\"1\">");
                Hucre(sb, 0, 1, s.Baslik, 5);
                sb.Append("</row>");
                satir = 3;
            }
            if (s.Sutunlar != null)
            {
                sb.Append("<row r=\"" + satir + "\">");
                for (int c = 0; c < s.Sutunlar.Length; c++) Hucre(sb, c, satir, s.Sutunlar[c], 1);
                sb.Append("</row>");
                satir++;
            }
            for (int i = 0; i < s.Satirlar.Count; i++, satir++)
            {
                bool kalin = s.Kalin.Contains(i);
                var r = s.Satirlar[i];
                sb.Append("<row r=\"" + satir + "\">");
                for (int c = 0; c < r.Length; c++)
                {
                    object v = r[c];
                    bool sayi = v is double || v is int || v is float || v is decimal;
                    s.Formuller.TryGetValue(((long)i << 16) | (uint)c, out string f);
                    if (f != null) sayi = true;
                    Hucre(sb, c, satir, v, sayi ? (kalin ? 3 : 2) : (kalin ? 4 : 6), f);
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData><pageMargins left=\"0.5\" right=\"0.5\" top=\"0.6\" bottom=\"0.6\" header=\"0.3\" footer=\"0.3\"/>");
            sb.Append("<pageSetup paperSize=\"9\" orientation=\"landscape\" fitToWidth=\"1\" fitToHeight=\"0\"/></worksheet>");
            return sb.ToString();
        }

        private static void Hucre(StringBuilder sb, int c, int r, object v, int stil, string formul = null)
        {
            string ref_ = Sutun(c) + r.ToString(Inv);
            if (formul != null)
            {
                string onbellek = "";
                if (v is double || v is int || v is float || v is decimal)
                {
                    double d0 = Convert.ToDouble(v, Inv);
                    if (!double.IsNaN(d0) && !double.IsInfinity(d0)) onbellek = "<v>" + Math.Round(d0, 4).ToString("R", Inv) + "</v>";
                }
                sb.Append("<c r=\"" + ref_ + "\" s=\"" + stil + "\"><f>" + X(formul) + "</f>" + onbellek + "</c>");
                return;
            }
            if (v == null) { sb.Append("<c r=\"" + ref_ + "\" s=\"" + stil + "\"/>"); return; }
            if (v is double || v is int || v is float || v is decimal)
            {
                double d = Convert.ToDouble(v, Inv);
                if (double.IsNaN(d) || double.IsInfinity(d)) { sb.Append("<c r=\"" + ref_ + "\" s=\"" + stil + "\"/>"); return; }
                sb.Append("<c r=\"" + ref_ + "\" s=\"" + stil + "\"><v>" + Math.Round(d, 4).ToString("R", Inv) + "</v></c>");
                return;
            }
            sb.Append("<c r=\"" + ref_ + "\" s=\"" + stil + "\" t=\"inlineStr\"><is><t xml:space=\"preserve\">" + X(v.ToString()) + "</t></is></c>");
        }

        internal static string Sutun(int c)
        {
            string s = "";
            c++;
            while (c > 0) { int m = (c - 1) % 26; s = (char)('A' + m) + s; c = (c - 1) / 26; }
            return s;
        }

        private static string SayfaAdi(string ad, int i, HashSet<string> kullanilan)
        {
            string s = string.IsNullOrWhiteSpace(ad) ? "Sayfa" + (i + 1) : ad;
            foreach (char ch in new[] { '\\', '/', '?', '*', '[', ']', ':' }) s = s.Replace(ch, '-');
            if (s.Length > 31) s = s.Substring(0, 31);
            string t = s;
            for (int n = 2; !kullanilan.Add(t); n++) t = (s.Length > 28 ? s.Substring(0, 28) : s) + " " + n;
            return t;
        }

        private static string X(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
                if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20) sb.Append(ch);
            return SecurityElement.Escape(sb.ToString());
        }

        private static void Parca(ZipArchive zip, string ad, string icerik)
        {
            var e = zip.CreateEntry(ad, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(icerik);
        }
    }
}
