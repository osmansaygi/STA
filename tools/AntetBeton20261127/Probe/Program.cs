using System; using System.IO; using System.Reflection; using System.Runtime.Loader;
class P { static int Main(string[] a) {
  string acad = @"C:\Program Files\Autodesk\AutoCAD 2027";
  string dllDir = Path.GetDirectoryName(a[0]);
  AssemblyLoadContext.Default.Resolving += (c, n) => {
    foreach (var d in new[]{dllDir, acad}) { var p = Path.Combine(d, n.Name + ".dll"); if (File.Exists(p)) return c.LoadFromAssemblyPath(p); }
    return null; };
  var asm = AssemblyLoadContext.Default.LoadFromAssemblyPath(a[0]);
  Type t = null; try { asm.GetTypes(); } catch (ReflectionTypeLoadException e) { foreach (var x in e.Types) if (x != null && x.Name == "PlanIdDrawingManager") t = x; } if (t == null) foreach (var x in asm.GetTypes()) if (x.Name == "PlanIdDrawingManager") t = x;
  var m = t.GetMethod("BuildAntetValues", BindingFlags.NonPublic | BindingFlags.Static);
  for (int i = 1; i < a.Length; i++) {
    object v = m.Invoke(null, new object[]{ a[i] });
    var vt = v.GetType();
    Console.WriteLine(Path.GetFileName(a[i]) + ": CClass=" + vt.GetField("CClass").GetValue(v) + " BClass=" + vt.GetField("BClass").GetValue(v) + " Koord=" + vt.GetField("Koordinat").GetValue(v));
  }
  return 0; } }
