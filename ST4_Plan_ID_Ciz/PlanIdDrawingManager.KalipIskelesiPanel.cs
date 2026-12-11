// KALIPISKELESI yan paneli: kat tabloları, malzeme özeti, lejant, 1/20 kesit detayları ve genel notlar.
// Sade çizim ilkesi: az katman, dolu beton, eleman adı yazıyla; ölçüler yalnız hesap aralıkları.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>Panel çizim yardımcısı: yerel (x, y) → çizim; F ölçek çarpanı (detaylarda 2,5 = 1/20). Yazı yükseklikleri mutlak.</summary>
        private sealed class KiCizer
        {
            public Transaction Tr; public BlockTableRecord Btr; public Database Db;
            public readonly List<ObjectId> Ids = new List<ObjectId>();
            public double OX, OY, F = 1.0;
            public double MinX = double.MaxValue, MinY = double.MaxValue, MaxX = double.MinValue, MaxY = double.MinValue;
            private ObjectId _olcuStil = ObjectId.Null;

            public Point3d P(double x, double y)
            {
                double wx = OX + x * F, wy = OY + y * F;
                MinX = Math.Min(MinX, wx); MaxX = Math.Max(MaxX, wx); MinY = Math.Min(MinY, wy); MaxY = Math.Max(MaxY, wy);
                return new Point3d(wx, wy, 0);
            }
            private Point2d P2(double x, double y) { Point3d p = P(x, y); return new Point2d(p.X, p.Y); }

            private ObjectId Ekle(Entity e)
            {
                ObjectId id = AppendEntityReturnId(Tr, Btr, e);
                if (id.IsValid) Ids.Add(id);
                return id;
            }

            public void Cizgi(double x1, double y1, double x2, double y2, string layer)
                => Ekle(new Line(P(x1, y1), P(x2, y2)) { Layer = layer });

            public ObjectId Poli(IList<(double x, double y)> pts, bool kapali, string layer)
            {
                var pl = new Polyline();
                for (int i = 0; i < pts.Count; i++) pl.AddVertexAt(i, P2(pts[i].x, pts[i].y), 0, 0, 0);
                pl.Closed = kapali; pl.Layer = layer;
                return Ekle(pl);
            }

            public ObjectId Kutu(double x, double y, double w, double h, string layer)
                => Poli(new[] { (x, y), (x + w, y), (x + w, y + h), (x, y + h) }, true, layer);

            public void Daire(double x, double y, double rMutlak, string layer)
                => Ekle(new Circle(P(x, y), Vector3d.ZAxis, rMutlak) { Layer = layer });

            /// <summary>hiza: 0 sol, 1 orta, 2 sağ (dikeyde orta).</summary>
            public void Yazi(double x, double y, double h, string metin, string layer, int hiza = 0, double rot = 0, int renk = -1)
            {
                if (string.IsNullOrEmpty(metin)) return;
                Point3d p = P(x, y);
                DBText t = MakeCenteredText(Tr, Db, layer, h, metin, p);
                if (hiza == 0) t.HorizontalMode = TextHorizontalMode.TextLeft;
                else if (hiza == 2) t.HorizontalMode = TextHorizontalMode.TextRight;
                t.AlignmentPoint = p;
                if (Math.Abs(rot) > 1e-9) t.Rotation = rot;
                if (renk >= 0) t.ColorIndex = renk;
                double w = metin.Length * h * 0.62;
                double x0 = hiza == 0 ? p.X : hiza == 1 ? p.X - w / 2.0 : p.X - w;
                MinX = Math.Min(MinX, x0); MaxX = Math.Max(MaxX, x0 + w);
                MinY = Math.Min(MinY, p.Y - h); MaxY = Math.Max(MaxY, p.Y + h);
                Ekle(t);
            }

            /// <summary>Hizalı ölçü; kay: ölçü çizgisinin (x1,y1)-(x2,y2) hattına dik uzaklığı (çizim birimi, sola +).</summary>
            public void Olcu(double x1, double y1, double x2, double y2, double kay, string metin)
            {
                if (_olcuStil.IsNull) _olcuStil = GetOrCreatePlanOlcuDimStyle(Tr, Db, 12.0, 1.0);
                Point3d a = P(x1, y1), b = P(x2, y2);
                Vector3d d = b - a;
                if (d.Length < 1e-6) return;
                Vector3d n = new Vector3d(-d.Y, d.X, 0).GetNormal();
                Point3d m = new Point3d((a.X + b.X) / 2.0 + n.X * kay, (a.Y + b.Y) / 2.0 + n.Y * kay, 0);
                MinX = Math.Min(MinX, m.X - 10); MaxX = Math.Max(MaxX, m.X + 10); MinY = Math.Min(MinY, m.Y - 10); MaxY = Math.Max(MaxY, m.Y + 10);
                Ekle(new AlignedDimension(a, b, m, metin ?? "", _olcuStil) { Layer = LayerOlcu });
            }

            public void Dolu(ObjectId sinir, string layer)
            {
                if (!sinir.IsValid) return;
                try
                {
                    var hatch = new Hatch();
                    Btr.AppendEntity(hatch);
                    Tr.AddNewlyCreatedDBObject(hatch, true);
                    hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                    hatch.Layer = layer;
                    hatch.Associative = false;
                    hatch.AppendLoop(HatchLoopTypes.Outermost, new ObjectIdCollection { sinir });
                    SafeEvaluateHatch(hatch);
                    Ids.Add(hatch.ObjectId);
                }
                catch { }
            }

            /// <summary>Renkli dolu yüz (SOLID tarama, gerçek renk) + üstünde ince kenar çizgisi.</summary>
            public void YuzDolu(IList<(double x, double y)> pts, Autodesk.AutoCAD.Colors.Color renk, string layer)
            {
                if (pts.Count < 3) return;
                var v = new Point2dCollection();
                var b = new DoubleCollection();
                foreach (var q in pts) { v.Add(P2(q.x, q.y)); b.Add(0.0); }
                v.Add(P2(pts[0].x, pts[0].y)); b.Add(0.0);
                try
                {
                    var hatch = new Hatch();
                    Btr.AppendEntity(hatch);
                    Tr.AddNewlyCreatedDBObject(hatch, true);
                    hatch.SetHatchPattern(HatchPatternType.PreDefined, "SOLID");
                    hatch.Layer = layer; hatch.Color = renk; hatch.Associative = false;
                    hatch.AppendLoop(HatchLoopTypes.Polyline, v, b);
                    SafeEvaluateHatch(hatch);
                    Ids.Add(hatch.ObjectId);
                }
                catch { }
                Poli(pts, true, layer);
            }

            /// <summary>O ana kadar çizilenleri (OX, OY) çevresinde büyütür.</summary>
            public void Olcekle(double k)
            {
                Matrix3d m = Matrix3d.Scaling(k, new Point3d(OX, OY, 0));
                foreach (ObjectId id in Ids)
                {
                    try { (Tr.GetObject(id, OpenMode.ForWrite) as Entity)?.TransformBy(m); } catch { }
                }
                MinX = OX + (MinX - OX) * k; MaxX = OX + (MaxX - OX) * k; MinY = OY + (MinY - OY) * k; MaxY = OY + (MaxY - OY) * k;
            }

            public void Tasi(double dx, double dy)
            {
                if (Math.Abs(dx) < 1e-9 && Math.Abs(dy) < 1e-9) return;
                Matrix3d m = Matrix3d.Displacement(new Vector3d(dx, dy, 0));
                foreach (ObjectId id in Ids)
                {
                    try { (Tr.GetObject(id, OpenMode.ForWrite) as Entity)?.TransformBy(m); } catch { }
                }
                MinX += dx; MaxX += dx; MinY += dy; MaxY += dy;
            }
        }

        private static string KiDikmeKisa(KalipIskelesiAyar a, bool kule, int bag)
        {
            string s = a.AhsapDikme ? "10x10 ahşap dikme" : kule ? "Kule (masa) tipi iskele" : "Teleskopik çelik dikme";
            if (bag > 0) s += " + " + bag.ToString(CultureInfo.InvariantCulture) + " sıra yatay bağ";
            return s;
        }

        /// <summary>Kesit görünür boyutu (cm): genişlik, yükseklik.</summary>
        private static (double b, double h) KiKesitBoyut(KiKesit k)
        {
            if (k == null) return (10, 10);
            if (k.Ad != null && k.Ad.StartsWith("H20", StringComparison.OrdinalIgnoreCase)) return (8, 20);
            if (k.Ad != null && k.Ad.StartsWith("2UPN", StringComparison.OrdinalIgnoreCase)) return (10, 8);
            double h = Math.Sqrt(12.0 * k.I / Math.Max(k.A, 1e-9));
            return (Math.Round(k.A / h / 10.0, 1), Math.Round(h / 10.0, 1));
        }

        private static bool KiH20(KiKesit k) => k?.Ad != null && k.Ad.StartsWith("H20", StringComparison.OrdinalIgnoreCase);
        private static bool KiCelikKesit(KiKesit k) => k?.Ad != null && k.Ad.StartsWith("2UPN", StringComparison.OrdinalIgnoreCase);

        /// <summary>Tablo: başlık satırı + satırlar; dönen değer tablonun alt y'si.</summary>
        private static double KiTablo(KiCizer c, double x, double yUst, string baslik, string[] basliklar, double[] gen, List<string[]> satirlar, int[] solHiza = null)
        {
            const double hBas = 36.0, hSat = 20.0;
            double w = gen.Sum();
            double y = yUst;
            if (!string.IsNullOrEmpty(baslik))
            {
                c.Yazi(x, y - 9.0, 11.0, baslik, LayerKiYazi, 0, 0, 2);
                y -= 24.0;
            }
            double yBas = y - hBas, yAlt = yBas - hSat * satirlar.Count;
            c.Kutu(x, yAlt, w, y - yAlt, LayerKiTablo);
            c.Cizgi(x, yBas, x + w, yBas, LayerKiTablo);
            double xx = x;
            for (int i = 0; i < gen.Length; i++)
            {
                if (i > 0) c.Cizgi(xx, y, xx, yAlt, LayerKiTablo);
                string[] p = (basliklar[i] ?? "").Split('\n');
                if (p.Length == 1) c.Yazi(xx + gen[i] / 2.0, y - hBas / 2.0, 7.5, p[0], LayerKiYazi, 1, 0, 4);
                else
                {
                    c.Yazi(xx + gen[i] / 2.0, y - 11.0, 7.5, p[0], LayerKiYazi, 1, 0, 4);
                    c.Yazi(xx + gen[i] / 2.0, y - 25.0, 7.5, p[1], LayerKiYazi, 1, 0, 4);
                }
                xx += gen[i];
            }
            for (int r = 0; r < satirlar.Count; r++)
            {
                double ys = yBas - hSat * r;
                if (r > 0) c.Cizgi(x, ys, x + w, ys, LayerKiTablo);
                xx = x;
                for (int i = 0; i < gen.Length && i < satirlar[r].Length; i++)
                {
                    bool sol = solHiza != null && solHiza.Contains(i);
                    c.Yazi(sol ? xx + 6.0 : xx + gen[i] / 2.0, ys - hSat / 2.0, 8.0, satirlar[r][i], LayerKiYazi, sol ? 0 : 1, 0, i == 0 ? 3 : -1);
                    xx += gen[i];
                }
            }
            return yAlt;
        }

        /// <summary>Kat paneli. solX/ustY: panelin sol-üst köşesi; altSinirY'nin altına inmez (gerekirse yukarı kaydırılır).</summary>
        /// <summary>
        /// Antetin üstündeki sağ sütun (şablonda betonarme tablolarının yeri): malzeme özeti, gösterim, uyarılar ve genel notlar.
        /// x0..x1 sütun, yAlt antet başlık kutusunun üstü, yUst pafta iç üstü. İçerik 445 birim genişlikte kurulur, sütuna ölçeklenir.
        /// </summary>
        private void DrawKalipIskelesiAntetSutunu(Transaction tr, BlockTableRecord btr, Database db, KalipIskelesiProje proje, int floorIdx,
            double x0, double x1, double yAlt, double yUst)
        {
            if (proje == null || floorIdx < 0 || floorIdx >= proje.Katlar.Count || x1 - x0 < 100.0) return;
            KiKat kat = proje.Katlar[floorIdx];
            KalipIskelesiAyar a = proje.Ayar;
            KiKatmanlar(tr, db);
            double solX = x0 + 20.0, ustY = yUst - 20.0;
            var c = new KiCizer { Tr = tr, Btr = btr, Db = db, OX = solX, OY = ustY, F = 1.0 };
            const double GEN = 445.0;
            const int SATIR = 112; // 8 birim yazıda ~3,2 birim/karakter (sağ kenara taşmasın)
            double y = 0;
            double alan = kat.Dosemeler.Where(d => !d.Merdiven).Sum(d => d.AlanM2);
            double tasiyici = kat.Dosemeler.Sum(d => d.TasiyiciBoyM);
            double izgara = kat.Dosemeler.Where(d => !d.Merdiven && d.Sonuc.A1 > 0).Sum(d => d.AlanM2 / d.Sonuc.A1);
            var mRows = new List<string[]>
            {
                new[] { "Döşeme kalıp alanı", KiSayi(alan, "0.0") + " m²" },
                new[] { "Döşeme dikmesi", kat.DosemeDikmeAdet.ToString(CultureInfo.InvariantCulture) + " adet" },
                new[] { "Kiriş altı dikmesi", kat.KirisDikmeAdet.ToString(CultureInfo.InvariantCulture) + " adet" },
                new[] { "Taşıyıcı kiriş (döşeme)", KiSayi(tasiyici, "0") + " m" },
                new[] { "Izgara kirişi (döşeme)", KiSayi(izgara, "0") + " m" }
            };
            double yM = KiTablo(c, 0, y, "MALZEME ÖZETİ (YAKLAŞIK)", new[] { "KALEM", "MİKTAR" }, new[] { 300.0, 145 }, mRows, new[] { 0 });

            y = yM - 30.0;
            double lx = 0.0, ly = y - 24.0;
            c.Yazi(lx, y - 9.0, 11.0, "GÖSTERİM", LayerKiYazi, 0, 0, 2);
            void Lej(Action sembol, string metin)
            {
                sembol();
                var sat = KiSar(metin, SATIR - 22);
                for (int i = 0; i < sat.Count; i++) c.Yazi(lx + 60.0, ly - 9.0 - i * 13.0, 8.0, sat[i], LayerKiYazi);
                ly -= 22.0 + (sat.Count - 1) * 13.0;
            }
            Lej(() => c.Ids.Add(AppendEntityReturnId(tr, btr, KiNokta(new Point2d(solX + lx + 25.0, ustY + ly - 9.0), 5.0, LayerKiDikme))), "Döşeme dikmesi");
            Lej(() =>
            {
                c.Ids.Add(AppendEntityReturnId(tr, btr, KiKare(new Point2d(solX + lx + 17.0, ustY + ly - 9.0), 3.5, 0, LayerKiKirisDikme)));
                c.Ids.Add(AppendEntityReturnId(tr, btr, KiKare(new Point2d(solX + lx + 33.0, ustY + ly - 9.0), 3.5, 0, LayerKiKirisDikme)));
            }, "Kiriş altı dikmesi (çift)");
            Lej(() => c.Cizgi(lx, ly - 9.0, lx + 50.0, ly - 9.0, LayerKiTasiyici), "Taşıyıcı kiriş hattı (dikmeler bu hattın altında)");
            Lej(() => { c.Yazi(lx + 25.0, ly - 4.0, 9.0, "D1", LayerKiEtiket, 1); c.Yazi(lx + 25.0, ly - 15.0, 6.0, "150 x 75", LayerKiEtiket, 1); },
                "Döşeme tipi; taşıyıcı hat aralığı x dikme aralığı (cm)");
            Lej(() => { c.Yazi(lx + 14.0, ly - 9.0, 8.0, "K1", LayerKiEtiket, 1, 0, 30); c.Yazi(lx + 38.0, ly - 9.0, 8.0, "S1", LayerKiEtiket, 1, 0, 6); },
                "Kiriş tipi; kolon (S) / perde (P) tipi — tablolara bakınız");
            y = ly - 30.0;

            // --- Uyarılar ---
            var uyari = kat.Dosemeler.SelectMany(d => d.Sonuc.Uyarilar).Concat(kat.Kirisler.SelectMany(d => d.Sonuc.Uyarilar))
                .Concat(kat.Kolonlar.SelectMany(d => d.Sonuc.Uyarilar)).Distinct().ToList();
            if (uyari.Count > 0)
            {
                c.Yazi(0, y - 9.0, 11.0, "UYARILAR", LayerKiYazi, 0, 0, 1);
                y -= 24.0;
                foreach (string u in uyari) foreach (string s in KiSar("• " + u, SATIR)) { c.Yazi(0, y - 5.0, 8.0, s, LayerKiYazi, 0, 0, 1); y -= 14.0; }
                y -= 14.0;
            }

            // --- Genel notlar ---
            c.Yazi(0, y - 9.0, 11.0, "GENEL NOTLAR", LayerKiYazi, 0, 0, 2);
            y -= 24.0;
            foreach (string nt in KiGenelNotlar(a))
            {
                bool ilk = true;
                foreach (string s in KiSar(nt, SATIR)) { c.Yazi(ilk ? 0 : 10.0, y - 5.0, 8.0, s, LayerKiYazi); y -= 14.0; ilk = false; }
                y -= 2.0;
            }
            // Gerçek yazı genişlikleriyle sınır kutusu (yazı tipine göre değişir): sütunun içine (sağ kenar ve başlık kutusu) sığdır.
            double gx0 = double.MaxValue, gy0 = double.MaxValue, gx1 = double.MinValue, gy1 = double.MinValue;
            foreach (ObjectId id in c.Ids)
            {
                try
                {
                    var e = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (e == null) continue;
                    Extents3d ex = e.GeometricExtents;
                    gx0 = Math.Min(gx0, ex.MinPoint.X); gy0 = Math.Min(gy0, ex.MinPoint.Y);
                    gx1 = Math.Max(gx1, ex.MaxPoint.X); gy1 = Math.Max(gy1, ex.MaxPoint.Y);
                }
                catch { }
            }
            if (gx1 <= gx0 || gy1 <= gy0) { gx0 = c.MinX; gx1 = c.MaxX; gy0 = c.MinY; gy1 = c.MaxY; }
            double kullan = x1 - solX - 25.0;            // sağ kenarda 25 birim pay
            double yukseklik = ustY - (yAlt + 25.0);     // başlık kutusunun 25 birim üstünde biter
            double k = Math.Min(Math.Min(kullan / Math.Max(1.0, gx1 - solX), yukseklik / Math.Max(1.0, ustY - gy0)), 2.0);
            c.Olcekle(k);
        }

        /// <summary>Uzun satırı kelime sınırından böler (yaklaşık karakter sayısı).</summary>
        private static List<string> KiSar(string s, int enCok)
        {
            var l = new List<string>();
            if (string.IsNullOrEmpty(s)) return l;
            var sb = new System.Text.StringBuilder();
            foreach (string w in s.Split(' '))
            {
                if (sb.Length > 0 && sb.Length + 1 + w.Length > enCok) { l.Add(sb.ToString()); sb.Clear(); }
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(w);
            }
            if (sb.Length > 0) l.Add(sb.ToString());
            return l;
        }

        private bool DrawKalipIskelesiPanel(Transaction tr, BlockTableRecord btr, Database db, KalipIskelesiProje proje, int floorIdx,
            double solX, double ustY, double altSinirY, out double sagX, out double panelUstY)
        {
            sagX = solX; panelUstY = ustY;
            if (proje == null || floorIdx < 0 || floorIdx >= proje.Katlar.Count) return false;
            KiKat kat = proje.Katlar[floorIdx];
            KalipIskelesiAyar a = proje.Ayar;
            KiKatmanlar(tr, db);
            var c = new KiCizer { Tr = tr, Btr = btr, Db = db, OX = solX, OY = ustY, F = 1.0 };
            var tr2 = CultureInfo.GetCultureInfo("tr-TR");
            const double W = 1000.0;
            double y = 0;

            // --- Başlık ---
            c.Yazi(0, y - 10.0, 18.0, KiKatBasligi(kat.Ad) + " — KALIP İSKELESİ", LayerKiYazi, 0, 0, 2);
            y -= 34.0;
            c.Yazi(0, y - 6.0, 11.0, proje.SistemAdi + (kat.BenzerKatlar.Count > 0 ? "   (BENZER KATLAR: " + string.Join(", ", kat.BenzerKatlar) + ")" : ""), LayerKiYazi, 0, 0, 4);
            y -= 26.0;
            foreach (string satir in new[]
            {
                "Levha: " + a.Levha.Ad + "   |   Izgara kirişi: " + a.Izgara.Ad + "   |   Taşıyıcı kiriş: " + a.Tasiyici.Ad,
                "Kolon-perde dikey kirişi: " + a.KolonDikey.Ad + "   |   Kuşak: " + a.Kusak.Ad + "   |   Gergi: " + a.GergiAd + "   |   Payanda: " + a.PayandaAd,
                string.Format(tr2, "Yükler: beton {0:0.#} kN/m³, kalıp {1:0.00} kN/m², hareketli {2:0.0#} kN/m²; güvenlik katsayısı {3:0.#}; döküm hızı {4:0.#} m/saat, {5:0} °C",
                    a.GammaBeton, a.GKalip, a.Q, a.GK, a.DokumHizi, a.Sicaklik)
            })
            {
                c.Yazi(0, y - 5.0, 8.0, satir, LayerKiYazi);
                y -= 16.0;
            }
            y -= 14.0;

            // --- Döşeme tablosu ---
            var dRows = new List<string[]>();
            foreach (KiDosemeEleman d in kat.DosemeTipleri)
            {
                var grup = kat.Dosemeler.Where(x => x.TipNo == d.TipNo).ToList();
                KiDosemeSonuc s = d.Sonuc;
                dRows.Add(new[]
                {
                    "D" + d.TipNo.ToString(CultureInfo.InvariantCulture) + (d.Merdiven ? " (merdiven)" : ""),
                    d.TCm.ToString("0", tr2), KiM(d.HM), KiSayi(s.P, "0.00"), KiCm(s.A1), KiCm(s.A2), KiCm(s.A3),
                    KiDikmeKisa(a, s.Kule, s.BagSayisi), KiSayi(s.NDikme) + " / " + KiSayi(s.NEm),
                    grup.Max(x => x.Sonuc.AltKatSayisi).ToString(CultureInfo.InvariantCulture) + " kat"
                });
            }
            if (dRows.Count > 0)
            {
                y = KiTablo(c, 0, y, "DÖŞEME KALIBI",
                    new[] { "TİP", "KALINLIK\n(cm)", "KALIP ALTI\nH (m)", "YÜK p\n(kN/m²)", "IZGARA KİRİŞİ\nARALIĞI (cm)", "TAŞIYICI KİRİŞ\nARALIĞI (cm)", "DİKME\nARALIĞI (cm)", "DİKME TİPİ", "DİKME YÜKÜ\nN / Nem (kN)", "DİKMELİ\nKAT SAYISI" },
                    new[] { 95.0, 65, 75, 70, 100, 105, 85, 230, 100, 75 }, dRows, new[] { 7 });
                y -= 28.0;
            }

            // --- Kiriş tablosu ---
            var kRows = new List<string[]>();
            foreach (KiKirisEleman k in kat.KirisTipleri)
            {
                KiKirisSonuc s = k.Sonuc;
                kRows.Add(new[]
                {
                    "K" + k.TipNo.ToString(CultureInfo.InvariantCulture), k.BCm.ToString("0", tr2) + " / " + k.HCm.ToString("0", tr2), KiM(k.HM), KiSayi(s.P, "0.00"),
                    KiCm(s.TabanIzgara.Secilen), KiCm(s.Dikme.Secilen), KiDikmeKisa(a, s.Kule, s.BagSayisi), KiSayi(s.NDikme) + " / " + KiSayi(s.NEm),
                    KiCm(s.YanDikey.Secilen), s.GergiSira > 0 ? s.GergiSira.ToString(CultureInfo.InvariantCulture) + " sıra / " + KiCm(s.GergiAralik) : "—"
                });
            }
            if (kRows.Count > 0)
            {
                y = KiTablo(c, 0, y, "KİRİŞ KALIBI",
                    new[] { "TİP", "KESİT\nb / h (cm)", "KALIP ALTI\nH (m)", "YÜK p\n(kN/m²)", "ENİNE IZGARA\nARALIĞI (cm)", "ÇİFT DİKME\nARALIĞI (cm)", "DİKME TİPİ", "DİKME YÜKÜ\nN / Nem (kN)", "YAN DİKEY KİRİŞ\nARALIĞI (cm)", "YAN GERGİ\n(sıra / cm)" },
                    new[] { 55.0, 90, 75, 70, 105, 100, 215, 100, 105, 85 }, kRows, new[] { 6 });
                y -= 28.0;
            }

            // --- Kolon-perde tablosu ---
            var sRows = new List<string[]>();
            foreach (KiKolonEleman k in kat.KolonTipleri)
            {
                KiKolonSonuc s = k.Sonuc;
                string payanda;
                if (k.Perde)
                {
                    double ar = KalipIskelesiHesap.Yuvarla(k.HCm / 100.0 / Math.Max(1, s.PayandaUzun));
                    payanda = "iki yüzde, en çok " + KiCm(ar) + " cm arayla";
                }
                else payanda = "uzun yüz " + s.PayandaUzun.ToString(CultureInfo.InvariantCulture) + ", kısa yüz " + s.PayandaKisa.ToString(CultureInfo.InvariantCulture) + " adet";
                sRows.Add(new[]
                {
                    (k.Perde ? "P" : "S") + k.TipNo.ToString(CultureInfo.InvariantCulture),
                    k.Perde ? "perde t=" + k.BCm.ToString("0", tr2) : k.BCm.ToString("0", tr2) + " / " + k.HCm.ToString("0", tr2),
                    KiM(k.YukseklikM), KiSayi(s.PMaks), KiCm(s.Dikey.Secilen),
                    KiCm(s.Kusak.Secilen) + " / " + s.KusakAdet.ToString(CultureInfo.InvariantCulture), KiCm(s.Gergi.Secilen),
                    KiSayi(s.NGergi) + " / " + KiSayi(s.GergiNEmKullanilan), payanda
                });
            }
            if (sRows.Count > 0)
            {
                y = KiTablo(c, 0, y, "KOLON VE PERDE KALIBI",
                    new[] { "TİP", "KESİT\n(cm)", "KALIP\nH (m)", "BASINÇ\n(kN/m²)", "DİKEY KİRİŞ\nARALIĞI (cm)", "KUŞAK ARALIĞI\n(cm) / ADET", "GERGİ\nARALIĞI (cm)", "GERGİ YÜKÜ\nN / Nem (kN)", "PAYANDA" },
                    new[] { 55.0, 100, 65, 75, 100, 115, 95, 110, 285 }, sRows, new[] { 8 });
                y -= 28.0;
            }

            // (Malzeme özeti, gösterim, uyarılar ve genel notlar antetin üstündeki sağ sütunda: DrawKalipIskelesiAntetSutunu)
            const double K = 1.5; // yazı 8 → 12 (1/50 paftada 2,4 mm)
            c.Olcekle(K);
            double solAlt = y * K;

            // --- Detaylar (1/20): sağ sütun ---
            const double F = 2.5;
            double dx = W * K + 150.0, dy = 0;
            KiDosemeEleman dTip = kat.Dosemeler.Where(d => !d.Merdiven && d.Dikmeler.Count > 0)
                .GroupBy(d => d.TipNo).OrderByDescending(g => g.Sum(x => x.AlanM2)).Select(g => g.First()).FirstOrDefault();
            if (dTip != null)
            {
                dy = KiDetayDoseme(c, solX + dx, ustY + dy, F, a, dTip, true) - ustY;
                dy = KiDetayDoseme(c, solX + dx, ustY + dy - 70.0, F, a, dTip, false) - ustY;
                dy -= 70.0;
            }
            KiKirisEleman kTip = kat.Kirisler.GroupBy(k => k.TipNo).OrderByDescending(g => g.Sum(x => x.BoyM)).Select(g => g.First()).FirstOrDefault();
            if (kTip != null) { dy = KiDetayKiris(c, solX + dx, ustY + dy, F, a, kTip) - ustY - 70.0; }
            KiKolonEleman sTip = kat.Kolonlar.Where(k => !k.Perde).GroupBy(k => k.TipNo).OrderByDescending(g => g.Count()).Select(g => g.First()).FirstOrDefault()
                ?? kat.Kolonlar.FirstOrDefault();
            if (sTip != null) KiDetayKolon(c, solX + dx, ustY + dy, F, a, sTip);
            if (dTip != null)
            {
                // Sol sütunda, genel notların altında: döşeme kalıbı perspektif görünüşü.
                double pAlt = KiDetayPerspektif(c, solX, ustY + solAlt - 90.0, W * K, a, dTip);
                solAlt = pAlt - ustY;
            }
            c.OX = solX; c.OY = ustY; c.F = 1.0;

            double alt = Math.Min(ustY + solAlt, c.MinY);
            if (alt < altSinirY) c.Tasi(0, altSinirY - alt);
            sagX = c.MaxX;
            panelUstY = c.MaxY;
            return true;
        }

        private static IEnumerable<string> KiGenelNotlar(KalipIskelesiAyar a)
        {
            yield return "1. Hesap esası: ÇŞB Kalıp ve Taşıyıcı Kalıp İskelesi Tebliğ taslağı; TS EN 12812, TS EN 1065, TS 498.";
            yield return "2. Tablodaki aralıklar en büyük değerlerdir; uygulamada küçültülebilir, büyütülemez.";
            yield return "3. Dikmeler şakülünde, eksiz ve sağlam zemine taban plakası / kalas üzerine oturtulur; taban ıslanıp yumuşayan zemine konmaz.";
            yield return "4. Dikmeler her taşıyıcı kirişin altına, plandaki noktalara konur; kiriş ve levha ekleri bir mesnedin üzerine getirilir.";
            if (a.AhsapDikme)
            {
                yield return "5. Ahşap dikme en az 10x10 cm, eksiz ve kuru olur; altı çift kamayla sıkılır, başı taşıyıcıya çivili kulakla bağlanır.";
                yield return "6. Tabloda yatay bağ gösterilen dikmeler belirtilen sıra sayısında, iki yönde yatay bağ ve çaprazla tutulur.";
                yield return "7. Toplam inşaat alanı 500 m²'yi aşan binada ahşap taşıyıcı iskele kullanılamaz.";
            }
            else
            {
                yield return "5. Teleskopik dikmeler TS EN 1065'e uygun, pimi takılı ve üç ayakla ya da yatay bağla devrilmeye karşı tutulmuş olur.";
                yield return "6. Kalıp altı yüksekliği " + KiM(a.TeleskopikMaksH) + " m'yi aşan yerlerde çaprazlı kule (masa) tipi iskele kullanılır.";
                yield return a.Karma
                    ? "7. Ahşap taşıyıcı kirişler çatal başlığa oturtulur; ekler dikme üzerinde yapılır. Bina alanı 500 m²'yi aştığında dikmeler çelik olmak zorundadır."
                    : "7. H20 kirişler mesnede yan yatırılmadan, çatal başlığa oturtulur; bindirme boyu en az 15 cm'dir.";
            }
            yield return "8. Kolon ve perde kalıpları her iki yönde payandayla şakülünde tutulur; gergi çubukları eksiksiz takılır.";
            yield return "9. Beton tabakalar halinde ve tabloda esas alınan döküm hızını aşmadan dökülür; kalıp üzerine malzeme yığılmaz.";
            yield return "10. Döküm sırasında kalıp ve dikmeler sürekli gözlenir, yedek dikme hazır bulundurulur.";
            yield return "11. Tabloda \"dikmeli kat sayısı\" 1'den büyükse alt kat(lar)ın dikmeleri döküm bitene kadar sökülmez.";
            yield return "12. En erken söküm: kolon-perde yan kalıbı 1 gün, döşeme 7 gün, kiriş 14 gün; açıklık ortasında emniyet dikmesi bırakılır.";
            yield return "13. Söküm süresi hava sıcaklığına ve beton dayanımına göre şantiye şefi ve yapı denetimce uzatılır; kısaltılamaz.";
            yield return "14. Merdiven kalıbı, bağlandığı döşeme tipinin aralıklarıyla, dikmeler eğime dik kamalı oturtularak kurulur.";
            yield return "15. Çalışmalarda 6331 sayılı İş Sağlığı ve Güvenliği Kanunu ve ilgili yönetmeliklere uyulur.";
        }

        // ------------------------------------------------------------------ detay sembolleri

        /// <summary>Kesit sembolü: alt orta (x, y).</summary>
        private static void KiKesitCiz(KiCizer c, KiKesit k, double x, double y)
        {
            var (b, h) = KiKesitBoyut(k);
            if (KiH20(k))
            {
                c.Poli(new[]
                {
                    (x - 4.0, y), (x + 4.0, y), (x + 4.0, y + 4.0), (x + 1.3, y + 4.0), (x + 1.3, y + 16.0), (x + 4.0, y + 16.0),
                    (x + 4.0, y + 20.0), (x - 4.0, y + 20.0), (x - 4.0, y + 16.0), (x - 1.3, y + 16.0), (x - 1.3, y + 4.0), (x - 4.0, y + 4.0)
                }, true, LayerKiAhsap);
                return;
            }
            if (KiCelikKesit(k))
            {
                c.Kutu(x - 5.0, y, 4.5, 8.0, LayerKiCelik);
                c.Kutu(x + 0.5, y, 4.5, 8.0, LayerKiCelik);
                return;
            }
            c.Kutu(x - b / 2.0, y, b, h, LayerKiAhsap);
            c.Cizgi(x - b / 2.0, y, x + b / 2.0, y + h, LayerKiAhsap);
            c.Cizgi(x - b / 2.0, y + h, x + b / 2.0, y, LayerKiAhsap);
        }

        /// <summary>Dikme görünüşü (x ekseninde, y0 → y1).</summary>
        private static void KiDikmeCiz(KiCizer c, KalipIskelesiAyar a, bool kule, double x, double y0, double y1, bool kirik)
        {
            if (a.AhsapDikme)
            {
                c.Kutu(x - 12.0, y0, 24.0, 2.5, LayerKiAhsap);                                   // taban kalası
                c.Poli(new[] { (x - 9.0, y0 + 2.5), (x + 9.0, y0 + 2.5), (x + 9.0, y0 + 5.5) }, true, LayerKiAhsap); // çift kama
                c.Poli(new[] { (x - 9.0, y0 + 2.5), (x - 9.0, y0 + 5.5), (x + 9.0, y0 + 5.5) }, true, LayerKiAhsap);
                c.Kutu(x - 5.0, y0 + 5.5, 10.0, y1 - y0 - 5.5, LayerKiAhsap);
                c.Cizgi(x - 5.0, y1 - 18.0, x - 16.0, y1, LayerKiAhsap);                          // kulak
                c.Cizgi(x + 5.0, y1 - 18.0, x + 16.0, y1, LayerKiAhsap);
            }
            else
            {
                double ym = y0 + (kule ? 0.20 : 0.55) * (y1 - y0);
                c.Kutu(x - 6.0, y0, 12.0, 1.0, LayerKiCelik);
                c.Kutu(x - 3.0, y0 + 1.0, 6.0, ym - y0 - 1.0, LayerKiCelik);
                c.Kutu(x - 4.0, ym - 3.0, 8.0, 3.0, LayerKiCelik);
                c.Kutu(x - 2.4, ym, 4.8, y1 - 1.0 - ym, LayerKiCelik);
                c.Kutu(x - 6.0, y1 - 1.0, 12.0, 1.0, LayerKiCelik);
                c.Cizgi(x - 6.0, y1, x - 6.0, y1 + 4.0, LayerKiCelik);                             // çatal başlık
                c.Cizgi(x + 6.0, y1, x + 6.0, y1 + 4.0, LayerKiCelik);
            }
            if (kirik)
            {
                double ymid = y0 + 0.62 * (y1 - y0);
                c.Cizgi(x - 10.0, ymid - 3.0, x + 10.0, ymid + 1.0, LayerKiDetayInce);
                c.Cizgi(x - 10.0, ymid + 1.0, x + 10.0, ymid + 5.0, LayerKiDetayInce);
            }
        }

        /// <summary>Sağda eleman adları: kılavuz çizgili yazılar (yukarıdan aşağı).</summary>
        private static void KiAdlar(KiCizer c, double xYazi, double yUst, List<(double x, double y, string metin)> adlar)
        {
            // Kırık kılavuz: eleman noktası (küçük daire) → omuz → yatay; eleman yazı yığınının çok altındaysa yazı kendi hizasına iner.
            double adim = 19.0 / c.F, onceki = yUst + adim;
            for (int i = 0; i < adlar.Count; i++)
            {
                double ty = onceki - adim;
                if (adlar[i].y < ty - 40.0 / c.F) ty = adlar[i].y;
                onceki = ty;
                double xOmuz = xYazi - 16.0 / c.F;
                c.Daire(adlar[i].x, adlar[i].y, 1.6, LayerKiDetayInce);
                c.Cizgi(adlar[i].x, adlar[i].y, xOmuz, ty, LayerKiDetayInce);
                c.Cizgi(xOmuz, ty, xYazi - 2.0 / c.F, ty, LayerKiDetayInce);
                c.Yazi(xYazi, ty, 12.0, adlar[i].metin, LayerKiYazi);
            }
        }

        /// <summary>Zemin çizgisi + altında eğik tarama.</summary>
        private static void KiZemin(KiCizer c, double x1, double x2)
        {
            c.Cizgi(x1, 0, x2, 0, LayerKiDetay);
            double ad = 10.0 / c.F, b = 6.0 / c.F;
            for (double x = x1 + b; x <= x2 + 1e-6; x += ad) c.Cizgi(x, 0, x - b, -b, LayerKiDetayInce);
        }

        private static void KiDetayBaslik(KiCizer c, double xOrta, double y, string metin)
            => c.Yazi(xOrta, y, 15.0, "%%u" + metin + "%%u", LayerKiYazi, 1, 0, 2);

        /// <summary>
        /// Döşeme kalıbı perspektif (izometrik) görünüşü: dikmeler, taşıyıcı ve ızgara kirişleri, kalıp levhası ve kısmen dökülmüş beton.
        /// Kutular gerçek renkli dolu yüzlerle, katman sırası + derinliğe göre (arkadan öne) çizilir. Dönen: mutlak alt y.
        /// </summary>
        private double KiDetayPerspektif(KiCizer c, double ox, double oyUst, double maxGen, KalipIskelesiAyar a, KiDosemeEleman d)
        {
            KiDosemeSonuc s = d.Sonuc;
            double a1 = Math.Max(20.0, s.A1 * 100.0), a2 = Math.Max(60.0, s.A2 * 100.0), a3 = Math.Max(60.0, s.A3 * 100.0);
            double H = Math.Min(Math.Max(d.HM * 100.0, 120.0), 200.0);
            var (bT, hT) = KiKesitBoyut(a.Tasiyici);
            var (bI, hI) = KiKesitBoyut(a.Izgara);
            double tL = Math.Max(1.8, Math.Round(Math.Pow(12.0 * a.Levha.I / 1000.0, 1.0 / 3.0)) / 10.0), tD = Math.Max(10.0, d.TCm);
            bool h20T = (a.Tasiyici.Ad ?? "").StartsWith("H20", StringComparison.OrdinalIgnoreCase);
            bool h20I = (a.Izgara.Ad ?? "").StartsWith("H20", StringComparison.OrdinalIgnoreCase);
            int nD = 3;
            double xMax = (nD - 1) * a3, xL = -40.0, xR = xMax + 40.0, yF = -45.0, yB = a2 + 45.0;
            double zT = H, zI = zT + hT, zL = zI + hI, zB = zL + tL, zTop = zB + tD;
            double xLev = xL + (xR - xL) * 0.72, xBet = xL + (xR - xL) * 0.40;

            const double A = 35.0 * Math.PI / 180.0, E = 30.0 * Math.PI / 180.0;
            double ca = Math.Cos(A), sa = Math.Sin(A), se = Math.Sin(E), ce = Math.Cos(E);
            (double x, double y) Pr(double x, double y, double z) => (x * ca - y * sa, (x * sa + y * ca) * se + z * ce);
            double Derin(double x, double y, double z) => -ce * sa * x - ce * ca * y + se * z;

            // (katman sırası, kutu, renk)
            var kutular = new List<(int k, double x0, double y0, double z0, double x1, double y1, double z1, (int r, int g, int b) renk)>();
            void K(int k, double x0, double y0, double z0, double x1, double y1, double z1, (int, int, int) r)
                => kutular.Add((k, Math.Min(x0, x1), Math.Min(y0, y1), Math.Min(z0, z1), Math.Max(x0, x1), Math.Max(y0, y1), Math.Max(z0, z1), r));
            var renkZemin = (226, 226, 222); var renkAhsap = (205, 160, 100); var renkCelik = (70, 118, 196); var renkCelikAcik = (120, 160, 220);
            var renkH20 = (232, 178, 70); var renkLevha = a.Ahsap ? (214, 178, 122) : (226, 196, 120); var renkBeton = (178, 180, 186);

            K(0, xL - 20, yF - 20, -3, xR + 20, yB + 20, 0, renkZemin);
            double[] satirY = { 0.0, a2 };
            foreach (double yy in satirY)
                for (int i = 0; i < nD; i++)
                {
                    double xx = i * a3;
                    if (a.AhsapDikme)
                    {
                        K(1, xx - 5, yy - 5, 0, xx + 5, yy + 5, zT, renkAhsap);
                        K(1, xx - 8, yy - 8, 0, xx + 8, yy + 8, 2.5, renkAhsap);
                    }
                    else
                    {
                        K(1, xx - 7, yy - 7, 0, xx + 7, yy + 7, 1.2, renkCelik);
                        K(1, xx - 3, yy - 3, 1.2, xx + 3, yy + 3, zT * 0.55, renkCelik);
                        K(1, xx - 2.2, yy - 2.2, zT * 0.55, xx + 2.2, yy + 2.2, zT - 1.5, renkCelikAcik);
                        K(1, xx - 7, yy - 7, zT - 1.5, xx + 7, yy + 7, zT, renkCelik);
                    }
                }
            // yatay bağ / kule çerçevesi
            if (s.Kule && !a.AhsapDikme)
            {
                foreach (double zz in new[] { 25.0, zT - 25.0 })
                {
                    foreach (double yy in satirY) K(1, 0, yy - 1.5, zz - 1.5, xMax, yy + 1.5, zz + 1.5, renkCelik);
                    for (int i = 0; i < nD; i++) K(1, i * a3 - 1.5, 0, zz - 1.5, i * a3 + 1.5, a2, zz + 1.5, renkCelik);
                }
            }
            else if (s.BagSayisi > 0)
            {
                for (int k2 = 1; k2 <= s.BagSayisi; k2++)
                {
                    double zz = zT * k2 / (s.BagSayisi + 1.0);
                    foreach (double yy in satirY) K(1, -15, yy - 6.2, zz - 5, xMax + 15, yy - 5, zz + 5, renkAhsap);
                }
            }
            // taşıyıcı kirişler (x doğrultusunda)
            foreach (double yy in satirY)
            {
                if (h20T)
                {
                    K(2, xL, yy - 4, zT, xR, yy + 4, zT + 4, renkH20);
                    K(2, xL, yy - 1.4, zT + 4, xR, yy + 1.4, zI - 4, renkH20);
                    K(2, xL, yy - 4, zI - 4, xR, yy + 4, zI, renkH20);
                }
                else K(2, xL, yy - bT / 2, zT, xR, yy + bT / 2, zI, renkAhsap);
            }
            // ızgara kirişleri (y doğrultusunda)
            for (double xx = xL + 8; xx <= xR - 4; xx += a1)
            {
                if (h20I)
                {
                    K(3, xx - 4, yF, zI, xx + 4, yB, zI + 4, renkH20);
                    K(3, xx - 1.4, yF, zI + 4, xx + 1.4, yB, zL - 4, renkH20);
                    K(3, xx - 4, yF, zL - 4, xx + 4, yB, zL, renkH20);
                }
                else K(3, xx - bI / 2, yF, zI, xx + bI / 2, yB, zL, renkAhsap);
            }
            K(4, xL, yF, zL, xLev, yB, zB, renkLevha);
            K(5, xL, yF, zB, xBet, yB, zTop, renkBeton);

            // yerleşim: izdüşüm sınırları → ölçek
            var tum = kutular.SelectMany(q => new[] { Pr(q.x0, q.y0, q.z0), Pr(q.x1, q.y0, q.z0), Pr(q.x0, q.y1, q.z0), Pr(q.x1, q.y1, q.z1), Pr(q.x0, q.y0, q.z1), Pr(q.x1, q.y0, q.z1), Pr(q.x0, q.y1, q.z1) }).ToList();
            double pminX = tum.Min(q => q.x), pmaxX = tum.Max(q => q.x), pminY = tum.Min(q => q.y), pmaxY = tum.Max(q => q.y);
            double f = Math.Min(2.5, Math.Max(0.8, (maxGen - 380.0) / Math.Max(1.0, pmaxX - pminX)));
            c.F = f; c.OX = ox + 20.0 - pminX * f; c.OY = oyUst - 40.0 - pmaxY * f;

            Autodesk.AutoCAD.Colors.Color Renk((int r, int g, int b) r0, double k)
                => Autodesk.AutoCAD.Colors.Color.FromRgb((byte)Math.Min(255, r0.r * k), (byte)Math.Min(255, r0.g * k), (byte)Math.Min(255, r0.b * k));
            foreach (var q in kutular.OrderBy(q => q.k).ThenBy(q => Derin((q.x0 + q.x1) / 2, (q.y0 + q.y1) / 2, (q.z0 + q.z1) / 2)))
            {
                // görünen yüzler: -x, -y, +z (arkadan öne: -x, -y, üst)
                c.YuzDolu(new[] { Pr(q.x0, q.y0, q.z0), Pr(q.x0, q.y1, q.z0), Pr(q.x0, q.y1, q.z1), Pr(q.x0, q.y0, q.z1) }, Renk(q.renk, 0.66), LayerKiPerspektif);
                c.YuzDolu(new[] { Pr(q.x0, q.y0, q.z0), Pr(q.x1, q.y0, q.z0), Pr(q.x1, q.y0, q.z1), Pr(q.x0, q.y0, q.z1) }, Renk(q.renk, 0.82), LayerKiPerspektif);
                c.YuzDolu(new[] { Pr(q.x0, q.y0, q.z1), Pr(q.x1, q.y0, q.z1), Pr(q.x1, q.y1, q.z1), Pr(q.x0, q.y1, q.z1) }, Renk(q.renk, 1.0), LayerKiPerspektif);
            }

            // adlar (sağda, kırık kılavuzlu)
            var adlar = new List<(double, double, string)>();
            void Ad((double x, double y) p, string m) => adlar.Add((p.x, p.y, m));
            Ad(Pr(xBet * 0.5 + xL * 0.5, yF, zTop - tD / 2), "Betonarme döşeme d = " + d.TCm.ToString("0", CultureInfo.InvariantCulture) + " cm");
            Ad(Pr((xBet + xLev) / 2, yF, zB - tL / 2), "Kalıp yüzeyi: " + a.Levha.Ad);
            double xIzSon = xL + 8; for (double xx = xL + 8; xx <= xR - 4; xx += a1) xIzSon = xx;
            Ad(Pr(xIzSon, yF, (zI + zL) / 2), "Izgara kirişi: " + a.Izgara.Ad + " — " + KiCm(s.A1) + " cm arayla");
            Ad(Pr(xR, 0, (zT + zI) / 2), "Taşıyıcı kiriş: " + a.Tasiyici.Ad + " — " + KiCm(s.A2) + " cm arayla");
            Ad(Pr(xMax + 3, -3, zT * 0.45), KiDikmeKisa(a, s.Kule, s.BagSayisi) + " — " + KiCm(s.A3) + " cm arayla");
            adlar = adlar.OrderByDescending(q => q.Item2).ToList();
            KiAdlar(c, pmaxX + 40.0 / f, pmaxY - 6.0 / f, adlar);
            KiDetayBaslik(c, (pminX + pmaxX) / 2.0, pminY - 45.0 / f,
                "D" + d.TipNo.ToString(CultureInfo.InvariantCulture) + " DÖŞEME KALIBI — PERSPEKTİF GÖRÜNÜŞ (ÖLÇEKSİZ)");
            return c.OY + pminY * f - 80.0;
        }

        /// <summary>Döşeme kalıbı kesiti. enine: taşıyıcı kirişlere dik (A-A); değilse taşıyıcı boyunca (B-B). Dönen: alt y (yerel, panel).</summary>
        private double KiDetayDoseme(KiCizer c, double ox, double oyUst, double f, KalipIskelesiAyar a, KiDosemeEleman d, bool enine)
        {
            KiDosemeSonuc s = d.Sonuc;
            double hv = Math.Min(s.HM * 100.0, 170.0);
            bool kirik = s.HM * 100.0 > hv + 1.0;
            double hT = KiKesitBoyut(a.Tasiyici).h, hI = KiKesitBoyut(a.Izgara).h;
            double tL = Math.Round(Math.Pow(12.0 * a.Levha.I / 1000.0, 1.0 / 3.0)) / 10.0, tD = d.TCm;
            double yT0 = hv, yI0 = yT0 + hT, yL0 = yI0 + hI, yB0 = yL0 + tL, yB1 = yB0 + tD;
            double ara = (enine ? s.A2 : s.A3) * 100.0;
            int nD = 2.0 * ara <= 380.0 ? 3 : 2;
            double xL = -35.0, xR = (nD - 1) * ara + 35.0;
            c.F = f; c.OX = ox + 60.0 - xL * f; c.OY = oyUst - 40.0 - yB1 * f;

            KiZemin(c, xL - 15.0, xR + 15.0);
            c.Dolu(c.Kutu(xL, yB0, xR - xL, tD, LayerKiBeton), LayerKiBeton);
            c.Kutu(xL, yL0, xR - xL, tL, LayerKiAhsap);
            for (int i = 0; i < nD; i++) KiDikmeCiz(c, a, s.Kule, i * ara, 0, yT0, kirik);
            if (enine)
            {
                c.Kutu(xL, yI0, xR - xL, hI, LayerKiAhsap);                    // ızgara kirişi görünüşü
                for (int i = 0; i < nD; i++) KiKesitCiz(c, a.Tasiyici, i * ara, yT0);
            }
            else
            {
                c.Kutu(xL, yT0, xR - xL, hT, LayerKiAhsap);                    // taşıyıcı kiriş görünüşü
                for (double x = xL + 10.0; x <= xR - 4.0; x += s.A1 * 100.0) KiKesitCiz(c, a.Izgara, x, yI0);
                c.Olcu(xL + 10.0, yB1, xL + 10.0 + s.A1 * 100.0, yB1, 22.0, KiCm(s.A1));
            }
            // Yatay bağ / çapraz
            if (s.Kule)
            {
                for (int i = 0; i + 1 < nD; i++)
                {
                    c.Cizgi(i * ara, 20.0, (i + 1) * ara, yT0 - 20.0, LayerKiDetayInce);
                    c.Cizgi(i * ara, yT0 - 20.0, (i + 1) * ara, 20.0, LayerKiDetayInce);
                }
                c.Cizgi(0, 20.0, (nD - 1) * ara, 20.0, LayerKiCelik);
                c.Cizgi(0, yT0 - 20.0, (nD - 1) * ara, yT0 - 20.0, LayerKiCelik);
            }
            else if (s.BagSayisi > 0)
            {
                for (int k = 1; k <= s.BagSayisi; k++)
                    c.Kutu(-15.0, yT0 * k / (s.BagSayisi + 1.0) - 1.25, (nD - 1) * ara + 30.0, 2.5, LayerKiAhsap);
                c.Cizgi(0, 12.0, ara, yT0 / (s.BagSayisi + 1.0), LayerKiAhsap);
            }
            c.Olcu(0, 0, ara, 0, -28.0, KiCm(enine ? s.A2 : s.A3));
            c.Olcu(xR + 15.0, 0, xR + 15.0, yL0, -22.0, "H = " + KiM(s.HM) + " m");

            double xs = (nD - 1) * ara;
            var adlar = new List<(double, double, string)>
            {
                (xR, yB0 + tD / 2.0, "Betonarme döşeme, d = " + d.TCm.ToString("0", CultureInfo.InvariantCulture) + " cm"),
                (xR, yL0 + tL / 2.0, "Levha: " + a.Levha.Ad)
            };
            if (enine)
            {
                adlar.Add((xR, yI0 + hI / 2.0, "Izgara kirişi: " + a.Izgara.Ad + " — " + KiCm(s.A1) + " cm arayla"));
                adlar.Add((xs + 4.0, yT0 + hT / 2.0, "Taşıyıcı kiriş: " + a.Tasiyici.Ad + " — " + KiCm(s.A2) + " cm arayla"));
            }
            else
            {
                adlar.Add((xR - 6.0, yI0 + hI / 2.0, "Izgara kirişi: " + a.Izgara.Ad + " — " + KiCm(s.A1) + " cm arayla"));
                adlar.Add((xR, yT0 + hT / 2.0, "Taşıyıcı kiriş: " + a.Tasiyici.Ad));
            }
            adlar.Add((xs + 3.0, hv * 0.40, KiDikmeKisa(a, s.Kule, s.BagSayisi) + " — " + KiCm(s.A3) + " cm arayla"));
            KiAdlar(c, xR + 55.0, yB1 + 4.0, adlar);
            KiDetayBaslik(c, (xL + xR) / 2.0, -75.0 / f,
                "D" + d.TipNo.ToString(CultureInfo.InvariantCulture) + " DÖŞEME KALIBI — " + (enine ? "TAŞIYICI KİRİŞLERE DİK KESİT" : "TAŞIYICI KİRİŞ BOYUNCA KESİT") + " (1/20)");
            return c.OY - 95.0;
        }

        /// <summary>Kiriş kalıbı kesiti. Dönen: detayın altı (panel üst y'sine göre).</summary>
        private double KiDetayKiris(KiCizer c, double ox, double oyUst, double f, KalipIskelesiAyar a, KiKirisEleman k)
        {
            KiKirisSonuc s = k.Sonuc;
            double b = k.BCm, h = k.HCm, tD = Math.Min(s.TDosemeCm, h - 5.0);
            double hv = Math.Min(s.HM * 100.0, 140.0);
            bool kirik = s.HM * 100.0 > hv + 1.0;
            KiKesit enine = s.EnineAd == a.Tasiyici.Ad ? a.Tasiyici : a.Izgara;
            double hT = KiKesitBoyut(a.Tasiyici).h, hE = KiKesitBoyut(enine).h;
            double tL = Math.Round(Math.Pow(12.0 * a.Levha.I / 1000.0, 1.0 / 3.0)) / 10.0;
            double dK = KiH20(a.KolonDikey) ? 8.0 : 5.0;
            double yT0 = hv, yE0 = yT0 + hT, yL0 = yE0 + hE, yK0 = yL0 + tL, yK1 = yK0 + h, yDa = yK1 - tD;
            double kol = 60.0, xT = s.TasiyiciAcikligi * 100.0 / 2.0;
            double xL = -(b / 2.0 + kol), xR = b / 2.0 + kol;
            c.F = f; c.OX = ox + 60.0 - xL * f; c.OY = oyUst - 55.0 - yK1 * f;

            KiZemin(c, xL - 10.0, xR + 10.0);
            c.Dolu(c.Poli(new[]
            {
                (-b / 2.0, yK0), (b / 2.0, yK0), (b / 2.0, yDa), (xR, yDa), (xR, yK1), (xL, yK1), (xL, yDa), (-b / 2.0, yDa)
            }, true, LayerKiBeton), LayerKiBeton);
            c.Kutu(-b / 2.0 - tL, yL0, b + 2.0 * tL, tL, LayerKiAhsap);                         // taban levhası
            foreach (int yon in new[] { -1, 1 })
            {
                double xf = yon * b / 2.0;                                                       // kiriş yüzü
                c.Kutu(yon < 0 ? xf - tL : xf, yK0, tL, yDa - yK0, LayerKiAhsap);                // yan levha
                double xd = yon < 0 ? xf - tL - dK : xf + tL;
                c.Kutu(xd, yK0, dK, yDa - yK0 - tL, LayerKiAhsap);                               // yan dikey kiriş
                c.Kutu(yon < 0 ? xd - 5.0 : xd + dK, yK0, 5.0, 5.0, LayerKiAhsap);               // alt çıta
                double xu = yon < 0 ? xL : xf + tL;
                c.Kutu(xu, yDa - tL, kol - tL, tL, LayerKiAhsap);                                // döşeme levhası
                if (s.GergiSira == 0)                                                            // payanda (takoz)
                    c.Cizgi(yon < 0 ? xd : xd + dK, yK0 + (yDa - yK0) * 0.70, yon * (b / 2.0 + 48.0), yL0, LayerKiAhsap);
                KiKesitCiz(c, a.Tasiyici, yon * xT, yT0);
                KiDikmeCiz(c, a, s.Kule, yon * xT, 0, yT0, kirik);
            }
            for (int g = 1; g <= s.GergiSira; g++)
            {
                double yg = yK0 + (yDa - yK0) * g / (s.GergiSira + 1.0), xg = b / 2.0 + tL + dK + 6.0;
                c.Cizgi(-xg, yg, xg, yg, LayerKiCelik);
                c.Kutu(-xg - 1.0, yg - 5.0, 2.0, 10.0, LayerKiCelik);
                c.Kutu(xg - 1.0, yg - 5.0, 2.0, 10.0, LayerKiCelik);
            }
            c.Kutu(-(b / 2.0 + 50.0), yE0, b + 100.0, hE, LayerKiAhsap);                         // enine ızgara görünüşü
            if (s.Kule)
            {
                c.Cizgi(-xT, 20.0, xT, yT0 - 20.0, LayerKiDetayInce);
                c.Cizgi(-xT, yT0 - 20.0, xT, 20.0, LayerKiDetayInce);
            }
            c.Olcu(-b / 2.0, yK1, b / 2.0, yK1, 22.0, b.ToString("0", CultureInfo.InvariantCulture));
            c.Olcu(xR, yK0, xR, yK1, -22.0, h.ToString("0", CultureInfo.InvariantCulture));
            c.Olcu(xR + 20.0, 0, xR + 20.0, yL0, -22.0, "H = " + KiM(s.HM) + " m");

            var adlar = new List<(double, double, string)>
            {
                (b / 2.0 - 4.0, yK0 + h * 0.6, "Betonarme kiriş " + b.ToString("0", CultureInfo.InvariantCulture) + " / " + h.ToString("0", CultureInfo.InvariantCulture) + " cm"),
                (b / 2.0 + tL + dK, yK0 + (yDa - yK0) * 0.5, "Yan kalıp: levha + " + a.KolonDikey.Ad + " dikey kiriş — " + KiCm(s.YanDikey.Secilen) + " cm arayla"
                    + (s.GergiSira > 0 ? "; gergi " + s.GergiSira.ToString(CultureInfo.InvariantCulture) + " sıra — " + KiCm(s.GergiAralik) + " cm arayla" : "; payandalı")),
                (b / 2.0 + 50.0, yE0 + hE / 2.0, "Enine ızgara: " + enine.Ad + " — " + KiCm(s.TabanIzgara.Secilen) + " cm arayla"),
                (xT + 4.0, yT0 + hT / 2.0, "Boyuna taşıyıcı: 2 x " + a.Tasiyici.Ad),
                (xT + 3.0, hv * 0.40, "Çift " + KiDikmeKisa(a, s.Kule, s.BagSayisi).ToLower(CultureInfo.GetCultureInfo("tr-TR")) + " — " + KiCm(s.Dikme.Secilen) + " cm arayla")
            };
            KiAdlar(c, xR + 60.0, yK1 + 2.0, adlar);
            KiDetayBaslik(c, 0, -75.0 / f, "K" + k.TipNo.ToString(CultureInfo.InvariantCulture) + " KİRİŞ KALIBI KESİTİ (1/20)");
            return c.OY - 95.0;
        }

        /// <summary>Kolon / perde kalıbı: plan kesiti (1/20) ve görünüş (1/50). Dönen: detayın altı.</summary>
        private double KiDetayKolon(KiCizer c, double ox, double oyUst, double f, KalipIskelesiAyar a, KiKolonEleman k)
        {
            KiKolonSonuc s = k.Sonuc;
            double b = k.BCm, hd = Math.Min(k.HCm, 160.0);
            bool kesik = k.HCm > hd + 1.0;
            double tL = Math.Round(Math.Pow(12.0 * a.Levha.I / 1000.0, 1.0 / 3.0)) / 10.0;
            bool h20 = KiH20(a.KolonDikey);
            double dW = h20 ? 8.0 : 5.0, dD = h20 ? 20.0 : 10.0;
            double kT = 10.0;
            string kLayer = KiCelikKesit(a.Kusak) ? LayerKiCelik : LayerKiAhsap;
            double disY = b / 2.0 + tL + dD + kT, disX = hd / 2.0 + tL + dD + kT;
            c.F = f; c.OX = ox + 60.0 + (disX + 20.0) * f; c.OY = oyUst - 50.0 - (disY + 14.0) * f;

            c.Dolu(c.Kutu(-hd / 2.0, -b / 2.0, hd, b, LayerKiBeton), LayerKiBeton);
            if (kesik)
            {
                c.Kutu(-hd / 2.0, -b / 2.0 - tL, hd, tL, LayerKiAhsap);
                c.Kutu(-hd / 2.0, b / 2.0, hd, tL, LayerKiAhsap);
            }
            else c.Kutu(-hd / 2.0 - tL, -b / 2.0 - tL, hd + 2.0 * tL, b + 2.0 * tL, LayerKiAhsap);
            // Dikey kirişler
            var xs = KalipIskelesiHesap.Diz(hd / 100.0, s.Dikey.Secilen, Math.Min(0.06, hd / 400.0)).Select(v => v * 100.0 - hd / 2.0).ToList();
            foreach (double x in xs)
            {
                c.Kutu(x - dW / 2.0, b / 2.0 + tL, dW, dD, LayerKiAhsap);
                c.Kutu(x - dW / 2.0, -b / 2.0 - tL - dD, dW, dD, LayerKiAhsap);
            }
            if (!kesik)
                foreach (double yy in KalipIskelesiHesap.Diz(b / 100.0, s.Dikey.Secilen, Math.Min(0.06, b / 400.0)).Select(v => v * 100.0 - b / 2.0))
                {
                    c.Kutu(hd / 2.0 + tL, yy - dW / 2.0, dD, dW, LayerKiAhsap);
                    c.Kutu(-hd / 2.0 - tL - dD, yy - dW / 2.0, dD, dW, LayerKiAhsap);
                }
            // Kuşaklar ve gergiler
            double uzX = kesik ? hd / 2.0 : disX + 14.0;
            c.Kutu(-uzX, b / 2.0 + tL + dD, 2.0 * uzX, kT, kLayer);
            c.Kutu(-uzX, -disY, 2.0 * uzX, kT, kLayer);
            var gx = new List<double>();
            if (kesik)
            {
                for (double x = -hd / 2.0 + 25.0; x <= hd / 2.0 - 10.0; x += s.Gergi.Secilen * 100.0) gx.Add(x);
            }
            else
            {
                double xg = disX + 6.0;
                gx.Add(-xg); gx.Add(xg);
                int ic = Math.Max(0, (int)Math.Ceiling(2.0 * xg / (s.Gergi.Secilen * 100.0) - 1e-6) - 1);
                for (int i = 1; i <= ic; i++) gx.Add(-xg + 2.0 * xg * i / (ic + 1.0));
                double uzY = disY + 14.0, yg = disY + 6.0;
                c.Kutu(hd / 2.0 + tL + dD, -uzY, kT, 2.0 * uzY, kLayer);
                c.Kutu(-disX, -uzY, kT, 2.0 * uzY, kLayer);
                foreach (int yon in new[] { -1, 1 })
                {
                    c.Cizgi(-disX - 5.0, yon * yg, disX + 5.0, yon * yg, LayerKiCelik);
                    c.Kutu(-disX - 6.0, yon * yg - 4.0, 1.5, 8.0, LayerKiCelik);
                    c.Kutu(disX + 4.5, yon * yg - 4.0, 1.5, 8.0, LayerKiCelik);
                }
            }
            foreach (double x in gx)
            {
                c.Cizgi(x, -disY - 5.0, x, disY + 5.0, LayerKiCelik);
                c.Kutu(x - 4.0, disY + 3.5, 8.0, 1.5, LayerKiCelik);
                c.Kutu(x - 4.0, -disY - 5.0, 8.0, 1.5, LayerKiCelik);
            }
            if (kesik)
            {
                foreach (int yon in new[] { -1, 1 })
                    c.Poli(new[] { (yon * hd / 2.0, -disY - 8.0), (yon * hd / 2.0, -6.0), (yon * hd / 2.0 - 4.0, -2.0), (yon * hd / 2.0 + 4.0, 2.0), (yon * hd / 2.0, 6.0), (yon * hd / 2.0, disY + 8.0) }, false, LayerKiDetayInce);
                if (gx.Count >= 2) c.Olcu(gx[0], disY + 5.0, gx[1], disY + 5.0, 20.0, KiCm(s.Gergi.Secilen));
            }
            if (xs.Count >= 2) c.Olcu(xs[0], -disY - 5.0, xs[1], -disY - 5.0, -20.0, KiCm(xs[1] - xs[0] > 0 ? (xs[1] - xs[0]) / 100.0 : s.Dikey.Secilen));

            double xYazi = (kesik ? hd / 2.0 : disX + 14.0) + 30.0;
            var adlar = new List<(double, double, string)>
            {
                (hd / 2.0 - 6.0, 0, k.Perde ? "Betonarme perde, t = " + b.ToString("0", CultureInfo.InvariantCulture) + " cm" : "Betonarme kolon " + b.ToString("0", CultureInfo.InvariantCulture) + " / " + k.HCm.ToString("0", CultureInfo.InvariantCulture) + " cm"),
                (xs.Last(), b / 2.0 + tL + dD / 2.0, "Levha + dikey kiriş: " + a.KolonDikey.Ad + " — en çok " + KiCm(s.Dikey.Secilen) + " cm arayla"),
                (uzX - 8.0, b / 2.0 + tL + dD + kT / 2.0, "Kuşak: " + a.Kusak.Ad + " — düşeyde " + KiCm(s.Kusak.Secilen) + " cm arayla, " + s.KusakAdet.ToString(CultureInfo.InvariantCulture) + " sıra"),
                (gx.Last(), -(b / 2.0 + tL + dD / 2.0), "Gergi: " + a.GergiAd + " — en çok " + KiCm(s.Gergi.Secilen) + " cm arayla")
            };
            KiAdlar(c, xYazi, disY + 10.0, adlar);
            double planAlt = -disY - 14.0 - 40.0 / f;
            KiDetayBaslik(c, 0, planAlt, (k.Perde ? "P" : "S") + k.TipNo.ToString(CultureInfo.InvariantCulture) + (k.Perde ? " PERDE" : " KOLON") + " KALIBI — PLAN KESİTİ (1/20)");
            double planAltMutlak = c.OY + (planAlt - 30.0 / f) * f;

            // Görünüş (1/50)
            double hk = s.YukseklikM * 100.0, wv = hd + 2.0 * (tL + dD);
            c.F = 1.0; c.OX = ox + 60.0 + wv / 2.0 + 60.0; c.OY = planAltMutlak - 50.0 - hk;
            double tabanX = hk / 2.0;
            KiZemin(c, -wv / 2.0 - 40.0, wv / 2.0 + tabanX + 40.0);
            c.Kutu(-wv / 2.0, 0, wv, hk, LayerKiAhsap);
            foreach (double x in xs) c.Cizgi(x, 0, x, hk, LayerKiDetayInce);
            int n = Math.Max(2, s.KusakAdet);
            double adim = (hk - 40.0) / (n - 1);
            for (int i = 0; i < n; i++) c.Kutu(-wv / 2.0 - 12.0, 20.0 + i * adim - 4.0, wv + 24.0, 8.0, kLayer);
            c.Olcu(-wv / 2.0 - 12.0, 20.0, -wv / 2.0 - 12.0, 20.0 + adim, 25.0, (adim).ToString("0", CultureInfo.InvariantCulture));
            c.Olcu(-wv / 2.0 - 12.0, 0, -wv / 2.0 - 12.0, hk, 55.0, "H = " + KiM(s.YukseklikM) + " m");
            c.Cizgi(wv / 2.0 + 12.0, hk * 0.92, wv / 2.0 + tabanX, 0, a.AhsapDikme ? LayerKiAhsap : LayerKiCelik);
            c.Cizgi(wv / 2.0 + 12.0, hk * 0.92 - 8.0, wv / 2.0 + tabanX - 6.0, 0, a.AhsapDikme ? LayerKiAhsap : LayerKiCelik);
            c.Kutu(wv / 2.0 + tabanX - 14.0, 0, 22.0, 4.0, LayerKiDetay);
            c.Yazi(wv / 2.0 + tabanX * 0.55 + 14.0, hk * 0.50, 12.0, "Payanda: " + a.PayandaAd, LayerKiYazi);
            c.Yazi(wv / 2.0 + tabanX * 0.55 + 14.0, hk * 0.50 - 20.0, 12.0, "N = " + KiSayi(s.NPayanda) + " kN  (Nem = " + KiSayi(s.NPayandaEm) + " kN)", LayerKiYazi);
            c.Olcu(wv / 2.0, 0, wv / 2.0 + tabanX, 0, -25.0, tabanX.ToString("0", CultureInfo.InvariantCulture));
            KiDetayBaslik(c, tabanX / 2.0, -75.0, (k.Perde ? "PERDE" : "KOLON") + " KALIBI — GÖRÜNÜŞ (1/50)");
            return c.OY - 95.0;
        }
    }
}
