namespace CelikCati
{
    public enum KirikTuru { Mahya, Kirim, Dere, IcSacak }

    /// <summary>Çatı yüzeyinin plandaki kırık çizgisi: mahya (yatay sırt), kırım (eğik mahya) veya dere.</summary>
    public sealed record Kirik(double X1, double Y1, double X2, double Y2, KirikTuru Tur)
    {
        public double Boy => Math.Sqrt((X2 - X1) * (X2 - X1) + (Y2 - Y1) * (Y2 - Y1));
    }

    /// <summary>Saçak kenarı (eksenlere paralel). Sacak=false: kalkan / yüksek kenar (çatı o kenara doğru alçalmaz).</summary>
    public sealed record SacakKenari(double X1, double Y1, double X2, double Y2, bool Sacak)
    {
        public bool Yatay => Math.Abs(Y1 - Y2) < 1e-9;
    }

    /// <summary>Çatı düzlemi: Eksen 'x' → saçak çizgisi x = C, çatı Isaret yönünde yükselir (z = s·Isaret·(x − C)).</summary>
    public readonly record struct Duzlem(char Eksen, double C, int Isaret)
    {
        public double D(double x, double y) => Isaret * ((Eksen == 'x' ? x : y) - C);
    }

    /// <summary>
    /// Eşit eğimli çatı yüzeyi (plan geometrisi; eğimden bağımsız). Saçak çokgenleri eksenlere paraleldir (iç avlu = delik).
    /// Bir noktadaki çatı yüksekliği = eğim × (en yakın saçağa L∞ uzaklık): bu, dik açılı çokgende düz iskelet (straight skeleton)
    /// çatısıdır — dışbükey köşelerden 45° kırımlar, içbükey köşelerden 45° dereler, karşılıklı saçakların ortasında mahya.
    /// Kalkan kenarlar hesaba katılmaz: iki karşılıklı saçak → beşik çatı, tek saçak → tek eğimli çatı.
    /// </summary>
    public sealed class CatiYuzey
    {
        public List<List<(double X, double Y)>> Cokgenler { get; } = new();
        public List<SacakKenari> Kenarlar { get; } = new();
        public List<Kirik> Kiriklar { get; } = new();
        public List<Duzlem> Duzlemler { get; } = new();
        public double MinX, MinY, MaxX, MaxY, Alan, DMax, DMaxBant;
        private readonly List<List<(double X, double Y)>> _icCokgenler = new();
        /// <summary>Nokta parapet bandında mı: iç saçak hatlarının dışında kalan çatı bölgesi (ters eğimli).</summary>
        public bool Bantta(double x, double y) => _icCokgenler.Count > 0 && !_icCokgenler.Any(c => Icinde(c, x, y));
        public (double X, double Y) Tepe;

        private static readonly Dictionary<string, CatiYuzey> Onbellek = new();

        public static CatiYuzey Olustur(List<List<(double X, double Y)>> cokgenler, Func<SacakKenari, bool> sacakMi = null, List<List<(double X, double Y)>> icSacaklar = null,
                                        List<(char Eksen, double C, int Isaret, double W)> agirliklar = null)
        {
            agirliklar = (agirliklar ?? new()).Where(a => Math.Abs(a.W - 1) > 1e-6).ToList();
            string anahtar = string.Join("|", cokgenler.Select(c => string.Join(";", c.Select(p => $"{p.X:0.###},{p.Y:0.###}")))) + "#" +
                             (sacakMi == null ? "" : string.Join("", Kenarla(cokgenler).Select(k => sacakMi(k) ? '1' : '0'))) +
                             "#ic:" + string.Join("|", (icSacaklar ?? new()).Select(c => string.Join(";", c.Select(p => $"{p.X:0.###},{p.Y:0.###}")))) +
                             "#w:" + string.Join("|", agirliklar.Select(a => $"{a.Eksen}{a.C:0.####}{a.Isaret}={a.W:0.######}"));
            lock (Onbellek)
            {
                if (Onbellek.TryGetValue(anahtar, out var y)) return y;
                y = new CatiYuzey(cokgenler, sacakMi, icSacaklar, agirliklar);
                if (Onbellek.Count > 40) Onbellek.Clear();
                Onbellek[anahtar] = y;
                return y;
            }
        }

        private static IEnumerable<SacakKenari> Kenarla(List<List<(double X, double Y)>> cokgenler)
        {
            foreach (var c in cokgenler)
                for (int i = 0; i < c.Count; i++)
                {
                    var a = c[i]; var b = c[(i + 1) % c.Count];
                    if (Math.Abs(a.X - b.X) < 1e-9 && Math.Abs(a.Y - b.Y) < 1e-9) continue;
                    yield return new SacakKenari(a.X, a.Y, b.X, b.Y, true);
                }
        }

        /// <summary>Yüksekliği belirleyen saçak hatları: çokgenin saçak kenarları + iç saçak hatları.</summary>
        public List<SacakKenari> Sacaklar { get; } = new();
        public List<SacakKenari> IcSacaklar { get; } = new();

        /// <summary>
        /// Farklı eğimli yüzeyler: düzlemin genel eğime oranı (w = tanα_yüzey / tanα). Yükseklik = tanα · min(w · uzaklık): ağırlıklı düz iskelet;
        /// kırımlar 45°'den sapar, mahya dik yüzeye yaklaşır. Uzaklik() bu durumda "eşdeğer uzaklık" (w · d) döndürür.
        /// </summary>
        private readonly List<(char Eksen, double C, int Isaret, double W)> _agirlik;
        private readonly double _wMin = 1;
        public bool FarkliEgimVar => _agirlik.Count > 0;
        public double W(Duzlem d)
        {
            foreach (var a in _agirlik) if (a.Eksen == d.Eksen && a.Isaret == d.Isaret && Math.Abs(a.C - d.C) < 1e-3) return a.W;
            return 1;
        }

        private CatiYuzey(List<List<(double X, double Y)>> cokgenler, Func<SacakKenari, bool> sacakMi, List<List<(double X, double Y)>> icSacaklar, List<(char Eksen, double C, int Isaret, double W)> agirlik)
        {
            _agirlik = agirlik ?? new();
            if (_agirlik.Count > 0) _wMin = Math.Min(1, _agirlik.Min(a => a.W));
            bool icVar = icSacaklar != null && icSacaklar.Count > 0;
            if (icVar)
            {
                IcSacaklar.AddRange(Kenarla(icSacaklar));
                foreach (var c in icSacaklar) _icHat.Add((c.ToList(), Kenarla(new List<List<(double X, double Y)>> { c }).ToList()));
                foreach (var c in icSacaklar) _icCokgenler.Add(c.ToList());
                // iç içe iki iç saçak hattı (gizli derenin iki kenarı): aralarındaki şerit düz dere tabanıdır
                foreach (var a in icSacaklar)
                    foreach (var b in icSacaklar)
                        if (!ReferenceEquals(a, b) && Math.Abs(IsaretliAlan(b)) < Math.Abs(IsaretliAlan(a)) && b.All(p => Icinde(a, p.X, p.Y))) _oluklar.Add((a, b));
            }
            foreach (var c in cokgenler) Cokgenler.Add(c.ToList());
            foreach (var k in Kenarla(Cokgenler))
            {
                if (Math.Abs(k.X1 - k.X2) > 1e-6 && Math.Abs(k.Y1 - k.Y2) > 1e-6) throw new ArgumentException("Saçak kenarları eksenlere paralel olmalı.");
                Kenarlar.Add(k with { Sacak = sacakMi?.Invoke(k) ?? !icVar });   // iç saçak varsa dış kenarlar yüksek kenardır (parapet)
            }
            Sacaklar.AddRange(Kenarlar.Where(k => k.Sacak)); Sacaklar.AddRange(IcSacaklar);
            if (Sacaklar.Count == 0) throw new ArgumentException("En az bir saçak kenarı gerekli.");
            MinX = Cokgenler.SelectMany(c => c).Min(p => p.X); MaxX = Cokgenler.SelectMany(c => c).Max(p => p.X);
            MinY = Cokgenler.SelectMany(c => c).Min(p => p.Y); MaxY = Cokgenler.SelectMany(c => c).Max(p => p.Y);
            Alan = Math.Abs(Cokgenler.Sum(c => IsaretliAlan(c) * (DisMi(c) ? 1 : -1) * Math.Sign(IsaretliAlan(c))));
            DuzlemleriBul();
            KiriklariBul();
        }

        private static double IsaretliAlan(List<(double X, double Y)> c)
        {
            double a = 0;
            for (int i = 0; i < c.Count; i++) { var p = c[i]; var q = c[(i + 1) % c.Count]; a += p.X * q.Y - q.X * p.Y; }
            return a / 2;
        }

        private bool DisMi(List<(double X, double Y)> c)
        {
            // bir köşesi başka bir çokgenin içindeyse deliktir
            var p = c[0];
            int ic = 0;
            foreach (var d in Cokgenler) if (!ReferenceEquals(d, c) && Icinde(d, p.X + 1e-6, p.Y + 1e-6)) ic++;
            return ic % 2 == 0;
        }

        private static bool Icinde(List<(double X, double Y)> c, double x, double y)
        {
            bool ic = false;
            for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
                if ((c[i].Y > y) != (c[j].Y > y) && x < (c[j].X - c[i].X) * (y - c[i].Y) / (c[j].Y - c[i].Y) + c[i].X) ic = !ic;
            return ic;
        }

        public bool Icinde(double x, double y)
        {
            bool ic = false;
            foreach (var c in Cokgenler) if (Icinde(c, x, y)) ic = !ic;
            return ic;
        }

        /// <summary>İçinde veya sınırda (tolerans dahil).</summary>
        public bool IcindeVeyaSinirda(double x, double y, double tol = 1e-4)
        {
            if (Icinde(x, y)) return true;
            foreach (var k in Kenarlar)
            {
                double dx = Math.Max(Math.Max(Math.Min(k.X1, k.X2) - x, x - Math.Max(k.X1, k.X2)), 0);
                double dy = Math.Max(Math.Max(Math.Min(k.Y1, k.Y2) - y, y - Math.Max(k.Y1, k.Y2)), 0);
                if (dx <= tol && dy <= tol) return true;
            }
            return false;
        }

        /// <summary>En yakın saçağa L∞ uzaklık (m) ve noktanın ait olduğu çatı düzlemi.</summary>
        private readonly List<(List<(double X, double Y)> Dis, List<(double X, double Y)> Ic)> _oluklar = new();
        public bool OlukVar => _oluklar.Count > 0;
        public bool OlukIcinde(double x, double y) => _oluklar.Any(o => Icinde(o.Dis, x, y) && !Icinde(o.Ic, x, y));

        private readonly List<(List<(double X, double Y)> Cokgen, List<SacakKenari> Kenar)> _icHat = new();

        /// <summary>
        /// Farklı eğimde noktanın bağlı olduğu saçak hatları: iç saçak hattı varsa noktayı içeren en içteki hat (bantta en dıştaki hatlar)
        /// ve gerçek saçak kenarları. Eşit eğimde en yakın hat zaten budur; ağırlıkta öbür hat (gizli derenin karşı kenarı) yanlışlıkla seçilebiliyordu.
        /// </summary>
        private IEnumerable<SacakKenari> Adaylar(double x, double y)
        {
            if (_agirlik.Count == 0 || _icHat.Count == 0) return Sacaklar;
            var icinde = _icHat.Where(h => Icinde(h.Cokgen, x, y)).ToList();
            IEnumerable<SacakKenari> ic = icinde.Count > 0
                ? icinde.First(h => !icinde.Any(o => !ReferenceEquals(o.Cokgen, h.Cokgen) && Math.Abs(IsaretliAlan(o.Cokgen)) < Math.Abs(IsaretliAlan(h.Cokgen)))).Kenar
                : _icHat.Where(h => !_icHat.Any(o => !ReferenceEquals(o.Cokgen, h.Cokgen) && Math.Abs(IsaretliAlan(o.Cokgen)) > Math.Abs(IsaretliAlan(h.Cokgen)) && h.Cokgen.All(p => Icinde(o.Cokgen, p.X, p.Y)))).SelectMany(h => h.Kenar);
            return ic.Concat(Kenarlar.Where(k => k.Sacak));
        }

        public (double D, Duzlem Duzlem) Uzaklik(double x, double y)
        {
            if (_oluklar.Count > 0 && OlukIcinde(x, y)) return (0, new Duzlem('o', 0, 0));
            double en = double.MaxValue; Duzlem dz = default;
            foreach (var k in Adaylar(x, y))
            {
                double dx = Math.Max(Math.Max(Math.Min(k.X1, k.X2) - x, x - Math.Max(k.X1, k.X2)), 0);
                double dy = Math.Max(Math.Max(Math.Min(k.Y1, k.Y2) - y, y - Math.Max(k.Y1, k.Y2)), 0);
                double d = Math.Max(dx, dy);
                if (d * _wMin >= en - 1e-12) continue;
                // kenarın karşısındaysa kendi düzlemi; ucunun ötesindeyse (içbükey köşe) köşeden geçen dik düzlem
                Duzlem a;
                if (_agirlik.Count > 0 && dx > 0 && dy > 0)
                {
                    // kenar ucunun ötesi (içbükey köşe): kenarın uzantı düzlemi ile köşeden geçen dik düzlemden yüksek olanı (dere);
                    // eşit eğimde baskın eksenin düzlemi — aşağıdaki eski kuralla aynı
                    var kendi = k.Yatay ? new Duzlem('y', k.Y1, y >= k.Y1 ? 1 : -1) : new Duzlem('x', k.X1, x >= k.X1 ? 1 : -1);
                    var dik = k.Yatay ? new Duzlem('x', x > Math.Max(k.X1, k.X2) ? Math.Max(k.X1, k.X2) : Math.Min(k.X1, k.X2), x > Math.Max(k.X1, k.X2) ? 1 : -1)
                                      : new Duzlem('y', y > Math.Max(k.Y1, k.Y2) ? Math.Max(k.Y1, k.Y2) : Math.Min(k.Y1, k.Y2), y > Math.Max(k.Y1, k.Y2) ? 1 : -1);
                    double vk = W(kendi) * (k.Yatay ? dy : dx), vd = W(dik) * (k.Yatay ? dx : dy);
                    if (vk >= vd) { a = kendi; d = vk; } else { a = dik; d = vd; }
                    if (d >= en - 1e-12) continue;
                    en = d; dz = a;
                    continue;
                }
                if (k.Yatay && dy >= dx) a = new Duzlem('y', k.Y1, y >= k.Y1 ? 1 : -1);
                else if (!k.Yatay && dx >= dy) a = new Duzlem('x', k.X1, x >= k.X1 ? 1 : -1);
                else if (k.Yatay) a = new Duzlem('x', x > Math.Max(k.X1, k.X2) ? Math.Max(k.X1, k.X2) : Math.Min(k.X1, k.X2), x > Math.Max(k.X1, k.X2) ? 1 : -1);
                else a = new Duzlem('y', y > Math.Max(k.Y1, k.Y2) ? Math.Max(k.Y1, k.Y2) : Math.Min(k.Y1, k.Y2), y > Math.Max(k.Y1, k.Y2) ? 1 : -1);
                if (_agirlik.Count > 0) { d *= W(a); if (d >= en - 1e-12) continue; }
                en = d; dz = a;
            }
            return (en, dz);
        }

        public double D(double x, double y) => Uzaklik(x, y).D;

        private void DuzlemleriBul()
        {
            // ızgara taramasıyla kullanılan düzlemler ve en yüksek nokta
            var set = new HashSet<Duzlem>();
            double adim = Math.Max(Math.Min(MaxX - MinX, MaxY - MinY) / 400, 0.02);
            adim = Math.Max(adim, Math.Sqrt((MaxX - MinX) * (MaxY - MinY) / 250000));
            for (double x = MinX + adim / 2; x < MaxX; x += adim)
                for (double y = MinY + adim / 2; y < MaxY; y += adim)
                {
                    if (!Icinde(x, y)) continue;
                    var (d, dz) = Uzaklik(x, y);
                    set.Add(new Duzlem(dz.Eksen, Math.Round(dz.C, 4), dz.Isaret));
                    if (Bantta(x, y)) { _bantDuzlem.Add(new Duzlem(dz.Eksen, Math.Round(dz.C, 4), dz.Isaret)); if (d > DMaxBant) DMaxBant = d; }
                    else if (d > DMax) { DMax = d; Tepe = (x, y); }
                }
            Duzlemler.AddRange(set.OrderBy(d => d.Eksen).ThenBy(d => d.C));
        }

        private readonly HashSet<Duzlem> _bantDuzlem = new();
        /// <summary>Düzlem parapet bandında mı (iç saçak hattından dışa, parapete doğru yükselen yüzey).</summary>
        public bool BantDuzlemi(Duzlem d) => _bantDuzlem.Any(b => Ayni(b, d));

        private static bool Ayni(Duzlem a, Duzlem b) => a.Eksen == b.Eksen && a.Isaret == b.Isaret && Math.Abs(a.C - b.C) < 1e-3;

        /// <summary>Düzlem çiftlerinin kesişim doğruları üzerinde, iki düzlemin gerçekten komşu olduğu aralıkları bulur.</summary>
        private void KiriklariBul()
        {
            const double eps = 0.0005, adim = 0.05;
            var ham = new List<Kirik>();
            void Tara(double ox, double oy, double ux, double uy, Duzlem p, Duzlem q)
            {
                // doğru: (ox,oy) + t·(ux,uy); sınır kutusuyla kes
                double t0 = double.MinValue, t1 = double.MaxValue;
                void Kes(double o, double u, double lo, double hi)
                {
                    if (Math.Abs(u) < 1e-12) { if (o < lo - 1e-9 || o > hi + 1e-9) { t0 = 1; t1 = 0; } return; }
                    double a = (lo - o) / u, b = (hi - o) / u;
                    t0 = Math.Max(t0, Math.Min(a, b)); t1 = Math.Min(t1, Math.Max(a, b));
                }
                Kes(ox, ux, MinX, MaxX); Kes(oy, uy, MinY, MaxY);
                if (t1 - t0 < 0.05) return;
                double nx = -uy, ny = ux;
                bool Uygun(double t)
                {
                    double x = ox + ux * t, y = oy + uy * t;
                    if (!Icinde(x + nx * eps, y + ny * eps) || !Icinde(x - nx * eps, y - ny * eps)) return false;
                    var a = Uzaklik(x + nx * eps, y + ny * eps).Duzlem; var b = Uzaklik(x - nx * eps, y - ny * eps).Duzlem;
                    return (Ayni(a, p) && Ayni(b, q)) || (Ayni(a, q) && Ayni(b, p));
                }
                double Ikile(double iyi, double kotu)
                {
                    for (int i = 0; i < 22; i++) { double m = (iyi + kotu) / 2; if (Uygun(m)) iyi = m; else kotu = m; }
                    return iyi;
                }
                double? bas = null; double onceki = t0;
                for (double t = t0 + adim / 2; t <= t1 + adim; t += adim)
                {
                    bool u = t <= t1 && Uygun(t);
                    if (u && bas == null) bas = Ikile(t, onceki);
                    if (!u && bas != null)
                    {
                        double son = Ikile(onceki, Math.Min(t, t1));
                        if (son - bas.Value > 0.03)
                        {
                            double xa = ox + ux * bas.Value, ya = oy + uy * bas.Value, xb = ox + ux * son, yb = oy + uy * son;
                            xa = Y5(xa); ya = Y5(ya); xb = Y5(xb); yb = Y5(yb);   // köşeler saçak koordinatlarının yarım toplamlarıdır: 5 mm ızgarasına oturt
                            ham.Add(new Kirik(xa, ya, xb, yb, Tur(xa, ya, xb, yb, p, q)));
                        }
                        bas = null;
                    }
                    onceki = t;
                }
            }
            var xs = Duzlemler.Where(d => d.Eksen == 'x').ToList(); var ys = Duzlemler.Where(d => d.Eksen == 'y').ToList();
            // karşılıklı paralel düzlemler → mahya
            foreach (var grup in new[] { xs, ys })
                foreach (var a in grup.Where(d => d.Isaret > 0))
                    foreach (var b in grup.Where(d => d.Isaret < 0 && d.C > a.C + 1e-6))
                    {
                        double wa = W(a), wb = W(b), m = (wa * a.C + wb * b.C) / (wa + wb);
                        if (a.Eksen == 'x') Tara(m, 0, 0, 1, a, b); else Tara(0, m, 1, 0, a, b);
                    }
            // dik düzlemler → kırım / dere:  wx·sx·(x − cx) = wy·sy·(y − cy)  (eşit eğimde 45°)
            foreach (var a in xs)
                foreach (var b in ys)
                {
                    double ux = W(b) * a.Isaret, uy = W(a) * b.Isaret, l = Math.Sqrt(ux * ux + uy * uy);
                    Tara(a.C, b.C, ux / l, uy / l, a, b);
                }
            // aynı yönlü, farklı saçak çizgili düzlemler arasında kırık olmaz (basamak yalnız kalkan kenarda oluşur)
            Kiriklar.AddRange(ham);
            foreach (var k in IcSacaklar) Kiriklar.Add(new Kirik(k.X1, k.Y1, k.X2, k.Y2, KirikTuru.IcSacak));
        }

        private static double Y5(double v) => Math.Round(v * 200) / 200;

        private KirikTuru Tur(double xa, double ya, double xb, double yb, Duzlem p, Duzlem q)
        {
            if (p.Eksen == q.Eksen) return KirikTuru.Mahya;
            double mx = (xa + xb) / 2, my = (ya + yb) / 2, l = Math.Sqrt((xb - xa) * (xb - xa) + (yb - ya) * (yb - ya));
            double nx = -(yb - ya) / l, ny = (xb - xa) / l, e = 0.02;
            double z0 = D(mx, my), z1 = D(mx + nx * e, my + ny * e), z2 = D(mx - nx * e, my - ny * e);
            return z1 > z0 + 1e-6 && z2 > z0 + 1e-6 ? KirikTuru.Dere : KirikTuru.Kirim;
        }

        /// <summary>Bir doğru boyunca (eksene paralel) belirli koşulu sağlayan aralıklar.</summary>
        public List<(double A, double B)> Araliklar(bool xBoyunca, double sabit, double bas, double son, Func<double, double, bool> kosul, double adim = 0.05)
        {
            var sonuc = new List<(double, double)>();
            bool U(double t) => xBoyunca ? kosul(t, sabit) : kosul(sabit, t);
            double Ikile(double iyi, double kotu)
            {
                for (int i = 0; i < 22; i++) { double m = (iyi + kotu) / 2; if (U(m)) iyi = m; else kotu = m; }
                return iyi;
            }
            double? b0 = null; double onceki = bas;
            int n = Math.Max(2, (int)Math.Ceiling((son - bas) / adim));
            for (int i = 0; i <= n + 1; i++)
            {
                double t = i == 0 ? bas + 1e-5 : Math.Min(bas + (i - 0.5) * (son - bas) / n, son - 1e-5);
                bool u = i <= n && U(t);
                if (u && b0 == null) b0 = i == 0 ? bas : Ikile(t, onceki);
                if (!u && b0 != null) { double s = i > n ? (U(son - 1e-5) ? son : Ikile(onceki, son)) : Ikile(onceki, t); if (s - b0.Value > 1e-3) sonuc.Add((b0.Value, s)); b0 = null; }
                onceki = t;
            }
            return sonuc;
        }
    }
}
