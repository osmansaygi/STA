using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KOLONDUSEY: kesitte yazılan düşey donatı GPR'dekinden farklıysa (poligon yeniden dağıtım,
    /// net aralık çap büyütme, alt kat ≥ üst kat) çizim bittikten sonra GPR kolon betonarme
    /// tablosu çizime göre güncellenir; statik rapor çizimle aynı donatıyı gösterir.
    /// </summary>
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>GPR dosyasından okunduğu hâliyle (bellekteki değişikliklerden önce) kolon tablosu.</summary>
        private Dictionary<string, (string ebat, string donati, string etriye)> _kolonDuseyGprDosya;
        private string _kolonDuseyGprYolu;
        /// <summary>(kat indeksi, kolon no) → kesitte yazılan düşey donatı.</summary>
        private Dictionary<(int fi, int colNo), string> _kolonDuseyGprCizilen;
        private List<ColumnAxisInfo> _kolonDuseyGprGrupCols;
        private ColumnAxisInfo _kolonDuseyGprGrupBase;
        private List<int> _kolonDuseyGprKatlar;

        private void KolonDuseyGprYazBaslat(string gprPath)
        {
            _kolonDuseyGprCizilen = null;
            _kolonDuseyGprDosya = null;
            _kolonDuseyGprYolu = null;
            _kolonDuseyGprGrupCols = null;
            _kolonDuseyGprGrupBase = null;
            _kolonDuseyGprKatlar = null;
            if (string.IsNullOrEmpty(gprPath) || _kolonDuseyGpr == null || _kolonDuseyGpr.Count == 0) return;
            _kolonDuseyGprDosya = new Dictionary<string, (string ebat, string donati, string etriye)>(
                _kolonDuseyGpr, StringComparer.OrdinalIgnoreCase);
            _kolonDuseyGprYolu = gprPath;
            _kolonDuseyGprCizilen = new Dictionary<(int fi, int colNo), string>();
        }

        /// <summary>Kesit düşey donatı yazısı çizilirken çağrılır; grup üyeleri ve birleşik katlar da kaydedilir.</summary>
        private void KolonDuseyGprCizilenKaydet(int floorIndex, int colNo, string donText)
        {
            if (_kolonDuseyGprCizilen == null || string.IsNullOrWhiteSpace(donText) || _model?.Floors == null) return;
            if (floorIndex < 0 || floorIndex >= _model.Floors.Count) return;
            string t = KolonDonatiTableDrawer.NormalizeDiameterSymbol(donText).Trim();
            if (!KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(t, out _)) return;

            var katlar = (_kolonDuseyGprKatlar != null && _kolonDuseyGprKatlar.Contains(floorIndex))
                ? _kolonDuseyGprKatlar
                : new List<int> { floorIndex };
            foreach (int f in katlar)
            {
                if (f < 0 || f >= _model.Floors.Count) continue;
                int baseNo = f == floorIndex ? colNo
                    : (_kolonDuseyGprGrupBase != null ? KdColNo(_kolonDuseyGprGrupBase, f) : colNo);
                if (baseNo > 0) _kolonDuseyGprCizilen[(f, baseNo)] = t;
                if (_kolonDuseyGprGrupCols == null) continue;
                foreach (var m in _kolonDuseyGprGrupCols)
                {
                    if (m == null || ReferenceEquals(m, _kolonDuseyGprGrupBase)) continue;
                    if (!HasColumnOnFloor(_model.Floors[f], m)) continue;
                    _kolonDuseyGprCizilen[(f, m.ColumnNo)] = t;
                }
            }
        }

        /// <summary>KOLONDUSEY çizimi işlendikten sonra: farklı kolonları listeler, onay alır, GPR'yi yedekleyip yazar.</summary>
        public void KolonDuseyGprGuncelle(Editor ed)
        {
            var kolon = KolonDuseyGprDegisiklikleri(ed, out string yol);
            GprDegisiklikUygula(ed, yol, kolon, null);
        }

        /// <summary>Çizilen kolon düşeyleri ile GPR'nin farkı (yazmadan).</summary>
        internal List<GprKolonDonatiYazici.Degisiklik> KolonDuseyGprDegisiklikleri(Editor ed, out string yol)
        {
            var cizilen = _kolonDuseyGprCizilen;
            var dosya = _kolonDuseyGprDosya;
            yol = _kolonDuseyGprYolu;
            _kolonDuseyGprCizilen = null;
            _kolonDuseyGprDosya = null;
            var degisiklik = new List<GprKolonDonatiYazici.Degisiklik>();
            if (cizilen == null || cizilen.Count == 0 || dosya == null || string.IsNullOrEmpty(yol) || _model?.Floors == null)
                return degisiklik;

            var anahtarIdx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in cizilen.OrderBy(k => k.Key.fi).ThenBy(k => k.Key.colNo))
            {
                if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeDonatiKey(dosya, _model.Floors, kv.Key.fi, kv.Key.colNo,
                        out string key, out string eski))
                    continue;
                if (GprKolonDonatiYazici.AyniDonati(eski, kv.Value)) continue;
                if (anahtarIdx.TryGetValue(key, out int ix))
                {
                    var onceki = degisiklik[ix];
                    if (!GprKolonDonatiYazici.AyniDonati(onceki.YeniDonati, kv.Value))
                    {
                        double aO = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(onceki.YeniDonati);
                        double aY = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(kv.Value);
                        ed?.WriteMessage("\nGPR: {0} cizimde iki farkli donati ({1} / {2}), buyugu alindi.", key, onceki.YeniDonati, kv.Value);
                        if (aY > aO) onceki.YeniDonati = kv.Value;
                    }
                    continue;
                }
                anahtarIdx[key] = degisiklik.Count;
                degisiklik.Add(new GprKolonDonatiYazici.Degisiklik { Anahtar = key, EskiDonati = eski, YeniDonati = kv.Value });
            }
            return degisiklik;
        }

        /// <summary>Kolon ve kiriş farklarını listeler, tek onayla GPR'yi yedekleyip yazar.</summary>
        internal static void GprDegisiklikUygula(Editor ed, string yol,
            List<GprKolonDonatiYazici.Degisiklik> kolon, List<GprKolonDonatiYazici.KirisDegisiklik> kiris)
        {
            int nK = kolon?.Count ?? 0, nB = kiris?.Count ?? 0;
            if (string.IsNullOrEmpty(yol))
            {
                ed?.WriteMessage("\nGPR: ST4 yaninda GPR dosyasi yok; GPR degismedi.");
                return;
            }
            if (nK + nB == 0)
            {
                ed?.WriteMessage("\nGPR: cizilen donatilar GPR ile ayni; GPR degismedi.");
                return;
            }
            ed?.WriteMessage("\nGPR: {0} kolon, {1} kiriste cizim GPR'den farkli ({2}):",
                nK, nB, System.IO.Path.GetFileName(yol));
            foreach (var d in kolon ?? new List<GprKolonDonatiYazici.Degisiklik>())
            {
                double aE = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(d.EskiDonati);
                double aY = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(d.YeniDonati);
                ed?.WriteMessage("\n  {0}: {1} ({2:0.00} cm2) -> {3} ({4:0.00} cm2){5}",
                    d.Anahtar, KolonDonatiTableDrawer.NormalizeDiameterSymbol(d.EskiDonati).Trim(), aE,
                    d.YeniDonati, aY, aY + 0.005 < aE ? "  ! As AZALIYOR" : "");
            }
            foreach (var d in kiris ?? new List<GprKolonDonatiYazici.KirisDegisiklik>())
                ed?.WriteMessage("\n  {0}: {1}", d.Etiket, KirisDegisiklikOzet(d));
            if (ed != null)
            {
                var po = new PromptKeywordOptions("\nGPR donatilari cizime gore guncellensin mi?");
                po.Keywords.Add("Evet");
                po.Keywords.Add("Hayir");
                po.Keywords.Default = "Evet";
                po.AllowNone = true;
                var pr = ed.GetKeywords(po);
                if (pr.Status != PromptStatus.OK && pr.Status != PromptStatus.None) return;
                if (pr.Status == PromptStatus.OK && pr.StringResult == "Hayir")
                {
                    ed.WriteMessage("\nGPR: GPR degistirilmedi.");
                    return;
                }
            }

            var yazUyari = new List<string>();
            int n, nKiris;
            string yedek;
            try
            {
                n = GprKolonDonatiYazici.Yaz(yol, kolon, kiris, yazUyari, out yedek, out nKiris);
            }
            catch (Exception ex)
            {
                ed?.WriteMessage("\nGPR: yazilamadi ({0}). GPR baska programda acik olabilir.", ex.Message);
                return;
            }
            foreach (string u in yazUyari)
                ed?.WriteMessage("\nGPR uyari: {0}", u);
            if (n + nKiris > 0)
                ed?.WriteMessage("\nGPR: {0} kolon, {1} kiris guncellendi. Yedek: {2}", n, nKiris, yedek);
            else
                ed?.WriteMessage("\nGPR: hicbir satir yazilmadi.");
        }

        internal static string KirisDegisiklikOzet(GprKolonDonatiYazici.KirisDegisiklik d)
        {
            var parca = new List<string>();
            foreach (var kv in d.Yeni)
            {
                d.Eski.TryGetValue(kv.Key, out var e);
                string Y((int adet, int cap) v) => v.adet > 0 && v.cap > 0
                    ? v.adet.ToString(CultureInfo.InvariantCulture) + "ø" + v.cap.ToString(CultureInfo.InvariantCulture) : "yok";
                parca.Add(kv.Key + " " + Y(e) + " -> " + Y(kv.Value));
            }
            return string.Join(", ", parca);
        }
    }
}
