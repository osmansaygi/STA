namespace CelikCati
{
    public enum CubukTuru { Mertek, Kirim, Dere, Mahya, Asik }

    /// <summary>Plandaki çubuk eleman (m). Z değerleri mertek alt kotu yüzeyinden gelir.</summary>
    public sealed record Cubuk(double X1, double Y1, double X2, double Y2, CubukTuru Tur, double Boy)
    {
        public double PlanBoy => Math.Sqrt((X2 - X1) * (X2 - X1) + (Y2 - Y1) * (Y2 - Y1));
        public bool XBoyunca => Math.Abs(Y2 - Y1) < 1e-6;
    }

    public sealed record Dikme(double X, double Y, double Boy, string Etiket);

    /// <summary>
    /// Çelik çatı yerleşimi (kullanıcının PR_A_CATI örneğindeki düzen): dikmeler iki yönde ızgarada; her çatı yüzeyinde mertekler
    /// ızgara çizgileri üzerinde eğim yönünde (saçağa dik); kırım, dere ve mahya boyunca mertek kesitinde kirişler; aşıklar her yüzeyde
    /// saçağa paralel, tüm çatıda aynı kotlarda (köşelerde kırım üzerinde birleşir). Yerel eksen m; z döşeme üstünden.
    /// </summary>
    public sealed class Geometri
    {
        public CatiGirdi G { get; }
        public Profil AsikP, MertekP, KolonP;
        public CatiYuzey Yuzey { get; }
        public double Alfa, Tan, Cos, Sin, Z0, TanB, CosB, Z0B;
        /// <summary>Yük hesabında kullanılan eğim (farklı eğimli yüzeylerde en elverişsiz olanı; yoksa genel eğim).</summary>
        public double HAlfa, HTan, HCos, HSin;
        public double HesapEgimYuzde => HTan * 100;
        public bool BantVar => Yuzey.IcSacaklar.Count > 0;
        public double BantEgimYuzde => TanB * 100;
        public double ParapetYuksekligi => Z0B + TanB * Yuzey.DMaxBant;
        public bool Kirma => G.Tip == CatiTipi.Kirma;
        public bool Besik => G.Tip == CatiTipi.Besik;

        public List<double> GX { get; } = new();
        public List<double> GY { get; } = new();
        public List<Dikme> Dikmeler { get; } = new();
        public List<(double X, double Y)> Mesnetler { get; } = new();          // dikmesiz, döşemeye doğrudan oturan mertek ucu
        public List<Cubuk> Mertekler { get; } = new();                        // mertek + kırım + dere + mahya
        public List<Cubuk> Asiklar { get; } = new();
        public List<(string Etiket, double Boy, int Adet)> KolonTipleri { get; } = new();
        public List<string> Notlar { get; } = new();

        public double AsikAraligiYatay, AsikAraligiEgik, AsikAciklik, IzgaraMaks, KolonMaksBoy, KolonMinBoy, MahyaYuksekligi;
        /// <summary>Aşık üstü hattının mertek altı yüzeyinden düşey uzaklığı (m): (mertek + aşık yüksekliği) / cos α.</summary>
        public double AsikUstuPay => (MertekP.H + AsikP.H) / 1000 / Cos;
        /// <summary>Aşık üstünden geçen hattın mahyadaki kesişim kotu (döşeme üstünden, m) — mimari mahya kotuyla karşılaştırılır.</summary>
        public double AsikUstuMahya => MahyaYuksekligi + AsikUstuPay;
        /// <summary>İlk (saçak) aşığının üst kotu (döşeme üstünden, m).</summary>
        public double IlkAsikUstu => Z0 + Tan * AsikKenarPayi + AsikUstuPay;
        /// <summary>Dış (bant) yüzeylerinde ilk aşık üst kotu (m).</summary>
        public double BantIlkAsikUstu => Z0B + TanB * AsikKenarPayi + AsikUstuPay;
        public double KirimAciklik;                         // kırım / dere merteğinde en büyük mesnet aralığı (plan, m)
        public double MahyaAciklik;                         // mahya kirişinde en büyük mesnet aralığı (plan, m)
        public bool KirimVar;
        /// <summary>Hesaba esas mertek: eğik boy üzerinde aşık ve mesnet konumları (m), üst ucu mahyada mı.</summary>
        public double[] KritikAsik = Array.Empty<double>(), KritikMesnet = Array.Empty<double>();
        public double KritikBoy, KritikGenislik; public bool KritikUstMahya;
        public Cubuk KritikMertek;

        public const double BaslikLevhaT = 5;
        public double BaslikLevhaB => Math.Max(100, Math.Ceiling((KolonP.H + 20) / 10) * 10);
        public double AnkrajBoyu => Math.Ceiling((G.AnkrajDerinligi + G.TabanLevhaT + 0.4 * G.AnkrajCapi + 0.8 * G.AnkrajCapi + 3 * 1.75 + 10) / 10) * 10;
        public static double BoyaAlani(Profil p) => 2 * (p.H + p.B) / 1000.0;

        public double X0 => Yuzey.MinX; public double Y0 => Yuzey.MinY; public double X1 => Yuzey.MaxX; public double Y1 => Yuzey.MaxY;
        public double CatiAlaniYatay => Yuzey.Alan;
        public double CatiAlaniEgik { get; private set; }

        public Geometri(CatiGirdi g)
        {
            G = g;
            AsikP = Profiller.Bul(g.AsikProfil) ?? throw new ArgumentException("Aşık profili bulunamadı: " + g.AsikProfil);
            MertekP = Profiller.Bul(g.MertekProfil) ?? throw new ArgumentException("Mertek profili bulunamadı: " + g.MertekProfil);
            KolonP = Profiller.Bul(g.KolonProfil) ?? throw new ArgumentException("Kolon profili bulunamadı: " + g.KolonProfil);
            if (g.KolonMaksAraligi < 0.5 || g.MertekMaksAraligi < 0.5 || g.AsikAraligi < 0.2) throw new ArgumentException("Aralıklar çok küçük.");
            if (g.EgimYuzde < 1 || g.EgimYuzde > 100) throw new ArgumentException("Eğim %1 – %100 arasında olmalı.");
            Alfa = Math.Atan(g.EgimYuzde / 100.0);
            Tan = Math.Tan(Alfa); Cos = Math.Cos(Alfa); Sin = Math.Sin(Alfa);
            Z0 = Math.Max(g.KolonMinBoy, 0);
            TanB = g.BantEgimYuzde > 0.5 ? g.BantEgimYuzde / 100 : Tan; CosB = Math.Cos(Math.Atan(TanB)); Z0B = Math.Max(g.BantBaslangic, 0);
            foreach (var y in g.YuzeyEgimleri ?? new())
                if (y.Egim < 1 || y.Egim > 100) throw new ArgumentException($"Yüzey eğimi %1 – %100 arasında olmalı (%{y.Egim:0.#}).");
            double he = g.HesapEgimi ?? g.EgimYuzde;
            HAlfa = Math.Atan(he / 100.0); HTan = Math.Tan(HAlfa); HCos = Math.Cos(HAlfa); HSin = Math.Sin(HAlfa);
            Yuzey = YuzeyKur(g);
            CatiAlaniEgik = Yuzey.FarkliEgimVar ? EgikAlan() : Yuzey.Alan / Cos;
            if (g.IlkAsikKotu > 0)
            {
                // ilk aşık üst kotu verilmiş: saçaktan d0 içerideki aşığın üstü bu kota gelir
                double z0 = g.IlkAsikKotu - AsikUstuPay - Tan * AsikKenarPayi;
                if (z0 < 0) Notlar.Add($"İlk aşık kotu +{g.IlkAsikKotu:0.00} m bu kesitlerle tutmuyor (saçakta {z0:0.00} m çıkıyor); saçak döşemeye oturtuldu.");
                Z0 = Math.Max(z0, 0);
            }
            else if (g.MahyaKotu > 0)
            {
                // mahya kotu verilmiş: aşık üstü hattı mahyada bu kota gelecek şekilde saçaktaki mertek alt kotu bulunur
                double z0 = g.MahyaKotu - AsikUstuPay - Tan * Yuzey.DMax;
                if (z0 < 0) Notlar.Add($"Mahya kotu +{g.MahyaKotu:0.00} m bu eğim ve kesitlerle tutmuyor (saçakta {z0:0.00} m çıkıyor); saçak döşemeye oturtuldu, mahya +{Tan * Yuzey.DMax + AsikUstuPay:0.00} m oldu.");
                Z0 = Math.Max(z0, 0);
            }
            // dış (bant) yüzeyleri: ilk aşık üst kotu verilmişse (bant için ya da ana yüzeyler için) mertek alt kotu ondan bulunur
            double kotB = g.BantIlkAsikKotu > 0 ? g.BantIlkAsikKotu : g.IlkAsikKotu;
            if (BantVar && kotB > 0)
            {
                double z0b = kotB - AsikUstuPay - TanB * AsikKenarPayi;
                if (z0b < 0) Notlar.Add($"Dış yüzey ilk aşık kotu +{kotB:0.00} m bu kesitlerle tutmuyor; mertek döşemeye oturtuldu.");
                Z0B = Math.Max(z0b, 0);
            }
            MahyaYuksekligi = Z0 + Tan * Yuzey.DMax;
            Izgara();
            AsiklariYerlestir();
            _asikIlk.AddRange(Asiklar);
            MertekleriYerlestir();
            KiriklariYerlestir();
            DelikleriUygula();
            DilatasyonUygula();
            DikmeleriYerlestir();
            // kenardan 20 cm içeri kaydırılan dikmelerin çoğunun bulunduğu aks o hatta taşınır ve yerleşim yeniden kurulur:
            // mertek ve dikme aynı hatta kalır, akslar dikmelerin ortasından geçer (Plan ID düzeni)
            if (!YuzeyBazli && IzgarayiKaydir())
            {
                Mertekler.Clear(); Dikmeler.Clear(); Mesnetler.Clear(); KolonTipleri.Clear(); _kayma.Clear(); Cerceveler.Clear();
                Asiklar.Clear(); Asiklar.AddRange(_asikIlk);
                KirimAciklik = 0; MahyaAciklik = 0; KirimVar = false;
                MertekleriYerlestir();
                KiriklariYerlestir();
                DelikleriUygula();
                DilatasyonUygula();
                DikmeleriYerlestir();
                AsikAcikligiBul();
            }
            if (YuzeyBazli)
            {
                // akslar dikme sıralarından: ızgara listeleri dikmelerin gerçek hatlarıyla değiştirilir
                void Sira(List<double> g, IEnumerable<double> v)
                {
                    g.Clear();
                    foreach (var grp in v.OrderBy(q => q).Aggregate(new List<List<double>>(), (l, q) => { if (l.Count == 0 || q - l[^1][0] > 0.03) l.Add(new List<double> { q }); else l[^1].Add(q); return l; })) g.Add(R(grp.Average()));
                }
                var pts = Dikmeler.Select(d => (d.X, d.Y)).Concat(Mesnetler).ToList();
                Sira(GX, pts.Select(p => p.Item1)); Sira(GY, pts.Select(p => p.Item2));
            }
            AkslariBul();
            CaprazlariKur();
            KritikMertegiBul();
        }

        /// <summary>Çizimdeki akslar: ızgara çizgileri + ızgara dışında kalan dikme sıraları (en az 3 dikme). Akslar dikme merkezlerinden geçer.</summary>
        public List<double> AksX { get; } = new();
        public List<double> AksY { get; } = new();
        private readonly List<(double X0, double Y0, double X, double Y)> _kayma = new();
        private readonly List<double> _tasinanX = new(), _tasinanY = new();

        private bool IzgarayiKaydir()
        {
            bool Kaydir(List<double> grid, bool xEks)
            {
                bool deg = false;
                for (int i = 0; i < grid.Count; i++)
                {
                    double g = grid[i];
                    var l = _kayma.Where(k => Math.Abs((xEks ? k.X0 : k.Y0) - g) < 0.005).ToList();
                    if (l.Count < 2) continue;
                    var grp = l.GroupBy(k => Math.Round(xEks ? k.X - k.X0 : k.Y - k.Y0, 3)).OrderByDescending(q => q.Count()).First();
                    if (Math.Abs(grp.Key) < 0.05 || grp.Count() < Math.Max(2, 0.6 * l.Count)) continue;
                    double yeni = R(g + grp.Key);
                    if ((i > 0 && yeni - grid[i - 1] < 0.25) || (i + 1 < grid.Count && grid[i + 1] - yeni < 0.25)) continue;
                    grid[i] = yeni; deg = true;
                    (xEks ? _tasinanX : _tasinanY).Add(yeni);
                }
                return deg;
            }
            bool a = Kaydir(GX, true), b = Kaydir(GY, false);
            return a || b;
        }

        private void AkslariBul()
        {
            void Bul(List<double> grid0, List<double> aks, IEnumerable<double> dikme, bool xEkseni)
            {
                // dilatasyon derzinin içindeki ızgara hattı aks olmaz (yerine derzin iki yanındaki dikme sıraları)
                var grid = grid0.Where(v => !Dilatasyonlar.Any(d => d.Dusey == xEkseni && Math.Abs(v - d.C) < d.G / 2 + MertekP.B / 2000 - 0.005)).ToList();
                // her dikmeden aks geçer: ızgara hatları + ızgara dışındaki her dikme sırası (3 cm içindekiler tek aks)
                aks.AddRange(grid);
                var kalan = dikme.Where(v => !grid.Any(g => Math.Abs(g - v) < 0.03)).OrderBy(v => v).ToList();
                for (int i = 0; i < kalan.Count;)
                {
                    int j = i; while (j + 1 < kalan.Count && kalan[j + 1] - kalan[i] < 0.03) j++;
                    double o = kalan.Skip(i).Take(j - i + 1).Average();
                    if (!aks.Any(a => Math.Abs(a - o) < 0.03)) aks.Add(R(o));
                    i = j + 1;
                }
                aks.Sort();
            }
            var pts = Dikmeler.Select(d => (d.X, d.Y)).Concat(Mesnetler).ToList();
            Bul(GX, AksX, pts.Select(p => p.Item1), true);
            Bul(GY, AksY, pts.Select(p => p.Item2), false);
        }

        /// <summary>Çapraz gözü: hat üzerinde komşu iki dikme arası (t: hat boyunca konum, zb / zt: dikme alt (levha üstü) ve üst kotu).</summary>
        /// <summary>Çapraz uçlarının dikme ayağından / tepesinden içeride kalma mesafesi (m) — uygulama kolaylığı.</summary>
        public const double CaprazUcPayi = 0.20;

        /// <summary>
        /// Çapraz gözü: hat üzerinde komşu iki dikme arası. T: dikme eksenleri; Zb / Zt: çubuk uçlarının kotu (dikme ayağından 20 cm yukarıda,
        /// tepesinden 20 cm aşağıda); Yuz: dikme yarı genişliği (çubuk dikme yan yüzüne oturur).
        /// </summary>
        public sealed record Capraz(bool XBoyunca, double C, double T1, double T2, double Zb1, double Zt1, double Zb2, double Zt2, double Yuz = 0)
        {
            public double L => Math.Abs(T2 - T1) - 2 * Yuz;
            public double Hp => ((Zt1 - Zb1) + (Zt2 - Zb2)) / 2;
            public double Diag => Math.Sqrt(L * L + Hp * Hp);
            public (double X, double Y) P(double t) => XBoyunca ? (t, C) : (C, t);
            /// <summary>Çubuklar (t, z alt → t, z üst). Tekli: kısa dikmenin ayağından uzun dikmenin tepesine (mahyaya doğru).</summary>
            public (double Ta, double Za, double Tb, double Zb)[] Cubuklar(bool tekli) => tekli
                ? (Zt2 - Zb2 >= Zt1 - Zb1 ? new[] { (T1 + Yuz, Zb1, T2 - Yuz, Zt2) } : new[] { (T2 - Yuz, Zb2, T1 + Yuz, Zt1) })
                : new[] { (T1 + Yuz, Zb1, T2 - Yuz, Zt2), (T2 - Yuz, Zb2, T1 + Yuz, Zt1) };
        }
        public List<Capraz> Caprazlar { get; } = new();
        public Profil CaprazP;
        /// <summary>Çatının rüzgara dik düşey izdüşüm (silüet) alanı (m²): xYonu = rüzgar x doğrultusunda → her y için en yüksek kot × dy.</summary>
        public double SiluetAlan(bool xYonu)
        {
            int n = 120; double a0 = xYonu ? Y0 : X0, a1 = xYonu ? Y1 : X1, b0 = xYonu ? X0 : Y0, b1 = xYonu ? X1 : Y1, da = (a1 - a0) / n, top = 0;
            for (int i = 0; i < n; i++)
            {
                double a = a0 + (i + 0.5) * da, zm = 0;
                for (int j = 0; j <= 80; j++)
                {
                    double b = b0 + (b1 - b0) * j / 80, x = xYonu ? b : a, y = xYonu ? a : b;
                    if (Yuzey.Icinde(x, y)) zm = Math.Max(zm, Z(x, y) + (MertekP.H + AsikP.H) / 1000);
                }
                top += zm * da;
            }
            return top;
        }
        public double CaprazToplamM => Caprazlar.Sum(c => c.Cubuklar(G.CaprazTekli).Sum(q => Math.Sqrt(Math.Pow(q.Tb - q.Ta, 2) + Math.Pow(q.Zb - q.Za, 2))));
        public int CaprazAdet => Caprazlar.Count * (G.CaprazTekli ? 1 : 2);

        /// <summary>
        /// Seçilen hatlarda komşu dikmeler arasına X çapraz (bir dikmenin ayağından komşusunun tepesine iki çubuk). Kısa dikmelerde
        /// (h &lt; 0,70 m: uçlar 20 cm içeride) ve ızgaradan uzun aralıklarda göz atlanır.
        /// </summary>
        private void CaprazlariKur()
        {
            CaprazP = Profiller.Bul(G.CaprazProfil) ?? AsikP;
            double zb = G.TabanLevhaT / 1000;
            foreach (var hat in G.CaprazHatlari ?? new())
            {
                // hat, 15 cm içindeki en yakın dikme sırasına oturur (ızgara küçük kaydığında seçim kaybolmasın)
                var yakin = Dikmeler.Select(d => hat.XBoyunca ? d.Y : d.X).Where(v => Math.Abs(v - hat.C) < 0.15).OrderBy(v => Math.Abs(v - hat.C)).ToList();
                if (yakin.Count == 0) continue;
                double hc = yakin[0];
                var dl = Dikmeler.Where(d => Math.Abs((hat.XBoyunca ? d.Y : d.X) - hc) < 0.03).OrderBy(d => hat.XBoyunca ? d.X : d.Y).ToList();
                for (int i = 0; i + 1 < dl.Count; i++)
                {
                    var a = dl[i]; var b = dl[i + 1];
                    double ta = hat.XBoyunca ? a.X : a.Y, tb = hat.XBoyunca ? b.X : b.Y;
                    if (tb - ta < 0.40 || tb - ta > IzgaraMaks * 1.6 || Math.Min(a.Boy, b.Boy) < 0.70) continue;
                    if (DilTaraf(a.X, a.Y) != DilTaraf(b.X, b.Y)) continue;   // derzi aşan göz yok: iki parça ayrı çaprazlanır
                    double u = CaprazUcPayi;
                    Caprazlar.Add(new Capraz(hat.XBoyunca, hc, ta, tb, zb + u, zb + a.Boy - u, zb + u, zb + b.Boy - u, KolonP.H / 2000));
                }
            }
        }

        private readonly List<Cubuk> _asikIlk = new();

        /// <summary>Delik: nesne dikdörtgeni ve pay eklenmiş açıklık (çatı burada yırtılır).</summary>
        // ------------------------------------------------------------------ dilatasyon
        /// <summary>Dilatasyon hatları: Dusey = x = C (düşey hat), değilse y = C; G derz genişliği (m).</summary>
        public List<(bool Dusey, double C, double G)> Dilatasyonlar { get; } = new();
        /// <summary>Derzin iki yanındaki dilatasyon mertekleri (kenar mertek gibi tek yandan yük alır).</summary>
        public HashSet<Cubuk> DilatasyonMertekleri { get; } = new();
        private readonly List<(double X, double Y)> _dilDikme = new();

        /// <summary>"x=34,55; y=12" → hatlar (m, yerel eksen).</summary>
        /// <summary>
        /// Aks ölçüsü referansı: dilatasyonsuz yerleşimde ilk (sol) düşey aks x'i ve üst (ilk) yatay aks y'si (m). Dilatasyonu
        /// "sol=30000" / "ust=12000" (mm, çizimdeki aks ölçüsüne göre) vermek için; aynı girdi için önbellekten.
        /// </summary>
        public static (double Sol, double Ust) AksReferans(CatiGirdi g)
        {
            var k = g.Kopya(); k.Dilatasyon = ""; k.MimariAkslar = new(); k.CaprazHatlari = new(); k.HesapEgimi = null;
            string anahtar = System.Text.Json.JsonSerializer.Serialize(k);
            lock (_refOnbellek)
            {
                if (_refOnbellek.TryGetValue(anahtar, out var r)) return r;
                var geo = new Geometri(k);
                r = (geo.AksX.Count > 0 ? geo.AksX[0] : geo.X0, geo.AksY.Count > 0 ? geo.AksY[^1] : geo.Y1);
                if (_refOnbellek.Count > 40) _refOnbellek.Clear();
                _refOnbellek[anahtar] = r;
                return r;
            }
        }
        private static readonly Dictionary<string, (double, double)> _refOnbellek = new();

        public static List<(bool Dusey, double C)> DilatasyonOku(string metin, List<MimariAksi> akslar = null, Func<(double Sol, double Ust)> referans = null)
        {
            var l = new List<(bool, double)>();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            (double Sol, double Ust)? rf = null;
            foreach (var ham in (metin ?? "").Split(new[] { ';', '\n', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var s = ham.Trim().ToLowerInvariant().Replace(" ", ""); if (s.Length < 3) continue;
                // aks ölçüsüne göre (mm): "sol=30000" ilk sol akstan sağa, "ust=12000" üst akstan aşağı
                var mm = System.Text.RegularExpressions.Regex.Match(s, @"^(sol|ust|üst)=?([0-9]+(?:[.,][0-9]+)?)(mm)?$");
                if (mm.Success)
                {
                    if (referans == null) throw new FormatException("Dilatasyon: aks ölçüsü referansı yok.");
                    rf ??= referans();
                    double mv = double.Parse(mm.Groups[2].Value.Replace(',', '.'), inv) / 1000;
                    l.Add(mm.Groups[1].Value == "sol" ? (true, Math.Round(rf.Value.Sol + mv, 4)) : (false, Math.Round(rf.Value.Ust - mv, 4)));
                    continue;
                }
                // mimari aksa göre: "aks11-12" (ortası), "aks11+0.16" / "aks11-0,16" (öteleme, m)
                var am = System.Text.RegularExpressions.Regex.Match(s, @"^aks([0-9a-zçğıöşü']+?)(?:([-/])([0-9a-zçğıöşü']+?)|([+-])([0-9]+(?:[.,][0-9]+)?))?$");
                if (am.Success)
                {
                    MimariAksi A(string ad) => (akslar ?? new()).FirstOrDefault(k => string.Equals(k.Ad, ad, StringComparison.OrdinalIgnoreCase))
                        ?? throw new FormatException($"Dilatasyon: mimari aks \"{ad.ToUpperInvariant()}\" bulunamadı (mimari DWG'yi okuyun).");
                    var a1 = A(am.Groups[1].Value);
                    if (am.Groups[3].Success && !System.Text.RegularExpressions.Regex.IsMatch(am.Groups[3].Value, @"^[0-9]+[.,][0-9]+$"))
                    {
                        var a2 = A(am.Groups[3].Value);
                        if (a2.Dusey != a1.Dusey) throw new FormatException("Dilatasyon: iki aks aynı doğrultuda olmalı.");
                        l.Add((a1.Dusey, (a1.C + a2.C) / 2));
                    }
                    else if (am.Groups[5].Success) l.Add((a1.Dusey, a1.C + (am.Groups[4].Value == "-" ? -1 : 1) * double.Parse(am.Groups[5].Value.Replace(',', '.'), inv)));
                    else l.Add((a1.Dusey, a1.C));
                    continue;
                }
                bool dusey = s[0] == 'x'; if (s[0] != 'x' && s[0] != 'y') throw new FormatException("Dilatasyon: \"x=34,55\" veya \"y=12,00\" biçiminde yazın.");
                var v = s.Substring(s.IndexOf('=') + 1).Replace(',', '.');
                l.Add((dusey, double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)));
            }
            return l;
        }

        /// <summary>Noktanın dilatasyon hatlarına göre tarafı (aynı taraftaki yakın dikmeler birleştirilir, karşı taraftakiler ayrı kalır).</summary>
        public string DilTaraf(double x, double y) => string.Concat(Dilatasyonlar.Select(d => (d.Dusey ? x : y) < d.C ? "-" : "+"));
        private bool DilatasyonEkseninde(double x, double y) => Dilatasyonlar.Any(d => Math.Abs(Math.Abs((d.Dusey ? x : y) - d.C) - (d.G / 2 + DikmeKenarPayi)) < 0.005);
        private bool DilatasyondaMi(double x, double y, double ek) => Dilatasyonlar.Any(d => Math.Abs((d.Dusey ? x : y) - d.C) < d.G / 2 + ek);

        /// <summary>
        /// Dilatasyon: binadaki derz hizasında çatı iki bağımsız parçaya ayrılır. Derzi geçen aşıklar derz yüzünde, mertek / kırım / mahya
        /// kirişleri derzin iki yanındaki dilatasyon merteğine dayanacak şekilde kesilir; derzin iki yanında mertek profilinden dilatasyon
        /// merteği, kesilen elemanların birleştiği noktalarda ve ızgara aralığını aşmayacak sıklıkta dikmeler. Kaplama derzde esnek
        /// dilatasyon profiliyle geçilir.
        /// </summary>
        private void DilatasyonUygula()
        {
            Dilatasyonlar.Clear(); DilatasyonMertekleri.Clear(); _dilDikme.Clear();
            List<(bool Dusey, double C)> hatlar;
            try { hatlar = DilatasyonOku(G.Dilatasyon, G.MimariAkslar, () => AksReferans(G)); } catch (Exception ex) { Notlar.Add(ex.Message); return; }
            double g = Math.Max(G.DilatasyonDerzMm, 10) / 1000, em = MertekP.B / 2000;
            foreach (var (dus, C) in hatlar)
            {
                if (dus ? C <= X0 || C >= X1 : C <= Y0 || C >= Y1) { Notlar.Add($"Dilatasyon {(dus ? "x" : "y")} = {C:0.00} m çatı dışında; alınmadı."); continue; }
                Dilatasyonlar.Add((dus, C, g));
                Delik Serit(double h) => dus ? new Delik(C - h, Y0 - 1, C + h, Y1 + 1, false, 0) : new Delik(X0 - 1, C - h, X1 + 1, C + h, false, 0);
                var kiriklar = Mertekler.Where(m => m.Tur != CubukTuru.Mertek).ToList();
                // aşıklar dilatasyon merteğinin üstünden derz yüzüne kadar uzanır
                for (int i = Asiklar.Count - 1; i >= 0; i--)
                {
                    var p = Kes(Asiklar[i], Serit(g / 2)); if (p == null) continue;
                    Asiklar.RemoveAt(i); Asiklar.InsertRange(i, p);
                }
                // mertek / kırım / mahya: dilatasyon merteğinin yüzünde biter; birleşim noktasında (dilatasyon merteği ekseninde) dikme
                var kesisim = new List<(int Taraf, double T)>();
                double ua = g / 2 + DikmeKenarPayi;   // dilatasyon merteği ve dikmeleri derz kenarından 20 cm içeride; aşıklar derze 20 cm konsol
                for (int i = Mertekler.Count - 1; i >= 0; i--)
                {
                    var m = Mertekler[i];
                    var p = Kes(m, Serit(g / 2)); if (p == null) continue;   // derz sınırına kadar uzanır (dilatasyon merteğinin üstünden / yanından geçer)
                    double dx = m.X2 - m.X1, dy = m.Y2 - m.Y1, du = dus ? dx : dy;
                    if (Math.Abs(du) > 1e-6)
                        foreach (int s in new[] { -1, 1 })
                        {
                            double t = ((C + s * ua) - (dus ? m.X1 : m.Y1)) / du;
                            if (t < -1e-6 || t > 1 + 1e-6) continue;
                            double px = m.X1 + dx * t, py = m.Y1 + dy * t;
                            if (p.Any(q => UzakCubuk(q, px, py) < 2 * em + 0.02)) kesisim.Add((s, dus ? py : px));
                        }
                    Mertekler.RemoveAt(i); Mertekler.InsertRange(i, p);
                }
                // derzin iki yanında dilatasyon merteği (çatı içinde kalan aralıklarda; kırık çizgilerinde ve ızgarada bölünür)
                foreach (int s in new[] { -1, 1 })
                {
                    double u = R(C + s * ua);
                    var ar = Yuzey.Araliklar(!dus, u, dus ? Y0 : X0, dus ? Y1 : X1, (x, y) => Yuzey.Icinde(x, y) && !Yuzey.OlukIcinde(x, y));
                    foreach (var (a, b) in ar)
                    {
                        if (b - a < 0.30) continue;
                        var tl = new List<double> { a, b };
                        tl.AddRange((dus ? GY : GX).Where(v => v > a + 0.05 && v < b - 0.05));
                        tl.AddRange(kesisim.Where(k => k.Taraf == s && k.T > a + 0.05 && k.T < b - 0.05).Select(k => k.T));
                        foreach (var k in kiriklar)
                        {
                            double ku = dus ? k.X2 - k.X1 : k.Y2 - k.Y1; if (Math.Abs(ku) < 1e-6) continue;
                            double t = (u - (dus ? k.X1 : k.Y1)) / ku; if (t < 0 || t > 1) continue;
                            double v = dus ? k.Y1 + (k.Y2 - k.Y1) * t : k.X1 + (k.X2 - k.X1) * t;
                            if (v > a + 0.05 && v < b - 0.05) tl.Add(v);
                        }
                        var ts = tl.OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 0.25) l.Add(v); else if (Math.Abs(v - b) < 1e-9) l[^1] = v; return l; });
                        // ızgara aralığını aşan parçalar bölünür
                        var tam = new List<double> { ts[0] };
                        for (int i = 1; i < ts.Count; i++)
                        {
                            int n = Math.Max(1, (int)Math.Ceiling((ts[i] - ts[i - 1]) / IzgaraMaks - 1e-9));
                            for (int k = 1; k <= n; k++) tam.Add(ts[i - 1] + (ts[i] - ts[i - 1]) * k / n);
                        }
                        for (int i = 0; i + 1 < tam.Count; i++)
                        {
                            double v1 = tam[i], v2 = tam[i + 1];
                            double x1 = dus ? u : v1, y1 = dus ? v1 : u, x2 = dus ? u : v2, y2 = dus ? v2 : u;
                            var c = new Cubuk(R(x1), R(y1), R(x2), R(y2), CubukTuru.Mertek, (v2 - v1) / CosAt((x1 + x2) / 2, (y1 + y2) / 2));
                            Mertekler.Add(c); DilatasyonMertekleri.Add(c);
                            if (i > 0) _dilDikme.Add((R(x1), R(y1)));
                        }
                    }
                }
            }
        }

        public sealed record Delik(double X0, double Y0, double X1, double Y1, bool Baca, double Pay, bool Kopru = false, int Grup = 0)
        {
            public double Ax0 => X0 - Pay; public double Ay0 => Y0 - Pay; public double Ax1 => X1 + Pay; public double Ay1 => Y1 + Pay;
            public bool Icinde(double x, double y, double tol = 0.005) => x > Ax0 - tol && x < Ax1 + tol && y > Ay0 - tol && y < Ay1 + tol;
        }
        public List<Delik> Delikler { get; } = new();
        /// <summary>Çizimde gösterilen tek tek baca / hacim nesneleri (birleştirilmeden önce); Delikler yapısal açıklıklardır (yakınlar birleşik).</summary>
        public List<CatiDeligi> DelikNesneleri { get; } = new();
        private readonly List<(double X, double Y)> _delikDikme = new();
        /// <summary>Kesilen aşıkları taşıyan yan çerçeveler (açıklık = dikmeler / aşıklar arası).</summary>
        public List<(Cubuk C, double Aciklik)> YanCerceveler { get; } = new();
        /// <summary>Delik çerçevesi: Tur = Asik → aşık profili (yan çerçeve / kenar aşığı), Tur = Mertek → boyunduruk (mertek profili).</summary>
        public List<Cubuk> Cerceveler { get; } = new();
        public bool DelikIcinde(double x, double y, double tol = 0.005) => Delikler.Any(d => d.Icinde(x, y, tol));

        /// <summary>Doğru parçasının açıklık dışında kalan parçaları (Liang–Barsky ile kesilen aralık çıkarılır).</summary>
        private static List<Cubuk> Kes(Cubuk c, Delik d0, double yarim = 0)
        {
            // eleman gövdesi (yarım genişlik) açıklığa girmesin: açıklık yarım genişlik kadar büyütülerek kesilir
            var d = d0 with { Pay = d0.Pay + yarim };
            double dx = c.X2 - c.X1, dy = c.Y2 - c.Y1, t0 = 0, t1 = 1;
            bool Sinir(double p, double q) { if (Math.Abs(p) < 1e-12) return q >= 0; double r = q / p; if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; } else { if (r < t0) return false; if (r < t1) t1 = r; } return true; }
            if (!(Sinir(-dx, c.X1 - d.Ax0) && Sinir(dx, d.Ax1 - c.X1) && Sinir(-dy, c.Y1 - d.Ay0) && Sinir(dy, d.Ay1 - c.Y1)) || t1 - t0 < 1e-6) return null;
            var l = new List<Cubuk>();
            double L = c.PlanBoy;
            void Ekle(double a, double b)
            {
                if ((b - a) * L < 0.05) return;
                double x1 = R(c.X1 + dx * a), y1 = R(c.Y1 + dy * a), x2 = R(c.X1 + dx * b), y2 = R(c.Y1 + dy * b);
                l.Add(c with { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Boy = c.Boy * (b - a) });
            }
            Ekle(0, t0); Ekle(t1, 1);
            return l;
        }

        /// <summary>
        /// Çatıyı kesen baca / hacim: açıklıktaki (nesne + pay) aşık, mertek ve kırık elemanları kesilir; kesilen aşık uçları açıklığın iki
        /// yanındaki yan çerçevelere (aşık profili, komşu sağlam aşıklara kadar) oturur, alt ve üst kenarda kenar aşığı; mertek kesilirse
        /// kenarlarda komşu mertekler arasında boyunduruk (mertek profili). Açıklıktaki dikmeler kaldırılır.
        /// </summary>
        private void DelikleriUygula()
        {
            Delikler.Clear(); Cerceveler.Clear(); _delikDikme.Clear(); YanCerceveler.Clear(); DelikNesneleri.Clear();
            DelikNesneleri.AddRange((G.Delikler ?? new()).Where(cd => cd.En > 0.05 && cd.Boy > 0.05).Select(cd => new CatiDeligi
            { X0 = Math.Min(cd.X0, cd.X1), Y0 = Math.Min(cd.Y0, cd.Y1), X1 = Math.Max(cd.X0, cd.X1), Y1 = Math.Max(cd.Y0, cd.Y1), Baca = cd.Baca }));
            double pay = Math.Max(0, G.DelikPayi);
            foreach (var cd in DelikBul.Birlestir(G.Delikler))
                if (cd.Kopru ? cd.En > 1e-3 && cd.Boy > 1e-3 : cd.En > 0.05 && cd.Boy > 0.05) Delikler.Add(new Delik(cd.X0, cd.Y0, cd.X1, cd.Y1, cd.Baca, pay, cd.Kopru, cd.Grup));
            foreach (var d in Delikler)
            {
                double cx = (d.X0 + d.X1) / 2, cy = (d.Y0 + d.Y1) / 2;
                bool xB = Yuzey.Uzaklik(cx, cy).Duzlem.Eksen == 'y';      // aşıklar x boyunca (eğim y yönünde)
                bool mertekKesik = false;
                _ = mertekKesik;
                var egikUc = new List<(int I, double X, double Y, double Dx, double Dy)>();   // kesilen kırım / dere uç dikmeleri (çerçeve hattına kaydırılır)
                for (int i = Asiklar.Count - 1; i >= 0; i--)
                {
                    var p = Kes(Asiklar[i], d, AsikP.B / 2000); if (p == null) continue;
                    Asiklar.RemoveAt(i); Asiklar.InsertRange(i, p);
                }
                for (int i = Mertekler.Count - 1; i >= 0; i--)
                {
                    var p = Kes(Mertekler[i], d, MertekP.B / 2000); if (p == null) continue;
                    if (Mertekler[i].Tur == CubukTuru.Mertek) mertekKesik = true;
                    // kesilen ucun 10 cm dışında dikme (çatı döşemeye oturduğundan boyunduruk yerine)
                    foreach (var q in p)
                        foreach (var (ex, ey, ox, oy) in new[] { (q.X1, q.Y1, q.X2, q.Y2), (q.X2, q.Y2, q.X1, q.Y1) })
                            if (d.Icinde(ex, ey, 0.01 + MertekP.B / 2000))
                            {
                                double l = q.PlanBoy; if (l < 0.15) continue;
                                double ux = (ox - ex) / l, uy = (oy - ey) / l;
                                if (Math.Abs(ux) > 0.05 && Math.Abs(uy) > 0.05) egikUc.Add((_delikDikme.Count, ex + ux * 0.10, ey + uy * 0.10, ux, uy));
                                _delikDikme.Add((R(ex + ux * 0.10), R(ey + uy * 0.10)));
                            }
                    Mertekler.RemoveAt(i); Mertekler.InsertRange(i, p);
                }
                if (d.Kopru) continue;   // köprü yalnız elemanları keser; çerçeveyi asıl açıklıklar kurar
                // u: aşık doğrultusu, v: eğim doğrultusu
                double u0 = xB ? d.Ax0 : d.Ay0, u1 = xB ? d.Ax1 : d.Ay1, v0 = xB ? d.Ay0 : d.Ax0, v1 = xB ? d.Ay1 : d.Ax1;
                Cubuk C(double ua, double va, double ub, double vb, CubukTuru t)
                {
                    double x1 = xB ? ua : va, y1 = xB ? va : ua, x2 = xB ? ub : vb, y2 = xB ? vb : ub, l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
                    return new Cubuk(R(x1), R(y1), R(x2), R(y2), t, l / CosAt((x1 + x2) / 2, (y1 + y2) / 2));
                }
                // u hattında açıklık ortasından vh'ye giderken çatı içinde kalınan son v (açıklık çatı kenarını aşıyorsa çerçeve kenarda biter)
                double CatidaKal(double u, double vm, double vh)
                {
                    bool Ic(double v) => xB ? Yuzey.IcindeVeyaSinirda(u, v, 0.01) : Yuzey.IcindeVeyaSinirda(v, u, 0.01);
                    if (Ic(vh)) return vh;
                    double a = vm, b = vh;
                    for (int k = 0; k < 30; k++) { double m = (a + b) / 2; if (Ic(m)) a = m; else b = m; }
                    return Math.Round(a, 3);
                }
                // u konumunda açıklığın altındaki / üstündeki ilk aşık hattı (yan çerçeve buralara oturur)
                double Komsu(double u, bool alt)
                {
                    var vs = Asiklar.Where(a => a.XBoyunca == xB && (xB ? Math.Min(a.X1, a.X2) : Math.Min(a.Y1, a.Y2)) <= u + 0.01 && (xB ? Math.Max(a.X1, a.X2) : Math.Max(a.Y1, a.Y2)) >= u - 0.01)
                        .Select(a => xB ? a.Y1 : a.X1).Where(v => alt ? v < v0 - 0.01 && v > v0 - 1.5 * AsikAraligiEgik : v > v1 + 0.01 && v < v1 + 1.5 * AsikAraligiEgik).ToList();
                    return vs.Count == 0 ? (alt ? v0 : v1) : (alt ? vs.Max() : vs.Min());
                }
                // baca: yan çerçeve aşık profili, alt / üstteki sağlam aşıklara oturur (≤ 2 m); daha uzunsa hacim gibi çözülür
                bool kucuk = d.Baca && new[] { u0, u1 }.All(u => Komsu(u, false) - Komsu(u, true) <= 2.0);
                if (kucuk)
                {
                    double ea = AsikP.B / 2000;
                    foreach (var u in new[] { u0 - ea, u1 + ea })
                    {
                        var yc = C(u, Komsu(u, true), u, Komsu(u, false), CubukTuru.Asik);
                        Cerceveler.Add(yc); YanCerceveler.Add((yc, yc.Boy));
                    }
                }
                else
                {
                    // çatıyı kesen hacim: yan çerçeveler mertek profili, açıklığın yarım profil dışında; uçlarda (köşelerin 10 cm dışında)
                    // ve ızgara aralığını geçmeyecek sıklıkta dikmeler
                    double e = MertekP.B / 2000;
                    foreach (var u in new[] { u0 - e, u1 + e })
                    {
                        // açıklık çatı kenarını aşıyorsa yan çerçeve çatı kenarında biter (dikmesi saçakta)
                        double va = CatidaKal(u, (v0 + v1) / 2, v0 - e - 0.10), vb = CatidaKal(u, (v0 + v1) / 2, v1 + e + 0.10);   // kesilen mertek uç dikmeleriyle aynı hizada
                        if (vb - va < 0.30) continue;
                        var yc = C(u, va, u, vb, CubukTuru.Mertek);
                        Cerceveler.Add(yc);
                        int n = Math.Max(1, (int)Math.Ceiling((vb - va) / IzgaraMaks - 1e-9));
                        YanCerceveler.Add((yc, yc.Boy / n));
                        for (int k = 0; k <= n; k++) { double v = va + (vb - va) * k / n; _delikDikme.Add(xB ? (R(u), R(v)) : (R(v), R(u))); }
                    }
                }
                // eğik (kırım / dere) uç dikmesi, 15 cm içindeyse eleman doğrultusunda yan çerçeve / uç dikme hattına kaydırılır: ayrı aks oluşmaz
                if (!kucuk)
                {
                    double e = MertekP.B / 2000;
                    var uH = new[] { u0 - e, u1 + e }; var vH = new[] { v0 - e - 0.10, v1 + e + 0.10 };
                    foreach (var (ii, px, py, dx, dy) in egikUc)
                    {
                        double pu = xB ? px : py, pv = xB ? py : px, du = xB ? dx : dy, dv = xB ? dy : dx, tBest = double.MaxValue;
                        foreach (var uf in uH) { double t = (uf - pu) / du; if (Math.Abs(t) <= 0.15 && Math.Abs(t) < Math.Abs(tBest)) tBest = t; }
                        foreach (var vf in vH) { double t = (vf - pv) / dv; if (Math.Abs(t) <= 0.15 && Math.Abs(t) < Math.Abs(tBest)) tBest = t; }
                        if (tBest != double.MaxValue) _delikDikme[ii] = (R(px + dx * tBest), R(py + dy * tBest));
                    }
                }
                // kenar aşıkları (kaplama kenarı): açıklığın alt ve üst kenarında, yan çerçeveler arasında; kenarın 20 cm yakınında sağlam aşık varsa gerekmez
                double eb = AsikP.B / 2000;
                foreach (var (v, s) in new[] { (v0 - eb, -1.0), (v1 + eb, 1.0) })
                {
                    bool yakin = Asiklar.Any(a => a.XBoyunca == xB && Math.Abs((xB ? a.Y1 : a.X1) - v) < 0.20
                        && (xB ? Math.Min(a.X1, a.X2) : Math.Min(a.Y1, a.Y2)) <= u0 + 0.01 && (xB ? Math.Max(a.X1, a.X2) : Math.Max(a.Y1, a.Y2)) >= u1 - 0.01);
                    double um = (u0 + u1) / 2;
                    if (!yakin && Yuzey.IcindeVeyaSinirda(xB ? um : v, xB ? v : um, 0.01)) Cerceveler.Add(C(u0, v, u1, v, CubukTuru.Asik));
                }
            }
            // çokgen açıklık: bir açıklığın çerçevesi komşu açıklığın (veya köprünün) içine giriyorsa orada kesilir; tamamen içindeyse kalkar
            if (Delikler.Count > 1)
                for (int i = Cerceveler.Count - 1; i >= 0; i--)
                {
                    var parca = new List<Cubuk> { Cerceveler[i] };
                    foreach (var d in Delikler)
                    {
                        var yeni = new List<Cubuk>();
                        foreach (var q in parca) { var p = Kes(q, d, -0.01); if (p == null) yeni.Add(q); else yeni.AddRange(p); }
                        parca = yeni;
                    }
                    if (parca.Count == 1 && ReferenceEquals(parca[0], Cerceveler[i])) continue;
                    Cerceveler.RemoveAt(i); Cerceveler.InsertRange(i, parca.Where(q => q.PlanBoy > 0.10));
                }
            _delikDikme.RemoveAll(p => DelikIcinde(p.X, p.Y, 0.01));
        }

        private void AsikAcikligiBul()
        {
            AsikAciklik = Kirma ? IzgaraMaks : (G.EgimYDogrultusunda ? MaksAralik(GX) : MaksAralik(GY));
            if (AsikAciklik <= 0) AsikAciklik = IzgaraMaks;
        }

        public static CatiYuzey YuzeyKur(CatiGirdi g)
        {
            var cokgen = g.Cokgenler != null && g.Cokgenler.Count > 0 && g.Tip == CatiTipi.Kirma
                ? g.Cokgenler.Select(c => c.Select(p => (X: p[0], Y: p[1])).ToList()).ToList()
                : null;
            double bantE = g.BantEgimYuzde > 0.5 ? g.BantEgimYuzde : g.EgimYuzde;
            var w = (g.YuzeyEgimleri ?? new()).Where(y => y.Egim > 0 && g.EgimYuzde > 0).Select(y => (Eksen: y.Eksen == "y" ? 'y' : 'x', y.C, y.Isaret, W: y.Egim / (y.Bant ? bantE : g.EgimYuzde))).ToList();
            if (cokgen != null) return CatiYuzey.Olustur(cokgen, null, (g.IcSacaklar ?? new()).Select(c => c.Select(p => (X: p[0], Y: p[1])).ToList()).ToList(), w);
            if (g.PlanX < 1 || g.PlanY < 1) throw new ArgumentException("Çatı boyutları en az 1 m olmalı.");
            double x0 = g.PlanOrjinX, y0 = g.PlanOrjinY, x1 = x0 + g.PlanX, y1 = y0 + g.PlanY;
            var dort = new List<List<(double X, double Y)>> { new() { (x0, y0), (x1, y0), (x1, y1), (x0, y1) } };
            if (g.Tip == CatiTipi.Kirma) return CatiYuzey.Olustur(dort, null, null, w);
            bool yEgim = g.EgimYDogrultusunda;   // eğim Y yönünde → saçaklar yatay kenarlar
            return CatiYuzey.Olustur(dort, k =>
            {
                if (k.Yatay != yEgim) return false;
                if (g.Tip == CatiTipi.Besik) return true;
                return yEgim ? Math.Abs(k.Y1 - y0) < 1e-6 : Math.Abs(k.X1 - x0) < 1e-6;   // tek eğimli: alçak kenar
            }, null, w);
        }

        /// <summary>Noktadaki yüzey eğimi (tan): parapet bandı, oluk tabanı veya bulunduğu düzlemin eğimi.</summary>
        public double TanAt(double x, double y)
        {
            bool bant = BantVar && Yuzey.Bantta(x, y);
            if (!bant && Yuzey.OlukIcinde(x, y)) return 0;
            double t = bant ? TanB : Tan;
            return Yuzey.FarkliEgimVar ? t * Yuzey.W(Yuzey.Uzaklik(x, y).Duzlem) : t;
        }
        public double TanAt(Duzlem d) => (BantVar && Yuzey.BantDuzlemi(d) ? TanB : Tan) * Yuzey.W(d);
        public double CosAt(double x, double y) => !Yuzey.FarkliEgimVar && BantVar && Yuzey.Bantta(x, y) ? CosB : Yuzey.FarkliEgimVar ? 1 / Math.Sqrt(1 + Math.Pow(TanAt(x, y), 2)) : Cos;

        /// <summary>Eğik çatı alanı (farklı eğimli yüzeylerde örnekleme ile).</summary>
        private double EgikAlan()
        {
            double adim = Math.Max(Math.Sqrt((X1 - X0) * (Y1 - Y0) / 160000), 0.02), a = 0;
            for (double x = X0 + adim / 2; x < X1; x += adim)
                for (double y = Y0 + adim / 2; y < Y1; y += adim)
                    if (Yuzey.Icinde(x, y)) a += adim * adim / CosAt(x, y);
            return a;
        }

        /// <summary>
        /// Çubuğun iki ucundaki alt kotu. Uçlar çoğu zaman bölge sınırındadır (saçak, dere kenarı, kırım); kot uçtan içeride iki noktadan
        /// doğrusal uzatılarak bulunur (eleman tek bir düzlemde ya da kırık hattı boyunca olduğundan kot eksen boyunca doğrusaldır).
        /// </summary>
        public (double Z1, double Z2) ZUc(Cubuk m)
        {
            double l = m.PlanBoy;
            if (l < 0.25) return (Z(m.X1, m.Y1), Z(m.X2, m.Y2));
            double e = Math.Min(0.08, l / 4), ux = (m.X2 - m.X1) / l, uy = (m.Y2 - m.Y1) / l;
            double za = Z(m.X1 + ux * e, m.Y1 + uy * e), zb = Z(m.X2 - ux * e, m.Y2 - uy * e), eg = (zb - za) / (l - 2 * e);
            return (za - eg * e, zb + eg * e);
        }

        /// <summary>Mertek alt kotu (döşeme üstünden, m).</summary>
        public double Z(double x, double y) => BantVar && Yuzey.Bantta(x, y) ? Z0B + TanB * Yuzey.D(x, y) : Yuzey.OlukIcinde(x, y) ? Math.Min(Z0, Z0B) : Z0 + Tan * Yuzey.D(x, y);

        // ------------------------------------------------------------------ ızgara
        private void Izgara()
        {
            double ax = G.KolonMaksAraligi, ay = G.MertekMaksAraligi;
            if (Kirma) ax = ay = Math.Min(ax, ay);
            else if (G.EgimYDogrultusunda) (ax, ay) = (ay, ax);       // eğim Y yönünde: mertekler x-ızgara çizgilerinde, dikmeler y boyunca
            IzgaraMaks = Math.Max(ax, ay);
            // dilatasyon hattı ızgaraya zorunlu nokta: aralıklar derzden itibaren eşit bölünür (derz hattındaki ızgara elemanı kesilir,
            // yerini derzin iki yanındaki dilatasyon mertekleri alır)
            List<(bool Dusey, double C)> dil; try { dil = string.IsNullOrWhiteSpace(G.Dilatasyon) ? new() : DilatasyonOku(G.Dilatasyon, G.MimariAkslar, () => AksReferans(G)); } catch { dil = new(); }
            Bol(Yuzey.Cokgenler.SelectMany(c => c.Select(p => p.X)).Concat(dil.Where(d => d.Dusey).Select(d => d.C)), Yuzey.Kiriklar.SelectMany(k => new[] { k.X1, k.X2 }), ax, GX);
            Bol(Yuzey.Cokgenler.SelectMany(c => c.Select(p => p.Y)).Concat(dil.Where(d => !d.Dusey).Select(d => d.C)), Yuzey.Kiriklar.SelectMany(k => new[] { k.Y1, k.Y2 }), ay, GY);
            YuzeyBazli = Kirma && G.YuzeyBazliMertek && !BantVar && !Yuzey.OlukVar;
            if (YuzeyBazli) YuzeyHatlari(Math.Min(ax, ay));
        }

        // ------------------------------------------------------------------ yüzey bazlı düzen (kırma çatı)
        /// <summary>Kırma çatıda yüzey bazlı düzen etkin mi (iç saçak / parapet bandı olan çatılarda eski tek ızgara kullanılır).</summary>
        public bool YuzeyBazli { get; private set; }
        /// <summary>Her çatı yüzeyinin mertek hatları: saçak ekseni boyunca konumlar (y-yüzeyinde x, x-yüzeyinde y).</summary>
        private readonly List<(Duzlem Dz, List<double> P)> _yuzeyHat = new();
        /// <summary>Dikme halkaları: saçaktan eşdeğer uzaklıklar (m). Bütün yüzeylerde aynı yükseklikte, aşık halkaları gibi çatıyı dolanır.</summary>
        private readonly List<double> _halka = new();
        private double _mertekAraligi;

        private static bool Ayni(Duzlem a, Duzlem b) => a.Eksen == b.Eksen && a.Isaret == b.Isaret && Math.Abs(a.C - b.C) < 1e-3;

        /// <summary>Hat üzerinde verilen yüzeyde kalan aralıklar (mertek olacak parçalar).</summary>
        private List<(double A, double B)> YuzeyAraligi(Duzlem f, double p)
        {
            bool xB = f.Eksen == 'x';
            return Yuzey.Araliklar(xB, p, xB ? X0 : Y0, xB ? X1 : Y1, (x, y) =>
            {
                if (!Yuzey.IcindeVeyaSinirda(x, y)) return false;
                var (d, q) = Yuzey.Uzaklik(x, y);
                return d > 2e-3 && Ayni(q, f);
            }).Where(a => a.B - a.A >= 0.30).ToList();
        }

        /// <summary>
        /// Yüzey bazlı düzen. (1) Dikme halkaları saçaktan eşit eşdeğer uzaklıkta (en çok s). (2) Her kırım / derede düğümler: uçlar ve
        /// halkaların kırımı kestiği noktalar. (3) Her düğümden iki komşu yüzeye birer mertek hattı çıkar (y-yüzeyinde düşey, x-yüzeyinde
        /// yatay): iki yandan gelen kısa mertekler kırımda aynı düğümde, tek dikmenin üstünde buluşur. (4) Mahya altında kalan aralık
        /// iki yüzeyde aynı konumlarla eşit bölünür (karşılıklı mertekler mahyada aynı dikmede birleşir).
        /// </summary>
        private void YuzeyHatlari(double s)
        {
            var yuzler = Yuzey.Duzlemler.Where(d => d.Eksen == 'x' || d.Eksen == 'y').ToList();
            foreach (var d in yuzler) _yuzeyHat.Add((d, new List<double>()));
            List<double> P(Duzlem d) => _yuzeyHat.FirstOrDefault(q => Ayni(q.Dz, d)).P;
            double wMin = Math.Min(1, yuzler.Select(d => Yuzey.W(d)).DefaultIfEmpty(1).Min());
            int nh = Math.Max(1, (int)Math.Ceiling(Yuzey.DMax / (s * wMin) - 1e-9));
            for (int k = 1; k < nh; k++) _halka.Add(Yuzey.DMax * k / nh);

            var mahyalar = new List<(Kirik K, Duzlem A, Duzlem B)>();
            var halkaDugum = new List<(double X, double Y, Duzlem A, Duzlem B)>();
            foreach (var k in Yuzey.Kiriklar)
            {
                if (k.Tur == KirikTuru.IcSacak || k.Boy < 1e-3) continue;
                double mx = (k.X1 + k.X2) / 2, my = (k.Y1 + k.Y2) / 2, nx = -(k.Y2 - k.Y1) / k.Boy, ny = (k.X2 - k.X1) / k.Boy;
                var a = Yuzey.Uzaklik(mx + nx * 0.005, my + ny * 0.005).Duzlem; var b = Yuzey.Uzaklik(mx - nx * 0.005, my - ny * 0.005).Duzlem;
                var ts = new List<double> { 0, 1 };
                if (k.Tur != KirikTuru.Mahya)
                {
                    double da = Yuzey.D(k.X1, k.Y1), db = Yuzey.D(k.X2, k.Y2), eks = Math.Max(Math.Abs(k.X2 - k.X1), Math.Abs(k.Y2 - k.Y1));
                    if (Math.Abs(db - da) > 1e-6)
                        foreach (var e in _halka)
                        {
                            double t = (e - da) / (db - da);
                            // uca 45 cm'den yakın halka düğümü atılır (uçta zaten düğüm var; 45 cm'lik kısa mertek / çift dikme oluşmasın)
                            if (t * eks > 0.45 && (1 - t) * eks > 0.45) ts.Add(t);
                        }
                }
                else mahyalar.Add((k, a, b));
                foreach (var t in ts)
                {
                    double x = R(k.X1 + (k.X2 - k.X1) * t), y = R(k.Y1 + (k.Y2 - k.Y1) * t);
                    if (t > 0 && t < 1) { halkaDugum.Add((x, y, a, b)); continue; }
                    foreach (var f in new[] { a, b }) P(f)?.Add(f.Eksen == 'y' ? x : y);
                }
            }
            // kalkan kenar (eğime paralel yüksek / alçak kenar): kenar boyunca mertek
            foreach (var k in Yuzey.Kenarlar.Where(k => !k.Sacak))
                foreach (var (dz, p) in _yuzeyHat)
                    if ((dz.Eksen == 'x') == k.Yatay) p.Add(k.Yatay ? k.Y1 : k.X1);
            // halka düğümleri: hattı zorunlu bir hatta (kırık ucu, kalkan) 45 cm'den yakın düşen düğüm atılır (dip dibe iki mertek olmasın)
            var zorunlu = _yuzeyHat.Select(q => (q.Dz, P: q.P.ToList())).ToList();
            foreach (var (x, y, a, b) in halkaDugum)
            {
                bool yakin = false;
                foreach (var f in new[] { a, b })
                {
                    double v = f.Eksen == 'y' ? x : y;
                    var z = zorunlu.FirstOrDefault(q => Ayni(q.Dz, f)).P;
                    if (z != null && z.Any(q => Math.Abs(q - v) > 0.02 && Math.Abs(q - v) < 0.45)) yakin = true;
                }
                if (yakin) continue;
                foreach (var f in new[] { a, b }) P(f)?.Add(f.Eksen == 'y' ? x : y);
            }
            // mahyanın iki yüzeyinde aynı hatlar
            foreach (var (k, a, b) in mahyalar)
            {
                var pa = P(a); var pb = P(b); if (pa == null || pb == null || a.Eksen != b.Eksen) continue;
                double u1 = a.Eksen == 'y' ? Math.Min(k.X1, k.X2) : Math.Min(k.Y1, k.Y2), u2 = a.Eksen == 'y' ? Math.Max(k.X1, k.X2) : Math.Max(k.Y1, k.Y2);
                var ortak = pa.Concat(pb).Where(v => v > u1 + 0.02 && v < u2 - 0.02).ToList();
                pa.AddRange(ortak); pb.AddRange(ortak);
            }
            // sırala, tekrarları at; ucu mahyaya çıkan boş aralıkları eşit böl
            bool MahyayaCikar(Duzlem f, double p)
            {
                foreach (var (a, b) in YuzeyAraligi(f, p))
                    foreach (var t in new[] { a, b })
                    {
                        double x = f.Eksen == 'x' ? t : p, y = f.Eksen == 'x' ? p : t;
                        if (Yuzey.Kiriklar.Any(k => k.Tur == KirikTuru.Mahya && Uzak(k, x, y) < 0.03)) return true;
                    }
                return false;
            }
            foreach (var (dz, p) in _yuzeyHat)
            {
                var sirali = p.OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 0.02) l.Add(R(v)); return l; });
                var tam = new List<double>();
                for (int i = 0; i < sirali.Count; i++)
                {
                    tam.Add(sirali[i]);
                    if (i + 1 == sirali.Count) break;
                    double bos = sirali[i + 1] - sirali[i], orta = (sirali[i] + sirali[i + 1]) / 2;
                    if (YuzeyAraligi(dz, orta).Count == 0) continue;           // bu aralıkta yüzey yok
                    if (bos > s * 1.2 || (bos > s + 1e-6 && MahyayaCikar(dz, orta)))
                    {
                        int n = (int)Math.Ceiling(bos / s - 1e-9);
                        for (int k = 1; k < n; k++) tam.Add(R(sirali[i] + bos * k / n));
                        bos /= n;
                    }
                    _mertekAraligi = Math.Max(_mertekAraligi, bos);
                }
                p.Clear(); p.AddRange(tam);
            }
            // dilatasyon ve aks için başlangıç hat listesi (dikmeler yerleşince dikme sıralarıyla değiştirilir)
            void Yaz(List<double> g, char eksen)
            {
                g.Clear();
                foreach (var v in _yuzeyHat.Where(q => q.Dz.Eksen == eksen).SelectMany(q => q.P).OrderBy(v => v)) if (g.Count == 0 || v - g[^1] > 0.25) g.Add(v);
            }
            Yaz(GX, 'y'); Yaz(GY, 'x');
        }

        /// <summary>Zorunlu koordinatlar (saçak köşeleri) + kırık çizgisi uçları; yakın olanlar birleştirilir, aralar eşit bölünür.</summary>
        private static void Bol(IEnumerable<double> zorunlu, IEnumerable<double> istege, double maks, List<double> liste)
        {
            var z = zorunlu.Select(v => Math.Round(v, 3)).Distinct().OrderBy(v => v).ToList();
            var kes = new List<double>();
            foreach (var v in z) if (kes.Count == 0 || v - kes[^1] > 0.30) kes.Add(v);
            if (z[^1] - kes[^1] > 1e-6) kes[^1] = z[^1];
            // birbirine yakın isteğe bağlı koordinatlardan (gizli derenin iki kenarı gibi) çatı ortasına yakın olan seçilir:
            // soldan sağa sırayla seçmek bir yanda dış, öbür yanda iç kenarı alıp köşeleri bozuyordu (simetrik seçim)
            double orta = (z[0] + z[^1]) / 2;
            foreach (var v in istege.Select(v => Math.Round(v, 3)).Distinct().OrderBy(v => Math.Abs(v - orta)).ThenBy(v => v))
                if (kes.All(k => Math.Abs(k - v) > Math.Min(0.8, maks * 0.4))) kes.Add(v);
            kes.Sort();
            for (int i = 0; i + 1 < kes.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((kes[i + 1] - kes[i]) / maks - 1e-9));
                for (int k = 0; k < n; k++) liste.Add(kes[i] + (kes[i + 1] - kes[i]) * k / n);
            }
            liste.Add(kes[^1]);
        }

        private static double MaksAralik(List<double> l) => l.Count < 2 ? 0 : l.Zip(l.Skip(1), (a, b) => b - a).Max();

        // ------------------------------------------------------------------ aşıklar
        private void AsiklariYerlestir()
        {
            // ilk aşık ekseni mertek ucundan d0 = 5 cm + b/2 içeride; sonrakiler kullanıcının verdiği eğik aralıkla (tam değer),
            // artan pay mahya tarafında kalır (son aşık mahyadan en az 12 cm önce)
            double dMax = Yuzey.DMax, d0 = AsikKenarPayi;
            AsikAraligiEgik = G.AsikAraligi; AsikAraligiYatay = AsikAraligiEgik * Cos;
            foreach (var dz in Yuzey.Duzlemler)
            {
                bool xB = dz.Eksen == 'y';      // y-düzleminde aşık x boyunca uzanır
                // farklı eğimli yüzeyde plan aralığı o yüzeyin eğimine göre (eğik aralık her yüzeyde aynı); w: eşdeğer uzaklık oranı
                double w = Yuzey.W(dz), ay = w == 1 && !(BantVar && Yuzey.BantDuzlemi(dz)) ? AsikAraligiYatay : AsikAraligiEgik / Math.Sqrt(1 + Math.Pow(TanAt(dz), 2));
                int n = Math.Max(1, (int)Math.Floor((dMax / w - d0 - 0.12) / ay + 1e-9) + 1);
                for (int k = 0; k < n; k++)
                {
                    double d = d0 + k * ay, v = dz.C + dz.Isaret * d;
                    if (v < (xB ? Y0 : X0) - 1e-6 || v > (xB ? Y1 : X1) + 1e-6) break;
                    double vt = v;
                    var ar = Yuzey.Araliklar(xB, vt, xB ? X0 : Y0, xB ? X1 : Y1, (x, y) =>
                    {
                        if (!Yuzey.Icinde(x, y)) return false;
                        var (dd, p) = Yuzey.Uzaklik(x, y);
                        return p.Eksen == dz.Eksen && p.Isaret == dz.Isaret && Math.Abs(p.C - dz.C) < 1e-3 && Math.Abs(dd - w * Math.Abs(vt - dz.C)) < 2e-3;
                    });
                    foreach (var (a, b) in ar)
                    {
                        if (b - a < 0.25) continue;
                        double m = (a + b) / 2;
                        if (MahyaUstunde(xB ? m : v, xB ? v : m)) continue;     // mahya kirişi aşık görevi görür
                        Asiklar.Add(xB ? new Cubuk(R(a), R(v), R(b), R(v), CubukTuru.Asik, b - a) : new Cubuk(R(v), R(a), R(v), R(b), CubukTuru.Asik, b - a));
                    }
                }
            }
            // yüksek kenarlar (parapet bandının dış kenarı, tek eğimli çatının üst kenarı): kenar boyunca aşık
            foreach (var k in Yuzey.Kenarlar.Where(k => !k.Sacak))
            {
                double mx = (k.X1 + k.X2) / 2, my = (k.Y1 + k.Y2) / 2;
                // içeri yön kenara dik aranır (kenar üzerindeki nokta da "içinde" sayıldığından paralel deneme yanlış yöne kaydırıyordu)
                var adaylar = k.Yatay ? new[] { (mx, my + 0.02), (mx, my - 0.02) } : new[] { (mx + 0.02, my), (mx - 0.02, my) };
                var ic = adaylar.FirstOrDefault(q => Yuzey.Icinde(q.Item1, q.Item2) && !Yuzey.OlukIcinde(q.Item1, q.Item2));
                if (ic == default) continue;
                var dz = Yuzey.Uzaklik(ic.Item1, ic.Item2).Duzlem;
                if ((dz.Eksen == 'y') != k.Yatay) continue;                       // kenar eğime paralel (kalkan): aşık değil mertek gelir
                // kenardan içeri d0 kadar; köşelerde kırım hattına kadar (uçlardan d0 kısa)
                double ox = Math.Sign(ic.Item1 - mx) * d0, oy = Math.Sign(ic.Item2 - my) * d0;
                double ax = Math.Min(k.X1, k.X2) + (k.Yatay ? d0 : 0) + ox, bx = Math.Max(k.X1, k.X2) - (k.Yatay ? d0 : 0) + ox;
                double ay = Math.Min(k.Y1, k.Y2) + (k.Yatay ? 0 : d0) + oy, by = Math.Max(k.Y1, k.Y2) - (k.Yatay ? 0 : d0) + oy;
                Asiklar.RemoveAll(a => a.XBoyunca == k.Yatay && Math.Abs(k.Yatay ? a.Y1 - ay : a.X1 - ax) < 0.20 && UzakCubuk(a, mx + ox, my + oy) < 0.25);
                Asiklar.Add(new Cubuk(R(ax), R(ay), R(bx), R(by), CubukTuru.Asik, Math.Abs(bx - ax) + Math.Abs(by - ay)));
            }
            AsikAcikligiBul();
        }

        /// <summary>Aşık ekseninin mertek ucundan uzaklığı (m): 5 cm + aşık genişliğinin yarısı.</summary>
        public double AsikKenarPayi => 0.05 + AsikP.B / 2000;
        /// <summary>Mertek ucundaki dikmenin mertek içine kaydırma miktarı (m).</summary>
        public const double DikmeKenarPayi = 0.20;

        private static double R(double v) => Math.Round(v, 3);

        private bool MahyaUstunde(double x, double y) => Yuzey.Kiriklar.Any(k => (k.Tur == KirikTuru.Mahya || k.Tur == KirikTuru.IcSacak) && Uzak(k, x, y) < 0.02);

        private static double Uzak(Kirik k, double x, double y)
        {
            double vx = k.X2 - k.X1, vy = k.Y2 - k.Y1, l = vx * vx + vy * vy;
            double u = l < 1e-12 ? 0 : Math.Clamp(((x - k.X1) * vx + (y - k.Y1) * vy) / l, 0, 1);
            return Math.Sqrt(Math.Pow(x - k.X1 - u * vx, 2) + Math.Pow(y - k.Y1 - u * vy, 2));
        }

        // ------------------------------------------------------------------ mertekler
        private void MertekleriYerlestir()
        {
            void Hat(bool xBoyunca, double sabit)
            {
                char eksen = xBoyunca ? 'x' : 'y';     // x boyunca uzanan mertek, x yönünde eğimli düzlemdedir
                foreach (int isaret in new[] { 1, -1 })
                {
                    var ar = Yuzey.Araliklar(xBoyunca, sabit, xBoyunca ? X0 : Y0, xBoyunca ? X1 : Y1, (x, y) =>
                    {
                        if (!Yuzey.IcindeVeyaSinirda(x, y)) return false;
                        var (d, p) = Yuzey.Uzaklik(x, y);
                        return d > 2e-3 && p.Eksen == eksen && p.Isaret == isaret;
                    });
                    foreach (var (a0, b0) in ar)
                    {
                        double a = R(a0), b = R(b0);
                        if (b - a < 0.30) continue;
                        Mertekler.Add(xBoyunca ? new Cubuk(a, sabit, b, sabit, CubukTuru.Mertek, (b - a) / CosAt(xBoyunca ? (a + b) / 2 : sabit, xBoyunca ? sabit : (a + b) / 2)) : new Cubuk(sabit, a, sabit, b, CubukTuru.Mertek, (b - a) / CosAt(sabit, (a + b) / 2)));
                    }
                }
            }
            if (YuzeyBazli)
            {
                // yüzey bazlı düzen: her yüzeyin kendi hatlarında, yalnız o yüzeyde kalan parça
                foreach (var (dz, pl) in _yuzeyHat)
                    foreach (var p in pl)
                        foreach (var (a0, b0) in YuzeyAraligi(dz, p))
                        {
                            double a = R(a0), b = R(b0);
                            bool xB = dz.Eksen == 'x';
                            double cos = CosAt(xB ? (a + b) / 2 : p, xB ? p : (a + b) / 2);
                            Mertekler.Add(xB ? new Cubuk(a, p, b, p, CubukTuru.Mertek, (b - a) / cos) : new Cubuk(p, a, p, b, CubukTuru.Mertek, (b - a) / cos));
                        }
                return;
            }
            foreach (var y in GY) Hat(true, y);
            foreach (var x in GX) Hat(false, x);
        }

        private void KiriklariYerlestir()
        {
            foreach (var k in Yuzey.Kiriklar)
            {
                if (k.Boy < 0.20) continue;
                if (k.Tur == KirikTuru.IcSacak && Yuzey.OlukVar) continue;   // gizli dere: oluk boyunca ve içinde profil yok
                var tur = k.Tur == KirikTuru.Mahya ? CubukTuru.Mahya : k.Tur == KirikTuru.Kirim ? CubukTuru.Kirim : CubukTuru.Dere;
                var cb = new Cubuk(R(k.X1), R(k.Y1), R(k.X2), R(k.Y2), tur, k.Boy);
                double boy = k.Boy;
                if (k.Tur != KirikTuru.Mahya && k.Tur != KirikTuru.IcSacak)
                {
                    if (Yuzey.FarkliEgimVar) { var (za, zb) = ZUc(cb); boy = Math.Sqrt(k.Boy * k.Boy + (zb - za) * (zb - za)); }
                    else boy = k.Boy * Math.Sqrt(1 + Tan * Tan / 2);
                }
                Mertekler.Add(cb with { Boy = boy });
                if (k.Tur != KirikTuru.Mahya) KirimVar = true;
            }
        }

        /// <summary>
        /// Yüzey bazlı düzende kırım / dere / mahya kirişinin düğümleri (0–1): uçlar ve merteklerin kirişe ulaştığı noktalar.
        /// Aralık dikme aralığının 1,5 katını aşarsa eşit bölünür (kırımda 45° nedeniyle aralık en çok ≈ 1,41 × mertek aralığıdır).
        /// </summary>
        private List<double> KirikDugumleri(Cubuk k)
        {
            double dx = k.X2 - k.X1, dy = k.Y2 - k.Y1, l2 = dx * dx + dy * dy, l = Math.Sqrt(l2);
            var t = new List<double> { 0, 1 };
            if (l < 1e-6) return t;
            foreach (var m in Mertekler.Where(m => m.Tur == CubukTuru.Mertek))
                foreach (var (ex, ey) in new[] { (m.X1, m.Y1), (m.X2, m.Y2) })
                {
                    if (UzakCubuk(k, ex, ey) > 0.03) continue;
                    double u = ((ex - k.X1) * dx + (ey - k.Y1) * dy) / l2;
                    if (u * l > 0.25 && (1 - u) * l > 0.25) t.Add(u);
                }
            t.Sort();
            var tek = new List<double>();
            foreach (var u in t) if (tek.Count == 0 || (u - tek[^1]) * l > 0.25) tek.Add(u); else if (u >= 1) tek[^1] = 1;
            var tam = new List<double> { tek[0] };
            for (int i = 1; i < tek.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((tek[i] - tek[i - 1]) * l / (1.5 * IzgaraMaks) - 1e-9));
                for (int j = 1; j <= n; j++) tam.Add(tek[i - 1] + (tek[i] - tek[i - 1]) * j / n);
            }
            return tam;
        }

        // ------------------------------------------------------------------ dikmeler
        private void DikmeleriYerlestir()
        {
            var nokta = new List<(double X, double Y)>();
            bool dil = true;
            foreach (var (x, y) in _dilDikme) Ekle(x, y);
            dil = false;
            void Ekle(double x, double y)
            {
                if (!Yuzey.IcindeVeyaSinirda(x, y, 2e-3)) return;
                if (DelikIcinde(x, y, 0.01)) return;
                // derz içi ve derze 25 cm'den yakın ızgara noktaları yerine dilatasyon merteği dikmeleri; derzin iki yanı ayrı tutulur
                if (!dil && DilatasyondaMi(x, y, MertekP.B / 2000 + 0.25) && !DilatasyonEkseninde(x, y)) return;
                if (nokta.Any(p => Math.Abs(p.X - x) < 0.25 && Math.Abs(p.Y - y) < 0.25 && DilTaraf(p.X, p.Y) == DilTaraf(x, y))) return;
                nokta.Add((R(x), R(y)));
            }
            if (YuzeyBazli)
            {
                // önce kırık düğümleri (kısa merteklerin kırıma / mahyaya ulaştığı noktalar): yakın adaylar bu düğümlere birleşir
                foreach (var k in Mertekler.Where(m => m.Tur != CubukTuru.Mertek)) foreach (var u in KirikDugumleri(k)) Ekle(k.X1 + (k.X2 - k.X1) * u, k.Y1 + (k.Y2 - k.Y1) * u);
                // mertek boyunca ara dikmeler: yalnız açıklık dikme aralığını aşıyorsa, halka hizasında
                foreach (var m in Mertekler.Where(m => m.Tur == CubukTuru.Mertek))
                {
                    bool xB = m.XBoyunca;
                    var dz = Yuzey.Uzaklik((m.X1 + m.X2) / 2, (m.Y1 + m.Y2) / 2).Duzlem;
                    if (dz.Eksen != (xB ? 'x' : 'y')) continue;
                    double w = Yuzey.W(dz), d1 = dz.Isaret * ((xB ? m.X1 : m.Y1) - dz.C), d2 = dz.Isaret * ((xB ? m.X2 : m.Y2) - dz.C);
                    double alt = Math.Min(d1, d2), ust = Math.Max(d1, d2), son = alt < 0.05 ? alt + DikmeKenarPayi : alt;
                    var sira = _halka.Select(e => e / w).Where(r => r > alt + 0.35 && r < ust - 0.35).OrderBy(r => r).ToList();
                    for (int i = 0; i < sira.Count; i++)
                    {
                        double sonraki = i + 1 < sira.Count ? sira[i + 1] : ust;
                        if (sonraki - son <= IzgaraMaks + 1e-6) continue;       // bu sıra atlanabilir
                        son = sira[i];
                        double t = dz.C + dz.Isaret * sira[i];
                        if (xB) Ekle(t, m.Y1); else Ekle(m.X1, t);
                    }
                }
            }
            else foreach (var x in GX) foreach (var y in GY) Ekle(x, y);
            foreach (var (x, y) in _delikDikme) Ekle(x, y);
            // kırık çizgisine saplanmayan mertek uçları (saçak, dere kenarı, parapet): uçta dikme (sonra 20 cm içeri kaydırılır)
            foreach (var m in Mertekler.Where(m => m.Tur == CubukTuru.Mertek).ToList())
                foreach (var (ex, ey) in new[] { (m.X1, m.Y1), (m.X2, m.Y2) })
                    if (!Mertekler.Any(k => k.Tur != CubukTuru.Mertek && UzakCubuk(k, ex, ey) < 0.03)) Ekle(ex, ey);
            // kırık çizgileri: uçlar ve ızgara ile kesişimler (mesnet aralığı ızgarayı aşmasın)
            foreach (var k in Mertekler.Where(m => m.Tur != CubukTuru.Mertek))
            {
                var t = new List<double> { 0, 1 };
                double dx = k.X2 - k.X1, dy = k.Y2 - k.Y1;
                if (YuzeyBazli) t = KirikDugumleri(k);
                else if (Math.Abs(dx) > 1e-6) foreach (var x in GX) { double u = (x - k.X1) / dx; if (u > 0.02 && u < 0.98) t.Add(u); }
                else foreach (var y in GY) { double u = (y - k.Y1) / dy; if (u > 0.02 && u < 0.98) t.Add(u); }
                t.Sort();
                foreach (var u in t) Ekle(k.X1 + dx * u, k.Y1 + dy * u);
                var ms = t.Select(u => u * k.PlanBoy).ToList();
                if (k.Tur == CubukTuru.Mahya) MahyaAciklik = Math.Max(MahyaAciklik, MaksAralik(ms));
                else KirimAciklik = Math.Max(KirimAciklik, MaksAralik(ms));
            }
            double levha = (BaslikLevhaT + G.TabanLevhaT) / 1000;
            var boylar = new List<(double X, double Y, double Boy)>();
            bool Cati(double px, double py) => Yuzey.Icinde(px, py) && !Yuzey.OlukIcinde(px, py);
            bool Uzerinde(double px, double py, double qx, double qy) => Mertekler.Any(m => UzakCubuk(m, px, py) < 0.03 && UzakCubuk(m, qx, qy) < 0.01);
            var kaydirilmis = new List<(double X, double Y)>();
            foreach (var (x0, y0) in nokta)
            {
                // çatı bölgesinin kenarındaki (saçak, parapet, dere kenarı) dikme: taşıdığı eleman boyunca 20 cm içeri
                double e = DikmeKenarPayi, sx = 0, sy = 0;
                // köşelerde eksen doğrultusu sınır üzerinde kaldığından yan örneklerle (±e) bakılır
                bool Yan(double dx, double dy) => new[] { -e, 0, e }.Any(t => Cati(x0 + dx + (dx == 0 ? t : 0), y0 + dy + (dy == 0 ? t : 0)));
                if (Yan(e, 0) != Yan(-e, 0)) sx = Yan(e, 0) ? e : -e;
                if (Yan(0, e) != Yan(0, -e)) sy = Yan(0, e) ? e : -e;
                // kaydırılmış dikmeler için taşınan aks hattındaki dikme yeniden kaydırılmaz
                if (_tasinanX.Any(v => Math.Abs(v - x0) < 0.005)) sx = 0;
                if (_tasinanY.Any(v => Math.Abs(v - y0) < 0.005)) sy = 0;
                bool tasX = _tasinanX.Any(v => Math.Abs(v - x0) < 0.005), tasY = _tasinanY.Any(v => Math.Abs(v - y0) < 0.005);
                if (sx == 0 && sy == 0 && !tasX && !tasY && (!Cati(x0 + e, y0 + e) || !Cati(x0 - e, y0 - e) || !Cati(x0 - e, y0 + e) || !Cati(x0 + e, y0 - e)))
                {
                    // içbükey köşe (gizli derenin dış köşesi gibi): iki yan da çatı olduğundan eksen yönü bulunmaz; köşeden çıkan
                    // dere / kırım boyunca çapraz içeri alınır (iki yandaki kaydırılmış dikme sıralarıyla hizalı)
                    foreach (var (dx, dy) in new[] { (e, e), (e, -e), (-e, e), (-e, -e) })
                        if (Cati(x0 + dx, y0 + dy) && !Cati(x0 - dx, y0 - dy) && Uzerinde(x0, y0, x0 + dx, y0 + dy)) { sx = dx; sy = dy; break; }
                }
                double x = x0, y = y0;
                if (sx != 0 && sy != 0 && Uzerinde(x0, y0, x0 + sx, y0 + sy)) { x += sx; y += sy; }
                else if (sx != 0 && Uzerinde(x0, y0, x0 + sx, y0)) x += sx;
                else if (sy != 0 && Uzerinde(x0, y0, x0, y0 + sy)) y += sy;
                x = R(x); y = R(y);
                if (DelikIcinde(x, y, 0.01)) continue;
                if (kaydirilmis.Any(p => Math.Abs(p.X - x) < 0.15 && Math.Abs(p.Y - y) < 0.15 && DilTaraf(p.X, p.Y) == DilTaraf(x, y))) continue;
                kaydirilmis.Add((x, y));
                double z = Z(x, y);
                // bu noktada taşınan eleman var mı? (mertek/kırık üzerinde)
                bool tasiyor = Mertekler.Any(m => UzakCubuk(m, x, y) < 0.03) || Cerceveler.Any(m => m.Tur == CubukTuru.Mertek && UzakCubuk(m, x, y) < 0.03);
                if (!tasiyor) continue;
                _kayma.Add((x0, y0, x, y));
                double boy = Math.Round((z - levha) * 200) / 200;   // 5 mm
                if (boy < 0.08) Mesnetler.Add((x, y)); else boylar.Add((x, y, boy));
            }
            var tipler = boylar.Select(b => b.Boy).Distinct().OrderBy(b => b).ToList();
            foreach (var b in boylar.OrderBy(b => b.Y).ThenBy(b => b.X)) Dikmeler.Add(new Dikme(b.X, b.Y, b.Boy, $"S{tipler.IndexOf(b.Boy) + 1}"));
            for (int i = 0; i < tipler.Count; i++) KolonTipleri.Add(($"S{i + 1}", tipler[i], boylar.Count(b => b.Boy == tipler[i])));
            KolonMaksBoy = boylar.Count > 0 ? boylar.Max(b => b.Boy) : 0; KolonMinBoy = boylar.Count > 0 ? boylar.Min(b => b.Boy) : 0;
            if (Dikmeler.Count == 0) throw new ArgumentException("Çatıda dikme oluşmadı; boyutları ve eğimi kontrol edin.");
        }

        public static double UzakCubuk(Cubuk k, double x, double y)
        {
            double vx = k.X2 - k.X1, vy = k.Y2 - k.Y1, l = vx * vx + vy * vy;
            double u = l < 1e-12 ? 0 : Math.Clamp(((x - k.X1) * vx + (y - k.Y1) * vy) / l, 0, 1);
            return Math.Sqrt(Math.Pow(x - k.X1 - u * vx, 2) + Math.Pow(y - k.Y1 - u * vy, 2));
        }

        public bool MesnetVar(double x, double y) =>
            Dikmeler.Any(d => Math.Abs(d.X - x) < 0.03 && Math.Abs(d.Y - y) < 0.03) || Mesnetler.Any(d => Math.Abs(d.X - x) < 0.03 && Math.Abs(d.Y - y) < 0.03);

        // ------------------------------------------------------------------ hesaba esas mertek
        private void KritikMertegiBul()
        {
            var m = Mertekler.Where(c => c.Tur == CubukTuru.Mertek && !DilatasyonMertekleri.Contains(c) && !(BantVar && Yuzey.Bantta((c.X1 + c.X2) / 2, (c.Y1 + c.Y2) / 2))).OrderByDescending(c => c.PlanBoy).FirstOrDefault()
                    ?? throw new ArgumentException("Çatıda mertek oluşmadı.");
            KritikMertek = m;
            bool xB = m.XBoyunca;
            // alt uç = saçağa yakın uç
            double dA = Yuzey.D(m.X1, m.Y1), dB = Yuzey.D(m.X2, m.Y2);
            (double x, double y) alt = dA <= dB ? (m.X1, m.Y1) : (m.X2, m.Y2), ust = dA <= dB ? (m.X2, m.Y2) : (m.X1, m.Y1);
            double cm = CosAt((m.X1 + m.X2) / 2, (m.Y1 + m.Y2) / 2);
            double S(double x, double y) => (xB ? Math.Abs(x - alt.x) : Math.Abs(y - alt.y)) / cm;
            KritikBoy = m.PlanBoy / cm;
            var asik = Asiklar.Where(a => a.XBoyunca != xB)
                .Where(a => xB ? a.X1 > Math.Min(m.X1, m.X2) - 0.01 && a.X1 < Math.Max(m.X1, m.X2) + 0.01 && Math.Min(a.Y1, a.Y2) <= m.Y1 + 0.01 && Math.Max(a.Y1, a.Y2) >= m.Y1 - 0.01
                               : a.Y1 > Math.Min(m.Y1, m.Y2) - 0.01 && a.Y1 < Math.Max(m.Y1, m.Y2) + 0.01 && Math.Min(a.X1, a.X2) <= m.X1 + 0.01 && Math.Max(a.X1, a.X2) >= m.X1 - 0.01)
                .Select(a => S(a.X1, a.Y1)).OrderBy(v => v).ToList();
            var mes = Dikmeler.Select(d => (d.X, d.Y)).Concat(Mesnetler).Where(p => UzakCubuk(m, p.Item1, p.Item2) < 0.03).Select(p => S(p.Item1, p.Item2)).ToList();
            // kırık çizgisine saplanan uç: kırım/mahya kirişi mesnet olur
            foreach (var (x, y) in new[] { alt, ust })
                if (Mertekler.Any(k => k.Tur != CubukTuru.Mertek && UzakCubuk(k, x, y) < 0.03) || MesnetVar(x, y)) mes.Add(S(x, y));
            mes = mes.OrderBy(v => v).Aggregate(new List<double>(), (l, v) => { if (l.Count == 0 || v - l[^1] > 0.02) l.Add(Math.Round(v, 3)); return l; });
            if (mes.Count < 2) { mes = new List<double> { 0, Math.Round(KritikBoy, 3) }; Notlar.Add("Hesaba esas mertekte mesnet bulunamadı; uçlar mesnet kabul edildi."); }
            KritikAsik = asik.ToArray(); KritikMesnet = mes.ToArray();
            KritikUstMahya = Mertekler.Any(k => k.Tur == CubukTuru.Mahya && UzakCubuk(k, ust.x, ust.y) < 0.03);
            KritikGenislik = YuzeyBazli && _mertekAraligi > 0 ? _mertekAraligi : xB ? MaksAralik(GY) : MaksAralik(GX);
            if (KritikGenislik <= 0) KritikGenislik = IzgaraMaks;
        }

        // ------------------------------------------------------------------ metraj
        public double Toplam(CubukTuru t) => (t == CubukTuru.Asik ? Asiklar : Mertekler.Where(m => m.Tur == t)).Sum(m => m.Boy);
        public double AsikToplamM => Asiklar.Sum(a => a.Boy);
        public double MertekToplamM => Mertekler.Sum(a => a.Boy);
        public double KolonToplamM => Dikmeler.Sum(k => k.Boy);
        public int LevhaAdedi => Dikmeler.Count + Mesnetler.Count;
        public double CelikKg => AsikToplamM * AsikP.G + MertekToplamM * MertekP.G + KolonToplamM * KolonP.G
                               + (LevhaAdedi * G.TabanLevhaB * G.TabanLevhaB * G.TabanLevhaT + Dikmeler.Count * BaslikLevhaB * BaslikLevhaB * BaslikLevhaT) * 7850e-9;
        public double BoyaToplam => AsikToplamM * BoyaAlani(AsikP) + MertekToplamM * BoyaAlani(MertekP) + KolonToplamM * BoyaAlani(KolonP);
    }
}
