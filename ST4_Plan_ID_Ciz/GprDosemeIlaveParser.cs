using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace ST4PlanIdCiz
{
    /// <summary>GPR "DÖŞEME BETONARME HESAP SONUÇLARI" bir döşeme kaydı. As değerleri cm²/m (mesnette üst, açıklıkta alt).</summary>
    public sealed class GprDosemeAs
    {
        /// <summary>Kat kısaltması (DB-05 → "B", D1-03 → "1").</summary>
        public string Kat;
        public int No;
        public double KalinlikCm;
        public double XSol, XAc, XSag;
        public double YSol, YAc, YSag;
        public string Ad => "D" + Kat + "-" + No.ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// GPR döşeme betonarme tablosunun sayısal sütunlarını okur:
    /// ¡DB-02  X¡ Msol ¡ As ¡ Maç ¡ As ¡ Msağ ¡ As ¡ donatı ¡ ve altındaki ¡d=28cm Y¡ … satırı.
    /// </summary>
    public static class GprDosemeIlaveParser
    {
        private static readonly Regex XRx = new Regex(@"^\s*D([0-9A-Z]*)\s*-\s*(\d+)\s+X\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex YRx = new Regex(@"^\s*d\s*=\s*(\d+(?:[.,]\d+)?)\s*cm\s+Y\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex BaslikRx = new Regex(@"^\s*D.{1,2}EME\s+BETONARME\s+HESAP", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static List<GprDosemeAs> TryRead(string st4Path)
        {
            string gpr = Path.ChangeExtension(st4Path ?? string.Empty, ".GPR");
            if (!File.Exists(gpr)) gpr = Path.ChangeExtension(st4Path ?? string.Empty, ".gpr");
            if (!File.Exists(gpr)) return new List<GprDosemeAs>();
            try
            {
                WindowsAnsiEncodings.EnsureRegistered();
                return Parse(WindowsAnsiEncodings.ReadAllLines(gpr));
            }
            catch
            {
                return new List<GprDosemeAs>();
            }
        }

        public static List<GprDosemeAs> Parse(IList<string> lines)
        {
            var list = new List<GprDosemeAs>();
            if (lines == null) return list;
            int son = lines.Count;
            try
            {
                int radye = GprRadyeAyir.IlkRaporSatiri(lines);
                if (radye > 0) son = radye;
            }
            catch { }
            bool bolum = false;
            GprDosemeAs acik = null;
            for (int i = 0; i < son; i++)
            {
                string line = lines[i] ?? string.Empty;
                if (line.IndexOf("HESAP SONU", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("LG.LER.", StringComparison.OrdinalIgnoreCase) >= 0
                    || Regex.IsMatch(line, @"B.LG.LER.", RegexOptions.CultureInvariant))
                {
                    bolum = BaslikRx.IsMatch(line);
                    acik = null;
                    continue;
                }
                if (!bolum) continue;
                string[] h = Hucreler(line);
                if (h == null || h.Length < 7) continue;
                Match mx = XRx.Match(h[0]);
                if (mx.Success)
                {
                    acik = new GprDosemeAs
                    {
                        Kat = mx.Groups[1].Value.ToUpperInvariant(),
                        No = int.Parse(mx.Groups[2].Value, CultureInfo.InvariantCulture),
                        XSol = Sayi(h[2]), XAc = Sayi(h[4]), XSag = Sayi(h[6])
                    };
                    list.Add(acik);
                    continue;
                }
                Match my = YRx.Match(h[0]);
                if (my.Success && acik != null)
                {
                    acik.KalinlikCm = Sayi(my.Groups[1].Value);
                    acik.YSol = Sayi(h[2]); acik.YAc = Sayi(h[4]); acik.YSag = Sayi(h[6]);
                    acik = null;
                }
            }
            return list;
        }

        private static string[] Hucreler(string line)
        {
            if (line.Length < 3) return null;
            char ayrac = '\0';
            foreach (char c in new[] { '¡', '│', '|', '³' })
                if (line.IndexOf(c) >= 0) { ayrac = c; break; }
            if (ayrac == '\0') return null;
            string[] p = line.Split(ayrac);
            if (p.Length < 3) return null;
            var h = new string[p.Length - 2];
            Array.Copy(p, 1, h, 0, h.Length);
            return h;
        }

        private static double Sayi(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return 0;
            return double.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;
        }
    }
}
