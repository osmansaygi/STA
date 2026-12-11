using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using G = ST4Yardimci.GenelMetrajDemir;
using Sayfa = ST4Yardimci.GenelMetrajExcel.Sayfa;

namespace ST4Yardimci
{
    /// <summary>
    /// GENELMETRAJ ortak katmanı (AutoCAD'den bağımsız): durum, ST4 okuma, form/CAD/Excel tabloları.
    /// Beton/kalıp BETONKALIP, iş iskelesi KALIPISKELEMETRAJ çekirdeğiyle alınır (yeni hesap yok).
    /// </summary>
    internal static partial class GenelMetrajRunner
    {
        internal const string OlcekAnahtar = "genelmetraj";
        private const string IniDosya = "genelmetraj.ini";
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        /// <summary>AutoCAD oturumu boyunca form durumu (pafta seçimi tekrar istenmesin).</summary>
        internal sealed class Durum
        {
            public string DwgYolu;
            public List<G.Antet> Antetler = new List<G.Antet>();
            public List<string> Uyarilar = new List<string>();
            public int ToplamAtlandi;
            public string St4Yolu;
            public BetonKalipProjesi Beton;
            public KalipIskeleMetraj Iskele;
            public string St4Hata;
            /// <summary>ST4 /Story/ kısa kat kodu (2B) → kat anahtarı (B2); detay paftalarının eleman adlarından kat bulmak için.</summary>
            public Dictionary<string, string> KatKodu;
            /// <summary>Son pafta seçiminin ham yazı/çerçeveleri (ST4 değişince kat kodlarıyla yeniden çözülür).</summary>
            public List<G.Yazi> HamYazilar;
            public List<G.Cerceve> HamCerceveler;
            public bool Kirilim = true;
            public bool CizOzet = true, CizDemir = true, CizAntet, CizBeton, CizIskele;
        }


        internal enum Islem { Kapat, PaftaSec, Ciz }

        private static bool AyniKlasorAgaci(string st4, string dwg)
        {
            try
            {
                if (string.IsNullOrEmpty(dwg)) return false;
                var a = Directory.GetParent(Path.GetDirectoryName(st4))?.FullName;
                var b = Directory.GetParent(Path.GetDirectoryName(dwg))?.FullName;
                return a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        internal static void St4Yukle(Durum d, string yol)
        {
            d.St4Yolu = yol;
            d.Beton = null;
            d.Iskele = null;
            var hatalar = new List<string>();
            try { d.Beton = BetonKalipProjesi.Oku(yol); }
            catch (Exception ex) { hatalar.Add("Beton/kalıp okunamadı: " + ex.Message); }
            try
            {
                d.Iskele = KalipIskeleMetrajRunner.Oku(yol);
                KalipIskeleMetrajForm.AyarlariOku(d.Iskele);
            }
            catch (Exception ex) { hatalar.Add("İş iskelesi okunamadı: " + ex.Message); }
            d.St4Hata = hatalar.Count == 0 ? null : string.Join(" ", hatalar);
            d.KatKodu = KatKoduOku(yol);
            if (d.HamYazilar != null && d.HamCerceveler != null && d.Antetler.Any(a => a.Kaynak.Length > 0 || a.Katlar.Any(k => k.StartsWith("?", StringComparison.Ordinal))))
            {
                var s = G.Coz(d.HamYazilar, d.HamCerceveler, d.KatKodu);
                d.Antetler = s.Antetler; d.Uyarilar = s.Uyarilar; d.ToplamAtlandi = s.ToplamTabloAtlandi;
            }
        }

        internal static Dictionary<string, string> KatKoduOku(string yol)
        {
            // ST4 Windows-1254; kod sayfası sağlayıcısı yoksa Latin-1 (Ý→İ, Þ→Ş, Ð→Ğ, ý→ı).
            System.Text.Encoding enc;
            try { enc = System.Text.Encoding.GetEncoding(1254); }
            catch { enc = null; }
            try
            {
                if (enc != null) return G.St4KatKodlari(File.ReadLines(yol, enc));
                return G.St4KatKodlari(File.ReadLines(yol, System.Text.Encoding.GetEncoding(28591))
                    .Select(s => s.Replace('Ý', 'İ').Replace('Þ', 'Ş').Replace('Ð', 'Ğ').Replace('ý', 'ı').Replace('þ', 'ş').Replace('ð', 'ğ')));
            }
            catch { return null; }
        }

        // ---------------- tablolar (form, CAD ve Excel ortak) ----------------

        private static double R2(double v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

        private sealed class KatOzet { public string Kat; public double Demir, Beton, Kalip, Iskele; public bool B, I; }

        private static Dictionary<string, BetonKalip> BetonKatlari(BetonKalipProjesi p)
        {
            var r = new Dictionary<string, BetonKalip>(StringComparer.Ordinal);
            if (p == null) return r;
            // BETONKALIP tablosunun grup satırlarıyla aynı (sıfır/negatif kalemler orada da yok): özet = Beton Kalıp sayfası.
            foreach (var s in BetonKalipRunner.Satirlar(p, false))
            {
                string ad = s.Ad.Trim();
                if (s.Toplam && ad == "GENEL TOPLAM") continue;
                string k = BetonGrupAnahtari(ad);
                if (!r.TryGetValue(k, out var t)) r[k] = t = new BetonKalip();
                t.Ekle(s.Deger);
            }
            return r;
        }

        private static string BetonGrupAnahtari(string grup) => grup == "TEMEL" ? "T" : grup == "SUBASMAN" ? "S" : G.KatAnahtari(grup);

        private static List<KalipIskeleMetraj.Bolge> IskeleBolgeleri(KalipIskeleMetraj p) =>
            p == null ? new List<KalipIskeleMetraj.Bolge>() : p.Bolgeler.Where(b => b.Secili && b.Hacim > 0 && b.Yukseklik.HasValue).ToList();

        /// <summary>
        /// Durumdan sayfalar. <paramref name="cizim"/>: yalnız CAD'e çizilecek seçili tablolar.
        /// Excel'de girdi hücreleri: pafta dökümünün çap/hasır kg'ları, beton/kalıp kalemleri, iskele kat × poz hacimleri;
        /// gerisi (satır/kat/genel toplamlar, demir kat kat, ince/kalın, özet) bunlara bağlı formüldür.
        /// </summary>
        internal static List<Sayfa> Tablolar(Durum d, bool cizim)
        {
            var list = new List<Sayfa>();
            var katDemir = G.KatKat(d.Antetler);
            var betonKat = BetonKatlari(d.Beton);
            var iskeleBolge = IskeleBolgeleri(d.Iskele);
            bool betonVar = d.Beton != null, iskeleVar = d.Iskele != null;
            var dahil = d.Antetler.Where(x => x.Dahil).ToList();

            // Özet formülleri için diğer sayfalardaki satırlar (kat anahtarı → satır)
            Sayfa demirS = null, betonS = null, iskeleS = null;
            var demirKatSatir = new Dictionary<string, int>(StringComparer.Ordinal);
            var betonKatSatir = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            var iskeleKatSatir = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            int iskeleTopSutun = 0;

            // 1) Özet (formülleri sonda)
            Sayfa ozetS = null;
            var ozetSira = new List<string>();
            int ozetGenel = -1, ozetTon = -1;
            if (!cizim || d.CizOzet)
            {
                var ozet = new Dictionary<string, KatOzet>(StringComparer.Ordinal);
                KatOzet O(string k) { if (!ozet.TryGetValue(k, out var o)) ozet[k] = o = new KatOzet { Kat = k }; return o; }
                foreach (var k in katDemir) O(k.Kat).Demir += k.Toplam;
                foreach (var b in betonKat) { var o = O(b.Key); o.Beton += b.Value.Beton; o.Kalip += b.Value.Kalip; o.B = true; }
                foreach (var b in iskeleBolge) { var o = O(G.KatAnahtari(b.KatAdi)); o.Iskele += b.Hacim; o.I = true; }
                var s = new Sayfa { Ad = "Özet", Baslik = "GENEL METRAJ ÖZETİ", Sutunlar = new[] { "KAT", "DEMİR (kg)", "BETON (m³)", "KALIP (m²)", "İŞ İSKELESİ (m³)" }, Genislik = new double[] { 26, 16, 16, 16, 18 } };
                if (betonVar && !string.IsNullOrEmpty(d.Beton.BetonSinifi)) s.Sutunlar[2] = "BETON-" + d.Beton.BetonSinifi + " (m³)";
                var t = new KatOzet();
                foreach (var o in ozet.Values.OrderBy(x => G.KatSirasi(x.Kat)).ThenBy(x => x.Kat, StringComparer.Ordinal))
                {
                    ozetSira.Add(o.Kat);
                    s.Ekle(false, G.KatAdi(o.Kat), R2(o.Demir), betonVar ? (object)R2(o.Beton) : null, betonVar ? (object)R2(o.Kalip) : null, iskeleVar ? (object)R2(o.Iskele) : null);
                    t.Demir += o.Demir; t.Beton += o.Beton; t.Kalip += o.Kalip; t.Iskele += o.Iskele;
                }
                ozetGenel = s.Satirlar.Count;
                s.Ekle(true, "GENEL TOPLAM", R2(t.Demir), betonVar ? (object)R2(t.Beton) : null, betonVar ? (object)R2(t.Kalip) : null, iskeleVar ? (object)R2(t.Iskele) : null);
                if (t.Demir > 0) { ozetTon = s.Satirlar.Count; s.Ekle(true, "DEMİR (ton)", R2(t.Demir / 1000.0), null, null, null); }
                list.Add(s);
                ozetS = s;
            }

            // 2) Demir kat kat (çap)
            var caplar = katDemir.SelectMany(k => k.Kg.Keys).Distinct().OrderBy(c => c).ToList();
            bool hasir = katDemir.Any(k => k.Hasir > 0);
            int capSay = caplar.Count + (hasir ? 1 : 0); // toplamdan önceki sayı sütunları
            string[] CapSutun(string ilk)
            {
                var c = new List<string> { ilk };
                c.AddRange(caplar.Select(x => "ø" + x));
                if (hasir) c.Add("HASIR");
                c.Add("TOPLAM");
                return c.ToArray();
            }
            object[] CapSatir(string ad, IDictionary<int, double> kg, double has)
            {
                var r = new List<object> { ad };
                foreach (int c in caplar) r.Add(kg.TryGetValue(c, out double v) ? R2(v) : 0.0);
                if (hasir) r.Add(R2(has));
                r.Add(R2(kg.Where(x => x.Key > 0).Sum(x => x.Value) + has));
                return r.ToArray();
            }
            // Pafta dökümü satırı (0 tabanlı) ve sayfası: Demir sayfası formülleri bu hücrelere bağlanır.
            const string PaftaAd = "Demir (pafta)";
            var paftaRef = new Sayfa { Ad = PaftaAd, Baslik = "PAFTA DEMİR DÖKÜMÜ (kg)", Sutunlar = new string[1] };
            List<string> KatlariOf(G.Antet a) => a.Katlar.Count > 0 ? a.Katlar : new List<string> { "?" + a.Ad };
            // kat (+ eleman) × sütun formülü: pafta hücresi / antetin kat sayısı
            string KatFormul(string kat, string eleman, int sutun)
            {
                var terim = new List<string>();
                for (int i = 0; i < dahil.Count; i++)
                {
                    var a = dahil[i];
                    var kl = KatlariOf(a);
                    if (!kl.Contains(kat) || (eleman != null && a.Eleman != eleman)) continue;
                    bool var_ = sutun <= caplar.Count ? a.Kg.ContainsKey(caplar[sutun - 1]) : a.Hasir > 0;
                    if (!var_) continue;
                    string r = paftaRef.DisRef(i, sutun + 2);
                    terim.Add(kl.Count > 1 ? r + "/" + kl.Count.ToString(Inv) : r);
                }
                return terim.Count == 0 ? null : string.Join("+", terim);
            }
            void SatirToplamF(Sayfa s, int satir, int ilk, int son) => s.F(satir, son + 1, "SUM(" + s.Ref(satir, ilk) + ":" + s.Ref(satir, son) + ")");
            if (!cizim || d.CizDemir)
            {
                var s = new Sayfa { Ad = "Demir", Baslik = "DEMİR METRAJI (kg)", Sutunlar = CapSutun(d.Kirilim ? "KAT / ELEMAN" : "KAT") };
                var genel = new SortedDictionary<int, double>();
                double genelHasir = 0;
                var katToplamSatir = new List<int>();
                void KatSatiriF(int satir, string kat, string eleman)
                {
                    for (int c = 1; c <= capSay; c++) s.F(satir, c, KatFormul(kat, eleman, c));
                    SatirToplamF(s, satir, 1, capSay);
                }
                foreach (var k in katDemir)
                {
                    if (d.Kirilim && k.Eleman.Count == 1)
                    {
                        katToplamSatir.Add(s.Satirlar.Count); demirKatSatir[k.Kat] = s.Satirlar.Count;
                        KatSatiriF(s.Satirlar.Count, k.Kat, null);
                        s.Ekle(true, CapSatir(G.KatAdi(k.Kat) + " (" + k.Eleman.Keys.First() + ")", k.Kg, k.Hasir));
                    }
                    else if (d.Kirilim)
                    {
                        int ilk = s.Satirlar.Count;
                        foreach (var e in k.Eleman.OrderBy(x => Array.IndexOf(G.Elemanlar, x.Key) < 0 ? 99 : Array.IndexOf(G.Elemanlar, x.Key)))
                        {
                            KatSatiriF(s.Satirlar.Count, k.Kat, e.Key);
                            s.Ekle(false, CapSatir(G.KatAdi(k.Kat) + " " + e.Key, e.Value, e.Value.TryGetValue(0, out double h) ? h : 0));
                        }
                        int ts = s.Satirlar.Count;
                        for (int c = 1; c <= capSay; c++) s.F(ts, c, "SUM(" + s.Ref(ilk, c) + ":" + s.Ref(ts - 1, c) + ")");
                        SatirToplamF(s, ts, 1, capSay);
                        katToplamSatir.Add(ts); demirKatSatir[k.Kat] = ts;
                        s.Ekle(true, CapSatir(G.KatAdi(k.Kat) + " TOPLAM", k.Kg, k.Hasir));
                    }
                    else
                    {
                        katToplamSatir.Add(s.Satirlar.Count); demirKatSatir[k.Kat] = s.Satirlar.Count;
                        KatSatiriF(s.Satirlar.Count, k.Kat, null);
                        s.Ekle(false, CapSatir(G.KatAdi(k.Kat), k.Kg, k.Hasir));
                    }
                    foreach (var p in k.Kg) genel[p.Key] = (genel.TryGetValue(p.Key, out double v) ? v : 0) + p.Value;
                    genelHasir += k.Hasir;
                }
                int gs = s.Satirlar.Count;
                for (int c = 1; c <= capSay + 1; c++) s.F(gs, c, s.Topla(c, katToplamSatir));
                s.Ekle(true, CapSatir("GENEL TOPLAM", genel, genelHasir));
                double ince = genel.Where(x => x.Key <= 12).Sum(x => x.Value), kalin = genel.Where(x => x.Key > 12).Sum(x => x.Value);
                int n = s.Sutunlar.Length;
                object[] Alt(string ad, double v) { var r = new object[n]; r[0] = ad; r[n - 1] = R2(v); return r; }
                string CapTop(Func<int, bool> kosul)
                {
                    var l = caplar.Select((c, i) => (c, i)).Where(x => kosul(x.c)).Select(x => s.Ref(gs, x.i + 1)).ToList();
                    return l.Count == 0 ? "0" : "SUM(" + string.Join(",", l) + ")";
                }
                s.F(s.Satirlar.Count, n - 1, CapTop(c => c <= 12));
                s.Ekle(false, Alt("İNCE DEMİR (ø8-ø12)", ince));
                s.F(s.Satirlar.Count, n - 1, CapTop(c => c > 12));
                s.Ekle(false, Alt("KALIN DEMİR (ø14-ø50)", kalin));
                if (hasir) { s.F(s.Satirlar.Count, n - 1, s.Ref(gs, capSay)); s.Ekle(false, Alt("HASIR ÇELİK", genelHasir)); }
                s.Genislik = Enumerable.Range(0, n).Select(i => i == 0 ? 30.0 : 12.0).ToArray();
                list.Add(s);
                demirS = s;
            }

            // 3) Antet dökümü (girdi: çap/hasır kg; satır toplamı formül)
            if (!cizim || d.CizAntet)
            {
                var s = new Sayfa { Ad = PaftaAd, Baslik = "PAFTA DEMİR DÖKÜMÜ (kg)" };
                var cs = CapSutun("PAFTA (ANTET ADI)").ToList();
                cs.Insert(1, "KAT");
                cs.Insert(2, "ELEMAN");
                s.Sutunlar = cs.ToArray();
                foreach (var a in dahil)
                {
                    var r = CapSatir((a.Ad + " " + a.Benzer).Trim(), a.Kg, a.Hasir).ToList();
                    r.Insert(1, a.KatYazisi);
                    r.Insert(2, a.Eleman);
                    SatirToplamF(s, s.Satirlar.Count, 3, 2 + capSay);
                    s.Ekle(false, r.ToArray());
                }
                int ts = s.Satirlar.Count;
                if (ts > 0 && !cizim) // toplam satırı yalnız Excel'de (CAD tablosu değişmez)
                {
                    for (int c = 3; c <= 3 + capSay; c++) s.F(ts, c, "SUM(" + s.Ref(0, c) + ":" + s.Ref(ts - 1, c) + ")");
                    var gt = CapSatir("TOPLAM", new SortedDictionary<int, double>(dahil.SelectMany(a => a.Kg).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.Sum(p => p.Value))), dahil.Sum(a => a.Hasir)).ToList();
                    gt.Insert(1, null); gt.Insert(2, null);
                    s.Ekle(true, gt.ToArray());
                }
                s.Genislik = Enumerable.Range(0, s.Sutunlar.Length).Select(i => i == 0 ? 46.0 : i == 1 ? 28.0 : i == 2 ? 14.0 : 12.0).ToArray();
                list.Add(s);
            }

            // 4) Beton / kalıp (BETONKALIP satırları aynen; grup ve genel toplam formül)
            if (betonVar && (!cizim || d.CizBeton))
            {
                var s = new Sayfa { Ad = "Beton Kalıp", Baslik = "BETON / KALIP METRAJI", Sutunlar = new[] { "KAT / ELEMAN", string.IsNullOrEmpty(d.Beton.BetonSinifi) ? "BETON (m³)" : "BETON-" + d.Beton.BetonSinifi + " (m³)", "KALIP (m²)" }, Genislik = new double[] { 34, 18, 18 } };
                var satirlar = BetonKalipRunner.Satirlar(d.Beton, d.Kirilim);
                int grupIlk = 0;
                var grupSatir = new List<int>();
                foreach (var r in satirlar)
                {
                    int i = s.Satirlar.Count;
                    string ad = r.Ad.Trim();
                    bool genelSatir = r.Toplam && ad == "GENEL TOPLAM";
                    string grup = null;
                    if (genelSatir)
                    {
                        for (int c = 1; c <= 2; c++) s.F(i, c, s.Topla(c, grupSatir));
                    }
                    else if (r.Toplam)
                    {
                        for (int c = 1; c <= 2; c++) s.F(i, c, "SUM(" + s.Ref(grupIlk, c) + ":" + s.Ref(i - 1, c) + ")");
                        grup = ad.EndsWith(" TOPLAM", StringComparison.Ordinal) ? ad.Substring(0, ad.Length - 7) : ad;
                        grupSatir.Add(i);
                        grupIlk = i + 1;
                    }
                    else if (!d.Kirilim) { grup = ad; grupSatir.Add(i); }
                    if (grup != null)
                    {
                        string k = BetonGrupAnahtari(grup);
                        if (!betonKatSatir.TryGetValue(k, out var l)) betonKatSatir[k] = l = new List<int>();
                        l.Add(i);
                    }
                    s.Ekle(r.Toplam, r.Ad.TrimEnd(), R2(r.Deger.Beton), R2(r.Deger.Kalip));
                }
                list.Add(s);
                betonS = s;
            }

            // 5) İş iskelesi (KALIPISKELEMETRAJ bölgeleri, kat × poz; toplamlar formül)
            if (iskeleVar && (!cizim || d.CizIskele))
            {
                var pozlar = KalipIskeleMetraj.Pozlar.Where(p => iskeleBolge.Any(b => KalipIskeleMetraj.Poz(b.Yukseklik.Value) == p.No)).ToList();
                var cs = new List<string> { "KAT" };
                cs.AddRange(pozlar.Select(p => p.No + " (" + p.Aralik + " m)"));
                cs.Add("TOPLAM (m³)");
                var s = new Sayfa { Ad = "İş İskelesi", Baslik = "İŞ İSKELESİ METRAJI (m³)", Sutunlar = cs.ToArray() };
                var genel = new double[pozlar.Count];
                foreach (var kat in iskeleBolge.GroupBy(b => new { b.Kat, b.KatAdi }).OrderBy(g => g.Key.Kat))
                {
                    string anahtar = G.KatAnahtari(kat.Key.KatAdi);
                    var r = new List<object> { anahtar.StartsWith("?", StringComparison.Ordinal) ? (kat.Key.KatAdi ?? "").ToUpper(Tr) : G.KatAdi(anahtar) };
                    for (int i = 0; i < pozlar.Count; i++)
                    {
                        double v = kat.Where(b => KalipIskeleMetraj.Poz(b.Yukseklik.Value) == pozlar[i].No).Sum(b => b.Hacim);
                        genel[i] += v;
                        r.Add(R2(v));
                    }
                    r.Add(R2(kat.Sum(b => b.Hacim)));
                    int si = s.Satirlar.Count;
                    if (pozlar.Count > 0) SatirToplamF(s, si, 1, pozlar.Count);
                    if (!iskeleKatSatir.TryGetValue(anahtar, out var l)) iskeleKatSatir[anahtar] = l = new List<int>();
                    l.Add(si);
                    s.Ekle(false, r.ToArray());
                }
                int gs = s.Satirlar.Count;
                if (gs > 0) for (int c = 1; c <= pozlar.Count + 1; c++) s.F(gs, c, "SUM(" + s.Ref(0, c) + ":" + s.Ref(gs - 1, c) + ")");
                var g2 = new List<object> { "GENEL TOPLAM" };
                g2.AddRange(genel.Select(v => (object)R2(v)));
                g2.Add(R2(genel.Sum()));
                s.Ekle(true, g2.ToArray());
                s.Genislik = Enumerable.Range(0, cs.Count).Select(i => i == 0 ? 26.0 : 18.0).ToArray();
                list.Add(s);
                iskeleS = s;
                iskeleTopSutun = pozlar.Count + 1;
            }

            // Özet formülleri: diğer sayfaların kat toplamlarına bağlı
            if (ozetS != null)
            {
                string Refler(Sayfa kaynak, IEnumerable<int> satirlar, int sutun) =>
                    kaynak == null ? null : string.Join("+", satirlar.Select(r => kaynak.DisRef(r, sutun)));
                for (int i = 0; i < ozetSira.Count; i++)
                {
                    string k = ozetSira[i];
                    if (demirS != null && demirKatSatir.TryGetValue(k, out int dr)) ozetS.F(i, 1, demirS.DisRef(dr, demirS.Sutunlar.Length - 1));
                    if (betonS != null && betonKatSatir.TryGetValue(k, out var bl)) { ozetS.F(i, 2, Refler(betonS, bl, 1)); ozetS.F(i, 3, Refler(betonS, bl, 2)); }
                    if (iskeleS != null && iskeleKatSatir.TryGetValue(k, out var il)) ozetS.F(i, 4, Refler(iskeleS, il, iskeleTopSutun));
                }
                if (ozetSira.Count > 0)
                    for (int c = 1; c <= 4; c++)
                        if (c == 1 || (c <= 3 ? betonVar : iskeleVar))
                            ozetS.F(ozetGenel, c, "SUM(" + ozetS.Ref(0, c) + ":" + ozetS.Ref(ozetSira.Count - 1, c) + ")");
                if (ozetTon >= 0) ozetS.F(ozetTon, 1, ozetS.Ref(ozetGenel, 1) + "/1000");
            }
            return list;
        }

        // ---------------- Excel ----------------

        internal static string ExcelYaz(Durum d, string yol)
        {
            var sayfalar = Tablolar(d, false);
            var bilgi = new Sayfa { Ad = "Bilgi", Baslik = "GENEL METRAJ — KAYNAK", Sutunlar = new[] { "KALEM", "AÇIKLAMA" }, Genislik = new double[] { 26, 110 } };
            bilgi.Ekle(false, "Çizim", string.IsNullOrEmpty(d.DwgYolu) ? "-" : d.DwgYolu);
            bilgi.Ekle(false, "Demir", d.Antetler.Count == 0 ? "Pafta seçilmedi"
                : d.Antetler.Count(a => a.Dahil) + " paftanın DONATIMETRAJ demir tablolarından (antet adına göre kat). Benzer katlı paftanın metrajı katlarına eşit bölünür.");
            bilgi.Ekle(false, "Beton / kalıp", d.Beton == null ? "ST4 seçilmedi" : d.St4Yolu + " — BETONKALIP hesabı");
            bilgi.Ekle(false, "İş iskelesi", d.Iskele == null ? "ST4 seçilmedi" : d.St4Yolu + " — KALIPISKELEMETRAJ hesabı (kayıtlı bölge kararlarıyla)");
            bilgi.Ekle(false, "Tarih", DateTime.Now.ToString("dd.MM.yyyy HH:mm", Tr));
            foreach (string u in d.Uyarilar) bilgi.Ekle(false, "Uyarı", u);
            sayfalar.Add(bilgi);
            GenelMetrajExcel.Yaz(yol, sayfalar);
            return yol;
        }

        private static string Metin(object v) => v == null ? "" : v is double d ? d.ToString("0.00", Inv) : v.ToString();

    }
}
