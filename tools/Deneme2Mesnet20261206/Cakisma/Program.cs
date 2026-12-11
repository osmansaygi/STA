// DONATI YAZISI etiketlerinin birbirine / diğer yazılara çakışması (yaklaşık kutu: genişlik = harf × 0,62 × h).
using System.Globalization;
var ci = CultureInfo.InvariantCulture;
var txt = new List<(string lay, string s, double x, double y, double h, double r)>();
var gercek = new Dictionary<(string, string, double, double, double, double), (double, double, double, double)>(); // probe "e" alanı: AutoCAD GeometricExtents
foreach (var l in File.ReadAllLines(args[0]))
{
    var f = l.Split('|'); if (f.Length < 4 || f[0] != "DBText") continue;
    var body = f[3]; int at = body.LastIndexOf(" @"); if (at < 0) continue;
    var s = body[..at]; var p = body[(at + 2)..].Split(' ');
    var xy = p[0].Split(',');
    if (p.Length > 3 && p[3].StartsWith("e")) { var e = p[3][1..].Split(',').Select(v => double.Parse(v, ci)).ToArray(); gercek[(f[1], s, double.Parse(xy[0], ci), double.Parse(xy[1], ci), double.Parse(p[1][1..], ci), double.Parse(p[2][1..], ci))] = (e[0], e[1], e[2], e[3]); }
    txt.Add((f[1], s, double.Parse(xy[0], ci), double.Parse(xy[1], ci), double.Parse(p[1][1..], ci), double.Parse(p[2][1..], ci)));
}
(double x0, double y0, double x1, double y1) Box((string lay, string s, double x, double y, double h, double r) t)
{
    if (gercek.TryGetValue(t, out var g)) return g;
    double w = t.s.Length * 0.62 * t.h, c = Math.Cos(t.r), sn = Math.Sin(t.r);
    var pts = new[] { (0.0, 0.0), (w, 0.0), (w, t.h), (0.0, t.h) }.Select(q => (t.x + q.Item1 * c - q.Item2 * sn, t.y + q.Item1 * sn + q.Item2 * c)).ToArray();
    return (pts.Min(q => q.Item1), pts.Min(q => q.Item2), pts.Max(q => q.Item1), pts.Max(q => q.Item2));
}
var don = txt.Where(t => t.lay == "DONATI YAZISI (BEYKENT)").ToList();
var diger = txt.Where(t => t.lay != "DONATI YAZISI (BEYKENT)" && !t.lay.StartsWith("ANTET") && !t.lay.StartsWith("AKS")).ToList();
bool Ov((double x0, double y0, double x1, double y1) a, (double x0, double y0, double x1, double y1) b, double pay) =>
    a.x0 + pay < b.x1 && b.x0 + pay < a.x1 && a.y0 + pay < b.y1 && b.y0 + pay < a.y1;
int dd = 0, dg = 0; var ornek = new List<string>();
for (int i = 0; i < don.Count; i++)
{
    var bi = Box(don[i]);
    for (int j = i + 1; j < don.Count; j++) if (Ov(bi, Box(don[j]), 1)) { dd++; if (ornek.Count < 25) ornek.Add($"D/D {don[i].s} <> {don[j].s} @{don[i].x:0},{don[i].y:0}"); }
    foreach (var o in diger) if (Ov(bi, Box(o), 1)) { dg++; if (ornek.Count < 25) ornek.Add($"D/{o.lay.Replace(" (BEYKENT)", "")} {don[i].s} <> {o.s} @{don[i].x:0},{don[i].y:0}"); }
}
Console.WriteLine($"donatiYazisi={don.Count} donati-donati cakisma={dd} donati-diger yazi cakisma={dg}");
foreach (var s in ornek) Console.WriteLine("  " + s);
