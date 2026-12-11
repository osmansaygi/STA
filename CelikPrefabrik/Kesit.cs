using System.Globalization;

namespace CelikPrefabrik
{
    /// <summary>Galvanizli yapısal sac (TS EN 10346). Fy, Fu MPa.</summary>
    public sealed record Sac(string Ad, double Fy, double Fu)
    {
        public const double E = 200000, G = 77000, Mu = 0.3;
        public static readonly Sac[] Liste = { new("S280GD+Z275", 280, 360), new("S320GD+Z275", 320, 390), new("S350GD+Z275", 350, 420) };
        public static Sac Bul(string ad) => Liste.FirstOrDefault(c => c.Ad == ad || c.Ad.StartsWith(ad ?? "?")) ?? Liste[^1];
        public static string[] Adlar => Liste.Select(s => s.Ad).ToArray();
    }

    public enum KesitTuru { C, U, Sapka }

    /// <summary>
    /// Soğuk şekillendirilmiş ince cidarlı kesit (mm). C: dudaklı (H gövde × B başlık × C dudak × T); U: dudaksız ray; Şapka (Ω): H yükseklik × B üst başlık × C alt kanat × T.
    /// Brüt özellikler orta çizgi (keskin köşe) modeliyle geometriden hesaplanır. C / U'da x: simetri ekseni (güçlü eğilme ekseni), y: gövdeye paralel zayıf eksen.
    /// </summary>
    public sealed class CKesit
    {
        public string Ad; public KesitTuru Tur;
        public double H, B, C, T, R;
        public double A, Ix, Iy, Sx, Sy, Rx, Ry, Xc, X0, J, Cw, Ro2, G;
        /// <summary>Şapka kesitte ağırlık merkezinin alt yüzden yüksekliği.</summary>
        public double Yc;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public override string ToString() => Ad;
        public string Gorunen => Tur switch
        {
            KesitTuru.C => $"C {H:0.#}x{B:0.#}x{C:0.#}x{T.ToString("0.0#", Inv)}",
            KesitTuru.U => $"U {H:0.#}x{B:0.#}x{T.ToString("0.0#", Inv)}",
            _ => $"Ω {H:0.#}x{B:0.#}x{C:0.#}x{T.ToString("0.0#", Inv)}",
        };
        /// <summary>Açınım (şerit) genişliği, mm: rulo sac ve galvaniz yüzeyi için.</summary>
        public double Acinim => Tur == KesitTuru.Sapka ? B + 2 * H + 2 * C - 4 * T : H + 2 * B + 2 * C - 4 * T;
        /// <summary>Birim boy yüzeyi (iki yüz), m²/m.</summary>
        public double Yuzey => 2 * Acinim / 1000;

        public static string AdYap(KesitTuru tur, double h, double b, double c, double t) => tur switch
        {
            KesitTuru.C => string.Format(Inv, "C{0:0.#}x{1:0.#}x{2:0.#}x{3:0.0#}", h, b, c, t),
            KesitTuru.U => string.Format(Inv, "U{0:0.#}x{1:0.#}x{2:0.0#}", h, b, t),
            _ => string.Format(Inv, "OM{0:0.#}x{1:0.#}x{2:0.#}x{3:0.0#}", h, b, c, t),
        };

        /// <summary>"C140x41x11x1.15", "U143x40x1.15", "OM40x50x20x0.95" adlarını çözer.</summary>
        public static CKesit Coz(string ad)
        {
            if (string.IsNullOrWhiteSpace(ad)) return null;
            var s = ad.Trim().ToUpperInvariant().Replace(',', '.').Replace(" ", "").Replace("Ω", "OM");
            KesitTuru tur; string govde;
            if (s.StartsWith("OM")) { tur = KesitTuru.Sapka; govde = s[2..]; }
            else if (s.StartsWith("C")) { tur = KesitTuru.C; govde = s[1..]; }
            else if (s.StartsWith("U")) { tur = KesitTuru.U; govde = s[1..]; }
            else return null;
            var p = govde.Split('X');
            var v = new List<double>();
            foreach (var q in p) { if (!double.TryParse(q, NumberStyles.Float, Inv, out var d) || d <= 0) return null; v.Add(d); }
            if (tur == KesitTuru.U) return v.Count == 3 ? Olustur(tur, v[0], v[1], 0, v[2]) : null;
            return v.Count == 4 ? Olustur(tur, v[0], v[1], v[2], v[3]) : null;
        }

        public static CKesit Olustur(KesitTuru tur, double h, double b, double c, double t)
        {
            var k = new CKesit { Tur = tur, H = h, B = b, C = tur == KesitTuru.U ? 0 : c, T = t, R = Math.Max(2.0, 1.5 * t), Ad = AdYap(tur, h, b, c, t) };
            if (tur == KesitTuru.Sapka) k.SapkaHesap(); else k.CHesap();
            k.G = k.A * 7850e-6;
            return k;
        }

        private void CHesap()
        {
            double a = H - T, b = B - T / 2 - (C > 0 ? T / 2 : 0), c = C > 0 ? C - T / 2 : 0, t = T;
            A = t * (a + 2 * b + 2 * c);
            double xb = t * (b * b + 2 * b * c) / A;                    // gövde orta çizgisinden ağırlık merkezine
            Ix = t * a * a * a / 12 + 2 * b * t * (a / 2) * (a / 2) + 2 * (t * c * c * c / 12 + c * t * Math.Pow(a / 2 - c / 2, 2));
            Iy = a * t * xb * xb + 2 * (t * b * b * b / 12 + b * t * Math.Pow(b / 2 - xb, 2)) + 2 * c * t * Math.Pow(b - xb, 2);
            Xc = xb + t / 2;
            Sx = Ix / (H / 2); Sy = Iy / Math.Max(Xc, B - Xc);
            Rx = Math.Sqrt(Ix / A); Ry = Math.Sqrt(Iy / A);
            J = t * t * t * (a + 2 * b + 2 * c) / 3;
            // kayma merkezi ve çarpılma sabiti: orta çizgi çokgeninde sektöryel alan (kutup: ağırlık merkezi → kayma merkezi)
            var n = new List<(double X, double Y)>();
            if (c > 0) n.Add((b - xb, a / 2 - c));
            n.Add((b - xb, a / 2)); n.Add((-xb, a / 2)); n.Add((-xb, -a / 2)); n.Add((b - xb, -a / 2));
            if (c > 0) n.Add((b - xb, -a / 2 + c));
            var w = new double[n.Count];
            for (int i = 1; i < n.Count; i++) w[i] = w[i - 1] + n[i - 1].X * n[i].Y - n[i].X * n[i - 1].Y;
            double Iwy = 0, Iwx = 0;
            for (int i = 0; i + 1 < n.Count; i++)
            {
                double L = Math.Sqrt(Math.Pow(n[i + 1].X - n[i].X, 2) + Math.Pow(n[i + 1].Y - n[i].Y, 2));
                Iwy += t * L / 6 * (2 * w[i] * n[i].Y + w[i] * n[i + 1].Y + w[i + 1] * n[i].Y + 2 * w[i + 1] * n[i + 1].Y);
                Iwx += t * L / 6 * (2 * w[i] * n[i].X + w[i] * n[i + 1].X + w[i + 1] * n[i].X + 2 * w[i + 1] * n[i + 1].X);
            }
            double xs = Iwy / Ix, ys = -Iwx / Iy;                        // kayma merkezi (ağırlık merkezine göre)
            var ws = new double[n.Count]; double top = 0;
            for (int i = 0; i < n.Count; i++) ws[i] = w[i] - xs * n[i].Y + ys * n[i].X;
            for (int i = 0; i + 1 < n.Count; i++) { double L = Math.Sqrt(Math.Pow(n[i + 1].X - n[i].X, 2) + Math.Pow(n[i + 1].Y - n[i].Y, 2)); top += t * L * (ws[i] + ws[i + 1]) / 2; }
            double ort = top / A; Cw = 0;
            for (int i = 0; i + 1 < n.Count; i++)
            {
                double L = Math.Sqrt(Math.Pow(n[i + 1].X - n[i].X, 2) + Math.Pow(n[i + 1].Y - n[i].Y, 2)), p = ws[i] - ort, q = ws[i + 1] - ort;
                Cw += t * L / 3 * (p * p + p * q + q * q);
            }
            X0 = Math.Abs(xs);
            Ro2 = Rx * Rx + Ry * Ry + X0 * X0;
        }

        /// <summary>Şapka: üst başlık B, iki gövde H, iki alt kanat C. Eğilme ekseni üst başlığa paralel.</summary>
        private void SapkaHesap()
        {
            double t = T, bt = B - t, hw = H - t, bf = C - t / 2;
            var p = new[] { (bt * t, H - t / 2, 0.0), (2 * hw * t, H / 2, 2 * t * hw * hw * hw / 12), (2 * bf * t, t / 2, 0.0) };
            A = p.Sum(q => q.Item1); Yc = p.Sum(q => q.Item1 * q.Item2) / A;
            Ix = p.Sum(q => q.Item3 + q.Item1 * (q.Item2 - Yc) * (q.Item2 - Yc));
            Sx = Ix / Math.Max(Yc, H - Yc);
            double w = B + 2 * C;
            Iy = t * bt * bt * bt / 12 + 2 * hw * t * (bt / 2) * (bt / 2) + 2 * (t * bf * bf * bf / 12 + bf * t * Math.Pow(bt / 2 + bf / 2, 2));
            Sy = Iy / (w / 2); Rx = Math.Sqrt(Ix / A); Ry = Math.Sqrt(Iy / A);
            J = t * t * t * (bt + 2 * hw + 2 * bf) / 3; Xc = w / 2;
        }

        // ------------------------------------------------------------------ katalog
        /// <summary>
        /// Üretici kataloğundaki dudaklı C profiller (Hekim Profil, www.hekimprofil.com/urunler/celik-profil/c-profil; TS EN 1993-1-3,
        /// ince duvarlar için Kare Profil rulo şekillendirme C: gövde 40–400, başlık 35–100, dudak 13–30, t 1,5–4 — DikmeSec;
        /// S350GD+Z): gövde × başlık × dudak × kalınlık. Dudak boyu kalınlığa göre değişir; satırlar katalogdaki gibidir (gövde 100–200 mm).
        /// </summary>
        public static readonly (double H, double B, double C, double T)[] Katalog =
        {
            (100, 60, 15, 1.0), (100, 60, 15, 1.2), (100, 50, 15, 1.2), (100, 50, 15, 1.5), (100, 60, 17, 1.5), (100, 50, 15, 2.0), (100, 60, 18, 2.0), (100, 50, 15, 2.5), (100, 65, 15, 2.5), (100, 65, 17, 3.0),
            (120, 55, 15, 1.0), (120, 55, 16, 1.2), (120, 57, 15, 1.5), (120, 57, 16, 2.0), (120, 60, 15, 2.5), (120, 60, 16, 3.0),
            (140, 70, 16, 1.5), (140, 70, 18, 2.0), (140, 70, 19, 2.5), (140, 75, 16, 3.0),
            (150, 80, 18, 1.5), (150, 80, 20, 2.0), (150, 80, 21, 2.5), (150, 80, 23, 3.0),
            (160, 80, 16, 2.5), (160, 80, 18, 3.0),
            (180, 70, 15, 2.0), (180, 70, 16, 2.5), (180, 70, 18, 3.0),
            (200, 80, 16, 2.0), (200, 80, 17, 2.5), (200, 80, 19, 3.0),
        };
        /// <summary>Katalogdaki gövde yükseklikleri (küçükten büyüğe); her biri için en küçük başlıklı satırın ölçüleri.</summary>
        public static (double H, double B, double C)[] CBoyutlar => Katalog.GroupBy(k => k.H).OrderBy(g => g.Key).Select(g => { var k = g.OrderBy(q => q.B).First(); return (k.H, k.B, k.C); }).ToArray();
        public static readonly double[] Kalinliklar = { 1.0, 1.2, 1.5, 2.0, 2.5, 3.0 };
        public static IEnumerable<CKesit> CListe() => Katalog.Select(k => Olustur(KesitTuru.C, k.H, k.B, k.C, k.T));
        /// <summary>Verilen gövdede, istenen kalınlığa eşit ya da ondan kalın ilk katalog satırı (yoksa en kalını).</summary>
        public static CKesit KatalogC(double h, double t)
        {
            var l = Katalog.Where(k => Math.Abs(k.H - h) < 0.5).OrderBy(k => k.T).ThenBy(k => k.B).ToList();
            if (l.Count == 0) return null;
            var s = l.FirstOrDefault(k => k.T >= t - 1e-6); if (s == default) s = l[^1];
            return Olustur(KesitTuru.C, s.H, s.B, s.C, s.T);
        }
        /// <summary>Katalogda verilen kesitten bir sonraki (önce aynı gövdede daha kalın, sonra daha yüksek gövde) satır.</summary>
        public static CKesit KatalogSonraki(CKesit k)
        {
            var ayni = Katalog.Where(q => Math.Abs(q.H - k.H) < 0.5 && q.T > k.T + 1e-6).OrderBy(q => q.T).ThenBy(q => q.B).ToList();
            if (ayni.Count > 0) return Olustur(KesitTuru.C, ayni[0].H, ayni[0].B, ayni[0].C, ayni[0].T);
            var ust = Katalog.Where(q => q.H > k.H + 0.5).OrderBy(q => q.H).ThenBy(q => q.T).FirstOrDefault(q => q.T >= Math.Min(k.T, 2.0) - 1e-6);
            return ust == default ? null : Olustur(KesitTuru.C, ust.H, ust.B, ust.C, ust.T);
        }
        public static readonly (double H, double B, double C)[] SapkaBoyutlar = { (25, 35, 15), (35, 40, 18), (40, 50, 20), (50, 50, 20), (65, 50, 22) };
        public static IEnumerable<CKesit> SapkaListe() => SapkaBoyutlar.SelectMany(b => new[] { 0.55, 0.75, 0.95, 1.15 }.Select(t => Olustur(KesitTuru.Sapka, b.H, b.B, b.C, t)));
        /// <summary>Dikmeye uyan ray (U): gövde = dikme gövdesi + 2t + 1 mm boşluk, kanat 50 mm (üreticide ara ölçü siparişle üretilir).</summary>
        public static CKesit Ray(CKesit dikme, double t) => Olustur(KesitTuru.U, Math.Ceiling(dikme.H + 2 * t + 1), 50, 0, t);
        /// <summary>Verilen çekirdek genişliğine (mm) sığan en büyük C gövdesi.</summary>
        public static (double H, double B, double C)? Sigan(double cekirdekMm)
        {
            (double, double, double)? en = null;
            foreach (var b in CBoyutlar.Where(b => b.H <= 150)) if (b.H <= cekirdekMm + 0.6) en = b;
            return en;
        }
    }

    /// <summary>Tek bir sınır durumu kontrolü: istem / kapasite.</summary>
    public sealed record Kontrol(string Ad, double Istem, double Kapasite, string Birim, string Kombinasyon, string Not = null)
    {
        public double Oran => Kapasite > 0 ? Istem / Kapasite : (Istem > 0 ? double.PositiveInfinity : 0);
        public bool Yeterli => Oran <= 1.0 + 1e-9;
    }

    /// <summary>Bir eleman grubunun tüm kontrolleri ve rapora yazılacak ara değerleri.</summary>
    public sealed class ElemanSonuc
    {
        public string Ad = "", Kesit = "", Anahtar;
        public List<Kontrol> Kontroller { get; } = new();
        public Dictionary<string, double> D { get; } = new();
        public List<string> Notlar { get; } = new();
        public Kontrol Belirleyici => Kontroller.OrderByDescending(k => k.Oran).FirstOrDefault();
        public double Oran => Kontroller.Count == 0 ? 0 : Kontroller.Max(k => k.Oran);
        public bool Yeterli => Kontroller.All(k => k.Yeterli);
        public void Ekle(string ad, double istem, double kapasite, string birim, string komb = "", string not = null) => Kontroller.Add(new Kontrol(ad, istem, kapasite, birim, komb, not));
    }

    /// <summary>
    /// Soğuk şekillendirilmiş çelik eleman dayanımları — AISI S100-16 (YDKT / LRFD), Hafif Çelik Yönetmeliğinin atıf yaptığı Etkin Genişlik Yöntemi;
    /// çarpılma (distorsiyonel) burkulma Ek 2 kapalı formülleriyle. Birimler N, mm.
    /// </summary>
    public static class Dayanim
    {
        public const double PhiC = 0.85, PhiB = 0.90, PhiV = 0.90, PhiTy = 0.90, PhiTu = 0.75, PhiVida = 0.50, PhiW = 0.85;
        private const double E = Sac.E, Gk = Sac.G, Mu = Sac.Mu;
        private static double Fcr(double k, double w, double t) => k * Math.PI * Math.PI * E / (12 * (1 - Mu * Mu)) * (t / w) * (t / w);
        /// <summary>Etkin genişlik (Ek 1.1): b = ρ·w.</summary>
        public static double Etkin(double w, double t, double k, double f)
        {
            if (w <= 0 || f <= 0) return Math.Max(w, 0);
            double lam = Math.Sqrt(f / Fcr(k, w, t));
            return lam <= 0.673 ? w : w * (1 - 0.22 / lam) / lam;
        }

        /// <summary>Kenar berkitmeli (dudaklı) basınç başlığı: etkin başlık ve etkin dudak (Ek 1.3).</summary>
        public static (double Be, double Ds, double K) DudakliBaslik(CKesit s, double f)
        {
            double t = s.T, w = s.B - 2 * (s.R + t), d = s.C - (s.R + t);
            if (s.C <= 0) { double wu = s.B - (s.R + t); return (Etkin(wu, t, 0.43, f), 0, 0.43); }
            double S = 1.28 * Math.Sqrt(E / f);
            double dsu = Etkin(d, t, 0.43, f);
            if (w / t <= 0.328 * S) return (w, dsu, 4);
            double Ia = Math.Min(399 * Math.Pow(t, 4) * Math.Pow(w / t / S - 0.328, 3), Math.Pow(t, 4) * (115 * (w / t) / S + 5));
            double Is = d * d * d * t / 12, RI = Math.Min(1, Is / Ia), n = Math.Max(1.0 / 3, 0.582 - w / t / (4 * S));
            double Dw = s.C / w;
            double k = Dw <= 0.25 ? 3.57 * Math.Pow(RI, n) + 0.43 : (4.82 - 5 * Math.Min(Dw, 0.8)) * Math.Pow(RI, n) + 0.43;
            k = Math.Min(k, 4);
            return (Etkin(w, t, k, f), dsu * RI, k);
        }

        /// <summary>Düzgün basınçta etkin alan (f gerilmesinde).</summary>
        public static double EtkinAlan(CKesit s, double f)
        {
            double t = s.T;
            if (s.Tur == KesitTuru.Sapka) return s.A;
            double ww = s.H - 2 * (s.R + t), we = Etkin(ww, t, 4, f);
            var (be, ds, _) = DudakliBaslik(s, f);
            double wf = s.C > 0 ? s.B - 2 * (s.R + t) : s.B - (s.R + t), d = s.C > 0 ? s.C - (s.R + t) : 0;
            return Math.Max(0.2 * s.A, s.A - t * ((ww - we) + 2 * (wf - be) + 2 * (d - ds)));
        }

        /// <summary>Güçlü eksen etkin mukavemet momenti (basınç lifi f gerilmesinde): basınç başlığı + dudak + gövdenin basınç bölgesi.</summary>
        public static double EtkinSx(CKesit s, double f)
        {
            double t = s.T;
            if (s.Tur == KesitTuru.Sapka) return EtkinSapka(s, f, true);
            var (be, ds, _) = DudakliBaslik(s, f);
            double wf = s.C > 0 ? s.B - 2 * (s.R + t) : s.B - (s.R + t), d = s.C > 0 ? s.C - (s.R + t) : 0;
            double ww = s.H - 2 * (s.R + t), bw = Etkin(ww, t, 24, f);
            double b1 = bw / 4, b2 = bw / 2, bos = Math.Max(0, ww / 2 - b1 - b2);
            // çıkarılan parçalar (alan, y: kesit ortasından basınç tarafına +)
            var cik = new List<(double A, double Y)>();
            if (wf - be > 1e-9) cik.Add(((wf - be) * t, s.H / 2 - t / 2));
            if (d - ds > 1e-9) cik.Add(((d - ds) * t, s.H / 2 - (s.R + t) - ds - (d - ds) / 2));
            if (bos > 1e-9) cik.Add((bos * t, b2 + bos / 2));
            if (cik.Count == 0) return s.Sx;
            double Ae = s.A - cik.Sum(c => c.A), yb = -cik.Sum(c => c.A * c.Y) / Ae;
            double Ie = s.Ix - cik.Sum(c => c.A * c.Y * c.Y) - Ae * yb * yb;
            return Ie / (s.H / 2 - yb);
        }

        private static double EtkinSapka(CKesit s, double f, bool ustBasinc)
        {
            double t = s.T, bt = s.B - t, hw = s.H - t, bf = s.C - t / 2;
            double wt = s.B - 2 * (s.R + t), wfk = s.C - (s.R + t);
            double btE = bt, bfE = bf;
            if (ustBasinc) btE = bt - (wt - Etkin(wt, t, 4, f)); else bfE = bf - (wfk - Etkin(wfk, t, 0.43, f));
            var p = new[] { (btE * t, s.H - t / 2, 0.0), (2 * hw * t, s.H / 2, 2 * t * hw * hw * hw / 12), (2 * bfE * t, t / 2, 0.0) };
            double A = p.Sum(q => q.Item1), yc = p.Sum(q => q.Item1 * q.Item2) / A, I = p.Sum(q => q.Item3 + q.Item1 * (q.Item2 - yc) * (q.Item2 - yc));
            return I / (ustBasinc ? s.H - yc : yc);
        }
        public static double SapkaMn(CKesit s, Sac m, bool ustBasinc) => EtkinSapka(s, m.Fy, ustBasinc) * m.Fy;

        // ---- çarpılma burkulması başlık özellikleri (basit dudak, θ = 90°)
        private static (double Af, double Jf, double Ixf, double Iyf, double Ixyf, double xo, double hx, double yo) Baslik(CKesit s)
        {
            double t = s.T, b = s.B - t, d = s.C - t / 2;
            double Af = (b + d) * t, Jf = (b + d) * t * t * t / 3;
            double Ixf = t * (t * t * b * b + 4 * b * d * d * d + t * t * b * d + d * d * d * d) / (12 * (b + d));
            double Iyf = t * (b * b * b * b + 4 * d * b * b * b) / (12 * (b + d));
            double Ixyf = t * b * b * d * d / (4 * (b + d));
            return (Af, Jf, Ixf, Iyf, Ixyf, b * b / (2 * (b + d)), -(b * b + 2 * d * b) / (2 * (b + d)), -d * d / (2 * (b + d)));
        }

        /// <summary>Çarpılma burkulma gerilmesi (Ek 2.3.1.3 basınç / 2.3.3.3 eğilme). Lm: çarpılmayı tutan noktalar arası (0 = serbest).</summary>
        public static double Fcrd(CKesit s, bool egilme, double Lm = 0)
        {
            if (s.Tur != KesitTuru.C || s.C <= 0) return double.PositiveInfinity;
            var (Af, Jf, Ixf, Iyf, Ixyf, xo, hx, yo) = Baslik(s);
            double t = s.T, ho = s.H, dx = xo - hx, kok = Ixf * dx * dx - Ixyf * Ixyf / Iyf * dx * dx;
            double Lcr = egilme ? Math.Pow(4 * Math.Pow(Math.PI, 4) * ho * (1 - Mu * Mu) / (t * t * t) * kok + Math.Pow(Math.PI, 4) * Math.Pow(ho, 4) / 720, 0.25)
                                : Math.Pow(6 * Math.Pow(Math.PI, 4) * ho * (1 - Mu * Mu) / (t * t * t) * kok, 0.25);
            double L = Lm > 0 ? Math.Min(Lcr, Lm) : Lcr, pl = Math.PI / L;
            double kfe = Math.Pow(pl, 4) * E * kok + pl * pl * Gk * Jf;
            double kfg = pl * pl * (Af * (dx * dx * Math.Pow(Ixyf / Iyf, 2) - 2 * yo * dx * (Ixyf / Iyf) + hx * hx + yo * yo) + Ixf + Iyf);
            double kwe, kwg;
            if (!egilme) { kwe = E * t * t * t / (6 * ho * (1 - Mu * Mu)); kwg = pl * pl * t * ho * ho * ho / 60; }
            else
            {
                kwe = E * t * t * t / (12 * (1 - Mu * Mu)) * (3 / ho + pl * pl * 19 * ho / 60 + Math.Pow(pl, 4) * ho * ho * ho / 240);
                double xi = 2, Lh = L / ho;
                kwg = ho * t * Math.PI * Math.PI / 13440 * ((45360 * (1 - xi) + 62160) * Lh * Lh + 448 * Math.PI * Math.PI + (1 / (Lh * Lh)) * (53 + 3 * (1 - xi)) * Math.Pow(Math.PI, 4))
                      / (Math.Pow(Math.PI, 4) + 28 * Math.PI * Math.PI * Lh * Lh + 420 * Math.Pow(Lh, 4));
            }
            return (kfe + kwe) / (kfg + kwg);
        }

        public sealed record Basinc(double Pn, double Fn, double Fe, double Ae, double Pnd, string Mod);
        /// <summary>Eksenel basınç (E2–E4): eğilmeli (zayıf eksen), eğilmeli-burulmalı, yerel (etkin alan) ve çarpılma. Boylar mm.</summary>
        public static Basinc Pn(CKesit s, Sac m, double Lx, double Ly, double Lt, double LmCarpilma = 0)
        {
            double sex = Math.PI * Math.PI * E / Math.Pow(Math.Max(Lx, 1) / s.Rx, 2), sey = Math.PI * Math.PI * E / Math.Pow(Math.Max(Ly, 1) / s.Ry, 2);
            double st = (Gk * s.J + Math.PI * Math.PI * E * s.Cw / (Math.Max(Lt, 1) * Math.Max(Lt, 1))) / (s.A * s.Ro2), beta = 1 - s.X0 * s.X0 / s.Ro2;
            double ftb = (sex + st - Math.Sqrt(Math.Max(0, (sex + st) * (sex + st) - 4 * beta * sex * st))) / (2 * beta);
            double fe = Math.Min(sey, ftb); string mod = sey <= ftb ? "eğilmeli burkulma (zayıf eksen)" : "eğilmeli-burulmalı burkulma";
            double lc = Math.Sqrt(m.Fy / fe), fn = lc <= 1.5 ? Math.Pow(0.658, lc * lc) * m.Fy : 0.877 / (lc * lc) * m.Fy;
            double ae = EtkinAlan(s, fn), pn = ae * fn;
            double pnd = double.PositiveInfinity, fd = Fcrd(s, false, LmCarpilma);
            if (!double.IsInfinity(fd))
            {
                double py = s.A * m.Fy, pcrd = s.A * fd, ld = Math.Sqrt(py / pcrd);
                pnd = ld <= 0.561 ? py : (1 - 0.25 * Math.Pow(pcrd / py, 0.6)) * Math.Pow(pcrd / py, 0.6) * py;
                if (pnd < pn) { pn = pnd; mod = "çarpılma burkulması"; }
            }
            return new Basinc(pn, fn, fe, ae, pnd, mod);
        }

        public sealed record Egilme(double Mn, double Fn, double Se, double Mnd, string Mod);
        /// <summary>Güçlü eksen eğilmesi (F2–F4): yanal burulmalı burkulma (Lb), yerel (etkin kesit), çarpılma.</summary>
        public static Egilme Mnx(CKesit s, Sac m, double Lb, double Cb = 1, double LmCarpilma = 0)
        {
            if (s.Tur == KesitTuru.Sapka) { double mn0 = SapkaMn(s, m, true); return new Egilme(mn0, m.Fy, mn0 / m.Fy, mn0, "yerel"); }
            double fn = m.Fy; string mod = "akma / yerel burkulma";
            if (Lb > 1)
            {
                double sey = Math.PI * Math.PI * E / Math.Pow(Lb / s.Ry, 2), st = (Gk * s.J + Math.PI * Math.PI * E * s.Cw / (Lb * Lb)) / (s.A * s.Ro2);
                double fcre = Cb * Math.Sqrt(s.Ro2) * s.A / s.Sx * Math.Sqrt(sey * st);
                if (fcre < 2.78 * m.Fy) { fn = fcre > 0.56 * m.Fy ? 10.0 / 9 * m.Fy * (1 - 10 * m.Fy / (36 * fcre)) : fcre; mod = "yanal burulmalı burkulma"; }
            }
            double se = EtkinSx(s, fn), mn = se * fn, mnd = double.PositiveInfinity, fd = Fcrd(s, true, LmCarpilma);
            if (!double.IsInfinity(fd))
            {
                double my = s.Sx * m.Fy, mcrd = s.Sx * fd, ld = Math.Sqrt(my / mcrd);
                mnd = ld <= 0.673 ? my : (1 - 0.22 * Math.Sqrt(mcrd / my)) * Math.Sqrt(mcrd / my) * my;
                if (mnd < mn) { mn = mnd; mod = "çarpılma burkulması"; }
            }
            return new Egilme(mn, fn, se, mnd, mod);
        }

        /// <summary>Zayıf eksen (gövdeye paralel eksen) eğilmesi, dudaklı C (iç içe makas başlığı): yanal burulmalı burkulma yok (AISI S100 F2 yalnız güçlü eksen);
        /// basınçtaki gövde (rijitleştirilmiş eleman, k = 4) etkin genişliğiyle azaltılmış Sy; kanat ucu basınçta ise dudaklı kanadın etkin oranıyla (Ek 1.3). Güvenli yanda yaklaşım.</summary>
        public static Egilme Mny(CKesit s, Sac m)
        {
            double t = s.T, r = s.R, w = Math.Max(1, s.H - 2 * (r + t)), be = Etkin(w, t, 4, m.Fy), rhoW = (be + 2 * (r + t)) / s.H;
            double bef = DudakliBaslik(s, m.Fy).Be, rhoF = Math.Min(1, (bef + 2 * (r + t)) / s.B);   // dudaklı kanat (Ek 1.3)
            double rho = Math.Min(rhoW, Math.Max(rhoF, 0.5)), mn = rho * s.Sy * m.Fy;
            return new Egilme(mn, m.Fy, rho * s.Sy, mn, "zayıf eksen, etkin kesit");
        }

        /// <summary>Gövde kesme dayanımı, berkitmesiz gövde kv = 5,34 — AISI S100-16 (2020) w/S3-22 G2.1 (Denk. G2.1-1…-5; φv = 0,90).
        /// S3 öncesi denklem (λv ≤ 0,815 Vy, ≤ 1,227 0,815√(VcrVy), üstü Vcr; φv 0,95) λv 0,8–1,2 aralığında %13–20 güvensizdi.</summary>
        public static double Vn(CKesit s, Sac m)
        {
            double h = s.H - 2 * (s.R + s.T), t = s.T, aw = h * t, vy = 0.6 * aw * m.Fy;
            double vcr = aw * Math.PI * Math.PI * E * 5.34 / (12 * (1 - Mu * Mu) * (h / t) * (h / t)), lam = Math.Sqrt(vy / vcr);
            if (lam <= 0.587) return vy;
            double r = Math.Pow(vcr / vy, 0.65);
            return (1 - 0.25 * r) * r * vy;
        }

        /// <summary>İnce sacda bulon ezilmesi, delik deformasyonu dikkate alınmadan — S100 J3.3.1 (φ = 0,60). C Tablo J3.3.1-1 (standart delik),
        /// mf Tablo J3.3.1-2: iki yüzde pul 1,00; tek pul ya da pulsuz 0,75 (betona oturan ray: pul yalnız somun altında).</summary>
        public static double BulonEzilme(double d, double t, double Fu, bool ikiPul)
        {
            double dt = d / t, C = dt < 10 ? 3.0 : dt <= 22 ? 4 - 0.1 * dt : 1.8;
            return 0.60 * C * (ikiPul ? 1.0 : 0.75) * d * t * Fu;
        }

        /// <summary>Gövde buruşması (G5), tek gövdeli C, mesnede bağlı, tek başlıktan yükleme. uc: uç mesnet; N: oturma boyu (mm). Sonuç φPn.</summary>
        public static double GovdeBurusma(CKesit s, Sac m, bool uc, double N)
        {
            double t = s.T, h = s.H - 2 * (s.R + t);
            var (C, CR, CN, Ch, phi) = uc ? (4.0, 0.14, 0.35, 0.02, 0.85) : (13.0, 0.23, 0.14, 0.01, 0.90);
            return phi * C * t * t * m.Fy * (1 - CR * Math.Sqrt(s.R / t)) * (1 + CN * Math.Sqrt(N / t)) * (1 - Ch * Math.Sqrt(h / t));
        }

        /// <summary>Çekme: brüt akma ve net kopma (vida delikleri nDelik × d düşülür) — φTn.</summary>
        /// Vidalı uçta (nDelik &gt; 0) ayrıca bağlantıda çekme kopması S100 J6.2 (Tablo J6-1: vida φ = 0,50; Ae = Us·Ant, vidalı C / şerit için Us = 0,9 güvenli yan).
        public static double Cekme(double A, double t, Sac m, int nDelik, double d)
        {
            double an = A - nDelik * d * t, tn = Math.Min(PhiTy * A * m.Fy, PhiTu * an * m.Fu);
            return nDelik > 0 ? Math.Min(tn, 0.50 * 0.9 * an * m.Fu) : tn;
        }

        /// <summary>Matkap uçlu vida kesme dayanımı φPnv (J4.3: yatma / ezilme). t1: vida başı tarafındaki sac, t2: diğeri; d vida çapı.</summary>
        public static double VidaKesme(double t1, double t2, double d, double Fu1, double Fu2)
        {
            double a = 4.2 * Math.Sqrt(t2 * t2 * t2 * d) * Fu2, b = 2.7 * t1 * d * Fu1, c = 2.7 * t2 * d * Fu2;
            double r = t2 / t1, alt = Math.Min(a, Math.Min(b, c)), ust = Math.Min(b, c);
            double pn = r <= 1 ? alt : r >= 2.5 ? ust : alt + (ust - alt) * (r - 1) / 1.5;
            return PhiVida * pn;
        }
        /// <summary>Vida çekip çıkarma (pull-out) ve baş sıyrılması (pull-over) — φPnt.</summary>
        public static double VidaCekme(double t1, double t2, double d, double dw, double Fu1, double Fu2) => PhiVida * Math.Min(0.85 * t2 * d * Fu2, 1.5 * t1 * dw * Fu1);
        public static readonly (string Ad, double D, double Dw)[] Vidalar = { ("No.8 (4,2 mm)", 4.2, 8.0), ("No.10 (4,8 mm)", 4.8, 10.0), ("No.12 (5,5 mm)", 5.5, 11.0), ("1/4\" (6,3 mm)", 6.3, 12.5) };
        public static (string Ad, double D, double Dw) VidaBul(string ad) { foreach (var v in Vidalar) if (v.Ad == ad) return v; return Vidalar[1]; }
    }
}
