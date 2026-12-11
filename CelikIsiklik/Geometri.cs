namespace CelikIsiklik
{
    /// <summary>Kemer ekseni üzerinde bir düğüm (x kısa açıklık boyunca, z alt kottan yukarı; m). Asik: bu düğümde aşık var.</summary>
    public sealed record ProfilNokta(double X, double Z, bool Asik);

    /// <summary>
    /// Işıklık geometrisi: kemer (mertek) ekseni, yan dikmeler, plandaki kemer / kısa mertek / kırma mertek / alın dikmesi yerleri.
    /// Koordinat: x kısa açıklık (0 … Lx, aks), y uzun açıklık (0 … Ly), z alt kottan yukarı. Çevre kirişi parapet aksında.
    /// </summary>
    public sealed class IsiklikGeometri
    {
        public CatiBicimi Tur;
        public double Lx, Ly, H, Z0, Hk, Bk, Ze, ZeSag, Zc, F, R, Alfa, AlfaKirma, Lr, Lh;
        /// <summary>Yan dikme boyları (çevre kirişi üstünden kemer eksenine; 0 = yok).</summary>
        public double DikmeSol, DikmeSag;
        public List<ProfilNokta> Profil = new();
        /// <summary>Bükülmüş kemerde ince yay noktaları; Eksen: çizim / çözüm ekseni.</summary>
        public List<ProfilNokta> Ince = new();
        public bool Yay;
        public List<ProfilNokta> Eksen => Yay ? Ince : Profil;
        /// <summary>Yan dikmeli biçimde kirişin dikme ekseninden dışa uzantısı (yatay, m): dikme yarı genişliği + taşma.</summary>
        public double Uzanti;
        /// <summary>Taşıyıcı kiriş ekseni: Eksen + iki uçta taşma noktaları.</summary>
        public List<ProfilNokta> Cati
        {
            get
            {
                var e = Eksen; if (Uzanti <= 1e-6 || e.Count < 2) return e;
                ProfilNokta Uc(ProfilNokta a, ProfilNokta b) { double dx = a.X - b.X, dz = a.Z - b.Z; double k = Uzanti / Math.Max(Math.Abs(dx), 1e-6); return new ProfilNokta(a.X + dx * k, a.Z + dz * k, false); }
                var l = new List<ProfilNokta> { Uc(e[0], e[1]) }; l.AddRange(e); l.Add(Uc(e[^1], e[^2])); return l;
            }
        }
        public List<double> KemerY = new();                  // tam kemerler (kırmada mahya bölgesi çerçeveleri)
        public double KemerAralik, AsikAralikMax;
        // kırma
        public List<(double Y, double Run, bool Sol)> UzunKisaMertek = new();   // uzun kenar kısa mertekleri (y, yatay boy); Sol: x = 0 kenarı
        public List<(double X, double Run, bool Alt)> KisaKisaMertek = new();   // kısa kenar kısa mertekleri (x, yatay boy); Alt: y = 0 kenarı
        public double KisaMertekAralik;
        public List<double> HalkaD = new();                  // kırmada aşık halkalarının saçaktan yatay uzaklığı (son = mahya)
        public bool Piramit => Tur == CatiBicimi.Kirma && Lr < 0.01;
        // alın (tonoz / beşik / düz) dikmeleri ve yatay kayıtları
        public List<(double X, double H)> AlinDikme = new();
        public List<double> AlinKayit = new();               // alın yüzü yatay kayıt kotları (z)
        public double AlinAralik;
        public bool AlinVar => AlinDikme.Count > 0;

        public double ZUst => H;                             // çelik tepe
        public double Gelisim => Eksen.Zip(Eksen.Skip(1), (a, b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z))).Sum();

        /// <summary>Kemer ekseninin x'teki z değeri (profil doğruları üzerinde ara değer).</summary>
        public double ZEksen(double x)
        {
            for (int i = 0; i + 1 < Eksen.Count; i++)
            {
                var a = Eksen[i]; var b = Eksen[i + 1];
                if (x >= Math.Min(a.X, b.X) - 1e-9 && x <= Math.Max(a.X, b.X) + 1e-9) return Math.Abs(b.X - a.X) < 1e-9 ? Math.Max(a.Z, b.Z) : a.Z + (b.Z - a.Z) * (x - a.X) / (b.X - a.X);
            }
            return Profil[x < Lx / 2 ? 0 : ^1].Z;
        }

        public static IsiklikGeometri Kur(IsiklikGirdi g, double hk, double bk, double hCevre, List<string> uyari)
        {
            var o = new IsiklikGeometri { Tur = g.Tur, Lx = g.KisaAciklik, Ly = g.UzunAciklik, H = g.Yukseklik, Z0 = hCevre, Hk = hk, Bk = bk };
            if (o.Lx <= 0.5 || o.Ly <= 0.5) throw new InvalidOperationException("Açıklıklar 0,5 m'den büyük olmalı.");
            if (o.Ly < o.Lx - 1e-9) { (o.Lx, o.Ly) = (o.Ly, o.Lx); uyari.Add("Uzun açıklık kısadan küçük girildi; açıklıklar yer değiştirildi."); }
            o.KemerAralik = Math.Max(0.3, g.KemerAralik); o.AsikAralikMax = Math.Max(0.3, g.AsikAralik);
            o.Zc = o.H - hk / 2;
            double bmax = o.AsikAralikMax;
            if (o.Tur == CatiBicimi.Duz)
            {
                double ust = o.H, alt = o.H - g.DuzEgim / 100 * o.Lx;
                if (alt < hCevre + hk - 1e-6) throw new InvalidOperationException($"Düz biçimde alçak kenar üstü {alt:0.00} m; taban levhası + mertek ({hCevre + hk:0.00} m) için yükseklik yetersiz. Yüksekliği arttırın ya da eğimi azaltın.");
                o.Ze = alt - hk / 2; o.ZeSag = ust - hk / 2;
                o.DikmeSol = o.Ze - (hCevre + hk / 2) > 0.5 * hk ? o.Ze - hCevre : 0;
                o.DikmeSag = o.ZeSag - (hCevre + hk / 2) > 0.5 * hk ? o.ZeSag - hCevre : 0;
                double l = Math.Sqrt(o.Lx * o.Lx + (o.ZeSag - o.Ze) * (o.ZeSag - o.Ze));
                int n = Math.Max(2, (int)Math.Ceiling(l / bmax - 1e-9));
                for (int i = 0; i <= n; i++) o.Profil.Add(new ProfilNokta(o.Lx * i / n, o.Ze + (o.ZeSag - o.Ze) * i / n, true));
                o.F = o.ZeSag - o.Ze; o.Alfa = Math.Atan2(o.F, o.Lx) * 180 / Math.PI;
                if (g.DuzEgim > 10) uyari.Add("Düz biçimde eğim %10'dan büyük: rüzgâr katsayıları düz çatı (Tablo 7.2) değerleriyle alınmıştır.");
            }
            else
            {
                double saçakUst = Math.Max(g.YanYuz, hCevre + hk);
                o.Ze = saçakUst - hk / 2; o.ZeSag = o.Ze;
                o.DikmeSol = o.DikmeSag = g.YanYuz > hCevre + hk + 0.05 ? o.Ze - hCevre : 0;
                o.F = o.Zc - o.Ze;
                if (o.F < 0.10) throw new InvalidOperationException($"Kemer yüksekliği (yükseklik − yan yüz − çevre kirişi) {o.F:0.00} m: en az 0,10 m olmalı.");
                if (o.Tur == CatiBicimi.Tonoz)
                {
                    if (o.F > o.Lx / 2 + 1e-6) throw new InvalidOperationException($"Tonoz kemer yüksekliği {o.F:0.00} m, kısa açıklığın yarısını ({o.Lx / 2:0.00} m, yarım daire) geçemez.");
                    o.R = (o.Lx * o.Lx / 4 + o.F * o.F) / (2 * o.F);
                    double t0 = Math.Asin(Math.Min(1, o.Lx / 2 / o.R));
                    int n = 6; while (2 * o.R * Math.Sin(t0 / n) > bmax + 1e-9 && n < 60) n += 2;
                    for (int i = 0; i <= n; i++)
                    {
                        double t = -t0 + 2 * t0 * i / n;
                        o.Profil.Add(new ProfilNokta(o.Lx / 2 + o.R * Math.Sin(t), o.Ze + o.R * Math.Cos(t) - o.R * Math.Cos(t0), true));
                    }
                    // polikarbonda kemer silindirle bükülür (gerçek yay); camda çokgen (düz parçalar, cam panel düz)
                    if (!Kaplamalar.Bul(g.Kaplama).Cam)
                    {
                        o.Yay = true; int m = n * 6;
                        for (int i = 0; i <= m; i++) { double t = -t0 + 2 * t0 * i / m; o.Ince.Add(new ProfilNokta(o.Lx / 2 + o.R * Math.Sin(t), o.Ze + o.R * Math.Cos(t) - o.R * Math.Cos(t0), i % 6 == 0 && o.Profil[i / 6].Asik)); }
                    }
                    o.Alfa = Math.Atan2(o.F, o.Lx / 2) * 180 / Math.PI;
                }
                else
                {
                    double ls = Math.Sqrt(o.Lx * o.Lx / 4 + o.F * o.F);
                    int n = Math.Max(1, (int)Math.Ceiling(ls / bmax - 1e-9));
                    for (int i = 0; i <= 2 * n; i++)
                    {
                        double x = o.Lx / 2 * i / n, z = i <= n ? o.Ze + o.F * i / n : o.Ze + o.F * (2 * n - i) / n;
                        o.Profil.Add(new ProfilNokta(x, z, true));
                    }
                    o.Alfa = Math.Atan2(o.F, o.Lx / 2) * 180 / Math.PI;
                    if (o.Tur == CatiBicimi.Kirma) for (int i = 0; i <= n; i++) o.HalkaD.Add(o.Lx / 2 * i / n);
                }
            }
            // plan: kemer yerleri
            if (o.Tur == CatiBicimi.Kirma)
            {
                o.Lr = Math.Max(0, o.Ly - o.Lx);
                if (o.Lr > 0.01) { int m = Math.Max(1, (int)Math.Ceiling(o.Lr / o.KemerAralik - 1e-9)); for (int j = 0; j <= m; j++) o.KemerY.Add(o.Lx / 2 + o.Lr * j / m); }
                else o.Lr = 0;
                int mh = Math.Max(1, (int)Math.Ceiling(o.Lx / 2 / o.KemerAralik - 1e-9)); o.KisaMertekAralik = o.Lx / 2 / mh;
                for (int k = 1; k < mh; k++)
                {
                    double d = o.Lx / 2 - k * o.KisaMertekAralik;   // saçaktan uzaklık = yatay boy
                    foreach (bool sol in new[] { true, false }) { o.UzunKisaMertek.Add((d, d, sol)); o.UzunKisaMertek.Add((o.Ly - d, d, sol)); }
                    foreach (bool alt in new[] { true, false }) { o.KisaKisaMertek.Add((d, d, alt)); o.KisaKisaMertek.Add((o.Lx - d, d, alt)); }
                }
                foreach (bool alt in new[] { true, false }) o.KisaKisaMertek.Add((o.Lx / 2, o.Lx / 2, alt));   // kısa kenar orta merteği (mahya ucuna)
                if (o.Piramit) foreach (bool sol in new[] { true, false }) o.UzunKisaMertek.Add((o.Ly / 2, o.Lx / 2, sol));
                o.Lh = o.Lx / 2 * Math.Sqrt(2); o.AlfaKirma = Math.Atan2(o.F, o.Lh) * 180 / Math.PI;
            }
            else
            {
                int m = Math.Max(1, (int)Math.Ceiling(o.Ly / o.KemerAralik - 1e-9));
                for (int j = 0; j <= m; j++) o.KemerY.Add(o.Ly * j / m);
                // alın yüzü dikmeleri (kemer altı ile çevre kirişi arası)
                double hmax = o.Profil.Max(p => p.Z) - o.Hk / 2 - o.Z0;
                if (hmax > 0.15)
                {
                    int ma = Math.Max(1, (int)Math.Ceiling(o.Lx / o.KemerAralik - 1e-9)); o.AlinAralik = o.Lx / ma;
                    for (int i = 1; i < ma; i++) { double x = o.Lx * i / ma, h = o.ZEksen(x) - o.Hk / 2 - o.Z0; if (h > 0.10) o.AlinDikme.Add((x, h)); }
                    for (double z = o.Z0 + bmax; z < o.Z0 + hmax - 0.15; z += bmax) o.AlinKayit.Add(z);
                }
            }
            if (o.DikmeSol > 0 || o.DikmeSag > 0) o.Uzanti = hk / 2 + Math.Max(0, g.KirisTasma);
            return o;
        }
    }
}
