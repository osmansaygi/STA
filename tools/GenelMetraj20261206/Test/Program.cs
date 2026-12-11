using ACadSharp; using ACadSharp.IO; using ACadSharp.Entities;
using ST4Yardimci;
using G = ST4Yardimci.GenelMetrajDemir;
Console.OutputEncoding = System.Text.Encoding.UTF8;
// Birim: kat adı çözücüsü
int fail = 0;
void Esit(string metin, string bek) { var r = string.Join(",", G.KatAnahtarlari(metin)); if (r != bek) { fail++; Console.WriteLine($"FAIL kat '{metin}' -> {r} (beklenen {bek})"); } }
Esit("ZEMIN KAT KALIP PLANI (BENZER KATLAR: 1.KAT, 2.KAT)", "Z,N1,N2");
Esit("1. KAT KOLON APLIKASYON PLANI (BENZER KATLAR: 2.KAT)", "N1,N2");
Esit("1.KAT, 2.KAT KOLON DETAYLARI", "N1,N2");
Esit("1. NORMAL KİRİŞ AÇILIMLARI", "N1");
Esit("2. BODRUM KAT KALIP PLANI", "B2");
Esit("BODRUM KAT KİRİŞ AÇILIMLARI", "B1");
Esit("SÜREKLİ TEMEL AÇILIMLARI", "T");
Esit("ÇATI KAT KALIP PLANI", "C");
Esit("CATI KİRİŞ AÇILIMLARI", "C");
Esit("ASMA KAT KALIP PLANI", "A");
Esit("3. NORMAL", "N3"); Esit("SU BASMAN DETAYI", "S"); Esit("SUBASMAN KAT KALIP PLANI", "S");
Esit("MERDİVEN DETAYI", "");
if (G.ElemanBul("1. KAT KOLON APLIKASYON PLANI", new(){"N1"}) != "Kolon / perde") { fail++; Console.WriteLine("FAIL eleman kolon"); }
if (G.ElemanBul("ZEMIN KİRİŞ AÇILIMLARI", new(){"Z"}) != "Kiriş") { fail++; Console.WriteLine("FAIL eleman kiris"); }
if (G.ElemanBul("ZEMIN KAT KALIP PLANI", new(){"Z"}) != "Döşeme") { fail++; Console.WriteLine("FAIL eleman doseme"); }
void Kg(string y, int c, double k) { if (!G.DonatiYazisiKg(y, out int cc, out double kk) || cc != c || Math.Abs(kk - k) > 0.01) { fail++; Console.WriteLine($"FAIL donatı yazısı {y} -> {cc} {kk:0.000}"); } }
Kg("3x17ø10/20 L=250", 10, 3 * 17 * 2.5 * 0.617); Kg("3x2x6%%c12/20 L=380", 12, 36 * 3.8 * 0.88848); Kg("18Ø10/20 L=550", 10, 18 * 5.5 * 0.617);
if (G.DonatiYazisiKg("4 adet/m²", out _, out _) || G.DonatiYazisiKg("P-78, P-79", out _, out _)) { fail++; Console.WriteLine("FAIL donatı olmayan yazı"); }
var sk = G.St4KatKodlari(new[] { "/Story/", "Su basman", "0", "0,0,.3,10", "2. BODRUM", "2B-", "3.7,1,.3,5", "ZEMIN", "Z-", "7,2,.3,5", "1. NORMAL", "1-", "11,3,.3,5", "/Axis data/" });
if (string.Join(" ", sk.Select(p => p.Key + "=" + p.Value)) != "2B=B2 Z=Z 1=N1") { fail++; Console.WriteLine("FAIL st4 kat kodu " + string.Join(" ", sk.Select(p => p.Key + "=" + p.Value))); }
if (G.KatKodundan("1B", null) != "B1" || G.KatKodundan("Z", null) != "Z" || G.KatKodundan("3", null) != "N3" || G.KatKodundan("1B", sk) != null) { fail++; Console.WriteLine("FAIL kat kodu"); }
Console.WriteLine(fail == 0 ? "BIRIM PASS" : $"BIRIM FAIL {fail}");
foreach (var path in args)
{
  var doc = DwgReader.Read(path);
  var yazilar = new List<G.Yazi>(); var cer = new List<G.Cerceve>();
  foreach (var e in doc.Entities)
  {
    if (e is TextEntity t) yazilar.Add(new G.Yazi { X = t.InsertPoint.X, Y = t.InsertPoint.Y, H = t.Height, S = t.Value, Katman = t.Layer.Name });
    else if (e is MText m) yazilar.Add(new G.Yazi { X = m.InsertPoint.X, Y = m.InsertPoint.Y, H = m.Height, S = m.Value, Katman = m.Layer.Name });
    else if (e is LwPolyline pl && (pl.Layer.Name.Contains("SheetView", StringComparison.OrdinalIgnoreCase) || pl.Layer.Name.Contains("IC ANTET", StringComparison.OrdinalIgnoreCase)) && pl.Vertices.Count >= 3)
      cer.Add(new G.Cerceve { MinX = pl.Vertices.Min(p => p.Location.X), MinY = pl.Vertices.Min(p => p.Location.Y), MaxX = pl.Vertices.Max(p => p.Location.X), MaxY = pl.Vertices.Max(p => p.Location.Y), Dis = pl.Layer.Name.Contains("SheetViewOut", StringComparison.OrdinalIgnoreCase), Ic = pl.Layer.Name.Contains("IC ANTET", StringComparison.OrdinalIgnoreCase) });
  }
  var st4 = Environment.GetEnvironmentVariable("GM_ST4");
  var kod = string.IsNullOrEmpty(st4) ? null : G.St4KatKodlari(File.ReadLines(st4, System.Text.Encoding.Latin1));
  if (kod != null) Console.WriteLine("ST4 kat kodları: " + string.Join(" ", kod.Select(p => p.Key + "=" + p.Value)));
  var s = G.Coz(yazilar, cer, kod);
  Console.WriteLine($"=== {Path.GetFileName(path)}: {s.Antetler.Count} antet, toplam tablosu atlanan satır {s.ToplamTabloAtlandi}");
  foreach (var a in s.Antetler)
    Console.WriteLine($"  {(a.Kaynak.Length > 0 ? "*" : "")}[{a.KatYazisi}] {a.Eleman,-14} {a.Ad} {a.Benzer} | tablo {a.Tablo} | " + string.Join(" ", a.Kg.Select(p => $"ø{p.Key}={p.Value:0.00}")) + (a.Hasir > 0 ? $" hasır={a.Hasir:0.00}" : "") + $" | Σ {a.DemirToplam:0.00}");
  foreach (var u in s.Uyarilar) Console.WriteLine("  ! " + u);
  var kk = G.KatKat(s.Antetler);
  foreach (var k in kk) Console.WriteLine($"  KAT {G.KatAdi(k.Kat),-16} " + string.Join(" ", k.Kg.Select(p => $"ø{p.Key}={p.Value:0.0}")) + $" hasır={k.Hasir:0.0} Σ={k.Toplam:0.0}  [{string.Join("; ", k.Eleman.Select(e => e.Key + " " + e.Value.Values.Sum().ToString("0.0")))}]");
  Console.WriteLine($"  GENEL {kk.Sum(k => k.Toplam):0.00} kg");
  foreach (var tt in yazilar.Where(y => G.Fold(y.S).Contains("TOPLAM DEMIR METRAJI")))
    foreach (var lab in yazilar.Where(y => (G.Fold(y.S).Trim() == "TOPLAM (KG)" || G.Fold(y.S).Contains("HASIR DEMIR TOPLAM")) && y.Y < tt.Y && tt.Y - y.Y < 600 && Math.Abs(y.X - tt.X) < 400))
    {
      var v = yazilar.Where(o => Math.Abs(o.Y - lab.Y) < 4 && o.X > lab.X && G.Sayi(o.S, out _)).OrderBy(o => o.X).FirstOrDefault();
      Console.WriteLine($"  CIZIM {lab.S} = {v?.S}");
    }
}
if (Environment.GetEnvironmentVariable("GM_KUTU") is string kutu && args.Length > 0)
{
  var b = kutu.Split(',').Select(double.Parse).ToArray();
  var doc2 = DwgReader.Read(args[0]);
  var sum = new SortedDictionary<int, double>(); int n2 = 0;
  foreach (var e in doc2.Entities)
    if (e is TextEntity t && t.InsertPoint.X >= b[0] && t.InsertPoint.X <= b[1] && t.InsertPoint.Y >= b[2] && t.InsertPoint.Y <= b[3] && G.DonatiYazisiKg(t.Value, out int c, out double k)) { sum[c] = (sum.TryGetValue(c, out var v) ? v : 0) + k; n2++; }
  Console.WriteLine($"YAZI {n2} adet: " + string.Join(" ", sum.Select(p => $"ø{p.Key}={p.Value:0.0}")) + $" Σ={sum.Values.Sum():0.0}");
}
