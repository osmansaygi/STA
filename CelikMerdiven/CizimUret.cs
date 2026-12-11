using System.Globalization;
using CelikCati;

namespace CelikMerdiven
{
    public sealed class MerdivenPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        /// <summary>Metraj: poz, tanım, adet, birim boy (m; levhada 0), toplam ağırlık (kg).</summary>
        public List<(string Poz, string Tanim, int Adet, double Boy, double Kg)> Metraj { get; } = new();
        public double CelikKg => Metraj.Sum(m => m.Kg);
        /// <summary>Boya metrajı: tanım, toplam boy (m; levha ve sacda 0), dış / iç çevre (m²/m), dış yüzey ve dış + iç yüzey (m²).</summary>
        public List<(string Tanim, double Boy, double DisC, double IcC, double Dis, double IcDis)> Boya { get; } = new();
    }

    /// <summary>Merdiven paftası: plan, kiriş / limon görünüşleri, izometrik görünüş, detaylar, notlar ve metraj. Birim cm (1:50 pafta); görünüşler 1:25, detaylar 1:10.</summary>
    public static partial class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private const double S25 = 200, S10 = 500;       // 1 m = 200 birim (1:25), 500 birim (1:10)
        private const double Yh = 10;                    // yazı yüksekliği
        public const double SutunGen = 575, PaftaYukseklik = 4500;

        public static readonly Katman KBasamak = new("MERDIVEN (BEYKENT)", 5, 40, 70, 200, 30);          // BeykentStilAyar: ACI 5, 0,30
        public static readonly Katman KBasamakNo = new("MERDIVEN YAZI (BEYKENT)", 2, 170, 140, 0, 20);   // BeykentStilAyar: ACI 2, 0,20
        public static readonly Katman KKiris = Katmanlar.Mertek;          // KIRIS (BEYKENT)
        public static readonly Katman KKolon = Katmanlar.Kolon;           // KOLON (BEYKENT)
        public static readonly Katman KKirisAd = Katmanlar.MertekIsmi;    // KIRIS ISMI (BEYKENT)
        public static readonly Katman KKolonAd = Katmanlar.KolonIsmi;     // KOLON ISMI (BEYKENT)
        public static readonly Katman KEksen = Katmanlar.Aks;             // AKS CIZGISI (BEYKENT)

        private static string Mm(double m) => Math.Round(m * 1000).ToString("0", Inv);
        private static string KotYazi(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Inv);
        private static string N(double x, int d = 2) => x.ToString("0." + new string('#', d), Tr);

        /// <summary>Ölçü: a–b arası, ölçü çizgisi a→b yönünün solunda ofs (m) uzakta; yazı her zaman açık metin (mm).</summary>
        private static void Olc(Cizim c, double x1, double y1, double x2, double y2, double ofs, string metin = null)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (l < 1e-6) return;
            double nx = -(y2 - y1) / l, ny = (x2 - x1) / l;
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x1, y1, x2, y2, x1 + nx * ofs, y1 + ny * ofs, null, metin ?? Mm(l), Yh);
        }

        /// <summary>BEYKENT standart kot sembolü (YATAY_KOT.dwg, çelik çatı / Plan ID ile aynı): R 6,52 daire, sağ üst + sol alt çeyrek dolu, yatay ve düşey çizgi, yazı 10.</summary>
        private static void KotIsareti(Cizim c, double x, double y, double kot, bool sag = true)
        {
            double k = 100 / c.S, R = 0.0652 * k, e = 0.087 * k, s = sag ? 1 : -1;
            string m = KotYazi(kot);
            double uz = Math.Max(0.40, 0.078 + m.Length * 0.052 + 0.05) * k;
            c.Daire(Katmanlar.KotCizgi, x, y, R);
            (double, double)[] Ceyrek(double a0) => new[] { (x, y) }.Concat(Enumerable.Range(0, 7).Select(i => { double t = a0 + Math.PI / 2 * i / 6; return (x + R * Math.Cos(t), y + R * Math.Sin(t)); })).ToArray();
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(0));
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(Math.PI));
            c.Cizgi(Katmanlar.KotCizgi, x - s * e, y, x + s * (uz - e), y);
            c.Cizgi(Katmanlar.KotCizgi, x, y - e, x, y + e);
            c.Yazi(Katmanlar.Kot, x + s * 0.078 * k, y + 0.01 * k, 10, m, 0, sag ? 0 : 2);
        }

        public static MerdivenPafta Uret(MerdivenHesap h)
        {
            var p = new MerdivenPafta();
            MetrajHazirla(h, p);
            BoyaHazirla(h, p);
            KatCarp(h, p);
            var gorL = new List<Cizim>(); var detL = new List<Cizim>();
            var plan = Plan(h);
            var z = h.Zemin; int nk = Math.Max(1, h.G.KatSayisi);
            var gor = Gorunusler(h, gorL, z != null ? "TİP KAT – " : null);
            if (z != null)
            {
                // zemin katta değişen kirişler (ilk rıhtta kesilen / kaldırılan / farklı mesnetli) ayrıca çizilir
                bool Farkli(Hat hz)
                {
                    var ht = h.M.Hatlar.FirstOrDefault(x => x.Ad == hz.Ad);
                    if (ht == null || Math.Abs(ht.L - hz.L) > 0.01) return true;
                    string M(Hat x) => string.Join(",", x.Ana.Select(a => a.D.Mesnet ?? "-"));
                    return M(ht) != M(hz);
                }
                Gorunusler(z, gorL, (z.IlkBaslangic == Baslangic.DosemeUstu ? "ZEMİN KAT (DÖŞEME ÜSTÜ)" : "ZEMİN KAT (TEMEL ÜSTÜ)") + " – ", Farkli);
            }
            var izo = Izometri(h);
            Cizim genel = null, genelG = null;
            if (nk > 1)
            {
                var katlar = new List<(MerdivenHesap H, double Dz)>();
                for (int i = 0; i < nk; i++) katlar.Add((i == 0 && z != null ? z : h, i * h.G.KatYuksekligi));
                genel = Izometri(h, katlar);
                genelG = Izometri(h, katlar, true);
            }
            var det = Detaylar(h, detL);
            if (z != null) BaslangicDetayi(z, (c, b, o) => DetayEkle(detL, c, b, o), "ZEMİN KAT – ");
            var tab = Tablolar(h, p);
            p.Gorunusler["plan"] = plan; p.Gorunusler["gorunus"] = gor; p.Gorunusler["izometri"] = izo; p.Gorunusler["detay"] = det; p.Gorunusler["tablo"] = tab;

            const double ara = 110, kenar = 50, antetH = 300;
            var g = h.G;
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, g.Blok, "CELIK MERDIVEN"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "ÇELİK MERDİVEN PLANI VE DETAYLARI",
                ["1:50"] = "1:25 - 1:10",
                ["S235"] = h.M.Celik.Ad,
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            // pafta: gruplar sırayla (plan + izometri, kiriş görünüşleri, detaylar, tablolar) sütunlara dizilir;
            // pafta yüksekliği içeriğe göre seçilir (boş alan kalmasın), en az antet sütununun yüksekliği kadar
            var gorunus = new List<Cizim> { plan, izo }; if (genel != null) { gorunus.Add(genel); p.Gorunusler["genel"] = genel; } if (genelG != null) { gorunus.Add(genelG); p.Gorunusler["genelgorunus"] = genelG; } gorunus.AddRange(gorL); gorunus.AddRange(detL); gorunus.Add(tab);
            // pafta (SheetViewOut) yüksekliği her zaman 4500 cm (Plan ID / kalıp paftalarıyla aynı); tek görünüş ya da antet sütunu
            // sığmazsa 500 cm adımlarla büyür. Her görünüş kendi çerçevesinde (iç antet) durur; çerçeveler sütunlarda satırlara dizilir
            // (küçük detaylar yan yana), satırın son çerçevesi sütun enine, sütunun son satırı pafta boyuna uzatılır — boşluksuz ızgara.
            const double ic = 30;                                   // çerçeve iç payı
            const double bosluk = 25;                               // çerçeveler arası (cm)
            double YukC(Cizim c) { var b = c.Sinir(); return b.Y1 - b.Y0 + 2 * ic; }
            double GenC(Cizim c) { var b = c.Sinir(); return b.X1 - b.X0 + 2 * ic; }
            double svH = PaftaYukseklik - 2 * kenar;
            while (gorunus.Max(YukC) > svH - 2 * kenar + 1e-6 || tabloYuk + 50 + antetH > svH - 50) svH += 500;
            double icH = svH - 2 * kenar;
            // sütunlar → satırlar → hücreler
            var sutunlar = new List<(double W, List<(double H, List<Cizim> L)> Satir)>();
            foreach (var c in gorunus)
            {
                double w = GenC(c), hh = YukC(c);
                var s = sutunlar.Count > 0 ? sutunlar[^1] : default;
                bool yeniSutun = sutunlar.Count == 0;
                if (!yeniSutun)
                {
                    var son = s.Satir[^1];
                    double satirW = son.L.Sum(GenC) + bosluk * son.L.Count;
                    if (satirW + w <= s.W + 1e-6 && hh <= son.H * 1.6 + 1e-6 && son.H <= hh * 1.6 + 1e-6)   // aynı satıra (benzer yükseklikte ve sığıyorsa)
                    {
                        son.L.Add(c); s.Satir[^1] = (Math.Max(son.H, hh), son.L); continue;
                    }
                    double topH = s.Satir.Sum(r => r.H) + bosluk * s.Satir.Count;
                    if (w > s.W + 1e-6 && s.Satir.Count > 0 && topH + hh <= icH) { /* geniş görünüş: sütunu genişlet */ s.W = w; sutunlar[^1] = s; }
                    if (w <= s.W + 1e-6 && topH + hh <= icH + 1e-6) { s.Satir.Add((hh, new List<Cizim> { c })); continue; }
                    yeniSutun = true;
                }
                sutunlar.Add((w, new List<(double, List<Cizim>)> { (hh, new List<Cizim> { c }) }));
            }
            double x = 0;
            foreach (var (W, satirlar) in sutunlar)
            {
                double y = 0;
                // sütundaki artan boy satırlara, satırdaki artan en çerçevelere eşit paylaştırılır (boşluk tek çerçevede toplanmaz)
                double artH = Math.Max(0, icH - satirlar.Sum(q => q.H) - bosluk * (satirlar.Count - 1)) / satirlar.Count;
                for (int r = 0; r < satirlar.Count; r++)
                {
                    var (H, L) = satirlar[r];
                    H += artH;
                    double xx = x, artW = Math.Max(0, W - L.Sum(GenC) - bosluk * (L.Count - 1)) / L.Count;
                    for (int i = 0; i < L.Count; i++)
                    {
                        var c = L[i]; var b = c.Sinir();
                        double cw = i == L.Count - 1 ? x + W - xx : GenC(c) + artW;   // son çerçeve sütun kenarına tam oturur
                        p.Tum.Ekle(c, xx + (cw - (b.X1 - b.X0)) / 2 - b.X0, y - H + ic - b.Y0);   // çizim çerçevenin altına yakın
                        p.Tum.Dikdortgen(Katmanlar.IcAntet, xx, y - H, xx + cw, y);
                        xx += cw + bosluk;
                    }
                    y -= H + bosluk;
                }
                x += W + bosluk;
            }
            var cb = p.Tum.Sinir();
            double ax0 = cb.X0 - kenar, ax1 = cb.X1 + kenar, ay1 = cb.Y1 + kenar, ay0 = ay1 - svH;
            double sx0 = ax1 + 25, sx1 = sx0 + SutunGen;
            p.Tum.Ekle(antet, sx0, ay0);
            p.Tum.Ogeler.Add(new OSablon(Katmanlar.PaftaAlan, sx0, ay0, sablonDegis));
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 365.6, ay0 + 75, 10, DateTime.Today.ToString("dd.MM.yyyy"), 0, 1, true);
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 431.2, ay0 + 17.5, 10, "1 / 1", 0, 1, true);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, sx0, ay0, sx1, ay0 + antetH);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, ax0, ay0, ax1, ay1);
            p.Tum.Dikdortgen(Katmanlar.PaftaIc, ax0 - 25, ay0 - 25, sx1 + 25, ay1 + 25);
            p.Tum.Dikdortgen(Katmanlar.Pafta, ax0 - 50, ay0 - 50, sx1 + 50, ay1 + 50);
            return p;
        }

        // ------------------------------------------------------------------ metraj
        private static void MetrajHazirla(MerdivenHesap h, MerdivenPafta p)
        {
            var m = h.M; var g = h.G;
            int Celik(Kol k) => k.IlkRiht == 0 ? Math.Max(0, k.BasamakSayisi - Math.Max(0, g.BetonRihtSayisi)) : k.BasamakSayisi;
            foreach (var hat in m.Hatlar)
                foreach (var grup in hat.Elemanlar.GroupBy(e => e.K.Ad))
                {
                    double boy = grup.Sum(e => e.L);
                    p.Metraj.Add((hat.Ad, grup.Key, 1, boy, boy * grup.First().K.G));
                }
            foreach (var grup in m.Kolonlar.GroupBy(k => (Boy: Math.Round(k.Boy, 3), k.K.Ad)))
                p.Metraj.Add((string.Join(", ", grup.Select(k => k.Ad)), grup.Key.Ad, grup.Count(), grup.Key.Boy, grup.Count() * grup.Key.Boy * grup.First().K.G));
            int lNo = 1;
            foreach (var gr in h.MesnetGruplari)
            {
                string adi = gr.Tur switch { "Kolon ayağı" => "Taban levhası", "Betonarme" => "Alın levhası", _ => "Limonluk kirişi ayağı levhası" };
                int adet = gr.Dugumler.Count; var z = gr.A;
                p.Metraj.Add(($"L{lNo++}", $"{adi} {z.B:0}x{z.L:0}x{z.T:0} ({string.Join(", ", gr.Dugumler.Select(d => d.Ad))})", adet, 0, adet * z.B * z.L * z.T * 7850e-9));
            }
            if (m.Kolonlar.Count > 0)
            {
                foreach (var gb in m.Kolonlar.Where(k => k.Bas == null).GroupBy(k => (H: k.K.H, T: h.Duzen(k.Alt).T)))
                {
                    double b = gb.Key.H + 40, tb = gb.Key.T; int nb = gb.Count();
                    p.Metraj.Add(($"L{lNo++}", $"Başlık levhası {b:0}x{b:0}x{tb:0}", nb, 0, nb * b * b * tb * 7850e-9));
                }
            }
            if (g.BasamakTipi == BasamakTipi.BukmeSac)
            {
                foreach (var kol in m.Kollar.Where(k => k.BasamakSayisi > 0))
                {
                    double acik = kol.BasamakGen * 1000 + g.BasamakBukumSayisi * (g.BasamakBukum - g.BasamakSacT);
                    p.Metraj.Add(($"B{kol.No}", $"Basamak sacı {acik:0}x{g.BasamakSacT:0} (açınım)", Celik(kol), kol.Genislik, Celik(kol) * kol.Genislik * acik / 1000 * g.BasamakSacT * 7.85));
                }
                if (g.BasamakYeri == BasamakYeri.LimonUstunde)
                {
                    // basamak ayakları: her basamakta limon başına 2 adet; ortalama boy = ayak payı + rıht / 2
                    int adet = m.Kollar.Where(k => k.BasamakSayisi > 0).Sum(k => Celik(k) * (g.BasamakAyagiTek ? 1 : 2) * Math.Max(1, m.Hatlar.Count(x => x.Kollar.Any(f => f.K == k))));
                    double boyA = MerdivenModel.AyakPayi + m.RihtH / 2, gA = Kesit.Bul(g.BasamakAyagiProfil)?.G ?? 6.0;
                    p.Metraj.Add(("BA", $"Basamak ayağı {g.BasamakAyagiProfil}", adet, boyA, adet * boyA * gA));
                }
                if (g.BasamakYeri == BasamakYeri.LimonArasinda && !g.KosebentsizBaglanti)
                {
                    // köşebent: her basamakta iki uç; kol × kol × t, birim ağırlık ≈ (2·kol − t)·t·7,85e-3 kg/m
                    var kp = (g.BasamakKosebent ?? "L50x50x5").ToUpperInvariant().TrimStart('L').Split('X', '*').Select(x => double.TryParse(x, System.Globalization.NumberStyles.Float, Inv, out var v) ? v : 5).ToArray();
                    double kol = kp[0], kt = kp.Length > 2 ? kp[2] : kp.Length > 1 ? kp[1] : 5, gk = (2 * kol - kt) * kt * 7.85e-3;
                    foreach (var kol2 in m.Kollar.Where(k => k.BasamakSayisi > 0))
                    {
                        double lk = Math.Max(kol2.BasamakGen - 0.04, 0.06);
                        p.Metraj.Add(($"KB{kol2.No}", $"Basamak köşebendi {g.BasamakKosebent}", Celik(kol2) * 2, lk, Celik(kol2) * 2 * lk * gk));
                    }
                }
                var dpM = string.IsNullOrWhiteSpace(g.BasamakDestekProfil) ? null : Profiller.Bul(g.BasamakDestekProfil);
                if (dpM != null)
                    foreach (var kol in m.Kollar.Where(k => k.BasamakSayisi > 0))
                        p.Metraj.Add(($"BD{kol.No}", $"Basamak altı destek {dpM.Ad}", Celik(kol) * (g.BasamakDestekCift ? 2 : 1), kol.Genislik, Celik(kol) * (g.BasamakDestekCift ? 2 : 1) * kol.Genislik * dpM.G));
                if (m.TekOmurga)
                {
                    // tek omurga: kısa yükseltmeler, kama guseler (yükseltme / omurga yan yüzünde, profilden kesilmiş), kapak sacları; sahanlıkta guseler omurga yanında
                    var L = m.Limon; var (gh, gl, ym) = h.Guse;
                    double yb = m.LimonUstFark - m.OrtBasamak / 2 * m.RihtH / m.OrtBasamak;          // yükseltmenin basamak ortasındaki boyu (m)
                    int nBas = m.Kollar.Where(k => k.BasamakSayisi > 0).Sum(Celik);
                    p.Metraj.Add(("YK", $"Yükseltme {L.Ad}", nBas, yb, nBas * yb * L.G));
                    var boylar = Enumerable.Repeat(gl, 2 * nBas).Concat(SahanlikKonsollari(h).SelectMany(q => new[] { q.L1, q.L2 }).Where(l => l > L.B / 2000 + 0.15).Select(l => h.GuseBoyu(l))).ToList();
                    foreach (var grp in boylar.GroupBy(l => Math.Round(l / 10) * 10))
                    {
                        double uc = h.GuseUc, l = grp.Key, gKg = L.G * l / 1000 * ((gh + uc) / 2 / L.H), kl = Math.Sqrt(l * l + (gh - uc) * (gh - uc)), kap = kl * L.B * Math.Max(g.GuseKapakT, 1) * 7850e-9;
                        p.Metraj.Add(("KG", $"Kama guse {L.Ad} (h = {gh:0}, uç {uc:0}, l = {l:0}) + kapak sacı {kl:0}x{L.B:0}x{g.GuseKapakT:0}", grp.Count(), l / 1000, grp.Count() * (gKg + kap)));
                    }
                }
                double sah = m.Bolgeler.Where(b => b.Sahanlik).Sum(b => b.Alan);
                if (sah > 0) p.Metraj.Add(("SH", $"Sahanlık sacı t={g.BasamakSacT:0} ({N(sah)} m²)", m.Bolgeler.Count(b => b.Sahanlik), 0, sah * g.BasamakSacT * 7.85));
            }
        }

        /// <summary>Kat sayısı (tip merdiven): metraj adet ve ağırlıkları, boya boy ve alanları kat sayısıyla çarpılır.</summary>
        private static void KatCarp(MerdivenHesap h, MerdivenPafta p)
        {
            int n = Math.Max(1, h.G.KatSayisi); if (n == 1) return;
            var z = h.Zemin; int nt = z != null ? n - 1 : n;                       // zemin kat ayrı hesaplandıysa tip kat n − 1 kez
            for (int i = 0; i < p.Metraj.Count; i++) { var q = p.Metraj[i]; p.Metraj[i] = (q.Poz, q.Tanim, q.Adet * nt, q.Boy, q.Kg * nt); }
            for (int i = 0; i < p.Boya.Count; i++) { var q = p.Boya[i]; p.Boya[i] = (q.Tanim, q.Boy * nt, q.DisC, q.IcC, q.Dis * nt, q.IcDis * nt); }
            if (z == null) return;
            var pz = new MerdivenPafta(); MetrajHazirla(z, pz); BoyaHazirla(z, pz);
            foreach (var q in pz.Metraj)
            {
                int i = p.Metraj.FindIndex(x => x.Poz == q.Poz && x.Tanim == q.Tanim && Math.Abs(x.Boy - q.Boy) < 0.005);
                if (i >= 0) { var x = p.Metraj[i]; p.Metraj[i] = (x.Poz, x.Tanim, x.Adet + q.Adet, x.Boy, x.Kg + q.Kg); }
                else p.Metraj.Add((q.Poz + "z", q.Tanim + " (zemin kat)", q.Adet, q.Boy, q.Kg));
            }
            foreach (var q in pz.Boya)
            {
                int i = p.Boya.FindIndex(x => x.Tanim == q.Tanim);
                if (i >= 0) { var x = p.Boya[i]; p.Boya[i] = (x.Tanim, x.Boy + q.Boy, x.DisC, x.IcC, x.Dis + q.Dis, x.IcDis + q.IcDis); }
                else p.Boya.Add((q.Tanim + " (zemin kat)", q.Boy, q.DisC, q.IcC, q.Dis, q.IcDis));
            }
        }

        // ------------------------------------------------------------------ boya metrajı
        /// <summary>Boya yüzeyleri: kutu profilde dış ve iç yüzey (köşe yarıçaplı çevre × boy), U profil ve levhalarda yalnız dış (açık) yüzey; sac ve levhalarda iki yüz.</summary>
        private static void BoyaHazirla(MerdivenHesap h, MerdivenPafta p)
        {
            var m = h.M; var g = h.G;
            void Profil(string tanim, double boy, Kesit k)
            {
                if (k == null || boy <= 0) return;
                double dc = k.Cevre, ic = k.Tur == KesitTuru.Kutu ? k.Kutu.IcCevre : 0;
                p.Boya.Add((tanim, boy, dc, ic, boy * dc, boy * (dc + ic)));
            }
            void Yuzey(string tanim, double alan) { if (alan > 0) p.Boya.Add((tanim, 0, 0, 0, alan, alan)); }
            foreach (var grp in m.Hatlar.SelectMany(x => x.Elemanlar).GroupBy(e => e.K.Ad)) Profil($"Kiriş / limonluk kirişi {grp.Key}", grp.Sum(e => e.L), grp.First().K);
            foreach (var grp in m.Kolonlar.GroupBy(k => k.K.Ad)) Profil($"Kolon {grp.Key}", grp.Sum(k => k.Boy), grp.First().K);
            double lev = 0;
            foreach (var gr in h.MesnetGruplari) { var z = gr.A; lev += gr.Dugumler.Count * (2 * z.B * z.L + 2 * (z.B + z.L) * z.T) / 1e6; }
            foreach (var gb in m.Kolonlar.Where(k => k.Bas == null).GroupBy(k => (H: k.K.H, T: h.Duzen(k.Alt).T))) { double b = gb.Key.H + 40; lev += gb.Count() * (2 * b * b + 4 * b * gb.Key.T) / 1e6; }
            Yuzey("Levhalar (iki yüz + kenar)", lev);
            if (g.BasamakTipi != BasamakTipi.BukmeSac) return;
            double sac = 0;
            foreach (var kol in m.Kollar.Where(k => k.BasamakSayisi > 0))
            {
                var r = p.Metraj.FirstOrDefault(q => q.Poz == $"B{kol.No}"); if (r.Poz == null) continue;
                double acik = kol.BasamakGen * 1000 + g.BasamakBukumSayisi * (g.BasamakBukum - g.BasamakSacT);
                sac += r.Adet * kol.Genislik * acik / 1000 * 2;
            }
            sac += m.Bolgeler.Where(b => b.Sahanlik).Sum(b => b.Alan) * 2;
            Yuzey("Basamak ve sahanlık sacı (iki yüz)", sac);
            var ba = p.Metraj.FirstOrDefault(q => q.Poz == "BA");
            if (ba.Poz != null)
            {
                var k = Kesit.Bul(g.BasamakAyagiProfil); double L = ba.Adet * ba.Boy;
                if (k != null) Profil($"Basamak ayağı {g.BasamakAyagiProfil}", L, k); else Yuzey($"Basamak ayağı {g.BasamakAyagiProfil} (yaklaşık)", L * 0.35);
            }
            double kbL = p.Metraj.Where(q => q.Poz.StartsWith("KB")).Sum(q => q.Adet * q.Boy);
            Yuzey($"Basamak köşebendi {g.BasamakKosebent} (iki yüz)", kbL * 4 * KosebentKol(g) / 1000);
            var dp = string.IsNullOrWhiteSpace(g.BasamakDestekProfil) ? null : Profiller.Bul(g.BasamakDestekProfil);
            double bdL = p.Metraj.Where(q => q.Poz.StartsWith("BD")).Sum(q => q.Adet * q.Boy);
            if (m.TekOmurga)
            {
                double tl = p.Metraj.Where(q => q.Poz is "YK").Sum(q => q.Adet * q.Boy);
                Profil($"Yükseltme {m.Limon.Ad}", tl, m.Limon);
                var kg2 = p.Metraj.FirstOrDefault(q => q.Poz == "KG"); if (kg2.Poz != null) Yuzey("Kama guse ve kapak sacı (yaklaşık)", p.Metraj.Where(q => q.Poz == "KG").Sum(q => q.Adet * q.Boy) * m.Limon.Cevre * 0.75);
                return;
            }
            if (dp != null && bdL > 0) p.Boya.Add(($"Basamak altı destek {dp.Ad}", bdL, dp.DisCevre, dp.IcCevre, bdL * dp.DisCevre, bdL * (dp.DisCevre + dp.IcCevre)));
        }

        // ------------------------------------------------------------------ plan
        /// <summary>Döşeme mesnedi (limonluk kirişi ayağı) taban levhasının plan konumu: merkez, limonluk kirişi doğrultusu (L boyu) ve enine (B eni) birim vektörler, yarı boylar (m).</summary>
        internal static (P2 O, P2 U, P2 V, double YU, double YV) AyakLevha(MerdivenHesap h, Dugum d)
        {
            var z = h.Duzen(d); var hat = h.HatOf(d);
            var u = hat?.Eksen.Yon ?? d.IcYon; var v = u.Dik;
            var o = hat != null && hat.AyakDugum == d && !double.IsNaN(hat.AyakU) ? hat.Eksen.A + hat.Eksen.Yon * hat.AyakU : d.P.Plan + d.IcYon * 0.06;
            return (o, u, v, z.L / 2000, z.B / 2000);
        }

        private static Cizim Plan(MerdivenHesap h)
        {
            var m = h.M; var g = h.G;
            var c = new Cizim { S = S25 };
            // altlık (betonarme ve diğer çizgiler)
            foreach (var o in m.A.Arka)
            {
                bool beton = o.Katman.StartsWith("KOLON") || o.Katman.StartsWith("KIRIS") || o.Katman.StartsWith("PERDE");
                var k = beton ? Katmanlar.Beton : Katmanlar.Mimari;
                if (o.Yazi != null) { if (o.Yazi.Length < 40) c.Yazi(Katmanlar.Mimari, o.Noktalar[0].X, o.Noktalar[0].Y, Math.Clamp(o.YaziH * S25, 7, 12), o.Yazi); continue; }
                if (o.Noktalar.Length >= 2) c.Coklu(k, o.Kapali, o.Noktalar.Select(q => (q.X, q.Y)).ToArray());
            }
            // basamak çizgileri ve kontur
            foreach (var s in m.A.Merdiven) c.Cizgi(KBasamak, s.A.X, s.A.Y, s.B.X, s.B.Y);
            // rıht numaraları: her rıhtın hemen ilerisinde, çıkış yolu üzerinde
            for (int i = 0; i < m.Rihtlar.Count; i++)
            {
                double s1 = i + 1 < m.Rihtlar.Count ? Math.Min(m.Rihtlar[i + 1].S, m.Rihtlar[i].S + 0.28) : m.Rihtlar[i].S + 0.20;
                var yon = m.YolYon(m.Rihtlar[i].S + 0.01);
                var q = m.YolNokta(m.Rihtlar[i].S) + yon * ((s1 - m.Rihtlar[i].S) / 2) + yon.Dik * 0.16;
                c.Yazi(Katmanlar.Yazi, q.X, q.Y, 7, (i + 1 + Math.Max(0, g.BetonRihtSayisi)).ToString(), 0, 1, true);   // altlıkta çizilmeyen betonarme rıhtlardan sonra
            }
            // çıkış yolu
            var yol = m.A.YolNoktalari;
            c.Coklu(KBasamakNo, false, yol.Select(q => (q.X, q.Y)).ToArray());
            c.Daire(KBasamakNo, yol[0].X, yol[0].Y, 0.04);
            { var d = (yol[^1] - yol[^2]).Birim; var u = yol[^1] + d * 0.10; var n1 = yol[^1] + d.Dik * 0.05; var n2 = yol[^1] - d.Dik * 0.05; c.Dolu(KBasamakNo, (u.X, u.Y), (n1.X, n1.Y), (n2.X, n2.Y)); }
            // kirişler
            foreach (var hat in m.Hatlar)
            {
                double w = hat.B;
                var d = hat.Eksen.Yon; var n = d.Dik * (w / 2);
                // tali kiriş ana kirişin yüzünde biter; ana kiriş uçta diğerini örter
                var (kyB, kyS) = KolonYuzleri(h, hat);
                foreach (var (u00, u11) in hat.Parcalar)
                {
                    double u0 = kyB is double q0 && u00 < q0 ? q0 : u00, u1 = kyS is double q1 && u11 > q1 ? q1 : u11;
                    if (u1 - u0 < 0.003) continue;
                    var a = hat.Eksen.A + d * u0; var b = hat.Eksen.A + d * u1;
                    c.Coklu(KKiris, true, (a.X + n.X, a.Y + n.Y), (b.X + n.X, b.Y + n.Y), (b.X - n.X, b.Y - n.Y), (a.X - n.X, a.Y - n.Y));
                    c.Cizgi(KEksen, a.X, a.Y, b.X, b.Y);
                }
                // ad: en uzun ana parçanın ortasında, kirişin yanında
                var enUzun = Enumerable.Range(0, hat.Ana.Count - 1).OrderByDescending(i => hat.Ana[i + 1].T - hat.Ana[i].T).First();
                var o = hat.Eksen.Nokta((hat.Ana[enUzun].T + hat.Ana[enUzun + 1].T) / 2);
                double aci = Math.Atan2(d.Y, d.X) * 180 / Math.PI; if (aci > 90.01 || aci <= -89.99) aci += 180;
                var yan = (aci is > 45 and < 135 ? new P2(-1, 0) : new P2(0, 1)) * (w / 2 + 0.035);
                c.Yazi(KKirisAd, o.X + yan.X, o.Y + yan.Y, Yh, $"{hat.Ad} ({hat.Elemanlar[0].K.Ad})", aci, 1);
            }
            // kolonlar
            foreach (var k in m.Kolonlar)
            {
                double b = k.K.B / 2000, hh = k.K.H / 2000;
                var (ko, kt, kv) = KolonMerkez(k);
                if (k.Bant != null)
                {
                    // kiriş üstü levha (kiriş enine L, boyunca B) ve kolon
                    var dz = h.Duzen(k.Alt); double lb = dz.B / 2000, ll = dz.L / 2000;
                    P2 Q(double s, double t) => ko + kt * s + kv * t;
                    var l4 = new[] { Q(-lb, -ll), Q(lb, -ll), Q(lb, ll), Q(-lb, ll) };
                    c.Coklu(Katmanlar.Levha, true, l4.Select(q => (q.X, q.Y)).ToArray());
                    var k4 = new[] { Q(-b, -b), Q(b, -b), Q(b, b), Q(-b, b) };
                    c.Coklu(KKolon, true, k4.Select(q => (q.X, q.Y)).ToArray());
                    c.Cizgi(KKolon, k4[0].X, k4[0].Y, k4[2].X, k4[2].Y); c.Cizgi(KKolon, k4[1].X, k4[1].Y, k4[3].X, k4[3].Y);
                    c.Yazi(KKolonAd, ko.X + Math.Max(lb, ll) + 0.03, ko.Y + b + 0.03, Yh, k.Ad + (Math.Abs(k.Kayma) > 0.0005 ? $" (eksen {Mm(Math.Abs(k.Kayma))} mm kiriş içine kaydırıldı)" : ""));
                    continue;
                }
                c.Dikdortgen(KKolon, k.P.X - hh, k.P.Y - b, k.P.X + hh, k.P.Y + b);
                c.Cizgi(KKolon, k.P.X - hh, k.P.Y - b, k.P.X + hh, k.P.Y + b); c.Cizgi(KKolon, k.P.X - hh, k.P.Y + b, k.P.X + hh, k.P.Y - b);
                c.Yazi(KKolonAd, k.P.X + hh + 0.03, k.P.Y + b + 0.03, Yh, k.Ad);
            }
            if (m.TekOmurga)
            {
                // basamak ve sahanlık konsolları (sacın altında: kesik çizgi): omurga üstündeki yükseltme ve iki yan yüzünden çıkan konsol profilleri
                double db = m.Limon.B / 2000, dhp = m.Limon.H / 2000;
                void Dortgen(P2 a, P2 bb, double yari, P2 e)
                {
                    var w = e * yari;
                    c.Kesikli(Katmanlar.Gizli, a.X + w.X, a.Y + w.Y, bb.X + w.X, bb.Y + w.Y); c.Kesikli(Katmanlar.Gizli, a.X - w.X, a.Y - w.Y, bb.X - w.X, bb.Y - w.Y);
                    c.Kesikli(Katmanlar.Gizli, a.X + w.X, a.Y + w.Y, a.X - w.X, a.Y - w.Y); c.Kesikli(Katmanlar.Gizli, bb.X + w.X, bb.Y + w.Y, bb.X - w.X, bb.Y - w.Y);
                }
                void Destek(P2 p, P2 n, double l1, double l2, bool yuk = true)
                {
                    if (yuk) Dortgen(p - n * db, p + n * db, dhp, n.Dik);                         // yükseltme (B basamak boyunca, H kol boyunca)
                    double g1 = h.GuseBoyu(l1) / 1000, g2 = h.GuseBoyu(l2) / 1000;                 // kama guse üst kenarı (uca 100 mm kalana kadar)
                    if (l1 > db + 0.15) Dortgen(p + n * db, p + n * (db + g1), db, n.Dik);
                    if (l2 > db + 0.15) Dortgen(p - n * db, p - n * (db + g2), db, n.Dik);
                }
                foreach (var bo in m.Bolgeler.Where(q => !q.Sahanlik && !q.Beton))
                    foreach (var hat in m.Hatlar.Where(x => x.Egimli))
                    {
                        // basamak ortası: iki rıht çizgisinin orta çizgisi ile omurganın kesişimi
                        var a1 = (bo.Kose[0] + bo.Kose[3]) * 0.5; var a2 = (bo.Kose[1] + bo.Kose[2]) * 0.5; var orta = new Seg(a1, a2);
                        var k = orta.Kesisim(hat.Eksen, 0.01); if (k == null) continue;
                        var p = orta.Nokta(k.Value.T); var n = orta.Yon;
                        Destek(p, n, (1 - k.Value.T) * orta.Boy, k.Value.T * orta.Boy);
                    }
                foreach (var (_, _, p, n, l1, l2, _) in SahanlikKonsollari(h)) Destek(p, n, l1, l2, false);
            }
            // mesnetler
            foreach (var d in m.Dugumler.Where(q => q.Mesnet is "Betonarme" or "Döşeme"))
            {
                var dzp = h.Duzen(d); double bp = dzp.B / 2000, tp = Math.Max(dzp.T / 1000, 0.012);
                var yon = d.IcYon; var nrm = yon.Dik;
                if (d.Mesnet == "Betonarme")
                {
                    var a1 = d.P.Plan + nrm * bp; var a2 = d.P.Plan - nrm * bp; var a3 = a2 + yon * tp; var a4 = a1 + yon * tp;
                    c.Coklu(Katmanlar.Levha, true, (a1.X, a1.Y), (a2.X, a2.Y), (a3.X, a3.Y), (a4.X, a4.Y));
                }
                else
                {
                    var (o, uu, vv, yu, yv) = AyakLevha(h, d);   // levha: limonluk kirişi boyunca L, enine B
                    var k1 = o + uu * yu + vv * yv; var k2 = o - uu * yu + vv * yv; var k3 = o - uu * yu - vv * yv; var k4 = o + uu * yu - vv * yv;
                    c.Coklu(Katmanlar.Levha, true, (k1.X, k1.Y), (k2.X, k2.Y), (k3.X, k3.Y), (k4.X, k4.Y));
                }
                var t = d.P.Plan - yon * 0.10 + nrm * 0.02;
                c.Yazi(Katmanlar.Yazi, t.X, t.Y, 8, d.Ad, 0, 1, true);
            }
            // kotlar
            foreach (var b in m.Bolgeler.Where(q => q.Sahanlik && q.Alan > 0.6)) { var o = b.Merkez; KotIsareti(c, o.X, o.Y - 0.05, b.Kot); }
            if (!m.Bolgeler.Any(q => q.Ad == "Alt sahanlık" && q.Alan > 0.6)) { var d0 = (yol[1] - yol[0]).Birim; var o = yol[0] - d0 * 0.50; KotIsareti(c, o.X, o.Y - 0.05, g.AltKot); }
            // ölçüler: genel boyutlar ve kol basamak dizileri
            double x0 = m.A.Merdiven.Min(s => Math.Min(s.A.X, s.B.X)), x1 = m.A.Merdiven.Max(s => Math.Max(s.A.X, s.B.X));
            double y0 = Math.Min(m.A.Merdiven.Min(s => Math.Min(s.A.Y, s.B.Y)), m.A.Kirisler.Min(s => Math.Min(s.A.Y, s.B.Y))), y1 = m.A.Merdiven.Max(s => Math.Max(s.A.Y, s.B.Y));
            Olc(c, x0, y1, x1, y1, 0.45);
            Olc(c, x0, y0, x0, y1, 0.45 + (m.A.Arka.Any(o => o.Noktalar.Any(q => q.X < x0 - 0.05)) ? 0.25 : 0));
            foreach (var kol in m.Kollar.Where(k => k.BasamakSayisi > 0))
            {
                var r0 = m.Rihtlar[kol.IlkRiht].Cizgi; var r1 = m.Rihtlar[kol.SonRiht].Cizgi;
                var yon = m.YolYon(kol.S0 + 0.01);
                // ölçü kolun dış tarafına (merdiven ağırlık merkezinden uzak yana)
                var merkez = new P2((x0 + x1) / 2, (y0 + y1) / 2);
                var ucA = P2.Nokta(r0.A - merkez, r0.A - merkez) > P2.Nokta(r0.B - merkez, r0.B - merkez) ? r0.A : r0.B;
                var ucB = ucA + yon * (kol.S1 - kol.S0);
                double taraf = P2.Capraz(yon, ucA - r0.Orta) > 0 ? 1 : -1;      // solunda (+) ya da sağında (−)
                Olc(c, ucA.X, ucA.Y, ucB.X, ucB.Y, taraf * 0.22, $"{kol.BasamakSayisi}x{N(kol.BasamakGen * 100, 1)}={N((kol.S1 - kol.S0) * 100, 1)}");
                if (kol == m.Kollar.First(k => k.BasamakSayisi > 0) || Math.Abs(kol.Genislik - m.Kollar.First(k => k.BasamakSayisi > 0).Genislik) > 0.015)
                {
                    var gA = r0.A; var gB = r0.B;
                    Olc(c, gA.X, gA.Y, gB.X, gB.Y, P2.Capraz(gB - gA, yon) > 0 ? -0.18 : 0.18, null);
                }
            }
            var sn = c.Sinir();
            c.Ox = 0; c.Oy = 0; c.S = 1;
            c.Baslik((sn.X0 + sn.X1) / 2, sn.Y0 - 45, $"{g.MerdivenAdi} PLANI", "1:25", 20, Katmanlar.Baslik);
            c.Yazi(Katmanlar.Yazi, (sn.X0 + sn.X1) / 2, sn.Y0 - 68, Yh, $"{m.Rihtlar.Count} rıht × {N(m.RihtH * 100, 2)} cm  ·  alt kot {KotYazi(g.AltKot)}  ·  üst kot {KotYazi(g.AltKot + g.KatYuksekligi)}", 0, 1);
            return c;
        }

        // ------------------------------------------------------------------ kiriş / limon görünüşleri
        private static (double X, double Y)[] Kaydir((double X, double Y)[] p, double d)
        {
            // çoklu çizginin d kadar (sol +) paralel kaydırılmışı; köşelerde gönye
            int n = p.Length; var r = new (double X, double Y)[n];
            (double X, double Y) Nrm(int i) { double dx = p[i + 1].X - p[i].X, dy = p[i + 1].Y - p[i].Y, l = Math.Sqrt(dx * dx + dy * dy); return (-dy / l, dx / l); }
            for (int i = 0; i < n; i++)
            {
                if (i == 0) { var a = Nrm(0); r[i] = (p[i].X + a.X * d, p[i].Y + a.Y * d); }
                else if (i == n - 1) { var a = Nrm(n - 2); r[i] = (p[i].X + a.X * d, p[i].Y + a.Y * d); }
                else
                {
                    var a = Nrm(i - 1); var b = Nrm(i);
                    double bx = a.X + b.X, by = a.Y + b.Y, k = 1 + a.X * b.X + a.Y * b.Y;
                    if (k < 1e-6) { r[i] = (p[i].X + a.X * d, p[i].Y + a.Y * d); continue; }
                    r[i] = (p[i].X + bx * d / k, p[i].Y + by * d / k);
                }
            }
            return r;
        }

        /// <summary>Çokgeni a·x + b·y ≥ c yarı düzlemiyle kırpar.</summary>
        private static (double X, double Y)[] Kirp((double X, double Y)[] p, double a, double b, double c)
        {
            var r = new List<(double X, double Y)>();
            for (int i = 0; i < p.Length; i++)
            {
                var q = p[i]; var s = p[(i + 1) % p.Length];
                double fq = a * q.X + b * q.Y - c, fs = a * s.X + b * s.Y - c;
                if (fq >= 0) r.Add(q);
                if (fq * fs < 0) { double t = fq / (fq - fs); r.Add((q.X + (s.X - q.X) * t, q.Y + (s.Y - q.Y) * t)); }
            }
            return r.Count >= 3 ? r.ToArray() : p;
        }

        private static (double B, double H) BetonKiris(MerdivenHesap h)
        {
            // "KZ-05 (30/60)" → 0,30 × 0,60 m
            var s = h.M.A.BetonKirisAdi; int i = s.IndexOf('('), j = s.IndexOf(')');
            if (i >= 0 && j > i)
            {
                var q = s[(i + 1)..j].Split('/', 'x', 'X');
                if (q.Length == 2 && double.TryParse(q[0], NumberStyles.Float, Inv, out var b) && double.TryParse(q[1], NumberStyles.Float, Inv, out var hh)) return (b / 100, hh / 100);
            }
            return (0.30, 0.60);
        }

        /// <summary>
        /// Çokgenden bir çeyrek düzlemi çıkarır: sU·(x − f) &gt; 0 ve sZ·(y − zc) &gt; 0 bölgesi atılır (L biçimli ağız açma kesimi).
        /// Kot farkıyla birleşen tali kirişin ucu, ana kirişin yüzüne ve alt (ya da üst) yüzüne oturacak şekilde kesilir.
        /// </summary>
        private static (double X, double Y)[] LKirp((double X, double Y)[] p, double f, double zc, int sU, int sZ)
        {
            bool Ic((double X, double Y) q) => !(sU * (q.X - f) > 1e-9 && sZ * (q.Y - zc) > 1e-9);
            var r = new List<(double X, double Y, int Tur)>();   // Tur: 0 köşe, 1 düşey sınır (x = f), 2 yatay sınır (y = zc)
            for (int i = 0; i < p.Length; i++)
            {
                var q = p[i]; var s = p[(i + 1) % p.Length];
                bool iq = Ic(q), isq = Ic(s);
                if (iq) r.Add((q.X, q.Y, 0));
                if (iq == isq) continue;
                // sınır geçişi: x = f (y, zc'nin atılan yanında) ya da y = zc (x, f'nin atılan yanında)
                double tv = Math.Abs(s.X - q.X) > 1e-12 ? (f - q.X) / (s.X - q.X) : -1, th = Math.Abs(s.Y - q.Y) > 1e-12 ? (zc - q.Y) / (s.Y - q.Y) : -1;
                double yv = q.Y + (s.Y - q.Y) * tv, xh = q.X + (s.X - q.X) * th;
                bool vOk = tv >= -1e-9 && tv <= 1 + 1e-9 && sZ * (yv - zc) >= -1e-9, hOk = th >= -1e-9 && th <= 1 + 1e-9 && sU * (xh - f) >= -1e-9;
                if (vOk && (!hOk || (iq ? tv <= th : tv >= th))) r.Add((f, yv, 1));
                else if (hOk) r.Add((xh, zc, 2));
            }
            // art arda gelen düşey → yatay (ya da tersi) geçişlerin arasına iç köşe eklenir
            var son = new List<(double X, double Y)>();
            for (int i = 0; i < r.Count; i++)
            {
                son.Add((r[i].X, r[i].Y));
                var n = r[(i + 1) % r.Count];
                if (r[i].Tur != 0 && n.Tur != 0 && r[i].Tur != n.Tur) son.Add((f, zc));
            }
            return son.Count >= 3 ? son.ToArray() : p;
        }

        /// <summary>
        /// Hattın yandan görünüş çokgenleri (u: eksen boyunca m, z: kot). Limon basamak eğimine paralel ve detaydaki konumdadır;
        /// tali kiriş ana kirişin yüzünde düşey kesimle biter. Tali kirişin kotu ana kirişten farklıysa ucu ana kirişin altına (ya da üstüne)
        /// uzatılıp ağız açılır: yüzde düşey, ana kirişin alt / üst yüzünde yatay kesim. Döşemeye oturan uç zemin (levha üstü) hizasında yatay kesilir.
        /// </summary>
        /// <summary>Hat ucu sahanlıktan geçen kolona bağlanıyorsa, limonluk kirişi ucunun eksen konumu (m): kolon yüzü + kesme lamalı birleşim boşluğu.</summary>
        internal static (double? Bas, double? Son) KolonYuzleri(MerdivenHesap h, Hat hat)
        {
            double? bas = null, son = null;
            foreach (var kb in h.M.Kolonlar.Where(k => k.Bas != null))
            {
                double uc = P2.Nokta(KolonMerkez(kb).O - hat.Eksen.A, hat.Eksen.Yon), yb = kb.K.B / 2000;
                double bo = h.KolonLama.TryGetValue(kb.Ad, out var ld) ? ld.Bosluk / 1000 : 0.010;
                if (hat.Ana.Count > 0 && hat.Ana[0].D == kb.Ust) bas = uc + yb + bo;
                if (hat.Ana.Count > 0 && hat.Ana[^1].D == kb.Ust) son = uc - yb - bo;
            }
            return (bas, son);
        }

        internal static List<(double X, double Y)[]> HatCokgenleri(MerdivenHesap h, Hat hat)
        {
            var m = h.M; var g = h.G; var r = new List<(double X, double Y)[]>();
            double tp = h.Duzen("Döşeme").T / 1000;
            // parça ucundaki ana kiriş: (yüz, uzak yüz, üst kot, alt kot)
            (double Uzak, double Mt, double Mb)? AnaKiris(double yuz, int yon)
            {
                foreach (var b in hat.Birlesimler.Where(q => q.Ana != hat))
                {
                    if (Math.Abs(b.U - yon * b.Ana.B / 2 - yuz) > 0.004) continue;
                    double ud = b.Ana.Eksen.Yakin(hat.Eksen.Nokta(Math.Clamp(b.U / hat.L, 0, 1))).T * b.Ana.L;
                    double mt = Math.Max(b.Ana.Ust(ud, -1), b.Ana.Ust(ud, 1));
                    return (yuz + yon * b.Ana.B, mt, mt - b.Ana.H);
                }
                return null;
            }
            var (kBas, kSon) = KolonYuzleri(h, hat);
            foreach (var (a00, b00) in hat.CizimParcalari())
            {
                double a = a00, b = b00;
                if (kBas is double kb0 && a < kb0) a = kb0;                                     // sahanlıktan geçen kolonun yüzünde (boşluklu) biter
                if (kSon is double ks0 && b > ks0) b = ks0;
                if (b - a < 0.003) continue;
                var us = new List<double> { a };
                us.AddRange(hat.Kiriklar.Where(k => k > a + 0.004 && k < b - 0.004));
                us.Add(b);
                var ust = us.Select((u, i) => (X: u, Y: hat.Ust(u, i == 0 ? 1 : i == us.Count - 1 ? -1 : 1))).ToList();
                // uçlarda ilk / son doğrultuda uzat, sonra parça sınırında kes
                { double dx = ust[1].X - ust[0].X, dy = ust[1].Y - ust[0].Y, l = Math.Sqrt(dx * dx + dy * dy); ust.Insert(0, (ust[0].X - dx / l * 0.6, ust[0].Y - dy / l * 0.6)); }
                { double dx = ust[^1].X - ust[^2].X, dy = ust[^1].Y - ust[^2].Y, l = Math.Sqrt(dx * dx + dy * dy); ust.Add((ust[^1].X + dx / l * 0.6, ust[^1].Y + dy / l * 0.6)); }
                var ua = ust.ToArray(); var alt = Kaydir(ua, -hat.H);
                var p = ua.Concat(alt.Reverse()).ToArray();
                // sol uç (yon = −1: ana kiriş solda) ve sağ uç (yon = +1)
                foreach (var (yuz, yon) in new[] { (a, -1), (b, 1) })
                {
                    var ana = AnaKiris(yuz, yon);
                    double zt = hat.Ust(yuz, -yon), zb = zt - hat.H;
                    if (ana != null && (zt < ana.Value.Mt - 0.02 || zb < ana.Value.Mb - 0.02))
                    {
                        // tali kiriş daha aşağıda: ana kirişin altına uzanır (en çok ana kirişin uzak yüzüne kadar), yüzünde ve alt yüzünde kesilir
                        p = yon > 0 ? Kirp(p, -1, 0, -ana.Value.Uzak) : Kirp(p, 1, 0, ana.Value.Uzak);
                        p = LKirp(p, yuz, ana.Value.Mb, yon, 1);
                    }
                    else if (ana != null && zt > ana.Value.Mt + 0.02)
                    {
                        // tali kiriş daha yukarıda: ana kirişin üstüne biner
                        p = yon > 0 ? Kirp(p, -1, 0, -ana.Value.Uzak) : Kirp(p, 1, 0, ana.Value.Uzak);
                        p = LKirp(p, yuz, ana.Value.Mt, yon, -1);
                    }
                    else p = yon > 0 ? Kirp(p, -1, 0, -yuz) : Kirp(p, 1, 0, yuz);
                }
                bool basDoseme = a <= 0.004 && hat.Ana[0].D.Mesnet == "Döşeme", sonDoseme = b >= hat.L - 0.004 && hat.Ana[^1].D.Mesnet == "Döşeme";
                if (basDoseme || sonDoseme) p = Kirp(p, 0, 1, g.AltKot + tp);
                // düşey kesimle başlayan limon, gerisindeki düz kirişin altına inmez
                if (!double.IsNaN(hat.AyakU) && hat.AyakU >= a - 1e-6 && hat.AyakU <= b + 1e-6) p = AyakEkle(p, hat, g.AltKot + tp);
                foreach (var f in hat.Kollar.Where(f => f.KesikBas && Math.Abs((f.Yon > 0 ? a : b) - f.UA) < 0.006 && !basDoseme && !sonDoseme)) p = Kirp(p, 0, 1, f.ZAlt - hat.H);
                r.Add(p);
            }
            return r;
        }

        /// <summary>
        /// Eğik limon bandına zemine inen düşey ayağı ekler: ayağın dış yüzü (bandın kırpıldığı uç) zeminden bandın üstüne, iç yüzü zeminden bandın
        /// alt kenarına çıkar. Ayak limonun başındaysa (küçük u) çokgen olduğu gibi, sonundaysa aynalanarak işlenir.
        /// </summary>
        private static (double X, double Y)[] AyakEkle((double X, double Y)[] p, Hat hat, double zemin)
        {
            bool basta = Math.Abs(p.Min(q => q.X) - hat.AyakU0) < 0.01;
            double s = basta ? 1 : -1, uD = basta ? hat.AyakU0 : -hat.AyakU1, uI = basta ? hat.AyakU1 : -hat.AyakU0;
            var q2 = p.Select(v => (X: v.X * s, Y: v.Y)).ToList();
            if (!basta) q2.Reverse();
            // alt kenar: dış yüzdeki (uD) en alçak nokta ile başlayan zincir; iç yüzde (uI) alt kenarın kotu
            double AltZ(double x)
            {
                double en = double.MaxValue;
                for (int i = 0; i < q2.Count; i++)
                {
                    var a1 = q2[i]; var a2 = q2[(i + 1) % q2.Count];
                    if ((a1.X - x) * (a2.X - x) > 0 || Math.Abs(a2.X - a1.X) < 1e-9) continue;
                    en = Math.Min(en, a1.Y + (a2.Y - a1.Y) * (x - a1.X) / (a2.X - a1.X));
                }
                return en;
            }
            double zI = AltZ(uI);
            // dış yüzdeki alt noktayı ve iç yüze kadar olan alt kenar noktalarını çıkar, yerine ayak köşelerini koy
            int k = q2.FindIndex(v => Math.Abs(v.X - uD) < 1e-6 && v.Y < q2.Where(w => Math.Abs(w.X - uD) < 1e-6).Max(w => w.Y) - 1e-6);
            if (k < 0) return p;
            var yeni = new List<(double X, double Y)>();
            for (int i = 0; i < q2.Count; i++)
            {
                if (i == k) { yeni.Add((uI, zI)); yeni.Add((uI, zemin)); yeni.Add((uD, zemin)); continue; }
                var v = q2[i];
                if (v.X > uD + 1e-6 && v.X < uI - 1e-6 && v.Y < AltZ(v.X) + 1e-6) continue;   // ayak içinde kalan alt kenar noktası
                yeni.Add(v);
            }
            if (!basta) yeni.Reverse();
            return yeni.Select(v => (v.X * s, v.Y)).ToArray();
        }

        /// <summary>Kolonun oturduğu kiriş (birleşimde sürekli olan) ve kiriş alt yüzünün kolon ekseninden s (m) uzaktaki kotu.</summary>
        internal static (Hat Ana, double U, Func<double, double> Alt, double Egim) KolonUstu(MerdivenHesap h, KolonB kb)
        {
            var hatlar = h.M.Hatlar.Where(x => x.Ana.Any(a => a.D == kb.Ust)).ToList();
            Hat ana = null;
            foreach (var x in hatlar)
            {
                double ux = x.Eksen.Yakin(kb.P).T * x.L;
                var bir = x.Birlesimler.FirstOrDefault(q => Math.Abs(q.U - ux) < 0.04);
                if (bir != null) { ana = bir.Ana; break; }
            }
            ana ??= hatlar[0];
            double u = ana.Eksen.Yakin(kb.P).T * ana.L, uc = Math.Clamp(u, 0.08, ana.L - 0.08);
            double egim = (ana.Ust(uc + 0.06, 1) - ana.Ust(uc - 0.06, -1)) / 0.12;
            if (Math.Abs(egim) < 0.01) egim = 0;
            double z0 = Math.Max(ana.Ust(u, -1), ana.Ust(u, 1)) - ana.H * Math.Sqrt(1 + egim * egim);     // kiriş alt yüzü (düşey ölçü)
            return (ana, u, s => z0 + egim * s, egim);
        }

        /// <summary>Çizimleri sütun sayısına göre ızgaraya dizer (soldan sağa, yukarıdan aşağı).</summary>
        private static Cizim Izgara(List<Cizim> liste, int sutun, double ara)
        {
            var tum = new Cizim(); double y = 0;
            for (int i = 0; i < liste.Count; i += sutun)
            {
                double x = 0, satirH = 0;
                foreach (var c in liste.Skip(i).Take(sutun))
                {
                    var b = c.Sinir();
                    tum.Ekle(c, x - b.X0, y - b.Y1);
                    x += b.X1 - b.X0 + ara; satirH = Math.Max(satirH, b.Y1 - b.Y0);
                }
                y -= satirH + ara;
            }
            return tum;
        }

        /// <summary>Çizimleri en çok maxGen genişliğinde satırlara dizer.</summary>
        private static Cizim Akis(List<Cizim> liste, double maxGen, double ara)
        {
            var tum = new Cizim(); double x = 0, y = 0, satirH = 0;
            foreach (var c in liste)
            {
                var b = c.Sinir(); double w = b.X1 - b.X0, hh = b.Y1 - b.Y0;
                if (x > 0 && x + w > maxGen) { x = 0; y -= satirH + ara; satirH = 0; }
                tum.Ekle(c, x - b.X0, y - b.Y1);
                x += w + ara; satirH = Math.Max(satirH, hh);
            }
            return tum;
        }

        private static Cizim Gorunusler(MerdivenHesap h, List<Cizim> liste = null, string onek = null, Func<Hat, bool> secim = null)
        {
            var m = h.M; var g = h.G;
            var hepsi = new List<Cizim>();
            double yBas = 0, tSac = m.SacT, tp = h.Duzen("Kolon ayağı").T / 1000, bp = h.Duzen("Kolon ayağı").B / 2000;
            var (bkB, bkH) = BetonKiris(h);
            bool ustte = g.BasamakYeri == BasamakYeri.LimonUstunde;
            foreach (var hat in m.Hatlar)
            {
                if (secim != null && !secim(hat)) continue;
                var c = new Cizim { S = S25 };
                double boy = hat.L, hk = hat.H, zmin = g.AltKot;
                double UstMaks(double u) => Math.Max(hat.Ust(u, -1), hat.Ust(u, 1));
                var cokgen = HatCokgenleri(h, hat);
                foreach (var p in cokgen) c.Coklu(KKiris, true, p);
                var ana = hat.Ana.Select(a => (U: a.T * boy, D: a.D)).ToList();
                bool yerde = ana.Any(q => q.D.Mesnet == "Döşeme");
                // kolonlar: kiriş kolonu örter, arada başlık levhası
                foreach (var a in ana)
                {
                    var kb = m.Kolonlar.FirstOrDefault(k => k.Ust == a.D);
                    if (kb == null) continue;
                    if (kb.Bas != null)
                    {
                        // sahanlıktan geçen kolon: alt kat kirişi üstünden (ya da temelden) üst kat kirişinin altına; iki uçta levha, kirişler kesitte
                        var (ko, kt, kv) = KolonMerkez(kb); var dir = hat.Eksen.Yon;
                        double xc = a.U + P2.Nokta(ko - kb.P, dir), bk = kb.K.B / 2000;
                        var dzk = h.Duzen(kb.Alt); double tpk = dzk.T / 1000, ext = Math.Abs(P2.Nokta(kv, dir)) * dzk.L / 2000 + Math.Abs(P2.Nokta(kt, dir)) * dzk.B / 2000;
                        double z0k = kb.Alt.P.Z, z1k = kb.Bas.P.Z;
                        c.Dikdortgen(Katmanlar.Levha, xc - ext, z0k, xc + ext, z0k + tpk);
                        c.Dikdortgen(KKolon, xc - bk, z0k + tpk, xc + bk, z1k - tpk);
                        c.Dikdortgen(Katmanlar.Levha, xc - ext, z1k - tpk, xc + ext, z1k);
                        if (h.KolonLama.TryGetValue(kb.Ad, out var ldk))
                        {
                            // kesme laması (önde) ve bulonlar: kolon yüzünden limonluk kirişi tarafına
                            double sg = a.U < boy / 2 ? 1 : -1, yuz = xc + sg * bk, lf = ldk.Lf / 1000, hfk = ldk.Hf / 1000;
                            double zt = UstMaks(Math.Clamp(a.U + sg * 0.05, 0, boy)), zmk = zt - hk / 2;
                            c.Dikdortgen(Katmanlar.Levha, Math.Min(yuz, yuz + sg * lf), zmk - hfk / 2, Math.Max(yuz, yuz + sg * lf), zmk + hfk / 2);
                            for (int ib = 0; ib < ldk.N; ib++) { double zb2 = zmk + (ldk.N == 1 ? 0 : -ldk.P / 2000 * (ldk.N - 1) + ib * ldk.P / 1000); c.Daire(Katmanlar.Ankraj, yuz + sg * ldk.E / 1000, zb2, (ldk.D + 2) / 2000); }
                        }
                        var bnt = kb.Bant; double nd = P2.Nokta(bnt.Normal, dir);
                        double bu1, bu2;
                        if (Math.Abs(nd) > 0.7) { bu1 = a.U - nd * bnt.C1; bu2 = a.U + nd * bnt.C2; } else { bu1 = xc - 0.35; bu2 = xc + 0.35; }
                        if (bu1 > bu2) (bu1, bu2) = (bu2, bu1);
                        if (g.Baslangic == Baslangic.KatArasi) c.Dikdortgen(Katmanlar.Beton, bu1, z0k - bnt.H, bu2, z0k);
                        else c.Cizgi(Katmanlar.Beton, xc - ext - 0.20, z0k, xc + ext + 0.20, z0k);
                        c.Dikdortgen(Katmanlar.Beton, bu1, z1k, bu2, z1k + bnt.H);
                        string ba = string.IsNullOrWhiteSpace(bnt.Ad) ? "B.A. KİRİŞ" : bnt.Ad;
                        if (g.Baslangic == Baslangic.KatArasi) c.Yazi(Katmanlar.Yazi, (bu1 + bu2) / 2, z0k - bnt.H / 2, 8, ba, 90, 1, true);
                        c.Yazi(Katmanlar.Yazi, (bu1 + bu2) / 2, z1k + bnt.H / 2, 8, "üst kat " + ba, 90, 1, true);
                        c.Yazi(KKolonAd, xc + bk + 0.03, (z0k + z1k) / 2 - 0.4, Yh, $"{kb.Ad} ({kb.K.Ad}), boy {Mm(z1k - z0k)}");
                        KotIsareti(c, bu2 + 0.15, z1k + 0.02, z1k + g.AltKot * 0, false);
                        yerde = true;
                        continue;
                    }
                    var ku = KolonUstu(h, kb);
                    double b = kb.K.B / 2000, bl = b + 0.02, eg = ku.Ana == hat ? ku.Egim : 0, kat = Math.Sqrt(1 + eg * eg), zb = ku.Alt(0);
                    double AltK(double x) => zb + eg * (x - a.U);      // kiriş alt yüzü; kolon üstü ve başlık levhası kiriş eğimindedir
                    c.Coklu(Katmanlar.Levha, true, (a.U - bl, AltK(a.U - bl) - tp * kat), (a.U + bl, AltK(a.U + bl) - tp * kat), (a.U + bl, AltK(a.U + bl)), (a.U - bl, AltK(a.U - bl)));
                    c.Coklu(KKolon, true, (a.U - b, zmin + tp), (a.U + b, zmin + tp), (a.U + b, AltK(a.U + b) - tp * kat), (a.U - b, AltK(a.U - b) - tp * kat));
                    c.Dikdortgen(Katmanlar.Levha, a.U - bp, zmin, a.U + bp, zmin + tp);
                    c.Cizgi(Katmanlar.Beton, a.U - bp - 0.15, zmin, a.U + bp + 0.15, zmin);
                    c.Yazi(KKolonAd, a.U + b + 0.03, (zmin + zb) / 2, Yh, $"{kb.Ad} ({kb.K.Ad})");
                    yerde = true;
                }
                // mesnetler
                foreach (var a in ana.Where(q => q.D.Mesnet is "Döşeme" or "Betonarme"))
                {
                    var dzm = h.Duzen(a.D); double tpm = dzm.T / 1000, bpm = (a.D.Mesnet == "Betonarme" ? dzm.L : dzm.B) / 2000;
                    bool basta = a.U < boy / 2; double dis = basta ? -1 : 1;
                    if (a.D.Mesnet == "Döşeme")
                    {
                        // ayağın zemindeki oturma boyu: çokgenin zemin hizasındaki uzantısı
                        var taban = cokgen.SelectMany(p => p).Where(q => Math.Abs(q.Y - (zmin + tpm)) < 1e-6).Select(q => q.X).ToList();
                        double x0 = taban.Count > 0 ? taban.Min() : a.U, x1 = taban.Count > 0 ? taban.Max() : a.U + 0.2, mx = (x0 + x1) / 2, yari = Math.Max(bpm, (x1 - x0) / 2 + 0.04);
                        c.Dikdortgen(Katmanlar.Levha, mx - yari, zmin, mx + yari, zmin + tpm);
                        c.Cizgi(Katmanlar.Beton, mx - yari - 0.20, zmin, mx + yari + 0.20, zmin);
                        c.Yazi(Katmanlar.Yazi, mx, zmin - 0.12, 8, a.D.Ad, 0, 1);
                    }
                    else
                    {
                        double zu = UstMaks(basta ? 0.01 : boy - 0.01), zo = zu - hk / 2;
                        double bx0 = a.U + dis * tpm, bx1 = bx0 + dis * bkB;
                        double zkat = m.MesnetKotu(a.D.P.Plan);   // betonarme kiriş üstü = kat kotu (basamaklı yüzey)
                        double pUst = zkat - h.AlinUstDerinligi(a.D, h.Duzen(a.D));   // alın levhası kiriş üstünü aşmaz
                        c.Dikdortgen(Katmanlar.Levha, Math.Min(a.U, a.U + dis * tpm), pUst - 2 * bpm, Math.Max(a.U, a.U + dis * tpm), pUst);
                        c.Dikdortgen(Katmanlar.Beton, Math.Min(bx0, bx1), zkat - bkH, Math.Max(bx0, bx1), zkat);
                        c.Yazi(Katmanlar.Yazi, (bx0 + bx1) / 2, zkat - bkH / 2, 8, string.IsNullOrWhiteSpace(m.A.BetonKirisAdi) ? "B.A. KİRİŞ" : m.A.BetonKirisAdi.Split('(')[0].Trim(), 90, 1, true);
                        c.Yazi(Katmanlar.Yazi, a.U - dis * 0.10, pUst - 2 * bpm - 0.10, 8, a.D.Ad, 0, 1);
                    }
                }
                if (!double.IsNaN(hat.AyakU))
                {
                    var dzA = h.Duzen(hat.AyakDugum); double yari = Math.Max(dzA.L / 2000, (hat.AyakU1 - hat.AyakU0) / 2 + 0.02), tpA = dzA.T / 1000;
                    c.Dikdortgen(Katmanlar.Levha, hat.AyakU - yari, zmin, hat.AyakU + yari, zmin + tpA);
                    c.Cizgi(Katmanlar.Beton, hat.AyakU - yari - 0.20, zmin, hat.AyakU + yari + 0.20, zmin);
                    c.Yazi(Katmanlar.Yazi, hat.AyakU, zmin - 0.12, 8, hat.AyakDugum?.Ad ?? "", 0, 1);
                    yerde = true;
                }
                // birleşen kirişler: bu kirişi kesen ana kiriş kesit olarak (sürekli çizgi); yüzüne kaynaklı tali kiriş kesik çizgi
                foreach (var bir in hat.Birlesimler)
                    foreach (var diger in bir.Digerler)
                    {
                        double ud = diger.Eksen.Yakin(hat.Eksen.Nokta(Math.Clamp(bir.U / boy, 0, 1))).T * diger.L;
                        double zt = Math.Max(diger.Ust(ud, -1), diger.Ust(ud, 1)), bb = diger.B / 2;
                        if (Math.Abs(zt - UstMaks(Math.Clamp(bir.U, 0.01, boy - 0.01))) > 0.6) continue;   // başka kat seviyesindeki kiriş (komşu kat bağlantısı): bu görünüşte yok
                        bool digerAna = bir.Ana == diger;
                        var kk = digerAna ? KKiris : Katmanlar.Gizli;
                        if (digerAna) c.Dikdortgen(kk, bir.U - bb, zt - diger.H, bir.U + bb, zt);
                        else { c.Kesikli(kk, bir.U - bb, zt - diger.H, bir.U - bb, zt); c.Kesikli(kk, bir.U + bb, zt - diger.H, bir.U + bb, zt); c.Kesikli(kk, bir.U - bb, zt - diger.H, bir.U + bb, zt - diger.H); }
                        c.Yazi(KKirisAd, bir.U, Math.Min(zt - diger.H, UstMaks(Math.Clamp(bir.U, 0.01, boy - 0.01)) - hk) - 0.08, 7, diger.Ad, 0, 1);
                    }
                // basamaklar: bu hattı kesen rıhtlar; limon üstündeyse basamak ayakları (lama)
                var kesen = new SortedDictionary<int, double>();
                for (int i = 0; i < m.Rihtlar.Count; i++) { var k = m.Rihtlar[i].Cizgi.Kesisim(hat.Eksen, 0.03); if (k != null) kesen[i] = k.Value.U * boy; }
                bool sacB = g.BasamakTipi == BasamakTipi.BukmeSac; int nbB = sacB ? Math.Clamp(g.BasamakBukumSayisi, 0, 2) : 0;
                double hbB = nbB > 0 ? m.BukumH : tSac; var (ayB, _) = AyakBoyut(g); var (dsB, dsH) = DestekBoyut(g);
                // betonarme (çelik olmayan) ilk basamaklar: kademeli beton kesit
                int nBeton = Math.Max(0, g.BetonRihtSayisi);
                if (nBeton > 0 && kesen.ContainsKey(0) && kesen.ContainsKey(1) && hat.Kollar.Any(f => f.Ayakli))
                {
                    // altlıkta çizilmeyen betonarme rıhtlar: ilk çelik rıhtın önünde, aynı basamak genişliğiyle
                    double u0 = kesen[0], sg = Math.Sign(kesen[1] - kesen[0]), bw = Math.Abs(kesen[1] - kesen[0]);
                    var btn = new List<(double, double)> { (u0 - sg * nBeton * bw, zmin) };
                    for (int i = 0; i < nBeton; i++) { double zt0 = zmin + (i + 1) * m.RihtH; btn.Add((u0 - sg * (nBeton - i) * bw, zt0)); btn.Add((u0 - sg * (nBeton - i - 1) * bw, zt0)); }
                    btn.Add((u0, zmin));
                    c.Coklu(Katmanlar.Beton, true, btn.ToArray());
                    c.Yazi(Katmanlar.Yazi, u0 - sg * nBeton * bw / 2, zmin + 0.06, 8, $"B.A. {nBeton} rıht", 0, 1);
                }
                foreach (var (i, u) in kesen)
                {
                    double zt = m.BaslangicKotu + (i + 1) * m.RihtH - m.KaplamaH;   // çelik sac üstü = kaplamanın alt kotu
                    if (!kesen.TryGetValue(i + 1, out var u2)) continue;
                    if (m.KaplamaH > 0) c.Cizgi(Katmanlar.Mimari, u, zt + m.KaplamaH, u2, zt + m.KaplamaH);   // kaplama üstü (bitmiş kot)
                    var bk = BasamakKesiti(u, u2, zt, tSac, hbB, nbB);
                    if (ustte || m.TekOmurga) c.Coklu(KBasamak, true, bk);      // basamak kesiti; alın (rıht) kapaması yok
                    else
                    {
                        // basamak limonun arkasında: kesik çizgi; altında limon gövdesine kaynaklı köşebent (iki uçtan 20 mm içeride)
                        for (int q = 0; q < bk.Length; q++) { var a1 = bk[q]; var a2 = bk[(q + 1) % bk.Length]; c.Kesikli(Katmanlar.Gizli, a1.X, a1.Y, a2.X, a2.Y, 6, 3); }
                        if (!g.KosebentsizBaglanti)
                        {
                        double kb = KosebentKol(g) / 1000, s0 = Math.Min(u, u2) + 0.02, s1 = Math.Max(u, u2) - 0.02, zk = zt - tSac;
                        foreach (var (p1, p2) in new[] { ((s0, zk), (s1, zk)), ((s1, zk), (s1, zk - kb)), ((s1, zk - kb), (s0, zk - kb)), ((s0, zk - kb), (s0, zk)) })
                            c.Kesikli(Katmanlar.Gizli, p1.Item1, p1.Item2, p2.Item1, p2.Item2, 6, 3);
                        }
                    }
                    if (m.TekOmurga)
                    {
                        // basamak ortasında yükseltme (omurgadan sac altına; alt kesimi omurga üstünü izler), önünde yan yüzünden çıkan konsol (kesit) ve altında kama guse
                        double xc = (u + u2) / 2, db = m.Limon.B / 2000, dh = m.Limon.H / 1000, zd = zt - tSac - dh, gh = m.GuseHmm / 1000;
                        double x1 = xc - dh / 2, x2 = xc + dh / 2;                                // yükseltme: H kenarı kol boyunca
                        var altX = new List<double> { x1 }; altX.AddRange(hat.Kiriklar.Where(q => q > x1 + 0.002 && q < x2 - 0.002)); altX.Add(x2);
                        var kose = altX.Select(x => (x, UstMaks(x))).ToList(); kose.Add((x2, zt - tSac)); kose.Add((x1, zt - tSac));
                        c.Coklu(KKiris, true, kose.ToArray());
                        c.Dikdortgen(Katmanlar.Levha, xc - db, zt - tSac - GuseKok(h, zt - tSac), xc + db, zt - tSac);   // kama guse (yandan; önde); döşeme / temel üstünde kesilip oturur
                        continue;
                    }
                    if (dsB > 0) foreach (double xd in DestekKonum(g, Math.Abs(u2 - u), dsB, tSac)) { double xc = Math.Min(u, u2) + xd; c.Dikdortgen(Katmanlar.Asik, xc - dsB / 2, zt - tSac - dsH, xc + dsB / 2, zt - tSac); }   // basamak altı destek profili
                    if (!ustte) continue;
                    double yon = Math.Sign(u2 - u);
                    foreach (double ua in AyakKonum(g, Math.Abs(u2 - u), ayB).Select(o => u + yon * o))
                    {
                        // ayağın alt kesimi limon üst kenarını (kırık noktası dahil) izler
                        double x1 = ua - ayB / 2, x2 = ua + ayB / 2;
                        var altX = new List<double> { x1 }; altX.AddRange(hat.Kiriklar.Where(q => q > x1 + 0.002 && q < x2 - 0.002)); altX.Add(x2);
                        if (zt - tSac - altX.Max(UstMaks) <= 0.004) continue;
                        var kose = altX.Select(x => (x, UstMaks(x))).ToList(); kose.Add((x2, zt - tSac)); kose.Add((x1, zt - tSac));
                        c.Coklu(Katmanlar.Levha, true, kose.ToArray());
                    }
                }
                // kırık (büküm) noktaları: gönye kesim + kaynak
                bool kaynakYazildi = false;
                foreach (var (pa, pb) in hat.CizimParcalari())
                    foreach (double kk in hat.Kiriklar.Where(q => q > pa + 0.02 && q < pb - 0.02))
                    {
                        double e1 = (hat.Ust(kk, -1) - hat.Ust(kk - 0.05, -1)) / 0.05, e2 = (hat.Ust(kk + 0.05, 1) - hat.Ust(kk, 1)) / 0.05;
                        if (Math.Abs(e1 - e2) < 1e-3 || Math.Abs(hat.Ust(kk, -1) - hat.Ust(kk, 1)) > 1e-4) continue;
                        double zk = hat.Ust(kk, 1);
                        if (zk - hk < g.AltKot + 0.02 && ana.Any(q => q.D.Mesnet == "Döşeme")) continue;   // zemine oturan ayağın içinde kalan kırık
                        var altK = Kaydir(new[] { (kk - 0.3, zk - e1 * 0.3), (kk, zk), (kk + 0.3, zk + e2 * 0.3) }, -hk)[1];
                        c.Cizgi(Katmanlar.Kaynak, kk, zk, altK.X, altK.Y);
                        KaynakSimgesi(c, (kk + altK.X) / 2, (zk + altK.Y) / 2);
                        if (kaynakYazildi) continue;
                        c.Etiket((kk + altK.X) / 2, (zk + altK.Y) / 2, kk + 0.25, altK.Y - 0.22, "Gönye kesim, tam nüfuziyetli küt kaynak", 8);
                        kaynakYazildi = true;
                    }
                // limon başı düşey ayağı ile eğik limonun birleşimi: dış üst köşeden iç alt köşeye gönye kesim + kaynak
                if (!double.IsNaN(hat.AyakU) && hat.Kollar.FirstOrDefault(f => f.Ayakli) is HatKol fa)
                {
                    double uo = fa.Yon > 0 ? hat.AyakU0 : hat.AyakU1, ui = fa.Yon > 0 ? hat.AyakU1 : hat.AyakU0, eg = Math.Abs(fa.Egim);
                    double zo = hat.Ust(uo, fa.Yon), zi = hat.Ust(ui, fa.Yon) - hk * Math.Sqrt(1 + eg * eg);
                    if (zi > g.AltKot + 0.01)
                    {
                        c.Cizgi(Katmanlar.Kaynak, uo, zo, ui, zi);
                        KaynakSimgesi(c, (uo + ui) / 2, (zo + zi) / 2);
                        if (!kaynakYazildi) { c.Etiket((uo + ui) / 2, (zo + zi) / 2, ui + 0.25, zi - 0.22, "Gönye kesim, tam nüfuziyetli küt kaynak", 8); kaynakYazildi = true; }
                    }
                }
                // tek omurga: sahanlık konsol profilleri (kesit), omurga üstünde
                foreach (var kn in SahanlikKonsollari(h).Where(q => q.Hat == hat))
                {
                    double ghk = m.GuseHmm / 1000, dbk = m.Limon.B / 2000, dhk = m.Limon.H / 1000;
                    c.Dikdortgen(Katmanlar.Levha, kn.U - dbk, kn.Z - ghk, kn.U + dbk, kn.Z);                        // kama guse (omurga yan yüzünde, sacın altında)
                }
                // sahanlık yüzeyleri ve kotlar (yatay parçalar)
                double onceki = double.NaN;
                var sinir = hat.Kiriklar.Concat(hat.Kollar.SelectMany(f => new[] { f.UA, f.UB })).Where(x => x >= 0 && x <= boy).OrderBy(x => x).ToList();
                for (int i = 0; i + 1 < sinir.Count; i++)
                {
                    double a = sinir[i], b = sinir[i + 1], um = (a + b) / 2;
                    if (b - a < 0.003 || hat.Kollar.Any(f => f.Yon * (um - f.UA) > 0 && f.Yon * (um - f.UA) < f.Kosu)) continue;   // kol içi: basamaklar
                    double yuzey = double.IsNaN(hat.SabitKot) ? m.Kot(hat.Eksen.Nokta(um / boy)) : hat.SabitKot;
                    if (Math.Abs(yuzey - g.AltKot) > 0.01) { double zs = yuzey - m.KaplamaH; c.Cizgi(KBasamak, a, zs, b, zs); c.Cizgi(KBasamak, a, zs - tSac, b, zs - tSac); if (m.KaplamaH > 0) c.Cizgi(Katmanlar.Mimari, a, yuzey, b, yuzey); }
                    if (!double.IsNaN(onceki) && Math.Abs(yuzey - onceki) < 1e-4) continue;
                    KotIsareti(c, (a + b) / 2, yuzey + 0.02, yuzey, (a + b) / 2 < boy / 2);
                    onceki = yuzey;
                }
                if (yerde && (double.IsNaN(onceki) || ana.Any(q => q.D.Mesnet == "Döşeme"))) KotIsareti(c, ana[0].D.Mesnet == "Döşeme" ? -0.30 : boy + 0.30, zmin + 0.02, zmin, ana[0].D.Mesnet != "Döşeme");
                // eğik boy ve açı
                foreach (var f in hat.Kollar)
                {
                    double u0 = f.UA + f.Yon * f.W0, u1 = f.UA + f.Yon * f.W1, z0 = f.T(f.W0), z1 = f.T(f.W1);
                    double l = Math.Sqrt((u1 - u0) * (u1 - u0) + (z1 - z0) * (z1 - z0)), aci = Math.Atan2(z1 - z0, u1 - u0) * 180 / Math.PI;
                    double ya = aci; if (ya > 90) ya -= 180; if (ya < -90) ya += 180;
                    double ox = (u0 + u1) / 2, oz = (z0 + z1) / 2, rr = ya * Math.PI / 180, o = hk / Math.Cos(rr) + 0.10;
                    c.Yazi(KKirisAd, ox + Math.Sin(rr) * 0.02, oz - o, Yh, $"L = {Mm(l)}   α = {N(Math.Abs(ya), 1)}°", ya, 1, true);
                }
                // ölçüler: kırık noktaları arası yatay boylar
                double zo2 = (yerde ? zmin : cokgen.SelectMany(p => p).Min(q => q.Y)) - 0.28;
                var kr = hat.Kiriklar;
                for (int i = 0; i + 1 < kr.Count; i++)
                    if (kr[i + 1] - kr[i] >= 0.02) c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, kr[i], zo2, kr[i + 1], zo2, kr[i], zo2, 0, Mm(kr[i + 1] - kr[i]), Yh, 1, 90);
                c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, kr[0], zo2 - 0.22, kr[^1], zo2 - 0.22, kr[0], zo2 - 0.22, 0, Mm(kr[^1] - kr[0]), Yh, 1, 90);
                var sn = c.Sinir();
                c.Ox = 0; c.Oy = 0; c.S = 1;
                c.Baslik((sn.X0 + sn.X1) / 2, sn.Y0 - 40, $"{onek}{hat.Ad} GÖRÜNÜŞÜ  –  {hat.Elemanlar[0].K.Ad}", "1:25", 16, Katmanlar.Baslik);
                hepsi.Add(c);
            }
            liste?.AddRange(hepsi);
            return Izgara(hepsi, 2, 140);
        }

        // ------------------------------------------------------------------ izometrik görünüş
        /// <summary>Son tek kat aksonometrisinde seçilen bakış açısı (derece): genel çok katlı görünüş aynı açıyı kullanır.</summary>
        [ThreadStatic] private static (double Az, double El)? _sonAci;

        private static Cizim Izometri(MerdivenHesap h, List<(MerdivenHesap H, double Dz)> katlar = null, bool gorunus = false)
        {
            var m = h.M; var g = h.G;
            var c = new Cizim { S = katlar == null ? S25 : S25 / 2 };   // çok katlı genel görünüş 1:50
            // aksonometrik görünüş: plan çıkış doğrultusu (yolun başından sonuna) ekranda sağa; merdivene önden, 30° yandan ve 25° yukarıdan bakılır.
            // Gizli çizgiler kaldırılır: her kenar örneklenir, önünde (bakana daha yakın) bir yüzey olan kısımlar çizilmez.
            var yolN = m.A.YolNoktalari; var ileri = (yolN[^1] - yolN[0]).Birim; if (ileri.Boy < 1e-9) ileri = new P2(1, 0);
            var sol = ileri.Dik; var o0 = yolN[0];
            double az = 30 * Math.PI / 180, el = 25 * Math.PI / 180, ca = Math.Cos(az), sa = Math.Sin(az), se = Math.Sin(el), ce = Math.Cos(el), te = se / ce;
            void Aci(double azD, double elD) { az = azD * Math.PI / 180; el = elD * Math.PI / 180; ca = Math.Cos(az); sa = Math.Sin(az); se = Math.Sin(el); ce = Math.Cos(el); te = se / ce; }
            (double X, double Y) P(P3 q)
            {
                double x = (q.X - o0.X) * ileri.X + (q.Y - o0.Y) * ileri.Y, y = (q.X - o0.X) * sol.X + (q.Y - o0.Y) * sol.Y;
                return (x * ca - y * sa, (x * sa + y * ca) * se + q.Z * ce);
            }
            double Der(P3 q)                                                 // bakana yakınlık (büyük = önde)
            {
                double x = (q.X - o0.X) * ileri.X + (q.Y - o0.Y) * ileri.Y, y = (q.X - o0.X) * sol.X + (q.Y - o0.Y) * sol.Y;
                return -sa * x - ca * y + te * q.Z;
            }
            var kenar = new List<(Katman K, P3 A, P3 B, int G)>(); var yuz = new List<P3[]>(); int etk = -1;   // G: basamağın kol numarası (bakış açısı seçimi için), −1 diğer
            void E(Katman k, P3 a, P3 b) => kenar.Add((k, a, b, etk));
            void Cok(Katman k, P3[] p, bool yuzey = true) { for (int i = 0; i < p.Length; i++) E(k, p[i], p[(i + 1) % p.Length]); if (yuzey) yuz.Add(p); }
            void Dortgen(P3 a, P3 b, P3 cc, P3 d) => yuz.Add(new[] { a, b, cc, d });
            double tp = h.Duzen("Kolon ayağı").T / 1000, bp = h.Duzen("Kolon ayağı").B / 2000;
            void Geo(MerdivenHesap h, MerdivenModel m, MerdivenGirdi g)
            {
            double tp = h.Duzen("Kolon ayağı").T / 1000, bp = h.Duzen("Kolon ayağı").B / 2000;

            // basamaklar (üst yüz + ön / arka büküm) ve sahanlıklar. Limonluk kirişleri arasındaki basamak / sahanlık, kirişlerin iç yüzünde kırpılır
            // (altlık çokgeni kiriş çizgisine — dış yüze — kadar uzanır); kırpılan uçlarda büküm yoktur (basamak ucu kiriş gövdesine kaynaklı).
            foreach (var b in m.Bolgeler)
            {
                etk = b.Sahanlik ? -1 : m.Kollar.FindIndex(k => { double s0 = m.YolS(b.Merkez).S; return s0 >= k.S0 - 0.01 && s0 <= k.S1 + 0.01; });
                var kose = b.Kose.Select(q => (P: q, Uc: false)).ToList();
                if (m.Arasinda)
                    foreach (var hat in m.Hatlar.Where(x => x.Egimli))   // yalnız limonluk kirişleri (sahanlık kirişi sacın altındadır)
                    {
                        var ek = hat.Eksen; var yon = ek.Yon; var dik = yon.Dik; var mr = b.Merkez;
                        double tm = P2.Nokta(mr - ek.A, yon) / ek.Boy, dm = P2.Nokta(mr - ek.A, dik);
                        if (tm < -0.05 || tm > 1.05) continue;
                        double sg = Math.Sign(dm); if (sg == 0) continue;
                        double F(P2 q) => sg * P2.Nokta(q - ek.A, dik) - hat.B / 2;        // ≥ 0: kirişin iç yüzünün basamak tarafı
                        if (kose.All(q => F(q.P) >= -1e-6)) continue;
                        var yeni = new List<(P2 P, bool Uc)>();
                        for (int i = 0; i < kose.Count; i++)
                        {
                            var (a, au) = kose[i]; var (bb, _) = kose[(i + 1) % kose.Count];
                            double fa = F(a), fb = F(bb);
                            if (fa >= 0) yeni.Add((a, au));
                            if ((fa >= 0) != (fb >= 0))
                            {
                                var x = a + (bb - a) * (fa / (fa - fb));
                                yeni.Add((x, fa >= 0));                                      // dışa çıkış noktasından başlayan kenar kiriş yüzünde (uç)
                            }
                        }
                        if (yeni.Count >= 3) kose = yeni;
                    }
                var ust = kose.Select(q => new P3(q.P.X, q.P.Y, b.Kot - m.KaplamaH)).ToArray();   // çelik sac üstü (kaplama altı)
                var kat = b.Beton ? Katmanlar.Beton : KBasamak;
                Cok(kat, ust);
                double dzb = b.Sahanlik ? m.SacT : m.BukumH;
                var alt = kose.Select(q => new P3(q.P.X, q.P.Y, b.Kot - m.KaplamaH - dzb)).ToArray();
                for (int i = 0; i < ust.Length; i++)
                {
                    int j = (i + 1) % ust.Length;
                    if (kose[i].Uc) continue;                                                // kiriş yüzündeki uç: büküm yok
                    E(kat, ust[i], alt[i]); E(kat, ust[j], alt[j]); E(kat, alt[i], alt[j]);
                    Dortgen(ust[i], ust[j], alt[j], alt[i]);
                }
            }
            // kirişler: yan görünüş çokgeninin kiriş genişliğince ötelenmişi (iki yan yüz + kenar şeritleri)
            foreach (var hat in m.Hatlar)
            {
                var d = hat.Eksen.Yon; var nrm = d.Dik * (hat.B / 2); var a0 = hat.Eksen.A;
                foreach (var p in HatCokgenleri(h, hat))
                {
                    P3 K(int i, double s) { var q = a0 + d * p[i].X + nrm * s; return new P3(q.X, q.Y, p[i].Y); }
                    bool Kose(int i)
                    {
                        var a1 = p[(i - 1 + p.Length) % p.Length]; var a2 = p[i]; var a3 = p[(i + 1) % p.Length];
                        double dx1 = a2.X - a1.X, dy1 = a2.Y - a1.Y, dx2 = a3.X - a2.X, dy2 = a3.Y - a2.Y, l1 = Math.Sqrt(dx1 * dx1 + dy1 * dy1), l2 = Math.Sqrt(dx2 * dx2 + dy2 * dy2);
                        return l1 < 1e-6 || l2 < 1e-6 || Math.Abs(dx1 * dy2 - dy1 * dx2) / (l1 * l2) > 0.02;   // yön değişimi 1 dereceden büyük
                    }
                    yuz.Add(Enumerable.Range(0, p.Length).Select(i => K(i, 1)).ToArray());
                    yuz.Add(Enumerable.Range(0, p.Length).Select(i => K(i, -1)).ToArray());
                    for (int i = 0; i < p.Length; i++)
                    {
                        int j = (i + 1) % p.Length;
                        E(KKiris, K(i, 1), K(j, 1)); E(KKiris, K(i, -1), K(j, -1));
                        if (Kose(i)) E(KKiris, K(i, 1), K(i, -1));
                        Dortgen(K(i, 1), K(j, 1), K(j, -1), K(i, -1));
                    }
                }
            }
            // dik prizma: plan merkezi o, eksenler t (yarı a) ve v (yarı b), z0..z1
            void Kutu(Katman kat, P2 o, P2 t, P2 v, double a, double b, double z0, double z1)
            {
                var pl = new[] { o - t * a - v * b, o + t * a - v * b, o + t * a + v * b, o - t * a + v * b };
                var alt = pl.Select(q => new P3(q.X, q.Y, z0)).ToArray(); var ust = pl.Select(q => new P3(q.X, q.Y, z1)).ToArray();
                Cok(kat, ust); Cok(kat, alt);
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; E(kat, alt[i], ust[i]); Dortgen(alt[i], alt[j], ust[j], ust[i]); }
            }
            if (m.TekOmurga)
            {
                double db = m.Limon.B / 2000, dh = m.Limon.H / 1000, gh = m.GuseHmm / 1000;
                void Kama(P2 kok, P2 yon, P2 yan, double zUst, double gl)
                {
                    // kama guse: yükseltme yüzünde h derinliğinde, konsol altında l boyunca (yan: kol doğrultusu, yarı genişlik db)
                    var a = new[] { kok + yan * db, kok - yan * db };
                    P3 Q(P2 p, double l, double dz) { var q = p + yon * l; return new P3(q.X, q.Y, zUst + dz); }
                    double uc = h.GuseUc / 1000;
                    double gk = GuseKok(h, zUst); uc = Math.Min(uc, gk);
                    var t1 = new[] { Q(a[0], 0, 0), Q(a[0], gl, 0), Q(a[0], gl, -uc), Q(a[0], 0, -gk) }; var t2 = new[] { Q(a[1], 0, 0), Q(a[1], gl, 0), Q(a[1], gl, -uc), Q(a[1], 0, -gk) };
                    Cok(Katmanlar.Levha, t1); Cok(Katmanlar.Levha, t2);
                    for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; E(Katmanlar.Levha, t1[i], t2[i]); Dortgen(t1[i], t1[j], t2[j], t2[i]); }
                }
                void Konsollar(P2 p, P2 n, double l1, double l2, double zSac, double zOmurga)
                {
                    if (zSac - zOmurga > 0.005) Kutu(KKiris, p, n, n.Dik, db, dh / 2, zOmurga, zSac);            // kısa yükseltme (omurgadan sac altına)
                    foreach (var (yon, l) in new[] { (n, l1), (n * -1, l2) })
                        if (l > db + 0.15) Kama(p + yon * db, yon, yon.Dik, zSac, h.GuseBoyu(l) / 1000);         // kama guse: sac altında, kökü yükseltme / omurga yan yüzünde
                }
                foreach (var bo in m.Bolgeler.Where(q => !q.Sahanlik && !q.Beton))
                    foreach (var hat in m.Hatlar.Where(x => x.Egimli))
                    {
                        var a1 = (bo.Kose[0] + bo.Kose[3]) * 0.5; var a2 = (bo.Kose[1] + bo.Kose[2]) * 0.5; var orta = new Seg(a1, a2);
                        var k = orta.Kesisim(hat.Eksen, 0.01); if (k == null) continue;
                        var p = orta.Nokta(k.Value.T); var n = orta.Yon; double zt = bo.Kot - m.KaplamaH - m.SacT;
                        double l1 = (1 - k.Value.T) * orta.Boy, l2 = k.Value.T * orta.Boy;
                        double u = hat.Eksen.Yakin(p).T * hat.L, zs = Math.Max(hat.Ust(u, -1), hat.Ust(u, 1));
                        Konsollar(p, n, l1, l2, zt, zs);
                    }
                foreach (var (_, _, p, n, l1, l2, z) in SahanlikKonsollari(h)) Konsollar(p, n, l1, l2, z, z);
            }
            foreach (var k in m.Kolonlar)
            {
                if (k.Bas != null)
                {
                    var (ko, kt, kv) = KolonMerkez(k); var dz = h.Duzen(k.Alt); double tk2 = dz.T / 1000, bk2 = k.K.B / 2000;
                    Kutu(Katmanlar.Levha, ko, kt, kv, dz.B / 2000, dz.L / 2000, k.Alt.P.Z, k.Alt.P.Z + tk2);
                    Kutu(KKolon, ko, kt, kv, bk2, bk2, k.Alt.P.Z + tk2, k.Bas.P.Z - tk2);
                    Kutu(Katmanlar.Levha, ko, kt, kv, dz.B / 2000, dz.L / 2000, k.Bas.P.Z - tk2, k.Bas.P.Z);
                    continue;
                }
                // kolon üstü ve başlık levhası, oturduğu kirişin eğimindedir
                var ku = KolonUstu(h, k); var dd = ku.Ana.Eksen.Yon; var nn = dd.Dik;
                double b = k.K.B / 2000, bl = b + 0.02, kat = Math.Sqrt(1 + ku.Egim * ku.Egim);
                var a = k.Alt.P; double tk = h.Duzen(k.Alt).T / 1000, bk = h.Duzen(k.Alt).B / 2000;
                P3 Kose(double s, double t, double yari, double dz) { var q2 = a.Plan + dd * (s * yari) + nn * (t * yari); return new P3(q2.X, q2.Y, ku.Alt(s * yari) + dz); }
                var isr = new[] { (-1.0, -1.0), (1.0, -1.0), (1.0, 1.0), (-1.0, 1.0) };
                for (int i = 0; i < 4; i++)
                {
                    var (s1, t1) = isr[i]; var (s2, t2) = isr[(i + 1) % 4];
                    var u1 = Kose(s1, t1, b, -tp * kat); var u2 = Kose(s2, t2, b, -tp * kat);
                    var a1 = new P3(u1.X, u1.Y, a.Z + tk); var a2 = new P3(u2.X, u2.Y, a.Z + tk);
                    E(KKolon, a1, u1); E(KKolon, u1, u2); E(KKolon, a1, a2); Dortgen(a1, u1, u2, a2);
                    foreach (double dz in new[] { -tp * kat, 0.0 }) E(Katmanlar.Levha, Kose(s1, t1, bl, dz), Kose(s2, t2, bl, dz));
                }
                yuz.Add(isr.Select(q => Kose(q.Item1, q.Item2, bl, 0)).ToArray());
                var lev = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) };
                Cok(Katmanlar.Levha, lev.Select(q => new P3(a.X + q.Item1 * bk, a.Y + q.Item2 * bk, a.Z + tk)).ToArray());
            }
            foreach (var dg in m.Dugumler.Where(q => q.Mesnet == "Döşeme"))
            {
                double tpd = h.Duzen(dg).T / 1000; var (o, uu, vv, yu, yv) = AyakLevha(h, dg);   // levha: limonluk kirişi boyunca L, enine B
                var ust = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(q => { var pp = o + uu * (q.Item1 * yu) + vv * (q.Item2 * yv); return new P3(pp.X, pp.Y, g.AltKot + tpd); }).ToArray();
                Cok(Katmanlar.Levha, ust);
                for (int i = 0; i < 4; i++) { var u = ust[i]; var u2 = ust[(i + 1) % 4]; var al = new P3(u.X, u.Y, g.AltKot); var al2 = new P3(u2.X, u2.Y, g.AltKot); E(Katmanlar.Levha, u, al); E(Katmanlar.Levha, al, al2); Dortgen(u, u2, al2, al); }
            }

            }
            if (katlar == null) Geo(h, m, g);
            else foreach (var (kh, dz) in katlar)
            {
                int k0 = kenar.Count, y0 = yuz.Count; Geo(kh, kh.M, kh.G);
                P3 Z(P3 q) => new(q.X, q.Y, q.Z + dz);
                for (int i = k0; i < kenar.Count; i++) kenar[i] = (kenar[i].K, Z(kenar[i].A), Z(kenar[i].B), kenar[i].G);
                for (int i = y0; i < yuz.Count; i++) yuz[i] = yuz[i].Select(Z).ToArray();
            }

            // ---- gizli çizgi kaldırma; bakış açısı: taşıyıcı kenarların (kiriş, kolon, basamak) en çok göründüğü açı seçilir (anlaşılır perspektif)
            double Ciz(bool yaz, double adim)
            {
            var yz = new List<((double X, double Y)[] Q, double X0, double Y0, double X1, double Y1, double A, double B, double C)>();
            foreach (var f in yuz)
            {
                if (f.Length < 3) continue;
                var q = f.Select(P).ToArray();
                double alan = 0; for (int i = 0; i < q.Length; i++) { var u = q[i]; var v = q[(i + 1) % q.Length]; alan += u.X * v.Y - v.X * u.Y; }
                if (Math.Abs(alan) < 1e-6) continue;                          // bakana dik (kenardan görünen) yüz örtmez
                // düzlem: derinlik = A·X + B·Y + C (en büyük alanlı üç köşeden)
                int i0 = 0, i1 = 1, i2 = 2; double enA = 0;
                for (int a1 = 0; a1 < q.Length; a1++) for (int a2 = a1 + 1; a2 < q.Length; a2++) for (int a3 = a2 + 1; a3 < q.Length && q.Length <= 12; a3++)
                {
                    double ar = Math.Abs((q[a2].X - q[a1].X) * (q[a3].Y - q[a1].Y) - (q[a3].X - q[a1].X) * (q[a2].Y - q[a1].Y));
                    if (ar > enA) { enA = ar; i0 = a1; i1 = a2; i2 = a3; }
                }
                if (q.Length > 12) { i0 = 0; i1 = q.Length / 3; i2 = 2 * q.Length / 3; enA = Math.Abs((q[i1].X - q[i0].X) * (q[i2].Y - q[i0].Y) - (q[i2].X - q[i0].X) * (q[i1].Y - q[i0].Y)); }
                if (enA < 1e-9) continue;
                double d0 = Der(f[i0]), d1 = Der(f[i1]), d2 = Der(f[i2]);
                double x0 = q[i0].X, y0 = q[i0].Y, x1 = q[i1].X - x0, y1 = q[i1].Y - y0, x2 = q[i2].X - x0, y2 = q[i2].Y - y0, det = x1 * y2 - x2 * y1;
                double A = ((d1 - d0) * y2 - (d2 - d0) * y1) / det, B = ((d2 - d0) * x1 - (d1 - d0) * x2) / det, C = d0 - A * x0 - B * y0;
                yz.Add((q, q.Min(v => v.X), q.Min(v => v.Y), q.Max(v => v.X), q.Max(v => v.Y), A, B, C));
            }
            bool Icinde((double X, double Y)[] q, double x, double y)
            {
                bool ic = false;
                for (int i = 0, j = q.Length - 1; i < q.Length; j = i++)
                    if ((q[i].Y > y) != (q[j].Y > y) && x < (q[j].X - q[i].X) * (y - q[i].Y) / (q[j].Y - q[i].Y) + q[i].X) ic = !ic;
                return ic;
            }
            bool Gorunur(double x, double y, double der)
            {
                foreach (var f in yz)
                {
                    if (x < f.X0 || x > f.X1 || y < f.Y0 || y > f.Y1) continue;
                    if (f.A * x + f.B * y + f.C <= der + 0.004) continue;    // yüz noktanın arkasında ya da üzerinde
                    if (Icinde(f.Q, x, y)) return false;
                }
                return true;
            }
            double toplam = 0, gorunen = 0; var kolG = new Dictionary<int, double>();
            foreach (var (k, a, b, gk) in kenar)
            {
                var pa = P(a); var pb = P(b);
                double ls = Math.Sqrt((pb.X - pa.X) * (pb.X - pa.X) + (pb.Y - pa.Y) * (pb.Y - pa.Y));
                if (ls < 1e-6) continue;
                bool onemli = k == KKiris || k == KKolon || k == KBasamak;
                if (!yaz && !onemli) continue;
                int n = Math.Max(2, (int)Math.Ceiling(ls / adim));
                if (onemli) toplam += ls;
                double da = Der(a), db = Der(b), bas = -1;
                for (int i = 0; i <= n; i++)
                {
                    double t = (double)i / n, x = pa.X + (pb.X - pa.X) * t, y = pa.Y + (pb.Y - pa.Y) * t;
                    bool gor = Gorunur(x, y, da + (db - da) * t);
                    if (gor && bas < 0) bas = t;
                    if ((!gor || i == n) && bas >= 0)
                    {
                        double t1 = gor ? t : (double)(i - 1) / n;   // son görünen örnek
                        if (t1 > bas) { if (yaz) c.Cizgi(k, pa.X + (pb.X - pa.X) * bas, pa.Y + (pb.Y - pa.Y) * bas, pa.X + (pb.X - pa.X) * t1, pa.Y + (pb.Y - pa.Y) * t1); if (onemli) gorunen += (t1 - bas) * ls; if (gk >= 0) kolG[gk] = kolG.GetValueOrDefault(gk) + (t1 - bas) * ls; }
                        bas = -1;
                    }
                }
            }
            // puan: görünen taşıyıcı kenar oranı (kiriş, kolon, basamak); örtülme az = anlaşılır
            return toplam > 0 ? gorunen / toplam : 0;
            }
            // aday açılar: yatayda 15° adımla çevre, düşeyde 25–40°; puan = görünen taşıyıcı kenar oranı (yüksek bakışa küçük ceza)
            {
                double enAz = 30, enEl = 25;
                if (gorunus)
                {
                    // genel görünüş (yandan, perspektifsiz): ekran yatayı ilk kolun çıkış doğrultusunda; iki yandan hangisi taşıyıcıları daha çok gösteriyorsa
                    var r0 = m.Rihtlar.Count > 0 ? m.Rihtlar[0].Cizgi.Yon.Dik : ileri;
                    double azF = Math.Atan2(-P2.Nokta(r0, sol), P2.Nokta(r0, ileri)) * 180 / Math.PI, enP = double.MinValue;
                    foreach (double azD in new[] { azF, azF + 180 }) { Aci(azD, 0); double pn = Ciz(false, 0.05); if (pn > enP + 1e-9) { enP = pn; enAz = azD; enEl = 0; } }
                }
                else if (katlar != null && _sonAci is (double az0, double el0)) { enAz = az0; enEl = el0; }   // genel görünüş tek kattaki açıyla (aynı yönden okunur)
                else
                {
                    double enP = double.MinValue;
                    foreach (double elD in new[] { 25.0, 32, 40 })
                        for (double azD = 0; azD < 360; azD += 15)
                        {
                            Aci(azD, elD);
                            double puan = Ciz(false, 0.05) - 0.004 * (elD - 25) - (Math.Abs(Math.Sin(azD * Math.PI / 180)) < 0.2 || Math.Abs(Math.Cos(azD * Math.PI / 180)) < 0.2 ? 0.03 : 0);   // tam cepheden bakış derinliği kaybettirir
                            if (puan > enP + 1e-9) { enP = puan; enAz = azD; enEl = elD; }
                        }
                    if (katlar == null) _sonAci = (enAz, enEl);
                }
                Aci(enAz, enEl);
                Ciz(true, 0.01);
            }
            // kotlar (bitmiş döşeme / sahanlık): başlangıç, her kat sahanlığı ve ara sahanlıklar
            {
                var tipM = katlar != null ? katlar[^1].H.M : m; int nKat = katlar?.Count ?? 1; double kh = g.KatYuksekligi;
                var ustS = tipM.Bolgeler.FirstOrDefault(b => b.Ad == "Üst sahanlık") ?? tipM.Bolgeler.Where(b => b.Sahanlik).OrderByDescending(b => b.Kot).FirstOrDefault();
                var araS = tipM.Bolgeler.Where(b => b.Sahanlik && !b.Beton && b.Ad != "Üst sahanlık" && b.Ad != "Alt sahanlık" && b.Kot > g.AltKot + 0.05 && b.Kot < g.AltKot + kh - 0.05)
                    .GroupBy(b => Math.Round(b.Kot, 3)).Select(q => q.OrderByDescending(b => b.Alan).First()).ToList();
                var kl = new List<(P3 Q, double Kot)> { (new P3(yolN[0].X, yolN[0].Y, g.AltKot), g.AltKot) };
                for (int i = 0; i < nKat; i++)
                {
                    foreach (var a in araS) kl.Add((new P3(a.Merkez.X, a.Merkez.Y, a.Kot + i * kh), a.Kot + i * kh));
                    if (ustS != null) kl.Add((new P3(ustS.Merkez.X, ustS.Merkez.Y, g.AltKot + (i + 1) * kh), g.AltKot + (i + 1) * kh));
                }
                if (gorunus)
                {
                    // kat döşeme hizaları (betonarme, kesik) ve en altta zemin / temel çizgisi
                    var sb = c.Sinir(); double x0 = sb.X0 / c.S - 0.6, x1 = sb.X1 / c.S + 0.6;
                    for (int i = 0; i <= nKat; i++)
                    {
                        double y = P(new P3(yolN[0].X, yolN[0].Y, g.AltKot + i * kh)).Y;
                        if (i == 0) { c.Cizgi(Katmanlar.Beton, x0, y, x1, y); for (double xh = x0; xh < x1 - 0.1; xh += 0.25) c.Cizgi(Katmanlar.Beton, xh, y, xh + 0.12, y - 0.12); }
                        else c.Kesikli(Katmanlar.Beton, x0, y, x1, y);
                        c.Yazi(Katmanlar.Yazi, x1 + 0.05, y + 0.03, 8, i == 0 ? (h.Zemin?.IlkBaslangic ?? g.Baslangic) == Baslangic.TemelUstu ? "temel üstü" : "döşeme üstü" : $"{i}. kat döşemesi", 0, 0);
                    }
                }
                for (int i = 0; i < kl.Count; i++) { var s = P(kl[i].Q); KotIsareti(c, s.X - (i == 0 ? 0.35 : 0), s.Y + 0.03, kl[i].Kot, i != 0); }
            }

            if (katlar == null)
            {
            // ---- kesit etiketleri (sembolik): kirişler, basamak, sahanlık, mesnet levhaları
            var sinir = c.Sinir(); double mx = (sinir.X0 + sinir.X1) / 2 / c.S, my = (sinir.Y0 + sinir.Y1) / 2 / c.S;
            var kutular = new List<(double X0, double Y0, double X1, double Y1)>();
            void Etk(P3 q, string metin, double uzak = 0.9)
            {
                // yazı merkezden dışa doğru, sağ / sol yana; başka etiketle çakışırsa aynı yönde kaydırılır
                var s = P(q); double dx = s.X - mx, dy = s.Y - my, l = Math.Sqrt(dx * dx + dy * dy); if (l < 1e-6) { dx = 0; dy = 1; l = 1; }
                double tx = s.X + dx / l * uzak, ty = s.Y + dy / l * uzak + 0.15;
                double w = metin.Length * 9 * 0.62 / c.S, hh = 9 * 1.5 / c.S; bool sag = tx >= s.X;
                (double, double, double, double) Kutu(double y) => (sag ? tx : tx - w, y - 0.02, sag ? tx + w : tx, y + hh);
                double adim = (dy >= 0 ? 1 : -1) * hh * 1.3;
                for (int i = 0; i < 40 && kutular.Any(k => { var (a0, b0, a1, b1) = Kutu(ty); return a0 < k.X1 && a1 > k.X0 && b0 < k.Y1 && b1 > k.Y0; }); i++) ty += adim;
                kutular.Add(Kutu(ty));
                c.Etiket(s.X, s.Y, tx, ty, metin, 9);
            }
            foreach (var hat in m.Hatlar)
            {
                double um = hat.L * (hat.Egimli ? 0.3 : 0.5); var om = hat.Eksen.Nokta(um / hat.L) + hat.Eksen.Yon.Dik * (hat.B / 2);
                Etk(new P3(om.X, om.Y, hat.Ust(um, 1)), $"{hat.Ad} – {(hat.Egimli ? "limonluk kirişi" : "sahanlık kirişi")} {hat.K.Ad}");
            }
            var bas0 = m.Bolgeler.FirstOrDefault(b => !b.Sahanlik && !b.Beton);
            if (bas0 != null)
                Etk(new P3(bas0.Merkez.X, bas0.Merkez.Y, bas0.Kot), g.BasamakTipi == BasamakTipi.BukmeSac
                    ? $"Basamak: bükme sac t = {g.BasamakSacT:0}" + (string.IsNullOrWhiteSpace(g.BasamakDestekProfil) ? "" : $" + {(g.BasamakDestekCift ? "2 × " : "")}{g.BasamakDestekProfil}")
                    : "Basamak: hazır basamak", 1.1);
            var sah = m.Bolgeler.FirstOrDefault(b => b.Sahanlik && b.Alan > 0.3);
            if (sah != null) Etk(new P3(sah.Merkez.X, sah.Merkez.Y, sah.Kot), $"Sahanlık sacı t = {g.BasamakSacT:0}", 1.1);
            foreach (var gr in h.MesnetGruplari)
            {
                var dg = gr.Dugumler[0];
                var q = gr.Tur == "Döşeme" ? new P3(dg.P.X, dg.P.Y, g.AltKot) : dg.P;
                string ad = gr.Tur switch { "Kolon ayağı" => "Taban levhası", "Betonarme" => "Alın levhası", _ => "Ayak levhası" };
                Etk(q, $"{string.Join(", ", gr.Dugumler.Select(x => x.Ad))}: {ad} {gr.A.Levha}, {gr.A.Adet} M{gr.A.D:0}", 0.8);
            }
            foreach (var k in m.Kolonlar) Etk(k.Alt.P + new P3(0, 0, 0.5), $"{k.Ad} – kolon {k.K.Ad}", 0.7);
            }

            var sn = c.Sinir();
            c.Ox = 0; c.Oy = 0; c.S = 1;
            c.Baslik((sn.X0 + sn.X1) / 2, sn.Y0 - 45, katlar == null ? "AKSONOMETRİK GÖRÜNÜŞ" : gorunus ? $"GENEL GÖRÜNÜŞ ({katlar.Count} KAT)" : $"GENEL AKSONOMETRİK GÖRÜNÜŞ ({katlar.Count} KAT)", katlar == null ? "1:25" : "1:50", 20, Katmanlar.Baslik);
            return c;
        }

        // ------------------------------------------------------------------ detaylar (1:10; ölçüler mm)
        /// <summary>Basamak ayağı profilinin kol doğrultusundaki genişliği ve dik doğrultudaki boyu (m).</summary>
        internal static (double B, double H) AyakBoyut(MerdivenGirdi g)
        {
            // iki ayaklı düzende profilin dar kenarı kol doğrultusundadır; tek profilde geniş kenarı (ör. 200x60: 200 mm basamak altında)
            (double Dar, double Genis) o = (0.04, 0.06);
            var k = Kesit.Bul(g.BasamakAyagiProfil);
            string s = (g.BasamakAyagiProfil ?? "").ToUpperInvariant().Replace(" ", "");
            if (k != null) o = (Math.Min(k.B, k.H) / 1000, Math.Max(k.B, k.H) / 1000);
            else if (s.StartsWith("IPE") && double.TryParse(s[3..], out var hh)) o = (Math.Round(hh * 0.55 + 2) / 1000, hh / 1000);
            return g.BasamakAyagiTek ? (o.Genis, o.Dar) : (o.Dar, o.Genis);
        }

        /// <summary>Basamak ayaklarının basamak ön kenarından uzaklıkları (m): tek profilde ortada, iki ayakta uçlardan 5 cm içeride.</summary>
        /// <summary>Basamak altı destek profilinin genişliği ve yüksekliği (m); yoksa (0, 0).</summary>
        /// <summary>Destek profili eksen konumları basamak kenarından (m): tek profil ortada; çift profil iki yanda, bükümlerin hemen içinde.</summary>
        internal static double[] DestekKonum(MerdivenGirdi g, double b, double dsB, double tS)
        {
            if (!g.BasamakDestekCift) return new[] { b / 2 };
            double o = tS + 0.010 + dsB / 2;
            return new[] { o, b - o };
        }

        /// <summary>
        /// Tek omurga: sahanlıklarda omurgadan (limonluk kirişinin yatay parçaları) iki yana çıkan guseli konsol (destek) profilleri:
        /// hat, eksen konumu u, plan noktası, sol yön (eksenin solu), sol / sağ konsol boyu (m), profil alt kotu (omurga üstü).
        /// </summary>
        internal static List<(Hat Hat, double U, P2 P, P2 N, double L1, double L2, double Z)> SahanlikKonsollari(MerdivenHesap h)
        {
            var m = h.M; var r = new List<(Hat, double, P2, P2, double, double, double)>();
            if (!m.TekOmurga) return r;
            double ar = Math.Max(0.20, h.G.SahanlikKonsolAraligi), lc = Math.Max(0.2, h.BasamakAciklik().Konsol);
            var sah = m.Bolgeler.Where(b => b.Sahanlik).ToList();
            double Uzan(P2 p, P2 n) { double s = 0; while (s < lc && sah.Any(b => b.Icinde(p + n * (s + 0.02)))) s += 0.02; return Math.Min(s, lc); }
            // iki omurgalı sahanlık: guseler hizalı, yalnız dış yanda (aradaki düz bağ kirişi modelde ayrı kiriştir)
            foreach (var (ki, p, dis) in m.TekKonsol)
            {
                var hat = m.Hatlar[ki]; double u = hat.Eksen.Yakin(p).T * hat.L, l1 = Uzan(p, dis);
                if (l1 < 0.10) continue;
                r.Add((hat, u, p, dis, l1, 0, Math.Max(hat.Ust(u, -1), hat.Ust(u, 1))));
            }
            // hizalı (iki omurgalı) guseleri olmayan sahanlık aralıkları: tek omurga yerleşimi (iki yana)
            foreach (var hat in m.Hatlar.Where(x => x.Egimli))
            {
                var sinir = hat.Kiriklar.Concat(hat.Kollar.SelectMany(f => new[] { f.UA, f.UB })).Where(x => x >= 0 && x <= hat.L).Distinct().OrderBy(x => x).ToList();
                var aral = new List<(double A, double B)>();
                for (int i = 0; i + 1 < sinir.Count; i++)
                {
                    double a = sinir[i], b = sinir[i + 1], um = (a + b) / 2;
                    if (b - a < 0.003 || hat.Kollar.Any(f => f.Yon * (um - f.UA) > 0 && f.Yon * (um - f.UA) < f.Kosu)) continue;
                    var pm = hat.Eksen.Nokta(Math.Clamp(um / hat.L, 0, 1));                               // planda sahanlık alanında (omurga kırığa kadar eğik olabilir)
                    if (!sah.Any(q => q.Icinde(pm)) || m.Bolgeler.Any(q => !q.Sahanlik && !q.Beton && q.Icinde(pm))) continue;
                    if (aral.Count > 0 && Math.Abs(aral[^1].B - a) < 1e-6) aral[^1] = (aral[^1].A, b); else aral.Add((a, b));
                }
                foreach (var (a, b) in aral)
                {
                    if (m.TekKonsol.Any(q => q.Kiris == hat.No && hat.Eksen.Yakin(q.P).T * hat.L > a - 0.05 && hat.Eksen.Yakin(q.P).T * hat.L < b + 0.05)) continue;
                    double a0 = a + 0.15, b0 = b - 0.15;
                    var us = new List<double>();
                    if (b0 - a0 < 0.05) { if (b - a > 0.25) us.Add((a + b) / 2); }
                    else { int n = (int)Math.Ceiling((b0 - a0) / ar) + 1; for (int i = 0; i < n; i++) us.Add(a0 + i * (b0 - a0) / (n - 1)); }
                    foreach (double u in us)
                    {
                        var p = hat.Eksen.Nokta(u / hat.L); var nrm = hat.Eksen.Yon.Dik;
                        // betonarme yüze düz kiriş uzanan yanda guse yok
                        bool Yuz(P2 d) => m.TekYuzKiris.Any(q => q.Kiris == hat.No && P2.Nokta(q.Dis, d) > 0.9 && hat.Eksen.Yakin(q.P).T * hat.L > a - 0.05 && hat.Eksen.Yakin(q.P).T * hat.L < b + 0.05);
                        double l1 = Yuz(nrm) ? 0 : Uzan(p, nrm), l2 = Yuz(nrm * -1) ? 0 : Uzan(p, nrm * -1);
                        if (l1 < 0.10 && l2 >= 0.10) { nrm = nrm * -1; (l1, l2) = (l2, 0); }
                        if (l1 + l2 < 0.10) continue;
                        r.Add((hat, u, p, nrm, l1, l2, hat.Ust(u, 1)));
                    }
                }
            }
            return r;
        }

        /// <summary>Kiriş üstü kolonun (kaydırılmış) plan merkezi ve levha eksenleri: v = bant normali (levha L, kiriş enine), t = kiriş boyunca (levha B).</summary>
        internal static (P2 O, P2 T, P2 V) KolonMerkez(KolonB k)
        {
            if (k.Bant == null) return (k.P, new P2(1, 0), new P2(0, 1));
            var v = k.Bant.Normal; return (k.P + v * k.Kayma, v.Dik, v);
        }

        internal static (double B, double H) DestekBoyut(MerdivenGirdi g)
        {
            var dp = string.IsNullOrWhiteSpace(g.BasamakDestekProfil) ? null : Profiller.Bul(g.BasamakDestekProfil);
            return dp == null ? (0, 0) : (dp.B / 1000, dp.H / 1000);
        }

        /// <summary>Köşebent kol boyu (mm): "L50x50x5" → 50.</summary>
        internal static double KosebentKol(MerdivenGirdi g)
        {
            var p = (g.BasamakKosebent ?? "L50x50x5").ToUpperInvariant().TrimStart('L').Split('X', '*');
            return p.Length > 0 && double.TryParse(p[0], System.Globalization.NumberStyles.Float, Inv, out var v) ? v : 50;
        }

        internal static double[] AyakKonum(MerdivenGirdi g, double b, double ayB) =>
            g.BasamakAyagiTek ? new[] { b / 2 } : new[] { 0.05 + ayB / 2, b - 0.05 - ayB / 2 };

        /// <summary>Basamağın yandan (kol doğrultusunda) kesiti: x0 ön kenar, x1 arka kenar, zt üst kot.</summary>
        /// <summary>Kama guse kök derinliği (m), sac altı kotu zSacAlt (m) için: döşeme / temel üstünden başlayan merdivende ilk basamakların gusesi
        /// beton üstünde kesilir ve oraya oturur (döşemeye girmez).</summary>
        internal static double GuseKok(MerdivenHesap h, double zSacAlt)
        {
            double gh = h.M.GuseHmm / 1000;
            return h.G.Baslangic == Baslangic.KatArasi ? gh : Math.Min(gh, Math.Max(0.02, zSacAlt - h.G.AltKot));
        }

        internal static (double X, double Y)[] BasamakKesiti(double x0, double x1, double zt, double t, double hb, int nb)
        {
            double s = Math.Sign(x1 - x0);
            var dis = new List<(double, double)>(); var ic = new List<(double, double)>();
            if (nb >= 1) { dis.Add((x0, zt - hb)); ic.Add((x0 + s * t, zt - hb)); }
            dis.Add((x0, zt)); ic.Add((nb >= 1 ? x0 + s * t : x0, zt - t));
            dis.Add((x1, zt)); ic.Add((nb >= 2 ? x1 - s * t : x1, zt - t));
            if (nb >= 2) { dis.Add((x1, zt - hb)); ic.Add((x1 - s * t, zt - hb)); }
            return dis.Concat(Enumerable.Reverse(ic)).ToArray();
        }

        /// <summary>Kaynak simgesi: dolu üçgen (CIZGI katmanı), boyu çizim biriminde 9.</summary>
        private static void KaynakSimgesi(Cizim c, double x, double y, double yon = 1)
        {
            double k = 9 / c.S;
            c.Dolu(Katmanlar.Kaynak, (x, y), (x + yon * k, y), (x, y + k));
        }

        private static Cizim Detaylar(MerdivenHesap h, List<Cizim> liste = null)
        {
            var m = h.M; var g = h.G;
            var detList = new List<Cizim>();
            void Ekle(Cizim c, string baslik, string olcek = "1:10")
            {
                var sn = c.Sinir();
                c.Ox = 0; c.Oy = 0; c.S = 1;
                c.Baslik((sn.X0 + sn.X1) / 2, sn.Y0 - 40, baslik, olcek, 16, Katmanlar.Baslik);
                detList.Add(c);
            }
            // levha + ankraj düzeni mesnet türüne göre (program seçer): bp × bl levha, s × sy aralıklı 2 × ny ankraj
            double bp = 0, bl = 0, tp = 0, s = 0, sy = 0, d = 0, hef = 0, d0 = 0, kn = 0, ky0 = 0; int ny = 2, nx = 2; double[] sut = { }; string ankraj = "", delik = "", levha = "";
            var harc = KimyasalHarclar.Bul(g.KimyasalHarc);
            void Sec(AnkrajDuzeni z)
            {
                bp = z.B / 1000; bl = z.L / 1000; tp = z.T / 1000; s = z.Sx / 1000; sy = z.Sy / 1000; ny = z.Ny; nx = z.Nx; ky0 = z.KenarY0 / 1000; sut = z.Sutunlar.Select(v => v / 1000).ToArray(); d = z.D / 1000; hef = z.Hef / 1000; d0 = d + 0.002; kn = z.Kenar / 1000;
                ankraj = $"{z.Adet} M{z.D:0} ({g.AnkrajSinifi}) kimyasal ankraj, hef = {z.Hef:0}"; delik = $"Delik Ø{z.D + 2:0}"; levha = z.Levha;
            }
            double[] Siralar() => Enumerable.Range(0, ny).Select(i => bl / 2 - ky0 - i * sy).OrderBy(v => v).ToArray();   // levha ortasından; üst kenardan ky0
            bool sac = g.BasamakTipi == BasamakTipi.BukmeSac; int nb = sac ? Math.Clamp(g.BasamakBukumSayisi, 0, 2) : 0;
            double tS = m.SacT, hb = nb > 0 ? m.BukumH : tS;
            bool ustte = g.BasamakYeri == BasamakYeri.LimonUstunde;
            var (ayB, ayH) = AyakBoyut(g); var (dsB, dsH) = DestekBoyut(g);

            // 1) kolon ayağı: kesit + levha planı
            foreach (var grK in h.MesnetGruplari.Where(q => q.Tur == "Kolon ayağı"))
            {
                Sec(grK.A); var kolK = grK.Profil; var dK = grK.Dugumler[0];
                var c = new Cizim { S = S10 };
                double kb = kolK.B / 1000, kt = kolK.Tw / 1000;
                c.Cizgi(Katmanlar.Beton, -bp / 2 - 0.12, 0, bp / 2 + 0.12, 0);
                c.Dikdortgen(Katmanlar.Levha, -bp / 2, 0, bp / 2, tp);
                c.Cizgi(Katmanlar.Kolon, -kb / 2, tp, -kb / 2, tp + 0.30); c.Cizgi(Katmanlar.Kolon, kb / 2, tp, kb / 2, tp + 0.30);
                c.Kesikli(Katmanlar.Gizli, -kb / 2 + kt, tp, -kb / 2 + kt, tp + 0.30); c.Kesikli(Katmanlar.Gizli, kb / 2 - kt, tp, kb / 2 - kt, tp + 0.30);
                c.Coklu(Katmanlar.Kolon, false, (-kb / 2, tp + 0.30), (-kb / 6, tp + 0.315), (kb / 6, tp + 0.285), (kb / 2, tp + 0.30));
                foreach (double xa in sut)
                {
                    c.Kesikli(Katmanlar.Gizli, xa - d0 / 2, 0, xa - d0 / 2, -hef - 0.005); c.Kesikli(Katmanlar.Gizli, xa + d0 / 2, 0, xa + d0 / 2, -hef - 0.005);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d / 2, -hef, xa + d / 2, tp + 0.022);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d * 1.1, tp, xa + d * 1.1, tp + 0.003);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d * 0.85, tp + 0.003, xa + d * 0.85, tp + 0.003 + d * 0.8);
                }
                KaynakSimgesi(c, kb / 2, tp); KaynakSimgesi(c, -kb / 2, tp, -1);
                c.Etiket(sut[^1] + d / 2, -hef * 0.6, bp / 2 + 0.14, -hef * 0.6, ankraj, 9);
                c.Etiket(bp / 2 - 0.01, tp / 2, bp / 2 + 0.14, tp + 0.08, levha, 9);
                c.Etiket(kb / 2, tp + 0.20, bp / 2 + 0.14, tp + 0.20, $"{kolK.Ad}  (çevre köşe kaynağı a = {N(h.KaynakMesnet(dK), 1)})", 9);
                Olc(c, -bp / 2 - 0.02, -hef, -bp / 2 - 0.02, 0, 0.08);
                double oy = tp + 0.30 + 0.28 + bl / 2;
                c.Dikdortgen(Katmanlar.Levha, -bp / 2, oy - bl / 2, bp / 2, oy + bl / 2);
                c.Dikdortgen(Katmanlar.Kolon, -kb / 2, oy - kb / 2, kb / 2, oy + kb / 2);
                c.Dikdortgen(Katmanlar.Kolon, -kb / 2 + kt, oy - kb / 2 + kt, kb / 2 - kt, oy + kb / 2 - kt);
                foreach (double xa in sut) foreach (double ya in Siralar()) c.Daire(Katmanlar.Ankraj, xa, oy + ya, d0 / 2);
                Olc(c, -bp / 2, oy + bl / 2, bp / 2, oy + bl / 2, 0.14);
                { var xs = new List<double> { -bp / 2 }; xs.AddRange(sut); xs.Add(bp / 2); for (int i = 0; i + 1 < xs.Count; i++) Olc(c, xs[i], oy + bl / 2, xs[i + 1], oy + bl / 2, 0.06); }
                { var ys = new List<double> { -bl / 2 }; ys.AddRange(Siralar()); ys.Add(bl / 2); for (int i = 0; i + 1 < ys.Count; i++) Olc(c, bp / 2, oy + ys[i], bp / 2, oy + ys[i + 1], -0.06); }
                c.Etiket(sut[0], oy + Siralar()[0], -bp / 2 - 0.14, oy - bl / 2 - 0.06, $"{nx * ny} " + delik, 9);
                Ekle(c, $"KOLON AYAĞI DETAYI ({string.Join(", ", grK.Dugumler.Select(q => q.Ad))})");
            }

            // 2) betonarme mesnedi: limonun gerçek eğimi ve kotuyla
            foreach (var grB in h.MesnetGruplari.Where(q => q.Tur == "Betonarme"))
            {
                var ustDugum = grB.Dugumler[0]; var limB = grB.Profil;
                Sec(grB.A);
                var c = new Cizim { S = S10 };
                var (bkB, bkH) = m.A.BetonKirisBoyut();
                var hat = m.Hatlar.First(x => x.Ana[0].D == ustDugum || x.Ana[^1].D == ustDugum);
                bool basta = hat.Ana[0].D == ustDugum; double uc = basta ? 0 : hat.L, ic = basta ? 1 : -1;
                double kat = m.MesnetKotu(ustDugum.P.Plan), lh = hat.H;
                double zUc = hat.Ust(uc, (int)ic) - kat, zIc = hat.Ust(uc + ic * 0.03, (int)ic) - kat, egim = (zIc - zUc) / 0.03;   // mesnet ucundaki parçanın eğimi (uçtan 3 cm içeriden)
                double cUst = h.UstAnkrajDerinligi(ustDugum);
                // beton kiriş (x ≥ 0), kat kotu z = 0
                c.Dikdortgen(Katmanlar.Beton, 0, -bkH, bkB, 0);
                c.Yazi(Katmanlar.Yazi, bkB / 2, -bkH + 0.06, 9, string.IsNullOrWhiteSpace(m.A.BetonKirisAdi) ? "B.A. KİRİŞ" : m.A.BetonKirisAdi, 0, 1, true);
                double zAlt = -cUst - (ny - 1) * sy, pz1 = -h.AlinUstDerinligi(ustDugum), pz0 = pz1 - bl;   // levha üstü kiriş üstünü aşmaz
                c.Dikdortgen(Katmanlar.Levha, -tp, pz0, 0, pz1);
                // limon: üst çizgi uçtan içe doğru; alt çizgi paralel; uçta düşey kesim, diğer uçta kırık çizgi
                double lx = 0.50;
                var ustC = new[] { (X: -tp - lx - 0.2, Y: zUc + egim * (lx + 0.2)), (X: -tp + 0.2, Y: zUc - egim * 0.2) };
                var altC = Kaydir(ustC, -lh);
                var bant = Kirp(Kirp(ustC.Concat(altC.Reverse()).ToArray(), -1, 0, tp), 1, 0, -tp - lx);
                c.Coklu(Katmanlar.Mertek, true, bant);
                KaynakSimgesi(c, -tp, zUc, -1);
                foreach (double za in Enumerable.Range(0, ny).Select(i => -cUst - i * sy))
                {
                    c.Kesikli(Katmanlar.Gizli, 0, za - d0 / 2, hef + 0.005, za - d0 / 2); c.Kesikli(Katmanlar.Gizli, 0, za + d0 / 2, hef + 0.005, za + d0 / 2);
                    c.Dikdortgen(Katmanlar.Ankraj, -tp - 0.022, za - d / 2, hef, za + d / 2);
                    c.Dikdortgen(Katmanlar.Ankraj, -tp - 0.003, za - d * 1.1, -tp, za + d * 1.1);
                    c.Dikdortgen(Katmanlar.Ankraj, -tp - 0.003 - d * 0.8, za - d * 0.85, -tp - 0.003, za + d * 0.85);
                }
                // üst sahanlık sacı / son basamak ve kat kotu
                c.Dikdortgen(KBasamak, -tp - lx, -tS - m.KaplamaH, 0, -m.KaplamaH);   // üst sahanlık / son basamak sacı (kaplama altında)
                if (m.KaplamaH > 0) c.Cizgi(Katmanlar.Mimari, -tp - lx, 0, 0, 0);
                KotIsareti(c, -tp - lx - 0.10, 0, g.AltKot + g.KatYuksekligi, false);
                { var zs = new List<double> { 0 }; zs.AddRange(Enumerable.Range(0, ny).Select(i => -cUst - i * sy)); zs.Add(-bkH); for (int i = 0; i + 1 < zs.Count; i++) Olc(c, bkB + 0.02, zs[i], bkB + 0.02, zs[i + 1], -0.08); }
                Olc(c, 0, -bkH - 0.02, hef, -bkH - 0.02, -0.06); Olc(c, 0, -bkH - 0.02, bkB, -bkH - 0.02, -0.14);
                Olc(c, -tp - 0.05, pz0, -tp - 0.05, pz1, 0.06 + lx);
                c.Etiket(hef * 0.7, zAlt - d / 2, bkB + 0.30, zAlt - 0.14, ankraj + "; " + delik.ToLower(Tr) + $", derinlik {hef * 1000 + 5:0}", 9);
                c.Etiket(-tp / 2, pz0 + 0.01, -0.30, pz0 - 0.10, "Alın levhası " + levha, 9);
                double xm = -tp - lx * 0.6, zm = zUc + egim * (lx * 0.6) - lh / 2;
                c.Etiket(xm, zm, -tp - lx - 0.05, zm - lh - 0.12, $"Limonluk kirişi {limB.Ad}, eğim {N(Math.Abs(Math.Atan(egim)) * 180 / Math.PI, 1)}°; levhaya çevre köşe kaynağı a = {N(h.KaynakMesnet(ustDugum), 1)}", 9);
                Ekle(c, $"BETONARME KİRİŞ MESNEDİ DETAYI ({string.Join(", ", grB.Dugumler.Select(q => q.Ad))})");
            }

            // 2b) levha ve ankraj yerleşimi: alın levhası ön görünüşü (kiriş yüzünden) ve limon ayağı levhası planı — delikler, aralıklar, profil izi
            foreach (var grL in h.MesnetGruplari.Where(q => q.Tur == "Betonarme"))
            {
                string tur = grL.Tur, baslik2 = tur == "Betonarme" ? "ALIN LEVHASI ANKRAJ YERLEŞİMİ" : "LİMON AYAĞI LEVHASI ANKRAJ YERLEŞİMİ";
                var dg = grL.Dugumler[0]; var limL = grL.Profil;
                var z = grL.A; Sec(z);
                var c = new Cizim { S = S10 };
                double pb = limL.B / 1000, ph = limL.H / 1000, pt = limL.Tw / 1000;
                double y0, y1, yp;                                                  // levha alt / üst, profil merkezi
                var ys = new List<double>();
                if (tur == "Betonarme")
                {
                    var hat = m.Hatlar.First(x => x.Ana[0].D == dg || x.Ana[^1].D == dg);
                    bool basta = hat.Ana[0].D == dg; double uc = basta ? 0 : hat.L;
                    double kat = m.MesnetKotu(dg.P.Plan), zUc = hat.Ust(uc, basta ? 1 : -1) - kat;
                    y1 = -h.AlinUstDerinligi(dg); y0 = y1 - bl; yp = zUc - ph / 2;
                    double cu = h.UstAnkrajDerinligi(dg);
                    ys.AddRange(Enumerable.Range(0, ny).Select(i => -cu - i * sy));
                    var (bkB2, bkH2) = m.A.BetonKirisBoyut();
                    c.Kesikli(Katmanlar.Beton, -bp / 2 - 0.15, 0, bp / 2 + 0.15, 0); c.Kesikli(Katmanlar.Beton, -bp / 2 - 0.15, -bkH2, bp / 2 + 0.15, -bkH2);
                    c.Yazi(Katmanlar.Yazi, -bp / 2 - 0.15, 0.02, 8, "kiriş üstü", 0, 0);
                    c.Yazi(Katmanlar.Yazi, -bp / 2 - 0.15, -bkH2 + 0.02, 8, "kiriş altı", 0, 0);
                    Olc(c, bp / 2 + 0.02, 0, bp / 2 + 0.02, y1, -0.20);
                }
                else
                {
                    y1 = bl / 2; y0 = -bl / 2; yp = 0;
                    ys.AddRange(Siralar());
                }
                c.Dikdortgen(Katmanlar.Levha, -bp / 2, y0, bp / 2, y1);
                // profil izi (kutu: dış + iç çizgi)
                c.Dikdortgen(Katmanlar.Mertek, -pb / 2, yp - ph / 2, pb / 2, yp + ph / 2);
                if (limL.Tur == KesitTuru.Kutu) c.Kesikli(Katmanlar.Gizli, -pb / 2 + pt, yp - ph / 2 + pt, -pb / 2 + pt, yp + ph / 2 - pt);
                if (limL.Tur == KesitTuru.Kutu) c.Kesikli(Katmanlar.Gizli, pb / 2 - pt, yp - ph / 2 + pt, pb / 2 - pt, yp + ph / 2 - pt);
                foreach (double xa in sut) foreach (double ya in ys) { c.Daire(Katmanlar.Ankraj, xa, ya, d0 / 2); c.Cizgi(Katmanlar.Ankraj, xa - d0, ya, xa + d0, ya); c.Cizgi(Katmanlar.Ankraj, xa, ya - d0, xa, ya + d0); }
                { var xs = new List<double> { -bp / 2 }; xs.AddRange(sut); xs.Add(bp / 2); for (int i = 0; i + 1 < xs.Count; i++) Olc(c, xs[i], y1, xs[i + 1], y1, 0.06); }
                Olc(c, -bp / 2, y1, bp / 2, y1, 0.13);
                { var yl = new List<double> { y0 }; yl.AddRange(ys.OrderBy(v => v)); yl.Add(y1); for (int i = 0; i + 1 < yl.Count; i++) Olc(c, -bp / 2, yl[i], -bp / 2, yl[i + 1], 0.06); }
                Olc(c, -bp / 2, y0, -bp / 2, y1, 0.13);
                c.Etiket(sut[^1], ys.Min(), bp / 2 + 0.10, y0 - 0.08, $"{nx * ny} {delik} – {ankraj}", 9);
                c.Etiket(bp / 2 - 0.01, y0 + 0.01, bp / 2 + 0.10, y0 - 0.16, (tur == "Betonarme" ? "Alın levhası " : "Taban levhası ") + levha, 9);
                c.Etiket(pb / 2, yp, bp / 2 + 0.10, yp, $"{limL.Ad} izi; çevre köşe kaynağı a = {N(h.KaynakMesnet(dg), 1)}", 9);
                Ekle(c, $"{baslik2} ({string.Join(", ", grL.Dugumler.Select(q => q.Ad))})");
            }

            // 2c) başlangıç mesnedi (döşeme / temel üstü): yan görünüş + levha planı
            BaslangicDetayi(h, Ekle, "");
            if (m.TekOmurga) TekOmurgaDetaylari(h, Ekle, tS, hb, nb, sac);

            // 3) basamak detayı (kol boyunca kesit): basamaklar, basamak ayakları ve limon
            if (!m.TekOmurga)
            {
                var c = new Cizim { S = S10 };
                double b = m.Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Max(), hr = m.RihtH;
                double lh = m.Limon.H / 1000, egim = hr / b;
                // limon üst çizgisi: üstte ise basamak arka köşelerinin altından AyakPayi boşlukla; arada ise burun çizgisinden
                double t0 = ustte ? -hb - MerdivenModel.AyakPayi : hr + g.LimonUstPayi / 1000;
                double L(double x) => t0 + x * egim;
                double xa = -0.12, xb = 3 * b + 0.12;
                var ustC = new[] { (X: xa - 0.2, Y: L(xa - 0.2)), (X: xb + 0.2, Y: L(xb + 0.2)) };
                var bant = Kirp(Kirp(ustC.Concat(Kaydir(ustC, -lh).Reverse()).ToArray(), 1, 0, xa), -1, 0, -xb);
                c.Coklu(Katmanlar.Mertek, true, bant);   // arasında: kesit iki limon arasından, arkadaki limon görünür
                for (int i = 0; i < 3; i++)
                {
                    double x0 = i * b, z = (i + 1) * hr;
                    c.Coklu(KBasamak, true, BasamakKesiti(x0, x0 + b, z, tS, hb, nb));
                    if (dsB > 0) foreach (double xd in DestekKonum(g, b, dsB, tS)) c.Dikdortgen(Katmanlar.Asik, x0 + xd - dsB / 2, z - tS - dsH, x0 + xd + dsB / 2, z - tS);
                    if (!ustte) continue;
                    foreach (double xo in AyakKonum(g, b, ayB))
                    {
                        double x1 = x0 + xo - ayB / 2, x2 = x0 + xo + ayB / 2;
                        c.Coklu(Katmanlar.Levha, true, (x1, L(x1)), (x2, L(x2)), (x2, z - tS), (x1, z - tS));
                    }
                }
                Olc(c, 0, hr, b, hr, 0.10);
                Olc(c, b, hr, b, 2 * hr, -0.12, Mm(hr));
                if (ustte) c.Etiket(AyakKonum(g, b, ayB)[0], (L(AyakKonum(g, b, ayB)[0]) + hr - tS) / 2, -0.30, hr + 0.12, $"Basamak ayağı {g.BasamakAyagiProfil}" + (g.BasamakAyagiTek ? " (tek profil)" : "") + $", limonluk kirişi üstüne ve basamak altına çevre kaynak", 9);
                else
                {
                    double kb = KosebentKol(g) / 1000;
                    if (!g.KosebentsizBaglanti) for (int i = 0; i < 3; i++) { double x0 = i * b + 0.02, x1 = (i + 1) * b - 0.02, zk = (i + 1) * hr - tS; c.Dikdortgen(Katmanlar.Levha, x0, zk - kb, x1, zk); }
                    Olc(c, 3 * b, 3 * hr, 3 * b, 3 * hr + g.LimonUstPayi / 1000, -0.10, $"{g.LimonUstPayi:0}");
                }
                if (!ustte) c.Etiket(b / 2, hr - tS - KosebentKol(g) / 2000, -0.30, hr - 0.16, (g.KosebentsizBaglanti ? $"Basamak sacı ve alt destek {g.BasamakDestekProfil} uçlarından limonluk kirişi gövdesine kaynaklı (köşebent yok)" : $"Basamak, limonluk kirişi gövdesine {g.BasamakKosebent} köşebentle iki yandan kaynaklı"), 9);
                string bt = sac ? $"Bükme sac basamak t = {g.BasamakSacT:0}, büküm {g.BasamakBukum:0} mm ({nb} kenar); alın kapaması yok" : "Hazır basamak (ızgara / ahşap)";
                c.Etiket(2 * b + b / 2, 3 * hr, 3 * b + 0.12, 3 * hr + 0.12, bt, 9);
                c.Etiket(xb - 0.05, L(xb - 0.05) - lh / 2, xb + 0.12, L(xb) - 0.32, $"Limonluk kirişi {m.Limon.Ad}" + (ustte ? " (basamakların altında)" : " (yanak; basamaklar iki limonluk kirişi arasında)"), 9);
                Ekle(c, "BASAMAK DETAYI");
            }

            // 4) basamak profili (kesit 1:5) ve limonlara yerleşimi (boy görünüşü 1:10)
            if (!m.TekOmurga)
            {
                double b = m.Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Max();
                var ck = new Cizim { S = 2 * S10 };
                ck.Coklu(KBasamak, true, BasamakKesiti(0, b, 0, tS, hb, nb));
                if (dsB > 0) { var dk = DestekKonum(g, b, dsB, tS); foreach (double xd in dk) ck.Dikdortgen(Katmanlar.Asik, xd - dsB / 2, -tS - dsH, xd + dsB / 2, -tS); ck.Etiket(dk[0] - dsB / 2, -tS - dsH / 2, -0.06, -hb - 0.06, $"Alt destek {(g.BasamakDestekCift ? "2 × " : "")}{g.BasamakDestekProfil}{(g.BasamakDestekCift ? " (bükümlerin içinde)" : "")}, basamak boyunca, saca kesikli kaynak", 9); }
                Olc(ck, 0, 0, b, 0, 0.05);
                if (nb >= 1) Olc(ck, 0, -hb, 0, 0, 0.04);
                ck.Etiket(b * 0.6, -tS / 2, b * 0.6 + 0.05, -hb - 0.06, sac ? $"Sac t = {g.BasamakSacT:0} mm, {m.Celik.Ad}" : "Hazır basamak", 9);
                double acinim = b * 1000 + nb * (hb * 1000 - g.BasamakSacT);
                var s1 = ck.Sinir(); ck.Ox = 0; ck.Oy = 0; ck.S = 1;
                ck.Yazi(Katmanlar.Yazi, (s1.X0 + s1.X1) / 2, s1.Y0 - 22, 9, sac ? $"KESİT (1:5)  —  açınım ≈ {acinim:0} mm" : "KESİT (1:5)", 0, 1);
                var cb = new Cizim { S = S10 };
                var kol = m.Kollar.Where(k => k.BasamakSayisi > 0).OrderByDescending(k => k.Genislik).First();
                var rr = m.Rihtlar[(kol.IlkRiht + kol.SonRiht) / 2].Cizgi; double lb = rr.Boy;
                var konum = new List<double>();
                foreach (var hat in m.Hatlar) { var k = rr.Kesisim(hat.Eksen, 0.01); if (k != null && !konum.Any(x => Math.Abs(x - k.Value.T * lb) < 0.02)) konum.Add(k.Value.T * lb); }
                konum.Sort();
                double lh = m.Limon.H / 1000, lw = m.Limon.B / 1000, pay = 0.08;
                double x0 = ustte || konum.Count < 2 ? 0 : konum[0] + lw / 2, x1 = ustte || konum.Count < 2 ? lb : konum[^1] - lw / 2;
                cb.Dikdortgen(KBasamak, x0, -hb, x1, 0); cb.Cizgi(KBasamak, x0, -tS, x1, -tS);
                if (dsB > 0) cb.Dikdortgen(Katmanlar.Asik, x0, -tS - dsH, x1, -tS);
                foreach (double x in konum)
                {
                    if (ustte)
                    {
                        cb.Dikdortgen(Katmanlar.Mertek, x - lw / 2, -hb - pay - lh, x + lw / 2, -hb - pay);
                        cb.Dikdortgen(Katmanlar.Levha, x - ayH / 2, -hb - pay, x + ayH / 2, -tS);
                    }
                    else
                    {
                        cb.Dikdortgen(Katmanlar.Mertek, x - lw / 2, g.LimonUstPayi / 1000 - lh, x + lw / 2, g.LimonUstPayi / 1000);
                        double yuz = x < lb / 2 ? x + lw / 2 : x - lw / 2, yon = x < lb / 2 ? 1 : -1;
                        double kk = KosebentKol(g) / 1000;
                        if (!g.KosebentsizBaglanti) cb.Coklu(Katmanlar.Levha, true, (yuz, -tS), (yuz + yon * kk, -tS), (yuz + yon * kk, -tS - 0.005), (yuz + yon * 0.005, -tS - 0.005), (yuz + yon * 0.005, -tS - kk), (yuz, -tS - kk));
                    }
                }
                double zo = ustte ? -hb - pay - lh - 0.08 : g.LimonUstPayi / 1000 - lh - 0.08;
                var olcu = new List<double> { x0 }; olcu.AddRange(konum.Where(x => x > x0 + 0.01 && x < x1 - 0.01)); olcu.Add(x1);
                for (int i = 0; i + 1 < olcu.Count; i++) cb.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, olcu[i], zo, olcu[i + 1], zo, olcu[i], zo, 0, Mm(olcu[i + 1] - olcu[i]), Yh, 1, 90);
                Olc(cb, x0, 0, x1, 0, 0.08);
                if (konum.Count > 0) cb.Etiket(konum[0] + (ustte ? ayH / 2 : 0), ustte ? -hb - pay / 2 : -hb - 0.05, konum[0] + 0.18, 0.22, ustte ? $"Basamak ayağı {g.BasamakAyagiProfil} ({(g.BasamakAyagiTek ? "her limonda tek profil" : "her limonda 2 adet")}), çevre kaynak" : g.KosebentsizBaglanti ? $"Sac ve {g.BasamakDestekProfil} uçları limonluk kirişi gövdesine çevre kaynaklı" : $"{g.BasamakKosebent} köşebent, limonluk kirişi gövdesine kaynaklı", 9);
                if (konum.Count > 0) cb.Etiket(konum[^1], ustte ? -hb - pay - lh / 2 : 0.03 - lh / 2, konum[^1] - 0.10, zo - 0.16, $"Limonluk kirişi {m.Limon.Ad}", 9);
                var s2 = cb.Sinir(); cb.Ox = 0; cb.Oy = 0; cb.S = 1;
                cb.Yazi(Katmanlar.Yazi, (s2.X0 + s2.X1) / 2, s2.Y0 - 22, 9, $"BOY GÖRÜNÜŞÜ (1:10)  —  basamak boyu {Mm(x1 - x0)} mm, {kol.No}. kol", 0, 1);
                var c = new Cizim();
                var ka = ck.Sinir(); var kbb = cb.Sinir();
                c.Ekle(ck, -ka.X0, -ka.Y1);
                c.Ekle(cb, (ka.X1 - ka.X0) + 120 - kbb.X0, -kbb.Y1);
                Ekle(c, "BASAMAK PROFİLİ VE YERLEŞİMİ", "1:5 – 1:10");
            }

            // kiriş üstü / altı kolon: betonarme kiriş kesitinde levhalar ve ankrajlar (levha kiriş genişliğini aşmaz)
            foreach (var kbK in m.Kolonlar.Where(k => k.Bas != null && k.Bant != null).Take(1))
            {
                Sec(h.Duzen(kbK.Alt));
                KolonKirisDetayi(h, kbK, Ekle, bl, tp, ny, sy, d, hef, levha, ankraj);
            }
            KolonLimonDetayi(h, Ekle);

            // kolon – kiriş birleşimi: kiriş eğikse kolon üstü gönye kesilir, başlık levhası kiriş eğimindedir
            if (m.Kolonlar.Any(k => k.Bas == null))
            {
                var kbE = m.Kolonlar.Where(k => k.Bas == null).OrderByDescending(k => Math.Abs(KolonUstu(h, k).Egim)).First();
                Sec(h.Duzen(kbE.Alt));
                var ku = KolonUstu(h, kbE);
                var c = new Cizim { S = S10 };
                double kb2 = kbE.K.B / 2000, blk = kb2 + 0.02, eg = ku.Egim, kat = Math.Sqrt(1 + eg * eg), lh = ku.Ana.H * kat, kt = kbE.K.Tw / 1000;
                double AltK(double x) => eg * x;
                double x0 = -0.42, x1 = 0.42, zk = -0.42, aci = Math.Abs(Math.Atan(eg)) * 180 / Math.PI;
                c.Coklu(Katmanlar.Mertek, true, (x0, AltK(x0)), (x1, AltK(x1)), (x1, AltK(x1) + lh), (x0, AltK(x0) + lh));
                c.Coklu(Katmanlar.Levha, true, (-blk, AltK(-blk) - tp * kat), (blk, AltK(blk) - tp * kat), (blk, AltK(blk)), (-blk, AltK(-blk)));
                c.Coklu(Katmanlar.Kolon, false, (-kb2, zk), (-kb2, AltK(-kb2) - tp * kat), (kb2, AltK(kb2) - tp * kat), (kb2, zk));
                c.Kesikli(Katmanlar.Gizli, -kb2 + kt, zk, -kb2 + kt, AltK(-kb2 + kt) - tp * kat); c.Kesikli(Katmanlar.Gizli, kb2 - kt, zk, kb2 - kt, AltK(kb2 - kt) - tp * kat);
                c.Coklu(Katmanlar.Kolon, false, (-kb2, zk), (-kb2 / 3, zk - 0.015), (kb2 / 3, zk + 0.015), (kb2, zk));
                KaynakSimgesi(c, kb2, AltK(kb2) - tp * kat - 9 / c.S); KaynakSimgesi(c, -kb2, AltK(-kb2) - tp * kat - 9 / c.S, -1);
                KaynakSimgesi(c, blk, AltK(blk)); KaynakSimgesi(c, -blk, AltK(-blk), -1);
                c.Etiket(x1 - 0.08, AltK(x1 - 0.08) + lh / 2, x1 + 0.12, AltK(x1) + lh + 0.10, $"Kiriş {ku.Ana.Ad} ({ku.Ana.Elemanlar[0].K.Ad})" + (eg != 0 ? $", eğim {N(aci, 1)}°" : ""), 9);
                c.Etiket(blk - 0.005, AltK(blk) - tp * kat / 2, x1 + 0.12, AltK(blk) - 0.10, $"Başlık levhası PL {kbE.K.B + 40:0}x{kbE.K.H + 40:0}x{tp * 1000:0}" + (eg != 0 ? " (kiriş eğiminde)" : "") + $"; kirişe ve kolona çevre köşe kaynağı a = {N(MerdivenHesap.MaxA(Math.Min(kbE.K.Tw, ku.Ana.K.Tw), h.Duzen(kbE.Alt).T), 1)}", 9);
                c.Etiket(kb2, zk / 2, x1 + 0.12, zk / 2 - 0.06, $"{kbE.Ad} {kbE.K.Ad}" + (eg != 0 ? $"; üst ucu {N(aci, 1)}° gönye kesim" : ""), 9);
                Ekle(c, $"KOLON – KİRİŞ BİRLEŞİMİ DETAYI ({kbE.Ad})");
            }

            // 5) ankraj detayı (1:2): delik, saplama, pul, somun ve uygulama notları
            {
                var turler = new[] { ("Kolon ayağı", "Kolon ayağı"), ("Betonarme", "Betonarme kiriş mesnedi"), ("Döşeme", "Limonluk kirişi ayağı (döşeme)") }.Where(q => m.Dugumler.Any(x => x.Mesnet == q.Item1)).ToList();
                Sec(h.MesnetGruplari.Select(q => q.A).OrderByDescending(z => z.Hef).First());
                // ankraj vidası (saplama) detayı: çatı ve platformla ortak çizici (delik, harç, dişli saplama, pul, somun, ölçüler, üst görünüş)
                var c = AnkrajVidaDetayi.Ciz(d * 1000, hef * 1000, tp * 1000, g.AnkrajSinifi, harc.Ad, DwgYazici.OlcuStil);
                var sn = c.Sinir(); c.Ox = 0; c.Oy = 0; c.S = 1;
                double yNot = sn.Y0 - 22;
                var notlar = new List<string> { "ANKRAJ DÜZENLERİ" };
                foreach (var grN in h.MesnetGruplari) { var z = grN.A; string adi = (grN.Tur switch { "Kolon ayağı" => "Kolon ayağı", "Betonarme" => "Betonarme kiriş mesnedi", _ => "Limonluk kirişi ayağı (döşeme)" }) + " " + string.Join(", ", grN.Dugumler.Select(q => q.Ad)); notlar.Add($"{adi}: {z.Levha}, {z.Adet} M{z.D:0} ({g.AnkrajSinifi}), aralık " + (z.Nx > 2 ? $"{z.Sx2:0}+{z.Sx:0}+{z.Sx2:0}" : $"{z.Sx:0}") + (z.Ny > 2 || z.Nx > 2 || z.Sy != z.Sx ? $"×{z.Sy:0}" : "") + $" mm ({z.Nx}×{z.Ny}), hef = {z.Hef:0} mm, delik Ø{z.D + 2:0} – derinlik {z.Hef + 5:0} mm"); }
                // seçilen kimyasal harca göre uygulama açıklamaları (çatı ve platformla ortak metin)
                notlar.AddRange(AnkrajVidaDetayi.Notlar(d * 1000, hef * 1000, tp * 1000, g.AnkrajSinifi, harc.Ad, harc.Tau, harc.Urunler));
                foreach (var n in notlar)
                { c.Yazi(n.StartsWith("ANKRAJ") ? Katmanlar.TabloBaslik1 : Katmanlar.Yazi, sn.X0, yNot, 9, n); yNot -= 15; }
                Ekle(c, "ANKRAJ VİDASI (SAPLAMA) DETAYI", "1:2");
            }
            liste?.AddRange(detList);
            return Akis(detList, 2600, 120);
        }

        // ------------------------------------------------------------------ notlar ve metraj tablosu
        private static Cizim Tablolar(MerdivenHesap h, MerdivenPafta p)
        {
            var c = new Cizim();
            var g = h.G; var m = h.M;
            double w = SutunGen + 150, y = 0, sh = 26;
            void Baslik(string t)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y);
                c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, t, 0, 1, true);
                y -= sh + 6;
            }
            // hücreye sığmayan yazı kelime kelime alt satıra geçer; satır yüksekliği en uzun hücreye göre artar
            List<string> Bol(string s, double gen)
            {
                int enCok = Math.Max(8, (int)Math.Floor((gen - 12) / (10 * 0.56)));
                var r = new List<string>(); var cur = "";
                foreach (var kel in (s ?? "").Split(' '))
                {
                    if (cur.Length == 0) cur = kel;
                    else if (cur.Length + 1 + kel.Length <= enCok) cur += " " + kel;
                    else { r.Add(cur); cur = kel; }
                }
                r.Add(cur);
                return r;
            }
            void Satir(double[] oran, params string[] hucre)
            {
                const double lh = 15;
                var satirlar = hucre.Select((t, i) => Bol(t, w * oran[i])).ToList();
                int ns = satirlar.Max(q => q.Count); double rh = Math.Max(sh, ns * lh + 11);
                c.Dikdortgen(Katmanlar.Tablo, 0, y - rh, w, y);
                double x = 0;
                for (int i = 0; i < hucre.Length; i++)
                {
                    if (i > 0) c.Cizgi(Katmanlar.Tablo, x, y - rh, x, y);
                    var sl = satirlar[i];
                    for (int k = 0; k < sl.Count; k++)
                        c.Yazi(Katmanlar.TabloYazi, x + 6, sl.Count == 1 && ns == 1 ? y - sh / 2 : y - 5.5 - (k + 0.5) * lh, 10, sl[k], 0, 0, true);
                    x += w * oran[i];
                }
                y -= rh;
            }
            var iki = new[] { 0.42, 0.58 };
            Baslik("MERDİVEN BİLGİLERİ");
            Satir(iki, "Rıht sayısı × yüksekliği", $"{m.Rihtlar.Count} × {N(m.RihtH * 100, 2)} cm");
            foreach (var k in m.Kollar.Where(k => k.BasamakSayisi > 0)) Satir(iki, $"{k.No}. kol", $"{k.BasamakSayisi} basamak × {N(k.BasamakGen * 100, 1)} cm, genişlik {N(k.Genislik * 100, 0)} cm, kot {KotYazi(k.Z0)} → {KotYazi(k.Z1)}");
            Satir(iki, "Limonluk kirişi / sahanlık kirişi / kolon", $"{m.Limon.Ad} / {m.Sahanlik.Ad} / {m.Kolon.Ad}");
            Satir(iki, "Basamak", (g.BasamakTipi == BasamakTipi.BukmeSac ? $"Bükme sac t={g.BasamakSacT:0}, büküm {g.BasamakBukum:0}" : "Hazır basamak") + (g.BasamakYeri switch { BasamakYeri.LimonUstunde => "; limonluk kirişi üstünde", BasamakYeri.TekOmurga => "; tek omurga (yükseltme + iki yanda kama guse)", _ => "; limonluk kirişleri arasında" }));
            Satir(iki, "Yükler", $"Kaplama {N(g.KaplamaYuku)} kN/m², hareketli {N(g.HareketliYuk)} kN/m², korkuluk {N(g.KorkulukYuku)} kN/m");
            Satir(iki, "Malzeme", $"Çelik {m.Celik.Ad}, beton {g.Beton}, ankraj saplaması {g.AnkrajSinifi}, elektrot E42 (FEXX = 420 MPa)");
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); Satir(iki, "Kimyasal ankraj", $"{hr.Ad}, τRk,cr ≥ {N(hr.Tau, 1)} MPa (çatlamış beton, ETA)"); Satir(iki, "Uygun ürünler", hr.Urunler); }
            foreach (var grT in h.MesnetGruplari)
                Satir(iki, (grT.Tur switch { "Kolon ayağı" => "Kolon ayağı", "Betonarme" => "Betonarme mesnedi", _ => "Limonluk kirişi ayağı" }) + " " + string.Join(", ", grT.Dugumler.Select(d => d.Ad)), grT.A.Tanim + " mm");
            foreach (var (ka, ld) in h.KolonLama) Satir(iki, $"Kolon – limonluk kirişi birleşimi {ka}", $"2 × kesme laması PL {ld.Lf:0}×{ld.Hf:0}×{ld.Tf:0} (a = {N(ld.A, 1)}), {ld.N} M{ld.D:0} 8.8; mafsallı, kolon kesilmez");
            foreach (var hk in m.Hatlar.Where(x => x.ElleKesit)) Satir(iki, $"{hk.Ad} kesiti", hk.K.Ad);
            foreach (var kk in m.Kolonlar.Where(x => x.K != m.Kolon)) Satir(iki, $"{kk.Ad} kesiti", kk.K.Ad);
            y -= 12;
            Baslik("NOTLAR");
            foreach (var n in new[]
            {
                "Kotlar basamak / sahanlık üst kotudur; sahanlık kirişi üstü bu kotun sac kalınlığı kadar altındadır.",
                "Limonluk kirişi basamak eğimine paraleldir; basamaklar limonluk kirişine " + (g.BasamakYeri == BasamakYeri.TekOmurga ? $"her basamakta kısa {g.LimonProfil} yükseltme ve yükseltme / omurga yan yüzünden iki kama guseyle (ayrı konsol profili yok; h = {h.Guse.H:0}, uç {h.GuseUc:0}, l = {h.Guse.L:0} mm)" : g.BasamakYeri == BasamakYeri.LimonUstunde ? $"{g.BasamakAyagiProfil} basamak ayaklarıyla" : g.KosebentsizBaglanti ? $"alt destek profili ({g.BasamakDestekProfil}) ve sac uçlarından doğrudan kaynakla (köşebent yok)" : $"{g.BasamakKosebent} köşebentlerle") + " bağlanır (basamak detayı). Alın (rıht) kapaması yoktur.",
                "Limonluk kirişi kırık (büküm) noktaları gönye kesilip tam nüfuziyetli küt kaynakla birleştirilir.",
                "Tali kirişler ana kirişin yüzüne çevre kaynakla birleşir; kot farkı olan birleşimlerde tali kirişin ucuna ağız açılır (ana kirişin yüzüne ve alt yüzüne oturur).",
                "Eğik kiriş altındaki kolonların üst ucu kiriş eğiminde gönye kesilir; başlık levhası kiriş eğimindedir.",
                "Tüm birleşimler atölyede / yerinde çevre köşe kaynağıdır; boğaz kalınlığı birleşen en ince parçaya göre a = 0,7·t (" + h.Kaynak.Kesit.Replace(" (0,7·t)", "") + "); kaynaklar taşlanacaktır.",
                "Ankrajlar üretici (ETA) kurallarına göre uygulanır; delik temizliği ve kürlenme süresine uyulur.",
                "İmalattan önce tüm ölçüler yerinde kontrol edilecektir.",
                "Çelik yüzeyler Sa 2½ temizlik sonrası 1 kat antipas + 2 kat son kat boya ile korunacaktır.",
            }) Satir(new[] { 1.0 }, n);   // uzun not alt satıra geçer
            y -= 12;
            Baslik(g.KatSayisi > 1 ? (h.Zemin != null ? $"ÇELİK METRAJI ({g.KatSayisi} KAT: ZEMİN + {g.KatSayisi - 1} TİP)" : $"ÇELİK METRAJI ({g.KatSayisi} KAT)") : "ÇELİK METRAJI");
            var bes = new[] { 0.14, 0.40, 0.10, 0.16, 0.20 };
            Satir(bes, "Poz", "Kesit / tanım", "Adet", "Boy (m)", "Ağırlık (kg)");
            foreach (var (poz, tanim, adet, boy, kg) in p.Metraj) Satir(bes, poz, tanim, adet.ToString(), boy > 0 ? N(boy, 2) : "—", N(kg, 1));
            Satir(bes, "", "TOPLAM (fire ve bağlantı elemanları hariç)", "", "", N(p.CelikKg, 1));
            // boya metrajı: dış yüzey ve dış + iç yüzey (kutu profillerin içi de boyanacaksa)
            y -= 12;
            Baslik(g.KatSayisi > 1 ? $"BOYA METRAJI (YÜZEY ALANLARI, {g.KatSayisi} KAT)" : "BOYA METRAJI (YÜZEY ALANLARI)");
            var by = new[] { 0.40, 0.12, 0.20, 0.14, 0.14 };
            Satir(by, "Tanım", "Boy (m)", "Çevre dış / iç (m²/m)", "Dış (m²)", "Dış + iç (m²)");
            foreach (var b0 in p.Boya) Satir(by, b0.Tanim, b0.Boy > 0 ? b0.Boy.ToString("0.0", Tr) : "—", b0.Boy > 0 ? $"{b0.DisC.ToString("0.000", Tr)} / {b0.IcC.ToString("0.000", Tr)}" : "—", b0.Dis.ToString("0.0", Tr), b0.IcDis.ToString("0.0", Tr));
            Satir(by, "TOPLAM BOYA YÜZEYİ", "", "", p.Boya.Sum(q => q.Dis).ToString("0.0", Tr) + " m²", p.Boya.Sum(q => q.IcDis).ToString("0.0", Tr) + " m²");
            return c;
        }
    }
}
