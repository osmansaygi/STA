using System.Globalization;
using CelikCati;

namespace CelikIsiklik
{
    /// <summary>Yük kombinasyonu: yük türü → katsayı (G, S, SL, SR, Q, W1L, W1R, W2, W3L, W3R, E).</summary>
    public sealed record Komb(string Ad, string Metin, Dictionary<string, double> K)
    {
        public bool Deprem => K.ContainsKey("E");
        public double this[string t] => K.TryGetValue(t, out var v) ? v : 0;
    }

    /// <summary>Bir düzlem çerçeve modeli (kemer / mertek çifti / köşegen kırma çifti) ve yükleri, kombinasyon sonuçları.</summary>
    public sealed class Model2B
    {
        public string Ad; public Cerceve F = new(), FB;   // FB: gergi çalışmazsa (basınçta) iki ucu sabit mafsallı model
        public List<int> Cati = new(), Dikme = new(), AsikDugum = new();
        public int Sol, Sag, Tepe; public int GergiNo = -1;
        public double X0, Lyatay, Gelisim, KLx, KLy, KLxDikme;
        public Func<double, double> Trib;                 // x (m) → yük genişliği (m)
        public Dictionary<int, double> TepeYuku;           // yük türü yerine katsayı: tepe düğümüne düşey ek yük çarpanı (kırma kırım uçları)
        public Dictionary<string, Cerceve.Yukleme> Yuk = new();
        public Dictionary<string, (Cerceve.Sonuc S, Cerceve C)> Day = new(), Srv = new();
        public bool Kosegen;                               // piramit kırma: köşegen düzlemi (yük üçgen)
    }

    public sealed record TabanKuvvet(string Model, string Komb, double H, double V, double Hy, bool Deprem);

    public sealed record AnkrajDuzeni(double D, double Hef, double S, int Adet)
    {
        public string Tanim => FormattableString.Invariant($"{Adet} M{D:0} hef {Hef:0} (aralık {S:0} mm)");
    }

    /// <summary>
    /// Çelik çatı ışıklığı hesabı — ÇYTHYE 2016 (YDKT), TS 498:2021 + TS EN 1991-1-3 (kar), TS EN 1991-1-4 (rüzgâr), TBDY 2018 Böl. 13 (deprem),
    /// ACI 318-19 Böl. 17 (ankraj), cam: DIN 18008 / EN 16612 esasları (doğrusal levha teorisi, lamine kat birlikte çalışmaz kabulü).
    /// </summary>
    public sealed class IsiklikHesap
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public readonly IsiklikGirdi G; public readonly Celik Celik;
        public Kesit Kk, Ak, Km, Ad;
        public Kaplama Kap;
        public IsiklikGeometri Geo;
        public readonly List<string> Uyarilar = new();
        public readonly List<string> Okunanlar = new();

        // yükler
        public double Sk0, KarArtis, Sk, Mu1, Mu3, MuDuz;
        public EnRuzgar.Sonuc Ruz; public double Qp, Ze, CE;
        public double GKap, GTutucu, GAsik, GAlan, GCam;        // kN/m² (eğik yüzey)
        public string CpTablo = "";
        public List<(string Tur, string Ad, double Deger)> CpListe = new();
        public double CpBasinc, CpEmme, CpAlinBasinc = 1.1, CpAlinEmme = -1.4;
        public List<Komb> Dayanim = new(), Servis = new();
        public List<Model2B> Modeller = new();
        public List<ElemanSonuc> Tumu = new();
        public List<TabanKuvvet> Taban = new();
        public AnkrajDuzeni Duzen;
        public double Fck, FubAnkraj; public const double Fexx = 420;
        public double AKemer, AAsik;
        public double HesapSuresi;
        public double KemerSehim, AsikSehimMm, CamSehimMm;
        public double GergiKuvvet;
        public bool HepsiYeterli => Tumu.All(e => e.Yeterli);
        public double TepeKot => G.AltKot + Geo.H;
        public double AsikAciklik => Geo.Tur == CatiBicimi.Kirma ? Math.Max(Geo.Lr > 0 ? Geo.Lr / Math.Max(1, Geo.KemerY.Count - 1) : 0, Geo.KisaMertekAralik) : Geo.Ly / Math.Max(1, Geo.KemerY.Count - 1);
        public double PanelB => Geo.Profil.Zip(Geo.Profil.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z))).Max();

        public IsiklikHesap(IsiklikGirdi g)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            G = g; Celik = Celik.Bul(g.Celik);
            Kk = Bul(g.Kemer, "Kemer / mertek"); Ak = Bul(g.Asik, "Aşık"); Km = Bul(g.KirmaMertek, "Kırma mertek"); Ad = Bul(g.AlinDikme, "Alın dikmesi");
            Kap = Kaplamalar.Bul(g.Kaplama);
            Fck = double.TryParse((g.Beton ?? "C30").TrimStart('C', 'c'), out var f) ? f : 30;
            FubAnkraj = g.AnkrajSinifi switch { "4.6" => 400, "5.6" => 500, _ => 800 };
            // çevre kirişi yatık: büyük kenar yatay (parapet üstünde), küçük kenar düşey
            Geo = IsiklikGeometri.Kur(g, Kk.H / 1000, Kk.B / 1000, g.LevhaT / 1000, Uyarilar);
            Okunanlar.Add(FormattableString.Invariant($"Biçim {g.Bicim}, Lx {Geo.Lx:0.00} m × Ly {Geo.Ly:0.00} m, alt kot {g.AltKot:0.00}, tepe {TepeKot:0.00} (H {Geo.H:0.00} m), kemer yüksekliği f {Geo.F:0.00} m"));
            Yukler();
            Kombinasyonlar();
            ModelleriKur();
            Coz();
            KaplamaKontrol();
            KemerKontrol();
            AsikKontrol();
            if (Geo.Tur == CatiBicimi.Kirma) KirmaKontrol();
            if (Geo.AlinVar) AlinKontrol();
            KaynakKontrol();
            AnkrajKontrol();
            if (G.Gergi) GergiKontrol();
            HesapSuresi = sw.Elapsed.TotalMilliseconds;
        }

        private static Kesit Bul(string ad, string tanim)
        {
            var k = Kesit.Bul(ad);
            if (k == null || k.Tur != KesitTuru.Kutu) throw new InvalidOperationException($"{tanim} profili tanınmadı: \"{ad}\" (ör. RH120x60x4, R80x3).");
            return k;
        }

        // ------------------------------------------------------------------ yükler
        public double Mu1Fonk(double alfa) => alfa <= 30 ? 0.8 : alfa < 60 ? 0.8 * (60 - alfa) / 30 : 0;

        private void Yukler()
        {
            var o = Geo; var g = G;
            // kaplama ağırlığı (kN/m²)
            GCam = Kap.Cam ? (Kap.Dis.Sum() + Kap.Ic.Sum()) / 1000 * 25 : 0;
            GKap = Kap.Cam ? GCam : Kap.Agirlik;
            GTutucu = g.TutucuYuk;
            GAsik = Ak.G * 9.81e-3 * 1.1 / Math.Max(0.3, PanelB);
            GAlan = GKap + GTutucu + GAsik;
            // kar (TS 498:2021 Çizelge 3 + TS EN 1991-1-3 şekil katsayıları)
            Sk0 = KarTablosu.Sk[KarTablosu.Satir(g.Rakim), g.KarBolgesiNo - 1]; KarArtis = KarTablosu.Artis(g.Rakim); Sk = Sk0 * KarArtis;
            Mu1 = Mu1Fonk(o.Alfa);
            Mu3 = Math.Min(2.0, 0.2 + 10 * o.F / o.Lx);
            MuDuz = Mu1Fonk(o.Alfa);
            // rüzgâr
            Ze = Math.Max(1, TepeKot - g.ZeminKot);
            Ruz = EnRuzgar.Hesapla(Ze, g.RuzgarHizi, g.Arazi); Qp = Ruz.Qp;
            CpTanim();
            // deprem: TBDY 2018 13.2 Fe = 0,4·SDS·Ie·(1 + 2z/H)·W, çatıda z/H = 1, Be/Re = 1; 0,3 ≤ c/(SDS·Ie) ≤ 1,6
            CE = Math.Clamp(0.4 * g.Sds * g.Ie * 3, 0.3 * g.Sds * g.Ie, 1.6 * g.Sds * g.Ie);
        }

        private (double Min, double Max) Ara(Dictionary<string, (double Min, double Max)[]> t, string z) => EnRuzgar.Ara(t[z], Geo.Alfa);

        /// <summary>
        /// Net basınç katsayısı (cpe − cpi): + yüzeye doğru (basınç). u = x / Lx (0 rüzgâr üstü kenar). Dikme: yan düşey yüz.
        /// W1: basınç ağırlıklı (cpi = −0,3); W3: emme (cpi = +0,2), rüzgâr kısa açıklık boyunca; W2: rüzgâr uzun doğrultuda, tüm çatı emme.
        /// </summary>
        public double CpNet(string tur, double u, bool dikme, bool rüzgarUstu)
        {
            const double cpiB = -0.3, cpiE = 0.2;
            if (dikme)
                return tur switch
                {
                    "W1" => rüzgarUstu ? 0.8 - cpiB : -0.5 - cpiB,
                    "W3" => rüzgarUstu ? 0.8 - cpiE : -0.5 - cpiE,
                    _ => -1.2 - cpiE,
                };
            var o = Geo;
            switch (o.Tur)
            {
                case CatiBicimi.Tonoz:
                    {
                        double r = o.F / o.Lx, a = Math.Max(0, -0.2 + 2 * r), b = -0.8 - 4.0 / 3 * Math.Min(r, 0.3), c = -0.4;
                        double cpe = u < 0.25 ? (tur == "W1" ? a : Math.Min(a, -0.2)) : u <= 0.75 ? b : c;
                        return tur == "W2" ? b - cpiE : cpe - (tur == "W1" ? cpiB : cpiE);
                    }
                case CatiBicimi.Duz:
                    return tur switch { "W1" => 0.2 - cpiB, "W3" => (u < 0.5 ? -1.2 : -0.7) - cpiE, _ => -1.2 - cpiE };
                case CatiBicimi.Kirma:
                    {
                        var k = EnRuzgar.Kirma;
                        return tur switch
                        {
                            "W1" => (u < 0.5 ? Ara(k, "G").Max : Ara(k, "I").Min) - cpiB,
                            "W3" => (u < 0.5 ? Ara(k, "G").Min : Ara(k, "J").Min) - cpiE,
                            _ => Ara(k, "L").Min - cpiE,
                        };
                    }
                default:
                    return tur switch
                    {
                        "W1" => (u < 0.5 ? Ara(EnRuzgar.Besik0, "G").Max : Ara(EnRuzgar.Besik0, "I").Min) - cpiB,
                        "W3" => (u < 0.5 ? Ara(EnRuzgar.Besik0, "G").Min : Ara(EnRuzgar.Besik0, "J").Min) - cpiE,
                        _ => Ara(EnRuzgar.Besik90, "G").Min - cpiE,
                    };
            }
        }

        private void CpTanim()
        {
            var o = Geo;
            CpTablo = o.Tur switch
            {
                CatiBicimi.Tonoz => "TS EN 1991-1-4 Şekil 7.11 (tonoz çatı, h/d = 0)",
                CatiBicimi.Duz => "TS EN 1991-1-4 Tablo 7.2 (düz çatı, keskin saçak)",
                CatiBicimi.Kirma => "TS EN 1991-1-4 Tablo 7.5 (kırma çatı)",
                _ => "TS EN 1991-1-4 Tablo 7.4a / 7.4b (beşik çatı)",
            };
            foreach (var (t, ad) in new[] { ("W1", "W1 (basınç, cpi −0,3)"), ("W3", "W3 (emme, cpi +0,2)") })
                foreach (var (u, yer) in new[] { (0.1, "rüzgâr üstü"), (0.5, "orta / tepe"), (0.9, "rüzgâr altı") })
                    CpListe.Add((ad, yer, CpNet(t, u, false, true)));
            CpListe.Add(("W2 (rüzgâr uzun doğrultuda, cpi +0,2)", "tüm çatı", CpNet("W2", 0.5, false, true)));
            if (o.DikmeSol > 0 || o.DikmeSag > 0) { CpListe.Add(("W1", "yan yüz rüzgâr üstü", CpNet("W1", 0, true, true))); CpListe.Add(("W3", "yan yüz rüzgâr altı", CpNet("W3", 0, true, false))); }
            var l = new[] { 0.05, 0.3, 0.5, 0.7, 0.95 }.SelectMany(u => new[] { CpNet("W1", u, false, true), CpNet("W3", u, false, true), CpNet("W2", u, false, true) }).ToList();
            CpBasinc = Math.Max(0, l.Max()); CpEmme = Math.Min(0, l.Min());
            if (o.Tur == CatiBicimi.Duz) CpEmme = Math.Min(CpEmme, -1.8 - 0.2);   // köşe bölgesi F (kaplama ve aşık yerel kontrolü)
        }

        /// <summary>Kar şekil katsayısı: S dengeli, SL / SR dengesiz (sol / sağ yarı azaltılmış). θ yerel eğim (derece).</summary>
        public double Mu(string tur, double u, double teta)
        {
            var o = Geo; teta = Math.Abs(teta);
            if (teta > 60) return 0;
            double muB = o.Tur == CatiBicimi.Tonoz ? 0.8 : o.Tur == CatiBicimi.Duz ? MuDuz : Mu1;
            if (G.KarBirikmesi) muB = Math.Max(muB, 2.0);
            if (tur == "S" || o.Tur == CatiBicimi.Duz) return muB;
            double muU = o.Tur == CatiBicimi.Tonoz ? Mu3 : Mu1;
            bool azalt = tur == "SL" ? u < 0.5 : u >= 0.5;
            return azalt ? 0.5 * muU : muU;
        }

        // ------------------------------------------------------------------ kombinasyonlar
        private void Kombinasyonlar()
        {
            Dictionary<string, double> K(params (string, double)[] l) => l.ToDictionary(x => x.Item1, x => x.Item2);
            bool asim = Geo.Tur != CatiBicimi.Duz;
            void D(string m, params (string, double)[] l) => Dayanim.Add(new Komb("Y" + (Dayanim.Count + 1), m, K(l)));
            void S(string m, params (string, double)[] l) => Servis.Add(new Komb("S" + (Servis.Count + 1), m, K(l)));
            D("1,4G", ("G", 1.4));
            D("1,2G + 1,6S", ("G", 1.2), ("S", 1.6));
            if (asim) { D("1,2G + 1,6S (dengesiz, sol)", ("G", 1.2), ("SL", 1.6)); D("1,2G + 1,6S (dengesiz, sağ)", ("G", 1.2), ("SR", 1.6)); }
            D("1,2G + 1,6S + 0,8W1 (soldan)", ("G", 1.2), ("S", 1.6), ("W1L", 0.8));
            D("1,2G + 1,6S + 0,8W1 (sağdan)", ("G", 1.2), ("S", 1.6), ("W1R", 0.8));
            D("1,2G + 0,5S + 1,6W1 (soldan)", ("G", 1.2), ("S", 0.5), ("W1L", 1.6));
            D("1,2G + 0,5S + 1,6W1 (sağdan)", ("G", 1.2), ("S", 0.5), ("W1R", 1.6));
            D("1,2G + 1,6Q", ("G", 1.2), ("Q", 1.6));
            D("0,9G + 1,6W2", ("G", 0.9), ("W2", 1.6));
            D("0,9G + 1,6W3 (soldan)", ("G", 0.9), ("W3L", 1.6));
            D("0,9G + 1,6W3 (sağdan)", ("G", 0.9), ("W3R", 1.6));
            D("1,2G + 0,2S + E", ("G", 1.2), ("S", 0.2), ("E", 1.0));
            D("1,2G + 0,2S − E", ("G", 1.2), ("S", 0.2), ("E", -1.0));
            D("0,9G + E", ("G", 0.9), ("E", 1.0));
            D("0,9G − E", ("G", 0.9), ("E", -1.0));
            S("G + S", ("G", 1), ("S", 1));
            if (asim) S("G + S (dengesiz)", ("G", 1), ("SL", 1));
            S("G + W1", ("G", 1), ("W1L", 1));
            S("G + W2", ("G", 1), ("W2", 1));
            S("G + W3", ("G", 1), ("W3L", 1));
            S("G + S + 0,6W1", ("G", 1), ("S", 1), ("W1L", 0.6));
        }
        public static readonly string[] YukTurleri = { "G", "S", "SL", "SR", "Q", "W1L", "W1R", "W2", "W3L", "W3R", "E" };

        // ------------------------------------------------------------------ çerçeve modelleri
        private Model2B ProfilModel(string ad, List<(double X, double Z, bool Asik)> pr, double dikmeSol, double dikmeSag, Kesit k, Func<double, double> trib, bool kosegen = false, int uSol = 0, int uSag = 0)
        {
            var m = new Model2B { Ad = ad, Trib = trib, Kosegen = kosegen };
            double E = Celik.E * 1e3, ea = E * k.A * 1e-6, ei = E * k.Ix * 1e-12;   // kN, kN·m²
            Cerceve Kur(bool gergi)
            {
                var f = new Cerceve(); var cati = new List<int>(); var dik = new List<int>(); var asik = new List<int>();
                int onceki = -1; int ilk = -1, son = -1; var dug = new int[pr.Count];
                for (int i = 0; i < pr.Count; i++)
                {
                    if (i > 0)
                    {
                        var a = pr[i - 1]; var b = pr[i];
                        int orta = f.DugumEkle((a.X + b.X) / 2, (a.Z + b.Z) / 2);
                        cati.Add(f.Cubuklar.Count); f.CubukEkle(onceki, orta, ea, ei, "K");
                        int d2 = f.DugumEkle(b.X, b.Z);
                        cati.Add(f.Cubuklar.Count); f.CubukEkle(orta, d2, ea, ei, "K");
                        onceki = d2; dug[i] = d2; if (b.Asik) asik.Add(d2);
                    }
                    else { onceki = f.DugumEkle(pr[0].X, pr[0].Z); ilk = onceki; dug[0] = onceki; if (pr[0].Asik) asik.Add(onceki); }
                }
                son = onceki; ilk = dug[uSol]; son = dug[pr.Count - 1 - uSag];
                int tabanSol = ilk, tabanSag = son;
                if (dikmeSol > 0) { tabanSol = f.DugumEkle(pr[uSol].X, pr[uSol].Z - dikmeSol); dik.Add(f.Cubuklar.Count); f.CubukEkle(tabanSol, ilk, ea, ei, "D"); }
                if (dikmeSag > 0) { tabanSag = f.DugumEkle(pr[pr.Count - 1 - uSag].X, pr[pr.Count - 1 - uSag].Z - dikmeSag); dik.Add(f.Cubuklar.Count); f.CubukEkle(son, tabanSag, ea, ei, "D"); }
                f.Mesnet.Add((tabanSol, true, true, false));
                f.Mesnet.Add((tabanSag, !gergi && !(Geo.Tur == CatiBicimi.Duz && !kosegen), true, false));   // düz çatıda sağ ayak oval delikli kayıcı (itki yok)
                if (gergi)
                {
                    double d = double.Parse(G.GergiCap, Inv), ag = Math.PI * d * d / 4;
                    m.GergiNo = f.Cubuklar.Count;
                    f.CubukEkle(tabanSol, tabanSag, E * ag * 1e-6, 1e-9, "G", true, true);
                }
                m.Cati = cati; m.Dikme = dik; m.AsikDugum = asik; m.Sol = tabanSol; m.Sag = tabanSag;
                m.Tepe = cati.Select(c => f.Cubuklar[c].J).OrderByDescending(j => f.Dugum[j].Z).ThenBy(j => Math.Abs(f.Dugum[j].X - pr.Average(p => p.X))).First();
                return f;
            }
            bool gergiVar = G.Gergi && !kosegen;
            m.F = Kur(gergiVar);
            if (gergiVar) { var gn = m.GergiNo; m.FB = Kur(false); m.GergiNo = gn; }
            var cek = pr.Skip(uSol).Take(pr.Count - uSol - uSag).ToList(); m.X0 = cek[0].X;
            m.Lyatay = cek[^1].X - cek[0].X;
            m.Gelisim = cek.Zip(cek.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z))).Sum();
            m.KLy = Math.Max(0.3, kosegen ? pr.Zip(pr.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z))).Max() : Geo.Profil.Zip(Geo.Profil.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z))).Max());
            m.KLx = Geo.Tur == CatiBicimi.Duz ? m.Gelisim : 0.6 * m.Gelisim;
            m.KLxDikme = 2 * Math.Max(dikmeSol, dikmeSag);
            return m;
        }

        private void ModelleriKur()
        {
            var o = Geo;
            var pr = o.Cati.Select(p => (p.X, p.Z, p.Asik)).ToList();
            double aMain = o.Tur == CatiBicimi.Kirma ? (o.KemerY.Count > 1 ? o.Lr / (o.KemerY.Count - 1) : 0) : o.Ly / Math.Max(1, o.KemerY.Count - 1);
            if (o.Tur != CatiBicimi.Kirma || o.KemerY.Count > 1)
            {
                var m = ProfilModel(o.Tur == CatiBicimi.Kirma ? "Ara çerçeve (mahya bölgesi)" : "Ara kemer", pr, o.DikmeSol, o.DikmeSag, Kk, _ => aMain, false, o.Uzanti > 0 ? 1 : 0, o.Uzanti > 0 ? 1 : 0);
                Modeller.Add(m);
            }
            if (o.Tur == CatiBicimi.Kirma)
            {
                if (!o.Piramit)
                {
                    // mahya ucundaki çerçeve: yarım yük genişliği + iki kırma merteğinin üst tepkisi (q·Lx²/6, tepe düğümünde)
                    var m = ProfilModel("Uç çerçeve (kırma mertekleri tepede)", pr, o.DikmeSol, o.DikmeSag, Kk, _ => aMain / 2, false, o.Uzanti > 0 ? 1 : 0, o.Uzanti > 0 ? 1 : 0);
                    m.TepeYuku = new() { [0] = o.Lx * o.Lx / 6 };
                    Modeller.Add(m);
                }
                else
                {
                    // piramit: karşılıklı iki kırma merteği köşegen düzleminde çerçeve; yük yatay uzaklıkla doğrusal artar (q·t/2)
                    double ld = o.Lx * Math.Sqrt(2); int n = 8;
                    var kp = new List<(double, double, bool)>();
                    for (int i = 0; i <= 2 * n; i++) { double t = ld / 2 * i / n, z = i <= n ? o.Ze + o.F * i / n : o.Ze + o.F * (2 * n - i) / n; kp.Add((t, z, false)); }
                    var m = ProfilModel("Köşegen kırma mertekleri (piramit)", kp, o.DikmeSol, o.DikmeSag, Km, x => Math.Min(x, ld - x) / 2, true);
                    m.KLx = 0.6 * m.Gelisim; m.KLy = Math.Sqrt(o.Lh * o.Lh + o.F * o.F) / Math.Max(1, o.HalkaD.Count);
                    Modeller.Add(m);
                }
            }
            foreach (var m in Modeller) foreach (var t in YukTurleri) m.Yuk[t] = YukKur(m, m.F, t);
        }

        /// <summary>Yük türü için çerçeve yüklemesi (birim çubuk boyuna, yük genişliği Trib(x)).</summary>
        private Cerceve.Yukleme YukKur(Model2B m, Cerceve f, string tur)
        {
            var y = new Cerceve.Yukleme(); var o = Geo;
            double lx = m.Lyatay, gs = Kk.G * 9.81e-3 * 1.1;
            if (m.Kosegen) gs = Km.G * 9.81e-3 * 1.1;
            double x0 = m.X0;
            for (int e = 0; e < f.Cubuklar.Count; e++)
            {
                var c = f.Cubuklar[e]; if (c.Grup == "G") continue;
                var a = f.Dugum[c.I]; var b = f.Dugum[c.J];
                double xm = (a.X + b.X) / 2 - x0, u = lx > 0 ? xm / lx : 0.5;
                double w = m.Trib(xm);
                bool dik = c.Grup == "D";
                double teta = Math.Atan2(b.Z - a.Z, b.X - a.X) * 180 / Math.PI;
                double cos = Math.Abs(Math.Cos(teta * Math.PI / 180));
                double gDus = gs + GAlan * w;   // düşey, birim çubuk boyuna (dikmede yan yüz kaplaması)
                switch (tur)
                {
                    case "G": y.Genel(f, e, 0, -gDus); break;
                    case "E": y.Genel(f, e, CE * gDus, 0); break;
                    case "Q": if (!dik) y.Genel(f, e, 0, -G.BakimYuku * w * cos); break;
                    case "S": case "SL": case "SR":
                        if (!dik) y.Genel(f, e, 0, -Mu(tur, u, teta) * Sk * w * cos); break;
                    default:
                        {
                            // rüzgâr: yerel y dış normal; basınç (cp > 0) içe
                            string wt = tur[..2]; bool dx = tur.EndsWith("R");
                            double uu = dx ? 1 - u : u;
                            bool ust = dik && ((a.X - x0 < lx / 2) ^ dx);
                            double cp = CpNet(wt, uu, dik, ust);
                            y.C(e, 0, -Qp * cp * w);
                        }
                        break;
                }
            }
            // kırma uç çerçevesi: kırma merteklerinin tepe tepkileri (plan yükü × Lx²/6)
            if (m.TepeYuku != null)
            {
                double alfa = o.Alfa * Math.PI / 180, qPlan = tur switch
                {
                    "G" => GAlan / Math.Cos(alfa) + Km.G * 9.81e-3 * 1.1 * Math.Sqrt(2) / o.Lx * 2,
                    "S" => Mu("S", 0.5, o.Alfa) * Sk,
                    "SL" or "SR" => 0.75 * Mu1 * Sk,
                    "Q" => G.BakimYuku,
                    "E" => 0,
                    _ => -Qp * 0.5 * (CpNet(tur[..2], 0.25, false, true) + CpNet(tur[..2], 0.75, false, true)),
                };
                double P = qPlan * m.TepeYuku[0];
                if (tur == "E") y.D(m.Tepe, CE * (GAlan / Math.Cos(alfa)) * m.TepeYuku[0], 0);
                else y.D(m.Tepe, 0, -P);
            }
            return y;
        }

        private void Coz()
        {
            foreach (var m in Modeller)
            {
                foreach (var (liste, hedef) in new[] { (Dayanim, m.Day), (Servis, m.Srv) })
                    foreach (var k in liste)
                    {
                        var y = Cerceve.Yukleme.Topla(k.K.Select(kv => (m.Yuk[kv.Key], kv.Value)));
                        var s = m.F.Coz(y); var cf = m.F;
                        if (m.GergiNo >= 0 && -s.Uc[m.GergiNo].Ni < 0 && m.FB != null)
                        {
                            // gergi basınçta: gergisiz, iki ucu sabit mafsallı model (itki ankrajlara); yükler aynı çubuk numaralarıyla
                            s = m.FB.Coz(y); cf = m.FB;
                        }
                        hedef[k.Ad] = (s, cf);
                    }
            }
            // taban kuvvetleri (ara kemer / ara çerçeve)
            foreach (var m in Modeller)
                foreach (var k in Dayanim)
                {
                    var (s, cf) = m.Day[k.Ad];
                    foreach (var d in new[] { m.Sol, m.Sag })
                    {
                        s.Tepki.TryGetValue(d, out var r);
                        double hy = Math.Abs(k["E"]) * CE * Math.Max(0, m.Day["Y1"].S.Tepki.TryGetValue(d, out var r1) ? r1.Rz / 1.4 : 0) + AlinRuzgariMesnet() * (k["W2"] > 0 ? k["W2"] : 0);
                        Taban.Add(new TabanKuvvet(m.Ad, k.Ad, r.Rx, r.Rz, hy, k.Deprem));
                    }
                }
        }

        /// <summary>Uzun doğrultudaki rüzgârın (alın yüzü) bir kemer ayağına düşen payı (kN, karakteristik).</summary>
        public double AlinRuzgariMesnet()
        {
            var o = Geo;
            double alan = 0;
            for (int i = 0; i + 1 < o.Profil.Count; i++) alan += (o.Profil[i + 1].X - o.Profil[i].X) * ((o.Profil[i].Z + o.Profil[i + 1].Z) / 2 + o.Hk / 2);
            if (o.Tur == CatiBicimi.Kirma) alan = o.Lx * (o.F + o.Ze + o.Hk / 2) / 2;
            int n = Math.Max(1, o.KemerY.Count) * 2;
            return Qp * 1.3 * alan / n;
        }

        // ------------------------------------------------------------------ kaplama
        private static readonly double[] RoarkAB = { 1.0, 1.2, 1.4, 1.6, 1.8, 2.0, 3.0, 4.0, 5.0, 100 };
        private static readonly double[] RoarkBeta = { 0.2874, 0.3762, 0.4530, 0.5172, 0.5688, 0.6102, 0.7134, 0.7410, 0.7476, 0.7500 };
        private static readonly double[] RoarkAlfa = { 0.0444, 0.0616, 0.0770, 0.0906, 0.1017, 0.1110, 0.1335, 0.1400, 0.1417, 0.1421 };
        public static (double Beta, double Alfa) Roark(double a, double b)
        {
            double r = Math.Max(a, b) / Math.Min(a, b);
            for (int i = 0; i + 1 < RoarkAB.Length; i++)
                if (r <= RoarkAB[i + 1]) { double t = (r - RoarkAB[i]) / (RoarkAB[i + 1] - RoarkAB[i]); return (RoarkBeta[i] + t * (RoarkBeta[i + 1] - RoarkBeta[i]), RoarkAlfa[i] + t * (RoarkAlfa[i + 1] - RoarkAlfa[i])); }
            return (0.75, 0.1421);
        }

        public double CamFd(string sinif) => sinif == "TVG" ? 70 / 1.5 : 120 / 1.5;

        private void KaplamaKontrol()
        {
            var o = Geo; double a = AsikAciklik, b = PanelB;
            double teta0 = o.Tur == CatiBicimi.Tonoz ? 0 : o.Alfa, cos = Math.Cos(teta0 * Math.PI / 180);
            double muMax = Math.Max(Mu("S", 0.5, teta0), o.Tur == CatiBicimi.Duz ? 0 : Math.Max(Mu("SL", 0.9, teta0), Mu("SR", 0.1, teta0)));
            double g = GKap + GTutucu, s = muMax * Sk * cos * cos, wB = Qp * CpBasinc, wE = Qp * CpEmme;
            double qD = Math.Max(Math.Max(1.2 * g * cos + 1.6 * s, 1.2 * g * cos + 0.5 * s + 1.6 * wB), 1.2 * g * cos + 1.6 * G.BakimYuku * cos * cos);
            double qU = 0.9 * g * cos + 1.6 * wE;                 // emme (negatif)
            double qS = Math.Max(g * cos + s, Math.Max(g * cos + wB, Math.Abs(g * cos + wE)));
            if (Kap.Cam)
            {
                var r = new ElemanSonuc { Ad = "Kaplama camı", Kesit = Kap.Ad, Anahtar = "Cam" };
                double fd = CamFd(Kap.Sinif);
                var (beta, alfa) = Roark(a, b); double kisa = Math.Min(a, b) * 1000, E = 70000;
                double q = Math.Max(qD, Math.Abs(qU)) * 1e-3;    // N/mm²
                // ısıcamda yük paylaşımı rijitlikle (t³), lamine katlar birlikte çalışmaz (ω = 0)
                double tw(double[] l) => Math.Pow(l.Sum(t => t * t * t), 1.0 / 3);
                double dW = tw(Kap.Dis), iW = Kap.Isicam ? tw(Kap.Ic) : 0;
                double pay = Kap.Isicam ? Math.Pow(dW, 3) / (Math.Pow(dW, 3) + Math.Pow(iW, 3)) : 1;
                void Panel(string ad, double[] kat, double p)
                {
                    double tef = tw(kat);
                    foreach (var ti in kat.Distinct())
                    {
                        double tsig = Math.Sqrt(Math.Pow(tef, 3) / ti), sig = beta * q * p * kisa * kisa / (tsig * tsig);
                        r.Kontroller.Add(new Kontrol($"{ad}: gerilme σ = β·q·b²/tef,σ² ≤ fd (tef,σ = {tsig:0.0} mm)", sig, fd, "MPa", qD >= Math.Abs(qU) ? "1,2G + 1,6S" : "0,9G + 1,6W"));
                    }
                    double d = alfa * qS * 1e-3 * p * Math.Pow(kisa, 4) / (E * Math.Pow(tef, 3));
                    r.Kontroller.Add(new Kontrol($"{ad}: sehim (tef,w = {tef:0.0} mm) ≤ b/{G.CamSehim:0}", d, kisa / G.CamSehim, "mm", "servis"));
                    CamSehimMm = Math.Max(CamSehimMm, d);
                }
                Panel(Kap.Isicam ? "Dış cam" : "Cam", Kap.Dis, pay);
                if (Kap.Isicam) Panel("İç lamine cam", Kap.Ic, 1 - pay);
                r.Kontroller.Add(new Kontrol("Yatay / eğik camda alt (iç) cam lamine olmalı (DIN 18008-2)", Kap.Isicam ? (Kap.Ic.Length > 1 ? 0 : 1) : (Kap.Dis.Length > 1 ? 0 : 1), 0.5, "", "—"));
                r.Notlar.Add(FormattableString.Invariant($"Panel {a * 1000:0} × {b * 1000:0} mm, 4 kenar mesnetli (Roark Tablo 11.4, β = {beta:0.000}, α = {alfa:0.000}). Doğrusal levha teorisi; büyük sehim etkisi ihmal (güvenli yönde). Tasarım dayanımı fd = fk/γM = {(Kap.Sinif == "TVG" ? 70 : 120):0}/1,5 = {fd:0.0} MPa."));
                r.Notlar.Add(FormattableString.Invariant($"Tasarım yükü: aşağı {qD:0.00} kN/m², emme {qU:0.00} kN/m²; servis {qS:0.00} kN/m² (kaplama ağırlığı {GKap:0.00} + tutucu {GTutucu:0.00} kN/m²)."));
                if (Kap.Isicam) r.Notlar.Add(FormattableString.Invariant($"Isıcamda yükün {pay * 100:0}%'i dış cama, {(1 - pay) * 100:0}%'i iç lamine cama (eğilme rijitliği oranı) aktarılır; iklim yükleri ihmal edilmiştir."));
                if (o.DikmeSol > 0 || o.AlinVar)
                {
                    double hy = Math.Max(o.DikmeSol, Math.Max(o.DikmeSag, Math.Min(o.AsikAralikMax, o.AlinVar ? o.AlinDikme.Max(d => d.H) : 0)));
                    double ay = o.AlinVar ? Math.Max(o.AlinAralik, a) : a;
                    var (b2, a2) = Roark(ay, hy); double k2 = Math.Min(ay, hy) * 1000, qw = 1.6 * Qp * Math.Max(CpAlinBasinc, -CpAlinEmme) * 1e-3;
                    double tef = tw(Kap.Dis); double ts = Math.Sqrt(Math.Pow(tef, 3) / Kap.Dis.Min());
                    r.Kontroller.Add(new Kontrol($"Düşey yüz camı ({ay * 1000:0} × {hy * 1000:0} mm) rüzgâr gerilmesi", b2 * qw * pay * k2 * k2 / (ts * ts), fd, "MPa", "0,9G + 1,6W"));
                }
                Tumu.Add(r);
            }
            else
            {
                var r = new ElemanSonuc { Ad = "Polikarbon kaplama", Kesit = Kap.Ad, Anahtar = "Cam" };
                double ql = Math.Max(qS, Math.Abs(qU / 1.6));
                double izin = Ara(Kaplamalar.PcYukler, Kap.PcAralik, ql);
                r.Kontroller.Add(new Kontrol(FormattableString.Invariant($"Aşık aralığı ≤ izin verilen aralık (servis yükü {ql:0.00} kN/m², tipik yük tablosu)"), b, izin, "m", "servis"));
                r.Kontroller.Add(new Kontrol("Panel genişliği: kemer aralığı ≤ 1,05 m (panel kenarları kemer üstünde birleşir)", a, Kap.Kalinlik >= 10 && !Kap.Ad.StartsWith("Kompakt") ? 1.05 : 2.05, "m", "—"));
                if (o.Tur == CatiBicimi.Tonoz) r.Kontroller.Add(new Kontrol("Soğuk bükme: kemer yarıçapı R ≥ Rmin (üretici)", Kap.PcRmin, o.R, "m", "—"));
                r.Notlar.Add("Polikarbon izin verilen aralıkları tipik üretici yük tablolarıdır (1,05 m panel, 4 kenar mesnetli, alüminyum H / baskı profilli); seçilen ürünün föyünden teyit edilmelidir.");
                r.Notlar.Add("Isıl genleşme ≈ 3 mm/m (ΔT 50 °C): vida delikleri genişletilmiş, profil içinde boşluk bırakılır; kanallar eğim yönünde, uçlar delikli bant ile kapatılır.");
                Tumu.Add(r);
            }
        }

        private static double Ara(double[] x, double[] y, double v)
        {
            if (v <= x[0]) return y[0];
            for (int i = 0; i + 1 < x.Length; i++) if (v <= x[i + 1]) return y[i] + (y[i + 1] - y[i]) * (v - x[i]) / (x[i + 1] - x[i]);
            return Math.Max(0.3, y[^1] * x[^1] / v);
        }

        // ------------------------------------------------------------------ kemer / mertek
        private double Etkilesim(KesitDayanim kd, double n, double m, double kl, double kly)
        {
            double phiPn = n >= 0 ? 0.9 * kd.Cekme / 1e3 : 0.9 * kd.Basinc(kl * 1000, kly * 1000).Pn / 1e3;
            double pr = Math.Abs(n), mc = 0.9 * kd.Mnx / 1e6;
            if (n < 0)
            {
                double pe = Math.PI * Math.PI * Celik.E * kd.K.Ix / Math.Pow(kl * 1000, 2) / 1e3;
                m /= Math.Max(0.2, 1 - pr / pe);
            }
            double r = pr / phiPn;
            return r >= 0.2 ? r + 8.0 / 9 * Math.Abs(m) / mc : r / 2 + Math.Abs(m) / mc;
        }

        private void KemerKontrol()
        {
            foreach (var m in Modeller)
            {
                var k = m.Kosegen ? Km : Kk; var kd = new KesitDayanim(k, Celik);
                var r = new ElemanSonuc { Ad = m.Kosegen ? "Kırma mertekleri (köşegen)" : (Geo.Tur == CatiBicimi.Tonoz ? "Kemer" : "Mertek") + (Modeller.Count > 1 ? " — " + m.Ad.ToLower(new CultureInfo("tr-TR")) : ""), Kesit = k.Ad, Anahtar = m.Kosegen ? "Kirma" : "Kemer" };
                double best = 0, bestV = 0, bestN = 0, bestM = 0; string kb = "—", kv = "—", yer = "";
                foreach (var kb0 in Dayanim)
                {
                    var (s, cf) = m.Day[kb0.Ad];
                    foreach (var e in m.Cati.Concat(m.Dikme))
                    {
                        bool dik = cf.Cubuklar[e].Grup == "D";
                        double kl = dik ? Math.Max(m.KLxDikme, 0.3) : m.KLx, kly = dik ? Math.Max(m.KLxDikme / 2, 0.3) : m.KLy;
                        for (int i = 0; i <= 10; i++)
                        {
                            var (n, v, mm) = cf.Ic(s, e, i / 10.0);
                            double o = Etkilesim(kd, n, mm, kl, kly);
                            if (o > best) { best = o; kb = kb0.Ad; bestN = n; bestM = mm; yer = dik ? "yan dikme" : "kemer"; }
                            if (Math.Abs(v) > bestV) { bestV = Math.Abs(v); kv = kb0.Ad; }
                        }
                    }
                }
                r.Kontroller.Add(new Kontrol($"Eğilme + eksenel kuvvet (ÇYTHYE 11.1, B1 büyütmeli) — {yer}", best, 1, "", kb));
                r.Kontroller.Add(new Kontrol("Kesme Vu ≤ φVn", bestV, 0.9 * kd.Vnx / 1e3, "kN", kv));
                r.Kontroller.Add(new Kontrol(Kap.Cam ? "Cam oturma genişliği: kemer genişliği ≥ 60 mm (2 × 20 mm cam payı + baskı profili vidası)" : "Panel birleşimi: kemer genişliği ≥ 60 mm (alüminyum baskı profili)", 60, k.B, "mm", "—"));
                r.Kontroller.Add(new Kontrol("Et kalınlığı ≥ 3 mm (kaynak, bükme)", 3, k.Tw, "mm", "—"));
                // sehim (servis): tepe düğümünün düşey yer değiştirmesi ve en büyük düğüm sehimi
                double dmax = 0; string ks = "—";
                foreach (var ks0 in Servis)
                {
                    var (s, cf) = m.Srv[ks0.Ad];
                    foreach (var e in m.Cati) foreach (int d in new[] { cf.Cubuklar[e].I, cf.Cubuklar[e].J }) { double w = Math.Abs(s.U[d * 3 + 1]); if (w > dmax) { dmax = w; ks = ks0.Ad; } }
                }
                double sinir = m.Lyatay / G.KemerSehim;
                r.Kontroller.Add(new Kontrol($"Düşey sehim ≤ L/{G.KemerSehim:0}", dmax * 1000, sinir * 1000, "mm", ks));
                if (!m.Kosegen) KemerSehim = Math.Max(KemerSehim, dmax * 1000);
                r.D["N"] = bestN; r.D["M"] = bestM; r.D["KLx"] = m.KLx; r.D["KLy"] = m.KLy; r.D["phiMn"] = 0.9 * kd.Mnx / 1e6; r.D["phiPn"] = 0.9 * kd.Basinc(m.KLx * 1000, m.KLy * 1000).Pn / 1e3;
                r.Notlar.Add(FormattableString.Invariant($"Düzlem çerçeve (rijitlik yöntemi), ayaklar mafsallı{(Geo.Tur == CatiBicimi.Duz && !m.Kosegen ? ", sağ (yüksek) ayak oval delikli kayıcı (itki yok)" : G.Gergi && !m.Kosegen ? ", sağ ayak kayıcı + gergi (gergi basınca düşerse iki ayak sabit)" : "")}. Düzlem içi burkulma boyu KLx = {m.KLx:0.00} m{(Geo.Tur == CatiBicimi.Duz ? " (açıklık)" : " (0,6 × gelişim boyu, iki mafsallı kemer)")}, düzlem dışı KLy = {m.KLy:0.00} m (aşık aralığı). Kesit sınıfı: {kd.Sinif}."));
                Tumu.Add(r);
            }
        }

        // ------------------------------------------------------------------ aşık
        private void AsikKontrol()
        {
            var o = Geo; var kd = new KesitDayanim(Ak, Celik);
            double L = AsikAciklik, gs = Ak.G * 9.81e-3 * 1.1;
            var r = new ElemanSonuc { Ad = "Aşık", Kesit = Ak.Ad, Anahtar = "Asik" };
            double best = 0, bestMn = 0, bestMt = 0, dmax = 0; string kb = "—", yer = "";
            var pr = o.Profil;
            for (int i = 0; i < pr.Count; i++)
            {
                if (!pr[i].Asik) continue;
                double sl = i > 0 ? Math.Sqrt(Math.Pow(pr[i].X - pr[i - 1].X, 2) + Math.Pow(pr[i].Z - pr[i - 1].Z, 2)) : 0;
                double sr = i + 1 < pr.Count ? Math.Sqrt(Math.Pow(pr[i + 1].X - pr[i].X, 2) + Math.Pow(pr[i + 1].Z - pr[i].Z, 2)) : 0;
                double bt = (sl + sr) / 2;
                double tl = i > 0 ? Math.Atan2(pr[i].Z - pr[i - 1].Z, pr[i].X - pr[i - 1].X) : 0, tr = i + 1 < pr.Count ? Math.Atan2(pr[i + 1].Z - pr[i].Z, pr[i + 1].X - pr[i].X) : tl;
                if (i == 0) tl = tr;
                double t = (tl + tr) / 2, c = Math.Cos(t), s = Math.Abs(Math.Sin(t)), u = pr[i].X / o.Lx, teta = t * 180 / Math.PI;
                foreach (var k in Dayanim)
                {
                    double gv = k["G"] * (GKap + GTutucu) * bt + k["G"] * gs;                 // düşey (birim boy)
                    double sv = 0; foreach (var st in new[] { "S", "SL", "SR" }) sv += k[st] * Mu(st, u, teta) * Sk * bt * c;
                    sv += k["Q"] * G.BakimYuku * bt * c;
                    double wn = 0; foreach (var wt in new[] { "W1L", "W1R", "W2", "W3L", "W3R" }) if (k[wt] != 0) { bool dx = wt.EndsWith("R"); wn += k[wt] * Qp * CpNet(wt[..2], dx ? 1 - u : u, false, true) * bt; }
                    double ex = k["E"] * CE * (gv / Math.Max(k["G"], 0.1));
                    double qn = (gv + sv) * c + wn + Math.Abs(ex) * s, qt = (gv + sv) * s + Math.Abs(ex) * c;
                    double mn = qn * L * L / 8, mt = qt * L * L / 8;
                    double oran = Math.Abs(mn) / (0.9 * kd.Mnx / 1e6) + Math.Abs(mt) / (0.9 * kd.Mny / 1e6);
                    if (oran > best) { best = oran; kb = k.Ad; bestMn = mn; bestMt = mt; yer = $"{i}. düğüm (eğim {Math.Abs(teta):0}°)"; }
                }
                foreach (var k in Servis)
                {
                    double q = 0;
                    q += k["G"] * ((GKap + GTutucu) * bt + gs) * c;
                    foreach (var st in new[] { "S", "SL", "SR" }) q += k[st] * Mu(st, u, teta) * Sk * bt * c * c;
                    foreach (var wt in new[] { "W1L", "W1R", "W2", "W3L", "W3R" }) if (k[wt] != 0) { bool dx = wt.EndsWith("R"); q += k[wt] * Qp * CpNet(wt[..2], dx ? 1 - u : u, false, true) * bt; }
                    double d = 5 * Math.Abs(q) * Math.Pow(L, 4) / (384 * Celik.E * 1e3 * Ak.Ix * 1e-12) * 1000;
                    dmax = Math.Max(dmax, d);
                }
            }
            if (o.Tur == CatiBicimi.Kirma) r.Notlar.Add("Kırmada aşıklar her saçak uzaklığında yatay halka oluşturur: uzun kenarlarda çerçeve / kısa mertekler, kısa kenarlarda kısa mertekler arasında açıklık geçer.");
            r.Kontroller.Add(new Kontrol($"Çift eksenli eğilme Mn/φMnx + Mt/φMny ≤ 1 (basit kiriş, L = {L:0.00} m) — {yer}", best, 1, "", kb));
            r.Kontroller.Add(new Kontrol($"Yüzeye dik sehim ≤ L/{G.AsikSehim:0}", dmax, L * 1000 / G.AsikSehim, "mm", "servis"));
            r.Kontroller.Add(new Kontrol(Kap.Cam ? "Cam oturma genişliği: aşık genişliği ≥ 50 mm (2 × cam payı + conta)" : "Panel oturma genişliği: aşık genişliği ≥ 40 mm", Kap.Cam ? 50 : 40, Ak.B, "mm", "—"));
            AsikSehimMm = dmax;
            r.D["L"] = L; r.D["Mn"] = bestMn; r.D["Mt"] = bestMt; r.D["phiMnx"] = 0.9 * kd.Mnx / 1e6; r.D["phiMny"] = 0.9 * kd.Mny / 1e6;
            r.Notlar.Add("Aşık kemerler arasında, üst yüzü kemer üstüyle aynı hizada, iki ucundan çevre köşe kaynağıyla bağlı (hesapta basit mesnetli). Güçlü ekseni kaplamaya dik.");
            Tumu.Add(r);
        }

        // ------------------------------------------------------------------ kırma mertekleri ve kısa mertekler
        private void KirmaKontrol()
        {
            var o = Geo; double alfa = o.Alfa * Math.PI / 180;
            double qPlan(Komb k)
            {
                double q = k["G"] * (GAlan / Math.Cos(alfa));
                foreach (var st in new[] { "S", "SL", "SR" }) q += k[st] * (st == "S" ? Mu("S", 0.5, o.Alfa) : Mu1) * Sk;
                q += k["Q"] * G.BakimYuku;
                foreach (var wt in new[] { "W1L", "W1R", "W2", "W3L", "W3R" }) if (k[wt] != 0) { double c1 = CpNet(wt[..2], 0.25, false, true), c2 = CpNet(wt[..2], 0.75, false, true); q += k[wt] * Qp * (wt.StartsWith("W1") ? Math.Max(c1, c2) : Math.Min(c1, c2)); }
                return q;
            }
            if (!o.Piramit)
            {
                var kd = new KesitDayanim(Km, Celik);
                double lh = o.Lh, ls = Math.Sqrt(lh * lh + o.F * o.F), ah = Math.Atan2(o.F, lh), gs = Km.G * 9.81e-3 * 1.1;
                var r = new ElemanSonuc { Ad = "Kırma (köşe) merteği", Kesit = Km.Ad, Anahtar = "Kirma" };
                double best = 0; string kb = "—"; double bM = 0, bN = 0;
                foreach (var k in Dayanim)
                {
                    double q = qPlan(k), w0 = q * lh / 2;
                    double mM = w0 * lh * lh / (9 * Math.Sqrt(3)) + k["G"] * gs * ls * lh / 8;
                    double ralt = q * lh * lh / 12 + k["G"] * gs * ls / 2, n = -Math.Abs(ralt) * Math.Sin(ah);
                    double oo = Etkilesim(kd, n, mM, ls, o.KisaMertekAralik * Math.Sqrt(2));
                    if (oo > best) { best = oo; kb = k.Ad; bM = mM; bN = n; }
                }
                double qs = Servis.Max(k => Math.Abs(qPlan(k)));
                double dd = 0.01304 * qs * lh / 2 * Math.Pow(lh, 4) / (Celik.E * 1e3 * Km.Ix * 1e-12) * 1000;
                r.Kontroller.Add(new Kontrol("Eğilme + eksenel kuvvet (üçgen yük, basit kiriş)", best, 1, "", kb));
                r.Kontroller.Add(new Kontrol($"Sehim ≤ L/{G.KemerSehim:0}", dd, ls * 1000 / G.KemerSehim, "mm", "servis"));
                r.D["M"] = bM; r.D["N"] = bN; r.D["L"] = ls;
                r.Notlar.Add(FormattableString.Invariant($"Köşeden mahya ucuna, yatay boy {lh:0.00} m, eğim {ah * 180 / Math.PI:0.0}°. Kısa merteklerin üst tepkileri iki yandan doğrusal artan yük w(t) = q·t/2 oluşturur; üst ucu uç çerçeve tepesine oturur (tepkisi q·Lx²/6, iki mertek)."));
                Tumu.Add(r);
            }
            // en uzun kısa mertek (orta mertek): çevre kirişi ile kırma merteği / mahya ucu arası basit kiriş
            {
                var kd = new KesitDayanim(Kk, Celik);
                double run = o.Lx / 2, ls = run / Math.Cos(alfa), a = o.KisaMertekAralik, gs = Kk.G * 9.81e-3 * 1.1;
                var r = new ElemanSonuc { Ad = "Kısa mertekler (en uzunu)", Kesit = Kk.Ad, Anahtar = "KisaMertek" };
                double best = 0; string kb = "—";
                foreach (var k in Dayanim)
                {
                    double q = qPlan(k) * a, m = q * run * run / 8 + k["G"] * gs * ls * run / 8;
                    double oo = Etkilesim(kd, 0, m, ls, PanelB);
                    if (oo > best) { best = oo; kb = k.Ad; }
                }
                double qs = Servis.Max(k => Math.Abs(qPlan(k))) * a;
                double d = 5 * qs * Math.Pow(run, 4) / (384 * Celik.E * 1e3 * Kk.Ix * 1e-12) * 1000;
                r.Kontroller.Add(new Kontrol($"Eğilme (basit kiriş, yatay boy {run:0.00} m, aralık {a:0.00} m)", best, 1, "", kb));
                r.Kontroller.Add(new Kontrol(Kap.Cam ? "Cam oturma genişliği: mertek genişliği ≥ 60 mm" : "Panel birleşimi: mertek genişliği ≥ 60 mm", 60, Kk.B, "mm", "—"));
                r.Kontroller.Add(new Kontrol($"Sehim ≤ L/{G.KemerSehim:0}", d, ls * 1000 / G.KemerSehim, "mm", "servis"));
                Tumu.Add(r);
            }
        }

        // ------------------------------------------------------------------ alın dikmeleri ve kayıtları
        private void AlinKontrol()
        {
            var o = Geo; var kd = new KesitDayanim(Ad, Celik);
            double h = o.AlinDikme.Max(d => d.H), a = o.AlinAralik, gs = Ad.G * 9.81e-3 * 1.1;
            double cp = Math.Max(CpAlinBasinc, -CpAlinEmme);
            var r = new ElemanSonuc { Ad = "Alın yüzü dikmesi", Kesit = Ad.Ad, Anahtar = "Alin" };
            double w = 1.6 * Qp * cp * a, m = w * h * h / 8, n = 1.2 * (GKap * a * h + gs * h);
            r.Kontroller.Add(new Kontrol($"Eğilme + eksenel (rüzgâr, basit kiriş h = {h:0.00} m)", Etkilesim(kd, -n, m, h, h), 1, "", "1,2G + 1,6W"));
            double d = 5 * Qp * cp * a * Math.Pow(h, 4) / (384 * Celik.E * 1e3 * Ad.Ix * 1e-12) * 1000;
            r.Kontroller.Add(new Kontrol("Sehim ≤ h/200", d, h * 1000 / 200, "mm", "G + W"));
            r.Kontroller.Add(new Kontrol("Kaplama oturma genişliği: dikme genişliği ≥ 50 mm", 50, Ad.B, "mm", "—"));
            r.Notlar.Add(FormattableString.Invariant($"Alın (uç) kemeri ile çevre kirişi arasında, aralık {a:0.00} m; net basınç katsayısı ±{cp:0.0} (düşey yüz D / A bölgesi + iç basınç). Üst tepkisi uç kemere düzlem dışı etkir, uç kemer aşıklarla tutulur."));
            Tumu.Add(r);
            if (o.AlinKayit.Count > 0)
            {
                var ka = new KesitDayanim(Ak, Celik);
                double b = o.AsikAralikMax, wk = 1.6 * Qp * cp * b, mk = wk * a * a / 8, mg = 1.2 * (GKap * b + Ak.G * 9.81e-3) * a * a / 8;
                var rk = new ElemanSonuc { Ad = "Alın yüzü yatay kaydı", Kesit = Ak.Ad, Anahtar = "AlinKayit" };
                rk.Kontroller.Add(new Kontrol($"Çift eksenli eğilme (rüzgâr güçlü, cam ağırlığı zayıf eksen; L = {a:0.00} m)", mk / (0.9 * ka.Mnx / 1e6) + mg / (0.9 * ka.Mny / 1e6), 1, "", "1,2G + 1,6W"));
                Tumu.Add(rk);
            }
        }

        // ------------------------------------------------------------------ mesnet: taban levhası doğrudan döşemeye / parapete
        /// <summary>Ankraj ekseninden galeri boşluğu kenarına (iç) ve dış tarafa beton kenar uzaklığı (mm), beton derinliği (mm).</summary>
        public double CIc => G.ParapetVar ? G.ParapetKalinlik * 1000 / 2 : G.DosemeTasma * 1000;
        public double CDis => G.ParapetVar ? G.ParapetKalinlik * 1000 / 2 : 1e4;
        public double Ha => G.ParapetVar ? G.ParapetYukseklik * 1000 : G.DosemeKalinlik * 1000;
        /// <summary>Taban levhası: x (kemer düzleminde) × y (uzun doğrultu) × t, mm.</summary>
        public double LevhaX, LevhaY, LevhaT, LevhaTGerekli, LevhaEa, AyakIz, UcS, UcYA; public bool KusAgzi;
        public double ADikmeKiris; public bool DikmeKirisTam;

        private void LevhaOlcu(AnkrajDuzeni z)
        {
            var o = Geo;
            double sin = o.DikmeSol > 0 ? 1 : Math.Max(0.5, Math.Abs(Math.Sin(Math.Atan2(o.Profil[1].Z - o.Profil[0].Z, o.Profil[1].X - o.Profil[0].X))));
            AyakIz = Math.Min(Kk.H / sin, 2 * Kk.H);
            LevhaX = Math.Ceiling((AyakIz + 20) / 10) * 10;
            KusAgzi = false;
            if (G.ParapetVar)
            {
                double xmax = Math.Floor((G.ParapetKalinlik * 1000 - 30) / 10) * 10;
                if (LevhaX > xmax) { LevhaX = xmax; if (AyakIz > xmax - 10) { AyakIz = xmax - 10; KusAgzi = true; } }
            }
            LevhaEa = Math.Max(35, Math.Ceiling(2 * z.D / 5) * 5);
            LevhaY = z.S + 2 * LevhaEa;
            UcS = Math.Ceiling(Math.Max(6 * z.D, 60) / 10) * 10; UcYA = Math.Ceiling((Kk.B / 2 + AnkrajVidaDetayi.Somun(z.D).S / 2 + 10) / 5) * 5;
            LevhaT = G.LevhaT;
        }

        private void LevhaKontrol()
        {
            var z = Duzen; var r = new ElemanSonuc { Ad = (Geo.DikmeSol > 0 ? "Dikme" : "Kemer") + " ayağı taban levhası", Kesit = FormattableString.Invariant($"PL{LevhaX:0}×{LevhaY:0}×{LevhaT:0}"), Anahtar = "Levha" };
            var an = Tumu.First(e => e.Anahtar == "Ankraj");
            double t1 = an.D["T"], e = Math.Max(5, z.S / 2 - Kk.B / 2), mu = t1 * 1e3 * e / LevhaX;   // N·mm/mm
            LevhaTGerekli = Math.Sqrt(4 * mu / (0.9 * Celik.Fy));
            r.Kontroller.Add(new Kontrol(FormattableString.Invariant($"Ankraj çekmesiyle levha eğilmesi (kol {e:0} mm) Mu ≤ φ·Fy·t²/4"), mu, 0.9 * Celik.Fy * LevhaT * LevhaT / 4, "N·mm/mm", an.Kontroller[0].Kombinasyon));
            double vmax = Taban.Count > 0 ? Taban.Max(q => Math.Max(0, q.V)) : 0;
            r.Kontroller.Add(new Kontrol("Levha altı beton basıncı ≤ φ·0,85·fc (φ = 0,65)", vmax * 1e3 / (LevhaX * LevhaY), 0.65 * 0.85 * Fck, "MPa", "zarf"));
            r.Kontroller.Add(new Kontrol("Ayak izi levhaya sığar (dikme / kemer kesiti kaynak payıyla)", AyakIz, LevhaX, "mm", "—"));
            if (KusAgzi) { r.Kontroller.Add(new Kontrol("Kuş ağzı oturma boyu ≥ kemer genişliği", Kk.B, AyakIz, "mm", "—")); r.Notlar.Add(FormattableString.Invariant($"Kemer ucu parapete sığmak için kuş ağzı kesilir: {AyakIz:0} mm yatay oturma + dış uçta düşey kesim; düşey kesit kapak levhasıyla kapatılır.")); }
            r.Kontroller.Add(new Kontrol("Levha kalınlığı ≥ 10 mm ve ≥ dikme eti", Math.Max(10, Kk.Tw), LevhaT, "mm", "—"));
            if (G.ParapetVar) r.Kontroller.Add(new Kontrol("Levha parapete sığar (x boyu + 2 × 15 mm ≤ parapet kalınlığı)", LevhaX + 30, G.ParapetKalinlik * 1000, "mm", "—"));
            else
            {
                r.Kontroller.Add(new Kontrol("Levha döşeme kenarından taşmaz (x/2 ≤ kenar uzaklığı − 15 mm)", LevhaX / 2, CIc - 15, "mm", "—"));
                double d6 = G.Kimyasal ? 6 * z.D : Math.Max(3 * z.D, 50);
                r.Kontroller.Add(new Kontrol(FormattableString.Invariant($"Uç kemer ayağı (aks hizasında, köşe): ankrajlar dışta, iç kenara uzaklık ≥ {d6:0} mm"), d6, CIc - UcS / 2, "mm", "—"));
                r.Notlar.Add(FormattableString.Invariant($"Uç (alın) kemerlerin ayakları da aks hizasındadır; burada döşeme kenarı iki yanda olduğundan levha dışa doğru uzatılır, iki ankraj dikmenin dış yanında {UcYA:0} mm uzakta, aralarında {UcS:0} mm."));
            }
            r.Notlar.Add(FormattableString.Invariant($"Levha altına 10–20 mm rötresiz harç; iki ankraj levha ekseninde, {(Geo.DikmeSol > 0 ? "dikmenin" : "kemerin")} iki yanında (aralık {z.S:0} mm). Gerekli kalınlık {LevhaTGerekli:0.0} mm."));
            Tumu.Add(r);
        }

        // ------------------------------------------------------------------ kaynaklar
        public static double KaynakA(double t1, double t2) { double tmin = Math.Min(t1, t2), a = Math.Floor(0.7 * tmin * 2) / 2; return Math.Max(3, Math.Min(a, tmin)); }

        private void KaynakKontrol()
        {
            double phiF = 0.75 * 0.6 * Fexx;
            bool dik = Geo.DikmeSol > 0 || Geo.DikmeSag > 0;
            {
                AKemer = KaynakA(Kk.Tw, G.LevhaT);
                double lw = 2 * (Kk.H + Kk.B), best = 0; string kb = "—";
                foreach (var q in Taban) { double f = Math.Sqrt(q.V * q.V + q.H * q.H + q.Hy * q.Hy) * 1e3 / lw; if (f > best) { best = f; kb = q.Komb; } }
                var r = new ElemanSonuc { Ad = (dik ? "Dikme" : "Kemer") + " ayağı – taban levhası kaynağı", Kesit = FormattableString.Invariant($"çevre köşe kaynağı a{AKemer:0.#}"), Anahtar = "KaynakK" };
                r.Kontroller.Add(new Kontrol("Kaynak bileşke gerilmesi ≤ φ·0,6·FEXX·a", best, phiF * AKemer, "N/mm", kb));
                r.Notlar.Add("Ayak taban levhasına çevresinden köşe kaynağıyla bağlanır; hesapta mafsal kabul edilmiştir (moment kaynağa verilmez).");
                Tumu.Add(r);
            }
            if (dik)
            {
                // dikme üst ucu kiriş alt yüzüne: çevre kaynağı çerçeve köşe momentini aktarır (rijit köşe kabulü)
                double h = Kk.H, b = Kk.B, aw = 2 * (h + b), sw = h * b + h * h / 3, best = 0; string kb = "—";
                foreach (var m in Modeller.Where(q => !q.Kosegen))
                    foreach (var k in Dayanim)
                    {
                        var (s, cf) = m.Day[k.Ad];
                        foreach (var e in m.Dikme)
                        {
                            bool sol = cf.Dugum[cf.Cubuklar[e].J].Z > cf.Dugum[cf.Cubuklar[e].I].Z;
                            var (n, v, mm) = cf.Ic(s, e, sol ? 1 : 0);
                            double f = Math.Sqrt(Math.Pow(Math.Abs(n) * 1e3 / aw + Math.Abs(mm) * 1e6 / sw, 2) + Math.Pow(v * 1e3 / aw, 2));
                            if (f > best) { best = f; kb = k.Ad; }
                        }
                    }
                double aGer = best / phiF; ADikmeKiris = Math.Max(KaynakA(Kk.Tw, Kk.Tw), Math.Ceiling(aGer * 2) / 2);
                DikmeKirisTam = ADikmeKiris > Kk.Tw;
                if (DikmeKirisTam) ADikmeKiris = Kk.Tw;
                var r = new ElemanSonuc { Ad = "Dikme – kiriş birleşimi kaynağı", Kesit = DikmeKirisTam ? "tam nüfuziyetli küt kaynak (dikme ucu pahlı)" : FormattableString.Invariant($"çevre köşe kaynağı a{ADikmeKiris:0.#}"), Anahtar = "KaynakD" };
                if (!DikmeKirisTam) r.Kontroller.Add(new Kontrol("Kaynak bileşke gerilmesi (N, M, V; doğrusal kaynak kesiti) ≤ φ·0,6·FEXX·a", best, phiF * ADikmeKiris, "N/mm", kb));
                else
                {
                    var kem = Tumu.First(x => x.Anahtar == "Kemer");
                    r.Kontroller.Add(new Kontrol("Tam nüfuziyetli küt kaynak: dayanım dikme kesitine eşit (ÇYTHYE 13.2.1) — dikme / kiriş etkileşim oranı", kem.Kontroller[0].Istem, 1, "", kem.Kontroller[0].Kombinasyon));
                    r.Notlar.Add(FormattableString.Invariant($"Köşe kaynağı için a = {aGer:0.0} mm gerekir (et {Kk.Tw:0} mm): dikme ucu 45° pahlanır."));
                }
                r.Notlar.Add("Kiriş dikmenin üstünden kesintisiz geçer, dikme üst ucu kiriş alt yüzüne oturur ve çevresinden kaynaklanır. Kiriş içinde dikme yan yüzleri hizasında iki berkitme levhası (t = kiriş eti, en az 6 mm) bulunur; kiriş ucu dikme dış yüzünden en az " + FormattableString.Invariant($"{G.KirisTasma * 1000:0}") + " mm taşar ve kapak levhasıyla kapatılır.");
                Tumu.Add(r);
            }
            {
                AAsik = KaynakA(Ak.Tw, Kk.Tw);
                double lw = 2 * (Ak.H + Ak.B), L = AsikAciklik;
                var asik = Tumu.First(e => e.Anahtar == "Asik");
                double mn = Math.Abs(asik.D["Mn"]), mt = Math.Abs(asik.D["Mt"]);
                double v = Math.Sqrt(Math.Pow(mn * 8 / (L * L) * L / 2, 2) + Math.Pow(mt * 8 / (L * L) * L / 2, 2));
                var r = new ElemanSonuc { Ad = "Aşık – kemer kaynağı", Kesit = FormattableString.Invariant($"çevre köşe kaynağı a{AAsik:0.#}"), Anahtar = "KaynakA" };
                r.Kontroller.Add(new Kontrol("Kaynak kesme gerilmesi V/lw ≤ φ·0,6·FEXX·a", v * 1e3 / lw, phiF * AAsik, "N/mm", "zarf"));
                Tumu.Add(r);
            }
        }

        // ------------------------------------------------------------------ ankraj (ayak başına 2 adet, levha ekseninde)
        private static readonly double[] Caplar = { 10, 12, 16, 20 };

        public AnkrajDuzeni DuzenYap(double d, double hef)
        {
            double s = Math.Max(Math.Max(6 * d, Kk.B + 2 * (AnkrajVidaDetayi.Somun(d).S / 2 + 10)), 100);
            return new AnkrajDuzeni(d, hef, Math.Ceiling(s / 10) * 10, 2);
        }

        private void AnkrajKontrol()
        {
            double hMax = Math.Max(Ha - 50, 60);
            if (G.AnkrajOto)
            {
                ElemanSonuc son = null; AnkrajDuzeni sec = null;
                foreach (var d in Caplar)
                {
                    foreach (var hef in (G.Kimyasal ? new[] { 8 * d, 10 * d, 12 * d, 15 * d } : new[] { Math.Max(12 * d, 150) }).Select(x => Math.Min(Math.Ceiling(x / 10) * 10, hMax)).Distinct())
                    {
                        var z = DuzenYap(d, hef); var r = Ankraj(z);
                        if (r.Yeterli) { son = r; sec = z; break; }
                        if (son == null || r.Oran < son.Oran) { son = r; sec = z; }
                    }
                    if (son != null && son.Yeterli) break;
                }
                Duzen = sec; Tumu.Add(son);
            }
            else
            {
                double d = double.Parse(G.AnkrajCap, Inv);
                Duzen = DuzenYap(d, G.Hef > 0 ? G.Hef : Math.Min(Math.Ceiling(10 * d / 10) * 10, hMax));
                Tumu.Add(Ankraj(Duzen));
            }
            LevhaOlcu(Duzen);
            LevhaKontrol();
        }

        private ElemanSonuc Ankraj(AnkrajDuzeni z)
        {
            bool kim = G.Kimyasal; string yer = G.ParapetVar ? "parapet" : "döşeme";
            var s = new ElemanSonuc { Ad = (kim ? "Kimyasal ankraj" : "Gömülü ankraj") + (Geo.DikmeSol > 0 ? " (dikme ayağı)" : " (kemer ayağı)"), Kesit = z.Tanim + (kim ? ", " + KimyasalHarclar.Bul(G.KimyasalHarc).Ad.ToLower(new CultureInfo("tr-TR")) : ""), Anahtar = "Ankraj" };
            double d = z.D, ab = Math.PI * d * d / 4, ase = 0.78 * ab, futa = Math.Min(FubAnkraj, 860), fck = Fck, hef = z.Hef, tau = KimyasalHarclar.Bul(G.KimyasalHarc).Tau;
            double phiNs = 0.75 * ase * futa / 1e3, phiVs = 0.65 * 0.6 * ase * futa / 1e3;
            double c1 = CIc, c2 = CDis, ha = Ha, sp = z.S, n = z.Adet;
            double kc = kim ? 7 : 10, c15 = 1.5 * hef;
            double nb = (hef <= 280 ? kc * Math.Sqrt(fck) * Math.Pow(hef, 1.5) : 3.9 * Math.Sqrt(fck) * Math.Pow(hef, 5.0 / 3)) / 1e3;
            double anc = (Math.Min(c15, c1) + Math.Min(c15, c2)) * (2 * c15 + sp), anco = 9 * hef * hef;
            double cmin = Math.Min(c1, c2), psiEd = cmin < c15 ? 0.7 + 0.3 * cmin / c15 : 1, ncbg = Math.Min(anc / anco, n) * psiEd * nb;
            double cNa = 10 * d * Math.Sqrt(tau / 7.6), nba = tau * Math.PI * d * hef / 1e3;
            double ana = (Math.Min(cNa, c1) + Math.Min(cNa, c2)) * (2 * cNa + sp), anao = 4 * cNa * cNa, psiNa = cmin < cNa ? 0.7 + 0.3 * cmin / cNa : 1, nag = Math.Min(ana / anao, n) * psiNa * nba;
            double le = Math.Min(hef, 8 * d);
            double vb = Math.Min(0.6 * Math.Pow(le / d, 0.2) * Math.Sqrt(d) * Math.Sqrt(fck) * Math.Pow(c1, 1.5), 3.7 * Math.Sqrt(fck) * Math.Pow(c1, 1.5)) / 1e3;
            double avc = (2 * 1.5 * c1 + sp) * Math.Min(1.5 * c1, ha), avco = 4.5 * c1 * c1, psiH = Math.Max(1, Math.Sqrt(1.5 * c1 / ha));
            double vcbg = Math.Min(avc / avco, n) * psiH * vb;
            double vcp = (hef >= 65 ? 2 : 1) * (kim ? Math.Min(ncbg, nag) : ncbg);
            double tMax = 0, vMax = 0, oSt = 0, oK = 0, oA = 0, oV = 0, oP = 0, oE = 0; string kT = "—", kV = "—", kS = "—", kK = "—", kA = "—", kVv = "—", kP = "—", kE = "—";
            foreach (var q in Taban)
            {
                // ayak mafsallı: çekme yalnız emmeden (V < 0), kesme H ve uzun doğrultu payı
                double tg = Math.Max(0, -q.V), vg = Math.Sqrt(q.H * q.H + q.Hy * q.Hy);
                double t1 = tg / n, v1 = vg / n;
                if (t1 > tMax) { tMax = t1; kT = q.Komb; }
                if (v1 > vMax) { vMax = v1; kV = q.Komb; }
                double o = Math.Pow(t1 / phiNs, 5.0 / 3) + Math.Pow(v1 / phiVs, 5.0 / 3); if (o > oSt) { oSt = o; kS = q.Komb; }
                double ds = q.Deprem ? 0.75 : 1;
                double ok = tg / (0.65 * ds * ncbg), oa = kim ? tg / (0.65 * ds * nag) : 0;
                if (ok > oK) { oK = ok; kK = q.Komb; }
                if (oa > oA) { oA = oa; kA = q.Komb; }
                double rv = Math.Abs(q.H) / (0.70 * vcbg); if (rv > oV) { oV = rv; kVv = q.Komb; }
                double rp = vg / (0.70 * vcp); if (rp > oP) { oP = rp; kP = q.Komb; }
                double on = Math.Max(ok, oa), ov = Math.Max(rv, rp), et = on <= 0.2 || ov <= 0.2 ? Math.Max(on, ov) : (on + ov) / 1.2;
                if (et > oE) { oE = et; kE = q.Komb; }
            }
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme Nua ≤ φ·Ase·futa (ACI 17.6.1)", tMax, phiNs, "kN", kT));
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – kesme Vua ≤ φ·0,6·Ase·futa (ACI 17.7.1)", vMax, phiVs, "kN", kV));
            s.Kontroller.Add(new Kontrol("Ankraj çeliği – çekme + kesme etkileşimi", oSt, 1, "", kS));
            s.Kontroller.Add(new Kontrol($"Beton koni kopması ΣN ≤ φNcbg ({yer} kenarı etkili)", oK, 1, "", kK));
            if (kim) s.Kontroller.Add(new Kontrol("Aderans ΣN ≤ φNag (ACI 17.6.5)", oA, 1, "", kA));
            s.Kontroller.Add(new Kontrol($"{(G.ParapetVar ? "Parapet yüzüne" : "Galeri boşluğu kenarına")} doğru kesme kopması (ACI 17.7.2)", oV, 1, "", kVv));
            s.Kontroller.Add(new Kontrol("Kaldıraçlı kopma (ACI 17.7.3)", oP, 1, "", kP));
            s.Kontroller.Add(new Kontrol("Beton çekme + kesme etkileşimi (ACI 17.8)", oE, 1, "", kE));
            s.Kontroller.Add(new Kontrol(kim ? $"{(G.ParapetVar ? "Parapet yüzüne" : "Döşeme kenarına")} uzaklık c ≥ 6d (ACI 17.9.2)" : "Kenar uzaklığı c ≥ max(3d; 50 mm)", kim ? 6 * d : Math.Max(3 * d, 50), c1, "mm", "—"));
            s.Kontroller.Add(new Kontrol($"Gömme derinliği ≤ {(G.ParapetVar ? "parapet yüksekliği" : "döşeme kalınlığı")} − 50 mm", hef, ha - 50, "mm", "—"));
            s.Notlar.Add(FormattableString.Invariant($"Her ayakta {n:0} ankraj taban levhası ekseninde, ayağın iki yanında; {(G.ParapetVar ? $"parapet ortası, iki yüze {c1:0} mm" : $"galeri boşluğu kenarına {c1:0} mm (döşeme kenarı aksın {G.DosemeTasma * 1000:0} mm içinde)")}. Ayak mafsallı: çekme emmeden, kesme itki ve uzun doğrultu kuvvetlerinden. Deprem kombinasyonlarında beton dayanımları 0,75 ile azaltılmıştır; çatlamış beton."));
            s.D["Ncbg"] = ncbg; s.D["Nag"] = nag; s.D["Vcbg"] = vcbg; s.D["Vcp"] = vcp; s.D["T"] = tMax; s.D["V"] = vMax; s.D["c1"] = c1;
            return s;
        }


        // ------------------------------------------------------------------ gergi
        private void GergiKontrol()
        {
            double d = double.Parse(G.GergiCap, Inv), ab = Math.PI * d * d / 4, fu = 360;
            GergiKuvvet = 0; string kb = "—";
            foreach (var m in Modeller.Where(q => q.GergiNo >= 0))
                foreach (var k in Dayanim)
                {
                    var (s, cf) = m.Day[k.Ad]; if (cf != m.F) continue;
                    double n = -s.Uc[m.GergiNo].Ni; if (n > GergiKuvvet) { GergiKuvvet = n; kb = k.Ad; }
                }
            var r = new ElemanSonuc { Ad = "Gergi çubuğu", Kesit = FormattableString.Invariant($"Ø{d:0} S235 dişli çubuk + gerdirme"), Anahtar = "Gergi" };
            r.Kontroller.Add(new Kontrol("Çekme Tu ≤ φ·0,75·Fu·Ab (dişli, ÇYTHYE 13.3)", GergiKuvvet, 0.75 * 0.75 * fu * ab / 1e3, "kN", kb));
            r.Notlar.Add("Gergi yalnız çekmede çalışır; emme kombinasyonlarında (gergi basınca düşer) itki ve çekme ankrajlarla parapete aktarılmıştır.");
            Tumu.Add(r);
        }

        // ------------------------------------------------------------------ betonarmeye aktarılan yükler
        /// <summary>Ara kemer ayağında karakteristik tepkiler (yük türü başına) ve parapetin metresine düşen değerler.</summary>
        public List<(string Tur, double H, double V, double Hm, double Vm)> KarakteristikTepki()
        {
            var l = new List<(string, double, double, double, double)>();
            var m = Modeller[0]; double a = m.Trib(m.Lyatay / 2);
            foreach (var t in new[] { "G", "S", "SL", "W1L", "W2", "W3L", "E" })
            {
                if (t == "SL" && Geo.Tur == CatiBicimi.Duz) continue;
                var s = m.F.Coz(m.Yuk[t]);
                s.Tepki.TryGetValue(m.Sol, out var r);
                l.Add((t, r.Rx, r.Rz, r.Rx / Math.Max(a, 0.01), r.Rz / Math.Max(a, 0.01)));
            }
            return l;
        }

        // ------------------------------------------------------------------ öneri
        public static IsiklikGirdi Oner(IsiklikGirdi kaynak, out List<string> degisen, bool yalnizYetersiz = false)
        {
            var g = kaynak.Kopya(); var dg = new List<string>(); degisen = dg;
            bool Yeter(IsiklikHesap h, params string[] an) => h.Tumu.Where(e => an.Contains(e.Anahtar)).All(e => e.Yeterli);
            IsiklikHesap Dene(IsiklikGirdi x) { try { return new IsiklikHesap(x); } catch { return null; } }
            var ilk = Dene(g); if (ilk == null) { dg.Add("Hesap kurulamadı (girdileri kontrol edin)."); return g; }
            bool ikinci = false;
            void Ara(string ad, string[] anahtar, IEnumerable<Kesit> aday, Func<IsiklikGirdi, string> oku, Action<IsiklikGirdi, string> ata)
            {
                var h0 = Dene(g); if (h0 == null) return;
                if (!h0.Tumu.Any(e => anahtar.Contains(e.Anahtar))) return;
                if ((yalnizYetersiz || ikinci) && Yeter(h0, anahtar)) return;
                var l = aday.OrderBy(k => k.G).ThenBy(k => k.H).ToList();
                int iyi = -1;
                for (int i = 0; i < l.Count && iyi < 0; i++) { var d = g.Kopya(); ata(d, l[i].Ad); var h = Dene(d); if (h != null && Yeter(h, anahtar)) iyi = i; }
                if (iyi < 0) { dg.Add($"{ad}: listede yeterli kesit yok"); return; }
                string once = oku(g); ata(g, l[iyi].Ad);
                if (once != oku(g)) dg.Add($"{ad}: {once} → {oku(g)}");
            }
            for (int tur = 0; tur < 2; tur++, ikinci = true)
            {
            Ara("Aşık", new[] { "Asik", "KaynakA" }, Kesit.Kutular.Where(k => k.H >= 40 && k.H <= 160 && k.H >= k.B && k.Tw >= 2), x => x.Asik, (x, v) => x.Asik = v);
            Ara("Kemer / mertek", new[] { "Kemer", "KisaMertek", "KaynakK", "KaynakD" }, Kesit.Kutular.Where(k => k.H >= 60 && k.H <= 250 && k.H >= k.B && k.Tw >= 3), x => x.Kemer, (x, v) => x.Kemer = v);
            Ara("Kırma merteği", new[] { "Kirma" }, Kesit.Kutular.Where(k => k.H >= 80 && k.H <= 250 && k.H >= k.B && k.Tw >= 3), x => x.KirmaMertek, (x, v) => x.KirmaMertek = v);
            Ara("Alın dikmesi", new[] { "Alin" }, Kesit.Kutular.Where(k => k.H >= 40 && k.H <= 200 && k.H >= k.B && k.Tw >= 2), x => x.AlinDikme, (x, v) => x.AlinDikme = v);

            foreach (var t in new[] { 10.0, 12, 15, 20, 25, 30 }) { if (ikinci && Dene(g) is { } hl && Yeter(hl, "Levha", "KaynakK")) break; var d = g.Kopya(); d.LevhaT = t; var h = Dene(d); if (h != null && Yeter(h, "Levha", "KaynakK")) { if (Math.Abs(g.LevhaT - t) > 1e-9) dg.Add(FormattableString.Invariant($"Taban levhası: {g.LevhaT:0} → {t:0} mm")); g.LevhaT = t; break; } }
            }
            g.AnkrajOto = true;
            var son = Dene(g); if (son != null && !son.HepsiYeterli) dg.Add("Yetersiz kalan: " + string.Join(", ", son.Tumu.Where(e => !e.Yeterli).Select(e => e.Ad)));
            return g;
        }
    }
}
