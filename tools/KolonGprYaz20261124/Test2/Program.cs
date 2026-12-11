using System; using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Reflection; using System.Text;
class P {
  static int Main(string[] a) {
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    var dllDir = a[0]; var asm = Assembly.LoadFrom(Directory.GetFiles(dllDir, "ST4_Plan_ID_Ciz_2027_*.dll").Last());
    AppDomain.CurrentDomain.AssemblyResolve += (s,e)=>{ var f=Path.Combine(dllDir,new AssemblyName(e.Name).Name+".dll"); return File.Exists(f)?Assembly.LoadFrom(f):null; };
    var yt = asm.GetType("ST4PlanIdCiz.GprKolonDonatiYazici"); var kt = yt.GetNestedType("KirisDegisiklik", BindingFlags.NonPublic|BindingFlags.Public);
    var ea = yt.GetMethod("KirisEtiketAdi", BindingFlags.Static|BindingFlags.NonPublic); foreach (var s in new[]{"sağ üst ila.","sa00f0 00fcst ila.","mon.","göv."}) Console.WriteLine("etiket " + s + " -> " + ea.Invoke(null, new object[]{s}));
    string tmp = Path.Combine(Path.GetTempPath(), "gprkiris.GPR"); File.Copy(a[1], tmp, true);
    // KB-001 tek başına konsol gibi: üst = 4ø14(mon)+1ø12(sağ üst) birleşti → 5ø14 mon, ilave silinir; gövde 4ø12→2ø16
    var d = Activator.CreateInstance(kt);
    kt.GetField("Etiket").SetValue(d, "KB-001");
    ((List<string>)kt.GetField("Anahtarlar").GetValue(d)).AddRange(new[]{"KB-1","KB-01","KB-001"});
    var eski = (IDictionary)kt.GetField("Eski").GetValue(d); var yeni = (IDictionary)kt.GetField("Yeni").GetValue(d);
    eski["mon"]=(4,14); yeni["mon"]=(5,14); eski["sagust"]=(1,12); yeni["sagust"]=(0,0); eski["gov"]=(4,12); yeni["gov"]=(2,16);
    var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(kt)); list.Add(d);
    var uy = new List<string>(); var args = new object[]{ tmp, null, list, uy, null, 0 };
    var m = yt.GetMethods(BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic).First(x=>x.Name=="Yaz" && x.GetParameters().Length==6);
    m.Invoke(null, args);
    Console.WriteLine($"kiris yazilan={args[5]} uyari={string.Join(" | ", uy)}");
    var enc = Encoding.GetEncoding(1254);
    var l0 = enc.GetString(File.ReadAllBytes(a[1])).Split('\n'); var l1 = enc.GetString(File.ReadAllBytes(tmp)).Split('\n');
    int n=0; for (int i=0;i<l0.Length;i++) if (l0[i]!=l1[i]) { n++; Console.WriteLine("- "+l0[i].TrimEnd()); Console.WriteLine("+ "+l1[i].TrimEnd()); }
    Console.WriteLine($"degisen {n}, bayt {new FileInfo(a[1]).Length}->{new FileInfo(tmp).Length}");
    File.Delete((string)args[4]); File.Delete(tmp);
    return (int)args[5]==1 && n==2 ? 0 : 1;
  }
}
