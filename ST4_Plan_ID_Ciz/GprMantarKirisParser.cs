using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace ST4PlanIdCiz
{
    /// <summary>GPR "MANTAR FİKTİF KİRİŞ BETONARME HESAP SONUÇLARI" bir kiriş kaydı. As değerleri cm²/m.</summary>
    public sealed class GprMantarKiris
    {
        /// <summary>GPR adı, ör. "MB-01", "MZ-001".</summary>
        public string Ad;
        /// <summary>Ad içindeki kat kısa adı ("MB-01" → "B"); tiresiz adlarda numarayla birleşik kalabilir.</summary>
        public string KatKisa;
        /// <summary>Addaki sondaki rakamlar ("MB-01" → 1).</summary>
        public int No;
        /// <summary>"M" sonrası ham kısım, tire ve boşluk atılmış ("MB-01" → "B01"); kat eşlemesi için.</summary>
        public string Govde;
        public double DCm;
        public double BCm;
        /// <summary>Sol mesnet üst As (cm²/m).</summary>
        public double AsUstSol;
        /// <summary>Sol mesnet alt As (cm²/m).</summary>
        public double AsAltSol;
        /// <summary>Açıklık (alt) As (cm²/m).</summary>
        public double AsAciklik;
        /// <summary>Sağ mesnet üst As (cm²/m).</summary>
        public double AsUstSag;
        /// <summary>Sağ mesnet alt As (cm²/m).</summary>
        public double AsAltSag;
        /// <summary>GPR donatı sütunu (satırlar birleşik), bilgi.</summary>
        public string Donati;
        /// <summary>"max M (tm)" satırı: sol üst, açıklık, sağ üst momentleri (işaretli) ve beton fcd (kg/cm²).</summary>
        public double MUstSol, MAciklik, MUstSag, FcdKgCm2;
        public bool MomentVar;
        /// <summary>GPR'deki özgün As (momentten As kuralından önce). NaN: kural çalışmadı, As* özgündür.</summary>
        public double StaUstSol = double.NaN, StaAciklik = double.NaN, StaUstSag = double.NaN;
        public double OzgunUstSol => double.IsNaN(StaUstSol) ? AsUstSol : StaUstSol;
        public double OzgunAciklik => double.IsNaN(StaAciklik) ? AsAciklik : StaAciklik;
        public double OzgunUstSag => double.IsNaN(StaUstSag) ? AsUstSag : StaUstSag;
    }

    /// <summary>Son momentten As kuralının ölçümü (hesap raporu için).</summary>
    public sealed class GprMomentKural
    {
        public bool Uygulandi;
        public double Pay, ModUst, ModAlt, Yayilim;
        public int Olcum, Serit, Degisen;
        /// <summary>true: moment şerit genişliğine bölünerek (1 m) hesaplandı.</summary>
        public bool MetreBasina;
    }

    /// <summary>
    /// ST4 yanındaki GPR'den mantar fiktif kirişlerinin betonarme sonuçları (AutoCAD'den bağımsız).
    /// Kayıt 6 satır: "MB-01 Mduz. (tm)", "max M (tm)", "D=28 fcd", "B=100 As'", "As (cm²)", "Asw".
    /// As satırı sütunları: üstMsol, altMsol, Mac., üstMsağ, altMsağ — değerler B'den bağımsız cm²/m
    /// (SANER_01 B=100 ve SEL_BLD_07 B=140'ta donatı yazısıyla doğrulandı).
    /// </summary>
    public static class GprMantarKirisParser
    {
        private static readonly Regex AdRx = new Regex(@"^\s*(M\S*?\d+)\s*Mduz", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex DRx = new Regex(@"^\s*D\s*=\s*([\d.]+)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex BRx = new Regex(@"^\s*B\s*=\s*([\d.]+)", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex AsRx = new Regex(@"^\s*As\s+\(cm", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static List<GprMantarKiris> TryRead(string st4Path, out string not)
        {
            not = null;
            string gpr = Path.ChangeExtension(st4Path ?? string.Empty, ".GPR");
            if (!File.Exists(gpr)) gpr = Path.ChangeExtension(st4Path ?? string.Empty, ".gpr");
            if (!File.Exists(gpr))
            {
                not = "GPR yok";
                return new List<GprMantarKiris>();
            }
            try
            {
                WindowsAnsiEncodings.EnsureRegistered();
                return Parse(WindowsAnsiEncodings.ReadAllLines(gpr));
            }
            catch (Exception ex)
            {
                not = ex.Message;
                return new List<GprMantarKiris>();
            }
        }

        public static List<GprMantarKiris> Parse(IList<string> lines)
        {
            var list = new List<GprMantarKiris>();
            if (lines == null) return list;
            bool bolum = false;
            GprMantarKiris acik = null;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i] ?? string.Empty;
                if (line.IndexOf("HESAP SONU", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    // Bölüm başlığı her sayfada yinelenir; mantar kiriş betonarme sayfası dışındaki başlık bölümü kapatır.
                    bolum = line.IndexOf("MANTAR", StringComparison.OrdinalIgnoreCase) >= 0
                        && line.IndexOf("BETONARME", StringComparison.OrdinalIgnoreCase) >= 0
                        && Regex.IsMatch(line, @"K.R..", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
                        && line.IndexOf("STAT", StringComparison.OrdinalIgnoreCase) < 0;
                    if (!bolum) acik = null;
                    continue;
                }
                if (!bolum) continue;
                string[] h = Hucreler(line);
                if (h == null || h.Length < 6) continue;
                string ilk = h[0];
                Match am = AdRx.Match(ilk);
                if (am.Success)
                {
                    acik = new GprMantarKiris { Ad = am.Groups[1].Value.Trim(), Donati = string.Empty };
                    AdAyir(acik);
                    list.Add(acik);
                }
                if (acik == null) continue;
                if (h.Length >= 7)
                {
                    string d = h[6].Trim();
                    if (d.Length > 0 && d.IndexOf('ø') >= 0) acik.Donati = acik.Donati.Length == 0 ? d : acik.Donati + " " + d;
                }
                if (ilk.IndexOf("max M", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    acik.MUstSol = Sayi(h[1]); acik.MAciklik = Sayi(h[3]); acik.MUstSag = Sayi(h[4]);
                    acik.MomentVar = true;
                }
                if (ilk.IndexOf("fcd", StringComparison.OrdinalIgnoreCase) >= 0)
                    acik.FcdKgCm2 = Math.Max(Sayi(h[1]), Math.Max(Sayi(h[3]), Sayi(h[4])));
                Match dm = DRx.Match(ilk);
                if (dm.Success) acik.DCm = Sayi(dm.Groups[1].Value);
                Match bm = BRx.Match(ilk);
                if (bm.Success) acik.BCm = Sayi(bm.Groups[1].Value);
                // "As' (cm²)" basınç donatısı satırı değil: yalnız "As (cm²)".
                string asKismi = bm.Success ? ilk.Substring(bm.Length) : (dm.Success ? ilk.Substring(dm.Length) : ilk);
                if (asKismi.IndexOf('\'') < 0 && AsRx.IsMatch(asKismi))
                {
                    acik.AsUstSol = Sayi(h[1]);
                    acik.AsAltSol = Sayi(h[2]);
                    acik.AsAciklik = Sayi(h[3]);
                    acik.AsUstSag = Sayi(h[4]);
                    acik.AsAltSag = Sayi(h[5]);
                }
            }
            return list;
        }

        /// <summary>
        /// Şerit As değerlerini STA4CAD'in kiriş minimumu (0,8·fctd/fyd) yerine rapordaki momentten hesaplananla değiştirir
        /// (üst sol/sağ ve açıklık; küçük olan alınır, GPR değeri aşılmaz). d = D − 5,5 cm (STA4CAD kiriş paspayı).
        /// Önce doğrulama: momentin belirleyici olduğu şeritlerde hesap GPR As'ını %8 içinde vermeli; vermiyorsa ya da
        /// doğrulayacak şerit yoksa hiçbir şey değiştirilmez. B &lt; 50 cm (gerçek kenar kirişi) kayıtlarına dokunulmaz.
        /// </summary>
        /// <summary>Son MomenttenAsUygula ölçümü (null: hiç çalışmadı).</summary>
        public static GprMomentKural SonKural;

        public static bool MomenttenAsUygula(List<GprMantarKiris> list, double fykKgCm2, out string ozet)
        {
            ozet = "GPR momentten As: kayit yok";
            SonKural = new GprMomentKural();
            if (list == null || list.Count == 0) return false;
            foreach (GprMantarKiris k in list)
            {
                if (k == null || !double.IsNaN(k.StaUstSol)) continue;
                k.StaUstSol = k.AsUstSol; k.StaAciklik = k.AsAciklik; k.StaUstSag = k.AsUstSag;
            }
            var ci = CultureInfo.InvariantCulture;
            double fyd = (fykKgCm2 > 500 ? fykKgCm2 : 4200.0) / 1.15 * 10.0;
            double Hesap(GprMantarKiris k, double m, double carpan)
            {
                double fcd = (k.FcdKgCm2 > 50 ? k.FcdKgCm2 : 200.0) * 10.0;
                return FeaPlakCozucu.As(Math.Abs(m) * carpan, k.DCm / 100.0, 5.5, fcd, fyd);
            }
            var seritler = new List<GprMantarKiris>();
            foreach (GprMantarKiris k in list) if (k != null && k.BCm >= 50 && k.DCm > 5 && k.MomentVar) seritler.Add(k);
            if (seritler.Count == 0) { ozet = "GPR momentten As: moment satiri okunamadi, GPR As kullanildi"; return false; }

            // En sık görülen değer = minimum donatı; ondan belirgin büyük olanlar momentle belirlenmiştir (doğrulama kümesi).
            double Mod(Func<GprMantarKiris, IEnumerable<double>> sec)
            {
                var say = new Dictionary<double, int>();
                foreach (GprMantarKiris k in seritler) foreach (double v in sec(k)) { if (v <= 0) continue; double r = Math.Round(v, 2); say[r] = say.TryGetValue(r, out int n) ? n + 1 : 1; }
                double en = 0; int enN = 0;
                foreach (var p in say) if (p.Value > enN) { en = p.Key; enN = p.Value; }
                return en;
            }
            double modUst = Mod(k => new[] { k.AsUstSol, k.AsUstSag }), modAc = Mod(k => new[] { k.AsAciklik });
            // STA4CAD momentten As'ye geçerken düz kesit hesabından büyük değer verir (rapordan ölçülür): momentle belirlenen
            // değerlerde GPR As / hesap As oranının ortancası "pay" olarak minimumdaki değerlere de uygulanır.
            var o1 = new List<double>(); var o2 = new List<double>();
            foreach (GprMantarKiris k in seritler)
                foreach (var (m, a, mod) in new[] { (k.MUstSol, k.AsUstSol, modUst), (k.MUstSag, k.AsUstSag, modUst), (k.MAciklik, k.AsAciklik, modAc) })
                {
                    if (a < mod + 0.3 || Math.Abs(m) < 0.05) continue;
                    double c1 = Hesap(k, m, 1.0), c2 = Hesap(k, m, 100.0 / k.BCm);
                    if (c1 > 0.05 && c1 < 900) o1.Add(a / c1);
                    if (c2 > 0.05 && c2 < 900) o2.Add(a / c2);
                }
            double Yayilim(List<double> o) { if (o.Count < 5) return 99; o.Sort(); return o[(int)(o.Count * 0.9)] / o[(int)(o.Count * 0.1)]; }
            bool bOlcek = Yayilim(o2) < Yayilim(o1);
            List<double> oran = bOlcek ? o2 : o1;
            if (oran.Count < 5) { ozet = "GPR momentten As: olcum icin yeterli serit yok (momentle belirlenen < 5 deger), GPR As kullanildi"; return false; }
            double yay = Yayilim(oran), pay = oran[oran.Count / 2];
            if (yay > 1.6 || pay < 0.9 || pay > 1.6)
            {
                ozet = string.Format(ci, "GPR momentten As: olcum tutarsiz (pay {0:0.00}, yayilim {1:0.00}, {2} deger), GPR As kullanildi", pay, yay, oran.Count);
                return false;
            }
            pay = Math.Max(1.0, oran[(int)(oran.Count * 0.9)]); // güvenli taraf: ölçülen oranların %90'ını kapsayan pay
            int degisen = 0;
            foreach (GprMantarKiris k in seritler)
            {
                double c = bOlcek ? 100.0 / k.BCm : 1.0;
                // Yalnız minimumdaki değerler değişir; momentle belirlenen GPR değerleri olduğu gibi kalır.
                double Yeni(double a, double m, double mod) => Math.Abs(a - mod) > 0.02 ? a : Math.Min(a, pay * Hesap(k, m, c));
                double us = Yeni(k.AsUstSol, k.MUstSol, modUst), ug = Yeni(k.AsUstSag, k.MUstSag, modUst), ac = Yeni(k.AsAciklik, k.MAciklik, modAc);
                if (us < k.AsUstSol - 0.01 || ug < k.AsUstSag - 0.01 || ac < k.AsAciklik - 0.01) degisen++;
                k.AsUstSol = us; k.AsUstSag = ug; k.AsAciklik = ac;
            }
            SonKural = new GprMomentKural
            {
                Uygulandi = true, Pay = pay, ModUst = modUst, ModAlt = modAc, Yayilim = yay, Olcum = oran.Count,
                Serit = seritler.Count, Degisen = degisen, MetreBasina = bOlcek
            };
            ozet = string.Format(ci, "GPR momentten As: {0} seritten {1} tanesinde minimum (ust {2:0.00}, alt {3:0.00}) yerine moment degeri x pay {4:0.00} ({5} olcum, yayilim {6:0.00})",
                seritler.Count, degisen, modUst, modAc, pay, oran.Count, yay);
            return true;
        }

        /// <summary>"MB-01" → KatKisa "B", No 1, Govde "B01"; "MZ-001" → "Z", 1, "Z001".</summary>
        private static void AdAyir(GprMantarKiris k)
        {
            string s = k.Ad.Substring(1);
            k.Govde = s.Replace("-", string.Empty).Replace(" ", string.Empty);
            int tire = s.LastIndexOf('-');
            string kat, no;
            if (tire >= 0)
            {
                kat = s.Substring(0, tire);
                no = s.Substring(tire + 1);
            }
            else
            {
                int j = s.Length;
                while (j > 0 && char.IsDigit(s[j - 1])) j--;
                kat = s.Substring(0, j);
                no = s.Substring(j);
            }
            k.KatKisa = kat.Trim();
            int.TryParse(no.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out k.No);
        }

        /// <summary>Tablo satırını dikey çizgi karakterlerinden böler; tablo satırı değilse null.</summary>
        private static string[] Hucreler(string line)
        {
            if (line.Length < 3) return null;
            // GPR kutu çizgisi: cp1254'te '¡' (0xA1); bazı sürümlerde '│' veya '|'.
            char ayrac = '\0';
            foreach (char c in new[] { '¡', '│', '|', '³' })
                if (line.IndexOf(c) >= 0) { ayrac = c; break; }
            if (ayrac == '\0') return null;
            string[] p = line.Split(ayrac);
            if (p.Length < 3) return null;
            var h = new string[p.Length - 2];
            Array.Copy(p, 1, h, 0, h.Length);
            return h;
        }

        private static double Sayi(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            return double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }
    }
}
