using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;
using Autodesk.AutoCAD.Geometry;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>Şerit dışında kalan sonlu eleman ihtiyaç işaretleri (yazdırılmaz).</summary>
        internal const string LayerMantarIlaveFea = "MANTAR ILAVE FEA (BEYKENT)";

        /// <summary>Bir katın plak çözümü, model koordinatında (cm) örneklenebilir As alanı (cm²/m).</summary>
        internal sealed class MantarFeaAlan
        {
            public double[] X, Y, AsxAlt, AsyAlt, AsxUst, AsyUst;
            public bool[] Aktif;
            /// <summary>Düğümdeki plak kalınlığı (cm).</summary>
            public double[] Kal;
            public int[][] El;
            public double[][] Kutu; // eleman sınır kutusu: x0, y0, x1, y1
            /// <summary>Malzeme (kg/cm²): minimum donatı için.</summary>
            public double Fck = 300, Fyk = 4200;
            public string Ozet;
            public MantarRaporFea Rapor;

            private static bool Ucgen(double px, double py, double ax, double ay, double bx, double by, double cx, double cy, out double la, out double lb, out double lc)
            {
                la = lb = lc = 0;
                double d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                if (Math.Abs(d) < 1e-9) return false;
                la = ((by - cy) * (px - cx) + (cx - bx) * (py - cy)) / d;
                lb = ((cy - ay) * (px - cx) + (ax - cx) * (py - cy)) / d;
                lc = 1 - la - lb;
                const double t = -1e-6;
                return la >= t && lb >= t && lc >= t;
            }

            /// <summary>Noktadaki As değerleri (eleman içinde doğrusal ara değer); ağ dışındaysa false.</summary>
            public bool Ornekle(double x, double y, out double xAlt, out double yAlt, out double xUst, out double yUst)
            {
                xAlt = yAlt = xUst = yUst = 0;
                for (int e = 0; e < El.Length; e++)
                {
                    double[] k = Kutu[e];
                    if (x < k[0] || x > k[2] || y < k[1] || y > k[3]) continue;
                    int[] n = El[e];
                    for (int u = 0; u < 2; u++)
                    {
                        int a = n[0], b = n[u == 0 ? 1 : 2], c = n[u == 0 ? 2 : 3];
                        if (!Ucgen(x, y, X[a], Y[a], X[b], Y[b], X[c], Y[c], out double la, out double lb, out double lc)) continue;
                        xAlt = la * AsxAlt[a] + lb * AsxAlt[b] + lc * AsxAlt[c];
                        yAlt = la * AsyAlt[a] + lb * AsyAlt[b] + lc * AsyAlt[c];
                        xUst = la * AsxUst[a] + lb * AsxUst[b] + lc * AsxUst[c];
                        yUst = la * AsyUst[a] + lb * AsyUst[b] + lc * AsyUst[c];
                        return true;
                    }
                }
                return false;
            }
        }

        internal sealed class MantarFeaIsaret
        {
            public double X, Y, Deger;
            public bool Ust, Yatay;
            public int Dugum;
        }

        /// <summary>Poligonun ağırlık merkezine göre atalet momentleri (girdi cm, çıktı m⁴): ixx = ∫y²dA, iyy = ∫x²dA.</summary>
        private static void MantarPoligonAtalet(Polygon pg, out double ixx, out double iyy)
        {
            ixx = iyy = 0;
            Coordinate[] c = pg.ExteriorRing.Coordinates;
            if (c.Length < 4) return;
            double ox = c[0].X, oy = c[0].Y, A = 0, cx = 0, cy = 0, sxx = 0, syy = 0;
            for (int i = 0; i + 1 < c.Length; i++)
            {
                double x0 = (c[i].X - ox) / 100.0, y0 = (c[i].Y - oy) / 100.0, x1 = (c[i + 1].X - ox) / 100.0, y1 = (c[i + 1].Y - oy) / 100.0;
                double k = x0 * y1 - x1 * y0;
                A += k; cx += (x0 + x1) * k; cy += (y0 + y1) * k;
                sxx += (y0 * y0 + y0 * y1 + y1 * y1) * k;
                syy += (x0 * x0 + x0 * x1 + x1 * x1) * k;
            }
            A /= 2.0;
            if (Math.Abs(A) < 1e-9) return;
            cx /= 6.0 * A; cy /= 6.0 * A;
            ixx = Math.Abs(sxx / 12.0 - A * cy * cy);
            iyy = Math.Abs(syy / 12.0 - A * cx * cx);
        }

        /// <summary>
        /// Katın plak ağını (&lt;AD&gt;-K&lt;n&gt;.FEA) okuyup 1,4G+1,6Q için çözer. Kolon/perdeler alt ve (varsa) üst kat
        /// boyunca uzak ucu ankastre çubuk gibi dönme yayı olarak eklenir. Dosya yoksa ya da ağ plana oturmuyorsa null.
        /// </summary>
        internal MantarFeaAlan MantarFeaCoz(FloorInfo floor, MantarIlaveAyar ayar, Geometry kolonPerde, List<string> gunluk)
        {
            var ci = CultureInfo.InvariantCulture;
            try
            {
                if (ayar == null || !ayar.FeaKullan || floor == null) return null;
                string yol = FeaPlakModel.DosyaYolu(ayar.St4Path, floor.FloorNo);
                if (yol == null) { gunluk?.Add("FEA: kat ag dosyasi yok (-K" + floor.FloorNo + ".FEA)"); return null; }
                FeaPlakModel m = FeaPlakModel.Oku(yol, out string hata);
                if (m == null) { gunluk?.Add("FEA: " + hata); return null; }
                int nn = m.Dugumler.Count;

                // Ağ → model koordinatı: x aynı, y işareti kolon/perdeye oturana göre seçilir.
                double ys = -1.0;
                if (kolonPerde != null && !kolonPerde.IsEmpty && m.Mesnet.Count > 0)
                {
                    var gf = kolonPerde.Factory;
                    Geometry tampon = kolonPerde.Buffer(30.0);
                    int Say(double isaret) => m.Mesnet.Count(i => tampon.Contains(gf.CreatePoint(new Coordinate(m.Dugumler[i].X * 100.0, isaret * m.Dugumler[i].Y * 100.0))));
                    int eksi = Say(-1.0), arti = Say(1.0);
                    ys = arti > eksi ? 1.0 : -1.0;
                    int uyan = Math.Max(eksi, arti);
                    if (uyan < 0.5 * m.Mesnet.Count)
                    {
                        gunluk?.Add(string.Format(ci, "FEA: ag plana oturmuyor (mesnet {0}/{1}); kullanilmadi", uyan, m.Mesnet.Count));
                        return null;
                    }
                }
                var alan = new MantarFeaAlan { X = new double[nn], Y = new double[nn], Fck = m.Fck, Fyk = m.Fyk };
                for (int i = 0; i < nn; i++) { alan.X[i] = m.Dugumler[i].X * 100.0; alan.Y[i] = ys * m.Dugumler[i].Y * 100.0; }

                // Kat yüksekliği ve üst kat.
                double h = 3.0;
                bool ustKatVar = false;
                if (_model?.Floors != null)
                {
                    var katlar = _model.Floors.OrderBy(f => f.ElevationM).ToList();
                    int ix = katlar.FindIndex(f => f.FloorNo == floor.FloorNo);
                    if (ix >= 0)
                    {
                        double hh = ix > 0 ? floor.ElevationM - katlar[ix - 1].ElevationM : 0.0;
                        if (hh > 1.5 && hh < 12.0) h = hh;
                        ustKatVar = ix + 1 < katlar.Count;
                    }
                }
                int yayli = 0;
                if (kolonPerde != null && !kolonPerde.IsEmpty)
                {
                    // Her mesnet düğümü, çevresindeki kolon/perde kesit parçasının (komşu mesnet düğümüne yarı mesafe penceresi)
                    // ataletiyle dönme yayı alır: perde boyunca toplam, perdenin zayıf eksen eğilme rijitliğini verir.
                    var gf = kolonPerde.Factory;
                    int[] mes = m.Mesnet.ToArray();
                    foreach (int i in mes)
                    {
                        double enYakin = 200.0;
                        foreach (int j in mes)
                        {
                            if (j == i) continue;
                            double d = Math.Sqrt((alan.X[i] - alan.X[j]) * (alan.X[i] - alan.X[j]) + (alan.Y[i] - alan.Y[j]) * (alan.Y[i] - alan.Y[j]));
                            if (d > 1.0 && d < enYakin) enYakin = d;
                        }
                        double yari = Math.Max(20.0, Math.Min(100.0, enYakin / 2.0));
                        Geometry parca;
                        try { parca = kolonPerde.Intersection(gf.ToGeometry(new Envelope(alan.X[i] - yari, alan.X[i] + yari, alan.Y[i] - yari, alan.Y[i] + yari))); }
                        catch { continue; }
                        if (parca == null || parca.IsEmpty) continue;
                        double ixx = 0, iyy = 0;
                        for (int g = 0; g < parca.NumGeometries; g++)
                        {
                            if (!(parca.GetGeometryN(g) is Polygon pg) || pg.IsEmpty) continue;
                            MantarPoligonAtalet(pg, out double ax, out double ay);
                            ixx += ax; iyy += ay;
                        }
                        if (ixx + iyy <= 0) continue;
                        double kat = (ustKatVar ? 2.0 : 1.0) * 4.0 / h;
                        m.DonmeYayi.Add(new[] { i, kat * iyy, kat * ixx });
                        yayli++;
                    }
                }

                FeaPlakSonuc s = FeaPlakCozucu.Coz(m, out hata, 1.4, 1.6, ayar.PaspayiCm + 2.5);
                if (s == null) { gunluk?.Add("FEA: " + hata); return null; }
                string dokum = Environment.GetEnvironmentVariable("MI_LOG");
                if (!string.IsNullOrEmpty(dokum))
                {
                    try
                    {
                        var sb = new System.Text.StringBuilder("x;y;mesnet;w_mm;Mx;My;Mxy;AsxAlt;AsyAlt;AsxUst;AsyUst\r\n");
                        for (int i = 0; i < nn; i++)
                            if (s.Aktif[i]) sb.AppendLine(string.Format(ci, "{0:0};{1:0};{2};{3:0.00};{4:0.00};{5:0.00};{6:0.00};{7:0.00};{8:0.00};{9:0.00};{10:0.00}",
                                alan.X[i], alan.Y[i], m.Mesnet.Contains(i) ? 1 : 0, s.W[i] * 1000, s.Mx[i], s.My[i], s.Mxy[i], s.AsxAlt[i], s.AsyAlt[i], s.AsxUst[i], s.AsyUst[i]));
                        System.IO.File.WriteAllText(dokum + ".fea" + floor.FloorNo + ".csv", sb.ToString());
                    }
                    catch { }
                }
                alan.AsxAlt = s.AsxAlt; alan.AsyAlt = s.AsyAlt; alan.AsxUst = s.AsxUst; alan.AsyUst = s.AsyUst; alan.Aktif = s.Aktif;
                // Tekil nokta: plağın kolona tek noktadan bağlandığı düğümde sonlu eleman momenti ağ inceldikçe sınırsız büyür
                // (kesit yetmez, As = 999) ve çevresindeki düğümleri de şişirir. Tasarım değeri, tekil düğüm merkezli 1,5 m yarıçaplı
                // bölgede ortalamadır (toplam moment korunur; As momentle dışbükey olduğundan As ortalaması M ortalamasından büyüktür,
                // güvenli taraf). Bölgedeki ortalamayı aşan düğümler ortalamaya indirilir, düşük olanlar olduğu gibi kalır.
                var tekil = new List<string>();
                {
                    const double TekilR = 150.0;
                    var tekilDugum = new List<int>();
                    for (int i = 0; i < nn; i++)
                        if (s.Aktif[i] && (alan.AsxAlt[i] >= 900 || alan.AsyAlt[i] >= 900 || alan.AsxUst[i] >= 900 || alan.AsyUst[i] >= 900)) tekilDugum.Add(i);
                    foreach (int i in tekilDugum)
                    {
                        var bolge = new List<int>();
                        for (int j = 0; j < nn; j++)
                        {
                            if (!s.Aktif[j]) continue;
                            double dx = alan.X[j] - alan.X[i], dy = alan.Y[j] - alan.Y[i];
                            if (dx * dx + dy * dy <= TekilR * TekilR) bolge.Add(j);
                        }
                        var ozet = new List<string>();
                        string[] ad = { "alt X", "alt Y", "üst X", "üst Y" };
                        double[][] diziler = { alan.AsxAlt, alan.AsyAlt, alan.AsxUst, alan.AsyUst };
                        for (int d = 0; d < 4; d++)
                        {
                            double[] dizi = diziler[d];
                            if (dizi[i] < 900) continue;
                            var v = bolge.Where(j => j != i && dizi[j] < 900).Select(j => dizi[j]).ToList();
                            if (v.Count == 0) continue;
                            double ort = v.Average(), enb = v.Max();
                            foreach (int j in bolge) if (dizi[j] > ort) dizi[j] = ort;
                            ozet.Add(string.Format(ci, "{0}: en büyük komşu {1:0.00} → bölge ortalaması {2:0.00} cm²/m ({3} düğüm)", ad[d], enb, ort, v.Count));
                        }
                        if (ozet.Count > 0)
                            tekil.Add(string.Format(ci, "X={0:0.00} m, Y={1:0.00} m — ", alan.X[i] / 100.0, alan.Y[i] / 100.0) + string.Join(", ", ozet));
                    }
                    if (tekil.Count > 0) gunluk?.Add("FEA: tekil dugum " + tekil.Count + " (1,5 m bolge ortalamasi): " + string.Join("; ", tekil));
                }
                alan.El = m.Elemanlar.Select(e => e.N).ToArray();
                alan.Kal = new double[nn];
                foreach (var e in m.Elemanlar) foreach (int n in e.N) alan.Kal[n] = Math.Max(alan.Kal[n], e.KalinlikM * 100.0);
                alan.Kutu = alan.El.Select(n => new[]
                {
                    n.Min(i => alan.X[i]) - 0.5, n.Min(i => alan.Y[i]) - 0.5, n.Max(i => alan.X[i]) + 0.5, n.Max(i => alan.Y[i]) + 0.5
                }).ToArray();
                alan.Ozet = string.Format(ci, "FEA: {0} dugum {1} eleman {2} mesnet, {3} donme yayi (h={4:0.00} m{5}), yuk {6:0.0} t, wmax {7:0.0} mm",
                    nn, m.Elemanlar.Count, m.Mesnet.Count, yayli, h, ustKatVar ? ", ust kat var" : "", s.ToplamYuk, s.W.Max() * 1000.0);
                List<MantarRaporZim> zim = null;
                _zimTani = gunluk;
                try { zim = MantarZimbalamaFe(floor, m, s, alan, kolonPerde); } catch (Exception zx) { gunluk?.Add("FEA: zimbalama hesabi yapilamadi: " + zx.Message); }
                if (zim != null) foreach (var z in zim.Where(q => !q.Birlesik))
                    gunluk?.Add(string.Format(ci, "ZIM {0} {1} D={2:0} d={3:0} up={4:0} Vd={5:0.0} Vq={6:0.0} Mx={7:0.0} My={8:0.0} g={9:0.00} Vpr={10:0.0} {11}",
                        z.Ad, z.Konum, z.D, z.d, z.Up, z.Vd, z.Vdq, z.Mx, z.My, z.Gam, z.Vpr, (z.Yeterli ? "OK" : "GEREKLI") + (z.VKiris > 0.05 ? " kiris=" + z.VKiris.ToString("0.0", ci) : "")));
                if (s.Tepki != null) gunluk?.Add(string.Format(ci, "FEA: tepki toplami {0:0.0} t / yuk {1:0.0} t", m.Mesnet.Sum(i => s.Tepki[i]), s.ToplamYuk));
                alan.Rapor = new MantarRaporFea
                {
                    Dosya = System.IO.Path.GetFileName(yol), Dugum = nn, Eleman = m.Elemanlar.Count, Mesnet = m.Mesnet.Count, DonmeYayi = yayli,
                    KatYuksekligiM = h, UstKatVar = ustKatVar, ToplamYukT = s.ToplamYuk, WmaxMm = s.W.Max() * 1000.0, Fck = m.Fck, Fyk = m.Fyk, Tekil = tekil,
                    Zim = zim ?? new List<MantarRaporZim>()
                };
                gunluk?.Add(alan.Ozet);
                return alan;
            }
            catch (Exception ex)
            {
                gunluk?.Add("FEA: hata " + ex.Message);
                return null;
            }
        }

        /// <summary>
        /// TS500 8.3.1 zımbalama: kolon kesitinden d/2 uzaklıktaki çevre (plak dışına/boşluğa düşen kısmı sayılmaz),
        /// Vd = kolon tepkisi − çevre içindeki yük, γ = 1/(1 + 1,5(ex+ey)/√(ux·uy)), Vpr = γ·fctd·up·d.
        /// Kolon tepkisi ve dengelenmemiş moment plak sonlu eleman çözümünden (1,4G+1,6Q, kolon dönme yayları).
        /// </summary>
        internal static List<string> _zimTani;
        internal static List<string> ZimAtla;
        private List<MantarRaporZim> MantarZimbalamaFe(FloorInfo floor, FeaPlakModel m, FeaPlakSonuc s, MantarFeaAlan alan, Geometry kolonPerde)
        {
            if (ZimAtla == null && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MI_RAPOR"))) ZimAtla = new List<string>();
            var list = new List<MantarRaporZim>();
            if (s.Tepki == null || _model?.Columns == null) return list;
            var gf = _ntsDrawFactory ?? NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory();
            double fctd = 0.35 * Math.Sqrt(Math.Max(1.0, m.Fck / 10.0)) / 1.5 * 100.0; // t/m²
            string kisa = (floor.ShortName ?? "").Trim().TrimEnd('-');
            int nn = m.Dugumler.Count;
            var mes = m.Mesnet.Where(i => i >= 0 && i < nn && s.Aktif[i]).ToList();
            var bitti = new HashSet<int>();
            foreach (ColumnAxisInfo col in _model.Columns)
            {
                if (!bitti.Add(col.ColumnNo)) continue;
                Geometry kp = null;
                Point2d mz = Point2d.Origin; double hw = 0, hh = 0, aci = col.AngleDeg;
                if (col.ColumnType == 3)
                {
                    // Poligon kesitli kolon (L, T, ...): kalıp planıyla aynı konum.
                    if (!_axisService.TryIntersect(col.AxisXId, col.AxisYId, out Point2d dugum)) continue;
                    Vector2d og = Rotate(ComputeColumnOffset(col.OffsetXRaw, col.OffsetYRaw, 20.0, 20.0), col.AngleDeg);
                    Point2d mrk = new Point2d(dugum.X + og.X, dugum.Y + og.Y);
                    if (!TryGetPolygonColumn(ResolvePolygonPositionSectionId(floor.FloorNo, col.ColumnNo), mrk, col.AngleDeg, out Point2d[] pp) || pp == null || pp.Length < 3)
                    { ZimAtla?.Add("S" + kisa + "-" + col.ColumnNo.ToString("00", CultureInfo.InvariantCulture) + " poligon kesit yok"); continue; }
                    var pc = pp.Select(p => new Coordinate(p.X, p.Y)).ToList();
                    pc.Add(pc[0]);
                    kp = gf.CreatePolygon(pc.ToArray());
                    if (!kp.IsValid) kp = kp.Buffer(0);
                    Envelope ev = kp.EnvelopeInternal;
                    hw = ev.Width / 2.0; hh = ev.Height / 2.0; aci = 0;
                    mz = new Point2d(ev.Centre.X, ev.Centre.Y);
                }
                else if (!TryMantarZimKolon(floor, col.ColumnNo, 0, 0, out mz, out hw, out hh, out aci))
                { ZimAtla?.Add("S" + kisa + "-" + col.ColumnNo.ToString("00", CultureInfo.InvariantCulture) + " kolon bu katta yok"); continue; }
                if (kp != null) { }
                else if (col.ColumnType == 2) kp = gf.CreatePoint(new Coordinate(mz.X, mz.Y)).Buffer(hw, 16);
                else
                {
                    var k = new Coordinate[5];
                    double[] sx = { -1, 1, 1, -1 }, sy = { -1, -1, 1, 1 };
                    for (int i = 0; i < 4; i++)
                    {
                        Vector2d v = Rotate(new Vector2d(sx[i] * hw, sy[i] * hh), aci);
                        k[i] = new Coordinate(mz.X + v.X, mz.Y + v.Y);
                    }
                    k[4] = k[0];
                    kp = gf.CreatePolygon(k);
                }
                // Perde (ör. bodrum kapama perdesi) ya da kirişle birleşik kolon: plak yükünü çizgisel mesnet boyunca aktarır,
                // zımbalama kontrolü gerekmez. Kolondan 45–100 cm uzakta mesnet düğümü varsa kolon çizgisel mesnede bağlıdır
                // (35 cm'den kısa bağ çubuğuyla mesnet sayılan düğümler 45 cm içinde kalır).
                Geometry ic45 = kp.Buffer(45.0), dis100 = kp.Buffer(100.0);
                bool birlesik = mes.Any(i =>
                {
                    var p = gf.CreatePoint(new Coordinate(alan.X[i], alan.Y[i]));
                    return dis100.Contains(p) && !ic45.Contains(p);
                });
                // Kolon, kolon/perde birleşiminde kendi alanından belirgin büyük bir parçanın içindeyse perdeye bitişiktir.
                if (!birlesik && kolonPerde != null)
                {
                    double bilesenA = 0;
                    Geometry ic1 = kp.Buffer(-1.0);
                    for (int gi = 0; gi < kolonPerde.NumGeometries; gi++) { Geometry pg = kolonPerde.GetGeometryN(gi); if (pg.Intersects(ic1)) bilesenA += pg.Area; }
                    if (bilesenA > 1.5 * kp.Area) birlesik = true;
                }
                if (birlesik)
                {
                    var halka = mes.Where(i => { var p = gf.CreatePoint(new Coordinate(alan.X[i], alan.Y[i])); return dis100.Contains(p) && !ic45.Contains(p); }).ToList();
                    int perdede = kolonPerde == null ? -1 : halka.Count(i => kolonPerde.Buffer(2.0).Contains(gf.CreatePoint(new Coordinate(alan.X[i], alan.Y[i]))));
                    double bilesen = 0;
                    if (kolonPerde != null) for (int gi = 0; gi < kolonPerde.NumGeometries; gi++) { var pg = kolonPerde.GetGeometryN(gi); if (pg.Intersects(kp.Buffer(-1.0))) bilesen += pg.Area; }
                    Geometry dokunan = null;
                    _zimTani?.Add(string.Format(CultureInfo.InvariantCulture, "BIRLESIK S{0}-{1:00}: halka {2} dugum, perde/kolon icinde {3}; kolon cevresi alan {4:0} / kolon {5:0}",
                        kisa, col.ColumnNo, halka.Count, perdede, bilesen, kp.Area));
                    list.Add(new MantarRaporZim { Ad = "S" + kisa + "-" + col.ColumnNo.ToString("00", CultureInfo.InvariantCulture), KolonNo = col.ColumnNo, Kat = floor.Name, Birlesik = true, Yeterli = true });
                    continue;
                }
                Geometry yakin = kp.Buffer(5.0);
                var dug = mes.Where(i => yakin.Contains(gf.CreatePoint(new Coordinate(alan.X[i], alan.Y[i])))).ToList();
                string adA = "S" + kisa + "-" + col.ColumnNo.ToString("00", CultureInfo.InvariantCulture);
                if (dug.Count == 0) { ZimAtla?.Add(adA + " mesnet dugumu yok"); continue; }
                // Sarkan kirişle kolona aktarılan pay zımbalamaya girmez (kesme kirişte karşılanır).
                double Vkir = s.TepkiKiris != null ? Math.Max(0.0, dug.Sum(i => s.TepkiKiris[i])) : 0.0;
                double Vc = dug.Sum(i => s.Tepki[i]) - Vkir;
                if (Vc <= 0.05) { ZimAtla?.Add(adA + " Vc=" + Vc.ToString("0.00", CultureInfo.InvariantCulture) + " kiris=" + Vkir.ToString("0.00", CultureInfo.InvariantCulture)); continue; }
                double D = dug.Max(i => alan.Kal != null ? alan.Kal[i] : 0.0);
                if (D <= 0) foreach (var e in m.Elemanlar) if (e.N.Any(n => dug.Contains(n))) D = Math.Max(D, e.KalinlikM * 100.0);
                if (D <= 5) continue;
                double d = D - 3.0;
                var bp = new NetTopologySuite.Operation.Buffer.BufferParameters { JoinStyle = NetTopologySuite.Operation.Buffer.JoinStyle.Mitre, MitreLimit = 2.0 };
                Geometry cevre = NetTopologySuite.Operation.Buffer.BufferOp.Buffer(kp, d / 2.0, bp);
                // Çevre uzunluğu: plak ağı içinde kalan kısım (2 cm adım).
                double up = 0, top = 0;
                Coordinate[] cc = ((Polygon)(cevre is Polygon ? cevre : cevre.GetGeometryN(0))).ExteriorRing.Coordinates;
                for (int i = 0; i + 1 < cc.Length; i++)
                {
                    double L = cc[i].Distance(cc[i + 1]);
                    int n = Math.Max(1, (int)Math.Ceiling(L / 2.0));
                    for (int j = 0; j < n; j++)
                    {
                        double t = (j + 0.5) / n;
                        double px = cc[i].X + (cc[i + 1].X - cc[i].X) * t, py = cc[i].Y + (cc[i + 1].Y - cc[i].Y) * t;
                        top += L / n;
                        if (alan.Ornekle(px, py, out _, out _, out _, out _)) up += L / n;
                    }
                }
                if (up < 10.0) { ZimAtla?.Add(adA + " up=" + up.ToString("0", CultureInfo.InvariantCulture)); continue; }
                // Çevre içindeki yük.
                double Vq = 0;
                if (s.ElYuk != null)
                    for (int ei = 0; ei < m.Elemanlar.Count; ei++)
                    {
                        int[] en = m.Elemanlar[ei].N;
                        double cx = en.Average(i => alan.X[i]), cy = en.Average(i => alan.Y[i]);
                        if (!cevre.Contains(gf.CreatePoint(new Coordinate(cx, cy)))) continue;
                        double a2 = 0;
                        for (int a = 0; a < 4; a++) { int b = (a + 1) % 4; a2 += alan.X[en[a]] * alan.Y[en[b]] - alan.X[en[b]] * alan.Y[en[a]]; }
                        Vq += s.ElYuk[ei] * Math.Abs(a2) / 2.0 / 1e4;
                    }
                double Vd = Math.Max(0.0, Vc - Vq);
                double Mx = Math.Abs(dug.Sum(i => s.YayMx[i])), My = Math.Abs(dug.Sum(i => s.YayMy[i]));
                double ux = (2 * hw + d) / 100.0, uy = (2 * hh + d) / 100.0;
                double ex = Vd > 0 ? Mx / Vd : 0, ey = Vd > 0 ? My / Vd : 0;
                double gam = 1.0 / (1.0 + 1.5 * (ex + ey) / Math.Sqrt(ux * uy));
                double Vpr = gam * fctd * (up / 100.0) * (d / 100.0);
                string konum = up >= top - 1.0 ? "iç" : (up >= 0.6 * top ? "kenar" : "köşe");
                list.Add(new MantarRaporZim
                {
                    Ad = "S" + kisa + "-" + col.ColumnNo.ToString("00", CultureInfo.InvariantCulture), KolonNo = col.ColumnNo, Kat = floor.Name,
                    Kaynak = "FE", Konum = konum, D = D, d = d, Up = up, Vd = Vd, Vdq = Vq, Mx = Mx, My = My, Gam = gam, Vpr = Vpr,
                    Fctd = fctd, VKiris = Vkir, Yeterli = Vd <= Vpr
                });
            }
            return list;
        }

        /// <summary>Şerit genişliği boyunca ortalama As (5 enine nokta); ağ dışında kalan noktalar sayılmaz.</summary>
        private static double MantarFeaSeritOrt(IList<MantarFeaAlan> alanlar, double px, double py, double nx, double ny, double bant, bool yatay, bool ust)
        {
            double enb = 0;
            foreach (MantarFeaAlan a in alanlar)
            {
                double top = 0; int n = 0;
                for (int j = -2; j <= 2; j++)
                {
                    double o = j * 0.2 * bant;
                    if (!a.Ornekle(px + nx * o, py + ny * o, out double xa, out double ya, out double xu, out double yu)) continue;
                    top += ust ? (yatay ? xu : yu) : (yatay ? xa : ya);
                    n++;
                }
                if (n > 0) enb = Math.Max(enb, top / n);
            }
            return enb;
        }
    }
}
