using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Beykent.Monolit;
using Beykent.Monolit.Girdi;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// MANTARDOSEME: alt/üst ilave kutu kopyaları için ana (sabit) donatı ve üst ilave boyu.
    /// GPR'de mantar fiktif kiriş betonarme sonucu varsa sorulur; ayarlar "mantarilave" olarak hatırlanır.
    /// </summary>
    internal sealed class MantarIlaveAyarForm : MonolitForm
    {
        private const string Anahtar = "mantarilave";
        private readonly CheckBox _chkCiz;
        private readonly CheckBox _chkKons;
        private readonly CheckBox _chkDos;
        private readonly CheckBox _chkIsi;
        private readonly CheckBox _chkMin;
        private readonly CheckBox _chkAkilli;
        private readonly CheckBox _chkMom;
        private readonly CheckBox _chkDag;
        private readonly CheckBox _chkRapor;
        private readonly CheckBox _chkSade;
        private readonly CheckBox _chkBoy;
        private readonly TextBox _caplar;
        private readonly OlcuKutusu _kons;
        private readonly OlcuKutusu _ilaveAr;
        private readonly CheckBox _chkIlaveAr;
        private readonly DonatiKutusu _alt, _ust;
        private readonly OlcuKutusu _boy;

        /// <summary>Formsuz (test / Core Console) varsayılan: kayıtlı ayar + GPR çapları.</summary>
        internal static MantarIlaveAyar KayitliAyar(List<GprMantarKiris> kirisler, string st4Path)
        {
            PlanFormSettings k = PlanFormSettings.Load(Anahtar);
            return new MantarIlaveAyar
            {
                AltCapMm = k.Int("AltCap", 12, 8, 32),
                AltAralikCm = k.Int("AltAralik", 20, 5, 50),
                UstCapMm = k.Int("UstCap", 10, 8, 32),
                UstAralikCm = k.Int("UstAralik", 20, 5, 50),
                UstBoyOrani = 1.0 / k.Int("UstBoyBolen", 4, 2, 10),
                Kirisler = kirisler ?? new List<GprMantarKiris>(),
                Caplar = IlaveCaplari(k, st4Path),
                IsiHaritasi = k.Bool("Isi", true),
                MinAs = k.Bool("MinAs2", false),
                AkilliZarf = k.Bool("Akilli", true),
                GprMomentAs = k.Bool("GprMom2", false),
                GprFeDagilim = k.Bool("GprDag", true),
                HesapRaporu = k.Bool("Rapor", false),
                Sadelestir = k.Bool("Sade", true),
                BoyKademe = k.Bool("BoyKademe", true),
                St4Path = st4Path,
                KonstruktifUst = k.Bool("Kons", true),
                KonstruktifBoyCm = k.Int("KonsBoy", 120, 50, 300),
                IlaveAralikCm = k.Bool("IlaveArSabit", false) ? k.Int("IlaveAr", 20, 10, 30) : 0,
                DosemeAs = k.Bool("DosGpr", true) ? GprDosemeIlaveParser.TryRead(st4Path) : new List<GprDosemeAs>()
            };
        }

        /// <summary>
        /// İlave kademe çapları: bu ST4 için formda girilmişse o; değilse GPR'de geçen çaplar (okunamıyorsa 10 12 14 16).
        /// </summary>
        internal static List<int> IlaveCaplari(PlanFormSettings k, string st4Path)
        {
            string kayit = k.Text("Caplar"), kayitSt4 = k.Text("CaplarSt4");
            if (!string.IsNullOrWhiteSpace(kayit) && string.Equals(kayitSt4 ?? string.Empty, st4Path ?? string.Empty, StringComparison.OrdinalIgnoreCase))
            {
                List<int> l = CapAyikla(kayit);
                if (l.Count > 0) return l;
            }
            List<int> g = ProjeCaplari(st4Path);
            return g.Count > 2 ? g : new List<int> { 10, 12, 14, 16 };
        }

        internal static List<int> CapAyikla(string s)
        {
            var set = new SortedSet<int>();
            foreach (Match m in Regex.Matches(s ?? string.Empty, @"\d+"))
                if (int.TryParse(m.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap)
                    && cap >= 8 && cap <= 32 && DonatiKutusu.StandartCaplar.Contains(cap))
                    set.Add(cap);
            return set.ToList();
        }

        /// <summary>İlave kademe çapları: GPR'de geçen øN (10…25); en az ø10 ve ø12.</summary>
        internal static List<int> ProjeCaplari(string st4Path)
        {
            var caps = new SortedSet<int> { 10, 12 };
            try
            {
                string gpr = System.IO.Path.ChangeExtension(st4Path ?? string.Empty, ".GPR");
                if (System.IO.File.Exists(gpr))
                {
                    WindowsAnsiEncodings.EnsureRegistered();
                    var rx = new Regex(@"[øØ]\s*(\d{1,2})(?!\d)", RegexOptions.CultureInvariant);
                    foreach (string line in WindowsAnsiEncodings.ReadAllLines(gpr))
                    {
                        if (string.IsNullOrEmpty(line) || line.IndexOfAny(new[] { 'ø', 'Ø' }) < 0) continue;
                        foreach (Match m in rx.Matches(line))
                            if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int cap)
                                && cap >= 10 && cap <= 25 && DonatiKutusu.StandartCaplar.Contains(cap))
                                caps.Add(cap);
                    }
                }
            }
            catch { }
            return caps.ToList();
        }

        /// <returns>false: komut iptal. <paramref name="ayar"/> null: ilave kopyaları istenmedi.</returns>
        internal static bool TrySor(List<GprMantarKiris> kirisler, string st4Path, out MantarIlaveAyar ayar)
        {
            ayar = null;
            using (var form = new MantarIlaveAyarForm(kirisler?.Count ?? 0, st4Path, kirisler?.Where(q => q != null && q.DCm > 5).Select(q => q.DCm).DefaultIfEmpty(0).Max() ?? 0))
            {
                if (AcApp.ShowModalDialog(form) != DialogResult.OK) return false;
                if (!form._chkCiz.Checked) return true;
                ayar = KayitliAyar(kirisler, st4Path);
                return true;
            }
        }

        private MantarIlaveAyarForm(int kirisSayisi, string st4Path, double plakH)
        {
            PlanFormSettings k = PlanFormSettings.Load(Anahtar);
            Text = "Mantar Döşeme · İlave Donatı";
            ClientSize = new Size(470, 990);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9f);
            BackColor = StandardFormTheme.Bg;
            ForeColor = StandardFormTheme.Text;

            _chkCiz = new CheckBox
            {
                Text = "İlave donatıyı çiz",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("Ciz", true)
            };
            _alt = new DonatiKutusu("Alt ana donatı", k.Int("AltCap", 12, 8, 32), k.Int("AltAralik", 20, 5, 50));
            _ust = new DonatiKutusu("Üst ana donatı", k.Int("UstCap", 10, 8, 32), k.Int("UstAralik", 20, 5, 50));
            _boy = new OlcuKutusu("Üst ilave boyu (ln / n)", "n", 2, 10, k.Int("UstBoyBolen", 4, 2, 10), 0, 1);
            _chkKons = new CheckBox
            {
                Text = "Kolon / perde çevresine konstrüktif üst ilave",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("Kons", true)
            };
            _kons = new OlcuKutusu("Konstrüktif boy (yüzden)", "cm", 50, 300, k.Int("KonsBoy", 120, 50, 300), 0, 10);
            _ilaveAr = new OlcuKutusu("İlave aralığı", "cm", 10, 30, k.Int("IlaveAr", 20, 10, 30), 0, 5);
            _chkIlaveAr = new CheckBox
            {
                Text = "İlave aralığını elle seç",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("IlaveArSabit", false)
            };
            _chkIsi = new CheckBox
            {
                Text = "Isı haritası ve renkli lejant",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("Isi", true)
            };
            _chkMin = new CheckBox
            {
                Text = "Üstte kiriş minimumunu uygula (0,8·fctd/fyd)",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("MinAs2", false)
            };
            _chkAkilli = new CheckBox
            {
                Text = "Akıllı zarf (sade çizim)",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("Akilli", true)
            };
            _chkMom = new CheckBox
            {
                Text = "GPR şeridinde As'yi momentten al",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("GprMom2", false)
            };
            _chkDag = new CheckBox
            {
                Text = "GPR değerini plak hesabına göre dağıt",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("GprDag", true)
            };
            _chkRapor = new CheckBox
            {
                Text = "Çizimden sonra hesap raporu (PDF) hazırla",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("Rapor", false)
            };
            _chkSade = new CheckBox
            {
                Text = "Üst ilaveleri mesnet başına tek zarfta topla",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("Sade", true)
            };
            _chkBoy = new CheckBox
            {
                Text = "Çubuk boyu 12 m'nin böleni olsun",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("BoyKademe", true)
            };
            _caplar = new TextBox { Width = 150, Text = string.Join(" ", IlaveCaplari(k, st4Path)) };
            _chkDos = new CheckBox
            {
                Text = "GPR döşeme tablosundaki ilaveleri ekle",
                AutoSize = true,
                ForeColor = StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = k.Bool("DosGpr", true)
            };

            // Ana donatı önerisi: son çizimde hesaplanan en hafif seçenek (ana + ilave, yaklaşık kg/m²).
            string oh = "_" + PlanIdDrawingManager.MantarOneriAnahtar(st4Path);
            string OneriText(string anahtar) => k.Text(anahtar + oh) ?? string.Empty;
            bool oneriVar = OneriText("OneriAlt").Length > 0 || OneriText("OneriUst").Length > 0;
            string oneriNeden = OneriText("OneriNeden");
            string OneriSatir(string yuz, string anahtar)
            {
                if (OneriText("Oneri" + anahtar).Length == 0) return yuz + ": öneri yok (tüm katlarda geçerli ortak aday çıkmadı)";
                string simdiKg = OneriText("Oneri" + anahtar + "SimdiKg");
                return yuz + ": ø" + OneriText("Oneri" + anahtar) + " ≈ " + OneriText("Oneri" + anahtar + "Kg") + " kg/m²"
                    + (simdiKg.Length == 0 ? "" : "   (son çizim ø" + OneriText("Oneri" + anahtar + "Simdi") + " ≈ " + simdiKg + ")");
            }
            var oneriYazi = new Label
            {
                AutoSize = true,
                ForeColor = oneriVar ? StandardFormTheme.Text : StandardFormTheme.Muted,
                Text = oneriVar
                    ? OneriSatir("Alt", "Alt") + "\n" + OneriSatir("Üst", "Ust")
                    : oneriNeden.Length > 0 ? "Son çizimde öneri çıkmadı:\n" + oneriNeden
                    : "Bu proje için öneri ilk çizimden sonra burada görünür\n(ana + ilave toplam metrajı en hafif seçenek)."
            };
            var oneriUygula = new Button { Text = "Öneriyi uygula", Width = 120, Height = 26, Enabled = oneriVar };
            oneriUygula.Click += (s, e) =>
            {
                foreach (var (kutu, anahtar) in new[] { (_alt, "Alt"), (_ust, "Ust") })
                {
                    string[] p = OneriText("Oneri" + anahtar).Split('/');
                    if (p.Length == 2 && int.TryParse(p[0], out int cap) && int.TryParse(p[1], out int ar)) kutu.Ayarla(cap, ar);
                }
            };

            var draw = new Button { Text = "Devam", Width = 90, Height = 30 };
            var cancel = new Button { Text = "İptal", Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
            draw.Click += (s, e) =>
            {
                if (_chkCiz.Checked && (!_alt.Gecerli || !_ust.Gecerli || !_boy.Gecerli || (_chkIlaveAr.Checked && !_ilaveAr.Gecerli)))
                {
                    MessageBox.Show(this, _alt.Hata ?? _ust.Hata ?? _boy.Hata ?? "Girdi hatalı.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                PlanFormSettings.Load(Anahtar)
                    .Set("Ciz", _chkCiz.Checked)
                    .Set("AltCap", _alt.CapMm).Set("AltAralik", (int)Math.Round(_alt.AralikCm))
                    .Set("UstCap", _ust.CapMm).Set("UstAralik", (int)Math.Round(_ust.AralikCm))
                    .Set("UstBoyBolen", (int)Math.Round(_boy.Deger))
                    .Set("Kons", _chkKons.Checked).Set("DosGpr", _chkDos.Checked)
                    .Set("Isi", _chkIsi.Checked).Set("MinAs2", _chkMin.Checked).Set("Akilli", _chkAkilli.Checked).Set("GprMom2", _chkMom.Checked).Set("GprDag", _chkDag.Checked).Set("Rapor", _chkRapor.Checked).Set("Sade", _chkSade.Checked).Set("BoyKademe", _chkBoy.Checked)
                    .Set("Caplar", string.Join(" ", CapAyikla(_caplar.Text))).Set("CaplarSt4", st4Path ?? string.Empty).Set("KonsBoy", (int)Math.Round(_kons.Deger)).Set("IlaveArSabit", _chkIlaveAr.Checked).Set("IlaveAr", (int)Math.Round(_ilaveAr.Deger))
                    .Save();
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.AddRange(new Control[] { draw, cancel });
            AcceptButton = draw;
            CancelButton = cancel;

            var ui = BeginCompact(380);
            ui.Section("Ana donatı (sabit ağ)")
                .Field("Alt", _alt)
                .Field("Üst", _ust)
                .Control(oneriYazi).Actions(oneriUygula);
            ui.Section("Hesap").Options(_chkDag, _chkMom, _chkMin, _chkDos).Field("Üst ilave boyu  ln / n", _boy);
            ui.Section("Çizim").Options(_chkCiz, _chkIsi, _chkAkilli, _chkSade, _chkBoy).Field("İlave çapları (mm)", _caplar)
                .Options(_chkIlaveAr).FieldWhen(() => _chkIlaveAr.Checked, new Label { Text = "İlave aralığı (cm)", AutoSize = true }, _ilaveAr)
                .Options(_chkKons).FieldWhen(() => _chkKons.Checked, new Label { Text = "Konstrüktif boy (cm)", AutoSize = true }, _kons);
            ui.Section("Rapor").Options(_chkRapor);
            ui.Section(null).Hint(string.Format(CultureInfo.InvariantCulture,
                "GPR'de {0} mantar kirişi okundu. Ayrıntı için seçeneklerin üzerine gelin.", kirisSayisi));
            ui.Tip(_alt, "Plağın her yerine konan sürekli alt ağ (iki doğrultuda aynı). İlave donatı, gereken donatının bu ağı aştığı yerlere konur.");
            ui.Tip(_ust, "Plağın her yerine konan sürekli üst ağ (iki doğrultuda aynı). Kolon çevresinde bu ağı aşan ihtiyaç üst ilaveyle karşılanır.");
            ui.Tip(oneriYazi, "Son çizimde, tüm katlar için ana + ilave toplam demir ağırlığını en aza indiren ana donatı seçeneği. 'Öneriyi uygula' alt ve üst ana donatıyı bu değerlere getirir.");
            ui.Tip(oneriUygula, "Önerilen ana donatıyı Alt ve Üst kutularına yazar. Değişiklik ancak yeniden çizimde geçerli olur.");
            ui.Tip(_chkDag, "Açık (önerilen): STA4CAD mantar kirişinin tek değeri kolon yüzündeki tepe noktaya tam konur, bölgenin geri kalanında plak sonlu eleman sonucunun dağılımına göre azaltılır.\nKapalı: STA4CAD değeri bütün şerit bölgesine eşit yayılır (daha çok ilave).");
            ui.Tip(_chkMom, "Kapalı (önerilen, kurum onayı için): STA4CAD raporundaki mantar kirişi donatısı olduğu gibi alınır; çizilen donatı hiçbir uçta STA4CAD değerinin altına inmez.\nAçık: STA4CAD'in kiriş minimumu uyguladığı uçlarda donatı momentten hesaplanır (en az 1,30·As(M)); ilave azalır, raporda STA4CAD değerinin altında kalan uçlar (a) notuyla açıklanır.");
            ui.Tip(_chkMin, "Kirişler için olan 0,8·fctd/fyd üst minimumunu plağın çekme bölgelerine uygular. Yönetmelikte plak için zorunlu değildir; açılırsa üst ilave artar. Normalde kapalı.");
            ui.Tip(_chkDos, "STA4CAD GPR döşeme betonarme tablosundaki mesnet (üst) ve açıklık (alt) donatıları da gereken donatıya katılır.");
            ui.Tip(_boy, "Üst ilavenin kolon yüzünden açıklığa doğru uzunluğu: ln / n (ln = net açıklık). n = 4 → ln/4.");
            ui.Tip(_chkCiz, "Kapalıysa yalnız kalıp planı çizilir, ilave donatı kopyaları çizilmez.");
            ui.Tip(_chkIsi, "Her yüz (alt X, alt Y, üst X, üst Y) için ayrı plan kopyası: renkler gereken ilave kademesini gösterir, yanında renkli lejant ve zarf kutuları.");
            ui.Tip(_chkAkilli, "Isı haritasındaki bölgeleri az sayıda düzgün dikdörtgen zarfa toplar: ortak çubuk boyu, bitişik kutular birleştirilir, bir grupta en çok 2 çeşit donatı.");
            ui.Tip(_chkSade, "Bir kolonun (ya da perdenin) çevresindeki aynı doğrultulu üst ilaveleri tek zarf kutusunda toplar; ihtiyaç en büyüğüdür.");
            ui.Tip(_chkBoy, "Zarf çubuk boyları 100 · 120 · 150 · 200 · 240 · 300 · 400 · 600 cm olur; 12 m'lik çubuk firesiz kesilir.");
            ui.Tip(_caplar, "İlave donatıda kullanılabilecek çaplar (boşlukla ayrılır). Boş bırakılırsa GPR raporunda geçen çaplar alınır.");
            ui.Tip(_chkIlaveAr, "Kapalı: ilave aralığı ana donatı aralığıyla aynıdır (çubuklar ana donatının arasına girer).\nAçık: aşağıdaki aralık kullanılır.");
            ui.Tip(_ilaveAr, "İlave donatı aralığı (cm). Yalnız 'İlave aralığını elle seç' açıkken geçerlidir.");
            ui.Tip(_chkKons, "İhtiyaç olmasa da her kolonun ve perdenin çevresine en küçük kademede üst ilave konur.");
            ui.Tip(_kons, "Konstrüktif üst ilavenin kolon / perde yüzünden uzunluğu (cm).");
            ui.Tip(_chkRapor, "Çizimden sonra hangi katların raporlanacağı ve PDF'in kayıt yeri sorulur. Rapor; yöntem, ısı haritaları, kutu ve düğüm kontrolleri ile STA4CAD karşılaştırmasını içerir.");
            ui.Watch(_chkIlaveAr); ui.Watch(_chkKons);
            ui.Footer(draw, cancel);
            ui.Finish();
        }
    }
}
