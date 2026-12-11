using GesRaporu;

namespace CelikCati
{
    /// <summary>
    /// Mimari çatı planından saçak çokgenlerini çıkarır. Dayanak: kırma çatıda her dış köşeden 45° kırım (eğik mahya),
    /// her iç köşeden 45° dere çizilir; bu çizgilerin saçak ucundaki noktaları çokgenin köşeleridir.
    /// Çokgen, köşelerden yatay/düşey çizgiler izlenerek kapatılır. Yerel eksen: metre, mimari plan yönünde (gerekirse döndürülmüş).
    /// </summary>
    public sealed class MimariCati
    {
        public List<List<(double X, double Y)>> Cokgenler { get; } = new();
        /// <summary>İç saçak hatları: çatı alanının içinde kalan, iki yanına da çatının yükseldiği saçak çokgenleri (gizli dere).</summary>
        public List<List<(double X, double Y)>> IcSacaklar { get; } = new();
        public List<(double X1, double Y1, double X2, double Y2, bool Kalin)> Cizgiler { get; } = new();   // yerel eksende mimari altlık
        public List<(double X1, double Y1, double X2, double Y2)> Kosegenler { get; } = new();             // mimarideki 45° çizgiler
        public double AciDerece;
        public List<(double X, double Y, bool Dis, bool Kullanildi, int Hx, int Vy)> Koseler { get; } = new();
        public List<string> Notlar { get; } = new();
        /// <summary>Mimarideki kırım/dere çizgilerinin hesaplanan iskeletle örtüşme oranı (0–1).</summary>
        public double Uyum;

        private sealed record Parca(double A, double B, double C);   // yatay: y=C, x∈[A,B]; düşey: x=C, y∈[A,B]
        private readonly List<Parca> _yatay = new(), _dusey = new();
        private const double Tol = 0.04;

        public static MimariCati Bul(DwgBilgi.PlanCizimi plan)
        {
            if (plan == null || plan.Cizgiler.Count == 0) return null;
            var m = new MimariCati();
            double bm = plan.BirimMetre;
            var ham = plan.Cizgiler.Select(c => (X1: (c.X1 - plan.MinX) * bm, Y1: (c.Y1 - plan.MinY) * bm, X2: (c.X2 - plan.MinX) * bm, Y2: (c.Y2 - plan.MinY) * bm, c.Kalin)).ToList();
            // baskın doğrultu (0–90°), uzunluk ağırlıklı
            var hist = new double[900];
            foreach (var c in ham)
            {
                double l = Math.Sqrt((c.X2 - c.X1) * (c.X2 - c.X1) + (c.Y2 - c.Y1) * (c.Y2 - c.Y1));
                if (l < 0.5) continue;
                double a = Math.Atan2(c.Y2 - c.Y1, c.X2 - c.X1) * 180 / Math.PI;
                a = ((a % 90) + 90) % 90;
                hist[(int)Math.Round(a * 10) % 900] += l;
            }
            int tepe = Array.IndexOf(hist, hist.Max());
            double aci = tepe / 10.0; if (aci > 45) aci -= 90;
            // 45° civarı baskınsa (çok kırımlı küçük plan) döndürme yapma
            if (Math.Abs(Math.Abs(aci) - 45) < 2) aci = 0;
            m.AciDerece = aci;
            double ca = Math.Cos(-aci * Math.PI / 180), sa = Math.Sin(-aci * Math.PI / 180);
            var don = ham.Select(c => (X1: c.X1 * ca - c.Y1 * sa, Y1: c.X1 * sa + c.Y1 * ca, X2: c.X2 * ca - c.Y2 * sa, Y2: c.X2 * sa + c.Y2 * ca, c.Kalin)).ToList();
            double ox = don.Min(c => Math.Min(c.X1, c.X2)), oy = don.Min(c => Math.Min(c.Y1, c.Y2));
            foreach (var c in don) m.Cizgiler.Add((c.X1 - ox, c.Y1 - oy, c.X2 - ox, c.Y2 - oy, c.Kalin));
            if (Math.Abs(aci) > 0.05) m.Notlar.Add($"Plan {aci:0.#}° döndürülerek eksenlere oturtuldu.");
            m.Siniflandir();
            m.CokgenleriBul();
            return m;
        }

        /// <summary>Okların gösterdiği, genel eğimden farklı yüzey eğimleri (yerel eksen).</summary>
        public List<YuzeyEgim> YuzeyEgimleri { get; } = new();
        /// <summary>Çatı altı döşeme sınırı yolları (yerel eksen m).</summary>
        public List<List<(double X, double Y)>> Dosemeler { get; } = new();
        /// <summary>Parapet ve sac oluk kapalı çizgileri, iniş boruları (yerel eksen m; katmanlı çizimden).</summary>
        public List<List<(double X, double Y)>> Parapetler { get; } = new();
        /// <summary>Parapetler ile aynı sırada: içine yazılmış üst kotu ve yazı yeri (yerel m) ya da null.</summary>
        public List<(double V, double X, double Y)?> ParapetKotlari { get; } = new();
        public List<List<(double X, double Y)>> Oluklar { get; } = new();
        public List<(double X, double Y)> Inisler { get; } = new();

        /// <summary>
        /// BEYKENT katmanlı çatı planı: saçak çokgenleri doğrudan CIZGI kapalı çoklu çizgilerinden (köşe izleme yok); başka bir sınırın
        /// içinde kalan kapalı çizgi avludur. Döndürme yapılmaz (yerel eksen = (çizim − Min) × birim).
        /// </summary>
        public static MimariCati Katmanli(KatmanliCati k, double genelEgim)
        {
            if (k == null) return null;
            var plan = k.Plan;
            var m = new MimariCati();
            double bm = plan.BirimMetre;
            (double X, double Y) L(double x, double y) => ((x - plan.MinX) * bm, (y - plan.MinY) * bm);
            foreach (var c in plan.Cizgiler)
            {
                if (k.DosemeCizgileri.Contains(c)) continue;   // döşeme sınırı ayrı çizilir
                var a = L(c.X1, c.Y1); var b = L(c.X2, c.Y2); m.Cizgiler.Add((a.X, a.Y, b.X, b.Y, c.Kalin));
            }
            foreach (var d in k.Dosemeler) m.Dosemeler.Add(d.Select(p => { var q = L(p.X, p.Y); return (Math.Round(q.X, 3), Math.Round(q.Y, 3)); }).ToList());
            foreach (var d in k.Parapetler) m.Parapetler.Add(d.Select(p => { var q = L(p.X, p.Y); return (Math.Round(q.X, 3), Math.Round(q.Y, 3)); }).ToList());
            foreach (var q in k.ParapetKotlari) { if (q is { } z) { var w = L(z.X, z.Y); m.ParapetKotlari.Add((z.V, Math.Round(w.X, 3), Math.Round(w.Y, 3))); } else m.ParapetKotlari.Add(null); }
            foreach (var d in k.Oluklar) m.Oluklar.Add(d.Select(p => { var q = L(p.X, p.Y); return (Math.Round(q.X, 3), Math.Round(q.Y, 3)); }).ToList());
            foreach (var p in k.Inisler) { var q = L(p.X, p.Y); m.Inisler.Add((Math.Round(q.X, 3), Math.Round(q.Y, 3))); }
            m.Siniflandir();
            var sinir = k.Sinirlar.Select(c => Sadelestir(c.Select(p => L(p.X, p.Y)).ToList())).Where(c => c.Count >= 3 && Math.Abs(Alan(c)) > 0.5).ToList();
            var cati = sinir.Where(c => !sinir.Any(d => !ReferenceEquals(c, d) && Math.Abs(Alan(d)) > Math.Abs(Alan(c)) && c.All(p => IcindeMi(d, p.X, p.Y) || SinirdaMi(d, p.X, p.Y)))).ToList();
            m.Cokgenler.AddRange(cati);
            m.Cokgenler.AddRange(sinir.Except(cati));
            m.Notlar.Add($"Çatı sınırı CIZGI katmanındaki kapalı çizgiden alındı ({cati.Count} çatı" + (sinir.Count > cati.Count ? $", {sinir.Count - cati.Count} avlu" : "") + ").");
            if (m.Cokgenler.Any(c => c.Zip(c.Skip(1).Append(c[0])).Any(q => Math.Abs(q.First.X - q.Second.X) > 1e-6 && Math.Abs(q.First.Y - q.Second.Y) > 1e-6)))
                m.Notlar.Add("UYARI: çatı sınırında eksenlere paralel olmayan kenar var; program yalnız dik açılı saçak çokgenini çözer.");
            // eğim okları → yüzey eğimleri: okun yönündeki ilk dik saçak kenarı o yüzeyin saçağıdır, yüzey ters yönde yükselir
            foreach (var o in k.Oklar)
            {
                if (Math.Abs(o.Egim - genelEgim) < 1e-6) continue;
                var (ox, oy) = L(o.X, o.Y);
                bool xYon = Math.Abs(o.Dx) >= Math.Abs(o.Dy);
                int yon = Math.Sign(xYon ? o.Dx : o.Dy);
                double enYakin = double.MaxValue, cBul = double.NaN;
                foreach (var c in m.Cokgenler.Take(cati.Count))
                    for (int i = 0; i < c.Count; i++)
                    {
                        var a = c[i]; var b = c[(i + 1) % c.Count];
                        if (xYon ? Math.Abs(a.X - b.X) > 1e-6 : Math.Abs(a.Y - b.Y) > 1e-6) continue;   // okun yönüne dik kenar
                        double kc = xYon ? a.X : a.Y, t = xYon ? oy : ox, t0 = xYon ? Math.Min(a.Y, b.Y) : Math.Min(a.X, b.X), t1 = xYon ? Math.Max(a.Y, b.Y) : Math.Max(a.X, b.X);
                        double d = (kc - (xYon ? ox : oy)) * yon;
                        if (d <= 0 || t < t0 - 1e-6 || t > t1 + 1e-6 || d >= enYakin) continue;
                        enYakin = d; cBul = kc;
                    }
                if (double.IsNaN(cBul)) { m.Notlar.Add($"%{o.Egim:0.##} eğim okunun saçağı bulunamadı."); continue; }
                var ye = new YuzeyEgim { Eksen = xYon ? "x" : "y", C = Math.Round(cBul, 4), Isaret = -yon, Egim = o.Egim };
                if (!m.YuzeyEgimleri.Any(q => q.Eksen == ye.Eksen && q.Isaret == ye.Isaret && Math.Abs(q.C - ye.C) < 1e-3)) m.YuzeyEgimleri.Add(ye);
            }
            return m;
        }

        private void Siniflandir()
        {
            foreach (var c in Cizgiler)
            {
                double dx = c.X2 - c.X1, dy = c.Y2 - c.Y1, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 0.10) continue;
                double a = Math.Abs(Math.Atan2(dy, dx) * 180 / Math.PI) % 180;
                if (a < 1 || a > 179) _yatay.Add(new Parca(Math.Min(c.X1, c.X2), Math.Max(c.X1, c.X2), (c.Y1 + c.Y2) / 2));
                else if (Math.Abs(a - 90) < 1) _dusey.Add(new Parca(Math.Min(c.Y1, c.Y2), Math.Max(c.Y1, c.Y2), (c.X1 + c.X2) / 2));
                else if ((Math.Abs(a - 45) < 2 || Math.Abs(a - 135) < 2) && l > 0.4) Kosegenler.Add((c.X1, c.Y1, c.X2, c.Y2));
            }
        }

        /// <summary>P noktasından eksen boyunca (yön ±1) çizgiyle kaplı olarak gidilebilen en uzak nokta; kaplama yoksa NaN.</summary>
        private double Git(bool yatay, double px, double py, int yon)
        {
            var liste = yatay ? _yatay : _dusey;
            double c = yatay ? py : px, t = yatay ? px : py, bas = t;
            bool ilerledi = true;
            while (ilerledi)
            {
                ilerledi = false;
                foreach (var s in liste)
                {
                    if (Math.Abs(s.C - c) > Tol) continue;
                    if (yon > 0 && s.A <= t + Tol && s.B > t + Tol) { t = s.B; ilerledi = true; }
                    if (yon < 0 && s.B >= t - Tol && s.A < t - Tol) { t = s.A; ilerledi = true; }
                }
            }
            return Math.Abs(t - bas) < 0.08 ? double.NaN : t;
        }

        /// <summary>Doğru üzerindeki [a,b] aralığının çizgilerle kaplı oranı.</summary>
        private double Kaplama(bool yatay, double c, double a, double b)
        {
            var ar = (yatay ? _yatay : _dusey).Where(s => Math.Abs(s.C - c) <= Tol && s.B > a && s.A < b).Select(s => (A: Math.Max(s.A, a), B: Math.Min(s.B, b))).OrderBy(s => s.A).ToList();
            double top = 0, son = a;
            foreach (var s in ar) { if (s.B > son) { top += s.B - Math.Max(s.A, son); son = s.B; } }
            return b - a > 1e-9 ? top / (b - a) : 0;
        }

        private sealed class Kose { public double X, Y; public int Hx, Vy; public bool Dis; }

        private void CokgenleriBul()
        {
            // köşe adayları: köşegen uçlarında yatay ve düşey çizgi başlayan noktalar
            // yatay ve düşey çizgi uçlarının buluştuğu noktalar
            var koseNoktalari = new List<(double X, double Y)>();
            foreach (var hs in _yatay)
                foreach (var hxu in new[] { hs.A, hs.B })
                    foreach (var vs in _dusey)
                    {
                        if (Math.Abs(vs.C - hxu) > Tol) continue;
                        if (Math.Abs(vs.A - hs.C) < Tol || Math.Abs(vs.B - hs.C) < Tol) koseNoktalari.Add((hxu, hs.C));
                    }
            var koseler = new List<Kose>();
            foreach (var k in Kosegenler)
                foreach (var (px0, py0, qx, qy) in new[] { (k.X1, k.Y1, k.X2, k.Y2), (k.X2, k.Y2, k.X1, k.Y1) })
                {
                    int ux = Math.Sign(qx - px0), uy = Math.Sign(qy - py0);
                    double px = px0, py = py0; bool dis = false, ic = false;
                    // önce tam uçta, olmazsa uca 30 cm içindeki yatay–düşey köşelerde dene (çift çizgili / köşeye tam değmeyen kırımlar)
                    var adaylar = new List<(double X, double Y)> { (px0, py0) };
                    adaylar.AddRange(koseNoktalari.Where(q => Math.Abs(q.X - px0) < 0.30 && Math.Abs(q.Y - py0) < 0.30).OrderBy(q => Math.Abs(q.X - px0) + Math.Abs(q.Y - py0)));
                    foreach (var a in adaylar)
                    {
                        var hx = new[] { 1, -1 }.Where(d => !double.IsNaN(Git(true, a.X, a.Y, d))).ToList();
                        var vy = new[] { 1, -1 }.Where(d => !double.IsNaN(Git(false, a.X, a.Y, d))).ToList();
                        dis = hx.Contains(ux) && vy.Contains(uy); ic = hx.Contains(-ux) && vy.Contains(-uy);
                        if (dis != ic) { px = a.X; py = a.Y; break; }
                    }
                    if (dis == ic) continue;   // köşe değil ya da belirsiz
                    var onceki = koseler.FirstOrDefault(o => Math.Abs(o.X - px) < Tol && Math.Abs(o.Y - py) < Tol);
                    if (onceki != null) { if (dis) onceki.Dis = true; continue; }   // aynı köşede içeri giden kırım varsa çatı köşesidir
                    koseler.Add(new Kose { X = px, Y = py, Hx = dis ? ux : -ux, Vy = dis ? uy : -uy, Dis = dis });
                }
            var kullanildi = new HashSet<Kose>();
            var catiMi = new Dictionary<List<(double X, double Y)>, bool>(ReferenceEqualityComparer.Instance);
            foreach (var bas in koseler)
            {
                if (kullanildi.Contains(bas)) continue;
                var yol = new List<(double X, double Y)>();
                var gezilen = new List<Kose>();
                double x = bas.X, y = bas.Y; bool yatay = true; int yon = bas.Hx;
                bool kapandi = false;
                for (int adim = 0; adim < 400; adim++)
                {
                    yol.Add((x, y));
                    double uc = Git(yatay, x, y, yon);
                    // yol üzerinde, geliş yönüne bakan ilk köşe
                    Kose sonraki = null; double enYakin = double.MaxValue;
                    foreach (var k in koseler)
                    {
                        double t = yatay ? k.X : k.Y, c = yatay ? k.Y : k.X, p = yatay ? x : y, pc = yatay ? y : x;
                        if (Math.Abs(c - pc) > Tol || (t - p) * yon < 0.08) continue;
                        if ((double.IsNaN(uc) || (t - uc) * yon > Tol) && Kaplama(yatay, pc, Math.Min(p, t), Math.Max(p, t)) < 0.4) continue;
                        if ((yatay ? k.Hx : k.Vy) != -yon) continue;
                        if (Math.Abs(t - p) < enYakin) { enYakin = Math.Abs(t - p); sonraki = k; }
                    }
                    double nx = x, ny = y; int don;
                    if (sonraki != null) { nx = sonraki.X; ny = sonraki.Y; don = yatay ? sonraki.Vy : sonraki.Hx; }
                    else
                    {
                        // kırımı çizilmemiş köşe: çizginin bittiği yerde tek yöne dönülebiliyorsa devam
                        if (double.IsNaN(uc)) break;
                        if (yatay) nx = uc; else ny = uc;
                        var secenek = new[] { 1, -1 }.Where(d => !double.IsNaN(Git(!yatay, nx, ny, d))).ToList();
                        if (secenek.Count != 1) break;
                        don = secenek[0];
                    }
                    if (adim >= 2 && Math.Abs(nx - bas.X) < Tol && Math.Abs(ny - bas.Y) < Tol) { kapandi = true; break; }
                    if (sonraki != null) { if (kullanildi.Contains(sonraki) || gezilen.Contains(sonraki)) break; gezilen.Add(sonraki); }
                    x = nx; y = ny; yatay = !yatay; yon = don;
                }
                if (!kapandi || yol.Count < 4) continue;
                foreach (var k in gezilen) kullanildi.Add(k);
                kullanildi.Add(bas);
                var temiz = Sadelestir(yol);
                if (temiz.Count >= 4 && Math.Abs(Alan(temiz)) > 4)
                {
                    // çatı mı, avlu mu? Çokgenin dışbükey köşelerinde köşegen içeri gidiyorsa (kırım) çatı, dışarı gidiyorsa (dere) avludur
                    int cati = 0, avlu = 0;
                    foreach (var k in gezilen.Append(bas).Distinct())
                    {
                        if (!IcindeMi(temiz, k.X + 0.05 * k.Hx, k.Y + 0.05 * k.Vy)) continue;   // çokgenin içbükey köşesi
                        if (k.Dis) cati++; else avlu++;
                    }
                    Cokgenler.Add(temiz);
                    catiMi[temiz] = cati >= avlu;
                }
            }
            // 1) aynı çokgenin çift çizgileri (oluk kenarı vb.): alanı %6 içinde ve merkezi aynı olanlar tek sayılır; kırımı olan (çatı) tercih edilir
            {
                var tek = new List<List<(double X, double Y)>>();
                foreach (var c in Cokgenler.OrderByDescending(c => Math.Abs(Alan(c))))
                {
                    var (cx, cy) = (c.Average(p => p.X), c.Average(p => p.Y));
                    int i = tek.FindIndex(o => Math.Abs(Math.Abs(Alan(o)) - Math.Abs(Alan(c))) < 0.06 * Math.Abs(Alan(o)) &&
                                               Math.Abs(o.Average(p => p.X) - cx) < 0.5 && Math.Abs(o.Average(p => p.Y) - cy) < 0.5);
                    if (i < 0) tek.Add(c);
                    else if (catiMi[c] && !catiMi[tek[i]]) tek[i] = c;
                }
                // 2) iç içe iki çatı çokgeni: içteki asıl çatının saçağıdır (gizli dere); dıştaki bant dereden parapete doğru ters eğimle yükselir.
                //    Çatı alanı dış çokgendir, içteki çokgen "iç saçak hattı" olur. Avlular yalnız bir çatı çokgeninin içindeyse kalır.
                var catilar = tek.Where(c => catiMi[c]).ToList();
                bool Kapsar(List<(double X, double Y)> d, List<(double X, double Y)> i) =>
                    !ReferenceEquals(i, d) && Math.Abs(Alan(i)) < Math.Abs(Alan(d)) && i.All(p => IcindeMi(d, p.X, p.Y) || SinirdaMi(d, p.X, p.Y));
                var ic = catilar.Where(i => catilar.Any(d => Kapsar(d, i) && Math.Abs(Alan(i)) > 0.5 * Math.Abs(Alan(d)))).ToList();
                var dis = catilar.Except(ic).ToList();
                var avlular = tek.Where(c => !catiMi[c] && dis.Any(k => c.All(p => IcindeMi(k, p.X, p.Y)))).ToList();
                Cokgenler.Clear(); Cokgenler.AddRange(dis); Cokgenler.AddRange(avlular);
                IcSacaklar.AddRange(ic);
                if (ic.Count > 0) Notlar.Add($"{ic.Count} iç saçak hattı bulundu: asıl çatı içteki çokgenden yükselir, dıştaki bant gizli dereden parapete doğru ters eğimlidir (mimari kesitle doğrulayın).");
            }
            foreach (var k in koseler) Koseler.Add((k.X, k.Y, k.Dis, kullanildi.Contains(k), k.Hx, k.Vy));
            int acik = koseler.Count(k => !kullanildi.Contains(k));
            if (acik > 0) Notlar.Add($"{acik} köşe kapalı bir saçak çokgenine bağlanamadı (alçak/ek çatılar elle kontrol edilmeli).");
        }

        private static bool IcindeMi(List<(double X, double Y)> c, double x, double y)
        {
            bool ic = false;
            for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
                if ((c[i].Y > y) != (c[j].Y > y) && x < (c[j].X - c[i].X) * (y - c[i].Y) / (c[j].Y - c[i].Y) + c[i].X) ic = !ic;
            return ic;
        }

        private static bool SinirdaMi(List<(double X, double Y)> c, double x, double y)
        {
            for (int i = 0; i < c.Count; i++)
            {
                var a = c[i]; var b = c[(i + 1) % c.Count];
                if (x >= Math.Min(a.X, b.X) - 0.02 && x <= Math.Max(a.X, b.X) + 0.02 && y >= Math.Min(a.Y, b.Y) - 0.02 && y <= Math.Max(a.Y, b.Y) + 0.02) return true;
            }
            return false;
        }

        private static double Alan(List<(double X, double Y)> c)
        {
            double a = 0;
            for (int i = 0; i < c.Count; i++) { var p = c[i]; var q = c[(i + 1) % c.Count]; a += p.X * q.Y - q.X * p.Y; }
            return a / 2;
        }

        /// <summary>Koordinatları 1 cm'ye yuvarlar, hizalar ve doğrusal ara noktaları atar.</summary>
        private static List<(double X, double Y)> Sadelestir(List<(double X, double Y)> yol)
        {
            var p = yol.Select(q => (X: Math.Round(q.X, 2), Y: Math.Round(q.Y, 2))).ToList();
            // dik açılı hizalama: ardışık noktalarda küçük farkları eşitle
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                if (Math.Abs(a.X - b.X) < 0.06 && Math.Abs(a.X - b.X) > 0) p[(i + 1) % p.Count] = (a.X, b.Y);
                else if (Math.Abs(a.Y - b.Y) < 0.06 && Math.Abs(a.Y - b.Y) > 0) p[(i + 1) % p.Count] = (b.X, a.Y);
            }
            var s = new List<(double X, double Y)>();
            for (int i = 0; i < p.Count; i++)
            {
                var o = p[(i + p.Count - 1) % p.Count]; var a = p[i]; var n = p[(i + 1) % p.Count];
                if (Math.Abs(a.X - n.X) < 1e-9 && Math.Abs(a.Y - n.Y) < 1e-9) continue;
                bool dogrusal = (Math.Abs(o.X - a.X) < 1e-9 && Math.Abs(a.X - n.X) < 1e-9) || (Math.Abs(o.Y - a.Y) < 1e-9 && Math.Abs(a.Y - n.Y) < 1e-9);
                if (!dogrusal) s.Add(a);
            }
            return s;
        }

        /// <summary>Mimarideki köşegenlerin (çokgen içinde kalanların) hesaplanan kırım/dere çizgileriyle örtüşen uzunluk oranı.</summary>
        public double UyumHesapla(CatiYuzey y)
        {
            double toplam = 0, uyan = 0;
            foreach (var k in Kosegenler)
            {
                double l = Math.Sqrt((k.X2 - k.X1) * (k.X2 - k.X1) + (k.Y2 - k.Y1) * (k.Y2 - k.Y1));
                int n = Math.Max(2, (int)(l / 0.25));
                for (int i = 0; i < n; i++)
                {
                    double t = (i + 0.5) / n, x = k.X1 + (k.X2 - k.X1) * t, yy = k.Y1 + (k.Y2 - k.Y1) * t;
                    if (!y.Icinde(x, yy)) continue;
                    toplam += l / n;
                    foreach (var kr in y.Kiriklar)
                    {
                        if (kr.Tur == KirikTuru.Mahya) continue;
                        double vx = kr.X2 - kr.X1, vy = kr.Y2 - kr.Y1, vl = vx * vx + vy * vy;
                        double u = Math.Clamp(((x - kr.X1) * vx + (yy - kr.Y1) * vy) / vl, 0, 1);
                        double d = Math.Sqrt(Math.Pow(x - kr.X1 - u * vx, 2) + Math.Pow(yy - kr.Y1 - u * vy, 2));
                        if (d < 0.12) { uyan += l / n; break; }
                    }
                }
            }
            return Uyum = toplam > 0 ? uyan / toplam : 0;
        }
    }
}
