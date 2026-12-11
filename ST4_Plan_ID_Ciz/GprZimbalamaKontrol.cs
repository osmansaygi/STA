using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace ST4PlanIdCiz
{
    /// <summary>STA4CAD GPR "KOLON ZIMBALAMA KONTROLU" (mantar döşeme) bloğu: her kolonun tam kontrolü (yeterli olanlar dahil).</summary>
    public sealed class GprZimbalamaKontrol
    {
        public string Ad;
        public string KatKisa;
        public int KolonNo;
        public double D, d, Up, Fctd, Mx, My, GamX, GamY;
        public double Vdx, Vdy, Vpx, Vpy;
        public bool YeterX = true, YeterY = true;
        /// <summary>Donatı gerekirse: "28ø10/15", Asb ve donatılı dayanım.</summary>
        public string Donati;
        public double Asb, UpDis, UpDisGerekli, VpxDonatili, VpyDonatili;
        public bool DepremCarpanli;
        public bool Yeterli => YeterX && YeterY;
    }

    public static class GprZimbalamaKontrolParser
    {
        private static readonly Regex Baslik = new Regex(@"^\s*S(\S*?)-?(\d+)\s+KOLONU ZIMBALAMA KONTROLU", RegexOptions.IgnoreCase);
        private static readonly Regex DUp = new Regex(@"D\s*=\s*([\d.]+)\s*cm\s+d\s*=\s*([\d.]+)\s*cm\s+Up\s*=\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex Fctd = new Regex(@"fctd\s*=\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex MxMy = new Regex(@"^\s*Mx\s*=\s*(-?[\d.]+)\s+My\s*=\s*(-?[\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex Gam = new Regex(@"^\s*Yx\s*=\s*([\d.]+)\s+Yy\s*=\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex Vx = new Regex(@"^\s*Vxd\s*=\s*([\d.]+)\s*(?:\(t\))?\s*([<>])\s*Vp\s*=\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex Vy = new Regex(@"^\s*Vyd\s*=\s*([\d.]+)\s*(?:\(t\))?\s*([<>])\s*Vp\s*=\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex Don = new Regex(@"Zimbalama donatisi\s*:\s*(\d+)\D+?(\d+)\s*/\s*(\d+)\s*=\s*[\d.]+\s*>\s*Asb\s*=\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex Cevre = new Regex(@"Zimbalama cevresi\s*:\s*Up\s*=\s*([\d.]+)\s*>\s*([\d.]+)", RegexOptions.IgnoreCase);
        private static readonly Regex VpxD = new Regex(@"^\s*Vpx\s*=.*=\s*([\d.]+)\s*>", RegexOptions.IgnoreCase);
        private static readonly Regex VpyD = new Regex(@"^\s*Vpy\s*=.*=\s*([\d.]+)\s*>", RegexOptions.IgnoreCase);

        /// <summary>ST4 yanındaki GPR'deki mantar döşeme kolon zımbalama kontrolleri; GPR veya bölüm yoksa boş.</summary>
        public static List<GprZimbalamaKontrol> TryRead(string st4Path)
        {
            try
            {
                string gpr = Path.ChangeExtension(st4Path ?? string.Empty, ".GPR");
                if (!File.Exists(gpr)) gpr = Path.ChangeExtension(st4Path ?? string.Empty, ".gpr");
                if (!File.Exists(gpr)) return new List<GprZimbalamaKontrol>();
                WindowsAnsiEncodings.EnsureRegistered();
                return Parse(WindowsAnsiEncodings.ReadAllLines(gpr));
            }
            catch { return new List<GprZimbalamaKontrol>(); }
        }

        public static List<GprZimbalamaKontrol> Parse(IList<string> lines)
        {
            var list = new List<GprZimbalamaKontrol>();
            GprZimbalamaKontrol a = null;
            if (lines == null) return list;
            foreach (string ham in lines)
            {
                string s = ham ?? string.Empty;
                if (s.IndexOf("RADYE TEMEL KOLON ZIMBALAMA", StringComparison.OrdinalIgnoreCase) >= 0) break;
                Match m = Baslik.Match(s);
                if (m.Success)
                {
                    a = new GprZimbalamaKontrol
                    {
                        Ad = s.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)[0],
                        KatKisa = m.Groups[1].Value.Trim().TrimEnd('-'),
                        KolonNo = I(m.Groups[2].Value)
                    };
                    list.Add(a);
                    continue;
                }
                if (a == null) continue;
                if ((m = DUp.Match(s)).Success) { a.D = N(m.Groups[1].Value); a.d = N(m.Groups[2].Value); a.Up = N(m.Groups[3].Value); continue; }
                if (a.Fctd <= 0 && (m = Fctd.Match(s)).Success) a.Fctd = N(m.Groups[1].Value);
                if ((m = MxMy.Match(s)).Success) { a.Mx = N(m.Groups[1].Value); a.My = N(m.Groups[2].Value); continue; }
                if ((m = Gam.Match(s)).Success) { a.GamX = N(m.Groups[1].Value); a.GamY = N(m.Groups[2].Value); continue; }
                if ((m = Vx.Match(s)).Success) { a.Vdx = N(m.Groups[1].Value); a.YeterX = m.Groups[2].Value == "<"; a.Vpx = N(m.Groups[3].Value); continue; }
                if ((m = Vy.Match(s)).Success) { a.Vdy = N(m.Groups[1].Value); a.YeterY = m.Groups[2].Value == "<"; a.Vpy = N(m.Groups[3].Value); continue; }
                if ((m = Don.Match(s)).Success) { a.Donati = m.Groups[1].Value + "ø" + m.Groups[2].Value + "/" + m.Groups[3].Value; a.Asb = N(m.Groups[4].Value); continue; }
                if ((m = Cevre.Match(s)).Success) { a.UpDis = N(m.Groups[1].Value); a.UpDisGerekli = N(m.Groups[2].Value); continue; }
                if ((m = VpxD.Match(s)).Success) { a.VpxDonatili = N(m.Groups[1].Value); continue; }
                if ((m = VpyD.Match(s)).Success) { a.VpyDonatili = N(m.Groups[1].Value); continue; }
                if (s.IndexOf("Deprem tesirleri", StringComparison.OrdinalIgnoreCase) >= 0) a.DepremCarpanli = true;
            }
            return list;
        }

        private static int I(string s) { int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v); return v; }
        private static double N(string s) { double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v); return v; }
    }
}
