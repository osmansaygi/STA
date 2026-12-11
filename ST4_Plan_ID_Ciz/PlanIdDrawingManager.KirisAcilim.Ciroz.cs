using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// KIRISACILIMLARI gövde çirozu (form seçeneği, kontrol mühendisi notu / TBDY 7.4.1.1c): yüksekliği ≥ 60 cm ve
    /// gövde donatısı olan kirişlerde iki yüzdeki gövde çubuklarını bağlayan yatay çiroz. Çiroz sıraları arası düşeyde
    /// en az <c>_kirisCirozDuseyMinCm</c>; daha sık gövde sıraları atlanır (3 sıra/12,5 cm → yalnız orta sıra).
    /// Kiriş boyunca <c>_kirisCirozBoyunaCm</c> aralıkla. Çap etriye çapı; bir uç 135°, öbürü 90° kanca (TBDY 7.2.8).
    /// Metraj yalnız görünüşteki adetli <c>sıra x adet ø L=</c> etiketinden alınır; kesitteki açılım etriye açılımı gibi adetsiz "ø L=" yazar (kullanıcı isteği).
    /// </summary>
    public sealed partial class PlanIdDrawingManager
    {
        private const double KirisCirozMinYukseklikCm = 60.0;

        /// <summary>
        /// Çirozlanacak gövde sırası indeksleri (üstten 0). Yalnız iki yüzde çubuğu olan sıralar (adet/2) sayılır;
        /// sıra aralığı kesitteki gövde yerleşimiyle aynıdır (kullanıcı kuralı 08.12.2026): tek sayıda sıra → ortadaki bir sıra;
        /// çift sayıda sıra → simetrik iki sıra: ortaya en yakın, arası ≥ düşey en az aralık olan çift; hiçbiri tutmazsa en dış çift.
        /// </summary>
        private static List<int> KirisCirozSiralari(int govdeAdet, double h, double cover, double duseyMinCm)
        {
            var sonuc = new List<int>();
            int k = govdeAdet / 2;
            if (k <= 0 || h <= 2 * cover) return sonuc;
            if (k % 2 == 1) { sonuc.Add((k - 1) / 2); return sonuc; }
            double a = (h - 2 * cover) / ((govdeAdet + 1) / 2 + 1);
            int secilen = 0;
            for (int j = k / 2 - 1; j >= 0; j--)
                if ((k - 1 - 2 * j) * a >= duseyMinCm - 1e-6) { secilen = j; break; }
            sonuc.Add(secilen);
            sonuc.Add(k - 1 - secilen);
            return sonuc;
        }

        /// <summary>Net boy boyunca (uçlardan 5 cm) aralık en çok s olacak çiroz adedi.</summary>
        private static int KirisCirozBoyunaAdet(double lnCm, double aralikCm)
        {
            if (aralikCm <= 0) return 0;
            double l = lnCm - 10.0;
            if (l <= 0) return 1;
            return (int)Math.Ceiling(l / aralikCm - 1e-9) + 1;
        }

        /// <summary>Gövde: etriye dış genişliği (b − 2·paspayı); kancalar 135° max(10 cm, 10φ), 90° 12φ.</summary>
        private static double KirisCirozBoyCm(double b, double paspayiCm, int capMm, out double govde, out double kanca90, out double kanca135)
        {
            govde = Math.Max(4.0, Math.Round(b - 2.0 * paspayiCm));
            kanca90 = CirozAcilimHook90Cm(capMm);
            kanca135 = Math.Max(10.0, EtriyeAcilimKancaCm(capMm));
            return Math.Round(govde + kanca90 + kanca135);
        }

        private static string KirisCirozEtiketMetni(int sira, int adet, int capMm, double aralikCm, double boyCm)
        {
            return (sira > 1 ? sira.ToString(CultureInfo.InvariantCulture) + "x" : "")
                + string.Format(CultureInfo.InvariantCulture, "{0}ø{1}/{2:0.##} L={3:0} ÇİROZ", adet, capMm, aralikCm, boyCm);
        }

        /// <summary>Görünüş: etriye etiketinin altına açıklık başına adetli çiroz etiketi (metraj bu satırdan).</summary>
        private void KirisAcilimCirozEtiketi(
            Transaction tr, BlockTableRecord ms, Database db, List<KirisAcilimSpan> chain, int i0, int i1,
            double x0, double net0, double net1, Dictionary<BeamInfo, KirisAcilimMontajBilgi> donati, int etriyeCap, double yaziY)
        {
            if (tr == null || db == null || chain == null || donati == null) return;
            int a = i0;
            while (a <= i1)
            {
                var beam = chain[a].Beam;
                donati.TryGetValue(beam, out var m);
                int b = a;
                while (b + 1 <= i1 && donati.TryGetValue(chain[b + 1].Beam, out var mn)
                    && Math.Abs(chain[b + 1].Beam.WidthCm - beam.WidthCm) < 0.01 && Math.Abs(chain[b + 1].Beam.HeightCm - beam.HeightCm) < 0.01
                    && mn.GovdeAdet == m.GovdeAdet && mn.GovdeCap == m.GovdeCap)
                    b++;
                double lo = a == i0 ? net0 : Math.Max(net0, chain[a].X0);
                double hi = b == i1 ? net1 : Math.Min(net1, chain[b].X1);
                a = b + 1;
                if (beam.HeightCm < KirisCirozMinYukseklikCm - 1e-6 || m.GovdeAdet < 2 || m.GovdeCap <= 0 || hi - lo <= 10.0) continue;
                int cap = m.EtriyeCap > 0 ? m.EtriyeCap : etriyeCap;
                if (cap <= 0) continue;
                int sira = KirisCirozSiralari(m.GovdeAdet, beam.HeightCm, _kirisPaspayiCm + 1, _kirisCirozDuseyMinCm).Count;
                int adet = KirisCirozBoyunaAdet(hi - lo, _kirisCirozBoyunaCm);
                if (sira <= 0 || adet <= 0) continue;
                double boy = KirisCirozBoyCm(beam.WidthCm, _kirisPaspayiCm, cap, out _, out _, out _);
                DrawBeamLabel(tr, ms, db, new Point3d(x0 + 0.5 * (lo + hi), yaziY, 0),
                    KirisCirozEtiketMetni(sira, adet, cap, _kirisCirozBoyunaCm, boy), 5.0, 0.0, KirisAcilimDonatiYaziLayer, useMiddleCenter: true);
                KirisAcilimYaziKutusuKenar(tr, yaziY + 5.0, ustKenar: true);
            }
        }

        /// <summary>
        /// Kesit: seçilen gövde sıralarında iki yüz çubuğunu saran yatay çiroz ve etriye açılımının altında çiroz açılımı
        /// (gövde + kanca boyları, etriye gibi adetsiz ø L=). Dönüş: açılımın alt kotu.
        /// </summary>
        private double KirisKesitCirozCiz(Transaction tr, BlockTableRecord ms, Database db,
            double x, double y, double w, double h, KirisKesitSira govde, int etriyeCap, double cover, double acilimAlt)
        {
            if (!_kirisCirozEkle || _surekliTemelAcilim || govde == null || etriyeCap <= 0
                || h < KirisCirozMinYukseklikCm - 1e-6 || govde.Adet < 2) return acilimAlt;
            var siralar = KirisCirozSiralari(govde.Adet, h, cover, _kirisCirozDuseyMinCm);
            if (siralar.Count == 0) return acilimAlt;
            var pts = KirisKesitCubukMerkezleri(w, h, govde.Adet, "gov", govde.Derinlik, cover);
            EnsurePlanLayer(tr, db, LayerCirozBeykent, 140, LineWeight.LineWeight020, useDashed: false);
            double boy = KirisCirozBoyCm(w, _kirisPaspayiCm, etriyeCap, out double govdeBoy, out double k90, out double k135);
            // Kolon kesiti gibi: etriyenin (r=1) 0,5 cm dışından sarar, kesitte kollar kısa (90° 4, 135° 6 cm) — çizim karışmasın.
            const double rad = 1.0 + KolonKesitCirozOfsetCm;
            const double kesitK90 = 4.0, kesitK135 = 6.0;
            for (int i = 0; i < siralar.Count; i++)
            {
                int r = siralar[i];
                if (2 * r + 1 >= pts.Count) continue;
                Point2d sol = pts[2 * r], sag = pts[2 * r + 1];
                DrawKolonKesitCirozCHorizontal(tr, ms, x + sol.X, x + sag.X, y + sol.Y, rad, kesitK90, kesitK135,
                    bottomLeg: false, hook135OnRight: i % 2 == 0);
            }
            const double radAc = 1.0;
            // Açılım: etriye açılımının altında, kesit eksenine ortalı.
            double xL = x + 0.5 * (w - govdeBoy), xR = xL + govdeBoy;
            double yTag = acilimAlt - 8.0;
            double by = yTag - 16.0;
            DrawKolonKesitCirozCHorizontal(tr, ms, xL, xR, by, radAc, k90, k135, bottomLeg: false, hook135OnRight: false);
            void Yazi(double xx, double yy, string s, double rot = 0.0)
                => DrawBeamLabel(tr, ms, db, new Point3d(xx, yy, 0), s, 5.0, rot, KirisAcilimDonatiYaziLayer, useMiddleCenter: true);
            Yazi(0.5 * (xL + xR), yTag, "ø" + etriyeCap.ToString(CultureInfo.InvariantCulture)
                + " L=" + boy.ToString("0", CultureInfo.InvariantCulture) + " ÇİROZ");
            Yazi(0.5 * (xL + xR), by + radAc + 4.5, govdeBoy.ToString("0", CultureInfo.InvariantCulture));
            Yazi(xR + radAc + 4.5, by - 0.5 * k90, k90.ToString("0", CultureInfo.InvariantCulture), Math.PI / 2.0);
            Yazi(xL - radAc - 6.0, by - 0.5 * k135 * Math.Cos(Math.PI / 4.0), k135.ToString("0", CultureInfo.InvariantCulture));
            return Math.Min(by - k90, by - k135) - 6.0;
        }
    }
}
