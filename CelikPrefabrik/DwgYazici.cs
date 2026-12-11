using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CSMath;
using CelikCati;
using Color = ACadSharp.Color;

namespace CelikPrefabrik
{
    /// <summary>Çizim modelini AutoCAD DWG (2018 biçimi) olarak yazar.</summary>
    public static class DwgYazici
    {
        public const string OlcuStil = "CELIK PREFABRIK OLCU (BEYKENT)";
        public static void Yaz(Cizim tum, string yol)
        {
            var doc = new CadDocument(ACadVersion.AC1032);
            // model sekmesinde açılsın (TILEMODE=1); birim örnek paftayla ve diğer BEYKENT çizimleriyle aynı
            doc.Header.ShowModelSpace = true;
            doc.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
            var stil = new TextStyle("YAZI (BEYKENT)") { Filename = "bahnschrift.ttf" };   // Plan / Yardımcı ile aynı yazı stili adı
            doc.TextStyles.Add(stil);
            // Plan ID / Yardımcı ile aynı yazı karakteri: TrueType aile adı stilin ACAD XData kaydında (yalnız dosya adı düz Bahnschrift açar)
            if (!doc.AppIds.TryGetValue("ACAD", out var acad)) { acad = new AppId("ACAD"); doc.AppIds.Add(acad); }
            stil.ExtendedData.Add(acad, new ACadSharp.XData.ExtendedData(new ACadSharp.XData.ExtendedDataRecord[]
                { new ACadSharp.XData.ExtendedDataString("Bahnschrift Light Condensed"), new ACadSharp.XData.ExtendedDataInteger32(0) }));
            // Plan ID ile aynı çizgi tipi ölçeği ve DASHED tanımı (0,5 / -0,25 x LTSCALE 10 = 5 / 2,5 cm)
            doc.Header.LineTypeScale = 10;
            var dashed = new LineType("DASHED") { Description = "Dashed __ __ __ __ __ __ __ __ __ __ __ __ __ _" };
            dashed.AddSegment(new LineType.Segment { Length = 0.5 });
            dashed.AddSegment(new LineType.Segment { Length = -0.25 });
            doc.LineTypes.Add(dashed);
            var olcuStil = OlcuStilleri(doc, stil);
            var katman = new Dictionary<string, Layer>();
            foreach (var k in Katmanlar.Hepsi)
            {
                var l = new Layer(k.Ad) { Color = new Color(k.Aci), LineWeight = (LineweightType)k.Kalinlik };
                if (k.Kesik) l.LineType = dashed;
                doc.Layers.Add(l);
                katman[k.Ad] = l;
            }
            Layer KatmanAl(Layer kaynak)
            {
                if (katman.TryGetValue(kaynak.Name, out var l)) return l;
                if (!doc.Layers.TryGetValue(kaynak.Name, out l))
                {
                    l = new Layer(kaynak.Name) { Color = kaynak.Color, LineWeight = kaynak.LineWeight };
                    doc.Layers.Add(l);
                }
                return katman[kaynak.Name] = l;
            }
            int olcuNo = 0;
            foreach (var o in tum.Ogeler)
            {
                if (o.K.Sablon) continue;   // şablon öğelerinin önizleme kopyası: DWG'ye aslı yazılır
                if (o is OSablon sb) { SablonYaz(doc, sb, stil, KatmanAl, Path.GetFileNameWithoutExtension(yol)); continue; }
                Entity e = o switch
                {
                    OCizgi c => new Line(new XYZ(c.X1, c.Y1, 0), new XYZ(c.X2, c.Y2, 0)),
                    OCoklu c => Coklu(c),
                    ODaire d => new Circle { Center = new XYZ(d.X, d.Y, 0), Radius = d.R },
                    OYazi y => Yazi(y, stil),
                    OOlcu m => Olcu(m, olcuStil),
                    _ => null,
                };
                if (e == null) continue;
                if (!katman.TryGetValue(o.K.Ad, out var kl)) { kl = new Layer(o.K.Ad) { Color = new Color(o.K.Aci), LineWeight = (LineweightType)o.K.Kalinlik }; if (o.K.Kesik) kl.LineType = dashed; doc.Layers.Add(kl); katman[o.K.Ad] = kl; }
                e.Layer = kl;
                if (o.K.Kesik && !string.Equals(e.Layer.LineType?.Name, "DASHED", StringComparison.OrdinalIgnoreCase)) e.LineType = dashed;   // öğe bazında kesikli (kesit çizgisi)
                doc.Entities.Add(e);
                if (e is Dimension dm)
                {
                    dm.LineSpacingStyle = LineSpacingStyleType.AtLeast; dm.LineSpacingFactor = 1;
                    OlcuBlogu(doc, dm, (OOlcu)o, e.Layer, stil, ++olcuNo);
                }
            }
            // açılışta tüm pafta görünsün (ZOOM E gerekmesin)
            var s = tum.Sinir();
            var vp = doc.VPorts.FirstOrDefault(v => v.Name.Equals("*Active", StringComparison.OrdinalIgnoreCase));
            if (vp != null)
            {
                vp.Center = new XY((s.X0 + s.X1) / 2, (s.Y0 + s.Y1) / 2);
                vp.AspectRatio = 2.0;
                vp.ViewHeight = Math.Max(s.Y1 - s.Y0, (s.X1 - s.X0) / vp.AspectRatio) * 1.05;
            }
            using var fs = File.Create(yol);
            using var w = new DwgWriter(fs, doc);
            w.Write();
        }

        /// <summary>Kullanıcının çelik antet şablonundaki öğeler birebir kopyalanır (konum: sütun sol alt köşesi; yazılar pafta bilgileriyle).</summary>
        private static void SablonYaz(CadDocument doc, OSablon sb, TextStyle stil, Func<Layer, Layer> katmanAl, string kod)
        {
            var (rx, ry) = CelikAntet.Referans;
            var degis = new Dictionary<string, string>(sb.Degis ?? new());
            if (!string.IsNullOrWhiteSpace(kod) && !(degis.TryGetValue("SB_PROJE", out var pv) && pv == "1")) degis["SB_EMN"] = kod.ToUpperInvariant();
            doc.LineTypes.TryGetValue("ByLayer", out var lt);
            foreach (var kaynak in CelikAntet.Ogeler())
            {
                try
                {
                    if (kaynak.Clone() is not Entity e) continue;
                    e = CelikAntet.Tasi(e, sb.Dx - rx, sb.Dy - ry);
                    e.Layer = katmanAl(kaynak.Layer);
                    if (lt != null) e.LineType = lt;
                    if (e is TextEntity t)
                    {
                        t.Style = stil;
                        string yeni = CelikAntet.Degis(t.Value, degis);
                        bool hizali = t.HorizontalAlignment != TextHorizontalAlignment.Left || t.VerticalAlignment != TextVerticalAlignmentType.Baseline;
                        if (hizali && !string.IsNullOrWhiteSpace(yeni))
                        {
                            // hizalı yazıların hepsi aynı hizalı MTEXT yazılır: TEXT'in başlangıç noktası şablonun eski font ve metnine göre olduğundan yazılar sağa sola kayar
                            double sinir = t.HorizontalAlignment == TextHorizontalAlignment.Right ? 0 : Math.Abs(((TextEntity)kaynak).AlignmentPoint.X - 38291.8) < 6 ? 250 : 0;   // değer sütunu (hücre 263 birim)
                            double yuk = t.Height; if (sinir > 0 && yeni.Length * 0.56 * yuk > sinir) yuk = Math.Max(6.5, sinir / (yeni.Length * 0.56));
                            bool orta = t.VerticalAlignment == TextVerticalAlignmentType.Middle || t.HorizontalAlignment == TextHorizontalAlignment.Middle;
                            bool sag = t.HorizontalAlignment == TextHorizontalAlignment.Right; bool sol = t.HorizontalAlignment == TextHorizontalAlignment.Left;
                            e = new MText
                            {
                                Value = yeni.Replace("%%%", "%"), Height = yuk, Style = stil, InsertPoint = t.AlignmentPoint, RectangleWidth = 0, LineSpacingStyle = LineSpacingStyleType.AtLeast, LineSpacing = 1,
                                AttachmentPoint = orta ? (sag ? AttachmentPointType.MiddleRight : sol ? AttachmentPointType.MiddleLeft : AttachmentPointType.MiddleCenter) : (sag ? AttachmentPointType.BottomRight : sol ? AttachmentPointType.BottomLeft : AttachmentPointType.BottomCenter),
                                Color = t.Color,
                            };
                            e.Layer = katmanAl(kaynak.Layer);
                        }
                        else t.Value = yeni;
                    }
                    doc.Entities.Add(e);
                }
                catch (Exception ex) { if (Environment.GetEnvironmentVariable("MER_SABLONDEBUG") == "1") File.AppendAllText("sablondebug.txt", kaynak.GetType().Name + ": " + ex.Message + Environment.NewLine); }
            }
        }

        /// <summary>Plan ID ölçü stilleri (Oruç Reis statik paftasındaki tanımlarla aynı değerler).</summary>
        private static Dictionary<string, DimensionStyle> OlcuStilleri(CadDocument doc, TextStyle stil)
        {
            var d = new Dictionary<string, DimensionStyle>();
            void Yeni(string ad, double txt, double exe, double lfac)
            {
                var s = new DimensionStyle(ad)
                {
                    TextHeight = txt, ArrowSize = 3, TickSize = 3, ScaleFactor = 1, LinearScaleFactor = lfac,
                    ExtensionLineOffset = 3, ExtensionLineExtension = exe, DimensionLineGap = 2,
                    TextVerticalAlignment = DimensionTextVerticalAlignment.Above, DecimalPlaces = 1, Rounding = 0.5,
                    ZeroHandling = ZeroHandling.SuppressDecimalLeadingAndTrailingZeroes,
                    TextInsideHorizontal = false, TextOutsideHorizontal = false, TextOutsideExtensions = true,
                    DimensionLineColor = Color.ByLayer, ExtensionLineColor = Color.ByLayer, TextColor = new Color(7), Style = stil,
                };
                if (lfac >= 10) { s.DecimalPlaces = 0; s.Rounding = 1; }
                doc.DimensionStyles.Add(s);
                d[ad] = s;
            }
            // çizim birimi cm, ölçü yazısı mm (DIMLFAC 10, tam sayı)
            Yeni(OlcuStil, 10, 6, 1);   // ölçü yazısı her zaman açık metin (mm) olarak verilir
            return d;
        }

        /// <summary>
        /// Ölçü bloğu Plan ID ile aynı yapıda kurulur (ACadSharp UpdateBlock yazıyı döndürmüyor, tik yerine ok koyuyor, katman 0 / Standard kullanıyordu):
        /// uzatma çizgileri + ölçü çizgisi + iki 45° tik ölçünün katmanında (ByLayer), yazı ölçüye paralel MTEXT (\A1;, renk 7, YAZI stili),
        /// tanım noktaları Defpoints katmanında.
        /// </summary>
        private static void OlcuBlogu(CadDocument doc, Dimension dm, OOlcu m, Layer katman, TextStyle stil, int no)
        {
            var pr = m.Parcalar();
            if (!doc.Layers.TryGetValue("Defpoints", out var defp)) { defp = new Layer("Defpoints") { Color = new Color(7), PlotFlag = false }; doc.Layers.Add(defp); }
            var br = new BlockRecord("*D" + no);
            br.Flags |= ACadSharp.Blocks.BlockTypeFlags.Anonymous;   // Plan ID ölçü blokları gibi isimsiz (yoksa AUDIT hatası)
            doc.BlockRecords.Add(br);
            foreach (var (x1, y1, x2, y2) in pr.Cizgiler) br.Entities.Add(new Line(new XYZ(x1, y1, 0), new XYZ(x2, y2, 0)) { Layer = katman });
            double tr = pr.TAci * Math.PI / 180;
            br.Entities.Add(new MText
            {
                Value = "\\A1;" + m.Yazi(), Height = m.H, Style = stil, AttachmentPoint = AttachmentPointType.MiddleCenter,
                InsertPoint = new XYZ(pr.TX, pr.TY, 0), AlignmentPoint = new XYZ(Math.Cos(tr), Math.Sin(tr), 0), RectangleWidth = 0,
                LineSpacingStyle = LineSpacingStyleType.AtLeast, LineSpacing = 1, Layer = katman, Color = new Color(7),
            });
            foreach (var (x, y) in new[] { (m.X1, m.Y1), (m.X2, m.Y2), pr.Uclar[1] })
                br.Entities.Add(new ACadSharp.Entities.Point(new XYZ(x, y, 0)) { Layer = defp, Color = Color.ByBlock });
            dm.Block = br;
            dm.TextMiddlePoint = new XYZ(pr.TX, pr.TY, 0);
            dm.AttachmentPoint = AttachmentPointType.MiddleCenter;
        }

        private static Entity Olcu(OOlcu m, Dictionary<string, DimensionStyle> stiller)
        {
            // DXF 10 (tanım noktası): ölçü çizgisinin ikinci uzatma çizgisiyle kesiştiği nokta
            double a = m.Aci * Math.PI / 180, ux = Math.Cos(a), uy = Math.Sin(a), t = (m.X2 - m.LX) * ux + (m.Y2 - m.LY) * uy;
            return new DimensionLinear
            {
            FirstPoint = new XYZ(m.X1, m.Y1, 0),
            SecondPoint = new XYZ(m.X2, m.Y2, 0),
            DefinitionPoint = new XYZ(m.LX + ux * t, m.LY + uy * t, 0),
            Rotation = m.Aci * Math.PI / 180,
            Style = stiller.TryGetValue(m.Stil, out var s) ? s : stiller[OlcuStil],
            // ACadSharp ölçü bloğunu DIMLFAC uygulamadan üretiyor: mm değeri yazı olarak verilir (AutoCAD'da aynı görünür)
            Text = m.Metin ?? "",   // ölçülen değer (stil DIMLFAC 10 → mm); blok yazısı aynı değer
            };
        }

        private static Entity Coklu(OCoklu c)
        {
            if (c.Dolu && c.N.Length > 4)
            {
                // çok köşeli dolgu (kot sembolü çeyrekleri): katı tarama
                var h = new Hatch { IsSolid = true, Pattern = HatchPattern.Solid };
                var yol = new Hatch.BoundaryPath();
                yol.Edges.Add(new Hatch.BoundaryPath.Polyline { IsClosed = true, Vertices = c.N.Select(n => new XYZ(n.X, n.Y, 0)).ToList() });
                h.Paths.Add(yol);
                return h;
            }
            if (c.Dolu && c.N.Length >= 3)
            {
                // üçgen/dörtgen dolgu: SOLID (köşe sırası 1-2-4-3)
                var s = new Solid
                {
                    FirstCorner = new XYZ(c.N[0].X, c.N[0].Y, 0),
                    SecondCorner = new XYZ(c.N[1].X, c.N[1].Y, 0),
                    ThirdCorner = new XYZ(c.N[^1].X, c.N[^1].Y, 0),
                    FourthCorner = new XYZ(c.N.Length > 3 ? c.N[2].X : c.N[^1].X, c.N.Length > 3 ? c.N[2].Y : c.N[^1].Y, 0),
                };
                return s;
            }
            var pl = new LwPolyline { IsClosed = c.Kapali };
            foreach (var (x, y) in c.N) pl.Vertices.Add(new LwPolyline.Vertex(new XY(x, y)));
            return pl;
        }

        private static Entity Yazi(OYazi y, TextStyle stil)
        {
            if (y.Hiza != 0 || y.Orta)
            {
                // ortalı / sağa yaslı yazı: tek satırlık MTEXT — AutoCAD hizayı kendisi kurar (TEXT'in hizalı konumu açılışta güncellenmiyordu)
                var ap = (y.Orta, y.Hiza) switch
                {
                    (true, 1) => AttachmentPointType.MiddleCenter, (true, 2) => AttachmentPointType.MiddleRight, (true, _) => AttachmentPointType.MiddleLeft,
                    (false, 1) => AttachmentPointType.BottomCenter, (false, 2) => AttachmentPointType.BottomRight, _ => AttachmentPointType.BottomLeft,
                };
                return new MText
                {
                    Value = y.Metin.Replace("\\", "\\\\").Replace("{", "\\{").Replace("}", "\\}"),
                    Height = y.H, Style = stil, AttachmentPoint = ap, AlignmentPoint = new XYZ(Math.Cos(y.Aci * Math.PI / 180), Math.Sin(y.Aci * Math.PI / 180), 0),
                    InsertPoint = new XYZ(y.X, y.Y, 0), RectangleWidth = 0, LineSpacingStyle = LineSpacingStyleType.AtLeast, LineSpacing = 1,   // varsayılan satır aralığı stili AUDIT hatası verir
                };
            }
            var t = new TextEntity
            {
                Value = y.Metin,
                Height = y.H,
                Style = stil,
                Rotation = y.Aci * Math.PI / 180,
                InsertPoint = new XYZ(y.X, y.Y, 0),
            };
            if (y.Hiza != 0 || y.Orta)
            {
                t.HorizontalAlignment = y.Hiza == 1 ? TextHorizontalAlignment.Center : y.Hiza == 2 ? TextHorizontalAlignment.Right : TextHorizontalAlignment.Left;
                t.VerticalAlignment = y.Orta ? TextVerticalAlignmentType.Middle : TextVerticalAlignmentType.Baseline;
                t.AlignmentPoint = new XYZ(y.X, y.Y, 0);
            }
            return t;
        }
    }
}
