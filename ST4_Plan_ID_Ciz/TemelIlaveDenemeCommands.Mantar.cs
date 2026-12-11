using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Utilities;

namespace ST4PlanIdCiz
{
    public sealed partial class TemelIlaveDenemeCommands
    {
        /// <summary>
        /// Mantar döşeme ilave kademeleri (lejant renkleri): proje çapları ana aralıkta ve yarı aralıkta, alan sırasıyla;
        /// en büyük ihtiyaç karşılanmıyorsa daha büyük standart çaplar eklenir.
        /// </summary>
        private static List<DonatiAdim> MantarAdimlar(MantarIlaveAyar ayar, bool ust, double enBuyukIhtiyac)
        {
            int s = ayar.IlaveAralik(ust);
            if (s < 5) s = 20;
            var araliklar = new List<int> { s };
            if (s % 2 == 0 && s / 2 >= 8) araliklar.Add(s / 2);
            else if (s > 10) araliklar.Add(10);
            var caplar = new SortedSet<int>(ayar.Caplar != null && ayar.Caplar.Count > 0 ? ayar.Caplar : new List<int> { 10, 12 });
            double Tepe() => GprRadyeAyir.AlanCm2Pm(caplar.Max, araliklar.Min());
            foreach (int cap in new[] { 14, 16, 18, 20, 22, 25 })
            {
                if (Tepe() + 1e-6 >= enBuyukIhtiyac) break;
                if (cap > caplar.Max) caplar.Add(cap);
            }
            var ham = new List<int[]>();
            // Yarı aralık yalnız ana aralıktaki en büyük çapın yetmediği yerde kullanılır (ø16/20 varken ø10/10 kademesi açılmaz).
            double tamTepe = GprRadyeAyir.AlanCm2Pm(caplar.Max, s);
            foreach (int cap in caplar)
                foreach (int ar in araliklar)
                    if (ar == s || GprRadyeAyir.AlanCm2Pm(cap, ar) > tamTepe + 0.30) ham.Add(new[] { cap, ar });
            // Aynı alanı veren iki seçenekten seyrek aralıklı (büyük çap) olan önce gelir.
            ham.Sort((a, b) =>
            {
                int c = GprRadyeAyir.AlanCm2Pm(a[0], a[1]).CompareTo(GprRadyeAyir.AlanCm2Pm(b[0], b[1]));
                return c != 0 ? c : b[1].CompareTo(a[1]);
            });
            var liste = new List<DonatiAdim>();
            foreach (int[] p in ham)
            {
                double alan = GprRadyeAyir.AlanCm2Pm(p[0], p[1]);
                if (liste.Count > 0 && alan <= liste[liste.Count - 1].Alan + 0.30) continue; // çok yakın kademe lejantı kalabalıklaştırır
                liste.Add(new DonatiAdim
                {
                    Alan = alan, AralikCm = p[1], CapMm = p[0],
                    Renk = BantRenk[Math.Min(liste.Count, BantRenk.Length - 1)],
                    Yazi = "ø" + p[0] + "/" + p[1]
                });
                if (alan + 1e-6 >= enBuyukIhtiyac) break;
            }
            return liste;
        }

        /// <summary>Hesap raporu: yüzün kademe lejantı, son çizilen zarf kutuları (model koordinatı) ve düğüm kontrolü.</summary>
        private static void MantarRaporYuzEkle(PlanIdDrawingManager.MantarIsiIs job, bool ust, double ana, List<DonatiAdim> adimlar, MantarIlaveAyar ayar)
        {
            var y = new MantarRaporYuz
            {
                Yuz = job.Yuz, Ana = ana,
                AnaYazi = "ø" + (ust ? ayar.UstCapMm : ayar.AltCapMm) + "/" + (ust ? ayar.UstAralikCm : ayar.AltAralikCm),
                KontrolDugum = _sonKontrolDugum, KontrolEksik = _sonKontrolEksik
            };
            foreach (DonatiAdim a in adimlar) y.Adimlar.Add(new MantarRaporAdim { Yazi = a.Yazi, Alan = a.Alan, Renk = a.Renk });
            double ox = job.OffsetX, oy = job.OffsetY;
            foreach (KutuKayit k in _sonKutular ?? new List<KutuKayit>())
            {
                var rk = new MantarRaporKutu
                {
                    Yazi = k.Yazi, Alan = YaziAlani(k.Yazi),
                    Yetmez = (k.Yazi ?? "").IndexOf("yetmez", StringComparison.OrdinalIgnoreCase) >= 0,
                    X0 = k.X0 - ox, Y0 = k.Y0 - oy, X1 = k.X1 - ox, Y1 = k.Y1 - oy
                };
                if (k.Halkalar != null)
                {
                    foreach (Coordinate[] h in k.Halkalar)
                        if (h != null && h.Length >= 3) rk.Halkalar.Add(h.Select(c => new Coordinate(c.X - ox, c.Y - oy)).ToArray());
                }
                if (rk.Halkalar.Count == 0)
                    rk.Halkalar.Add(new[]
                    {
                        new Coordinate(rk.X0, rk.Y0), new Coordinate(rk.X1, rk.Y0), new Coordinate(rk.X1, rk.Y1), new Coordinate(rk.X0, rk.Y1), new Coordinate(rk.X0, rk.Y0)
                    });
                y.Kutular.Add(rk);
            }
            job.Rapor.Yuzler.Add(y);
        }

        /// <summary>
        /// MANTARDOSEME ısı kopyaları: RADYEILAVEZARF ile aynı çizim (kademe konturları saydam dolgu, renkli lejant, zarf kutuları
        /// + ø yazısı). Düğüm As'ı plak sonlu eleman + GPR kaynaklıdır; temel yerine plak sınırı kullanılır. Zarf kutularına
        /// Yardımcı RADYEILAVE'nin mantar kipini tanıması için XData yazılır.
        /// </summary>
        internal static void MantarIsiCiz(Database db, Editor ed, List<PlanIdDrawingManager.MantarIsiIs> isler, MantarIlaveAyar ayar)
        {
            const string komut = "MANTARDOSEME";
            double oncekiPaspay = TemelPaspayCm, oncekiYazi = YaziCarpani;
            bool oncekiAkilli = AkilliZarf;
            bool oncekiYeni = GuvenlikYeniKutuAcik;
            GuvenlikYeniKutuAcik = true;
            AkilliZarf = ayar.AkilliZarf;
            bool oncekiSonKirp = SonKirpim;
            SonKirpim = true;
            TemelPaspayCm = Math.Max(0.0, ayar.PaspayiCm);
            try
            {
                foreach (PlanIdDrawingManager.MantarIsiIs job in isler)
                {
                    if (job?.Dugum == null || job.Dugum.Count == 0) continue;
                    bool ust = job.Yuz >= 2, yatay = job.Yuz % 2 == 0;
                    double ana = ust ? GprRadyeAyir.AlanCm2Pm(ayar.UstCapMm, ayar.UstAralikCm) : GprRadyeAyir.AlanCm2Pm(ayar.AltCapMm, ayar.AltAralikCm);
                    Func<GprRadyeDugumAs, double> deger;
                    switch (job.Yuz)
                    {
                        case 0: deger = n => n.AsXAlt; break;
                        case 1: deger = n => n.AsYAlt; break;
                        case 2: deger = n => n.AsXUst; break;
                        default: deger = n => n.AsYUst; break;
                    }
                    double tepe = job.Dugum.Max(deger) - ana;
                    if (tepe <= 1e-6) continue;
                    var face = new Face(PlanIdDrawingManager.MantarIsiYuzAd[job.Yuz],
                        yatay ? "TEMEL ILAVE X (BEYKENT)" : "TEMEL ILAVE Y (BEYKENT)", (short)(yatay ? 1 : 5),
                        "ø" + (ust ? ayar.UstCapMm : ayar.AltCapMm) + "/" + (ust ? ayar.UstAralikCm : ayar.AltAralikCm), ana, deger);
                    List<DonatiAdim> adimlar = MantarAdimlar(ayar, ust, tepe);
                    if (adimlar.Count == 0) continue;

                    Geometry sinir = null;
                    if (job.Sinir != null && !job.Sinir.IsEmpty)
                        sinir = AffineTransformation.TranslationInstance(job.OffsetX, job.OffsetY).Transform(job.Sinir);
                    var copy = new PlanIdDrawingManager.TemelPlanCopyLayout
                    {
                        OffsetX = job.OffsetX, OffsetY = job.OffsetY, TemelGeom = sinir, Envelope = sinir?.EnvelopeInternal,
                        LejantX = job.LejantX, LejantY = job.LejantY, LejantVar = !double.IsNaN(job.LejantX) && !double.IsNaN(job.LejantY)
                    };

                    var once = new HashSet<ObjectId>(ModelKimlikleri(db));
                    var isaretler = new List<Isaret>();
                    ed?.WriteMessage("\n{0}: {1} {2} isi haritasi (tepe ilave {3:0.00} cm2/m):", komut, job.KatAdi, face.Ad, tepe);
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var bt = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        var btr = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                        EnsureLayer(tr, db, face.Katman, face.Renk);
                        CizBantlar(tr, btr, copy, job.Ag, job.Dugum, face, adimlar, ed, isaretler);
                        tr.Commit();
                    }
                    _sonKutular = null;
                    CizYonKutulari(db, isaretler, 0.0, ed, komut);
                    if (job.Rapor != null)
                    {
                        try { MantarRaporYuzEkle(job, ust, ana, adimlar, ayar); }
                        catch (Exception ex) { ed?.WriteMessage("\n{0}: rapor verisi alinamadi: {1}", komut, ex.Message); }
                    }
                    _sonKutular = null;

                    // Zarf kutuları: Yardımcı RADYEILAVE mantar kipi (üst/alt, plak kalınlığı, paspayı).
                    using (var tr = db.TransactionManager.StartTransaction())
                    {
                        var rat = (RegAppTable)tr.GetObject(db.RegAppTableId, OpenMode.ForRead);
                        if (!rat.Has(PlanIdDrawingManager.MantarIlaveRegApp))
                        {
                            rat.UpgradeOpen();
                            var rec = new RegAppTableRecord { Name = PlanIdDrawingManager.MantarIlaveRegApp };
                            rat.Add(rec);
                            tr.AddNewlyCreatedDBObject(rec, true);
                        }
                        string kx = KutuKatman(true), ky = KutuKatman(false);
                        int etiket = 0;
                        foreach (ObjectId id in ModelKimlikleri(db))
                        {
                            if (once.Contains(id)) continue;
                            if (!(tr.GetObject(id, OpenMode.ForRead) is Polyline pl) || !pl.Closed) continue;
                            if (!string.Equals(pl.Layer, kx, StringComparison.OrdinalIgnoreCase) && !string.Equals(pl.Layer, ky, StringComparison.OrdinalIgnoreCase)) continue;
                            pl.UpgradeOpen();
                            pl.XData = new ResultBuffer(
                                new TypedValue((int)DxfCode.ExtendedDataRegAppName, PlanIdDrawingManager.MantarIlaveRegApp),
                                new TypedValue((int)DxfCode.ExtendedDataInteger16, (short)(ust ? 1 : 0)),
                                new TypedValue((int)DxfCode.ExtendedDataReal, job.KalinlikCm > 1.0 ? job.KalinlikCm : 20.0),
                                new TypedValue((int)DxfCode.ExtendedDataReal, ayar.PaspayiCm));
                            etiket++;
                        }
                        tr.Commit();
                        ed?.WriteMessage("\n{0}: {1} {2} - {3} zarf kutusu.", komut, job.KatAdi, face.Ad, etiket);
                    }
                }
            }
            finally
            {
                TemelPaspayCm = oncekiPaspay;
                YaziCarpani = oncekiYazi;
                AkilliZarf = oncekiAkilli;
                GuvenlikYeniKutuAcik = oncekiYeni;
                SonKirpim = oncekiSonKirp;
            }
        }
    }
}
