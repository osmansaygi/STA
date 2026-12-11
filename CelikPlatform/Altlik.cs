using System.Globalization;
using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;

namespace CelikPlatform
{
    /// <summary>Kesitteki bir kademe: x aralığı ve bitmiş üst kotu (m; z en alçak zemine göre).</summary>
    public sealed class Kademe
    {
        public double X0, X1, Z;
        public double Derinlik => X1 - X0;
    }

    /// <summary>Altlıktaki bir platform parçası: plan sınırı (kapalı çokgen) + onunla aynı x aralığındaki kesit çizgisi.</summary>
    public sealed class BlokAltlik
    {
        public string Ad = "";
        public List<P2> Plan = new();          // m, plan koordinatı (x: kademe doğrultusu)
        public List<P2> Kesit = new();         // m, (x, z)
        public List<Kademe> Kademeler = new();
        public double ZeminBas, ZeminSon;      // kesit uçlarındaki zemin kotu (z)
        public double X0 => Plan.Min(p => p.X);
        public double X1 => Plan.Max(p => p.X);
        public double Y0 => Plan.Min(p => p.Y);
        public double Y1 => Plan.Max(p => p.Y);
        public double Alan => Math.Abs(Cokgen.Alan(Plan));
    }

    /// <summary>
    /// Kullanıcının hazırladığı platform altlığı. Katmanlar (" (BEYKENT)" eki olsa da olmasa da): MERDIVEN ya da PLATFORM = plan sınırları (kapalı çoklu çizgi)
    /// ve kesit çizgileri (açık çoklu çizgi; planın altında, aynı x hizasında); DOSEME = kesitte mevcut döşeme; KOT YAZI / KOT CIZGISI = kot işareti.
    /// Plan x ekseni kademe doğrultusudur; kesit, planla aynı x koordinatlarında çizilir. Koordinatlar metreye çevrilir; orijin planların sol alt köşesidir.
    /// </summary>
    public sealed class Altlik
    {
        public string Yol = "";
        public double Birim = 0.01;                    // çizim birimi → m
        public List<BlokAltlik> Bloklar = new();
        public List<List<P2>> Doseme = new();          // kesitte döşeme çokgenleri (x, z)
        /// <summary>z = 0'ın (en alçak zemin) mutlak kotu (m); kot işareti okunabildiyse.</summary>
        public double KotSifir; public bool KotOkundu;
        /// <summary>Kesitten okunan döşeme kalınlığı (m); okunamadıysa 0.</summary>
        public double DosemeKalinligi;
        public List<string> Uyarilar = new();

        private static string Ad(string katman)
        {
            string s = (katman ?? "").ToUpperInvariant().Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O').Replace('Ç', 'C');
            int i = s.IndexOf('(');
            if (i > 0) s = s[..i];
            return string.Join(" ", s.Split(new[] { ' ', '_', '-' }, StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Kesitte x hizasındaki zemin (döşeme üstü) kotu: döşeme çokgeninin, verilen kotun altındaki en üst yüzü; yoksa kesit uçlarından.</summary>
        public double Zemin(BlokAltlik b, double x, double ustSinir)
        {
            double en = double.NegativeInfinity;
            foreach (var d in Doseme)
                foreach (var (y0, y1) in Cokgen.DuseyKesit(d, x))
                    if (y1 <= ustSinir + 0.002 && y1 > en) en = y1;
            if (!double.IsNegativeInfinity(en)) return en;
            double t = b.X1 - b.X0 < 1e-9 ? 0 : Math.Clamp((x - b.X0) / (b.X1 - b.X0), 0, 1);
            return Math.Abs(b.ZeminBas - b.ZeminSon) < 0.002 ? Math.Min(b.ZeminBas, b.ZeminSon) : (t < 0.5 ? b.ZeminBas : b.ZeminSon);
        }

        public static Altlik Oku(string yol)
        {
            // dosya AutoCAD'de açıkken de okunabilsin: geçici kopya
            string gecici = Path.Combine(Path.GetTempPath(), "celikplatform_" + Guid.NewGuid().ToString("N") + ".dwg");
            CadDocument doc;
            try
            {
                using (var kaynak = new FileStream(yol, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var hedef = File.Create(gecici)) kaynak.CopyTo(hedef);
                doc = DwgReader.Read(gecici);
            }
            finally { try { File.Delete(gecici); } catch { } }

            var a = new Altlik { Yol = yol };
            var kapali = new List<List<P2>>(); var acik = new List<List<P2>>(); var doseme = new List<List<P2>>();
            var kotYazi = new List<(P2 P, string M)>(); var kotCizgi = new List<P2>();
            int cizgiSay = 0;
            static List<P2> Cok(LwPolyline p)
            {
                var n = p.Vertices.Select(v => new P2(v.Location.X, v.Location.Y)).ToList();
                for (int i = n.Count - 1; i > 0; i--) if (n[i].Uzaklik(n[i - 1]) < 1e-9) n.RemoveAt(i);
                return n;
            }
            foreach (var e in doc.ModelSpace.Entities)
            {
                string k = Ad(e.Layer?.Name);
                switch (k)
                {
                    case "MERDIVEN": case "PLATFORM": case "PLATFORM PLAN": case "PLATFORM KESIT":
                        if (e is LwPolyline p)
                        {
                            var n = Cok(p);
                            bool kap = p.IsClosed || (n.Count > 3 && n[0].Uzaklik(n[^1]) < 1e-6);
                            if (kap && n.Count > 3 && n[0].Uzaklik(n[^1]) < 1e-6) n.RemoveAt(n.Count - 1);
                            if (n.Count >= 2) (kap && n.Count >= 3 ? kapali : acik).Add(n);
                        }
                        else if (e is Line) cizgiSay++;
                        break;
                    case "DOSEME":
                        if (e is LwPolyline pd && pd.Vertices.Count >= 3) doseme.Add(Cok(pd));
                        break;
                    case "KOT YAZI":
                        if (e is TextEntity t && !string.IsNullOrWhiteSpace(t.Value)) kotYazi.Add((new P2(t.InsertPoint.X, t.InsertPoint.Y), t.Value.Trim()));
                        else if (e is MText mt && !string.IsNullOrWhiteSpace(mt.Value)) kotYazi.Add((new P2(mt.InsertPoint.X, mt.InsertPoint.Y), mt.Value.Trim()));
                        break;
                    case "KOT CIZGISI":
                        if (e is Line l) { kotCizgi.Add(new P2(l.StartPoint.X, l.StartPoint.Y)); kotCizgi.Add(new P2(l.EndPoint.X, l.EndPoint.Y)); }
                        else if (e is LwPolyline pk) kotCizgi.AddRange(Cok(pk));
                        break;
                }
            }
            if (cizgiSay > 0) a.Uyarilar.Add($"MERDIVEN / PLATFORM katmanındaki {cizgiSay} tekil çizgi (LINE) dikkate alınmadı: plan sınırı kapalı, kesit açık çoklu çizgi (PLINE) olmalıdır.");
            // zemine (döşeme çokgenine) oturan kapalı çoklu çizgi de kesittir (ör. dikdörtgen sahne kesiti)
            if (doseme.Count > 0)
            {
                double dy1 = doseme.Max(d => d.Max(p => p.Y)), dx0 = doseme.Min(d => d.Min(p => p.X)), dx1 = doseme.Max(d => d.Max(p => p.X));
                foreach (var n in kapali.ToList())
                {
                    double y0 = n.Min(p => p.Y), x0 = n.Min(p => p.X), x1 = n.Max(p => p.X);
                    if (y0 <= dy1 + 1e-6 && x1 > dx0 && x0 < dx1) { kapali.Remove(n); int i0 = n.IndexOf(n.OrderBy(p => p.Y).ThenBy(p => p.X).First()); acik.Add(n.Skip(i0 + 1).Concat(n.Take(i0 + 1)).ToList()); }
                }
            }
            if (kapali.Count == 0) throw new InvalidOperationException("Çizimde plan sınırı bulunamadı. Plan sınırları \"MERDIVEN (BEYKENT)\" (ya da \"PLATFORM\") katmanında kapalı çoklu çizgi olmalıdır.");
            if (acik.Count == 0) throw new InvalidOperationException("Çizimde kesit çizgisi bulunamadı. Platform kesiti \"MERDIVEN (BEYKENT)\" (ya da \"PLATFORM\") katmanında, planın altında ve aynı x hizasında açık çoklu çizgi olmalıdır.");

            double gen = Math.Max(kapali.Max(n => n.Max(p => p.X)) - kapali.Min(n => n.Min(p => p.X)), kapali.Max(n => n.Max(p => p.Y)) - kapali.Min(n => n.Min(p => p.Y)));
            a.Birim = gen > 5000 ? 0.001 : gen > 50 ? 0.01 : 1.0;
            double b = a.Birim;
            double ox = kapali.Min(n => n.Min(p => p.X)), oy = kapali.Min(n => n.Min(p => p.Y));
            foreach (var n in acik) if (n[0].X > n[^1].X) n.Reverse();
            double zRef = acik.Min(n => Math.Min(n[0].Y, n[^1].Y));
            P2 Pl(P2 p) => new((p.X - ox) * b, (p.Y - oy) * b);
            P2 Ks(P2 p) => new((p.X - ox) * b, (p.Y - zRef) * b);
            a.Doseme = doseme.Select(d => d.Select(Ks).ToList()).ToList();

            // kot işareti: yazıya en yakın kot çizgisi ucunun en alçak noktası referans
            foreach (var (pt, m) in kotYazi)
            {
                string s = m.Replace("±", "").Replace("+", "").Replace(',', '.').Trim();
                if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var kot)) continue;
                var yakin = kotCizgi.Where(q => q.Uzaklik(pt) < 1.0 / b).ToList();
                double yk = yakin.Count > 0 ? yakin.Min(q => q.Y) : pt.Y;
                a.KotSifir = kot + (zRef - yk) * b; a.KotOkundu = true;
                break;
            }

            var kesitler = acik.Select(n => n.Select(Ks).ToList()).ToList();
            var kullanilan = new HashSet<int>();
            foreach (var pn in kapali.Select(n => n.Select(Pl).ToList()).OrderBy(n => n.Min(p => p.X)))
            {
                var plan = Duzelt(pn);
                if (Cokgen.Alan(plan) < 0) plan.Reverse();
                double px0 = plan.Min(p => p.X), px1 = plan.Max(p => p.X);
                int en = -1; double enOrt = 0;
                for (int i = 0; i < kesitler.Count; i++)
                {
                    double ort = Math.Min(px1, kesitler[i][^1].X) - Math.Max(px0, kesitler[i][0].X);
                    if (ort > enOrt) { enOrt = ort; en = i; }
                }
                if (en < 0 || enOrt < 0.5 * (px1 - px0))
                {
                    a.Uyarilar.Add($"x = {N(px0)}–{N(px1)} m arasındaki plan sınırının altında kesit çizgisi bulunamadı; bu parça hesaba katılmadı.");
                    continue;
                }
                kullanilan.Add(en);
                var ks = kesitler[en];
                var blok = new BlokAltlik { Plan = plan, Kesit = ks, ZeminBas = ks[0].Y, ZeminSon = ks[^1].Y };
                bool egik = false;
                for (int i = 0; i + 1 < ks.Count; i++)
                {
                    double dx = ks[i + 1].X - ks[i].X, dz = ks[i + 1].Y - ks[i].Y;
                    if (Math.Abs(dx) < 0.005) continue;                       // rıht
                    if (Math.Abs(dz) > 0.003) egik = true;
                    double z = Math.Max(ks[i].Y, ks[i + 1].Y), x0 = Math.Min(ks[i].X, ks[i + 1].X), x1 = Math.Max(ks[i].X, ks[i + 1].X);
                    if (blok.Kademeler.Count > 0 && Math.Abs(blok.Kademeler[^1].Z - z) < 0.003 && Math.Abs(blok.Kademeler[^1].X1 - x0) < 0.005) blok.Kademeler[^1].X1 = x1;
                    else blok.Kademeler.Add(new Kademe { X0 = x0, X1 = x1, Z = z });
                }
                if (egik) a.Uyarilar.Add($"x = {N(px0)}–{N(px1)} m kesitinde eğimli yüzey var: eğimli parça üst kotunda yatay kademe kabul edildi.");
                blok.Kademeler = blok.Kademeler.OrderBy(k => k.X0).ToList();
                if (blok.Kademeler.Count == 0) { a.Uyarilar.Add($"x = {N(px0)}–{N(px1)} m kesitinde yatay kademe bulunamadı."); continue; }
                // kesit ile plan sınırı arasındaki küçük farklar: plan sınırı esas alınır (çelik plan dışına çıkmaz)
                if (Math.Abs(blok.Kademeler[0].X0 - px0) > 0.10 || Math.Abs(blok.Kademeler[^1].X1 - px1) > 0.10)
                    a.Uyarilar.Add($"x = {N(px0)}–{N(px1)} m parçasında kesit ile plan sınırı 10 cm'den fazla farklı; plan sınırı esas alındı.");
                blok.Kademeler[0].X0 = px0; blok.Kademeler[^1].X1 = px1;
                blok.Kademeler.RemoveAll(k => k.X1 - k.X0 < 0.02);
                a.Bloklar.Add(blok);
            }
            if (a.Bloklar.Count == 0) throw new InvalidOperationException("Plan sınırlarıyla eşleşen kesit çizgisi bulunamadı. Kesit, planla aynı x hizasında (planın altında) çizilmelidir.");
            for (int i = 0; i < a.Bloklar.Count; i++) a.Bloklar[i].Ad = "P" + (i + 1);
            if (kullanilan.Count < kesitler.Count) a.Uyarilar.Add($"{kesitler.Count - kullanilan.Count} kesit çizgisinin üstünde plan sınırı bulunamadı; bu kesit(ler) dikkate alınmadı.");

            // döşeme kalınlığı: blok ortasında döşeme çokgeninin üst ve alt yüzü
            foreach (var blok in a.Bloklar)
            {
                double xm = (blok.X0 + blok.X1) / 2, ust = a.Zemin(blok, xm, blok.Kademeler.Min(k => k.Z));
                foreach (var d in a.Doseme)
                    foreach (var (y0, y1) in Cokgen.DuseyKesit(d, xm))
                        if (Math.Abs(y1 - ust) < 0.003 && y1 - y0 > 0.05) a.DosemeKalinligi = a.DosemeKalinligi == 0 ? y1 - y0 : Math.Min(a.DosemeKalinligi, y1 - y0);
            }
            return a;
        }

        /// <summary>Plan köşelerindeki küçük sapmaları giderir: 3 cm'den yakın x / y değerleri aynı hizaya alınır (çizim hassasiyeti).</summary>
        private static List<P2> Duzelt(List<P2> p)
        {
            static Dictionary<double, double> Kume(IEnumerable<double> v)
            {
                var s = v.Distinct().OrderBy(x => x).ToList(); var r = new Dictionary<double, double>();
                int i = 0;
                while (i < s.Count)
                {
                    int j = i; while (j + 1 < s.Count && s[j + 1] - s[i] < 0.03) j++;
                    double ort = s.Skip(i).Take(j - i + 1).Average();
                    for (int k = i; k <= j; k++) r[s[k]] = ort;
                    i = j + 1;
                }
                return r;
            }
            var kx = Kume(p.Select(q => q.X)); var ky = Kume(p.Select(q => q.Y));
            var n = p.Select(q => new P2(kx[q.X], ky[q.Y])).ToList();
            for (int i = n.Count - 1; i >= 0 && n.Count > 3; i--) if (n[i].Uzaklik(n[(i + 1) % n.Count]) < 1e-6) n.RemoveAt(i);
            return n;
        }

        public static string N(double v, int d = 2) => v.ToString("0." + new string('0', d), CultureInfo.GetCultureInfo("tr-TR"));
    }
}
