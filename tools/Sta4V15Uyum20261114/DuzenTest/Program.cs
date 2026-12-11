using BeykentOrtak;
// V14/V15 örnek çiftinde kayıt düzeni ve Plan ID / Yardımcı / StatikRapor'un okuduğu alanlar.
string dir = args[0], a = Path.Combine(dir, "CK_20827_2_02"), b = Path.Combine(dir, "CK_20827_2_02v14-V15");
int hata = 0;
void Esit(string ad, object x, object y) { bool ok = Equals(x, y); if (!ok) hata++; Console.WriteLine($"{(ok ? "OK " : "XX ")} {ad}: {x} | {y}"); }
Console.WriteLine($"ST4 sürüm: {Sta4KayitDuzeni.St4Surumu(a + ".ST4")} | {Sta4KayitDuzeni.St4Surumu(b + ".ST4")}");
foreach (var (ext, sec) in new (string, Func<long, string, Sta4KayitDuzeni>)[] {
    (".BEA", (n, s) => Sta4KayitDuzeni.Bea(n, s)), (".COL", (n, s) => Sta4KayitDuzeni.Col(n, s)), (".THE", (n, s) => Sta4KayitDuzeni.The(n, s)) })
{
    byte[] x = File.ReadAllBytes(a + ext), y = File.ReadAllBytes(b + ext);
    var dx = sec(x.Length, a + ".ST4"); var dy = sec(y.Length, b + ".ST4");
    Console.WriteLine($"{ext}: boy {dx.Boy}/{dx.V15} | {dy.Boy}/{dy.V15}  kayıt {x.Length / dx.Boy} | {y.Length / dy.Boy}");
    Esit(ext + " kayıt sayısı", x.Length / dx.Boy, y.Length / dy.Boy);
    // ST4 olmadan, yalnız boydan da aynı sonuç
    Esit(ext + " ST4'süz V15 boyu", dy.Boy, sec(y.Length, null).Boy);
    int n = x.Length / dx.Boy, farkI16 = 0, farkF = 0, top = 0;
    int[] i16 = ext == ".BEA" ? new[] { 0, 8, 32, 34, 36 } : ext == ".COL" ? new[] { 0, 2 } : new[] { 10, 12 };
    int[] f32 = ext == ".BEA" ? new[] { 20, 24, 38, 42, 126, 214, 390, 478, 684, 688, 700, 704, 760 } : ext == ".COL" ? new[] { 26, 114, 202, 378, 554 } : new[] { 32, 36, 40, 44 };
    for (int r = 0; r < n; r++)
    {
        foreach (int o in i16) { top++; if (BitConverter.ToInt16(x, r * dx.Boy + dx.Ofset(o)) != BitConverter.ToInt16(y, r * dy.Boy + dy.Ofset(o))) farkI16++; }
        foreach (int o in f32)
        {
            float p = BitConverter.ToSingle(x, r * dx.Boy + dx.Ofset(o)), q = BitConverter.ToSingle(y, r * dy.Boy + dy.Ofset(o));
            if (Math.Abs(p - q) > 0.05 * Math.Max(1, Math.Abs(p))) farkF++;
        }
    }
    Console.WriteLine($"   int16 alanlar farklı {farkI16}/{n * i16.Length}; float alanlar %5'ten fazla farklı {farkF}/{n * f32.Length}");
}
// Ofset çevirisi: V14 → V15
var bea = Sta4KayitDuzeni.Bea(388904, null);
Esit("BEA +36", 36, bea.Ofset(36)); Esit("BEA +38", 38, bea.Ofset(38)); Esit("BEA +126→158", 158, bea.Ofset(126));
Esit("BEA +684→908", 908, bea.Ofset(684)); Esit("BEA +760→984", 984, bea.Ofset(760));
var col = Sta4KayitDuzeni.Col(193328, null); Esit("COL +554→746", 746, col.Ofset(554)); Esit("COL +642→866", 866, col.Ofset(642));
var v14 = Sta4KayitDuzeni.Bea(311400, null); Esit("V14 BEA +760 değişmez", 760, v14.Ofset(760));
Console.WriteLine(hata == 0 ? "SONUÇ: GEÇTİ" : $"SONUÇ: {hata} HATA");
return hata == 0 ? 0 : 1;
