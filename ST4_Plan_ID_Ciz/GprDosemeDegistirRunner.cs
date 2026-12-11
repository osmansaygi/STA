using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.EditorInput;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// GPRDOSEMEDEGISTIR akışı: 1) raporu değişecek mantar çözümü ST4, 2) kirişli çözüm ST4 seçilir;
    /// ST4 adıyla yanlarındaki GPR'ler okunur (yoksa GPR sorulur), katlar listelenir, seçilen katların
    /// döşeme betonarme satırları değiştirilip özet + onay sonrası yedekle yazılır.
    /// </summary>
    internal static class GprDosemeDegistirRunner
    {
        private const string Komut = "GPRDOSEMEDEGISTIR";
        private const string KindIkinciSt4 = "st4_doseme_kirisli";
        private const string St4Filtre = "ST4 Dosyalari (*.st4)|*.st4|Tum Dosyalar (*.*)|*.*";
        private const string GprFiltre = "GPR Dosyalari (*.gpr)|*.gpr|Tum Dosyalar (*.*)|*.*";

        public static void Run(Editor ed)
        {
            if (!RememberedFilePrompt.TryPrompt(ed, "\n" + Komut + ": Raporu degisecek (MANTAR cozumlu) ST4 dosyasini secin",
                St4Filtre, RememberedFilePrompt.KindSt4, out string st4A))
                return;
            if (!RememberedFilePrompt.TryPrompt(ed, "\n" + Komut + ": Doseme donatisi alinacak (KIRISLI cozumlu) ST4 dosyasini secin",
                St4Filtre, KindIkinciSt4, out string st4B, Path.GetDirectoryName(st4A)))
                return;

            string gprA = GprYolu(ed, st4A, "mantar");
            if (gprA == null) return;
            string gprB = GprYolu(ed, st4B, "kirisli");
            if (gprB == null) return;
            if (string.Equals(Path.GetFullPath(gprA), Path.GetFullPath(gprB), StringComparison.OrdinalIgnoreCase))
            {
                ed.WriteMessage("\n{0}: iki cozum ayni GPR dosyasini gosteriyor ({1}). Islem yapilmadi.", Komut, gprA);
                return;
            }

            // Kat adları ve kodları: iki ST4'ün /Story/ kısa adları (B-, 2B-, Z-, 1- …).
            var katAd = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            KatlariOku(st4A, katAd, ed);
            KatlariOku(st4B, katAd, ed);
            var kodlar = katAd.Keys.ToList();

            var A = GprDosemeDegistir.Oku(gprA, out string hA, kodlar);
            if (A == null) { ed.WriteMessage("\n{0}: {1}", Komut, hA); return; }
            var B = GprDosemeDegistir.Oku(gprB, out string hB, kodlar);
            if (B == null) { ed.WriteMessage("\n{0}: {1}", Komut, hB); return; }

            var aSay = A.Katlar().ToDictionary(x => x.kat, x => x.adet, StringComparer.OrdinalIgnoreCase);
            var satirlar = new List<GprDosemeDegistirForm.Satir>();
            foreach (var (kat, adet) in B.Katlar())
            {
                satirlar.Add(new GprDosemeDegistirForm.Satir
                {
                    Kat = kat,
                    Ad = katAd.TryGetValue(kat, out string ad) ? ad : null,
                    AnaAdet = aSay.TryGetValue(kat, out int n) ? n : 0,
                    IkinciAdet = adet
                });
            }
            // Ana GPR sırası (genelde bodrumdan yukarı) ile göster.
            var anaSira = A.Katlar().Select(x => x.kat).ToList();
            satirlar = satirlar.OrderBy(s => { int i = anaSira.FindIndex(k => string.Equals(k, s.Kat, StringComparison.OrdinalIgnoreCase)); return i < 0 ? int.MaxValue : i; }).ToList();
            if (satirlar.Count == 0)
            {
                ed.WriteMessage("\n{0}: kirisli GPR'de doseme bulunamadi.", Komut);
                return;
            }

            if (!GprDosemeDegistirForm.TrySec(satirlar, Path.GetFileName(gprA), Path.GetFileName(gprB), out List<string> katlar))
            {
                ed.WriteMessage("\n{0}: iptal.", Komut);
                return;
            }

            var sonuc = GprDosemeDegistir.Hazirla(A, B, katlar, out string hH);
            if (sonuc == null) { ed.WriteMessage("\n{0}: {1}", Komut, hH); return; }

            ed.WriteMessage("\n{0}: {1} <- {2}", Komut, Path.GetFileName(gprA), Path.GetFileName(gprB));
            foreach (string r in sonuc.Rapor) ed.WriteMessage("\n  {0}", r);
            ed.WriteMessage("\n  DOSEME BETONARME bolumu: {0} sayfa -> {1} sayfa (sayfa {2}-{3}).",
                sonuc.EskiSayfa, sonuc.YeniSayfa, sonuc.IlkSayfaNo, sonuc.IlkSayfaNo + sonuc.YeniSayfa - 1);
            if (sonuc.Kayma != 0)
                ed.WriteMessage("\n  Sonraki sayfalarin numarasi {0:+0;-0} kayacak{1}.", sonuc.Kayma,
                    GprDosemeDegistir.IdxYolu(gprA) != null ? " (IDX icindekiler de guncellenir)" : "");
            ed.WriteMessage("\n  Not: doseme STATIK sonuclari ve diger bolumler degismez.");

            var po = new PromptKeywordOptions("\n" + Path.GetFileName(gprA) + " yazilsin mi? [Evet/Hayir] <Evet>: ");
            po.Keywords.Add("Evet");
            po.Keywords.Add("Hayir");
            po.Keywords.Default = "Evet";
            po.AllowNone = true;
            var pr = ed.GetKeywords(po);
            if (pr.Status != PromptStatus.OK && pr.Status != PromptStatus.None) { ed.WriteMessage("\n{0}: GPR degistirilmedi.", Komut); return; }
            if (pr.Status == PromptStatus.OK && pr.StringResult == "Hayir") { ed.WriteMessage("\n{0}: GPR degistirilmedi.", Komut); return; }

            var uyarilar = new List<string>();
            string yedek, idxYedek;
            try
            {
                GprDosemeDegistir.Yaz(gprA, sonuc, uyarilar, out yedek, out idxYedek);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ed.WriteMessage("\n{0}: yazilamadi ({1}). GPR/IDX baska programda (STA4CAD rapor) acik olabilir.", Komut, ex.Message);
                return;
            }
            foreach (string u in uyarilar) ed.WriteMessage("\n{0} uyari: {1}", Komut, u);
            ed.WriteMessage("\n{0}: {1} guncellendi. Yedek: {2}", Komut, gprA, yedek);
            if (idxYedek != null) ed.WriteMessage("\n{0}: IDX sayfa numaralari kaydirildi. Yedek: {1}", Komut, idxYedek);
        }

        private static void KatlariOku(string st4, Dictionary<string, string> katAd, Editor ed)
        {
            try
            {
                var model = new St4Parser().Parse(st4);
                if (model?.Floors == null) return;
                foreach (var f in model.Floors)
                {
                    if (f == null) continue;
                    string kod = new string((f.ShortName ?? "").Where(c => char.IsLetterOrDigit(c)).ToArray()).ToUpperInvariant();
                    if (kod.Length == 0 || katAd.ContainsKey(kod)) continue;
                    katAd[kod] = (f.Name ?? "").Trim();
                }
            }
            catch (Exception ex)
            {
                ed.WriteMessage("\n{0}: {1} kat bilgisi okunamadi ({2}); kat adlari gosterilmeyecek.", Komut, Path.GetFileName(st4), ex.Message);
            }
        }

        /// <summary>ST4 ile aynı adlı GPR; yoksa kullanıcıya sorulur.</summary>
        private static string GprYolu(Editor ed, string st4, string tur)
        {
            string dir = Path.GetDirectoryName(st4) ?? ".";
            string ad = Path.GetFileNameWithoutExtension(st4);
            foreach (string uz in new[] { ".GPR", ".gpr" })
            {
                string p = Path.Combine(dir, ad + uz);
                if (File.Exists(p)) return p;
            }
            ed.WriteMessage("\n{0}: {1} yaninda {2}.GPR yok; {3} cozumun GPR dosyasini secin.", Komut, Path.GetFileName(st4), ad, tur);
            if (!RememberedFilePrompt.TryPrompt(ed, "\n" + Komut + ": " + tur + " cozum GPR dosyasi", GprFiltre,
                RememberedFilePrompt.KindGpr, out string gpr, dir))
                return null;
            return gpr;
        }
    }
}
