using System.Globalization;
using CelikCati;

namespace CelikPrefabrik
{
    public sealed class PrefabrikPafta
    {
        public Cizim Tum { get; } = new();
        public Dictionary<string, Cizim> Gorunusler { get; } = new();
        /// <summary>Profil metrajı: profil, tanım, toplam boy (m), kg.</summary>
        public List<(string Profil, string Tanim, double Boy, double Kg)> Metraj { get; } = new();
        public double CelikKg => Metraj.Sum(m => m.Kg);
        public double GalvanizM2;
        public List<(string Poz, string Tanim, int Adet)> Baglanti { get; } = new();
        public List<(string Ad, double L, double H, double Kg, string Kesim)> PanelListe { get; } = new();
        /// <summary>Bağlantı çizelgesi: birleşim, bağlantı elemanı, adet / aralık.</summary>
        public List<(string Birlesim, string Eleman, string Adet)> BaglantiCizelgesi { get; } = new();
        /// <summary>Pafta yerleşim bilgisi (test kaydı): görünüş yükseklikleri ve pafta (SheetViewOut) ölçüsü.</summary>
        public string Yerlesim = "";
    }

    /// <summary>Hafif çelik yapı paftası: ankraj planı, montaj planı, duvar panel görünüşleri, makaslar, çatı üst / alt planı, perspektif, detaylar, tablolar.</summary>
    public static partial class CizimUret
    {
        private static readonly CultureInfo Tr = new("tr-TR"), Inv = CultureInfo.InvariantCulture;
        // model birimi mm: 1:50'de 1 mm = 0,1 birim
        private const double S50 = 0.1, S25 = 0.2, S10 = 0.5, S5 = 1.0, S2 = 2.5;
        private const double Yh = 10;
        public const double SutunGen = 575, PaftaYukseklik = 4500;
        public static readonly Katman KRay = new("CELIK RAY (BEYKENT)", 4, 0, 140, 170, 25);
        public static readonly Katman KDikme = new("CELIK DIKME (BEYKENT)", 5, 40, 70, 200, 30);
        public static readonly Katman KLento = new("CELIK LENTO (BEYKENT)", 30, 214, 120, 20, 30);
        public static readonly Katman KMakas = new("CELIK MAKAS (BEYKENT)", 2, 190, 130, 0, 35);
        public static readonly Katman KOrgu = new("CELIK MAKAS ORGU (BEYKENT)", 5, 40, 70, 200, 25);
        public static readonly Katman KAsik = new("CELIK ASIK (BEYKENT)", 4, 0, 140, 170, 20);
        public static readonly Katman KPanel = new("PANEL SINIRI (BEYKENT)", 6, 170, 40, 170, 35);
        public static readonly Katman KHatil = new("TEMEL HATILI (BEYKENT)", 3, 20, 140, 60, 30);
        public static readonly Katman KTemel = new("TEMEL (BEYKENT)", 8, 150, 150, 150, 18);
        public static readonly Katman KSacak = new("SACAK (BEYKENT)", 7, 60, 60, 60, 30);

        private static string Mm(double mm) => Math.Round(mm).ToString("0", Inv);
        private static string N(double x, int d = 2) => x.ToString("0." + new string('#', d), Tr);
        public static string KotYazi(double k) => (Math.Abs(k) < 0.0005 ? "±" : k > 0 ? "+" : "") + k.ToString("0.00", Inv);

        /// <summary>BEYKENT standart kot sembolü (Çelik Çatı / Platform / Merdiven / Plan ID ile aynı); kot metre (çelik tabanına göre verilir, su basman kotu eklenerek yazılır).</summary>
        [ThreadStatic] private static double _tabanKot;   // çizimdeki kotlar su basman kotuna göre (Uret başında atanır)
        private static void KotIsareti(Cizim c, double x, double y, double kotM, bool sag = true)
        {
            double k = 100 / c.S, R = 0.0652 * k, e = 0.087 * k, s = sag ? 1 : -1;
            kotM += _tabanKot;
            string m = (Math.Abs(kotM) < 0.0005 ? "±" : kotM > 0 ? "+" : "") + kotM.ToString("0.00", Inv);
            double uz = Math.Max(0.40, 0.078 + m.Length * 0.052 + 0.05) * k;
            c.Daire(Katmanlar.KotCizgi, x, y, R);
            (double, double)[] Ceyrek(double a0) => new[] { (x, y) }.Concat(Enumerable.Range(0, 7).Select(i => { double t = a0 + Math.PI / 2 * i / 6; return (x + R * Math.Cos(t), y + R * Math.Sin(t)); })).ToArray();
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(0));
            c.Dolu(Katmanlar.KotCizgi, Ceyrek(Math.PI));
            c.Cizgi(Katmanlar.KotCizgi, x - s * e, y, x + s * (uz - e), y);
            c.Cizgi(Katmanlar.KotCizgi, x, y - e, x, y + e);
            c.Yazi(Katmanlar.Kot, x + s * 0.078 * k, y + 0.01 * k, 10, m, 0, sag ? 0 : 2);
        }

        private static void Olc(Cizim c, double x1, double y1, double x2, double y2, double ofs, string metin = null)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (l < 1e-6) return;
            double nx = -(y2 - y1) / l, ny = (x2 - x1) / l;
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x1, y1, x2, y2, x1 + nx * ofs, y1 + ny * ofs, null, metin ?? Mm(l), Yh);
        }
        /// <summary>Zincir ölçü: u değerleri boyunca; yatay ise (u, v) noktaları, değilse (v, u). ofs: ölçü çizgisinin uzaklığı (model mm, işaret yönü).</summary>
        private static void Zincir(Cizim c, IEnumerable<double> uu, double v, double ofs, bool yatay = true, double enAz = 30)
        {
            var u = uu.Distinct().OrderBy(x => x).ToList();
            for (int i = u.Count - 2; i > 0; i--) if (u[i + 1] - u[i] < enAz || u[i] - u[i - 1] < enAz) u.RemoveAt(i);
            for (int i = 0; i + 1 < u.Count; i++)
            {
                if (u[i + 1] - u[i] < 1) continue;
                if (yatay) c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, u[i], v, u[i + 1], v, u[i], v + ofs, 0, Mm(u[i + 1] - u[i]), Yh);
                else c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, v, u[i], v, u[i + 1], v + ofs, u[i], 90, Mm(u[i + 1] - u[i]), Yh);
            }
        }
        private static void Baslik(Cizim c, string metin)
        {
            var b = c.Sinir();
            c.Ogeler.Add(new OYazi(Katmanlar.Baslik, (b.X0 + b.X1) / 2, b.Y0 - 52, 22, metin, 0, 1));
        }
        /// <summary>Yazı (DWG tek satır yazı sınırı 256 karakter: uzun metin satırlara bölünür).</summary>
        private static void Not(Cizim c, double x, double y, string m, double h = Yh, int hiza = 0, Katman k = null)
        {
            double yy = y;
            foreach (var s in Sar(m, 200)) { c.Yazi(k ?? Katmanlar.Yazi, x, yy, h, s, 0, hiza); yy -= h * 1.6 / c.S; }
        }
        /// <summary>Görünüşün altına açıklama (dünya biriminde, satırlara bölünmüş).</summary>
        private static void AltNot(Cizim c, string m)
        {
            var sn = c.Sinir(); double y = sn.Y0 - 30;
            foreach (var s in Sar(m, 220)) { c.Ogeler.Add(new OYazi(Katmanlar.Yazi, sn.X0, y, 9, s, 0, 0)); y -= 15; }
        }
        private static IEnumerable<string> Sar(string m, int enCok)
        {
            var s = new System.Text.StringBuilder();
            foreach (var kelime in m.Split(' '))
            {
                if (s.Length > 0 && s.Length + 1 + kelime.Length > enCok) { yield return s.ToString(); s.Clear(); }
                if (s.Length > 0) s.Append(' ');
                s.Append(kelime);
            }
            if (s.Length > 0) yield return s.ToString();
        }
        private static void BetonTarama(Cizim c, double u0, double v0, double u1, double v1, double ara)
        {
            double w = u1 - u0, h = v1 - v0;
            for (double d = ara; d < w + h; d += ara)
            {
                double ax = u0 + Math.Max(0, d - h), ay = v0 + Math.Min(d, h), bx = u0 + Math.Min(d, w), by = v0 + Math.Max(0, d - w);
                c.Cizgi(Katmanlar.Tarama, ax, ay, bx, by);
            }
        }
        /// <summary>Eksen boyunca kalınlıklı çubuk (dört köşe).</summary>
        private static void Cubuk(Cizim c, Katman k, double x1, double y1, double x2, double y2, double gen)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)); if (l < 1e-6) return;
            double nx = -(y2 - y1) / l * gen / 2, ny = (x2 - x1) / l * gen / 2;
            c.Coklu(k, true, (x1 + nx, y1 + ny), (x2 + nx, y2 + ny), (x2 - nx, y2 - ny), (x1 - nx, y1 - ny));
        }
        /// <summary>Kırık eksen boyunca sabit kalınlıklı kuşak (köşelerde gönyeli): kapalı çokgen.</summary>
        private static void Kusak(Cizim c, Katman k, IList<(double X, double Y)> yol, double gen)
        {
            int n = yol.Count; if (n < 2) return;
            var sol = new List<(double, double)>(); var sag = new List<(double, double)>();
            for (int i = 0; i < n; i++)
            {
                (double X, double Y) Nrm(int a, int b) { double dx = yol[b].X - yol[a].X, dy = yol[b].Y - yol[a].Y, l = Math.Sqrt(dx * dx + dy * dy); return l < 1e-9 ? (0, 0) : (-dy / l, dx / l); }
                var n1 = i > 0 ? Nrm(i - 1, i) : Nrm(i, i + 1); var n2 = i < n - 1 ? Nrm(i, i + 1) : n1;
                double carp = 1 + n1.X * n2.X + n1.Y * n2.Y; if (carp < 0.2) carp = 0.2;
                double mx = (n1.X + n2.X) * gen / 2 / carp, my = (n1.Y + n2.Y) * gen / 2 / carp;
                sol.Add((yol[i].X + mx, yol[i].Y + my)); sag.Add((yol[i].X - mx, yol[i].Y - my));
            }
            sag.Reverse();
            c.Coklu(k, true, sol.Concat(sag).ToArray());
        }

        /// <summary>
        /// Çerçeveli tablo (sol üst köşe x, y; dünya birimi). Dönüş: tablonun alt kenarı. Başlık satırı ANTET BASLIK, hücreler ANTET YAZI katmanında.
        /// </summary>
        private static double Tablo(Cizim c, double x, double y, string baslik, string[] kolon, double[] gen, IList<string[]> satirlar, double sh = 16, double yh = 8.5)
        {
            double w = gen.Sum(), yy = y;
            void Kutu(double a, double b2, double cc, double d) => c.Ogeler.Add(new OCoklu(Katmanlar.Tablo, new[] { (a, b2), (cc, b2), (cc, d), (a, d) }, true));
            void Yaz(Katman k, double px, double py, string m, int hiza, double h) => c.Ogeler.Add(new OYazi(k, px, py, h, m, 0, hiza, true));
            if (!string.IsNullOrEmpty(baslik)) { Kutu(x, yy - sh - 4, x + w, yy); Yaz(Katmanlar.TabloBaslik1, x + w / 2, yy - (sh + 4) / 2, baslik, 1, yh + 2.5); yy -= sh + 4; }
            Kutu(x, yy - sh, x + w, yy);
            double xx = x;
            for (int i = 0; i < kolon.Length; i++) { if (i > 0) c.Ogeler.Add(new OCizgi(Katmanlar.Tablo, xx, yy, xx, yy - sh * (satirlar.Count + 1))); Yaz(Katmanlar.TabloBaslik, xx + gen[i] / 2, yy - sh / 2, kolon[i], 1, yh); xx += gen[i]; }
            yy -= sh;
            foreach (var s in satirlar)
            {
                Kutu(x, yy - sh, x + w, yy); xx = x;
                for (int i = 0; i < kolon.Length && i < s.Length; i++) { bool sayi = i > 0 && s[i].Length > 0 && (char.IsDigit(s[i][0]) || s[i][0] == '−' || s[i][0] == '-'); Yaz(Katmanlar.TabloYazi, sayi ? xx + gen[i] / 2 : xx + 5, yy - sh / 2, s[i], sayi ? 1 : 0, yh); xx += gen[i]; }
                yy -= sh;
            }
            return yy;
        }

        // ------------------------------------------------------------------ pafta
        public static PrefabrikPafta Uret(PrefabrikHesap h)
        {
            var p = new PrefabrikPafta(); _tabanKot = h.Y.TabanKot;
            MetrajHazirla(h, p);
            var ankraj = AnkrajPlani(h); var montaj = MontajPlani(h); var duvar = DuvarGorunusleri(h); var makas = Makaslar(h);
            var catiUst = CatiPlani(h, true); var catiAlt = CatiPlani(h, false); var pers = Perspektif(h);
            var det = Detaylar(h); var tab = Tablolar(h, p);
            p.Gorunusler["ankraj"] = ankraj; p.Gorunusler["montaj"] = montaj; p.Gorunusler["duvar"] = duvar; p.Gorunusler["makas"] = makas;
            p.Gorunusler["cati"] = catiUst; p.Gorunusler["catialt"] = catiAlt; p.Gorunusler["perspektif"] = pers;
            p.Gorunusler["detay"] = det; p.Gorunusler["tablo"] = tab;

            const double kenar = 50, antetH = 300;
            var g = h.G; var y0 = h.Y; var tem = h.Tem;
            string Tem(string anahtar) => tem != null && tem.Antet.TryGetValue(anahtar, out var v) && !string.IsNullOrWhiteSpace(v) ? v : "—";
            var sablonDegis = new Dictionary<string, string>
            {
                ["SB_EMN"] = CelikAntet.ProjeAlani(g.ProjeAdi, g.YapiSahibi, g.Blok, "HAFİF ÇELİK YAPI"),
                ["SB_PROJE"] = CelikAntet.ProjeVar(g.ProjeAdi, g.YapiSahibi),
                ["CELIK PLANLAR"] = "HAFİF ÇELİK YAPI PAFTASI",
                ["1:50"] = "1:50",
                ["S235"] = y0.Sac.Ad.Split('+')[0],
                // deprem / zemin / yönetmelik satırları: yapının sistemine ve temel paftasının antetine göre
                ["TS500-2000, TS 498, TBDY 2018, EN1991-1-4 (2005), TSC 2016 (LRFD)"] = "Hafif Çelik Yön. (taslak), AISI S100-16 (YDKT), TS 498, TBDY 2018, TS EN 1991-1-4",
                ["37.4082 , 31.8513"] = tem?.Enlem != null ? string.Format(Inv, "{0:0.0000}° / {1:0.0000}°", tem.Enlem, tem.Boylam) : "—",
                ["0.308 / 0.073"] = tem?.Ss != null ? string.Format(Inv, "{0:0.000} / {1:0.000}", tem.Ss, tem.S1) : "—",
                ["0.4785088 / 0.1752"] = string.Format(Inv, "{0:0.000} / {1:0.000}", h.Sds, h.Sd1),
                ["BKS = 3"] = Tem("BKS"),
                ["I=1"] = "I = " + g.Ie.ToString("0.##", Inv),
                ["DTS = 3"] = Tem("DTS"),
                ["BYS = 8"] = Tem("BYS"),
                ["A13 (R=6, D=2.5)"] = $"Hafif çelik çaprazlı panel (R={g.R:0.#}, D={g.D:0.#})",
                ["ZD"] = tem?.ZeminSinifi ?? "—",
                ["2000.000"] = Tem("Zemin yatak katsayısı (t/m³)"),
                ["21.43"] = Tem("Zemin taşıma gücü (t/m²)"),
                // malzeme, tork ve proje notları: hafif çelik (vidalı, kaynaksız) sisteme göre
                ["CELIK PLAKALAR"] = "GALVANİZLİ SAC",
                ["CELIK PROFILLER"] = "C / U PROFİLLER",
                ["BULONLAR (YUKSEK DAYANIMLI)"] = "ANKRAJ SAPLAMALARI",
                ["DIN 7990 - 8.8 KALİTE"] = $"{g.AnkrajSinifi} KALİTE, {(g.Kimyasal ? "KİMYASAL" : "MEKANİK")} DÜBEL",
                ["SOMUNLAR"] = "VİDALAR",
                ["DIN 555, 934"] = "MATKAP UÇLU, " + g.Vida,
                ["RONDELALAR"] = "BAĞLANTI KÖŞEBENTLERİ",
                ["DIN 7989 (DAİMA ÇİFT RONDELA KULLANILACAKTIR.)"] = "GALVANİZLİ SAC, t ≥ 1,5 mm",
                [" KAYNAK ELEKTRODLARI"] = "GALVANİZ KAPLAMA",
                ["TS 563"] = "EN AZ Z275 (275 g/m²)",
                ["8.8 YÜKSEK DAYANIMLI ÖNGERMELİ BULONLARDA AKSİ BELİRTİLMEDİKÇE "] = "KİMYASAL ANKRAJ SOMUNLARI EN ÇOK AŞAĞIDAKİ TORK İLE",
                [" KULLANILACAK TORK DEGERLERİ: "] = "SIKILACAKTIR (ÜRETİCİ DEĞERİ ESASTIR):",
                ["49 Nm"] = "20 Nm", ["85 Nm"] = "40 Nm", ["205 Nm"] = "80 Nm", ["400 Nm"] = "150 Nm", ["532 Nm"] = "—", ["691 Nm"] = "200 Nm", ["1010 Nm"] = "270 Nm", ["1370 Nm"] = "300 Nm", ["2600 Nm"] = "—",
                ["DİĞER TÜM BULONLARDA YUKARIDA BELİRTİLEN TORK DEĞERLERİNİN %%%50 Sİ UYGULANACAKTIR."] = "HARÇ KÜRLENMEDEN SOMUN SIKILMAYACAK, ANKRAJ YÜKLENMEYECEKTİR.",
                ["BÜTÜN KÜT KAYNAKLAR TAM PENETERASYONLU OLACAKTIR."] = "BİRLEŞİMLER MATKAP UÇLU VİDA İLEDİR; ŞANTİYEDE KAYNAK YAPILMAYACAKTIR.",
                ["VERİLMEYEN KAYNAKLARDA, KAYNAK KALINLIGI 0.7tmin OLACAK VE"] = "VİDA ADET VE ARALIKLARI BAĞLANTI ÇİZELGESİNE GÖRE UYGULANACAK,",
                ["BİRBİRİNE TEMAS EDEN TÜM YÜZEYLER KAYNAKLANACAKTIR."] = "VİDA UCU SACI EN AZ 3 DİŞ GEÇECEKTİR.",
                ["TÜM KAYNAKLAR TS EN 1090-2 STANDARDINA UYGUN OLARAK YAPILACAKTIR."] = "KESİLEN / ZEDELENEN GALVANİZ YÜZEYLER ÇİNKO BOYA İLE RÖTUŞLANACAKTIR.",
            };
            var antet = CelikAntet.Model(sablonDegis);
            var ab = antet.Sinir();
            double tabloYuk = ab.Y1 - antetH;
            var gorunus = new List<Cizim> { ankraj, montaj, catiUst, catiAlt, pers, makas, duvar, det, tab };
            const double ic = 30, bosluk = 25;
            double YukC(Cizim c) { var b = c.Sinir(); return b.Y1 - b.Y0 + 2 * ic; }
            double GenC(Cizim c) { var b = c.Sinir(); return b.X1 - b.X0 + 2 * ic; }
            p.Yerlesim = "görünüş yükseklikleri: " + string.Join(", ", gorunus.Select(q => YukC(q).ToString("0")));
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
                    if (satirW + w <= s.W + 1e-6 && hh <= son.H * 1.6 + 1e-6 && son.H <= hh * 1.6 + 1e-6) { son.L.Add(c); s.Satir[^1] = (Math.Max(son.H, hh), son.L); continue; }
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
                    var (H, L) = satirlar[r]; H += artH;
                    double xx = x, artW = Math.Max(0, W - L.Sum(GenC) - bosluk * (L.Count - 1)) / L.Count;
                    for (int i = 0; i < L.Count; i++)
                    {
                        var c = L[i]; var b = c.Sinir();
                        double cw = i == L.Count - 1 ? x + W - xx : GenC(c) + artW;
                        p.Tum.Ekle(c, xx + (cw - (b.X1 - b.X0)) / 2 - b.X0, y - H + ic - b.Y0 + (H - 2 * ic - (b.Y1 - b.Y0)) / 2);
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
            p.Yerlesim += $"; pafta (SheetViewOut) {sx1 + 50 - (ax0 - 50):0} × {ay1 + 50 - (ay0 - 50):0}";
            return p;
        }

        /// <summary>Pafta iç yüksekliği: SheetViewOut 4500 − iki kenar payı − görünüş çerçeve payı (görünüş bu yükseklikten uzun olamaz).</summary>
        public const double GorunusMaxYuk = PaftaYukseklik - 4 * 50 - 2 * 30;
        /// <summary>Sütun akışı: öğeler yukarıdan aşağı dizilir, sütun maxYuk'a dolunca sağda yeni sütun açılır (pafta yüksekliği sabit kalır, pafta sağa uzar).</summary>
        private static Cizim AkisSutun(List<Cizim> liste, double maxYuk, double ara)
        {
            var tum = new Cizim(); double x = 0, y = 0, sutunW = 0;
            foreach (var c in liste)
            {
                var b = c.Sinir(); double w = b.X1 - b.X0, hh = b.Y1 - b.Y0;
                if (y < 0 && -y + hh > maxYuk) { x += sutunW + ara; y = 0; sutunW = 0; }
                tum.Ekle(c, x - b.X0, y - b.Y1);
                y -= hh + ara; sutunW = Math.Max(sutunW, w);
            }
            return tum;
        }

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

        // ------------------------------------------------------------------ ortak plan öğeleri
        private static void MimariAltlik(Cizim c, PrefabrikHesap h)
        {
            foreach (var l in h.Mim.Cizgiler) c.Cizgi(Katmanlar.Mimari, l.X1, l.Y1, l.X2, l.Y2);
        }
        private static void TemelAltlik(Cizim c, PrefabrikHesap h)
        {
            if (h.Tem == null) return;
            foreach (var l in h.Tem.Cizgiler)
                c.Cizgi(l.Tur == 0 ? KHatil : l.Tur == 2 ? Katmanlar.Aks : l.Tur == 3 ? Katmanlar.Kolon : KTemel, l.X1, l.Y1, l.X2, l.Y2);
        }
        /// <summary>Duvar çelik bandının planı: ray izi + dikmeler.</summary>
        private static void DuvarPlan(Cizim c, CelikDuvar d, bool dikmeler, Katman rayK = null)
        {
            foreach (var p in d.Paneller)
            {
                foreach (var r in p.Parcalar.Where(q => q.Tur == ParcaTuru.AltRay))
                {
                    var a = d.Nokta(p.X0 + r.X0, -d.Dikme.H / 2); var b = d.Nokta(p.X0 + r.X1, d.Dikme.H / 2);
                    c.Dikdortgen(rayK ?? KRay, a.X, a.Y, b.X, b.Y);
                }
                if (!dikmeler) continue;
                foreach (var s in p.Parcalar.Where(q => q.Tur is ParcaTuru.Dikme or ParcaTuru.KenarDikme or ParcaTuru.YastikDikme))
                    for (int i = 0; i < s.Adet; i++)
                    {
                        double xo = p.X0 + s.X0 + (s.Adet == 2 ? (i == 0 ? -1 : 1) * d.Dikme.B / 2 : 0);
                        var a = d.Nokta(xo - d.Dikme.B / 2, -d.Dikme.H / 2); var b = d.Nokta(xo + d.Dikme.B / 2, d.Dikme.H / 2);
                        c.Dikdortgen(s.Tur == ParcaTuru.Dikme ? KDikme : KLento, a.X, a.Y, b.X, b.Y);
                    }
            }
        }

        // ------------------------------------------------------------------ ankraj planı 1:50
        private static Cizim AnkrajPlani(PrefabrikHesap h)
        {
            var c = new Cizim { S = S50 }; var y = h.Y;
            TemelAltlik(c, h);
            foreach (var d in y.Duvarlar) DuvarPlan(c, d, false);
            double rk = 45, rc = 60;
            foreach (var a in y.Ankrajlar)
            {
                if (a.Cekme) { c.Dolu(Katmanlar.Ankraj, (a.X - rc, a.Y - rc), (a.X + rc, a.Y - rc), (a.X + rc, a.Y + rc), (a.X - rc, a.Y + rc)); }
                else { c.Daire(Katmanlar.Ankraj, a.X, a.Y, rk); if (!a.HatilUstunde) { c.Cizgi(Katmanlar.Ankraj, a.X - rk, a.Y - rk, a.X + rk, a.Y + rk); c.Cizgi(Katmanlar.Ankraj, a.X - rk, a.Y + rk, a.X + rk, a.Y - rk); } }
            }
            double x0 = y.Cx0, x1 = y.Cx1, y0 = y.Cy0, y1 = y.Cy1;
            foreach (var d in y.Duvarlar)
            {
                var an = y.Ankrajlar.Where(a => a.D == d).Select(a => d.Yatay ? a.X : a.Y).ToList();
                if (an.Count == 0) continue;
                var u = new List<double> { d.A0, d.A1 }; u.AddRange(an);
                if (d.Dis)
                {
                    double dis = d.Yatay ? (d.DisYon > 0 ? y1 : y0) : (d.DisYon > 0 ? x1 : x0);
                    Zincir(c, u, dis + d.DisYon * 700, d.DisYon * 350, d.Yatay, 40);
                    if (d.Yatay) c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x0, dis + d.DisYon * 700, x1, dis + d.DisYon * 700, x0, dis + d.DisYon * 1500, 0, Mm(x1 - x0), Yh);
                    else c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, dis + d.DisYon * 700, y0, dis + d.DisYon * 700, y1, dis + d.DisYon * 1500, y0, 90, Mm(y1 - y0), Yh);
                }
                else Zincir(c, u, d.Eksen, d.Dikme.H / 2 + 220, d.Yatay, 40);
                var o = d.Nokta(d.L / 2, -(d.Dikme.H / 2 + 160));
                c.Yazi(Katmanlar.KolonIsmi, o.X, o.Y, 10, d.Ad, d.Yatay ? 0 : 90, 1, true);
            }
            var sn = c.Sinir(); double lx = sn.X0 / S50, ly = sn.Y0 / S50 - 500;
            c.Daire(Katmanlar.Ankraj, lx + 60, ly, rk); Not(c, lx + 200, ly - 50, $"Ray (kayma) ankrajı M{h.AnkrajK.D:0} ({h.G.AnkrajSinifi}), hef {h.AnkrajK.Hef:0} mm, {(h.G.Kimyasal ? "kimyasal" : "mekanik dübel")} — {y.Ankrajlar.Count(a => !a.Cekme)} adet");
            ly -= 300; c.Dolu(Katmanlar.Ankraj, (lx, ly - rc), (lx + 2 * rc, ly - rc), (lx + 2 * rc, ly + rc), (lx, ly + rc)); Not(c, lx + 200, ly - 50, $"Çekme ankrajı (hold-down) M{h.AnkrajC.D:0} ({h.G.AnkrajSinifi}), hef {h.AnkrajC.Hef:0} mm — {y.Ankrajlar.Count(a => a.Cekme)} adet (çapraz gözü uç dikmelerinde)");
            if (y.Ankrajlar.Any(a => !a.HatilUstunde && !a.Cekme))
            {
                ly -= 300; c.Daire(Katmanlar.Ankraj, lx + 60, ly, rk); c.Cizgi(Katmanlar.Ankraj, lx + 15, ly - rk, lx + 105, ly + rk); c.Cizgi(Katmanlar.Ankraj, lx + 15, ly + rk, lx + 105, ly - rk);
                Not(c, lx + 200, ly - 50, $"Hatıl dışında: zemin betonuna ankraj (taşıyıcı olmayan iç duvar) — {y.Ankrajlar.Count(a => !a.HatilUstunde && !a.Cekme)} adet");
            }
            ly -= 300; Not(c, lx, ly - 50, $"Ölçüler çelik dış yüzlerine göredir (çelik dış ölçüsü {Mm(x1 - x0)} × {Mm(y1 - y0)} mm = temel hatılı dış ölçüsü). Hatıl {y.HatilGen / 10:0} cm, beton C{y.Fck:0}.");
            Baslik(c, "ANKRAJ PLANI (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ montaj (panel yerleşim) planı 1:50
        private static Cizim MontajPlani(PrefabrikHesap h)
        {
            var c = new Cizim { S = S50 }; var y = h.Y;
            MimariAltlik(c, h);
            foreach (var d in y.Duvarlar)
            {
                DuvarPlan(c, d, true);
                foreach (var p in d.Paneller)
                {
                    foreach (double xx in new[] { p.X0, p.X1 })
                    {
                        var a = d.Nokta(xx, -(d.Dikme.H / 2 + 60)); var b = d.Nokta(xx, d.Dikme.H / 2 + 60);
                        c.Cizgi(KPanel, a.X, a.Y, b.X, b.Y);
                    }
                    double yan = d.Dis ? -d.DisYon * (d.Dikme.H / 2 + 230) : d.Dikme.H / 2 + 200;
                    var o = d.Nokta((p.X0 + p.X1) / 2, yan);
                    c.Yazi(Katmanlar.KolonIsmi, o.X, o.Y, 10, p.Ad, d.Yatay ? 0 : 90, 1, true);
                    foreach (var cr in p.Capraz)
                    {
                        // çapraz gözü: dolu bant (kafes) / X (şerit)
                        var a = d.Nokta(p.X0 + cr.X0, -d.Dikme.H / 2); var b = d.Nokta(p.X0 + cr.X1, d.Dikme.H / 2); var a2 = d.Nokta(p.X0 + cr.X0, d.Dikme.H / 2); var b2 = d.Nokta(p.X0 + cr.X1, -d.Dikme.H / 2);
                        c.Cizgi(Katmanlar.Capraz, a.X, a.Y, b.X, b.Y); c.Cizgi(Katmanlar.Capraz, a2.X, a2.Y, b2.X, b2.Y);
                        var on = d.Nokta(p.X0 + (cr.X0 + cr.X1) / 2, d.Dis ? d.DisYon * (d.Dikme.H / 2 + 230) : -(d.Dikme.H / 2 + 200));
                        var gz = h.Gozler.FirstOrDefault(q => q.D == d && Math.Abs(q.X0 - (p.X0 + cr.X0)) < 2);
                        if (gz != null) c.Yazi(Katmanlar.Capraz, on.X, on.Y, 9, gz.Ad, d.Yatay ? 0 : 90, 1, true);
                    }
                }
                foreach (var b in d.Bosluklar)
                {
                    var o = d.Nokta((b.X0 + b.X1) / 2, d.Dis ? d.DisYon * (d.Dikme.H / 2 + 230) : -(d.Dikme.H / 2 + 200));
                    c.Yazi(Katmanlar.Yazi, o.X, o.Y, 9, $"{b.Ad} {Mm(b.Gen)}×{Mm(b.Ust - b.Alt)}", d.Yatay ? 0 : 90, 1, true);
                }
            }
            double x0 = y.Cx0, x1 = y.Cx1, y0 = y.Cy0, y1 = y.Cy1;
            foreach (var d in y.Duvarlar.Where(d => d.Dis))
            {
                var u = new List<double> { d.A0, d.A1 }; u.AddRange(d.Paneller.Select(p => d.A0 + p.X1));
                double dis = d.Yatay ? (d.DisYon > 0 ? y1 : y0) : (d.DisYon > 0 ? x1 : x0);
                Zincir(c, u, dis + d.DisYon * 1100, d.DisYon * 350, d.Yatay, 40);
            }
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x0, y0 - 1100, x1, y0 - 1100, x0, y0 - 1900, 0, Mm(x1 - x0), Yh);
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, x0 - 1100, y0, x0 - 1100, y1, x0 - 1900, y0, 90, Mm(y1 - y0), Yh);
            var sn = c.Sinir();
            Not(c, sn.X0 / S50, sn.Y0 / S50 - 350, $"Gri: mimari altlık. Dikme gövdesi duvar kalınlığına eşittir (çelik duvarı tam doldurur; kaplama duvar kalınlığının dışında). DD: dış duvar paneli, İD: iç duvar paneli, K: kapı, P: pencere (çelik kaba boşluk ölçüsü gen × yük), ✕ Ç: çapraz gözü.", 9);
            Baslik(c, "DUVAR PANELLERİ MONTAJ PLANI (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ duvar panel görünüşleri 1:25
        private static string KesimMetni(Panel p)
        {
            var gr = p.Parcalar.Where(q => q.K != null).GroupBy(q => (q.Kod, Boy: Math.Round(q.Boy)))
                .OrderBy(g => g.Key.Kod).ThenByDescending(g => g.Key.Boy).Select(g => $"{g.Key.Kod} {g.Sum(q => q.Adet)}×{g.Key.Boy:0}");
            var s = string.Join("; ", gr);
            var cz = p.Parcalar.Where(q => q.K == null).ToList();
            if (cz.Count > 0) s += $"; Ç {cz.Count}×{cz[0].Boy:0} (şerit {cz[0].Gen:0}×{cz[0].Kal.ToString("0.0#", Inv)})";
            return s;
        }

        private static Cizim PanelGorunus(PrefabrikHesap h, Panel p)
        {
            var c = new Cizim { S = S25 }; var d = p.D; double bf = d.Dikme.B, H = h.Y.H, kr = d.Ray.B, L = p.L;
            var spK = h.Tumu.FirstOrDefault(e => e.Anahtar == "Capraz"); int nvK = (int)(spK?.D.GetValueOrDefault(d.Yatay ? "Xnv" : "Ynv", 0) ?? 0); if (nvK <= 0) nvK = (int)(spK?.D.GetValueOrDefault(d.Yatay ? "Ynv" : "Xnv", 6) ?? 6);
            foreach (var q in p.Parcalar)
            {
                switch (q.Tur)
                {
                    case ParcaTuru.AltRay: c.Dikdortgen(KRay, q.X0, 0, q.X1, kr); break;
                    case ParcaTuru.UstRay: c.Dikdortgen(KRay, q.X0, H - kr, q.X1, H); break;
                    case ParcaTuru.Denizlik: c.Dikdortgen(KRay, q.X0, q.Z0 + d.Ray.T / 2 - kr, q.X1, q.Z0 + d.Ray.T / 2); break;
                    case ParcaTuru.Dikme: case ParcaTuru.KenarDikme: case ParcaTuru.YastikDikme: case ParcaTuru.Kriple:
                        for (int i = 0; i < q.Adet; i++)
                        {
                            double xo = q.X0 + (q.Adet == 2 ? (i == 0 ? -1 : 1) * bf / 2 : 0);
                            c.Dikdortgen(q.Tur == ParcaTuru.Dikme || q.Tur == ParcaTuru.Kriple ? KDikme : KLento, xo - bf / 2, q.Z0, xo + bf / 2, q.Z1);
                        }
                        break;
                    case ParcaTuru.Lento: { double hl = q.Yatik ? bf : q.K.H; c.Dikdortgen(KLento, q.X0, q.Z0 - hl / 2, q.X1, q.Z0 + hl / 2); } break;
                    case ParcaTuru.LentoOrgu:
                        {
                            // kafes lento örgüsü duvar çaprazı düzeninde: dikme düğümde, çapraz ucu dikmeden 40 mm uzakta; uçlar başlık eksenine bindirilir, vidalı
                            double zl = Math.Min(q.Z0, q.Z1) - bf / 2, zh = Math.Max(q.Z0, q.Z1) + bf / 2, xl = q.Z0 <= q.Z1 ? q.X0 : q.X1, xh = q.Z0 <= q.Z1 ? q.X1 : q.X0;
                            var (pA, pB) = OrguAyrik(xl, xh, Math.Abs(xh - xl) < 1, zl, _ => zh, _ => 0, bf);
                            OrguKesik(c, KDikme, pA.X, pA.Z, pB.X, pB.Z, bf, 0, 0);
                            double dx = pB.X - pA.X, dz = pB.Z - pA.Z, l = Math.Sqrt(dx * dx + dz * dz);
                            if (l > 1) { double ux = dx / l, uz = dz / l; OrguVidalari(c, pA.X, pA.Z, ux, uz, bf, 0, bf / 2, 4); OrguVidalari(c, pB.X, pB.Z, -ux, -uz, bf, 0, bf / 2, 4); }
                        }
                        break;
                    case ParcaTuru.Kusak: c.Kesikli(Katmanlar.Gizli, q.X0, q.Z0, q.X1, q.Z1, 60, 30); break;
                    case ParcaTuru.Capraz: if (q.K != null) { KafesCubuk(c, q.X0, q.Z0, q.X1, q.Z1, bf); KafesVida(c, q, bf, h.CaprazVida(p, q)); } else Cubuk(c, Katmanlar.Capraz, q.X0, q.Z0, q.X1, q.Z1, q.Gen); break;
                }
            }
            // birleşimler (makastaki gibi): dikme ucu ray / denizlik içine bindirilir → bindirmede 2 vida; lento ve kafes lento başlığı uçta dikmeye
            // L 40×40 bağlantı köşebendiyle (köşebent dikmeye ve lentoya 2'şer vida); kısa dikme lento üstüne oturur → köşebentle
            {
                const double rv = 3.5;
                var bant = new List<(double X0, double X1, double Z0, double Z1)>();
                foreach (var q in p.Parcalar)
                    switch (q.Tur)
                    {
                        case ParcaTuru.AltRay: bant.Add((q.X0, q.X1, 0, kr)); break;
                        case ParcaTuru.UstRay: bant.Add((q.X0, q.X1, H - kr, H)); break;
                        case ParcaTuru.Denizlik: bant.Add((q.X0, q.X1, q.Z0 + d.Ray.T / 2 - kr, q.Z0 + d.Ray.T / 2)); break;
                        case ParcaTuru.Lento: { double hl = q.Yatik ? bf : q.K.H; bant.Add((Math.Min(q.X0, q.X1), Math.Max(q.X0, q.X1), q.Z0 - hl / 2, q.Z0 + hl / 2)); } break;
                    }
                void Kosebent(double x, double z, bool dikUstte)
                {
                    // dikme – yatay eleman köşebendi (görünüşte 40 mm kol): dikme yüzünde, birleşim çizgisinin iki yanında 40 mm
                    c.Dikdortgen(Katmanlar.Levha, x - bf * 0.35, z - 40, x + bf * 0.35, z + 40);
                    c.Daire(Katmanlar.Ankraj, x, z + 20, rv); c.Daire(Katmanlar.Ankraj, x, z - 20, rv);
                }
                foreach (var q in p.Parcalar.Where(q => q.Tur is ParcaTuru.Dikme or ParcaTuru.KenarDikme or ParcaTuru.YastikDikme or ParcaTuru.Kriple))
                    for (int i = 0; i < q.Adet; i++)
                    {
                        double xo = q.X0 + (q.Adet == 2 ? (i == 0 ? -1 : 1) * bf / 2 : 0);
                        foreach (var (ze, yukari) in new[] { (Math.Min(q.Z0, q.Z1), false), (Math.Max(q.Z0, q.Z1), true) })
                        {
                            var bn = bant.Where(b => xo > b.X0 - 1 && xo < b.X1 + 1 && ze >= b.Z0 - 2 && ze <= b.Z1 + 2).OrderBy(b => Math.Abs((b.Z0 + b.Z1) / 2 - ze)).FirstOrDefault();
                            if (bn.X1 <= bn.X0) continue;
                            double o0 = Math.Max(bn.Z0, Math.Min(q.Z0, q.Z1)), o1 = Math.Min(bn.Z1, Math.Max(q.Z0, q.Z1));
                            if (o1 - o0 >= 18) { double zm = (o0 + o1) / 2; c.Daire(Katmanlar.Ankraj, xo - bf * 0.25, zm, rv); c.Daire(Katmanlar.Ankraj, xo + bf * 0.25, zm, rv); }   // ray / denizlik içinde
                            else Kosebent(xo, ze, !yukari);                                                                                                                                // lentoya oturan uç
                        }
                    }
                // lento uçları: yanındaki dikmeye köşebentle
                foreach (var q in p.Parcalar.Where(q => q.Tur == ParcaTuru.Lento))
                {
                    double hl = q.Yatik ? bf : q.K.H;
                    foreach (double xe in new[] { Math.Min(q.X0, q.X1), Math.Max(q.X0, q.X1) })
                    {
                        double yon = xe == Math.Min(q.X0, q.X1) ? 1 : -1;
                        c.Dikdortgen(Katmanlar.Levha, xe - 40, q.Z0 - hl * 0.35, xe + 40, q.Z0 + hl * 0.35);
                        c.Daire(Katmanlar.Ankraj, xe - 20, q.Z0, rv); c.Daire(Katmanlar.Ankraj, xe + 20, q.Z0, rv);
                    }
                }
            }
            foreach (var b in p.Bosluklar)
            {
                c.Yazi(Katmanlar.Yazi, (b.X0 + b.X1) / 2, (b.Alt + b.Ust) / 2 + 45, 11, b.Ad, 0, 1, true);
                c.Yazi(Katmanlar.Yazi, (b.X0 + b.X1) / 2, (b.Alt + b.Ust) / 2 - 60, 9, $"{Mm(b.Gen)}×{Mm(b.Ust - b.Alt)}", 0, 1, true);
                c.Yazi(Katmanlar.Yazi, (b.X0 + b.X1) / 2, b.Ust + 30, 8, b.KafesLento ? "kafes lento" : $"{b.LentoAdet}×{(b.LentoK ?? d.Dikme).Ad}", 0, 1);
            }
            foreach (var mx in p.MakasX) c.Dolu(KMakas, (mx, H + 20), (mx - 45, H + 110), (mx + 45, H + 110));
            foreach (var (ax, cek) in p.Ankraj)
            {
                if (cek) c.Dolu(Katmanlar.Ankraj, (ax - 25, -150), (ax + 25, -150), (ax + 25, 250), (ax - 25, 250));
                else { c.Cizgi(Katmanlar.Ankraj, ax, -110, ax, kr + 30); c.Daire(Katmanlar.Ankraj, ax, -110, 16); }
            }
            var u = new List<double> { 0, L };
            foreach (var b in p.Bosluklar) { u.Add(b.X0); u.Add(b.X1); }
            foreach (var cr in p.Capraz) { u.Add(cr.X0); u.Add(cr.X1); }
            Zincir(c, u, -190, -130, true, 20);
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, 0, -190, L, -190, 0, -480, 0, Mm(L), Yh);
            var ds = p.Parcalar.Where(q => q.Tur == ParcaTuru.Dikme).Select(q => q.X0).Concat(new[] { 0, L }).ToList();
            Zincir(c, ds, H + 130, 130, true, 60);
            var zs = new List<double> { 0, H }; foreach (var b in p.Bosluklar) { if (b.Alt > 1) zs.Add(b.Alt); zs.Add(b.Ust); }
            Zincir(c, zs, L + 60, 150, false, 20);
            // kotlar (±0,00 = temel hatılı üstü): duvar altı / üstü, boşluk alt ve üst kotları
            foreach (var zk in zs.Distinct().OrderBy(q => q)) KotIsareti(c, -130, zk, zk / 1000, false);
            var sn = c.Sinir();
            c.Ogeler.Add(new OYazi(Katmanlar.Baslik, (sn.X0 + sn.X1) / 2, sn.Y0 - 32, 15, $"{p.Ad}  ({d.Dikme.Gorunen}, L = {Mm(L)}, {p.Kg:0} kg)", 0, 1));
            string km = KesimMetni(p); double yy = sn.Y0 - 52; int enCok = Math.Max(30, (int)((sn.X1 - sn.X0) / (8 * 0.6)));
            foreach (var satir in Sar(km, enCok)) { c.Ogeler.Add(new OYazi(Katmanlar.Yazi, sn.X0, yy, 8, satir, 0, 0)); yy -= 12.5; }
            return c;
        }

        /// <summary>Kafes çubuğu vidaları: çapraz ucu iç uç dikmesine bindirildiği bölgede (dikme genişliği içinde) iki sıra; yatay elemanın her ucunda dört vida.</summary>
        private static void KafesVida(Cizim c, Parca q, double bf, int nv)
        {
            const double r = 3.5;
            if (Math.Abs(q.Z1 - q.Z0) < 1)
            {
                foreach (double xe in new[] { Math.Min(q.X0, q.X1), Math.Max(q.X0, q.X1) })
                {
                    double yon = xe == Math.Min(q.X0, q.X1) ? 1 : -1;
                    foreach (double fz in new[] { -0.22, 0.22 }) c.Daire(Katmanlar.Ankraj, xe + yon * 0.5 * bf, q.Z0 + fz * bf, r);   // düğüm yatayı: 2 vida (kuvvet taşımaz, yapısal bağlantı)
                }
                return;
            }
            double s = (q.Z1 - q.Z0) / (q.X1 - q.X0), hh = bf / 2 * Math.Sqrt(1 + s * s); int sira = Math.Max(1, (int)Math.Ceiling(nv / 2.0));
            foreach (var (xe, ze) in new[] { (q.X0, q.Z0), (q.X1, q.Z1) })
            {
                double yon = xe == Math.Min(q.X0, q.X1) ? 1 : -1;
                for (int k = 0; k < 2; k++)
                {
                    double x = xe + yon * (0.3 + 0.4 * k) * bf, zc = ze + s * (x - xe);
                    for (int i = 0; i < sira; i++) c.Daire(Katmanlar.Ankraj, x, zc + (sira == 1 ? 0 : -0.55 + 1.1 * i / (sira - 1)) * hh * 0.75, r);
                }
            }
        }

        /// <summary>Kafes çapraz gözü elemanı: uçları uç dikmelerinin iç yüzünde düşey kesilmiş (komşu çubuklar düğümde birleşir); yatay eleman tam boy.</summary>
        private static void KafesCubuk(Cizim c, double x0, double z0, double x1, double z1, double gen)
        {
            if (Math.Abs(z1 - z0) < 1) { c.Dikdortgen(Katmanlar.Capraz, Math.Min(x0, x1), z0 - gen / 2, Math.Max(x0, x1), z0 + gen / 2); return; }
            double s = (z1 - z0) / (x1 - x0), hh = gen / 2 * Math.Sqrt(1 + s * s);
            c.Coklu(Katmanlar.Capraz, true, (x0, z0 - hh), (x1, z1 - hh), (x1, z1 + hh), (x0, z0 + hh));
        }

        /// <summary>Örgü çubuğu: uçları başlık doğrultusuna paralel kesilmiş (s1, s2: kesim doğrularının eğimi dz/dx) paralelkenar.</summary>
        internal static void OrguKesik(Cizim c, Katman k, double x1, double z1, double x2, double z2, double gen, double s1, double s2)
        {
            double dx = x2 - x1, dz = z2 - z1, l = Math.Sqrt(dx * dx + dz * dz); if (l < 1e-6) return;
            double ux = dx / l, uz = dz / l, nx = -uz * gen / 2, nz = ux * gen / 2;
            (double, double) Kes(double px, double pz, double s, int sg)
            {
                double ox = px + sg * nx, oz = pz + sg * nz, den = uz - s * ux;
                double t = Math.Abs(den) < 1e-9 ? 0 : (pz + s * (ox - px) - oz) / den;
                return (ox + ux * t, oz + uz * t);
            }
            c.Coklu(k, true, Kes(x1, z1, s1, 1), Kes(x2, z2, s2, 1), Kes(x2, z2, s2, -1), Kes(x1, z1, s1, -1));
        }
        /// <summary>
        /// Örgü ucunun başlıkla bindiği bölgede vidalar (yalnız çubuk ile başlığın üst üste geldiği alanda): uç (xe, ze) başlık ekseninde,
        /// (ux, uz) çubuğun içine doğru birim yön, s başlık eğimi, derin eksenden başlık yüzüne dik uzaklık. Vidalar başlığa paralel 2 sıra,
        /// her sıra çubuğun iki kenarı arasında kenarlardan ≥ 9 mm, başlık ekseni ve yüzünden ≥ 9 mm içeride.
        /// </summary>
        /// <summary>Bir düğümdeki düğüm levhaları birleştirilerek tek levha çizilir: noktalar, levha–başlık vida adayları ve düğümdeki örgü izleri.</summary>
        internal sealed class LevhaTop
        {
            public readonly List<(double X, double Y)> Nokta = new(), Vida = new();
            public readonly List<(double X, double Z, double Ux, double Uz, double Gen)> Iz = new();
            /// <summary>Makas dış sınırı (yarı düzlemler, (q − P)·N ≥ 0 kalır): levha makas kesitinin dışına taşmaz.</summary>
            public readonly List<(double Px, double Pz, double Nx, double Nz)> Sinir = new();
            public void Ciz(Cizim c)
            {
                if (Nokta.Count < 3) return;
                var poly = Zarf(Nokta).Select(p => (U: p.X, V: p.Y)).ToList();
                foreach (var s in Sinir) poly = Kirp(poly, s.Px, s.Pz, s.Nx, s.Nz);
                if (poly.Count < 3) return;
                c.Coklu(Katmanlar.Levha, true, poly.Select(p => (p.U, p.V)).ToArray());
                foreach (var v in Vida)
                {
                    bool ortu = Iz.Any(z => { double dx = v.X - z.X, dz = v.Y - z.Z; return Math.Abs(-z.Uz * dx + z.Ux * dz) < z.Gen / 2 + 6 && z.Ux * dx + z.Uz * dz > -10; });
                    if (!ortu) c.Daire(Katmanlar.Ankraj, v.X, v.Y, 3.5);
                }
            }
        }
        /// <summary>
        /// 6'dan fazla vida gereken örgü ucunda düğüm levhası (iki yüzde t = 1,5 mm): levha başlığın tüm yüksekliğini ve çubuğun başlık dışındaki ucunu örter;
        /// fazla vidalar (ek) çubuk boyunca aynı iki sırada, başlık yüzünün ötesinde levhaya; levha başlığa çubuğun iki yanında 2'şer vidayla bağlanır.
        /// Aynı düğümde birden çok levha varsa (lt) tek levhada birleştirilir.
        /// </summary>
        internal static void DugumLevhasi(Cizim c, double xe, double ze, double ux, double uz, double gen, double s, double derin, int ek, LevhaTop lt = null)
        {
            const double r = 3.5, pay = 9, adim = 16;
            double cl = Math.Sqrt(1 + s * s), cx = 1 / cl, cz = s / cl;
            double mx = -cz, mz = cx; if (ux * mx + uz * mz < 0) { mx = -mx; mz = -mz; }
            double nx = -uz, nz = ux, um = Math.Max(0.2, ux * mx + uz * mz), cn = cx * nx + cz * nz, mn = mx * nx + mz * nz;
            int sira = Math.Max(1, (int)Math.Ceiling(ek / 2.0)); double tE = 0;
            int kalan = ek;
            foreach (double f in new[] { -0.25, 0.25 })
            {
                double o = f * gen, t0 = (derin + pay + r - mn * o) / um;
                for (int i = 0; i < sira; i++)
                    if (kalan-- > 0) { double t = t0 + adim * i; c.Daire(Katmanlar.Ankraj, xe + ux * t + nx * o, ze + uz * t + nz * o, r); tE = Math.Max(tE, t); }
            }
            tE += pay + r;
            // levha: başlık derinliği içinde kalır (örgü ucundaki başlık gövdesi iç yüzü … başlığın iç yüzü), çubuk izinin iki yanında 40 mm taşar; çubuk ucunu tE.ye kadar örter
            double uc = ux * cx + uz * cz, w = gen / 2 / Math.Max(0.3, Math.Abs(cn)) + 40;
            var pts = new List<(double X, double Y)>();
            foreach (double d in new[] { 0.0, derin }) foreach (double sg in new[] { -1.0, 1.0 }) pts.Add((xe + mx * d + cx * (d / um * uc + sg * w), ze + mz * d + cz * (d / um * uc + sg * w)));
            foreach (double sg in new[] { -1.0, 1.0 }) pts.Add((xe + ux * tE + nx * sg * (gen / 2 + 8), ze + uz * tE + nz * sg * (gen / 2 + 8)));
            // levha – başlık vidaları: çubuğun iki yanında, başlığa dik tek sırada
            var vida = new List<(double X, double Y)>();
            foreach (double sg in new[] { -1.0, 1.0 }) foreach (double dd in new[] { 0.3, 0.7 })
                vida.Add((xe + mx * dd * derin + cx * (dd * derin / um * uc + sg * (w - 14)), ze + mz * dd * derin + cz * (dd * derin / um * uc + sg * (w - 14))));
            if (lt != null) { lt.Nokta.AddRange(pts); lt.Vida.AddRange(vida); return; }
            c.Coklu(Katmanlar.Levha, true, Zarf(pts).ToArray());
            foreach (var v in vida) c.Daire(Katmanlar.Ankraj, v.X, v.Y, r);
        }
        /// <summary>Dışbükey zarf (monotone chain).</summary>
        private static List<(double X, double Y)> Zarf(List<(double X, double Y)> p)
        {
            var s = p.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList(); if (s.Count < 3) return s;
            double Cr((double X, double Y) o, (double X, double Y) a, (double X, double Y) b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            var h = new List<(double X, double Y)>();
            foreach (var q in s) { while (h.Count >= 2 && Cr(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
            int alt = h.Count + 1;
            for (int i = s.Count - 2; i >= 0; i--) { var q = s[i]; while (h.Count >= alt && Cr(h[^2], h[^1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
            h.RemoveAt(h.Count - 1); return h;
        }
        internal static void OrguVidalari(Cizim c, double xe, double ze, double ux, double uz, double gen, double s, double derin, int n, LevhaTop lt = null)
        {
            if (n > 6) { DugumLevhasi(c, xe, ze, ux, uz, gen, s, derin, n - 6, lt); n = 6; }   // doğrudan en çok 6 vida; fazlası düğüm levhasına
            const double r = 3.5, pay = 9;
            double cl = Math.Sqrt(1 + s * s), cx = 1 / cl, cz = s / cl;          // başlık doğrultusu
            double mx = -cz, mz = cx; if (ux * mx + uz * mz < 0) { mx = -mx; mz = -mz; }   // başlığa dik, çubuğun içine
            double nx = -uz, nz = ux, um = Math.Max(0.2, ux * mx + uz * mz), mn = mx * nx + mz * nz;
            // vidalar çubuk ekseni boyunca iki düzgün sırada (çubuk genişliğinin ±1/4'ünde), bindirme bölgesinde (başlık ekseni ile yüzü arası) eşit adımla
            n = Math.Clamp(n, 2, 10); int k = (n + 1) / 2, kalan = n;
            foreach (double f in new[] { -0.25, 0.25 })
            {
                double o = f * gen, ta = (pay + r - mn * o) / um, tb = (derin - pay - r - mn * o) / um; if (tb < ta) ta = tb = (ta + tb) / 2;
                int kk = Math.Min(k, kalan); kalan -= kk;
                for (int j = 0; j < kk; j++)
                {
                    double t = kk == 1 ? (ta + tb) / 2 : ta + (tb - ta) * j / (kk - 1);
                    c.Daire(Katmanlar.Ankraj, xe + ux * t + nx * o, ze + uz * t + nz * o, r);
                }
            }
        }
        /// <summary>
        /// Düğümde ayrık örgü (duvar çaprazı düzeni): dikme düğüm ekseninde, çapraz ucu dikme kenarından <paramref name="aralik"/> mm uzakta;
        /// uçlar başlık eksenine kadar bindirilir. Alt uç (xa, düğüm xA) alt başlık ekseninde zA; üst uç üst başlık ekseni zU(x), eğim sU(x).
        /// Döner: alt ve üst uç noktaları.
        /// </summary>
        internal static ((double X, double Z) A, (double X, double Z) B) OrguAyrik(double xA, double xB, bool dikme, double zA, Func<double, double> zU, Func<double, double> sU, double gen, double aralik = 40)
        {
            if (dikme) return ((xA, zA), (xB, zU(xB)));
            double sg = Math.Sign(xB - xA), pa = xA, pb = xB;
            for (int it = 0; it < 4; it++)
            {
                double dx = pb - pa, dz = zU(pb) - zA, l = Math.Sqrt(dx * dx + dz * dz), uz = Math.Max(0.2, Math.Abs(dz) / l);
                double ek = gen / 2 + aralik + gen / 2 / uz;
                pa = xA + sg * ek; pb = xB - sg * ek;
            }
            if ((pb - pa) * sg < 2 * gen) return ((xA, zA), (xB, zU(xB)));   // çok kısa çaprazda ayırma sığmaz: düğümden düğüme
            return ((pa, zA), (pb, zU(pb)));
        }

        /// <summary>Uçları başlık / dikme yüzünde kesilmiş örgü çubuğu: eksen uçlarından payU kadar kısaltılır.</summary>
        private static void OrguCiz(Cizim c, Katman k, double x1, double z1, double x2, double z2, double gen, double payDik)
        {
            double dx = x2 - x1, dz = z2 - z1, l = Math.Sqrt(dx * dx + dz * dz); if (l < 1e-6) return;
            // dikme (düşey eleman) yüzüne kadar: yatay doğrultuda payDik/2
            double t = Math.Abs(dx) > 1e-6 ? Math.Min(0.3 * l, (payDik / 2) * l / Math.Abs(dx)) : 0;
            double ux = dx / l, uz = dz / l;
            Cubuk(c, k, x1 + ux * t, z1 + uz * t, x2 - ux * t, z2 - uz * t, gen);
        }

        private static Cizim DuvarGorunusleri(PrefabrikHesap h)
        {
            var liste = h.Y.Paneller.Select(p => PanelGorunus(h, p)).ToList();
            double toplam = liste.Sum(c => { var b = c.Sinir(); return b.X1 - b.X0 + 70; });
            double satirH = liste.Max(c => { var b = c.Sinir(); return b.Y1 - b.Y0; }) + 60;
            int satir = Math.Max(1, (int)Math.Round(Math.Sqrt(toplam / (1.6 * satirH))));
            var c2 = Akis(liste, toplam / satir + 300, 70);
            AltNot(c2, "Dış duvar panelleri dışarıdan, iç duvar panelleri montaj planındaki ad yazısının olduğu yüzden bakılarak çizilmiştir. AR alt ray, ÜR üst ray, D dikme, KD boşluk kenar dikmesi, YD lento altı (yastık) dikmesi, KR kısa dikme, L lento, LÖ kafes lento örgüsü, DN denizlik rayı, K yatay kuşak (kesik çizgi), Ç çapraz örgüsü / şeridi. ▼ makas mesnedi, ○ ray ankrajı, ▮ çekme ankrajı. Parça listesi: kod adet×boy (mm).");
            Baslik(c2, "DUVAR PANELİ GÖRÜNÜŞLERİ (1:25)");
            return c2;
        }

        // ------------------------------------------------------------------ makaslar 1:25
        private static string MakasTanim(Makas m) => m.Uc ? "kalkan (uç) makası — uç duvar üstünde sürekli mesnetli" : m.Cift ? "ÇİFT MAKAS (iki makas yan yana, başlık kanatlarından 300 mm'de bir çift vida) — mahya ucunda, kırım makaslarını taşır"
            : m.Kirim ? "KIRIM MAKASI (köşeden çift makasın tepesine)" : m.Tek ? "YARIM MAKAS (duvardan kırım makasına / çift makasa)" : "TAM MAKAS";

        private static Cizim MakasGorunus(PrefabrikHesap h, Makas m)
        {
            var c = new Cizim { S = S25 }; var y = h.Y; double hb = y.BasDer, ho = y.MOrgu.B;
            double kos = Math.Sqrt(1 + m.Egim * m.Egim);
            // üst başlık: kuyruklarla birlikte kırık kuşak
            var ust = new List<(double X, double Y)>();
            if (m.Kuyruk > 1) ust.Add((-m.Kuyruk, y.Topuk - m.Egim * m.Kuyruk));
            if (m.Tek) { ust.Add((0, y.Topuk)); ust.Add((m.Span, m.Yukseklik)); }
            else { ust.Add((0, y.Topuk)); ust.Add((m.Span / 2, m.Yukseklik)); ust.Add((m.Span, y.Topuk)); if (m.Kuyruk > 1) ust.Add((m.Span + m.Kuyruk, y.Topuk - m.Egim * m.Kuyruk)); }
            Kusak(c, KMakas, ust, hb);
            // alt başlık
            c.Dikdortgen(KMakas, -ho / 2, -hb / 2, m.Span + ho / 2, hb / 2);
            // örgü (duvar çaprazı düzeni): dikmeler düğüm ekseninde, çaprazların ucu dikme kenarından 40 mm uzakta; uçlar başlık eksenine kadar bindirilir,
            // bindirme bölgesinde hesaptaki adette vida (2 sıra; 10'dan fazlası için t = 1,5 mm düğüm levhası)
            double ZAx(double x) => y.Topuk + m.Egim * (m.Tek ? x : Math.Min(x, m.Span - x));   // üst başlık ekseni
            double SU(double x) => m.Tek || x <= m.Span / 2 + 1e-6 ? m.Egim : -m.Egim;
            var levhalar = new Dictionary<int, LevhaTop>();   // düğüm → birleşik düğüm levhası
            LevhaTop Lv(int i) => levhalar.TryGetValue(i, out var l) ? l : levhalar[i] = new LevhaTop();
            foreach (var cb in m.Cubuk.Where(q => q.Tur is CubukTuru.Dikme or CubukTuru.Capraz))
            {
                var a = m.Dugum[cb.I]; var b = m.Dugum[cb.J]; int ia = cb.I, ib = cb.J;
                if (a.Z > b.Z) { (a, b) = (b, a); (ia, ib) = (ib, ia); }   // a alt başlıkta, b üst başlıkta
                bool dik = Math.Abs(b.U - a.U) < 1;
                // iç içe: örgü ucu başlık kanatlarının arasına, başlık gövdesinin iç yüzüne kadar girer
                double ic = hb / 2 - y.MBaslik.T;
                var (pA, pB) = OrguAyrik(a.U, b.U, dik, -ic, x => ZAx(x) + ic * kos, SU, ho);
                double sb = SU(pB.X);
                OrguKesik(c, KOrgu, pA.X, pA.Z, pB.X, pB.Z, ho, 0, sb);
                double dx = pB.X - pA.X, dz = pB.Z - pA.Z, l = Math.Sqrt(dx * dx + dz * dz); if (l < 1) continue;
                double ux = dx / l, uz = dz / l;
                int nvU = (int)Math.Max(2, Math.Ceiling(Math.Max(4, h.OrguVida.GetValueOrDefault((m.Tip, cb.No), 4)) / 2));   // görünen yüzdeki vida (öbür yüzde aynısı)
                var lA = Lv(ia); var lB = Lv(ib); lA.Iz.Add((pA.X, pA.Z, ux, uz, ho)); lB.Iz.Add((pB.X, pB.Z, -ux, -uz, ho));
                OrguVidalari(c, pA.X, pA.Z, ux, uz, ho, 0, 2 * ic, nvU, lA);
                OrguVidalari(c, pB.X, pB.Z, -ux, -uz, ho, sb, 2 * ic, nvU, lB);
                double mx = (pA.X + pB.X) / 2, mz = (pA.Z + pB.Z) / 2;
                c.Yazi(Katmanlar.MertekIsmi, mx - uz * 50, mz + ux * 50, 9, cb.No.ToString(), 0, 1, true);
            }
            // üst üste binen düğüm levhaları tek levhada birleştirilir
            var lvl = levhalar.Values.Where(l => l.Nokta.Count > 0).ToList();
            for (bool degisti = true; degisti;)
            {
                degisti = false;
                for (int i = 0; i < lvl.Count && !degisti; i++)
                    for (int j = i + 1; j < lvl.Count && !degisti; j++)
                    {
                        var A = lvl[i]; var B = lvl[j];
                        if (A.Nokta.Max(p => p.X) < B.Nokta.Min(p => p.X) - 5 || B.Nokta.Max(p => p.X) < A.Nokta.Min(p => p.X) - 5 || A.Nokta.Max(p => p.Y) < B.Nokta.Min(p => p.Y) - 5 || B.Nokta.Max(p => p.Y) < A.Nokta.Min(p => p.Y) - 5) continue;
                        A.Nokta.AddRange(B.Nokta); A.Vida.AddRange(B.Vida); A.Iz.AddRange(B.Iz); lvl.RemoveAt(j); degisti = true;
                    }
            }
            foreach (var l in lvl)
            {
                foreach (var o in levhalar.Values) foreach (var iz in o.Iz) if (!l.Iz.Contains(iz)) l.Iz.Add(iz);   // levha vidası hiçbir örgü izine düşmesin
                // makas dış sınırı: alt başlık alt yüzü, üst başlık üst yüzü (her eğim), makas uçları
                double zUst0 = y.Topuk + hb / 2 * kos;
                l.Sinir.Add((0, -hb / 2, 0, 1));
                l.Sinir.Add((0, zUst0, m.Egim, -1));
                if (!m.Tek) l.Sinir.Add((m.Span, zUst0, -m.Egim, -1));
                l.Sinir.Add((-ho / 2, 0, 1, 0)); l.Sinir.Add((m.Span + ho / 2, 0, -1, 0));
                l.Ciz(c);
            }
            foreach (var cb in m.Cubuk.Where(q => q.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik))
            {
                var a = m.Dugum[cb.I]; var b = m.Dugum[cb.J]; double mx = (a.U + b.U) / 2, mz = (a.Z + b.Z) / 2;
                c.Yazi(Katmanlar.MertekIsmi, mx, mz + (cb.Tur == CubukTuru.UstBaslik ? hb / 2 * kos + 55 : -hb / 2 - 55), 9, cb.No.ToString(), 0, 1, true);
            }
            // mesnetler: baş ucu duvar (üst ray + dikme); son ucu simetrik makasta duvar, tek eğimlide taşıyan makas
            double hs = y.DisDikme.H;
            void Duvar(double ux0) { c.Dikdortgen(KRay, ux0, -hb / 2 - 40, ux0 + hs, -hb / 2); c.Dikdortgen(KDikme, ux0 + hs / 2 - 22, -hb / 2 - 330, ux0 + hs / 2 + 22, -hb / 2 - 40); }
            Duvar(0);
            if (!m.Tek) Duvar(m.Span - hs);
            else
            {
                // taşıyan makasın kesiti (iki iç içe makas yan yana) ve askı köşebendi
                double xs = m.Span + ho / 2;
                c.Dikdortgen(KLento, xs, -hb / 2, xs + 2 * 41, m.Yukseklik + hb / 2 * kos);
                c.Cizgi(KLento, xs + 41, -hb / 2, xs + 41, m.Yukseklik + hb / 2 * kos);
                c.Yazi(Katmanlar.Yazi, xs + 110, m.Yukseklik / 2, 9, m.Kirim ? "çift makas (MÇ) tepesi" : "taşıyan makas (KM / MÇ)", 90, 1, true);
            }
            // ölçüler
            Zincir(c, m.AltDugumler.Select(i => m.Dugum[i].U), -hb / 2 - 380, -130, true, 20);
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, 0, -hb / 2 - 380, m.Span, -hb / 2 - 380, 0, -hb / 2 - 680, 0, Mm(m.Span), Yh);
            if (m.Kuyruk > 1) c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, -m.Kuyruk, -hb / 2 - 380, 0, -hb / 2 - 380, -m.Kuyruk, -hb / 2 - 510, 0, Mm(m.Kuyruk), Yh);
            double um = m.Tek ? m.Span : m.Span / 2, xo = m.Span + (m.Tek ? 330 : m.Kuyruk + 220);
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, um, 0, um, m.Yukseklik, xo, 0, 90, Mm(m.Yukseklik), Yh);
            c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, 0, 0, 0, y.Topuk, -m.Kuyruk - 220, 0, 90, Mm(y.Topuk), Yh);
            c.Yazi(Katmanlar.Yazi, m.Span * (m.Tek ? 0.35 : 0.2), y.Topuk + m.Egim * m.Span * (m.Tek ? 0.35 : 0.2) + hb * kos + 60, 10, $"eğim %{m.Egim * 100:0.#}", Math.Atan(m.Egim) * 180 / Math.PI, 1);
            int adet = y.MakasAdet(m.Tip);
            {
                // kotlar tam noktasında: saçak ucunda ve mahyada üst başlığın üst yüzü (kot = duvar üstü + hb/2 + çizim y'si)
                double ku = Math.Max(m.Kuyruk, 0), yu = y.Topuk - m.Egim * ku + hb / 2 * kos, xt = m.Tek ? m.Span : m.Span / 2, yt = m.Yukseklik + hb / 2 * kos;
                KotIsareti(c, -ku, yu, (y.H + hb / 2 + yu) / 1000, false);
                KotIsareti(c, xt, yt, (y.H + hb / 2 + yt) / 1000);            }
            // A–A kesiti (makas düzlemine dik, gerçek ölçekte, bir dikme düğümünden) — iç içe (inline) makas: başlık C gövdesi yatay (üstte ağzı aşağı,
            // altta ağzı yukarı), dikme başlık kanatlarının arasına girer; örgü dudaklardan geçemiyorsa düğümde başlık dudakları kesilir. Vida iki yüzden.
            {
                var dik = m.Cubuk.Where(q => q.Tur == CubukTuru.Dikme).Select(q => (A: m.Dugum[q.I], B: m.Dugum[q.J])).Where(q => Math.Abs(q.A.Z - q.B.Z) > 3 * hb).ToList();
                double hedef = m.Tek ? 0.5 * m.Span : 0.7 * m.Span;
                if (dik.Count > 0)
                {
                    var sec = dik.OrderBy(q => Math.Abs(q.A.U - hedef)).First();
                    double xc = sec.A.U, zt = ZAx(xc);
                    c.Kesikli(Katmanlar.Gizli, xc - ho, -hb / 2 - 120, xc - ho, zt + hb + 120, 40, 15);
                    foreach (double zz in new[] { -hb / 2 - 120, zt + hb + 120 }) { c.Cizgi(Katmanlar.Olcu, xc - ho, zz, xc - ho + 60, zz); c.Yazi(Katmanlar.MertekIsmi, xc - ho + 85, zz, 12, "A", 0, 1, true); }
                    var bs = y.MBaslik; var og = y.MOrgu; double Hc = bs.H, tb = bs.T, to = og.T;
                    bool cen = !PrefabrikHesap.DudakGirisi(bs, og, out double acik, out double gerek);
                    var bsD = cen ? CKesit.Olustur(KesitTuru.C, bs.H, bs.B, 0, bs.T) : bs;   // düğümde dudakları kesilmiş başlık
                    double xs = (m.Tek ? m.Span + 500 : m.Span + m.Kuyruk + 650) + Hc / 2;   // kesit ekseni = makas düzlemi
                    void CYatay(CKesit k, double w0, double zc, bool asagi, Katman kat)
                    {
                        var pts = KesitSekli(k).Select(p => (w0 + (p.Y - k.H / 2), zc + (asagi ? -p.X : p.X))).ToArray();
                        c.Coklu(kat, true, pts);
                    }
                    foreach (double kay in m.Cift ? new[] { 0.0, Hc } : new[] { 0.0 })
                    {
                        double w0 = xs + kay, zU = zt + hb / 2 - tb, zA = -hb / 2 + tb, wi = Hc / 2 - tb;   // dikme: başlık gövdelerinin iç yüzleri arası, kanatların iç yüzünde
                        CYatay(bsD, w0, zt, true, KMakas);
                        CYatay(bsD, w0, 0, false, KMakas);
                        foreach (double sg in new[] { -1.0, 1.0 }) c.Dikdortgen(KOrgu, Math.Min(w0 + sg * wi, w0 + sg * (wi - to)), zA, Math.Max(w0 + sg * wi, w0 + sg * (wi - to)), zU);
                        foreach (double zz in new[] { -hb / 2 + 0.35 * hb, -hb / 2 + 0.7 * hb, zt + hb / 2 - 0.35 * hb, zt + hb / 2 - 0.7 * hb })
                            foreach (double sg in new[] { -1.0, 1.0 }) c.Cizgi(Katmanlar.Ankraj, w0 + sg * (Hc / 2 + 12), zz, w0 + sg * (wi - to - 6), zz);
                        c.Cizgi(Katmanlar.Aks, w0, -hb / 2 - 40, w0, zt + hb / 2 + 40);
                    }
                    double wR = xs + (m.Cift ? 1.5 * Hc : Hc / 2) + 40;
                    c.Etiket(xs + Hc / 4, zt + hb / 2, wR + 120, zt + 140, $"Üst başlık {bs.Gorunen}: gövde yatay, ağzı aşağı");
                    c.Etiket(xs + Hc / 2 - tb - to / 2, zt / 2, wR + 120, zt / 2 + 40, $"Dikme {og.Gorunen}: başlık kanatlarının arasında (uçta swage)");
                    c.Etiket(xs + Hc / 2 + 6, hb * 0.2, wR + 120, zt / 2 - 70, "Vida: başlık kanadından örgü kanadına, İKİ YÜZDEN (her başlıkta)");
                    if (cen) c.Etiket(xs - Hc / 2 + 4, zt - hb / 2 + 2, wR + 120, zt / 2 - 180, $"Dudak çentiği: dudaklar arası {acik:0} mm < örgü {gerek:0} mm; düğümde başlık dudakları örgü genişliği + 2×10 mm kesilir");
                    c.Etiket(xs + Hc / 4, -hb / 2, wR + 120, -140, $"Alt başlık {bs.Gorunen}: gövde yatay, ağzı yukarı");
                    if (m.Cift) c.Etiket(xs + Hc, zt * 0.8, wR + 120, zt * 0.8 + 120, "Çift makas: iki makas yan yana, başlık kanatlarından 300 mm'de bir çift vida");
                    c.Yazi(Katmanlar.MertekIsmi, xs + (m.Cift ? Hc / 2 : 0), -hb / 2 - 200, 12, "A–A (dikme düğümü)", 0, 1, true);
                }
            }
            var sn = c.Sinir();
            double mkg = y.MakasKg(m);
            c.Ogeler.Add(new OYazi(Katmanlar.Baslik, (sn.X0 + sn.X1) / 2, sn.Y0 - 38, 16, $"{m.Tip}  ({Mm(m.Span)} mm, {mkg:0} kg{(m.Cift ? $" / makas, çift {2 * mkg:0} kg" : "")}) — {MakasTanim(m)}", 0, 1));
            c.Ogeler.Add(new OYazi(Katmanlar.Yazi, (sn.X0 + sn.X1) / 2, sn.Y0 - 60, 10, $"{adet} konumda{(m.Cift ? $" ({2 * adet} makas)" : "")}; açıklık {Mm(m.Span)} mm; başlık {y.MBaslik.Gorunen}, örgü {y.MOrgu.Gorunen}", 0, 1));
            // çubuk tablosu (çerçeveli)
            if (h.MakasCozumleri.ContainsKey(m.Tip))
            {
                string[] kol = { "No", "Eleman", "Profil", "Boy (mm)", "Çekme (kN)", "Basınç (kN)", "Uç vidası (2 yüz)" }; double[] gen = { 34, 78, 108, 62, 70, 72, 62 };
                var satirlar = new List<string[]>();
                for (int e = 0; e < m.Cubuk.Count; e++)
                {
                    var cb = m.Cubuk[e]; var z = h.Zarf(m.Tip, e); bool baslik = cb.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik;
                    satirlar.Add(new[] { cb.No.ToString(), cb.Tur switch { CubukTuru.UstBaslik => "üst başlık", CubukTuru.AltBaslik => "alt başlık", CubukTuru.Dikme => "dikme", _ => "çapraz" },
                        (baslik ? y.MBaslik : y.MOrgu).Ad, Mm(PrefabrikHesap.Boy(m, cb)), N(z.Cekme, 1), N(-z.Basinc, 1), baslik ? "sürekli" : h.VidaAdedi(m.Tip, e).ToString() });
                }
                double tw = gen.Sum(), ty = sn.Y0 - 82;
                // tablo makas genişliğine sığacak kadar yan yana bloklara bölünür (en az 6 satırlık bloklar)
                int sigan = Math.Max(1, (int)Math.Floor((sn.X1 - sn.X0 + 40) / (tw + 40)));
                int blok = Math.Max(1, Math.Min(sigan, (int)Math.Ceiling(satirlar.Count / 6.0))), yari = (satirlar.Count + blok - 1) / blok;
                double tx = (sn.X0 + sn.X1) / 2 - (blok * tw + (blok - 1) * 40) / 2;
                for (int b = 0; b < blok; b++) Tablo(c, tx + b * (tw + 40), ty, null, kol, gen, satirlar.Skip(b * yari).Take(yari).ToList(), 15, 8.5);
            }
            return c;
        }

        private static Cizim Makaslar(PrefabrikHesap h)
        {
            var liste = h.Y.MakasTipleri.OrderByDescending(m => m.Span).Select(m => MakasGorunus(h, m)).ToList();
            double enGenis = liste.Max(c => { var b = c.Sinir(); return b.X1 - b.X0; });
            var c2 = Akis(liste, liste.Count > 2 ? 2 * enGenis + 200 : enGenis + 10, 110);
            AltNot(c2, "İç içe (inline) makas: başlıklar tek parça C, gövdesi yatay (üst başlık ağzı aşağı, alt başlık ağzı yukarı); dikme ve çaprazlar başlık kanatlarının arasına girer (örgü ucunda swage; örgü başlık dudaklarından geçemediği için her düğümde başlık dudakları örgü genişliği + 2×10 mm kesilir — dudak çentiği) ve başlık kanadından örgü kanadına iki yüzden vidalanır; tüm eksenler makas düzlemindedir (A–A kesitine bakınız). Görünüşteki vida adedi bir yüz içindir, öbür yüzde aynısı vardır. Tablodaki kuvvetler en elverişsiz kombinasyon zarfıdır (çift makasta makas başına). Uç vidası: çubuğun her ucundaki en az vida adedi. Üst başlık makas aralarındaki aşıklarla, alt başlık tavan çıtalarıyla düzlem dışında tutulur.");
            Baslik(c2, "MAKASLAR (1:25)");
            return c2;
        }

        /// <summary>Aşık ucunun makas eksenine göre kesilme payı: makas yan yüzü (çift makasta iki başlık), kırım makasında eğik yüz, serbest uçta 0.</summary>
        private static double AsikUcKes(PrefabrikHesap h, bool uSabit, double sabit, double uc)
        {
            var y = h.Y; double ovA = y.Sacak, Ac = y.Aciklik, Uc = y.Uzunluk, bmA = y.BasGen; bool kirmaA = h.G.Kirma && Uc >= Ac - 1;
            double du = uSabit ? Math.Min(sabit + ovA, Ac + ovA - sabit) : Math.Min(uc + ovA, Ac + ovA - uc), dv = uSabit ? Math.Min(uc + ovA, Uc + ovA - uc) : Math.Min(sabit + ovA, Uc + ovA - sabit);
            if (kirmaA && Math.Abs(du - dv) < 2 && du < Ac / 2 + ovA - 1) return bmA / 2 * Math.Sqrt(2);   // mahya ucundaki tepe noktası kırım değil
            var ms = y.Makaslar.Where(q => !q.Kirim && (uSabit ? Math.Abs(q.P0.V - q.P1.V) < 1 && Math.Abs(q.P0.V - uc) < 2 : Math.Abs(q.P0.U - q.P1.U) < 1 && Math.Abs(q.P0.U - uc) < 2)).ToList();
            return ms.Count == 0 ? 0 : ms.Any(q => q.Cift) ? bmA : bmA / 2;
        }

        /// <summary>Çokgeni (p, n) yarı düzlemiyle kırpar: (q − p)·n ≥ 0 olan kısım kalır.</summary>
        /// <summary>a–b doğru parçasının konveks çokgen içinde kalan parametre aralığı [t0, t1] (Cyrus–Beck); içeride değilse t0 ≥ t1.</summary>
        private static (double T0, double T1) KonveksIci(List<(double U, double V)> poly, (double U, double V) a, (double U, double V) b)
        {
            double cu = poly.Average(q => q.U), cv = poly.Average(q => q.V), t0 = 0, t1 = 1, du = b.U - a.U, dv = b.V - a.V;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count];
                double nu = -(q.V - p.V), nv = q.U - p.U; if ((cu - p.U) * nu + (cv - p.V) * nv < 0) { nu = -nu; nv = -nv; }   // içe dönük normal
                double pay = (a.U - p.U) * nu + (a.V - p.V) * nv - 0.5 * Math.Sqrt(nu * nu + nv * nv), payda = du * nu + dv * nv;   // 0,5 mm içeriden: sınırdaki kenar çizilir
                if (Math.Abs(payda) < 1e-12) { if (pay < 0) return (1, 0); continue; }
                double t = -pay / payda;
                if (payda > 0) t0 = Math.Max(t0, t); else t1 = Math.Min(t1, t);
                if (t0 >= t1) return (1, 0);
            }
            return (t0, t1);
        }

        private static List<(double U, double V)> Kirp(List<(double U, double V)> poly, double pu, double pv, double nu, double nv)
        {
            var r = new List<(double U, double V)>(); int n = poly.Count;
            double F((double U, double V) q) => (q.U - pu) * nu + (q.V - pv) * nv;
            for (int i = 0; i < n; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % n]; double fa = F(a), fb = F(b);
                if (fa >= 0) r.Add(a);
                if (fa * fb < 0) { double t = fa / (fa - fb); r.Add((a.U + (b.U - a.U) * t, a.V + (b.V - a.V) * t)); }
            }
            return r;
        }

        /// <summary>Kırma çatıda (u, v) kırım (köşe) ekseni üzerinde mi.</summary>
        private static bool KirimUstunde(PrefabrikHesap h, double u, double v)
        {
            var y = h.Y; if (!(h.G.Kirma && y.Uzunluk >= y.Aciklik - 1)) return false;
            return Math.Abs(Math.Min(u, y.Aciklik - u) - Math.Min(v, y.Uzunluk - v)) < 2 && Math.Min(u, y.Aciklik - u) < y.Aciklik / 2 - 1;
        }

        /// <summary>Kırım makasına gelen ucun kesim doğrusu (çatı u, v): kırım eksenine paralel, eksenden bm/2 içeride (ic: elemanın içe doğrultusu).</summary>
        private static (double U, double V, double Eu, double Ev) KirimKesim(PrefabrikHesap h, double u, double v, double icU, double icV)
        {
            var y = h.Y; double su = u < y.Aciklik / 2 ? 1 : -1, sv = v < y.Uzunluk / 2 ? 1 : -1;
            double nu = sv, nv = -su; if (nu * icU + nv * icV < 0) { nu = -nu; nv = -nv; }
            double k = y.BasGen / 2 / Math.Sqrt(2);
            return (u + nu * k, v + nv * k, su, sv);
        }

        /// <summary>Çatı planı elemanları (makaslar, aşıklar / tavan aşıkları) ve her birinin uç kesim yarı düzlemleri (çatı u, v; (q − P)·N ≥ 0 kalır).
        /// Genel kural: uç, geldiği elemanın yüzünde kesilir; öncelik çift makas > tam makas > yarım makas > kırım makası > aşık; öbür eleman uçta sürekliyse ya da daha öncelikliyse kesilir.</summary>
        internal static (List<(Katman K, double U0, double V0, double U1, double V1, double Yari, int Oncelik, double[] Kay, double Gen, int Kaynak)> Uyeler, List<List<(double Pu, double Pv, double Nu, double Nv)>> Kesler) PlanUyeleri(PrefabrikHesap h, bool ust)
        {
            var y = h.Y; double bm = y.BasGen, ba = y.AsikK.Tur == KesitTuru.Sapka ? y.AsikK.B + 2 * y.AsikK.C : y.AsikK.B;
            var uyeler = new List<(Katman K, double U0, double V0, double U1, double V1, double Yari, int Oncelik, double[] Kay, double Gen, int Kaynak)>();
            for (int mi = 0; mi < y.Makaslar.Count; mi++)
            {
                var m = y.Makaslar[mi];
                double l = Math.Sqrt(Math.Pow(m.P1.U - m.P0.U, 2) + Math.Pow(m.P1.V - m.P0.V, 2)); if (l < 1) continue;
                double eu = (m.P1.U - m.P0.U) / l, ev = (m.P1.V - m.P0.V) / l, k0 = ust ? m.Kuyruk : 0, k1 = ust && !m.Tek ? m.Kuyruk : 0;
                int pr = m.Cift ? 5 : m.Kirim ? 2 : m.Tek ? 3 : 4;
                uyeler.Add((m.Tek && !m.Kirim ? KOrgu : KMakas, m.P0.U - eu * k0, m.P0.V - ev * k0, m.P1.U + eu * k1, m.P1.V + ev * k1, m.Cift ? bm : bm / 2, pr,
                    m.Cift ? new[] { -bm / 2, bm / 2 } : new[] { 0.0 }, bm, mi));
            }
            if (ust) for (int ai = 0; ai < y.Asiklar.Count; ai++) { var a = y.Asiklar[ai]; uyeler.Add((KAsik, a.U0, a.V0, a.U1, a.V1, ba / 2, 1, new[] { 0.0 }, ba, 10000 + ai)); }
            else for (int ai = 0; ai < y.TavanAsiklar.Count; ai++) { var a = y.TavanAsiklar[ai]; uyeler.Add((KAsik, a.U0, a.V0, a.U1, a.V1, y.TavanGen / 2, 1, new[] { 0.0 }, y.TavanGen, 20000 + ai)); }
            var kesler = new List<List<(double Pu, double Pv, double Nu, double Nv)>>();
            for (int i = 0; i < uyeler.Count; i++)
            {
                var e = uyeler[i]; var kes = new List<(double Pu, double Pv, double Nu, double Nv)>(); kesler.Add(kes);
                double du = e.U1 - e.U0, dv = e.V1 - e.V0, L = Math.Sqrt(du * du + dv * dv); if (L < 20) continue;
                double eu = du / L, ev = dv / L;
                foreach (var (pu, pv, sg) in new[] { (e.U0, e.V0, 1.0), (e.U1, e.V1, -1.0) })
                    for (int j = 0; j < uyeler.Count; j++)
                    {
                        if (j == i) continue; var o = uyeler[j]; if (o.Oncelik < 2 && e.Oncelik >= 2) continue;   // makas aşıkla kesilmez
                        if (ust && e.Kaynak >= 10000 && o.Kaynak < 10000) continue;                                   // aşık makasların ÜSTÜNDE: makas yüzünde kesilmez
                        double ol = Math.Sqrt(Math.Pow(o.U1 - o.U0, 2) + Math.Pow(o.V1 - o.V0, 2)); if (ol < 1) continue;
                        double ou = (o.U1 - o.U0) / ol, ow = (o.V1 - o.V0) / ol;
                        if (Math.Abs(ou * eu + ow * ev) > 0.98) continue;                                       // aynı doğrultu
                        double tt = (pu - o.U0) * ou + (pv - o.V0) * ow, dd = -(pu - o.U0) * ow + (pv - o.V0) * ou;
                        if (Math.Abs(dd) > o.Yari + 2 || tt < -o.Yari - 2 || tt > ol + o.Yari + 2) continue;      // uç bu elemana gelmiyor
                        bool surekli = tt > o.Yari + 2 && tt < ol - o.Yari - 2;
                        // kırım hattında iki yüzün aşık uçları buluşur: gönyeli birleşim — kesim düzlemi iki eksenin açıortayı (kırım hattından geçen düşey düzlem)
                        if (ust && e.Kaynak >= 10000 && e.Kaynak < 20000 && o.Kaynak >= 10000 && o.Kaynak < 20000)
                        {
                            bool o0 = Math.Abs(o.U0 - pu) + Math.Abs(o.V0 - pv) < 5, o1 = Math.Abs(o.U1 - pu) + Math.Abs(o.V1 - pv) < 5;
                            if (o0 || o1)
                            {
                                double diU = sg * eu, diV = sg * ev, djU = o0 ? ou : -ou, djV = o0 ? ow : -ow;   // uçtan gövdelere doğru
                                double nu = diU - djU, nv = diV - djV, nl = Math.Sqrt(nu * nu + nv * nv);
                                if (nl > 1e-6) kes.Add((pu, pv, nu / nl, nv / nl));
                                continue;
                            }
                        }
                        if (!surekli && o.Oncelik <= e.Oncelik) continue;
                        double gu = -ow, gv = ou; if ((gu * eu + gv * ev) * sg < 0) { gu = -gu; gv = -gv; }
                        kes.Add((o.U0 + ou * tt + gu * o.Yari, o.V0 + ow * tt + gv * o.Yari, gu, gv));
                    }
            }
            return (uyeler, kesler);
        }

        // ------------------------------------------------------------------ çatı planları 1:50 (üst: üst başlıklar + aşıklar; alt: alt başlıklar)
        private static Cizim CatiPlani(PrefabrikHesap h, bool ust)
        {
            var c = new Cizim { S = S50 }; var y = h.Y; double ov = y.Sacak, A = y.Aciklik, U = y.Uzunluk, bm = y.BasGen, ba = y.AsikK.Tur == KesitTuru.Sapka ? y.AsikK.B + 2 * y.AsikK.C : y.AsikK.B;
            (double X, double Y) P(double u, double v) => y.CatiNokta(u, v);
            void Ciz(Katman k, double u1, double v1, double u2, double v2) { var a = P(u1, v1); var b = P(u2, v2); c.Cizgi(k, a.X, a.Y, b.X, b.Y); }
            foreach (var d in y.Duvarlar.Where(d => ust ? d.Dis : true)) DuvarPlan(c, d, false, ust || d.Dis ? Katmanlar.Mimari : Katmanlar.Gizli);
            if (ust) { Ciz(KSacak, -ov, -ov, A + ov, -ov); Ciz(KSacak, A + ov, -ov, A + ov, U + ov); Ciz(KSacak, A + ov, U + ov, -ov, U + ov); Ciz(KSacak, -ov, U + ov, -ov, -ov); }
            MarkizCiz(c, h, ust);
            var (uyeler, kesler) = PlanUyeleri(h, ust);
            var cizilecek = new List<(Katman K, List<(double U, double V)> Poly, bool Asik)>();
            for (int i = 0; i < uyeler.Count; i++)
            {
                var e = uyeler[i]; var kes = kesler[i]; double du = e.U1 - e.U0, dv = e.V1 - e.V0, L = Math.Sqrt(du * du + dv * dv); if (L < 20) continue;
                double eu = du / L, ev = dv / L;
                foreach (double kay in e.Kay)
                {
                    double nu = -ev, nv = eu, h2 = e.Gen / 2, uz = 2 * Math.Max(bm, e.Gen);   // uçlar kesim için biraz uzatılır
                    double a0u = e.U0 - eu * (kes.Count > 0 ? uz : 0), a0v = e.V0 - ev * (kes.Count > 0 ? uz : 0), a1u = e.U1 + eu * (kes.Count > 0 ? uz : 0), a1v = e.V1 + ev * (kes.Count > 0 ? uz : 0);
                    var poly = new List<(double U, double V)> { (a0u + nu * (kay + h2), a0v + nv * (kay + h2)), (a1u + nu * (kay + h2), a1v + nv * (kay + h2)), (a1u + nu * (kay - h2), a1v + nv * (kay - h2)), (a0u + nu * (kay - h2), a0v + nv * (kay - h2)) };
                    // uzatma yalnız kesilen uçta kalsın: kesilmeyen uç özgün yerinde (dik) kırpılır
                    bool kes0 = kes.Any(q => (q.Nu * eu + q.Nv * ev) > 0 && Math.Abs((e.U0 - q.Pu) * q.Nu + (e.V0 - q.Pv) * q.Nv) < Math.Max(bm, e.Gen) * 1.5);
                    bool kes1 = kes.Any(q => (q.Nu * eu + q.Nv * ev) < 0 && Math.Abs((e.U1 - q.Pu) * q.Nu + (e.V1 - q.Pv) * q.Nv) < Math.Max(bm, e.Gen) * 1.5);
                    if (!kes0) poly = Kirp(poly, e.U0, e.V0, eu, ev);
                    if (!kes1) poly = Kirp(poly, e.U1, e.V1, -eu, -ev);
                    foreach (var q in kes) poly = Kirp(poly, q.Pu, q.Pv, q.Nu, q.Nv);
                    if (poly.Count >= 3) cizilecek.Add((e.K, poly, ust && e.Kaynak >= 10000 && e.Kaynak < 20000));
                }
            }
            // üst planda aşıklar makasların ÜSTÜNDE: makas kenarlarının aşık altında kalan parçaları çizilmez (gizli)
            var asikPoly = cizilecek.Where(q => q.Asik).Select(q => q.Poly).ToList();
            foreach (var (k, poly, asik) in cizilecek)
            {
                if (asik || asikPoly.Count == 0) { c.Coklu(k, true, poly.Select(q => P(q.U, q.V)).ToArray()); continue; }
                for (int j = 0; j < poly.Count; j++)
                {
                    var a = poly[j]; var b = poly[(j + 1) % poly.Count];
                    var araliklar = new List<(double T0, double T1)> { (0, 1) };
                    foreach (var ap in asikPoly)
                    {
                        var (g0, g1) = KonveksIci(ap, a, b); if (g1 - g0 < 1e-6) continue;
                        araliklar = araliklar.SelectMany(r => new[] { (r.T0, Math.Min(r.T1, g0)), (Math.Max(r.T0, g1), r.T1) }).Where(r => r.Item2 - r.Item1 > 1e-6).ToList();
                    }
                    foreach (var (t0, t1) in araliklar)
                    {
                        var p0 = P(a.U + (b.U - a.U) * t0, a.V + (b.V - a.V) * t0); var p1 = P(a.U + (b.U - a.U) * t1, a.V + (b.V - a.V) * t1);
                        c.Cizgi(k, p0.X, p0.Y, p1.X, p1.Y);
                    }
                }
            }
            // etiketler: tam / çift makaslar kenarda (ölçü zinciri hizasında), her makas ayrıca kendi üstünde; aşıklar her çatı yüzünde bir kez
            void Uzerine(double u0, double v0, double u1, double v1, double t, string m, double gen, double h0 = 8)
            {
                var a = P(u0, v0); var b = P(u1, v1); double aci = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI; while (aci > 90) aci -= 180; while (aci <= -90) aci += 180;
                double r = aci * Math.PI / 180, nx = -Math.Sin(r) * (gen / 2 + 45), ny = Math.Cos(r) * (gen / 2 + 45);
                c.Yazi(Katmanlar.MertekIsmi, a.X + (b.X - a.X) * t + nx, a.Y + (b.Y - a.Y) * t + ny, h0, m, aci, 1, false);
            }
            foreach (var m in y.Makaslar)
            {
                bool uBoy = Math.Abs(m.P0.V - m.P1.V) < 1;
                if (!m.Tek) { var o = P(A + ov + 330, m.P0.V); c.Yazi(Katmanlar.MertekIsmi, o.X, o.Y, 10, m.Tip, y.AciklikX ? 0 : 90, 1, true); }
                else if (!m.Kirim && uBoy) { var o = P(m.P0.U < A / 2 ? -ov - 330 : A + ov + 330, m.P0.V); c.Yazi(Katmanlar.MertekIsmi, o.X, o.Y, 10, m.Tip, y.AciklikX ? 0 : 90, 1, true); }
                else if (!m.Kirim) { var o = P(m.P0.U, m.P0.V < U / 2 ? -ov - 330 : U + ov + 330); c.Yazi(Katmanlar.MertekIsmi, o.X, o.Y, 10, m.Tip, y.AciklikX ? 90 : 0, 1, true); }
                double t = !m.Tek ? 0.25 : m.Kirim ? 0.45 : 0.55;
                Uzerine(m.P0.U, m.P0.V, m.P1.U, m.P1.V, t, m.Tip + (m.Cift ? " (çift)" : ""), m.Cift ? 2 * bm : bm, 9);
                if (!m.Tek) Uzerine(m.P0.U, m.P0.V, m.P1.U, m.P1.V, 0.75, m.Tip, m.Cift ? 2 * bm : bm, 9);
            }
            {
                var liste = ust ? y.Asiklar.Select(a => (a.U0, a.V0, a.U1, a.V1)).ToList() : y.TavanAsiklar.Select(a => (a.U0, a.V0, a.U1, a.V1)).ToList();
                string kod = ust ? "A" : "TA"; double gen = ust ? ba : y.TavanGen;
                // her yüz (en yakın saçak kenarı) için ortadaki en uzun aşık
                foreach (var yuz in liste.GroupBy(a => { double um = (a.U0 + a.U1) / 2, vm = (a.V0 + a.V1) / 2; var d = new[] { um + ov, A + ov - um, vm + ov, U + ov - vm }; return Array.IndexOf(d, d.Min()); }))
                {
                    var l = yuz.OrderBy(a => Math.Abs((a.U0 + a.U1) / 2 - A / 2) + Math.Abs((a.V0 + a.V1) / 2 - U / 2)).ThenByDescending(a => Math.Abs(a.U1 - a.U0) + Math.Abs(a.V1 - a.V0)).Take(2).ToList();
                    foreach (var a in l) Uzerine(a.U0, a.V0, a.U1, a.V1, 0.5, kod, gen, 8);
                }
            }
            // ölçüler: v doğrultusunda (u boyunca uzanan makasların konumları), u doğrultusunda (uç yarım makasların konumları)
            var vv = new List<double> { 0, U }; vv.AddRange(y.Makaslar.Where(m => Math.Abs(m.P0.V - m.P1.V) < 1).Select(m => m.P0.V));
            var uu = new List<double> { 0, A }; uu.AddRange(y.Makaslar.Where(m => Math.Abs(m.P0.U - m.P1.U) < 1).Select(m => m.P0.U));
            {
                var a = P(-ov - 700, 0); var b = P(0, -ov - 700);
                if (y.AciklikX)
                {
                    Zincir(c, vv.Select(v => y.Cy0 + v), a.X, -300, false, 20); c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, a.X, y.Cy0, a.X, y.Cy1, a.X - 800, y.Cy0, 90, Mm(U), Yh);
                    Zincir(c, uu.Select(u => y.Cx0 + u), b.Y, -300, true, 20); c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, y.Cx0, b.Y, y.Cx1, b.Y, y.Cx0, b.Y - 800, 0, Mm(A), Yh);
                }
                else
                {
                    Zincir(c, vv.Select(v => y.Cx0 + v), a.Y, -300, true, 20); c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, y.Cx0, a.Y, y.Cx1, a.Y, y.Cx0, a.Y - 800, 0, Mm(U), Yh);
                    Zincir(c, uu.Select(u => y.Cy0 + u), b.X, -300, false, 20); c.OlcuNesnesi(Katmanlar.Olcu, DwgYazici.OlcuStil, b.X, y.Cy0, b.X, y.Cy1, b.X - 800, y.Cy0, 90, Mm(A), Yh);
                }
            }
            // aşık (üst plan) / tavan aşığı (alt plan) aralıkları: makaslara dik sıraların (u sabit) konumları, karşı saçak tarafında zincir ölçü
            {
                var sira = (ust ? y.Asiklar.Where(a => Math.Abs(a.U0 - a.U1) < 1).Select(a => a.U0) : y.TavanAsiklar.Where(a => Math.Abs(a.U0 - a.U1) < 1).Select(a => a.U0))
                    .Select(u => Math.Round(u)).Distinct().OrderBy(u => u).ToList();
                if (sira.Count > 0)
                {
                    var noktalar = new List<double>(sira); if (ust) { noktalar.Add(-ov); noktalar.Add(A + ov); } else { noktalar.Add(0); noktalar.Add(A); }
                    double vz = U + ov + 600;   // makas etiketlerinin (saçak + 330) dışında
                    var o = P(0, vz);
                    double ara = ust ? y.AsikPlanAralik : h.G.TavanAsikAralik * 1000;
                    string ad = ust ? $"AŞIK ARALIĞI eğimli {Mm(ara * Math.Sqrt(1 + y.Egim * y.Egim))} mm (planda {Mm(ara)} mm); ilk sıra saçak ucundan {Mm(YapiModel.AsikUcPay)} mm içeride, mahyada kalan aralık"
                                    : $"TAVAN AŞIĞI ARALIĞI {Mm(ara)} mm (makas alt başlıkları arasında, duvar yüzünden; son aralık kalan)";
                    if (y.AciklikX)
                    {
                        Zincir(c, noktalar.Select(u => y.Cx0 + u), o.Y, 250, true, 20);
                        c.Yazi(Katmanlar.MertekIsmi, y.Cx0 + A / 2, o.Y + 520, 10, ad, 0, 1, true);
                    }
                    else
                    {
                        Zincir(c, noktalar.Select(u => y.Cy0 + u), o.X, 250, false, 20);
                        c.Yazi(Katmanlar.MertekIsmi, o.X + 520, y.Cy0 + A / 2, 10, ad, 90, 1, true);
                    }
                }
            }
            var sn = c.Sinir(); double lx = sn.X0 / S50, ly = sn.Y0 / S50 - 350;
            if (ust)
            {
                Not(c, lx, ly, $"Üstten bakış, profiller gerçek genişliğinde. Makas üst başlıkları {y.MBaslik.Gorunen} (sarı: tam / çift / kırım makası, mavi: yarım makas); aşıklar {y.AsikK.Gorunen}, makasların ÜSTÜNDEN sürekli, {Mm(y.AsikPlanAralik)} mm (planda) arayla (ölçü zinciri); her makas kesişiminde 2 vida, köşebent yok.", 9);
                Not(c, lx, ly - 320, $"Eğim %{y.Egim * 100:0.#}, saçak {Mm(ov)} mm, mahya yüksekliği (alt başlık ekseninden) {Mm(y.MahyaZ)} mm. " + (h.G.Kirma ? $"Kırma uçları: mahya uçlarında çift makas (MÇ), köşelerden kırım makasları (KM), duvarlardan kırıma {y.YarimAralik:0} mm arayla yarım makaslar (YM)." : "Beşik çatı: uçlarda kalkan makası (MU)."), 9);
                Not(c, lx, ly - 640, $"Eleman kodları: " + string.Join(", ", y.MakasTipleri.Select(m => $"{m.Tip} {(m.Cift ? "çift makas" : m.Kirim ? "kırım makası" : m.Tek ? "yarım makas" : "tam makas")}")) + $" (makas görünüşlerine bakınız); A aşık {y.AsikK.Gorunen}. " + MarkizListe(h, true), 9);
            }
            else
            {
                Not(c, lx, ly, $"Alttan (tavan düzleminden) bakış: makas alt başlıkları {y.MBaslik.Gorunen}, alt başlık alt kotu duvar üst kotudur (+{y.H / 1000:0.00} m). Gri: dış duvarlar, kesik gri: iç duvarlar. Tavan aşıkları ({y.TavanK.Gorunen}) alt başlıkların arasına, alt yüzleri alt başlıkla aynı kotta, {h.G.TavanAsikAralik * 1000:0} mm arayla (ölçü zinciri){(y.TavanYatik ? "; yatık C, uçta kanatlar yanlara açılıp alt başlığa 1+1 vida" : "; uçta kıvrılmış kulak + 2 vida")}; tavan kaplaması tavan aşıklarına ve alt başlıklara vidalanır; iç duvar üst rayları alt başlıklara düşey hareket paylı kayar bağlantıyla tutturulur.", 9);
                Not(c, lx, ly - 480, $"Eleman kodları: makas tipleri üst plandaki gibi; TA tavan aşığı {y.TavanK.Gorunen}. " + MarkizListe(h, false), 9);
            }
            Baslik(c, ust ? "ÇATI ÜST PLANI — MAKAS ÜST BAŞLIKLARI VE AŞIKLAR (1:50)" : "ÇATI ALT PLANI — MAKAS ALT BAŞLIKLARI (1:50)");
            return c;
        }

        // ------------------------------------------------------------------ perspektif (izometrik, gerçek kesitli, gizli çizgiler kaldırılmış) 1:50
        // Çelik Çatı programındaki yöntem: her eleman kesit ölçüsünde kutu; kutu kenarları çizilir, önündeki yüzlerin örttüğü parçalar silinir.
        private sealed class Kutu3 { public (double X, double Y, double Z)[] K = new (double, double, double)[8]; public Katman Katman; public bool Gonye0, Gonye1; }   // Gonye: o uç kırım hattında gönyeli (kesim yüzünün yalnız üst kenarı çizilir)

        /// <summary>Kırık kuşakta p1 köşesindeki gönye (kesim) doğrultusu: iki parçanın birim normallerinin toplamı.</summary>
        private static (double, double) Gonye((double U, double Z) p0, (double U, double Z) p1, (double U, double Z) p2)
        {
            double l1 = Math.Sqrt(Math.Pow(p1.U - p0.U, 2) + Math.Pow(p1.Z - p0.Z, 2)), l2 = Math.Sqrt(Math.Pow(p2.U - p1.U, 2) + Math.Pow(p2.Z - p1.Z, 2));
            double n1x = -(p1.Z - p0.Z) / l1, n1z = (p1.U - p0.U) / l1, n2x = -(p2.Z - p1.Z) / l2, n2z = (p2.U - p1.U) / l2;
            return (n1x + n2x, n1z + n2z);
        }

        /// <summary>Düzlemde gen genişliğinde şerit (eksen x0,z0 → x1,z1); uçlar verilen kesim doğrularında (nokta + doğrultu), yoksa dik.
        /// Döner: baş (+), son (+), son (−), baş (−) köşeleri.</summary>
        private static ((double, double), (double, double), (double, double), (double, double)) Serit(double x0, double z0, double x1, double z1, double gen,
            (double X, double Z, double Ex, double Ez)? kA, (double X, double Z, double Ex, double Ez)? kB)
        {
            double dx = x1 - x0, dz = z1 - z0, L = Math.Sqrt(dx * dx + dz * dz); if (L < 1e-6) L = 1e-6;
            double ux = dx / L, uz = dz / L, nx = -uz * gen / 2, nz = ux * gen / 2;
            (double, double) Uc(double px, double pz, (double X, double Z, double Ex, double Ez)? k, double tVars)
            {
                if (k == null) return (px + ux * tVars, pz + uz * tVars);
                var c = k.Value; double cr = ux * c.Ez - uz * c.Ex; if (Math.Abs(cr) < 1e-9) return (px + ux * tVars, pz + uz * tVars);
                double t = ((c.X - px) * c.Ez - (c.Z - pz) * c.Ex) / cr; return (px + ux * t, pz + uz * t);
            }
            return (Uc(x0 + nx, z0 + nz, kA, 0), Uc(x0 + nx, z0 + nz, kB, L), Uc(x0 - nx, z0 - nz, kB, L), Uc(x0 - nx, z0 - nz, kA, 0));
        }

        private static Cizim Perspektif(PrefabrikHesap h)
        {
            var c = new Cizim { S = S50 }; var y = h.Y; double H = y.H, hb = y.BasDer;
            var kutular = new List<Kutu3>();
            // kutu: eksen a→b; r başvuru doğrultusu (e1 = r'nin eksene dik bileşeni); s1 e1 boyunca, s2 e2 boyunca kesit ölçüsü
            void Kutu(Katman k, double ax, double ay, double az, double bx, double by, double bz, double rx, double ry, double rz, double s1, double s2)
            {
                double ex = bx - ax, ey = by - ay, ez = bz - az, l = Math.Sqrt(ex * ex + ey * ey + ez * ez); if (l < 5) return;
                ex /= l; ey /= l; ez /= l;
                double d = rx * ex + ry * ey + rz * ez; double e1x = rx - d * ex, e1y = ry - d * ey, e1z = rz - d * ez, n1 = Math.Sqrt(e1x * e1x + e1y * e1y + e1z * e1z);
                if (n1 < 1e-6) { d = ex; e1x = 1 - d * ex; e1y = -d * ey; e1z = -d * ez; n1 = Math.Sqrt(e1x * e1x + e1y * e1y + e1z * e1z); }
                e1x /= n1; e1y /= n1; e1z /= n1;
                double e2x = ey * e1z - ez * e1y, e2y = ez * e1x - ex * e1z, e2z = ex * e1y - ey * e1x;
                var q = new Kutu3 { Katman = k };
                var kose = new[] { (1.0, 1.0), (-1.0, 1.0), (-1.0, -1.0), (1.0, -1.0) };
                for (int i = 0; i < 4; i++)
                {
                    double ox = e1x * s1 / 2 * kose[i].Item1 + e2x * s2 / 2 * kose[i].Item2, oy = e1y * s1 / 2 * kose[i].Item1 + e2y * s2 / 2 * kose[i].Item2, oz = e1z * s1 / 2 * kose[i].Item1 + e2z * s2 / 2 * kose[i].Item2;
                    q.K[i] = (ax + ox, ay + oy, az + oz); q.K[4 + i] = (bx + ox, by + oy, bz + oz);
                }
                kutular.Add(q);
            }
            // düzlemsel eleman: düzlem içi dörtgen (aP, bP, bM, aM) yanal kal kalınlığında; P(u, z, yanal) düzlemden 3B'ye
            void Prizma(Katman k, Func<double, double, double, (double X, double Y, double Z)> P, double kal, (double U, double Z) aP, (double U, double Z) bP, (double U, double Z) bM, (double U, double Z) aM)
            {
                double l = kal / 2; var q = new Kutu3 { Katman = k };
                q.K[0] = P(aP.U, aP.Z, l); q.K[1] = P(aP.U, aP.Z, -l); q.K[2] = P(aM.U, aM.Z, -l); q.K[3] = P(aM.U, aM.Z, l);
                q.K[4] = P(bP.U, bP.Z, l); q.K[5] = P(bP.U, bP.Z, -l); q.K[6] = P(bM.U, bM.Z, -l); q.K[7] = P(bM.U, bM.Z, l);
                kutular.Add(q);
            }
            // duvar panelleri
            foreach (var p in y.Paneller)
            {
                var d = p.D; double nwx = d.Yatay ? 0 : 1, nwy = d.Yatay ? 1 : 0, bf = d.Dikme.B, kr = d.Ray.B, hd = d.Dikme.H;
                // kafes / lento örgüsü uçları: aynı düzlemdeki dikme, ray, lento ve yatay elemanların yüzünde kesilir (perspektifte iç içe girmesin)
                var yBant = new List<(double Z0, double Z1, double X0, double X1)>(); var dBant = new List<(double X0, double X1, double Z0, double Z1)>();
                foreach (var q in p.Parcalar)
                    switch (q.Tur)
                    {
                        case ParcaTuru.AltRay: yBant.Add((0, kr, q.X0, q.X1)); break;
                        case ParcaTuru.UstRay: yBant.Add((H - kr, H, q.X0, q.X1)); break;
                        case ParcaTuru.Denizlik: yBant.Add((q.Z0 + d.Ray.T / 2 - kr, q.Z0 + d.Ray.T / 2, q.X0, q.X1)); break;
                        case ParcaTuru.Lento: { double w = (q.Yatik ? bf : q.K.H) / 2; yBant.Add((q.Z0 - w, q.Z0 + w, q.X0, q.X1)); break; }
                        case ParcaTuru.Capraz when q.K != null && Math.Abs(q.Z1 - q.Z0) < 1: yBant.Add((q.Z0 - bf / 2, q.Z0 + bf / 2, Math.Min(q.X0, q.X1), Math.Max(q.X0, q.X1))); break;
                        case ParcaTuru.Dikme: case ParcaTuru.KenarDikme: case ParcaTuru.YastikDikme: case ParcaTuru.Kriple:
                            { double w = q.Adet == 2 ? bf : bf / 2; dBant.Add((q.X0 - w, q.X0 + w, q.Z0, q.Z1)); break; }
                    }
                // uç kesimi: her boyuna kenar, ucun oturduğu elemanın (dikme / ray / lento / yatay) yüzünde biter → uç, birleşim detayındaki gibi yüze yaslı eğik kesim
                bool UcluKutu(Katman kat, Parca q, double gen = 0, double derin = 0)
                {
                    double dx = q.X1 - q.X0, dz = q.Z1 - q.Z0, L = Math.Sqrt(dx * dx + dz * dz); if (L < 30) return false;
                    if (gen <= 0) gen = bf; if (derin <= 0) derin = hd;
                    double ux = dx / L, uz = dz / L, w = gen / 2, ox = w * Math.Abs(uz), oz = w * Math.Abs(ux);
                    double KenarT(double xe, double ze, double sx, double sz, double px, double pz)   // uçtan (sx, sz) yönünde, (px, pz) kaymalı kenarın kesildiği boy
                    {
                        double t = double.NegativeInfinity; bool var_ = false;
                        if (Math.Abs(sz) > 1e-6)
                            foreach (var bnd in yBant)
                            {
                                if (xe < bnd.X0 - 1 || xe > bnd.X1 + 1 || ze < bnd.Z0 - oz - 1 || ze > bnd.Z1 + oz + 1) continue;
                                double yuz = sz > 0 ? bnd.Z1 : bnd.Z0; t = Math.Max(t, (yuz - (ze + pz)) / sz); var_ = true;
                            }
                        if (Math.Abs(sx) > 1e-6)
                            foreach (var bnd in dBant)
                            {
                                if (ze < bnd.Z0 - 1 || ze > bnd.Z1 + 1 || xe < bnd.X0 - ox - 1 || xe > bnd.X1 + ox + 1) continue;
                                double yuz = sx > 0 ? bnd.X1 : bnd.X0; t = Math.Max(t, (yuz - (xe + px)) / sx); var_ = true;
                            }
                        return var_ ? t : 0;
                    }
                    var k = new Kutu3 { Katman = kat };
                    var kose = new[] { (1.0, 1.0), (-1.0, 1.0), (-1.0, -1.0), (1.0, -1.0) };
                    for (int i = 0; i < 4; i++)
                    {
                        double n = kose[i].Item1 * derin / 2, s = kose[i].Item2, px = -uz * w * s, pz = ux * w * s;
                        double ta = KenarT(q.X0, q.Z0, ux, uz, px, pz), tb = KenarT(q.X1, q.Z1, -ux, -uz, px, pz);
                        if (ta + tb > L - 20) return false;
                        double xa = q.X0 + px + ux * ta, za = q.Z0 + pz + uz * ta, xb = q.X1 + px - ux * tb, zb = q.Z1 + pz - uz * tb;
                        var a = d.Nokta(p.X0 + xa); var b = d.Nokta(p.X0 + xb);
                        k.K[i] = (a.X + nwx * n, a.Y + nwy * n, za); k.K[4 + i] = (b.X + nwx * n, b.Y + nwy * n, zb);
                    }
                    kutular.Add(k); return true;
                }
                foreach (var q in p.Parcalar)
                {
                    if (q.Tur == ParcaTuru.Capraz && q.K != null && UcluKutu(Katmanlar.Capraz, q)) continue;
                    if (q.Tur == ParcaTuru.LentoOrgu)
                    {   // duvar görünüşündeki gibi: çapraz uçları düğümden 40 mm ayrık
                        double zl = Math.Min(q.Z0, q.Z1) - bf / 2, zh = Math.Max(q.Z0, q.Z1) + bf / 2, xl = q.Z0 <= q.Z1 ? q.X0 : q.X1, xh = q.Z0 <= q.Z1 ? q.X1 : q.X0;
                        var (pA, pB) = OrguAyrik(xl, xh, Math.Abs(xh - xl) < 1, zl, _ => zh, _ => 0, bf);
                        if (UcluKutu(KLento, new Parca { Tur = q.Tur, K = q.K, X0 = pA.X, Z0 = pA.Z, X1 = pB.X, Z1 = pB.Z })) continue;
                    }
                    var a = d.Nokta(p.X0 + q.X0); var b = d.Nokta(p.X0 + q.X1);
                    switch (q.Tur)
                    {
                        case ParcaTuru.AltRay: Kutu(KRay, a.X, a.Y, kr / 2, b.X, b.Y, kr / 2, nwx, nwy, 0, d.Ray.H, kr); break;
                        case ParcaTuru.UstRay: Kutu(KRay, a.X, a.Y, H - kr / 2, b.X, b.Y, H - kr / 2, nwx, nwy, 0, d.Ray.H, kr); break;
                        case ParcaTuru.Denizlik:
                            { double zd = q.Z0 + d.Ray.T / 2 - kr / 2; if (!UcluKutu(KRay, new Parca { X0 = q.X0, Z0 = zd, X1 = q.X1, Z1 = zd }, kr, d.Ray.H)) Kutu(KRay, a.X, a.Y, zd, b.X, b.Y, zd, nwx, nwy, 0, d.Ray.H, kr); }
                            break;
                        case ParcaTuru.Kusak: break;   // kuşaklar perspektifte gösterilmez (sadelik)
                        case ParcaTuru.Dikme: case ParcaTuru.KenarDikme: case ParcaTuru.YastikDikme: case ParcaTuru.Kriple:
                            for (int i = 0; i < q.Adet; i++)
                            {
                                double off = q.Adet == 2 ? (i == 0 ? -1 : 1) * bf / 2 : 0; var a2 = d.Nokta(p.X0 + q.X0 + off);
                                var kd = q.Tur is ParcaTuru.Dikme or ParcaTuru.Kriple ? KDikme : KLento;   // uçları ray / lento / denizlik yüzünde
                                if (!UcluKutu(kd, new Parca { X0 = q.X0 + off, Z0 = q.Z0, X1 = q.X0 + off, Z1 = q.Z1 })) Kutu(kd, a2.X, a2.Y, q.Z0, a2.X, a2.Y, q.Z1, nwx, nwy, 0, hd, bf);
                            }
                            break;
                        case ParcaTuru.Lento: if (!UcluKutu(KLento, q, q.Yatik ? bf : q.K.H)) Kutu(KLento, a.X, a.Y, q.Z0, b.X, b.Y, q.Z0, nwx, nwy, 0, hd, q.Yatik ? bf : q.K.H); break;
                        case ParcaTuru.LentoOrgu: Kutu(KLento, a.X, a.Y, q.Z0, b.X, b.Y, q.Z1, nwx, nwy, 0, hd, bf); break;
                        case ParcaTuru.Capraz: Kutu(Katmanlar.Capraz, a.X, a.Y, q.Z0, b.X, b.Y, q.Z1, nwx, nwy, 0, q.K != null ? hd : 3, q.K != null ? bf : q.Gen); break;
                    }
                }
            }
            // makaslar (başlık ve örgü; çift makas iki kat; saçak kuyrukları)
            var makasKutu = new Dictionary<int, (int, int)>();
            for (int mi = 0; mi < y.Makaslar.Count; mi++)
            {
                var m = y.Makaslar[mi]; int mk0 = kutular.Count;
                (double X, double Y) G2(double u) { double t = m.Span > 0 ? u / m.Span : 0; return y.CatiNokta(m.P0.U + (m.P1.U - m.P0.U) * t, m.P0.V + (m.P1.V - m.P0.V) * t); }
                var g0 = G2(0); var g1 = G2(m.Span); double dx = g1.X - g0.X, dy = g1.Y - g0.Y, ll = Math.Sqrt(dx * dx + dy * dy); if (ll < 1) continue;
                double rx = -dy / ll, ry = dx / ll, bm = y.BasGen, ho = y.MOrgu.B, kos = Math.Sqrt(1 + m.Egim * m.Egim), kalO = bm - 2 * y.MBaslik.T;
                // makas görünüşündeki düzen: üst başlık kuyruklarla tek parça kırık kuşak (mahyada gönyeli), alt başlık tek parça;
                // örgü uçları düğümde 40 mm ayrık, başlıkların iç yüzünde kesilir
                var ust = new List<(double U, double Z)>();
                if (m.Kuyruk > 1) ust.Add((-m.Kuyruk, y.Topuk - m.Egim * m.Kuyruk));
                if (m.Tek) { ust.Add((0, y.Topuk)); ust.Add((m.Span, m.Yukseklik)); }
                else { ust.Add((0, y.Topuk)); ust.Add((m.Span / 2, m.Yukseklik)); ust.Add((m.Span, y.Topuk)); if (m.Kuyruk > 1) ust.Add((m.Span + m.Kuyruk, y.Topuk - m.Egim * m.Kuyruk)); }
                // aynı doğrultudaki ardışık noktaları birleştir (kuyruk ile ilk eğim aynı doğrultuda)
                for (int i = ust.Count - 2; i >= 1; i--)
                {
                    var a0 = ust[i - 1]; var a1 = ust[i]; var a2 = ust[i + 1];
                    if (Math.Abs((a1.U - a0.U) * (a2.Z - a1.Z) - (a1.Z - a0.Z) * (a2.U - a1.U)) < 1e-3 * Math.Abs(a2.U - a0.U) * 100) ust.RemoveAt(i);
                }
                double ZAx(double x) => y.Topuk + m.Egim * (m.Tek ? x : Math.Min(x, m.Span - x));
                double SU(double x) => m.Tek || x <= m.Span / 2 + 1e-6 ? m.Egim : -m.Egim;
                foreach (double kay in m.Cift ? new[] { -bm / 2, bm / 2 } : new[] { 0.0 })
                {
                    (double X, double Y, double Z) P(double u, double z, double lat) { var g = G2(u); return (g.X + rx * (kay + lat), g.Y + ry * (kay + lat), H + hb / 2 + z); }
                    // üst başlık
                    for (int i = 0; i + 1 < ust.Count; i++)
                    {
                        var a = ust[i]; var b = ust[i + 1];
                        (double, double)? kA = null, kB = null;
                        if (i > 0) kA = Gonye(ust[i - 1], a, b);
                        if (i + 2 < ust.Count) kB = Gonye(a, b, ust[i + 2]);
                        var (aP, bP, bM, aM) = Serit(a.U, a.Z, b.U, b.Z, hb, kA.HasValue ? (a.U, a.Z, kA.Value.Item1, kA.Value.Item2) : null, kB.HasValue ? (b.U, b.Z, kB.Value.Item1, kB.Value.Item2) : null);
                        Prizma(KMakas, P, bm, aP, bP, bM, aM);
                    }
                    // alt başlık
                    { var (aP, bP, bM, aM) = Serit(-ho / 2, 0, m.Span + ho / 2, 0, hb, null, null); Prizma(KMakas, P, bm, aP, bP, bM, aM); }
                    // örgü
                    foreach (var cb in m.Cubuk.Where(q => q.Tur is CubukTuru.Dikme or CubukTuru.Capraz))
                    {
                        var a = m.Dugum[cb.I]; var b = m.Dugum[cb.J]; if (a.Z > b.Z) (a, b) = (b, a);
                        var (pA, pB) = OrguAyrik(a.U, b.U, Math.Abs(b.U - a.U) < 1, 0, ZAx, SU, ho);
                        double su = SU(pB.X), zb = ZAx(pB.X) - hb / 2 * kos;   // üst başlık alt yüzü
                        var (aP, bP, bM, aM) = Serit(pA.X, pA.Z, pB.X, pB.Z, ho, (pA.X, hb / 2, 1, 0), (pB.X, zb, 1, su));
                        Prizma(KOrgu, P, kalO, aP, bP, bM, aM);
                    }
                }
                makasKutu[mi] = (mk0, kutular.Count);
            }
            // aşıklar: çatı eğimine yatık (gövdesi çatı normali doğrultusunda), alt yüzü makas üst başlığının üst yüzünde (makas üstünden sürekli)
            var asikKutu = new Dictionary<int, int>();
            {
                double kosA = Math.Sqrt(1 + y.Egim * y.Egim), ah = y.AsikK.H, Ac = y.Aciklik, Uc = y.Uzunluk, ovA = y.Sacak;
                for (int ai = 0; ai < y.Asiklar.Count; ai++)
                {
                    var a = y.Asiklar[ai];
                    bool uSabit = Math.Abs(a.U0 - a.U1) < 1; double sabit = uSabit ? a.U0 : a.V0;
                    double s = sabit < (uSabit ? Ac : Uc) / 2 ? -1 : 1;                                       // dış normal saçağa doğru
                    double nu = uSabit ? s * y.Egim / kosA : 0, nv = uSabit ? 0 : s * y.Egim / kosA, nz = 1 / kosA;
                    var nxy = y.CatiNokta(nu, nv); var o = y.CatiNokta(0, 0); double nX = nxy.X - o.X, nY = nxy.Y - o.Y;
                    var p0 = y.CatiNokta(a.U0, a.V0); var p1 = y.CatiNokta(a.U1, a.V1);
                    double zUst = H + hb / 2 + y.Topuk + y.Egim * (a.D - ovA) + hb / 2 * kosA;                // üst başlık üst yüzü
                    double ox = nX * ah / 2, oy = nY * ah / 2, z = zUst + nz * ah / 2;
                    int n0 = kutular.Count; Kutu(KAsik, p0.X + ox, p0.Y + oy, z, p1.X + ox, p1.Y + oy, z, nX, nY, nz, ah, y.AsikK.B);
                    if (kutular.Count > n0) asikKutu[10000 + ai] = n0;
                }
            }
            // tavan aşıkları: alt başlıklar arasında, alt yüzü alt başlık alt yüzü (duvar üstü) kotunda
            for (int ai = 0; ai < y.TavanAsiklar.Count; ai++)
            {
                var a = y.TavanAsiklar[ai];
                var p0 = y.CatiNokta(a.U0, a.V0); var p1 = y.CatiNokta(a.U1, a.V1); double z = H + y.TavanYuk / 2;
                int n0 = kutular.Count; Kutu(KAsik, p0.X, p0.Y, z, p1.X, p1.Y, z, 0, 0, 1, y.TavanYuk, y.TavanGen);
                if (kutular.Count > n0) asikKutu[20000 + ai] = n0;
            }
            // genel birleşim kuralı (çatı planlarıyla aynı): uçlar, geldikleri elemanın yüzünden geçen düşey düzlemde kesilir
            {
                var silinecek = new HashSet<Kutu3>();
                void DikeyKes(int i0, int i1, (double Pu, double Pv, double Nu, double Nv) k, bool gonye = false)
                {
                    var pp = y.CatiNokta(k.Pu, k.Pv); var o = y.CatiNokta(0, 0); var nn = y.CatiNokta(k.Nu, k.Nv); double Nx = nn.X - o.X, Ny = nn.Y - o.Y;
                    double F((double X, double Y, double Z) p) => (p.X - pp.X) * Nx + (p.Y - pp.Y) * Ny;
                    for (int b = i0; b < i1; b++)
                    {
                        var q = kutular[b]; int dis = 0;
                        if (gonye)
                        {
                            // gönye: uç önce eksen doğrultusunda uzatılır ki dört boyuna kenarın hepsi kesim düzlemine ulaşsın (aksi hâlde kesit eğri kalır)
                            double f0 = Math.Abs(Enumerable.Range(0, 4).Average(i => F(q.K[i]))), f1 = Math.Abs(Enumerable.Range(4, 4).Average(i => F(q.K[i])));
                            int s = f0 < f1 ? 0 : 4, o2 = 4 - s;
                            for (int i = 0; i < 4; i++)
                            {
                                var A2 = q.K[s + i]; var B2 = q.K[o2 + i]; double ax = A2.X - B2.X, ay = A2.Y - B2.Y, az = A2.Z - B2.Z, al = Math.Sqrt(ax * ax + ay * ay + az * az);
                                if (al > 1e-6) q.K[s + i] = (A2.X + ax / al * 300, A2.Y + ay / al * 300, A2.Z + az / al * 300);
                            }
                        }
                        for (int i = 0; i < 4; i++)
                        {
                            var A = q.K[i]; var B = q.K[4 + i]; double fa = F(A), fb = F(B);
                            if (fa < 0 && fb < 0) { dis++; continue; }
                            if (fa >= 0 && fb >= 0) continue;
                            double t = fa / (fa - fb); var R = (A.X + (B.X - A.X) * t, A.Y + (B.Y - A.Y) * t, A.Z + (B.Z - A.Z) * t);
                            if (fa < 0) { q.K[i] = R; if (gonye) q.Gonye0 = true; } else { q.K[4 + i] = R; if (gonye) q.Gonye1 = true; }
                        }
                        if (dis > 0) silinecek.Add(q);
                    }
                }
                foreach (bool ustP in new[] { true, false })
                {
                    var (uy, ks) = PlanUyeleri(h, ustP);
                    for (int i = 0; i < uy.Count; i++)
                    {
                        int kay = uy[i].Kaynak; (int, int) aralik;
                        if (kay < 10000) { if (!ustP || !makasKutu.TryGetValue(kay, out aralik)) continue; }
                        else if (asikKutu.TryGetValue(kay, out int ak)) aralik = (ak, ak + 1); else continue;
                        foreach (var k in ks[i]) DikeyKes(aralik.Item1, aralik.Item2, k, kay >= 10000 && kay < 20000 && (Math.Abs(k.Pu - uy[i].U0) + Math.Abs(k.Pv - uy[i].V0) < 1 || Math.Abs(k.Pu - uy[i].U1) + Math.Abs(k.Pv - uy[i].V1) < 1));   // aşık–aşık gönye kesimi uç noktadan geçer
                    }
                }
                kutular.RemoveAll(silinecek.Contains);
            }
            // markiz
            foreach (var mk in y.Markizler)
                foreach (var e in mk.Elemanlar.Where(e => e.Kod != "M-TA"))
                {
                    var a = y.MarkizNokta(mk, e.S0, e.D0); var b = y.MarkizNokta(mk, e.S1, e.D1);
                    var kat = e.Kod switch { "M-AŞ" => KAsik, "M-TD" => KOrgu, "M-KN" or "M-ÖK" or "M-YK" or "M-DK" => KLento, _ => KMakas };
                    bool dik = e.Kod == "M-TD"; double gen = e.K.B * (e.Kod is "M-KN" or "M-ÖK" ? e.Adet : 1);
                    Kutu(kat, a.X, a.Y, H + e.Z0, b.X, b.Y, H + e.Z1, dik ? 1 : 0, 0, dik ? 0 : 1, e.K.H, gen);
                }

            // izdüşüm: ekran (u, v) ve derinlik T (büyük = uzak)
            const double C30 = 0.8660254;
            (double U, double V, double T) Pr((double X, double Y, double Z) p) => ((p.X - p.Y) * C30, (p.X + p.Y) * 0.5 + p.Z, p.X + p.Y - p.Z);
            var kenar = new[] { (0, 1), (1, 2), (2, 3), (3, 0), (4, 5), (5, 6), (6, 7), (7, 4), (0, 4), (1, 5), (2, 6), (3, 7) };
            var yuz = new[] { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 } };
            var cizgiler = new List<(Katman K, (double U, double V, double T) A, (double U, double V, double T) B)>();
            foreach (var q in kutular)
            {
                var pr = q.K.Select(Pr).ToArray();
                // gönyeli uçta kesim yüzünün yalnız en üst kenarı (birleşim çizgisi) çizilir; diğer kenarları iki aşığın birleştiği iç yüzdedir
                (int, int)? UstKenar(int s) { var ks = new[] { (s, s + 1), (s + 1, s + 2), (s + 2, s + 3), (s + 3, s) }; return ks.OrderByDescending(e => q.K[e.Item1].Z + q.K[e.Item2].Z).First(); }
                var ust0 = q.Gonye0 ? UstKenar(0) : null; var ust1 = q.Gonye1 ? UstKenar(4) : null;
                // gönyeli uçta iki alt boyuna kenar birleşim yakınında (50 mm) çizilmez: aşık kırım makasının üstüne oturduğundan alt kenarlar
                // makas üst yüzüyle çakışıp yalnız birleşim dibinde küçük bir "v" olarak görünüyordu
                int[] Altlar(int s) => Enumerable.Range(s, 4).OrderBy(k2 => q.K[k2].Z).Take(2).Select(k2 => k2 - s).ToArray();   // iki alt köşe
                int[] ia0 = q.Gonye0 ? Altlar(0) : Array.Empty<int>(), ia1 = q.Gonye1 ? Altlar(4) : Array.Empty<int>();
                foreach (var (i, j) in kenar)
                {
                    if (q.Gonye0 && i < 4 && j < 4 && (i, j) != ust0) continue;
                    if (q.Gonye1 && i >= 4 && j >= 4 && (i, j) != ust1) continue;
                    if (j == i + 4 && (ia0.Contains(i) || ia1.Contains(i)))
                    {
                        var A3 = q.K[i]; var B3 = q.K[j]; double lx = B3.X - A3.X, ly = B3.Y - A3.Y, lz = B3.Z - A3.Z, ll = Math.Sqrt(lx * lx + ly * ly + lz * lz);
                        double kes0 = ia0.Contains(i) ? 50 : 0, kes1 = ia1.Contains(i) ? 50 : 0;   // mm, birleşim ucundan
                        if (ll <= kes0 + kes1 + 1) continue;
                        (double, double, double) Nk(double s2) => (A3.X + lx * s2 / ll, A3.Y + ly * s2 / ll, A3.Z + lz * s2 / ll);
                        cizgiler.Add((q.Katman, Pr(Nk(kes0)), Pr(Nk(ll - kes1))));
                        continue;
                    }
                    cizgiler.Add((q.Katman, pr[i], pr[j]));
                }
            }
            // temel hatılı (çelik dış dikdörtgeni) ve zemin
            {
                var hk = new[] { (y.Cx0, y.Cy0), (y.Cx1, y.Cy0), (y.Cx1, y.Cy1), (y.Cx0, y.Cy1) };
                for (int i = 0; i < 4; i++) { var a = hk[i]; var b = hk[(i + 1) % 4]; cizgiler.Add((KHatil, Pr((a.Item1, a.Item2, 0)), Pr((b.Item1, b.Item2, 0)))); }
            }
            // yüzler (iki üçgen), ekran ızgarasında
            var yuzler = new List<((double U, double V, double T)[] P, double U0, double V0, double U1, double V1, double A, double B, double C)>();
            void YuzEkle((double U, double V, double T)[] pp)
            {
                double alan = 0;
                for (int i = 0; i < pp.Length; i++) { var a = pp[i]; var b = pp[(i + 1) % pp.Length]; alan += a.U * b.V - b.U * a.V; }
                if (Math.Abs(alan) < 1e-3) return;
                if (alan < 0) Array.Reverse(pp);
                double u1 = pp[1].U - pp[0].U, v1 = pp[1].V - pp[0].V, t1 = pp[1].T - pp[0].T, u2 = pp[2].U - pp[0].U, v2 = pp[2].V - pp[0].V, t2 = pp[2].T - pp[0].T;
                double det = u1 * v2 - u2 * v1; if (Math.Abs(det) < 1e-9) return;
                double A = (t1 * v2 - t2 * v1) / det, B = (u1 * t2 - u2 * t1) / det, C = pp[0].T - A * pp[0].U - B * pp[0].V;
                yuzler.Add((pp, pp.Min(q2 => q2.U), pp.Min(q2 => q2.V), pp.Max(q2 => q2.U), pp.Max(q2 => q2.V), A, B, C));
            }
            if (Environment.GetEnvironmentVariable("PRF_DEBUG") == "1") System.IO.File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "prf_gonye.txt"), kutular.Where(q => q.Gonye0 || q.Gonye1).Select(q => (q.Gonye0 ? "U0 " : "U1 ") + string.Join(" | ", (q.Gonye0 ? q.K.Take(4) : q.K.Skip(4)).Select(p => $"{p.X:0.0},{p.Y:0.0},{p.Z:0.0}"))));
            foreach (var q in kutular)
            {
                var pr = q.K.Select(Pr).ToArray();
                foreach (var f in yuz) { YuzEkle(new[] { pr[f[0]], pr[f[1]], pr[f[2]] }); YuzEkle(new[] { pr[f[0]], pr[f[2]], pr[f[3]] }); }
            }
            const double hucre = 400;   // mm
            var izgara = new Dictionary<(int, int), List<int>>();
            for (int fi = 0; fi < yuzler.Count; fi++)
            {
                var f = yuzler[fi];
                for (int iu = (int)Math.Floor(f.U0 / hucre); iu <= (int)Math.Floor(f.U1 / hucre); iu++)
                    for (int iv = (int)Math.Floor(f.V0 / hucre); iv <= (int)Math.Floor(f.V1 / hucre); iv++)
                    { if (!izgara.TryGetValue((iu, iv), out var l)) izgara[(iu, iv)] = l = new List<int>(); l.Add(fi); }
            }
            const double eps = 2;      // mm: aynı yüzdeki kenar örtülmüş sayılmaz
            var aday = new HashSet<int>();
            foreach (var (k, a, b) in cizgiler)
            {
                double du = b.U - a.U, dv = b.V - a.V, dt = b.T - a.T, boy = Math.Sqrt(du * du + dv * dv);
                if (boy < 1) continue;
                aday.Clear();
                double u0 = Math.Min(a.U, b.U), u1 = Math.Max(a.U, b.U), v0 = Math.Min(a.V, b.V), v1 = Math.Max(a.V, b.V);
                for (int iu = (int)Math.Floor(u0 / hucre); iu <= (int)Math.Floor(u1 / hucre); iu++)
                    for (int iv = (int)Math.Floor(v0 / hucre); iv <= (int)Math.Floor(v1 / hucre); iv++)
                        if (izgara.TryGetValue((iu, iv), out var l)) foreach (var fi in l) aday.Add(fi);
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
                        double s0 = ex * (a.V - p.V) - ey * (a.U - p.U), sd = ex * dv - ey * du;
                        if (Math.Abs(sd) < 1e-9) { if (s0 < 0) dis = true; continue; }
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
                    if (ga - son > 1e-4 && (ga - son) * boy > 3) c.Cizgi(k, a.U + du * son, a.V + dv * son, a.U + du * ga, a.V + dv * ga);
                    son = Math.Max(son, gb);
                }
                if (1 - son > 1e-4 && (1 - son) * boy > 3) c.Cizgi(k, a.U + du * son, a.V + dv * son, b.U, b.V);
            }
            Baslik(c, "PERSPEKTİF — ÇELİK TAŞIYICI SİSTEM (izometrik, gizli çizgiler kaldırılmış, 1:50)");
            return c;
        }
    }
}
