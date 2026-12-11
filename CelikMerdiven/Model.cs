using CelikCati;

namespace CelikMerdiven
{
    public enum ElemanTuru { Limon, Sahanlik, Kolon, Basamak }

    /// <summary>Rıht (basamak) çizgisi: çıkış yolunu kestiği yerde bir rıht yüksekliği çıkılır.</summary>
    public sealed class Riht { public int No; public Seg Cizgi; public double S; public int YolParca; }

    /// <summary>Basamak ya da sahanlık yüzeyi (plan çokgeni, üst kotu).</summary>
    public sealed class Bolge
    {
        public int No; public bool Sahanlik; public P2[] Kose; public double Kot; public string Ad = "";
        /// <summary>Betonarme (çelik olmayan) basamak: çelik sisteme yük vermez.</summary>
        public bool Beton;
        public double Alan { get { double a = 0; for (int i = 0; i < Kose.Length; i++) { var p = Kose[i]; var q = Kose[(i + 1) % Kose.Length]; a += p.X * q.Y - q.X * p.Y; } return Math.Abs(a) / 2; } }
        public P2 Merkez => new(Kose.Average(k => k.X), Kose.Average(k => k.Y));
        public bool Icinde(P2 p)
        {
            bool ic = false;
            for (int i = 0, j = Kose.Length - 1; i < Kose.Length; j = i++)
                if ((Kose[i].Y > p.Y) != (Kose[j].Y > p.Y) && p.X < (Kose[j].X - Kose[i].X) * (p.Y - Kose[i].Y) / (Kose[j].Y - Kose[i].Y) + Kose[i].X) ic = !ic;
            return ic;
        }
    }

    /// <summary>Merdiven kolu: art arda gelen paralel rıhtlar.</summary>
    public sealed class Kol
    {
        public int No, IlkRiht, SonRiht;          // rıht sıra numaraları (0 tabanlı)
        public double S0, S1, Z0, Z1, Genislik, BasamakGen;
        public int RihtSayisi => SonRiht - IlkRiht + 1;
        public int BasamakSayisi => SonRiht - IlkRiht;
        public double EgimDerece => Math.Atan2(Z1 - Z0, Math.Max(S1 - S0, 1e-9)) * 180 / Math.PI;
    }

    public sealed class Dugum
    {
        public int No; public P3 P;
        /// <summary>null: serbest; "Döşeme", "Betonarme", "Kolon ayağı".</summary>
        public string Mesnet; public bool Ankastre; public P2 IcYon; public string Ad = "";
        /// <summary>Kolon başı: üst kat kirişinin altına mesnetlenen kolon ucu (ankrajlar kiriş alt yüzünde; aşağı çeken tepki çekme).</summary>
        public bool Tavan;
    }

    public sealed class Eleman
    {
        public int No; public Dugum I, J; public Kesit K; public ElemanTuru Tur; public int Hat = -1, Kolon = -1, Parca; public double L; public double[,] R; public bool Kenar;
        /// <summary>Uç mafsalı (eğilme momenti aktarılmaz): kiriş üstü kolona kesme lamalı bağlanan limonluk kirişi ucu.</summary>
        public bool MafsalI, MafsalJ;
    }

    /// <summary>Kiriş hattı: altlıkta çizilen tek bir kiriş / limon ekseni (kırıklı olabilir).</summary>
    /// <summary>Hattın limonu olduğu kol: ilk / son rıhtın hat üzerindeki konumu ve eğik bölge.</summary>
    public sealed class HatKol
    {
        public Kol K; public double UA, UB, Kosu, W0, W1, ZAlt, ZUst, T0, Egim; public int Yon; public bool KesikBas;
        /// <summary>Limon başında, beton rıhtları karşılayan düşey ayak: ayak ekseninin w konumu (yoksa NaN).</summary>
        public double AyakW = double.NaN; public bool Ayakli => !double.IsNaN(AyakW);
        /// <summary>Betonarme kiriş mesnedinde kiriş üstü hizasında yatay kırım var.</summary>
        public bool Kirim;
        /// <summary>İlk rıhttan çıkış yönünde w uzaklıkta limon üst kotu.</summary>
        public double T(double w) => T0 + w * Egim;
    }

    public sealed class HatBirlesim { public double U; public Hat Ana; public List<Hat> Digerler; public bool Ic; }

    /// <summary>Kiriş hattı: altlıkta çizilen tek bir kiriş / limon ekseni (kırıklı olabilir).</summary>
    public sealed class Hat
    {
        public int No; public string Ad; public Seg Eksen; public double L, H, B; public int KolonSayisi; public MerdivenModel Model;
        /// <summary>Hattın kesiti (genel limon / sahanlık kesiti ya da elemana özel elle kesit).</summary>
        public Kesit K; public bool ElleKesit;
        public List<Eleman> Elemanlar = new(); public List<Dugum> Dugumler = new();
        /// <summary>Ana düğümler (uçlar, birleşimler, kolon / mesnet, kırık noktaları) ve eksen parametreleri.</summary>
        public List<(double T, Dugum D)> Ana = new();
        public List<HatKol> Kollar = new(); public List<HatBirlesim> Birlesimler = new(); public List<double> Kiriklar = new();
        /// <summary>Çizim parçaları (eksen boyunca m): tali kiriş ana kirişin yüzünde biter, ana kiriş uçta diğerini örter.</summary>
        public List<(double U0, double U1)> Parcalar = new();
        /// <summary>Limon başı düşey ayağı: ayak ekseni (u), ayağın iki yüzü (u) ve zemindeki düğüm.</summary>
        public double AyakU = double.NaN, AyakU0, AyakU1; public Dugum AyakDugum; public Eleman AyakEleman;
        public double Boy => Elemanlar.Sum(e => e.L);
        /// <summary>Kat sahanlığında iki ucu farklı kat seviyesine düşen yatay kiriş: üst seviyede sabit kotta; alt uçtaki düğüm komşu katın omurgasına mesnet (KomsuUc: 0 baş, 1 son, −1 yok).</summary>
        public double SabitKot = double.NaN; public int KomsuUc = -1;
        public bool Egimli => Kollar.Count > 0;
        public double YukG, YukQ;      // hatta aktarılan basamak + kaplama + korkuluk ve hareketli yük toplamı (kN)

        /// <summary>Kiriş üst kotu. yan: süreksiz noktada (düşey kesimle başlayan limon) −1 sol, +1 sağ taraf.</summary>
        public double Ust(double u, int yan)
        {
            foreach (var f in Kollar)
            {
                double w = f.Yon * (u - f.UA); int y = yan * f.Yon;
                bool ic = w > f.W0 + 1e-7 && w < f.W1 - 1e-7 || (Math.Abs(w - f.W0) <= 1e-7 && y > 0) || (Math.Abs(w - f.W1) <= 1e-7 && y < 0);
                if (ic) return f.T(w);
                if (w >= f.W1 - 1e-7 && (w <= f.Kosu + 1e-7 || f.Kirim)) return f.ZUst;          // eğik bölge son rıhttan önce bitiyorsa / kiriş üstü kırımı
                if (w >= -1e-7 && w <= f.W0 + 1e-7) return f.Ayakli ? f.T(w) : f.ZAlt;   // eğik bölge ilk rıhttan sonra başlıyorsa (ayaklıda eğim sürer)
            }
            // limonluk kirişi (yanak) üst payı yalnız eğik hatlarda; sahanlık kirişi her iki modda sacın altında (üst = kot − sac)
            double kot = double.IsNaN(SabitKot) ? Model.Kot(Eksen.Nokta(Math.Clamp(u / L, 0, 1))) : SabitKot;
            return kot + (Egimli ? Model.UstOfset : -Model.SacT - Model.KaplamaH - (Model.TekOmurga ? Model.DestekH : 0));
        }

        /// <summary>Sürekli çizim parçaları: düşey kesimle başlayan limonun gerisindeki düz parça ayrılır.</summary>
        public List<(double U0, double U1)> CizimParcalari()
        {
            var r = new List<(double, double)>();
            foreach (var (a, b) in Parcalar)
            {
                var kes = Kollar.Where(f => f.KesikBas && f.UA > a + 0.005 && f.UA < b - 0.005).Select(f => f.UA).OrderBy(x => x).ToList();
                double p = a;
                foreach (var k in kes) { r.Add((p, k)); p = k; }
                r.Add((p, b));
            }
            return r;
        }
    }

    /// <summary>Kolon: Alt ayak, Ust kirişe bağlandığı düğüm; Bas (varsa) üst kat kirişinin altındaki kolon başı (kolon sahanlıktan geçip sürer). Bant: oturduğu / asıldığı betonarme kiriş.</summary>
    public sealed class KolonB
    {
        public int No; public string Ad; public P2 P; public Dugum Alt, Ust, Bas; public Kesit K; public List<Eleman> Elemanlar = new(); public Altlik.KirisBant Bant;
        public double Boy => (Bas ?? Ust).P.Z - Alt.P.Z;
        /// <summary>Levha kiriş içinde kalsın, ankrajlar kiriş yüzlerinden yeterince uzak olsun diye kolon ekseninin kiriş içine kaydırılması (m, bant normali yönünde).</summary>
        public double Kayma;
        public bool KirisUstu => Bant != null;
    }

    /// <summary>Altlık planından kurulan üç boyutlu merdiven modeli: rıhtlar, kotlar, düğümler, çubuklar ve düğüm yükleri.</summary>
    public sealed class MerdivenModel
    {
        public Altlik A { get; private set; } public readonly MerdivenGirdi G;
        public readonly List<Riht> Rihtlar = new(); public readonly List<Bolge> Bolgeler = new(); public readonly List<Kol> Kollar = new();
        public readonly List<Dugum> Dugumler = new(); public readonly List<Eleman> Elemanlar = new(); public readonly List<Hat> Hatlar = new(); public readonly List<KolonB> Kolonlar = new();
        public readonly List<string> Uyarilar = new();
        /// <summary>Tek omurga sahanlık guseleri (iki omurgada aynı hizada): omurga (kiriş sırası), plan noktası, dış yön (öbür omurgadan uzağa). Aralarında düz bağ kirişi vardır.</summary>
        public readonly List<(int Kiris, P2 P, P2 Dis)> TekKonsol = new();
        /// <summary>Tek omurgada sahanlıkta iki omurgayı bağlayan, program tarafından eklenen düz kirişlerin sıra numaraları (A.Kirisler).</summary>
        public readonly HashSet<int> EkBaglar = new();
        /// <summary>Tek omurganın taşıdığı sahanlık aralıkları (omurga, u0, u1 m) ve bu aralıklarda betonarme yüze uzanan düz kirişlerin başlangıcı / yönü: o yanda guse yok, öbür yanda guse.</summary>
        public readonly List<(int Kiris, double U0, double U1)> TekAralik = new();
        public readonly List<(int Kiris, P2 P, P2 Dis)> TekYuzKiris = new();
        /// <summary>A.Kirisler sırasıyla kiriş adları: altlıktaki çizim sırası numarası korunur (temel / döşeme üstünde kaldırılan kiriş numarası atlanır; tip kat ve zemin katta aynı ad).</summary>
        public List<string> KirisAdlari = new(); private int _ilkKirisSayisi;
        /// <summary>Kat sahanlığı sacının betonarme yüzlere dayanan kenarları (ankrajlı kenar köşebendi): sac için çizgisel mesnet.</summary>
        public readonly List<Seg> KenarDestekleri = new();
        public double RihtH, YolBoy;
        public Kesit Limon, Sahanlik, Kolon; public Celik Celik;
        public double[] FG1, FG2, FQ, FQA, FQB;                // düğüm yükleri (6n, kN): öz ağırlık, kalıcı (basamak + kaplama + korkuluk), hareketli
        public double WG1, WBasamak, WKaplama, WKorkuluk, WQ, BasamakG;   // toplamlar (kN) ve basamak öz ağırlığı (kN/m²)
        private readonly List<P2> _yol; private readonly double[] _kum;

        public const double G0 = 9.80665;

        public MerdivenModel(Altlik a, MerdivenGirdi g)
        {
            A = a.Aynala(g.Simetri); G = g;
            if (g.PahYay) A = A.PahlariYayYap();
            if (KaplamaTurleri.Yuk(g.KaplamaTuru) is double kapYuk) g.KaplamaYuku = kapYuk;   // listeden seçilen kaplama
            if (KaplamaTurleri.Kalinlik(g.KaplamaTuru) is double kapK) g.KaplamaKalinligi = kapK;
            Limon = Kesit.Bul(g.LimonProfil) ?? throw new InvalidOperationException($"Limonluk kirişi profili tanınmadı: {g.LimonProfil}");
            Sahanlik = string.IsNullOrWhiteSpace(g.SahanlikProfil) ? Limon : Kesit.Bul(g.SahanlikProfil) ?? throw new InvalidOperationException($"Sahanlık kirişi profili tanınmadı: {g.SahanlikProfil}");
            Kolon = Kesit.Bul(g.KolonProfil) ?? throw new InvalidOperationException($"Kolon profili tanınmadı: {g.KolonProfil}");
            Celik = Celik.Bul(g.Celik);
            if (g.KatYuksekligi <= 0.2) throw new InvalidOperationException("Kat yüksekliği girilmelidir.");
            _yol = A.YolNoktalari;
            _kum = new double[_yol.Count];
            for (int i = 1; i < _yol.Count; i++) _kum[i] = _kum[i - 1] + _yol[i].Uzaklik(_yol[i - 1]);
            YolBoy = _kum[^1];
            KirisAdlari = Enumerable.Range(1, A.Kirisler.Count).Select(i => "K" + i).ToList(); _ilkKirisSayisi = A.Kirisler.Count;
            RihtlariBul(); if (G.Baslangic != Baslangic.KatArasi) TemelUstuKirp(); BolgeleriKur(); if (G.KirisCizgisiDisYuz) KirisleriKaydir(); if (TekOmurga) TekSahanlikBaglari(); HatlariKur(); KolonlariKur(); KolonUclariniMafsalla(); MesnetleriAta(); YukleriKur(); if (Arasinda) BasamakBaglari();
        }

        // ------------------------------------------------------------------ çıkış yolu
        public (double S, double D) YolS(P2 p)
        {
            double enD = double.MaxValue, enS = 0;
            for (int i = 0; i + 1 < _yol.Count; i++)
            {
                var sg = new Seg(_yol[i], _yol[i + 1]);
                var (t, d) = sg.Yakin(p);
                if (d < enD - 1e-9) { enD = d; enS = _kum[i] + t * sg.Boy; }
            }
            return (enS, enD);
        }

        public P2 YolNokta(double s)
        {
            s = Math.Clamp(s, 0, YolBoy);
            for (int i = 0; i + 1 < _yol.Count; i++)
                if (s <= _kum[i + 1] + 1e-12) { double l = _kum[i + 1] - _kum[i]; return _yol[i] + (_yol[i + 1] - _yol[i]) * (l < 1e-12 ? 0 : (s - _kum[i]) / l); }
            return _yol[^1];
        }

        public P2 YolYon(double s)
        {
            for (int i = 0; i + 1 < _yol.Count; i++) if (s <= _kum[i + 1] + 1e-9) return (_yol[i + 1] - _yol[i]).Birim;
            return (_yol[^1] - _yol[^2]).Birim;
        }

        private void RihtlariBul()
        {
            var ham = new List<Riht>();
            foreach (var sg in A.Merdiven)
                for (int i = 0; i + 1 < _yol.Count; i++)
                {
                    var ys = new Seg(_yol[i], _yol[i + 1]);
                    if (Math.Abs(P2.Capraz(sg.Yon, ys.Yon)) < 0.5) continue;       // yola paralel kontur çizgisi
                    var k = sg.Kesisim(ys, 0.02);
                    if (k == null) continue;
                    ham.Add(new Riht { Cizgi = sg, S = _kum[i] + k.Value.U * ys.Boy, YolParca = i });
                }
            foreach (var r in ham.OrderBy(r => r.S))
            {
                if (Rihtlar.Count > 0 && Math.Abs(Rihtlar[^1].S - r.S) < 0.015) { if (r.Cizgi.Boy > Rihtlar[^1].Cizgi.Boy) Rihtlar[^1].Cizgi = r.Cizgi; continue; }
                Rihtlar.Add(r);
            }
            if (Rihtlar.Count < 2) throw new InvalidOperationException("Çıkış yolunu kesen basamak çizgisi bulunamadı. Çıkış yolu (MERDIVEN YAZI katmanı) basamak çizgilerinin (MERDIVEN katmanı) üzerinden geçmelidir.");
            for (int i = 0; i < Rihtlar.Count; i++) Rihtlar[i].No = i + 1;
            RihtH = G.KatYuksekligi / (Rihtlar.Count + Math.Max(0, G.BetonRihtSayisi));   // altlıkta çizilmeyen betonarme ilk rıhtlar dahil
        }

        /// <summary>
        /// Temel üstü: ilk rıhtın gerisinde (başlangıç sahanlığında) kalan betonarme mesnetler ve kirişler yok sayılır; ilk rıht çizgisini kesen kiriş
        /// ilk rıhtta kesilir (limonluk kirişi orada temele oturur).
        /// </summary>
        private void TemelUstuKirp()
        {
            var r0 = Rihtlar[0].Cizgi; var yon0 = YolYon(0);
            bool Geride(P2 p)
            {
                var (t, _) = r0.Yakin(p); var q = r0.Nokta(t);
                double g = -P2.Nokta(p - q, yon0), yan = P2.Nokta(p - r0.A, r0.Yon);
                return g > 0.005 && yan > -0.65 && yan < r0.Boy + 0.65;
            }
            var a = A.Kopya(); int silK = 0, silM = 0;
            a.Mesnetler = A.Mesnetler.Where(p => { bool s = Geride(p); if (s) silM++; return !s; }).ToList();
            a.Kirisler.Clear(); var adlar = new List<string>();
            for (int i = 0; i < A.Kirisler.Count; i++)
            {
                var s = A.Kirisler[i]; string ad = KirisAdlari[i];
                bool ga = Geride(s.A), gb = Geride(s.B);
                if (!ga && !gb) { a.Kirisler.Add(s); adlar.Add(ad); continue; }
                var k = s.Kesisim(new Seg(r0.A - r0.Yon * 0.05, r0.B + r0.Yon * 0.05));
                if (k == null) { if (ga && gb) { silK++; continue; } a.Kirisler.Add(s); adlar.Add(ad); continue; }
                var p = s.Nokta(k.Value.T);
                if (ga && !gb) { a.Kirisler.Add(new Seg(p, s.B)); adlar.Add(ad); } else if (gb && !ga) { a.Kirisler.Add(new Seg(s.A, p)); adlar.Add(ad); } else silK++;
            }
            KirisAdlari = adlar;
            if (silK + silM > 0) a.Uyarilar.Add($"{(G.Baslangic == Baslangic.DosemeUstu ? "Döşeme" : "Temel")} üstü: ilk rıhtın gerisindeki {silM} mesnet ve {silK} kiriş yok sayıldı, ilk rıhtı kesen kirişler ilk rıhtta kesildi (limonluk kirişi " + (G.Baslangic == Baslangic.DosemeUstu ? "döşemeye" : "temele") + " oturur).");
            A = a;
        }

        /// <summary>
        /// Tek omurga, sahanlıklar: iki paralel omurganın birlikte sahanlıkta kaldığı aralıkta guse yerleri iki omurgada aynı hizada, en çok SahanlikKonsolAraligi arayla
        /// (çizilmiş sahanlık kirişleri de birer yer sayılır). Guseler yalnız dış yanlarda; iki omurga arasında her yerde (çizilmiş kiriş yoksa) düz bağ kirişi eklenir.
        /// </summary>
        private void TekSahanlikBaglari()
        {
            var kir = A.Kirisler;
            // omurgalar: bir kolun ilk ve son rıhtını kesen kirişler
            var omurga = Enumerable.Range(0, kir.Count).Where(i => Kollar.Any(k => k.BasamakSayisi > 0 && Rihtlar[k.IlkRiht].Cizgi.Kesisim(kir[i], 0.03) != null && Rihtlar[k.SonRiht].Cizgi.Kesisim(kir[i], 0.03) != null)).ToList();
            bool Sahanlikta(P2 p) => Bolgeler.Any(b => b.Sahanlik && b.Icinde(p)) && !Bolgeler.Any(b => !b.Sahanlik && !b.Beton && b.Icinde(p));
            double ar = Math.Max(0.20, G.SahanlikKonsolAraligi);
            var a = A.Kopya(); int ek = 0, uzt = 0; var eslesen = new List<(int Om, double A, double B)>();
            // basamak konsolu (omurga ekseninden basamak ucuna): kama guse bu boya kadar taşır
            double lc = 0;
            foreach (var kol in Kollar.Where(k => k.BasamakSayisi > 0))
            {
                var r = Rihtlar[(kol.IlkRiht + kol.SonRiht) / 2].Cizgi;
                var t = omurga.Select(i => r.Kesisim(kir[i], 0.01)).Where(k => k != null).Select(k => k.Value.T * r.Boy).OrderBy(v => v).ToList();
                if (t.Count > 0) lc = Math.Max(lc, Math.Max(t[0], r.Boy - t[^1]));
            }
            // sahanlık, guse erimini aşıp betonarme yüze (kenar desteği) dayanıyorsa: guse yerine omurgadan o yüze düz kiriş (ucu ankrajlı mesnet)
            P2? Yuze(P2 o, P2 yon)
            {
                if (lc <= 0 || KenarDestekleri.Count == 0) return null;
                double s = 0; while (s < 3.0 && Sahanlikta(o + yon * (s + 0.02))) s += 0.02;
                var e = o + yon * s;
                if (s < lc + 0.15 || s > 2.5) return null;
                var kd = KenarDestekleri.OrderBy(k => k.Yakin(e).D).First();
                if (kd.Yakin(e).D > 0.05 || Math.Abs(P2.Nokta(kd.Yon, yon)) > 0.2) return null;
                return kd.Nokta(kd.Yakin(e).T);
            }
            void Uzat(int om, P2 o, P2 yon)
            {
                var e = Yuze(o, yon);
                if (e == null) { TekKonsol.Add((om, o, yon)); return; }
                EkBaglar.Add(a.Kirisler.Count); a.Kirisler.Add(new Seg(o, e.Value)); ek++; uzt++; KirisAdlari.Add("K" + (_ilkKirisSayisi + ek));
                if (!a.Mesnetler.Any(m => m.Uzaklik(e.Value) < 0.07)) a.Mesnetler.Add(e.Value);
            }
            for (int x = 0; x < omurga.Count; x++)
                for (int y = x + 1; y < omurga.Count; y++)
                {
                    var s1 = kir[omurga[x]]; var s2 = kir[omurga[y]];
                    if (Math.Abs(P2.Capraz(s1.Yon, s2.Yon)) > 0.02) continue;
                    var nrm = s1.Yon.Dik; double ara = P2.Nokta(s2.A - s1.A, nrm);
                    if (Math.Abs(ara) < 0.30 || Math.Abs(ara) > 3.0) continue;
                    P2 Karsi(P2 p) => p + nrm * ara;
                    bool Icinde(Seg s, P2 p) { double t = P2.Nokta(p - s.A, s.Yon); return t > -0.005 && t < s.Boy + 0.005; }
                    // ortak sahanlık aralıkları (s1 boyunca u)
                    var aral = new List<(double A, double B)>(); double? bas = null;
                    for (double u = 0; u <= s1.Boy + 1e-9; u += 0.01)
                    {
                        var p = s1.Nokta(Math.Min(u / s1.Boy, 1)); var q = Karsi(p);
                        bool ok = Icinde(s2, q) && Sahanlikta(p) && Sahanlikta(q);
                        if (ok && bas == null) bas = u;
                        if ((!ok || u + 0.01 > s1.Boy + 1e-9) && bas != null) { aral.Add((bas.Value, ok ? u : u - 0.01)); bas = null; }
                    }
                    // çizilmiş, iki omurgayı bağlayan sahanlık kirişleri
                    var sabit = new List<double>();
                    for (int i = 0; i < kir.Count; i++)
                    {
                        if (omurga.Contains(i)) continue;
                        var k1 = kir[i].Kesisim(s1, 0.03); var k2 = kir[i].Kesisim(s2, 0.03);
                        if (k1 != null && k2 != null) sabit.Add(k1.Value.U * s1.Boy);
                    }
                    foreach (var (u0, u1) in aral)
                    {
                        eslesen.Add((omurga[x], u0, u1));
                        double v0 = P2.Nokta(Karsi(s1.Nokta(u0 / s1.Boy)) - s2.A, s2.Yon), v1 = P2.Nokta(Karsi(s1.Nokta(u1 / s1.Boy)) - s2.A, s2.Yon);
                        eslesen.Add((omurga[y], Math.Min(v0, v1), Math.Max(v0, v1)));
                    }
                    foreach (var (u0, u1) in aral)
                    {
                        double a0 = u0 + 0.15, b0 = u1 - 0.15; if (b0 - a0 < 0.05) continue;
                        var fix = sabit.Where(v => v > u0 - 0.01 && v < u1 + 0.01).OrderBy(v => v).ToList();
                        var yer = new List<(double U, bool Yeni)>();
                        var kos = new List<double>();
                        if (!fix.Any(v => Math.Abs(v - a0) < 0.25)) kos.Add(a0);
                        kos.AddRange(fix);
                        if (!fix.Any(v => Math.Abs(v - b0) < 0.25)) kos.Add(b0);
                        kos = kos.Distinct().OrderBy(v => v).ToList();
                        for (int i = 0; i < kos.Count; i++)
                        {
                            yer.Add((kos[i], !fix.Contains(kos[i])));
                            if (i + 1 < kos.Count)
                            {
                                int n = (int)Math.Ceiling((kos[i + 1] - kos[i]) / ar - 1e-9) - 1;
                                for (int j = 1; j <= n; j++) yer.Add((kos[i] + (kos[i + 1] - kos[i]) * j / (n + 1), true));
                            }
                        }
                        foreach (var (u, yeni) in yer)
                        {
                            var p = s1.Nokta(u / s1.Boy); var q = Karsi(p);
                            var d1 = (p - q).Birim; var d2 = d1 * -1;
                            // dışa doğru devam eden çizilmiş kiriş varsa (ör. sahanlık kirişinin dış parçası) o yanda guse yok
                            bool Disa(P2 o, P2 yon) => kir.Where((s, i) => !omurga.Contains(i)).Any(s => s.Yakin(o).D < 0.03 && (P2.Nokta(s.A - o, yon) > 0.10 || P2.Nokta(s.B - o, yon) > 0.10));
                            if (!Disa(p, d1)) Uzat(omurga[x], p, d1);
                            if (!Disa(q, d2)) Uzat(omurga[y], q, d2);
                            if (yeni) { EkBaglar.Add(a.Kirisler.Count); a.Kirisler.Add(new Seg(p, q)); ek++; KirisAdlari.Add("K" + (_ilkKirisSayisi + ek)); }
                        }
                    }
                }
            // tek omurganın taşıdığı (eşi olmayan) sahanlık aralıkları: guseler iki yanda; erimi aşıp betonarme yüze dayanan yanda düz kiriş
            foreach (int om in omurga)
            {
                var s1 = kir[om]; var nrm = s1.Yon.Dik;
                var tek = new List<(double A, double B)>(); double? bas = null;
                for (double u = 0; u <= s1.Boy + 1e-9; u += 0.01)
                {
                    var p = s1.Nokta(Math.Min(u / s1.Boy, 1));
                    bool ok = Sahanlikta(p) && !eslesen.Any(e => e.Om == om && u > e.A - 0.05 && u < e.B + 0.05);
                    if (ok && bas == null) bas = u;
                    if ((!ok || u + 0.01 > s1.Boy + 1e-9) && bas != null) { tek.Add((bas.Value, ok ? u : u - 0.01)); bas = null; }
                }
                foreach (var (u0, u1) in tek)
                {
                    double a0 = u0 + 0.15, b0 = u1 - 0.15; if (u1 - u0 < 0.30) continue;
                    var us = new List<double>();
                    if (b0 - a0 < 0.05) us.Add((u0 + u1) / 2);
                    else { int n = (int)Math.Ceiling((b0 - a0) / ar - 1e-9) + 1; for (int i = 0; i < n; i++) us.Add(a0 + i * (b0 - a0) / (n - 1)); }
                    bool yuzVar = false;
                    foreach (double u in us)
                        foreach (var d in new[] { nrm, nrm * -1 })
                        {
                            var p = s1.Nokta(u / s1.Boy);
                            if (Yuze(p, d) is not P2 e) continue;
                            if (kir.Where((s, i) => !omurga.Contains(i)).Any(s => s.Yakin(p).D < 0.03 && (P2.Nokta(s.A - p, d) > 0.10 || P2.Nokta(s.B - p, d) > 0.10))) continue;
                            EkBaglar.Add(a.Kirisler.Count); a.Kirisler.Add(new Seg(p, e)); ek++; uzt++; KirisAdlari.Add("K" + (_ilkKirisSayisi + ek));
                            if (!a.Mesnetler.Any(m => m.Uzaklik(e) < 0.07)) a.Mesnetler.Add(e);
                            TekYuzKiris.Add((om, p, d)); yuzVar = true;
                        }
                    if (yuzVar) TekAralik.Add((om, u0, u1));
                }
            }
            if (ek > 0) { a.Uyarilar.Add($"Tek omurga: sahanlıklarda iki omurga arasına {ek - uzt} düz bağ kirişi eklendi (guseler dış yanlarda, iki omurgada aynı hizada, en çok {ar * 100:0} cm arayla)." + (uzt > 0 ? $" Sahanlığın guse erimini aşan kısmında {uzt} yerde guse yerine omurgadan betonarme yüze düz kiriş (ucu ankrajlı mesnet) konuldu." : "")); A = a; }
        }

        /// <summary>
        /// Kat sahanlığı plandaki merdiven konturundan (MERDIVEN çoklu çizgisi) tek parça: son rıhtın ilerisindeki kontur parçaları + uzak kenar (kiriş / mesnet hattı).
        /// Kollar arası şerit ve kontur köşeleri dahil. Yük iki omurgaya ayrılır: kollar arası boşluğun ortasından bölünür — son rıht tarafı "Üst sahanlık"
        /// (varış, üst seviye), ilk rıht tarafı "Alt sahanlık" (başlangıç, alt seviye). Katlar üst üste gelince ikisi aynı kotta tek kat sahanlığını oluşturur.
        /// </summary>
        private void KatSahanligiKonturdan(Riht son, P2 yon, double ote)
        {
            var ust = Bolgeler.FirstOrDefault(b => b.Ad == "Üst sahanlık"); if (ust == null || ote < 0.05) return;
            var nrm = yon.Dik; var p0 = son.Cizgi.A;
            double U(P2 p) => P2.Nokta(p - p0, yon); double V(P2 p) => P2.Nokta(p - p0, nrm);
            P2 Nok(double u, double v) => p0 + yon * u + nrm * v;
            foreach (var k in A.Konturlar)
            {
                // çoklu çizgiyi u ≥ 0 yarı düzlemine kırp: parçalar
                var parca = new List<List<P2>>(); List<P2> cur = null;
                for (int i = 0; i < k.Length; i++)
                {
                    bool ic = U(k[i]) >= -1e-4;
                    if (i > 0)
                    {
                        bool icOnce = U(k[i - 1]) >= -1e-4;
                        if (ic != icOnce)
                        {
                            double t = U(k[i - 1]) / (U(k[i - 1]) - U(k[i])); var x = k[i - 1] + (k[i] - k[i - 1]) * t;
                            if (icOnce) { cur.Add(x); parca.Add(cur); cur = null; } else cur = new List<P2> { x };
                        }
                    }
                    if (ic) { cur ??= new List<P2>(); cur.Add(k[i]); }
                }
                if (cur != null) parca.Add(cur);
                if (parca.Count != 2) continue;
                var bas = parca[0]; var bit = parca[1];                                  // bas: [başlangıç … kesişim], bit: [kesişim … son]
                if (U(bas[^1]) > 1e-3 || U(bit[0]) > 1e-3) continue;                    // uçları rıht hattında kesmeli
                var cok = new List<P2>(bit);
                cok.Add(Nok(ote, V(bit[^1]))); cok.Add(Nok(ote, V(bas[0])));
                cok.AddRange(bas);
                var cokA = cok.Where((q, i) => i == 0 || q.Uzaklik(cok[i - 1]) > 1e-4).ToArray();
                var bt = new Bolge { Kose = cokA }; if (bt.Alan < 0.3) continue;
                // kollar arası boşluğun ortası (ilk rıht aynı hattaysa: U merdiven)
                var ilk = Rihtlar[0].Cizgi; double vMid = double.NaN, sg = 1;
                double l0 = Math.Min(V(son.Cizgi.A), V(son.Cizgi.B)), l1 = Math.Max(V(son.Cizgi.A), V(son.Cizgi.B));
                double f0 = Math.Min(V(ilk.A), V(ilk.B)), f1 = Math.Max(V(ilk.A), V(ilk.B));
                if (Math.Abs(U(ilk.A)) < 0.05 && Math.Abs(U(ilk.B)) < 0.05)
                {
                    if (l0 >= f1 - 1e-3) { vMid = (l0 + f1) / 2; sg = 1; } else if (f0 >= l1 - 1e-3) { vMid = (f0 + l1) / 2; sg = -1; }
                }
                P2[] Kirp(P2[] pol, Func<P2, double> f)
                {
                    var r = new List<P2>();
                    for (int i = 0; i < pol.Length; i++)
                    {
                        var a = pol[i]; var b = pol[(i + 1) % pol.Length]; double fa = f(a), fb = f(b);
                        if (fa >= 0) r.Add(a);
                        if ((fa >= 0) != (fb >= 0)) r.Add(a + (b - a) * (fa / (fa - fb)));
                    }
                    return r.ToArray();
                }
                if (double.IsNaN(vMid)) { ust.Kose = cokA; }
                else
                {
                    ust.Kose = Kirp(cokA, p => sg * (V(p) - vMid));
                    var alt = Bolgeler.FirstOrDefault(b => b.Ad == "Alt sahanlık");
                    if (alt != null) alt.Kose = Kirp(cokA, p => -sg * (V(p) - vMid));
                }
                // betonarme yüzlere (kiriş, kolon, perde) dayanan kenarlar: sac kenarı ankrajlı köşebende oturur (sac için çizgisel mesnet)
                var beton = A.Arka.Where(o => o.Yazi == null && (o.Katman.StartsWith("KIRIS") || o.Katman.StartsWith("KOLON") || o.Katman.StartsWith("PERDE")) && o.Noktalar.Length >= 2)
                    .SelectMany(o => Enumerable.Range(0, o.Noktalar.Length - (o.Kapali ? 0 : 1)).Select(i => new Seg(o.Noktalar[i], o.Noktalar[(i + 1) % o.Noktalar.Length]))).Where(s => s.Boy > 0.05).ToList();
                for (int i = 0; i < cokA.Length; i++)
                {
                    var e = new Seg(cokA[i], cokA[(i + 1) % cokA.Length]); if (e.Boy < 0.10) continue;
                    if (Math.Abs(U(e.A)) < 0.01 && Math.Abs(U(e.B)) < 0.01) continue;                     // rıht hattı
                    foreach (var s in beton)
                    {
                        if (Math.Abs(P2.Capraz(s.Yon, e.Yon)) > 0.02 || s.Yakin(e.A).D > 0.03 && s.Yakin(e.B).D > 0.03 && e.Yakin(s.A).D > 0.03) continue;
                        // çakışan kısım
                        double t0 = Math.Max(0, P2.Nokta(s.A - e.A, e.Yon)), t1 = Math.Min(e.Boy, P2.Nokta(s.B - e.A, e.Yon));
                        if (t0 > t1) (t0, t1) = (Math.Max(0, P2.Nokta(s.B - e.A, e.Yon)), Math.Min(e.Boy, P2.Nokta(s.A - e.A, e.Yon)));
                        if (t1 - t0 > 0.10 && Math.Abs(P2.Capraz(e.Yon, s.Nokta(0.5) - e.A)) < 0.03) KenarDestekleri.Add(new Seg(e.A + e.Yon * t0, e.A + e.Yon * t1));
                    }
                }
                Uyarilar.Add($"Kat sahanlığı plan konturundan kuruldu ({bt.Alan:0.00} m²; kollar arası boşluğun ortasından varış / başlangıç taraflarına bölünerek yüklendi).");
                return;
            }
        }

        private bool BasamakMi(Riht a, Riht b) =>
            a.YolParca == b.YolParca && Math.Abs(P2.Capraz(a.Cizgi.Yon, b.Cizgi.Yon)) < 0.05 && b.S - a.S < 0.60;

        private void BolgeleriKur()
        {
            double z0 = BaslangicKotu, h = RihtH;
            for (int i = 0; i + 1 < Rihtlar.Count; i++)
            {
                var a = Rihtlar[i]; var b = Rihtlar[i + 1];
                var bo = new Bolge { No = Bolgeler.Count + 1, Kot = z0 + (i + 1) * h };
                if (BasamakMi(a, b))
                {
                    var (a1, a2, b1, b2) = (a.Cizgi.A, a.Cizgi.B, b.Cizgi.A, b.Cizgi.B);
                    if (P2.Nokta(a2 - a1, b2 - b1) < 0) (b1, b2) = (b2, b1);
                    bo.Kose = new[] { a1, a2, b2, b1 };
                    bo.Ad = "Basamak " + (i + 1);
                }
                else
                {
                    bo.Sahanlik = true;
                    var n = new List<P2> { a.Cizgi.A, a.Cizgi.B, b.Cizgi.A, b.Cizgi.B };
                    double w = Math.Max(a.Cizgi.Boy, b.Cizgi.Boy) / 2;
                    for (int v = 1; v + 1 < _yol.Count; v++)
                    {
                        if (_kum[v] <= a.S + 1e-6 || _kum[v] >= b.S - 1e-6) continue;
                        var d1 = (_yol[v] - _yol[v - 1]).Birim; var d2 = (_yol[v + 1] - _yol[v]).Birim;
                        if (Math.Abs(P2.Capraz(d1, d2)) < 0.1) continue;
                        foreach (var s1 in new[] { -1.0, 1.0 }) foreach (var s2 in new[] { -1.0, 1.0 }) n.Add(_yol[v] + d1 * (s1 * w) + d2 * (s2 * w));
                    }
                    bo.Kose = Zarf(n);
                    bo.Ad = "Sahanlık";
                }
                Bolgeler.Add(bo);
            }
            // son rıhttan sonra üst kat seviyesindeki şerit (kirişler / mesnetler rıhtın ötesine uzanıyorsa)
            var son = Rihtlar[^1]; var yon = YolYon(YolBoy);
            double ote = Math.Max(0, YolBoy - son.S);
            foreach (var p in A.Kirisler.SelectMany(k => new[] { k.A, k.B }).Concat(A.Mesnetler))
            {
                var (t, d) = son.Cizgi.Yakin(p);
                double ileri = P2.Nokta(p - son.Cizgi.Nokta(t), yon);
                if (ileri > ote && ileri < 1.5 && Math.Abs(P2.Capraz(p - son.Cizgi.Nokta(t), yon)) < 0.05) ote = ileri;
            }
            if (ote > 0.03)
                Bolgeler.Add(new Bolge { No = Bolgeler.Count + 1, Sahanlik = true, Kot = z0 + Rihtlar.Count * h, Ad = "Üst sahanlık",
                                         Kose = new[] { son.Cizgi.A, son.Cizgi.B, son.Cizgi.B + yon * ote, son.Cizgi.A + yon * ote } });
            // kat arası: ilk rıhtın gerisindeki başlangıç (kat) sahanlığı — kirişler / mesnetler oraya uzanıyorsa
            if (G.Baslangic == Baslangic.KatArasi && TekOmurga)
            {
                var ilkR = Rihtlar[0]; var yon0 = YolYon(0); double geri = 0;
                foreach (var p in A.Kirisler.SelectMany(k => new[] { k.A, k.B }).Concat(A.Mesnetler))
                {
                    var (t, d) = ilkR.Cizgi.Yakin(p);
                    double g0 = -P2.Nokta(p - ilkR.Cizgi.Nokta(t), yon0);
                    if (g0 > geri && g0 < 1.5 && Math.Abs(P2.Capraz(p - ilkR.Cizgi.Nokta(t), yon0)) < 0.05) geri = g0;
                }
                if (geri > 0.03)
                    Bolgeler.Insert(0, new Bolge { No = 0, Sahanlik = true, Kot = z0, Ad = "Alt sahanlık",
                                                   Kose = new[] { ilkR.Cizgi.A, ilkR.Cizgi.B, ilkR.Cizgi.B - yon0 * geri, ilkR.Cizgi.A - yon0 * geri } });
                for (int i = 0; i < Bolgeler.Count; i++) Bolgeler[i].No = i + 1;
            }
            if (TekOmurga) KatSahanligiKonturdan(son, yon, ote);
            // radyuslu köşeler: sahanlık zarfının köşesi bir yayın köşe noktasına denk geliyorsa köşe yay noktalarıyla değiştirilir
            foreach (var b in Bolgeler.Where(q => q.Sahanlik) )
            {
                var yeni = new List<P2>();
                for (int i = 0; i < b.Kose.Length; i++)
                {
                    var k = b.Kose[i]; var y = A.Yaylar.FirstOrDefault(q => q.Kose.Uzaklik(k) < 0.03);
                    if (y.Yay == null) { yeni.Add(k); continue; }
                    var onc = b.Kose[(i - 1 + b.Kose.Length) % b.Kose.Length];
                    var yay = y.Yay.ToList(); if (yay[^1].Uzaklik(onc) < yay[0].Uzaklik(onc)) yay.Reverse();   // önceki köşeye yakın uçtan başla
                    yeni.AddRange(yay);
                }
                b.Kose = yeni.ToArray();
            }
            int sNo = 0; foreach (var b in Bolgeler.Where(b => b.Sahanlik && b.Ad == "Sahanlık")) b.Ad = "Sahanlık " + (++sNo);
            int nb = Math.Max(0, G.BetonRihtSayisi);
            // betonarme rıhtlar altlıkta çizilmez (nb yalnız kot ve ayak için kullanılır)

            // kollar
            int ilk = 0;
            for (int i = 0; i < Rihtlar.Count; i++)
            {
                bool devam = i + 1 < Rihtlar.Count && BasamakMi(Rihtlar[i], Rihtlar[i + 1]);
                if (devam) continue;
                var k = new Kol { No = Kollar.Count + 1, IlkRiht = ilk, SonRiht = i, S0 = Rihtlar[ilk].S, S1 = Rihtlar[i].S, Z0 = z0 + ilk * h, Z1 = z0 + (i + 1) * h,
                                  Genislik = Rihtlar.Skip(ilk).Take(i - ilk + 1).Average(r => r.Cizgi.Boy) };
                if (i == ilk) { k.S0 -= 0.14; k.S1 += 0.14; k.BasamakGen = 0.28; }           // tek rıht: kısa rampa
                else k.BasamakGen = (k.S1 - k.S0) / (i - ilk);
                Kollar.Add(k);
                ilk = i + 1;
            }
        }

        private static P2[] Zarf(List<P2> n)
        {
            var p = n.OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
            var z = new List<P2>();
            for (int tur = 0; tur < 2; tur++)
            {
                int bas = z.Count;
                foreach (var q in tur == 0 ? p : Enumerable.Reverse(p))
                {
                    while (z.Count >= bas + 2 && P2.Capraz(z[^1] - z[^2], q - z[^1]) <= 1e-12) z.RemoveAt(z.Count - 1);
                    z.Add(q);
                }
                z.RemoveAt(z.Count - 1);
            }
            return z.ToArray();
        }

        /// <summary>Plan noktasında kiriş ekseni kotu: kolda doğrusal (ilk rıhtta alt, son rıhtta üst seviye), sahanlıkta sabit.</summary>
        /// <summary>Betonarme mesnet (kiriş üstü) kotu: noktaya kadar geçilen rıht sayısından basamaklı yüzey kotu (yol boyunca doğrusal ara değer değil).</summary>
        public double MesnetKotu(P2 p)
        {
            // ilk rıhtın gerisindeki (başlangıç sahanlığındaki) nokta: başlangıç kotu (yol tam ilk rıhtta başlıyorsa izdüşüm ilk rıhtı sayardı)
            var r0 = Rihtlar[0].Cizgi; var (t0, _) = r0.Yakin(p);
            double yan0 = P2.Nokta(p - r0.A, r0.Yon);
            if (P2.Nokta(p - r0.Nokta(t0), YolYon(0)) < -0.005 && yan0 > -0.65 && yan0 < r0.Boy + 0.65) return BaslangicKotu;
            double s = YolS(p).S; return BaslangicKotu + RihtH * Rihtlar.Count(r => r.S <= s + 0.02); }

        public double Kot(P2 p)
        {
            double s = YolS(p).S, z = BaslangicKotu;
            foreach (var k in Kollar)
            {
                if (s <= k.S0) return z;
                if (s <= k.S1) return k.Z0 + (k.Z1 - k.Z0) * (s - k.S0) / Math.Max(k.S1 - k.S0, 1e-9);
                z = k.Z1;
            }
            return z;
        }

        // ------------------------------------------------------------------ düğümler ve çubuklar
        private Dugum DugumAl(P3 p)
        {
            foreach (var d in Dugumler) if (d.P.Plan.Uzaklik(p.Plan) < 0.004 && Math.Abs(d.P.Z - p.Z) < 0.30) return d;   // birleşen kirişlerin kotu az farklı olabilir: ortak düğüm
            var y = new Dugum { No = Dugumler.Count, P = p };
            Dugumler.Add(y);
            return y;
        }

        private Eleman ElemanEkle(Dugum i, Dugum j, Kesit k, ElemanTuru tur)
        {
            var e = new Eleman { No = Elemanlar.Count, I = i, J = j, K = k, Tur = tur, L = (j.P - i.P).Boy, R = Cubuk3D.Eksenler(i.P, j.P) };
            Elemanlar.Add(e);
            return e;
        }

        // ------------------------------------------------------------------ limon geometrisi
        /// <summary>Basamak / sahanlık sacı kalınlığı (m): kiriş üstü, yüzey kotunun bu kadar altındadır.</summary>
        public double SacT => G.BasamakTipi == BasamakTipi.BukmeSac ? G.BasamakSacT / 1000 : 0.03;
        /// <summary>Basamağın alt yüzünün (büküm dahil) üst yüzünden derinliği (m).</summary>
        public double BukumH => G.BasamakTipi == BasamakTipi.BukmeSac && G.BasamakBukumSayisi > 0 ? Math.Max(G.BasamakBukum, G.BasamakSacT) / 1000 : SacT;
        /// <summary>Basamak ayağının (lama) en kısa boyu: limon üstü ile basamak altı arasındaki pay (m).</summary>
        public const double AyakPayi = 0.010;
        /// <summary>
        /// Son rıhtta limon üst kenarının üst sahanlık kirişi üstünden düşüklüğü (m). Limon basamak eğimine paraleldir:
        /// basamaklar üstteyse basamak arka (iç) köşelerinin altından AyakPayi kadar boşlukla, aradaysa basamak burun çizgisinden geçer.
        /// İlk rıhttaki yükseklik farkı = rıht − bu değer (kırık noktaları buna göre ilk rıhtın gerisine / son rıhtın ilerisine kayar).
        /// </summary>
        public double LimonUstFark => G.BasamakYeri == BasamakYeri.LimonUstunde ? RihtH + BukumH + AyakPayi - SacT
                                    : TekOmurga ? Math.Max(RihtH + BukumH + AyakPayi - SacT, G.YukseltmeMin / 1000 + (OrtBasamak / 2 + Limon.H / 2000) * RihtH / OrtBasamak) : 0;
        // tek omurga: omurga basamağın hemen altında — basamak ortasındaki yükseltmenin yokuş yukarı kenarı en az YukseltmeMin, arka bükümün altından AyakPayi boşluk
        public bool TekOmurga => G.BasamakYeri == BasamakYeri.TekOmurga;
        /// <summary>Tek omurga: sahanlıkta sac altından omurga üstüne derinlik (m): sac doğrudan omurgaya (ve sahanlık kirişlerine) oturur.</summary>
        public double DestekH => 0;
        /// <summary>Tek omurga: kama guse kesim yüksekliği (mm; 0 girilirse profil yüksekliği, en çok profil yüksekliği).</summary>
        public double GuseHmm => G.GuseH > 0 ? Math.Min(G.GuseH, Limon.H) : Limon.H;
        public double OrtBasamak => Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Average();
        /// <summary>Kiriş üst kenarının yüzey kotuna göre konumu (m): basamaklar limon üstündeyse sac kalınlığı kadar aşağıda, arasındaysa limon üst payı kadar yukarıda (yanak).</summary>
        /// <summary>Kaplama kalınlığı (m): kotlar bitmiş döşeme, çelik sac üstü kaplamanın alt kotunda.</summary>
        public double KaplamaH => Math.Max(0, G.KaplamaKalinligi) / 1000;
        public double UstOfset => (G.BasamakYeri == BasamakYeri.LimonArasinda ? G.LimonUstPayi / 1000 : -SacT) - KaplamaH - (TekOmurga ? DestekH : 0);
        public bool Arasinda => G.BasamakYeri == BasamakYeri.LimonArasinda;
        /// <summary>Altlıktaki ilk rıhtın oturduğu kot: alt kot + altlıkta çizilmeyen betonarme rıhtlar.</summary>
        public double BaslangicKotu => G.AltKot + Math.Max(0, G.BetonRihtSayisi) * RihtH;

        /// <summary>
        /// MERDIVEN KIRIS çizgisi kirişin dış yüzüyse: kiriş ekseni, merdiven alanının bulunduğu yana (içe) B/2 kaydırılır.
        /// İki yanında da merdiven / sahanlık olan kiriş kaydırılmaz. Çizgi üzerindeki kolon ve mesnet noktaları da birlikte kayar.
        /// </summary>
        /// <summary>Elemana özel elle kesit (yoksa null).</summary>
        public Kesit ElleKesitBul(string ad)
        {
            var pr = G.ElleAyar(ad)?.Profil;
            if (string.IsNullOrWhiteSpace(pr)) return null;
            return Kesit.Bul(pr) ?? throw new InvalidOperationException($"{ad} için elle girilen kesit tanınmadı: {pr}");
        }

        private void KirisleriKaydir()
        {
            var a = A.Kopya(); var kayma = new Dictionary<int, P2>(); var kaymaM = new Dictionary<int, P2>();
            for (int i = 0; i < a.Kirisler.Count; i++)
            {
                var s = a.Kirisler[i]; var nrm = s.Yon.Dik;
                bool Ic(int y) => new[] { 0.2, 0.5, 0.8 }.Any(t => Bolgeler.Any(b => b.Icinde(s.Nokta(t) + nrm * (y * 0.15))));
                bool sol = Ic(1), sag = Ic(-1);
                if (sol == sag) continue;
                bool kol = Rihtlar.Any(r => r.Cizgi.Kesisim(s, 0.03) != null);
                double b = (ElleKesitBul("K" + (i + 1)) ?? (kol ? Limon : Sahanlik)).B / 2000;
                var v = nrm * (sol ? b : -b);
                a.Kirisler[i] = new Seg(s.A + v, s.B + v);
                for (int k = 0; k < a.Kolonlar.Count; k++) if (s.Yakin(A.Kolonlar[k]).D < 0.06) kayma[k] = (kayma.TryGetValue(k, out var o) ? o : new P2(0, 0)) + v;
                for (int k = 0; k < a.Mesnetler.Count; k++) if (s.Yakin(A.Mesnetler[k]).D < 0.06) kaymaM[k] = (kaymaM.TryGetValue(k, out var o) ? o : new P2(0, 0)) + v;
            }
            // kaydırılan kirişlere bağlanan uçlar (ör. sahanlık kirişinin limona saplanan ucu) yeni kiriş eksenine uzatılır / kısaltılır
            P2? Kes(Seg p, Seg q)
            {
                var d1 = p.B - p.A; var d2 = q.B - q.A; double cr = d1.X * d2.Y - d1.Y * d2.X;
                if (Math.Abs(cr) < 1e-9 * d1.Boy * d2.Boy) return null;
                var w = q.A - p.A; double t = (w.X * d2.Y - w.Y * d2.X) / cr;
                return p.A + d1 * t;
            }
            var kay = a.Kirisler.ToList();
            for (int i = 0; i < a.Kirisler.Count; i++)
            {
                var s0 = A.Kirisler[i]; P2 ya = a.Kirisler[i].A, yb = a.Kirisler[i].B;
                for (int j = 0; j < a.Kirisler.Count; j++)
                {
                    if (j == i || kay[j].A.Uzaklik(A.Kirisler[j].A) < 1e-9) continue;   // j kaymadı
                    var oj = A.Kirisler[j];
                    if (oj.Yakin(s0.A).D < 0.06) { var k = Kes(kay[i], kay[j]); if (k != null) ya = k.Value; }
                    if (oj.Yakin(s0.B).D < 0.06) { var k = Kes(kay[i], kay[j]); if (k != null) yb = k.Value; }
                }
                a.Kirisler[i] = new Seg(ya, yb);
            }
            foreach (var (k, v) in kayma) a.Kolonlar[k] = a.Kolonlar[k] + v;
            foreach (var (k, v) in kaymaM) a.Mesnetler[k] = a.Mesnetler[k] + v;
            a.Uyarilar.Add("Kiriş çizgileri kirişin dış yüzü kabul edildi: kirişler merdiven içine doğru yarım genişlik kaydırıldı.");
            A = a;
        }

        private void HatlariKur()
        {
            var kir = A.Kirisler; int n = kir.Count;
            for (int i = 0; i < n; i++) Hatlar.Add(new Hat { No = i, Ad = i < KirisAdlari.Count ? KirisAdlari[i] : "K" + (i + 1), Eksen = kir[i], L = kir[i].Boy });
            // kolun limonu mu: ilk ve son rıht çizgisini kesen hat
            foreach (var h in Hatlar)
            {
                foreach (var k in Kollar.Where(k => k.BasamakSayisi > 0))
                {
                    var a = Rihtlar[k.IlkRiht].Cizgi.Kesisim(h.Eksen, 0.03); var b = Rihtlar[k.SonRiht].Cizgi.Kesisim(h.Eksen, 0.03);
                    if (a == null || b == null) continue;
                    double ua = a.Value.U * h.L, ub = b.Value.U * h.L;
                    if (Math.Abs(ub - ua) < 0.05) continue;
                    h.Kollar.Add(new HatKol { K = k, UA = ua, UB = ub, Yon = Math.Sign(ub - ua), Kosu = Math.Abs(ub - ua) });
                }
                if (h.Kollar.Count == 0)
                {
                    // kat sahanlığında, bir ucu bu katın başlangıç sahanlığına, öbür ucu varış sahanlığına düşen kiriş (iki omurga arası):
                    // tipik katta aynı kiriştir — üst seviyede yatay alınır, alt uçtaki düğüm komşu katın (aynı) omurgasına mesnet
                    double ka = Kot(h.Eksen.A), kb = Kot(h.Eksen.B);
                    if (Math.Abs(ka - kb) > 0.5 * G.KatYuksekligi) { h.SabitKot = Math.Max(ka, kb); h.KomsuUc = ka < kb ? 0 : 1; }
                }
                var ks = h.Kollar.Count > 0 ? Limon : Sahanlik;
                var ek = ElleKesitBul(h.Ad); if (ek != null) { ks = ek; h.ElleKesit = true; }
                h.K = ks; h.H = ks.H / 1000; h.B = ks.B / 1000;
                h.KolonSayisi = A.Kolonlar.Count(p => h.Eksen.Yakin(p).D < 0.06);
            }
            // plan birleşimleri ve roller: birleşimde sürekli (içinden geçen) hat ana kiriştir; eşitlikte kolon sayısı, sonra boy
            var ham = new List<(int I, double U, int J)>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    if (i == j) continue;
                    var k = kir[i].Kesisim(kir[j], 0.03);
                    if (k != null) ham.Add((i, k.Value.T * kir[i].Boy, j));
                }
            foreach (var h in Hatlar)
            {
                bool Ic(Hat x, double u) => u > 0.03 && u < x.L - 0.03;
                foreach (var grup in ham.Where(q => q.I == h.No).GroupBy(q => Math.Round(q.U / 0.03)))
                {
                    double u = grup.Average(q => q.U);
                    var digerler = grup.Select(q => Hatlar[q.J]).Distinct().ToList();
                    var hepsi = digerler.Append(h).Select(x => (X: x, Ic: Ic(x, x.Eksen.Yakin(h.Eksen.Nokta(Math.Clamp(u / h.L, 0, 1))).T * x.L))).ToList();
                    var aday = hepsi.Any(q => q.Ic) ? hepsi.Where(q => q.Ic).ToList() : hepsi;
                    var ana = aday.OrderByDescending(q => q.X.KolonSayisi).ThenByDescending(q => q.X.L).ThenBy(q => q.X.No).First().X;
                    h.Birlesimler.Add(new HatBirlesim { U = u, Ana = ana, Digerler = digerler, Ic = Ic(h, u) });
                }
                h.Birlesimler.Sort((a, b) => a.U.CompareTo(b.U));
                // çizim parçaları: ana kiriş birleşimde süreklidir (uçta diğer kirişi örtecek kadar uzar); tali kiriş ana kirişin yüzünde biter
                double bas = 0, son = h.L;
                var kesim = new List<(double U, double Yari)>();
                foreach (var b in h.Birlesimler)
                {
                    bool anaBen = b.Ana == h;
                    double yari = anaBen ? b.Digerler.Max(x => x.B) / 2 : b.Ana.B / 2;
                    if (b.U <= 0.03) bas = anaBen ? -yari : yari;
                    else if (b.U >= h.L - 0.03) son = anaBen ? h.L + yari : h.L - yari;
                    else if (!anaBen) kesim.Add((b.U, yari));
                }
                double p0 = bas;
                foreach (var (u, yari) in kesim) { h.Parcalar.Add((p0, u - yari)); p0 = u + yari; }
                h.Parcalar.Add((p0, son));
            }
            // limon eğik bölgeleri: basamak eğimine paralel; kırıklar ilk rıhtın gerisinde / son rıhtın ilerisinde
            double eu = LimonUstFark, el = RihtH - eu;
            foreach (var h in Hatlar)
                foreach (var f in h.Kollar)
                {
                    double bw = f.K.BasamakGen, xl = el * bw / RihtH, xu = eu * bw / RihtH;
                    var parca = h.Parcalar.OrderBy(p => (f.UA + f.UB) / 2 > p.U0 && (f.UA + f.UB) / 2 < p.U1 ? 0 : 1).ThenBy(p => Math.Abs((p.U0 + p.U1) / 2 - (f.UA + f.UB) / 2)).First();
                    double W(double u) => f.Yon * (u - f.UA);
                    double wMin = Math.Min(W(parca.U0), W(parca.U1)), wMax = Math.Max(W(parca.U0), W(parca.U1));
                    f.ZAlt = f.K.Z0 + UstOfset; f.ZUst = f.K.Z1 + UstOfset; f.Egim = RihtH / bw; f.T0 = f.ZAlt + el;
                    // alt uçta parça kırık noktasına kadar uzanmıyorsa limon ilk rıht düzleminde düşey kesimle başlar
                    if (-xl < wMin - 1e-6) { f.W0 = Math.Max(0, wMin); f.KesikBas = true; } else f.W0 = -xl;
                    f.W1 = Math.Min(f.Kosu + xu, wMax);
                    {
                        // limonun yukarı ucu betonarme kiriş mesnedindeyse ve limon üstü kiriş üstünü aşıyorsa: kiriş üstü hizasında yatay kırım
                        double uSon = f.Yon > 0 ? h.L : 0;
                        var pSon = h.Eksen.Nokta(uSon / h.L);
                        double dSon = Math.Abs((f.UA + f.Yon * f.Kosu) - uSon);   // son rıhttan hat ucuna (limonluk kirişe kadar uzayabilir)
                        bool enYakin = h.Kollar.All(o => o == f || Math.Abs(o.UA + o.Yon * o.Kosu - uSon) > dSon);
                        bool betonda = A.Mesnetler.Any(q => q.Uzaklik(pSon) < 0.10) && enYakin && dSon < 0.60;
                        double zKiris = f.K.Z1;                                     // kiriş üstü = kat kotu
                        if (betonda && Arasinda && f.ZUst > zKiris + 1e-4)
                        {
                            f.ZUst = zKiris;
                            double wk = (zKiris - f.T0) / f.Egim;                    // eğik üst kenarın kiriş üstüne indiği yer
                            if (wk < f.W1) f.W1 = Math.Max(f.W0 + 0.01, wk);
                            f.Kirim = true;
                        }
                    }
                    if (f.K.IlkRiht == 0 && G.BetonRihtSayisi > 0)
                    {
                        // betonarme rıhtlar (altlıkta çizilmez): limon, ilk çelik rıhtın hemen gerisinde, beton rıhtları karşılayan düşey ayakla
                        // döşemeye iner (ayak limonla aynı kesit; ön yüzü ilk çelik rıht hizasında, beton basamakların arkasında)
                        double hl = h.H;
                        f.W0 = 0; f.AyakW = hl / 2; f.KesikBas = false;
                        h.AyakU0 = f.UA; h.AyakU1 = f.UA + f.Yon * hl; h.AyakU = f.UA + f.Yon * f.AyakW;
                        if (h.AyakU0 > h.AyakU1) (h.AyakU0, h.AyakU1) = (h.AyakU1, h.AyakU0);
                        // parça ayağın dış yüzünden başlar
                        for (int q = 0; q < h.Parcalar.Count; q++)
                        {
                            var (p0, p1) = h.Parcalar[q];
                            if (h.AyakU < p0 - 0.05 || h.AyakU > p1 + 0.05) continue;
                            h.Parcalar[q] = f.Yon > 0 ? (h.AyakU0, p1) : (p0, h.AyakU1);
                        }
                    }
                }
            foreach (var h in Hatlar) h.Model = this;

            // düğümler ve çubuklar (ana kirişler önce: birleşim düğümü ana kirişin kotundadır)
            foreach (var hat in Hatlar.OrderByDescending(x => x.KolonSayisi).ThenByDescending(x => x.L).ThenBy(x => x.No))
            {
                var ek = hat.Eksen; double boy = hat.L;
                var t = new List<double> { 0, boy };
                t.AddRange(hat.Birlesimler.Select(b => b.U));
                foreach (var p in A.Kolonlar.Concat(A.Mesnetler)) { var (tp, d) = ek.Yakin(p); if (d < 0.06) t.Add(tp * boy); }
                if (Arasinda)
                    foreach (var b0 in Bolgeler.Where(q => !q.Sahanlik && !q.Beton)) { var (tb, db) = ek.Yakin(b0.Merkez); if (db < b0.Kose.Max(k => k.Uzaklik(b0.Merkez)) && tb > 1e-3 && tb < 1 - 1e-3) t.Add(tb * boy); }
                foreach (var f in hat.Kollar) foreach (double w in new[] { f.W0, f.W1 }) { double u = f.UA + f.Yon * w; if (u > 0.008 && u < boy - 0.008) t.Add(u); }
                // limonu olmadığı bir kolun altından geçen hat: kol başı / sonu kırıkları
                int ns = Math.Max(60, (int)(boy / 0.01));
                double Fs(double tt) => YolS(ek.Nokta(tt)).S;
                foreach (var kol in Kollar.Where(k => !hat.Kollar.Any(f => f.K == k)))
                    foreach (var v in new[] { kol.S0, kol.S1 })
                    {
                        int Isaret(double tt) { double f = Fs(tt) - v; return Math.Abs(f) < 1e-6 ? 0 : Math.Sign(f); }
                        int s0 = Isaret(0);
                        for (int q = 1; q <= ns; q++)
                        {
                            double a = (double)(q - 1) / ns, b = (double)q / ns; int s1 = Isaret(b);
                            if (s0 != s1)
                            {
                                int sa = s0;
                                for (int it = 0; it < 40; it++) { double m = (a + b) / 2; if (Isaret(m) == sa) a = m; else b = m; }
                                t.Add((a + b) / 2 * boy);
                            }
                            s0 = s1;
                        }
                    }
                t.Sort();
                if (!double.IsNaN(hat.AyakU)) { t.Add(hat.AyakU); double ua = hat.AyakU; bool ileri = hat.Kollar.First(f => f.Ayakli).Yon > 0; t = t.Where(v => ileri ? v >= ua - 1e-9 : v <= ua + 1e-9).ToList(); t.Sort(); }
                foreach (var v in t) if (hat.Kiriklar.Count == 0 || v - hat.Kiriklar[^1] > 0.008) hat.Kiriklar.Add(v); else if (v >= boy) hat.Kiriklar[^1] = boy;
                Dugum once = null; int parca = 0;
                foreach (var u in hat.Kiriklar)
                {
                    var p2 = ek.Nokta(u / boy);
                    double ust = u <= 1e-9 ? hat.Ust(u, 1) : u >= boy - 1e-9 ? hat.Ust(u, -1) : Math.Max(hat.Ust(u, -1), hat.Ust(u, 1));
                    var d = DugumAl(new P3(p2.X, p2.Y, Math.Max(ust - hat.H / 2, G.AltKot)));   // döşemeye oturan ayak zemin altına inmez
                    hat.Ana.Add((u / boy, d));
                    if (once != null && once != d)
                    {
                        double l = (d.P - once.P).Boy; int bol = Math.Max(1, (int)Math.Ceiling(l / Math.Max(G.AgBoyu, 0.05)));
                        bool egik = Math.Abs(d.P.Z - once.P.Z) > 0.01 * l;
                        var ks = hat.ElleKesit ? hat.K : egik || hat.Kollar.Count > 0 ? Limon : Sahanlik;
                        var onceki = once;
                        for (int q = 1; q <= bol; q++)
                        {
                            var sonraki = q == bol ? d : DugumAl(once.P + (d.P - once.P) * ((double)q / bol));
                            var e = ElemanEkle(onceki, sonraki, ks, egik ? ElemanTuru.Limon : ElemanTuru.Sahanlik);
                            e.Hat = hat.No; e.Parca = parca;
                            hat.Elemanlar.Add(e);
                            if (hat.Dugumler.Count == 0) hat.Dugumler.Add(onceki);
                            hat.Dugumler.Add(sonraki);
                            onceki = sonraki;
                        }
                        parca++;
                    }
                    once = d;
                }
                if (!double.IsNaN(hat.AyakU))
                {
                    // düşey ayak: limon başı düğümünden zemine (döşeme mesnedi)
                    var ust = hat.Ana.OrderBy(q => Math.Abs(q.T * boy - hat.AyakU)).First().D;
                    var alt = new Dugum { No = Dugumler.Count, P = new P3(ust.P.X, ust.P.Y, G.AltKot), Mesnet = "Döşeme" };
                    Dugumler.Add(alt);
                    var e = ElemanEkle(alt, ust, hat.ElleKesit ? hat.K : Limon, ElemanTuru.Limon); e.Hat = hat.No; e.Parca = 999;
                    hat.Elemanlar.Insert(0, e); hat.Dugumler.Insert(0, alt); hat.AyakDugum = alt; hat.AyakEleman = e;
                }
            }
        }

        /// <summary>
        /// Limonlar arasındaki basamaklar köşebentle iki limona kaynaklıdır: her çelik basamak, ortasındaki limon düğümlerini bağlayan
        /// çubuk olarak modele girer (basamak kesiti: sac + bükümler; yatayda geniş). Limonları yanal ve burulmaya karşı birbirine bağlar.
        /// Yükleri ve öz ağırlığı ayrıca (yüzey yükü olarak) alındığından bu çubuklara yük verilmez.
        /// </summary>
        private void BasamakBaglari()
        {
            double b = Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Average() * 1000;
            double t = G.BasamakTipi == BasamakTipi.BukmeSac ? G.BasamakSacT : 30, hb = Math.Max(BukumH * 1000, t); int nb = G.BasamakTipi == BasamakTipi.BukmeSac ? Math.Clamp(G.BasamakBukumSayisi, 0, 2) : 0;
            double a1 = b * t, a2 = nb * (hb - t) * t, alan = a1 + a2, yb = (a1 * t / 2 + a2 * (t + (hb - t) / 2)) / alan;
            double ix = b * t * t * t / 12 + a1 * Math.Pow(yb - t / 2, 2) + nb * t * Math.Pow(hb - t, 3) / 12 + a2 * Math.Pow(t + (hb - t) / 2 - yb, 2);
            var ks = new Kesit { Ad = "Basamak", Tur = KesitTuru.Kutu, H = hb, B = b, Tw = t, Tf = t, A = alan, Ix = ix, Iy = t * b * b * b / 12, J = (b + 2 * hb) * t * t * t / 3 };
            var hatlar = Hatlar.Where(h => h.Egimli).ToList();
            foreach (var bo in Bolgeler.Where(q => !q.Sahanlik && !q.Beton))
            {
                var c = bo.Merkez; double r = bo.Kose.Max(k => k.Uzaklik(c));
                var uc = new List<(Dugum D, double S)>();
                foreach (var h in hatlar)
                {
                    var d = h.Dugumler.OrderBy(q => q.P.Plan.Uzaklik(c)).FirstOrDefault();
                    if (d == null || d.P.Plan.Uzaklik(c) > r) continue;
                    uc.Add((d, 0));
                }
                if (uc.Count < 2) continue;
                // basamak boyunca sırala
                var yon = (uc[1].D.P.Plan - uc[0].D.P.Plan).Birim;
                var sirali = uc.Select(q => (q.D, S: P2.Nokta(q.D.P.Plan - c, yon))).OrderBy(q => q.S).ToList();
                for (int i = 0; i + 1 < sirali.Count; i++)
                {
                    if (sirali[i].D == sirali[i + 1].D) continue;
                    var e = ElemanEkle(sirali[i].D, sirali[i + 1].D, ks, ElemanTuru.Basamak);
                }
            }
        }

        /// <summary>Sahanlıktan geçen kolona bağlanan kiriş uçları: çift kesme lamalı bulonlu birleşim — eğilme momenti aktarılmaz (burulma ve kuvvetler aktarılır).</summary>
        private void KolonUclariniMafsalla()
        {
            if (!G.KolonLimonMafsalli) return;
            foreach (var kb in Kolonlar.Where(k => k.Bas != null))
                foreach (var e in Elemanlar.Where(x => x.Hat >= 0))
                {
                    if (e.I == kb.Ust) e.MafsalI = true;
                    if (e.J == kb.Ust) e.MafsalJ = true;
                }
        }

        private void KolonlariKur()
        {
            var kirisDugum = Elemanlar.SelectMany(e => new[] { e.I, e.J }).Distinct().ToList();
            foreach (var p in A.Kolonlar)
            {
                var ust = kirisDugum.OrderBy(d => d.P.Plan.Uzaklik(p)).FirstOrDefault();
                if (ust == null || ust.P.Plan.Uzaklik(p) > 0.07) { Uyarilar.Add($"Kolon ({Altlik.N(p.X)}; {Altlik.N(p.Y)}) bir kiriş eksenine oturmuyor: dikkate alınmadı."); continue; }
                double boy = ust.P.Z - G.AltKot;
                if (boy < 0.10) { Uyarilar.Add($"Kolon ({Altlik.N(p.X)}; {Altlik.N(p.Y)}) alt kot seviyesinde: dikkate alınmadı."); continue; }
                var kb = new KolonB { No = Kolonlar.Count, Ad = "S" + (Kolonlar.Count + 1), P = ust.P.Plan, Ust = ust }; kb.K = ElleKesitBul(kb.Ad) ?? Kolon;
                var alt = new Dugum { No = Dugumler.Count, P = new P3(ust.P.X, ust.P.Y, G.AltKot), Mesnet = "Kolon ayağı", Ankastre = G.KolonAyagiAnkastre, Ad = kb.Ad };
                Dugumler.Add(alt); kb.Alt = alt;
                int bol = Math.Max(2, (int)Math.Ceiling(boy / 0.5));
                var onceki = alt;
                for (int q = 1; q <= bol; q++)
                {
                    Dugum sonraki = ust;
                    if (q < bol) { sonraki = new Dugum { No = Dugumler.Count, P = new P3(ust.P.X, ust.P.Y, G.AltKot + boy * q / bol) }; Dugumler.Add(sonraki); }
                    var e = ElemanEkle(onceki, sonraki, kb.K, ElemanTuru.Kolon); e.Kolon = kb.No;
                    kb.Elemanlar.Add(e);
                    onceki = sonraki;
                }
                // betonarme kiriş üstündeki kolon: kat arasında alt kat kirişine oturur, sahanlıktan geçip üst kattaki aynı kesitli kirişin altına mesnetlenir
                // (boy = kat yüksekliği − kiriş yüksekliği). Temel üstünde ayak temele oturur, başı yine üst kat kirişinin altındadır.
                kb.Bant = A.KirisBandi(p);
                if (kb.Bant != null)
                {
                    double zBas = G.AltKot + G.KatYuksekligi - kb.Bant.H;
                    if (zBas > ust.P.Z + 0.10)
                    {
                        var bas = new Dugum { No = Dugumler.Count, P = new P3(ust.P.X, ust.P.Y, zBas), Mesnet = "Kolon ayağı", Ankastre = false, Tavan = true, Ad = kb.Ad + "Ü" };
                        Dugumler.Add(bas); kb.Bas = bas;
                        double l2 = zBas - ust.P.Z; int b2 = Math.Max(2, (int)Math.Ceiling(l2 / 0.5));
                        onceki = ust;
                        for (int q = 1; q <= b2; q++)
                        {
                            Dugum sonraki = bas;
                            if (q < b2) { sonraki = new Dugum { No = Dugumler.Count, P = new P3(ust.P.X, ust.P.Y, ust.P.Z + l2 * q / b2) }; Dugumler.Add(sonraki); }
                            var e = ElemanEkle(onceki, sonraki, kb.K, ElemanTuru.Kolon); e.Kolon = kb.No;
                            kb.Elemanlar.Add(e);
                            onceki = sonraki;
                        }
                    }
                    else Uyarilar.Add($"{kb.Ad} kolonu {kb.Bant.Ad} kirişi üstünde ama bağlandığı kiriş kolon başı kotuna ({zBas:0.00}) yakın: kolon kirişe kadar alındı.");
                }
                Kolonlar.Add(kb);
            }
        }

        private void MesnetleriAta()
        {
            int derece(Dugum d) => Elemanlar.Count(e => e.I == d || e.J == d);
            var kirisDugum = Hatlar.SelectMany(h => h.Ana.Select(a => a.D)).Distinct().ToList();
            int mNo = 0;
            foreach (var p in A.Mesnetler)
            {
                var d = kirisDugum.OrderBy(q => q.P.Plan.Uzaklik(p)).FirstOrDefault();
                if (d == null || d.P.Plan.Uzaklik(p) > 0.07) { Uyarilar.Add($"Mesnet noktası ({Altlik.N(p.X)}; {Altlik.N(p.Y)}) bir kiriş eksenine denk gelmiyor: dikkate alınmadı."); continue; }
                if (d.Mesnet != null) continue;
                d.Mesnet = "Betonarme"; d.Ankastre = G.MesnetAnkastre; d.Ad = "M" + (++mNo);
            }
            int kNo = 0;
            foreach (var h in Hatlar.Where(x => x.KomsuUc >= 0))
            {
                var d = h.KomsuUc == 0 ? h.Ana[0].D : h.Ana[^1].D;
                if (d.Mesnet != null || derece(d) != 1) continue;
                d.Mesnet = "Komşu kat"; d.Ad = "KK" + (++kNo);
            }
            if (kNo > 0) Uyarilar.Add($"Kat sahanlığında iki omurga arasındaki {kNo} kiriş varış (üst) seviyesinde alınmış, başlangıç omurgası tarafındaki uçları komşu katın aynı omurgasına mesnet (KK) kabul edilmiştir (tipik kat).");
            foreach (var h in Hatlar)
                foreach (var d in new[] { h.Ana[0].D, h.Ana[^1].D })
                {
                    if (d.Mesnet != null || derece(d) != 1) continue;
                    if (Math.Abs(Kot(d.P.Plan) - G.AltKot) < 0.02) { d.Mesnet = "Döşeme"; d.Ad = "A" + (Dugumler.Count(q => q.Mesnet == "Döşeme")); }
                    else Uyarilar.Add($"{h.Ad} kirişinin ({Altlik.N(d.P.X)}; {Altlik.N(d.P.Y)}) ucu serbest (konsol): mesnet ya da kolon gösterilmemiş.");
                }
            foreach (var hh in Hatlar.Where(x => x.AyakDugum != null)) hh.AyakDugum.Ad = "A" + (Dugumler.Count(q => q.Mesnet == "Döşeme" && !string.IsNullOrEmpty(q.Ad)) + 1);
            // elemana özel mesnet tipi (mafsallı / ankastre)
            foreach (var d in Dugumler.Where(q => q.Mesnet != null)) if (G.ElleAyar(d.Ad)?.Ankastre is bool ank) d.Ankastre = ank;
            // mesnetten yapıya doğru yön (ankraj çekme / basınç ayrımı için)
            foreach (var d in Dugumler.Where(q => q.Mesnet is "Betonarme" or "Döşeme"))
            {
                var e = Elemanlar.FirstOrDefault(x => x.I == d || x.J == d);
                if (e != null) d.IcYon = ((e.I == d ? e.J : e.I).P.Plan - d.P.Plan).Birim;
            }
            if (!Dugumler.Any(d => d.Mesnet != null)) throw new InvalidOperationException("Merdivenin hiç mesnedi yok: MERDIVEN MESNET / MERDIVEN KOLON katmanlarını ve alt kotu kontrol edin.");
        }

        // ------------------------------------------------------------------ yükler
        /// <summary>Bükme sac basamağın plan alanına göre öz ağırlığı (kN/m²).</summary>
        public double BasamakAgirligi()
        {
            if (G.BasamakTipi == BasamakTipi.Hazir) return G.HazirBasamakAgirligi;
            double b = Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Average() * 1000;
            var dp = string.IsNullOrWhiteSpace(G.BasamakDestekProfil) ? null : Profiller.Bul(G.BasamakDestekProfil);
            double destek = dp == null ? 0 : (G.BasamakDestekCift ? 2 : 1) * dp.G * G0 / 1000 / (b / 1000);      // kN/m² (basamak başına bir ya da iki profil)
            if (TekOmurga) destek = Limon.G * G0 / 1000 * (GuseHmm / Limon.H) * 0.45 / (b / 1000);   // iki kama guse (profilin yarısı, l ≈ 0,9·konsol) + yükseltme; basamak alanı başına
            return 78.5 * (G.BasamakSacT / 1000) * (b + G.BasamakBukumSayisi * G.BasamakBukum) / b + destek;
        }

        private void YukleriKur()
        {
            int n = Dugumler.Count * 6;
            FG1 = new double[n]; FG2 = new double[n]; FQ = new double[n]; FQA = new double[n]; FQB = new double[n];
            foreach (var e in Elemanlar)
            {
                double w = e.K.G * G0 / 1000 * e.L;
                FG1[e.I.No * 6 + 2] -= w / 2; FG1[e.J.No * 6 + 2] -= w / 2; WG1 += w;
            }
            var kiris = Elemanlar.Where(e => e.Tur != ElemanTuru.Kolon).Select(e => (E: e, S: new Seg(e.I.P.Plan, e.J.P.Plan))).ToList();
            BasamakG = BasamakAgirligi();
            const double dx = 0.025;
            foreach (var b in Bolgeler.Where(q => !q.Beton))
            {
                double x0 = b.Kose.Min(k => k.X), x1 = b.Kose.Max(k => k.X), y0 = b.Kose.Min(k => k.Y), y1 = b.Kose.Max(k => k.Y);
                int nx = Math.Max(1, (int)Math.Round((x1 - x0) / dx)), ny = Math.Max(1, (int)Math.Round((y1 - y0) / dx));
                double hx = (x1 - x0) / nx, hy = (y1 - y0) / ny;
                var nokta = new List<P2>();
                for (int i = 0; i < nx; i++) for (int j = 0; j < ny; j++) { var p = new P2(x0 + (i + 0.5) * hx, y0 + (j + 0.5) * hy); if (b.Icinde(p)) nokta.Add(p); }
                if (nokta.Count == 0) continue;
                // rıht yüzleri de kaplıysa kolda kaplama (basamak + rıht) / basamak oranında artar
                double bOrt = Kollar.Where(k => k.BasamakSayisi > 0).Select(k => k.BasamakGen).DefaultIfEmpty(0.28).Average();
                double kapKat = G.RihtKapli && !b.Sahanlik ? (bOrt + RihtH) / bOrt : 1;
                double da = b.Alan / nokta.Count;                                 // örnekleme hatası olmadan gerçek alan
                foreach (var p in nokta)
                {
                    Eleman en = null; double enD = double.MaxValue, enT = 0;
                    foreach (var (e, s) in kiris) { var (t, d) = s.Yakin(p); if (d < enD) { enD = d; en = e; enT = t; } }
                    double gb = da * BasamakG, gk = da * G.KaplamaYuku * kapKat, q = da * G.HareketliYuk;
                    FG2[en.I.No * 6 + 2] -= (gb + gk) * (1 - enT); FG2[en.J.No * 6 + 2] -= (gb + gk) * enT;
                    FQ[en.I.No * 6 + 2] -= q * (1 - enT); FQ[en.J.No * 6 + 2] -= q * enT;
                    if (Arasinda)
                    {
                        // yük, kesitin kayma merkezinden e kadar içeride (iç yüz) etkir: M = r × F, r = n·e (yatay), F = (0, 0, −P)
                        var sg = new Seg(en.I.P.Plan, en.J.P.Plan); var ayak = sg.Nokta(enT); var nn = (p - ayak).Birim;
                        double e = en.K.DisMerkezlik / 1000;
                        foreach (var (ff, P) in new[] { (FG2, gb + gk), (FQ, q) })
                        {
                            double mx = -P * e * nn.Y, my = P * e * nn.X;
                            ff[en.I.No * 6 + 3] += mx * (1 - enT); ff[en.J.No * 6 + 3] += mx * enT;
                            ff[en.I.No * 6 + 4] += my * (1 - enT); ff[en.J.No * 6 + 4] += my * enT;
                        }
                    }
                    else if (TekOmurga)
                    {
                        // tek omurga: yük, destek profiliyle omurga eksenine taşınır; dışmerkezlik r = p − eksen ayağı (yatay): M = r × F, F = (0, 0, −P).
                        // Hareketli yük ayrıca omurganın iki yanına ayrı yük durumları olarak (QA: sol, QB: sağ) dağıtılır (tek yan yükleme, burulma).
                        var sg = new Seg(en.I.P.Plan, en.J.P.Plan); var r = p - sg.Nokta(enT);
                        var yan = P2.Capraz(sg.Yon, r) >= 0 ? FQA : FQB;
                        yan[en.I.No * 6 + 2] -= q * (1 - enT); yan[en.J.No * 6 + 2] -= q * enT;
                        foreach (var (ff, P) in new[] { (FG2, gb + gk), (FQ, q), (yan, q) })
                        {
                            double mx = -P * r.Y, my = P * r.X;
                            ff[en.I.No * 6 + 3] += mx * (1 - enT); ff[en.J.No * 6 + 3] += mx * enT;
                            ff[en.I.No * 6 + 4] += my * (1 - enT); ff[en.J.No * 6 + 4] += my * enT;
                        }
                    }
                    WBasamak += gb; WKaplama += gk; WQ += q;
                    if (en.Hat >= 0) { Hatlar[en.Hat].YukG += gb + gk; Hatlar[en.Hat].YukQ += q; }
                }
            }
            // korkuluk: bir yanı boşlukta kalan (kenar) kirişler
            foreach (var (e, s) in kiris)
            {
                var m = s.Orta; var nrm = s.Yon.Dik;
                bool a = Bolgeler.Any(b => b.Icinde(m + nrm * 0.30)), c = Bolgeler.Any(b => b.Icinde(m - nrm * 0.30));
                e.Kenar = a != c;
                double kat = 1;
                if (TekOmurga && e.Hat >= 0 && Hatlar[e.Hat].Egimli) { e.Kenar = true; kat = e.Tur == ElemanTuru.Limon ? 2 : 1; }   // tek omurga: basamağın iki ucunda korkuluk (dengeli), sahanlıkta dış kenar
                if (!e.Kenar || G.KorkulukYuku <= 0) continue;
                double w = G.KorkulukYuku * e.L * kat;
                FG2[e.I.No * 6 + 2] -= w / 2; FG2[e.J.No * 6 + 2] -= w / 2; WKorkuluk += w;
                if (e.Hat >= 0) Hatlar[e.Hat].YukG += w;
            }
        }

        public double ToplamAlan => Bolgeler.Sum(b => b.Alan);
    }
}
