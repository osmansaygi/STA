using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace ST4Yardimci
{
    /// <summary>
    /// GENELMETRAJ demir çözücüsü (AutoCAD'den bağımsız; test ACadSharp ile).
    /// Pafta = SheetViewOut; antet kutusu = içinde SHEETSUMMARY / TEXT-175 yazısı olan küçük SheetView.
    /// Antet adı (TEXT-175) + "(BENZER KATLAR: …)" satırından katlar ve eleman türü çıkar.
    /// Demir: paftadaki DONATIMETRAJ demir tablolarının çap özet satırları (øN | kg/m | boy | kg);
    /// "TOPLAM DEMIR METRAJI" tablosu sayılmaz. Hasır: "HASIR DEMIR TOPLAM (kg)" satırı.
    /// Benzer katlı paftanın tablosu (kat çarpanlı) listelenen katlara eşit bölünür.
    /// </summary>
    internal static class GenelMetrajDemir
    {
        internal sealed class Yazi { public double X, Y, H; public string S, Katman; }
        internal sealed class Cerceve { public double MinX, MinY, MaxX, MaxY; public bool Dis, Ic; public double Alan => (MaxX - MinX) * (MaxY - MinY); }

        internal sealed class Antet
        {
            public string Ad = "", Benzer = "";
            /// <summary>Kat adı antetten değil paftadaki eleman adlarının kat kodundan çıkarıldıysa açıklama.</summary>
            public string Kaynak = "";
            /// <summary>Kat anahtarları (T, B2, S, Z, A, N1, C veya ?ad). Kullanıcı formda değiştirebilir.</summary>
            public List<string> Katlar = new List<string>();
            public string Eleman = "Diğer";
            public readonly SortedDictionary<int, double> Kg = new SortedDictionary<int, double>();
            public double Hasir;
            public int Tablo;
            public bool Dahil = true;
            public double X, Y;
            public double DemirToplam => Kg.Values.Sum() + Hasir;
            public string KatYazisi => string.Join(", ", Katlar.Select(KatAdi));
        }

        internal sealed class Sonuc
        {
            public readonly List<Antet> Antetler = new List<Antet>();
            public readonly List<string> Uyarilar = new List<string>();
            public int ToplamTabloAtlandi;
        }

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        // ---------------- kat / eleman ----------------

        internal static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string u;
            try { u = s.ToUpper(CultureInfo.GetCultureInfo("tr-TR")); } catch { u = s.ToUpperInvariant(); }
            return u.Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C');
        }

        private static readonly Regex RxKat = new Regex(
            @"(?<b>(?<bn>\d+)\s*\.?\s*BODRUM)|(?<b0>BODRUM)|(?<t>TEMEL|RADYE)|(?<s>SU\s*BASMAN)|(?<z>ZEMIN)|(?<a>\bASMA)|(?<n>(?<nn>\d+)\s*\.\s*(?:NORMAL|KAT)|(?<nn2>\d+)\s+NORMAL)|(?<c>CATI)",
            RegexOptions.Compiled);

        /// <summary>Metindeki kat adlarını görünüş sırasıyla anahtara çevirir (tekrarsız).</summary>
        internal static List<string> KatAnahtarlari(string metin)
        {
            var r = new List<string>();
            foreach (Match m in RxKat.Matches(Fold(metin)))
            {
                string k = null;
                if (m.Groups["b"].Success) k = "B" + int.Parse(m.Groups["bn"].Value, Inv);
                else if (m.Groups["b0"].Success) k = "B1";
                else if (m.Groups["t"].Success) k = "T";
                else if (m.Groups["s"].Success) k = "S";
                else if (m.Groups["z"].Success) k = "Z";
                else if (m.Groups["a"].Success) k = "A";
                else if (m.Groups["n"].Success) k = "N" + int.Parse(m.Groups["nn"].Success ? m.Groups["nn"].Value : m.Groups["nn2"].Value, Inv);
                else if (m.Groups["c"].Success) k = "C";
                if (k != null && !r.Contains(k)) r.Add(k);
            }
            return r;
        }

        /// <summary>Tek kat adı (ST4 kat adı, form girişi) → anahtar; tanınmazsa "?AD".</summary>
        internal static string KatAnahtari(string ad)
        {
            var l = KatAnahtarlari(ad);
            if (l.Count > 0) return l[0];
            string t = (ad ?? "").Trim();
            return t.Length == 0 ? "?" : "?" + t.ToUpper(CultureInfo.GetCultureInfo("tr-TR"));
        }

        internal static string KatAdi(string k)
        {
            if (string.IsNullOrEmpty(k)) return "?";
            switch (k[0])
            {
                case 'T': return "TEMEL";
                case 'B': return k.Substring(1) + ". BODRUM KAT";
                case 'S': return "SUBASMAN";
                case 'Z': return "ZEMİN KAT";
                case 'A': return "ASMA KAT";
                case 'N': return k.Substring(1) + ". NORMAL KAT";
                case 'C': return "ÇATI KAT";
                default: return k.Length > 1 ? k.Substring(1) : "?";
            }
        }

        internal static int KatSirasi(string k)
        {
            if (string.IsNullOrEmpty(k)) return 9999;
            int n = 0;
            if (k.Length > 1) int.TryParse(k.Substring(1), NumberStyles.Integer, Inv, out n);
            switch (k[0])
            {
                case 'T': return 0;
                case 'B': return 100 - Math.Min(n, 99);
                case 'S': return 200;
                case 'Z': return 300;
                case 'A': return 350;
                case 'N': return 400 + n;
                case 'C': return 900;
                default: return 1000;
            }
        }

        internal static readonly string[] Elemanlar = { "Temel", "Döşeme", "Kiriş", "Kolon / perde", "Merdiven", "Diğer" };

        internal static string ElemanBul(string ad, List<string> katlar)
        {
            string f = Fold(ad);
            if (Regex.IsMatch(f, @"TEMEL|RADYE") || (katlar.Count == 1 && katlar[0] == "T")) return "Temel";
            if (Regex.IsMatch(f, @"KOLON|PERDE")) return "Kolon / perde";
            if (f.Contains("KIRIS")) return "Kiriş";
            if (f.Contains("MERDIVEN")) return "Merdiven";
            if (Regex.IsMatch(f, @"KALIP|DOSEME|PLAK|HASIR|DONATI\s*PLAN|MANTAR")) return "Döşeme";
            return "Diğer";
        }

        /// <summary>Antet adı + benzer satırı → katlar ve eleman.</summary>
        internal static void AdCoz(Antet a)
        {
            a.Katlar = KatAnahtarlari(a.Ad + " " + a.Benzer);
            if (a.Katlar.Count == 0 && a.Ad.Length > 0) a.Katlar.Add("?" + a.Ad.ToUpper(CultureInfo.GetCultureInfo("tr-TR")));
            a.Eleman = ElemanBul(a.Ad, a.Katlar);
        }

        // ---------------- tablo satırları ----------------

        internal static bool Sayi(string s, out double v)
        {
            v = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            return double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, Inv, out v);
        }

        private static readonly Regex RxCap = new Regex(@"^(?:ø|Ø|⌀|Φ|φ|%%[Cc])\s*(\d{1,2})$", RegexOptions.Compiled);

        internal static double BirimKg(int cap) => cap * cap * 0.00617;

        private enum Baslik { Demir, Toplam }

        /// <summary>Seçilen yazı ve çerçevelerden antet antet demir metrajı.</summary>
        internal static Sonuc Coz(List<Yazi> yazilar, List<Cerceve> cerceveler, IDictionary<string, string> katKodu = null)
        {
            var sonuc = new Sonuc();
            var dis = cerceveler.Where(c => c.Dis).ToList();
            bool Icinde(Cerceve c, double x, double y, double pay = 0) => x >= c.MinX - pay && x <= c.MaxX + pay && y >= c.MinY - pay && y <= c.MaxY + pay;

            // antet kutuları
            var kutular = new List<(Cerceve C, Antet A)>();
            // Antet kutusu SHEETSUMMARY alanlarını taşır; çizim çerçevesinde de TEXT-175 kat yazıları olabilir.
            bool ozetVar = yazilar.Any(t => Katman(t, "SHEETSUMMARY"));
            foreach (var c in cerceveler.Where(c => !c.Dis && !c.Ic).OrderBy(c => c.Alan))
            {
                var ic = yazilar.Where(t => Icinde(c, t.X, t.Y)).ToList();
                if (!ic.Any(t => ozetVar ? Katman(t, "SHEETSUMMARY") : Katman(t, "TEXT-175"))) continue;
                // içinde başka küçük antet kutusu varsa bu büyük çizim çerçevesidir
                if (kutular.Any(k => Icinde(c, (k.C.MinX + k.C.MaxX) / 2, (k.C.MinY + k.C.MaxY) / 2))) continue;
                var a = new Antet { X = (c.MinX + c.MaxX) / 2, Y = c.MinY };
                var t175 = ic.Where(t => Katman(t, "TEXT-175")).ToList();
                var adlar = t175.Where(t => !t.S.TrimStart().StartsWith("(")).OrderByDescending(t => t.H).ThenByDescending(t => t.Y).ToList();
                if (adlar.Count == 0)
                    adlar = ic.Where(t => Regex.IsMatch(Fold(t.S), @"PLAN|ACILIM|DETAY|KAT\b|TEMEL")).OrderByDescending(t => t.H).ToList();
                if (adlar.Count > 0)
                {
                    double h = adlar[0].H;
                    a.Ad = string.Join(" ", adlar.Where(t => Math.Abs(t.H - h) < 0.01).OrderByDescending(t => t.Y).Select(t => t.S.Trim()));
                }
                a.Benzer = string.Join(" ", t175.Where(t => t.S.TrimStart().StartsWith("(") && Fold(t.S).Contains("BENZER")).Select(t => t.S.Trim()));
                AdCoz(a);
                kutular.Add((c, a));
            }

            Antet Sahibi(double x, double y)
            {
                // önce pafta (SheetViewOut) içindeki antet kutusu
                var p = dis.Where(c => Icinde(c, x, y)).OrderBy(c => c.Alan).FirstOrDefault();
                if (p != null)
                {
                    var ad = kutular.Where(k => Icinde(p, k.A.X, k.C.MinY + 1)).ToList();
                    if (ad.Count > 0) return ad.OrderBy(k => Math.Abs(k.A.X - x)).First().A;
                }
                // pafta yoksa antet kutusunun üstündeki sütun
                var sutun = kutular.Where(k => x >= k.C.MinX - 30 && x <= k.C.MaxX + 30 && y >= k.C.MinY).OrderBy(k => y - k.C.MinY).FirstOrDefault();
                return sutun.A;
            }

            // tablo başlıkları
            var basliklar = new List<(Yazi T, Baslik B)>();
            foreach (var t in yazilar)
            {
                string f = Fold(t.S);
                if (f.Contains("TOPLAM DEMIR METRAJI")) basliklar.Add((t, Baslik.Toplam));
                else if (f.Contains("DEMIR TABLOSU") || f.Contains("HASIR TABLOSU") || f.Contains("HASIR METRAJ")) basliklar.Add((t, Baslik.Demir));
            }
            bool ToplamTablosunda(Yazi r)
            {
                double s = Math.Max(0.5, r.H / 10.0);
                var b = basliklar.Where(x => x.T.Y > r.Y && Math.Abs(x.T.X - r.X) < 650 * s && x.T.Y - r.Y < 2500 * s)
                                 .OrderBy(x => x.T.Y - r.Y).FirstOrDefault();
                return b.T != null && b.B == Baslik.Toplam;
            }

            var antetsiz = new Antet { Ad = "ANTETSİZ TABLOLAR", Katlar = new List<string> { "?ANTETSİZ" } };
            var tabloSay = new Dictionary<Antet, HashSet<long>>();
            void TabloSay(Antet a, Yazi r)
            {
                if (!tabloSay.TryGetValue(a, out var h)) tabloSay[a] = h = new HashSet<long>();
                h.Add((long)Math.Round(r.X / 50.0));
            }

            // çap özet satırları
            foreach (var n in yazilar)
            {
                var m = RxCap.Match((n.S ?? "").Trim());
                if (!m.Success || !int.TryParse(m.Groups[1].Value, NumberStyles.Integer, Inv, out int cap) || cap <= 0) continue;
                double tol = Math.Max(3, 0.6 * n.H), s = Math.Max(0.5, n.H / 10.0);
                var sag = yazilar.Where(o => !ReferenceEquals(o, n) && Math.Abs(o.Y - n.Y) <= tol && o.X > n.X + 2 && o.X < n.X + 700 * s && Sayi(o.S, out _))
                                 .OrderBy(o => o.X).ToList();
                if (sag.Count < 3) continue;
                Sayi(sag[0].S, out double birim);
                if (Math.Abs(birim - BirimKg(cap)) > 0.03) continue;
                Sayi(sag[2].S, out double kg);
                if (kg <= 0) continue;
                if (ToplamTablosunda(n)) { sonuc.ToplamTabloAtlandi++; continue; }
                Antet a = Sahibi(n.X, n.Y) ?? antetsiz;
                a.Kg[cap] = (a.Kg.TryGetValue(cap, out double v) ? v : 0) + kg;
                TabloSay(a, n);
            }

            // hasır toplamları
            foreach (var n in yazilar)
            {
                string f = Fold(n.S);
                if (!f.Contains("HASIR DEMIR TOPLAM")) continue;
                double tol = Math.Max(3, 0.6 * n.H);
                var deger = yazilar.Where(o => Math.Abs(o.Y - n.Y) <= tol && o.X > n.X + 2 && Sayi(o.S, out _)).OrderBy(o => o.X).FirstOrDefault();
                if (deger == null || !Sayi(deger.S, out double kg) || kg <= 0) continue;
                if (ToplamTablosunda(n)) { sonuc.ToplamTabloAtlandi++; continue; }
                Antet a = Sahibi(n.X, n.Y) ?? antetsiz;
                a.Hasir += kg;
                TabloSay(a, n);
            }

            foreach (var k in kutular)
            {
                if (k.A.Kg.Count == 0 && k.A.Hasir <= 0) continue;
                var parcalar = DetayKatlari(k.A, k.C, yazilar, cerceveler, katKodu);
                if (parcalar == null) { sonuc.Antetler.Add(k.A); continue; }
                sonuc.Antetler.AddRange(parcalar);
                foreach (var p in parcalar) tabloSay[p] = tabloSay.TryGetValue(k.A, out var th) ? th : new HashSet<long>();
                sonuc.Uyarilar.Add("\"" + k.A.Ad + "\" demiri paftadaki eleman adlarının kat kodlarına göre " + string.Join(", ", parcalar.Select(p => p.KatYazisi)) + " katlarına dağıtıldı" + (katKodu != null && katKodu.Count > 0 ? " (kat kodları ST4'ten)." : "."));
            }
            if (antetsiz.Kg.Count > 0 || antetsiz.Hasir > 0)
            {
                sonuc.Antetler.Add(antetsiz);
                sonuc.Uyarilar.Add("Bir paftaya (SheetViewOut / antet kutusu) bağlanamayan demir tablosu var: \"ANTETSİZ\" satırında; katını formda yazın.");
            }
            foreach (var a in sonuc.Antetler)
            {
                a.Tablo = tabloSay.TryGetValue(a, out var h) ? h.Count : 0;
                if (a.Katlar.Any(x => x.StartsWith("?", StringComparison.Ordinal)) && !ReferenceEquals(a, antetsiz))
                    sonuc.Uyarilar.Add("Kat adı tanınmadı: \"" + a.Ad + "\" — formda kat yazın.");
            }
            sonuc.Antetler.Sort((p, q) =>
            {
                int c = KatSirasi(p.Katlar.FirstOrDefault()).CompareTo(KatSirasi(q.Katlar.FirstOrDefault()));
                return c != 0 ? c : p.X.CompareTo(q.X);
            });
            return sonuc;
        }

        // ---------------- detay paftası (kapama perde vb.) kat dağılımı ----------------

        // Eleman adı: P1B-087, P2B-087, PZ-106, S1B-14 → kat kodu 1B / 2B / Z. Kodsuz "P-78" (kat tablosu) sayılmaz.
        private static readonly Regex RxElemanAdi = new Regex(@"^\s*[PSK](?<k>\d*[A-Z]|\d+)\s*-\s*\d+", RegexOptions.Compiled);
        // Donatı yazısı: 3x17ø10/20 L=250, 2x25ø14/17 L=185, 3x2x6ø12/20 L=380.
        private static readonly Regex RxDonatiYazisi = new Regex(
            @"^\s*(?<c>(?:\d+\s*[xX×]\s*)*)(?<n>\d+)\s*(?:ø|Ø|⌀|Φ|φ|%%[cC])\s*(?<d>\d{1,2})(?!\d)[^L=]*L\s*=\s*(?<l>\d+(?:[.,]\d+)?)", RegexOptions.Compiled);

        /// <summary>Donatı yazısının ağırlığı (kg); yazı donatı değilse false.</summary>
        internal static bool DonatiYazisiKg(string s, out int cap, out double kg)
        {
            cap = 0; kg = 0;
            var m = RxDonatiYazisi.Match(s ?? "");
            if (!m.Success || !int.TryParse(m.Groups["d"].Value, NumberStyles.Integer, Inv, out cap) || cap <= 0) return false;
            double adet = double.Parse(m.Groups["n"].Value, Inv);
            foreach (Match c in Regex.Matches(m.Groups["c"].Value, @"\d+")) adet *= double.Parse(c.Value, Inv);
            if (!Sayi(m.Groups["l"].Value, out double l) || l <= 0 || adet <= 0) return false;
            kg = adet * l / 100.0 * BirimKg(cap);
            return true;
        }

        /// <summary>ST4 /Story/ bölümü: kat adı, kısa ad (2B-), veri satırı → kısa kod (2B) → kat anahtarı (B2).</summary>
        internal static Dictionary<string, string> St4KatKodlari(IEnumerable<string> satirlar)
        {
            var r = new Dictionary<string, string>(StringComparer.Ordinal);
            var l = new List<string>();
            bool ic = false;
            foreach (string s0 in satirlar)
            {
                string s = (s0 ?? "").Trim();
                if (s.StartsWith("/", StringComparison.Ordinal)) { if (ic) break; ic = s.StartsWith("/Story/", StringComparison.OrdinalIgnoreCase); continue; }
                if (ic) l.Add(s);
            }
            for (int i = 0; i + 2 < l.Count; i += 3)
            {
                if (l[i + 2].IndexOf(',') < 0) break;
                string kod = Fold(l[i + 1]).Trim().TrimEnd('-', '–').Trim();
                string k = KatAnahtari(l[i]);
                if (kod.Length == 0 || kod == "0" || k.StartsWith("?", StringComparison.Ordinal)) continue;
                r[kod] = k;
            }
            return r;
        }

        /// <summary>Kısa kat kodu → anahtar: önce ST4 eşlemesi, yoksa Plan ID kısa ad alışkanlığı (2B, Z, 1, C).</summary>
        internal static string KatKodundan(string kod, IDictionary<string, string> katKodu)
        {
            kod = Fold(kod).Trim();
            if (katKodu != null && katKodu.Count > 0) return katKodu.TryGetValue(kod, out string k) ? k : null;
            Match m;
            if ((m = Regex.Match(kod, @"^(\d+)B$")).Success) return "B" + int.Parse(m.Groups[1].Value, Inv);
            if (kod == "B") return "B1";
            if (kod == "Z") return "Z";
            if (kod == "C") return "C";
            if (kod == "A") return "A";
            if (kod == "S" || kod == "SB") return "S";
            if (kod == "T") return "T";
            if ((m = Regex.Match(kod, @"^(\d+)$")).Success) return "N" + int.Parse(m.Groups[1].Value, Inv);
            return null;
        }

        /// <summary>
        /// Antet adında kat yoksa (KAPAMA PERDE DETAYI gibi): paftadaki donatı yazıları, aynı iç antetteki
        /// görünüşün eleman adlarının (P1B-087) kat koduna göre katlara ayrılır; tablo kg'ı çap çap bu oranla bölünür.
        /// Yazının katı: altındaki en yakın görünüş adı (ad katın alt kotunda durur); en alttakinin altı en alt kat.
        /// Görünüş adı = her kat kodunun iç antetteki en üst yazısı (alttaki plan kesiti adları tekrar eder).
        /// </summary>
        private static List<Antet> DetayKatlari(Antet a, Cerceve kutu, List<Yazi> yazilar, List<Cerceve> cerceveler, IDictionary<string, string> katKodu)
        {
            if (a.Katlar.Count == 0 || a.Katlar.Any(k => !k.StartsWith("?", StringComparison.Ordinal))) return null;
            bool Icinde(Cerceve c, double x, double y) => x >= c.MinX && x <= c.MaxX && y >= c.MinY && y <= c.MaxY;
            double kx = (kutu.MinX + kutu.MaxX) / 2, ky = (kutu.MinY + kutu.MaxY) / 2;
            var pafta = cerceveler.Where(c => c.Dis && Icinde(c, kx, ky)).OrderBy(c => c.Alan).FirstOrDefault();
            if (pafta == null) return null;
            var paftaYazi = yazilar.Where(t => Icinde(pafta, t.X, t.Y) && !Icinde(kutu, t.X, t.Y)).ToList();
            var icler = cerceveler.Where(c => c.Ic && c.MinX >= pafta.MinX - 1 && c.MaxX <= pafta.MaxX + 1 && c.MinY >= pafta.MinY - 1 && c.MaxY <= pafta.MaxY + 1).ToList();
            Cerceve Bolge(Yazi t) => icler.Where(c => Icinde(c, t.X, t.Y)).OrderBy(c => c.Alan).FirstOrDefault() ?? pafta;

            var adlar = new List<(Yazi T, string Kat, Cerceve B)>();
            foreach (var t in paftaYazi)
            {
                if (!Katman(t, "ISMI")) continue;
                var m = RxElemanAdi.Match(Fold(t.S));
                if (!m.Success) continue;
                string k = KatKodundan(m.Groups["k"].Value, katKodu);
                if (k != null) adlar.Add((t, k, Bolge(t)));
            }
            if (adlar.Count == 0) return null;
            // perde adları varsa yalnız onlar (kolon adları plan kesitindedir)
            if (adlar.Any(x => Katman(x.T, "PERDE"))) adlar = adlar.Where(x => Katman(x.T, "PERDE")).ToList();
            var gorunus = adlar.GroupBy(x => (x.B, x.Kat)).Select(g => g.OrderByDescending(x => x.T.Y).First()).ToList();

            var pay = new Dictionary<string, SortedDictionary<int, double>>(StringComparer.Ordinal);
            foreach (var t in paftaYazi)
            {
                if (!DonatiYazisiKg(t.S, out int cap, out double kg)) continue;
                var b = Bolge(t);
                var g = gorunus.Where(x => ReferenceEquals(x.B, b)).OrderBy(x => x.T.Y).ToList();
                if (g.Count == 0) continue;
                var alt = g.LastOrDefault(x => x.T.Y <= t.Y + t.H);
                string kat = (alt.T != null ? alt : g[0]).Kat;
                if (!pay.TryGetValue(kat, out var pc)) pay[kat] = pc = new SortedDictionary<int, double>();
                pc[cap] = (pc.TryGetValue(cap, out double v) ? v : 0) + kg;
            }
            if (pay.Count == 0) return null;
            double genel = pay.Values.Sum(p => p.Values.Sum());
            if (genel <= 0) return null;

            var r = new List<Antet>();
            foreach (var p in pay.OrderBy(x => KatSirasi(x.Key)))
            {
                var c = new Antet
                {
                    Ad = a.Ad, Benzer = a.Benzer, Katlar = new List<string> { p.Key }, Eleman = a.Eleman == "Diğer" ? "Kolon / perde" : a.Eleman,
                    Dahil = a.Dahil, X = a.X, Y = a.Y, Kaynak = "Kat: eleman adlarının kat kodu" + (katKodu != null && katKodu.Count > 0 ? " (ST4)" : "")
                };
                double oranGenel = p.Value.Values.Sum() / genel;
                foreach (var kc in a.Kg)
                {
                    double capTop = pay.Values.Sum(x => x.TryGetValue(kc.Key, out double w) ? w : 0);
                    double oran = capTop > 0 ? (p.Value.TryGetValue(kc.Key, out double w2) ? w2 : 0) / capTop : oranGenel;
                    if (oran > 0) c.Kg[kc.Key] = kc.Value * oran;
                }
                c.Hasir = a.Hasir * oranGenel;
                if (c.Kg.Count > 0 || c.Hasir > 0) r.Add(c);
            }
            return r.Count > 0 ? r : null;
        }

        private static bool Katman(Yazi t, string parca) => (t.Katman ?? "").IndexOf(parca, StringComparison.OrdinalIgnoreCase) >= 0;

        // ---------------- kat kat dağıtım ----------------

        internal sealed class KatDemir
        {
            public string Kat;
            public readonly SortedDictionary<int, double> Kg = new SortedDictionary<int, double>();
            public double Hasir;
            /// <summary>Eleman → çap → kg (hasır çap 0).</summary>
            public readonly SortedDictionary<string, SortedDictionary<int, double>> Eleman = new SortedDictionary<string, SortedDictionary<int, double>>(StringComparer.Ordinal);
            public double Toplam => Kg.Values.Sum() + Hasir;
        }

        /// <summary>Dahil antetleri katlarına eşit bölerek kat sırasıyla toplar.</summary>
        internal static List<KatDemir> KatKat(IEnumerable<Antet> antetler)
        {
            var map = new Dictionary<string, KatDemir>(StringComparer.Ordinal);
            foreach (var a in antetler.Where(x => x.Dahil))
            {
                var katlar = a.Katlar.Count > 0 ? a.Katlar : new List<string> { "?" + a.Ad };
                double pay = 1.0 / katlar.Count;
                foreach (string k in katlar)
                {
                    if (!map.TryGetValue(k, out var kd)) map[k] = kd = new KatDemir { Kat = k };
                    if (!kd.Eleman.TryGetValue(a.Eleman, out var el)) kd.Eleman[a.Eleman] = el = new SortedDictionary<int, double>();
                    foreach (var p in a.Kg)
                    {
                        kd.Kg[p.Key] = (kd.Kg.TryGetValue(p.Key, out double v) ? v : 0) + p.Value * pay;
                        el[p.Key] = (el.TryGetValue(p.Key, out double w) ? w : 0) + p.Value * pay;
                    }
                    if (a.Hasir > 0)
                    {
                        kd.Hasir += a.Hasir * pay;
                        el[0] = (el.TryGetValue(0, out double w) ? w : 0) + a.Hasir * pay;
                    }
                }
            }
            return map.Values.OrderBy(x => KatSirasi(x.Kat)).ThenBy(x => x.Kat, StringComparer.Ordinal).ToList();
        }
    }
}
