using System.Diagnostics;
using System.Text;

namespace RaporBirlestir
{
    /// <summary>
    /// Proje kopyalama: bir bloğun (ör. A) tamamlanmış rapor PDF'leri ve çizim DWG'leri, adlarında ve içlerindeki
    /// blok adı yeni blokla (ör. B) değiştirilerek kopyalanır. Kaynak dosyalara dokunulmaz.
    /// PDF: <see cref="ProjeKopyalaPdf"/>. DWG: AutoCAD 2027 Core Console + RaporBirlestirAcad.dll (RBMETINDEGISTIR).
    /// </summary>
    internal static class ProjeKopyala
    {
        public sealed class Sonuc
        {
            public int Degisen;
            public readonly SortedDictionary<string, int> Ornekler = new(StringComparer.Ordinal);
            public readonly List<string> Uyarilar = new();
            public readonly List<string> Adaylar = new();   // RB_DOKUM=1 ile: blok adı geçen tüm yazılar (inceleme)

            public string Rapor(int enCok = 40)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"  {Degisen} yazı değişti");
                foreach (var (k, n) in Ornekler.Take(enCok)) sb.AppendLine($"    {k}{(n > 1 ? $"   ×{n}" : "")}");
                if (Ornekler.Count > enCok) sb.AppendLine($"    … {Ornekler.Count - enCok} farklı yazı daha");
                foreach (var u in Uyarilar.Distinct().Take(enCok)) sb.AppendLine("  UYARI " + u);
                foreach (var a in Adaylar) sb.AppendLine("  aday " + a);
                return sb.ToString().TrimEnd();
            }

            public string Ozet() =>
                (Degisen == 0 ? "içerikte blok adı bulunamadı" : $"{Degisen} yazı değişti") +
                (Uyarilar.Count > 0 ? $", {Uyarilar.Distinct().Count()} uyarı" : "");
        }

        public static Sonuc DosyaKopyala(string kaynak, string hedef, string eski, string yeni, Action<string> durum)
        {
            if (string.Equals(Path.GetFullPath(kaynak), Path.GetFullPath(hedef), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("hedef dosya kaynakla aynı");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(hedef))!);
            var uz = Path.GetExtension(kaynak).ToLowerInvariant();
            if (uz == ".pdf") return ProjeKopyalaPdf.Kopyala(kaynak, hedef, eski, yeni);
            if (uz == ".dwg") return DwgKopyala(kaynak, hedef, eski, yeni, durum);
            // Diğer dosyalar (ST4, docx …) yalnız yeni adla kopyalanır.
            File.Copy(kaynak, hedef, true);
            var s = new Sonuc();
            s.Uyarilar.Add("içerik değiştirilmedi (yalnız adı değişti)");
            return s;
        }

        // ------------------------------------------------------------ DWG

        public static string CoreConsole()
        {
            foreach (var y in new[] { "2027" })
            {
                var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Autodesk", "AutoCAD " + y, "accoreconsole.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }

        public static string AcadDll() => Path.Combine(AppContext.BaseDirectory, "RaporBirlestirAcad.dll");

        private static Sonuc DwgKopyala(string kaynak, string hedef, string eski, string yeni, Action<string> durum)
        {
            var acc = CoreConsole() ?? throw new InvalidOperationException("AutoCAD 2027 Core Console (accoreconsole.exe) bulunamadı");
            var dll = AcadDll();
            if (!File.Exists(dll)) throw new InvalidOperationException("RaporBirlestirAcad.dll programın yanında yok");

            var tmp = Path.Combine(Path.GetTempPath(), "RaporBirlestir", "kopya", Guid.NewGuid().ToString("N")[..12]);
            Directory.CreateDirectory(tmp);
            try
            {
                // Kaynağın kendisi açılmaz (kilit/.dwl dosyası oluşmasın): geçici kopya açılır, sonuç geçici adla kaydedilir.
                var calisma = Path.Combine(tmp, "kaynak.dwg");
                File.Copy(kaynak, calisma, true);
                File.SetAttributes(calisma, FileAttributes.Normal);
                var hedefGecici = Path.Combine(tmp, "hedef.dwg");
                var rapor = Path.Combine(tmp, "rapor.txt");
                var betik = Path.Combine(tmp, "is.scr");
                string L(string p) => p.Replace('\\', '/');
                // SECURELOAD geçici olarak 0 yapılır ve DLL yüklendikten sonra eski değerine döner (kullanıcı ayarı kalıcı değişmez).
                File.WriteAllText(betik, string.Join("\r\n", new[]
                {
                    "(setq rbsl (getvar \"SECURELOAD\"))",
                    "(setvar \"SECURELOAD\" 0)",
                    $"(command \"_.NETLOAD\" \"{L(dll)}\")",
                    "(setvar \"SECURELOAD\" rbsl)",
                    "RBMETINDEGISTIR",
                    "_.QUIT",
                    "_Y",
                    ""
                }), new UTF8Encoding(false));

                var psi = new ProcessStartInfo(acc)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = tmp,
                };
                foreach (var a in new[] { "/i", calisma, "/s", betik, "/l", "en-US" }) psi.ArgumentList.Add(a);
                psi.Environment["RB_ESKI"] = eski;
                psi.Environment["RB_YENI"] = yeni;
                psi.Environment["RB_HEDEF"] = hedefGecici;
                psi.Environment["RB_RAPOR"] = rapor;
                var cikti = new StringBuilder();
                using var p = new Process { StartInfo = psi };
                p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data.Replace("\0", "")); };
                p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (cikti) cikti.AppendLine(e.Data.Replace("\0", "")); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                var sw = Stopwatch.StartNew();
                while (!p.WaitForExit(1000))
                {
                    durum?.Invoke($"AutoCAD Core Console çalışıyor… {sw.Elapsed.TotalSeconds:0} sn");
                    if (sw.Elapsed.TotalMinutes > 10)
                    {
                        try { p.Kill(true); } catch { }
                        throw new TimeoutException("Core Console 10 dakikada bitmedi");
                    }
                }

                var s = new Sonuc();
                bool kaydedildi = false;
                if (File.Exists(rapor))
                    foreach (var satir in File.ReadAllLines(rapor, Encoding.UTF8))
                    {
                        var c = satir.Split('\t');
                        switch (c[0])
                        {
                            case "DEGISTI" when c.Length >= 3:
                                s.Degisen++;
                                var k = $"{c[1].Trim()}  →  {c[2].Trim()}";
                                s.Ornekler[k] = s.Ornekler.TryGetValue(k, out int n) ? n + 1 : 1;
                                break;
                            case "UYARI": s.Uyarilar.Add(string.Join(" ", c.Skip(1))); break;
                            case "ADAY": s.Adaylar.Add(string.Join("  |  ", c.Skip(1))); break;
                            case "KAYDEDILDI": kaydedildi = true; break;
                        }
                    }
                if (!kaydedildi || !File.Exists(hedefGecici))
                {
                    var son = cikti.ToString();
                    son = son.Length > 1500 ? son[^1500..] : son;
                    throw new InvalidOperationException("DWG kaydedilemedi." + (s.Uyarilar.Count > 0 ? " " + string.Join(" ", s.Uyarilar) : "") + "\n" + son);
                }
                File.Copy(hedefGecici, hedef, true);
                return s;
            }
            finally
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
        }
    }
}
