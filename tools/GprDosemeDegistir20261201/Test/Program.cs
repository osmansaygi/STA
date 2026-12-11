using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ST4PlanIdCiz;

// GprDosemeDegistir testleri:
//  1) kimlik: her katı aynı dosyanın kendisiyle değiştir → bayt bayt aynı olmalı
//  2) çapraz: A'nın katını B'den al → yeniden okuma, kayıt listesi, sayfa sırası/sayaçları, bölüm dışı satırlar
//  3) IDX: SANER kopyasında sayfa kayması
static class P
{
    static int hata = 0;
    static void Fail(string m) { hata++; Console.WriteLine("  FAIL " + m); }

    static int Main(string[] a)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        string kok = a.Length > 0 ? a[0] : @"D:\projeler\projeler2026";
        var dosyalar = Directory.GetFiles(kok, "*.GPR", SearchOption.AllDirectories).Take(200).ToList();
        var okunan = new List<GprDosemeDegistir.GprDosya>();
        foreach (var f in dosyalar)
        {
            var d = GprDosemeDegistir.Oku(f, out string h);
            if (d == null) { Console.WriteLine("atla " + Path.GetFileName(f) + ": " + h); continue; }
            okunan.Add(d);
            byte[] orj = File.ReadAllBytes(f);
            foreach (var k in d.Katlar())
            {
                var s = GprDosemeDegistir.Hazirla(d, d, new[] { k.kat }, out string h2);
                if (s == null) { Fail(Path.GetFileName(f) + " " + k.kat + ": " + h2); continue; }
                if (!s.YeniGpr.SequenceEqual(orj))
                {
                    int i = 0; while (i < orj.Length && i < s.YeniGpr.Length && orj[i] == s.YeniGpr[i]) i++;
                    Fail(Path.GetFileName(f) + " " + k.kat + ": kimlik bayt farki @" + i + " sayfa " + s.EskiSayfa + "->" + s.YeniSayfa);
                    break;
                }
            }
            Console.WriteLine("ok   {0} sayfa {1}-{2} doseme {3} katlar {4}", Path.GetFileName(f), d.IlkSayfaNo, d.SonSayfaNo, d.Girisler.Count,
                string.Join(" ", d.Katlar().Select(x => x.kat + ":" + x.adet)));
        }

        int capraz = 0;
        var rnd = new Random(7);
        for (int i = 0; i < okunan.Count && capraz < 80; i++)
            for (int jj = 0, adet = 0; jj < okunan.Count && adet < 2; jj++)
            {
                int j = (jj * 37 + i * 11) % okunan.Count;
                var A = okunan[i]; var B = okunan[j];
                if (i == j || A.TabloBasligi != B.TabloBasligi || A.SatirUzunlugu != B.SatirUzunlugu) continue;
                var ortak0 = A.Katlar().Select(x => x.kat).Intersect(B.Katlar().Select(x => x.kat)).ToList();
                if (ortak0.Count == 0) continue;
                adet++;
                // iki katlı seçim (2. ve 1. bodrum gibi) de denenir
                if (ortak0.Count >= 2 && rnd.Next(2) == 0) { capraz++; CokluTest(A, B, ortak0.Take(2).ToList()); continue; }
                if (i == j || A.TabloBasligi != B.TabloBasligi || A.SatirUzunlugu != B.SatirUzunlugu) continue;
                var ortak = A.Katlar().Select(x => x.kat).Intersect(B.Katlar().Select(x => x.kat)).ToList();
                if (ortak.Count == 0) continue;
                var bc = B.Katlar().ToDictionary(x => x.kat, x => x.adet);
                var ac = A.Katlar().ToDictionary(x => x.kat, x => x.adet);
                string kat = ortak.OrderByDescending(k => Math.Abs(bc[k] - ac[k])).First();
                if (bc[kat] == ac[kat]) continue;
                capraz++;
                CaprazTest(A, B, kat);
            }

        IdxTest(okunan);
        Console.WriteLine(hata == 0 ? "PASS" : ("HATA " + hata));
        return hata == 0 ? 0 : 1;
    }

    static void CaprazTest(GprDosemeDegistir.GprDosya A, GprDosemeDegistir.GprDosya B, string kat)
        => CokluTest(A, B, new List<string> { kat });

    static void CokluTest(GprDosemeDegistir.GprDosya A, GprDosemeDegistir.GprDosya B, List<string> katlar)
    {
        var s = GprDosemeDegistir.Hazirla(A, B, katlar, out string h);
        string kat = katlar[0];
        string ad = Path.GetFileName(A.Yol) + " <- " + Path.GetFileName(B.Yol) + " " + string.Join("+", katlar.Select(k => "D" + k));
        if (s == null) { Fail(ad + ": " + h); return; }
        string tmp = Path.Combine(Path.GetTempPath(), "gprdd_test.GPR");
        File.WriteAllBytes(tmp, s.YeniGpr);
        var R = GprDosemeDegistir.Oku(tmp, out string h2);
        if (R == null) { Fail(ad + ": yeniden okunamadi " + h2); return; }
        var bek = new List<string>();
        var eklendi = new HashSet<string>();
        foreach (var g in A.Girisler)
        {
            if (katlar.Contains(g.Kat))
            {
                if (eklendi.Add(g.Kat)) bek.AddRange(B.Girisler.Where(x => x.Kat == g.Kat).Select(Imza));
                continue;
            }
            bek.Add(Imza(g));
        }
        if (!bek.SequenceEqual(R.Girisler.Select(Imza))) Fail(ad + ": kayit listesi farkli");
        if (R.BolumSayfaSayisi != s.YeniSayfa) Fail(ad + ": sayfa sayisi");
        if (R.IlkSayfaNo != A.IlkSayfaNo) Fail(ad + ": bolum ilk sayfa no");
        SayfaKontrol(tmp, ad);

        // Bölüm öncesi bayt bayt aynı; bölüm sonrası işaret/SAYFA dışında aynı.
        var la = Satirlar(A.Yol); var lr = Satirlar(tmp);
        int onceSon = SatirNo(la, A.IlkSayfaNo);
        for (int i = 0; i < onceSon; i++) if (la[i] != lr[i]) { Fail(ad + ": bolum oncesi satir " + i); break; }
        int sonA = SatirNo(la, A.SonSayfaNo + 1), sonR = SatirNo(lr, A.SonSayfaNo + 1 + s.Kayma);
        if (sonA >= 0)
        {
            if (la.Count - sonA != lr.Count - sonR) Fail(ad + ": bolum sonrasi satir sayisi");
            else
                for (int i = 0; i < la.Count - sonA; i++)
                {
                    string x = la[sonA + i], y = lr[sonR + i];
                    if (x == y) continue;
                    var mx = Regex.Match(x, @"^(\d+)(,\d+,\d+)$"); var my = Regex.Match(y, @"^(\d+)(,\d+,\d+)$");
                    if (mx.Success && my.Success && int.Parse(my.Groups[1].Value) == int.Parse(mx.Groups[1].Value) + s.Kayma && mx.Groups[2].Value == my.Groups[2].Value) continue;
                    var sx = Regex.Match(x, @"^SAYFA: (\d+)$"); var sy = Regex.Match(y, @"^SAYFA: (\d+)$");
                    if (sx.Success && sy.Success && int.Parse(sy.Groups[1].Value) == int.Parse(sx.Groups[1].Value) + s.Kayma) continue;
                    Fail(ad + ": bolum sonrasi fark: " + x + " | " + y); break;
                }
        }
        Console.WriteLine("capraz {0}: {1} -> {2} doseme, bolum {3} -> {4} sayfa (kayma {5})", ad,
            A.Girisler.Count(g => g.Kat == kat), R.Girisler.Count(g => g.Kat == kat), s.EskiSayfa, s.YeniSayfa, s.Kayma);
    }

    static void IdxTest(List<GprDosemeDegistir.GprDosya> okunan)
    {
        var A = okunan.FirstOrDefault(d => Path.GetFileName(d.Yol).Equals("SANER.GPR", StringComparison.OrdinalIgnoreCase));
        if (A == null || GprDosemeDegistir.IdxYolu(A.Yol) == null) { Console.WriteLine("IDX testi atlandi (SANER yok)"); return; }
        var B = okunan.Where(d => d != A && d.TabloBasligi == A.TabloBasligi && d.SatirUzunlugu == A.SatirUzunlugu
            && d.Girisler.Count(g => g.Kat == "B") > A.Girisler.Count(g => g.Kat == "B") + 40).FirstOrDefault();
        if (B == null) { Console.WriteLine("IDX testi atlandi (uygun ikinci GPR yok)"); return; }
        var s = GprDosemeDegistir.Hazirla(A, B, new[] { "B" }, out string h);
        if (s == null || s.Kayma == 0) { Fail("IDX testi: hazirlanamadi " + h); return; }
        byte[] idx = File.ReadAllBytes(GprDosemeDegistir.IdxYolu(A.Yol));
        var uy = new List<string>();
        byte[] yeni = GprDosemeDegistir.IdxKaydir(idx, s, uy);
        if (yeni == null) { Fail("IDX kaydirilamadi: " + string.Join("; ", uy)); return; }
        var e = Encoding.GetEncoding(1254);
        int degisen = 0;
        for (int o = 0; o + 74 <= idx.Length; o += 74)
        {
            int p0 = BitConverter.ToInt32(idx, o + 70), p1 = BitConverter.ToInt32(yeni, o + 70);
            string t = e.GetString(idx, o, 70).Trim('\0', ' ');
            if (p0 != p1) { degisen++; if (p1 != p0 + s.Kayma || p0 <= A.SonSayfaNo) Fail("IDX " + t + " " + p0 + "->" + p1); }
            else if (p0 > A.SonSayfaNo && p0 < 100000) Fail("IDX kaydirilmadi: " + t + " " + p0);
            if (p0 > 0 && p0 < 100000) Console.WriteLine("  idx {0,4} -> {1,4} {2}", p0, p1, t);
        }
        // ilgisiz baytlar aynı
        for (int i = 0; i < idx.Length; i++) if ((i % 74) < 70 && idx[i] != yeni[i]) { Fail("IDX baslik bayti degisti @" + i); break; }
        Console.WriteLine("IDX {0} <- {1}: kayma {2}, {3} kayit kaydirildi", Path.GetFileName(A.Yol), Path.GetFileName(B.Yol), s.Kayma, degisen);
    }

    static int SatirNo(List<string> L, int sayfa)
    {
        string bas = sayfa + ",";
        for (int i = 0; i < L.Count; i++)
            if (L[i].StartsWith(bas, StringComparison.Ordinal) && Regex.IsMatch(L[i], @"^\d+,\d+,\d+$")
                && (i == 0 || !Regex.IsMatch(L[i - 1], @"^-?\d+,-?\d+,-?\d+,-?\d+,-?\d+,-?\d+$"))) return i;
        return -1;
    }

    static string Imza(GprDosemeDegistir.Giris g) => g.Id + "|" + string.Join("|", g.Satirlar.Select(Convert.ToBase64String));

    static List<string> Satirlar(string yol)
    {
        var e = Encoding.GetEncoding(1254);
        return e.GetString(File.ReadAllBytes(yol)).Split('\n').Select(x => x.TrimEnd('\r')).ToList();
    }

    /// <summary>Sayfa işaretleri ardışık mı, "SAYFA: N" eşleşiyor mu, grafik/yazı sayaçları doğru mu.</summary>
    static void SayfaKontrol(string yol, string ad)
    {
        var L = Satirlar(yol);
        var koord = new Regex(@"^-?\d+,-?\d+,-?\d+,-?\d+,-?\d+,-?\d+$");
        var isaret = new Regex(@"^(\d+),(\d+),(\d+)$");
        int onceki = -1, g = 0, y = 0, no = -1, sayfaYazi = -1, ga = 0, ya = 0;
        var sayacHatali = new List<int>();
        Action kapat = () =>
        {
            if (no < 0) return;
            if (g != ga || y != ya) sayacHatali.Add(no);
            if (sayfaYazi >= 0 && sayfaYazi != no) Fail(ad + ": sayfa " + no + " SAYFA yazisi " + sayfaYazi);
        };
        for (int i = 0; i < L.Count; i++)
        {
            if (koord.IsMatch(L[i]) && i + 1 < L.Count)
            {
                y++;
                var m = Regex.Match(L[i + 1], @"^SAYFA:\s*(\d+)");
                if (m.Success) sayfaYazi = int.Parse(m.Groups[1].Value);
                i++; continue;
            }
            var mi = isaret.Match(L[i]);
            if (mi.Success && int.Parse(mi.Groups[1].Value) >= 1)
            {
                kapat();
                no = int.Parse(mi.Groups[1].Value); ga = int.Parse(mi.Groups[2].Value); ya = int.Parse(mi.Groups[3].Value);
                if (onceki >= 0 && no != onceki + 1) Fail(ad + ": sayfa sirasi " + onceki + " -> " + no);
                onceki = no; g = 0; y = 0; sayfaYazi = -1;
                continue;
            }
            if (L[i].Length > 0) g++;
        }
        kapat();
        if (sayacHatali.Count > 0) Console.WriteLine("  bilgi: sayac uyusmayan sayfalar: " + string.Join(",", sayacHatali));
    }
}
