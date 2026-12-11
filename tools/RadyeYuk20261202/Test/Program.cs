using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
class P {
  static int Main(string[] a) {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    AppDomain.CurrentDomain.AssemblyResolve += (s, e) => { var f = Path.Combine(@"C:Program FilesAutodeskAutoCAD 2027", new AssemblyName(e.Name).Name + ".dll"); return File.Exists(f) ? Assembly.LoadFrom(f) : null; };
    var asm = Assembly.LoadFrom(a[0]);
    var pt = asm.GetType("ST4AksCizCSharp.St4Parser");
    Type tc = null;
    MethodInfo fmt = null;
    int fail = 0;
    for (int i = 1; i < a.Length; i += 3) {
      var model = pt.GetMethod("Parse").Invoke(Activator.CreateInstance(pt), new object[] { a[i] });
      var list = (System.Collections.IEnumerable)model.GetType().GetProperty("SlabFoundations").GetValue(model);
      var sf = list.Cast<object>().First();
      double th = (double)sf.GetType().GetProperty("ThicknessCm").GetValue(sf);
      double q = (double)sf.GetType().GetProperty("LiveLoadKNm2").GetValue(sf);
      double d = (double)sf.GetType().GetProperty("FillLoadKNm2").GetValue(sf);
      string s = $"d={th} Q={q} Dolgu={d}";
      bool ok = Math.Abs(q - double.Parse(a[i+1])) < 1e-9 && Math.Abs(d - double.Parse(a[i+2])) < 1e-9;
      if (!ok) fail++;
      Console.WriteLine((ok ? "PASS " : "FAIL ") + Path.GetFileName(a[i]) + " -> " + s);
    }
    return fail;
  }
}
