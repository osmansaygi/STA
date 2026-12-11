using System.Globalization;
using System.Text;

namespace CelikPrefabrik
{
    internal static partial class Program
    {
        /// <summary>"Ad=değer;Ad=değer" atamalarını girdiye uygular (form testi ve --test).</summary>
        internal static void Ata(PrefabrikGirdi g, string atamalar)
        {
            if (string.IsNullOrWhiteSpace(atamalar)) return;
            foreach (var kv in atamalar.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var p = kv.Split('=', 2); string ad = p[0].Trim();
                var pr = typeof(PrefabrikGirdi).GetProperty(ad) ?? throw new InvalidOperationException("Bilinmeyen girdi: " + ad);
                object v = pr.PropertyType == typeof(double) ? double.Parse(p[1], CultureInfo.InvariantCulture)
                         : pr.PropertyType == typeof(int) ? int.Parse(p[1]) : pr.PropertyType == typeof(bool) ? bool.Parse(p[1]) : p[1];
                pr.SetValue(g, v);
            }
        }

        /// <summary>Mimari kapağından proje bilgileri (il, ilçe, ada / parsel, yapı sahibi, rakım) ve kar bölgesi.</summary>
        internal static List<string> KapakOku(PrefabrikGirdi g, string mimariYolu)
        {
            var not = new List<string>();
            try
            {
                var b = GesRaporu.DwgBilgi.Oku(mimariYolu);
                if (b.Bloklar.Count > 0) b.BlokSec(b.Bloklar[0]);
                string K(string a) => b.Kapak.TryGetValue(a, out var v) ? v : "";
                if (!string.IsNullOrWhiteSpace(b.Il)) g.Il = b.Il;
                if (!string.IsNullOrWhiteSpace(b.Ilce)) g.Ilce = b.Ilce;
                if (K("MAHALLE") != "") g.Mahalle = K("MAHALLE");
                if (K("ADA") != "") g.Ada = K("ADA");
                if (K("PARSEL") != "") g.Parsel = K("PARSEL");
                if (K("YAPI SAHİBİ") != "") g.YapiSahibi = K("YAPI SAHİBİ");
                if (K("BLOK") != "") g.Blok = K("BLOK");
                if (b.SifirKotu != null && b.SifirKotu > 0) g.Rakim = Math.Round(b.SifirKotu.Value);
                double? sifir = b.SifirKotu; if (sifir == null || sifir <= 0) { sifir = MutlakSifirKotu(mimariYolu); if (sifir != null) g.Rakim = Math.Round(sifir.Value); }
                var kb = GesRaporu.BolgeDeposu.Bolge(g.Il, g.Ilce); if (kb != null) g.KarBolgesi = kb.Value.ToString();
                not.Add($"Kapak: {g.Il} / {g.Ilce}, mahalle {g.Mahalle}, ada {g.Ada} parsel {g.Parsel}, yapı sahibi {g.YapiSahibi}; ±0,00 = {(sifir != null ? sifir.Value.ToString("0.00") + " m" : "bulunamadı")}; kar bölgesi {g.KarBolgesi}.");
            }
            catch (Exception ex) { not.Add("Kapak okunamadı: " + ex.Message); }
            return not;
        }

        /// <summary>Kapakta ±0,00 yoksa mimari yazılarından mutlak kot: "1132.46 ±0.00" (kesit / vaziyet kot yazıları); en sık değer.</summary>
        private static double? MutlakSifirKotu(string yol)
        {
            try
            {
                var rx = new System.Text.RegularExpressions.Regex(@"(\d{3,4}[.,]\d{2})(?:\\P|\s|\}|\{|\\[a-zA-Z][^;]*;)*±\s*0[.,]00");
                var l = new List<double>();
                foreach (var (e, _) in MimariPlan.Duzle(MimariPlan.Ac(yol).Entities, q => q))
                {
                    string s = e switch { ACadSharp.Entities.MText mt => mt.Value, ACadSharp.Entities.TextEntity te => te.Value, _ => null };
                    if (s == null) continue;
                    foreach (System.Text.RegularExpressions.Match m in rx.Matches(s))
                        if (double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 && v < 5000) l.Add(v);
                }
                return l.Count == 0 ? null : l.GroupBy(v => v).OrderByDescending(q => q.Count()).First().Key;
            }
            catch { return null; }
        }

        internal static string Dokum(PrefabrikHesap h)
        {
            var sb = new StringBuilder(); var y = h.Y; var inv = CultureInfo.InvariantCulture;
            foreach (var s in h.Mim.Okunanlar) sb.AppendLine("OKUNDU: " + s);
            if (h.Tem != null) foreach (var s in h.Tem.Okunanlar) sb.AppendLine("OKUNDU: " + s);
            sb.AppendLine(FormattableString.Invariant($"Çelik dış ölçü {y.Cx1 - y.Cx0:0} × {y.Cy1 - y.Cy0:0}; H {y.H:0}; makas açıklığı {y.Aciklik:0} ({(y.AciklikX ? "X" : "Y")}), boy {y.Uzunluk:0}, mahya {y.MahyaZ:0}; dış dikme {y.DisDikme.Ad}, iç {y.IcDikme.Ad}; hatıl {y.HatilGen:0}, fck {y.Fck:0}"));
            foreach (var d in y.Duvarlar)
            {
                sb.AppendLine(FormattableString.Invariant($"  {d.Ad} {(d.Yatay ? "Y" : "D")} S {d.S0:0}..{d.S1:0} A {d.A0:0}..{d.A1:0} L {d.L:0} {d.Dikme.Ad} panel {d.Paneller.Count} [{string.Join(" ", d.Paneller.Select(p => p.L.ToString("0", inv)))}] çapraz {string.Join(" ", d.Capraz.Select(c => c.X0.ToString("0", inv) + "-" + c.X1.ToString("0", inv)))}{(d.Tasiyici ? " TAŞIYICI" : "")}"));
                foreach (var b in d.Bosluklar) sb.AppendLine(FormattableString.Invariant($"      {b.Ad} {b.X0:0}..{b.X1:0} alt {b.Alt:0} üst {b.Ust:0} {(b.KafesLento ? "KAFES" : b.LentoAdet + "C")} kenar {b.KenarAdet}"));
            }
            sb.AppendLine("Makaslar: " + string.Join(" ", y.Makaslar.Select(m => FormattableString.Invariant($"{m.Tip}@{m.Konum:0}(h{m.Yukseklik:0},b{m.Yayili:0})"))));
            sb.AppendLine(FormattableString.Invariant($"Yükler: gÇatı {h.GCati:0.000} (plan {h.GCatiPlan:0.000}) gTavan {h.GTavan:0.00} | Sk {h.Sk:0.00} μ {h.Mu:0.00} kar {h.Kar:0.00} | qp {h.Qp:0.000} ze {h.Ze:0.00} cp basınç {h.CpBasinc:0.00} emme {h.CpEmme:0.00} yerel {h.CpEmmeYerel:0.00} | SDS {h.Sds:0.000} SD1 {h.Sd1:0.000} TpA {h.TpA:0.000} TA {h.Ta:0.000} TB {h.Tb:0.000} | Tx {h.TxHesap:0.000}→{h.Tx:0.000} Sae {h.SaeX:0.000} Ra {h.RaX:0.00} Vtx {h.VtX:0.0} | Ty {h.TyHesap:0.000}→{h.Ty:0.000} Sae {h.SaeY:0.000} Ra {h.RaY:0.00} Vty {h.VtY:0.0} | W {h.Wdeprem:0.0} | FwX {h.FwX:0.0} FwY {h.FwY:0.0} | göz x {h.Duzen.GozX}/{y.AdayX} y {h.Duzen.GozY}/{y.AdayY} hücre {y.Hucre}"));
            sb.AppendLine(FormattableString.Invariant($"Makas tepkisi (M1, bir mesnet) G {h.MakasTepkiG:0.00} S {h.MakasTepkiS:0.00} Q {h.MakasTepkiQ:0.00} Wb {h.MakasTepkiWb:0.00} We {h.MakasTepkiWe:0.00} kN"));
            foreach (var c in h.MakasCozumleri) sb.AppendLine(FormattableString.Invariant($"   {c.Key}: {c.Value.Kg:0.0} kg, sehim G {c.Value.Sehim["G"]:0.0} S {c.Value.Sehim["S"]:0.0} mm"));
            sb.AppendLine(FormattableString.Invariant($"Denge: KM ({(h.Km.X - y.Cx0) / 1000:0.00}, {(h.Km.Y - y.Cy0) / 1000:0.00}) m, RM ({(h.RmX - y.Cx0) / 1000:0.00}, {(h.RmY - y.Cy0) / 1000:0.00}) m, ex {Math.Abs(h.Km.X - h.RmX) / 1000:0.00} ey {Math.Abs(h.Km.Y - h.RmY) / 1000:0.00} m"));
            foreach (var q in h.Gozler) sb.AppendLine(FormattableString.Invariant($"   göz {q.Ad} {q.D.Ad} x0 {q.X0:0} b {q.B:0} pay r {q.PayRijit:0.000} e {q.PayEsnek:0.000} Vw {q.Vw:0.00} Ve {q.Ve:0.00}"));
            foreach (var e in h.Tumu)
            {
                sb.AppendLine($"[{e.Ad}] {e.Kesit} oran={e.Oran:0.000} {(e.Yeterli ? "YETERLİ" : "YETERSİZ")}");
                foreach (var k in e.Kontroller) sb.AppendLine($"    {k.Ad}: {k.Istem:0.###} / {k.Kapasite:0.###} {k.Birim} ({k.Kombinasyon}) → {k.Oran:0.000}");
            }
            sb.AppendLine($"Ankraj: {y.Ankrajlar.Count(a => !a.Cekme)} kayma + {y.Ankrajlar.Count(a => a.Cekme)} çekme; hatıl dışında {y.Ankrajlar.Count(a => !a.HatilUstunde)}");
            sb.AppendLine($"Panel: {y.Paneller.Count}, duvar çeliği {y.Paneller.Sum(p => p.Kg):0} kg");
            foreach (var u in h.Mim.Uyarilar.Concat(h.Tem?.Uyarilar ?? new()).Concat(h.Uyarilar)) sb.AppendLine("UYARI: " + u);
            foreach (var u in y.Notlar) sb.AppendLine("NOT: " + u);
            sb.AppendLine($"Süre {h.HesapSuresi:0} ms");
            return sb.ToString();
        }

        /// <summary>Mimari okuma denetimi: duvarlar ve boşluklar altlığın üstüne çizilir.</summary>
        internal static void OkumaPng(MimariPlan p, string png)
        {
            double olcek = Math.Min(2200 / (p.Gen + 5000), 3200 / (p.Boy + 5000));
            using var bmp = new Bitmap((int)((p.Gen + 5000) * olcek), (int)((p.Boy + 5000) * olcek));
            using var g = Graphics.FromImage(bmp); g.Clear(Color.White); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            PointF T(double x, double y) => new((float)((x + 2500) * olcek), (float)(bmp.Height - (y + 2500) * olcek));
            using var gri = new Pen(Color.FromArgb(170, 170, 170), 1);
            foreach (var c in p.Cizgiler) g.DrawLine(gri, T(c.X1, c.Y1), T(c.X2, c.Y2));
            using var f = new Font("Segoe UI", 9f);
            int no = 0;
            foreach (var d in p.Duvarlar)
            {
                no++;
                var parca = new List<(double, double)>(); double pr = 0;
                foreach (var b in d.Bosluklar.Where(z => z.Kapi)) { parca.Add((pr, b.S0)); pr = b.S1; }
                parca.Add((pr, d.Boy));
                using var fr = new SolidBrush(Color.FromArgb(110, d.Dis ? Color.RoyalBlue : Color.SeaGreen));
                foreach (var (a, b) in parca)
                {
                    var p1 = d.Yatay ? T(d.A0 + a, d.F1) : T(d.F0, d.A0 + b); var p2 = d.Yatay ? T(d.A0 + b, d.F0) : T(d.F1, d.A0 + a);
                    g.FillRectangle(fr, p1.X, p1.Y, p2.X - p1.X, p2.Y - p1.Y);
                }
                foreach (var b in d.Bosluklar)
                {
                    var p1 = d.Yatay ? T(d.A0 + b.S0, d.F1) : T(d.F0, d.A0 + b.S1); var p2 = d.Yatay ? T(d.A0 + b.S1, d.F0) : T(d.F1, d.A0 + b.S0);
                    using var pen = new Pen(b.Kapi ? Color.Red : Color.DarkOrange, 2.5f);
                    g.DrawRectangle(pen, p1.X, p1.Y, p2.X - p1.X, p2.Y - p1.Y);
                    g.DrawString($"{(b.Kapi ? "K" : "P")} {b.Gen / 10:0}x{b.Ust / 10:0}", f, b.Kapi ? Brushes.Red : Brushes.DarkOrange, p1.X + 2, p1.Y - 14);
                }
                var o = d.Yatay ? T((d.A0 + d.A1) / 2, d.Eksen) : T(d.Eksen, (d.A0 + d.A1) / 2);
                g.DrawString($"{no}{(d.Dis ? "D" : "İ")} {d.Kalinlik / 10:0.#}", f, Brushes.Black, o.X + 3, o.Y + 3);
            }
            bmp.Save(png);
        }

        internal static (PrefabrikGirdi G, MimariPlan Mim, TemelAltlik Tem) Yukle(string mimari, string temel, StringBuilder log)
        {
            var g = new PrefabrikGirdi { DwgYolu = mimari, TemelYolu = temel ?? "" };
            foreach (var s in KapakOku(g, mimari)) log?.AppendLine(s);
            Ata(g, Environment.GetEnvironmentVariable("PRF_TEST"));
            var mim = MimariPlan.Oku(mimari, g.DuvarKatmani, g.PlanNo);
            var tem = File.Exists(g.TemelYolu) ? TemelAltlik.Oku(g.TemelYolu) : null;
            return (g, mim, tem);
        }

        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length >= 3 && args[0] == "--oku")
            {
                var sb = new StringBuilder();
                try
                {
                    var p = MimariPlan.Oku(args[1], Environment.GetEnvironmentVariable("PRF_KATMAN"), int.TryParse(Environment.GetEnvironmentVariable("PRF_PLAN"), out var pn) ? pn : 0);
                    foreach (var s in p.Okunanlar) sb.AppendLine("OKUNDU: " + s);
                    foreach (var d in p.Duvarlar)
                    {
                        sb.AppendLine(FormattableString.Invariant($"{(d.Dis ? "DIS" : "IC ")} {(d.Yatay ? "Y" : "D")} eksen {d.Eksen:0} kal {d.Kalinlik:0} a {d.A0:0}..{d.A1:0} yon {d.DisYon}"));
                        foreach (var b in d.Bosluklar) sb.AppendLine(FormattableString.Invariant($"      {(b.Kapi ? "kapı" : "pencere")} {b.S0:0}..{b.S1:0} gen {b.Gen:0} üst {b.Ust:0} [{b.Kaynak}]"));
                    }
                    foreach (var s in p.Uyarilar) sb.AppendLine("UYARI: " + s);
                    OkumaPng(p, args[2]);
                }
                catch (Exception ex) { sb.AppendLine(ex.ToString()); }
                File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), sb.ToString());
                return 0;
            }
            // Doğrulama: CelikPrefabrik.exe --test <mimari.dwg> <cikti.pdf>   (PRF_TEMEL=<temel.dwg>, PRF_TEST="Ad=değer;…", PRF_ONER=1)
            if (args.Length >= 3 && args[0] == "--test")
            {
                var log = new StringBuilder();
                try
                {
                    var (g, mim, tem) = Yukle(args[1], Environment.GetEnvironmentVariable("PRF_TEMEL"), log);
                    if (Environment.GetEnvironmentVariable("PRF_ONER") == "3") { var sw3 = System.Diagnostics.Stopwatch.StartNew(); g = PrefabrikHesap.MinimumCoz(mim, tem, g, out var dg3, out int nh3, out bool ok3); log.AppendLine($"MİNİMUM ({nh3} hesap, {sw3.Elapsed.TotalSeconds:0} s, {(ok3 ? "yeterli" : "YETERSİZ")}): " + string.Join(" | ", dg3)); }
                    else if (Environment.GetEnvironmentVariable("PRF_ONER") == "2") { g = PrefabrikHesap.YetersizBuyut(mim, tem, g, out var dg2, out int nh); log.AppendLine($"YETERSİZ BÜYÜT ({nh} hesap): " + (dg2.Count == 0 ? "değişiklik yok" : string.Join(" | ", dg2))); }
                    else if (Environment.GetEnvironmentVariable("PRF_ONER") == "1") { g = PrefabrikHesap.Oner(mim, tem, g, out var dg); log.AppendLine("ÖNERİ: " + (dg.Count == 0 ? "değişiklik yok" : string.Join(" | ", dg))); }
                    var h = new PrefabrikHesap(mim, tem, g);
                    log.Append(Dokum(h));
                    CiktiYaz(h, args[2], log);
                }
                catch (Exception ex) { log.AppendLine(ex.ToString()); }
                File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), log.ToString());
                return 0;
            }
            // Kesit ve kafes çözücü doğrulaması: CelikPrefabrik.exe --dogrula <cikti.txt>
            if (args.Length >= 2 && args[0] == "--dogrula")
            {
                var sb = new StringBuilder(); var inv = CultureInfo.InvariantCulture;
                // dudaksız U: kapalı formül Cw = t·b³·a²·(3b + 2a) / (12·(6b + a)), kayma merkezi m = 3b² / (6b + a)
                var u = CKesit.Olustur(KesitTuru.U, 150, 50, 0, 2.0); double a = 148, b = 49, t = 2;
                double cwF = t * b * b * b * a * a * (3 * b + 2 * a) / (12 * (6 * b + a)), mF = 3 * b * b / (6 * b + a), xb = b * b / (2 * b + a);
                sb.AppendLine(string.Format(inv, "U150x50x2: Cw sayısal {0:0} / formül {1:0} (oran {2:0.0000}); x0 sayısal {3:0.00} / formül {4:0.00}; A {5:0.0} (beklenen {6:0.0})", u.Cw, cwF, u.Cw / cwF, u.X0, mF + xb, u.A, t * (a + 2 * b)));
                var c = CKesit.Olustur(KesitTuru.C, 89, 41, 11, 0.95); var s = Sac.Bul("S350GD");
                var pn = Dayanim.Pn(c, s, 3000, 1000, 1000); var mn = Dayanim.Mnx(c, s, 1000);
                sb.AppendLine(string.Format(inv, "C89x41x11x0.95: A {0:0.0} Ix {1:0} Iy {2:0} x0 {3:0.0} J {4:0.0} Cw {5:0}; Pn {6:0.0} kN ({7}), Ae {8:0.0}; Mn {9:0.000} kN·m ({10}), Se {11:0}; Fcrd basınç {12:0} eğilme {13:0} MPa", c.A, c.Ix, c.Iy, c.X0, c.J, c.Cw, pn.Pn / 1000, pn.Mod, pn.Ae, mn.Mn / 1e6, mn.Mod, mn.Se, Dayanim.Fcrd(c, false), Dayanim.Fcrd(c, true)));
                // kafes: üçgen, tepe yükü P = 10 kN, açıklık 4 m, yükseklik 1 m → alt başlık çekme = P/2·(2/1) = 10 kN, eğik çubuk basınç = P/2/sinθ = 11,18 kN
                var dg = new List<(double X, double Z)> { (0, 0), (4000, 0), (2000, 1000) };
                var cb = new List<(int I, int J, double EA)> { (0, 1, 2e7), (0, 2, 2e7), (1, 2, 2e7) };
                var F = new double[6]; F[5] = -10000;
                var (N, U) = Kafes.Coz(dg, cb, F, new[] { 0, 1, 3 });
                sb.AppendLine(string.Format(inv, "Kafes: alt başlık {0:0.0} N (beklenen 10000), eğik {1:0.0} / {2:0.0} N (beklenen −11180,3)", N[0], N[1], N[2]));
                File.WriteAllText(args[1], sb.ToString());
                return 0;
            }
            AnaUygulama(args);
            return 0;
        }

        static partial void CiktiYaz(PrefabrikHesap h, string pdf, StringBuilder log);
        static partial void AnaUygulama(string[] args);
    }
}
