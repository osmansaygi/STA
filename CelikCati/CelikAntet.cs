using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using CSMath;

namespace CelikCati
{
    /// <summary>
    /// BEYKENT çelik antet şablonu (Varliklar/celik_antet.dwg, kullanıcının "CELIK ANTET.dwg" dosyası): sağ sütun tabloları
    /// (yönetmelikler, deprem / zemin parametreleri, malzeme, tork, proje notları, kaynak sembolleri) ve 575 × 300 antet.
    /// DWG'ye öğeler birebir kopyalanır; önizleme / PDF için aynı öğeler çizim modeline çevrilir. Orijin: sütunun sol alt köşesi.
    /// </summary>
    public static class CelikAntet
    {
        private static CadDocument _doc;
        private static (double X, double Y) _ref;
        private static readonly object Kilit = new();
        private static readonly HashSet<string> Atla = new(StringComparer.OrdinalIgnoreCase) { "SheetView", "SheetViewOut", "SHEETSUMMARY-50" };

        /// <summary>Şablonda başka projeye ait değerler (bu projede bilinmeyen deprem / zemin parametreleri) — "—" yazılır.</summary>
        private static readonly HashSet<string> Bilinmeyen = new()
        {
            "37.4082 , 31.8513", "0.308 / 0.073", "0.4785088 / 0.1752", "BKS = 3", "I=1", "DTS = 3", "BYS = 8", "A13 (R=6, D=2.5)", "ZD", "2000.000", "21.43",
        };

        public static CadDocument Sablon()
        {
            lock (Kilit)
            {
                if (_doc != null) return _doc;
                using var s = typeof(CelikAntet).Assembly.GetManifestResourceStream("CelikCati.Antet") ?? throw new InvalidOperationException("Antet şablonu bulunamadı.");
                using var ms = new MemoryStream();
                s.CopyTo(ms); ms.Position = 0;
                var doc = DwgReader.Read(ms);
                // referans: SheetView katmanındaki antet kutusunun (575 genişlik) sol alt köşesi
                var kutu = doc.Entities.OfType<LwPolyline>().Where(p => p.Layer.Name == "SheetView")
                    .Select(p => (X0: p.Vertices.Min(v => v.Location.X), Y0: p.Vertices.Min(v => v.Location.Y), X1: p.Vertices.Max(v => v.Location.X)))
                    .Where(b => b.X1 - b.X0 < 700).OrderBy(b => b.X1 - b.X0).First();
                _ref = (kutu.X0, kutu.Y0);
                _doc = doc;
                return doc;
            }
        }

        public static (double X, double Y) Referans { get { Sablon(); return _ref; } }

        /// <summary>
        /// Şablondan alınan bölümün üst sınırı (sütun tabanından, cm): yalnız antet (0–300) ve kaynak sembolleri (328–609) alınır;
        /// şablonun yönetmelik / deprem / malzeme / tork / proje notları tabloları yerine programın kendi bilgi tablosu konur.
        /// </summary>
        public const double UstSinir = 611;

        private static double EnUstY(Entity e) => e switch
        {
            Line l => Math.Max(l.StartPoint.Y, l.EndPoint.Y),
            LwPolyline p => p.Vertices.Count == 0 ? double.MinValue : p.Vertices.Max(v => v.Location.Y),
            TextEntity t => t.InsertPoint.Y,
            MText m => m.InsertPoint.Y,
            Circle ci => ci.Center.Y + ci.Radius,
            Hatch h => h.Paths.SelectMany(y => y.Edges).SelectMany(ed => ed switch
            {
                Hatch.BoundaryPath.Line hl => new[] { hl.Start.Y, hl.End.Y },
                Hatch.BoundaryPath.Polyline hp => hp.Vertices.Select(v => v.Y).ToArray(),
                _ => Array.Empty<double>(),
            }).DefaultIfEmpty(double.MinValue).Max(),
            _ => double.MinValue,
        };

        /// <summary>Kopyalanacak şablon öğeleri (çerçeve katmanları hariç; logo bloğu patlatılmış; yalnız antet ve kaynak sembolleri).</summary>
        public static IEnumerable<Entity> Ogeler()
        {
            foreach (var e in TumOgeler())
                if (EnUstY(e) - _ref.Y <= UstSinir) yield return e;
        }

        private static IEnumerable<Entity> TumOgeler()
        {
            var doc = Sablon();
            foreach (var e in doc.Entities)
            {
                if ((Atla.Contains(e.Layer.Name) && e is not Line) || e is ACadSharp.Entities.Point) continue;   // çerçeveler bizden; antet içi ayırıcı çizgiler şablondan
                if (e is TextEntity t && (string.IsNullOrWhiteSpace(t.Value) || t.InsertPoint.X < _ref.X - 40)) continue;
                if (e is Insert ins)
                {
                    var tr = ins.GetTransform();
                    bool oteleme = Math.Abs(ins.Rotation) < 1e-9 && Math.Abs(ins.XScale - 1) < 1e-9 && Math.Abs(ins.YScale - 1) < 1e-9;
                    foreach (var be in ins.Block.Entities)
                    {
                        if (be.Clone() is not Entity k) continue;
                        try { if (oteleme) k = Tasi(k, ins.InsertPoint.X, ins.InsertPoint.Y); else k.ApplyTransform(tr); } catch { continue; }
                        yield return k;
                    }
                    continue;
                }
                yield return e;
            }
        }

        /// <summary>
        /// Öğeyi öteler. ACadSharp 3.1 LwPolyline / Hatch için ApplyTransform uygulamadığından köşe noktaları doğrudan kaydırılır.
        /// </summary>
        /// Clone() LwPolyline köşe listesini paylaştığından çoklu çizgi yeni nesne olarak döner (şablonun aslı değişmez).
        public static Entity Tasi(Entity e, double dx, double dy)
        {
            switch (e)
            {
                case LwPolyline p:
                    {
                        var y = new LwPolyline { IsClosed = p.IsClosed, Color = p.Color, LineWeight = p.LineWeight, ConstantWidth = p.ConstantWidth, Elevation = p.Elevation, Layer = p.Layer };
                        foreach (var v in p.Vertices) y.Vertices.Add(new LwPolyline.Vertex(new XY(v.Location.X + dx, v.Location.Y + dy)) { Bulge = v.Bulge, StartWidth = v.StartWidth, EndWidth = v.EndWidth });
                        return y;
                    }
                case Hatch h:
                    foreach (var yol in h.Paths)
                        foreach (var ed in yol.Edges)
                            switch (ed)
                            {
                                case Hatch.BoundaryPath.Line l: l.Start = new XY(l.Start.X + dx, l.Start.Y + dy); l.End = new XY(l.End.X + dx, l.End.Y + dy); break;
                                case Hatch.BoundaryPath.Polyline pl: pl.Vertices = pl.Vertices.Select(v => new XYZ(v.X + dx, v.Y + dy, v.Z)).ToList(); break;
                                case Hatch.BoundaryPath.Arc a: a.Center = new XY(a.Center.X + dx, a.Center.Y + dy); break;
                                case Hatch.BoundaryPath.Ellipse el: el.Center = new XY(el.Center.X + dx, el.Center.Y + dy); break;
                                case Hatch.BoundaryPath.Spline sp:
                                    sp.ControlPoints = sp.ControlPoints.Select(v => new XYZ(v.X + dx, v.Y + dy, v.Z)).ToList();
                                    sp.FitPoints = sp.FitPoints.Select(v => new XY(v.X + dx, v.Y + dy)).ToList();
                                    break;
                            }
                    h.SeedPoints = h.SeedPoints.Select(v => new XY(v.X + dx, v.Y + dy)).ToList();
                    return h;
                case TextEntity t:
                    // ApplyTransform hizalama noktasını taşımıyor (ortalı yazı şablonun eski yerinde kalıyordu)
                    t.InsertPoint = new XYZ(t.InsertPoint.X + dx, t.InsertPoint.Y + dy, t.InsertPoint.Z);
                    t.AlignmentPoint = new XYZ(t.AlignmentPoint.X + dx, t.AlignmentPoint.Y + dy, t.AlignmentPoint.Z);
                    return t;
                default:
                    e.ApplyTransform(Transform.CreateTranslation(new XYZ(dx, dy, 0)));
                    return e;
            }
        }

        /// <summary>Antetin proje adı alanı (SB_EMN): girilen proje adı (yoksa yapı sahibi), kısaysa blok eki; ikisi de boşsa eski davranış (blok ya da program adı).</summary>
        /// <summary>Proje adı ya da yapı sahibi girildi mi (girildiyse DWG antetinde dosya adı yerine o yazılır).</summary>
        public static string ProjeVar(string projeAdi, string yapiSahibi) => !string.IsNullOrWhiteSpace(projeAdi) || !string.IsNullOrWhiteSpace(yapiSahibi) ? "1" : "";

        public static string ProjeAlani(string projeAdi, string yapiSahibi, string blok, string varsayilan)
        {
            var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            string ad = !string.IsNullOrWhiteSpace(projeAdi) ? projeAdi.Trim() : (yapiSahibi ?? "").Trim();
            string blk = string.IsNullOrWhiteSpace(blok) ? "" : blok.Trim().ToUpper(tr) + " BLOK";
            if (ad.Length == 0) return blk.Length > 0 ? blk : varsayilan;
            ad = ad.ToUpper(tr);
            return blk.Length > 0 && ad.Length + blk.Length + 3 <= 30 ? ad + " - " + blk : ad;
        }

        /// <summary>Şablon yazısının bu pafta için değeri.</summary>
        public static string Degis(string m, IReadOnlyDictionary<string, string> degis)
        {
            if (degis != null && degis.TryGetValue(m, out var d)) return d;
            return Bilinmeyen.Contains(m) ? "—" : m;
        }

        /// <summary>Önizleme / PDF için şablonun çizim modeli (orijin: sütun sol alt köşesi). Katmanlar şablon işaretlidir (DWG'ye ayrıca yazılmaz).</summary>
        public static Cizim Model(IReadOnlyDictionary<string, string> degis)
        {
            Sablon();
            var c = new Cizim();
            var katman = new Dictionary<string, Katman>();
            Katman K(Entity e)
            {
                var col = e.Color.IsByLayer ? e.Layer.Color : e.Color;
                string anahtar = e.Layer.Name + "|" + col;
                if (katman.TryGetValue(anahtar, out var k)) return k;
                var (r, g, b) = Rgb(col);
                short lw = (short)Math.Max(13, (int)e.Layer.LineWeight);
                return katman[anahtar] = new Katman(e.Layer.Name, col.IsTrueColor ? (short)7 : col.Index, r, g, b, lw, false, true);
            }
            (double, double) P(XYZ v) => (v.X - _ref.X, v.Y - _ref.Y);
            foreach (var e in Ogeler())
            {
                switch (e)
                {
                    case Line l: { var (a, b) = P(l.StartPoint); var (cc, d) = P(l.EndPoint); c.Ogeler.Add(new OCizgi(K(e), a, b, cc, d)); } break;
                    case LwPolyline pl:
                        c.Ogeler.Add(new OCoklu(K(e), pl.Vertices.Select(v => P(new XYZ(v.Location.X, v.Location.Y, 0))).ToArray(), pl.IsClosed));
                        break;
                    case Arc a:
                        {
                            double s0 = a.StartAngle, s1 = a.EndAngle; if (s1 < s0) s1 += 2 * Math.PI;
                            var n = Enumerable.Range(0, 13).Select(i => s0 + (s1 - s0) * i / 12).Select(t => P(new XYZ(a.Center.X + a.Radius * Math.Cos(t), a.Center.Y + a.Radius * Math.Sin(t), 0))).ToArray();
                            c.Ogeler.Add(new OCoklu(K(e), n, false));
                        }
                        break;
                    case Circle ci: { var (x, y) = P(ci.Center); c.Ogeler.Add(new ODaire(K(e), x, y, ci.Radius)); } break;
                    case TextEntity t:
                        {
                            bool sol = t.HorizontalAlignment == TextHorizontalAlignment.Left && t.VerticalAlignment == TextVerticalAlignmentType.Baseline;
                            var (x, y) = P(sol ? t.InsertPoint : t.AlignmentPoint);
                            int hiza = t.HorizontalAlignment switch { TextHorizontalAlignment.Right => 2, TextHorizontalAlignment.Left => 0, _ => 1 };
                            bool orta = t.VerticalAlignment == TextVerticalAlignmentType.Middle || t.HorizontalAlignment == TextHorizontalAlignment.Middle;
                            c.Ogeler.Add(new OYazi(K(e), x, y, t.Height, Degis(t.Value, degis), t.Rotation * 180 / Math.PI, hiza, orta));
                        }
                        break;
                    case Hatch h:
                        foreach (var yol in h.Paths)
                        {
                            var n = new List<(double, double)>();
                            foreach (var ed in yol.Edges)
                                if (ed is Hatch.BoundaryPath.Polyline hp) n.AddRange(hp.Vertices.Select(v => P(new XYZ(v.X, v.Y, 0))));
                                else if (ed is Hatch.BoundaryPath.Line hl) { n.Add(P(new XYZ(hl.Start.X, hl.Start.Y, 0))); n.Add(P(new XYZ(hl.End.X, hl.End.Y, 0))); }
                            if (n.Count >= 3) c.Ogeler.Add(new OCoklu(K(e), n.ToArray(), true, true));
                        }
                        break;
                }
            }
            return c;
        }

        private static (int, int, int) Rgb(ACadSharp.Color col)
        {
            if (col.IsTrueColor) return (col.R, col.G, col.B);
            return col.Index switch
            {
                1 => (200, 30, 30), 2 => (170, 140, 0), 3 => (20, 140, 50), 4 => (0, 120, 160), 5 => (30, 60, 200), 6 => (160, 30, 160),
                12 => (180, 50, 50), 82 => (90, 150, 90), 152 => (90, 110, 160), 163 => (40, 70, 170), 231 => (150, 100, 120), 253 => (90, 90, 90),
                8 => (120, 120, 120), 9 => (150, 150, 150), _ => (40, 40, 40),
            };
        }
    }
}
