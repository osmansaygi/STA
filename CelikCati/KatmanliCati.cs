using System.Globalization;
using System.Text.RegularExpressions;
using ACadSharp.Entities;
using GesRaporu;

namespace CelikCati
{
    /// <summary>
    /// BEYKENT katmanlarıyla çizilmiş sade çatı planı (pafta/başlık gerekmez):
    /// CIZGI kapalı çoklu çizgi = çatı (saçak) sınırı, CIZGI çizgileri = mahya / kırım / dere,
    /// DOSEME = döşeme sınırı (altlık), KALIP BOSLUK = baca / boşluk, YAZI üçgen ok + sayı = yüzey eğimi (%, ok suyun aktığı yöne),
    /// KOT YAZI = mahya ve alt döşeme kotları (çatı içindeki / büyük olan mahya, dışındaki / küçük olan döşeme; "MAHYA" / "DÖŞEME" yazılırsa o esas).
    /// </summary>
    public sealed class KatmanliCati
    {
        public const string Baslik = "ÇATI PLANI (BEYKENT katmanlı çizim)";

        public DwgBilgi.PlanCizimi Plan { get; } = new();
        /// <summary>Kapalı CIZGI çoklu çizgileri (çizim birimi).</summary>
        public List<List<(double X, double Y)>> Sinirlar { get; } = new();
        /// <summary>Eğim okları (çizim birimi): okun ortası, su akış yönü (birim), eğim %.</summary>
        public List<(double X, double Y, double Dx, double Dy, double Egim)> Oklar { get; } = new();
        /// <summary>DOSEME katmanı çizgi yolları (çizim birimi; kapalı olanın ilk noktası sonda tekrarlanır).</summary>
        public List<List<(double X, double Y)>> Dosemeler { get; } = new();
        /// <summary>Plan.Cizgiler içindeki DOSEME parçaları (mimari altlığa ayrıca çizilmez).</summary>
        public HashSet<Cizgi> DosemeCizgileri { get; } = new();
        /// <summary>PARAPET kapalı çizgileri (iç ve dış yüz; aradaki şerit parapet duvarı).</summary>
        public List<List<(double X, double Y)>> Parapetler { get; } = new();
        /// <summary>Parapetler ile aynı sırada: çizginin içine yazılmış kot (yoksa null). Parapet parça parça farklı yükseklikte olabilir.</summary>
        public List<(double V, double X, double Y)?> ParapetKotlari { get; } = new();
        /// <summary>OLUK kapalı çizgileri (iki kenar; aradaki şerit sac oluk).</summary>
        public List<List<(double X, double Y)>> Oluklar { get; } = new();
        /// <summary>OLUK katmanındaki daireler: yağmur iniş borusu.</summary>
        public List<(double X, double Y)> Inisler { get; } = new();
        public double? MahyaKotu, DosemeKotu, ParapetKotu;
        /// <summary>OLUK katmanına "h=15" yazıldıysa oluk derinliği (m).</summary>
        public double? OlukDerinligi;
        public List<string> Notlar { get; } = new();

        private static readonly CultureInfo Ic = CultureInfo.InvariantCulture;

        public static string Katman(string ad)
        {
            var s = (ad ?? "").ToUpper(new CultureInfo("tr-TR"));
            s = Regex.Replace(s, @"\(\s*BEYKENT\s*\)", "").Trim();
            return s.Replace('Ç', 'C').Replace('İ', 'I').Replace('Ş', 'S').Replace('Ğ', 'G').Replace('Ü', 'U').Replace('Ö', 'O');
        }

        /// <summary>Çizim bu biçimde değilse (CIZGI katmanında kapalı çoklu çizgi yoksa) null.</summary>
        /// <summary>Çizimde patlatılmış mimari kapak bulundu (çatı okumasından hariç tutuldu).</summary>
        public bool KapakVar { get; private set; }

        private static readonly Regex KapakEtiket = new(@"YAPI\s*SAH[İI]B[İI]|M[ÜU]ELL[İI]F|PARSEL|MAHALLE|PAFTA\s*/?\s*ADA|^\s*ADA\b|^\s*PAFTA\b|YAPI\s*DENET[İI]M|YAPI\s*SINIFI|[İI]NŞAAT\s*ALANI|KULLANIM\s*AMACI",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Kapak etiketlerinin (en az iki çeşit) kapsadığı bölge, kenar payıyla; yoksa null.</summary>
        private static (double X0, double Y0, double X1, double Y1)? KapakBolgesi(ACadSharp.CadDocument doc)
        {
            var nok = new List<(double X, double Y, double H, string E)>();
            foreach (var e in doc.Entities)
            {
                string s = e switch { TextEntity t => t.Value, MText m => Regex.Replace(m.Value ?? "", @"\\[A-OQ-Za-z][^;\\{}]*;|\\P|[{}]", " "), _ => null };
                if (string.IsNullOrWhiteSpace(s)) continue;
                var m2 = KapakEtiket.Match(s.ToUpper(new CultureInfo("tr-TR")));
                if (!m2.Success) continue;
                var p = e is TextEntity t2 ? (t2.InsertPoint.X, t2.InsertPoint.Y, t2.Height) : (((MText)e).InsertPoint.X, ((MText)e).InsertPoint.Y, ((MText)e).Height);
                nok.Add((p.Item1, p.Item2, p.Item3, Regex.Replace(m2.Value, @"\s+", "")));
            }
            if (nok.Select(q => q.E).Distinct().Count() < 2) return null;
            // en kalabalık etiket kümesi (yazı boyunun 60 katı içinde)
            double hm = Math.Max(nok.Select(q => q.H).OrderBy(v => v).ElementAt(nok.Count / 2), 1e-6);
            var kume = nok.Select(a => nok.Where(q => Math.Abs(q.X - a.X) < 60 * hm && Math.Abs(q.Y - a.Y) < 60 * hm).ToList()).OrderByDescending(l => l.Select(q => q.E).Distinct().Count()).First();
            if (kume.Select(q => q.E).Distinct().Count() < 2) return null;
            double x0 = kume.Min(q => q.X), x1 = kume.Max(q => q.X), y0 = kume.Min(q => q.Y), y1 = kume.Max(q => q.Y);
            double pay = Math.Max(Math.Max(x1 - x0, y1 - y0) * 0.6, 20 * hm);
            x0 -= pay; y0 -= pay; x1 += pay; y1 += pay;
            // etiketleri içine alan kapalı çerçeveler (kapak dış çizgisi) bölgeye katılır
            foreach (var p in doc.Entities.OfType<LwPolyline>())
            {
                var v = p.Vertices.Select(q => (q.Location.X, q.Location.Y)).ToList();
                if (v.Count < 3) continue;
                if (!kume.Any(q => IcindeMi(v, q.X, q.Y))) continue;
                x0 = Math.Min(x0, v.Min(q => q.X) - hm); x1 = Math.Max(x1, v.Max(q => q.X) + hm);
                y0 = Math.Min(y0, v.Min(q => q.Y) - hm); y1 = Math.Max(y1, v.Max(q => q.Y) + hm);
            }
            return (x0, y0, x1, y1);
        }

        private static bool KapakIcinde(ACadSharp.Entities.Entity e, (double X0, double Y0, double X1, double Y1) b)
        {
            bool I(double x, double y) => x >= b.X0 && x <= b.X1 && y >= b.Y0 && y <= b.Y1;
            return e switch
            {
                Line l => I(l.StartPoint.X, l.StartPoint.Y) && I(l.EndPoint.X, l.EndPoint.Y),
                LwPolyline p => p.Vertices.Count > 0 && p.Vertices.All(v => I(v.Location.X, v.Location.Y)),
                TextEntity t => I(t.InsertPoint.X, t.InsertPoint.Y),
                MText m => I(m.InsertPoint.X, m.InsertPoint.Y),
                Circle c => I(c.Center.X, c.Center.Y),
                _ => false,
            };
        }

        public static KatmanliCati Bul(DwgBilgi b)
        {
            var doc = b?.Belge;
            if (doc == null) return null;
            var k = new KatmanliCati();
            var cizgiler = new List<Cizgi>();
            var ucgenler = new List<List<(double X, double Y)>>();
            var sayilar = new List<(double X, double Y, double H, double V)>();
            var kotlar = new List<(double X, double Y, double V, string Etiket)>();
            var rxKot = new Regex(@"^\s*([+\-±]?)\s*(\d{1,4}[.,]\d{1,3})\s*(.*)$");
            var rxEgim = new Regex(@"^\s*%?\s*(\d{1,3}(?:[.,]\d{1,2})?)\s*%?\s*$");
            // çatı planının yanına konmuş (patlatılmış) mimari kapak: etiketlerinin bölgesindeki öğeler çatı okumasına katılmaz
            // (kapak değerleri DwgBilgi.Kapak ile ayrıca okunur; blok hâlindeki kapak zaten burada okunmaz)
            var kapak = KapakBolgesi(doc);
            if (kapak != null) k.KapakVar = true;
            foreach (var e in doc.Entities)
            {
                if (kapak != null && KapakIcinde(e, kapak.Value)) continue;
                string ly = Katman(e.Layer?.Name);
                bool cizgi = ly == "CIZGI", doseme = ly == "DOSEME", bosluk = ly == "KALIP BOSLUK" || ly == "BOSLUK", yazi = ly == "YAZI", kot = ly.StartsWith("KOT");
                bool parapet = ly == "PARAPET", oluk = ly == "OLUK";
                switch (e)
                {
                    case LwPolyline p when parapet || oluk:
                    {
                        var v = p.Vertices.Select(q => (q.Location.X, q.Location.Y)).ToList();
                        if (v.Count > 2 && Math.Abs(v[0].X - v[^1].X) < 1e-6 && Math.Abs(v[0].Y - v[^1].Y) < 1e-6) v.RemoveAt(v.Count - 1);
                        if (v.Count >= 3) (parapet ? k.Parapetler : k.Oluklar).Add(v);
                        break;
                    }
                    case Circle ci when oluk:
                        k.Inisler.Add((ci.Center.X, ci.Center.Y));
                        break;
                    case TextEntity t when oluk:
                        OlukYazi(t.Value);
                        break;
                    case MText m when oluk:
                        OlukYazi(m.Value);
                        break;
                    case Line l when cizgi || doseme || bosluk:
                        cizgiler.Add(new Cizgi(l.StartPoint.X, l.StartPoint.Y, l.EndPoint.X, l.EndPoint.Y, false));
                        if (doseme) { k.DosemeCizgileri.Add(cizgiler[^1]); k.Dosemeler.Add(new() { (l.StartPoint.X, l.StartPoint.Y), (l.EndPoint.X, l.EndPoint.Y) }); }
                        break;
                    case LwPolyline p when cizgi || doseme || bosluk:
                    {
                        var v = p.Vertices.Select(q => (q.Location.X, q.Location.Y)).ToList();
                        bool kapali = p.IsClosed || (v.Count > 2 && Math.Abs(v[0].X - v[^1].X) < 1e-6 && Math.Abs(v[0].Y - v[^1].Y) < 1e-6);
                        if (kapali && v.Count > 2 && Math.Abs(v[0].X - v[^1].X) < 1e-6 && Math.Abs(v[0].Y - v[^1].Y) < 1e-6) v.RemoveAt(v.Count - 1);
                        int n = kapali ? v.Count : v.Count - 1;
                        for (int i = 0; i < n; i++)
                        {
                            var a = v[i]; var c = v[(i + 1) % v.Count];
                            cizgiler.Add(new Cizgi(a.X, a.Y, c.X, c.Y, cizgi && kapali));
                            if (doseme) k.DosemeCizgileri.Add(cizgiler[^1]);
                        }
                        if (cizgi && kapali && v.Count >= 4) k.Sinirlar.Add(v);
                        if (doseme && v.Count >= 2) k.Dosemeler.Add(kapali ? v.Append(v[0]).ToList() : v);
                        break;
                    }
                    case LwPolyline p when yazi && p.Vertices.Count is 3 or 4:
                    {
                        var v = p.Vertices.Select(q => (q.Location.X, q.Location.Y)).ToList();
                        if (v.Count == 4 && Math.Abs(v[0].X - v[3].X) < 1e-6 && Math.Abs(v[0].Y - v[3].Y) < 1e-6) v.RemoveAt(3);
                        if (v.Count == 3) ucgenler.Add(v);
                        break;
                    }
                    case TextEntity t when yazi || kot:
                        Metin(t.Value, t.InsertPoint.X, t.InsertPoint.Y, t.Height, kot);
                        break;
                    case MText m when yazi || kot:
                        Metin(Regex.Replace(m.Value ?? "", @"\\[A-OQ-Za-z][^;\\{}]*;|\\P|[{}]", " "), m.InsertPoint.X, m.InsertPoint.Y, m.Height, kot);
                        break;
                }
            }
            void OlukYazi(string s)
            {
                var m = Regex.Match(s ?? "", @"[hH]\s*=\s*(\d{1,3}(?:[.,]\d+)?)");
                if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, Ic, out var v) && v > 0) k.OlukDerinligi = v / 100;   // cm
            }
            void Metin(string s, double x, double y, double h, bool kot)
            {
                s = (s ?? "").Trim();
                if (kot)
                {
                    var m = rxKot.Match(s);
                    if (m.Success && double.TryParse(m.Groups[2].Value.Replace(',', '.'), NumberStyles.Float, Ic, out var v))
                        kotlar.Add((x, y, m.Groups[1].Value == "-" ? -v : v, Katman(m.Groups[3].Value)));
                }
                else
                {
                    var m = rxEgim.Match(s);
                    if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, Ic, out var v) && v >= 1 && v <= 100)
                        sayilar.Add((x + 0.3 * h * s.Length, y + 0.5 * h, h, v));
                }
            }
            if (k.Sinirlar.Count == 0) return null;

            // plan ve birim
            var p0 = k.Plan;
            p0.Cizgiler.AddRange(cizgiler);
            p0.MinX = cizgiler.Min(c => Math.Min(c.X1, c.X2)); p0.MaxX = cizgiler.Max(c => Math.Max(c.X1, c.X2));
            p0.MinY = cizgiler.Min(c => Math.Min(c.Y1, c.Y2)); p0.MaxY = cizgiler.Max(c => Math.Max(c.Y1, c.Y2));
            double boy = Math.Max(p0.Genislik, p0.Yukseklik);
            p0.BirimMetre = boy < 150 ? 1 : boy < 15000 ? 0.01 : 0.001;
            p0.CerceveY0 = p0.MinY; p0.CerceveY1 = p0.MaxY;

            // eğim okları: sayıya en yakın üçgen; okun ucu eksene paralel tabanın karşısındaki köşe (yoksa yazıdan en uzak köşe)
            foreach (var s in sayilar)
            {
                var u = ucgenler.Select(t => (T: t, D: Math.Sqrt(Math.Pow(t.Average(q => q.X) - s.X, 2) + Math.Pow(t.Average(q => q.Y) - s.Y, 2))))
                                .Where(q => q.D < 5 * s.H).OrderBy(q => q.D).FirstOrDefault();
                if (u.T == null) continue;
                var t = u.T;
                int uc = -1;
                for (int i = 0; i < 3; i++)
                {
                    var a = t[(i + 1) % 3]; var c = t[(i + 2) % 3];
                    if (Math.Abs(a.X - c.X) < 1e-3 || Math.Abs(a.Y - c.Y) < 1e-3) { uc = i; break; }
                }
                if (uc < 0) uc = Enumerable.Range(0, 3).OrderByDescending(i => Math.Pow(t[i].X - s.X, 2) + Math.Pow(t[i].Y - s.Y, 2)).First();
                var ta = t[(uc + 1) % 3]; var tb = t[(uc + 2) % 3];
                double bx = (ta.X + tb.X) / 2, by = (ta.Y + tb.Y) / 2, dx = t[uc].X - bx, dy = t[uc].Y - by, dl = Math.Sqrt(dx * dx + dy * dy);
                if (dl < 1e-9) continue;
                k.Oklar.Add((t.Average(q => q.X), t.Average(q => q.Y), dx / dl, dy / dl, s.V));
            }

            // kotlar: etiketli olan esas; yoksa çatı sınırı içindeki en büyük mahya, dışındaki en küçük döşeme; yine olmazsa büyük / küçük
            double? Etiketli(string anahtar, bool enBuyuk) { var l = kotlar.Where(q => q.Etiket.Contains(anahtar)).Select(q => q.V).ToList(); return l.Count == 0 ? null : enBuyuk ? l.Max() : l.Min(); }
            k.MahyaKotu = Etiketli("MAHYA", true);
            k.DosemeKotu = Etiketli("DOSEME", false);
            // parapet kotu: "PARAPET" yazılı ya da parapet şeridinin (iç ve dış yüz arası) içine yazılmış kot
            k.ParapetKotu = Etiketli("PARAPET", true);
            bool ParapetSeridinde(double x, double y) => k.Parapetler.Count(c => IcindeMi(c, x, y)) % 2 == 1;
            var parKot = kotlar.Where(q => q.Etiket.Length == 0 && ParapetSeridinde(q.X, q.Y)).ToList();
            if (k.ParapetKotu == null && parKot.Count > 0) k.ParapetKotu = parKot.Max(q => q.V);
            foreach (var pc in k.Parapetler)
            {
                var ic = kotlar.Where(q => (q.Etiket.Length == 0 || q.Etiket.Contains("PARAPET")) && IcindeMi(pc, q.X, q.Y)).ToList();
                k.ParapetKotlari.Add(ic.Count > 0 ? (ic[0].V, ic[0].X, ic[0].Y) : null);
            }
            var etiketsiz = kotlar.Where(q => q.Etiket.Length == 0 && !parKot.Contains(q)).ToList();
            bool Icinde((double X, double Y, double V, string E) q) => k.Sinirlar.Any(c => IcindeMi(c, q.X, q.Y));
            if (k.MahyaKotu == null && etiketsiz.Count > 0)
            {
                var ic = etiketsiz.Where(Icinde).ToList();
                k.MahyaKotu = (ic.Count > 0 ? ic : etiketsiz).Max(q => q.V);
            }
            if (k.DosemeKotu == null && etiketsiz.Count > 0)
            {
                var dis = etiketsiz.Where(q => !Icinde(q) && (k.MahyaKotu == null || q.V < k.MahyaKotu - 1e-6)).ToList();
                if (dis.Count == 0) dis = etiketsiz.Where(q => k.MahyaKotu == null || q.V < k.MahyaKotu - 1e-6).ToList();
                if (dis.Count > 0) k.DosemeKotu = dis.Min(q => q.V);
            }
            if (k.MahyaKotu != null && k.DosemeKotu != null && k.MahyaKotu <= k.DosemeKotu) { k.Notlar.Add("Mahya kotu döşeme kotundan büyük değil; kotlar kullanılmadı."); k.MahyaKotu = k.DosemeKotu = null; }
            return k;
        }

        /// <summary>Okların en sık eğimi (%).</summary>
        public double? Egim(out string kaynak)
        {
            kaynak = null;
            if (Oklar.Count == 0) return null;
            var en = Oklar.GroupBy(o => Math.Round(o.Egim, 2)).OrderByDescending(x => x.Count()).ThenBy(x => x.Key).First();
            kaynak = $"çatı planındaki eğim okları (%{en.Key:0.##}, {en.Count()}/{Oklar.Count} yüzey)";
            return en.Key;
        }

        internal static bool IcindeMi(List<(double X, double Y)> c, double x, double y)
        {
            bool ic = false;
            for (int i = 0, j = c.Count - 1; i < c.Count; j = i++)
                if ((c[i].Y > y) != (c[j].Y > y) && x < (c[j].X - c[i].X) * (y - c[i].Y) / (c[j].Y - c[i].Y) + c[i].X) ic = !ic;
            return ic;
        }
    }
}
