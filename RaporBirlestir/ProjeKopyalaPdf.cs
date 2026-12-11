using System.Numerics;
using PdfSharp.Pdf;
using PdfSharp.Pdf.Advanced;
using PdfSharp.Pdf.Content;
using PdfSharp.Pdf.Content.Objects;
using PdfSharp.Pdf.IO;

namespace RaporBirlestir
{
    /// <summary>
    /// PDF'te blok adını değiştirir (kapak "BLOK ADI", "A BLOK", STA4CAD başlığındaki "PROJE : X_A" ve "(X_A_02.ST4)" …).
    /// Yeni harfler aynı gömülü yazı tipinin glifleriyle yazılır (yazı tipi, boyut ve konum aynı kalır). Yazı tipinde
    /// karşılığı olmayan harf varsa o yazı değiştirilmez ve sonuçta "yazı tipinde yok" diye bildirilir.
    /// </summary>
    internal static class ProjeKopyalaPdf
    {
        private sealed class MetinOp
        {
            public COperator Op;
            public PaspayDuzelt.Yazitipi Font;
            public string Dosya;   // gömülü yazı tipi dosyasının nesne kimliği (gömülü değilse null)
            public PaspayDuzelt.Dizi Dizi;
            public string Metin;
            public float X, Y, Boy, SonX;   // SonX: komut bitişi (genişlikler biliniyorsa), yoksa NaN
        }

        public static ProjeKopyala.Sonuc Kopyala(string kaynak, string hedef, string eski, string yeni)
        {
            var sonuc = new ProjeKopyala.Sonuc();
            var bayt = File.ReadAllBytes(kaynak);
            using var belge = PdfReader.Open(new MemoryStream(bayt), PdfDocumentOpenMode.Modify);
            var gorulen = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
            for (int i = 0; i < belge.PageCount; i++)
            {
                var sayfa = belge.Pages[i];
                try { SayfaIsle(sayfa, i + 1, eski, yeni, sonuc, gorulen); }
                catch (Exception ex) { sonuc.Uyarilar.Add($"s.{i + 1}: okunamadı ({ex.Message}), değiştirilmedi"); }
            }
            // Yer imleri ve belge başlığı
            void YerImi(PdfOutlineCollection c)
            {
                foreach (var o in c)
                {
                    var t = BlokAdiKurali.Degistir(o.Title ?? "", eski, yeni, out int n);
                    if (n > 0) { Ekle(sonuc, o.Title, t); o.Title = t; }
                    YerImi(o.Outlines);
                }
            }
            if (belge.Outlines.Count > 0) YerImi(belge.Outlines);
            var baslik = BlokAdiKurali.Degistir(belge.Info.Title ?? "", eski, yeni, out int bn);
            if (bn > 0) belge.Info.Title = baslik;

            var gecici = hedef + ".yaziliyor";
            belge.Save(gecici);
            File.Move(gecici, hedef, true);
            return sonuc;
        }

        private static void Ekle(ProjeKopyala.Sonuc s, string eski, string yeni)
        {
            s.Degisen++;
            string k = $"{eski.Trim()}  →  {yeni.Trim()}";
            s.Ornekler[k] = s.Ornekler.TryGetValue(k, out int n) ? n + 1 : 1;
        }

        private static void SayfaIsle(PdfPage sayfa, int no, string eski, string yeni, ProjeKopyala.Sonuc sonuc, HashSet<PdfDictionary> gorulen)
        {
            var kaynaklar = sayfa.Elements.GetDictionary("/Resources");
            var icerik = ContentReader.ReadContent(sayfa);
            if (IcerikIsle(icerik, kaynaklar, no, eski, yeni, sonuc))
                sayfa.Elements["/Contents"] = AkisYap(sayfa.Owner, PaspayDuzelt.IcerikYaz(icerik)).Reference;
            FormlarIsle(kaynaklar, sayfa.Owner, no, eski, yeni, sonuc, gorulen, 0);
        }

        /// <summary>Sayfadaki Form XObject'lerin (ör. AutoCAD çıktısı) içindeki yazılar.</summary>
        private static void FormlarIsle(PdfDictionary kaynaklar, PdfDocument belge, int no, string eski, string yeni, ProjeKopyala.Sonuc sonuc,
            HashSet<PdfDictionary> gorulen, int derinlik)
        {
            var xo = kaynaklar?.Elements.GetDictionary("/XObject");
            if (xo == null || derinlik > 6) return;
            foreach (var ad in xo.Elements.Keys.ToList())
            {
                if (xo.Elements.GetObject(ad) is not PdfDictionary f || f.Elements.GetName("/Subtype") != "/Form" || f.Stream == null) continue;
                if (!gorulen.Add(f)) continue;
                var fk = f.Elements.GetDictionary("/Resources") ?? kaynaklar;
                try
                {
                    var icerik = ContentReader.ReadContent(f.Stream.UnfilteredValue);
                    if (IcerikIsle(icerik, fk, no, eski, yeni, sonuc))
                    {
                        var ham = PaspayDuzelt.IcerikYaz(icerik);
                        f.Stream.Value = Sikistir(ham);
                        f.Elements.SetName("/Filter", "/FlateDecode");
                        f.Elements.Remove("/DecodeParms");
                    }
                }
                catch (Exception ex) { sonuc.Uyarilar.Add($"s.{no}: form {ad} okunamadı ({ex.Message})"); }
                FormlarIsle(fk, belge, no, eski, yeni, sonuc, gorulen, derinlik + 1);
            }
        }

        private static byte[] Sikistir(byte[] ham)
        {
            var ms = new MemoryStream();
            using (var z = new System.IO.Compression.ZLibStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)) z.Write(ham);
            return ms.ToArray();
        }

        private static PdfDictionary AkisYap(PdfDocument belge, byte[] ham)
        {
            var akis = new PdfDictionary(belge);
            akis.CreateStream(Sikistir(ham));
            akis.Elements.SetName("/Filter", "/FlateDecode");
            belge.Internals.AddObject(akis);
            return akis;
        }

        private static Matrix3x2 Mat(COperator op, int bas = 0)
        {
            float S(int k) => (float)PaspayDuzelt.Sayi(op.Operands[bas + k]);
            return new Matrix3x2(S(0), S(1), S(2), S(3), S(4), S(5));
        }

        /// <summary>Glif genişlikleri (1/1000 em): basit yazı tiplerinde /FirstChar + /Widths, Type0'da /W + /DW.</summary>
        private sealed class Genislik
        {
            private readonly Dictionary<int, float> _w = new();
            private float _varsayilan;
            public float W(int kod) => _w.TryGetValue(kod, out var w) ? w : _varsayilan;

            public static Genislik Oku(PdfDictionary f)
            {
                var g = new Genislik();
                if (f.Elements.GetName("/Subtype") == "/Type0")
                {
                    if (f.Elements.GetObject("/DescendantFonts") is not PdfArray da || da.Elements.Count == 0 || da.Elements.GetObject(0) is not PdfDictionary d) return null;
                    g._varsayilan = d.Elements.ContainsKey("/DW") ? (float)d.Elements.GetReal("/DW") : 1000;
                    if (d.Elements.GetObject("/W") is PdfArray w)
                    {
                        var e = w.Elements.Select(x => x is PdfReference r ? r.Value : x).ToList();
                        for (int i = 0; i < e.Count;)
                        {
                            int c1 = (int)Sayi(e[i]);
                            if (i + 1 < e.Count && e[i + 1] is PdfArray liste)
                            {
                                int k = 0;
                                foreach (var x in liste.Elements) g._w[c1 + k++] = Sayi(x is PdfReference r ? r.Value : x);
                                i += 2;
                            }
                            else if (i + 2 < e.Count)
                            {
                                int c2 = (int)Sayi(e[i + 1]);
                                float v = Sayi(e[i + 2]);
                                for (int c = c1; c <= c2 && c - c1 < 65536; c++) g._w[c] = v;
                                i += 3;
                            }
                            else break;
                        }
                    }
                    return g;
                }
                if (f.Elements.GetObject("/Widths") is not PdfArray ws) return null;
                int ilk = f.Elements.GetInteger("/FirstChar");
                int j = 0;
                foreach (var x in ws.Elements) g._w[ilk + j++] = Sayi(x is PdfReference r ? r.Value : x);
                var fd = f.Elements.GetDictionary("/FontDescriptor");
                g._varsayilan = fd != null && fd.Elements.ContainsKey("/MissingWidth") ? (float)fd.Elements.GetReal("/MissingWidth") : 0;
                return g;
            }

            private static float Sayi(PdfItem x) => x switch
            {
                PdfInteger i => i.Value,
                PdfReal r => (float)r.Value,
                PdfLongInteger l => l.Value,
                _ => 0
            };
        }

        private static string GomuluDosya(PdfDictionary f)
        {
            var fd = f.Elements.GetDictionary("/FontDescriptor");
            if (fd == null && f.Elements.GetObject("/DescendantFonts") is PdfArray da && da.Elements.Count > 0 && da.Elements.GetObject(0) is PdfDictionary dd)
                fd = dd.Elements.GetDictionary("/FontDescriptor");
            var ff = fd?.Elements["/FontFile2"] ?? fd?.Elements["/FontFile"] ?? fd?.Elements["/FontFile3"];
            return ff == null ? null : ff is PdfReference r ? r.ObjectID.ToString() : "~" + f.GetHashCode();
        }

        /// <summary>Bir içerik akışındaki yazıları tarar ve değiştirir. Değişiklik olduysa true.</summary>
        private static bool IcerikIsle(CSequence icerik, PdfDictionary kaynaklar, int no, string eski, string yeni, ProjeKopyala.Sonuc sonuc)
        {
            var fontlar = kaynaklar?.Elements.GetDictionary("/Font");
            if (fontlar == null) return false;
            var onbellek = new Dictionary<string, (PaspayDuzelt.Yazitipi, string)>();
            (PaspayDuzelt.Yazitipi, string) FontAl(string ad)
            {
                if (!onbellek.TryGetValue(ad, out var y))
                {
                    var fd = fontlar.Elements.GetObject(ad) as PdfDictionary;
                    y = fd != null && fd.Elements.GetName("/Subtype") != "/Type3" ? (PaspayDuzelt.YazitipiOku(fd), GomuluDosya(fd)) : (null, null);
                    onbellek[ad] = y;
                }
                return y;
            }

            var genislikOnbellek = new Dictionary<string, Genislik>();
            Genislik GenislikAl(string ad)
            {
                if (!genislikOnbellek.TryGetValue(ad, out var g))
                    genislikOnbellek[ad] = g = fontlar.Elements.GetObject(ad) is PdfDictionary fd ? Genislik.Oku(fd) : null;
                return g;
            }

            // --- 1. yazıları konumlarıyla topla (konum: aynı satırdaki "BLOK ADI" etiketini bulmak için)
            var liste = new List<MetinOp>();
            var ctm = Matrix3x2.Identity;
            var yigin = new Stack<Matrix3x2>();
            Matrix3x2 tm = Matrix3x2.Identity, tlm = Matrix3x2.Identity;
            float boy = 0, satirAraligi = 0, tc = 0, tw = 0, th = 1;
            Genislik aktifG = null;
            PaspayDuzelt.Yazitipi aktif = null;
            string gomulu = null;
            foreach (var o in icerik)
            {
                if (o is not COperator op) continue;
                var n = op.OpCode.OpCodeName;
                try
                {
                    switch (n)
                    {
                        case OpCodeName.q: yigin.Push(ctm); break;
                        case OpCodeName.Q: if (yigin.Count > 0) ctm = yigin.Pop(); break;
                        case OpCodeName.cm when op.Operands.Count == 6: ctm = Mat(op) * ctm; break;
                        case OpCodeName.BT: tm = tlm = Matrix3x2.Identity; break;
                        case OpCodeName.Tm when op.Operands.Count == 6: tm = tlm = Mat(op); break;
                        case OpCodeName.Td when op.Operands.Count == 2:
                        case OpCodeName.TD when op.Operands.Count == 2:
                            {
                                float tx = (float)PaspayDuzelt.Sayi(op.Operands[0]), ty = (float)PaspayDuzelt.Sayi(op.Operands[1]);
                                if (n == OpCodeName.TD) satirAraligi = -ty;
                                tm = tlm = Matrix3x2.CreateTranslation(tx, ty) * tlm;
                                break;
                            }
                        case OpCodeName.Tc when op.Operands.Count == 1: tc = (float)PaspayDuzelt.Sayi(op.Operands[0]); break;
                        case OpCodeName.Tw when op.Operands.Count == 1: tw = (float)PaspayDuzelt.Sayi(op.Operands[0]); break;
                        case OpCodeName.Tz when op.Operands.Count == 1: th = (float)PaspayDuzelt.Sayi(op.Operands[0]) / 100f; break;
                        case OpCodeName.TL when op.Operands.Count == 1: satirAraligi = (float)PaspayDuzelt.Sayi(op.Operands[0]); break;
                        case OpCodeName.Tx: tm = tlm = Matrix3x2.CreateTranslation(0, -satirAraligi) * tlm; break;
                        case OpCodeName.Tf when op.Operands.Count >= 2 && op.Operands[0] is CName ad:
                            (aktif, gomulu) = FontAl(ad.Name);
                            aktifG = GenislikAl(ad.Name);
                            boy = (float)PaspayDuzelt.Sayi(op.Operands[1]);
                            break;
                    }
                }
                catch { }
                bool gosterim = PaspayDuzelt.GosterimMi(op) || op.Name == "'" || op.Name == "\"";
                if (!gosterim || aktif == null || op.Operands.Count == 0) continue;
                if (op.Name == "'" || op.Name == "\"") tm = tlm = Matrix3x2.CreateTranslation(0, -satirAraligi) * tlm;
                if (op.Name != "Tj" && op.Name != "TJ") continue;   // ' ve " : nadir, değiştirilmez (konum yine izlenir)
                var dizi = PaspayDuzelt.Parcala(op, aktif);
                if (dizi == null) continue;
                var m = tm * ctm;
                var olcek = MathF.Sqrt(m.M21 * m.M21 + m.M22 * m.M22);
                // Komutun ilerleme genişliği (metin uzayı): glif genişlikleri + Tc/Tw + TJ aralık sayıları
                float ilerleme = float.NaN;
                if (aktifG != null)
                {
                    ilerleme = dizi.Bastaki != null ? -(float)PaspayDuzelt.Sayi(dizi.Bastaki) / 1000f * boy * th : 0;
                    foreach (var g in dizi.Glifler)
                    {
                        foreach (var kod in aktif.Kodlar(g.Ham))
                            ilerleme += (aktifG.W(kod) / 1000f * boy + tc + (!aktif.IkiBayt && kod == 32 ? tw : 0)) * th;
                        if (g.Sonraki != null) ilerleme -= (float)PaspayDuzelt.Sayi(g.Sonraki) / 1000f * boy * th;
                    }
                }
                var son = float.IsNaN(ilerleme) ? float.NaN : (Matrix3x2.CreateTranslation(ilerleme, 0) * tm * ctm).M31;
                liste.Add(new MetinOp
                {
                    Op = op, Font = aktif, Dosya = gomulu, Dizi = dizi,
                    Metin = string.Concat(dizi.Glifler.Select(g => g.Metin)),
                    X = m.M31, Y = m.M32, Boy = Math.Max(0.1f, Math.Abs(boy) * olcek), SonX = son
                });
                if (!float.IsNaN(ilerleme)) tm = Matrix3x2.CreateTranslation(ilerleme, 0) * tm;
            }
            if (liste.Count == 0) return false;

            // --- 2. "BLOK ADI" etiketinin sağında, aynı satırda tek başına duran değer
            var etiketler = liste.Where(x => BlokAdiKurali.EtiketMi(x.Metin)).ToList();
            var tekBasina = new HashSet<MetinOp>();
            foreach (var e in etiketler)
                foreach (var v in liste)
                    if (v != e && v.X > e.X + 0.5f && Math.Abs(v.Y - e.Y) <= 0.6f * Math.Max(e.Boy, v.Boy) && v.Metin.Trim().Length == eski.Length)
                        tekBasina.Add(v);

            // --- 3. eşleşmeler satır satır aranır: "A" ile "BLOK" ayrı komutlarda olabilir (iki yana yaslı metin).
            //        Ardışık, aynı yükseklikteki komutlar görünmez ayraçla birleştirilir; eşleşme tek komutun içinde kalmalı.
            var opEslesme = new Dictionary<MetinOp, List<(int Bas, int Uz)>>();
            void EslesmeEkle(MetinOp t, int bas, int uz)
            {
                if (!opEslesme.TryGetValue(t, out var l)) opEslesme[t] = l = new();
                if (!l.Any(x => x.Bas < bas + uz && bas < x.Bas + x.Uz)) l.Add((bas, uz));
            }
            for (int a = 0; a < liste.Count;)
            {
                int b = a + 1;
                while (b < liste.Count && Math.Abs(liste[b].Y - liste[a].Y) <= 0.35f * Math.Max(liste[a].Boy, liste[b].Boy)) b++;
                var sb0 = new System.Text.StringBuilder();
                var baslar = new int[b - a];
                for (int k = a; k < b; k++)
                {
                    if (k > a)
                    {
                        var o = liste[k - 1];
                        bool bosluk = !float.IsNaN(o.SonX) && liste[k].X - o.SonX > 0.12f * Math.Max(o.Boy, liste[k].Boy);
                        sb0.Append(bosluk ? ' ' : BlokAdiKurali.Ayrac);
                    }
                    baslar[k - a] = sb0.Length;
                    sb0.Append(liste[k].Metin);
                }
                foreach (var (bas, uz) in BlokAdiKurali.Eslesmeler(sb0.ToString(), eski))
                    for (int k = a; k < b; k++)
                    {
                        int ob = baslar[k - a];
                        if (bas >= ob && bas + uz <= ob + liste[k].Metin.Length) { EslesmeEkle(liste[k], bas - ob, uz); break; }
                    }
                a = b;
            }
            foreach (var t in tekBasina)
                foreach (var (bas, uz) in BlokAdiKurali.Eslesmeler(t.Metin, eski, true)) EslesmeEkle(t, bas, uz);

            // Bir harfin yazı tipinde bulunup bulunmadığı: aynı gömülü yazı tipi dosyasını paylaşan tüm kaynakların
            // (ör. PDFsharp'ın WinAnsi + Identity-H çifti) ToUnicode haritaları ve bu akışta onlarla yazılmış harfler.
            var dosyaHarfleri = new Dictionary<string, HashSet<char>>();
            foreach (var ad in fontlar.Elements.Keys)
            {
                var (y, dosya) = FontAl(ad);
                if (y == null || dosya == null) continue;
                if (!dosyaHarfleri.TryGetValue(dosya, out var h)) dosyaHarfleri[dosya] = h = new();
                h.UnionWith(y.MetinKod.Keys);
            }
            foreach (var t in liste)
                if (t.Dosya != null && dosyaHarfleri.TryGetValue(t.Dosya, out var h)) h.UnionWith(t.Metin);
            bool HarfVar(MetinOp t, char c) =>
                t.Dosya == null || t.Font.MetinKod.ContainsKey(c) || (dosyaHarfleri.TryGetValue(t.Dosya, out var h) && h.Contains(c));

            // --- 4. değiştir
            bool degisti = false;
            foreach (var t in liste)
            {
                if (!opEslesme.TryGetValue(t, out var es)) continue;
                var yeniGlifler = new List<(string Ham, PdfSharp.Pdf.Content.Objects.CStringType Tur, CObject Aralik)>();
                foreach (var g in t.Dizi.Glifler) yeniGlifler.Add((g.Ham, g.Tur, g.Sonraki));
                string yeniMetin = t.Metin;
                bool basarili = true;
                // sondan başa: önceki indeksler bozulmasın
                foreach (var (bas, uz) in es.OrderByDescending(x => x.Bas))
                {
                    int g0 = t.Dizi.GlifIndeksi(bas), g1 = t.Dizi.GlifIndeksi(bas + uz);
                    var hedefMetin = BlokAdiKurali.Uydur(t.Metin.Substring(bas, uz), yeni);
                    var kodlar = new List<string>();
                    foreach (var c in hedefMetin)
                    {
                        if (HarfVar(t, c) && t.Font.Kodla(c, out var ham)) kodlar.Add(ham);
                        else
                        {
                            sonuc.Uyarilar.Add($"s.{no}: \"{t.Metin.Trim()}\" değiştirilemedi — yazı tipinde \"{c}\" harfi yok");
                            basarili = false;
                            break;
                        }
                    }
                    if (!basarili) break;
                    var tur = g0 < yeniGlifler.Count ? yeniGlifler[g0].Tur : yeniGlifler[^1].Tur;
                    var parca = new List<(string, PdfSharp.Pdf.Content.Objects.CStringType, CObject)>();
                    int eskiAdet = g1 - g0;
                    for (int k = 0; k < kodlar.Count; k++)
                    {
                        CObject aralik = null;
                        if (k < eskiAdet - 1 || (k == kodlar.Count - 1 && eskiAdet > 0))
                            aralik = yeniGlifler[g0 + Math.Min(k == kodlar.Count - 1 ? eskiAdet - 1 : k, eskiAdet - 1)].Aralik;
                        parca.Add((kodlar[k], tur, aralik));
                    }
                    yeniGlifler.RemoveRange(g0, eskiAdet);
                    yeniGlifler.InsertRange(g0, parca);
                    yeniMetin = yeniMetin[..bas] + hedefMetin + yeniMetin[(bas + uz)..];
                }
                if (!basarili) continue;

                // diziyi yeniden kur: aralıksız art arda glifler tek dizede
                var dizi = new CArray();
                if (t.Dizi.Bastaki != null) dizi.Add(t.Dizi.Bastaki);
                var sb = new System.Text.StringBuilder();
                PdfSharp.Pdf.Content.Objects.CStringType sbTur = yeniGlifler[0].Tur;
                foreach (var (ham, tur, aralik) in yeniGlifler)
                {
                    if (sb.Length == 0) sbTur = tur;
                    sb.Append(ham);
                    if (aralik != null)
                    {
                        dizi.Add(new CString { Value = sb.ToString(), CStringType = sbTur });
                        sb.Clear();
                        dizi.Add(aralik);
                    }
                }
                if (sb.Length > 0) dizi.Add(new CString { Value = sb.ToString(), CStringType = sbTur });
                t.Op.Operands.Clear();
                t.Op.Operands.Add((CObject)dizi);
                Ekle(sonuc, t.Metin, yeniMetin);
                degisti = true;
            }
            if (degisti) PaspayDuzelt.Tjdonustur(icerik);
            return degisti;
        }
    }
}
