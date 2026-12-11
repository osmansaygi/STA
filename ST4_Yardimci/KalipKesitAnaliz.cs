using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Polygonize;

namespace ST4Yardimci
{
    /// <summary>
    /// KALIPKESIT çekirdeği (AutoCAD'den bağımsız): kalıp planındaki çizgi ve yazılardan, verilen hat boyunca
    /// kesilen kolon, perde, kiriş ve döşeme dilimlerini çıkarır. Birim cm; kotlar mutlak (cm).
    /// Kaynak: Plan ID kalıp planı katmanları — KIRIS (kenar çizgileri), KOLON/PERDE/KALIP BOSLUK/MERDIVEN/KAT SINIRI
    /// (kapalı çoklu çizgi), KIRIS/KOLON/PERDE/DOSEME ISMI ve KOT YAZI (üst/alt kot takımı).
    /// </summary>
    internal static class KalipKesitAnaliz
    {
        internal struct Nokta
        {
            public double X, Y;
            public Nokta(double x, double y) { X = x; Y = y; }
        }

        internal sealed class Parca
        {
            public Nokta A, B;
            public Parca(double x1, double y1, double x2, double y2) { A = new Nokta(x1, y1); B = new Nokta(x2, y2); }
        }

        /// <summary>Yazı: ekleme noktası (X,Y), görünür merkez (Cx,Cy), dönüş (rad), yükseklik.</summary>
        internal sealed class Yazi
        {
            public string Metin;
            public double X, Y, Cx, Cy, Rot, H;
        }

        internal sealed class Girdi
        {
            public readonly List<Parca> Kiris = new List<Parca>();
            public readonly List<List<Nokta>> Kolon = new List<List<Nokta>>();
            public readonly List<List<Nokta>> Perde = new List<List<Nokta>>();
            public readonly List<List<Nokta>> Bosluk = new List<List<Nokta>>();
            public readonly List<List<Nokta>> Merdiven = new List<List<Nokta>>();
            public readonly List<List<Nokta>> KatSiniri = new List<List<Nokta>>();
            public readonly List<Yazi> KirisIsmi = new List<Yazi>();
            public readonly List<Yazi> KolonIsmi = new List<Yazi>();
            public readonly List<Yazi> PerdeIsmi = new List<Yazi>();
            public readonly List<Yazi> DosemeIsmi = new List<Yazi>();
            public readonly List<Yazi> KotYazi = new List<Yazi>();
        }

        internal enum Tur { Kolon, Perde, Kiris, Doseme }

        internal sealed class Dilim
        {
            public Tur Tur;
            public double A0, A1, Z0, Z1;
            public string Etiket;
            /// <summary>Kolon/perde: hangi poligon (aynı elemanın parçalarını birleştirmek için).</summary>
            public int Kaynak = -1;
            public override string ToString() =>
                string.Format(CultureInfo.InvariantCulture, "{0} a={1:0.#}..{2:0.#} z={3:0.#}..{4:0.#} {5}", Tur, A0, A1, Z0, Z1, Etiket);
        }

        internal sealed class Sonuc
        {
            public readonly List<Dilim> Dilimler = new List<Dilim>();
            public double Uzunluk;
            public double KatKotuCm;
            public bool KatKotuBulundu;
            public readonly List<string> Uyarilar = new List<string>();
        }

        private sealed class KotTakimi
        {
            public double X, Y, Rot, Ust, Alt;
        }

        private sealed class Kesisim
        {
            public double T;
            public int Kiris = -1;   // KIRIS parça indeksi, değilse -1
        }

        private enum Sinif { Dis, Bos, Kolon, Perde, Beton }

        private const double MaxKirisEnCm = 150.0;
        private const double KolonUstuKesitDerinligiCm = 400.0;
        private static readonly Regex RxKirisBh = new Regex(@"\(\s*(\d+(?:[.,]\d+)?)\s*/\s*(\d+(?:[.,]\d+)?)", RegexOptions.Compiled);
        private static readonly Regex RxDosemeD = new Regex(@"\b[dDhH]\s*=\s*(\d+(?:[.,]\d+)?)", RegexOptions.Compiled);
        private static readonly Regex RxSayi = new Regex(@"[-+]?\d+(?:[.,]\d+)?", RegexOptions.Compiled);

        internal static Sonuc Hesapla(Girdi g, Nokta a, Nokta b, double varsayilanKatKotuCm)
        {
            var sonuc = new Sonuc();
            double L = Dist(a, b);
            sonuc.Uzunluk = L;
            if (L < 1.0) { sonuc.Uyarilar.Add("Kesit hattı çok kısa."); return sonuc; }
            double ux = (b.X - a.X) / L, uy = (b.Y - a.Y) / L;

            g = Bolgeyle(g, a, b);

            var kotlar = KotTakimlari(g.KotYazi);
            var yatayKot = kotlar.Where(k => Paralel(k.Rot, 0.0, 0.05)).Select(k => Math.Round(k.Ust)).ToList();
            if (yatayKot.Count > 0)
            {
                sonuc.KatKotuCm = yatayKot.GroupBy(v => v).OrderByDescending(x => x.Count()).ThenByDescending(x => x.Key).First().Key;
                sonuc.KatKotuBulundu = true;
            }
            else
            {
                sonuc.KatKotuCm = varsayilanKatKotuCm;
            }
            double katKotu = sonuc.KatKotuCm;

            // 1) Hat üzerindeki tüm kesişimler
            var hits = new List<Kesisim> { new Kesisim { T = 0 }, new Kesisim { T = L } };
            for (int i = 0; i < g.Kiris.Count; i++)
                if (SegKes(a, b, g.Kiris[i].A, g.Kiris[i].B, out double t)) hits.Add(new Kesisim { T = t * L, Kiris = i });
            foreach (var liste in new[] { g.Kolon, g.Perde, g.Bosluk, g.Merdiven, g.KatSiniri })
                foreach (var poly in liste)
                    for (int i = 0; i < poly.Count; i++)
                        if (SegKes(a, b, poly[i], poly[(i + 1) % poly.Count], out double t)) hits.Add(new Kesisim { T = t * L });
            hits.Sort((p, q) => p.T.CompareTo(q.T));
            var ts = new List<double>();
            foreach (var h in hits)
                if (ts.Count == 0 || h.T - ts[ts.Count - 1] > 0.05) ts.Add(Math.Max(0, Math.Min(L, h.T)));

            // 2) Alt aralıkları sınıflandır
            var araliklar = new List<(double t0, double t1, Sinif s, int idx)>();
            for (int i = 0; i + 1 < ts.Count; i++)
            {
                double t0 = ts[i], t1 = ts[i + 1];
                if (t1 - t0 < 0.1) continue;
                double tm = (t0 + t1) * 0.5;
                var m = new Nokta(a.X + ux * tm, a.Y + uy * tm);
                Sinif s; int idx = -1;
                if ((idx = IcindeIndeks(g.Kolon, m)) >= 0) s = Sinif.Kolon;
                else if ((idx = IcindeIndeks(g.Perde, m)) >= 0) s = Sinif.Perde;
                else if (IcindeIndeks(g.Bosluk, m) >= 0 || IcindeIndeks(g.Merdiven, m) >= 0) s = Sinif.Bos;
                else if (g.KatSiniri.Count > 0 && IcindeIndeks(g.KatSiniri, m) < 0) s = Sinif.Dis;
                else s = Sinif.Beton;
                araliklar.Add((t0, t1, s, idx));
            }
            if (g.KatSiniri.Count == 0)
            {
                // Kat sınırı yoksa beton yalnız ilk ve son taşıyıcı eleman arasında sayılır.
                double ilk = double.MaxValue, son = double.MinValue;
                foreach (var h in hits.Where(x => x.Kiris >= 0)) { ilk = Math.Min(ilk, h.T); son = Math.Max(son, h.T); }
                foreach (var r in araliklar.Where(x => x.s == Sinif.Kolon || x.s == Sinif.Perde)) { ilk = Math.Min(ilk, r.t0); son = Math.Max(son, r.t1); }
                for (int i = 0; i < araliklar.Count; i++)
                {
                    var r = araliklar[i];
                    if (r.s == Sinif.Beton && (r.t1 <= ilk + 0.05 || r.t0 >= son - 0.05))
                        araliklar[i] = (r.t0, r.t1, Sinif.Dis, -1);
                }
                sonuc.Uyarilar.Add("KAT SINIRI (BEYKENT) bulunamadı; döşeme ilk ve son kiriş/kolon arasında kabul edildi.");
            }

            // 3) Beton aralıkları: kiriş mi döşeme mi
            List<Polygon> yuzler = null;
            int etiketsizKiris = 0, etiketsizDoseme = 0;
            foreach (var r in araliklar)
            {
                if (r.s == Sinif.Kolon || r.s == Sinif.Perde)
                {
                    var poly = r.s == Sinif.Kolon ? g.Kolon[r.idx] : g.Perde[r.idx];
                    var d = new Dilim
                    {
                        Tur = r.s == Sinif.Kolon ? Tur.Kolon : Tur.Perde,
                        A0 = r.t0, A1 = r.t1,
                        Z1 = katKotu, Z0 = katKotu - KolonUstuKesitDerinligiCm,
                        Kaynak = (r.s == Sinif.Kolon ? 0 : 100000) + r.idx,
                        Etiket = r.s == Sinif.Kolon ? KolonEtiketi(g, poly) : PerdeEtiketi(g, poly)
                    };
                    EkleBirlestir(sonuc.Dilimler, d);
                    continue;
                }
                if (r.s != Sinif.Beton) continue;

                double tm = (r.t0 + r.t1) * 0.5;
                var mid = new Nokta(a.X + ux * tm, a.Y + uy * tm);
                if (KirisMi(g, kotlar, hits, r.t0, r.t1, a, ux, uy, katKotu, out Dilim kd, ref etiketsizKiris))
                {
                    EkleBirlestir(sonuc.Dilimler, kd);
                    continue;
                }
                if (BoyunaKirisMi(g, kotlar, mid, ux, uy, r.t0, r.t1, katKotu, out Dilim bd))
                {
                    EkleBirlestir(sonuc.Dilimler, bd);
                    continue;
                }

                // Döşeme: aralığın bulunduğu panel (kiriş/kolon/boşluk/kat sınırı çizgilerinin oluşturduğu yüz)
                if (yuzler == null) yuzler = Yuzler(g);
                Polygon yuz = YuzBul(yuzler, mid);
                Yazi dEt = null;
                double dist = double.MaxValue;
                var pa = new Nokta(a.X + ux * r.t0, a.Y + uy * r.t0);
                var pb = new Nokta(a.X + ux * r.t1, a.Y + uy * r.t1);
                foreach (var y in g.DosemeIsmi)
                {
                    if (!RxDosemeD.IsMatch(y.Metin ?? "")) continue;
                    if (yuz != null && !yuz.Contains(new Point(y.X, y.Y))) continue;
                    double dd = SegNoktaUzaklik(pa, pb, new Nokta(y.Cx, y.Cy));
                    if (dd < dist) { dist = dd; dEt = y; }
                }
                if (dEt == null)
                {
                    foreach (var y in g.DosemeIsmi)
                    {
                        if (!RxDosemeD.IsMatch(y.Metin ?? "")) continue;
                        double dd = SegNoktaUzaklik(pa, pb, new Nokta(y.Cx, y.Cy));
                        if (dd < dist && dd < 600) { dist = dd; dEt = y; }
                    }
                    if (r.t1 - r.t0 > 20) etiketsizDoseme++;
                }
                double kal = 15.0;
                string dAd = null;
                if (dEt != null)
                {
                    var mm = RxDosemeD.Match(dEt.Metin);
                    kal = Sayi(mm.Groups[1].Value, 15.0);
                    dAd = dEt.Metin.Trim();
                }
                double ust = katKotu;
                if (yuz != null)
                {
                    var kk = kotlar.Where(k => Paralel(k.Rot, 0.0, 0.05) && yuz.Contains(new Point(k.X, k.Y)))
                        .OrderBy(k => Dist(new Nokta(k.X, k.Y), mid)).FirstOrDefault();
                    if (kk != null) ust = kk.Ust;
                }
                EkleBirlestir(sonuc.Dilimler, new Dilim { Tur = Tur.Doseme, A0 = r.t0, A1 = r.t1, Z1 = ust, Z0 = ust - kal, Etiket = dAd });
            }
            if (etiketsizKiris > 0) sonuc.Uyarilar.Add(etiketsizKiris + " kiriş için uygun KIRIS ISMI bulunamadı; yükseklik en yakın kirişten alındı.");
            if (etiketsizDoseme > 0) sonuc.Uyarilar.Add(etiketsizDoseme + " döşeme parçasında DOSEME ISMI paneli içinde bulunamadı; en yakın döşeme yazısı kullanıldı.");
            return sonuc;
        }

        // ---------------------------------------------------------------- kiriş

        private static bool KirisMi(Girdi g, List<KotTakimi> kotlar, List<Kesisim> hits, double t0, double t1, Nokta a, double ux, double uy,
            double katKotu, out Dilim dilim, ref int etiketsiz)
        {
            dilim = null;
            var k0 = hits.Where(h => h.Kiris >= 0 && Math.Abs(h.T - t0) < 0.06).Select(h => g.Kiris[h.Kiris]).ToList();
            var k1 = hits.Where(h => h.Kiris >= 0 && Math.Abs(h.T - t1) < 0.06).Select(h => g.Kiris[h.Kiris]).ToList();
            if (k0.Count == 0 && k1.Count == 0) return false;

            double w = -1, dx = 0, dy = 0;
            bool ikiYan = false;
            foreach (var p in k0)
            {
                Yon(p, out double px, out double py);
                foreach (var q in k1)
                {
                    Yon(q, out double qx, out double qy);
                    if (Math.Abs(px * qy - py * qx) > 0.05) continue;
                    double ww = Math.Abs(px * (q.A.Y - p.A.Y) - py * (q.A.X - p.A.X));
                    if (ww > 0.5 && (w < 0 || ww < w)) { w = ww; dx = px; dy = py; ikiYan = true; }
                }
            }
            if (w < 0)
            {
                var p = (k0.Count > 0 ? k0 : k1)[0];
                Yon(p, out dx, out dy);
                w = (t1 - t0) * Math.Abs(ux * dy - uy * dx);
            }
            if (w > MaxKirisEnCm || w < 5) return false;

            double tm = (t0 + t1) * 0.5;
            var c = new Nokta(a.X + ux * tm, a.Y + uy * tm);
            Yazi et = KirisEtiketiBul(g, c, dx, dy, w, true, out double kb, out double kh);
            if (et == null)
            {
                if (!ikiYan || w > 80) return false;
                et = KirisEtiketiBul(g, c, dx, dy, w, false, out kb, out kh);
                etiketsiz++;
                if (et == null) kh = 50;
            }
            double ust = KirisUstKotu(kotlar, c, dx, dy, w, katKotu);
            dilim = new Dilim { Tur = Tur.Kiris, A0 = t0, A1 = t1, Z1 = ust, Z0 = ust - kh, Etiket = et?.Metin?.Trim() };
            return true;
        }

        /// <summary>Hat bir kirişin içinden boyuna geçiyorsa (iki yanında hatta paralel kiriş kenarı) kiriş sayılır.</summary>
        private static bool BoyunaKirisMi(Girdi g, List<KotTakimi> kotlar, Nokta m, double ux, double uy, double t0, double t1, double katKotu, out Dilim dilim)
        {
            dilim = null;
            double nx = -uy, ny = ux;
            double dPos = double.MaxValue, dNeg = double.MaxValue;
            foreach (var p in g.Kiris)
            {
                Yon(p, out double px, out double py);
                if (Math.Abs(px * uy - py * ux) > 0.05) continue;
                double sa = (p.A.X - m.X) * ux + (p.A.Y - m.Y) * uy;
                double sb = (p.B.X - m.X) * ux + (p.B.Y - m.Y) * uy;
                if (Math.Min(sa, sb) > 0.5 || Math.Max(sa, sb) < -0.5) continue;
                double s = (p.A.X - m.X) * nx + (p.A.Y - m.Y) * ny;
                if (s > 0.2) dPos = Math.Min(dPos, s);
                else if (s < -0.2) dNeg = Math.Min(dNeg, -s);
            }
            if (dPos == double.MaxValue || dNeg == double.MaxValue) return false;
            double w = dPos + dNeg;
            if (w > MaxKirisEnCm) return false;
            var c = new Nokta(m.X + nx * (dPos - dNeg) * 0.5, m.Y + ny * (dPos - dNeg) * 0.5);
            Yazi et = KirisEtiketiBul(g, c, ux, uy, w, true, out double kb, out double kh);
            if (et == null) return false;
            double ust = KirisUstKotu(kotlar, c, ux, uy, w, katKotu);
            dilim = new Dilim { Tur = Tur.Kiris, A0 = t0, A1 = t1, Z1 = ust, Z0 = ust - kh, Etiket = et.Metin.Trim() };
            return true;
        }

        /// <summary>
        /// Kiriş adı: yazı kirişe paralel, eksene yakın ve kirişin mesnetleri (kolon/perde/boşluk/dik kiriş kenarı) arasında.
        /// <paramref name="enEslessin"/> true ise etiket eni çizilen ene uymalı.
        /// </summary>
        private static Yazi KirisEtiketiBul(Girdi g, Nokta c, double dx, double dy, double w, bool enEslessin, out double kb, out double kh)
        {
            kb = 0; kh = 0;
            double tPos = 1500, tNeg = -1500;
            void Siniri(Nokta p, Nokta q)
            {
                if (!DogruSegKes(c, dx, dy, p, q, out double s)) return;
                if (s > w * 0.5 + 1 && s < tPos) tPos = s;
                if (s < -(w * 0.5 + 1) && s > tNeg) tNeg = s;
            }
            foreach (var liste in new[] { g.Kolon, g.Perde, g.Bosluk })
                foreach (var poly in liste)
                    for (int i = 0; i < poly.Count; i++) Siniri(poly[i], poly[(i + 1) % poly.Count]);
            foreach (var p in g.Kiris)
            {
                Yon(p, out double px, out double py);
                if (Math.Abs(px * dy - py * dx) < 0.5) continue;
                Siniri(p.A, p.B);
            }

            Yazi best = null;
            double bestSkor = double.MaxValue;
            foreach (var y in g.KirisIsmi)
            {
                var m = RxKirisBh.Match(y.Metin ?? "");
                if (!m.Success) continue;
                if (!Paralel(y.Rot, Math.Atan2(dy, dx), 0.09)) continue;
                double b = Sayi(m.Groups[1].Value, 0), h = Sayi(m.Groups[2].Value, 0);
                if (h <= 0) continue;
                double rx = y.Cx - c.X, ry = y.Cy - c.Y;
                double along = rx * dx + ry * dy;
                double perp = Math.Abs(rx * dy - ry * dx);
                bool enUyar = Math.Abs(b - w) <= Math.Max(3.0, 0.1 * w);
                double skor;
                if (enEslessin)
                {
                    if (!enUyar) continue;
                    if (perp > w * 0.5 + 25) continue;
                    if (along < tNeg - 10 || along > tPos + 10) continue;
                    skor = perp * 10 + Math.Abs(along);
                }
                else
                {
                    if (perp > w * 0.5 + 60 && Math.Sqrt(rx * rx + ry * ry) > 1500) continue;
                    skor = perp * 10 + Math.Abs(along) + (enUyar ? 0 : 500);
                }
                if (skor < bestSkor) { bestSkor = skor; best = y; kb = b; kh = h; }
            }
            return best;
        }

        /// <summary>Kot farklı kiriş: Plan ID kiriş şeridine dönük üst/alt kot takımı koyar.</summary>
        private static double KirisUstKotu(List<KotTakimi> kotlar, Nokta c, double dx, double dy, double w, double katKotu)
        {
            KotTakimi best = null;
            double bestAl = double.MaxValue;
            foreach (var k in kotlar)
            {
                if (!Paralel(k.Rot, Math.Atan2(dy, dx), 0.09)) continue;
                double rx = k.X - c.X, ry = k.Y - c.Y;
                double perp = Math.Abs(rx * dy - ry * dx);
                double along = Math.Abs(rx * dx + ry * dy);
                if (perp > w * 0.5 + 15 || along > 800) continue;
                if (along < bestAl) { bestAl = along; best = k; }
            }
            return best != null ? best.Ust : katKotu;
        }

        // ---------------------------------------------------------------- kolon / perde

        private static string KolonEtiketi(Girdi g, List<Nokta> poly)
        {
            Yazi ad = null;
            double best = 60;
            foreach (var y in g.KolonIsmi)
            {
                string s = (y.Metin ?? "").Trim();
                if (s.Length == 0 || s.StartsWith("(", StringComparison.Ordinal) || s.StartsWith("R=", StringComparison.OrdinalIgnoreCase)) continue;
                double d = PolyUzaklik(poly, new Nokta(y.Cx, y.Cy));
                if (d < best) { best = d; ad = y; }
            }
            if (ad == null) return null;
            Yazi olcu = null;
            double bo = 40;
            foreach (var y in g.KolonIsmi)
            {
                string s = (y.Metin ?? "").Trim();
                if (!(s.StartsWith("(", StringComparison.Ordinal) || s.StartsWith("R=", StringComparison.OrdinalIgnoreCase))) continue;
                double d = Dist(new Nokta(y.Cx, y.Cy), new Nokta(ad.Cx, ad.Cy));
                if (d < bo) { bo = d; olcu = y; }
            }
            return olcu != null ? ad.Metin.Trim() + " " + olcu.Metin.Trim() : ad.Metin.Trim();
        }

        private static string PerdeEtiketi(Girdi g, List<Nokta> poly)
        {
            Yazi ad = null;
            double best = 80;
            foreach (var y in g.PerdeIsmi)
            {
                double d = PolyUzaklik(poly, new Nokta(y.Cx, y.Cy));
                if (d < best) { best = d; ad = y; }
            }
            return ad?.Metin?.Trim();
        }

        // ---------------------------------------------------------------- yardımcılar

        private static void EkleBirlestir(List<Dilim> liste, Dilim d)
        {
            if (liste.Count > 0)
            {
                var o = liste[liste.Count - 1];
                bool ayni = o.Tur == d.Tur && Math.Abs(o.A1 - d.A0) < 0.2 && Math.Abs(o.Z0 - d.Z0) < 0.5 && Math.Abs(o.Z1 - d.Z1) < 0.5
                    && string.Equals(o.Etiket, d.Etiket, StringComparison.Ordinal) && o.Kaynak == d.Kaynak;
                if (ayni) { o.A1 = d.A1; return; }
            }
            liste.Add(d);
        }

        /// <summary>Hattın geçtiği kat sınırı (yoksa hattın çevresi) dışındaki çizimi eler — aynı DWG'deki diğer planlar karışmasın.</summary>
        private static Girdi Bolgeyle(Girdi g, Nokta a, Nokta b)
        {
            double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y);
            var katlar = g.KatSiniri.Where(p => HatPoligonaDeger(p, a, b)).ToList();
            double bx0, bx1, by0, by1;
            if (katlar.Count > 0)
            {
                bx0 = katlar.Min(p => p.Min(q => q.X)) - 200; bx1 = katlar.Max(p => p.Max(q => q.X)) + 200;
                by0 = katlar.Min(p => p.Min(q => q.Y)) - 200; by1 = katlar.Max(p => p.Max(q => q.Y)) + 200;
                bx0 = Math.Min(bx0, x0); bx1 = Math.Max(bx1, x1); by0 = Math.Min(by0, y0); by1 = Math.Max(by1, y1);
            }
            else
            {
                bx0 = x0 - 1500; bx1 = x1 + 1500; by0 = y0 - 1500; by1 = y1 + 1500;
            }
            bool Ic(double x, double y) => x >= bx0 && x <= bx1 && y >= by0 && y <= by1;
            bool PIc(List<Nokta> p) => p.Any(q => Ic(q.X, q.Y));
            var r = new Girdi();
            r.Kiris.AddRange(g.Kiris.Where(p => Ic(p.A.X, p.A.Y) || Ic(p.B.X, p.B.Y)));
            r.Kolon.AddRange(g.Kolon.Where(PIc));
            r.Perde.AddRange(g.Perde.Where(PIc));
            r.Bosluk.AddRange(g.Bosluk.Where(PIc));
            r.Merdiven.AddRange(g.Merdiven.Where(PIc));
            r.KatSiniri.AddRange(katlar);
            r.KirisIsmi.AddRange(g.KirisIsmi.Where(y => Ic(y.X, y.Y)));
            r.KolonIsmi.AddRange(g.KolonIsmi.Where(y => Ic(y.X, y.Y)));
            r.PerdeIsmi.AddRange(g.PerdeIsmi.Where(y => Ic(y.X, y.Y)));
            r.DosemeIsmi.AddRange(g.DosemeIsmi.Where(y => Ic(y.X, y.Y)));
            r.KotYazi.AddRange(g.KotYazi.Where(y => Ic(y.X, y.Y)));
            return r;
        }

        private static bool HatPoligonaDeger(List<Nokta> p, Nokta a, Nokta b)
        {
            if (Icinde(p, a) || Icinde(p, b)) return true;
            for (int i = 0; i < p.Count; i++)
                if (SegKes(a, b, p[i], p[(i + 1) % p.Count], out _)) return true;
            return false;
        }

        /// <summary>Üst/alt kot takımı: aynı dönüşte, yerel eksende alt yazı üstekinin ~10 birim altında.</summary>
        private static List<KotTakimi> KotTakimlari(List<Yazi> yazilar)
        {
            var list = new List<KotTakimi>();
            var degerli = yazilar.Select(y => (y, v: KotDegeri(y.Metin))).Where(x => x.v.HasValue).ToList();
            var kullanildi = new HashSet<int>();
            for (int i = 0; i < degerli.Count; i++)
            {
                if (kullanildi.Contains(i)) continue;
                var u = degerli[i].y;
                double c = Math.Cos(u.Rot), s = Math.Sin(u.Rot);
                int bestJ = -1;
                double bestE = double.MaxValue;
                for (int j = 0; j < degerli.Count; j++)
                {
                    if (j == i || kullanildi.Contains(j)) continue;
                    var al = degerli[j].y;
                    if (!Paralel(al.Rot, u.Rot, 0.03) || Math.Abs(Math.Cos(al.Rot - u.Rot) - 1) > 0.01) continue;
                    double rx = al.X - u.X, ry = al.Y - u.Y;
                    double lx = rx * c + ry * s, ly = -rx * s + ry * c;
                    if (Math.Abs(lx) > 3 || ly > -(u.H * 0.6) || ly < -(u.H * 2.5)) continue;
                    double e = Math.Abs(lx) + Math.Abs(ly + u.H * 1.25);
                    if (e < bestE) { bestE = e; bestJ = j; }
                }
                if (bestJ < 0) continue;
                kullanildi.Add(i); kullanildi.Add(bestJ);
                list.Add(new KotTakimi { X = u.X, Y = u.Y, Rot = u.Rot, Ust = degerli[i].v.Value * 100.0, Alt = degerli[bestJ].v.Value * 100.0 });
            }
            return list;
        }

        internal static double? KotDegeri(string metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return null;
            string s = metin.Replace("%%p", "").Replace("%%P", "").Replace("±", "").Trim();
            var m = RxSayi.Match(s);
            if (!m.Success || m.Index > 2) return null;
            return Sayi(m.Value, double.NaN) is double d && !double.IsNaN(d) ? d : (double?)null;
        }

        private static List<Polygon> Yuzler(Girdi g)
        {
            var gf = new GeometryFactory();
            var lines = new List<Geometry>();
            foreach (var p in g.Kiris)
                if (Dist(p.A, p.B) > 0.01)
                    lines.Add(gf.CreateLineString(new[] { new Coordinate(p.A.X, p.A.Y), new Coordinate(p.B.X, p.B.Y) }));
            foreach (var liste in new[] { g.Kolon, g.Perde, g.Bosluk, g.Merdiven, g.KatSiniri })
                foreach (var poly in liste)
                {
                    if (poly.Count < 3) continue;
                    var cs = poly.Select(q => new Coordinate(q.X, q.Y)).ToList();
                    cs.Add(new Coordinate(poly[0].X, poly[0].Y));
                    lines.Add(gf.CreateLineString(cs.ToArray()));
                }
            var res = new List<Polygon>();
            if (lines.Count == 0) return res;
            try
            {
                var noded = gf.BuildGeometry(lines).Union();
                var pz = new Polygonizer();
                pz.Add(noded);
                foreach (var geom in pz.GetPolygons())
                    if (geom is Polygon pg && pg.Area > 1.0) res.Add(pg);
            }
            catch
            {
                // Düğümleme başarısızsa döşeme yazısı en yakın komşudan alınır.
            }
            return res;
        }

        private static Polygon YuzBul(List<Polygon> yuzler, Nokta m)
        {
            var pt = new Point(m.X, m.Y);
            Polygon best = null;
            foreach (var y in yuzler)
                if ((best == null || y.Area < best.Area) && y.Contains(pt)) best = y;
            return best;
        }

        private static double Sayi(string s, double varsayilan)
        {
            if (string.IsNullOrEmpty(s)) return varsayilan;
            return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : varsayilan;
        }

        private static void Yon(Parca p, out double dx, out double dy)
        {
            double l = Dist(p.A, p.B);
            if (l < 1e-9) { dx = 1; dy = 0; return; }
            dx = (p.B.X - p.A.X) / l; dy = (p.B.Y - p.A.Y) / l;
        }

        /// <summary>İki doğrultu (rad) π modunda paralel mi.</summary>
        private static bool Paralel(double r1, double r2, double tolRad) => Math.Abs(Math.Sin(r1 - r2)) < Math.Sin(tolRad);

        private static double Dist(Nokta p, Nokta q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y));

        /// <summary>a–b ile p–q kesişimi; t ∈ [0,1] a–b üzerindeki konum. Paralel/çakışık parçalar sayılmaz.</summary>
        private static bool SegKes(Nokta a, Nokta b, Nokta p, Nokta q, out double t)
        {
            t = 0;
            double rx = b.X - a.X, ry = b.Y - a.Y, sx = q.X - p.X, sy = q.Y - p.Y;
            double den = rx * sy - ry * sx;
            double rl = Math.Sqrt(rx * rx + ry * ry), sl = Math.Sqrt(sx * sx + sy * sy);
            if (rl < 1e-9 || sl < 1e-9 || Math.Abs(den) < 1e-9 * rl * sl) return false;
            double wx = p.X - a.X, wy = p.Y - a.Y;
            t = (wx * sy - wy * sx) / den;
            double v = (wx * ry - wy * rx) / den;
            const double e = 1e-7;
            return t >= -e && t <= 1 + e && v >= -e && v <= 1 + e;
        }

        /// <summary>c + s·(dx,dy) doğrusunun p–q ile kesişimi.</summary>
        private static bool DogruSegKes(Nokta c, double dx, double dy, Nokta p, Nokta q, out double s)
        {
            s = 0;
            double sx = q.X - p.X, sy = q.Y - p.Y;
            double den = dx * sy - dy * sx;
            if (Math.Abs(den) < 1e-9) return false;
            double wx = p.X - c.X, wy = p.Y - c.Y;
            s = (wx * sy - wy * sx) / den;
            double v = (wx * dy - wy * dx) / den;
            return v >= -1e-7 && v <= 1 + 1e-7;
        }

        private static bool Icinde(List<Nokta> p, Nokta m)
        {
            bool ic = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            {
                if ((p[i].Y > m.Y) != (p[j].Y > m.Y) &&
                    m.X < (p[j].X - p[i].X) * (m.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X)
                    ic = !ic;
            }
            return ic;
        }

        private static int IcindeIndeks(List<List<Nokta>> polys, Nokta m)
        {
            for (int i = 0; i < polys.Count; i++)
                if (polys[i].Count >= 3 && Icinde(polys[i], m)) return i;
            return -1;
        }

        private static double SegNoktaUzaklik(Nokta a, Nokta b, Nokta p)
        {
            double vx = b.X - a.X, vy = b.Y - a.Y;
            double l2 = vx * vx + vy * vy;
            double t = l2 < 1e-12 ? 0 : ((p.X - a.X) * vx + (p.Y - a.Y) * vy) / l2;
            t = Math.Max(0, Math.Min(1, t));
            return Dist(p, new Nokta(a.X + vx * t, a.Y + vy * t));
        }

        private static double PolyUzaklik(List<Nokta> poly, Nokta p)
        {
            if (poly.Count >= 3 && Icinde(poly, p)) return 0;
            double d = double.MaxValue;
            for (int i = 0; i < poly.Count; i++) d = Math.Min(d, SegNoktaUzaklik(poly[i], poly[(i + 1) % poly.Count], p));
            return d;
        }
    }
}
