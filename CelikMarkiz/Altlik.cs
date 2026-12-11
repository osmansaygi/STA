using System.Globalization;
using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;

namespace CelikMarkiz
{
    /// <summary>
    /// Altlık DWG'den okunan markiz geometrisi (m). Koordinatlar: x açıklık boyunca sol kolon iç yüzünden; y kolon dış yüzünden dışarı (markiz yönü);
    /// z kot. Okunamayan değer NaN kalır; model varsayılan / form değerini kullanır.
    /// </summary>
    public sealed class Altlik
    {
        public string Yol = "";
        public double Birim = 100;                 // çizim birimi / m
        public List<string> Uyarilar { get; } = new();
        public List<string> Okunanlar { get; } = new();

        // plan
        public double Aciklik = double.NaN, KolonDerinlik = double.NaN, KolonGenislik = double.NaN;
        public string KolonSol = "", KolonSag = "", KolonBoyut = "";
        // kesit
        public double AltKirisKot = double.NaN, UstKirisKot = double.NaN, KirisYukseklik = double.NaN, KirisGenislik = double.NaN, KirisOnYuz = double.NaN;
        public double CepheY0 = double.NaN, CepheY1 = double.NaN, CepheAltKot = double.NaN, CepheUstKot = double.NaN;
        public double KonsolUstKot = double.NaN, KonsolKokH = double.NaN, KonsolUcH = double.NaN, KonsolUcY = double.NaN, KonsolEgimY = double.NaN, KonsolTf = double.NaN;
        public List<(double Y, double R)> Delikler { get; } = new();
        public double CamY0 = double.NaN, CamY1 = double.NaN, CamUstKot = double.NaN, CamKalinlik = double.NaN;
        public List<double> AsikY { get; } = new();
        public double AsikB = double.NaN, AsikH = double.NaN, AsikAltKot = double.NaN;
        public double GergiAltY = double.NaN, GergiAltKot = double.NaN, GergiUstY = double.NaN, GergiUstKot = double.NaN;
        public double UstKot = double.NaN;         // kesitteki en üst döşeme / kiriş kotu
        // mimari
        public List<double> KonsolX { get; } = new();
        public double CamX0 = double.NaN, CamX1 = double.NaN;

        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly record struct Seg(string K, double X1, double Y1, double X2, double Y2)
        {
            public bool Yatay => Math.Abs(Y2 - Y1) < 1e-6 * (1 + Math.Abs(X2 - X1)) || Math.Abs(Y2 - Y1) < 0.05;
            public bool Dusey => Math.Abs(X2 - X1) < 0.05;
            public double Boy => Math.Sqrt((X2 - X1) * (X2 - X1) + (Y2 - Y1) * (Y2 - Y1));
        }
        private sealed record Kapali(string K, double X0, double Y0, double X1, double Y1) { public double W => X1 - X0; public double H => Y1 - Y0; public double Xm => (X0 + X1) / 2; public double Ym => (Y0 + Y1) / 2; }
        private sealed record Yazi(string K, double X, double Y, string M);
        private sealed record Daire(string K, double X, double Y, double R);
        private sealed record Blok(string Ad, double X, double Y, List<(string Ad, double X, double Y, double X0, double X1)> Ic, List<Seg> Cizgi);

        private static string Duz(string k) => (k ?? "").ToUpperInvariant().Replace("İ", "I").Replace("Ç", "C").Replace("Ş", "S").Replace("Ğ", "G").Replace("Ü", "U").Replace("Ö", "O");
        private static bool Bas(string k, string ad) => Duz(k).StartsWith(ad);
        private static bool Kat(string k, params string[] adlar)
        {
            string s = (k ?? "").ToUpperInvariant().Replace("İ", "I").Replace("Ç", "C").Replace("Ş", "S").Replace("Ğ", "G").Replace("Ü", "U").Replace("Ö", "O");
            return adlar.Any(a => s.Contains(a));
        }

        public static Altlik Oku(string yol)
        {
            var a = new Altlik { Yol = yol };
            CadDocument doc;
            using (var fs = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var ms = new MemoryStream()) { fs.CopyTo(ms); ms.Position = 0; doc = new DwgReader(ms).Read(); }

            var seg = new List<Seg>(); var kap = new List<Kapali>(); var yazi = new List<Yazi>(); var daire = new List<Daire>(); var blok = new List<Blok>();
            void Coklu(string k, IList<(double X, double Y)> n, bool kapali)
            {
                if (n.Count < 2) return;
                for (int i = 0; i + 1 < n.Count; i++) seg.Add(new Seg(k, n[i].X, n[i].Y, n[i + 1].X, n[i + 1].Y));
                bool kendi = n.Count >= 4 && Math.Abs(n[0].X - n[^1].X) < 1e-6 && Math.Abs(n[0].Y - n[^1].Y) < 1e-6;
                if (kapali && !kendi) seg.Add(new Seg(k, n[^1].X, n[^1].Y, n[0].X, n[0].Y));
                if (kapali || kendi) kap.Add(new Kapali(k, n.Min(p => p.X), n.Min(p => p.Y), n.Max(p => p.X), n.Max(p => p.Y)));
            }
            foreach (var e in doc.Entities)
            {
                string k = e.Layer?.Name ?? "";
                switch (e)
                {
                    case Line l: seg.Add(new Seg(k, l.StartPoint.X, l.StartPoint.Y, l.EndPoint.X, l.EndPoint.Y)); break;
                    case LwPolyline p: Coklu(k, p.Vertices.Select(v => (v.Location.X, v.Location.Y)).ToList(), p.IsClosed); break;
                    case Polyline3D p3: Coklu(k, p3.Vertices.Select(v => (v.Location.X, v.Location.Y)).ToList(), p3.IsClosed); break;
                    case MText m: yazi.Add(new Yazi(k, m.InsertPoint.X, m.InsertPoint.Y, m.Value ?? "")); break;
                    case TextEntity t: yazi.Add(new Yazi(k, t.InsertPoint.X, t.InsertPoint.Y, t.Value ?? "")); break;
                    case Arc: break;
                    case Circle c: daire.Add(new Daire(k, c.Center.X, c.Center.Y, c.Radius)); break;
                    case Insert ins:
                        {
                            string ad = ins.Block?.Name ?? "";
                            if (!Kat(ad, "SACAK", "MARKIZ", "SAÇAK")) break;
                            double sx = ins.XScale, sy = ins.YScale, r = ins.Rotation, co = Math.Cos(r), si = Math.Sin(r);
                            (double, double) T(double x, double y) => (ins.InsertPoint.X + (x * sx) * co - (y * sy) * si, ins.InsertPoint.Y + (x * sx) * si + (y * sy) * co);
                            var ic = new List<(string, double, double, double, double)>(); var cz = new List<Seg>();
                            foreach (var b in ins.Block.Entities)
                            {
                                if (b is Insert ii)
                                {
                                    // iç bloğun en uzun çoklu çizgisi (profil gövdesi): x aralığı
                                    double bx0 = double.MaxValue, bx1 = double.MinValue, enUzun = 0;
                                    foreach (var q in ii.Block.Entities.OfType<LwPolyline>())
                                    {
                                        var xs = q.Vertices.Select(v => v.Location.X).ToList(); var ys = q.Vertices.Select(v => v.Location.Y).ToList();
                                        double uz = Math.Max(xs.Max() - xs.Min(), ys.Max() - ys.Min());
                                        if (uz > enUzun) { enUzun = uz; bx0 = xs.Min(); bx1 = xs.Max(); }
                                    }
                                    if (bx0 > bx1) { bx0 = bx1 = 0; }
                                    var p0 = T(ii.InsertPoint.X + bx0 * ii.XScale, ii.InsertPoint.Y); var p1 = T(ii.InsertPoint.X + bx1 * ii.XScale, ii.InsertPoint.Y);
                                    ic.Add((ii.Block?.Name ?? "", (p0.Item1 + p1.Item1) / 2, p0.Item2, Math.Min(p0.Item1, p1.Item1), Math.Max(p0.Item1, p1.Item1)));
                                }
                                else if (b is Line bl) { var p0 = T(bl.StartPoint.X, bl.StartPoint.Y); var p1 = T(bl.EndPoint.X, bl.EndPoint.Y); cz.Add(new Seg(b.Layer?.Name ?? "", p0.Item1, p0.Item2, p1.Item1, p1.Item2)); }
                            }
                            blok.Add(new Blok(ad, ins.InsertPoint.X, ins.InsertPoint.Y, ic, cz));
                        }
                        break;
                }
            }
            try { a.Coz(seg, kap, yazi, daire, blok); }
            catch (Exception ex) { a.Uyarilar.Add("Altlık okunurken hata: " + ex.Message); }
            return a;
        }

        private static double? KotDeger(string m)
        {
            var s = m.Replace("%%p", "±").Replace("\\U+00B1", "±").Trim();
            var r = Regex.Match(s, @"^([±+\-]?)\s*(\d+[.,]\d+)$");
            if (!r.Success) return null;
            double v = double.Parse(r.Groups[2].Value.Replace(',', '.'), Inv);
            return r.Groups[1].Value == "-" ? -v : v;
        }

        private void Coz(List<Seg> seg, List<Kapali> kap, List<Yazi> yazi, List<Daire> daire, List<Blok> blok)
        {
            // ---------------- plan: statik kolonlar (KOLON katmanı, ISMI değil)
            var kolonlar = kap.Where(k => Kat(k.K, "KOLON") && !Kat(k.K, "ISMI", "SER") && k.W > 1 && k.H > 1).OrderBy(k => k.X0).ToList();
            Kapali sol = null, sag = null;
            if (kolonlar.Count >= 2)
            {
                // aralarında yatay çizgi (örme kiriş) bulunan komşu çift; yoksa ilk iki
                for (int i = 0; i + 1 < kolonlar.Count && sol == null; i++)
                {
                    var p = kolonlar[i]; var q = kolonlar[i + 1];
                    if (seg.Any(s => s.Yatay && Math.Min(s.X1, s.X2) <= p.X1 + 1 && Math.Max(s.X1, s.X2) >= q.X0 - 1 && s.Y1 > Math.Max(p.Y0, q.Y0) - 1 && s.Y1 < Math.Min(p.Y1, q.Y1) + 1)) { sol = p; sag = q; }
                }
                sol ??= kolonlar[0]; sag ??= kolonlar[1];
            }
            // birim: kot yazıları (iki farklı kot) → çizim birimi / m
            var kotlar = new List<(double Kot, double Y, double X)>();
            foreach (var t in yazi.Where(t => Kat(t.K, "KOT")))
            {
                var v = KotDeger(t.M); if (v == null) continue;
                var aday = seg.Where(s => Kat(s.K, "KOT") && Math.Abs((s.X1 + s.X2) / 2 - t.X) < 60 && Math.Min(s.Y1, s.Y2) < t.Y + 1e-6 && Math.Min(s.Y1, s.Y2) > t.Y - 40).ToList();
                if (aday.Count == 0) continue;
                kotlar.Add((v.Value, aday.Min(s => Math.Min(s.Y1, s.Y2)), t.X));
            }
            kotlar = kotlar.GroupBy(k => Math.Round(k.Kot, 3)).Select(g => g.First()).OrderBy(k => k.Kot).ToList();
            if (kotlar.Count >= 2 && Math.Abs(kotlar[^1].Kot - kotlar[0].Kot) > 0.5)
            {
                Birim = (kotlar[^1].Y - kotlar[0].Y) / (kotlar[^1].Kot - kotlar[0].Kot);
                Okunanlar.Add($"kot işaretleri: {string.Join(", ", kotlar.Select(k => k.Kot.ToString("0.00", Inv)))} → 1 m = {Birim:0.##} birim");
            }
            else Uyarilar.Add("Kesitte iki farklı kot işareti bulunamadı; çizim birimi cm kabul edildi.");
            double B = Birim;
            if (sol != null)
            {
                Aciklik = (sag.X0 - sol.X1) / B; KolonDerinlik = sol.H / B; KolonGenislik = sol.W / B;
                string Ad(Kapali k, out string boyut)
                {
                    var y = yazi.Where(t => Kat(t.K, "KOLON") && Math.Abs(t.X - k.X1) < 1.5 * B && Math.Abs(t.Y - k.Y0) < 1.5 * B).OrderBy(t => Math.Abs(t.X - k.X1) + Math.Abs(t.Y - k.Y0)).ToList();
                    boyut = y.FirstOrDefault(t => t.M.Trim().StartsWith("("))?.M.Trim() ?? "";
                    return y.FirstOrDefault(t => !t.M.Trim().StartsWith("("))?.M.Trim() ?? "";
                }
                KolonSol = Ad(sol, out var b1); KolonSag = Ad(sag, out _); KolonBoyut = b1;
                Okunanlar.Add($"plan: kolonlar {KolonSol} – {KolonSag} {KolonBoyut}, net açıklık {Aciklik:0.000} m, kolon {KolonGenislik:0.00} × {KolonDerinlik:0.00} m");
            }
            else Uyarilar.Add("Planda iki statik kolon (KOLON katmanı, kapalı çoklu çizgi) bulunamadı.");
            if (kotlar.Count == 0) return;
            double y0 = kotlar[0].Y, k0 = kotlar[0].Kot;
            double Z(double y) => k0 + (y - y0) / B;
            double xKot = kotlar[0].X;

            // ---------------- kesit: kot işaretinin sağındaki / solundaki bölge (kesit çerçevesi içinde)
            var cerceve = kap.Where(k => Bas(k.K, "CIZGI") && k.X0 < xKot + 1e-6 && k.X1 > xKot && k.Y0 <= y0 + 1 && k.Y1 >= kotlar[^1].Y - 1).OrderBy(k => k.W * k.H).FirstOrDefault();
            bool Icinde(double x, double y) => cerceve == null || (x >= cerceve.X0 - 1 && x <= cerceve.X1 + 1 && y >= cerceve.Y0 - 1 && y <= cerceve.Y1 + 1);
            // kolon (görünüş çizgileri) → kolon y aralığı
            var dg = seg.Where(s => Kat(s.K, "GORUNUS") && s.Dusey && Icinde(s.X1, s.Y1) && Math.Abs(s.Y2 - s.Y1) > 1.5 * B).Select(s => s.X1).Distinct().OrderBy(x => x).ToList();
            var cam = seg.Where(s => Kat(s.K, "CAM") && Icinde(s.X1, s.Y1) && Icinde(s.X2, s.Y2)).ToList();
            if (dg.Count < 2 || cam.Count == 0) { Uyarilar.Add("Kesitte kolon görünüş çizgileri (D.GORUNUS) ya da cam (CAM) bulunamadı; kesit değerleri varsayılan."); return; }
            double ku0 = dg[0], ku1 = dg[^1], camU = cam.Average(s => (s.X1 + s.X2) / 2);
            double sY = camU < (ku0 + ku1) / 2 ? -1 : 1, uDis = sY < 0 ? ku0 : ku1;
            double Y(double u) => sY * (u - uDis) / B;
            Okunanlar.Add($"kesit: kolon kesitte {Math.Abs(ku1 - ku0) / B:0.00} m, markiz {(sY < 0 ? "sola" : "sağa")} doğru");

            // cam
            CamY0 = cam.Min(s => Math.Min(Y(s.X1), Y(s.X2))); CamY1 = cam.Max(s => Math.Max(Y(s.X1), Y(s.X2)));
            double camAlt = cam.Min(s => Math.Min(s.Y1, s.Y2)), camUst = cam.Max(s => Math.Max(s.Y1, s.Y2));
            CamUstKot = Z(camUst); CamKalinlik = (camUst - camAlt) / B;
            // örme kirişler: kolon yakınında küçük kapalı dikdörtgenler; cephe: ince uzun kapalı dikdörtgen
            var kutular = kap.Where(k => Bas(k.K, "CIZGI") && Icinde(k.Xm, k.Ym) && k.W < 1.0 * B && k.H < 0.8 * B && k.W > 0.15 * B && k.H > 0.12 * B
                                         && Math.Abs(Y(k.Xm)) < 1.2 * Math.Abs(ku1 - ku0) / B + 0.5 && Z(k.Y0) > 0.5).OrderBy(k => k.Y0).ToList();
            if (kutular.Count >= 2)
            {
                var alt = kutular[0]; var ust = kutular[^1];
                AltKirisKot = Z(alt.Y0); UstKirisKot = Z(ust.Y0); KirisYukseklik = alt.H / B; KirisGenislik = alt.W / B;
                KirisOnYuz = Math.Max(Y(alt.X0), Y(alt.X1));
                Okunanlar.Add($"örme kirişler: alt {AltKirisKot:0.000}, üst {UstKirisKot:0.000} kotunda, {KirisGenislik * 100:0} × {KirisYukseklik * 100:0} cm, ön yüz kolon dış yüzünden {KirisOnYuz * 100:0.#} cm");
            }
            else Uyarilar.Add("Kesitte iki örme kiriş dikdörtgeni (CIZGI) bulunamadı; varsayılan kotlar kullanılır.");
            var cephe = kap.Where(k => Bas(k.K, "CIZGI") && Icinde(k.Xm, k.Ym) && k.H > 3 * B && k.W < 0.5 * B).OrderBy(k => Math.Abs(Y(k.Xm))).FirstOrDefault();
            if (cephe != null)
            {
                CepheY0 = Math.Min(Y(cephe.X0), Y(cephe.X1)); CepheY1 = Math.Max(Y(cephe.X0), Y(cephe.X1)); CepheAltKot = Z(cephe.Y0); CepheUstKot = Z(cephe.Y1);
                Okunanlar.Add($"cephe: {CepheAltKot:0.00} – {CepheUstKot:0.00} kotları arasında, kolon dış yüzünden {CepheY0 * 100:0.#}–{CepheY1 * 100:0.#} cm dışarıda");
            }
            // en üst döşeme / kiriş (kesit çizgisi)
            var kc = seg.Where(s => Kat(s.K, "KESIT CIZGISI") && Icinde(s.X1, s.Y1)).ToList();
            if (kc.Count > 0) UstKot = Z(kc.Max(s => Math.Max(s.Y1, s.Y2)));

            // konsol (ÇELİK katmanı): yatay parçalar, uç düşeyi, delikler
            var cel = seg.Where(s => Kat(s.K, "CELIK", "ELIK") && Icinde(s.X1, s.Y1) && !Kat(s.K, "KESIT")).ToList();
            var yat = cel.Where(s => s.Yatay && s.Boy > 0.5 * B).ToList();
            if (yat.Count >= 2)
            {
                double ust = yat.Max(s => Math.Max(s.Y1, s.Y2)), altY = yat.Min(s => Math.Min(s.Y1, s.Y2));
                var ustS = yat.Where(s => Math.Abs(s.Y1 - ust) < 0.01 * B).ToList();
                KonsolUstKot = Z(ust); KonsolKokH = (ust - altY);
                var ikinci = yat.Select(s => s.Y1).Where(y => y < ust - 0.001 * B && y > ust - 0.06 * B).DefaultIfEmpty(double.NaN).Max();
                if (!double.IsNaN(ikinci)) KonsolTf = (ust - ikinci) / B * 1000;
                KonsolUcY = ustS.Max(s => Math.Max(Y(s.X1), Y(s.X2)));
                // alt başlığın düz kısmının uç tarafı (eğimin başladığı yer)
                var altS = yat.Where(s => Math.Abs(s.Y1 - altY) < 0.01 * B).ToList();
                if (altS.Count > 0) KonsolEgimY = altS.Max(s => Math.Max(Y(s.X1), Y(s.X2)));
                var ucD = cel.Where(s => s.Dusey && Math.Abs(Y(s.X1) - KonsolUcY) < 0.03).ToList();
                KonsolUcH = ucD.Count > 0 ? ucD.Max(s => Math.Abs(s.Y2 - s.Y1)) / B * 1000 : double.NaN;
                KonsolKokH = KonsolKokH / B * 1000;
                foreach (var d in daire.Where(d => Kat(d.K, "CELIK", "ELIK") && Icinde(d.X, d.Y) && d.Y < ust && d.Y > altY)) Delikler.Add((Y(d.X), d.R / B));
                Delikler.Sort();
                Okunanlar.Add($"konsol: üst kot {KonsolUstKot:0.000}, kök {KonsolKokH:0} mm, uç {KonsolUcH:0} mm, uç kolon dış yüzünden {KonsolUcY:0.000} m, eğim başlangıcı {KonsolEgimY:0.000} m, başlık {KonsolTf:0} mm, {Delikler.Count} gövde deliği Ø{(Delikler.Count > 0 ? Delikler[0].R * 2000 : 0):0}");
            }
            else Uyarilar.Add("Kesitte markiz konsolu (ÇELİK katmanı) bulunamadı; varsayılan konsol kullanılır.");

            // cam taşıyıcı aşıklar (PROFİL katmanı, camın altındaki küçük dikdörtgenler) ve gergi (uzun eğik çizgiler)
            var prf = kap.Where(k => Kat(k.K, "PROFIL", "PROFİL") && Icinde(k.Xm, k.Ym) && k.W < 0.25 * B && k.H < 0.10 * B && Math.Abs(k.Y1 - camAlt) < 0.02 * B).OrderBy(k => Y(k.Xm)).ToList();
            if (prf.Count > 0)
            {
                foreach (var p in prf) AsikY.Add(Y(p.Xm));
                AsikB = prf[0].W / B * 1000; AsikH = prf[0].H / B * 1000; AsikAltKot = Z(prf.Min(p => p.Y0));
                Okunanlar.Add($"cam taşıyıcıları: {AsikY.Count} sıra, y = {string.Join(" / ", AsikY.Select(v => v.ToString("0.000", Inv)))} m, {AsikB:0}×{AsikH:0} mm");
            }
            var egik = seg.Where(s => Kat(s.K, "PROFIL", "PROFİL") && Icinde(s.X1, s.Y1) && s.Boy > 1.0 * B && !s.Yatay && !s.Dusey).ToList();
            if (egik.Count > 0)
            {
                (double U, double V) Ust(Seg s) => s.Y1 > s.Y2 ? (s.X1, s.Y1) : (s.X2, s.Y2);
                (double U, double V) Alt(Seg s) => s.Y1 > s.Y2 ? (s.X2, s.Y2) : (s.X1, s.Y1);
                GergiUstY = egik.Average(s => Y(Ust(s).U)); GergiUstKot = Z(egik.Average(s => Ust(s).V));
                GergiAltY = egik.Average(s => Y(Alt(s).U)); GergiAltKot = Z(egik.Average(s => Alt(s).V));
                Okunanlar.Add($"gergi: alt uç y {GergiAltY:0.000} m / kot {GergiAltKot:0.000}, üst uç y {GergiUstY:0.000} m / kot {GergiUstKot:0.000}");
            }

            // ---------------- mimari plan: saçak bloğu → konsol yerleri ve cam genişliği
            var sb = blok.FirstOrDefault();
            if (sb != null)
            {
                var mk = kap.Where(k => Kat(k.K, "KOLON") && Kat(k.K, "SER", "MIMARI") && sol != null && Math.Abs(k.W - sol.W) < 0.05 * B && Math.Abs(k.H - sol.H) < 0.05 * B).OrderBy(k => k.X0).ToList();
                var prof = sb.Ic.Where(q => Kat(q.Ad, "PROFIL", "PROFİL") || true).OrderBy(q => q.X).ToList();
                var mSol = mk.LastOrDefault(k => k.X1 <= prof.FirstOrDefault().X + 1e-6);
                var mSag = mk.FirstOrDefault(k => k.X0 >= prof.LastOrDefault().X - 1e-6);
                if (mSol != null && mSag != null && prof.Count > 0)
                {
                    double ref0 = mSol.X1;
                    foreach (var q in prof) KonsolX.Add((q.X - ref0) / B);
                    var cz = sb.Cizgi.Where(s => s.Yatay).ToList();
                    if (cz.Count > 0) { CamX0 = (cz.Min(s => Math.Min(s.X1, s.X2)) - ref0) / B; CamX1 = (cz.Max(s => Math.Max(s.X1, s.X2)) - ref0) / B; }
                    double mAc = (mSag.X0 - mSol.X1) / B;
                    if (!double.IsNaN(Aciklik) && Math.Abs(mAc - Aciklik) > 0.05) Uyarilar.Add($"Mimari plandaki kolon arası ({mAc:0.00} m) statik plandan ({Aciklik:0.00} m) farklı; konsol yerleri sol kolon yüzüne göre aktarıldı.");
                    Okunanlar.Add($"mimari: {KonsolX.Count} konsol, x = {string.Join(" ", KonsolX.Select(v => v.ToString("0.00", Inv)))} m; cam x {CamX0:0.00} – {CamX1:0.00} m");
                }
                else Uyarilar.Add("Mimari planda saçak bloğu bulundu ancak kolonlar eşlenemedi; konsol yerleri formdan.");
            }
            else Uyarilar.Add("Mimari planda saçak (CAM SAÇAK) bloğu bulunamadı; konsol sayısı ve aralığı formdan.");
        }
    }
}
