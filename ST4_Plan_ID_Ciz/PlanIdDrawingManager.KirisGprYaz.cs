using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KIRISACILIMLARI: açılımda çizilen boyuna donatı KMX/GPR'dekinden farklıysa (gövde çap tahvili,
    /// etriye koluna göre montaj/düz adedi, tek başına konsolda ilavelerin montaja/düze katılması)
    /// GPR kiriş betonarme tablosu çizime göre güncellenir.
    /// </summary>
    public sealed partial class PlanIdDrawingManager
    {
        private Dictionary<BeamInfo, KirisAcilimMontajBilgi> _kirisGprOrj;
        private Dictionary<BeamInfo, KirisAcilimMontajBilgi> _kirisGprSon;
        private Dictionary<BeamInfo, int> _kirisGprKat;
        private Dictionary<BeamInfo, (int adet, int cap)> _kirisGprKonsolMon;
        private Dictionary<BeamInfo, (int adet, int cap)> _kirisGprKonsolDuz;
        private HashSet<(BeamInfo beam, string etiket)> _kirisGprTuketilen;
        private string _kirisGprYol;

        /// <summary>KMX okunduktan sonra (orj) ve kesit kuralları uygulandıktan sonra (son) çağrılır.</summary>
        private void KirisGprBaslat(string st4Path,
            Dictionary<BeamInfo, KirisAcilimMontajBilgi> orj, Dictionary<BeamInfo, KirisAcilimMontajBilgi> son)
        {
            _kirisGprOrj = null;
            _kirisGprKat = null;
            if (orj == null || son == null || _surekliTemelAcilim || _kirisManuel != null) return;
            _kirisGprYol = ResolveGprPathNextToSt4(st4Path);
            if (string.IsNullOrEmpty(_kirisGprYol)) return;
            _kirisGprOrj = orj;
            _kirisGprSon = son;
            _kirisGprKat = new Dictionary<BeamInfo, int>();
            _kirisGprKonsolMon = new Dictionary<BeamInfo, (int, int)>();
            _kirisGprKonsolDuz = new Dictionary<BeamInfo, (int, int)>();
            _kirisGprTuketilen = new HashSet<(BeamInfo, string)>();
        }

        private void KirisGprZincir(FloorInfo floor, List<KirisAcilimSpan> chain)
        {
            if (_kirisGprKat == null || chain == null || _model?.Floors == null) return;
            int fi = _model.Floors.IndexOf(floor);
            if (fi < 0) return;
            foreach (var s in chain)
                if (s?.Beam != null && !_kirisGprKat.ContainsKey(s.Beam)) _kirisGprKat[s.Beam] = fi;
        }

        /// <summary>Tek başına konsol: üst (montaj) ya da alt (düz) donatı ilavelerle birleşti; ilaveler çizilmez.</summary>
        private void KirisGprKonsol(bool ust, BeamInfo beam, int adet, int cap,
            BeamInfo solBeam, bool solBas, BeamInfo sagBeam, bool sagBas)
        {
            if (_kirisGprKat == null || beam == null || adet <= 0 || cap <= 0) return;
            (ust ? _kirisGprKonsolMon : _kirisGprKonsolDuz)[beam] = (adet, cap);
            string yuz = ust ? "ust" : "alt";
            if (solBeam != null) _kirisGprTuketilen.Add((solBeam, (solBas ? "sol" : "sag") + yuz));
            if (sagBeam != null) _kirisGprTuketilen.Add((sagBeam, (sagBas ? "sol" : "sag") + yuz));
        }

        /// <summary>Çizilen kirişlerin GPR'den farkı (yazmadan).</summary>
        internal List<GprKolonDonatiYazici.KirisDegisiklik> KirisGprDegisiklikleri(out string yol)
        {
            yol = _kirisGprYol;
            var sonuc = new List<GprKolonDonatiYazici.KirisDegisiklik>();
            var kat = _kirisGprKat;
            _kirisGprKat = null;
            if (kat == null || _kirisGprOrj == null || _kirisGprSon == null || _model?.Floors == null) return sonuc;
            foreach (var kv in kat.OrderBy(k => k.Value).ThenBy(k => GetBeamNumero(k.Key.BeamId)))
            {
                var beam = kv.Key;
                if (!_kirisGprOrj.TryGetValue(beam, out var o) || !_kirisGprSon.TryGetValue(beam, out var s)) continue;
                var eski = new Dictionary<string, (int adet, int cap)>
                {
                    ["mon"] = (o.Adet, o.Cap), ["duz"] = (o.DuzAdet, o.DuzCap), ["gov"] = (o.GovdeAdet, o.GovdeCap),
                    ["solust"] = (o.SolUstAdet, o.SolUstCap), ["sagust"] = (o.SagUstAdet, o.SagUstCap),
                    ["solalt"] = (o.SolAltAdet, o.SolAltCap), ["sagalt"] = (o.SagAltAdet, o.SagAltCap)
                };
                var yeni = new Dictionary<string, (int adet, int cap)>
                {
                    ["mon"] = _kirisGprKonsolMon.TryGetValue(beam, out var km) ? km : (s.Adet, s.Cap),
                    ["duz"] = _kirisGprKonsolDuz.TryGetValue(beam, out var kd) ? kd : (s.DuzAdet, s.DuzCap),
                    ["gov"] = (s.GovdeAdet, s.GovdeCap),
                    ["solust"] = (s.SolUstAdet, s.SolUstCap), ["sagust"] = (s.SagUstAdet, s.SagUstCap),
                    ["solalt"] = (s.SolAltAdet, s.SolAltCap), ["sagalt"] = (s.SagAltAdet, s.SagAltCap)
                };
                foreach (string t in new[] { "solust", "sagust", "solalt", "sagalt" })
                    if (_kirisGprTuketilen.Contains((beam, t))) yeni[t] = (0, 0);

                var d = new GprKolonDonatiYazici.KirisDegisiklik();
                foreach (var y in yeni)
                {
                    var e = eski[y.Key];
                    bool eVar = e.adet > 0 && e.cap > 0, yVar = y.Value.adet > 0 && y.Value.cap > 0;
                    if (!eVar && !yVar) continue;
                    if (eVar && yVar && e.adet == y.Value.adet && e.cap == y.Value.cap) continue;
                    d.Eski[y.Key] = e;
                    d.Yeni[y.Key] = yVar ? y.Value : (0, 0);
                }
                if (d.Yeni.Count == 0) continue;
                int no = GetBeamNumero(beam.BeamId);
                d.Anahtarlar = KolonDonatiTableDrawer.GprKirisAnahtarlari(_model.Floors, kv.Value, no);
                d.Etiket = d.Anahtarlar.Count > 0 ? d.Anahtarlar[0] : "K" + no.ToString(CultureInfo.InvariantCulture);
                sonuc.Add(d);
            }
            return sonuc;
        }

        /// <summary>KIRISACILIMLARI çizimi işlendikten sonra: farklı kirişleri listeler, onay alır, GPR'yi yazar.</summary>
        public void KirisGprGuncelle(Editor ed)
        {
            var kiris = KirisGprDegisiklikleri(out string yol);
            if (kiris.Count == 0 && string.IsNullOrEmpty(yol)) return;
            GprDegisiklikUygula(ed, yol, null, kiris);
        }
    }
}
