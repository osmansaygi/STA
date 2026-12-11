// Plan parmak izinden (.plan.txt): DONATI çubuklarının, kendine paralel kiriş gövdesi (KIRIS çizgi çifti) içinde kalan boyu.
using System.Globalization;
var ci = CultureInfo.InvariantCulture;
var lines = File.ReadAllLines(args[0]);
double P(string s) => double.Parse(s, ci);
var kiris = new List<(double x1,double y1,double x2,double y2)>();
var bars = new List<List<(double x,double y)>>();
foreach (var l in lines)
{
    var f = l.Split('|');
    if (f.Length < 4) continue;
    if (f[0] == "Line" && f[1] == "KIRIS (BEYKENT)")
    {
        var p = f[3].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var a = p[0].Split(','); var b = p[1].Split(',');
        kiris.Add((P(a[0]), P(a[1]), P(b[0]), P(b[1])));
    }
    else if (f[0] == "Polyline" && f[1] == "DONATI (BEYKENT)")
    {
        var pts = new List<(double, double)>();
        foreach (var t in f[3].Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1))
        { var q = t.Split('/')[0].Split(','); pts.Add((P(q[0]), P(q[1]))); }
        bars.Add(pts);
    }
}
// Kiriş gövdesi: paralel (yatay ya da düşey) iki çizgi, 15–40 cm aralık, örtüşen kısım.
var govde = new List<(bool yatay,double lo,double hi,double a,double b)>(); // yatay: y∈[lo,hi], x∈[a,b]
bool Yatay((double x1,double y1,double x2,double y2) k) => Math.Abs(k.y1 - k.y2) < 0.5;
bool Duşey((double x1,double y1,double x2,double y2) k) => Math.Abs(k.x1 - k.x2) < 0.5;
for (int i = 0; i < kiris.Count; i++) for (int j = i + 1; j < kiris.Count; j++)
{
    var A = kiris[i]; var B = kiris[j];
    if (Yatay(A) && Yatay(B))
    {
        double d = Math.Abs(A.y1 - B.y1); if (d < 15 || d > 40) continue;
        double a = Math.Max(Math.Min(A.x1, A.x2), Math.Min(B.x1, B.x2)), b = Math.Min(Math.Max(A.x1, A.x2), Math.Max(B.x1, B.x2));
        if (b - a > 20) govde.Add((true, Math.Min(A.y1, B.y1), Math.Max(A.y1, B.y1), a, b));
    }
    else if (Duşey(A) && Duşey(B))
    {
        double d = Math.Abs(A.x1 - B.x1); if (d < 15 || d > 40) continue;
        double a = Math.Max(Math.Min(A.y1, A.y2), Math.Min(B.y1, B.y2)), b = Math.Min(Math.Max(A.y1, A.y2), Math.Max(B.y1, B.y2));
        if (b - a > 20) govde.Add((false, Math.Min(A.x1, B.x1), Math.Max(A.x1, B.x1), a, b));
    }
}
double toplam = 0, icerde = 0; int cubukIcerde = 0;
var ornek = new List<string>();
foreach (var pts in bars)
{
    double bu = 0;
    for (int k = 1; k < pts.Count; k++)
    {
        var (x1, y1) = pts[k - 1]; var (x2, y2) = pts[k];
        double len = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
        toplam += len;
        bool yatay = Math.Abs(y1 - y2) < 0.5, dusey = Math.Abs(x1 - x2) < 0.5;
        if (!yatay && !dusey) continue;
        foreach (var g in govde)
        {
            if (g.yatay != yatay) continue;
            double c = yatay ? y1 : x1;
            if (c <= g.lo + 1 || c >= g.hi - 1) continue;
            double s1 = yatay ? Math.Min(x1, x2) : Math.Min(y1, y2), s2 = yatay ? Math.Max(x1, x2) : Math.Max(y1, y2);
            double ov = Math.Min(s2, g.b) - Math.Max(s1, g.a);
            if (ov > 1) bu += ov;
        }
    }
    if (bu > 30) { cubukIcerde++; if (ornek.Count < 40) ornek.Add($"{bu:0} cm  @{pts[0].x:0},{pts[0].y:0}"); }
    icerde += bu;
}
Console.WriteLine($"cubuk={bars.Count} govde={govde.Count} toplamBoy={toplam:0} kirisIci={icerde:0} (%{100 * icerde / Math.Max(1, toplam):0.0}) >30cm-kirisIcinde-cubuk={cubukIcerde}");
foreach (var s in ornek) Console.WriteLine("  " + s);
