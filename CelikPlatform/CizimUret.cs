using System.Globalization;
using CelikCati;

namespace CelikPlatform
{
    public sealed class PlatformPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        /// <summary>Metraj: poz, tanım, adet, birim boy (m; levhada 0), toplam ağırlık (kg).</summary>
        public List<(string Poz, string Tanim, int Adet, double Boy, double Kg)> Metraj { get; } = new();
        public double CelikKg => Metraj.Sum(m => m.Kg);
        /// <summary>Plan önizlemesinde tıklanabilir çapraz gözleri: plan çizimi koordinatında (cm) doğru parçası.</summary>
        public List<(Panel P, double X1, double Y1, double X2, double Y2)> PlanGozleri { get; } = new();
        public double KaplamaAlani, KapamaAlani;
        /// <summary>Boya metrajı: tanım, toplam boy (m; levhada 0), dış / iç çevre (m²/m), dış yüzey ve dış + iç yüzey (m²).</summary>
        public List<(string Tanim, double Boy, double DisC, double IcC, double Dis, double IcDis)> Boya { get; } = new();
    }

    /// <summary>Platform paftası: plan, kolon ayağı planı, boyuna / enine görünüşler, aksonometri, detaylar, notlar ve metraj. Birim cm (1:50 pafta); detaylar 1:10.</summary>
    public static class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        private const double S50 = 100, S20 = 250, S10 = 500;   // 1 m = 100 birim (1:50), 250 (1:20), 500 (1:10)
        private const double Yh = 10;
        public const double SutunGen = 575, PaftaYukseklik = 4500;

        public static readonly Katman KKademe = new("MERDIVEN (BEYKENT)", 5, 40, 70, 200, 30);
        public static readonly Katman KKiris = Katmanlar.Mertek, KTali = Katmanlar.Asik, KKolon = Katmanlar.Kolon, KCapraz = Katmanlar.Capraz;
        public static readonly Katman KKirisAd = Katmanlar.MertekIsmi, KKolonAd = Katmanlar.KolonIsmi;
        public static readonly Katman KSecim = new("CAPRAZ SECIM (ONIZLEME)", 30, 235, 120, 20, 60);

        private static string Mm(double m) => Math.Round(m * 1000).ToString("0", Inv);
        private static string KotYazi(double k) => PlatformHesap.KotYazi(k);
        private static string N(double x, int d = 2) => x.ToString("0." + new string('#', d), Tr);

        /// <summary>Ölçü: a–b arası, ölçü çizgisi a→b yönünün solunda ofs (m) uzakta; yazı açık metin (mm).</summary>
        private static void Olc(Cizim c, double x1, double y1, double x2, double y2, double ofs, string metin = null)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (l < 1e-6) return;
            double nx = -(y2 - y1) / l, ny = (x2 - x1) / l;
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x1, y1, x2, y2, x1 + nx * ofs, y1 + ny * ofs, null, metin ?? Mm(l), Yh);
        }

        /// <summary>BEYKENT standart kot sembolü (çelik çatı / merdiven / Plan ID ile aynı).</summary>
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

        private static void KaynakSimgesi(Cizim c, double x, double y, double yon = 1)
        {
            double k = 9 / c.S;
            c.Dolu(Katmanlar.Kaynak, (x, y), (x + yon * k, y), (x, y + k));
        }

        private static void Balon(Cizim c, double x, double y, string ad)
        {
            double r = 15 / c.S;
            c.Daire(Katmanlar.AksBalon, x, y, r);
            c.Yazi(Katmanlar.AksYazi, x, y, ad.Length > 2 ? 9 : 12, ad, 0, 1, true);
        }

        private static void Baslik(Cizim c, string metin)
        {
            var b = c.Sinir();
            c.Ogeler.Add(new OYazi(Katmanlar.Baslik, (b.X0 + b.X1) / 2, b.Y0 - 48, 20, metin, 0, 1));
        }

        /// <summary>İki nokta arasında w genişliğinde bant (çapraz).</summary>
        /// <summary>Çapraz – çapraz orta birleşim kaynağı: a = 0,7·t (çapraz cidarı).</summary>
        private static double HesapA(PlatformModel m) => PlatformHesap.MaxA(m.Capraz.Tw, m.Capraz.Tw);
        private static void Bant(Cizim c, Katman k, double x1, double y1, double x2, double y2, double w)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)); if (l < 1e-9) return;
            double nx = -(y2 - y1) / l * w / 2, ny = (x2 - x1) / l * w / 2;
            c.Coklu(k, true, (x1 + nx, y1 + ny), (x2 + nx, y2 + ny), (x2 - nx, y2 - ny), (x1 - nx, y1 - ny));
        }

        public static PlatformPafta Uret(PlatformHesap h)
        {
            var p = new PlatformPafta();
            MetrajHazirla(h, p);
            var boyL = new List<Cizim>(); var enL = new List<Cizim>(); var detL = new List<Cizim>();
            var plan = Plan(h, false, null);
            var ank = Plan(h, true, p);
            Gorunusler(h, boyL, enL);
            var izo = Aksonometri(h);
            Detaylar(h, detL);
            var tab = Tablolar(h, p);
            p.Gorunusler["plan"] = plan; p.Gorunusler["ankraj"] = ank;
            p.Gorunusler["boyuna"] = Akis(boyL, 2600, 60); p.Gorunusler["enine"] = Akis(enL, 2600, 60);
            p.Gorunusler["izometri"] = izo; p.Gorunusler["detay"] = Akis(detL, 2600, 60); p.Gorunusler["tablo"] = tab;

            const double kenar = 50, antetH = 300;
            var g = h.G;
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, g.Blok, "CELIK PLATFORM"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "ÇELİK PLATFORM PLANI VE DETAYLARI",
                ["1:50"] = "1:50 - 1:10",
                ["S235"] = h.M.Celik.Ad,
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            var gorunus = new List<Cizim> { plan, ank, izo }; gorunus.AddRange(boyL); gorunus.AddRange(enL); gorunus.AddRange(detL); gorunus.Add(tab);
            // pafta (SheetViewOut) yüksekliği her zaman 4500 cm; tek görünüş ya da antet sütunu sığmazsa 500 cm adımlarla büyür.
            // Her görünüş kendi çerçevesinde durur; çerçeveler sütunlarda satırlara dizilir, artan boy / en eşit paylaştırılır.
            const double ic = 30, bosluk = 25;
            double YukC(Cizim c) { var b = c.Sinir(); return b.Y1 - b.Y0 + 2 * ic; }
            double GenC(Cizim c) { var b = c.Sinir(); return b.X1 - b.X0 + 2 * ic; }
            double svH = PaftaYukseklik - 2 * kenar;
            while (gorunus.Max(YukC) > svH - 2 * kenar + 1e-6 || tabloYuk + 50 + antetH > svH - 50) svH += 500;
            double icH = svH - 2 * kenar;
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
                    if (satirW + w <= s.W + 1e-6 && hh <= son.H * 1.6 + 1e-6 && son.H <= hh * 1.6 + 1e-6)
                    {
                        son.L.Add(c); s.Satir[^1] = (Math.Max(son.H, hh), son.L); continue;
                    }
                    double topH = s.Satir.Sum(r => r.H) + bosluk * s.Satir.Count;
                    if (w > s.W + 1e-6 && s.Satir.Count > 0 && topH + hh <= icH) { s.W = w; sutunlar[^1] = s; }
                    if (w <= s.W + 1e-6 && topH + hh <= icH + 1e-6) { s.Satir.Add((hh, new List<Cizim> { c })); continue; }
                    yeniSutun = true;
                }
                sutunlar.Add((w, new List<(double, List<Cizim>)> { (hh, new List<Cizim> { c }) }));
            }
            double x = 0;
            foreach (var (W, satirlar) in sutunlar)
            {
                double y = 0;
                double artH = Math.Max(0, icH - satirlar.Sum(q => q.H) - bosluk * (satirlar.Count - 1)) / satirlar.Count;
                for (int r = 0; r < satirlar.Count; r++)
                {
                    var (H, L) = satirlar[r];
                    H += artH;
                    double xx = x, artW = Math.Max(0, W - L.Sum(GenC) - bosluk * (L.Count - 1)) / L.Count;
                    for (int i = 0; i < L.Count; i++)
                    {
                        var c = L[i]; var b = c.Sinir();
                        double cw = i == L.Count - 1 ? x + W - xx : GenC(c) + artW;
                        p.Tum.Ekle(c, xx + (cw - (b.X1 - b.X0)) / 2 - b.X0, y - H + ic - b.Y0);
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

        /// <summary>Çizimleri en çok maxGen genişliğinde satırlara dizer (form sekmesi için).</summary>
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

        // ------------------------------------------------------------------ metraj
        private static int PozSira(string poz) { string on = new string(poz.TakeWhile(char.IsLetter).ToArray()); int no = int.TryParse(poz[on.Length..], out var v) ? v : 0; return (on switch { "S" => 0, "B" => 1, "T" => 2, "BR" => 3, _ => 4 }) * 10000 + no; }

        private static void MetrajHazirla(PlatformHesap h, PlatformPafta p)
        {
            var m = h.M;
            foreach (var grp in m.TumUyeler.GroupBy(u => u.Poz).OrderBy(q => PozSira(q.Key)))
            {
                var u = grp.First(); int adet = grp.Sum(q => q.Parca);
                string tur = u.Tur switch { ElemanTuru.Kolon => "Kolon", ElemanTuru.Ana => "Ana kiriş", ElemanTuru.Tali => "Tali kiriş", _ => "Çapraz" };
                p.Metraj.Add((grp.Key, $"{tur} {u.K.Ad}", adet, u.Boy, adet * u.Boy * u.K.G));
            }
            int nk = m.TumUyeler.Count(u => u.Tur == ElemanTuru.Kolon); var z = h.Duzen;
            p.Metraj.Add(("L1", $"Taban levhası {z.B:0}x{z.L:0}x{z.T:0}", nk, 0, nk * z.B * z.L * z.T * 7850e-9));
            // boya metrajı: kutu profillerde dış ve iç yüzey (köşe yarıçaplı çevre × toplam boy); taban levhasında iki yüz + kenarlar
            foreach (var grp in m.TumUyeler.GroupBy(u => (u.Tur, u.K.Ad)).OrderBy(q => (int)q.Key.Tur))
            {
                var u = grp.First(); var pr = u.K.Kutu; double L = grp.Sum(q => q.Parca * q.Boy);
                string tur = u.Tur switch { ElemanTuru.Kolon => "Kolon", ElemanTuru.Ana => "Ana kiriş", ElemanTuru.Tali => "Tali kiriş", _ => "Çapraz" };
                p.Boya.Add(($"{tur} {u.K.Ad}", L, pr.DisCevre, pr.IcCevre, L * pr.DisCevre, L * (pr.DisCevre + pr.IcCevre)));
            }
            double levA = nk * (2 * z.B * z.L + 2 * (z.B + z.L) * z.T) / 1e6;
            p.Boya.Add(($"Taban levhası {z.B:0}x{z.L:0}x{z.T:0} (iki yüz + kenar)", 0, 0, 0, levA, levA));
            p.KaplamaAlani = m.ToplamAlan;
            double kap = 0;
            foreach (var b in m.Bloklar)
            {
                var pl = b.A.Plan;
                // iç rıhtlar
                for (int k = 0; k + 1 < b.Kademeler.Count; k++)
                    kap += Math.Abs(b.Kademeler[k + 1].K.Z - b.Kademeler[k].K.Z) * Cokgen.DuseyKesit(pl, b.Kademeler[k].K.X1).Sum(q => q.Y1 - q.Y0);
                // dış yüzler: kenar boyunca ortalama yükseklik
                for (int i = 0; i < pl.Count; i++)
                {
                    var a0 = pl[i]; var a1 = pl[(i + 1) % pl.Count]; double l = a0.Uzaklik(a1);
                    double Yuk(P2 q) { var km = b.Kademeler.OrderBy(k => q.X < k.K.X0 ? k.K.X0 - q.X : q.X > k.K.X1 ? q.X - k.K.X1 : 0).First(); return km.K.Z - h.A.Zemin(b.A, Math.Clamp(q.X, b.A.X0 + 0.001, b.A.X1 - 0.001), km.K.Z); }
                    int n = Math.Max(1, (int)Math.Ceiling(l / 0.25));
                    for (int s = 0; s < n; s++) kap += Yuk(a0 + (a1 - a0) * ((s + 0.5) / n)) * l / n;
                }
            }
            p.KapamaAlani = kap;
        }

        // ------------------------------------------------------------------ plan / kolon ayağı planı
        private static Cizim Plan(PlatformHesap h, bool ankraj, PlatformPafta pafta)
        {
            var m = h.M; var c = new Cizim { S = S50 };
            double bk = Math.Max(m.Kolon.H, m.Kolon.B) / 1000, ba = m.Ana.B / 1000, bt = m.Tali.B / 1000, bc = m.Capraz.B / 1000;
            var z = h.Duzen;
            foreach (var b in m.Bloklar)
            {
                var pl = b.A.Plan;
                c.Coklu(ankraj ? Katmanlar.Mimari : KKademe, true, pl.Select(q => (q.X, q.Y)).ToArray());
                if (!ankraj)
                {
                    for (int k = 0; k + 1 < b.Kademeler.Count; k++)
                        foreach (var (y0, y1) in Cokgen.DuseyKesit(pl, b.Kademeler[k].K.X1)) c.Cizgi(KKademe, b.Kademeler[k].K.X1, y0, b.Kademeler[k].K.X1, y1);
                    foreach (var km in b.Kademeler)
                    {
                        double xm = (km.K.X0 + km.K.X1) / 2; var ar = Cokgen.DuseyKesit(pl, xm);
                        if (ar.Count > 0) c.Yazi(Katmanlar.Kot, xm, ar[^1].Y1 + 0.10, 10, KotYazi(m.Kot(km.K.Z)), 0, 1);
                    }
                    foreach (var u in b.Uyeler.Where(u => u.Enine))
                    {
                        // enine kirişler: aks üzerindekiler ana kiriş (kolondan kolona), aradakiler tali kiriş
                        double bw = u.K.B / 1000, yuz = u.Tur == ElemanTuru.Ana && Math.Abs(u.XCizim - u.D[0].P.X) < 1e-6 ? bk / 2 : ba / 2;
                        c.Dikdortgen(u.Tur == ElemanTuru.Ana ? KKiris : KTali, u.XCizim - bw / 2, u.D[0].P.Y + yuz, u.XCizim + bw / 2, u.D[^1].P.Y - yuz);
                    }
                    foreach (var u in b.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine))
                        c.Dikdortgen(KKiris, u.D[0].P.X + bk / 2, u.D[0].P.Y - ba / 2, u.D[^1].P.X - bk / 2, u.D[0].P.Y + ba / 2);
                    // poz yazıları: ilk hatta boyuna ana kirişler; her kademede bir aks kirişi sırası ve bir tali kiriş sırası
                    int ilkHat = b.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine).Select(u => u.Hat).DefaultIfEmpty(0).Min();
                    foreach (var u in b.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine && u.Hat == ilkHat))
                        c.Yazi(KKirisAd, (u.D[0].P.X + u.D[^1].P.X) / 2, u.D[0].P.Y + ba / 2 + 0.03, 7, u.Poz, 0, 1);
                    foreach (var km in b.Kademeler)
                        foreach (var tur in new[] { ElemanTuru.Ana, ElemanTuru.Tali })
                        {
                            var ilk = b.Uyeler.Where(u => u.Enine && u.Tur == tur && u.Kad == km.No).OrderBy(u => u.XCizim).FirstOrDefault();
                            if (ilk == null) continue;
                            foreach (var u in b.Uyeler.Where(u => u.Enine && u.Tur == tur && u.Kad == km.No && Math.Abs(u.XCizim - ilk.XCizim) < 1e-6))
                                c.Yazi(KKirisAd, u.XCizim + u.K.B / 2000 + 0.03, (u.D[0].P.Y + u.D[^1].P.Y) / 2 + (tur == ElemanTuru.Ana ? 0.35 : -0.35), 7, u.Poz, 90, 1);
                        }
                }
                foreach (var u in b.Kolonlar)
                {
                    double x = u.D[0].P.X, y = u.D[0].P.Y;
                    if (ankraj)
                    {
                        c.Dikdortgen(Katmanlar.Levha, x - z.B / 2000, y - z.L / 2000, x + z.B / 2000, y + z.L / 2000);
                        for (int ix = 0; ix < z.Nx; ix++) for (int iy = 0; iy < z.Ny; iy++)
                            c.Daire(Katmanlar.Ankraj, x - z.B / 2000 + (z.KenarX + ix * z.Sx) / 1000, y - z.L / 2000 + (z.KenarY + iy * z.Sy) / 1000, Math.Max(z.D / 2000, 0.012));
                    }
                    c.Dikdortgen(KKolon, x - bk / 2, y - bk / 2, x + bk / 2, y + bk / 2);
                    if (!ankraj) { c.Cizgi(KKolon, x - bk / 2, y - bk / 2, x + bk / 2, y + bk / 2); }
                    if (u.Hat == b.Kolonlar.Min(q => q.Hat) || ankraj && u.Ist == b.Kolonlar.Min(q => q.Ist))
                        c.Yazi(KKolonAd, x + bk / 2 + 0.03, y - bk / 2 - 0.10, 7, u.Poz, 0, 0);
                }
                if (ankraj)
                    foreach (var pn in b.Paneller)
                    {
                        double x1 = pn.A0.P.X, y1 = pn.A0.P.Y, x2 = pn.B0.P.X, y2 = pn.B0.P.Y;
                        pafta?.PlanGozleri.Add((pn, x1 * S50, y1 * S50, x2 * S50, y2 * S50));
                        if (pn.Tip == CaprazTipi.Yok) continue;
                        // planda çapraz: göz boyunca kalın çizgi + ortasında tip işareti (X: çift, tek: eğik çizgi)
                        double dx = x2 - x1, dy = y2 - y1, l = Math.Sqrt(dx * dx + dy * dy), ux = dx / l, uy = dy / l, nx = -uy, ny = ux, pay = bk / 2 + 0.02;
                        Bant(c, KCapraz, x1 + ux * pay, y1 + uy * pay, x2 - ux * pay, y2 - uy * pay, bc);
                        double mx = (x1 + x2) / 2, my = (y1 + y2) / 2, k = 0.09;
                        if (pn.Tip is CaprazTipi.X or CaprazTipi.Tek1) c.Cizgi(KCapraz, mx - ux * k - nx * k, my - uy * k - ny * k, mx + ux * k + nx * k, my + uy * k + ny * k);
                        if (pn.Tip is CaprazTipi.X or CaprazTipi.Tek2) c.Cizgi(KCapraz, mx - ux * k + nx * k, my - uy * k + ny * k, mx + ux * k - nx * k, my + uy * k - ny * k);
                    }
                if (ankraj) c.Yazi(Katmanlar.Kot, (b.A.X0 + b.A.X1) / 2, b.A.Y1 + 0.10, 10, "ZEMİN " + KotYazi(m.Kot(b.ZeminEnAlcak)) + (b.ZeminEnYuksek - b.ZeminEnAlcak > 0.005 ? " / " + KotYazi(m.Kot(b.ZeminEnYuksek)) : ""), 0, 1);
            }
            Akslar(c, m);
            Baslik(c, ankraj ? "KOLON AYAĞI (ANKRAJ) VE ÇAPRAZ YERLEŞİM PLANI (1:50)" : "ÇELİK PLATFORM PLANI (1:50)");
            return c;
        }

        /// <summary>Plan aksları: enine akslar (1, 2, 3 …) parçanın altında, boyuna hatlar (A, B, C …) parçanın yanında; komşu parça varsa uygun tarafa / sol dış kenara taşınır.</summary>
        private static void Akslar(Cizim c, PlatformModel m)
        {
            double solDis = m.Bloklar.Min(b => b.A.X0); int solSutun = 0;
            foreach (var b in m.Bloklar)
            {
                var ba = b.A; double yAlt = ba.Y0, yUst = ba.Y1;
                // enine akslar: altta ölçü zinciri + balon
                double yOlc = yAlt - 0.30, yBal = yAlt - 0.75;
                foreach (var s in b.Ist)
                {
                    var ar = Cokgen.DuseyKesit(ba.Plan, Math.Clamp(s.X, ba.X0 + 0.001, ba.X1 - 0.001));
                    double ust = ar.Count > 0 ? ar[^1].Y1 : yUst;
                    c.EksenCizgisi(Katmanlar.Aks, s.X, yBal + 0.15, s.X, ust + 0.25);
                    Balon(c, s.X, yBal, s.Ad);
                }
                var xs = new List<double> { ba.X0 }; xs.AddRange(b.Ist.Select(s => s.X)); xs.Add(ba.X1);
                for (int i = 0; i + 1 < xs.Count; i++) c.OlcuNesnesi(Katmanlar.AksOlcu, DwgYazici.OlcuStil, xs[i], yOlc, xs[i + 1], yOlc, xs[i], yOlc, 0, Mm(xs[i + 1] - xs[i]), i == 0 || i == xs.Count - 2 ? 7 : Yh, 1, 90);
                // boyuna hatlar: hangi yanda?
                bool Komsu(double x0, double x1) => m.Bloklar.Any(o => o != b && o.A.X1 > x0 && o.A.X0 < x1 && o.A.Y1 > ba.Y0 && o.A.Y0 < ba.Y1);
                bool solBos = !Komsu(ba.X0 - 1.25, ba.X0 - 0.001), sagBos = !Komsu(ba.X1 + 0.001, ba.X1 + 1.25);
                double xBal, xOlc, xCizgi0, xCizgi1;
                if (solBos) { xBal = ba.X0 - 0.75; xOlc = ba.X0 - 0.30; xCizgi0 = xBal + 0.15; xCizgi1 = ba.X1 + 0.25; }
                else if (sagBos) { xBal = ba.X1 + 0.75; xOlc = ba.X1 + 0.30; xCizgi0 = ba.X0 - 0.25; xCizgi1 = xBal - 0.15; }
                else { solSutun++; xBal = solDis - 0.75 - solSutun * 1.0; xOlc = xBal + 0.45; xCizgi0 = xBal + 0.15; xCizgi1 = ba.X1 + 0.25; }
                foreach (var hy in b.Hat)
                {
                    var ar = Cokgen.YatayKesit(ba.Plan, hy.Y);
                    double x1 = ar.Count > 0 ? ar[^1].X1 + 0.25 : xCizgi1, x0 = xCizgi0;
                    if (xBal > ba.X1) { x0 = ar.Count > 0 ? ar[0].X0 - 0.25 : xCizgi0; x1 = xCizgi1; }
                    c.EksenCizgisi(Katmanlar.Aks, x0, hy.Y, x1, hy.Y);
                    Balon(c, xBal, hy.Y, hy.Ad);
                }
                var ys = new List<double> { ba.Y0 }; ys.AddRange(b.Hat.Select(q => q.Y)); ys.Add(ba.Y1);
                for (int i = 0; i + 1 < ys.Count; i++) c.OlcuNesnesi(Katmanlar.AksOlcu, DwgYazici.OlcuStil, xOlc, ys[i], xOlc, ys[i + 1], xOlc, ys[i], 90, Mm(ys[i + 1] - ys[i]), i == 0 || i == ys.Count - 2 ? 7 : Yh, 1, 0);
            }
        }

        // ------------------------------------------------------------------ görünüşler
        private static void Gorunusler(PlatformHesap h, List<Cizim> boyuna, List<Cizim> enine)
        {
            var m = h.M;
            foreach (var b in m.Bloklar)
            {
                // boyuna: aynı aks dizisi ve aynı çapraz düzenine sahip hatlar tek görünüşte
                string ImzaX(int j) => string.Join(",", b.Kolonlar.Where(u => u.Hat == j).Select(u => u.Ist).OrderBy(i => i)) + "|" + string.Join(",", b.Paneller.Where(p => p.Yon == 'X' && p.Hat == j && p.Tip != CaprazTipi.Yok).OrderBy(p => p.Ist).Select(p => $"{p.Ist}:{(int)p.Tip}"));
                foreach (var grp in Enumerable.Range(0, b.Hat.Count).Where(j => b.Kolonlar.Any(u => u.Hat == j)).GroupBy(ImzaX))
                {
                    var hatlar = grp.ToList();
                    boyuna.Add(Boyuna(h, b, hatlar[0], $"{b.Ad} – {string.Join(", ", hatlar.Select(j => b.Hat[j].Ad))} AKS{(hatlar.Count > 1 ? "LARI" : "I")} GÖRÜNÜŞÜ (1:50)"));
                }
                // enine: çaprazlı akslar (aynı düzen tek görünüş, en yüksek aks çizilir) + çaprazsız en yüksek aks
                string ImzaY(int i) => string.Join(",", b.Kolonlar.Where(u => u.Ist == i).Select(u => u.Hat).OrderBy(q => q)) + "|" + string.Join(",", b.Paneller.Where(p => p.Yon == 'Y' && p.Ist == i && p.Tip != CaprazTipi.Yok).OrderBy(p => p.Hat).Select(p => $"{p.Hat}:{(int)p.Tip}"));
                var gruplar = Enumerable.Range(0, b.Ist.Count).Where(i => b.Kolonlar.Any(u => u.Ist == i)).GroupBy(ImzaY).ToList();
                int sayac = 0;
                foreach (var grp in gruplar.OrderByDescending(q => q.Key.EndsWith("|") ? 0 : 1).ThenByDescending(q => q.Max(i => b.Ist[i].ZUst - b.Ist[i].Zemin)))
                {
                    if (sayac >= 6) break;
                    var akslar = grp.ToList(); int cizilen = akslar.OrderByDescending(i => b.Ist[i].ZUst - b.Ist[i].Zemin).First();
                    string ad = akslar.Count == 1 ? $"{b.Ad} – {b.Ist[cizilen].Ad} AKSI GÖRÜNÜŞÜ (1:50)" : $"{b.Ad} – {AksListesi(akslar.Select(i => b.Ist[i].Ad))} AKSLARI GÖRÜNÜŞÜ ({b.Ist[cizilen].Ad} AKSI ÇİZİLMİŞTİR) (1:50)";
                    enine.Add(Enine(h, b, cizilen, ad)); sayac++;
                }
            }
        }

        /// <summary>Ardışık aks numaralarını "4–9, 12" biçiminde kısaltır.</summary>
        private static string AksListesi(IEnumerable<string> adlar)
        {
            var n = adlar.Select(a => int.TryParse(a, out var v) ? v : -1).ToList();
            if (n.Any(v => v < 0)) return string.Join(", ", adlar);
            n.Sort(); var p = new List<string>();
            for (int i = 0; i < n.Count;)
            {
                int j = i; while (j + 1 < n.Count && n[j + 1] == n[j] + 1) j++;
                p.Add(j - i >= 2 ? $"{n[i]}–{n[j]}" : string.Join(", ", n.Skip(i).Take(j - i + 1)));
                i = j + 1;
            }
            return string.Join(", ", p);
        }

        private static void Zemin(Cizim c, PlatformHesap h, Blok b, double xa, double xb)
        {
            var m = h.M; bool cizildi = false;
            foreach (var d in h.A.Doseme)
            {
                var parca = Cokgen.Serit(d, xa, xb);
                if (parca.Count >= 3) { c.Coklu(Katmanlar.Beton, true, parca.Select(q => (q.X, q.Y)).ToArray()); cizildi = true; }
            }
            if (cizildi) return;
            double t = m.DosemeKalinligi / 1000;
            c.Coklu(Katmanlar.Beton, true, (xa, b.ZeminEnAlcak), (xb, b.ZeminEnAlcak), (xb, b.ZeminEnAlcak - t), (xa, b.ZeminEnAlcak - t));
        }

        /// <summary>
        /// Çapraz gözünün görünüşü (u: göz doğrultusundaki koordinat). Çaprazlar kolon yüzünde, taban levhasından ve üst kirişten uç payı kadar içeride biter
        /// (uçlar kolon yüzüne paralel kesilir). X çaprazda ilk çubuk sürekli, ikincisi kesişimde ilkinin kenarlarında kesilir.
        /// </summary>
        private static void CaprazCiz(Cizim c, Blok b, Panel p, double bc, Func<P3, double> U, bool etiket = true)
        {
            var cs = b.Uyeler.Where(u => u.Tur == ElemanTuru.Capraz && u.Panel == p).ToList();
            if (cs.Count == 0) return;
            (double X, double Y)[] Kose(Uye u)
            {
                double ua = U(u.CizA), ub = U(u.CizB), za = u.CizA.Z, zb = u.CizB.Z;
                double e = bc / Math.Cos(Math.Atan2(zb - za, Math.Abs(ub - ua))) / 2;
                return new[] { (ua, za - e), (ub, zb - e), (ub, zb + e), (ua, za + e) };       // alt kenar a → b, üst kenar b → a
            }
            static double Kes((double X, double Y) p1, (double X, double Y) p2, (double X, double Y) q1, (double X, double Y) q2)
            {
                double rx = p2.X - p1.X, ry = p2.Y - p1.Y, sx = q2.X - q1.X, sy = q2.Y - q1.Y, d = rx * sy - ry * sx;
                return Math.Abs(d) < 1e-12 ? double.NaN : ((q1.X - p1.X) * sy - (q1.Y - p1.Y) * sx) / d;
            }
            static (double, double) Nok((double X, double Y) a, (double X, double Y) b2, double t) => (a.X + (b2.X - a.X) * t, a.Y + (b2.Y - a.Y) * t);
            var k1 = Kose(cs[0]);
            c.Coklu(KCapraz, true, k1);
            if (cs.Count > 1)
            {
                var k2 = Kose(cs[1]);
                double ta0 = Kes(k2[0], k2[1], k1[0], k1[1]), ta1 = Kes(k2[0], k2[1], k1[3], k1[2]);      // ikincinin alt kenarı
                double tu0 = Kes(k2[3], k2[2], k1[0], k1[1]), tu1 = Kes(k2[3], k2[2], k1[3], k1[2]);      // ikincinin üst kenarı
                if (double.IsNaN(ta0) || double.IsNaN(ta1) || double.IsNaN(tu0) || double.IsNaN(tu1)) c.Coklu(KCapraz, true, k2);
                else
                {
                    double a0 = Math.Min(ta0, ta1), a1 = Math.Max(ta0, ta1), u0 = Math.Min(tu0, tu1), u1 = Math.Max(tu0, tu1);
                    c.Coklu(KCapraz, true, k2[0], Nok(k2[0], k2[1], a0), Nok(k2[3], k2[2], u0), k2[3]);
                    c.Coklu(KCapraz, true, Nok(k2[0], k2[1], a1), k2[1], k2[2], Nok(k2[3], k2[2], u1));
                }
            }
            if (etiket)
            {
                var u = cs[0]; double ua = U(u.CizA), ub = U(u.CizB);
                c.Yazi(KKirisAd, ua + (ub - ua) * 0.28, u.CizA.Z + (u.CizB.Z - u.CizA.Z) * 0.28 + bc / 2 + 0.05, 7, u.Poz, Math.Atan2(u.CizB.Z - u.CizA.Z, ub - ua) * 180 / Math.PI is var ac && (ac > 90 || ac < -90) ? ac + 180 : ac, 1);
            }
        }

        private static Cizim Boyuna(PlatformHesap h, Blok b, int j, string baslik)
        {
            var m = h.M; var c = new Cizim { S = S50 }; var z = h.Duzen;
            double bk = Math.Max(m.Kolon.H, m.Kolon.B) / 1000, ha = m.Ana.H / 1000, bt = m.Tali.B / 1000, ht = m.Tali.H / 1000, bc = m.Capraz.H / 1000, tl = z.T / 1000;
            double xa = b.A.X0 - 0.45, xb = b.A.X1 + 0.45;
            Zemin(c, h, b, xa, xb);
            // bitmiş yüzey: kademe kotları, bu hattın plan sınırı içindeki kısmı (girintili planda hat erken biter)
            var sinir = Cokgen.YatayKesit(b.A.Plan, b.Hat[j].Y);
            double px0 = sinir.Count > 0 ? sinir[0].X0 : b.A.X0, px1 = sinir.Count > 0 ? sinir[^1].X1 : b.A.X1;
            var prof = new List<(double, double)>();
            foreach (var km in b.Kademeler)
            {
                double k0 = Math.Max(km.K.X0, px0), k1 = Math.Min(km.K.X1, px1);
                if (k1 - k0 < 1e-6) continue;
                if (prof.Count == 0) prof.Add((k0, h.A.Zemin(b.A, Math.Clamp(k0, b.A.X0 + 0.001, b.A.X1 - 0.001), km.K.Z)));
                prof.Add((k0, km.K.Z)); prof.Add((k1, km.K.Z));
                c.Cizgi(Katmanlar.Mimari, k0, km.ZUst, k1, km.ZUst);
            }
            if (prof.Count > 0) { var son = prof[^1]; prof.Add((son.Item1, h.A.Zemin(b.A, Math.Clamp(son.Item1, b.A.X0 + 0.001, b.A.X1 - 0.001), son.Item2))); c.Coklu(KKademe, false, prof.ToArray()); }
            var kolonlar = b.Kolonlar.Where(u => u.Hat == j).ToList();
            foreach (var u in kolonlar)
            {
                var s = b.Ist[u.Ist];
                c.Dikdortgen(Katmanlar.Levha, s.X - z.B / 2000, s.Zemin, s.X + z.B / 2000, s.Zemin + tl);
                c.Dikdortgen(KKolon, s.X - bk / 2, s.Zemin + tl, s.X + bk / 2, s.ZUst);
                if (s.ZUst - s.Zemin > 0.45) c.Yazi(KKolonAd, s.X - bk / 2 - 0.02, (s.Zemin + s.ZUst) / 2, 7, u.Poz, 90, 1);
            }
            foreach (var u in b.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine && u.Hat == j))
            {
                var km = b.Kademeler[u.Kad]; double x0 = u.D[0].P.X + bk / 2, x1 = u.D[^1].P.X - bk / 2;
                c.Dikdortgen(KKiris, x0, km.ZUst - ha, x1, km.ZUst);
                c.Yazi(KKirisAd, (x0 + x1) / 2, km.ZUst - ha - 0.10, 7, u.Poz, 0, 1);
            }
            foreach (var km in b.Kademeler)
                foreach (var t in km.Tali)
                {
                    var en = b.Uyeler.FirstOrDefault(u => u.Enine && u.Kad == km.No && Math.Abs(u.D[0].P.X - t.X) < 1e-6 && (u.Hat == j || u.Hat == j - 1));
                    if (en == null || t.Aks && Math.Abs(t.XCizim - t.X) < 1e-6) continue;       // kolon aksındaki enine kiriş kolonun arkasında
                    c.Dikdortgen(en.Tur == ElemanTuru.Ana ? KKiris : KTali, t.XCizim - en.K.B / 2000, km.ZUst - en.K.H / 1000, t.XCizim + en.K.B / 2000, km.ZUst);
                }
            foreach (var p in b.Paneller.Where(p => p.Yon == 'X' && p.Hat == j && p.Tip != CaprazTipi.Yok)) CaprazCiz(c, b, p, bc, q => q.X);
            // akslar, ölçü, kot
            double zAlt = Math.Min(b.ZeminEnAlcak, h.A.Doseme.Count > 0 ? h.A.Doseme.SelectMany(d => Cokgen.Serit(d, xa, xb)).Select(q => q.Y).DefaultIfEmpty(b.ZeminEnAlcak).Min() : b.ZeminEnAlcak - m.DosemeKalinligi / 1000);
            double yOlc = zAlt - 0.30, yBal = zAlt - 0.75;
            var ist = kolonlar.Select(u => b.Ist[u.Ist]).OrderBy(s => s.X).ToList();
            foreach (var s in ist) { c.EksenCizgisi(Katmanlar.Aks, s.X, yBal + 0.15, s.X, s.ZUst + 0.35); Balon(c, s.X, yBal, s.Ad); }
            for (int i = 0; i + 1 < ist.Count; i++) c.OlcuNesnesi(Katmanlar.AksOlcu, DwgYazici.OlcuStil, ist[i].X, yOlc, ist[i + 1].X, yOlc, ist[i].X, yOlc, 0, Mm(ist[i + 1].X - ist[i].X), Yh, 1, 90);
            KotIsareti(c, xa + 0.10, h.A.Zemin(b.A, b.A.X0 + 0.001, b.Kademeler.Min(k => k.K.Z)), m.Kot(h.A.Zemin(b.A, b.A.X0 + 0.001, b.Kademeler.Min(k => k.K.Z))), false);
            foreach (var km in b.Kademeler)
            {
                double w = km.K.X1 - km.K.X0;
                KotIsareti(c, km.K.X0 + Math.Min(0.30, w / 2), km.K.Z, m.Kot(km.K.Z));
            }
            Baslik(c, baslik);
            return c;
        }

        private static Cizim Enine(PlatformHesap h, Blok b, int i, string baslik)
        {
            var m = h.M; var c = new Cizim { S = S50 }; var z = h.Duzen; var s = b.Ist[i];
            double bk = Math.Max(m.Kolon.H, m.Kolon.B) / 1000, ha = m.Ana.H / 1000, ba = m.Ana.B / 1000, ht = m.Tali.H / 1000, bc = m.Capraz.H / 1000, tl = z.T / 1000, t = m.DosemeKalinligi / 1000;
            var kolonlar = b.Kolonlar.Where(u => u.Ist == i).OrderBy(u => u.Hat).ToList();
            double ya = kolonlar.Min(u => u.D[0].P.Y) - 0.55, yb = kolonlar.Max(u => u.D[0].P.Y) + 0.55;
            c.Coklu(Katmanlar.Beton, true, (ya, s.Zemin), (yb, s.Zemin), (yb, s.Zemin - t), (ya, s.Zemin - t));
            var seviyeler = s.Kad.Select(k => b.Kademeler[k]).OrderBy(k => k.ZUst).ToList();
            double ySol = kolonlar.Min(u => u.D[0].P.Y) - m.KenarE, ySag = kolonlar.Max(u => u.D[0].P.Y) + m.KenarE;
            foreach (var km in seviyeler) { c.Cizgi(KKademe, ySol, km.K.Z, ySag, km.K.Z); c.Cizgi(Katmanlar.Mimari, ySol, km.ZUst, ySag, km.ZUst); }
            c.Cizgi(KKademe, ySol, s.Zemin, ySol, seviyeler[^1].K.Z); c.Cizgi(KKademe, ySag, s.Zemin, ySag, seviyeler[^1].K.Z);
            foreach (var u in kolonlar)
            {
                double y = u.D[0].P.Y;
                c.Dikdortgen(Katmanlar.Levha, y - z.L / 2000, s.Zemin, y + z.L / 2000, s.Zemin + tl);
                c.Dikdortgen(KKolon, y - bk / 2, s.Zemin + tl, y + bk / 2, s.ZUst);
                if (s.ZUst - s.Zemin > 0.45) c.Yazi(KKolonAd, y - bk / 2 - 0.02, (s.Zemin + s.ZUst) / 2, 7, u.Poz, 90, 1);
                // ana kiriş kesitleri (bu aksa bağlanan kademelerde)
                foreach (var km in seviyeler)
                    if (b.Uyeler.Any(q => q.Tur == ElemanTuru.Ana && !q.Enine && q.Kad == km.No && q.Hat == u.Hat && (q.Ist == i || Math.Abs(q.D[^1].P.X - s.X) < 1e-6)) && km.ZUst < s.ZUst - 1e-6)
                        c.Dikdortgen(KKiris, y - ba / 2, km.ZUst - ha, y + ba / 2, km.ZUst);
            }
            foreach (var u in b.Uyeler.Where(u => u.Enine && u.Ist == i))
            {
                var km = b.Kademeler[u.Kad];
                c.Dikdortgen(KKiris, u.D[0].P.Y + bk / 2, km.ZUst - u.K.H / 1000, u.D[^1].P.Y - bk / 2, km.ZUst);
                c.Yazi(KKirisAd, (u.D[0].P.Y + u.D[^1].P.Y) / 2, km.ZUst - u.K.H / 1000 - 0.10, 7, u.Poz, 0, 1);
            }
            foreach (var p in b.Paneller.Where(p => p.Yon == 'Y' && p.Ist == i && p.Tip != CaprazTipi.Yok)) CaprazCiz(c, b, p, bc, q => q.Y);
            double yOlc = s.Zemin - t - 0.30, yBal = s.Zemin - t - 0.75;
            foreach (var u in kolonlar) { double y = u.D[0].P.Y; c.EksenCizgisi(Katmanlar.Aks, y, yBal + 0.15, y, s.ZUst + 0.35); Balon(c, y, yBal, b.Hat[u.Hat].Ad); }
            for (int q = 0; q + 1 < kolonlar.Count; q++) c.OlcuNesnesi(Katmanlar.AksOlcu, DwgYazici.OlcuStil, kolonlar[q].D[0].P.Y, yOlc, kolonlar[q + 1].D[0].P.Y, yOlc, kolonlar[q].D[0].P.Y, yOlc, 0, Mm(kolonlar[q + 1].D[0].P.Y - kolonlar[q].D[0].P.Y), Yh, 1, 90);
            KotIsareti(c, ya + 0.10, s.Zemin, m.Kot(s.Zemin), false);
            foreach (var km in seviyeler) KotIsareti(c, ySag + 0.12, km.K.Z, m.Kot(km.K.Z));
            Baslik(c, baslik);
            return c;
        }

        // ------------------------------------------------------------------ aksonometri
        /// <summary>
        /// Aksonometrik görünüş: her eleman gerçek kesitiyle kutu (prizma) olarak çizilir; başka bir elemanın yüzünün arkasında kalan kenar parçaları
        /// gizlenir (kenar – yüz kırpması ve derinlik karşılaştırması). Birkaç örnek elemana kesit etiketi yazılır.
        /// </summary>
        private static Cizim Aksonometri(PlatformHesap h)
        {
            var m = h.M; var c = new Cizim { S = S50 }; var z = h.Duzen;
            // bakış, platformun alçak (ön) tarafından: kot değişen yerlerdeki çift kiriş (alt kademenin arka kirişi + üst kademenin ön kirişi) görünür kalır
            var enBuyuk = m.Bloklar.OrderByDescending(q => q.Kademeler.Count).ThenByDescending(q => q.A.Alan).First();
            bool yukselen = enBuyuk.Kademeler[^1].K.Z >= enBuyuk.Kademeler[0].K.Z;
            double az = (yukselen ? -32 : 32) * Math.PI / 180, el = 28 * Math.PI / 180;
            var eR = new P3(Math.Cos(az), Math.Sin(az), 0);                                              // ekran sağı
            var eU = new P3(-Math.Sin(az) * Math.Sin(el), Math.Cos(az) * Math.Sin(el), Math.Cos(el));    // ekran yukarısı
            var eN = new P3(Math.Sin(az) * Math.Cos(el), -Math.Cos(az) * Math.Cos(el), Math.Sin(el));    // izleyiciye doğru
            static double Nk(P3 a, P3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            static P3 Cp(P3 a, P3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
            (double U, double V, double N) Pr(P3 p) => (Nk(p, eR), Nk(p, eU), Nk(p, eN));

            var kenarlar = new List<(double U0, double V0, double N0, double U1, double V1, double N1, Katman K)>();
            var yuzler = new List<(double[] U, double[] V, double A, double B, double C, double X0, double Y0, double X1, double Y1)>();
            void Kenar(P3 a, P3 b, Katman k) { var p = Pr(a); var q = Pr(b); kenarlar.Add((p.U, p.V, p.N, q.U, q.V, q.N, k)); }
            // kutu: eksen a → b, kesit gen (yatay) × yuk (düşey; düşey elemanda x × y)
            void Kutu(P3 a, P3 b, double gen, double yuk, Katman k)
            {
                var d = b - a; double l = d.Boy; if (l < 1e-6) return;
                var ex = d * (1 / l); P3 ey, ez;
                if (Math.Abs(ex.Z) > 0.999) { ey = new P3(1, 0, 0); ez = new P3(0, 1, 0); }
                else { ey = Cp(new P3(0, 0, 1), ex); ey = ey * (1 / ey.Boy); ez = Cp(ex, ey); }
                var kose = new P3[8];
                for (int i = 0; i < 8; i++)
                {
                    int q = i % 4; double sy = q is 0 or 3 ? -1 : 1, sz = q < 2 ? -1 : 1;
                    kose[i] = (i < 4 ? a : b) + ey * (sy * gen / 2) + ez * (sz * yuk / 2);
                }
                foreach (var (i, j) in new[] { (0, 1), (1, 2), (2, 3), (3, 0), (4, 5), (5, 6), (6, 7), (7, 4), (0, 4), (1, 5), (2, 6), (3, 7) }) Kenar(kose[i], kose[j], k);
                var orta = (a + b) * 0.5;
                foreach (var f in new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 } })
                {
                    var n = Cp(kose[f[1]] - kose[f[0]], kose[f[2]] - kose[f[0]]);
                    var fo = (kose[f[0]] + kose[f[2]]) * 0.5;
                    if (Nk(n, fo - orta) < 0) n = n * -1;
                    if (Nk(n, eN) <= 1e-9 * n.Boy) continue;                                           // arka yüz: örtmez
                    var pr = f.Select(i => Pr(kose[i])).ToArray();
                    // düzlem derinliği: N = A·U + B·V + C (üç köşeden)
                    double u1 = pr[1].U - pr[0].U, v1 = pr[1].V - pr[0].V, n1 = pr[1].N - pr[0].N, u2 = pr[2].U - pr[0].U, v2 = pr[2].V - pr[0].V, n2 = pr[2].N - pr[0].N, det = u1 * v2 - u2 * v1;
                    if (Math.Abs(det) < 1e-12) continue;
                    double A = (n1 * v2 - n2 * v1) / det, B = (u1 * n2 - u2 * n1) / det, C = pr[0].N - A * pr[0].U - B * pr[0].V;
                    var U = pr.Select(q => q.U).ToArray(); var V = pr.Select(q => q.V).ToArray();
                    if (det < 0) { Array.Reverse(U); Array.Reverse(V); }                                 // saat yönünün tersine
                    yuzler.Add((U, V, A, B, C, U.Min(), V.Min(), U.Max(), V.Max()));
                }
            }

            double bk = Math.Max(m.Kolon.H, m.Kolon.B) / 1000, ha = m.Ana.H / 1000, ba = m.Ana.B / 1000, tl = z.T / 1000, bc = m.Capraz.H / 1000;
            foreach (var b in m.Bloklar)
            {
                // zemin izi (plan sınırı)
                for (int i = 0; i < b.A.Plan.Count; i++)
                {
                    var p0 = b.A.Plan[i]; var p1 = b.A.Plan[(i + 1) % b.A.Plan.Count];
                    double Zm(P2 q) => h.A.Zemin(b.A, Math.Clamp(q.X, b.A.X0 + 0.001, b.A.X1 - 0.001), b.Kademeler.Min(k => k.K.Z));
                    Kenar(new P3(p0.X, p0.Y, Zm(p0)), new P3(p1.X, p1.Y, Zm(p1)), Katmanlar.Mimari);
                }
                foreach (var u in b.Uyeler)
                {
                    var a0 = u.D[0].P; var a1 = u.D[^1].P;
                    switch (u.Tur)
                    {
                        case ElemanTuru.Kolon:
                            Kutu(new P3(a0.X, a0.Y, a0.Z), new P3(a0.X, a0.Y, a0.Z + tl), z.B / 1000, z.L / 1000, Katmanlar.Levha);
                            Kutu(new P3(a0.X, a0.Y, a0.Z + tl), new P3(a0.X, a0.Y, b.Ist[u.Ist].ZUst), bk, bk, KKolon);
                            break;
                        case ElemanTuru.Capraz:
                            if (u.Parca == 2)
                            {
                                // kesilen çapraz: sürekli çubuğun yüzlerinde biten iki parça
                                var yon = (u.CizB - u.CizA) * (1 / (u.CizB - u.CizA).Boy);
                                Kutu(u.CizA, u.Orta - yon * u.KesimPayi, m.Capraz.B / 1000, bc, KCapraz); Kutu(u.Orta + yon * u.KesimPayi, u.CizB, m.Capraz.B / 1000, bc, KCapraz);
                            }
                            else Kutu(u.CizA, u.CizB, m.Capraz.B / 1000, bc, KCapraz);
                            break;
                        default:
                            double ust = b.Kademeler[u.Kad].ZUst, hk = u.K.H / 1000, bw = u.K.B / 1000;
                            if (u.Enine)
                            {
                                double yuz = u.Tur == ElemanTuru.Ana && Math.Abs(u.XCizim - a0.X) < 1e-6 ? bk / 2 : ba / 2;
                                Kutu(new P3(u.XCizim, a0.Y + yuz, ust - hk / 2), new P3(u.XCizim, a1.Y - yuz, ust - hk / 2), bw, hk, u.Tur == ElemanTuru.Ana ? KKiris : KTali);
                            }
                            else Kutu(new P3(a0.X + bk / 2, a0.Y, ust - hk / 2), new P3(a1.X - bk / 2, a0.Y, ust - hk / 2), bw, hk, KKiris);
                            break;
                    }
                }
            }
            if (kenarlar.Count == 0) return c;

            // yüzler ekran ızgarasına dağıtılır (her kenar yalnız yakınındaki yüzlerle karşılaştırılır)
            double gx0 = kenarlar.Min(k => Math.Min(k.U0, k.U1)), gy0 = kenarlar.Min(k => Math.Min(k.V0, k.V1)), gx1 = kenarlar.Max(k => Math.Max(k.U0, k.U1)), gy1 = kenarlar.Max(k => Math.Max(k.V0, k.V1));
            const double hucre = 0.5;
            int nx = Math.Max(1, (int)Math.Ceiling((gx1 - gx0) / hucre)), ny = Math.Max(1, (int)Math.Ceiling((gy1 - gy0) / hucre));
            var izgara = new List<int>[nx * ny];
            int Hx(double x) => Math.Clamp((int)((x - gx0) / hucre), 0, nx - 1); int Hy(double y) => Math.Clamp((int)((y - gy0) / hucre), 0, ny - 1);
            for (int f = 0; f < yuzler.Count; f++)
                for (int ix = Hx(yuzler[f].X0); ix <= Hx(yuzler[f].X1); ix++)
                    for (int iy = Hy(yuzler[f].Y0); iy <= Hy(yuzler[f].Y1); iy++) (izgara[ix + iy * nx] ??= new List<int>()).Add(f);
            var damga = new int[yuzler.Count]; int sira = 0;
            const double eps = 0.004;
            var gizli = new List<(double, double)>();
            foreach (var k in kenarlar)
            {
                double du = k.U1 - k.U0, dv = k.V1 - k.V0, dn = k.N1 - k.N0, boy = Math.Sqrt(du * du + dv * dv);
                if (boy < 1e-6) continue;                                                              // izleyiciye dik kenar: nokta
                gizli.Clear(); sira++;
                double ex0 = Math.Min(k.U0, k.U1), ex1 = Math.Max(k.U0, k.U1), ey0 = Math.Min(k.V0, k.V1), ey1 = Math.Max(k.V0, k.V1);
                for (int ix = Hx(ex0); ix <= Hx(ex1); ix++)
                    for (int iy = Hy(ey0); iy <= Hy(ey1); iy++)
                    {
                        var liste = izgara[ix + iy * nx]; if (liste == null) continue;
                        foreach (int f in liste)
                        {
                            if (damga[f] == sira) continue; damga[f] = sira;
                            var y = yuzler[f];
                            if (y.X1 < ex0 || y.X0 > ex1 || y.Y1 < ey0 || y.Y0 > ey1) continue;
                            // kenarın dışbükey dörtgen içindeki parçası
                            double t0 = 0, t1 = 1; bool var = true;
                            for (int i = 0; i < 4 && var; i++)
                            {
                                int j = (i + 1) % 4; double qx = y.U[j] - y.U[i], qy = y.V[j] - y.V[i];
                                double a0 = qx * (k.V0 - y.V[i]) - qy * (k.U0 - y.U[i]), a1 = qx * dv - qy * du;      // içeride: a0 + a1·t ≥ 0
                                if (Math.Abs(a1) < 1e-14) { if (a0 < 0) var = false; }
                                else if (a1 > 0) t0 = Math.Max(t0, -a0 / a1); else t1 = Math.Min(t1, -a0 / a1);
                                if (t1 - t0 < 1e-9) var = false;
                            }
                            if (!var) continue;
                            // yüz, kenardan eps'ten fazla öndeyse gizler: g(t) = yüz derinliği − kenar derinliği
                            double g0 = y.A * k.U0 + y.B * k.V0 + y.C - k.N0, g1 = y.A * du + y.B * dv - dn;
                            if (Math.Abs(g1) < 1e-14) { if (g0 <= eps) continue; }
                            else if (g1 > 0) t0 = Math.Max(t0, (eps - g0) / g1); else t1 = Math.Min(t1, (eps - g0) / g1);
                            if (t1 - t0 > 1e-9) gizli.Add((t0, t1));
                        }
                    }
                gizli.Sort();
                double t = 0;
                void Parca(double a, double b2) { if ((b2 - a) * boy * S50 > 0.4) c.Cizgi(k.K, k.U0 + du * a, k.V0 + dv * a, k.U0 + du * b2, k.V0 + dv * b2); }
                foreach (var (a, b2) in gizli) { if (a > t) Parca(t, a); t = Math.Max(t, b2); }
                if (t < 1) Parca(t, 1);
            }

            // örnek kesit etiketleri: en çok kademeli parçanın izleyiciye yakın (ilk) hattında, aralıklı elemanlar
            var bl = m.Bloklar.OrderByDescending(b => b.Kademeler.Count).ThenByDescending(b => b.A.Alan).First();
            int hat0 = bl.Kolonlar.Min(u => u.Hat);
            var onKolon = bl.Kolonlar.Where(u => u.Hat == hat0).OrderBy(u => u.D[0].P.X).ToList();
            double vAlt = gy0 - 0.45; int et = 0;
            // etiket, elemanın altındaki zemin izinin hemen önüne (aşağısına) yazılır; komşu etiketler iki satıra şaşırtılır
            void Etk(P3 nokta, string metin) { var p = Pr(nokta); var zp = Pr(new P3(nokta.X, bl.A.Y0 - 0.25, bl.ZeminEnAlcak)); c.Etiket(p.U, p.V, p.U + 0.30, Math.Min(p.V, zp.V) - 0.35 - (et++ % 2) * 0.30, metin, Yh); }
            Uye Sec(double oran) => onKolon[Math.Clamp((int)Math.Round(oran * (onKolon.Count - 1)), 0, onKolon.Count - 1)];
            if (onKolon.Count > 0)
            {
                var k1 = Sec(0.30); Etk(new P3(k1.D[0].P.X, k1.D[0].P.Y - bk / 2, (k1.D[0].P.Z + bl.Ist[k1.Ist].ZUst) / 2), $"KOLON {m.Kolon.Ad}");
                var an = bl.Uyeler.Where(u => u.Tur == ElemanTuru.Ana && !u.Enine && u.Hat == hat0).OrderBy(u => Math.Abs(u.D[0].P.X - Sec(0.48).D[0].P.X)).FirstOrDefault();
                if (an != null) Etk(new P3((an.D[0].P.X + an.D[^1].P.X) / 2, an.D[0].P.Y - ba / 2, bl.Kademeler[an.Kad].ZUst - ha / 2), $"ANA KİRİŞ {m.Ana.Ad}");
                var ta = bl.Uyeler.Where(u => u.Tur == ElemanTuru.Tali && u.Hat == hat0).OrderBy(u => Math.Abs(u.XCizim - Sec(0.64).D[0].P.X)).FirstOrDefault();
                if (ta != null) Etk(new P3(ta.XCizim, ta.D[0].P.Y + ba / 2 + 0.05, bl.Kademeler[ta.Kad].ZUst - ta.K.H / 2000), $"TALİ KİRİŞ {m.Tali.Ad}");
                var cp = bl.Uyeler.Where(u => u.Tur == ElemanTuru.Capraz && u.Panel.Yon == 'X' && u.Hat == hat0).OrderByDescending(u => u.CizA.X).FirstOrDefault() ?? bl.Uyeler.FirstOrDefault(u => u.Tur == ElemanTuru.Capraz);
                if (cp != null) Etk((cp.CizA + cp.CizB) * 0.5, $"ÇAPRAZ {m.Capraz.Ad}");
                var k2 = Sec(0.12); Etk(new P3(k2.D[0].P.X, k2.D[0].P.Y - z.L / 2000, k2.D[0].P.Z + tl / 2), $"TABAN LEVHASI {z.Levha}");
            }
            Baslik(c, "AKSONOMETRİK GÖRÜNÜŞ (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ detaylar
        private static void Detaylar(PlatformHesap h, List<Cizim> liste)
        {
            var m = h.M; var g = h.G; var z = h.Duzen;
            double bk = Math.Max(m.Kolon.H, m.Kolon.B) / 1000, ha = m.Ana.H / 1000, ba = m.Ana.B / 1000, bt = m.Tali.B / 1000, ht = m.Tali.H / 1000, tl = z.T / 1000, pay = Math.Max(0, g.KenarPayi) / 1000;
            var tas = m.Katmanlar.Where(k => k.Tasiyici).ToList();

            // --- 1) kademe kesiti: en çok kademeli parçanın ortasındaki rıht
            var bl = m.Bloklar.OrderByDescending(b => b.Kademeler.Count).First();
            if (bl.Kademeler.Count >= 2)
            {
                var c = new Cizim { S = S10 };
                int k0 = Math.Max(0, bl.Kademeler.Count / 2 - 1);
                var alt = bl.Kademeler[k0].K.Z <= bl.Kademeler[k0 + 1].K.Z ? bl.Kademeler[k0] : bl.Kademeler[k0 + 1]; var ust = alt == bl.Kademeler[k0] ? bl.Kademeler[k0 + 1] : bl.Kademeler[k0];
                var s = bl.Ist.First(q => q.Riht && q.Kad.Contains(alt.No) && q.Kad.Contains(ust.No));
                int yon = s.X > s.DuzlemX ? 1 : -1;                  // üst kademe hangi yanda
                double xr = s.DuzlemX, gen = 0.75, zAlt = alt.ZUst - 0.45;
                // yerel eksen: u = (x − xr)·yon (üst kademe sağda)
                double U(double x) => (x - xr) * yon;
                // bitmiş yüzey ve kaplama katmanları
                void Katman(KademeM km, double u0, double u1)
                {
                    double zz = km.ZUst;
                    foreach (var kt in m.Katmanlar) { c.Dikdortgen(kt.Tasiyici ? KKademe : Katmanlar.Mimari, u0, zz, u1, zz + kt.Kalinlik / 1000); zz += kt.Kalinlik / 1000; }
                    if (g.IlaveKaplamaKalinligi > 0) c.Dikdortgen(Katmanlar.Mimari, u0, zz, u1, zz + g.IlaveKaplamaKalinligi / 1000);
                }
                Katman(alt, -gen, 0); Katman(ust, 0, gen);
                // alın (rıht) kapaması: taşıyıcı levha kalınlığında, rıht düzleminin gerisinde
                double ta = Math.Max(0.006, Math.Min(pay, tas.Sum(q => q.Kalinlik) / 1000));
                c.Dikdortgen(KKademe, 0, alt.K.Z, ta, ust.ZUst);
                // kolon (üst kademe altında), kirişler
                double uk = U(s.X);
                c.Dikdortgen(KKolon, uk - bk / 2, zAlt, uk + bk / 2, ust.ZUst);
                c.Cizgi(Katmanlar.Gizli, uk - bk / 2 - 0.04, zAlt, uk + bk / 2 + 0.04, zAlt);
                c.Dikdortgen(KKiris, uk + bk / 2, ust.ZUst - ha, gen, ust.ZUst);
                c.Dikdortgen(KKiris, -gen, alt.ZUst - ha, uk - bk / 2, alt.ZUst);
                // enine kiriş kesitleri: aks üzerindekiler ana kiriş (kolondan kolona), aradakiler tali kiriş
                foreach (var km in new[] { alt, ust })
                    foreach (var t in km.Tali)
                    {
                        var ks = t.Aks ? m.Ana : m.Tali; double bw = ks.B / 1000, hw = ks.H / 1000, u = U(t.XCizim);
                        if (u < -gen + bw / 2 || u > gen - bw / 2) continue;
                        if (Math.Abs(t.XCizim - s.X) < 1e-6) { c.Kesikli(Katmanlar.Gizli, u - bw / 2, km.ZUst - hw, u + bw / 2, km.ZUst - hw, 6, 3); continue; }   // kolonun arkasında
                        c.Dikdortgen(t.Aks ? KKiris : KTali, u - bw / 2, km.ZUst - hw, u + bw / 2, km.ZUst);
                    }
                // ölçü ve etiketler
                Olc(c, gen + 0.05, alt.K.Z, gen + 0.05, ust.K.Z, -0.10);
                Olc(c, -gen - 0.02, alt.ZUst, -gen - 0.02, alt.K.Z, 0.10, Mm(m.KaplamaH));
                var ua = alt.Tali.Select(t => U(t.XCizim)).Where(u => u < 0 && u > -gen).OrderBy(u => u).ToList();
                for (int i = 0; i + 1 < ua.Count; i++) Olc(c, ua[i], alt.ZUst - ha - 0.06, ua[i + 1], alt.ZUst - ha - 0.06, -0.08);
                KotIsareti(c, -gen + 0.14, alt.K.Z, m.Kot(alt.K.Z)); KotIsareti(c, gen - 0.42, ust.K.Z, m.Kot(ust.K.Z));
                c.Etiket(gen * 0.55, ust.K.Z, gen * 0.30, ust.K.Z + 0.22, string.Join(" + ", m.Katmanlar.AsEnumerable().Reverse().Select(q => q.Ad)), Yh);
                c.Etiket(uk + bk / 2 + 0.20, ust.ZUst - ha / 2, uk + bk / 2 + 0.30, ust.ZUst - ha - 0.20, $"ANA KİRİŞ {m.Ana.Ad} (BOYUNA)", Yh);
                c.Etiket(uk, zAlt + 0.12, uk + 0.25, zAlt + 0.05, $"KOLON {m.Kolon.Ad}", Yh);
                var uTali = alt.Tali.Where(t => !t.Aks).Select(t => U(t.XCizim)).Where(u => u < 0 && u > -gen).OrderByDescending(u => u).ToList();
                if (uTali.Count > 0) c.Etiket(uTali[0], alt.ZUst - ht / 2, uTali[0] - 0.10, alt.ZUst - ha - 0.30, $"TALİ KİRİŞ {m.Tali.Ad}", Yh);
                var uAks = alt.Tali.Where(t => t.Aks && Math.Abs(t.XCizim - s.X) > 1e-6).Select(t => U(t.XCizim)).Where(u => u < 0 && u > -gen).OrderByDescending(u => u).ToList();
                if (uAks.Count > 0) c.Etiket(uAks[0], alt.ZUst - ha / 2, uAks[0] - 0.22, alt.ZUst - ha - 0.44, $"ANA KİRİŞ {m.Ana.Ad} (ENİNE, KOLONDAN KOLONA)", Yh);
                c.Etiket(ta / 2, (alt.K.Z + ust.ZUst) / 2, -0.28, (alt.K.Z + ust.ZUst) / 2 + 0.10, "ALIN KAPAMASI", Yh);
                KaynakSimgesi(c, uk - bk / 2, alt.ZUst - ha, -1); KaynakSimgesi(c, uk + bk / 2, ust.ZUst - ha);
                Baslik(c, "KADEME KESİTİ DETAYI (1:10)");
                liste.Add(c);
            }

            // --- 2) kolon ayağı: görünüş + plan
            {
                var c = new Cizim { S = S10 };
                double td = Math.Min(m.DosemeKalinligi / 1000, 0.30), gen = Math.Max(z.B, z.L) / 2000 + 0.16, hk = 0.30;
                c.Coklu(Katmanlar.Beton, true, (-gen, 0), (gen, 0), (gen, -td), (-gen, -td));
                c.Dikdortgen(Katmanlar.Levha, -z.B / 2000, 0, z.B / 2000, tl);
                c.Dikdortgen(KKolon, -bk / 2, tl, bk / 2, hk);
                c.Cizgi(Katmanlar.Gizli, -bk / 2 - 0.03, hk, bk / 2 + 0.03, hk);
                for (int ix = 0; ix < z.Nx; ix++)
                {
                    double xa = -z.B / 2000 + (z.KenarX + ix * z.Sx) / 1000, d2 = z.D / 2000;
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d2, -z.Hef / 1000, xa + d2, tl + 0.025);
                    c.Dikdortgen(Katmanlar.Ankraj, xa - d2 * 1.9, tl, xa + d2 * 1.9, tl + 0.012);
                }
                Olc(c, gen + 0.02, -z.Hef / 1000, gen + 0.02, 0, -0.07, $"hef {z.Hef:0}");
                Olc(c, -gen - 0.02, -td, -gen - 0.02, 0, 0.07, Mm(td));
                Olc(c, -z.B / 2000, -td - 0.05, z.B / 2000, -td - 0.05, -0.05);
                KaynakSimgesi(c, bk / 2, tl);
                c.Etiket(bk / 2 + 0.004, tl + 0.004, bk / 2 + 0.10, tl + 0.12, $"ÇEVRE KÖŞE KAYNAĞI a = {N(h.KaynakKolon, 1)} mm", Yh);
                c.Etiket(0, hk - 0.05, bk / 2 + 0.10, hk - 0.02, $"KOLON {m.Kolon.Ad}", Yh);
                c.Etiket(z.B / 2000 - 0.01, tl / 2, z.B / 2000 + 0.08, -0.05 - td * 0 + 0.0, z.Levha, Yh);
                c.Etiket(-z.B / 2000 + z.KenarX / 1000, -z.Hef / 2000, -gen - 0.10, -z.Hef / 2000 - 0.02, $"{z.Adet} M{z.D:0} ({g.AnkrajSinifi}) KİMYASAL ANKRAJ", Yh);
                // plan (sağda)
                double ox = gen + 0.55 + z.B / 2000, oy = -td / 2 + 0.05;
                c.Dikdortgen(Katmanlar.Levha, ox - z.B / 2000, oy - z.L / 2000, ox + z.B / 2000, oy + z.L / 2000);
                c.Dikdortgen(KKolon, ox - m.Kolon.B / 2000, oy - m.Kolon.H / 2000, ox + m.Kolon.B / 2000, oy + m.Kolon.H / 2000);
                c.Dikdortgen(KKolon, ox - m.Kolon.B / 2000 + m.Kolon.Tw / 1000, oy - m.Kolon.H / 2000 + m.Kolon.Tw / 1000, ox + m.Kolon.B / 2000 - m.Kolon.Tw / 1000, oy + m.Kolon.H / 2000 - m.Kolon.Tw / 1000);
                for (int ix = 0; ix < z.Nx; ix++) for (int iy = 0; iy < z.Ny; iy++)
                    c.Daire(Katmanlar.Ankraj, ox - z.B / 2000 + (z.KenarX + ix * z.Sx) / 1000, oy - z.L / 2000 + (z.KenarY + iy * z.Sy) / 1000, (z.D + 2) / 2000);
                double yo = oy - z.L / 2000 - 0.04, xl = ox - z.B / 2000;
                Olc(c, xl, yo, xl + z.KenarX / 1000, yo, -0.03); Olc(c, xl + z.KenarX / 1000, yo, xl + (z.KenarX + z.Sx) / 1000, yo, -0.03); Olc(c, xl + (z.KenarX + z.Sx) / 1000, yo, xl + z.B / 1000, yo, -0.03);
                double xo = ox + z.B / 2000 + 0.04, yl = oy - z.L / 2000;
                Olc(c, xo, yl, xo, yl + z.KenarY / 1000, 0.03);
                for (int iy = 0; iy + 1 < z.Ny; iy++) Olc(c, xo, yl + (z.KenarY + iy * z.Sy) / 1000, xo, yl + (z.KenarY + (iy + 1) * z.Sy) / 1000, 0.03);
                Olc(c, xo, yl + (z.KenarY + (z.Ny - 1) * z.Sy) / 1000, xo, yl + z.L / 1000, 0.03);
                c.Yazi(Katmanlar.Yazi, ox, oy + z.L / 2000 + 0.03, Yh, $"DELİK Ø{z.D + 2:0}", 0, 1);
                Baslik(c, "KOLON AYAĞI VE ANKRAJ DETAYI (1:10)");
                liste.Add(c);
            }

            // --- 2b) ankraj vidası (saplama) detayı: çatı ve merdivenle ortak çizici
            {
                var hrv = KimyasalHarclar.Bul(g.KimyasalHarc);
                var cv = AnkrajVidaDetayi.Ciz(z.D, z.Hef, z.T, g.AnkrajSinifi, hrv.Ad, DwgYazici.OlcuStil, 9, AnkrajVidaDetayi.Notlar(z.D, z.Hef, z.T, g.AnkrajSinifi, hrv.Ad, hrv.Tau, hrv.Urunler));
                Baslik(cv, "ANKRAJ VİDASI (SAPLAMA) DETAYI (1:2)");
                liste.Add(cv);
            }

            // --- 3) kolon – kiriş birleşimi (plan)
            {
                var c = new Cizim { S = S10 };
                double l = 0.30, lx = 0.62, xt = 0.44;
                c.Dikdortgen(KKolon, -bk / 2, -bk / 2, bk / 2, bk / 2);
                c.Dikdortgen(KKolon, -bk / 2 + m.Kolon.Tw / 1000, -bk / 2 + m.Kolon.Tw / 1000, bk / 2 - m.Kolon.Tw / 1000, bk / 2 - m.Kolon.Tw / 1000);
                // kolondan kolona dört yönde ana kiriş; sağdaki ana kirişe bir tali kiriş bağlanır
                c.Coklu(KKiris, false, (bk / 2, -ba / 2), (lx, -ba / 2)); c.Coklu(KKiris, false, (bk / 2, ba / 2), (xt - bt / 2, ba / 2)); c.Coklu(KKiris, false, (xt + bt / 2, ba / 2), (lx, ba / 2));
                c.Coklu(KKiris, false, (-bk / 2, -ba / 2), (-l, -ba / 2)); c.Coklu(KKiris, false, (-bk / 2, ba / 2), (-l, ba / 2));
                c.Coklu(KKiris, false, (-ba / 2, bk / 2), (-ba / 2, l)); c.Coklu(KKiris, false, (ba / 2, bk / 2), (ba / 2, l));
                c.Coklu(KKiris, false, (-ba / 2, -bk / 2), (-ba / 2, -l)); c.Coklu(KKiris, false, (ba / 2, -bk / 2), (ba / 2, -l));
                c.Coklu(KTali, false, (xt - bt / 2, ba / 2), (xt - bt / 2, l)); c.Coklu(KTali, false, (xt + bt / 2, ba / 2), (xt + bt / 2, l));
                c.Cizgi(KTali, xt - bt / 2, ba / 2, xt + bt / 2, ba / 2);
                foreach (var (x1, y1, x2, y2) in new[] { (lx, -ba / 2 - 0.02, lx, ba / 2 + 0.02), (-l, -ba / 2 - 0.02, -l, ba / 2 + 0.02), (-ba / 2 - 0.02, l, ba / 2 + 0.02, l), (-ba / 2 - 0.02, -l, ba / 2 + 0.02, -l), (xt - bt / 2 - 0.02, l, xt + bt / 2 + 0.02, l) }) c.Cizgi(Katmanlar.Gizli, x1, y1, x2, y2);
                KaynakSimgesi(c, bk / 2, ba / 2); KaynakSimgesi(c, ba / 2, bk / 2); KaynakSimgesi(c, xt + bt / 2, ba / 2);
                c.Etiket(lx * 0.9, -ba / 2, lx * 0.80, -ba / 2 - 0.16, $"ANA KİRİŞ {m.Ana.Ad} (KOLONDAN KOLONA)", Yh);
                c.Etiket(ba / 2, l * 0.8, ba / 2 + 0.08, l + 0.06, $"ANA KİRİŞ {m.Ana.Ad}", Yh);
                c.Etiket(xt + bt / 2, l * 0.7, xt + bt / 2 + 0.08, l * 0.85, $"TALİ KİRİŞ {m.Tali.Ad} (a = {N(h.KaynakTali, 1)} mm)", Yh);
                c.Etiket(-bk / 2 + 0.01, -bk / 2 + 0.01, -l * 1.2, -l * 0.75, $"KOLON {m.Kolon.Ad}", Yh);
                c.Etiket(bk / 2 + 0.003, -ba / 2, l * 0.3, -l * 1.15, $"KİRİŞ UÇLARI ÇEVRE KÖŞE KAYNAĞI a = {N(h.KaynakKiris, 1)} mm", Yh);
                Baslik(c, "KOLON – KİRİŞ BİRLEŞİMİ, PLAN (1:10)");
                liste.Add(c);
            }

            // --- 4) çapraz gözü (en yüksek çaprazlı göz), gerçek ölçüleriyle
            var pn = m.Bloklar.SelectMany(b => b.Paneller).Where(p => p.Tip != CaprazTipi.Yok).OrderByDescending(p => p.H).FirstOrDefault();
            if (pn != null)
            {
                var c = new Cizim { S = S20 }; double bc = m.Capraz.H / 1000; var pb = pn.B;
                Func<P3, double> U = pn.Yon == 'X' ? q => q.X : q => q.Y;
                double u0 = U(pn.A0.P), u1 = U(pn.B0.P), zTop = pn.A1.P.Z + ha / 2, zem = Math.Min(pn.A0.P.Z, pn.B0.P.Z);
                c.Coklu(Katmanlar.Beton, false, (u0 - 0.35, pn.A0.P.Z), (u0 + (u1 - u0) / 2, pn.A0.P.Z), (u0 + (u1 - u0) / 2, pn.B0.P.Z), (u1 + 0.35, pn.B0.P.Z));
                foreach (var (uk, kol) in new[] { (u0, pn.KA), (u1, pn.KB) })
                {
                    double zk = kol.D[0].P.Z, ustK = Math.Min(pb.Ist[kol.Ist].ZUst, zTop + 0.22);
                    c.Dikdortgen(Katmanlar.Levha, uk - z.B / 2000, zk, uk + z.B / 2000, zk + tl);
                    c.Dikdortgen(KKolon, uk - bk / 2, zk + tl, uk + bk / 2, ustK);
                    if (pb.Ist[kol.Ist].ZUst > ustK + 1e-6) c.Cizgi(Katmanlar.Gizli, uk - bk / 2 - 0.04, ustK, uk + bk / 2 + 0.04, ustK);
                }
                c.Dikdortgen(KKiris, u0 + bk / 2, zTop - ha, u1 - bk / 2, zTop);
                CaprazCiz(c, pb, pn, bc, U, false);
                var cs = pb.Uyeler.Where(q => q.Tur == ElemanTuru.Capraz && q.Panel == pn).ToList();
                if (cs.Count > 0)
                {
                    var br = cs[0]; double ua = U(br.CizA), ub = U(br.CizB), e = bc / Math.Cos(Math.Atan2(br.CizB.Z - br.CizA.Z, Math.Abs(ub - ua))) / 2;
                    int ya = ua < ub ? -1 : 1;                                   // alt ucun bulunduğu kolonun dış yanı
                    double xa = ua + ya * (bk + 0.06), xb = ub - ya * (bk + 0.06);
                    double zLev = (ya < 0 ? pn.A0.P.Z : pn.B0.P.Z) + tl;
                    Olc(c, xa, zLev, xa, br.CizA.Z - e, ya < 0 ? 0.06 : -0.06);
                    Olc(c, xb, br.CizB.Z + e, xb, zTop - ha, ya < 0 ? -0.06 : 0.06);
                    KaynakSimgesi(c, ua, br.CizA.Z + e, -ya); KaynakSimgesi(c, ub, br.CizB.Z - e - 9 / S20, ya);
                    c.Etiket(ua + (ub - ua) * 0.30, br.CizA.Z + (br.CizB.Z - br.CizA.Z) * 0.30, ua + (ub - ua) * 0.42, zem - 0.30, $"ÇAPRAZ {m.Capraz.Ad}", Yh);
                    c.Etiket(ua, br.CizA.Z, ua + 0.10, zem - 0.50, $"UÇLAR KOLON YÜZÜNE ÇEVRE KÖŞE KAYNAĞI a = {N(h.KaynakCapraz, 1)} mm", Yh);
                    if (cs.Count > 1 && cs[1].Parca == 2)
                    {
                        double uo = U(cs[1].Orta), zo = cs[1].Orta.Z;
                        KaynakSimgesi(c, uo + bc * 0.9, zo + bc * 0.15); KaynakSimgesi(c, uo - bc * 0.9, zo - bc * 0.15 - 9 / S20, -1);
                        c.Etiket(uo, zo, uo + 0.25, zTop + 0.30, $"ORTA BİRLEŞİM: {br.Poz} SÜREKLİ, {cs[1].Poz} İKİ PARÇA – UÇLARI GÖNYE KESİLİP ÇEVRE KAYNAK a = {N(HesapA(m), 1)} mm", Yh);
                    }
                }
                Olc(c, u0, zem - 0.14, u1, zem - 0.14, 0);
                Baslik(c, "ÇAPRAZ GÖZÜ DETAYI (1:20)");
                liste.Add(c);
            }
        }

        // ------------------------------------------------------------------ tablolar
        private static Cizim Tablolar(PlatformHesap h, PlatformPafta p)
        {
            var c = new Cizim();
            var g = h.G; var m = h.M;
            double w = SutunGen + 150, y = 0, sh = 26;
            void Bas(string t)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh - 6, w, y);
                c.Yazi(Katmanlar.TabloBaslik1, w / 2, y - (sh + 6) / 2, 15, t, 0, 1, true);
                y -= sh + 6;
            }
            void Satir(double[] oran, params string[] hucre)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y);
                double x = 0;
                for (int i = 0; i < hucre.Length; i++)
                {
                    if (i > 0) c.Cizgi(Katmanlar.Tablo, x, y - sh, x, y);
                    c.Yazi(Katmanlar.TabloYazi, x + 6, y - sh / 2, 10, hucre[i], 0, 0, true);
                    x += w * oran[i];
                }
                y -= sh;
            }
            var iki = new[] { 0.34, 0.66 };
            Bas("PLATFORM BİLGİLERİ");
            foreach (var b in m.Bloklar)
                Satir(iki, $"{b.Ad} parçası", $"{N(b.A.Alan, 1)} m², {b.Kademeler.Count} kademe, kot {KotYazi(m.Kot(b.Kademeler.Min(k => k.K.Z)))} … {KotYazi(m.Kot(b.Kademeler.Max(k => k.K.Z)))}, zemin {KotYazi(m.Kot(b.ZeminEnAlcak))}");
            Satir(iki, "Kolon / ana kiriş / tali kiriş / çapraz", $"{m.Kolon.Ad} / {m.Ana.Ad} / {m.Tali.Ad} / {(m.TumUyeler.Any(u => u.Tur == ElemanTuru.Capraz) ? m.Capraz.Ad : "—")}");
            Satir(iki, "Döşeme kaplaması (alttan üste)", string.Join(" + ", m.Katmanlar.Select(k => k.Ad)) + $" (toplam {N(m.KaplamaH * 1000, 0)} mm)");
            Satir(iki, "Tali kiriş aralığı", $"en çok {N(h.Levha.D["s"] / 10, 0)} cm (eksenden eksene)");
            Satir(iki, "Kullanım", g.Kullanim);
            Satir(iki, "Yükler", $"Kaplama {N(m.KaplamaYuk)} + ilave sabit {N(g.IlaveSabitYuk)} kN/m²; hareketli {string.Join(" / ", m.Bloklar.Select(b => N(b.Q)).Distinct())} kN/m²");
            Satir(iki, "Yatay yükler", $"Deprem {N(g.DepremKatsayisi)}·(G + 0,6Q); kalabalık salınımı %{N(g.KalabalikYatayYuzde, 1)}·Q");
            Satir(iki, "Malzeme", $"Çelik {m.Celik.Ad}, döşeme betonu {g.Beton}, ankraj saplaması {g.AnkrajSinifi}, elektrot E42 (FEXX = 420 MPa)");
            Satir(iki, "Kolon ayağı", h.Duzen.Tanim + " mm");
            { var hr = KimyasalHarclar.Bul(g.KimyasalHarc); Satir(iki, "Kimyasal ankraj", $"{hr.Ad}, τRk,cr ≥ {N(hr.Tau, 1)} MPa (çatlamış beton, ETA)"); Satir(iki, "Uygun ürünler", hr.Urunler); }
            y -= 12;
            Bas("NOTLAR");
            foreach (var n in new[]
            {
                "Kotlar bitmiş döşeme (kaplama üstü) kotudur; çelik üstü bu kotun kaplama kalınlığı kadar altındadır.",
                "Çelik taşıyıcı, plan sınırının ve kesit çizgisinin içindedir: kenar aksları taban levhası ve kapama payı kadar içeri alınmıştır.",
                "Kolonlar her rıht hizasında yüksek kademenin altındadır; alt kademenin kirişleri kolon yüzüne, üst kademenin kirişleri kolon başına bağlanır.",
                "Kolondan kolona giden kirişler (her iki doğrultuda) ana kiriş kesitinde, ana kirişlerin arasına atılanlar tali kiriş kesitindedir; kiriş üstleri aynı kottadır. Birleşimler çevre köşe kaynağıdır.",
                $"Çaprazlar kolon yüzüne, taban levhasından ve üst kirişten {g.CaprazUcPayi:0} cm içeride gönye kesilip çevre kaynakla bağlanır (levhaya ve kirişe değmez); X çaprazda kesişimde bir çubuk sürekli, diğeri kesilip kaynaklanır.",
                "Köşe kaynağı boğaz kalınlığı birleşen en ince parçaya göre a = 0,7·t (" + h.Kaynak.Kesit.Replace(" (0,7·t)", "") + "); kaynaklar taşlanacaktır.",
                "Taşıyıcı levha tali kirişlere en çok 30 cm aralıkla vidalanır; levha ekleri kiriş üzerine getirilir.",
                "Ankrajlar üretici (ETA) kurallarına göre uygulanır; delik temizliği ve kürlenme süresine uyulur. Döşemede donatı taraması yapılır.",
                "Mevcut döşemenin platformdan gelen kolon yüklerini taşıdığı ayrıca kontrol edilecektir (statik rapor, kolon yükleri tablosu).",
                "İmalattan önce tüm ölçüler yerinde kontrol edilecektir.",
                "Çelik yüzeyler Sa 2½ temizlik sonrası 1 kat antipas + 2 kat son kat boya ile korunacaktır.",
            }) { c.Dikdortgen(Katmanlar.Tablo, 0, y - sh, w, y); c.Yazi(Katmanlar.TabloYazi, 6, y - sh / 2, 10, n, 0, 0, true); y -= sh; }
            y -= 12;
            Bas("ÇELİK METRAJI");
            var bes = new[] { 0.10, 0.40, 0.10, 0.14, 0.12, 0.14 };
            Satir(bes, "Poz", "Kesit / tanım", "Adet", "Boy (mm)", "Top. boy (m)", "Ağırlık (kg)");
            foreach (var (poz, tanim, adet, boy, kg) in p.Metraj) Satir(bes, poz, tanim, adet.ToString(), boy > 0 ? Mm(boy) : "—", boy > 0 ? (adet * boy).ToString("0.0", Tr) : "—", kg.ToString("0.0", Tr));
            Satir(bes, "", "TOPLAM (fire ve bağlantı elemanları hariç)", "", "", "", p.CelikKg.ToString("0.0", Tr));
            int nk = m.TumUyeler.Count(u => u.Tur == ElemanTuru.Kolon);
            Satir(bes, "A1", $"Ankraj saplaması M{h.Duzen.D:0} ({g.AnkrajSinifi}) L={AnkrajVidaDetayi.Boy(h.Duzen.D, h.Duzen.Hef, h.Duzen.T):0}, hef {h.Duzen.Hef:0}", (nk * h.Duzen.Adet).ToString(), "—", "—", "—");
            Satir(bes, "K1", "Döşeme kaplaması (plan alanı)", "", "", $"{N(p.KaplamaAlani, 1)} m²", "—");
            Satir(bes, "K2", "Yan ve alın (rıht) kapaması (yaklaşık)", "", "", $"{N(p.KapamaAlani, 1)} m²", "—");
            // boya metrajı: dış yüzey ve dış + iç yüzey (kutu profillerin içi de boyanacaksa)
            y -= 12;
            Bas("BOYA METRAJI (YÜZEY ALANLARI)");
            var by = new[] { 0.40, 0.12, 0.20, 0.14, 0.14 };
            Satir(by, "Tanım", "Boy (m)", "Çevre dış / iç (m²/m)", "Dış (m²)", "Dış + iç (m²)");
            foreach (var b0 in p.Boya) Satir(by, b0.Tanim, b0.Boy > 0 ? b0.Boy.ToString("0.0", Tr) : "—", b0.Boy > 0 ? $"{b0.DisC.ToString("0.000", Tr)} / {b0.IcC.ToString("0.000", Tr)}" : "—", b0.Dis.ToString("0.0", Tr), b0.IcDis.ToString("0.0", Tr));
            Satir(by, "TOPLAM BOYA YÜZEYİ", "", "", p.Boya.Sum(q => q.Dis).ToString("0.0", Tr) + " m²", p.Boya.Sum(q => q.IcDis).ToString("0.0", Tr) + " m²");
            return c;
        }
    }
}
