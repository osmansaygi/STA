using System.Globalization;

namespace CelikPrefabrik
{
    public enum ParcaTuru { AltRay, UstRay, Dikme, KenarDikme, YastikDikme, Kriple, Lento, Denizlik, Kusak, Capraz, LentoOrgu }

    /// <summary>Panel parçası (panel görünüşünde): eksen (X0,Z0)–(X1,Z1) mm; Adet: aynı yerde yan yana profil sayısı (kutu lento, çift dikme).</summary>
    public sealed class Parca
    {
        public ParcaTuru Tur; public CKesit K; public double X0, Z0, X1, Z1; public int Adet = 1; public bool Yatik;   // Yatik: kafes lento başlığı (görünüşte başlık genişliği kadar)
        public double Gen, Kal;   // Gen/Kal: şerit
        public double Boy => Math.Sqrt((X1 - X0) * (X1 - X0) + (Z1 - Z0) * (Z1 - Z0));
        public string Kod => Tur switch
        {
            ParcaTuru.AltRay => "AR", ParcaTuru.UstRay => "ÜR", ParcaTuru.Dikme => "D", ParcaTuru.KenarDikme => "KD", ParcaTuru.YastikDikme => "YD", ParcaTuru.Kriple => "KR",
            ParcaTuru.Lento => "L", ParcaTuru.Denizlik => "DN", ParcaTuru.Kusak => "K", ParcaTuru.Capraz => "Ç", _ => "LÖ",
        };
        public static string TurAd(ParcaTuru t) => t switch
        {
            ParcaTuru.AltRay => "Alt ray", ParcaTuru.UstRay => "Üst ray", ParcaTuru.Dikme => "Dikme", ParcaTuru.KenarDikme => "Boşluk kenar dikmesi", ParcaTuru.YastikDikme => "Lento altı (yastık) dikmesi",
            ParcaTuru.Kriple => "Kısa dikme (lento üstü / denizlik altı)", ParcaTuru.Lento => "Lento", ParcaTuru.Denizlik => "Denizlik rayı", ParcaTuru.Kusak => "Yatay kuşak", ParcaTuru.Capraz => "Çapraz", _ => "Kafes lento örgüsü",
        };
    }

    /// <summary>Çelik kaba boşluk (duvar / panel yerel x, mm; Alt–Ust döşemeden).</summary>
    public sealed class CBosluk
    {
        public double X0, X1, Alt, Ust; public bool Kapi; public string Ad = ""; public bool KafesLento; public int LentoAdet = 2, KenarAdet = 1; public CKesit LentoK;
        public double Gen => X1 - X0;
    }

    public sealed class Panel
    {
        public string Ad; public CelikDuvar D; public double X0, X1;   // duvar yerel
        public double L => X1 - X0;
        public List<Parca> Parcalar = new();
        public List<CBosluk> Bosluklar = new();       // panel yerel
        public List<(double X0, double X1)> Capraz = new();   // panel yerel
        public List<(double X, bool Cekme)> Ankraj = new();   // panel yerel
        public List<double> CiftX = new();
        public List<double> MakasX = new();           // üstüne oturan makasların panel yerel konumu
        public double Kg => Parcalar.Sum(p => p.K != null ? p.Boy / 1000 * p.K.G * p.Adet : p.Boy / 1000 * p.Gen * p.Kal * 7850e-6);
    }

    /// <summary>Çelik duvar hattı: mimari duvarın içindeki çelik bant. S0 &lt; S1 çelik yüzleri (dik koordinat), A0 &lt; A1 çelik uçları (boyuna), mm, yapı yerel.</summary>
    public sealed class CelikDuvar
    {
        public MimariDuvar M; public bool Yatay, Dis; public int DisYon;
        public double S0, S1, A0, A1; public CKesit Dikme, Ray; public string Ad = "";
        public List<CBosluk> Bosluklar = new();
        public List<Panel> Paneller = new();
        public List<(double X0, double X1)> Capraz = new();
        public List<double> MakasX = new(), CiftMakasX = new(), MakasAlan = new();
        public bool Tasiyici;                 // makas mesnedi
        public double L => A1 - A0;
        public double Eksen => (S0 + S1) / 2;
        public (double X, double Y) Nokta(double x, double dik = 0) => Yatay ? (A0 + x, Eksen + dik) : (Eksen + dik, A0 + x);
    }

    public sealed class Ankraj { public double X, Y; public bool Cekme; public CelikDuvar D; public bool HatilUstunde = true; }

    public enum CubukTuru { UstBaslik, AltBaslik, Dikme, Capraz }
    public sealed class MakasCubuk { public int I, J; public CubukTuru Tur; public int No; }

    /// <summary>
    /// Makas (düzlem kafes): düğümler (u, z) mm; u = 0 baş mesnet, Span son mesnet. Tek: tek eğimli (yarım / kırım makası), baş ucu duvarda, son ucu taşıyan makasta.
    /// P0 – P1: çatı yerel koordinatında (u açıklık, v boyuna) makasın plan ekseni. B0 – B1: baş ve son uçtaki yük genişliği (mm, arası doğrusal).
    /// </summary>
    public sealed class Makas
    {
        public string Tip = "", Ad = ""; public double Span, Yukseklik, Egim; public bool Uc, Cift, Tek, Kirim;
        public List<(double U, double Z)> Dugum = new();
        public List<MakasCubuk> Cubuk = new();
        public int MesnetSol, MesnetSag, TepeDugum = -1;
        public List<int> UstDugumler = new(), AltDugumler = new();
        public double Kuyruk;                  // saçak çıkması (makas ekseni boyunca yatay, mm)
        public (double U, double V) P0, P1;
        public double B0, B1, TepeAlan;        // TepeAlan: tepe düğümüne ek tekil yük alanı (mm², çift makasa oturan kırım / yarım makaslar)
        public double Konum => P0.V;
        public double YukGen(double x) => B0 + (B1 - B0) * (Span > 0 ? x / Span : 0);
        public double Yayili => (B0 + B1) / 2;
        /// <summary>Baş (duvar) mesnedine gelen plan alanı (mm²): lento ve dikme yükleri için.</summary>
        public double MesnetAlan => Tek ? Span * (2 * B0 + B1) / 6 + B0 * Kuyruk : Yayili * (Span / 2 + Kuyruk) + TepeAlan / 2;
    }

    /// <summary>Hesapla belirlenen düzen: boşluk lento / kenar dikmesi ayarları, doğrultu başına çapraz gözü sayısı, kafes çapraz hücre sayısı.</summary>
    public sealed class YapiAyar
    {
        public Dictionary<string, BoslukAyar> Bosluk = new();
        public int GozX = 4, GozY = 4, Hucre = 1;
    }

    /// <summary>Yapının çelik modeli: duvarlar → paneller, çapraz gözleri, ankrajlar, makaslar, çatı geometrisi.</summary>
    public sealed partial class YapiModel
    {
        public readonly MimariPlan Mim; public readonly TemelAltlik Tem; public readonly PrefabrikGirdi G;
        public readonly Sac Sac; public readonly double Mod, H;
        /// <summary>Çelik tabanı (alt ray altı) kotu, m: mimarideki su basman kotu; yoksa temel hatılı üst kotu; yoksa 0.</summary>
        public double TabanKot;
        public List<CelikDuvar> Duvarlar = new(); public List<Panel> Paneller = new(); public List<Ankraj> Ankrajlar = new(); public List<Makas> Makaslar = new();
        public List<string> Uyarilar = new(), Notlar = new();
        public double Cx0, Cy0, Cx1, Cy1;                 // çelik dış dikdörtgeni
        public bool AciklikX;                             // makas açıklığı x doğrultusunda
        public double Aciklik, Uzunluk, Egim, Topuk = 250, Sacak, MahyaZ, YarimAralik;
        public CKesit DisDikme, IcDikme, MBaslik, MOrgu, AsikK, TavanK; public double Bf;
        /// <summary>İç içe (inline) makas: başlık C gövdesi yatay (üstte ağzı aşağı, altta ağzı yukarı), örgü başlık kanatlarının arasına girer.
        /// BasDer: başlığın makas düzlemindeki derinliği (kanat B); BasGen: makasın yanal genişliği (gövde H).</summary>
        public double BasDer => MBaslik.B; public double BasGen => MBaslik.H;
        /// <summary>Tavan aşığı. C seçilmişse makas alt başlığı gibi YATIK C: gövde altta yatay (alt yüzü alt başlık alt yüzüyle aynı kotta; tavan levhası
        /// buna vidalanır), kanatlar yukarı ve kanat yüksekliği = alt başlık derinliği (başlığı geçmez). Uçta gövde kesilir, iki kanat 90° yanlara açılıp
        /// alt başlık kanadının dış yüzüne oturur (iki kulak, her birinde 1 vida). Gövde genişliği 50–100 mm ve sac kalınlığı (≥ 0,75) hesapla en hafif seçilir.
        /// Şapka seçilmişse başlık derinliğine sığdırılır.</summary>
        public CKesit TavanKesit(CKesit k)
        {
            if (k == null || k.Tur != KesitTuru.C) return SigdirAsik(k, "Tavan aşığı", 0.75);
            double bb = Math.Floor(BasDer + 1e-6), hh = Math.Clamp(Math.Round(k.H / 10) * 10, 50, 100), tt = Math.Max(0.75, k.T), cc = Math.Min(12, Math.Floor(bb / 3));
            return CKesit.Olustur(KesitTuru.C, hh, bb, cc, tt);
        }
        /// <summary>Tavan aşığı yatık C mi; planda genişliği (yatık C'de gövde) ve düşey yüksekliği (yatık C'de kanat).</summary>
        public bool TavanYatik => TavanK?.Tur == KesitTuru.C;
        public double TavanGen => TavanYatik ? TavanK.H : TavanK.B;
        public double TavanYuk => TavanYatik ? TavanK.B : TavanK.H;
        /// <summary>Makas başlık derinliğine (BasDer) sığan aşık: yüksekliği aşan profil yerine sığan en yüksek şapka (Ω), kalınlık en yakın büyük.</summary>
        public CKesit SigdirAsik(CKesit k, string ad, double tMin)
        {
            if (k == null || k.H <= BasDer + 0.5) return k;
            var hat = AsikUygunlar(BasDer).Where(q => q.T >= tMin - 1e-6).OrderByDescending(q => q.H).ThenBy(q => q.T).FirstOrDefault()
                      ?? AsikUygunlar(BasDer).OrderByDescending(q => q.H).ThenByDescending(q => q.T).FirstOrDefault();
            if (hat == null) { Uyarilar.Add($"{ad} {k.Gorunen} makas başlık derinliğinden ({BasDer:0} mm) yüksek; sığan profil bulunamadı."); return k; }
            Notlar.Add($"{ad} {k.Gorunen} (yükseklik {k.H:0} mm) makas başlık derinliğini ({BasDer:0} mm) aşıyordu; başlık derinliğine sığan şapka {hat.Gorunen} alındı.");
            return hat;
        }
        /// <summary>Başlık derinliğine sığan aşık adayları (şapka Ω ve C), hafiften ağıra.</summary>
        public static IEnumerable<CKesit> AsikUygunlar(double derinlik) => CKesit.SapkaListe().Where(q => q.H <= derinlik + 0.5).OrderBy(q => q.G);
        /// <summary>Tavan aşıkları: makas alt başlıkları arasında, tavan kotunda (kaplama vidalama hattı; alt başlığı yanal tutar).</summary>
        public List<(double U0, double V0, double U1, double V1)> TavanAsiklar = new();
        public double HatilGen, Fck;
        public bool KafesCapraz; public int Hucre = 1, AdayX, AdayY;
        /// <summary>Aşık parçaları (makas aralarında): çatı yerel (u, v) uçları ve çatı düzlemindeki kotu için saçak çizgisinden yatay uzaklık.</summary>
        public List<(double U0, double V0, double U1, double V1, double D)> Asiklar = new();   // makas üstünden sürekli parçalar
        /// <summary>Aşık sıraları arası yatay (plan) aralık, mm; ilk sıra saçak ucundan, son sıra mahyadan AsikUcPay içeride.</summary>
        public double AsikPlanAralik; public const double AsikUcPay = 50;
        /// <summary>Aşık makas üstünde: en büyük mesnet aralığı (mm), aşık–makas kesişim sayısı (her birinde 2 vida), makas üstündeki ek sayısı; parça boyu sınırı.</summary>
        public double AsikAciklik; public int AsikKesisim, AsikEk; public const double AsikParcaMax = 6000;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public readonly YapiAyar Duzen;
        public Dictionary<string, BoslukAyar> Ayar => Duzen.Bosluk;
        public YapiModel(MimariPlan mim, TemelAltlik tem, PrefabrikGirdi g, YapiAyar duzen = null)
        {
            Duzen = duzen ?? new();
            Mim = mim; Tem = tem; G = g; Sac = Sac.Bul(g.Celik); Mod = g.ModulMm; H = Math.Round(g.DuvarYukseklik * 1000);
            Egim = g.Egim / 100; Sacak = g.Sacak * 1000;
            if (g.CatiMimariden && mim.CatiEgim is double ce && ce >= 5 && ce <= 100) Egim = ce / 100;
            if (g.CatiMimariden && mim.CatiSacak is double cs && cs >= 0 && cs <= 1500) Sacak = cs;
            KafesCapraz = g.KafesCapraz; Hucre = KafesCapraz ? Math.Max(1, Duzen.Hucre) : 1;
            MBaslik = CKesit.Coz(g.MakasBaslik) ?? CKesit.Olustur(KesitTuru.C, 100, 50, 15, 1.5); MOrgu = CKesit.Coz(g.MakasOrgu) ?? CKesit.Olustur(KesitTuru.C, 100, 50, 15, 1.2);
            AsikK = CKesit.Coz(g.Asik) ?? CKesit.Olustur(KesitTuru.C, 100, 60, 15, 1.0); TavanK = CKesit.Coz(g.TavanAsik) ?? AsikK;
            // iç içe makasta başlık derinliği B kadardır: aşık / tavan aşığı yüksekliği bunu aşmamalı (üst aşık üst yüzü, tavan aşığı alt yüzü başlıkla aynı hizada)
            TavanK = TavanKesit(TavanK);   // aşık makas üst başlığının ÜSTÜNDEN sürekli geçer: yükseklik sınırı yok; tavan aşığı alt başlıklar arasında (başlık derinliğini aşamaz)
            if (MBaslik.Tur != KesitTuru.C || MOrgu.Tur != KesitTuru.C) throw new InvalidOperationException("Makas başlık ve örgü profilleri dudaklı C olmalıdır (ör. C89x41x11x1.2).");
            TabanKot = mim.KotDoseme ?? tem?.HatilUstKot ?? 0;
            if (mim.KotDoseme is double kd && tem?.HatilUstKot is double kh && Math.Abs(kd - kh) > 0.005)
                Uyarilar.Add($"Mimari su basman kotu ({kd:+0.00}) ile temel hatılı üst kotu ({kh:+0.00}) farklı; çelik tabanı su basman kotunda alındı, hatıl kotunu kontrol edin.");
            // kat (duvar) yüksekliği mimari kotlardan: saçak kotu = duvarın bittiği, tavanın / makas alt başlığının oturduğu kot (mimari kesit); H = saçak − su basman
            if (g.CatiMimariden && mim.KotSacak is double ks)
            {
                double taban = TabanKot, kap = AsikK.H * Math.Sqrt(1 + Egim * Egim);   // mimari mahya = aşık üst yüzünün mahyadaki kotu (aşık makas üst başlığının üstünde; kaplama hariç)
                double hm = Math.Round((ks - taban) * 1000 / 10) * 10;
                if (hm >= 2200 && hm <= 4500)
                {
                    H = hm;
                    // makas topuğu mimari mahya kotuna göre (mahya mimariyle birebir): mahya = taban + H + başlık + topuk + eğim·(açıklık/2) + kaplama
                    if (mim.KotMahya is double kmh)
                    {
                        double yari = Math.Min(Mim.Gen, Mim.Boy) / 2 - G.DisPay, kos = Math.Sqrt(1 + Egim * Egim);
                        double tp = (kmh - taban) * 1000 - H - BasDer / 2 - BasDer / 2 * kos - kap - Egim * yari;
                        Topuk = Math.Max(0, Math.Round(tp));   // mahya mimariyle aynı; küçük topukta başlıklar mesnette birbirine bindirilir
                        // saçak çıkıntısı çatı planından; çatı mahyadan eğimle iner, saçak ucu kotu bundan çıkar (mimari kenar kotu esas alınmaz)
                        double ucK = taban + (H + BasDer / 2 + Topuk - Egim * Sacak + BasDer / 2 * kos + kap) / 1000;
                        Notlar.Add($"Çatı mahyadan (+{kmh:0.00}) %{Egim * 100:0.#} eğimle iner; saçak çıkıntısı çatı planından {Sacak:0} mm, saçak ucu aşık üstü {ucK:+0.00} (mimari kenar kotları esas alınmadı).");
                    }
                    string mahya = mim.KotMahya is double km ? $"; makas topuğu {Topuk:0} mm, mahyada aşık üst kotu {taban + (H + BasDer / 2 + Topuk + Egim * (Math.Min(Mim.Gen, Mim.Boy) / 2 - G.DisPay) + BasDer / 2 * Math.Sqrt(1 + Egim * Egim) + kap) / 1000:+0.00} (mimari {km:+0.00})" : "";
                    Notlar.Add($"Duvar yüksekliği mimari kotlardan alındı: duvar üstü (saçak kotu) {ks:+0.00} − çelik tabanı {taban:+0.00} → H = {H / 1000:0.00} m (formdaki {g.DuvarYukseklik:0.00} m yerine){mahya}.");
                }
            }
            DuvarlariKur(); BosluklariKur(); CaprazSec(); MakaslariKur(); CaprazHizala(); MarkizleriKur(); PanelleriKur(); AnkrajlariKur(); CatiMetraj();
        }

        // ------------------------------------------------------------------ duvarlar
        /// <summary>Kafes çapraz gözü uç dikmesi: duvar dikmesiyle aynı gövde / kanat, sac kalınlığı max(duvar, UcT). Katalogda aynı gövde ve kanatta o kalınlık varsa katalog kesiti.</summary>
        public CKesit UcKesit(CKesit k)
        {
            double t = PrefabrikGirdi.Sayi(G.UcT, 0);
            if (k == null || t <= k.T + 1e-6) return k;
            var kat = CKesit.CListe().Where(q => Math.Abs(q.H - k.H) < 0.6 && Math.Abs(q.B - k.B) < 0.6 && q.T >= t - 1e-6).OrderBy(q => q.T).FirstOrDefault();
            return kat ?? CKesit.Olustur(k.Tur, k.H, k.B, k.C, t);
        }

        private CKesit DikmeSec(double cekirdek, string ad, string t, bool dis, MimariDuvar m)
        {
            var el = CKesit.Coz(ad);
            if (el != null && el.Tur == KesitTuru.C)
            {
                // gövde kesinlikle duvar kalınlığında: formdaki kesit farklı gövdeli ise yalnız kalınlığı alınır
                if (Math.Abs(el.H - cekirdek) <= 0.6) return el;
                string not = $"Formdaki {(dis ? "dış" : "iç")} dikme {el.Gorunen} gövdesi ({el.H:0} mm) duvar kalınlığından ({cekirdek:0} mm) farklı; gövde duvar kalınlığında, kalınlık {el.T:0.0#} mm alındı.";
                if (!Notlar.Contains(not)) Notlar.Add(not);
                t = el.T.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            var b = CKesit.Sigan(cekirdek);
            if ((b == null || b.Value.H < cekirdek - 5) && cekirdek >= 40)   // katalogda duvar kalınlığına eşit gövde yoksa o ölçüde rulo profil
            {
                // Hekim kataloğunda sığan gövde yok: rulo şekillendirmeyle her ölçüde üretilen C (Kare Profil: gövde 40–400, başlık 35–100, dudak 13–30, t ≥ 1,5)
                double hk = Math.Floor((cekirdek + 0.6) / 5) * 5;
                string not = $"{m.Kalinlik / 10:0.#} cm {(dis ? "dış" : "iç")} duvar çekirdeği {cekirdek:0} mm: C{hk:0}x40x13 rulo şekillendirme profili kullanıldı (Kare Profil, gövde 40–400 mm, t ≥ 1,5 mm).";
                if (!Notlar.Contains(not)) Notlar.Add(not);
                return CKesit.Olustur(KesitTuru.C, hk, 40, 13, Math.Max(1.5, PrefabrikGirdi.Sayi(t, 1.5)));
            }
            if (b == null)
            {
                b = CKesit.CBoyutlar[0];
                double pay = (m.Kalinlik - b.Value.H) / (dis ? 1 : 2);
                string not = dis ? $"{m.Kalinlik / 10:0.#} cm dış duvara katalogdaki en küçük C ({b.Value.H:0}) kaplama payıyla sığmıyor; çelik {b.Value.H:0} mm, kalan kaplama payı {pay:0} mm."
                                 : $"{m.Kalinlik / 10:0.#} cm iç duvarlarda katalogdaki en küçük C gövdesi ({b.Value.H:0} mm) kullanıldı; iki yüzde kaplama payı {pay:0} mm kalır (her yüzde tek kat 12,5 mm alçı levha). Daha kalın iç kaplama için duvar kalınlığı artırılmalıdır.";
                if (pay < 12.5) { if (!Uyarilar.Contains(not + " Kaplama bu paya sığmaz.")) Uyarilar.Add(not + " Kaplama bu paya sığmaz."); }
                else if (!Notlar.Contains(not)) Notlar.Add(not);
            }
            return CKesit.KatalogC(b.Value.H, PrefabrikGirdi.Sayi(t, 1.5)) ?? CKesit.Olustur(KesitTuru.C, b.Value.H, b.Value.B, b.Value.C, PrefabrikGirdi.Sayi(t, 1.5));
        }

        private void DuvarlariKur()
        {
            double dp = G.DisPay, ip = G.IcPay;
            Cx0 = dp; Cy0 = dp; Cx1 = Mim.Gen - dp; Cy1 = Mim.Boy - dp;
            double disKal = Mim.Duvarlar.Where(d => d.Dis).Select(d => d.Kalinlik).DefaultIfEmpty(200).Min();
            foreach (var m in Mim.Duvarlar)
            {
                var d = new CelikDuvar { M = m, Yatay = m.Yatay, Dis = m.Dis, DisYon = m.DisYon };
                bool kalinIc = !m.Dis && m.Kalinlik >= disKal - 5;
                double cekirdek = m.Dis || kalinIc ? m.Kalinlik - dp - ip : m.Kalinlik - 2 * ip;
                d.Dikme = DikmeSec(cekirdek, m.Dis || kalinIc ? G.DisDikme : G.IcDikme, m.Dis || kalinIc ? G.DisT : G.IcT, m.Dis, m);
                if (m.Dis) { if (m.DisYon > 0) { d.S1 = m.F1 - dp; d.S0 = d.S1 - d.Dikme.H; } else { d.S0 = m.F0 + dp; d.S1 = d.S0 + d.Dikme.H; } }
                else { d.S0 = m.Eksen - d.Dikme.H / 2; d.S1 = d.S0 + d.Dikme.H; }
                d.Ray = CKesit.Ray(d.Dikme, d.Dikme.T);
                d.A0 = m.A0; d.A1 = m.A1;
                Duvarlar.Add(d);
            }
            DisDikme = Duvarlar.Where(d => d.Dis).OrderByDescending(d => d.L).First().Dikme;
            IcDikme = Duvarlar.Where(d => !d.Dis).GroupBy(d => d.Dikme.Ad).OrderByDescending(g => g.Sum(d => d.L)).FirstOrDefault()?.First().Dikme ?? DisDikme;
            Bf = DisDikme.B;
            bool uzunYatay = Mim.Gen >= Mim.Boy;
            // uçların kırpılması
            foreach (var w in Duvarlar)
                foreach (int uc in new[] { -1, 1 })
                {
                    double e = uc < 0 ? w.M.A0 : w.M.A1;
                    var p = Duvarlar.Where(o => o.Yatay != w.Yatay && e >= o.M.F0 - 5 && e <= o.M.F1 + 5 && o.M.A0 - 5 <= w.M.F0 && o.M.A1 + 5 >= w.M.F1).OrderByDescending(o => o.Dis).ThenByDescending(o => o.L).FirstOrDefault();
                    if (p == null) continue;
                    bool gecer;
                    if (w.Dis && p.Dis) gecer = w.Yatay == uzunYatay;
                    else if (w.Dis) gecer = true;
                    else if (p.Dis) gecer = false;
                    else
                    {
                        bool kose = (p.M.A0 >= w.M.F0 - 5 && p.M.A0 <= w.M.F1 + 5) || (p.M.A1 >= w.M.F0 - 5 && p.M.A1 <= w.M.F1 + 5);
                        gecer = kose && (w.M.Boy > p.M.Boy + 1 || (Math.Abs(w.M.Boy - p.M.Boy) <= 1 && w.Yatay));
                    }
                    double yeni = gecer ? (uc < 0 ? p.S0 : p.S1) : (uc < 0 ? p.S1 : p.S0);
                    if (uc < 0) w.A0 = yeni; else w.A1 = yeni;
                }
            // çaprazlama geçen iç duvarlar: kısa olan, uzun olanın yüzlerinde bölünür
            for (bool bolundu = true; bolundu;)
            {
                bolundu = false;
                foreach (var w in Duvarlar.Where(d => !d.Dis).OrderBy(d => d.L).ToList())
                {
                    var p = Duvarlar.FirstOrDefault(o => o != w && o.Yatay != w.Yatay && o.S0 > w.A0 + 50 && o.S1 < w.A1 - 50 && o.A0 < w.S0 - 50 && o.A1 > w.S1 + 50);
                    if (p == null) continue;
                    var w2 = new CelikDuvar { M = w.M, Yatay = w.Yatay, Dis = w.Dis, DisYon = w.DisYon, S0 = w.S0, S1 = w.S1, Dikme = w.Dikme, Ray = w.Ray, A0 = p.S1, A1 = w.A1 };
                    w.A1 = p.S0; Duvarlar.Add(w2); bolundu = true; break;
                }
            }
            Duvarlar = Duvarlar.Where(d => d.L > 150).ToList();
            int nd = 0, ni = 0;
            foreach (var d in Duvarlar.OrderByDescending(d => d.Dis).ThenBy(d => d.Yatay ? 0 : 1).ThenBy(d => d.Eksen).ThenBy(d => d.A0)) d.Ad = d.Dis ? $"DD{++nd}" : $"İD{++ni}";
            Duvarlar = Duvarlar.OrderByDescending(d => d.Dis).ThenBy(d => d.Yatay ? 0 : 1).ThenBy(d => d.Eksen).ThenBy(d => d.A0).ToList();
            // çelik dış dikdörtgeni gerçek duvarlardan
            var dis = Duvarlar.Where(d => d.Dis).ToList();
            if (dis.Any(d => !d.Yatay) && dis.Any(d => d.Yatay))
            { Cx0 = dis.Where(d => !d.Yatay).Min(d => d.S0); Cx1 = dis.Where(d => !d.Yatay).Max(d => d.S1); Cy0 = dis.Where(d => d.Yatay).Min(d => d.S0); Cy1 = dis.Where(d => d.Yatay).Max(d => d.S1); }
            if (Tem != null) { Tem.Hizala(Cx0, Cy0, Cx1, Cy1); HatilGen = G.HatilGen > 0 ? G.HatilGen * 10 : Tem.HatilGen; }
            else HatilGen = G.HatilGen > 0 ? G.HatilGen * 10 : 300;
            string bet = G.Beton == "Altlıktan" || string.IsNullOrEmpty(G.Beton) ? (Tem?.Beton ?? "C25") : G.Beton;
            Fck = PrefabrikGirdi.Sayi(bet.TrimStart('C', 'c'), 25);
            // dikdörtgen olmayan plan uyarısı
            double cevre = dis.Sum(d => d.L), kutu = 2 * (Cx1 - Cx0 + Cy1 - Cy0);
            if (cevre > 1.05 * kutu) Uyarilar.Add("Dış duvar hattı dikdörtgen değil (girintili / L biçimli plan). Bu sürümde çatı ve makaslar dış dikdörtgene göre kurulur; girintili bölgeleri ayrıca değerlendirin.");
        }

        // ------------------------------------------------------------------ boşluklar
        private void BosluklariKur()
        {
            double pay = G.BoslukPay; int kn = 0, pn = 0;
            foreach (var d in Duvarlar)
            {
                double bf = d.Dikme.B;
                foreach (var b in d.M.Bosluklar)
                {
                    double x0 = d.M.A0 + b.S0 - d.A0 - pay, x1 = d.M.A0 + b.S1 - d.A0 + pay;
                    if (x1 < 60 || x0 > d.L - 60) continue;      // bölünmüş duvarın öbür parçasında
                    x0 = Math.Max(x0, bf); x1 = Math.Min(x1, d.L - bf);
                    if (x1 - x0 < 250) continue;
                    double ust, alt;
                    if (b.Kapi) { ust = (double.IsNaN(b.Ust) ? G.KapiYukseklik * 1000 : b.Ust) + pay; alt = 0; }
                    else
                    {
                        double yuk = double.IsNaN(b.Ust) ? G.PencereYukseklik * 1000 : b.Ust;
                        if (!double.IsNaN(b.Alt) && b.Alt > 50) { alt = Math.Max(100, b.Alt - pay); ust = b.Alt + yuk + pay; }   // görünüşten okunan denizlik
                        else { ust = G.PencereUst * 1000 + pay; alt = Math.Max(100, ust - yuk - 2 * pay); }
                    }
                    double enUst = H - d.Dikme.H - 60;
                    if (ust > enUst) { Uyarilar.Add($"{d.Ad}: {b.Gen / 10:0} cm boşluğun üstü ({ust / 1000:0.00} m) duvar yüksekliğine göre fazla; lento için {enUst / 1000:0.00} m'ye indirildi."); ust = enUst; }
                    d.Bosluklar.Add(new CBosluk { X0 = x0, X1 = x1, Alt = alt, Ust = ust, Kapi = b.Kapi });
                }
                d.Bosluklar = d.Bosluklar.OrderBy(b => b.X0).ToList();
                // aralarına kenar + yastık dikmesi sığmayan boşluklar tek boşluk (kapı + pencere)
                for (int i = d.Bosluklar.Count - 1; i > 0; i--)
                {
                    var a = d.Bosluklar[i - 1]; var c = d.Bosluklar[i];
                    if (c.X0 - a.X1 < 4 * bf + 20) { a.X1 = Math.Max(a.X1, c.X1); a.Ust = Math.Max(a.Ust, c.Ust); a.Alt = Math.Min(a.Alt, c.Alt); a.Kapi |= c.Kapi; d.Bosluklar.RemoveAt(i); }
                }
                foreach (var b in d.Bosluklar)
                {
                    b.Ad = b.Kapi ? $"K{++kn}" : $"P{++pn}";
                    if (Ayar.TryGetValue(b.Ad, out var ay)) { b.KafesLento = ay.Kafes; b.LentoAdet = ay.LentoAdet; b.KenarAdet = ay.Kenar; }
                }
            }
        }

        // ------------------------------------------------------------------ çapraz gözleri
        private bool HatilUstunde(CelikDuvar d, double x0, double x1)
        {
            if (Tem == null) return true;
            // çapraz yalnız altında betonarme hatıl olan duvara: göz ve iki uçtaki çift dikme + çekme ankrajı bölgesi boyunca duvar doğrultusunda hatıl şart
            double pay = 2 * d.Dikme.B + 150;
            double a = Math.Max(0, x0 - pay), b = Math.Min(d.L, x1 + pay);
            var o = d.Yatay ? Tem.OturmaBoyuna(d.A0 + a, d.S0, d.A0 + b, d.S1) : Tem.OturmaBoyuna(d.S0, d.A0 + a, d.S1, d.A0 + b);
            return o.Herhangi >= 0.999 && o.Boyuna >= 0.6;   // kesişimde hatıl dik hatıla ait olabilir
        }

        /// <summary>
        /// Çapraz gözü adayları duvarların dolu bölümlerinden çıkarılır; yalnız gerektiği kadarı kullanılır (doğrultu başına Duzen.GozX / GozY).
        /// Sıra: önce dış duvarların köşeye en yakın gözleri, sonra dış duvarların ikinci gözleri ve iç duvarlar.
        /// Kafes çapraz: Hucre × modül genişliğinde, iki uç dikmesi arasında zigzag C örgülü dar göz. X şerit: h/b ≤ 2 olan geniş göz.
        /// </summary>
        private void CaprazSec()
        {
            var aday = new List<(CelikDuvar D, double X0, double X1, int Sira)>();
            foreach (var d in Duvarlar)
            {
                // iç duvarlar: altında temel hatılı varsa (her göz ayrıca HatilUstunde ile denetlenir) kalınlığı ne olursa olsun aday; dış duvarlarda yeterli
                // aday varsa DengeliSec yalnız dış duvarları kullanır. Temel altlığı yoksa hatıl doğrulanamaz: yalnız dış duvar kalınlığındaki iç duvarlar.
                if (!d.Dis && (!G.IcCapraz || (Tem == null && d.Dikme.H < DisDikme.H - 1))) continue;
                var dolu = new List<(double X0, double X1)>(); double pr = 0, bf = d.Dikme.B;
                foreach (var b in d.Bosluklar) { dolu.Add((pr, b.X0 - (1 + b.KenarAdet) * bf)); pr = b.X1 + (1 + b.KenarAdet) * bf; }
                dolu.Add((pr, d.L));
                var buDuvar = new List<(double X0, double X1)>();
                foreach (var (x0, x1) in dolu)
                {
                    double l = x1 - x0, bb;
                    if (KafesCapraz) { bb = Hucre * Mod; if (l < bb + 2 * bf) continue; }
                    else
                    {
                        if (l < H / 2 + 2 * bf) continue;                 // boy oranı h/b ≤ 2
                        bb = Math.Min(Math.Floor((l - 2 * bf) / Mod) * Mod, 2400); if (bb < H / 2 - 1) bb = l - 2 * bf; if (bb < H / 2 - 1) continue;
                    }
                    if (KafesCapraz)
                    {
                        // kafes gözleri: dolu bölümün iki ucundan başlayarak, aralarında en az bir modül bırakılarak sığdığı kadar göz (önce uçlardakiler)
                        var sol = new List<(double, double)>(); var sag = new List<(double, double)>(); double a0 = x0 + bf, b0 = x1 - bf;
                        for (int i = 0; i < 6; i++)
                        {
                            if (b0 - a0 < bb - 1) break;
                            sol.Add((a0, a0 + bb)); a0 += bb + Mod + 2 * bf;
                            if (b0 - a0 < bb - 1) break;
                            sag.Add((b0 - bb, b0)); b0 -= bb + Mod + 2 * bf;
                        }
                        foreach (var q in sol.Zip(sag.Concat(Enumerable.Repeat(((double, double)?)null, 9).Select(z => (-1.0, -1.0))), (s1, s2) => new[] { s1, s2 }).SelectMany(z => z))
                            if (q.Item1 >= 0 && HatilUstunde(d, q.Item1, q.Item2)) buDuvar.Add(q);
                        continue;
                    }
                    var c1 = (x0 + bf, x0 + bf + bb); var c2 = (x1 - bf - bb, x1 - bf);
                    if (HatilUstunde(d, c1.Item1, c1.Item2)) buDuvar.Add(c1);
                    if (c2.Item1 >= c1.Item2 + Mod && HatilUstunde(d, c2.Item1, c2.Item2)) buDuvar.Add(c2);
                }
                int sira = 0;
                foreach (var c in KafesCapraz ? (IEnumerable<(double X0, double X1)>)buDuvar : buDuvar.OrderBy(c => Math.Min(c.X0, d.L - c.X1))) aday.Add((d, c.X0, c.X1, d.Dis ? sira++ : (d.Dikme.H >= DisDikme.H ? 50 : 100) + sira++));   // önce dış duvarlar, sonra kalın iç duvarlar, en son ince iç duvarlar
            }
            // gözler, rijitlik merkezi kütle merkezine en yakın (burulmasız, dengeli) olacak şekilde seçilir
            double kos = Math.Sqrt(1 + Egim * Egim);
            double wDuz = (Kaplamalar.Bul(Kaplamalar.Cati, G.CatiKaplama).Yuk * kos) * (Cx1 - Cx0 + 2 * Sacak) * (Cy1 - Cy0 + 2 * Sacak) / 1e6
                        + Kaplamalar.Bul(Kaplamalar.Tavan, G.Tavan).Yuk * (Cx1 - Cx0) * (Cy1 - Cy0) / 1e6;
            KM = KutleMerkezi(wDuz, Kaplamalar.Bul(Kaplamalar.DisDuvar, G.DisKaplama).Yuk, Kaplamalar.Bul(Kaplamalar.IcDuvar, G.IcKaplama).Yuk);
            foreach (bool yatay in new[] { true, false })
            {
                var l = aday.Where(a => a.D.Yatay == yatay).OrderBy(a => a.Sira).ThenByDescending(a => a.D.L).ToList();
                if (yatay) AdayX = l.Count; else AdayY = l.Count;
                int n = Math.Min(l.Count, Math.Max(1, yatay ? Duzen.GozX : Duzen.GozY));
                var sec =
                    DengeliSec(l.Select(a => (C: a.D.Eksen, B: a.X1 - a.X0, Dis: a.D.Dis)).ToList(), n, yatay ? KM.Y : KM.X, yatay ? Cy0 : Cx0, yatay ? Cy1 : Cx1);
                foreach (int i in sec) l[i].D.Capraz.Add((l[i].X0, l[i].X1));
            }
            foreach (var d in Duvarlar) d.Capraz = d.Capraz.OrderBy(c => c.X0).ToList();
            if (Tem != null)
            {
                var hatilsiz = Duvarlar.Where(d => !HatilUstundeOran(d)).Select(d => d.Ad).ToList();
                if (hatilsiz.Count > 0) Notlar.Add(string.Join(", ", hatilsiz) + " duvarlarının altında temel hatılı yok: bu duvarlar taşıyıcı / çaprazlı sayılmamış, rayları zemin betonuna (döşeme betonu) ankrajlanacak şekilde gösterilmiştir. Hatıl istenirse temel planına eklenmelidir.");
            }
        }
        /// <summary>Kütle merkezi (plan, mm): düzgün yayılı çatı / tavan ağırlığı dış dikdörtgenin ortasında, duvarların üst yarısı kendi ortalarında.</summary>
        public (double X, double Y) KM;
        public (double X, double Y) KutleMerkezi(double wDuzgun, double gDis, double gIc)
        {
            double w = wDuzgun, sx = wDuzgun * (Cx0 + Cx1) / 2, sy = wDuzgun * (Cy0 + Cy1) / 2;
            foreach (var d in Duvarlar)
            {
                double wd = d.L / 1000 * H / 1000 / 2 * (d.Dis ? gDis : gIc); var (x, y) = d.Nokta(d.L / 2);
                w += wd; sx += wd * x; sy += wd * y;
            }
            return w > 0 ? (sx / w, sy / w) : ((Cx0 + Cx1) / 2, (Cy0 + Cy1) / 2);
        }

        /// <summary>
        /// Bir doğrultuda n göz seçer (adaylar öncelik sırasında: C = duvar ekseni, B = göz genişliği; rijitlik ≈ B²). Ölçüt: en çok zorlanan gözün
        /// birim genişlik başına kesme payı — rijit diyafram (öteleme + KM–RM dışmerkezliği ve ±%5 ek dışmerkezlikle burulma) ile esnek diyafram
        /// (hat etki genişliği) paylarının büyüğü; ayrıca KM–RM sapması ve aday önceliği. Böylece rijitlik merkezi kütle merkezine yaklaşır, tek gözlü
        /// iç hatlara büyük yük yığılmaz. Dış duvar gözü tercih edilir (makas yükü ankrajı dengeler); dış duvar adayları dengeyi sağlayamıyorsa altında hatıl olan iç duvarlar kullanılır. Hat başına göz sayısının tüm dağılımları denenir.
        /// </summary>
        // EW: KM–RM sapması ağırlığı; ImK: iç duvar gözünde talep çarpanı (üstünde makas yükü yok, ankraj kaldırmaya karşı zayıf); IcCeza: dış duvar tercihi (iç duvar göz oranı başına)
        const double EW = 1.0, ImK = 1.3, IcCeza = 0.1;
        internal static List<int> DengeliSec(List<(double C, double B, bool Dis)> a, int n, double cM, double a0, double a1)
        {
            if (n >= a.Count) return Enumerable.Range(0, a.Count).ToList();
            double lp = Math.Max(a1 - a0, 1), bRef = a.Average(q => q.B);
            // tüm adaylar (dış + altında hatıl olan iç duvarlar): iç duvar gözü IcCeza ile cezalı, dış duvar tercih edilir; ama dış duvar adayları planın bir yanına
            // yığılmışsa (ör. üst dış duvar boşluklarla dolu) denge için karşı taraftaki hatıllı iç duvarlara göz konur
            var izin = Enumerable.Range(0, a.Count).ToList();
            double Puan(List<int> s)
            {
                double K(int i) => a[i].B * a[i].B;
                double sk = s.Sum(K), cR = s.Sum(i => K(i) * a[i].C) / sk, kt = s.Sum(i => K(i) * (a[i].C - cR) * (a[i].C - cR));
                var hat = s.GroupBy(i => Math.Round(a[i].C / 50)).Select(g => (C: a[g.First()].C, I: g.ToList())).OrderBy(h => h.C).ToList();
                var esnek = new Dictionary<int, double>();
                for (int h = 0; h < hat.Count; h++)
                {
                    double alt = h == 0 ? a0 : (hat[h - 1].C + hat[h].C) / 2, ust = h == hat.Count - 1 ? a1 : (hat[h].C + hat[h + 1].C) / 2, hk = hat[h].I.Sum(K);
                    foreach (int i in hat[h].I) esnek[i] = (ust - alt) / lp * K(i) / hk;
                }
                double talep = 0;
                foreach (int i in s)
                {
                    double r = K(i) / sk;
                    if (kt > 1e-6 * sk * lp * lp) foreach (double e in new[] { cM - cR + 0.05 * lp, cM - cR - 0.05 * lp }) r = Math.Max(r, K(i) / sk + K(i) * (a[i].C - cR) * e / kt);
                    talep = Math.Max(talep, Math.Max(r, esnek[i]) * bRef / a[i].B * (a[i].Dis ? 1 : ImK));
                }
                return talep + EW * Math.Abs(cR - cM) / lp + IcCeza * s.Count(i => !a[i].Dis) / (double)s.Count + 0.02 * s.Average(i => (double)i / a.Count);
            }
            // duvar hattı bazında tam arama: ölçüt gözün hat üzerindeki yerine bağlı değil, yalnız hatta kaç göz olduğuna (ve genişliklerine) bağlı.
            // Her hattın adayları genişten dara (eşitlikte öncelik sırasıyla) dizilir; hatlara göz sayısı dağıtılmasının tüm biçimleri denenir.
            // (Tek tek değiştirmeli arama "alt dış duvarda 2 + üst iç duvarda 2" gibi aynı anda iki gözün yer değiştirmesini gerektiren düzeni bulamıyordu.)
            var hatlar = izin.GroupBy(i => Math.Round(a[i].C / 50)).Select(g => g.OrderByDescending(i => a[i].B).ThenBy(i => i).ToList()).ToList();
            List<int> enIyi = null; double enP = double.MaxValue; var adet = new int[hatlar.Count]; int deneme = 0;
            void Dagit(int h, int kalan)
            {
                if (deneme > 200000) return;
                if (h == hatlar.Count - 1)
                {
                    if (kalan > hatlar[h].Count) return;
                    adet[h] = kalan; deneme++;
                    var s = new List<int>(); for (int k = 0; k < hatlar.Count; k++) s.AddRange(hatlar[k].Take(adet[k]));
                    double p = Puan(s); if (p < enP - 1e-9) { enP = p; enIyi = s; }
                    return;
                }
                int kalanKap = 0; for (int k = h + 1; k < hatlar.Count; k++) kalanKap += hatlar[k].Count;
                for (int c = Math.Max(0, kalan - kalanKap); c <= Math.Min(kalan, hatlar[h].Count); c++) { adet[h] = c; Dagit(h + 1, kalan - c); }
            }
            Dagit(0, n);
            return enIyi ?? izin.Take(n).ToList();
        }

        private bool HatilUstundeOran(CelikDuvar d)
        {
            var o = d.Yatay ? Tem.Oturma(d.A0, d.S0, d.A1, d.S1) : Tem.Oturma(d.S0, d.A0, d.S1, d.A1);
            return o.Oran >= 0.8;
        }

        // ------------------------------------------------------------------ makaslar
        /// <summary>Pratt örgülü makas: simetrik (iki eğimli) ya da tek eğimli (yarım / kırım makası).</summary>
        private Makas MakasKur(double span, double egim, bool tek)
        {
            var m = new Makas { Span = span, Egim = egim, Tek = tek };
            int n = tek ? Math.Max(1, (int)Math.Round(span / 1100.0)) : 2 * (int)Math.Ceiling(span / 2 / 1200.0);
            double p = span / n; int nn = n + 1;
            double Z(double x) => Topuk + egim * (tek ? x : Math.Min(x, span - x));
            for (int k = 0; k < nn; k++) { m.Dugum.Add((k * p, 0)); m.AltDugumler.Add(k); }
            for (int k = 0; k < nn; k++) { m.Dugum.Add((k * p, Z(k * p))); m.UstDugumler.Add(nn + k); }
            int no = 0;
            for (int k = 0; k + 1 < nn; k++) m.Cubuk.Add(new MakasCubuk { I = k, J = k + 1, Tur = CubukTuru.AltBaslik, No = ++no });
            for (int k = 0; k + 1 < nn; k++) m.Cubuk.Add(new MakasCubuk { I = nn + k, J = nn + k + 1, Tur = CubukTuru.UstBaslik, No = ++no });
            for (int k = 0; k < nn; k++) m.Cubuk.Add(new MakasCubuk { I = k, J = nn + k, Tur = CubukTuru.Dikme, No = ++no });
            for (int k = 0; k + 1 < nn; k++)
            {
                bool solYari = (k + 0.5) * p < span / 2;
                // çaprazlar düşey yükte çekmeye çalışacak yönde (Pratt)
                m.Cubuk.Add(solYari ? new MakasCubuk { I = nn + k, J = k + 1, Tur = CubukTuru.Capraz, No = ++no } : new MakasCubuk { I = k, J = nn + k + 1, Tur = CubukTuru.Capraz, No = ++no });
            }
            m.MesnetSol = 0; m.MesnetSag = nn - 1;
            m.Yukseklik = tek ? Z(span) : Z(span / 2);
            if (!tek) m.TepeDugum = nn + n / 2;
            return m;
        }

        private void MakaslariKur()
        {
            double gx = Cx1 - Cx0, gy = Cy1 - Cy0;
            AciklikX = G.MakasYonu != null && G.MakasYonu.StartsWith("X") ? true : G.MakasYonu != null && G.MakasYonu.StartsWith("Y") ? false : gx <= gy;
            Aciklik = AciklikX ? gx : gy; Uzunluk = AciklikX ? gy : gx;
            MahyaZ = Topuk + Egim * Aciklik / 2;
            double A = Aciklik, U = Uzunluk, sMax = Math.Max(400, G.MakasAralik * 1000), hs = DisDikme.H, ov = Sacak;
            if (G.Kirma && U >= A - 1)
            {
                // kırma: mahya uçlarında çift makas; köşelerden çift makasın tepesine kırım makasları; uç ve yan duvarlardan kırıma yarım makaslar
                double a2 = A / 2; int nj = Math.Max(1, (int)Math.Ceiling(a2 / sMax - 1e-9)); YarimAralik = a2 / nj;
                double orta = U - A; int nc = orta > 50 ? (int)Math.Ceiling(orta / sMax - 1e-9) : 0; double sc = nc > 0 ? orta / nc : 0;
                double tepe = A * A / 6 + YarimAralik * A / 4;
                var vG = nc > 0 ? new[] { a2, U - a2 } : new[] { U / 2 };
                foreach (double vg in vG)
                {
                    var m = MakasKur(A, Egim, false); m.Cift = true; m.P0 = (0, vg); m.P1 = (A, vg); m.Kuyruk = ov;
                    m.B0 = m.B1 = (nc > 0 ? sc / 2 : 0) + YarimAralik / 4; m.TepeAlan = nc > 0 ? tepe : 2 * tepe;
                    Makaslar.Add(m);
                }
                for (int i = 1; i < nc; i++) { var m = MakasKur(A, Egim, false); double v = a2 + i * sc; m.P0 = (0, v); m.P1 = (A, v); m.Kuyruk = ov; m.B0 = m.B1 = sc; Makaslar.Add(m); }
                foreach (int uc in new[] { 0, 1 })
                {
                    double V(double v) => uc == 0 ? v : U - v;
                    foreach (int yan in new[] { 0, 1 })
                    {
                        double u0 = yan == 0 ? 0 : A, yon = yan == 0 ? 1 : -1;
                        var k = MakasKur(a2 * Math.Sqrt(2), Egim / Math.Sqrt(2), true); k.Kirim = true; k.P0 = (u0, V(0)); k.P1 = (u0 + yon * a2, V(a2)); k.Kuyruk = ov * Math.Sqrt(2); k.B0 = 0; k.B1 = k.Span / 2;
                        Makaslar.Add(k);
                        // yan duvardan kırıma yarım makaslar
                        for (int j = 1; j < nj; j++) { double v = j * YarimAralik; var y = MakasKur(v, Egim, true); y.P0 = (u0, V(v)); y.P1 = (u0 + yon * v, V(v)); y.Kuyruk = ov; y.B0 = y.B1 = YarimAralik; Makaslar.Add(y); }
                    }
                    // uç duvardan kırıma (ortadaki: çift makasın tepesine) yarım makaslar
                    for (int j = 1; j <= 2 * nj - 1; j++)
                    {
                        double u = j * YarimAralik, len = Math.Min(u, A - u); if (len < 100) continue;
                        var y = MakasKur(len, Egim, true); y.P0 = (u, V(0)); y.P1 = (u, V(len)); y.Kuyruk = ov; y.B0 = y.B1 = YarimAralik; Makaslar.Add(y);
                    }
                }
            }
            else
            {
                if (G.Kirma) Uyarilar.Add("Makas açıklığı yapı boyundan büyük: kırma düzeni kurulamadı, beşik çatı düzeni kullanıldı. Makas doğrultusunu \"Otomatik\" yapın.");
                double s = Math.Max(1, Math.Floor(sMax / Mod + 1e-6)) * Mod;
                var konum = new List<double> { hs / 2 };
                for (double v = s; v < U - hs / 2 - 0.35 * s; v += s) konum.Add(v);
                konum.Add(U - hs / 2);
                for (int i = 0; i < konum.Count; i++)
                {
                    var m = MakasKur(A, Egim, false); double v = konum[i]; m.P0 = (0, v); m.P1 = (A, v); m.Kuyruk = ov; m.Uc = i == 0 || i == konum.Count - 1;
                    m.B0 = m.B1 = ((i > 0 ? v - konum[i - 1] : 2 * v) + (i < konum.Count - 1 ? konum[i + 1] - v : 2 * (U - v))) / 2;
                    Makaslar.Add(m);
                }
            }
            // tipler
            var yarimBoylar = Makaslar.Where(m => m.Tek && !m.Kirim).Select(m => Math.Round(m.Span)).Distinct().OrderBy(v => v).ToList();
            foreach (var m in Makaslar)
                m.Tip = m.Ad = m.Uc ? "MU" : m.Cift ? "MÇ" : m.Kirim ? "KM" : m.Tek ? $"YM{yarimBoylar.IndexOf(Math.Round(m.Span)) + 1}" : "M1";
            // mesnet duvarları
            foreach (var m in Makaslar)
                foreach (var (pt, bas) in new[] { (m.P0, true), (m.P1, false) })
                {
                    if (m.Tek && !bas) continue;
                    var (x, y) = CatiNokta(pt.U, pt.V);
                    foreach (var d in Duvarlar.Where(d => d.Dis))
                    {
                        double dik = d.Yatay ? y : x, boy = d.Yatay ? x : y;
                        if (Math.Abs(dik - d.Eksen) > d.Dikme.H / 2 + 10 || boy < d.A0 - 5 || boy > d.A1 + 5) continue;
                        // kırım makası köşede iki duvara da değer: yalnız eksenine en dik duvarı değil, ikisini de mesnet say (küçük yük)
                        double xl = Math.Clamp(boy - d.A0, 0, d.L);
                        d.MakasX.Add(xl); d.MakasAlan.Add(m.MesnetAlan / (m.Kirim ? 2 : 1)); if (m.Cift) d.CiftMakasX.Add(xl);
                        d.Tasiyici = true;
                    }
                }
        }

        public (double X, double Y) MakasNokta(Makas m, double u) { double t = m.Span > 0 ? u / m.Span : 0; return CatiNokta(m.P0.U + (m.P1.U - m.P0.U) * t, m.P0.V + (m.P1.V - m.P0.V) * t); }
        /// <summary>Çatı yerel (u açıklık, v boyuna) → yapı yerel (x, y).</summary>
        public (double X, double Y) CatiNokta(double u, double v) => AciklikX ? (Cx0 + u, Cy0 + v) : (Cx0 + v, Cy0 + u);
        /// <summary>Çatı yüzeyinin (üst başlık ekseni) alt başlık ekseninden yüksekliği: çatı yerel noktada.</summary>
        public double CatiZ(double u, double v)
        {
            double d = Math.Min(u, Aciklik - u);
            if (G.Kirma && Uzunluk >= Aciklik - 1) d = Math.Min(d, Math.Min(v, Uzunluk - v));
            return Topuk + Egim * d;
        }

        // ------------------------------------------------------------------ paneller
        /// <summary>
        /// Kafes çapraz gözünün çubukları. Çaprazların uçları iç uç dikmelerinin üstüne bindirilir (xL, xR: iç dikme eksenleri; uç kesimi düşey) ve
        /// dikmeye vidalanır. Düğümde yatay eleman vardır; çapraz uçları yatay elemandan, birbirinden, alttaki raydan ve üstteki ray / başlıktan
        /// en az <paramref name="bosluk"/> mm (varsayılan 40) uzak kalır (çubuklar birbirine girmez).
        /// </summary>
        /// <summary>Kafes göz çaprazı sağ alt köşeden mi başlar: sol çift dikmenin dışında ankraja yer yoksa (duvar ucu) ve sağda varsa.</summary>
        internal static bool KafesSagdan(Panel p, (double X0, double X1) c, double bf) => !(c.X0 - bf - 55 >= 35) && c.X1 + bf + 55 <= p.L - 35;

        public static (List<(double X0, double Z0, double X1, double Z1)> Capraz, List<double> Yatay, double Hp) KafesDuzen(double xL, double xR, double zAlt, double zUst, double bf, double bosluk = 40, bool sagdan = false)
        {
            double b = xR - xL; int np = Math.Max(2, (int)Math.Ceiling((zUst - zAlt) / b - 0.2)); double hp = (zUst - zAlt) / np;
            var cap = new List<(double, double, double, double)>(); var yat = new List<double>();
            for (int i = 0; i < np; i++)
            {
                double zi = zAlt + i * hp, zj = zi + hp, hh = bf / 2 * Math.Sqrt(2), zl = 0, zu = 0;
                for (int it = 0; it < 4; it++)
                {
                    zl = i == 0 ? zAlt + bosluk + hh : zi + bf / 2 + bosluk + hh;
                    zu = i == np - 1 ? zUst - bosluk - hh : zj - bf / 2 - bosluk - hh;
                    double s = (zu - zl) / b; hh = bf / 2 * Math.Sqrt(1 + s * s);
                }
                bool yon = (i % 2 == 0) ^ sagdan;
                cap.Add(yon ? (xL, zl, xR, zu) : (xR, zl, xL, zu));
                if (i > 0) yat.Add(zi);
            }
            return (cap, yat, hp);
        }

        private void PanelleriKur()
        {
            foreach (var d in Duvarlar)
            {
                double bf = d.Dikme.B, maxL = G.PanelBoy * 1000;
                double orj = (d.Yatay ? Cx0 : Cy0) - d.A0;      // genel modül ızgarasının duvar yerelindeki başlangıcı
                // bölme adayları: modül hizası, çapraz gözü kenarı, boşluk kenar dikmelerinin dışı
                var aday = new SortedSet<double>();
                for (double x = orj + Math.Ceiling((500 - orj) / Mod) * Mod; x < d.L - 500; x += Mod) aday.Add(x);
                foreach (var c in d.Capraz) { aday.Add(c.X0 - bf); aday.Add(c.X1 + bf); }
                foreach (var b in d.Bosluklar) { double py = (1 + b.KenarAdet) * bf; aday.Add(b.X0 - py); aday.Add(b.X1 + py); }
                bool Uygun(double x) => x > 400 && x < d.L - 400
                    && !d.Bosluklar.Any(b => x > b.X0 - (1 + b.KenarAdet) * bf + 1 && x < b.X1 + (1 + b.KenarAdet) * bf - 1)
                    && !d.Capraz.Any(c => x > c.X0 - bf + 1 && x < c.X1 + bf - 1);
                var uy = aday.Where(Uygun).ToList();
                var kes = new List<double> { 0 };
                while (d.L - kes[^1] > maxL + 1)
                {
                    var ileri = uy.Where(x => x > kes[^1] + 500).ToList();
                    var ic = ileri.Where(x => x <= kes[^1] + maxL + 1).ToList();
                    double sec = ic.Count > 0 ? ic[^1] : ileri.Count > 0 ? ileri[0] : -1;
                    if (sec < 0) break;
                    kes.Add(sec);
                }
                kes.Add(d.L);
                // son panel çok kısaysa son kesim iki panelin ortasına yakın bir adaya alınır
                if (kes.Count > 2 && kes[^1] - kes[^2] < 1200)
                {
                    var alt = uy.Where(x => x > kes[^3] + 900 && x < kes[^1] - 900).ToList();
                    if (alt.Count > 0) kes[^2] = alt.OrderBy(x => Math.Abs(x - (kes[^3] + kes[^1]) / 2)).First();
                }
                for (int i = 0; i + 1 < kes.Count; i++)
                {
                    var p = new Panel { D = d, X0 = kes[i], X1 = kes[i + 1], Ad = kes.Count > 2 ? $"{d.Ad}-{i + 1}" : d.Ad };
                    PanelKur(p, orj - kes[i]);
                    d.Paneller.Add(p); Paneller.Add(p);
                    if (p.L > maxL + 50) Notlar.Add($"{p.Ad} paneli {p.L / 1000:0.00} m ({maxL / 1000:0.00} m sınırından uzun): geniş boşluk / çapraz gözü nedeniyle bölünemedi; iki parça imal edilip yerinde eklenebilir.");
                }
            }
        }

        private void PanelKur(Panel p, double orj)
        {
            var d = p.D; var k = d.Dikme; double bf = k.B, L = p.L, tr = d.Ray.T;
            foreach (var b in d.Bosluklar.Where(b => b.X0 >= p.X0 - 1 && b.X1 <= p.X1 + 1))
                p.Bosluklar.Add(new CBosluk { X0 = b.X0 - p.X0, X1 = b.X1 - p.X0, Alt = b.Alt, Ust = b.Ust, Kapi = b.Kapi, Ad = b.Ad, KafesLento = b.KafesLento, LentoAdet = b.LentoAdet, KenarAdet = b.KenarAdet, LentoK = b.LentoK });
            foreach (var c in d.Capraz.Where(c => c.X0 >= p.X0 - 1 && c.X1 <= p.X1 + 1)) p.Capraz.Add((c.X0 - p.X0, c.X1 - p.X0));
            foreach (var mx in d.MakasX.Where(x => x >= p.X0 - 1 && x <= p.X1 + 1)) p.MakasX.Add(Math.Clamp(mx - p.X0, bf / 2, L - bf / 2));
            foreach (var mx in d.CiftMakasX.Where(x => x >= p.X0 - 1 && x <= p.X1 + 1)) p.CiftX.Add(Math.Clamp(mx - p.X0, bf / 2, L - bf / 2));
            void Ekle(ParcaTuru t, CKesit ks, double x0, double z0, double x1, double z1, int adet = 1) => p.Parcalar.Add(new Parca { Tur = t, K = ks, X0 = x0, Z0 = z0, X1 = x1, Z1 = z1, Adet = Math.Abs(adet), Yatik = adet < 0 });
            // raylar
            double xr = 0;
            foreach (var b in p.Bosluklar.Where(b => b.Kapi)) { if (b.X0 - xr > 20) Ekle(ParcaTuru.AltRay, d.Ray, xr, tr / 2, b.X0, tr / 2); xr = b.X1; }
            if (L - xr > 20) Ekle(ParcaTuru.AltRay, d.Ray, xr, tr / 2, L, tr / 2);
            Ekle(ParcaTuru.UstRay, d.Ray, 0, H - tr / 2, L, H - tr / 2);
            // tam boy dikmeler: uçlar, modül, makas altı, çapraz kenarı
            var tam = new List<(double X, int Adet)>();
            void Tam(double x, int adet = 1, bool zorla = false)
            {
                x = Math.Clamp(x, bf / 2, L - bf / 2);
                if (p.Bosluklar.Any(b => x > b.X0 - (1 + b.KenarAdet) * bf - 5 && x < b.X1 + (1 + b.KenarAdet) * bf + 5)) return;
                int i = tam.FindIndex(q => Math.Abs(q.X - x) < bf + 4);
                if (i >= 0) { if (zorla) tam[i] = (x, Math.Max(adet, tam[i].Adet)); else if (adet > tam[i].Adet) tam[i] = (tam[i].X, adet); return; }   // çapraz gözü çift dikmesi kendi yerinde kalır (çapraz uçları tam oturur)
                tam.Add((x, adet));
            }
            Tam(bf / 2); Tam(L - bf / 2);
            foreach (var c in p.Capraz) { Tam(c.X0, 2, true); Tam(c.X1, 2, true); }
            foreach (var mx in p.MakasX.Where(mx => !(KafesCapraz && p.Capraz.Any(c => mx > c.X0 + bf && mx < c.X1 - bf)))) Tam(mx, p.CiftX.Any(c => Math.Abs(c - mx) < 1) ? 2 : 1);
            for (double x = orj + Math.Ceiling((bf - orj) / Mod) * Mod; x < L - bf; x += Mod) { if (KafesCapraz && p.Capraz.Any(c => x > c.X0 + 1 && x < c.X1 - 1)) continue; Tam(x); }   // çapraz gözünün içine dikme konmaz: çaprazlar düşey elemanla kesilmez
            var ucX = p.Capraz.SelectMany(c => new[] { c.X0, c.X1 }).ToList(); var uk = UcKesit(k);   // çapraz gözü uç dikmeleri (gerekirse duvardan kalın)
            foreach (var (x, adet) in tam.OrderBy(q => q.X)) Ekle(ParcaTuru.Dikme, ucX.Any(u => Math.Abs(u - x) < bf + 4) ? uk : k, x, tr, x, H - tr, adet);
            // boşluklar
            foreach (var b in p.Bosluklar)
            {
                var lk = b.LentoK ?? k; double hl = lk.H;
                                for (int i = 0; i < b.KenarAdet; i++)
                {
                    if (b.X0 - (2 + i) * bf >= -1) Ekle(ParcaTuru.KenarDikme, k, b.X0 - (1.5 + i) * bf, tr, b.X0 - (1.5 + i) * bf, H - tr);
                    if (b.X1 + (2 + i) * bf <= L + 1) Ekle(ParcaTuru.KenarDikme, k, b.X1 + (1.5 + i) * bf, tr, b.X1 + (1.5 + i) * bf, H - tr);
                }
                Ekle(ParcaTuru.YastikDikme, k, b.X0 - bf / 2, tr, b.X0 - bf / 2, b.Ust);
                Ekle(ParcaTuru.YastikDikme, k, b.X1 + bf / 2, tr, b.X1 + bf / 2, b.Ust);
                double lx0 = b.X0 - bf, lx1 = b.X1 + bf;
                if (b.KafesLento)
                {
                    // kafes lento: alt başlık (lento hizası) + üst ray altında üst başlık + dikme / çapraz örgü
                    Ekle(ParcaTuru.Lento, lk, lx0, b.Ust + bf / 2, lx1, b.Ust + bf / 2, -Math.Max(1, b.LentoAdet));
                    Ekle(ParcaTuru.Lento, lk, lx0, H - tr - bf / 2, lx1, H - tr - bf / 2, -Math.Max(1, b.LentoAdet));
                    double zA = b.Ust + bf, zU = H - tr - bf; int ng = Math.Max(2, (int)Math.Round((lx1 - lx0) / Math.Max(Mod, 1.2 * (zU - zA)))); double pg = (lx1 - lx0) / ng;
                    for (int i = 0; i <= ng; i++) Ekle(ParcaTuru.LentoOrgu, k, Math.Clamp(lx0 + i * pg, lx0 + bf / 2, lx1 - bf / 2), zA, Math.Clamp(lx0 + i * pg, lx0 + bf / 2, lx1 - bf / 2), zU, Math.Max(1, b.LentoAdet));
                    for (int i = 0; i < ng; i++) { bool sol = i < ng / 2; Ekle(ParcaTuru.LentoOrgu, k, lx0 + (sol ? i : i + 1) * pg, zU, lx0 + (sol ? i + 1 : i) * pg, zA, Math.Max(1, b.LentoAdet)); }
                }
                else
                {
                    Ekle(ParcaTuru.Lento, lk, lx0, b.Ust + hl / 2, lx1, b.Ust + hl / 2, b.LentoAdet);
                    for (double x = orj + Math.Ceiling((b.X0 + bf - orj) / Mod) * Mod; x < b.X1 - bf; x += Mod)
                        if (H - tr - (b.Ust + hl) > 60) Ekle(ParcaTuru.Kriple, k, x, b.Ust + hl, x, H - tr);
                }
                if (!b.Kapi)
                {
                    Ekle(ParcaTuru.Denizlik, d.Ray, b.X0, b.Alt - tr / 2, b.X1, b.Alt - tr / 2);
                    for (double x = orj + Math.Ceiling((b.X0 + bf - orj) / Mod) * Mod; x < b.X1 - bf; x += Mod) Ekle(ParcaTuru.Kriple, k, x, tr, x, b.Alt - tr);
                }
            }
            // yatay kuşaklar (boşluklarda kesilir)
            int ns = Math.Max(1, (int)Math.Ceiling(H / (G.KusakAralik * 1000) - 1e-9) - 1);
            for (int i = 1; i <= ns; i++)
            {
                double z = H * i / (ns + 1), x = 0;
                var kes = p.Bosluklar.Where(b => z > b.Alt - 30 && z < b.Ust + 30).Select(b => (A: b.X0 - bf, B: b.X1 + bf)).ToList();
                if (KafesCapraz) kes.AddRange(p.Capraz.Select(c => (A: c.X0, B: c.X1)));   // kuşak çapraz gözünde kesilir (gözün kendi yatay kayıtları var)
                foreach (var b in kes.OrderBy(b => b.A)) { if (b.A - x > 100) Ekle(ParcaTuru.Kusak, d.Ray, x, z, b.A, z); x = Math.Max(x, b.B); }
                if (L - x > 100) Ekle(ParcaTuru.Kusak, d.Ray, x, z, L, z);
            }
            // çaprazlar: kafes (zigzag C örgü) ya da X şerit
            foreach (var c in p.Capraz)
            {
                if (KafesCapraz)
                {
                    // tek göz, arada dikme yok: zigzag örgü iki çift uç dikmesi arasında kesintisiz; düğüm hizalarında yatay kayıt (kaplama vidalama hattı)
                    bool basli = p.MakasX.Any(mx => mx > c.X0 + bf && mx < c.X1 - bf); double hb = basli ? k.H : 0;   // göze makas düşüyorsa üstte 2C başlık kirişi
                    if (basli) Ekle(ParcaTuru.Lento, k, c.X0 + bf / 2, H - tr - hb / 2, c.X1 - bf / 2, H - tr - hb / 2, 2);
                    // çapraz uçları iç uç dikmesine bindirilir (iç dikmenin tüm genişliği: c.X0 … c.X0 + bf), düğümde yatay eleman; uçlar birbirinden ve yataydan 15 mm uzak
                    // uçlar gerçekte yerleşen çift dikmelerin eksenine (dikme kayarsa çapraz da onunla gider: uçlar her zaman dikmeye tam oturur)
                    // uç dikmesi: göz kenarındaki çift dikme ya da (kapı / pencere kenarına denk gelen gözde) boşluk kenar dikmesi; çapraz uçları her zaman bir dikmeye oturur
                    var ucAday = tam.Select(q => (X: q.X, Adet: q.Adet))
                        .Concat(p.Parcalar.Where(q => q.Tur == ParcaTuru.KenarDikme && q.Z1 >= H - tr - 1 && q.Z0 <= tr + 1).Select(q => (X: q.X0, Adet: q.Adet))).ToList();
                    double UcX(double hedef, bool sol)
                    {
                        // çift dikmede iç dikme [x, x ± bf]; tek dikmede dikmenin kendisi: uç noktası çaprazın bindiği dikmenin dış yüzü
                        var en = ucAday.Select(q => q.Adet == 2 ? q.X : q.X + (sol ? -bf / 2 : bf / 2)).OrderBy(x => Math.Abs(x - hedef)).DefaultIfEmpty(hedef).First();
                        return Math.Abs(en - hedef) <= 1.5 * bf ? en : hedef;
                    }
                    double xs0 = UcX(c.X0, true), xs1 = UcX(c.X1, false);
                    var (cap, yat, _) = KafesDuzen(xs0, xs1, tr, H - tr - hb, bf, 40, KafesSagdan(p, c, bf));
                    foreach (var q in cap) p.Parcalar.Add(new Parca { Tur = ParcaTuru.Capraz, K = k, X0 = q.X0, Z0 = q.Z0, X1 = q.X1, Z1 = q.Z1 });
                    foreach (var z in yat) Ekle(ParcaTuru.Capraz, k, xs0, z, xs1, z);   // düğüm hizasında yatay eleman, iki ucu iç dikmelere bindirilir
                    continue;
                }
                p.Parcalar.Add(new Parca { Tur = ParcaTuru.Capraz, X0 = c.X0, Z0 = 0, X1 = c.X1, Z1 = H, Gen = G.SeritGen, Kal = G.SeritT });
                p.Parcalar.Add(new Parca { Tur = ParcaTuru.Capraz, X0 = c.X0, Z0 = H, X1 = c.X1, Z1 = 0, Gen = G.SeritGen, Kal = G.SeritT });
            }
        }

        // ------------------------------------------------------------------ ankrajlar
        private void AnkrajlariKur()
        {
            double ara = G.AnkrajAralik * 1000; int disinda = 0;
            foreach (var p in Paneller)
            {
                var d = p.D; double bf = d.Dikme.B;
                var dikmeX = p.Parcalar.Where(q => q.Tur is ParcaTuru.Dikme or ParcaTuru.KenarDikme or ParcaTuru.YastikDikme).Select(q => q.X0).ToList();
                double Kaydir(double x, double a, double b)
                {
                    for (int i = 0; i < 6 && dikmeX.Any(s => Math.Abs(s - x) < bf / 2 + 35); i++) x += x < (a + b) / 2 ? 40 : -40;
                    return b - a < 90 ? (a + b) / 2 : Math.Clamp(x, a + 40, b - 40);
                }
                foreach (var r in p.Parcalar.Where(q => q.Tur == ParcaTuru.AltRay))
                {
                    double a = r.X0, b = r.X1, l = b - a;
                    if (l < 120) continue;
                    if (l < 400) { p.Ankraj.Add((Kaydir((a + b) / 2, a, b), false)); continue; }
                    double u0 = a + 150, u1 = b - 150; int n = Math.Max(1, (int)Math.Ceiling((u1 - u0) / ara - 1e-9));
                    for (int i = 0; i <= n; i++) p.Ankraj.Add((Kaydir(u0 + (u1 - u0) * i / n, a, b), false));
                }
                foreach (var c in p.Capraz)
                {
                    // çekme ankrajları çaprazın alt ucuyla çakışmaz: çaprazın başladığı uçta çift dikmenin dış yanında, öbür uçta göz içinde (o alt köşe boştur)
                    if (!KafesCapraz) { p.Ankraj.Add((c.X0 + bf / 2 + 55, true)); p.Ankraj.Add((c.X1 - bf / 2 - 55, true)); continue; }
                    bool sag = KafesSagdan(p, c, bf);
                    p.Ankraj.Add(sag ? (c.X0 + bf + 55, true) : (c.X0 - bf - 55, true));
                    p.Ankraj.Add(sag ? (c.X1 + bf + 55, true) : (c.X1 - bf - 55, true));
                }
                // çekme ankrajına 80 mm'den yakın kayma ankrajı gereksiz
                p.Ankraj = p.Ankraj.Where(q => q.Cekme || !p.Ankraj.Any(o => o.Cekme && Math.Abs(o.X - q.X) < 80)).OrderBy(q => q.X).ToList();
                foreach (var (x, cek) in p.Ankraj)
                {
                    var (gx, gy) = d.Nokta(p.X0 + x);
                    var an = new Ankraj { X = gx, Y = gy, Cekme = cek, D = d };
                    if (Tem != null) { var o = Tem.Oturma(gx - 5, gy - 5, gx + 5, gy + 5); an.HatilUstunde = o.Oran > 0.5; if (!an.HatilUstunde) disinda++; }
                    Ankrajlar.Add(an);
                }
            }
            if (Tem != null)
            {
                foreach (var d in Duvarlar)
                {
                    var o = d.Yatay ? Tem.Oturma(d.A0, d.S0, d.A1, d.S1) : Tem.Oturma(d.S0, d.A0, d.S1, d.A1);
                    if (o.Oran < 0.9 && o.Oran >= 0.8) Uyarilar.Add($"{d.Ad} duvarının %{(1 - o.Oran) * 100:0}'i temel hatılı üstünde değil; bu bölümde ray zemin betonuna (şap altı döşeme betonu) ankrajlanır ya da temele hatıl eklenir.");
                }
            }
        }

        // ------------------------------------------------------------------ aşıklar (makas aralarında)
        private void CatiMetraj()
        {
            double ov = Sacak, kos = Math.Sqrt(1 + Egim * Egim), A = Aciklik, U = Uzunluk, yari = A / 2 + ov;
            bool kirma = G.Kirma && U >= A - 1;
            double ic = Math.Max(1, yari - 2 * AsikUcPay);
            // aşık sıraları: saçak ucundan AsikUcPay içeride başlar, eğim boyunca SABİT aralıkla (kullanıcı: eğik aralık, ör. 610 mm) dizilir; son sıra mahyadan AsikUcPay
            // içeride. Mahyadaki son aralık kalan kadardır; 150 mm'den kısa kalırsa bir önceki sıra kaldırılır (aşıklar mahyada birbirine binmesin).
            double sPlan = Math.Max(100, G.AsikAralik * 1000 / kos); AsikPlanAralik = sPlan;
            var dSira = new List<double>(); for (double dd = AsikUcPay; dd < AsikUcPay + ic - 1; dd += sPlan) dSira.Add(dd);
            if (dSira.Count > 1 && AsikUcPay + ic - dSira[^1] < 150) dSira.RemoveAt(dSira.Count - 1);
            dSira.Add(AsikUcPay + ic);
            // makasın ekseni boyunca kapladığı aralık (saçak kuyrukları dahil)
            (double Lo, double Hi) Aralik(Makas m, bool uBoyunca)
            {
                double a = uBoyunca ? m.P0.U : m.P0.V, b = uBoyunca ? m.P1.U : m.P1.V, yon = Math.Sign(b - a);
                a -= yon * m.Kuyruk; if (!m.Tek) b += yon * m.Kuyruk;
                return (Math.Min(a, b), Math.Max(a, b));
            }
            var uBoy = Makaslar.Where(m => !m.Kirim && Math.Abs(m.P0.V - m.P1.V) < 1).ToList();   // u doğrultusunda uzanan (v sabit)
            var vBoy = Makaslar.Where(m => !m.Kirim && Math.Abs(m.P0.U - m.P1.U) < 1).ToList();   // v doğrultusunda uzanan (u sabit)
            // aşık sırası makasların ÜSTÜNDEN sürekli geçer (her makasta iki kanadından birer vida); yalnız parça boyu AsikParcaMax'ı aşarsa
            // bir makasın üstünde eklenir. Kırma çatıda uçlar kırım hattında (kırım makasının üstünde), beşikte kalkan makasının ötesinde saçağa konsol.
            void Sira(bool uSabit, double sabit, double lo, double hi, double d)
            {
                if (hi - lo < 150) return;
                var mes = new List<double>();
                foreach (var m in uSabit ? uBoy : vBoy)
                {
                    double konum = uSabit ? m.P0.V : m.P0.U; if (konum <= lo + 60 || konum >= hi - 60) continue;
                    var ar = Aralik(m, uSabit); if (sabit < ar.Lo - 1 || sabit > ar.Hi + 1) continue;
                    mes.Add(konum);
                }
                mes = mes.Distinct().OrderBy(v => v).ToList();
                AsikKesisim += mes.Count + (kirma ? 2 : 0);                       // kırmada iki uç kırım makasına oturur
                var dayanak = new List<double>(mes); if (kirma) { dayanak.Insert(0, lo); dayanak.Add(hi); }
                for (int i = 0; i + 1 < dayanak.Count; i++) AsikAciklik = Math.Max(AsikAciklik, dayanak[i + 1] - dayanak[i]);
                double bas = lo;
                for (int i = 0; i < mes.Count; i++)
                {
                    double sonraki = i + 1 < mes.Count ? mes[i + 1] : hi;
                    if (sonraki - bas > AsikParcaMax) { Asiklar.Add(uSabit ? (sabit, bas, sabit, mes[i], d) : (bas, sabit, mes[i], sabit, d)); bas = mes[i]; AsikEk++; }
                }
                Asiklar.Add(uSabit ? (sabit, bas, sabit, hi, d) : (bas, sabit, hi, sabit, d));
            }
            foreach (double d in dSira)
            {
                foreach (double uu in new[] { -ov + d, A + ov - d })
                    Sira(true, uu, kirma ? -ov + d : -ov + AsikUcPay, kirma ? U + ov - d : U + ov - AsikUcPay, d);
                if (kirma) foreach (double vv in new[] { -ov + d, U + ov - d }) Sira(false, vv, -ov + d, A + ov - d, d);
            }
            // tavan aşıkları: alt başlık kotunda, makaslara dik, makas aralarında (kırma uçlarında bölgeye göre yön değişir)
            if (G.TavanAsikAralik > 0.05)
            {
                double sT = G.TavanAsikAralik * 1000, enUzun = 1.6 * Math.Max(G.MakasAralik * 1000, YarimAralik);
                bool UcBolge(double u, double v) => kirma && Math.Min(v, U - v) < A / 2 - 1 && Math.Min(v, U - v) < Math.Min(u, A - u);   // uç yarım makasları (v doğrultusunda) bölgesi
                void TSira(bool uSabit, double sabit, double hi)
                {
                    var kes = new List<double> { 0, hi };
                    foreach (var m in uSabit ? uBoy : vBoy)
                    {
                        double konum = uSabit ? m.P0.V : m.P0.U; if (konum <= 60 || konum >= hi - 60) continue;
                        var ar = Aralik(m, uSabit); if (sabit < ar.Lo - 1 || sabit > ar.Hi + 1) continue;
                        kes.Add(konum);
                    }
                    if (kirma) { double ds = uSabit ? Math.Min(sabit, A - sabit) : Math.Min(sabit, U - sabit); if (uSabit) { kes.Add(ds); kes.Add(U - ds); } else if (ds < A / 2) { kes.Add(ds); kes.Add(A - ds); } }
                    kes = kes.Where(q => q >= 0 && q <= hi).Select(q => Math.Round(q, 1)).Distinct().OrderBy(q => q).ToList();
                    for (int i = 0; i + 1 < kes.Count; i++)
                    {
                        double a = kes[i], b = kes[i + 1], o = (a + b) / 2; if (b - a < 200 || b - a > enUzun) continue;
                        bool uc = uSabit ? UcBolge(sabit, o) : UcBolge(o, sabit);
                        if (uSabit == uc) continue;   // v boyunca uzanan aşık yalnız u doğrultulu makasların, u boyunca uzanan yalnız uç yarım makaslarının arasında
                        TavanAsiklar.Add(uSabit ? (sabit, a, sabit, b) : (a, sabit, b, sabit));
                    }
                }
                // sabit aralık (üst aşıklar gibi): duvar yüzünden sT aralıkla; son aralık kalan kadar, 150 mm'den kısa kalırsa son sıra konmaz
                for (double u = sT; u < A - 150; u += sT) TSira(true, u, U);
                if (kirma)
                    for (double v = sT; v < A / 2 - 75; v += sT) { TSira(false, v, A); TSira(false, U - v, A); }
            }
        }

        public IEnumerable<Makas> MakasTipleri => Makaslar.GroupBy(m => m.Tip).Select(g => g.First());
        public int MakasAdet(string tip) => Makaslar.Count(m => m.Tip == tip);
        /// <summary>Bir makasın profil ağırlığı (kg; başlıklar + örgü + saçak kuyruğu, bağlantı / levha hariç — paneller gibi). Çift makasta tek makasın ağırlığı.</summary>
        public double MakasKg(Makas m)
        {
            double kos = Math.Sqrt(1 + m.Egim * m.Egim);
            return m.Cubuk.Sum(c => PrefabrikHesap.Boy(m, c) / 1000 * (c.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik ? MBaslik.G : MOrgu.G)) + MBaslik.G * (m.Tek ? 1 : 2) * m.Kuyruk / 1000 * kos;
        }
        /// <summary>Makas listesi: tip, makas adedi (çift makasta iki makas sayılır), açıklık, kg / makas, toplam kg.</summary>
        public List<(string Tip, int Adet, double Span, double Kg, double Toplam)> MakasListe() =>
            MakasTipleri.Select(m => { int n = MakasAdet(m.Tip) * (m.Cift ? 2 : 1); double kg = MakasKg(m); return (m.Tip + (m.Cift ? " (çift)" : ""), n, m.Span, kg, n * kg); }).ToList();
    }
}

namespace CelikPrefabrik
{
    /// <summary>Hesapla belirlenen boşluk düzeni: kenar dikmesi adedi, lento türü.</summary>
    public sealed class BoslukAyar { public int Kenar = 1, LentoAdet = 2; public bool Kafes; }
}
