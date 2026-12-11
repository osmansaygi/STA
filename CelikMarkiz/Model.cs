using CelikCati;

namespace CelikMarkiz
{
    public enum Tur { Baslik, Orgu, Konsol, Gergi, Asik, Rijit, Capraz }

    public sealed class Dugum
    {
        public int No; public P3 P; public readonly bool[] Tut = new bool[6];
        public int Kiris = -1;            // örme kiriş düğümü: 0 alt, 1 üst
        public int Konsol = -1;           // konsol düğümü: konsol sıra no
        public double S;                  // konsol düğümünde kiriş ön yüzünden uzaklık (m)
        public string Rol = "";           // örme kirişte FB, FT, BB, BT; aşıkta "A<r>"
        public int Ix = -1;               // örme kirişte x istasyon no
    }

    public sealed class Eleman
    {
        public int No; public Dugum I, J; public Tur Tur; public int Kiris = -1, Konsol = -1, Asik = -1;
        public Kesit K; public IKesit KK; public Boru KB; public KirisProfil KP; public double CubukCap;
        public string Alt = "";           // örgü: "dikme", "diyagonal", "enine"; başlık: "FB", "FT" ...
        public double L; public Cubuk3D C; public bool Mafsal; public double Kg;  // kg/m
        public string Poz = "";
        public P3 Orta => (I.P + J.P) * 0.5;
    }

    /// <summary>Etkin geometri (altlık + form). m.</summary>
    public sealed class Geometri
    {
        public double L, KolonD, KolonG, ZAlt, ZUst, Hk, Wk, YOn;
        public List<double> KonsolX = new();
        public double Lk, KonsolUst, HKok, HUc, SEgim, TfDraw;
        public List<double> DelikS = new(); public double DelikD;
        public double SGergi, ZGergiAlt, ZGergiUst;
        public double CamX0, CamX1, CamY0, CamY1, CamAlt, CamKalinlik;
        public List<double> AsikY = new(); public double AsikZ;   // aşık ağırlık merkezi kotu
        public double CepheY, CepheAlt, CepheUst;
        public string KolonSol = "SZ-01", KolonSag = "SZ-02", KolonBoyut = "";
        public double UstKot;
    }

    /// <summary>Markiz + iki örme kiriş uzay çubuk modeli ve yük durumları.</summary>
    public sealed class MarkizModel
    {
        public readonly Altlik A; public readonly MarkizGirdi G; public readonly Geometri Geo = new();
        public readonly Celik Celik;
        public Kesit[] Baslik = new Kesit[2], Orgu = new Kesit[2];
        public IKesit KonsolKok, KonsolUc; public Kesit Asik; public Boru GergiBoru; public double GergiCap, CaprazCap;
        public List<Dugum> Dugumler { get; } = new();
        public List<Eleman> Elemanlar { get; } = new();
        public List<string> Uyarilar { get; } = new();
        public List<double>[] KirisX = { new(), new() };
        // yük durumları (6n): G, kar, bakım, markiz rüzgârı aşağı / yukarı, cephe rüzgârı basınç (−y) / emme (+y), deprem x / y / z
        public static readonly string[] DurumAd = { "G", "Sk", "Sb", "Wm+", "Wm−", "Wc+", "Wc−", "Ex", "Ey", "Ez" };
        public double[][] Durum;
        public double Qp, QpCephe, Sk, Sk0, KarArtis, MuW, Ls, Hfark, CpMax, CpMin;
        public double[] CepheKatsayi = new double[2];        // cephe rüzgârından kirişlere düşen tepki: R = w · c (m)
        public double[] CepheMesnet; public string CepheMesnetMetin = "";
        public double GCam, GCelik, GToplam, CamAlani, KarSacak;
        public EnRuzgar.Sonuc EnM, EnC;
        public double[] YukToplam = new double[10];          // her durumda toplam yük (kN; düşey için −Z toplamı, yatay için ilgili bileşen)

        public const double E = 200e6, Gk = 77e6;            // kN/m²

        public MarkizModel(Altlik a, MarkizGirdi g)
        {
            A = a; G = g; Celik = Celik.Bul(g.Celik);
            Kesitler();
            GeometriKur();
            Kur();
            Yukler();
        }

        private static double V(double form, double altlik, double varsayilan) => form > 0 ? form : !double.IsNaN(altlik) && altlik > 0 ? altlik : varsayilan;

        private void Kesitler()
        {
            Kesit P(string ad, string yedek, string ne)
            {
                var k = Kesit.Bul(ad);
                if (k == null || k.Tur != KesitTuru.Kutu) { Uyarilar.Add($"{ne} profili \"{ad}\" tanınmadı; {yedek} kullanıldı."); k = Kesit.Bul(yedek); }
                return k;
            }
            Baslik[0] = P(G.AltBaslik, "R100x5", "Alt kiriş başlık"); Orgu[0] = P(G.AltOrgu, "R50x3", "Alt kiriş örgü");
            Baslik[1] = P(G.UstBaslik, "R100x5", "Üst kiriş başlık"); Orgu[1] = P(G.UstOrgu, "R50x3", "Üst kiriş örgü");
            Asik = P(G.AsikProfil, "RH80x40x3", "Aşık");
            if (!G.Orme)
            {
                bool yatay = G.HeYatay && G.Tip != KirisTipi.Kutu2U;
                foreach (var (k, ad, ne) in new[] { (0, G.AltKiris, "Alt"), (1, G.UstKiris, "Üst") })
                {
                    KP[k] = KirisProfil.Bul(ad, G.Tip, yatay);
                    if (KP[k] == null) { KP[k] = KirisProfil.Bul(KirisProfil.Varsayilan(G.Tip), G.Tip, yatay); Uyarilar.Add($"{ne} kiriş profili \"{ad}\" seçilen tipte ({G.KirisTipiAd}) değil; {KP[k].Ad} kullanıldı."); }
                    double kt = k == 0 ? G.AltKapakT : G.UstKapakT; if (kt > 0 && KP[k].Yatay) KP[k] = KP[k].Kapat(kt);
                }
            }
            GergiBoru = Boru.Bul(G.GergiBoru);
            if (GergiBoru == null) { Uyarilar.Add($"Gergi borusu \"{G.GergiBoru}\" tanınmadı; Ø60.3x4 kullanıldı."); GergiBoru = Boru.Olustur(60.3, 4); }
            GergiCap = double.TryParse(G.GergiCubukCap, out var d) ? d : 20;
            CaprazCap = double.TryParse(G.CaprazCap, out var dc) ? dc : 16;
        }

        private void GeometriKur()
        {
            var o = Geo; var a = A; var g = G;
            o.L = V(g.Aciklik, a.Aciklik, 9.0); o.KolonD = V(g.KolonDerinlik, a.KolonDerinlik, 0.60); o.KolonG = V(0, a.KolonGenislik, 1.20);
            o.ZAlt = V(g.AltKirisKot, a.AltKirisKot, 3.00); o.ZUst = V(g.UstKirisKot, a.UstKirisKot, 4.90);
            o.Hk = V(g.KirisYukseklik, a.KirisYukseklik, 0.30); o.Wk = V(g.KirisGenislik, a.KirisGenislik, 0.50);
            o.YOn = !double.IsNaN(g.KirisOnYuz) ? g.KirisOnYuz : !double.IsNaN(a.KirisOnYuz) ? a.KirisOnYuz : -0.05;
            if (!string.IsNullOrEmpty(a.KolonSol)) o.KolonSol = a.KolonSol;
            if (!string.IsNullOrEmpty(a.KolonSag)) o.KolonSag = a.KolonSag;
            o.KolonBoyut = a.KolonBoyut;
            if (o.Wk > o.KolonD + 1e-6) Uyarilar.Add($"Örme kiriş genişliği ({o.Wk * 100:0} cm) kolon genişliğinden ({o.KolonD * 100:0} cm) büyük; mesnet levhası kolon yüzüne sığmaz.");
            // konsollar
            if (g.KonsolAdet > 0)
            {
                int n = g.KonsolAdet;
                double ilk = g.KonsolIlk > 0 ? g.KonsolIlk : n > 1 && g.KonsolAralik > 0 ? (o.L - (n - 1) * g.KonsolAralik) / 2 : o.L / 2;
                double ar = n > 1 ? (g.KonsolAralik > 0 ? g.KonsolAralik : (o.L - 2 * ilk) / (n - 1)) : 0;
                for (int i = 0; i < n; i++) o.KonsolX.Add(ilk + i * ar);
            }
            else if (a.KonsolX.Count > 0) o.KonsolX.AddRange(a.KonsolX);
            else
            {
                int n = Math.Max(2, (int)Math.Ceiling((o.L - 0.6) / 1.2) + 1); double ilk = 0.30, ar = (o.L - 2 * ilk) / (n - 1);
                for (int i = 0; i < n; i++) o.KonsolX.Add(ilk + i * ar);
                Uyarilar.Add($"Konsol yerleri altlıkta bulunamadı; {n} konsol eşit aralıkla yerleştirildi.");
            }
            o.KonsolX = o.KonsolX.Where(x => x > 0.05 && x < o.L - 0.05).Distinct().OrderBy(x => x).ToList();
            o.KonsolUst = V(g.KonsolUstKot, a.KonsolUstKot, o.ZAlt + o.Hk - 0.05);
            o.Lk = V(g.KonsolBoy, double.IsNaN(a.KonsolUcY) ? double.NaN : a.KonsolUcY - o.YOn, 3.00);
            o.HKok = V(g.KonsolKokH, a.KonsolKokH, 250) / 1000; o.HUc = V(g.KonsolUcH, a.KonsolUcH, 125) / 1000;
            o.SEgim = !double.IsNaN(a.KonsolEgimY) ? Math.Clamp(a.KonsolEgimY - o.YOn, 0, o.Lk) : 0.7 * o.Lk;
            o.TfDraw = a.KonsolTf;
            if (o.KonsolUst - o.HKok < o.ZAlt - 0.01 || o.KonsolUst > o.ZAlt + o.Hk + 0.01) Uyarilar.Add("Konsol kökü alt örme kiriş yüksekliğinin dışına taşıyor; bağlantı levhası buna göre uzatılır.");
            double dCap = double.IsNaN(g.KonsolDelik) ? (a.Delikler.Count > 0 ? a.Delikler[0].R * 2 : 0) : g.KonsolDelik / 1000;
            o.DelikD = dCap;
            if (dCap > 0)
            {
                if (a.Delikler.Count > 0) o.DelikS.AddRange(a.Delikler.Select(d => d.Y - o.YOn));
                else for (double s = 0.5; s < o.SEgim - 0.1; s += 0.5) o.DelikS.Add(s);
                o.DelikS = o.DelikS.Where(s => s > 0.1 && s < o.Lk - 0.1).OrderBy(s => s).ToList();
            }
            // gergi
            o.SGergi = g.GergiKonsolMesafe > 0 ? g.GergiKonsolMesafe : !double.IsNaN(a.GergiAltY) ? a.GergiAltY - o.YOn : 0.65 * o.Lk;
            o.ZGergiAlt = !double.IsNaN(a.GergiAltKot) ? a.GergiAltKot : o.KonsolUst + 0.15;
            o.ZGergiUst = V(g.GergiUstKot, a.GergiUstKot, o.ZUst + o.Hk / 2);
            o.ZGergiUst = Math.Clamp(o.ZGergiUst, o.ZUst + 0.02, o.ZUst + (G.Orme ? o.Hk : KP[1].H / 1000) - 0.02);
            // cam
            double tL = !double.IsNaN(g.CamTasma) ? g.CamTasma : !double.IsNaN(a.CamX0) ? -a.CamX0 : 0;
            double tR = !double.IsNaN(g.CamTasma) ? g.CamTasma : !double.IsNaN(a.CamX1) ? a.CamX1 - o.L : 0;
            o.CamX0 = -tL; o.CamX1 = o.L + tR;
            o.CamY0 = !double.IsNaN(a.CamY0) ? a.CamY0 : o.YOn + 0.35; o.CamY1 = !double.IsNaN(a.CamY1) ? a.CamY1 : o.YOn + o.Lk + 0.15;
            var kap = Kaplamalar.Bul(g.Kaplama); o.CamKalinlik = kap.Kalinlik / 1000;
            // aşıklar
            if ((g.AsikAdet <= 0 || g.AsikAdet == a.AsikY.Count) && a.AsikY.Count > 0) o.AsikY.AddRange(a.AsikY);
            else
            {
                int n = Math.Max(2, g.AsikAdet > 0 ? g.AsikAdet : 3); double y0 = o.YOn + 0.35, y1 = o.YOn + o.Lk - 0.15;
                for (int i = 0; i < n; i++) o.AsikY.Add(y0 + (y1 - y0) * i / (n - 1));
            }
            double camAltCizim = !double.IsNaN(a.CamUstKot) && !double.IsNaN(a.CamKalinlik) ? a.CamUstKot - a.CamKalinlik : o.KonsolUst + 0.10;
            double hA = Asik.H / 1000;
            o.CamAlt = Math.Max(camAltCizim, o.KonsolUst + hA + 0.005);
            if (o.CamAlt > camAltCizim + 0.003) Uyarilar.Add($"Seçilen aşık ({Asik.Ad}) çizimdeki cam altı ile konsol üstü arasına sığmıyor; cam {((o.CamAlt - camAltCizim) * 1000):0} mm yükseltildi.");
            o.AsikZ = o.CamAlt - hA / 2;
            // cephe
            o.CepheY = !double.IsNaN(a.CepheY0) ? (a.CepheY0 + a.CepheY1) / 2 : o.YOn + 0.15;
            o.CepheAlt = !double.IsNaN(a.CepheAltKot) ? a.CepheAltKot : 0;
            o.CepheUst = V(g.CepheUstKot, a.CepheUstKot, o.ZUst + o.Hk + 3);
            o.UstKot = !double.IsNaN(a.UstKot) ? a.UstKot : o.CepheUst;
        }

        // ------------------------------------------------------------------ model
        public double ZKonsol(double s) { var o = Geo; return o.KonsolUst - KonsolH(s) / 2; }
        public double KonsolH(double s) { var o = Geo; return s <= o.SEgim ? o.HKok : o.HKok + (o.HUc - o.HKok) * Math.Min(1, (s - o.SEgim) / Math.Max(o.Lk - o.SEgim, 1e-6)); }
        public IKesit KonsolKesit(double h) => IKesit.Olustur(h * 1000, G.KonsolB, G.KonsolTf, G.KonsolTw);

        public Dugum[][,] KirisDugum = new Dugum[2][,];      // [kiriş][ix, rol]  rol: 0 FB, 1 FT, 2 BB, 3 BT
        public List<Dugum>[] KonsolDugum; public List<Dugum>[] AsikDugum;
        public List<(int Konsol, Eleman E, Dugum Alt, Dugum Ust)> Gergiler { get; } = new();
        public KirisProfil[] KP = new KirisProfil[2];
        public bool Orme => G.Orme;
        public double KirisH(int k) => Orme ? Geo.Hk : KP[k].H / 1000;
        public double KirisB(int k) => Orme ? Geo.Wk : KP[k].B / 1000;
        public double YFront(int k) => Orme ? Geo.YOn - Baslik[k].B / 2000 : Geo.YOn - KP[k].B / 2000;
        public double YBack(int k) => Orme ? Geo.YOn - Geo.Wk + Baslik[k].B / 2000 : YFront(k);
        public double ZBot(int k) => (k == 0 ? Geo.ZAlt : Geo.ZUst) + (Orme ? Baslik[k].H / 2000 : KP[k].H / 2000);
        public double ZTop(int k) => Orme ? (k == 0 ? Geo.ZAlt : Geo.ZUst) + Geo.Hk - Baslik[k].H / 2000 : ZBot(k);
        public double ZOrta(int k) => (ZBot(k) + ZTop(k)) / 2;

        private Dugum Yeni(double x, double y, double z) { var d = new Dugum { P = new P3(x, y, z) }; Dugumler.Add(d); return d; }

        private Eleman Ekle(Dugum i, Dugum j, Tur t, Kesit k = null)
        {
            var e = new Eleman { I = i, J = j, Tur = t, K = k, L = (j.P - i.P).Boy };
            if (e.L < 1e-6) throw new InvalidOperationException("Sıfır boylu eleman (model kurulumu).");
            Elemanlar.Add(e); return e;
        }

        private void Kur()
        {
            var o = Geo;
            // örme kiriş x istasyonları: uçlar + konsol noktaları, aralar GözMax'ı aşmayacak eşit bölünür
            var ana = new List<double> { 0, o.L }; ana.AddRange(o.KonsolX); ana = ana.Distinct().OrderBy(x => x).ToList();
            var xs = new List<double>();
            double gm = Math.Max(0.15, G.GozMax);
            for (int i = 0; i + 1 < ana.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((ana[i + 1] - ana[i]) / gm - 1e-9));
                for (int j = 0; j < n; j++) xs.Add(ana[i] + (ana[i + 1] - ana[i]) * j / n);
            }
            xs.Add(o.L);
            for (int k = 0; k < 2 && !Orme; k++)
            {
                // dolu gövdeli kiriş (2U kutu / HE): ağırlık merkezinde tek çubuk; dört rol aynı düğüm. Mesnet: y, z ve burulma iki uçta, x sol uçta.
                KirisX[k] = xs;
                var D = KirisDugum[k] = new Dugum[xs.Count, 4];
                for (int i = 0; i < xs.Count; i++)
                {
                    var d = Yeni(xs[i], YFront(k), ZOrta(k)); d.Kiris = k; d.Rol = "M"; d.Ix = i;
                    for (int r = 0; r < 4; r++) D[i, r] = d;
                    if (i == 0 || i == xs.Count - 1) { d.Tut[1] = d.Tut[2] = d.Tut[3] = true; if (i == 0) d.Tut[0] = true; }
                }
                for (int i = 0; i + 1 < xs.Count; i++) { var e = Ekle(D[i, 0], D[i + 1, 0], Tur.Baslik); e.KP = KP[k]; e.Kiris = k; e.Alt = "kiriş"; }
            }
            for (int k = 0; k < 2 && Orme; k++)
            {
                KirisX[k] = xs;
                var D = KirisDugum[k] = new Dugum[xs.Count, 4];
                double yf = YFront(k), yb = YBack(k), zb = ZBot(k), zt = ZTop(k);
                string[] rol = { "FB", "FT", "BB", "BT" };
                for (int i = 0; i < xs.Count; i++)
                    for (int r = 0; r < 4; r++)
                    {
                        var d = D[i, r] = Yeni(xs[i], r < 2 ? yf : yb, r % 2 == 0 ? zb : zt);
                        d.Kiris = k; d.Rol = rol[r]; d.Ix = i;
                        if (i == 0) { d.Tut[1] = d.Tut[2] = true; if (r == 0) d.Tut[0] = true; }   // mafsallı mesnet: sol uçta x yalnız bir düğümde
                        if (i == xs.Count - 1) { d.Tut[1] = d.Tut[2] = true; }
                    }
                for (int i = 0; i < xs.Count; i++)
                {
                    if (i + 1 < xs.Count)
                        for (int r = 0; r < 4; r++) { var e = Ekle(D[i, r], D[i + 1, r], Tur.Baslik, Baslik[k]); e.Kiris = k; e.Alt = rol[r]; }
                    // enine çerçeve: ön ve arka dikme, üst ve alt enine
                    foreach (var (r1, r2, ad) in new[] { (0, 1, "dikme"), (2, 3, "dikme"), (1, 3, "enine"), (0, 2, "enine") })
                    { var e = Ekle(D[i, r1], D[i, r2], Tur.Orgu, Orgu[k]); e.Kiris = k; e.Alt = ad; }
                    if (i + 1 < xs.Count)
                    {
                        bool cift = i % 2 == 0;
                        // ön, arka (düşey yüzler), üst, alt (yatay yüzler): Warren diyagonalleri
                        foreach (var (a1, a2) in new[] { (0, 1), (2, 3), (1, 3), (0, 2) })
                        {
                            var e = cift ? Ekle(D[i, a1], D[i + 1, a2], Tur.Orgu, Orgu[k]) : Ekle(D[i, a2], D[i + 1, a1], Tur.Orgu, Orgu[k]);
                            e.Kiris = k; e.Alt = "diyagonal";
                        }
                    }
                }
            }
            // konsollar
            int nk = o.KonsolX.Count;
            KonsolDugum = new List<Dugum>[nk];
            var sler = new List<double> { 0, o.Lk, o.SGergi, o.SEgim };
            sler.AddRange(o.DelikS);
            sler.AddRange(o.AsikY.Select(y => y - o.YOn));
            sler = sler.Where(s => s >= 0 && s <= o.Lk + 1e-9).Select(s => Math.Round(s, 4)).Distinct().OrderBy(s => s).ToList();
            var sTum = new List<double>();
            for (int i = 0; i + 1 < sler.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((sler[i + 1] - sler[i]) / 0.30 - 1e-9));
                for (int j = 0; j < n; j++) sTum.Add(sler[i] + (sler[i + 1] - sler[i]) * j / n);
            }
            sTum.Add(sler[^1]);
            for (int c = 0; c < nk; c++)
            {
                double x = o.KonsolX[c];
                int ix = xs.FindIndex(v => Math.Abs(v - x) < 1e-9);
                var liste = KonsolDugum[c] = new List<Dugum>();
                foreach (var s in sTum) { var d = Yeni(x, o.YOn + s, ZKonsol(s)); d.Konsol = c; d.S = s; liste.Add(d); }
                // kök: alt kirişin ön başlıklarına rijit bağlantı (bağlantı levhası + bulonlar)
                if (G.KonsolMafsal) { var em = Ekle(KirisDugum[0][ix, 0], liste[0], Tur.Rijit); em.Alt = "mafsal"; }   // lama + bulon: konsol ucunda eğilme serbest
                else foreach (var dk in new[] { KirisDugum[0][ix, 0], KirisDugum[0][ix, 1] }.Distinct()) Ekle(liste[0], dk, Tur.Rijit);
                for (int i = 0; i + 1 < liste.Count; i++)
                {
                    double sm = (liste[i].S + liste[i + 1].S) / 2;
                    var e = Ekle(liste[i], liste[i + 1], Tur.Konsol); e.KK = KonsolKesit(KonsolH(sm)); e.Konsol = c;
                }
                // gergi: konsol üstündeki kulaktan üst kirişin ön yüzüne
                var dg = liste.First(d => Math.Abs(d.S - o.SGergi) < 1e-6);
                var alt = Yeni(x, dg.P.Y, o.ZGergiAlt); alt.Konsol = c; alt.S = dg.S;
                Ekle(dg, alt, Tur.Rijit);
                var ust = Yeni(x, o.YOn, o.ZGergiUst); ust.Konsol = c;
                foreach (var dk in new[] { KirisDugum[1][ix, 0], KirisDugum[1][ix, 1] }.Distinct()) Ekle(ust, dk, Tur.Rijit);
                var eg = Ekle(alt, ust, Tur.Gergi); eg.Mafsal = true; eg.Konsol = c; eg.KB = G.Gergi == GergiTuru.Boru ? GergiBoru : null; eg.CubukCap = G.Gergi == GergiTuru.Cubuk ? GergiCap : 0;
                Gergiler.Add((c, eg, alt, ust));
            }
            // aşıklar: konsol düğümlerine dikmeyle (rijit) bağlı sürekli kiriş
            AsikDugum = new List<Dugum>[o.AsikY.Count];
            var axs = new List<double> { o.CamX0, o.CamX1 }; axs.AddRange(o.KonsolX); axs = axs.Distinct().OrderBy(x => x).ToList();
            var axTum = new List<double>();
            for (int i = 0; i + 1 < axs.Count; i++)
            {
                int n = Math.Max(1, (int)Math.Ceiling((axs[i + 1] - axs[i]) / 0.35 - 1e-9));
                for (int j = 0; j < n; j++) axTum.Add(axs[i] + (axs[i + 1] - axs[i]) * j / n);
            }
            axTum.Add(axs[^1]);
            for (int r = 0; r < o.AsikY.Count; r++)
            {
                var liste = AsikDugum[r] = new List<Dugum>();
                foreach (var x in axTum) { var d = Yeni(x, o.AsikY[r], o.AsikZ); d.Rol = "A" + r; liste.Add(d); }
                for (int i = 0; i + 1 < liste.Count; i++) { var e = Ekle(liste[i], liste[i + 1], Tur.Asik, Asik); e.Asik = r; }
                for (int c = 0; c < nk; c++)
                {
                    var da = liste.First(d => Math.Abs(d.P.X - o.KonsolX[c]) < 1e-9);
                    var dk = KonsolDugum[c].OrderBy(d => Math.Abs(d.P.Y - o.AsikY[r])).First();
                    var ep = Ekle(da, dk, Tur.Rijit); ep.Alt = "asikmafsal";   // aşık – konsol: bulonlu klips, konsola burulma aktarmaz
                }
            }
            // yatay çapraz (aşık düzleminde, uç bölmelerde X, yalnız çekme çubuğu): konsolların yanal tutulması ve x yönü yükleri
            if (G.YatayCapraz && nk >= 2 && o.AsikY.Count >= 2)
            {
                var bolme = nk >= 4 ? new[] { 0, nk - 2 } : new[] { 0 };
                foreach (int c in bolme)
                {
                    Dugum N(int kc, double y) => KonsolDugum[kc].OrderBy(d => Math.Abs(d.P.Y - y)).First();
                    foreach (var (a, b) in new[] { (N(c, o.AsikY[0]), N(c + 1, o.AsikY[^1])), (N(c, o.AsikY[^1]), N(c + 1, o.AsikY[0])) })
                    { var e = Ekle(a, b, Tur.Capraz); e.Mafsal = true; e.CubukCap = CaprazCap; e.Konsol = c; }
                }
            }
            // düğüm numaraları: x, sonra y, z (bant genişliği küçük)
            int no = 0;
            foreach (var d in Dugumler.OrderBy(d => Math.Round(d.P.X, 4)).ThenBy(d => d.P.Y).ThenBy(d => d.P.Z)) d.No = no++;
            Dugumler.Sort((p, q) => p.No.CompareTo(q.No));
            for (int i = 0; i < Elemanlar.Count; i++)
            {
                var e = Elemanlar[i]; e.No = i;
                var c = new Cubuk3D { I = e.I.No, J = e.J.No, L = e.L, R = Cubuk3D.Eksenler(e.I.P, e.J.P) };
                switch (e.Tur)
                {
                    case Tur.Rijit: c.EA = 1e6; c.EIy = c.EIz = 1e4; c.GJ = 1e4; if (e.Alt == "mafsal") c.Serbest = new[] { 10, 11 }; else if (e.Alt == "asikmafsal") c.Serbest = new[] { 10, 11 }; break;
                    case Tur.Baslik when e.KP != null: c.EA = E * e.KP.A * 1e-6; c.EIy = E * e.KP.Ix * 1e-12; c.EIz = E * e.KP.Iy * 1e-12; c.GJ = Gk * e.KP.J * 1e-12; e.Kg = e.KP.G; break;
                    case Tur.Konsol: c.EA = E * e.KK.A * 1e-6; c.EIy = E * e.KK.Ix * 1e-12; c.EIz = E * e.KK.Iy * 1e-12; c.GJ = Gk * e.KK.J * 1e-12; e.Kg = e.KK.G; break;
                    case Tur.Capraz:
                        { double ac = Math.PI * e.CubukCap * e.CubukCap / 4; c.EA = E * ac * 1e-6; c.EIy = c.EIz = c.EA * 1e-8; c.GJ = c.EA * 1e-8; e.Kg = ac * 7850e-6; } break;
                    case Tur.Gergi:
                        double ag = e.KB != null ? e.KB.A : Math.PI * e.CubukCap * e.CubukCap / 4;
                        c.EA = E * ag * 1e-6; c.EIy = c.EIz = c.EA * 1e-8; c.GJ = c.EA * 1e-8; e.Kg = ag * 7850e-6; break;
                    default:
                        c.EA = E * e.K.A * 1e-6; c.EIy = E * e.K.Ix * 1e-12; c.EIz = E * e.K.Iy * 1e-12; c.GJ = Gk * e.K.J * 1e-12; e.Kg = e.K.G; break;
                }
                e.C = c;
            }
            Pozlar();
        }

        private void Pozlar()
        {
            foreach (var e in Elemanlar)
                e.Poz = e.Tur switch
                {
                    Tur.Baslik => e.Kiris == 0 ? "AK1" : "UK1",
                    Tur.Orgu => (e.Kiris == 0 ? "AK" : "UK") + (e.Alt == "dikme" ? "2" : e.Alt == "enine" ? "3" : "4"),
                    Tur.Konsol => "K1",
                    Tur.Gergi => "G1",
                    Tur.Asik => "A1",
                    _ => "",
                };
        }

        public int N => Dugumler.Count;
        public bool[] Tutulu() { var t = new bool[N * 6]; foreach (var d in Dugumler) for (int r = 0; r < 6; r++) t[d.No * 6 + r] = d.Tut[r]; return t; }

        // ------------------------------------------------------------------ yükler
        /// <summary>TS EN 1991-1-4 Şekil 7.16 bölgeleri (tek eğimli sundurma, eğim 0°): kenar şeritlerinde B / C, içte A. (cp max, cp min)</summary>
        public (double Max, double Min) CpBolge(double x, double y)
        {
            // TS EN 1991-1-4 Tablo 7.6 (eğim 0°): basınç φ'den bağımsız; emme engellilik φ ile φ = 0 ve φ = 1 arasında doğrusal (cepheye bitişik markizde altı tıkalı: φ = 1)
            var o = Geo; double b = o.CamX1 - o.CamX0, d = o.CamY1 - o.CamY0, f = Math.Clamp(G.Engellilik, 0, 1);
            bool kenarY = y - o.CamY0 < d / 10 || o.CamY1 - y < d / 10, kenarX = x - o.CamX0 < b / 10 || o.CamX1 - x < b / 10;
            var A = Hesaplar.CpNet(0, 1); var Bz = Hesaplar.CpNet(0, 2); var C = Hesaplar.CpNet(0, 3);
            double minA = A.Min + f * (-1.5 - A.Min), minB = Bz.Min + f * (-1.8 - Bz.Min), minC = C.Min + f * (-2.2 - C.Min);
            // kenar şeritleri (b/10 ve d/10): B ve C bölgelerinin zarfı (Şekil 7.16 bölge yönünden bağımsız, güvenli taraf)
            if (kenarX || kenarY) return (Math.Max(Bz.Max, C.Max), Math.Min(minB, minC));
            return (A.Max, minA);
        }

        public double Mu(double y)
        {
            // kar: düz çatı μ1 = 0,8; birikme varsa duvarda μs + μw, ls boyunca doğrusal azalarak μ1'e (TS EN 1991-1-3 5.3.6)
            if (!G.KarBirikmesi) return 0.8;
            double s = Math.Max(0, y - Geo.CamY0);
            return Math.Max(0.8, MuW - (MuW - 0.8) * Math.Min(1, s / Ls));
        }

        private void Yukler()
        {
            var o = Geo; int n6 = N * 6;
            Durum = Enumerable.Range(0, 10).Select(_ => new double[n6]).ToArray();
            // kar
            Sk0 = KarTablosu.Sk[KarTablosu.Satir(G.Rakim), G.KarBolgesiNo - 1]; KarArtis = KarTablosu.Artis(G.Rakim); Sk = Sk0 * KarArtis;
            Hfark = Math.Max(0.5, o.CepheUst - o.CamAlt);
            Ls = Math.Clamp(2 * Hfark, 5, 15);
            double b2 = o.CamY1 - o.CamY0;
            MuW = Math.Clamp(Math.Min((G.UstCatiGenislik + b2) / (2 * Hfark), 2.0 * Hfark / Sk), 0.8, 4.0);
            // rüzgâr: markiz referans yüksekliği cam üstü, cephe referans yüksekliği cephe üst kotu
            double zm = o.CamAlt + o.CamKalinlik, zc = o.CepheUst;
            if (G.RuzgarTS498) { Qp = RuzgarTablosu.Satirlar[RuzgarTablosu.Satir(zm)].Q; QpCephe = RuzgarTablosu.Satirlar[RuzgarTablosu.Satir(zc)].Q; }
            else { EnM = EnRuzgar.Hesapla(zm, G.RuzgarHizi, G.Arazi); EnC = EnRuzgar.Hesapla(zc, G.RuzgarHizi, G.Arazi); Qp = EnM.Qp; QpCephe = EnC.Qp; }
            CpMax = Hesaplar.CpNet(0, 0).Max; CpMin = Hesaplar.CpNet(0, 0).Min + Math.Clamp(G.Engellilik, 0, 1) * (-1.3 - Hesaplar.CpNet(0, 0).Min);

            void Kuvvet(int durum, Dugum d, int yon, double v) { Durum[durum][d.No * 6 + yon] += v; }
            // zati: eleman ağırlıkları (bağlantı ve levha payı %10), uçlara yarı yarıya
            GCelik = 0;
            foreach (var e in Elemanlar.Where(e => e.Tur != Tur.Rijit))
            {
                double w = e.Kg * e.L * Hesaplar.Gr * 1.10; GCelik += w;
                Kuvvet(0, e.I, 2, -w / 2); Kuvvet(0, e.J, 2, -w / 2);
            }
            // cam ve aşıklar: her aşık düğümüne (x şeridi × y şeridi) alan
            var kap = Kaplamalar.Bul(G.Kaplama);
            double gAlan = kap.Yuk + G.IlaveSabit;
            int na = o.AsikY.Count;
            var serit = new (double Y0, double Y1)[na];
            for (int r = 0; r < na; r++)
                serit[r] = (r == 0 ? o.CamY0 : (o.AsikY[r - 1] + o.AsikY[r]) / 2, r == na - 1 ? o.CamY1 : (o.AsikY[r] + o.AsikY[r + 1]) / 2);
            GCam = 0; CamAlani = (o.CamX1 - o.CamX0) * (o.CamY1 - o.CamY0);
            for (int r = 0; r < na; r++)
            {
                var l = AsikDugum[r];
                for (int i = 0; i < l.Count; i++)
                {
                    double x0 = i == 0 ? l[0].P.X : (l[i - 1].P.X + l[i].P.X) / 2, x1 = i == l.Count - 1 ? l[^1].P.X : (l[i].P.X + l[i + 1].P.X) / 2;
                    double alan = (x1 - x0) * (serit[r].Y1 - serit[r].Y0);
                    if (alan <= 0) continue;
                    // alan içinde örnekleme: kar katsayısı ve rüzgâr bölgeleri
                    double mu = 0, cmax = 0, cmin = 0; const int ns = 6;
                    for (int a = 0; a < ns; a++)
                        for (int b = 0; b < ns; b++)
                        {
                            double xx = x0 + (x1 - x0) * (a + 0.5) / ns, yy = serit[r].Y0 + (serit[r].Y1 - serit[r].Y0) * (b + 0.5) / ns;
                            var cp = CpBolge(xx, yy); mu += Mu(yy); cmax += cp.Max; cmin += cp.Min;
                        }
                    mu /= ns * ns; cmax /= ns * ns; cmin /= ns * ns;
                    GCam += gAlan * alan;
                    Kuvvet(0, l[i], 2, -gAlan * alan);
                    Kuvvet(1, l[i], 2, -mu * Sk * alan);
                    Kuvvet(2, l[i], 2, -G.BakimYuku * alan);
                    Kuvvet(3, l[i], 2, -Qp * cmax * alan);
                    Kuvvet(4, l[i], 2, -Qp * cmin * alan);
                }
            }
            // kar saçağı (TS EN 1991-1-3 6.3, rakım > 800 m): ön kenarda se = k·s²/γ, γ = 3 kN/m³, k = 3/d ≤ d·γ (d = s/γ, m)
            KarSacak = 0;
            if (G.KarSacagi && G.Rakim > 800)
            {
                double s = Mu(o.CamY1) * Sk, dk = s / 3.0, kk = Math.Min(3 / dk, dk * 3);
                KarSacak = kk * s * s / 3;
                var l = AsikDugum[^1];
                for (int i = 0; i < l.Count; i++)
                {
                    double x0 = i == 0 ? l[0].P.X : (l[i - 1].P.X + l[i].P.X) / 2, x1 = i == l.Count - 1 ? l[^1].P.X : (l[i].P.X + l[i + 1].P.X) / 2;
                    Kuvvet(1, l[i], 2, -KarSacak * (x1 - x0));
                    Kuvvet(1, l[i], 3, -KarSacak * (x1 - x0) * (o.CamY1 - o.AsikY[^1]) * Math.Sign(o.CamY1 - o.AsikY[^1]) * 0);   // aşık burulması ihmal (yük aşık ekseninde)
                }
            }
            // cephe rüzgârı: dikmeler sürekli kiriş; kiriş kotlarındaki tepkiler örme kirişlerin ön başlıklarına çizgisel yük
            CepheKatsayi = CepheTepkileri();
            for (int k = 0; k < 2; k++)
            {
                var D = KirisDugum[k]; var xs = KirisX[k];
                for (int i = 0; i < xs.Count; i++)
                {
                    double x0 = i == 0 ? 0 : (xs[i - 1] + xs[i]) / 2, x1 = i == xs.Count - 1 ? o.L : (xs[i] + xs[i + 1]) / 2;
                    double w = Math.Abs(CepheKatsayi[k]) * (x1 - x0);
                    double wB = QpCephe * (G.CpeBasinc + Math.Abs(EnRuzgarCpiEksi)) * w, wE = QpCephe * (Math.Abs(G.CpeEmme) + Math.Abs(G.Cpi)) * w;
                    foreach (int r in new[] { 0, 1 })
                    {
                        Kuvvet(5, D[i, r], 1, -wB / 2);
                        Kuvvet(6, D[i, r], 1, +wE / 2);
                        Kuvvet(8, D[i, r], 1, G.DepremYatay * G.CepheAgirlik * w / 2);   // cephenin yatay deprem kuvveti (y)
                    }
                }
            }
            // deprem: zati yükten (kütle) eşdeğer kuvvetler
            for (int i = 0; i < n6; i += 6)
            {
                double gz = -Durum[0][i + 2];
                Durum[7][i] += G.DepremYatay * gz; Durum[8][i + 1] += G.DepremYatay * gz; Durum[9][i + 2] += -G.DepremDusey * gz;
            }
            GToplam = GCelik + GCam;
            for (int dd = 0; dd < 10; dd++)
            {
                double s = 0; int yon = dd is 5 or 6 or 8 ? 1 : dd == 7 ? 0 : 2;
                for (int i = 0; i < N; i++) s += Durum[dd][i * 6 + yon];
                YukToplam[dd] = s;
            }
        }

        /// <summary>İç basınç katsayısının emme tarafı (cpi−) — cephe basıncında elverişsiz (dış basınç + iç emme).</summary>
        public double EnRuzgarCpiEksi => -0.3;

        /// <summary>
        /// Cephe dikmesi: düşeyde sürekli kiriş, mesnetler ±0,00 (seçime göre), alt ve üst örme kiriş ağırlık merkezleri, üst kot (seçime göre).
        /// Birim yayılı yük (1 kN/m) altında iki örme kiriş mesnet tepkileri (kN) = c (m).
        /// </summary>
        private double[] CepheTepkileri()
        {
            var o = Geo;
            double zA = ZOrta(0), zU = ZOrta(1);
            var mesnet = new List<double>();
            if (G.CepheAltMesnet) mesnet.Add(o.CepheAlt);
            mesnet.Add(zA); mesnet.Add(zU);
            if (G.CepheUstMesnet) mesnet.Add(o.CepheUst);
            CepheMesnet = mesnet.ToArray();
            // 2B kiriş: düğümler cephe altı, mesnetler, cephe üstü; her aralık 10 parçaya bölünür
            var z = new List<double> { o.CepheAlt, o.CepheUst }; z.AddRange(mesnet); z = z.Distinct().OrderBy(v => v).ToList();
            var zz = new List<double>();
            for (int i = 0; i + 1 < z.Count; i++) for (int j = 0; j < 10; j++) zz.Add(z[i] + (z[i + 1] - z[i]) * j / 10);
            zz.Add(z[^1]);
            int n = zz.Count, m = 2 * n; var K = new double[m, m]; var f = new double[m];
            const double EI = 1;
            for (int i = 0; i + 1 < n; i++)
            {
                double l = zz[i + 1] - zz[i]; int a = 2 * i;
                double[,] k = { { 12 / (l * l * l), 6 / (l * l), -12 / (l * l * l), 6 / (l * l) }, { 6 / (l * l), 4 / l, -6 / (l * l), 2 / l }, { -12 / (l * l * l), -6 / (l * l), 12 / (l * l * l), -6 / (l * l) }, { 6 / (l * l), 2 / l, -6 / (l * l), 4 / l } };
                for (int p = 0; p < 4; p++) for (int q = 0; q < 4; q++) K[a + p, a + q] += EI * k[p, q];
                f[a] += l / 2; f[a + 1] += l * l / 12; f[a + 2] += l / 2; f[a + 3] -= l * l / 12;
            }
            var tut = mesnet.Select(v => zz.FindIndex(q => Math.Abs(q - v) < 1e-9)).ToList();
            var serbest = Enumerable.Range(0, m).Where(i => !(i % 2 == 0 && tut.Contains(i / 2))).ToList();
            int s = serbest.Count; var Ks = new double[s, s]; var fs = new double[s];
            for (int i = 0; i < s; i++) { fs[i] = f[serbest[i]]; for (int j = 0; j < s; j++) Ks[i, j] = K[serbest[i], serbest[j]]; }
            var u = Gauss(Ks, fs); var uu = new double[m];
            for (int i = 0; i < s; i++) uu[serbest[i]] = u[i];
            double R(double zv) { int i = zz.FindIndex(q => Math.Abs(q - zv) < 1e-9) * 2; double r = -f[i]; for (int j = 0; j < m; j++) r += K[i, j] * uu[j]; return r; }
            var c = new[] { R(zA), R(zU) };
            CepheMesnetMetin = string.Join(", ", mesnet.Select(v => $"{v:0.00} m: {R(v):0.00} m"));
            return c;
        }

        private static double[] Gauss(double[,] a, double[] b)
        {
            int n = b.Length; var m = (double[,])a.Clone(); var x = (double[])b.Clone();
            for (int k = 0; k < n; k++)
            {
                int p = k; for (int i = k + 1; i < n; i++) if (Math.Abs(m[i, k]) > Math.Abs(m[p, k])) p = i;
                if (p != k) { for (int j = 0; j < n; j++) (m[k, j], m[p, j]) = (m[p, j], m[k, j]); (x[k], x[p]) = (x[p], x[k]); }
                for (int i = k + 1; i < n; i++) { double t = m[i, k] / m[k, k]; for (int j = k; j < n; j++) m[i, j] -= t * m[k, j]; x[i] -= t * x[k]; }
            }
            for (int i = n - 1; i >= 0; i--) { double s = x[i]; for (int j = i + 1; j < n; j++) s -= m[i, j] * x[j]; x[i] = s / m[i, i]; }
            return x;
        }
    }
}
