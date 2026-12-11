using System.Globalization;
using CelikCati;

namespace CelikPlatform
{
    public enum ElemanTuru { Kolon, Ana, Tali, Capraz }

    public sealed class Dugum
    {
        public int No; public P3 P; public bool Mesnet; public string Ad;
    }

    public sealed class Eleman
    {
        public Dugum I, J; public Uye U; public double L; public Cubuk3D C;
        public ElemanTuru Tur => U.Tur; public Kesit K => U.K;
    }

    /// <summary>Fiziksel çubuk: kolon, iki aks arası ana kiriş, iki hat arası tali kiriş ya da çapraz. Bir ya da birkaç sonlu elemandan oluşur.</summary>
    public sealed class Uye
    {
        public ElemanTuru Tur; public Kesit K; public Blok B;
        public List<Dugum> D = new(); public List<Eleman> E = new();
        /// <summary>Aks boyu (m) ve kesim boyu (m; birleşen parçaların yüzünden yüzüne).</summary>
        public double L, Boy;
        public string Poz = "";
        public int Kad = -1, Ist = -1, Hat = -1;
        /// <summary>Tali kirişin çizimdeki x konumu (rıhtta alt kademenin arka kirişi kolon yüzünün önünde durur).</summary>
        public double XCizim;
        public bool Kenar; public Panel Panel;
        /// <summary>Enine (y doğrultusunda) kiriş: aks üzerindekiler ana kiriş kesitinde (kolondan kolona), aradakiler tali kiriş.</summary>
        public bool Enine;
        /// <summary>Çaprazın kolon yüzündeki eksen uçları (alt, üst).</summary>
        public P3 CizA, CizB;
        /// <summary>X çaprazda orta birleşim: kesilen çubuk 2 parçadır (Boy = parça boyu); Orta kesişim noktası, KesimPayi eksen boyunca sürekli çubuğun yüzüne kadar olan pay.</summary>
        public int Parca = 1; public P3 Orta; public double KesimPayi;
        /// <summary>Tali kirişe etkiyen alan yükü şerit genişliği (m).</summary>
        public double Serit;
    }

    /// <summary>Enine aks (kademeye paralel kolon sırası): x konumu; rıht aksında kolon yüksek kademenin altındadır.</summary>
    public sealed class Istasyon
    {
        public double X; public string Ad = ""; public double Zemin;
        public List<int> Kad = new();
        public bool Riht; public double DuzlemX;
        public double ZUst;     // bu akstaki kolonların üst (çelik üstü) kotu
    }

    public sealed class HatY { public double Y; public string Ad = ""; }

    public sealed class KademeM
    {
        public int No; public Kademe K;
        /// <summary>Çelik üstü (kaplama altı) ve kiriş eksen kotu (z, m).</summary>
        public double ZUst, Zc;
        public List<int> Ist = new();
        /// <summary>Tali kiriş konumları (model x, çizim x, aks üzerinde mi).</summary>
        public List<(double X, double XCizim, bool Aks)> Tali = new();
        public double Alan;
    }

    /// <summary>Çapraz atılabilecek göz: iki komşu kolon arası düşey panel. Yon 'X': boyuna (bir hat üzerinde iki aks arası); 'Y': enine (bir aks üzerinde iki hat arası).</summary>
    public sealed class Panel
    {
        public string Anahtar = ""; public char Yon; public Blok B;
        public Dugum A0, A1, B0, B1;      // A: küçük koordinatlı kolon (0 taban, 1 üst), B: büyük koordinatlı kolon
        public double H, L; public bool Uygun; public CaprazTipi Tip; public bool Elle;
        public int Ist, Hat, Kad = -1;
        public Uye KA, KB;                // gözün iki kolonu
    }

    public sealed class Blok
    {
        public BlokAltlik A; public string Ad = ""; public int No;
        public List<KademeM> Kademeler = new();
        public List<Istasyon> Ist = new();
        public List<HatY> Hat = new();
        public List<Dugum> Dugumler = new();
        public List<Eleman> Elemanlar = new();
        public List<Uye> Uyeler = new();
        public List<Panel> Paneller = new();
        public double[] FG1, FG2, FQ;     // düğüm yükleri (6n): çelik öz ağırlığı, kaplama + ilave sabit, hareketli
        public double WG1, WG2, WQ, Q;    // toplamlar (kN) ve hareketli yük (kN/m²)
        public double ZeminEnAlcak, ZeminEnYuksek;
        private readonly Dictionary<(long, long, long), Dugum> _d = new();
        public Dugum Bul(double x, double y, double z) => _d.TryGetValue(((long)Math.Round(x * 1000), (long)Math.Round(y * 1000), (long)Math.Round(z * 1000)), out var d) ? d : null;
        public Dugum Al(double x, double y, double z)
        {
            var k = ((long)Math.Round(x * 1000), (long)Math.Round(y * 1000), (long)Math.Round(z * 1000));
            if (!_d.TryGetValue(k, out var d)) { d = new Dugum { P = new P3(x, y, z) }; _d[k] = d; Dugumler.Add(d); }
            return d;
        }
        public IEnumerable<Uye> Kolonlar => Uyeler.Where(u => u.Tur == ElemanTuru.Kolon);
    }

    /// <summary>Taşıyıcı döşeme levhasının tali kirişler arasındaki kontrolü (1 m genişliğinde sürekli şerit).</summary>
    public static class LevhaHesap
    {
        /// <summary>s: tali kiriş aralığı (m); g, q: kN/m². Dönen: en büyük gerilme oranı, sehim (mm), sehim sınırı (mm), belirleyici katman, gerilme, tasarım dayanımı.</summary>
        public static (double GerilmeOrani, double Sehim, double SehimSinir, string Katman, double Sigma, double Fd, double M) Kontrol(IReadOnlyList<KaplamaKatmani> katmanlar, double s, double g, double q)
        {
            var tas = katmanlar.Where(k => k.Tasiyici).ToList();
            if (tas.Count == 0) return (double.PositiveInfinity, 0, 0, "—", 0, 0, 0);
            double sm = s * 1000;
            double ei = tas.Sum(k => k.E * Math.Pow(k.Kalinlik, 3) / 12);            // N·mm² / mm genişlik
            double wu = (1.2 * g + 1.6 * q) * 1e-3, ws = (g + q) * 1e-3;                // N/mm²
            double m = wu * sm * sm / 10;                                             // N·mm / mm (sürekli şerit)
            double oran = 0, sig = 0, fd = 0; string ad = tas[0].Ad;
            foreach (var k in tas)
            {
                double mi = m * (k.E * Math.Pow(k.Kalinlik, 3) / 12) / ei, si = mi * 6 / (k.Kalinlik * k.Kalinlik), fdi = k.Kmod * k.Fm / k.GammaM;
                if (si / fdi > oran) { oran = si / fdi; sig = si; fd = fdi; ad = k.Ad; }
            }
            double sehim = 0.0069 * ws * Math.Pow(sm, 4) / ei;
            return (oran, sehim, sm / 300, ad, sig, fd, m);
        }
    }

    /// <summary>
    /// Kademeli çelik platformun hesap modeli. Her plan parçası (blok) ayrı bir uzay çerçevedir: her rıht hizasında bir enine aks (kolon sırası),
    /// akslar arasında boyuna ana kirişler, ana kirişler arasında enine tali kirişler, seçilen gözlerde düşey çaprazlar.
    /// Çelik, plan sınırının ve kesit çizgisinin içinde kalır: kenar aksları taban levhası + kaplama payı kadar içeride, çelik üstü kaplama kalınlığı kadar aşağıdadır.
    /// </summary>
    public sealed class PlatformModel
    {
        public readonly Altlik A; public readonly PlatformGirdi G;
        public readonly List<Blok> Bloklar = new();
        public readonly Kesit Kolon, Ana, Tali, Capraz; public readonly Celik Celik;
        public readonly List<KaplamaKatmani> Katmanlar = new();
        /// <summary>Kaplama toplam kalınlığı (m), ağırlığı (kN/m²), tali kiriş en büyük aralığı (m), kenar aks payı (m).</summary>
        public readonly double KaplamaH, KaplamaYuk, TaliS, KenarE, LevhaB;
        public readonly bool TaliOtomatik;
        public readonly List<(double X, string Ad)> AksX = new();
        public readonly List<string> Uyarilar = new();
        public double KotSifir => G.KotCizimden && A.KotOkundu ? A.KotSifir : G.ZeminKotu;
        public double Kot(double z) => KotSifir + z;
        public double DosemeKalinligi => G.DosemeKalinligi > 0 ? G.DosemeKalinligi : A.DosemeKalinligi > 0 ? A.DosemeKalinligi * 1000 : 150;
        public const double E = 2.0e8, Gk = 7.7e7;   // kN/m²

        private static string Harf(int i) { string s = ""; i++; while (i > 0) { i--; s = (char)('A' + i % 26) + s; i /= 26; } return s; }

        /// <param name="levhaB">Taban levhası kenarı (mm): kenar aksları levha plan sınırını aşmayacak kadar içeri alınır (0: kolon genişliği).</param>
        public PlatformModel(Altlik a, PlatformGirdi g, double levhaB = 0, double levhaT = 10)
        {
            A = a; G = g; LevhaB = levhaB; LevhaT = levhaT;
            Kolon = Kesit.Bul(g.KolonProfil) ?? throw new InvalidOperationException("Kolon kesiti bulunamadı: " + g.KolonProfil);
            Ana = Kesit.Bul(g.AnaProfil) ?? throw new InvalidOperationException("Ana kiriş kesiti bulunamadı: " + g.AnaProfil);
            Tali = Kesit.Bul(g.TaliProfil) ?? throw new InvalidOperationException("Tali kiriş kesiti bulunamadı: " + g.TaliProfil);
            Capraz = Kesit.Bul(g.CaprazProfil) ?? throw new InvalidOperationException("Çapraz kesiti bulunamadı: " + g.CaprazProfil);
            foreach (var k in new[] { Kolon, Ana, Tali, Capraz }) if (k.Tur != KesitTuru.Kutu) throw new InvalidOperationException("Platformda yalnız kutu profil kullanılır: " + k.Ad);
            Celik = Celik.Bul(g.Celik);

            foreach (var ad in g.Kaplamalar ?? new()) { var k = Kaplamalar.Bul(ad); if (k != null) Katmanlar.Add(k); }
            // taşıyıcı levha altta, bitiş katmanları üstte (listedeki sıra)
            var sirali = Katmanlar.Where(k => k.Tasiyici).Concat(Katmanlar.Where(k => !k.Tasiyici)).ToList(); Katmanlar.Clear(); Katmanlar.AddRange(sirali);
            if (!Katmanlar.Any(k => k.Tasiyici)) throw new InvalidOperationException("Döşeme kaplamasında taşıyıcı levha seçilmedi (plywood, OSB, tahta, çimentolu levha ya da çelik sac katmanlarından en az biri işaretlenmelidir).");
            KaplamaH = (Katmanlar.Sum(k => k.Kalinlik) + Math.Max(0, g.IlaveKaplamaKalinligi)) / 1000;
            KaplamaYuk = Katmanlar.Sum(k => k.Yuk) + Math.Max(0, g.IlaveKaplamaYuku);
            double qEn = Math.Max(g.HareketliYuk, g.SahneHareketliYuk) + Math.Max(0, g.IlaveHareketliYuk);
            if (g.TaliAralik > 0) TaliS = g.TaliAralik / 100;
            else
            {
                TaliOtomatik = true; TaliS = 0.20;
                foreach (double s in new[] { 0.60, 0.50, 0.40, 0.30, 0.25, 0.20 })
                {
                    var r = LevhaHesap.Kontrol(Katmanlar, s, KaplamaYuk + g.IlaveSabitYuk, qEn);
                    if (r.GerilmeOrani <= 1 && r.Sehim <= r.SehimSinir) { TaliS = s; break; }
                }
            }
            double bk = Math.Max(Kolon.H, Kolon.B) / 1000;
            KenarE = Math.Max(0, g.KenarPayi) / 1000 + Math.Max(bk, levhaB / 1000) / 2;

            for (int i = 0; i < a.Bloklar.Count; i++) Bloklar.Add(Izgara(a.Bloklar[i], i));
            // ortak aks adları: x doğrultusunda 1, 2, 3 …; y doğrultusunda A, B, C … (aşağıdan yukarı)
            foreach (double x in Bloklar.SelectMany(b => b.Ist.Select(s => s.X)).OrderBy(x => x))
                if (AksX.Count == 0 || x - AksX[^1].X > 0.005) AksX.Add((x, (AksX.Count + 1).ToString()));
            int hatSayac = 0;
            foreach (var b in Bloklar)
            {
                foreach (var s in b.Ist) s.Ad = AksX.OrderBy(q => Math.Abs(q.X - s.X)).First().Ad;
                for (int j = 0; j < b.Hat.Count; j++) b.Hat[j].Ad = Harf(hatSayac++);   // her boyuna aksa ayrı ad: parçalar arasında harfler sürer (A, B, C … karışmasın)
            }
            foreach (var b in Bloklar) { Kur(b); Yukle(b); }
            PozVer();
        }

        // ------------------------------------------------------------------ akslar
        private Blok Izgara(BlokAltlik ba, int no)
        {
            var b = new Blok { A = ba, Ad = ba.Ad, No = no };
            var g = G; double e = KenarE, bk = Math.Max(Kolon.H, Kolon.B) / 1000, pay = Math.Max(0, g.KenarPayi) / 1000;
            double zMin = ba.Kademeler.Min(k => k.Z);
            for (int i = 0; i < ba.Kademeler.Count; i++)
            {
                var k = ba.Kademeler[i];
                var km = new KademeM { No = i, K = k, ZUst = k.Z - KaplamaH };
                km.Zc = km.ZUst - Ana.H / 2000;
                km.Alan = Math.Abs(Cokgen.Alan(Cokgen.Serit(ba.Plan, k.X0, k.X1)));
                b.Kademeler.Add(km);
            }
            // --- enine akslar (x)
            var ist = new List<Istasyon>();
            for (int i = 0; i + 1 < ba.Kademeler.Count; i++)
            {
                double xr = ba.Kademeler[i].X1; int s = ba.Kademeler[i + 1].Z > ba.Kademeler[i].Z ? 1 : -1;
                ist.Add(new Istasyon { X = xr + s * (pay + bk / 2), Riht = true, DuzlemX = xr, Kad = { i, i + 1 } });
            }
            void IstEkle(double x) { if (x > ba.X0 + 1e-6 && x < ba.X1 - 1e-6 && !ist.Any(q => Math.Abs(q.X - x) < 0.15)) ist.Add(new Istasyon { X = x }); }
            bool egikKenar = false;
            for (int i = 0; i < ba.Plan.Count; i++)
            {
                var p = ba.Plan[i]; var q = ba.Plan[(i + 1) % ba.Plan.Count];
                double dx = q.X - p.X, dy = q.Y - p.Y;
                if (Math.Abs(dx) < 1e-6 && Math.Abs(dy) > 0.05) IstEkle(dy > 0 ? p.X - e : p.X + e);        // saat yönünün tersine çokgen: iç taraf solda
                else if (Math.Abs(dx) > 1e-6 && Math.Abs(dy) > 1e-6) egikKenar = true;
            }
            IstEkle(ba.X0 + e); IstEkle(ba.X1 - e);
            if (egikKenar) Uyarilar.Add($"{ba.Ad}: plan sınırında eğik kenar var. Akslar dik ızgaraya göre yerleştirildi; eğik kenar boyunca kenar kirişi ve kaplama desteği ayrıca çözülmelidir.");
            ist = ist.OrderBy(q => q.X).ToList();
            foreach (var s in ist.Where(q => !q.Riht))
                for (int i = 0; i < ba.Kademeler.Count; i++) if (s.X >= ba.Kademeler[i].X0 - 1e-6 && s.X <= ba.Kademeler[i].X1 + 1e-6) { s.Kad.Add(i); break; }
            // kademe içinde en büyük boyuna aralığı aşan açıklıklar eşit bölünür
            double maxB = Math.Max(0.30, g.MaxBoyunaAralik);
            for (int k = 0; k < ba.Kademeler.Count; k++)
            {
                var ks = ist.Where(q => q.Kad.Contains(k)).OrderBy(q => q.X).ToList();
                for (int i = 0; i + 1 < ks.Count; i++)
                {
                    double l = ks[i + 1].X - ks[i].X; int n = (int)Math.Ceiling(l / maxB - 1e-9);
                    for (int m = 1; m < n; m++) ist.Add(new Istasyon { X = ks[i].X + l * m / n, Kad = { k } });
                }
            }
            b.Ist = ist.OrderBy(q => q.X).ToList();
            for (int i = 0; i < b.Ist.Count; i++)
            {
                var s = b.Ist[i];
                s.Zemin = A.Zemin(ba, Math.Clamp(s.X, ba.X0 + 0.001, ba.X1 - 0.001), zMin);
                foreach (int k in s.Kad) b.Kademeler[k].Ist.Add(i);
                s.ZUst = s.Kad.Count == 0 ? s.Zemin : s.Kad.Max(k => b.Kademeler[k].ZUst);
            }
            b.ZeminEnAlcak = b.Ist.Min(s => s.Zemin); b.ZeminEnYuksek = b.Ist.Max(s => s.Zemin);
            // --- boyuna hatlar (y)
            var hat = new List<double>();
            void HatEkle(double y) { if (y > ba.Y0 + 1e-6 && y < ba.Y1 - 1e-6 && !hat.Any(q => Math.Abs(q - y) < 0.15)) hat.Add(y); }
            for (int i = 0; i < ba.Plan.Count; i++)
            {
                var p = ba.Plan[i]; var q = ba.Plan[(i + 1) % ba.Plan.Count];
                double dx = q.X - p.X, dy = q.Y - p.Y;
                if (Math.Abs(dy) < 1e-6 && Math.Abs(dx) > 0.05) HatEkle(dx > 0 ? p.Y + e : p.Y - e);
            }
            HatEkle(ba.Y0 + e); HatEkle(ba.Y1 - e);
            hat.Sort();
            double maxE = Math.Max(0.50, g.MaxEnineAralik);
            var tum = new List<double>(hat);
            for (int i = 0; i + 1 < hat.Count; i++)
            {
                double l = hat[i + 1] - hat[i]; int n = (int)Math.Ceiling(l / maxE - 1e-9);
                for (int m = 1; m < n; m++) tum.Add(hat[i] + l * m / n);
            }
            b.Hat = tum.OrderBy(y => y).Select(y => new HatY { Y = y }).ToList();
            // --- tali kiriş konumları
            foreach (var km in b.Kademeler)
            {
                var xs = km.Ist.Select(i => b.Ist[i]).OrderBy(s => s.X).ToList();
                for (int i = 0; i < xs.Count; i++)
                {
                    var s = xs[i];
                    double xc = s.X;
                    // kot değişen aksta çift kiriş: üst kademenin ön kirişi kolon başında; alt kademenin arka kirişi de kolon aksında, alt kotta (kolondan kolona).
                    // Rıht, kiriş yüksekliğinden alçaksa (iki kiriş üst üste sığmaz) ya da seçenek kapalıysa alt kiriş kolon yüzünün önüne (rıht düzleminin önüne) alınır.
                    var ustKm = s.Riht ? b.Kademeler[s.Kad.OrderByDescending(k => b.Kademeler[k].ZUst).First()] : km;
                    if (s.Riht && ustKm != km && (!g.RihtKirisiAksta || ustKm.ZUst - km.ZUst < Ana.H / 1000 + 0.01))
                        xc = s.DuzlemX + Math.Sign(s.DuzlemX - s.X) * (Ana.B / 2000);
                    km.Tali.Add((s.X, xc, true));
                    if (i + 1 < xs.Count)
                    {
                        double l = xs[i + 1].X - s.X; int n = Math.Max(1, (int)Math.Ceiling(l / TaliS - 1e-9));
                        for (int m = 1; m < n; m++) km.Tali.Add((s.X + l * m / n, s.X + l * m / n, false));
                    }
                }
            }
            return b;
        }

        // ------------------------------------------------------------------ düğüm ve elemanlar
        private Eleman ElemanEkle(Blok b, Uye u, Dugum i, Dugum j)
        {
            var k = u.K; double l = (j.P - i.P).Boy;
            var el = new Eleman { I = i, J = j, U = u, L = l };
            el.C = new Cubuk3D { L = l, R = Cubuk3D.Eksenler(i.P, j.P), EA = E * k.A * 1e-6, EIy = E * k.Ix * 1e-12, EIz = E * k.Iy * 1e-12, GJ = Gk * k.J * 1e-12 };
            b.Elemanlar.Add(el); u.E.Add(el);
            return el;
        }

        private void Kur(Blok b)
        {
            var ba = b.A; var g = G;
            double bk = Math.Max(Kolon.H, Kolon.B) / 1000;
            bool Var(double x, double y) => Cokgen.IcindePayli(ba.Plan, new P2(x, y), bk / 2 - 0.002);
            // kolonlar
            for (int i = 0; i < b.Ist.Count; i++)
            {
                var s = b.Ist[i];
                var seviyeler = s.Kad.Select(k => b.Kademeler[k].Zc).Distinct().OrderBy(z => z).ToList();
                if (seviyeler.Count == 0) continue;
                for (int j = 0; j < b.Hat.Count; j++)
                {
                    double y = b.Hat[j].Y;
                    if (!Var(s.X, y)) continue;
                    var u = new Uye { Tur = ElemanTuru.Kolon, K = Kolon, B = b, Ist = i, Hat = j };
                    var taban = b.Al(s.X, y, s.Zemin); taban.Mesnet = true; taban.Ad = $"{s.Ad}/{b.Hat[j].Ad}";
                    u.D.Add(taban);
                    foreach (double z in seviyeler)
                    {
                        double zz = Math.Max(z, s.Zemin + 0.02);
                        if (zz - u.D[^1].P.Z < 0.015) continue;
                        u.D.Add(b.Al(s.X, y, zz));
                    }
                    if (u.D.Count < 2) continue;
                    u.L = u.D[^1].P.Z - s.Zemin;
                    u.Boy = Math.Max(0.02, s.ZUst - s.Zemin - LevhaT / 1000);
                    b.Uyeler.Add(u);
                }
            }
            Dugum KolonDugumu(int i, int j, KademeM km)
            {
                var s = b.Ist[i]; double zz = Math.Max(km.Zc, s.Zemin + 0.02);
                return b.Bul(s.X, b.Hat[j].Y, zz);
            }
            // ana kirişler: her hatta, kademenin komşu aksları arasında; tali kiriş konumlarında bölünür
            foreach (var km in b.Kademeler)
            {
                var xs = km.Ist.OrderBy(i => b.Ist[i].X).ToList();
                for (int j = 0; j < b.Hat.Count; j++)
                {
                    double y = b.Hat[j].Y;
                    for (int q = 0; q + 1 < xs.Count; q++)
                    {
                        var d0 = KolonDugumu(xs[q], j, km); var d1 = KolonDugumu(xs[q + 1], j, km);
                        if (d0 == null || d1 == null) continue;
                        double x0 = b.Ist[xs[q]].X, x1 = b.Ist[xs[q + 1]].X, z = d0.P.Z;
                        var u = new Uye { Tur = ElemanTuru.Ana, K = Ana, B = b, Kad = km.No, Ist = xs[q], Hat = j, L = x1 - x0, Boy = Math.Max(0.05, x1 - x0 - bk) };
                        u.D.Add(d0);
                        foreach (var t in km.Tali.Where(t => !t.Aks && t.X > x0 + 1e-6 && t.X < x1 - 1e-6).OrderBy(t => t.X)) u.D.Add(b.Al(t.X, y, z));
                        u.D.Add(d1);
                        b.Uyeler.Add(u);
                    }
                }
            }
            // tali kirişler: her tali konumunda komşu hatlar arasında
            foreach (var km in b.Kademeler)
            {
                double zk = km.Zc;
                foreach (var t in km.Tali)
                {
                    for (int j = 0; j + 1 < b.Hat.Count; j++)
                    {
                        double y0 = b.Hat[j].Y, y1 = b.Hat[j + 1].Y;
                        Dugum Uc(int jj)
                        {
                            if (t.Aks) { int i = km.Ist.First(q => Math.Abs(b.Ist[q].X - t.X) < 1e-6); return KolonDugumu(i, jj, km); }
                            return b.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine && u.Kad == km.No && u.Hat == jj).SelectMany(u => u.D).FirstOrDefault(d => Math.Abs(d.P.X - t.X) < 1e-6);
                        }
                        var d0 = Uc(j); var d1 = Uc(j + 1);
                        if (d0 == null || d1 == null) continue;
                        double l = y1 - y0; int n = l > 1.6 ? 4 : 2;
                        double yuz = t.Aks ? Math.Max(bk, Ana.B / 1000) : Ana.B / 1000;
                        // kolondan kolona giden (aks üzerindeki) enine kiriş ana kiriş kesitindedir; ana kirişler arasına atılanlar tali kiriştir
                        var u = new Uye { Tur = t.Aks ? ElemanTuru.Ana : ElemanTuru.Tali, K = t.Aks ? Ana : Tali, Enine = true, B = b, Kad = km.No, Hat = j, L = l, Boy = Math.Max(0.05, l - yuz), XCizim = t.XCizim, Ist = t.Aks ? km.Ist.First(q => Math.Abs(b.Ist[q].X - t.X) < 1e-6) : -1 };
                        u.D.Add(d0);
                        for (int m = 1; m < n; m++) u.D.Add(b.Al(t.X, y0 + l * m / n, d0.P.Z));
                        u.D.Add(d1);
                        b.Uyeler.Add(u);
                    }
                }
            }
            // çapraz gözleri
            double hMin = Math.Max(0.20, g.CaprazMinYukseklik);
            foreach (var u in b.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine).ToList())
            {
                var s0 = b.Ist[u.Ist]; var km = b.Kademeler[u.Kad];
                int i1 = km.Ist.OrderBy(i => b.Ist[i].X).SkipWhile(i => i != u.Ist).Skip(1).First(); var s1 = b.Ist[i1];
                double y = b.Hat[u.Hat].Y;
                var a0 = b.Bul(s0.X, y, s0.Zemin); var b0 = b.Bul(s1.X, y, s1.Zemin);
                if (a0 == null || b0 == null) continue;
                var p = new Panel { Yon = 'X', B = b, A0 = a0, A1 = u.D[0], B0 = b0, B1 = u.D[^1], Ist = u.Ist, Hat = u.Hat, Kad = u.Kad, L = s1.X - s0.X, Anahtar = $"{b.Ad}|X|{b.Hat[u.Hat].Ad}|{s0.Ad}-{s1.Ad}" };
                p.H = u.D[0].P.Z - Math.Max(s0.Zemin, s1.Zemin); p.Uygun = p.H >= hMin - 1e-9;
                b.Paneller.Add(p);
            }
            for (int i = 0; i < b.Ist.Count; i++)
            {
                var s = b.Ist[i];
                for (int j = 0; j + 1 < b.Hat.Count; j++)
                {
                    var ka = b.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Kolon && u.Ist == i && u.Hat == j); var kb = b.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Kolon && u.Ist == i && u.Hat == j + 1);
                    if (ka == null || kb == null) continue;
                    var p = new Panel { Yon = 'Y', B = b, A0 = ka.D[0], A1 = ka.D[^1], B0 = kb.D[0], B1 = kb.D[^1], Ist = i, Hat = j, L = b.Hat[j + 1].Y - b.Hat[j].Y, Anahtar = $"{b.Ad}|Y|{s.Ad}|{b.Hat[j].Ad}-{b.Hat[j + 1].Ad}" };
                    p.H = ka.D[^1].P.Z - s.Zemin; p.Uygun = p.H >= hMin - 1e-9;
                    b.Paneller.Add(p);
                }
            }
            CaprazYerlestir(b);
            // çaprazlar kolona, taban levhasından ve üst kirişten uç payı kadar içeride bağlanır (uygulanabilir birleşim: levhaya ve kirişe değmez)
            double bcap = Capraz.H / 1000, ucPay = Math.Clamp(g.CaprazUcPayi / 100, 0.03, 0.40);
            foreach (var p in b.Paneller.Where(p => p.Tip != CaprazTipi.Yok))
            {
                if (p.Yon == 'X')
                {
                    p.KA = b.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Kolon && u.D[0] == p.A0); p.KB = b.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Kolon && u.D[0] == p.B0);
                }
                else { p.KA = b.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Kolon && u.Ist == p.Ist && u.Hat == p.Hat); p.KB = b.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Kolon && u.Ist == p.Ist && u.Hat == p.Hat + 1); }
                if (p.KA == null || p.KB == null) { p.Tip = CaprazTipi.Yok; continue; }
                Dugum KolonDugum(Uye kolon, double z)
                {
                    // kolon üzerinde z kotunda düğüm: yakınında (3 cm) düğüm varsa o kullanılır
                    var yakin = kolon.D.OrderBy(d => Math.Abs(d.P.Z - z)).First();
                    if (Math.Abs(yakin.P.Z - z) < 0.03 && yakin != kolon.D[0]) return yakin;
                    var d2 = b.Al(kolon.D[0].P.X, kolon.D[0].P.Y, z);
                    if (!kolon.D.Contains(d2)) { kolon.D.Add(d2); kolon.D.Sort((q, r) => q.P.Z.CompareTo(r.P.Z)); }
                    return d2;
                }
                Uye Cap(bool altA)
                {
                    var kAlt = altA ? p.KA : p.KB; var kUst = altA ? p.KB : p.KA;
                    double zTaban = kAlt.D[0].P.Z + LevhaT / 1000, zKiris = p.A1.P.Z - Ana.H / 2000, lNet = Math.Max(0.05, p.L - bk);
                    double zA = 0, zB = 0;
                    foreach (double pay in new[] { ucPay, 0.03 })
                    {
                        double e = bcap;
                        for (int it = 0; it < 5; it++)
                        {
                            zA = zTaban + pay + e / 2; zB = zKiris - pay - e / 2;
                            e = bcap / Math.Cos(Math.Atan2(Math.Max(zB - zA, 0.0), lNet));
                        }
                        if (zB - zA >= 0.08) break;
                    }
                    if (zB < zA) zB = zA;
                    var alt = KolonDugum(kAlt, zA); var ust = KolonDugum(kUst, zB);
                    var u = new Uye { Tur = ElemanTuru.Capraz, K = Capraz, B = b, Panel = p, Ist = p.Ist, Hat = p.Hat, Kad = p.Kad };
                    u.D.Add(alt); u.D.Add(ust); u.L = (ust.P - alt.P).Boy;
                    // kolon yüzlerindeki eksen uçları
                    var yon = (new P3(kUst.D[0].P.X - kAlt.D[0].P.X, kUst.D[0].P.Y - kAlt.D[0].P.Y, 0)) * (1 / Math.Max(p.L, 1e-9));
                    u.CizA = new P3(kAlt.D[0].P.X + yon.X * bk / 2, kAlt.D[0].P.Y + yon.Y * bk / 2, zA);
                    u.CizB = new P3(kUst.D[0].P.X - yon.X * bk / 2, kUst.D[0].P.Y - yon.Y * bk / 2, zB);
                    u.Boy = Math.Max(0.05, (u.CizB - u.CizA).Boy);
                    b.Uyeler.Add(u);
                    return u;
                }
                Uye c1 = p.Tip is CaprazTipi.X or CaprazTipi.Tek1 ? Cap(true) : null;
                Uye c2 = p.Tip is CaprazTipi.X or CaprazTipi.Tek2 ? Cap(false) : null;
                if (c1 != null && c2 != null)
                {
                    // X çaprazın orta birleşimi: ilk çubuk sürekli, ikincisi kesişimde kesilip sürekli çubuğun yüzlerine kaynaklanır (ortak düğüm)
                    var d1 = c1.CizB - c1.CizA; var d2 = c2.CizB - c2.CizA;
                    // göz düzleminde (boyuna koordinat s, z) iki eksenin kesişimi
                    var yon = new P3(p.B0.P.X - p.A0.P.X, p.B0.P.Y - p.A0.P.Y, 0) * (1 / Math.Max(p.L, 1e-9));
                    double S(P3 q) => (q.X - p.A0.P.X) * yon.X + (q.Y - p.A0.P.Y) * yon.Y;
                    double r1s = S(c1.CizB) - S(c1.CizA), r1z = d1.Z, r2s = S(c2.CizB) - S(c2.CizA), r2z = d2.Z, det = r1s * r2z - r1z * r2s;
                    if (Math.Abs(det) > 1e-9)
                    {
                        double qs = S(c2.CizA) - S(c1.CizA), qz = c2.CizA.Z - c1.CizA.Z;
                        double t1 = (qs * r2z - qz * r2s) / det, t2 = (qs * r1z - qz * r1s) / det;
                        if (t1 > 0.1 && t1 < 0.9 && t2 > 0.1 && t2 < 0.9)
                        {
                            var x = c1.CizA + d1 * t1;
                            var orta = b.Al(x.X, x.Y, x.Z);
                            c1.D.Insert(1, orta); c2.D.Insert(1, orta); c1.Orta = c2.Orta = x;
                            double cosf = Math.Abs(d1.X * d2.X + d1.Y * d2.Y + d1.Z * d2.Z) / (d1.Boy * d2.Boy), sinf = Math.Sqrt(Math.Max(1e-6, 1 - cosf * cosf));
                            c2.Parca = 2; c2.KesimPayi = Capraz.H / 2000 / sinf;
                            c2.Boy = Math.Max(0.05, (d2.Boy - 2 * c2.KesimPayi) / 2);         // iki parçanın ortalama boyu
                        }
                    }
                }
            }
            // kenar üyeleri (çevre yükü): ortası plan sınırına yakın olanlar
            foreach (var u in b.Uyeler.Where(u => u.Tur is ElemanTuru.Ana or ElemanTuru.Tali))
            {
                var m = (u.D[0].P + u.D[^1].P) * 0.5;
                u.Kenar = Cokgen.KenaraUzaklik(ba.Plan, m.Plan) < KenarE + 0.06;
            }
            // numaralama: bant genişliği için x, sonra y, sonra z
            b.Dugumler.Sort((p, q) => { int c = p.P.X.CompareTo(q.P.X); if (c != 0) return c; c = p.P.Y.CompareTo(q.P.Y); return c != 0 ? c : p.P.Z.CompareTo(q.P.Z); });
            for (int i = 0; i < b.Dugumler.Count; i++) b.Dugumler[i].No = i;
            foreach (var u in b.Uyeler) for (int i = 0; i + 1 < u.D.Count; i++) ElemanEkle(b, u, u.D[i], u.D[i + 1]);
            if (!b.Uyeler.Any(u => u.Enine)) Uyarilar.Add($"{b.Ad}: tali kiriş yerleştirilemedi (plan çok dar ya da tek hat); bu parçanın yükleri modele aktarılamadı.");
        }

        /// <summary>Taban levhası kalınlığı (mm; kolon kesim boyu için). Ankraj tasarımından önce varsayılan.</summary>
        public readonly double LevhaT;

        private void CaprazYerlestir(Blok b)
        {
            var g = G; int adim = Math.Max(1, g.CaprazAdimi);
            if (g.CaprazDuzeni == 1) foreach (var p in b.Paneller.Where(p => p.Uygun)) p.Tip = CaprazTipi.X;
            else if (g.CaprazDuzeni == 0)
            {
                // enine: en yüksek uygun akstan başlayarak her 'adim' aksta, ilk ve son gözde
                var aks = b.Paneller.Where(p => p.Yon == 'Y' && p.Uygun).Select(p => p.Ist).Distinct().OrderByDescending(i => b.Ist[i].ZUst - b.Ist[i].Zemin).ThenByDescending(i => b.Ist[i].X).ToList();
                if (aks.Count > 0)
                {
                    var sirali = aks.OrderBy(i => b.Ist[i].X).ToList(); int bas = sirali.IndexOf(aks[0]);
                    var secili = new HashSet<int>();
                    for (int i = bas; i >= 0; i -= adim) secili.Add(sirali[i]);
                    for (int i = bas; i < sirali.Count; i += adim) secili.Add(sirali[i]);
                    foreach (int i in secili)
                    {
                        var ps = b.Paneller.Where(p => p.Yon == 'Y' && p.Ist == i && p.Uygun).OrderBy(p => p.Hat).ToList();
                        ps[0].Tip = CaprazTipi.X; ps[^1].Tip = CaprazTipi.X;
                    }
                }
                // boyuna: ilk ve son hatta, en yüksek uygun gözden başlayarak her 'adim' gözde
                var hatlar = b.Paneller.Where(p => p.Yon == 'X' && p.Uygun).Select(p => p.Hat).Distinct().OrderBy(j => j).ToList();
                foreach (int j in hatlar.Count == 0 ? new List<int>() : new List<int> { hatlar[0], hatlar[^1] }.Distinct().ToList())
                {
                    var ps = b.Paneller.Where(p => p.Yon == 'X' && p.Hat == j && p.Uygun).OrderBy(p => b.Ist[p.Ist].X).ToList();
                    int bas = ps.IndexOf(ps.OrderByDescending(p => p.H).ThenByDescending(p => b.Ist[p.Ist].X).First());
                    for (int i = bas; i >= 0; i -= adim) ps[i].Tip = CaprazTipi.X;
                    for (int i = bas; i < ps.Count; i += adim) ps[i].Tip = CaprazTipi.X;
                }
            }
            foreach (var p in b.Paneller)
                if (g.Caprazlar != null && g.Caprazlar.TryGetValue(p.Anahtar, out var tip)) { p.Tip = tip; p.Elle = true; }
        }

        // ------------------------------------------------------------------ yükler
        private void Yukle(Blok b)
        {
            var g = G; var ba = b.A; int n = b.Dugumler.Count * 6;
            b.FG1 = new double[n]; b.FG2 = new double[n]; b.FQ = new double[n];
            b.Q = (b.Kademeler.Count == 1 && g.SahneHareketliYuk > 0 ? g.SahneHareketliYuk : g.HareketliYuk) + Math.Max(0, g.IlaveHareketliYuk);
            double gAlan = KaplamaYuk + Math.Max(0, g.IlaveSabitYuk);
            foreach (var e in b.Elemanlar)
            {
                double w = e.K.G * 9.81e-3 * e.L / 2;
                b.FG1[e.I.No * 6 + 2] -= w; b.FG1[e.J.No * 6 + 2] -= w; b.WG1 += 2 * w;
            }
            void Nokta(Dugum d, double alan)
            {
                b.FG2[d.No * 6 + 2] -= gAlan * alan; b.FQ[d.No * 6 + 2] -= b.Q * alan; b.WG2 += gAlan * alan; b.WQ += b.Q * alan;
            }
            foreach (var km in b.Kademeler)
            {
                var ts = km.Tali.OrderBy(t => t.X).ToList();
                for (int m = 0; m < ts.Count; m++)
                {
                    double xl = m == 0 ? km.K.X0 : (ts[m - 1].X + ts[m].X) / 2, xr = m == ts.Count - 1 ? km.K.X1 : (ts[m].X + ts[m + 1].X) / 2;
                    double w = Math.Max(0, xr - xl); if (w <= 0) continue;
                    var uyeler = b.Uyeler.Where(u => u.Enine && u.Kad == km.No && Math.Abs(u.D[0].P.X - ts[m].X) < 1e-6).OrderBy(u => u.Hat).ToList();
                    if (uyeler.Count == 0) continue;
                    double xk = Math.Clamp((xl + xr) / 2, ba.X0 + 0.001, ba.X1 - 0.001);
                    var aralik = Cokgen.DuseyKesit(ba.Plan, xk);
                    foreach (var u in uyeler)
                    {
                        u.Serit = w;
                        foreach (var e in u.E) { double al = w * e.L / 2; Nokta(e.I, al); Nokta(e.J, al); }
                        // plan kenarına kadar kalan şerit: hattın dışında tali kiriş yoksa uç düğüme
                        bool altVar = uyeler.Any(o => o.Hat == u.Hat - 1), ustVar = uyeler.Any(o => o.Hat == u.Hat + 1);
                        double ya = u.D[0].P.Y, yb = u.D[^1].P.Y;
                        var ar = aralik.FirstOrDefault(q => q.Y0 <= ya + 1e-6 && q.Y1 >= yb - 1e-6);
                        if (ar.Y1 > ar.Y0)
                        {
                            if (!altVar) Nokta(u.D[0], w * Math.Max(0, ya - ar.Y0));
                            if (!ustVar) Nokta(u.D[^1], w * Math.Max(0, ar.Y1 - yb));
                        }
                    }
                }
            }
            // çevre yükü (yan / alın kapaması, korkuluk): kenar üyelerine boyları oranında
            if (g.CevreYuku > 0)
                foreach (var u in b.Uyeler.Where(u => u.Kenar))
                    foreach (var e in u.E) { double w = g.CevreYuku * e.L / 2; b.FG2[e.I.No * 6 + 2] -= w; b.FG2[e.J.No * 6 + 2] -= w; b.WG2 += 2 * w; }
            double beklenen = b.Q * ba.Alan;
            if (beklenen > 0 && Math.Abs(b.WQ - beklenen) > 0.05 * beklenen)
                Uyarilar.Add($"{b.Ad}: modele aktarılan hareketli yük ({b.WQ:0.0} kN) plan alanına göre beklenenden ({beklenen:0.0} kN) %5'ten fazla farklı; plan biçimini ve aks aralıklarını kontrol edin.");
        }

        // ------------------------------------------------------------------ pozlar
        private void PozVer()
        {
            foreach (var (tur, on) in new[] { (ElemanTuru.Kolon, "S"), (ElemanTuru.Ana, "B"), (ElemanTuru.Tali, "T"), (ElemanTuru.Capraz, "BR") })
            {
                int no = 1;
                foreach (var grp in Bloklar.SelectMany(b => b.Uyeler).Where(u => u.Tur == tur).GroupBy(u => (u.K.Ad, Boy: Math.Round(u.Boy * 1000))).OrderBy(q => q.Key.Boy))
                {
                    string poz = on + no++;
                    foreach (var u in grp) u.Poz = poz;
                }
            }
        }

        public IEnumerable<Uye> TumUyeler => Bloklar.SelectMany(b => b.Uyeler);
        public double ToplamAlan => Bloklar.Sum(b => b.A.Alan);
    }
}
