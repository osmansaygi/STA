using CelikCati;

namespace CelikPrefabrik
{
    /// <summary>Markizin bir taşıyıcı elemanı: yerel s (duvar boyunca, çatı yerel), d (çelik dış yüzünden dışarı +), z (duvar üst kotundan yukarı), mm.</summary>
    public sealed record MarkizEleman(string Kod, string Ad, CKesit K, int Adet, double S0, double D0, double Z0, double S1, double D1, double Z1, bool Cati);

    /// <summary>
    /// Mimari çatı planından okunan dikmesiz markiz. Alt çerçeve: konsollar (markiz hizasındaki makasların alt başlığına sırt sırta, geri uzantılı),
    /// ön kiriş, yan kirişler, duvar kirişi, tavan aşıkları. Çatı: ana çatıyla aynı eğimde kırma — mahya duvara dik, ön kırım mertekleri köşelerden,
    /// dere mertekleri ana çatı üstünde (dere seti), ön mertek, saçağa paralel aşıklar. UKenar: u = 0 / u = A kenarında (Yon −1 / +1).
    /// </summary>
    public sealed class Markiz
    {
        public bool UKenar; public int Yon; public double S0, S1, Cikma, Geri, Aralik, Ov, Ze, Zr, Dr0, Dr1;
        public List<double> Konsol = new();
        public CKesit K; public int Adet = 2;
        public List<MarkizEleman> Elemanlar = new();
        public double Gen => S1 - S0;
        public double Sm => (S0 + S1) / 2;
        public bool KonsolAltiCift;
    }

    public sealed partial class YapiModel
    {
        public List<Markiz> Markizler = new();

        private void MarkizleriKur()
        {
            if (!G.CatiMimariden || Mim.Markizler.Count == 0) return;
            double A = Aciklik, U = Uzunluk;
            foreach (var mo in Mim.Markizler)
            {
                bool uKenar = mo.Yatay != AciklikX;
                double orj = uKenar ? (AciklikX ? Cy0 : Cx0) : (AciklikX ? Cx0 : Cy0);
                var mk = new Markiz { UKenar = uKenar, Yon = mo.DisYon, S0 = mo.A0 - orj, S1 = mo.A1 - orj, Cikma = Math.Max(Sacak + 300, mo.Cikma - G.DisPay), Ov = Sacak };
                var uygun = Makaslar.Where(m => !m.Kirim && (uKenar ? Math.Abs(m.P0.V - m.P1.V) < 1 : Math.Abs(m.P0.U - m.P1.U) < 1)
                    && (uKenar ? (mk.Yon < 0 ? Math.Min(m.P0.U, m.P1.U) < 1 : Math.Max(m.P0.U, m.P1.U) > A - 1) : (mk.Yon < 0 ? Math.Min(m.P0.V, m.P1.V) < 1 : Math.Max(m.P0.V, m.P1.V) > U - 1)))
                    .Select(m => (Konum: uKenar ? m.P0.V : m.P0.U, m.Span)).Where(q => q.Konum > mk.S0 + 50 && q.Konum < mk.S1 - 50).OrderBy(q => q.Konum).ToList();
                if (uygun.Count < 2)
                {
                    Uyarilar.Add($"Markiz ({mk.Gen / 1000:0.00} × {mk.Cikma / 1000:0.00} m): hizasında duvara dik en az iki makas yok; konsollar yerleştirilemedi. Markiz ayrıca çözülmelidir (Çelik Markiz programı).");
                    continue;
                }
                mk.Konsol = uygun.Select(q => q.Konum).ToList();
                mk.Geri = Math.Round(Math.Min(1.5 * mk.Cikma, uygun.Min(q => q.Span) / 2) / 50) * 50;
                for (int i = 0; i < mk.Konsol.Count; i++)
                {
                    double sol = i == 0 ? mk.Konsol[0] - mk.S0 : (mk.Konsol[i] - mk.Konsol[i - 1]) / 2;
                    double sag = i == mk.Konsol.Count - 1 ? mk.S1 - mk.Konsol[i] : (mk.Konsol[i + 1] - mk.Konsol[i]) / 2;
                    mk.Aralik = Math.Max(mk.Aralik, sol + sag);
                }
                mk.K = MBaslik;
                double hb = BasDer, w = mk.Gen, L = mk.Cikma, ov = Sacak;
                mk.Ze = hb / 2 + Topuk - Egim * ov;               // saçak (üst başlık ekseni) kotu, duvar üstünden
                mk.Zr = mk.Ze + Egim * w / 2;                     // mahya kotu
                mk.Dr0 = L - w / 2; mk.Dr1 = ov - w / 2;          // mahyanın ön ve arka (dere buluşma) ucu
                Markizler.Add(mk);
                MarkizElemanlari(mk);
            }
        }

        /// <summary>Markiz elemanlarını (kesitler seçildikten sonra yeniden) kurar.</summary>
        internal void MarkizElemanlari(Markiz mk)
        {
            var e = mk.Elemanlar; e.Clear();
            double hb = BasDer, b = mk.K.B, w = mk.Gen, L = mk.Cikma, ov = mk.Ov, S0 = mk.S0, S1 = mk.S1, sm = mk.Sm, z0 = hb / 2, dp = G.DisPay;
            // alt çerçeve
            foreach (double ks in mk.Konsol) e.Add(new("M-KN", "Konsol kirişi (makas alt başlığına sırt sırta)", mk.K, mk.Adet, ks, -mk.Geri, z0, ks, L - b, z0, false));
            e.Add(new("M-ÖK", "Ön kiriş (kutu)", mk.K, 2, S0, L - b / 2, z0, S1, L - b / 2, z0, false));
            e.Add(new("M-YK", "Yan kiriş", mk.K, 1, S0 + b / 2, dp + b, z0, S0 + b / 2, L - b, z0, false));
            e.Add(new("M-YK", "Yan kiriş", mk.K, 1, S1 - b / 2, dp + b, z0, S1 - b / 2, L - b, z0, false));
            e.Add(new("M-DK", "Duvar kirişi (dikmelere vidalı)", mk.K, 1, S0, dp + b / 2, z0, S1, dp + b / 2, z0, false));
            var mesnet = new List<double> { S0 + b, S1 - b }; mesnet.AddRange(mk.Konsol); mesnet = mesnet.OrderBy(q => q).ToList();
            double kg = mk.K.B * mk.Adet / 2;
            for (double d = dp + b + 600; d < L - b - 100; d += 600)
                for (int i = 0; i + 1 < mesnet.Count; i++)
                {
                    double a0 = mesnet[i] + (i == 0 ? 0 : kg), a1 = mesnet[i + 1] - (i + 1 == mesnet.Count - 1 ? 0 : kg);
                    if (a1 - a0 > 150) e.Add(new("M-TA", "Markiz tavan aşığı", TavanK, 1, a0, d, z0, a1, d, z0, false));
                }
            // topuk dikmeleri: kırım ve dere mertekleri ile ön merteğin alt uçları
            foreach (var (s, d) in new[] { (S0 + b / 2, L - b / 2), (S1 - b / 2, L - b / 2), (S0 + b / 2, ov), (S1 - b / 2, ov), (sm, L - b / 2) })
                e.Add(new("M-TD", "Topuk dikmesi", MOrgu, 1, s, d, hb, s, d, mk.Ze - hb / 2, false));
            // çatı
            double ze = mk.Ze, zr = mk.Zr, dr0 = mk.Dr0, dr1 = mk.Dr1;
            e.Add(new("M-MH", "Mahya kirişi", MBaslik, 1, sm, dr0, zr, sm, dr1, zr, true));
            e.Add(new("M-KR", "Kırım merteği", MBaslik, 1, S0, L, ze, sm, dr0, zr, true));
            e.Add(new("M-KR", "Kırım merteği", MBaslik, 1, S1, L, ze, sm, dr0, zr, true));
            e.Add(new("M-DR", "Dere merteği (ana çatı üstünde)", MBaslik, 1, S0, ov, ze, sm, dr1, zr, true));
            e.Add(new("M-DR", "Dere merteği (ana çatı üstünde)", MBaslik, 1, S1, ov, ze, sm, dr1, zr, true));
            if (dr0 < L - 100) e.Add(new("M-OM", "Ön mertek", MBaslik, 1, sm, L, ze, sm, dr0, zr, true));
            double ap = G.AsikAralik * 1000 / Math.Sqrt(1 + Egim * Egim);
            for (double t = AsikK.B / 2 + 20; t < w / 2 - 60; t += ap)
            {
                double z = ze + Egim * t;
                // yan yüzler: saçağa (d doğrultusuna) paralel, kırım merteğinden dere merteğine
                e.Add(new("M-AŞ", "Markiz aşığı", AsikK, 1, S0 + t, L - t, z, S0 + t, ov - t, z, true));
                e.Add(new("M-AŞ", "Markiz aşığı", AsikK, 1, S1 - t, L - t, z, S1 - t, ov - t, z, true));
                // ön yüz: duvara paralel, kırım merteğinden ön merteğe
                if (L - t > dr0 + 50)
                {
                    e.Add(new("M-AŞ", "Markiz aşığı", AsikK, 1, S0 + t, L - t, z, sm, L - t, z, true));
                    e.Add(new("M-AŞ", "Markiz aşığı", AsikK, 1, sm, L - t, z, S1 - t, L - t, z, true));
                }
            }
        }

        /// <summary>Markiz yerel (s, d) → yapı yerel (x, y).</summary>
        public (double X, double Y) MarkizNokta(Markiz mk, double s, double d)
        {
            double dik = mk.Yon < 0 ? -d : (mk.UKenar ? Aciklik : Uzunluk) + d;
            return mk.UKenar ? CatiNokta(dik, s) : CatiNokta(s, dik);
        }
    }

    public sealed partial class PrefabrikHesap
    {
        public double WMarkiz;

        private void MarkizHesap()
        {
            WMarkiz = 0;
            if (Y.Markizler.Count == 0) return;
            var sac = Y.Sac; var v = Vida(); double kos = Kos;
            var s = new ElemanSonuc { Ad = "Markiz (dikmesiz, konsollu)", Anahtar = "Markiz" };
            var adaylar = new List<(int Adet, CKesit K)> { (1, Y.MBaslik), (2, Y.MBaslik) };
            foreach (var ad in new[] { "C140x70x16x1.5", "C140x70x18x2", "C150x80x18x1.5", "C150x80x20x2", "C200x80x16x2" }) { var k = CKesit.Coz(ad); if (k != null) adaylar.Add((2, k)); }
            double gr = GCatiPlan, gt = GTavan, S = Kar;
            double qd = 1.2 * gr + 1.6 * Math.Max(S, Qcati), qt = 1.2 * gt;                                   // kN/m² (plan)
            double qY = Math.Max(0, 1.6 * (Math.Abs(CpEmmeYerel) + 0.5) * Qp - 0.9 * (gr + gt));               // üstten emme + alttan basınç
            double PhiMn(CKesit k, int n, double lb) => n * Dayanim.PhiB * Dayanim.Mnx(k, sac, lb).Mn;
            bool ilk = true;
            foreach (var mk in Y.Markizler.OrderByDescending(m => m.Cikma * m.Cikma * m.Aralik))
            {
                double L = mk.Cikma, w = mk.Gen, ov = mk.Ov, ara = mk.Aralik / 1000, Ar = w * (L - ov) / 1e6, At = w * (L - G.DisPay) / 1e6;
                WMarkiz += gr * Ar + gt * At + 0.3 * S * Ar;
                // ---- konsollar
                double wA = (qd + qt) * ara, wY = qY * ara, wS = (gr + gt + S) * ara;                          // N/mm
                (int Adet, CKesit K) sec = adaylar[^1];
                foreach (var a in adaylar)
                    if (wA * L * L / 2 <= PhiMn(a.K, a.Adet, 600) && wY * L * L / 2 <= PhiMn(a.K, a.Adet, L) && wA * L <= a.Adet * Dayanim.PhiV * Dayanim.Vn(a.K, sac) && wS * Math.Pow(L, 4) / (8 * E * a.Adet * a.K.Ix) <= L / 90) { sec = a; break; }
                mk.K = sec.K; mk.Adet = sec.Adet; Y.MarkizElemanlari(mk);
                if (!ilk) continue; ilk = false;                                                               // çizelgeye en elverişsiz markiz yazılır
                var k = sec.K; int n = sec.Adet;
                s.Kesit = $"konsol {n}×{k.Gorunen}, mertekler {Y.MBaslik.Gorunen}, aşık {Y.AsikK.Gorunen}";
                double Mk = wA * L * L / 2;
                s.Ekle($"M-KN konsol (L = {L:0} mm, yük genişliği {mk.Aralik:0} mm, w = {wA:0.00} kN/m): M = w·L²/2 ≤ φMn", Mk / 1e6, PhiMn(k, n, 600) / 1e6, "kN·m", "Y2");
                if (wY > 0) s.Ekle("M-KN konsol, rüzgâr emmesi (alt başlık tutulmamış) M ≤ φMn", wY * L * L / 2 / 1e6, PhiMn(k, n, L) / 1e6, "kN·m", "Y6");
                s.Ekle("M-KN konsol, duvar yüzünde kesme V = w·L ≤ φVn", wA * L / 1000, n * Dayanim.PhiV * Dayanim.Vn(k, sac) / 1000, "kN", "Y2");
                s.Ekle("M-KN konsol ucu sehimi (G + S) = w·L⁴/(8·E·I) ≤ 2L/180", wS * Math.Pow(L, 4) / (8 * E * n * k.Ix), L / 90, "mm", "S1");
                double pv = Dayanim.VidaKesme(k.T, Y.MBaslik.T, v.D, sac.Fu, sac.Fu), Rg = Math.Max(Mk, wY * L * L / 2) / mk.Geri; int nv = Math.Max(4, (int)Math.Ceiling(Rg / pv - 1e-9) + 2);
                s.Ekle($"M-KN geri uzantı (a = {mk.Geri:0} mm) ucu – makas alt başlığı vida grubu: R = M/a = {Rg / 1000:0.00} kN → {nv} vida ≤ 12", nv, 12, "adet", "Y2");
                // ---- ana yapıya etkisi: makas alt başlığı (geri uç tepkisi) ve konsol altındaki dikme
                double lp = Y.Aciklik / (2 * Math.Ceiling(Y.Aciklik / 2 / 1200.0));
                s.Ekle($"Makas alt başlığı {Y.MBaslik.Gorunen}: konsol geri ucundaki tekil kuvvet R = {Rg / 1000:0.00} kN (düğüm arası {lp:0} mm), M = R·l/4 ≤ φMn", Rg * lp / 4 / 1e6, Dayanim.PhiB * Dayanim.Mnx(Y.MBaslik, sac, lp).Mn / 1e6, "kN·m", "Y2");
                double Rw = (wA * L + Mk / mk.Geri) / 1000, Pm = 1.2 * MakasTepkiG + 1.6 * MakasTepkiS, Lb = Y.H / (KusakSira + 1), wW = CpDuvarKenar * Qp * 1e-3 * Y.Mod;
                var r1 = DikmeKontrol(Y.DisDikme, (Pm + Rw) * 1000, 0.5 * 1.6 * wW, Lb); mk.KonsolAltiCift = r1.Oran > 1;
                var rd = mk.KonsolAltiCift ? DikmeKontrol(Y.DisDikme, (Pm + Rw) * 1000, 0.5 * 1.6 * wW, Lb, 2) : r1;
                s.Ekle($"Konsol altındaki duvar dikmesi ({(mk.KonsolAltiCift ? "çift " : "")}{Y.DisDikme.Gorunen}): makas tepkisi {Pm:0.0} + konsol tepkisi {Rw:0.0} kN; {rd.Metin} — etkileşim", rd.Oran, 1, "", "Y2");
                // ---- alt çerçeve: ön kiriş, yan kiriş, tavan aşığı
                double c = Math.Max(mk.Konsol[0] - mk.S0, mk.S1 - mk.Konsol[^1]), lic = mk.Konsol.Count > 1 ? mk.Konsol.Zip(mk.Konsol.Skip(1), (p, q) => q - p).Max() : 0;
                double Pk = qd * w * w / 16 / 1e6;                                                               // kırım merteği alt ucu tepkisi, kN (yük alanı w²/8'in yarısı)
                double wO = (qd + qt) * 0.3;                                                                     // N/mm (300 mm şerit)
                double Mo = Math.Max(Pk * 1000 * c + wO * c * c / 2, wO * lic * lic / 8);
                s.Ekle($"M-ÖK ön kiriş 2×{k.Gorunen}: uç çıkması {c:0} mm, kırım merteği tepkisi {Pk:0.00} kN; M ≤ φMn", Mo / 1e6, PhiMn(k, 2, Math.Max(c, lic)) / 1e6, "kN·m", "Y2");
                double wy = (qd + qt) * 0.3, Lk = L - G.DisPay, ay = Math.Max(1, ov - G.DisPay);
                double My = wy * Lk * Lk / 8 + Pk * 1000 * ay * (Lk - ay) / Lk;
                s.Ekle($"M-YK yan kiriş {k.Gorunen} (L = {Lk:0} mm; dere merteği tepkisi {Pk:0.00} kN): M ≤ φMn", My / 1e6, PhiMn(k, 1, Lk) / 1e6, "kN·m", "Y2");
                var mt = new List<double> { mk.S0, mk.S1 }; mt.AddRange(mk.Konsol); mt = mt.OrderBy(q => q).ToList(); double lt = mt.Zip(mt.Skip(1), (p, q) => q - p).Max();
                s.Ekle($"M-TA tavan aşığı {Y.TavanK.Gorunen} (açıklık {lt:0} mm, 600 mm arayla): M ≤ φMn", qt * 0.6 * lt * lt / 8 / 1e6, PhiMn(Y.TavanK, 1, lt) / 1e6, "kN·m", "Y1");
                // ---- çatı: aşık, kırım / dere merteği, ön mertek
                double ap = G.AsikAralik * 1000 / kos, la = Math.Max(L - ov, w / 2);
                s.Ekle($"M-AŞ markiz aşığı {Y.AsikK.Gorunen} (açıklık {la:0} mm, {ap:0} mm arayla): M ≤ φMn", qd * ap / 1000 * la * la / 8 / 1e6, PhiMn(Y.AsikK, 1, 0) / 1e6, "kN·m", "Y2");
                double Lh = w / 2 * Math.Sqrt(2) * kos, Mh = qd * (w * w / 8) / 1e6 * 1000 * Lh / 8;
                s.Ekle($"M-KR / M-DR kırım ve dere merteği {Y.MBaslik.Gorunen} (eğik boy {Lh:0} mm, yük alanı w²/8 = {w * w / 8 / 1e6:0.00} m²): M ≤ φMn", Mh / 1e6, PhiMn(Y.MBaslik, 1, Lh / 2) / 1e6, "kN·m", "Y2");
                double Lom = w / 2 * kos;
                s.Ekle($"M-OM ön mertek {Y.MBaslik.Gorunen} (eğik boy {Lom:0} mm, yük genişliği w/4): M ≤ φMn", qd * (w / 4) / 1000 * Lom * Lom / 8 / 1e6, PhiMn(Y.MBaslik, 1, Lom / 2) / 1e6, "kN·m", "Y2");
                s.D["nv"] = nv; s.D["wA"] = wA; s.D["L"] = L; s.D["Rw"] = Rw; s.D["Rg"] = Rg / 1000;
                s.Notlar.Add($"Markiz dikmesizdir. Konsollar ({n}×{k.Gorunen}) markiz hizasındaki makasların alt başlığına sırt sırta vidalanır, duvar üst rayına oturur ve çelik dış yüzünden {L:0} mm dışarı çıkar; geri uzantı {mk.Geri:0} mm (boyunca 150 mm arayla çift sıra, uçta {nv} vida).");
                s.Notlar.Add("Konsol uçlarını kutu ön kiriş (M-ÖK), yanları yan kirişler (M-YK) bağlar; yan kirişler duvar tarafında duvar kirişine (M-DK) köşebentle oturur. Tavan aşıkları (M-TA) 600 mm arayla. Kırım ve dere mertekleri ile ön merteğin alt uçları topuk dikmeleriyle (M-TD) alt çerçeveye oturur; alt çerçeve çatı itkisini bağlar.");
                if (mk.KonsolAltiCift) s.Notlar.Add("Konsolların altındaki duvar dikmeleri çift yapılır.");
            }
            Tumu.Add(s);
        }
    }

    public static partial class CizimUret
    {
        /// <summary>Çatı planlarında markiz: üst planda çatı elemanları (mahya, mertekler, aşıklar) ve saçak hattı, alt planda alt çerçeve; elemanlar gerçek genişliğinde, kodlu.</summary>
        private static void MarkizCiz(Cizim c, PrefabrikHesap h, bool ust)
        {
            var y = h.Y;
            foreach (var mk in y.Markizler)
            {
                void Ciz(Katman k, double s1, double d1, double s2, double d2) { var a = y.MarkizNokta(mk, s1, d1); var b = y.MarkizNokta(mk, s2, d2); c.Cizgi(k, a.X, a.Y, b.X, b.Y); }
                double L = mk.Cikma, ov = mk.Ov;
                Ciz(KSacak, mk.S0, ov, mk.S0, L); Ciz(KSacak, mk.S0, L, mk.S1, L); Ciz(KSacak, mk.S1, L, mk.S1, ov);
                var etiket = new HashSet<string>();
                foreach (var e in mk.Elemanlar.Where(e => e.Cati == ust && e.Kod != "M-TD"))
                {
                    var a = y.MarkizNokta(mk, e.S0, e.D0); var b = y.MarkizNokta(mk, e.S1, e.D1);
                    var kat = e.Kod switch { "M-AŞ" or "M-TA" => KAsik, "M-KN" or "M-ÖK" or "M-YK" or "M-DK" => KLento, _ => KMakas };
                    double gen = e.K.B * (e.Kod == "M-KN" || e.Kod == "M-ÖK" ? e.Adet : 1);
                    Cubuk(c, kat, a.X, a.Y, b.X, b.Y, gen);
                    if (etiket.Add(e.Kod))
                    {
                        double t = e.Kod is "M-KR" or "M-DR" ? 0.6 : 0.5; double ox = a.X + (b.X - a.X) * t, oy = a.Y + (b.Y - a.Y) * t;
                        double aci = Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI; while (aci > 90) aci -= 180; while (aci < -90) aci += 180;
                        double nx = -Math.Sin(aci * Math.PI / 180) * (gen / 2 + 50), ny = Math.Cos(aci * Math.PI / 180) * (gen / 2 + 50);
                        c.Yazi(Katmanlar.MertekIsmi, ox + nx, oy + ny, 8, e.Kod, aci, 1, false);
                    }
                }
                if (!ust) foreach (var e in mk.Elemanlar.Where(e => e.Kod == "M-TD")) { var p = y.MarkizNokta(mk, e.S0, e.D0); c.Dikdortgen(KOrgu, p.X - e.K.B / 2, p.Y - e.K.B / 2, p.X + e.K.B / 2, p.Y + e.K.B / 2); }
                var ob = y.MarkizNokta(mk, mk.Sm, L + 420); double ac = mk.UKenar == y.AciklikX ? 90 : 0;
                c.Yazi(Katmanlar.MertekIsmi, ob.X, ob.Y, 9, $"MARKİZ {Mm(mk.Gen)} × {Mm(L)} (dikmesiz)", ac, 1, true);
            }
        }

        /// <summary>Plan notlarına eklenecek markiz eleman listesi.</summary>
        private static string MarkizListe(PrefabrikHesap h, bool ust)
        {
            var mk = h.Y.Markizler.FirstOrDefault(); if (mk == null) return "";
            var gr = mk.Elemanlar.Where(e => e.Cati == ust).GroupBy(e => e.Kod).Select(g => $"{g.Key} {g.First().Ad.ToLower()} ({(g.First().Adet > 1 ? g.First().Adet + "×" : "")}{g.First().K.Gorunen}, {g.Count()} adet)");
            return "Markiz elemanları: " + string.Join("; ", gr) + ".";
        }
    }
}
