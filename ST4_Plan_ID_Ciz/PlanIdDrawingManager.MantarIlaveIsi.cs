using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite.Geometries;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>Isı haritası kopyası: çizim işlemi kapandıktan sonra radye ilave zarf motoruna verilir.</summary>
        internal sealed class MantarIsiIs
        {
            /// <summary>0 ALT X, 1 ALT Y, 2 UST X, 3 UST Y.</summary>
            public int Yuz;
            public double OffsetX, OffsetY;
            /// <summary>Plak sınırı (model koordinatı, ofsetsiz).</summary>
            public Geometry Sinir;
            public List<GprRadyeDugumAs> Dugum;
            public List<int[]> Ag;
            public double KalinlikCm;
            public string KatAdi;
            public MantarRaporKat Rapor;
            /// <summary>Lejant için temiz yer (sol aks balonu X'i, aks balonlarının altı Y).</summary>
            public double LejantX = double.NaN, LejantY = double.NaN;
        }

        private List<MantarIsiIs> _mantarIsiIsler;

        internal static readonly string[] MantarIsiYuzAd = { "ALT X", "ALT Y", "UST X", "UST Y" };

        /// <summary>
        /// Isı haritası düğüm verisi (radye GPR düğüm tablosu biçiminde; m, y ters): plak sonlu eleman As'ı ile o noktayı
        /// kapsayan kutuların (GPR mantar şeridi, GPR döşeme tablosu, konstrüktif) ana + ihtiyaç değerinin büyüğü.
        /// </summary>
        /// <summary>Kutu boyunca 10 cm adımla, çubuğa dik doğrultuda 5 noktalı FE ortalamasının en büyüğü (ağ dışı noktalar sayılmaz).</summary>
        private static double MantarKutuGenislikOrt(MantarFeaAlan fa, MantarIlaveKutu k)
        {
            double boy = k.Yatay ? k.X1 - k.X0 : k.Y1 - k.Y0;
            int adim = Math.Max(1, (int)Math.Ceiling(boy / 10.0));
            double en = 0;
            for (int t = 0; t <= adim; t++)
            {
                double u = (k.Yatay ? k.X0 : k.Y0) + boy * t / adim;
                double top = 0; int say = 0;
                for (int j = 0; j < 5; j++)
                {
                    double v = k.Yatay ? k.Y0 + (j + 0.5) / 5.0 * (k.Y1 - k.Y0) : k.X0 + (j + 0.5) / 5.0 * (k.X1 - k.X0);
                    if (!fa.Ornekle(k.Yatay ? u : v, k.Yatay ? v : u, out double xa, out double ya, out double xu, out double yu)) continue;
                    double d = k.Ust ? (k.Yatay ? xu : yu) : (k.Yatay ? xa : ya);
                    if (d > 900) continue;
                    top += d; say++;
                }
                if (say >= 3) en = Math.Max(en, top / say);
            }
            return en;
        }

        private static void MantarIsiVerisi(MantarIlaveSonuc sonuc, MantarFeaAlan fa, double baseAlt, double baseUst, MantarIlaveAyar ayar)
        {
            // Minimum donatı (STA4CAD mantar şeridi gibi): üst 0,8·fctd/fyd·b·d, alt 0,002·b·d; d = h − (paspayı + 2,5).
            // Yalnız FE o yüzde çekme gösteriyorsa (As ≥ 0,5 cm²/m) uygulanır; basınç bölgesine donatı yayılmaz.
            bool minAs = ayar != null && ayar.MinAs;
            double fctd = 0.35 * Math.Sqrt(Math.Max(100.0, fa.Fck) / 10.0) / 1.5, fyd = Math.Max(1000.0, fa.Fyk) / 10.0 / 1.15;
            double roUst = 0.8 * fctd / fyd, roAlt = 0.002;
            double dEk = (ayar != null ? ayar.PaspayiCm : 3.0) + 2.5;
            const double MinEsik = 0.5;
            int minSay = 0;
            int n = fa.X.Length;
            // GPR kutusu (şerit / döşeme tablosu) tek tepe değer verir; kutunun tamamına yaymak yerine tepe korunur, dağılım
            // plak sonlu elemandan alınır: düğüm = FE × (kutu toplamı / FE ölçüsü), en çok kutu toplamı. FE ölçüsü GPR şeridinde
            // şerit genişliği boyunca ortalamanın en büyüğü (GPR değeri de şerit ortalamasıdır), döşeme tablosunda kutudaki en büyük FE. FE o kutuda çekme göstermiyorsa
            // (en büyük < 0,5 cm²/m) ya da kutu konstrüktifse değer eskisi gibi kutuya yayılır.
            bool dagit = ayar != null && ayar.GprFeDagilim;
            var kutuFeMax = new Dictionary<MantarIlaveKutu, double>();
            int dagitilan = 0;
            // Plak dışı (kolon içi) düğümler tepe ölçüsüne girmez: güvenlik kontrolü de onları saymaz.
            NetTopologySuite.Geometries.Prepared.IPreparedGeometry plakIci = null;
            try { if (sonuc.Sinir != null && !sonuc.Sinir.IsEmpty) plakIci = NetTopologySuite.Geometries.Prepared.PreparedGeometryFactory.Prepare(sonuc.Sinir); } catch { plakIci = null; }
            var noktaGf = NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory();
            // Birleşmiş kutular özgün parçalarına ayrılır: her parça kendi GPR tepesini kendi bölgesindeki FE dağılımıyla taşır
            // (birleşik kutunun en büyük ihtiyacı bütün kutuya yayılmaz, komşu ucun tepesi de kaybolmaz).
            List<MantarIlaveKutu> Ac(IEnumerable<MantarIlaveKutu> l) => l.SelectMany(k => dagit && k.Parca != null ? k.Parca : new List<MantarIlaveKutu> { k }).ToList();
            var altK = Ac(sonuc.Alt); var ustK = Ac(sonuc.Ust);
            if (dagit)
                foreach (MantarIlaveKutu k in altK.Concat(ustK))
                {
                    if (string.Equals(k.Kaynak, "konstruktif", StringComparison.OrdinalIgnoreCase)) continue;
                    double[] dizi = k.Ust ? (k.Yatay ? fa.AsxUst : fa.AsyUst) : (k.Yatay ? fa.AsxAlt : fa.AsyAlt);
                    double en = 0;
                    for (int j = 0; j < n; j++)
                    {
                        if (!fa.Aktif[j] || fa.X[j] < k.X0 - 20 || fa.X[j] > k.X1 + 20 || fa.Y[j] < k.Y0 - 20 || fa.Y[j] > k.Y1 + 20) continue;
                        if (dizi[j] < 900 && dizi[j] > en) {
                            if (plakIci != null && !plakIci.Covers(noktaGf.CreatePoint(new Coordinate(fa.X[j], fa.Y[j])))) continue;
                            en = dizi[j];
                        }
                    }
                    if (k.Serit && en >= 0.5)
                    {
                        double ort = MantarKutuGenislikOrt(fa, k);
                        // Şerit ortalaması düğüm tepesini aşamaz; aşarsa (tepe düğümü kutu ya da plak dışında) GPR değeri hiçbir düğüme ulaşmaz.
                        if (ort >= 0.5) en = Math.Min(en, ort);
                    }
                    if (en >= 0.5) { kutuFeMax[k] = en; dagitilan++; }
                }
            double KutuDeger(MantarIlaveKutu k, double taban, double fe)
            {
                double toplam = taban + k.Ihtiyac;
                if (!kutuFeMax.TryGetValue(k, out double en) || en >= toplam) return toplam > fe && !kutuFeMax.ContainsKey(k) ? toplam : fe;
                return Math.Min(toplam, fe * toplam / en);
            }
            var no = new int[n];
            var dugum = new List<GprRadyeDugumAs>();
            for (int i = 0; i < n; i++)
            {
                if (!fa.Aktif[i]) continue;
                double x = fa.X[i], y = fa.Y[i];
                double xa = fa.AsxAlt[i], ya = fa.AsyAlt[i], xu = fa.AsxUst[i], yu = fa.AsyUst[i];
                if (minAs)
                {
                    double d = Math.Max(5.0, fa.Kal[i] - dEk);
                    double mU = roUst * 100.0 * d, mA = roAlt * 100.0 * d;
                    bool deg = false;
                    if (xu >= MinEsik && xu < mU) { xu = mU; deg = true; }
                    if (yu >= MinEsik && yu < mU) { yu = mU; deg = true; }
                    if (xa >= MinEsik && xa < mA) { xa = mA; deg = true; }
                    if (ya >= MinEsik && ya < mA) { ya = mA; deg = true; }
                    if (deg) minSay++;
                }
                foreach (MantarIlaveKutu k in altK)
                {
                    if (x < k.X0 - 20 || x > k.X1 + 20 || y < k.Y0 - 20 || y > k.Y1 + 20) continue;
                    double v = KutuDeger(k, baseAlt, k.Yatay ? fa.AsxAlt[i] : fa.AsyAlt[i]);
                    if (k.Yatay) xa = Math.Max(xa, v); else ya = Math.Max(ya, v);
                }
                foreach (MantarIlaveKutu k in ustK)
                {
                    if (x < k.X0 - 20 || x > k.X1 + 20 || y < k.Y0 - 20 || y > k.Y1 + 20) continue;
                    double v = KutuDeger(k, baseUst, k.Yatay ? fa.AsxUst[i] : fa.AsyUst[i]);
                    if (k.Yatay) xu = Math.Max(xu, v); else yu = Math.Max(yu, v);
                }
                no[i] = dugum.Count + 1;
                dugum.Add(new GprRadyeDugumAs { No = no[i], X = x / 100.0, Y = -y / 100.0, AsXAlt = xa, AsXUst = xu, AsYAlt = ya, AsYUst = yu });
            }
            var ag = new List<int[]>();
            foreach (int[] el in fa.El)
            {
                if (el == null) continue;
                var d = new List<int>();
                bool eksik = false;
                foreach (int k in el)
                {
                    if (k < 0 || k >= n || no[k] == 0) { eksik = true; break; }
                    if (!d.Contains(no[k])) d.Add(no[k]);
                }
                if (eksik || d.Count < 3) continue;
                ag.Add(d.Take(4).ToArray());
            }
            if (dugum.Count < 3 || ag.Count == 0) return;
            sonuc.IsiDugum = dugum;
            sonuc.IsiAg = ag;
            sonuc.IsiKalinlik = fa.Kal.Where((v, i) => fa.Aktif[i]).DefaultIfEmpty(20.0).Max();
            sonuc.Gunluk.Add("Isi haritasi: " + dugum.Count + " dugum, " + ag.Count + " eleman" + (dagit ? ", " + dagitilan + " kutuda GPR tepe + FE dagilimi" : "") + (minAs ? ", min As " + minSay + " dugumde uygulandi (ro ust " + roUst.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + ")" : ""));
        }

        /// <summary>
        /// Ana donatı seçeneklerini yaklaşık toplam metraja (ana + ilave, kg/m², iki yön) göre sıralar; yalnız bilgi satırı üretir.
        /// İlave = düğüm ihtiyacı − ana (eleman ortalaması × alan), zarf yuvarlaması ve kenetlenme için ×1,25.
        /// </summary>
        private static void MantarAnaOneri(MantarIlaveSonuc sonuc, MantarIlaveAyar ayar)
        {
            if (sonuc?.IsiDugum == null || sonuc.IsiAg == null || ayar == null) return;
            var ci = CultureInfo.InvariantCulture;
            const double KgCm2 = 0.785, IlaveKat = 1.25;
            var dg = sonuc.IsiDugum;
            double dEf = Math.Max(5.0, sonuc.IsiKalinlik - (ayar.PaspayiCm + 2.5));
            double altMin = 0.002 * 100.0 * dEf;
            var alanlar = new double[sonuc.IsiAg.Count];
            double toplamAlan = 0;
            for (int e = 0; e < sonuc.IsiAg.Count; e++)
            {
                int[] el = sonuc.IsiAg[e];
                double a = 0;
                for (int i = 0; i < el.Length; i++)
                {
                    var p = dg[el[i] - 1]; var q = dg[el[(i + 1) % el.Length] - 1];
                    a += p.X * q.Y - q.X * p.Y;
                }
                alanlar[e] = Math.Abs(a) / 2.0;
                toplamAlan += alanlar[e];
            }
            if (toplamAlan < 1.0) return;

            double Ilave(bool ust, double ana)
            {
                double t = 0;
                for (int e = 0; e < sonuc.IsiAg.Count; e++)
                {
                    int[] el = sonuc.IsiAg[e];
                    double ort = 0;
                    foreach (int k in el)
                    {
                        var d = dg[k - 1];
                        ort += Math.Max(0.0, (ust ? d.AsXUst : d.AsXAlt) - ana) + Math.Max(0.0, (ust ? d.AsYUst : d.AsYAlt) - ana);
                    }
                    t += ort / el.Length * alanlar[e];
                }
                return t / toplamAlan * KgCm2 * IlaveKat;
            }

            foreach (bool ust in new[] { false, true })
            {
                int mCap = ust ? ayar.UstCapMm : ayar.AltCapMm;
                double mAr = ust ? ayar.UstAralikCm : ayar.AltAralikCm;
                double mAna = GprRadyeAyir.AlanCm2Pm(mCap, (int)Math.Round(mAr));
                double mIl = Ilave(ust, mAna);
                var aday = new List<(double top, double ana, double il, string ad)>();
                foreach (int cap in new[] { 10, 12, 14, 16 })
                    foreach (int ar in new[] { 10, 12, 15, 17, 20 })
                    {
                        double a = GprRadyeAyir.AlanCm2Pm(cap, ar);
                        if (!ust && a < altMin - 0.02) continue; // alt ana donatı minimumu tek başına sağlamalı
                        double il = Ilave(ust, a);
                        aday.Add((2.0 * a * KgCm2 + il, 2.0 * a * KgCm2, il, "ø" + cap + "/" + ar));
                    }
                if (aday.Count == 0) continue;
                aday.Sort((x, y) => x.top.CompareTo(y.top));
                if (_mantarOneriTop == null) _mantarOneriTop = new Dictionary<(bool, int, int), double>();
                if (_mantarOneriSay == null) _mantarOneriSay = new Dictionary<(bool, int, int), int>();
                foreach (var a in aday)
                {
                    string[] p = a.ad.Substring(1).Split((char)47);
                    var key = (ust, int.Parse(p[0], ci), int.Parse(p[1], ci));
                    _mantarOneriTop.TryGetValue(key, out double onceki);
                    _mantarOneriTop[key] = onceki + a.top * toplamAlan;
                    _mantarOneriSay.TryGetValue(key, out int sayi); _mantarOneriSay[key] = sayi + 1;
                }
                var mKey = (ust, mCap, (int)Math.Round(mAr));
                if (!aday.Any(a => a.ad == "ø" + mCap + "/" + (int)Math.Round(mAr)))
                {
                    _mantarOneriTop.TryGetValue(mKey, out double onceki);
                    _mantarOneriTop[mKey] = onceki + (2.0 * mAna * KgCm2 + mIl) * toplamAlan;
                    _mantarOneriSay.TryGetValue(mKey, out int sayi); _mantarOneriSay[mKey] = sayi + 1;
                }
                if (!ust) { _mantarOneriAlan += toplamAlan; _mantarOneriKat++; }
                double mTop = 2.0 * mAna * KgCm2 + mIl;
                string satir = string.Format(ci, "Ana donati onerisi {0}: simdiki ø{1}/{2:0} = {3:0.0} kg/m2 (ana {4:0.0} + ilave {5:0.0})",
                    ust ? "UST" : "ALT", mCap, mAr, mTop, 2.0 * mAna * KgCm2, mIl);
                foreach (var a in aday.Take(3))
                    satir += string.Format(ci, "; {0} = {1:0.0} ({2:0.0} + {3:0.0})", a.ad, a.top, a.ana, a.il);
                sonuc.Gunluk.Add(satir);
                sonuc.AnaOneri.Add(satir);
            }
        }

        /// <summary>Katlar boyunca ana donatı adaylarının alan ağırlıklı toplam metrajı (form önerisi için).</summary>
        private static Dictionary<(bool Ust, int Cap, int Ar), double> _mantarOneriTop;
        private static double _mantarOneriAlan;
        /// <summary>Adayın geçerli olduğu kat sayısı; yalnız her katta geçerli aday önerilir (kalınlığa göre alt minimum değişir).</summary>
        private static Dictionary<(bool Ust, int Cap, int Ar), int> _mantarOneriSay;
        private static int _mantarOneriKat;

        /// <summary>Çizim sonunda en hafif alt/üst ana donatıyı form ayarlarına yazar; form bir sonraki açılışta gösterir.</summary>
        /// <summary>Öneri anahtarı: ST4 tam yolunun (küçük harf) FNV-1a özeti. Her proje kendi önerisini saklar.</summary>
        internal static string MantarOneriAnahtar(string st4Path)
        {
            string p = st4Path ?? string.Empty;
            try { if (p.Length > 0) p = System.IO.Path.GetFullPath(p); } catch { }
            uint h = 2166136261;
            foreach (char c in p.Replace((char)47, (char)92).ToLowerInvariant()) { h ^= c; h *= 16777619; }
            return h.ToString("x8", CultureInfo.InvariantCulture);
        }

        private static void MantarOneriKaydet(string st4Path, MantarIlaveAyar ayar)
        {
            var top = _mantarOneriTop; double alan = _mantarOneriAlan; var say = _mantarOneriSay; int kat = _mantarOneriKat;
            _mantarOneriTop = null; _mantarOneriAlan = 0; _mantarOneriSay = null; _mantarOneriKat = 0;
            if (ayar == null || string.IsNullOrEmpty(st4Path)) return;
            try
            {
                var ci = CultureInfo.InvariantCulture;
                string h = "_" + MantarOneriAnahtar(st4Path);
                PlanFormSettings k = PlanFormSettings.Load("mantarilave");
                // Bu projenin önceki önerisi silinir; hesaplanamayan yüz eski değerle görünmez.
                foreach (string y in new[] { "Alt", "Ust" })
                    foreach (string ek in new[] { "", "Kg", "Simdi", "SimdiKg" })
                        k.Set("Oneri" + y + ek + h, string.Empty);
                string neden = string.Empty;
                if (!ayar.IsiHaritasi) neden = "Isı haritası kapalıyken öneri hesaplanmaz.";
                else if (top == null || top.Count == 0 || alan < 1.0 || say == null) neden = "Plak sonlu eleman ağı (<ST4 adı>-K<n>.FEA) bulunamadı; öneri hesaplanamadı.";
                int yazilan = 0;
                if (neden.Length == 0)
                    foreach (bool ust in new[] { false, true })
                    {
                        var tam = top.Where(p => p.Key.Ust == ust && say.TryGetValue(p.Key, out int n) && n >= kat).OrderBy(p => p.Value).ToList();
                        if (tam.Count == 0) continue;
                        var en = tam[0];
                        int mCap = ust ? ayar.UstCapMm : ayar.AltCapMm;
                        int mAr = ust ? ayar.UstAralikCm : ayar.AltAralikCm;
                        string y = (ust ? "Ust" : "Alt");
                        k.Set("Oneri" + y + h, en.Key.Cap + "/" + en.Key.Ar).Set("Oneri" + y + "Kg" + h, (en.Value / alan).ToString("0.0", ci));
                        k.Set("Oneri" + y + "Simdi" + h, mCap + "/" + mAr);
                        k.Set("Oneri" + y + "SimdiKg" + h, say.TryGetValue((ust, mCap, mAr), out int ms) && ms >= kat && top.TryGetValue((ust, mCap, mAr), out double s) ? (s / alan).ToString("0.0", ci) : string.Empty);
                        yazilan++;
                    }
                if (neden.Length == 0 && yazilan == 0) neden = "Katların hepsinde geçerli ortak aday çıkmadı.";
                k.Set("OneriNeden" + h, neden);
                k.Save();
            }
            catch { }
        }

        /// <summary>Yüzde ana donatıyı aşan düğüm var mı (kopya açılsın mı).</summary>
        private static bool MantarIsiYuzVar(MantarIlaveSonuc sonuc, int yuz, MantarIlaveAyar ayar)
        {
            if (sonuc?.IsiDugum == null) return false;
            double ana = yuz < 2 ? GprRadyeAyir.AlanCm2Pm(ayar.AltCapMm, ayar.AltAralikCm) : GprRadyeAyir.AlanCm2Pm(ayar.UstCapMm, ayar.UstAralikCm);
            foreach (GprRadyeDugumAs d in sonuc.IsiDugum)
            {
                double v = yuz == 0 ? d.AsXAlt : yuz == 1 ? d.AsYAlt : yuz == 2 ? d.AsXUst : d.AsYUst;
                if (v > ana + 1e-6) return true;
            }
            return false;
        }

        /// <summary>Isı kopyasına başlık ve plak sınırını çizer; ısı + lejant + zarf işi çizim işlemi kapanınca yapılır.</summary>
        private void MantarIsiKopyaHazirla(Transaction tr, BlockTableRecord btr, Database db, MantarIlaveSonuc sonuc, int yuz, MantarIlaveAyar ayar,
            double offsetX, double offsetY, (double Xmin, double Xmax, double Ymin, double Ymax) ext, bool benzerKatVar, string katAdi)
        {
            double mul = TemelFoundationAnnotMul;
            bool ust = yuz >= 2;
            string baslik = string.Format(CultureInfo.InvariantCulture, "{0} ILAVE DONATI (ANA DONATI ø{1}/{2})",
                MantarIsiYuzAd[yuz], ust ? ayar.UstCapMm : ayar.AltCapMm, ust ? ayar.UstAralikCm : ayar.AltAralikCm);
            var pos = new Point3d(offsetX + (ext.Xmin + ext.Xmax) / 2.0, offsetY + ext.Ymax + 85.0 + (benzerKatVar ? 10.0 : 0.0), 0);
            AppendEntity(tr, btr, MakeCenteredText(tr, db, LayerBaslik, 20 * mul, baslik, pos));
            MantarIlaveKatmanHazirla(tr, db);
            if (sonuc.Sinir != null && !sonuc.Sinir.IsEmpty)
            {
                for (int i = 0; i < sonuc.Sinir.NumGeometries; i++)
                {
                    if (!(sonuc.Sinir.GetGeometryN(i) is Polygon pg) || pg.IsEmpty) continue;
                    MantarIlaveHalkaCiz(tr, btr, pg.ExteriorRing.Coordinates, offsetX, offsetY);
                    for (int h = 0; h < pg.NumInteriorRings; h++)
                        MantarIlaveHalkaCiz(tr, btr, pg.GetInteriorRingN(h).Coordinates, offsetX, offsetY);
                }
            }
            GetSectionCutBalloonExtents(offsetX, offsetY, ext, out double xSolBalon, out _, out double yAltBalon, out _, out _, out _, out _, out _);
            if (_mantarIsiIsler == null) _mantarIsiIsler = new List<MantarIsiIs>();
            _mantarIsiIsler.Add(new MantarIsiIs
            {
                Yuz = yuz, OffsetX = offsetX, OffsetY = offsetY, Sinir = sonuc.Sinir, Dugum = sonuc.IsiDugum, Ag = sonuc.IsiAg,
                KalinlikCm = sonuc.IsiKalinlik, KatAdi = katAdi, Rapor = sonuc.Rapor,
                LejantX = xSolBalon, LejantY = yAltBalon - Temel50BaslikAltAksBalonBoslukCm * mul
            });
        }

        private void MantarIsiBekleyenleriCiz(Database db, Autodesk.AutoCAD.EditorInput.Editor ed, MantarIlaveAyar ayar)
        {
            List<MantarIsiIs> isler = _mantarIsiIsler;
            _mantarIsiIsler = null;
            if (isler == null || isler.Count == 0 || ayar == null) return;
            try { TemelIlaveDenemeCommands.MantarIsiCiz(db, ed, isler, ayar); }
            catch (System.Exception ex) { ed?.WriteMessage("\nMANTARDOSEME: isi haritasi cizilemedi: {0}", ex.Message); }
        }
    }
}
