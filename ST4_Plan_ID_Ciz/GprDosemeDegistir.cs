using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// GPRDOSEMEDEGISTIR çekirdeği (AutoCAD'den bağımsız): mantar çözümlü GPR'nin seçilen katlarındaki
    /// "DÖŞEME BETONARME HESAP SONUÇLARI" satırlarını ikinci (kirişli) çözümün GPR'sindeki aynı katın
    /// satırlarıyla değiştirir. Bölüm sayfaları aynı başlık/sütun düzeniyle yeniden dizilir; sayfa sayısı
    /// değişirse sonraki sayfaların numarası (sayfa işareti "N,grafik,yazı" + "SAYFA: N") ve yandaki .IDX
    /// içindekiler kayıtları kaydırılır. Bölüm dışındaki satırların baytlarına dokunulmaz.
    /// </summary>
    internal static class GprDosemeDegistir
    {
        private static readonly Regex RxYaziKoord = new Regex(@"^(-?\d+),(-?\d+),(-?\d+),(-?\d+),(-?\d+),(-?\d+)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex RxSayfaIsaret = new Regex(@"^(\d+),(\d+),(\d+)$", RegexOptions.CultureInvariant);
        private static readonly Regex RxBaslik = new Regex(@"^\s*D.{1,3}EME BETONARME HESAP SONU",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        /// <summary>X satırı: "¡DB-01  X¡", "¡D2B-01  X¡", V15 "¡DB-01     X¡", tiresiz çok bodrumlu "¡D4B01  X¡" / "¡D101   X¡".</summary>
        private static readonly Regex RxXSatiri = new Regex(@"^.\s*(D[0-9A-Za-z\-]+?)\s*X¡",
            RegexOptions.CultureInvariant);

        [ThreadStatic] private static List<string> _katKodlari;

        /// <summary>Döşeme adından kat kodu: "D2B-01" → "2B", "DB-01" → "B", "D4B01" → "4B", "D101" → "1".</summary>
        internal static string KatKodu(string id, IList<string> katKodlari)
        {
            if (string.IsNullOrEmpty(id) || id.Length < 2) return string.Empty;
            string s = id.Substring(1).ToUpperInvariant();
            int tire = s.IndexOf('-');
            if (tire >= 0) return s.Substring(0, tire);
            if (katKodlari != null)
            {
                foreach (string k in katKodlari) // uzundan kısaya
                {
                    if (s.Length > k.Length && s.StartsWith(k, StringComparison.Ordinal)
                        && s.Substring(k.Length).All(char.IsDigit))
                        return k;
                }
            }
            var m = Regex.Match(s, @"^(\d*[A-Z]+)\d+$", RegexOptions.CultureInvariant);
            if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(s, @"^(\d+)\d\d$", RegexOptions.CultureInvariant);
            if (m.Success) return m.Groups[1].Value;
            return s;
        }
        private static readonly Regex RxSayfaNo = new Regex(@"^(\s*SAYFA\s*:\s*)(\d+)(\s*)$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>Tek döşeme kaydı: X (+Y) satırlarının ham baytları (satır sonu hariç).</summary>
        internal sealed class Giris
        {
            public string Id;
            public string Kat;
            public List<byte[]> Satirlar = new List<byte[]>();
        }

        internal sealed class Kayit
        {
            /// <summary>Yazı kaydında koordinat satırı; grafik/işaret kaydında tek satır.</summary>
            public int Satir;
            public bool Yazi;
            public int Y;
            public int Boyut;
            public string Metin;
        }

        internal sealed class Sayfa
        {
            public int IsaretSatir;
            public int Bitis; // dahil değil
            public int No;
            public List<Kayit> Kayitlar = new List<Kayit>();
        }

        /// <summary>Okunmuş GPR ve döşeme betonarme bölümü.</summary>
        internal sealed class GprDosya
        {
            public string Yol;
            public Encoding Kodlama;
            public bool Utf8;
            public List<byte[]> Satirlar; // '\n' ile bölünmüş; '\r' satırda kalır
            internal List<Sayfa> Sayfalar;
            public int IlkBolumSayfa = -1;  // Sayfalar dizini
            public int SonBolumSayfa = -1;
            public List<Giris> Girisler = new List<Giris>();
            public string TabloBasligi;     // "¡Döşeme  ¡  Msol ..." satırı (sürüm uyumu)
            public int SatirUzunlugu;       // X satırı karakter uzunluğu
            public int SatirAdim = 30;
            public int IlkGovdeY;
            public int SonKapanisY;         // bir sayfadaki en büyük kapanış (└) y
            public int XKoord;
            public string KoordKuyruk;      // ",0,0,8,1"

            public int IlkSayfaNo => Sayfalar[IlkBolumSayfa].No;
            public int SonSayfaNo => Sayfalar[SonBolumSayfa].No;
            public int BolumSayfaSayisi => SonBolumSayfa - IlkBolumSayfa + 1;

            /// <summary>Kat kodları ilk görülme sırasıyla ve döşeme sayıları.</summary>
            public List<(string kat, int adet)> Katlar()
            {
                var sira = new List<(string, int)>();
                var idx = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var g in Girisler)
                {
                    if (!idx.TryGetValue(g.Kat, out int i))
                    {
                        idx[g.Kat] = sira.Count;
                        sira.Add((g.Kat, 1));
                    }
                    else sira[i] = (sira[i].Item1, sira[i].Item2 + 1);
                }
                return sira;
            }

            internal string Coz(int satir)
            {
                byte[] b = Satirlar[satir];
                int n = b.Length;
                if (n > 0 && b[n - 1] == (byte)'\r') n--;
                return Kodlama.GetString(b, 0, n);
            }
        }

        internal sealed class Sonuc
        {
            public byte[] YeniGpr;
            public int EskiSayfa;
            public int YeniSayfa;
            public int Kayma => YeniSayfa - EskiSayfa;
            public int IlkSayfaNo;
            public int EskiSonSayfaNo;
            public List<string> Rapor = new List<string>();
        }

        // ───────────────────────────── okuma ─────────────────────────────

        /// <param name="katKodlari">ST4 kat kısa adlarından kat kodları ("B", "2B", "Z", "1"…); tiresiz
        /// döşeme adlarını (D101, D4B01) ayırmak için. Null ise harfli kodda harfe, rakamlı kodda son iki haneye kadar.</param>
        public static GprDosya Oku(string yol, out string hata, ICollection<string> katKodlari = null)
        {
            hata = null;
            _katKodlari = katKodlari?.Where(k => !string.IsNullOrEmpty(k)).Select(k => k.ToUpperInvariant())
                .Distinct().OrderByDescending(k => k.Length).ToList();
            if (string.IsNullOrEmpty(yol) || !File.Exists(yol))
            {
                hata = "GPR dosyasi yok: " + yol;
                return null;
            }
            byte[] b = File.ReadAllBytes(yol);
            var d = new GprDosya { Yol = yol };
            d.Utf8 = Utf8Mi(b);
            if (d.Utf8) d.Kodlama = new UTF8Encoding(false);
            else if (!WindowsAnsiEncodings.TryGet(1254, out d.Kodlama))
            {
                hata = "Windows-1254 kodlamasi yuklenemedi.";
                return null;
            }
            d.Satirlar = Bol(b);
            d.Sayfalar = SayfalaraAyir(d);
            if (d.Sayfalar.Count == 0)
            {
                hata = Path.GetFileName(yol) + ": GPR sayfa isareti bulunamadi.";
                return null;
            }
            for (int p = 0; p < d.Sayfalar.Count; p++)
            {
                if (!BolumSayfasi(d.Sayfalar[p])) continue;
                if (d.IlkBolumSayfa < 0) d.IlkBolumSayfa = p;
                else if (d.SonBolumSayfa != p - 1)
                {
                    hata = Path.GetFileName(yol) + ": DOSEME BETONARME bolumu birden fazla yerde; desteklenmiyor.";
                    return null;
                }
                d.SonBolumSayfa = p;
            }
            if (d.IlkBolumSayfa < 0)
            {
                hata = Path.GetFileName(yol) + ": DOSEME BETONARME HESAP SONUCLARI bolumu yok.";
                return null;
            }
            if (!GovdeOku(d, out hata))
            {
                hata = Path.GetFileName(yol) + ": " + hata;
                return null;
            }
            return d;
        }

        private static bool Utf8Mi(byte[] b)
        {
            bool yuksek = false;
            foreach (byte x in b) { if (x >= 0x80) { yuksek = true; break; } }
            if (!yuksek) return false;
            try
            {
                new UTF8Encoding(false, true).GetString(b);
                return true;
            }
            catch (DecoderFallbackException) { return false; }
        }

        private static List<byte[]> Bol(byte[] b)
        {
            var l = new List<byte[]>();
            int s = 0;
            for (int i = 0; i < b.Length; i++)
            {
                if (b[i] != (byte)'\n') continue;
                l.Add(Kes(b, s, i - s));
                s = i + 1;
            }
            l.Add(Kes(b, s, b.Length - s)); // son satır (boş olabilir)
            return l;
        }

        private static byte[] Kes(byte[] b, int s, int n)
        {
            var r = new byte[n];
            Buffer.BlockCopy(b, s, r, 0, n);
            return r;
        }

        private static List<Sayfa> SayfalaraAyir(GprDosya d)
        {
            var sayfalar = new List<Sayfa>();
            Sayfa cur = null;
            int n = d.Satirlar.Count;
            for (int i = 0; i < n; i++)
            {
                string t = d.Coz(i);
                var mk = RxYaziKoord.Match(t);
                if (mk.Success && i + 1 < n)
                {
                    cur?.Kayitlar.Add(new Kayit
                    {
                        Satir = i,
                        Yazi = true,
                        Y = int.Parse(mk.Groups[2].Value, CultureInfo.InvariantCulture),
                        Boyut = int.Parse(mk.Groups[5].Value, CultureInfo.InvariantCulture),
                        Metin = d.Coz(i + 1)
                    });
                    i++;
                    continue;
                }
                // Sayfa işareti "N,grafik,yazı": N ≥ 1 ve önceki sayfadan büyük (sayfa sonundaki "0,0,0" kaydı işaret değil).
                var mp = RxSayfaIsaret.Match(t);
                int no = mp.Success ? int.Parse(mp.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
                if (mp.Success && no >= 1 && (cur == null || (no > cur.No && no <= cur.No + 5)))
                {
                    if (cur != null) cur.Bitis = i;
                    cur = new Sayfa { IsaretSatir = i, No = no };
                    sayfalar.Add(cur);
                    continue;
                }
                cur?.Kayitlar.Add(new Kayit { Satir = i, Yazi = false });
            }
            if (cur != null) cur.Bitis = n;
            return sayfalar;
        }

        private static bool BolumSayfasi(Sayfa s)
        {
            foreach (var k in s.Kayitlar)
            {
                if (!k.Yazi || k.Boyut != -10 || k.Y != 150) continue;
                return RxBaslik.IsMatch(k.Metin) && k.Metin.IndexOf("MANTAR", StringComparison.OrdinalIgnoreCase) < 0;
            }
            return false;
        }

        private static int BaslikKaydi(Sayfa s)
        {
            for (int i = 0; i < s.Kayitlar.Count; i++)
            {
                var k = s.Kayitlar[i];
                if (k.Yazi && k.Boyut == -10 && k.Y == 150 && RxBaslik.IsMatch(k.Metin)) return i;
            }
            return -1;
        }

        private static char Ilk(string s) => string.IsNullOrEmpty(s) ? '\0' : s[0];

        /// <summary>Bölüm sayfalarındaki tablo gövdesini döşeme kayıtlarına ayırır ve düzeni doğrular.</summary>
        private static bool GovdeOku(GprDosya d, out string hata)
        {
            hata = null;
            for (int p = d.IlkBolumSayfa; p <= d.SonBolumSayfa; p++)
            {
                var s = d.Sayfalar[p];
                int bi = BaslikKaydi(s);
                if (bi < 0) { hata = "sayfa " + s.No + ": baslik okunamadi."; return false; }
                // Başlıktan sonra 4 tablo başı satırı: ┌, "Döşeme", "no", ├
                if (bi + 4 >= s.Kayitlar.Count) { hata = "sayfa " + s.No + ": tablo basi eksik."; return false; }
                for (int j = bi + 1; j <= bi + 4; j++)
                {
                    if (!s.Kayitlar[j].Yazi) { hata = "sayfa " + s.No + ": tablo basinda grafik kaydi."; return false; }
                }
                if (Ilk(s.Kayitlar[bi + 1].Metin) != 'Ú' || Ilk(s.Kayitlar[bi + 4].Metin) != 'Ã')
                {
                    hata = "sayfa " + s.No + ": tablo basi beklenen cizgilerle baslamiyor.";
                    return false;
                }
                if (p == d.IlkBolumSayfa)
                {
                    d.TabloBasligi = s.Kayitlar[bi + 2].Metin.TrimEnd();
                    string koord = d.Coz(s.Kayitlar[bi + 4].Satir);
                    var mk = RxYaziKoord.Match(koord);
                    d.XKoord = int.Parse(mk.Groups[1].Value, CultureInfo.InvariantCulture);
                    d.KoordKuyruk = koord.Substring(koord.IndexOf(',', koord.IndexOf(',') + 1));
                    d.IlkGovdeY = s.Kayitlar[bi + 4].Y + d.SatirAdim;
                }
                if (s.Kayitlar[bi + 4].Y + d.SatirAdim != d.IlkGovdeY)
                {
                    hata = "sayfa " + s.No + ": tablo baslangic satiri farkli.";
                    return false;
                }

                Giris cur = null;
                bool kapandi = false;
                int beklenenY = d.IlkGovdeY;
                for (int j = bi + 5; j < s.Kayitlar.Count; j++)
                {
                    var k = s.Kayitlar[j];
                    if (kapandi)
                    {
                        if (k.Yazi && !string.IsNullOrWhiteSpace(k.Metin))
                        {
                            hata = "sayfa " + s.No + ": tablo bitiminden sonra ayni sayfada baska yazi var (desteklenmiyor).";
                            return false;
                        }
                        continue;
                    }
                    if (!k.Yazi)
                    {
                        hata = "sayfa " + s.No + ": tablo govdesinde grafik kaydi.";
                        return false;
                    }
                    if (k.Y != beklenenY)
                    {
                        hata = "sayfa " + s.No + ": satir araligi " + d.SatirAdim + " degil (y=" + k.Y + ").";
                        return false;
                    }
                    beklenenY += d.SatirAdim;
                    char c = Ilk(k.Metin);
                    if (c == 'Ã' || c == 'À') // ├ ayırıcı / └ kapanış
                    {
                        if (cur == null && c == 'À' && k.Y == d.IlkGovdeY)
                        {
                            hata = "sayfa " + s.No + ": doseme tablosu bos.";
                            return false;
                        }
                        if (cur == null) { hata = "sayfa " + s.No + ": bos doseme kaydi."; return false; }
                        d.Girisler.Add(cur);
                        cur = null;
                        if (c == 'À')
                        {
                            kapandi = true;
                            if (k.Y > d.SonKapanisY) d.SonKapanisY = k.Y;
                        }
                        continue;
                    }
                    byte[] metin = d.Satirlar[k.Satir + 1];
                    if (cur == null)
                    {
                        var mx = RxXSatiri.Match(k.Metin);
                        if (!mx.Success)
                        {
                            hata = "sayfa " + s.No + ": doseme satiri okunamadi: " + k.Metin.Trim();
                            return false;
                        }
                        string id = mx.Groups[1].Value.ToUpperInvariant();
                        cur = new Giris { Id = id, Kat = KatKodu(id, _katKodlari) };
                        if (d.SatirUzunlugu == 0) d.SatirUzunlugu = k.Metin.Length;
                    }
                    cur.Satirlar.Add(CrsizKopya(metin));
                }
                if (!kapandi)
                {
                    hata = "sayfa " + s.No + ": tablo kapanis cizgisi yok.";
                    return false;
                }
            }
            if (d.Girisler.Count == 0)
            {
                hata = "DOSEME BETONARME tablosunda doseme yok.";
                return false;
            }
            return true;
        }

        private static byte[] CrsizKopya(byte[] b)
        {
            int n = b.Length;
            if (n > 0 && b[n - 1] == (byte)'\r') n--;
            return Kes(b, 0, n);
        }

        // ───────────────────────────── birleştirme ─────────────────────────────

        /// <summary>
        /// <paramref name="ana"/> (mantar) bölümünde <paramref name="katlar"/> kat kodlarının kayıtlarını
        /// <paramref name="ikinci"/> (kirişli) bölümündeki aynı katın kayıtlarıyla değiştirip yeni GPR baytlarını üretir.
        /// </summary>
        public static Sonuc Hazirla(GprDosya ana, GprDosya ikinci, ICollection<string> katlar, out string hata)
        {
            hata = null;
            if (ana == null || ikinci == null || katlar == null || katlar.Count == 0)
            {
                hata = "Kat secilmedi.";
                return null;
            }
            if (!string.Equals(Bosluksuz(ana.TabloBasligi), Bosluksuz(ikinci.TabloBasligi), StringComparison.Ordinal)
                || ana.SatirUzunlugu != ikinci.SatirUzunlugu)
            {
                hata = "Iki GPR'nin doseme tablosu sutun duzeni farkli (farkli STA4CAD surumu?). Ikisini ayni surumle yeniden rapora alin.";
                return null;
            }
            var secili = new HashSet<string>(katlar.Select(k => k.ToUpperInvariant()), StringComparer.Ordinal);
            foreach (string k in secili)
            {
                if (!ikinci.Girisler.Any(g => g.Kat == k))
                {
                    hata = "Ikinci GPR'de D" + k + "- katinin dosemesi yok.";
                    return null;
                }
            }

            var sonuc = new Sonuc
            {
                EskiSayfa = ana.BolumSayfaSayisi,
                IlkSayfaNo = ana.IlkSayfaNo,
                EskiSonSayfaNo = ana.SonSayfaNo
            };

            // Yeni kayıt listesi: seçili katın ilk kaydının yerine ikinci GPR'deki o kat kayıtları.
            var ikinciSira = ikinci.Katlar().Select(x => x.kat).ToList();
            var yeni = new List<Giris>();
            var eklenen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var g in ana.Girisler)
            {
                if (secili.Contains(g.Kat))
                {
                    if (eklenen.Add(g.Kat))
                        yeni.AddRange(ikinci.Girisler.Where(x => x.Kat == g.Kat).Select(x => Donustur(x, ikinci, ana)));
                    continue;
                }
                yeni.Add(g);
            }
            // Ana GPR'de hiç kaydı olmayan seçili kat: ikinci GPR'deki kat sırasına göre araya.
            foreach (string k in ikinciSira.Where(k => secili.Contains(k) && !eklenen.Contains(k)))
            {
                int sira = ikinciSira.IndexOf(k);
                int yer = yeni.FindIndex(g => { int o = ikinciSira.IndexOf(g.Kat); return o > sira; });
                var ek = ikinci.Girisler.Where(x => x.Kat == k).Select(x => Donustur(x, ikinci, ana)).ToList();
                if (yer < 0) yeni.AddRange(ek); else yeni.InsertRange(yer, ek);
                eklenen.Add(k);
            }

            foreach (string k in secili.OrderBy(x => x, StringComparer.Ordinal))
            {
                int eski = ana.Girisler.Count(g => g.Kat == k);
                int yn = yeni.Count(g => g.Kat == k);
                sonuc.Rapor.Add(string.Format(CultureInfo.InvariantCulture, "D{0}-: {1} doseme -> {2} doseme", k, eski, yn));
            }

            // Sayfa kapasitesi: kapanış satırı en fazla SonKapanisY (çok sayfalı bölümde gözlenen en büyük değer),
            // tek sayfalıysa sayfa altı yazısı (@^# satırı) − 30.
            int sinir = ana.SonKapanisY;
            if (ana.BolumSayfaSayisi < 2)
            {
                int alt = SayfaAltYazisiY(ana.Sayfalar[ana.IlkBolumSayfa]);
                if (alt > 0) sinir = Math.Max(sinir, alt - ana.SatirAdim);
            }
            if (sinir <= ana.IlkGovdeY + 2 * ana.SatirAdim)
            {
                hata = "Sayfa yuksekligi belirlenemedi.";
                return null;
            }

            // Sayfalara böl.
            var sayfaGirisleri = new List<List<Giris>>();
            var cur = new List<Giris>();
            int y = ana.IlkGovdeY;
            foreach (var g in yeni)
            {
                int gerek = g.Satirlar.Count * ana.SatirAdim; // kayıt satırları; sonra ayırıcı/kapanış y'de
                if (cur.Count > 0 && y + gerek > sinir)
                {
                    sayfaGirisleri.Add(cur);
                    cur = new List<Giris>();
                    y = ana.IlkGovdeY;
                }
                if (y + gerek > sinir)
                {
                    hata = g.Id + ": kayit bir sayfaya sigmiyor.";
                    return null;
                }
                cur.Add(g);
                y += gerek + ana.SatirAdim;
            }
            if (cur.Count > 0) sayfaGirisleri.Add(cur);
            sonuc.YeniSayfa = sayfaGirisleri.Count;

            sonuc.YeniGpr = Yeniden(ana, sayfaGirisleri, sonuc.Kayma);
            return sonuc;
        }

        private static string Bosluksuz(string s) => Regex.Replace(s ?? string.Empty, @"\s+", string.Empty);

        private static int SayfaAltYazisiY(Sayfa s)
        {
            int m = 0;
            foreach (var k in s.Kayitlar)
                if (k.Yazi && k.Boyut != 8 && k.Y > m) m = k.Y;
            return m;
        }

        /// <summary>Kodlama farklıysa satırları ana GPR kodlamasına çevirir.</summary>
        private static Giris Donustur(Giris g, GprDosya kaynak, GprDosya hedef)
        {
            if (kaynak.Utf8 == hedef.Utf8) return g;
            var r = new Giris { Id = g.Id, Kat = g.Kat };
            foreach (var s in g.Satirlar)
                r.Satirlar.Add(hedef.Kodlama.GetBytes(kaynak.Kodlama.GetString(s)));
            return r;
        }

        private static byte[] Yeniden(GprDosya d, List<List<Giris>> sayfaGirisleri, int kayma)
        {
            var cikti = new List<byte[]>(d.Satirlar.Count + 512);
            byte[] cr = new[] { (byte)'\r' };
            bool crVar = d.Satirlar.Count > 1 && d.Satirlar[0].Length > 0 && d.Satirlar[0][d.Satirlar[0].Length - 1] == (byte)'\r';

            // Bölümden önceki satırlar aynen.
            int bolumBas = d.Sayfalar[d.IlkBolumSayfa].IsaretSatir;
            int bolumSon = d.Sayfalar[d.SonBolumSayfa].Bitis;
            for (int i = 0; i < bolumBas; i++) cikti.Add(d.Satirlar[i]);

            // Bölüm sayfa şablonları: her eski sayfanın başlığa kadarki satırları; fazla sayfa için sonuncusu.
            var ilk = d.Sayfalar[d.IlkBolumSayfa];
            int bi0 = BaslikKaydi(ilk);
            // Başlık + 4 tablo başı satırı ve ayırıcı/kapanış metinleri (ilk sayfadan).
            var tabloBasi = new List<byte[]>();
            for (int j = bi0; j <= bi0 + 4; j++)
            {
                tabloBasi.Add(d.Satirlar[ilk.Kayitlar[j].Satir]);
                tabloBasi.Add(d.Satirlar[ilk.Kayitlar[j].Satir + 1]);
            }
            byte[] ayirici = d.Satirlar[ilk.Kayitlar[bi0 + 4].Satir + 1]; // ├…┤ satırı (tablo başı ile aynı)
            byte[] kapanis = null;
            foreach (var k in ilk.Kayitlar)
                if (k.Yazi && Ilk(k.Metin) == 'À') { kapanis = d.Satirlar[k.Satir + 1]; break; }

            for (int p = 0; p < sayfaGirisleri.Count; p++)
            {
                int eskiP = Math.Min(d.IlkBolumSayfa + p, d.SonBolumSayfa);
                var sab = d.Sayfalar[eskiP];
                int bi = BaslikKaydi(sab);
                int baslikSatir = sab.Kayitlar[bi].Satir;
                int sayfaNo = d.IlkSayfaNo + p;

                // Sayfa başı (işaret yeniden yazılır), sayfa no yazısı.
                var bas = new List<byte[]>();
                int grafik = 0, yazi = 0;
                for (int i = sab.IsaretSatir + 1; i < baslikSatir; i++) bas.Add(d.Satirlar[i]);
                foreach (var k in sab.Kayitlar)
                {
                    if (k.Satir >= baslikSatir) break;
                    if (k.Yazi) yazi++; else grafik++;
                }
                var govde = new List<byte[]>(tabloBasi);
                yazi += 5;
                int y = d.IlkGovdeY;
                var list = sayfaGirisleri[p];
                for (int gi = 0; gi < list.Count; gi++)
                {
                    foreach (var s in list[gi].Satirlar)
                    {
                        govde.Add(Satir(d, Koord(d, y), crVar));
                        govde.Add(crVar ? Birlestir(s, cr) : s);
                        y += d.SatirAdim;
                        yazi++;
                    }
                    govde.Add(Satir(d, Koord(d, y), crVar));
                    govde.Add(gi == list.Count - 1 ? kapanis : ayirici);
                    y += d.SatirAdim;
                    yazi++;
                }
                cikti.Add(Satir(d, string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", sayfaNo, grafik, yazi), crVar));
                foreach (var b in bas) cikti.Add(SayfaNoDegistir(d, b, sayfaNo));
                cikti.AddRange(govde);
            }

            // Sonraki sayfalar: işaret (okumada bulunan sayfa işaretleri) ve "SAYFA: N" kaydırılır.
            var isaretler = new HashSet<int>();
            for (int p = d.SonBolumSayfa + 1; p < d.Sayfalar.Count; p++) isaretler.Add(d.Sayfalar[p].IsaretSatir);
            for (int i = bolumSon; i < d.Satirlar.Count; i++)
            {
                byte[] b = d.Satirlar[i];
                if (kayma != 0)
                {
                    string t = d.Coz(i);
                    var mp = RxSayfaIsaret.Match(t);
                    if (mp.Success && isaretler.Contains(i))
                    {
                        int no = int.Parse(mp.Groups[1].Value, CultureInfo.InvariantCulture) + kayma;
                        b = Satir(d, no.ToString(CultureInfo.InvariantCulture) + "," + mp.Groups[2].Value + "," + mp.Groups[3].Value, crVar && Cr(b));
                    }
                    else
                    {
                        var ms = RxSayfaNo.Match(t);
                        if (ms.Success && i > 0 && RxYaziKoord.IsMatch(d.Coz(i - 1)))
                        {
                            int no = int.Parse(ms.Groups[2].Value, CultureInfo.InvariantCulture) + kayma;
                            b = Satir(d, ms.Groups[1].Value + no.ToString(CultureInfo.InvariantCulture) + ms.Groups[3].Value, Cr(b));
                        }
                    }
                }
                cikti.Add(b);
            }

            var ms2 = new MemoryStream();
            for (int i = 0; i < cikti.Count; i++)
            {
                if (i > 0) ms2.WriteByte((byte)'\n');
                ms2.Write(cikti[i], 0, cikti[i].Length);
            }
            return ms2.ToArray();
        }

        private static bool Cr(byte[] b) => b.Length > 0 && b[b.Length - 1] == (byte)'\r';

        private static string Koord(GprDosya d, int y)
            => d.XKoord.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + d.KoordKuyruk;

        private static byte[] Satir(GprDosya d, string s, bool cr) => d.Kodlama.GetBytes(cr ? s + "\r" : s);

        private static byte[] Birlestir(byte[] a, byte[] b)
        {
            var r = new byte[a.Length + b.Length];
            Buffer.BlockCopy(a, 0, r, 0, a.Length);
            Buffer.BlockCopy(b, 0, r, a.Length, b.Length);
            return r;
        }

        private static byte[] SayfaNoDegistir(GprDosya d, byte[] b, int no)
        {
            int n = Cr(b) ? b.Length - 1 : b.Length;
            string t = d.Kodlama.GetString(b, 0, n);
            var m = RxSayfaNo.Match(t);
            if (!m.Success) return b;
            return Satir(d, m.Groups[1].Value + no.ToString(CultureInfo.InvariantCulture) + m.Groups[3].Value, Cr(b));
        }

        // ───────────────────────────── yazma ─────────────────────────────

        /// <summary>GPR'yi (ve sayfa kaydıysa yandaki .IDX'i) yedekleyip yazar.</summary>
        public static void Yaz(string gprYol, Sonuc s, List<string> uyarilar, out string gprYedek, out string idxYedek)
        {
            gprYedek = null;
            idxYedek = null;
            string zaman = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            byte[] idxYeni = null;
            string idxYol = IdxYolu(gprYol);
            if (s.Kayma != 0 && idxYol != null)
                idxYeni = IdxKaydir(File.ReadAllBytes(idxYol), s, uyarilar);

            gprYedek = gprYol + "." + zaman + ".bak";
            YedekleYaz(gprYol, s.YeniGpr, gprYedek);
            if (idxYeni != null)
            {
                idxYedek = idxYol + "." + zaman + ".bak";
                YedekleYaz(idxYol, idxYeni, idxYedek);
            }
        }

        private static void YedekleYaz(string yol, byte[] icerik, string yedek)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(yol)) ?? ".";
            string tmp = Path.Combine(dir, Path.GetFileName(yol) + ".yeni.tmp");
            File.WriteAllBytes(tmp, icerik);
            File.Replace(tmp, yol, yedek, true);
        }

        internal static string IdxYolu(string gprYol)
        {
            string p = Path.ChangeExtension(gprYol, ".IDX");
            if (File.Exists(p)) return p;
            p = Path.ChangeExtension(gprYol, ".idx");
            return File.Exists(p) ? p : null;
        }

        /// <summary>
        /// STA4 .IDX: 74 baytlık kayıtlar = 70 bayt başlık + int32 sayfa. Döşeme betonarme kaydının sayfası
        /// bölümün ilk sayfasıyla eşleşmezse dokunulmaz (null).
        /// </summary>
        internal static byte[] IdxKaydir(byte[] b, Sonuc s, List<string> uyarilar)
        {
            const int kayit = 74, baslik = 70;
            if (b == null || b.Length < kayit || b.Length % kayit != 0)
            {
                uyarilar?.Add("IDX boyutu beklenen duzende degil; icindekiler sayfa numaralari guncellenmedi.");
                return null;
            }
            if (!WindowsAnsiEncodings.TryGet(1254, out Encoding enc)) return null;
            bool bulundu = false;
            for (int o = 0; o + kayit <= b.Length; o += kayit)
            {
                string t = enc.GetString(b, o, baslik).Trim('\0', ' ');
                int p = BitConverter.ToInt32(b, o + baslik);
                if (RxBaslik.IsMatch(t) && p == s.IlkSayfaNo) { bulundu = true; break; }
            }
            if (!bulundu)
            {
                uyarilar?.Add("IDX icinde DOSEME BETONARME kaydi bulunamadi; icindekiler sayfa numaralari guncellenmedi.");
                return null;
            }
            var r = (byte[])b.Clone();
            for (int o = 0; o + kayit <= r.Length; o += kayit)
            {
                int p = BitConverter.ToInt32(r, o + baslik);
                if (p <= s.EskiSonSayfaNo || p > 100000) continue;
                byte[] yeni = BitConverter.GetBytes(p + s.Kayma);
                Buffer.BlockCopy(yeni, 0, r, o + baslik, 4);
            }
            return r;
        }
    }
}
