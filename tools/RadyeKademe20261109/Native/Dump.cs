using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;
using ST4AksCizCSharp;

public class DumpProbe
{
    [CommandMethod("MODEL_DUMP")]
    public void Dump()
    {
        string result = Environment.GetEnvironmentVariable("KD_RESULT");
        var m = new St4Parser().Parse(Environment.GetEnvironmentVariable("KD_SOURCE"));
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Base=" + m.BuildingBaseKotu + " HasSub=" + m.HasSubasmanStory + " SubEl=" + m.SubasmanElevationM + " step=" + m.SlabFloorKeyStep);
        foreach (var f in m.Floors) sb.AppendLine("FLOOR " + f.FloorNo + " el=" + f.ElevationM);
        foreach (var t in m.TieBeams) sb.AppendLine($"TB {t.Name} fix={t.FixedAxisId} {t.StartAxisId}-{t.EndAxisId} w={t.WidthCm} h={t.HeightCm} bot={t.BottomKotM}");
        foreach (var c in m.ContinuousFoundations) sb.AppendLine($"CF {c.Name} fix={c.FixedAxisId} {c.StartAxisId}-{c.EndAxisId} w={c.WidthCm} h={c.HeightCm} bot={c.BottomKotBinaGoreCm} tbw={c.TieBeamWidthCm} hat={c.HatilLabelHeightCm}");
        int step = m.SlabFloorKeyStep > 0 ? m.SlabFloorKeyStep : 100;
        foreach (var s in m.Slabs) if (s.SlabId < step) sb.AppendLine($"SUB {s.SlabId} t={s.ThicknessCm} off={s.OffsetFromFloorCm} ax {s.Axis1},{s.Axis2},{s.Axis3},{s.Axis4}");
        File.WriteAllText(result, sb.ToString());
    }
}
