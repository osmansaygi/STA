using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    public sealed partial class PlanIdDrawingManager
    {
        private const string LayerKolonIz = "KOLON IZ (BEYKENT)";

        /// <summary>Aplikasyon paftası çizilirken o kattaki iz kolonların model (ofsetsiz) izleri; aks seçimi ve aks sınırı için.</summary>
        private List<Geometry> _kolonApplicationIzGeoms;

        private List<Geometry> BuildKolonApplicationIzGeoms(int floorIdx)
        {
            var list = new List<Geometry>();
            var inenler = BuildUstKattanInenKolonlar(floorIdx);
            if (inenler.Count == 0) return list;
            var factory = _ntsDrawFactory ?? NtsGeometryServices.Instance.CreateGeometryFactory();
            foreach (var col in _model.Columns)
            {
                if (col == null || !inenler.TryGetValue(col.ColumnNo, out int srcFloorNo)) continue;
                var srcFloor = _model.Floors.FirstOrDefault(f => f.FloorNo == srcFloorNo);
                if (srcFloor == null) continue;
                Geometry g = GetColumnPolygonForTable(srcFloor, col, 0.0, 0.0, factory);
                if (g != null && !g.IsEmpty) list.Add(g);
            }
            return list;
        }

        /// <summary>
        /// Kolon aplikasyonu: bu katta tanımlı olmayan, üst katta tanımlı ama alt kotu bu katın üst kotunun altına inen
        /// (seviye olarak bu kata giren) kolonlar. colNo → kaynak FloorNo.
        /// </summary>
        private Dictionary<int, int> BuildUstKattanInenKolonlar(int floorIdx)
        {
            var result = new Dictionary<int, int>();
            if (_model?.Floors == null || _model.Columns == null || floorIdx < 0 || floorIdx >= _model.Floors.Count - 1) return result;
            var floor = _model.Floors[floorIdx];
            foreach (var col in _model.Columns)
            {
                if (col == null || result.ContainsKey(col.ColumnNo)) continue;
                bool poly = col.ColumnType == 3;
                int buKat = poly ? ResolvePolygonPositionSectionId(floor.FloorNo, col.ColumnNo) : ResolveColumnSectionId(floor.FloorNo, col.ColumnNo);
                if (buKat > 0) continue;
                for (int k = floorIdx + 1; k < _model.Floors.Count; k++)
                {
                    int fno = _model.Floors[k].FloorNo;
                    int sid = poly ? ResolvePolygonPositionSectionId(fno, col.ColumnNo) : ResolveColumnSectionId(fno, col.ColumnNo);
                    if (sid <= 0) continue;
                    var kotlar = poly ? _model.PolygonColumnKotMFromBinaTabaniByPositionId : _model.ColumnKotMFromBinaTabaniBySectionId;
                    if (kotlar.TryGetValue(sid, out var kot))
                    {
                        double altM = Math.Min(kot.altM, kot.ustM);
                        double ustM = Math.Max(kot.altM, kot.ustM);
                        if (ustM > altM + 1e-6 && altM < floor.ElevationM - 0.01)
                            result[col.ColumnNo] = fno;
                    }
                    break;
                }
            }
            return result;
        }

        /// <summary>Kolon aplikasyonu: üst kattan bu kata inen kolonlar kesikli iz (tarama yok), yalnız isim/boyut etiketi (donatı yazısı yok).</summary>
        private void DrawKolonApplicationIzColumns(Transaction tr, BlockTableRecord btr, int floorIdx, double offsetX, double offsetY)
        {
            var inenler = BuildUstKattanInenKolonlar(floorIdx);
            if (inenler.Count == 0) return;
            EnsurePlanLayer(tr, btr.Database, LayerKolonIz, 3, LineWeight.LineWeight030, useDashed: true);
            int maxColNo = _model.Columns.Count > 0 ? _model.Columns.Max(c => c.ColumnNo) : 0;
            int colPad = GetLabelPadWidth(maxColNo);
            foreach (var col in _model.Columns)
            {
                if (col == null || !inenler.TryGetValue(col.ColumnNo, out int srcFloorNo)) continue;
                var srcFloor = _model.Floors.FirstOrDefault(f => f.FloorNo == srcFloorNo);
                if (srcFloor == null || !_axisService.TryIntersect(col.AxisXId, col.AxisYId, out Point2d axisNode)) continue;
                int sectionId = ResolveColumnSectionId(srcFloorNo, col.ColumnNo);
                int polygonSectionId = ResolvePolygonPositionSectionId(srcFloorNo, col.ColumnNo);
                var dim = sectionId > 0 && _model.ColumnDimsBySectionId.TryGetValue(sectionId, out var d) ? d : (W: 40.0, H: 40.0);
                if (col.ColumnType != 3 && (sectionId <= 0 || !_model.ColumnDimsBySectionId.ContainsKey(sectionId))) continue;
                double hw = dim.W / 2.0, hh = dim.H / 2.0;
                var offsetLocal = col.ColumnType == 2
                    ? ComputeColumnOffsetCircle(col.OffsetXRaw, col.OffsetYRaw)
                    : ComputeColumnOffset(col.OffsetXRaw, col.OffsetYRaw, hw, hh);
                var offsetGlobal = Rotate(offsetLocal, col.AngleDeg);
                var center = new Point2d(axisNode.X + offsetGlobal.X + offsetX, axisNode.Y + offsetGlobal.Y + offsetY);

                Entity iz;
                if (col.ColumnType == 2)
                    iz = new Circle(new Point3d(center.X, center.Y, 0), Vector3d.ZAxis, Math.Max(hw, hh));
                else if (col.ColumnType == 3 && TryGetPolygonColumn(polygonSectionId, center, col.AngleDeg, out var polyPoints))
                    iz = ToPolyline(polyPoints, true);
                else if (col.ColumnType == 3)
                    continue;
                else
                    iz = ToPolyline(BuildRect(center, hw, hh, col.AngleDeg), true);
                iz.Layer = LayerKolonIz;
                AppendEntity(tr, btr, iz);

                Point2d labelRef = GetColumnLabelReferencePoint(center, col.AngleDeg, col.ColumnType, hw, hh, polygonSectionId);
                AppendColumnLabel(tr, btr, labelRef, col.AngleDeg, col.ColumnNo, col.ColumnType, dim, srcFloor, colPad, rebarLabel: false);
            }
        }
    }
}
