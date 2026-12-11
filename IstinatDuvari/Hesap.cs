using System.Globalization;

namespace IstinatDuvari
{
    /// <summary>Kuvvet (1 m duvar boyu için). Tur: G ağırlık, Q sürşarj düşey, H statik toprak itkisi, S sürşarj itkisi, W su itkisi, U kaldırma, E deprem. Fh > 0 öne doğru (devirici), Fv > 0 aşağı; X ön uçtan, Y temel altından.</summary>
    public sealed record Kuvvet(string Ad, char Tur, double Fh, double Fv, double X, double Y, string Aciklama = "");

    public sealed record Kontrol(string Grup, string Ad, double Istem, double Kapasite, string Birim, string Durum)
    {
        public double Oran => Kapasite > 1e-9 ? Istem / Kapasite : (Istem > 1e-9 ? 99 : 0);
        public bool Yeterli => Oran <= 1.0005;
    }

    /// <summary>Yük birleşimi katsayıları: fG ağırlık, fQ sürşarj (düşey), fH toprak / su itkisi, fS sürşarj itkisi, fE deprem; Kv: +1 yukarı, −1 aşağı.</summary>
    public sealed record Birlesim(string Ad, double FG, double FQ, double FH, double FS, double FE, int Kv);

    public sealed class Donati
    {
        public int Cap; public double Ara;   // mm, cm
        /// <summary>Seçimde istenen alan (cm²/m) ve izin verilen en büyük aralık (cm); karşı yüzle eşlemede kullanılır.</summary>
        public double Gerekli, AraMax = 30;
        /// <summary>Kullanıcı elle seçti (hesaplanan yerine).</summary>
        public bool Elle;
        public Donati(int cap, double ara) { Cap = cap; Ara = ara; }
        /// <summary>cm²/m</summary>
        public double As => Math.PI * Cap * Cap / 400.0 * 100 / Ara;
        public override string ToString() => $"ø{Cap}/{Ara.ToString("0.#", CultureInfo.GetCultureInfo("tr-TR"))}";
    }

    /// <summary>Donatı pozu. Sekil: kesit düzleminde çubuk ekseni (m); Noktalar: kesite dik (boyuna) çubukların kesitteki yerleri.</summary>
    public sealed class Poz
    {
        public int No; public string Ad; public int Cap; public double Ara; public int Adet; public double Boy;
        public (double X, double Y)[] Sekil; public (double X, double Y)[] Noktalar; public bool Ciroz;
        public double Kg => Adet * Boy * Cap * Cap * 0.00617;
        public string Etiket => Ara > 0 ? $"{Adet}ø{Cap}/{Ara.ToString("0.#", CultureInfo.GetCultureInfo("tr-TR"))}" : $"{Adet}ø{Cap}";
    }

    /// <summary>Bir yükleme durumu (statik, deprem kv yukarı, deprem kv aşağı) için katsayılar ve stabilite sonuçları.</summary>
    public sealed class Durum
    {
        public string Ad; public int Kv;   // 0 statik
        public double Teta, TetaIslak, Ka, KaIslak, Kat, KatIslak, Kp;
        public List<Kuvvet> Kuvvetler = new();
        public double Edev, Rdev, Vth, Ptv, Rth, RthDrenajsiz = double.NaN, Rpk, Rpt, N, M, E, Qmax, Qmin, Temas;
    }

    /// <summary>Kesit tasarım sonucu (1 m şerit).</summary>
    public sealed class KesitSonuc
    {
        public string Ad, Yuz; public double H, D, Md, Vd, Vcr, AsHesap, AsMin, AsGerekli; public string KombM, KombV; public Donati Don; public bool Asiri;
    }

    public sealed partial class DuvarHesap
    {
        public readonly DuvarGirdi G;
        public const double GammaSu = 9.81;
        public static readonly int[] TumCaplar = { 8, 10, 12, 14, 16, 18, 20, 22, 25, 28, 32 };
        /// <summary>Hesapta kullanılan çaplar (formdaki seçim).</summary>
        public int[] Caplar => G.KullanilanCaplar;
        /// <summary>Aralıklar tam sayı (cm) ve en az 8 cm. Karşı yüz aynı aralıkta ya da iki katı / yarısı aralıkta seçilir (çirozlar denk gelsin).</summary>
        public static readonly double[] Araliklar = { 30, 25, 20, 15, 12, 10, 8 };
        public const double EnKucukAra = 8;

        // geometri (m)
        public double B, Xf, Hk, Dt, Ys, Xs, Hv, Psi, Fcd, Fyd, Fctd, Kh, Kv, DeltaE, Kc, Ks, Hw;
        public double AlanBeton, Wc, Xc, Yc, Ws, Xws, Yws, Wt, Xwt, Wq, Xwq;
        public (double X, double Y)[] BetonPoligon, ArkaZeminPoligon, OnZeminPoligon;
        public Durum Statik, DepremYukari, DepremAsagi;
        public IEnumerable<Durum> Durumlar => new[] { Statik, DepremYukari, DepremAsagi };
        public List<Birlesim> Birlesimler = new();
        public List<(Birlesim K, double N, double M, double E, double Qmax, double Qmin, double Temas)> TabanGerilmeleri = new();
        public List<Kontrol> Kontroller = new();
        public List<string> Uyarilar = new();
        public KesitSonuc Govde, GovdeUst, OnAmpKesit, ArkaAmpUst, ArkaAmpAlt;
        public Donati GovdeOnDusey, GovdeYatayArka, GovdeYatayOn, TemelAlt, TemelUst, TemelBoyunaAlt, TemelBoyunaUst;
        public double KesimKotu = double.NaN, FilizUst, UstDonatiAlt, OnFilizUst, Ust2DonatiAlt = double.NaN;
        /// <summary>Çiroz ızgarası (cm): yatayda düşey çubuk aralığının, düşeyde yatay çubuk aralığının katı; CirozAdim = kaç yatay çubukta bir.</summary>
        public double CirozX, CirozY; public int CirozAdim = 1;
        public Donati GovdeUst2Donati;
        public List<Poz> Pozlar = new();
        public double BetonM3, KalipM2, DemirKg;
        public bool HepsiYeterli => Kontroller.All(k => k.Yeterli);
        public double EnBuyukOran => Kontroller.Count == 0 ? 0 : Kontroller.Max(k => k.Oran);

        private static double Sq(double x) => x * x;
        private static double Rad(double d) => d * Math.PI / 180;

        /// <summary>Gövde arka yüzünün x'i (y: temel altından).</summary>
        public double Xb(double y) => Xf + G.TepeKal + (G.TabanKal - G.TepeKal) * (G.H - y) / (G.H - Dt);
        public double GovdeKal(double y) => Xb(y) - Xf;
        /// <summary>Temel üst yüzü (ampatman eğimi dahil).</summary>
        public double TemelUstY(double x)
        {
            double xh = Xb(Hk);
            if (x <= Xf) return Xf > 1e-9 ? Dt + G.Guse * x / Xf : Hk;
            if (x >= xh) return B - xh > 1e-9 ? Hk - G.Guse * (x - xh) / (B - xh) : Hk;
            return Hk;
        }
        public double ZeminY(double x) => Ys + Math.Max(0, x - Xs) * Math.Tan(Rad(G.Beta));

        public DuvarHesap(DuvarGirdi g)
        {
            // payandalı duvarda kesit paftası ve metraj bir payanda aralığı için verilir
            if (g.Payandali && g.PayandaAra > 0.5 && Math.Abs(g.Uzunluk - g.PayandaAra) > 1e-6) { g = g.Kopya(); g.Uzunluk = g.PayandaAra; }
            G = g;
            if (g.H <= g.TemelKal + g.Guse + 0.3) throw new InvalidOperationException("Toplam yükseklik temel kalınlığından en az 30 cm büyük olmalı.");
            if (g.TepeKal < 0.15 || g.TabanKal < g.TepeKal - 1e-9) throw new InvalidOperationException("Gövde kalınlığı en az 15 cm olmalı; taban kalınlığı tepe kalınlığından küçük olamaz.");
            if (g.TemelKal < 0.2) throw new InvalidOperationException("Temel kalınlığı en az 20 cm olmalı.");
            if (g.Fi <= 0 || g.Fi >= 50 || g.Gamma <= 0) throw new InvalidOperationException("Zemin parametreleri geçersiz.");
            if (g.Beta < 0 || g.Beta >= g.Fi) throw new InvalidOperationException("Arka zemin eğimi 0 ile φ′ arasında olmalı.");
            if (g.R < 1) throw new InvalidOperationException("r katsayısı en az 1 olmalı.");
            if (g.Payandali && (g.PayandaAra < 1.5 || g.PayandaKal < 0.2)) throw new InvalidOperationException("Payanda aralığı en az 1,5 m, kalınlığı en az 20 cm olmalı.");
            if (g.Payandali && g.ArkaAmp < 0.5) throw new InvalidOperationException("Payandalı duvarda arka ampatman (payanda boyu) en az 0,5 m olmalı.");
            Geometri();
            Katsayilar();
            Statik = DurumKur("Statik", 0);
            DepremYukari = DurumKur("Deprem (düşey yukarı)", +1);
            DepremAsagi = DurumKur("Deprem (düşey aşağı)", -1);
            Stabilite();
            ToptanGocme();
            Betonarme();
            DonatiYerlesimi();
        }

        // ------------------------------------------------------------------ geometri ve ağırlıklar
        private static (double A, double X, double Y) AlanMerkez((double X, double Y)[] p)
        {
            double a = 0, cx = 0, cy = 0;
            for (int i = 0; i < p.Length; i++)
            {
                var (x1, y1) = p[i]; var (x2, y2) = p[(i + 1) % p.Length];
                double c = x1 * y2 - x2 * y1; a += c; cx += (x1 + x2) * c; cy += (y1 + y2) * c;
            }
            a /= 2;
            return Math.Abs(a) < 1e-12 ? (0, 0, 0) : (Math.Abs(a), cx / (6 * a), cy / (6 * a));
        }

        private void Geometri()
        {
            var g = G;
            B = g.B; Xf = g.OnAmp; Dt = g.TemelKal; Hk = Dt + Math.Max(0, g.Guse);
            Ys = g.H - Math.Max(0, g.UstPay); Xs = Xb(Ys); Hv = ZeminY(B);
            Hw = Math.Min(Math.Max(0, g.SuYuk), Hv);
            double xh = Xb(Hk);
            BetonPoligon = new[] { (0.0, 0.0), (B, 0), (B, Dt), (xh, Hk), (Xf + g.TepeKal, g.H), (Xf, g.H), (Xf, Hk), (0, Dt) };
            DisGeometri();
            var bm = AlanMerkez(BetonPoligon);
            AlanBeton = bm.A; Wc = bm.A * g.GammaBeton; Xc = bm.X; Yc = bm.Y;
            // arka ampatman üstündeki zemin (itki düzlemine kadar)
            ArkaZeminPoligon = new[] { (xh, Hk), (B, Dt), (B, Hv), (Xs, Ys) };
            var zm = B - xh > 1e-6 || Xs < B - 1e-6 ? AlanMerkez(ArkaZeminPoligon) : (0, 0, 0);
            // su altında kalan kısım suya doygun ağırlıkla (kaldırma ayrıca taban altında)
            double ekSu = 0;
            if (Hw > Dt + 1e-6 && zm.Item1 > 0)
            {
                // su altı alan: sayısal (dilimlerle)
                int n = 200; double dx = (B - xh) / n;
                for (int i = 0; i < n && dx > 0; i++) { double x = xh + (i + 0.5) * dx; ekSu += Math.Max(0, Math.Min(Hw, ZeminY(x)) - TemelUstY(x)) * dx; }
            }
            Ws = zm.Item1 * g.Gamma + ekSu * (g.GammaDoygun - g.Gamma); Xws = zm.Item2; Yws = zm.Item3;
            PayandaGeometri();
            // ön ampatman üstündeki zemin
            Wt = 0; Xwt = 0;
            if (g.OnDolgu > Dt + 1e-6 && Xf > 1e-6)
            {
                (double, double)[] p;
                if (g.OnDolgu >= Hk - 1e-9) p = new[] { (0.0, Dt), (Xf, Hk), (Xf, g.OnDolgu), (0, g.OnDolgu) };
                else { double xm = (g.OnDolgu - Dt) / g.Guse * Xf; p = new[] { (0.0, Dt), (xm, g.OnDolgu), (0, g.OnDolgu) }; }
                OnZeminPoligon = p; var om = AlanMerkez(p); Wt = om.A * g.Gamma; Xwt = om.X;
            }
            Wq = g.Surjarj * Math.Max(0, B - Xs); Xwq = (Xs + B) / 2;
            double fck = g.Fck; Fcd = fck / 1.5; Fyd = g.Fyk / 1.15; Fctd = 0.35 * Math.Sqrt(fck) / 1.5;
            if (g.Delta > g.Fi * 2 / 3 + 0.01) Uyarilar.Add($"Duvar – zemin sürtünme açısı δ = {g.Delta:0.#}° , (2/3)·φ′ = {g.Fi * 2 / 3:0.#}° sınırını aşıyor (TBDY 16.12.2).");
        }

        private void Katsayilar()
        {
            var g = G;
            Kh = 0.4 * g.Sds / (g.Bodrum ? 1 : g.R); Kv = 0.5 * Kh;
            if (g.Bodrum && g.R > 1) Uyarilar.Add("Bodrum perdesi yerdeğiştirmesine izin verilmeyen duvardır: r = 1 alınmıştır (TBDY Tablo 16.7).");
            Psi = g.ItkiDuzlemi == DuvarGirdi.DuzlemGovde ? Math.Atan2(g.H - Dt, g.TabanKal - g.TepeKal) : Math.PI / 2;
            DeltaE = Rad(g.Delta) + (Math.PI / 2 - Psi);
            Kc = g.DuseyBilesen && !g.Bodrum ? Math.Cos(DeltaE) : 1; Ks = g.DuseyBilesen && !g.Bodrum ? Math.Sin(DeltaE) : 0;
            if (Hw > 1e-6 && g.R > 1) Uyarilar.Add("Arkada yeraltı suyu var: yüksek boşluk suyu basıncı artışı beklenen doygun zeminde r katsayısı 1'den büyük alınmamalıdır (TBDY 16.12.1).");
        }

        public static double KaHesap(double psi, double fi, double delta, double beta, double teta)
        {
            double pay = Sq(Math.Sin(psi + fi - teta)), m = Math.Cos(teta) * Sq(Math.Sin(psi)) * Math.Sin(psi - teta - delta);
            if (beta <= fi - teta)
            {
                double k = Math.Sqrt(Math.Sin(fi + delta) * Math.Sin(fi - beta - teta) / (Math.Sin(psi - teta - delta) * Math.Sin(psi + beta)));
                return pay / (m * Sq(1 + k));
            }
            return pay / m;
        }
        public static double KpHesap(double psi, double fi, double beta, double teta)
        {
            double k = Math.Sqrt(Math.Max(0, Math.Sin(fi) * Math.Sin(fi + beta - teta) / (Math.Sin(psi + teta) * Math.Sin(psi + beta))));
            return Sq(Math.Sin(psi + fi - teta)) / (Math.Cos(teta) * Sq(Math.Sin(psi)) * Math.Sin(psi + teta) * Sq(1 - k));
        }

        /// <summary>Efektif düşey gerilme (yüzeyden z derinlikte; su yüzeyi zw derinlikte).</summary>
        private double SigmaV(double z, double zw) => G.Gamma * Math.Min(z, zw) + (G.GammaDoygun - GammaSu) * Math.Max(0, z - zw);

        /// <summary>
        /// Yüzeyden z derinliğe kadar itki bileşkeleri: statik zemin (Ps, yüzeyden ağırlık merkezi derinliği), sürşarj (Pq), toplam deprem (Pt: zemin ve sürşarj ayrı).
        /// zw: su yüzeyinin derinliği (su yoksa büyük sayı).
        /// </summary>
        private (double Ps, double ZPs, double Pq, double ZPq, double PtZemin, double PtQ) Itki(Durum d, double z, double zw)
        {
            int n = 400; double dz = z / n, ps = 0, mps = 0, pq = 0, mpq = 0, pt = 0, ptq = 0, kvf = 1 - d.Kv * Kv;
            if (z <= 0) return (0, 0, 0, 0, 0, 0);
            for (int i = 0; i < n; i++)
            {
                double zz = (i + 0.5) * dz; bool islak = zz > zw;
                double ka = islak ? Statik?.KaIslak ?? d.KaIslak : Statik?.Ka ?? d.Ka, kat = islak ? d.KatIslak : d.Kat, sv = SigmaV(zz, zw);
                double a = ka * sv * dz, b = ka * G.Surjarj * dz;
                ps += a; mps += a * zz; pq += b; mpq += b * zz;
                pt += kat * kvf * sv * dz; ptq += kat * kvf * G.Surjarj * dz;
            }
            return (ps, ps > 0 ? mps / ps : 0, pq, pq > 0 ? mpq / pq : 0, pt, ptq);
        }

        private Durum DurumKur(string ad, int kv)
        {
            var g = G; var d = new Durum { Ad = ad, Kv = kv };
            double fi = Rad(g.Fi), beta = Rad(g.Beta), dl = Rad(g.Delta), kvf = 1 - kv * Kv;
            if (kv != 0)
            {
                d.Teta = Math.Atan(Kh / kvf);
                double gs = g.GammaDoygun - GammaSu;
                d.TetaIslak = Math.Atan((g.Gecirimli ? g.Gamma : g.GammaDoygun) / gs * Kh / kvf);
                if (d.Teta >= fi - beta) Uyarilar.Add($"{ad}: deprem açısı θ = {d.Teta * 180 / Math.PI:0.0}° ≥ φ′ − β; aktif basınç katsayısı üst sınır bağıntısıyla (Denk. 16.24b) hesaplandı.");
            }
            d.Ka = KaHesap(Psi, fi, dl, beta, 0); d.KaIslak = d.Ka;
            d.Kat = kv == 0 ? d.Ka : KaHesap(Psi, fi, dl, beta, d.Teta);
            d.KatIslak = kv == 0 ? d.Ka : KaHesap(Psi, fi, dl, beta, d.TetaIslak);
            if (g.Bodrum)
            {
                // sükûnet basıncı K0 = (1 − sin φ′)(1 + sin β); deprem artımı Mononobe – Okabe artımı (Kat − Ka) olarak eklenir
                double k0 = (1 - Math.Sin(fi)) * (1 + Math.Sin(beta)), ka0 = KaHesap(Psi, fi, 0, beta, 0);
                d.Ka = d.KaIslak = k0;
                d.Kat = kv == 0 ? k0 : k0 + KaHesap(Psi, fi, 0, beta, d.Teta) - ka0;
                d.KatIslak = kv == 0 ? k0 : k0 + KaHesap(Psi, fi, 0, beta, d.TetaIslak) - ka0;
            }
            d.Kp = KpHesap(Math.PI / 2, fi, 0, kv == 0 ? 0 : d.Teta);
            var k = d.Kuvvetler;
            // ağırlıklar
            k.Add(new Kuvvet("Duvar (beton)", 'G', 0, Wc, Xc, Yc, $"{AlanBeton:0.000} m² × {g.GammaBeton:0.##}"));
            if (Ws > 0) k.Add(new Kuvvet("Arka ampatman üstü zemin", 'G', 0, Ws, Xws, Yws));
            if (Wt > 0) k.Add(new Kuvvet("Ön ampatman üstü zemin", 'G', 0, Wt, Xwt, (Dt + g.OnDolgu) / 2));
            if (Wq > 0) k.Add(new Kuvvet("Sürşarj (düşey)", 'Q', 0, Wq, Xwq, Hv));
            // itkiler (itki düzlemi: topuk ucundan geçen düşey düzlem, yükseklik Hv)
            double zw = Hw > 1e-6 ? Hv - Hw : 1e9;
            var it = Itki(d, Hv, zw);
            k.Add(new Kuvvet("Aktif toprak itkisi (statik)", 'H', it.Ps * Kc, it.Ps * Ks, B, Hv - it.ZPs, $"Pas = {it.Ps:0.00}"));
            if (it.Pq > 0) k.Add(new Kuvvet("Sürşarj itkisi (statik)", 'S', it.Pq * Kc, it.Pq * Ks, B, Hv - it.ZPq, $"Qas = {it.Pq:0.00}"));
            if (Hw > 1e-6)
            {
                k.Add(new Kuvvet("Su itkisi", 'W', 0.5 * GammaSu * Hw * Hw, 0, B, Hw / 3));
                k.Add(new Kuvvet("Su kaldırma kuvveti", 'U', 0, -0.5 * GammaSu * Hw * B, 2 * B / 3, 0));
            }
            if (kv != 0)
            {
                double pad = it.PtZemin - it.Ps, qad = it.PtQ - it.Pq;
                k.Add(new Kuvvet("Dinamik toprak itkisi", 'E', pad * Kc, pad * Ks, B, Hv / 2, $"Pad = {pad:0.00}"));
                if (Math.Abs(qad) > 1e-9) k.Add(new Kuvvet("Sürşarj dinamik itkisi", 'E', qad * Kc, qad * Ks, B, Hv / 2, $"Qad = {qad:0.00}"));
                k.Add(new Kuvvet("Duvar eylemsizlik kuvveti kh·Wc", 'E', Kh * Wc, 0, Xc, Yc));
                if (g.ZeminEylemsizlik && Ws > 0) k.Add(new Kuvvet("Arka zemin eylemsizlik kuvveti kh·Ws", 'E', Kh * Ws, 0, Xws, Yws));
                if (g.KvAgirlik)
                {
                    k.Add(new Kuvvet("Düşey deprem (duvar)", 'E', 0, -kv * Kv * Wc, Xc, Yc));
                    if (Ws > 0) k.Add(new Kuvvet("Düşey deprem (arka zemin)", 'E', 0, -kv * Kv * Ws, Xws, Yws));
                    if (Wt > 0) k.Add(new Kuvvet("Düşey deprem (ön zemin)", 'E', 0, -kv * Kv * Wt, Xwt, 0));
                }
                if (Hw > 1e-6 && g.Gecirimli) k.Add(new Kuvvet("Dinamik su basıncı", 'E', 7.0 / 12 * Kh * GammaSu * Hw * Hw, 0, B, 0.4 * Hw));
            }
            return d;
        }

        // ------------------------------------------------------------------ stabilite
        private static double Carpan(Birlesim b, char tur) => tur switch { 'G' => b.FG, 'Q' => b.FQ, 'H' => b.FH, 'W' => b.FH, 'S' => b.FS, 'E' => b.FE, 'U' => 1, _ => 0 };

        private Durum DurumAl(int kv) => kv > 0 ? DepremYukari : kv < 0 ? DepremAsagi : Statik;

        /// <summary>Birleşim altında temel tabanı: N (aşağı +), merkeze göre M (ön uca doğru +), yatay H.</summary>
        public (double N, double M, double H) TabanKuvvet(Birlesim b)
        {
            double n = 0, m = 0, h = 0;
            foreach (var f in DurumAl(b.Kv).Kuvvetler)
            {
                double c = Carpan(b, f.Tur); if (c == 0) continue;
                n += c * f.Fv; h += c * f.Fh; m += c * (f.Fh * f.Y - f.Fv * (f.X - B / 2));
            }
            return (n, m, h);
        }

        /// <summary>Taban gerilmesi dağılımı: q(x). Çekme almayan zemin; dışmerkezlik B/6'yı aşarsa üçgen dağılım.</summary>
        public (double Qmax, double Qmin, double Temas, Func<double, double> Q) Gerilme(double n, double m)
        {
            if (n <= 1e-9) return (double.PositiveInfinity, 0, 0, x => 0);
            double e = m / n, ea = Math.Abs(e);
            if (ea <= B / 6 + 1e-12)
            {
                double q0 = n / B * (1 + 6 * e / B), q1 = n / B * (1 - 6 * e / B);
                return (Math.Max(q0, q1), Math.Min(q0, q1), B, x => q0 + (q1 - q0) * x / B);
            }
            double lc = 3 * (B / 2 - ea);
            if (lc <= 1e-6) return (double.PositiveInfinity, 0, 0, x => 0);
            double qm = 2 * n / lc;
            return e > 0 ? (qm, 0, lc, x => x < lc ? qm * (1 - x / lc) : 0) : (qm, 0, lc, x => x > B - lc ? qm * (1 - (B - x) / lc) : 0);
        }

        private void Stabilite()
        {
            var g = G;
            foreach (var d in Durumlar)
            {
                bool dep = d.Kv != 0;
                d.Edev = d.Kuvvetler.Sum(f => f.Fh * f.Y) + d.Kuvvetler.Where(f => f.Tur == 'U').Sum(f => -f.Fv * f.X);
                d.Rdev = d.Kuvvetler.Where(f => f.Tur != 'U').Sum(f => f.Fv * f.X);
                d.Vth = d.Kuvvetler.Sum(f => f.Fh);
                d.Ptv = d.Kuvvetler.Sum(f => f.Fv);
                double gRh = dep ? g.KayDeprem : g.KayStatik, gDev = dep ? g.DevDeprem : g.DevStatik;
                d.Rth = Math.Max(0, d.Ptv) * g.TanDeltaTaban / gRh;
                var servis = new Birlesim("G + Q" + (dep ? " ± E" : ""), 1, 1, 1, 1, dep ? 1 : 0, d.Kv);
                var (n, m, _) = TabanKuvvet(servis); var ge = Gerilme(n, m);
                d.N = n; d.M = m; d.E = n > 0 ? m / n : double.PositiveInfinity; d.Qmax = ge.Qmax; d.Qmin = ge.Qmin; d.Temas = ge.Temas;
                if (g.Cu > 0) d.RthDrenajsiz = Math.Max(0, B - 2 * Math.Abs(d.E)) * g.Cu / gRh;
                double hp = g.OnDolgu + (g.Dis ? g.DisDerinlik : 0);
                if ((g.Pasif || g.Dis) && hp > 0)
                {
                    d.Rpk = 0.5 * (1 - d.Kv * Kv) * g.Gamma * d.Kp * hp * hp; d.Rpt = d.Rpk / g.PasifKat;
                }
                if (g.Bodrum) continue;   // yatay kuvvetler döşeme ve temele aktarılır: stabilite yapı hesabında
                string da = dep ? (d.Kv > 0 ? "deprem, kv yukarı" : "deprem, kv aşağı") : "statik";
                Kontroller.Add(new Kontrol("Devrilme", $"Devrilme ({da}): Edev ≤ Rdev / {gDev:0.0#}", d.Edev, d.Rdev / gDev, "kN·m/m", d.Ad));
                Kontroller.Add(new Kontrol("Kayma", $"Kayma ({da}): Vth ≤ Rth + {g.PasifOran:0.0#}·Rpt", d.Vth, d.Rth + g.PasifOran * d.Rpt, "kN/m", d.Ad));
                if (g.Cu > 0) Kontroller.Add(new Kontrol("Kayma", $"Kayma, drenajsız ({da}): Vth ≤ Ac·cu / γRh + {g.PasifOran:0.0#}·Rpt", d.Vth, d.RthDrenajsiz + g.PasifOran * d.Rpt, "kN/m", d.Ad));
                Kontroller.Add(new Kontrol("Dışmerkezlik", dep ? $"Dışmerkezlik ({da}): e ≤ B / 3" : "Dışmerkezlik (statik): e ≤ B / 6 (tabanda çekme yok)", Math.Abs(d.E), dep ? B / 3 : B / 6, "m", d.Ad));
            }
            // taşıma gücü ve betonarme birleşimleri
            double fh = g.HKatsayi;
            Birlesimler.Add(new Birlesim($"1,4G + 1,6Q + {fh:0.0#}H", 1.4, 1.6, fh, 1.6, 0, 0));
            Birlesimler.Add(new Birlesim($"0,9G + {fh:0.0#}H", 0.9, 0, fh, 1.6, 0, 0));
            Birlesimler.Add(new Birlesim("G + Q + E (kv yukarı)", 1, 1, 1, 1, 1, +1));
            Birlesimler.Add(new Birlesim("G + Q + E (kv aşağı)", 1, 1, 1, 1, 1, -1));
            Birlesimler.Add(new Birlesim("0,9G + E (kv yukarı)", 0.9, 0, 1, 0, 1, +1));
            Birlesimler.Add(new Birlesim("0,9G + E (kv aşağı)", 0.9, 0, 1, 0, 1, -1));
            foreach (var b in Birlesimler)
            {
                var (n, m, _) = TabanKuvvet(b); var ge = Gerilme(n, m);
                TabanGerilmeleri.Add((b, n, m, n > 0 ? m / n : double.PositiveInfinity, ge.Qmax, ge.Qmin, ge.Temas));
            }
            foreach (var grup in new[] { ("statik", 0), ("deprem", 1) })
            {
                if (g.Bodrum) break;
                var t = TabanGerilmeleri.Where(x => (x.K.FE > 0) == (grup.Item2 == 1)).OrderByDescending(x => x.Qmax).First();
                Kontroller.Add(new Kontrol("Taşıma gücü", $"Taban basıncı ({grup.Item1}): qo ≤ qt", t.Qmax, g.Qt, "kPa", t.K.Ad));
            }
        }

        // ------------------------------------------------------------------ betonarme
        private static double Integ(Func<double, double> f, double a, double b, int n = 240)
        {
            if (b <= a) return 0; double h = (b - a) / n, s = 0;
            for (int i = 0; i < n; i++) s += f(a + (i + 0.5) * h);
            return s * h;
        }

        /// <summary>Gövde kesit tesirleri: temel altından y yüksekliğindeki yatay kesitte moment ve kesme (1 m).</summary>
        public (double M, double V) GovdeTesir(double y, Birlesim b)
        {
            var d = DurumAl(b.Kv); double z = Ys - y; if (z <= 0) return (0, 0);
            double zw = Hw > 1e-6 ? Ys - Hw : 1e9;
            var it = Itki(d, z, zw);
            double m = b.FH * it.Ps * Kc * (z - it.ZPs) + b.FS * it.Pq * Kc * (z - it.ZPq), v = b.FH * it.Ps * Kc + b.FS * it.Pq * Kc;
            double hs = Hw - y;
            if (hs > 0) { m += b.FH * 0.5 * GammaSu * hs * hs * hs / 3; v += b.FH * 0.5 * GammaSu * hs * hs; }
            if (b.FE > 0)
            {
                double dp = (it.PtZemin - it.Ps) + (it.PtQ - it.Pq);
                m += b.FE * dp * Kc * z / 2; v += b.FE * dp * Kc;
                // gövde eylemsizliği (kesit üstünde kalan beton)
                double a = Integ(yy => GovdeKal(yy), y, G.H), sm = Integ(yy => GovdeKal(yy) * (yy - y), y, G.H);
                m += b.FE * Kh * G.GammaBeton * sm; v += b.FE * Kh * G.GammaBeton * a;
                if (hs > 0 && G.Gecirimli) { double ds = 7.0 / 12 * Kh * GammaSu * hs * hs; m += b.FE * ds * 0.4 * hs; v += b.FE * ds; }
            }
            return (m, v);
        }

        private double ZeminSutunu(double x)
        {
            double ust = ZeminY(x), alt = TemelUstY(x), su = Math.Max(0, Math.Min(Hw, ust) - alt);
            return G.Gamma * Math.Max(0, ust - alt) + (G.GammaDoygun - G.Gamma) * su;
        }

        /// <summary>Ön ampatman: gövde ön yüzünde moment (alt lif çekme +) ve yüzden d içeride kesme.</summary>
        public (double M, double V) OnAmpTesir(Birlesim b, double dFaydali)
        {
            if (Xf < 1e-6) return (0, 0);
            var (n, m, _) = TabanKuvvet(b); var q = Gerilme(n, m).Q;
            double fg = b.FG * (b.FE > 0 && G.KvAgirlik ? 1 - b.Kv * Kv : 1);
            double Net(double x) => q(x) + (Hw > 0 ? GammaSu * Hw * x / B : 0) - fg * G.GammaBeton * TemelUstY(x);
            return (Integ(x => Net(x) * (Xf - x), 0, Xf), Integ(Net, 0, Math.Max(0, Xf - dFaydali)));
        }

        /// <summary>Arka ampatman: gövde arka yüzünde moment (üst lif çekme +) ve yüzden d içeride kesme (aşağı +).</summary>
        public (double M, double V) ArkaAmpTesir(Birlesim b, double dFaydali)
        {
            double xh = Xb(Hk); if (B - xh < 1e-6) return (0, 0);
            var (n, m, _) = TabanKuvvet(b); var q = Gerilme(n, m).Q;
            double Net(double x) => ArkaYuk(b, x) - q(x) - (Hw > 0 ? GammaSu * Hw * x / B : 0);
            double pv = G.TopukPv ? ArkaPv(b) : 0;
            return (Integ(x => Net(x) * (x - xh), xh, B) + pv * (B - xh), Integ(Net, Math.Min(B, xh + dFaydali), B) + pv);
        }

        /// <summary>Arka ampatman üstünde aşağı yayılı yük (kN/m²): beton, zemin sütunu ve sürşarj, birleşim katsayılarıyla.</summary>
        public double ArkaYuk(Birlesim b, double x)
        {
            double fg = b.FG * (b.FE > 0 && G.KvAgirlik ? 1 - b.Kv * Kv : 1);
            return fg * (G.GammaBeton * TemelUstY(x) + ZeminSutunu(x)) + (x >= Xs ? b.FQ * G.Surjarj : 0);
        }
        /// <summary>Topuk ucuna inen aktif itki düşey bileşenleri (kN/m), birleşim katsayılarıyla.</summary>
        public double ArkaPv(Birlesim b) => DurumAl(b.Kv).Kuvvetler.Where(f => f.Tur is 'H' or 'S' or 'E' && f.Fh != 0).Sum(f => Carpan(b, f.Tur) * f.Fv);
        public Durum DurumBul(int kv) => DurumAl(kv);

        private double K1 => G.Fck <= 25 ? 0.85 : G.Fck <= 30 ? 0.82 : G.Fck <= 35 ? 0.79 : G.Fck <= 40 ? 0.76 : G.Fck <= 45 ? 0.73 : 0.70;

        /// <summary>Tek donatılı dikdörtgen kesit (b = 1 m): Md kN·m, d m → As cm²/m. Kesit yetmezse NaN.</summary>
        public double AsHesap(double md, double d)
        {
            if (md <= 0) return 0;
            double k = 2 * md / (0.85 * Fcd * 1000 * 1.0), disk = d * d - k;
            if (disk < 0) return double.NaN;
            double a = d - Math.Sqrt(disk), asm2 = 0.85 * Fcd * 1000 * a / (Fyd * 1000);
            double robMax = 0.85 * (0.85 * Fcd / Fyd * K1 * 600 / (600 + Fyd));
            return asm2 / d > robMax ? double.NaN : asm2 * 1e4;
        }
        public double Vcr(double d) => 0.65 * Fctd * 1000 * d;

        /// <summary>En az alanlı çap / aralık seçimi; eşitlikte büyük aralık. Uygun yoksa null.</summary>
        public Donati Sec(double asGerekli, double araMax, int capMin = 0, int capMax = 32, IEnumerable<double> aralar = null)
        {
            Donati en = null; int cm = Math.Max(capMin, (int)G.MinCap);
            var ar = (aralar ?? Araliklar).Where(a => a <= araMax + 1e-9 && a >= EnKucukAra - 1e-9 && Math.Abs(a - Math.Round(a)) < 1e-9).Distinct().ToList();
            foreach (var c in Caplar.Where(c => c >= cm && c <= capMax))
                foreach (var a in ar)
                {
                    var dn = new Donati(c, a);
                    if (dn.As + 1e-9 < asGerekli) continue;
                    if (en == null || dn.As < en.As - 1e-9 || (Math.Abs(dn.As - en.As) < 1e-9 && dn.Ara > en.Ara)) en = dn;
                }
            if (en != null) { en.Gerekli = asGerekli; en.AraMax = araMax; }
            return en;
        }

        /// <summary>Karşı yüz aralık kuralı: aynı aralık ya da biri diğerinin iki katı (ör. 10 / 20).</summary>
        public static bool AraUyumlu(Donati a, Donati b)
            => a == null || b == null || Math.Abs(a.Ara - b.Ara) < 1e-9 || Math.Abs(a.Ara - 2 * b.Ara) < 1e-9 || Math.Abs(2 * a.Ara - b.Ara) < 1e-9;

        /// <summary>Ana yüze (asil) uyan karşı yüz donatısı: aralık asil ile aynı, iki katı ya da yarısı; en az alanlı çap.</summary>
        public Donati Esle(Donati asil, double gerekli, double araMax, int capMax = 32)
        {
            if (asil == null) return Sec(gerekli, araMax, 0, capMax);
            var aralar = new[] { asil.Ara * 2, asil.Ara, asil.Ara / 2 };
            return Sec(gerekli, araMax, 0, capMax, aralar) ?? Sec(gerekli, Math.Max(araMax, asil.Ara), 0, 32, new[] { asil.Ara, asil.Ara / 2 }) ?? Sec(gerekli, araMax, 0, capMax);
        }

        /// <summary>Karşılıklı iki yüz: gerekli alanı büyük olan serbest seçilir, öbürü ona uydurulur.</summary>
        public (Donati A, Donati B) CiftSec(double asA, double araA, double asB, double araB)
        {
            if (asA >= asB) { var a = Sec(asA, araA); return (a, Esle(a, asB, araB)); }
            var b = Sec(asB, araB); return (Esle(b, asA, araA), b);
        }

        private KesitSonuc KesitTasarla(string ad, string yuz, double h, Func<Birlesim, double, (double M, double V)> tesir, bool pozitif, double araMax)
        {
            var g = G; var s = new KesitSonuc { Ad = ad, Yuz = yuz, H = h };
            double cap = 16;
            for (int tur = 0; tur < 3; tur++)
            {
                s.D = h - g.Paspayi / 100 - cap / 2000; s.Md = 0; s.Vd = 0; s.KombM = s.KombV = "—";
                foreach (var b in Birlesimler)
                {
                    var (m, v) = tesir(b, s.D); if (!pozitif) m = -m;
                    if (m > s.Md) { s.Md = m; s.KombM = b.Ad; }
                    if (Math.Abs(v) > s.Vd) { s.Vd = Math.Abs(v); s.KombV = b.Ad; }
                }
                s.Vcr = Vcr(s.D); s.AsHesap = AsHesap(s.Md, s.D); s.AsMin = g.MinOran * 100 * s.D * 100;
                s.Asiri = double.IsNaN(s.AsHesap);
                s.AsGerekli = s.Asiri ? double.NaN : Math.Max(s.AsHesap, s.AsMin);
                s.Don = s.Asiri ? null : Sec(s.AsGerekli, araMax);
                if (s.Don == null || s.Don.Cap == (int)cap) break;
                cap = s.Don.Cap;
            }
            return s;
        }

        private void KesitKontrol(KesitSonuc s, bool kesme = true)
        {
            if (s.Asiri || s.Don == null)
                Kontroller.Add(new Kontrol("Betonarme", $"{s.Ad}: eğilme — kesit yetersiz (kalınlık artırılmalı)", s.Md, 0, "kN·m/m", s.KombM));
            else
                Kontroller.Add(new Kontrol("Betonarme", $"{s.Ad}: eğilme donatısı {s.Don} ({s.Yuz})", s.AsGerekli, s.Don.As, "cm²/m", s.KombM));
            if (kesme) Kontroller.Add(new Kontrol("Betonarme", $"{s.Ad}: kesme Vd ≤ Vcr (kesme donatısız)", s.Vd, s.Vcr, "kN/m", s.KombV));
        }

        /// <summary>Gövdede y kotunda gerekli arka yüz donatısı (cm²/m), en az oran dahil.</summary>
        public double GovdeAsGerekli(double y, int cap)
        {
            double d = GovdeKal(y) - G.Paspayi / 100 - cap / 2000.0, md = Birlesimler.Max(b => GovdeTesir(y, b).M);
            double a = AsHesap(md, d);
            return double.IsNaN(a) ? double.PositiveInfinity : Math.Max(a, G.MinOran * 1e4 * d);
        }

        private void Betonarme()
        {
            if (G.Agirlik) { AgirlikTahkik(); return; }
            var g = G; double hGovde = GovdeKal(Hk);
            // gövde tabanı: kesme, yüzden d yukarıda
            Govde = KesitTasarla("Gövde tabanı", "arka yüz", hGovde, (b, d) => (GovdeTesir(Hk, b).M, GovdeTesir(Math.Min(Ys, Hk + d), b).V), true, g.AnaAraMax);
            Govde.Don = Elle("GovdeArka", Govde.Don);
            KesitKontrol(Govde);
            OnAmpKesit = KesitTasarla("Ön ampatman", "alt yüz", Hk, OnAmpTesir, true, g.AnaAraMax);
            ArkaAmpUst = KesitTasarla("Arka ampatman", "üst yüz", Hk, ArkaAmpTesir, true, g.AnaAraMax);
            ArkaAmpAlt = KesitTasarla("Arka ampatman (ters moment)", "alt yüz", Hk, ArkaAmpTesir, false, g.AnaAraMax);
            // temel alt donatısı tek poz: ön ampatman ile arka ampatman ters momentinin büyüğü
            double asAlt = new[] { OnAmpKesit, ArkaAmpAlt }.Max(k => k.Asiri ? double.PositiveInfinity : k.AsGerekli);
            double asUst = ArkaAmpUst.Asiri ? double.PositiveInfinity : ArkaAmpUst.AsGerekli;
            if (!double.IsInfinity(asAlt) && !double.IsInfinity(asUst))
            {   // alt ve üst enine çubuklar aynı ya da iki kat aralıkta
                (TemelAlt, TemelUst) = CiftSec(asAlt, g.AnaAraMax, asUst, g.AnaAraMax);
                ArkaAmpUst.Don = TemelUst;
            }
            else { TemelAlt = double.IsInfinity(asAlt) ? null : Sec(asAlt, g.AnaAraMax); TemelUst = ArkaAmpUst.Don; }
            TemelAlt = Elle("TemelAlt", TemelAlt); TemelUst = Elle("TemelUst", TemelUst);
            if (TemelUst != null) ArkaAmpUst.Don = TemelUst;
            if (Xf > 1e-6) { OnAmpKesit.Don = TemelAlt ?? OnAmpKesit.Don; KesitKontrol(OnAmpKesit); }
            if (B - Xb(Hk) > 1e-6)
            {
                KesitKontrol(ArkaAmpUst);
                if (ArkaAmpAlt.Md > 1e-6) { ArkaAmpAlt.Don = TemelAlt ?? ArkaAmpAlt.Don; KesitKontrol(ArkaAmpAlt, false); }
            }
            // gövde: yatay ve ön yüz donatıları (ortalama kalınlık)
            double tort = (g.TepeKal + hGovde) / 2 * 100;   // cm
            double asAna = Govde.Don?.As ?? 0;
            double araDuvar = Math.Min(30, Math.Min(g.DagAraMax + 5, 1.5 * g.TepeKal * 100));
            GovdeYatayArka = Sec(Math.Max(g.YatayOran * 100 * tort / 2, asAna / 5), araDuvar, 0, 16) ?? Sec(Math.Max(g.YatayOran * 100 * tort / 2, asAna / 5), araDuvar);
            GovdeYatayOn = Sec(g.YatayOran * 100 * tort / 2, araDuvar, 0, 16) ?? Sec(g.YatayOran * 100 * tort / 2, araDuvar);
            GovdeYatayArka = GovdeYatayOn = Buyuk(GovdeYatayArka, GovdeYatayOn);   // iki yüzde aynı çap ve aralık (kullanıcı tercihi: dağıtma donatıları karşılıklı)
            GovdeYatayArka = GovdeYatayOn = Elle("GovdeYatay", GovdeYatayArka);
            GovdeOnDusey = Elle("GovdeOn", Esle(Govde.Don, g.OnDuseyOran * 100 * tort, araDuvar));   // ön düşey arka ana donatıyla aynı / iki kat aralıkta
            // temel boyuna (dağıtma): her doğrultuda 0,002 (iki yüze bölünür), ana donatının 1/5'inden az değil, aralık ≤ 25
            double hort = (Dt + Hk) / 2 * 100, araTemel = Math.Min(25, g.DagAraMax);
            (TemelBoyunaAlt, TemelBoyunaUst) = CiftSec(Math.Max(0.002 * 100 * hort / 2, (TemelAlt?.As ?? 0) / 5), araTemel, Math.Max(0.002 * 100 * hort / 2, (TemelUst?.As ?? 0) / 5), araTemel);
            TemelBoyunaAlt = Elle("TemelBoyunaAlt", TemelBoyunaAlt); TemelBoyunaUst = Elle("TemelBoyunaUst", TemelBoyunaUst);
            double asTmin = g.MinOran * 1e4 * (Hk - g.Paspayi / 100 - 0.008);
            if (TemelUst == null) TemelUst = Esle(TemelAlt, asTmin, g.AnaAraMax);
            if (TemelAlt == null) TemelAlt = Esle(TemelUst, asTmin, g.AnaAraMax);
            if (g.Bodrum) BodrumBetonarme();
            else if (g.Payandali) PayandaBetonarme();
            if (g.Dis) DisBetonarme();
            AralikUyumu();
            ElleUygula();
        }

        /// <summary>Son denetim: karşılıklı yüzlerde aralık kuralı (aynı ya da iki kat). Bozulan çiftte gerekli alanı küçük olan yüz yeniden seçilir.</summary>
        private void AralikUyumu()
        {
            Donati Duzelt(Donati asil, Donati karsi) => AraUyumlu(asil, karsi) || karsi.Elle ? karsi : Esle(asil, Math.Max(karsi.Gerekli, 1e-6), karsi.AraMax) ?? karsi;
            if (Govde?.Don != null && GovdeOnDusey != null && !AraUyumlu(Govde.Don, GovdeOnDusey)) GovdeOnDusey = Duzelt(Govde.Don, GovdeOnDusey);
            void Cift(ref Donati a, ref Donati b)
            {
                if (a == null || b == null || AraUyumlu(a, b)) return;
                if (a.Elle != b.Elle) { if (a.Elle) b = Duzelt(a, b); else a = Duzelt(b, a); }   // elle seçilen yüz sabit, öbürü ona uyar
                else if ((a.Gerekli > 0 ? a.Gerekli : a.As) >= (b.Gerekli > 0 ? b.Gerekli : b.As)) b = Duzelt(a, b); else a = Duzelt(b, a);
            }
            Cift(ref TemelAlt, ref TemelUst);
            Cift(ref TemelBoyunaAlt, ref TemelBoyunaUst);
            foreach (var (a, b, ad) in new[] { (Govde?.Don, GovdeOnDusey, "gövde arka / ön düşey"), (TemelAlt, TemelUst, "temel alt / üst enine"), (TemelBoyunaAlt, TemelBoyunaUst, "temel alt / üst boyuna") })
                if (!AraUyumlu(a, b)) Uyarilar.Add(a.Elle && b.Elle ? $"Elle donatı: {ad} ({a} – {b}) aynı ya da iki kat aralıkta değil; çirozlar iki yüzdeki çubuklara denk gelmeyebilir." : $"Donatı aralığı: {ad} ({a} – {b}) aynı ya da iki kat aralıkta seçilemedi; çap listesini genişletin.");
        }
    }

}
