using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Beykent.Proje
{
    /// <summary>Bir kaynağın (DWG, ST4, etüt…) bir alan için önerdiği değer.</summary>
    public sealed class KartAdayi
    {
        public string Deger = "", Kaynak = "", Ayrinti = "";
    }

    /// <summary>Kartta bir alan: geçerli değer, nereden geldiği, mühendis onayı ve kaynakların önerdiği adaylar.</summary>
    public sealed class KartAlani
    {
        public string Deger = "", Kaynak = "", Ayrinti = "";
        public bool Onay;
        public readonly List<KartAdayi> Adaylar = new List<KartAdayi>();
    }

    /// <summary>
    /// Proje kartı: proje klasöründeki PROJE.json. Bütün programların ortak kullandığı proje bilgisi
    /// (kimlik, taraflar, yapı, deprem, zemin, iklim) ve proje dosyalarının yolları.
    /// Programa özel girdiler (panel modeli, kazı payı…) kartta tutulmaz.
    /// </summary>
    public sealed class ProjeKarti
    {
        public const string DosyaAdi = "PROJE.json";
        /// <summary>2: taşıma gücü qt kPa yerine t/m² (11.12.2026); eski kart yüklenirken çevrilir.</summary>
        public const int GuncelSurum = 2;
        public const double TonKn = 9.80665;   // 1 t = 9,80665 kN
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static readonly CultureInfo Tr = new CultureInfo("tr-TR");

        /// <summary>Kart dosyasının tam yolu (…\PROJE.json).</summary>
        public string Yol = "";
        public string Klasor { get { return string.IsNullOrEmpty(Yol) ? "" : Path.GetDirectoryName(Yol); } }
        public DateTime Guncelleme = DateTime.MinValue;

        public readonly Dictionary<string, KartAlani> Alanlar = new Dictionary<string, KartAlani>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Bloğa özel değerler: blok adı → (anahtar → alan). Blokta olmayan alan ortak değerden okunur.</summary>
        public readonly Dictionary<string, Dictionary<string, KartAlani>> Bloklar = new Dictionary<string, Dictionary<string, KartAlani>>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Proje dosyaları (St4, MimariDwg, StatikDwg, ZeminEtudu): tam yol.</summary>
        public readonly Dictionary<string, string> Dosyalar = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Her kaynak dosyanın en son okunduğu andaki değişiklik zamanı (UTC, ISO). Dosya sonradan değişirse panel uyarır.</summary>
        public readonly Dictionary<string, string> DosyaZamanlari = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Mühendisin "kullanma" dediği daha yeni dosya (tam yol): aynı dosya yeniden önerilmez.</summary>
        public readonly Dictionary<string, string> Yoksayilan = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Mühendisin panelde elle seçtiği dosya türleri: otomatik güncelleme bunları kendiliğinden değiştirmez, sorar.</summary>
        public readonly HashSet<string> ElleSecilen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // ------------------------------------------------------------------ bloğa özel dosyalar ("St4@A", "StatikDwg@A", "MimariDwg@A")
        public static string DosyaAnahtari(string tur, string blok) { return string.IsNullOrEmpty(blok) ? tur : tur + "@" + blok; }
        public static string DosyaTuru(string anahtar) { int i = (anahtar ?? "").IndexOf((char)64); return i < 0 ? anahtar : anahtar.Substring(0, i); }
        public static string DosyaBlogu(string anahtar) { int i = (anahtar ?? "").IndexOf((char)64); return i < 0 ? "" : anahtar.Substring(i + 1); }
        /// <summary>Bloğun kendi dosyası; yoksa ortak dosya.</summary>
        public string BlokDosyasi(string tur, string blok) { string y = Dosya(DosyaAnahtari(tur, blok)); return y.Length > 0 ? y : Dosya(tur); }
        public void BlokEkle(string blok) { if (!string.IsNullOrEmpty(blok)) Sozluk(blok, true); }

        private static HashSet<string> BlokSozcukleri(string ad)
        {
            var sb = new StringBuilder();
            foreach (char c in (ad ?? "").ToUpper(new CultureInfo("tr-TR")))
                sb.Append(c == 'İ' || c == 'ı' ? 'I' : c == 'Ş' ? 'S' : c == 'Ğ' ? 'G' : c == 'Ü' ? 'U' : c == 'Ö' ? 'O' : c == 'Ç' ? 'C' : char.IsLetterOrDigit(c) ? c : ' ');
            var h = new HashSet<string>(sb.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            h.Remove("BLOK"); h.Remove("BLOGU"); h.Remove("BLOKU");
            return h;
        }

        /// <summary>Aynı bloğun farklı yazımı ("A", "A BLOK", "A BLOĞU") kartta varsa o ad döner; yoksa verilen ad.</summary>
        public string BlokAdi(string ad)
        {
            if (string.IsNullOrEmpty(ad) || Bloklar.ContainsKey(ad)) return ad;
            var h = BlokSozcukleri(ad);
            if (h.Count == 0) return ad;
            foreach (var b in Bloklar.Keys) if (BlokSozcukleri(b).SetEquals(h)) return b;
            // Dosya adındaki kısaltma ↔ kapaktaki ad: "GV" ↔ "GÜVENLİK K.", "OTP" ↔ "KAPALI OTOPARK" (tek eşleşme varsa)
            var es = Bloklar.Keys.Where(b => Kisaltma(h, BlokSozcukleri(b)) || Kisaltma(BlokSozcukleri(b), h)).ToList();
            return es.Count == 1 ? es[0] : ad;
        }

        private static bool Kisaltma(HashSet<string> kisa, HashSet<string> uzun)
        {
            if (kisa.Count != 1) return false;
            string k = kisa.First();
            if (k.Length < 2 || k.Length > 5) return false;
            foreach (var w in uzun)
            {
                if (w.Length <= k.Length || w[0] != k[0]) continue;
                int i = 0;
                foreach (char c in w) if (i < k.Length && c == k[i]) i++;
                if (i == k.Length) return true;
            }
            return false;
        }

        /// <summary>Kaynak dosya okundu: o anki değişiklik zamanı kaydedilir.</summary>
        public void DosyaOkundu(string anahtar)
        {
            string y = Dosya(anahtar);
            if (File.Exists(y)) DosyaZamanlari[anahtar] = File.GetLastWriteTimeUtc(y).ToString("o", Inv);
            else DosyaZamanlari.Remove(anahtar);
        }

        /// <summary>Kaynak dosya son okumadan sonra değişti mi (aynı adla üzerine kaydedilmiş)?</summary>
        public bool DosyaDegisti(string anahtar)
        {
            string y = Dosya(anahtar), s;
            DateTime t;
            if (!File.Exists(y) || !DosyaZamanlari.TryGetValue(anahtar, out s) || !DateTime.TryParse(s, Inv, DateTimeStyles.RoundtripKind, out t)) return false;
            return File.GetLastWriteTimeUtc(y) > t.ToUniversalTime().AddSeconds(2);
        }

        // ------------------------------------------------------------------ okuma
        private Dictionary<string, KartAlani> Sozluk(string blok, bool olustur)
        {
            if (string.IsNullOrEmpty(blok)) return Alanlar;
            Dictionary<string, KartAlani> d;
            if (!Bloklar.TryGetValue(blok, out d) && olustur) Bloklar[blok] = d = new Dictionary<string, KartAlani>(StringComparer.OrdinalIgnoreCase);
            return d;
        }

        /// <summary>Alanın kaydı (blokta doluysa bloğunki, değilse ortak); yoksa null.</summary>
        public KartAlani Alan(string anahtar, string blok = null)
        {
            KartAlani a;
            var d = Sozluk(blok, false);
            if (d != null && d != Alanlar && d.TryGetValue(anahtar, out a) && !string.IsNullOrEmpty(a.Deger)) return a;
            return Alanlar.TryGetValue(anahtar, out a) ? a : null;
        }

        /// <summary>Alanın değeri (yoksa boş metin). Sayısal alanlar nokta ondalıklıdır.</summary>
        public string Al(string anahtar, string blok = null)
        {
            var a = Alan(anahtar, blok);
            return a == null ? "" : a.Deger ?? "";
        }

        public bool Dolu(string anahtar, string blok = null) { return Al(anahtar, blok).Length > 0; }

        public double? Sayi(string anahtar, string blok = null)
        {
            double v;
            return SayiCoz(Al(anahtar, blok), out v) ? v : (double?)null;
        }

        /// <summary>Panelde ve raporlarda gösterim: sayısal alan virgül ondalıklı.</summary>
        public string Gosterim(string anahtar, string blok = null)
        {
            var t = AlanKatalogu.Bul(anahtar);
            string v = Al(anahtar, blok);
            double d;
            if (t != null && t.Sayi && SayiCoz(v, out d)) return d.ToString("0.#####", Tr);
            return v;
        }

        // ------------------------------------------------------------------ yazma
        /// <summary>Mühendisin elle yazdığı değer: doğrudan geçerli olur (kaynak "elle"), adaylar korunur.</summary>
        public void Yaz(string anahtar, string deger, string blok = null, string kaynak = Kaynaklar.Elle, string ayrinti = "")
        {
            deger = Bicimle(anahtar, deger);
            var d = Sozluk(blok, true);
            KartAlani a;
            if (!d.TryGetValue(anahtar, out a)) d[anahtar] = a = new KartAlani();
            if (Esit(anahtar, a.Deger, deger) && a.Deger.Length > 0) return;
            a.Deger = deger; a.Kaynak = deger.Length == 0 ? "" : kaynak; a.Ayrinti = ayrinti ?? ""; a.Onay = false;
        }

        /// <summary>
        /// Bir kaynağın önerisi. Alan boşsa değer olur; doluysa aday olarak kaydedilir (farklıysa çelişki görünür).
        /// Aynı kaynak yeniden okununca kendi adayını ve kendi koyduğu onaysız değeri günceller.
        /// Onaylı alana hiç dokunulmaz (mühendis onayı kaldırana kadar yeniden okunmaz).
        /// </summary>
        public void Oner(string anahtar, string deger, string kaynak, string ayrinti = "", string blok = null)
        {
            deger = Bicimle(anahtar, deger);
            if (deger.Length == 0) return;
            var d = Sozluk(blok, true);
            KartAlani a;
            if (!d.TryGetValue(anahtar, out a)) d[anahtar] = a = new KartAlani();
            if (a.Onay && a.Deger.Length > 0) return;   // onaylı alan yeniden okunmaz: ne değer ne aday değişir

            var eski = a.Adaylar.FirstOrDefault(x => x.Kaynak == kaynak);
            bool adayDegisti = eski == null || !Esit(anahtar, eski.Deger, deger);
            if (eski == null) a.Adaylar.Add(eski = new KartAdayi { Kaynak = kaynak });
            eski.Deger = deger; eski.Ayrinti = ayrinti ?? "";

            if (a.Deger.Length == 0) { a.Deger = deger; a.Kaynak = kaynak; a.Ayrinti = ayrinti ?? ""; a.Onay = false; return; }
            if (Esit(anahtar, a.Deger, deger)) return;
            if (a.Kaynak == kaynak && !a.Onay) { a.Deger = deger; a.Ayrinti = ayrinti ?? ""; return; }
        }

        /// <summary>Bir kaynağın bütün adaylarını siler (kaynak dosyası değiştirildiğinde).</summary>
        public void AdaylariSil(string kaynak, string blok = null)
        {
            foreach (var d in string.IsNullOrEmpty(blok) ? new[] { Alanlar }.Concat(Bloklar.Values) : new[] { Sozluk(blok, true) })
                foreach (var a in d.Values) a.Adaylar.RemoveAll(x => x.Kaynak == kaynak);
        }

        /// <summary>Çelişkide mühendisin seçtiği aday geçerli değer olur ve onaylanır.</summary>
        public void AdaySec(string anahtar, KartAdayi aday, string blok = null)
        {
            var a = Alan(anahtar, blok);
            if (a == null || aday == null) return;
            a.Deger = aday.Deger; a.Kaynak = aday.Kaynak; a.Ayrinti = aday.Ayrinti; a.Onay = true;
        }

        public void Onayla(string anahtar, bool onay, string blok = null)
        {
            var a = Alan(anahtar, blok);
            if (a != null && a.Deger.Length > 0) a.Onay = onay;
        }

        // ------------------------------------------------------------------ durum
        /// <summary>Onaylanmamış alanda, geçerli değerden farklı bir aday var mı?</summary>
        public bool Celiski(string anahtar, string blok = null)
        {
            var a = Alan(anahtar, blok);
            if (a == null || a.Onay || a.Deger.Length == 0) return false;
            return a.Adaylar.Any(x => !Esit(anahtar, x.Deger, a.Deger));
        }

        public bool Eksik(string anahtar, string blok = null)
        {
            var t = AlanKatalogu.Bul(anahtar);
            if (t == null || !t.Zorunlu || Dolu(anahtar, blok)) return false;
            // Bloğa özel alan (kat adedi…) ortak görünümde, her blokta doluysa eksik sayılmaz
            if (string.IsNullOrEmpty(blok) && t.BlokOzel && Bloklar.Count > 0 && Bloklar.Keys.All(b => Dolu(anahtar, b))) return false;
            return true;
        }

        public List<string> Eksikler(string blok = null) { return AlanKatalogu.Alanlar.Where(t => Eksik(t.Anahtar, blok)).Select(t => t.Anahtar).ToList(); }
        public List<string> Celiskiler(string blok = null) { return AlanKatalogu.Alanlar.Where(t => Celiski(t.Anahtar, blok)).Select(t => t.Anahtar).ToList(); }
        public int DoluSayisi(string blok = null) { return AlanKatalogu.Alanlar.Count(t => Dolu(t.Anahtar, blok)); }
        public int OnayliSayisi(string blok = null) { return AlanKatalogu.Alanlar.Count(t => { var a = Alan(t.Anahtar, blok); return a != null && a.Onay && a.Deger.Length > 0; }); }

        /// <summary>Dosya yolu (kayıtlı ve diskte varsa), yoksa boş.</summary>
        public string Dosya(string anahtar)
        {
            string y;
            return Dosyalar.TryGetValue(anahtar, out y) && !string.IsNullOrEmpty(y) ? y : "";
        }

        // ------------------------------------------------------------------ karşılaştırma / biçim
        public static bool SayiCoz(string s, out double v)
        {
            v = 0;
            s = (s ?? "").Trim();
            if (s.Length == 0) return false;
            // "1.120,50" (TR) → 1120.50 ; "0,483" → 0.483 ; "0.483" → 0.483
            if (s.Contains(",")) s = s.Replace(".", "").Replace(',', '.');
            return double.TryParse(s, NumberStyles.Float, Inv, out v);
        }

        private static string Sade(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in (s ?? "").ToUpper(Tr))
            {
                char d = c;
                switch (c)
                {
                    case 'İ': case 'I': case 'ı': case 'Î': d = 'I'; break;
                    case 'Ş': d = 'S'; break;
                    case 'Ğ': d = 'G'; break;
                    case 'Ü': case 'Û': d = 'U'; break;
                    case 'Ö': d = 'O'; break;
                    case 'Ç': d = 'C'; break;
                    case 'Â': d = 'A'; break;
                }
                if (char.IsLetterOrDigit(d)) sb.Append(d);
            }
            return sb.ToString();
        }

        /// <summary>İki değer aynı mı? Sayısal alanda %1 tolerans (0,4829 ≈ 0,483); metinde büyük/küçük harf, boşluk ve noktalama önemsiz.</summary>
        public static bool Esit(string anahtar, string a, string b)
        {
            a = (a ?? "").Trim(); b = (b ?? "").Trim();
            if (a.Length == 0 || b.Length == 0) return a.Length == b.Length;
            var t = AlanKatalogu.Bul(anahtar);
            double x, y;
            if (t != null && t.Sayi && SayiCoz(a, out x) && SayiCoz(b, out y))
            {
                // Spektral ivme katsayıları: harita çıktısı 3 haneye yuvarlar, ST4 yuvarlamaz (0,176 ↔ 0,178) → %2 + 0,003
                bool ivme = anahtar.StartsWith("Deprem.S", StringComparison.OrdinalIgnoreCase) || anahtar.Equals("Deprem.Pga", StringComparison.OrdinalIgnoreCase);
                return Math.Abs(x - y) <= (ivme ? 0.02 : 0.01) * Math.Max(Math.Abs(x), Math.Abs(y)) + (ivme ? 0.003 : 1e-9);
            }
            return Sade(a) == Sade(b);
        }

        /// <summary>Kartta saklanacak biçim: sayı nokta ondalıklı, metin tanımdaki yazıma göre.</summary>
        public static string Bicimle(string anahtar, string deger)
        {
            deger = System.Text.RegularExpressions.Regex.Replace((deger ?? "").Trim(), @"\s+", " ");
            if (deger.Length == 0) return "";
            var t = AlanKatalogu.Bul(anahtar);
            if (t == null) return deger;
            double v;
            if (t.Sayi) return SayiCoz(deger, out v) ? v.ToString("0.######", Inv) : deger;
            if (t.Yazim == 1) return Tr.TextInfo.ToTitleCase(deger.ToLower(Tr));
            if (t.Yazim == 2) return deger.ToUpper(Tr);
            return deger;
        }

        // ------------------------------------------------------------------ dosya
        public static string KartYolu(string klasor) { return Path.Combine(klasor, DosyaAdi); }

        /// <summary>
        /// Verilen dosya ya da klasörün kartını bulur: önce kendi klasörü, sonra en çok 3 üst klasör.
        /// Bulunamazsa null (program bugünkü gibi kartsız çalışır).
        /// </summary>
        public static ProjeKarti Bul(string dosyaVeyaKlasor)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(dosyaVeyaKlasor)) return null;
                string k = Directory.Exists(dosyaVeyaKlasor) ? dosyaVeyaKlasor : Path.GetDirectoryName(Path.GetFullPath(dosyaVeyaKlasor));
                for (int i = 0; i < 4 && !string.IsNullOrEmpty(k); i++)
                {
                    string y = KartYolu(k);
                    if (File.Exists(y)) return Yukle(y);
                    k = Path.GetDirectoryName(k);
                }
            }
            catch { }
            return null;
        }

        public static ProjeKarti Yeni(string klasor) { return new ProjeKarti { Yol = KartYolu(klasor) }; }

        public static ProjeKarti Yukle(string yol)
        {
            var k = new ProjeKarti { Yol = Path.GetFullPath(yol) };
            var kok = MiniJson.Coz(File.ReadAllText(yol, Encoding.UTF8)) as Dictionary<string, object>;
            if (kok == null) throw new FormatException("PROJE.json okunamadı: kök nesne yok.");
            DateTime t;
            if (DateTime.TryParse(M(kok, "guncelleme"), Inv, DateTimeStyles.RoundtripKind, out t)) k.Guncelleme = t;
            var ds = N(kok, "dosyalar");
            if (ds != null)
                foreach (var kv in ds)
                {
                    string v = kv.Value as string ?? "";
                    if (v.Length > 0 && !Path.IsPathRooted(v)) v = Path.GetFullPath(Path.Combine(k.Klasor, v));
                    k.Dosyalar[kv.Key] = v;
                }
            var dz = N(kok, "dosyaZamani");
            if (dz != null) foreach (var kv in dz) k.DosyaZamanlari[kv.Key] = kv.Value as string ?? "";
            var dy = N(kok, "yoksayilan");
            if (dy != null)
                foreach (var kv in dy)
                {
                    string v = kv.Value as string ?? "";
                    if (v.Length > 0 && !Path.IsPathRooted(v)) v = Path.GetFullPath(Path.Combine(k.Klasor, v));
                    k.Yoksayilan[kv.Key] = v;
                }
            object es;
            if (kok.TryGetValue("elleSecilen", out es) && es is List<object>) foreach (var o in (List<object>)es) if (o is string) k.ElleSecilen.Add((string)o);
            AlanlariOku(N(kok, "alanlar"), k.Alanlar);
            var bl = N(kok, "bloklar");
            if (bl != null)
                foreach (var kv in bl)
                {
                    var d = new Dictionary<string, KartAlani>(StringComparer.OrdinalIgnoreCase);
                    AlanlariOku(kv.Value as Dictionary<string, object>, d);
                    k.Bloklar[kv.Key] = d;
                }
            foreach (var a in k.Dosyalar.Keys.ToList()) k.BlokEkle(DosyaBlogu(a));   // yalnız dosyası olan blok da görünür
            // Sürüm 1 kartlarda qt kPa idi → t/m²
            object sr; double surum = kok.TryGetValue("surum", out sr) && sr is double ? (double)sr : 1;
            if (surum < 2)
                foreach (var d in new[] { k.Alanlar }.Concat(k.Bloklar.Values))
                {
                    KartAlani q;
                    if (!d.TryGetValue("Zemin.Qt", out q)) continue;
                    Func<string, string> cev = s => { double v; return SayiCoz(s, out v) ? Math.Round(v / TonKn, 2).ToString("0.######", Inv) : s; };
                    q.Deger = cev(q.Deger);
                    foreach (var x in q.Adaylar) x.Deger = cev(x.Deger);
                }
            return k;
        }

        public void Kaydet()
        {
            if (string.IsNullOrEmpty(Yol)) throw new InvalidOperationException("Kart yolu belirsiz.");
            Guncelleme = DateTime.Now;
            var kok = new Dictionary<string, object>();
            kok["surum"] = GuncelSurum;
            kok["guncelleme"] = Guncelleme.ToString("yyyy-MM-ddTHH:mm:ss", Inv);
            var ds = new Dictionary<string, object>();
            foreach (var kv in Dosyalar)
                if (!string.IsNullOrEmpty(kv.Value)) ds[kv.Key] = Goreli(kv.Value);
            kok["dosyalar"] = ds;
            var dz = new Dictionary<string, object>();
            foreach (var kv in DosyaZamanlari) if (Dosya(kv.Key).Length > 0) dz[kv.Key] = kv.Value;
            if (dz.Count > 0) kok["dosyaZamani"] = dz;
            var dy = new Dictionary<string, object>();
            foreach (var kv in Yoksayilan) if (!string.IsNullOrEmpty(kv.Value)) dy[kv.Key] = Goreli(kv.Value);
            if (dy.Count > 0) kok["yoksayilan"] = dy;
            if (ElleSecilen.Count > 0) kok["elleSecilen"] = ElleSecilen.ToList();
            kok["alanlar"] = AlanlariYaz(Alanlar);
            var bl = new Dictionary<string, object>();
            foreach (var kv in Bloklar)
            {
                // Değeri ortakla aynı blok da yazılır: yoksa mimarideki bloklar kart yeniden açılınca kaybolur.
                bl[kv.Key] = AlanlariYaz(kv.Value);
            }
            kok["bloklar"] = bl;

            Directory.CreateDirectory(Klasor);
            string gecici = Yol + ".tmp";
            File.WriteAllText(gecici, MiniJson.Yaz(kok) + "\n", new UTF8Encoding(false));
            if (File.Exists(Yol)) File.Delete(Yol);
            File.Move(gecici, Yol);
        }

        /// <summary>Kart klasörünün altındaki dosyalar göreli yazılır: proje klasörü taşınınca kart bozulmaz.</summary>
        private string Goreli(string yol)
        {
            try
            {
                string kok = Path.GetFullPath(Klasor).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                string tam = Path.GetFullPath(yol);
                if (tam.StartsWith(kok, StringComparison.OrdinalIgnoreCase)) return tam.Substring(kok.Length);
            }
            catch { }
            return yol;
        }

        private static Dictionary<string, object> N(Dictionary<string, object> d, string k)
        {
            object o;
            return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null;
        }

        private static string M(Dictionary<string, object> d, string k)
        {
            object o;
            return d != null && d.TryGetValue(k, out o) && o != null ? Convert.ToString(o, Inv) : "";
        }

        private static void AlanlariOku(Dictionary<string, object> kaynak, Dictionary<string, KartAlani> hedef)
        {
            if (kaynak == null) return;
            foreach (var kv in kaynak)
            {
                var o = kv.Value as Dictionary<string, object>;
                if (o == null) continue;
                var a = new KartAlani { Deger = M(o, "deger"), Kaynak = M(o, "kaynak"), Ayrinti = M(o, "ayrinti") };
                object onay;
                a.Onay = o.TryGetValue("onay", out onay) && onay is bool && (bool)onay;
                object ad;
                if (o.TryGetValue("adaylar", out ad) && ad is List<object>)
                    foreach (var x in (List<object>)ad)
                    {
                        var xo = x as Dictionary<string, object>;
                        if (xo != null) a.Adaylar.Add(new KartAdayi { Deger = M(xo, "deger"), Kaynak = M(xo, "kaynak"), Ayrinti = M(xo, "ayrinti") });
                    }
                hedef[kv.Key] = a;
            }
        }

        private static Dictionary<string, object> AlanlariYaz(Dictionary<string, KartAlani> kaynak)
        {
            var d = new Dictionary<string, object>();
            // Katalog sırasıyla, sonra katalogda olmayanlar (ileri sürüm alanları korunur)
            var sira = AlanKatalogu.Alanlar.Select(t => t.Anahtar).Where(kaynak.ContainsKey)
                .Concat(kaynak.Keys.Where(k => AlanKatalogu.Bul(k) == null)).ToList();
            foreach (var k in sira)
            {
                var a = kaynak[k];
                if (a.Deger.Length == 0 && a.Adaylar.Count == 0) continue;
                var o = new Dictionary<string, object>();
                o["deger"] = a.Deger; o["kaynak"] = a.Kaynak;
                if (!string.IsNullOrEmpty(a.Ayrinti)) o["ayrinti"] = a.Ayrinti;
                o["onay"] = a.Onay;
                if (a.Adaylar.Count > 0)
                    o["adaylar"] = a.Adaylar.Select(x =>
                    {
                        var xo = new Dictionary<string, object>();
                        xo["deger"] = x.Deger; xo["kaynak"] = x.Kaynak;
                        if (!string.IsNullOrEmpty(x.Ayrinti)) xo["ayrinti"] = x.Ayrinti;
                        return (object)xo;
                    }).ToList();
                d[k] = o;
            }
            return d;
        }
    }
}
