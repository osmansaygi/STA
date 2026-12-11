using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text;
class P {
  static int Main(string[] a) {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    var dllDir = a[0]; var asm = Assembly.LoadFrom(Directory.GetFiles(dllDir, "ST4_Plan_ID_Ciz_2027_*.dll").OrderBy(x=>x).Last());
    AppDomain.CurrentDomain.AssemblyResolve += (s,e)=>{ var f=Path.Combine(dllDir,new AssemblyName(e.Name).Name+".dll"); return File.Exists(f)?Assembly.LoadFrom(f):null; };
    var kt = asm.GetType("ST4PlanIdCiz.KolonDonatiTableDrawer"); var yt = asm.GetType("ST4PlanIdCiz.GprKolonDonatiYazici"); var dt = yt.GetNestedType("Degisiklik", BindingFlags.NonPublic|BindingFlags.Public);
    int fail=0;
    foreach (var (file, key, yeni) in new[]{ (a[1], "SZ-01", "8ø16"), (a[2], "SC-001", "160ø12+40ø16") }) {
      string tmp = Path.Combine(Path.GetTempPath(), "gprtest_"+Path.GetFileName(file)); File.Copy(file, tmp, true);
      var parse = kt.GetMethod("ParseKolonBetonarmeKonumlari");
      var args = new object[]{ tmp, null, null }; var data = (IDictionary)parse.Invoke(null, args); var konum=(IDictionary)args[1];
      Console.WriteLine($"{Path.GetFileName(file)}: {data.Count} anahtar, konum {konum.Count}; ornek: {string.Join(",", data.Keys.Cast<string>().Take(6))}");
      if (!data.Contains(key)) { Console.WriteLine("ANAHTAR YOK "+key); fail++; continue; }
      dynamic t = data[key]; string eski = t.Item2; Console.WriteLine($"  {key} eski='{eski}' konum={konum[key]}");
      var d = Activator.CreateInstance(dt); dt.GetField("Anahtar").SetValue(d,key); dt.GetField("EskiDonati").SetValue(d,eski); dt.GetField("YeniDonati").SetValue(d,yeni);
      var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(dt)); list.Add(d);
      var uy = new List<string>(); var yargs = new object[]{ tmp, list, uy, null };
      int n = (int)yt.GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).First(x => x.Name == "Yaz" && x.GetParameters().Length == 4).Invoke(null, yargs);
      Console.WriteLine($"  yazilan={n} yedek={yargs[3]} uyari={string.Join(" | ", uy)}");
      var b0 = File.ReadAllBytes(file); var b1 = File.ReadAllBytes(tmp);
      var l0 = Encoding.GetEncoding(1254).GetString(b0).Split('\n'); var l1 = Encoding.GetEncoding(1254).GetString(b1).Split('\n');
      Console.WriteLine($"  satir {l0.Length}->{l1.Length}, bayt {b0.Length}->{b1.Length}");
      for (int i=0;i<Math.Min(l0.Length,l1.Length);i++) if (l0[i]!=l1[i]) { Console.WriteLine("  - "+l0[i].TrimEnd()); Console.WriteLine("  + "+l1[i].TrimEnd()); }
      var data2 = (IDictionary)kt.GetMethod("ParseKolonBetonarmeFromFile", new[]{typeof(string), typeof(string).MakeByRefType()}).Invoke(null, new object[]{tmp,null});
      dynamic t2 = data2[key]; Console.WriteLine($"  yeniden okunan='{t2.Item2}' etriye='{t2.Item3}' (onceki etriye '{t.Item3}') anahtar {data.Count}->{data2.Count}");
      if ((string)t2.Item2 != yeni || data2.Count != data.Count) fail++;
      if (!File.Exists((string)yargs[3]) || !File.ReadAllBytes((string)yargs[3]).SequenceEqual(b0)) { Console.WriteLine("  YEDEK HATALI"); fail++; }
      File.Delete((string)yargs[3]); File.Delete(tmp);
    }
    Console.WriteLine(fail==0?"PASS":"FAIL "+fail); return fail;
  }
}
