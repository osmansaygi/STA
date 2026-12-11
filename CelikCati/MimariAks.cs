using System.Text.RegularExpressions;
using ACadSharp;
using ACadSharp.Entities;
using CSMath;
using GesRaporu;

namespace CelikCati
{
    /// <summary>Mimari aks (çatı yerel ekseninde, m): Dusey = x = C sabit (numaralı akslar genelde), değilse y = C.</summary>
    public sealed class MimariAksi
    {
        public string Ad { get; set; } = "";
        public bool Dusey { get; set; }
        public double C { get; set; }
    }

    /// <summary>
    /// Mimari aksların çatı planına taşınması: çatı planında aks yoksa çatıya en yakın kat planının aks balonları ve aks çizgileri okunur;
    /// kat planı ile çatı planı arasındaki kayma, iki plandaki uzun düşey / yatay çizgilerin (dış duvarlar) en çok çakıştığı ötelemeden bulunur.
    /// </summary>
    public static class MimariAksOku
    {
        private static readonly Regex AdRx = new(@"^\s*([0-9]{1,2}[A-Z']?|[A-Z]{1,2}[0-9']?)\s*$");

        public static List<MimariAksi> Bul(DwgBilgi b, DwgBilgi.PlanCizimi cati, string catiBaslik, out string not)
        {
            not = "";
            var sonuc = new List<MimariAksi>();
            if (b?.Belge == null || cati == null) return sonuc;
            double birim = 1 / cati.BirimMetre;   // 1 m kaç çizim birimi
            // kat planları: "KAT PLANI" başlıkları (çatı değil); çatıya en yakın kat (en büyük numara) önce
            int Kat(string m)
            {
                var u = m.ToUpperInvariant();
                if (u.Contains("ÇATI") || u.Contains("CATI")) return -100;
                var k = Regex.Match(u, @"(\d{1,2})\s*\.?\s*(NORMAL\s*)?KAT");
                if (k.Success) return int.Parse(k.Groups[1].Value);
                if (u.Contains("ZEMİN") || u.Contains("ZEMIN")) return 0;
                if (u.Contains("BODRUM")) return -1;
                return -50;
            }
            var katlar = b.PlanBasliklari.Where(y => Kat(y.Metin) > -100 && y.Metin.ToUpperInvariant().Contains("PLAN"))
                .OrderByDescending(y => Kat(y.Metin)).ThenBy(y => Math.Abs(y.X - (cati.MinX + cati.MaxX) / 2)).ToList();
            // tüm aks yazıları ve aks çizgileri (iç içe bloklar dahil, dünya koordinatında)
            var yazilar = new List<(string Ad, double X, double Y)>();
            var dusey = new List<(double X, double Y1, double Y2)>(); var yatay = new List<(double Y, double X1, double X2)>();
            var daire = new List<(double X, double Y, double R)>();
            void Gez(IEnumerable<Entity> es, Transform t, string ustBlok, int d)
            {
                foreach (var e in es)
                {
                    string ly = (e.Layer?.Name ?? "").ToUpperInvariant();
                    bool aks = ly.Contains("AKS") || (ustBlok ?? "").ToUpperInvariant().Contains("AKS");
                    switch (e)
                    {
                        case TextEntity te when aks && AdRx.IsMatch(te.Value ?? ""):
                            { var p = t.ApplyTransform(te.InsertPoint); var q = t.ApplyTransform(te.AlignmentPoint); var r = te.AlignmentPoint.IsZero() ? p : q; yazilar.Add((te.Value.Trim(), r.X, r.Y)); break; }
                        case MText m when aks && AdRx.IsMatch(m.Value ?? ""):
                            { var p = t.ApplyTransform(m.InsertPoint); yazilar.Add((m.Value.Trim(), p.X, p.Y)); break; }
                        case Line l when ly.Contains("AKS"):
                            {
                                var a = t.ApplyTransform(l.StartPoint); var c = t.ApplyTransform(l.EndPoint);
                                if (Math.Abs(a.X - c.X) < 0.01 * birim && Math.Abs(a.Y - c.Y) > 2 * birim) dusey.Add(((a.X + c.X) / 2, Math.Min(a.Y, c.Y), Math.Max(a.Y, c.Y)));
                                else if (Math.Abs(a.Y - c.Y) < 0.01 * birim && Math.Abs(a.X - c.X) > 2 * birim) yatay.Add(((a.Y + c.Y) / 2, Math.Min(a.X, c.X), Math.Max(a.X, c.X)));
                                break;
                            }
                        case Circle ci when aks && ci.Radius > 0.05 * birim && ci.Radius < 1.0 * birim:
                            { var p = t.ApplyTransform(ci.Center); var q = t.ApplyTransform(ci.Center + new XYZ(ci.Radius, 0, 0)); daire.Add((p.X, p.Y, Math.Abs(q.X - p.X))); break; }
                        case Insert i when i.Block != null && d < 5:
                            {
                                foreach (var at in i.Attributes)
                                    if (AdRx.IsMatch(at.Value ?? "") && (aks || (at.Tag ?? "").ToUpperInvariant().Contains("AKS") || (i.Block.Name ?? "").ToUpperInvariant().Contains("AKS")))
                                    { var p = t.ApplyTransform(at.AlignmentPoint.IsZero() ? at.InsertPoint : at.AlignmentPoint); yazilar.Add((at.Value.Trim(), p.X, p.Y)); }
                                Gez(i.Block.Entities, new Transform(t.Matrix * i.GetTransform().Matrix), i.Block.Name, d + 1);
                                break;
                            }
                    }
                }
            }
            Gez(b.Belge.Entities, new Transform(Matrix4.Identity), null, 0);
            if (yazilar.Count == 0) { not = "Mimari aks yazısı bulunamadı."; return sonuc; }

            foreach (var kat in katlar)
            {
                DwgBilgi.PlanCizimi kp; try { kp = b.PlanCiz(kat, 2.095, 1.039); } catch { kp = null; }
                if (kp == null) continue;
                bool Icinde(double x, double y) => x >= kp.MinX - 3 * birim && x <= kp.MaxX + 3 * birim && y >= kp.MinY - 3 * birim && y <= kp.MaxY + 3 * birim;
                // bu plandaki akslar: yazının yakınından geçen (yazı çizginin ucunun ötesinde) aks çizgisi
                var akslar = new Dictionary<string, (bool Dusey, double C)>();
                foreach (var (ad, x0, y0) in yazilar.Where(w => Icinde(w.X, w.Y)))
                {
                    if (akslar.ContainsKey(ad)) continue;
                    // yazı balonun içinde: konum balon merkezinden (yazı ekleme noktası çoğu zaman sola / aşağı kayıktır)
                    var bl = daire.Where(c => Math.Sqrt(Math.Pow(c.X - x0, 2) + Math.Pow(c.Y - y0, 2)) < c.R * 1.2).OrderBy(c => Math.Pow(c.X - x0, 2) + Math.Pow(c.Y - y0, 2)).ToList();
                    double x = bl.Count > 0 ? bl[0].X : x0, y = bl.Count > 0 ? bl[0].Y : y0;
                    var dz = dusey.Where(l => Math.Abs(l.X - x) < 0.5 * birim && (y > l.Y2 - 0.2 * birim || y < l.Y1 + 0.2 * birim) && Math.Min(Math.Abs(y - l.Y2), Math.Abs(y - l.Y1)) < 3 * birim).OrderBy(l => Math.Abs(l.X - x)).ToList();
                    var yt = yatay.Where(l => Math.Abs(l.Y - y) < 0.5 * birim && (x > l.X2 - 0.2 * birim || x < l.X1 + 0.2 * birim) && Math.Min(Math.Abs(x - l.X2), Math.Abs(x - l.X1)) < 3 * birim).OrderBy(l => Math.Abs(l.Y - y)).ToList();
                    if (dz.Count > 0 && (yt.Count == 0 || Math.Abs(dz[0].X - x) <= Math.Abs(yt[0].Y - y))) akslar[ad] = (true, dz[0].X);
                    else if (yt.Count > 0) akslar[ad] = (false, yt[0].Y);
                }
                if (akslar.Count(a => a.Value.Dusey) < 2) continue;
                // kat planı → çatı planı ötelemesi: uzun düşey / yatay çizgi koordinatlarının farklarının en sık değeri (1 cm)
                // öteleme adayı başına çakışan çizgilerin ortak uzunluğu (uzun dış duvarlar baskın olur); ±1 birim komşular birlikte
                (double D, int N) Kayma(List<(double V, double L)> kat0, List<(double V, double L)> cat0, double tahmin)
                {
                    var puan = new Dictionary<double, double>(); var say = new Dictionary<double, int>();
                    foreach (var p in kat0) foreach (var q in cat0)
                    {
                        double d0 = Math.Round(q.V - p.V); if (Math.Abs(d0 - tahmin) > 8 * birim) continue;
                        puan[d0] = puan.GetValueOrDefault(d0) + Math.Min(p.L, q.L); say[d0] = say.GetValueOrDefault(d0) + 1;
                    }
                    if (puan.Count == 0) return (tahmin, 0);
                    var sira = puan.Keys.Select(d0 => (D: d0, P: puan.GetValueOrDefault(d0) + puan.GetValueOrDefault(d0 - 1) + puan.GetValueOrDefault(d0 + 1),
                        N: say.GetValueOrDefault(d0) + say.GetValueOrDefault(d0 - 1) + say.GetValueOrDefault(d0 + 1))).OrderByDescending(v => v.P).ThenBy(v => Math.Abs(v.D - tahmin)).ToList();
                    if (Environment.GetEnvironmentVariable("CATI_AKSDEBUG") == "1") Console.Error.WriteLine("kayma adayları: " + string.Join(" ", sira.Take(6).Select(v => $"{v.D}:{v.P:0}/{v.N}")));
                    return (sira[0].D, sira[0].N);
                }
                double Uzun(Cizgi l) => Math.Sqrt(Math.Pow(l.X2 - l.X1, 2) + Math.Pow(l.Y2 - l.Y1, 2));
                List<(double, double)> DX(DwgBilgi.PlanCizimi p) => p.Cizgiler.Where(l => Math.Abs(l.X1 - l.X2) < 1 && Uzun(l) > 2 * birim).Select(l => ((l.X1 + l.X2) / 2, Uzun(l))).ToList();
                List<(double, double)> DY(DwgBilgi.PlanCizimi p) => p.Cizgiler.Where(l => Math.Abs(l.Y1 - l.Y2) < 1 && Uzun(l) > 2 * birim).Select(l => ((l.Y1 + l.Y2) / 2, Uzun(l))).ToList();
                var catiYazi = b.PlanBasliklari.FirstOrDefault(y => y.Metin == catiBaslik && y.X >= cati.MinX && y.X <= cati.MaxX) ?? b.PlanBasliklari.FirstOrDefault(y => y.Metin == catiBaslik);
                double tx = catiYazi != null ? catiYazi.X - kat.X : (cati.MinX + cati.MaxX) / 2 - (kp.MinX + kp.MaxX) / 2;
                double ty = catiYazi != null ? catiYazi.Y - kat.Y : (cati.MinY + cati.MaxY) / 2 - (kp.MinY + kp.MaxY) / 2;
                if (Environment.GetEnvironmentVariable("CATI_AKSDEBUG") == "1") Console.Error.WriteLine($"çerçeve kat {kp.MinX:0.##}..{kp.MaxX:0.##} / {kp.MinY:0.##}..{kp.MaxY:0.##} Y0 {kp.CerceveY0:0.##} çatı {cati.MinX:0.##}..{cati.MaxX:0.##} / {cati.MinY:0.##}..{cati.MaxY:0.##} Y0 {cati.CerceveY0:0.##}");
                // önce pafta çerçevesi: paftalar aynı şablondan çoğaltıldıysa çerçeve sol kenarı ve düşey bandı aynı ötelemeyle kayar
                (double D, int N) kx, ky; string yontem;
                if (Math.Abs(kp.CerceveY0 - cati.CerceveY0) < 0.5 || Math.Abs((cati.CerceveY0 - kp.CerceveY0) - (cati.MinY - kp.MinY)) < 2 * birim)
                {
                    kx = (Math.Round(cati.MinX - kp.MinX, 2), 99); ky = (Math.Round(cati.CerceveY0 - kp.CerceveY0, 2), 99); yontem = "pafta çerçevesi";
                }
                else { kx = Kayma(DX(kp), DX(cati), tx); ky = Kayma(DY(kp), DY(cati), ty); yontem = "duvar çizgileri"; }
                if (kx.N < 3 || ky.N < 3) continue;
                foreach (var (ad, (dus, c)) in akslar)
                {
                    double v = dus ? (c + kx.D - cati.MinX) * cati.BirimMetre : (c + ky.D - cati.MinY) * cati.BirimMetre;
                    sonuc.Add(new MimariAksi { Ad = ad, Dusey = dus, C = Math.Round(v, 3) });
                }
                not = $"Mimari akslar \"{kat.Metin}\" planından alındı ({akslar.Count} aks; çatı planına öteleme {kx.D * cati.BirimMetre:0.00} / {ky.D * cati.BirimMetre:0.00} m, {yontem}).";
                return sonuc.OrderBy(a => a.Dusey ? 0 : 1).ThenBy(a => a.C).ToList();
            }
            not = "Mimari aksları çatı planına taşınamadı (kat planı eşleşmedi).";
            return sonuc;
        }
    }
}
