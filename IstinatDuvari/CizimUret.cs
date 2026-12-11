using System.Globalization;
using CelikCati;

namespace IstinatDuvari
{
    /// <summary>Önizlemede tıklanınca düzenlenen değer: görünüşteki yazının dünya dikdörtgeni ve girdiye uygulanışı.</summary>
    public sealed record Duzen(string Gorunus, double X0, double Y0, double X1, double Y1, string Ad, double Deger, string Birim, Action<DuvarGirdi, double> Uygula);

    public sealed class DuvarPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        public List<Duzen> Duzenler { get; } = new();
        private readonly Dictionary<string, Cizim> _acik = new();
        /// <summary>Önizleme / PDF için taramaları çizgilere açılmış kopya.</summary>
        public Cizim Acik(string ad)
        {
            if (_acik.TryGetValue(ad, out var c)) return c;
            var k = ad == "pafta" ? Tum : Gorunusler[ad];
            return _acik[ad] = Tarama.Acik(k);
        }
    }

    /// <summary>
    /// İstinat duvarı paftası — örnek paftadaki (IA_IST_SU.dwg) düzen: her yükseklik için mavi çerçeve içinde notlar, 1/25 kesit (donatı okları, poz balonları,
    /// kotlar, ölçüler, drenaj), çubuk açılımları, kesit başlığı, DEMİR TABLOSU, beton / kalıp; solda vaziyet planı ve metraj özeti, sağ altta antet.
    /// Çizim birimi cm (1 birim = 1 cm, kesitler 1/25).
    /// </summary>
    public static class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        public const double PaftaYukseklik = 2250, AntetOlcek = 0.5, AntetYuk = 300, SutunGen = 575;   // pafta yarı ölçüde kurulur, sonda PaftaCarpan ile büyütülür
        /// <summary>Plan ID düzeni: 1/50 paftada 1/25 detay = gerçek cm × 2 (ölçü stili DIMLFAC 0,5). Pafta 4500, antet tam boy.</summary>
        public const double PaftaCarpan = 2, AntetYazim = AntetOlcek * PaftaCarpan;

        // ---- örnek paftanın katmanları ve renkleri (önizleme rengi beyaz zeminde okunur tonda)
        public static readonly Katman KBeton = new("PERDE (BEYKENT)", 6, 190, 0, 190, 40);
        public static readonly Katman KZemin = new("ZEMIN (BEYKENT)", 43, 150, 110, 40, 50);
        public static readonly Katman KGrobeton = new("GROBETON (BEYKENT)", 70, 90, 150, 40, 50);
        public static readonly Katman KEtiket = new("ETIKET CIZGISI (BEYKENT)", 64, 100, 140, 60, 15);
        public static readonly Katman KDrenaj = new("DRENAJ (BEYKENT)", 8, 120, 120, 120, 15);
        public static readonly Katman KKesitCizgi = new("KESIT CIZGISI (BEYKENT)", 3, 0, 160, 40, 50);
        public static readonly Katman KDonati = new("DONATI (BEYKENT)", 4, 0, 150, 190, 40);
        public static readonly Katman KDonatiKesit = KDonati;   // donatı kesiti (nokta) DONATI katmanında: DWG'de iki yaylı, genişlikli çoklu çizgi
        public static readonly Katman KDonatiOku = KEtiket;   // donatı etiket çizgileri: Plan ID kesitlerindeki katman
        public static readonly Katman KDonatiYazi = new("DONATI YAZISI (BEYKENT)", 3, 0, 150, 40, 20);
        public static readonly Katman KPozBalon = new("POZ BALON (BEYKENT)", 14, 200, 60, 60, 20);
        public static readonly Katman KPozNo = new("POZ NO (BEYKENT)", 2, 170, 130, 0, 20);
        public static readonly Katman KCiroz = new("CIROZ (BEYKENT)", 140, 0, 120, 170, 20);
        public static readonly Katman KTablo = new("METRAJ TABLO (BEYKENT)", 206, 150, 0, 150, 20);
        public static readonly Katman KTabloYazi = new("METRAJ YAZI (BEYKENT)", 3, 0, 150, 40, 20);
        public static readonly Katman KKotCizgi = new("KOT CIZGISI (BEYKENT)", 7, 20, 20, 20, 20);
        public static readonly Katman KKotYazi = new("KOT YAZI (BEYKENT)", 7, 20, 20, 20, 20);
        public static readonly Katman KOlcu = new("OLCU (BEYKENT)", 14, 200, 60, 60, 20);
        public static readonly Katman KTarama = new("TARAMA (BEYKENT)", 8, 130, 130, 130, 15);
        public static readonly Katman KKesitIsmi = new("KESIT ISMI (BEYKENT)", 6, 190, 0, 190, 20, true);
        public static readonly Katman KYazi = new("YAZI (BEYKENT)", 4, 0, 120, 170, 20);
        public static readonly Katman KDetayAntet = new("IC ANTET (BEYKENT)", 151, 40, 70, 170, 25);
        public static readonly Katman KArsa = new("-arsa", 242, 150, 90, 90, 30);
        public static readonly Katman KPlanKot = new("-MM_kot", 93, 60, 140, 60, 20);
        // antet üstü bilgi tabloları (örnek paftadaki "Metraj Tablosu …" katmanları)
        public static readonly Katman KBilgiCizgi = new("ANTET CIZGI (BEYKENT)", 163, 120, 120, 230, 20);
        public static readonly Katman KBilgiYazi = new("ANTET YAZI (BEYKENT)", 253, 60, 60, 60, 20);
        public static readonly Katman KBilgiBaslik = new("ANTET BASLIK 2 (BEYKENT)", 1, 210, 30, 30, 20);
        public static readonly Katman KBilgiAna = new("ANTET BASLIK 1 (BEYKENT)", 1, 210, 30, 30, 20);
        public static readonly Katman[] Hepsi = { KBeton, KZemin, KGrobeton, KEtiket, KDrenaj, KKesitCizgi, KDonati, KDonatiYazi, KCiroz, KKotCizgi, KKotYazi, KOlcu, KTarama, KKesitIsmi, KYazi, KDetayAntet, KArsa, KPlanKot };
        private static double Sq(double x) => x * x;
        private static readonly (short Aci, int R, int G, int B)[] DuvarRenk = { (1, 220, 30, 30), (3, 0, 160, 40), (4, 0, 150, 190), (5, 40, 40, 220), (2, 185, 140, 0), (6, 190, 0, 190), (30, 230, 120, 0), (140, 0, 120, 170) };
        public static Katman DuvarKatmani(double yuk, int sira)
        {
            var r = DuvarRenk[sira % DuvarRenk.Length];
            return new Katman($"{yuk.ToString("0.##", Inv)}m_ist", r.Aci, r.R, r.G, r.B, 30);
        }

        public const string Olcu = "OLCU ACILIM 50-25 (BEYKENT)";   // Plan ID: 1/50 paftada 1/25 detay (DIMLFAC 0,5)
        private static string N(double x, int d = 2) => x.ToString("0." + new string('#', d), Tr);
        private static string Cm(double m) => Math.Round(m * 100).ToString("0", Inv);
        public static string KotYazi(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Inv);
        private static double YaziGen(string m, double h) => m.Length * h * 0.52;
        private static string CirozNot(DuvarHesap h) => h.CirozX > 0 ? $"Çiroz: yatayda {h.CirozX:0}, düşeyde {h.CirozY:0} cm arayla" : "Gövdede m²'ye 4 adet";

        // ------------------------------------------------------------------ antet şablonu
        internal static bool AntetIci(ACadSharp.Entities.Entity e, double ry)
        {
            try
            {
                double y = e is ACadSharp.Entities.TextEntity t ? Math.Max(t.InsertPoint.Y, t.AlignmentPoint.Y) : e.GetBoundingBox().Max.Y;
                return y - ry <= AntetYuk + 1;
            }
            catch { return false; }
        }
        private static Cizim AntetModel(Dictionary<string, string> degis)
        {
            var m = CelikAntet.Model(degis); var c = new Cizim();
            foreach (var o in m.Ogeler)
            {
                double y = o switch { OCizgi l => Math.Max(l.Y1, l.Y2), OCoklu p => p.N.Max(n => n.Y), ODaire d => d.Y + d.R, OYazi t => t.Y, _ => 0 };
                if (y <= AntetYuk + 1) c.Ogeler.Add(o);
            }
            c.Olcekle(AntetOlcek);
            return c;
        }

        /// <summary>Cizim.Ekle desenli taramayı taşımaz: taramalar ayrıca ötelenir.</summary>
        private static void Ekle(Cizim hedef, Cizim kaynak, double dx, double dy)
        {
            var g = new Cizim(); g.Ogeler.AddRange(kaynak.Ogeler.Where(o => o is not OTarama));
            hedef.Ekle(g, dx, dy);
            foreach (var t in kaynak.Ogeler.OfType<OTarama>())
                hedef.Ogeler.Add(t with { Halkalar = t.Halkalar.Select(h => h.Select(p => (p.X + dx, p.Y + dy)).ToArray()).ToArray() });
        }

        // ------------------------------------------------------------------ yardımcılar (cm)
        private static void OlcuCiz(Cizim c, double x1, double y1, double x2, double y2, double lx, double ly, bool dusey, string metin = null)
        {
            double l = dusey ? Math.Abs(y2 - y1) : Math.Abs(x2 - x1);
            if (l < 0.5) return;
            c.OlcuNesnesi(KOlcu, Olcu, x1, y1, x2, y2, lx, ly, dusey ? 90 : 0, metin ?? Math.Round(l).ToString("0", Inv), 10);
        }

        /// <summary>
        /// Plan ID kesit kot işareti (Sections.cs DrawKesitKotClassicSymbol), 1/25 detay için yarı ölçüde çizilir (pafta ×2 büyütülür):
        /// ucu aşağı üçgen (12 yüksek, 24 geniş), sol yarısı dolu; kot çizgisi kesite doğru 20; üst sağda 26 uzantı, üstünde 10 boy yazı.
        /// (x0, y): üçgenin ucu; kesit sağda.
        /// </summary>
        private static void Kot(Cizim c, double x0, double y, double kot)
        {
            const double h = 6, w = 6, eSec = 10, eR = 13;
            c.Cizgi(KKotCizgi, x0, y, x0 + eSec, y);
            c.Dolu(KKotCizgi, (x0, y), (x0 - w, y + h), (x0, y + h));
            c.Coklu(KKotCizgi, true, (x0, y), (x0 - w, y + h), (x0, y + h));
            c.Cizgi(KKotCizgi, x0 - w, y + h, x0 + w, y + h);
            c.Cizgi(KKotCizgi, x0, y, x0 + w, y + h);
            c.Cizgi(KKotCizgi, x0 + w, y + h, x0 + w + eR, y + h);
            c.Yazi(KKotYazi, x0 + w, y + h + 0.5, 5, KotYazi(kot));
        }

        /// <summary>
        /// Donatı kesiti (nokta): Plan ID kolon düşey açılımındaki gibi iki yaylı, genişlikli kapalı çoklu çizgi (DWG yazıcı DONATI katmanındaki
        /// daireyi böyle yazar: eksen yarıçapı R/2, genişlik R → dış çap 2R dolu nokta). Önizlemede dolu daire.
        /// </summary>
        public const double NoktaR = 1.25;
        private static void Nokta(Cizim c, double x, double y)
        {
            c.Daire(KDonatiKesit, x, y, NoktaR);
            c.Dolu(KDonatiKesit, Enumerable.Range(0, 12).Select(i => (x + NoktaR * Math.Cos(i * Math.PI / 6), y + NoktaR * Math.Sin(i * Math.PI / 6))).ToArray());
        }

        /// <summary>Poz balonu çizilmez: Plan ID detaylarında olduğu gibi balon ve poz numarasını DONATIMETRAJ komutu etiketlerin yanına kendisi koyar.</summary>
        private static void Balon(Cizim c, double x, double y, int no, double aci = 0, double r = 5) { }

        /// <summary>Yay parçalı (bulge) çoklu çizginin noktaları.</summary>
        private static List<(double X, double Y)> Bulge(params (double X, double Y, double B)[] v)
        {
            var r = new List<(double, double)> { (v[0].X, v[0].Y) };
            for (int i = 0; i + 1 < v.Length; i++)
            {
                var a = v[i]; var b = v[i + 1];
                if (Math.Abs(a.B) < 1e-9) { r.Add((b.X, b.Y)); continue; }
                double th = 4 * Math.Atan(a.B), dx = b.X - a.X, dy = b.Y - a.Y, ch = Math.Sqrt(dx * dx + dy * dy), rr = ch / (2 * Math.Sin(Math.Abs(th) / 2));
                double h = Math.Sqrt(Math.Max(0, rr * rr - ch * ch / 4)), s = Math.Sign(a.B);
                double cx = (a.X + b.X) / 2 - s * h * dy / ch, cy = (a.Y + b.Y) / 2 + s * h * dx / ch, t0 = Math.Atan2(a.Y - cy, a.X - cx);
                for (int j = 1; j <= 6; j++) { double t = t0 + th * j / 6; r.Add((cx + rr * Math.Cos(t), cy + rr * Math.Sin(t))); }
            }
            return r;
        }

        /// <summary>
        /// Çiroz (kesitte): Plan ID kolon kesitindeki çiroz (DrawKolonKesitCirozCHorizontal) — çubukları saran R = nokta + 0,5 yay,
        /// ön yüzde 90° kanca (5 cm düz), arka (çekme) yüzünde 135° kanca (8 cm), gövde kolu noktaların üstünden geçer.
        /// </summary>
        private static void Ciroz(Cizim c, double xOn, double xArka, double y)
        {
            const double rad = NoktaR + 0.5, k90 = 5, k135 = 8;
            double c45 = Math.Cos(Math.PI / 4), b90 = Math.Tan(Math.PI / 8), b135 = Math.Tan(135.0 * Math.PI / 180 / 4);
            double px = xArka + rad * c45, py = y - rad * c45;
            c.Coklu(KCiroz, false, Bulge((xOn - rad, y - k90, 0), (xOn - rad, y, -b90), (xOn, y + rad, 0), (xArka, y + rad, -b135), (px, py, 0), (px - k135 * c45, py - k135 * c45, 0)).ToArray());
        }

        // ------------------------------------------------------------------ kesit (örnek pafta düzeni, cm; orijin temel sol alt köşesi)
        private sealed class KesitCizimi
        {
            public Cizim C = new(); public double UstY, SolX, SagX, AltY;
        }

        /// <summary>Kayma dişi varsa dış hatta (B,0) ile (0,0) arasına diş köşelerini ekler (cm).</summary>
        private static void DisEkle(List<(double, double)> dis, DuvarHesap h)
        {
            if (!h.G.Dis) return;
            int i = dis.IndexOf((h.B * 100, 0.0)); if (i < 0) return;
            double d = h.G.DisDerinlik * 100, x0 = h.DisX0 * 100, x1 = h.DisX1 * 100;
            dis.InsertRange(i + 1, new[] { (x1, 0.0), (x1, -d), (x0, -d), (x0, 0.0) });
        }

        private static KesitCizimi Kesit(KesitKaydi kk, DuvarHesap h)
        {
            var r = new KesitCizimi(); var c = r.C; var g = h.G;
            double B = h.B * 100, Xf = h.Xf * 100, Dt = h.Dt * 100, Hk = h.Hk * 100, H = g.H * 100, pas = g.Paspayi, Ys = h.Ys * 100, od = g.OnDolgu * 100;
            double Xb(double y) => h.Xb(y / 100) * 100;
            double Tu(double x) => h.TemelUstY(x / 100) * 100;
            double KotY(double y) => g.OnZeminKot + (y - od) / 100;
            double xbH = Xb(Hk), xbT = Xb(H);
            r.UstY = H;

            // ---- beton dış hattı (gövde ön üst köşesinden başlayarak)
            var dis = new List<(double, double)> { (Xf, H), (xbT, H), (xbH, Hk) };
            if (Hk > Dt + 0.01 && B > xbH + 0.01) dis.Add((B, Dt)); else if (B > xbH + 0.01) dis.Add((B, Dt));
            dis.Add((B, 0)); dis.Add((0, 0)); dis.Add((0, Dt));
            if (Xf > 0.01) dis.Add((Xf, Hk));
            DisEkle(dis, h);
            c.Coklu(KBeton, true, dis.Distinct().ToArray());
            double dz = g.Dis ? g.DisDerinlik * 100 : 0;   // kayma dişi: alttaki ölçü ve açılımlar diş kadar aşağı
            {
                // grobeton (10 cm, temelden 10 taşar; dişi dolaşır) ve altında zemin çizgisi (Plan ID temel kesiti düzeni)
                var gb = new List<(double, double)> { (-10, 0), (-10, -10) };
                if (g.Dis) { double d0 = h.DisX0 * 100, d1 = h.DisX1 * 100; gb.AddRange(new[] { (d0 - 10, -10.0), (d0 - 10, -dz - 10), (d1 + 10, -dz - 10), (d1 + 10, -10.0) }); }
                gb.Add((B + 10, -10)); gb.Add((B + 10, 0));
                c.Coklu(KGrobeton, false, gb.ToArray());
                var zm = new List<(double, double)> { (-35, -10) }; zm.AddRange(gb.Skip(1).Take(gb.Count - 2)); zm.Add((B + 35, -10));
                c.Coklu(KZemin, false, zm.ToArray());
            }
            double da = dz + 10;   // grobeton dahil alt boşluk
            {
            }
            if (g.Payandali)
            {
                // kesit iki payanda arasından: arkadaki payanda görünüş (kesikli) çizgisiyle
                var pp = h.PayandaPoligon.Select(q => (X: q.X * 100, Y: q.Y * 100)).ToArray();
                c.Kesikli(KBeton, pp[1].X, pp[1].Y, pp[2].X, pp[2].Y, 10, 5);   // eğik yüz (diğer iki kenar gövde ve topukla çakışır)
            }
            if (g.Bodrum)
            {
                // perdeyi üstten tutan döşeme (ön tarafta, kırık çizgiyle kesik)
                double dk = 15, xl = Math.Max(Xf - 110, Xf - Math.Max(40, Xf));
                c.Coklu(KBeton, false, (xl, H), (xbT, H), (xbT, H + dk), (xl, H + dk));
                c.Coklu(KBeton, false, (xl, H + dk), (xl, H + dk * 0.6), (xl - 4, H + dk * 0.45), (xl + 4, H + dk * 0.3), (xl, H + dk * 0.15), (xl, H));
                c.Yazi(KYazi, xl + 2, H + dk + 4, 5, "Bodrum döşemesi (perde üstten mesnetli)");
            }

            // ---- zeminler + EARTH taraması
            double onUz = Math.Max(100, Xf + 60), xOnBas = od >= Hk - 0.01 ? Xf : od >= Dt ? Math.Max(0, Xf * (od - Dt) / Math.Max(0.01, Hk - Dt)) : 0;
            double xOnSon = Math.Min(xOnBas, Xf) - onUz;
            if (od > 0.5)
            {
                c.Cizgi(KZemin, xOnBas, od, xOnSon, od);
                Tarama.Ekle(c, KTarama, "EARTH", 1, new[] { (xOnSon, od - 17), (xOnBas, od - 17), (xOnBas, od), (xOnSon, od) });
            }
            double xs = Xb(Ys), xa2 = xs + (B - xbH) + 55, tb = Math.Tan(g.Beta * Math.PI / 180);
            double Zy(double x) => Ys + (x - xs) * tb;
            c.Cizgi(KZemin, xa2, Zy(xa2), xs, Ys);
            Tarama.Ekle(c, KTarama, "EARTH", 1, new[] { (xs, Ys - 17), (xa2, Zy(xa2) - 17), (xa2, Zy(xa2)), (xs, Ys) });
            r.SolX = xOnSon; r.SagX = B;

            // ---- donatı (kesitte şematik, örnek paftadaki gibi: iki yüz çubuğu birbirini kapatan iki U, temelde kapalı çerçeve)
            double xOnD = Xf + pas, yUst = H - pas, yAlt = pas;
            double XaD(double y) => Xb(Math.Max(y, Hk)) - pas;
            if (!g.Agirlik)
            {
                c.Coklu(KDonati, false, (XaD(yUst), yUst), (xOnD, yUst), (xOnD, yAlt), (xbH - pas, yAlt));
                c.Coklu(KDonati, false, (xOnD, yUst), (XaD(yUst), yUst), (XaD(Hk), Hk), (xbH - pas, yAlt), (xOnD, yAlt));
                var tc = new List<(double, double)> { (pas, pas), (B - pas, pas), (B - pas, Tu(B) - pas) };
                if (Hk > Dt + 0.01) { tc.Add((xbH, Tu(xbH) - pas)); tc.Add((Xf, Tu(Xf) - pas)); }
                tc.Add((pas, Tu(0) - pas));
                c.Coklu(KDonati, true, tc.ToArray());
            }
            else
            {
                // donatısız ağırlık duvarı: kesit içinde not
                double ym = Hk + (H - Hk) * 0.45, xm = (Xf + Xb(ym)) / 2;
                c.Yazi(KYazi, xm, ym, 6, $"{g.Beton} DONATISIZ BETON", 90, 1);
            }
            // etiket: "adet ø çap L=boy" + balon (örnek paftadaki gibi metin çubuğun üstünde / solunda)
            void PozEt(Poz p, double x, double y, double aci, string m = null)
            {
                if (p == null) return;
                m ??= $"{p.Etiket} L={Cm(p.Boy)}";
                c.Yazi(KDonatiYazi, x, y, 5, m, aci, 1);
                double yg = YaziGen(m, 5) / 2 + 8, ra = aci * Math.PI / 180, ux = Math.Cos(ra), uy = Math.Sin(ra);
                Balon(c, x - ux * yg - uy * 3.25, y - uy * yg + ux * 3.25, p.No, aci);
            }
            // ---- kayma dişi: U çubuk ve boyuna çubuklar
            if (g.Dis)
            {
                var pU = PozBul("Kayma dişi U"); var pB = PozBul("Kayma dişi boyuna");
                if (pU?.Sekil != null)
                {
                    c.Coklu(KDonati, false, pU.Sekil.Select(q => (q.X * 100, q.Y * 100)).ToArray());
                    PozEt(pU, h.DisX0 * 100 - 6, -dz / 2, 90);
                }
                if (pB?.Noktalar != null) foreach (var q in pB.Noktalar) Nokta(c, q.X * 100, q.Y * 100);
            }
            // ---- payanda: eğik çekme çubuğu, yatay bağlar (gövde – payanda) ve düşey bağlar (topuk – payanda)
            if (g.Payandali)
            {
                var pE = PozBul("Payanda eğik"); var pY = PozBul("Payanda yatay"); var pD = PozBul("Payanda düşey");
                if (pE?.Sekil != null)
                {
                    var s = pE.Sekil.Select(q => (X: q.X * 100, Y: q.Y * 100)).ToArray();
                    c.Coklu(KDonati, false, s.Select(q => (q.X, q.Y)).ToArray());
                    var (a, b) = (s[1], s[2]); double ang = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI;
                    if (ang > 90) ang -= 180; else if (ang < -90) ang += 180;
                    double ra = ang * Math.PI / 180, mx = (a.X + b.X) / 2 - Math.Sin(ra) * 6, my = (a.Y + b.Y) / 2 + Math.Cos(ra) * 6;
                    PozEt(pE, mx, my, ang);
                }
                double xt = Xb(H);
                if (pY != null)
                    foreach (var y in h.PayandaYatayY) c.Cizgi(KDonati, Xf + pas, y * 100, h.PayandaYuzX(y) * 100 - pas, y * 100);
                if (pD != null)
                    foreach (var x0 in h.PayandaDuseyX)
                    {
                        double x = x0 * 100, yu = x <= xt ? H - pas : Tu(B) + (x - B) * (H - Tu(B)) / (xt - B) - pas;
                        c.Cizgi(KDonati, x, pas, x, yu);
                    }
                if (pY != null && h.PayandaYatayY.Count > 0)
                {
                    double y = h.PayandaYatayY[h.PayandaYatayY.Count / 2] * 100;
                    PozEt(pY, (Xb(y) + h.PayandaYuzX(y / 100) * 100) / 2, y + 2.5, 0, $"{pY.Etiket} yatay bağ");
                }
                if (pD != null && h.PayandaDuseyX.Count > 0)
                {
                    double x = h.PayandaDuseyX[^1] * 100;
                    PozEt(pD, x - 3, Tu(B) + 45, 90, $"{pD.Etiket} düşey bağ");
                }
            }

            // ---- dağıtma / boyuna çubuklar (nokta), donatı okları ve etiketleri
            const double nr = 1.25;
            Poz PozBul(string bas) => h.Pozlar.FirstOrDefault(p => p.Ad.StartsWith(bas));
            var pArka = PozBul("Gövde arka yüz yatay"); var pOn = PozBul("Gövde ön yüz yatay");
            var pTa = PozBul("Temel alt boyuna"); var pTu = PozBul("Temel üst boyuna");
            double xOnN = xOnD + nr;
            double XaN(double y) => XaD(y) - nr;
            List<double> GovdeY(Poz p)
            {
                // noktalar tepeden aşağı aralıkla (örnek: ilki tepe – pas – 1,25)
                var l = new List<double>(); if (p == null) return l;
                double ara = Math.Max(5, p.Ara); int n = p.Noktalar?.Length ?? 0;
                for (int i = 0; i < n; i++) { double y = yUst - nr - i * ara; if (y < Hk + 5) break; l.Add(y); }
                return l;
            }
            var yOn = GovdeY(pOn); var yArka = GovdeY(pArka);
            foreach (var y in yOn) Nokta(c, xOnN, y);
            foreach (var y in yArka) Nokta(c, XaN(y), y);
            double ytA = pas + nr; double YtU(double x) => Tu(x) - pas - nr;
            var xT = pTa?.Noktalar?.Select(p => p.X * 100).ToList() ?? new();
            var xTu = pTu?.Noktalar?.Select(p => p.X * 100).ToList() ?? new();
            foreach (var x in xT) Nokta(c, x, ytA);
            foreach (var x in xTu) Nokta(c, x, YtU(x));
            // gövde okları: yüzden 10 dışarıda düşey çizgi, her noktaya yatay kol
            void GovdeOku(List<double> ys, Func<double, double> nx, double kx, Poz p, bool sol)
            {
                if (ys.Count == 0 || p == null) return;
                double y0 = ys[0], y1 = ys[^1];
                c.Coklu(KDonatiOku, false, (nx(y0), y0), (kx, y0), (kx, y1), (nx(y1), y1));
                foreach (var y in ys.Skip(1).Take(Math.Max(0, ys.Count - 2))) c.Cizgi(KDonatiOku, nx(y), y, kx, y);
                string m = $"{ys.Count * Math.Max(1, p.Adet / Math.Max(1, p.Noktalar.Length))}ø{p.Cap}/{N(p.Ara, 1)} L={Cm(p.Boy)}";
                double xm = sol ? kx - 3 : kx + 9.5, ym = (y0 + y1) / 2 + 8;
                c.Yazi(KDonatiYazi, xm, ym, 5, m, 90, 1);
                Balon(c, xm - 3.25, ym - YaziGen(m, 5) / 2 - 8, p.No, 90);
            }
            GovdeOku(yOn, _ => xOnN, Xf - 10, pOn, true);
            GovdeOku(yArka, y => XaN(y), Xb(Hk) + 10, pArka, false);   // ok çizgisi düşey: taban kalınlığı hizasında
            // temel okları: noktaların altında / üstünde 9,25 uzaklıkta yatay çizgi
            void TemelOku(List<double> xs2, Func<double, double> ny, double ky, Poz p, bool alt, double xMin = double.MinValue)
            {
                if (xs2.Count == 0 || p == null) return;
                double x0 = xs2[0], x1 = xs2[^1];
                c.Coklu(KDonatiOku, false, (x0, ny(x0)), (x0, ky), (x1, ky), (x1, ny(x1)));
                foreach (var x in xs2.Skip(1).Take(Math.Max(0, xs2.Count - 2))) c.Cizgi(KDonatiOku, x, ny(x), x, ky);
                string m = $"{p.Adet}ø{p.Cap} L={Cm(p.Boy)}";
                double xm = (x0 + x1) / 2 - YaziGen(m, 5) / 2 + 11; xm = Math.Max(xm, xMin);
                double yb = alt ? ky - 8.9 : ky + 1.9;
                c.Yazi(KDonatiYazi, xm, yb, 5, m);
                Balon(c, xm - 22 + 5, yb + 3.25, p.No);
            }
            TemelOku(xT, _ => ytA, ytA - 9.25, pTa, true);
            double tuMax = xTu.Count > 0 ? xTu.Max(x => YtU(x)) : 0;
            TemelOku(xTu, YtU, tuMax + 9.25, pTu, false, xbH + 28 * 1.43 + 24);   // etiket drenajın sağında

            // ---- gövde çirozları: hesaplanan ızgarada (yatay çubuk hizasında)
            var pCz = h.Pozlar.FirstOrDefault(p => p.Ciroz);
            if (pCz != null && yOn.Count > 2)
            {
                int adim = Math.Max(1, h.CirozAdim);   // çiroz ızgarası: her CirozAdim. yatay çubukta
                for (int i = Math.Min(adim, yOn.Count - 1); i < yOn.Count - 1; i += adim)
                {
                    double y = yOn[i];
                    Ciroz(c, xOnN, XaN(y), y);
                }
            }
            // ---- gövdede kısa eğik çizgiler (örnek paftadaki TARAMA çiftleri: temel üstünden 100 cm, sonra 200 cm arayla)
            for (double y = Hk + 100; !g.Agirlik && y + 7.5 < H - 30; y += 200)
                foreach (double d in new[] { -7.5, 7.5 })
                {
                    double xb2 = Xb(y + d), w = xb2 - Xf;
                    c.Cizgi(KTarama, xb2, y + d, Xf, y + d - 0.03 * w);
                }

            // ---- drenaj (örnek bloğu: çakıl çeyrek daire + ø delikli boru), gövde arka dibinde
            {
                double s = 1.43, x0 = xbH, y0 = Hk;
                (double, double) P(double x, double y) => (x0 + x * s, y0 + y * s);
                var yay = Enumerable.Range(0, 13).Select(i => { double t = Math.PI / 2 * i / 12; return P(10 + 18 * Math.Cos(t), 10 + 18 * Math.Sin(t)); }).ToList();
                for (int i = 0; i + 1 < yay.Count; i++) c.Cizgi(KDrenaj, yay[i].Item1, yay[i].Item2, yay[i + 1].Item1, yay[i + 1].Item2);
                var (a1, a2) = P(28, 10); var (b1, b2) = P(28, 0); c.Cizgi(KDrenaj, a1, a2, b1, b2);
                (a1, a2) = P(10, 28); (b1, b2) = P(0, 28); c.Cizgi(KDrenaj, a1, a2, b1, b2);
                var (cx, cy) = P(10, 10); c.Daire(KDrenaj, cx, cy, 8 * s); c.Daire(KDrenaj, cx, cy, 7 * s);
                var sinir = new List<(double, double)> { P(0, 0), P(28, 0) }; sinir.AddRange(yay); sinir.Add(P(0, 28));
                var ada = Enumerable.Range(0, 24).Select(i => (cx + 8 * s * Math.Cos(i * Math.PI / 12), cy + 8 * s * Math.Sin(i * Math.PI / 12))).ToArray();
                Tarama.Ekle(c, KTarama, "GRAVEL", 0.3, sinir.ToArray(), ada);
            }

            // ---- kotlar (sol): duvar tepesi, ön zemin, temel üstü, temel altı
            double xk = xOnSon + 20;
            Kot(c, xk, H, KotY(H));
            if (od > 0.5 && Math.Abs(od - Dt) > 5) Kot(c, xk, od, KotY(od));
            Kot(c, xk, Dt, KotY(Dt));
            Kot(c, xk, 0, KotY(0));

            // ---- ölçüler: alt zincir (ön ampatman, gövde, arka ampatman) + toplam; sağda temel / temel üstü – ön zemin / ön zemin – tepe, toplamlar
            var xz = new List<double> { 0, Xf, xbH, B }.Where((v, i) => i == 0 || v > 0.5).Distinct().ToList();
            for (int i = 0; i + 1 < xz.Count; i++) OlcuCiz(c, xz[i], 0, xz[i + 1], 0, 0, -40 - da, false);
            if (xz.Count > 2) OlcuCiz(c, 0, 0, B, 0, 0, -60 - da, false);
            if (g.Dis) { double d0 = h.DisX0 * 100, d1 = h.DisX1 * 100; OlcuCiz(c, d0, -dz, d1, -dz, 0, -dz - 18, false); OlcuCiz(c, d1, -dz, d1, 0, d1 + 14, 0, true); }
            var yz = new List<double> { 0, Dt }; if (Hk > Dt + 0.5) yz.Add(Hk);
            if (od > yz[^1] + 0.5 && od < H - 0.5) yz.Add(od); yz.Add(H);
            for (int i = 0; i + 1 < yz.Count; i++) OlcuCiz(c, B, yz[i], B, yz[i + 1], B + 20, 0, true);
            OlcuCiz(c, B, 0, B, Dt, B + 38, 0, true); OlcuCiz(c, B, Dt, B, H, B + 38, 0, true);
            if (Math.Abs(g.TepeKal - g.TabanKal) > 0.004) OlcuCiz(c, Xf, H, xbT, H, 0, H + (g.Bodrum ? 36 : 18), false);
            r.SagX = Math.Max(r.SagX, Math.Max(B + 45, xa2));

            // ---- açılımlar (sağda): ön yüz çubukları, arka yüz çubukları; çubuklar kesitteki kotlarında
            double ax = B + 87, altY = -60 - da;
            void Acilim(Poz p, double xHedef, bool dikEt = true)
            {
                var s = p.Sekil.Select(q => (X: q.X * 100, Y: q.Y * 100)).ToArray();
                // düşey kolun x'i hedefe gelsin
                int iv = 0; double enL = 0;
                for (int i = 0; i + 1 < s.Length; i++) { double l = Math.Abs(s[i + 1].Y - s[i].Y); if (l > enL) { enL = l; iv = i; } }
                double dx = xHedef - (s[iv].X + s[iv + 1].X) / 2;
                s = s.Select(q => (q.X + dx, q.Y)).ToArray();
                c.Coklu(KDonati, false, s.Select(q => (q.X, q.Y)).ToArray());
                for (int i = 0; i + 1 < s.Length; i++)
                {
                    double ex = s[i + 1].X - s[i].X, ey = s[i + 1].Y - s[i].Y, l = Math.Sqrt(ex * ex + ey * ey);
                    if (l < 1) continue;
                    if (Math.Abs(ey) > Math.Abs(ex)) c.Yazi(KDonatiYazi, (s[i].X + s[i + 1].X) / 2 + 10.25, (s[i].Y + s[i + 1].Y) / 2, 5, Math.Round(l).ToString(Inv), 90, 1);
                    else c.Yazi(KDonatiYazi, (s[i].X + s[i + 1].X) / 2, Math.Max(s[i].Y, s[i + 1].Y) + 2.65, 5, Math.Round(l).ToString(Inv), 0, 1);
                }
                if (!dikEt) return;
                string m = $"{p.Etiket} L={Cm(p.Boy)}";
                double xm = (s[iv].X + s[iv + 1].X) / 2 - 3, ym = (s[iv].Y + s[iv + 1].Y) / 2 - 10;
                c.Yazi(KDonatiYazi, xm, ym, 5, m, 90, 1);
                Balon(c, xm - 3.25, ym - YaziGen(m, 5) / 2 - 8, p.No, 90);
                altY = Math.Min(altY, s.Min(q => q.Y));
            }
            double AyakSag(Poz p) => p.Sekil.Max(q => q.X) * 100 - p.Sekil.Select(q => q.X * 100).OrderBy(x => x).Skip(1).First();
            var onlar = h.Pozlar.Where(p => p.Sekil != null && p.Ad.StartsWith("Gövde ön")).ToList();
            var arkalar = h.Pozlar.Where(p => p.Sekil != null && p.Ad.StartsWith("Gövde arka")).ToList();
            double KolX(List<Poz> l, double x0)
            {
                // kademeli: alttaki (filiz) ile üstteki 5 birim kaydırılır; bindirme ölçülür
                for (int i = 0; i < l.Count; i++) Acilim(l[i], x0 + (i == 0 ? 0 : 5 * (l.Count > 1 ? 1 : 0)) * (i % 2 == 1 ? 1 : 0));
                if (l.Count >= 2)
                {
                    double ust = l[0].Sekil.Max(q => q.Y) * 100, alt = l[1].Sekil.Min(q => q.Y) * 100;
                    if (ust > alt + 1) OlcuCiz(c, x0 + 5, alt, x0 + 5, ust, x0 + 17, 0, true);
                }
                double sag = 0;
                foreach (var p in l) { var xsv = p.Sekil.Select(q => q.X * 100).ToArray(); sag = Math.Max(sag, xsv.Max() - xsv.Min()); }
                return sag;
            }
            double onGen = onlar.Count > 0 ? KolX(onlar, ax) : 0;
            double arkaSol = arkalar.Count > 0 ? arkalar.Max(p => { var xsv = p.Sekil.Select(q => q.X * 100).ToArray(); return xsv.Max() - xsv.Min(); }) : 0;
            double axArka = ax + Math.Max(100, onGen + arkaSol + 34);
            if (arkalar.Count > 0) KolX(arkalar, axArka);
            r.SagX = Math.Max(r.SagX, axArka + 25);

            // ---- çiroz açılımı ve "Gövdede m²'ye 4 adet"
            if (pCz != null)
            {
                double cx0 = ax + 42, cy0 = -33, w = Math.Max(10, (xbH - Xf) - 2 * pas - 2 * nr - 2);
                double kanca = Math.Max(5, Math.Round((pCz.Boy * 100 - w) / 2));
                c.Coklu(KCiroz, false, Bulge((cx0 + w - 0.3, cy0, 0.67), (cx0 + w + 3.4, cy0 + 3.7, 0), (cx0 + w + 2, cy0 + 7.13, 0), (cx0 + 2, cy0 + 7.13, 0.41), (cx0, cy0 + 5.13, 0), (cx0, cy0 + 0.63, 0)).ToArray());
                c.Yazi(KDonatiYazi, cx0 - 9.2, cy0 - 1.93, 5, kanca.ToString(Inv));
                c.Yazi(KDonatiYazi, cx0 + w + 6, cy0 - 1.6, 5, kanca.ToString(Inv));
                c.Yazi(KDonatiYazi, cx0 + w / 2, cy0 + 9.5, 5, Math.Round(w).ToString(Inv), 0, 1);
                string m = $"{pCz.Adet}ø{pCz.Cap} L={Cm(pCz.Boy)}";
                c.Yazi(KDonatiYazi, cx0 - 4.9, cy0 - 16.7, 5, m);
                Balon(c, cx0 - 26.9, cy0 - 13.4, pCz.No);
                c.Yazi(KYazi, cx0 - 26.5, cy0 - 33.5, 5, CirozNot(h));
                r.SagX = Math.Max(r.SagX, cx0 - 26.5 + YaziGen(CirozNot(h), 10));
                altY = Math.Min(altY, cy0 - 36);
            }

            // ---- temel çubuk açılımları (altta): üst çubuk (ayaklar aşağı) ve alt çubuk (ayaklar yukarı)
            double ty = -82.5 - da;
            static bool AltAcilim(Poz q) => q.Ad.StartsWith("Temel") || q.Ad.StartsWith("Kayma dişi U") || q.Ad.StartsWith("Payanda yatay") || q.Ad.StartsWith("Payanda düşey");
            foreach (var p in h.Pozlar.Where(q => q.Sekil != null && AltAcilim(q)).OrderBy(q => q.Ad.StartsWith("Temel üst") ? 0 : q.Ad.StartsWith("Temel alt") ? 1 : 2))
            {
                bool ust = p.Ad.StartsWith("Temel üst");
                var s = p.Sekil.Select(q => (X: q.X * 100, Y: q.Y * 100)).ToArray();
                {
                    // uzun kollu U (diş, payanda düşey bağı): yatay yatırılır
                    double gw = s.Max(q => q.X) - s.Min(q => q.X), gh = s.Max(q => q.Y) - s.Min(q => q.Y);
                    if (!p.Ad.StartsWith("Temel") && gh > 1.5 * gw && gh > 40) s = s.Select(q => (q.Y, -q.X)).ToArray();
                }
                double sx0 = s.Min(q => q.X), sy1 = s.Max(q => q.Y), sy0 = s.Min(q => q.Y);
                double dx = (ust ? 85 : 101.5) - sx0, dy = ust ? ty - sy1 : ty - sy0;
                s = s.Select(q => (q.X + dx, q.Y + dy)).ToArray();
                c.Coklu(KDonati, false, s.Select(q => (q.X, q.Y)).ToArray());
                for (int i = 0; i + 1 < s.Length; i++)
                {
                    double ex = s[i + 1].X - s[i].X, ey = s[i + 1].Y - s[i].Y, l = Math.Sqrt(ex * ex + ey * ey);
                    if (l < 1) continue;
                    if (Math.Abs(ey) > Math.Abs(ex)) c.Yazi(KDonatiYazi, Math.Min(s[i].X, s[i + 1].X) - 9.2, (s[i].Y + s[i + 1].Y) / 2 - 2.5, 5, Math.Round(l).ToString(Inv));
                    else c.Yazi(KDonatiYazi, (s[i].X + s[i + 1].X) / 2, (s[i].Y + s[i + 1].Y) / 2 - 9.96, 5, Math.Round(l).ToString(Inv), 0, 1);
                }
                string m = $"{p.Etiket} L={Cm(p.Boy)}";
                double yat = ust ? s.Max(q => q.Y) : s.Min(q => q.Y), xmid = (s.Min(q => q.X) + s.Max(q => q.X)) / 2;
                double xm = xmid - YaziGen(m, 5) / 2 + 11, ym = yat + (ust ? 2.86 : 3.12);
                c.Yazi(KDonatiYazi, xm, ym, 5, m);
                Balon(c, xm - 22, ym + 3.25, p.No);
                r.SagX = Math.Max(r.SagX, s.Max(q => q.X) + 10);
                altY = Math.Min(altY, s.Min(q => q.Y) - 12);
                ty = s.Min(q => q.Y) - (ust ? 15.5 : 20);
            }
            if (g.Payandali) altY = PayandaPlani(c, h, r.SolX + 40, altY - 40, ref r.SagX);
            r.AltY = altY;
            return r;
        }

        /// <summary>
        /// Payandalı duvarın A-A planda kesiti (gövde yüksekliğinin ortasında, iki payanda aralığı): gövde plağı, payandalar,
        /// gövdenin iki yüz yatay donatısı, payanda yatay bağları (iki kollu U) ve eğik çekme çubukları. Kesitte kesim hizası işaretlenir.
        /// Dönen değer: çizimin alt kenarı.
        /// </summary>
        private static double PayandaPlani(Cizim c, DuvarHesap h, double x0, double yUst, ref double sagX)
        {
            var g = h.G; double pas = g.Paspayi, Hk = h.Hk * 100, H = g.H * 100, Xf = h.Xf * 100;
            double yk = (h.Hk + g.H) / 2, xbk = h.Xb(yk) * 100, tg = xbk - Xf, dp = Math.Max(10, h.PayandaYuzX(yk) * 100 - xbk);
            double s = g.PayandaAra * 100, t = g.PayandaKal * 100, L = 2 * s;
            // kesitte kesim hizası
            double ykc = yk * 100, xa = Xf - 30, xb2 = h.PayandaYuzX(yk) * 100 + 30;
            c.Cizgi(KKesitCizgi, xa, ykc, xa + 18, ykc); c.Cizgi(KKesitCizgi, xb2 - 18, ykc, xb2, ykc);
            c.Yazi(KKesitIsmi, xa - 3, ykc - 5, 6, "A", 0, 2); c.Yazi(KKesitIsmi, xb2 + 3, ykc - 5, 6, "A");
            // plan: ön yüz altta, dolgu tarafı üstte
            double py = yUst - tg - dp, yb = py + tg;
            var dis = new List<(double, double)> { (x0, py), (x0 + L, py), (x0 + L, yb) };
            double[] xc = { x0 + s / 2, x0 + 1.5 * s };
            foreach (double x in xc.Reverse()) { dis.Add((x + t / 2, yb)); dis.Add((x + t / 2, yb + dp)); dis.Add((x - t / 2, yb + dp)); dis.Add((x - t / 2, yb)); }
            dis.Add((x0, yb));
            c.Coklu(KBeton, true, dis.ToArray());
            // iki uçta kırık çizgi işareti
            foreach (double x in new[] { x0, x0 + L }) { double ym = py + tg / 2; c.Coklu(KBeton, false, (x - 6, ym - 4), (x - 2, ym - 4), (x + 2, ym + 4), (x + 6, ym + 4)); }
            // gövde yatay donatıları (ön ve arka yüz)
            c.Cizgi(KDonati, x0 + 3, py + pas, x0 + L - 3, py + pas);
            c.Cizgi(KDonati, x0 + 3, yb - pas, x0 + L - 3, yb - pas);
            var pY = h.Pozlar.FirstOrDefault(p => p.Ad.StartsWith("Payanda yatay")); var pE = h.Pozlar.FirstOrDefault(p => p.Ad.StartsWith("Payanda eğik"));
            foreach (double x in xc)
            {
                double ic = Math.Max(4, t - 2 * pas);
                c.Coklu(KDonati, false, (x - ic / 2, py + pas + 1.5), (x - ic / 2, yb + dp - pas), (x + ic / 2, yb + dp - pas), (x + ic / 2, py + pas + 1.5));
                int n = Math.Max(2, h.PayandaAdet); int sira = n > 4 ? 2 : 1, ns = (int)Math.Ceiling(n / (double)sira);
                for (int k = 0; k < n; k++)
                {
                    int sr = k / ns, ks = k % ns; double ex = ns > 1 ? (ic - 5) * ks / (ns - 1) : 0;
                    Nokta(c, x - (ic - 5) / 2 + ex, yb + dp - pas - 2.5 - sr * 5);
                }
            }
            // ölçüler
            OlcuCiz(c, xc[0], yb + dp, xc[1], yb + dp, 0, yb + dp + 22, false);
            OlcuCiz(c, xc[1] - t / 2, yb + dp, xc[1] + t / 2, yb + dp, 0, yb + dp + 10, false);
            OlcuCiz(c, x0 + L, py, x0 + L, yb, x0 + L + 15, 0, true);
            OlcuCiz(c, x0 + L, yb, x0 + L, yb + dp, x0 + L + 15, 0, true);
            // etiketler
            if (pY != null) c.Yazi(KDonatiYazi, xc[0] + t / 2 + 6, yb + dp / 2, 5, $"{pY.Etiket} yatay bağ (iki kollu)");
            if (pE != null) c.Yazi(KDonatiYazi, xc[1] + t / 2 + 6, yb + dp - 8, 5, $"{pE.Etiket} eğik çekme");
            c.Yazi(KKesitIsmi, x0, py - 35, 8, "%%UA - A KESİTİ (1/25)");
            sagX = Math.Max(sagX, x0 + L + 45);
            return py - 45;
        }

        // ------------------------------------------------------------------ demir tablosu (örnek: 5 sütun 58,5 ×4 + 107,25; satır 21,94)
        private static readonly double[] Sutun = { 58.5, 58.5, 58.5, 58.5, 107.25 };
        private const double Sat = 21.94, TabloGen = 341.25;
        private static string Kg(double v) => v.ToString("0.00", Inv);
        private static string Birim(int cap) { string s = (0.00617 * cap * cap).ToString("0.000", Inv); return s.StartsWith("0") ? s[1..] : s; }

        private static double SatirCiz(Cizim c, double x0, double y, string[] hucre, Action<double, double> balon = null)
        {
            double x = x0;
            c.Cizgi(KTablo, x0, y - Sat, x0 + TabloGen, y - Sat);
            c.Cizgi(KTablo, x0, y - Sat, x0, y);
            for (int i = 0; i < Sutun.Length; i++)
            {
                double cx = x + Sutun[i] / 2;
                if (i == 0 && balon != null) balon(cx, y - Sat / 2);
                else if (i < hucre.Length && !string.IsNullOrEmpty(hucre[i])) c.Yazi(KTabloYazi, cx, y - Sat / 2, 6.5, hucre[i], 0, 1, true);
                x += Sutun[i];
                c.Cizgi(KTablo, x, y - Sat, x, y);
            }
            return y - Sat;
        }

        /// <summary>DEMİR TABLOSU + çap özeti + ince / kalın demir ve tablo toplamı. Dönen değer: tablonun alt kenarı.</summary>
        private static double DemirTablosu(Cizim c, double x0, double yUst, DuvarHesap h)
        {
            c.Yazi(KTabloYazi, x0 + 2.44, yUst + 2.44, 5.85, "DEMİR TABLOSU");
            c.Coklu(KTablo, true, (x0, yUst), (x0 + TabloGen, yUst), (x0 + TabloGen, yUst - Sat), (x0, yUst - Sat));
            double xx = x0; string[] bas = { "POZ NO", "ADET", "ÇAP (mm)", "BOY (cm)", "TOPLAM (kg)" };
            for (int i = 0; i < 5; i++) { c.Yazi(KTabloYazi, xx + Sutun[i] / 2, yUst - Sat / 2, 6.5, bas[i], 0, 1, true); xx += Sutun[i]; if (i < 4) c.Cizgi(KTablo, xx, yUst - Sat, xx, yUst); }
            double y = yUst - Sat - 4.87;
            c.Cizgi(KTablo, x0, y, x0 + TabloGen, y);
            var satirlar = h.Pozlar.GroupBy(p => p.No).OrderBy(gp => gp.Key)
                .Select(gp => (No: gp.Key, Adet: gp.Sum(p => p.Adet), Cap: gp.First().Cap, Boy: gp.First().Boy, Kg: gp.Sum(p => p.Adet * p.Boy * 0.00617 * p.Cap * p.Cap))).ToList();
            foreach (var s in satirlar)
                y = SatirCiz(c, x0, y, new[] { "", s.Adet.ToString(), $"ø{s.Cap}", Cm(s.Boy), Kg(s.Kg) }, (bx, by) => Balon(c, bx, by, s.No, 0, 7.15));
            // çap özeti
            y -= 6.5;
            c.Cizgi(KTablo, x0, y, x0 + TabloGen, y);
            double[] s2 = { 58.5, 58.5, 117, 107.25 };
            void Satir2(string[] hc, int bos = 0)
            {
                double x = x0 + s2.Take(bos).Sum();
                c.Cizgi(KTablo, x, y - Sat, x0 + TabloGen, y - Sat); c.Cizgi(KTablo, x, y - Sat, x, y);
                for (int i = bos; i < 4; i++) { if (!string.IsNullOrEmpty(hc[i])) c.Yazi(KTabloYazi, x + s2[i] / 2, y - Sat / 2, 6.5, hc[i], 0, 1, true); x += s2[i]; c.Cizgi(KTablo, x, y - Sat, x, y); }
                y -= Sat;
            }
            Satir2(new[] { "ÇAP (mm)", "BİRİM(kg/m)", "TOPLAM BOY (m)", "TOPLAM AĞIRLIK (kg)" });
            var caplar = satirlar.GroupBy(s => s.Cap).OrderBy(gp => gp.Key).ToList();
            foreach (var gp in caplar)
            {
                double boy = gp.Sum(s => s.Adet * s.Boy);
                Satir2(new[] { $"ø{gp.Key}", Birim(gp.Key), boy.ToString("0.00", Inv), Kg(gp.Sum(s => s.Kg)) });
            }
            double ince = satirlar.Where(s => s.Cap <= 12).Sum(s => s.Kg), kalin = satirlar.Where(s => s.Cap >= 14).Sum(s => s.Kg);
            Satir2(new[] { "", "", "İNCE DEMİR (8 .. 12)", Kg(ince) }, 2);
            Satir2(new[] { "", "", "KALIN DEMİR (14 .. 40)", Kg(kalin) }, 2);
            Satir2(new[] { "", "", "TABLO TOPLAMI(kg)", Kg(ince + kalin) }, 2);
            return y;
        }

        /// <summary>Bir kesitin çerçeve içeriği (çerçeve hariç): notlar, kesit, başlık, demir tablosu, beton / kalıp. Orijin temel sol alt köşesi.</summary>
        private static (Cizim C, double Sol, double Sag, double Ust, double Alt) KesitPaftasi(KesitKaydi kk, DuvarHesap h)
        {
            var g = h.G; var k = Kesit(kk, h); var c = k.C;
            double sol = k.SolX - 55, ust = k.UstY + 85;
            // notlar
            double nx = sol + 97;
            c.Yazi(KYazi, nx, k.UstY + 62, 6, $"Duvar Uzunluğu: {N(g.Uzunluk)} m, Pas Payı:{N(g.Paspayi, 1)} cm");
            c.Yazi(KYazi, nx, k.UstY + 51, 6, $"Geri dolgu malzemesi {g.GeriDolgu} olacaktır");
            c.Yazi(KYazi, nx, k.UstY + 40, 6, $"Barbakanlar ø{N(g.BarbakanCap, 0)}/{N(g.BarbakanAra, 0)}cm şaşırtmalı yerleştirilecektir");
            // başlık
            double by = k.AltY - 30;
            string tur = g.Agirlik ? " (ağırlık tipi, donatısız)" : g.Payandali ? $" (payandalı, payanda {Cm(g.PayandaKal)} cm / {Cm(g.PayandaAra)} cm)" : g.Bodrum ? " (bodrum perdesi)" : g.Dis ? " (kayma dişli)" : "";
            string baslik = $"%%U{kk.Ad} istinat duvari kesiti{tur} (1/25)" + (kk.Boy > 0 ? $" - {N(kk.Boy, kk.Boy >= 10 ? 0 : 1)} m" : "");
            c.Yazi(KKesitIsmi, 15.3, by, 7.5, baslik);
            // demir tablosu ve beton / kalıp
            // metraj tablosu çizilmez: donatı metrajı Yardımcı'daki metraj komutuyla etiketlerden alınır
            double sag = Math.Max(k.SagX + 50, Math.Max(0, nx + YaziGen($"Barbakanlar ø{N(g.BarbakanCap, 0)}/{N(g.BarbakanAra, 0)}cm şaşırtmalı yerleştirilecektir", 6) + 20));
            sag = Math.Max(sag, 15.3 + YaziGen(baslik, 7.5) + 30);
            return (c, sol, sag, ust, by - 40);
        }

        // ------------------------------------------------------------------ kalıp kesiti (önizlemede düzenlenebilir; rapor şekli)
        private static Cizim Kalip(DuvarHesap h, List<Duzen> duz)
        {
            var c = new Cizim(); var g = h.G;
            double B = h.B * 100, Xf = h.Xf * 100, Dt = h.Dt * 100, Hk = h.Hk * 100, H = g.H * 100, od = g.OnDolgu * 100, Ys = h.Ys * 100;
            double Xb(double y) => h.Xb(y / 100) * 100;
            double KotY(double y) => g.OnZeminKot + (y - od) / 100;
            double xbH = Xb(Hk), xbT = Xb(H);
            void Dz(double x, double y, double w, double hh, string ad, double deger, string birim, Action<DuvarGirdi, double> uygula)
                => duz.Add(new Duzen("kalip", x - w / 2, y - hh / 2, x + w / 2, y + hh / 2, ad, deger, birim, uygula));
            void DzOlcu(string ad, double deger, string birim, Action<DuvarGirdi, double> uygula)
            {
                if (c.Ogeler.Count == 0 || c.Ogeler[^1] is not OOlcu o) return;
                var p = o.Parcalar(); double w = YaziGen(o.Yazi(), o.H) + 8, hh = o.H + 6;
                bool dik = Math.Abs(Math.Abs(p.TAci) - 90) < 1;
                Dz(p.TX, p.TY, dik ? hh : w, dik ? w : hh, ad, deger, birim, uygula);
            }
            var dis = new List<(double, double)> { (Xf, H), (xbT, H), (xbH, Hk), (B, Dt), (B, 0), (0, 0), (0, Dt) };
            if (Xf > 0.01) dis.Add((Xf, Hk));
            DisEkle(dis, h);
            c.Coklu(KBeton, true, dis.Distinct().ToArray());
            if (g.Dis)
            {
                // grobeton dişin altından dolaşır; diş ölçüleri tıklanır
                double d0 = h.DisX0 * 100, d1 = h.DisX1 * 100, dd = g.DisDerinlik * 100;
                c.Coklu(KTarama, true, new List<(double, double)> { (-10, 0), (-10, -10), (d0 - 10, -10), (d0 - 10, -dd - 10), (d1 + 10, -dd - 10), (d1 + 10, -10), (B + 10, -10), (B + 10, 0) }.ToArray());
                OlcuCiz(c, d0, -dd, d1, -dd, 0, -dd - 22, false); DzOlcu("Kayma dişi genişliği", g.DisGen * 100, "cm", (gg, v) => gg.DisGen = v / 100);
                OlcuCiz(c, d0, -dd, d0, 0, d0 - 14, 0, true); DzOlcu("Kayma dişi derinliği", dd, "cm", (gg, v) => gg.DisDerinlik = v / 100);
            }
            else c.Dikdortgen(KTarama, -10, -10, B + 10, 0);
            if (g.Payandali)
            {
                var pp = h.PayandaPoligon.Select(q => (X: q.X * 100, Y: q.Y * 100)).ToArray();
                c.Kesikli(KBeton, pp[1].X, pp[1].Y, pp[2].X, pp[2].Y, 10, 5);
                string m = $"Payanda t = {Cm(g.PayandaKal)} cm, aralık {Cm(g.PayandaAra)} cm";
                double mx = (pp[1].X + pp[2].X) / 2 + 10, my = (pp[1].Y + pp[2].Y) / 2;
                c.Yazi(KYazi, mx, my, 9, m);
                Dz(mx + YaziGen(m, 9) / 4, my + 4.5, YaziGen(m, 9) / 2, 13, "Payanda kalınlığı", g.PayandaKal * 100, "cm", (gg, v) => gg.PayandaKal = v / 100);
                Dz(mx + YaziGen(m, 9) * 3 / 4, my + 4.5, YaziGen(m, 9) / 2, 13, "Payanda aralığı", g.PayandaAra * 100, "cm", (gg, v) => { gg.PayandaAra = v / 100; gg.Uzunluk = v / 100; });
            }
            if (g.Bodrum)
            {
                double dk = 15, xl = Xf - 110;
                c.Coklu(KBeton, false, (xl, H), (xbT, H), (xbT, H + dk), (xl, H + dk));
                c.Yazi(KYazi, xl + 4, H + dk + 5, 9, "Bodrum döşemesi (perdeyi üstten tutar)");
            }
            double onUz = Math.Max(100, Xf + 60);
            if (od > 0.5) { double xo = od >= Hk - 0.01 ? Xf : 0; c.Cizgi(KBeton, xo, od, xo - onUz, od); Tarama.Ekle(c, KTarama, "EARTH", 1, new[] { (xo - onUz, od - 17), (xo, od - 17), (xo, od), (xo - onUz, od) }); }
            double xs = Xb(Ys), xe = B + 120, tb = Math.Tan(g.Beta * Math.PI / 180);
            double Zy(double x) => Ys + (x - xs) * tb;
            c.Cizgi(KBeton, xs, Ys, xe, Zy(xe));
            Tarama.Ekle(c, KTarama, "EARTH", 1, new[] { (xs, Ys - 17), (xe, Zy(xe) - 17), (xe, Zy(xe)), (xs, Ys) });
            // sürşarj okları
            if (g.Surjarj >= 0)
            {
                double x0 = xs + 15, x1 = xe - 10, ya = 40; int n = Math.Max(2, (int)((x1 - x0) / 30));
                c.Cizgi(KYazi, x0, Zy(x0) + ya, x1, Zy(x1) + ya);
                for (int i = 0; i <= n; i++) { double x = x0 + (x1 - x0) * i / n, y = Zy(x); c.Cizgi(KYazi, x, y + ya, x, y + 4); c.Dolu(KYazi, (x, y + 2), (x - 2.5, y + 9), (x + 2.5, y + 9)); }
                string m = $"q = {N(g.Surjarj)} kN/m²"; double mx = (x0 + x1) / 2, my = Zy(mx) + ya + 5;
                c.Yazi(KYazi, mx, my, 10, m, 0, 1);
                Dz(mx, my + 5, YaziGen(m, 10) + 8, 16, "Sürşarj q", g.Surjarj, "kN/m²", (gg, v) => gg.Surjarj = v);
            }
            {
                string m = $"β = {N(g.Beta, 1)}°"; double mx = xe + 8, my = Zy(xe) + 3;
                c.Yazi(KYazi, mx, my, 10, m);
                Dz(mx + YaziGen(m, 10) / 2, my + 5, YaziGen(m, 10) + 8, 16, "Arka zemin eğimi β", g.Beta, "°", (gg, v) => gg.Beta = v);
            }
            // dolgu ve zemin bilgileri (tıklanır)
            double ix = xbH + 20, iy = Hk + (Ys - Hk) * 0.62;
            string[] dm = { $"γ = {N(g.Gamma)} kN/m³", $"φ′ = {N(g.Fi, 1)}°", $"δ = {N(g.Delta, 1)}°" };
            Action<DuvarGirdi, double>[] du = { (gg, v) => gg.Gamma = v, (gg, v) => gg.Fi = v, (gg, v) => gg.Delta = v };
            string[] da = { "Dolgu birim hacim ağırlığı γ", "Kayma direnci açısı φ′", "Duvar – zemin sürtünme açısı δ" };
            double[] dv = { g.Gamma, g.Fi, g.Delta }; string[] db = { "kN/m³", "°", "°" };
            if (B - xbH > 60)
            {
                c.Yazi(KYazi, ix, iy + 16, 9, "GERİ DOLGU", 0, 0);
                for (int i = 0; i < 3; i++) { double y = iy - i * 14; c.Yazi(KYazi, ix, y, 9, dm[i]); Dz(ix + YaziGen(dm[i], 9) / 2, y + 4.5, YaziGen(dm[i], 9) + 6, 13, da[i], dv[i], db[i], du[i]); }
            }
            string[] tm = { $"qt = {N(g.Qt)} kPa", $"tan δ = {N(g.TanDeltaTaban)}", $"SDS = {N(g.Sds, 3)}" };
            Action<DuvarGirdi, double>[] tu = { (gg, v) => gg.Qt = v, (gg, v) => gg.TanDeltaTaban = v, (gg, v) => gg.Sds = v };
            string[] ta = { "Tasarım taşıma gücü qt", "Taban sürtünme katsayısı tan δ", "SDS" }; double[] tv = { g.Qt, g.TanDeltaTaban, g.Sds }; string[] tbm = { "kPa", "", "" };
            for (int i = 0; i < 3; i++) { double x = 10 + i * (B / 3 + 10), y = -100; c.Yazi(KYazi, x, y, 9, tm[i]); Dz(x + YaziGen(tm[i], 9) / 2, y + 4.5, YaziGen(tm[i], 9) + 6, 13, ta[i], tv[i], tbm[i], tu[i]); }
            if (h.Hw > 1e-6)
            {
                double yw = h.Hw * 100; c.Kesikli(KDonatiOku, xbH, yw, xe, yw, 8, 4);
                string m = $"YAS (su) = {N(g.SuYuk)} m"; c.Yazi(KDonatiOku, xe - 5, yw + 3, 9, m, 0, 2);
                Dz(xe - 5 - YaziGen(m, 9) / 2, yw + 7.5, YaziGen(m, 9) + 6, 13, "Arkada su yüksekliği", g.SuYuk, "m", (gg, v) => gg.SuYuk = v);
            }
            // ölçüler (tıklanır)
            if (Xf > 0.5) { OlcuCiz(c, 0, 0, Xf, 0, 0, -35, false); DzOlcu("Ön ampatman", g.OnAmp * 100, "cm", (gg, v) => gg.OnAmp = v / 100); }
            OlcuCiz(c, Xf, 0, xbH, 0, 0, -35, false); DzOlcu("Gövde taban kalınlığı", g.TabanKal * 100, "cm", (gg, v) => gg.TabanKal = v / 100);
            if (B - xbH > 0.5) { OlcuCiz(c, xbH, 0, B, 0, 0, -35, false); DzOlcu("Arka ampatman", g.ArkaAmp * 100, "cm", (gg, v) => gg.ArkaAmp = v / 100); }
            OlcuCiz(c, 0, 0, B, 0, 0, -60, false); DzOlcu("Temel genişliği B (arka ampatman değişir)", B, "cm", (gg, v) => gg.ArkaAmp = Math.Max(0, v / 100 - gg.OnAmp - gg.TabanKal));
            OlcuCiz(c, Xf, H, xbT, H, 0, H + 20, false); DzOlcu("Gövde tepe kalınlığı", g.TepeKal * 100, "cm", (gg, v) => gg.TepeKal = v / 100);
            double ox = xe + 30;
            OlcuCiz(c, ox - 5, 0, ox - 5, Dt, ox, 0, true); DzOlcu("Temel kalınlığı", g.TemelKal * 100, "cm", (gg, v) => { double d = v / 100 - gg.TemelKal; gg.TemelKal = v / 100; gg.H += d; gg.OnDolgu += d; });
            if (Hk > Dt + 0.5) { OlcuCiz(c, ox - 5, Dt, ox - 5, Hk, ox, 0, true); DzOlcu("Guse", g.Guse * 100, "cm", (gg, v) => gg.Guse = v / 100); }
            OlcuCiz(c, ox - 5, Hk, ox - 5, H, ox, 0, true); DzOlcu("Gövde yüksekliği (temel üstünden)", H - Hk, "cm", (gg, v) => gg.H = v / 100 + gg.TemelKal + Math.Max(0, gg.Guse));
            OlcuCiz(c, ox - 5, 0, ox - 5, H, ox + 30, 0, true); DzOlcu("Toplam yükseklik H", H, "cm", (gg, v) => gg.H = v / 100);
            if (od > 0.5) { OlcuCiz(c, -onUz - 30, 0, -onUz - 30, od, -onUz - 35, 0, true); DzOlcu("Ön dolgu yüksekliği", od, "cm", (gg, v) => gg.OnDolgu = v / 100); }
            // kotlar (tıklanır)
            double xk = Math.Min(0, Xf) - onUz + 20;
            void KotD(double y, string ad, Action<DuvarGirdi, double> uygula)
            {
                Kot(c, xk, y, KotY(y)); string m = KotYazi(KotY(y));
                Dz(xk + 2.5 + YaziGen(m, 7.5) / 2, y + 13.75, YaziGen(m, 7.5) + 6, 12, ad, Math.Round(KotY(y), 3), "m", uygula);
            }
            KotD(H, "Duvar tepe kotu (H değişir)", (gg, v) => gg.H = gg.OnDolgu + (v - gg.OnZeminKot));
            if (od > 0.5) KotD(od, "Ön zemin kotu (kot referansı)", (gg, v) => gg.OnZeminKot = v);
            KotD(Dt, "Temel üst kotu (ön dolgu değişir)", (gg, v) => gg.OnDolgu = gg.TemelKal + gg.OnZeminKot - v);
            KotD(0, "Temel alt kotu (ön dolgu değişir)", (gg, v) => gg.OnDolgu = gg.OnZeminKot - v);
            return c;
        }

        // ------------------------------------------------------------------ vaziyet planı ve metraj özeti
        public sealed record KesitMetraj(string Ad, double Boy, double BetonM, double KalipM, double DemirM, Dictionary<int, double> CapKgM)
        {
            public double Beton => BetonM * Boy; public double Kalip => KalipM * Boy; public double Demir => DemirM * Boy;
        }

        public static KesitMetraj Metraj(KesitKaydi k, DuvarHesap h)
        {
            double L = Math.Max(1e-9, h.G.Uzunluk);
            var caplar = h.Pozlar.GroupBy(p => p.Cap).ToDictionary(gp => gp.Key, gp => gp.Sum(p => p.Adet * p.Boy * 0.00617 * p.Cap * p.Cap) / L);
            // birim boy kalıbı: iki uç yüzü hariç (uzun duvarda uçlar ihmal edilir)
            return new KesitMetraj(k.Ad, k.Boy, h.AlanBeton, (h.KalipM2 - 2 * h.AlanBeton) / L, caplar.Values.Sum(), caplar);
        }

        private static Cizim MetrajTablosu(List<KesitMetraj> m)
        {
            var c = new Cizim(); double[] s = { 70, 75, 75, 75, 85 }; double w = s.Sum(), y = 0;
            void Satir(string[] h, bool kalin = false)
            {
                double x = 0; c.Dikdortgen(KTablo, 0, y - Sat, w, y);
                for (int i = 0; i < s.Length; i++) { if (i > 0) c.Cizgi(KTablo, x, y - Sat, x, y); c.Yazi(kalin ? KKesitIsmi : KTabloYazi, x + s[i] / 2, y - Sat / 2, 6.5, h[i], 0, 1, true); x += s[i]; }
                y -= Sat;
            }
            c.Yazi(KTabloYazi, 2.44, 2.44, 5.85, "İSTİNAT DUVARLARI METRAJ ÖZETİ");
            Satir(new[] { "KESİT", "BOY (m)", "BETON (m³)", "KALIP (m²)", "DEMİR (kg)" });
            foreach (var k in m) Satir(new[] { k.Ad, k.Boy.ToString("0.00", Inv), k.Beton.ToString("0.00", Inv), k.Kalip.ToString("0.00", Inv), k.Demir.ToString("0.00", Inv) });
            Satir(new[] { "TOPLAM", m.Sum(k => k.Boy).ToString("0.00", Inv), m.Sum(k => k.Beton).ToString("0.00", Inv), m.Sum(k => k.Kalip).ToString("0.00", Inv), m.Sum(k => k.Demir).ToString("0.00", Inv) }, true);
            y -= 6.5;
            var caplar = m.SelectMany(k => k.CapKgM.Keys).Distinct().OrderBy(x => x).ToList();
            Satir(new[] { "ÇAP (mm)", "", "", "", "AĞIRLIK (kg)" });
            foreach (var cp in caplar) Satir(new[] { $"ø{cp}", "", "", "", m.Sum(k => k.CapKgM.TryGetValue(cp, out var v) ? v * k.Boy : 0).ToString("0.00", Inv) });
            double ince = m.Sum(k => k.CapKgM.Where(p => p.Key <= 12).Sum(p => p.Value) * k.Boy), kalin = m.Sum(k => k.CapKgM.Where(p => p.Key >= 14).Sum(p => p.Value) * k.Boy);
            Satir(new[] { "İNCE (8..12)", "", "", "", ince.ToString("0.00", Inv) });
            Satir(new[] { "KALIN (14..40)", "", "", "", kalin.ToString("0.00", Inv) });
            c.Yazi(KYazi, 0, y - 22, 10, "Beton ve kalıp duvar boyunca (uç yüzler hariç), demir ağırlığı fire hariçtir.");
            return c;
        }

        private static Cizim Plan(PlanVeri p, double genMax, double yukMax, List<KesitKaydi> kesitler)
        {
            var c = new Cizim();
            if (p == null || p.Hatlar.Count == 0) return c;
            double x0 = p.Hatlar.Min(h => h.N.Min(n => n[0])), x1 = p.Hatlar.Max(h => h.N.Max(n => n[0])), y0 = p.Hatlar.Min(h => h.N.Min(n => n[1])), y1 = p.Hatlar.Max(h => h.N.Max(n => n[1]));
            double s = Math.Min(genMax / Math.Max(1e-6, x1 - x0), yukMax / Math.Max(1e-6, y1 - y0));
            var yuks = p.Hatlar.Where(h => h.Yuk > 0).Select(h => h.Yuk).Distinct().OrderBy(v => v).ToList();
            (double, double) T(double[] n) => ((n[0] - x0) * s, (n[1] - y0) * s);
            // kot yazıları ve işaretleri (örnek plandaki -MM_kot katmanı)
            // blok ekleme noktaları güvenilmez (blok tabanı kaydırılmış olabilir): işaret, kot değeri yazısının soluna çizilir; plan dışındaki yazılar alınmaz
            double px = (x1 - x0) * 0.05, py = (y1 - y0) * 0.05;
            foreach (var y in (p.Yazilar ?? new()).Where(y => !string.IsNullOrEmpty(y.Metin) && y.X > x0 - px && y.X < x1 + px && y.Y > y0 - py && y.Y < y1 + py))
            {
                var (kx, ky) = T(new[] { y.X, y.Y }); double yh = Math.Max(3, y.H * s);
                c.Yazi(KPlanKot, kx, ky, yh, y.Metin, y.Aci * 180 / Math.PI);
                if (System.Text.RegularExpressions.Regex.IsMatch(y.Metin, @"^[+\-±]?\d+[.,]\d+$"))
                {
                    double r = yh * 0.55, cx = kx - r * 1.6, cy = ky + yh * 0.3;
                    c.Daire(KPlanKot, cx, cy, r); c.Cizgi(KPlanKot, cx - r * 1.5, cy, cx + r * 1.5, cy); c.Cizgi(KPlanKot, cx, cy - r * 1.5, cx, cy + r * 1.5);
                }
            }
            var etiketler = new List<(double X, double Y, string Ad)>();
            foreach (var h in p.Hatlar.OrderBy(h => h.Yuk > 0 ? 1 : 0).ThenByDescending(h => h.Boy))
            {
                var k = h.Yuk > 0 ? DuvarKatmani(h.Yuk, yuks.IndexOf(h.Yuk)) : KArsa;
                c.Coklu(k, false, h.N.Select(T).ToArray());
                if (h.Yuk <= 0) continue;
                // etiket: her duvar parçasında (örnek plan), en uzun doğrunun ortasında, doğrultusunda, altı çizili; aynı adın yakınında tekrar yazılmaz
                int ei = 0; double el = 0;
                for (int i = 0; i + 1 < h.N.Count; i++) { double l = Math.Sqrt(Math.Pow(h.N[i + 1][0] - h.N[i][0], 2) + Math.Pow(h.N[i + 1][1] - h.N[i][1], 2)); if (l > el) { el = l; ei = i; } }
                string ad = kesitler.FirstOrDefault(kk => Math.Abs(kk.GorunenYuk - h.Yuk) < 1e-6)?.Ad ?? IstinatProje.KesitAdi(h.Yuk);
                string m = $"%%U{ad} ist.duv.";
                if (el * s < 12) continue;
                var (ax, ay) = T(h.N[ei]); var (bx, by) = T(h.N[ei + 1]);
                double aci = Math.Atan2(by - ay, bx - ax) * 180 / Math.PI; if (aci > 90.01) aci -= 180; if (aci < -89.99) aci += 180;
                double yh = Math.Clamp(el * s / (m.Length - 3) / 0.52, 6, 10);
                double ar = aci * Math.PI / 180, mx = (ax + bx) / 2 - Math.Sin(ar) * (yh * 0.4 + 3), my = (ay + by) / 2 + Math.Cos(ar) * (yh * 0.4 + 3);
                if (etiketler.Any(e => Math.Sqrt(Sq(e.X - mx) + Sq(e.Y - my)) < (e.Ad == ad ? 150 : 45))) continue;
                etiketler.Add((mx, my, ad));
                c.Yazi(KKesitIsmi, mx, my, yh, m, aci, 1);
                { double qx = (ax + bx) / 2, qy = (ay + by) / 2, nx = -Math.Sin(ar) * 14, ny = Math.Cos(ar) * 14; c.Cizgi(KKesitCizgi, qx - nx, qy - ny, qx + nx, qy + ny); }   // kesit yeri işareti
            }
            // lejant
            double ly = -50;
            foreach (var yk in yuks)
            {
                var kat = DuvarKatmani(yk, yuks.IndexOf(yk)); double boy = p.Hatlar.Where(h => h.Yuk == yk).Sum(h => h.Boy);
                string ad = kesitler.FirstOrDefault(kk => Math.Abs(kk.GorunenYuk - yk) < 1e-6)?.Ad ?? IstinatProje.KesitAdi(yk);
                c.Cizgi(kat, 0, ly + 5, 60, ly + 5);
                c.Yazi(KYazi, 75, ly, 6, $"{ad} istinat duvarı : {N(boy, 1)} m");
                ly -= 12;
            }
            c.Yazi(KKesitIsmi, 0, ly - 20, 10, "%%UİSTİNAT DUVARLARI VAZİYET PLANI");
            return c;
        }

        /// <summary>
        /// Antet üstündeki bilgi tabloları (örnek pafta düzeni, 287,5 genişlik; orijin antet kutusunun sol alt köşesi, kutu üstü 150):
        /// Yönetmelikler, Deprem Parametreleri, Zemin Parametreleri, Malzeme Özellikleri ve paspayları.
        /// </summary>
        private static Cizim BilgiSutunu(DuvarHesap h)
        {
            var c = new Cizim(); var g = h.G;
            const double W = 287.5, a = 1.67, b = 285.83, ayir = 154.3, bas = 17.42, sat = 13.28;
            double y = 264.17 + 4 * (bas + 2.5) + 14 * sat, ustDis = y;   // 4 bölüm, 14 satır: tabloların altı örnekteki gibi 266,67
            void Bolum(string baslik, IList<string[]> satirlar, int sutun)
            {
                double y0 = y;
                c.Cizgi(KBilgiCizgi, a, y, b, y);
                c.Yazi(KBilgiAna, W / 2, y - bas / 2, 7.5, baslik, 0, 1, true); y -= bas; c.Cizgi(KBilgiCizgi, a, y, b, y);
                foreach (var s in satirlar)
                {
                    if (sutun == 1) c.Yazi(KBilgiYazi, W / 2, y - sat / 2, 5, s[0], 0, 1, true);
                    else if (sutun == 2)
                    {
                        c.Yazi(KBilgiYazi, ayir - 4, y - sat / 2, 5, s[0], 0, 2, true);
                        c.Yazi(KBilgiYazi, (ayir + b) / 2, y - sat / 2, 5, s[1], 0, 1, true);
                    }
                    else
                    {
                        bool basSat = s.Length > 3;
                        c.Yazi(basSat ? KBilgiBaslik : KBilgiBaslik, 67.48 / 2 + 15, y - sat / 2, 5, s[0], 0, 1, true);
                        c.Yazi(basSat ? KBilgiBaslik : KBilgiYazi, (67.48 + ayir) / 2, y - sat / 2, 5, s[1], 0, 1, true);
                        c.Yazi(basSat ? KBilgiBaslik : KBilgiYazi, (ayir + b) / 2, y - sat / 2, 5, s[2], 0, 1, true);
                    }
                    y -= sat; c.Cizgi(KBilgiCizgi, a, y, b, y);
                }
                c.Cizgi(KBilgiCizgi, a, y0, a, y); c.Cizgi(KBilgiCizgi, b, y0, b, y);
                if (sutun >= 2) c.Cizgi(KBilgiCizgi, ayir, y0 - bas, ayir, y);
                if (sutun == 3) c.Cizgi(KBilgiCizgi, 67.48, y0 - bas, 67.48, y);
                y -= 2.5;
            }
            string D(string s) => string.IsNullOrWhiteSpace(s) ? "—" : s.Trim();
            Bolum("Yönetmelikler", new List<string[]> { new[] { "TS500-2000, TS 498, TBDY 2018 (Bölüm 16 – istinat yapıları), TS 708" } }, 1);
            Bolum("Deprem Parametreleri", new List<string[]>
            {
                new[] { "Enlem, Boylam", D(g.Konum) },
                new[] { "Ss / S1 (DD2)", g.Ss > 0 ? $"{N(g.Ss, 3)} / {N(g.S1, 3)}" : "—" },
                new[] { "SDs / SD1 (DD2)", g.Sd1 > 0 ? $"{N(g.Sds, 3)} / {N(g.Sd1, 3)}" : N(g.Sds, 3) },
                new[] { "r / kh / kv", $"{N(g.R, 1)} / {N(h.Kh, 3)} / {N(h.Kv, 3)}" },
                new[] { "Zemin Sınıfı", D(g.ZeminSinifi) },
            }, 2);
            Bolum("Zemin Parametreleri", new List<string[]>
            {
                new[] { "Temel Taşıma Gücü Tasarım Dayanımı (kPa)", N(g.Qt, 1) },
                new[] { "Taban Sürtünme Katsayısı tan δ", N(g.TanDeltaTaban) },
                new[] { "Geri Dolgu γ (kN/m³) / φ′ (°)", $"{N(g.Gamma)} / {N(g.Fi, 1)}" },
                new[] { "Yeraltı Suyu (temel altından)", h.Hw > 1e-6 ? $"{N(h.Hw)} m" : "yok" },
            }, 2);
            Bolum("Malzeme Özellikleri", new List<string[]>
            {
                new[] { "", "Malzeme", "Donatı Sınıfı", "" },
                new[] { "Gövde", g.Beton, g.Celik },
                new[] { "Temel", g.Beton, g.Celik },
                new[] { "Grobeton", "C16", "-" },
            }, 3);
            c.Coklu(KBilgiCizgi, false, (0, ustDis), (W, ustDis), (W, y + 2.5 - a), (0, y + 2.5 - a), (0, ustDis));
            // paspayları (örnek: ayrı kutu, başlık 7,5, satırlar 5)
            double py = Math.Min(y - 12, 255);
            double ky = py;
            c.Yazi(KBilgiAna, 7.95, py, 7.5, "Uygulamada Dikkat Edilecek Paspayları"); py -= 11.68;
            foreach (var (s1, s2) in new[] { ("Temellerde", $"Asal demir yüzeyinden {N(g.Paspayi, 1)} cm"), ("Gövdede", $"Asal demir yüzeyinden {N(g.Paspayi, 1)} cm"), ("Grobeton", "Temel altında 10 cm") })
            {
                c.Yazi(KBilgiYazi, 7.95, py, 5, s1); c.Yazi(KBilgiYazi, 82.95, py, 5, ":"); c.Yazi(KBilgiYazi, 90.45, py, 5, s2); py -= 10;
            }
            c.Dikdortgen(KBilgiCizgi, 0, py + 2, W, ky + 15);
            return c;
        }

        // ------------------------------------------------------------------ pafta
        public static string[] Notlar(DuvarHesap h)
        {
            var g = h.G;
            return new[]
            {
                $"Beton {g.Beton}, donatı {g.Celik}; net paspayı {N(g.Paspayi, 1)} cm. Temel altına 10 cm grobeton dökülecektir.",
                $"Bindirme ve kenetlenme boyu en az {g.KenetCarpan:0}ø; aynı kesitte çubukların en çok yarısı eklenecektir.",
                $"Geri dolgu malzemesi {g.GeriDolgu} olacaktır; dolgu en çok 30 cm'lik tabakalar hâlinde sıkıştırılacak, duvar betonu tasarım dayanımına ulaşmadan dolgu yapılmayacaktır.",
                $"Barbakanlar ø{N(g.BarbakanCap, 0)}/{N(g.BarbakanAra, 0)} cm şaşırtmalı yerleştirilecek; gövde arka dibinde çakıl filtre ve delikli drenaj borusu bulunacaktır. Hesapta " + (h.Hw > 1e-6 ? $"temel altından {N(h.Hw)} m yeraltı suyu alınmıştır." : "duvar arkasında su basıncı oluşmadığı kabul edilmiştir."),
                "En çok 15–20 m'de bir genleşme derzi, 5–7 m'de bir büzülme derzi bırakılacaktır.",
                $"Temel zemini tasarım taşıma gücü qt = {N(g.Qt)} kPa, taban sürtünme katsayısı tan δ = {N(g.TanDeltaTaban)} alınmıştır; kazı tabanında zemin etüdüne uygunluk kontrol edilecektir.",
                $"Hesap: TBDY 2018 Bölüm 16 (SDS = {N(g.Sds, 3)}, r = {N(g.R, 1)}, kh = {N(h.Kh, 3)}; Mononobe – Okabe), betonarme TS 500. Duvar üstünde q = {N(g.Surjarj)} kN/m² sürşarj aşılmayacaktır.",
            };
        }

        /// <summary>Tek kesitlik eski çağrı (rapor, testler).</summary>
        public static DuvarPafta Uret(DuvarHesap h) => Uret(new List<(KesitKaydi, DuvarHesap)> { (new KesitKaydi { Ad = IstinatProje.KesitAdi(h.G.H - h.G.OnDolgu), G = h.G }, h) }, 0, null);

        public static DuvarPafta Uret(List<(KesitKaydi K, DuvarHesap H)> ks, int secili, PlanVeri plan)
        {
            var p = new DuvarPafta();
            secili = Math.Clamp(secili, 0, ks.Count - 1);
            var (sk, sh) = ks[secili];
            p.Gorunusler["kalip"] = Kalip(sh, p.Duzenler);
            // kesit çerçeveleri
            var parcalar = ks.Select(t => KesitPaftasi(t.K, t.H)).ToList();
            {
                var on = parcalar[secili]; var c = new Cizim(); Ekle(c, on.C, 0, 0);
                c.Dikdortgen(KDetayAntet, on.Sol, on.Alt, on.Sag, on.Ust);
                p.Gorunusler["kesit"] = c;
            }
            var metraj = ks.Select(t => Metraj(t.K, t.H)).ToList();
            bool metrajVar = metraj.Any(m => m.Boy > 0);
            var mt = metrajVar ? MetrajTablosu(metraj) : null;
            if (mt != null) p.Gorunusler["metraj"] = mt;

            // pafta yüksekliği: çerçeve iç yüksekliği tüm kesitleri almalı (2250'den başlar, 250 adımla büyür)
            double hp = PaftaYukseklik, ic = 20, kenar = 25, ara = 25;
            double gerek = parcalar.Max(t => t.Ust - t.Alt) + 2 * ic + 2 * kenar + 2 * 25;
            while (gerek > hp - 1e-6) hp += 250;   // × 2 sonrası 4500 + 500 adım
            double ay1 = 0, ay0 = -hp + 2 * 25;                // SheetView iç alanı
            double cUst = ay1 - kenar, cAlt = ay0 + kenar;   // çerçeve dış kenarları
            double x = 0;
            // sol: vaziyet planı + metraj
            var planC = Plan(plan, hp * 0.95, (cUst - cAlt) * 0.55, ks.Select(t => t.K).ToList());
            if (planC.Ogeler.Count > 0)   // metraj tablosu paftaya konmaz (yalnız programdaki "Metraj özeti" sekmesinde)
            {
                double solGen = 0, y = cUst - 60;
                if (planC.Ogeler.Count > 0)
                {
                    var b = planC.Sinir(); Ekle(p.Tum, planC, 60 - b.X0, y - b.Y1); solGen = Math.Max(solGen, b.X1 - b.X0); y -= b.Y1 - b.Y0 + 60;
                    p.Gorunusler["plan"] = planC;
                }
                x = solGen + 120;
            }
            // kesit çerçeveleri: duvar tepeleri aynı hizada
            double ustDunya = cUst - ic;
            foreach (var t in parcalar)
            {
                double dx = x + ic - t.Sol, dy = ustDunya - t.Ust;
                Ekle(p.Tum, t.C, dx, dy);
                double w = t.Sag - t.Sol + 2 * ic;
                p.Tum.Dikdortgen(KDetayAntet, x, cAlt, x + w, cUst);
                p.Tum.Dikdortgen(KDetayAntet, x + ic, cAlt + ic, x + w - ic, cUst - ic);
                x += w + ara;
            }
            // antet (sağ alt, 1/25: şablonun yarısı)
            var g = sh.G;
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, null, string.IsNullOrWhiteSpace(g.DuvarAdi) ? "İSTİNAT DUVARI" : g.DuvarAdi.ToUpper(Tr)),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "İSTİNAT DUVARI KESİTLERİ",
                ["1:50"] = "1:25",
                ["S235"] = g.Beton + " / " + g.Celik,
            };
            double aGen = SutunGen * AntetOlcek, sx0 = x, sx1 = sx0 + aGen;
            Ekle(p.Tum, AntetModel(sablonDegis), sx0, ay0);
            Ekle(p.Tum, BilgiSutunu(sh), sx0, ay0);
            p.Tum.Ogeler.Add(new OSablon(Katmanlar.PaftaAlan, sx0, ay0, sablonDegis));
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 365.6 * AntetOlcek, ay0 + 75 * AntetOlcek, 5, DateTime.Today.ToString("dd.MM.yyyy"), 0, 1, true);
            p.Tum.Yazi(Katmanlar.Antet10, sx0 + 431.2 * AntetOlcek, ay0 + 17.5 * AntetOlcek, 5, "1 / 1", 0, 1, true);
            // örnek antetteki imza satırları (çelik şablonunda yok)
            {
                string muh = string.IsNullOrWhiteSpace(g.HazirlayanMuhendis) ? "" : g.HazirlayanMuhendis.ToUpper(Tr);
                var sat = new[] { ("Çizen", muh), ("Hesaplayan", muh), ("Kontrol", ""), ("Sunan", "") };
                for (int i = 0; i < sat.Length; i++)
                {
                    double yy = ay0 + 41.36 - i * 12.5;
                    p.Tum.Yazi(Katmanlar.Antet10, sx0 + 4.96, yy, 5, sat[i].Item1);
                    if (sat[i].Item2.Length > 0) p.Tum.Yazi(Katmanlar.Antet10, sx0 + 39.92, yy, 5, sat[i].Item2);
                }
            }
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, sx0, ay0, sx1, ay0 + AntetYuk * AntetOlcek);
            p.Tum.Dikdortgen(Katmanlar.PaftaAlan, 0, ay0, sx1, ay1);
            p.Tum.Dikdortgen(Katmanlar.PaftaIc, -12.5, ay0 - 12.5, sx1 + 12.5, ay1 + 12.5);
            p.Tum.Dikdortgen(Katmanlar.Pafta, -25, ay0 - 25, sx1 + 25, ay1 + 25);
            // Plan ID düzeni: tüm pafta × 2 (1/25 detay; yazılar 10, pafta 4500, antet tam boy). Ölçü yazısı boyu ve ölçülen değer değişmez.
            p.Tum.Olcekle(PaftaCarpan);
            for (int i = 0; i < p.Tum.Ogeler.Count; i++)
                p.Tum.Ogeler[i] = p.Tum.Ogeler[i] switch
                {
                    OTarama t => t with { Olcek = t.Olcek * PaftaCarpan, Halkalar = t.Halkalar.Select(hh => hh.Select(q => (q.X * PaftaCarpan, q.Y * PaftaCarpan)).ToArray()).ToArray() },
                    OSablon s => s with { Dx = s.Dx * PaftaCarpan, Dy = s.Dy * PaftaCarpan },
                    var o => o,
                };
            return p;
        }
    }
}
