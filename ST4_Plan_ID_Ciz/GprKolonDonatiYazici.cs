using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// GPR betonarme tablolarında (kolon, kiriş) donatı hücrelerini yerinde değiştirir. Hücre genişliği korunur;
    /// satırın diğer baytlarına dokunulmaz. Yazmadan önce dosyanın yedeği alınır (<c>AD.GPR.yyyyMMdd_HHmmss.bak</c>).
    /// </summary>
    internal static class GprKolonDonatiYazici
    {
        internal sealed class Degisiklik
        {
            public string Anahtar;
            public string EskiDonati;
            public string YeniDonati;
        }

        /// <summary>Kiriş donatı satırı etiketleri: mon, gov, duz, solust, sagust, solalt, sagalt.</summary>
        internal sealed class KirisDegisiklik
        {
            public string Etiket;
            public List<string> Anahtarlar = new List<string>();
            public Dictionary<string, (int adet, int cap)> Eski = new Dictionary<string, (int, int)>();
            public Dictionary<string, (int adet, int cap)> Yeni = new Dictionary<string, (int, int)>();
            /// <summary>GPR'de bulunan anahtar (yazma sırasında doldurulur).</summary>
            public string GprAnahtar;
        }

        private static readonly Regex AsAcRx = new Regex(@"As/Ac\s*=\s*(\d*\.?\d+)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Yalnız kolon (eski çağrı).</summary>
        public static int Yaz(string gprPath, IList<Degisiklik> degisiklikler,
            List<string> uyarilar, out string yedekYolu)
            => Yaz(gprPath, degisiklikler, null, uyarilar, out yedekYolu, out _);

        /// <summary>Kolon ve kiriş değişikliklerini tek yedekle yazar. Dönen: yazılan kolon sayısı; kirisN yazılan kiriş.</summary>
        public static int Yaz(string gprPath, IList<Degisiklik> kolonlar, IList<KirisDegisiklik> kirisler,
            List<string> uyarilar, out string yedekYolu, out int kirisN)
        {
            yedekYolu = null;
            kirisN = 0;
            uyarilar = uyarilar ?? new List<string>();
            if (string.IsNullOrEmpty(gprPath)) return 0;
            if ((kolonlar == null || kolonlar.Count == 0) && (kirisler == null || kirisler.Count == 0)) return 0;

            byte[] b = File.ReadAllBytes(gprPath);
            var satirlar = SatirAraliklari(b);
            var yeniSatir = new Dictionary<int, byte[]>();
            int n = 0;
            if (kolonlar != null && kolonlar.Count > 0)
                n = KolonHazirla(gprPath, b, satirlar, kolonlar, yeniSatir, uyarilar);
            if (kirisler != null && kirisler.Count > 0)
                kirisN = KirisHazirla(b, satirlar, kirisler, yeniSatir, uyarilar);
            if (yeniSatir.Count == 0) return n;

            var ms = new MemoryStream(b.Length + 256);
            int pos = 0;
            for (int i = 0; i < satirlar.Count; i++)
            {
                if (!yeniSatir.TryGetValue(i, out var ys)) continue;
                var (s, len) = satirlar[i];
                ms.Write(b, pos, s - pos);
                ms.Write(ys, 0, ys.Length);
                pos = s + len;
            }
            ms.Write(b, pos, b.Length - pos);

            string dir = Path.GetDirectoryName(Path.GetFullPath(gprPath)) ?? ".";
            string tmp = Path.Combine(dir, Path.GetFileName(gprPath) + ".yeni.tmp");
            yedekYolu = gprPath + "." + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".bak";
            File.WriteAllBytes(tmp, ms.ToArray());
            File.Replace(tmp, gprPath, yedekYolu, true);
            return n;
        }

        // ───────────────────────────── kolon ─────────────────────────────

        private static int KolonHazirla(string gprPath, byte[] b, List<(int start, int len)> satirlar,
            IList<Degisiklik> degisiklikler, Dictionary<int, byte[]> yeniSatir, List<string> uyarilar)
        {
            var tablo = KolonDonatiTableDrawer.ParseKolonBetonarmeKonumlari(gprPath, out var konum, out string err);
            if (konum == null || konum.Count == 0)
            {
                uyarilar.Add("GPR kolon tablosu okunamadi" + (string.IsNullOrEmpty(err) ? "." : ": " + err));
                return 0;
            }
            Encoding e1252 = Ansi(1252);
            int n = 0;
            foreach (var d in degisiklikler)
            {
                if (d == null || string.IsNullOrEmpty(d.Anahtar) || string.IsNullOrWhiteSpace(d.YeniDonati)) continue;
                if (!konum.TryGetValue(d.Anahtar, out var kn) || kn.donLine < 0 || kn.donLine >= satirlar.Count)
                {
                    uyarilar.Add(d.Anahtar + ": GPR satiri bulunamadi.");
                    continue;
                }
                byte[] donSatir = yeniSatir.TryGetValue(kn.donLine, out var ds) ? ds : Kes(b, satirlar[kn.donLine]);
                if (!TrySonHucreDegistir(donSatir, e1252, eski => DonatiHucresi(eski, d, uyarilar), out byte[] donYeni))
                    continue;
                yeniSatir[kn.donLine] = donYeni;

                double eskiAs = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(d.EskiDonati);
                double yeniAs = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(d.YeniDonati);
                if (kn.asLine >= 0 && kn.asLine < satirlar.Count && eskiAs > 0.01 && yeniAs > 0.01)
                {
                    // Dikdörtgen: Ac = Bx×By (kesin). Poligon: eski oran × yeni/eski As.
                    double acCm2 = 0;
                    if (tablo != null && tablo.TryGetValue(d.Anahtar, out var tb))
                    {
                        var me = Regex.Match(tb.ebat ?? "", @"^\s*(\d+)\s*/\s*(\d+)\s*$");
                        if (me.Success)
                            acCm2 = double.Parse(me.Groups[1].Value, CultureInfo.InvariantCulture)
                                * double.Parse(me.Groups[2].Value, CultureInfo.InvariantCulture);
                    }
                    byte[] asSatir = yeniSatir.TryGetValue(kn.asLine, out var a0) ? a0 : Kes(b, satirlar[kn.asLine]);
                    if (TrySonHucreDegistir(asSatir, e1252, eski => AsAcHucresi(eski, yeniAs / eskiAs, acCm2 > 1.0 ? yeniAs / acCm2 : -1.0), out byte[] asYeni))
                        yeniSatir[kn.asLine] = asYeni;
                }
                n++;
            }
            return n;
        }

        private static string DonatiHucresi(string eski, Degisiklik d, List<string> uyarilar)
        {
            int w = eski.Length;
            string mevcut = eski.Trim();
            if (mevcut.IndexOf("etriye", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                uyarilar.Add(d.Anahtar + ": donati hucresi etriye ile ortak, yazilmadi.");
                return null;
            }
            if (!AyniDonati(mevcut, d.EskiDonati))
            {
                uyarilar.Add(d.Anahtar + ": GPR'deki donati (" + mevcut + ") beklenenden farkli, yazilmadi.");
                return null;
            }
            string yeni = KolonDonatiTableDrawer.NormalizeDiameterSymbol(d.YeniDonati).Trim();
            if (yeni.Length > w)
            {
                uyarilar.Add(d.Anahtar + ": " + yeni + " hucreye sigmiyor (" + w.ToString(CultureInfo.InvariantCulture) + " karakter), yazilmadi.");
                return null;
            }
            return yeni.PadRight(w);
        }

        private static string AsAcHucresi(string eski, double oran, double kesinOran)
        {
            var m = AsAcRx.Match(eski);
            if (!m.Success) return null;
            if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double r) || r <= 0)
                return null;
            string fmt = "0." + new string('0', Math.Max(4, m.Groups[1].Value.Length - m.Groups[1].Value.IndexOf('.') - 1));
            string rYeni = (kesinOran > 0 ? kesinOran : r * oran).ToString(fmt, CultureInfo.InvariantCulture);
            string s = eski.Substring(0, m.Groups[1].Index) + rYeni + eski.Substring(m.Groups[1].Index + m.Groups[1].Length);
            s = s.TrimEnd();
            if (s.Length > eski.Length) return null;
            return s.PadRight(eski.Length);
        }

        /// <summary>Aynı çap→adet dağılımı mı (yazım farkı: 2×3ø14 = 6ø14, (govde) eki).</summary>
        public static bool AyniDonati(string a, string b)
        {
            if (!KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(a, out var da) ||
                !KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(b, out var db))
                return false;
            if (da.Count != db.Count) return false;
            foreach (var kv in da)
            {
                if (!db.TryGetValue(kv.Key, out int v) || v != kv.Value) return false;
            }
            return true;
        }

        // ───────────────────────────── kiriş ─────────────────────────────

        // "2ø12(mon.)", "2×3ø16(düz)", "3ø12(sağ üst ila.)"; hücre sonunda kesik ")" olabilir.
        private static readonly Regex KirisTokenRx = new Regex(
            @"(?:(\d+)\s*[×x]\s*)?(\d+)\s*ø\s*(\d{1,2})\s*\(([^)+]*)\)?",
            RegexOptions.CultureInvariant);
        private static readonly Regex GprKonumSatiriRx = new Regex(@"^\s*-?\d+,-?\d+,-?\d+,-?\d+,-?\d+,-?\d+\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex KirisIdRx =new Regex(@"^\s*(K[0-9A-Z]{0,3}-\d{1,4})", RegexOptions.CultureInvariant);

        /// <summary>GPR etiketi → kısa ad (mon, gov, duz, solust, sagust, solalt, sagalt) veya null.</summary>
        internal static string KirisEtiketAdi(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string t = tag.Trim().ToLowerInvariant()
                .Replace('ö', 'o').Replace('ü', 'u').Replace('ğ', 'g').Replace('ð', 'g').Replace('ı', 'i').Replace('ş', 's');
            if (t.StartsWith("mon", StringComparison.Ordinal)) return "mon";
            if (t.StartsWith("gov", StringComparison.Ordinal)) return "gov";
            if (t.StartsWith("duz", StringComparison.Ordinal)) return "duz";
            bool sol = t.StartsWith("sol", StringComparison.Ordinal), sag = t.StartsWith("sag", StringComparison.Ordinal);
            if (!(sol || sag) || t.IndexOf("il", StringComparison.Ordinal) < 0) return null;
            bool ust = t.IndexOf("ust", StringComparison.Ordinal) >= 0;
            bool alt = t.IndexOf("alt", StringComparison.Ordinal) >= 0;
            if (ust == alt) return null;
            return (sol ? "sol" : "sag") + (ust ? "ust" : "alt");
        }

        private static string KirisEtiketYazi(string ad)
        {
            switch (ad)
            {
                case "mon": return "mon.";
                case "gov": return "göv.";
                case "duz": return "düz";
                case "solust": return "sol üst ila.";
                case "sagust": return "sağ üst ila.";
                case "solalt": return "sol alt ila.";
                case "sagalt": return "sağ alt ila.";
                default: return ad;
            }
        }

        /// <summary>GPR kiriş betonarme bloklarını tarar: anahtar → blok satır indeksleri.</summary>
        internal static Dictionary<string, List<int>> KirisBloklari(byte[] b, List<(int start, int len)> satirlar)
        {
            var sonuc = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            Encoding e1254 = Ansi(1254);
            bool kirisBolumu = false;
            List<int> blok = null;
            for (int i = 0; i < satirlar.Count; i++)
            {
                byte[] sb = Kes(b, satirlar[i]);
                bool utf8 = IndexOf(sb, 0xC2, 0xA1, 0) >= 0;
                string s = (utf8 ? new UTF8Encoding(false, false) : e1254).GetString(sb);
                if (s.IndexOf("BETONARME HESAP SONU", StringComparison.Ordinal) >= 0)
                {
                    string t = s.Trim();
                    kirisBolumu = t.StartsWith("K", StringComparison.Ordinal) && !t.StartsWith("KOLON", StringComparison.Ordinal);
                    blok = null;
                    continue;
                }
                if (!kirisBolumu) continue;
                // GPR'de her tablo satırının önünde "130,270,0,0,8,1" konum satırı var; blok sürer.
                if (GprKonumSatiriRx.IsMatch(s)) continue;
                if (s.Length == 0 || s[0] != '¡') { blok = null; continue; }
                int ikinci = s.IndexOf('¡', 1);
                string ilk = ikinci > 0 ? s.Substring(1, ikinci - 1) : "";
                var m = KirisIdRx.Match(ilk);
                if (m.Success)
                {
                    string key = m.Groups[1].Value;
                    blok = new List<int>();
                    if (!sonuc.ContainsKey(key)) sonuc[key] = blok;
                }
                blok?.Add(i);
            }
            return sonuc;
        }

        private static int KirisHazirla(byte[] b, List<(int start, int len)> satirlar,
            IList<KirisDegisiklik> kirisler, Dictionary<int, byte[]> yeniSatir, List<string> uyarilar)
        {
            var bloklar = KirisBloklari(b, satirlar);
            Encoding e1254 = Ansi(1254);
            int n = 0;
            foreach (var d in kirisler)
            {
                if (d == null) continue;
                string key = d.Anahtarlar.FirstOrDefault(k => bloklar.ContainsKey(k));
                if (key == null)
                {
                    uyarilar.Add(d.Etiket + ": GPR kiris satiri bulunamadi.");
                    continue;
                }
                d.GprAnahtar = key;
                var satirIdx = bloklar[key];
                // Hücre metinleri ve genişlikleri
                var hucre = new List<string>();
                foreach (int li in satirIdx)
                {
                    byte[] sb = yeniSatir.TryGetValue(li, out var y0) ? y0 : Kes(b, satirlar[li]);
                    string h = null;
                    TrySonHucreDegistir(sb, e1254, x => { h = x; return null; }, out _);
                    hucre.Add(h);
                }
                // Etiket → (satır, eşleşme)
                var yer = new Dictionary<string, (int row, Match m)>();
                for (int r = 0; r < hucre.Count; r++)
                {
                    if (hucre[r] == null) continue;
                    foreach (Match m in KirisTokenRx.Matches(hucre[r]))
                    {
                        string ad = KirisEtiketAdi(m.Groups[4].Value);
                        if (ad != null && !yer.ContainsKey(ad)) yer[ad] = (r, m);
                    }
                }
                bool hata = false;
                var yeniHucre = new List<string>(hucre);
                // Aynı satırdaki değişiklikleri sağdan sola uygula (indeksler bozulmasın).
                var islemler = new List<(int row, int idx, int len, string yeni)>();
                foreach (var kv in d.Yeni)
                {
                    string ad = kv.Key;
                    var (adet, cap) = kv.Value;
                    d.Eski.TryGetValue(ad, out var eski);
                    if (yer.TryGetValue(ad, out var y))
                    {
                        int mul = y.m.Groups[1].Success ? int.Parse(y.m.Groups[1].Value, CultureInfo.InvariantCulture) : 1;
                        int gAdet = mul * int.Parse(y.m.Groups[2].Value, CultureInfo.InvariantCulture);
                        int gCap = int.Parse(y.m.Groups[3].Value, CultureInfo.InvariantCulture);
                        if (gAdet != eski.adet || gCap != eski.cap)
                        {
                            uyarilar.Add(string.Format(CultureInfo.InvariantCulture, "{0}: GPR {1} ({2}ø{3}) KMX'ten ({4}ø{5}) farkli, kiris yazilmadi.",
                                d.Etiket, KirisEtiketYazi(ad), gAdet, gCap, eski.adet, eski.cap));
                            hata = true;
                            break;
                        }
                        if (adet > 0 && cap > 0)
                        {
                            string t = adet.ToString(CultureInfo.InvariantCulture) + "ø" + cap.ToString(CultureInfo.InvariantCulture)
                                + "(" + KirisEtiketYazi(ad) + (y.m.Value.EndsWith(")", StringComparison.Ordinal) ? ")" : "");
                            islemler.Add((y.row, y.m.Index, y.m.Length, t));
                        }
                        else
                        {
                            // Silme: önündeki ya da arkasındaki "+" ile birlikte.
                            string h = hucre[y.row];
                            int s0 = y.m.Index, s1 = y.m.Index + y.m.Length;
                            if (s1 < h.Length && h[s1] == '+') s1++;
                            else if (s0 > 0 && h[s0 - 1] == '+') s0--;
                            islemler.Add((y.row, s0, s1 - s0, ""));
                        }
                    }
                    else if (adet > 0 && cap > 0)
                    {
                        uyarilar.Add(d.Etiket + ": GPR'de " + KirisEtiketYazi(ad) + " satiri yok, kiris yazilmadi.");
                        hata = true;
                        break;
                    }
                }
                if (hata) continue;
                foreach (var op in islemler.OrderByDescending(o => o.row).ThenByDescending(o => o.idx))
                {
                    string h = yeniHucre[op.row];
                    yeniHucre[op.row] = h.Substring(0, op.idx) + op.yeni + h.Substring(op.idx + op.len);
                }
                var hazir = new Dictionary<int, byte[]>();
                for (int r = 0; r < hucre.Count && !hata; r++)
                {
                    if (hucre[r] == null || yeniHucre[r] == hucre[r]) continue;
                    string t = yeniHucre[r].Trim();
                    if (t.StartsWith("+", StringComparison.Ordinal)) t = t.Substring(1);
                    if (t.Length > hucre[r].Length)
                    {
                        uyarilar.Add(d.Etiket + ": " + t + " hucreye sigmiyor, kiris yazilmadi.");
                        hata = true;
                        break;
                    }
                    int li = satirIdx[r];
                    byte[] sb = yeniSatir.TryGetValue(li, out var y0) ? y0 : Kes(b, satirlar[li]);
                    string pad = t.PadRight(hucre[r].Length);
                    if (!TrySonHucreDegistir(sb, e1254, _ => pad, out byte[] yb)) { hata = true; break; }
                    hazir[li] = yb;
                }
                if (hata || hazir.Count == 0) continue;
                foreach (var kv in hazir) yeniSatir[kv.Key] = kv.Value;
                n++;
            }
            return n;
        }

        // ───────────────────────────── ortak ─────────────────────────────

        private static Encoding Ansi(int cp) =>
            WindowsAnsiEncodings.TryGet(cp, out Encoding e) ? e : Encoding.GetEncoding(28591);

        /// <summary>
        /// Satırın son tablo hücresini (son iki '¡' arası) değiştirir. Tek baytlı (A1) ve UTF-8 (C2 A1) ayraç.
        /// </summary>
        private static bool TrySonHucreDegistir(byte[] satir, Encoding tekBayt, Func<string, string> donustur, out byte[] yeni)
        {
            yeni = null;
            if (satir == null || satir.Length < 3) return false;
            bool utf8 = IndexOf(satir, 0xC2, 0xA1, 0) >= 0;
            int sepLen = utf8 ? 2 : 1;
            var seps = new List<int>();
            for (int i = 0; i < satir.Length; i++)
            {
                if (utf8 ? (satir[i] == 0xC2 && i + 1 < satir.Length && satir[i + 1] == 0xA1) : satir[i] == 0xA1)
                {
                    seps.Add(i);
                    if (utf8) i++;
                }
            }
            if (seps.Count < 2) return false;
            int last = seps[seps.Count - 1];
            for (int i = last + sepLen; i < satir.Length; i++)
            {
                if (satir[i] != (byte)' ' && satir[i] != (byte)'\t') return false; // son ayraç satır sonunda değil
            }
            int prev = seps[seps.Count - 2];
            int cs = prev + sepLen;
            int clen = last - cs;
            if (clen <= 0) return false;
            Encoding enc = utf8 ? new UTF8Encoding(false, false) : tekBayt;
            string hucre = enc.GetString(satir, cs, clen);
            string yeniHucre = donustur(hucre);
            if (yeniHucre == null) return false;
            byte[] hb = enc.GetBytes(yeniHucre);
            yeni = new byte[satir.Length - clen + hb.Length];
            Buffer.BlockCopy(satir, 0, yeni, 0, cs);
            Buffer.BlockCopy(hb, 0, yeni, cs, hb.Length);
            Buffer.BlockCopy(satir, last, yeni, cs + hb.Length, satir.Length - last);
            return true;
        }

        private static int IndexOf(byte[] b, byte x, byte y, int from)
        {
            for (int i = from; i + 1 < b.Length; i++)
                if (b[i] == x && b[i + 1] == y) return i;
            return -1;
        }

        private static byte[] Kes(byte[] b, (int start, int len) r)
        {
            var o = new byte[r.len];
            Buffer.BlockCopy(b, r.start, o, 0, r.len);
            return o;
        }

        /// <summary><see cref="KolonDonatiTableDrawer"/> ham satır bölmesiyle aynı indeksler (CR, LF, CRLF).</summary>
        internal static List<(int start, int len)> SatirAraliklari(byte[] b)
        {
            var list = new List<(int, int)>(Math.Max(256, b.Length / 64));
            int start = 0;
            for (int i = 0; i <= b.Length; i++)
            {
                if (i < b.Length && b[i] != (byte)'\n' && b[i] != (byte)'\r')
                    continue;
                list.Add((start, Math.Max(0, i - start)));
                if (i < b.Length && b[i] == (byte)'\r' && i + 1 < b.Length && b[i + 1] == (byte)'\n')
                    i++;
                start = i + 1;
            }
            return list;
        }
    }
}
