using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// Yatayda yaylı (radiuslu) kiriş ve kapama perdesi: ST4 Beams Data p[15] yay oku (mm, işaretli).
    /// Yay, sabit aks üzerindeki iki aks kesişiminden (kord) geçer; ok kordun ortasından ölçülür.
    /// İşaret: kaçıklıkla aynı yönlenmiş (NormalizeBeamDirection) kordun sol normaline göre; negatif = sol normal tarafı.
    /// </summary>
    public sealed partial class PlanIdDrawingManager
    {
        /// <summary>Yay poligonlaştırma adımı (derece). Çizimde ardışık noktalar bulge'lı yaya çevrilir.</summary>
        private const double BeamArcStepDeg = 3.0;

        /// <summary>Yaylı kirişlerin tepe yönünü (plan, birim vektör) bir kez hesaplar.</summary>
        private void EnsureBeamArcDirs()
        {
            if (_model?.Beams == null) return;
            foreach (var beam in _model.Beams)
            {
                if (beam == null || Math.Abs(beam.ArcSagittaCm) <= 1.0) continue;
                beam.ArcApexDirX = 0.0;
                beam.ArcApexDirY = 0.0;
                if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d a)
                    || !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d b))
                    continue;
                NormalizeBeamDirection(beam.FixedAxisId, ref a, ref b);
                Vector2d d = b - a;
                if (d.Length <= 1.0) continue;
                Vector2d u = d.GetNormal();
                double sgn = beam.ArcSagittaCm < 0 ? 1.0 : -1.0;
                beam.ArcApexDirX = -u.Y * sgn;
                beam.ArcApexDirY = u.X * sgn;
            }
        }

        /// <summary>(a,b) kordu için yay: merkez, yarıçap, a açısı ve a→b işaretli süpürme açısı (rad).</summary>
        private static bool TryBeamArc(BeamInfo beam, Point2d a, Point2d b,
            out Point2d center, out double radius, out double angA, out double sweep, out double apexSide)
        {
            center = default; radius = 0; angA = 0; sweep = 0; apexSide = 0;
            if (beam == null || !beam.IsArc) return false;
            Vector2d d = b - a;
            double c = d.Length;
            if (c <= 1.0) return false;
            Vector2d u = d / c;
            var n = new Vector2d(-u.Y, u.X);
            double h = Math.Abs(beam.ArcSagittaCm);
            apexSide = (n.X * beam.ArcApexDirX + n.Y * beam.ArcApexDirY) >= 0 ? 1.0 : -1.0;
            radius = (c * c / 4.0 + h * h) / (2.0 * h);
            var mid = new Point2d((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5);
            center = mid - n * (apexSide * (radius - h));
            angA = Math.Atan2(a.Y - center.Y, a.X - center.X);
            double theta = 2.0 * Math.Atan2(c * 0.5, radius - h);
            sweep = -apexSide * theta;
            return true;
        }

        /// <summary>Kiriş ekseninden <paramref name="edge"/> (perp yönünde, cm) ötelenmiş kenarın a→b noktaları. Düz kirişte iki nokta.</summary>
        private static List<Point2d> BeamEdgePoints(BeamInfo beam, Point2d a, Point2d b, double edge)
        {
            var pts = new List<Point2d>();
            if (!TryBeamArc(beam, a, b, out Point2d c, out double r, out double angA, out double sweep, out double side))
            {
                Vector2d d = b - a;
                if (d.Length <= 1e-9) { pts.Add(a); pts.Add(b); return pts; }
                Vector2d u = d.GetNormal();
                var perp = new Vector2d(-u.Y, u.X);
                pts.Add(a + perp * edge);
                pts.Add(b + perp * edge);
                return pts;
            }
            double re = Math.Max(1.0, r + side * edge);
            int nSeg = Math.Max(8, (int)Math.Ceiling(Math.Abs(sweep) * 180.0 / Math.PI / BeamArcStepDeg));
            for (int i = 0; i <= nSeg; i++)
            {
                double ang = angA + sweep * i / nSeg;
                pts.Add(new Point2d(c.X + re * Math.Cos(ang), c.Y + re * Math.Sin(ang)));
            }
            return pts;
        }

        /// <summary>Kiriş şeridi kapalı halkası: düzde dikdörtgen (q1..q4), yaylıda yay bandı.</summary>
        private static Coordinate[] BeamBandRing(BeamInfo beam, Point2d a, Point2d b, double upperEdge, double lowerEdge)
        {
            var up = BeamEdgePoints(beam, a, b, upperEdge);
            var lo = BeamEdgePoints(beam, a, b, lowerEdge);
            var coords = new List<Coordinate>(up.Count + lo.Count + 1);
            foreach (var p in up) coords.Add(new Coordinate(p.X, p.Y));
            for (int i = lo.Count - 1; i >= 0; i--) coords.Add(new Coordinate(lo[i].X, lo[i].Y));
            coords.Add(new Coordinate(up[0].X, up[0].Y));
            return coords.ToArray();
        }

        /// <summary>Aks (kord uçları a,b) boyunca gerçek uzunluk: düzde kord, yaylıda yay boyu (cm).</summary>
        private static double BeamAxisLength(BeamInfo beam, Point2d a, Point2d b)
        {
            if (TryBeamArc(beam, a, b, out _, out double r, out _, out double sweep, out _))
                return r * Math.Abs(sweep);
            return (b - a).Length;
        }

        /// <summary>Aks üzerinde a'dan t (0..1) oranındaki nokta ve teğet yön; edge = perp yönünde öteleme.</summary>
        private static Point2d BeamAxisPointAt(BeamInfo beam, Point2d a, Point2d b, double t, double edge, out Vector2d tangent)
        {
            if (TryBeamArc(beam, a, b, out Point2d c, out double r, out double angA, out double sweep, out double side))
            {
                double ang = angA + sweep * t;
                double re = Math.Max(1.0, r + side * edge);
                double sg = sweep >= 0 ? 1.0 : -1.0;
                tangent = new Vector2d(-Math.Sin(ang) * sg, Math.Cos(ang) * sg);
                return new Point2d(c.X + re * Math.Cos(ang), c.Y + re * Math.Sin(ang));
            }
            Vector2d d = b - a;
            tangent = d.Length > 1e-9 ? d.GetNormal() : new Vector2d(1, 0);
            var perp = new Vector2d(-tangent.Y, tangent.X);
            return a + d * t + perp * edge;
        }
        /// <summary>
        /// Döşemenin bir kenarı yaylı kiriş/perdenin korduysa (kirişin sabit + iki uç aksı döşeme akslarındaysa)
        /// kord ile yay ekseni arasındaki dilimi döşemeye ekler (yay içe bakıyorsa çıkarır).
        /// </summary>
        private NetTopologySuite.Geometries.Polygon SlabPolyWithArcEdges(SlabInfo slab, Polygon quad, double offsetX, double offsetY, GeometryFactory factory)
        {
            if (slab == null || quad == null || quad.IsEmpty || factory == null || _model?.Beams == null) return quad;
            int floorNo = GetSlabFloorNo(slab.SlabId);
            Polygon result = quad;
            foreach (var beam in _model.Beams)
            {
                if (beam == null || !beam.IsArc) continue;
                if (GetBeamFloorNo(beam.BeamId) != floorNo) continue;
                if (!SlabHasAxis(slab, beam.FixedAxisId) || !SlabHasAxis(slab, beam.StartAxisId) || !SlabHasAxis(slab, beam.EndAxisId)) continue;
                if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d p1)
                    || !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d p2)) continue;
                var a = new Point2d(p1.X + offsetX, p1.Y + offsetY);
                var b = new Point2d(p2.X + offsetX, p2.Y + offsetY);
                var pts = BeamEdgePoints(beam, a, b, 0.0);
                if (pts.Count < 3) continue;
                var coords = new Coordinate[pts.Count + 1];
                for (int i = 0; i < pts.Count; i++) coords[i] = new Coordinate(pts[i].X, pts[i].Y);
                coords[pts.Count] = coords[0];
                try
                {
                    var lune = factory.CreatePolygon(factory.CreateLinearRing(coords));
                    if (lune == null || lune.IsEmpty || !lune.IsValid) continue;
                    var mid = BeamAxisPointAt(beam, a, b, 0.5, 0.0, out _);
                    var chordMid = new Point2d((a.X + b.X) * 0.5, (a.Y + b.Y) * 0.5);
                    var probe = factory.CreatePoint(new Coordinate(chordMid.X + (mid.X - chordMid.X) * 0.25, chordMid.Y + (mid.Y - chordMid.Y) * 0.25));
                    // Kord uçları dörtgen köşesiyle sayısal olarak tam çakışmayabilir; ince tamponla tek poligon kalır.
                    Geometry luneBuf = lune.Buffer(0.2);
                    Geometry g = result.Contains(probe) ? result.Difference(luneBuf) : result.Union(luneBuf);
                    if (g is Polygon gp && !gp.IsEmpty) result = gp;
                    else if (g != null && !g.IsEmpty && KeepLargestPolygon(g) is Polygon kp) result = kp;
                }
                catch { }
            }
            return result;
        }

        private static bool SlabHasAxis(SlabInfo slab, int axisId) =>
            axisId != 0 && (slab.Axis1 == axisId || slab.Axis2 == axisId || slab.Axis3 == axisId || slab.Axis4 == axisId);

        /// <summary>
        /// Yaylı kiriş/perde etiketi: yayın tepesinde, teğet doğrultusunda düz yazı.
        /// <paramref name="inside"/> true ise bandın içinde (perde), değilse dış yüzün hemen dışında (kiriş).
        /// </summary>
        private void DrawArcElementLabel(Transaction tr, BlockTableRecord btr, Database db, BeamInfo beam,
            Point2d a, Point2d b, string text, double heightCm, string layer, bool inside, double gapCm)
        {
            if (!TryBeamArc(beam, a, b, out Point2d c, out double r, out double angA, out double sweep, out double side)) return;
            ComputeBeamEdgeOffsets(beam.OffsetRaw, beam.WidthCm / 2.0, out double upperEdge, out double lowerEdge);
            double r1 = r + side * upperEdge, r2 = r + side * lowerEdge;
            double rOut = Math.Max(r1, r2), rIn = Math.Min(r1, r2);
            double ang = angA + sweep * 0.5;
            double rr = inside ? (rIn + rOut) * 0.5 : rOut + gapCm + heightCm * 0.5;
            var p = new Point3d(c.X + rr * Math.Cos(ang), c.Y + rr * Math.Sin(ang), 0);
            double rot = ang - Math.PI / 2.0;
            while (rot > Math.PI / 2.0 + 1e-9) rot -= Math.PI;
            while (rot <= -Math.PI / 2.0 + 1e-9) rot += Math.PI;
            DrawBeamLabel(tr, btr, db, p, text, heightCm, rot, layer, useMiddleCenter: true);
        }

        /// <summary>Yay ekseninin tepe noktası (kiriş genişliğinin ortası) ve teğet açısı.</summary>
        private static bool TryBeamArcApex(BeamInfo beam, Point2d a, Point2d b, out Point2d apexMid, out double tangentRad)
        {
            apexMid = default; tangentRad = 0;
            if (!TryBeamArc(beam, a, b, out Point2d c, out double r, out double angA, out double sweep, out double side)) return false;
            ComputeBeamEdgeOffsets(beam.OffsetRaw, beam.WidthCm / 2.0, out double upperEdge, out double lowerEdge);
            double rm = r + side * (upperEdge + lowerEdge) * 0.5;
            double ang = angA + sweep * 0.5;
            apexMid = new Point2d(c.X + rm * Math.Cos(ang), c.Y + rm * Math.Sin(ang));
            tangentRad = ang - Math.PI / 2.0;
            while (tangentRad > Math.PI / 2.0 + 1e-9) tangentRad -= Math.PI;
            while (tangentRad <= -Math.PI / 2.0 + 1e-9) tangentRad += Math.PI;
            return true;
        }

        /// <summary>
        /// Yaylı perdeyi açılım (kapama detayı / perde kopyası) için düzleştirir: yay ekseni kord doğrultusunda
        /// a noktasından başlayan, yay boyu uzunluğunda doğruya açılır. Yay uçlarının ötesi teğet doğrultusunda
        /// rijit taşınır (teğet devam eden kolon/perde düz kalır).
        /// </summary>
        private static Geometry StraightenArcGeometry(Geometry g, BeamInfo beam, Point2d a, Point2d b)
        {
            if (g == null || g.IsEmpty) return g;
            if (!TryBeamArc(beam, a, b, out Point2d c, out double r, out double angA, out double sweep, out double side)) return g;
            Vector2d u = (b - a).GetNormal();
            var n = new Vector2d(-u.Y, u.X);
            double sg = sweep >= 0 ? 1.0 : -1.0;
            double total = Math.Abs(sweep);
            double arcLen = r * total;
            // Uç teğetleri (a→b yönünde) ve "perp" karşılığı radyal yönler.
            var tA = new Vector2d(-Math.Sin(angA) * sg, Math.Cos(angA) * sg);
            var nA = new Vector2d(Math.Cos(angA) * side, Math.Sin(angA) * side);
            double angB = angA + sweep;
            var tB = new Vector2d(-Math.Sin(angB) * sg, Math.Cos(angB) * sg);
            var nB = new Vector2d(Math.Cos(angB) * side, Math.Sin(angB) * side);
            Coordinate Map(Coordinate p)
            {
                double dx = p.X - c.X, dy = p.Y - c.Y;
                double rho = Math.Sqrt(dx * dx + dy * dy);
                double delta = (Math.Atan2(dy, dx) - angA) * sg;
                double lo = total * 0.5 - Math.PI;
                while (delta < lo) delta += 2.0 * Math.PI;
                while (delta >= lo + 2.0 * Math.PI) delta -= 2.0 * Math.PI;
                double s, e;
                if (delta < 0.0)
                {
                    var v = new Vector2d(p.X - a.X, p.Y - a.Y);
                    s = v.DotProduct(tA); e = v.DotProduct(nA);
                }
                else if (delta > total)
                {
                    var v = new Vector2d(p.X - b.X, p.Y - b.Y);
                    s = arcLen + v.DotProduct(tB); e = v.DotProduct(nB);
                }
                else { s = r * delta; e = (rho - r) * side; }
                return new Coordinate(a.X + u.X * s + n.X * e, a.Y + u.Y * s + n.Y * e);
            }
            try
            {
                Geometry dense = NetTopologySuite.Densify.Densifier.Densify(g, 4.0);
                Geometry mapped = MapGeometryCoords(dense, Map);
                if (mapped == null || mapped.IsEmpty) return g;
                Geometry simp = NetTopologySuite.Simplify.DouglasPeuckerSimplifier.Simplify(mapped, 0.05);
                if (simp != null && !simp.IsEmpty) mapped = simp;
                if (!mapped.IsValid) mapped = mapped.Buffer(0);
                return mapped == null || mapped.IsEmpty ? g : mapped;
            }
            catch { return g; }
        }

        private sealed class ArcMapFilter : ICoordinateSequenceFilter
        {
            private readonly Func<Coordinate, Coordinate> _map;
            public ArcMapFilter(Func<Coordinate, Coordinate> map) { _map = map; }
            public bool Done => false;
            public bool GeometryChanged => true;
            public void Filter(CoordinateSequence seq, int i)
            {
                var q = _map(new Coordinate(seq.GetX(i), seq.GetY(i)));
                seq.SetX(i, q.X);
                seq.SetY(i, q.Y);
            }
        }

        private static Geometry MapGeometryCoords(Geometry g, Func<Coordinate, Coordinate> map)
        {
            Geometry copy = g.Copy();
            copy.Apply(new ArcMapFilter(map));
            copy.GeometryChanged();
            return copy;
        }

        /// <summary>Plan ofsetli geometriyi, verilen yaylı perdenin açılım düzlemine düzleştirir (yaylı değilse aynen döner).</summary>
        private Geometry StraightenForArcWall(BeamInfo beam, Geometry g, double offsetX, double offsetY)
        {
            if (beam == null || !beam.IsArc || g == null || g.IsEmpty) return g;
            if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d p1)
                || !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d p2)) return g;
            var a = new Point2d(p1.X + offsetX, p1.Y + offsetY);
            var b = new Point2d(p2.X + offsetX, p2.Y + offsetY);
            NormalizeBeamDirection(beam.FixedAxisId, ref a, ref b);
            return ClipStraightenedArcColumn(StraightenArcGeometry(g, beam, a, b), beam, a, b, _ntsDrawFactory);
        }

        /// <summary>Açılmış (düzleştirilmiş) yaylı perdede uç kolonları perde ucundan bu kadar öteye kadar gösterilir (cm).</summary>
        private const double ArcWallKolonStubCm = 75.0;

        /// <summary>Düzleştirilmiş kolon geometrisini perde uçlarının <see cref="ArcWallKolonStubCm"/> ötesinde keser.</summary>
        private static Geometry ClipStraightenedArcColumn(Geometry g, BeamInfo beam, Point2d a, Point2d b, GeometryFactory factory)
        {
            if (g == null || g.IsEmpty || factory == null) return g;
            if (!TryBeamArc(beam, a, b, out _, out double r, out _, out double sweep, out _)) return g;
            Vector2d u = (b - a).GetNormal();
            var n = new Vector2d(-u.Y, u.X);
            double len = r * Math.Abs(sweep);
            Point2d p0 = a - u * ArcWallKolonStubCm, p1 = a + u * (len + ArcWallKolonStubCm);
            const double w = 5000.0;
            var ring = new[]
            {
                new Coordinate(p0.X + n.X * w, p0.Y + n.Y * w), new Coordinate(p1.X + n.X * w, p1.Y + n.Y * w),
                new Coordinate(p1.X - n.X * w, p1.Y - n.Y * w), new Coordinate(p0.X - n.X * w, p0.Y - n.Y * w),
                new Coordinate(p0.X + n.X * w, p0.Y + n.Y * w)
            };
            try
            {
                var clip = g.Intersection(factory.CreatePolygon(factory.CreateLinearRing(ring)));
                return clip == null || clip.IsEmpty ? g : clip;
            }
            catch { return g; }
        }

        /// <summary>Yaylı perdede bant orta çizgisi boyundan aks (açılım) boyuna çevirme katsayısı; düzde 1.</summary>
        private static double BeamArcAxisLengthFactor(BeamInfo beam, Point2d a, Point2d b)
        {
            if (!TryBeamArc(beam, a, b, out _, out double r, out _, out _, out double side)) return 1.0;
            ComputeBeamEdgeOffsets(beam.OffsetRaw, beam.WidthCm / 2.0, out double upperEdge, out double lowerEdge);
            double rm = r + side * (upperEdge + lowerEdge) * 0.5;
            return rm > 1.0 ? r / rm : 1.0;
        }

        /// <summary>
        /// Açılım/görünüşte elemanın planda yaylı olduğunu gösteren işaret: ölçekli küçük yay + kord çizgisi + ok çizgisi,
        /// "f=" (yay oku), "L=" (kord) ve "R=" (yarıçap) yazıları (cm). <paramref name="xCenter"/> işaretin ortası,
        /// <paramref name="yBase"/> kord çizgisinin kotu. Yaylı değilse çizmez.
        /// </summary>
        private void DrawArcIsareti(Transaction tr, BlockTableRecord btr, BeamInfo beam, double xCenter, double yBase,
            string lineLayer, string textLayer, double maxWidthCm = 110.0, double maxHeightCm = 42.0, double textHeightCm = 6.0)
        {
            if (tr == null || btr == null || beam == null || !beam.IsArc) return;
            if (!_axisService.TryIntersect(beam.FixedAxisId, beam.StartAxisId, out Point2d a)
                || !_axisService.TryIntersect(beam.FixedAxisId, beam.EndAxisId, out Point2d b)) return;
            if (!TryBeamArc(beam, a, b, out _, out double r, out _, out double sweep, out _)) return;
            double chord = (b - a).Length;
            double f = Math.Abs(beam.ArcSagittaCm);
            double scale = Math.Min(maxWidthCm / chord, maxHeightCm / f);
            double w = chord * scale, h = f * scale;
            var db = btr.Database;
            try { EnsurePlanLayer(tr, db, lineLayer, 3, LineWeight.LineWeight020, useDashed: false); } catch { }
            try { EnsurePlanLayer(tr, db, textLayer, 1, LineWeight.LineWeight020, useDashed: false); } catch { }
            var pl = new Polyline();
            pl.SetDatabaseDefaults();
            // Soldan sağa, yukarı bombeli yay (saat yönü → negatif bulge), sonra kord.
            pl.AddVertexAt(0, new Autodesk.AutoCAD.Geometry.Point2d(xCenter - w * 0.5, yBase), -Math.Tan(Math.Abs(sweep) / 4.0), 0, 0);
            pl.AddVertexAt(1, new Autodesk.AutoCAD.Geometry.Point2d(xCenter + w * 0.5, yBase), 0, 0, 0);
            pl.Closed = true;
            pl.Layer = lineLayer;
            AppendEntity(tr, btr, pl);
            var ok = new Line(new Point3d(xCenter, yBase, 0), new Point3d(xCenter, yBase + h, 0));
            ok.SetDatabaseDefaults();
            ok.Layer = textLayer;
            AppendEntity(tr, btr, ok);
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            DrawBeamLabel(tr, btr, db, new Point3d(xCenter + 3.0, yBase + h * 0.5, 0),
                string.Format(ci, "f={0:0}", f), textHeightCm, 0.0, textLayer, bottomLeftAligned: true);
            string alt = string.Format(ci, "YAY  L={0:0}  R={1:0}", chord, r);
            DrawBeamLabel(tr, btr, db, new Point3d(xCenter - EstimateTextWidthCm(alt, textHeightCm) * 0.5, yBase - 0.35 * textHeightCm, 0),
                alt, textHeightCm, 0.0, textLayer, bottomLeftAligned: true, topAligned: true);
        }

    }
}
