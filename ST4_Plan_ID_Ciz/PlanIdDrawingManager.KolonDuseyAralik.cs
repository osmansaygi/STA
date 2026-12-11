using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// Kolon / perde başlığı kesitinde düşey donatı halkaları arası net mesafe ≥ 4 cm.
    /// Sağlanmazsa aynı As ile ST4 yanındaki .BAR dosyasındaki bir büyük çaplara geçilir;
    /// hiçbiri kurtarmazsa kesitteki düşeyler kırmızı çizilir.
    /// </summary>
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>Form «Net aralık sınırı» kapalıyken 4 cm (eski sabit).</summary>
        private static double KolonDuseyMinNetAralikCm => KolonDuseySettings.EtkinNetAralikCm;
        private int _kolonKesitSonDuseyDiaMm = 14;
        private bool _kolonKesitDonatiKirmizi;

        /// <summary>
        /// En dar yüzde komşu halkalar arası net mesafe (cm). Halka çapı çizimdeki çember ile
        /// gerçek φ'nin büyüğü alınır.
        /// </summary>
        private static double KolonKesitMinNetAralikCm(double Lx, double Ly, int diaMm,
            int top, int bot, int left, int right)
        {
            double halka = Math.Max(diaMm / 10.0, 2.0 * KolonKesitDuseyDonatiRadiusCm);
            double net = double.MaxValue;
            void Face(double L, int extras)
            {
                if (L < 0.01) return;
                double v = L / (extras + 1) - halka;
                if (v < net) net = v;
            }
            Face(Lx, top);
            Face(Lx, bot);
            Face(Ly, left);
            Face(Ly, right);
            return net;
        }

        private static double KolonDuseyNetAralikCm(double Lx, double Ly, int n, int diaMm)
        {
            AllocateKolonKesitFaces(n, diaMm, Lx, Ly, out int top, out int bot, out int left, out int right);
            return KolonKesitMinNetAralikCm(Lx, Ly, diaMm, top, bot, left, right);
        }

        private static bool KolonDuseyNetAralikYeterli(double Lx, double Ly, int n, int diaMm)
        {
            AllocateKolonKesitFaces(n, diaMm, Lx, Ly, out int top, out int bot, out int left, out int right);
            return KolonKesitMinNetAralikCm(Lx, Ly, diaMm, top, bot, left, right) >= KolonDuseyMinNetAralikCm - 1e-6;
        }

        /// <summary>ST4 ile aynı isimli .BAR: ilk 4 satırdaki sıfır olmayan çaplar.</summary>
        private static List<int> ReadProjeBarCaplari(string st4SourcePath)
        {
            var caps = new SortedSet<int>();
            if (string.IsNullOrEmpty(st4SourcePath)) return caps.ToList();
            string path = Path.ChangeExtension(st4SourcePath, ".BAR");
            if (!File.Exists(path)) return caps.ToList();
            try
            {
                foreach (string line in File.ReadLines(path).Take(4))
                {
                    foreach (string tok in line.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (int.TryParse(tok, NumberStyles.Integer, CultureInfo.InvariantCulture, out int d)
                            && d >= 6 && d <= 40)
                            caps.Add(d);
                    }
                }
            }
            catch { }
            return caps.ToList();
        }

        /// <summary>
        /// GPR kolon hücresinde düşey donatı net aralığı yetmiyorsa As korunarak .BAR'daki bir büyük
        /// çapa (o da yetmezse daha büyüğüne) geçer. Yalnız dikdörtgen kolon ve perde başlığı.
        /// </summary>
        private void ApplyKolonDuseyNetAralikCapBuyutme(string st4SourcePath, Editor ed)
        {
            _poligonNetKapaliKolonlar.Clear();
            if (_kolonDuseyGpr == null || _model?.Floors == null || _model.Columns == null) return;
            var caps = ReadProjeBarCaplari(st4SourcePath);
            double pay = 2.0 * KolonKesitPaspayiCm + 2.0 * KolonKesitEtriyeRadiusCm;
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                var floor = _model.Floors[fi];
                var dims = GetColumnDimensionsForFloor(floor);
                foreach (var col in _model.Columns)
                {
                    if (!HasColumnOnFloor(floor, col)) continue;
                    if (!dims.TryGetValue(col.ColumnNo, out var d) ) continue;
                    if (d.columnType == 2 || d.columnType == 3)
                    {
                        // Form «Net aralık sınırı» açıkken poligon kolon da çap büyütmeye girer (kapalıyken eski davranış).
                        if (KolonDuseySettings.NetAralikAktif)
                            ApplyPoligonKolonNetAralikCapBuyutme(floor, fi, col, caps, ed);
                        continue;
                    }
                    if (d.W < 1.0 || d.H < 1.0) continue;
                    if (IsDepremPerdeBoyOrani(Math.Max(d.W, d.H), Math.Min(d.W, d.H))) continue;
                    if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo,
                            out _, out string donati, out _)
                        || !KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(donati, out var byDia)
                        || byDia.Count == 0)
                        continue;

                    int n = byDia.Values.Sum();
                    int dia = byDia.Keys.Max();
                    double asMm2 = byDia.Sum(kv => kv.Value * (double)kv.Key * kv.Key);
                    double Lx = d.W - pay, Ly = d.H - pay;
                    if (Lx < 2.0 || Ly < 2.0 || KolonDuseyNetAralikYeterli(Lx, Ly, n, dia)) continue;

                    string ad = floor.ShortName + " S" + col.ColumnNo.ToString(CultureInfo.InvariantCulture);
                    bool kurtardi = false;
                    foreach (int dNew in caps.Where(c => c > dia))
                    {
                        int nNew = (int)Math.Ceiling(asMm2 / (dNew * (double)dNew) - 1e-9);
                        if (nNew < 4) nNew = 4;
                        if (nNew % 2 != 0) nNew++;
                        if (!KolonDuseyNetAralikYeterli(Lx, Ly, nNew, dNew)) continue;
                        string yeni = nNew.ToString(CultureInfo.InvariantCulture) + "\u00F8"
                            + dNew.ToString(CultureInfo.InvariantCulture);
                        KolonDonatiTableDrawer.TrySetKolonBetonarmeDonati(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo, yeni);
                        ed?.WriteMessage("\nKOLONDUSEY: {0} {1} net aralik < {3} cm → {2} (As korundu).",
                            ad, KolonDonatiTableDrawer.NormalizeDiameterSymbol(donati).Trim(), yeni,
                            KolonDuseyMinNetAralikCm.ToString("0.#", CultureInfo.InvariantCulture));
                        kurtardi = true;
                        break;
                    }
                    // Form «Net aralık sınırı» açık ve hiçbir çap sınırı sağlamıyorsa: net aralığı en çok
                    // büyüten çapa geçilir (sınırın altında kaldığı için kesit düşeyleri yine kırmızı).
                    if (!kurtardi && KolonDuseySettings.NetAralikAktif)
                    {
                        double enIyiNet = KolonDuseyNetAralikCm(Lx, Ly, n, dia);
                        int enIyiN = 0, enIyiDia = 0;
                        foreach (int dNew in caps.Where(c => c > dia))
                        {
                            int nNew = (int)Math.Ceiling(asMm2 / (dNew * (double)dNew) - 1e-9);
                            if (nNew < 4) nNew = 4;
                            if (nNew % 2 != 0) nNew++;
                            double net = KolonDuseyNetAralikCm(Lx, Ly, nNew, dNew);
                            if (net > enIyiNet + 0.05) { enIyiNet = net; enIyiN = nNew; enIyiDia = dNew; }
                        }
                        if (enIyiDia > 0)
                        {
                            string yeni = enIyiN.ToString(CultureInfo.InvariantCulture) + "ø"
                                + enIyiDia.ToString(CultureInfo.InvariantCulture);
                            KolonDonatiTableDrawer.TrySetKolonBetonarmeDonati(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo, yeni);
                            ed?.WriteMessage("\nKOLONDUSEY uyari: {0} {1} → {2} (As korundu); net aralik {3} cm, sinir {4} cm saglanamadi — kesit duseyleri kirmizi.",
                                ad, KolonDonatiTableDrawer.NormalizeDiameterSymbol(donati).Trim(), yeni,
                                enIyiNet.ToString("0.#", CultureInfo.InvariantCulture),
                                KolonDuseyMinNetAralikCm.ToString("0.#", CultureInfo.InvariantCulture));
                            continue;
                        }
                    }
                    if (!kurtardi)
                        ed?.WriteMessage("\nKOLONDUSEY uyari: {0} {1} net aralik < {2} cm; .BAR'da kurtaran cap yok — kesit duseyleri kirmizi.",
                            ad, KolonDonatiTableDrawer.NormalizeDiameterSymbol(donati).Trim(),
                            KolonDuseyMinNetAralikCm.ToString("0.#", CultureInfo.InvariantCulture));
                }
            }
        }
        /// <summary>
        /// Poligon kolon / poligon perde (en az bir parçası kolon formunda): yerleşim çizilmeden kurulur (form
        /// net aralığıyla). Yerleşen toplam As GPR toplamından azsa As korunarak
        /// .BAR'daki büyük uç çapları sırayla denenir; As'ı karşılayan ilk çap GPR hücresine yazılır (gövde çapı
        /// değişmez). Hiçbiri karşılamazsa en çok As yerleşen çap alınır.
        /// </summary>
        private void ApplyPoligonKolonNetAralikCapBuyutme(ST4AksCizCSharp.FloorInfo floor, int fi,
            ST4AksCizCSharp.ColumnAxisInfo col, List<int> caps, Editor ed)
        {
            var gf = _ntsDrawFactory ?? NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory();
            NetTopologySuite.Geometries.Geometry poly;
            try { poly = GetColumnPolygonForTable(floor, col, 0, 0, gf); }
            catch { return; }
            if (poly == null || poly.IsEmpty) return;
            bool kolonFormuVar = false;
            foreach (var rc in CollectKolonPoligonParcaDortgenleri(poly))
            {
                double w = Math.Abs(rc.x1 - rc.x0), h = Math.Abs(rc.y1 - rc.y0);
                if (w >= 4.0 && h >= 4.0 && !IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h)))
                    kolonFormuVar = true;
            }
            if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo,
                    out _, out string donati, out _)
                || !KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(donati, out var byDia)
                || byDia.Count == 0)
                return;
            int ucDia = byDia.Keys.Max();
            int ucN = byDia[ucDia];
            bool tekCap = byDia.Count == 1;
            double ucAs = ucN * (double)ucDia * ucDia;
            // Yerleşim toplam As'ı (uç + gövde) GPR toplamına göre kurar; karşılaştırma da toplam üzerinden.
            double hedefAs = byDia.Sum(kv => kv.Value * (double)kv.Key * kv.Key);
            // As koruması: net aralıklı yerleşim hem GPR toplamını hem seçenekler kapalıyken yerleşen
            // As'ı (uç = en büyük çap grubu ve toplam) karşılamalı.
            (double uc, double top) YerlesenAsMod(int mod)
            {
                int eski = _poligonAsKoruMod;
                try
                {
                    _poligonAsKoruMod = mod;
                    var yer = CollectPoligonArmKesitAdetByDia(poly, poly, null, fi, col.ColumnNo);
                    if (yer == null || yer.Count == 0) return (double.NaN, double.NaN);
                    int dMax = yer.Keys.Max();
                    double top = yer.Sum(kv => kv.Value * (double)kv.Key * kv.Key);
                    return (yer[dMax] * (double)dMax * dMax, top);
                }
                catch { return (double.NaN, double.NaN); }
                finally { _poligonAsKoruMod = eski; }
            }
            var taban = YerlesenAsMod(2);
            double hedefUc = double.IsNaN(taban.uc) ? 0.0 : taban.uc;
            if (!double.IsNaN(taban.top)) hedefAs = Math.Max(hedefAs, taban.top);
            bool Yeter((double uc, double top) a) =>
                !double.IsNaN(a.top) && a.top >= hedefAs - 1e-6 && a.uc >= hedefUc - 1e-6;
            // Seçenekler kapalıyken yerleşenden az olmamak (GPR'den önceki eksik varsa bile kötüleşmemek).
            bool TabanKadar((double uc, double top) a) =>
                double.IsNaN(taban.top) || (!double.IsNaN(a.top) && a.top >= taban.top - 1e-6 && a.uc >= taban.uc - 1e-6);
            var ilk = YerlesenAsMod(1);
            if (double.IsNaN(ilk.top) || Yeter(ilk)) return;
            double asYer = ilk.top;
            string ad = floor.ShortName + " S" + col.ColumnNo.ToString(CultureInfo.InvariantCulture);
            string eski = KolonDonatiTableDrawer.NormalizeDiameterSymbol(donati).Trim();
            string net = KolonDuseyMinNetAralikCm.ToString("0.#", CultureInfo.InvariantCulture);
            void NetKapat()
            {
                _poligonNetKapaliKolonlar.Add((fi, col.ColumnNo));
                int kd = KdColNo(col, fi);
                if (kd > 0) _poligonNetKapaliKolonlar.Add((fi, kd));
                ed?.WriteMessage("\nKOLONDUSEY uyari: {0} poligon {1} net aralik {2} cm ile As sigmiyor; bu kolonda net aralik secenegi uygulanmadi (As korundu).",
                    ad, eski, net);
            }
            if (!kolonFormuVar)
            {
                // Kolon formu olmayan poligon (perde): çap değiştirilmez; As azalıyorsa net aralık uygulanmaz.
                if (!TabanKadar(ilk)) NetKapat();
                return;
            }

            string Yaz(int nUc, int dUc)
            {
                var parca = new List<string>();
                foreach (var kv in byDia)
                {
                    if (kv.Key == ucDia) continue;
                    parca.Add(kv.Value.ToString(CultureInfo.InvariantCulture) + "ø" + kv.Key.ToString(CultureInfo.InvariantCulture));
                }
                parca.Add(nUc.ToString(CultureInfo.InvariantCulture) + "ø" + dUc.ToString(CultureInfo.InvariantCulture));
                return string.Join("+", parca);
            }
            string enIyi = null;
            (double uc, double top) enIyiOlc = ilk;
            double enIyiOran = asYer / hedefAs;
            bool yetti = false;
            foreach (int dNew in caps.Where(c => c > ucDia && (tekCap || !byDia.ContainsKey(c))))
            {
                int nNew = (int)Math.Ceiling(ucAs / (dNew * (double)dNew) - 1e-9);
                if (nNew < 4) nNew = 4;
                if (nNew % 2 != 0) nNew++;
                string aday = Yaz(nNew, dNew);
                KolonDonatiTableDrawer.TrySetKolonBetonarmeDonati(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo, aday);
                var aa = YerlesenAsMod(1);
                double a = aa.top;
                if (double.IsNaN(a)) continue;
                double oran = a / hedefAs;
                if (oran > enIyiOran + 0.005 && aa.uc >= enIyiOlc.uc - 1e-6) { enIyiOran = oran; enIyi = aday; enIyiOlc = aa; }
                if (Yeter(aa)) { enIyi = aday; enIyiOlc = aa; yetti = true; break; }
            }
            if (!yetti && !TabanKadar(enIyiOlc))
            {
                // Hiçbir çap As'ı karşılamıyor: GPR donatısı aynen kalır, bu kolonda net aralık seçeneği uygulanmaz.
                KolonDonatiTableDrawer.TrySetKolonBetonarmeDonati(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo, donati);
                NetKapat();
                return;
            }
            KolonDonatiTableDrawer.TrySetKolonBetonarmeDonati(_kolonDuseyGpr, _model.Floors, fi, col.ColumnNo, enIyi ?? donati);
            if (enIyi != null)
                ed?.WriteMessage("\nKOLONDUSEY: {0} poligon {1} net aralik {3} cm → {2} (As korundu).",
                    ad, eski, enIyi, net);
        }
    }
}
