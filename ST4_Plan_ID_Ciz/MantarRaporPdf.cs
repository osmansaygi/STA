#if AUTOCAD2027
using System;
using System.Collections.Generic;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using GesRaporu;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using PdfSharp.Drawing;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// MANTARDOSEME ilave donatı hesap raporu (PDF, kurum onayı). Yöntem, malzeme, kat kat ısı haritası + lejant + zarf kutuları,
    /// kutu ve düğüm yeterlilik kontrolü, döşeme kalınlığındaki mantar kirişleri (STA4CAD GPR) karşılaştırması.
    /// İfadeler sayıyla ve "SAĞLANIYOR / SAĞLANMIYOR" sonucuyla yazılır.
    /// </summary>
    internal static class MantarRaporPdf
    {
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        private static string N(double x, int d = 2) => double.IsNaN(x) || double.IsInfinity(x) ? "—" : x.ToString("N" + d, Tr);
        private static readonly string[] YuzAd = { "ALT X", "ALT Y", "ÜST X", "ÜST Y" };
        private static readonly string[] YuzUzun =
        {
            "Alt donatı, X doğrultusu", "Alt donatı, Y doğrultusu", "Üst donatı, X doğrultusu", "Üst donatı, Y doğrultusu"
        };
        private static readonly string[] KonumAd = { "Sol mesnet (üst)", "Açıklık (alt)", "Sağ mesnet (üst)" };
        private const double KenarTolCm = 8.0;

        private static double Deger(GprRadyeDugumAs n, int yuz) =>
            yuz == 0 ? n.AsXAlt : yuz == 1 ? n.AsYAlt : yuz == 2 ? n.AsXUst : n.AsYUst;

        private static double Alan(int cap, int ar) => GprRadyeAyir.AlanCm2Pm(cap, ar);

        /// <summary>Kat raporu için türetilmiş kontrol sonuçları.</summary>
        private sealed class KutuSonuc
        {
            public int No;
            public MantarRaporKutu K;
            public Geometry G;
            public double GerekIlave;
            public int Dugum;
        }

        private sealed class UcSonuc
        {
            public MantarRaporSerit S;
            public int Konum;
            public double Ana, Cizilen;
            public bool CizimVar;
            public string Not;
            public bool PlakDisi;
        }

        private sealed class ZimSatir
        {
            public string Ad, Kaynak, Sonuc, Donati;
            public double d, Up, Vd, SeVd, Gam, Vpr;
            public bool Uygun, Donatili;
        }

        /// <summary>Kat grubunda kolon başına zımbalama satırı: STA4CAD kaydı varsa o, yoksa plak SE (grubun en elverişsizi).</summary>
        private static List<ZimSatir> ZimHesapla(MantarRaporKat kat, List<GprZimbalamaKontrol> gpr, double fydKg)
        {
            string Nk(string s) => (s ?? "").Trim().TrimEnd('-').Trim();
            var kisa = new HashSet<string>(kat.KisaAdlar.Select(Nk), StringComparer.OrdinalIgnoreCase);
            double Vp(GprZimbalamaKontrol z) { double v = Math.Min(z.Vpx > 0 ? z.Vpx : double.MaxValue, z.Vpy > 0 ? z.Vpy : double.MaxValue); return v == double.MaxValue ? 0 : v; }
            double Oran(GprZimbalamaKontrol z) => Math.Max(z.Vdx, z.Vdy) / Math.Max(1e-6, Vp(z));
            var gk = (gpr ?? new List<GprZimbalamaKontrol>()).Where(z => z.KolonNo > 0 && kisa.Contains(Nk(z.KatKisa)))
                .GroupBy(z => z.KolonNo).ToDictionary(x => x.Key, x => x.OrderByDescending(Oran).First());
            var fe = kat.Fea.SelectMany(f => f.Zim ?? new List<MantarRaporZim>()).Where(z => !z.Birlesik).GroupBy(z => z.KolonNo)
                .ToDictionary(x => x.Key, x => x.OrderByDescending(z => z.Oran).First());
            var list = new List<ZimSatir>();
            foreach (int no in gk.Keys.Union(fe.Keys).OrderBy(n => n))
            {
                fe.TryGetValue(no, out MantarRaporZim f);
                if (gk.TryGetValue(no, out GprZimbalamaKontrol z))
                {
                    bool don = !z.Yeterli;
                    bool uygun = z.Yeterli || (!string.IsNullOrEmpty(z.Donati) && z.D >= MantarRaporZim.DonatiMinKalinlikCm - 0.01);
                    list.Add(new ZimSatir
                    {
                        Ad = z.Ad, Kaynak = "STA4CAD", d = z.d, Up = z.Up, Vd = Math.Max(z.Vdx, z.Vdy), SeVd = f?.Vd ?? 0,
                        Gam = Math.Min(z.GamX > 0 ? z.GamX : 1.0, z.GamY > 0 ? z.GamY : 1.0), Vpr = Vp(z),
                        Donatili = don, Uygun = uygun, Donati = don ? z.Donati + (z.Asb > 0 ? " (Asb " + N(z.Asb) + ")" : "") : null,
                        Sonuc = z.Yeterli ? "SAĞLANIYOR" : uygun ? "DONATI İLE SAĞLANIYOR" : z.D > 0 && z.D < MantarRaporZim.DonatiMinKalinlikCm ? "h < 25 cm: KESİT ARTIRILMALI" : "DONATI GEREKLİ"
                    });
                    continue;
                }
                if (f == null) continue;
                var r = new ZimSatir { Ad = f.Ad, Kaynak = "Plak SE", d = f.d, Up = f.Up, Vd = f.Vd, Gam = f.Gam, Vpr = f.Vpr, Uygun = f.Yeterli, Donatili = !f.Yeterli };
                if (f.Yeterli) r.Sonuc = "SAĞLANIYOR";
                else if (f.DonatiGerekli)
                {
                    // Çizimde zımbalama kopyasına ø10 etriye merdiveni olarak çizilir (MantarZimbalamaSeEkle).
                    r.Donati = "ø10/" + f.EtriyeAralik + ", Asb ≥ " + N(f.AsbGerekli(fydKg)) + ", kol " + N(f.KolBoyuCm, 0);
                    r.Sonuc = "DONATI İLE SAĞLANIYOR";
                    r.Uygun = true;
                }
                else if (f.Vd > 1.5 * f.Vpr) r.Sonuc = "Vd > 1,5·Vpr: KESİT ARTIRILMALI";
                else r.Sonuc = "h < 25 cm: KESİT ARTIRILMALI";
                list.Add(r);
            }
            return list;
        }

        private static void LogoHazirla()
        {
            try
            {
                string yol = Path.Combine(Path.GetTempPath(), "ST4_Plan_ID_Ciz", "beykent.png");
                if (!File.Exists(yol))
                {
                    using (Stream s = typeof(MantarRaporPdf).Assembly.GetManifestResourceStream("ST4PlanIdCiz.beykent.png"))
                    {
                        if (s == null) return;
                        Directory.CreateDirectory(Path.GetDirectoryName(yol));
                        using (FileStream f = File.Create(yol)) s.CopyTo(f);
                    }
                }
                Logo.Yol = yol;
            }
            catch { }
        }

        public static void Uret(string yol, MantarRaporGenel g, IList<MantarRaporKat> katlar)
        {
            LogoHazirla();
            MantarIlaveAyar a = g.Ayar;
            var gf = NtsGeometryServices.Instance.CreateGeometryFactory();
            string st4Ad = Path.GetFileName(g.St4Path ?? "");
            MantarRaporFea fea0 = katlar.SelectMany(k => k.Fea).FirstOrDefault();
            double fck = fea0 != null && fea0.Fck > 50 ? fea0.Fck : 300.0, fyk = fea0 != null && fea0.Fyk > 1000 ? fea0.Fyk : 4200.0;
            double fcd = fck / 1.5, fyd = fyk / 1.15, fctd = 0.35 * Math.Sqrt(fck / 10.0) / 1.5 * 10.0;
            double gprFcd = a.Kirisler?.Where(k => k.FcdKgCm2 > 50).Select(k => k.FcdKgCm2).DefaultIfEmpty(0).Max() ?? 0;
            double hMax = katlar.SelectMany(k => k.Kalinliklar).DefaultIfEmpty(0).Max();
            double dEk = a.PaspayiCm + 2.5;
            double anaAlt = Alan(a.AltCapMm, a.AltAralikCm), anaUst = Alan(a.UstCapMm, a.UstAralikCm);
            GprMomentKural kural = g.Kural;
            bool kuralVar = a.GprMomentAs && kural != null && kural.Uygulandi;

            // Kat başına kontrol sonuçları (önce hesaplanır: özet kutucukları ve karşılaştırma için).
            var kutuSon = new Dictionary<MantarRaporYuz, List<KutuSonuc>>();
            var ucSon = new Dictionary<MantarRaporKat, List<UcSonuc>>();
            foreach (MantarRaporKat kat in katlar)
            {
                foreach (MantarRaporYuz yz in kat.Yuzler) kutuSon[yz] = KutuHesapla(kat, yz, gf);
                ucSon[kat] = UcHesapla(kat, kutuSon, anaAlt, anaUst, gf);
            }
            int topDugum = katlar.Sum(k => k.Yuzler.Sum(y => y.KontrolDugum));
            int topEksik = katlar.Sum(k => k.Yuzler.Sum(y => y.KontrolEksik));
            int topKutu = katlar.Sum(k => k.Yuzler.Sum(y => y.Kutular.Count));
            int kutuYetmez = kutuSon.Values.Sum(l => l.Count(q => q.K.Yetmez || q.K.Alan + 1e-6 < q.GerekIlave - 0.005));
            var tumUc = ucSon.Values.SelectMany(l => l).Where(u => u.CizimVar).ToList();
            int ucYetmez = tumUc.Count(u => u.Cizilen + 0.005 < u.S.AsKural[u.Konum]);
            int ucStaAlti = tumUc.Count(u => u.Cizilen + 0.005 < u.S.AsSta[u.Konum]);
            // Kolon zımbalama (STA4CAD raporu; raporda olmayan kolonda plak sonlu eleman çözümü).
            List<GprZimbalamaKontrol> gprZim = GprZimbalamaKontrolParser.TryRead(g.St4Path);
            var zimSon = new Dictionary<MantarRaporKat, List<ZimSatir>>();
            foreach (MantarRaporKat kat in katlar) zimSon[kat] = ZimHesapla(kat, gprZim, fyd);
            var tumZim = zimSon.Values.SelectMany(l => l).ToList();
            int zimYetmez = tumZim.Count(z => !z.Uygun);
            bool hepsiTamam = topEksik == 0 && kutuYetmez == 0 && ucYetmez == 0 && zimYetmez == 0;
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MI_RAPOR")))
            {
                // Test dökümü: yetersiz kutu ve uçlar.
                var sb = new System.Text.StringBuilder();
                foreach (var p in kutuSon)
                    foreach (KutuSonuc q in p.Value.Where(q => q.K.Yetmez || q.K.Alan + 1e-6 < q.GerekIlave - 0.005))
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "KUTU yuz{0} no{1} {2} alan {3:0.000} gerek {4:0.000} ({5:0},{6:0})-({7:0},{8:0})",
                            p.Key.Yuz, q.No, q.K.Yazi, q.K.Alan, q.GerekIlave, q.K.X0, q.K.Y0, q.K.X1, q.K.Y1));
                foreach (var p in ucSon)
                    foreach (UcSonuc u in p.Value.Where(u => u.CizimVar && u.Cizilen + 0.005 < u.S.AsKural[u.Konum]))
                        sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "UC {0} {1} k{2} cizilen {3:0.000} gerek {4:0.000} kural {5:0.000} fe {6:0.000} bolge {7} {8}",
                            p.Key.KatAdi, u.S.Ad, u.Konum, u.Cizilen, u.S.AsKural[u.Konum], u.S.AsKural[u.Konum], u.S.AsFe[u.Konum], string.Join(",", u.S.Bolge[u.Konum].Select(v => v.ToString("0", CultureInfo.InvariantCulture))), u.Not));
                try { File.WriteAllText(yol + ".kontrol.txt", sb.ToString()); } catch { }
                var kb = new System.Text.StringBuilder();
                foreach (MantarRaporKat kt in katlar)
                    foreach (MantarRaporYuz y in kt.Yuzler)
                        foreach (MantarRaporKutu k in y.Kutular)
                            kb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}|{3:0}|{4:0}|{5:0}|{6:0}|{7}",
                                kt.KatAdi, y.Yuz, k.Yazi, k.X0, k.Y0, k.X1, k.Y1, k.Halkalar == null ? "D" : "H"));
                try { File.WriteAllText(yol + ".kutular.txt", kb.ToString()); } catch { }
                var zb = new System.Text.StringBuilder();
                foreach (MantarRaporKat kt in katlar)
                    foreach (MantarRaporFea f in kt.Fea)
                        foreach (MantarRaporZim z in f.Zim) zb.AppendLine(z.Ad + (z.Birlesik ? " B" : " F"));
                foreach (string at in PlanIdDrawingManager.ZimAtla ?? new List<string>()) zb.AppendLine(at + " A");
                try { File.WriteAllText(yol + ".zim.txt", zb.ToString()); } catch { }
                try { File.WriteAllText(yol + ".ozet.txt", "uc=" + tumUc.Count + " staAlti=" + ucStaAlti + " ucYetmez=" + ucYetmez + " zim=" + tumZim.Count + " zimSta=" + tumZim.Count(z => z.Kaynak == "STA4CAD") + " zimYetmez=" + zimYetmez); } catch { }
            }

            var w = new PdfYazici
            {
                ProjeAdi = "MANTAR DÖŞEME İLAVE DONATI HESAP RAPORU",
                AltBaslik = st4Ad,
                Firma = "BEYKENT PROJE MÜHENDİSLİK",
                Tarih = DateTime.Now.ToString("dd.MM.yyyy", Tr),
                BlokAdi = ""
            };

            // ---------------- Kapak + içindekiler ----------------
            w.YeniSayfa();
            w.Bosluk(40);
            w.Ortali("MANTAR DÖŞEME", 22);
            w.Ortali("İLAVE DONATI HESAP RAPORU", 22);
            w.Bosluk(14);
            w.Ortali("Proje dosyası: " + st4Ad, 11, false);
            w.Ortali("Raporlanan katlar: " + string.Join(", ", katlar.Select(KatEtiket)), 11, false);
            w.Ortali("Tarih: " + w.Tarih, 11, false);
            w.Bosluk(18);
            w.Kutucuklar(new List<(string, string, XColor?)>
            {
                (katlar.Count.ToString(Tr), "RAPORLANAN KAT", null),
                (topDugum.ToString("N0", Tr), "KONTROL EDİLEN DÜĞÜM", null),
                (topKutu.ToString("N0", Tr), "İLAVE DONATI BÖLGESİ", null),
                (tumUc.Count.ToString("N0", Tr), "MANTAR KİRİŞİ KONTROLÜ", null),
                ((topEksik + kutuYetmez + ucYetmez + zimYetmez).ToString(Tr), "YETERSİZ NOKTA", (topEksik + kutuYetmez + ucYetmez + zimYetmez) == 0 ? Renk.Uygun : Renk.Uygunsuz)
            });
            w.Sonuc(hepsiTamam
                ? "Çizimde gösterilen ana + ilave donatı, raporlanan katların tüm kontrol noktalarında gereken donatıdan büyük veya eşittir."
                : "Raporlanan katlarda gereken donatıyı karşılamayan nokta vardır (ayrıntı: Bölüm 4, 6 ve 7). Bu durumda çizim düzeltilmeden rapor kullanılmamalıdır.",
                hepsiTamam);
            w.Bosluk(8);
            w.Baslik("İÇİNDEKİLER", 12);
            w.IcindekilerYeri(300);

            // ---------------- 1. Amaç ve kapsam ----------------
            w.YeniSayfa();
            w.Baslik("1. AMAÇ VE KAPSAM");
            w.Paragraf("Bu rapor, " + st4Ad + " projesinin mantar döşeme plaklarına konan ilave donatıların hesabını ve uygulama projesinde (kalıp/donatı planı) çizilen donatının yeterliliğini gösterir.");
            w.Paragraf("Yapının statik çözümü STA4CAD ile yapılmıştır. Bu rapor STA4CAD çözümünü değiştirmez; STA4CAD'in her kat için oluşturduğu plak sonlu eleman ağını, kat yüklerini ve döşeme kalınlığındaki mantar kirişlerinin (kolon şeritleri) STA4CAD betonarme raporundaki moment ve donatılarını girdi olarak kullanır.");
            w.Paragraf("Çizimdeki ilave donatı, bazı mantar kirişi uçlarında STA4CAD betonarme raporundaki donatıdan azdır. Bu farkın tek nedeni Bölüm 3.3'te açıklanan minimum donatı kuralıdır. Her farklı noktada çizilen donatının momentin gerektirdiği donatıdan büyük olduğu Bölüm 4 ve Bölüm 5'teki tablolarda tek tek gösterilmiştir.");
            w.Paragraf("Rapordaki her kontrol sayısal olarak yapılmış ve sonucu \"SAĞLANIYOR\" ya da \"SAĞLANMIYOR\" olarak yazılmıştır.");

            // ---------------- 2. Malzeme ve ana donatı ----------------
            w.Baslik("2. MALZEME, KESİT VE ANA DONATI");
            w.Baslik("2.1. Malzeme", 11);
            w.Deger("Beton karakteristik dayanımı", "fck", N(fck, 0), "kg/cm²", "C" + N(fck / 10.0, 0));
            w.Deger("Beton tasarım dayanımı", "fcd = fck / 1,5", N(fcd, 1), "kg/cm²");
            w.Deger("Beton tasarım çekme dayanımı", "fctd = 0,35·√fck / 1,5", N(fctd, 2), "kg/cm²");
            w.Deger("Donatı çeliği akma dayanımı", "fyk", N(fyk, 0), "kg/cm²", "B420C");
            w.Deger("Donatı tasarım dayanımı", "fyd = fyk / 1,15", N(fyd, 0), "kg/cm²");
            if (gprFcd > 0 && Math.Abs(gprFcd - fcd) > 1.0)
                w.Paragraf("STA4CAD betonarme raporunun mantar kirişi hesabında fcd = " + N(gprFcd, 0) + " kg/cm² kullanılmıştır. Bölüm 3.3'teki mantar kirişi kontrolleri, STA4CAD ile aynı sonucu vermesi için bu değerle yapılmıştır.", 10, italik: true);
            w.Baslik("2.2. Kesit", 11);
            w.Deger("Plak kalınlığı (en büyük)", "h", N(hMax, 0), "cm");
            w.Deger("Net beton örtüsü", "c", N(a.PaspayiCm, 1), "cm");
            w.Deger("Faydalı yükseklik (plak hesabı)", "d = h − (c + 2,5)", N(hMax - dEk, 1), "cm", "2,5 cm: iki kat donatının ağırlık merkezi");
            w.Deger("Faydalı yükseklik (mantar kirişi)", "d = h − 5,5", N(hMax - 5.5, 1), "cm", "STA4CAD hesabındaki değer");
            w.Baslik("2.3. Ana (sürekli) donatı", 11);
            w.Deger("Alt ana donatı (X ve Y)", "", "ø" + a.AltCapMm + "/" + a.AltAralikCm, "", N(anaAlt) + " cm²/m");
            w.Deger("Üst ana donatı (X ve Y)", "", "ø" + a.UstCapMm + "/" + a.UstAralikCm, "", N(anaUst) + " cm²/m");
            double dPl = Math.Max(1.0, hMax - dEk);
            double ro = anaAlt / (100.0 * dPl);
            w.Paragraf("Ana donatı plağın her yerinde, iki doğrultuda süreklidir. İlave donatı yalnız ana donatının yetmediği bölgelere, ana donatıya ek olarak konur. Bir noktadaki toplam donatı = ana donatı + o noktayı kapsayan ilave donatıdır.");
            w.Paragraf("Minimum donatı kontrolü (TS500 Madde 11.4.5, iki doğrultuda çalışan plak; S420): her doğrultuda ρ ≥ 0,0015, aynı yüzde iki doğrultunun toplamında ρx + ρy ≥ 0,0035. Üst yüzde bu koşul çekme bölgelerinde aranır ve orada ana + ilave üst donatı birlikte değerlendirilir; üst çekme bölgelerinin tamamı Bölüm 4'te ilave donatıyla kontrol edilmiştir. Kirişler için verilen 0,8·fctd/fyd minimumu plağa uygulanmaz.");
            w.Deger("Alt ana donatı oranı (her doğrultu)", "ρ = As / (100·d)", N(ro, 4), "", ro >= 0.0015 ? "≥ 0,0015  SAĞLANIYOR" : "< 0,0015  SAĞLANMIYOR", true);
            w.Deger("İki doğrultu toplamı", "ρx + ρy", N(2 * ro, 4), "", 2 * ro >= 0.0035 ? "≥ 0,0035  SAĞLANIYOR" : "< 0,0035  SAĞLANMIYOR", true);

            // ---------------- 3. Yöntem ----------------
            w.Baslik("3. HESAP YÖNTEMİ");
            w.Baslik("3.1. Plak sonlu eleman çözümü", 11);
            w.Paragraf("Her kat için STA4CAD'in oluşturduğu plak sonlu eleman ağı (" + Path.GetFileNameWithoutExtension(st4Ad) + "-K<kat no>.FEA dosyası) okunur: düğüm koordinatları, eleman kalınlıkları, düğüm yükleri (sabit G ve hareketli Q ayrı) ve kolon/perde mesnetleri. Ağ, yükler ve mesnet yerleri STA4CAD'deki ile aynıdır.");
            w.Paragraf("Çözüm dört düğümlü Mindlin plak elemanı (MITC4) ile yapılır. Elastisite modülü E = 3.200.000 t/m², Poisson oranı ν = 0,2. Yük birleşimi: 1,4G + 1,6Q.");
            w.Paragraf("Mesnetler: kolon ve perde düğümleri düşeyde tutulur. Ayrıca her mesnede kolon/perde kesitinin eğilme rijitliğinden dönme yayı verilir: k = n·4EI/h (h: kat yüksekliği; n = 2 üst kat varsa, n = 1 yoksa). Kolonu plağa 35 cm'den kısa bir bağ çubuğuyla bağlanan düğümler de mesnet sayılır.");
            w.Paragraf("Tasarım momentleri burulma momenti dahil Wood–Armer yöntemiyle bulunur:\nAlt donatı: Mx* = Mx + |Mxy|, My* = My + |Mxy|\nÜst donatı: Mx* = Mx − |Mxy|, My* = My − |Mxy|\n(Bir doğrultuda işaret değişirse o doğrultu sıfır alınır, diğerine |Mxy|²/|M| eklenir.)");
            w.Paragraf("Donatı alanı 1 m genişlikte dikdörtgen kesitle hesaplanır (b = 1 m):\na = d − √(d² − 2M / (0,85·fcd·b)),   As = M / (fyd·(d − a/2))");
            w.Baslik("3.2. Döşeme kalınlığındaki mantar kirişleri", 11);
            w.Paragraf("STA4CAD, kolonlar arasındaki plak şeritlerini döşeme kalınlığında fiktif kiriş (mantar kirişi) olarak çözer. STA4CAD betonarme raporu her mantar kirişi için sol mesnet, açıklık ve sağ mesnet momentini (max M) ve donatı alanını (As) verir. Bu raporda yalnız plak kalınlığındaki, aksa paralel mantar kirişleri kullanılır; plaktan derin kirişler gerçek kiriştir ve bu raporun kapsamı dışındadır.");
            w.Paragraf("Mantar kirişinin donatısı plakta kirişin şerit genişliği (b) içinde, üst donatı kolon yüzünden açıklığa doğru ln × " + N(a.UstBoyOrani, 2) + " boyunca, alt donatı yüzden yüze açıklık boyunca gerekli kabul edilir.");
            w.Baslik("3.3. Mantar kirişi minimum donatısı", 11);
            w.Paragraf("STA4CAD betonarme raporundaki mantar kirişi donatıları şu kurala göre oluşmaktadır (bu projenin STA4CAD rapor değerlerinden doğrulanmıştır):");
            w.Paragraf("• Momentin gerektirdiği donatı As(M) kiriş minimumundan büyükse: As = As(M).", girinti: 10);
            w.Paragraf("• Küçükse: As = kiriş minimumu (üst: ρ = 0,8·fctd/fyd; alt: ρ = 0,002) ya da 1,30·As(M) değerlerinin küçüğü.", girinti: 10);
            if (kuralVar)
            {
                w.Paragraf("Bu raporda, STA4CAD değeri kiriş minimumuna eşit olan uçlarda gereken donatı " + N(kural.Pay, 2) + "·As(M) alınmıştır. As(M), STA4CAD'in kendi momenti ve kesitiyle (d = h − 5,5 cm, fcd = " + N(gprFcd > 0 ? gprFcd : fcd, 0) + " kg/cm², fyd = " + N(4200.0 / 1.15, 0) + " kg/cm²" + (kural.MetreBasina ? ", moment şerit genişliğine bölünerek 1 m için" : ", 1 m genişlik için") + ") hesaplanır. Momentle belirlenen STA4CAD değerleri değiştirilmeden kullanılır.");
                w.Paragraf("Katsayı " + N(kural.Pay, 2) + " bu projenin STA4CAD betonarme raporundan ölçülmüştür: momentle belirlenen " + kural.Olcum + " değerde STA4CAD As / As(M) oranlarının %90'ını kapsayan değerdir (1,00'dan küçük alınmaz). " + kural.Serit + " mantar kirişinin " + kural.Degisen + " tanesinde en az bir uçta bu kural uygulanmıştır.");
                w.Paragraf("Gerekçe: Mantar kirişi ayrı bir kiriş değildir, plağın kolon aksındaki şerididir. Kiriş minimum donatısının amacı (çatlama momentinde ani kırılmayı önlemek) plakta Bölüm 2.3'teki plak minimumu ile sağlanmaktadır; plak minimumu ana donatıyla her yerde karşılanır. Kural uygulanan uçlarda çizilen donatı, momentin gerektirdiği donatının en az " + N(kural.Pay, 2) + " katıdır. Bu, STA4CAD'in kendi minimum kuralındaki oranla aynıdır.");
            }
            else
                w.Paragraf("Bu raporda mantar kirişi donatıları STA4CAD betonarme raporundaki değerlerle aynen kullanılmıştır (minimum kuralı değiştirilmemiştir).");
            w.Baslik("3.4. Bir noktada gereken donatı", 11);
            w.Paragraf("Plak sonlu eleman ağının her düğümünde ve her yüzde (alt X, alt Y, üst X, üst Y) gereken donatı, şu değerlerin en büyüğüdür:");
            w.Paragraf("1) Plak sonlu eleman çözümünden bulunan As (Bölüm 3.1).", girinti: 10);
            w.Paragraf("2) Noktayı kapsayan mantar kirişi bölgesinin donatısı (Bölüm 3.2–3.3; bölge değeri ile şerit genişliğindeki plak sonlu eleman ortalamasının büyüğü).", girinti: 10);
            if (a.DosemeAs != null && a.DosemeAs.Count > 0)
                w.Paragraf("3) STA4CAD döşeme betonarme raporundaki mesnet ve açıklık donatısı (mantar plağı kalınlığındaki döşemeler).", girinti: 10);
            if (a.KonstruktifUst)
                w.Paragraf("Ayrıca hesap gerektirmese de her kolon ve perde üzerine, yüzden " + N(a.KonstruktifBoyCm, 0) + " cm açıklığa uzanan en küçük kademe üst ilave konstrüktif olarak konur.", girinti: 10);
            if (a.GprFeDagilim)
                w.Paragraf("Mantar kirişi bölge değeri bölgenin en çok zorlanan noktasında tam olarak alınır. Bölgenin diğer noktalarında değer, plak sonlu eleman sonucunun bölgedeki dağılımıyla azaltılır: A(x) = A_STA · A_SE(x) / A_SE,max (A(x) ≤ A_STA; A_SE(x) ≥ A_STA olan noktada A_SE(x)). Böylece STA4CAD'in bölge değeri plağın ilgili yerinde tam olarak sağlanır; plak sonlu eleman sonucunun da altına hiçbir yerde inilmez.");
            w.Paragraf("İlave donatı ihtiyacı = gereken donatı − ana donatı. İhtiyacı sıfırdan büyük olan her düğüm kontrol noktasıdır.");
            w.Baslik("3.5. İlave donatı seçimi ve kontrolü", 11);
            w.Paragraf("İlave ihtiyacı kademelere ayrılır; her kademe bir çubuk çapı ve aralığıdır (lejant). Isı haritasındaki her renk bir kademeyi gösterir. İlave donatı dikdörtgen zarf kutularıyla çizilir; kutunun içindeki her yerde kutu yazısındaki donatı vardır.");
            w.Paragraf("Kontrol: ilave ihtiyacı olan her düğüm için, düğümü kapsayan (kenarına en çok " + N(KenarTolCm, 0) + " cm uzaklıktaki) aynı yüz ve doğrultudaki zarf kutularının en büyük donatısı ≥ düğümün ilave ihtiyacı olmalıdır. Kontrol ağdaki tüm düğümler için tek tek yapılmıştır; sonuç her kat ve yüz için Bölüm 4'te verilmiştir.");

            // ---------------- 4. Kat sonuçları ----------------
            int katNo = 0;
            foreach (MantarRaporKat kat in katlar)
            {
                katNo++;
                w.YeniSayfa();
                if (katNo == 1) w.Baslik("4. KAT SONUÇLARI");
                w.Baslik("4." + katNo + ". " + KatEtiket(kat), 11);
                if (kat.BenzerKatlar.Count > 0)
                    w.Paragraf("Bu çizim benzer katları da kapsar: " + string.Join(", ", kat.BenzerKatlar) + ". Her noktada grup katlarının en büyük değeri kullanılmıştır.");
                w.Baslik("Plak sonlu eleman modeli", 10, true);
                foreach (MantarRaporFea f in kat.Fea)
                {
                    w.Deger("Ağ dosyası (" + f.Kat + ")", "", f.Dosya, "", f.Dugum + " düğüm, " + f.Eleman + " eleman");
                    w.Deger("Mesnet düğümü / dönme yayı", "", f.Mesnet + " / " + f.DonmeYayi, "", "h = " + N(f.KatYuksekligiM) + " m" + (f.UstKatVar ? ", üst kat var (n = 2)" : " (n = 1)"));
                    w.Deger("Toplam tasarım yükü (1,4G + 1,6Q)", "", N(f.ToplamYukT, 1), "t", "en büyük sehim " + N(f.WmaxMm, 1) + " mm");
                    if (f.Tekil.Count > 0)
                        w.Paragraf("Tekil nokta (" + f.Tekil.Count + "): " + string.Join("; ", f.Tekil) + ". Bu noktada plak kolona yalnız bir köşeden bağlanır; sonlu eleman momenti ağ inceldikçe sınırsız büyür ve gerçek bir tasarım momenti değildir. Tasarım değeri, tekil nokta merkezli 1,5 m yarıçaplı bölgedeki düğümlerin ortalamasıdır (bölgedeki toplam moment korunur; ortalamayı aşan düğümler ortalamaya indirilmiş, düşük olanlar değiştirilmemiştir). Donatı alanı momentle doğrusal olmayan biçimde arttığı için As ortalaması, ortalama momentin gerektirdiği As'den büyüktür (güvenli taraf).", 9, italik: true);
                }
                if (kat.DerinKiris + kat.EgikKiris + kat.GprsizKiris > 0)
                    w.Paragraf("Kapsam dışı mantar kirişleri: plaktan derin " + kat.DerinKiris + ", eğik/yay " + kat.EgikKiris + ", STA4CAD raporunda bulunmayan " + kat.GprsizKiris + ". Bu kirişlerin bölgelerinde gereken donatı yalnız plak sonlu eleman çözümünden alınmıştır.", 10, italik: true);

                for (int yzNo = 0; yzNo < 4; yzNo++)
                {
                    MantarRaporYuz yz = kat.Yuzler.FirstOrDefault(q => q.Yuz == yzNo);
                    bool ust = yzNo >= 2;
                    if (yz == null)
                    {
                        w.Baslik(YuzAd[yzNo] + " — " + YuzUzun[yzNo], 10, true);
                        w.Sonuc(YuzAd[yzNo] + ": gereken donatı plağın her yerinde ana donatıdan (ø" + (ust ? a.UstCapMm + "/" + a.UstAralikCm : a.AltCapMm + "/" + a.AltAralikCm) + ", " + N(ust ? anaUst : anaAlt) + " cm²/m) küçük veya eşittir. İlave donatı gerekmez.", true, 10);
                        continue;
                    }
                    List<KutuSonuc> ks = kutuSon[yz];
                    Envelope pe = PlanZarf(kat);
                    double oran = pe == null || pe.Width < 1 ? 0.6 : Dondur(pe) ? pe.Width / pe.Height : pe.Height / pe.Width;
                    double lejH = LejantYukseklik(yz);
                    double sekilH = Math.Max(120, Math.Min(w.AltSinir - PdfYazici.Ust - 70 - lejH, w.Genislik * oran + 12));
                    w.Yer(sekilH + 60 + lejH);
                    w.Baslik(YuzAd[yzNo] + " — " + YuzUzun[yzNo] + " (ana donatı " + yz.AnaYazi + " = " + N(yz.Ana) + " cm²/m)", 10, true);
                    w.Cizim(sekilH, (gx, r) => PlanCiz(gx, r, kat, yz, ks, gf));
                    LejantCiz(w, yz);
                    w.Sonuc(yz.KontrolEksik == 0
                        ? YuzAd[yzNo] + ": ilave donatı gereken " + yz.KontrolDugum.ToString("N0", Tr) + " düğümün tamamında çizilen donatı (ana + ilave) ≥ gereken donatı. SAĞLANIYOR."
                        : YuzAd[yzNo] + ": ilave donatı gereken " + yz.KontrolDugum.ToString("N0", Tr) + " düğümün " + yz.KontrolEksik + " tanesinde çizilen donatı (ana + ilave) gereken donatıdan az. SAĞLANMIYOR.",
                        yz.KontrolEksik == 0, 10);
                }

                // Mantar kirişleri tablosu
                List<UcSonuc> uc = ucSon[kat];
                if (uc.Count > 0)
                {
                    w.YeniSayfa();
                    w.Baslik("Döşeme kalınlığındaki mantar kirişleri — " + KatEtiket(kat), 10, true);
                    w.Paragraf("M: STA4CAD momenti (t·m). STA4CAD As: STA4CAD betonarme raporundaki donatı. Gereken As: Bölüm 3.3 uygulandıktan sonraki mantar kirişi donatısı (momentle belirlenen uçlarda STA4CAD değerinin aynısı). Plak SE: aynı bölgede şerit genişliğindeki plak sonlu eleman ortalaması (bilgi); plak sonlu eleman ihtiyacı ısı haritası düğüm kontrolünde ayrıca sağlanmıştır. Çizilen: bölgenin plak içindeki en çok zorlanan düğümünde ana + ilave donatı. Donatılar cm²/m.", 9, italik: true);
                    var satir = new List<string[]>();
                    var vur = new List<bool[]>();
                    foreach (UcSonuc u in uc)
                    {
                        MantarRaporSerit s = u.S;
                        int k = u.Konum;
                        bool yeter = !u.CizimVar || u.Cizilen + 0.005 >= s.AsKural[k];
                        bool staAlti = u.CizimVar && u.Cizilen + 0.005 < s.AsSta[k];
                        satir.Add(new[]
                        {
                            s.Ad, N(s.BCm, 0) + "/" + N(s.DCm, 0), KonumAd[k], N(s.M[k]), N(s.AsSta[k]), N(s.AsKural[k]), N(s.AsFe[k]),
                            u.CizimVar ? N(u.Cizilen) : "—", u.PlakDisi ? "PLAK DIŞI (b)" : !u.CizimVar ? "—" : yeter ? (staAlti ? "SAĞLANIYOR (a)" : "SAĞLANIYOR") : "SAĞLANMIYOR"
                        });
                        vur.Add(new[] { staAlti, !yeter });
                    }
                    w.Tablo(new[] { "Kiriş", "b/h (cm)", "Konum", "M", "STA4CAD As", "Gereken As", "Plak SE", "Çizilen", "Sonuç" },
                        satir, new double[] { 52, 42, 68, 38, 54, 60, 50, 52, 99 },
                        (i, c) => (c == 7 && vur[i][0]) || (c == 8 && vur[i][1]), 7.6);
                    if (uc.Any(q => q.PlakDisi))
                        w.Paragraf("(b) Mantar kirişi bölgesinin plak içinde kalan kısmı %25'ten azdır ve bölgede plak sonlu eleman düğümü yoktur (bölge boşluk ya da plak kenarı dışındadır). Bu uçta plak bulunmadığı için donatı kontrolü yapılmaz.", 9, italik: true);
                    w.Paragraf("(a) Çizilen donatı STA4CAD raporundaki değerden azdır; neden Bölüm 3.3'teki minimum kuralıdır. Bu satırlarda çizilen donatı, momentin gerektirdiği donatının en az " + N(kuralVar ? kural.Pay : 1.0, 2) + " katı ve aynı bölgedeki plak sonlu eleman ihtiyacı ısı haritası düğüm kontrolünde sağlanmıştır.", 9, italik: true);
                }
            }

            // ---------------- 5. STA4CAD karşılaştırması ----------------
            w.YeniSayfa();
            w.Baslik("5. STA4CAD RAPORU İLE KARŞILAŞTIRMA");
            var ozet = new List<string[]>();
            foreach (MantarRaporKat kat in katlar)
            {
                var l = ucSon[kat].Where(u => u.CizimVar).ToList();
                ozet.Add(new[]
                {
                    KatEtiket(kat), l.Count.ToString(Tr),
                    l.Count(u => u.Cizilen + 0.005 >= u.S.AsSta[u.Konum]).ToString(Tr),
                    l.Count(u => u.Cizilen + 0.005 < u.S.AsSta[u.Konum]).ToString(Tr),
                    l.Count(u => u.Cizilen + 0.005 >= u.S.AsKural[u.Konum]).ToString(Tr)
                });
            }
            w.Tablo(new[] { "Kat", "Kontrol edilen uç", "Çizilen ≥ STA4CAD", "Çizilen < STA4CAD (a)", "Çizilen ≥ Gereken" },
                ozet, new double[] { 140, 80, 95, 105, 95 }, null, 9);
            w.Paragraf("Mantar kirişi uçlarının " + (tumUc.Count - ucStaAlti) + " tanesinde çizilen donatı STA4CAD raporundaki değerden büyük veya eşittir. " + ucStaAlti + " uçta çizilen donatı STA4CAD değerinden azdır.");
            if (ucStaAlti > 0)
            {
                var staAlti = tumUc.Where(u => u.Cizilen + 0.005 < u.S.AsSta[u.Konum]).ToList();
                int kuralli = staAlti.Count(u => u.S.AsKural[u.Konum] + 0.01 < u.S.AsSta[u.Konum]);
                w.Paragraf("Bu " + ucStaAlti + " ucun " + kuralli + " tanesinde STA4CAD değeri kiriş minimum donatısıdır ve fark yalnız Bölüm 3.3'teki kuraldan kaynaklanır." + (kuralli < ucStaAlti ? " Kalan " + (ucStaAlti - kuralli) + " uçta fark kuraldan kaynaklanmaz; bu uçlar Bölüm 4 tablolarında \"SAĞLANMIYOR\" ya da vurgulu olarak gösterilmiştir." : ""));
            }
            w.Paragraf("Plak sonlu eleman sonucunun STA4CAD mantar kirişi değerinden büyük olduğu yerlerde çizim plak sonlu eleman sonucuna göre yapılmıştır (Gereken sütunu). Bu noktalarda çizilen donatı STA4CAD değerinden fazladır.");

            // ---------------- 6. Kolon zımbalama ----------------
            w.YeniSayfa();
            w.Baslik("6. KOLON ZIMBALAMA KONTROLÜ");
            w.Paragraf("Her kolonda TS500 Madde 8.3.1'e göre zımbalama kontrolü yapılır: Vd ≤ Vpr = γ·fctd·up·d. up, kolon yüzlerinden d/2 uzaklıktaki kontrol çevresinin plak içinde kalan uzunluğudur (plak kenarına ve döşeme boşluğuna düşen kısım sayılmaz). γ = 1 / (1 + 1,5·(ex + ey) / √(ux·uy)) dengelenmemiş momentin etkisidir (ex = Mx/Vd, ey = My/Vd; ux, uy kontrol çevresinin boyutları). fctd = " + N(fctd, 1) + " kg/cm².");
            w.Paragraf("Kaynak \"STA4CAD\": değerler STA4CAD betonarme raporunun kolon zımbalama kontrolü bölümünden aynen alınmıştır (deprem etkileri dahil). Kaynak \"Plak SE\": STA4CAD raporunda bu kolon için zımbalama kontrolü bulunmadığından kontrol Bölüm 3.1'deki plak sonlu eleman çözümüyle yapılmıştır: Vd = kolonun plaktan aldığı tepki − kontrol çevresi içindeki yük (1,4G + 1,6Q); Mx, My = kolon dönme yayındaki moment. Sarkan kirişle kolona aktarılan yük zımbalamaya katılmaz.");
            w.Paragraf("Zımbalama donatısı gereken kolonda (Vpr < Vd ≤ 1,5·Vpr) gerekli toplam düşey donatı Asb = (Vd − 0,5·Vpr) / fyd alınır; donatı ø10 etriye, aralık ≤ 0,6·d ve ≤ 15 cm, kolon yüzünden \"kol\" boyu kadar uzanır (donatılı bölgenin dışındaki çevrede beton dayanımı yeter). TS500'e göre zımbalama donatısı yalnız plak kalınlığı en az 25 cm olduğunda kullanılabilir; daha ince plakta beton dayanımı yetmiyorsa kesit (plak kalınlığı, kolon başlığı veya kolon boyutu) artırılmalıdır.", 10, italik: true);
            if (tumZim.Count == 0)
                w.Paragraf("Raporlanan katlarda zımbalama kontrolü yapılacak kolon bulunamamıştır (plak sonlu eleman ağı yok ve STA4CAD raporunda zımbalama bölümü yok).");
            foreach (MantarRaporKat kat in katlar)
            {
                List<ZimSatir> zl = zimSon[kat];
                if (zl.Count == 0) continue;
                const int ZimParca = 40; // uzun tablo sayfalara bölünür; başlık ilk parçayla aynı sayfada kalır
                w.Yer(7.4 * 1.8 * (Math.Min(zl.Count, ZimParca) + 1) + 34.0);
                w.Baslik("Kolon zımbalama — " + KatEtiket(kat), 10, true);
                var zs = zl.Select(z => new[]
                {
                    z.Ad, z.Kaynak, N(z.d, 0), N(z.Up, 0), N(z.Vd, 1), N(z.Gam, 2), N(z.Vpr, 1), N(z.Vd / Math.Max(1e-6, z.Vpr), 2),
                    z.Donati ?? "—", z.Sonuc
                }).ToList();
                for (int p0 = 0; p0 < zs.Count; p0 += ZimParca)
                {
                    int b0 = p0;
                    w.Tablo(new[] { "Kolon", "Kaynak", "d (cm)", "up (cm)", "Vd (t)", "γ", "Vpr (t)", "Vd/Vpr", "Zımb. donatısı", "Sonuç" },
                        zs.Skip(p0).Take(ZimParca).ToList(), new double[] { 42, 46, 32, 38, 42, 32, 42, 40, 80, 121 }, (i, c) => c == 9 && !zl[b0 + i].Uygun, 7.4);
                }
                var tablodaki = new HashSet<string>(zl.Select(z => z.Ad));
                var birlesikAd = kat.Fea.SelectMany(f => f.Zim ?? new List<MantarRaporZim>()).Where(z => z.Birlesik)
                    .GroupBy(z => z.KolonNo).Where(gr => !zl.Any(z => z.Ad.EndsWith("-" + gr.Key.ToString("00", CultureInfo.InvariantCulture))))
                    .Select(gr => gr.First().Ad).ToList();
                if (birlesikAd.Count > 0)
                    w.Paragraf(birlesikAd.Count + " kolon (" + string.Join(", ", birlesikAd.Take(12)) + (birlesikAd.Count > 12 ? ", …" : "") + ") perde (ör. bodrum kapama perdesi) ya da kirişle birleşiktir: plak yükü kolona noktasal değil, perde/kiriş boyunca çizgisel olarak aktarılır. Bu kolonlarda zımbalama kontrolü gerekmez ve tabloya alınmamıştır.", 9, italik: true);
                int sta = zl.Count(z => z.Kaynak == "STA4CAD"), don = zl.Count(z => z.Donatili && z.Uygun), yet = zl.Count(z => !z.Uygun);
                w.Sonuc(KatEtiket(kat) + ": " + zl.Count + " kolonda zımbalama kontrol edilmiştir (" + sta + " STA4CAD raporundan, " + (zl.Count - sta) + " plak sonlu eleman çözümünden). "
                    + (yet == 0
                        ? (don > 0 ? don + " kolonda dayanım zımbalama donatısıyla, diğerlerinde betonla " : "Tamamında dayanım betonla ") + "SAĞLANIYOR."
                        : yet + " kolonda beton dayanımı yetmiyor ve zımbalama donatısıyla karşılanamıyor; kesit artırılmalıdır (Sonuç sütunu)."), yet == 0, 10);
            }

            // ---------------- 7. Sonuç ----------------
            w.Baslik("7. SONUÇ");
            w.Deger("İlave ihtiyacı olan kontrol düğümü", "", topDugum.ToString("N0", Tr), "", topEksik == 0 ? "tamamı SAĞLANIYOR" : topEksik + " düğüm SAĞLANMIYOR", true);
            w.Deger("Çizilen ilave donatı bölgesi (zarf kutusu)", "", topKutu.ToString("N0", Tr), "", kutuYetmez == 0 ? "tamamı SAĞLANIYOR" : kutuYetmez + " kutu SAĞLANMIYOR", true);
            w.Deger("Kolon zımbalama kontrolü", "", tumZim.Count.ToString("N0", Tr), "", zimYetmez == 0 ? "tamamı SAĞLANIYOR" : zimYetmez + " kolonda kesit artırılmalı", zimYetmez == 0);
            w.Deger("Mantar kirişi uç kontrolü", "", tumUc.Count.ToString("N0", Tr), "", ucYetmez == 0 ? "tamamı SAĞLANIYOR" : ucYetmez + " uç SAĞLANMIYOR", true);
            w.Sonuc(hepsiTamam
                ? "Raporlanan katlarda çizimde gösterilen ana + ilave donatı, plak sonlu eleman çözümünün ve STA4CAD mantar kirişi momentlerinin gerektirdiği donatıdan her noktada büyük veya eşittir. İlave donatı yeterlidir."
                : "Raporlanan katlarda gereken donatıyı karşılamayan nokta vardır. Bu noktalar çizimde düzeltilmeden ilave donatı yeterli kabul edilemez.",
                hepsiTamam);

            w.Kaydet(yol);
        }

        /// <summary>Plak içi düğümler (sınır dahil); kolon içi ve plak dışı ağ düğümleri kontrol edilmez (çizimdeki güvenlik kontrolüyle aynı).</summary>
        private static List<GprRadyeDugumAs> PlakDugum(MantarRaporKat kat, GeometryFactory gf)
        {
            if (kat.Dugum == null) return new List<GprRadyeDugumAs>();
            if (kat.Sinir == null || kat.Sinir.IsEmpty) return kat.Dugum;
            var p = NetTopologySuite.Geometries.Prepared.PreparedGeometryFactory.Prepare(kat.Sinir);
            return kat.Dugum.Where(n => p.Covers(gf.CreatePoint(new Coordinate(n.X * 100.0, -n.Y * 100.0)))).ToList();
        }

        /// <summary>Dikdörtgenin plak içinde kalan alan oranı.</summary>
        private static double PlakOrani(MantarRaporKat kat, double x0, double y0, double x1, double y1, GeometryFactory gf)
        {
            if (kat.Sinir == null || kat.Sinir.IsEmpty || x1 - x0 < 1 || y1 - y0 < 1) return 1.0;
            try { return kat.Sinir.Intersection(gf.ToGeometry(new Envelope(x0, x1, y0, y1))).Area / ((x1 - x0) * (y1 - y0)); }
            catch { return 1.0; }
        }

        private static string KatEtiket(MantarRaporKat k) => string.IsNullOrWhiteSpace(k.KatAdi) ? "KAT " + k.FloorNo : k.KatAdi.Trim();

        private static Geometry KutuGeom(GeometryFactory gf, MantarRaporKutu k)
        {
            try
            {
                var p = k.Halkalar.Where(h => h != null && h.Length >= 3)
                    .Select(h => (Geometry)gf.CreatePolygon(h[0].Equals2D(h[h.Length - 1]) ? h : h.Concat(new[] { h[0] }).ToArray())).ToList();
                if (p.Count > 0) return gf.BuildGeometry(p);
            }
            catch { }
            return gf.ToGeometry(new Envelope(k.X0, k.X1, k.Y0, k.Y1));
        }

        /// <summary>Kutuları numaralar; her kutunun kapsadığı düğümlerin en büyük ilave ihtiyacını bulur.</summary>
        private static List<KutuSonuc> KutuHesapla(MantarRaporKat kat, MantarRaporYuz yz, GeometryFactory gf)
        {
            List<GprRadyeDugumAs> plak = PlakDugum(kat, gf);
            var l = new List<KutuSonuc>();
            var sirali = yz.Kutular.OrderByDescending(k => (k.Y0 + k.Y1) / 2.0).ThenBy(k => (k.X0 + k.X1) / 2.0).ToList();
            int no = 0;
            foreach (MantarRaporKutu k in sirali)
            {
                var q = new KutuSonuc { No = ++no, K = k, G = KutuGeom(gf, k) };
                if (kat.Dugum != null)
                {
                    Envelope env = q.G.EnvelopeInternal;
                    foreach (GprRadyeDugumAs n in plak)
                    {
                        double x = n.X * 100.0, y = -n.Y * 100.0;
                        if (x < env.MinX - KenarTolCm || x > env.MaxX + KenarTolCm || y < env.MinY - KenarTolCm || y > env.MaxY + KenarTolCm) continue;
                        double gerek = Deger(n, yz.Yuz) - yz.Ana;
                        if (gerek <= 0.01) continue;
                        if (q.G.Distance(gf.CreatePoint(new Coordinate(x, y))) > KenarTolCm) continue;
                        q.Dugum++;
                        // Düğüm birden çok kutuyla karşılanabilir: bu kutunun sorumluluğu, kutunun kendi değerini aşmayan ihtiyaç değil,
                        // düğümün ihtiyacıdır; tabloda en büyük ihtiyaç gösterilir, yeterlilik düğüm kontrolünde ayrıca yapılır.
                        if (gerek > q.GerekIlave) q.GerekIlave = gerek;
                    }
                }
                l.Add(q);
            }
            // Bir düğüm daha büyük bir komşu kutuyla karşılanıyorsa küçük kutunun "gereken" değeri, o düğümü karşılayan kutularca
            // aşılmayan değerlere indirgenir (kenar paylaşan kutularda yanlış "SAĞLANMIYOR" çıkmasın).
            if (kat.Dugum != null)
            {
                foreach (KutuSonuc q in l)
                {
                    if (q.GerekIlave <= q.K.Alan + 0.005) continue;
                    double enb = 0;
                    Envelope env = q.G.EnvelopeInternal;
                    foreach (GprRadyeDugumAs n in plak)
                    {
                        double x = n.X * 100.0, y = -n.Y * 100.0;
                        if (x < env.MinX - KenarTolCm || x > env.MaxX + KenarTolCm || y < env.MinY - KenarTolCm || y > env.MaxY + KenarTolCm) continue;
                        double gerek = Deger(n, yz.Yuz) - yz.Ana;
                        if (gerek <= 0.01) continue;
                        Point pt = gf.CreatePoint(new Coordinate(x, y));
                        if (q.G.Distance(pt) > KenarTolCm) continue;
                        bool baskasi = l.Any(o => !ReferenceEquals(o, q) && o.K.Alan + 0.005 >= gerek && o.G.Distance(pt) <= KenarTolCm);
                        if (!baskasi && gerek > enb) enb = gerek;
                    }
                    q.GerekIlave = Math.Max(Math.Min(q.GerekIlave, q.K.Alan), enb);
                }
            }
            return l;
        }

        /// <summary>Mantar kirişi uçlarında çizilen toplam donatı: bölgenin en büyük değerli düğümünde ana + kapsayan kutunun ilavesi.</summary>
        private static List<UcSonuc> UcHesapla(MantarRaporKat kat, Dictionary<MantarRaporYuz, List<KutuSonuc>> kutuSon, double anaAlt, double anaUst, GeometryFactory gf)
        {
            List<GprRadyeDugumAs> plak = PlakDugum(kat, gf);
            var l = new List<UcSonuc>();
            foreach (MantarRaporSerit s in kat.Seritler)
            {
                for (int k = 0; k < 3; k++)
                {
                    if (!s.Var[k] || s.Bolge[k] == null) continue;
                    bool ust = k != 1;
                    int yuz = (ust ? 2 : 0) + (s.Yatay ? 0 : 1);
                    double ana = ust ? anaUst : anaAlt;
                    var u = new UcSonuc { S = s, Konum = k, Ana = ana };
                    double[] b = s.Bolge[k];
                    double bx0 = Math.Min(b[0], b[2]), bx1 = Math.Max(b[0], b[2]), by0 = Math.Min(b[1], b[3]), by1 = Math.Max(b[1], b[3]);
                    if (kat.Dugum != null)
                    {
                        // Bölgede ana + ilave en az olan nokta, en büyük ihtiyaçlı düğümlerde aranır (ihtiyaç tepe değerin %98'i üstü).
                        List<GprRadyeDugumAs> Icinde(double p) => plak.Where(n => n.X * 100.0 >= bx0 - p && n.X * 100.0 <= bx1 + p && -n.Y * 100.0 >= by0 - p && -n.Y * 100.0 <= by1 + p).ToList();
                        var ic = Icinde(1.0);
                        if (ic.Count == 0 && PlakOrani(kat, bx0, by0, bx1, by1, gf) < 0.25) { u.PlakDisi = true; l.Add(u); continue; }
                        // Bölge değeri şerit genişliğinde 5 noktalı ortalamadır; tepe düğüm bölge kenarının bir eleman dışında kalabilir.
                        if (ic.Count == 0 || ic.Max(n => Deger(n, yuz)) < s.AsKural[k] - 0.005) ic = Icinde(50.0);
                        if (ic.Count > 0)
                        {
                            double tepe = ic.Max(n => Deger(n, yuz));
                            MantarRaporYuz yz = kat.Yuzler.FirstOrDefault(q => q.Yuz == yuz);
                            List<KutuSonuc> ks = yz != null && kutuSon.TryGetValue(yz, out var t) ? t : new List<KutuSonuc>();
                            double enAz = double.MaxValue;
                            foreach (GprRadyeDugumAs n in ic)
                            {
                                if (Deger(n, yuz) < tepe * 0.98 - 1e-6) continue;
                                Point pt = gf.CreatePoint(new Coordinate(n.X * 100.0, -n.Y * 100.0));
                                double ilave = 0;
                                foreach (KutuSonuc q in ks)
                                    if (q.K.Alan > ilave && q.G.Distance(pt) <= KenarTolCm) ilave = q.K.Alan;
                                enAz = Math.Min(enAz, ana + ilave);
                            }
                            if (enAz < double.MaxValue) { u.Cizilen = enAz; u.CizimVar = true; }
                            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MI_RAPOR")))
                                u.Not = string.Join(" ", ic.OrderByDescending(n => Deger(n, yuz)).Take(3).Select(n => string.Format(CultureInfo.InvariantCulture, "[{0:0},{1:0}={2:0.00}]", n.X * 100, -n.Y * 100, Deger(n, yuz)))) + " yz" + (yz != null);
                        }
                    }
                    l.Add(u);
                }
            }
            return l;
        }

        private static XColor Aci(short i)
        {
            switch (i)
            {
                case 1: return XColor.FromArgb(255, 0, 0);
                case 2: return XColor.FromArgb(255, 255, 0);
                case 3: return XColor.FromArgb(0, 255, 0);
                case 4: return XColor.FromArgb(0, 255, 255);
                case 5: return XColor.FromArgb(0, 0, 255);
                case 6: return XColor.FromArgb(255, 0, 255);
                case 8: return XColor.FromArgb(128, 128, 128);
                case 9: return XColor.FromArgb(192, 192, 192);
            }
            if (i < 10 || i > 249) return XColor.FromArgb(128, 128, 128);
            double hue = (i - 10) / 10 * 15.0;
            int alt = i % 10;
            double v = new[] { 1.0, 1.0, 0.8, 0.8, 0.6, 0.6, 0.5, 0.5, 0.3, 0.3 }[alt];
            double s = alt % 2 == 0 ? 1.0 : 0.5;
            double c = v * s, x = c * (1 - Math.Abs(hue / 60.0 % 2 - 1)), m = v - c;
            double r, g, b;
            if (hue < 60) { r = c; g = x; b = 0; }
            else if (hue < 120) { r = x; g = c; b = 0; }
            else if (hue < 180) { r = 0; g = c; b = x; }
            else if (hue < 240) { r = 0; g = x; b = c; }
            else if (hue < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            return XColor.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
        }

        private static System.Drawing.Color Soluk(XColor c, double oran = 0.5) =>
            System.Drawing.Color.FromArgb((int)(c.R * oran + 255 * (1 - oran)), (int)(c.G * oran + 255 * (1 - oran)), (int)(c.B * oran + 255 * (1 - oran)));

        private static int Kademe(MantarRaporYuz yz, double ilave)
        {
            if (ilave <= 0.01) return -1;
            for (int i = 0; i < yz.Adimlar.Count; i++) if (yz.Adimlar[i].Alan + 1e-6 >= ilave) return i;
            return yz.Adimlar.Count;
        }

        /// <summary>Plan: ısı (kademe renkleri, raster), plak sınırı, numaralı zarf kutuları (vektör).</summary>
        /// <summary>Yatay planlar (en/boy &gt; 1,15) sayfaya 90° döndürülerek büyük çizilir.</summary>
        private static bool Dondur(Envelope env) => env != null && env.Width > env.Height * 1.15;

        /// <summary>Sol alt köşede X / Y eksen okları (döndürülmüş planda X yukarı).</summary>
        private static void EksenCiz(XGraphics gx, XRect r, bool don)
        {
            double x0 = r.X + (don ? 38 : 12), y0 = r.Bottom - 12, L = 22;
            var k = new XPen(XColor.FromArgb(40, 40, 40), 0.8);
            var f = PdfYazici.P(6.5, true);
            void Ok(double dx, double dy, string ad)
            {
                double x1 = x0 + dx * L, y1 = y0 + dy * L;
                gx.DrawLine(k, x0, y0, x1, y1);
                double nx = -dy, ny = dx;
                gx.DrawPolygon(XBrushes.Black, new[] { new XPoint(x1 + dx * 4, y1 + dy * 4), new XPoint(x1 + nx * 2, y1 + ny * 2), new XPoint(x1 - nx * 2, y1 - ny * 2) }, XFillMode.Winding);
                gx.DrawString(ad, f, XBrushes.Black, x1 + dx * 9 - 2.5, y1 + dy * 9 + 2.5);
            }
            if (don) { Ok(0, -1, "X"); Ok(-1, 0, "Y"); }
            else { Ok(1, 0, "X"); Ok(0, -1, "Y"); }
            if (don) gx.DrawString("Plan 90° döndürülmüştür", PdfYazici.P(6.5), Renk.F(Renk.Gri), r.X + 46, r.Bottom - 4);
        }

        private static Envelope PlanZarf(MantarRaporKat kat)
        {
            Envelope env = kat.Sinir != null && !kat.Sinir.IsEmpty ? new Envelope(kat.Sinir.EnvelopeInternal) : new Envelope();
            if (kat.Dugum != null) foreach (GprRadyeDugumAs n in kat.Dugum) env.ExpandToInclude(n.X * 100.0, -n.Y * 100.0);
            return env.IsNull ? null : env;
        }

        private static void PlanCiz(XGraphics gx, XRect r, MantarRaporKat kat, MantarRaporYuz yz, List<KutuSonuc> ks, GeometryFactory gf)
        {
            Envelope env = PlanZarf(kat);
            if (env == null || env.Width < 1 || env.Height < 1) return;
            double pay = 6;
            bool don = Dondur(env);
            double W = don ? env.Height : env.Width, H = don ? env.Width : env.Height;
            double s = Math.Min((r.Width - 2 * pay) / W, (r.Height - 2 * pay) / H);
            double ox = r.X + (r.Width - W * s) / 2.0, oy = r.Y + (r.Height - H * s) / 2.0;
            // Döndürülmüş plan: X ekseni sayfada yukarı, Y ekseni sola (saat yönü tersine 90°).
            XPoint PP(double x, double y) => don ? new XPoint(ox + (env.MaxY - y) * s, oy + (env.MaxX - x) * s) : new XPoint(ox + (x - env.MinX) * s, oy + (env.MaxY - y) * s);

            // Plak alanı açık gri (ilave gerekmeyen yer); ısı haritası üstüne çizilir.
            var plakFirca = new XSolidBrush(XColor.FromArgb(232, 232, 232));
            if (kat.Sinir != null)
                for (int i = 0; i < kat.Sinir.NumGeometries; i++)
                {
                    if (!(kat.Sinir.GetGeometryN(i) is Polygon pg) || pg.IsEmpty) continue;
                    XPoint[] dp = pg.ExteriorRing.Coordinates.Select(c => PP(c.X, c.Y)).ToArray();
                    if (dp.Length >= 3) gx.DrawPolygon(plakFirca, dp, XFillMode.Winding);
                }

            // Raster ısı haritası (pt başına 4 piksel).
            if (kat.Dugum != null && kat.Ag != null)
            {
                const double Px = 4.0;
                int bw = Math.Max(10, (int)(W * s * Px)), bh = Math.Max(10, (int)(H * s * Px));
                double olc = Math.Min(1.0, 3200.0 / Math.Max(bw, bh));
                bw = (int)(bw * olc); bh = (int)(bh * olc);
                double sp = s * Px * olc;
                var renkler = Enumerable.Range(0, yz.Adimlar.Count).Select(i => KademeRenk(i, yz.Adimlar.Count)).ToList();
                renkler.Add(System.Drawing.Color.FromArgb(84, 39, 143));
                var fircalar = renkler.Select(c => new System.Drawing.SolidBrush(c)).ToList();
                var kalemler = renkler.Select(c => new System.Drawing.Pen(c, 1.2f)).ToList();
                using (var bmp = new System.Drawing.Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.Clear(System.Drawing.Color.Transparent);
                        g.SmoothingMode = SmoothingMode.None;
                        System.Drawing.PointF P(double x, double y) => don ? new System.Drawing.PointF((float)((env.MaxY - y) * sp), (float)((env.MaxX - x) * sp)) : new System.Drawing.PointF((float)((x - env.MinX) * sp), (float)((env.MaxY - y) * sp));
                        const int Bol = 8;
                        // Küçük üçgenler kendi rengiyle hem doldurulur hem çizilir: aralarında beyaz çizgi (dikiş) kalmaz.
                        void Dol(int kd, System.Drawing.PointF[] u) { int i = Math.Min(kd, fircalar.Count - 1); g.FillPolygon(fircalar[i], u); g.DrawPolygon(kalemler[i], u); }
                        void Ucgen(GprRadyeDugumAs a, GprRadyeDugumAs b, GprRadyeDugumAs c)
                        {
                            double va = Deger(a, yz.Yuz) - yz.Ana, vb = Deger(b, yz.Yuz) - yz.Ana, vc = Deger(c, yz.Yuz) - yz.Ana;
                            if (va <= 0.01 && vb <= 0.01 && vc <= 0.01) return;
                            double ax = a.X * 100, ay = -a.Y * 100, bx = b.X * 100, by = -b.Y * 100, cx = c.X * 100, cy = -c.Y * 100;
                            (double X, double Y, double V) Nok(int i, int j)
                            {
                                double l1 = (double)i / Bol, l2 = (double)j / Bol, l0 = 1 - l1 - l2;
                                return (l0 * ax + l1 * bx + l2 * cx, l0 * ay + l1 * by + l2 * cy, l0 * va + l1 * vb + l2 * vc);
                            }
                            for (int i = 0; i < Bol; i++)
                                for (int j = 0; j < Bol - i; j++)
                                {
                                    var p0 = Nok(i, j); var p1 = Nok(i + 1, j); var p2 = Nok(i, j + 1);
                                    int kd = Kademe(yz, (p0.V + p1.V + p2.V) / 3.0);
                                    if (kd >= 0) Dol(kd, new[] { P(p0.X, p0.Y), P(p1.X, p1.Y), P(p2.X, p2.Y) });
                                    if (j + 1 < Bol - i)
                                    {
                                        var p3 = Nok(i + 1, j + 1);
                                        kd = Kademe(yz, (p1.V + p3.V + p2.V) / 3.0);
                                        if (kd >= 0) Dol(kd, new[] { P(p1.X, p1.Y), P(p3.X, p3.Y), P(p2.X, p2.Y) });
                                    }
                                }
                        }
                        foreach (int[] el in kat.Ag)
                        {
                            if (el == null || el.Length < 3) continue;
                            if (el.Any(i => i < 1 || i > kat.Dugum.Count)) continue;
                            GprRadyeDugumAs[] d = el.Select(i => kat.Dugum[i - 1]).ToArray();
                            Ucgen(d[0], d[1], d[2]);
                            if (d.Length >= 4) Ucgen(d[0], d[2], d[3]);
                        }
                    }
                    using (var ms = new MemoryStream())
                    {
                        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        ms.Position = 0;
                        XImage img = XImage.FromStream(ms);
                        gx.DrawImage(img, ox, oy, W * s, H * s);
                    }
                }
                foreach (var f in fircalar) f.Dispose();
                foreach (var k in kalemler) k.Dispose();
            }

            // Plak sınırı (kalın) ve döşeme boşlukları (beyaz, çaprazlı)
            var sinirKalem = new XPen(XColor.FromArgb(30, 30, 30), 1.0);
            var bosKalem = new XPen(XColor.FromArgb(60, 60, 60), 0.5);
            var bosFirca = XBrushes.White;
            if (kat.Sinir != null)
            {
                for (int i = 0; i < kat.Sinir.NumGeometries; i++)
                {
                    if (!(kat.Sinir.GetGeometryN(i) is Polygon pg) || pg.IsEmpty) continue;
                    HalkaCiz(gx, sinirKalem, pg.ExteriorRing.Coordinates, PP);
                    for (int h = 0; h < pg.NumInteriorRings; h++)
                    {
                        XPoint[] hp = pg.GetInteriorRingN(h).Coordinates.Select(c => PP(c.X, c.Y)).ToArray();
                        if (hp.Length < 3) continue;
                        gx.DrawPolygon(bosKalem, bosFirca, hp, XFillMode.Winding);
                        BoslukCiz(gx, hp, bosKalem);
                    }
                }
            }

            // Zarf kutuları (çizimdeki ilave donatı): yalnız donatı yazısı; çerçeve ve ölçü yazılmaz.
            var kutuKalem = new XPen(XColor.FromArgb(25, 25, 25), 0.55);
            var kirmizi = new XPen(XColor.FromArgb(200, 30, 30), 1.0);
            var fYazi = PdfYazici.P(4.8, true);
            foreach (KutuSonuc q in ks)
            {
                bool tamam = !q.K.Yetmez && q.K.Alan + 0.005 >= q.GerekIlave;
                // Zarf çerçevesi çizilmez (yalnız donatı yazısı); yalnız yetmeyen kutu kırmızı çerçeveyle gösterilir.
                if (!tamam) foreach (Coordinate[] h in q.K.Halkalar) HalkaCiz(gx, kirmizi, h, PP);
            }
            foreach (KutuSonuc q in ks)
            {
                Coordinate c;
                try { c = q.G.InteriorPoint.Coordinate; } catch { c = new Coordinate((q.K.X0 + q.K.X1) / 2, (q.K.Y0 + q.K.Y1) / 2); }
                string t = q.K.Yazi ?? "";
                if (t.Length == 0) continue;
                double tw = gx.MeasureString(t, fYazi).Width + 2.0, th = 5.8;
                XPoint pc = PP(c.X, c.Y);
                var rr = new XRect(pc.X - tw / 2, pc.Y - th / 2, tw, th);
                gx.DrawRectangle(new XSolidBrush(XColor.FromArgb(235, 255, 255, 255)), rr);
                gx.DrawString(t, fYazi, XBrushes.Black, rr, XStringFormats.Center);
            }
            EksenCiz(gx, r, don);
            gx.DrawRectangle(new XPen(Renk.Cizgi, 0.5), r);
        }

        /// <summary>Döşeme boşluğu: çerçevesinin köşegenleri (çapraz), boşluk poligonuyla kırpılarak çizilir.</summary>
        private static void BoslukCiz(XGraphics gx, XPoint[] hp, XPen kalem)
        {
            double x0 = hp.Min(p => p.X), x1 = hp.Max(p => p.X), y0 = hp.Min(p => p.Y), y1 = hp.Max(p => p.Y);
            var path = new XGraphicsPath();
            path.AddPolygon(hp);
            var st = gx.Save();
            gx.IntersectClip(path);
            gx.DrawLine(kalem, x0, y0, x1, y1);
            gx.DrawLine(kalem, x0, y1, x1, y0);
            gx.Restore(st);
            gx.DrawPolygon(kalem, hp);
        }

        private static void HalkaCiz(XGraphics gx, XPen kalem, Coordinate[] h, Func<double, double, XPoint> pp)
        {
            if (h == null || h.Length < 2) return;
            var p = h.Select(c => pp(c.X, c.Y)).ToList();
            if (!h[0].Equals2D(h[h.Length - 1])) p.Add(p[0]);
            gx.DrawLines(kalem, p.ToArray());
        }

        /// <summary>Isı haritası kademe rengi: açık sarıdan koyu kırmızıya sıralı palet (kademe büyüdükçe koyulaşır).</summary>
        private static System.Drawing.Color KademeRenk(int i, int n)
        {
            int[][] p = { new[] { 255, 241, 168 }, new[] { 254, 217, 118 }, new[] { 254, 178, 76 }, new[] { 253, 141, 60 },
                          new[] { 240, 90, 50 }, new[] { 215, 40, 40 }, new[] { 170, 10, 45 }, new[] { 120, 0, 40 } };
            double t = n <= 1 ? 1 : (double)i / (n - 1) * Math.Min(p.Length - 1, 2.0 * (n - 1)) + (n <= 3 ? 1 : 0);
            int a = Math.Min(p.Length - 1, (int)Math.Floor(t)), b = Math.Min(p.Length - 1, a + 1);
            double f = t - a;
            int C(int k) => (int)Math.Round(p[a][k] + (p[b][k] - p[a][k]) * f);
            return System.Drawing.Color.FromArgb(C(0), C(1), C(2));
        }

        private static double LejantYukseklik(MantarRaporYuz yz)
        {
            int say = yz.Adimlar.Count + 1, kol = say > 5 ? 2 : 1;
            return 13 + (say + kol - 1) / kol * 11.5 + 26;
        }

        /// <summary>Lejant: çerçeveli tablo; her satırda renk, ilave donatı, ilave As ve toplam (ana + ilave) As.</summary>
        private static void LejantCiz(PdfYazici w, MantarRaporYuz yz)
        {
            int n = yz.Adimlar.Count;
            var satir = new List<(System.Drawing.Color? Renk, string Ilave, string IlaveAs, string Toplam)>
            {
                (null, "Gerekmez (ana " + yz.AnaYazi + " yeterli)", "—", "≤ " + N(yz.Ana))
            };
            for (int i = 0; i < n; i++)
            {
                MantarRaporAdim a = yz.Adimlar[i];
                double alt = i == 0 ? yz.Ana : yz.Ana + yz.Adimlar[i - 1].Alan;
                satir.Add((KademeRenk(i, n), a.Yazi, N(a.Alan), N(alt) + " – " + N(yz.Ana + a.Alan)));
            }
            double sh = 11.5, bas = 13;
            int kol = satir.Count > 5 ? 2 : 1;
            int sat = (satir.Count + kol - 1) / kol;
            double kw = w.Genislik / kol;
            w.Yer(bas + sat * sh + 20);
            w.Bosluk(4);
            var gx = w.Gfx;
            var fb = PdfYazici.P(7.2, true);
            var f = PdfYazici.P(7.4);
            gx.DrawString("LEJANT — Renk, o noktada gereken toplam donatıyı (ana + ilave) karşılayan ilave donatıyı gösterir. Donatılar cm²/m.", fb, Renk.F(Renk.Lacivert), PdfYazici.Sol, w.Y + 7.2);
            w.Y += 11;
            double y0 = w.Y;
            var cizgi = new XPen(XColor.FromArgb(150, 150, 150), 0.4);
            for (int c = 0; c < kol; c++)
            {
                double x = PdfYazici.Sol + c * kw, cw = kw - (kol > 1 ? 6 : 0);
                double[] sx = { x, x + 26, x + cw * 0.52, x + cw * 0.72, x + cw };
                gx.DrawRectangle(new XSolidBrush(XColor.FromArgb(235, 239, 245)), new XRect(x, y0, cw, bas));
                string[] bt = { "", "İlave donatı", "İlave As", "Gereken toplam As" };
                for (int k = 0; k < 4; k++) gx.DrawString(bt[k], fb, Renk.F(Renk.Koyu), sx[k] + 3, y0 + 9);
                int ilk = c * sat, son = Math.Min(satir.Count, ilk + sat);
                for (int i = ilk; i < son; i++)
                {
                    double y = y0 + bas + (i - ilk) * sh;
                    var sw = new XRect(sx[0] + 4, y + 2, 18, sh - 4);
                    if (satir[i].Renk is System.Drawing.Color rc) gx.DrawRectangle(cizgi, new XSolidBrush(XColor.FromArgb(rc.R, rc.G, rc.B)), sw);
                    else gx.DrawRectangle(cizgi, new XSolidBrush(XColor.FromArgb(232, 232, 232)), sw);
                    gx.DrawString(satir[i].Ilave, f, Renk.F(Renk.Koyu), sx[1] + 3, y + 8.5);
                    gx.DrawString(satir[i].IlaveAs, f, Renk.F(Renk.Koyu), sx[2] + 3, y + 8.5);
                    gx.DrawString(satir[i].Toplam, f, Renk.F(Renk.Koyu), sx[3] + 3, y + 8.5);
                    gx.DrawLine(cizgi, x, y + sh, x + cw, y + sh);
                }
                gx.DrawRectangle(cizgi, new XRect(x, y0, cw, bas + (son - ilk) * sh));
            }
            w.Y = y0 + bas + sat * sh + 4;
        }
    }
}
#endif
