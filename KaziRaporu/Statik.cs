using System.Globalization;
using System.Text.RegularExpressions;
using GesRaporu;

namespace KaziRaporu
{
    /// <summary>Statik proje DWG'sinden kapak bilgileri ve temel aplikasyon paftasındaki en derin kot.</summary>
    public sealed class StatikBilgi
    {
        public Dictionary<string, string> Kapak = new();
        public string Il, Ilce, YapiDenetim;
        public string TemelBasligi;
        public double? EnDerinKot, TemelUstKot;
        public bool GrobetonDahil;
        public int KotSayisi;
        public List<string> Notlar = new();

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly CultureInfo Tr = new("tr-TR");
        private static readonly Regex KotRx = new(@"^\s*(?:KOT\s*[:=]?\s*)?([+\-±]?)\s*(\d{1,2}[.,]\d{2})\s*(?:M)?\s*$", RegexOptions.IgnoreCase);

        private static double? Kot(string s)
        {
            var m = KotRx.Match(s ?? "");
            if (!m.Success) return null;
            double v = double.Parse(m.Groups[2].Value.Replace(',', '.'), Inv);
            return m.Groups[1].Value == "-" ? -v : v;
        }

        public static StatikBilgi Oku(string yol)
        {
            var sb = new StatikBilgi();
            var b = DwgBilgi.Oku(yol);
            if (b.Bloklar.Count > 0) b.BlokSec(b.Bloklar[0]);
            foreach (var (k, v) in b.Kapak) sb.Kapak[k] = v;
            sb.Il = b.Il; sb.Ilce = b.Ilce;

            // Kapakta "KONYA / SELÇUKLU / YAZIR" gibi birleşik mahalle
            if (sb.Kapak.TryGetValue("MAHALLE", out var mah) && mah.Contains('/'))
            {
                var p = mah.Split('/').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();
                sb.Kapak["MAHALLE"] = p[^1];
                if (p.Length >= 3) { sb.Il ??= p[0]; sb.Ilce ??= p[1]; }
            }
            if (sb.Kapak.TryGetValue("MAHALLE", out var m2)) sb.Kapak["MAHALLE"] = DwgBilgi.MahalleSade(m2);

            // Yapı denetim firması: etiket olmayan "… YAPI DENETİM" yazısı
            sb.YapiDenetim = b.Yazilar.Select(y => DwgBilgi.Duz(y.Metin)).FirstOrDefault(t =>
            {
                var u = t.ToUpper(Tr);
                return u.Contains("YAPI DENET") && u.Length < 60 && !u.Contains("FİRMA") && !u.Contains("YETKİL") && !u.Contains("ONAY") && !u.StartsWith("YAPI DENET");
            });

            sb.TemelKotlari(b);
            return sb;
        }

        private void TemelKotlari(DwgBilgi b)
        {
            string U(Yazi y) => DwgBilgi.Duz(y.Metin).ToUpper(Tr);
            var basliklar = b.Yazilar.Where(y => !y.Egik && Regex.IsMatch(U(y), @"^TEMEL\s+(APL[İI]KASYON|PLAN)") && U(y).Length < 60).ToList();
            var baslik = basliklar.OrderByDescending(y => U(y).Contains("APL")).ThenByDescending(y => y.H).FirstOrDefault();

            var kotlar = b.Yazilar.Where(y => !y.Egik && !(y.Katman ?? "").ToUpper(Tr).Contains("ANTET"))
                .Select(y => (Y: y, K: Kot(DwgBilgi.Duz(y.Metin)))).Where(t => t.K is >= -20 and <= 1).ToList();

            List<(Yazi Y, double? K)> bolge;
            if (baslik != null)
            {
                TemelBasligi = DwgBilgi.Duz(baslik.Metin);
                double h = Math.Max(baslik.H, 1);
                // Aynı satırdaki pafta başlıkları (aynı katman, aynı boy): bölge solundaki başlıktan bu başlığın antet sütununa kadar
                var sira = b.Yazilar.Where(y => !y.Egik && y.Katman == baslik.Katman && Math.Abs(y.H - baslik.H) < 0.3 * h && Math.Abs(y.Y - baslik.Y) < 3 * h)
                    .Select(y => y.X).OrderBy(x => x).ToList();
                double? onceki = sira.Where(x => x < baslik.X - 50 * h).Select(x => (double?)x).LastOrDefault();
                double? sonraki = sira.Where(x => x > baslik.X + 50 * h).Select(x => (double?)x).FirstOrDefault();
                double genislik = onceki != null ? baslik.X - onceki.Value : sonraki != null ? sonraki.Value - baslik.X : 800 * h;
                double x0 = (onceki ?? baslik.X - genislik) + 30 * h, x1 = baslik.X + 30 * h;
                double y0 = baslik.Y - 20 * h, y1 = baslik.Y + 2 * genislik;
                bolge = kotlar.Where(t => t.Y.X >= x0 && t.Y.X <= x1 && t.Y.Y >= y0 && t.Y.Y <= y1).ToList();
                if (bolge.Count == 0) Notlar.Add($"\"{TemelBasligi}\" paftasında kot yazısı bulunamadı; çizimin tamamı kullanıldı.");
            }
            else
            {
                Notlar.Add("Temel aplikasyon planı başlığı bulunamadı; çizimdeki tüm kotlar kullanıldı.");
                bolge = new();
            }
            if (bolge.Count == 0) bolge = kotlar.Where(t => t.K < 0).ToList();
            KotSayisi = bolge.Count;
            if (bolge.Count == 0) { Notlar.Add("Kazı derinliği için kot bulunamadı; elle girin."); return; }

            // Temel kot etiketi: sık dizili kot yığını (üst / … / alt / grobeton, satır aralığı ≤ 6h).
            // Asansör çukuru vb. 1:25 kesitlerdeki kotlar seyrek dizilidir (≈ 18h) ve temel alt kotu sayılmaz.
            var yiginlar = Yiginlar(bolge);
            if (Environment.GetEnvironmentVariable("KAZI_DEBUG") == "1")
                foreach (var s in yiginlar)
                    Notlar.Add("DBG yığın: " + string.Join(" ; ", s.Select(t => $"{t.K:0.00}@({t.Y.X:0},{t.Y.Y:0},h{t.Y.H:0.#},{t.Y.Katman})")));
            static bool GbVar(List<(Yazi Y, double? K)> s)
            {
                double alt = s.Min(t => t.K.Value);
                return s.Any(t => t.K.Value - alt is >= 0.049 and <= 0.151);
            }
            var adaylar = yiginlar.Where(s => s.Select(t => t.K.Value).Distinct().Count() >= 2).ToList();
            // 1) Grobeton kotu içeren temel kesiti etiketi (üst / alt / grobeton altı)
            // 2) yoksa çukur etiketleri (üst kotu başka etiketin alt kotundan aşağıda: asansör kuyusu vb.) hariç en derin etiket
            var gbli = adaylar.Where(GbVar).ToList();
            var cukursuz = adaylar.Where(s => !adaylar.Any(o => o != s && s.Max(t => t.K.Value) < o.Min(t => t.K.Value) - 0.005)).ToList();
            var temel = (gbli.Count > 0 ? gbli : cukursuz.Count > 0 ? cukursuz : adaylar).OrderBy(s => s.Min(t => t.K.Value)).FirstOrDefault();
            List<(Yazi Y, double? K)> secilen;
            if (temel != null) secilen = temel;
            else
            {
                Notlar.Add("Temel kot etiketi (üst/alt kot yığını) bulunamadı; paftadaki en alt kot alındı, kontrol edin.");
                var e = bolge.OrderBy(t => t.K).First();
                secilen = new() { e };
            }
            var enAlt = secilen.OrderBy(t => t.K).First();
            EnDerinKot = enAlt.K;
            var digerleri = secilen.Where(t => t.K > enAlt.K).Select(t => t.K.Value).OrderBy(v => v).ToList();
            // En alt kotun 5–15 cm üstünde kot varsa en alt kot grobeton altıdır
            GrobetonDahil = digerleri.Any(v => v - enAlt.K.Value is >= 0.049 and <= 0.151);
            if (digerleri.Count > 0) TemelUstKot = digerleri.Max();
            TemelAltKot = GrobetonDahil ? digerleri.First(v => v - enAlt.K.Value is >= 0.049 and <= 0.151) : enAlt.K;

            var derin = bolge.Where(t => t.K < enAlt.K - 0.005).Select(t => t.K.Value).Distinct().OrderBy(v => v).ToList();
            if (derin.Count > 0)
                Notlar.Add($"Paftadaki daha derin kotlar ({string.Join(", ", derin.Select(v => v.ToString("0.00", Inv)))}) kesit/asansör çukuru kotu sayılıp hariç tutuldu.");
        }

        public double? TemelAltKot;

        /// <summary>Aynı düşey dizideki (|dx| ≤ 5h) ardışık aralığı ≤ 6h olan kot grupları.</summary>
        private static List<List<(Yazi Y, double? K)>> Yiginlar(List<(Yazi Y, double? K)> kotlar)
        {
            var kalan = kotlar.OrderByDescending(t => t.Y.Y).ToList();
            var sonuc = new List<List<(Yazi Y, double? K)>>();
            var kullanildi = new HashSet<int>();
            for (int i = 0; i < kalan.Count; i++)
            {
                if (kullanildi.Contains(i)) continue;
                var g = new List<(Yazi Y, double? K)> { kalan[i] }; kullanildi.Add(i);
                var son = kalan[i];
                for (int j = i + 1; j < kalan.Count; j++)
                {
                    if (kullanildi.Contains(j)) continue;
                    double h = Math.Max(Math.Max(son.Y.H, kalan[j].Y.H), 1);
                    double dy = son.Y.Y - kalan[j].Y.Y;
                    if (dy > 6 * h) break;
                    if (Math.Abs(kalan[j].Y.X - kalan[i].Y.X) <= 5 * h) { g.Add(kalan[j]); kullanildi.Add(j); son = kalan[j]; }
                }
                sonuc.Add(g);
            }
            return sonuc;
        }
    }
}
