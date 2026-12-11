// KALIPKESIT çekirdek testi: Plan ID kalıp DWG'sini ACadSharp ile okur, verilen hatlarda dilimleri yazar.
// Kullanım: Test <dwg> x1 y1 x2 y2 [x1 y1 x2 y2 ...]
using ACadSharp; using ACadSharp.IO; using ACadSharp.Entities; using System.Globalization;
using K = ST4Yardimci.KalipKesitAnaliz;
Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
var doc = DwgReader.Read(args[0]);
var g = new K.Girdi();
List<K.Nokta> Pts(LwPolyline p) => p.Vertices.Select(v => new K.Nokta(v.Location.X, v.Location.Y)).ToList();
K.Yazi Yz(TextEntity t) {
  double w = (t.Value?.Length ?? 0) * t.Height * 0.62;
  double c = Math.Cos(t.Rotation), s = Math.Sin(t.Rotation);
  bool sol = t.HorizontalAlignment == TextHorizontalAlignment.Left && t.VerticalAlignment == TextVerticalAlignmentType.Baseline;
  var anchor = sol ? t.InsertPoint : t.AlignmentPoint;
  double ox = t.HorizontalAlignment switch { TextHorizontalAlignment.Center => 0, TextHorizontalAlignment.Middle => 0, TextHorizontalAlignment.Right => -w/2, _ => w/2 };
  double oy = t.VerticalAlignment switch { TextVerticalAlignmentType.Top => -t.Height/2, TextVerticalAlignmentType.Middle => 0, _ => t.Height/2 };
  return new K.Yazi { Metin = t.Value, X = anchor.X, Y = anchor.Y, Rot = t.Rotation, H = t.Height, Cx = anchor.X + c*ox - s*oy, Cy = anchor.Y + s*ox + c*oy };
}
foreach (var e in doc.Entities) {
  string L = e.Layer.Name.ToUpperInvariant();
  if (e is Line ln && L == "KIRIS (BEYKENT)") g.Kiris.Add(new K.Parca(ln.StartPoint.X, ln.StartPoint.Y, ln.EndPoint.X, ln.EndPoint.Y));
  else if (e is LwPolyline pl) {
    var p = Pts(pl);
    if (L == "KIRIS (BEYKENT)") { for (int i = 0; i + 1 < p.Count + (pl.IsClosed ? 1 : 0); i++) g.Kiris.Add(new K.Parca(p[i].X, p[i].Y, p[(i+1)%p.Count].X, p[(i+1)%p.Count].Y)); }
    else if (L == "KOLON (BEYKENT)") g.Kolon.Add(p);
    else if (L == "PERDE (BEYKENT)") g.Perde.Add(p);
    else if (L == "KALIP BOSLUK (BEYKENT)") g.Bosluk.Add(p);
    else if (L == "MERDIVEN (BEYKENT)") g.Merdiven.Add(p);
    else if (L == "KAT SINIRI (BEYKENT)") g.KatSiniri.Add(p);
  }
  else if (e is TextEntity t) {
    if (L == "KIRIS ISMI (BEYKENT)") g.KirisIsmi.Add(Yz(t));
    else if (L == "KOLON ISMI (BEYKENT)") g.KolonIsmi.Add(Yz(t));
    else if (L == "PERDE ISMI (BEYKENT)") g.PerdeIsmi.Add(Yz(t));
    else if (L == "DOSEME ISMI (BEYKENT)") g.DosemeIsmi.Add(Yz(t));
    else if (L == "KOT YAZI (BEYKENT)") g.KotYazi.Add(Yz(t));
  }
}
Console.WriteLine($"kiris={g.Kiris.Count} kolon={g.Kolon.Count} perde={g.Perde.Count} bosluk={g.Bosluk.Count} kat={g.KatSiniri.Count} kirisIsmi={g.KirisIsmi.Count} doseme={g.DosemeIsmi.Count} kot={g.KotYazi.Count}");
for (int i = 1; i + 3 < args.Length; i += 4) {
  var a = new K.Nokta(double.Parse(args[i]), double.Parse(args[i+1])); var b = new K.Nokta(double.Parse(args[i+2]), double.Parse(args[i+3]));
  var sw = System.Diagnostics.Stopwatch.StartNew();
  var r = K.Hesapla(g, a, b, 0);
  Console.WriteLine($"--- hat ({a.X},{a.Y})-({b.X},{b.Y}) L={r.Uzunluk:0.#} katKotu={r.KatKotuCm}{(r.KatKotuBulundu?"":" (varsayılan)")} {sw.ElapsedMilliseconds} ms");
  foreach (var d in r.Dilimler) Console.WriteLine("  " + d);
  foreach (var u in r.Uyarilar) Console.WriteLine("  ! " + u);
}
