namespace IstinatDuvari
{
    /// <summary>
    /// Konsol dışındaki duvar türleri ve kayma dişi:
    /// • Kayma dişi: temel altında diş; önündeki pasif direnç kaymada (pasif katkı oranıyla), diş kökü konsol olarak donatılır.
    /// • Payandalı (nervürlü): gövde ve topuk payandalar arasında sürekli döşeme (M = p·s²/12 mesnet, p·s²/16 açıklık), payanda eğik çekme yüzlü T kiriş,
    ///   gövde – payanda (yatay) ve topuk – payanda (düşey) bağ donatıları.
    /// • Bodrum perdesi: tabanda ankastre, tepede döşemeyle tutulan kiriş (sükûnet basıncı K0 + deprem artımı, r = 1); stabilite yapı hesabındadır.
    /// • Ağırlık duvarı: donatısız beton; gövde kesitlerinde normal kuvvet + eğilme gerilmesi (çekme ≤ fctd, basınç ≤ 0,85·fcd), kesme ≤ 0,65·fctd·b·d.
    /// </summary>
    public sealed partial class DuvarHesap
    {
        // ---- kayma dişi
        public double DisX0, DisX1;
        public KesitSonuc DisKesit; public Donati DisDonati;
        // ---- payanda
        public (double X, double Y)[] PayandaPoligon; public double PayandaAlan;
        public KesitSonuc GovdeYatayMesnet, GovdeYatayAciklik, TopukMesnet, TopukAciklik;
        public double PayandaM, PayandaV, PayandaD, PayandaAs, PayandaVcr, PayandaPb, TopukW;
        public int PayandaCap, PayandaAdet; public Donati PayandaYatayBag, PayandaDuseyBag;
        public List<double> PayandaYatayY = new(), PayandaDuseyX = new();
        public int PayandaSayisi => G.Payandali ? Math.Max(1, (int)Math.Round(G.Uzunluk / G.PayandaAra)) : 0;
        // ---- bodrum perdesi
        public double BodrumR, BodrumMmesnet, BodrumMaciklik, BodrumYaciklik, BodrumVmesnet;
        public KesitSonuc BodrumAciklik;
        // ---- ağırlık duvarı
        public sealed record DonatisizKesit(string Ad, double Y, double T, double SigCekme, double SigBasinc, double V, string KombC, string KombB);
        public List<DonatisizKesit> DonatisizKesitler = new();

        /// <summary>Payandanın eğik arka yüzü: topuk ucundan (B, temel üstü) gövde tepesine (arka yüz).</summary>
        public double PayandaYuzX(double y) { double yB = TemelUstY(B), xt = Xb(G.H); return B + (y - yB) * (xt - B) / Math.Max(1e-6, G.H - yB); }

        private void DisGeometri()
        {
            if (!G.Dis) return;
            double d = G.DisDerinlik, w = Math.Min(G.DisGen, B);
            DisX0 = G.DisYer == DuvarGirdi.DisTopuk ? B - w : Math.Clamp(Xf, 0, B - w); DisX1 = DisX0 + w;
            var l = BetonPoligon.ToList();   // [0] = (0, 0), [1] = (B, 0)
            l.InsertRange(1, new[] { (DisX0, 0.0), (DisX0, -d), (DisX1, -d), (DisX1, 0.0) });
            BetonPoligon = l.ToArray();
        }

        private void PayandaGeometri()
        {
            if (!G.Payandali) return;
            PayandaPoligon = new[] { (Xb(Hk), Hk), (B, TemelUstY(B)), (Xb(G.H), G.H) };
            var pm = AlanMerkez(PayandaPoligon); PayandaAlan = pm.A;
            double ap = pm.A * G.PayandaKal / G.PayandaAra, wp = ap * G.GammaBeton;   // 1 m duvar boyuna düşen payanda
            Xc = (Wc * Xc + wp * pm.X) / (Wc + wp); Yc = (Wc * Yc + wp * pm.Y) / (Wc + wp); Wc += wp; AlanBeton += ap;
            double wz = ap * G.Gamma;   // payandanın yerini aldığı zemin
            if (Ws > wz) { Xws = (Ws * Xws - wz * pm.X) / (Ws - wz); Yws = (Ws * Yws - wz * pm.Y) / (Ws - wz); Ws -= wz; }
        }

        private readonly Dictionary<int, double> _dinamik = new();
        /// <summary>Gövde arkasında zemin yüzeyinden z derinlikte yatay basınç (birleşim katsayılarıyla, kPa); deprem artımı yükseklik boyunca düzgün yayılı.</summary>
        public double Basinc(Birlesim b, double z)
        {
            if (z <= 0) return 0;
            var d = DurumAl(b.Kv); double zs = Ys - Hk, zw = Hw > 1e-6 ? Ys - Hw : 1e9;
            double ka = z > zw ? Statik.KaIslak : Statik.Ka, sv = SigmaV(z, zw);
            double p = (b.FH * ka * sv + b.FS * ka * G.Surjarj) * Kc;
            double hs = z - zw; if (hs > 0) p += b.FH * GammaSu * hs;
            if (b.FE > 0)
            {
                if (!_dinamik.TryGetValue(b.Kv, out var dp)) { var it = Itki(d, zs, zw); _dinamik[b.Kv] = dp = ((it.PtZemin - it.Ps) + (it.PtQ - it.Pq)) * Kc / Math.Max(zs, 1e-6); }
                p += b.FE * dp;
                if (hs > 0 && G.Gecirimli) p += b.FE * 7.0 / 8 * Kh * GammaSu * Math.Sqrt(hs * Hw);
            }
            return p;
        }

        /// <summary>Verilen tasarım momenti ve kesme kuvvetiyle 1 m şerit (çap yinelemeli faydalı yükseklik).</summary>
        private KesitSonuc Tasarla(string ad, string yuz, double h, double md, double vd, string km, string kv, double araMax)
        {
            var g = G; var s = new KesitSonuc { Ad = ad, Yuz = yuz, H = h, Md = md, Vd = vd, KombM = km, KombV = kv };
            double cap = 16;
            for (int i = 0; i < 3; i++)
            {
                s.D = h - g.Paspayi / 100 - cap / 2000; s.Vcr = Vcr(s.D); s.AsHesap = AsHesap(md, s.D); s.AsMin = g.MinOran * 1e4 * s.D;
                s.Asiri = double.IsNaN(s.AsHesap); s.AsGerekli = s.Asiri ? double.NaN : Math.Max(s.AsHesap, s.AsMin);
                s.Don = s.Asiri ? null : Sec(s.AsGerekli, araMax);
                if (s.Don == null || s.Don.Cap == (int)cap) break;
                cap = s.Don.Cap;
            }
            return s;
        }

        private static Donati Buyuk(Donati a, Donati b) => a == null ? b : b == null ? a : (b.As > a.As + 1e-9 ? b : a);

        // ------------------------------------------------------------------ kayma dişi
        private void DisBetonarme()
        {
            var g = G; double d = g.DisDerinlik, w = DisX1 - DisX0, od = Math.Max(0, g.OnDolgu);
            // dişin önündeki pasif basınç (azaltılmamış) 1,4 katsayısıyla: diş kökünde konsol
            double kp = Statik.Kp, p1 = g.Gamma * kp * od, p2 = g.Gamma * kp * (od + d);
            double f = 0.5 * (p1 + p2) * d, kol = d * (p1 + 2 * p2) / (3 * Math.Max(1e-9, p1 + p2));
            double fd = 1.4 * f;
            DisKesit = Tasarla("Kayma dişi (diş kökü)", "pasif yüz", w, fd * kol, fd, "1,4·pasif direnç", "1,4·pasif direnç", g.AnaAraMax);
            KesitKontrol(DisKesit);
            DisDonati = DisKesit.Don ?? Sec(g.MinOran * 1e4 * Math.Max(0.1, w - Pas), g.AnaAraMax);
            if (d > 1.0) Uyarilar.Add("Kayma dişi derinliği 1 m'yi aşıyor; kazı ve dökümde dişin zemine karşı dökülebileceği kontrol edilmelidir.");
        }

        // ------------------------------------------------------------------ bodrum perdesi
        /// <summary>Tabanda ankastre, tepede mesnetli kiriş: x tepeden aşağı; R tepe tepkisi, M (arka yüz çekme +), V.</summary>
        public (double R, double[] Y, double[] M, double[] V) BodrumKiris(Birlesim b)
        {
            int n = 200; double L = G.H - Hk, dx = L / n;
            var p = new double[n + 1]; var y = new double[n + 1];
            for (int i = 0; i <= n; i++) { y[i] = G.H - i * dx; p[i] = Basinc(b, Ys - y[i]); }
            var v0 = new double[n + 1]; var m0 = new double[n + 1];
            for (int i = 1; i <= n; i++) { v0[i] = v0[i - 1] + 0.5 * (p[i] + p[i - 1]) * dx; m0[i] = m0[i - 1] + 0.5 * (v0[i] + v0[i - 1]) * dx; }
            double integ = 0; for (int i = 1; i <= n; i++) integ += 0.5 * (m0[i] * i * dx + m0[i - 1] * (i - 1) * dx) * dx;
            double r = 3 * integ / (L * L * L);
            var m = new double[n + 1]; var v = new double[n + 1];
            for (int i = 0; i <= n; i++) { m[i] = m0[i] - r * i * dx; v[i] = v0[i] - r; }
            return (r, y, m, v);
        }

        private void BodrumBetonarme()
        {
            var g = G;
            Kontroller.RemoveAll(k => k.Grup == "Betonarme");
            double mm = 0, ma = 0, vm = 0, ya = G.H; string km = "—", ka = "—", kv = "—";
            foreach (var b in Birlesimler)
            {
                var s = BodrumKiris(b); int n = s.M.Length - 1;
                if (s.M[n] > mm) { mm = s.M[n]; km = b.Ad; BodrumR = s.R; }
                int imin = Array.IndexOf(s.M, s.M.Min());
                if (-s.M[imin] > ma) { ma = -s.M[imin]; ka = b.Ad; ya = s.Y[imin]; }
                // kesme: tabandan d kadar yukarıda
                double dd = GovdeKal(Hk) - g.Paspayi / 100 - 0.008; int iv = Math.Clamp((int)Math.Round((1 - dd / (G.H - Hk)) * n), 0, n);
                if (Math.Abs(s.V[iv]) > vm) { vm = Math.Abs(s.V[iv]); kv = b.Ad; }
            }
            BodrumMmesnet = mm; BodrumMaciklik = ma; BodrumYaciklik = ya; BodrumVmesnet = vm;
            Govde = Tasarla("Perde tabanı (temel ankastresi)", "arka yüz", GovdeKal(Hk), mm, vm, km, kv, g.AnaAraMax);
            BodrumAciklik = Tasarla("Perde açıklığı", "ön yüz", GovdeKal(ya), ma, 0, ka, "—", g.AnaAraMax);
            KesitKontrol(Govde);
            if (!BodrumAciklik.Asiri)
            {   // ön yüz düşey: arka yüzle aynı / iki kat aralıkta, açıklık momenti ve en az oran birlikte
                var on = Esle(Govde.Don, Math.Max(BodrumAciklik.AsGerekli, GovdeOnDusey?.Gerekli ?? 0), Math.Min(g.AnaAraMax, GovdeOnDusey?.AraMax ?? g.AnaAraMax));
                if (on != null) BodrumAciklik.Don = on;
            }
            KesitKontrol(BodrumAciklik, false);
            GovdeOnDusey = BodrumAciklik.Don ?? GovdeOnDusey;
            // temel: radye / sürekli temelin parçası, yapı hesabında boyutlanır; burada en az donatı
            var tmin = Sec(g.MinOran * 1e4 * (Hk - Pas - 0.008), g.AnaAraMax);
            TemelAlt = tmin; TemelUst = tmin;
            Uyarilar.Add($"Bodrum perdesi: tepede döşeme tepkisi R = {BodrumR:0.0} kN/m (belirleyici birleşimde). Devrilme, kayma ve taban basıncı yapının (radye / temel) hesabında karşılanır; temel donatısı yapı hesabından alınmalıdır.");
        }

        // ------------------------------------------------------------------ payandalı duvar
        private (int Cap, int Adet) CubukSec(double asCm2, double t)
        {
            foreach (int cap in Caplar.Where(c => c >= 16))
            {
                double a1 = Math.PI * cap * cap / 400; int n = Math.Max(2, (int)Math.Ceiling(asCm2 / a1 - 1e-9));
                int katman = Math.Max(2, (int)Math.Floor((t - 2 * Pas - 0.02) / (2.5 * cap / 1000.0)) + 1);
                if (n <= 2 * katman) return (cap, n);
            }
            return (32, Math.Max(2, (int)Math.Ceiling(asCm2 / (Math.PI * 32 * 32 / 400))));
        }

        private void PayandaBetonarme()
        {
            var g = G; double s = g.PayandaAra, t = g.PayandaKal, zs = Ys - Hk, c = Pas;
            Kontroller.RemoveAll(k => k.Grup == "Betonarme" && (k.Ad.StartsWith("Gövde tabanı") || k.Ad.StartsWith("Arka ampatman")));
            // gövde: payandalar arasında sürekli yatay şerit (en alttaki şerit belirleyici)
            double pb = 0; string kp = "—";
            foreach (var b in Birlesimler) { double p = Basinc(b, zs); if (p > pb) { pb = p; kp = b.Ad; } }
            PayandaPb = pb; double hG = GovdeKal(Hk);
            GovdeYatayMesnet = Tasarla("Gövde, payanda mesnedi (yatay)", "arka yüz", hG, pb * s * s / 12, pb * s / 2, kp, kp, g.AnaAraMax);
            GovdeYatayAciklik = Tasarla("Gövde, payandalar arası açıklık (yatay)", "ön yüz", hG, pb * s * s / 16, 0, kp, "—", g.AnaAraMax);
            KesitKontrol(GovdeYatayMesnet); KesitKontrol(GovdeYatayAciklik, false);
            // düşey: temel ankastreliği (üç kenarı mesnetli plak, yaklaşık M = p·s²/16)
            Govde = Tasarla("Gövde tabanı (düşey, temel ankastreliği)", "arka yüz", hG, pb * s * s / 16, 0, kp, "—", g.AnaAraMax);
            KesitKontrol(Govde, false);
            GovdeYatayArka = Buyuk(GovdeYatayArka, GovdeYatayMesnet.Don);
            GovdeYatayOn = Buyuk(GovdeYatayOn, GovdeYatayAciklik.Don);
            GovdeYatayArka = GovdeYatayOn = Buyuk(GovdeYatayArka, GovdeYatayOn);

            // topuk: payandalar arasında sürekli boyuna şerit, net aşağı yük (zemin + öz ağırlık + sürşarj − taban basıncı) topuk ucunda en büyük
            double w = 0; string kw = "—"; double xh = Xb(Hk);
            foreach (var b in Birlesimler)
            {
                var (n, m, _) = TabanKuvvet(b); var q = Gerilme(n, m).Q;
                double fg = b.FG * (b.FE > 0 && g.KvAgirlik ? 1 - b.Kv * Kv : 1);
                for (int i = 0; i <= 20; i++)
                {
                    double x = xh + (B - xh) * i / 20;
                    double net = fg * (g.GammaBeton * TemelUstY(x) + ZeminSutunu(x)) + (x >= Xs ? b.FQ * g.Surjarj : 0) - q(x) - (Hw > 0 ? GammaSu * Hw * x / B : 0);
                    if (net > w) { w = net; kw = b.Ad; }
                }
            }
            TopukW = w;
            TopukMesnet = Tasarla("Topuk, payanda mesnedi (boyuna)", "üst yüz", Dt, w * s * s / 12, w * s / 2, kw, kw, g.AnaAraMax);
            TopukAciklik = Tasarla("Topuk, payandalar arası açıklık (boyuna)", "alt yüz", Dt, w * s * s / 16, 0, kw, "—", g.AnaAraMax);
            KesitKontrol(TopukMesnet); KesitKontrol(TopukAciklik, false);
            TemelBoyunaUst = Buyuk(TemelBoyunaUst, TopukMesnet.Don);
            TemelBoyunaAlt = Buyuk(TemelBoyunaAlt, TopukAciklik.Don);
            TemelUst = Esle(TemelAlt, Math.Max(g.MinOran * 1e4 * (Hk - c - 0.008), (TopukMesnet.Don?.As ?? 0) / 5), g.AnaAraMax) ?? TemelUst;   // topuk enine: dağıtma

            // payanda: eğik çekme yüzlü T kiriş (gövde basınç başlığı); tabanda M = s·M(gövde tabanı)
            double mp = 0, vp = 0; string kmp = "—", kvp = "—";
            foreach (var b in Birlesimler) { var (m, v) = GovdeTesir(Hk, b); if (m * s > mp) { mp = m * s; kmp = b.Ad; } if (v * s > vp) { vp = v * s; kvp = b.Ad; } }
            double yB = TemelUstY(B), xt = Xb(g.H), alfa = Math.Atan2(g.H - yB, B - xt);
            double dp = (B - Xf) * Math.Sin(alfa) - c - 0.016;
            PayandaM = mp; PayandaV = vp; PayandaD = dp;
            double asp = mp / (0.9 * dp * Fyd * 1000) * 1e4, asMin = 0.8 * Fctd / Fyd * t * dp * 1e4;
            PayandaAs = Math.Max(asp, asMin);
            (PayandaCap, PayandaAdet) = CubukSec(PayandaAs, t);
            Kontroller.Add(new Kontrol("Betonarme", $"Payanda çekme donatısı {PayandaAdet}ø{PayandaCap} (eğik yüz, z = 0,9·d)", PayandaAs, PayandaAdet * Math.PI * PayandaCap * PayandaCap / 400, "cm²", kmp));
            // bağlar: gövdeyi payandaya (yatay), topuğu payandaya (düşey) asan iki kollu U çubuklar
            double ash = pb * s / (Fyd * 1000) * 1e4, asv = w * s / (Fyd * 1000) * 1e4;
            PayandaYatayBag = Sec(ash / 2, 25, 10) ?? new Donati(16, 10);
            PayandaDuseyBag = Sec(asv / 2, 25, 10) ?? new Donati(16, 10);
            Kontroller.Add(new Kontrol("Betonarme", $"Payanda yatay bağı (gövde – payanda), iki kollu {PayandaYatayBag}", ash, 2 * PayandaYatayBag.As, "cm²/m", kp));
            Kontroller.Add(new Kontrol("Betonarme", $"Payanda düşey bağı (topuk – payanda), iki kollu {PayandaDuseyBag}", asv, 2 * PayandaDuseyBag.As, "cm²/m", kw));
            PayandaVcr = 0.65 * Fctd * 1000 * t * dp;
            double vw = 2 * PayandaYatayBag.As / 1e4 * Fyd * 1000 * dp, vmax = 0.22 * Fcd * 1000 * t * dp;
            Kontroller.Add(new Kontrol("Betonarme", "Payanda kesme: Vd ≤ Vcr + Vw (yatay bağlar etriye)", vp, PayandaVcr + vw, "kN", kvp));
            Kontroller.Add(new Kontrol("Betonarme", "Payanda kesme üst sınırı: Vd ≤ 0,22·fcd·b·d", vp, vmax, "kN", kvp));
            if (g.H < 5.5) Uyarilar.Add("Payandalı duvar genellikle 6–7 m'den yüksek duvarlarda ekonomiktir; bu yükseklikte konsol duvar da değerlendirilmelidir.");
        }

        // ------------------------------------------------------------------ ağırlık duvarı (donatısız beton)
        private void AgirlikTahkik()
        {
            var g = G; double fctd = Fctd * 1000, fcd = 0.85 * Fcd * 1000;
            foreach (double oran in new[] { 0.0, 1.0 / 3, 2.0 / 3 })
            {
                double y = Hk + (g.H - Hk) * oran; if (y >= Ys - 0.1) continue;
                double t = GovdeKal(y), xm = Xf + t / 2;
                var am = AlanMerkez(new[] { (Xf, y), (Xb(y), y), (Xf + g.TepeKal, g.H), (Xf, g.H) });
                double cek = 0, bas = 0, vmax = 0; string kc = "—", kb = "—";
                foreach (var b in Birlesimler)
                {
                    double fg = b.FG * (b.FE > 0 && g.KvAgirlik ? 1 - b.Kv * Kv : 1);
                    double n = fg * am.A * g.GammaBeton;
                    var (me, v) = GovdeTesir(y, b);
                    double m = me + n * (xm - am.X);   // arka yüz çekme +
                    double sArka = n / t - 6 * m / (t * t), sOn = n / t + 6 * m / (t * t);
                    if (-sArka > cek) { cek = -sArka; kc = b.Ad; }
                    if (Math.Max(sOn, sArka) > bas) { bas = Math.Max(sOn, sArka); kb = b.Ad; }
                    vmax = Math.Max(vmax, Math.Abs(v));
                }
                string ad = oran == 0 ? "Gövde tabanı" : $"Gövde (temel altından {y:0.00} m)";
                DonatisizKesitler.Add(new DonatisizKesit(ad, y, t, cek, bas, vmax, kc, kb));
                Kontroller.Add(new Kontrol("Donatısız beton", $"{ad}: çekme gerilmesi ≤ fctd", cek, fctd, "kPa", kc));
                Kontroller.Add(new Kontrol("Donatısız beton", $"{ad}: basınç gerilmesi ≤ 0,85·fcd", bas, fcd, "kPa", kb));
                Kontroller.Add(new Kontrol("Donatısız beton", $"{ad}: kesme Vd ≤ 0,65·fctd·b·d", vmax, 0.65 * fctd * t, "kN/m", "en elverişsiz"));
            }
            // temel çıkıntıları: konsol eğilmesi, donatısız kesitte çekme gerilmesi 6·M / h²
            void Cikinti(string ad, Func<Birlesim, double, (double M, double V)> tesir, bool pozitif, double uzun)
            {
                if (uzun < 0.05) return;
                double mx = 0; string k = "—";
                foreach (var b in Birlesimler) { double m = tesir(b, 0).M; if (!pozitif) m = -m; if (m > mx) { mx = m; k = b.Ad; } }
                double sg = 6 * mx / (Hk * Hk);
                Kontroller.Add(new Kontrol("Donatısız beton", $"{ad}: eğilme çekme gerilmesi ≤ fctd", sg, fctd, "kPa", k));
                if (uzun > Hk) Uyarilar.Add($"{ad} çıkıntısı ({uzun:0.00} m) temel kalınlığından büyük; donatısız temelde çıkıntı ≤ kalınlık önerilir.");
            }
            Cikinti("Ön temel çıkıntısı", OnAmpTesir, true, Xf);
            Cikinti("Arka temel çıkıntısı", ArkaAmpTesir, true, B - Xb(Hk));
            if (g.H > 4) Uyarilar.Add("Ağırlık duvarları genellikle 3–4 m'ye kadar ekonomiktir; daha yüksekte konsol duvar değerlendirilmelidir.");
            // betonarme sonuç nesneleri (rapor / çizim için boş değil)
            Govde = OnAmpKesit = ArkaAmpUst = ArkaAmpAlt = new KesitSonuc { Ad = "—", Yuz = "—" };
        }
    }
}
