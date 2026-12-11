using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Colors;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>KOLONDUSEY: GPR kolon etriye çapı (TS 500 / TBDY 2018 kanca).</summary>
        private Dictionary<string, (string ebat, string donati, string etriye)> _kolonDuseyGpr;
        /// <summary>Poligon kesitte çizilen düşey donatı imzası (kat#kolon) — tip kararında kullanılır.</summary>
        private readonly Dictionary<string, string> _poligonCizilenDonatiImza =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private HashSet<string> _kolonDuseyGprHcr;
        private Dictionary<string, (int xKol, int yKol, double bkX, double bkY)> _kolonDuseyGprSarilmaKol;
        private string _kolonKesitLayerOverride;
        /// <summary>KOLONDUSEY benzer grup: kesit isim etiketinde listelenen kolon noları.</summary>
        private int[] _kolonDuseyGrupColNos;
        /// <summary>KOLONDUSEY2 benzer kat sayısı (çarpan) ve kot kopyası için alt kot farkları (cm).</summary>
        private int _kolonDuseyBenzerKatSayisi;
        private List<double> _kolonDuseyBenzerKatDzCm;
        /// <summary>KOLONDUSEY25: çizim 1:50, sonra 2× scale. Ölçü ofseti hedef cm’nin yarısı yazılır.</summary>
        private bool _kolonDuseyOlcek25;
        private double _kolonDuseyLastYKolonAltKot;
        /// <summary>KOLONDUSEY2 antet alt çizgisi: kolon alt kotu Y, ilk katta temel alt kotu Y.</summary>
        private double _kolonDuseyLastYAntetAltRef;
        /// <summary>null = tüm katlar; dolu = yalnız bu indeks kümesi çizilir (kat sınırla → son kat ve altı).</summary>
        private HashSet<int> _kolonDuseyAllowedFloors;
        /// <summary>
        /// Aktif düşey açılımda kat → gerçek kolon no (üstte kesit alanı içinde binen farklı isimli kolon).
        /// Etiket/GPR/kesit bu no ile kat bazında çözülür; kök kolon no antette kalır.
        /// </summary>
        private Dictionary<int, int> _kolonDuseyFloorColNo;
        /// <summary>Başka kolon zincirine bindirme devamı olarak emilen kolon noları (ayrı pafta çizilmez).</summary>
        private HashSet<int> _kolonDuseyAbsorbedColNos;
        /// <summary>Emilen kolon no → onu zincire alan kök kolon no (çift sahiplenmeyi önler).</summary>
        private Dictionary<int, int> _kolonDuseyContinuationOwner;
        /// <summary>
        /// Poligon perde kolunda orta saplanma (T) ara başlık aralıkları — uzun eksen boyunca [s0,s1].
        /// DrawPoligonKolonKesitEtriyeler başında temizlenir; gövde/çiroz bunu delik sayar.
        /// </summary>
        private List<(Envelope arm, bool longIsX, double s0, double s1)> _poligonAraBaslikSpans;
        /// <summary>Ara başlık içindeki saplanan kol kenarları (ölçü istasyonu).</summary>
        private List<(bool longIsX, double edge)> _poligonAraBaslikPierceEdges;

        private bool IsKolonDuseyFloorAllowed(int floorIndex)
        {
            return _kolonDuseyAllowedFloors == null || _kolonDuseyAllowedFloors.Contains(floorIndex);
        }

        /// <summary>Kat bazında etkin kolon no (bindirme devamı varsa üst kolon no).</summary>
        private int KdColNo(ColumnAxisInfo col, int floorIndex)
        {
            if (_kolonDuseyFloorColNo != null
                && floorIndex >= 0
                && _kolonDuseyFloorColNo.TryGetValue(floorIndex, out int n)
                && n > 0)
                return n;
            if (col != null && floorIndex >= 0 && _model?.Floors != null)
            {
                // Çizim haritası yokken (imza/grup): kök kolon zincirinden çöz.
                var chain = BuildKolonDuseyFloorChain(col);
                for (int i = 0; i < chain.Count; i++)
                {
                    if (chain[i].fi == floorIndex)
                        return chain[i].colNo;
                }
            }
            return col != null ? col.ColumnNo : 0;
        }

        /// <summary>Kat bazında etkin ColumnAxisInfo (poligon→dikdörtgen isim değişimi vb.).</summary>
        private ColumnAxisInfo KdCol(ColumnAxisInfo col, int floorIndex)
        {
            int n = KdColNo(col, floorIndex);
            if (col != null && n == col.ColumnNo) return col;
            if (_model?.Columns == null || n < 1) return col;
            for (int i = 0; i < _model.Columns.Count; i++)
            {
                var c = _model.Columns[i];
                if (c != null && c.ColumnNo == n) return c;
            }
            return col;
        }

        private ColumnAxisInfo FindKolonByNo(int colNo)
        {
            if (_model?.Columns == null || colNo < 1) return null;
            for (int i = 0; i < _model.Columns.Count; i++)
            {
                var c = _model.Columns[i];
                if (c != null && c.ColumnNo == colNo) return c;
            }
            return null;
        }

        /// <summary>Üst kolon kesiti, alttaki kolon kesit alanının içinde (veya büyük ölçüde örtüşerek) mi?</summary>
        private static bool KolonKesitAlanindaMi(Geometry host, Geometry guest)
        {
            if (host == null || guest == null || host.IsEmpty || guest.IsEmpty) return false;
            try
            {
                var c = guest.Centroid;
                if (host.Contains(c) || host.Covers(c)) return true;
            }
            catch { /* centroid yoksa alan oranı */ }
            try
            {
                if (host.Covers(guest)) return true;
                double ga = guest.Area;
                if (ga < 1e-4) return false;
                var inter = host.Intersection(guest);
                if (inter == null || inter.IsEmpty) return false;
                return inter.Area / ga >= 0.85;
            }
            catch { return false; }
        }

        /// <summary>
        /// Alttaki kolon poligonunun üstünde, kesit alanı içinde kalan farklı isimli kolon
        /// (CP_03: S-16 poligon üzerine A-33 gibi). Yalnız kendi ilk katı bu kat olan adaylar.
        /// </summary>
        private ColumnAxisInfo FindStackedContinuationOnFloor(
            Geometry hostPoly, FloorInfo floor, int floorIndex, HashSet<int> excludeColNos, int rootColNo)
        {
            if (hostPoly == null || hostPoly.IsEmpty || floor == null || _model?.Columns == null)
                return null;
            var gf = _ntsDrawFactory;
            if (gf == null) return null;
            ColumnAxisInfo best = null;
            double bestArea = double.MaxValue;
            for (int i = 0; i < _model.Columns.Count; i++)
            {
                var cand = _model.Columns[i];
                if (cand == null) continue;
                if (excludeColNos != null && excludeColNos.Contains(cand.ColumnNo)) continue;
                // Başka kökün emdiği devam kolonunu alma; kendi kökümüzün emdiğini al.
                if (_kolonDuseyContinuationOwner != null
                    && _kolonDuseyContinuationOwner.TryGetValue(cand.ColumnNo, out int owner)
                    && owner != rootColNo)
                    continue;
                if (!HasColumnOnFloor(floor, cand)) continue;
                // Üst kolon bu katta yeni başlıyor olmalı (alt katlarda kendi no'su yok).
                bool hasBelow = false;
                for (int fj = 0; fj < floorIndex; fj++)
                {
                    if (!IsKolonDuseyFloorAllowed(fj)) continue;
                    if (HasColumnOnFloor(_model.Floors[fj], cand))
                    {
                        hasBelow = true;
                        break;
                    }
                }
                if (hasBelow) continue;
                var extra = GetColumnTableExtraData(floor);
                if (extra == null || !extra.TryGetValue(cand.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                    continue;
                Geometry poly = null;
                try { poly = GetColumnPolygonForTable(floor, cand, 0, 0, gf); }
                catch { poly = null; }
                if (poly == null || poly.IsEmpty) continue;
                if (!KolonKesitAlanindaMi(hostPoly, poly)) continue;
                double a = poly.Area;
                if (a < bestArea)
                {
                    bestArea = a;
                    best = cand;
                }
            }
            return best;
        }

        /// <summary>
        /// Kök kolon + üstte kesit içine binen farklı isimli devam katları.
        /// Dönüş: (floorIndex, etkin kolon no).
        /// </summary>
        private List<(int fi, int colNo)> BuildKolonDuseyFloorChain(ColumnAxisInfo root)
        {
            var list = new List<(int fi, int colNo)>();
            if (root == null || _model?.Floors == null) return list;
            var gf = _ntsDrawFactory;
            Geometry lastPoly = null;
            var exclude = new HashSet<int> { root.ColumnNo };
            ColumnAxisInfo cur = root;
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                if (!IsKolonDuseyFloorAllowed(fi)) continue;
                var floor = _model.Floors[fi];
                ColumnAxisInfo use = null;
                if (HasColumnOnFloor(floor, cur))
                {
                    var extraCur = GetColumnTableExtraData(floor);
                    if (extraCur != null && extraCur.TryGetValue(cur.ColumnNo, out var exCur) && exCur.yukseklikCm >= 1.0)
                        use = cur;
                }
                if (use == null && lastPoly != null)
                {
                    var stacked = FindStackedContinuationOnFloor(lastPoly, floor, fi, exclude, root.ColumnNo);
                    if (stacked != null)
                    {
                        use = stacked;
                        cur = stacked;
                        exclude.Add(stacked.ColumnNo);
                    }
                }
                if (use == null) continue;
                var extra = GetColumnTableExtraData(floor);
                if (extra == null || !extra.TryGetValue(use.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                    continue;
                list.Add((fi, use.ColumnNo));
                if (gf != null)
                {
                    try
                    {
                        var poly = GetColumnPolygonForTable(floor, use, 0, 0, gf);
                        if (poly != null && !poly.IsEmpty) lastPoly = poly;
                    }
                    catch { /* lastPoly korunur */ }
                }
            }
            list.Sort((a, b) =>
            {
                double za = 0, zb = 0;
                var ea = GetColumnTableExtraData(_model.Floors[a.fi]);
                var eb = GetColumnTableExtraData(_model.Floors[b.fi]);
                if (ea != null && ea.TryGetValue(a.colNo, out var xa)) za = xa.altKotCm;
                if (eb != null && eb.TryGetValue(b.colNo, out var xb)) zb = xb.altKotCm;
                int c = za.CompareTo(zb);
                return c != 0 ? c : a.fi.CompareTo(b.fi);
            });
            return list;
        }

        private Dictionary<int, int> BuildKolonDuseyFloorColMap(ColumnAxisInfo root)
        {
            var map = new Dictionary<int, int>();
            var chain = BuildKolonDuseyFloorChain(root);
            for (int i = 0; i < chain.Count; i++)
                map[chain[i].fi] = chain[i].colNo;
            return map;
        }

        private HashSet<int> ComputeKolonDuseyAbsorbedColNos()
        {
            var absorbed = new HashSet<int>();
            if (_model?.Columns == null) return absorbed;
            _kolonDuseyContinuationOwner = new Dictionary<int, int>();
            _kolonDuseyAbsorbedColNos = absorbed;
            var roots = _model.Columns
                .Where(c => c != null)
                .OrderBy(c => c.ColumnNo)
                .ToList();
            foreach (var root in roots)
            {
                if (absorbed.Contains(root.ColumnNo)) continue;
                var chain = BuildKolonDuseyFloorChain(root);
                for (int i = 0; i < chain.Count; i++)
                {
                    int n = chain[i].colNo;
                    if (n == root.ColumnNo) continue;
                    absorbed.Add(n);
                    if (!_kolonDuseyContinuationOwner.ContainsKey(n))
                        _kolonDuseyContinuationOwner[n] = root.ColumnNo;
                }
            }
            return absorbed;
        }

        /// <summary>KOLONDUSEY2: düşey donatı ara ölçüsü, görünüş alt kotunun bu kadar altında.</summary>
        private const double KolonDuseyGorunusDonatiAraOlcuAltCm = 25.0;

        /// <summary>Son çizilen görünüşün sol/sağ kesim çizgisi (mutlak X); temel varsa temel kesim çizgisi.</summary>
        private double _kolonDuseyLastKesimX0 = double.NaN;
        private double _kolonDuseyLastKesimX1 = double.NaN;

        /// <summary>1:25’te 2× scale sonrası hedef cm kalsın diye çizimde yarı ofset.</summary>
        private double KolonDuseyOlcuCizimCm(double hedefCm)
        {
            if (!_kolonDuseyOlcek25) return hedefCm;
            return hedefCm * 0.5;
        }

        /// <summary>
        /// Yalnız 1:25 için eklenen yerleşim düzeltmesi. 1:50 (KOLONDUSEY) düzeltme öncesi
        /// yerleşimini korur; 1:25 kaydırmaları buradan geçer.
        /// </summary>
        private double KolonDusey25DuzeltmeCm(double hedefCm)
        {
            return _kolonDuseyOlcek25 ? KolonDuseyOlcuCizimCm(hedefCm) : 0.0;
        }

        /// <summary>
        /// GPR yoksa veya kolon betonarme tablosu boşsa, ST4 ile aynı adlı .SMX kayıtlarını
        /// kat (alttan üste) ve kolon numarası sırasıyla donatı sözlüğüne yazar.
        /// </summary>
        private void TryFillKolonDuseyFromSmx(string st4SourcePath, Editor ed)
        {
            string smx = SmxKolonDonati.ResolvePath(st4SourcePath);
            if (string.IsNullOrEmpty(smx))
            {
                ed?.WriteMessage("\nKOLONDUSEY: GPR yok, SMX de yok. Donati varsayilan cap ile cizilir.");
                return;
            }
            var recs = SmxKolonDonati.Read(smx);
            // SMX kayıt sırası = ST4 /Columns Data/ dosya sırası, ardından /Polygon columns/ sırası
            // (kat/kolon no sıralı değil; ör. 1014, 1015, 1001 …). Kayıt kimliği = kat no × adım + kolon no.
            var slots = new List<(int floorIndex, int colNo, string ebat)>();
            int step = _model.ColumnFloorKeyStep > 0 ? _model.ColumnFloorKeyStep
                : (_model.ColumnIdsFromColumnsData.Count > 0 && _model.ColumnIdsFromColumnsData.Max() >= 1000 ? 1000 : 100);
            var floorIdxByNo = new Dictionary<int, int>();
            for (int fi = 0; fi < _model.Floors.Count; fi++)
                if (!floorIdxByNo.ContainsKey(_model.Floors[fi].FloorNo))
                    floorIdxByNo[_model.Floors[fi].FloorNo] = fi;
            void AddSlot(int sid, bool poligon)
            {
                int fi = floorIdxByNo.TryGetValue(sid / step, out int f) ? f : -1;
                string ebat = poligon ? "Polygon" : "";
                if (!poligon && _model.ColumnDimsBySectionId.TryGetValue(sid, out var dim) && dim.W > 1 && dim.H > 1)
                    ebat = ((int)Math.Round(dim.W)).ToString(CultureInfo.InvariantCulture) + "/"
                        + ((int)Math.Round(dim.H)).ToString(CultureInfo.InvariantCulture);
                // Eşleşmeyen kat da yer tutar; sonraki kayıtlar kaymaz.
                slots.Add((fi, sid % step, ebat));
            }
            foreach (int sid in _model.ColumnIdsFromColumnsData)
                AddSlot(sid, false);
            // Dictionary ekleme sırası korunur (yalnız eklenir) = dosyadaki poligon kolon sırası.
            foreach (int sid in _model.PolygonColumnSectionByPositionSectionId.Keys)
                AddSlot(sid, true);
            if (recs.Count == 0 || slots.Count == 0)
            {
                ed?.WriteMessage("\nKOLONDUSEY: SMX donati kaydi eslesmedi.");
                return;
            }
            var dict = new Dictionary<string, (string ebat, string donati, string etriye)>(StringComparer.OrdinalIgnoreCase);
            int n = Math.Min(recs.Count, slots.Count);
            for (int i = 0; i < n; i++)
            {
                if (slots[i].floorIndex < 0) continue;
                string don = SmxKolonDonati.FormatDonati(recs[i]);
                if (string.IsNullOrEmpty(don)) continue;
                string key = KolonDonatiTableDrawer.FormatStoryColumnId(_model.Floors, slots[i].floorIndex, slots[i].colNo);
                dict[key] = (slots[i].ebat, don, SmxKolonDonati.FormatEtriye(recs[i]));
            }
            if (dict.Count == 0) return;
            _kolonDuseyGpr = dict;
            ed?.WriteMessage("\nKOLONDUSEY: GPR yok, donati SMX dosyasindan ({0} kolon-kat).", dict.Count);
            if (recs.Count != slots.Count)
                ed?.WriteMessage(" SMX kayit {0}, ST4 kolon-kat {1}.", recs.Count, slots.Count);
        }

        /// <summary>KOLONDUSEY: ST4 düşey açılım; GPR varsa etriye TS 500 / TBDY 2018. GPR yoksa .SMX.</summary>
        /// <param name="katKatCiz">true = her kat (veya benzer grup) ayrı satır; false = tüm katlar tek görünüş.</param>
        /// <param name="benzerKatBirlestir">katKatCiz iken true = benzer katları birleştir; false = her kat ayrı.</param>
        /// <param name="allowedFloorIndexes">null/boş = tüm katlar; dolu = yalnız bu kat indeksleri.</param>
        public bool DrawKolonDuseyFromSt4(
            Point3d insertLl,
            Database db,
            Editor ed,
            Transaction tr,
            BlockTableRecord btr,
            string st4SourcePath = null,
            bool olcek25 = false,
            bool katKatCiz = false,
            bool benzerKatBirlestir = true,
            HashSet<int> allowedFloorIndexes = null,
            HashSet<int> drawingFloorIndexes = null)
        {
            const double s = 1.0;
            _kolonDuseyLastMainAntetBounds = null;
            _ntsDrawFactory = NtsGeometryServices.Instance.CreateGeometryFactory();
            _kolonDuseyGpr = null;
            _kolonDuseyGprHcr = null;
            _kolonDuseyGprSarilmaKol = null;
            _gprPerdePanelDonati = null;
            _poligonCizilenDonatiImza.Clear();
            _poligonKatCizilenAdet.Clear();
            _perdeKatGirdi.Clear();
            _perdeAltKatAlinTek.Clear();
            _kolonDuseyOturduguKiris.Clear();
            _kolonDuseyOlcek25 = olcek25;
            _kolonDuseyBenzerKatSayisi = 0;
            _kolonDuseyBenzerKatDzCm = null;
            _kolonDuseyAllowedFloors = (allowedFloorIndexes != null && allowedFloorIndexes.Count > 0)
                ? new HashSet<int>(allowedFloorIndexes)
                : null;
            _kolonDuseyFloorColNo = null;
            _kolonDuseyAbsorbedColNos = null;
            _kolonDuseyContinuationOwner = null;
            ClearFloorGeometrySessionCaches();
            try
            {
                string gprPath = ResolveGprPathNextToSt4(st4SourcePath);
                if (!string.IsNullOrEmpty(gprPath))
                {
                    string[] gprLines = null;
                    try { gprLines = WindowsAnsiEncodings.ReadAllLines(gprPath); }
                    catch { gprLines = null; }
                    if (gprLines != null && gprLines.Length > 0)
                    {
                        GprPerdePanelDonatiParser.TryParseLines(gprLines, out _gprPerdePanelDonati, out _);
                        GprPerdePanelDonatiParser.TryReadMaterialsFromLines(gprLines, out _rebarFckMPa, out _rebarFykMPa);
                        _kolonDuseyGprSarilmaKol = KolonDonatiTableDrawer.ParseKolonSarilmaKolFromLines(gprLines);
                    }
                    // Kolon betonarme: özel satır bayıt ayrıştırması (LoadGprFileLines) — tek ek okuma.
                    _kolonDuseyGpr = KolonDonatiTableDrawer.ParseKolonBetonarmeFromFile(gprPath, out _, out _kolonDuseyGprHcr);
                }
                // Yalnız KOLONDUSEY (aplikasyon değil): çizilen düşeyler sonra GPR'ye yazılır.
                KolonDuseyGprYazBaslat(drawingFloorIndexes == null ? gprPath : null);
                EnsureKapamaPerdeDonatiFromSwx(st4SourcePath);
                ApplyRebarMaterialsFromSt4(st4SourcePath);
                if (_model?.Floors == null || _model.Floors.Count == 0 || _model.Columns == null)
                {
                    ed?.WriteMessage("\nKOLONDUSEY: ST4 kat/kolon yok.");
                    return false;
                }
                bool gprKolonTablosuVar = _kolonDuseyGpr != null && _kolonDuseyGpr.Count > 0;
                if (!gprKolonTablosuVar)
                    TryFillKolonDuseyFromSmx(st4SourcePath, ed);
                TryFillKolonDuseyHcrFromTbdy(st4SourcePath, ed, gprKolonTablosuVar);
                ApplyKolonDuseyNetAralikCapBuyutme(st4SourcePath, ed);
                if (drawingFloorIndexes != null)
                    ed?.WriteMessage("\nAPLIKASYON/DUSEY: donati verileri hazir, kat detaylari ciziliyor.");
                EnsureLayers(tr, db);
                EnsurePlanLayer(tr, db, LayerKiris, 2, LineWeight.LineWeight030, useDashed: false);
                EnsurePlanLayer(tr, db, LayerPerde, 6, LineWeight.LineWeight040, useDashed: false);
                EnsurePlanLayer(tr, db, LayerKolon, 3, LineWeight.LineWeight040, useDashed: false);
                EnsurePlanLayer(tr, db, LayerEtriye, 150, LineWeight.LineWeight035, useDashed: false);
                EnsurePlanLayer(tr, db, LayerCirozBeykent, 140, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerDonatiGovde, 4, LineWeight.LineWeight040, useDashed: false);
                EnsurePlanLayer(tr, db, LayerTemelBeykent, 2, LineWeight.LineWeight030, useDashed: false);
                EnsurePlanLayer(tr, db, LayerTemelHatiliKesit, 230, LineWeight.LineWeight030, useDashed: false);
                EnsurePlanLayer(tr, db, LayerDosemeGovde, 2, LineWeight.LineWeight030, useDashed: false);
                EnsurePlanLayer(tr, db, LayerKesitSiniri, 211, LineWeight.LineWeight020, useDashed: true);
                EnsurePlanLayer(tr, db, LayerKesitGorunus, 253, LineWeight.LineWeight020, useDashed: true);
                EnsurePlanLayer(tr, db, LayerIzdusum, 253, LineWeight.LineWeight020, useDashed: true);
                EnsurePlanLayer(tr, db, LayerKolonIsmi, 91, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerPerdeYazisi, 240, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerYazi, 4, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerDonatiYazisiPerde, 3, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerEtiketCizgisi, 64, LineWeight.LineWeight015, useDashed: false);
                EnsurePlanLayer(tr, db, LayerOlcu, 14, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerKotYazi, 7, LineWeight.LineWeight020, useDashed: false);
                EnsurePlanLayer(tr, db, LayerKotCizgisi, 7, LineWeight.LineWeight020, useDashed: false);
                EnsurePerdeGorunusAntetLayers(tr, db);

                _kolonDuseyAbsorbedColNos = ComputeKolonDuseyAbsorbedColNos();
                if (_kolonDuseyAbsorbedColNos.Count > 0)
                {
                    ed?.WriteMessage(
                        "\nKOLONDUSEY: kesit-ici isim degisimi (ust kolon emildi): S-{0}.",
                        string.Join(",", _kolonDuseyAbsorbedColNos
                            .OrderBy(n => n)
                            .Select(n => n.ToString("00", CultureInfo.InvariantCulture))));
                }

                var groups = new Dictionary<string, List<ColumnAxisInfo>>(StringComparer.Ordinal);
                foreach (var col in _model.Columns)
                {
                    if (col == null) continue;
                    if (_kolonDuseyAbsorbedColNos.Contains(col.ColumnNo)) continue;
                    string sig = BuildKolonDuseyGroupSignature(col);
                    if (string.IsNullOrEmpty(sig)) continue;
                    if (!groups.TryGetValue(sig, out var list))
                    {
                        list = new List<ColumnAxisInfo>();
                        groups[sig] = list;
                    }
                    list.Add(col);
                }
                if (groups.Count == 0)
                {
                    ed?.WriteMessage("\nKOLONDUSEY: aktif kolon bulunamadi.");
                    return false;
                }

                _kolon50SheetEntityIds = new Dictionary<int, List<ObjectId>>();
                var beforeAll = olcek25 ? SnapshotKolon50BtrIds(btr) : null;
                double xCursor = insertLl.X;
                int nGrp = 0;
                int nSkip = 0;
                var sheets = new List<(int wallNo, Envelope env)>();
                var isimler = new Dictionary<int, string>();
                var katRowPafta = new List<(List<ObjectId> ids, string katAd, (double x0, double y0, double x1, double y1) box)>();
                var groupList = groups.OrderBy(g => g.Value.Min(c => c.ColumnNo)).ToList();
                foreach (var kvPre in groupList)
                    kvPre.Value.Sort((a, b) => a.ColumnNo.CompareTo(b.ColumnNo));

                if (katKatCiz)
                {
                    bool etriyeTiple = KolonDuseySettings.EtkinEtriyeFarkiTiple;
                    _kolonDuseyEtriyeOlcu.Clear();
                    var floorZ = new Dictionary<int, double>();
                    foreach (var colZ in _model.Columns)
                    {
                        if (colZ == null) continue;
                        var idxsZ = ListKolonDuseyFloorIndexes(colZ);
                        for (int k = 0; k < idxsZ.Count; k++)
                        {
                            int fi0 = idxsZ[k];
                            double z0 = 0;
                            var extra0 = GetColumnTableExtraData(_model.Floors[fi0]);
                            if (extra0 != null && extra0.TryGetValue(colZ.ColumnNo, out var ex0))
                                z0 = ex0.altKotCm;
                            if (!floorZ.ContainsKey(fi0) || z0 < floorZ[fi0])
                                floorZ[fi0] = z0;
                        }
                    }
                    var floorsOrdered = new List<int>(floorZ.Keys);
                    // Yalnız seçilen katları çiz; komşu katların filiz/devam hesaplarını koru.
                    if (drawingFloorIndexes != null)
                        floorsOrdered.RemoveAll(fi => !drawingFloorIndexes.Contains(fi));
                    floorsOrdered.Sort((a, b) => floorZ[a].CompareTo(floorZ[b]));
                    var katGruplari = benzerKatBirlestir
                        ? BuildKolonDuseyBenzerKatGruplari(floorsOrdered)
                        : BuildKolonDuseyHerKatAyriGruplari(floorsOrdered);
                    double yRow = insertLl.Y;
                    double? firstRowAntetOuterL = null;
                    for (int kg = 0; kg < katGruplari.Count; kg++)
                    {
                        var beforeKatRow = SnapshotKolon50BtrIds(btr);
                        var katIdxs = katGruplari[kg];
                        int fi = katIdxs[0];
                        bool ilkKatSatiri = floorsOrdered.Count > 0 && katIdxs.Contains(floorsOrdered[0]);
                        var onFloor = ListKolonDuseyColumnsOnFloor(fi);
                        var groupsFi = new Dictionary<string, List<ColumnAxisInfo>>(StringComparer.Ordinal);
                        var placedNo = new HashSet<int>();
                        for (int oi = 0; oi < onFloor.Count; oi++)
                        {
                            var colFi = onFloor[oi];
                            string sigFi = KolonDuseyKatBenzerImza(colFi, fi, etriyeGevsek: etriyeTiple);
                            if (string.IsNullOrEmpty(sigFi))
                                sigFi = "U:" + colFi.ColumnNo.ToString(CultureInfo.InvariantCulture);
                            if (!groupsFi.TryGetValue(sigFi, out var listFi))
                            {
                                listFi = new List<ColumnAxisInfo>();
                                groupsFi[sigFi] = listFi;
                            }
                            bool already = false;
                            for (int j = 0; j < listFi.Count; j++)
                            {
                                if (listFi[j].ColumnNo == colFi.ColumnNo) { already = true; break; }
                            }
                            if (!already)
                            {
                                listFi.Add(colFi);
                                placedNo.Add(colFi.ColumnNo);
                            }
                        }
                        for (int oi = 0; oi < onFloor.Count; oi++)
                        {
                            int noMiss = onFloor[oi].ColumnNo;
                            if (placedNo.Contains(noMiss)) continue;
                            string sigMiss = "MISS:" + noMiss.ToString(CultureInfo.InvariantCulture);
                            groupsFi[sigMiss] = new List<ColumnAxisInfo> { onFloor[oi] };
                            placedNo.Add(noMiss);
                        }
                        var temsilciFi = new Dictionary<List<ColumnAxisInfo>, ColumnAxisInfo>();
                        if (etriyeTiple)
                        {
                            var bolunmus = new Dictionary<string, List<ColumnAxisInfo>>(StringComparer.Ordinal);
                            foreach (var kvG in groupsFi)
                            {
                                bool olcuHepsi = kvG.Value.Count > 1
                                    && kvG.Value.All(c => _kolonDuseyEtriyeOlcu.ContainsKey((c.ColumnNo, fi)));
                                if (!olcuHepsi) { bolunmus[kvG.Key] = kvG.Value; continue; }
                                var altGr = KolonDuseyEtriyeEmniyetliGruplar(kvG.Value, fi);
                                for (int ag = 0; ag < altGr.Count; ag++)
                                {
                                    var lst = altGr[ag];
                                    bolunmus[kvG.Key + "#" + ag.ToString(CultureInfo.InvariantCulture)] = lst;
                                    if (lst.Count > 1)
                                    {
                                        temsilciFi[lst] = lst[0];
                                        // Gerçekten birleşen (katı imzası farklı) kolonları komut satırına yaz.
                                        var katiImza = new HashSet<string>(StringComparer.Ordinal);
                                        foreach (var cK in lst) katiImza.Add(KolonDuseyKatBenzerImza(cK, fi) ?? "");
                                        if (katiImza.Count > 1)
                                            ed?.WriteMessage(
                                                "\nKOLONDUSEY2 {0}: etriye farki tiplendi S-{1} (temsilci, en sik etriye) <- S-{2}.",
                                                FormatKolonDuseyBenzerKatAdlari(katIdxs),
                                                lst[0].ColumnNo.ToString("00", CultureInfo.InvariantCulture),
                                                string.Join(",", lst.Skip(1).Select(c => c.ColumnNo.ToString("00", CultureInfo.InvariantCulture))));
                                    }
                                }
                            }
                            groupsFi = bolunmus;
                        }
                        var groupListFi = groupsFi.OrderBy(g => g.Value.Min(c => c.ColumnNo)).ToList();
                        foreach (var kvFi in groupListFi)
                            kvFi.Value.Sort((a, b) => a.ColumnNo.CompareTo(b.ColumnNo));
                        int nCiz = 0;
                        for (int gi0 = 0; gi0 < groupListFi.Count; gi0++)
                            nCiz += groupListFi[gi0].Value.Count;
                        string katAdSay = FormatKolonDuseyBenzerKatAdlari(katIdxs);
                        int colNoDz = 0;
                        if (onFloor.Count > 0)
                        {
                            colNoDz = onFloor[0].ColumnNo;
                            for (int oi = 1; oi < onFloor.Count; oi++)
                            {
                                if (onFloor[oi].ColumnNo < colNoDz)
                                    colNoDz = onFloor[oi].ColumnNo;
                            }
                        }
                        _kolonDuseyBenzerKatSayisi = katIdxs.Count;
                        _kolonDuseyGprKatlar = katIdxs;
                        _kolonDuseyBenzerKatDzCm = BuildKolonDuseyBenzerKatDzCm(katIdxs, colNoDz);
                        var filizNotlari = CollectKolonDuseyFilizFarkNotlari(katIdxs);
                        string filizNotYazi = filizNotlari.Count > 0
                            ? string.Join("  |  ", filizNotlari)
                            : null;
                        if (nCiz != onFloor.Count)
                        {
                            var eksik = new List<int>();
                            for (int oi = 0; oi < onFloor.Count; oi++)
                            {
                                int noE = onFloor[oi].ColumnNo;
                                if (!placedNo.Contains(noE)) eksik.Add(noE);
                            }
                            ed?.WriteMessage(
                                "\nKOLONDUSEY2 {0}: {1}/{2} kolon acilim, eksik S-{3}.",
                                katAdSay, nCiz, onFloor.Count,
                                string.Join(",", eksik.Select(n => n.ToString("00", CultureInfo.InvariantCulture))));
                        }
                        else
                        {
                            ed?.WriteMessage(
                                "\nKOLONDUSEY2 {0}: {1} kolon acilim, {2} benzer grup.",
                                katAdSay, nCiz, groupListFi.Count);
                        }

                        double xRow = insertLl.X;
                        var rowSheets = new List<(int wallNo, Envelope env)>();
                        var yAlts = new List<double>();
                        var antetAltY = new Dictionary<int, double>();
                        var toplamAdetBySheet = new Dictionary<int, int>();
                        var takimBySheet = new Dictionary<int, List<ObjectId>>();
                        var ebatBySheet = new Dictionary<int, string>();
                        for (int gi = 0; gi < groupListFi.Count; gi++)
                        {
                            var cols = groupListFi[gi].Value;
                            int sheetKey = 1000000 + fi * 10000 + Math.Max(1, cols[0].ColumnNo);
                            try
                            {
                                var before = SnapshotKolon50BtrIds(btr);
                                _kolonDuseyTakimCapture = new HashSet<ObjectId>();
                                _kolonDuseyKesitEbat = null;
                                double w;
                                try
                                {
                                    _kolonDuseyTemsilciOverride = temsilciFi.TryGetValue(cols, out var tmsl) ? tmsl : null;
                                    w = DrawOneKolonDuseyGroup(
                                        tr, btr, db, cols, new Point3d(xRow, yRow, 0), s,
                                        onlyFloorIndex: fi);
                                }
                                finally
                                {
                                    _kolonDuseyTemsilciOverride = null;
                                    if (_kolonDuseyTakimCapture.Count > 0)
                                        takimBySheet[sheetKey] = _kolonDuseyTakimCapture.ToList();
                                    if (!string.IsNullOrEmpty(_kolonDuseyKesitEbat))
                                        ebatBySheet[sheetKey] = _kolonDuseyKesitEbat;
                                    _kolonDuseyTakimCapture = null;
                                    _kolonDuseyKesitEbat = null;
                                }
                                if (!IsFiniteCoord(w) || w < 1.0) w = 80.0;
                                RememberKolon50SheetEntities(btr, sheetKey, before);
                                var env = EnvelopeFromKolonDuseySheetIds(tr, sheetKey);
                                if (env == null || env.Width < 1.0 || env.Height < 1.0)
                                    env = new Envelope(xRow, xRow + w, yRow, yRow + 80.0);
                                // KOLONDUSEY2 anteti: kolon id'leri; kat adı yalnız en sol antet sol-üstte.
                                isimler[sheetKey] = FormatAntetBenzerIsimleri(cols.Select(c => c.ColumnNo));
                                int nKatBenzer = Math.Max(1, katIdxs.Count);
                                int nColBenzer = Math.Max(1, cols.Count);
                                toplamAdetBySheet[sheetKey] = nKatBenzer * nColBenzer;
                                rowSheets.Add((sheetKey, env));
                                // İlk kat: kademeli temelde de antetler temel alt çizgisine hizalanır.
                                yAlts.Add(ilkKatSatiri ? _kolonDuseyLastYAntetAltRef : _kolonDuseyLastYKolonAltKot);
                                antetAltY[sheetKey] = _kolonDuseyLastYAntetAltRef;
                                xRow = env.MaxX + 80.0;
                            }
                            catch (System.Exception ex)
                            {
                                nSkip++;
                                int no = cols.Count > 0 ? cols[0].ColumnNo : 0;
                                ed?.WriteMessage("\nKOLONDUSEY: S{0} grubu atlandi ({1}).", no, ex.Message);
                                xRow += 400.0 * s;
                            }
                        }
                        if (rowSheets.Count == 0) continue;
                        (double x0, double y0, double x1, double y1)? katFrameBox = null;
                        if (yAlts.Count > 0)
                        {
                            double yAlign = yAlts[0];
                            for (int i = 0; i < rowSheets.Count; i++)
                            {
                                double dy = yAlign - yAlts[i];
                                if (Math.Abs(dy) < 0.05) continue;
                                ShiftKolon50Sheet(tr, rowSheets[i].wallNo, 0, dy);
                                var e = rowSheets[i].env;
                                rowSheets[i] = (rowSheets[i].wallNo,
                                    new Envelope(e.MinX, e.MaxX, e.MinY + dy, e.MaxY + dy));
                                int sk = rowSheets[i].wallNo;
                                if (antetAltY.ContainsKey(sk))
                                    antetAltY[sk] += dy;
                            }
                        }
                        try
                        {
                            // 1:25'te ara/yan yarı çizilir → 2× scale sonrası hedef cm (25 / 50).
                            double yanPad = KolonDuseyOlcuCizimCm(KolonDuseyKatAntetYanBoslukCm);
                            double antetAra = KolonDuseyOlcuCizimCm(KolonDuseyKatAntetAraCm);
                            double pad = PerdeGorunusAntetPadCm;
                            double g = PerdeGorunusAntetGapCm;
                            double altPay = KolonDuseyOlcuCizimCm(KolonDuseyKatAntetAltBoslukCm);
                            double availH = KolonDuseyOlcuCizimCm(KapamaSheetViewHeightCm - 2.0 * KapamaAntetIcPayCm);
                            // İç antet kolon tablosu (isim/ebat/adet): yerleşim payı ve çizim aynı veriden.
                            _kolonDuseyAntetEbat = ebatBySheet;
                            _kolonDuseyAntetAdet = toplamAdetBySheet;
                            // Kesit takımı: açılımın yanına (yakın, antet yazılarının dışında) ya da üstüne.
                            if (takimBySheet.Count > 0)
                                ArrangeKolonDuseyKesitTakimlari(tr, rowSheets, antetAltY, takimBySheet, isimler,
                                    yanPad, antetAra, pad, g, altPay, availH);
                            // İç antet ölçüleri de kapsasın (kesit/açılım ölçüleri çerçeveden taşmasın).
                            for (int si = 0; si < rowSheets.Count; si++)
                            {
                                var envO = KolonDuseySayfaKapsamOlculu(tr, rowSheets[si].wallNo);
                                if (envO != null && envO.Width > 1.0 && envO.Height > 1.0)
                                    rowSheets[si] = (rowSheets[si].wallNo, envO);
                            }
                            double SheetBot(int sk, Envelope e) =>
                                antetAltY.TryGetValue(sk, out double yaB) ? yaB - altPay : e.MinY - pad;
                            double frameBot = rowSheets.Min(c => SheetBot(c.wallNo, c.env));

                            // Ana antet SheetView iç yüksekliğine sığan satırlar, en dar genişlik; satır
                            // yükseklikleri ayrı (kısa antetler aynı satırda — büyük boşluk kalmasın).
                            var ordered = rowSheets.OrderBy(c => c.env.MinX).ToList();
                            var widths = new List<double>(ordered.Count);
                            var heights = new List<double>(ordered.Count);
                            foreach (var o in ordered)
                            {
                                PerdeGorunusAntetX(o.env, out _, out _, out double oL0, out double oR0, yanPad);
                                widths.Add(oR0 - oL0);
                                // Yükseklik ortak satır tabanından (frameBot) ölçülür: tabanı farklı antetler
                                // aynı sıraya düşse de sıra yüksekliği ana antet iç yüksekliğini aşmaz.
                                heights.Add(o.env.MaxY + pad + g - frameBot
                                    + KolonDuseyAntetIsimPayi(isimler, o.wallNo, o.env, yanPad, pad, g));
                            }
                            List<List<int>> subRows = PackKolonDuseyAntetRows(widths, heights, availH, antetAra, out _);

                            if (!firstRowAntetOuterL.HasValue && ordered.Count > 0)
                            {
                                PerdeGorunusAntetX(ordered[0].env, out _, out _, out double oLFirst, out _, yanPad);
                                firstRowAntetOuterL = oLFirst;
                            }
                            double baseX = firstRowAntetOuterL ?? insertLl.X;
                            int nSub = subRows.Count;
                            // Satır yükseklikleri ayrı; KAPAMADETAY gibi toplamda SheetView iç yüksekliğini
                            // doldurur (artan yükseklik satırlara eşit bölünür). Satır tabanı = en alt antet tabanı.
                            var rowBot = new double[nSub];
                            var rowHFill = new double[nSub];
                            double sumRowH = 0.0;
                            for (int r = 0; r < nSub; r++)
                            {
                                double rb = double.MaxValue, rt = double.MinValue;
                                foreach (int i in subRows[r])
                                {
                                    double sb = SheetBot(ordered[i].wallNo, ordered[i].env);
                                    rb = Math.Min(rb, sb);
                                    rt = Math.Max(rt, frameBot + heights[i]);
                                }
                                rowBot[r] = rb;
                                rowHFill[r] = rt - rb;
                                sumRowH += rowHFill[r];
                            }
                            double extraH = availH - sumRowH - (nSub - 1) * antetAra;
                            if (extraH > 0.05)
                                for (int r = 0; r < nSub; r++) rowHFill[r] += extraH / nSub;
                            // Alt satır mevcut tabanda, üsttekiler yukarı.
                            var rowY0 = new double[nSub];
                            rowY0[nSub - 1] = frameBot;
                            for (int r = nSub - 2; r >= 0; r--)
                                rowY0[r] = rowY0[r + 1] + rowHFill[r + 1] + antetAra;
                            // Her sıra en geniş sıraya tamamlanır; fazla genişlik sıradaki antetlere eşit bölünür.
                            var rowNaturalW = new double[nSub];
                            for (int r = 0; r < nSub; r++)
                            {
                                double wr = 0.0;
                                for (int k = 0; k < subRows[r].Count; k++)
                                    wr += widths[subRows[r][k]] + (k > 0 ? antetAra : 0.0);
                                rowNaturalW[r] = wr;
                            }
                            double maxRowW = rowNaturalW.Length > 0 ? rowNaturalW.Max() : 0.0;
                            double katX0 = baseX, katX1 = baseX + maxRowW;
                            double katY0 = frameBot;
                            double katY1 = rowY0[0] + rowHFill[0];
                            for (int r = 0; r < nSub; r++)
                            {
                                // İlk sıra en üstte; alt sıra mevcut satır tabanında.
                                double dyRow = rowY0[r] - rowBot[r];
                                var subSheets = new List<(int wallNo, Envelope env)>();
                                var subAltY = new Dictionary<int, double>();
                                var subFrameX = new Dictionary<int, (double ox0, double ox1)>();
                                double addEach = Math.Max(0.0, maxRowW - rowNaturalW[r]) / subRows[r].Count;
                                double x = baseX;
                                foreach (int i in subRows[r])
                                {
                                    var o = ordered[i];
                                    double ox0 = x;
                                    double ox1 = x + widths[i] + addEach;
                                    var e = o.env;
                                    double dx = 0.5 * (ox0 + ox1) - 0.5 * (e.MinX + e.MaxX);
                                    ShiftKolon50Sheet(tr, o.wallNo, dx, dyRow);
                                    subSheets.Add((o.wallNo,
                                        new Envelope(e.MinX + dx, e.MaxX + dx, e.MinY + dyRow, e.MaxY + dyRow)));
                                    subFrameX[o.wallNo] = (ox0, ox1);
                                    if (antetAltY.TryGetValue(o.wallNo, out double ya))
                                        subAltY[o.wallNo] = ya + dyRow;
                                    x = ox1 + antetAra;
                                }
                                DrawPerdeGorunusAntetFrames(
                                    tr, btr, subSheets, isimler, olcek25 ? "OLCEK: 1/25" : "OLCEK: 1/50",
                                    subAltY, yanPad, katAdSay, r == 0 ? filizNotYazi : null, toplamAdetBySheet,
                                    ortakDisUstY: rowY0[r] + rowHFill[r],
                                    disXBySheet: subFrameX);
                                sheets.AddRange(subSheets);
                            }
                            katFrameBox = (katX0, katY0, katX1, katY1);
                            yRow = yRow + (katY1 - katY0) + antetAra;
                            nGrp += groupListFi.Count;
                        }
                        catch (System.Exception exAntetKat)
                        {
                            ed?.WriteMessage("\nKOLONDUSEY2: kat anteti atlandi ({0}).", exAntetKat.Message);
                            sheets.AddRange(rowSheets);
                            yRow += 400.0;
                            nGrp += groupListFi.Count;
                        }
                        _kolonDuseyAntetEbat = null;
                        _kolonDuseyAntetAdet = null;
                        var rowIds = new List<ObjectId>();
                        foreach (ObjectId idR in btr)
                        {
                            if (!idR.IsNull && !beforeKatRow.Contains(idR)) rowIds.Add(idR);
                        }
                        if (rowIds.Count > 0 && katFrameBox.HasValue)
                            katRowPafta.Add((rowIds, katAdSay, katFrameBox.Value));
                    }
                }
                else
                {
                    foreach (var kv in groupList)
                    {
                        try
                        {
                            int sheetKey = kv.Value[0].ColumnNo;
                            if (sheetKey <= 0) sheetKey = 100000 + nGrp + nSkip + 1;
                            var before = SnapshotKolon50BtrIds(btr);
                            double w = DrawOneKolonDuseyGroup(tr, btr, db, kv.Value, new Point3d(xCursor, insertLl.Y, 0), s);
                            if (!IsFiniteCoord(w) || w < 1.0) w = 80.0;
                            RememberKolon50SheetEntities(btr, sheetKey, before);
                            var env = EnvelopeFromKolonDuseySheetIds(tr, sheetKey);
                            if (env == null || env.Width < 1.0 || env.Height < 1.0)
                                env = new Envelope(xCursor, xCursor + w, insertLl.Y, insertLl.Y + 300.0);
                            sheets.Add((sheetKey, env));
                            isimler[sheetKey] = FormatAntetBenzerIsimleri(kv.Value.Select(c => c.ColumnNo));
                            xCursor += w + 200.0 * s;
                            nGrp++;
                        }
                        catch (System.Exception ex)
                        {
                            nSkip++;
                            int no = kv.Value.Count > 0 ? kv.Value[0].ColumnNo : 0;
                            ed?.WriteMessage("\nKOLONDUSEY: S{0} grubu atlandi ({1}).", no, ex.Message);
                            xCursor += 400.0 * s;
                        }
                    }
                }
                if (sheets.Count > 0)
                {
                    try
                    {
                        if (!katKatCiz)
                        {
                            var spaced = SpacePerdeGorunusSheetsToAntetGap(tr, btr, sheets);
                            DrawPerdeGorunusAntetFrames(tr, btr, spaced, isimler, olcek25 ? "OLCEK: 1/25" : "OLCEK: 1/50");
                        }
                    }
                    catch (System.Exception exAntet)
                    {
                        ed?.WriteMessage("\nKOLONDUSEY: antet atlandi ({0}).", exAntet.Message);
                    }
                    if (olcek25)
                    {
                        if (drawingFloorIndexes != null)
                            ed?.WriteMessage("\nAPLIKASYON/DUSEY: 1/25 olcekleme basliyor.");
                        try { ApplyKolonDuseyOlcek25(tr, db, btr, insertLl, beforeAll); }
                        catch (System.Exception ex25)
                        {
                            ed?.WriteMessage("\nKOLONDUSEY25 olcek uygulanamadi ({0}).", ex25.Message);
                        }
                    }
                    if (katKatCiz && katRowPafta.Count > 0)
                    {
                        if (drawingFloorIndexes != null)
                            ed?.WriteMessage("\nAPLIKASYON/DUSEY: ana antet olusturuluyor.");
                        try { PlaceKolonDusey2KatlarInAnaAntet(tr, btr, katRowPafta, insertLl, olcek25 ? 2.0 : 1.0, st4SourcePath, ed,
                            applicationIntegration: drawingFloorIndexes != null); }
                        catch (System.Exception exPafta)
                        {
                            ed?.WriteMessage("\nKOLONDUSEY2: ana antet paftalama atlandi ({0}).", exPafta.Message);
                        }
                    }
                }
                if (katKatCiz)
                {
                    if (benzerKatBirlestir)
                        ed?.WriteMessage("\nKOLONDUSEY: {0} benzer kolon grubu, benzer katlar birlestirildi (1/{1}, GPR etriye TS500/TBDY2018).", nGrp, olcek25 ? 25 : 50);
                    else
                        ed?.WriteMessage("\nKOLONDUSEY: {0} benzer kolon grubu, katlar ayri (1/{1}, GPR etriye TS500/TBDY2018).", nGrp, olcek25 ? 25 : 50);
                }
                else
                    ed?.WriteMessage("\nKOLONDUSEY: {0} benzer kolon grubu (1/{1}, GPR etriye TS500/TBDY2018).", nGrp, olcek25 ? 25 : 50);
                if (nSkip > 0)
                    ed?.WriteMessage(" {0} grup atlandi.", nSkip);
                return nGrp > 0;
            }
            finally
            {
                _ntsDrawFactory = null;
                _kolonDuseyGpr = null;
                _kolonDuseyGprHcr = null;
                _kolonDuseyGprSarilmaKol = null;
                _kolon50SheetEntityIds = null;
                _kolonDuseyAntetEbat = null;
                _kolonDuseyAntetAdet = null;
                _kolonDuseyTakimCapture = null;
                _kolonDuseyOlcek25 = false;
                _kolonDuseyBenzerKatSayisi = 0;
                _kolonDuseyBenzerKatDzCm = null;
            }
        }

        /// <summary>Benzer kolon sayısı ≥2 ise L= etiketinin önüne 2x / 3x.</summary>
        private string WithGrupKolonCarpani(string tag)
        {
            int nCol = _kolonDuseyGrupColNos != null ? _kolonDuseyGrupColNos.Length : 0;
            int nKat = _kolonDuseyBenzerKatSayisi > 1 ? _kolonDuseyBenzerKatSayisi : 1;
            if (string.IsNullOrEmpty(tag)) return tag;
            if (nKat > 1 && nCol > 1)
                return nKat.ToString(CultureInfo.InvariantCulture) + "x"
                    + nCol.ToString(CultureInfo.InvariantCulture) + "x" + tag;
            if (nKat > 1)
                return nKat.ToString(CultureInfo.InvariantCulture) + "x" + tag;
            if (nCol > 1)
                return nCol.ToString(CultureInfo.InvariantCulture) + "x" + tag;
            return tag;
        }

        /// <summary>
        /// KOLONDUSEY2: her benzer kat satırı (IC antetleriyle) ayrı ana antet içinde; antetler yan yana, Out'lar arası 50 cm.
        /// Yerleşim KAPAMADETAY gibi: ilk SheetViewOut sol-alt = insert + (50, 0); içerik SheetView iç çizgisine 25 cm pay.
        /// Ölçekleme (1:25) sonrası çağrılır; ana antet ölçeklenmez.
        /// </summary>
        private void PlaceKolonDusey2KatlarInAnaAntet(
            Transaction tr,
            BlockTableRecord btr,
            List<(List<ObjectId> ids, string katAd, (double x0, double y0, double x1, double y1) box)> katlar,
            Point3d insertLl,
            double olcekCarpan,
            string st4SourcePath,
            Editor ed,
            bool applicationIntegration = false)
        {
            if (tr == null || btr == null || katlar == null || katlar.Count == 0) return;
            if (!TryGetEmbeddedAntetSheetViewOutOffsets(out double outDx, out double outDy, ed))
            {
                outDx = 0.0;
                outDy = AntetDxfSheetViewOutYmin - AntetDxfSheetViewYmin;
            }
            double pay = KapamaAntetIcPayCm;
            double outLeft = insertLl.X + AntetYerlesimSheetViewOutSolPayCm;
            double outBottom = insertLl.Y;
            const double anaAntetAraCm = 50.0;

            foreach (var kat in katlar)
            {
                // IC antet çerçeve kutusu (ölçek öncesi) → ölçek sonrası; ölçü (Dimension) extents güvenilmez.
                double minX = insertLl.X + olcekCarpan * (kat.box.x0 - insertLl.X);
                double maxX = insertLl.X + olcekCarpan * (kat.box.x1 - insertLl.X);
                double minY = insertLl.Y + olcekCarpan * (kat.box.y0 - insertLl.Y);
                double maxY = insertLl.Y + olcekCarpan * (kat.box.y1 - insertLl.Y);
                if (maxX - minX < 10.0 || maxY - minY < 10.0) continue;

                double sheetViewLeft = outLeft - outDx;
                double sheetViewBottom = outBottom - outDy;
                double dx = sheetViewLeft + pay - minX;
                double dy = sheetViewBottom + pay - minY;
                if (Math.Abs(dx) >= 0.05 || Math.Abs(dy) >= 0.05)
                {
                    var disp = Matrix3d.Displacement(new Vector3d(dx, dy, 0));
                    foreach (ObjectId id in kat.ids)
                    {
                        if (id.IsNull || id.IsErased) continue;
                        Entity ent;
                        try { ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity; }
                        catch { continue; }
                        try { ent?.TransformBy(disp); } catch { }
                    }
                    minX += dx; maxX += dx; minY += dy; maxY += dy;
                }

                string baslik = string.IsNullOrWhiteSpace(kat.katAd)
                    ? "KOLON DETAYLARI"
                    : kat.katAd.Trim() + " KOLON DETAYLARI";
                bool ok = TryDrawAntetFromEmbeddedTemplate(
                    tr, btr,
                    minX, minY, maxY + pay,
                    sheetViewLeft, sheetViewBottom, maxX + pay,
                    st4SourcePath, ed,
                    baslik, null,
                    out double placedLeft, out double outRight, out double placedTop,
                    antetScaleTextOverride: applicationIntegration
                        ? (olcekCarpan > 1.5 ? "OLCEK: 1/25" : "OLCEK: 1/50") : null);
                if (ok && applicationIntegration)
                {
                    var bounds = new Extents3d(new Point3d(placedLeft, outBottom, 0),
                        new Point3d(outRight, placedTop, 0));
                    if (_kolonDuseyLastMainAntetBounds.HasValue)
                    {
                        var combined = _kolonDuseyLastMainAntetBounds.Value;
                        combined.AddExtents(bounds);
                        _kolonDuseyLastMainAntetBounds = combined;
                    }
                    else _kolonDuseyLastMainAntetBounds = bounds;
                }
                if (!ok)
                    outRight = maxX + pay + outDx;
                outLeft = outRight + anaAntetAraCm;
            }
        }

        /// <summary>1:25: çizimi 2× scale, yazı kutusu yüksekliğini yarıya indir; ölçü DIMLFAC 0.5, Arrow size 3, DIMSCALE 1.</summary>
        private void ApplyKolonDuseyOlcek25(
            Transaction tr,
            Database db,
            BlockTableRecord btr,
            Point3d insertLl,
            BtrIdSnapshot beforeAll)
        {
            if (tr == null || db == null || btr == null || beforeAll == null) return;
            var ids = new List<ObjectId>();
            foreach (ObjectId id in btr)
            {
                if (id.IsNull || beforeAll.Contains(id)) continue;
                ids.Add(id);
            }
            if (ids.Count == 0) return;

            var dimTxtBefore = new Dictionary<ObjectId, double>();
            var dimStyleBefore = new Dictionary<ObjectId, ObjectId>();
            var dimIds = new List<ObjectId>();
            foreach (ObjectId id in ids)
            {
                if (id.IsNull || id.IsErased) continue;
                Entity ent;
                try { ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity; }
                catch { continue; }
                if (ent == null) continue;
                if (ent is Autodesk.AutoCAD.DatabaseServices.Dimension dim)
                {
                    dimIds.Add(id);
                    try { dimTxtBefore[id] = dim.Dimtxt; } catch { }
                    try { dimStyleBefore[id] = dim.DimensionStyle; } catch { }
                }
            }

            // Stil tablosunu entity ForWrite olmadan doldur (aynı anda ikisi AutoCAD göçü).
            var dimStyleMap = new Dictionary<ObjectId, ObjectId>();
            foreach (ObjectId id in dimIds)
            {
                dimStyleBefore.TryGetValue(id, out ObjectId srcDimSt);
                double origTxt = 10.0;
                if (dimTxtBefore.TryGetValue(id, out double recTxt) && recTxt > 0.05)
                    origTxt = recTxt;
                MapDimStyleTo25(tr, db, srcDimSt, origTxt, dimStyleMap);
            }
            ForceKolonDusey25DimStyleArrows(tr, db);

            var xf = Matrix3d.Scaling(2.0, insertLl);
            foreach (ObjectId id in ids)
            {
                if (id.IsNull || id.IsErased) continue;
                Entity ent;
                try { ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity; }
                catch { continue; }
                if (ent == null) continue;
                try { ent.TransformBy(xf); } catch { }
            }

            ObjectId yaziBeykent = GetOrCreateYaziBeykentTextStyle(tr, db);
            foreach (ObjectId id in ids)
            {
                if (id.IsNull || id.IsErased) continue;
                Entity ent;
                try { ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity; }
                catch { continue; }
                if (ent == null) continue;
                if (ent is DBText dbt)
                {
                    try { if (dbt.Height > 0.05) dbt.Height *= 0.5; } catch { }
                    if (!yaziBeykent.IsNull) try { dbt.TextStyleId = yaziBeykent; } catch { }
                }
                else if (ent is MText mt)
                {
                    try { if (mt.TextHeight > 0.05) mt.TextHeight *= 0.5; } catch { }
                    if (!yaziBeykent.IsNull) try { mt.TextStyleId = yaziBeykent; } catch { }
                }
                else if (ent is Autodesk.AutoCAD.DatabaseServices.Dimension dim)
                {
                    double origTxt = 10.0;
                    if (dimTxtBefore.TryGetValue(id, out double recTxt) && recTxt > 0.05)
                        origTxt = recTxt;
                    ObjectId srcDimSt = ObjectId.Null;
                    dimStyleBefore.TryGetValue(id, out srcDimSt);
                    ObjectId dim25 = ObjectId.Null;
                    if (srcDimSt.IsNull || dimStyleMap == null || !dimStyleMap.TryGetValue(srcDimSt, out dim25))
                        dim25 = MapDimStyleTo25(tr, db, srcDimSt, origTxt, dimStyleMap);
                    if (!dim25.IsNull)
                    {
                        try { dim.DimensionStyle = dim25; } catch { }
                    }
                    try { dim.Dimlfac = 0.5; } catch { }
                    try { dim.Dimscale = 1.0; } catch { }
                    try { dim.Dimtxt = origTxt; } catch { }
                    try { dim.Dimasz = OlcuDimArrowTickSizeCm; } catch { }
                    try { dim.Dimtsz = OlcuDimArrowTickSizeCm; } catch { }
                    ApplyOlcuDimPrecisionToEntity(dim);
                }
            }
        }

        private Envelope EnvelopeFromKolonDuseySheetIds(Transaction tr, int sheetKey)
        {
            if (tr == null || _kolon50SheetEntityIds == null) return null;
            if (!_kolon50SheetEntityIds.TryGetValue(sheetKey, out var ids) || ids == null || ids.Count == 0)
                return null;
            Envelope env = null;
            for (int i = 0; i < ids.Count; i++)
            {
                var id = ids[i];
                if (id.IsNull || id.IsErased) continue;
                try
                {
                    var ent = tr.GetObject(id, OpenMode.ForRead, false) as Entity;
                    if (ent == null) continue;
                    if (ent is Autodesk.AutoCAD.DatabaseServices.Dimension)
                        continue;
                    var ext = ent.GeometricExtents;
                    if (!IsFinitePoint(ext.MinPoint) || !IsFinitePoint(ext.MaxPoint)) continue;
                    if (env == null)
                    {
                        env = new Envelope(ext.MinPoint.X, ext.MaxPoint.X, ext.MinPoint.Y, ext.MaxPoint.Y);
                    }
                    else
                    {
                        env.ExpandToInclude(ext.MinPoint.X, ext.MinPoint.Y);
                        env.ExpandToInclude(ext.MaxPoint.X, ext.MaxPoint.Y);
                    }
                }
                catch { }
            }
            return env;
        }

        private void ShiftKolon50Sheet(Transaction tr, int sheetKey, double dx, double dy)
        {
            if (tr == null || (Math.Abs(dx) < 0.05 && Math.Abs(dy) < 0.05)) return;
            if (_kolon50SheetEntityIds == null) return;
            if (!_kolon50SheetEntityIds.TryGetValue(sheetKey, out var ids) || ids == null) return;
            var disp = Matrix3d.Displacement(new Vector3d(dx, dy, 0));
            foreach (ObjectId id in ids)
            {
                if (id.IsNull || id.IsErased) continue;
                Entity ent;
                try { ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity; }
                catch { continue; }
                if (ent == null) continue;
                try { ent.TransformBy(disp); } catch { }
            }
        }

        /// <summary>Anlık görüntüden sonra eklenen entity'leri yatayda kaydırır (kol görünüşü hizalama).</summary>
        private static void ShiftKolonDuseyYeniEntities(
            Transaction tr, BlockTableRecord btr, BtrIdSnapshot before, double dx)
        {
            if (tr == null || btr == null || before == null || Math.Abs(dx) < 0.05) return;
            var disp = Matrix3d.Displacement(new Vector3d(dx, 0, 0));
            foreach (ObjectId id in btr)
            {
                if (id.IsNull || id.IsErased || before.Contains(id)) continue;
                Entity ent;
                try { ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity; }
                catch { continue; }
                if (ent == null) continue;
                try { ent.TransformBy(disp); } catch { }
            }
        }

        /// <summary>
        /// Kolon altı temel/temel hatılı durumu imzası (cm): F=temel yüksekliği, H=radye temel temel
        /// hatılı yüksekliği (0 = yok). Temel hatılı olan/olmayan kolonlar (veya perde başlıkları)
        /// çizimde farklıdır (TEMEL / TEMEL HATILI etiketi, kotlar, ölçü zinciri) — benzer gruba
        /// girmesinler diye imzaya girer. "Bağ kirişi" (Tie beams dışı) buraya girmez.
        /// </summary>
        private string KolonDuseyTemelHatilImza(int colNo)
        {
            if (_model?.Floors == null || _model.Floors.Count == 0) return "";
            // Kirişe oturan kolon temele inmez; kiriş yüksekliği/kotu çizimi belirler.
            if (TryKolonDuseyOturduguKiris(FindKolonByNo(colNo), out double kzb, out double kzt))
                return string.Format(CultureInfo.InvariantCulture, "K{0:0}@{1:0}",
                    Math.Round(kzt - kzb), Math.Round(kzt));
            var fond = GetColumnFoundationHeights(_model.Floors[0]);
            if (fond == null || !fond.TryGetValue(colNo, out var fh)) return "";
            double t = fh.temelCm.HasValue ? fh.temelCm.Value : 0.0;
            double h = 0.0;
            var radyeHatil = GetColumnRadyeTemelHatiliHeights(_model.Floors[0]);
            if (radyeHatil != null && radyeHatil.TryGetValue(colNo, out var hh) && hh.HasValue)
                h = hh.Value;
            return string.Format(CultureInfo.InvariantCulture, "F{0:0}H{1:0}",
                Math.Round(t), Math.Round(h));
        }

        /// <summary>«Yalnız etriyesi farklı kolonları tiple»: (kolon, kat) → net yükseklik ve çizilen etriye aralıkları.</summary>
        private readonly Dictionary<(int colNo, int fi), (double net, int sMid, int sSik)> _kolonDuseyEtriyeOlcu =
            new Dictionary<(int colNo, int fi), (double net, int sMid, int sSik)>();
        private int _sonDonatiImzaSMid, _sonDonatiImzaSSik;
        /// <summary>Poligon As koruması denemesinde As tamamlama alt sınırı (cm²; 0 = yalnız GPR).</summary>
        private double _poligonAsEnAzCm2;
        /// <summary>Grup çiziminde temel alınacak kolon (null = en küçük numara).</summary>
        private ColumnAxisInfo _kolonDuseyTemsilciOverride;

        private static double KolonDuseyNetImzaCm(string imza)
        {
            if (string.IsNullOrEmpty(imza) || imza[0] != 'n') return 0.0;
            return double.TryParse(imza.Substring(1), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;
        }

        private int KolonDuseyBoyunaCapMm(int floorIndex, int colNo)
        {
            int dia = 14;
            if (_kolonDuseyGpr != null && _model?.Floors != null
                && KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donati, out _))
            {
                KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                if (d >= 6) dia = d;
            }
            return dia;
        }

        /// <summary>
        /// «Yalnız etriyesi farklı kolonları tiple»: boyuna donatısı aynı kolonlar (gevşek imza) arasında
        /// emniyetli alt gruplar. Temsilci, üyelerin hepsinden daha kısa ya da eşit net yükseklikli
        /// (daha uzun kiriş/birleşim bölgesi) ve sıklaştırma/orta aralığı daha küçük ya da eşit olandır;
        /// yani her üyeden en az onun kadar sık etriyelidir. Temsilci listenin başına konur.
        /// </summary>
        private List<List<ColumnAxisInfo>> KolonDuseyEtriyeEmniyetliGruplar(List<ColumnAxisInfo> cols, int fi)
        {
            var sonuc = new List<List<ColumnAxisInfo>>();
            if (cols == null || cols.Count == 0) return sonuc;
            (double net, int sMid, int sSik) Olcu(ColumnAxisInfo c)
                => _kolonDuseyEtriyeOlcu.TryGetValue((c.ColumnNo, fi), out var o) ? o : (double.NaN, 0, 0);
            var kalan = cols.OrderBy(c => Olcu(c).net).ThenBy(c => Olcu(c).sSik).ThenBy(c => Olcu(c).sMid)
                .ThenBy(c => c.ColumnNo).ToList();
            while (kalan.Count > 0)
            {
                var r = kalan[0];
                var or = Olcu(r);
                var grp = new List<ColumnAxisInfo> { r };
                for (int k = kalan.Count - 1; k >= 1; k--)
                {
                    var om = Olcu(kalan[k]);
                    bool olcuVar = !double.IsNaN(or.net) && !double.IsNaN(om.net) && or.sMid > 0 && om.sMid > 0;
                    if (olcuVar && or.net <= om.net + 0.5 && or.sMid <= om.sMid && or.sSik <= om.sSik)
                    {
                        grp.Add(kalan[k]);
                        kalan.RemoveAt(k);
                    }
                }
                kalan.RemoveAt(0);
                sonuc.Add(grp);
            }
            return sonuc;
        }

        private string BuildKolonDuseyGroupSignature(ColumnAxisInfo col)
        {
            var sb = new StringBuilder();
            // Temel hatılı: çizimi değiştirdiği için imzanın başına eklenir (kolon bazında).
            string temelHatil = KolonDuseyTemelHatilImza(col.ColumnNo);
            if (!string.IsNullOrEmpty(temelHatil))
                sb.Append(temelHatil).Append(';');
            bool any = false;
            var chain = BuildKolonDuseyFloorChain(col);
            var colNoByFi = new Dictionary<int, int>();
            for (int i = 0; i < chain.Count; i++)
                colNoByFi[chain[i].fi] = chain[i].colNo;
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                var floor = _model.Floors[fi];
                if (!colNoByFi.TryGetValue(fi, out int effNo))
                {
                    sb.Append("-;");
                    continue;
                }
                var effCol = FindKolonByNo(effNo) ?? col;
                any = true;
                var dims = GetColumnDimensionsForFloor(floor);
                var extra = GetColumnTableExtraData(floor);
                double w = 0, h = 0, alt = 0, yuk = 0;
                if (dims != null && dims.TryGetValue(effNo, out var d) && d.columnType != 3)
                {
                    w = d.W;
                    h = d.H;
                }
                if (extra != null && extra.TryGetValue(effNo, out var ex))
                {
                    alt = ex.altKotCm;
                    yuk = ex.yukseklikCm;
                }
                if (effCol.ColumnType == 3)
                {
                    int posId = ResolvePolygonPositionSectionId(floor.FloorNo, effNo);
                    Geometry localPoly = posId > 0 ? TryPolygonSectionLocalGeometry(posId) : null;
                    if (localPoly != null && !localPoly.IsEmpty)
                    {
                        try { sb.Append(CanonicalPoligonKolonTipImza(localPoly)); }
                        catch
                        {
                            var e3 = localPoly.EnvelopeInternal;
                            sb.AppendFormat(CultureInfo.InvariantCulture, "T{0:0}x{1:0}",
                                Math.Round(Math.Max(e3.Width, e3.Height)),
                                Math.Round(Math.Min(e3.Width, e3.Height)));
                        }
                    }
                    else
                        sb.Append("P3");
                    sb.AppendFormat(CultureInfo.InvariantCulture, ":{0:0}:{1:0};",
                        Math.Round(alt / 5.0) * 5.0, Math.Round(yuk / 5.0) * 5.0);
                    continue;
                }
                var gfPoly = _ntsDrawFactory;
                Geometry poly = gfPoly != null ? GetColumnPolygonForTable(floor, effCol, 0, 0, gfPoly) : null;
                if (poly != null && !poly.IsEmpty && IsKolonKesitPoligonKesit(poly, poly.EnvelopeInternal))
                {
                    try
                    {
                        sb.Append(CanonicalPoligonKolonImza(poly));
                    }
                    catch
                    {
                        sb.AppendFormat(CultureInfo.InvariantCulture, "P{0:0.0}x{1:0.0}",
                            QuantizePoligonCm(poly.EnvelopeInternal.Width),
                            QuantizePoligonCm(poly.EnvelopeInternal.Height));
                    }
                    sb.AppendFormat(CultureInfo.InvariantCulture, ":{0:0.0}:{1:0.0};", alt, yuk);
                    continue;
                }
                double longCm = Math.Max(w, h);
                double shortCm = Math.Min(w, h);
                if ((longCm < 1.0 || shortCm < 1.0) && poly != null && !poly.IsEmpty)
                {
                    var pe = poly.EnvelopeInternal;
                    longCm = Math.Max(pe.Width, pe.Height);
                    shortCm = Math.Min(pe.Width, pe.Height);
                }
                string kirisImza = IsDepremPerdeBoyOrani(longCm, shortCm)
                    ? ""
                    : BuildKolonKatSapKirisImza(floor, effCol, poly);
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0:0}/{1:0}:{2:0}:{3:0}:k{4};", w, h, alt, yuk, kirisImza);
            }
            return any ? sb.ToString() : "";
        }

        /// <summary>
        /// KOLONDUSEY2 kat benzeri (paftadaki tip): kesit en/boy (30/60 = 60/30),
        /// kenar kiriş yüksekliği, kat kotları, düşey donatı adet/çap/yerleşim/boy,
        /// görünüş etriye yerleşim-çap-adet, kesit içi donatı, kesit altı etriye kutuları.
        /// <paramref name="forKatTip"/> true ise mutlak kot yerine kat yüksekliği yazılır
        /// (aynı kolon düzenindeki katları birleştirmek için).
        /// </summary>
        private string KolonDuseyKatBenzerImza(ColumnAxisInfo col, int floorIndex, bool forKatTip = false,
            bool etriyeGevsek = false)
        {
            if (col == null || _model?.Floors == null
                || floorIndex < 0 || floorIndex >= _model.Floors.Count)
                return "";
            var floor = _model.Floors[floorIndex];
            ColumnAxisInfo effCol = col;
            if (!HasColumnOnFloor(floor, col))
            {
                // Kesit-içi isim değişimi: kök yoksa zincirdeki etkin kolon.
                var map = BuildKolonDuseyFloorColMap(col);
                if (!map.TryGetValue(floorIndex, out int effNo) || effNo < 1)
                    return "";
                effCol = FindKolonByNo(effNo);
                if (effCol == null || !HasColumnOnFloor(floor, effCol)) return "";
            }
            var gfPoly = _ntsDrawFactory;
            Geometry poly = gfPoly != null ? GetColumnPolygonForTable(floor, effCol, 0, 0, gfPoly) : null;
            // Poligon kolonda kenar kirişler plandaki konuma göre değişir (aynı U/Π kesit,
            // farklı akslarda farklı kiriş bağlanır). Tip kararı kesit geometrisi + donatı
            // üzerinden verilsin diye poligon kolonlarda kiriş yüksekliği imzaya girmez.
            bool poligonKesit = effCol.ColumnType == 3
                || (poly != null && !poly.IsEmpty && IsKolonKesitPoligonKesit(poly, poly.EnvelopeInternal));
            double polyLong = 0, polyShort = 0;
            if (poly != null && !poly.IsEmpty)
            {
                var pe0 = poly.EnvelopeInternal;
                polyLong = Math.Max(pe0.Width, pe0.Height);
                polyShort = Math.Min(pe0.Width, pe0.Height);
            }
            bool isPerde = !poligonKesit && IsDepremPerdeBoyOrani(polyLong, polyShort);
            // «Yalnız etriyesi farklı kolonları tiple»: yalnız normal kolonda (perde / poligon hariç).
            bool gevsek = etriyeGevsek && !forKatTip && !poligonKesit && !isPerde;
            string kirisH = "";
            // Deprem perdesinde kenar sap kirişleri imzaya girmez (kirişH gibi).
            if (!poligonKesit && !isPerde && !gevsek)
                kirisH = KolonDuseyKatKenarKirisYukseklikImza(floor, effCol, poly);
            // Kat tipi: mutlak kot katları ayırır; yükseklik aynıysa tip olabilir.
            string kotImza = forKatTip
                ? KolonDuseyKatYukseklikImza(floor, effCol)
                : KolonDuseyKatKotImza(floor, effCol);
            // Kat tipi: alt/üst kat donatısı (filiz) imzaya girmez; yalnız boy farkı notla yazılır.
            string donatiImza = KolonDuseyKatDonatiImza(
                floorIndex, col, poly, poligonKesit, ignoreFilizKomsu: forKatTip, etriyeAralikYok: gevsek);
            // Bindirme TBDY 7.3.3.1 ile net yüksekliğin orta 1/3'üne oturur: sahanlık/ara kirişi
            // olan kolonun net yüksekliği farklıdır, bindirme ve üst kata çıkan filiz de farklı
            // olur. Üst katın net yüksekliği filiz boyunu belirlediği için çizim imzasına girer;
            // kat tipi birleştirmede (forKatTip) girmez — filiz farkı ayrıca notla yazılır.
            // Aksi halde 3.=4. NORMAL iken üstte 5. NORMAL farklı diye katlar ayrılırdı.
            // Deprem perdesinde net yükseklik imzaya girmez: aks kaçıklığı (ör. S3 −150 / S37 +150)
            // bağ kirişi kesişimini bozup aynı kesit+GPR'li perdeleri yanlış ayırıyordu.
            string netImza = (poligonKesit || isPerde)
                ? ""
                : KolonDuseyKatNetYukseklikImza(floor, effCol, poly);
            string netUstImza = "";
            if (!poligonKesit && !isPerde && !forKatTip)
            {
                var katZinciri = ListKolonDuseyFloorIndexes(col);
                int zi = katZinciri.IndexOf(floorIndex);
                if (zi >= 0 && zi + 1 < katZinciri.Count)
                {
                    int fiUst = katZinciri[zi + 1];
                    var floorUst = _model.Floors[fiUst];
                    var colUst = KdCol(col, fiUst);
                    Geometry polyUst = gfPoly != null
                        ? GetColumnPolygonForTable(floorUst, colUst, 0, 0, gfPoly) : null;
                    string nu = KolonDuseyKatNetYukseklikImza(floorUst, colUst, polyUst);
                    if (!string.IsNullOrEmpty(nu)) netUstImza = "U" + nu;
                }
            }
            if (gevsek)
            {
                // Net yükseklik / üst kat net yüksekliği yalnız etriye bölgelerini ve bindirme yerini
                // belirler. Etriye farkı tiplenir; boyuna donatı düzeni (bu katın bindirme bandı ve üst
                // kata çıkan filiz ucu) birebir aynı olmalı, imzaya onlar girer.
                double netCm = KolonDuseyNetImzaCm(netImza);
                double netUstCm = netUstImza.Length > 1 ? KolonDuseyNetImzaCm(netUstImza.Substring(1)) : 0.0;
                int diaL = KolonDuseyBoyunaCapMm(floorIndex, effCol.ColumnNo);
                double fckB = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
                double fykB = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
                double lapB = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(diaL, fckB, fykB), 30.0));
                var bsb = new StringBuilder("B");
                if (netCm > 1.0)
                {
                    KolonOrtUcdeBindirme(0.0, netCm, lapB, out double b0, out double b1);
                    bsb.Append(Math.Round(b0).ToString(CultureInfo.InvariantCulture)).Append('-')
                        .Append(Math.Round(b1).ToString(CultureInfo.InvariantCulture));
                }
                else bsb.Append('x');
                if (netUstCm > 1.0)
                {
                    KolonOrtUcdeBindirme(0.0, netUstCm, lapB, out _, out double u1);
                    bsb.Append('/').Append(Math.Round(u1).ToString(CultureInfo.InvariantCulture));
                }
                netImza = bsb.ToString();
                netUstImza = "";
                _kolonDuseyEtriyeOlcu[(col.ColumnNo, floorIndex)] =
                    (netCm > 1.0 ? netCm : 1e6, _sonDonatiImzaSMid, _sonDonatiImzaSSik);
            }
            // Kesitte çizilen kol adedi (GPR X/Y kol tamamlaması dahil); uzun kenar boyunca / kısa kenar boyunca.
            string kolImza = "";
            if (!poligonKesit && !isPerde && poly != null && !poly.IsEmpty
                && TryKolonKesitCizilenKolAdet(poly, poly.EnvelopeInternal, floorIndex, effCol.ColumnNo, out int kD, out int kY))
            {
                var pe = poly.EnvelopeInternal;
                bool genislikUzun = pe.Width >= pe.Height;
                int kUzun = genislikUzun ? kD : kY, kKisa = genislikUzun ? kY : kD;
                if (Math.Abs(pe.Width - pe.Height) < 3.0 && kUzun < kKisa) { int t = kUzun; kUzun = kKisa; kKisa = t; }
                kolImza = "K" + kUzun.ToString(CultureInfo.InvariantCulture) + "/" + kKisa.ToString(CultureInfo.InvariantCulture);
            }
            // Temel hatılı yalnız en alt kat görünüşünde çizilir; orada olan/olmayan kolonlar
            // (veya perde başlıkları) benzer gruba girmesin diye imzaya girer.
            string temelHatilImza = "";
            {
                var katZinciriT = ListKolonDuseyFloorIndexes(col);
                if (katZinciriT.Count > 0 && katZinciriT[0] == floorIndex)
                    temelHatilImza = KolonDuseyTemelHatilImza(effCol.ColumnNo);
            }
            string withAll(string core)
            {
                if (!string.IsNullOrEmpty(temelHatilImza)) core += ":" + temelHatilImza;
                if (!string.IsNullOrEmpty(kolImza)) core += ":" + kolImza;
                if (!string.IsNullOrEmpty(kirisH)) core += ":" + kirisH;
                if (!string.IsNullOrEmpty(kotImza)) core += ":" + kotImza;
                if (!string.IsNullOrEmpty(netImza)) core += ":" + netImza;
                if (!string.IsNullOrEmpty(netUstImza)) core += ":" + netUstImza;
                if (!string.IsNullOrEmpty(donatiImza)) core += ":" + donatiImza;
                return core;
            }
            if (effCol.ColumnType == 3)
            {
                int posId = ResolvePolygonPositionSectionId(floor.FloorNo, effCol.ColumnNo);
                Geometry localPoly = posId > 0 ? TryPolygonSectionLocalGeometry(posId) : null;
                if (localPoly != null && !localPoly.IsEmpty)
                {
                    try { return withAll("P3:" + CanonicalPoligonKolonTipImza(localPoly)); }
                    catch
                    {
                        var e3 = localPoly.EnvelopeInternal;
                        return withAll(string.Format(CultureInfo.InvariantCulture, "P3:T{0:0}x{1:0}",
                            Math.Round(Math.Max(e3.Width, e3.Height)),
                            Math.Round(Math.Min(e3.Width, e3.Height))));
                    }
                }
                return withAll("P3");
            }
            var dims = GetColumnDimensionsForFloor(floor);
            double w = 0, h = 0;
            if (dims != null && dims.TryGetValue(effCol.ColumnNo, out var d) && d.columnType != 3)
            {
                w = d.W;
                h = d.H;
            }
            if (poly != null && !poly.IsEmpty && IsKolonKesitPoligonKesit(poly, poly.EnvelopeInternal))
            {
                try { return withAll("P:" + CanonicalPoligonKolonImza(poly)); }
                catch
                {
                    return withAll(string.Format(CultureInfo.InvariantCulture, "P:{0:0.0}x{1:0.0}",
                        QuantizePoligonCm(poly.EnvelopeInternal.Width),
                        QuantizePoligonCm(poly.EnvelopeInternal.Height)));
                }
            }
            double longCm = Math.Max(w, h);
            double shortCm = Math.Min(w, h);
            if ((longCm < 1.0 || shortCm < 1.0) && poly != null && !poly.IsEmpty)
            {
                var pe = poly.EnvelopeInternal;
                longCm = Math.Max(pe.Width, pe.Height);
                shortCm = Math.Min(pe.Width, pe.Height);
            }
            if (IsDepremPerdeBoyOrani(longCm, shortCm))
                return withAll(string.Format(CultureInfo.InvariantCulture, "W{0:0}x{1:0}", longCm, shortCm));
            return withAll(string.Format(CultureInfo.InvariantCulture, "C{0:0}x{1:0}", longCm, shortCm));
        }

        /// <summary>
        /// Kat benzeri: GPR etriye (çap/adet/aralık), düşey donatı yerleşimi,
        /// kesit yüz çubukları, kesit etriye kutu sayısı, görünüş s aralığı,
        /// alt/üst kat donatısı (açılım boyu), HCR.
        /// Poligon kesitte GPR donatı hücresi değil, kesitte çizilen donatılar imzaya girer.
        /// </summary>
        private string KolonDuseyKatDonatiImza(
            int floorIndex, ColumnAxisInfo col, Geometry poly, bool poligonKesit = false,
            bool ignoreFilizKomsu = false, bool etriyeAralikYok = false)
        {
            var sb = new StringBuilder();
            string donati = null, etriye = null;
            int effNo = KdColNo(col, floorIndex);
            var effCol = FindKolonByNo(effNo) ?? col;
            if (_kolonDuseyGpr != null && _model?.Floors != null && effNo > 0)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, effNo, out _, out donati, out etriye);
            string etLab = KolonDonatiTableDrawer.FormatEtriyeForTableDisplay(etriye);
            if (!string.IsNullOrWhiteSpace(etLab))
            {
                sb.Append('e');
                if (etriyeAralikYok)
                {
                    // Etriye aralığı tipi bölmez (en sık etriyeli temsilci seçilir); çap böler.
                    TryParseEtriyeDiaMm(etriye, out int etDia);
                    sb.Append(etDia.ToString(CultureInfo.InvariantCulture));
                }
                else
                    sb.Append(etLab.Replace(" ", ""));
            }
            if (!poligonKesit)
            {
                string dLab = KolonDonatiTableDrawer.FormatDonatiDisplay(donati);
                if (!string.IsNullOrWhiteSpace(dLab))
                {
                    if (sb.Length > 0) sb.Append(':');
                    sb.Append('d');
                    sb.Append(dLab.Replace(" ", ""));
                }
            }
            else
            {
                string pLab = PoligonKatCizilenDonatiImza(floorIndex, effCol);
                if (!string.IsNullOrWhiteSpace(pLab))
                {
                    if (sb.Length > 0) sb.Append(':');
                    sb.Append('D');
                    sb.Append(pLab);
                }
            }

            double longCm = 0, shortCm = 0;
            Geometry gRot = poly;
            bool perde = false;
            if (poly != null && !poly.IsEmpty && effCol != null)
            {
                try
                {
                    var cxy = poly.Centroid;
                    double maj = ResolveKolonMajorAngleDeg(poly, effCol.AngleDeg, cxy.X, cxy.Y);
                    var rot = AffineTransformation.RotationInstance(-maj * Math.PI / 180.0, cxy.X, cxy.Y);
                    gRot = rot.Transform(poly);
                }
                catch { gRot = poly; }
                var e = gRot.EnvelopeInternal;
                longCm = Math.Max(e.Width, e.Height);
                shortCm = Math.Min(e.Width, e.Height);
                perde = IsDepremPerdeBoyOrani(longCm, shortCm);
                GetKolonKesitYuzeyDonatiAdet(gRot, floorIndex, effNo, out int nLong, out int nShort);
                // Poligon kesitte yüz çubuğu adedi GPR hücresinden gelir; çizilen yerleşim
                // yukarıdaki 'D' imzasında zaten var, GPR adedi tipi bölmesin.
                if (!poligonKesit && (nLong > 0 || nShort > 0))
                {
                    if (sb.Length > 0) sb.Append(':');
                    sb.Append('f');
                    sb.Append(nLong.ToString(CultureInfo.InvariantCulture));
                    sb.Append('/');
                    sb.Append(nShort.ToString(CultureInfo.InvariantCulture));
                }
                if (!perde)
                {
                    int nBox = 1;
                    if (KolonKesitIkinciEtriyeKenarYeter(longCm, shortCm)) nBox++;
                    if (KolonKesitIkinciEtriyeKenarYeter(shortCm, longCm)) nBox++;
                    if (sb.Length > 0) sb.Append(':');
                    sb.Append('b');
                    sb.Append(nBox.ToString(CultureInfo.InvariantCulture));
                }
            }

            int diaLong = 14;
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int dMax);
            if (dMax >= 6) diaLong = dMax;
            ParseKolonEtriyeAralikCm(etriye, out double sMid, out double sGprConf, out bool tekGpr);
            double bMin = shortCm > 1.0 ? shortCm : 30.0;
            FormatKolonEtriyeYazisiTbdY(etriye, bMin, diaLong, perde, out bool tekCizim);
            int sMidCm = Math.Max(5, (int)Math.Round(sMid));
            int sSikCm = Math.Max(5, (int)Math.Round(sGprConf));
            if (!perde && !tekCizim)
            {
                double sSik = TbdY2018KolonSarilmaSMaxCm(bMin, diaLong);
                if (!tekGpr) sSik = Math.Min(sSik, sGprConf);
                sSikCm = Math.Max(5, (int)Math.Floor(sSik + 1e-6));
                int s0MaxCm = Math.Max(5, (int)Math.Floor(Math.Min(20.0, bMin * 0.5) + 1e-6));
                if (sMidCm > s0MaxCm) sMidCm = s0MaxCm;
            }
            if (sb.Length > 0) sb.Append(':');
            sb.Append(tekCizim ? 't' : 's');
            _sonDonatiImzaSMid = sMidCm;
            _sonDonatiImzaSSik = tekCizim ? sMidCm : sSikCm;
            if (!etriyeAralikYok)
            {
                sb.Append(sMidCm.ToString(CultureInfo.InvariantCulture));
                if (!tekCizim)
                {
                    sb.Append('/');
                    sb.Append(sSikCm.ToString(CultureInfo.InvariantCulture));
                }
            }

            if (col != null)
            {
                var chain = ListKolonDuseyFloorIndexes(col);
                int i = chain.IndexOf(floorIndex);
                if (sb.Length > 0) sb.Append(':');
                sb.Append(i == 0 ? "t1" : "t0");
                // Üstte kolon bitiyor (kirişe kenetlenme) / kesit değişiyor (1/6 bükme) / aynı kesitle devam (filiz):
                // çizim tamamen farklı, kat tipinde de ayırır.
                string ustDurum = "e0";
                if (i < 0 || i + 1 >= chain.Count) ustDurum = "e1";
                else if (!KolonKatEbatAyni(floorIndex, chain[i + 1], KdColNo(col, floorIndex), KdColNo(col, chain[i + 1])))
                    ustDurum = "e2";
                sb.Append(':');
                sb.Append(ustDurum);
                // Kat tipi benzerliğinde filiz komşu donatısı imzayı bölmez; boy farkı notla yazılır.
                if (!ignoreFilizKomsu)
                {
                    // Alttan kesit değişerek farklı isimli kolondan geliyor (SC-39 ← S1-40):
                    // alttan gelen donatı/filiz düzeni farklıdır, aynı kesitli perdeyle gruplanmaz.
                    // (Çizim haritası önceki gruptan kalmış olabilir; zincir bu kolondan kurulur.)
                    if (i > 0)
                    {
                        var mapAi = BuildKolonDuseyFloorColMap(col);
                        int noAlt = mapAi.TryGetValue(chain[i - 1], out int nA) ? nA : col.ColumnNo;
                        int noBu = mapAi.TryGetValue(floorIndex, out int nB) ? nB : col.ColumnNo;
                        if (noAlt != noBu) sb.Append(":ai");
                    }
                    if (poligonKesit)
                    {
                        if (i > 0)
                            AppendKolonDuseyPoligonDonatiImza(sb, 'L', PoligonKatCizilenDonatiImza(chain[i - 1], KdCol(col, chain[i - 1])));
                        if (i >= 0 && i + 1 < chain.Count)
                            AppendKolonDuseyPoligonDonatiImza(sb, 'U', PoligonKatCizilenDonatiImza(chain[i + 1], KdCol(col, chain[i + 1])));
                    }
                    else
                    {
                        // Alt kat donatısı bu katın açılımına girmez (filiz alt katta çizilir); tipi bölmesin.
                        if (i >= 0 && i + 1 < chain.Count)
                            AppendKolonDuseyDonatiYaziImza(sb, 'u', KolonDuseyKatGprDonati(chain[i + 1], KdColNo(col, chain[i + 1])));
                    }
                }
            }
            if (_kolonDuseyGprHcr != null && _model?.Floors != null && effNo > 0 &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                    _kolonDuseyGprHcr, _model.Floors, floorIndex, effNo))
            {
                if (sb.Length > 0) sb.Append(':');
                sb.Append("hcr");
            }
            else if ((perde || poligonKesit) && effNo > 0 && longCm > 1.0 && shortCm > 1.0 &&
                     ResolvePerdeBaslikZone(longCm, shortCm, floorIndex, effNo) == PerdeBaslikZone.Transition)
            {
                if (sb.Length > 0) sb.Append(':');
                sb.Append("bg");
            }
            return sb.ToString();
        }

        /// <summary>Kolon alt/üst kotu (cm). Görünüş kot sembolleri ve düşey boy bununla aynıdır.</summary>
        private string KolonDuseyKatKotImza(FloorInfo floor, ColumnAxisInfo col)
        {
            if (floor == null || col == null) return "";
            var extra = GetColumnTableExtraData(floor);
            if (extra == null || !extra.TryGetValue(col.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                return "";
            int alt = (int)Math.Round(ex.altKotCm);
            int ust = (int)Math.Round(ex.altKotCm + ex.yukseklikCm);
            return string.Format(CultureInfo.InvariantCulture, "z{0}/{1}", alt, ust);
        }

        /// <summary>Kat tipi: yalnız kat yüksekliği (cm). Mutlak kot katları ayırmaz.</summary>
        private string KolonDuseyKatYukseklikImza(FloorInfo floor, ColumnAxisInfo col)
        {
            if (floor == null || col == null) return "";
            var extra = GetColumnTableExtraData(floor);
            if (extra == null || !extra.TryGetValue(col.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                return "";
            return string.Format(CultureInfo.InvariantCulture, "h{0}", (int)Math.Round(ex.yukseklikCm));
        }

        private void GetKolonKesitYuzeyDonatiAdet(Geometry gRot, int floorIndex, int colNo, out int nLong, out int nShort)
        {
            nLong = nShort = 0;
            if (gRot == null || gRot.IsEmpty) return;
            var e = gRot.EnvelopeInternal;
            double rad = KolonKesitEtriyeRadiusCm;
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return;
            ResolveKolonKesitBarCounts(x0, y0, x1, y1, rad, floorIndex, colNo,
                out _, out _, out _, out _,
                out int top, out int bot, out int left, out int right);
            bool longIsX = e.Width >= e.Height;
            int longEx = longIsX ? Math.Max(top, bot) : Math.Max(left, right);
            int shortEx = longIsX ? Math.Max(left, right) : Math.Max(top, bot);
            nLong = 2 + longEx;
            nShort = 2 + shortEx;
        }

        private string KolonDuseyKatGprDonati(int floorIndex, int colNo)
        {
            if (_kolonDuseyGpr == null || _model?.Floors == null) return null;
            KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donati, out _);
            return donati;
        }

        private static void AppendKolonDuseyPoligonDonatiImza(StringBuilder sb, char tag, string imza)
        {
            if (sb == null || string.IsNullOrEmpty(imza)) return;
            if (sb.Length > 0) sb.Append(':');
            sb.Append(tag);
            sb.Append(imza);
        }

        /// <summary>
        /// Poligon kolon tip kararı GPR donatı hücresine değil kesitte gerçekten çizilen
        /// düşey donatılara bakar: GPR adedi farklı olsa da aynı yerleşim çiziliyorsa tip aynı,
        /// çizilen yerleşim farklıysa tip ayrılır. Konum/açı/ayna bağımsız olsun diye
        /// 4 dönüş × 2 ayna içinden en küçük dizi seçilir (kesit imzası ile aynı mantık).
        /// </summary>
        private string PoligonKatCizilenDonatiImza(int floorIndex, ColumnAxisInfo col)
        {
            if (col == null || _model?.Floors == null
                || floorIndex < 0 || floorIndex >= _model.Floors.Count)
                return "";
            string key = floorIndex.ToString(CultureInfo.InvariantCulture) + "#"
                + col.ColumnNo.ToString(CultureInfo.InvariantCulture);
            if (_poligonCizilenDonatiImza.TryGetValue(key, out string hit)) return hit;
            string res = "";
            Geometry g = TryGetKolonFloorPolygon(floorIndex, col);
            List<(double x, double y, int dia)> pts = null;
            if (g != null && !g.IsEmpty)
            {
                try
                {
                    pts = CollectPoligonArmKesitPts(g, g, null, floorIndex, col.ColumnNo,
                        out _, out _, out _);
                }
                catch { pts = null; }
            }
            if (pts != null && pts.Count > 0)
            {
                var e = g.EnvelopeInternal;
                double cx = 0.5 * (e.MinX + e.MaxX), cy = 0.5 * (e.MinY + e.MaxY);
                string best = null;
                for (int flip = 0; flip < 2; flip++)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        double ang = k * 0.5 * Math.PI;
                        double ca = Math.Cos(ang), sa = Math.Sin(ang);
                        var parts = new List<string>(pts.Count);
                        for (int i = 0; i < pts.Count; i++)
                        {
                            double mx = pts[i].x - cx, my = pts[i].y - cy;
                            double xr = mx * ca - my * sa, yr = mx * sa + my * ca;
                            if (flip != 0) xr = -xr;
                            int dia = pts[i].dia >= 6 ? pts[i].dia : 14;
                            parts.Add(
                                QuantizePoligonCm(xr).ToString("0.0", CultureInfo.InvariantCulture) + ","
                                + QuantizePoligonCm(yr).ToString("0.0", CultureInfo.InvariantCulture) + ","
                                + dia.ToString(CultureInfo.InvariantCulture));
                        }
                        parts.Sort(StringComparer.Ordinal);
                        string s = string.Join("|", parts);
                        if (best == null || string.CompareOrdinal(s, best) < 0) best = s;
                    }
                }
                res = best ?? "";
            }
            _poligonCizilenDonatiImza[key] = res;
            return res;
        }

        private static void AppendKolonDuseyDonatiYaziImza(StringBuilder sb, char tag, string donati)
        {
            string lab = KolonDonatiTableDrawer.FormatDonatiDisplay(donati);
            if (sb == null || string.IsNullOrWhiteSpace(lab)) return;
            if (sb.Length > 0) sb.Append(':');
            sb.Append(tag);
            sb.Append(lab.Replace(" ", ""));
        }

        /// <summary>
        /// Kolonun bu kattaki net (serbest) yüksekliği, cm: alt kottan bağlı kirişlerin en alçak
        /// oba kotuna. Sahanlık gibi kat ortasına gelen kirişler net yüksekliği kısaltır
        /// (KolonNetYukseklikUstKot ile aynı z penceresi).
        /// </summary>
        private string KolonDuseyKatNetYukseklikImza(
            FloorInfo floor, ColumnAxisInfo col, Geometry colPoly)
        {
            if (floor == null || col == null) return "";
            var extra = GetColumnTableExtraData(floor);
            if (extra == null || !extra.TryGetValue(col.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                return "";
            double zBot = ex.altKotCm;
            double zTop = ex.altKotCm + ex.yukseklikCm;
            double best = double.NaN;
            if (colPoly != null && !colPoly.IsEmpty)
            {
                ForEachKolonBagliKiris(floor, colPoly, includeWalls: false, (beam, poly, zb, zt) =>
                {
                    if (zb < zBot + 30.0 || zb > zTop + 25.0) return;
                    if (double.IsNaN(best) || zb < best) best = zb;
                });
            }
            double net = double.IsNaN(best) ? zTop : best;
            return string.Format(CultureInfo.InvariantCulture, "n{0:0}", Math.Round(net - zBot));
        }

        /// <summary>Görünüş kenarındaki (K) sap kiriş yükseklikleri, cm, küçükten büyüğe.</summary>
        private string KolonDuseyKatKenarKirisYukseklikImza(
            FloorInfo floor, ColumnAxisInfo col, Geometry colPoly)
        {
            if (floor == null || col == null || colPoly == null || colPoly.IsEmpty) return "";
            var cxy = colPoly.Centroid;
            double maj = ResolveKolonMajorAngleDeg(colPoly, col.AngleDeg, cxy.X, cxy.Y);
            AffineTransformation rot = null;
            Geometry colR = colPoly;
            try
            {
                rot = AffineTransformation.RotationInstance(-maj * Math.PI / 180.0, cxy.X, cxy.Y);
                colR = rot.Transform(colPoly);
            }
            catch { rot = null; colR = colPoly; }
            var ce = colR.EnvelopeInternal;
            double colLo = ce.MinX, colHi = ce.MaxX;
            var hs = new List<int>();
            ForEachKolonBagliKiris(floor, colPoly, includeWalls: false, (beam, poly, zb, zt) =>
            {
                bool kenar = false;
                if (rot != null)
                {
                    try
                    {
                        var rg = rot.Transform(poly);
                        if (rg != null && !rg.IsEmpty)
                        {
                            var e = rg.EnvelopeInternal;
                            kenar = e.MinX < colLo - 2.0 || e.MaxX > colHi + 2.0;
                        }
                    }
                    catch { }
                }
                if (!kenar) return;
                int hCm = (int)Math.Round(Math.Max(zt - zb, 1.0));
                bool have = false;
                for (int i = 0; i < hs.Count; i++)
                {
                    if (hs[i] == hCm) { have = true; break; }
                }
                if (!have) hs.Add(hCm);
            });
            if (hs.Count == 0) return "";
            hs.Sort();
            var sb = new StringBuilder("h");
            for (int i = 0; i < hs.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(hs[i].ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>Kolonda yüksekliği olan katlar (üstte kesit-içi isim değişimi dahil), alt kottan üste.</summary>
        private List<int> ListKolonDuseyFloorIndexes(ColumnAxisInfo col)
        {
            var chain = BuildKolonDuseyFloorChain(col);
            var idxs = new List<int>(chain.Count);
            for (int i = 0; i < chain.Count; i++)
                idxs.Add(chain[i].fi);
            return idxs;
        }

        /// <summary>KOLONDUSEY2: bu katta yüksekliği olan tüm kolon/perde/poligon kolonlar.</summary>
        private List<ColumnAxisInfo> ListKolonDuseyColumnsOnFloor(int floorIndex)
        {
            var list = new List<ColumnAxisInfo>();
            if (_model?.Columns == null) return list;
            for (int i = 0; i < _model.Columns.Count; i++)
            {
                var col = _model.Columns[i];
                if (col == null) continue;
                if (_kolonDuseyAbsorbedColNos != null && _kolonDuseyAbsorbedColNos.Contains(col.ColumnNo))
                    continue;
                var idxs = ListKolonDuseyFloorIndexes(col);
                bool hit = false;
                for (int k = 0; k < idxs.Count; k++)
                {
                    if (idxs[k] == floorIndex) { hit = true; break; }
                }
                if (hit) list.Add(col);
            }
            return list;
        }

        /// <summary>Her kat kendi grubu — «katları ayrı al».</summary>
        private static List<List<int>> BuildKolonDuseyHerKatAyriGruplari(List<int> floorsOrdered)
        {
            var groups = new List<List<int>>();
            if (floorsOrdered == null) return groups;
            for (int i = 0; i < floorsOrdered.Count; i++)
                groups.Add(new List<int> { floorsOrdered[i] });
            return groups;
        }

        /// <summary>
        /// KOLONDUSEY2: bütün kolonları (no + tip imzası) aynı olan katlar tek grup.
        /// Temsilci = en alçak kat. Mutlak kot imzaya girmez, kat yüksekliği girer.
        /// </summary>
        private List<List<int>> BuildKolonDuseyBenzerKatGruplari(List<int> floorsOrdered)
        {
            var groups = new List<List<int>>();
            if (floorsOrdered == null || floorsOrdered.Count == 0) return groups;
            var sigs = new string[floorsOrdered.Count];
            for (int i = 0; i < floorsOrdered.Count; i++)
                sigs[i] = KolonDuseyKatKatTipImza(floorsOrdered[i]);
            var used = new bool[floorsOrdered.Count];
            for (int i = 0; i < floorsOrdered.Count; i++)
            {
                if (used[i]) continue;
                var grp = new List<int> { floorsOrdered[i] };
                used[i] = true;
                if (!string.IsNullOrEmpty(sigs[i]))
                {
                    for (int j = i + 1; j < floorsOrdered.Count; j++)
                    {
                        if (used[j]) continue;
                        if (string.Equals(sigs[i], sigs[j], StringComparison.Ordinal))
                        {
                            grp.Add(floorsOrdered[j]);
                            used[j] = true;
                        }
                    }
                }
                groups.Add(grp);
            }
            return groups;
        }

        private string KolonDuseyKatKatTipImza(int floorIndex)
        {
            var onFloor = ListKolonDuseyColumnsOnFloor(floorIndex);
            if (onFloor == null || onFloor.Count == 0) return "";
            onFloor.Sort((a, b) => a.ColumnNo.CompareTo(b.ColumnNo));
            var sb = new StringBuilder();
            for (int i = 0; i < onFloor.Count; i++)
            {
                if (i > 0) sb.Append(';');
                sb.Append(onFloor[i].ColumnNo.ToString(CultureInfo.InvariantCulture));
                sb.Append('=');
                sb.Append(KolonDuseyKatBenzerImza(onFloor[i], floorIndex, forKatTip: true));
            }
            return sb.ToString();
        }

        private string FormatKolonDuseyBenzerKatAdlari(List<int> floorIdxs)
        {
            if (floorIdxs == null || floorIdxs.Count == 0 || _model?.Floors == null) return "";
            var names = new List<string>();
            for (int i = 0; i < floorIdxs.Count; i++)
            {
                int fi = floorIdxs[i];
                if (fi < 0 || fi >= _model.Floors.Count) continue;
                string n = FormatKalipSchematicAntetFloorName(_model.Floors[fi]);
                if (string.IsNullOrWhiteSpace(n)) continue;
                bool have = false;
                for (int j = 0; j < names.Count; j++)
                {
                    if (string.Equals(names[j], n, StringComparison.OrdinalIgnoreCase))
                    {
                        have = true;
                        break;
                    }
                }
                if (!have) names.Add(n);
            }
            return string.Join(", ", names);
        }

        /// <summary>Temsilci kata göre diğer benzer katların alt kot farkı (cm), kot yazısı kopyası için.</summary>
        private List<double> BuildKolonDuseyBenzerKatDzCm(List<int> katIdxs, int colNo)
        {
            var list = new List<double>();
            if (katIdxs == null || katIdxs.Count < 2 || _model?.Floors == null || colNo <= 0)
                return list;
            int fi0 = katIdxs[0];
            if (fi0 < 0 || fi0 >= _model.Floors.Count) return list;
            var extra0 = GetColumnTableExtraData(_model.Floors[fi0]);
            if (extra0 == null || !extra0.TryGetValue(colNo, out var ex0))
                return list;
            for (int i = 1; i < katIdxs.Count; i++)
            {
                int fi = katIdxs[i];
                if (fi < 0 || fi >= _model.Floors.Count) continue;
                var extra = GetColumnTableExtraData(_model.Floors[fi]);
                if (extra == null || !extra.TryGetValue(colNo, out var ex)) continue;
                list.Add(ex.altKotCm - ex0.altKotCm);
            }
            return list;
        }

        /// <summary>
        /// Benzer kat grubunda üst/alt filiz boyu (cm) gerçekten farklıysa not üretir.
        /// Donatı metni farklı ama boy aynıysa not yok. Temsilci = en alçak kat çizimi.
        /// </summary>
        private List<string> CollectKolonDuseyFilizFarkNotlari(List<int> katIdxs)
        {
            var notes = new List<string>();
            if (katIdxs == null || katIdxs.Count < 2 || _model?.Floors == null || _model.Columns == null)
                return notes;
            int fiRep = katIdxs[0];
            var onFloor = ListKolonDuseyColumnsOnFloor(fiRep);
            if (onFloor == null || onFloor.Count == 0) return notes;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int ci = 0; ci < onFloor.Count; ci++)
            {
                var col = onFloor[ci];
                if (col == null) continue;
                if (!TryBuildKolonDuseyStoriesForFiliz(col, out var stories, out var beamRuns, out var rot, out bool polyArm))
                    continue;
                if (!TryKolonDuseyFilizBoyCm(stories, beamRuns, rot, col, polyArm, fiRep,
                    out double altRep, out double ustRep, out int iRep))
                    continue;
                for (int k = 1; k < katIdxs.Count; k++)
                {
                    int fi = katIdxs[k];
                    if (!TryKolonDuseyFilizBoyCm(stories, beamRuns, rot, col, polyArm, fi,
                        out double altFi, out double ustFi, out int iFi))
                        continue;
                    if (Math.Abs(ustFi - ustRep) > 0.5 && ustFi >= 8.0)
                    {
                        string a = FormatKalipSchematicAntetFloorName(_model.Floors[fi]);
                        string b = (iFi + 1 < stories.Count)
                            ? FormatKalipSchematicAntetFloorName(_model.Floors[stories[iFi + 1].floorIndex])
                            : "UST KAT";
                        string note = string.Format(CultureInfo.InvariantCulture,
                            "not: {0} {1} aras\u0131 filiz mevcut \u00E7izimden farkl\u0131 olup filiz boyu {2:0} cm dir",
                            a, b, Math.Round(ustFi));
                        if (seen.Add(note)) notes.Add(note);
                    }
                    if (Math.Abs(altFi - altRep) > 0.5 && altFi >= 8.0 && iFi > 0)
                    {
                        string a = FormatKalipSchematicAntetFloorName(_model.Floors[stories[iFi - 1].floorIndex]);
                        string b = FormatKalipSchematicAntetFloorName(_model.Floors[fi]);
                        string note = string.Format(CultureInfo.InvariantCulture,
                            "not: {0} {1} aras\u0131 filiz mevcut \u00E7izimden farkl\u0131 olup filiz boyu {2:0} cm dir",
                            a, b, Math.Round(altFi));
                        if (seen.Add(note)) notes.Add(note);
                    }
                }
            }
            return notes;
        }

        private bool TryBuildKolonDuseyStoriesForFiliz(
            ColumnAxisInfo col,
            out List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            out List<(double x0, double x1, double zb, double zt)> beamRuns,
            out AffineTransformation rot,
            out bool polygonArmView)
        {
            stories = new List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)>();
            beamRuns = new List<(double x0, double x1, double zb, double zt)>();
            rot = null;
            polygonArmView = false;
            if (col == null || _model?.Floors == null || _ntsDrawFactory == null) return false;
            var gf = _ntsDrawFactory;
            Geometry firstPoly = null;
            double cx = 0, cy = 0, majorAngleDeg = col.AngleDeg;
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                var fl = _model.Floors[fi];
                var col0 = KdCol(col, fi);
                if (!HasColumnOnFloor(fl, col0)) continue;
                var extra = GetColumnTableExtraData(fl);
                if (extra == null || !extra.TryGetValue(col0.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                    continue;
                firstPoly = GetColumnPolygonForTable(fl, col0, 0, 0, gf);
                if (firstPoly != null && !firstPoly.IsEmpty)
                {
                    var c = firstPoly.Centroid;
                    cx = c.X;
                    cy = c.Y;
                    majorAngleDeg = ResolveKolonMajorAngleDeg(firstPoly, col0.AngleDeg, cx, cy);
                    polygonArmView = IsKolonKesitPoligonKesit(firstPoly, firstPoly.EnvelopeInternal);
                    break;
                }
            }
            if (firstPoly == null || firstPoly.IsEmpty) return false;
            rot = AffineTransformation.RotationInstance(-majorAngleDeg * Math.PI / 180.0, cx, cy);
            Geometry colRot;
            try { colRot = rot.Transform(firstPoly); }
            catch { colRot = firstPoly; }
            var colEnv = colRot.EnvelopeInternal;
            double colLo = colEnv.MinX, colHi = colEnv.MaxX;
            var floorChainF = BuildKolonDuseyFloorChain(col);
            for (int ci = 0; ci < floorChainF.Count; ci++)
            {
                int fi = floorChainF[ci].fi;
                var floor = _model.Floors[fi];
                var colFi = FindKolonByNo(floorChainF[ci].colNo) ?? col;
                var extra = GetColumnTableExtraData(floor);
                if (extra == null || !extra.TryGetValue(colFi.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                    continue;
                var polyF = GetColumnPolygonForTable(floor, colFi, 0, 0, gf) ?? firstPoly;
                double majF = majorAngleDeg;
                if (polyF != null && !polyF.IsEmpty)
                {
                    var pc = polyF.Centroid;
                    majF = ResolveKolonMajorAngleDeg(polyF, colFi.AngleDeg, pc.X, pc.Y);
                }
                double loF = colLo, hiF = colHi;
                if (polyF != null && !polyF.IsEmpty)
                {
                    Geometry pr;
                    try { pr = rot.Transform(polyF); }
                    catch { pr = polyF; }
                    var er = pr.EnvelopeInternal;
                    loF = er.MinX;
                    hiF = er.MaxX;
                }
                stories.Add((ex.altKotCm, ex.altKotCm + ex.yukseklikCm, polyF, majF, loF, hiF, fi));
                try { CollectKolonSaplananKirisSpans(floor, polyF, rot, beamRuns); }
                catch { }
            }
            if (stories.Count == 0) return false;
            stories.Sort((a, b) => a.zBot.CompareTo(b.zBot));
            try { CollectKolonAraKatSaplananKirisSpans(stories, rot, beamRuns); }
            catch { }
            return true;
        }

        private bool TryKolonDuseyFilizBoyCm(
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            AffineTransformation rot,
            ColumnAxisInfo col,
            bool polygonArmView,
            int floorIndex,
            out double altFilizCm,
            out double ustFilizCm,
            out int storyI)
        {
            altFilizCm = 0;
            ustFilizCm = 0;
            storyI = -1;
            if (stories == null || col == null) return false;
            for (int i = 0; i < stories.Count; i++)
            {
                if (stories[i].floorIndex == floorIndex)
                {
                    storyI = i;
                    break;
                }
            }
            if (storyI < 0) return false;
            var st = stories[storyI];
            double zUst = KolonDuseyYukariCikanDonatiZ(stories, storyI, beamRuns, rot, col, polygonArmView);
            ustFilizCm = Math.Max(0.0, zUst - st.zTop);
            if (storyI > 0)
            {
                double zFromBelow = KolonDuseyYukariCikanDonatiZ(
                    stories, storyI - 1, beamRuns, rot, col, polygonArmView);
                altFilizCm = Math.Max(0.0, zFromBelow - st.zBot);
            }
            return true;
        }

        private double DrawOneKolonDuseyGroup(
            Transaction tr,
            BlockTableRecord btr,
            Database db,
            List<ColumnAxisInfo> cols,
            Point3d origin,
            double s,
            Geometry viewPoly = null,
            double? viewAngleDeg = null,
            bool drawPolygonKesit = true,
            bool skipViewSplit = false,
            bool skipDuseyDonati = false,
            bool polygonArmView = false,
            bool emptyGorunus = false,
            string polygonParcaEtiket = null,
            bool drawDuseyAcilim = false,
            bool duseyAcilimOnly = false,
            int acilimAdetCarpan = 1,
            Dictionary<int, SortedDictionary<int, int>> acilimByDiaOverride = null,
            bool skipKot = false,
            string polygonAcilimEtiket = null,
            int? onlyFloorIndex = null)
        {
            // Benzer (aynı geometrili) kolonlarda baz: id sıralamasında önce numaralandırılan.
            var col = cols[0];
            for (int ci = 1; ci < cols.Count; ci++)
            {
                if (cols[ci] != null && cols[ci].ColumnNo < col.ColumnNo)
                    col = cols[ci];
            }
            // «Yalnız etriyesi farklı kolonları tiple»: en sık etriyeli üye temel alınır.
            if (_kolonDuseyTemsilciOverride != null && cols.Contains(_kolonDuseyTemsilciOverride))
                col = _kolonDuseyTemsilciOverride;
            _kolonDuseyGrupColNos = cols.Select(c => c.ColumnNo).Distinct().OrderBy(n => n).ToArray();
            _kolonDuseyFloorColNo = BuildKolonDuseyFloorColMap(col);
            _kolonDuseyGprGrupCols = cols;
            _kolonDuseyGprGrupBase = col;
            var gf = _ntsDrawFactory;
            FloorInfo firstColFloor = null;
            Geometry firstPoly = null;
            for (int fsi = 0; fsi < _model.Floors.Count; fsi++)
            {
                if (!IsKolonDuseyFloorAllowed(fsi)) continue;
                if (onlyFloorIndex.HasValue && fsi != onlyFloorIndex.Value) continue;
                var fl = _model.Floors[fsi];
                var col0 = KdCol(col, fsi);
                if (!HasColumnOnFloor(fl, col0)) continue;
                firstPoly = GetColumnPolygonForTable(fl, col0, 0, 0, gf);
                if (firstPoly != null && !firstPoly.IsEmpty)
                {
                    firstColFloor = fl;
                    break;
                }
            }
            if ((firstColFloor == null || firstPoly == null) && gf != null)
            {
                for (int fsi = 0; fsi < _model.Floors.Count; fsi++)
                {
                    if (!IsKolonDuseyFloorAllowed(fsi)) continue;
                    if (onlyFloorIndex.HasValue && fsi != onlyFloorIndex.Value) continue;
                    var fl = _model.Floors[fsi];
                    var col0 = KdCol(col, fsi);
                    if (col0 == null || col0.ColumnType != 3) continue;
                    if (!HasColumnOnFloor(fl, col0)) continue;
                    int ps = ResolvePolygonPositionSectionId(fl.FloorNo, col0.ColumnNo);
                    if (ps <= 0) continue;
                    if (!TryGetPolygonColumn(ps, new Point2d(0, 0), col0.AngleDeg, out var pts) || pts == null || pts.Length < 3)
                        continue;
                    var coords = new Coordinate[pts.Length + 1];
                    for (int i = 0; i < pts.Length; i++)
                        coords[i] = new Coordinate(pts[i].X, pts[i].Y);
                    coords[pts.Length] = coords[0];
                    try
                    {
                        firstPoly = gf.CreatePolygon(gf.CreateLinearRing(coords));
                    }
                    catch { firstPoly = null; }
                    if (firstPoly != null && !firstPoly.IsEmpty)
                    {
                        firstColFloor = fl;
                        break;
                    }
                }
            }
            if (firstColFloor == null || firstPoly == null) return 40.0 * s;

            var cxy = firstPoly.Centroid;
            double cx = cxy.X, cy = cxy.Y;
            double planAngDeg = col.AngleDeg;
            double majorAngleDeg = ResolveKolonMajorAngleDeg(firstPoly, col.AngleDeg, cx, cy);
            bool polyKolon = IsKolonKesitPoligonKesit(firstPoly, firstPoly.EnvelopeInternal);
            double polySnapDeg = 0.0;
            if (polyKolon)
            {
                try
                {
                    var rotAlign = AffineTransformation.RotationInstance(-planAngDeg * Math.PI / 180.0, cx, cy);
                    Geometry aligned = rotAlign.Transform(firstPoly);
                    polySnapDeg = PoligonKesitOpeningSnapDeg(aligned);
                }
                catch { polySnapDeg = 0.0; }
            }
            if (!skipViewSplit && viewPoly == null)
            {
                var views = CollectPoligonKolonKolViews(
                    firstPoly, polyKolon ? planAngDeg : majorAngleDeg, cx, cy, polyKolon ? polySnapDeg : 0.0);
                if (views.Count >= 1)
                {
                    double x = origin.X;
                    double acc = 0;
                    var takimOnce = _kolonDuseyTakimCapture != null && onlyFloorIndex.HasValue
                        ? SnapshotKolon50BtrIds(btr) : null;
                    double w0 = DrawOneKolonDuseyGroup(
                        tr, btr, db, cols, new Point3d(x, origin.Y, 0), s,
                        viewPoly: null, viewAngleDeg: null,
                        drawPolygonKesit: true, skipViewSplit: true,
                        skipDuseyDonati: true, polygonArmView: false, emptyGorunus: true,
                        onlyFloorIndex: onlyFloorIndex);
                    if (takimOnce != null) CaptureKolonDuseyTakim(btr, takimOnce);
                    x += w0;
                    acc += w0;
                    var liveViews = new List<(Geometry rectPoly, double viewAngDeg, double majorCm, double minorCm, string etiket)>();
                    for (int i = 0; i < views.Count; i++)
                    {
                        var v = views[i];
                        if (PoligonArmGorunusBos(col, v.rectPoly, v.viewAngDeg, cx, cy))
                            continue;
                        liveViews.Add(v);
                    }
                    var names = new List<string>();
                    for (int i = 0; i < liveViews.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(liveViews[i].etiket))
                            names.Add(liveViews[i].etiket);
                    }
                    var rotPlan = AffineTransformation.RotationInstance(-planAngDeg * Math.PI / 180.0, cx, cy);
                    var sumByFloor = new Dictionary<int, SortedDictionary<int, int>>();
                    if (_model?.Floors != null)
                    {
                        for (int fi = 0; fi < _model.Floors.Count; fi++)
                        {
                            if (!IsKolonDuseyFloorAllowed(fi)) continue;
                            if (onlyFloorIndex.HasValue && fi != onlyFloorIndex.Value) continue;
                            if (!HasColumnOnFloor(_model.Floors[fi], col)) continue;
                            Geometry fullF = TryGetKolonFloorPolygon(fi, col) ?? firstPoly;
                            var adet = CollectPoligonArmKesitAdetByDia(fullF, fullF, rotPlan, fi, col.ColumnNo);
                            if (adet != null && adet.Count > 0)
                                sumByFloor[fi] = adet;
                        }
                    }
                    string acilimNames = names.Count > 0 ? string.Join(" + ", names) : null;
                    var armGroups = new List<List<(Geometry rectPoly, double viewAngDeg, double majorCm, double minorCm, string etiket)>>();
                    var armUsed = new bool[liveViews.Count];
                    for (int i = 0; i < liveViews.Count; i++)
                    {
                        if (armUsed[i]) continue;
                        string sig = PoligonArmGorunusTipImza(liveViews[i].majorCm, liveViews[i].minorCm);
                        var grp = new List<(Geometry rectPoly, double viewAngDeg, double majorCm, double minorCm, string etiket)>();
                        grp.Add(liveViews[i]);
                        armUsed[i] = true;
                        for (int j = i + 1; j < liveViews.Count; j++)
                        {
                            if (armUsed[j]) continue;
                            if (PoligonArmGorunusTipImza(liveViews[j].majorCm, liveViews[j].minorCm) != sig)
                                continue;
                            grp.Add(liveViews[j]);
                            armUsed[j] = true;
                        }
                        armGroups.Add(grp);
                    }
                    // KOLONDUSEY2: kol görünüşleri temel kesim çizgileri arası sabit olacak şekilde oturur.
                    double kolKesimAra = KolonDuseyOlcuCizimCm(PoligonKolGorunusKesimAraCm);
                    double oncekiKesimSag = double.NaN;
                    for (int gi = 0; gi < armGroups.Count; gi++)
                    {
                        var grp = armGroups[gi];
                        var v = grp[0];
                        bool last = gi == armGroups.Count - 1;
                        var etiketler = new List<string>();
                        for (int k = 0; k < grp.Count; k++)
                        {
                            if (!string.IsNullOrEmpty(grp[k].etiket))
                                etiketler.Add(grp[k].etiket);
                        }
                        etiketler.Sort(StringComparer.Ordinal);
                        string stacked = etiketler.Count > 0 ? string.Join("\n", etiketler) : v.etiket;
                        var kolOnce = onlyFloorIndex.HasValue ? SnapshotKolon50BtrIds(btr) : null;
                        double w = DrawOneKolonDuseyGroup(
                            tr, btr, db, cols, new Point3d(x, origin.Y, 0), s,
                            v.rectPoly, v.viewAngDeg,
                            drawPolygonKesit: false, skipViewSplit: true,
                            skipDuseyDonati: false, polygonArmView: true, emptyGorunus: true,
                            polygonParcaEtiket: stacked,
                            drawDuseyAcilim: last,
                            duseyAcilimOnly: false,
                            acilimAdetCarpan: 1,
                            acilimByDiaOverride: last ? sumByFloor : null,
                            skipKot: false,
                            polygonAcilimEtiket: last ? acilimNames : null,
                            onlyFloorIndex: onlyFloorIndex);
                        double dxKol = 0.0;
                        if (kolOnce != null && IsFiniteCoord(oncekiKesimSag) && IsFiniteCoord(_kolonDuseyLastKesimX0))
                        {
                            dxKol = (oncekiKesimSag + kolKesimAra) - _kolonDuseyLastKesimX0;
                            if (Math.Abs(dxKol) < 0.05)
                                dxKol = 0.0;
                            else
                            {
                                ShiftKolonDuseyYeniEntities(tr, btr, kolOnce, dxKol);
                                _kolonDuseyLastKesimX0 += dxKol;
                                _kolonDuseyLastKesimX1 += dxKol;
                            }
                        }
                        if (IsFiniteCoord(_kolonDuseyLastKesimX1))
                            oncekiKesimSag = _kolonDuseyLastKesimX1;
                        x += dxKol;
                        acc += dxKol;
                        if (last)
                        {
                            x += w;
                            acc += w;
                        }
                        else
                        {
                            x += w + PoligonKesitTakimGorunusAraCm * s;
                            acc += w + PoligonKesitTakimGorunusAraCm * s;
                        }
                    }
                    return acc;
                }
            }
            if (viewAngleDeg.HasValue)
                majorAngleDeg = viewAngleDeg.Value;
            Geometry shaftPoly = viewPoly ?? firstPoly;
            var rot = AffineTransformation.RotationInstance(-majorAngleDeg * Math.PI / 180.0, cx, cy);
            var ident = new AffineTransformation();
            Geometry colRot;
            try { colRot = rot.Transform(shaftPoly); }
            catch { colRot = shaftPoly; }
            var colEnv = colRot.EnvelopeInternal;
            double colLo = colEnv.MinX, colHi = colEnv.MaxX;
            double sectionY = (colEnv.MinY + colEnv.MaxY) * 0.5;
            double wallHalf = Math.Max(4.0, (colEnv.MaxY - colEnv.MinY) * 0.5 + 2.0);

            var temelSpans = new List<(double x0, double x1, double z0, double z1)>();
            try { CollectTemelSpansAlongWall(firstPoly, rot, ident, 0, 0, firstColFloor, temelSpans, sectionY); }
            catch { temelSpans.Clear(); }
            var hatilSpans = new List<(double x0, double x1, double z0, double z1)>();
            try { CollectTemelHatilSpansAlongWall(firstPoly, rot, ident, 0, 0, hatilSpans, sectionY); }
            catch { hatilSpans.Clear(); }

            var stories = new List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)>();
            var beamRuns = new List<(double x0, double x1, double zb, double zt)>();
            var wallRuns = new List<(double x0, double x1, double zb, double zt)>();
            var sapKirisRuns = new List<(double x0, double x1, double zb, double zt)>();
            // Kol görünüşünde kesit değişimi varsa açılım tam kesitlerle (kol değil) sayılır.
            var storiesAcilim = new List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)>();
            bool kolKesitDegisti = false;
            var floorChain = BuildKolonDuseyFloorChain(col);
            for (int ci = 0; ci < floorChain.Count; ci++)
            {
                int fi = floorChain[ci].fi;
                var floor = _model.Floors[fi];
                var colFi = FindKolonByNo(floorChain[ci].colNo) ?? col;
                var extra = GetColumnTableExtraData(floor);
                if (extra == null || !extra.TryGetValue(colFi.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                    continue;
                var polyF = GetColumnPolygonForTable(floor, colFi, 0, 0, gf) ?? firstPoly;
                var polyView = viewPoly ?? polyF;
                if (viewPoly != null && polyF != null && !polyF.IsEmpty)
                {
                    try
                    {
                        var prF = rot.Transform(polyF).EnvelopeInternal;
                        storiesAcilim.Add((ex.altKotCm, ex.altKotCm + ex.yukseklikCm, polyF, majorAngleDeg, prF.MinX, prF.MaxX, fi));
                    }
                    catch { }
                    // Kol görünüşü: üstte kesit değişen kolonun yalnız bu kola düşen parçası
                    // (S1-40 poligon → SC-39 perde); kolun üstünde kesit yoksa kol bu katta biter.
                    polyView = KolonDuseyKolGorunusKatParcasi(viewPoly, polyF);
                    if (!ReferenceEquals(polyView, viewPoly)) kolKesitDegisti = true;
                    if (polyView == null) continue;
                }
                double majF = majorAngleDeg;
                if (viewAngleDeg == null && polyF != null && !polyF.IsEmpty)
                {
                    var pc = polyF.Centroid;
                    majF = ResolveKolonMajorAngleDeg(polyF, colFi.AngleDeg, pc.X, pc.Y);
                }
                double loF = colLo, hiF = colHi;
                if (polyView != null && !polyView.IsEmpty)
                {
                    Geometry pr;
                    try { pr = rot.Transform(polyView); }
                    catch { pr = polyView; }
                    var er = pr.EnvelopeInternal;
                    loF = er.MinX;
                    hiF = er.MaxX;
                }
                stories.Add((ex.altKotCm, ex.altKotCm + ex.yukseklikCm, polyView, majF, loF, hiF, fi));
                try { CollectKenarKirisOrPerdeSpans(floor, polyF, rot, sectionY, wallHalf, beamRuns, walls: false); }
                catch { }
                try { CollectKenarKirisOrPerdeSpans(floor, polyF, rot, sectionY, wallHalf, wallRuns, walls: true); }
                catch { }
                try { CollectKolonSaplananKirisSpans(floor, polyF, rot, sapKirisRuns); }
                catch { }
            }
            if (stories.Count == 0) return 40.0 * s;
            stories.Sort((a, b) => a.zBot.CompareTo(b.zBot));
            // Kolonun bulunmadığı ara katta (iki kat boyu tek kolon) bu kolona saplanan kirişler de net yüksekliği böler.
            try { CollectKolonAraKatSaplananKirisSpans(stories, rot, sapKirisRuns); }
            catch { }
            var acilimStories = stories;
            if (kolKesitDegisti && storiesAcilim.Count > 0)
            {
                storiesAcilim.Sort((a, b) => a.zBot.CompareTo(b.zBot));
                acilimStories = storiesAcilim;
            }
            int drawSi = -1;
            if (onlyFloorIndex.HasValue)
            {
                for (int i = 0; i < stories.Count; i++)
                {
                    if (stories[i].floorIndex == onlyFloorIndex.Value)
                    {
                        drawSi = i;
                        break;
                    }
                }
                if (drawSi < 0) return 40.0 * s;
                colLo = stories[drawSi].lo;
                colHi = stories[drawSi].hi;
            }
            else
            {
                colLo = stories.Min(st => st.lo);
                colHi = stories.Max(st => st.hi);
            }

            // Kolon alt kattaki kirişe oturuyorsa (temele inmiyor) kiriş temel gibi alınır.
            bool kirisUstu = TryKolonDuseyOturduguKiris(col, out double zOturKirisAlt, out double zOturKirisUst);
            if (kirisUstu)
            {
                temelSpans.Clear();
                hatilSpans.Clear();
                temelSpans.Add((colLo - KolonDuseyKenarKesitSolCm, colHi + KolonDuseyKenarKesitSagCm,
                    zOturKirisAlt, zOturKirisUst));
            }
            if (temelSpans.Count == 0)
            {
                var fond = GetColumnFoundationHeights(_model.Floors[0]);
                if (fond.TryGetValue(col.ColumnNo, out var fh) && fh.temelCm.HasValue && fh.temelCm.Value > 1.0)
                {
                    double zTop = stories[0].zBot;
                    double zBot = zTop - fh.temelCm.Value;
                    temelSpans.Add((colLo - KolonDuseyKenarKesitSolCm, colHi + KolonDuseyKenarKesitSagCm, zBot, zTop));
                }
            }
            if (hatilSpans.Count == 0)
            {
                // Yalnız "radye temel temel hatılı" (bağ kirişi değil) görünüşe hatıl olarak düşer.
                var fondH = GetColumnRadyeTemelHatiliHeights(_model.Floors[0]);
                if (fondH.TryGetValue(col.ColumnNo, out var fhH) && fhH.HasValue && fhH.Value > 1.0)
                {
                    double zHatBot = temelSpans.Count > 0
                        ? temelSpans.Max(t => t.z1)
                        : stories[0].zBot - fhH.Value;
                    double zHatTop = zHatBot + fhH.Value;
                    hatilSpans.Add((colLo - KolonDuseyKenarKesitSolCm, colHi + KolonDuseyKenarKesitSagCm, zHatBot, zHatTop));
                }
            }
            bool drawTemelZoneExtras = true;
            if (onlyFloorIndex.HasValue)
            {
                var floorIdxs = ListKolonDuseyFloorIndexes(col);
                if (floorIdxs.Count == 0 || floorIdxs[0] != onlyFloorIndex.Value)
                {
                    temelSpans.Clear();
                    hatilSpans.Clear();
                    drawTemelZoneExtras = false;
                }
            }

            var subasmanSpans = new List<(double x0, double x1, double z0, double z1)>();
            double zSubasmanRef = double.NaN;
            if (drawTemelZoneExtras && !kirisUstu)
            {
                if (hatilSpans.Count > 0)
                    zSubasmanRef = hatilSpans.Max(t => t.z1);
                else if (_model != null && _model.HasSubasmanStory)
                    zSubasmanRef = (_model.BuildingBaseKotu + _model.SubasmanElevationM) * 100.0;
                if (IsFiniteCoord(zSubasmanRef) || (_model != null && _model.HasSubasmanStory))
                {
                    double vx0 = colLo - KolonDuseyKenarKesitSolCm;
                    double vx1 = colHi + KolonDuseyKenarKesitSagCm;
                    // Yalnız kolonun ilk kat aralığına değen subasman (kademeli temelde ofsetli döşeme dahil).
                    double zKabulAlt = temelSpans.Count > 0 ? temelSpans.Max(t => t.z1) : stories[0].zBot;
                    double zKabulUst = stories[0].zTop;
                    try
                    {
                        CollectSubasmanDosemeSpans(
                            firstPoly, rot, ident, 0, 0, zSubasmanRef, vx0, vx1, subasmanSpans, sectionY,
                            zKabulAlt, zKabulUst);
                    }
                    catch { subasmanSpans.Clear(); }
                }
            }
            double zSubasmanTop = subasmanSpans.Count > 0
                ? subasmanSpans.Max(d => d.z1)
                : double.NaN;
            // Kolon subasman üst kotunda (±) bitiyorsa subasman temel bölgesi değildir: gövde ve
            // etriyeler temel üstünden başlar, donatı tepede finişle biter (filiz yok).
            bool kolonSubasmandaBiter = IsFiniteCoord(zSubasmanTop)
                && stories.Max(st => st.zTop) <= zSubasmanTop + 2.0;

            double zMin = stories.Min(st => st.zBot);
            double zMax = stories.Max(st => st.zTop);
            if (onlyFloorIndex.HasValue && drawSi >= 0)
            {
                zMin = stories[drawSi].zBot;
                zMax = stories[drawSi].zTop;
            }
            if (temelSpans.Count > 0)
            {
                zMin = Math.Min(zMin, temelSpans.Min(t => t.z0));
                zMax = Math.Max(zMax, temelSpans.Max(t => t.z1));
            }
            if (hatilSpans.Count > 0)
            {
                zMin = Math.Min(zMin, hatilSpans.Min(t => t.z0));
                zMax = Math.Max(zMax, hatilSpans.Max(t => t.z1));
            }
            if (subasmanSpans.Count > 0)
            {
                zMin = Math.Min(zMin, subasmanSpans.Min(d => d.z0));
                zMax = Math.Max(zMax, subasmanSpans.Max(d => d.z1));
            }
            // KOLONDUSEY2: görünüş üst sınırı = üst kata uzanan donatı kotu; üstteki perde burada kesilir.
            double zKatKatUstKesim = double.NaN;
            if (onlyFloorIndex.HasValue && drawSi >= 0)
            {
                double zUpBar = KolonDuseyYukariCikanDonatiZ(stories, drawSi, sapKirisRuns, rot, col, polygonArmView);
                zKatKatUstKesim = zUpBar;
                if (zUpBar > zMax) zMax = zUpBar;
                double zColBot = stories[drawSi].zBot;
                bool ilkKat = drawSi == 0;
                double zbKeep = ilkKat ? zColBot - 8.0 : zColBot;
                double ztKeep = Math.Max(stories[drawSi].zTop, zUpBar) + 8.0;
                foreach (var b in beamRuns)
                {
                    if (b.zt < zbKeep || b.zb > ztKeep) continue;
                    if (!ilkKat && b.zt <= zColBot + 0.5) continue;
                    zMin = Math.Min(zMin, ilkKat ? b.zb : Math.Max(b.zb, zColBot));
                    zMax = Math.Max(zMax, b.zt);
                }
                foreach (var w in wallRuns)
                {
                    if (w.zt < zbKeep || w.zb > ztKeep) continue;
                    if (!ilkKat && w.zt <= zColBot + 0.5) continue;
                    zMin = Math.Min(zMin, ilkKat ? w.zb : Math.Max(w.zb, zColBot));
                    zMax = Math.Max(zMax, Math.Min(w.zt, zUpBar));
                }
            }
            else
            {
                foreach (var b in beamRuns)
                {
                    zMin = Math.Min(zMin, b.zb);
                    zMax = Math.Max(zMax, b.zt);
                }
                foreach (var w in wallRuns)
                {
                    zMin = Math.Min(zMin, w.zb);
                    zMax = Math.Max(zMax, w.zt);
                }
            }

            var beamKenar = beamRuns;
            var wallKenar = wallRuns;
            if (onlyFloorIndex.HasValue && drawSi >= 0)
            {
                double zColBot = stories[drawSi].zBot;
                bool ilkKat = drawSi == 0;
                double zbK = ilkKat ? zColBot - 8.0 : zColBot;
                double ztK = stories[drawSi].zTop + 8.0;
                beamKenar = new List<(double x0, double x1, double zb, double zt)>();
                wallKenar = new List<(double x0, double x1, double zb, double zt)>();
                foreach (var b in beamRuns)
                {
                    if (b.zt < zbK || b.zb > ztK) continue;
                    if (!ilkKat && b.zt <= zColBot + 0.5) continue;
                    double zb = ilkKat ? b.zb : Math.Max(b.zb, zColBot);
                    if (b.zt - zb < 1.0) continue;
                    beamKenar.Add((b.x0, b.x1, zb, b.zt));
                }
                foreach (var w in wallRuns)
                {
                    if (w.zt < zbK || w.zb > ztK) continue;
                    if (!ilkKat && w.zt <= zColBot + 0.5) continue;
                    double zb = ilkKat ? w.zb : Math.Max(w.zb, zColBot);
                    double zt = IsFiniteCoord(zKatKatUstKesim) ? Math.Min(w.zt, zKatKatUstKesim) : w.zt;
                    if (zt - zb < 1.0) continue;
                    wallKenar.Add((w.x0, w.x1, zb, zt));
                }
            }

            bool anyLeft = KenarHasSide(beamKenar, wallKenar, colLo, colHi, left: true);
            bool anyRight = KenarHasSide(beamKenar, wallKenar, colLo, colHi, left: false);
            double xMin = colLo, xMax = colHi;
            if (anyLeft || onlyFloorIndex.HasValue)
                xMin = Math.Min(xMin, colLo - KolonDuseyKenarKesitSolCm);
            if (anyRight) xMax = Math.Max(xMax, colHi + KolonDuseyKenarKesitSagCm);
            if (temelSpans.Count > 0)
            {
                xMin = Math.Min(xMin, colLo - KolonDuseyKenarKesitSolCm);
                xMax = Math.Max(xMax, colHi + KolonDuseyKenarKesitSagCm);
            }
            if (hatilSpans.Count > 0)
            {
                xMin = Math.Min(xMin, colLo - KolonDuseyKenarKesitSolCm);
                xMax = Math.Max(xMax, colHi + KolonDuseyKenarKesitSagCm);
            }
            xMin = Math.Min(xMin, colLo - KolonDuseyKatHizaKenarBoslukCm);
            xMax = Math.Max(xMax, colHi + KolonDuseyKatHizaKenarBoslukCm);
            foreach (var t in temelSpans)
            {
                xMin = Math.Min(xMin, t.x0);
                xMax = Math.Max(xMax, t.x1);
            }
            foreach (var t in hatilSpans)
            {
                xMin = Math.Min(xMin, t.x0);
                xMax = Math.Max(xMax, t.x1);
            }

            // Poligon kesit plandaki duruşa en yakın 90° katı duruşla çizilir (baz: grubun en
            // düşük numaralı kolonu); kesit takımı yeri de bu açıya göre ölçülür.
            double kesitAngPoly = polyKolon ? PoligonKesitPlanaYakinAciDeg(col.AngleDeg) : 0.0;
            double maxPlanW = 40.0 * s;
            double maxPlanH = 40.0 * s;
            foreach (var st in stories)
            {
                if (onlyFloorIndex.HasValue && st.floorIndex != onlyFloorIndex.Value) continue;
                if (st.poly == null || st.poly.IsEmpty) continue;
                var pc = st.poly.Centroid;
                double angPlan = polyKolon ? kesitAngPoly : st.majorDeg;
                var rPlan = AffineTransformation.RotationInstance(-angPlan * Math.PI / 180.0, pc.X, pc.Y);
                Geometry gPlan;
                try { gPlan = rPlan.Transform(st.poly); }
                catch { gPlan = st.poly; }
                var ePlan = gPlan.EnvelopeInternal;
                maxPlanW = Math.Max(maxPlanW, ePlan.Width);
                maxPlanH = Math.Max(maxPlanH, ePlan.Height);
            }
            // Poligon kesit her zaman plandaki duruşta kalır (kullanıcı tercihi 07.11.2026). Eski
            // "görünüş bandına sığmazsa 90° döndür" kuralı kaldırıldı: kat-kat çizimde boyu eninden
            // büyük her U kesiti döndürüyordu; takım yüksekliği yerleşimde zaten hesaba katılıyor.

            double nameW = 36.0 * s;
            double kotBand = 40.0 * s + Kolon50GorunusDikeyOlcuSagaCm;
            const double planKesitGapFromElevCm = 60.0;
            bool polyKesitYer = drawPolygonKesit
                && firstPoly != null && !firstPoly.IsEmpty
                && IsKolonKesitPoligonKesit(firstPoly, firstPoly.EnvelopeInternal);
            bool kesitOnly = emptyGorunus && polyKesitYer && !polygonArmView;
            double yanPay = polyKesitYer ? PoligonKesitTakimYanPayCm : 0.0;
            double ustPay = polyKesitYer ? PoligonKesitTakimUstPayCm : 0.0;
            double altPay = polyKesitYer ? PoligonKesitTakimAltPayCm : 0.0;
            double takimW = maxPlanW + 2.0 * yanPay;
            double takimH = maxPlanH + ustPay + altPay;
            int nKesitCol = 1;
            if (polyKesitYer && stories.Count > 1 && !onlyFloorIndex.HasValue)
            {
                double elevH = Math.Max(300.0, (zMax - zMin) * s);
                double gorH = Math.Max(elevH, PoligonKesitKompaktMaxYukseklikCm);
                int nSt = stories.Count;
                nKesitCol = 1;
                for (int c = 1; c <= nSt && c <= 6; c++)
                {
                    int nRow = (nSt + c - 1) / c;
                    double gh = nRow * takimH + Math.Max(0, nRow - 1) * PoligonKesitTakimAraCm;
                    nKesitCol = c;
                    if (gh <= gorH + 50.0) break;
                }
            }
            double planBand = (emptyGorunus && !polyKesitYer)
                ? 0.0
                : (polyKesitYer
                    ? nKesitCol * takimW + Math.Max(0, nKesitCol - 1) * PoligonKesitTakimAraCm
                        + PoligonKesitTakimGorunusSolBoslukCm
                    : Kolon50GorunusCiftOlcuAraCm + maxPlanW + planKesitGapFromElevCm);
            if (kesitOnly)
            {
                nameW = 36.0 * s;
                kotBand = 0.0;
            }
            else if (polygonArmView && emptyGorunus)
            {
                nameW = 0.0;
                kotBand = 0.0;
            }
            double X(double x) => origin.X + planBand + nameW + kotBand + (x - xMin) * s;
            double Y(double z) => origin.Y + 20.0 * s + (z - zMin) * s;
            double zAltKot = stories[0].zBot;
            if (onlyFloorIndex.HasValue && drawSi >= 0)
                zAltKot = stories[drawSi].zBot;
            _kolonDuseyLastYKolonAltKot = Y(zAltKot);
            _kolonDuseyLastYAntetAltRef = _kolonDuseyLastYKolonAltKot;
            if (temelSpans.Count > 0)
                _kolonDuseyLastYAntetAltRef = Y(temelSpans.Min(t => t.z0));
            else if (hatilSpans.Count > 0)
                _kolonDuseyLastYAntetAltRef = Y(hatilSpans.Min(t => t.z0));
            double xKesim0 = colLo - KolonDuseyKenarKesitSolCm;
            double xKesim1 = colHi + KolonDuseyKenarKesitSagCm;
            if (temelSpans.Count > 0)
            {
                xKesim0 = Math.Min(xKesim0, temelSpans.Min(t => t.x0));
                xKesim1 = Math.Max(xKesim1, temelSpans.Max(t => t.x1));
            }
            if (hatilSpans.Count > 0)
            {
                xKesim0 = Math.Min(xKesim0, hatilSpans.Min(t => t.x0));
                xKesim1 = Math.Max(xKesim1, hatilSpans.Max(t => t.x1));
            }
            _kolonDuseyLastKesimX0 = X(xKesim0);
            _kolonDuseyLastKesimX1 = X(xKesim1);

            void Ln(double ax, double ay, double bx, double by, string layer)
            {
                if (!IsFiniteCoord(ax) || !IsFiniteCoord(ay) || !IsFiniteCoord(bx) || !IsFiniteCoord(by))
                    return;
                if (string.IsNullOrEmpty(layer)) return;
                var line = new Line(new Point3d(ax, ay, 0), new Point3d(bx, by, 0));
                line.SetDatabaseDefaults();
                line.Layer = layer;
                AppendEntity(tr, btr, line);
            }

            // Kolon/perde gövdesi temel üstüne kadar iner (hatıl/subasman üstünde kesilmez).
            // Temel etriye üst kotu: hatıl üstü, yoksa subasman üstü, yoksa temel üst.
            double zShaftBot = stories[0].zBot;
            if (temelSpans.Count > 0)
                zShaftBot = temelSpans.Max(t => t.z1);
            double zDrawBot = zShaftBot;
            if (hatilSpans.Count > 0)
                zDrawBot = hatilSpans.Max(t => t.z1);
            else if (IsFiniteCoord(zSubasmanTop) && !kolonSubasmandaBiter)
                zDrawBot = zSubasmanTop;

            var etriyeKiris = new List<(double x0, double x1, double zb, double zt)>(sapKirisRuns);
            bool doDuseyAcilim = drawDuseyAcilim || (!skipDuseyDonati && !polygonArmView && !duseyAcilimOnly);
            if (duseyAcilimOnly)
            {
                double xAcilim = origin.X + 10.0 * s + KolonGorunusAcilimVeKotEkSagaCm;
                double xEnd = DrawKolonDuseyDonatiAcilim(
                    tr, btr, col, acilimStories, rot, X, Y, zDrawBot, temelSpans, etriyeKiris, xAcilim,
                    polygonArmView, acilimAdetCarpan, acilimByDiaOverride, onlyFloorIndex);
                if (!string.IsNullOrEmpty(polygonParcaEtiket))
                {
                    double yLab = Y(zMin) - 24.0 * s;
                    DrawPoligonKolGorunusTipEtiketleri(tr, btr, db,
                        0.5 * (xAcilim + xEnd), yLab, polygonParcaEtiket, s);
                }
                return Math.Max(KolonDuseyAcilimWidthCm, xEnd - origin.X + 20.0 * s);
            }

            if (kesitOnly)
            {
                int nSt = stories.Count;
                int nRow = nKesitCol > 0 ? (nSt + nKesitCol - 1) / nKesitCol : nSt;
                if (onlyFloorIndex.HasValue) nRow = 1;
                double yGridBot = Y(onlyFloorIndex.HasValue && drawSi >= 0 ? stories[drawSi].zBot : zShaftBot);
                int placeI = 0;
                for (int si = 0; si < nSt; si++)
                {
                    if (onlyFloorIndex.HasValue && stories[si].floorIndex != onlyFloorIndex.Value)
                        continue;
                    var st = stories[si];
                    Geometry overlayPoly = null;
                    int overlayFloor = -1;
                    if (si + 1 < stories.Count)
                    {
                        var up = stories[si + 1];
                        if (KolonKesitPlanFarkli(st.poly, up.poly, st.majorDeg))
                        {
                            overlayPoly = up.poly;
                            overlayFloor = up.floorIndex;
                        }
                    }
                    double zSofPlan = KolonNetYukseklikUstKot(etriyeKiris, st.lo, st.hi, st.zBot, st.zTop);
                    double h16Plan = st.zTop - zSofPlan;
                    if (h16Plan < 6.0) h16Plan = 6.0;
                    Geometry kesitPoly = firstPoly;
                    double kesitAng = kesitAngPoly;
                    var flKesit = st.floorIndex >= 0 && st.floorIndex < _model.Floors.Count
                        ? _model.Floors[st.floorIndex] : firstColFloor;
                    var fullKesit = flKesit != null
                        ? GetColumnPolygonForTable(flKesit, KdCol(col, st.floorIndex), 0, 0, gf) : null;
                    if (fullKesit != null && !fullKesit.IsEmpty) kesitPoly = fullKesit;
                    int colI = placeI % nKesitCol;
                    int rowI = placeI / nKesitCol;
                    placeI++;
                    double xKesit = origin.X + (colI + 1) * takimW + colI * PoligonKesitTakimAraCm
                        - PoligonKesitTakimSolaKaydirCm;
                    double yKesit = yGridBot + rowI * (takimH + PoligonKesitTakimAraCm) + altPay + maxPlanH;
                    DrawKolonDuseyFloorPlanKesit(
                        tr, btr, kesitPoly, kesitAng,
                        xKesit, yKesit,
                        st.floorIndex, KdColNo(col, st.floorIndex), overlayPoly, overlayFloor, h16Plan,
                        null, st.zBot, st.zTop, null, st.zBot, false);
                }
                double gridH = nRow * takimH + Math.Max(0, nRow - 1) * PoligonKesitTakimAraCm;
                double gridW = nKesitCol * takimW + Math.Max(0, nKesitCol - 1) * PoligonKesitTakimAraCm;
                return gridW + PoligonKesitTakimGorunusSolBoslukCm;
            }

            var segs = new GorunusLineBag();
            for (int i = 0; i < stories.Count; i++)
            {
                if (onlyFloorIndex.HasValue && stories[i].floorIndex != onlyFloorIndex.Value)
                    continue;
                var st = stories[i];
                double y0 = Y(i == 0 ? zShaftBot : st.zBot);
                double zTopDraw = st.zTop;
                if (onlyFloorIndex.HasValue)
                    zTopDraw = KolonDuseyYukariCikanDonatiZ(stories, i, etriyeKiris, rot, col, polygonArmView);
                double y1 = Y(zTopDraw);
                string shaftLayer = StoryIsDepremPerde(st.poly, rot) ? LayerPerde : LayerKolon;
                // KOLONDUSEY2: üstte kesit değişerek farklı isimli kolon/perde biniyorsa (S1-40 → SC-39)
                // kat üstünden yukarı uzanan kısım üst katın kesitiyle çizilir.
                bool ustKesitFarkli = onlyFloorIndex.HasValue && i + 1 < stories.Count && zTopDraw > st.zTop + 1.0
                    && KdColNo(col, st.floorIndex) != KdColNo(col, stories[i + 1].floorIndex)
                    && (Math.Abs(stories[i + 1].lo - st.lo) > 2.0 || Math.Abs(stories[i + 1].hi - st.hi) > 2.0);
                if (ustKesitFarkli)
                {
                    var up = stories[i + 1];
                    double yJ = Y(st.zTop);
                    string upLayer = StoryIsDepremPerde(up.poly, rot) ? LayerPerde : LayerKolon;
                    segs.AddV(X(st.lo), y0, yJ, shaftLayer, KenarYHoles(Y, st.lo, st.hi, left: true, beamKenar));
                    segs.AddV(X(st.hi), y0, yJ, shaftLayer, KenarYHoles(Y, st.lo, st.hi, left: false, beamKenar));
                    segs.AddV(X(up.lo), yJ, y1, upLayer, null);
                    segs.AddV(X(up.hi), yJ, y1, upLayer, null);
                    if (Math.Abs(up.lo - st.lo) > 2.0)
                        segs.AddH(X(Math.Min(st.lo, up.lo)), X(Math.Max(st.lo, up.lo)), yJ, shaftLayer, null);
                    if (Math.Abs(up.hi - st.hi) > 2.0)
                        segs.AddH(X(Math.Min(st.hi, up.hi)), X(Math.Max(st.hi, up.hi)), yJ, shaftLayer, null);
                    segs.AddH(X(up.lo), X(up.hi), y1, LayerKesitSiniri, null);
                    continue;
                }
                segs.AddV(X(st.lo), y0, y1, shaftLayer, KenarYHoles(Y, st.lo, st.hi, left: true, beamKenar));
                segs.AddV(X(st.hi), y0, y1, shaftLayer, KenarYHoles(Y, st.lo, st.hi, left: false, beamKenar));
                if (!onlyFloorIndex.HasValue && i + 1 < stories.Count)
                {
                    var up = stories[i + 1];
                    double yJ = Y(st.zTop);
                    string jointLayer = (StoryIsDepremPerde(st.poly, rot) || StoryIsDepremPerde(up.poly, rot)) ? LayerPerde : LayerKolon;
                    if (Math.Abs(up.lo - st.lo) > 2.0)
                        segs.AddH(X(Math.Min(st.lo, up.lo)), X(Math.Max(st.lo, up.lo)), yJ, jointLayer, null);
                    if (Math.Abs(up.hi - st.hi) > 2.0)
                        segs.AddH(X(Math.Min(st.hi, up.hi)), X(Math.Max(st.hi, up.hi)), yJ, jointLayer, null);
                }
                else
                    segs.AddH(X(st.lo), X(st.hi), y1,
                        onlyFloorIndex.HasValue ? LayerKesitSiniri : shaftLayer, null);
            }
            segs.Flush(tr, btr);

            double FaceAt(bool left, double zb, double zt)
            {
                double zm = 0.5 * (zb + zt);
                if (onlyFloorIndex.HasValue && drawSi >= 0)
                {
                    var stDraw = stories[drawSi];
                    if (zm >= stDraw.zBot - 2.0 && zm <= zMax + 2.0)
                        return left ? stDraw.lo : stDraw.hi;
                    return left ? colLo : colHi;
                }
                for (int i = stories.Count - 1; i >= 0; i--)
                {
                    var st = stories[i];
                    if (zm >= st.zBot - 2.0 && zm <= st.zTop + 2.0)
                        return left ? st.lo : st.hi;
                }
                return left ? colLo : colHi;
            }
            DrawKenarSpanOutlines(Ln, X, Y, colLo, colHi, wallKenar, LayerPerde,
                KolonDuseyKenarKesitSolCm, KolonDuseyKenarKesitSagCm, mergeStories: true, FaceAt,
                zKatKatUstKesim);
            DrawKenarSpanOutlines(Ln, X, Y, colLo, colHi, beamKenar, LayerKiris,
                KolonDuseyKenarKesitSolCm, KolonDuseyKenarKesitSagCm, mergeStories: false, FaceAt);
            // Bindirmeyi kısaltan kotu düşük kiriş görünüşte yoksa kesiti KESIT SINIRI'na işlenir.
            if (onlyFloorIndex.HasValue && drawSi >= 0
                && KolonKatBindirmeYetersiz(stories, drawSi, etriyeKiris, col, zDrawBot))
            {
                var stKes = stories[drawSi];
                DrawKolonGorunusGizliKirisKesiti(tr, btr, etriyeKiris, beamKenar,
                    stKes.lo, stKes.hi, drawSi == 0 ? zDrawBot : stKes.zBot, stKes.zTop, X, Y);
            }
            // Etriye / düşey donatı: tüm saplanan kirişler (görünüş süzgeci yok).
            if (!skipDuseyDonati)
            {
                DrawKolonGorunusDuseyDonatilar(tr, btr, col, stories, rot, X, Y, zDrawBot, temelSpans, etriyeKiris, polygonArmView, onlyFloorIndex);
                DrawPerdeGorunusDuseyDonatilar(tr, btr, col, stories, rot, X, Y, zDrawBot, temelSpans, etriyeKiris, polygonArmView, onlyFloorIndex);
                // KOLONDUSEY2: görünüşün altına düşey donatı ara mesafeleri.
                if (onlyFloorIndex.HasValue && drawSi >= 0)
                {
                    DrawKolonDuseyGorunusDonatiAraOlcu(
                        tr, btr,
                        KolonDuseyGorunusBarXs(col, stories, drawSi, rot, polygonArmView),
                        X, _kolonDuseyLastYAntetAltRef);
                }
            }
            var etriyeZs = new List<double>();
            var etriyeBolgeler = new List<(double zLo, double zHi, int sCm, int diaMm)>();
            var govdeYatayBolgeler = new List<(double zLo, double zHi, int sCm, int diaMm)>();
            if (!emptyGorunus || polygonArmView)
            {
                DrawKolonGorunusEtriyeler(tr, btr, col, stories, rot, X, Y, zDrawBot, etriyeKiris, Ln, temelSpans, etriyeZs, etriyeBolgeler, polygonArmView, onlyFloorIndex);
                DrawPerdeGorunusEtriyeler(tr, btr, col, stories, rot, X, Y, zDrawBot, etriyeKiris, Ln, temelSpans, etriyeZs, etriyeBolgeler, govdeYatayBolgeler, polygonArmView, onlyFloorIndex);
            }

            var katHizaZs = new HashSet<double>();
            foreach (var st in stories)
            {
                if (onlyFloorIndex.HasValue && st.floorIndex != onlyFloorIndex.Value) continue;
                katHizaZs.Add(Math.Round(st.zBot, 3));
                katHizaZs.Add(Math.Round(st.zTop, 3));
            }
            if (temelSpans.Count > 0)
            {
                katHizaZs.Add(Math.Round(temelSpans.Min(t => t.z0), 3));
                katHizaZs.Add(Math.Round(temelSpans.Max(t => t.z1), 3));
            }
            if (hatilSpans.Count > 0)
                katHizaZs.Add(Math.Round(hatilSpans.Max(t => t.z1), 3));
            if (IsFiniteCoord(zSubasmanTop))
                katHizaZs.Add(Math.Round(zSubasmanTop, 3));

            // Hatıl önce (arka), temel sonra (ön planda). Hatıl gövdesi temel altına çizilmez.
            // Çıkıntı finişi: hatıl/subasman varsa temel alttan üst kota tek Line (parçalı değil).
            double zTemelUstClip = temelSpans.Count > 0 ? temelSpans.Max(t => t.z1) : double.NegativeInfinity;
            double zCikintiFinisTop = double.NaN;
            if (hatilSpans.Count > 0)
                zCikintiFinisTop = hatilSpans.Max(t => t.z1);
            else if (IsFiniteCoord(zSubasmanTop))
                zCikintiFinisTop = zSubasmanTop;
            bool tekCikintiFinis = IsFiniteCoord(zCikintiFinisTop) && temelSpans.Count > 0;

            if (hatilSpans.Count > 0)
            {
                double zHbRaw = hatilSpans.Min(t => t.z0);
                double zHt = hatilSpans.Max(t => t.z1);
                double zHb = IsFiniteCoord(zTemelUstClip) ? Math.Max(zHbRaw, zTemelUstClip) : zHbRaw;
                if (zHt - zHb >= 1.0)
                {
                    double hx0 = Math.Min(hatilSpans.Min(t => t.x0), colLo - KolonDuseyKenarKesitSolCm);
                    double hx1 = Math.Max(hatilSpans.Max(t => t.x1), colHi + KolonDuseyKenarKesitSagCm);
                    bool hatilBotOnTemelTop = IsFiniteCoord(zTemelUstClip)
                        && Math.Abs(zHb - zTemelUstClip) < 1.0;
                    if (!hatilBotOnTemelTop)
                    {
                        Ln(X(hx0), Y(zHb), X(colLo), Y(zHb), LayerTemelHatiliKesit);
                        Ln(X(colHi), Y(zHb), X(hx1), Y(zHb), LayerTemelHatiliKesit);
                    }
                    Ln(X(hx0), Y(zHt), X(colLo), Y(zHt), LayerTemelHatiliKesit);
                    Ln(X(colHi), Y(zHt), X(hx1), Y(zHt), LayerTemelHatiliKesit);
                    if (!tekCikintiFinis)
                    {
                        Ln(X(hx0), Y(zHb), X(hx0), Y(zHt), LayerKesitSiniri);
                        Ln(X(hx1), Y(zHb), X(hx1), Y(zHt), LayerKesitSiniri);
                    }
                }
            }
            if (temelSpans.Count > 0)
            {
                double zTb0 = temelSpans.Min(t => t.z0);
                double zTt0 = temelSpans.Max(t => t.z1);
                double fx0 = colLo - KolonDuseyKenarKesitSolCm;
                double fx1 = colHi + KolonDuseyKenarKesitSagCm;
                string temelLayer = kirisUstu ? LayerKiris : LayerTemelBeykent;
                Ln(X(fx0), Y(zTb0), X(fx1), Y(zTb0), temelLayer);
                Ln(X(fx0), Y(zTt0), X(colLo), Y(zTt0), temelLayer);
                Ln(X(colHi), Y(zTt0), X(fx1), Y(zTt0), temelLayer);
                if (tekCikintiFinis)
                {
                    Ln(X(fx0), Y(zTb0), X(fx0), Y(zCikintiFinisTop), LayerKesitSiniri);
                    Ln(X(fx1), Y(zTb0), X(fx1), Y(zCikintiFinisTop), LayerKesitSiniri);
                }
                else
                {
                    Ln(X(fx0), Y(zTb0), X(fx0), Y(zTt0), LayerKesitSiniri);
                    Ln(X(fx1), Y(zTb0), X(fx1), Y(zTt0), LayerKesitSiniri);
                }
            }

            // Subasman döşemesi çizimi (toplama yukarıda; hatıl şartı yok).
            if (subasmanSpans.Count > 0)
            {
                double zSb0 = subasmanSpans.Min(d => d.z0);
                double zSb1 = subasmanSpans.Max(d => d.z1);
                if (zSb1 - zSb0 >= 0.5)
                {
                    double sx0 = colLo - KolonDuseyKenarKesitSolCm;
                    double sx1 = colHi + KolonDuseyKenarKesitSagCm;
                    Ln(X(sx0), Y(zSb0), X(colLo), Y(zSb0), LayerDosemeGovde);
                    Ln(X(colHi), Y(zSb0), X(sx1), Y(zSb0), LayerDosemeGovde);
                    Ln(X(sx0), Y(zSb1), X(colLo), Y(zSb1), LayerDosemeGovde);
                    Ln(X(colHi), Y(zSb1), X(sx1), Y(zSb1), LayerDosemeGovde);
                    if (!tekCikintiFinis)
                    {
                        Ln(X(sx0), Y(zSb0), X(sx0), Y(zSb1), LayerKesitSiniri);
                        Ln(X(sx1), Y(zSb0), X(sx1), Y(zSb1), LayerKesitSiniri);
                    }
                }
            }

            var kotZs = new List<double>();
            if (temelSpans.Count > 0)
            {
                kotZs.Add(temelSpans.Min(t => t.z0));
                kotZs.Add(temelSpans.Max(t => t.z1));
            }
            if (hatilSpans.Count > 0)
            {
                kotZs.Add(hatilSpans.Min(t => t.z0));
                kotZs.Add(hatilSpans.Max(t => t.z1));
            }
            // Subasman: alt kot kotlandırılmaz. Üst kot: hatıl yoksa her zaman; hatıl varsa farklıysa.
            if (subasmanSpans.Count > 0 && IsFiniteCoord(zSubasmanTop))
            {
                bool needSbKot = hatilSpans.Count == 0
                    || !IsFiniteCoord(zSubasmanRef)
                    || Math.Abs(zSubasmanTop - zSubasmanRef) > 2.0;
                if (needSbKot && !kolonSubasmandaBiter)
                    kotZs.Add(zSubasmanTop);
            }
            foreach (var st in stories)
            {
                if (onlyFloorIndex.HasValue && st.floorIndex != onlyFloorIndex.Value) continue;
                kotZs.Add(st.zBot);
                kotZs.Add(st.zTop);
            }
            double yMax = Y(zMax);
            double zTb = temelSpans.Count > 0
                ? temelSpans.Min(t => t.z0)
                : (hatilSpans.Count > 0
                    ? hatilSpans.Min(t => t.z0)
                    : (onlyFloorIndex.HasValue && drawSi >= 0 ? stories[drawSi].zBot : stories[0].zBot));
            double zTt = temelSpans.Count > 0
                ? temelSpans.Max(t => t.z1)
                : (hatilSpans.Count > 0 ? hatilSpans.Max(t => t.z1) : zTb);
            // Hatıl üst kotu ölçü zincirinde kat üstü gibi yer alır.
            var storyTops = onlyFloorIndex.HasValue && drawSi >= 0
                ? new List<double> { stories[drawSi].zBot, stories[drawSi].zTop }
                : stories.Select(st => st.zTop).ToList();
            if (hatilSpans.Count > 0)
                storyTops.Insert(0, hatilSpans.Max(t => t.z1));
            else if (IsFiniteCoord(zSubasmanTop) && !kolonSubasmandaBiter)
                storyTops.Insert(0, zSubasmanTop);
            var kenarZsRight = new List<double>();
            var kenarZsLeft = new List<double>();
            CollectKenarSideZs(beamKenar, wallKenar, colLo, colHi, left: false, kenarZsRight);
            CollectKenarSideZs(beamKenar, wallKenar, colLo, colHi, left: true, kenarZsLeft);
            double olcuFaceLo = onlyFloorIndex.HasValue && drawSi >= 0 ? stories[drawSi].lo : stories[stories.Count - 1].lo;
            double olcuFaceHi = onlyFloorIndex.HasValue && drawSi >= 0 ? stories[drawSi].hi : stories[stories.Count - 1].hi;
            DrawPerdeGorunusOlculer(
                tr, btr, X(olcuFaceLo), X(olcuFaceHi), Y, zTb, zTt, storyTops, yMax,
                null, temelSpans.Count > 0 || hatilSpans.Count > 0, kenarZsRight, kenarZsLeft, X(colLo), X(colHi), etriyeZs, etriyeBolgeler, govdeYatayBolgeler,
                onlyFloorIndex.HasValue ? KolonDuseyOlcuCizimCm(KolonDuseyKatUstGenislikOlcuAsagiCm) : 0.0);
            double xOlcuSag = X(colHi) + KolonDuseyGorunusSagOlcuYiginCm(
                govdeYatayBolgeler != null && govdeYatayBolgeler.Count > 0);
            double xDonatiSag = xOlcuSag;
            if (doDuseyAcilim)
            {
                double xAcilim = xOlcuSag + KolonDuseyAcilimGapFromOlcuCm + KolonGorunusAcilimVeKotEkSagaCm;
                xDonatiSag = DrawKolonDuseyDonatiAcilim(
                    tr, btr, col, acilimStories, rot, X, Y, zDrawBot, temelSpans, etriyeKiris, xAcilim,
                    polygonArmView, acilimAdetCarpan, acilimByDiaOverride, onlyFloorIndex);
                if (!string.IsNullOrEmpty(polygonAcilimEtiket))
                {
                    double yLabA = Y(zMin) - 24.0 * s;
                    DrawBeamLabel(tr, btr, db, new Point3d(0.5 * (xAcilim + xDonatiSag), yLabA, 0),
                        polygonAcilimEtiket, 12.0 * s, 0.0, LayerYazi, useMiddleCenter: true, colorAci: 14);
                }
            }
            double apexKotX = xDonatiSag + KolonDuseyKotAcilimSagCm
                + (doDuseyAcilim ? 0.0 : KolonGorunusAcilimVeKotEkSagaCm);
            if (!skipKot)
            {
                DrawPerdeGorunusKots(tr, btr, apexKotX, Y, kotZs, xIsApex: true);
                double xKotLeft = apexKotX - KolonDuseyOlcuCizimCm(KesitKotExtTowardSectionCm);
                var katIdByZ = new Dictionary<double, string>();
                void PutKatId(double z, string id)
                {
                    if (string.IsNullOrWhiteSpace(id)) return;
                    double k = Math.Round(z, 3);
                    if (!katIdByZ.ContainsKey(k))
                        katIdByZ[k] = id.Trim();
                }
                if (temelSpans.Count > 0)
                    PutKatId(temelSpans.Max(t => t.z1), kirisUstu ? KolonDuseyOturduguKirisEtiket : "TEMEL");
                if (hatilSpans.Count > 0)
                    PutKatId(hatilSpans.Max(t => t.z1), "TEMEL HATILI");
                else if (IsFiniteCoord(zSubasmanTop))
                    PutKatId(zSubasmanTop, "SUBASMAN");
                for (int si = 0; si < stories.Count; si++)
                {
                    if (onlyFloorIndex.HasValue && stories[si].floorIndex != onlyFloorIndex.Value)
                        continue;
                    var fl = FloorAtIndex(stories[si].floorIndex);
                    PutKatId(stories[si].zTop, FormatKalipSchematicAntetFloorName(fl));
                }
                var kolonAltKotuZs = new HashSet<double>();
                foreach (var st in stories)
                {
                    if (onlyFloorIndex.HasValue && st.floorIndex != onlyFloorIndex.Value)
                        continue;
                    kolonAltKotuZs.Add(Math.Round(st.zBot, 3));
                }
                foreach (var zKat in katHizaZs)
                {
                    double faceLo = FaceAt(true, zKat - 1.0, zKat + 1.0);
                    double faceHi = FaceAt(false, zKat - 1.0, zKat + 1.0);
                    double x0 = X(faceLo);
                    if (onlyFloorIndex.HasValue
                        && kolonAltKotuZs.Contains(Math.Round(zKat, 3)))
                    {
                        x0 = X(faceLo - KolonDuseyKenarKesitSolCm);
                    }
                    double x1 = xKotLeft - KolonDuseyKatHizaKenarBoslukCm;
                    if (x1 - x0 >= 2.0)
                        Ln(x0, Y(zKat), x1, Y(zKat), LayerKesitGorunus);
                    if (katIdByZ.TryGetValue(Math.Round(zKat, 3), out string katId))
                    {
                        double hTxt = 8.0 * s;
                        double sagCm = string.Equals(katId, "TEMEL", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(katId, "TEMEL HATILI", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(katId, KolonDuseyOturduguKirisEtiket, StringComparison.OrdinalIgnoreCase)
                            ? 40.0 : 30.0;
                        double xTxt = X(faceHi) + sagCm * s + 10.0 * s;
                        double yTxt = Y(zKat) - 2.0 * s - hTxt - 5.0 * s + KolonDuseyOlcuCizimCm(10.0);
                        DrawBeamLabel(tr, btr, db, new Point3d(xTxt, yTxt, 0),
                            katId, hTxt, 0.0, LayerYazi, bottomLeftAligned: true);
                    }
                }
            }

            if (!emptyGorunus)
            {
                for (int si = 0; si < stories.Count; si++)
                {
                    if (onlyFloorIndex.HasValue && stories[si].floorIndex != onlyFloorIndex.Value)
                        continue;
                    var st = stories[si];
                    Geometry overlayPoly = null;
                    int overlayFloor = -1;
                    if (si + 1 < stories.Count)
                    {
                        var up = stories[si + 1];
                        if (KolonKesitPlanFarkli(st.poly, up.poly, st.majorDeg))
                        {
                            overlayPoly = up.poly;
                            overlayFloor = up.floorIndex;
                        }
                    }
                    double zSofPlan = KolonNetYukseklikUstKot(etriyeKiris, st.lo, st.hi, st.zBot, st.zTop);
                    double h16Plan = st.zTop - zSofPlan;
                    if (h16Plan < 6.0) h16Plan = 6.0;
                    double zEtAdetBot = st.zBot;
                    if (si == 0 && etriyeZs != null && etriyeZs.Count > 0)
                    {
                        double zMinEt = etriyeZs[0];
                        foreach (double z in etriyeZs)
                        {
                            if (z < zMinEt) zMinEt = z;
                        }
                        if (zMinEt < zEtAdetBot - 0.5)
                            zEtAdetBot = zMinEt;
                    }
                    // Gövde yatay / çiroz: ilk katta temel üstünden kat üstüne.
                    double zGvAdetBot = st.zBot;
                    if (si == 0 && temelSpans.Count > 0)
                        zGvAdetBot = temelSpans.Max(t => t.z1);
                    Geometry kesitPoly = st.poly;
                    double kesitAng = st.majorDeg;
                    if (drawPolygonKesit)
                    {
                        var flKesit = st.floorIndex >= 0 && st.floorIndex < _model.Floors.Count
                            ? _model.Floors[st.floorIndex] : firstColFloor;
                        var fullKesit = flKesit != null
                            ? GetColumnPolygonForTable(flKesit, KdCol(col, st.floorIndex), 0, 0, gf) : null;
                        if (fullKesit == null || fullKesit.IsEmpty) fullKesit = firstPoly;
                        kesitPoly = fullKesit;
                        if (fullKesit != null && !fullKesit.IsEmpty
                            && IsKolonKesitPoligonKesit(fullKesit, fullKesit.EnvelopeInternal))
                            kesitAng = PoligonKesitPlanaYakinAciDeg(col.AngleDeg);
                        else if (fullKesit != null && !fullKesit.IsEmpty)
                        {
                            var pcK = fullKesit.Centroid;
                            kesitAng = ResolveKolonMajorAngleDeg(fullKesit, col.AngleDeg, pcK.X, pcK.Y);
                        }
                    }
                    double xKesit = X(st.lo) - KolonDuseyKesitSoldaCm;
                    double yKesit = Y(st.zTop) - KolonDuseyKesitUstKottanAsagiCm;
                    if (polyKesitYer && nKesitCol > 1)
                        xKesit -= (si % nKesitCol) * (takimW + PoligonKesitTakimAraCm);
                    var takimOnceK = _kolonDuseyTakimCapture != null && onlyFloorIndex.HasValue
                        ? SnapshotKolon50BtrIds(btr) : null;
                    DrawKolonDuseyFloorPlanKesit(
                        tr, btr, kesitPoly, kesitAng,
                        xKesit,
                        yKesit,
                        st.floorIndex, KdColNo(col, st.floorIndex), overlayPoly, overlayFloor, h16Plan,
                        etriyeBolgeler, zGvAdetBot, st.zTop, etriyeZs, zEtAdetBot, polygonArmView);
                    if (takimOnceK != null) CaptureKolonDuseyTakim(btr, takimOnceK);
                }
            }

            if (!string.IsNullOrEmpty(polygonParcaEtiket))
            {
                double xLab = 0.5 * (X(stories[0].lo) + X(stories[0].hi));
                double yLab = Y(zMin) - 24.0 * s;
                DrawPoligonKolGorunusTipEtiketleri(tr, btr, db, xLab, yLab, polygonParcaEtiket, s);
            }

            if (polygonArmView && emptyGorunus)
            {
                double xRight = Math.Max(X(xMax), xOlcuSag);
                if (doDuseyAcilim)
                    xRight = Math.Max(xRight, xDonatiSag);
                if (!skipKot)
                    xRight = Math.Max(xRight, apexKotX + 40.0 * s);
                return Math.Max(40.0 * s, xRight - origin.X);
            }

            return planBand + nameW + kotBand + (xMax - xMin) * s
                + PerdeGorunusSagTasimCm + KolonDuseyGorunusSagOlcuYiginCm(true)
                + (doDuseyAcilim ? KolonDuseyAcilimGapFromOlcuCm + KolonDuseyAcilimWidthCm : 0.0)
                + KolonDuseyKotAcilimSagCm
                + KolonGorunusAcilimVeKotEkSagaCm;
        }

        /// <summary>
        /// Görünüş sağı: düşey donatı açılımı (kolon / perde / perde başlığı).
        /// En sağ ölçüden sonra; kotlar en sağ donatı çizgisinden 60 cm sağda.
        /// Dönen değer: çizilen en sağ düşey donatı çizgisinin X’i.
        /// </summary>
        private double DrawKolonDuseyDonatiAcilim(
            Transaction tr,
            BlockTableRecord btr,
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            Func<double, double> X,
            Func<double, double> Y,
            double zDrawBot,
            List<(double x0, double x1, double z0, double z1)> temelSpans,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            double x0,
            bool polygonArmView = false,
            int acilimAdetCarpan = 1,
            Dictionary<int, SortedDictionary<int, int>> byDiaOverride = null,
            int? onlyFloorIndex = null)
        {
            if (tr == null || btr == null || col == null || stories == null || stories.Count == 0 || Y == null)
                return x0;
            const double pas = 4.0;
            const double rBend = 2.0;
            const double k90 = 0.41421356237;
            const double txtH = 10.0;
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            bool hasTemel = temelSpans != null && temelSpans.Count > 0;
            double zTemelBot = hasTemel ? temelSpans.Min(t => t.z0) : stories[0].zBot;
            ObjectId dimId = GetOrCreatePlanOlcuDimStyle(tr, btr.Database, 10.0, 1.0, PlanOlcuDonatiDimStyleName);

            void DimZ(double xFace, double za, double zb, double xLine)
            {
                if (Math.Abs(zb - za) < 2.0) return;
                if (!IsFiniteCoord(xFace) || !IsFiniteCoord(za) || !IsFiniteCoord(zb) || !IsFiniteCoord(xLine))
                    return;
                double ya = Y(Math.Min(za, zb));
                double yb = Y(Math.Max(za, zb));
                if (!IsFiniteCoord(ya) || !IsFiniteCoord(yb) || Math.Abs(yb - ya) < 1e-3) return;
                var dim = new AlignedDimension(
                    new Point3d(xFace, ya, 0), new Point3d(xFace, yb, 0),
                    new Point3d(xLine, (ya + yb) * 0.5, 0), "", dimId)
                {
                    Layer = LayerOlcu,
                    LineWeight = LineWeight.LineWeight020
                };
                try { dim.DimfxlenOn = true; } catch { }
                try { dim.Dimfxlen = 18.0; } catch { }
                AppendEntity(tr, btr, dim);
            }

            void Label(double x, double zMid, int n, int dia, double L, bool filizTag = false)
            {
                string s = string.Format(CultureInfo.InvariantCulture, "{0}\u00F8{1} L={2:0}", n, dia, L);
                if (filizTag) s += " FILIZ";
                s = WithGrupKolonCarpani(s);
                DrawBeamLabel(tr, btr, btr.Database, new Point3d(
                    x - 12.0 + KolonDuseyAcilimDuseyEtiketSagaCm + KolonDuseyOlcuCizimCm(10.0),
                    Y(zMid), 0),
                    s, txtH, Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
            }

            var kinds = new int[stories.Count]; // 0 kolon, 1 perde, 2 başlık
            var bindirmeYetersiz = new bool[stories.Count]; // net yükseklik kısa: perde düzeni
            var th = new double[stories.Count];
            var byDia = new SortedDictionary<int, int>[stories.Count];
            var faceBars = new List<(double x, int dia)>[stories.Count];
            var allPtsDia = new List<(Point2d p, int dia)>[stories.Count];
            var env = new Envelope[stories.Count];
            for (int i = 0; i < stories.Count; i++)
            {
                th[i] = 25.0;
                byDia[i] = new SortedDictionary<int, int>();
                faceBars[i] = new List<(double x, int dia)>();
                allPtsDia[i] = new List<(Point2d p, int dia)>();
                var st = stories[i];
                if (st.poly == null || st.poly.IsEmpty) continue;
                Geometry g;
                try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
                catch { g = st.poly; }
                var e = g.EnvelopeInternal;
                env[i] = e;
                bool polyKesit = IsKolonKesitPoligonKesit(g, e);
                double longCm = Math.Max(e.Width, e.Height);
                double shortCm = Math.Min(e.Width, e.Height);
                th[i] = Math.Max(8.0, shortCm > 1.0 ? shortCm : 25.0);
                // Poligon (tam kesit): finiş gönyesi zarfın kısa kenarına değil kol kalınlığına
                // (en büyük parçanın kısa kenarı) göre — L 440×100 → 30 cm kol.
                if (polyKesit)
                {
                    double kolTh = 0.0, kolA = 0.0;
                    foreach (var rc in CollectKolonPoligonParcaDortgenleri(g))
                    {
                        double w = rc.x1 - rc.x0, h = rc.y1 - rc.y0, a = w * h;
                        if (a > kolA) { kolA = a; kolTh = Math.Min(w, h); }
                    }
                    if (kolTh > 1.0) th[i] = Math.Max(8.0, kolTh);
                }
                if (polyKesit)
                    kinds[i] = 2;
                else if (IsDepremPerdeBoyOrani(longCm, shortCm)) kinds[i] = 1;
                else if (KolonDuseyArmStory(col, st.floorIndex, polygonArmView)
                    || (shortCm > 1.0 && shortCm < KolonKesitPerdeBasligiMaxKenarCm - 0.01
                        && longCm < KolonKesitPerdeMinBoyOrani * shortCm - 0.01))
                    kinds[i] = 2;
                // Sahanlık gibi kotu düşük bir kiriş net yüksekliği kısaltınca bindirme orta
                // 1/3'e sığmaz, ℓb tam verilemez: donatı perde düzeninde (alt kottan, 1,50 ℓb).
                if (kinds[i] == 0 && KolonKatPerdeDuzeninde(stories, i, beamRuns, col, zDrawBot))
                {
                    kinds[i] = 2;
                    bindirmeYetersiz[i] = true;
                }
                string donati = null;
                if (_kolonDuseyGpr != null && _model?.Floors != null)
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                        _kolonDuseyGpr, _model.Floors, st.floorIndex, KdColNo(col, st.floorIndex), out _, out donati, out _);
                if (!KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(donati, out byDia[i]) || byDia[i].Count == 0)
                {
                    int dia0 = 14;
                    KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                    if (d >= 6) dia0 = d;
                    int n0 = kinds[i] == 1 ? 18 : 8;
                    byDia[i] = new SortedDictionary<int, int> { [dia0] = n0 };
                }
                var colFi = KdCol(col, st.floorIndex);
                Geometry fullF = TryGetKolonFloorPolygon(st.floorIndex, colFi) ?? st.poly;
                if (polyKesit || KolonDuseyArmStory(col, st.floorIndex, polygonArmView))
                {
                    // Poligon kesit (tam veya kol görünüşü): düşeyleri atlama — üst kolona eşleşme/filiz için gerekli.
                    Geometry viewP = KolonDuseyArmStory(col, st.floorIndex, polygonArmView) ? st.poly : fullF;
                    faceBars[i] = CollectPoligonArmGorunusBars(fullF, viewP, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                    allPtsDia[i] = new List<(Point2d p, int dia)>(faceBars[i].Count);
                    byDia[i] = CollectPoligonArmKesitAdetByDia(fullF, viewP, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                    if (byDia[i] == null || byDia[i].Count == 0)
                    {
                        byDia[i] = new SortedDictionary<int, int>();
                        for (int k = 0; k < faceBars[i].Count; k++)
                        {
                            int d = faceBars[i][k].dia >= 6 ? faceBars[i][k].dia : 14;
                            if (!byDia[i].ContainsKey(d)) byDia[i][d] = 0;
                            byDia[i][d]++;
                        }
                    }
                    for (int k = 0; k < faceBars[i].Count; k++)
                    {
                        int d = faceBars[i][k].dia >= 6 ? faceBars[i][k].dia : 14;
                        allPtsDia[i].Add((new Point2d(faceBars[i][k].x, 0.5 * (e.MinY + e.MaxY)), d));
                    }
                    // Üst gönye için kolun kısa kesit boyunu koru; görünüşteki
                    // donatıların X yayılımı kolun boyudur, kalınlığı değildir.
                }
                else if (kinds[i] == 1)
                {
                    faceBars[i] = CollectPerdeGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));
                    allPtsDia[i] = CollectPerdeKesitBarPoints(e, st.floorIndex, KdColNo(col, st.floorIndex))
                        ?? new List<(Point2d p, int dia)>();
                    OverlayPerdeKesitDuseyAdet(byDia[i], e, st.floorIndex, KdColNo(col, st.floorIndex));
                }
                else
                {
                    faceBars[i] = CollectKolonGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));
                    allPtsDia[i] = CollectKolonKesitBarPointsWithDia(e, st.floorIndex, KdColNo(col, st.floorIndex));
                    OverlayKolonBaslikDuseyAdet(st.floorIndex, KdColNo(col, st.floorIndex), ref byDia[i]);
                }
                if (byDiaOverride != null && byDiaOverride.TryGetValue(st.floorIndex, out var ovDia) && ovDia != null && ovDia.Count > 0)
                    byDia[i] = ovDia;
            }

            if (acilimAdetCarpan > 1 && byDiaOverride == null)
            {
                for (int i = 0; i < byDia.Length; i++)
                {
                    if (byDia[i] == null || byDia[i].Count == 0) continue;
                    var keys = new List<int>(byDia[i].Keys);
                    for (int k = 0; k < keys.Count; k++)
                        byDia[i][keys[k]] *= acilimAdetCarpan;
                }
            }

            int ScaleFace(int facePart, int faceAll, int gprN)
            {
                if (facePart <= 0) return 0;
                if (faceAll <= 0 || gprN <= 0) return facePart;
                int s = (int)Math.Round(facePart * (double)gprN / faceAll);
                if (s < 1) s = 1;
                if (gprN > 0 && s > gprN) s = gprN;
                return s;
            }

            var diaOrder = new List<int>();
            foreach (var d in byDia)
            {
                if (d == null) continue;
                foreach (int k in d.Keys)
                    if (!diaOrder.Contains(k)) diaOrder.Add(k);
            }
            diaOrder.Sort((a, b) => b.CompareTo(a));
            if (diaOrder.Count == 0) return x0;
            double xBarLineMax = x0;
            double xKesitExtra0 = x0 + diaOrder.Count * KolonDuseyAcilimColGapCm;
            int extraSlot = 0;
            double NextExtraX()
            {
                double x = xKesitExtra0 + extraSlot * KolonDuseyAcilimKesitExtraGapCm;
                extraSlot++;
                if (x > xBarLineMax) xBarLineMax = x;
                return x;
            }
            // Finiş grupları: bir önceki kancanın (b) ucundan en az 30 cm sağdaki boş ek sütun.
            double NextExtraXAfter(double xMin)
            {
                double x = NextExtraX();
                for (int g = 0; g < 40 && x < xMin - 1e-6; g++) x = NextExtraX();
                return x;
            }

            for (int di = 0; di < diaOrder.Count; di++)
            {
                int dia = diaOrder[di];
                double xBar = x0 + di * KolonDuseyAcilimColGapCm;
                double hookMax = 20.0;
                int sasirIdx = 0;
                double NextX()
                {
                    double x = xBar + (sasirIdx % 2 == 0 ? 0.0 : KolonDuseyAcilimSasirCm);
                    sasirIdx++;
                    if (x > xBarLineMax) xBarLineMax = x;
                    return x;
                }

                for (int i = 0; i < stories.Count; i++)
                {
                    var st = stories[i];
                    if (!TryKatKatStoryDraw(onlyFloorIndex, stories, i, out bool clipFromBelow, out double zClipBot))
                        continue;
                    int n = 0;
                    bool hasThis = byDia[i] != null && byDia[i].TryGetValue(dia, out n) && n > 0;
                    bool last = i == stories.Count - 1;
                    bool first = i == 0;
                    bool perdeLike = kinds[i] == 1 || kinds[i] == 2;
                    bool kolonLike = kinds[i] == 0;
                    double zCbot = first ? zDrawBot : st.zBot;
                    double zNet = KolonNetYukseklikUstKot(beamRuns, st.lo, st.hi, zCbot, st.zTop);
                    if (zNet < zCbot + 2.0) zNet = zCbot + 2.0;
                    if (zNet > st.zTop) zNet = st.zTop;
                    double lb = Ts500KenetlenmeLbCm(dia, fck, fyk);
                    double lap = CeilTo5Cm(Math.Max(perdeLike ? 1.50 * lb : lb, 30.0));
                    KolonOrtUcdeBindirme(zCbot, zNet, CeilTo5Cm(Math.Max(lb, 30.0)), out double spBot, out double spTop);
                    double hookIn = Math.Max(2.0 * rBend + 1.0, th[i] - 2.0 * pas);
                    double phi12 = CeilTo5Cm(12.0 * dia / 10.0);
                    double bHook = phi12;
                    if (hasTemel)
                    {
                        double a = zCbot - (zTemelBot + 5.0);
                        double lbk = 0.75 * lb;
                        if (a + bHook < lbk) bHook = CeilTo5Cm(Math.Max(bHook, lbk - Math.Max(a, 0)));
                    }
                    if (bHook > hookMax) hookMax = bHook;
                    if (hookIn > hookMax) hookMax = hookIn;
                    bool nextExists = !last && i + 1 < stories.Count && stories[i + 1].poly != null && !stories[i + 1].poly.IsEmpty;
                    double zHoriz = st.zTop - pas;
                    if (zHoriz < zCbot + 15.0) zHoriz = zCbot + 20.0;
                    double hStory = st.zTop - zCbot;
                    bool combine = hasThis && first && hasTemel && hStory <= 200.0 + 1e-6;
                    double zStart = perdeLike ? zCbot : spBot;

                    int nCont = hasThis ? n : 0;
                    int nStop = 0;
                    int nFilizEx = 0;
                    double zFilizEx0 = 0, zFilizEx1 = 0;
                    ResolveFinisGonyeFirkete(dia, hookIn, rBend, out bool extraFirkete, out double extraB, out double extraC);
                    // TBDY 7.3.3.2 finiş grupları (karşıda kiriş: gönye, kapama perdesi: 12φ gönye, yoksa firkete).
                    KdFinisCtx finisCtx = null;
                    bool finisCtxDenendi = false;
                    bool poliFinis = env[i] != null && (kinds[i] == 2 && (IsKolonKesitPoligonKesit(
                        rot != null ? rot.Transform(st.poly) : st.poly, env[i])
                        || KolonDuseyArmStory(col, st.floorIndex, polygonArmView)));
                    List<(int n, KdFinis f)> FinisGruplari(int nAdet, double sCm, Func<Point2d, bool> filtre = null)
                    {
                        if (!finisCtxDenendi)
                        {
                            finisCtxDenendi = true;
                            try { finisCtx = BuildKolonFinisCtx(col, st.floorIndex, st.poly, rot, st.zTop, dia, kinds[i] == 1); }
                            catch { finisCtx = null; }
                        }
                        List<(int n, KdFinis f)> grp = null;
                        if (finisCtx != null)
                        {
                            try
                            {
                                grp = KdFinisGruplari(finisCtx, dia, nAdet, zHoriz, sCm,
                                    poliFinis ? null : allPtsDia[i], filtre, poliFinis ? th[i] : double.NaN);
                            }
                            catch { grp = null; }
                        }
                        if (grp == null || grp.Count == 0)
                            grp = new List<(int n, KdFinis f)> { (nAdet, new KdFinis { Firkete = extraFirkete, B = extraB, C = extraC }) };
                        return grp;
                    }
                    void FinisEtiket(double xG, KdFinis fg)
                    {
                        DrawBeamLabel(tr, btr, btr.Database, new Point3d(xG + fg.B * 0.5, Y(zHoriz) + 8.0, 0),
                            fg.B.ToString("0", CultureInfo.InvariantCulture), txtH, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                        if (fg.Firkete)
                            DrawBeamLabel(tr, btr, btr.Database, new Point3d(xG + fg.B + 8.0, Y(zHoriz - fg.C * 0.5), 0),
                                fg.C.ToString("0", CultureInfo.InvariantCulture), txtH, Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                    }
                    // Kancası yalnız üstte olan finiş çubuğu (zFrom'dan bükülme kotuna).
                    void FinisCubukCiz(double xG, double zFrom, int nAdet, KdFinis fg)
                    {
                        if (fg.Firkete)
                            DrawKolonDonatiFirkete(tr, btr, Y, xG, zFrom, zHoriz, 1.0, k90, rBend, fg.B, fg.C);
                        else
                            DrawKolonDonatiGonye(tr, btr, Y, xG, zFrom, zHoriz, 1.0, k90, rBend, fg.B);
                        Label(xG, (zFrom + zHoriz) * 0.5, nAdet, dia,
                            CeilTo5Cm(Math.Round(zHoriz - zFrom) + fg.B + fg.C));
                        FinisEtiket(xG, fg);
                    }

                    bool nextPerde = nextExists && kinds[i + 1] == 1;
                    bool nextKolon = nextExists && (kinds[i + 1] == 0 || kinds[i + 1] == 2);
                    bool kesitDegisti = nextExists && KolonKesitPlanFarkli(st.poly, stories[i + 1].poly, st.majorDeg);
                    double h16 = st.zTop - zNet;
                    if (h16 < 6.0) h16 = 6.0;
                    // Üst kat perde düzenindeyse (net yüksekliği kısa, bindirme sığmıyor) donatısı
                    // kendi alt kotundan başlar; alttan gelen çubuk birleşim üstünde 1,50 ℓb bindirir.
                    // Üst kat normal düzendeyse çubuk üst katın ℓb bölgesinin ucuna kadar çıkmalıdır.
                    double UstBindirmeUcu()
                    {
                        if (!nextExists) return st.zTop;
                        if (bindirmeYetersiz[i + 1]) return st.zTop + CeilTo5Cm(Math.Max(1.50 * lb, 30.0));
                        var upB = stories[i + 1];
                        double zUpNetB = KolonNetYukseklikUstKot(beamRuns, upB.lo, upB.hi, upB.zBot, upB.zTop);
                        if (zUpNetB < upB.zBot + 2.0) zUpNetB = upB.zBot + 2.0;
                        KolonOrtUcdeBindirme(upB.zBot, zUpNetB, CeilTo5Cm(Math.Max(lb, 30.0)), out _, out double zU);
                        return zU;
                    }
                    // Perde / poligon / perde düzenindeki kolondan normal düzendeki kolona geçiş:
                    // alttan gelen çubuk üst katın bindirme bölgesini kapsar (en az ℓb, orta 1/3).
                    bool perdedenKolona = nextExists && kinds[i + 1] == 0
                        && (kinds[i] == 1 || kinds[i] == 2 || bindirmeYetersiz[i]);
                    double PerdedenKolonaZ()
                    {
                        double lbP = CeilTo5Cm(Math.Max(lb, 30.0));
                        var upP = stories[i + 1];
                        double zNetP = KolonNetYukseklikUstKot(beamRuns, upP.lo, upP.hi, upP.zBot, upP.zTop);
                        if (zNetP < upP.zBot + 2.0) zNetP = upP.zBot + 2.0;
                        KolonOrtUcdeBindirme(upP.zBot, zNetP, lbP, out _, out double zP);
                        return zP < st.zTop + lbP ? st.zTop + lbP : zP;
                    }
                    // İsim+kesit değişimi: üst kolon ise ℓb bölgesi ucu, üst perde ise 1,50 ℓb bindirme.
                    double RenameUstZ()
                    {
                        if (nextExists && kinds[i + 1] == 1)
                            return st.zTop + CeilTo5Cm(Math.Max(1.50 * lb, 30.0));
                        return PerdedenKolonaZ();
                    }
                    double upLo = nextExists ? stories[i + 1].lo : st.lo;
                    double upHi = nextExists ? stories[i + 1].hi : st.hi;
                    const double kolonIcKenarCm = 5.5;

                    // Dar özel yol: poligon + üstte isim/kesit değişimi (başka hiçbir geçişe girme).
                    bool renamePoly = IsPoligonUstIsimKesitDegisim(col, stories, kinds, i, rot);
                    if (renamePoly)
                    {
                        var colLo = KdCol(col, st.floorIndex);
                        Geometry fullLo = TryGetKolonFloorPolygon(st.floorIndex, colLo) ?? st.poly;
                        var loPlan = CollectPoligonStoryAllBarPts(
                            fullLo, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                        var upPlan = allPtsDia[i + 1] ?? new List<(Point2d p, int dia)>();
                        if (upPlan.Count == 0 && env[i + 1] != null)
                            upPlan = CollectKolonKesitBarPointsWithDia(
                                env[i + 1], stories[i + 1].floorIndex, KdColNo(col, stories[i + 1].floorIndex));
                        double hMatch = Math.Max(h16, 30.0);
                        Envelope eUp = env[i + 1];
                        MatchPoligonIsimDegisimPlan2d(
                            loPlan, upPlan, hMatch, eUp,
                            out int[] matchLo2Up, out int[] matchUp2Lo);
                        // Sayım (kullanıcı kuralı):
                        // - üst kesit İÇİNDE (eşleşen + eşleşmeyen) → ℓb'ye devam
                        // - üst kesit DIŞI → gönye / kör
                        // - üstte eşleşmeyen → filiz
                        int nLoDia = 0, nInside = 0;
                        int nUpDia = 0, nUpMatched = 0;
                        for (int b = 0; b < loPlan.Count; b++)
                        {
                            int dB = loPlan[b].dia >= 6 ? loPlan[b].dia : 14;
                            if (dB != dia) continue;
                            nLoDia++;
                            bool inUp = eUp != null
                                && PointInEnvelopeMargin(eUp, loPlan[b].p.X, loPlan[b].p.Y, 3.0);
                            if (inUp) nInside++;
                        }
                        for (int u = 0; u < upPlan.Count; u++)
                        {
                            int dU = upPlan[u].dia >= 6 ? upPlan[u].dia : 14;
                            if (dU != dia) continue;
                            nUpDia++;
                            if (u < matchUp2Lo.Length && matchUp2Lo[u] >= 0) nUpMatched++;
                        }
                        if (hasThis)
                        {
                            if (n > 0 && nLoDia > 0 && nLoDia != n)
                            {
                                nCont = ScaleFace(nInside, nLoDia, n);
                                nStop = Math.Max(0, n - nCont);
                            }
                            else
                            {
                                nCont = Math.Min(n, nInside);
                                nStop = Math.Max(0, n - nCont);
                            }
                        }
                        else { nCont = 0; nStop = 0; }
                        // Filiz = üstte 1/6 ile eşleşmeyen çubuk (adet farkı ile şişirme yok).
                        nFilizEx = Math.Max(0, nUpDia - nUpMatched);
                        if (acilimAdetCarpan > 1 && nFilizEx > 0)
                            nFilizEx *= acilimAdetCarpan;
                        if (nFilizEx > 0)
                        {
                            double eFiliz = CeilTo5Cm(Math.Max(1.50 * lb, 40.0 * dia / 10.0));
                            zFilizEx0 = st.zTop - eFiliz;
                            if (zFilizEx0 < zCbot + 5.0) zFilizEx0 = zCbot + 5.0;
                            zFilizEx1 = RenameUstZ();
                        }
                    }
                    else if (nextExists && faceBars[i] != null)
                    {
                        var lo = faceBars[i];
                        var up = faceBars[i + 1] ?? new List<(double x, int dia)>();
                        int[] matchUp = null;
                        if ((kinds[i] == 1 || kinds[i] == 2) && nextKolon)
                            matchUp = MatchSameDiaBarsTbdY16(lo, up, h16);
                        else if (kinds[i] == 1 && nextPerde && kesitDegisti)
                            matchUp = MatchKolonBarsTbdY16(lo.Select(b => b.x).ToList(), up.Select(b => b.x).ToList(), h16);
                        else
                            matchUp = MatchKolonBarsTbdY16(lo.Select(b => b.x).ToList(), up.Select(b => b.x).ToList(), h16);

                        if (matchUp != null && hasThis)
                        {
                            int nStopFace = 0;
                            int nFaceDia = 0;
                            for (int b = 0; b < lo.Count; b++)
                            {
                                int dB = lo[b].dia >= 6 ? lo[b].dia : 14;
                                if (dB != dia) continue;
                                nFaceDia++;
                                int upIdx = b < matchUp.Length ? matchUp[b] : -1;
                                bool matched = upIdx >= 0 && upIdx < up.Count;
                                bool insideUp = nextKolon && (kinds[i] == 1 || kinds[i] == 2)
                                    ? (lo[b].x >= upLo + kolonIcKenarCm && lo[b].x <= upHi - kolonIcKenarCm)
                                    : (lo[b].x >= upLo + pas && lo[b].x <= upHi - pas);
                                if (!matched && !insideUp) nStopFace++;
                            }
                            nStop = ScaleFace(nStopFace, nFaceDia, n);
                            if (nStop > n) nStop = n;
                            nCont = Math.Max(0, n - nStop);
                        }
                    }

                    if (!renamePoly && nextExists)
                    {
                        var matchedUpX = new List<double>();
                        var upFace = faceBars[i + 1] ?? new List<(double x, int dia)>();
                        var loXs = (faceBars[i] ?? new List<(double x, int dia)>()).Select(b => b.x).ToList();
                        var upXs = upFace.Select(b => b.x).ToList();
                        int[] matchX = (kinds[i] == 1 || kinds[i] == 2) && nextKolon
                            ? MatchSameDiaBarsTbdY16(faceBars[i] ?? new List<(double x, int dia)>(), upFace, h16)
                            : MatchKolonBarsTbdY16(loXs, upXs, h16);
                        if (matchX != null)
                        {
                            for (int b = 0; b < matchX.Length; b++)
                            {
                                int ui = matchX[b];
                                if (ui >= 0 && ui < upXs.Count)
                                    matchedUpX.Add(upXs[ui]);
                            }
                        }
                        // Poligon/perde→kolon ve kesit değişiminde üstte eşleşmeyenlere filiz.
                        bool countFiliz = ((kinds[i] == 1 || kinds[i] == 2) && nextKolon) || kinds[i] != 1;
                        if (countFiliz && allPtsDia[i + 1] != null && allPtsDia[i + 1].Count > 0)
                        {
                            nFilizEx = CountKesitDegisimUnmatchedBars(
                                allPtsDia[i], allPtsDia[i + 1], matchedUpX, env[i + 1], dia);
                            if (acilimAdetCarpan > 1 && nFilizEx > 0)
                                nFilizEx *= acilimAdetCarpan;
                            if (nFilizEx > 0)
                            {
                                double eFiliz = CeilTo5Cm(Math.Max(1.50 * lb, kinds[i] == 1 ? 30.0 : 40.0 * dia / 10.0));
                                zFilizEx0 = st.zTop - eFiliz;
                                if (zFilizEx0 < zCbot + 5.0) zFilizEx0 = zCbot + 5.0;
                                double lbUp = CeilTo5Cm(Math.Max(lb, 30.0));
                                double zUpBot = stories[i + 1].zBot;
                                double zUpNet = KolonNetYukseklikUstKot(
                                    beamRuns, stories[i + 1].lo, stories[i + 1].hi, zUpBot, stories[i + 1].zTop);
                                if (zUpNet < zUpBot + 2.0) zUpNet = zUpBot + 2.0;
                                KolonOrtUcdeBindirme(zUpBot, zUpNet, lbUp, out double spBup, out zFilizEx1);
                                // Kolon formuna geçişte filiz üst kat orta 1/3 ℓb ucuna kadar.
                                if (kinds[i] == 2 && nextKolon)
                                    zFilizEx1 = Math.Max(zFilizEx1, spBup + lbUp);
                                else if (kinds[i] != 1)
                                    zFilizEx1 = spBup + lbUp;
                                if (zFilizEx1 < st.zTop + lbUp)
                                    zFilizEx1 = st.zTop + lbUp;
                            }
                        }
                    }

                    // İsim+kesit değişiminde filiz/kör sayıları korunur.
                    if (byDiaOverride != null && !renamePoly)
                    {
                        nStop = 0;
                        nFilizEx = 0;
                        nCont = hasThis ? n : 0;
                    }

                    void DimKolonLb(double x)
                    {
                        DimZ(x, zCbot, spBot, x + 18.0);
                        DimZ(x, spBot, spTop, x + 18.0);
                    }
                    void DimPerdeFiliz(double x)
                    {
                        DimZ(x, zCbot, zCbot + lap, x + 18.0);
                    }
                    void DimKolonUstFiliz(double x, double zEnd)
                    {
                        // KOLONDUSEY2 perde başlığı: üst kata çıkan filiz perde gibi ölçülendirilir.
                        bool baslikKatKat = onlyFloorIndex.HasValue && kinds[i] == 2;
                        if ((!kolonLike && !baslikKatKat) || !nextExists) return;
                        if (zEnd - st.zTop >= 8.0)
                            DimZ(x, st.zTop, zEnd, x + 18.0);
                    }
                    void DimPerdeKatGecis(double x, double zEnd)
                    {
                        if (!perdeLike || nextKolon) return;
                        double zLapTop = st.zTop + lap;
                        double zDimTop = Math.Min(zEnd, zLapTop);
                        if (zDimTop - st.zTop >= 8.0)
                            DimZ(x, st.zTop, zDimTop, x + 18.0);
                    }
                    void HookTxt(double x, double z, double len, bool horiz)
                    {
                        DrawBeamLabel(tr, btr, btr.Database,
                            new Point3d(horiz ? x + len * 0.5 : x + 8.0,
                                horiz ? Y(z) + 5.0 + KolonDuseyAcilimFilizGonyeYaziYukariCm : Y(z), 0),
                            len.ToString("0", CultureInfo.InvariantCulture),
                            txtH, horiz ? 0.0 : Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                    }

                    if (clipFromBelow)
                    {
                        double zEndClip;
                        // İsim değişen poligon: eşleşenler üst kolon ℓb ucuna.
                        if (renamePoly)
                            zEndClip = RenameUstZ();
                        else if (kolonLike && nextExists)
                            zEndClip = UstBindirmeUcu();
                        else if (perdedenKolona)
                            zEndClip = PerdedenKolonaZ();
                        else if (nextExists)
                            zEndClip = st.zTop + lap;
                        else
                            zEndClip = st.zTop;
                        int nClip = nCont > 0 ? nCont : 0;
                        if (nClip > 0 && zEndClip > zClipBot + 2.0)
                        {
                            double xUse = NextX();
                            AppendDonatiPline(tr, btr, new[]
                            {
                                new Point2d(xUse, Y(zClipBot)),
                                new Point2d(xUse, Y(zEndClip))
                            }, null);
                            // Üst kat perde düzenindeyse alttan gelen çubuk yalnız filizdir:
                            // boyu tek ölçü ile gösterilir.
                            if (kolonLike && nextExists && !bindirmeYetersiz[i + 1])
                            {
                                bool nextHasDia = byDia[i + 1] != null
                                    && byDia[i + 1].TryGetValue(dia, out int nNx) && nNx > 0;
                                if (!nextHasDia)
                                {
                                    var upD = stories[i + 1];
                                    double zUpBotD = upD.zBot;
                                    double zUpNetD = KolonNetYukseklikUstKot(
                                        beamRuns, upD.lo, upD.hi, zUpBotD, upD.zTop);
                                    if (zUpNetD < zUpBotD + 2.0) zUpNetD = zUpBotD + 2.0;
                                    if (zUpNetD > upD.zTop) zUpNetD = upD.zTop;
                                    KolonOrtUcdeBindirme(
                                        zUpBotD, zUpNetD, CeilTo5Cm(Math.Max(lb, 30.0)),
                                        out double spBotD, out double spTopD);
                                    DimZ(xUse, zClipBot, spBotD, xUse + 18.0);
                                    DimZ(xUse, spBotD, spTopD, xUse + 18.0);
                                }
                            }
                            else if (perdedenKolona)
                            {
                                // Üst kat normal düzende: filiz, ℓb bölgesinin altı + bindirme boyu.
                                double lbK = CeilTo5Cm(Math.Max(lb, 30.0));
                                double zAltK = zEndClip - lbK;
                                if (zAltK > zClipBot + 2.0)
                                {
                                    DimZ(xUse, zClipBot, zAltK, xUse + 18.0);
                                    DimZ(xUse, zAltK, zEndClip, xUse + 18.0);
                                }
                                else
                                    DimZ(xUse, zClipBot, zEndClip, xUse + 18.0);
                            }
                            else
                                DimZ(xUse, zClipBot, zEndClip, xUse + 18.0);
                        }
                        if (nFilizEx > 0 && zFilizEx1 > zClipBot + 2.0)
                        {
                            double zFx0 = Math.Max(zFilizEx0, zClipBot);
                            if (zFilizEx1 - zFx0 >= 10.0)
                            {
                                double xFx = NextExtraX();
                                AppendDonatiPline(tr, btr, new[]
                                {
                                    new Point2d(xFx, Y(zFx0)),
                                    new Point2d(xFx, Y(zFilizEx1))
                                }, null);
                            }
                        }
                        continue;
                    }

                    bool drewFiliz = false;
                    if (hasThis && first && hasTemel)
                    {
                        double zFbot = zTemelBot + 5.0;
                        double zFtop = kolonLike ? spTop : zCbot + lap;
                        if (combine)
                        {
                            if (last || !nextExists || nCont > 0)
                            {
                                double xUse = NextX();
                                if (last || !nextExists)
                                {
                                    double sTek = (zHoriz - zFbot) + bHook;
                                    var grpTek = FinisGruplari(n, sTek);
                                    double xPrevG = xUse, bPrevG = 0.0;
                                    for (int gk = 0; gk < grpTek.Count; gk++)
                                    {
                                        double xG = gk == 0 ? xUse : NextExtraXAfter(xPrevG + bPrevG + 30.0);
                                        xPrevG = xG; bPrevG = grpTek[gk].f.B;
                                        var fg = grpTek[gk].f;
                                        var pl = new List<Point2d>
                                        {
                                            new Point2d(xG + bHook, Y(zFbot)),
                                            new Point2d(xG + rBend, Y(zFbot)),
                                            new Point2d(xG, Y(zFbot + rBend)),
                                            new Point2d(xG, Y(zHoriz - rBend)),
                                            new Point2d(xG + rBend, Y(zHoriz))
                                        };
                                        var bl = new List<double> { 0.0, -k90, 0.0, -k90, 0.0 };
                                        if (fg.Firkete)
                                        {
                                            pl.Add(new Point2d(xG + (fg.B - rBend), Y(zHoriz)));
                                            pl.Add(new Point2d(xG + fg.B, Y(zHoriz - rBend)));
                                            pl.Add(new Point2d(xG + fg.B, Y(zHoriz - fg.C)));
                                            bl.Add(-k90); bl.Add(0.0); bl.Add(0.0);
                                        }
                                        else
                                        {
                                            pl.Add(new Point2d(xG + fg.B, Y(zHoriz)));
                                            bl.Add(0.0);
                                        }
                                        AppendDonatiPline(tr, btr, pl.ToArray(), bl.ToArray());
                                        Label(xG, (zCbot + zHoriz) * 0.5, grpTek[gk].n, dia,
                                            CeilTo5Cm(Math.Round(sTek) + fg.B + fg.C));
                                        HookTxt(xG, zFbot, bHook, true);
                                        FinisEtiket(xG, fg);
                                    }
                                }
                                else
                                {
                                    double zEnd = kolonLike ? spTop : st.zTop + lap;
                                    if (renamePoly)
                                        zEnd = RenameUstZ();
                                    else if (perdedenKolona)
                                        zEnd = PerdedenKolonaZ();
                                    else if (kolonLike && nextExists)
                                        zEnd = UstBindirmeUcu();
                                    AppendDonatiPline(tr, btr, new[]
                                    {
                                        new Point2d(xUse + bHook, Y(zFbot)),
                                        new Point2d(xUse + rBend, Y(zFbot)),
                                        new Point2d(xUse, Y(zFbot + rBend)),
                                        new Point2d(xUse, Y(zEnd))
                                    }, new[] { 0.0, -k90, 0.0, 0.0 });
                                    Label(xUse, (zCbot + st.zTop) * 0.5, nCont, dia, CeilTo5Cm((zEnd - zFbot) + bHook));
                                    HookTxt(xUse, zFbot, bHook, true);
                                    DimPerdeKatGecis(xUse, zEnd);
                                    DimKolonUstFiliz(xUse, zEnd);
                                    if (renamePoly && zEnd - st.zTop >= 8.0)
                                        DimZ(xUse, st.zTop, zEnd, xUse + 18.0);
                                }
                                if (kolonLike) DimKolonLb(xUse);
                                else DimPerdeFiliz(xUse);
                                drewFiliz = true;
                            }
                        }
                        else if (zFtop - zFbot >= 10.0)
                        {
                            double xFiliz = NextX();
                            AppendDonatiPline(tr, btr, new[]
                            {
                                new Point2d(xFiliz + bHook, Y(zFbot)),
                                new Point2d(xFiliz + rBend, Y(zFbot)),
                                new Point2d(xFiliz, Y(zFbot + rBend)),
                                new Point2d(xFiliz, Y(zFtop))
                            }, new[] { 0.0, -k90, 0.0, 0.0 });
                            Label(xFiliz, (zFbot + zFtop) * 0.5, n, dia, CeilTo5Cm((zFtop - zFbot) + bHook));
                            HookTxt(xFiliz, zFbot, bHook, true);
                            if (kolonLike) DimKolonLb(xFiliz);
                            else DimPerdeFiliz(xFiliz);
                            drewFiliz = true;
                        }
                    }

                    if (hasThis && !combine)
                    {
                        bool firketeTop = last || !nextExists;
                        double zEndBar = zHoriz;
                        if (!firketeTop)
                        {
                            // Poligon→isim değişen kolon: eşleşenler üst ℓb (orta 1/3), ~150 cm.
                            if (renamePoly)
                                zEndBar = RenameUstZ();
                            else if (kolonLike && nextExists)
                                zEndBar = UstBindirmeUcu();
                            else if (perdedenKolona)
                                zEndBar = PerdedenKolonaZ();
                            else
                                zEndBar = st.zTop + lap;
                        }

                        int nMain = firketeTop ? n : nCont;
                        if (nMain > 0)
                        {
                            double xUse = NextX();
                            if (firketeTop)
                            {
                                var grpUst = FinisGruplari(nMain, zHoriz - zStart);
                                double xPrevU = xUse, bPrevU = 0.0;
                                for (int gk = 0; gk < grpUst.Count; gk++)
                                {
                                    double xG = gk == 0 ? xUse : NextExtraXAfter(xPrevU + bPrevU + 30.0);
                                    FinisCubukCiz(xG, zStart, grpUst[gk].n, grpUst[gk].f);
                                    xPrevU = xG; bPrevU = grpUst[gk].f.B;
                                }
                            }
                            else
                            {
                                AppendDonatiPline(tr, btr, new[]
                                {
                                    new Point2d(xUse, Y(zStart)),
                                    new Point2d(xUse, Y(zEndBar))
                                }, null);
                                Label(xUse, (zStart + Math.Min(st.zTop, zEndBar)) * 0.5, nMain, dia, CeilTo5Cm(zEndBar - zStart));
                                DimPerdeKatGecis(xUse, zEndBar);
                                DimKolonUstFiliz(xUse, zEndBar);
                                if (renamePoly && zEndBar - st.zTop >= 8.0)
                                    DimZ(xUse, st.zTop, zEndBar, xUse + 18.0);
                            }
                            if (kolonLike && !(first && drewFiliz))
                                DimKolonLb(xUse);
                            else if (perdeLike && first && !drewFiliz)
                                DimPerdeFiliz(xUse);
                        }
                    }

                    if (nStop > 0 && nextExists)
                    {
                        // Üst kesit dışında kalan (devam etmeyen) çubuklar.
                        var eUpS = env[i + 1];
                        var grpStop = FinisGruplari(nStop, zHoriz - zStart,
                            eUpS == null ? (Func<Point2d, bool>)null
                                : p => !PointInEnvelopeMargin(eUpS, p.X, p.Y, 3.0));
                        double xPrevS = double.NegativeInfinity, bPrevS = 0.0;
                        for (int gk = 0; gk < grpStop.Count; gk++)
                        {
                            double xG = NextExtraXAfter(xPrevS + bPrevS + 30.0);
                            FinisCubukCiz(xG, zStart, grpStop[gk].n, grpStop[gk].f);
                            xPrevS = xG; bPrevS = grpStop[gk].f.B;
                        }
                    }

                    if (nFilizEx > 0 && zFilizEx1 - zFilizEx0 >= 10.0)
                    {
                        double xFx = NextExtraX();
                        AppendDonatiPline(tr, btr, new[]
                        {
                            new Point2d(xFx, Y(zFilizEx0)),
                            new Point2d(xFx, Y(zFilizEx1))
                        }, null);
                        Label(xFx, (zFilizEx0 + zFilizEx1) * 0.5, nFilizEx, dia, CeilTo5Cm(zFilizEx1 - zFilizEx0), filizTag: true);
                    }
                }
            }
            if (extraSlot > 0)
                xBarLineMax = Math.Max(xBarLineMax, xKesitExtra0 + (extraSlot - 1) * KolonDuseyAcilimKesitExtraGapCm);
            return xBarLineMax;
        }

        /// <summary>
        /// TBDY 2018 7.3.3.1: kolon bindirmesi serbest yüksekliğin orta 1/3'ünde, ℓ0 ≥ ℓb (perde 1,50ℓb değil).
        /// 7.3.3.2: kesit değişiminde eğim ≤ 1/6; sağlanamazsa Şekil 7.2 gönye/firkete (1,50ℓb / 40φ, kanca ≥ 12φ).
        /// </summary>
        private void DrawKolonGorunusDuseyDonatilar(
            Transaction tr,
            BlockTableRecord btr,
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            Func<double, double> X,
            Func<double, double> Y,
            double zDrawBot,
            List<(double x0, double x1, double z0, double z1)> temelSpans,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            bool polygonArmView = false,
            int? onlyFloorIndex = null)
        {
            if (tr == null || btr == null || col == null || stories == null || stories.Count == 0 || X == null || Y == null)
                return;
            const double pas = 4.0;
            const double rBend = 2.0;
            const double k90 = 0.41421356237;
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            bool hasTemel = temelSpans != null && temelSpans.Count > 0;
            double zTemelBot = hasTemel ? temelSpans.Min(t => t.z0) : stories[0].zBot;
            var spliceBot = new double[stories.Count];
            var spliceTop = new double[stories.Count];
            var zNetTops = new double[stories.Count];
            var barXs = new List<double>[stories.Count];
            var barAllPts = new List<Point2d>[stories.Count];
            var diaMm = new int[stories.Count];
            var colTh = new double[stories.Count];
            var isBaslik = new bool[stories.Count];
            var yetersizKat = new bool[stories.Count];
            var poliFinisG = new bool[stories.Count];
            // Perde katı perde görünüşünde çizilir; alttan isim değişerek gelen kolonun
            // (SC-39 ← S1-40) eşleşme/filizi için yalnız düşeyleri toplanır.
            var perdeYalnizEslesme = new bool[stories.Count];

            for (int i = 0; i < stories.Count; i++)
            {
                var st = stories[i];
                barXs[i] = new List<double>();
                barAllPts[i] = new List<Point2d>();
                diaMm[i] = 14;
                colTh[i] = 25.0;
                if (st.poly == null || st.poly.IsEmpty) continue;
                Geometry g;
                try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
                catch { g = st.poly; }
                var e = g.EnvelopeInternal;
                bool polyKesit = IsKolonKesitPoligonKesit(g, e);
                double longCm = Math.Max(e.Width, e.Height);
                double shortCm = Math.Min(e.Width, e.Height);
                if (!polyKesit && IsDepremPerdeBoyOrani(longCm, shortCm))
                {
                    if (i > 0 && KdColNo(col, stories[i - 1].floorIndex) != KdColNo(col, st.floorIndex))
                    {
                        perdeYalnizEslesme[i] = true;
                        colTh[i] = Math.Max(8.0, shortCm);
                        var pb = CollectPerdeGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));
                        for (int k = 0; pb != null && k < pb.Count; k++)
                        {
                            barXs[i].Add(pb[k].x);
                            if (pb[k].dia > diaMm[i]) diaMm[i] = pb[k].dia;
                        }
                        var pp = CollectPerdeKesitBarPoints(e, st.floorIndex, KdColNo(col, st.floorIndex));
                        for (int k = 0; pp != null && k < pp.Count; k++)
                            barAllPts[i].Add(pp[k].p);
                    }
                    continue;
                }
                poliFinisG[i] = polyKesit || KolonDuseyArmStory(col, st.floorIndex, polygonArmView);
                isBaslik[i] = polyKesit || KolonDuseyArmStory(col, st.floorIndex, polygonArmView)
                    || (shortCm > 1.0
                        && shortCm < KolonKesitPerdeBasligiMaxKenarCm - 0.01
                        && longCm < KolonKesitPerdeMinBoyOrani * shortCm - 0.01);
                // Kotu düşük kiriş net yüksekliği kısaltıp bindirme orta 1/3'e sığmıyorsa
                // görünüş donatısı da perde düzeninde (alt kottan, 1,50 ℓb) çizilir.
                if (!isBaslik[i] && KolonKatPerdeDuzeninde(stories, i, beamRuns, col, zDrawBot))
                    isBaslik[i] = yetersizKat[i] = true;
                colTh[i] = Math.Max(8.0, shortCm > 1.0 ? shortCm : 25.0);
                int dia = 14;
                if (_kolonDuseyGpr != null && _model?.Floors != null &&
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, st.floorIndex, KdColNo(col, st.floorIndex), out _, out string donati, out _) &&
                    !string.IsNullOrWhiteSpace(donati))
                {
                    KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                    if (d >= 6) dia = d;
                }
                diaMm[i] = dia;
                var colFi = KdCol(col, st.floorIndex);
                Geometry fullF = TryGetKolonFloorPolygon(st.floorIndex, colFi) ?? st.poly;
                if (polyKesit || KolonDuseyArmStory(col, st.floorIndex, polygonArmView))
                {
                    Geometry viewP = KolonDuseyArmStory(col, st.floorIndex, polygonArmView) ? st.poly : fullF;
                    var face = CollectPoligonArmGorunusBars(fullF, viewP, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                    barXs[i] = new List<double>(face.Count);
                    barAllPts[i] = new List<Point2d>(face.Count);
                    for (int k = 0; k < face.Count; k++)
                    {
                        barXs[i].Add(face[k].x);
                        barAllPts[i].Add(new Point2d(face[k].x, 0.5 * (e.MinY + e.MaxY)));
                        if (face[k].dia >= 6) diaMm[i] = face[k].dia;
                    }
                    if (face.Count > 0)
                    {
                        double xMin = face[0].x, xMax = face[0].x;
                        for (int k = 1; k < face.Count; k++)
                        {
                            if (face[k].x < xMin) xMin = face[k].x;
                            if (face[k].x > xMax) xMax = face[k].x;
                        }
                        colTh[i] = Math.Max(8.0, xMax - xMin);
                    }
                }
                else
                {
                    barXs[i] = GetKolonGorunusLongFaceBarXs(g, st.floorIndex, KdColNo(col, st.floorIndex));
                    barAllPts[i] = CollectKolonKesitBarPoints(e, st.floorIndex, KdColNo(col, st.floorIndex));
                }
                double zCbot = i == 0 ? zDrawBot : st.zBot;
                double zNetTop = KolonNetYukseklikUstKot(beamRuns, st.lo, st.hi, zCbot, st.zTop);
                zNetTops[i] = zNetTop;
                double lb = Ts500KenetlenmeLbCm(diaMm[i], fck, fyk);
                double lap = CeilTo5Cm(Math.Max(lb, 30.0));
                KolonOrtUcdeBindirme(zCbot, zNetTop, lap, out spliceBot[i], out spliceTop[i]);
            }

            for (int i = 0; i < stories.Count; i++)
            {
                if (!TryKatKatStoryDraw(onlyFloorIndex, stories, i, out bool clipFromBelow, out double zClipBot))
                    continue;
                if (barXs[i] == null || barXs[i].Count == 0) continue;
                if (perdeYalnizEslesme[i]) continue;
                bool last = i == stories.Count - 1;
                bool first = i == 0;
                bool ustPerde = !last && perdeYalnizEslesme[i + 1];
                double zCbot = first ? zDrawBot : stories[i].zBot;
                double hookIn = Math.Max(2.0 * rBend + 1.0, colTh[i] - 2.0 * pas);
                double zStart = spliceBot[i];
                // Perde başlığı / poligon kolon kolu: görünüş donatısı açılımdaki çubukla aynı boyda
                // (alt kattan başlar, üstte 1,50 ℓb bindirme ile biter).
                if (isBaslik[i])
                    zStart = zCbot;
                // Açılımla aynı: temel üstü kat ≤ 200 cm ise temel filizi ve kolon çubuğu tek parça
                // (temelde kanca, bindirme yok).
                bool tekParcaTemel = first && hasTemel && !clipFromBelow
                    && stories[i].zTop - zCbot <= 200.0 + 1e-6;
                if (tekParcaTemel)
                    zStart = zTemelBot + 5.0 + rBend;
                int n = barXs[i].Count;
                int dia = diaMm[i];
                double zEndCont = last ? stories[i].zTop : spliceTop[Math.Min(i + 1, stories.Count - 1)];
                if (!last && (barXs[i + 1] == null || barXs[i + 1].Count == 0))
                    zEndCont = stories[i].zTop;
                else if (!last && isBaslik[i] && !isBaslik[i + 1]
                    && barXs[i + 1] != null && barXs[i + 1].Count > 0)
                {
                    // Poligon / başlık → kolon: üst kat orta 1/3 ℓb ucuna kadar yükselt.
                    double lbY = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(dia, fck, fyk), 30.0));
                    zEndCont = spliceTop[i + 1];
                    if (zEndCont < stories[i].zTop + lbY)
                        zEndCont = stories[i].zTop + lbY;
                }
                else if (!last && yetersizKat[i] && !isBaslik[i + 1])
                {
                    // Perde düzeninden normal düzendeki kolona: çubuk üst katın ℓb bölgesini kapsar.
                    double lbY = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(dia, fck, fyk), 30.0));
                    zEndCont = Math.Max(zEndCont, stories[i].zTop + lbY);
                }
                else if (!last && (isBaslik[i] || isBaslik[i + 1]))
                    zEndCont = stories[i].zTop
                        + CeilTo5Cm(Math.Max(1.50 * Ts500KenetlenmeLbCm(dia, fck, fyk), 30.0));
                double midX = 0.5 * (stories[i].lo + stories[i].hi);
                bool nextExists = !last && i + 1 < stories.Count && stories[i + 1].poly != null && !stories[i + 1].poly.IsEmpty;
                double upLo = nextExists ? stories[i + 1].lo : stories[i].lo;
                double upHi = nextExists ? stories[i + 1].hi : stories[i].hi;
                double midHook = nextExists ? 0.5 * (upLo + upHi) : midX;
                double zHorizPre = stories[i].zTop - pas;
                double zSof = zNetTops[i];
                if (zSof < zStart + 2.0) zSof = zStart + 2.0;
                if (zSof > stories[i].zTop) zSof = stories[i].zTop;
                double h16 = stories[i].zTop - zSof;
                if (h16 < 6.0) h16 = 6.0;
                int[] matchUp = null;
                Envelope eUpEnv = null;
                int[] matchUpPlan = null;
                List<(Point2d p, int dia)> upPlanPts = null;
                bool renamePolyGor = false;
                if (nextExists && barXs[i + 1] != null && barXs[i + 1].Count > 0)
                {
                    renamePolyGor = isBaslik[i] && !isBaslik[i + 1]
                        && KdColNo(col, stories[i].floorIndex) != KdColNo(col, stories[i + 1].floorIndex);
                    if (renamePolyGor)
                    {
                        try
                        {
                            Geometry gUpCk = rot != null ? rot.Transform(stories[i + 1].poly) : stories[i + 1].poly;
                            if (gUpCk != null && !gUpCk.IsEmpty)
                            {
                                eUpEnv = gUpCk.EnvelopeInternal;
                                if (IsKolonKesitPoligonKesit(gUpCk, eUpEnv))
                                    renamePolyGor = false;
                            }
                            else renamePolyGor = false;
                        }
                        catch { renamePolyGor = false; }
                    }
                    if (renamePolyGor && eUpEnv != null)
                    {
                        // Yalnız isim+kesit: plan 2B eşleşme (yüz X değil).
                        var colFi = KdCol(col, stories[i].floorIndex);
                        Geometry fullLo = TryGetKolonFloorPolygon(stories[i].floorIndex, colFi) ?? stories[i].poly;
                        var loPlan = CollectPoligonStoryAllBarPts(
                            fullLo, rot, stories[i].floorIndex, KdColNo(col, stories[i].floorIndex));
                        upPlanPts = ustPerde
                            ? CollectPerdeKesitBarPoints(eUpEnv, stories[i + 1].floorIndex, KdColNo(col, stories[i + 1].floorIndex))
                            : CollectKolonKesitBarPointsWithDia(
                                eUpEnv, stories[i + 1].floorIndex, KdColNo(col, stories[i + 1].floorIndex));
                        if (upPlanPts == null) upPlanPts = new List<(Point2d p, int dia)>();
                        MatchPoligonIsimDegisimPlan2d(
                            loPlan, upPlanPts, Math.Max(h16, 30.0), eUpEnv,
                            out int[] matchLoPlan, out matchUpPlan);
                        matchUp = new int[n];
                        for (int b = 0; b < n; b++) matchUp[b] = -1;
                        const double xtol = 3.0;
                        for (int b = 0; b < n; b++)
                        {
                            double bx = barXs[i][b];
                            int bestLo = -1;
                            double bestD = xtol + 1.0;
                            for (int lp = 0; lp < loPlan.Count; lp++)
                            {
                                if (lp >= matchLoPlan.Length || matchLoPlan[lp] < 0) continue;
                                double dx = Math.Abs(loPlan[lp].p.X - bx);
                                if (dx < bestD) { bestD = dx; bestLo = lp; }
                            }
                            if (bestLo < 0) continue;
                            int upPi = matchLoPlan[bestLo];
                            if (upPi < 0 || upPi >= upPlanPts.Count) continue;
                            double ux = upPlanPts[upPi].p.X;
                            int bestUf = -1;
                            double bestUd = 1e9;
                            for (int uf = 0; uf < barXs[i + 1].Count; uf++)
                            {
                                double d = Math.Abs(barXs[i + 1][uf] - ux);
                                if (d < bestUd) { bestUd = d; bestUf = uf; }
                            }
                            if (bestUf >= 0 && bestUd <= xtol + 2.0)
                                matchUp[b] = bestUf;
                        }
                        // Eşleşenler üst ℓb ucuna; üst perde ise 1,50 ℓb bindirme.
                        double lbY = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(dia, fck, fyk), 30.0));
                        zEndCont = spliceTop[i + 1];
                        if (ustPerde)
                            zEndCont = stories[i].zTop
                                + CeilTo5Cm(Math.Max(1.50 * Ts500KenetlenmeLbCm(dia, fck, fyk), 30.0));
                        else if (zEndCont < stories[i].zTop + lbY)
                            zEndCont = stories[i].zTop + lbY;
                    }
                    else if (isBaslik[i] && !isBaslik[i + 1])
                    {
                        var loDia = new List<(double x, int dia)>(n);
                        for (int b = 0; b < n; b++)
                            loDia.Add((barXs[i][b], dia));
                        var upDia = new List<(double x, int dia)>(barXs[i + 1].Count);
                        int dUp = diaMm[i + 1] >= 6 ? diaMm[i + 1] : dia;
                        for (int b = 0; b < barXs[i + 1].Count; b++)
                            upDia.Add((barXs[i + 1][b], dUp));
                        matchUp = MatchSameDiaBarsTbdY16(loDia, upDia, h16);
                    }
                    else
                        matchUp = MatchKolonBarsTbdY16(barXs[i], barXs[i + 1], h16);
                }
                KdFinisCtx finisCtxG = null;
                bool finisCtxDenendiG = false;
                for (int b = 0; b < n; b++)
                {
                    double bx = barXs[i][b];
                    double x = X(bx);
                    int upIdx = matchUp != null && b < matchUp.Length ? matchUp[b] : -1;
                    bool matched = nextExists && upIdx >= 0 && barXs[i + 1] != null && upIdx < barXs[i + 1].Count;
                    bool insideUp = nextExists && bx >= upLo + pas && bx <= upHi - pas;
                    // İsim değişimi: eşleşen VEYA üst kesit X aralığında → ℓb devam; yalnız L kuyruğu gönye.
                    bool contOk = matched || insideUp;
                    if (clipFromBelow)
                    {
                        if (last || !contOk) continue;
                        double zDraw1 = zEndCont;
                        if (zDraw1 < zClipBot + 2.0) continue;
                        double xDraw = matched ? X(barXs[i + 1][upIdx]) : x;
                        AppendDonatiPline(tr, btr, new[]
                        {
                            new Point2d(xDraw, Y(zClipBot)),
                            new Point2d(xDraw, Y(zDraw1))
                        }, null);
                    }
                    else if (last || !contOk)
                    {
                        double zHoriz = zHorizPre;
                        if (zHoriz < zStart + 15.0) zHoriz = zStart + 20.0;
                        double hookDir = bx <= midHook ? 1.0 : -1.0;
                        // Son kat finişi: gönye/firkete yalnız uç (en sol/en sağ) donatılarda; aradakiler
                        // görünüşte bükülme kotuna kadar düz (kancalar üst üste binip çizim dışına taşmasın).
                        if (last && n > 2)
                        {
                            double bxMin = barXs[i].Min(), bxMax = barXs[i].Max();
                            if (bx > bxMin + 0.5 && bx < bxMax - 0.5)
                            {
                                AppendDonatiPline(tr, btr, new[]
                                {
                                    new Point2d(x, Y(zStart)),
                                    new Point2d(x, Y(zHoriz))
                                }, null);
                                continue;
                            }
                        }
                        // TBDY 7.3.3.2 (açılımla aynı hesap): çubuk boyu açılımdaki gibi temel kancası dahil.
                        double sGor = zHoriz - zStart;
                        if (tekParcaTemel)
                        {
                            double bHookG = CeilTo5Cm(12.0 * dia / 10.0);
                            double aG = zCbot - (zTemelBot + 5.0);
                            double lbkG = 0.75 * Ts500KenetlenmeLbCm(dia, fck, fyk);
                            if (aG + bHookG < lbkG) bHookG = CeilTo5Cm(Math.Max(bHookG, lbkG - Math.Max(aG, 0)));
                            sGor = (zHoriz - (zTemelBot + 5.0)) + bHookG;
                        }
                        KdFinis? fGor = null;
                        try
                        {
                            if (!finisCtxDenendiG)
                            {
                                finisCtxDenendiG = true;
                                finisCtxG = BuildKolonFinisCtx(col, stories[i].floorIndex, stories[i].poly, rot,
                                    stories[i].zTop, dia, false);
                            }
                            if (finisCtxG != null && finisCtxG.E != null)
                            {
                                fGor = KdFinisTekTip(finisCtxG, dia, zHoriz, sGor,
                                    poliFinisG[i] ? colTh[i] : double.NaN);
                            }
                        }
                        catch { fGor = null; }
                        if (fGor.HasValue)
                        {
                            if (fGor.Value.Firkete)
                                DrawKolonDonatiFirkete(tr, btr, Y, x, zStart, zHoriz, hookDir, k90, rBend, fGor.Value.B, fGor.Value.C);
                            else
                                DrawKolonDonatiGonye(tr, btr, Y, x, zStart, zHoriz, hookDir, k90, rBend, fGor.Value.B);
                        }
                        else
                            DrawKolonFinisGonyeFirkete(tr, btr, Y, x, zStart, zHoriz, hookDir, k90, rBend, dia, hookIn);
                    }
                    else if (matched)
                    {
                        double upX = barXs[i + 1][upIdx];
                        DrawKolonDonatiBirAltiGecis(tr, btr, X, Y, bx, upX, zStart, zSof, stories[i].zTop, zEndCont);
                    }
                    else
                    {
                        AppendDonatiPline(tr, btr, new[]
                        {
                            new Point2d(x, Y(zStart)),
                            new Point2d(x, Y(zEndCont))
                        }, null);
                    }
                }

                if (nextExists && barAllPts[i + 1] != null && barAllPts[i + 1].Count > 0)
                {
                    var filizXs = new List<double>();
                    if (renamePolyGor && matchUpPlan != null && upPlanPts != null)
                    {
                        var seen = new HashSet<int>();
                        for (int u = 0; u < upPlanPts.Count; u++)
                        {
                            if (u < matchUpPlan.Length && matchUpPlan[u] >= 0) continue;
                            int xi = (int)Math.Round(upPlanPts[u].p.X * 10.0);
                            if (!seen.Add(xi)) continue;
                            filizXs.Add(upPlanPts[u].p.X);
                        }
                    }
                    else
                    {
                        var matchedUpX = new List<double>();
                        if (matchUp != null && barXs[i + 1] != null)
                        {
                            for (int b = 0; b < matchUp.Length; b++)
                            {
                                int ui = matchUp[b];
                                if (ui >= 0 && ui < barXs[i + 1].Count)
                                    matchedUpX.Add(barXs[i + 1][ui]);
                            }
                        }
                        Envelope eUp = null;
                        try
                        {
                            Geometry gUp = rot != null ? rot.Transform(stories[i + 1].poly) : stories[i + 1].poly;
                            if (gUp != null && !gUp.IsEmpty) eUp = gUp.EnvelopeInternal;
                        }
                        catch { }
                        filizXs = CollectKesitDegisimExtraFilizXs(
                            barAllPts[i], barAllPts[i + 1], matchedUpX, eUp);
                    }
                    int diaU = diaMm[i + 1] >= 6 ? diaMm[i + 1] : dia;
                    double lbU = Ts500KenetlenmeLbCm(diaU, fck, fyk);
                    double eFiliz = CeilTo5Cm(Math.Max(1.50 * lbU, 40.0 * diaU / 10.0));
                    double lbUp = CeilTo5Cm(lbU);
                    double zFilizBot = stories[i].zTop - eFiliz;
                    if (zFilizBot < zCbot + 5.0) zFilizBot = zCbot + 5.0;
                    if (clipFromBelow) zFilizBot = Math.Max(zFilizBot, zClipBot);
                    double zFilizTop = spliceBot[i + 1] + lbUp;
                    if (zFilizTop < stories[i].zTop + lbUp)
                        zFilizTop = stories[i].zTop + lbUp;
                    if (ustPerde)
                        zFilizTop = stories[i].zTop + CeilTo5Cm(Math.Max(1.50 * lbU, 30.0));
                    else if (isBaslik[i] && !isBaslik[i + 1])
                        zFilizTop = Math.Max(zFilizTop, spliceTop[i + 1]);
                    if (filizXs.Count > 0 && zFilizTop - zFilizBot >= 10.0)
                    {
                        foreach (double fx in filizXs)
                        {
                            double x = X(fx);
                            AppendDonatiPline(tr, btr, new[]
                            {
                                new Point2d(x, Y(zFilizBot)),
                                new Point2d(x, Y(zFilizTop))
                            }, null);
                        }
                    }
                }

                if (first && hasTemel && !clipFromBelow)
                {
                    double bHook = CeilTo5Cm(12.0 * dia / 10.0);
                    double lbk = 0.75 * Ts500KenetlenmeLbCm(dia, fck, fyk);
                    double a = zCbot - (zTemelBot + 5.0);
                    if (a + bHook < lbk) bHook = CeilTo5Cm(Math.Max(bHook, lbk - Math.Max(a, 0)));
                    double zFilizBot = zTemelBot + 5.0;
                    double zFilizTop = spliceTop[i];
                    // Perde başlığı: perde görünüşü gibi temel filiz, kolon altından 1,50 ℓb.
                    if (isBaslik[i])
                    {
                        double lbF = Ts500KenetlenmeLbCm(dia, fck, fyk);
                        zFilizTop = zCbot + CeilTo5Cm(Math.Max(1.50 * lbF, 30.0));
                    }
                    // Tek parça: yalnız temel kancası; düşey kısım kolon çubuğuyla birlikte çizildi.
                    if (tekParcaTemel)
                        zFilizTop = zFilizBot + rBend + 1.0;
                    else if (zFilizTop - zFilizBot < 10.0) continue;
                    for (int b = 0; b < n; b++)
                    {
                        double bx = barXs[i][b];
                        double x = X(bx);
                        double hookDir = bx <= midX ? 1.0 : -1.0;
                        double bulge = hookDir > 0 ? -k90 : k90;
                        AppendDonatiPline(tr, btr, new[]
                        {
                            new Point2d(x + hookDir * bHook, Y(zFilizBot)),
                            new Point2d(x + hookDir * rBend, Y(zFilizBot)),
                            new Point2d(x, Y(zFilizBot + rBend)),
                            new Point2d(x, Y(zFilizTop))
                        }, new[] { 0.0, bulge, 0.0, 0.0 });
                    }
                }
            }
        }

        /// <summary>
        /// KOLONDUSEY perde görünüşü: kesitteki uzun-yüz düşeyler.
        /// Filiz 1,50 ℓb, perde tabanından. Kesit değişmeden eşleştirme yok (Hcr→normal düz 1,50 ℓb).
        /// Üstte kolon varsa aynı çap + kiriş 1/6; kolon içi düz ve ekstra filiz, kolon ℓb bölgesi üstüne.
        /// </summary>
        private void DrawPerdeGorunusDuseyDonatilar(
            Transaction tr,
            BlockTableRecord btr,
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            Func<double, double> X,
            Func<double, double> Y,
            double zDrawBot,
            List<(double x0, double x1, double z0, double z1)> temelSpans,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            bool polygonArmView = false,
            int? onlyFloorIndex = null)
        {
            if (tr == null || btr == null || col == null || stories == null || stories.Count == 0 || X == null || Y == null)
                return;
            const double pas = 4.0;
            const double rBend = 2.0;
            const double k90 = 0.41421356237;
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            bool hasTemel = temelSpans != null && temelSpans.Count > 0;
            double zTemelBot = hasTemel ? temelSpans.Min(t => t.z0) : stories[0].zBot;
            var bars = new List<(double x, int dia)>[stories.Count];
            var allPts = new List<Point2d>[stories.Count];
            var env = new Envelope[stories.Count];
            var colTh = new double[stories.Count];
            var isPerde = new bool[stories.Count];
            var isKolon = new bool[stories.Count];

            for (int i = 0; i < stories.Count; i++)
            {
                var st = stories[i];
                bars[i] = new List<(double x, int dia)>();
                allPts[i] = new List<Point2d>();
                colTh[i] = 25.0;
                if (st.poly == null || st.poly.IsEmpty) continue;
                Geometry g;
                try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
                catch { g = st.poly; }
                var e = g.EnvelopeInternal;
                env[i] = e;
                if (IsKolonKesitPoligonKesit(g, e)) continue;
                double longCm = Math.Max(e.Width, e.Height);
                double shortCm = Math.Min(e.Width, e.Height);
                if (IsDepremPerdeBoyOrani(longCm, shortCm))
                {
                    isPerde[i] = true;
                    colTh[i] = Math.Max(8.0, shortCm);
                    if (KolonDuseyArmStory(col, st.floorIndex, polygonArmView))
                    {
                        Geometry fullF = TryGetKolonFloorPolygon(st.floorIndex, KdCol(col, st.floorIndex)) ?? st.poly;
                        bars[i] = CollectPoligonArmGorunusBars(fullF, st.poly, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                        allPts[i] = new List<Point2d>(bars[i].Count);
                        for (int k = 0; k < bars[i].Count; k++)
                            allPts[i].Add(new Point2d(bars[i][k].x, 0.5 * (e.MinY + e.MaxY)));
                    }
                    else
                    {
                        bars[i] = CollectPerdeGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));
                        var pPts = CollectPerdeKesitBarPoints(e, st.floorIndex, KdColNo(col, st.floorIndex));
                        if (pPts != null)
                        {
                            allPts[i] = new List<Point2d>(pPts.Count);
                            for (int k = 0; k < pPts.Count; k++)
                                allPts[i].Add(pPts[k].p);
                        }
                    }
                }
                else
                {
                    isKolon[i] = true;
                    colTh[i] = Math.Max(8.0, shortCm);
                    if (KolonDuseyArmStory(col, st.floorIndex, polygonArmView))
                    {
                        Geometry fullF = TryGetKolonFloorPolygon(st.floorIndex, KdCol(col, st.floorIndex)) ?? st.poly;
                        bars[i] = CollectPoligonArmGorunusBars(fullF, st.poly, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                        allPts[i] = new List<Point2d>(bars[i].Count);
                        for (int k = 0; k < bars[i].Count; k++)
                            allPts[i].Add(new Point2d(bars[i][k].x, 0.5 * (e.MinY + e.MaxY)));
                    }
                    else
                    {
                        bars[i] = CollectKolonGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));
                        allPts[i] = CollectKolonKesitBarPoints(e, st.floorIndex, KdColNo(col, st.floorIndex));
                    }
                }
            }

            for (int i = 0; i < stories.Count; i++)
            {
                if (!TryKatKatStoryDraw(onlyFloorIndex, stories, i, out bool clipFromBelow, out double zClipBot))
                    continue;
                if (!isPerde[i] || bars[i] == null || bars[i].Count == 0) continue;
                bool last = i == stories.Count - 1;
                bool first = i == 0;
                double zCbot = first ? zDrawBot : stories[i].zBot;
                double hookIn = Math.Max(2.0 * rBend + 1.0, colTh[i] - 2.0 * pas);
                int n = bars[i].Count;
                bool nextPerde = !last && i + 1 < stories.Count && isPerde[i + 1]
                    && bars[i + 1] != null && bars[i + 1].Count > 0;
                bool nextKolon = !last && i + 1 < stories.Count && isKolon[i + 1]
                    && bars[i + 1] != null && bars[i + 1].Count > 0;
                bool kesitDegisti = nextPerde
                    && KolonKesitPlanFarkli(stories[i].poly, stories[i + 1].poly, stories[i].majorDeg);
                double midX = 0.5 * (stories[i].lo + stories[i].hi);
                double zHorizPre = stories[i].zTop - pas;
                double zSof = KolonNetYukseklikUstKot(beamRuns, stories[i].lo, stories[i].hi, zCbot, stories[i].zTop);
                if (zSof < zCbot + 2.0) zSof = zCbot + 2.0;
                if (zSof > stories[i].zTop) zSof = stories[i].zTop;
                double h16 = stories[i].zTop - zSof;
                if (h16 < 6.0) h16 = 6.0;
                var xsNow = bars[i].Select(b => b.x).ToList();
                var xsUp = (nextPerde || nextKolon) ? bars[i + 1].Select(b => b.x).ToList() : null;
                // İsim+kesit değişimi (S1-40 → SC-39): açılımdaki plan eşleşmesi gibi aynı çap.
                bool isimDegisti = kesitDegisti
                    && KdColNo(col, stories[i].floorIndex) != KdColNo(col, stories[i + 1].floorIndex);
                int[] matchUp = (nextKolon || isimDegisti)
                    ? MatchSameDiaBarsTbdY16(bars[i], bars[i + 1], h16)
                    : ((nextPerde && kesitDegisti) ? MatchKolonBarsTbdY16(xsNow, xsUp, h16) : null);
                double upLo = (nextPerde || nextKolon) ? stories[i + 1].lo : stories[i].lo;
                double upHi = (nextPerde || nextKolon) ? stories[i + 1].hi : stories[i].hi;
                double midHook = (nextPerde || nextKolon) ? 0.5 * (upLo + upHi) : midX;
                const double kolonIcKenarCm = 5.5;
                double lbKolonBolge = 0;
                double zKolonLbUst = 0;
                if (nextKolon)
                {
                    int dCol = 14;
                    foreach (var cb in bars[i + 1])
                        if (cb.dia > dCol) dCol = cb.dia;
                    lbKolonBolge = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(dCol, fck, fyk), 30.0));
                    double zColBot = stories[i + 1].zBot;
                    double zColNet = KolonNetYukseklikUstKot(
                        beamRuns, stories[i + 1].lo, stories[i + 1].hi, zColBot, stories[i + 1].zTop);
                    if (zColNet < zColBot + 2.0) zColNet = zColBot + 2.0;
                    KolonOrtUcdeBindirme(zColBot, zColNet, lbKolonBolge, out _, out zKolonLbUst);
                    if (zKolonLbUst < stories[i].zTop + lbKolonBolge)
                        zKolonLbUst = stories[i].zTop + lbKolonBolge;
                }

                KdFinisCtx finisCtxP = null;
                bool finisCtxDenendiP = false;
                for (int b = 0; b < n; b++)
                {
                    double bx = bars[i][b].x;
                    int dia = bars[i][b].dia >= 6 ? bars[i][b].dia : 14;
                    double lb = Ts500KenetlenmeLbCm(dia, fck, fyk);
                    double lapWall = CeilTo5Cm(Math.Max(1.50 * lb, 30.0));
                    double zEndCont;
                    if (nextKolon)
                        zEndCont = zKolonLbUst;
                    else if (last || !nextPerde)
                        zEndCont = stories[i].zTop;
                    else
                        zEndCont = stories[i].zTop + lapWall;
                    double x = X(bx);
                    int upIdx = matchUp != null && b < matchUp.Length ? matchUp[b] : -1;
                    bool matched = (nextPerde || nextKolon) && upIdx >= 0 && xsUp != null && upIdx < xsUp.Count;
                    bool insideUp = nextKolon
                        ? (bx >= upLo + kolonIcKenarCm && bx <= upHi - kolonIcKenarCm)
                        : (nextPerde && bx >= upLo + pas && bx <= upHi - pas);
                    if (clipFromBelow)
                    {
                        if ((last && !nextKolon) || (!matched && !insideUp)) continue;
                        double zDraw1 = zEndCont;
                        if (zDraw1 < zClipBot + 2.0) continue;
                        double xDraw = matched ? X(xsUp[upIdx]) : x;
                        AppendDonatiPline(tr, btr, new[]
                        {
                            new Point2d(xDraw, Y(zClipBot)),
                            new Point2d(xDraw, Y(zDraw1))
                        }, null);
                    }
                    else if ((last && !nextKolon) || (!matched && !insideUp))
                    {
                        double zHoriz = zHorizPre;
                        if (zHoriz < zCbot + 15.0) zHoriz = zCbot + 20.0;
                        double hookDir = bx <= midHook ? 1.0 : -1.0;
                        // TBDY 7.3.3.2: perde düşeyi kalınlık yönünde; karşıda kiriş/kapama perdesi yoksa firkete.
                        KdFinis? fP = null;
                        try
                        {
                            if (!finisCtxDenendiP)
                            {
                                finisCtxDenendiP = true;
                                finisCtxP = BuildKolonFinisCtx(col, stories[i].floorIndex, stories[i].poly, rot,
                                    stories[i].zTop, dia, true);
                            }
                            if (finisCtxP != null && finisCtxP.E != null)
                            {
                                var eP = finisCtxP.E;
                                double yP = eP.Height <= eP.Width ? eP.MinY + pas : 0.5 * (eP.MinY + eP.MaxY);
                                double xP = eP.Height <= eP.Width ? bx : eP.MinX + pas;
                                fP = KdFinisCubuk(finisCtxP, dia, zHoriz, xP, yP, zHoriz - zCbot);
                            }
                        }
                        catch { fP = null; }
                        if (fP.HasValue)
                        {
                            if (fP.Value.Firkete)
                                DrawKolonDonatiFirkete(tr, btr, Y, x, zCbot, zHoriz, hookDir, k90, rBend, fP.Value.B, fP.Value.C);
                            else
                                DrawKolonDonatiGonye(tr, btr, Y, x, zCbot, zHoriz, hookDir, k90, rBend, fP.Value.B);
                        }
                        else
                            DrawKolonFinisGonyeFirkete(tr, btr, Y, x, zCbot, zHoriz, hookDir, k90, rBend, dia, hookIn);
                    }
                    else if (matched)
                    {
                        double upX = xsUp[upIdx];
                        DrawKolonDonatiBirAltiGecis(tr, btr, X, Y, bx, upX, zCbot, zSof, stories[i].zTop, zEndCont);
                    }
                    else
                    {
                        AppendDonatiPline(tr, btr, new[]
                        {
                            new Point2d(x, Y(zCbot)),
                            new Point2d(x, Y(zEndCont))
                        }, null);
                    }
                }

                // Üst kesitte alttan gelmeyen düşeyler için ek filiz: kolona geçişte ve
                // isim+kesit değişen perdede (poligon kolu → SC perdesi); açılımla aynı.
                if (nextKolon || isimDegisti)
                {
                    var matchedUpX = new List<double>();
                    if (matchUp != null && bars[i + 1] != null)
                    {
                        for (int b = 0; b < matchUp.Length; b++)
                        {
                            int ui = matchUp[b];
                            if (ui >= 0 && ui < bars[i + 1].Count)
                                matchedUpX.Add(bars[i + 1][ui].x);
                        }
                    }
                    var filizXs = CollectKesitDegisimExtraFilizXs(
                        allPts[i], allPts[i + 1], matchedUpX, env[i + 1]);
                    int diaU = 14;
                    foreach (var cb in bars[i + 1])
                        if (cb.dia > diaU) diaU = cb.dia;
                    double lbU = Ts500KenetlenmeLbCm(diaU, fck, fyk);
                    double filizDown = CeilTo5Cm(Math.Max(1.50 * lbU, 30.0));
                    double zFbot = stories[i].zTop - filizDown;
                    if (zFbot < zCbot + 5.0) zFbot = zCbot + 5.0;
                    if (clipFromBelow) zFbot = Math.Max(zFbot, zClipBot);
                    double zFtop = nextKolon ? zKolonLbUst : stories[i].zTop + filizDown;
                    if (filizXs != null && filizXs.Count > 0 && zFtop - zFbot >= 10.0)
                    {
                        foreach (double fx in filizXs)
                        {
                            double x = X(fx);
                            AppendDonatiPline(tr, btr, new[]
                            {
                                new Point2d(x, Y(zFbot)),
                                new Point2d(x, Y(zFtop))
                            }, null);
                        }
                    }
                }

                if (first && !clipFromBelow)
                {
                    for (int b = 0; b < n; b++)
                    {
                        double bx = bars[i][b].x;
                        int dia = bars[i][b].dia >= 6 ? bars[i][b].dia : 14;
                        double lb = Ts500KenetlenmeLbCm(dia, fck, fyk);
                        double lap = CeilTo5Cm(Math.Max(1.50 * lb, 30.0));
                        double bHook = CeilTo5Cm(12.0 * dia / 10.0);
                        double zFilizBot = hasTemel ? zTemelBot + 5.0 : zCbot;
                        if (hasTemel)
                        {
                            double lbk = 0.75 * lb;
                            double a = zCbot - zFilizBot;
                            if (a + bHook < lbk) bHook = CeilTo5Cm(Math.Max(bHook, lbk - Math.Max(a, 0)));
                        }
                        double zFilizTop = zCbot + lap;
                        if (zFilizTop - zFilizBot < 10.0) continue;
                        double x = X(bx);
                        double hookDir = bx <= midX ? 1.0 : -1.0;
                        double bulge = hookDir > 0 ? -k90 : k90;
                        if (hasTemel && zFilizBot < zCbot - 1.0)
                        {
                            AppendDonatiPline(tr, btr, new[]
                            {
                                new Point2d(x + hookDir * bHook, Y(zFilizBot)),
                                new Point2d(x + hookDir * rBend, Y(zFilizBot)),
                                new Point2d(x, Y(zFilizBot + rBend)),
                                new Point2d(x, Y(zFilizTop))
                            }, new[] { 0.0, bulge, 0.0, 0.0 });
                        }
                        else
                        {
                            AppendDonatiPline(tr, btr, new[]
                            {
                                new Point2d(x, Y(zCbot)),
                                new Point2d(x, Y(zFilizTop))
                            }, null);
                        }
                    }
                }
            }
        }

        /// <summary>Perde kesit uzun yüz düşeyler: uç ve gövde çapı ayrı (1,50 ℓb için).</summary>
        private List<(double x, int dia)> CollectPerdeGorunusLongFaceBars(Geometry gRot, int floorIndex, int colNo)
        {
            var bars = new List<(double x, int dia)>();
            if (gRot == null || gRot.IsEmpty) return bars;
            var e = gRot.EnvelopeInternal;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0 || lw < 6.0 * bw - 0.01) return bars;
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            if (lu < 8.0) return bars;

            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            int ucPerLayer = 8, ucDia = 14, govdePerLayer = 0, govdeDia = 12;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donatiRaw, out _) &&
                KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(donatiRaw, out int pUc, out int dUc, out int pGv, out int dGv))
            {
                ucPerLayer = pUc;
                ucDia = BaslikMinCapMm(dUc); // TBDY: perde ucunda en az Ø14
                govdePerLayer = pGv;
                govdeDia = dGv;
            }
            // Kesit (DrawPerdeKesitUcBolgeleri) ile aynı: başlık geçiş katında ara değer uç donatısı.
            TryInterpolatePerdeBaslikGecisUcDonati(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia);
            if (ucDia < 6) ucDia = 14;
            if (govdeDia < 6) govdeDia = 12;
            ApplyPerdeUstKatEnAz(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia, ref govdePerLayer, ref govdeDia);
            int nUcEnd = Math.Max(4, ucPerLayer);
            double govdeSpan = Math.Max(1.0, lw - 2.0 * lu - 2.0 * pas);
            int nGovdeFace = ResolvePerdeGovdeYuzAdet(govdePerLayer, govdeSpan);

            double minInner = 2.0 * rad + 2.0;
            double innerPas = pas;
            if (lu - 2.0 * pas < minInner)
                innerPas = Math.Max(0.0, (lu - minInner) * 0.5);
            double barLo = pas + rad;
            double sKenar = bw - 2.0 * barLo;
            double longSpan = lu - innerPas - pas - 2.0 * rad;
            if (sKenar < 1.0) sKenar = 1.0;
            if (longSpan < 1.0) longSpan = 1.0;
            ResolvePerdeUcBarDagilim(nUcEnd, longSpan, sKenar, ucDia / 10.0, PerdeAltKatAlinTek(lw, bw, floorIndex, colNo), out int nLongUse, out _, out _);

            bool longIsX = e.Width >= e.Height;
            if (longIsX)
            {
                double xL0 = e.MinX + barLo, xL1 = e.MinX + lu - innerPas - rad;
                double xR0 = e.MaxX - lu + innerPas + rad, xR1 = e.MaxX - barLo;
                if (xL1 < xL0 + 1.0) xL1 = xL0;
                if (xR1 < xR0 + 1.0) xR0 = xR1;
                var xsL = PerdeKesitEsitKonumlar(xL0, xL1, nLongUse);
                var xsR = PerdeKesitEsitKonumlar(xR0, xR1, nLongUse);
                double innerL = xsL[xsL.Length - 1], innerR = xsR[0];
                // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerR - innerL);
                var xsG = PerdeKesitAraKonumlar(innerL, innerR, nGovdeFace);
                AddUniquePerdeGorunusBars(bars, xsL, ucDia);
                AddUniquePerdeGorunusBars(bars, xsG, govdeDia);
                AddUniquePerdeGorunusBars(bars, xsR, ucDia);
            }
            else
            {
                AddUniquePerdeGorunusBars(bars, new[] { e.MinX + barLo, e.MaxX - barLo }, ucDia);
            }
            bars.Sort((a, b) => a.x.CompareTo(b.x));
            return bars;
        }

        private static void AddUniquePerdeGorunusBars(List<(double x, int dia)> dst, double[] src, int dia)
        {
            if (dst == null || src == null) return;
            for (int i = 0; i < src.Length; i++)
            {
                bool have = false;
                for (int j = 0; j < dst.Count; j++)
                {
                    if (Math.Abs(dst[j].x - src[i]) < 0.8) { have = true; break; }
                }
                if (!have) dst.Add((src[i], dia));
            }
        }

        /// <summary>
        /// Perde→kolon: yalnız aynı çap, kiriş yüksekliğinde |Δx| ≤ h/6.
        /// </summary>
        private static int[] MatchSameDiaBarsTbdY16(
            List<(double x, int dia)> lower,
            List<(double x, int dia)> upper,
            double hAvail)
        {
            int nL = lower == null ? 0 : lower.Count;
            var match = new int[nL];
            for (int i = 0; i < nL; i++) match[i] = -1;
            if (nL == 0 || upper == null || upper.Count == 0) return match;
            double dMax = Math.Max(hAvail, 6.0) / 6.0;
            var usedU = new bool[upper.Count];
            var usedL = new bool[nL];
            var cand = new List<(int l, int u, double d)>(nL * upper.Count);
            for (int l = 0; l < nL; l++)
            {
                int dL = lower[l].dia >= 6 ? lower[l].dia : 14;
                for (int u = 0; u < upper.Count; u++)
                {
                    int dU = upper[u].dia >= 6 ? upper[u].dia : 14;
                    if (dL != dU) continue;
                    cand.Add((l, u, Math.Abs(lower[l].x - upper[u].x)));
                }
            }
            cand.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var p in cand)
            {
                if (usedL[p.l] || usedU[p.u]) continue;
                if (p.d > dMax + 0.05) continue;
                usedL[p.l] = true;
                usedU[p.u] = true;
                match[p.l] = p.u;
            }
            return match;
        }

        /// <summary>
        /// Yalnız: alt kat poligon (kinds=2) + üst kat farklı kolon no + üst poligon değil
        /// (CP_03 S-16→A-33). Diğer tüm geçişlerde false — genel açılım/görünüşe dokunma.
        /// </summary>
        private bool IsPoligonUstIsimKesitDegisim(
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int[] kinds,
            int i,
            AffineTransformation rot)
        {
            if (col == null || stories == null || kinds == null) return false;
            if (i < 0 || i + 1 >= stories.Count) return false;
            if (kinds[i] != 2) return false;
            var st = stories[i];
            var up = stories[i + 1];
            if (up.poly == null || up.poly.IsEmpty) return false;
            int nLo = KdColNo(col, st.floorIndex);
            int nUp = KdColNo(col, up.floorIndex);
            if (nLo < 1 || nUp < 1 || nLo == nUp) return false;
            Geometry gUp;
            try { gUp = rot != null ? rot.Transform(up.poly) : up.poly; }
            catch { gUp = up.poly; }
            if (gUp == null || gUp.IsEmpty) return false;
            if (IsKolonKesitPoligonKesit(gUp, gUp.EnvelopeInternal)) return false;
            return true;
        }

        private static bool PointInEnvelopeMargin(Envelope e, double x, double y, double margin)
        {
            if (e == null) return false;
            return x >= e.MinX - margin && x <= e.MaxX + margin
                && y >= e.MinY - margin && y <= e.MaxY + margin;
        }

        /// <summary>Poligon katın tüm düşey noktaları (döndürülmüş plan) — yalnız isim+kesit değişimi.</summary>
        private List<(Point2d p, int dia)> CollectPoligonStoryAllBarPts(
            Geometry poly, AffineTransformation rot, int floorIndex, int colNo)
        {
            var list = new List<(Point2d p, int dia)>();
            if (poly == null || poly.IsEmpty) return list;
            var pts = CollectPoligonArmKesitPts(poly, poly, rot, floorIndex, colNo);
            if (pts == null) return list;
            for (int i = 0; i < pts.Count; i++)
            {
                int d = pts[i].dia >= 6 ? pts[i].dia : 14;
                list.Add((new Point2d(pts[i].x, pts[i].y), d));
            }
            return list;
        }

        /// <summary>
        /// Poligon→isim değişen kolon plan eşleşmesi (TBDY 7.3.3.2).
        /// Aynı çap, plan mesafe ≤ max(h/6, 2.5 cm). Üst zarf dışındaki alt donatı eşleşmez.
        /// Zarf içi ama bu mesafeden uzak çubuk eşleşmiş sayılmaz (ℓb'ye devam eder, üst çubuğu yemez).
        /// </summary>
        private static void MatchPoligonIsimDegisimPlan2d(
            List<(Point2d p, int dia)> lower,
            List<(Point2d p, int dia)> upper,
            double hAvail,
            Envelope eUp,
            out int[] matchLo2Up,
            out int[] matchUp2Lo)
        {
            int nL = lower == null ? 0 : lower.Count;
            int nU = upper == null ? 0 : upper.Count;
            var lo2up = new int[nL];
            var up2lo = new int[nU];
            for (int i = 0; i < nL; i++) lo2up[i] = -1;
            for (int i = 0; i < nU; i++) up2lo[i] = -1;
            matchLo2Up = lo2up;
            matchUp2Lo = up2lo;
            if (nL == 0 || nU == 0 || eUp == null) return;
            // Yalnız 1/6. Daha geniş eşik (h/3, kısa kenar/2) uzak çubuğu yanlış eşler.
            double dMax = Math.Max(Math.Max(hAvail, 6.0) / 6.0, 2.5);
            const double envMargin = 3.0;
            var usedU = new bool[nU];
            var usedL = new bool[nL];
            var cand = new List<(int l, int u, double d)>(nL * nU);
            for (int l = 0; l < nL; l++)
            {
                if (!PointInEnvelopeMargin(eUp, lower[l].p.X, lower[l].p.Y, envMargin))
                    continue;
                int dL = lower[l].dia >= 6 ? lower[l].dia : 14;
                for (int u = 0; u < nU; u++)
                {
                    int dU = upper[u].dia >= 6 ? upper[u].dia : 14;
                    if (dL != dU) continue;
                    double dx = lower[l].p.X - upper[u].p.X;
                    double dy = lower[l].p.Y - upper[u].p.Y;
                    cand.Add((l, u, Math.Sqrt(dx * dx + dy * dy)));
                }
            }
            cand.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var p in cand)
            {
                if (usedL[p.l] || usedU[p.u]) continue;
                if (p.d > dMax + 0.05) continue;
                usedL[p.l] = true;
                usedU[p.u] = true;
                lo2up[p.l] = p.u;
                up2lo[p.u] = p.l;
            }
        }

        /// <summary>
        /// TBDY 2018 7.3.3.2: kesit değişiminde boyuna donatı eğimi 1/6’dan dik olamaz.
        /// Eşleşme: |Δx| ≤ h/6; h = kiriş yüksekliği (oba → kat üstü). Daha yatık eğim serbest.
        /// </summary>
        private static int[] MatchKolonBarsTbdY16(List<double> lower, List<double> upper, double hAvail)
        {
            int nL = lower == null ? 0 : lower.Count;
            var match = new int[nL];
            for (int i = 0; i < nL; i++) match[i] = -1;
            if (nL == 0 || upper == null || upper.Count == 0) return match;
            double dMax = Math.Max(hAvail, 6.0) / 6.0;
            var usedU = new bool[upper.Count];
            var usedL = new bool[nL];
            var cand = new List<(int l, int u, double d)>(nL * upper.Count);
            for (int l = 0; l < nL; l++)
            {
                for (int u = 0; u < upper.Count; u++)
                    cand.Add((l, u, Math.Abs(lower[l] - upper[u])));
            }
            cand.Sort((a, b) => a.d.CompareTo(b.d));
            foreach (var p in cand)
            {
                if (usedL[p.l] || usedU[p.u]) continue;
                if (p.d > dMax + 0.05) continue;
                usedL[p.l] = true;
                usedU[p.u] = true;
                match[p.l] = p.u;
            }
            return match;
        }

        /// <summary>
        /// Kesit değişiminde üst kesitte eşleşmeyen düşeylerin unique X'i — görünüş extra filiz adedi ile aynı.
        /// </summary>
        private static List<double> CollectKesitDegisimExtraFilizXs(
            List<Point2d> loPts,
            List<Point2d> upPts,
            List<double> matchedUpX,
            Envelope eUp)
        {
            var filizXs = new List<double>();
            if (upPts == null || upPts.Count == 0) return filizXs;
            if (loPts == null) loPts = new List<Point2d>();
            if (matchedUpX == null) matchedUpX = new List<double>();
            double yTop = 0, yBot = 0;
            bool hasLongY = TryKolonKesitLongFaceY(eUp, out yTop, out yBot);
            const double tol = 2.5;
            foreach (var u in upPts)
            {
                bool match = false;
                foreach (var lo in loPts)
                {
                    double dx = lo.X - u.X, dy = lo.Y - u.Y;
                    if (dx * dx + dy * dy <= tol * tol) { match = true; break; }
                }
                if (!match && hasLongY && (Math.Abs(u.Y - yTop) < tol || Math.Abs(u.Y - yBot) < tol))
                {
                    foreach (double mx in matchedUpX)
                    {
                        if (Math.Abs(u.X - mx) < tol) { match = true; break; }
                    }
                }
                if (match) continue;
                bool have = false;
                foreach (double fx in filizXs)
                {
                    if (Math.Abs(fx - u.X) < 1.0) { have = true; break; }
                }
                if (!have) filizXs.Add(u.X);
            }
            return filizXs;
        }

        /// <summary>
        /// Kesit izdüşümündeki kırmızı (eşleşmeyen) daire adedi ile aynı: unique X yok, aynı çap XY eşleşmesi.
        /// </summary>
        private static int CountKesitDegisimUnmatchedBars(
            List<(Point2d p, int dia)> loPts,
            List<(Point2d p, int dia)> upPts,
            List<double> matchedUpX,
            Envelope eUp,
            int diaFilter)
        {
            if (upPts == null || upPts.Count == 0) return 0;
            if (loPts == null) loPts = new List<(Point2d p, int dia)>();
            if (matchedUpX == null) matchedUpX = new List<double>();
            double yTop = 0, yBot = 0;
            bool hasLongY = TryKolonKesitLongFaceY(eUp, out yTop, out yBot);
            const double tol = 2.5;
            int n = 0;
            foreach (var u in upPts)
            {
                int dU = u.dia >= 6 ? u.dia : 14;
                if (diaFilter >= 6 && dU != diaFilter) continue;
                bool match = false;
                foreach (var lo in loPts)
                {
                    int dL = lo.dia >= 6 ? lo.dia : 14;
                    if (dL != dU) continue;
                    double dx = lo.p.X - u.p.X;
                    double dy = lo.p.Y - u.p.Y;
                    if (dx * dx + dy * dy <= tol * tol)
                    {
                        match = true;
                        break;
                    }
                }
                if (!match && hasLongY && (Math.Abs(u.p.Y - yTop) < tol || Math.Abs(u.p.Y - yBot) < tol))
                {
                    foreach (double mx in matchedUpX)
                    {
                        if (Math.Abs(u.p.X - mx) < tol)
                        {
                            match = true;
                            break;
                        }
                    }
                }
                if (!match) n++;
            }
            return n;
        }

        /// <summary>Eğim yalnız kiriş yüksekliğinde (oba→üst); bitiş X üst kat düşey donatısı.</summary>
        private void DrawKolonDonatiBirAltiGecis(
            Transaction tr, BlockTableRecord btr,
            Func<double, double> X, Func<double, double> Y,
            double xLo, double xUp, double zStart, double zSoffit, double zBeamTop, double zEndCont)
        {
            if (X == null || Y == null) return;
            double x0 = X(xLo);
            double x1 = X(xUp);
            double zSof = zSoffit;
            if (zSof < zStart + 1.0) zSof = zStart + 1.0;
            double zTop = zBeamTop;
            if (zTop < zSof + 1.0) zTop = zSof + 1.0;
            double zEnd = Math.Max(zEndCont, zTop);
            var pts = new List<Point2d> { new Point2d(x0, Y(zStart)) };
            if (zSof > zStart + 0.5)
                pts.Add(new Point2d(x0, Y(zSof)));
            pts.Add(new Point2d(x1, Y(zTop)));
            if (zEnd > zTop + 0.5)
                pts.Add(new Point2d(x1, Y(zEnd)));
            AppendDonatiPline(tr, btr, pts.ToArray(), null);
        }

        /// <summary>
        /// Finiş: yönetmelik yok. φ≤12 gönye = 12φ (5 cm katları); dar−2·pas’ı geçerse firkete c=20.
        /// φ≥14: b = dar−2·pas, firkete c=30.
        /// </summary>
        private static void ResolveFinisGonyeFirkete(int diaMm, double darEksi2Pas, double rBend, out bool firkete, out double bCm, out double cCm)
        {
            double bCap = darEksi2Pas > 2.0 * rBend ? darEksi2Pas : 2.0 * rBend;
            if (diaMm <= 12)
            {
                double gonye = CeilTo5Cm(12.0 * diaMm / 10.0);
                if (gonye < 5.0) gonye = 5.0;
                if (gonye > bCap + 0.01)
                {
                    firkete = true;
                    bCm = bCap;
                    cCm = 20.0;
                }
                else
                {
                    firkete = false;
                    bCm = gonye;
                    cCm = 0.0;
                }
            }
            else
            {
                firkete = true;
                bCm = bCap;
                cCm = 30.0;
            }
        }

        private void DrawKolonFinisGonyeFirkete(
            Transaction tr, BlockTableRecord btr,
            Func<double, double> Y,
            double x, double zStart, double zHoriz, double hookDir,
            double k90, double rBend, int diaMm, double darEksi2Pas)
        {
            ResolveFinisGonyeFirkete(diaMm, darEksi2Pas, rBend, out bool firkete, out double b, out double c);
            if (firkete)
                DrawKolonDonatiFirkete(tr, btr, Y, x, zStart, zHoriz, hookDir, k90, rBend, b, c);
            else
                DrawKolonDonatiGonye(tr, btr, Y, x, zStart, zHoriz, hookDir, k90, rBend, b);
        }

        private void DrawKolonDonatiGonye(
            Transaction tr, BlockTableRecord btr,
            Func<double, double> Y,
            double x, double zStart, double zHoriz, double hookDir,
            double k90, double rBend, double bCm)
        {
            if (Y == null) return;
            double b = Math.Max(bCm, 2.0 * rBend);
            double bulge = hookDir > 0 ? -k90 : k90;
            AppendDonatiPline(tr, btr, new[]
            {
                new Point2d(x, Y(zStart)),
                new Point2d(x, Y(zHoriz - rBend)),
                new Point2d(x + hookDir * rBend, Y(zHoriz)),
                new Point2d(x + hookDir * b, Y(zHoriz))
            }, new[] { 0.0, bulge, 0.0, 0.0 });
        }

        /// <summary>
        /// TBDY 2018 Şekil 7.2 sağ: firkete yalnız a+b yetmezse. b = kısa kenar−2·paspayı zorunlu; c yokken çizilmez.
        /// </summary>
        private void DrawKolonDonatiFirkete(
            Transaction tr, BlockTableRecord btr,
            Func<double, double> Y,
            double x, double zStart, double zHoriz, double hookDir,
            double k90, double rBend, double bCm, double cCm)
        {
            if (Y == null) return;
            double b = Math.Max(bCm, 2.0 * rBend);
            double c = Math.Max(cCm, 2.0 * rBend);
            double bulge = hookDir > 0 ? -k90 : k90;
            AppendDonatiPline(tr, btr, new[]
            {
                new Point2d(x, Y(zStart)),
                new Point2d(x, Y(zHoriz - rBend)),
                new Point2d(x + hookDir * rBend, Y(zHoriz)),
                new Point2d(x + hookDir * (b - rBend), Y(zHoriz)),
                new Point2d(x + hookDir * b, Y(zHoriz - rBend)),
                new Point2d(x + hookDir * b, Y(zHoriz - c))
            }, new[] { 0.0, bulge, 0.0, bulge, 0.0, 0.0 });
        }

        private List<double> GetKolonGorunusLongFaceBarXs(Geometry gRot, int floorIndex, int colNo)
        {
            var empty = new List<double>();
            if (gRot == null || gRot.IsEmpty) return empty;
            var e = gRot.EnvelopeInternal;
            double rad = KolonKesitEtriyeRadiusCm;
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return empty;
            ResolveKolonKesitBarCounts(x0, y0, x1, y1, rad, floorIndex, colNo,
                out var cTl, out var cTr, out _, out _,
                out int top, out int bot, out _, out _);
            return CollectEdgeCoords(cTl, cTr, Math.Max(top, bot), horizontal: true);
        }

        private List<(double x, int dia)> CollectKolonGorunusLongFaceBars(Geometry gRot, int floorIndex, int colNo)
        {
            var list = new List<(double x, int dia)>();
            var xs = GetKolonGorunusLongFaceBarXs(gRot, floorIndex, colNo);
            if (xs == null || xs.Count == 0) return list;
            int dia = 14;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donati, out _) &&
                !string.IsNullOrWhiteSpace(donati))
            {
                KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                if (d >= 6) dia = d;
            }
            for (int i = 0; i < xs.Count; i++)
                list.Add((xs[i], dia));
            return list;
        }

        /// <summary>
        /// Kat perde düzeninde mi (alt kottan, 1,50 ℓb): bindirme orta 1/3'e sığmıyor veya form
        /// «Perdeye bağlı kolon filizi perde gibi» açık ve kolonun ilk katı perdeye bağlı.
        /// </summary>
        private bool KolonKatPerdeDuzeninde(
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int i,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            ColumnAxisInfo col,
            double zDrawBot = double.NaN)
        {
            return KolonKatBindirmeYetersiz(stories, i, beamRuns, col, zDrawBot)
                || KolonIlkKatPerdeyeBagli(stories, i, col);
        }

        /// <summary>İlk kat (i = 0) kolonu perdeye (kapama perdesi veya perde elemanı) değiyor mu? Seçenek kapalıysa false.</summary>
        private bool KolonIlkKatPerdeyeBagli(
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int i,
            ColumnAxisInfo col)
        {
            if (i != 0 || !KolonDuseySettings.EtkinPerdeBagliKolonFiliz) return false;
            if (stories == null || stories.Count == 0 || col == null || _model?.Floors == null || _model.Columns == null) return false;
            var gf = _ntsDrawFactory;
            if (gf == null) return false;
            int fi = stories[0].floorIndex;
            if (fi < 0 || fi >= _model.Floors.Count) return false;
            var fl = _model.Floors[fi];
            var c0 = KdCol(col, fi);
            Geometry poly;
            try { poly = GetColumnPolygonForTable(fl, c0, 0, 0, gf); }
            catch { return false; }
            if (poly == null || poly.IsEmpty) return false;
            var e = poly.EnvelopeInternal;
            if (IsDepremPerdeBoyOrani(Math.Max(e.Width, e.Height), Math.Min(e.Width, e.Height))) return false;
            bool hit = false;
            ForEachKolonBagliKiris(fl, poly, includeWalls: true, (beam, p, zb, zt) =>
            {
                if (hit || p == null || p.IsEmpty) return;
                if (PolygonsMostlyOverlap(p, poly)) return;
                hit = true;
            });
            if (hit) return true;
            foreach (var other in _model.Columns)
            {
                if (other == null || other.ColumnNo == c0.ColumnNo || !HasColumnOnFloor(fl, other)) continue;
                Geometry po;
                try { po = GetColumnPolygonForTable(fl, other, 0, 0, gf); }
                catch { continue; }
                if (po == null || po.IsEmpty) continue;
                var eo = po.EnvelopeInternal;
                if (eo.MaxX < e.MinX - 3.0 || eo.MinX > e.MaxX + 3.0 || eo.MaxY < e.MinY - 3.0 || eo.MinY > e.MaxY + 3.0) continue;
                if (!IsDepremPerdeBoyOrani(Math.Max(eo.Width, eo.Height), Math.Min(eo.Width, eo.Height))) continue;
                try { if (po.Distance(poly) < 2.0) return true; }
                catch { }
            }
            return false;
        }

        /// <summary>
        /// TBDY 7.3.3.1 bindirmesi net yüksekliğin orta 1/3'üne sığıyor mu? Sahanlık gibi kotu
        /// düşük bir kiriş net yüksekliği kısaltınca ℓb tam verilemez; bu katın düşey donatıları
        /// perde düzeninde (kolon alt kotundan, 1,50 ℓb bindirme) atılır.
        /// </summary>
        private bool KolonKatBindirmeYetersiz(
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int i,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            ColumnAxisInfo col,
            double zDrawBot = double.NaN)
        {
            if (stories == null || i < 0 || i >= stories.Count || col == null) return false;
            var st = stories[i];
            int dia = 14;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, st.floorIndex, KdColNo(col, st.floorIndex), out _, out string donati, out _))
            {
                KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                if (d >= 6) dia = d;
            }
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            double lap = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(dia, fck, fyk), 30.0));
            double zCbot = (i == 0 && IsFiniteCoord(zDrawBot)) ? zDrawBot : st.zBot;
            double zNet = KolonNetYukseklikUstKot(beamRuns, st.lo, st.hi, zCbot, st.zTop);
            if (zNet < zCbot + 2.0) zNet = zCbot + 2.0;
            if (zNet > st.zTop) zNet = st.zTop;
            KolonOrtUcdeBindirme(zCbot, zNet, lap, out double spBot, out double spTop);
            return spTop - spBot < lap - 0.01;
        }

        /// <summary>
        /// Net yüksekliği kısaltan (sahanlık vb.) kiriş, kolonun major yüzü görünüşünde
        /// çizilmiyorsa kesiti KESIT SINIRI katmanında görünüş üzerine işlenir.
        /// </summary>
        private void DrawKolonGorunusGizliKirisKesiti(
            Transaction tr,
            BlockTableRecord btr,
            List<(double x0, double x1, double zb, double zt)> sapKiris,
            List<(double x0, double x1, double zb, double zt)> kenarKiris,
            double colLo, double colHi, double zBot, double zTop,
            Func<double, double> X, Func<double, double> Y)
        {
            if (tr == null || btr == null || sapKiris == null || X == null || Y == null) return;
            double zbEn = double.NaN;
            foreach (var b in sapKiris)
            {
                if (Math.Max(b.x0, b.x1) < colLo - 6.0 || Math.Min(b.x0, b.x1) > colHi + 6.0) continue;
                if (b.zb < zBot + 30.0 || b.zb > zTop - 5.0) continue;
                if (double.IsNaN(zbEn) || b.zb < zbEn) zbEn = b.zb;
            }
            if (double.IsNaN(zbEn)) return;
            foreach (var b in sapKiris)
            {
                if (Math.Abs(b.zb - zbEn) > 2.0 || b.zt - b.zb < 1.0) continue;
                double x0 = Math.Min(b.x0, b.x1), x1 = Math.Max(b.x0, b.x1);
                if (x1 < colLo - 6.0 || x0 > colHi + 6.0) continue;
                // Kolon yüzünden taşan kiriş görünüşte kenar kirişi olarak zaten çizilir.
                if (x0 < colLo - 2.0 || x1 > colHi + 2.0) continue;
                if (KenarKirisGorunuyor(kenarKiris, x0, x1, b.zb)) continue;
                if (x0 < colLo) x0 = colLo;
                if (x1 > colHi) x1 = colHi;
                if (x1 - x0 < 1.0) continue;
                // Kiriş gerçek eninde ve kolona değdiği yerde.
                AppendClosedRect(tr, btr, X(x0), Y(b.zb), X(x1), Y(b.zt), LayerKesitSiniri);
            }
        }

        private static bool KenarKirisGorunuyor(
            List<(double x0, double x1, double zb, double zt)> kenarKiris,
            double x0, double x1, double zb)
        {
            if (kenarKiris == null) return false;
            foreach (var k in kenarKiris)
            {
                if (Math.Abs(k.zb - zb) > 2.0) continue;
                if (Math.Max(k.x0, k.x1) <= x0 + 1.0 || Math.Min(k.x0, k.x1) >= x1 - 1.0) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Kat kat açılımda görünüş üstü: üst kata çıkan düşey donatı bindirme/filiz kotu.
        /// Kat tipi ayrımı DrawKolonDuseyDonatiAcilim ile aynıdır; kesim hizası donatı
        /// açılımının üst noktasına oturur (perde başlığı ve poligon kolon kolu dahil).
        /// </summary>
        private double KolonDuseyYukariCikanDonatiZ(
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int i,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            AffineTransformation rot,
            ColumnAxisInfo col,
            bool polygonArmView = false)
        {
            if (stories == null || i < 0 || i >= stories.Count) return 0;
            var st = stories[i];
            bool nextExists = i + 1 < stories.Count && stories[i + 1].poly != null && !stories[i + 1].poly.IsEmpty;
            if (!nextExists) return st.zTop;
            int kThis = KolonDuseyStoryKind(st.poly, rot, KolonDuseyArmStory(col, st.floorIndex, polygonArmView));
            int kNext = KolonDuseyStoryKind(stories[i + 1].poly, rot,
                KolonDuseyArmStory(col, stories[i + 1].floorIndex, polygonArmView));
            // Bindirme orta 1/3'e sığmayan kat perde düzenindedir (alt kottan, 1,50 ℓb).
            // Üst kat perde düzenindeyse alttan gelen çubuk 1,50 ℓb bindirir; bu kat perde
            // düzeninde ama üst kat normal ise çubuk üst katın ℓb bölgesi ucuna kadar çıkar.
            bool yetBu = KolonKatPerdeDuzeninde(stories, i, beamRuns, col);
            bool yetUst = KolonKatPerdeDuzeninde(stories, i + 1, beamRuns, col);
            if (yetUst && kThis == 0) kThis = 2;
            else if (yetBu && kThis == 0 && kNext == 0) kThis = 1;
            int dia = 14;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, st.floorIndex, KdColNo(col, st.floorIndex), out _, out string donati, out _))
            {
                KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                if (d >= 6) dia = d;
            }
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            double lb = Ts500KenetlenmeLbCm(dia, fck, fyk);
            var up = stories[i + 1];
            double zUpNet = KolonNetYukseklikUstKot(beamRuns, up.lo, up.hi, up.zBot, up.zTop);
            if (zUpNet < up.zBot + 2.0) zUpNet = up.zBot + 2.0;
            double zEnd;
            if (kThis == 0)
            {
                KolonOrtUcdeBindirme(up.zBot, zUpNet, CeilTo5Cm(Math.Max(lb, 30.0)), out _, out zEnd);
            }
            else if ((kThis == 1 || kThis == 2) && kNext == 0)
            {
                // Perde / poligon → kolon: üst kat orta 1/3 ℓb (filiz yükseltmesi).
                int dCol = dia;
                if (_kolonDuseyGpr != null && _model?.Floors != null &&
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                        _kolonDuseyGpr, _model.Floors, up.floorIndex, KdColNo(col, up.floorIndex), out _, out string donUp, out _))
                {
                    KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donUp, out int dU);
                    if (dU >= 6) dCol = dU;
                }
                double lbC = CeilTo5Cm(Math.Max(Ts500KenetlenmeLbCm(dCol, fck, fyk), 30.0));
                KolonOrtUcdeBindirme(up.zBot, zUpNet, lbC, out _, out zEnd);
                if (zEnd < st.zTop + lbC)
                    zEnd = st.zTop + lbC;
            }
            else
                zEnd = st.zTop + CeilTo5Cm(Math.Max(1.50 * lb, 30.0));
            return Math.Max(st.zTop, zEnd);
        }

        /// <summary>
        /// Kat kat pafta: bu katın donatısı + alttan gelip kolon alt kotunun üstünde kalan düşeyler.
        /// </summary>
        private static bool TryKatKatStoryDraw(
            int? onlyFloorIndex,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int i,
            out bool clipFromBelow,
            out double zClipBot)
        {
            clipFromBelow = false;
            zClipBot = 0;
            if (stories == null || i < 0 || i >= stories.Count) return false;
            if (!onlyFloorIndex.HasValue) return true;
            if (stories[i].floorIndex == onlyFloorIndex.Value) return true;
            if (i + 1 < stories.Count && stories[i + 1].floorIndex == onlyFloorIndex.Value)
            {
                clipFromBelow = true;
                zClipBot = stories[i + 1].zBot;
                return true;
            }
            return false;
        }

        /// <summary>
        /// TBDY 7.3.3.1: net yükseklik = kolon alt kotu → bağlı kirişlerin en alt (oba) kotu.
        /// Bindirme orta 1/3 içinde mümkün olduğunca aşağı; başlangıç/bitiş 5 cm katı.
        /// </summary>
        private static void KolonOrtUcdeBindirme(double zBot, double zNetTop, double lap, out double zSpliceBot, out double zSpliceTop)
        {
            double hn = Math.Max(zNetTop - zBot, 1.0);
            double zoneLo = hn / 3.0;
            double zoneHi = 2.0 * hn / 3.0;
            double L = CeilTo5Cm(Math.Max(lap, 5.0));
            double zoneW5 = FloorTo5Cm(zoneHi - zoneLo);
            if (L > zoneW5 && zoneW5 >= 5.0)
                L = zoneW5;
            double offBot = CeilTo5Cm(zoneLo);
            double offTop = offBot + L;
            double offHi = FloorTo5Cm(zoneHi);
            if (offTop > offHi + 0.05 && offHi - L >= CeilTo5Cm(zoneLo) - 0.05)
            {
                offBot = FloorTo5Cm(offHi - L);
                if (offBot < CeilTo5Cm(zoneLo) - 0.05)
                    offBot = CeilTo5Cm(zoneLo);
                offTop = offBot + L;
            }
            zSpliceBot = zBot + offBot;
            zSpliceTop = zBot + offTop;
        }

        /// <summary>Kolona bağlanan kirişlerin bu kattaki en düşük oba kotu; yoksa kolon üstü.</summary>
        private static double KolonNetYukseklikUstKot(
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            double colLo, double colHi, double zColBot, double zColTop)
        {
            double best = double.NaN;
            if (beamRuns != null)
            {
                foreach (var b in beamRuns)
                {
                    if (Math.Max(b.x0, b.x1) < colLo - 6.0 || Math.Min(b.x0, b.x1) > colHi + 6.0)
                        continue;
                    if (b.zb < zColBot + 30.0 || b.zb > zColTop + 25.0)
                        continue;
                    if (double.IsNaN(best) || b.zb < best)
                        best = b.zb;
                }
            }
            return double.IsNaN(best) ? zColTop : best;
        }

        /// <summary>Kolona saplanan kirişlerden obası en yüksek olanın alt kotu; yoksa kolon üstü.</summary>
        private static double KolonKirisEnYuksekObaKot(
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            double colLo, double colHi, double zColBot, double zColTop)
        {
            double best = double.NaN;
            if (beamRuns != null)
            {
                foreach (var b in beamRuns)
                {
                    if (Math.Max(b.x0, b.x1) < colLo - 6.0 || Math.Min(b.x0, b.x1) > colHi + 6.0)
                        continue;
                    if (b.zb < zColBot + 30.0 || b.zb > zColTop + 25.0)
                        continue;
                    if (double.IsNaN(best) || b.zb > best)
                        best = b.zb;
                }
            }
            return double.IsNaN(best) ? zColTop : best;
        }

        /// <summary>
        /// Şekil 7.2 a: kanca kotu ile kiriş obası arası düşey. Kiriş yoksa 0 (o zaman b veya a+b+c tamamlar).
        /// </summary>
        private static double KolonBirlesimDuseyA(
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            double colLo, double colHi, double zColTop, double zHoriz)
        {
            double soffit = double.NaN;
            if (beamRuns != null)
            {
                foreach (var b in beamRuns)
                {
                    if (b.zt < zColTop - 30.0 || b.zb > zColTop + 15.0)
                        continue;
                    if (Math.Max(b.x0, b.x1) < colLo - 120.0 || Math.Min(b.x0, b.x1) > colHi + 120.0)
                        continue;
                    if (double.IsNaN(soffit) || b.zb < soffit)
                        soffit = b.zb;
                }
            }
            if (double.IsNaN(soffit))
                return 0.0;
            return Math.Max(0.0, zHoriz - soffit);
        }

        /// <summary>
        /// Plan kesit + etriye/çiroz açılım takımı.
        /// Kesit üst çizgisi, ait olduğu kat görünüşünün üst çizgisinin 120 cm altında.
        /// </summary>
        private void DrawKolonDuseyFloorPlanKesit(
            Transaction tr,
            BlockTableRecord btr,
            Geometry poly,
            double majorAngleDeg,
            double planRightX,
            double kesitTopY,
            int floorIndex,
            int colNo,
            Geometry overlayPoly = null,
            int overlayFloorIndex = -1,
            double h16Cm = 30.0,
            List<(double zLo, double zHi, int sCm, int diaMm)> etriyeBolgeler = null,
            double storyZBot = 0,
            double storyZTop = 0,
            List<double> etriyeZs = null,
            double etriyeAdetZBot = double.NaN,
            bool polygonArmKesit = false)
        {
            if (poly == null || poly.IsEmpty || tr == null || btr == null) return;
            var c = poly.Centroid;
            Geometry g;
            try
            {
                var rot = AffineTransformation.RotationInstance(-majorAngleDeg * Math.PI / 180.0, c.X, c.Y);
                g = rot.Transform(poly);
            }
            catch { g = poly; }
            if (g == null || g.IsEmpty) return;
            var e0 = g.EnvelopeInternal;
            double long0 = Math.Max(e0.Width, e0.Height);
            double short0 = Math.Min(e0.Width, e0.Height);
            bool isPerdeKesit0 = short0 > 1.0 && long0 >= KolonKesitPerdeMinBoyOrani * short0 - 0.01;
            bool poly0 = IsKolonKesitPoligonKesit(g, e0);
            double extraRight = poly0
                ? PoligonKesitTakimYanPayCm
                : EstimateKesitTakimExtraRightCm(e0, isPerdeKesit0);
            double sectionRight = planRightX - extraRight;
            double targetCx = sectionRight - e0.Width * 0.5;
            double targetCy = kesitTopY - e0.Height * 0.5;
            var cc = g.Centroid;
            AffineTransformation moveT = null;
            try
            {
                moveT = AffineTransformation.TranslationInstance(targetCx - cc.X, targetCy - cc.Y);
                g = moveT.Transform(g);
            }
            catch { return; }
            var e = g.EnvelopeInternal;
            if (e.Width < 2.0 && e.Height < 2.0) return;
            double longCm = Math.Max(e.Width, e.Height);
            double shortCm = Math.Min(e.Width, e.Height);
            bool isPerdeKesit = shortCm > 1.0 && longCm >= KolonKesitPerdeMinBoyOrani * shortCm - 0.01;
            bool isPerdeBasligi = !isPerdeKesit
                && shortCm > 1.0
                && (polygonArmKesit
                    || (shortCm < KolonKesitPerdeBasligiMaxKenarCm - 0.01
                        && longCm < KolonKesitPerdeMinBoyOrani * shortCm - 0.01));
            bool isPoligonKesit = IsKolonKesitPoligonKesit(g, e);
            // Kullanıcı kuralı: poligon kesitler (zarf oranından bağımsız) hep PERDE katmanında.
            DrawGeometryRingsAsPolylines(tr, btr, g, (isPerdeBasligi || isPerdeKesit || isPoligonKesit) ? LayerPerde : LayerKolon, addHatch: false, applySmallTriangleTrim: false);
            if (!isPoligonKesit)
                DrawKolonKesitKatBoyutEtiket(tr, btr, e, floorIndex, colNo, isPerdeKesit || isPerdeBasligi);
            var etriyeBoxes = new List<(double midX, double w, double h)>();
            var cirozStems = new List<(double stem, bool govde)>();
            List<(double x0, double y0, double x1, double y1)> parcaRects = null;
            List<(Envelope env, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> poligonKoller = null;
            List<(double x, double y)> poligonPts = null;
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> poligonEtBoxes = null;
            List<(double stem, bool govde)> poligonCirozStems = null;
            int poligonNUc = 0, poligonNGv = 0, poligonUcDia = 14, poligonGvDia = 12;
            double poligonGovdeSmax = 20.0;
            if (isPoligonKesit)
            {
                parcaRects = CollectKolonPoligonParcaDortgenleri(g);
                DrawPoligonKolonKesitEtriyeler(tr, btr, g, parcaRects, floorIndex, colNo,
                    out poligonKoller, out poligonPts, out poligonNUc, out poligonNGv, out poligonUcDia, out poligonGvDia,
                    out poligonEtBoxes, out poligonGovdeSmax, out poligonCirozStems);
            }
            else
            {
                if (isPerdeKesit)
                    DrawPerdeKesitUcBolgeleri(tr, btr, e, floorIndex, colNo, etriyeBoxes, cirozStems);
                else
                    DrawKolonKesitEtriye(tr, btr, g, e, floorIndex, colNo, isPerdeBasligi, etriyeBoxes, cirozStems);
                DrawKolonKesitDuseyDonatiYazisi(tr, btr, e, floorIndex, colNo, isPerdeBasligi, isPerdeKesit,
                    gprKaydet: !polygonArmKesit);
            }

            if (overlayPoly != null && !overlayPoly.IsEmpty && moveT != null)
            {
                int overlayColNo = colNo;
                if (overlayFloorIndex >= 0
                    && _kolonDuseyFloorColNo != null
                    && _kolonDuseyFloorColNo.TryGetValue(overlayFloorIndex, out int ocn)
                    && ocn > 0)
                    overlayColNo = ocn;
                DrawKolonKesitIzdusumOverlay(tr, btr, overlayPoly, c.X, c.Y, majorAngleDeg, moveT,
                    overlayFloorIndex, overlayColNo, e, floorIndex, h16Cm,
                    gLowerRename: isPoligonKesit ? g : null, lowerColNo: colNo);
            }

            if (isPoligonKesit)
            {
                DrawPoligonKolonKesitOlculeri(tr, btr, e, g, poligonKoller, parcaRects);
                DrawPoligonKolonKesitDuseyEtiketleri(tr, btr, e, poligonKoller, poligonPts, poligonUcDia, poligonGvDia, parcaRects,
                    PoligonDonatiMerkezMinCm(poligonUcDia), poligonGovdeSmax);
                int diaEtP = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
                int adetEtP = 1;
                int sEtP = 10;
                double zAdetBot = !double.IsNaN(etriyeAdetZBot) ? etriyeAdetZBot : storyZBot;
                SumKolonKesitEtriyeAdetAralik(etriyeBolgeler, etriyeZs, zAdetBot, storyZTop, floorIndex, colNo, e,
                    out adetEtP, out sEtP, out int diaEt2);
                if (diaEt2 >= 6) diaEtP = diaEt2;
                double takimMaxY = DrawPoligonKolonKesitParcaAcilimlari(
                    tr, btr, e, g, parcaRects, poligonEtBoxes, poligonKoller, adetEtP, diaEtP,
                    floorIndex, colNo, storyZBot, storyZTop);
                DrawPoligonKolonKesitIsimVeDonati(
                    tr, btr, e, floorIndex, colNo,
                    poligonNUc, poligonNGv, poligonUcDia, poligonGvDia, takimMaxY);
                DrawPoligonParcaNumaralari(tr, btr, parcaRects, g);
                if (poligonCirozStems != null && poligonCirozStems.Count > 0)
                {
                    int nGovdeC = CountPoligonGovdeCirozAdet(
                        poligonKoller, floorIndex, colNo, storyZBot, storyZTop, out double perM2C);
                    DrawKolonKesitCirozAcilim(
                        tr, btr, e, poligonCirozStems, diaEtP, adetEtP, true,
                        floorIndex, colNo, storyZBot, storyZTop,
                        e.MaxX + 40.0, e.MinY - 28.0,
                        nGovdeOverride: nGovdeC, govdePerM2Override: perM2C);
                }
                return;
            }

            ObjectId dimId = GetOrCreatePlanOlcuDimStyle(tr, btr.Database, 10.0, 1.0, PlanOlcuDonatiDimStyleName);
            double off = KolonDuseyOlcuCizimCm(20.0);
            double offBot = isPerdeKesit
                ? KolonDuseyOlcuCizimCm(PerdeKesitBaslikOlcuOfsetCm)
                    + KolonDuseyOlcuCizimCm(PerdeKesitUzunlukOlcuBaslikAltiCm)
                : off;
            void Dim(Point3d a, Point3d b, Point3d linePt, double fxlen)
            {
                var dim = new AlignedDimension(a, b, linePt, "", dimId)
                {
                    Layer = LayerOlcu,
                    LineWeight = LineWeight.LineWeight020
                };
                try { dim.DimfxlenOn = true; } catch { }
                try { dim.Dimfxlen = fxlen; } catch { }
                AppendEntity(tr, btr, dim);
            }
            Dim(new Point3d(e.MinX, e.MinY, 0), new Point3d(e.MaxX, e.MinY, 0),
                new Point3d((e.MinX + e.MaxX) * 0.5, e.MinY - offBot, 0), offBot);
            Dim(new Point3d(e.MinX, e.MinY, 0), new Point3d(e.MinX, e.MaxY, 0),
                new Point3d(e.MinX - off, (e.MinY + e.MaxY) * 0.5, 0), off);
            double acilimGap = isPerdeKesit
                ? KolonDuseyOlcuCizimCm(PerdeKesitEtriyeAcilimOlcuAltiCm)
                : KolonKesitEtriyeAcilimGapCm;
            double yEtTop = e.MinY - offBot - acilimGap;
            if (isPerdeKesit)
                yEtTop -= KolonDusey25DuzeltmeCm(10.0);
            double yAcilimBot = yEtTop;
            int diaEt = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            int adetEt = 1;
            int sEt = 10;
            if (etriyeBoxes.Count > 0 || cirozStems.Count > 0)
            {
                double zAdetBot = !double.IsNaN(etriyeAdetZBot) ? etriyeAdetZBot : storyZBot;
                SumKolonKesitEtriyeAdetAralik(etriyeBolgeler, etriyeZs, zAdetBot, storyZTop, floorIndex, colNo, e,
                    out adetEt, out sEt, out int diaEt2);
                if (diaEt2 >= 6) diaEt = diaEt2;
            }
            double yCirozTop = yEtTop;
            if (etriyeBoxes.Count > 0)
                yAcilimBot = DrawKolonKesitEtriyeAcilim(tr, btr, e, etriyeBoxes, diaEt, adetEt, sEt, isPerdeKesit, out _, out yCirozTop, yEtTop);
            if (isPerdeKesit)
            {
                double yYatay = DrawPerdeKesitGovdeYatayAcilim(
                    tr, btr, e, floorIndex, colNo, storyZBot, storyZTop,
                    yAcilimBot + KolonDusey25DuzeltmeCm(10.0));
                if (yYatay < yCirozTop)
                    yCirozTop = yYatay;
            }
            if (cirozStems.Count > 0)
            {
                double yCiroz = yCirozTop - KolonKesitEtriyeAcilimAltGapCm;
                if (isPerdeKesit)
                    yCiroz += KolonDusey25DuzeltmeCm(20.0);
                DrawKolonKesitCirozAcilim(tr, btr, e, cirozStems, diaEt, adetEt, isPerdeKesit, floorIndex, colNo, storyZBot, storyZTop,
                    e.MinX, yCiroz);
            }
        }

        /// <summary>Kesit değişiminde üst (küçülen) kolon kesiti + donatı, alt kesit üzerine IZDUSUM.</summary>
        private void DrawKolonKesitIzdusumOverlay(
            Transaction tr, BlockTableRecord btr,
            Geometry overlayPoly, double rotOx, double rotOy, double majorAngleDeg,
            AffineTransformation moveT, int overlayFloorIndex, int colNo,
            Envelope eLower, int lowerFloorIndex, double h16Cm,
            Geometry gLowerRename = null, int lowerColNo = 0)
        {
            Geometry gUp;
            try
            {
                var rot = AffineTransformation.RotationInstance(-majorAngleDeg * Math.PI / 180.0, rotOx, rotOy);
                gUp = rot.Transform(overlayPoly);
                gUp = moveT.Transform(gUp);
            }
            catch { return; }
            if (gUp == null || gUp.IsEmpty) return;
            var eUp = gUp.EnvelopeInternal;
            if (eUp.Width < 2.0 && eUp.Height < 2.0) return;
            double longCm = Math.Max(eUp.Width, eUp.Height);
            double shortCm = Math.Min(eUp.Width, eUp.Height);
            bool isPerdeKesit = shortCm > 1.0 && longCm >= KolonKesitPerdeMinBoyOrani * shortCm - 0.01;
            bool isPerdeBasligi = !isPerdeKesit
                && shortCm > 1.0
                && shortCm < KolonKesitPerdeBasligiMaxKenarCm - 0.01
                && longCm < KolonKesitPerdeMinBoyOrani * shortCm - 0.01;
            _kolonKesitLayerOverride = LayerIzdusum;
            try
            {
                DrawGeometryRingsAsPolylines(tr, btr, gUp, LayerIzdusum, addHatch: false, applySmallTriangleTrim: false);
                if (!isPerdeKesit && !IsKolonKesitPoligonKesit(gUp, eUp))
                    DrawKolonKesitEtriye(tr, btr, gUp, eUp, overlayFloorIndex, colNo, skipIkinciEtriye: isPerdeBasligi);
            }
            finally
            {
                _kolonKesitLayerOverride = null;
            }
            if (!isPerdeKesit && !IsKolonKesitPoligonKesit(gUp, eUp))
                DrawKolonKesitIzdusumEslesmeCemberleri(tr, btr, eLower, lowerFloorIndex, eUp, overlayFloorIndex, colNo, h16Cm,
                    gLowerRename, lowerColNo);
        }

        private void DrawKolonKesitIzdusumEslesmeCemberleri(
            Transaction tr, BlockTableRecord btr,
            Envelope eLower, int lowerFloorIndex,
            Envelope eUp, int overlayFloorIndex, int colNo, double h16Cm,
            Geometry gLowerRename = null, int lowerColNo = 0)
        {
            var upPts = CollectKolonKesitBarPointsWithDia(eUp, overlayFloorIndex, colNo);
            if (upPts.Count == 0) return;

            // Dar yol: alt poligon + üst farklı kolon no → plan 2B eşleşme daireleri.
            if (gLowerRename != null && eLower != null
                && IsKolonKesitPoligonKesit(gLowerRename, eLower)
                && lowerColNo > 0 && colNo > 0 && lowerColNo != colNo)
            {
                var loPts = CollectPoligonStoryAllBarPts(gLowerRename, null, lowerFloorIndex, lowerColNo);
                MatchPoligonIsimDegisimPlan2d(loPts, upPts, Math.Max(h16Cm, 30.0), eUp,
                    out _, out int[] matchUp2Lo);
                for (int u = 0; u < upPts.Count; u++)
                {
                    bool match = u < matchUp2Lo.Length && matchUp2Lo[u] >= 0;
                    DrawKolonKesitIzdusumMarkCircle(tr, btr, upPts[u].p.X, upPts[u].p.Y, match ? (short)5 : (short)1);
                }
                return;
            }

            bool loIsPerde = eLower != null && IsDepremPerdeBoyOrani(
                Math.Max(eLower.Width, eLower.Height), Math.Min(eLower.Width, eLower.Height));
            var loPts2 = loIsPerde
                ? CollectPerdeKesitBarPoints(eLower, lowerFloorIndex, colNo)
                : CollectKolonKesitBarPointsWithDia(eLower, lowerFloorIndex, colNo);
            var loXs = CollectKesitLongFaceBarsWithDia(loPts2, eLower);
            var upXs = CollectKesitLongFaceBarsWithDia(upPts, eUp);
            int[] match16 = MatchSameDiaBarsTbdY16(loXs, upXs, h16Cm);
            var matchedUpX = new List<double>();
            if (match16 != null && loXs != null && upXs != null)
            {
                for (int i = 0; i < match16.Length && i < loXs.Count; i++)
                {
                    int u = match16[i];
                    if (u >= 0 && u < upXs.Count)
                        matchedUpX.Add(upXs[u].x);
                }
            }
            const double tol = 2.5;
            double yTop = 0, yBot = 0;
            bool hasLongY = TryKolonKesitLongFaceY(eUp, out yTop, out yBot);
            foreach (var u in upPts)
            {
                int dU = u.dia >= 6 ? u.dia : 14;
                bool match = false;
                foreach (var lo in loPts2)
                {
                    int dL = lo.dia >= 6 ? lo.dia : 14;
                    if (dL != dU) continue;
                    double dx = lo.p.X - u.p.X;
                    double dy = lo.p.Y - u.p.Y;
                    if (dx * dx + dy * dy <= tol * tol)
                    {
                        match = true;
                        break;
                    }
                }
                if (!match && hasLongY && (Math.Abs(u.p.Y - yTop) < tol || Math.Abs(u.p.Y - yBot) < tol))
                {
                    foreach (double mx in matchedUpX)
                    {
                        if (Math.Abs(u.p.X - mx) < tol)
                        {
                            match = true;
                            break;
                        }
                    }
                }
                DrawKolonKesitIzdusumMarkCircle(tr, btr, u.p.X, u.p.Y, match ? (short)5 : (short)1);
            }
        }

        private void DrawKolonKesitIzdusumMarkCircle(Transaction tr, BlockTableRecord btr, double cx, double cy, short aci)
        {
            if (tr == null || btr == null) return;
            var circ = new Circle(new Point3d(cx, cy, 0), Vector3d.ZAxis, 2.0);
            circ.SetDatabaseDefaults();
            circ.Layer = LayerIzdusum;
            circ.Color = Color.FromColorIndex(ColorMethod.ByAci, aci);
            circ.LineWeight = LineWeight.LineWeight020;
            AppendEntity(tr, btr, circ);
        }

        private static List<(double x, int dia)> CollectKesitLongFaceBarsWithDia(
            List<(Point2d p, int dia)> pts, Envelope e)
        {
            var list = new List<(double x, int dia)>();
            if (pts == null || e == null) return list;
            if (!TryKolonKesitLongFaceY(e, out double yTop, out double yBot)) return list;
            const double tol = 2.5;
            foreach (var t in pts)
            {
                if (Math.Abs(t.p.Y - yTop) > tol && Math.Abs(t.p.Y - yBot) > tol) continue;
                bool have = false;
                for (int i = 0; i < list.Count; i++)
                {
                    if (Math.Abs(list[i].x - t.p.X) < 0.8) { have = true; break; }
                }
                if (!have) list.Add((t.p.X, t.dia >= 6 ? t.dia : 14));
            }
            list.Sort((a, b) => a.x.CompareTo(b.x));
            return list;
        }

        private int ResolveKolonKesitDonatiDiaMm(int floorIndex, int colNo)
        {
            int dia = 14;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donati, out _) &&
                !string.IsNullOrWhiteSpace(donati))
            {
                KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                if (d >= 6) dia = d;
            }
            return dia;
        }

        private List<(Point2d p, int dia)> CollectKolonKesitBarPointsWithDia(Envelope e, int floorIndex, int colNo)
        {
            var list = new List<(Point2d p, int dia)>();
            var raw = CollectKolonKesitBarPoints(e, floorIndex, colNo);
            int dia = ResolveKolonKesitDonatiDiaMm(floorIndex, colNo);
            for (int i = 0; i < raw.Count; i++)
                list.Add((raw[i], dia));
            return list;
        }

        /// <summary>Perde kesitte çizilen düşeyler: uç ve gövde çapı ayrı (kesit eşleşmesi görünüşle aynı).</summary>
        private List<(Point2d p, int dia)> CollectPerdeKesitBarPoints(Envelope e, int floorIndex, int colNo)
        {
            var pts = new List<(Point2d p, int dia)>();
            if (e == null) return pts;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0 || lw < 6.0 * bw - 0.01) return pts;
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            if (lu < 8.0) return pts;

            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            int ucPerLayer = 8, ucDia = 14, govdePerLayer = 0, govdeDia = 12;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donatiRaw, out _) &&
                KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(donatiRaw, out int pUc, out int dUc, out int pGv, out int dGv))
            {
                ucPerLayer = pUc;
                ucDia = BaslikMinCapMm(dUc); // TBDY: perde ucunda en az Ø14
                govdePerLayer = pGv;
                govdeDia = dGv;
            }
            TryInterpolatePerdeBaslikGecisUcDonati(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia);
            if (ucDia < 6) ucDia = 14;
            if (govdeDia < 6) govdeDia = 12;
            ApplyPerdeUstKatEnAz(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia, ref govdePerLayer, ref govdeDia);
            int nUcEnd = Math.Max(4, ucPerLayer);
            double govdeSpan = Math.Max(1.0, lw - 2.0 * lu - 2.0 * pas);
            int nGovdeFace = ResolvePerdeGovdeYuzAdet(govdePerLayer, govdeSpan);

            double minInner = 2.0 * rad + 2.0;
            double innerPas = pas;
            if (lu - 2.0 * pas < minInner)
                innerPas = Math.Max(0.0, (lu - minInner) * 0.5);
            double barLo = pas + rad;
            double sKenar = bw - 2.0 * barLo;
            double longSpan = lu - innerPas - pas - 2.0 * rad;
            if (sKenar < 1.0) sKenar = 1.0;
            if (longSpan < 1.0) longSpan = 1.0;
            ResolvePerdeUcBarDagilim(nUcEnd, longSpan, sKenar, ucDia / 10.0, PerdeAltKatAlinTek(lw, bw, floorIndex, colNo), out int nLongUse, out int nEndUse, out bool useInner);

            void Add(double x, double y, int dia)
            {
                pts.Add((new Point2d(x, y), dia));
            }
            void AddCiftX(double[] xs, double yBot, double yTop, int dia)
            {
                if (xs == null) return;
                for (int i = 0; i < xs.Length; i++)
                {
                    Add(xs[i], yBot, dia);
                    Add(xs[i], yTop, dia);
                }
            }
            void AddCiftY(double xL, double xR, double[] ys, int dia)
            {
                if (ys == null) return;
                for (int i = 0; i < ys.Length; i++)
                {
                    Add(xL, ys[i], dia);
                    Add(xR, ys[i], dia);
                }
            }
            void AddKenar(double fixedC, double a, double b, int nEnd, bool alongY, int dia)
            {
                if (nEnd < 3) return;
                var ps = PerdeKesitEsitKonumlar(a, b, nEnd);
                for (int i = 1; i < ps.Length - 1; i++)
                {
                    if (alongY) Add(fixedC, ps[i], dia);
                    else Add(ps[i], fixedC, dia);
                }
            }

            bool longIsX = e.Width >= e.Height;
            if (longIsX)
            {
                double yBot = e.MinY + barLo, yTop = e.MaxY - barLo;
                double xL0 = e.MinX + barLo, xL1 = e.MinX + lu - innerPas - rad;
                double xR0 = e.MaxX - lu + innerPas + rad, xR1 = e.MaxX - barLo;
                if (xL1 < xL0 + 1.0) xL1 = xL0;
                if (xR1 < xR0 + 1.0) xR0 = xR1;
                var xsL = PerdeKesitEsitKonumlar(xL0, xL1, nLongUse);
                var xsR = PerdeKesitEsitKonumlar(xR0, xR1, nLongUse);
                AddCiftX(xsL, yBot, yTop, ucDia);
                AddCiftX(xsR, yBot, yTop, ucDia);
                AddKenar(xL0, yBot, yTop, nEndUse, alongY: true, ucDia);
                AddKenar(xR1, yBot, yTop, nEndUse, alongY: true, ucDia);
                if (useInner)
                {
                    AddKenar(xL1, yBot, yTop, nEndUse, alongY: true, ucDia);
                    AddKenar(xR0, yBot, yTop, nEndUse, alongY: true, ucDia);
                }
                double innerL = xsL[xsL.Length - 1], innerR = xsR[0];
                // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerR - innerL);
                var xsG = PerdeKesitAraKonumlar(innerL, innerR, nGovdeFace);
                AddCiftX(xsG, yBot, yTop, govdeDia);
            }
            else
            {
                double xL = e.MinX + barLo, xR = e.MaxX - barLo;
                double yB0 = e.MinY + barLo, yB1 = e.MinY + lu - innerPas - rad;
                double yT0 = e.MaxY - lu + innerPas + rad, yT1 = e.MaxY - barLo;
                if (yB1 < yB0 + 1.0) yB1 = yB0;
                if (yT1 < yT0 + 1.0) yT0 = yT1;
                var ysB = PerdeKesitEsitKonumlar(yB0, yB1, nLongUse);
                var ysT = PerdeKesitEsitKonumlar(yT0, yT1, nLongUse);
                AddCiftY(xL, xR, ysB, ucDia);
                AddCiftY(xL, xR, ysT, ucDia);
                AddKenar(yB0, xL, xR, nEndUse, alongY: false, ucDia);
                AddKenar(yT1, xL, xR, nEndUse, alongY: false, ucDia);
                if (useInner)
                {
                    AddKenar(yB1, xL, xR, nEndUse, alongY: false, ucDia);
                    AddKenar(yT0, xL, xR, nEndUse, alongY: false, ucDia);
                }
                double innerB = ysB[ysB.Length - 1], innerT = ysT[0];
                // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerT - innerB);
                var ysG = PerdeKesitAraKonumlar(innerB, innerT, nGovdeFace);
                AddCiftY(xL, xR, ysG, govdeDia);
            }
            return pts;
        }

        private List<Point2d> CollectKolonKesitBarPoints(Envelope e, int floorIndex, int colNo)
        {
            var pts = new List<Point2d>();
            if (e == null) return pts;
            double rad = KolonKesitEtriyeRadiusCm;
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return pts;
            ResolveKolonKesitBarCounts(x0, y0, x1, y1, rad, floorIndex, colNo,
                out var cTl, out var cTr, out var cBr, out var cBl,
                out int top, out int bot, out int left, out int right);
            pts.Add(cTl);
            pts.Add(cTr);
            pts.Add(cBr);
            pts.Add(cBl);
            AddKolonKesitEdgeExtras(pts, cTl, cTr, top);
            AddKolonKesitEdgeExtras(pts, cBl, cBr, bot);
            AddKolonKesitEdgeExtras(pts, cBl, cTl, left);
            AddKolonKesitEdgeExtras(pts, cBr, cTr, right);
            return pts;
        }

        private List<double> CollectKolonKesitLongFaceXs(Envelope e, int floorIndex, int colNo)
        {
            var empty = new List<double>();
            if (e == null) return empty;
            double rad = KolonKesitEtriyeRadiusCm;
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return empty;
            ResolveKolonKesitBarCounts(x0, y0, x1, y1, rad, floorIndex, colNo,
                out var cTl, out var cTr, out _, out _,
                out int top, out int bot, out _, out _);
            return CollectEdgeCoords(cTl, cTr, Math.Max(top, bot), horizontal: true);
        }

        private static bool TryKolonKesitLongFaceY(Envelope e, out double yTop, out double yBot)
        {
            yTop = yBot = 0;
            if (e == null) return false;
            double rad = KolonKesitEtriyeRadiusCm;
            double inset = KolonKesitPaspayiCm;
            yBot = e.MinY + inset + rad;
            yTop = e.MaxY - inset - rad;
            return yTop - yBot > 1.0;
        }

        private static void AddKolonKesitEdgeExtras(List<Point2d> pts, Point2d a, Point2d b, int extras)
        {
            if (pts == null || extras <= 0) return;
            for (int i = 1; i <= extras; i++)
            {
                double t = i / (double)(extras + 1);
                pts.Add(new Point2d(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y)));
            }
        }

        private static bool KolonKesitPlanFarkli(Geometry a, Geometry b, double majorDeg)
        {
            if (a == null || b == null || a.IsEmpty || b.IsEmpty) return false;
            var c = a.Centroid;
            Geometry ga, gb;
            try
            {
                var rot = AffineTransformation.RotationInstance(-majorDeg * Math.PI / 180.0, c.X, c.Y);
                ga = rot.Transform(a);
                gb = rot.Transform(b);
            }
            catch { return true; }
            var ea = ga.EnvelopeInternal;
            var eb = gb.EnvelopeInternal;
            const double t = 2.0;
            return Math.Abs(ea.Width - eb.Width) > t
                || Math.Abs(ea.Height - eb.Height) > t
                || Math.Abs(ea.MinX - eb.MinX) > t
                || Math.Abs(ea.MinY - eb.MinY) > t;
        }

        private const double KolonKesitPerdeBasligiMaxKenarCm = 30.0;
        private const double KolonKesitPerdeMinBoyOrani = 6.0;

        private static bool IsDepremPerdeBoyOrani(double longCm, double shortCm)
        {
            return shortCm > 1.0 && longCm >= KolonKesitPerdeMinBoyOrani * shortCm - 0.01;
        }

        private bool StoryIsDepremPerde(Geometry poly, AffineTransformation rot)
        {
            if (poly == null || poly.IsEmpty) return false;
            Geometry g;
            try { g = rot != null ? rot.Transform(poly) : poly; }
            catch { g = poly; }
            if (g == null || g.IsEmpty) return false;
            var e = g.EnvelopeInternal;
            if (IsKolonKesitPoligonKesit(g, e)) return false;
            return IsDepremPerdeBoyOrani(Math.Max(e.Width, e.Height), Math.Min(e.Width, e.Height));
        }

        /// <summary>
        /// Görünüş kat tipi: 0 kolon, 1 deprem perdesi, 2 perde başlığı (poligon kolon kolu dahil).
        /// DrawKolonDuseyDonatiAcilim içindeki kinds[] ile birebir aynı sınıflama.
        /// </summary>
        private int KolonDuseyStoryKind(Geometry poly, AffineTransformation rot, bool polygonArmView)
        {
            if (poly == null || poly.IsEmpty) return 0;
            Geometry g;
            try { g = rot != null ? rot.Transform(poly) : poly; }
            catch { g = poly; }
            if (g == null || g.IsEmpty) return 0;
            var e = g.EnvelopeInternal;
            if (IsKolonKesitPoligonKesit(g, e)) return 2;
            double longCm = Math.Max(e.Width, e.Height);
            double shortCm = Math.Min(e.Width, e.Height);
            if (IsDepremPerdeBoyOrani(longCm, shortCm)) return 1;
            if (polygonArmView
                || (shortCm > 1.0 && shortCm < KolonKesitPerdeBasligiMaxKenarCm - 0.01
                    && longCm < KolonKesitPerdeMinBoyOrani * shortCm - 0.01))
                return 2;
            return 0;
        }
        private const double KolonKesitPaspayiCm = 4.0;
        /// <summary>Poligon kolon düşey: net aralık ≥ 5 cm (beton girsin). Merkez = net + φ.</summary>
        private const double PoligonDonatiNetAralikMinCm = 5.0;
        private const double PerdeKesitYatayKenarCm = 7.0;
        private const double KolonKesitEtriyeRadiusCm = 1.5;
        private const double KolonKesitDuseyDonatiRadiusCm = 0.75;
        private const double KolonKesitDuseyDonatiCemberWidthCm = 1.5;
        private const double KolonKesitIkinciEtriyeMinUzunCm = 60.0;
        private const double KolonKesitKareIcEtriyeMinCm = 50.0;

        /// <summary>
        /// Kenar boyunca iç etriye: kenar ≥ 60 cm; form «50 cm ve üstü kare kolonlarda iç etriye» açıksa
        /// kare kesitte kenar ≥ 50 cm de yeter.
        /// </summary>
        private static bool KolonKesitIkinciEtriyeKenarYeter(double kenarCm, double digerKenarCm)
        {
            if (kenarCm >= KolonKesitIkinciEtriyeMinUzunCm - 0.01) return true;
            return KolonDuseySettings.EtkinKareIcEtriye && Math.Abs(kenarCm - digerKenarCm) < 3.0
                && kenarCm >= KolonKesitKareIcEtriyeMinCm - 0.01;
        }
        private const double KolonKesitIkinciEtriyeBirUcCm = 120.0;
        private const double KolonKesitEtriyeAcilimGapCm = 30.0;
        /// <summary>Perde kesit başlık/etriye ölçüsü, perde yüzünden (cm).</summary>
        private const double PerdeKesitBaslikOlcuOfsetCm = 20.0;
        /// <summary>Perde uzunluk (toplam) ölçüsü, başlık ölçüsünün altından (cm). Kesitten 40 cm.</summary>
        private const double PerdeKesitUzunlukOlcuBaslikAltiCm = 20.0;
        /// <summary>Perde etriye/açılım, uzunluk ölçüsünün altından (cm).</summary>
        private const double PerdeKesitEtriyeAcilimOlcuAltiCm = 25.0;
        /// <summary>Perde kesit düşey donatı etiketi yukarı (cm).</summary>
        private const double PerdeKesitDuseyEtiketYukariCm = 2.0;
        /// <summary>Poligon kolon dış kontur 1. detay ölçü ofseti (cm).</summary>
        private const double PoligonKolonDisOlcuDetayCm = 40.0;
        /// <summary>Poligon kolon dış kontur toplam ölçü ofseti (cm). Detaydan 20 cm dışarı.</summary>
        private const double PoligonKolonDisOlcuToplamCm = 60.0;
        /// <summary>Poligon iç etriye ölçüsü, iç poligon çizgisinden (cm).</summary>
        private const double PoligonKolonIcEtriyeOlcuCm = 15.0;
        /// <summary>Etiket çizgisi, poligon dış çizgisinden dışarı (cm).</summary>
        private const double PoligonKolonEtiketDisCm = 6.5;
        /// <summary>Etiket yazısı, etiket çizgisinden (cm).</summary>
        private const double PoligonKolonEtiketYaziAraCm = 1.0;
        /// <summary>İsim + toplam donatı, kesit takımının üstünden (cm).</summary>
        private const double PoligonKesitTakimUstEtiketBoslukCm = 20.0;
        /// <summary>Poligon kesit takımı sol/sağ: dış ölçü + açılım + yazı payı.</summary>
        private const double PoligonKesitTakimYanPayCm = 155.0;
        /// <summary>Poligon kesit takımı üst: açılım + isim/donatı etiketleri.</summary>
        private const double PoligonKesitTakimUstPayCm = 195.0;
        /// <summary>Poligon kesit takımı alt: çiroz açılımı + notlar.</summary>
        private const double PoligonKesitTakimAltPayCm = 75.0;
        /// <summary>Kesit takımları (yazılar dahil) arası en az boşluk (cm).</summary>
        private const double PoligonKesitTakimAraCm = 100.0;
        /// <summary>Kompakt kesit ızgarası: görünüşten bağımsız kullanılabilecek en fazla yükseklik (cm).</summary>
        private const double PoligonKesitKompaktMaxYukseklikCm = 4000.0;
        /// <summary>Kesit takımlarının sağından en sol görünüşe (cm).</summary>
        private const double PoligonKesitTakimGorunusSolBoslukCm = 25.0;
        /// <summary>Poligon kesit ızgarasını görünüşe göre sola kaydır (cm).</summary>
        private const double PoligonKesitTakimSolaKaydirCm = 50.0;
        /// <summary>Poligon kolon görünüşleri arası (cm).</summary>
        private const double PoligonKesitTakimGorunusAraCm = 50.0;
        /// <summary>KOLONDUSEY2 poligon kol görünüşleri: komşu temel kesim çizgileri arası.</summary>
        private const double PoligonKolGorunusKesimAraCm = 220.0;
        private const double KolonKesitEtriyeAcilimYanGapCm = 40.0;
        private const double KolonKesitEtriyeAcilimAltGapCm = 20.0;
        private const double KolonKesitCirozAcilimSagGapCm = 22.0;
        /// <summary>Kolon sağı 2. çiroz açılımını yukarı.</summary>
        private const double KolonKesitCirozAcilimIkinciYukariCm = 17.0;
        /// <summary>Perde çiroz adet notunu açılımın altına kaydır.</summary>
        private const double KolonKesitCirozAdetNotuAsagiCm = 12.0;
        /// <summary>Çiroz açılım gövdesi: kesit kenarından 3 cm pas (40 cm → 34 cm).</summary>
        private const double CirozAcilimPaspayiCm = 3.0;
        private const double PerdeGovdeCirozHcrPerM2 = 10.0;
        private const double PerdeGovdeCirozNormalPerM2 = 4.0;
        private const double PerdeKesitGovdeYatayAcilimAraCm = 18.0;
        private const double PerdeKesitGovdeYatayCiftAralikCm = 20.0;
        private const double PerdeKesitGovdeYataySasirtmaCm = 5.0;
        private const double KolonKesitEtriyeAcikAgizKancaMerkezAraCm = 12.0;
        private const double KolonKesitCirozOfsetCm = 0.5;
        private const double KolonKesitCirozRadiusCm = KolonKesitEtriyeRadiusCm + KolonKesitCirozOfsetCm;
        private const double KolonKesitCirozHook90CizimCm = 5.0;
        private const double KolonKesitCirozAMaxFi = 25.0;
        private const double KolonKesitCirozAMaxFiKare = 23.0;

        /// <summary>L / T / çokgen kolon: kesit donatısı sonra tariflenecek.</summary>
        private static bool IsKolonKesitPoligonKesit(Geometry g, Envelope e)
        {
            Polygon p = null;
            if (g is Polygon gp)
                p = gp;
            else if (g is GeometryCollection gc)
            {
                double best = 0;
                for (int i = 0; i < gc.NumGeometries; i++)
                {
                    if (gc.GetGeometryN(i) is Polygon pi && !pi.IsEmpty && pi.Area > best)
                    {
                        p = pi;
                        best = pi.Area;
                    }
                }
            }
            if (p == null || p.IsEmpty) return false;
            if (Deneme1ExteriorVertexCountExcludingClosure(p) > 4)
                return true;
            if (e == null) return false;
            double envA = e.Width * e.Height;
            if (envA < 1.0) return false;
            // Plandaki açısı 90°'nin katı olmayan kolonda eksen paralel zarf kesitten çok
            // büyüktür (25/60 kesit, 25,77° → zarf 49/65). Dikdörtgen kesit poligon sanılmasın
            // diye karşılaştırma en küçük dönük dikdörtgen ile yapılır.
            double rectA = KolonKesitMinDonukDikdortgenAlani(p);
            if (rectA > 1.0 && rectA < envA) envA = rectA;
            double r = 0.5 * Math.Min(e.Width, e.Height);
            double circA = Math.PI * r * r;
            if (circA > 1.0 && Math.Abs(p.Area - circA) < 0.15 * circA)
                return false;
            return p.Area < 0.88 * envA;
        }

        /// <summary>Kesiti saran en küçük dönük dikdörtgenin alanı (kenar yönleri üzerinden).</summary>
        private static double KolonKesitMinDonukDikdortgenAlani(Polygon p)
        {
            Coordinate[] c = p?.ExteriorRing?.Coordinates;
            if (c == null || c.Length < 4) return 0.0;
            int n = c.Length;
            if (c[0].Equals2D(c[n - 1])) n--;
            if (n < 3) return 0.0;
            double best = double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                double dx = c[(i + 1) % n].X - c[i].X;
                double dy = c[(i + 1) % n].Y - c[i].Y;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-6) continue;
                dx /= len;
                dy /= len;
                double uMin = double.MaxValue, uMax = double.MinValue;
                double vMin = double.MaxValue, vMax = double.MinValue;
                for (int k = 0; k < n; k++)
                {
                    double u = c[k].X * dx + c[k].Y * dy;
                    double v = -c[k].X * dy + c[k].Y * dx;
                    if (u < uMin) uMin = u;
                    if (u > uMax) uMax = u;
                    if (v < vMin) vMin = v;
                    if (v > vMax) vMax = v;
                }
                double a = (uMax - uMin) * (vMax - vMin);
                if (a < best) best = a;
            }
            return best == double.MaxValue ? 0.0 : best;
        }

        private static Polygon TryKolonKesitAsPolygon(Geometry g)
        {
            if (g == null || g.IsEmpty) return null;
            if (g is Polygon gp && !gp.IsEmpty) return gp;
            Polygon best = null;
            double bestA = 0;
            if (g is GeometryCollection gc)
            {
                for (int i = 0; i < gc.NumGeometries; i++)
                {
                    if (gc.GetGeometryN(i) is Polygon pi && !pi.IsEmpty && pi.Area > bestA)
                    {
                        best = pi;
                        bestA = pi.Area;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// Poligon kolon kolları (L/T/U/C). Çizilmez; etriye/başlık için bellekte tutulur.
        /// </summary>
        private static List<(double x0, double y0, double x1, double y1)> CollectKolonPoligonParcaDortgenleri(Geometry g)
        {
            var p = TryKolonKesitAsPolygon(g);
            if (p == null) return new List<(double x0, double y0, double x1, double y1)>();
            return DecomposeOrthogonalPolygonToRects(p);
        }

        private Geometry TryGetKolonFloorPolygon(int floorIndex, ColumnAxisInfo col)
        {
            if (col == null || _model?.Floors == null) return null;
            if (floorIndex < 0 || floorIndex >= _model.Floors.Count) return null;
            var gf = _ntsDrawFactory;
            if (gf == null) return null;
            return GetColumnPolygonForTable(_model.Floors[floorIndex], col, 0, 0, gf);
        }

        /// <summary>
        /// Poligon kol görünüşünde bu katın kolonu da poligon mu? Üstte kesit değişerek binen
        /// dikdörtgen kolon/perde (S1-40 → SC-39) normal kolon/perde düzeninde işlenir.
        /// </summary>
        private bool KolonDuseyArmStory(ColumnAxisInfo col, int floorIndex, bool polygonArmView)
        {
            if (!polygonArmView) return false;
            var full = TryGetKolonFloorPolygon(floorIndex, KdCol(col, floorIndex));
            return full == null || full.IsEmpty || IsKolonKesitPoligonKesit(full, full.EnvelopeInternal);
        }

        /// <summary>
        /// Poligon kol görünüşü: katın kolon kesitinin kol dikdörtgenine düşen parçası.
        /// Kesit aynıysa kol dikdörtgeni; kolun üstünde kesit yoksa null (kol bu katta biter).
        /// </summary>
        private static Geometry KolonDuseyKolGorunusKatParcasi(Geometry kol, Geometry katPoly)
        {
            if (kol == null || kol.IsEmpty || katPoly == null || katPoly.IsEmpty) return kol;
            try
            {
                double ka = kol.Area;
                if (ka < 1.0) return kol;
                var inter = katPoly.Intersection(kol);
                double ia = inter == null || inter.IsEmpty ? 0.0 : inter.Area;
                if (ia >= ka - Math.Max(2.0, 0.01 * ka)) return kol;
                if (ia < 25.0) return null;
                if (inter is MultiPolygon mp)
                {
                    Geometry best = null;
                    for (int i = 0; i < mp.NumGeometries; i++)
                    {
                        var g = mp.GetGeometryN(i);
                        if (best == null || g.Area > best.Area) best = g;
                    }
                    return best;
                }
                return inter is Polygon ? inter : kol;
            }
            catch { return kol; }
        }

        /// <summary>Kirişe oturan kolonun görünüşünde temel yerine yazılan kat etiketi.</summary>
        private const string KolonDuseyOturduguKirisEtiket = "KİRİŞ";
        /// <summary>Kirişe oturan kolon: kiriş kotu kolon alt kotuna bu kadar yakın olmalı (cm).</summary>
        private const double KolonKirisUstuKotTolCm = 5.0;
        /// <summary>Altında bu kadar yakın temel varsa kolon temele oturur, kirişe değil (cm).</summary>
        private const double KolonKirisUstuTemelTolCm = 50.0;

        private readonly Dictionary<int, (double zb, double zt)?> _kolonDuseyOturduguKiris =
            new Dictionary<int, (double zb, double zt)?>();

        /// <summary>
        /// Kolon temele inmeyip alt katın kirişine oturuyorsa (CK S1-53/S1-54) o kirişin kotları.
        /// Görünüşte bu kiriş temel gibi alınır: filiz kancası kirişe, etriye kiriş içinde.
        /// </summary>
        private bool TryKolonDuseyOturduguKiris(ColumnAxisInfo root, out double zb, out double zt)
        {
            zb = 0;
            zt = 0;
            if (root == null || _model?.Floors == null || _ntsDrawFactory == null) return false;
            if (!_kolonDuseyOturduguKiris.TryGetValue(root.ColumnNo, out var found))
            {
                found = null;
                try { found = FindKolonDuseyOturduguKiris(root); }
                catch { found = null; }
                _kolonDuseyOturduguKiris[root.ColumnNo] = found;
            }
            if (!found.HasValue) return false;
            zb = found.Value.zb;
            zt = found.Value.zt;
            return true;
        }

        private (double zb, double zt)? FindKolonDuseyOturduguKiris(ColumnAxisInfo root)
        {
            var chain = BuildKolonDuseyFloorChain(root);
            if (chain.Count == 0 || chain[0].fi <= 0) return null;
            int fi0 = chain[0].fi;
            var floor0 = _model.Floors[fi0];
            var col0 = FindKolonByNo(chain[0].colNo) ?? root;
            var extra = GetColumnTableExtraData(floor0);
            if (extra == null || !extra.TryGetValue(col0.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                return null;
            double zBot = ex.altKotCm;
            var poly = GetColumnPolygonForTable(floor0, col0, 0, 0, _ntsDrawFactory);
            if (poly == null || poly.IsEmpty) return null;
            var temel = new List<(double x0, double x1, double z0, double z1)>();
            var ident = new AffineTransformation();
            try { CollectTemelSpansAlongWall(poly, ident, ident, 0, 0, floor0, temel); }
            catch { temel.Clear(); }
            if (temel.Any(t => t.z1 >= zBot - KolonKirisUstuTemelTolCm)) return null;
            (double zb, double zt)? best = null;
            double bestA = 0.0;
            for (int fj = fi0 - 1; fj >= 0 && !best.HasValue; fj--)
            {
                ForEachKolonBagliKiris(_model.Floors[fj], poly, includeWalls: false, (beam, bp, b0, b1) =>
                {
                    if (Math.Abs(b1 - zBot) > KolonKirisUstuKotTolCm) return;
                    double a;
                    try { a = bp.Intersection(poly).Area; }
                    catch { a = 0.0; }
                    if (a < 1.0) return;
                    // En çok örtüşen kiriş; eşitse daha derin olan.
                    if (!best.HasValue || a > bestA + 1.0 || (a > bestA - 1.0 && b0 < best.Value.zb))
                    {
                        bestA = Math.Max(bestA, a);
                        best = (b0, b1);
                    }
                });
            }
            return best;
        }

        /// <summary>
        /// Kesitteki renkli dörtgen içindeki tüm düşey donatılar (eşsiz X yok).
        /// </summary>
        private List<(double x, double y, int dia)> CollectPoligonArmKesitPts(
            Geometry fullPoly, Geometry viewPoly, AffineTransformation rot, int floorIndex, int colNo)
        {
            return CollectPoligonArmKesitPts(fullPoly, viewPoly, rot, floorIndex, colNo,
                out _, out _, out _);
        }

        /// <summary>
        /// Görünüş X'te kesitteki başlık izi (ℓuLo / ℓuHi, birleşim genişletmesi dahil).
        /// longIsX kol: iz MinX+ℓuLo ve MaxX−ℓuHi.
        /// </summary>
        private static bool TryPickPoligonArmBaslikSplitX(
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            Envelope viewEnv,
            out double splitL, out double splitR)
        {
            splitL = 0;
            splitR = 0;
            if (koller == null || koller.Count == 0 || viewEnv == null) return false;
            int best = -1;
            double bestOv = 0;
            for (int i = 0; i < koller.Count; i++)
            {
                if (!koller[i].longIsX || koller[i].luLo < 8.0 || koller[i].luHi < 8.0) continue;
                var e = koller[i].e;
                if (e == null) continue;
                double ox0 = Math.Max(viewEnv.MinX, e.MinX), ox1 = Math.Min(viewEnv.MaxX, e.MaxX);
                double oy0 = Math.Max(viewEnv.MinY, e.MinY), oy1 = Math.Min(viewEnv.MaxY, e.MaxY);
                double ov = Math.Max(0.0, ox1 - ox0) * Math.Max(0.0, oy1 - oy0);
                if (ov > bestOv)
                {
                    bestOv = ov;
                    best = i;
                }
            }
            if (best < 0 || bestOv < 20.0) return false;
            var k = koller[best];
            splitL = k.e.MinX + k.luLo;
            splitR = k.e.MaxX - k.luHi;
            return splitR > splitL + 4.0;
        }

        private List<(double x, double y, int dia)> CollectPoligonArmKesitPts(
            Geometry fullPoly, Geometry viewPoly, AffineTransformation rot, int floorIndex, int colNo,
            out double splitL, out double splitR, out bool haveBaslikLu)
        {
            splitL = 0;
            splitR = 0;
            haveBaslikLu = false;
            var all = new List<(double x, double y, int dia)>();
            if (viewPoly == null || viewPoly.IsEmpty) return all;
            Geometry gFull = fullPoly;
            if (gFull == null || gFull.IsEmpty) gFull = viewPoly;
            Geometry gView = viewPoly;
            if (rot != null)
            {
                try { gFull = rot.Transform(gFull); } catch { }
                try { gView = rot.Transform(gView); } catch { }
            }
            if (gFull == null || gFull.IsEmpty || gView == null || gView.IsEmpty) return all;
            var rects = CollectKolonPoligonParcaDortgenleri(gFull);
            DrawPoligonKolonKesitEtriyeler(null, null, gFull, rects, floorIndex, colNo,
                out var koller, out var pts, out _, out _, out int ucDia, out int gvDia,
                out _, out double govdeSmax, out _);
            if (ucDia < 6) ucDia = 14;
            if (gvDia < 6) gvDia = 12;
            if (pts != null)
            {
                for (int i = 0; i < pts.Count; i++)
                    all.Add((pts[i].x, pts[i].y, ucDia));
            }
            if (koller != null)
            {
                double sMin = PoligonDonatiMerkezMinCm(ucDia);
                double sMax = govdeSmax > 2.0 ? govdeSmax : 20.0;
                for (int i = 0; i < koller.Count; i++)
                {
                    ForEachPoligonGovdeDuseyKonumOnKol(koller[i], pts, sMin, (x, y) =>
                    {
                        all.Add((x, y, gvDia));
                    }, sMax);
                }
            }
            var ve = gView.EnvelopeInternal;
            haveBaslikLu = TryPickPoligonArmBaslikSplitX(koller, ve, out splitL, out splitR);
            const double pad = 1.5;
            var inside = new List<(double x, double y, int dia)>();
            for (int i = 0; i < all.Count; i++)
            {
                double x = all[i].x, y = all[i].y;
                if (x < ve.MinX - pad || x > ve.MaxX + pad || y < ve.MinY - pad || y > ve.MaxY + pad)
                    continue;
                int d = all[i].dia >= 6 ? all[i].dia : ucDia;
                inside.Add((x, y, d));
            }
            return inside;
        }

        private SortedDictionary<int, int> CollectPoligonArmKesitAdetByDia(
            Geometry fullPoly, Geometry viewPoly, AffineTransformation rot, int floorIndex, int colNo)
        {
            var byDia = new SortedDictionary<int, int>();
            var pts = CollectPoligonArmKesitPts(fullPoly, viewPoly, rot, floorIndex, colNo);
            if (pts == null) return byDia;
            for (int i = 0; i < pts.Count; i++)
            {
                int d = pts[i].dia >= 6 ? pts[i].dia : 14;
                if (!byDia.ContainsKey(d)) byDia[d] = 0;
                byDia[d]++;
            }
            return byDia;
        }

        private bool PoligonArmGorunusBos(ColumnAxisInfo col, Geometry viewPoly, double viewAngDeg, double cx, double cy)
        {
            if (col == null || viewPoly == null || viewPoly.IsEmpty || _model?.Floors == null)
                return true;
            var rot = AffineTransformation.RotationInstance(-viewAngDeg * Math.PI / 180.0, cx, cy);
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                if (!IsKolonDuseyFloorAllowed(fi)) continue;
                if (!HasColumnOnFloor(_model.Floors[fi], col)) continue;
                Geometry fullF = TryGetKolonFloorPolygon(fi, col) ?? viewPoly;
                var adet = CollectPoligonArmKesitAdetByDia(fullF, viewPoly, rot, fi, col.ColumnNo);
                if (adet == null) continue;
                foreach (var kv in adet)
                    if (kv.Value > 0) return false;
            }
            return true;
        }

        /// <summary>
        /// Kesitteki renkli dörtgen içindeki düşey donatıların görünüş X konumları (uzun yüz, eşsiz).
        /// </summary>
        private List<(double x, int dia)> CollectPoligonArmGorunusBars(
            Geometry fullPoly, Geometry viewPoly, AffineTransformation rot, int floorIndex, int colNo)
        {
            return CollectPoligonArmGorunusBars(fullPoly, viewPoly, rot, floorIndex, colNo,
                out _, out _, out _);
        }

        private List<(double x, int dia)> CollectPoligonArmGorunusBars(
            Geometry fullPoly, Geometry viewPoly, AffineTransformation rot, int floorIndex, int colNo,
            out double splitL, out double splitR, out bool haveBaslikLu)
        {
            var bars = new List<(double x, int dia)>();
            var pts = CollectPoligonArmKesitPts(fullPoly, viewPoly, rot, floorIndex, colNo,
                out splitL, out splitR, out haveBaslikLu);
            if (pts == null) return bars;
            for (int i = 0; i < pts.Count; i++)
            {
                double x = pts[i].x;
                int d = pts[i].dia >= 6 ? pts[i].dia : 14;
                bool have = false;
                for (int j = 0; j < bars.Count; j++)
                {
                    if (Math.Abs(bars[j].x - x) < 0.8)
                    {
                        if (d > bars[j].dia)
                            bars[j] = (bars[j].x, d);
                        have = true;
                        break;
                    }
                }
                if (!have) bars.Add((x, d));
            }
            bars.Sort((a, b) => a.x.CompareTo(b.x));
            return bars;
        }

        /// <summary>
        /// Parça ebatına göre yalnız perde uç etriyesi / kolon 1. etriye.
        /// </summary>
        /// <summary>-1 = formdaki «dengele» ayarı; 0 = kapalı; 1 = açık (As denetimi için).</summary>
        private int _poligonDengeMod = -1;
        /// <summary>Kolon formu segmentinde eski yerleşim (segment başına %1, perde aralığı): yeni yerleşim GPR'yi karşılamazsa.</summary>
        private bool _poligonKolonFormRho;
        private bool _poligonKolonFormDeneme;
        private int _poligonDengeEkRest;
        private bool _poligonDengeDenetimde;
        /// <summary>0 = As korumalı; 1 = ham seçenekli yerleşim (denetimsiz); 2 = seçenekler kapalı yerleşim.</summary>
        private int _poligonAsKoruMod;
        /// <summary>Poligon kesitte dengele / alın / gövde en büyük aralık seçenekleri devre dışı (As koruması).</summary>
        private static bool _poligonDigerSecenekKapali;
        /// <summary>Poligon kesitte net aralık seçeneği devre dışı (As koruması).</summary>
        private static bool _poligonNetSecenekKapali;
        /// <summary>Net aralıkla As karşılanamayan (çap büyütme de yetmeyen) poligon kolonlar: (kat, kolon no).</summary>
        private readonly HashSet<(int fi, int colNo)> _poligonNetKapaliKolonlar = new HashSet<(int fi, int colNo)>();

        /// <summary>Poligon kesitte yerleşen düşey donatı: uç (başlık + kolon formu) ve toplam, adet x çap².</summary>
        private (double uc, double top) PoligonYerlesenAsOlc(
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x, double y)> pts, int ucDia, int gvDia, double govdeSmax)
        {
            if (ucDia < 6) ucDia = 14;
            if (gvDia < 6) gvDia = 12;
            double uc = (pts?.Count ?? 0) * (double)ucDia * ucDia;
            int nGv = 0;
            if (koller != null && pts != null)
            {
                double sMin = PoligonDonatiMerkezMinCm(ucDia);
                double sMax = govdeSmax > 2.0 ? govdeSmax : 20.0;
                for (int i = 0; i < koller.Count; i++)
                    ForEachPoligonGovdeDuseyKonumOnKol(koller[i], pts, sMin, (x, y) => nGv++, sMax);
            }
            return (uc, uc + nGv * (double)gvDia * gvDia);
        }

        /// <summary>
        /// Poligon kesit: formdaki seçenekler (dengele, alın, gövde en büyük aralık, net aralık) açıkken
        /// çizilen As, seçenekler kapalıyken yerleşen As'tan az olamaz (uç ve toplam ayrı ayrı).
        /// Az kalırsa dengele ek çubukla yeniden denenir; yine az kalırsa o kesitte seçenekler uygulanmaz.
        /// Net aralığın As kaybı önce çap büyütmeyle karşılanır (<see cref="ApplyPoligonKolonNetAralikCapBuyutme"/>).
        /// </summary>
        private void DrawPoligonKolonKesitEtriyeler(
            Transaction tr,
            BlockTableRecord btr,
            Geometry g,
            List<(double x0, double y0, double x1, double y1)> rects,
            int floorIndex,
            int colNo,
            out List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            out List<(double x, double y)> pts,
            out int nUc,
            out int nGovde,
            out int ucDia,
            out int gvDia,
            out List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            out double govdeSmax,
            out List<(double stem, bool govde)> cirozStems)
        {
            if (_poligonDengeDenetimde)
            {
                DrawPoligonKolonKesitEtriyelerCore(tr, btr, g, rects, floorIndex, colNo, out koller, out pts, out nUc, out nGovde,
                    out ucDia, out gvDia, out etBoxes, out govdeSmax, out cirozStems);
                return;
            }
            bool netKolonKapali = _poligonNetKapaliKolonlar.Contains((floorIndex, colNo));
            bool netAcik = KolonDuseySettings.NetAralikAktif && !netKolonKapali;
            bool digerAcik = KolonDuseySettings.EtkinAralikDengele || KolonDuseySettings.EtkinPerdeAlinDonati
                || KolonDuseySettings.GovdeMaxAralikAktif;
            _poligonNetSecenekKapali = netKolonKapali || _poligonAsKoruMod == 2;
            _poligonDigerSecenekKapali = _poligonAsKoruMod == 2;
            if (_poligonAsKoruMod != 0 || (!netAcik && !digerAcik))
            {
                DrawPoligonKolonKesitEtriyelerCore(tr, btr, g, rects, floorIndex, colNo, out koller, out pts, out nUc, out nGovde,
                    out ucDia, out gvDia, out etBoxes, out govdeSmax, out cirozStems);
                return;
            }
            int mod = KolonDuseySettings.EtkinAralikDengele ? 1 : 0, ek = 0;
            bool digerKapat = false;
            _poligonDengeDenetimde = true;
            try
            {
                // Taban: dengele / alın / gövde seçenekleri kapalı (net aralık açık kalır; onun kaybını çap büyütme karşılar).
                _poligonDigerSecenekKapali = true;
                _poligonDengeMod = 0;
                _poligonDengeEkRest = 0;
                DrawPoligonKolonKesitEtriyelerCore(null, null, g, rects, floorIndex, colNo, out var k0, out var p0, out _, out _,
                    out int u0, out int gv0, out _, out double sm0, out _);
                var a0 = PoligonYerlesenAsOlc(k0, p0, u0, gv0, sm0);
                // Seçenek denemelerinde As tamamlama hedefi en az seçenekler kapalı yerleşim (GPR'ye
                // tamamlama çubuk takımı yüzünden seçenekli yerleşim 1 çubuk eksik kalabiliyordu; ör. alın).
                // Bu hedef yerleşimin ortasında (köşe/kesişim çubukları eklenmeden) gövdeyi sıkıştırır; son yerleşim
                // gereğinden çok çubuk alabiliyor (MD_C_02 S24: 54 → 64 uç). Önce hedefsiz denenir, As yetmezse hedefli.
                double asHedefTaban = a0.top * Math.PI / 400.0;
                double asHedefSecilen = asHedefTaban;
                _poligonDigerSecenekKapali = false;
                bool bulundu = false;
                int kMax = mod == 1 ? 6 : 0;
                for (int k = 0; k <= kMax && !bulundu; k++)
                {
                    foreach (double asHedef in new[] { 0.0, asHedefTaban })
                    {
                        _poligonAsEnAzCm2 = asHedef;
                        _poligonDengeMod = mod;
                        _poligonDengeEkRest = k;
                        DrawPoligonKolonKesitEtriyelerCore(null, null, g, rects, floorIndex, colNo, out var k1, out var p1, out _, out _,
                            out int u1, out int gv1, out _, out double sm1, out _);
                        var a1 = PoligonYerlesenAsOlc(k1, p1, u1, gv1, sm1);
                        if (a1.uc >= a0.uc - 1e-6 && a1.top >= a0.top - 1e-6) { bulundu = true; ek = k; asHedefSecilen = asHedef; break; }
                    }
                }
                _poligonAsEnAzCm2 = asHedefSecilen;
                if (!bulundu && mod == 1)
                {
                    // Dengelenmiş yerleşim As tutturamadı: dengele olmadan diğer seçenekler.
                    _poligonDengeMod = 0;
                    _poligonDengeEkRest = 0;
                    DrawPoligonKolonKesitEtriyelerCore(null, null, g, rects, floorIndex, colNo, out var k2, out var p2, out _, out _,
                        out int u2, out int gv2, out _, out double sm2, out _);
                    var a2 = PoligonYerlesenAsOlc(k2, p2, u2, gv2, sm2);
                    if (a2.uc >= a0.uc - 1e-6 && a2.top >= a0.top - 1e-6) { bulundu = true; mod = 0; ek = 0; }
                }
                if (!bulundu) { digerKapat = true; mod = 0; ek = 0; }
                if (digerKapat) _poligonAsEnAzCm2 = 0.0;
                _poligonDigerSecenekKapali = digerKapat;
                _poligonDengeMod = mod;
                _poligonDengeEkRest = ek;
                DrawPoligonKolonKesitEtriyelerCore(tr, btr, g, rects, floorIndex, colNo, out koller, out pts, out nUc, out nGovde,
                    out ucDia, out gvDia, out etBoxes, out govdeSmax, out cirozStems);
            }
            finally
            {
                _poligonDengeDenetimde = false;
                _poligonAsEnAzCm2 = 0.0;
                _poligonDengeMod = -1;
                _poligonDengeEkRest = 0;
                // _poligonDigerSecenekKapali / _poligonNetSecenekKapali bilerek bırakılır: çağıran aynı kesitin
                // gövde konumlarını hemen ardından aynı kuralla hesaplar; sonraki poligon çağrısı yeniden kurar.
            }
        }

        private void DrawPoligonKolonKesitEtriyelerCore(
            Transaction tr,
            BlockTableRecord btr,
            Geometry g,
            List<(double x0, double y0, double x1, double y1)> rects,
            int floorIndex,
            int colNo,
            out List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            out List<(double x, double y)> pts,
            out int nUc,
            out int nGovde,
            out int ucDia,
            out int gvDia,
            out List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            out double govdeSmax,
            out List<(double stem, bool govde)> cirozStems)
        {
            // Kolon formu segmenti yapısal yerleşimle (köşe + ≤20 cm, segment başına %1 yok) önce çizmeden denenir;
            // toplam As GPR'nin (üst kat dahil) altında kalırsa bu kesit eski yerleşimle çizilir — As GPR'nin altına inmez.
            if (!_poligonKolonFormRho && !_poligonKolonFormDeneme)
            {
                bool gprAlti;
                _poligonKolonFormDeneme = true;
                try
                {
                    DrawPoligonKolonKesitEtriyelerCore(null, null, g, rects, floorIndex, colNo, out _, out var pD, out _, out int ngD,
                        out int uD, out int gvD, out _, out _, out _);
                    double cizilen = ((pD?.Count ?? 0) * (double)uD * uD + ngD * (double)gvD * gvD) * Math.PI / 400.0;
                    double hedef = Math.Max(PoligonKesitHedefAs(floorIndex, colNo, out _), _poligonAsEnAzCm2);
                    gprAlti = hedef > 0.05 && cizilen < hedef - 0.01;
                }
                finally { _poligonKolonFormDeneme = false; }
                if (gprAlti)
                {
                    _poligonKolonFormRho = true;
                    try
                    {
                        DrawPoligonKolonKesitEtriyelerCore(tr, btr, g, rects, floorIndex, colNo, out koller, out pts, out nUc, out nGovde,
                            out ucDia, out gvDia, out etBoxes, out govdeSmax, out cirozStems);
                    }
                    finally { _poligonKolonFormRho = false; }
                    return;
                }
            }
            koller = new List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)>();
            pts = new List<(double x, double y)>();
            etBoxes = new List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)>();
            nUc = 0;
            nGovde = 0;
            ucDia = 14;
            gvDia = 12;
            govdeSmax = PoligonGovdeSmaxTavanCm;
            cirozStems = new List<(double stem, bool govde)>();
            _poligonAraBaslikSpans = new List<(Envelope arm, bool longIsX, double s0, double s1)>();
            _poligonAraBaslikPierceEdges = new List<(bool longIsX, double edge)>();
            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    var r = rects[i];
                    double x0 = Math.Min(r.x0, r.x1), x1 = Math.Max(r.x0, r.x1);
                    double y0 = Math.Min(r.y0, r.y1), y1 = Math.Max(r.y0, r.y1);
                    double w = x1 - x0, h = y1 - y0;
                    if (w < 4.0 || h < 4.0) continue;
                    var env = new Envelope(x0, x1, y0, y1);
                    if (IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h)))
                        DrawPoligonPerdeKolUcEtriye(tr, btr, env, floorIndex, colNo, rects, etBoxes, pts, koller);
                    else
                        DrawPoligonKolonBirinciEtriye(tr, btr, env, floorIndex, colNo, etBoxes);
                }
            }
            var overlapAnchors = new List<(double x, double y)>();
            PlacePoligonEtriyeIcKesisimDonatisi(pts, overlapAnchors, etBoxes);
            PlacePoligonEtriyeKoseDonati(etBoxes, pts);
            ClampPoligonEtriyeKapsamaIciDonati(etBoxes, pts);
            string donati0 = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati0, out _);
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati0, out ucDia);
            ucDia = BaslikMinCapMm(ucDia); // TBDY: perde başlığı / kolon boyuna donatısı en az Ø14
            gvDia = KolonDonatiTableDrawer.MinKolonKesitDuseyDonatiCapMm(donati0);
            if (gvDia < 6) gvDia = 12;
            double sMin = PoligonDonatiMerkezMinCm(ucDia);
            FillPoligonEtriyeKenarMaxAralik(etBoxes, pts, overlapAnchors, 20.0, sMin);
            EnsurePoligonKoseBaslikAdet(pts, etBoxes, rects, floorIndex, colNo, sMin);
            BalancePoligonBenzerBaslikAraliklariAfterEnsure(etBoxes, pts, sMin);
            // Kolon formu segmenti normal kolon kuralıyla: net aralık belirlenmediyse 4 cm (perde kolu 5 cm kalır).
            // Eski yerleşime dönüşte (GPR karşılanmadı) segment de eski aralıkla.
            double sMinKolon = _poligonKolonFormRho ? sMin : PoligonKolonFormMerkezMinCm(ucDia);
            var sMinAt = PoligonSegmentMinCcFn(rects, sMin, sMinKolon);
            PlacePoligonKolonFormatDuseyDonati(rects, pts, floorIndex, colNo, sMinKolon, etBoxes);
            govdeSmax = EnsurePoligonKesitAsEnAzGpr(pts, etBoxes, koller, rects, floorIndex, colNo, sMin);
            EnforcePoligonDonatiNetMinAralik(etBoxes, pts, sMin, sMinAt);
            PlacePoligonEtriyeKoseDonati(etBoxes, pts);
            EqualizePoligonKolonFormatKenarlari(rects, pts, etBoxes, overlapAnchors);
            PlacePoligonEtriyeKoseDonati(etBoxes, pts);
            PlacePoligonEtriyeIcKesisimDonatisi(pts, overlapAnchors, etBoxes);
            // Fill/Balance ara başlıkta sol-sağ asimetri üretebiliyor; simetrik yeniden yerleştir, sonra köşe/kesişim.
            FinalizePoligonAraBaslikDonati(pts, floorIndex, colNo, etBoxes);
            PlacePoligonEtriyeKoseDonati(etBoxes, pts);
            PlacePoligonEtriyeIcKesisimDonatisi(pts, overlapAnchors, etBoxes);
            PlacePoligonEtriyeKoseDonati(etBoxes, pts);
            // Alt kat ≥ üst kat (aynı kesit): son yerleşimdeki toplam adet üst kattakinden azsa
            // yalnız gövde aralığı gerektiği kadar sıkıştırılır (en küçük çap, en az ek As).
            PoligonUstKatGereksinim(floorIndex, colNo, out _, out int ustAdet);
            if (ustAdet > 0)
            {
                int guardU = 0;
                while (pts.Count + CountPoligonGovdeDusey(koller, pts, sMin, govdeSmax) < ustAdet
                    && govdeSmax > sMin + 0.5 && guardU++ < 200)
                    govdeSmax = Math.Max(sMin, govdeSmax - 1.0);
            }
            // As gereğinden fazla olmasın: Ensure aşamasında köşe/kesişim donatısı henüz yokken
            // sıkıştırılan gövde aralığı, son yerleşimde As hedefi ve üst kat adedi korunarak gevşetilir.
            if (govdeSmax < PoligonGovdeSmaxTavanCm - 1e-6)
            {
                double hedefAs = PoligonKesitHedefAs(floorIndex, colNo, out _);
                if (_poligonAsEnAzCm2 > hedefAs) hedefAs = _poligonAsEnAzCm2;
                double aUcF = Math.PI * ucDia * ucDia / 400.0;
                double aGvF = Math.PI * gvDia * gvDia / 400.0;
                int guardG = 0;
                while (govdeSmax < PoligonGovdeSmaxTavanCm - 1e-6 && guardG++ < 40)
                {
                    double t = Math.Min(PoligonGovdeSmaxTavanCm, govdeSmax + 1.0);
                    int nGvT = CountPoligonGovdeDusey(koller, pts, sMin, t);
                    if (hedefAs > 0.05 && pts.Count * aUcF + nGvT * aGvF + 1e-6 < hedefAs) break;
                    if (pts.Count + nGvT < ustAdet) break;
                    govdeSmax = t;
                }
            }
            if (tr != null && btr != null)
            {
                for (int i = 0; i < pts.Count; i++)
                    DrawTwoArcCirclePline(tr, btr, pts[i].x, pts[i].y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
                nGovde = DrawPoligonUcPursantajVeGovde(tr, btr, koller, pts, floorIndex, colNo, sMin, govdeSmax);
                DrawPoligonKolonKesitCirozlar(tr, btr, rects, koller, etBoxes, pts, floorIndex, colNo, cirozStems, sMin, govdeSmax);
            }
            else
                nGovde = CountPoligonGovdeDusey(koller, pts, sMin, govdeSmax);
            nUc = pts.Count;
        }

        /// <summary>TBDY 2018 Şekil 7.6: birleşimde uç, iç köşeden ℓu (Hcr/normal) ve ≥ max(bw, 30 cm).</summary>
        private const double PerdeBirlesimMinKenarCm = 30.0;
        /// <summary>Orta saplanma ara başlık: saplanan koldan her yana min taşma (cm). Fiili taşma max(20, bw, 30).</summary>
        private const double PoligonAraBaslikMinTasmaCm = 20.0;
        /// <summary>Ara başlık ile uç başlık arası net gövde &lt; bu ise birleştirilir (cm).</summary>
        private const double PoligonAraBaslikUcaBirlestirMaxCm = 30.0;

        /// <summary>
        /// Poligon perde kolu ℓu: serbest uçta TBDY ℓu (Hcr’de max(2bw, 0.2ℓw), normalde max(bw, 0.1ℓw)).
        /// Birleşimde dış yüzden t + max(bw, 30 cm); serbest uç ℓu’sundan küçük olmaz.
        /// </summary>
        private void ComputePoligonPerdeKolLu(
            Envelope e, int floorIndex, int colNo,
            List<(double x0, double y0, double x1, double y1)> allRects,
            bool longIsX,
            out double luLo, out double luHi)
        {
            if (e == null)
            {
                luLo = 0;
                luHi = 0;
                return;
            }
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            luLo = lu;
            luHi = lu;
            if (lu < 8.0) return;
            double jMin = Math.Max(bw, PerdeBirlesimMinKenarCm);
            double tLo = PoligonKolBirlestirmeKalinlikCm(
                e.MinX, e.MinY, e.MaxX, e.MaxY, allRects, longIsX, atMin: true);
            double tHi = PoligonKolBirlestirmeKalinlikCm(
                e.MinX, e.MinY, e.MaxX, e.MaxY, allRects, longIsX, atMin: false);
            // Birleşimde: dik kolun kalınlığı + iç köşeden max(bw, 30 cm).
            // Serbest uç ℓu'sundan küçük olamaz; ℓu ile toplanmaz (25+30 = 55, 25+50 değil).
            if (tLo >= 4.0)
                luLo = Math.Max(lu, tLo + jMin);
            if (tHi >= 4.0)
                luHi = Math.Max(lu, tHi + jMin);
            double room = lw - 10.0;
            if (luLo + luHi > room && room > 16.0)
            {
                double f = room / (luLo + luHi);
                luLo *= f;
                luHi *= f;
            }
        }

        /// <summary>
        /// Orta saplanma (T): saplanan kolun uzun eksendeki izi + her yana max(20, bw, 30) taşma.
        /// Uç birleşimleri (atMin/atMax) hariç; dik kol dışarı taşmalı.
        /// </summary>
        private List<(double s0, double s1)> CollectPoligonOrtaSaplanmaAraliklari(
            Envelope e, bool longIsX,
            List<(double x0, double y0, double x1, double y1)> rects)
        {
            var raw = new List<(double s0, double s1)>();
            if (e == null || rects == null) return raw;
            double sx0 = e.MinX, sx1 = e.MaxX, sy0 = e.MinY, sy1 = e.MaxY;
            double bw = longIsX ? (sy1 - sy0) : (sx1 - sx0);
            double tasma = Math.Max(PoligonAraBaslikMinTasmaCm, Math.Max(bw, PerdeBirlesimMinKenarCm));
            void AddPierceEdge(double edge)
            {
                if (_poligonAraBaslikPierceEdges == null) return;
                for (int j = 0; j < _poligonAraBaslikPierceEdges.Count; j++)
                {
                    if (_poligonAraBaslikPierceEdges[j].longIsX == longIsX &&
                        Math.Abs(_poligonAraBaslikPierceEdges[j].edge - edge) < 1.0)
                        return;
                }
                _poligonAraBaslikPierceEdges.Add((longIsX, edge));
            }
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double ox0 = Math.Min(r.x0, r.x1), ox1 = Math.Max(r.x0, r.x1);
                double oy0 = Math.Min(r.y0, r.y1), oy1 = Math.Max(r.y0, r.y1);
                if (Math.Abs(ox0 - sx0) < 0.4 && Math.Abs(ox1 - sx1) < 0.4 &&
                    Math.Abs(oy0 - sy0) < 0.4 && Math.Abs(oy1 - sy1) < 0.4)
                    continue;
                double ix0 = Math.Max(sx0, ox0), ix1 = Math.Min(sx1, ox1);
                double iy0 = Math.Max(sy0, oy0), iy1 = Math.Min(sy1, oy1);
                if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                if (longIsX)
                {
                    bool atEnd = ix0 <= sx0 + 4.0 || ix1 >= sx1 - 4.0;
                    if (atEnd) continue;
                    bool sticks = oy0 < sy0 - 2.0 || oy1 > sy1 + 2.0;
                    if (!sticks) continue;
                    double p0 = Math.Max(sx0, ox0 - tasma);
                    double p1 = Math.Min(sx1, ox1 + tasma);
                    if (p1 - p0 >= 8.0)
                    {
                        raw.Add((p0, p1));
                        AddPierceEdge(ox0);
                        AddPierceEdge(ox1);
                    }
                }
                else
                {
                    bool atEnd = iy0 <= sy0 + 4.0 || iy1 >= sy1 - 4.0;
                    if (atEnd) continue;
                    bool sticks = ox0 < sx0 - 2.0 || ox1 > sx1 + 2.0;
                    if (!sticks) continue;
                    double p0 = Math.Max(sy0, oy0 - tasma);
                    double p1 = Math.Min(sy1, oy1 + tasma);
                    if (p1 - p0 >= 8.0)
                    {
                        raw.Add((p0, p1));
                        AddPierceEdge(oy0);
                        AddPierceEdge(oy1);
                    }
                }
            }
            if (raw.Count <= 1) return raw;
            raw.Sort((a, b) => a.s0.CompareTo(b.s0));
            var merged = new List<(double s0, double s1)> { raw[0] };
            for (int i = 1; i < raw.Count; i++)
            {
                var last = merged[merged.Count - 1];
                if (raw[i].s0 <= last.s1 + 1.0)
                    merged[merged.Count - 1] = (last.s0, Math.Max(last.s1, raw[i].s1));
                else
                    merged.Add(raw[i]);
            }
            return merged;
        }

        /// <summary>
        /// Ara başlıkları uç ℓu ile birleştir (aralık &lt; 30 cm). Kalan orta aralıkları döner;
        /// luLo/luHi güncellenir.
        /// </summary>
        private static List<(double s0, double s1)> MergePoligonAraBaslikWithEnds(
            Envelope e, bool longIsX, ref double luLo, ref double luHi,
            List<(double s0, double s1)> mids)
        {
            var remain = new List<(double s0, double s1)>();
            if (e == null || mids == null || mids.Count == 0) return remain;
            double sMin = longIsX ? e.MinX : e.MinY;
            double sMax = longIsX ? e.MaxX : e.MaxY;
            double lw = sMax - sMin;
            for (int i = 0; i < mids.Count; i++)
            {
                double a0 = mids[i].s0, a1 = mids[i].s1;
                double endLo = sMin + luLo;
                double endHi = sMax - luHi;
                double gapLo = a0 - endLo;
                double gapHi = endHi - a1;
                bool mergeLo = gapLo < PoligonAraBaslikUcaBirlestirMaxCm + 1e-6;
                bool mergeHi = gapHi < PoligonAraBaslikUcaBirlestirMaxCm + 1e-6;
                if (mergeLo && mergeHi)
                {
                    luLo = Math.Max(luLo, a1 - sMin);
                    luHi = Math.Max(luHi, sMax - a0);
                    // Çakışan uçlar: tüm ara + uçlar birleşik; kısaltma için oranlama aşağıda
                    if (luLo + luHi > lw - 10.0 && lw > 16.0)
                    {
                        double f = (lw - 10.0) / (luLo + luHi);
                        luLo *= f;
                        luHi *= f;
                    }
                }
                else if (mergeLo)
                {
                    luLo = Math.Max(luLo, a1 - sMin);
                    if (luLo + luHi > lw - 10.0 && lw > 16.0)
                        luLo = Math.Max(8.0, lw - 10.0 - luHi);
                }
                else if (mergeHi)
                {
                    luHi = Math.Max(luHi, sMax - a0);
                    if (luLo + luHi > lw - 10.0 && lw > 16.0)
                        luHi = Math.Max(8.0, lw - 10.0 - luLo);
                }
                else
                    remain.Add((a0, a1));
            }
            return remain;
        }

        /// <summary>Poligon perde kolu: başlık çizgileri + uç etriyeleri. Hcr ve normal kat ℓu ayrı; orta T ara başlık.</summary>
        private void DrawPoligonPerdeKolUcEtriye(
            Transaction tr, BlockTableRecord btr, Envelope e, int floorIndex, int colNo,
            List<(double x0, double y0, double x1, double y1)> allRects,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller)
        {
            if (e == null) return;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0 || !IsDepremPerdeBoyOrani(lw, bw)) return;
            bool longIsX = e.Width >= e.Height;
            ComputePoligonPerdeKolLu(e, floorIndex, colNo, allRects, longIsX, out double luLo, out double luHi);
            if (luLo < 8.0 || luHi < 8.0) return;

            var mids = CollectPoligonOrtaSaplanmaAraliklari(e, longIsX, allRects);
            var araRemain = MergePoligonAraBaslikWithEnds(e, longIsX, ref luLo, ref luHi, mids);

            double tLo = PoligonKolBirlestirmeKalinlikCm(
                e.MinX, e.MinY, e.MaxX, e.MaxY, allRects, longIsX, atMin: true);
            double tHi = PoligonKolBirlestirmeKalinlikCm(
                e.MinX, e.MinY, e.MaxX, e.MaxY, allRects, longIsX, atMin: false);
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            double hook = TbdY2018EtriyeHookExtCm(diaMm);
            double minInner = 2.0 * rad + 2.0;
            double InnerPas(double luUse)
            {
                if (luUse - 2.0 * pas < minInner)
                    return Math.Max(0.0, (luUse - minInner) * 0.5);
                return pas;
            }

            void Dash(double ax, double ay, double bx, double by)
            {
                if (tr == null || btr == null) return;
                var line = new Line(new Point3d(ax, ay, 0), new Point3d(bx, by, 0));
                line.SetDatabaseDefaults();
                line.Layer = LayerKesitGorunus;
                line.LineWeight = LineWeight.LineWeight020;
                AppendEntity(tr, btr, line);
            }
            void UcEtriye(double ax, double ay, double bx, double by, bool innerIsMax)
            {
                if (bx < ax) { double t = ax; ax = bx; bx = t; }
                if (by < ay) { double t = ay; ay = by; by = t; }
                if (bx - ax < 2.0 * rad + 2.0 || by - ay < 2.0 * rad + 2.0) return;
                if (tr != null && btr != null)
                    AppendKolonKesitEtriyePline(tr, btr, ax, ay, bx, by, rad, hook);
                if (etBoxes != null)
                    etBoxes.Add((ax, ay, bx, by, longIsX, true, innerIsMax));
            }

            if (longIsX)
            {
                Dash(e.MinX + luLo, e.MinY, e.MinX + luLo, e.MaxY);
                Dash(e.MaxX - luHi, e.MinY, e.MaxX - luHi, e.MaxY);
                UcEtriye(e.MinX + pas, e.MinY + pas, e.MinX + luLo - InnerPas(luLo), e.MaxY - pas, innerIsMax: true);
                UcEtriye(e.MaxX - luHi + InnerPas(luHi), e.MinY + pas, e.MaxX - pas, e.MaxY - pas, innerIsMax: false);
                if (!PoligonUcOverlapsKolonFormat(e, longIsX, true, luLo, allRects))
                    PlacePoligonBaslikMinDuseyDonati(pts, e, floorIndex, colNo, luLo, InnerPas(luLo), longIsX, atMin: true, bw, outerIsJunction: tLo >= 4.0);
                if (!PoligonUcOverlapsKolonFormat(e, longIsX, false, luHi, allRects))
                    PlacePoligonBaslikMinDuseyDonati(pts, e, floorIndex, colNo, luHi, InnerPas(luHi), longIsX, atMin: false, bw, outerIsJunction: tHi >= 4.0);
            }
            else
            {
                Dash(e.MinX, e.MinY + luLo, e.MaxX, e.MinY + luLo);
                Dash(e.MinX, e.MaxY - luHi, e.MaxX, e.MaxY - luHi);
                UcEtriye(e.MinX + pas, e.MinY + pas, e.MaxX - pas, e.MinY + luLo - InnerPas(luLo), innerIsMax: true);
                UcEtriye(e.MinX + pas, e.MaxY - luHi + InnerPas(luHi), e.MaxX - pas, e.MaxY - pas, innerIsMax: false);
                if (!PoligonUcOverlapsKolonFormat(e, longIsX, true, luLo, allRects))
                    PlacePoligonBaslikMinDuseyDonati(pts, e, floorIndex, colNo, luLo, InnerPas(luLo), longIsX, atMin: true, bw, outerIsJunction: tLo >= 4.0);
                if (!PoligonUcOverlapsKolonFormat(e, longIsX, false, luHi, allRects))
                    PlacePoligonBaslikMinDuseyDonati(pts, e, floorIndex, colNo, luHi, InnerPas(luHi), longIsX, atMin: false, bw, outerIsJunction: tHi >= 4.0);
            }

            // Orta T ara başlık: uçlara birleşmeyen kalan aralıklar.
            for (int ai = 0; ai < araRemain.Count; ai++)
            {
                double a0 = araRemain[ai].s0, a1 = araRemain[ai].s1;
                double luAra = a1 - a0;
                if (luAra < 8.0) continue;
                // Ara başlık iki ucu da gövdeye bakar → iki yanda aynı pas (InnerPas).
                double ipAra = InnerPas(luAra);
                if (longIsX)
                {
                    Dash(a0, e.MinY, a0, e.MaxY);
                    Dash(a1, e.MinY, a1, e.MaxY);
                    UcEtriye(a0 + ipAra, e.MinY + pas, a1 - ipAra, e.MaxY - pas, innerIsMax: true);
                    PlacePoligonAraBaslikMinDuseyDonati(pts, e, floorIndex, colNo, a0, a1, longIsX, bw, ipAra);
                }
                else
                {
                    Dash(e.MinX, a0, e.MaxX, a0);
                    Dash(e.MinX, a1, e.MaxX, a1);
                    UcEtriye(e.MinX + pas, a0 + ipAra, e.MaxX - pas, a1 - ipAra, innerIsMax: true);
                    PlacePoligonAraBaslikMinDuseyDonati(pts, e, floorIndex, colNo, a0, a1, longIsX, bw, ipAra);
                }
                if (_poligonAraBaslikSpans != null)
                    _poligonAraBaslikSpans.Add((e, longIsX, a0, a1));
            }

            if (koller != null)
                koller.Add((e, longIsX, luLo, luHi, InnerPas(luLo), InnerPas(luHi)));
        }

        /// <summary>Orta saplanma ara başlık düşeyleri: iki uzun yüz + iki kısa (gövdeye bakan) kenar; iki yanda aynı pas.</summary>
        private void PlacePoligonAraBaslikMinDuseyDonati(
            List<(double x, double y)> pts,
            Envelope e,
            int floorIndex, int colNo,
            double s0, double s1, bool longIsX, double bw, double innerPas,
            List<double> sabitIstasyonlar = null)
        {
            if (pts == null || e == null || s1 - s0 < 8.0) return;
            double luUse = s1 - s0;
            int diaMm = 14;
            string donati = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati, out _);
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out diaMm);
            diaMm = BaslikMinCapMm(diaMm); // TBDY: perde başlığı / kolon boyuna donatısı en az Ø14
            double rho = ResolvePerdeBaslikRho(e, floorIndex, colNo);
            // Ag = ara başlık alanı (ℓu_ara × bw); tüm kol alanı değil.
            double ag = Math.Max(1.0, luUse * Math.Max(1.0, bw));
            double aBar = Math.PI * diaMm * diaMm / 400.0;
            if (aBar < 0.05) aBar = 1.54;
            int nMin = (int)Math.Ceiling(rho * ag / aBar - 1e-9);
            if (nMin < 4) nMin = 4;

            double rad = KolonKesitEtriyeRadiusCm;
            if (innerPas < 0.0) innerPas = 0.0;
            double barInset = innerPas + rad;
            double longSpan = luUse - 2.0 * barInset;
            double sKenar = bw - 2.0 * barInset;
            if (sKenar < 1.0) sKenar = 1.0;
            if (longSpan < 1.0) longSpan = 1.0;
            const double sMaxKenar = 20.0;
            double sMinKenar = PoligonDonatiMerkezMinCm(diaMm);
            int nLongUse = MinPoligonKenarDonatiAdet(longSpan, sMaxKenar);
            int nEndUse = MinPoligonKenarDonatiAdet(sKenar, sMaxKenar);
            int nLongMax = MaxPoligonKenarDonatiAdet(longSpan, sMinKenar);
            int nEndMax = MaxPoligonKenarDonatiAdet(sKenar, sMinKenar);
            if (nLongUse > nLongMax) nLongUse = nLongMax;
            if (nEndUse > nEndMax) nEndUse = nEndMax;
            int OuterEndExtras() => Math.Max(0, nEndUse - 2) * 2; // iki kısa kenar
            int NDrawn() => 2 * nLongUse + OuterEndExtras();
            while (NDrawn() < nMin)
            {
                if (nLongUse < nLongMax) nLongUse++;
                else if (nEndUse < nEndMax) nEndUse++;
                else break;
                if (nLongUse > 40) break;
            }

            if (longIsX)
            {
                double yBot = e.MinY + barInset, yTop = e.MaxY - barInset;
                double x0 = s0 + barInset, x1 = s1 - barInset;
                if (x1 < x0 + 1.0) x1 = x0;
                var xs = PoligonAraBaslikIstasyonluKonumlar(x0, x1, nLongUse, sabitIstasyonlar, sMaxKenar, sMinKenar);
                for (int i = 0; i < xs.Length; i++)
                {
                    pts.Add((xs[i], yTop));
                    pts.Add((xs[i], yBot));
                }
                CollectPerdeKesitUcKenarAralari(pts, x0, yBot, yTop, nEndUse, alongY: true);
                CollectPerdeKesitUcKenarAralari(pts, x1, yBot, yTop, nEndUse, alongY: true);
            }
            else
            {
                double xL = e.MinX + barInset, xR = e.MaxX - barInset;
                double y0 = s0 + barInset, y1 = s1 - barInset;
                if (y1 < y0 + 1.0) y1 = y0;
                var ys = PoligonAraBaslikIstasyonluKonumlar(y0, y1, nLongUse, sabitIstasyonlar, sMaxKenar, sMinKenar);
                for (int i = 0; i < ys.Length; i++)
                {
                    pts.Add((xL, ys[i]));
                    pts.Add((xR, ys[i]));
                }
                CollectPerdeKesitUcKenarAralari(pts, y0, xL, xR, nEndUse, alongY: false);
                CollectPerdeKesitUcKenarAralari(pts, y1, xL, xR, nEndUse, alongY: false);
            }
        }

        /// <summary>
        /// Ara başlık uzun yüz konumları. Sabit istasyon (saplanan kolun etriye köşe çubukları) yoksa
        /// eski eşit dağılım; varsa her parça kendi içinde eşit bölünür (kenara sarkan kısımlar eşit aralık).
        /// </summary>
        private static double[] PoligonAraBaslikIstasyonluKonumlar(
            double x0, double x1, int n, List<double> sabit, double sMax, double sMin)
        {
            var st = new List<double> { x0 };
            if (sabit != null)
            {
                foreach (double s in sabit.OrderBy(v => v))
                {
                    if (s <= x0 + 2.0 || s >= x1 - 2.0) continue;
                    if (s - st[st.Count - 1] < 2.0) continue;
                    st.Add(s);
                }
            }
            if (st.Count == 1) return PerdeKesitEsitKonumlar(x0, x1, n);
            st.Add(x1);

            int seg = st.Count - 1;
            var k = new int[seg];
            int ara = 0;
            for (int i = 0; i < seg; i++)
            {
                double L = st[i + 1] - st[i];
                k[i] = Math.Max(0, (int)Math.Ceiling(L / sMax - 1e-9) - 1);
                ara += k[i];
            }
            // Toplam adet en az n: en büyük aralıklı parçaya ekle (sMin altına inmeden).
            while (st.Count + ara < n)
            {
                int best = -1;
                double bestGap = 0.0;
                for (int i = 0; i < seg; i++)
                {
                    double gap = (st[i + 1] - st[i]) / (k[i] + 1);
                    double gapNext = (st[i + 1] - st[i]) / (k[i] + 2);
                    if (gapNext < sMin - 1e-6) continue;
                    if (gap > bestGap + 1e-9) { bestGap = gap; best = i; }
                }
                if (best < 0) break;
                k[best]++;
                ara++;
            }

            var res = new List<double>();
            for (int i = 0; i < seg; i++)
            {
                double a = st[i], b = st[i + 1];
                res.Add(a);
                for (int j = 1; j <= k[i]; j++)
                    res.Add(a + (b - a) * j / (k[i] + 1));
            }
            res.Add(x1);
            return res.ToArray();
        }

        /// <summary>
        /// Ara başlık kutusunun içinden geçen dik etriye kutularının köşe çubuk hizaları
        /// (PlacePoligonEtriyeIcKesisimDonatisi ile aynı: kutu kenarı ± etriye yarıçapı).
        /// </summary>
        private static List<double> PoligonAraBaslikSaplananIstasyonlar(
            Envelope e, bool longIsX, double s0, double s1, double ipAra,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes)
        {
            var res = new List<double>();
            if (e == null || etBoxes == null) return res;
            double rad = KolonKesitEtriyeRadiusCm;
            double pas = KolonKesitPaspayiCm;
            double a0 = s0 + ipAra, a1 = s1 - ipAra;
            double c0 = longIsX ? e.MinY + pas : e.MinX + pas;
            double c1 = longIsX ? e.MaxY - pas : e.MaxX - pas;
            foreach (var b in etBoxes)
            {
                double b0 = longIsX ? b.x0 : b.y0, b1 = longIsX ? b.x1 : b.y1;
                double d0 = longIsX ? b.y0 : b.x0, d1 = longIsX ? b.y1 : b.x1;
                if (b0 <= a0 + 1.0 || b1 >= a1 - 1.0) continue;
                if (Math.Min(c1, d1) - Math.Max(c0, d0) < 2.0 * rad + 2.0) continue;
                res.Add(b0 + rad);
                res.Add(b1 - rad);
            }
            return res;
        }

        /// <summary>
        /// Ara başlık düşeylerini silip simetrik yeniden yerleştirir (Fill/Balance asimetri düzeltmesi).
        /// </summary>
        private void FinalizePoligonAraBaslikDonati(List<(double x, double y)> pts, int floorIndex, int colNo,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes = null)
        {
            if (pts == null || _poligonAraBaslikSpans == null || _poligonAraBaslikSpans.Count == 0) return;
            const double same = 2.0;
            double rad = KolonKesitEtriyeRadiusCm;
            double pas = KolonKesitPaspayiCm;
            double minInner = 2.0 * rad + 2.0;

            for (int ai = 0; ai < _poligonAraBaslikSpans.Count; ai++)
            {
                var a = _poligonAraBaslikSpans[ai];
                var e = a.arm;
                if (e == null || a.s1 - a.s0 < 8.0) continue;
                double luAra = a.s1 - a.s0;
                double ipAra = luAra - 2.0 * pas < minInner
                    ? Math.Max(0.0, (luAra - minInner) * 0.5)
                    : pas;
                double barInset = ipAra + rad;
                double bw = a.longIsX ? e.Height : e.Width;

                for (int p = pts.Count - 1; p >= 0; p--)
                {
                    double x = pts[p].x, y = pts[p].y;
                    if (a.longIsX)
                    {
                        if (x < a.s0 - same || x > a.s1 + same) continue;
                        if (y < e.MinY - same || y > e.MaxY + same) continue;
                        bool onLong =
                            Math.Abs(y - (e.MinY + barInset)) <= 1.8 ||
                            Math.Abs(y - (e.MaxY - barInset)) <= 1.8;
                        bool onShort =
                            (Math.Abs(x - (a.s0 + barInset)) <= 1.8 || Math.Abs(x - (a.s1 - barInset)) <= 1.8) &&
                            y >= e.MinY + barInset - same && y <= e.MaxY - barInset + same;
                        if (onLong || onShort)
                            pts.RemoveAt(p);
                    }
                    else
                    {
                        if (y < a.s0 - same || y > a.s1 + same) continue;
                        if (x < e.MinX - same || x > e.MaxX + same) continue;
                        bool onLong =
                            Math.Abs(x - (e.MinX + barInset)) <= 1.8 ||
                            Math.Abs(x - (e.MaxX - barInset)) <= 1.8;
                        bool onShort =
                            (Math.Abs(y - (a.s0 + barInset)) <= 1.8 || Math.Abs(y - (a.s1 - barInset)) <= 1.8) &&
                            x >= e.MinX + barInset - same && x <= e.MaxX - barInset + same;
                        if (onLong || onShort)
                            pts.RemoveAt(p);
                    }
                }

                var sabit = PoligonAraBaslikSaplananIstasyonlar(e, a.longIsX, a.s0, a.s1, ipAra, etBoxes);
                PlacePoligonAraBaslikMinDuseyDonati(pts, e, floorIndex, colNo, a.s0, a.s1, a.longIsX, bw, ipAra, sabit);
            }
            DedupPoligonDonatiPts(pts, same);
        }

        /// <summary>
        /// Gövde düşey/yatay. Gövde çapı = GPR düşey çaplarının küçüğü; merkez aralığı ≤ 20 cm.
        /// </summary>
        private int DrawPoligonUcPursantajVeGovde(
            Transaction tr, BlockTableRecord btr,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x, double y)> pts,
            int floorIndex, int colNo, double sMinCc = 2.0, double sMaxCc = 20.0)
        {
            if (tr == null || btr == null || koller == null || koller.Count == 0) return 0;
            if (sMinCc < 2.0) sMinCc = 2.0;
            int nGovde = 0;
            double kenar = PerdeKesitYatayKenarCm;
            int etDia = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);

            for (int i = 0; i < koller.Count; i++)
            {
                var k = koller[i];
                var e = k.e;
                if (e == null) continue;

                if (k.longIsX)
                {
                    ForEachPoligonGovdeDuseyKonumOnKol(k, pts, sMinCc, (x, y) =>
                    {
                        DrawTwoArcCirclePline(tr, btr, x, y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
                        nGovde++;
                    }, sMaxCc);

                    double x0 = e.MinX + kenar, x1 = e.MaxX - kenar;
                    double y0 = e.MinY + kenar, y1 = e.MaxY - kenar;
                    if (x1 - x0 > 10.0 && y1 - y0 > 2.0)
                    {
                        double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
                        double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
                        double lb = Ts500KenetlenmeLbCm(etDia, fck, fyk);
                        bool gonyeLo = (k.luLo - kenar) + 0.01 < lb;
                        bool gonyeHi = (k.luHi - kenar) + 0.01 < lb;
                        double phi12 = 0.0;
                        if (gonyeLo || gonyeHi)
                        {
                            phi12 = CeilTo5Cm(12.0 * etDia / 10.0);
                            if (phi12 > (y1 - y0) * 0.45) phi12 = Math.Max(2.0, (y1 - y0) * 0.45);
                        }
                        DrawPerdeKesitYatayBar(tr, btr, x0, y0, x1, y0, gonyeLo, gonyeHi, phi12, inwardPlus: true);
                        DrawPerdeKesitYatayBar(tr, btr, x0, y1, x1, y1, gonyeLo, gonyeHi, phi12, inwardPlus: false);
                    }
                }
                else
                {
                    ForEachPoligonGovdeDuseyKonumOnKol(k, pts, sMinCc, (x, y) =>
                    {
                        DrawTwoArcCirclePline(tr, btr, x, y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
                        nGovde++;
                    }, sMaxCc);

                    double x0 = e.MinX + kenar, x1 = e.MaxX - kenar;
                    double y0 = e.MinY + kenar, y1 = e.MaxY - kenar;
                    if (x1 - x0 > 2.0 && y1 - y0 > 10.0)
                    {
                        double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
                        double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
                        double lb = Ts500KenetlenmeLbCm(etDia, fck, fyk);
                        bool gonyeLo = (k.luLo - kenar) + 0.01 < lb;
                        bool gonyeHi = (k.luHi - kenar) + 0.01 < lb;
                        double phi12 = 0.0;
                        if (gonyeLo || gonyeHi)
                        {
                            phi12 = CeilTo5Cm(12.0 * etDia / 10.0);
                            if (phi12 > (x1 - x0) * 0.45) phi12 = Math.Max(2.0, (x1 - x0) * 0.45);
                        }
                        DrawPerdeKesitYatayBar(tr, btr, x0, y0, x0, y1, gonyeLo, gonyeHi, phi12, inwardPlus: true);
                        DrawPerdeKesitYatayBar(tr, btr, x1, y0, x1, y1, gonyeLo, gonyeHi, phi12, inwardPlus: false);
                    }
                }
            }
            return nGovde;
        }

        /// <summary>Poligon kesit: TBDY 7.3.4 çiroz (25φ / kare 23φ). Kolon dörtgeni iki yön, perde uç+gövde kalınlık yönü. Kesişim dörtgenine çiroz yok.</summary>
        private void DrawPoligonKolonKesitCirozlar(
            Transaction tr, BlockTableRecord btr,
            List<(double x0, double y0, double x1, double y1)> rects,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            int floorIndex, int colNo,
            List<(double stem, bool govde)> acilimStems = null,
            double govdeMinCc = 2.0, double govdeSmax = 20.0)
        {
            if (tr == null || btr == null) return;
            if (govdeMinCc < 2.0) govdeMinCc = 2.0;
            if (govdeSmax < 2.0) govdeSmax = 20.0;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            double hook135 = TbdY2018EtriyeHookExtCm(diaMm);
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            double barLo = pas + rad;
            var overlaps = CollectPoligonEtriyeOverlaps(etBoxes);

            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    var r = rects[i];
                    double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                    double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                    double w = rx1 - rx0, h = ry1 - ry0;
                    if (w < 8.0 || h < 8.0) continue;
                    if (IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                    // Kolon format kol: çiroz sınırdan sınıra (etriye kesişiminde kısaltma yok).
                    double xLo = rx0 + barLo, xHi = rx1 - barLo;
                    double yLo = ry0 + barLo, yHi = ry1 - barLo;
                    DrawPoligonCirozInBarBox(tr, btr, xLo, yLo, xHi, yHi, pts, diaMm, hook135, true, true,
                        overlaps: null, w, h, acilimStems, govde: false, etBoxes);
                }
            }

            if (koller == null) return;
            for (int i = 0; i < koller.Count; i++)
            {
                var k = koller[i];
                var e = k.e;
                if (e == null) continue;
                double yBot = e.MinY + barLo, yTop = e.MaxY - barLo;
                double xL = e.MinX + barLo, xR = e.MaxX - barLo;
                if (k.longIsX)
                {
                    double xA0 = e.MinX + barLo, xA1 = e.MinX + k.luLo - k.ipLo - rad;
                    double yA0 = yBot, yA1 = yTop;
                    ClipPoligonCirozBoxAgainstOverlaps(ref xA0, ref yA0, ref xA1, ref yA1, overlaps);
                    DrawPoligonCirozInBarBox(tr, btr, xA0, yA0, xA1, yA1, pts, diaMm, hook135, true, true, overlaps, 0, 0, acilimStems, govde: false, etBoxes);
                    double xB0 = e.MaxX - k.luHi + k.ipHi + rad, xB1 = e.MaxX - barLo;
                    double yB0 = yBot, yB1 = yTop;
                    ClipPoligonCirozBoxAgainstOverlaps(ref xB0, ref yB0, ref xB1, ref yB1, overlaps);
                    DrawPoligonCirozInBarBox(tr, btr, xB0, yB0, xB1, yB1, pts, diaMm, hook135, true, true, overlaps, 0, 0, acilimStems, govde: false, etBoxes);
                    DrawPoligonAraBaslikCirozForArm(tr, btr, e, true, pts, diaMm, hook135, overlaps, acilimStems, yBot, yTop, xL, xR, etBoxes);
                    var xsG = new List<double>();
                    ForEachPoligonGovdeDuseyKonumOnKol(k, pts, govdeMinCc, (x, y) =>
                    {
                        if (Math.Abs(y - yTop) < 2.0 || Math.Abs(y - yBot) < 2.0)
                        {
                            bool dup = false;
                            for (int t = 0; t < xsG.Count; t++)
                            {
                                if (Math.Abs(xsG[t] - x) < 1.0) { dup = true; break; }
                            }
                            if (!dup) xsG.Add(x);
                        }
                    }, govdeSmax);
                    double innerL = e.MinX + k.luLo - k.ipLo - rad;
                    double innerR = e.MaxX - k.luHi + k.ipHi + rad;
                    DrawPerdeKesitGovdeCirozX(tr, btr, xsG.ToArray(), innerL, innerR, yBot, yTop, diaMm, hook135, acilimStems);
                }
                else
                {
                    double xA0 = xL, xA1 = xR, yA0 = e.MinY + barLo, yA1 = e.MinY + k.luLo - k.ipLo - rad;
                    ClipPoligonCirozBoxAgainstOverlaps(ref xA0, ref yA0, ref xA1, ref yA1, overlaps);
                    DrawPoligonCirozInBarBox(tr, btr, xA0, yA0, xA1, yA1, pts, diaMm, hook135, true, true, overlaps, 0, 0, acilimStems, govde: false, etBoxes);
                    double xB0 = xL, xB1 = xR, yB0 = e.MaxY - k.luHi + k.ipHi + rad, yB1 = e.MaxY - barLo;
                    ClipPoligonCirozBoxAgainstOverlaps(ref xB0, ref yB0, ref xB1, ref yB1, overlaps);
                    DrawPoligonCirozInBarBox(tr, btr, xB0, yB0, xB1, yB1, pts, diaMm, hook135, true, true, overlaps, 0, 0, acilimStems, govde: false, etBoxes);
                    DrawPoligonAraBaslikCirozForArm(tr, btr, e, false, pts, diaMm, hook135, overlaps, acilimStems, yBot, yTop, xL, xR, etBoxes);
                    var ysG = new List<double>();
                    ForEachPoligonGovdeDuseyKonumOnKol(k, pts, govdeMinCc, (x, y) =>
                    {
                        if (Math.Abs(x - xL) < 2.0 || Math.Abs(x - xR) < 2.0)
                        {
                            bool dup = false;
                            for (int t = 0; t < ysG.Count; t++)
                            {
                                if (Math.Abs(ysG[t] - y) < 1.0) { dup = true; break; }
                            }
                            if (!dup) ysG.Add(y);
                        }
                    }, govdeSmax);
                    double innerB = e.MinY + k.luLo - k.ipLo - rad;
                    double innerT = e.MaxY - k.luHi + k.ipHi + rad;
                    DrawPerdeKesitGovdeCirozY(tr, btr, ysG.ToArray(), innerB, innerT, xL, xR, diaMm, hook135, acilimStems);
                }
            }
        }

        /// <summary>Orta T ara başlık bölgelerine uç başlık gibi çiroz.</summary>
        private void DrawPoligonAraBaslikCirozForArm(
            Transaction tr, BlockTableRecord btr, Envelope e, bool longIsX,
            List<(double x, double y)> pts, int diaMm, double hook135,
            List<(double x0, double y0, double x1, double y1)> overlaps,
            List<(double stem, bool govde)> acilimStems,
            double yBot, double yTop, double xL, double xR,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes = null)
        {
            if (tr == null || btr == null || e == null || _poligonAraBaslikSpans == null) return;
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            for (int i = 0; i < _poligonAraBaslikSpans.Count; i++)
            {
                var a = _poligonAraBaslikSpans[i];
                if (a.longIsX != longIsX || a.arm == null) continue;
                if (Math.Abs(a.arm.MinX - e.MinX) > 0.5 || Math.Abs(a.arm.MaxX - e.MaxX) > 0.5 ||
                    Math.Abs(a.arm.MinY - e.MinY) > 0.5 || Math.Abs(a.arm.MaxY - e.MaxY) > 0.5)
                    continue;
                double luAra = a.s1 - a.s0;
                if (luAra < 8.0) continue;
                double ipAra = pas;
                double minInner = 2.0 * rad + 2.0;
                if (luAra - 2.0 * pas < minInner)
                    ipAra = Math.Max(0.0, (luAra - minInner) * 0.5);
                double inset = ipAra + rad;
                if (longIsX)
                {
                    double x0 = a.s0 + inset, x1 = a.s1 - inset;
                    double y0 = yBot, y1 = yTop;
                    ClipPoligonCirozBoxAgainstOverlaps(ref x0, ref y0, ref x1, ref y1, overlaps);
                    DrawPoligonCirozInBarBox(tr, btr, x0, y0, x1, y1, pts, diaMm, hook135, true, true, overlaps, 0, 0, acilimStems, govde: false, etBoxes);
                }
                else
                {
                    double x0 = xL, x1 = xR, y0 = a.s0 + inset, y1 = a.s1 - inset;
                    ClipPoligonCirozBoxAgainstOverlaps(ref x0, ref y0, ref x1, ref y1, overlaps);
                    DrawPoligonCirozInBarBox(tr, btr, x0, y0, x1, y1, pts, diaMm, hook135, true, true, overlaps, 0, 0, acilimStems, govde: false, etBoxes);
                }
            }
        }

        private static List<(double x0, double y0, double x1, double y1)> CollectPoligonEtriyeOverlaps(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes)
        {
            var overlaps = new List<(double x0, double y0, double x1, double y1)>();
            if (etBoxes == null) return overlaps;
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 >= 2.0 && iy1 - iy0 >= 2.0)
                        overlaps.Add((ix0, iy0, ix1, iy1));
                }
            }
            return overlaps;
        }

        /// <summary>Çiroz kutusunu etriye kesişiminden çıkarır.</summary>
        private static void ClipPoligonCirozBoxAgainstOverlaps(
            ref double xLo, ref double yLo, ref double xHi, ref double yHi,
            List<(double x0, double y0, double x1, double y1)> overlaps)
        {
            if (overlaps == null || overlaps.Count == 0) return;
            if (xHi < xLo) { double t = xLo; xLo = xHi; xHi = t; }
            if (yHi < yLo) { double t = yLo; yLo = yHi; yHi = t; }
            for (int i = 0; i < overlaps.Count; i++)
            {
                var o = overlaps[i];
                double ix0 = Math.Max(xLo, o.x0), ix1 = Math.Min(xHi, o.x1);
                double iy0 = Math.Max(yLo, o.y0), iy1 = Math.Min(yHi, o.y1);
                if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                double bw = xHi - xLo, bh = yHi - yLo;
                if (ix1 - ix0 > 0.45 * bw)
                {
                    if (iy0 <= yLo + 2.0 && iy1 < yHi - 2.0) yLo = iy1;
                    else if (iy1 >= yHi - 2.0 && iy0 > yLo + 2.0) yHi = iy0;
                }
                if (iy1 - iy0 > 0.45 * bh)
                {
                    if (ix0 <= xLo + 2.0 && ix1 < xHi - 2.0) xLo = ix1;
                    else if (ix1 >= xHi - 2.0 && ix0 > xLo + 2.0) xHi = ix0;
                }
            }
        }

        /// <summary>Çiroz gövdesini kesişim dörtgeninin dışına kısaltır. Kalan boy yetersizse false.</summary>
        private static bool TryClipPoligonCirozSpanAgainstOverlaps(
            bool vertical, double pos, ref double a0, ref double a1,
            List<(double x0, double y0, double x1, double y1)> overlaps)
        {
            if (overlaps == null || overlaps.Count == 0) return a1 - a0 >= 4.0;
            if (a1 < a0) { double t = a0; a0 = a1; a1 = t; }
            for (int i = 0; i < overlaps.Count; i++)
            {
                var o = overlaps[i];
                if (vertical)
                {
                    if (pos <= o.x0 + 1.0 || pos >= o.x1 - 1.0) continue;
                    double iy0 = Math.Max(a0, o.y0), iy1 = Math.Min(a1, o.y1);
                    if (iy1 - iy0 < 2.0) continue;
                    if (iy0 <= a0 + 2.0 && iy1 >= a1 - 2.0) return false;
                    if (iy0 <= a0 + 2.0) a0 = iy1;
                    else if (iy1 >= a1 - 2.0) a1 = iy0;
                }
                else
                {
                    if (pos <= o.y0 + 1.0 || pos >= o.y1 - 1.0) continue;
                    double ix0 = Math.Max(a0, o.x0), ix1 = Math.Min(a1, o.x1);
                    if (ix1 - ix0 < 2.0) continue;
                    if (ix0 <= a0 + 2.0 && ix1 >= a1 - 2.0) return false;
                    if (ix0 <= a0 + 2.0) a0 = ix1;
                    else if (ix1 >= a1 - 2.0) a1 = ix0;
                }
            }
            return a1 - a0 >= 4.0;
        }

        /// <summary>Çiroz kuralı: her iki uçta da düşey donatı merkezi olmalı.</summary>
        private static bool HasPoligonCirozEndBar(
            List<(double x, double y)> pts, double x, double y, double tol)
        {
            if (pts == null || pts.Count == 0) return false;
            double t2 = tol * tol;
            for (int i = 0; i < pts.Count; i++)
            {
                double dx = pts[i].x - x, dy = pts[i].y - y;
                if (dx * dx + dy * dy <= t2) return true;
            }
            return false;
        }

        /// <summary>
        /// Aynı hizada etriye kenarı (kol) zaten span'ı kapsıyorsa çiroz gereksiz.
        /// </summary>
        private static bool PoligonEtriyeKoluCirozHizasinda(
            bool horizontalCiroz, double pos, double a0, double a1,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            double tol = 3.0)
        {
            if (etBoxes == null || etBoxes.Count == 0) return false;
            if (a1 < a0) { double t = a0; a0 = a1; a1 = t; }
            double need = (a1 - a0) * 0.65;
            if (need < 4.0) need = a1 - a0 - 1.0;
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var b = etBoxes[i];
                double bx0 = Math.Min(b.x0, b.x1), bx1 = Math.Max(b.x0, b.x1);
                double by0 = Math.Min(b.y0, b.y1), by1 = Math.Max(b.y0, b.y1);
                if (horizontalCiroz)
                {
                    if (Math.Abs(by0 - pos) > tol && Math.Abs(by1 - pos) > tol) continue;
                    double cover = Math.Min(bx1, a1) - Math.Max(bx0, a0);
                    if (cover >= need - 1e-6) return true;
                }
                else
                {
                    if (Math.Abs(bx0 - pos) > tol && Math.Abs(bx1 - pos) > tol) continue;
                    double cover = Math.Min(by1, a1) - Math.Max(by0, a0);
                    if (cover >= need - 1e-6) return true;
                }
            }
            return false;
        }

        private void DrawPoligonCirozInBarBox(
            Transaction tr, BlockTableRecord btr,
            double xLo, double yLo, double xHi, double yHi,
            List<(double x, double y)> pts,
            int diaMm, double hook135, bool drawAlongX, bool drawAlongY,
            List<(double x0, double y0, double x1, double y1)> overlaps = null,
            double concreteW = 0, double concreteH = 0,
            List<(double stem, bool govde)> acilimStems = null,
            bool govde = false,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes = null)
        {
            if (tr == null || btr == null) return;
            if (xHi < xLo) { double t = xLo; xLo = xHi; xHi = t; }
            if (yHi < yLo) { double t = yLo; yLo = yHi; yHi = t; }
            if (xHi - xLo < 4.0 || yHi - yLo < 4.0) return;
            double colW = concreteW > 1.0 ? concreteW : (xHi - xLo);
            double colH = concreteH > 1.0 ? concreteH : (yHi - yLo);
            bool kare = Math.Abs(colW - colH) < 3.0;
            double aMax = (kare ? KolonKesitCirozAMaxFiKare : KolonKesitCirozAMaxFi) * Math.Max(diaMm, 8) / 10.0;
            const double face = 1.8;
            const double tol = 1.0;
            const double endTol = 3.0;
            var xs = new List<double> { xLo, xHi };
            var ys = new List<double> { yLo, yHi };
            if (pts != null)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    double x = pts[i].x, y = pts[i].y;
                    if (x >= xLo - 1.0 && x <= xHi + 1.0 &&
                        (Math.Abs(y - yLo) <= face || Math.Abs(y - yHi) <= face))
                    {
                        bool dup = false;
                        for (int j = 0; j < xs.Count; j++)
                        {
                            if (Math.Abs(xs[j] - x) < tol) { dup = true; break; }
                        }
                        if (!dup) xs.Add(x);
                    }
                    if (y >= yLo - 1.0 && y <= yHi + 1.0 &&
                        (Math.Abs(x - xLo) <= face || Math.Abs(x - xHi) <= face))
                    {
                        bool dup = false;
                        for (int j = 0; j < ys.Count; j++)
                        {
                            if (Math.Abs(ys[j] - y) < tol) { dup = true; break; }
                        }
                        if (!dup) ys.Add(y);
                    }
                }
            }
            xs.Sort();
            ys.Sort();
            double cr = KolonKesitCirozRadiusCm;
            double hook90 = KolonKesitCirozHook90CizimCm;
            double midX = 0.5 * (xLo + xHi);
            double midY = 0.5 * (yLo + yHi);
            if (drawAlongY)
            {
                var pick = PickCirozBarCenters(xs, new List<double> { xLo, xHi }, aMax, tol);
                pick.Sort();
                for (int i = 0; i < pick.Count; i++)
                {
                    double y0c = yLo, y1c = yHi;
                    if (!TryClipPoligonCirozSpanAgainstOverlaps(true, pick[i], ref y0c, ref y1c, overlaps))
                        continue;
                    // Bir ucu boşta çiroz yok.
                    if (!HasPoligonCirozEndBar(pts, pick[i], y0c, endTol) ||
                        !HasPoligonCirozEndBar(pts, pick[i], y1c, endTol))
                        continue;
                    // Aynı hizada etriye kolu varsa çiroz gereksiz.
                    if (PoligonEtriyeKoluCirozHizasinda(false, pick[i], y0c, y1c, etBoxes))
                        continue;
                    DrawKolonKesitCirozC(tr, btr, pick[i], y0c, y1c, cr, hook90, hook135,
                        leftLeg: pick[i] <= midX, hook135OnTop: i % 2 == 0);
                    if (acilimStems != null)
                        acilimStems.Add((CirozAcilimStemCm(Math.Abs(y1c - y0c)), govde));
                }
            }
            if (drawAlongX)
            {
                var pick = PickCirozBarCenters(ys, new List<double> { yLo, yHi }, aMax, tol);
                pick.Sort();
                for (int j = 0; j < pick.Count; j++)
                {
                    double x0c = xLo, x1c = xHi;
                    if (!TryClipPoligonCirozSpanAgainstOverlaps(false, pick[j], ref x0c, ref x1c, overlaps))
                        continue;
                    if (!HasPoligonCirozEndBar(pts, x0c, pick[j], endTol) ||
                        !HasPoligonCirozEndBar(pts, x1c, pick[j], endTol))
                        continue;
                    if (PoligonEtriyeKoluCirozHizasinda(true, pick[j], x0c, x1c, etBoxes))
                        continue;
                    DrawKolonKesitCirozCHorizontal(tr, btr, x0c, x1c, pick[j], cr, hook90, hook135,
                        bottomLeg: pick[j] <= midY, hook135OnRight: j % 2 == 0);
                    if (acilimStems != null)
                        acilimStems.Add((CirozAcilimStemCm(Math.Abs(x1c - x0c)), govde));
                }
            }
            if (!govde && KolonDuseySettings.EtkinCirozIz && string.IsNullOrEmpty(_kolonKesitLayerOverride))
                DrawPoligonCirozIzInBarBox(tr, btr, xLo, yLo, xHi, yHi, xs, ys, pts, hook135,
                    drawAlongX, drawAlongY, overlaps, etBoxes, aMax, tol, endTol);
        }

        /// <summary>
        /// Form «Açıkta kalan donatıya çiroz izi»: poligonun kolon formatı kutusunda köşe, etriye kolu
        /// veya çirozla tutulmayan, iki ucunda karşılıklı donatı bulunan düşeylere kesikli iz. Adede girmez.
        /// </summary>
        private void DrawPoligonCirozIzInBarBox(
            Transaction tr, BlockTableRecord btr,
            double xLo, double yLo, double xHi, double yHi,
            List<double> xs, List<double> ys,
            List<(double x, double y)> pts,
            double hook135, bool drawAlongX, bool drawAlongY,
            List<(double x0, double y0, double x1, double y1)> overlaps,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            double aMax, double tol, double endTol)
        {
            double cr = KolonKesitCirozRadiusCm;
            double hook90 = KolonKesitCirozHook90CizimCm;
            double midX = 0.5 * (xLo + xHi);
            double midY = 0.5 * (yLo + yHi);
            _donatiPlineIzLtScale = CirozIzHazirla(tr, btr);
            try
            {
                if (drawAlongY)
                {
                    var tut = PickCirozBarCenters(xs, new List<double> { xLo, xHi }, aMax, tol);
                    tut.Add(xLo);
                    tut.Add(xHi);
                    int izNo = 0;
                    foreach (double bx in xs)
                    {
                        if (tut.Any(h => Math.Abs(h - bx) < tol)) continue;
                        tut.Add(bx);
                        double y0c = yLo, y1c = yHi;
                        if (!TryClipPoligonCirozSpanAgainstOverlaps(true, bx, ref y0c, ref y1c, overlaps)) continue;
                        if (!HasPoligonCirozEndBar(pts, bx, y0c, endTol) || !HasPoligonCirozEndBar(pts, bx, y1c, endTol)) continue;
                        if (PoligonEtriyeKoluCirozHizasinda(false, bx, y0c, y1c, etBoxes)) continue;
                        DrawKolonKesitCirozC(tr, btr, bx, y0c, y1c, cr, hook90, hook135,
                            leftLeg: bx <= midX, hook135OnTop: izNo++ % 2 == 0, cirozLayer: LayerCirozIz);
                    }
                }
                if (drawAlongX)
                {
                    var tut = PickCirozBarCenters(ys, new List<double> { yLo, yHi }, aMax, tol);
                    tut.Add(yLo);
                    tut.Add(yHi);
                    int izNo = 0;
                    foreach (double by in ys)
                    {
                        if (tut.Any(h => Math.Abs(h - by) < tol)) continue;
                        tut.Add(by);
                        double x0c = xLo, x1c = xHi;
                        if (!TryClipPoligonCirozSpanAgainstOverlaps(false, by, ref x0c, ref x1c, overlaps)) continue;
                        if (!HasPoligonCirozEndBar(pts, x0c, by, endTol) || !HasPoligonCirozEndBar(pts, x1c, by, endTol)) continue;
                        if (PoligonEtriyeKoluCirozHizasinda(true, by, x0c, x1c, etBoxes)) continue;
                        DrawKolonKesitCirozCHorizontal(tr, btr, x0c, x1c, by, cr, hook90, hook135,
                            bottomLeg: by <= midY, hook135OnRight: izNo++ % 2 == 0, cirozLayer: LayerCirozIz);
                    }
                }
            }
            finally { _donatiPlineIzLtScale = 0.0; }
        }

        /// <summary>Gövde düşey konumları (uç etriye iç yüzleri arası, s ≤ 20 cm). Ara başlık delikleri atlanır.</summary>
        private void ForEachPoligonGovdeDuseyKonumOnKol(
            (Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi) k,
            List<(double x, double y)> pts,
            Action<double, double> onBar)
        {
            ForEachPoligonGovdeDuseyKonumOnKol(k, pts, 2.0, onBar, 20.0);
        }

        private void ForEachPoligonGovdeDuseyKonumOnKol(
            (Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi) k,
            List<(double x, double y)> pts,
            double minCc,
            Action<double, double> onBar,
            double sMax = 20.0)
        {
            if (onBar == null || k.e == null) return;
            if (minCc < 2.0) minCc = 2.0;
            if (sMax > PoligonGovdeSmaxTavanCm) sMax = PoligonGovdeSmaxTavanCm;
            if (sMax < minCc) sMax = minCc;
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            double barLo = pas + rad;
            var e = k.e;
            bool NearPts(double x, double y)
            {
                if (pts == null) return false;
                double m2 = minCc * minCc;
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < m2) return true;
                }
                return false;
            }
            // Ara başlık (orta T) aralıkları gövdeyi böler.
            var holes = CollectPoligonAraBaslikHolesForArm(e, k.longIsX);
            if (k.longIsX)
            {
                double yBot = e.MinY + barLo, yTop = e.MaxY - barLo;
                double innerL = e.MinX + k.luLo - k.ipLo - rad;
                double innerR = e.MaxX - k.luHi + k.ipHi + rad;
                PlacePoligonGovdeOnSegments(innerL, innerR, holes, sMax, (x) =>
                {
                    if (!NearPts(x, yBot)) onBar(x, yBot);
                    if (!NearPts(x, yTop)) onBar(x, yTop);
                });
            }
            else
            {
                double xL = e.MinX + barLo, xR = e.MaxX - barLo;
                double innerB = e.MinY + k.luLo - k.ipLo - rad;
                double innerT = e.MaxY - k.luHi + k.ipHi + rad;
                PlacePoligonGovdeOnSegments(innerB, innerT, holes, sMax, (y) =>
                {
                    if (!NearPts(xL, y)) onBar(xL, y);
                    if (!NearPts(xR, y)) onBar(xR, y);
                });
            }
        }

        private List<(double s0, double s1)> CollectPoligonAraBaslikHolesForArm(Envelope e, bool longIsX)
        {
            var holes = new List<(double s0, double s1)>();
            if (e == null || _poligonAraBaslikSpans == null) return holes;
            for (int i = 0; i < _poligonAraBaslikSpans.Count; i++)
            {
                var a = _poligonAraBaslikSpans[i];
                if (a.longIsX != longIsX || a.arm == null) continue;
                if (Math.Abs(a.arm.MinX - e.MinX) > 0.5 || Math.Abs(a.arm.MaxX - e.MaxX) > 0.5 ||
                    Math.Abs(a.arm.MinY - e.MinY) > 0.5 || Math.Abs(a.arm.MaxY - e.MaxY) > 0.5)
                    continue;
                holes.Add((a.s0, a.s1));
            }
            return holes;
        }

        private static void PlacePoligonGovdeOnSegments(
            double spanLo, double spanHi,
            List<(double s0, double s1)> holes,
            double sMax,
            Action<double> onPos)
        {
            if (onPos == null) return;
            if (!IsFiniteCoord(spanHi - spanLo) || spanHi <= spanLo + 0.01 || spanHi - spanLo > 5000.0)
                return;
            var segs = new List<(double a0, double a1)> { (spanLo, spanHi) };
            if (holes != null)
            {
                for (int h = 0; h < holes.Count; h++)
                {
                    double h0 = holes[h].s0, h1 = holes[h].s1;
                    if (h1 < h0) { double t = h0; h0 = h1; h1 = t; }
                    var next = new List<(double a0, double a1)>();
                    for (int s = 0; s < segs.Count; s++)
                    {
                        double a0 = segs[s].a0, a1 = segs[s].a1;
                        double ix0 = Math.Max(a0, h0), ix1 = Math.Min(a1, h1);
                        if (ix1 <= ix0 + 0.5)
                        {
                            next.Add((a0, a1));
                            continue;
                        }
                        if (ix0 - a0 > sMax + 0.01) next.Add((a0, ix0));
                        if (a1 - ix1 > sMax + 0.01) next.Add((ix1, a1));
                    }
                    segs = next;
                }
            }
            for (int s = 0; s < segs.Count; s++)
            {
                double a0 = segs[s].a0, a1 = segs[s].a1;
                double span = a1 - a0;
                if (span <= sMax + 0.01) continue;
                int n = CapGovdeYuzAdet(1, span, sMax + 0.01);
                var xs = PerdeKesitAraKonumlar(a0, a1, n);
                for (int j = 0; j < xs.Length; j++)
                    onPos(xs[j]);
            }
        }

        private int CountPoligonGovdeDusey(
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x, double y)> pts,
            double minCc = 2.0,
            double sMax = 20.0)
        {
            if (koller == null) return 0;
            int n = 0;
            for (int i = 0; i < koller.Count; i++)
                ForEachPoligonGovdeDuseyKonumOnKol(koller[i], pts, minCc, (x, y) => n++, sMax);
            return n;
        }

        /// <summary>
        /// Kesit As ≥ GPR As. Önce başlıklarda nMin (KR ρ); sonra As açığı için başlıklara
        /// en açık aralıklıdan (dengeli) takım ekle; yetmezse gövde aralığını sıkıştır.
        /// </summary>
        private double EnsurePoligonKesitAsEnAzGpr(
            List<(double x, double y)> pts,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x0, double y0, double x1, double y1)> rects,
            int floorIndex,
            int colNo,
            double sMinCc = 0)
        {
            double govdeSmax = PoligonGovdeSmaxTavanCm;
            if (pts == null || etBoxes == null || etBoxes.Count == 0) return govdeSmax;
            double gprAs = PoligonKesitHedefAs(floorIndex, colNo, out string donati);
            if (gprAs < 0.05) return govdeSmax;
            // As koruması denemesi: hedef en az seçenekler kapalı yerleşimin As'ı.
            if (_poligonAsEnAzCm2 > gprAs) gprAs = _poligonAsEnAzCm2;

            int ucDia = 14;
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out ucDia);
            ucDia = BaslikMinCapMm(ucDia); // TBDY: perde başlığı / kolon boyuna donatısı en az Ø14
            int gvDia = KolonDonatiTableDrawer.MinKolonKesitDuseyDonatiCapMm(donati);
            if (gvDia < 6) gvDia = 12;
            double aUc = Math.PI * ucDia * ucDia / 400.0;
            double aGv = Math.PI * gvDia * gvDia / 400.0;
            if (aUc < 0.05) aUc = 1.54;
            if (aGv < 0.05) aGv = 1.13;
            double minCcGv = sMinCc > 0.5 ? sMinCc : PoligonDonatiMerkezMinCm(gvDia);

            double KesitAs()
            {
                return pts.Count * aUc + CountPoligonGovdeDusey(koller, pts, minCcGv, govdeSmax) * aGv;
            }
            if (KesitAs() + 1e-6 >= gprAs) return govdeSmax;

            // ρ: Hcr / geçiş / normal — başlık Ag üzerinden nMin.
            double rho = 0.001;
            if (rects != null && rects.Count > 0)
            {
                double bestLw = 0, bestBw = 0;
                for (int ri = 0; ri < rects.Count; ri++)
                {
                    var r = rects[ri];
                    double w = Math.Abs(r.x1 - r.x0), h = Math.Abs(r.y1 - r.y0);
                    double lwR = Math.Max(w, h), bwR = Math.Min(w, h);
                    if (lwR >= bestLw)
                    {
                        bestLw = lwR;
                        bestBw = bwR;
                    }
                }
                if (bestLw > 1.0)
                    rho = ResolvePerdeBaslikRho(bestLw, bestBw, floorIndex, colNo);
            }
            else
            {
                bool hcr = KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                    _kolonDuseyGprHcr, _model?.Floors, floorIndex, colNo);
                rho = hcr ? 0.002 : 0.001;
            }
            double rad = KolonKesitEtriyeRadiusCm;

            int CountIn(double x0, double y0, double x1, double y1)
            {
                int n = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    if (pts[i].x >= x0 - 1.0 && pts[i].x <= x1 + 1.0 &&
                        pts[i].y >= y0 - 1.0 && pts[i].y <= y1 + 1.0)
                        n++;
                }
                return n;
            }

            var overlaps = new List<(double x0, double y0, double x1, double y1)>();
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 >= 2.0 && iy1 - iy0 >= 2.0)
                        overlaps.Add((ix0, iy0, ix1, iy1));
                }
            }

            bool TryAddToMostOpenBaslik(bool onlyBelowNmin)
            {
                int bestN = 0;
                double bestGap = -1.0;
                bool longIsX = false;
                double ba0 = 0, ba1 = 0, bc0 = 0, bc1 = 0;
                bool found = false;
                for (int i = 0; i < etBoxes.Count; i++)
                {
                    var b = etBoxes[i];
                    if (!b.hasInnerCut) continue;
                    if (onlyBelowNmin)
                    {
                        int nMin = PoligonBaslikNmin(b.x0, b.y0, b.x1, b.y1, rects, rho, aUc);
                        if (CountIn(b.x0, b.y0, b.x1, b.y1) >= nMin) continue;
                    }
                    double a0, a1, c0, c1;
                    if (!TryPoligonBaslikCiftSiraRange(b, overlaps, rad, out a0, out a1, out c0, out c1))
                        continue;
                    var st = CollectPoligonCiftSiraStations(pts, b.longIsX, a0, a1, c0, c1);
                    if (st.Count < 2) continue;
                    double span = a1 - a0;
                    if (sMinCc > 0.5 && span / st.Count < sMinCc - 1e-6) continue;
                    if (sMinCc > 0.5 && span / (st.Count + 1) < sMinCc - 1e-6) continue;
                    double gap = 0;
                    for (int s = 0; s < st.Count - 1; s++)
                        gap = Math.Max(gap, st[s + 1] - st[s]);
                    if (gap < Math.Max(4.0, sMinCc)) continue;
                    if (gap < bestGap - 1e-6) continue;
                    if (Math.Abs(gap - bestGap) < 1e-6 && st.Count >= bestN) continue;
                    bestGap = gap;
                    bestN = st.Count;
                    longIsX = b.longIsX;
                    ba0 = a0; ba1 = a1; bc0 = c0; bc1 = c1;
                    found = true;
                }
                if (!found) return false;
                int nBefore = pts.Count;
                EqualizePoligonCiftSira(pts, longIsX, ba0, ba1, bc0, bc1, bestN + 1);
                return pts.Count > nBefore;
            }

            int guard = 0;
            while (KesitAs() + 1e-6 < gprAs && guard++ < 80)
            {
                if (!TryAddToMostOpenBaslik(onlyBelowNmin: true))
                    break;
            }

            // nMin dolu olsa bile As açığı: en açık aralıklı başlığa dengeli ekle
            guard = 0;
            while (KesitAs() + 1e-6 < gprAs && guard++ < 80)
            {
                if (!TryAddToMostOpenBaslik(onlyBelowNmin: false))
                    break;
            }

            BalancePoligonBenzerBaslikAraliklari(etBoxes, pts, overlaps, rad, sMinCc);

            while (KesitAs() + 1e-6 < gprAs && govdeSmax > minCcGv + 0.5)
            {
                govdeSmax -= 1.0;
                if (govdeSmax < minCcGv) govdeSmax = minCcGv;
            }
            return govdeSmax;
        }

        /// <summary>
        /// Poligon kesit As hedefi: katın GPR As'ı (yoksa çizim özeti) ile aynı kesitli üst katların
        /// GPR As'ının büyüğü. Alt kat üst kattan az olamaz; hedef gereğin kendisi (fazlası değil).
        /// </summary>
        private double PoligonKesitHedefAs(int floorIndex, int colNo, out string donati)
        {
            donati = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati, out _);
            double gprAs = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(donati);
            if (gprAs < 0.05)
            {
                string donText = null;
                if (TryResolveKolonAltKatDuseyDonati(floorIndex, colNo, out _, out _, out _, out string drawOzet) &&
                    !string.IsNullOrWhiteSpace(drawOzet))
                    donText = drawOzet;
                else
                    donText = KolonDonatiTableDrawer.FormatKolonKesitDuseyDonatiOzet(donati);
                gprAs = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(donText);
            }
            PoligonUstKatGereksinim(floorIndex, colNo, out double ustGprAs, out _);
            if (ustGprAs > gprAs) gprAs = ustGprAs;
            return gprAs;
        }

        /// <summary>Kat#kolon → poligon kesitte çizilen toplam düşey adet (üst kat kuralı için).</summary>
        private readonly Dictionary<long, int> _poligonKatCizilenAdet = new Dictionary<long, int>();
        private readonly HashSet<long> _poligonKatAdetHesapta = new HashSet<long>();

        /// <summary>
        /// Aynı kesitli (KolonKatEbatAyni) üst katların en büyük GPR As'ı ve hemen üstteki katta
        /// çizilen düşey adedi (o da kendi üstünden az değil). Kesit değişince zincir kesilir.
        /// </summary>
        private void PoligonUstKatGereksinim(int floorIndex, int colNo, out double ustGprAs, out int ustAdet)
        {
            ustGprAs = 0.0;
            ustAdet = 0;
            if (_model?.Floors == null) return;
            var col = FindKolonByNo(colNo);
            if (col == null) return;
            bool ilk = true;
            for (int fiUp = floorIndex + 1; fiUp < _model.Floors.Count; fiUp++)
            {
                if (!HasColumnOnFloor(_model.Floors[fiUp], col)) break;
                if (!KolonKatEbatAyni(floorIndex, fiUp, colNo)) break;
                if (_kolonDuseyGpr != null &&
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                        _kolonDuseyGpr, _model.Floors, fiUp, colNo, out _, out string upDon, out _))
                {
                    double a = KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAlanCm2(upDon);
                    if (a > ustGprAs) ustGprAs = a;
                }
                if (ilk)
                {
                    ustAdet = PoligonKatCizilenAdet(fiUp, col);
                    ilk = false;
                }
            }
        }

        private int PoligonKatCizilenAdet(int floorIndex, ColumnAxisInfo col)
        {
            if (col == null || _model?.Floors == null || floorIndex < 0 || floorIndex >= _model.Floors.Count)
                return 0;
            long key = ((long)floorIndex << 32) | (uint)col.ColumnNo;
            if (_poligonKatCizilenAdet.TryGetValue(key, out int hit)) return hit;
            if (!_poligonKatAdetHesapta.Add(key)) return 0;
            var savedSpans = _poligonAraBaslikSpans;
            var savedEdges = _poligonAraBaslikPierceEdges;
            int n = 0;
            try
            {
                var gf = _ntsDrawFactory ?? NtsGeometryServices.Instance.CreateGeometryFactory();
                var poly = GetColumnPolygonForTable(_model.Floors[floorIndex], col, 0, 0, gf);
                if (poly != null && !poly.IsEmpty && Math.Abs(col.AngleDeg) > 1e-6)
                {
                    // Kesit çizimi gibi eksene hizalı say (açılı poligonda parça ayrımı için).
                    var c0 = poly.Centroid;
                    poly = AffineTransformation.RotationInstance(-col.AngleDeg * Math.PI / 180.0, c0.X, c0.Y).Transform(poly);
                }
                if (poly != null && !poly.IsEmpty && IsKolonKesitPoligonKesit(poly, poly.EnvelopeInternal))
                {
                    var rects = CollectKolonPoligonParcaDortgenleri(poly);
                    DrawPoligonKolonKesitEtriyeler(null, null, poly, rects, floorIndex, col.ColumnNo,
                        out _, out _, out int nUc, out int nGv, out _, out _, out _, out _, out _);
                    n = nUc + nGv;
                }
            }
            catch { n = 0; }
            finally
            {
                _poligonAraBaslikSpans = savedSpans;
                _poligonAraBaslikPierceEdges = savedEdges;
                _poligonKatAdetHesapta.Remove(key);
            }
            _poligonKatCizilenAdet[key] = n;
            return n;
        }

        /// <summary>
        /// Aynı uzunluk/kalınlıktaki başlık artıkları: istasyon sayısını gruptaki max'a çek
        /// (simetrik kollarda görünüş/kesit aynı aralık).
        /// </summary>
        private static void BalancePoligonBenzerBaslikAraliklari(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            List<(double x0, double y0, double x1, double y1)> overlaps,
            double rad,
            double sMinCc)
        {
            if (etBoxes == null || pts == null || etBoxes.Count < 2) return;
            var items = new List<(bool longIsX, int spanKey, int thickKey, double a0, double a1, double c0, double c1, int n)>();
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var b = etBoxes[i];
                if (!b.hasInnerCut) continue;
                double a0, a1, c0, c1;
                if (!TryPoligonBaslikCiftSiraRange(b, overlaps, rad, out a0, out a1, out c0, out c1))
                    continue;
                double span = a1 - a0;
                double thick = Math.Abs(c1 - c0);
                if (span < 4.0 || thick < 2.0) continue;
                var st = CollectPoligonCiftSiraStations(pts, b.longIsX, a0, a1, c0, c1);
                if (st.Count < 2) continue;
                int spanKey = (int)Math.Round(span / 5.0);
                int thickKey = (int)Math.Round(thick / 5.0);
                items.Add((b.longIsX, spanKey, thickKey, a0, a1, c0, c1, st.Count));
            }
            if (items.Count < 2) return;

            var groups = items
                .GroupBy(x => (x.longIsX, x.spanKey, x.thickKey))
                .Where(g => g.Count() >= 2);
            foreach (var g in groups)
            {
                int nTarget = g.Max(x => x.n);
                foreach (var it in g)
                {
                    if (it.n >= nTarget) continue;
                    double span = it.a1 - it.a0;
                    if (sMinCc > 0.5 && span / nTarget < sMinCc - 1e-6) continue;
                    EqualizePoligonCiftSira(pts, it.longIsX, it.a0, it.a1, it.c0, it.c1, nTarget);
                }
            }
        }

        private static void BalancePoligonBenzerBaslikAraliklariAfterEnsure(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            double sMinCc)
        {
            if (etBoxes == null || pts == null) return;
            double rad = KolonKesitEtriyeRadiusCm;
            var overlaps = new List<(double x0, double y0, double x1, double y1)>();
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 >= 2.0 && iy1 - iy0 >= 2.0)
                        overlaps.Add((ix0, iy0, ix1, iy1));
                }
            }
            BalancePoligonBenzerBaslikAraliklari(etBoxes, pts, overlaps, rad, sMinCc);
        }

        private static int PoligonBaslikNmin(
            double x0, double y0, double x1, double y1,
            List<(double x0, double y0, double x1, double y1)> rects,
            double rho, double aBar)
        {
            if (aBar < 0.05) aBar = 1.54;
            double ag = 0;
            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    var r = rects[i];
                    double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                    double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                    double ix0 = Math.Max(x0, rx0), ix1 = Math.Min(x1, rx1);
                    double iy0 = Math.Max(y0, ry0), iy1 = Math.Min(y1, ry1);
                    if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                    ag = Math.Max(ag, Math.Abs((rx1 - rx0) * (ry1 - ry0)));
                }
            }
            if (ag < 1.0) ag = Math.Max(1.0, Math.Abs((x1 - x0) * (y1 - y0)));
            int nMin = (int)Math.Ceiling(rho * ag / aBar - 1e-9);
            return nMin < 4 ? 4 : nMin;
        }

        /// <summary>Perde ucu kolon formatı dörtgenle örtüşüyorsa başlık ρ o dörtgende kolon kuralı ile atılır.</summary>
        private static bool PoligonUcOverlapsKolonFormat(
            Envelope e, bool longIsX, bool atMin, double luUse,
            List<(double x0, double y0, double x1, double y1)> rects)
        {
            if (e == null || rects == null || luUse < 4.0) return false;
            double ux0, uy0, ux1, uy1;
            if (longIsX)
            {
                uy0 = e.MinY;
                uy1 = e.MaxY;
                if (atMin) { ux0 = e.MinX; ux1 = e.MinX + luUse; }
                else { ux0 = e.MaxX - luUse; ux1 = e.MaxX; }
            }
            else
            {
                ux0 = e.MinX;
                ux1 = e.MaxX;
                if (atMin) { uy0 = e.MinY; uy1 = e.MinY + luUse; }
                else { uy0 = e.MaxY - luUse; uy1 = e.MaxY; }
            }
            double uA = Math.Max(1.0, (ux1 - ux0) * (uy1 - uy0));
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                double w = rx1 - rx0, h = ry1 - ry0;
                if (w < 8.0 || h < 8.0) continue;
                if (IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                double ix0 = Math.Max(ux0, rx0), ix1 = Math.Min(ux1, rx1);
                double iy0 = Math.Max(uy0, ry0), iy1 = Math.Min(uy1, ry1);
                if (ix1 - ix0 < 8.0 || iy1 - iy0 < 8.0) continue;
                double iA = (ix1 - ix0) * (iy1 - iy0);
                if (iA > 0.25 * uA || iA > 0.25 * w * h) return true;
            }
            return false;
        }

        /// <summary>Birleşimde T artığı; serbest uçta tüm başlık uzun yüzü.</summary>
        private static bool TryPoligonBaslikCiftSiraRange(
            (double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax) b,
            List<(double x0, double y0, double x1, double y1)> overlaps,
            double rad,
            out double a0, out double a1, out double c0, out double c1)
        {
            if (TryPoligonLeftoverRange(b, overlaps, rad, out a0, out a1, out c0, out c1))
                return true;
            a0 = a1 = c0 = c1 = 0;
            if (!b.hasInnerCut) return false;
            double x0 = b.x0 + rad, y0 = b.y0 + rad, x1 = b.x1 - rad, y1 = b.y1 - rad;
            a0 = b.longIsX ? x0 : y0;
            a1 = b.longIsX ? x1 : y1;
            c0 = b.longIsX ? y0 : x0;
            c1 = b.longIsX ? y1 : x1;
            return a1 - a0 >= 4.0;
        }

        private static List<double> CollectPoligonCiftSiraStations(
            List<(double x, double y)> pts,
            bool longIsX, double a0, double a1, double c0, double c1)
        {
            const double same = 2.0;
            var st = new List<double> { a0, a1 };
            if (pts != null)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    double x = pts[i].x, y = pts[i].y;
                    bool on = longIsX
                        ? (x >= a0 - same && x <= a1 + same && (Math.Abs(y - c0) <= 1.8 || Math.Abs(y - c1) <= 1.8))
                        : (y >= a0 - same && y <= a1 + same && (Math.Abs(x - c0) <= 1.8 || Math.Abs(x - c1) <= 1.8));
                    if (!on) continue;
                    double s = longIsX ? x : y;
                    bool dup = false;
                    for (int j = 0; j < st.Count; j++)
                    {
                        if (Math.Abs(st[j] - s) < same) { dup = true; break; }
                    }
                    if (!dup) st.Add(s);
                }
            }
            st.Sort();
            return st;
        }

        /// <summary>
        /// TBDY 2018 7.6.5.1: her uçta As / Ag ≥ 0.002 (kritik yükseklik / Hcr), normal katta ≥ 0.001.
        /// Ag = başlığın bağlı olduğu renkli dikdörtgenin brüt alanı (lw × bw), uç alanı değil.
        /// Çap = GPR poligon düşeyinin büyük φ. En az 4 çubuk.
        /// İki uzun yüz (poligon kenarı) + dış kısa uç. İç kısa = kesit görünüş, donatı yok.
        /// Birleşimde uzun kenara yalnız köşe; artığı Fill eşit aralıkla doldurur.
        /// </summary>
        private void PlacePoligonBaslikMinDuseyDonati(
            List<(double x, double y)> pts,
            Envelope e,
            int floorIndex, int colNo,
            double luUse, double innerPas, bool longIsX, bool atMin, double bw,
            bool outerIsJunction)
        {
            if (pts == null || e == null || luUse < 8.0) return;
            int diaMm = 14;
            string donati = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati, out _);
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out diaMm);
            diaMm = BaslikMinCapMm(diaMm); // TBDY: perde başlığı / kolon boyuna donatısı en az Ø14
            double rho = ResolvePerdeBaslikRho(e, floorIndex, colNo);
            double ag = Math.Max(1.0, Math.Abs(e.Width * e.Height));
            double aBar = Math.PI * diaMm * diaMm / 400.0;
            if (aBar < 0.05) aBar = 1.54;
            int nMin = (int)Math.Ceiling(rho * ag / aBar - 1e-9);
            if (nMin < 4) nMin = 4;

            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            double barLo = pas + rad;
            double longSpan = luUse - innerPas - pas - 2.0 * rad;
            double sKenar = bw - 2.0 * barLo;
            if (sKenar < 1.0) sKenar = 1.0;
            if (longSpan < 1.0) longSpan = 1.0;
            const double sMaxKenar = 20.0;
            double sMinKenar = PoligonDonatiMerkezMinCm(diaMm);
            int nLongUse = MinPoligonKenarDonatiAdet(longSpan, sMaxKenar);
            int nEndUse = MinPoligonKenarDonatiAdet(sKenar, sMaxKenar);
            int nLongMax = MaxPoligonKenarDonatiAdet(longSpan, sMinKenar);
            int nEndMax = MaxPoligonKenarDonatiAdet(sKenar, sMinKenar);
            if (nLongUse > nLongMax) nLongUse = nLongMax;
            if (nEndUse > nEndMax) nEndUse = nEndMax;
            // Form «Perde alnına donatı ekle»: serbest alında ara çubuk yoksa ortaya 1 adet (net 5 cm sağlanıyorsa).
            if (!outerIsJunction && nEndUse == 2 && nEndMax >= 3 && KolonDuseySettings.EtkinPerdeAlinDonati && !_poligonDigerSecenekKapali)
                nEndUse = 3;
            if (!outerIsJunction)
            {
                int OuterEndExtras() => Math.Max(0, nEndUse - 2);
                int NDrawn() => 2 * nLongUse + OuterEndExtras();
                while (NDrawn() < nMin)
                {
                    int need = nMin - NDrawn();
                    if (need == 1 && nEndUse <= 2 && nEndUse < nEndMax)
                        nEndUse++;
                    else if (nLongUse < nLongMax)
                        nLongUse++;
                    else if (nEndUse < nEndMax)
                        nEndUse++;
                    else
                        break;
                    if (nLongUse > 40) break;
                }
            }

            int nLongDraw = outerIsJunction ? 2 : nLongUse;
            if (longIsX)
            {
                double yBot = e.MinY + barLo, yTop = e.MaxY - barLo;
                double x0, x1;
                if (atMin)
                {
                    x0 = e.MinX + barLo;
                    x1 = e.MinX + luUse - innerPas - rad;
                }
                else
                {
                    x0 = e.MaxX - luUse + innerPas + rad;
                    x1 = e.MaxX - barLo;
                }
                if (x1 < x0 + 1.0) x1 = x0;
                var xs = PerdeKesitEsitKonumlar(x0, x1, nLongDraw);
                for (int i = 0; i < xs.Length; i++)
                {
                    pts.Add((xs[i], yTop));
                    pts.Add((xs[i], yBot));
                }
                CollectPerdeKesitUcKenarAralari(pts, atMin ? x0 : x1, yBot, yTop, nEndUse, alongY: true);
            }
            else
            {
                double xL = e.MinX + barLo, xR = e.MaxX - barLo;
                double y0, y1;
                if (atMin)
                {
                    y0 = e.MinY + barLo;
                    y1 = e.MinY + luUse - innerPas - rad;
                }
                else
                {
                    y0 = e.MaxY - luUse + innerPas + rad;
                    y1 = e.MaxY - barLo;
                }
                if (y1 < y0 + 1.0) y1 = y0;
                var ys = PerdeKesitEsitKonumlar(y0, y1, nLongDraw);
                for (int i = 0; i < ys.Length; i++)
                {
                    pts.Add((xL, ys[i]));
                    pts.Add((xR, ys[i]));
                }
                CollectPerdeKesitUcKenarAralari(pts, atMin ? y0 : y1, xL, xR, nEndUse, alongY: false);
            }
        }

        /// <summary>Her etriye köşesinde düşey donatı (iç kısa kesit görünüş köşeleri dahil).</summary>
        private static void PlacePoligonEtriyeKoseDonati(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts)
        {
            if (etBoxes == null || pts == null) return;
            const double same = 2.0;
            double rad = KolonKesitEtriyeRadiusCm;
            void EnsureCorner(double x, double y)
            {
                // Yalnız ≤2 cm kaymış köşeyi oturt; daha uzaktaki ara çubuğu köşeye çekme.
                int best = -1;
                double bestD = same * same;
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    double d2 = dx * dx + dy * dy;
                    if (d2 < bestD) { bestD = d2; best = i; }
                }
                if (best >= 0)
                    pts[best] = (x, y);
                else
                    pts.Add((x, y));
            }
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var b = etBoxes[i];
                double x0 = b.x0 + rad, y0 = b.y0 + rad, x1 = b.x1 - rad, y1 = b.y1 - rad;
                if (x1 - x0 < 2.0 || y1 - y0 < 2.0) continue;
                EnsureCorner(x0, y0);
                EnsureCorner(x1, y0);
                EnsureCorner(x1, y1);
                EnsureCorner(x0, y1);
            }
        }

        /// <summary>
        /// İki etriyenin örtüşme dikdörtgeni: dört köşe donatısı etriye pas+yarıçap hizasında.
        /// Kaymış çubuklar bu köşelere çekilir.
        /// </summary>
        private static void PlacePoligonEtriyeIcKesisimDonatisi(
            List<(double x, double y)> pts,
            List<(double x, double y)> overlapAnchors,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes)
        {
            if (pts == null || overlapAnchors == null || etBoxes == null || etBoxes.Count < 2) return;
            const double same = 2.0;
            double rad = KolonKesitEtriyeRadiusCm;
            bool NearPts(double x, double y)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < same * same) return true;
                }
                return false;
            }

            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 < 2.0 * rad + 2.0 || iy1 - iy0 < 2.0 * rad + 2.0) continue;
                    double cx = 0.5 * (ix0 + ix1), cy = 0.5 * (iy0 + iy1);
                    var corners = new[] { (ix0, iy0), (ix1, iy0), (ix1, iy1), (ix0, iy1) };
                    for (int k = 0; k < 4; k++)
                    {
                        double ox = corners[k].Item1, oy = corners[k].Item2;
                        double px = ox < cx ? ox + rad : ox - rad;
                        double py = oy < cy ? oy + rad : oy - rad;
                        overlapAnchors.Add((px, py));
                        const double snap = 4.0;
                        int best = -1;
                        double bestD = snap * snap;
                        for (int p = 0; p < pts.Count; p++)
                        {
                            double dx = pts[p].x - px, dy = pts[p].y - py;
                            double d2 = dx * dx + dy * dy;
                            if (d2 < bestD) { bestD = d2; best = p; }
                        }
                        if (best >= 0)
                            pts[best] = (px, py);
                        else if (!NearPts(px, py))
                            pts.Add((px, py));
                    }
                }
            }
        }

        private static void CollectPerdeKesitDuseyCiftSira(
            List<(double x, double y)> pts, double[] xs, double yBot, double yTop)
        {
            if (pts == null || xs == null) return;
            for (int i = 0; i < xs.Length; i++)
            {
                pts.Add((xs[i], yBot));
                pts.Add((xs[i], yTop));
            }
        }

        private static void CollectPerdeKesitDuseyCiftSiraY(
            List<(double x, double y)> pts, double xL, double xR, double[] ys)
        {
            if (pts == null || ys == null) return;
            for (int i = 0; i < ys.Length; i++)
            {
                pts.Add((xL, ys[i]));
                pts.Add((xR, ys[i]));
            }
        }

        private static void CollectPerdeKesitUcKenarAralari(
            List<(double x, double y)> pts,
            double fixedCoord, double a, double b, int nEnd, bool alongY)
        {
            if (pts == null || nEnd < 3) return;
            var ps = PerdeKesitEsitKonumlar(a, b, nEnd);
            for (int i = 1; i < ps.Length - 1; i++)
            {
                if (alongY) pts.Add((fixedCoord, ps[i]));
                else pts.Add((ps[i], fixedCoord));
            }
        }

        private static void DedupPoligonDonatiPts(List<(double x, double y)> pts, double same,
            Func<double, double, double> sameAt = null)
        {
            if (pts == null || pts.Count < 2) return;
            double s2 = same * same;
            var keep = new List<(double x, double y)>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                bool dup = false;
                if (sameAt != null) { double s = sameAt(pts[i].x, pts[i].y); s2 = s * s; }
                for (int j = 0; j < keep.Count; j++)
                {
                    double dx = keep[j].x - pts[i].x, dy = keep[j].y - pts[i].y;
                    if (dx * dx + dy * dy < s2) { dup = true; break; }
                }
                if (!dup) keep.Add(pts[i]);
            }
            pts.Clear();
            pts.AddRange(keep);
        }

        /// <summary>Kenar boyunca merkez aralığı maxCc'yi aşmayacak en az çubuk (köşeler dahil).</summary>
        private static int MinPoligonKenarDonatiAdet(double span, double maxCc)
        {
            if (span <= maxCc + 1e-6) return 2;
            int nSpaces = (int)Math.Ceiling(span / maxCc - 1e-9);
            if (nSpaces < 1) nSpaces = 1;
            return nSpaces + 1;
        }

        private static double PoligonDonatiMerkezMinCm(int diaMm)
        {
            double phi = Math.Max(6, diaMm) / 10.0;
            // Form «Net aralık sınırı» açıksa formdaki değer; kapalıysa eski sabit 5 cm.
            double net = KolonDuseySettings.NetAralikAktif && !_poligonNetSecenekKapali ? KolonDuseySettings.EtkinNetAralikCm : PoligonDonatiNetAralikMinCm;
            return net + phi;
        }

        /// <summary>
        /// Poligonun kolon formundaki segmenti: normal kolonla aynı kural — net aralık formda belirlendiyse o
        /// değer, belirlenmediyse 4 cm (perde kolları <see cref="PoligonDonatiMerkezMinCm"/> ile kalır).
        /// </summary>
        /// <summary>
        /// Perde başlığı / uç bölgesi ve poligonun kolon formu çubukları: TBDY 2018 gereği en az Ø14
        /// (GPR'de daha küçük çap yazsa da; gövde çapı GPR'deki gibi kalır).
        /// </summary>
        private static int BaslikMinCapMm(int diaMm) => diaMm < 14 ? 14 : diaMm;

        private static double PoligonKolonFormMerkezMinCm(int diaMm)
        {
            double phi = Math.Max(6, diaMm) / 10.0;
            double net = KolonDuseySettings.NetAralikAktif && !_poligonNetSecenekKapali ? KolonDuseySettings.EtkinNetAralikCm : 4.0;
            return net + phi;
        }

        /// <summary>Nokta poligonun kolon formundaki bir dörtgen segmentinin içindeyse onun en küçük merkez aralığı.</summary>
        private static Func<double, double, double> PoligonSegmentMinCcFn(
            List<(double x0, double y0, double x1, double y1)> rects, double sMinPerde, double sMinKolon)
        {
            var kol = new List<(double x0, double y0, double x1, double y1)>();
            if (rects != null && sMinKolon < sMinPerde - 1e-6)
            {
                foreach (var r in rects)
                {
                    double x0 = Math.Min(r.x0, r.x1), x1 = Math.Max(r.x0, r.x1), y0 = Math.Min(r.y0, r.y1), y1 = Math.Max(r.y0, r.y1);
                    double w = x1 - x0, h = y1 - y0;
                    if (w < 8.0 || h < 8.0 || IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                    kol.Add((x0, y0, x1, y1));
                }
            }
            return (x, y) =>
            {
                for (int i = 0; i < kol.Count; i++)
                    if (x >= kol[i].x0 - 0.5 && x <= kol[i].x1 + 0.5 && y >= kol[i].y0 - 0.5 && y <= kol[i].y1 + 0.5)
                        return sMinKolon;
                return sMinPerde;
            };
        }

        /// <summary>Net 5 cm için kenarda en fazla çubuk (köşeler dahil).</summary>
        private static int MaxPoligonKenarDonatiAdet(double span, double minCc)
        {
            if (minCc < 0.5) minCc = 0.5;
            if (span < minCc - 1e-6) return 2;
            int n = 1 + (int)Math.Floor(span / minCc + 1e-9);
            return n < 2 ? 2 : n;
        }

        /// <summary>
        /// İki etriyenin kapsadığı dikdörtgende kalan donatı merkezlerini 1.5 cm içeri alır; etriye dışına taşmaz.
        /// </summary>
        private static void ClampPoligonEtriyeKapsamaIciDonati(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts)
        {
            if (etBoxes == null || pts == null || etBoxes.Count < 2 || pts.Count == 0) return;
            double inset = KolonKesitEtriyeRadiusCm;
            double eps = Math.Max(KolonKesitDuseyDonatiRadiusCm, 0.8);
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 < 2.0 * inset + 2.0 || iy1 - iy0 < 2.0 * inset + 2.0) continue;
                    double xLo = ix0 + inset, xHi = ix1 - inset;
                    double yLo = iy0 + inset, yHi = iy1 - inset;
                    for (int k = 0; k < pts.Count; k++)
                    {
                        double x = pts[k].x, y = pts[k].y;
                        if (x < ix0 - eps || x > ix1 + eps || y < iy0 - eps || y > iy1 + eps)
                            continue;
                        if (x < xLo) x = xLo;
                        if (x > xHi) x = xHi;
                        if (y < yLo) y = yLo;
                        if (y > yHi) y = yHi;
                        pts[k] = (x, y);
                    }
                }
            }
        }

        /// <summary>
        /// İki uzun yüzde aynı istasyon (çift sıra), artığı eşit aralık. Kesit görünüş atlanır.
        /// </summary>
        private static void FillPoligonEtriyeKenarMaxAralik(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            List<(double x, double y)> overlapAnchors,
            double maxCc, double minCc = 2.0)
        {
            if (etBoxes == null || pts == null || etBoxes.Count == 0 || maxCc < 4.0) return;
            if (minCc < 2.0) minCc = 2.0;
            const double same = 2.0;
            double rad = KolonKesitEtriyeRadiusCm;
            DedupPoligonDonatiPts(pts, same);

            var overlaps = new List<(double x0, double y0, double x1, double y1)>();
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 >= 2.0 && iy1 - iy0 >= 2.0)
                        overlaps.Add((ix0, iy0, ix1, iy1));
                }
            }

            bool InsideOverlap(double x, double y)
            {
                for (int i = 0; i < overlaps.Count; i++)
                {
                    var o = overlaps[i];
                    if (x >= o.x0 - 0.5 && x <= o.x1 + 0.5 && y >= o.y0 - 0.5 && y <= o.y1 + 0.5)
                        return true;
                }
                return false;
            }

            bool NearPts(double x, double y)
            {
                double m2 = minCc * minCc;
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < m2) return true;
                }
                return false;
            }

            bool TryOnEdge(double ax, double ay, double ux, double uy, double len, double x, double y, out double t)
            {
                t = 0;
                double vx = x - ax, vy = y - ay;
                t = vx * ux + vy * uy;
                if (t < -same || t > len + same) return false;
                double px = ax + t * ux, py = ay + t * uy;
                double ox = x - px, oy = y - py;
                return ox * ox + oy * oy <= 1.8 * 1.8;
            }

            bool IsOverlapAnchor(double x, double y)
            {
                if (overlapAnchors == null) return false;
                for (int i = 0; i < overlapAnchors.Count; i++)
                {
                    double dx = overlapAnchors[i].x - x, dy = overlapAnchors[i].y - y;
                    if (dx * dx + dy * dy < same * same) return true;
                }
                return false;
            }

            void FillEdge(double ax, double ay, double bx, double by)
            {
                double lx = bx - ax, ly = by - ay;
                double len = Math.Sqrt(lx * lx + ly * ly);
                if (len < 4.0) return;
                double ux = lx / len, uy = ly / len;

                bool hasOv = false;
                if (overlapAnchors != null)
                {
                    for (int i = 0; i < overlapAnchors.Count; i++)
                    {
                        double tOv;
                        if (!TryOnEdge(ax, ay, ux, uy, len, overlapAnchors[i].x, overlapAnchors[i].y, out tOv))
                            continue;
                        if (tOv > same && tOv < len - same) { hasOv = true; break; }
                    }
                }

                if (hasOv)
                {
                    for (int i = pts.Count - 1; i >= 0; i--)
                    {
                        double t;
                        if (!TryOnEdge(ax, ay, ux, uy, len, pts[i].x, pts[i].y, out t)) continue;
                        if (t <= same || t >= len - same) continue;
                        if (InsideOverlap(pts[i].x, pts[i].y)) continue;
                        if (IsOverlapAnchor(pts[i].x, pts[i].y)) continue;
                        pts.RemoveAt(i);
                    }
                }

                var along = new List<(double t, double x, double y)>();
                void AddAlong(double t, double x, double y)
                {
                    for (int i = 0; i < along.Count; i++)
                    {
                        if (Math.Abs(along[i].t - t) < same) return;
                    }
                    along.Add((t, x, y));
                }
                AddAlong(0, ax, ay);
                AddAlong(len, bx, by);
                for (int i = 0; i < pts.Count; i++)
                {
                    double t;
                    if (TryOnEdge(ax, ay, ux, uy, len, pts[i].x, pts[i].y, out t))
                        AddAlong(t, pts[i].x, pts[i].y);
                }
                if (overlapAnchors != null)
                {
                    for (int i = 0; i < overlapAnchors.Count; i++)
                    {
                        double t;
                        if (TryOnEdge(ax, ay, ux, uy, len, overlapAnchors[i].x, overlapAnchors[i].y, out t))
                            AddAlong(t, overlapAnchors[i].x, overlapAnchors[i].y);
                    }
                }
                along.Sort((p, q) => p.t.CompareTo(q.t));
                var add = new List<(double x, double y)>();
                for (int i = 0; i < along.Count - 1; i++)
                {
                    double L = along[i + 1].t - along[i].t;
                    if (L <= maxCc + 1e-6) continue;
                    double tm = 0.5 * (along[i].t + along[i + 1].t);
                    if (InsideOverlap(ax + tm * ux, ay + tm * uy)) continue;
                    int nSpaces = (int)Math.Ceiling(L / maxCc - 1e-9);
                    if (nSpaces < 2) nSpaces = 2;
                    double s = L / nSpaces;
                    if (s < minCc - 1e-6) continue;
                    for (int n = 1; n < nSpaces; n++)
                    {
                        double t = along[i].t + n * s;
                        double x = ax + t * ux, y = ay + t * uy;
                        if (InsideOverlap(x, y)) continue;
                        if (!NearPts(x, y)) add.Add((x, y));
                    }
                }
                pts.AddRange(add);
            }

            void FillLongPair(bool longIsX, double x0, double y0, double x1, double y1)
            {
                double a0 = longIsX ? x0 : y0;
                double a1 = longIsX ? x1 : y1;
                double c0 = longIsX ? y0 : x0;
                double c1 = longIsX ? y1 : x1;
                if (a1 - a0 < 4.0) return;

                bool OnLongFace(double x, double y)
                {
                    if (longIsX)
                        return x >= x0 - same && x <= x1 + same &&
                               (Math.Abs(y - y0) <= 1.8 || Math.Abs(y - y1) <= 1.8);
                    return y >= y0 - same && y <= y1 + same &&
                           (Math.Abs(x - x0) <= 1.8 || Math.Abs(x - x1) <= 1.8);
                }

                bool LongInOverlap(double s)
                {
                    for (int i = 0; i < overlaps.Count; i++)
                    {
                        var o = overlaps[i];
                        if (longIsX)
                        {
                            if (s >= o.x0 - 0.5 && s <= o.x1 + 0.5) return true;
                        }
                        else if (s >= o.y0 - 0.5 && s <= o.y1 + 0.5) return true;
                    }
                    return false;
                }

                var stations = new List<double>();
                void AddS(double s)
                {
                    if (s < a0 - same || s > a1 + same) return;
                    if (s < a0) s = a0;
                    if (s > a1) s = a1;
                    for (int i = 0; i < stations.Count; i++)
                    {
                        if (Math.Abs(stations[i] - s) < same) return;
                    }
                    stations.Add(s);
                }
                AddS(a0);
                AddS(a1);
                bool hasOvA = false;
                if (overlapAnchors != null)
                {
                    for (int i = 0; i < overlapAnchors.Count; i++)
                    {
                        double ax = overlapAnchors[i].x, ay = overlapAnchors[i].y;
                        if (ax < x0 - same || ax > x1 + same || ay < y0 - same || ay > y1 + same)
                            continue;
                        hasOvA = true;
                        AddS(longIsX ? ax : ay);
                    }
                }
                if (hasOvA)
                {
                    for (int i = pts.Count - 1; i >= 0; i--)
                    {
                        if (!OnLongFace(pts[i].x, pts[i].y)) continue;
                        double s = longIsX ? pts[i].x : pts[i].y;
                        if (Math.Abs(s - a0) < same || Math.Abs(s - a1) < same) continue;
                        if (IsOverlapAnchor(pts[i].x, pts[i].y)) continue;
                        pts.RemoveAt(i);
                    }
                }
                else
                {
                    for (int i = 0; i < pts.Count; i++)
                    {
                        if (!OnLongFace(pts[i].x, pts[i].y)) continue;
                        AddS(longIsX ? pts[i].x : pts[i].y);
                    }
                }
                stations.Sort();

                var extra = new List<double>();
                for (int i = 0; i < stations.Count - 1; i++)
                {
                    double L = stations[i + 1] - stations[i];
                    if (L <= maxCc + 1e-6) continue;
                    double mid = 0.5 * (stations[i] + stations[i + 1]);
                    if (LongInOverlap(mid)) continue;
                    int nSpaces = (int)Math.Ceiling(L / maxCc - 1e-9);
                    if (nSpaces < 2) nSpaces = 2;
                    double sp = L / nSpaces;
                    if (sp < minCc - 1e-6) continue;
                    for (int n = 1; n < nSpaces; n++)
                        extra.Add(stations[i] + n * sp);
                }

                void PlacePair(double s)
                {
                    double xa, ya, xb, yb;
                    if (longIsX)
                    {
                        xa = s; ya = c0; xb = s; yb = c1;
                    }
                    else
                    {
                        xa = c0; ya = s; xb = c1; yb = s;
                    }
                    if (!NearPts(xa, ya)) pts.Add((xa, ya));
                    if (!NearPts(xb, yb)) pts.Add((xb, yb));
                }

                for (int i = 0; i < extra.Count; i++)
                    PlacePair(extra[i]);
                PlacePair(a0);
                PlacePair(a1);
                if (overlapAnchors != null)
                {
                    for (int i = 0; i < overlapAnchors.Count; i++)
                    {
                        double ax = overlapAnchors[i].x, ay = overlapAnchors[i].y;
                        if (ax < x0 - same || ax > x1 + same || ay < y0 - same || ay > y1 + same)
                            continue;
                        PlacePair(longIsX ? ax : ay);
                    }
                }
            }

            for (int i = 0; i < etBoxes.Count; i++)
            {
                var b = etBoxes[i];
                if (!b.hasInnerCut) continue;
                double x0 = b.x0 + rad, y0 = b.y0 + rad, x1 = b.x1 - rad, y1 = b.y1 - rad;
                if (x1 - x0 < 4.0 || y1 - y0 < 4.0) continue;
                FillLongPair(b.longIsX, x0, y0, x1, y1);
                if (b.longIsX)
                {
                    if (!PoligonEtriyeKenarKesitGorunus(b.longIsX, b.hasInnerCut, b.innerIsMax, true, false))
                        FillEdge(x0, y0, x0, y1);
                    if (!PoligonEtriyeKenarKesitGorunus(b.longIsX, b.hasInnerCut, b.innerIsMax, true, true))
                        FillEdge(x1, y0, x1, y1);
                }
                else
                {
                    if (!PoligonEtriyeKenarKesitGorunus(b.longIsX, b.hasInnerCut, b.innerIsMax, false, false))
                        FillEdge(x0, y0, x1, y0);
                    if (!PoligonEtriyeKenarKesitGorunus(b.longIsX, b.hasInnerCut, b.innerIsMax, false, true))
                        FillEdge(x0, y1, x1, y1);
                }
            }

            FillPoligonOverlapDisYuzey(etBoxes, pts, overlaps, maxCc, minCc);
        }

        /// <summary>
        /// İç kısa kenar = kesit görünüş (duvar gövdesine bakan lu kesiti). Uzun yüzler poligon kenarıdır.
        /// </summary>
        private static bool PoligonEtriyeKenarKesitGorunus(
            bool longIsX, bool hasInnerCut, bool innerIsMax,
            bool edgeIsVertical, bool edgeIsMaxSide)
        {
            if (!hasInnerCut) return false;
            bool edgeIsShort = longIsX ? edgeIsVertical : !edgeIsVertical;
            if (!edgeIsShort) return false;
            return innerIsMax == edgeIsMaxSide;
        }

        /// <summary>
        /// Örtüşme dikdörtgeninin dışa bakan kenarı: mevcut donatı aralığı &gt; 20 cm ise eşit aralıkla donatı.
        /// </summary>
        private static void FillPoligonOverlapDisYuzey(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            List<(double x0, double y0, double x1, double y1)> overlaps,
            double maxCc, double minCc = 2.0)
        {
            if (etBoxes == null || pts == null || overlaps == null || overlaps.Count == 0) return;
            if (minCc < 2.0) minCc = 2.0;
            const double same = 2.0;
            double rad = KolonKesitEtriyeRadiusCm;

            bool InBox(double x, double y)
            {
                for (int i = 0; i < etBoxes.Count; i++)
                {
                    var b = etBoxes[i];
                    if (x >= b.x0 - 0.2 && x <= b.x1 + 0.2 && y >= b.y0 - 0.2 && y <= b.y1 + 0.2)
                        return true;
                }
                return false;
            }

            bool NearPts(double x, double y)
            {
                double m2 = minCc * minCc;
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < m2) return true;
                }
                return false;
            }

            void FillIfGap(double ax, double ay, double bx, double by)
            {
                double lx = bx - ax, ly = by - ay;
                double len = Math.Sqrt(lx * lx + ly * ly);
                if (len <= maxCc + 1e-6) return;
                double ux = lx / len, uy = ly / len;
                var along = new List<double> { 0, len };
                for (int i = 0; i < pts.Count; i++)
                {
                    double vx = pts[i].x - ax, vy = pts[i].y - ay;
                    double t = vx * ux + vy * uy;
                    if (t < -same || t > len + same) continue;
                    double px = ax + t * ux, py = ay + t * uy;
                    double ox = pts[i].x - px, oy = pts[i].y - py;
                    if (ox * ox + oy * oy > 1.8 * 1.8) continue;
                    bool dup = false;
                    for (int j = 0; j < along.Count; j++)
                    {
                        if (Math.Abs(along[j] - t) < same) { dup = true; break; }
                    }
                    if (!dup) along.Add(t);
                }
                along.Sort();
                for (int i = 0; i < along.Count - 1; i++)
                {
                    double L = along[i + 1] - along[i];
                    if (L <= maxCc + 1e-6) continue;
                    int nSpaces = (int)Math.Ceiling(L / maxCc - 1e-9);
                    if (nSpaces < 2) nSpaces = 2;
                    double s = L / nSpaces;
                    if (s < minCc - 1e-6) continue;
                    for (int n = 1; n < nSpaces; n++)
                    {
                        double t = along[i] + n * s;
                        double x = ax + t * ux, y = ay + t * uy;
                        if (!NearPts(x, y)) pts.Add((x, y));
                    }
                }
            }

            for (int i = 0; i < overlaps.Count; i++)
            {
                var o = overlaps[i];
                double mx = 0.5 * (o.x0 + o.x1), my = 0.5 * (o.y0 + o.y1);
                double x0 = o.x0 + rad, y0 = o.y0 + rad, x1 = o.x1 - rad, y1 = o.y1 - rad;
                if (x1 - x0 < 4.0 || y1 - y0 < 4.0) continue;
                if (!InBox(mx, o.y1 + 2.0)) FillIfGap(x0, y1, x1, y1);
                if (!InBox(mx, o.y0 - 2.0)) FillIfGap(x1, y0, x0, y0);
                if (!InBox(o.x1 + 2.0, my)) FillIfGap(x1, y0, x1, y1);
                if (!InBox(o.x0 - 2.0, my)) FillIfGap(x0, y1, x0, y0);
            }
        }

        private static bool TryPoligonLeftoverRange(
            (double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax) b,
            List<(double x0, double y0, double x1, double y1)> overlaps,
            double rad,
            out double a0, out double a1, out double c0, out double c1)
        {
            a0 = a1 = c0 = c1 = 0;
            if (!b.hasInnerCut || overlaps == null) return false;
            double x0 = b.x0 + rad, y0 = b.y0 + rad, x1 = b.x1 - rad, y1 = b.y1 - rad;
            bool longIsX = b.longIsX;
            double aLo = longIsX ? x0 : y0;
            double aHi = longIsX ? x1 : y1;
            c0 = longIsX ? y0 : x0;
            c1 = longIsX ? y1 : x1;
            bool found = false;
            double ovLo = aHi, ovHi = aLo;
            for (int i = 0; i < overlaps.Count; i++)
            {
                var o = overlaps[i];
                double ix0 = Math.Max(b.x0, o.x0), ix1 = Math.Min(b.x1, o.x1);
                double iy0 = Math.Max(b.y0, o.y0), iy1 = Math.Min(b.y1, o.y1);
                if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                found = true;
                if (longIsX)
                {
                    ovLo = Math.Min(ovLo, ix0);
                    ovHi = Math.Max(ovHi, ix1);
                }
                else
                {
                    ovLo = Math.Min(ovLo, iy0);
                    ovHi = Math.Max(ovHi, iy1);
                }
            }
            if (!found) return false;
            if (b.innerIsMax)
            {
                a0 = ovHi - rad;
                a1 = aHi;
            }
            else
            {
                a0 = aLo;
                a1 = ovLo + rad;
            }
            if (a0 > a1) { double t = a0; a0 = a1; a1 = t; }
            return a1 - a0 >= 4.0;
        }

        private static int CountPoligonCiftSiraStations(
            List<(double x, double y)> pts,
            bool longIsX, double a0, double a1, double c0, double c1)
        {
            if (pts == null) return 0;
            const double same = 2.0;
            var st = new List<double>();
            for (int i = 0; i < pts.Count; i++)
            {
                double x = pts[i].x, y = pts[i].y;
                bool on = longIsX
                    ? (x >= a0 - same && x <= a1 + same && (Math.Abs(y - c0) <= 1.8 || Math.Abs(y - c1) <= 1.8))
                    : (y >= a0 - same && y <= a1 + same && (Math.Abs(x - c0) <= 1.8 || Math.Abs(x - c1) <= 1.8));
                if (!on) continue;
                double s = longIsX ? x : y;
                bool dup = false;
                for (int j = 0; j < st.Count; j++)
                {
                    if (Math.Abs(st[j] - s) < same) { dup = true; break; }
                }
                if (!dup) st.Add(s);
            }
            return st.Count;
        }

        private static void EqualizePoligonCiftSira(
            List<(double x, double y)> pts,
            bool longIsX, double a0, double a1, double c0, double c1, int n)
        {
            if (pts == null || n < 2) return;
            const double same = 2.0;
            for (int i = pts.Count - 1; i >= 0; i--)
            {
                double x = pts[i].x, y = pts[i].y;
                bool on = longIsX
                    ? (x >= a0 - same && x <= a1 + same && (Math.Abs(y - c0) <= 1.8 || Math.Abs(y - c1) <= 1.8))
                    : (y >= a0 - same && y <= a1 + same && (Math.Abs(x - c0) <= 1.8 || Math.Abs(x - c1) <= 1.8));
                if (!on) continue;
                double s = longIsX ? x : y;
                if (Math.Abs(s - a0) < same || Math.Abs(s - a1) < same) continue;
                pts.RemoveAt(i);
            }
            var ps = PerdeKesitEsitKonumlar(a0, a1, n);
            bool Near(double x, double y)
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < same * same) return true;
                }
                return false;
            }
            for (int i = 0; i < ps.Length; i++)
            {
                double s = ps[i];
                double xa, ya, xb, yb;
                if (longIsX) { xa = s; ya = c0; xb = s; yb = c1; }
                else { xa = c0; ya = s; xb = c1; yb = s; }
                if (!Near(xa, ya)) pts.Add((xa, ya));
                if (!Near(xb, yb)) pts.Add((xb, yb));
            }
        }

        /// <summary>Köşe başlıkta toplam As; iki kol ayrı ayrı değil. Eksik çubuk uzun yüzde / dış uçta.</summary>
        private void EnsurePoligonKoseBaslikAdet(
            List<(double x, double y)> pts,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x0, double y0, double x1, double y1)> rects,
            int floorIndex,
            int colNo,
            double sMinCc = 0)
        {
            if (pts == null || etBoxes == null || etBoxes.Count < 2) return;
            int diaMm = 14;
            string donati = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati, out _);
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out diaMm);
            diaMm = BaslikMinCapMm(diaMm); // TBDY: perde başlığı / kolon boyuna donatısı en az Ø14
            double rho = 0.001;
            if (rects != null && rects.Count > 0)
            {
                double bestLw = 0, bestBw = 0;
                for (int ri = 0; ri < rects.Count; ri++)
                {
                    var r = rects[ri];
                    double w = Math.Abs(r.x1 - r.x0), h = Math.Abs(r.y1 - r.y0);
                    double lwR = Math.Max(w, h), bwR = Math.Min(w, h);
                    if (lwR >= bestLw) { bestLw = lwR; bestBw = bwR; }
                }
                if (bestLw > 1.0)
                    rho = ResolvePerdeBaslikRho(bestLw, bestBw, floorIndex, colNo);
            }
            else if (KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                    _kolonDuseyGprHcr, _model?.Floors, floorIndex, colNo))
                rho = 0.002;
            double aBar = Math.PI * diaMm * diaMm / 400.0;
            if (aBar < 0.05) aBar = 1.54;
            double rad = KolonKesitEtriyeRadiusCm;

            int CountIn(double x0, double y0, double x1, double y1)
            {
                int n = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    if (pts[i].x >= x0 - 1.0 && pts[i].x <= x1 + 1.0 &&
                        pts[i].y >= y0 - 1.0 && pts[i].y <= y1 + 1.0)
                        n++;
                }
                return n;
            }

            double MaxAg(double x0, double y0, double x1, double y1)
            {
                double best = 0;
                if (rects == null) return Math.Max(1.0, (x1 - x0) * (y1 - y0));
                for (int i = 0; i < rects.Count; i++)
                {
                    var r = rects[i];
                    double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                    double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                    double ix0 = Math.Max(x0, rx0), ix1 = Math.Min(x1, rx1);
                    double iy0 = Math.Max(y0, ry0), iy1 = Math.Min(y1, ry1);
                    if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                    best = Math.Max(best, Math.Abs((rx1 - rx0) * (ry1 - ry0)));
                }
                return best > 1.0 ? best : Math.Max(1.0, (x1 - x0) * (y1 - y0));
            }

            var overlaps = new List<(double x0, double y0, double x1, double y1)>();
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 >= 2.0 && iy1 - iy0 >= 2.0)
                        overlaps.Add((ix0, iy0, ix1, iy1));
                }
            }

            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                    if (!a.hasInnerCut || !b.hasInnerCut) continue;
                    double ux0 = Math.Min(a.x0, b.x0), ux1 = Math.Max(a.x1, b.x1);
                    double uy0 = Math.Min(a.y0, b.y0), uy1 = Math.Max(a.y1, b.y1);
                    double ag = MaxAg(ux0, uy0, ux1, uy1);
                    int nMin = (int)Math.Ceiling(rho * ag / aBar - 1e-9);
                    if (nMin < 4) nMin = 4;
                    var boxes = new[] { a, b };
                    int guard = 0;
                    while (CountIn(ux0, uy0, ux1, uy1) < nMin && guard++ < 30)
                    {
                        int bestK = -1;
                        int bestN = 0;
                        double bestGap = -1.0;
                        double bestSpan = 0;
                        double ba0 = 0, ba1 = 0, bc0 = 0, bc1 = 0;
                        for (int k = 0; k < 2; k++)
                        {
                            double a0, a1, c0, c1;
                            if (!TryPoligonLeftoverRange(boxes[k], overlaps, rad, out a0, out a1, out c0, out c1))
                                continue;
                            double span = a1 - a0;
                            if (span < 4.0) continue;
                            var stList = CollectPoligonCiftSiraStations(pts, boxes[k].longIsX, a0, a1, c0, c1);
                            int nNow = stList.Count;
                            if (nNow < 2) nNow = 2;
                            if (sMinCc > 0.5 && span / nNow < sMinCc - 1e-6) continue;
                            // Bir istasyon daha (takım = çift sıra) sMin'i bozmasın
                            if (sMinCc > 0.5 && span / (nNow + 1) < sMinCc - 1e-6) continue;
                            double gap = 0;
                            if (stList.Count >= 2)
                            {
                                for (int s = 0; s < stList.Count - 1; s++)
                                    gap = Math.Max(gap, stList[s + 1] - stList[s]);
                            }
                            else
                                gap = span;
                            // En açık aralıklı artığa ekle; eşitse daha uzun / daha az istasyonlu tercih
                            if (gap < bestGap - 1e-6) continue;
                            if (Math.Abs(gap - bestGap) < 1e-6)
                            {
                                if (nNow > bestN) continue;
                                if (nNow == bestN && span <= bestSpan) continue;
                            }
                            bestGap = gap;
                            bestSpan = span;
                            bestK = k;
                            bestN = nNow;
                            ba0 = a0; ba1 = a1; bc0 = c0; bc1 = c1;
                        }
                        if (bestK < 0) break;
                        EqualizePoligonCiftSira(pts, boxes[bestK].longIsX, ba0, ba1, bc0, bc1, bestN + 1);
                    }
                }
            }
        }

        /// <summary>
        /// Kol ucunda başka dikdörtgenle örtüşme kalınlığı (birleşim). Yoksa 0.
        /// </summary>
        private static double PoligonKolBirlestirmeKalinlikCm(
            double x0, double y0, double x1, double y1,
            List<(double x0, double y0, double x1, double y1)> rects,
            bool longIsX, bool atMin)
        {
            if (rects == null || rects.Count == 0) return 0;
            double sx0 = Math.Min(x0, x1), sx1 = Math.Max(x0, x1);
            double sy0 = Math.Min(y0, y1), sy1 = Math.Max(y0, y1);
            double best = 0;
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double ox0 = Math.Min(r.x0, r.x1), ox1 = Math.Max(r.x0, r.x1);
                double oy0 = Math.Min(r.y0, r.y1), oy1 = Math.Max(r.y0, r.y1);
                if (Math.Abs(ox0 - sx0) < 0.4 && Math.Abs(ox1 - sx1) < 0.4 &&
                    Math.Abs(oy0 - sy0) < 0.4 && Math.Abs(oy1 - sy1) < 0.4)
                    continue;
                double ix0 = Math.Max(sx0, ox0), ix1 = Math.Min(sx1, ox1);
                double iy0 = Math.Max(sy0, oy0), iy1 = Math.Min(sy1, oy1);
                if (ix1 - ix0 < 2.0 || iy1 - iy0 < 2.0) continue;
                if (longIsX)
                {
                    if (atMin)
                    {
                        if (ix0 > sx0 + 4.0) continue;
                        best = Math.Max(best, ix1 - sx0);
                    }
                    else
                    {
                        if (ix1 < sx1 - 4.0) continue;
                        best = Math.Max(best, sx1 - ix0);
                    }
                }
                else
                {
                    if (atMin)
                    {
                        if (iy0 > sy0 + 4.0) continue;
                        best = Math.Max(best, iy1 - sy0);
                    }
                    else
                    {
                        if (iy1 < sy1 - 4.0) continue;
                        best = Math.Max(best, sy1 - iy0);
                    }
                }
            }
            return best;
        }

        /// <summary>Poligon kolon kolu: yalnız 1. (dış) etriye. İç etriye / çiroz / düşey yok.</summary>
        private void DrawPoligonKolonBirinciEtriye(
            Transaction tr, BlockTableRecord btr, Envelope e, int floorIndex, int colNo,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes)
        {
            if (e == null) return;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            double rad = KolonKesitEtriyeRadiusCm;
            double hook = TbdY2018EtriyeHookExtCm(diaMm);
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return;
            if (tr != null && btr != null)
                AppendKolonKesitEtriyePline(tr, btr, x0, y0, x1, y1, rad, hook);
            if (etBoxes != null)
                etBoxes.Add((x0, y0, x1, y1, e.Width >= e.Height, false, false));
        }

        /// <summary>
        /// Poligon içindeki kolon formatı dörtgen: Ag üzerinden As/Ag ≥ 0.01, GPR büyük φ.
        /// Yerleşim kolon kesiti: 4 köşe + kenar (aralık ≤ 20 cm).
        /// </summary>
        private void PlacePoligonKolonFormatDuseyDonati(
            List<(double x0, double y0, double x1, double y1)> rects,
            List<(double x, double y)> pts,
            int floorIndex, int colNo, double sMinCc = 0,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes = null)
        {
            if (pts == null || rects == null) return;
            int diaMm = 14;
            string donati = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati, out _);
            KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out diaMm);
            diaMm = BaslikMinCapMm(diaMm); // TBDY: perde başlığı / kolon boyuna donatısı en az Ø14
            double aBar = Math.PI * diaMm * diaMm / 400.0;
            if (aBar < 0.05) aBar = 1.54;
            const double rho = 0.01;
            const double maxCc = 20.0;
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            double minCc = sMinCc > 0.5 ? sMinCc : PoligonDonatiMerkezMinCm(diaMm);

            bool NearPts(double x, double y)
            {
                double m2 = minCc * minCc;
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < m2) return true;
                }
                return false;
            }

            var overlaps = CollectPoligonEtriyeOverlaps(etBoxes);
            bool SkipInOverlap(double x, double y)
            {
                if (overlaps == null || overlaps.Count == 0) return false;
                for (int i = 0; i < overlaps.Count; i++)
                {
                    var o = overlaps[i];
                    if (x < o.x0 - 0.5 || x > o.x1 + 0.5 || y < o.y0 - 0.5 || y > o.y1 + 0.5)
                        continue;
                    double ox0 = o.x0 + rad, oy0 = o.y0 + rad, ox1 = o.x1 - rad, oy1 = o.y1 - rad;
                    if ((Math.Abs(x - ox0) < 2.0 && Math.Abs(y - oy0) < 2.0) ||
                        (Math.Abs(x - ox1) < 2.0 && Math.Abs(y - oy0) < 2.0) ||
                        (Math.Abs(x - ox1) < 2.0 && Math.Abs(y - oy1) < 2.0) ||
                        (Math.Abs(x - ox0) < 2.0 && Math.Abs(y - oy1) < 2.0))
                        return false;
                    return true;
                }
                return false;
            }

            void AddPt(double x, double y)
            {
                if (SkipInOverlap(x, y)) return;
                if (!NearPts(x, y)) pts.Add((x, y));
            }

            void AddEdge(Point2d a, Point2d b, int extras)
            {
                if (extras <= 0) return;
                for (int i = 1; i <= extras; i++)
                {
                    double t = i / (double)(extras + 1);
                    AddPt(a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y));
                }
            }

            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                double w = rx1 - rx0, h = ry1 - ry0;
                if (w < 8.0 || h < 8.0) continue;
                if (IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                double ag = Math.Max(1.0, w * h);
                int nMin = (int)Math.Ceiling(rho * ag / aBar - 1e-9);
                if (nMin < 4) nMin = 4;

                double x0 = rx0 + pas, y0 = ry0 + pas, x1 = rx1 - pas, y1 = ry1 - pas;
                if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) continue;
                var cTl = new Point2d(x0 + rad, y1 - rad);
                var cTr = new Point2d(x1 - rad, y1 - rad);
                var cBr = new Point2d(x1 - rad, y0 + rad);
                var cBl = new Point2d(x0 + rad, y0 + rad);
                double Lx = Math.Abs(cTr.X - cTl.X);
                double Ly = Math.Abs(cTl.Y - cBl.Y);
                FaceExtrasRange(Lx, minCc, maxCc, out int minX, out int maxX);
                FaceExtrasRange(Ly, minCc, maxCc, out int minY, out int maxY);
                int nCc = 4 + 2 * minX + 2 * minY;
                // Segmente ayrıca %1 konmaz: TBDY 7.3.4.1 ρ ≥ 0,01 tüm kesit içindir ve GPR As'ında var; bindiren
                // segmentlerde %1 üst üste sayılıp GPR çok aşılıyordu (MD_C_02 S24 36ø12 → 66ø12). Toplamı
                // EnsurePoligonKesitAsEnAzGpr GPR'ye tamamlar.
                // Yapısal yerleşim GPR'yi karşılamazsa (Core içinde deneme) eski %1 yerleşimine dönülür.
                int nUse = _poligonKolonFormRho ? Math.Max(nMin, nCc) : nCc;
                int nCap = 4 + 2 * maxX + 2 * maxY;
                if (nUse > nCap) nUse = nCap;

                int CountIn()
                {
                    int n = 0;
                    for (int p = 0; p < pts.Count; p++)
                    {
                        if (pts[p].x >= rx0 - 1.0 && pts[p].x <= rx1 + 1.0 &&
                            pts[p].y >= ry0 - 1.0 && pts[p].y <= ry1 + 1.0)
                            n++;
                    }
                    return n;
                }

                AddPt(cTl.X, cTl.Y);
                AddPt(cTr.X, cTr.Y);
                AddPt(cBr.X, cBr.Y);
                AddPt(cBl.X, cBl.Y);
                int nHave = CountIn();
                int top = minX, bot = minX, left = minY, right = minY;
                if (nHave < nUse)
                {
                    int rest = nUse - 4;
                    void Kirp(ref int t, ref int b, ref int l, ref int r)
                    {
                        if (t > maxX) t = maxX;
                        if (b > maxX) b = maxX;
                        if (l > maxY) l = maxY;
                        if (r > maxY) r = maxY;
                        if (t < b) t = b; else b = t;
                        if (l < r) l = r; else r = l;
                    }
                    if (Math.Abs(Lx - Ly) < 3.0)
                        AllocateSquareFaceExtras(rest, Lx, minCc, maxCc, out top, out bot, out left, out right);
                    else
                        AllocateRectFaceExtras(rest, Lx, Ly, minCc, minCc, maxCc, out top, out bot, out left, out right);
                    Kirp(ref top, ref bot, ref left, ref right);
                    // Form «Donatı aralıklarını dengele»: kolon kesitiyle aynı kural (iki yönde aralıklar yakın).
                    // Birleşim bölgesine düşüp adet kaybettirirse eski dağılım kalır.
                    bool dengele = _poligonDigerSecenekKapali ? false : _poligonDengeMod < 0 ? KolonDuseySettings.EtkinAralikDengele : _poligonDengeMod == 1;
                    if (dengele)
                    {
                        int hedef = KenarEklenecekAdet(top, bot, left, right);
                        int capRest = 2 * maxX + 2 * maxY;
                        int ilkRest = Math.Min(capRest, rest + Math.Max(0, _poligonDengeEkRest));
                        // Dengele çubukları yalnız yeniden dağıtır, sade dağılımdan fazla çubuk eklemez; uymazsa sade
                        // dağılım kalır. Bindirmeye düşen çubuğun yerine serbest yüze ek çubuk yığılıp aralık
                        // sıklaşıyordu (MD_C_02 S24: 55×55 yan yüzde net ~3,7 cm).
                        int sadeToplam = top + bot + left + right;
                        for (int dRest = ilkRest; dRest <= Math.Min(capRest, ilkRest + 8); dRest++)
                        {
                            AllocateDengeliFaceExtras(dRest, Lx, Ly, minCc, out int dT, out int dB, out int dL, out int dR);
                            Kirp(ref dT, ref dB, ref dL, ref dR);
                            if (dT + dB + dL + dR > sadeToplam) break;
                            if (KenarEklenecekAdet(dT, dB, dL, dR) >= hedef)
                            {
                                top = dT; bot = dB; left = dL; right = dR;
                                break;
                            }
                        }
                    }
                }
                int KenarEklenecekAdet(int t, int b, int l, int r)
                {
                    var tmp = new List<(double x, double y)>();
                    int n = 0;
                    void Say(Point2d a, Point2d c, int ex)
                    {
                        for (int k = 1; k <= ex; k++)
                        {
                            double tt = k / (double)(ex + 1);
                            double x = a.X + tt * (c.X - a.X), y = a.Y + tt * (c.Y - a.Y);
                            if (SkipInOverlap(x, y) || NearPts(x, y)) continue;
                            bool yakin = false;
                            for (int q = 0; q < tmp.Count; q++)
                            {
                                double dx = tmp[q].x - x, dy = tmp[q].y - y;
                                if (dx * dx + dy * dy < minCc * minCc) { yakin = true; break; }
                            }
                            if (yakin) continue;
                            tmp.Add((x, y));
                            n++;
                        }
                    }
                    Say(cTl, cTr, t); Say(cBl, cBr, b); Say(cBl, cTl, l); Say(cBr, cTr, r);
                    return n;
                }
                AddEdge(cTl, cTr, top);
                AddEdge(cBl, cBr, bot);
                AddEdge(cBl, cTl, left);
                AddEdge(cBr, cTr, right);
            }
        }

        /// <summary>
        /// Kolon formatı: karşı yüzler aynı istasyon (EqualizePoligonCiftSira).
        /// Yalnız her iki yüzü serbest (etriye dışı) aralıklarda; IcKesisim/köşe uç sabit.
        /// Overlap içine donatı yok; kenar-bağımsız redistribute yok; SkipInOverlap değişmez.
        /// </summary>
        private static void EqualizePoligonKolonFormatKenarlari(
            List<(double x0, double y0, double x1, double y1)> rects,
            List<(double x, double y)> pts,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes = null,
            List<(double x, double y)> overlapAnchors = null)
        {
            if (rects == null || pts == null) return;
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            const double same = 2.0;
            const double outEps = 2.0;

            bool InAnyEtriye(double x, double y)
            {
                if (etBoxes == null) return false;
                for (int i = 0; i < etBoxes.Count; i++)
                {
                    var b = etBoxes[i];
                    if (x >= b.x0 - 0.2 && x <= b.x1 + 0.2 &&
                        y >= b.y0 - 0.2 && y <= b.y1 + 0.2)
                        return true;
                }
                return false;
            }

            bool FaceFreeOutside(bool longIsX, double aMid, double cFace, bool isMinFace)
            {
                if (longIsX)
                {
                    double y = isMinFace ? cFace - outEps : cFace + outEps;
                    return !InAnyEtriye(aMid, y);
                }
                double x = isMinFace ? cFace - outEps : cFace + outEps;
                return !InAnyEtriye(x, aMid);
            }

            int CountEdgeOnFace(bool longIsX, double a0, double a1, double cFace)
            {
                var ts = new List<double> { a0, a1 };
                for (int i = 0; i < pts.Count; i++)
                {
                    double x = pts[i].x, y = pts[i].y;
                    bool on = longIsX
                        ? (x >= a0 - same && x <= a1 + same && Math.Abs(y - cFace) <= 1.8)
                        : (y >= a0 - same && y <= a1 + same && Math.Abs(x - cFace) <= 1.8);
                    if (!on) continue;
                    double s = longIsX ? x : y;
                    bool dup = false;
                    for (int j = 0; j < ts.Count; j++)
                    {
                        if (Math.Abs(ts[j] - s) < same) { dup = true; break; }
                    }
                    if (!dup) ts.Add(s);
                }
                return ts.Count;
            }

            void EqualizeSingleFaceSegment(bool longIsX, double a0, double a1, double cFace, int n)
            {
                if (a1 - a0 < 4.0 || n < 2) return;
                for (int i = pts.Count - 1; i >= 0; i--)
                {
                    double x = pts[i].x, y = pts[i].y;
                    bool on = longIsX
                        ? (x >= a0 - same && x <= a1 + same && Math.Abs(y - cFace) <= 1.8)
                        : (y >= a0 - same && y <= a1 + same && Math.Abs(x - cFace) <= 1.8);
                    if (!on) continue;
                    double s = longIsX ? x : y;
                    if (Math.Abs(s - a0) < same || Math.Abs(s - a1) < same) continue;
                    pts.RemoveAt(i);
                }
                var ps = PerdeKesitEsitKonumlar(a0, a1, n);
                for (int i = 0; i < ps.Length; i++)
                {
                    double s = ps[i];
                    double x = longIsX ? s : cFace;
                    double y = longIsX ? cFace : s;
                    bool near = false;
                    for (int j = 0; j < pts.Count; j++)
                    {
                        double dx = pts[j].x - x, dy = pts[j].y - y;
                        if (dx * dx + dy * dy < same * same) { near = true; break; }
                    }
                    if (!near) pts.Add((x, y));
                }
            }

            void EqualizeFacePair(bool longIsX, double a0, double a1, double c0, double c1)
            {
                if (a1 - a0 < 4.0) return;
                var splits = new List<double> { a0, a1 };
                void AddSplit(double s)
                {
                    if (s <= a0 + same || s >= a1 - same) return;
                    for (int i = 0; i < splits.Count; i++)
                    {
                        if (Math.Abs(splits[i] - s) < same) return;
                    }
                    splits.Add(s);
                }
                if (overlapAnchors != null)
                {
                    for (int i = 0; i < overlapAnchors.Count; i++)
                    {
                        double x = overlapAnchors[i].x, y = overlapAnchors[i].y;
                        bool on = longIsX
                            ? (x >= a0 - same && x <= a1 + same &&
                               (Math.Abs(y - c0) <= 1.8 || Math.Abs(y - c1) <= 1.8))
                            : (y >= a0 - same && y <= a1 + same &&
                               (Math.Abs(x - c0) <= 1.8 || Math.Abs(x - c1) <= 1.8));
                        if (on) AddSplit(longIsX ? x : y);
                    }
                }
                splits.Sort();

                for (int i = 0; i < splits.Count - 1; i++)
                {
                    double s0 = splits[i], s1 = splits[i + 1];
                    if (s1 - s0 < 4.0) continue;
                    double mid = 0.5 * (s0 + s1);
                    bool free0 = FaceFreeOutside(longIsX, mid, c0, true);
                    bool free1 = FaceFreeOutside(longIsX, mid, c1, false);
                    if (free0 && free1)
                    {
                        var st = CollectPoligonCiftSiraStations(pts, longIsX, s0, s1, c0, c1);
                        int n = st.Count < 2 ? 2 : st.Count;
                        EqualizePoligonCiftSira(pts, longIsX, s0, s1, c0, c1, n);
                    }
                    else if (free0 || free1)
                    {
                        double cFace = free0 ? c0 : c1;
                        int n = CountEdgeOnFace(longIsX, s0, s1, cFace);
                        if (n < 2) n = 2;
                        EqualizeSingleFaceSegment(longIsX, s0, s1, cFace, n);
                    }
                }
            }

            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                double w = rx1 - rx0, h = ry1 - ry0;
                if (w < 8.0 || h < 8.0) continue;
                if (IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                double x0 = rx0 + pas, y0 = ry0 + pas, x1 = rx1 - pas, y1 = ry1 - pas;
                if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) continue;
                double fx0 = x0 + rad, fy0 = y0 + rad, fx1 = x1 - rad, fy1 = y1 - rad;
                if (fx1 - fx0 < 4.0 || fy1 - fy0 < 4.0) continue;
                // Yatay yüz çifti (alt/üst): aynı X istasyonları
                EqualizeFacePair(true, fx0, fx1, fy0, fy1);
                // Düşey yüz çifti (sol/sağ): aynı Y istasyonları
                EqualizeFacePair(false, fy0, fy1, fx0, fx1);
            }
        }

        /// <summary>Düşey çubuklar net ≥ 5 cm: çakışanları birleştir, kenarı yeniden eşitle.</summary>
        private static void EnforcePoligonDonatiNetMinAralik(
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(double x, double y)> pts,
            double minCc,
            Func<double, double, double> minCcAt = null)
        {
            if (pts == null || minCc < 0.5) return;
            double minCcGenel = minCc;
            double M(double x, double y) => minCcAt != null ? minCcAt(x, y) : minCcGenel;
            DedupPoligonDonatiPts(pts, minCcGenel, minCcAt);
            if (etBoxes == null || etBoxes.Count == 0) return;
            double rad = KolonKesitEtriyeRadiusCm;
            const double same = 2.0;

            bool Near(double x, double y)
            {
                double mc = M(x, y);
                double m2 = mc * mc;
                for (int i = 0; i < pts.Count; i++)
                {
                    double dx = pts[i].x - x, dy = pts[i].y - y;
                    if (dx * dx + dy * dy < m2) return true;
                }
                return false;
            }

            void FixEdge(double ax, double ay, double bx, double by)
            {
                double lx = bx - ax, ly = by - ay;
                double len = Math.Sqrt(lx * lx + ly * ly);
                if (len < 4.0) return;
                double minCc = M((ax + bx) * 0.5, (ay + by) * 0.5);
                double ux = lx / len, uy = ly / len;
                var ts = new List<double> { 0, len };
                for (int i = 0; i < pts.Count; i++)
                {
                    double vx = pts[i].x - ax, vy = pts[i].y - ay;
                    double t = vx * ux + vy * uy;
                    if (t < -same || t > len + same) continue;
                    double px = ax + t * ux, py = ay + t * uy;
                    double ox = pts[i].x - px, oy = pts[i].y - py;
                    if (ox * ox + oy * oy > 1.8 * 1.8) continue;
                    bool dup = false;
                    for (int j = 0; j < ts.Count; j++)
                    {
                        if (Math.Abs(ts[j] - t) < same) { dup = true; break; }
                    }
                    if (!dup) ts.Add(t);
                }
                ts.Sort();
                bool tight = false;
                for (int i = 0; i < ts.Count - 1; i++)
                {
                    if (ts[i + 1] - ts[i] < minCc - 1e-6) { tight = true; break; }
                }
                int nMax = MaxPoligonKenarDonatiAdet(len, minCc);
                int n = ts.Count;
                if (n > nMax) n = nMax;
                if (n < 2) n = 2;
                if (!tight && ts.Count <= nMax) return;
                for (int i = pts.Count - 1; i >= 0; i--)
                {
                    double vx = pts[i].x - ax, vy = pts[i].y - ay;
                    double t = vx * ux + vy * uy;
                    if (t <= same || t >= len - same) continue;
                    double px = ax + t * ux, py = ay + t * uy;
                    double ox = pts[i].x - px, oy = pts[i].y - py;
                    if (ox * ox + oy * oy > 1.8 * 1.8) continue;
                    pts.RemoveAt(i);
                }
                var ps = PerdeKesitEsitKonumlar(0, len, n);
                for (int i = 0; i < ps.Length; i++)
                {
                    double x = ax + ps[i] * ux, y = ay + ps[i] * uy;
                    if (!Near(x, y)) pts.Add((x, y));
                }
            }

            var overlaps = new List<(double x0, double y0, double x1, double y1)>();
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var a = etBoxes[i];
                for (int j = i + 1; j < etBoxes.Count; j++)
                {
                    var b = etBoxes[j];
                    double ix0 = Math.Max(a.x0, b.x0), ix1 = Math.Min(a.x1, b.x1);
                    double iy0 = Math.Max(a.y0, b.y0), iy1 = Math.Min(a.y1, b.y1);
                    if (ix1 - ix0 >= 2.0 && iy1 - iy0 >= 2.0)
                        overlaps.Add((ix0, iy0, ix1, iy1));
                }
            }

            for (int i = 0; i < etBoxes.Count; i++)
            {
                var b = etBoxes[i];
                double x0 = b.x0 + rad, y0 = b.y0 + rad, x1 = b.x1 - rad, y1 = b.y1 - rad;
                if (x1 - x0 < 4.0 || y1 - y0 < 4.0) continue;
                if (!b.hasInnerCut)
                {
                    FixEdge(x0, y0, x1, y0);
                    FixEdge(x1, y0, x1, y1);
                    FixEdge(x1, y1, x0, y1);
                    FixEdge(x0, y1, x0, y0);
                    continue;
                }
                double a0, a1, c0, c1;
                if (!TryPoligonLeftoverRange(b, overlaps, rad, out a0, out a1, out c0, out c1))
                    continue;
                var st = CollectPoligonCiftSiraStations(pts, b.longIsX, a0, a1, c0, c1);
                if (st.Count < 2) continue;
                double minCcB = M((b.x0 + b.x1) * 0.5, (b.y0 + b.y1) * 0.5);
                bool tight = false;
                for (int s = 0; s < st.Count - 1; s++)
                {
                    if (st[s + 1] - st[s] < minCcB - 1e-6) { tight = true; break; }
                }
                int nMax = MaxPoligonKenarDonatiAdet(a1 - a0, minCcB);
                if (!tight && st.Count <= nMax) continue;
                int n = st.Count;
                if (n > nMax) n = nMax;
                if (n < 2) n = 2;
                EqualizePoligonCiftSira(pts, b.longIsX, a0, a1, c0, c1, n);
            }
            DedupPoligonDonatiPts(pts, minCcGenel, minCcAt);
        }

        /// <summary>
        /// Aynı düşey açılım şekli: tür, kat yükseklikleri, çap (adet yok — ebat+çap aynıysa birleşir).
        /// </summary>
        private string BuildPoligonArmDuseyAcilimImza(
            ColumnAxisInfo col, Geometry viewPoly, double viewAngDeg, double cx, double cy)
        {
            if (col == null || viewPoly == null || viewPoly.IsEmpty || _model?.Floors == null)
                return "";
            var rot = AffineTransformation.RotationInstance(-viewAngDeg * Math.PI / 180.0, cx, cy);
            var sb = new StringBuilder();
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                var floor = _model.Floors[fi];
                if (!HasColumnOnFloor(floor, col)) continue;
                var extra = GetColumnTableExtraData(floor);
                if (extra == null || !extra.TryGetValue(col.ColumnNo, out var ex) || ex.yukseklikCm < 1.0)
                    continue;
                Geometry g;
                try { g = rot.Transform(viewPoly); }
                catch { g = viewPoly; }
                var e = g.EnvelopeInternal;
                double longCm = Math.Max(e.Width, e.Height);
                double shortCm = Math.Min(e.Width, e.Height);
                int kind = IsDepremPerdeBoyOrani(longCm, shortCm) ? 1 : 2;
                Geometry fullF = TryGetKolonFloorPolygon(fi, col) ?? viewPoly;
                var byDia = CollectPoligonArmKesitAdetByDia(fullF, viewPoly, rot, fi, col.ColumnNo);
                sb.Append(kind).Append('|');
                sb.Append(((int)Math.Round(ex.altKotCm))).Append('|');
                sb.Append(((int)Math.Round(ex.yukseklikCm))).Append('|');
                if (byDia != null)
                {
                    foreach (int d in byDia.Keys)
                        sb.Append(d).Append(',');
                }
                sb.Append(';');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Poligon her kol: plan/kolon açısı çerçevesinde ayrı görünüş. Majör yataylanmaz.
        /// </summary>
        private List<(Geometry rectPoly, double viewAngDeg, double majorCm, double minorCm, string etiket)> CollectPoligonKolonKolViews(
            Geometry firstPoly, double planAngDeg, double cx, double cy, double snapDeg = 0.0)
        {
            var result = new List<(Geometry rectPoly, double viewAngDeg, double majorCm, double minorCm, string etiket)>();
            var p = TryKolonKesitAsPolygon(firstPoly);
            if (p == null) return result;
            if (!IsKolonKesitPoligonKesit(p, p.EnvelopeInternal)) return result;
            var rot = AffineTransformation.RotationInstance(-planAngDeg * Math.PI / 180.0, cx, cy);
            Geometry pr;
            try { pr = rot.Transform(p); }
            catch { pr = p; }
            if (Math.Abs(snapDeg) > 0.5)
            {
                try
                {
                    var cc = pr.Centroid;
                    pr = AffineTransformation.RotationInstance(snapDeg * Math.PI / 180.0, cc.X, cc.Y).Transform(pr);
                }
                catch { }
            }
            var prPoly = TryKolonKesitAsPolygon(pr);
            if (prPoly == null) return result;
            var rects = DecomposeOrthogonalPolygonToRects(prPoly);
            if (rects == null || rects.Count == 0) return result;
            AssignPoligonParcaNumaralari(rects, out int[] nums, out bool[] isPerde);
            var gf = _ntsDrawFactory ?? p.Factory;
            if (gf == null) return result;
            var invPlan = AffineTransformation.RotationInstance(planAngDeg * Math.PI / 180.0, cx, cy);
            var items = new List<(Geometry rectPlan, double viewAngDeg, double majorCm, double minorCm, string etiket, double minX, double minY)>();
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double w = Math.Abs(r.x1 - r.x0);
                double h = Math.Abs(r.y1 - r.y0);
                double major = Math.Max(w, h);
                double minor = Math.Min(w, h);
                if (major < 8.0 || minor < 4.0) continue;
                if (nums[i] < 1) continue;
                bool xMajor = w + 0.01 >= h;
                double viewAng = xMajor ? (planAngDeg - snapDeg) : (planAngDeg - snapDeg + 90.0);
                string etiket = PoligonParcaEtiketMetni(isPerde[i], nums[i]);
                var coords = new[]
                {
                    new Coordinate(r.x0, r.y0),
                    new Coordinate(r.x1, r.y0),
                    new Coordinate(r.x1, r.y1),
                    new Coordinate(r.x0, r.y1),
                    new Coordinate(r.x0, r.y0)
                };
                Geometry rectRot;
                try { rectRot = gf.CreatePolygon(gf.CreateLinearRing(coords)); }
                catch { continue; }
                if (rectRot == null || rectRot.IsEmpty) continue;
                Geometry rectPlan = rectRot;
                try
                {
                    if (Math.Abs(snapDeg) > 0.5)
                    {
                        var cc = pr.Centroid;
                        rectPlan = AffineTransformation.RotationInstance(-snapDeg * Math.PI / 180.0, cc.X, cc.Y).Transform(rectRot);
                    }
                    rectPlan = invPlan.Transform(rectPlan);
                }
                catch { rectPlan = rectRot; }
                items.Add((rectPlan, viewAng, major, minor, etiket, Math.Min(r.x0, r.x1), Math.Min(r.y0, r.y1)));
            }
            items.Sort((a, b) =>
            {
                int c = b.majorCm.CompareTo(a.majorCm);
                if (c != 0) return c;
                c = a.minX.CompareTo(b.minX);
                if (c != 0) return c;
                return a.minY.CompareTo(b.minY);
            });
            foreach (var it in items)
                result.Add((it.rectPlan, it.viewAngDeg, it.majorCm, it.minorCm, it.etiket));
            return result;
        }

        /// <summary>
        /// Poligon kesit çizim dönüşü: kolon tanım açısından 90° katları atılır; kesit eksenlere
        /// paralel kalır ve plandaki duruşa en yakın yönde görünür (90° → plandaki gibi).
        /// </summary>
        private static double PoligonKesitPlanaYakinAciDeg(double colAngleDeg)
        {
            if (!IsFiniteCoord(colAngleDeg)) return 0.0;
            double r = colAngleDeg - 90.0 * Math.Round(colAngleDeg / 90.0);
            return Math.Abs(r) < 1e-6 ? 0.0 : r;
        }

        /// <summary>Açık taraf (U/C ağzı) alta gelecek ek dönüş (derece, plan hizasından sonra).</summary>
        private static double PoligonKesitOpeningSnapDeg(Geometry g)
        {
            var p = TryKolonKesitAsPolygon(g);
            if (p == null || p.IsEmpty) return 0.0;
            var c0 = p.Centroid;
            if (c0 == null || c0.IsEmpty) return 0.0;
            double best = double.NegativeInfinity;
            string bestKey = null;
            int bestK = 0;
            for (int k = 0; k < 4; k++)
            {
                Geometry r;
                try
                {
                    r = AffineTransformation.RotationInstance(k * 0.5 * Math.PI, c0.X, c0.Y).Transform(p);
                }
                catch { continue; }
                if (r == null || r.IsEmpty) continue;
                var e = r.EnvelopeInternal;
                var cc = r.Centroid;
                if (e == null || cc == null || cc.IsEmpty) continue;
                double dy = (cc.Y - 0.5 * (e.MinY + e.MaxY)) / Math.Max(1.0, e.Height);
                double dx = (cc.X - 0.5 * (e.MinX + e.MaxX)) / Math.Max(1.0, e.Width);
                double score = dy * 10.0 - Math.Abs(dx);
                // Simetrik kesitlerde iki dönüş aynı puanı alabilir; aynı kesit geometrisi
                // her zaman aynı KOL-n sırasını versin diye yerleşim anahtarı ile eşitlik bozulur.
                bool al;
                string key = null;
                if (score > best + 1e-6) al = true;
                else if (score < best - 1e-6) al = false;
                else
                {
                    key = PoligonKesitYerlesimAnahtari(r);
                    al = bestKey == null || string.CompareOrdinal(key, bestKey) < 0;
                }
                if (!al) continue;
                best = score;
                bestK = k;
                bestKey = key ?? PoligonKesitYerlesimAnahtari(r);
            }
            return bestK * 90.0;
        }

        /// <summary>Kolların zarf sol-alt köşesine göre sıralı yerleşim anahtarı (dönüş eşitliği bozar).</summary>
        private static string PoligonKesitYerlesimAnahtari(Geometry g)
        {
            var p = TryKolonKesitAsPolygon(g);
            if (p == null || p.IsEmpty) return "";
            var rects = DecomposeOrthogonalPolygonToRects(p);
            if (rects == null || rects.Count == 0) return "";
            var e = p.EnvelopeInternal;
            var parts = new List<string>(rects.Count);
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double x = Math.Min(r.x0, r.x1) - e.MinX;
                double y = Math.Min(r.y0, r.y1) - e.MinY;
                double w = Math.Abs(r.x1 - r.x0), h = Math.Abs(r.y1 - r.y0);
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0:0000.0},{1:0000.0},{2:0000.0}x{3:0000.0}",
                    QuantizePoligonCm(x), QuantizePoligonCm(y),
                    QuantizePoligonCm(w), QuantizePoligonCm(h)));
            }
            parts.Sort(StringComparer.Ordinal);
            return string.Join(";", parts);
        }

        private Geometry TryPolygonSectionLocalGeometry(int posSectionId)
        {
            if (_ntsDrawFactory == null || posSectionId <= 0) return null;
            if (!TryGetPolygonColumn(posSectionId, new Point2d(0, 0), 0.0, out var pts) || pts == null || pts.Length < 3)
                return null;
            var coords = new Coordinate[pts.Length + 1];
            for (int i = 0; i < pts.Length; i++)
                coords[i] = new Coordinate(pts[i].X, pts[i].Y);
            coords[pts.Length] = coords[0];
            try
            {
                var poly = _ntsDrawFactory.CreatePolygon(_ntsDrawFactory.CreateLinearRing(coords));
                if (poly != null && !poly.IsValid)
                {
                    var b = NtsOverlaySafe.PrepareForOverlay(poly);
                    if (b != null && !b.IsEmpty) return b;
                }
                return poly;
            }
            catch { return null; }
        }

        /// <summary>
        /// Poligon kolon tipi: zarf + kol ebatları (döndürme/ayna/yerleşim yok). Aynı U kesit tek tip.
        /// </summary>
        private static string CanonicalPoligonKolonTipImza(Geometry g)
        {
            var p = TryKolonKesitAsPolygon(g);
            if (p == null || p.IsEmpty) return "P";
            var e = p.EnvelopeInternal;
            double longCm = Math.Round(Math.Max(e.Width, e.Height));
            double shortCm = Math.Round(Math.Min(e.Width, e.Height));
            var sizes = new List<string>();
            var rects = DecomposeOrthogonalPolygonToRects(p);
            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    double w = Math.Abs(rects[i].x1 - rects[i].x0);
                    double h = Math.Abs(rects[i].y1 - rects[i].y0);
                    double a = Math.Max(w, h), b = Math.Min(w, h);
                    if (a < 8.0 || b < 4.0) continue;
                    sizes.Add(Math.Round(a).ToString("0", CultureInfo.InvariantCulture)
                        + "x" + Math.Round(b).ToString("0", CultureInfo.InvariantCulture));
                }
                sizes.Sort(StringComparer.Ordinal);
            }
            return "T" + longCm.ToString("0", CultureInfo.InvariantCulture)
                + "x" + shortCm.ToString("0", CultureInfo.InvariantCulture)
                + ":" + string.Join(",", sizes);
        }

        private const double PoligonKolonBenzerTolCm = 0.3;

        private static string PoligonArmGorunusTipImza(double majorCm, double minorCm)
        {
            return Math.Round(Math.Max(majorCm, minorCm)).ToString("0", CultureInfo.InvariantCulture)
                + "x" + Math.Round(Math.Min(majorCm, minorCm)).ToString("0", CultureInfo.InvariantCulture);
        }

        private void DrawPoligonKolGorunusTipEtiketleri(
            Transaction tr, BlockTableRecord btr, Database db,
            double xMid, double yTop, string etiket, double s)
        {
            if (tr == null || btr == null || string.IsNullOrWhiteSpace(etiket)) return;
            var lines = etiket.Split(new[] { '\n', '|' }, StringSplitOptions.RemoveEmptyEntries);
            double y = yTop;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                DrawBeamLabel(tr, btr, db, new Point3d(xMid, y, 0),
                    line, 12.0 * s, 0.0, LayerYazi, useMiddleCenter: true, colorAci: 14);
                y -= 14.0 * s;
            }
        }

        private static string PoligonParcaEtiketMetni(bool isPerde, int n)
        {
            if (n < 1) return "";
            return "KOL-" + n.ToString(CultureInfo.InvariantCulture);
        }

        private static void AssignPoligonParcaNumaralari(
            List<(double x0, double y0, double x1, double y1)> rects,
            out int[] nums, out bool[] isPerde)
        {
            int n = rects == null ? 0 : rects.Count;
            nums = new int[n];
            isPerde = new bool[n];
            if (n == 0) return;
            var idx = new List<int>();
            for (int i = 0; i < n; i++)
            {
                var r = rects[i];
                double w = Math.Abs(r.x1 - r.x0), h = Math.Abs(r.y1 - r.y0);
                if (w < 8.0 || h < 8.0) continue;
                isPerde[i] = IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h));
                idx.Add(i);
            }
            int Cmp(int a, int b)
            {
                var ra = rects[a]; var rb = rects[b];
                double aa = Math.Abs(ra.x1 - ra.x0) * Math.Abs(ra.y1 - ra.y0);
                double bb = Math.Abs(rb.x1 - rb.x0) * Math.Abs(rb.y1 - rb.y0);
                int c = bb.CompareTo(aa);
                if (c != 0) return c;
                c = Math.Min(ra.x0, ra.x1).CompareTo(Math.Min(rb.x0, rb.x1));
                if (c != 0) return c;
                return Math.Min(ra.y0, ra.y1).CompareTo(Math.Min(rb.y0, rb.y1));
            }
            idx.Sort(Cmp);
            for (int i = 0; i < idx.Count; i++) nums[idx[i]] = i + 1;
        }

        private void DrawPoligonParcaNumaralari(
            Transaction tr, BlockTableRecord btr,
            List<(double x0, double y0, double x1, double y1)> rects,
            Geometry kesitG = null)
        {
            if (tr == null || btr == null || rects == null || rects.Count == 0) return;
            // KOL-n sırası kol görünüşleriyle aynı olsun: eşit alanlı kollarda sıra, kesitin ağzı
            // alta gelecek duruşundaki (görünüş çerçevesi) konuma göre verilir.
            var numRects = rects;
            if (kesitG != null && !kesitG.IsEmpty)
            {
                try
                {
                    double snap = PoligonKesitOpeningSnapDeg(kesitG);
                    if (Math.Abs(snap) > 0.5)
                    {
                        var c0 = kesitG.Centroid;
                        var rt = AffineTransformation.RotationInstance(snap * Math.PI / 180.0, c0.X, c0.Y);
                        numRects = new List<(double x0, double y0, double x1, double y1)>(rects.Count);
                        foreach (var r in rects)
                        {
                            var a = rt.Transform(new Coordinate(r.x0, r.y0), new Coordinate());
                            var b = rt.Transform(new Coordinate(r.x1, r.y1), new Coordinate());
                            numRects.Add((Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y)));
                        }
                    }
                }
                catch { numRects = rects; }
            }
            AssignPoligonParcaNumaralari(numRects, out int[] nums, out bool[] isPerde);
            for (int i = 0; i < rects.Count; i++)
            {
                if (nums[i] < 1) continue;
                var r = rects[i];
                double mx = 0.5 * (r.x0 + r.x1), my = 0.5 * (r.y0 + r.y1);
                double rw = Math.Abs(r.x1 - r.x0), rh = Math.Abs(r.y1 - r.y0);
                double ang = rh > rw + 0.01 ? Math.PI / 2.0 : 0.0;
                string lab = PoligonParcaEtiketMetni(isPerde[i], nums[i]);
                DrawBeamLabel(tr, btr, btr.Database, new Point3d(mx, my, 0),
                    lab, 8.0, ang, LayerYazi, useMiddleCenter: true, colorAci: 14);
            }
        }

        private static string CanonicalPoligonKolonImza(Geometry g)
        {
            var p = TryKolonKesitAsPolygon(g);
            if (p == null || p.IsEmpty) return "P";
            var rects = DecomposeOrthogonalPolygonToRects(p);
            if (rects != null && rects.Count > 0)
            {
                var e = p.EnvelopeInternal;
                double cx = 0.5 * (e.MinX + e.MaxX);
                double cy = 0.5 * (e.MinY + e.MaxY);
                string best = null;
                for (int flip = 0; flip < 2; flip++)
                {
                    for (int k = 0; k < 4; k++)
                    {
                        double ang = k * 0.5 * Math.PI;
                        double ca = Math.Cos(ang), sa = Math.Sin(ang);
                        var parts = new List<string>(rects.Count);
                        for (int i = 0; i < rects.Count; i++)
                        {
                            var r = rects[i];
                            double mx = 0.5 * (r.x0 + r.x1) - cx;
                            double my = 0.5 * (r.y0 + r.y1) - cy;
                            double w = Math.Abs(r.x1 - r.x0), h = Math.Abs(r.y1 - r.y0);
                            double xr = mx * ca - my * sa, yr = mx * sa + my * ca;
                            if (flip != 0) xr = -xr;
                            double rw = k % 2 == 1 ? h : w;
                            double rh = k % 2 == 1 ? w : h;
                            parts.Add(
                                QuantizePoligonCm(xr).ToString("0.0", CultureInfo.InvariantCulture) + ","
                                + QuantizePoligonCm(yr).ToString("0.0", CultureInfo.InvariantCulture) + ","
                                + QuantizePoligonCm(rw).ToString("0.0", CultureInfo.InvariantCulture) + "x"
                                + QuantizePoligonCm(rh).ToString("0.0", CultureInfo.InvariantCulture));
                        }
                        parts.Sort(StringComparer.Ordinal);
                        string s = string.Join(";", parts);
                        if (best == null || string.CompareOrdinal(s, best) < 0) best = s;
                    }
                }
                return "P" + QuantizePoligonCm(p.Area).ToString("0.0", CultureInfo.InvariantCulture) + ":" + (best ?? "");
            }
            var cs = p.ExteriorRing == null ? null : p.ExteriorRing.Coordinates;
            if (cs == null || cs.Length < 4) return "P";
            double bestAng = 0, bestL = 0;
            for (int i = 0; i < cs.Length - 1; i++)
            {
                if (cs[i] == null || cs[i + 1] == null) continue;
                double dx = cs[i + 1].X - cs[i].X, dy = cs[i + 1].Y - cs[i].Y;
                double L = Math.Sqrt(dx * dx + dy * dy);
                if (L > bestL) { bestL = L; bestAng = Math.Atan2(dy, dx); }
            }
            var c = p.Centroid;
            string bestV = null;
            for (int flip = 0; flip < 2; flip++)
            {
                for (int k = 0; k < 4; k++)
                {
                    double ang = -bestAng + k * 0.5 * Math.PI;
                    double ca = Math.Cos(ang), sa = Math.Sin(ang);
                    var parts = new List<string>();
                    for (int i = 0; i < cs.Length - 1; i++)
                    {
                        if (cs[i] == null) continue;
                        double x = cs[i].X - c.X, y = cs[i].Y - c.Y;
                        double xr = x * ca - y * sa, yr = x * sa + y * ca;
                        if (flip != 0) xr = -xr;
                        parts.Add(QuantizePoligonCm(xr).ToString("0.0", CultureInfo.InvariantCulture)
                            + "," + QuantizePoligonCm(yr).ToString("0.0", CultureInfo.InvariantCulture));
                    }
                    parts.Sort(StringComparer.Ordinal);
                    string s = string.Join(";", parts);
                    if (bestV == null || string.CompareOrdinal(s, bestV) < 0) bestV = s;
                }
            }
            return "P" + QuantizePoligonCm(p.Area).ToString("0.0", CultureInfo.InvariantCulture) + ":" + (bestV ?? "");
        }

        private static double QuantizePoligonCm(double v)
        {
            return Math.Round(v / PoligonKolonBenzerTolCm) * PoligonKolonBenzerTolCm;
        }

        private static void AddUniqueCoord(List<double> dst, double v, double eps)
        {
            if (dst == null) return;
            for (int i = 0; i < dst.Count; i++)
            {
                if (Math.Abs(dst[i] - v) < eps) return;
            }
            dst.Add(v);
        }

        private static List<double> ClusterAxisCoords(List<double> raw, double eps, double envMin, double envMax)
        {
            var reps = new List<double>();
            if (raw == null) return reps;
            raw.Add(envMin);
            raw.Add(envMax);
            raw.Sort();
            int i = 0;
            while (i < raw.Count)
            {
                double lo = raw[i];
                double sum = raw[i];
                int n = 1;
                int j = i + 1;
                while (j < raw.Count && raw[j] - lo <= eps)
                {
                    sum += raw[j];
                    n++;
                    j++;
                }
                reps.Add(sum / n);
                i = j;
            }
            if (reps.Count == 0) return reps;
            reps[0] = envMin;
            reps[reps.Count - 1] = envMax;
            var uniq = new List<double>();
            for (int k = 0; k < reps.Count; k++)
            {
                if (uniq.Count == 0 || Math.Abs(reps[k] - uniq[uniq.Count - 1]) > 0.05)
                    uniq.Add(reps[k]);
                else
                    uniq[uniq.Count - 1] = k == reps.Count - 1 ? envMax : uniq[uniq.Count - 1];
            }
            if (uniq.Count > 0)
            {
                uniq[0] = envMin;
                uniq[uniq.Count - 1] = envMax;
            }
            return uniq;
        }

        private static List<(double x0, double y0, double x1, double y1)> DecomposeOrthogonalPolygonToRects(Polygon p)
        {
            var list = new List<(double x0, double y0, double x1, double y1)>();
            if (p == null || p.IsEmpty || p.ExteriorRing == null) return list;
            Geometry cover = p;
            try
            {
                if (!p.IsValid)
                {
                    var b = NtsOverlaySafe.PrepareForOverlay(p);
                    if (b != null && !b.IsEmpty) cover = b;
                }
            }
            catch { }
            var env = cover.EnvelopeInternal ?? p.EnvelopeInternal;
            if (env == null || env.Width < 1.0 || env.Height < 1.0) return list;
            var xsRaw = new List<double>();
            var ysRaw = new List<double>();
            var cs = cover.Coordinates;
            if (cs != null)
            {
                for (int i = 0; i < cs.Length; i++)
                {
                    if (cs[i] == null) continue;
                    xsRaw.Add(cs[i].X);
                    ysRaw.Add(cs[i].Y);
                }
            }
            var xs = ClusterAxisCoords(xsRaw, 0.35, env.MinX, env.MaxX);
            var ys = ClusterAxisCoords(ysRaw, 0.35, env.MinY, env.MaxY);
            if (xs.Count < 2 || ys.Count < 2) return list;
            int nx = xs.Count - 1;
            int ny = ys.Count - 1;
            if (nx > 40 || ny > 40) return list;
            var occ = new bool[nx, ny];
            var gf = cover.Factory;
            for (int i = 0; i < nx; i++)
            {
                double w = xs[i + 1] - xs[i];
                if (w < 0.05) continue;
                for (int j = 0; j < ny; j++)
                {
                    double h = ys[j + 1] - ys[j];
                    if (h < 0.05) continue;
                    double cx = 0.5 * (xs[i] + xs[i + 1]);
                    double cy = 0.5 * (ys[j] + ys[j + 1]);
                    bool inside = false;
                    try
                    {
                        if (gf != null)
                        {
                            // C/U boşluğunda ST4 kenarı milimetrik eğik olunca kesişim saç teli
                            // (ör. 0.7 cm²) üretir. Eski eşik Min(0.2, %4) büyük hücrede 0.2 cm²
                            // olduğu için boşluk dolu sayılıp 3 kol tek zarfa birleşiyordu.
                            inside = cover.Covers(gf.CreatePoint(new Coordinate(cx, cy)));
                            if (!inside)
                            {
                                var cellCs = new[]
                                {
                                    new Coordinate(xs[i], ys[j]),
                                    new Coordinate(xs[i + 1], ys[j]),
                                    new Coordinate(xs[i + 1], ys[j + 1]),
                                    new Coordinate(xs[i], ys[j + 1]),
                                    new Coordinate(xs[i], ys[j])
                                };
                                var cell = gf.CreatePolygon(gf.CreateLinearRing(cellCs));
                                var inter = cover.Intersection(cell);
                                double cellA = w * h;
                                if (inter != null && !inter.IsEmpty && cellA > 1e-6 && inter.Area > 0.50 * cellA)
                                    inside = true;
                            }
                        }
                    }
                    catch { inside = false; }
                    occ[i, j] = inside;
                }
            }

            bool Filled(int i0, int i1, int j0, int j1)
            {
                for (int i = i0; i < i1; i++)
                    for (int j = j0; j < j1; j++)
                        if (!occ[i, j]) return false;
                return true;
            }

            bool CanExpand(int i0, int i1, int j0, int j1)
            {
                if (i0 > 0 && Filled(i0 - 1, i0, j0, j1)) return true;
                if (i1 < nx && Filled(i1, i1 + 1, j0, j1)) return true;
                if (j0 > 0 && Filled(i0, i1, j0 - 1, j0)) return true;
                if (j1 < ny && Filled(i0, i1, j1, j1 + 1)) return true;
                return false;
            }

            var used = new bool[nx, ny];
            for (int i0 = 0; i0 < nx; i0++)
            for (int i1 = i0 + 1; i1 <= nx; i1++)
            for (int j0 = 0; j0 < ny; j0++)
            for (int j1 = j0 + 1; j1 <= ny; j1++)
            {
                if (xs[i1] - xs[i0] < 0.5 || ys[j1] - ys[j0] < 0.5) continue;
                if (!Filled(i0, i1, j0, j1)) continue;
                if (CanExpand(i0, i1, j0, j1)) continue;
                list.Add((xs[i0], ys[j0], xs[i1], ys[j1]));
                for (int i = i0; i < i1; i++)
                    for (int j = j0; j < j1; j++)
                        used[i, j] = true;
            }

            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < ny; j++)
                {
                    if (!occ[i, j] || used[i, j]) continue;
                    list.Add((xs[i], ys[j], xs[i + 1], ys[j + 1]));
                    used[i, j] = true;
                }
            }

            list.Sort((a, b) =>
            {
                double aa = (a.x1 - a.x0) * (a.y1 - a.y0);
                double bb = (b.x1 - b.x0) * (b.y1 - b.y0);
                int c = bb.CompareTo(aa);
                if (c != 0) return c;
                c = a.y1.CompareTo(b.y1);
                if (c != 0) return -c;
                return a.x0.CompareTo(b.x0);
            });
            return list;
        }

        /// <summary>
        /// TBDY 2018 7.2.8.1: özel deprem etriyesi 135° kanca uç düz boyu, kıvrım son teğetinden
        /// nervürlüde ≥ 6φ ve ≥ 80 mm. TS 500 9.3.2: 135° etriye kancası (iç çap ≥ 4φ; TBDY iç büküm ≥ 5φ).
        /// </summary>
        private static double TbdY2018EtriyeHookExtCm(int diaMm)
        {
            if (diaMm < 6) diaMm = 8;
            double hook = Math.Max(8.0, 6.0 * diaMm / 10.0);
            return Math.Ceiling(hook - 1e-9);
        }

        /// <summary>Açılım kanca düz boyu: 10φ (cm). φ8 → 8, φ10 → 10.</summary>
        private static double EtriyeAcilimKancaCm(int diaMm)
        {
            if (diaMm < 6) diaMm = 8;
            return 10.0 * diaMm / 10.0;
        }

        private static double EtriyeAcilimKesimBoyCm(double w, double h, double hook)
        {
            return Math.Round(2.0 * (w + h) + 2.0 * hook);
        }

        /// <summary>Çiroz açılım 90° kanca: TS 500 9.3.1.b ≥ 12φ.</summary>
        private static double CirozAcilimHook90Cm(int diaMm)
        {
            if (diaMm < 6) diaMm = 8;
            return Math.Ceiling(12.0 * diaMm / 10.0 - 1e-9);
        }

        /// <summary>Donatı merkez açıklığı → 3 cm paspaylı gövde (40−2×3=34).</summary>
        private static double CirozAcilimStemCm(double barCenterSpan)
        {
            double conc = barCenterSpan + 2.0 * (KolonKesitPaspayiCm + KolonKesitEtriyeRadiusCm);
            return Math.Max(4.0, Math.Round(conc - 2.0 * CirozAcilimPaspayiCm));
        }

        private static bool TryParseEtriyeDiaMm(string etriye, out int diaMm)
        {
            diaMm = 8;
            if (string.IsNullOrWhiteSpace(etriye)) return false;
            var m = Regex.Match(etriye, @"[\u00F8\u00D8ØøφΦ]\s*(\d{1,2})");
            if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int d) && d >= 6 && d <= 20)
            {
                diaMm = d;
                return true;
            }
            return false;
        }

        /// <summary>GPR ø8/20/9: iki sayı → büyük ara bölge, küçük sıklaştırma. Tek sayı (ø8/8) → mil boyunca aynı (kiriş içi hariç).</summary>
        private static void ParseKolonEtriyeAralikCm(string etriye, out double sMid, out double sConf, out bool tekAralik)
        {
            sMid = 20.0;
            sConf = 10.0;
            tekAralik = false;
            if (string.IsNullOrWhiteSpace(etriye)) return;
            var nums = new List<double>();
            foreach (Match m in Regex.Matches(etriye, @"/(\d{1,2})"))
            {
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 4 && v <= 30)
                    nums.Add(v);
            }
            if (nums.Count == 1)
            {
                tekAralik = true;
                sConf = sMid = nums[0];
            }
            else if (nums.Count >= 2)
            {
                sMid = Math.Max(nums[0], nums[1]);
                sConf = Math.Min(nums[0], nums[1]);
            }
        }

        /// <summary>TBDY 2018 Şekil 7.3 / 7.3.4.1: sarılma s ≤ min(150 mm, bmin/3, 6φℓ), s ≥ 50 mm.</summary>
        private static double TbdY2018KolonSarilmaSMaxCm(double bMinCm, int diaLongMm)
        {
            double phiCm = Math.Max(diaLongMm, 6) / 10.0;
            double s = 15.0;
            if (bMinCm > 1.0) s = Math.Min(s, bMinCm / 3.0);
            s = Math.Min(s, 6.0 * phiCm);
            if (s < 5.0) s = 5.0;
            return s;
        }

        /// <summary>
        /// Sabit aralık Şekil 7.3 sarılmayı aşarsa sıklaştırmayı ekler (ø10/10 → ø10/10/8).
        /// Perde başlığı yazıları değiştirilmez.
        /// </summary>
        private static string FormatKolonEtriyeYazisiTbdY(
            string etRaw, double bMinCm, int diaLongMm, bool skipSiklastirma, out bool tekAralikCizim)
        {
            ParseKolonEtriyeAralikCm(etRaw, out double sMid, out _, out bool tek);
            string lab = KolonDonatiTableDrawer.FormatEtriyeForTableDisplay(etRaw);
            tekAralikCizim = tek;
            if (skipSiklastirma || !tek || string.IsNullOrWhiteSpace(lab)) return lab;
            double sMax = TbdY2018KolonSarilmaSMaxCm(bMinCm, diaLongMm);
            if (sMid <= sMax + 0.05) return lab;
            int sConf = (int)Math.Floor(sMax + 1e-6);
            if (sConf < 5) sConf = 5;
            if (sConf >= (int)Math.Round(sMid)) return lab;
            tekAralikCizim = false;
            return lab + "/" + sConf.ToString(CultureInfo.InvariantCulture);
        }

        /// TBDY 2018 Şekil 7.3: kolon-kiriş birleşiminde sj ≤ 100 mm (sarılma 6φℓ değil).
        private const int TbdY2018KolonBirlesimSjCm = 10;

        /// <summary>
        /// Dilim boyu L, kod aralığı sCode: adet = ceil(L/s), kopya aralığı L/adet (≥5 cm).
        /// Ör. 40/15 → 3 adet, 13.3 cm. Etiket sCode kalır.
        /// </summary>
        private static bool TryKolonEtriyeAdetAralik(double L, int sCode, out int adet, out double sAct)
        {
            adet = 0;
            sAct = 0;
            if (L < 2.0 || sCode < 1) return false;
            int n = (int)Math.Ceiling(L / sCode - 1e-9);
            if (n < 1) n = 1;
            int nMax = (int)Math.Floor(L / 5.0 + 1e-9);
            if (nMax < 1) return false;
            if (n > nMax) n = nMax;
            adet = n;
            sAct = L / n;
            return sAct >= 4.99;
        }

        private static List<double> UniqueSortedEtriyeZs(IEnumerable<double> zs)
        {
            var zEt = new List<double>();
            if (zs == null) return zEt;
            foreach (double z in zs.OrderBy(v => v))
            {
                if (zEt.Count == 0 || Math.Abs(z - zEt[zEt.Count - 1]) > 1.5)
                    zEt.Add(z);
            }
            return zEt;
        }

        /// <summary>
        /// Artık etriye yalnız kolonun en üst finişinde (zTop−5). Ara kat zTop bu kotun altında kalır.
        /// </summary>
        private static bool IsEnUstKolonFinis(
            double zTop,
            IList<double> zEt,
            IEnumerable<(double zLo, double zHi, int sCm, int diaMm)> bolgeler)
        {
            bool any = false;
            if (bolgeler != null)
            {
                foreach (var b in bolgeler)
                {
                    any = true;
                    if (b.zHi > zTop + 8.0 || b.zLo > zTop + 8.0)
                        return false;
                }
            }
            if (zEt != null)
            {
                for (int i = 0; i < zEt.Count; i++)
                {
                    any = true;
                    if (zEt[i] > zTop + 8.0)
                        return false;
                }
            }
            return any;
        }

        /// <summary>
        /// Görünüş etriye etiketi ile aynı: dilim (za,zb) içinde s_min, adet = ceil(L/s).
        /// </summary>
        private static bool TryEtriyeIntervalAdet(
            double za, double zb,
            IEnumerable<(double zLo, double zHi, int sCm, int diaMm)> bolgeler,
            out int adet, out int sCm, out int diaMm)
        {
            adet = 0;
            sCm = 10;
            diaMm = 8;
            if (zb - za < 2.0) return false;
            int sBest = int.MaxValue;
            if (bolgeler != null)
            {
                foreach (var b in bolgeler)
                {
                    double lo = Math.Max(za, b.zLo);
                    double hi = Math.Min(zb, b.zHi);
                    if (hi - lo < 1.0) continue;
                    if (b.sCm < sBest)
                    {
                        sBest = b.sCm;
                        if (b.diaMm > 0) diaMm = b.diaMm;
                    }
                }
            }
            if (sBest >= 100) return false;
            sCm = sBest;
            return TryKolonEtriyeAdetAralik(zb - za, sBest, out adet, out _);
        }

        /// <summary>
        /// Açılım adedi = görünüşteki dilim etiketleri toplamı (örtüşen bölge toplamı değil).
        /// Dilim, orta noktası [zBot,zTop] içindeyse o kata yazılır.
        /// İlk katta zBot temel içi etriye altına inebilir (kolon / perde başlık); gövde yatay bu aralığı kullanmaz.
        /// </summary>
        private static int SumEtriyeAdetFromGorunusEtiketleri(
            IEnumerable<double> etriyeZs,
            IEnumerable<(double zLo, double zHi, int sCm, int diaMm)> bolgeler,
            double zBot, double zTop,
            out int sCm, out int diaMm)
        {
            sCm = 10;
            diaMm = 8;
            int adet = 0;
            int sMin = int.MaxValue;
            var zEt = UniqueSortedEtriyeZs(etriyeZs);
            for (int i = 0; i < zEt.Count - 1; i++)
            {
                double za = zEt[i], zb = zEt[i + 1];
                double mid = 0.5 * (za + zb);
                if (mid < zBot - 0.5 || mid > zTop + 0.5) continue;
                if (!TryEtriyeIntervalAdet(za, zb, bolgeler, out int n, out int s, out int d))
                    continue;
                adet += n;
                if (s < sMin)
                {
                    sMin = s;
                    sCm = s;
                }
                if (d >= 6) diaMm = d;
            }
            if (adet > 0 && IsEnUstKolonFinis(zTop, zEt, bolgeler))
                adet++;
            return adet;
        }

        /// <summary>Şekil 7.3 min ℓo'yu sıklaştırma aralığının katına büyüt (90, s=8 → 96).</summary>
        private static double BuyutSarilmaLoKat(double loMin, int sCm, double loMax)
        {
            if (sCm < 1 || loMin < 1.0) return loMin;
            int n = (int)Math.Ceiling(loMin / sCm - 1e-9);
            if (n < 1) n = 1;
            double lo = n * (double)sCm;
            if (lo <= loMax + 0.05) return lo;
            return loMin;
        }

        private static string FormatKolonEtriyeOlcuEtiket(int adet, int diaMm, int sCode)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}\u00F8{1}/{2}", adet, diaMm, sCode);
        }

        private static string FormatPerdeYatayOlcuEtiket(int adet, int diaMm, int sCode, string rol)
        {
            string core = string.Format(CultureInfo.InvariantCulture, "2x{0}\u00F8{1}/{2}", adet, diaMm, sCode);
            if (string.IsNullOrWhiteSpace(rol)) return core;
            return core + " (" + rol + ")";
        }

        private static int KolonEtriyeBolgeSMin(
            IEnumerable<(double zLo, double zHi, int sCm, int diaMm)> bolgeler,
            double za,
            double zb,
            out int diaMm)
        {
            diaMm = 8;
            int sBest = int.MaxValue;
            if (bolgeler == null) return 8;
            if (zb < za) { double t = za; za = zb; zb = t; }
            foreach (var b in bolgeler)
            {
                double lo = Math.Max(za, b.zLo);
                double hi = Math.Min(zb, b.zHi);
                if (hi - lo < 1.0) continue;
                if (b.sCm < sBest)
                {
                    sBest = b.sCm;
                    if (b.diaMm > 0) diaMm = b.diaMm;
                }
            }
            return sBest >= 100 ? 8 : sBest;
        }

        /// <summary>
        /// TBDY Şekil 7.3 bindirme (ℓb) etriyesi: sc ≤ min(150 mm, bmin/3).
        /// </summary>
        private static double TbdY2018KolonLbEtriyeScCm(double bMinCm)
        {
            double s = 15.0;
            if (bMinCm > 1.0) s = Math.Min(s, bMinCm / 3.0);
            if (s < 5.0) s = 5.0;
            return s;
        }

        /// <summary>
        /// TBDY 2018 Şekil 7.3 / 7.3.4: sarılma ℓo ≥ max(1,5 bmax, ℓn/6, 50 cm);
        /// sarılma s ≤ 15 cm, 8φ, bmin/3; orta s0 ≤ 20 cm, bmin/2; birleşim üst s ≤ 10 cm.
        /// İki sarılma arası > 100 cm ise ℓb sınırlarına da etriye; ≤ 100 cm orta bölge şimdilik boş.
        /// </summary>
        private void DrawKolonGorunusEtriyeler(
            Transaction tr,
            BlockTableRecord btr,
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            Func<double, double> X,
            Func<double, double> Y,
            double zDrawBot,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            Action<double, double, double, double, string> Ln,
            List<(double x0, double x1, double z0, double z1)> temelSpans = null,
            List<double> etriyeZs = null,
            List<(double zLo, double zHi, int sCm, int diaMm)> etriyeBolgeler = null,
            bool polygonArmView = false,
            int? onlyFloorIndex = null)
        {
            if (tr == null || btr == null || col == null || stories == null || X == null || Y == null || Ln == null)
                return;
            for (int i = 0; i < stories.Count; i++)
            {
                var st = stories[i];
                if (onlyFloorIndex.HasValue && st.floorIndex != onlyFloorIndex.Value) continue;
                if (st.poly == null || st.poly.IsEmpty) continue;
                Geometry g;
                try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
                catch { g = st.poly; }
                var e = g.EnvelopeInternal;
                if (IsKolonKesitPoligonKesit(g, e)) continue;
                double longCm = Math.Max(e.Width, e.Height);
                double shortCm = Math.Min(e.Width, e.Height);
                if (IsDepremPerdeBoyOrani(longCm, shortCm))
                    continue;
                bool isPerdeBasligi = shortCm > 1.0
                    && longCm < KolonKesitPerdeMinBoyOrani * shortCm - 0.01
                    && (KolonDuseyArmStory(col, st.floorIndex, polygonArmView) || shortCm < KolonKesitPerdeBasligiMaxKenarCm - 0.01);
                int diaLong = 14;
                string etRaw = null;
                if (_kolonDuseyGpr != null && _model?.Floors != null &&
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, st.floorIndex, KdColNo(col, st.floorIndex), out _, out string donati, out string etriye))
                {
                    etRaw = etriye;
                    KolonDonatiTableDrawer.SumKolonKesitDuseyDonatiAdet(donati, out int d);
                    if (d >= 6) diaLong = d;
                }
                ParseKolonEtriyeAralikCm(etRaw, out double sMid, out double sGprConf, out bool tekAralikGpr);
                FormatKolonEtriyeYazisiTbdY(etRaw, shortCm, diaLong, isPerdeBasligi, out bool tekAralik);
                int sSikCm;
                int sMidCm;
                int sLbCm;
                if (isPerdeBasligi)
                {
                    // Perde başlığı: GPR aralığı olduğu gibi, TBDY Şekil 7.3 sıkılaştırması yok.
                    tekAralik = tekAralikGpr;
                    sSikCm = Math.Max(5, (int)Math.Round(sGprConf));
                    sMidCm = Math.Max(5, (int)Math.Round(sMid));
                    sLbCm = sMidCm;
                }
                else
                {
                    double sSik = TbdY2018KolonSarilmaSMaxCm(shortCm, diaLong);
                    if (!tekAralikGpr) sSik = Math.Min(sSik, sGprConf);
                    sSikCm = Math.Max(5, (int)Math.Floor(sSik + 1e-6));
                    int s0MaxCm = Math.Max(5, (int)Math.Floor(Math.Min(20.0, shortCm * 0.5) + 1e-6));
                    sMidCm = Math.Max(5, (int)Math.Round(sMid));
                    if (sMidCm > s0MaxCm) sMidCm = s0MaxCm;
                    sLbCm = Math.Min(sMidCm, Math.Max(5, (int)Math.Floor(TbdY2018KolonLbEtriyeScCm(shortCm) + 1e-6)));
                }
                if (KolonDuseySettings.TumKolonSiklastir)
                {
                    // Formda «Tüm kolon sıklaştırılsın»: kat boyunca tek bölge, sarılma aralığı.
                    tekAralik = true;
                    sMidCm = sSikCm;
                    sLbCm = sSikCm;
                }
                int diaEt = 10;
                TryParseEtriyeDiaMm(etRaw, out diaEt);
                // Kolon-kiriş birleşim bölgesi: normal sj = 10 cm; formda «Sıklaştırılsın» ise sarılma aralığı (≤ 10 cm).
                int sBirlesimCm = KolonDuseySettings.KirisBolgesiSiklastir
                    ? Math.Min(sSikCm, TbdY2018KolonBirlesimSjCm)
                    : TbdY2018KolonBirlesimSjCm;

                double z0 = i == 0 ? zDrawBot : st.zBot;
                double zSoff = KolonNetYukseklikUstKot(beamRuns, st.lo, st.hi, z0, st.zTop);
                if (zSoff > st.zTop) zSoff = st.zTop;
                if (zSoff < z0 + 10.0) zSoff = st.zTop;
                double zEtTop = KolonKirisEnYuksekObaKot(beamRuns, st.lo, st.hi, z0, st.zTop);
                if (zEtTop > st.zTop) zEtTop = st.zTop;
                if (zEtTop < z0 + 10.0) zEtTop = zSoff;
                if (zEtTop < zSoff) zEtTop = zSoff;
                double hn = Math.Max(zSoff - z0, 1.0);
                double bMax = Math.Max(st.hi - st.lo, shortCm);
                double lo = Math.Max(1.5 * bMax, Math.Max(hn / 6.0, 50.0));
                if (lo > hn * 0.45) lo = hn * 0.45;
                if (lo < 15.0) lo = Math.Min(15.0, hn * 0.4);
                // Alt sıklaştırma: Şekil 7.3 min ℓo, etriye aralığının katına büyüt (90/8 → 96).
                double loAlt = BuyutSarilmaLoKat(lo, sSikCm, Math.Max(lo, hn - lo));
                // Üst sıklaştırma üstü: en yüksek kiriş obası. Altı eski ℓo, yükseklik s katına alta kayar.
                double zUstTop = zEtTop;
                double zUstBot = zSoff - lo;
                double hUst = Math.Max(zUstTop - zUstBot, lo);
                double hUstMax = Math.Max(hUst, zUstTop - (z0 + loAlt));
                hUst = BuyutSarilmaLoKat(hUst, sSikCm, hUstMax);
                zUstBot = zUstTop - hUst;
                if (zUstBot < z0 + loAlt)
                    zUstBot = z0 + loAlt;

                double lb = Ts500KenetlenmeLbCm(diaLong, _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0, _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0);
                double lap = CeilTo5Cm(Math.Max(lb, 30.0));
                KolonOrtUcdeBindirme(z0, zSoff, lap, out double zSpBot, out double zSpTop);

                var barXs = KolonDuseyArmStory(col, st.floorIndex, polygonArmView)
                    ? CollectPoligonArmGorunusBars(
                        TryGetKolonFloorPolygon(st.floorIndex, KdCol(col, st.floorIndex)) ?? st.poly,
                        st.poly, rot, st.floorIndex, KdColNo(col, st.floorIndex))
                        .Select(b => b.x).ToList()
                    : GetKolonGorunusLongFaceBarXs(g, st.floorIndex, KdColNo(col, st.floorIndex));
                double xBarLo = st.lo + KolonKesitPaspayiCm + KolonKesitDuseyDonatiRadiusCm;
                double xBarHi = st.hi - KolonKesitPaspayiCm - KolonKesitDuseyDonatiRadiusCm;
                if (barXs != null && barXs.Count > 0)
                {
                    xBarLo = barXs.Min();
                    xBarHi = barXs.Max();
                }
                double x0 = X(xBarLo - 1.0);
                double x1 = X(xBarHi + 1.0);
                if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }

                var sabitZs = new List<double>();
                bool isLastStory = i == stories.Count - 1;
                void Et(double z)
                {
                    double zDraw = z;
                    if (isLastStory && z >= st.zTop - 2.5)
                        zDraw = st.zTop - 5.0;
                    if (zDraw < z0 - 1.0) return;
                    bool katCizgisi = !isLastStory && z >= st.zTop - 2.5;
                    if (!katCizgisi)
                        Ln(x0, Y(zDraw), x1, Y(zDraw), LayerEtriye);
                    etriyeZs?.Add(zDraw);
                    sabitZs.Add(zDraw);
                }

                if (tekAralik)
                {
                    // GPR sabit aralık ve sıklaştırma eklenmedi: kolon altı + en yüksek kiriş obası.
                    Et(z0);
                    if (Math.Abs(zEtTop - z0) >= 1.5)
                        Et(zEtTop);
                }
                else
                {
                    var zs = new List<double> { z0, zUstTop };
                    double ortaCm = zUstBot - (z0 + loAlt);
                    // İki sarılma arası ≥ 40 cm: alt sarılma üstü + üst sarılma altı sabit etriye.
                    if (ortaCm >= 40.0)
                    {
                        zs.Add(z0 + loAlt);
                        zs.Add(zUstBot);
                    }
                    // İki sarılma arası > 100 cm: bindirme (ℓb) sınırlarına da etriye.
                    double sLbEt = TbdY2018KolonLbEtriyeScCm(shortCm);
                    if (ortaCm > 100.0 && sMid > sLbEt + 0.05)
                    {
                        if (zSpBot - (z0 + loAlt) >= 40.0)
                            zs.Add(zSpBot);
                        if (zUstBot - zSpTop >= 40.0)
                            zs.Add(zSpTop);
                    }
                    zs.Sort();
                    double lastZ = double.NaN;
                    foreach (double z in zs)
                    {
                        if (z < z0 - 0.01 || z > zEtTop + 0.01) continue;
                        if (!double.IsNaN(lastZ) && Math.Abs(z - lastZ) < 1.5) continue;
                        lastZ = z;
                        Et(z);
                    }
                }

                if (st.zTop > zUstTop + 1.5)
                    Et(st.zTop);

                if (i == 0 && temelSpans != null && temelSpans.Count > 0)
                {
                    // TBDY 2018 7.3.4.1: temelin içinde ≥ bmin; çanakta çanak yüksekliği boyunca.
                    // Üst kot = hatıl/subasman (z0); derinlik temel üstünden ölçülür.
                    double zTu = temelSpans.Max(t => t.z1);
                    double zTb = temelSpans.Min(t => t.z0);
                    double zCover = zTb + 5.0;
                    if (z0 - zCover >= 8.0)
                    {
                        FloorInfo fl = (_model?.Floors != null && st.floorIndex >= 0 && st.floorIndex < _model.Floors.Count)
                            ? _model.Floors[st.floorIndex] : null;
                        bool canak = KolonOtururTekilTemel(st.poly, fl);
                        double hNeed = canak ? (zTu - zCover) : shortCm;
                        double zEnd = zTu - hNeed;
                        if (zEnd < zCover) zEnd = zCover;
                        ParseKolonEtriyeAralikCm(etRaw, out _, out double sGprConfFond, out _);
                        double sUse;
                        if (isPerdeBasligi)
                            sUse = sGprConfFond > 1.0 ? sGprConfFond : sMid;
                        else
                        {
                            sUse = TbdY2018KolonSarilmaSMaxCm(shortCm, diaLong);
                            if (!tekAralikGpr) sUse = Math.Min(sUse, sGprConfFond);
                        }
                        int sCm = Math.Max(5, (int)Math.Floor(sUse + 1e-6));
                        var fondZs = new List<double> { z0 };
                        double zFondBotEt = double.NaN;
                        for (double z = z0 - sCm; z >= zEnd - 0.05; z -= sCm)
                        {
                            if (z < zCover - 0.05) break;
                            Ln(x0, Y(z), x1, Y(z), LayerEtriye);
                            fondZs.Add(z);
                            zFondBotEt = z;
                        }
                        if (!double.IsNaN(zFondBotEt))
                        {
                            etriyeZs?.Add(zFondBotEt);
                            if (zTu < z0 - 0.5)
                                etriyeZs?.Add(zTu);
                            etriyeBolgeler?.Add((zFondBotEt, z0, sSikCm, diaEt));
                        }
                        // Hatıl/subasman + temel: solda ardışık etriye aralık ölçüleri.
                        DrawTemelBolgeEtriyeKopyaOlculeri(tr, btr, X, Y, st.lo, fondZs, zTu);
                    }
                }

                if (!isLastStory)
                    etriyeZs?.Add(st.zTop);
                if (etriyeBolgeler != null)
                {
                    if (tekAralik)
                    {
                        etriyeBolgeler.Add((z0, st.zTop, sMidCm, diaEt));
                        if (!isPerdeBasligi)
                        {
                            if (zSpTop > zSpBot + 1.0)
                                etriyeBolgeler.Add((zSpBot, zSpTop, sLbCm, diaEt));
                            if (st.zTop > zSoff + 1.0)
                                etriyeBolgeler.Add((zSoff, st.zTop, sBirlesimCm, diaEt));
                        }
                    }
                    else
                    {
                        etriyeBolgeler.Add((z0, z0 + loAlt, sSikCm, diaEt));
                        if (zUstBot > z0 + loAlt + 1.0)
                            etriyeBolgeler.Add((z0 + loAlt, zUstBot, sMidCm, diaEt));
                        if (zSpTop > zSpBot + 1.0)
                            etriyeBolgeler.Add((zSpBot, zSpTop, sLbCm, diaEt));
                        etriyeBolgeler.Add((zUstBot, zUstTop, sSikCm, diaEt));
                        if (st.zTop > zUstTop + 1.0)
                            etriyeBolgeler.Add((zUstTop, st.zTop, sBirlesimCm, diaEt));
                    }
                }
                DrawKolonEtriyeSabitKopyalar(tr, btr, X, Y, Ln, x0, x1, st.lo, sabitZs, etriyeBolgeler);
            }
        }

        /// <summary>
        /// TBDY 2018 7.6.4–7.6.5: kolon etriye şeması (hepsi değil). Uç ℓu’da s_son, gövde web’de s_2.
        /// </summary>
        private void DrawPerdeGorunusEtriyeler(
            Transaction tr,
            BlockTableRecord btr,
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            Func<double, double> X,
            Func<double, double> Y,
            double zDrawBot,
            List<(double x0, double x1, double zb, double zt)> beamRuns,
            Action<double, double, double, double, string> Ln,
            List<(double x0, double x1, double z0, double z1)> temelSpans,
            List<double> etriyeZs,
            List<(double zLo, double zHi, int sCm, int diaMm)> etriyeBolgeler,
            List<(double zLo, double zHi, int sCm, int diaMm)> govdeYatayBolgeler = null,
            bool polygonArmView = false,
            int? onlyFloorIndex = null)
        {
            if (tr == null || btr == null || col == null || stories == null || X == null || Y == null || Ln == null)
                return;
            double prevSplitL = double.NaN;
            double prevSplitR = double.NaN;
            for (int i = 0; i < stories.Count; i++)
            {
                var st = stories[i];
                if (onlyFloorIndex.HasValue && st.floorIndex != onlyFloorIndex.Value) continue;
                if (st.poly == null || st.poly.IsEmpty) continue;
                Geometry g;
                try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
                catch { g = st.poly; }
                var e = g.EnvelopeInternal;
                if (IsKolonKesitPoligonKesit(g, e)) continue;
                double longCm = Math.Max(e.Width, e.Height);
                double shortCm = Math.Min(e.Width, e.Height);
                if (!IsDepremPerdeBoyOrani(longCm, shortCm)) continue;

                string etRaw = null;
                if (_kolonDuseyGpr != null && _model?.Floors != null)
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                        _kolonDuseyGpr, _model.Floors, st.floorIndex, KdColNo(col, st.floorIndex), out _, out _, out etRaw);
                ParsePerdeEtriyeAralikCm(etRaw, out double sGovde, out double sUc);
                int sUcCm = Math.Max(5, (int)Math.Round(sUc));
                int sGvCm = Math.Max(5, (int)Math.Round(sGovde));
                int diaEt = 8;
                TryParseEtriyeDiaMm(etRaw, out diaEt);

                double lu = ResolvePerdeUcBolgeLuCm(longCm, shortCm, st.floorIndex, KdColNo(col, st.floorIndex));
                double z0 = i == 0 ? zDrawBot : st.zBot;
                double z1 = st.zTop;
                bool isLastStory = i == stories.Count - 1;
                if (isLastStory) z1 = st.zTop - 5.0;
                if (z1 <= z0 + 8.0) z1 = st.zTop;

                double splitL = st.lo + lu;
                double splitR = st.hi - lu;
                List<(double x, int dia)> faceBars;
                if (KolonDuseyArmStory(col, st.floorIndex, polygonArmView))
                {
                    Geometry fullF = TryGetKolonFloorPolygon(st.floorIndex, KdCol(col, st.floorIndex)) ?? st.poly;
                    faceBars = CollectPoligonArmGorunusBars(
                        fullF, st.poly, rot, st.floorIndex, KdColNo(col, st.floorIndex),
                        out double armL, out double armR, out bool haveLu);
                    if (haveLu)
                    {
                        splitL = armL;
                        splitR = armR;
                    }
                }
                else
                    faceBars = CollectPerdeGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));

                // İlk katta başlık izi temel üstüne iner; gövde yatay temel üstünden başlar (temel içine girmez).
                double zBaslikBot = z0;
                double zGvBot = z0;
                if (i == 0 && temelSpans != null && temelSpans.Count > 0)
                {
                    double zTu = temelSpans.Max(t => t.z1);
                    zGvBot = zTu;
                    if (zTu < z0 - 0.5)
                    {
                        zBaslikBot = zTu;
                        // Ölçü dilimini temel üstünde ayır: alt dilim yalnız başlık, gövde etiketi oraya düşmesin.
                        etriyeZs?.Add(zTu);
                    }
                }
                double xBasL = X(splitL);
                double xBasR = X(splitR);
                Ln(xBasL, Y(zBaslikBot), xBasL, Y(st.zTop), LayerKesitGorunus);
                Ln(xBasR, Y(zBaslikBot), xBasR, Y(st.zTop), LayerKesitGorunus);
                if (!double.IsNaN(prevSplitL) && Math.Abs(prevSplitL - splitL) > 1.0)
                    Ln(X(prevSplitL), Y(z0), xBasL, Y(z0), LayerKesitGorunus);
                if (!double.IsNaN(prevSplitR) && Math.Abs(prevSplitR - splitR) > 1.0)
                    Ln(X(prevSplitR), Y(z0), xBasR, Y(z0), LayerKesitGorunus);
                prevSplitL = splitL;
                prevSplitR = splitR;

                double pasBar = KolonKesitPaspayiCm;
                double radBar = KolonKesitDuseyDonatiRadiusCm;
                double lLo = st.lo + pasBar + radBar;
                double lHi = splitL - pasBar - radBar;
                double rLo = splitR + pasBar + radBar;
                double rHi = st.hi - pasBar - radBar;
                if (faceBars != null && faceBars.Count > 0)
                {
                    var leftXs = new List<double>();
                    var rightXs = new List<double>();
                    foreach (var b in faceBars)
                    {
                        if (b.x <= splitL + 0.8) leftXs.Add(b.x);
                        if (b.x >= splitR - 0.8) rightXs.Add(b.x);
                    }
                    if (leftXs.Count > 0)
                    {
                        lLo = leftXs.Min();
                        lHi = leftXs.Max();
                    }
                    if (rightXs.Count > 0)
                    {
                        rLo = rightXs.Min();
                        rHi = rightXs.Max();
                    }
                }
                if (lHi < lLo) lHi = lLo;
                if (rHi < rLo) rHi = rLo;
                // Başlık dış donatılarının 1 cm dışı (kolon görünüşü ile aynı).
                double xUcL0 = X(lLo - 1.0);
                double xUcL1 = X(lHi + 1.0);
                double xUcR0 = X(rLo - 1.0);
                double xUcR1 = X(rHi + 1.0);
                if (xUcL1 < xUcL0) { double t = xUcL0; xUcL0 = xUcL1; xUcL1 = t; }
                if (xUcR1 < xUcR0) { double t = xUcR0; xUcR0 = xUcR1; xUcR1 = t; }

                void UcEt(double z)
                {
                    Ln(xUcL0, Y(z), xUcL1, Y(z), LayerEtriye);
                    Ln(xUcR0, Y(z), xUcR1, Y(z), LayerEtriye);
                }

                UcEt(z0);
                UcEt(z1);
                etriyeZs?.Add(z0);
                etriyeZs?.Add(z1);
                if (!isLastStory)
                    etriyeZs?.Add(st.zTop);
                if (etriyeBolgeler != null)
                    etriyeBolgeler.Add((z0, st.zTop, sUcCm, diaEt));
                // Gövde yatay: temel üstünden (veya z0) kat üstüne — temel içi yok.
                govdeYatayBolgeler?.Add((zGvBot, st.zTop, sGvCm, diaEt));

                var bolUc = new List<(double zLo, double zHi, int sCm, int diaMm)> { (z0, z1, sUcCm, diaEt) };
                DrawPerdeEtriyeSabitKopyalar(tr, btr, X, Y, st.lo, new List<double> { z0, z1 }, bolUc, UcEt, kopyaOlcu: true);

                if (i == 0 && temelSpans != null && temelSpans.Count > 0)
                {
                    // TBDY 2018 7.3.4.1: temelin içinde ≥ bmin; çanakta çanak yüksekliği boyunca.
                    // Üst kot = hatıl/subasman (z0); derinlik temel üstünden ölçülür.
                    double zTu = temelSpans.Max(t => t.z1);
                    double zTb = temelSpans.Min(t => t.z0);
                    double zCover = zTb + 5.0;
                    if (z0 - zCover >= 8.0)
                    {
                        FloorInfo fl = (_model?.Floors != null && st.floorIndex >= 0 && st.floorIndex < _model.Floors.Count)
                            ? _model.Floors[st.floorIndex] : null;
                        bool canak = KolonOtururTekilTemel(st.poly, fl);
                        double hNeed = canak ? (zTu - zCover) : shortCm;
                        double zEnd = zTu - hNeed;
                        if (zEnd < zCover) zEnd = zCover;
                        int sCm = sUcCm;
                        var fondZs = new List<double> { z0 };
                        double zFondBotEt = double.NaN;
                        for (double z = z0 - sCm; z >= zEnd - 0.05; z -= sCm)
                        {
                            if (z < zCover - 0.05) break;
                            UcEt(z);
                            fondZs.Add(z);
                            zFondBotEt = z;
                        }
                        if (!double.IsNaN(zFondBotEt))
                        {
                            etriyeZs?.Add(zFondBotEt);
                            if (zTu < z0 - 0.5)
                                etriyeZs?.Add(zTu);
                            etriyeBolgeler?.Add((zFondBotEt, z0, sUcCm, diaEt));
                        }
                        // Hatıl/subasman + temel: solda ardışık etriye aralık ölçüleri.
                        DrawTemelBolgeEtriyeKopyaOlculeri(tr, btr, X, Y, st.lo, fondZs, zTu);
                    }
                }

                DrawPerdeGorunusGovdeYataySematik(tr, btr, X, Y, Ln, st.lo, st.hi, zGvBot, z1, sUcCm, sGvCm);
            }
        }

        /// <summary>GPR gövde/uç aralığı; form «Gövde yatay en büyük aralık» açıksa gövde yatay o değere sınırlanır.</summary>
        private static void ParsePerdeEtriyeAralikCm(string etriye, out double sGovde, out double sUc)
        {
            ParsePerdeEtriyeAralikHamCm(etriye, out sGovde, out sUc);
            sGovde = KolonDuseySettings.EtkinGovdeYatayMaxCm(sGovde);
        }

        /// <summary>GPR φ8/[13]/8: köşeli parantez gövde aralığı; çap sonrası ilk sayı gövde yatay, son sayı uç etriye.</summary>
        private static void ParsePerdeEtriyeAralikHamCm(string etriye, out double sGovde, out double sUc)
        {
            sGovde = 15.0;
            sUc = 8.0;
            if (string.IsNullOrWhiteSpace(etriye)) return;
            string s = etriye.Replace("[", string.Empty).Replace("]", string.Empty);
            var m = Regex.Match(s,
                @"[\u00F8\u00D8ØøφΦ]?\s*\d{1,2}\s*/\s*(\d{1,2})(?:\s*/\s*(\d{1,2}))?");
            if (!m.Success)
            {
                var nums = new List<double>();
                foreach (Match n in Regex.Matches(s, @"/(\d{1,2})"))
                {
                    if (int.TryParse(n.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) && v >= 4 && v <= 30)
                        nums.Add(v);
                }
                if (nums.Count == 1)
                    sGovde = sUc = nums[0];
                else if (nums.Count >= 2)
                {
                    sGovde = nums[0];
                    sUc = nums[nums.Count - 1];
                }
                return;
            }
            if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a) && a >= 4 && a <= 30)
                sGovde = a;
            if (m.Groups[2].Success &&
                int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int b) && b >= 4 && b <= 30)
                sUc = b;
            else
                sUc = sGovde;
        }

        /// <summary>
        /// Görünüş gövde yatay: uç etriye orta kopyasının biraz altında 3 şematik çubuk + aralarında kopya ölçü.
        /// Kesit gibi perde kenarından 7 cm’ye kadar uzar.
        /// </summary>
        private void DrawPerdeGorunusGovdeYataySematik(
            Transaction tr,
            BlockTableRecord btr,
            Func<double, double> X,
            Func<double, double> Y,
            Action<double, double, double, double, string> Ln,
            double lo,
            double hi,
            double z0,
            double z1,
            int sUcCm,
            int sGvCm)
        {
            if (tr == null || btr == null || X == null || Y == null || Ln == null) return;
            if (z1 <= z0 + 20.0 || sGvCm < 4) return;
            double gLo = lo + PerdeKesitYatayKenarCm;
            double gHi = hi - PerdeKesitYatayKenarCm;
            if (gHi < gLo) { double t = gLo; gLo = gHi; gHi = t; }
            if (gHi - gLo < 8.0) return;

            double zMid = 0.5 * (z0 + z1);
            double sActUc = sUcCm;
            if (z1 - z0 > 180.0 && TryKolonEtriyeAdetAralik(z1 - z0, sUcCm, out _, out double sA) && sA >= 5.0)
                sActUc = sA;
            const double gapCm = 10.0;
            double zHiGv = zMid - sActUc - gapCm;
            double zMidGv = zHiGv - sGvCm;
            double zLoGv = zMidGv - sGvCm;
            double zBotLimit = z0 + sActUc + 4.0;
            if (zLoGv < zBotLimit)
            {
                double shift = zBotLimit - zLoGv;
                zLoGv += shift;
                zMidGv += shift;
                zHiGv += shift;
            }
            if (zHiGv > z1 - 4.0 || zLoGv < z0 + 2.0) return;

            double x0 = X(gLo);
            double x1 = X(gHi);
            if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }
            Ln(x0, Y(zLoGv), x1, Y(zLoGv), LayerDonatiGovde);
            Ln(x0, Y(zMidGv), x1, Y(zMidGv), LayerDonatiGovde);
            Ln(x0, Y(zHiGv), x1, Y(zHiGv), LayerDonatiGovde);
            double olcuX = 0.5 * (gLo + gHi);
            DrawKolonEtriyeKopyaOlcu(tr, btr, X, Y, olcuX, zLoGv, zMidGv);
            DrawKolonEtriyeKopyaOlcu(tr, btr, X, Y, olcuX, zMidGv, zHiGv);
        }

        /// <summary>Perde başlığı: Hcr / kademeli geçiş / normal.</summary>
        private enum PerdeBaslikZone
        {
            Critical = 0,
            Transition = 1,
            Normal = 2
        }

        /// <summary>Kritik→normal ℓu farkı bu eşiği aşarsa geçiş katı uygulanır (cm).</summary>
        private const double PerdeBaslikGecisMinFarkCm = 20.0;

        private static double ClampPerdeUcBolgeLuCm(double luRaw, double lw, double bw)
        {
            double lu = luRaw;
            if (lu < 40.0) lu = 40.0;
            double maxLu = (lw - Math.Max(10.0, bw)) * 0.5;
            if (maxLu < bw) maxLu = lw * 0.45;
            if (lu > maxLu) lu = maxLu;
            if (lu < 8.0) lu = 8.0;
            return lu;
        }

        private static void ComputePerdeUcBolgeLuPairCm(
            double lw, double bw, out double luHcr, out double luNormal)
        {
            luHcr = ClampPerdeUcBolgeLuCm(Math.Max(2.0 * bw, 0.2 * lw), lw, bw);
            luNormal = ClampPerdeUcBolgeLuCm(Math.Max(bw, 0.1 * lw), lw, bw);
        }

        /// <summary>Hcr sonrası (kotça) ilk N kat geçiş adayı; ℓu farkı ≤ 20 cm ise Normal sayılır.</summary>
        private PerdeBaslikZone ResolvePerdeBaslikZone(double lw, double bw, int floorIndex, int colNo)
        {
            if (KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                    _kolonDuseyGprHcr, _model?.Floors, floorIndex, colNo))
                return PerdeBaslikZone.Critical;

            KolonDuseySettings.EnsureLoaded();
            if (!KolonDuseySettings.BaslikGecisAktif || KolonDuseySettings.BaslikGecisKatSayisi < 1)
                return PerdeBaslikZone.Normal;
            if (!IsPerdeBaslikGecisPozisyon(floorIndex, colNo, KolonDuseySettings.BaslikGecisKatSayisi))
                return PerdeBaslikZone.Normal;

            ComputePerdeUcBolgeLuPairCm(lw, bw, out double luH, out double luN);
            if (luH - luN <= PerdeBaslikGecisMinFarkCm + 1e-6)
                return PerdeBaslikZone.Normal;
            return PerdeBaslikZone.Transition;
        }

        /// <summary>
        /// Son Hcr katının üstündeki (kot artan) ilk N katta mı?
        /// Hcr yoksa veya bu kat Hcr ise false.
        /// </summary>
        private bool IsPerdeBaslikGecisPozisyon(int floorIndex, int colNo, int gecisKatSayisi)
        {
            if (_model?.Floors == null || colNo < 1 || gecisKatSayisi < 1) return false;
            if (floorIndex < 0 || floorIndex >= _model.Floors.Count) return false;
            if (KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                    _kolonDuseyGprHcr, _model.Floors, floorIndex, colNo))
                return false;

            int lastHcrFi = -1;
            double lastHcrElev = double.NegativeInfinity;
            for (int i = 0; i < _model.Floors.Count; i++)
            {
                var fl = _model.Floors[i];
                if (fl == null) continue;
                if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                        _kolonDuseyGprHcr, _model.Floors, i, colNo))
                    continue;
                if (fl.ElevationM >= lastHcrElev - 1e-9)
                {
                    lastHcrElev = fl.ElevationM;
                    lastHcrFi = i;
                }
            }
            if (lastHcrFi < 0) return false;

            var above = new List<(int fi, double elev)>();
            for (int i = 0; i < _model.Floors.Count; i++)
            {
                var fl = _model.Floors[i];
                if (fl == null) continue;
                if (fl.ElevationM <= lastHcrElev + 1e-9) continue;
                if (KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                        _kolonDuseyGprHcr, _model.Floors, i, colNo))
                    continue;
                above.Add((i, fl.ElevationM));
            }
            if (above.Count == 0) return false;
            above.Sort((a, b) => a.elev.CompareTo(b.elev));
            int n = Math.Min(gecisKatSayisi, above.Count);
            for (int k = 0; k < n; k++)
            {
                if (above[k].fi == floorIndex) return true;
            }
            return false;
        }

        /// <summary>Başlık ρ: Hcr 0.002, normal 0.001, geçiş (0.002+0.001)/2.</summary>
        private double ResolvePerdeBaslikRho(double lw, double bw, int floorIndex, int colNo)
        {
            switch (ResolvePerdeBaslikZone(lw, bw, floorIndex, colNo))
            {
                case PerdeBaslikZone.Critical: return 0.002;
                case PerdeBaslikZone.Transition: return 0.0015;
                default: return 0.001;
            }
        }

        private double ResolvePerdeBaslikRho(Envelope e, int floorIndex, int colNo)
        {
            if (e == null) return 0.001;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            return ResolvePerdeBaslikRho(lw, bw, floorIndex, colNo);
        }

        /// <summary>
        /// Geçiş katında uç donatı As enterpolasyonu: son Hcr + ilk tam normal kat As ortası,
        /// çap = ikisinin büyüğü, adet = ⌈As/aφ⌉.
        /// </summary>
        private bool TryInterpolatePerdeBaslikGecisUcDonati(
            double lw, double bw, int floorIndex, int colNo,
            ref int ucPerLayer, ref int ucDia)
        {
            if (ResolvePerdeBaslikZone(lw, bw, floorIndex, colNo) != PerdeBaslikZone.Transition)
                return false;
            if (_kolonDuseyGpr == null || _model?.Floors == null) return false;
            if (!TryGetPerdeBaslikGecisAsFloorPair(colNo, out int hcrFi, out int normFi))
                return false;

            if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, hcrFi, colNo, out _, out string dH, out _) ||
                !KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(dH, out int nH, out int diaH, out _, out _))
                return false;
            if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, normFi, colNo, out _, out string dN, out _) ||
                !KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(dN, out int nN, out int diaN, out _, out _))
                return false;
            if (nH < 1 || nN < 1) return false;
            if (diaH < 6) diaH = 14;
            if (diaN < 6) diaN = 14;

            double asH = nH * Math.PI * diaH * diaH / 400.0;
            double asN = nN * Math.PI * diaN * diaN / 400.0;
            double asT = 0.5 * (asH + asN);
            int diaT = Math.Max(diaH, diaN);
            double aBar = Math.PI * diaT * diaT / 400.0;
            if (aBar < 0.05) aBar = 1.54;
            int nT = (int)Math.Ceiling(asT / aBar - 1e-9);
            if (nT < 4) nT = 4;
            if ((nT & 1) != 0) nT++;
            ucPerLayer = nT;
            ucDia = BaslikMinCapMm(diaT);
            return true;
        }

        /// <summary>Son Hcr katı + geçiş bloğundan sonraki ilk normal kat (As enterpolasyonu).</summary>
        private bool TryGetPerdeBaslikGecisAsFloorPair(int colNo, out int hcrFi, out int normFi)
        {
            hcrFi = -1;
            normFi = -1;
            if (_model?.Floors == null || colNo < 1) return false;
            KolonDuseySettings.EnsureLoaded();
            int nGecis = Math.Max(1, KolonDuseySettings.BaslikGecisKatSayisi);

            double lastHcrElev = double.NegativeInfinity;
            for (int i = 0; i < _model.Floors.Count; i++)
            {
                var fl = _model.Floors[i];
                if (fl == null) continue;
                if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                        _kolonDuseyGprHcr, _model.Floors, i, colNo))
                    continue;
                if (fl.ElevationM >= lastHcrElev - 1e-9)
                {
                    lastHcrElev = fl.ElevationM;
                    hcrFi = i;
                }
            }
            if (hcrFi < 0) return false;

            var above = new List<(int fi, double elev)>();
            for (int i = 0; i < _model.Floors.Count; i++)
            {
                var fl = _model.Floors[i];
                if (fl == null) continue;
                if (fl.ElevationM <= lastHcrElev + 1e-9) continue;
                if (KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                        _kolonDuseyGprHcr, _model.Floors, i, colNo))
                    continue;
                above.Add((i, fl.ElevationM));
            }
            if (above.Count == 0) return false;
            above.Sort((a, b) => a.elev.CompareTo(b.elev));
            // Geçiş bloğundan sonraki ilk kat; yetmezse listedeki son kat As referansı.
            int idxNorm = above.Count > nGecis ? nGecis : above.Count - 1;
            normFi = above[idxNorm].fi;
            return normFi >= 0 && normFi != hcrFi;
        }

        private double ResolvePerdeUcBolgeLuCm(double lw, double bw, int floorIndex, int colNo)
        {
            ComputePerdeUcBolgeLuPairCm(lw, bw, out double luHcr, out double luNormal);
            switch (ResolvePerdeBaslikZone(lw, bw, floorIndex, colNo))
            {
                case PerdeBaslikZone.Critical:
                    return luHcr;
                case PerdeBaslikZone.Transition:
                    // Tüm ara katlar aynı: (ℓu,Hcr + ℓu,normal) / 2
                    return 0.5 * (luHcr + luNormal);
                default:
                    return luNormal;
            }
        }

        private void DrawPerdeEtriyeSabitKopyalar(
            Transaction tr,
            BlockTableRecord btr,
            Func<double, double> X,
            Func<double, double> Y,
            double olcuX,
            List<double> sabitZs,
            List<(double zLo, double zHi, int sCm, int diaMm)> bolgeler,
            Action<double> drawAtZ,
            bool kopyaOlcu)
        {
            if (tr == null || btr == null || X == null || Y == null || drawAtZ == null) return;
            if (sabitZs == null || sabitZs.Count < 2) return;
            var zs = sabitZs.Distinct().OrderBy(v => v).ToList();
            var kopyaZs = new List<double>();
            bool Yakin(List<double> src, double z)
            {
                foreach (double d in src)
                    if (Math.Abs(d - z) < 1.5) return true;
                return false;
            }
            void KopyaFrom(double zFrom, double zTo)
            {
                if (Math.Abs(zTo - zFrom) < 1.5) return;
                if (Yakin(zs, zTo)) return;
                if (!Yakin(kopyaZs, zTo))
                {
                    drawAtZ(zTo);
                    kopyaZs.Add(zTo);
                }
                if (kopyaOlcu)
                    DrawKolonEtriyeKopyaOlcu(tr, btr, X, Y, olcuX, zFrom, zTo);
            }
            for (int i = 0; i < zs.Count - 1; i++)
            {
                double za = zs[i], zb = zs[i + 1];
                int sCode = KolonEtriyeBolgeSMin(bolgeler, za, zb, out _);
                if (!TryKolonEtriyeAdetAralik(zb - za, sCode, out _, out double sAct)) continue;
                KopyaFrom(za, za + sAct);
                KopyaFrom(zb, zb - sAct);
                if (zb - za > 180.0)
                {
                    double zMid = 0.5 * (za + zb);
                    if (!Yakin(zs, zMid) && !Yakin(kopyaZs, zMid))
                    {
                        drawAtZ(zMid);
                        kopyaZs.Add(zMid);
                    }
                    KopyaFrom(zMid, zMid - sAct);
                    KopyaFrom(zMid, zMid + sAct);
                }
            }
        }

        /// <summary>Sabit etriyeyi komşu dilimin eşitlenmiş aralığı kadar aşağı/yukarı kopyala; ölçü solda.</summary>
        private void DrawKolonEtriyeSabitKopyalar(
            Transaction tr,
            BlockTableRecord btr,
            Func<double, double> X,
            Func<double, double> Y,
            Action<double, double, double, double, string> Ln,
            double x0,
            double x1,
            double colLo,
            List<double> sabitZs,
            List<(double zLo, double zHi, int sCm, int diaMm)> bolgeler)
        {
            if (tr == null || btr == null || X == null || Y == null || Ln == null) return;
            if (sabitZs == null || sabitZs.Count < 2) return;
            var zs = sabitZs.Distinct().OrderBy(v => v).ToList();
            var kopyaZs = new List<double>();
            bool Yakin(List<double> src, double z)
            {
                foreach (double d in src)
                    if (Math.Abs(d - z) < 1.5) return true;
                return false;
            }
            void KopyaFrom(double zFrom, double zTo)
            {
                if (Math.Abs(zTo - zFrom) < 1.5) return;
                if (Yakin(zs, zTo)) return;
                if (!Yakin(kopyaZs, zTo))
                {
                    Ln(x0, Y(zTo), x1, Y(zTo), LayerEtriye);
                    kopyaZs.Add(zTo);
                }
                DrawKolonEtriyeKopyaOlcu(tr, btr, X, Y, colLo, zFrom, zTo);
            }
            for (int i = 0; i < zs.Count - 1; i++)
            {
                double za = zs[i], zb = zs[i + 1];
                int sCode = KolonEtriyeBolgeSMin(bolgeler, za, zb, out _);
                if (!TryKolonEtriyeAdetAralik(zb - za, sCode, out _, out double sAct)) continue;
                KopyaFrom(za, za + sAct);
                KopyaFrom(zb, zb - sAct);
                // Uzun boş dilim (>180 cm): ortada 3 kopya, dilim aralığı sAct, sol ölçü.
                if (zb - za > 180.0)
                {
                    double zMid = 0.5 * (za + zb);
                    if (!Yakin(zs, zMid) && !Yakin(kopyaZs, zMid))
                    {
                        Ln(x0, Y(zMid), x1, Y(zMid), LayerEtriye);
                        kopyaZs.Add(zMid);
                    }
                    KopyaFrom(zMid, zMid - sAct);
                    KopyaFrom(zMid, zMid + sAct);
                }
            }
        }

        /// <summary>
        /// Görünüşte çizilen düşey donatıların model X konumları (kolon / perde / poligon kol).
        /// DrawKolonGorunusDuseyDonatilar + DrawPerdeGorunusDuseyDonatilar ile aynı seçim.
        /// </summary>
        private List<double> KolonDuseyGorunusBarXs(
            ColumnAxisInfo col,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            int si,
            AffineTransformation rot,
            bool polygonArmView)
        {
            var res = new List<double>();
            if (col == null || stories == null || si < 0 || si >= stories.Count) return res;
            var st = stories[si];
            if (st.poly == null || st.poly.IsEmpty) return res;
            Geometry g;
            try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
            catch { g = st.poly; }
            var e = g.EnvelopeInternal;
            if (IsKolonKesitPoligonKesit(g, e)) return res;
            if (KolonDuseyArmStory(col, st.floorIndex, polygonArmView))
            {
                Geometry fullF = TryGetKolonFloorPolygon(st.floorIndex, KdCol(col, st.floorIndex)) ?? st.poly;
                var arm = CollectPoligonArmGorunusBars(fullF, st.poly, rot, st.floorIndex, KdColNo(col, st.floorIndex));
                for (int k = 0; arm != null && k < arm.Count; k++) res.Add(arm[k].x);
                return res;
            }
            if (IsDepremPerdeBoyOrani(Math.Max(e.Width, e.Height), Math.Min(e.Width, e.Height)))
            {
                var pb = CollectPerdeGorunusLongFaceBars(g, st.floorIndex, KdColNo(col, st.floorIndex));
                for (int k = 0; pb != null && k < pb.Count; k++) res.Add(pb[k].x);
                return res;
            }
            var xs = GetKolonGorunusLongFaceBarXs(g, st.floorIndex, KdColNo(col, st.floorIndex));
            if (xs != null) res.AddRange(xs);
            return res;
        }

        /// <summary>KOLONDUSEY2: görünüş altına düşey donatı ara mesafeleri (ETRIYE_OLCU stili).</summary>
        private void DrawKolonDuseyGorunusDonatiAraOlcu(
            Transaction tr,
            BlockTableRecord btr,
            List<double> barXs,
            Func<double, double> X,
            double yAlt)
        {
            if (tr == null || btr == null || X == null || barXs == null || barXs.Count < 2) return;
            if (!IsFiniteCoord(yAlt)) return;
            var srt = new List<double>(barXs);
            srt.Sort();
            var xs = new List<double>(srt.Count);
            for (int i = 0; i < srt.Count; i++)
            {
                if (!IsFiniteCoord(srt[i])) continue;
                if (xs.Count > 0 && Math.Abs(srt[i] - xs[xs.Count - 1]) < 0.5) continue;
                xs.Add(srt[i]);
            }
            if (xs.Count < 2) return;
            ObjectId dimId = GetOrCreateEtriyeOlcuDimStyle(tr, btr.Database, 10.0);
            double off = KolonDuseyOlcuCizimCm(KolonDuseyGorunusDonatiAraOlcuAltCm);
            double yLine = yAlt - off;
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                double xa = X(xs[i]), xb = X(xs[i + 1]);
                if (!IsFiniteCoord(xa) || !IsFiniteCoord(xb) || xb - xa < 0.5) continue;
                var dim = new AlignedDimension(
                    new Point3d(xa, yAlt, 0),
                    new Point3d(xb, yAlt, 0),
                    new Point3d(0.5 * (xa + xb), yLine, 0),
                    "", dimId)
                {
                    Layer = LayerOlcu,
                    LineWeight = LineWeight.LineWeight020
                };
                try { dim.DimfxlenOn = true; } catch { }
                try { dim.Dimfxlen = off; } catch { }
                try { dim.Dimrnd = 0.1; } catch { }
                try { dim.Dimdec = 1; } catch { }
                try { dim.Dimtdec = 1; } catch { }
                try { dim.Dimzin = 8; } catch { }
                AppendEntity(tr, btr, dim);
            }
        }

        /// <summary>
        /// Temel + hatıl/subasman etriye aralıkları: solda ardışık kopya ölçü.
        /// Temel üstü (zTu) listede yoksa eklenir; böylece hatıl ve temel dilimleri ayrı ölçülür.
        /// </summary>
        private void DrawTemelBolgeEtriyeKopyaOlculeri(
            Transaction tr,
            BlockTableRecord btr,
            Func<double, double> X,
            Func<double, double> Y,
            double olcuX,
            List<double> fondZs,
            double zTemelUst)
        {
            if (tr == null || btr == null || X == null || Y == null || fondZs == null || fondZs.Count < 2)
                return;
            var zs = new List<double>(fondZs);
            if (!double.IsNaN(zTemelUst))
            {
                double zMin = fondZs.Min();
                double zMax = fondZs.Max();
                if (zTemelUst > zMin + 1.0 && zTemelUst < zMax - 1.0)
                {
                    bool has = false;
                    foreach (double z in zs)
                    {
                        if (Math.Abs(z - zTemelUst) < 1.0) { has = true; break; }
                    }
                    if (!has) zs.Add(zTemelUst);
                }
            }
            zs = zs.Distinct().OrderBy(z => z).ToList();
            for (int i = 0; i < zs.Count - 1; i++)
                DrawKolonEtriyeKopyaOlcu(tr, btr, X, Y, olcuX, zs[i], zs[i + 1]);
        }

        /// <summary>Çoğaltılan etriye: solda yalnızca kopya aralığı, zincir toplamı yok.</summary>
        private void DrawKolonEtriyeKopyaOlcu(
            Transaction tr,
            BlockTableRecord btr,
            Func<double, double> X,
            Func<double, double> Y,
            double colLo,
            double zA,
            double zB)
        {
            if (tr == null || btr == null || X == null || Y == null) return;
            if (Math.Abs(zB - zA) < 1.5) return;
            ObjectId dimId = GetOrCreateEtriyeOlcuDimStyle(tr, btr.Database, 10.0);
            double ya = Y(Math.Min(zA, zB));
            double yb = Y(Math.Max(zA, zB));
            double xFace = X(colLo);
            double off = KolonDuseyOlcuCizimCm(20.0);
            double xLine = xFace - off;
            var dim = new AlignedDimension(
                new Point3d(xFace, ya, 0),
                new Point3d(xFace, yb, 0),
                new Point3d(xLine, (ya + yb) * 0.5, 0),
                "", dimId)
            {
                Layer = LayerOlcu,
                LineWeight = LineWeight.LineWeight020
            };
            try { dim.DimfxlenOn = true; } catch { }
            try { dim.Dimfxlen = off; } catch { }
            try { dim.Dimrnd = 0.1; } catch { }
            try { dim.Dimdec = 1; } catch { }
            try { dim.Dimtdec = 1; } catch { }
            try { dim.Dimzin = 8; } catch { }
            AppendEntity(tr, btr, dim);
        }

        private bool KolonOtururTekilTemel(Geometry colPoly, FloorInfo floor)
        {
            if (colPoly == null || colPoly.IsEmpty || _model?.SingleFootings == null) return false;
            foreach (var sf in _model.SingleFootings)
            {
                try
                {
                    var p = SingleFootingModelPoly(sf, floor);
                    if (p != null && !p.IsEmpty && p.Intersects(colPoly)) return true;
                }
                catch { }
            }
            return false;
        }

        private int ResolveKolonDuseyEtriyeDiaMm(int floorIndex, int colNo)
        {
            if (_revizeEtriyeDiaMm >= 6) return _revizeEtriyeDiaMm;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out _, out string etriye) &&
                TryParseEtriyeDiaMm(etriye, out int d))
                return d;
            return 8;
        }

        /// <summary>
        /// TBDY 2018 7.6.3 / Şekil 7.6: perde uç bölgesi.
        /// Kritik yükseklikte ℓu ≥ max(2 bw, 0.2 ℓw); dışında ℓu ≥ max(bw, 0.1 ℓw).
        /// Ayrıca ℓu ≥ 40 cm. Uç/gövde ayrımı KESIT GORUNUS; uçta 4 cm paspayı etriye + 4 köşe donatısı.
        /// Gövde yatay donatısı perde kenarından 7 cm; uç gömmesi &lt; ℓb ise 12φ gönye.
        /// </summary>
        private void DrawPerdeKesitUcBolgeleri(Transaction tr, BlockTableRecord btr, Envelope e, int floorIndex, int colNo, List<(double midX, double w, double h)> acilimBoxes = null, List<(double stem, bool govde)> cirozStems = null)
        {
            if (tr == null || btr == null || e == null) return;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0 || lw < 6.0 * bw - 0.01) return;
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            if (lu < 8.0) return;

            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            double hook = TbdY2018EtriyeHookExtCm(diaMm);
            bool longIsX = e.Width >= e.Height;

            int ucPerLayer = 8, ucDia = 14, govdePerLayer = 0, govdeDia = 12;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donatiRaw, out _) &&
                KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(donatiRaw, out int pUc, out int dUc, out int pGv, out int dGv))
            {
                ucPerLayer = pUc;
                ucDia = BaslikMinCapMm(dUc); // TBDY: perde ucunda en az Ø14
                govdePerLayer = pGv;
                govdeDia = dGv;
            }
            TryInterpolatePerdeBaslikGecisUcDonati(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia);
            if (ucDia < 6) ucDia = 14;
            if (govdeDia < 6) govdeDia = 12;
            ApplyPerdeUstKatEnAz(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia, ref govdePerLayer, ref govdeDia);
            int nUcEnd = Math.Max(4, ucPerLayer);
            double govdeSpan = Math.Max(1.0, lw - 2.0 * lu - 2.0 * pas);
            int nGovdeFace = ResolvePerdeGovdeYuzAdet(govdePerLayer, govdeSpan);

            void Dash(double ax, double ay, double bx, double by)
            {
                var line = new Line(new Point3d(ax, ay, 0), new Point3d(bx, by, 0));
                line.SetDatabaseDefaults();
                line.Layer = LayerKesitGorunus;
                line.LineWeight = LineWeight.LineWeight020;
                AppendEntity(tr, btr, line);
            }

            void UcEtriye(double x0, double y0, double x1, double y1)
            {
                if (x1 < x0)
                {
                    double t = x0; x0 = x1; x1 = t;
                }
                if (y1 < y0)
                {
                    double t = y0; y0 = y1; y1 = t;
                }
                if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return;
                AppendKolonKesitEtriyePline(tr, btr, x0, y0, x1, y1, rad, hook);
                AddKesitEtriyeBox(acilimBoxes, 0.5 * (x0 + x1), x1 - x0, y1 - y0);
            }

            double minInner = 2.0 * rad + 2.0;
            double innerPas = pas;
            if (lu - 2.0 * pas < minInner)
                innerPas = Math.Max(0.0, (lu - minInner) * 0.5);

            ObjectId dimId = GetOrCreateEtriyeOlcuDimStyle(tr, btr.Database, 10.0);
            double offUc = KolonDuseyOlcuCizimCm(PerdeKesitBaslikOlcuOfsetCm);
            void UcDim(Point3d a, Point3d b, Point3d linePt)
            {
                var dim = new AlignedDimension(a, b, linePt, "", dimId)
                {
                    Layer = LayerOlcu,
                    LineWeight = LineWeight.LineWeight020
                };
                try { dim.DimfxlenOn = true; } catch { }
                try { dim.Dimfxlen = offUc; } catch { }
                try { dim.Dimrnd = 0.1; } catch { }
                try { dim.Dimdec = 1; } catch { }
                try { dim.Dimtdec = 1; } catch { }
                try { dim.Dimzin = 8; } catch { }
                AppendEntity(tr, btr, dim);
            }

            if (longIsX)
            {
                Dash(e.MinX + lu, e.MinY, e.MinX + lu, e.MaxY);
                Dash(e.MaxX - lu, e.MinY, e.MaxX - lu, e.MaxY);
                UcEtriye(e.MinX + pas, e.MinY + pas, e.MinX + lu - innerPas, e.MaxY - pas);
                UcEtriye(e.MaxX - lu + innerPas, e.MinY + pas, e.MaxX - pas, e.MaxY - pas);
                UcDim(new Point3d(e.MinX, e.MinY, 0), new Point3d(e.MinX + lu, e.MinY, 0),
                    new Point3d(e.MinX + lu * 0.5, e.MinY - offUc, 0));
                UcDim(new Point3d(e.MaxX - lu, e.MinY, 0), new Point3d(e.MaxX, e.MinY, 0),
                    new Point3d(e.MaxX - lu * 0.5, e.MinY - offUc, 0));
            }
            else
            {
                Dash(e.MinX, e.MinY + lu, e.MaxX, e.MinY + lu);
                Dash(e.MinX, e.MaxY - lu, e.MaxX, e.MaxY - lu);
                UcEtriye(e.MinX + pas, e.MinY + pas, e.MaxX - pas, e.MinY + lu - innerPas);
                UcEtriye(e.MinX + pas, e.MaxY - lu + innerPas, e.MaxX - pas, e.MaxY - pas);
                UcDim(new Point3d(e.MinX, e.MinY, 0), new Point3d(e.MinX, e.MinY + lu, 0),
                    new Point3d(e.MinX - offUc, e.MinY + lu * 0.5, 0));
                UcDim(new Point3d(e.MinX, e.MaxY - lu, 0), new Point3d(e.MinX, e.MaxY, 0),
                    new Point3d(e.MinX - offUc, e.MaxY - lu * 0.5, 0));
            }

            double kenar = PerdeKesitYatayKenarCm;
            double x0 = e.MinX + kenar, x1 = e.MaxX - kenar;
            double y0 = e.MinY + kenar, y1 = e.MaxY - kenar;
            if (x1 - x0 > 10.0 && y1 - y0 > 2.0)
            {
                double embedUc = lu - kenar;
                double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
                double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
                double lb = Ts500KenetlenmeLbCm(diaMm, fck, fyk);
                bool gonye12 = embedUc + 0.01 < lb;
                double phi12 = 0.0;
                if (gonye12)
                {
                    phi12 = CeilTo5Cm(12.0 * diaMm / 10.0);
                    double gap = longIsX ? (y1 - y0) : (x1 - x0);
                    if (phi12 > gap * 0.45) phi12 = Math.Max(2.0, gap * 0.45);
                }
                if (longIsX)
                {
                    DrawPerdeKesitYatayBar(tr, btr, x0, y0, x1, y0, gonye12, phi12, inwardPlus: true);
                    DrawPerdeKesitYatayBar(tr, btr, x0, y1, x1, y1, gonye12, phi12, inwardPlus: false);
                }
                else
                {
                    DrawPerdeKesitYatayBar(tr, btr, x0, y0, x0, y1, gonye12, phi12, inwardPlus: true);
                    DrawPerdeKesitYatayBar(tr, btr, x1, y0, x1, y1, gonye12, phi12, inwardPlus: false);
                }
            }

            double barLo = pas + rad;
            double sKenar = bw - 2.0 * barLo;
            double longSpan = lu - innerPas - pas - 2.0 * rad;
            if (sKenar < 1.0) sKenar = 1.0;
            if (longSpan < 1.0) longSpan = 1.0;
            ResolvePerdeUcBarDagilim(nUcEnd, longSpan, sKenar, ucDia / 10.0, PerdeAltKatAlinTek(lw, bw, floorIndex, colNo), out int nLongUse, out int nEndUse, out bool useInner);
            int nDrawn = 2 * nLongUse + Math.Max(0, nEndUse - 2) + (useInner ? Math.Max(0, nEndUse - 2) : 0);
            if (nDrawn < 4) nDrawn = nUcEnd;
            string ucLab = nDrawn.ToString(CultureInfo.InvariantCulture) + "\u00F8" + ucDia.ToString(CultureInfo.InvariantCulture);
            string gvLab = FormatCiftSiraGovdeDuseyEtiket(nGovdeFace, govdeDia, 0.0);
            if (longIsX)
            {
                double yBot = e.MinY + barLo, yTop = e.MaxY - barLo;
                double xL0 = e.MinX + barLo, xL1 = e.MinX + lu - innerPas - rad;
                double xR0 = e.MaxX - lu + innerPas + rad, xR1 = e.MaxX - barLo;
                if (xL1 < xL0 + 1.0) xL1 = xL0;
                if (xR1 < xR0 + 1.0) xR0 = xR1;
                var xsL = PerdeKesitEsitKonumlar(xL0, xL1, nLongUse);
                var xsR = PerdeKesitEsitKonumlar(xR0, xR1, nLongUse);
                PlacePerdeKesitDuseyCiftSira(tr, btr, xsL, yBot, yTop);
                PlacePerdeKesitDuseyCiftSira(tr, btr, xsR, yBot, yTop);
                PlacePerdeKesitUcKenarAralari(tr, btr, xL0, yBot, yTop, nEndUse, alongY: true);
                PlacePerdeKesitUcKenarAralari(tr, btr, xR1, yBot, yTop, nEndUse, alongY: true);
                if (useInner)
                {
                    PlacePerdeKesitUcKenarAralari(tr, btr, xL1, yBot, yTop, nEndUse, alongY: true);
                    PlacePerdeKesitUcKenarAralari(tr, btr, xR0, yBot, yTop, nEndUse, alongY: true);
                }
                int exL = Math.Max(0, nLongUse - 2);
                int exE = Math.Max(0, nEndUse - 2);
                int exI = useInner ? exE : 0;
                DrawPerdeKesitUcCiroz(tr, btr, xL0, yBot, xL1, yTop, exL, exL, exE, exI, diaMm, hook, drawAlongX: useInner, drawAlongY: true, acilimStems: cirozStems);
                DrawPerdeKesitUcCiroz(tr, btr, xR0, yBot, xR1, yTop, exL, exL, exI, exE, diaMm, hook, drawAlongX: useInner, drawAlongY: true, acilimStems: cirozStems);
                double innerL = xsL[xsL.Length - 1], innerR = xsR[0];
                // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerR - innerL);
                gvLab = FormatCiftSiraGovdeDuseyEtiket(nGovdeFace, govdeDia, innerR - innerL);
                var xsG = PerdeKesitAraKonumlar(innerL, innerR, nGovdeFace);
                PlacePerdeKesitDuseyCiftSira(tr, btr, xsG, yBot, yTop);
                DrawPerdeKesitGovdeCirozX(tr, btr, xsG, innerL, innerR, yBot, yTop, diaMm, hook, cirozStems);
                DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xsL[0], yTop, xsL[xsL.Length - 1], yTop, ucLab, alongX: true);
                if (xsG.Length > 0)
                    DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xsG[0], yTop, xsG[xsG.Length - 1], yTop, gvLab, alongX: true);
                DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xsR[0], yTop, xsR[xsR.Length - 1], yTop, ucLab, alongX: true);
            }
            else
            {
                double xL = e.MinX + barLo, xR = e.MaxX - barLo;
                double yB0 = e.MinY + barLo, yB1 = e.MinY + lu - innerPas - rad;
                double yT0 = e.MaxY - lu + innerPas + rad, yT1 = e.MaxY - barLo;
                if (yB1 < yB0 + 1.0) yB1 = yB0;
                if (yT1 < yT0 + 1.0) yT0 = yT1;
                var ysB = PerdeKesitEsitKonumlar(yB0, yB1, nLongUse);
                var ysT = PerdeKesitEsitKonumlar(yT0, yT1, nLongUse);
                PlacePerdeKesitDuseyCiftSiraY(tr, btr, xL, xR, ysB);
                PlacePerdeKesitDuseyCiftSiraY(tr, btr, xL, xR, ysT);
                PlacePerdeKesitUcKenarAralari(tr, btr, yB0, xL, xR, nEndUse, alongY: false);
                PlacePerdeKesitUcKenarAralari(tr, btr, yT1, xL, xR, nEndUse, alongY: false);
                if (useInner)
                {
                    PlacePerdeKesitUcKenarAralari(tr, btr, yB1, xL, xR, nEndUse, alongY: false);
                    PlacePerdeKesitUcKenarAralari(tr, btr, yT0, xL, xR, nEndUse, alongY: false);
                }
                int exL = Math.Max(0, nLongUse - 2);
                int exE = Math.Max(0, nEndUse - 2);
                int exI = useInner ? exE : 0;
                DrawPerdeKesitUcCiroz(tr, btr, xL, yB0, xR, yB1, exI, exE, exL, exL, diaMm, hook, drawAlongX: true, drawAlongY: useInner, acilimStems: cirozStems);
                DrawPerdeKesitUcCiroz(tr, btr, xL, yT0, xR, yT1, exE, exI, exL, exL, diaMm, hook, drawAlongX: true, drawAlongY: useInner, acilimStems: cirozStems);
                double innerB = ysB[ysB.Length - 1], innerT = ysT[0];
                // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerT - innerB);
                gvLab = FormatCiftSiraGovdeDuseyEtiket(nGovdeFace, govdeDia, innerT - innerB);
                var ysG = PerdeKesitAraKonumlar(innerB, innerT, nGovdeFace);
                PlacePerdeKesitDuseyCiftSiraY(tr, btr, xL, xR, ysG);
                DrawPerdeKesitGovdeCirozY(tr, btr, ysG, innerB, innerT, xL, xR, diaMm, hook, cirozStems);
                DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xR, ysB[0], xR, ysB[ysB.Length - 1], ucLab, alongX: false);
                if (ysG.Length > 0)
                    DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xR, ysG[0], xR, ysG[ysG.Length - 1], gvLab, alongX: false);
                DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xR, ysT[0], xR, ysT[ysT.Length - 1], ucLab, alongX: false);
            }
        }

        private const int KolonKesitGovdeYuzAdetMax = 80;

        /// <summary>Poligon perde gövde düşey aralık tavanı: 20 cm; form «Gövde en büyük aralık» daha küçükse o.</summary>
        private static double PoligonGovdeSmaxTavanCm => _poligonDigerSecenekKapali ? 20.0 : KolonDuseySettings.EtkinGovdeMaxAralikCm(20.0);

        /// <summary>
        /// Perde gövde yüz adedi: GPR 2xN(govde) taban; TBDY 7.6.3.1 s≤25 için Cap ayrı uygulanır.
        /// </summary>
        private static int ResolvePerdeGovdeYuzAdet(int gprGovdePerLayer, double govdeSpanCm)
        {
            if (gprGovdePerLayer > 0)
            {
                int n = gprGovdePerLayer;
                if (n > KolonKesitGovdeYuzAdetMax) n = KolonKesitGovdeYuzAdetMax;
                return n < 1 ? 1 : n;
            }
            // GPR yok: TBDY 7.6.3.1 gövde boyuna aralık ≤250 mm (AraKonumlar: span/(n+1)).
            const double tbdYGovdeSMaxCm = 25.0;
            int nMin = CapGovdeYuzAdet(2, govdeSpanCm, tbdYGovdeSMaxCm + 0.01);
            if (nMin < 2) nMin = 2;
            return nMin;
        }

        /// <summary>
        /// TBDY 2018 §7.6.3.1: perde gövdesinde boyuna/enine donatı aralığı ≤250 mm.
        /// GPR adedini azaltmaz; span/(n+1) &gt; sMax ise sıra ekler.
        /// </summary>
        private static int CapGovdeYuzAdet(int nFace, double spanCm, double sMaxCm = -1.0)
        {
            // Varsayılan: TBDY 25 cm; form «Gövde en büyük aralık» açıksa o değer.
            if (sMaxCm < 0.0) sMaxCm = KolonDuseySettings.EtkinGovdeMaxAralikCm(25.0) + 0.01;
            if (nFace < 1) return nFace;
            if (!IsFiniteCoord(spanCm) || spanCm < 0.5 || !IsFiniteCoord(sMaxCm) || sMaxCm < 0.5)
                return Math.Min(nFace, KolonKesitGovdeYuzAdetMax);
            int n = nFace > KolonKesitGovdeYuzAdetMax ? KolonKesitGovdeYuzAdetMax : nFace;
            int guard = 0;
            while (n < KolonKesitGovdeYuzAdetMax && spanCm / (n + 1) > sMaxCm
                && guard++ < KolonKesitGovdeYuzAdetMax)
                n++;
            return n;
        }

        private static double[] PerdeKesitEsitKonumlar(double a, double b, int n)
        {
            if (n < 1 || n > KolonKesitGovdeYuzAdetMax) return Array.Empty<double>();
            if (!IsFiniteCoord(a) || !IsFiniteCoord(b)) return Array.Empty<double>();
            var p = new double[n];
            if (n == 1)
            {
                p[0] = 0.5 * (a + b);
                return p;
            }
            double s = (b - a) / (n - 1);
            for (int i = 0; i < n; i++)
                p[i] = a + i * s;
            return p;
        }

        private static double[] PerdeKesitAraKonumlar(double a, double b, int n)
        {
            if (n < 1 || n > KolonKesitGovdeYuzAdetMax) return Array.Empty<double>();
            if (!IsFiniteCoord(a) || !IsFiniteCoord(b) || b - a < 2.0) return Array.Empty<double>();
            var p = new double[n];
            for (int i = 0; i < n; i++)
                p[i] = a + (i + 1) / (double)(n + 1) * (b - a);
            return p;
        }

        /// <summary>
        /// Gövde düşey: "2x6ø12/18". Aralık AraKonumlar ile aynı (span/(n+1)), üst tamsayıya yuvarlanır.
        /// </summary>
        private static string FormatCiftSiraGovdeDuseyEtiket(int nFace, int diaMm, double innerSpanCm)
        {
            string lab = "2x" + nFace.ToString(CultureInfo.InvariantCulture)
                + "\u00F8" + diaMm.ToString(CultureInfo.InvariantCulture);
            if (nFace < 1 || innerSpanCm < 0.5) return lab;
            double s = innerSpanCm / (nFace + 1);
            int sInt = (int)Math.Ceiling(s - 1e-9);
            if (sInt < 1) sInt = 1;
            return lab + "/" + sInt.ToString(CultureInfo.InvariantCulture);
        }

        private void PlacePerdeKesitDuseyCiftSira(Transaction tr, BlockTableRecord btr, double[] xs, double yBot, double yTop)
        {
            if (tr == null || btr == null || xs == null) return;
            for (int i = 0; i < xs.Length; i++)
            {
                DrawTwoArcCirclePline(tr, btr, xs[i], yBot, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
                DrawTwoArcCirclePline(tr, btr, xs[i], yTop, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            }
        }

        private void PlacePerdeKesitDuseyCiftSiraY(Transaction tr, BlockTableRecord btr, double xL, double xR, double[] ys)
        {
            if (tr == null || btr == null || ys == null) return;
            for (int i = 0; i < ys.Length; i++)
            {
                DrawTwoArcCirclePline(tr, btr, xL, ys[i], KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
                DrawTwoArcCirclePline(tr, btr, xR, ys[i], KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            }
        }

        /// <summary>
        /// Uç düşeyler: (1) uzun yüz ve kısa kenar aralıkları birbirine yakın,
        /// (2) iki uzun yüzde aynı konum (karşılıklı),
        /// (3) TBDY 2018 7.6.4 s≤25 cm sağlanmıyorsa araya çubuk,
        /// (4) perde ucu merkezler arası &gt; 20 cm ise kenara çubuk,
        /// (5) iç kenara (gövde tarafı) ara donatı konmaz; dağılım hep 3 kenarda.
        /// nLong = her uzun yüz, nEnd = her kısa kenar (köşeler dahil).
        /// 3 kenar toplam = 2*nLong+(nEnd-2); 4 kenar = 2*nLong+2*(nEnd-2).
        /// </summary>
        private static void ResolvePerdeUcBarDagilim(
            int nUcEnd, double longSpan, double sKenar, double diaCm, bool alinTek,
            out int nLongUse, out int nEndUse, out bool useInner)
        {
            // Form «Başlık düşey en büyük aralık»: açıksa uzun yüz ve alın aralığı o değeri geçmez.
            double sMax = KolonDuseySettings.EtkinBaslikMaxAralikCm(25.0);
            double sKenarMaxCm = KolonDuseySettings.EtkinBaslikMaxAralikCm(20.0);
            const double sNetMinCm = 5.0;
            useInner = false;
            nLongUse = Math.Max(2, nUcEnd / 2);
            nEndUse = nUcEnd - 2 * nLongUse + 2;
            if (nEndUse < 2)
            {
                nLongUse = Math.Max(2, (nUcEnd - 2) / 2);
                nEndUse = 2;
            }
            PickBestUc3Kenar(nUcEnd, longSpan, sKenar, sMax, ref nLongUse, ref nEndUse);
            ApplyUcAralikEkleri(longSpan, sKenar, sMax, sKenarMaxCm, ref nLongUse, ref nEndUse);
            double phi = diaCm > 0.4 ? diaCm : 1.4;
            // Form «Perde alnına donatı ekle»: alında (kısa kenar) ara çubuk yoksa ortaya 1 adet;
            // net aralık 5 cm'nin altına düşecekse eklenmez.
            bool alinEk = KolonDuseySettings.EtkinPerdeAlinDonati && sKenar * 0.5 - phi >= sNetMinCm - 0.01;
            if (alinEk && nEndUse == 2) nEndUse = 3;
            // Form «Perde alnına donatı ekle» + alt katta alında tek ara çubuk: üst katta da tek kalır,
            // artan çubuklar uzun yüzlere gider (çizilen adet azalmaz). Alın aralığı ya da uzun yüz
            // net aralığı sağlanmıyorsa kural uygulanmaz.
            if (alinTek && alinEk && nEndUse > 3 && sKenar * 0.5 <= sKenarMaxCm + 0.01)
            {
                int eskiToplam = 2 * nLongUse + (nEndUse - 2);
                int nL = Math.Max(nLongUse, (eskiToplam - 1 + 1) / 2);
                if (nL < 2 || longSpan / (nL - 1) - phi >= sNetMinCm - 0.01)
                {
                    nLongUse = nL;
                    nEndUse = 3;
                }
            }
            // Kullanıcı kuralı: perde başlığının iç kenarına (gövde tarafı) ara düşey donatı konmaz;
            // tüm uç donatısı uzun yüzler ve alın (3 kenar) arasında dağıtılır, toplam GPR adedinden az olmaz.
        }

        private static void PickBestUc3Kenar(
            int nUcEnd, double longSpan, double sKenar, double sMax,
            ref int nLongUse, ref int nEndUse)
        {
            double best = double.MaxValue;
            int bestL = nLongUse, bestE = nEndUse;
            int nLMax = Math.Max(2, nUcEnd / 2);
            for (int nL = 2; nL <= nLMax; nL++)
            {
                int nE = nUcEnd - 2 * nL + 2;
                if (nE < 2) continue;
                double score = ScoreUcAralik(nL, nE, longSpan, sKenar, sMax);
                if (score < best - 1e-6)
                {
                    best = score;
                    bestL = nL;
                    bestE = nE;
                }
            }
            nLongUse = bestL;
            nEndUse = bestE;
        }

        private static void PickBestUc4Kenar(
            int nTot, double longSpan, double sKenar, double sMax,
            ref int nLongUse, ref int nEndUse)
        {
            int core = nTot - (nTot % 2);
            if (core < 4) core = 4;
            double best = double.MaxValue;
            int bestL = nLongUse, bestE = nEndUse;
            int nLMax = Math.Max(2, core / 2);
            for (int nL = 2; nL <= nLMax; nL++)
            {
                int nE = core / 2 - nL + 2;
                if (nE < 2) continue;
                double score = ScoreUcAralik(nL, nE, longSpan, sKenar, sMax);
                if (score < best - 1e-6)
                {
                    best = score;
                    bestL = nL;
                    bestE = nE;
                }
            }
            nLongUse = bestL;
            nEndUse = bestE;
        }

        private static double ScoreUcAralik(int nL, int nE, double longSpan, double sKenar, double sMax)
        {
            double sL = nL > 1 ? longSpan / (nL - 1) : longSpan;
            double sE = nE > 1 ? sKenar / (nE - 1) : sKenar;
            double score = Math.Abs(sL - sE);
            if (sL > sMax + 0.01) score += 1000.0 + (sL - sMax);
            if (sE > sMax + 0.01) score += 1000.0 + (sE - sMax);
            return score;
        }

        private static void ApplyUcAralikEkleri(
            double longSpan, double sKenar, double sMax, double sKenarMaxCm,
            ref int nLongUse, ref int nEndUse)
        {
            for (int k = 0; k < 8; k++)
            {
                double sL = nLongUse > 1 ? longSpan / (nLongUse - 1) : longSpan;
                double sE = nEndUse > 1 ? sKenar / (nEndUse - 1) : sKenar;
                if (sE > sMax + 0.01)
                    nEndUse++;
                else if (sL > sMax + 0.01)
                    nLongUse++;
                else
                    break;
            }
            while (nEndUse < 12)
            {
                double sE = nEndUse > 1 ? sKenar / (nEndUse - 1) : sKenar;
                if (sE <= sKenarMaxCm + 0.01) break;
                nEndUse++;
            }
        }

        private void PlacePerdeKesitUcKenarAralari(
            Transaction tr, BlockTableRecord btr,
            double fixedCoord, double a, double b, int nEnd, bool alongY)
        {
            if (tr == null || btr == null || nEnd < 3) return;
            var ps = PerdeKesitEsitKonumlar(a, b, nEnd);
            for (int i = 1; i < ps.Length - 1; i++)
            {
                if (alongY)
                    DrawTwoArcCirclePline(tr, btr, fixedCoord, ps[i], KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
                else
                    DrawTwoArcCirclePline(tr, btr, ps[i], fixedCoord, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            }
        }

        private void DrawPerdeKesitUcCiroz(
            Transaction tr, BlockTableRecord btr,
            double xLo, double yLo, double xHi, double yHi,
            int extraTop, int extraBot, int extraLeft, int extraRight,
            int diaMm, double hook135, bool drawAlongX, bool drawAlongY,
            List<(double stem, bool govde)> acilimStems = null)
        {
            if (tr == null || btr == null) return;
            if (xHi < xLo) { double t = xLo; xLo = xHi; xHi = t; }
            if (yHi < yLo) { double t = yLo; yLo = yHi; yHi = t; }
            if (xHi - xLo < 4.0 || yHi - yLo < 4.0) return;
            var env = new Envelope(xLo, xHi, yLo, yHi);
            var cTl = new Point2d(xLo, yHi);
            var cTr = new Point2d(xHi, yHi);
            var cBr = new Point2d(xHi, yLo);
            var cBl = new Point2d(xLo, yLo);
            TryDrawKolonKesitCiroz(tr, btr, env,
                xLo, yLo, xHi, yHi, KolonKesitEtriyeRadiusCm, hook135, diaMm,
                cTl, cTr, cBr, cBl,
                extraTop, extraBot, extraLeft, extraRight,
                false, 0, 0, false, 0, 0,
                drawAlongX, drawAlongY, acilimStems);
        }

        private void DrawPerdeKesitGovdeCirozX(
            Transaction tr, BlockTableRecord btr,
            double[] xsG, double innerL, double innerR, double yBot, double yTop,
            int diaMm, double hook135, List<(double stem, bool govde)> acilimStems = null)
        {
            if (tr == null || btr == null || yTop - yBot < 4.0) return;
            var all = new List<double>();
            if (xsG != null) all.AddRange(xsG);
            all.Add(innerL);
            all.Add(innerR);
            double aMax = KolonKesitCirozAMaxFi * Math.Max(diaMm, 8) / 10.0;
            var pick = PickCirozBarCenters(all, new List<double> { innerL, innerR }, aMax, 1.0);
            pick.Sort();
            double midX = 0.5 * (innerL + innerR);
            double cr = KolonKesitCirozRadiusCm;
            double hook90 = KolonKesitCirozHook90CizimCm;
            double stem = Math.Abs(yTop - yBot);
            for (int i = 0; i < pick.Count; i++)
            {
                DrawKolonKesitCirozC(tr, btr, pick[i], yBot, yTop, cr, hook90, hook135,
                    leftLeg: pick[i] <= midX, hook135OnTop: i % 2 == 0);
                if (acilimStems != null)
                    acilimStems.Add((CirozAcilimStemCm(stem), true));
            }
        }

        private void DrawPerdeKesitGovdeCirozY(
            Transaction tr, BlockTableRecord btr,
            double[] ysG, double innerB, double innerT, double xL, double xR,
            int diaMm, double hook135, List<(double stem, bool govde)> acilimStems = null)
        {
            if (tr == null || btr == null || xR - xL < 4.0) return;
            var all = new List<double>();
            if (ysG != null) all.AddRange(ysG);
            all.Add(innerB);
            all.Add(innerT);
            double aMax = KolonKesitCirozAMaxFi * Math.Max(diaMm, 8) / 10.0;
            var pick = PickCirozBarCenters(all, new List<double> { innerB, innerT }, aMax, 1.0);
            pick.Sort();
            double midY = 0.5 * (innerB + innerT);
            double cr = KolonKesitCirozRadiusCm;
            double hook90 = KolonKesitCirozHook90CizimCm;
            double stem = Math.Abs(xR - xL);
            for (int j = 0; j < pick.Count; j++)
            {
                DrawKolonKesitCirozCHorizontal(tr, btr, xL, xR, pick[j], cr, hook90, hook135,
                    bottomLeg: pick[j] <= midY, hook135OnRight: j % 2 == 0);
                if (acilimStems != null)
                    acilimStems.Add((CirozAcilimStemCm(stem), true));
            }
        }

        private void DrawPerdeKesitDonatiCizgiEtiket(
            Transaction tr, BlockTableRecord btr,
            double ax, double ay, double bx, double by, string text, bool alongX, string origNote = null,
            double stemSign = 1.0, double stemCmOverride = double.NaN, double txtFromLineCm = double.NaN)
        {
            if (tr == null || btr == null || string.IsNullOrWhiteSpace(text)) return;
            if (stemSign >= 0.0) stemSign = 1.0;
            else stemSign = -1.0;
            double stemCm = !double.IsNaN(stemCmOverride) ? stemCmOverride : 10.0 + PerdeKesitDuseyEtiketYukariCm;
            // Poligon kolon ve perde kesiti düşey donatı etiketi: punto 10 cm.
            const double txtH = 10.0;
            double txtOff = !double.IsNaN(txtFromLineCm)
                ? txtFromLineCm + txtH * 0.5
                : txtH * 0.5 + 1.0;
            Point2d p0, p1, p2, p3;
            Point3d txt;
            if (alongX)
            {
                double hy = ay + stemSign * stemCm;
                p0 = new Point2d(ax, ay);
                p1 = new Point2d(ax, hy);
                p2 = new Point2d(bx, hy);
                p3 = new Point2d(bx, by);
                txt = new Point3d(0.5 * (ax + bx), hy + stemSign * txtOff, 0);
            }
            else
            {
                double hx = ax + stemSign * stemCm;
                p0 = new Point2d(ax, ay);
                p1 = new Point2d(hx, ay);
                p2 = new Point2d(hx, by);
                p3 = new Point2d(bx, by);
                txt = new Point3d(hx + stemSign * txtOff, 0.5 * (ay + by), 0);
            }
            var pl = new Polyline();
            pl.SetDatabaseDefaults();
            pl.Layer = LayerEtiketCizgisi;
            pl.LineWeight = LineWeight.LineWeight015;
            pl.Color = Color.FromColorIndex(ColorMethod.ByAci, 64);
            pl.AddVertexAt(0, p0, 0, 0, 0);
            pl.AddVertexAt(1, p1, 0, 0, 0);
            pl.AddVertexAt(2, p2, 0, 0, 0);
            pl.AddVertexAt(3, p3, 0, 0, 0);
            AppendEntity(tr, btr, pl);
            double rot = alongX ? 0.0 : Math.PI / 2.0;
            DrawBeamLabel(tr, btr, btr.Database, txt, text, txtH, rot,
                LayerDonatiYazisiPerde, useMiddleCenter: true);
            if (string.IsNullOrWhiteSpace(origNote)) return;
            string note = "(" + origNote + ")";
            double half = 0.55 * txtH * text.Length;
            Point3d pNote = alongX
                ? new Point3d(txt.X + half + 1.5, txt.Y, 0)
                : new Point3d(txt.X, txt.Y + half + 1.5, 0);
            ObjectId styleId = GetOrCreateYaziBeykentTextStyle(tr, btr.Database);
            var red = new DBText
            {
                Layer = LayerDonatiYazisiPerde,
                TextStyleId = styleId,
                Height = txtH,
                TextString = KolonDonatiTableDrawer.NormalizeDiameterSymbol(note),
                Position = pNote,
                HorizontalMode = TextHorizontalMode.TextLeft,
                VerticalMode = TextVerticalMode.TextVerticalMid,
                AlignmentPoint = pNote,
                Rotation = rot,
                Color = Color.FromColorIndex(ColorMethod.ByAci, 1),
                LineWeight = LineWeight.LineWeight020
            };
            try { red.AdjustAlignment(btr.Database); } catch { }
            AppendEntity(tr, btr, red);
        }

        /// <summary>
        /// Uç çizgisinden kenara 7 cm’lik gömme &lt; ℓb ise o uçta 12φ gönye (R=1.5 cm); aksi halde düz.
        /// inwardPlus: gönye diğer yatağa doğru (+Y veya +X).
        /// </summary>
        private void DrawPerdeKesitYatayBar(
            Transaction tr, BlockTableRecord btr,
            double ax, double ay, double bx, double by,
            bool gonye12, double phi12, bool inwardPlus)
        {
            DrawPerdeKesitYatayBar(tr, btr, ax, ay, bx, by, gonye12, gonye12, phi12, inwardPlus);
        }

        private void DrawPerdeKesitYatayBar(
            Transaction tr, BlockTableRecord btr,
            double ax, double ay, double bx, double by,
            bool gonyeA, bool gonyeB, double phi12, bool inwardPlus)
        {
            bool alongX = Math.Abs(by - ay) < 0.5;
            double hk = ((!gonyeA && !gonyeB) || phi12 < 1.0) ? 0.0 : (inwardPlus ? phi12 : -phi12);
            if (alongX)
                AppendGonyeliDonatiBar(tr, btr, true, ax, bx, ay, gonyeA, gonyeB, hk);
            else
                AppendGonyeliDonatiBar(tr, btr, false, ay, by, ax, gonyeA, gonyeB, hk);
        }

        /// <summary>Gövde yatay: uçta gönye varsa 1.5 cm radius; gönye gerekmeyen uç düz.</summary>
        private void AppendGonyeliDonatiBar(
            Transaction tr, BlockTableRecord btr,
            bool alongX, double a0, double a1, double p,
            bool gonye0, bool gonye1, double hk,
            bool writeHookLabel = false)
        {
            if (a1 < a0)
            {
                double t = a0; a0 = a1; a1 = t;
                bool g = gonye0; gonye0 = gonye1; gonye1 = g;
            }
            if (Math.Abs(hk) < 1.0)
            {
                gonye0 = false;
                gonye1 = false;
            }
            if (!gonye0 && !gonye1)
            {
                if (alongX)
                    AppendDonatiPline(tr, btr, new[] { new Point2d(a0, p), new Point2d(a1, p) }, null, LayerDonatiGovde);
                else
                    AppendDonatiPline(tr, btr, new[] { new Point2d(p, a0), new Point2d(p, a1) }, null, LayerDonatiGovde);
                return;
            }
            const double k90 = 0.41421356237;
            double R = KolonKesitEtriyeRadiusCm;
            double absHk = Math.Abs(hk);
            if (R > absHk * 0.45) R = Math.Max(0.5, absHk * 0.45);
            if (R > (a1 - a0) * 0.4) R = Math.Max(0.3, (a1 - a0) * 0.4);
            double s = hk >= 0 ? 1.0 : -1.0;
            double bulge = alongX ? (s > 0 ? k90 : -k90) : (s > 0 ? -k90 : k90);
            Point2d Pt(double a, double q) => alongX ? new Point2d(a, q) : new Point2d(q, a);
            double pHook = p + hk;
            double pR = p + s * R;
            var pts = new List<Point2d>();
            var bul = new List<double>();
            if (gonye0)
            {
                pts.Add(Pt(a0, pHook));
                bul.Add(0);
                pts.Add(Pt(a0, pR));
                bul.Add(bulge);
                pts.Add(Pt(a0 + R, p));
                bul.Add(0);
            }
            else
            {
                pts.Add(Pt(a0, p));
                bul.Add(0);
            }
            if (gonye1)
            {
                pts.Add(Pt(a1 - R, p));
                bul.Add(bulge);
                pts.Add(Pt(a1, pR));
                bul.Add(0);
                pts.Add(Pt(a1, pHook));
                bul.Add(0);
            }
            else
            {
                pts.Add(Pt(a1, p));
                bul.Add(0);
            }
            AppendDonatiPline(tr, btr, pts.ToArray(), bul.ToArray(), LayerDonatiGovde);
            if (writeHookLabel && (gonye0 || gonye1) && absHk >= 1.0)
            {
                string lab = absHk.ToString("0", CultureInfo.InvariantCulture);
                bool use0 = gonye0;
                double aHook = use0 ? a0 : a1;
                const double txtH = 8.0;
                const double txtOff = 6.0;
                if (alongX)
                {
                    double xTxt = aHook + (use0 ? -txtOff : txtOff);
                    double yTxt = p + hk * 0.5;
                    DrawBeamLabel(tr, btr, btr.Database, new Point3d(xTxt, yTxt, 0),
                        lab, txtH, Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                }
                else
                {
                    double yTxt = aHook + (use0 ? -txtOff : txtOff);
                    double xTxt = p + hk * 0.5;
                    DrawBeamLabel(tr, btr, btr.Database, new Point3d(xTxt, yTxt, 0),
                        lab, txtH, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                }
            }
        }

        private void DrawKolonKesitEtriye(Transaction tr, BlockTableRecord btr, Geometry g, Envelope e, int floorIndex, int colNo, bool skipIkinciEtriye = false, List<(double midX, double w, double h)> acilimBoxes = null, List<(double stem, bool govde)> cirozStems = null)
        {
            if (tr == null || btr == null || e == null) return;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            double rad = KolonKesitEtriyeRadiusCm;
            double hook = TbdY2018EtriyeHookExtCm(diaMm);
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return;

            bool looksCircle = Math.Abs(e.Width - e.Height) < 3.0 && g != null && !g.IsEmpty;
            if (looksCircle)
            {
                double rOut = 0.5 * Math.Min(e.Width, e.Height);
                double rIn = rOut - inset;
                double circA = Math.PI * rOut * rOut;
                if (rIn > rad + 1.0 && circA > 1.0 && Math.Abs(g.Area - circA) < 0.15 * circA)
                {
                    var circ = new Circle(new Point3d(e.Centre.X, e.Centre.Y, 0), Vector3d.ZAxis, rIn);
                    circ.SetDatabaseDefaults();
                    circ.Layer = string.IsNullOrEmpty(_kolonKesitLayerOverride) ? LayerEtriye : _kolonKesitLayerOverride;
                    AppendEntity(tr, btr, circ);
                    return;
                }
            }

            AppendKolonKesitEtriyePline(tr, btr, x0, y0, x1, y1, rad, hook);
            AddKesitEtriyeBox(acilimBoxes, 0.5 * (x0 + x1), x1 - x0, y1 - y0);
            ResolveKolonKesitBarCounts(x0, y0, x1, y1, rad, floorIndex, colNo,
                out var cTl, out var cTr, out var cBr, out var cBl,
                out int top, out int bot, out int left, out int right);
            bool hasInnerX = false, hasInnerY = false;
            double innerXLo = 0, innerXHi = 0, innerYLo = 0, innerYHi = 0;
            if (!skipIkinciEtriye)
                TryDrawKolonKesitIkinciEtriyeler(tr, btr, e, x0, y0, x1, y1, rad, hook, cTl, cTr, cBr, cBl, top, bot, left, right,
                    out hasInnerX, out innerXLo, out innerXHi, out hasInnerY, out innerYLo, out innerYHi, acilimBoxes);
            ResolveKolonKesitGprKolAdet(e, floorIndex, colNo, skipIkinciEtriye, out int needDuseyKol, out int needYatayKol);
            TryDrawKolonKesitCiroz(tr, btr, e, x0, y0, x1, y1, rad, hook, diaMm, cTl, cTr, cBr, cBl, top, bot, left, right,
                hasInnerX, innerXLo, innerXHi, hasInnerY, innerYLo, innerYHi, true, true, cirozStems,
                needDuseyKol: needDuseyKol, needYatayKol: needYatayKol);
            DrawKolonKesitDuseyDonatiCemberleri(tr, btr, cTl, cTr, cBr, cBl, top, bot, left, right);
        }

        /// <summary>
        /// Dikdörtgen kolon kesitinde çizilecek kol adedi (etriye + iç etriye + çiroz); çizim yapmaz.
        /// Benzerlik kararı GPR sayısına değil çizilen sonuca göre verilsin diye.
        /// </summary>
        private bool TryKolonKesitCizilenKolAdet(Geometry g, Envelope e, int floorIndex, int colNo,
            out int duseyKol, out int yatayKol)
        {
            duseyKol = yatayKol = 0;
            if (e == null) return false;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            double rad = KolonKesitEtriyeRadiusCm;
            double hook = TbdY2018EtriyeHookExtCm(diaMm);
            double inset = KolonKesitPaspayiCm;
            double x0 = e.MinX + inset, y0 = e.MinY + inset, x1 = e.MaxX - inset, y1 = e.MaxY - inset;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return false;
            if (Math.Abs(e.Width - e.Height) < 3.0 && g != null && !g.IsEmpty)
            {
                double rOut = 0.5 * Math.Min(e.Width, e.Height);
                double circA = Math.PI * rOut * rOut;
                if (rOut - inset > rad + 1.0 && circA > 1.0 && Math.Abs(g.Area - circA) < 0.15 * circA)
                    return false;
            }
            ResolveKolonKesitBarCounts(x0, y0, x1, y1, rad, floorIndex, colNo,
                out var cTl, out var cTr, out var cBr, out var cBl,
                out int top, out int bot, out int left, out int right);
            TryDrawKolonKesitIkinciEtriyeler(null, null, e, x0, y0, x1, y1, rad, hook, cTl, cTr, cBr, cBl, top, bot, left, right,
                out bool hasInnerX, out double innerXLo, out double innerXHi,
                out bool hasInnerY, out double innerYLo, out double innerYHi);
            ResolveKolonKesitGprKolAdet(e, floorIndex, colNo, false, out int needDusey, out int needYatay);
            var k = TryDrawKolonKesitCiroz(null, null, e, x0, y0, x1, y1, rad, hook, diaMm, cTl, cTr, cBr, cBl, top, bot, left, right,
                hasInnerX, innerXLo, innerXHi, hasInnerY, innerYLo, innerYHi, true, true, null,
                needDuseyKol: needDusey, needYatayKol: needYatay);
            duseyKol = k.dusey;
            yatayKol = k.yatay;
            return true;
        }

        /// <summary>
        /// GPR TBDY2018-7.3.4 sarılma tablosu X/Y kol: X yönü kolları bkX boyunca, Y yönü kolları bkY boyunca dizilir.
        /// Kesitte genişlik boyunca dizilen kollar düşey (needDuseyKol), yükseklik boyunca dizilenler yataydır.
        /// Yalnız kolonlar; perde / perde başlığı için 0.
        /// </summary>
        private void ResolveKolonKesitGprKolAdet(Envelope e, int floorIndex, int colNo, bool perdeBasligi,
            out int needDuseyKol, out int needYatayKol)
        {
            needDuseyKol = needYatayKol = 0;
            if (e == null || perdeBasligi || _kolonDuseyGprSarilmaKol == null || _model?.Floors == null) return;
            if (IsDepremPerdeBoyOrani(Math.Max(e.Width, e.Height), Math.Min(e.Width, e.Height))) return;
            if (!KolonDonatiTableDrawer.TryGetKolonSarilmaKol(_kolonDuseyGprSarilmaKol, _model.Floors, floorIndex, colNo, out var kol))
                return;
            double w = e.Width - 2.0 * KolonKesitPaspayiCm;
            bool xGenislikte = Math.Abs(kol.bkX - w) <= Math.Abs(kol.bkY - w);
            needDuseyKol = xGenislikte ? kol.xKol : kol.yKol;
            needYatayKol = xGenislikte ? kol.yKol : kol.xKol;
        }

        /// <summary>
        /// Kenar ≥ 60 cm ise o doğrultuda kapalı iç etriye.
        /// Tek iç etriye: ≥120 (veya kare) → 1/3–2/3, değilse 1/4–3/4.
        /// İki iç etriye (her iki kenar ≥ 60, 3. etriye var): ikisi de 1/3–2/3.
        /// </summary>
        private void TryDrawKolonKesitIkinciEtriyeler(
            Transaction tr, BlockTableRecord btr, Envelope e,
            double x0, double y0, double x1, double y1, double rad, double hook,
            Point2d cTl, Point2d cTr, Point2d cBr, Point2d cBl,
            int top, int bot, int left, int right,
            out bool hasInnerX, out double innerXLo, out double innerXHi,
            out bool hasInnerY, out double innerYLo, out double innerYHi,
            List<(double midX, double w, double h)> acilimBoxes = null)
        {
            hasInnerX = hasInnerY = false;
            innerXLo = innerXHi = innerYLo = innerYHi = 0;
            if (e == null) return;
            double colW = e.Width, colH = e.Height;
            bool kare = Math.Abs(colW - colH) < 3.0;
            bool ucEtriye = KolonKesitIkinciEtriyeKenarYeter(colW, colH)
                && KolonKesitIkinciEtriyeKenarYeter(colH, colW);
            if (KolonKesitIkinciEtriyeKenarYeter(colW, colH))
            {
                IkinciEtriyeHedefKesir(colW, kare, ucEtriye, out double fLo, out double fHi);
                var xs = CollectEdgeCoords(cTl, cTr, Math.Max(top, bot), horizontal: true);
                if (TryNearestBarPair(xs, e.MinX + fLo * colW, e.MinX + fHi * colW, out innerXLo, out innerXHi))
                {
                    double x0s = innerXLo - rad, x1s = innerXHi + rad;
                    if (x1s - x0s >= 2.0 * rad + 2.0 && y1 - y0 >= 2.0 * rad + 2.0)
                    {
                        if (tr != null) AppendKolonKesitEtriyePline(tr, btr, x0s, y0, x1s, y1, rad, hook);
                        AddKesitEtriyeBox(acilimBoxes, 0.5 * (x0s + x1s), x1s - x0s, y1 - y0);
                        hasInnerX = true;
                    }
                }
            }
            if (KolonKesitIkinciEtriyeKenarYeter(colH, colW))
            {
                IkinciEtriyeHedefKesir(colH, kare, ucEtriye, out double fLo, out double fHi);
                var ys = CollectEdgeCoords(cBl, cTl, Math.Max(left, right), horizontal: false);
                if (TryNearestBarPair(ys, e.MinY + fLo * colH, e.MinY + fHi * colH, out innerYLo, out innerYHi))
                {
                    double y0s = innerYLo - rad, y1s = innerYHi + rad;
                    if (x1 - x0 >= 2.0 * rad + 2.0 && y1s - y0s >= 2.0 * rad + 2.0)
                    {
                        if (tr != null) AppendKolonKesitEtriyePline(tr, btr, x0, y0s, x1, y1s, rad, hook);
                        AddKesitEtriyeBox(acilimBoxes, 0.5 * (x0 + x1), x1 - x0, y1s - y0s);
                        hasInnerY = true;
                    }
                }
            }
        }

        /// <summary>
        /// TBDY 2018 7.3.4: bağlı düşey donatı merkezleri arası a ≤ 25φ.
        /// Uzun ve kısa kenarda boşluk varsa her iki yönde de; etriye/2. etriye köşelerine atılmaz.
        /// </summary>
        /// <returns>Çizilen kol adedi: genişlik boyunca dizilen düşey kollar / yükseklik boyunca dizilen yatay kollar.
        /// tr null ise yalnız sayar, çizmez.</returns>
        private (int dusey, int yatay) TryDrawKolonKesitCiroz(
            Transaction tr, BlockTableRecord btr, Envelope e,
            double x0, double y0, double x1, double y1, double rad, double hook135, int diaMm,
            Point2d cTl, Point2d cTr, Point2d cBr, Point2d cBl,
            int top, int bot, int left, int right,
            bool hasInnerX, double innerXLo, double innerXHi,
            bool hasInnerY, double innerYLo, double innerYHi,
            bool drawAlongX = true, bool drawAlongY = true,
            List<(double stem, bool govde)> acilimStems = null,
            bool govde = false,
            int needDuseyKol = 0, int needYatayKol = 0)
        {
            if (e == null) return (0, 0);
            int duseyKol = 2 + (hasInnerX ? 2 : 0), yatayKol = 2 + (hasInnerY ? 2 : 0);
            double hook90 = KolonKesitCirozHook90CizimCm;
            double colW = e.Width, colH = e.Height;
            bool kare = Math.Abs(colW - colH) < 3.0;
            double aMax = (kare ? KolonKesitCirozAMaxFiKare : KolonKesitCirozAMaxFi) * Math.Max(diaMm, 8) / 10.0;
            double midX = (e.MinX + e.MaxX) * 0.5;
            double midY = (e.MinY + e.MaxY) * 0.5;
            const double tol = 1.0;
            double cr = KolonKesitCirozRadiusCm;
            List<double> izPickX = null, izPickY = null;

            if (drawAlongY)
            {
                // Yalnız iki karşı yüzde de çubuk olan hizalara çiroz (tek sayıda donatıda bir yüzde fazla çubuk kalabilir).
                var xs = KarsilikliYuzKoordinatlari(cTl, cTr, top, cBl, cBr, bot, horizontal: true);
                var heldX = new List<double> { cTl.X, cTr.X };
                if (hasInnerX)
                {
                    heldX.Add(innerXLo);
                    heldX.Add(innerXHi);
                }
                var xsPick = PickCirozBarCenters(xs, heldX, aMax, tol);
                int eksikX = needDuseyKol - (heldX.Count + xsPick.Count);
                if (eksikX > 0)
                    xsPick.AddRange(PickCirozBarCentersToCount(xs, heldX.Concat(xsPick).ToList(), eksikX, tol));
                xsPick = PickCirozBarCentersBalanced(xs, heldX, xsPick.Count, midX, tol, xsPick);
                xsPick.Sort();
                izPickX = xsPick;
                duseyKol += xsPick.Count;
                for (int i = 0; i < xsPick.Count && tr != null; i++)
                {
                    double bx = xsPick[i];
                    DrawKolonKesitCirozC(tr, btr, bx, cBl.Y, cTl.Y, cr, hook90, hook135,
                        leftLeg: bx <= midX, hook135OnTop: i % 2 == 0);
                    if (acilimStems != null)
                        acilimStems.Add((CirozAcilimStemCm(Math.Abs(cTl.Y - cBl.Y)), govde));
                }
            }

            if (drawAlongX)
            {
                var ys = KarsilikliYuzKoordinatlari(cBl, cTl, left, cBr, cTr, right, horizontal: false);
                var heldY = new List<double> { cBl.Y, cTl.Y };
                if (hasInnerY)
                {
                    heldY.Add(innerYLo);
                    heldY.Add(innerYHi);
                }
                var ysPick = PickCirozBarCenters(ys, heldY, aMax, tol);
                int eksikY = needYatayKol - (heldY.Count + ysPick.Count);
                if (eksikY > 0)
                    ysPick.AddRange(PickCirozBarCentersToCount(ys, heldY.Concat(ysPick).ToList(), eksikY, tol));
                ysPick = PickCirozBarCentersBalanced(ys, heldY, ysPick.Count, midY, tol, ysPick);
                ysPick.Sort();
                izPickY = ysPick;
                yatayKol += ysPick.Count;
                for (int j = 0; j < ysPick.Count && tr != null; j++)
                {
                    double by = ysPick[j];
                    DrawKolonKesitCirozCHorizontal(tr, btr, cBl.X, cBr.X, by, cr, hook90, hook135,
                        bottomLeg: by <= midY, hook135OnRight: j % 2 == 0);
                    if (acilimStems != null)
                        acilimStems.Add((CirozAcilimStemCm(Math.Abs(cBr.X - cBl.X)), govde));
                }
            }
            if (tr != null && btr != null && KolonDuseySettings.EtkinCirozIz
                && string.IsNullOrEmpty(_kolonKesitLayerOverride))
            {
                // Form «Açıkta kalan donatıya çiroz izi»: etriye köşesi / çirozla tutulmayan her düşey donatıya
                // kesikli iz. Adet, açılım ve metraja girmez (dönüş değeri ve acilimStems değişmez).
                _donatiPlineIzLtScale = CirozIzHazirla(tr, btr);
                try
                {
                var tutX = new List<double> { cTl.X, cTr.X };
                if (hasInnerX) { tutX.Add(innerXLo); tutX.Add(innerXHi); }
                if (izPickX != null) tutX.AddRange(izPickX);
                var tumX = KarsilikliYuzKoordinatlari(cTl, cTr, top, cBl, cBr, bot, horizontal: true);
                int izNo = 0;
                foreach (double bx in tumX)
                {
                    if (tutX.Any(h => Math.Abs(h - bx) < tol)) continue;
                    tutX.Add(bx);
                    DrawKolonKesitCirozC(tr, btr, bx, cBl.Y, cTl.Y, cr, hook90, hook135,
                        leftLeg: bx <= midX, hook135OnTop: izNo++ % 2 == 0, cirozLayer: LayerCirozIz);
                }
                var tutY = new List<double> { cBl.Y, cTl.Y };
                if (hasInnerY) { tutY.Add(innerYLo); tutY.Add(innerYHi); }
                if (izPickY != null) tutY.AddRange(izPickY);
                var tumY = KarsilikliYuzKoordinatlari(cBl, cTl, left, cBr, cTr, right, horizontal: false);
                izNo = 0;
                foreach (double by in tumY)
                {
                    if (tutY.Any(h => Math.Abs(h - by) < tol)) continue;
                    tutY.Add(by);
                    DrawKolonKesitCirozCHorizontal(tr, btr, cBl.X, cBr.X, by, cr, hook90, hook135,
                        bottomLeg: by <= midY, hook135OnRight: izNo++ % 2 == 0, cirozLayer: LayerCirozIz);
                }
                }
                finally { _donatiPlineIzLtScale = 0.0; }
            }
            return (duseyKol, yatayKol);
        }

        /// <summary>Çiroz izi katmanını kurar; kesik boyu çizgi tipi dosyasından (acad.lin 0,75 / acadiso.lin 19 birim) bağımsız ≈ 3 cm olacak ölçeği döndürür.</summary>
        private double CirozIzHazirla(Transaction tr, BlockTableRecord btr)
        {
            EnsurePlanLayer(tr, btr.Database, LayerCirozIz, 8, LineWeight.LineWeight015, useDashed: true);
            double izLt = 1.0;
            try
            {
                var lttIz = (LinetypeTable)tr.GetObject(btr.Database.LinetypeTableId, OpenMode.ForRead);
                if (lttIz.Has("DASHED"))
                {
                    var ltrIz = (LinetypeTableRecord)tr.GetObject(lttIz["DASHED"], OpenMode.ForRead);
                    double gIz = btr.Database.Ltscale > 1e-6 ? btr.Database.Ltscale : 1.0;
                    if (ltrIz.PatternLength > 1e-6) izLt = 3.0 / (ltrIz.PatternLength * gIz);
                }
            }
            catch { }
            return izLt;
        }

        /// <summary>Tutulu merkezler arası &gt; 25φ ise aradaki mevcut donatıya minimum çiroz.</summary>
        private static List<double> PickCirozBarCenters(List<double> allBars, List<double> held, double aMax, double tol)
        {
            var result = new List<double>();
            if (allBars == null || held == null || aMax < 1.0) return result;
            var live = new List<double>(held);
            // Seçim sınırı çubuk sayısı: uzun perde gövdesinde 24 sınırı son çirozları düşürüyordu.
            int nSinir = Math.Max(24, allBars.Count + 2);
            for (int n = 0; n < nSinir; n++)
            {
                live.Sort();
                double bestGap = 0, gapLo = 0, gapHi = 0;
                for (int i = 0; i < live.Count - 1; i++)
                {
                    if (live[i + 1] - live[i] < 0.5) continue;
                    double g = live[i + 1] - live[i];
                    if (g > bestGap)
                    {
                        bestGap = g;
                        gapLo = live[i];
                        gapHi = live[i + 1];
                    }
                }
                if (bestGap <= aMax + 0.05) break;
                double target = (gapLo + gapHi) * 0.5;
                double pick = double.NaN, pickD = double.MaxValue;
                foreach (double b in allBars)
                {
                    if (b <= gapLo + tol || b >= gapHi - tol) continue;
                    bool already = false;
                    foreach (double h in live)
                    {
                        if (Math.Abs(h - b) < tol) { already = true; break; }
                    }
                    if (already) continue;
                    double d = Math.Abs(b - target);
                    if (d < pickD) { pickD = d; pick = b; }
                }
                if (double.IsNaN(pick)) break;
                live.Add(pick);
                result.Add(pick);
            }
            return result;
        }

        /// <summary>
        /// Aynı adette çirozu boştaki donatılara yeniden dağıtır: önce en büyük tutulu boşluk en küçük (25φ korunur),
        /// sonra kesit ortasına göre simetri, sonra eşit aralık. Kombinasyon çok büyükse <paramref name="fallback"/> döner.
        /// </summary>
        private static List<double> PickCirozBarCentersBalanced(
            List<double> allBars, List<double> held, int count, double mid, double tol, List<double> fallback)
        {
            if (allBars == null || held == null || count <= 0) return fallback ?? new List<double>();
            var free = new List<double>();
            foreach (double b in allBars.OrderBy(v => v))
            {
                if (held.Any(h => Math.Abs(h - b) < tol)) continue;
                if (free.Any(f => Math.Abs(f - b) < tol)) continue;
                free.Add(b);
            }
            if (free.Count <= count) return free;

            double combos = 1.0;
            for (int i = 0; i < count; i++)
                combos = combos * (free.Count - i) / (i + 1);
            if (combos > 50000) return fallback ?? new List<double>();

            var heldSorted = held.OrderBy(v => v).ToList();
            double bestMax = double.MaxValue, bestAsym = double.MaxValue, bestSq = double.MaxValue;
            List<double> best = null;
            var idx = new int[count];
            var live = new List<double>(heldSorted.Count + count);

            void Score()
            {
                live.Clear();
                live.AddRange(heldSorted);
                for (int i = 0; i < count; i++) live.Add(free[idx[i]]);
                live.Sort();
                double mx = 0, sq = 0;
                for (int i = 0; i < live.Count - 1; i++)
                {
                    double g = live[i + 1] - live[i];
                    if (g > mx) mx = g;
                    sq += g * g;
                }
                double asym = 0;
                foreach (double p in live)
                {
                    double m = 2.0 * mid - p, dMin = double.MaxValue;
                    foreach (double q in live)
                    {
                        double d = Math.Abs(q - m);
                        if (d < dMin) dMin = d;
                    }
                    asym += dMin;
                }
                bool better;
                if (mx < bestMax - 0.5) better = true;
                else if (mx > bestMax + 0.5) better = false;
                else if (asym < bestAsym - 0.5) better = true;
                else if (asym > bestAsym + 0.5) better = false;
                else better = sq < bestSq - 1e-6;
                if (!better) return;
                bestMax = mx; bestAsym = asym; bestSq = sq;
                best = new List<double>(count);
                for (int i = 0; i < count; i++) best.Add(free[idx[i]]);
            }

            void Rec(int pos, int start)
            {
                if (pos == count) { Score(); return; }
                for (int i = start; i <= free.Count - (count - pos); i++)
                {
                    idx[pos] = i;
                    Rec(pos + 1, i + 1);
                }
            }
            Rec(0, 0);
            return best ?? fallback ?? new List<double>();
        }

        /// <summary>GPR X/Y kol adedine ulaşmak için en büyük tutulu boşluğun ortasındaki boşta donatıya ek çiroz.</summary>
        private static List<double> PickCirozBarCentersToCount(List<double> allBars, List<double> held, int count, double tol)
        {
            var result = new List<double>();
            if (allBars == null || held == null || count <= 0) return result;
            var live = new List<double>(held);
            for (int n = 0; n < count; n++)
            {
                live.Sort();
                double pick = double.NaN, bestGap = 0, bestD = double.MaxValue;
                for (int i = 0; i < live.Count - 1; i++)
                {
                    double lo = live[i], hi = live[i + 1];
                    double g = hi - lo;
                    if (g < 0.5 || g < bestGap - 0.05) continue;
                    double target = (lo + hi) * 0.5;
                    foreach (double b in allBars)
                    {
                        if (b <= lo + tol || b >= hi - tol) continue;
                        double d = Math.Abs(b - target);
                        if (g > bestGap + 0.05 || d < bestD)
                        {
                            bestGap = g;
                            bestD = d;
                            pick = b;
                        }
                    }
                }
                if (double.IsNaN(pick)) break;
                live.Add(pick);
                result.Add(pick);
            }
            return result;
        }

        private void DrawKolonKesitCirozC(
            Transaction tr, BlockTableRecord btr,
            double bx, double yBot, double yTop, double rad, double hook90, double hook135,
            bool leftLeg, bool hook135OnTop, string cirozLayer = null)
        {
            double c45 = Math.Cos(Math.PI / 4.0);
            double b90 = Math.Tan(Math.PI / 8.0);
            double b135 = Math.Tan(135.0 * Math.PI / 180.0 / 4.0);
            if (leftLeg && hook135OnTop)
            {
                var p45 = new Point2d(bx + rad * c45, yTop + rad * c45);
                var tip135 = new Point2d(p45.X + hook135 * c45, p45.Y - hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(bx + hook90, yBot - rad),
                    new Point2d(bx, yBot - rad),
                    new Point2d(bx - rad, yBot),
                    new Point2d(bx - rad, yTop),
                    p45,
                    tip135
                }, new[] { 0.0, -b90, 0.0, -b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
            else if (leftLeg)
            {
                var p45 = new Point2d(bx + rad * c45, yBot - rad * c45);
                var tip135 = new Point2d(p45.X + hook135 * c45, p45.Y + hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(bx + hook90, yTop + rad),
                    new Point2d(bx, yTop + rad),
                    new Point2d(bx - rad, yTop),
                    new Point2d(bx - rad, yBot),
                    p45,
                    tip135
                }, new[] { 0.0, b90, 0.0, b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
            else if (hook135OnTop)
            {
                var p135 = new Point2d(bx - rad * c45, yTop + rad * c45);
                var tip135 = new Point2d(p135.X - hook135 * c45, p135.Y - hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(bx - hook90, yBot - rad),
                    new Point2d(bx, yBot - rad),
                    new Point2d(bx + rad, yBot),
                    new Point2d(bx + rad, yTop),
                    p135,
                    tip135
                }, new[] { 0.0, b90, 0.0, b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
            else
            {
                var p45 = new Point2d(bx - rad * c45, yBot - rad * c45);
                var tip135 = new Point2d(p45.X - hook135 * c45, p45.Y + hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(bx - hook90, yTop + rad),
                    new Point2d(bx, yTop + rad),
                    new Point2d(bx + rad, yTop),
                    new Point2d(bx + rad, yBot),
                    p45,
                    tip135
                }, new[] { 0.0, -b90, 0.0, -b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
        }

        private void DrawKolonKesitCirozCHorizontal(
            Transaction tr, BlockTableRecord btr,
            double xLeft, double xRight, double by, double rad, double hook90, double hook135,
            bool bottomLeg, bool hook135OnRight, string cirozLayer = null)
        {
            double c45 = Math.Cos(Math.PI / 4.0);
            double b90 = Math.Tan(Math.PI / 8.0);
            double b135 = Math.Tan(135.0 * Math.PI / 180.0 / 4.0);
            if (bottomLeg && hook135OnRight)
            {
                var p45 = new Point2d(xRight + rad * c45, by + rad * c45);
                var tip135 = new Point2d(p45.X - hook135 * c45, p45.Y + hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(xLeft - rad, by + hook90),
                    new Point2d(xLeft - rad, by),
                    new Point2d(xLeft, by - rad),
                    new Point2d(xRight, by - rad),
                    p45,
                    tip135
                }, new[] { 0.0, b90, 0.0, b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
            else if (bottomLeg)
            {
                var p45 = new Point2d(xLeft - rad * c45, by + rad * c45);
                var tip135 = new Point2d(p45.X + hook135 * c45, p45.Y + hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(xRight + rad, by + hook90),
                    new Point2d(xRight + rad, by),
                    new Point2d(xRight, by - rad),
                    new Point2d(xLeft, by - rad),
                    p45,
                    tip135
                }, new[] { 0.0, -b90, 0.0, -b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
            else if (hook135OnRight)
            {
                var p45 = new Point2d(xRight + rad * c45, by - rad * c45);
                var tip135 = new Point2d(p45.X - hook135 * c45, p45.Y - hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(xLeft - rad, by - hook90),
                    new Point2d(xLeft - rad, by),
                    new Point2d(xLeft, by + rad),
                    new Point2d(xRight, by + rad),
                    p45,
                    tip135
                }, new[] { 0.0, -b90, 0.0, -b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
            else
            {
                var p45 = new Point2d(xLeft - rad * c45, by - rad * c45);
                var tip135 = new Point2d(p45.X + hook135 * c45, p45.Y - hook135 * c45);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(xRight + rad, by - hook90),
                    new Point2d(xRight + rad, by),
                    new Point2d(xRight, by + rad),
                    new Point2d(xLeft, by + rad),
                    p45,
                    tip135
                }, new[] { 0.0, b90, 0.0, b135, 0.0, 0.0 }, cirozLayer ?? LayerCirozBeykent);
            }
        }

        private static void IkinciEtriyeHedefKesir(double colLongCm, bool kare, bool forceUc, out double fLo, out double fHi)
        {
            if (forceUc || kare || colLongCm >= KolonKesitIkinciEtriyeBirUcCm - 0.01)
            {
                fLo = 1.0 / 3.0;
                fHi = 2.0 / 3.0;
            }
            else
            {
                fLo = 0.25;
                fHi = 0.75;
            }
        }

        /// <summary>
        /// İki karşı yüzün (a1-b1 ve a2-b2) ortak çubuk hizaları. Adetler eşitse CollectEdgeCoords ile aynı;
        /// değilse yalnız iki yüzde de çubuk bulunan hizalar (karşısı boş donatıya çiroz çizilmez).
        /// </summary>
        private static List<double> KarsilikliYuzKoordinatlari(Point2d a1, Point2d b1, int extras1,
            Point2d a2, Point2d b2, int extras2, bool horizontal)
        {
            var l1 = CollectEdgeCoords(a1, b1, extras1, horizontal);
            if (extras1 == extras2) return l1;
            var l2 = CollectEdgeCoords(a2, b2, extras2, horizontal);
            var ortak = new List<double>();
            foreach (double v in l1)
                if (l2.Any(u => Math.Abs(u - v) < 1.0)) ortak.Add(v);
            return ortak;
        }

        private static List<double> CollectEdgeCoords(Point2d a, Point2d b, int extras, bool horizontal)
        {
            var list = new List<double>(extras + 2);
            list.Add(horizontal ? a.X : a.Y);
            for (int i = 1; i <= extras; i++)
            {
                double t = i / (double)(extras + 1);
                list.Add(horizontal ? a.X + t * (b.X - a.X) : a.Y + t * (b.Y - a.Y));
            }
            list.Add(horizontal ? b.X : b.Y);
            list.Sort();
            return list;
        }

        private static bool TryNearestBarPair(List<double> coords, double t1, double t2, out double lo, out double hi)
        {
            lo = hi = 0;
            if (coords == null || coords.Count < 2) return false;
            if (t1 > t2) { double tmp = t1; t1 = t2; t2 = tmp; }
            int i1 = IndexNearestCoord(coords, t1);
            int i2 = IndexNearestCoord(coords, t2);
            if (i1 > i2) { int it = i1; i1 = i2; i2 = it; }
            if (i1 == i2)
            {
                if (i1 > 0 && (i1 == coords.Count - 1 ||
                    Math.Abs(coords[i1 - 1] - t1) <= Math.Abs(coords[Math.Min(i1 + 1, coords.Count - 1)] - t2)))
                    i1--;
                else if (i2 < coords.Count - 1)
                    i2++;
                else
                    return false;
            }
            lo = coords[i1];
            hi = coords[i2];
            return hi - lo > 1.0;
        }

        private static int IndexNearestCoord(List<double> coords, double t)
        {
            int best = 0;
            double bestD = Math.Abs(coords[0] - t);
            for (int i = 1; i < coords.Count; i++)
            {
                double d = Math.Abs(coords[i] - t);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        private void AppendKolonKesitEtriyePline(
            Transaction tr, BlockTableRecord btr,
            double x0, double y0, double x1, double y1, double rad, double hook,
            string layer = null)
        {
            double c45 = Math.Cos(Math.PI / 4.0);
            var cTl = new Point2d(x0 + rad, y1 - rad);
            var tTop = new Point2d(x0 + rad, y1);
            var tLeft = new Point2d(x0, y1 - rad);
            var p225 = new Point2d(cTl.X - rad * c45, cTl.Y - rad * c45);
            var p45 = new Point2d(cTl.X + rad * c45, cTl.Y + rad * c45);
            var tipTop = new Point2d(p225.X + hook * c45, p225.Y - hook * c45);
            var tipLeft = new Point2d(p45.X + hook * c45, p45.Y - hook * c45);
            double b90 = -Math.Tan(Math.PI / 8.0);
            double b135 = -Math.Tan(135.0 * Math.PI / 180.0 / 4.0);
            var pts = new[]
            {
                tipTop,
                p225,
                tTop,
                new Point2d(x1 - rad, y1),
                new Point2d(x1, y1 - rad),
                new Point2d(x1, y0 + rad),
                new Point2d(x1 - rad, y0),
                new Point2d(x0 + rad, y0),
                new Point2d(x0, y0 + rad),
                tLeft,
                p45,
                tipLeft
            };
            var bul = new[] { 0.0, b135, 0.0, b90, 0.0, b90, 0.0, b90, 0.0, b135, 0.0, 0.0 };
            AppendDonatiPline(tr, btr, pts, bul, string.IsNullOrEmpty(layer) ? LayerEtriye : layer);
        }

        /// <summary>
        /// Açık etriye: üst kol, sağ üst radius yayının merkezine göre döner; çizgi yaya teğet kalır.
        /// </summary>
        private void AppendKolonKesitEtriyeAcikAgiz(
            Transaction tr, BlockTableRecord btr,
            double x0, double y0, double x1, double y1, double rad, double hook)
        {
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return;
            double c45 = Math.Cos(Math.PI / 4.0);
            var cTl = new Point2d(x0 + rad, y1 - rad);
            var tTop = new Point2d(x0 + rad, y1);
            var tLeft = new Point2d(x0, y1 - rad);
            var p225 = new Point2d(cTl.X - rad * c45, cTl.Y - rad * c45);
            var p45 = new Point2d(cTl.X + rad * c45, cTl.Y + rad * c45);
            var tipTop = new Point2d(p225.X + hook * c45, p225.Y - hook * c45);
            var tipLeft = new Point2d(p45.X + hook * c45, p45.Y - hook * c45);
            var fillet = new Point2d(x1 - rad, y1 - rad);
            double topLen = Math.Max((x1 - rad) - tTop.X, 1.0);
            double ang = KesitEtriyeAcikAgizAngRad(topLen);
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            Point2d Lift(Point2d p)
            {
                double dx = p.X - fillet.X, dy = p.Y - fillet.Y;
                return new Point2d(fillet.X + dx * ca + dy * sa, fillet.Y - dx * sa + dy * ca);
            }
            var tTan = Lift(new Point2d(x1 - rad, y1));
            double remainDeg = Math.Max(5.0, 90.0 - ang * 180.0 / Math.PI);
            double bCorner = -Math.Tan(remainDeg * Math.PI / 180.0 / 4.0);
            double b90 = -Math.Tan(Math.PI / 8.0);
            double b135 = -Math.Tan(135.0 * Math.PI / 180.0 / 4.0);
            var pts = new[]
            {
                Lift(tipTop),
                Lift(p225),
                Lift(tTop),
                tTan,
                new Point2d(x1, y1 - rad),
                new Point2d(x1, y0 + rad),
                new Point2d(x1 - rad, y0),
                new Point2d(x0 + rad, y0),
                new Point2d(x0, y0 + rad),
                tLeft,
                p45,
                tipLeft
            };
            var bul = new[] { 0.0, b135, 0.0, bCorner, 0.0, b90, 0.0, b90, 0.0, b135, 0.0, 0.0 };
            AppendDonatiPline(tr, btr, pts, bul, LayerEtriye);
        }

        /// <summary>
        /// Açık ağız: sol üst kanca radius merkezi ile kaldırılmış kanca radius merkezi arası 12 cm.
        /// Chord = 2·topLen·sin(θ/2) → θ = 2·asin(6/topLen).
        /// </summary>
        private static double KesitEtriyeAcikAgizAngRad(double topLen)
        {
            if (topLen < 1.0) topLen = 1.0;
            double s = 0.5 * KolonKesitEtriyeAcikAgizKancaMerkezAraCm / topLen;
            if (s > 0.95) s = 0.95;
            if (s < 1e-9) return 0.0;
            return 2.0 * Math.Asin(s);
        }

        private static double KesitEtriyeAcikAgizLiftCm(double w, double rad)
        {
            double topLen = Math.Max(w - 2.0 * rad, 1.0);
            return topLen * Math.Sin(KesitEtriyeAcikAgizAngRad(topLen));
        }

        private static Point2d KesitEtriyeAcikAgizLiftPt(Point2d p, Point2d fillet, double ca, double sa)
        {
            double dx = p.X - fillet.X, dy = p.Y - fillet.Y;
            return new Point2d(fillet.X + dx * ca + dy * sa, fillet.Y - dx * sa + dy * ca);
        }

        /// <summary>Açık ağız: sol kanca ve lift’li üst kanca radius merkezleri + kanca gövde–uç.</summary>
        private static bool TryGetEtriyeAcikAgizKancaGeom(
            double x0, double y0, double x1, double y1, double rad, double hook,
            out Point2d cLeft, out Point2d cTop,
            out Point2d topBody, out Point2d topTip, out Point2d leftBody, out Point2d leftTip)
        {
            cLeft = cTop = topBody = topTip = leftBody = leftTip = new Point2d();
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0 || hook < 1.0)
                return false;
            double c45 = Math.Cos(Math.PI / 4.0);
            var cTl = new Point2d(x0 + rad, y1 - rad);
            var tTop = new Point2d(x0 + rad, y1);
            var p225 = new Point2d(cTl.X - rad * c45, cTl.Y - rad * c45);
            var p45 = new Point2d(cTl.X + rad * c45, cTl.Y + rad * c45);
            var tipTop = new Point2d(p225.X + hook * c45, p225.Y - hook * c45);
            var tipLeft = new Point2d(p45.X + hook * c45, p45.Y - hook * c45);
            var fillet = new Point2d(x1 - rad, y1 - rad);
            double topLen = Math.Max((x1 - rad) - tTop.X, 1.0);
            double ang = KesitEtriyeAcikAgizAngRad(topLen);
            double ca = Math.Cos(ang), sa = Math.Sin(ang);
            cLeft = cTl;
            cTop = KesitEtriyeAcikAgizLiftPt(cTl, fillet, ca, sa);
            topBody = KesitEtriyeAcikAgizLiftPt(p225, fillet, ca, sa);
            topTip = KesitEtriyeAcikAgizLiftPt(tipTop, fillet, ca, sa);
            leftBody = p45;
            leftTip = tipLeft;
            return true;
        }

        private static double DistPointToSeg(Point2d p, Point2d a, Point2d b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double len2 = dx * dx + dy * dy;
            if (len2 < 1e-12) return p.GetDistanceTo(a);
            double t = ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / len2;
            if (t < 0.0) t = 0.0;
            else if (t > 1.0) t = 1.0;
            return p.GetDistanceTo(new Point2d(a.X + t * dx, a.Y + t * dy));
        }

        private static bool PointInExt(Extents3d e, Point2d p)
        {
            return p.X >= e.MinPoint.X - 1e-6 && p.X <= e.MaxPoint.X + 1e-6
                && p.Y >= e.MinPoint.Y - 1e-6 && p.Y <= e.MaxPoint.Y + 1e-6;
        }

        private static bool SegHitsAabb(Point2d a, Point2d b, Extents3d e)
        {
            if (PointInExt(e, a) || PointInExt(e, b)) return true;
            double x0 = e.MinPoint.X, y0 = e.MinPoint.Y, x1 = e.MaxPoint.X, y1 = e.MaxPoint.Y;
            return SegsCross(a, b, new Point2d(x0, y0), new Point2d(x1, y0))
                || SegsCross(a, b, new Point2d(x1, y0), new Point2d(x1, y1))
                || SegsCross(a, b, new Point2d(x1, y1), new Point2d(x0, y1))
                || SegsCross(a, b, new Point2d(x0, y1), new Point2d(x0, y0));
        }

        private static bool SegsCross(Point2d a, Point2d b, Point2d c, Point2d d)
        {
            double Cross(Point2d p, Point2d q, Point2d r) =>
                (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
            double d1 = Cross(a, b, c), d2 = Cross(a, b, d), d3 = Cross(c, d, a), d4 = Cross(c, d, b);
            if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
                ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
                return true;
            return false;
        }

        private static double DistBoxToSeg(Extents3d e, Point2d a, Point2d b)
        {
            if (SegHitsAabb(a, b, e)) return 0.0;
            var corners = new[]
            {
                new Point2d(e.MinPoint.X, e.MinPoint.Y),
                new Point2d(e.MaxPoint.X, e.MinPoint.Y),
                new Point2d(e.MinPoint.X, e.MaxPoint.Y),
                new Point2d(e.MaxPoint.X, e.MaxPoint.Y)
            };
            double min = double.MaxValue;
            for (int i = 0; i < corners.Length; i++)
            {
                double d = DistPointToSeg(corners[i], a, b);
                if (d < min) min = d;
            }
            double da = DistPointToAabb(a, e);
            double db = DistPointToAabb(b, e);
            if (da < min) min = da;
            if (db < min) min = db;
            return min;
        }

        private static double DistPointToAabb(Point2d p, Extents3d e)
        {
            double cx = p.X;
            if (cx < e.MinPoint.X) cx = e.MinPoint.X;
            else if (cx > e.MaxPoint.X) cx = e.MaxPoint.X;
            double cy = p.Y;
            if (cy < e.MinPoint.Y) cy = e.MinPoint.Y;
            else if (cy > e.MaxPoint.Y) cy = e.MaxPoint.Y;
            return p.GetDistanceTo(new Point2d(cx, cy));
        }

        /// <summary>
        /// Kanca boyu yazısı: iki kanca radius merkezine eşit mesafede (orta dikme),
        /// yazı kutusu etriyeye değmeyene kadar sola.
        /// </summary>
        private void PlaceEtriyeKancaYaziRadiusOrtasi(
            Transaction tr, BlockTableRecord btr, Database db,
            double x0, double y0, double x1, double y1, double rad, double hook, double txtH)
        {
            if (tr == null || btr == null || db == null) return;
            string hookTxt = hook.ToString("0", CultureInfo.InvariantCulture);
            if (!TryGetEtriyeAcikAgizKancaGeom(x0, y0, x1, y1, rad, hook,
                    out Point2d cLeft, out Point2d cTop,
                    out Point2d tBody, out Point2d tTip, out Point2d lBody, out Point2d lTip))
                return;
            var mid = new Point2d(0.5 * (cLeft.X + cTop.X), 0.5 * (cLeft.Y + cTop.Y));
            double vx = cTop.X - cLeft.X, vy = cTop.Y - cLeft.Y;
            var left = new Vector2d(-vy, vx);
            if (left.X > 0.0) left = new Vector2d(-left.X, -left.Y);
            if (left.Length < 1e-6) left = new Vector2d(-1.0, 0.0);
            else left = left.GetNormal();
            ObjectId id = DrawKesitAcilimDonatiYazi(tr, btr, db, new Point3d(mid.X, mid.Y, 0), hookTxt, txtH, 0.0);
            double gap = KolonDuseyOlcuCizimCm(1.0);
            if (gap < 0.4) gap = 0.4;
            SnapTextBoxLeftOffKanca(tr, id, mid, left, tBody, tTip, lBody, lTip, gap);
        }

        private static void SnapTextBoxLeftOffKanca(
            Transaction tr, ObjectId id, Point2d mid, Vector2d left,
            Point2d t0, Point2d t1, Point2d l0, Point2d l1, double gap)
        {
            if (tr == null || id.IsNull || id.IsErased) return;
            try
            {
                var ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity;
                if (ent == null) return;
                double t = 0.0;
                for (int i = 0; i < 24; i++)
                {
                    Extents3d ext;
                    try { ext = ent.GeometricExtents; }
                    catch { return; }
                    if (!IsFinitePoint(ext.MinPoint) || !IsFinitePoint(ext.MaxPoint)) return;
                    double cx = 0.5 * (ext.MinPoint.X + ext.MaxPoint.X);
                    double cy = 0.5 * (ext.MinPoint.Y + ext.MaxPoint.Y);
                    double tx = mid.X + left.X * t;
                    double ty = mid.Y + left.Y * t;
                    double mdx = tx - cx, mdy = ty - cy;
                    if (Math.Abs(mdx) >= 0.01 || Math.Abs(mdy) >= 0.01)
                        ent.TransformBy(Matrix3d.Displacement(new Vector3d(mdx, mdy, 0)));
                    try { ext = ent.GeometricExtents; }
                    catch { return; }
                    double d = DistBoxToSeg(ext, t0, t1);
                    double d2 = DistBoxToSeg(ext, l0, l1);
                    if (d2 < d) d = d2;
                    if (d >= gap) return;
                    t += Math.Max(0.4, gap - d);
                    if (t > 40.0) return;
                }
            }
            catch { }
        }

        private static void AddKesitEtriyeBox(List<(double midX, double w, double h)> dest, double midX, double w, double h)
        {
            if (dest == null || w < 4.0 || h < 4.0) return;
            dest.Add((midX, w, h));
        }

        /// <summary>
        /// Takım (kesit + etriye açılım) sağ taşıması: 2. kolon etriyesi kesitin sağına çıkar.
        /// 120 cm ölçü takımın en sağ elemanına göre; taşma kesit genişliğinden düşülür.
        /// </summary>
        private static double EstimateKesitTakimExtraRightCm(Envelope e, bool isPerdeKesit)
        {
            if (e == null || isPerdeKesit) return 0.0;
            double pas = KolonKesitPaspayiCm;
            double w0 = e.Width - 2.0 * pas;
            if (w0 < 4.0) return 0.0;
            if (!KolonKesitIkinciEtriyeKenarYeter(e.Width, e.Height))
                return 0.0;
            bool uc = KolonKesitIkinciEtriyeKenarYeter(e.Width, e.Height)
                && KolonKesitIkinciEtriyeKenarYeter(e.Height, e.Width);
            bool kare = Math.Abs(e.Width - e.Height) < 3.0;
            double spanFrac = (uc || kare || e.Width >= KolonKesitIkinciEtriyeBirUcCm - 0.01)
                ? (1.0 / 3.0) : 0.5;
            double w1 = spanFrac * e.Width + 2.0 * KolonKesitEtriyeRadiusCm;
            if (w1 < 4.0) w1 = 4.0;
            double firstX1 = e.MaxX - pas;
            double secondX1 = firstX1 + KolonKesitEtriyeAcilimYanGapCm + w1;
            return Math.Max(0.0, secondX1 - e.MaxX);
        }

        private bool TryPerdeKesitDuseyAcilimAdet(
            Envelope e, int floorIndex, int colNo,
            out int ucDia, out int nUcToplam, out int gvDia, out int nGvToplam)
        {
            ucDia = 14;
            gvDia = 12;
            nUcToplam = 0;
            nGvToplam = 0;
            if (e == null) return false;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0 || lw < 6.0 * bw - 0.01) return false;
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            if (lu < 8.0) return false;

            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            int ucPerLayer = 8, govdePerLayer = 0;
            if (_kolonDuseyGpr != null && _model?.Floors != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donatiRaw, out _) &&
                KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(donatiRaw, out int pUc, out int dUc, out int pGv, out int dGv))
            {
                ucPerLayer = pUc;
                ucDia = BaslikMinCapMm(dUc); // TBDY: perde ucunda en az Ø14
                govdePerLayer = pGv;
                gvDia = dGv;
            }
            TryInterpolatePerdeBaslikGecisUcDonati(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia);
            if (ucDia < 6) ucDia = 14;
            if (gvDia < 6) gvDia = 12;
            ApplyPerdeUstKatEnAz(lw, bw, floorIndex, colNo, ref ucPerLayer, ref ucDia, ref govdePerLayer, ref gvDia);
            return PerdeCizilenAdet(e, lu, ucPerLayer, ucDia, govdePerLayer, out nUcToplam, out nGvToplam,
                PerdeAltKatAlinTek(lw, bw, floorIndex, colNo));
        }

        /// <summary>Perde kesitte verilen uç/gövde katman adedinden çizilen toplam uç ve gövde düşey adedi.</summary>
        private bool PerdeCizilenAdet(
            Envelope e, double lu, int ucPerLayer, int ucDia, int govdePerLayer,
            out int nUcToplam, out int nGvToplam, bool alinTek = false)
        {
            nUcToplam = 0;
            nGvToplam = 0;
            if (e == null || lu < 8.0) return false;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            int nUcEnd = Math.Max(4, ucPerLayer);
            double govdeSpan = Math.Max(1.0, lw - 2.0 * lu - 2.0 * pas);
            int nGovdeFace = ResolvePerdeGovdeYuzAdet(govdePerLayer, govdeSpan);

            double minInner = 2.0 * rad + 2.0;
            double innerPas = pas;
            if (lu - 2.0 * pas < minInner)
                innerPas = Math.Max(0.0, (lu - minInner) * 0.5);
            double barLo = pas + rad;
            double sKenar = bw - 2.0 * barLo;
            double longSpan = lu - innerPas - pas - 2.0 * rad;
            if (sKenar < 1.0) sKenar = 1.0;
            if (longSpan < 1.0) longSpan = 1.0;
            ResolvePerdeUcBarDagilim(nUcEnd, longSpan, sKenar, ucDia / 10.0, alinTek, out int nLongUse, out int nEndUse, out bool useInner);
            int nDrawn = 2 * nLongUse + Math.Max(0, nEndUse - 2) + (useInner ? Math.Max(0, nEndUse - 2) : 0);
            if (nDrawn < 4) nDrawn = nUcEnd;
            nUcToplam = 2 * nDrawn;

            bool longIsX = e.Width >= e.Height;
            if (longIsX)
            {
                double xL0 = e.MinX + barLo, xL1 = e.MinX + lu - innerPas - rad;
                double xR0 = e.MaxX - lu + innerPas + rad, xR1 = e.MaxX - barLo;
                if (xL1 < xL0 + 1.0) xL1 = xL0;
                if (xR1 < xR0 + 1.0) xR0 = xR1;
                var xsL = PerdeKesitEsitKonumlar(xL0, xL1, nLongUse);
                var xsR = PerdeKesitEsitKonumlar(xR0, xR1, nLongUse);
                if (xsL.Length > 0 && xsR.Length > 0)
                {
                    double innerL = xsL[xsL.Length - 1], innerR = xsR[0];
                    // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                    nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerR - innerL);
                }
            }
            else
            {
                double yB0 = e.MinY + barLo, yB1 = e.MinY + lu - innerPas - rad;
                double yT0 = e.MaxY - lu + innerPas + rad, yT1 = e.MaxY - barLo;
                if (yB1 < yB0 + 1.0) yB1 = yB0;
                if (yT1 < yT0 + 1.0) yT0 = yT1;
                var ysB = PerdeKesitEsitKonumlar(yB0, yB1, nLongUse);
                var ysT = PerdeKesitEsitKonumlar(yT0, yT1, nLongUse);
                if (ysB.Length > 0 && ysT.Length > 0)
                {
                    double innerB = ysB[ysB.Length - 1], innerT = ysT[0];
                    // TBDY 7.6.3.1: gövde düşey aralık ≤25 cm — GPR adedi taban, gerekirse artır.
                    nGovdeFace = CapGovdeYuzAdet(nGovdeFace, innerT - innerB);
                }
            }
            nGvToplam = 2 * nGovdeFace;
            return nUcToplam > 0 || nGvToplam > 0;
        }

        private void OverlayPerdeKesitDuseyAdet(
            SortedDictionary<int, int> byDia, Envelope e, int floorIndex, int colNo)
        {
            if (byDia == null) return;
            if (!TryPerdeKesitDuseyAcilimAdet(e, floorIndex, colNo, out int ucDia, out int nUc, out int gvDia, out int nGv))
                return;
            if (ucDia == gvDia)
            {
                int n = nUc + nGv;
                if (n > 0) byDia[ucDia] = n;
                return;
            }
            if (ucDia >= 6 && nUc > 0) byDia[ucDia] = nUc;
            if (gvDia >= 6 && nGv > 0) byDia[gvDia] = nGv;
        }

        /// <summary>
        /// Kesitte alt kat/başlık düşeyi üst kattan az olmasın diye arttırılır.
        /// Açılım etiketi aynı adedi kullansın.
        /// </summary>
        private void OverlayKolonBaslikDuseyAdet(
            int floorIndex, int colNo, ref SortedDictionary<int, int> byDia)
        {
            if (!TryResolveKolonAltKatDuseyDonati(floorIndex, colNo, out _, out _, out _, out string drawOzet))
                return;
            if (string.IsNullOrWhiteSpace(drawOzet)) return;
            if (!KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(drawOzet, out var adj) ||
                adj == null || adj.Count == 0)
                return;
            byDia = adj;
        }

        /// <summary>
        /// Poligon kesit: perde uç etriyesi ve perde yatay gövde açılımı, kola paralel, poligon dışına.
        /// Düşey/gövde donatı açılıma işlenmez.
        /// </summary>
        private double DrawPoligonKolonKesitParcaAcilimlari(
            Transaction tr, BlockTableRecord btr, Envelope overall, Geometry g,
            List<(double x0, double y0, double x1, double y1)> rects,
            List<(double x0, double y0, double x1, double y1, bool longIsX, bool hasInnerCut, bool innerIsMax)> etBoxes,
            List<(Envelope env, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            int adet, int diaMm,
            int floorIndex, int colNo, double storyZBot, double storyZTop)
        {
            double takimMaxY = overall != null ? overall.MaxY + PoligonKolonDisOlcuToplamCm : 0.0;
            if (tr == null || btr == null) return takimMaxY;
            double cx = overall != null ? 0.5 * (overall.MinX + overall.MaxX) : 0.0;
            double cy = overall != null ? 0.5 * (overall.MinY + overall.MaxY) : 0.0;
            if (g != null && !g.IsEmpty)
            {
                try
                {
                    var c = g.Centroid;
                    cx = c.X;
                    cy = c.Y;
                }
                catch { }
            }
            double gap = PoligonKolonDisOlcuToplamCm + 12.0;
            if (etBoxes != null)
            for (int i = 0; i < etBoxes.Count; i++)
            {
                var b = etBoxes[i];
                double bx0 = Math.Min(b.x0, b.x1), bx1 = Math.Max(b.x0, b.x1);
                double by0 = Math.Min(b.y0, b.y1), by1 = Math.Max(b.y0, b.y1);
                double ew = bx1 - bx0, eh = by1 - by0;
                if (ew < 4.0 || eh < 4.0) continue;
                double mx = 0.5 * (bx0 + bx1), my = 0.5 * (by0 + by1);
                double prx0 = bx0, pry0 = by0, prx1 = bx1, pry1 = by1;
                bool longIsX = b.longIsX;
                bool isPerdeEt = b.hasInnerCut;
                if (rects != null)
                {
                    double bestA = isPerdeEt ? -1.0 : double.MaxValue;
                    for (int k = 0; k < rects.Count; k++)
                    {
                        var r = rects[k];
                        double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                        double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                        if (mx < rx0 - 1.0 || mx > rx1 + 1.0 || my < ry0 - 1.0 || my > ry1 + 1.0)
                            continue;
                        double rw = rx1 - rx0, rh = ry1 - ry0;
                        bool rLongX = rw + 0.01 >= rh;
                        bool rPerde = IsDepremPerdeBoyOrani(Math.Max(rw, rh), Math.Min(rw, rh));
                        double a = Math.Max(1.0, rw * rh);
                        if (isPerdeEt)
                        {
                            if (!rPerde || rLongX != longIsX) continue;
                            if (a <= bestA) continue;
                        }
                        else if (a >= bestA)
                            continue;
                        else
                            longIsX = rLongX;
                        bestA = a;
                        prx0 = rx0; pry0 = ry0; prx1 = rx1; pry1 = ry1;
                    }
                }
                double rcx = 0.5 * (prx0 + prx1), rcy = 0.5 * (pry0 + pry1);
                int dirX = 0, dirY = 0;
                if (longIsX)
                    dirY = rcy >= cy - 1e-6 ? 1 : -1;
                else
                    dirX = rcx >= cx - 1e-6 ? 1 : -1;
                double ax0, ay0, ax1, ay1;
                if (dirY > 0)
                {
                    ay0 = pry1 + gap;
                    ay1 = ay0 + eh;
                    ax0 = bx0;
                    ax1 = bx1;
                }
                else if (dirY < 0)
                {
                    ay1 = pry0 - gap;
                    ay0 = ay1 - eh;
                    ax0 = bx0;
                    ax1 = bx1;
                }
                else if (dirX > 0)
                {
                    ax0 = prx1 + gap;
                    ax1 = ax0 + ew;
                    ay0 = by0;
                    ay1 = by1;
                }
                else
                {
                    ax1 = prx0 - gap;
                    ax0 = ax1 - ew;
                    ay0 = by0;
                    ay1 = by1;
                }
                DrawPoligonParcaEtriyeAcilimAt(tr, btr, ax0, ay0, ax1, ay1, dirX, dirY, adet, diaMm);
                if (dirY > 0)
                {
                    double lift = KesitEtriyeAcikAgizLiftCm(Math.Max(ax1 - ax0, 1.0), KolonKesitEtriyeRadiusCm);
                    takimMaxY = Math.Max(takimMaxY, ay1 + lift + 4.0);
                }
            }

            if (rects == null) return takimMaxY;
            double govdeGap = PoligonKolonDisOlcuToplamCm + 12.0 + 50.0;
            for (int k = 0; k < rects.Count; k++)
            {
                var r = rects[k];
                double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                double rw = rx1 - rx0, rh = ry1 - ry0;
                if (rw < 8.0 || rh < 8.0) continue;
                if (!IsDepremPerdeBoyOrani(Math.Max(rw, rh), Math.Min(rw, rh))) continue;
                bool longIsX = rw + 0.01 >= rh;
                double rcx = 0.5 * (rx0 + rx1), rcy = 0.5 * (ry0 + ry1);
                int dirX = 0, dirY = 0;
                if (longIsX)
                    dirY = rcy >= cy - 1e-6 ? 1 : -1;
                else
                    dirX = rcx >= cx - 1e-6 ? 1 : -1;
                double far;
                if (dirY > 0) far = ry1 + govdeGap;
                else if (dirY < 0) far = ry0 - govdeGap;
                else if (dirX > 0) far = rx1 + govdeGap;
                else far = rx0 - govdeGap;
                DrawPoligonParcaGovdeYatayAcilim(
                    tr, btr, rx0, ry0, rx1, ry1, longIsX, dirX, dirY, far,
                    floorIndex, colNo, storyZBot, storyZTop, koller);
                if (dirY > 0)
                    takimMaxY = Math.Max(takimMaxY, far + 5.0);
            }
            return takimMaxY;
        }

        /// <summary>Kol görünüşü: yalnız o renkli dikdörtgenin etriye açılımları (düşey donatı değil).</summary>
        private void DrawPoligonArmGorunusEtriyeAcilimlari(
            Transaction tr, BlockTableRecord btr,
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            Func<double, double> X, Func<double, double> Y,
            double zMin, int adet, int diaMm, int colNo)
        {
            if (tr == null || btr == null || stories == null || stories.Count == 0 || X == null || Y == null)
                return;
            var st = stories[0];
            if (st.poly == null || st.poly.IsEmpty) return;
            Geometry g;
            try { g = rot != null ? rot.Transform(st.poly) : st.poly; }
            catch { g = st.poly; }
            var e = g.EnvelopeInternal;
            if (e == null || e.Width < 8.0 || e.Height < 4.0) return;
            var boxes = CollectPoligonRectEtriyeKutulari(e, st.floorIndex, colNo);
            if (boxes == null || boxes.Count == 0) return;
            double gap = 40.0;
            double y1 = Y(zMin) - gap;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                double w = Math.Abs(b.x1 - b.x0);
                double h = Math.Abs(b.y1 - b.y0);
                if (w < 4.0 || h < 4.0) continue;
                double x0 = X(Math.Min(b.x0, b.x1));
                double x1 = X(Math.Max(b.x0, b.x1));
                if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }
                double y0 = y1 - h;
                DrawPoligonParcaEtriyeAcilimAt(tr, btr, x0, y0, x1, y1, 0, -1, adet, diaMm);
            }
        }

        /// <summary>Kesitteki etriye kutuları: perde uçları veya kolon 1. etriye.</summary>
        private List<(double x0, double y0, double x1, double y1)> CollectPoligonRectEtriyeKutulari(
            Envelope e, int floorIndex, int colNo)
        {
            var list = new List<(double x0, double y0, double x1, double y1)>();
            if (e == null) return list;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0) return list;
            double pas = KolonKesitPaspayiCm;
            double rad = KolonKesitEtriyeRadiusCm;
            double minInner = 2.0 * rad + 2.0;
            if (IsDepremPerdeBoyOrani(lw, bw))
            {
                bool longIsX = e.Width >= e.Height;
                double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
                if (lu < 8.0) lu = Math.Max(bw, 30.0);
                double InnerPas(double luUse)
                {
                    if (luUse - 2.0 * pas < minInner)
                        return Math.Max(0.0, (luUse - minInner) * 0.5);
                    return pas;
                }
                if (longIsX)
                {
                    list.Add((e.MinX + pas, e.MinY + pas, e.MinX + lu - InnerPas(lu), e.MaxY - pas));
                    list.Add((e.MaxX - lu + InnerPas(lu), e.MinY + pas, e.MaxX - pas, e.MaxY - pas));
                }
                else
                {
                    list.Add((e.MinX + pas, e.MinY + pas, e.MaxX - pas, e.MinY + lu - InnerPas(lu)));
                    list.Add((e.MinX + pas, e.MaxY - lu + InnerPas(lu), e.MaxX - pas, e.MaxY - pas));
                }
            }
            else
            {
                list.Add((e.MinX + pas, e.MinY + pas, e.MaxX - pas, e.MaxY - pas));
            }
            return list;
        }

        private void DrawPoligonParcaEtriyeAcilimAt(
            Transaction tr, BlockTableRecord btr,
            double x0, double y0, double x1, double y1,
            int dirX, int dirY, int adet, int diaMm)
        {
            if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }
            if (y1 < y0) { double t = y0; y0 = y1; y1 = t; }
            double w = x1 - x0, h = y1 - y0;
            if (w < 4.0 || h < 4.0) return;
            if (adet < 1) adet = 1;
            if (diaMm < 6) diaMm = 8;
            double rad = KolonKesitEtriyeRadiusCm;
            double hook = EtriyeAcilimKancaCm(diaMm);
            const double txtH = 8.0;
            const double txtOff = 7.0;
            var db = btr.Database;
            AppendKolonKesitEtriyePline(tr, btr, x0, y0, x1, y1, rad, hook, LayerKesitGorunus);
            AppendKolonKesitEtriyeAcikAgiz(tr, btr, x0, y0, x1, y1, rad, hook);
            double gapBoy = KolonDuseyOlcuCizimCm(4.0);
            double gapTag = KolonDuseyOlcuCizimCm(5.0);
            double xKolRef = dirX != 0 ? x1 : x0;
            ObjectId idKol = DrawKesitAcilimDonatiYazi(tr, btr, db,
                new Point3d(dirX != 0 ? x1 - txtOff : x0 - txtOff, 0.5 * (y0 + y1), 0),
                h.ToString("0", CultureInfo.InvariantCulture),
                txtH, Math.PI / 2.0);
            SnapTextBoxRightLeftOf(tr, idKol, xKolRef, gapBoy);

            ObjectId idAlt = DrawKesitAcilimDonatiYazi(tr, btr, db,
                new Point3d(0.5 * (x0 + x1), y0 + txtH, 0),
                w.ToString("0", CultureInfo.InvariantCulture),
                txtH, 0.0);
            SnapTextBoxBottomAbove(tr, idAlt, y0, gapBoy);

            PlaceEtriyeKancaYaziRadiusOrtasi(tr, btr, db, x0, y0, x1, y1, rad, hook, txtH);

            double L = Math.Round(2.0 * (w + h) + 2.0 * hook);
            string tag = WithGrupKolonCarpani(string.Format(CultureInfo.InvariantCulture, "{0}\u00F8{1} L={2:0}", adet, diaMm, L));
            if (dirX != 0)
            {
                ObjectId idTag = DrawKesitAcilimDonatiYazi(tr, btr, db,
                    new Point3d(x1 + txtOff + 6.0, 0.5 * (y0 + y1), 0),
                    tag, 10.0, Math.PI / 2.0);
                SnapTextBoxLeftRightOf(tr, idTag, x1, gapTag);
            }
            else
            {
                ObjectId idTag = DrawKesitAcilimDonatiYazi(tr, btr, db,
                    new Point3d(0.5 * (x0 + x1), y0 - txtOff - 6.0, 0),
                    tag, 10.0, 0.0);
                SnapTextBoxTopBelow(tr, idTag, y0, gapTag);
            }
        }

        private void DrawPoligonParcaGovdeYatayAcilim(
            Transaction tr, BlockTableRecord btr,
            double rx0, double ry0, double rx1, double ry1,
            bool longIsX, int dirX, int dirY, double far,
            int floorIndex, int colNo, double storyZBot, double storyZTop,
            List<(Envelope env, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller = null)
        {
            if (tr == null || btr == null) return;
            double lw = Math.Max(rx1 - rx0, ry1 - ry0);
            double bw = Math.Min(rx1 - rx0, ry1 - ry0);
            if (bw < 8.0 || !IsDepremPerdeBoyOrani(lw, bw)) return;
            double kenar = PerdeKesitYatayKenarCm;
            double stem = lw - 2.0 * kenar;
            if (stem < 8.0) return;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            if (diaMm < 6) diaMm = 8;
            string etRaw = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out _, out etRaw);
            ParsePerdeEtriyeAralikCm(etRaw, out double sGovde, out _);
            int sGvCm = Math.Max(5, (int)Math.Round(sGovde));
            double hStory = storyZTop > storyZBot + 1.0 ? storyZTop - storyZBot : 280.0;
            if (!TryKolonEtriyeAdetAralik(hStory, sGvCm, out int adet, out _) || adet < 1)
                adet = 1;
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            double luLoUse = lu, luHiUse = lu;
            if (koller != null)
            {
                double mx = 0.5 * (rx0 + rx1), my = 0.5 * (ry0 + ry1);
                for (int i = 0; i < koller.Count; i++)
                {
                    var k = koller[i];
                    if (k.env == null || k.longIsX != longIsX) continue;
                    if (mx < k.env.MinX - 1.0 || mx > k.env.MaxX + 1.0 ||
                        my < k.env.MinY - 1.0 || my > k.env.MaxY + 1.0)
                        continue;
                    luLoUse = k.luLo;
                    luHiUse = k.luHi;
                    break;
                }
            }
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            double lb = Ts500KenetlenmeLbCm(diaMm, fck, fyk);
            bool gonyeLo = (luLoUse - kenar) + 0.01 < lb;
            bool gonyeHi = (luHiUse - kenar) + 0.01 < lb;
            double hk = 0.0;
            if (gonyeLo || gonyeHi)
            {
                hk = CeilTo5Cm(12.0 * diaMm / 10.0);
                if (hk > bw * 0.45) hk = Math.Max(2.0, bw * 0.45);
            }
            double L = Math.Round(stem + (gonyeLo ? hk : 0.0) + (gonyeHi ? hk : 0.0));
            double half = 0.5 * KolonDuseyOlcuCizimCm(PerdeKesitGovdeYatayCiftAralikCm);
            string tag = WithGrupKolonCarpani(string.Format(CultureInfo.InvariantCulture, "2x{0}\u00F8{1} L={2:0}", adet, diaMm, L));
            double hkToward = hk;
            if (longIsX)
            {
                if (dirY > 0) hkToward = -hk;
                double cx = 0.5 * (rx0 + rx1);
                double a0 = cx - 0.5 * stem, a1 = cx + 0.5 * stem;
                double yMid = far;
                double yA = yMid + (dirY >= 0 ? half : -half);
                double yB = yMid - (dirY >= 0 ? half : -half);
                DrawPoligonGovdeYatayCift(tr, btr, true, a0, a1, yA, yB, hkToward, gonyeLo, gonyeHi);
                DrawBeamLabel(tr, btr, btr.Database, new Point3d(cx, yMid, 0),
                    tag, 10.0, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
            }
            else
            {
                if (dirX > 0) hkToward = -hk;
                double cy = 0.5 * (ry0 + ry1);
                double a0 = cy - 0.5 * stem, a1 = cy + 0.5 * stem;
                double xMid = far;
                double xA = xMid + (dirX >= 0 ? half : -half);
                double xB = xMid - (dirX >= 0 ? half : -half);
                DrawPoligonGovdeYatayCift(tr, btr, false, a0, a1, xA, xB, hkToward, gonyeLo, gonyeHi);
                DrawBeamLabel(tr, btr, btr.Database, new Point3d(xMid, cy, 0),
                    tag, 10.0, Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
            }
        }

        /// <summary>Poligon parça çiroz açılımı: kalınlık yönü gövde, dışa.</summary>
        private void DrawPoligonParcaCirozAcilim(
            Transaction tr, BlockTableRecord btr,
            double rx0, double ry0, double rx1, double ry1,
            bool longIsX, int dirX, int dirY, double far,
            int floorIndex, int colNo, double storyZBot, double storyZTop, int adet)
        {
            if (tr == null || btr == null) return;
            double rw = rx1 - rx0, rh = ry1 - ry0;
            if (rw < 8.0 || rh < 8.0) return;
            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            if (diaMm < 6) diaMm = 8;
            if (adet < 1) adet = 1;
            double pas = KolonKesitPaspayiCm;
            double radEt = KolonKesitEtriyeRadiusCm;
            double barLo = pas + radEt;
            double spanShort = Math.Min(rw, rh) - 2.0 * barLo;
            if (spanShort < 4.0) spanShort = Math.Max(4.0, Math.Min(rw, rh) - 8.0);
            double stemShort = CirozAcilimStemCm(spanShort);
            double spanLong = Math.Max(rw, rh) - 2.0 * barLo;
            if (spanLong < 4.0) spanLong = Math.Max(4.0, Math.Max(rw, rh) - 8.0);
            double stemLong = CirozAcilimStemCm(spanLong);
            double hook135 = EtriyeAcilimKancaCm(diaMm);
            double hook90 = CirozAcilimHook90Cm(diaMm);
            double cr = KolonKesitCirozRadiusCm;
            bool isPerde = IsDepremPerdeBoyOrani(Math.Max(rw, rh), Math.Min(rw, rh));
            void DrawOne(double stem, double midA, double midB, bool alongX, int shift)
            {
                if (stem < 4.0) return;
                double L = Math.Round(stem + hook90 + hook135);
                string tag = WithGrupKolonCarpani(string.Format(CultureInfo.InvariantCulture, "{0}\u00F8{1} L={2:0}", adet, diaMm, L));
                double off = shift * 22.0;
                if (alongX)
                {
                    double y = midB + off;
                    double xL = midA - 0.5 * stem, xR = midA + 0.5 * stem;
                    DrawKolonKesitCirozCHorizontal(tr, btr, xL, xR, y, cr, hook90, hook135,
                        bottomLeg: dirY < 0, hook135OnRight: false);
                    DrawBeamLabel(tr, btr, btr.Database, new Point3d(midA, y + 10.0, 0),
                        tag, 8.0, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                }
                else
                {
                    double x = midB + off;
                    double y0 = midA - 0.5 * stem, y1 = midA + 0.5 * stem;
                    DrawKolonKesitCirozC(tr, btr, x, y0, y1, cr, hook90, hook135,
                        leftLeg: dirX < 0, hook135OnTop: false);
                    DrawBeamLabel(tr, btr, btr.Database, new Point3d(x, midA, 0),
                        tag, 8.0, Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                }
            }
            if (longIsX)
            {
                double cx = 0.5 * (rx0 + rx1);
                DrawOne(stemShort, cx, far, true, 0);
                if (!isPerde)
                    DrawOne(stemLong, cx, far, true, dirY >= 0 ? 1 : -1);
            }
            else
            {
                double cy = 0.5 * (ry0 + ry1);
                DrawOne(stemShort, cy, far, false, 0);
                if (!isPerde)
                    DrawOne(stemLong, cy, far, false, dirX >= 0 ? 1 : -1);
            }
        }

        private void DrawPoligonGovdeYatayCift(
            Transaction tr, BlockTableRecord btr, bool alongX,
            double a0, double a1, double pA, double pB, double hk, bool gonye0, bool gonye1)
        {
            double mag = Math.Abs(hk);
            bool anyG = (gonye0 || gonye1) && mag >= 1.0;
            double stg = anyG ? PerdeKesitGovdeYataySasirtmaCm : 0.0;
            // Çift gövde: gönyeler birbirine baksın (pA ↔ pB).
            double hkA = anyG ? (pB >= pA ? mag : -mag) : 0.0;
            double hkB = anyG ? (pA >= pB ? mag : -mag) : 0.0;
            AppendGonyeliDonatiBar(tr, btr, alongX, a0 - 0.5 * stg, a1 - 0.5 * stg, pA, gonye0, gonye1, hkA, writeHookLabel: anyG);
            AppendGonyeliDonatiBar(tr, btr, alongX, a0 + 0.5 * stg, a1 + 0.5 * stg, pB, gonye0, gonye1, hkB, writeHookLabel: false);
        }

        /// <summary>
        /// Kesit altı etriye açılımı: kancalı orijinal (KESIT GORUNUS) + açık ağız (ETRIYE).
        /// Kolon: 1. kesit altı, 2. onun sağı, 3. birincinin altı. Perde uçları kesit midX hizası.
        /// Kanca 10φ; kanca yazısı açık kancanın solunda/üstünde.
        /// </summary>
        private double DrawKolonKesitEtriyeAcilim(
            Transaction tr, BlockTableRecord btr,
            Envelope sectionE,
            List<(double midX, double w, double h)> boxes,
            int diaMm,
            int adet,
            int sCm,
            bool isPerdeKesit,
            out double xMax,
            out double yCirozBelow,
            double yTopOverride = double.NaN,
            double minHookCm = 0.0, bool showQuantity = true, double radiusCm = double.NaN,
            double textHeightCm = double.NaN, string labelPrefix = "")
        {
            xMax = sectionE != null ? sectionE.MaxX : 0.0;
            double yTop = sectionE != null
                ? sectionE.MinY - (isPerdeKesit
                    ? KolonDuseyOlcuCizimCm(PerdeKesitBaslikOlcuOfsetCm)
                        + KolonDuseyOlcuCizimCm(PerdeKesitUzunlukOlcuBaslikAltiCm)
                        + KolonDuseyOlcuCizimCm(PerdeKesitEtriyeAcilimOlcuAltiCm)
                    : Kolon50GorunusCiftOlcuAraCm + KolonKesitEtriyeAcilimGapCm)
                : 0.0;
            if (!double.IsNaN(yTopOverride))
                yTop = yTopOverride;
            yCirozBelow = yTop;
            if (tr == null || btr == null || sectionE == null || boxes == null || boxes.Count == 0)
                return yTop;
            double rad = double.IsNaN(radiusCm) ? KolonKesitEtriyeRadiusCm : radiusCm;
            double hook = Math.Max(minHookCm, EtriyeAcilimKancaCm(diaMm));
            if (adet < 1) adet = 1;
            if (diaMm < 6) diaMm = 8;
            double txtH = double.IsNaN(textHeightCm) ? 8.0 : textHeightCm;
            double tagH = double.IsNaN(textHeightCm) ? 10.0 : textHeightCm;
            const double txtOff = 7.0;
            var db = btr.Database;

            var ordered = new List<(double midX, double w, double h)>();
            foreach (var b in boxes)
            {
                if (b.w >= 4.0 && b.h >= 4.0) ordered.Add(b);
            }
            if (isPerdeKesit)
            {
                ordered.Sort((a, b) =>
                {
                    if (Math.Abs(a.midX - b.midX) < 8.0)
                        return b.w.CompareTo(a.w);
                    return a.midX.CompareTo(b.midX);
                });
            }

            double AcikAgizLift(double w) => KesitEtriyeAcikAgizLiftCm(w, rad);

            double prevX1 = double.NegativeInfinity;
            double yBot = yTop;
            double firstX0 = 0, firstX1 = 0, firstTagBot = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                var b = ordered[i];
                double x0;
                double y1;
                if (isPerdeKesit)
                {
                    x0 = b.midX - b.w * 0.5;
                    if (x0 < prevX1 + KolonKesitEtriyeAcilimYanGapCm)
                        x0 = prevX1 + KolonKesitEtriyeAcilimYanGapCm;
                    y1 = yTop;
                }
                else if (i == 0)
                {
                    x0 = 0.5 * (sectionE.MinX + sectionE.MaxX) - b.w * 0.5;
                    y1 = yTop;
                }
                else if (i == 1)
                {
                    x0 = firstX1 + KolonKesitEtriyeAcilimYanGapCm;
                    y1 = yTop;
                }
                else
                {
                    x0 = firstX0;
                    y1 = firstTagBot - KolonKesitEtriyeAcilimAltGapCm - AcikAgizLift(b.w);
                }
                double x1 = x0 + b.w;
                double y0 = y1 - b.h;
                AppendKolonKesitEtriyePline(tr, btr, x0, y0, x1, y1, rad, hook, LayerKesitGorunus);
                AppendKolonKesitEtriyeAcikAgiz(tr, btr, x0, y0, x1, y1, rad, hook);

                double gapBoy = KolonDuseyOlcuCizimCm(4.0);
                double gapTag = KolonDuseyOlcuCizimCm(5.0);

                ObjectId idKol = DrawKesitAcilimDonatiYazi(tr, btr, db,
                    new Point3d(x0 - txtOff, (y0 + y1) * 0.5, 0),
                    b.h.ToString("0", CultureInfo.InvariantCulture),
                    txtH, Math.PI / 2.0);
                SnapTextBoxRightLeftOf(tr, idKol, x0, gapBoy);

                ObjectId idAlt = DrawKesitAcilimDonatiYazi(tr, btr, db,
                    new Point3d((x0 + x1) * 0.5, y0 + txtH, 0),
                    b.w.ToString("0", CultureInfo.InvariantCulture),
                    txtH, 0.0);
                SnapTextBoxBottomAbove(tr, idAlt, y0, gapBoy);

                PlaceEtriyeKancaYaziRadiusOrtasi(tr, btr, db, x0, y0, x1, y1, rad, hook, txtH);

                double L = EtriyeAcilimKesimBoyCm(b.w, b.h, hook);
                string tag = showQuantity
                    ? WithGrupKolonCarpani(string.Format(CultureInfo.InvariantCulture, "{0}\u00F8{1} L={2:0}", adet, diaMm, L))
                    : string.Format(CultureInfo.InvariantCulture, "\u00F8{0} L={1:0}", diaMm, L);
                tag = labelPrefix + tag;
                ObjectId idTag = DrawKesitAcilimDonatiYazi(tr, btr, db,
                    new Point3d((x0 + x1) * 0.5, y0 - txtOff - 6.0, 0),
                    tag, tagH, 0.0);
                SnapTextBoxTopBelow(tr, idTag, y0, gapTag);
                double tagBot = y0 - KolonDuseyOlcuCizimCm(5.0) - tagH;
                try
                {
                    if (!idTag.IsNull)
                    {
                        var tagEnt = tr.GetObject(idTag, OpenMode.ForRead, false) as Entity;
                        if (tagEnt != null)
                            tagBot = tagEnt.GeometricExtents.MinPoint.Y;
                    }
                }
                catch { }
                yBot = Math.Min(yBot, tagBot);

                prevX1 = x1;
                xMax = Math.Max(xMax, x1);
                if (!isPerdeKesit && i == 0)
                {
                    firstX0 = x0;
                    firstX1 = x1;
                    firstTagBot = tagBot;
                    yCirozBelow = tagBot;
                }
                else if (!isPerdeKesit && i == 2)
                    yCirozBelow = tagBot;
            }
            return yBot;
        }

        private ObjectId DrawKesitAcilimDonatiYazi(
            Transaction tr, BlockTableRecord btr, Database db,
            Point3d p, string text, double h, double rot)
        {
            if (tr == null || btr == null || db == null || string.IsNullOrEmpty(text))
                return ObjectId.Null;
            if (!IsFinitePoint(p) || !IsFiniteCoord(h) || h < 0.05) return ObjectId.Null;
            var txt = new DBText
            {
                Layer = LayerDonatiYazisiPerde,
                TextStyleId = GetOrCreateYaziBeykentTextStyle(tr, db),
                Height = h,
                TextString = KolonDonatiTableDrawer.NormalizeDiameterSymbol(text),
                Position = p,
                HorizontalMode = TextHorizontalMode.TextCenter,
                VerticalMode = TextVerticalMode.TextVerticalMid,
                AlignmentPoint = p,
                Rotation = rot
            };
            try { txt.AdjustAlignment(db); } catch { }
            return AppendEntityReturnId(tr, btr, txt);
        }

        private static void NudgeEntityCm(Transaction tr, ObjectId id, double dx, double dy)
        {
            if (tr == null || id.IsNull || id.IsErased) return;
            if (Math.Abs(dx) < 0.01 && Math.Abs(dy) < 0.01) return;
            try
            {
                var ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity;
                if (ent == null) return;
                ent.TransformBy(Matrix3d.Displacement(new Vector3d(dx, dy, 0)));
            }
            catch { }
        }

        /// <summary>Yazı kutusu üst kenarını (MaxY) referans yatayın gap kadar altına oturtur.</summary>
        private static void SnapTextBoxTopBelow(Transaction tr, ObjectId id, double yRef, double gapCm)
        {
            NudgeTextBoxToEdge(tr, id, double.NaN, yRef - gapCm, useMaxX: false, useMaxY: true);
        }

        /// <summary>Yazı kutusu alt kenarını (MinY) referans yatayın gap kadar üstüne oturtur.</summary>
        private static void SnapTextBoxBottomAbove(Transaction tr, ObjectId id, double yRef, double gapCm)
        {
            NudgeTextBoxToEdge(tr, id, double.NaN, yRef + gapCm, useMaxX: false, useMaxY: false);
        }

        /// <summary>Yazı kutusu sağ kenarını (MaxX) referans düşeyin gap kadar soluna oturtur.</summary>
        private static void SnapTextBoxRightLeftOf(Transaction tr, ObjectId id, double xRef, double gapCm)
        {
            NudgeTextBoxToEdge(tr, id, xRef - gapCm, double.NaN, useMaxX: true, useMaxY: false);
        }

        /// <summary>Yazı kutusu sol kenarını (MinX) referans düşeyin gap kadar sağına oturtur.</summary>
        private static void SnapTextBoxLeftRightOf(Transaction tr, ObjectId id, double xRef, double gapCm)
        {
            NudgeTextBoxToEdge(tr, id, xRef + gapCm, double.NaN, useMaxX: false, useMaxY: false);
        }

        /// <summary>
        /// Tek ForWrite: yazı kutusu kenarını hedefe oturtur. NaN eksen kaydırılmaz.
        /// </summary>
        private static void NudgeTextBoxToEdge(
            Transaction tr, ObjectId id, double xTarget, double yTarget, bool useMaxX, bool useMaxY)
        {
            if (tr == null || id.IsNull || id.IsErased) return;
            bool moveX = IsFiniteCoord(xTarget);
            bool moveY = IsFiniteCoord(yTarget);
            if (!moveX && !moveY) return;
            try
            {
                var ent = tr.GetObject(id, OpenMode.ForWrite, false) as Entity;
                if (ent == null) return;
                Extents3d ext;
                try { ext = ent.GeometricExtents; }
                catch { return; }
                if (!IsFinitePoint(ext.MinPoint) || !IsFinitePoint(ext.MaxPoint)) return;
                double dx = 0.0, dy = 0.0;
                if (moveX)
                {
                    double xNow = useMaxX ? ext.MaxPoint.X : ext.MinPoint.X;
                    dx = xTarget - xNow;
                }
                if (moveY)
                {
                    double yNow = useMaxY ? ext.MaxPoint.Y : ext.MinPoint.Y;
                    dy = yTarget - yNow;
                }
                if (Math.Abs(dx) < 0.01 && Math.Abs(dy) < 0.01) return;
                ent.TransformBy(Matrix3d.Displacement(new Vector3d(dx, dy, 0)));
            }
            catch { }
        }

        /// <summary>
        /// Çiroz açılımı: kesitin altında. Düz gövde üstte, kancalar aşağı (90° / 135°).
        /// Perde: başlık = etriye adedi; gövde = Hcr 10/m² + normal 4/m² (tüm kat yüksekliği).
        /// Kolon: 3. etriye varsa onun, yoksa 1. etriyenin altı. Perde: gövde yatayın altı.
        /// </summary>
        private void DrawKolonKesitCirozAcilim(
            Transaction tr, BlockTableRecord btr,
            Envelope e,
            List<(double stem, bool govde)> stems,
            int diaMm,
            int adet,
            bool isPerdeKesit,
            int floorIndex,
            int colNo,
            double storyZBot,
            double storyZTop,
            double originX,
            double cursorY,
            int nGovdeOverride = -1,
            double govdePerM2Override = double.NaN)
        {
            if (tr == null || btr == null || e == null || stems == null || stems.Count == 0)
                return;
            if (adet < 1) adet = 1;
            if (diaMm < 6) diaMm = 8;
            double hook135 = EtriyeAcilimKancaCm(diaMm);
            double hook90 = CirozAcilimHook90Cm(diaMm);
            double rad = KolonKesitCirozRadiusCm;
            const double txtH = 10.0;
            const double txtOff = 8.0;
            var db = btr.Database;
            double c45 = Math.Cos(Math.PI / 4.0);

            var groups = new List<(double stem, int nBaslik, int nGovdeSec)>();
            foreach (var item in stems)
            {
                double stem = Math.Round(item.stem);
                if (stem < 4.0) continue;
                int found = -1;
                for (int i = 0; i < groups.Count; i++)
                {
                    if (Math.Abs(groups[i].stem - stem) < 1.0) { found = i; break; }
                }
                if (found < 0)
                {
                    groups.Add((stem, item.govde ? 0 : 1, item.govde ? 1 : 0));
                }
                else
                {
                    var g0 = groups[found];
                    groups[found] = (g0.stem,
                        g0.nBaslik + (item.govde ? 0 : 1),
                        g0.nGovdeSec + (item.govde ? 1 : 0));
                }
            }
            if (groups.Count == 0) return;

            int nGovdeWall = 0;
            double govdePerM2 = PerdeGovdeCirozNormalPerM2;
            if (nGovdeOverride >= 0)
            {
                nGovdeWall = nGovdeOverride;
                if (!double.IsNaN(govdePerM2Override) && govdePerM2Override > 0.1)
                    govdePerM2 = govdePerM2Override;
            }
            else if (isPerdeKesit)
                nGovdeWall = CountPerdeGovdeCirozAdet(e, floorIndex, colNo, storyZBot, storyZTop, out govdePerM2);
            bool govdeAssigned = false;

            double x10 = originX;
            double yCursor = cursorY;
            for (int g = 0; g < groups.Count; g++)
            {
                double stem = groups[g].stem;
                int nSecB = groups[g].nBaslik;
                int nB = isPerdeKesit ? nSecB * adet : (nSecB + groups[g].nGovdeSec) * adet;
                int nG = 0;
                if (isPerdeKesit && groups[g].nGovdeSec > 0 && !govdeAssigned)
                {
                    nG = nGovdeWall;
                    govdeAssigned = true;
                }
                int nTag = nB + nG;
                if (!isPerdeKesit)
                    nTag = Math.Max(nSecB + groups[g].nGovdeSec, 1) * adet;
                if (nTag < 1) nTag = 1;
                double L = Math.Round(stem + hook90 + hook135);
                string tag = WithGrupKolonCarpani(nSecB + groups[g].nGovdeSec > 1 && !isPerdeKesit
                    ? string.Format(CultureInfo.InvariantCulture, "{0}x{1}\u00F8{2} L={3:0}", nSecB + groups[g].nGovdeSec, adet, diaMm, L)
                    : string.Format(CultureInfo.InvariantCulture, "{0}\u00F8{1} L={2:0}", nTag, diaMm, L));

                double yStem0 = yCursor - 12.0;
                double yStem = yStem0 + (g == 1 ? KolonKesitCirozAcilimIkinciYukariCm : 0.0);
                double by = yStem - rad;
                double by0 = yStem0 - rad;
                double xL = x10 + txtOff;
                double xR = xL + stem;
                DrawKolonKesitCirozCHorizontal(tr, btr, xL, xR, by, rad, hook90, hook135,
                    bottomLeg: false, hook135OnRight: false);
                var p45 = new Point2d(xL - rad * c45, by - rad * c45);
                var tip135 = new Point2d(p45.X + hook135 * c45, p45.Y - hook135 * c45);

                double dyTag = isPerdeKesit ? KolonDusey25DuzeltmeCm(13.0) : 0.0;
                double dYakin = isPerdeKesit ? KolonDusey25DuzeltmeCm(6.0) : 0.0;
                double dNote = isPerdeKesit ? KolonDusey25DuzeltmeCm(20.0) : 0.0;
                double araNote = isPerdeKesit && _kolonDuseyOlcek25
                    ? KolonDuseyOlcuCizimCm(15.0)
                    : (txtH + 4.0);
                double gapKolonYazi = KolonDuseyOlcuCizimCm(4.0);

                double yNoteBot = by0 - hook90;
                if (isPerdeKesit)
                {
                    DrawBeamLabel(tr, btr, db, new Point3d((xL + xR) * 0.5,
                        yCursor - dyTag + (g == 1 ? KolonKesitCirozAcilimIkinciYukariCm : 0.0), 0),
                        tag, txtH, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                    if (nB > 0 || nG > 0)
                    {
                        double xNote = x10 - 15.0 + dNote;
                        double yNote = by - hook90 - 8.0 - KolonKesitCirozAdetNotuAsagiCm + dNote;
                        if (nB > 0)
                        {
                            string noteB = string.Format(CultureInfo.InvariantCulture,
                                "(baslık {0} adet)", nB);
                            DrawBeamLabel(tr, btr, db, new Point3d(xNote, yNote, 0),
                                noteB, txtH, 0.0, LayerYazi, bottomLeftAligned: true);
                            yNote -= araNote;
                        }
                        if (nG > 0)
                        {
                            string noteG = string.Format(CultureInfo.InvariantCulture,
                                "(govde {0} adet - m\u00B2'de {1:0} adet)", nG, govdePerM2);
                            DrawBeamLabel(tr, btr, db, new Point3d(xNote, yNote, 0),
                                noteG, txtH, 0.0, LayerYazi, bottomLeftAligned: true);
                            yNote -= araNote;
                        }
                        yNoteBot = yNote;
                    }
                    DrawBeamLabel(tr, btr, db, new Point3d((xL + xR) * 0.5, yStem - 8.0 + dYakin, 0),
                        stem.ToString("0", CultureInfo.InvariantCulture),
                        txtH, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                    DrawBeamLabel(tr, btr, db, new Point3d(xR + rad + txtOff - dYakin, by - hook90 * 0.5, 0),
                        hook90.ToString("0", CultureInfo.InvariantCulture),
                        txtH, Math.PI / 2.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                    DrawBeamLabel(tr, btr, db, new Point3d(x10 - 2.0 + dYakin, 0.5 * (p45.Y + tip135.Y), 0),
                        hook135.ToString("0", CultureInfo.InvariantCulture),
                        txtH, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
                }
                else
                {
                    ObjectId idTag = DrawKesitAcilimDonatiYazi(tr, btr, db,
                        new Point3d((xL + xR) * 0.5,
                            yCursor + (g == 1 ? KolonKesitCirozAcilimIkinciYukariCm : 0.0), 0),
                        tag, txtH, 0.0);
                    SnapTextBoxBottomAbove(tr, idTag, yStem, gapKolonYazi);

                    ObjectId idStem = DrawKesitAcilimDonatiYazi(tr, btr, db,
                        new Point3d((xL + xR) * 0.5, yStem - 8.0, 0),
                        stem.ToString("0", CultureInfo.InvariantCulture), txtH, 0.0);
                    SnapTextBoxTopBelow(tr, idStem, yStem, gapKolonYazi);

                    ObjectId id90 = DrawKesitAcilimDonatiYazi(tr, btr, db,
                        new Point3d(xR + rad + txtOff, by - hook90 * 0.5, 0),
                        hook90.ToString("0", CultureInfo.InvariantCulture), txtH, Math.PI / 2.0);
                    SnapTextBoxLeftRightOf(tr, id90, xR + rad, gapKolonYazi);

                    ObjectId id135 = DrawKesitAcilimDonatiYazi(tr, btr, db,
                        new Point3d(x10 - 2.0, 0.5 * (p45.Y + tip135.Y), 0),
                        hook135.ToString("0", CultureInfo.InvariantCulture), txtH, 0.0);
                    double x135Line = 0.5 * (p45.X + tip135.X);
                    SnapTextBoxRightLeftOf(tr, id135, x135Line, gapKolonYazi);
                }

                yCursor = Math.Min(
                    by0 - hook90 - KolonKesitEtriyeAcilimAltGapCm - 12.0,
                    yNoteBot - KolonKesitEtriyeAcilimAltGapCm);
            }
        }

        /// <summary>
        /// Bu katın gövde çirozu: alan = (ℓw−2ℓu)×kat yüksekliği (m²).
        /// Hcr ise 10 adet/m², değilse 4 adet/m².
        /// </summary>
        private int CountPerdeGovdeCirozAdet(
            Envelope e, int thisFloor, int colNo, double thisZBot, double thisZTop,
            out double perM2)
        {
            perM2 = PerdeGovdeCirozNormalPerM2;
            if (e == null) return 1;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            double hCm = thisZTop > thisZBot + 1.0 ? thisZTop - thisZBot : 280.0;
            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, thisFloor, colNo);
            double govde = Math.Max(1.0, lw - 2.0 * lu);
            double aM2 = (govde / 100.0) * (hCm / 100.0);
            bool hcr = KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                _kolonDuseyGprHcr, _model?.Floors, thisFloor, colNo);
            perM2 = hcr ? PerdeGovdeCirozHcrPerM2 : PerdeGovdeCirozNormalPerM2;
            int n = (int)Math.Ceiling(perM2 * aM2 - 1e-9);
            return n < 1 ? 1 : n;
        }

        /// <summary>
        /// Poligon: her kolun çizilen başlıkları (ℓuLo/ℓuHi) çıkarılır; gövde alanları toplanır, bir kez tavan.
        /// Simetrik 2ℓu + kol başına tavan, birleşim başlığını gövdeye katıp 163 gibi fazla adet üretiyordu.
        /// </summary>
        private int CountPoligonGovdeCirozAdet(
            List<(Envelope env, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            int thisFloor, int colNo, double thisZBot, double thisZTop,
            out double perM2)
        {
            perM2 = PerdeGovdeCirozNormalPerM2;
            bool hcr = KolonDonatiTableDrawer.TryGetKolonBetonarmeHcr(
                _kolonDuseyGprHcr, _model?.Floors, thisFloor, colNo);
            perM2 = hcr ? PerdeGovdeCirozHcrPerM2 : PerdeGovdeCirozNormalPerM2;
            if (koller == null || koller.Count == 0) return 1;
            double hCm = thisZTop > thisZBot + 1.0 ? thisZTop - thisZBot : 280.0;
            double aM2 = 0.0;
            for (int i = 0; i < koller.Count; i++)
            {
                var k = koller[i];
                if (k.env == null) continue;
                double lw = Math.Max(k.env.Width, k.env.Height);
                double bw = Math.Min(k.env.Width, k.env.Height);
                double lu = ResolvePerdeUcBolgeLuCm(lw, bw, thisFloor, colNo);
                double gLo = k.luLo >= 8.0 ? k.luLo : lu;
                double gHi = k.luHi >= 8.0 ? k.luHi : lu;
                double govde = Math.Max(1.0, lw - gLo - gHi);
                aM2 += (govde / 100.0) * (hCm / 100.0);
            }
            int n = (int)Math.Ceiling(perM2 * aM2 - 1e-9);
            return n < 1 ? 1 : n;
        }

        /// <summary>
        /// Perde kesit altı gövde yatay açılımı: iki yüz (2x), kenardan 7 cm.
        /// L = çizilen gövde boyu; uç gömmesi &lt; ℓb ise + 2×12φ gönye.
        /// Dönen değer: açılımın alt Y’si (çizilmezse yAbove).
        /// </summary>
        private double DrawPerdeKesitGovdeYatayAcilim(
            Transaction tr, BlockTableRecord btr,
            Envelope e, int floorIndex, int colNo,
            double storyZBot, double storyZTop, double yAbove)
        {
            if (tr == null || btr == null || e == null) return yAbove;
            double lw = Math.Max(e.Width, e.Height);
            double bw = Math.Min(e.Width, e.Height);
            if (bw < 8.0 || lw < 6.0 * bw - 0.01) return yAbove;
            double kenar = PerdeKesitYatayKenarCm;
            double stem = lw - 2.0 * kenar;
            if (stem < 8.0) return yAbove;

            int diaMm = ResolveKolonDuseyEtriyeDiaMm(floorIndex, colNo);
            if (diaMm < 6) diaMm = 8;
            string etRaw = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out _, out etRaw);
            ParsePerdeEtriyeAralikCm(etRaw, out double sGovde, out _);
            int sGvCm = Math.Max(5, (int)Math.Round(sGovde));
            double hStory = storyZTop > storyZBot + 1.0 ? storyZTop - storyZBot : 280.0;
            if (!TryKolonEtriyeAdetAralik(hStory, sGvCm, out int adet, out _) || adet < 1)
                adet = 1;

            double lu = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
            double embedUc = lu - kenar;
            double fck = _rebarFckMPa > 16.0 ? _rebarFckMPa : 30.0;
            double fyk = _rebarFykMPa > 200.0 ? _rebarFykMPa : 420.0;
            double lb = Ts500KenetlenmeLbCm(diaMm, fck, fyk);
            bool gonye12 = embedUc + 0.01 < lb;
            double hk = 0.0;
            if (gonye12)
            {
                hk = CeilTo5Cm(12.0 * diaMm / 10.0);
                if (hk > bw * 0.45) hk = Math.Max(2.0, bw * 0.45);
            }
            double L = Math.Round(stem + 2.0 * hk);

            double cx = 0.5 * (e.MinX + e.MaxX);
            double x0 = cx - stem * 0.5;
            double x1 = cx + stem * 0.5;
            double yMid0 = yAbove - PerdeKesitGovdeYatayAcilimAraCm;
            double yMidDraw = yMid0 + KolonDusey25DuzeltmeCm(20.0);
            double yHi = yMidDraw + PerdeKesitGovdeYatayCiftAralikCm * 0.5
                - KolonDusey25DuzeltmeCm(20.0);
            double yLo = yMidDraw - PerdeKesitGovdeYatayCiftAralikCm * 0.5;
            if (gonye12 && hk >= 1.0)
            {
                double stg = PerdeKesitGovdeYataySasirtmaCm;
                AppendGonyeliDonatiBar(tr, btr, true, x0 - 0.5 * stg, x1 - 0.5 * stg, yHi, true, true, yLo - yHi, writeHookLabel: true);
                AppendGonyeliDonatiBar(tr, btr, true, x0 + 0.5 * stg, x1 + 0.5 * stg, yLo, true, true, yHi - yLo, writeHookLabel: false);
            }
            else
            {
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(x0, yHi),
                    new Point2d(x1, yHi)
                }, null, LayerDonatiGovde);
                AppendDonatiPline(tr, btr, new[]
                {
                    new Point2d(x0, yLo),
                    new Point2d(x1, yLo)
                }, null, LayerDonatiGovde);
            }

            string tag = WithGrupKolonCarpani(string.Format(CultureInfo.InvariantCulture,
                "2x{0}\u00F8{1} L={2:0}", adet, diaMm, L));
            DrawBeamLabel(tr, btr, btr.Database, new Point3d(cx, yMid0 + KolonDusey25DuzeltmeCm(10.0), 0),
                tag, 10.0, 0.0, LayerDonatiYazisiPerde, useMiddleCenter: true);
            return yLo;
        }

        private void SumKolonKesitEtriyeAdetAralik(
            List<(double zLo, double zHi, int sCm, int diaMm)> bolgeler,
            IEnumerable<double> etriyeZs,
            double zBot, double zTop,
            int floorIndex, int colNo, Envelope sectionE,
            out int adet, out int sCm, out int diaMm)
        {
            adet = 0;
            sCm = 10;
            diaMm = 8;
            if (etriyeZs != null && bolgeler != null && zTop > zBot + 1.0)
            {
                adet = SumEtriyeAdetFromGorunusEtiketleri(etriyeZs, bolgeler, zBot, zTop, out sCm, out diaMm);
                if (adet > 0) return;
            }
            int sMin = int.MaxValue;
            if (bolgeler != null && zTop > zBot + 1.0)
            {
                foreach (var b in bolgeler)
                {
                    double lo = Math.Max(zBot, b.zLo);
                    double hi = Math.Min(zTop, b.zHi);
                    if (hi - lo < 1.0) continue;
                    if (TryKolonEtriyeAdetAralik(hi - lo, b.sCm, out int n, out _))
                        adet += n;
                    if (b.sCm < sMin)
                    {
                        sMin = b.sCm;
                        sCm = b.sCm;
                    }
                    if (b.diaMm >= 6) diaMm = b.diaMm;
                }
            }
            if (adet > 0 && sMin < int.MaxValue)
            {
                if (IsEnUstKolonFinis(zTop, UniqueSortedEtriyeZs(etriyeZs), bolgeler))
                    adet++;
                return;
            }

            string etRaw = null;
            if (_kolonDuseyGpr != null && _model?.Floors != null)
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out _, out etRaw);
            ParseKolonEtriyeAralikCm(etRaw, out double sMid, out double sConf, out _);
            TryParseEtriyeDiaMm(etRaw, out diaMm);
            sCm = Math.Max(5, (int)Math.Round(Math.Min(sMid, sConf)));
            double hStory = zTop > zBot + 1.0 ? zTop - zBot
                : (sectionE != null ? Math.Max(sectionE.Width, sectionE.Height) : 280.0);
            if (!TryKolonEtriyeAdetAralik(hStory, sCm, out adet, out _) || adet < 1)
                adet = 1;
            if (IsEnUstKolonFinis(zTop, UniqueSortedEtriyeZs(etriyeZs), bolgeler))
                adet++;
        }

        private void AppendKolonKesitEtriyeKapali(
            Transaction tr, BlockTableRecord btr,
            double x0, double y0, double x1, double y1, double rad, string layer)
        {
            if (tr == null || btr == null) return;
            if (x1 - x0 < 2.0 * rad + 2.0 || y1 - y0 < 2.0 * rad + 2.0) return;
            double b90 = Math.Tan(Math.PI / 8.0);
            var pl = new Polyline();
            pl.SetDatabaseDefaults();
            pl.Layer = string.IsNullOrEmpty(layer) ? LayerKesitGorunus : layer;
            pl.LineWeight = LineWeight.LineWeight020;
            pl.Closed = true;
            pl.AddVertexAt(0, new Point2d(x0 + rad, y0), 0, 0, 0);
            pl.AddVertexAt(1, new Point2d(x1 - rad, y0), b90, 0, 0);
            pl.AddVertexAt(2, new Point2d(x1, y0 + rad), 0, 0, 0);
            pl.AddVertexAt(3, new Point2d(x1, y1 - rad), b90, 0, 0);
            pl.AddVertexAt(4, new Point2d(x1 - rad, y1), 0, 0, 0);
            pl.AddVertexAt(5, new Point2d(x0 + rad, y1), b90, 0, 0);
            pl.AddVertexAt(6, new Point2d(x0, y1 - rad), 0, 0, 0);
            pl.AddVertexAt(7, new Point2d(x0, y0 + rad), b90, 0, 0);
            AppendEntity(tr, btr, pl);
        }

        /// <summary>
        /// Aynı ebatlı üst üste kolonlarda alt kat düşey donatısı (adet / As)
        /// üst kattakinden az olamaz; GPR alt katı daha az yazsa bile arttırılır.
        /// </summary>
        private bool TryResolveKolonAltKatDuseyDonati(
            int floorIndex, int colNo,
            out int n, out int diaMm, out string gprOzet, out string drawOzet)
        {
            n = 0;
            diaMm = 14;
            gprOzet = null;
            drawOzet = null;
            if (_revizeDuseyAdet > 0)
            {
                n = _revizeDuseyAdet;
                diaMm = _revizeDuseyDiaMm >= 6 ? _revizeDuseyDiaMm : 14;
                gprOzet = drawOzet = n.ToString(CultureInfo.InvariantCulture) + "\u00F8"
                    + diaMm.ToString(CultureInfo.InvariantCulture);
                return true;
            }
            if (_kolonDuseyGpr == null || _model?.Floors == null) return false;
            if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                    _kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string donati, out _) ||
                string.IsNullOrWhiteSpace(donati))
                return false;
            if (!KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(donati, out var byDia) ||
                byDia == null || byDia.Count == 0)
                return false;

            gprOzet = KolonDonatiTableDrawer.FormatKolonKesitDuseyDonatiOzet(donati);
            n = SumDonatiAdet(byDia);
            diaMm = byDia.Keys.First();
            if (diaMm < 6) diaMm = 14;

            var col = _model.Columns?.FirstOrDefault(c => c.ColumnNo == colNo);
            for (int fiUp = floorIndex + 1; fiUp < _model.Floors.Count; fiUp++)
            {
                if (!IsKolonDuseyFloorAllowed(fiUp)) continue;
                if (col != null && !HasColumnOnFloor(_model.Floors[fiUp], col)) continue;
                if (!KolonKatEbatAyni(floorIndex, fiUp, colNo)) break;
                if (!KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                        _kolonDuseyGpr, _model.Floors, fiUp, colNo, out _, out string upDon, out _) ||
                    string.IsNullOrWhiteSpace(upDon) ||
                    !KolonDonatiTableDrawer.TryParseKolonKesitDuseyDonatiByDia(upDon, out var upByDia) ||
                    upByDia == null || upByDia.Count == 0)
                    continue;

                double asNeed = SumDonatiAsMm2(upByDia);
                double asThis = SumDonatiAsMm2(byDia);
                int nNeed = SumDonatiAdet(upByDia);
                int nThis = SumDonatiAdet(byDia);
                if (asNeed <= asThis + 0.5 && nNeed <= nThis) continue;

                int addDia = byDia.Keys.First();
                if (addDia < 6) addDia = diaMm;
                if (asNeed > asThis + 0.5)
                {
                    int add = (int)Math.Ceiling((asNeed - asThis) / (addDia * addDia) - 1e-9);
                    if (add < 1) add = 1;
                    byDia[addDia] = (byDia.ContainsKey(addDia) ? byDia[addDia] : 0) + add;
                }
                nThis = SumDonatiAdet(byDia);
                if (nNeed > nThis)
                    byDia[addDia] = (byDia.ContainsKey(addDia) ? byDia[addDia] : 0) + (nNeed - nThis);
            }

            n = SumDonatiAdet(byDia);
            if (byDia.Count > 0) diaMm = byDia.Keys.First();
            drawOzet = FormatKolonDuseyByDia(byDia);
            if (string.IsNullOrWhiteSpace(drawOzet)) drawOzet = gprOzet;
            return n > 0;
        }

        private bool KolonKatEbatAyni(int fiA, int fiB, int colNo)
        {
            return KolonKatEbatAyni(fiA, fiB, colNo, colNo);
        }

        /// <summary>Kat#kolon#ebat → üst kat kuralı uygulanmış perde katman girdisi (uç adet/çap, gövde adet/çap).</summary>
        private readonly Dictionary<string, (int uc, int ucD, int gv, int gvD)> _perdeKatGirdi =
            new Dictionary<string, (int uc, int ucD, int gv, int gvD)>(StringComparer.Ordinal);
        private readonly HashSet<string> _perdeKatGirdiHesapta = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Perde düşeyi aynı kesitli üst kattakinden az olamaz: çizimde (uç + gövde) toplam adet ve As
        /// üst katın çizilen toplamından az kalırsa bu katın girdisi birer birer arttırılır — önce uç
        /// (üst kattaki uç adedine kadar), sonra gövde. Çizilen toplam zaten yetiyorsa (ör. aralık
        /// kuralıyla artan gövde) hiçbir şey eklenmez.
        /// </summary>
        private void ApplyPerdeUstKatEnAz(double lw, double bw, int floorIndex, int colNo,
            ref int ucPerLayer, ref int ucDia, ref int govdePerLayer, ref int govdeDia)
        {
            if (_model?.Floors == null) return;
            var col = FindKolonByNo(colNo);
            if (col == null) return;
            for (int fiUp = floorIndex + 1; fiUp < _model.Floors.Count; fiUp++)
            {
                if (!HasColumnOnFloor(_model.Floors[fiUp], col)) break;
                if (!KolonKatEbatAyni(floorIndex, fiUp, colNo)) break;
                if (!TryPerdeKatGirdi(lw, bw, fiUp, colNo, out var up)) continue;
                double luUp = ResolvePerdeUcBolgeLuCm(lw, bw, fiUp, colNo);
                double luThis = ResolvePerdeUcBolgeLuCm(lw, bw, floorIndex, colNo);
                var env = new Envelope(0.0, lw, 0.0, bw);
                if (!PerdeCizilenAdet(env, luUp, up.uc, up.ucD, up.gv, out int uUc, out int uGv)) break;
                // «Alında tek» kuralı üst katın çizilen adedini bu kata bağlar; döngüye girmemek için
                // üst kat iki durumdan büyüğüyle alınır (alt kat ≥ üst kat emniyetli yönde).
                if (KolonDuseySettings.EtkinPerdeAlinDonati
                    && PerdeCizilenAdet(env, luUp, up.uc, up.ucD, up.gv, out int uUc2, out int uGv2, alinTek: true)
                    && uUc2 + uGv2 > uUc + uGv)
                {
                    uUc = uUc2;
                    uGv = uGv2;
                }
                int nUp = uUc + uGv;
                double asUp = (double)uUc * up.ucD * up.ucD + (double)uGv * up.gvD * up.gvD;
                if (ucPerLayer < 0) ucPerLayer = 0;
                if (govdePerLayer < 0) govdePerLayer = 0;
                for (int guard = 0; guard < 120; guard++)
                {
                    if (!PerdeCizilenAdet(env, luThis, ucPerLayer, ucDia, govdePerLayer, out int tUc, out int tGv)) break;
                    // Bu katın «alında tek» durumu alt kata bağlı: iki durumdan küçüğü (emniyetli yönde).
                    if (KolonDuseySettings.EtkinPerdeAlinDonati
                        && PerdeCizilenAdet(env, luThis, ucPerLayer, ucDia, govdePerLayer, out int tUc2, out int tGv2, alinTek: true)
                        && tUc2 + tGv2 < tUc + tGv)
                    {
                        tUc = tUc2;
                        tGv = tGv2;
                    }
                    double asThis = (double)tUc * ucDia * ucDia + (double)tGv * govdeDia * govdeDia;
                    if (tUc + tGv >= nUp && asThis + 0.5 >= asUp) break;
                    if (ucPerLayer < up.uc) ucPerLayer++;
                    else govdePerLayer++;
                }
                break; // hemen üstteki kat kendi üstünü zaten kapsıyor
            }
        }

        private readonly Dictionary<string, bool> _perdeAltKatAlinTek = new Dictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>
        /// Form «Perde alnına donatı ekle» açıkken: aynı kesitli alt katta perde başlığı alnında tek ara
        /// düşey donatı (3 kenar dağılımında nEnd = 3) varsa true; üst kat da alında tek çubukla devam eder.
        /// Alt katta çift varsa üst kat teke dönebilir (kural yok).
        /// </summary>
        private bool PerdeAltKatAlinTek(double lw, double bw, int floorIndex, int colNo)
        {
            if (!KolonDuseySettings.EtkinPerdeAlinDonati || _model?.Floors == null) return false;
            var col = FindKolonByNo(colNo);
            if (col == null || floorIndex <= 0) return false;
            string key = floorIndex.ToString(CultureInfo.InvariantCulture) + "#" + colNo.ToString(CultureInfo.InvariantCulture)
                + "#" + Math.Round(lw).ToString(CultureInfo.InvariantCulture) + "x" + Math.Round(bw).ToString(CultureInfo.InvariantCulture);
            if (_perdeAltKatAlinTek.TryGetValue(key, out bool tek)) return tek;
            tek = false;
            int fiDn = floorIndex - 1;
            if (HasColumnOnFloor(_model.Floors[fiDn], col) && KolonKatEbatAyni(floorIndex, fiDn, colNo)
                && TryPerdeKatGirdi(lw, bw, fiDn, colNo, out var dn))
            {
                double luDn = ResolvePerdeUcBolgeLuCm(lw, bw, fiDn, colNo);
                double pas = KolonKesitPaspayiCm;
                double rad = KolonKesitEtriyeRadiusCm;
                double minInner = 2.0 * rad + 2.0;
                double innerPas = pas;
                if (luDn - 2.0 * pas < minInner)
                    innerPas = Math.Max(0.0, (luDn - minInner) * 0.5);
                double barLo = pas + rad;
                double sKenar = Math.Max(1.0, bw - 2.0 * barLo);
                double longSpan = Math.Max(1.0, luDn - innerPas - pas - 2.0 * rad);
                int nUcEnd = Math.Max(4, dn.uc);
                ResolvePerdeUcBarDagilim(nUcEnd, longSpan, sKenar, dn.ucD / 10.0,
                    PerdeAltKatAlinTek(lw, bw, fiDn, colNo), out _, out int nEndDn, out _);
                tek = nEndDn == 3;
            }
            _perdeAltKatAlinTek[key] = tek;
            return tek;
        }

        /// <summary>Perde katman girdisi: GPR + kademeli geçiş + üst kat kuralı (önbellekli).</summary>
        private bool TryPerdeKatGirdi(double lw, double bw, int floorIndex, int colNo,
            out (int uc, int ucD, int gv, int gvD) girdi)
        {
            girdi = (8, 14, 0, 12);
            string key = floorIndex.ToString(CultureInfo.InvariantCulture) + "#" + colNo.ToString(CultureInfo.InvariantCulture)
                + "#" + Math.Round(lw).ToString(CultureInfo.InvariantCulture) + "x" + Math.Round(bw).ToString(CultureInfo.InvariantCulture);
            if (_perdeKatGirdi.TryGetValue(key, out girdi)) return true;
            girdi = (8, 14, 0, 12);
            if (!_perdeKatGirdiHesapta.Add(key)) return false;
            try
            {
                int uc = 8, ucD = 14, gv = 0, gvD = 12;
                if (_kolonDuseyGpr != null && _model?.Floors != null &&
                    KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out string raw, out _) &&
                    KolonDonatiTableDrawer.TryParsePerdeUcGovdeDonati(raw, out int pUc, out int dUc, out int pGv, out int dGv))
                {
                    uc = pUc; ucD = dUc; gv = pGv; gvD = dGv;
                }
                TryInterpolatePerdeBaslikGecisUcDonati(lw, bw, floorIndex, colNo, ref uc, ref ucD);
                if (ucD < 6) ucD = 14;
                if (gvD < 6) gvD = 12;
                ApplyPerdeUstKatEnAz(lw, bw, floorIndex, colNo, ref uc, ref ucD, ref gv, ref gvD);
                girdi = (uc, ucD, gv, gvD);
                _perdeKatGirdi[key] = girdi;
                return true;
            }
            finally { _perdeKatGirdiHesapta.Remove(key); }
        }

        private bool KolonKatEbatAyni(int fiA, int fiB, int colNoA, int colNoB)
        {
            if (_model?.Floors == null || _model.Columns == null) return false;
            if (fiA < 0 || fiB < 0 || fiA >= _model.Floors.Count || fiB >= _model.Floors.Count) return false;
            var colA = FindKolonByNo(colNoA);
            var colB = FindKolonByNo(colNoB);
            if (colA == null || colB == null) return false;
            var fa = _model.Floors[fiA];
            var fb = _model.Floors[fiB];
            if (!HasColumnOnFloor(fa, colA) || !HasColumnOnFloor(fb, colB)) return false;

            var da = GetColumnDimensionsForFloor(fa);
            var db = GetColumnDimensionsForFloor(fb);
            if (da != null && db != null &&
                da.TryGetValue(colNoA, out var a) && db.TryGetValue(colNoB, out var b))
            {
                if (a.columnType == 2 && b.columnType == 2 && a.W > 0.5 && b.W > 0.5)
                    return Math.Abs(a.W - b.W) < 1.0;
                if (a.columnType != 3 && b.columnType != 3 && a.columnType != 2 && b.columnType != 2 &&
                    a.W > 0.5 && a.H > 0.5 && b.W > 0.5 && b.H > 0.5)
                {
                    double aMin = Math.Min(a.W, a.H), aMax = Math.Max(a.W, a.H);
                    double bMin = Math.Min(b.W, b.H), bMax = Math.Max(b.W, b.H);
                    return Math.Abs(aMin - bMin) < 1.0 && Math.Abs(aMax - bMax) < 1.0;
                }
                if (_ntsDrawFactory != null)
                {
                    var pa = GetColumnPolygonForTable(fa, colA, 0, 0, _ntsDrawFactory);
                    var pb = GetColumnPolygonForTable(fb, colB, 0, 0, _ntsDrawFactory);
                    if (pa != null && pb != null && !pa.IsEmpty && !pb.IsEmpty)
                        return !KolonKesitPlanFarkli(pa, pb, 0);
                }
            }

            string ea = null, eb = null;
            KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                _kolonDuseyGpr, _model.Floors, fiA, colNoA, out ea, out _, out _);
            KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(
                _kolonDuseyGpr, _model.Floors, fiB, colNoB, out eb, out _, out _);
            return SameKolonGprEbat(ea, eb);
        }

        private static bool SameKolonGprEbat(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return false;
            if (TryParseKolonGprEbatCm(a, out double wa, out double ha) &&
                TryParseKolonGprEbatCm(b, out double wb, out double hb))
            {
                return (Math.Abs(wa - wb) < 1.0 && Math.Abs(ha - hb) < 1.0) ||
                       (Math.Abs(wa - hb) < 1.0 && Math.Abs(ha - wb) < 1.0);
            }
            return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryParseKolonGprEbatCm(string raw, out double w, out double h)
        {
            w = h = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            var m = Regex.Match(raw.Trim(), @"(\d+(?:[.,]\d+)?)\s*[x×X/]\s*(\d+(?:[.,]\d+)?)");
            if (!m.Success) return false;
            if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out w))
                return false;
            return double.TryParse(m.Groups[2].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out h);
        }

        private static int SumDonatiAdet(SortedDictionary<int, int> byDia)
        {
            if (byDia == null) return 0;
            int n = 0;
            foreach (var kv in byDia) n += kv.Value;
            return n;
        }

        private static double SumDonatiAsMm2(SortedDictionary<int, int> byDia)
        {
            if (byDia == null) return 0;
            double a = 0;
            foreach (var kv in byDia) a += kv.Value * (double)kv.Key * kv.Key;
            return a;
        }

        private static string FormatKolonDuseyByDia(SortedDictionary<int, int> byDia)
        {
            if (byDia == null || byDia.Count == 0) return null;
            var sb = new StringBuilder();
            foreach (var kv in byDia)
            {
                if (kv.Value <= 0) continue;
                if (sb.Length > 0) sb.Append('+');
                sb.Append(kv.Value.ToString(CultureInfo.InvariantCulture));
                sb.Append('\u00F8');
                sb.Append(kv.Key.ToString(CultureInfo.InvariantCulture));
            }
            return sb.Length == 0 ? null : sb.ToString();
        }

        private void ResolveKolonKesitBarCounts(
            double x0, double y0, double x1, double y1, double rad,
            int floorIndex, int colNo,
            out Point2d cTl, out Point2d cTr, out Point2d cBr, out Point2d cBl,
            out int top, out int bot, out int left, out int right)
        {
            cTl = new Point2d(x0 + rad, y1 - rad);
            cTr = new Point2d(x1 - rad, y1 - rad);
            cBr = new Point2d(x1 - rad, y0 + rad);
            cBl = new Point2d(x0 + rad, y0 + rad);
            top = bot = left = right = 0;
            int n = 4;
            int diaMm = 14;
            if (TryResolveKolonAltKatDuseyDonati(floorIndex, colNo, out int resolvedN, out int resolvedDia, out _, out _))
            {
                if (resolvedN > 0) n = resolvedN;
                if (resolvedDia >= 6) diaMm = resolvedDia;
            }
            _kolonKesitSonDuseyDiaMm = diaMm;
            AllocateKolonKesitFaces(n, diaMm, Math.Abs(cTr.X - cTl.X), Math.Abs(cTl.Y - cBl.Y),
                out top, out bot, out left, out right);
        }

        /// <summary>Köşe merkezleri arası Lx/Ly (cm) için 4 köşe dışındaki çubukların yüzlere dağılımı.</summary>
        private static void AllocateKolonKesitFaces(int n, int diaMm, double Lx, double Ly,
            out int top, out int bot, out int left, out int right)
        {
            top = bot = left = right = 0;
            if (n < 4) n = 4;
            int rest = n - 4;
            if (rest <= 0) return;

            double phiCm = diaMm / 10.0;
            double netMin = KolonDuseyMinNetAralikCm;
            double minCcLong = Math.Max(1.5 * phiCm, netMin) + phiCm;
            double minCcShort = Math.Max(1.5 * phiCm, netMin) + phiCm;
            const double maxCc = 20.0;
            if (KolonDuseySettings.EtkinAralikDengele)
                AllocateDengeliFaceExtras(rest, Lx, Ly, minCcLong, out top, out bot, out left, out right);
            else if (Math.Abs(Lx - Ly) < 3.0)
                AllocateSquareFaceExtras(rest, Lx, minCcLong, maxCc, out top, out bot, out left, out right);
            else
                AllocateRectFaceExtras(rest, Lx, Ly, minCcLong, minCcShort, maxCc, out top, out bot, out left, out right);
        }

        /// <summary>
        /// Form «Donatı aralıklarını dengele»: köşe dışı çubuklar karşılıklı yüz çiftleri hâlinde, her adımda
        /// merkez aralığı en büyük olan yüz çiftine eklenir; uzun ve kısa yüz aralıkları birbirine yaklaşır.
        /// Yüz, en küçük merkez aralığına (minCc) göre dolduysa öbür çifte geçilir.
        /// </summary>
        private static void AllocateDengeliFaceExtras(int rest, double Lx, double Ly, double minCc,
            out int top, out int bot, out int left, out int right)
        {
            top = bot = left = right = 0;
            if (rest <= 0) return;
            int capX = Lx < minCc * 1.01 ? 0 : Math.Max(0, (int)Math.Floor(Lx / minCc) - 1);
            int capY = Ly < minCc * 1.01 ? 0 : Math.Max(0, (int)Math.Floor(Ly / minCc) - 1);
            int ex = 0, ey = 0;
            double Sx(int e) => Lx / (e + 1);
            double Sy(int e) => Ly / (e + 1);
            int pairs = rest / 2;
            for (int i = 0; i < pairs; i++)
            {
                bool xDolu = ex >= capX, yDolu = ey >= capY;
                bool xe;
                if (xDolu != yDolu) xe = yDolu;
                else xe = Sx(ex) >= Sy(ey) - 1e-9;
                if (xe) ex++; else ey++;
            }
            top = bot = ex;
            left = right = ey;
            if (rest % 2 != 0)
            {
                if (Sx(ex) >= Sy(ey) - 1e-9) top++;
                else left++;
            }
        }

        private void DrawKolonKesitDuseyDonatiCemberleri(
            Transaction tr, BlockTableRecord btr,
            Point2d cTl, Point2d cTr, Point2d cBr, Point2d cBl,
            int top, int bot, int left, int right)
        {
            double net = KolonKesitMinNetAralikCm(Math.Abs(cTr.X - cTl.X), Math.Abs(cTl.Y - cBl.Y),
                _kolonKesitSonDuseyDiaMm, top, bot, left, right);
            _kolonKesitDonatiKirmizi = string.IsNullOrEmpty(_kolonKesitLayerOverride)
                && net < KolonDuseyMinNetAralikCm - 1e-6;
            try
            {
                DrawKolonKesitDuseyDonatiCemberleriCore(tr, btr, cTl, cTr, cBr, cBl, top, bot, left, right);
            }
            finally
            {
                _kolonKesitDonatiKirmizi = false;
            }
        }

        private void DrawKolonKesitDuseyDonatiCemberleriCore(
            Transaction tr, BlockTableRecord btr,
            Point2d cTl, Point2d cTr, Point2d cBr, Point2d cBl,
            int top, int bot, int left, int right)
        {
            DrawTwoArcCirclePline(tr, btr, cTl.X, cTl.Y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            DrawTwoArcCirclePline(tr, btr, cTr.X, cTr.Y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            DrawTwoArcCirclePline(tr, btr, cBr.X, cBr.Y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            DrawTwoArcCirclePline(tr, btr, cBl.X, cBl.Y, KolonKesitDuseyDonatiRadiusCm, LayerDonatiGovde);
            PlaceBarsOnEdge(tr, btr, cTl, cTr, top);
            PlaceBarsOnEdge(tr, btr, cBl, cBr, bot);
            PlaceBarsOnEdge(tr, btr, cBl, cTl, left);
            PlaceBarsOnEdge(tr, btr, cBr, cTr, right);
        }

        private static void AllocateSquareFaceExtras(
            int rest, double L, double minCc, double maxCc,
            out int top, out int bot, out int left, out int right)
        {
            FaceExtrasRange(L, minCc, maxCc, out int minE, out int maxE);
            int e = rest / 4;
            int rem = rest - 4 * e;
            if (e < minE)
            {
                int need = minE * 4;
                if (need <= rest)
                {
                    e = minE;
                    rem = rest - need;
                }
            }
            if (maxE > 0 && e > maxE)
            {
                e = maxE;
                rem = rest - 4 * e;
            }
            top = bot = left = right = e;
            AddFacePair(ref top, ref bot, int.MaxValue, int.MaxValue, ref rem);
            AddFacePair(ref left, ref right, int.MaxValue, int.MaxValue, ref rem);
            AddFacePair(ref top, ref left, int.MaxValue, int.MaxValue, ref rem);
        }

        private static void AllocateRectFaceExtras(
            int rest, double Lx, double Ly, double minCcLong, double minCcShort, double maxCc,
            out int top, out int bot, out int left, out int right)
        {
            bool longIsX = Lx >= Ly;
            double Llong = longIsX ? Lx : Ly;
            double Lshort = longIsX ? Ly : Lx;
            FaceExtrasRange(Llong, minCcLong, maxCc, out int minLong, out int maxLong);
            FaceExtrasRange(Lshort, minCcShort, maxCc, out int minShort, out int maxShort);

            int longA = minLong, longB = minLong, shortA = minShort, shortB = minShort;
            int leftover = rest - (longA + longB + shortA + shortB);
            if (leftover < 0)
            {
                ShrinkFaceExtras(ref longA, ref longB, ref shortA, ref shortB, longIsX: true, remove: -leftover);
                leftover = 0;
            }
            if (leftover > 0)
            {
                AddFacePair(ref shortA, ref shortB, maxShort, maxShort, ref leftover);
                AddFacePair(ref longA, ref longB, maxLong, maxLong, ref leftover);
                AddFacePair(ref shortA, ref shortB, int.MaxValue, int.MaxValue, ref leftover);
                AddFacePair(ref longA, ref longB, int.MaxValue, int.MaxValue, ref leftover);
            }
            if (longIsX)
            {
                top = longA;
                bot = longB;
                left = shortA;
                right = shortB;
            }
            else
            {
                left = longA;
                right = longB;
                top = shortA;
                bot = shortB;
            }
        }

        private static void FaceExtrasRange(double L, double minCc, double maxCc, out int mn, out int mx)
        {
            if (L < minCc * 1.01)
            {
                mn = 0;
                mx = 0;
                return;
            }
            mn = Math.Max(0, (int)Math.Ceiling(L / maxCc) - 1);
            mx = Math.Max(0, (int)Math.Floor(L / minCc) - 1);
            if (mn > mx) mn = mx;
        }

        private static void AddFacePair(ref int a, ref int b, int capA, int capB, ref int leftover)
        {
            while (leftover > 0 && (a < capA || b < capB))
            {
                if (a <= b && a < capA) { a++; leftover--; }
                else if (b < capB) { b++; leftover--; }
                else if (a < capA) { a++; leftover--; }
                else break;
            }
        }

        private static void ShrinkFaceExtras(ref int top, ref int bot, ref int left, ref int right, bool longIsX, int remove)
        {
            while (remove > 0)
            {
                if (longIsX)
                {
                    if (left + right > 0)
                    {
                        if (left >= right && left > 0) left--;
                        else if (right > 0) right--;
                        else if (left > 0) left--;
                        else break;
                    }
                    else if (top + bot > 0)
                    {
                        if (top >= bot && top > 0) top--;
                        else if (bot > 0) bot--;
                        else if (top > 0) top--;
                        else break;
                    }
                    else break;
                }
                else
                {
                    if (top + bot > 0)
                    {
                        if (top >= bot && top > 0) top--;
                        else if (bot > 0) bot--;
                        else if (top > 0) top--;
                        else break;
                    }
                    else if (left + right > 0)
                    {
                        if (left >= right && left > 0) left--;
                        else if (right > 0) right--;
                        else if (left > 0) left--;
                        else break;
                    }
                    else break;
                }
                remove--;
            }
        }

        private void PlaceBarsOnEdge(Transaction tr, BlockTableRecord btr, Point2d a, Point2d b, int extras)
        {
            if (extras <= 0) return;
            double r = KolonKesitDuseyDonatiRadiusCm;
            for (int i = 1; i <= extras; i++)
            {
                double t = i / (double)(extras + 1);
                DrawTwoArcCirclePline(tr, btr, a.X + t * (b.X - a.X), a.Y + t * (b.Y - a.Y), r, LayerDonatiGovde);
            }
        }

        /// <summary>CIRCLE entity değil: kapalı polyline, 2 vertex, her segment 180° yay (bulge=1).</summary>
        private void DrawTwoArcCirclePline(Transaction tr, BlockTableRecord btr, double cx, double cy, double r, string layer)
        {
            if (tr == null || btr == null || r < 0.05) return;
            if (!IsFiniteCoord(cx) || !IsFiniteCoord(cy) || !IsFiniteCoord(r)) return;
            var pl = new Polyline();
            pl.SetDatabaseDefaults();
            pl.Layer = !string.IsNullOrEmpty(_kolonKesitLayerOverride)
                ? _kolonKesitLayerOverride
                : (string.IsNullOrEmpty(layer) ? LayerDonatiGovde : layer);
            pl.Closed = true;
            double w = KolonKesitDuseyDonatiCemberWidthCm;
            pl.AddVertexAt(0, new Point2d(cx - r, cy), 1.0, w, w);
            pl.AddVertexAt(1, new Point2d(cx + r, cy), 1.0, w, w);
            pl.ConstantWidth = w;
            if (_kolonKesitDonatiKirmizi) pl.ColorIndex = 1;
            AppendEntity(tr, btr, pl);
        }

        /// <summary>Kesit üstü: SB-08 (80/35). Kolon = KOLON ISMI, perde/başlık = PERDE ISMI.</summary>
        private void DrawKolonKesitKatBoyutEtiket(
            Transaction tr, BlockTableRecord btr, Envelope e, int floorIndex, int colNo, bool isPerde,
            double extraClearCm = 0.0)
        {
            if (tr == null || btr == null || e == null) return;
            string text = KolonDonatiTableDrawer.FormatKolonPerdeKesitEtiket(
                _model?.Floors, floorIndex, colNo, e.Width, e.Height);
            if (string.IsNullOrWhiteSpace(text)) return;
            // KOLONDUSEY2 iç antet tablosu: EBAT hücresi kesit yazısıyla aynı değer.
            if (_kolonDuseyTakimCapture != null && _kolonDuseyKesitEbat == null)
                _kolonDuseyKesitEbat = Math.Round(Math.Abs(e.Width)).ToString(CultureInfo.InvariantCulture) + "/"
                    + Math.Round(Math.Abs(e.Height)).ToString(CultureInfo.InvariantCulture);
            const double h = 12.0;
            double clear = isPerde
                ? 10.0 + PerdeKesitDuseyEtiketYukariCm + 8.0 + 8.0
                : 3.0 + 10.0 + 8.0;
            clear += extraClearCm;
            double x = 0.5 * (e.MinX + e.MaxX);
            double y = e.MaxY + clear + h * 0.5;
            string layer = isPerde ? LayerPerdeYazisi : LayerKolonIsmi;
            DrawBeamLabel(tr, btr, btr.Database, new Point3d(x, y, 0),
                text, h, 0.0, layer, useMiddleCenter: true);
        }

        private void DrawKolonKesitDuseyDonatiYazisi(
            Transaction tr,
            BlockTableRecord btr,
            Envelope e,
            int floorIndex,
            int colNo,
            bool isPerdeBasligi = false,
            bool isPerdeKesit = false,
            bool gprKaydet = false)
        {
            if (tr == null || btr == null || e == null || _model?.Floors == null) return;
            if (isPerdeKesit) return;
            string donati = null;
            bool hasCell = _kolonDuseyGpr != null &&
                KolonDonatiTableDrawer.TryGetKolonBetonarmeCell(_kolonDuseyGpr, _model.Floors, floorIndex, colNo, out _, out donati, out _);
            if (!hasCell) return;
            const double h = 10.0;
            double y = e.MaxY + 3.0;
            string donText = null;
            if (TryResolveKolonAltKatDuseyDonati(floorIndex, colNo, out _, out _, out _, out string drawOzet) &&
                !string.IsNullOrWhiteSpace(drawOzet))
                donText = drawOzet;
            else
                donText = KolonDonatiTableDrawer.FormatKolonKesitDuseyDonatiOzet(donati);
            if (!string.IsNullOrWhiteSpace(donText))
            {
                DrawBeamLabel(tr, btr, btr.Database, new Point3d(e.MinX, y, 0),
                    donText, h, 0.0, LayerDonatiYazisiPerde, bottomLeftAligned: true);
                if (gprKaydet)
                    KolonDuseyGprCizilenKaydet(floorIndex, colNo, donText);
            }
        }

        /// <summary>Poligon kesit: isim, toplam demirin hemen üstünde; ikisi takımın 20 cm üstünde.</summary>
        private void DrawPoligonKolonKesitIsimVeDonati(
            Transaction tr, BlockTableRecord btr, Envelope e,
            int floorIndex, int colNo,
            int nUc, int nGovde, int ucDia, int gvDia,
            double takimMaxY)
        {
            if (tr == null || btr == null || e == null) return;
            if (ucDia < 6) ucDia = 14;
            if (gvDia < 6) gvDia = 12;
            var sb = new StringBuilder();
            if (nUc > 0)
            {
                sb.Append(nUc.ToString(CultureInfo.InvariantCulture));
                sb.Append('\u00F8');
                sb.Append(ucDia.ToString(CultureInfo.InvariantCulture));
            }
            if (nGovde > 0)
            {
                if (sb.Length > 0) sb.Append('+');
                sb.Append(nGovde.ToString(CultureInfo.InvariantCulture));
                sb.Append('\u00F8');
                sb.Append(gvDia.ToString(CultureInfo.InvariantCulture));
            }
            string donText = sb.Length > 0
                ? KolonDonatiTableDrawer.NormalizeDiameterSymbol(sb.ToString())
                : null;
            int etiketNo = colNo;
            if (_kolonDuseyGrupColNos != null && _kolonDuseyGrupColNos.Length > 0)
            {
                etiketNo = _kolonDuseyGrupColNos[0];
                for (int i = 1; i < _kolonDuseyGrupColNos.Length; i++)
                {
                    if (_kolonDuseyGrupColNos[i] < etiketNo)
                        etiketNo = _kolonDuseyGrupColNos[i];
                }
            }
            string nameText = KolonDonatiTableDrawer.FormatPoligonKolonKesitEtiket(
                _model?.Floors, floorIndex, new[] { etiketNo });
            const double hDon = 10.0;
            const double hName = 12.0;
            const double ara = 2.0;
            double x = e.MinX;
            double yDon = takimMaxY + PoligonKesitTakimUstEtiketBoslukCm;
            if (!string.IsNullOrWhiteSpace(donText))
            {
                DrawBeamLabel(tr, btr, btr.Database, new Point3d(x, yDon, 0),
                    donText, hDon, 0.0, LayerDonatiYazisiPerde, bottomLeftAligned: true);
                KolonDuseyGprCizilenKaydet(floorIndex, colNo, donText);
            }
            if (string.IsNullOrWhiteSpace(nameText)) return;
            double yName = yDon + (!string.IsNullOrWhiteSpace(donText) ? hDon + ara : 0.0) + 5.0;
            DrawBeamLabel(tr, btr, btr.Database, new Point3d(x, yName, 0),
                nameText, hName, 0.0, LayerKolonIsmi, bottomLeftAligned: true);
        }

        /// <summary>
        /// Poligon kolon: dışarı 40 cm detay + 60 cm toplam (ara 20 cm). İçeride 15 cm etriye stili
        /// (poligon çizgisi + kesit görünüş).
        /// </summary>
        private void DrawPoligonKolonKesitOlculeri(
            Transaction tr, BlockTableRecord btr, Envelope overall, Geometry g,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x0, double y0, double x1, double y1)> rects = null)
        {
            if (tr == null || btr == null) return;
            ObjectId dimPlan = GetOrCreatePlanOlcuDimStyle(tr, btr.Database, 10.0, 1.0, PlanOlcuDonatiDimStyleName);
            ObjectId dimEt = GetOrCreateEtriyeOlcuDimStyle(tr, btr.Database, 10.0);
            double offDetay = PoligonKolonDisOlcuDetayCm;
            double offToplam = offDetay + KolonDuseyOlcuCizimCm(20.0);
            double offIc = PoligonKolonIcEtriyeOlcuCm;
            var poly = TryKolonKesitAsPolygon(g);
            if (poly == null || poly.IsEmpty || poly.ExteriorRing == null)
                return;
            var gf = poly.Factory ?? _ntsDrawFactory;
            double cx = overall != null ? 0.5 * (overall.MinX + overall.MaxX) : poly.Centroid.X;
            double cy = overall != null ? 0.5 * (overall.MinY + overall.MaxY) : poly.Centroid.Y;

            void Dim(ObjectId style, Point3d a, Point3d b, Point3d linePt, double fxlen)
            {
                var dim = new AlignedDimension(a, b, linePt, "", style)
                {
                    Layer = LayerOlcu,
                    LineWeight = LineWeight.LineWeight020
                };
                try { dim.DimfxlenOn = true; } catch { }
                try { dim.Dimfxlen = fxlen; } catch { }
                try { dim.Dimrnd = 0.1; } catch { }
                try { dim.Dimdec = 1; } catch { }
                try { dim.Dimtdec = 1; } catch { }
                try { dim.Dimzin = 8; } catch { }
                AppendEntity(tr, btr, dim);
            }

            bool Near(double a, double b) => Math.Abs(a - b) < 1.0;
            void AddSt(List<double> st, double v)
            {
                if (st == null) return;
                for (int i = 0; i < st.Count; i++)
                {
                    if (Math.Abs(st[i] - v) < 1.0) return;
                }
                st.Add(v);
            }

            var chains = new List<(bool horiz, double face, double sign, bool silhoutte, List<double> st)>();
            int FindChain(bool horiz, double face, double sign, bool sil)
            {
                for (int i = 0; i < chains.Count; i++)
                {
                    if (chains[i].horiz == horiz && chains[i].silhoutte == sil &&
                        Math.Abs(chains[i].sign - sign) < 0.5 && Near(chains[i].face, face))
                        return i;
                }
                return -1;
            }
            void AddEdge(bool horiz, double face, double a, double b, double sign, bool sil)
            {
                if (b < a) { double t = a; a = b; b = t; }
                if (b - a < 2.0) return;
                int ix = FindChain(horiz, face, sign, sil);
                if (ix < 0)
                {
                    var st = new List<double>();
                    AddSt(st, a);
                    AddSt(st, b);
                    chains.Add((horiz, face, sign, sil, st));
                }
                else
                {
                    AddSt(chains[ix].st, a);
                    AddSt(chains[ix].st, b);
                }
            }

            var ring = poly.ExteriorRing.Coordinates;
            if (ring == null || ring.Length < 4) return;
            for (int i = 0; i < ring.Length - 1; i++)
            {
                if (ring[i] == null || ring[i + 1] == null) continue;
                double x0 = ring[i].X, y0 = ring[i].Y, x1 = ring[i + 1].X, y1 = ring[i + 1].Y;
                double dx = x1 - x0, dy = y1 - y0;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 2.0) continue;
                bool horiz = Math.Abs(dy) <= 1.0 && Math.Abs(dx) >= 2.0;
                bool vert = Math.Abs(dx) <= 1.0 && Math.Abs(dy) >= 2.0;
                if (!horiz && !vert) continue;
                double mx = 0.5 * (x0 + x1), my = 0.5 * (y0 + y1);
                double inx = -dy / len, iny = dx / len;
                bool leftInside = false;
                if (gf != null)
                {
                    try
                    {
                        leftInside = poly.Covers(gf.CreatePoint(new Coordinate(mx + inx * 0.8, my + iny * 0.8)));
                    }
                    catch { leftInside = false; }
                }
                double extX = leftInside ? -inx : inx;
                double extY = leftInside ? -iny : iny;
                double silDot = extX * (mx - cx) + extY * (my - cy);
                bool sil = silDot >= 0.0;
                if (horiz)
                {
                    double sign = extY >= 0 ? 1.0 : -1.0;
                    AddEdge(true, 0.5 * (y0 + y1), x0, x1, sign, sil);
                }
                else
                {
                    double sign = extX >= 0 ? 1.0 : -1.0;
                    AddEdge(false, 0.5 * (x0 + x1), y0, y1, sign, sil);
                }
            }

            for (int i = 0; i < ring.Length; i++)
            {
                if (ring[i] == null) continue;
                double vx = ring[i].X, vy = ring[i].Y;
                for (int c = 0; c < chains.Count; c++)
                {
                    var ch = chains[c];
                    if (ch.horiz)
                    {
                        if (Near(vy, ch.face)) AddSt(ch.st, vx);
                    }
                    else if (Near(vx, ch.face))
                        AddSt(ch.st, vy);
                }
            }

            if (koller != null)
            {
                for (int i = 0; i < koller.Count; i++)
                {
                    var k = koller[i];
                    var ke = k.e;
                    if (ke == null) continue;
                    double luA = k.longIsX ? ke.MinX + k.luLo : ke.MinY + k.luLo;
                    double luB = k.longIsX ? ke.MaxX - k.luHi : ke.MaxY - k.luHi;
                    for (int c = 0; c < chains.Count; c++)
                    {
                        var ch = chains[c];
                        if (ch.silhoutte) continue;
                        if (k.longIsX && ch.horiz)
                        {
                            if (ch.face < ke.MinY - 1.0 || ch.face > ke.MaxY + 1.0) continue;
                            AddSt(ch.st, luA);
                            AddSt(ch.st, luB);
                            // Orta T ara başlık kenarları da başlık ölçüsüne girer.
                            AddPoligonAraBaslikStationsToChain(ch.st, ke, longIsX: true);
                        }
                        else if (!k.longIsX && !ch.horiz)
                        {
                            if (ch.face < ke.MinX - 1.0 || ch.face > ke.MaxX + 1.0) continue;
                            AddSt(ch.st, luA);
                            AddSt(ch.st, luB);
                            AddPoligonAraBaslikStationsToChain(ch.st, ke, longIsX: false);
                        }
                    }
                }
            }

            double envMinX = overall != null ? overall.MinX : poly.EnvelopeInternal.MinX;
            double envMaxX = overall != null ? overall.MaxX : poly.EnvelopeInternal.MaxX;
            double envMinY = overall != null ? overall.MinY : poly.EnvelopeInternal.MinY;
            double envMaxY = overall != null ? overall.MaxY : poly.EnvelopeInternal.MaxY;

            void DimChainSegments(List<double> st, bool horiz, double face, double sign, ObjectId style, double off)
            {
                if (st == null || st.Count < 2) return;
                st.Sort();
                for (int i = 0; i < st.Count - 1; i++)
                {
                    double a = st[i], b = st[i + 1];
                    if (b - a < 2.0) continue;
                    if (horiz)
                        Dim(style, new Point3d(a, face, 0), new Point3d(b, face, 0),
                            new Point3d(0.5 * (a + b), face + sign * off, 0), off);
                    else
                        Dim(style, new Point3d(face, a, 0), new Point3d(face, b, 0),
                            new Point3d(face + sign * off, 0.5 * (a + b), 0), off);
                }
            }

            for (int c = 0; c < chains.Count; c++)
            {
                var ch = chains[c];
                if (ch.silhoutte) continue;
                if (ch.st == null || ch.st.Count < 2) continue;
                DimChainSegments(ch.st, ch.horiz, ch.face, ch.sign, dimEt, offIc);
            }

            // T saplanan gövde yanları: dış zarfta değil, kendi siluet yüzünde ölçü (genişlik/boy/başlık).
            for (int c = 0; c < chains.Count; c++)
            {
                var ch = chains[c];
                if (!ch.silhoutte || ch.st == null) continue;
                bool onEnv = ch.horiz
                    ? (Near(ch.face, envMinY) || Near(ch.face, envMaxY))
                    : (Near(ch.face, envMinX) || Near(ch.face, envMaxX));
                if (onEnv) continue;
                if (koller != null)
                {
                    for (int i = 0; i < koller.Count; i++)
                    {
                        var k = koller[i];
                        var ke = k.e;
                        if (ke == null) continue;
                        if (ch.horiz)
                        {
                            if (!k.longIsX) continue;
                            if (ch.face < ke.MinY - 1.0 || ch.face > ke.MaxY + 1.0) continue;
                            AddSt(ch.st, ke.MinX + k.luLo);
                            AddSt(ch.st, ke.MaxX - k.luHi);
                            AddPoligonAraBaslikStationsToChain(ch.st, ke, longIsX: true);
                        }
                        else
                        {
                            if (k.longIsX) continue;
                            if (!Near(ch.face, ke.MinX) && !Near(ch.face, ke.MaxX)) continue;
                            AddSt(ch.st, ke.MinY);
                            AddSt(ch.st, ke.MaxY);
                            AddSt(ch.st, ke.MinY + k.luLo);
                            AddSt(ch.st, ke.MaxY - k.luHi);
                            // Yatay kola birleşim kotları (T omuz).
                            if (rects != null)
                            {
                                for (int ri = 0; ri < rects.Count; ri++)
                                {
                                    var r = rects[ri];
                                    double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                                    double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                                    if (rx1 < ch.face - 1.0 || rx0 > ch.face + 1.0) continue;
                                    if (ry1 < ke.MinY - 1.0 || ry0 > ke.MaxY + 1.0) continue;
                                    AddSt(ch.st, ry0);
                                    AddSt(ch.st, ry1);
                                }
                            }
                        }
                    }
                }
                DimChainSegments(ch.st, ch.horiz, ch.face, ch.sign, dimEt, offIc);
            }

            var botXs = new List<double>();
            var topXs = new List<double>();
            var leftYs = new List<double>();
            var rightYs = new List<double>();
            // Yalnız gerçek dış siluet kenar istasyonları (T üstünde boşluğa 640 çekilmesin).
            for (int c = 0; c < chains.Count; c++)
            {
                var ch = chains[c];
                if (!ch.silhoutte || ch.st == null) continue;
                if (ch.horiz)
                {
                    if (Near(ch.face, envMinY))
                    {
                        for (int s = 0; s < ch.st.Count; s++)
                            AddSt(botXs, ch.st[s]);
                    }
                    else if (Near(ch.face, envMaxY))
                    {
                        for (int s = 0; s < ch.st.Count; s++)
                            AddSt(topXs, ch.st[s]);
                    }
                }
                else
                {
                    if (Near(ch.face, envMinX))
                    {
                        for (int s = 0; s < ch.st.Count; s++)
                            AddSt(leftYs, ch.st[s]);
                    }
                    else if (Near(ch.face, envMaxX))
                    {
                        for (int s = 0; s < ch.st.Count; s++)
                            AddSt(rightYs, ch.st[s]);
                    }
                }
            }
            if (botXs.Count < 2) { AddSt(botXs, envMinX); AddSt(botXs, envMaxX); }
            if (topXs.Count < 2) { AddSt(topXs, envMinX); AddSt(topXs, envMaxX); }
            if (leftYs.Count < 2) { AddSt(leftYs, envMinY); AddSt(leftYs, envMaxY); }
            if (rightYs.Count < 2) { AddSt(rightYs, envMinY); AddSt(rightYs, envMaxY); }
            if (koller != null)
            {
                for (int i = 0; i < koller.Count; i++)
                {
                    var ke = koller[i].e;
                    if (ke == null) continue;
                    if (Near(ke.MinY, envMinY))
                    {
                        AddSt(botXs, ke.MinX);
                        AddSt(botXs, ke.MaxX);
                        AddSt(leftYs, ke.MinY);
                        AddSt(leftYs, ke.MaxY);
                        AddSt(rightYs, ke.MinY);
                        AddSt(rightYs, ke.MaxY);
                    }
                    if (Near(ke.MaxY, envMaxY))
                    {
                        AddSt(topXs, ke.MinX);
                        AddSt(topXs, ke.MaxX);
                        AddSt(leftYs, ke.MinY);
                        AddSt(leftYs, ke.MaxY);
                        AddSt(rightYs, ke.MinY);
                        AddSt(rightYs, ke.MaxY);
                    }
                    if (Near(ke.MinX, envMinX))
                    {
                        AddSt(leftYs, ke.MinY);
                        AddSt(leftYs, ke.MaxY);
                    }
                    if (Near(ke.MaxX, envMaxX))
                    {
                        AddSt(rightYs, ke.MinY);
                        AddSt(rightYs, ke.MaxY);
                    }
                }
            }
            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    var r = rects[i];
                    double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                    double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                    if (rx1 - rx0 < 4.0 || ry1 - ry0 < 4.0) continue;
                    if (Near(ry1, envMaxY) || Near(ry0, envMaxY))
                    {
                        AddSt(topXs, rx0);
                        AddSt(topXs, rx1);
                    }
                    if (Near(ry0, envMinY) || Near(ry1, envMinY))
                    {
                        AddSt(botXs, rx0);
                        AddSt(botXs, rx1);
                    }
                    if (Near(rx0, envMinX) || Near(rx1, envMinX))
                    {
                        AddSt(leftYs, ry0);
                        AddSt(leftYs, ry1);
                    }
                    if (Near(rx1, envMaxX) || Near(rx0, envMaxX))
                    {
                        AddSt(rightYs, ry0);
                        AddSt(rightYs, ry1);
                    }
                }
            }
            for (int i = 0; i < ring.Length; i++)
            {
                if (ring[i] == null) continue;
                double vx = ring[i].X, vy = ring[i].Y;
                if (Near(vy, envMaxY)) AddSt(topXs, vx);
                if (Near(vy, envMinY)) AddSt(botXs, vx);
                if (Near(vx, envMinX)) AddSt(leftYs, vy);
                if (Near(vx, envMaxX)) AddSt(rightYs, vy);
            }

            void DrawDisCiftSira(bool horiz, double face, double sign, List<double> st, double dDetay, double dToplam)
            {
                if (st == null || st.Count < 2) return;
                if (dDetay < 8.0) dDetay = 8.0;
                if (dToplam < dDetay + 8.0) dToplam = dDetay + 8.0;
                st.Sort();
                for (int i = 0; i < st.Count - 1; i++)
                {
                    double a = st[i], b = st[i + 1];
                    if (b - a < 2.0) continue;
                    if (horiz)
                        Dim(dimPlan, new Point3d(a, face, 0), new Point3d(b, face, 0),
                            new Point3d(0.5 * (a + b), face + sign * dDetay, 0), dDetay);
                    else
                        Dim(dimPlan, new Point3d(face, a, 0), new Point3d(face, b, 0),
                            new Point3d(face + sign * dDetay, 0.5 * (a + b), 0), dDetay);
                }
                if (st.Count < 3) return;
                double a0 = st[0], b0 = st[st.Count - 1];
                if (b0 - a0 < 4.0) return;
                if (horiz)
                    Dim(dimPlan, new Point3d(a0, face, 0), new Point3d(b0, face, 0),
                        new Point3d(0.5 * (a0 + b0), face + sign * dToplam, 0), dToplam);
                else
                    Dim(dimPlan, new Point3d(face, a0, 0), new Point3d(face, b0, 0),
                        new Point3d(face + sign * dToplam, 0.5 * (a0 + b0), 0), dToplam);
            }

            DrawDisCiftSira(true, envMinY, -1.0, botXs, offDetay - 5.0, offToplam - 5.0);
            DrawDisCiftSira(true, envMaxY, 1.0, topXs, offDetay - 20.0, offToplam - 20.0);
            DrawDisCiftSira(false, envMinX, -1.0, leftYs, offDetay - 20.0, offToplam - 20.0);
            DrawDisCiftSira(false, envMaxX, 1.0, rightYs, offDetay - 5.0, offToplam - 5.0);
        }

        /// <summary>
        /// Uç etiket kutuları: ℓu + örtüşen kolon-format (L bacak 25×100 dahil) + birleşen kol ℓu.
        /// Adet AABB değil birleşim üyeliği ile sayılır (boş L oyuğu şişirmez).
        /// </summary>
        private static bool ExpandPoligonUcEtiketKutu(
            ref double x0, ref double y0, ref double x1, ref double y1,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x0, double y0, double x1, double y1)> rects,
            List<(double x0, double y0, double x1, double y1)> boxes = null)
        {
            double cx0 = x0, cy0 = y0, cx1 = x1, cy1 = y1;
            if (cx1 < cx0) { double t = cx0; cx0 = cx1; cx1 = t; }
            if (cy1 < cy0) { double t = cy0; cy0 = cy1; cy1 = t; }
            void AddBox(double ax0, double ay0, double ax1, double ay1)
            {
                if (ax1 < ax0) { double t = ax0; ax0 = ax1; ax1 = t; }
                if (ay1 < ay0) { double t = ay0; ay0 = ay1; ay1 = t; }
                if (boxes == null) return;
                for (int b = 0; b < boxes.Count; b++)
                {
                    var o = boxes[b];
                    if (Math.Abs(o.x0 - ax0) < 0.5 && Math.Abs(o.y0 - ay0) < 0.5 &&
                        Math.Abs(o.x1 - ax1) < 0.5 && Math.Abs(o.y1 - ay1) < 0.5)
                        return;
                }
                boxes.Add((ax0, ay0, ax1, ay1));
            }
            AddBox(cx0, cy0, cx1, cy1);
            bool joinsKolon = false;

            if (rects != null)
            {
                for (int i = 0; i < rects.Count; i++)
                {
                    var r = rects[i];
                    double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                    double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                    double w = rx1 - rx0, h = ry1 - ry0;
                    if (w < 8.0 || h < 8.0) continue;
                    if (IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                    double ox0 = Math.Max(cx0, rx0), ox1 = Math.Min(cx1, rx1);
                    double oy0 = Math.Max(cy0, ry0), oy1 = Math.Min(cy1, ry1);
                    bool overlap = ox1 - ox0 >= 4.0 && oy1 - oy0 >= 4.0;
                    bool touchX = ox1 - ox0 >= 8.0
                        && (Math.Abs(ry1 - cy0) <= 1.5 || Math.Abs(ry0 - cy1) <= 1.5);
                    bool touchY = oy1 - oy0 >= 8.0
                        && (Math.Abs(rx1 - cx0) <= 1.5 || Math.Abs(rx0 - cx1) <= 1.5);
                    if (!overlap && !touchX && !touchY) continue;
                    joinsKolon = true;
                    AddBox(rx0, ry0, rx1, ry1);
                    cx0 = Math.Min(cx0, rx0);
                    cy0 = Math.Min(cy0, ry0);
                    cx1 = Math.Max(cx1, rx1);
                    cy1 = Math.Max(cy1, ry1);
                }
            }
            if (koller != null)
            {
                for (int i = 0; i < koller.Count; i++)
                {
                    var k = koller[i];
                    var e = k.e;
                    if (e == null) continue;
                    for (int side = 0; side < 2; side++)
                    {
                        double ax0, ay0, ax1, ay1;
                        if (k.longIsX)
                        {
                            if (side == 0) { ax0 = e.MinX; ay0 = e.MinY; ax1 = e.MinX + k.luLo; ay1 = e.MaxY; }
                            else { ax0 = e.MaxX - k.luHi; ay0 = e.MinY; ax1 = e.MaxX; ay1 = e.MaxY; }
                        }
                        else
                        {
                            if (side == 0) { ax0 = e.MinX; ay0 = e.MinY; ax1 = e.MaxX; ay1 = e.MinY + k.luLo; }
                            else { ax0 = e.MinX; ay0 = e.MaxY - k.luHi; ax1 = e.MaxX; ay1 = e.MaxY; }
                        }
                        if (ax1 < ax0) { double t = ax0; ax0 = ax1; ax1 = t; }
                        if (ay1 < ay0) { double t = ay0; ay0 = ay1; ay1 = t; }
                        double ox0 = Math.Max(cx0, ax0), ox1 = Math.Min(cx1, ax1);
                        double oy0 = Math.Max(cy0, ay0), oy1 = Math.Min(cy1, ay1);
                        if (ox1 - ox0 < 2.0 || oy1 - oy0 < 2.0) continue;
                        AddBox(ax0, ay0, ax1, ay1);
                        cx0 = Math.Min(cx0, ax0);
                        cy0 = Math.Min(cy0, ay0);
                        cx1 = Math.Max(cx1, ax1);
                        cy1 = Math.Max(cy1, ay1);
                    }
                }
            }
            x0 = cx0;
            y0 = cy0;
            x1 = cx1;
            y1 = cy1;
            return joinsKolon;
        }

        /// <summary>Perde kesit gibi uç / gövde düşey etiket (ETIKET CIZGISI). Gövde/ölçü poligon dışına.</summary>
        private void DrawPoligonKolonKesitDuseyEtiketleri(
            Transaction tr, BlockTableRecord btr, Envelope overall,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x, double y)> pts,
            int ucDia, int gvDia,
            List<(double x0, double y0, double x1, double y1)> rects = null,
            double govdeMinCc = 2.0, double govdeSmax = 20.0)
        {
            if (tr == null || btr == null || koller == null || koller.Count == 0) return;
            if (ucDia < 6) ucDia = 14;
            if (gvDia < 6) gvDia = 12;
            if (govdeSmax < 2.0) govdeSmax = 20.0;
            double barLo = KolonKesitPaspayiCm + KolonKesitEtriyeRadiusCm;
            const double same = 2.0;
            double cx = overall != null ? 0.5 * (overall.MinX + overall.MaxX) : 0.0;
            double cy = overall != null ? 0.5 * (overall.MinY + overall.MaxY) : 0.0;

            bool InRect(double x, double y, double a0, double b0, double a1, double b1)
            {
                if (a1 < a0) { double t = a0; a0 = a1; a1 = t; }
                if (b1 < b0) { double t = b0; b0 = b1; b1 = t; }
                return x >= a0 - 1.0 && x <= a1 + 1.0 && y >= b0 - 1.0 && y <= b1 + 1.0;
            }
            bool InAraBaslikSpan(Envelope arm, bool armLongIsX, double x, double y)
            {
                if (arm == null || _poligonAraBaslikSpans == null) return false;
                for (int ai = 0; ai < _poligonAraBaslikSpans.Count; ai++)
                {
                    var ara = _poligonAraBaslikSpans[ai];
                    if (ara.longIsX != armLongIsX || ara.arm == null) continue;
                    if (Math.Abs(ara.arm.MinX - arm.MinX) > 0.5 || Math.Abs(ara.arm.MaxX - arm.MaxX) > 0.5 ||
                        Math.Abs(ara.arm.MinY - arm.MinY) > 0.5 || Math.Abs(ara.arm.MaxY - arm.MaxY) > 0.5)
                        continue;
                    if (armLongIsX)
                    {
                        if (x >= ara.s0 - 1.0 && x <= ara.s1 + 1.0 &&
                            y >= arm.MinY - 1.0 && y <= arm.MaxY + 1.0)
                            return true;
                    }
                    else if (y >= ara.s0 - 1.0 && y <= ara.s1 + 1.0 &&
                             x >= arm.MinX - 1.0 && x <= arm.MaxX + 1.0)
                        return true;
                }
                return false;
            }
            bool IsGovdeZoneBar(
                (Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi) kk,
                double x, double y)
            {
                var ee = kk.e;
                if (ee == null) return false;
                // Ara başlık bölgesi gövde sayılmaz (etiket/As ayrımı).
                if (InAraBaslikSpan(ee, kk.longIsX, x, y)) return false;
                double rad = KolonKesitEtriyeRadiusCm;
                if (kk.longIsX)
                {
                    double innerL = ee.MinX + kk.luLo - kk.ipLo - rad;
                    double innerR = ee.MaxX - kk.luHi + kk.ipHi + rad;
                    if (x < innerL + 0.5 || x > innerR - 0.5) return false;
                    return Math.Abs(y - (ee.MinY + barLo)) <= same || Math.Abs(y - (ee.MaxY - barLo)) <= same;
                }
                double innerB = ee.MinY + kk.luLo - kk.ipLo - rad;
                double innerT = ee.MaxY - kk.luHi + kk.ipHi + rad;
                if (y < innerB + 0.5 || y > innerT - 0.5) return false;
                return Math.Abs(x - (ee.MinX + barLo)) <= same || Math.Abs(x - (ee.MaxX - barLo)) <= same;
            }
            int CountInUnion(
                List<(double x0, double y0, double x1, double y1)> boxes,
                (Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi) kk)
            {
                if (pts == null || boxes == null || boxes.Count == 0) return 0;
                int n = 0;
                for (int pi = 0; pi < pts.Count; pi++)
                {
                    if (IsGovdeZoneBar(kk, pts[pi].x, pts[pi].y)) continue;
                    bool hit = false;
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        if (!InRect(pts[pi].x, pts[pi].y, boxes[b].x0, boxes[b].y0, boxes[b].x1, boxes[b].y1))
                            continue;
                        hit = true;
                        break;
                    }
                    if (hit) n++;
                }
                return n;
            }
            int CountPtsInBoxes(List<(double x, double y)> list, List<(double x0, double y0, double x1, double y1)> boxes)
            {
                if (list == null || boxes == null || boxes.Count == 0) return 0;
                int n = 0;
                for (int pi = 0; pi < list.Count; pi++)
                {
                    for (int b = 0; b < boxes.Count; b++)
                    {
                        if (!InRect(list[pi].x, list[pi].y, boxes[b].x0, boxes[b].y0, boxes[b].x1, boxes[b].y1))
                            continue;
                        n++;
                        break;
                    }
                }
                return n;
            }

            string Lab(int n, int dia) =>
                n.ToString(CultureInfo.InvariantCulture) + "\u00F8" + dia.ToString(CultureInfo.InvariantCulture);

            // Saplanan kolun ucu ba\u015Fka kolun ara ba\u015Fl\u0131\u011F\u0131na giriyorsa u\u00E7 etiketi at\u0131lmaz:
            // ara ba\u015Fl\u0131k etiketi (AppendPoligonAraBaslikPierceEtiketBoxes) o u\u00E7taki demirleri de sayar.
            // Aksi halde yatay kollar \u00F6nce i\u015Flendi\u011Finden u\u00E7 etiketi b\u00F6lgeyi sahiplenip ara etiketini engelliyordu.
            bool UcAraBaslikaBagli(Envelope own, double x0, double y0, double x1, double y1)
            {
                if (_poligonAraBaslikSpans == null || own == null) return false;
                if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }
                if (y1 < y0) { double t = y0; y0 = y1; y1 = t; }
                for (int ai = 0; ai < _poligonAraBaslikSpans.Count; ai++)
                {
                    var ara = _poligonAraBaslikSpans[ai];
                    var ae = ara.arm;
                    if (ae == null) continue;
                    if (Math.Abs(ae.MinX - own.MinX) < 0.5 && Math.Abs(ae.MaxX - own.MaxX) < 0.5 &&
                        Math.Abs(ae.MinY - own.MinY) < 0.5 && Math.Abs(ae.MaxY - own.MaxY) < 0.5)
                        continue;
                    double ax0 = ara.longIsX ? ara.s0 : ae.MinX, ax1 = ara.longIsX ? ara.s1 : ae.MaxX;
                    double ay0 = ara.longIsX ? ae.MinY : ara.s0, ay1 = ara.longIsX ? ae.MaxY : ara.s1;
                    if (Math.Min(x1, ax1) - Math.Max(x0, ax0) >= 2.0 && Math.Min(y1, ay1) - Math.Max(y0, ay0) >= 2.0)
                        return true;
                }
                return false;
            }

            var labeled = new List<(double x0, double y0, double x1, double y1)>();
            bool TryClaimBaslik(double x0, double y0, double x1, double y1)
            {
                if (x1 < x0) { double t = x0; x0 = x1; x1 = t; }
                if (y1 < y0) { double t = y0; y0 = y1; y1 = t; }
                for (int b = 0; b < labeled.Count; b++)
                {
                    var o = labeled[b];
                    double ox0 = Math.Max(x0, o.x0), ox1 = Math.Min(x1, o.x1);
                    double oy0 = Math.Max(y0, o.y0), oy1 = Math.Min(y1, o.y1);
                    if (ox1 - ox0 >= 6.0 && oy1 - oy0 >= 6.0)
                        return false;
                }
                labeled.Add((x0, y0, x1, y1));
                return true;
            }

            var kolOrder = new List<int>();
            for (int i = 0; i < koller.Count; i++)
            {
                if (koller[i].e != null && koller[i].longIsX) kolOrder.Add(i);
            }
            for (int i = 0; i < koller.Count; i++)
            {
                if (koller[i].e != null && !koller[i].longIsX) kolOrder.Add(i);
            }

            for (int oi = 0; oi < kolOrder.Count; oi++)
            {
                int i = kolOrder[oi];
                var k = koller[i];
                var e = k.e;
                if (e == null) continue;
                bool outLeft = overall == null || 0.5 * (e.MinX + e.MaxX) <= cx + 1e-6;
                bool outDown = overall == null || 0.5 * (e.MinY + e.MaxY) <= cy + 1e-6;
                if (k.longIsX)
                {
                    double yBar = outDown ? e.MinY + barLo : e.MaxY - barLo;
                    double yPoly = outDown ? e.MinY : e.MaxY;
                    double stemSign = outDown ? -1.0 : 1.0;
                    void EtiketUcX(double xLo, double xHi)
                    {
                        double bx0 = xLo, by0 = e.MinY, bx1 = xHi, by1 = e.MaxY;
                        var ucBoxes = new List<(double x0, double y0, double x1, double y1)>();
                        bool joinsKol = ExpandPoligonUcEtiketKutu(ref bx0, ref by0, ref bx1, ref by1, koller, rects, ucBoxes);
                        if (UcAraBaslikaBagli(e, xLo, e.MinY, xHi, e.MaxY)) return;
                        if (joinsKol && overall != null && Math.Abs(by1 - overall.MaxY) <= 2.0)
                        {
                            bool dikeyKolUstteCizer = false;
                            for (int ki = 0; ki < koller.Count; ki++)
                            {
                                if (koller[ki].longIsX) continue;
                                var ke = koller[ki].e;
                                if (ke == null) continue;
                                if (Math.Abs(ke.MaxY - overall.MaxY) <= 1.0)
                                {
                                    dikeyKolUstteCizer = true;
                                    break;
                                }
                            }
                            if (dikeyKolUstteCizer) return;
                        }
                        if (!TryClaimBaslik(xLo, e.MinY, xHi, e.MaxY)) return;
                        int n = CountInUnion(ucBoxes, k);
                        if (n < 1) return;
                        double xa = xHi, xb = xLo;
                        bool any = false;
                        if (pts != null)
                        {
                            for (int p = 0; p < pts.Count; p++)
                            {
                                if (pts[p].x < xLo - 1.0 || pts[p].x > xHi + 1.0) continue;
                                if (Math.Abs(pts[p].y - yBar) > same) continue;
                                if (pts[p].x < xa) xa = pts[p].x;
                                if (pts[p].x > xb) xb = pts[p].x;
                                any = true;
                            }
                        }
                        if (!any) { xa = xLo + barLo; xb = xHi - barLo; }
                        if (xb - xa < 2.0) return;
                        DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xa, yPoly, xb, yPoly, Lab(n, ucDia), alongX: true,
                            origNote: null, stemSign: stemSign,
                            stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
                    }
                    EtiketUcX(e.MinX, e.MinX + k.luLo);
                    EtiketUcX(e.MaxX - k.luHi, e.MaxX);
                    // Orta T ara başlık: saplanan kol uç başlığı ile birleşik kutuda tüm demirler.
                    if (_poligonAraBaslikSpans != null)
                    {
                        for (int ai = 0; ai < _poligonAraBaslikSpans.Count; ai++)
                        {
                            var ara = _poligonAraBaslikSpans[ai];
                            if (!ara.longIsX || ara.arm == null) continue;
                            if (Math.Abs(ara.arm.MinX - e.MinX) > 0.5 || Math.Abs(ara.arm.MaxX - e.MaxX) > 0.5 ||
                                Math.Abs(ara.arm.MinY - e.MinY) > 0.5 || Math.Abs(ara.arm.MaxY - e.MaxY) > 0.5)
                                continue;
                            double bx0 = ara.s0, by0 = e.MinY, bx1 = ara.s1, by1 = e.MaxY;
                            var araBoxes = new List<(double x0, double y0, double x1, double y1)>();
                            ExpandPoligonUcEtiketKutu(ref bx0, ref by0, ref bx1, ref by1, koller, rects, araBoxes);
                            AppendPoligonAraBaslikPierceEtiketBoxes(ara.s0, ara.s1, e, longIsX: true, koller, rects, araBoxes,
                                ref bx0, ref by0, ref bx1, ref by1);
                            if (!TryClaimBaslik(bx0, by0, bx1, by1)) continue;
                            int nAra = CountPtsInBoxes(pts, araBoxes);
                            if (nAra < 1) continue;
                            double xa = ara.s1, xb = ara.s0;
                            bool anyAra = false;
                            if (pts != null)
                            {
                                for (int p = 0; p < pts.Count; p++)
                                {
                                    if (pts[p].x < ara.s0 - 1.0 || pts[p].x > ara.s1 + 1.0) continue;
                                    if (Math.Abs(pts[p].y - yBar) > same) continue;
                                    if (pts[p].x < xa) xa = pts[p].x;
                                    if (pts[p].x > xb) xb = pts[p].x;
                                    anyAra = true;
                                }
                            }
                            if (!anyAra) { xa = ara.s0 + barLo; xb = ara.s1 - barLo; }
                            if (xb - xa < 2.0) continue;
                            DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xa, yPoly, xb, yPoly, Lab(nAra, ucDia), alongX: true,
                                origNote: null, stemSign: stemSign,
                                stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
                        }
                    }

                    // Gövde: ara başlık sol/sağ (veya her segment) ayrı etiket.
                    DrawPoligonGovdeDuseyEtiketSegments(
                        tr, btr, e, k, pts, yBar, yPoly, alongX: true, stemSign, gvDia, same, govdeMinCc, govdeSmax);
                }
                else
                {
                    double xBar = outLeft ? e.MinX + barLo : e.MaxX - barLo;
                    double xPoly = outLeft ? e.MinX : e.MaxX;
                    double stemSign = outLeft ? -1.0 : 1.0;
                    void DrawBaslikYatay(double yLo, double yHi, bool atBottom)
                    {
                        double bx0 = e.MinX, by0 = yLo, bx1 = e.MaxX, by1 = yHi;
                        var ucBoxes = new List<(double x0, double y0, double x1, double y1)>();
                        bool joinsKol = ExpandPoligonUcEtiketKutu(ref bx0, ref by0, ref bx1, ref by1, koller, rects, ucBoxes);
                        if (UcAraBaslikaBagli(e, e.MinX, yLo, e.MaxX, yHi)) return;
                        int n = CountInUnion(ucBoxes, k);
                        if (!joinsKol)
                        {
                            bx0 = e.MinX; by0 = yLo; bx1 = e.MaxX; by1 = yHi;
                            if (bx1 < bx0) { double t = bx0; bx0 = bx1; bx1 = t; }
                            if (by1 < by0) { double t = by0; by0 = by1; by1 = t; }
                            if (n < 1 && pts != null)
                            {
                                for (int p = 0; p < pts.Count; p++)
                                {
                                    if (InRect(pts[p].x, pts[p].y, bx0, by0, bx1, by1))
                                        n++;
                                }
                            }
                        }
                        if (n < 1) return;
                        if (!TryClaimBaslik(e.MinX, yLo, e.MaxX, yHi)) return;
                        double yFace = atBottom ? by0 : by1;
                        double yBarFace = atBottom ? yFace + barLo : yFace - barLo;
                        double xa = bx1, xb = bx0;
                        bool any = false;
                        if (pts != null)
                        {
                            for (int p = 0; p < pts.Count; p++)
                            {
                                if (pts[p].x < bx0 - 1.0 || pts[p].x > bx1 + 1.0) continue;
                                if (Math.Abs(pts[p].y - yBarFace) > same) continue;
                                if (pts[p].x < xa) xa = pts[p].x;
                                if (pts[p].x > xb) xb = pts[p].x;
                                any = true;
                            }
                        }
                        if (!any) { xa = bx0 + barLo; xb = bx1 - barLo; }
                        if (xb - xa < 2.0) return;
                        DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xa, yFace, xb, yFace, Lab(n, ucDia), alongX: true,
                            origNote: null, stemSign: atBottom ? -1.0 : 1.0,
                            stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
                    }
                    void EtiketUcY(double yLo, double yHi)
                    {
                        double bx0 = e.MinX, by0 = yLo, bx1 = e.MaxX, by1 = yHi;
                        var ucBoxes = new List<(double x0, double y0, double x1, double y1)>();
                        ExpandPoligonUcEtiketKutu(ref bx0, ref by0, ref bx1, ref by1, koller, rects, ucBoxes);
                        if (UcAraBaslikaBagli(e, e.MinX, yLo, e.MaxX, yHi)) return;
                        if (overall != null && Math.Abs(by0 - overall.MinY) <= 2.0)
                        {
                            DrawBaslikYatay(yLo, yHi, atBottom: true);
                            return;
                        }
                        if (overall != null && Math.Abs(by1 - overall.MaxY) <= 2.0)
                        {
                            DrawBaslikYatay(yLo, yHi, atBottom: false);
                            return;
                        }
                        int n = CountInUnion(ucBoxes, k);
                        if (n < 1) return;
                        if (!TryClaimBaslik(e.MinX, yLo, e.MaxX, yHi)) return;
                        double ya = yHi, yb = yLo;
                        bool any = false;
                        if (pts != null)
                        {
                            for (int p = 0; p < pts.Count; p++)
                            {
                                if (pts[p].y < yLo - 1.0 || pts[p].y > yHi + 1.0) continue;
                                if (Math.Abs(pts[p].x - xBar) > same) continue;
                                if (pts[p].y < ya) ya = pts[p].y;
                                if (pts[p].y > yb) yb = pts[p].y;
                                any = true;
                            }
                        }
                        if (!any) { ya = yLo + barLo; yb = yHi - barLo; }
                        if (yb - ya < 2.0) return;
                        DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xPoly, ya, xPoly, yb, Lab(n, ucDia), alongX: false,
                            origNote: null, stemSign: stemSign,
                            stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
                    }
                    if (overall == null || Math.Abs(e.MinY - overall.MinY) > 1.0)
                        EtiketUcY(e.MinY, e.MinY + k.luLo);
                    else
                        DrawBaslikYatay(e.MinY, e.MinY + k.luLo, atBottom: true);
                    if (overall == null || Math.Abs(e.MaxY - overall.MaxY) > 1.0)
                        EtiketUcY(e.MaxY - k.luHi, e.MaxY);
                    else
                        DrawBaslikYatay(e.MaxY - k.luHi, e.MaxY, atBottom: false);
                    if (_poligonAraBaslikSpans != null)
                    {
                        for (int ai = 0; ai < _poligonAraBaslikSpans.Count; ai++)
                        {
                            var ara = _poligonAraBaslikSpans[ai];
                            if (ara.longIsX || ara.arm == null) continue;
                            if (Math.Abs(ara.arm.MinX - e.MinX) > 0.5 || Math.Abs(ara.arm.MaxX - e.MaxX) > 0.5 ||
                                Math.Abs(ara.arm.MinY - e.MinY) > 0.5 || Math.Abs(ara.arm.MaxY - e.MaxY) > 0.5)
                                continue;
                            double bx0 = e.MinX, by0 = ara.s0, bx1 = e.MaxX, by1 = ara.s1;
                            var araBoxes = new List<(double x0, double y0, double x1, double y1)>();
                            ExpandPoligonUcEtiketKutu(ref bx0, ref by0, ref bx1, ref by1, koller, rects, araBoxes);
                            AppendPoligonAraBaslikPierceEtiketBoxes(ara.s0, ara.s1, e, longIsX: false, koller, rects, araBoxes,
                                ref bx0, ref by0, ref bx1, ref by1);
                            if (!TryClaimBaslik(bx0, by0, bx1, by1)) continue;
                            int nAra = CountPtsInBoxes(pts, araBoxes);
                            if (nAra < 1) continue;
                            double ya = ara.s1, yb = ara.s0;
                            bool anyAra = false;
                            if (pts != null)
                            {
                                for (int p = 0; p < pts.Count; p++)
                                {
                                    if (pts[p].y < ara.s0 - 1.0 || pts[p].y > ara.s1 + 1.0) continue;
                                    if (Math.Abs(pts[p].x - xBar) > same) continue;
                                    if (pts[p].y < ya) ya = pts[p].y;
                                    if (pts[p].y > yb) yb = pts[p].y;
                                    anyAra = true;
                                }
                            }
                            if (!anyAra) { ya = ara.s0 + barLo; yb = ara.s1 - barLo; }
                            if (yb - ya < 2.0) continue;
                            DrawPerdeKesitDonatiCizgiEtiket(tr, btr, xPoly, ya, xPoly, yb, Lab(nAra, ucDia), alongX: false,
                                origNote: null, stemSign: stemSign,
                                stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
                        }
                    }

                    DrawPoligonGovdeDuseyEtiketSegments(
                        tr, btr, e, k, pts, xBar, xPoly, alongX: false, stemSign, gvDia, same, govdeMinCc, govdeSmax);
                }
            }
        }

        /// <summary>
        /// Ara başlık etiket kutusu: saplanan kolun birleşim tarafı ℓu'sunu (dokunsa bile) ekler —
        /// T omuzunda Expand örtüşme eşiğini kaçırmasın diye.
        /// </summary>
        private static void AppendPoligonAraBaslikPierceEtiketBoxes(
            double araS0, double araS1, Envelope arm, bool longIsX,
            List<(Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi)> koller,
            List<(double x0, double y0, double x1, double y1)> rects,
            List<(double x0, double y0, double x1, double y1)> boxes,
            ref double bx0, ref double by0, ref double bx1, ref double by1)
        {
            if (arm == null || boxes == null) return;
            double xLo = bx0, yLo = by0, xHi = bx1, yHi = by1;
            void AddBox(double ax0, double ay0, double ax1, double ay1)
            {
                if (ax1 < ax0) { double t = ax0; ax0 = ax1; ax1 = t; }
                if (ay1 < ay0) { double t = ay0; ay0 = ay1; ay1 = t; }
                for (int b = 0; b < boxes.Count; b++)
                {
                    var o = boxes[b];
                    if (Math.Abs(o.x0 - ax0) < 0.5 && Math.Abs(o.y0 - ay0) < 0.5 &&
                        Math.Abs(o.x1 - ax1) < 0.5 && Math.Abs(o.y1 - ay1) < 0.5)
                        return;
                }
                boxes.Add((ax0, ay0, ax1, ay1));
                if (ax0 < xLo) xLo = ax0;
                if (ay0 < yLo) yLo = ay0;
                if (ax1 > xHi) xHi = ax1;
                if (ay1 > yHi) yHi = ay1;
            }

            if (koller != null)
            {
                for (int i = 0; i < koller.Count; i++)
                {
                    var k = koller[i];
                    var ke = k.e;
                    if (ke == null || k.longIsX == longIsX) continue;
                    if (longIsX)
                    {
                        double ox0 = Math.Max(araS0, ke.MinX), ox1 = Math.Min(araS1, ke.MaxX);
                        if (ox1 - ox0 < 4.0) continue;
                        bool touchBot = Math.Abs(ke.MinY - arm.MaxY) <= 2.0 || Math.Abs(ke.MinY - arm.MinY) <= 2.0
                            || (ke.MinY <= arm.MaxY + 1.0 && ke.MaxY >= arm.MinY - 1.0);
                        if (!touchBot) continue;
                        // Saplanan kolun birleşime yakın ucu.
                        bool joinAtMin = Math.Abs(ke.MinY - arm.MinY) <= 2.0
                            || (ke.MinY >= arm.MinY - 2.0 && ke.MinY <= arm.MaxY + 2.0 && ke.MaxY > arm.MaxY + 2.0);
                        bool joinAtMax = Math.Abs(ke.MaxY - arm.MaxY) <= 2.0
                            || (ke.MaxY <= arm.MaxY + 2.0 && ke.MaxY >= arm.MinY - 2.0 && ke.MinY < arm.MinY - 2.0);
                        if (joinAtMin || (!joinAtMax && ke.MinY <= arm.MaxY + 2.0))
                            AddBox(ke.MinX, ke.MinY, ke.MaxX, ke.MinY + Math.Max(k.luLo, arm.MaxY - arm.MinY + 2.0));
                        if (joinAtMax)
                            AddBox(ke.MinX, ke.MaxY - Math.Max(k.luHi, arm.MaxY - arm.MinY + 2.0), ke.MaxX, ke.MaxY);
                    }
                    else
                    {
                        double oy0 = Math.Max(araS0, ke.MinY), oy1 = Math.Min(araS1, ke.MaxY);
                        if (oy1 - oy0 < 4.0) continue;
                        bool joinAtMin = Math.Abs(ke.MinX - arm.MinX) <= 2.0
                            || (ke.MinX >= arm.MinX - 2.0 && ke.MinX <= arm.MaxX + 2.0 && ke.MaxX > arm.MaxX + 2.0);
                        bool joinAtMax = Math.Abs(ke.MaxX - arm.MaxX) <= 2.0
                            || (ke.MaxX <= arm.MaxX + 2.0 && ke.MaxX >= arm.MinX - 2.0 && ke.MinX < arm.MinX - 2.0);
                        if (joinAtMin || (!joinAtMax && ke.MinX <= arm.MaxX + 2.0))
                            AddBox(ke.MinX, ke.MinY, ke.MinX + Math.Max(k.luLo, arm.MaxX - arm.MinX + 2.0), ke.MaxY);
                        if (joinAtMax)
                            AddBox(ke.MaxX - Math.Max(k.luHi, arm.MaxX - arm.MinX + 2.0), ke.MinY, ke.MaxX, ke.MaxY);
                    }
                }
            }

            if (rects == null) return;
            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];
                double rx0 = Math.Min(r.x0, r.x1), rx1 = Math.Max(r.x0, r.x1);
                double ry0 = Math.Min(r.y0, r.y1), ry1 = Math.Max(r.y0, r.y1);
                double w = rx1 - rx0, h = ry1 - ry0;
                if (w < 8.0 || h < 8.0) continue;
                if (!IsDepremPerdeBoyOrani(Math.Max(w, h), Math.Min(w, h))) continue;
                if (longIsX)
                {
                    double ox0 = Math.Max(araS0, rx0), ox1 = Math.Min(araS1, rx1);
                    if (ox1 - ox0 < 4.0) continue;
                    bool sticks = ry0 < arm.MinY - 2.0 || ry1 > arm.MaxY + 2.0;
                    if (!sticks) continue;
                    if (Math.Abs(rx0 - arm.MinX) < 0.4 && Math.Abs(rx1 - arm.MaxX) < 0.4) continue;
                    // Saplanan gövde: birleşim omzundan itibaren en az yatay kol kalınlığı + 30 cm.
                    double joinDeep = Math.Max(30.0, arm.MaxY - arm.MinY + 2.0);
                    if (ry1 > arm.MaxY + 2.0)
                        AddBox(ox0, Math.Max(ry0, arm.MinY), ox1, Math.Min(ry1, arm.MaxY + joinDeep));
                    if (ry0 < arm.MinY - 2.0)
                        AddBox(ox0, Math.Max(ry0, arm.MinY - joinDeep), ox1, Math.Min(ry1, arm.MaxY));
                }
                else
                {
                    double oy0 = Math.Max(araS0, ry0), oy1 = Math.Min(araS1, ry1);
                    if (oy1 - oy0 < 4.0) continue;
                    bool sticks = rx0 < arm.MinX - 2.0 || rx1 > arm.MaxX + 2.0;
                    if (!sticks) continue;
                    if (Math.Abs(ry0 - arm.MinY) < 0.4 && Math.Abs(ry1 - arm.MaxY) < 0.4) continue;
                    double joinDeep = Math.Max(30.0, arm.MaxX - arm.MinX + 2.0);
                    if (rx1 > arm.MaxX + 2.0)
                        AddBox(Math.Max(rx0, arm.MinX), oy0, Math.Min(rx1, arm.MaxX + joinDeep), oy1);
                    if (rx0 < arm.MinX - 2.0)
                        AddBox(Math.Max(rx0, arm.MinX - joinDeep), oy0, Math.Min(rx1, arm.MaxX), oy1);
                }
            }
            bx0 = xLo;
            by0 = yLo;
            bx1 = xHi;
            by1 = yHi;
        }

        private void AddPoligonAraBaslikStationsToChain(List<double> st, Envelope arm, bool longIsX)
        {
            if (st == null || arm == null || _poligonAraBaslikSpans == null) return;
            for (int i = 0; i < _poligonAraBaslikSpans.Count; i++)
            {
                var a = _poligonAraBaslikSpans[i];
                if (a.longIsX != longIsX || a.arm == null) continue;
                if (Math.Abs(a.arm.MinX - arm.MinX) > 0.5 || Math.Abs(a.arm.MaxX - arm.MaxX) > 0.5 ||
                    Math.Abs(a.arm.MinY - arm.MinY) > 0.5 || Math.Abs(a.arm.MaxY - arm.MaxY) > 0.5)
                    continue;
                bool NearSt(double v)
                {
                    for (int j = 0; j < st.Count; j++)
                        if (Math.Abs(st[j] - v) < 1.0) return true;
                    return false;
                }
                if (!NearSt(a.s0)) st.Add(a.s0);
                if (!NearSt(a.s1)) st.Add(a.s1);
                // Saplanan kolun gövde kenarları (ara taşma içindeki gerçek bw).
                if (_poligonAraBaslikPierceEdges != null)
                {
                    for (int p = 0; p < _poligonAraBaslikPierceEdges.Count; p++)
                    {
                        var pe = _poligonAraBaslikPierceEdges[p];
                        if (pe.longIsX != longIsX) continue;
                        if (pe.edge < a.s0 - 1.0 || pe.edge > a.s1 + 1.0) continue;
                        if (!NearSt(pe.edge)) st.Add(pe.edge);
                    }
                }
            }
        }

        /// <summary>
        /// Gövde düşey etiketi: ara başlık deliklerine göre her segment ayrı
        /// (T saplanmada sol/sağ ayrı 2xNø…/s).
        /// </summary>
        private void DrawPoligonGovdeDuseyEtiketSegments(
            Transaction tr, BlockTableRecord btr,
            Envelope e,
            (Envelope e, bool longIsX, double luLo, double luHi, double ipLo, double ipHi) k,
            List<(double x, double y)> pts,
            double faceBar, double facePoly,
            bool alongX, double stemSign, int gvDia, double same,
            double govdeMinCc = 2.0, double govdeSmax = 20.0)
        {
            if (tr == null || btr == null || e == null) return;
            double rad = KolonKesitEtriyeRadiusCm;
            double spanLo = alongX
                ? e.MinX + k.luLo - k.ipLo - rad
                : e.MinY + k.luLo - k.ipLo - rad;
            double spanHi = alongX
                ? e.MaxX - k.luHi + k.ipHi + rad
                : e.MaxY - k.luHi + k.ipHi + rad;
            var holes = CollectPoligonAraBaslikHolesForArm(e, alongX);
            var segs = SplitPoligonSpanByHoles(spanLo, spanHi, holes, minLen: 2.0);
            if (segs.Count == 0) return;

            var gpos = new List<(double x, double y)>();
            // Çizimle aynı yerleşim: başlığa yakınlık sMin, gövde aralığı As ile sıkışmış govdeSmax.
            ForEachPoligonGovdeDuseyKonumOnKol(k, pts, govdeMinCc, (x, y) => gpos.Add((x, y)), govdeSmax);

            for (int s = 0; s < segs.Count; s++)
            {
                double a0 = segs[s].a0, a1 = segs[s].a1;
                double g0 = double.MaxValue, g1 = double.MinValue;
                int nFace = 0;
                for (int p = 0; p < gpos.Count; p++)
                {
                    double pos = alongX ? gpos[p].x : gpos[p].y;
                    double face = alongX ? gpos[p].y : gpos[p].x;
                    if (Math.Abs(face - faceBar) > same) continue;
                    if (pos < a0 - 1.0 || pos > a1 + 1.0) continue;
                    nFace++;
                    if (pos < g0) g0 = pos;
                    if (pos > g1) g1 = pos;
                }
                if (nFace < 1 || g1 - g0 < 2.0) continue;
                double innerSpan = a1 - a0;
                string gvLab = FormatCiftSiraGovdeDuseyEtiket(nFace, gvDia, innerSpan);
                if (alongX)
                    DrawPerdeKesitDonatiCizgiEtiket(tr, btr, g0, facePoly, g1, facePoly, gvLab, alongX: true,
                        origNote: null, stemSign: stemSign,
                        stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
                else
                    DrawPerdeKesitDonatiCizgiEtiket(tr, btr, facePoly, g0, facePoly, g1, gvLab, alongX: false,
                        origNote: null, stemSign: stemSign,
                        stemCmOverride: PoligonKolonEtiketDisCm, txtFromLineCm: PoligonKolonEtiketYaziAraCm);
            }
        }

        private static List<(double a0, double a1)> SplitPoligonSpanByHoles(
            double spanLo, double spanHi,
            List<(double s0, double s1)> holes,
            double minLen)
        {
            var segs = new List<(double a0, double a1)>();
            if (!IsFiniteCoord(spanHi - spanLo) || spanHi <= spanLo + 0.01) return segs;
            segs.Add((spanLo, spanHi));
            if (holes == null || holes.Count == 0) return segs;
            for (int h = 0; h < holes.Count; h++)
            {
                double h0 = holes[h].s0, h1 = holes[h].s1;
                if (h1 < h0) { double t = h0; h0 = h1; h1 = t; }
                var next = new List<(double a0, double a1)>();
                for (int s = 0; s < segs.Count; s++)
                {
                    double a0 = segs[s].a0, a1 = segs[s].a1;
                    double ix0 = Math.Max(a0, h0), ix1 = Math.Min(a1, h1);
                    if (ix1 <= ix0 + 0.5)
                    {
                        next.Add((a0, a1));
                        continue;
                    }
                    if (ix0 - a0 >= minLen) next.Add((a0, ix0));
                    if (a1 - ix1 >= minLen) next.Add((ix1, a1));
                }
                segs = next;
            }
            return segs;
        }

        /// <summary>Perde kesit: φ8/[13]/8 → φ8/8 etriye, φ8/13 gövde yatay. Uç=gövde olsa da (φ8/[13]/13) kırmızı gövde yazılır.</summary>
        private static void FormatPerdeEtriyeKesitYazilari(string etRaw, out string etUc, out string etGovde)
        {
            etUc = null;
            etGovde = null;
            string lab = KolonDonatiTableDrawer.FormatEtriyeForTableDisplay(etRaw);
            if (string.IsNullOrWhiteSpace(lab)) lab = etRaw;
            if (string.IsNullOrWhiteSpace(lab)) return;
            lab = lab.Replace("[", string.Empty).Replace("]", string.Empty);
            var m = Regex.Match(lab,
                @"([\u00F8\u00D8ØøφΦ\u03C6\u03A6]\s*\d{1,2})\s*/\s*(\d{1,2})(?:\s*/\s*(\d{1,2}))?");
            if (m.Success)
            {
                string dia = m.Groups[1].Value.Replace(" ", "");
                string sGv = m.Groups[2].Value;
                string sUc = m.Groups[3].Success && m.Groups[3].Value.Length > 0 ? m.Groups[3].Value : sGv;
                if (KolonDuseySettings.GovdeYatayMaxAktif
                    && int.TryParse(sGv, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sGvSayi))
                    sGv = ((int)Math.Round(KolonDuseySettings.EtkinGovdeYatayMaxCm(sGvSayi))).ToString(CultureInfo.InvariantCulture);
                etUc = KolonDonatiTableDrawer.NormalizeDiameterSymbol(dia + "/" + sUc);
                etGovde = KolonDonatiTableDrawer.NormalizeDiameterSymbol(dia + "/" + sGv);
                return;
            }
            ParsePerdeEtriyeAralikCm(etRaw ?? lab, out double sGvCmD, out double sUcCmD);
            int diaMm = 8;
            TryParseEtriyeDiaMm(etRaw ?? lab, out diaMm);
            string d = "\u00F8" + diaMm.ToString(CultureInfo.InvariantCulture);
            int sUcCm = Math.Max(5, (int)Math.Round(sUcCmD));
            int sGvCm = Math.Max(5, (int)Math.Round(sGvCmD));
            etUc = KolonDonatiTableDrawer.NormalizeDiameterSymbol(d + "/" + sUcCm.ToString(CultureInfo.InvariantCulture));
            etGovde = KolonDonatiTableDrawer.NormalizeDiameterSymbol(d + "/" + sGvCm.ToString(CultureInfo.InvariantCulture));
        }

        private double DrawKolonKesitRenkliYazi(Transaction tr, BlockTableRecord btr, Point3d pos, string text, double h, short aci)
        {
            if (tr == null || btr == null || string.IsNullOrWhiteSpace(text)) return pos.X;
            ObjectId styleId = GetOrCreateYaziBeykentTextStyle(tr, btr.Database);
            var txt = new DBText
            {
                Layer = LayerDonatiYazisiPerde,
                TextStyleId = styleId,
                Height = h,
                TextString = KolonDonatiTableDrawer.NormalizeDiameterSymbol(text),
                Position = pos,
                HorizontalMode = TextHorizontalMode.TextLeft,
                VerticalMode = TextVerticalMode.TextBottom,
                AlignmentPoint = pos,
                Rotation = 0,
                Color = Color.FromColorIndex(ColorMethod.ByAci, aci),
                LineWeight = LineWeight.LineWeight020
            };
            AppendEntity(tr, btr, txt);
            try { txt.AdjustAlignment(btr.Database); } catch { }
            try
            {
                var ext = txt.GeometricExtents;
                if (ext.MaxPoint.X > pos.X + 1.0)
                    return ext.MaxPoint.X;
            }
            catch { }
            return pos.X + text.Length * h * 0.72;
        }

        private void DrawKolonKesitEskiGprDonatiNotu(
            Transaction tr, BlockTableRecord btr, Point3d pos, string orig, double h)
        {
            if (tr == null || btr == null || string.IsNullOrWhiteSpace(orig)) return;
            ObjectId styleId = GetOrCreateYaziBeykentTextStyle(tr, btr.Database);
            var red = new DBText
            {
                Layer = LayerDonatiYazisiPerde,
                TextStyleId = styleId,
                Height = h,
                TextString = KolonDonatiTableDrawer.NormalizeDiameterSymbol("(" + orig + ")"),
                Position = pos,
                HorizontalMode = TextHorizontalMode.TextLeft,
                VerticalMode = TextVerticalMode.TextVerticalMid,
                AlignmentPoint = pos,
                Rotation = 0,
                Color = Color.FromColorIndex(ColorMethod.ByAci, 1),
                LineWeight = LineWeight.LineWeight020
            };
            try { red.AdjustAlignment(btr.Database); } catch { }
            AppendEntity(tr, btr, red);
        }

        /// <summary>
        /// Görünüş kenarı: kolon yüzünden bu kadar taşmayan kiriş/perde çizilmez.
        /// Enine kiriş genişliği (~7–10 cm taşma) boyuna kirişin içine kutu basmasın.
        /// </summary>
        private const double KenarKirisMinUzantiCm = 15.0;

        private static bool KenarRunOnSide(double x0, double x1, double colLo, double colHi, bool left)
        {
            double lo = Math.Min(x0, x1), hi = Math.Max(x0, x1);
            if (left) return lo < colLo - KenarKirisMinUzantiCm;
            return hi > colHi + KenarKirisMinUzantiCm;
        }

        private static void CollectKenarSideZs(
            List<(double x0, double x1, double zb, double zt)> beams,
            List<(double x0, double x1, double zb, double zt)> walls,
            double colLo,
            double colHi,
            bool left,
            List<double> dest)
        {
            if (dest == null) return;
            void Add(List<(double x0, double x1, double zb, double zt)> runs)
            {
                if (runs == null) return;
                var zs = new List<(double zb, double zt)>();
                foreach (var b in runs)
                {
                    if (!KenarRunOnSide(b.x0, b.x1, colLo, colHi, left)) continue;
                    zs.Add((b.zb, b.zt));
                }
                foreach (var z in PickPrimaryKenarZs(zs))
                {
                    dest.Add(z.zb);
                    dest.Add(z.zt);
                }
            }
            Add(beams);
            Add(walls);
        }

        private static List<(double lo, double hi)> KenarYHoles(
            Func<double, double> Y,
            double colLo,
            double colHi,
            bool left,
            List<(double x0, double x1, double zb, double zt)> beams)
        {
            var holes = new List<(double lo, double hi)>();
            if (beams == null) return holes;
            var zs = new List<(double zb, double zt)>();
            foreach (var b in beams)
            {
                if (!KenarRunOnSide(b.x0, b.x1, colLo, colHi, left)) continue;
                zs.Add((b.zb, b.zt));
            }
            foreach (var z in PickPrimaryKenarZs(zs))
                holes.Add((Y(z.zb), Y(z.zt)));
            return holes;
        }

        private static bool KenarHasSide(
            List<(double x0, double x1, double zb, double zt)> beams,
            List<(double x0, double x1, double zb, double zt)> walls,
            double colLo,
            double colHi,
            bool left)
        {
            bool Hit(List<(double x0, double x1, double zb, double zt)> runs)
            {
                if (runs == null) return false;
                foreach (var b in runs)
                {
                    if (KenarRunOnSide(b.x0, b.x1, colLo, colHi, left)) return true;
                }
                return false;
            }
            return Hit(beams) || Hit(walls);
        }

        private static void DrawKenarSpanOutlines(
            Action<double, double, double, double, string> ln,
            Func<double, double> X,
            Func<double, double> Y,
            double colLo,
            double colHi,
            List<(double x0, double x1, double zb, double zt)> runs,
            string layer,
            double kenarKesitSolCm,
            double kenarKesitSagCm,
            bool mergeStories,
            Func<bool, double, double, double> faceAtZ = null,
            double zTopCut = double.NaN)
        {
            if (runs == null || ln == null) return;
            var leftZ = new List<(double zb, double zt)>();
            var rightZ = new List<(double zb, double zt)>();
            foreach (var b in runs)
            {
                if (KenarRunOnSide(b.x0, b.x1, colLo, colHi, left: true)) leftZ.Add((b.zb, b.zt));
                if (KenarRunOnSide(b.x0, b.x1, colLo, colHi, left: false)) rightZ.Add((b.zb, b.zt));
            }
            leftZ = PickPrimaryKenarZs(leftZ);
            rightZ = PickPrimaryKenarZs(rightZ);
            if (mergeStories)
            {
                leftZ = MergeZRanges(leftZ);
                rightZ = MergeZRanges(rightZ);
            }
            void DrawSide(bool left, List<(double zb, double zt)> zs)
            {
                double xCut = left ? colLo - kenarKesitSolCm : colHi + kenarKesitSagCm;
                foreach (var z in zs)
                {
                    double xFace = faceAtZ != null ? faceAtZ(left, z.zb, z.zt) : (left ? colLo : colHi);
                    // Üst kata uzanan donatı kotunda kesilen perde: üst kenar kesit sınırı.
                    string ustLayer = IsFiniteCoord(zTopCut) && z.zt >= zTopCut - 0.01
                        ? LayerKesitSiniri : layer;
                    ln(X(xCut), Y(z.zt), X(xFace), Y(z.zt), ustLayer);
                    ln(X(xCut), Y(z.zb), X(xFace), Y(z.zb), layer);
                    ln(X(xCut), Y(z.zb), X(xCut), Y(z.zt), LayerKesitSiniri);
                }
            }
            DrawSide(true, leftZ);
            DrawSide(false, rightZ);
        }

        private static List<(double zb, double zt)> MergeZRanges(List<(double zb, double zt)> src)
        {
            var res = new List<(double zb, double zt)>();
            if (src == null || src.Count == 0) return res;
            var ordered = src.Select(p => (zb: Math.Min(p.zb, p.zt), zt: Math.Max(p.zb, p.zt)))
                .OrderBy(p => p.zb).ToList();
            foreach (var p in ordered)
            {
                if (res.Count == 0 || p.zb > res[res.Count - 1].zt + 2.0)
                    res.Add(p);
                else
                    res[res.Count - 1] = (res[res.Count - 1].zb, Math.Max(res[res.Count - 1].zt, p.zt));
            }
            return res;
        }

        /// <summary>Aynı yüzde binen ikinci kiriş/perde çizilmez; kot birleştirilmez, en yüksek olan kalır.</summary>
        private static List<(double zb, double zt)> PickPrimaryKenarZs(List<(double zb, double zt)> src)
        {
            var res = new List<(double zb, double zt)>();
            if (src == null || src.Count == 0) return res;
            var ordered = src.Select(p => (zb: Math.Min(p.zb, p.zt), zt: Math.Max(p.zb, p.zt)))
                .OrderByDescending(p => p.zt - p.zb)
                .ThenBy(p => p.zb)
                .ToList();
            foreach (var p in ordered)
            {
                bool hit = false;
                foreach (var k in res)
                {
                    if (p.zb < k.zt - 2.0 && p.zt > k.zb + 2.0)
                    {
                        hit = true;
                        break;
                    }
                }
                if (!hit) res.Add(p);
            }
            res.Sort((a, b) => a.zb.CompareTo(b.zb));
            return res;
        }

        /// <summary>Görünüş X'i (kolon major) ile kiriş/perde aksı en fazla 20°.</summary>
        private bool BeamAxisAlongElevX(BeamInfo beam, AffineTransformation rot)
        {
            if (beam == null || rot == null || _axisService == null) return false;
            if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d p1) ||
                !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d p2))
                return false;
            var a = new Coordinate(p1.X, p1.Y);
            var b = new Coordinate(p2.X, p2.Y);
            rot.Transform(a, a);
            rot.Transform(b, b);
            double dx = b.X - a.X, dy = b.Y - a.Y;
            if (dx * dx + dy * dy < 1.0) return false;
            double ang = Math.Abs(Math.Atan2(dy, dx));
            if (ang > Math.PI * 0.5) ang = Math.PI - ang;
            return ang <= (20.0 * Math.PI / 180.0);
        }

        private static double ResolveKolonMajorAngleDeg(Geometry poly, double colAngleDeg, double cx, double cy)
        {
            Geometry local = poly;
            try
            {
                var toLocal = AffineTransformation.RotationInstance(-colAngleDeg * Math.PI / 180.0, cx, cy);
                local = toLocal.Transform(poly);
            }
            catch { local = poly; }
            if (local == null || local.IsEmpty) return colAngleDeg;
            var e = local.EnvelopeInternal;
            if (e.Height > e.Width + 0.5)
                return colAngleDeg + 90.0;
            return colAngleDeg;
        }

        /// <summary>
        /// Görünüşe girmeyen (kısa kenar / perde arkasındaki) saplanan kirişler dahil;
        /// etriye ℓn ve birleşim için. Çizilmez.
        /// </summary>
        /// <summary>
        /// Kolonun olmadığı katın döşemesi bir kolon katının içinde kalıyorsa (iki kat boyu çıkan kolon),
        /// o katta bu kolona saplanan kirişler de eklenir: TBDY net yükseklik ve orta 1/3 bindirme bu kirişe göre.
        /// </summary>
        private void CollectKolonAraKatSaplananKirisSpans(
            List<(double zBot, double zTop, Geometry poly, double majorDeg, double lo, double hi, int floorIndex)> stories,
            AffineTransformation rot,
            List<(double x0, double x1, double zb, double zt)> dest)
        {
            if (stories == null || stories.Count == 0 || dest == null || _model?.Floors == null) return;
            var katlar = new HashSet<int>(stories.Select(st => st.floorIndex));
            for (int fi = 0; fi < _model.Floors.Count; fi++)
            {
                if (katlar.Contains(fi)) continue;
                var fl = _model.Floors[fi];
                double seviye = (_model.BuildingBaseKotu + fl.ElevationM) * 100.0;
                foreach (var st in stories)
                {
                    if (st.poly == null || st.poly.IsEmpty) continue;
                    if (seviye <= st.zBot + 50.0 || seviye >= st.zTop - 50.0) continue;
                    CollectKolonSaplananKirisSpans(fl, st.poly, rot, dest);
                    break;
                }
            }
        }

        private void CollectKolonSaplananKirisSpans(
            FloorInfo floor,
            Geometry colPoly,
            AffineTransformation rot,
            List<(double x0, double x1, double zb, double zt)> dest)
        {
            ForEachKolonBagliKiris(floor, colPoly, includeWalls: false, (beam, poly, zb, zt) =>
            {
                Geometry rg;
                try { rg = rot != null ? rot.Transform(poly) : poly; }
                catch { rg = poly; }
                if (rg == null || rg.IsEmpty) return;
                var e = rg.EnvelopeInternal;
                dest.Add((e.MinX, e.MaxX, zb, zt));
            });
        }

        /// <summary>
        /// Tipleştirme: kattaki saplanan kirişler. K=görünüş kenarı, S=diğer yüz (çizilmez).
        /// </summary>
        private string BuildKolonKatSapKirisImza(FloorInfo floor, ColumnAxisInfo col, Geometry colPoly)
        {
            if (floor == null || col == null || colPoly == null || colPoly.IsEmpty) return "";
            var cxy = colPoly.Centroid;
            double maj = ResolveKolonMajorAngleDeg(colPoly, col.AngleDeg, cxy.X, cxy.Y);
            AffineTransformation rot = null;
            Geometry colR = colPoly;
            try
            {
                rot = AffineTransformation.RotationInstance(-maj * Math.PI / 180.0, cxy.X, cxy.Y);
                colR = rot.Transform(colPoly);
            }
            catch { rot = null; colR = colPoly; }
            var ce = colR.EnvelopeInternal;
            double colLo = ce.MinX, colHi = ce.MaxX;
            var parts = new List<string>();
            ForEachKolonBagliKiris(floor, colPoly, includeWalls: false, (beam, poly, zb, zt) =>
            {
                bool kenar = false;
                if (rot != null)
                {
                    try
                    {
                        var rg = rot.Transform(poly);
                        if (rg != null && !rg.IsEmpty)
                        {
                            var e = rg.EnvelopeInternal;
                            kenar = e.MinX < colLo - 2.0 || e.MaxX > colHi + 2.0;
                        }
                    }
                    catch { }
                }
                double h = Math.Max(zt - zb, 1.0);
                parts.Add(string.Format(CultureInfo.InvariantCulture, "{0:0}@{1:0}{2}", h, Math.Round(zb), kenar ? "K" : "S"));
            });
            if (parts.Count == 0) return "";
            parts.Sort(StringComparer.Ordinal);
            return string.Join(",", parts);
        }

        private FloorInfo FloorAtIndex(int floorIndex)
        {
            if (_model?.Floors == null || floorIndex < 0 || floorIndex >= _model.Floors.Count)
                return null;
            return _model.Floors[floorIndex];
        }

        /// <summary>
        /// Kapama perdesi: GPR PANEL BETONARME (P/PB indisi). S kolon tablosunda değil.
        /// Finiş katında elemana herhangi bir yüzünden bağlanırsa KALIP50 panel firketesi (TBDY/TS500 Şekil 7.2 değil).
        /// </summary>
        private bool KolonKataKapamaPerdeBagli(FloorInfo floor, Geometry colPoly)
        {
            if (floor == null || colPoly == null || colPoly.IsEmpty) return false;
            if (_gprPerdePanelDonati == null || _gprPerdePanelDonati.Count == 0) return false;
            bool hit = false;
            ForEachKolonBagliKiris(floor, colPoly, includeWalls: true, (beam, poly, zb, zt) =>
            {
                if (hit || poly == null || poly.IsEmpty) return;
                if (PolygonsMostlyOverlap(poly, colPoly)) return;
                if (IsGprPanelWall(floor, beam))
                    hit = true;
            });
            return hit;
        }

        private bool IsGprPanelWall(FloorInfo floor, BeamInfo beam)
        {
            if (beam == null || beam.IsWallFlag != 1) return false;
            if (_gprPerdePanelDonati == null || _gprPerdePanelDonati.Count == 0) return false;
            int wallNo = GetBeamNumero(beam.BeamId);
            if (wallNo <= 0) return false;
            if (TryFindGprPerdePanel(floor, wallNo, out var don) && don != null && don.BarCount > 0)
                return true;
            foreach (var kv in _gprPerdePanelDonati)
            {
                if (kv.Value != null && kv.Value.WallNo == wallNo && kv.Value.BarCount > 0)
                    return true;
            }
            return false;
        }

        private static bool PolygonsMostlyOverlap(Geometry a, Geometry b)
        {
            if (a == null || b == null || a.IsEmpty || b.IsEmpty) return false;
            try
            {
                double ia = a.Intersection(b).Area;
                double m = Math.Min(a.Area, b.Area);
                return m > 1.0 && ia > 0.5 * m;
            }
            catch { return false; }
        }

        /// <summary>Perde başlığı firkete c: döşeme altına inmez, en az 12φ.</summary>
        private static double PerdeBasligiFirketeCCm(double zHoriz, double zSof, double zTop, double phi12, double rBend)
        {
            double cMin = Math.Max(phi12, 5.0);
            double zDown = zSof - 10.0;
            if (zSof >= zTop - 1.0)
                zDown = zHoriz - cMin;
            if (zDown > zHoriz - cMin)
                zDown = zHoriz - cMin;
            double c = zHoriz - zDown;
            if (c < 2.0 * rBend + 1.0)
                c = Math.Max(cMin, 2.0 * rBend + 1.0);
            return c;
        }

        private void ForEachKolonBagliKiris(
            FloorInfo floor,
            Geometry colPoly,
            bool includeWalls,
            Action<BeamInfo, Polygon, double, double> visit)
        {
            if (floor == null || colPoly == null || colPoly.IsEmpty || visit == null) return;
            if (_axisService == null) return;
            var gf = _ntsDrawFactory;
            if (gf == null) return;
            double floorLevelCm = (_model.BuildingBaseKotu + floor.ElevationM) * 100.0;
            var colEnv = colPoly.EnvelopeInternal;

            void VisitBeam(BeamInfo beam)
            {
                if (beam == null) return;
                bool isWall = beam.IsWallFlag == 1;
                if (includeWalls != isWall) return;
                if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d p1) ||
                    !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d p2))
                    return;
                double minX = Math.Min(p1.X, p2.X), maxX = Math.Max(p1.X, p2.X);
                double minY = Math.Min(p1.Y, p2.Y), maxY = Math.Max(p1.Y, p2.Y);
                // Genişlik payı (~yarım kiriş + 2 cm mesafe toleransı)
                double pad = Math.Max(beam.WidthCm * 0.5 + 2.0, 25.0);
                if (maxX < colEnv.MinX - pad || minX > colEnv.MaxX + pad
                    || maxY < colEnv.MinY - pad || minY > colEnv.MaxY + pad)
                    return;
                Polygon poly;
                try { poly = BuildBeamSegmentPolygon(p1, p2, beam, gf); }
                catch { return; }
                if (poly == null || poly.IsEmpty) return;
                bool hitCol = false;
                try { hitCol = poly.Intersects(colPoly) || poly.Distance(colPoly) < 2.0; }
                catch { hitCol = false; }
                if (!hitCol) return;
                // Eğimli kapama perdesi: kolon hizasındaki üst kot, alt kenar düz.
                double zu = floorLevelCm + PerdeUstKotRelCmAt(beam, new Point2d((colEnv.MinX + colEnv.MaxX) * 0.5, (colEnv.MinY + colEnv.MaxY) * 0.5));
                double h = beam.HeightCm > 0 ? beam.HeightCm : (isWall ? 280.0 : 30.0);
                visit(beam, poly, floorLevelCm + PerdeAltKotRelCm(beam, h), zu);
            }

            foreach (var beam in GetRawBeamsOnFloor(floor.FloorNo))
                VisitBeam(beam);

            // Mantar fiktif kirişler: kolon düşeyde normal kiriş formatında (çizim filtresi yok).
            if (_model?.MushroomBeams != null && !includeWalls)
            {
                foreach (var mb in _model.MushroomBeams)
                {
                    if (mb == null) continue;
                    if (GetBeamFloorNo(mb.BeamId) != floor.FloorNo) continue;
                    VisitBeam(mb);
                }
            }
        }

        private void CollectKenarKirisOrPerdeSpans(
            FloorInfo floor,
            Geometry colPoly,
            AffineTransformation rot,
            double sectionY,
            double wallHalf,
            List<(double x0, double x1, double zb, double zt)> dest,
            bool walls)
        {
            if (rot == null || dest == null) return;
            Geometry colR;
            try { colR = rot.Transform(colPoly); }
            catch { colR = colPoly; }
            if (colR == null || colR.IsEmpty) return;
            var ce = colR.EnvelopeInternal;
            ForEachKolonBagliKiris(floor, colPoly, includeWalls: walls, (beam, poly, zb, zt) =>
            {
                Geometry rg;
                try { rg = rot.Transform(poly); }
                catch { return; }
                if (rg == null || rg.IsEmpty) return;
                // Enine kiriş: kesit kaçırırsa envelope ile boyuna kiriş gibi çizilmesin.
                if (!TrySectionCutKolonX(rg, sectionY, wallHalf, out double x0, out double x1))
                    return;
                if (x1 - x0 < 2.0) return;
                if (x0 >= ce.MinX - KenarKirisMinUzantiCm && x1 <= ce.MaxX + KenarKirisMinUzantiCm)
                    return;
                if (!BeamAxisAlongElevX(beam, rot))
                    return;
                dest.Add((x0, x1, zb, zt));
            });
        }
    }
}
