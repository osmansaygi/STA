using System;
using System.Collections.Generic;
using System.Linq;

namespace IstinatDuvari
{
    /// <summary>
    /// Toptan göçme (genel stabilite): duvarı ve arkasındaki zemini birlikte kesen dairesel kayma yüzeyleri.
    /// Basitleştirilmiş Bishop dilim yöntemi; deprem eşdeğer statik (kh·W yatay kuvveti, moment kolu daire merkezine göre).
    /// Daire temelin altından geçer (duvarı kesmez); merkez ve yarıçap taranarak en küçük güvenlik sayısı bulunur.
    /// Eksen: x temel ön ucundan arkaya, y temel altından yukarı. Kayma öne (−x) doğrudur.
    /// </summary>
    public sealed partial class DuvarHesap
    {
        public sealed record KaymaDairesi(double Xo, double Yo, double R, double Gs, double XCikis, double XGiris, double Direnen, double Kaydiran);
        /// <summary>Oner taramasında hız için atlanır.</summary>
        [ThreadStatic] public static bool ToptanAtla;
        public KaymaDairesi ToptanStatik, ToptanDeprem;

        /// <summary>Dilim sütununun üst kotu (zemin yüzü ya da duvar tepesi) ve sütundaki beton yüksekliği (yBas üstünde kalan).</summary>
        private (double Ust, double Beton, bool Surjarj) Sutun(double x, double yAlt)
        {
            var g = G; double xbT = Xb(Ys);
            double zemin = x < Xf ? Math.Min(g.OnDolgu, g.H) : x > xbT ? ZeminY(x) : g.H;
            double beton = 0, ust = zemin;
            void Ekle(double a, double b) { a = Math.Max(a, yAlt); if (b > a) { beton += b - a; ust = Math.Max(ust, b); } }
            if (x >= 0 && x <= B) Ekle(0, TemelUstY(x));
            if (x >= Xf && x <= Xb(Hk))
            {
                // gövde: ön yüz düşey, arka yüz eğimli → bu x'te gövdenin üst kotu
                double yUst = x <= Xf + g.TepeKal ? g.H : g.H - (x - Xf - g.TepeKal) * (g.H - Dt) / Math.Max(1e-9, g.TabanKal - g.TepeKal);
                Ekle(Hk, Math.Min(g.H, Math.Max(Hk, yUst)));
            }
            if (g.Dis && x >= DisX0 && x <= DisX1) Ekle(-g.DisDerinlik, 0);
            return (ust, beton, x > xbT);
        }

        /// <summary>Verilen daire için güvenlik sayısı. bishop = false: Fellenius (İsveç) yöntemi.</summary>
        public KaymaDairesi DaireGs(double xo, double yo, double r, double kh, double fiDer, double c, bool bishop = true, int n = 60)
        {
            var g = G; double yOn = Math.Min(g.OnDolgu, g.H), tanFi = Math.Tan(Rad(fiDer));
            if (yo - yOn >= r - 1e-6) return null;
            double xL = xo - Math.Sqrt(r * r - Sq(yo - yOn));          // ön zeminden çıkış
            double Yc(double x) => yo - Math.Sqrt(Math.Max(0, r * r - Sq(x - xo)));
            // arka zeminle kesişim (giriş): ikiye bölme
            double a = Math.Max(B, xo), b = xo + r - 1e-6;
            if (a >= b || Yc(a) >= ZeminY(a)) return null;
            if (Yc(b) < ZeminY(b)) { /* daire düşey teğete kadar zeminin altında: girişi yarıçap ucunda al */ }
            else for (int i = 0; i < 50; i++) { double m = (a + b) / 2; if (Yc(m) < ZeminY(m)) a = m; else b = m; }
            double xR = (a + b) / 2;
            if (xL >= -1e-6 && xL < B) { if (xL > 1e-6) return null; }   // daire temelin önünden çıkmalı
            // duvarı kesmemeli: temel (ve diş) altından geçer
            for (int i = 0; i <= 8; i++) { double x = B * i / 8; if (Yc(x) > 1e-6) return null; }
            if (g.Dis) foreach (double x in new[] { DisX0, DisX1 }) if (Yc(x) > -g.DisDerinlik + 1e-6) return null;
            double db = (xR - xL) / n;
            var dil = new (double W, double Sin, double Cos, double B, double Kol)[n];
            for (int i = 0; i < n; i++)
            {
                double x = xL + (i + 0.5) * db, yc = Yc(x); var (ust, beton, sur) = Sutun(x, yc);
                double hTop = Math.Max(0, ust - yc), w = (g.Gamma * (hTop - beton) + g.GammaBeton * beton) * db;
                if (sur) w += g.Surjarj * db;
                double s = (x - xo) / r;
                dil[i] = (w, s, Math.Sqrt(Math.Max(1e-9, 1 - s * s)), db, yo - (yc + hTop / 2));
            }
            double kay = dil.Sum(d => d.W * d.Sin + kh * d.W * d.Kol / r);
            if (kay <= 1e-9) return null;
            double dir, gs;
            if (!bishop)
            {
                dir = dil.Sum(d => c * d.B / d.Cos + Math.Max(0, d.W * d.Cos - kh * d.W * d.Sin) * tanFi);
                gs = dir / kay;
            }
            else
            {
                gs = 1.5; dir = 0;
                for (int it = 0; it < 60; it++)
                {
                    dir = dil.Sum(d => { double m = d.Cos + d.Sin * tanFi / gs; return (c * d.B + d.W * tanFi) / Math.Max(0.2, m); });
                    double yeni = dir / kay;
                    if (Math.Abs(yeni - gs) < 1e-5) { gs = yeni; break; }
                    gs = yeni;
                }
            }
            return new KaymaDairesi(xo, yo, r, gs, xL, xR, dir, kay);
        }

        /// <summary>En küçük güvenlik sayılı daire: merkez ızgarası × dairenin geçtiği derinlik (topuk altı köşesi ve daha derin).</summary>
        public KaymaDairesi KritikDaire(double kh)
        {
            var g = G; double fi = g.ToptanFi > 0 ? g.ToptanFi : g.Fi, c = Math.Max(0, g.ToptanC), H = g.H;
            double alt = g.Dis ? g.DisDerinlik : 0;
            KaymaDairesi en = null;
            void Dene(double xo, double yo, double d)
            {
                double r = Math.Sqrt(Sq(B - xo) + Sq(yo + d));
                // diş varsa daire dişin altından da geçmeli
                if (g.Dis) r = Math.Max(r, Math.Max(Math.Sqrt(Sq(DisX0 - xo) + Sq(yo + alt)), Math.Sqrt(Sq(DisX1 - xo) + Sq(yo + alt))));
                var k = DaireGs(xo, yo, r, kh, fi, c, true, 40);
                if (k != null && k.Gs > 0.05 && (en == null || k.Gs < en.Gs)) en = k;
            }
            var derin = new[] { 0, 0.1 * H, 0.25 * H, 0.5 * H, 1.0 * H };
            const int N = 24;
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= N; j++)
                    foreach (double d in derin) Dene(-1.5 * H + (B + 1.5 * H) * i / N, 0.5 * H + 3.0 * H * j / N, d);
            if (en == null) return null;
            // çevresinde ince tarama
            double ax = (B + 1.5 * H) / N, ay = 3.0 * H / N; var m0 = en; double d0 = Math.Sqrt(Math.Max(0, m0.R * m0.R - Sq(B - m0.Xo))) - m0.Yo;
            for (int i = -5; i <= 5; i++)
                for (int j = -5; j <= 5; j++)
                    foreach (double dd in new[] { d0 - 0.05 * H, d0, d0 + 0.05 * H }) Dene(m0.Xo + ax * i / 5, m0.Yo + ay * j / 5, Math.Max(0, dd));
            return en == null ? null : DaireGs(en.Xo, en.Yo, en.R, kh, fi, c, true, 80);
        }

        private void ToptanGocme()
        {
            var g = G;
            if (ToptanAtla || !g.ToptanGocme || g.Bodrum) return;
            ToptanStatik = KritikDaire(0);
            ToptanDeprem = Kh > 1e-9 ? KritikDaire(Kh) : null;
            if (ToptanStatik != null) Kontroller.Add(new Kontrol("Stabilite", $"Toptan göçme (statik): Gs ≥ {g.ToptanStatikGs:0.0#}", g.ToptanStatikGs, ToptanStatik.Gs, "", "Bishop, kritik daire"));
            if (ToptanDeprem != null) Kontroller.Add(new Kontrol("Stabilite", $"Toptan göçme (deprem): Gs ≥ {g.ToptanDepremGs:0.0#}", g.ToptanDepremGs, ToptanDeprem.Gs, "", $"Bishop, kh = {Kh:0.000}"));
            if (g.SuYuk > 1e-6) Uyarilar.Add("Toptan göçme tahkikinde yeraltı suyu (boşluk suyu basıncı) dikkate alınmamıştır.");
        }
    }
}
