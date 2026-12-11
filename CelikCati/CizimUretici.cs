using System.Globalization;
using GesRaporu;

namespace CelikCati
{
    /// <summary>Çelik çatı uygulama paftası (birim cm, 1:50 / detaylar 1:10): çatı planı, dikme planı, kesitler, perspektif, detaylar, tablolar.</summary>
    public sealed class Pafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        public List<(string Poz, string Tanim, int Adet, double Boy, double Kg)> Metraj { get; } = new();
        /// <summary>Boya metrajı: poz, tanım, toplam boy (m; levhada 0), dış çevre / iç çevre (m²/m), dış yüzey ve iç + dış yüzey (m²).</summary>
        public List<(string Poz, string Tanim, double Boy, double DisC, double IcC, double Dis, double IcDis)> Boya { get; } = new();
        /// <summary>Sac oluk / parapet metrajı (çelik toplamına katılmaz): poz, tanım, miktar, birim, ağırlık (kg; yoksa 0).</summary>
        public List<(string Poz, string Tanim, double Miktar, string Birim, double Kg)> Oluk { get; } = new();
    }

    public static class CizimUretici
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        private static string Cm(double m) => (m * 100).ToString("0.#", Tr);
        private static string N(double x, int d = 2) => x.ToString("0." + new string('#', d), Tr);
        private static string KotYazi(double k) => (k >= 0 ? "+" : "") + k.ToString("0.00", CultureInfo.InvariantCulture);
        private const double Yh = 12;      // etiket yazı yüksekliği (cm) — Plan ID eleman isimleriyle aynı
        private const double Oh = 12;      // ölçü yazısı
        private const double AksR = 0.20;  // aks balonu yarıçapı (m) — Plan çizimleriyle aynı (20 cm, yazı 20)
        private const double AksUz = 2.00; // aks çizgisinin çatı sınırından taşması (m) — Plan ID ile aynı (200 cm)

        /// <summary>Çatı altı döşemenin çatı sınırından dışarı en büyük taşması (m).</summary>
        private static double DosemeTasma(CatiHesap h)
        {
            var nk = (h.G.Dosemeler ?? new()).Concat(h.G.Parapetler ?? new()).Concat(h.G.Oluklar ?? new()).SelectMany(c => c).Where(p => p?.Length >= 2).ToList();
            if (nk.Count == 0) return 0;
            var geo = h.Geo;
            return Math.Max(0, new[] { geo.X0 - nk.Min(p => p[0]), nk.Max(p => p[0]) - geo.X1, geo.Y0 - nk.Min(p => p[1]), nk.Max(p => p[1]) - geo.Y1 }.Max());
        }

        /// <summary>Aks çizgisinin çatı sınırından taşması: döşeme dışarı taşıyorsa ölçüler döşemenin en az 90 cm dışında kalır.</summary>
        private static double AksUzunlugu(CatiHesap h) => Math.Max(AksUz, Math.Ceiling((DosemeTasma(h) + 0.90) * 10) / 10);

        /// <summary>Çatı altı betonarme döşeme sınırı (DOSEME SINIRI katmanı) ve adı (döşeme çatıdan en az 35 cm taşan üst kenarda).</summary>
        private static void DosemeCiz(Cizim c, CatiHesap h)
        {
            var yollar = (h.G.Dosemeler ?? new()).Where(y => y != null && y.Count >= 2).ToList();
            if (yollar.Count == 0) return;
            foreach (var y in yollar)
                for (int i = 0; i + 1 < y.Count; i++) c.Cizgi(Katmanlar.Beton, y[i][0], y[i][1], y[i + 1][0], y[i + 1][1]);
            var geo = h.Geo;
            var ust = yollar.SelectMany(y => y.Zip(y.Skip(1))).Where(q => Math.Abs(q.First[1] - q.Second[1]) < 1e-6)
                            .OrderByDescending(q => q.First[1]).ThenByDescending(q => Math.Abs(q.First[0] - q.Second[0])).FirstOrDefault();
            if (ust.First != null && ust.First[1] - geo.Y1 >= 0.35)
                c.Yazi(Katmanlar.Yazi, (ust.First[0] + ust.Second[0]) / 2, ust.First[1] - 0.22, 10,
                       $"ÇATI ALTI BETONARME DÖŞEME (üst kotu +{h.G.BinaYuksekligi.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("tr-TR"))})", 0, 1);
        }
        // ------------------------------------------------------------------ parapet ve sac oluk
        private static List<List<(double X, double Y)>> Yollar(List<List<double[]>> l) =>
            (l ?? new()).Select(c => (c ?? new()).Where(p => p?.Length >= 2).Select(p => (p[0], p[1])).ToList()).Where(c => c.Count >= 3).ToList();

        private static double Cevre(List<(double X, double Y)> c) => c.Select((p, i) => { var q = c[(i + 1) % c.Count]; return Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y)); }).Sum();

        /// <summary>Kapalı çizgi takımının hat (xBoyunca: y = sabit, değilse x = sabit) üzerindeki şeritleri: tek sayıda çizginin içinde kalan aralıklar.</summary>
        private static List<(double A, double B)> Serit(List<List<(double X, double Y)>> yol, bool xBoyunca, double sabit)
        {
            var t = new List<double>();
            foreach (var p in yol)
                for (int i = 0; i < p.Count; i++)
                {
                    var a = p[i]; var b = p[(i + 1) % p.Count];
                    double ua = xBoyunca ? a.Y : a.X, ub = xBoyunca ? b.Y : b.X;
                    if (Math.Abs(ua - ub) < 1e-12 || (ua - sabit) * (ub - sabit) > 0) continue;
                    double s = (sabit - ua) / (ub - ua);
                    t.Add(xBoyunca ? a.X + s * (b.X - a.X) : a.Y + s * (b.Y - a.Y));
                }
            t = t.OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 1e-6) l.Add(v); return l; });
            var r = new List<(double, double)>();
            for (int i = 0; i + 1 < t.Count; i++)
            {
                double m = (t[i] + t[i + 1]) / 2, x = xBoyunca ? m : sabit, y = xBoyunca ? sabit : m;
                if (yol.Count(p => KatmanliCati.IcindeMi(p, x, y)) % 2 == 1) r.Add((t[i], t[i + 1]));
            }
            return r;
        }

        /// <summary>Oluk / parapet ölçüleri (m): planın ortasından geçen düşey ve yatay hatlarda en dar şerit; boy = çizgi çevreleri toplamının yarısı (şerit ekseni).</summary>
        private static (double Gen, double Boy) SeritOlcu(List<List<(double X, double Y)>> yol)
        {
            if (yol.Count == 0) return (0, 0);
            var hep = yol.SelectMany(c => c).ToList();
            double xm = (hep.Min(p => p.X) + hep.Max(p => p.X)) / 2, ym = (hep.Min(p => p.Y) + hep.Max(p => p.Y)) / 2;
            var g = Serit(yol, false, xm).Concat(Serit(yol, true, ym)).Select(q => q.B - q.A).Where(v => v > 0.01).ToList();
            return (g.Count > 0 ? g.Min() : 0, yol.Sum(Cevre) / (yol.Count >= 2 ? 2 : 1));
        }

        private const double OlukBosluk = 20;   // mm, oluk yan yüzü ile mertek ucu arası (değmez)
        private const double OlukParapetPay = 100;   // mm, parapet yüzünde oluğun aşık üstünden yukarı çıkması
        private const double OlukSap = 80;           // mm, oluk altında düzeltme şapı (döşeme üstü – oluk tabanı)
        /// <summary>Oluk flanşının mertek ucundan çatı içine yatay boyu (mm): ilk aşığın arkasına 40 mm geçer.</summary>
        private static double OlukFlans(Geometri geo) => geo.AsikKenarPayi * 1000 + geo.AsikP.B / 2 + 40;

        /// <summary>
        /// Sac oluk profili (mm; x = 0 sol mertek ucu, x &gt; 0 oluk, z = 0 döşeme üstü): flanş ilk aşık üstünde, yan yüz mertek ucunun 20 mm önünde,
        /// taban döşeme üstünde; karşı yan parapet (iç yüzden çıkıp üstüne dönülür, dışta 50 mm damlalık) ya da ikinci çatının aynısı.
        /// Sac kalınlığı girilmemişse açınıma göre seçilir.
        /// </summary>
        private static (List<(double X, double Z)> Yol, double B, double W, double Hp, bool Par, double Acinim, double T, double L, double Lp) OlukProfili(CatiHesap h)
        {
            var g = h.G; var geo = h.Geo;
            var par = Yollar(g.Parapetler);
            var (obM, olM) = SeritOlcu(Yollar(g.Oluklar)); var (pwM, plM) = SeritOlcu(par);
            double b = Math.Round(obM * 1000), w = Math.Round(pwM * 1000);
            bool parapet = par.Count > 0;
            double hp = ParapetYuksekligi(h) * 1000;
            if (parapet && hp <= 0) hp = geo.Z0 * 1000 + geo.AsikUstuPay * 1000 + 100;
            double ZA(double dd) => geo.Z0 * 1000 + geo.AsikUstuPay * 1000 + geo.Tan * dd;   // aşık üstü hattı, mertek ucundan çatı içine dd
            double xf = OlukFlans(geo);
            var yol = new List<(double X, double Z)> { (-xf, ZA(xf)), (OlukBosluk, ZA(-OlukBosluk)), (OlukBosluk, OlukSap) };
            // parapet tarafı: oluk parapet iç yüzünde aşık üstü kotunun 100 mm üstüne kadar çıkar (parapet sarılmaz; dübel + mastik)
            if (parapet) { yol.Add((b - 5, OlukSap)); yol.Add((b - 5, ZA(0) + OlukParapetPay)); }
            else { yol.Add((b - OlukBosluk, OlukSap)); yol.Add((b - OlukBosluk, ZA(-OlukBosluk))); yol.Add((b + xf, ZA(xf))); }
            double ac = 2 * 15;   // iki uçta 15 mm kıvrık kenar
            for (int i = 0; i + 1 < yol.Count; i++) ac += Math.Sqrt(Math.Pow(yol[i + 1].X - yol[i].X, 2) + Math.Pow(yol[i + 1].Z - yol[i].Z, 2));
            ac = Math.Ceiling(ac / 10) * 10;
            double t = g.OlukSacKalinligi > 0 ? g.OlukSacKalinligi : OlukSaci(ac);
            return (yol, b, w, hp, parapet, ac, t, olM, plM);
        }

        /// <summary>Piyasa galvaniz levha ölçüleri (mm): genişlik × boy.</summary>
        private static readonly (double W, double L)[] Levhalar = { (1000, 2000), (1250, 2500), (1500, 3000) };

        /// <summary>
        /// Oluk şeridi için levha: açınım levha genişliğinden şeritle kesilir (abkant). Şerit başına firesi en az olan genişlik seçilir;
        /// eşitlikte dar levha. Parça boyu levha boyu, bindirme 50 mm.
        /// </summary>
        public static (double W, double Boy, int Serit, double Fire) LevhaSec(double acinim)
        {
            var uy = Levhalar.Where(l => l.W >= acinim).Select(l => { int n = (int)Math.Floor(l.W / acinim); return (l.W, l.L, n, F: l.W / n - acinim); })
                             .OrderBy(q => q.F).ThenBy(q => q.W).FirstOrDefault();
            if (uy.n == 0) return (0, 0, 0, 0);    // en geniş levhadan büyük: ek gerekir
            return (uy.W, uy.L, uy.n, uy.W - uy.n * acinim);
        }

        /// <summary>Galvaniz oluk sacı (mm) açınıma göre: ≤ 500 → 0,50; ≤ 800 → 0,60; ≤ 1200 → 0,70; üstü 0,80 (0,30–0,40 mm yalnız küçük dönüş/damlalık parçalarına uygundur).</summary>
        public static double OlukSaci(double acinimMm) => acinimMm <= 500 ? 0.50 : acinimMm <= 800 ? 0.60 : acinimMm <= 1200 ? 0.70 : 0.80;

        private static double ParapetYuksekligi(CatiHesap h) => h.G.ParapetKotu > h.G.BinaYuksekligi + 0.05 ? h.G.ParapetKotu - h.G.BinaYuksekligi : 0;

        /// <summary>
        /// Bir noktadaki parapet üst kotu (mutlak m): noktayı içeren parapet çizgisinin içine yazılmış kot; değilse yazı yeri en yakın olan;
        /// hiç yazılmamışsa genel parapet kotu. Parapet parça parça farklı yükseklikte olabilir.
        /// </summary>
        private static double ParapetKotuNokta(CatiHesap h, double x, double y)
        {
            var g = h.G; var pl = g.Parapetler ?? new(); var kl = g.ParapetKotlari ?? new();
            double en = double.MaxValue, kot = g.ParapetKotu;
            for (int i = 0; i < pl.Count && i < kl.Count; i++)
            {
                if (kl[i] == null || kl[i].Length < 3 || kl[i][0] <= 0) continue;
                var pc = (pl[i] ?? new()).Where(p => p?.Length >= 2).Select(p => (p[0], p[1])).ToList();
                double dd = pc.Count >= 3 && KatmanliCati.IcindeMi(pc, x, y) ? 0 : Math.Sqrt(Math.Pow(kl[i][1] - x, 2) + Math.Pow(kl[i][2] - y, 2));
                if (dd < en) { en = dd; kot = kl[i][0]; }
            }
            return kot;
        }

        /// <summary>Noktadaki parapet yüksekliği (döşeme üstünden, m); kot yoksa 0.</summary>
        private static double ParapetYuksekligi(CatiHesap h, double x, double y) { double k = ParapetKotuNokta(h, x, y); return k > h.G.BinaYuksekligi + 0.05 ? k - h.G.BinaYuksekligi : 0; }

        /// <summary>Çizime yazılmış farklı parapet kotları (küçükten büyüğe); parça kotu yoksa genel kot.</summary>
        private static List<double> ParapetKotlariHepsi(CatiHesap h)
        {
            var l = (h.G.ParapetKotlari ?? new()).Where(k => k?.Length >= 1 && k[0] > 0).Select(k => Math.Round(k[0], 2)).Distinct().OrderBy(v => v).ToList();
            if (l.Count == 0 && h.G.ParapetKotu > 0) l.Add(h.G.ParapetKotu);
            return l;
        }

        private static string ParapetKotMetni(CatiHesap h) { var l = ParapetKotlariHepsi(h); return l.Count == 0 ? "—" : string.Join(" / ", l.Select(KotYazi)); }

        /// <summary>Planda parapet (iç ve dış yüz), sac oluk şeridi ve yağmur iniş boruları; etiketler üst kenarda.</summary>
        private static void ParapetOlukCiz(Cizim c, CatiHesap h, bool etiket)
        {
            var g = h.G; var par = Yollar(g.Parapetler); var olk = Yollar(g.Oluklar);
            foreach (var p in par) c.Coklu(Katmanlar.Parapet, true, p.ToArray());
            foreach (var p in olk) c.Coklu(Katmanlar.Oluk, true, p.ToArray());
            foreach (var p in g.Inisler ?? new())
                if (p?.Length >= 2) { c.Daire(Katmanlar.Oluk, p[0], p[1], 0.05); c.Cizgi(Katmanlar.Oluk, p[0] - 0.035, p[1] - 0.035, p[0] + 0.035, p[1] + 0.035); c.Cizgi(Katmanlar.Oluk, p[0] - 0.035, p[1] + 0.035, p[0] + 0.035, p[1] - 0.035); }
            if (!etiket) return;
            var hep = par.Concat(olk).SelectMany(q => q).ToList();
            if (hep.Count == 0) return;
            double x0 = hep.Min(p => p.X), x1 = hep.Max(p => p.X), yUst = hep.Max(p => p.Y);
            void Isaret(List<List<(double X, double Y)>> yol, double oran, string metin)
            {
                if (yol.Count == 0) return;
                double x = x0 + (x1 - x0) * oran;
                var s = Serit(yol, false, x).OrderByDescending(q => q.B).FirstOrDefault();
                if (s.B - s.A < 0.01) return;
                c.Etiket(x, (s.A + s.B) / 2, x + 0.45, yUst + 0.45, metin, 12);
            }
            var (ob, ol) = SeritOlcu(olk); var (pw, pl) = SeritOlcu(par);
            var op = OlukProfili(h);
            Isaret(olk, 0.22, $"GALVANİZ SAC OLUK b={Cm(ob)} cm, t={N(op.T, 2)} mm, açınım {op.Acinim:0} mm, L≈{N(ol, 1)} m (detay: PARAPET – SAC OLUK)");
            double hp = ParapetYuksekligi(h);
            Isaret(par, 0.66, $"PARAPET d={Cm(pw)} cm" + (hp > 0 ? $", üst kotu {ParapetKotMetni(h)}" : ""));
            // her parapet parçasının kendi kotu, çizimde yazıldığı yerde (şeride paralel)
            var plc = g.Parapetler ?? new(); var kl = g.ParapetKotlari ?? new();
            if (ParapetKotlariHepsi(h).Count > 1)
                for (int i = 0; i < plc.Count && i < kl.Count; i++)
                {
                    if (kl[i] == null || kl[i].Length < 3 || kl[i][0] <= 0) continue;
                    var pc = plc[i].Where(q => q?.Length >= 2).ToList(); if (pc.Count < 3) continue;
                    double gx = pc.Max(q => q[0]) - pc.Min(q => q[0]), gy = pc.Max(q => q[1]) - pc.Min(q => q[1]);
                    c.Yazi(Katmanlar.Kot, kl[i][1], kl[i][2], 8, KotYazi(kl[i][0]), gy > gx ? 90 : 0, 1, true);
                }
            var ilk = (g.Inisler ?? new()).Where(p => p?.Length >= 2).OrderByDescending(p => p[1]).ThenBy(p => p[0]).FirstOrDefault();
            if (ilk != null) c.Etiket(ilk[0], ilk[1], ilk[0] - 0.45, ilk[1] - 0.55, $"YAĞMUR İNİŞİ Ø100 ({g.Inisler.Count} adet)", 12);
        }

        public const double SutunGen = 575; // sağ sütun (tablolar + antet) genişliği — örnek paftadaki antet
        /// <summary>Standart pafta (SheetViewOut) başlangıç yüksekliği, cm — Plan ID kalıp/temel antetleriyle aynı.</summary>
        public const double PaftaYukseklik = 4500;

        /// <param name="gizliCizgi">Perspektifte arkada kalan çizgileri kaldır (yavaş; önizlemede gerekmedikçe kapalı).</param>
        public static Pafta Uret(CatiHesap h, MimariCati mim, bool gizliCizgi = true)
        {
            var p = new Pafta();
            MetrajHazirla(h, p);
            var geo = h.Geo;
            double ya = geo.GY.OrderBy(v => Math.Abs(v - geo.Yuzey.Tepe.Y)).First(), xb = geo.GX.OrderBy(v => Math.Abs(v - geo.Yuzey.Tepe.X)).First();
            // çaprazlı her hattan ayrıca kesit (A-A / B-B ile çakışmayanlar): C-C, D-D, …
            var ekKesit = new List<(bool XB, double C, string Harf)>();
            foreach (var hat in (h.G.CaprazHatlari ?? new()).Where(q => geo.Caprazlar.Any(c => c.XBoyunca == q.XBoyunca && Math.Abs(c.C - q.C) < 0.03)))
            {
                if ((hat.XBoyunca && Math.Abs(hat.C - ya) < 0.03) || (!hat.XBoyunca && Math.Abs(hat.C - xb) < 0.03)) continue;
                if (ekKesit.Any(e => e.XB == hat.XBoyunca && Math.Abs(e.C - hat.C) < 0.03)) continue;
                ekKesit.Add((hat.XBoyunca, hat.C, ((char)('C' + ekKesit.Count)).ToString()));
            }
            var plani = CatiPlani(h, mim, ya, xb, ekKesit);
            var ankraj = DikmePlani(h);
            var kesitA = Kesit(h, true, ya, "A-A");
            var kesitB = Kesit(h, false, xb, "B-B");
            var persp = Perspektif(h, gizliCizgi);
            var detay = Detaylar(h);
            p.Gorunusler["plan"] = plani; p.Gorunusler["ankraj"] = ankraj; p.Gorunusler["kesitA"] = kesitA;
            p.Gorunusler["kesitB"] = kesitB; p.Gorunusler["perspektif"] = persp; p.Gorunusler["detay"] = detay;

            // Pafta: Plan ID / kalıp paftalarıyla aynı standart — SheetViewOut yüksekliği 4500 cm (1:50), SheetView 50 cm içeride (4400).
            // Görünüşler 4400 yüksekliğe sığacak şekilde yukarıdan aşağı sütunlara dizilir, pafta sağa doğru uzar;
            // tek görünüş veya tablolar sığmazsa pafta 500 cm adımlarla büyür (Plan ID ile aynı kural).
            const double ara = 160, kenar = 50, antetH = 300;
            // sağ sütun: kullanıcının çelik antet şablonu (tablolar + antet); çeliğe özgü notlar ve metraj çizim alanında
            var tablo = Tablolar(h, p);
            p.Gorunusler["notlar"] = tablo;
            var ekler = ekKesit.Select(e => Kesit(h, e.XB, e.C, e.Harf + "-" + e.Harf)).ToList();
            var gorunus = new[] { plani, ankraj, kesitA, kesitB }.Concat(ekler).Concat(new[] { persp, detay, tablo }).ToArray();
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(null, h.G.YapiSahibi, h.G.Blok, "CELIK CATI"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(null, h.G.YapiSahibi),
                ["CELIK PLANLAR"] = "ÇELİK ÇATI PLANI VE DETAYLARI",
                ["1:50"] = "1:50 - 1:10",
                ["S235"] = h.Celik.Ad,
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            // Kompakt yerleşim: planlar (çatı planı | dikme planı | perspektif) pafta altında, antetle aynı hizada; kesitler ve detaylar
            // planların üstündeki ve yanlarındaki boşluğa "gökyüzü çizgisi" (skyline) yöntemiyle en alçak / en soldaki yere dizilir.
            // Pafta genişliği, hepsinin 4400 (gerekirse 500 adımla büyüyen) yüksekliğe sığdığı en küçük değerdir.
            static (double X0, double Y0, double X1, double Y1) Sn(Cizim c) => c.Sinir();
            double H(Cizim c) { var b = Sn(c); return b.Y1 - b.Y0; }
            double Wd(Cizim c) { var b = Sn(c); return b.X1 - b.X0; }
            var alt = new[] { plani, ankraj, persp };
            var ustler = new List<Cizim> { detay, kesitA, kesitB }.Concat(ekler).ToList();   // önce geniş detay şeridi, sonra kesitler sırayla
            // çatı planı ile dikme/ankraj planı aynı eksen takımında çizilir: akslar aynı yatay hizada olsun diye ikisi de aynı orijine oturur
            double minY0 = Math.Min(Sn(plani).Y0, Sn(ankraj).Y0);
            double Oy(Cizim c) => c == plani || c == ankraj ? Sn(c).Y0 - minY0 : 0;
            double h1 = alt.Max(c => Oy(c) + H(c));
            // sağ sütun: altta antet (300) + şablonun kaynak sembolleri (≤ 611), üstünde programın bilgi tablosu
            double sagSutunH = CelikAntet.UstSinir + 15 + H(tablo);
            double svH = PaftaYukseklik - 2 * kenar;
            while (h1 > svH - 2 * kenar + 1e-6 || ustler.Max(H) > svH - 2 * kenar || sagSutunH > svH - 2 * kenar) svH += 500;
            const double hucre = 5;
            List<(Cizim C, double X, double Y)> Diz(double W, double icY)
            {
                int n = (int)Math.Ceiling(W / hucre) + 1;
                var sky = new double[n];
                var yer = new List<(Cizim C, double X, double Y)>();
                double x = 0;
                foreach (var c in alt)
                {
                    yer.Add((c, x, Oy(c)));
                    for (int i = (int)Math.Floor(x / hucre); i < Math.Min(n, (int)Math.Ceiling((x + Wd(c) + ara) / hucre)); i++) sky[i] = Math.Max(sky[i], Oy(c) + H(c) + ara);
                    x += Wd(c) + ara;
                }
                foreach (var c in ustler)
                {
                    double w = Wd(c), hh = H(c);
                    int k = (int)Math.Ceiling(w / hucre);
                    double enY = double.MaxValue; int enI = -1;
                    for (int i = 0; i + k <= n; i++)
                    {
                        if (i > 0 && sky[i] == sky[i - 1] && (i + k >= n || sky[i + k - 1] == sky[i + k])) continue;   // aday: basamak başı ya da sağ ucu basamak sonu
                        double y = 0; for (int j = i; j < i + k; j++) y = Math.Max(y, sky[j]);
                        if (y + hh <= icY + 1e-6 && y < enY - 1e-6) { enY = y; enI = i; }
                    }
                    if (enI < 0) return null;
                    yer.Add((c, enI * hucre, enY));
                    for (int j = enI; j < Math.Min(n, enI + k + (int)Math.Ceiling(ara / hucre)); j++) sky[j] = Math.Max(sky[j], enY + hh + ara);
                }
                return yer;
            }
            List<(Cizim C, double X, double Y)> dizi = null;
            double icH = 0;
            for (int deneme = 0; dizi == null && deneme < 10; deneme++)
            {
                icH = svH - 2 * kenar;
                double W0 = Math.Max(alt.Sum(Wd) + 2 * ara, ustler.Max(Wd)), Wmax = alt.Sum(Wd) + ustler.Sum(Wd) + 10 * ara;
                for (double W = W0; W <= Wmax && dizi == null; W += 50) dizi = Diz(W, icH);
                if (dizi == null) svH += 500;
            }
            var konum = new List<(Cizim C, double Dx, double Dy)>();
            foreach (var (c, x, y) in dizi) { var b = Sn(c); konum.Add((c, x - b.X0, -icH + y - b.Y0)); }
            foreach (var (c, dx, dy) in konum) p.Tum.Ekle(c, dx, dy);
            // örnek paftadaki gibi: solda çizim alanı (SheetView), sağda 575 genişlikte sütun — üstte tablolar, altta antet
            var cb = p.Tum.Sinir();
            double ax0 = cb.X0 - kenar, ax1 = cb.X1 + kenar, ay1 = 0 + kenar;
            double ay0 = ay1 - svH;
            double sx0 = ax1 + 25, sx1 = sx0 + SutunGen;
            p.Tum.Ekle(antet, sx0, ay0);
            { var bt = Sn(tablo); p.Tum.Ekle(tablo, sx0 - bt.X0, ay0 + CelikAntet.UstSinir + 15 - bt.Y0); }
            // antetin üst kutusu (225–300): mimari kapaktan okunan yapı sahibi, yer, pafta / ada / parsel
            {
                var gg = h.G;
                string yer = string.Join("  ", new[]
                {
                    string.IsNullOrWhiteSpace(gg.Il) ? null : string.IsNullOrWhiteSpace(gg.Ilce) ? gg.Il : $"{gg.Il} / {gg.Ilce}",
                    string.IsNullOrWhiteSpace(gg.Mahalle) ? null : gg.Mahalle + " MAH.",
                    string.IsNullOrWhiteSpace(gg.Pafta) ? null : gg.Pafta + " PAFTA",
                    string.IsNullOrWhiteSpace(gg.Ada) ? null : $"{gg.Ada} ADA" + (string.IsNullOrWhiteSpace(gg.Parsel) ? "" : $" {gg.Parsel} PARSEL"),
                    string.IsNullOrWhiteSpace(gg.Blok) ? null : DwgBilgi.Etiketle(gg.Blok),
                }.Where(x => !string.IsNullOrWhiteSpace(x)));
                if (!string.IsNullOrWhiteSpace(gg.YapiSahibi) || yer.Length > 0)
                {
                    p.Tum.Yazi(Katmanlar.Antet35, sx0 + 10, ay0 + 282, 9, "Yapı sahibi");
                    p.Tum.Yazi(Katmanlar.AntetBaslik, sx0 + 10, ay0 + 258, 12.5, Kisalt(string.IsNullOrWhiteSpace(gg.YapiSahibi) ? "-" : gg.YapiSahibi.ToUpper(Tr), 62));
                    if (yer.Length > 0) p.Tum.Yazi(Katmanlar.Antet10, sx0 + 10, ay0 + 236, 9, Kisalt(yer.ToUpper(Tr), 90));
                }
            }
            p.Tum.Ogeler.Add(new OSablon(Katmanlar.PaftaAlan, sx0, ay0, sablonDegis));
            // şablonda boş bırakılan tarih ve sayfa hücreleri
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 365.6, ay0 + 75, 10, DateTime.Today.ToString("dd.MM.yyyy"), 0, 1, true);
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 431.2, ay0 + 17.5, 10, "1 / 1", 0, 1, true);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, sx0, ay0, sx1, ay0 + antetH);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, ax0, ay0, ax1, ay1);
            p.Tum.Dikdortgen(Katmanlar.PaftaIc, ax0 - 25, ay0 - 25, sx1 + 25, ay1 + 25);
            p.Tum.Dikdortgen(Katmanlar.Pafta, ax0 - 50, ay0 - 50, sx1 + 50, ay1 + 50);
            var ilk = new Cizim(); ilk.Ekle(p.Tum, 0, 0); p.Gorunusler["pafta1"] = ilk;
            return p;
        }

        // ------------------------------------------------------------------ metraj
        private static void MetrajHazirla(CatiHesap h, Pafta p)
        {
            var geo = h.Geo; var g = h.G;
            void Satir(string poz, string ad, IEnumerable<Cubuk> l, Profil pr)
            {
                var liste = l.ToList();
                if (liste.Count > 0) p.Metraj.Add((poz, $"{ad} {pr.Ad}", liste.Count, liste.Sum(c => c.Boy) / liste.Count, pr.G));
            }
            Satir("A1", "Aşık", geo.Asiklar, geo.AsikP);
            Satir("B1", "Mertek", geo.Mertekler.Where(m => m.Tur == CubukTuru.Mertek), geo.MertekP);
            Satir("K1", "Kırım (eğik mahya) merteği", geo.Mertekler.Where(m => m.Tur == CubukTuru.Kirim), geo.MertekP);
            Satir("D1", "Dere merteği", geo.Mertekler.Where(m => m.Tur == CubukTuru.Dere), geo.MertekP);
            Satir("M1", "Mahya kirişi", geo.Mertekler.Where(m => m.Tur == CubukTuru.Mahya), geo.MertekP);
            if (geo.Cerceveler.Count > 0)
            {
                var ca = geo.Cerceveler.Where(q => q.Tur == CubukTuru.Asik).ToList(); var cm = geo.Cerceveler.Where(q => q.Tur == CubukTuru.Mertek).ToList();
                if (ca.Count > 0) p.Metraj.Add(("BÇ", $"Baca / delik çerçevesi {geo.AsikP.Ad}", ca.Count, ca.Average(q => q.Boy), geo.AsikP.G));
                if (cm.Count > 0) p.Metraj.Add(("BY", $"Hacim yan çerçevesi {geo.MertekP.Ad}", cm.Count, cm.Average(q => q.Boy), geo.MertekP.G));
            }
            if (geo.Caprazlar.Count > 0) p.Metraj.Add(("Ç1", $"Çapraz {geo.CaprazP.Ad}" + (g.CaprazTekli ? " (tekli)" : " (X)"), geo.CaprazAdet, geo.CaprazToplamM / geo.CaprazAdet, geo.CaprazP.G));
            p.Metraj.Add(("S", $"Dikme {geo.KolonP.Ad} ({geo.KolonTipleri.Count} farklı boy)", geo.Dikmeler.Count, geo.KolonToplamM / geo.Dikmeler.Count, geo.KolonP.G));
            p.Metraj.Add(("P1", $"Taban levhası #{g.TabanLevhaB:0}x{g.TabanLevhaT:0}-{g.TabanLevhaB:0}", geo.LevhaAdedi, 0, g.TabanLevhaB * g.TabanLevhaB * g.TabanLevhaT * 7850e-9));
            p.Metraj.Add(("P2", $"Başlık levhası #{geo.BaslikLevhaB:0}x{Geometri.BaslikLevhaT:0}-{geo.BaslikLevhaB:0}", geo.Dikmeler.Count, 0, geo.BaslikLevhaB * geo.BaslikLevhaB * Geometri.BaslikLevhaT * 7850e-9));
            // boya metrajı: kutu profillerde dış ve iç yüzey (köşe yarıçaplı çevre × toplam boy); levhalarda iki yüz + kenarlar (iç yüzey yok)
            foreach (var (poz, tanim, adet, boy, kg) in p.Metraj)
            {
                if (boy <= 0) continue;
                var pr = new[] { geo.AsikP, geo.MertekP, geo.KolonP, geo.CaprazP }.FirstOrDefault(q => tanim.EndsWith(q.Ad) || tanim.Contains(q.Ad + " "));
                if (pr == null) continue;
                double L = adet * boy;
                p.Boya.Add((poz, tanim, L, pr.DisCevre, pr.IcCevre, L * pr.DisCevre, L * (pr.DisCevre + pr.IcCevre)));
            }
            {
                double Lv(double b, double t) => (2 * b * b + 4 * b * t) / 1e6;
                double a1 = geo.LevhaAdedi * Lv(g.TabanLevhaB, g.TabanLevhaT), a2 = geo.Dikmeler.Count * Lv(geo.BaslikLevhaB, Geometri.BaslikLevhaT);
                p.Boya.Add(("P1", "Taban levhası (iki yüz + kenar)", 0, 0, 0, a1, a1));
                p.Boya.Add(("P2", "Başlık levhası (iki yüz + kenar)", 0, 0, 0, a2, a2));
            }
            p.Metraj.Add(("AN", $"M{g.AnkrajCapi:0} {g.AnkrajSinifi} {(g.KimyasalAnkraj ? "kimyasal " : "")}ankraj L={geo.AnkrajBoyu:0} mm", geo.LevhaAdedi * 4, geo.AnkrajBoyu / 1000, Math.PI * g.AnkrajCapi * g.AnkrajCapi / 4 * 7850e-6));
            if ((g.Oluklar?.Count ?? 0) > 0)
            {
                var op = OlukProfili(h);
                if (op.B >= 50 && op.L > 0)
                {
                    double kg = op.L * op.Acinim / 1000 * op.T * 7.85;
                    p.Oluk.Add(("OL", $"Galvaniz sac oluk t={N(op.T, 2)}, açınım {op.Acinim:0}", op.L, "m", kg));
                    var lv = LevhaSec(op.Acinim);
                    if (lv.Serit > 0)
                    {
                        int parca = (int)Math.Ceiling(op.L / (lv.Boy / 1000 - 0.05)), levha = (int)Math.Ceiling((double)parca / lv.Serit);
                        p.Oluk.Add(("OL", $"Oluk parçası {op.Acinim:0}×{lv.Boy:0} (bindirme 50)", parca, "adet", 0));
                        p.Oluk.Add(("LV", $"Levha {lv.W:0}×{lv.Boy:0}×{N(op.T, 2)} ({lv.Serit} şerit, fire {lv.Fire:0})", levha, "adet", levha * lv.W / 1000 * lv.Boy / 1000 * op.T * 7.85));
                    }
                    else p.Oluk.Add(("LV", $"Açınım {op.Acinim:0} mm en geniş levhadan (1500 mm) büyük: oluk iki parçadan, boyuna bindirmeli", op.L, "m", 0));
                    p.Oluk.Add(("ŞP", $"Düzeltme şapı {OlukSap:0} mm (oluk altı)", Math.Round(op.B / 1000 * op.L, 1), "m²", 0));
                    p.Oluk.Add(("OV", "Flanş akıllı vidası @300 + mastik", Math.Ceiling(op.L / 0.30) * (op.Par ? 1 : 2), "adet", 0));
                    if (op.Par) p.Oluk.Add(("OD", "Oluk–parapet dübeli @500 + mastik", Math.Ceiling(op.Lp / 0.50), "adet", 0));
                    int ni = g.Inisler?.Count ?? 0;
                    if (ni > 0) p.Oluk.Add(("İB", "Yağmur iniş ağzı + borusu Ø100", ni, "adet", 0));
                    if (op.Par) p.Oluk.Add(("PR", $"Parapet d={op.W:0}, üst kotu {ParapetKotMetni(h)} (mevcut)", op.Lp, "m", 0));
                }
            }
        }

        private static string AksHarfi(int j) => j < 26 ? ((char)('A' + j)).ToString() : "A" + (j - 25).ToString(CultureInfo.InvariantCulture);

        /// <summary>Çubuğu plan görünüşünde genişliğiyle çizer. Aşık uçları kırım / dere hattında gönye (hat doğrultusunda) kesilir.</summary>
        private static void CubukCiz(Cizim c, Katman k, Cubuk m, double w, Geometri geo = null)
        {
            var p = CubukKose(m, w, geo);
            if (p != null) c.Coklu(k, true, p);
        }

        private static (double X, double Y)[] CubukKose(Cubuk m, double w, Geometri geo = null)
        {
            double l = m.PlanBoy; if (l < 1e-6) return null;
            double ux = (m.X2 - m.X1) / l, uy = (m.Y2 - m.Y1) / l, nx = -uy * w / 2, ny = ux * w / 2;
            (double, double) Kose(double px, double py, double sn)
            {
                double ox = nx * sn, oy = ny * sn;
                if (geo != null)
                {
                    var kr = geo.Yuzey.Kiriklar.FirstOrDefault(q => (q.Tur == KirikTuru.Kirim || q.Tur == KirikTuru.Dere) && UzakKirik(q, px, py) < 0.03);
                    if (kr != null)
                    {
                        double kx = kr.X2 - kr.X1, ky = kr.Y2 - kr.Y1, payda = ux * ky - uy * kx;
                        if (Math.Abs(payda) > 1e-9)
                        {
                            double t = -(ox * ky - oy * kx) / payda;      // köşe kırık hattı üzerinde: (o + t·u) ∥ k
                            return (px + ox + ux * t, py + oy + uy * t);
                        }
                    }
                }
                return (px + ox, py + oy);
            }
            return new[] { Kose(m.X1, m.Y1, 1), Kose(m.X2, m.Y2, 1), Kose(m.X2, m.Y2, -1), Kose(m.X1, m.Y1, -1) };
        }

        /// <summary>
        /// Aşık seviyesindeki eleman (aşık, baca çerçevesi, kenar aşığı) plan dörtgeni: ucu, o noktadan geçen (orada bitmeyen) aynı seviyedeki
        /// başka bir elemanın üzerindeyse o elemanın yüzünde ona paralel kesilir — T birleşimlerde elemanlar birbirine binmez. Kesik: uç kesildi mi.
        /// </summary>
        private static ((double X, double Y)[] Kose, bool[] Kesik) SeviyeKose(Cubuk m, double w, Geometri geo, List<Cubuk> seviye, Func<Cubuk, double> genislik)
        {
            var k = CubukKose(m, w, geo); var kesik = new bool[2];
            if (k == null) return (null, kesik);
            double l = m.PlanBoy, ux = (m.X2 - m.X1) / l, uy = (m.Y2 - m.Y1) / l, nx = -uy, ny = ux;
            for (int uc = 0; uc < 2; uc++)
            {
                double px = uc == 0 ? m.X1 : m.X2, py = uc == 0 ? m.Y1 : m.Y2;
                var s = seviye.Where(q => !ReferenceEquals(q, m) && q.PlanBoy > 1e-6 && Geometri.UzakCubuk(q, px, py) < 0.03
                        && Math.Min(Math.Sqrt(Math.Pow(q.X1 - px, 2) + Math.Pow(q.Y1 - py, 2)), Math.Sqrt(Math.Pow(q.X2 - px, 2) + Math.Pow(q.Y2 - py, 2))) > 0.03)
                    .Where(q => { double sx = (q.X2 - q.X1) / q.PlanBoy, sy = (q.Y2 - q.Y1) / q.PlanBoy; return Math.Abs(ux * sy - uy * sx) > 0.2; })
                    .OrderBy(q => Geometri.UzakCubuk(q, px, py)).FirstOrDefault();
                if (s == null) continue;
                double sl = s.PlanBoy, sx2 = (s.X2 - s.X1) / sl, sy2 = (s.Y2 - s.Y1) / sl, snx = -sy2, sny = sx2, ws = genislik(s);
                double ic = uc == 0 ? 1 : -1, qx = px + ux * ic * Math.Min(0.2, l / 2), qy = py + uy * ic * Math.Min(0.2, l / 2);
                double sg = Math.Sign((qx - s.X1) * snx + (qy - s.Y1) * sny); if (sg == 0) sg = 1;
                double fx = s.X1 + snx * sg * ws / 2, fy = s.Y1 + sny * sg * ws / 2;
                double payda = ux * sy2 - uy * sx2; if (Math.Abs(payda) < 1e-9) continue;
                foreach (int sn in new[] { 1, -1 })
                {
                    double ax = px + nx * sn * w / 2, ay = py + ny * sn * w / 2;
                    double t = ((fx - ax) * sy2 - (fy - ay) * sx2) / payda;
                    if (Math.Abs(t) > l / 2) continue;
                    int idx = uc == 0 ? (sn == 1 ? 0 : 3) : (sn == 1 ? 1 : 2);
                    k[idx] = (ax + ux * t, ay + uy * t);
                }
                kesik[uc] = true;
            }
            return (k, kesik);
        }

        /// <summary>Dikdörtgenler birleşiminin dış sınırı (çokgen kenarları): ızgara hücreleri dolu / boş; komşusu boş olan hücre kenarları birleştirilir.</summary>
        private static List<(double X1, double Y1, double X2, double Y2)> BirlesikSinir(List<(double X0, double Y0, double X1, double Y1)> r)
        {
            var xs = r.SelectMany(q => new[] { q.X0, q.X1 }).Select(v => Math.Round(v, 4)).Distinct().OrderBy(v => v).ToList();
            var ys = r.SelectMany(q => new[] { q.Y0, q.Y1 }).Select(v => Math.Round(v, 4)).Distinct().OrderBy(v => v).ToList();
            int nx = xs.Count - 1, ny = ys.Count - 1;
            var sonuc = new List<(double, double, double, double)>();
            if (nx < 1 || ny < 1) return sonuc;
            bool Dolu(int i, int j)
            {
                if (i < 0 || j < 0 || i >= nx || j >= ny) return false;
                double cx = (xs[i] + xs[i + 1]) / 2, cy = (ys[j] + ys[j + 1]) / 2;
                return r.Any(q => cx > q.X0 && cx < q.X1 && cy > q.Y0 && cy < q.Y1);
            }
            // yatay kenarlar: j sırası altı / üstü farklı olan hücre dizileri
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i < nx;)
                {
                    bool a = Dolu(i, j - 1) != Dolu(i, j); if (!a) { i++; continue; }
                    int k = i; while (k + 1 < nx && (Dolu(k + 1, j - 1) != Dolu(k + 1, j)) && Dolu(k + 1, j) == Dolu(i, j)) k++;
                    sonuc.Add((xs[i], ys[j], xs[k + 1], ys[j])); i = k + 1;
                }
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j < ny;)
                {
                    bool a = Dolu(i - 1, j) != Dolu(i, j); if (!a) { j++; continue; }
                    int k = j; while (k + 1 < ny && (Dolu(i - 1, k + 1) != Dolu(i, k + 1)) && Dolu(i, k + 1) == Dolu(i, j)) k++;
                    sonuc.Add((xs[i], ys[j], xs[i], ys[k + 1])); j = k + 1;
                }
            return sonuc;
        }

        private static int Sira(CubukTuru t) => t == CubukTuru.Mahya ? 3 : t == CubukTuru.Mertek ? 1 : 2;

        /// <summary>
        /// Mertek / kırım ucunun oturduğu taşıyıcı: üst sıradaki eleman (mahya &gt; kırım, dere &gt; mertek) ya da o noktadan sürekli geçen eleman.
        /// </summary>
        private static Cubuk Tasiyici(Geometri geo, Cubuk m, double px, double py, double yanX = 0, double yanY = 0)
        {
            var l0 = Tasiyicilar(geo, m, px, py);
            if (l0.Count < 2 || (yanX == 0 && yanY == 0)) return l0.FirstOrDefault();
            // iki taşıyıcı (iki kırımın buluştuğu düğüm): köşe, kendi yanındaki elemanın yüzünde kesilir (V kesim)
            int en = Sira(l0[0].Tur);
            return l0.Where(s => Sira(s.Tur) == en).OrderByDescending(s =>
            {
                double d1 = (s.X1 - px) * (s.X1 - px) + (s.Y1 - py) * (s.Y1 - py), d2 = (s.X2 - px) * (s.X2 - px) + (s.Y2 - py) * (s.Y2 - py);
                double fx = d1 > d2 ? s.X1 - px : s.X2 - px, fy = d1 > d2 ? s.Y1 - py : s.Y2 - py;
                return fx * yanX + fy * yanY;
            }).First();
        }

        private static List<Cubuk> Tasiyicilar(Geometri geo, Cubuk m, double px, double py)
        {
            double l = m.PlanBoy; if (l < 1e-6) return new();
            double ux = (m.X2 - m.X1) / l, uy = (m.Y2 - m.Y1) / l;
            // delik yan çerçeveleri (mertek profili) de taşıyıcıdır: kesilen eleman çerçevenin yüzünde biter, üstüne binmez
            return geo.Mertekler.Concat(geo.Cerceveler.Where(q => q.Tur == CubukTuru.Mertek))
                .Where(s => !ReferenceEquals(s, m) && s.PlanBoy > 1e-6 && Geometri.UzakCubuk(s, px, py) < 0.03)
                .Where(s => { double sx = (s.X2 - s.X1) / s.PlanBoy, sy = (s.Y2 - s.Y1) / s.PlanBoy; return Math.Abs(ux * sy - uy * sx) > 0.2; })
                .Where(s => Sira(s.Tur) > Sira(m.Tur) || Math.Min(Math.Sqrt((s.X1 - px) * (s.X1 - px) + (s.Y1 - py) * (s.Y1 - py)), Math.Sqrt((s.X2 - px) * (s.X2 - px) + (s.Y2 - py) * (s.Y2 - py))) > 0.10)
                .OrderByDescending(s => Sira(s.Tur)).ToList();
        }

        /// <summary>
        /// Mertek / kırım / mahya plan dörtgeni; uçlar taşıyıcının yüzünde ona paralel kesilir (gönye), böylece elemanlar birbirine binmez.
        /// sn = 0 köşe: eksenin yüze değdiği nokta (perspektif kısaltması için).
        /// </summary>
        private static (double X, double Y) MertekUcu(Geometri geo, Cubuk m, bool bas, double sn, double w)
        {
            double l = m.PlanBoy, ux = (m.X2 - m.X1) / l, uy = (m.Y2 - m.Y1) / l, nx = -uy, ny = ux;
            double px = bas ? m.X1 : m.X2, py = bas ? m.Y1 : m.Y2;
            double ax = px + nx * sn * w / 2, ay = py + ny * sn * w / 2;
            var s = Tasiyici(geo, m, px, py, nx * sn, ny * sn);
            if (s == null)
            {
                // taşıyıcısız uç bir açıklıkta kesilmişse (eğik kırım / dere): uç, açıklık kenarına paralel kesilir
                var kn = DelikKenari(geo, px, py, w / 2);
                if (kn is not (double kx, double ky)) return (ax, ay);
                double pd = ux * ky - uy * kx; if (Math.Abs(pd) < 0.2) return (ax, ay);
                double tk = ((px - ax) * ky - (py - ay) * kx) / pd;
                return Math.Abs(tk) > l / 2 ? (ax, ay) : (ax + ux * tk, ay + uy * tk);
            }
            double sl = s.PlanBoy, sx = (s.X2 - s.X1) / sl, sy = (s.Y2 - s.Y1) / sl, snx = -sy, sny = sx;
            double ws = (s.Tur == CubukTuru.Asik ? geo.AsikP.B : geo.MertekP.B) / 1000;
            // elemanın gövdesi taşıyıcının hangi yanında
            double ic = bas ? 1 : -1, qx = px + ux * ic * Math.Min(0.2, l / 2), qy = py + uy * ic * Math.Min(0.2, l / 2);
            double sg = Math.Sign((qx - s.X1) * snx + (qy - s.Y1) * sny); if (sg == 0) sg = 1;
            double fx = s.X1 + snx * sg * ws / 2, fy = s.Y1 + sny * sg * ws / 2;
            double payda = ux * sy - uy * sx; if (Math.Abs(payda) < 1e-9) return (ax, ay);
            double t = ((fx - ax) * sy - (fy - ay) * sx) / payda;
            if (Math.Abs(t) > l / 2) return (ax, ay);
            return (ax + ux * t, ay + uy * t);
        }

        /// <summary>Nokta, elemanın yarım genişliği kadar büyütülmüş bir açıklığın kenarındaysa o kenarın doğrultusu.</summary>
        private static (double X, double Y)? DelikKenari(Geometri geo, double px, double py, double e)
        {
            foreach (var d in geo.Delikler)
            {
                double x0 = d.Ax0 - e, x1 = d.Ax1 + e, y0 = d.Ay0 - e, y1 = d.Ay1 + e, tol = 0.006;
                if (px < x0 - tol || px > x1 + tol || py < y0 - tol || py > y1 + tol) continue;
                double dx = Math.Min(Math.Abs(px - x0), Math.Abs(px - x1)), dy = Math.Min(Math.Abs(py - y0), Math.Abs(py - y1));
                if (Math.Min(dx, dy) > tol) continue;
                return dx < dy ? (0, 1) : (1, 0);
            }
            return null;
        }

        private static (double X, double Y)[] MertekKose(Cubuk m, double w, Geometri geo)
        {
            if (m.PlanBoy < 1e-6) return null;
            return new[] { MertekUcu(geo, m, true, 1, w), MertekUcu(geo, m, false, 1, w), MertekUcu(geo, m, false, -1, w), MertekUcu(geo, m, true, -1, w) };
        }

        /// <summary>Perspektif için taşıyıcı yüzüne kadar kısaltılmış eleman.</summary>
        private static Cubuk MertekKisa(Cubuk m, double w, Geometri geo)
        {
            if (m.PlanBoy < 0.05) return m;
            var a = MertekUcu(geo, m, true, 0, w); var b = MertekUcu(geo, m, false, 0, w);
            return m with { X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y };
        }

        private static double UzakKirik(Kirik k, double x, double y)
        {
            double vx = k.X2 - k.X1, vy = k.Y2 - k.Y1, l = vx * vx + vy * vy;
            double u = l < 1e-12 ? 0 : Math.Clamp(((x - k.X1) * vx + (y - k.Y1) * vy) / l, 0, 1);
            return Math.Sqrt(Math.Pow(x - k.X1 - u * vx, 2) + Math.Pow(y - k.Y1 - u * vy, 2));
        }

        private static void SacakCiz(Cizim c, Geometri geo, Katman k, bool kesikli)
        {
            void Hat(double x1, double y1, double x2, double y2) { if (kesikli) c.Kesikli(k, x1, y1, x2, y2, 10, 5); else c.Cizgi(k, x1, y1, x2, y2); }
            foreach (var cg in geo.Yuzey.Cokgenler)
                for (int i = 0; i < cg.Count; i++) { var a = cg[i]; var b = cg[(i + 1) % cg.Count]; Hat(a.X, a.Y, b.X, b.Y); }
            foreach (var s in geo.Yuzey.IcSacaklar) Hat(s.X1, s.Y1, s.X2, s.Y2);
        }

        // ------------------------------------------------------------------ çatı planı
        private static Cizim CatiPlani(CatiHesap h, MimariCati mim, double ya, double xb, List<(bool XB, double C, string Harf)> ekKesit = null)
        {
            var c = new Cizim { S = 100 };
            var geo = h.Geo; var g = h.G; var yz = geo.Yuzey;
            double X0 = geo.X0, Y0 = geo.Y0, X1 = geo.X1, Y1 = geo.Y1;
            if (mim != null && g.MimariAltlik)
                foreach (var (x1, y1, x2, y2, _) in mim.Cizgiler)
                {
                    if (Math.Max(x1, x2) < X0 - 1.0 || Math.Min(x1, x2) > X1 + 1.0 || Math.Max(y1, y2) < Y0 - 1.0 || Math.Min(y1, y2) > Y1 + 1.0) continue;
                    c.Cizgi(Katmanlar.Mimari, x1, y1, x2, y2);
                }
            DosemeCiz(c, h);
            ParapetOlukCiz(c, h, true);
            SacakCiz(c, geo, Katmanlar.Beton, false);
            double bm = geo.MertekP.B / 1000, ba = geo.AsikP.B / 1000, hk = geo.KolonP.H / 1000;
            // üstten görünüş: aşıklar en üstte tam çizilir; mertek / kırım / mahya kirişlerinin aşık altında kalan, dikmelerin de
            // kiriş ve aşık altında kalan kısımları çizilmez
            // delikler: nesne (çarpı), çatının yırtıldığı açıklık (pay dahil, kesikli) ve ad
            // dilatasyon derzi: iki ince çizgi (derz genişliği) çatı boyunca ve ad
            foreach (var dl in geo.Dilatasyonlar)
            {
                foreach (int s in new[] { -1, 1 })
                {
                    double u = dl.C + s * dl.G / 2;
                    if (dl.Dusey) c.Cizgi(Katmanlar.Beton, u, geo.Y0 - 0.30, u, geo.Y1 + 0.30); else c.Cizgi(Katmanlar.Beton, geo.X0 - 0.30, u, geo.X1 + 0.30, u);
                }
                string ad = $"DİLATASYON DERZİ {dl.G * 1000:0} mm ({(dl.Dusey ? "x" : "y")} = {dl.C:0.00} m)";
                if (dl.Dusey) c.Yazi(Katmanlar.Yazi, dl.C, geo.Y1 + 0.40, 10, ad, 0, 1); else c.Yazi(Katmanlar.Yazi, geo.X1 + 0.40, dl.C + 0.05, 10, ad, 0, 0);
            }
            // yapısal açıklık: her grup (yakın nesneler + köprüler) tek çokgen; yalnız dış sınırı (pay dahil) kesikli çizilir
            foreach (var grp in geo.Delikler.GroupBy(d => d.Grup))
                foreach (var (a1, b1, a2, b2) in BirlesikSinir(grp.Select(d => (d.Ax0, d.Ay0, d.Ax1, d.Ay1)).ToList()))
                    c.Kesikli(Katmanlar.Gizli, a1, b1, a2, b2);
            // nesneler (baca, çatı çıkışı) tek tek: çarpı ve ad; birden çok nesneli grupta adlar nesnenin içinde
            var grupSay = geo.Delikler.Where(d => !d.Kopru).GroupBy(d => d.Grup).ToDictionary(q => q.Key, q => q.Count());
            foreach (var n in geo.DelikNesneleri)
            {
                c.Dikdortgen(Katmanlar.Beton, n.X0, n.Y0, n.X1, n.Y1);
                c.Cizgi(Katmanlar.Beton, n.X0, n.Y0, n.X1, n.Y1); c.Cizgi(Katmanlar.Beton, n.X0, n.Y1, n.X1, n.Y0);
                var ac = geo.Delikler.FirstOrDefault(d => !d.Kopru && Math.Abs(d.X0 - n.X0) < 1e-3 && Math.Abs(d.Y0 - n.Y0) < 1e-3 && Math.Abs(d.X1 - n.X1) < 1e-3 && Math.Abs(d.Y1 - n.Y1) < 1e-3);
                bool tek = ac == null || grupSay.GetValueOrDefault(ac.Grup) <= 1;
                string ad = $"{(n.Baca ? "BACA" : "ÇATI ÇIKIŞI")} {n.En * 1000:0}x{n.Boy * 1000:0}" + (tek ? $" (çevre payı {geo.G.DelikPayi * 1000:0} mm)" : "");
                if (tek) c.Yazi(Katmanlar.Yazi, (n.X0 + n.X1) / 2, (ac?.Ay1 ?? n.Y1) + 0.08, 10, ad, 0, 1);
                else c.Yazi(Katmanlar.Yazi, (n.X0 + n.X1) / 2, n.Y1 - 0.14, 8, ad, 0, 1);   // ortak açıklıkta: nesnenin içinde üstte
            }
            foreach (var grp in geo.Delikler.GroupBy(d => d.Grup).Where(q => q.Count(d => !d.Kopru) > 1))
                c.Yazi(Katmanlar.Yazi, (grp.Min(d => d.Ax0) + grp.Max(d => d.Ax1)) / 2, grp.Max(d => d.Ay1) + 0.08, 10, $"ORTAK AÇIKLIK (aralar < {DelikBul.BirlesmeAraligi * 100:0} cm köprülendi, çevre payı {geo.G.DelikPayi * 1000:0} mm)", 0, 1);
            var asikSeviye = geo.Asiklar.Concat(geo.Cerceveler.Where(q => q.Tur == CubukTuru.Asik)).ToList();
            var asikKose = asikSeviye.Select(a => SeviyeKose(a, ba, geo, asikSeviye, _ => ba).Kose).Where(q => q != null).ToList();
            foreach (var q in asikKose) c.Coklu(Katmanlar.Asik, true, q);
            var engel = asikKose.Select(Engel).ToList();
            var mertekKose = geo.Mertekler.Select(m => MertekKose(m, bm, geo)).Concat(geo.Cerceveler.Where(q => q.Tur == CubukTuru.Mertek).Select(q => CubukKose(q, bm))).Where(q => q != null).ToList();
            foreach (var q in mertekKose) GorunenCiz(c, Katmanlar.Mertek, q, engel);
            var engel2 = engel.Concat(mertekKose.Select(Engel)).ToList();
            (double X, double Y)[] Kare(double x, double y) => new[] { (x - hk / 2, y - hk / 2), (x + hk / 2, y - hk / 2), (x + hk / 2, y + hk / 2), (x - hk / 2, y + hk / 2) };
            foreach (var d in geo.Dikmeler) GorunenCiz(c, Katmanlar.Kolon, Kare(d.X, d.Y), engel2);
            foreach (var (x, y) in geo.Mesnetler) GorunenCiz(c, Katmanlar.Levha, Kare(x, y), engel2);

            void Etiketle(IEnumerable<Cubuk> liste, string poz, string ad)
            {
                var m = liste.OrderByDescending(q => q.PlanBoy).FirstOrDefault();
                if (m == null) return;
                double t = 0.42, x = m.X1 + (m.X2 - m.X1) * t, y = m.Y1 + (m.Y2 - m.Y1) * t;
                c.Poz(x, y, x + 0.45, y + 0.38, poz, ad, 12);
            }
            var mer = geo.Mertekler.Where(m => m.Tur == CubukTuru.Mertek).ToList();
            Etiketle(mer.Where(m => m.XBoyunca), "B1", "MERTEK " + geo.MertekP.Ad);
            Etiketle(mer.Where(m => !m.XBoyunca), "B1", "MERTEK " + geo.MertekP.Ad);
            Etiketle(geo.Mertekler.Where(m => m.Tur == CubukTuru.Kirim), "K1", "KIRIM MERTEĞİ " + geo.MertekP.Ad);
            Etiketle(geo.Mertekler.Where(m => m.Tur == CubukTuru.Dere), "D1", "DERE MERTEĞİ " + geo.MertekP.Ad);
            Etiketle(geo.Mertekler.Where(m => m.Tur == CubukTuru.Mahya), "M1", "MAHYA KİRİŞİ " + geo.MertekP.Ad);
            foreach (var grup in geo.Asiklar.GroupBy(a => a.XBoyunca))
            {
                var a = grup.OrderByDescending(q => q.PlanBoy).First();
                double t = 0.3, x = a.X1 + (a.X2 - a.X1) * t, y = a.Y1 + (a.Y2 - a.Y1) * t;
                c.Poz(x, y, x + 0.35, y - 0.42, "A1", "AŞIK " + geo.AsikP.Ad, 12);
            }
            // eğim okları: her çatı yüzeyinde akış yönünde
            double adim = Math.Max(geo.IzgaraMaks / 4, 0.4);
            foreach (var dz in yz.Duzlemler)
            {
                var nok = new List<(double X, double Y)>();
                for (double x = X0 + adim / 2; x < X1; x += adim)
                    for (double y = Y0 + adim / 2; y < Y1; y += adim)
                    {
                        if (!yz.Icinde(x, y)) continue;
                        var (dd, pz) = yz.Uzaklik(x, y);
                        if (pz.Eksen == dz.Eksen && pz.Isaret == dz.Isaret && Math.Abs(pz.C - dz.C) < 1e-3 && dd > 0.6) nok.Add((x, y));
                    }
                if (nok.Count < 6) continue;
                double mx = nok.Average(q => q.X), my = nok.Average(q => q.Y);
                var (px, py) = nok.OrderBy(q => (q.X - mx) * (q.X - mx) + (q.Y - my) * (q.Y - my)).First();
                double ux = dz.Eksen == 'x' ? -dz.Isaret : 0, uy = dz.Eksen == 'y' ? -dz.Isaret : 0, l = 0.45;
                double ax = px - ux * l, ay = py - uy * l, bx = px + ux * l, by = py + uy * l;
                c.Cizgi(Katmanlar.Baslik, ax, ay, bx, by);
                c.Cizgi(Katmanlar.Baslik, bx, by, bx - ux * 0.14 - uy * 0.06, by - uy * 0.14 + ux * 0.06);
                c.Cizgi(Katmanlar.Baslik, bx, by, bx - ux * 0.14 + uy * 0.06, by - uy * 0.14 - ux * 0.06);
                c.Yazi(Katmanlar.Baslik, px + (uy != 0 ? 0.08 : 0), py + (ux != 0 ? 0.08 : 0), 12, $"%{N(geo.TanAt(dz) * 100, 1)}", uy != 0 ? 90 : 0, 1);
            }
            Akslar(c, geo, AksUzunlugu(h), h.G.Dosemeler);
            double disari = AksUzunlugu(h) + 2 * AksR + BalonTasma(geo);
            KesitIsareti(c, X0 - disari - 0.9, ya + 0.12, X1 + disari + 0.9, ya + 0.12, "A");
            KesitIsareti(c, xb + 0.12, Y0 - disari - 0.9, xb + 0.12, Y1 + disari + 0.9, "B");
            foreach (var (eXB, eC, eH) in ekKesit ?? new())
                if (eXB) KesitIsareti(c, X0 - disari - 0.9, eC + 0.12, X1 + disari + 0.9, eC + 0.12, eH);
                else KesitIsareti(c, eC + 0.12, Y0 - disari - 0.9, eC + 0.12, Y1 + disari + 0.9, eH);
            c.Yazi(Katmanlar.Yazi, X0, Y0 - disari - 1.35, 11, $"Aşıklar A1 {geo.AsikP.Ad}: saçağa paralel, eksen aralığı {Cm(geo.AsikAraligiEgik)} cm (eğik) / {Cm(geo.AsikAraligiYatay)} cm (planda); ilk aşık mertek ucundan {Cm(geo.AsikKenarPayi)} cm içeride; kırım ve derelerde gönye kesilip kaynaklanır.", 0, 0);
            c.Baslik((X0 + X1) / 2, Y0 - disari - 1.95, "ÇELİK ÇATI PLANI", "1:50");
            return c;
        }

        /// <summary>
        /// Akslar Plan çizimlerindeki düzende: kesikli aks çizgisi çatı sınırından 120 cm taşar, iki ucunda 20 cm yarıçaplı balon (yazı 20 cm);
        /// balonun 55 cm içinde aks ölçüleri, 20 cm dışında toplam ölçü. Katmanlar: AKS CIZGISI / AKS BALONU / AKS YAZISI / AKS OLCU (BEYKENT).
        /// </summary>
        private static void Akslar(Cizim c, Geometri geo, double aksUz, List<List<double[]>> dosemeler = null)
        {
            // o yandaki döşeme kenarı: döşemenin o yöne en uçtaki kenarının iki ucu ölçü sırasına eklenir (aks dışındaysa)
            var dk = (dosemeler ?? new()).Select(y => y.Where(p => p?.Length >= 2).Select(p => (X: p[0], Y: p[1])).ToList()).Where(y => y.Count >= 2)
                        .SelectMany(y => y.Zip(y.Skip(1).Concat(y.Take(1)))).ToList();
            List<double> Sira(List<double> aks, bool xBoyunca, int yon)
            {
                var l = new List<double>(aks);
                var ken = dk.Where(e => xBoyunca ? Math.Abs(e.First.Y - e.Second.Y) < 1e-6 : Math.Abs(e.First.X - e.Second.X) < 1e-6).ToList();
                if (ken.Count == 0 || aks.Count == 0) return l;
                double uc = yon > 0 ? ken.Max(e => xBoyunca ? e.First.Y : e.First.X) : ken.Min(e => xBoyunca ? e.First.Y : e.First.X);
                foreach (var e in ken.Where(e => Math.Abs((xBoyunca ? e.First.Y : e.First.X) - uc) < 1e-6))
                    foreach (var v in xBoyunca ? new[] { e.First.X, e.Second.X } : new[] { e.First.Y, e.Second.Y })
                        if (v < aks.Min() - 0.01 || v > aks.Max() + 0.01) l.Add(v);
                return l.Distinct().OrderBy(v => v).ToList();
            }
            double X0 = geo.X0, Y0 = geo.Y0, X1 = geo.X1, Y1 = geo.Y1;
            double yAlt = Y0 - aksUz, yUst = Y1 + aksUz, xSol = X0 - aksUz, xSag = X1 + aksUz;
            void Balon(double x, double y, string m)
            {
                c.Daire(Katmanlar.AksBalon, x, y, AksR);
                c.Yazi(Katmanlar.AksYazi, x, y, 20, m, 0, 1, true);
            }
            // birbirine değecek kadar yakın akslarda balon 40 cm dışarı taşınır (aks çizgisi balona kadar uzar)
            var kx = BalonKati(geo.AksX); var ky = BalonKati(geo.AksY);
            for (int i = 0; i < geo.AksX.Count; i++)
            {
                double x = geo.AksX[i], e = kx[i] * BalonKayma;
                c.EksenCizgisi(Katmanlar.Aks, x, yAlt - e, x, yUst + e);
                Balon(x, yAlt - e - AksR, (i + 1).ToString()); Balon(x, yUst + e + AksR, (i + 1).ToString());
            }
            for (int j = 0; j < geo.AksY.Count; j++)
            {
                double y = geo.AksY[j], e = ky[j] * BalonKayma;
                c.EksenCizgisi(Katmanlar.Aks, xSol - e, y, xSag + e, y);
                Balon(xSol - e - AksR, y, AksHarfi(j)); Balon(xSag + e + AksR, y, AksHarfi(j));
            }
            // Plan ID: aks ölçüleri dört yanda, balon merkezlerinden; toplam ölçü balon merkezinden 55 cm, ara ölçüler 75 cm içeride
            foreach (double yb in new[] { yAlt - AksR, yUst + AksR })
            {
                double s = yb < Y0 ? 1 : -1;
                AksOlcuSirasi(c, Sira(geo.AksX, true, yb < Y0 ? -1 : 1), true, yb, yb + s * AksToplamIc, yb + s * AksAraIc);
            }
            foreach (double xb in new[] { xSol - AksR, xSag + AksR })
            {
                double s = xb < X0 ? 1 : -1;
                AksOlcuSirasi(c, Sira(geo.AksY, false, xb < X0 ? -1 : 1), false, xb, xb + s * AksToplamIc, xb + s * AksAraIc);
            }
        }

        /// <summary>Balonları değen akslarda dışarı kaydırma adımı (m).</summary>
        private const double BalonKayma = 0.40;
        /// <summary>Kaydırılmış balonların plana eklediği en büyük taşma (m) — kesit işaretleri, notlar ve başlık bu kadar dışarı alınır.</summary>
        private static double BalonTasma(Geometri geo) => BalonKayma * Math.Max(BalonKati(geo.AksX).DefaultIfEmpty().Max(), BalonKati(geo.AksY).DefaultIfEmpty().Max());
        /// <summary>Her aks için balon katı (0: yerinde, 1: 40 cm dışarı, …): aynı kattaki önceki balona değiyorsa bir üst kata çıkar.</summary>
        private static int[] BalonKati(IReadOnlyList<double> aks)
        {
            var kat = new int[aks.Count]; var son = new List<double>();
            for (int i = 0; i < aks.Count; i++)
            {
                int k = 0;
                while (k < son.Count && aks[i] - son[k] < 2 * AksR + 0.02) k++;
                if (k == son.Count) son.Add(aks[i]); else son[k] = aks[i];
                kat[i] = k;
            }
            return kat;
        }

        /// <summary>Aks ölçüsü: ölçü çizgisi doğrudan verilen iki nokta arasında (aks üzerinde), eğik çizgi uçlu, yazı 12 cm.</summary>
        private const double AksToplamIc = 0.55, AksAraIc = 0.75;   // m, balon merkezinden içeri (Plan ID)

        /// <summary>Bir yandaki aks ölçüleri: ara ölçüler ve (ikiden çok aks varsa) toplam; ölçülen değer gerçek ölçü nesnesinde.</summary>
        private static void AksOlcuSirasi(Cizim c, List<double> akslar, bool xBoyunca, double balon, double toplam, double ara)
        {
            if (akslar.Count < 2) return;
            void O(double a, double b, double hat)
            {
                // Plan ID: ölçülen noktalar ölçü çizgisi üzerinde, uzatma çizgisi plana doğru kısa çıkıntı
                double ic = hat > balon ? 1 : -1;
                if (xBoyunca) c.OlcuNesnesi(Katmanlar.AksOlcu, Cizim.OlcuAks, a, hat, b, hat, a, hat, 0, null, 12, 10, ic > 0 ? 90 : -90);
                else c.OlcuNesnesi(Katmanlar.AksOlcu, Cizim.OlcuAks, hat, a, hat, b, hat, a, 90, null, 12, 10, ic > 0 ? 0 : 180);
            }
            for (int i = 0; i + 1 < akslar.Count; i++) O(akslar[i], akslar[i + 1], ara);
            if (akslar.Count > 2) O(akslar[0], akslar[^1], toplam);
        }

        private static void AksOlcusu(Cizim c, double x1, double y1, double x2, double y2, string metin)
        {
            bool yatayO = Math.Abs(y2 - y1) < 1e-9;
            if (yatayO) c.OlcuNesnesi(Katmanlar.AksOlcu, Cizim.OlcuAks, x1, y1, x2, y2, x1, y1, 0, null, 12);
            else c.OlcuNesnesi(Katmanlar.AksOlcu, Cizim.OlcuAks, x1, y1, x2, y2, x1, y1, 90, null, 12);
            return;
#pragma warning disable CS0162
            bool yatay = Math.Abs(y2 - y1) < 1e-9;
            c.Cizgi(Katmanlar.AksOlcu, x1, y1, x2, y2);
            foreach (var (px, py) in new[] { (x1, y1), (x2, y2) }) c.Cizgi(Katmanlar.AksOlcu, px - 0.04, py - 0.04, px + 0.04, py + 0.04);
            if (yatay) c.Yazi(Katmanlar.AksOlcu, (x1 + x2) / 2, y1 + 0.03, Oh, metin, 0, 1);
            else c.Yazi(Katmanlar.AksOlcu, x1 - 0.03, (y1 + y2) / 2, Oh, metin, 90, 1);
#pragma warning restore CS0162
        }

        /// <summary>Kot işareti (KOT YAZI katmanı): içi dolu üçgen + kot çizgisi + değer ve açıklama.</summary>
        private static void Kot(Cizim c, double x, double z, string m, bool sag = false)
        {
            // BEYKENT standart kot sembolü (YATAY_KOT.dwg): R 6,52 daire, sağ üst + sol alt çeyrek dolu; yatay çizgi merkezin 8,70 cm
            // gerisinden 40 cm (yazı uzunsa yazı boyunca), düşey çizgi ±8,70 cm; yazı merkezden 7,80 cm ileride, çizginin 1 cm üstünde
            double R = 0.0652, e = 0.087, s = sag ? 1 : -1, uz = Math.Max(0.40, 0.078 + m.Length * 0.052 + 0.05);
            c.Daire(Katmanlar.KotCizgi, x, z, R);
            (double, double)[] Ceyrek(double a0) => new[] { (x, z) }.Concat(Enumerable.Range(0, 7).Select(i => { double t = a0 + Math.PI / 2 * i / 6; return (x + R * Math.Cos(t), z + R * Math.Sin(t)); })).ToArray();
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(0));
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(Math.PI));
            c.Cizgi(Katmanlar.KotCizgi, x - s * e, z, x + s * (uz - e), z);
            c.Cizgi(Katmanlar.KotCizgi, x, z - e, x, z + e);
            c.Yazi(Katmanlar.Kot, x + s * 0.078, z + 0.01, 10, m, 0, sag ? 0 : 2);
        }

        private static void KesitIsareti(Cizim c, double x1, double y1, double x2, double y2, string ad)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            double ux = (x2 - x1) / l, uy = (y2 - y1) / l;
            // Plan ID kesit işareti (DrawKesitEtiketDxfStyle): uçlarda R 20 daire (KESIT), harf 20 (KESIT ISMI); daireden bakış yönüne
            // üçgen ((±R√2, 0) – (0, R√2)), daire içindeki kısımlar kırpılır; uçlar arası daireden kısaltılmış kesikli kesit çizgisi
            const double R = 0.20; double w = R * Math.Sqrt(2), nx = -uy, ny = ux;
            c.Cizgi(Katmanlar.KesitKesik, x1 + ux * R, y1 + uy * R, x2 - ux * R, y2 - uy * R);
            foreach (var (x, y, s) in new[] { (x1, y1, 1.0), (x2, y2, -1.0) })
            {
                (double, double) W(double lx, double ly) => (x + ux * lx * s + nx * ly, y + uy * lx * s + ny * ly);
                c.Daire(Katmanlar.Kesit, x, y, R);
                c.Yazi(Katmanlar.Baslik, x, y, 20, ad, 0, 1, true);
                // (R,0)-(w,0) ve (-w,0)-(-R,0) daire dışında; (w,0)-(0,w)-(-w,0) kenarlarının daire dışındaki kısmı
                var (a0, b0) = W(R, 0); var (a1, b1) = W(w, 0); var (a2, b2) = W(0, w); var (a3, b3) = W(-w, 0); var (a4, b4) = W(-R, 0);
                c.Cizgi(Katmanlar.Kesit, a0, b0, a1, b1);
                c.Cizgi(Katmanlar.Kesit, a3, b3, a4, b4);
                foreach (var (pa, pb, qa, qb) in new[] { (a1, b1, a2, b2), (a2, b2, a3, b3) })
                {
                    // doğru parçası ile dairenin kesişimi: parçanın daire dışındaki uçları
                    double dx = qa - pa, dy = qb - pb, fx = pa - x, fy = pb - y, A = dx * dx + dy * dy, B = 2 * (fx * dx + fy * dy), C = fx * fx + fy * fy - R * R, disc = B * B - 4 * A * C;
                    if (disc <= 0) { c.Cizgi(Katmanlar.Kesit, pa, pb, qa, qb); continue; }
                    double sd = Math.Sqrt(disc), t1 = Math.Clamp((-B - sd) / (2 * A), 0, 1), t2 = Math.Clamp((-B + sd) / (2 * A), 0, 1);
                    if (t1 > 1e-3) c.Cizgi(Katmanlar.Kesit, pa, pb, pa + dx * t1, pb + dy * t1);
                    if (t2 < 1 - 1e-3) c.Cizgi(Katmanlar.Kesit, pa + dx * t2, pb + dy * t2, qa, qb);
                }
            }
        }

        // ------------------------------------------------------------------ dikme ve ankraj planı
        private static Cizim DikmePlani(CatiHesap h)
        {
            var c = new Cizim { S = 100 };
            var geo = h.Geo; var g = h.G;
            double bp = g.TabanLevhaB / 1000, s = g.AnkrajAraligi / 1000, hk = geo.KolonP.H / 1000;
            DosemeCiz(c, h);
            ParapetOlukCiz(c, h, false);
            SacakCiz(c, geo, Katmanlar.Gizli, true);
            Akslar(c, geo, AksUzunlugu(h), h.G.Dosemeler);
            void Levha(double x, double y)
            {
                c.Dikdortgen(Katmanlar.Levha, x - bp / 2, y - bp / 2, x + bp / 2, y + bp / 2);
                foreach (var (dx, dy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    c.Daire(Katmanlar.Ankraj, x + dx * s / 2, y + dy * s / 2, Math.Max(g.AnkrajCapi / 2000, 0.012));
            }
            foreach (var d in geo.Dikmeler)
            {
                Levha(d.X, d.Y);
                c.Dikdortgen(Katmanlar.Kolon, d.X - hk / 2, d.Y - hk / 2, d.X + hk / 2, d.Y + hk / 2);
                c.Yazi(Katmanlar.KolonIsmi, d.X + bp / 2 + 0.10, d.Y - bp / 2 - 0.22, 12, d.Etiket, 0, 0);
                c.Yazi(Katmanlar.KolonIsmi, d.X + bp / 2 + 0.10, d.Y - bp / 2 - 0.40, 12, $"(h={d.Boy * 1000:0})", 0, 0);
            }
            foreach (var (x, y) in geo.Mesnetler)
            {
                Levha(x, y);
                c.Yazi(Katmanlar.KolonIsmi, x + bp / 2 + 0.10, y - bp / 2 - 0.22, 12, "MP", 0, 0);
            }
            // çaprazlar: dikmeler arası hat (CAPRAZ), göz ortasında X işareti; bir gözde poz
            bool cpoz = false;
            foreach (var cz in geo.Caprazlar)
            {
                var (ax, ay) = cz.P(cz.T1 + hk / 2); var (bx, by) = cz.P(cz.T2 - hk / 2); var (mx, my) = cz.P((cz.T1 + cz.T2) / 2);
                c.Cizgi(Katmanlar.Capraz, ax, ay, bx, by);
                c.Cizgi(Katmanlar.Capraz, mx - 0.10, my - 0.10, mx + 0.10, my + 0.10);
                c.Cizgi(Katmanlar.Capraz, mx - 0.10, my + 0.10, mx + 0.10, my - 0.10);
                if (!cpoz) { c.Poz(mx, my, mx + 0.35, my + 0.45, "Ç1", "ÇAPRAZ " + geo.CaprazP.Ad, 12); cpoz = true; }
            }
            double X0 = geo.X0, Y0 = geo.Y0, disari = AksUzunlugu(h) + 2 * AksR + BalonTasma(geo);
            c.Yazi(Katmanlar.Yazi, X0, Y0 - disari - 0.45, 11, $"S: dikme {geo.KolonP.Ad} (h = dikme boyu, cm); çatı kenarındaki dikmeler mertek ucundan {Cm(Geometri.DikmeKenarPayi)} cm içeridedir  ·  MP: mesnet pabucu", 0, 0);
            c.Yazi(Katmanlar.Yazi, X0, Y0 - disari - 0.75, 11, $"Tüm ayaklar P1 #{g.TabanLevhaB:0}x{g.TabanLevhaT:0}-{g.TabanLevhaB:0}, 4 M{g.AnkrajCapi:0} {g.AnkrajSinifi} {(g.KimyasalAnkraj ? "kimyasal " : "")}ankraj, hef = {g.AnkrajDerinligi:0} mm", 0, 0);
            c.Baslik((geo.X0 + geo.X1) / 2, Y0 - disari - 1.45, "DİKME VE ANKRAJ PLANI", "1:50");
            return c;
        }

        // ------------------------------------------------------------------ kesit (ızgara çizgisi boyunca)
        private static Cizim Kesit(CatiHesap h, bool xBoyunca, double sabit, string ad)
        {
            var c = new Cizim { S = 100 };
            var geo = h.Geo; var g = h.G; var yz = geo.Yuzey;
            double t0 = xBoyunca ? geo.X0 : geo.Y0, t1 = xBoyunca ? geo.X1 : geo.Y1;
            (double, double) P(double t) => xBoyunca ? (t, sabit) : (sabit, t);
            double Z(double t) { var (x, y) = P(t); return geo.Z(x, y); }
            double tp = g.TabanLevhaT / 1000, bp = g.TabanLevhaB / 1000, hk = geo.KolonP.H / 1000, hm = geo.MertekP.H / 1000, ha = geo.AsikP.H / 1000, ba = geo.AsikP.B / 1000;
            double td = g.DosemeKalinligi / 1000, kot0 = g.BinaYuksekligi;
            // parapet ve sac oluk şeritleri (katmanlı çizimden): döşeme bunları da kapsar
            var parS = Serit(Yollar(g.Parapetler), xBoyunca, sabit); var olkS = Serit(Yollar(g.Oluklar), xBoyunca, sabit);
            double d0 = Math.Min(t0 - 0.6, parS.Concat(olkS).Select(q => q.A - 0.35).DefaultIfEmpty(t0).Min()), d1 = Math.Max(t1 + 0.6, parS.Concat(olkS).Select(q => q.B + 0.35).DefaultIfEmpty(t1).Max());
            // döşeme: kesit hattının döşeme sınırları (DOSEME katmanı) içinde kalan parçaları — ayrı döşemeler ayrı çizilir; parapet ve oluk şeritleri döşemeye dahil
            var dosS = Serit(Yollar(g.Dosemeler), xBoyunca, sabit);
            var dAr = new List<(double A, double B)>();
            if (dosS.Count == 0) dAr.Add((d0, d1));
            else foreach (var q in dosS.Concat(parS).Concat(olkS).OrderBy(q => q.A))
                    if (dAr.Count > 0 && q.A <= dAr[^1].B + 0.01) dAr[^1] = (dAr[^1].A, Math.Max(dAr[^1].B, q.B)); else dAr.Add(q);
            foreach (var (da, db) in dAr)
            {
                c.Cizgi(Katmanlar.Beton, da, 0, db, 0);
                c.Cizgi(Katmanlar.Beton, da, -td, db, -td);
                if (dosS.Count > 0) { c.Cizgi(Katmanlar.Beton, da, 0, da, -td); c.Cizgi(Katmanlar.Beton, db, 0, db, -td); }
                Ansi33(c, da, -td, db, 0, 0.04);
            }
            double hpar = ParapetYuksekligi(h);
            if (hpar <= 0 && parS.Count > 0) hpar = geo.Z0 + (geo.MertekP.H + geo.AsikP.H) / 1000 + 0.10;   // kot yazılmamış: saçak üstü + 10 cm
            // parapet parça parça farklı yükseklikte olabilir: şeridin ortasındaki parapetin kotu
            double HP((double A, double B) q) { var (x, y) = P((q.A + q.B) / 2); double v = ParapetYuksekligi(h, x, y); return v > 0 ? v : hpar; }
            foreach (var q in parS)
            {
                var (a, b) = q; double hq = HP(q);
                c.Dikdortgen(Katmanlar.Parapet, a, 0, b, hq);
                Ansi33(c, a, 0, b, hq, 0.04);
            }
            foreach (var (a, b) in olkS)
            {
                // her yan: parapet şeridi bitişikse oluk parapet iç yüzünde aşık üstü kotunun 10 cm üstüne kadar çıkar (parapet sarılmaz);
                // değilse mertek ucuna değmeden 2 cm önünden aşık üstüne çıkar, ilk aşığın arkasına kadar kıvrılır. Taban döşeme üstünde.
                bool parA0 = parS.Any(q => Math.Abs(q.B - a) < 0.03), parB0 = parS.Any(q => Math.Abs(q.A - b) < 0.03);
                // oluk altında düzeltme şapı (döşeme üstü – oluk tabanı)
                double sap = OlukSap / 1000;
                c.Dikdortgen(Katmanlar.Beton, a, 0, b, sap);
                double zUst = (!parA0 ? Z(a - 0.01) : !parB0 ? Z(b + 0.01) : geo.Z0) + geo.AsikUstuPay + OlukParapetPay / 1000;
                List<(double, double)> Yan(double te, int ic, bool parapet)
                {
                    if (parapet) { double xi = te + ic * 0.005; return new() { (xi, zUst), (xi, sap) }; }
                    double zr = Z(te - ic * 0.01) + geo.AsikUstuPay, xf = OlukFlans(geo) / 1000, gb = OlukBosluk / 1000;
                    return new() { (te - ic * xf, zr + geo.Tan * xf), (te + ic * gb, zr - geo.Tan * gb), (te + ic * gb, sap) };
                }
                bool parA = parS.Any(q => Math.Abs(q.B - a) < 0.03), parB = parS.Any(q => Math.Abs(q.A - b) < 0.03);
                var yol = Yan(a, 1, parA); var yan2 = Yan(b, -1, parB); yan2.Reverse(); yol.AddRange(yan2);
                c.Coklu(Katmanlar.Oluk, false, yol.ToArray());
            }
            foreach (var pq in parS)
            {
                var (px, py) = P((pq.A + pq.B) / 2); double pk = ParapetKotuNokta(h, px, py);
                if (pk <= 0) continue;
                bool sagda = (pq.A + pq.B) / 2 > (t0 + t1) / 2;
                Kot(c, (pq.A + pq.B) / 2, HP(pq) + 0.02, $"{KotYazi(pk)} PARAPET ÜSTÜ", sagda);
            }
            // çatı olan aralıklar (gizli dere şeridi hariç: orada profil yok)
            // kesiti dik kesen dilatasyon derzleri: derzde çatı yoktur (iki parça ayrı)
            var derzler = geo.Dilatasyonlar.Where(d => d.Dusey == xBoyunca).ToList();
            // kesiti kesen mahya / kırım / dere kirişleri: kesitleri çizilir, mertek bandı bu kirişlerin yüzünde biter
            double bmk = geo.MertekP.B / 1000;
            var kirisler = new List<(double T, double W)>();
            foreach (var k in geo.Mertekler.Where(m => m.Tur != CubukTuru.Mertek))
            {
                double dx = k.X2 - k.X1, dy = k.Y2 - k.Y1, l = Math.Sqrt(dx * dx + dy * dy); if (l < 1e-6) continue;
                double du = xBoyunca ? dy : dx;                         // kesit hattına dik bileşen
                if (Math.Abs(du) / l < 0.2) continue;                   // kesite paralel (bant olarak zaten çizilir)
                double tt = (sabit - (xBoyunca ? k.Y1 : k.X1)) / du; if (tt < -1e-6 || tt > 1 + 1e-6) continue;
                double tc = xBoyunca ? k.X1 + dx * tt : k.Y1 + dy * tt;
                if (kirisler.Any(q => Math.Abs(q.T - tc) < 0.02)) continue;
                kirisler.Add((tc, bmk / (Math.Abs(du) / l)));
            }
            bool Derzde(double x, double y) => derzler.Any(d => Math.Abs((d.Dusey ? x : y) - d.C) < d.G / 2)
                || kirisler.Any(q => Math.Abs((xBoyunca ? x : y) - q.T) < q.W / 2);
            var ar = yz.Araliklar(xBoyunca, sabit, t0, t1, (x, y) => yz.IcindeVeyaSinirda(x, y, 2e-3) && !yz.OlukIcinde(x, y) && !Derzde(x, y), derzler.Count > 0 || kirisler.Count > 0 ? 0.01 : 0.05);
            foreach (var (tc, wk) in kirisler)
            {
                double zb = Z(tc);
                c.Dikdortgen(Katmanlar.Mertek, tc - wk / 2, zb, tc + wk / 2, zb + hm);
                { double et = Math.Max(geo.MertekP.T / 1000, 0.004); c.Dikdortgen(Katmanlar.Mertek, tc - wk / 2 + et, zb + et, tc + wk / 2 - et, zb + hm - et); }   // kesilen kutu profil: iç yüz
            }
            foreach (var d in derzler)
            {
                double zd = Math.Max(Z(d.C - d.G / 2 - 0.01), Z(d.C + d.G / 2 + 0.01)) + hm + ha + 0.25;
                foreach (int sg in new[] { -1, 1 }) c.Cizgi(Katmanlar.Beton, d.C + sg * d.G / 2, 0, d.C + sg * d.G / 2, zd);
                c.Yazi(Katmanlar.Yazi, d.C, zd + 0.10, 10, $"DİLATASYON DERZİ {d.G * 1000:0} mm", 0, 1);
            }
            double zMax = 0, tMax = t0, zBant = 0, tBant = t0;
            // mertek alt çizgisi: parça parça doğrusal (aralık içinde, uç kotları içeriden uzatılarak)
            var parcalar = new List<(double Ta, double Za, double Tb, double Zb)>();
            double etiketBoy = 0; (double Ta, double Za, double Tb, double Zb)? etiketSeg = null; (double X, double Z)? etiketAsik = null;
            foreach (var (a, b) in ar)
            {
                if (b - a < 0.05) continue;
                var nok = new List<double> { a };
                double adim = 0.05, e = 0.01;
                double Egim(double t) => (Z(Math.Min(t + adim, b - e)) - Z(Math.Max(t, a + e))) / Math.Max(Math.Min(t + adim, b - e) - Math.Max(t, a + e), 1e-6);
                double onceki = Egim(a);
                for (double t = a + adim; t < b - adim; t += adim)
                {
                    double egim = Egim(t);
                    if (Math.Abs(egim - onceki) > 1e-4) { nok.Add(t); onceki = egim; }
                }
                nok.Add(b);
                nok = nok.Distinct().OrderBy(v => v).ToList();
                var seg = new List<(double Ta, double Za, double Tb, double Zb)>();
                for (int i = 0; i + 1 < nok.Count; i++)
                {
                    double ta = nok[i], tb = nok[i + 1];
                    if (tb - ta < 0.03) continue;
                    // parça içinden iki noktayla doğruyu bul, uçlara uzat (uçta bölge sınırı belirsizliği olmasın)
                    double q = Math.Min(0.02, (tb - ta) / 4), z1 = Z(ta + q), z2 = Z(tb - q), eg = (z2 - z1) / (tb - ta - 2 * q);
                    seg.Add((ta, z1 - eg * q, tb, z2 + eg * q));
                }
                if (seg.Count == 0) continue;
                // üst yüz: her parçanın eksene dik hm ötelenmişi; ardışık parçalar gönye (kesişim) ile birleşir
                (double Nx, double Nz) Dik((double Ta, double Za, double Tb, double Zb) s)
                {
                    double l = Math.Sqrt((s.Tb - s.Ta) * (s.Tb - s.Ta) + (s.Zb - s.Za) * (s.Zb - s.Za));
                    return (-(s.Zb - s.Za) / l, (s.Tb - s.Ta) / l);
                }
                var alt = new List<(double, double)> { (seg[0].Ta, seg[0].Za) };
                var ust = new List<(double, double)>();
                // uçlar şakulde (düşey) kesilir: saçakta oluk duvarına, mahya / kırım kirişinde kiriş yüzüne paralel
                double Sakul((double Ta, double Za, double Tb, double Zb) s) { double eg = (s.Zb - s.Za) / Math.Max(s.Tb - s.Ta, 1e-9); return hm * Math.Sqrt(1 + eg * eg); }
                ust.Add((seg[0].Ta, seg[0].Za + Sakul(seg[0])));
                for (int i = 0; i + 1 < seg.Count; i++)
                {
                    var s1 = seg[i]; var s2 = seg[i + 1]; var n1 = Dik(s1); var n2 = Dik(s2);
                    alt.Add((s1.Tb, s1.Zb));
                    // iki üst doğrunun kesişimi
                    double ax = s1.Ta + n1.Nx * hm, az = s1.Za + n1.Nz * hm, dx1 = s1.Tb - s1.Ta, dz1 = s1.Zb - s1.Za;
                    double bx = s2.Ta + n2.Nx * hm, bz = s2.Za + n2.Nz * hm, dx2 = s2.Tb - s2.Ta, dz2 = s2.Zb - s2.Za;
                    double det = dx1 * dz2 - dz1 * dx2;
                    (double, double) kes = Math.Abs(det) < 1e-9 ? (s1.Tb + n1.Nx * hm, s1.Zb + n1.Nz * hm)
                        : (ax + dx1 * (((bx - ax) * dz2 - (bz - az) * dx2) / det), az + dz1 * (((bx - ax) * dz2 - (bz - az) * dx2) / det));
                    ust.Add(kes);
                    c.Cizgi(Katmanlar.Mertek, s1.Tb, s1.Zb, kes.Item1, kes.Item2);     // gönye birleşim çizgisi
                }
                var sn = seg[^1];
                alt.Add((sn.Tb, sn.Zb));
                ust.Add((sn.Tb, sn.Zb + Sakul(sn)));
                c.Coklu(Katmanlar.Mertek, true, alt.Concat(Enumerable.Reverse(ust)).ToArray());
                parcalar.AddRange(seg);
                foreach (var s in seg)
                {
                    if (s.Za > zMax) { zMax = s.Za; tMax = s.Ta; }
                    if (s.Zb > zMax) { zMax = s.Zb; tMax = s.Tb; }
                    var (mxp, myp) = P((s.Ta + s.Tb) / 2);
                    if (geo.BantVar && yz.Bantta(mxp, myp)) { if (s.Za > zBant) { zBant = s.Za; tBant = s.Ta; } if (s.Zb > zBant) { zBant = s.Zb; tBant = s.Tb; } }
                    // bu parçayı dik kesen aşıklar: mertek üst yüzüne oturur, merteğe dik
                    var nd = Dik(s); double ux = nd.Nz, uz = -nd.Nx;
                    var merkez = new List<(double X, double Z)>();
                    foreach (var asik in geo.Asiklar.Where(q => q.XBoyunca != xBoyunca))
                    {
                        double t = xBoyunca ? asik.X1 : asik.Y1, lo = xBoyunca ? Math.Min(asik.Y1, asik.Y2) : Math.Min(asik.X1, asik.X2), hi = xBoyunca ? Math.Max(asik.Y1, asik.Y2) : Math.Max(asik.X1, asik.X2);
                        if (t < s.Ta - 1e-3 || t > s.Tb + 1e-3 || sabit < lo - 0.02 || sabit > hi + 0.02) continue;
                        double zt = s.Za + (t - s.Ta) * (s.Zb - s.Za) / (s.Tb - s.Ta);
                        double bx = t + nd.Nx * hm, bz = zt + nd.Nz * hm;
                        c.Coklu(Katmanlar.Asik, true, (bx - ux * ba / 2, bz - uz * ba / 2), (bx + ux * ba / 2, bz + uz * ba / 2),
                            (bx + ux * ba / 2 + nd.Nx * ha, bz + uz * ba / 2 + nd.Nz * ha), (bx - ux * ba / 2 + nd.Nx * ha, bz - uz * ba / 2 + nd.Nz * ha));
                        merkez.Add((bx + nd.Nx * ha, bz + nd.Nz * ha));
                    }
                    merkez = merkez.OrderBy(q => q.X).ToList();
                    double sl = Math.Sqrt((s.Tb - s.Ta) * (s.Tb - s.Ta) + (s.Zb - s.Za) * (s.Zb - s.Za));
                    if (sl > etiketBoy) { etiketBoy = sl; etiketSeg = s; etiketAsik = merkez.Count > 2 ? merkez[merkez.Count / 2] : merkez.Count > 0 ? merkez[0] : null; }
                    for (int k = 0; k + 1 < merkez.Count; k++)
                    {
                        double dl = Math.Sqrt(Math.Pow(merkez[k + 1].X - merkez[k].X, 2) + Math.Pow(merkez[k + 1].Z - merkez[k].Z, 2));
                        // aşık yerleri planda mm'ye yuvarlandığından eğik aralık ±1 mm sapar: girilen aralığa 3 mm yakınsa girilen değer yazılır
                        // (1:50 ölçü nesnesi ölçülen değeri yazar: uç nokta aşık doğrultusunda girilen aralığa oturtulur, fark ≤ 3 mm)
                        double ex2 = merkez[k + 1].X, ez2 = merkez[k + 1].Z;
                        if (Math.Abs(dl - geo.AsikAraligiEgik) < 0.003 && dl > 1e-9)
                        {
                            double f = geo.AsikAraligiEgik / dl;
                            ex2 = merkez[k].X + (ex2 - merkez[k].X) * f; ez2 = merkez[k].Z + (ez2 - merkez[k].Z) * f; dl = geo.AsikAraligiEgik;
                        }
                        c.Olcu(merkez[k].X, merkez[k].Z, ex2, ez2, 0.22, Cm(dl), 9);
                    }
                }
            }
            // kesitte örnek etiketler: en uzun mertek parçası ve üzerindeki bir aşık (plan pozlarıyla aynı)
            if (etiketSeg is { } es)
            {
                double tm = es.Ta + (es.Tb - es.Ta) * 0.30, zm = es.Za + (es.Zb - es.Za) * 0.30 + hm / 2;
                bool yatay = Math.Abs(es.Zb - es.Za) < 1e-3;
                c.Poz(tm, zm, tm + 0.35, zm - 0.55, yatay ? "M1" : "B1", (yatay ? "MAHYA KİRİŞİ " : "MERTEK ") + geo.MertekP.Ad, 12);
            }
            if (etiketAsik is { } ea) c.Poz(ea.X, ea.Z - ha / 2, ea.X - 0.30, ea.Z + 0.55, "A1", "AŞIK " + geo.AsikP.Ad, 12);
            // mertek alt çizgisinin t noktasındaki kotu (dikme üstleri mertek açısında kesilir)
            double AltKot(double t, double yedek)
            {
                foreach (var s in parcalar) if (t >= s.Ta - 1e-6 && t <= s.Tb + 1e-6) return s.Za + (t - s.Ta) * (s.Zb - s.Za) / (s.Tb - s.Ta);
                return yedek;
            }
            foreach (var d in geo.Dikmeler.Where(d => Math.Abs((xBoyunca ? d.Y : d.X) - sabit) < 0.03))
            {
                double t = xBoyunca ? d.X : d.Y, z = geo.Z(d.X, d.Y);
                double zl = AltKot(t - hk / 2, z), zr = AltKot(t + hk / 2, z);
                c.Dikdortgen(Katmanlar.Levha, t - bp / 2, 0, t + bp / 2, tp);
                c.Coklu(Katmanlar.Kolon, true, (t - hk / 2, tp), (t + hk / 2, tp), (t + hk / 2, zr), (t - hk / 2, zl));
                // 90° yazı tabandan sola doğru büyür: taban dikme yüzünden 3 cm + yazı yüksekliği uzakta (dikmenin içine girmez)
                c.Yazi(Katmanlar.KolonIsmi, t + hk / 2 + 0.03 + 0.10, tp + (z - tp) / 2, 10, $"{d.Etiket} h={d.Boy * 1000:0}", 90, 1);
            }
            // bu hattaki çaprazlar: ayaktan komşu dikmenin tepesine iki çubuk (genişlik profil eni)
            double cb = geo.CaprazP.B / 1000;
            var hatCap = geo.Caprazlar.Where(q => q.XBoyunca == xBoyunca && Math.Abs(q.C - sabit) < 0.03).OrderBy(q => q.T1).ToList();
            var etiketGoz = hatCap.Count > 0 ? hatCap[hatCap.Count / 2] : null;
            foreach (var cz in hatCap)
            {
                foreach (var (ta, za, tb, zb2) in cz.Cubuklar(g.CaprazTekli))
                {
                    double l = Math.Sqrt((tb - ta) * (tb - ta) + (zb2 - za) * (zb2 - za)), nx = -(zb2 - za) / l * cb / 2, nz = (tb - ta) / l * cb / 2;
                    // uçlar dikme yan yüzünde (düşey) kesilir: bant kenarlarının t = ta / tb düşeyleriyle kesişimi
                    double eg = (zb2 - za) / (tb - ta), dz = Math.Sqrt(nx * nx + nz * nz) * Math.Sqrt(1 + eg * eg);
                    c.Coklu(Katmanlar.Capraz, true, (ta, za + dz), (tb, zb2 + dz), (tb, zb2 - dz), (ta, za - dz));
                }
                if (ReferenceEquals(cz, etiketGoz))
                {
                    // etiket ilk çubuğun ortasına bağlanır, yazı çubuğun üstünde
                    var (qa, qza, qb, qzb) = cz.Cubuklar(g.CaprazTekli)[0];
                    double tm = (qa + qb) / 2, zm = (qza + qzb) / 2;
                    c.Poz(tm, zm, tm + 0.20, zm + 0.45, "Ç1", "ÇAPRAZ " + geo.CaprazP.Ad, 12);
                }
            }
            foreach (var (x, y) in geo.Mesnetler.Where(m => Math.Abs((xBoyunca ? m.Y : m.X) - sabit) < 0.03))
            {
                double t = xBoyunca ? x : y;
                c.Dikdortgen(Katmanlar.Levha, t - bp / 2, 0, t + bp / 2, tp);
            }
            var gl = xBoyunca ? geo.AksX : geo.AksY;
            double yb = -td - 0.95;
            var bk = BalonKati(gl);
            for (int i = 0; i < gl.Count; i++)
            {
                double e = bk[i] * BalonKayma;
                c.EksenCizgisi(Katmanlar.Aks, gl[i], yb - e, gl[i], -td - 0.10);
                c.Daire(Katmanlar.AksBalon, gl[i], yb - e - AksR, AksR);
                c.Yazi(Katmanlar.AksYazi, gl[i], yb - e - AksR, 20, xBoyunca ? (i + 1).ToString() : AksHarfi(i), 0, 1, true);
            }
            AksOlcuSirasi(c, gl, true, yb - AksR, yb - AksR + AksToplamIc, yb - AksR + AksAraIc);
            Kot(c, parS.Count + olkS.Count > 0 ? d0 + 0.05 : t0 - 0.35, 0, $"{KotYazi(kot0)} DÖŞEME ÜSTÜ");
            Kot(c, tMax, zMax + hm + ha + 0.45, $"{KotYazi(kot0 + zMax + geo.AsikUstuPay)} MAHYA (aşık üstü)", true);
            c.Cizgi(Katmanlar.KotCizgi, tMax, zMax, tMax, zMax + hm + ha + 0.45);
            if (zBant > 0.05) { Kot(c, tBant, zBant + hm + ha + 0.45, $"{KotYazi(kot0 + zBant)} PARAPET", tBant > (t0 + t1) / 2); c.Cizgi(Katmanlar.KotCizgi, tBant, zBant, tBant, zBant + hm + ha + 0.45); }
            c.Olcu(t1 + 0.85, 0, t1 + 0.85, zMax, -0.25, Cm(zMax), 10);
            string aks = xBoyunca ? AksHarfi(Math.Max(0, geo.AksY.IndexOf(sabit))) : (geo.AksX.IndexOf(sabit) + 1).ToString();
            c.Yazi(Katmanlar.Yazi, t0 - 0.6, yb - 2 * AksR - 0.25 - bk.DefaultIfEmpty().Max() * BalonKayma, 10, $"MEVCUT ÇATI DÖŞEMESİ  h = {g.DosemeKalinligi:0} mm   ·   eğim %{N(g.EgimYuzde, 1)} (α = {N(h.AlfaDerece, 1)}°)   ·   {aks} aksı   ·   aşık eksen aralığı {Cm(geo.AsikAraligiEgik)} cm", 0, 0);
            c.Baslik((t0 + t1) / 2, yb - 2 * AksR - 0.75 - bk.DefaultIfEmpty().Max() * BalonKayma, ad + " KESİTİ", "1:50", 20, Katmanlar.Baslik);
            return c;
        }

        // ------------------------------------------------------------------ perspektif (gerçek kesitli, gizli çizgiler kaldırılmış)
        private readonly record struct V3(double X, double Y, double Z)
        {
            public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static V3 operator *(V3 a, double k) => new(a.X * k, a.Y * k, a.Z * k);
        }

        /// <summary>
        /// ANSI33 beton taraması (dikdörtgen içinde): 45° çizgiler, sırayla düz ve kesikli; sp ardışık çizgiler arası dik uzaklık (çizim birimi).
        /// Desen sabit ızgaraya oturur, bitişik alanlarda kesintisiz görünür.
        /// </summary>
        private static void Ansi33(Cizim c, double x0, double y0, double x1, double y1, double sp)
        {
            if (x1 - x0 < 1e-9 || y1 - y0 < 1e-9 || sp <= 0) return;
            double d = sp * Math.Sqrt(2), H = y1 - y0;
            // çizgi: x − y = k  (y0'da x = k + y0)
            long i0 = (long)Math.Floor((x0 - y1) / d), i1 = (long)Math.Ceiling((x1 - y0) / d);
            for (long i = i0; i <= i1; i++)
            {
                double k = i * d, xa = k + y0, ya = y0, xb = k + y1, yb = y1;
                if (xa < x0) { ya += x0 - xa; xa = x0; }
                if (xb > x1) { yb -= xb - x1; xb = x1; }
                if (yb - ya < 1e-9 || xb - xa < 1e-9) continue;
                if (i % 2 == 0) c.Cizgi(Katmanlar.Tarama, xa, ya, xb, yb);
                else c.Kesikli(Katmanlar.Tarama, xa, ya, xb, yb, sp * 2 * c.S, sp * c.S);
            }
        }

        /// <summary>Basit çokgeni kulak kırpma ile üçgenlere böler (köşe indisleri).</summary>
        private static List<int[]> Ucgenle(List<(double X, double Y)> p)
        {
            var r = new List<int[]>(); int n = p.Count; if (n < 3) return r;
            double A = 0; for (int i = 0; i < n; i++) { var u = p[i]; var v = p[(i + 1) % n]; A += u.X * v.Y - v.X * u.Y; }
            var idx = Enumerable.Range(0, n).ToList(); if (A < 0) idx.Reverse();
            static double Cr((double X, double Y) a, (double X, double Y) b, (double X, double Y) c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
            for (int koruma = 0; idx.Count > 3 && koruma < 10000; koruma++)
            {
                bool kesti = false;
                for (int k = 0; k < idx.Count && !kesti; k++)
                {
                    int i0 = idx[(k - 1 + idx.Count) % idx.Count], i1 = idx[k], i2 = idx[(k + 1) % idx.Count];
                    var a = p[i0]; var b = p[i1]; var c = p[i2];
                    if (Cr(a, b, c) <= 1e-12) continue;
                    if (idx.Any(m => m != i0 && m != i1 && m != i2 && Cr(a, b, p[m]) > 1e-12 && Cr(b, c, p[m]) > 1e-12 && Cr(c, a, p[m]) > 1e-12)) continue;
                    r.Add(new[] { i0, i1, i2 }); idx.RemoveAt(k); kesti = true;
                }
                if (!kesti)
                {
                    int d = Enumerable.Range(0, idx.Count).FirstOrDefault(k => Math.Abs(Cr(p[idx[(k - 1 + idx.Count) % idx.Count]], p[idx[k]], p[idx[(k + 1) % idx.Count]])) <= 1e-12, -1);
                    if (d < 0) break; idx.RemoveAt(d);
                }
            }
            if (idx.Count == 3) r.Add(idx.ToArray());
            return r;
        }

        private sealed class Kutu3
        {
            public V3[] K = new V3[8];     // 0-3 başlangıç yüzü, 4-7 bitiş yüzü
            public Katman Katman;
        }

        private static Cizim Perspektif(CatiHesap h, bool gizliCizgi)
        {
            var c = new Cizim { S = 100 };
            var geo = h.Geo; var g = h.G; var yz = geo.Yuzey;
            double hm = geo.MertekP.H / 1000, bm = geo.MertekP.B / 1000, ha = geo.AsikP.H / 1000, ba = geo.AsikP.B / 1000;
            double hk = geo.KolonP.H / 1000, bp = g.TabanLevhaB / 1000, tp = g.TabanLevhaT / 1000;
            var kutular = new List<Kutu3>();
            // çatı yüzeyinin o noktadaki normali (aşık ve mertek kesitleri çatı düzlemine diktir)
            V3 Normal(double x, double y)
            {
                if (!yz.Icinde(x, y) || yz.OlukIcinde(x, y)) return new V3(0, 0, 1);
                var dz = yz.Uzaklik(x, y).Duzlem;
                double t = geo.TanAt(x, y);
                double gx = dz.Eksen == 'x' ? dz.Isaret * t : 0, gy = dz.Eksen == 'y' ? dz.Isaret * t : 0, l = Math.Sqrt(gx * gx + gy * gy + 1);
                return new V3(-gx / l, -gy / l, 1 / l);
            }
            // Çubuk kutusu: taban ekseni mertek alt yüzeyinde (+ normal·taban); uçlar kırım / dere hattındaysa o hat boyunca gönye kesilir
            // kose: planda gönye köşeleri (MertekKose sırası: baş +, son +, son −, baş −); verilirse uç yüzleri bu köşelerden geçer
            void Cubuk3(Katman k, Cubuk m, double w, double hh, double taban, bool duzlemde, bool gonye, (double X, double Y)[] planKose = null, bool[] kesik = null)
            {
                double l = m.PlanBoy; if (l < 1e-6) return;
                double ux = (m.X2 - m.X1) / l, uy = (m.Y2 - m.Y1) / l;
                var n = duzlemde ? Normal(m.X1 + ux * Math.Min(0.15, l / 3), m.Y1 + uy * Math.Min(0.15, l / 3)) : new V3(0, 0, 1);
                var (z1, z2) = geo.ZUc(m);
                var a = new V3(m.X1, m.Y1, z1) + n * taban; var b = new V3(m.X2, m.Y2, z2) + n * taban;
                var dir = new V3(ux, uy, (z2 - z1) / l);                    // planda birim ilerleme başına 3B ilerleme
                var wv = new V3(dir.Y * n.Z - dir.Z * n.Y, dir.Z * n.X - dir.X * n.Z, dir.X * n.Y - dir.Y * n.X);
                double wl = Math.Sqrt(wv.X * wv.X + wv.Y * wv.Y + wv.Z * wv.Z);
                if (wl < 1e-9) return;
                wv = wv * (w / wl);
                var hv = n * hh;
                var kose = new[] { wv * 0.5, wv * -0.5, wv * -0.5 + hv, wv * 0.5 + hv };
                var q = new Kutu3 { Katman = k };
                for (int uc = 0; uc < 2; uc++)
                {
                    double px = uc == 0 ? m.X1 : m.X2, py = uc == 0 ? m.Y1 : m.Y2;
                    var p0 = uc == 0 ? a : b;
                    Kirik kr = gonye ? yz.Kiriklar.FirstOrDefault(r => (r.Tur == KirikTuru.Kirim || r.Tur == KirikTuru.Dere) && UzakKirik(r, px, py) < 0.03) : null;
                    for (int i = 0; i < 4; i++)
                    {
                        double t = 0;
                        if (planKose != null && (kesik == null || kesik[uc]))
                        {
                            // uç yüzü, plandaki iki gönye köşesinden geçen düşey düzlem: dört köşe de bu düzleme oturur (üst köşeler çatı
                            // normali yönünde kaydığından tek tek çözülür; yoksa taşıyıcı yüzüyle arada boşluk kalır)
                            var pa = planKose[uc == 0 ? 3 : 2]; var pb = planKose[uc == 0 ? 0 : 1];
                            double lx = pb.X - pa.X, ly = pb.Y - pa.Y, ll = Math.Sqrt(lx * lx + ly * ly);
                            var o0 = p0 + kose[i];
                            if (ll < 1e-9) t = (pa.X - px) * ux + (pa.Y - py) * uy;
                            else if (taban > 1e-9 && duzlemde)
                            {
                                // aşık seviyesi (mertek üstünde, çatı normali yönünde taban kadar kaymış): taşıyıcı aşığın yüzü de aynı kaymayla
                                // ve çatıya dik durur; uç, plandaki yüz çizgisinden geçen ve çatı normalini içeren düzlemde kesilir (birbirine binmez)
                                var P = new V3(pa.X, pa.Y, geo.Z(pa.X, pa.Y)) + n * taban;
                                var N = new V3(ly * n.Z, -lx * n.Z, lx * n.Y - ly * n.X);
                                double pd = N.X * dir.X + N.Y * dir.Y + N.Z * dir.Z;
                                t = Math.Abs(pd) < 1e-12 ? 0 : -(N.X * (o0.X - P.X) + N.Y * (o0.Y - P.Y) + N.Z * (o0.Z - P.Z)) / pd;
                            }
                            else
                            {
                                double nlx = -ly / ll, nly = lx / ll, payda = ux * nlx + uy * nly;
                                t = Math.Abs(payda) < 1e-9 ? 0 : -((o0.X - pa.X) * nlx + (o0.Y - pa.Y) * nly) / payda;
                            }
                        }
                        else if (kr != null)
                        {
                            double kx = kr.X2 - kr.X1, ky = kr.Y2 - kr.Y1, payda = ux * ky - uy * kx;
                            var o = n * taban + kose[i];                                       // eksen ucundan köşeye plan ötelemesi (taban kayması dahil)
                            if (Math.Abs(payda) > 1e-9) t = -(o.X * ky - o.Y * kx) / payda;        // köşe, kırık hattından geçen düşey düzlemde
                        }
                        q.K[uc * 4 + i] = p0 + kose[i] + dir * t;
                    }
                }
                kutular.Add(q);
            }
            V3[] Dikme3(double x, double y, double z0, double w, bool egikUst, double z1)
            {
                double r = w / 2;
                var kk = new[] { (x - r, y - r), (x + r, y - r), (x + r, y + r), (x - r, y + r) };
                var v = new V3[8];
                for (int i = 0; i < 4; i++)
                {
                    v[i] = new V3(kk[i].Item1, kk[i].Item2, z0);
                    // dikme üstü mertek alt yüzünü izler (mertek açısında kesim)
                    double zt = egikUst && yz.Icinde(kk[i].Item1, kk[i].Item2) && !yz.OlukIcinde(kk[i].Item1, kk[i].Item2) ? geo.Z(kk[i].Item1, kk[i].Item2) : z1;
                    v[4 + i] = new V3(kk[i].Item1, kk[i].Item2, Math.Max(zt, z0 + 0.01));
                }
                return v;
            }
            foreach (var d in geo.Dikmeler)
            {
                kutular.Add(new Kutu3 { Katman = Katmanlar.Levha, K = Dikme3(d.X, d.Y, 0, bp, false, tp) });
                // mahya / kırım / dere altındaki dikmenin üstü kiriş tabanında yatay; mertek altındakiler mertek eğiminde
                bool kirisAlti = geo.Mertekler.Any(m => m.Tur != CubukTuru.Mertek && Geometri.UzakCubuk(m, d.X, d.Y) < 0.03);
                kutular.Add(new Kutu3 { Katman = Katmanlar.Kolon, K = Dikme3(d.X, d.Y, tp, hk, !kirisAlti, geo.Z(d.X, d.Y)) });
            }
            foreach (var (x, y) in geo.Mesnetler) kutular.Add(new Kutu3 { Katman = Katmanlar.Levha, K = Dikme3(x, y, 0, bp, false, tp) });
            foreach (var m in geo.Mertekler) Cubuk3(Katmanlar.Mertek, m, bm, hm, 0, m.Tur == CubukTuru.Mertek, false, MertekKose(m, bm, geo));   // uçlar planla aynı gönyede
            var asikSev3 = geo.Asiklar.Concat(geo.Cerceveler.Where(q => q.Tur == CubukTuru.Asik)).ToList();
            foreach (var a in geo.Asiklar) { var sk = SeviyeKose(a, ba, geo, asikSev3, _ => ba); Cubuk3(Katmanlar.Asik, a, ba, ha, hm, true, true, sk.Kose, sk.Kesik); }
            // delik çerçeveleri ve baca / hacim kutusu (çatının 0,6 m üstüne kadar)
            foreach (var q in geo.Cerceveler)
            {
                if (q.Tur == CubukTuru.Mertek) { Cubuk3(Katmanlar.Mertek, q, bm, hm, 0, true, false); continue; }
                var sk = SeviyeKose(q, ba, geo, asikSev3, _ => ba);
                Cubuk3(Katmanlar.Asik, q, ba, ha, hm, true, false, sk.Kose, sk.Kesik);
            }
            foreach (var d in geo.DelikNesneleri)
            {
                double zt = Math.Max(geo.Z((d.X0 + d.X1) / 2, (d.Y0 + d.Y1) / 2), 0) + 0.6;
                var q = new Kutu3 { Katman = Katmanlar.Beton };
                var kk = new[] { (d.X0, d.Y0), (d.X1, d.Y0), (d.X1, d.Y1), (d.X0, d.Y1) };
                for (int i = 0; i < 4; i++) { q.K[i] = new V3(kk[i].Item1, kk[i].Item2, 0); q.K[4 + i] = new V3(kk[i].Item1, kk[i].Item2, zt); }
                kutular.Add(q);
            }
            // çaprazlar: kare kesitli kutu, düşey düzlemde
            double cw = geo.CaprazP.B / 1000;
            foreach (var cz in geo.Caprazlar)
            {
                var (x1, y1) = cz.P(cz.T1); var (x2, y2) = cz.P(cz.T2);
                foreach (var (pa, pb) in cz.Cubuklar(h.G.CaprazTekli).Select(q => { var (ax, ay) = cz.P(q.Ta); var (bx, by) = cz.P(q.Tb); return (new V3(ax, ay, q.Za), new V3(bx, by, q.Zb)); }))
                {
                    var d = new V3(pb.X - pa.X, pb.Y - pa.Y, pb.Z - pa.Z);
                    double dl = Math.Sqrt(d.X * d.X + d.Y * d.Y + d.Z * d.Z); if (dl < 1e-6) continue;
                    double hx = cz.XBoyunca ? 0 : 1, hy = cz.XBoyunca ? 1 : 0;            // düzleme dik yatay
                    var s1 = new V3(hx, hy, 0) * (cw / 2);
                    var s2 = new V3(d.Y * 0 - d.Z * hy, d.Z * hx - d.X * 0, d.X * hy - d.Y * hx) * (cw / 2 / dl);
                    var kose = new[] { s1 + s2, s1 * -1 + s2, s1 * -1 + s2 * -1, s1 + s2 * -1 };
                    var q = new Kutu3 { Katman = Katmanlar.Capraz };
                    // uçlar dikme yan yüzünde düşey kesilir: köşe, hat doğrultusundaki yüz düzlemine kaydırılır
                    double hu = cz.XBoyunca ? 1 : 0, hv = cz.XBoyunca ? 0 : 1, du = (d.X * hu + d.Y * hv) / dl;
                    for (int i = 0; i < 4; i++)
                    {
                        double ku = kose[i].X * hu + kose[i].Y * hv, t = Math.Abs(du) > 1e-6 ? -ku / du : 0;
                        var kd = d * (t / dl);
                        q.K[i] = pa + kose[i] + kd; q.K[4 + i] = pb + kose[i] + kd;
                    }
                    kutular.Add(q);
                }
            }

            // parapet duvarı (iç ve dış yüz çizgileri köşe köşe eşleşiyorsa kenar kenar kutu) ve sac oluğun çatı yanı yüzü (gizlemeye katılır)
            var parY = Yollar(g.Parapetler); var olkY = Yollar(g.Oluklar);
            double hpar3 = ParapetYuksekligi(h); if (hpar3 <= 0 && parY.Count > 0) hpar3 = geo.Z0 + geo.AsikUstuPay + 0.10;
            // parça parapet yüksekliği: çizginin içine yazılmış kot; yoksa genel
            double HPi(int i)
            {
                var kl = g.ParapetKotlari ?? new();
                if (i < kl.Count && kl[i]?.Length >= 1 && kl[i][0] > g.BinaYuksekligi + 0.05) return kl[i][0] - g.BinaYuksekligi;
                return hpar3;
            }
            var parapetCizgi = new List<(V3 A, V3 B)>();
            var prizmaYuz = new List<V3[]>(); var prizmaKenar = new List<(Katman K, V3 A, V3 B)>();
            // kapalı çokgen prizması (z0–z1): yan, üst ve alt yüzler gizlemeye katılır; doğrusal ara noktalarda düşey çizgi yok
            void Prizma(List<(double X, double Y)> cg0, double z0, double z1, Katman k)
            {
                var cg = cg0.ToList();
                if (cg.Count > 3 && Math.Abs(cg[0].X - cg[^1].X) + Math.Abs(cg[0].Y - cg[^1].Y) < 1e-6) cg.RemoveAt(cg.Count - 1);
                int n = cg.Count; if (n < 3 || z1 - z0 < 1e-6) return;
                for (int i = 0; i < n; i++)
                {
                    var a = cg[i]; var b = cg[(i + 1) % n]; var o = cg[(i - 1 + n) % n];
                    var a0 = new V3(a.X, a.Y, z0); var b0 = new V3(b.X, b.Y, z0); var a1 = new V3(a.X, a.Y, z1); var b1 = new V3(b.X, b.Y, z1);
                    prizmaYuz.Add(new[] { a0, b0, b1 }); prizmaYuz.Add(new[] { a0, b1, a1 });
                    prizmaKenar.Add((k, a0, b0)); prizmaKenar.Add((k, a1, b1));
                    double cr = (a.X - o.X) * (b.Y - a.Y) - (a.Y - o.Y) * (b.X - a.X);
                    double ll = Math.Sqrt((a.X - o.X) * (a.X - o.X) + (a.Y - o.Y) * (a.Y - o.Y)) * Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
                    if (ll > 1e-12 && Math.Abs(cr) / ll > 0.02) prizmaKenar.Add((k, a0, a1));
                }
                foreach (var t in Ucgenle(cg))
                {
                    prizmaYuz.Add(t.Select(j => new V3(cg[j].X, cg[j].Y, z1)).ToArray());
                    prizmaYuz.Add(t.Select(j => new V3(cg[j].X, cg[j].Y, z0)).ToArray());
                }
            }
            for (int i = 0; i < parY.Count; i++)
            {
                var p1 = parY[i];
                // iç ve dış yüz çifti: biri ötekini tümüyle içerir (yan yana parça parapetler çift sayılmaz)
                var p2 = parY.Where((q, j) => j != i && q.Count == p1.Count && (q.All(v => KatmanliCati.IcindeMi(p1, v.X, v.Y)) || p1.All(v => KatmanliCati.IcindeMi(q, v.X, v.Y))))
                             .OrderBy(q => q.Min(v => Math.Abs(v.X - p1[0].X) + Math.Abs(v.Y - p1[0].Y))).FirstOrDefault();
                if (p2 != null && i < parY.IndexOf(p2))
                {
                    double hq = Math.Max(HPi(i), HPi(parY.IndexOf(p2)));
                    int k0 = Enumerable.Range(0, p2.Count).OrderBy(j => Math.Abs(p2[j].X - p1[0].X) + Math.Abs(p2[j].Y - p1[0].Y)).First();
                    bool ayniYon = Math.Abs(p2[(k0 + 1) % p2.Count].X - p1[1].X) + Math.Abs(p2[(k0 + 1) % p2.Count].Y - p1[1].Y) < Math.Abs(p2[(k0 - 1 + p2.Count) % p2.Count].X - p1[1].X) + Math.Abs(p2[(k0 - 1 + p2.Count) % p2.Count].Y - p1[1].Y);
                    (double X, double Y) Es(int j) => p2[((ayniYon ? k0 + j : k0 - j) % p2.Count + p2.Count) % p2.Count];
                    for (int j = 0; j < p1.Count; j++)
                    {
                        var a1 = p1[j]; var b1 = p1[(j + 1) % p1.Count]; var a2 = Es(j); var b2 = Es(j + 1);
                        var q = new Kutu3 { Katman = Katmanlar.Parapet };
                        var taban = new[] { a1, b1, b2, a2 };
                        for (int m = 0; m < 4; m++) { q.K[m] = new V3(taban[m].X, taban[m].Y, 0); q.K[4 + m] = new V3(taban[m].X, taban[m].Y, hq); }
                        kutular.Add(q);
                    }
                }
                else if (p2 == null) Prizma(p1, 0, HPi(i), Katmanlar.Parapet);   // tek çizgi = parapet parçasının kendisi (kendi yüksekliğinde katı)
            }
            // sac oluk: taban sacı döşeme üstünde; çatı yanı yüzü mertek ucunun 2 cm önünde aşık üstü kotuna çıkar ve flanşla aşığa döner;
            // parapet yanı yüzü parapet iç yüzünde aşık üstünün 10 cm üstünde biter
            double zOluk = geo.Z0 + geo.AsikUstuPay, xfl = OlukFlans(geo) / 1000;
            bool ParapetUstunde((double X, double Y) a, (double X, double Y) b) => parY.Any(p => p.Select((v, j) => (v, w: p[(j + 1) % p.Count])).Any(e =>
                Geometri.UzakCubuk(new Cubuk(e.v.X, e.v.Y, e.w.X, e.w.Y, CubukTuru.Mertek, 0), (a.X + b.X) / 2, (a.Y + b.Y) / 2) < 0.02));
            foreach (var p in olkY)
            {
                double zs = OlukSap / 1000;
                Prizma(p, 0, zs, Katmanlar.Beton);                 // düzeltme şapı
                Prizma(p, zs, zs + 0.006, Katmanlar.Oluk);
                for (int j = 0; j < p.Count; j++)
                {
                    var a = p[j]; var b = p[(j + 1) % p.Count];
                    double ex = b.X - a.X, ey = b.Y - a.Y, el = Math.Sqrt(ex * ex + ey * ey); if (el < 1e-6) continue;
                    double nx = -ey / el, ny = ex / el;
                    if (!KatmanliCati.IcindeMi(p, (a.X + b.X) / 2 + nx * 0.01, (a.Y + b.Y) / 2 + ny * 0.01)) { nx = -nx; ny = -ny; }   // oluğun içine doğru
                    List<(double X, double Y)> Serit2(double d0, double d1) => new() { (a.X + nx * d0, a.Y + ny * d0), (b.X + nx * d0, b.Y + ny * d0), (b.X + nx * d1, b.Y + ny * d1), (a.X + nx * d1, a.Y + ny * d1) };
                    if (ParapetUstunde(a, b)) Prizma(Serit2(0.002, 0.008), zs, zOluk + OlukParapetPay / 1000, Katmanlar.Oluk);
                    else
                    {
                        Prizma(Serit2(0.020, 0.026), zs, zOluk, Katmanlar.Oluk);
                        Prizma(Serit2(0.026 - xfl, 0.026), zOluk, zOluk + 0.006, Katmanlar.Oluk);   // flanş, ilk aşığa
                    }
                }
            }

            // izdüşüm: ekran (u, v) ve derinlik (büyük = uzak)
            double c30 = Math.Cos(Math.PI / 6);
            (double U, double V, double T) Pr(V3 p) => ((p.X - p.Y) * c30, (p.X + p.Y) * 0.5 + p.Z, p.X + p.Y - p.Z);
            var kenar = new[] { (0, 1), (1, 2), (2, 3), (3, 0), (4, 5), (5, 6), (6, 7), (7, 4), (0, 4), (1, 5), (2, 6), (3, 7) };
            var yuz = new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 } };
            var cizgiler = new List<(Katman K, (double U, double V, double T) A, (double U, double V, double T) B)>();
            foreach (var q in kutular)
            {
                var pr = q.K.Select(Pr).ToArray();
                foreach (var (i, j) in kenar) cizgiler.Add((q.Katman, pr[i], pr[j]));
            }
            foreach (var (a, b) in parapetCizgi) cizgiler.Add((Katmanlar.Parapet, Pr(a), Pr(b)));
            foreach (var (k, a, b) in prizmaKenar) cizgiler.Add((k, Pr(a), Pr(b)));
            // döşeme: çizimdeki döşeme sınırı (yoksa saçak çokgeni); üst kenar tümüyle, alt kenar ve köşe düşeyleri yalnız bakan yüzlerde
            var dosY = (g.Dosemeler ?? new()).Select(y => y.Where(p => p?.Length >= 2).Select(p => (p[0], p[1])).ToList()).Where(y => y.Count >= 3).ToList();
            foreach (var y in dosY) if (Math.Abs(y[0].Item1 - y[^1].Item1) < 1e-6 && Math.Abs(y[0].Item2 - y[^1].Item2) < 1e-6) y.RemoveAt(y.Count - 1);
            var dosCg = dosY.Count > 0 ? dosY : yz.Cokgenler.Select(cg => cg.Select(p => (p.X, p.Y)).ToList()).ToList();
            double tdm = g.DosemeKalinligi / 1000;
            foreach (var cg in dosCg)
            {
                double alan = 0; for (int i = 0; i < cg.Count; i++) { var a = cg[i]; var b = cg[(i + 1) % cg.Count]; alan += a.Item1 * b.Item2 - b.Item1 * a.Item2; }
                var bakan = new bool[cg.Count];
                for (int i = 0; i < cg.Count; i++)
                {
                    var a = cg[i]; var b = cg[(i + 1) % cg.Count];
                    double ex = b.Item1 - a.Item1, ey = b.Item2 - a.Item2, nx = alan > 0 ? ey : -ey, ny = alan > 0 ? -ex : ex;
                    bakan[i] = nx + ny < -1e-9;      // izleyici (−x, −y) yönünde
                    cizgiler.Add((Katmanlar.Beton, Pr(new V3(a.Item1, a.Item2, 0)), Pr(new V3(b.Item1, b.Item2, 0))));
                    if (bakan[i]) cizgiler.Add((Katmanlar.Beton, Pr(new V3(a.Item1, a.Item2, -tdm)), Pr(new V3(b.Item1, b.Item2, -tdm))));
                }
                for (int i = 0; i < cg.Count; i++)
                    if (bakan[i] || bakan[(i - 1 + cg.Count) % cg.Count]) { var a = cg[i]; cizgiler.Add((Katmanlar.Beton, Pr(new V3(a.Item1, a.Item2, 0)), Pr(new V3(a.Item1, a.Item2, -tdm)))); }
            }
            if (!gizliCizgi)
            {
                foreach (var (k, a, b) in cizgiler) c.Cizgi(k, a.U, a.V, b.U, b.V);
            }
            else
            {
                // yüzler: eğik kesimli uçlarda dörtgen düzlemsel olmayabilir → iki üçgene bölünür
                var yuzler = new List<((double U, double V, double T)[] P, double U0, double V0, double U1, double V1, double A, double B, double C)>();
                void YuzEkle((double U, double V, double T)[] pp)
                {
                    double alan = 0;
                    for (int i = 0; i < pp.Length; i++) { var a = pp[i]; var b = pp[(i + 1) % pp.Length]; alan += a.U * b.V - b.U * a.V; }
                    if (Math.Abs(alan) < 1e-7) return;      // yandan görünen yüz
                    if (alan < 0) Array.Reverse(pp);
                    double u1 = pp[1].U - pp[0].U, v1 = pp[1].V - pp[0].V, t1 = pp[1].T - pp[0].T, u2 = pp[2].U - pp[0].U, v2 = pp[2].V - pp[0].V, t2 = pp[2].T - pp[0].T;
                    double det = u1 * v2 - u2 * v1;
                    if (Math.Abs(det) < 1e-12) return;
                    double A = (t1 * v2 - t2 * v1) / det, B = (u1 * t2 - u2 * t1) / det, C = pp[0].T - A * pp[0].U - B * pp[0].V;
                    yuzler.Add((pp, pp.Min(q2 => q2.U), pp.Min(q2 => q2.V), pp.Max(q2 => q2.U), pp.Max(q2 => q2.V), A, B, C));
                }
                foreach (var q in kutular)
                {
                    var pr = q.K.Select(Pr).ToArray();
                    foreach (var f in yuz)
                    {
                        YuzEkle(new[] { pr[f[0]], pr[f[1]], pr[f[2]] });
                        YuzEkle(new[] { pr[f[0]], pr[f[2]], pr[f[3]] });
                    }
                }
                foreach (var t in prizmaYuz) YuzEkle(t.Select(Pr).ToArray());
                double hucre = 1.5;
                var izgara = new Dictionary<(int, int), List<int>>();
                for (int fi = 0; fi < yuzler.Count; fi++)
                {
                    var f = yuzler[fi];
                    var set = new HashSet<(int, int)>();
                    double uzun = Math.Max(f.U1 - f.U0, f.V1 - f.V0);
                    int n = Math.Max(1, (int)Math.Ceiling(uzun / (hucre * 0.5)));
                    for (int e = 0; e < 3; e++)
                    {
                        var pa = f.P[e]; var pb = f.P[(e + 1) % 3];
                        for (int i = 0; i <= n; i++)
                        {
                            double t = (double)i / n;
                            set.Add(((int)Math.Floor((pa.U + (pb.U - pa.U) * t) / hucre), (int)Math.Floor((pa.V + (pb.V - pa.V) * t) / hucre)));
                        }
                    }
                    foreach (var hc in set) { if (!izgara.TryGetValue(hc, out var l)) izgara[hc] = l = new List<int>(); l.Add(fi); }
                }
                const double eps = 0.004;
                var aday = new HashSet<int>();
                foreach (var (k, a, b) in cizgiler)
                {
                    double du = b.U - a.U, dv = b.V - a.V, dt = b.T - a.T, boy = Math.Sqrt(du * du + dv * dv);
                    if (boy < 1e-6) continue;
                    aday.Clear();
                    int ns = Math.Max(1, (int)Math.Ceiling(boy / (hucre * 0.5)));
                    for (int i = 0; i <= ns; i++)
                    {
                        double t = (double)i / ns; int cu = (int)Math.Floor((a.U + du * t) / hucre), cv = (int)Math.Floor((a.V + dv * t) / hucre);
                        for (int ii = -1; ii <= 1; ii++) for (int jj = -1; jj <= 1; jj++) if (izgara.TryGetValue((cu + ii, cv + jj), out var l)) foreach (var fi in l) aday.Add(fi);
                    }
                    double u0 = Math.Min(a.U, b.U), u1 = Math.Max(a.U, b.U), v0 = Math.Min(a.V, b.V), v1 = Math.Max(a.V, b.V);
                    var gizli = new List<(double, double)>();
                    foreach (var fi in aday)
                    {
                        var f = yuzler[fi];
                        if (f.U1 < u0 || f.U0 > u1 || f.V1 < v0 || f.V0 > v1) continue;
                        double ta = 0, tb = 1; bool dis = false;
                        for (int i = 0; i < f.P.Length && !dis; i++)
                        {
                            var p = f.P[i]; var q = f.P[(i + 1) % f.P.Length];
                            double ex = q.U - p.U, ey = q.V - p.V;
                            double s0 = ex * (a.V - p.V) - ey * (a.U - p.U), sd = ex * dv - ey * du;     // içeride: s ≥ 0
                            if (Math.Abs(sd) < 1e-12) { if (s0 < 0) dis = true; continue; }
                            double tc = -s0 / sd;
                            if (sd > 0) ta = Math.Max(ta, tc); else tb = Math.Min(tb, tc);
                            if (tb - ta < 1e-6) dis = true;
                        }
                        if (dis) continue;
                        double F(double t) => (a.T + dt * t) - (f.A * (a.U + du * t) + f.B * (a.V + dv * t) + f.C);
                        double fa = F(ta), fb = F(tb);
                        if (fa <= eps && fb <= eps) continue;
                        if (fa > eps && fb > eps) { gizli.Add((ta, tb)); continue; }
                        double tk = ta + (eps - fa) * (tb - ta) / (fb - fa);
                        if (fa > eps) gizli.Add((ta, tk)); else gizli.Add((tk, tb));
                    }
                    gizli.Sort();
                    double son = 0;
                    foreach (var (ga, gb) in gizli)
                    {
                        if (ga - son > 1e-4 && (ga - son) * boy > 0.004) c.Cizgi(k, a.U + du * son, a.V + dv * son, a.U + du * ga, a.V + dv * ga);
                        son = Math.Max(son, gb);
                    }
                    if (1 - son > 1e-4 && (1 - son) * boy > 0.004) c.Cizgi(k, a.U + du * son, a.V + dv * son, b.U, b.V);
                }
            }
            var sn0 = c.Sinir();
            c.Ox = 0; c.Oy = 0; c.S = 1;
            // büyük çatılarda perspektif 4500 cm'lik paftaya sığsın: en küçük uygun standart ölçek (yükseklik ≤ 2100 cm, genişlik ≤ plan genişliği)
            double pw = sn0.X1 - sn0.X0, ph = sn0.Y1 - sn0.Y0;
            double sinirW = Math.Max(2500, (geo.GX.Max() - geo.GX.Min()) * 100 + 500), sinirH = 2100;
            int[] olcekler = { 50, 75, 100, 125, 150, 200, 250, 300, 400, 500 };
            int olc = olcekler.FirstOrDefault(d => pw * 50 / d <= sinirW && ph * 50 / d <= sinirH);
            if (olc == 0) olc = olcekler[^1];
            if (olc != 50) { c.Olcekle(50.0 / olc); sn0 = c.Sinir(); }
            c.Baslik((sn0.X0 + sn0.X1) / 2, sn0.Y0 - 70, "PERSPEKTİF (ÖLÇEKSİZ)", null);   // izometride boylar kısalır: ölçek yazılmaz
            return c;
        }

        /// <summary>Planda üstte kalan elemanların (engeller: dışbükey çokgenler) altında kalan kısımları atarak çokgenin kenarlarını çizer.</summary>
        private static void GorunenCiz(Cizim c, Katman k, (double X, double Y)[] p, List<((double X, double Y)[] P, double X0, double Y0, double X1, double Y1)> engel)
        {
            for (int e = 0; e < p.Length; e++)
            {
                var a = p[e]; var b = p[(e + 1) % p.Length];
                double dx = b.X - a.X, dy = b.Y - a.Y, boy = Math.Sqrt(dx * dx + dy * dy);
                if (boy < 1e-6) continue;
                double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
                var gizli = new List<(double, double)>();
                foreach (var en in engel)
                {
                    if (en.X1 < x0 || en.X0 > x1 || en.Y1 < y0 || en.Y0 > y1) continue;
                    double ta = 0, tb = 1; bool dis = false;
                    for (int i = 0; i < en.P.Length && !dis; i++)
                    {
                        var q = en.P[i]; var r = en.P[(i + 1) % en.P.Length];
                        double ex = r.X - q.X, ey = r.Y - q.Y;
                        double s0 = ex * (a.Y - q.Y) - ey * (a.X - q.X), sd = ex * dy - ey * dx;
                        if (Math.Abs(sd) < 1e-12) { if (s0 < -1e-7) dis = true; continue; }
                        double tc = -s0 / sd;
                        if (sd > 0) ta = Math.Max(ta, tc); else tb = Math.Min(tb, tc);
                        if (tb - ta < 1e-6) dis = true;
                    }
                    if (!dis) gizli.Add((ta, tb));
                }
                gizli.Sort();
                double son = 0;
                foreach (var (ga, gb) in gizli)
                {
                    if ((ga - son) * boy > 0.004) c.Cizgi(k, a.X + dx * son, a.Y + dy * son, a.X + dx * ga, a.Y + dy * ga);
                    son = Math.Max(son, gb);
                }
                if ((1 - son) * boy > 0.004) c.Cizgi(k, a.X + dx * son, a.Y + dy * son, b.X, b.Y);
            }
        }

        private static ((double X, double Y)[] P, double X0, double Y0, double X1, double Y1) Engel((double X, double Y)[] p)
        {
            double alan = 0;
            for (int i = 0; i < p.Length; i++) { var a = p[i]; var b = p[(i + 1) % p.Length]; alan += a.X * b.Y - b.X * a.Y; }
            if (alan < 0) p = p.Reverse().ToArray();
            return (p, p.Min(q => q.X), p.Min(q => q.Y), p.Max(q => q.X), p.Max(q => q.Y));
        }

        // ------------------------------------------------------------------ birleşim detayları (1:10)
        private static Cizim Detaylar(CatiHesap h)
        {
            var c = new Cizim(); var parca = new List<(Cizim C, string Ad)>();
            var geo = h.Geo; var g = h.G;
            const double S = 0.5; // mm → cm, 1:10 (1:50 paftada 5 kat)
            double bp = g.TabanLevhaB, tp = g.TabanLevhaT, s = g.AnkrajAraligi, d = g.AnkrajCapi, hef = g.AnkrajDerinligi;
            double hk = geo.KolonP.H, bk = geo.KolonP.B, tk = geo.KolonP.T;
            double hm = geo.MertekP.H, bm = geo.MertekP.B, tm = geo.MertekP.T, ha = geo.AsikP.H, ba = geo.AsikP.B, ta = geo.AsikP.T;
            double bc = geo.BaslikLevhaB, tc = Geometri.BaslikLevhaT;
            string a = $"a={g.KaynakA:0}";

            // a) kolon ayağı kesiti
            c.S = S; c.Ox = 0; c.Oy = 0;
            double tabanAlt = -g.DosemeKalinligi;
            c.Cizgi(Katmanlar.Beton, -bp, 0, bp, 0);
            c.Cizgi(Katmanlar.Beton, -bp, tabanAlt, bp, tabanAlt);
            Ansi33(c, -bp, tabanAlt, bp, 0, 12);
            c.Dikdortgen(Katmanlar.Levha, -bp / 2, 0, bp / 2, tp);
            double kolUst = tp + 320;
            c.Coklu(Katmanlar.Kolon, false, (-hk / 2, kolUst), (-hk / 2, tp), (hk / 2, tp), (hk / 2, kolUst));
            c.Cizgi(Katmanlar.Kolon, -hk / 2 + tk, tp, -hk / 2 + tk, kolUst); c.Cizgi(Katmanlar.Kolon, hk / 2 - tk, tp, hk / 2 - tk, kolUst);
            KirikCizgi(c, -hk / 2 - 10, kolUst, hk / 2 + 10, kolUst);
            foreach (var sx in new[] { -1.0, 1.0 })
            {
                double x = sx * s / 2;
                c.Dikdortgen(Katmanlar.Ankraj, x - d / 2, -hef, x + d / 2, tp + 2.2 * d);
                c.Dikdortgen(Katmanlar.Ankraj, x - d, tp, x + d, tp + 0.2 * d);         // rondela
                c.Dikdortgen(Katmanlar.Ankraj, x - d, tp + 0.2 * d, x + d, tp + 0.4 * d); // ikinci rondela
                c.Dikdortgen(Katmanlar.Ankraj, x - 0.9 * d, tp + 0.4 * d, x + 0.9 * d, tp + 1.2 * d); // somun
                KaynakUcgeni(c, sx * hk / 2, tp, sx);
            }
            // ölçü sıraları yazı boyunun iki katı aralıklı (yazılar üst üste binmesin)
            c.Olcu(-s / 2, 0, s / 2, 0, -(g.DosemeKalinligi * 0.25 + 18), s.ToString("0"), 10);
            c.Olcu(-bp / 2, 0, bp / 2, 0, -(g.DosemeKalinligi * 0.25 + 48), bp.ToString("0"), 10);
            c.Olcu(s / 2, -hef, s / 2, 0, -bp / 2 + s / 2 - 50, $"hef={hef:0}", 10);
            c.Etiket(bp / 2 - 10, tp / 2, bp / 2 + 60, tp + 80, $"P1 #{bp:0}x{tp:0}-{bp:0}", 12);
            c.Etiket(s / 2, tp + 1.2 * d, s / 2 + 80, tp + 150, $"4 M{d:0} {g.AnkrajSinifi} {(g.KimyasalAnkraj ? "KİMYASAL " : "")}ANKRAJ", 12);
            c.Etiket(hk / 2, tp + 3, hk / 2 + 60, tp + 220, $"KÖŞE KAYNAĞI {a} (çevre)", 12);
            c.Etiket(0, kolUst - 40, -hk / 2 - 60, kolUst + 20, $"{geo.KolonP.Ad}", 12);
            parca.Add((c, "KOLON AYAĞI")); c = new Cizim { S = S };

            // b) taban levhası planı
            double py = (tp + 160);
            c.Dikdortgen(Katmanlar.Levha, -bp / 2, py - bp / 2, bp / 2, py + bp / 2);
            c.Dikdortgen(Katmanlar.Kolon, -hk / 2, py - bk / 2, hk / 2, py + bk / 2);
            c.Dikdortgen(Katmanlar.Kolon, -hk / 2 + tk, py - bk / 2 + tk, hk / 2 - tk, py + bk / 2 - tk);
            foreach (var (dx, dy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                c.Daire(Katmanlar.Ankraj, dx * s / 2, py + dy * s / 2, (d + 2) / 2);
                c.Cizgi(Katmanlar.Ankraj, dx * s / 2 - d, py + dy * s / 2, dx * s / 2 + d, py + dy * s / 2);
                c.Cizgi(Katmanlar.Ankraj, dx * s / 2, py + dy * s / 2 - d, dx * s / 2, py + dy * s / 2 + d);
            }
            double ke = (bp - s) / 2;
            c.Olcu(-bp / 2, py + bp / 2, -s / 2, py + bp / 2, 30, ke.ToString("0"), 10);
            c.Olcu(-s / 2, py + bp / 2, s / 2, py + bp / 2, 30, s.ToString("0"), 10);
            c.Olcu(s / 2, py + bp / 2, bp / 2, py + bp / 2, 30, ke.ToString("0"), 10);
            c.Olcu(bp / 2, py - bp / 2, bp / 2, py - s / 2, -40, ke.ToString("0"), 10);
            c.Olcu(bp / 2, py - s / 2, bp / 2, py + s / 2, -40, s.ToString("0"), 10);
            c.Olcu(bp / 2, py + s / 2, bp / 2, py + bp / 2, -40, ke.ToString("0"), 10);
            c.Yazi(Katmanlar.Yazi, 0, py - bp / 2 - 40, 12, $"P1 #{bp:0}x{tp:0}-{bp:0}  ·  delik Ø{d + 2:0}", 0, 1);
            parca.Add((c, "TABAN LEVHASI"));
            // ankraj vidası (saplama) detayı, 1:2 — merdiven ve platformla ortak çizici
            { string hrc = g.KimyasalAnkraj ? "Kimyasal ankraj harcı" : null; parca.Add((AnkrajVidaDetayi.Ciz(d, hef, tp, g.AnkrajSinifi, hrc, Cizim.OlcuDetay, 10, AnkrajVidaDetayi.Notlar(d, hef, tp, g.AnkrajSinifi, hrc, 0, null)), "ANKRAJ VİDASI")); }
            c = new Cizim { S = S };

            // c) kolon başlığı – mertek birleşimi
            double kb = 0, kt = 260;
            c.Coklu(Katmanlar.Kolon, false, (-hk / 2, kb), (-hk / 2, kt), (hk / 2, kt), (hk / 2, kb));
            KirikCizgi(c, -hk / 2 - 10, kb, hk / 2 + 10, kb);
            c.Dikdortgen(Katmanlar.Levha, -bc / 2, kt, bc / 2, kt + tc);
            double ml = Math.Max(bc + 260, 420);
            c.Dikdortgen(Katmanlar.Mertek, -ml / 2, kt + tc, ml / 2, kt + tc + hm);
            c.Cizgi(Katmanlar.Gizli, -ml / 2, kt + tc + tm, ml / 2, kt + tc + tm);
            c.Cizgi(Katmanlar.Gizli, -ml / 2, kt + tc + hm - tm, ml / 2, kt + tc + hm - tm);
            KirikCizgiDik(c, -ml / 2, kt + tc - 10, kt + tc + hm + 10); KirikCizgiDik(c, ml / 2, kt + tc - 10, kt + tc + hm + 10);
            KaynakUcgeni(c, -hk / 2, kt, -1, true); KaynakUcgeni(c, hk / 2, kt, 1, true);
            c.Etiket(bc / 2 - 5, kt + tc / 2, bc / 2 + 90, kt - 70, $"P2 #{bc:0}x{tc:0}-{bc:0}", 12);
            c.Etiket(ml / 2 - 60, kt + tc + hm / 2, ml / 2 + 20, kt + tc + hm + 60, $"B1 {geo.MertekP.Ad}", 12);
            c.Etiket(-hk / 2, kt - 3, -hk / 2 - 80, kt - 90, $"{a} çevre", 12);
            c.Yazi(Katmanlar.Yazi, -ml / 2, kt + tc + hm + 25, 10, $"mertek – levha: {a} her iki yan", 0, 0);
            parca.Add((c, "KOLON BAŞLIĞI")); c = new Cizim { S = S };

            // d) aşık – mertek birleşimi
            double mb = 120, ml2 = Math.Max(ba * 4 + 200, 400);
            c.Dikdortgen(Katmanlar.Mertek, -ml2 / 2, mb, ml2 / 2, mb + hm);
            c.Cizgi(Katmanlar.Gizli, -ml2 / 2, mb + tm, ml2 / 2, mb + tm);
            c.Cizgi(Katmanlar.Gizli, -ml2 / 2, mb + hm - tm, ml2 / 2, mb + hm - tm);
            KirikCizgiDik(c, -ml2 / 2, mb - 10, mb + hm + 10); KirikCizgiDik(c, ml2 / 2, mb - 10, mb + hm + 10);
            double at = mb + hm;
            c.Dikdortgen(Katmanlar.Asik, -ba / 2, at, ba / 2, at + ha);
            c.Dikdortgen(Katmanlar.Asik, -ba / 2 + ta, at + ta, ba / 2 - ta, at + ha - ta);
            KaynakUcgeni(c, -ba / 2, at, -1, true); KaynakUcgeni(c, ba / 2, at, 1, true);
            c.Etiket(ba / 2, at + ha / 2, ba / 2 + 90, at + ha + 70, $"A1 {geo.AsikP.Ad}", 12);
            c.Etiket(-ml2 / 2 + 40, mb + hm / 2, -ml2 / 2 - 20, mb - 60, $"B1 {geo.MertekP.Ad}", 12);
            c.Etiket(-ba / 2 - 2, at + 2, -ba / 2 - 90, at + ha + 60, $"{a} iki yan", 12);
            parca.Add((c, "AŞIK – MERTEK")); c = new Cizim { S = S };
            // e) mertek – mahya / kırım birleşimi (üstten görünüş): mertek mahya yüzüne dik, kırım merteği 45° gönye kesilip oturur
            {
                double L = 700, yt = 0;
                c.Dikdortgen(Katmanlar.Mertek, -L / 2, yt, L / 2, yt + bm);
                c.Cizgi(Katmanlar.Gizli, -L / 2, yt + tm, L / 2, yt + tm); c.Cizgi(Katmanlar.Gizli, -L / 2, yt + bm - tm, L / 2, yt + bm - tm);
                KirikCizgiDik(c, -L / 2, yt - 10, yt + bm + 10); KirikCizgiDik(c, L / 2, yt - 10, yt + bm + 10);
                // alttan dik mertek (B1)
                double x0 = -150, my = 320;
                c.Coklu(Katmanlar.Mertek, false, (x0 - bm / 2, yt - my), (x0 - bm / 2, yt), (x0 + bm / 2, yt), (x0 + bm / 2, yt - my));
                c.Cizgi(Katmanlar.Gizli, x0 - bm / 2 + tm, yt - my, x0 - bm / 2 + tm, yt); c.Cizgi(Katmanlar.Gizli, x0 + bm / 2 - tm, yt - my, x0 + bm / 2 - tm, yt);
                KirikCizgi(c, x0 - bm / 2 - 10, yt - my, x0 + bm / 2 + 10, 0);
                KaynakUcgeni(c, x0 - bm / 2, yt, -1, true); KaynakUcgeni(c, x0 + bm / 2, yt, 1, true);
                // üstten 45° kırım merteği (K1): uç mahya üst yüzüne gönye
                double k0 = 160, kl = 330, r2 = Math.Sqrt(0.5), ye = yt + bm;
                var k1 = (k0 - bm * r2, ye); var k2 = (k0 + bm * r2, ye);
                var k3 = (k2.Item1 + kl * r2, ye + kl * r2); var k4 = (k1.Item1 + kl * r2, ye + kl * r2);
                c.Coklu(Katmanlar.Mertek, true, k1, k2, k3, k4);
                // iç et çizgileri: kırım eksenine paralel, mahya yüzünde başlar
                c.Cizgi(Katmanlar.Gizli, k1.Item1 + tm * Math.Sqrt(2), ye, k4.Item1 + tm * r2, k4.Item2 - tm * r2);
                c.Cizgi(Katmanlar.Gizli, k2.Item1 - tm * Math.Sqrt(2), ye, k3.Item1 - tm * r2, k3.Item2 + tm * r2);
                KaynakUcgeni(c, k1.Item1, ye, -1, false); KaynakUcgeni(c, k2.Item1, ye, 1, false);
                c.Etiket(L / 2 - 80, yt + bm / 2, L / 2 + 20, yt - 90, $"M1 {geo.MertekP.Ad}", 12);
                c.Etiket(x0, yt - my + 60, x0 - 140, yt - my - 20, $"B1 {geo.MertekP.Ad}", 12);
                c.Etiket((k3.Item1 + k4.Item1) / 2 - 40, (k3.Item2 + k4.Item2) / 2 - 40, k3.Item1 + 40, k3.Item2 + 40, $"K1 {geo.MertekP.Ad}", 12);
                c.Etiket(x0 + bm / 2, yt - 4, x0 + 150, yt - 150, $"{a} çevre (gönye kesim)", 12);
                c.Yazi(Katmanlar.Yazi, -L / 2, yt - my - 70, 10, "Mertek uçları taşıyıcının yüzünde kesilir, üst yüzler aynı kottadır; dört yanından köşe kaynağı.", 0, 0);
            }
            parca.Add((c, "MERTEK – MAHYA / KIRIM")); c = new Cizim { S = S };
            if ((g.Oluklar?.Count ?? 0) > 0) { var od = OlukDetayi(h, S); if (od != null) parca.Add((od, (g.Parapetler?.Count ?? 0) > 0 ? "PARAPET – SAC OLUK" : "SAC OLUK")); }

            // parçaları yan yana diz (alt kenarlar hizalı), her birinin altına başlık
            c = new Cizim();
            double xc = 0;
            foreach (var (pc, ad) in parca)
            {
                var b = pc.Sinir();
                // şeritte detay adı (solda) ve ölçek (sağda) çakışmasın: çerçeve en az yazılar kadar geniş, detay ortada
                double gen = b.X1 - b.X0, gerek = (ad.Length + 4) * 20 * 0.66 + 100, pay = Math.Max(0, gerek - (gen + 40)) / 2;
                double dx = xc + pay - b.X0, dy = -b.Y0;
                c.Ekle(pc, dx, dy);
                double fx0 = xc - 20, fx1 = xc + gen + 2 * pay + 20, fy0 = -80, fy1 = b.Y1 - b.Y0 + 20;
                c.Dikdortgen(Katmanlar.IcAntet, fx0, fy0, fx1, fy1);
                c.Dikdortgen(Katmanlar.IcOlcek, fx0 + 15, fy0 + 15, fx1 - 15, fy0 + 47);
                c.Yazi(Katmanlar.AntetBaslik, fx0 + 27, fy0 + 31, 20, ad, 0, 0, true);
                c.Yazi(Katmanlar.AntetBaslik, fx1 - 27, fy0 + 31, 20, ad == "ANKRAJ VİDASI" ? AnkrajVidaDetayi.Olcek : "1:10", 0, 2, true);
                xc += gen + 2 * pay + 70;
            }
            var sn = c.Sinir();
            c.Baslik((sn.X0 + sn.X1) / 2, sn.Y0 - 40, "BİRLEŞİM DETAYLARI", null);
            return c;
        }

        /// <summary>
        /// Parapet – sac oluk detayı (1:10, mm): solda çatı saçağı (kenar dikmesi, mertek ucu, ilk aşık, kaplama). Oluk flanşı ilk aşığın üstünde,
        /// yan yüz mertek ucuna değmeden önünden iner, taban döşeme üstünde; sağda parapet (oluk üstüne dönülür, harpuşta) ya da karşı çatı.
        /// Profil parçalarının boyları yazılır (açınım), altta metraj notu.
        /// </summary>
        private static Cizim OlukDetayi(CatiHesap h, double S)
        {
            var g = h.G; var geo = h.Geo;
            var op = OlukProfili(h);
            if (op.B < 50) return null;
            double b = op.B, w = op.W, hp = op.Hp, td = g.DosemeKalinligi;
            double hk = geo.KolonP.H, ba = geo.AsikP.B, ha = geo.AsikP.H, tan = geo.Tan, cos = geo.Cos, hmD = geo.MertekP.H / cos, z0 = geo.Z0 * 1000;
            double xf = OlukFlans(geo);
            double ZA(double dd) => z0 + geo.AsikUstuPay * 1000 + tan * dd;
            var c = new Cizim { S = S };
            double sol = -720, sag = b + (op.Par ? w + 220 : xf + 720);
            // döşeme
            c.Cizgi(Katmanlar.Beton, sol, 0, sag, 0); c.Cizgi(Katmanlar.Beton, sol, -td, sag, -td);
            Ansi33(c, sol, -td, sag, 0, 12);
            // oluk altında düzeltme şapı (oluk şeridi boyunca)
            {
                double s0 = 0, s1 = b;
                c.Dikdortgen(Katmanlar.Beton, s0, 0, s1, OlukSap);
                for (double x = s0 + 8; x < s1 - 4; x += 16) for (double z = 10; z < OlukSap - 4; z += 16) c.Daire(Katmanlar.Tarama, x + (((int)(z / 16)) % 2) * 8, z, 0.8);
            }
            KirikCizgiDik(c, sol, -td - 10, 10); KirikCizgiDik(c, sag, -td - 10, 10);
            // saçak: x0 mertek ucu, yon çatının olduğu yön (-1 sol, +1 sağ)
            void Sacak(double x0, int yon, bool etiket)
            {
                double L = 620, x1 = x0 + yon * L;
                double Zm(double x) => z0 + tan * Math.Abs(x - x0);
                c.Coklu(Katmanlar.Mertek, true, (x0, Zm(x0)), (x1, Zm(x1)), (x1, Zm(x1) + hmD), (x0, Zm(x0) + hmD));
                c.Cizgi(Katmanlar.Gizli, x0, Zm(x0) + geo.MertekP.T / cos, x1, Zm(x1) + geo.MertekP.T / cos);
                c.Cizgi(Katmanlar.Gizli, x0, Zm(x0) + hmD - geo.MertekP.T / cos, x1, Zm(x1) + hmD - geo.MertekP.T / cos);
                KirikCizgiDik(c, x1, Zm(x1) - 10, Zm(x1) + hmD + 10);
                // ilk aşık (mertek ucundan AsikKenarPayi ekseninde)
                // aşık mertek üst yüzüne oturur, kesiti çatı düzlemine diktir (eğimle döner)
                double xa = x0 + yon * geo.AsikKenarPayi * 1000, za = Zm(xa) + hmD;
                double sn = tan * cos;   // sin α
                (double, double) U(double bx, double bz, double du, double dn) => (bx + yon * cos * du - yon * sn * dn, bz + sn * du + cos * dn);
                void Asik(double bx, double bz, bool ic)
                {
                    c.Coklu(Katmanlar.Asik, true, U(bx, bz, -ba / 2, 0), U(bx, bz, ba / 2, 0), U(bx, bz, ba / 2, ha), U(bx, bz, -ba / 2, ha));
                    double t = geo.AsikP.T;
                    if (ic) c.Coklu(Katmanlar.Asik, true, U(bx, bz, -ba / 2 + t, t), U(bx, bz, ba / 2 - t, t), U(bx, bz, ba / 2 - t, ha - t), U(bx, bz, -ba / 2 + t, ha - t));
                }
                Asik(xa, za, true);
                // ikinci aşık
                double xa2 = xa + yon * geo.AsikAraligiYatay * 1000;
                if (Math.Abs(xa2 - x0) < L - 40) Asik(xa2, Zm(xa2) + hmD, false);
                // çatı kaplaması: oluk flanşının üstünde (8 mm), oluğa 80 mm taşar; ucu damlalık
                double Zk(double x) => z0 + geo.AsikUstuPay * 1000 + 8 + tan * (yon * (x - x0));
                double xk0 = x0 - yon * 80;
                c.Coklu(Katmanlar.Kaplama, false, (xk0, Zk(xk0) - 25), (xk0, Zk(xk0)), (x1, Zk(x1)));
                // kenar dikmesi
                double xd = x0 + yon * Geometri.DikmeKenarPayi * 1000;
                c.Dikdortgen(Katmanlar.Levha, xd - g.TabanLevhaB / 2, 0, xd + g.TabanLevhaB / 2, g.TabanLevhaT);
                c.Coklu(Katmanlar.Kolon, true, (xd - hk / 2, g.TabanLevhaT), (xd + hk / 2, g.TabanLevhaT), (xd + hk / 2, Zm(xd + hk / 2)), (xd - hk / 2, Zm(xd - hk / 2)));
                // flanş vidası
                { var v1 = U(xa, za, 0, ha + 14); var v2 = U(xa, za, 0, ha - 22); c.Cizgi(Katmanlar.Ankraj, v1.Item1, v1.Item2, v2.Item1, v2.Item2); }
                if (!etiket) return;
                c.Etiket(x0 + yon * 380, Zm(x0 + yon * 380) + hmD / 2, x0 + yon * 430, Zm(x0) - 150, $"B1 {geo.MertekP.Ad}", 12);
                c.Etiket(xa - yon * ba / 2, za + ha / 2, x0 + yon * 250, Zk(x0 + yon * 250) + 300, $"A1 {geo.AsikP.Ad} (ilk aşık)", 12);
                c.Etiket(x0 + yon * 520, Zk(x0 + yon * 520), x0 + yon * 520, Zk(x0 + yon * 520) + 420, "ÇATI KAPLAMASI (oluk flanşının üstünden geçer, oluğa 80 mm taşar)", 12);
                double xfl = x0 + yon * (OlukFlans(geo) - 12);
                c.Etiket(xfl, Zk(xfl) - 8, xfl + yon * 120, Zk(xfl) + 170, "OLUK FLANŞI İLK AŞIK ÜSTÜNDE · AKILLI VİDA @300 + MASTİK", 12);
                c.Etiket(xd, (g.TabanLevhaT + Zm(xd)) / 2, xd + yon * 200, -td - 70, $"S {geo.KolonP.Ad} (kenar dikmesi)", 12);
            }
            Sacak(0, -1, true);
            if (!op.Par) Sacak(b, 1, false);
            if (op.Par)
            {
                c.Dikdortgen(Katmanlar.Parapet, b, 0, b + w, hp);
                Ansi33(c, b, 0, b + w, hp, 12);
                c.Olcu(b, hp + 5, b + w, hp + 5, 95, w.ToString("0"), 10);
                c.Olcu(b + w, 0, b + w, hp, -80, hp.ToString("0"), 10);
                double zp = ZA(0) + OlukParapetPay;
                c.Olcu(b - 5, ZA(0), b - 5, zp, 60, OlukParapetPay.ToString("0"), 10);
                c.Etiket(b - 5, zp - 10, b + w + 130, zp + 160, $"OLUK PARAPET YÜZÜNDE AŞIK ÜSTÜNÜN {OlukParapetPay:0} mm ÜSTÜNDE BİTER (parapet sarılmaz) · dübel @500 + mastik", 12);
                c.Etiket(b + w / 2, hp * 0.45, b + w + 130, hp * 0.45, $"PARAPET d={w:0} mm · üst kotu {ParapetKotMetni(h)}", 12);
            }
            // sac oluk: kalınlıklı kapalı şekil (gerçek kalınlık ölçekte görünmediğinden çizimde 4 mm), kalınlık oluğun iç yüzüne doğru
            var yol = op.Yol;
            {
                const double ts = 4;
                var ic = new List<(double, double)>();
                for (int i = 0; i < yol.Count; i++)
                {
                    (double X, double Z) N(int a, int b2) { double dx = yol[b2].X - yol[a].X, dz = yol[b2].Z - yol[a].Z, l = Math.Sqrt(dx * dx + dz * dz); return l < 1e-9 ? (0, 0) : (-dz / l, dx / l); }
                    var n1 = i > 0 ? N(i - 1, i) : N(i, i + 1); var n2 = i + 1 < yol.Count ? N(i, i + 1) : n1;
                    double mx = n1.X + n2.X, mz = n1.Z + n2.Z, dot = 1 + n1.X * n2.X + n1.Z * n2.Z;
                    double k = dot < 1e-6 ? 0 : ts / dot;
                    ic.Add((yol[i].X + mx * k, yol[i].Z + mz * k));
                }
                var sekil = yol.Select(q => (q.X, q.Z)).Concat(Enumerable.Reverse(ic)).ToArray();
                c.Coklu(Katmanlar.Oluk, true, sekil);
            }
            // parça boyları (açınım)
            for (int i = 0; i + 1 < yol.Count; i++)
            {
                double dx = yol[i + 1].X - yol[i].X, dz = yol[i + 1].Z - yol[i].Z, l = Math.Sqrt(dx * dx + dz * dz);
                if (l < 30) continue;
                double nx = -dz / l, nz = dx / l, mx = (yol[i].X + yol[i + 1].X) / 2, mz = (yol[i].Z + yol[i + 1].Z) / 2;
                double aci = Math.Atan2(dz, dx) * 180 / Math.PI; if (aci > 90.1) aci -= 180; if (aci < -89.9) aci += 180;
                c.Yazi(Katmanlar.Oluk, mx + nx * 16, mz + nz * 16, 8, l.ToString("0"), aci, 1, true);
            }
            double zR = ZA(-OlukBosluk);
            c.Olcu(OlukBosluk, 0, b - (op.Par ? 5 : OlukBosluk), 0, -(td + 70), (b - OlukBosluk - (op.Par ? 5 : OlukBosluk)).ToString("0"), 10);
            c.Olcu(0, 0, b, 0, -(td + 125), b.ToString("0"), 10);

            c.Olcu(0, zR + 60, OlukBosluk, zR + 60, 30, OlukBosluk.ToString("0"), 10);
            c.Etiket(OlukBosluk, zR * 0.55, 120, zR + 330, "MERTEK UCUNA DEĞMEZ (20 mm)", 12);
            c.Etiket(b * 0.55, 0, b * 0.55 + 60, zR + 220 + (op.Par ? OlukParapetPay + 60 : 0), $"GALVANİZ SAC OLUK t={N(op.T, 2)} mm · açınım {op.Acinim:0} mm", 12);
            c.Etiket(b * 0.3, OlukSap / 2, b * 0.3 - 160, -td - 175, $"DÜZELTME ŞAPI {OlukSap:0} mm (İNİŞLERE %0,5 EĞİMLİ) + SU YALITIMI · OLUK TABANI ŞAP ÜSTÜNDE", 12);
            c.Olcu(b - 5, 0, b - 5, OlukSap, 35, OlukSap.ToString("0"), 10);
            // iniş borusu
            int ni = g.Inisler?.Count ?? 0;
            c.Cizgi(Katmanlar.Gizli, b / 2 - 50, 0, b / 2 - 50, -td - 120); c.Cizgi(Katmanlar.Gizli, b / 2 + 50, 0, b / 2 + 50, -td - 120);
            c.Etiket(b / 2 + 50, -td - 95, b / 2 + 190, -td - 230, "YAĞMUR İNİŞİ Ø100" + (ni > 0 ? $" ({ni} adet, planda)" : " (yerleri mimariye göre)"), 12);
            double kgm = op.Acinim / 1000 * op.T * 7.85;
            c.Yazi(Katmanlar.Yazi, sol, -td - 300, 10, $"Sac oluk: L ≈ {N(op.L, 1)} m · açınım {op.Acinim:0} mm · galvaniz t={N(op.T, 2)} mm ≈ {N(kgm, 2)} kg/m → ≈ {N(kgm * op.L * 1.05, 0)} kg (%5 bindirme dahil)." + (op.Par ? $" Parapet boyu ≈ {N(op.Lp, 1)} m." : ""), 0, 0);
            var lv = LevhaSec(op.Acinim);
            if (lv.Serit > 0) c.Yazi(Katmanlar.Yazi, sol, -td - 380, 10, $"Şerit: {lv.W:0}×{lv.Boy:0} mm galvaniz levhadan {lv.Serit} şerit ({op.Acinim:0} mm, fire {lv.Fire:0} mm); abkantta bükülür, parça boyu {lv.Boy:0} mm.", 0, 0);
            c.Yazi(Katmanlar.Yazi, sol, -td - 340, 10, "Sac kalınlığı açınıma göre: ≤500 mm 0,50 · ≤800 mm 0,60 · ≤1200 mm 0,70 · üstü 0,80 mm (0,30–0,40 mm oluk için ince). Parçalar ≥50 mm bindirilip perçin + mastikle birleştirilir.", 0, 0);
            return c;
        }

        private static void KaynakUcgeni(Cizim c, double x, double y, double yon, bool ust = false)
        {
            double k = 9; // simge boyu (mm, ölçekli)
            c.Dolu(Katmanlar.Kaynak, (x, y), (x + yon * k, y), (x, y + (ust ? -k : k)));
        }

        private static void KirikCizgi(Cizim c, double x1, double y, double x2, double _)
        {
            double m = (x1 + x2) / 2, a = 8;
            c.Coklu(Katmanlar.Kolon, false, (x1, y), (m - a, y), (m - a / 2, y + a * 1.5), (m + a / 2, y - a * 1.5), (m + a, y), (x2, y));
        }

        private static void KirikCizgiDik(Cizim c, double x, double y1, double y2)
        {
            double m = (y1 + y2) / 2, a = 8;
            c.Coklu(Katmanlar.Mertek, false, (x, y1), (x, m - a), (x + a * 1.5, m - a / 2), (x - a * 1.5, m + a / 2), (x, m + a), (x, y2));
        }

        // ------------------------------------------------------------------ notlar, metraj, antet
        private static Cizim Tablolar(CatiHesap h, Pafta p)
        {
            var c = new Cizim();
            var g = h.G; var geo = h.Geo;
            double w = SutunGen, y = 0, sh = 26;
            void Baslik(string m)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y);
                c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, m, 0, 1, true);
                y -= sh + 6;
            }
            // sığmayan yazı kelime kelime alt satıra geçer; satır yüksekliği en çok satırlı hücreye göre büyür
            const double satAra = 14;
            double SatirH(int n) => Math.Max(sh, n * satAra + 12);
            void Hucre(Katman k, double x, double hiza, double gen, double ust, double hh, List<string> sat)
            {
                for (int i = 0; i < sat.Count; i++)
                    c.Yazi(k, x, ust - hh / 2 + (sat.Count - 1) * satAra / 2 - i * satAra, 10, sat[i], 0, (int)hiza, true);
            }
            void Satir(string sol, string sag, double ayir = 0.45)
            {
                var a = Sar(sol, w * ayir - 12, 10); var b = Sar(sag, w * (1 - ayir) - 12, 10);
                double hh = SatirH(Math.Max(a.Count, b.Count));
                c.Dikdortgen(Katmanlar.Tablo, 0, y - hh, w, y);
                c.Cizgi(Katmanlar.Tablo, w * ayir, y - hh, w * ayir, y);
                Hucre(Katmanlar.TabloYazi, 6, 0, 0, y, hh, a);
                Hucre(Katmanlar.TabloYazi, w * ayir + 6, 0, 0, y, hh, b);
                y -= hh;
            }
            void Uzun(string m)
            {
                var a = Sar(m, w - 12, 10);
                double hh = SatirH(a.Count);
                c.Dikdortgen(Katmanlar.Tablo, 0, y - hh, w, y);
                Hucre(Katmanlar.TabloYazi, 6, 0, 0, y, hh, a);
                y -= hh;
            }
            Baslik("Tasarım Yükleri (ÇYTHYE 2016 YDKT, TS 498:2021)");
            Satir("Kaplama (G)", $"{N(g.KaplamaToplami, 1)} kg/m²" + (g.Katmanlar.Count > 0 ? "  (" + string.Join(" + ", g.Katmanlar.Select(k => k.Malzeme.Split(" (")[0])) + ")" : ""));
            Satir("Kar Sk / s = μ·Sk", $"{N(h.Sk, 2)} / {N(h.Kar, 2)} kN/m²  ({h.KarBolge}. bölge, {N(g.Rakim, 0)} m)");
            Satir("Rüzgar q (TS 498)", $"{N(h.Q, 2)} kN/m²  (H = {N(h.Yukseklik, 1)} m)");
            Baslik("Kesitler ve Ankraj");
            Satir("Ankrajlar", $"M{g.AnkrajCapi:0} {g.AnkrajSinifi} {(g.KimyasalAnkraj ? "kimyasal (ETA onaylı)" : "")}, mevcut döşeme {g.Beton}");
            Satir("A1 Aşık", $"{geo.AsikP.Ad}  aralık ≤ {Cm(geo.AsikAraligiEgik)} cm");
            Satir("B1 Mertek · K1 Kırım · D1 Dere · M1 Mahya", $"{geo.MertekP.Ad}  ızgara ≤ {Cm(geo.IzgaraMaks)} cm");
            Satir("S Dikme", $"{geo.KolonP.Ad}  {geo.Dikmeler.Count} adet, h = {Cm(geo.KolonMinBoy)} – {Cm(geo.KolonMaksBoy)} cm");
            Baslik("ÇELİK ÇATI NOTLARI");
            foreach (var n in new[]
            {
                $"1  BELİRTİLMEYEN KÖŞE KAYNAKLARI a = {g.KaynakA:0} mm.",
                "2  ÇELİK ELEMANLAR KUMLAMA + 2 KAT ANTİKOROZİF ASTAR + SON KAT BOYA.",
                $"3  ANKRAJLAR KİRİŞ/DÖŞEME KENARINDAN EN AZ {1.5 * g.AnkrajDerinligi:0} mm İÇERİDE OLACAKTIR.",
                "4  KİMYASAL ANKRAJ DELİKLERİ TEMİZLENECEK, ÜRETİCİ TALİMATINA UYULACAKTIR.",
                "5  DİKME, MERTEK, KIRIM, DERE VE MAHYA BİRLEŞİMLERİ YERİNDE ÇEVRE KAYNAĞI İLE YAPILACAKTIR.",
                "6  BOYU 1500 mm ÜZERİNDEKİ DİKMELER KOMŞU DİKME AYAĞINA ÇAPRAZ (AŞIK KESİTİ) İLE BAĞLANACAKTIR.",
                "7  DİKME AYAKLARI MÜMKÜN OLDUĞUNCA KİRİŞ / KOLON AKSLARINA GETİRİLECEKTİR.",
                "8  AŞIKLAR SÜREKLİDİR: UÇ UCA TAM NÜFUZİYETLİ KÜT KAYNAKLA EKLENİR, EKLER MESNETTEN ~L/5 UZAKTA ŞAŞIRTMALI YAPILIR.",
            }) Uzun(n);
            y -= 20;
            // metraj tablosu
            c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y);
            c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, "ÇELİK METRAJ TABLOSU", 0, 1, true);
            y -= sh + 6;
            double[] kx = { 0, 40, 300, 345, 420, 495, w };
            string[] bas = { "Poz", "Tanım", "Adet", "Boy (m)", "kg/m - kg/ad", "Toplam kg" };
            void TSatir(string[] m, bool kalin = false)
            {
                var sat = m.Select((s, i) => Sar(s, kx[i + 1] - kx[i] - (i == 1 ? 10 : 4), 10)).ToList();
                double hh = SatirH(sat.Max(l => l.Count));
                c.Dikdortgen(Katmanlar.Tablo, 0, y - hh, w, y);
                for (int i = 1; i < kx.Length - 1; i++) c.Cizgi(Katmanlar.Tablo, kx[i], y - hh, kx[i], y);
                for (int i = 0; i < m.Length; i++)
                    Hucre(kalin ? Katmanlar.TabloBaslik : Katmanlar.TabloYazi, i == 1 ? kx[i] + 5 : (kx[i] + kx[i + 1]) / 2, i == 1 ? 0 : 1, 0, y, hh, sat[i]);
                y -= hh;
            }
            TSatir(bas, true);
            double top = 0;
            foreach (var (poz, tanim, adet, boy, kg) in p.Metraj)
            {
                double t = boy > 0 ? adet * boy * kg : adet * kg;
                top += t;
                TSatir(new[] { poz, tanim, adet.ToString(), boy > 0 ? N(boy, 2) : "-", kg > 0 ? N(kg, 2) : "-", kg > 0 ? N(t, 1) : "-" });
            }
            TSatir(new[] { "", "TOPLAM ÇELİK (kaynak/fire hariç)", "", "", "", N(top, 0) + " kg" }, true);
            TSatir(new[] { "", $"Çatı alanı {N(geo.CatiAlaniYatay, 1)} m² → {N(top / geo.CatiAlaniYatay, 1)} kg/m²", "", "", "", "" });
            // boya metrajı
            y -= 12;
            c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y);
            c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, "BOYA METRAJI (PROFİL YÜZEY ALANLARI)", 0, 1, true);
            y -= sh + 6;
            TSatir(new[] { "Poz", "Tanım", "Boy (m)", "Çevre dış/iç", "Dış (m²)", "İç+dış (m²)" }, true);
            double bd = 0, bi = 0;
            foreach (var b0 in p.Boya)
            {
                bd += b0.Dis; bi += b0.IcDis;
                TSatir(new[] { b0.Poz, b0.Tanim, b0.Boy > 0 ? N(b0.Boy, 1) : "-", b0.Boy > 0 ? $"{N(b0.DisC, 3)}/{N(b0.IcC, 3)}" : "-", N(b0.Dis, 1), N(b0.IcDis, 1) });
            }
            TSatir(new[] { "", "TOPLAM BOYA YÜZEYİ", "", "", N(bd, 1) + " m²", N(bi, 1) + " m²" }, true);
            if (p.Oluk.Count > 0)
            {
                y -= 12;
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y);
                c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, "SAC OLUK METRAJI (çelik toplamına dahil değil)", 0, 1, true);
                y -= sh + 6;
                TSatir(new[] { "Poz", "Tanım", "Miktar", "Birim", "", "Ağırlık (kg)" }, true);
                foreach (var o in p.Oluk) TSatir(new[] { o.Poz, o.Tanim, N(o.Miktar, o.Birim == "adet" ? 0 : 1), o.Birim, "", o.Kg > 0 ? N(o.Kg, 0) : "-" });
            }
            return c;
        }

        /// <summary>
        /// Antet: örnek "CELIK CATI.dwg" paftasındaki antetin aynısı (575 × 300; SheetView / SHEETSUMMARY-10/30/35 / TEXT-175 katmanları,
        /// aynı hücre düzeni ve yazı yükseklikleri) — diğer paftaların antetleriyle eşleşir. Orijin: kutunun sol alt köşesi.
        /// </summary>
        private static Cizim Antet(CatiHesap h)
        {
            var c = new Cizim();
            var g = h.G;
            double w = SutunGen;
            c.Dikdortgen(Katmanlar.PaftaAlan, 0, 0, w, 300);
            c.Cizgi(Katmanlar.PaftaAlan, 287.5, 0, 287.5, 225);
            c.Cizgi(Katmanlar.PaftaAlan, 0, 125, w, 125);
            c.Cizgi(Katmanlar.PaftaAlan, 0, 225, w, 225);
            c.Cizgi(Katmanlar.Antet30, 0, 25, 287.5, 25);
            c.Cizgi(Katmanlar.Antet30, 0, 50, w, 50);
            c.Cizgi(Katmanlar.Antet30, 0, 75, 287.5, 75);
            c.Cizgi(Katmanlar.Antet30, 0, 100, w, 100);
            c.Cizgi(Katmanlar.Antet30, 287.5, 172.7, w, 172.7);
            c.Cizgi(Katmanlar.Antet30, 75, 0, 75, 125);
            c.Cizgi(Katmanlar.Antet30, 443.8, 50, 443.8, 100);
            c.Cizgi(Katmanlar.Antet30, 496.9, 0, 496.9, 50);
            c.Cizgi(Katmanlar.Antet30, 365.7, 0, 365.7, 50);
            c.Coklu(Katmanlar.Antet30, true, (518, 10.2), (534.5, 32.2), (550.9, 10.2));          // revizyon üçgeni
            // sol sütun: görev – isim
            string muh = string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : g.HazirlayanMuhendis.ToUpper(Tr);
            c.Yazi(Katmanlar.Antet35, 141, 107.9, 10, "İsim ve Soyisim");
            c.Yazi(Katmanlar.Antet10, 10, 82.7, 10, "Çizen"); c.Yazi(Katmanlar.Antet10, 79.9, 82.7, 10, muh);
            c.Yazi(Katmanlar.Antet10, 10, 57.7, 10, "Hesaplayan"); c.Yazi(Katmanlar.Antet10, 79.9, 57.7, 10, muh);
            c.Yazi(Katmanlar.Antet10, 10, 32.7, 10, "Kontrol");
            c.Yazi(Katmanlar.Antet10, 10, 7.7, 10, "Sunan");
            // sağ sütun
            c.Yazi(Katmanlar.Antet35, 297, 107, 10, "Tarih");
            c.Yazi(Katmanlar.Antet10, 418.7, 107, 10, DateTime.Now.ToString("dd.MM.yyyy", Tr));
            c.Yazi(Katmanlar.Antet35, 297, 82.7, 10, "Proje");
            c.Yazi(Katmanlar.Antet10, 297, 57.7, 9, Kisalt(string.Join(" ", new[] { string.IsNullOrWhiteSpace(g.Ada) ? null : $"{g.Ada} ADA {g.Parsel} PARSEL", DwgBilgi.Etiketle(g.Blok) }.Where(x => !string.IsNullOrWhiteSpace(x))), 26));
            c.Yazi(Katmanlar.Antet35, 314.1, 33.6, 10, "Ölçek");
            c.Yazi(Katmanlar.Antet10, 303.8, 12.5, 10, "1:50 - 1:10");
            c.Yazi(Katmanlar.Antet35, 372.4, 34.9, 10, "Sayfa");
            c.Yazi(Katmanlar.Antet10, 415, 12.5, 10, "1 / 1", 0, 1);
            c.Yazi(Katmanlar.Antet35, 506.5, 33.8, 10, "Rev");
            // başlık ve proje
            c.Yazi(Katmanlar.AntetBaslik, 431, 141.5, 12.5, "CELIK CATI PLANI VE DETAYLARI", 0, 1);
            string yer = string.Join("  ", new[] { string.IsNullOrWhiteSpace(g.Il) ? null : $"{g.Il} / {g.Ilce}", string.IsNullOrWhiteSpace(g.Mahalle) ? null : g.Mahalle + " MAH." }.Where(x => !string.IsNullOrWhiteSpace(x)));
            c.Yazi(Katmanlar.Antet10, 431, 192, 10, Kisalt(yer.ToUpper(Tr), 40), 0, 1);
            c.Yazi(Katmanlar.Antet35, 10, 280, 10, "Yapı sahibi");
            c.Yazi(Katmanlar.AntetBaslik, 10, 255, 12.5, Kisalt(string.IsNullOrWhiteSpace(g.YapiSahibi) ? "-" : g.YapiSahibi.ToUpper(Tr), 62));
            c.Yazi(Katmanlar.Antet10, 10, 234, 9, Kisalt(g.Hazirlayan ?? "", 80));
            // logo (örnek paftadaki blok; kutunun sol üstüne göre yerleşik: ekleme noktası (0, 225))
            foreach (var (kapali, yesil, n) in LogoVeri.Cizgiler)
            {
                var pts = new (double X, double Y)[n.Length / 2];
                for (int i = 0; i < pts.Length; i++) pts[i] = (n[2 * i], 225 + n[2 * i + 1]);
                double ox = pts.Average(q => q.X);
                bool ye = ox > 70 && ox < 178 || (ox < 60 && pts.Average(q => q.Y) < 225 - 52);   // BEYKENT yazısı ve simgenin alt parçası yeşil
                c.Coklu(ye ? Katmanlar.LogoYesil : Katmanlar.LogoMavi, kapali, pts);
            }
            return c;
        }

        /// <summary>Yazıyı verilen genişliğe (çizim birimi) kelime kelime böler; karakter genişliği ≈ 0,62 × yazı boyu (dar yazı tipi).</summary>
        private static List<string> Sar(string s, double genislik, double h)
        {
            var l = new List<string>();
            s ??= "";
            int n = Math.Max(4, (int)Math.Floor(genislik / (0.62 * h)));
            if (s.Length <= n) { l.Add(s); return l; }
            string cur = "";
            foreach (var k in s.Split(' '))
            {
                if (k.Length == 0) { if (cur.Length > 0) cur += " "; continue; }
                string ad = cur.Length == 0 ? k : cur.TrimEnd() + " " + k;
                if (ad.Length <= n || cur.Length == 0) { cur = ad; continue; }
                l.Add(cur.TrimEnd()); cur = k;
            }
            if (cur.Length > 0) l.Add(cur.TrimEnd());
            return l;
        }

        private static string Kisalt(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
    }
}
