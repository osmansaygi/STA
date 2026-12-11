using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection;
class P {
  static void Main(string[] a) {
    string acad = @"C:\Program Files\Autodesk\AutoCAD 2027";
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var f = Path.Combine(acad, new AssemblyName(e.Name).Name + ".dll"); return File.Exists(f) ? Assembly.LoadFrom(f) : null; };
    var asm = Assembly.LoadFrom(a[0]);
    var t = asm.GetType("ST4Yardimci.OtoDonatiRunner");
    var split = t.GetMethod("SplitSpanWithStockAndLap", BindingFlags.NonPublic | BindingFlags.Static);
    var stag = t.GetMethod("SplitSpanStaggered", BindingFlags.NonPublic | BindingFlags.Static);
    foreach (double S in new[] { 1100.0, 1300, 1500, 1800, 2000, 2200, 2290, 2400, 2600, 3000, 3400, 3500, 4200, 5000 })
    foreach (int cap in new[] { 14, 20 })
    {
      var alt = (List<(double, double)>)split.Invoke(null, new object[] { 0.0, S, cap, true, true });
      var ust = (List<(double, double)>)stag.Invoke(null, new object[] { 0.0, S, cap, true, true, cap, true, true });
      string f(List<(double, double)> l) => string.Join(" ", l.Select(x => $"[{x.Item1:0}-{x.Item2:0}]"));
      Console.WriteLine($"S={S} ø{cap}\n  alt {f(alt)}\n  üst {f(ust)}");
    }
  }
}
