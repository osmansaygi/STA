using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Beykent.Proje
{
    /// <summary>
    /// Bağımlılıksız küçük JSON okuyucu / yazıcı (net48 ve net10 ortak; System.Text.Json gerektirmez).
    /// Nesne → Dictionary&lt;string, object&gt;, dizi → List&lt;object&gt;, sayı → double, metin → string, true/false → bool, null → null.
    /// </summary>
    public static class MiniJson
    {
        public static object Coz(string json)
        {
            int i = 0;
            var v = Deger(json ?? "", ref i);
            Bosluk(json, ref i);
            return v;
        }

        public static string Yaz(object v)
        {
            var sb = new StringBuilder();
            Yaz(sb, v, 0);
            return sb.ToString();
        }

        // ------------------------------------------------------------------ okuma
        private static void Bosluk(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        private static object Deger(string s, ref int i)
        {
            Bosluk(s, ref i);
            if (i >= s.Length) throw new FormatException("JSON beklenmedik biçimde bitti.");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Bosluk(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Bosluk(s, ref i);
                    string k = Metin(s, ref i);
                    Bosluk(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw new FormatException("JSON: ':' bekleniyordu (" + i + ").");
                    i++;
                    d[k] = Deger(s, ref i);
                    Bosluk(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw new FormatException("JSON: ',' veya '}' bekleniyordu (" + i + ").");
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Bosluk(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Deger(s, ref i));
                    Bosluk(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw new FormatException("JSON: ',' veya ']' bekleniyordu (" + i + ").");
                }
            }
            if (c == '"') return Metin(s, ref i);
            if (string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int b = i;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
            if (i == b) throw new FormatException("JSON: beklenmeyen karakter '" + c + "' (" + i + ").");
            return double.Parse(s.Substring(b, i - b), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        private static string Metin(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') throw new FormatException("JSON: '\"' bekleniyordu (" + i + ").");
            i++;
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("JSON: eksik \\u kaçışı.");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4;
                        break;
                    default: sb.Append(e); break;
                }
            }
            throw new FormatException("JSON: kapanmamış metin.");
        }

        // ------------------------------------------------------------------ yazma
        private static void Yaz(StringBuilder sb, object v, int girinti)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string s) { MetinYaz(sb, s); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is double d) { sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); return; }
            if (v is int n) { sb.Append(n.ToString(CultureInfo.InvariantCulture)); return; }
            if (v is IDictionary<string, object> nesne)
            {
                if (nesne.Count == 0) { sb.Append("{}"); return; }
                sb.Append("{\n");
                int k = 0;
                foreach (var kv in nesne)
                {
                    sb.Append(' ', (girinti + 1) * 2);
                    MetinYaz(sb, kv.Key);
                    sb.Append(": ");
                    Yaz(sb, kv.Value, girinti + 1);
                    if (++k < nesne.Count) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append(' ', girinti * 2).Append('}');
                return;
            }
            if (v is System.Collections.IEnumerable dizi)
            {
                var l = new List<object>();
                foreach (var o in dizi) l.Add(o);
                if (l.Count == 0) { sb.Append("[]"); return; }
                sb.Append("[\n");
                for (int k = 0; k < l.Count; k++)
                {
                    sb.Append(' ', (girinti + 1) * 2);
                    Yaz(sb, l[k], girinti + 1);
                    if (k + 1 < l.Count) sb.Append(',');
                    sb.Append('\n');
                }
                sb.Append(' ', girinti * 2).Append(']');
                return;
            }
            MetinYaz(sb, Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        private static void MetinYaz(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);   // Türkçe harfler olduğu gibi (dosya UTF-8)
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
