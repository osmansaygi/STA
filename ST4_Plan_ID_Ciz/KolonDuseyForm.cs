using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Beykent.Monolit.Girdi;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using SdFont = System.Drawing.Font;
using ST4AksCizCSharp;

namespace ST4PlanIdCiz
{
    /// <summary>KOLONDUSEY form seçenekleri — oturum + %LocalAppData%\ST4_Plan_ID_Ciz\kolondusey.ini.</summary>
    internal static class KolonDuseySettings
    {
        /// <summary>true = 1/25, false = 1/50.</summary>
        public static bool Olcek25 { get; set; }
        /// <summary>true = 1/100 paftaya konacak: açılım (yazı/ölçü/antet dahil) ×2.</summary>
        public static bool Pafta100 { get; set; }

        /// <summary>
        /// 0 = katları tüm al (tek düşey görünüş),
        /// 1 = katları ayrı al (her kat ayrı satır),
        /// 2 = benzer katları birleştir.
        /// </summary>
        public static int KatModu { get; set; }

        /// <summary>true = ST4 sonrası hangi katın son kat sayılacağı sorulur.</summary>
        public static bool KatSinirla { get; set; }

        /// <summary>Son seçilen «son kat» adı (kat sınırla diyaloğu).</summary>
        public static string SonKatAdi { get; set; }

        /// <summary>
        /// Perde başlığında Hcr→normal ℓu farkı &gt; 20 cm ise ara katlarda sabit ortalama ℓu.
        /// Yalnız perde / poligon kol başlığı; kolon formu değişmez.
        /// </summary>
        public static bool BaslikGecisAktif { get; set; }

        /// <summary>Hcr üstündeki geçiş kat sayısı (hepsi aynı ara ℓu). 1–10.</summary>
        public static int BaslikGecisKatSayisi { get; set; } = 1;

        /// <summary>
        /// Kolon-kiriş birleşim bölgesi etriyeleri: false = normal aralık (sj = 10 cm),
        /// true = sıklaştırma bölgesi aralığı (10 cm'yi aşmaz).
        /// </summary>
        public static bool KirisBolgesiSiklastir { get; set; }

        /// <summary>
        /// Tüm kolon boyunca sıklaştırma aralığında etriye (orta ve bindirme bölgesi dahil).
        /// Birleşim bölgesi de sıklaştırılır.
        /// </summary>
        public static bool TumKolonSiklastir { get; set; }

        /// <summary>
        /// Kat kat çizimde yalnız etriye düzeni (kiriş bölgesi / net yükseklik / GPR etriye aralığı) yüzünden
        /// ayrılan kolonlar tek tipte toplanır; tip en sık etriyeli kolonla çizilir. Boyuna donatı düzeni aynı olmalı.
        /// </summary>
        public static bool EtriyeFarkiTiple { get; set; }

        /// <summary>Dikdörtgen kolon kesitinde düşey donatı aralıkları dört yüzde birbirine yakın dağıtılır.</summary>
        public static bool AralikDengele { get; set; }

        /// <summary>true = düşey donatı net aralık sınırı <see cref="NetAralikCm"/>; false = eski sabit 4 cm.</summary>
        public static bool NetAralikAktif { get; set; }
        public static double NetAralikCm { get; set; } = 4.0;

        /// <summary>true = perde / poligon perde gövde düşey donatı aralığı <see cref="GovdeMaxAralikCm"/> değerini geçmez.</summary>
        public static bool GovdeMaxAralikAktif { get; set; }
        public static double GovdeMaxAralikCm { get; set; } = 20.0;

        /// <summary>Kolon / perde başlığı kesitinde çirozsuz düşey donatılara kesikli çiroz izi (adede girmez).</summary>
        public static bool CirozIzGoster { get; set; }

        /// <summary>Perde / poligon perde alnında düşey donatı yoksa 1 adet başlık donatısı eklenir.</summary>
        public static bool PerdeAlinDonati { get; set; }

        /// <summary>50 cm ve üstü kare kolonda 2. ve 3. (iç) etriyeler çizilir (kapalı: yalnız ≥60 cm).</summary>
        public static bool KareIcEtriye { get; set; }

        /// <summary>İlk katta perdeye bağlı kolonların filizi perde düzeninde (temelden kolon altı + bindirme); üst katlar normal.</summary>
        public static bool PerdeBagliKolonFiliz { get; set; }

        /// <summary>true = perde gövde yatay donatı aralığı <see cref="GovdeYatayMaxCm"/> değerini geçmez.</summary>
        public static bool GovdeYatayMaxAktif { get; set; }
        public static double GovdeYatayMaxCm { get; set; } = 20.0;

        /// <summary>true = perde başlığı düşey donatı aralığı <see cref="BaslikMaxAralikCm"/> değerini geçmez.</summary>
        public static bool BaslikMaxAralikAktif { get; set; }
        public static double BaslikMaxAralikCm { get; set; } = 15.0;

        /// <summary>Perde başlığı düşey en büyük aralık (cm): seçenek kapalıysa <paramref name="varsayilan"/>; açıksa onu aşmayan değer.</summary>
        public static double EtkinBaslikMaxAralikCm(double varsayilan)
        {
            EnsureLoaded();
            if (!BaslikMaxAralikAktif) return varsayilan;
            return Math.Min(varsayilan, Math.Max(5.0, Math.Min(25.0, BaslikMaxAralikCm)));
        }

        /// <summary>Kesitte aranan en küçük net aralık (cm): seçenek kapalıysa 4.</summary>
        public static double EtkinNetAralikCm
        {
            get
            {
                EnsureLoaded();
                if (!NetAralikAktif) return 4.0;
                return Math.Max(2.0, Math.Min(15.0, NetAralikCm));
            }
        }

        /// <summary>Gövde düşey en büyük aralık (cm): seçenek kapalıysa <paramref name="varsayilan"/>; açıksa onu aşmayan değer.</summary>
        public static double EtkinGovdeMaxAralikCm(double varsayilan)
        {
            EnsureLoaded();
            if (!GovdeMaxAralikAktif) return varsayilan;
            return Math.Min(varsayilan, Math.Max(5.0, Math.Min(25.0, GovdeMaxAralikCm)));
        }

        public static bool EtkinAralikDengele { get { EnsureLoaded(); return AralikDengele; } }
        public static bool EtkinCirozIz { get { EnsureLoaded(); return CirozIzGoster; } }
        public static bool EtkinPerdeAlinDonati { get { EnsureLoaded(); return PerdeAlinDonati; } }
        public static bool EtkinKareIcEtriye { get { EnsureLoaded(); return KareIcEtriye; } }
        public static bool EtkinPerdeBagliKolonFiliz { get { EnsureLoaded(); return PerdeBagliKolonFiliz; } }
        public static bool EtkinEtriyeFarkiTiple { get { EnsureLoaded(); return EtriyeFarkiTiple; } }

        /// <summary>Gövde yatay en büyük aralık (cm): seçenek kapalıysa <paramref name="varsayilan"/>; açıksa onu aşmayan değer.</summary>
        public static double EtkinGovdeYatayMaxCm(double varsayilan)
        {
            EnsureLoaded();
            if (!GovdeYatayMaxAktif) return varsayilan;
            return Math.Min(varsayilan, Math.Max(5.0, Math.Min(30.0, GovdeYatayMaxCm)));
        }

        public static bool KatKatCiz => KatModu == 1 || KatModu == 2;
        public static bool BenzerKatBirlestir => KatModu == 2;

        static bool _loaded;

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            var saved = PlanFormSettings.Load("kolondusey");
            Olcek25 = saved.Bool("Olcek25", Olcek25);
            Pafta100 = saved.Bool("Pafta100", Pafta100);
            KatModu = saved.Int("KatModu", KatModu, 0, 2);
            KatSinirla = saved.Bool("KatSinirla", KatSinirla);
            SonKatAdi = saved.Text("SonKatAdi", SonKatAdi);
            BaslikGecisAktif = saved.Bool("BaslikGecisAktif", BaslikGecisAktif);
            BaslikGecisKatSayisi = saved.Int("BaslikGecisKatSayisi", BaslikGecisKatSayisi, 1, 10);
            KirisBolgesiSiklastir = saved.Bool("KirisBolgesiSiklastir", KirisBolgesiSiklastir);
            TumKolonSiklastir = saved.Bool("TumKolonSiklastir", TumKolonSiklastir);
            AralikDengele = saved.Bool("AralikDengele", AralikDengele);
            NetAralikAktif = saved.Bool("NetAralikAktif", NetAralikAktif);
            NetAralikCm = saved.Int("NetAralikCm10", (int)Math.Round(NetAralikCm * 10.0), 20, 150) / 10.0;
            GovdeMaxAralikAktif = saved.Bool("GovdeMaxAralikAktif", GovdeMaxAralikAktif);
            GovdeMaxAralikCm = saved.Int("GovdeMaxAralikCm10", (int)Math.Round(GovdeMaxAralikCm * 10.0), 50, 250) / 10.0;
            CirozIzGoster = saved.Bool("CirozIzGoster", CirozIzGoster);
            PerdeAlinDonati = saved.Bool("PerdeAlinDonati", PerdeAlinDonati);
            KareIcEtriye = saved.Bool("KareIcEtriye", KareIcEtriye);
            PerdeBagliKolonFiliz = saved.Bool("PerdeBagliKolonFiliz", PerdeBagliKolonFiliz);
            GovdeYatayMaxAktif = saved.Bool("GovdeYatayMaxAktif", GovdeYatayMaxAktif);
            GovdeYatayMaxCm = saved.Int("GovdeYatayMaxCm10", (int)Math.Round(GovdeYatayMaxCm * 10.0), 50, 300) / 10.0;
            BaslikMaxAralikAktif = saved.Bool("BaslikMaxAralikAktif", BaslikMaxAralikAktif);
            EtriyeFarkiTiple = saved.Bool("EtriyeFarkiTiple", EtriyeFarkiTiple);
            BaslikMaxAralikCm = saved.Int("BaslikMaxAralikCm10", (int)Math.Round(BaslikMaxAralikCm * 10.0), 50, 250) / 10.0;
        }

        public static void Save()
        {
            EnsureLoaded();
            PlanFormSettings.Load("kolondusey").Set("Olcek25", Olcek25).Set("Pafta100", Pafta100).Set("KatModu", KatModu)
                .Set("KatSinirla", KatSinirla).Set("SonKatAdi", SonKatAdi)
                .Set("BaslikGecisAktif", BaslikGecisAktif)
                .Set("BaslikGecisKatSayisi", BaslikGecisKatSayisi)
                .Set("KirisBolgesiSiklastir", KirisBolgesiSiklastir)
                .Set("TumKolonSiklastir", TumKolonSiklastir)
                .Set("AralikDengele", AralikDengele)
                .Set("NetAralikAktif", NetAralikAktif)
                .Set("NetAralikCm10", (int)Math.Round(NetAralikCm * 10.0))
                .Set("GovdeMaxAralikAktif", GovdeMaxAralikAktif)
                .Set("GovdeMaxAralikCm10", (int)Math.Round(GovdeMaxAralikCm * 10.0))
                .Set("CirozIzGoster", CirozIzGoster)
                .Set("PerdeAlinDonati", PerdeAlinDonati)
                .Set("KareIcEtriye", KareIcEtriye)
                .Set("PerdeBagliKolonFiliz", PerdeBagliKolonFiliz)
                .Set("GovdeYatayMaxAktif", GovdeYatayMaxAktif)
                .Set("GovdeYatayMaxCm10", (int)Math.Round(GovdeYatayMaxCm * 10.0))
                .Set("BaslikMaxAralikAktif", BaslikMaxAralikAktif)
                .Set("EtriyeFarkiTiple", EtriyeFarkiTiple)
                .Set("BaslikMaxAralikCm10", (int)Math.Round(BaslikMaxAralikCm * 10.0)).Save();
        }

        /// <summary>Kolon kiriş bölgesi etriye aralığı: 0 normal, 1 kiriş bölgesi, 2 tüm kolon sıklaştırma.</summary>
        public static SegmentSecim CreateKirisBolgesiEtriyeSecim()
        {
            EnsureLoaded();
            return new SegmentSecim("Normal aralık", "Kiriş bölgesi", "Tüm kolon")
            {
                Secili = TumKolonSiklastir ? 2 : (KirisBolgesiSiklastir ? 1 : 0)
            };
        }

        public static void PushKirisBolgesiFrom(SegmentSecim secim)
        {
            if (secim == null) return;
            EnsureLoaded();
            TumKolonSiklastir = secim.Secili == 2;
            KirisBolgesiSiklastir = secim.Secili >= 1;
            Save();
        }

        /// <summary>Başlık geçiş tik + kat sayısı (1–10, tam sayı).</summary>
        public static void CreateBaslikGecisControls(out CheckBox chk, out OlcuKutusu kat)
        {
            EnsureLoaded();
            chk = new CheckBox
            {
                Text = "Başlık kademeli geçiş",
                AutoSize = true,
                ForeColor = Beykent.Monolit.StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = BaslikGecisAktif
            };
            kat = new OlcuKutusu("Geçiş kat sayısı", "kat", 1, 10, 1);
            kat.Deger = Math.Max(1, Math.Min(10, BaslikGecisKatSayisi));
        }

        public static void PushBaslikGecisFrom(CheckBox chk, OlcuKutusu kat)
        {
            if (chk == null || kat == null) return;
            EnsureLoaded();
            BaslikGecisAktif = chk.Checked;
            BaslikGecisKatSayisi = (int)Math.Round(kat.Deger);
            Save();
        }
    }

    /// <summary>
    /// KOLONDUSEY modal form: ölçek + kat alma + kat sınırla.
    /// </summary>
    internal sealed class KolonDuseyForm : Beykent.Monolit.MonolitForm
    {
        private readonly SegmentSecim _olcek;
        private readonly SegmentSecim _pafta;
        private readonly SegmentSecim _katModu;
        private readonly CheckBox _chkSinirla;
        private readonly CheckBox _chkBaslikGecis;
        private readonly OlcuKutusu _baslikGecisKat;
        private readonly SegmentSecim _kirisBolgesi;
        private readonly CheckBox _chkDengele;
        private readonly CheckBox _chkNetAralik;
        private readonly OlcuKutusu _netAralik;
        private readonly CheckBox _chkCirozIz;
        private readonly CheckBox _chkGovdeMax;
        private readonly OlcuKutusu _govdeMax;
        private readonly CheckBox _chkAlin;
        private readonly CheckBox _chkKareIc;
        private readonly CheckBox _chkFiliz;
        private readonly CheckBox _chkGovdeYatay;
        private readonly OlcuKutusu _govdeYatay;
        private readonly CheckBox _chkBaslikMax;
        private readonly OlcuKutusu _baslikMax;
        private readonly CheckBox _chkEtriyeTip;
        private readonly GirdiDenetci _denetci = new GirdiDenetci();
        /// <summary>true: KOLONST4 formundan açılan ayar modu (çizim yok; kat/pafta aplikasyondan).</summary>
        private readonly bool _aplikasyonAyari;
        private bool _aplikasyonOlcek25;

        /// <summary>
        /// KOLONST4 «Kolon düşey ayarları»: aynı seçenekler kaydedilir, çizim yapılmaz.
        /// Kat grupları ve pafta ölçeği aplikasyon planından gelir; ölçek aplikasyona özeldir.
        /// </summary>
        internal static bool ShowAplikasyonAyar(IWin32Window owner, ref bool olcek25)
        {
            KolonDuseySettings.EnsureLoaded();
            using (var f = new KolonDuseyForm(true, olcek25))
            {
                f.StartPosition = FormStartPosition.CenterParent;
                if (f.ShowDialog(owner) != DialogResult.OK) return false;
                olcek25 = f._aplikasyonOlcek25;
                return true;
            }
        }

        /// <summary>Modal form. true = Çiz (ayarlar kaydedildi).</summary>
        public static bool ShowModalAndAccept()
        {
            KolonDuseySettings.EnsureLoaded();
            using (var f = new KolonDuseyForm())
            {
                DialogResult dr;
                try { dr = AcApp.ShowModalDialog(f); }
                catch { dr = f.ShowDialog(); }
                return dr == DialogResult.OK;
            }
        }

        /// <summary>
        /// Kat sınırla: son kat seçimi. Seçilen kat ve altındakiler çizilir;
        /// üst katlar yok sayılır (seçilen kat çatı gibi işlenir).
        /// </summary>
        public static bool TryPickSonKat(St4Model model, out HashSet<int> allowed)
        {
            allowed = null;
            KolonDuseySettings.EnsureLoaded();
            if (model?.Floors == null || model.Floors.Count == 0)
                return false;

            var items = new List<(int fi, string name, double elev)>();
            for (int i = 0; i < model.Floors.Count; i++)
            {
                var fl = model.Floors[i];
                if (fl == null) continue;
                string nm = !string.IsNullOrWhiteSpace(fl.Name) ? fl.Name.Trim()
                    : (!string.IsNullOrWhiteSpace(fl.ShortName) ? fl.ShortName.Trim()
                    : ("Kat " + (i + 1)));
                items.Add((i, nm, fl.ElevationM));
            }
            if (items.Count == 0) return false;
            items.Sort((a, b) => a.elev.CompareTo(b.elev));

            using (var f = new KolonDuseyKatSinirForm(items))
            {
                DialogResult dr;
                try { dr = AcApp.ShowModalDialog(f); }
                catch { dr = f.ShowDialog(); }
                if (dr != DialogResult.OK) return false;
                allowed = f.BuildAllowedUpToSonKat();
                if (allowed == null || allowed.Count == 0) return false;
                return true;
            }
        }

        private KolonDuseyForm() : this(false, false) { }

        private KolonDuseyForm(bool aplikasyonAyari, bool aplikasyonOlcek25)
        {
            KolonDuseySettings.EnsureLoaded();
            _aplikasyonAyari = aplikasyonAyari;
            _aplikasyonOlcek25 = aplikasyonOlcek25;
            Text = aplikasyonAyari ? "Kolon Düşey — Aplikasyon Ayarları" : "Kolon Düşey";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;
            Font = new SdFont("Segoe UI", 8.5f);
            KeyPreview = true;
            DialogResult = DialogResult.Cancel;

            // Ortak kural 3/4: detay ölçeği (Olcek25) ve pafta ölçeği (Pafta100) ayrı sorulardır; ikisi de segment.
            bool olcek25 = aplikasyonAyari ? aplikasyonOlcek25 : KolonDuseySettings.Olcek25;
            _olcek = new SegmentSecim("1/50", "1/25") { Secili = olcek25 ? 1 : 0 };
            _pafta = new SegmentSecim("1/50 pafta", "1/100 pafta (×2)") { Secili = KolonDuseySettings.Pafta100 ? 1 : 0 };
            // Eski elle dışlanan üç tik (tüm al / ayrı al / benzer birleştir) → tek segment; KatModu 0/1/2 aynı.
            _katModu = new SegmentSecim("Tüm katlar", "Kat kat", "Benzer katlar")
            {
                Secili = Math.Max(0, Math.Min(2, KolonDuseySettings.KatModu))
            };
            _chkSinirla = new CheckBox
            {
                Text = "Kat sınırla",
                AutoSize = true,
                ForeColor = Beykent.Monolit.StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = KolonDuseySettings.KatSinirla
            };
            // Ayar modunda kat sınırı yok (aplikasyon kat gruplarını kendisi verir).
            if (!aplikasyonAyari) Controls.Add(_chkSinirla);

            KolonDuseySettings.CreateBaslikGecisControls(out _chkBaslikGecis, out _baslikGecisKat);
            _denetci.Ekle(_baslikGecisKat);
            Controls.Add(_chkBaslikGecis);

            _kirisBolgesi = KolonDuseySettings.CreateKirisBolgesiEtriyeSecim();

            _chkDengele = MkCheck("Donatı aralıklarını dengele", KolonDuseySettings.AralikDengele);
            _chkNetAralik = MkCheck("Net aralık sınırı", KolonDuseySettings.NetAralikAktif);
            _netAralik = new OlcuKutusu("Net aralık", "cm", 2, 15, 4);
            _netAralik.Deger = Math.Max(2.0, Math.Min(15.0, KolonDuseySettings.NetAralikCm));
            _chkCirozIz = MkCheck("Açıkta kalan donatıya çiroz izi", KolonDuseySettings.CirozIzGoster);
            _chkGovdeMax = MkCheck("Gövde en büyük aralık", KolonDuseySettings.GovdeMaxAralikAktif);
            _govdeMax = new OlcuKutusu("Gövde en büyük aralık", "cm", 5, 25, 20);
            _govdeMax.Deger = Math.Max(5.0, Math.Min(25.0, KolonDuseySettings.GovdeMaxAralikCm));
            _chkAlin = MkCheck("Perde alnına donatı ekle", KolonDuseySettings.PerdeAlinDonati);
            _denetci.Ekle(_netAralik);
            _chkKareIc = MkCheck("50 cm+ kare kolonda iç etriye", KolonDuseySettings.KareIcEtriye);
            _chkFiliz = MkCheck("Perdeye bağlı kolon filizi perde gibi", KolonDuseySettings.PerdeBagliKolonFiliz);
            _chkGovdeYatay = MkCheck("Gövde yatay en büyük aralık", KolonDuseySettings.GovdeYatayMaxAktif);
            _govdeYatay = new OlcuKutusu("Gövde yatay en büyük aralık", "cm", 5, 30, 20);
            _govdeYatay.Deger = Math.Max(5.0, Math.Min(30.0, KolonDuseySettings.GovdeYatayMaxCm));
            _denetci.Ekle(_govdeMax);
            _denetci.Ekle(_govdeYatay);
            _chkBaslikMax = MkCheck("Başlık düşey en büyük aralık", KolonDuseySettings.BaslikMaxAralikAktif);
            _baslikMax = new OlcuKutusu("Başlık düşey en büyük aralık", "cm", 5, 25, 15);
            _baslikMax.Deger = Math.Max(5.0, Math.Min(25.0, KolonDuseySettings.BaslikMaxAralikCm));
            _denetci.Ekle(_baslikMax);
            _chkEtriyeTip = MkCheck("Yalnız etriyesi farklı kolonları tiple", KolonDuseySettings.EtriyeFarkiTiple);

            var btnCiz = MkButton(aplikasyonAyari ? "Kaydet" : "Çiz", 12, 0, 100, true);
            btnCiz.Click += (s, e) => Ciz();
            var btnIptal = MkButton("İptal", 120, 0, 80, false);
            btnIptal.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(btnCiz);
            Controls.Add(btnIptal);
            AcceptButton = btnCiz;
            CancelButton = btnIptal;
            ClientSize = new Size(270, 320);


            try
            {
                Location = new Point(
                    Screen.PrimaryScreen.WorkingArea.Left + 80,
                    Screen.PrimaryScreen.WorkingArea.Top + 60);
            }
            catch
            {
                StartPosition = FormStartPosition.CenterScreen;
            }

            var ui = BeginCompact(320);
            if (!aplikasyonAyari)
                ui.Section("Katların çizimi").Control(_katModu).Choices(_chkSinirla);
            ui.Tip(_katModu, "Tüm katlar: tek düşey görünüş · Kat kat: her kat ayrı satır · Benzer katlar: benzer katları birleştir");
            ui.Section("Kolon etriye sıklaştırma").Field("Aralık", _kirisBolgesi)
                .Choices(_chkEtriyeTip);
            ui.Tip(_chkEtriyeTip, "Kat kat çizimde boyuna donatısı aynı, yalnız etriye düzeni (kiriş yüksekliği, net yükseklik, etriye aralığı) farklı kolonlar tek tipte toplanır; tip en sık etriyeli kolonla çizilir");
            ui.Section("Kesit düşey donatısı")
                .Choices(_chkDengele)
                .Choices(_chkNetAralik)
                .FieldWhen(() => _chkNetAralik.Checked, new Label { Text = "Net aralık en az" }, _netAralik)
                .Choices(_chkCirozIz)
                .Choices(_chkKareIc)
                .Choices(_chkFiliz);
            ui.Tip(_chkDengele, "Dikdörtgen kolonda ve poligonun kolon kısımlarında düşey donatı aralıkları uzun ve kısa yüzde birbirine yakın dağıtılır");
            ui.Tip(_chkNetAralik, "Donatılar arası net aralık bu değerin altına düşerse As korunarak çap büyütülür (kapalı: 4 cm)");
            ui.Tip(_chkCirozIz, "Çirozsuz düşey donatılara kesikli çiroz izi çizilir; adet ve metraja girmez");
            ui.Tip(_chkKareIc, "50 cm ve üstü kare kolonda 2. ve 3. iç etriyeler de çizilir (kapalı: yalnız 60 cm ve üstü)");
            ui.Tip(_chkFiliz, "İlk katta perdeye bağlı kolonun filizi temelden kolon altı + bindirme kotuna, perde düzeninde çizilir; üst katlar değişmez");
            ui.Section("Perde başlığı")
                .Choices(_chkBaslikGecis)
                .FieldWhen(() => _chkBaslikGecis.Checked, new Label { Text = "Geçiş kat sayısı" }, _baslikGecisKat)
                .Choices(_chkAlin)
                .Choices(_chkBaslikMax)
                .FieldWhen(() => _chkBaslikMax.Checked, new Label { Text = "Düşey en büyük aralık" }, _baslikMax);
            ui.Tip(_chkBaslikMax, "Perde başlığı düşey donatı aralığı (uzun yüz ve alın) bu değeri geçmez; gerekirse adet artar");
            ui.Tip(_chkAlin, "Perde, poligon perde ve poligon kolonun perde kolu alnında düşey donatı yoksa 1 adet başlık donatısı eklenir; alt katta alında tek donatı varsa üst katlarda da tek devam eder");
            ui.Section("Perde gövdesi")
                .Choices(_chkGovdeMax)
                .FieldWhen(() => _chkGovdeMax.Checked, new Label { Text = "En büyük aralık" }, _govdeMax)
                .Choices(_chkGovdeYatay)
                .FieldWhen(() => _chkGovdeYatay.Checked, new Label { Text = "Yatay en büyük aralık" }, _govdeYatay);
            ui.Tip(_chkGovdeMax, "Perde ve poligon perde gövde düşey donatı aralığı bu değeri geçmez; gerekirse adet artar");
            ui.Tip(_chkGovdeYatay, "Perde gövde yatay donatı aralığı bu değeri geçmez");
            ui.Section("Çizim").Field("Ölçek", _olcek);
            if (aplikasyonAyari)
                ui.Section(null).Hint("Kat grupları ve pafta ölçeği aplikasyon planından\nalınır; açılım her paftanın sağına eklenir.");
            else
                ui.Section("Pafta ölçeği").Control(_pafta);
            ui.Section(null).Control(_denetci.Serit, 44);
            ui.Footer(btnCiz, btnIptal);
            ui.Finish();
            _denetci.Guncelle();
        }

        private void Ciz()
        {
            if (!_denetci.Onayla()) return;
            PushSettings();
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            if ((keyData == Keys.Enter || keyData == Keys.Return) && !(ActiveControl is Button))
            {
                Ciz();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void PushSettings()
        {
            if (_aplikasyonAyari)
                _aplikasyonOlcek25 = _olcek.Secili == 1; // KOLONDUSEY ölçek/pafta/kat modu değişmez.
            else
            {
                KolonDuseySettings.Olcek25 = _olcek.Secili == 1;
                KolonDuseySettings.Pafta100 = _pafta.Secili == 1;
                KolonDuseySettings.KatModu = _katModu.Secili;
                KolonDuseySettings.KatSinirla = _chkSinirla.Checked;
            }
            KolonDuseySettings.AralikDengele = _chkDengele.Checked;
            KolonDuseySettings.NetAralikAktif = _chkNetAralik.Checked;
            KolonDuseySettings.NetAralikCm = _netAralik.Deger;
            KolonDuseySettings.CirozIzGoster = _chkCirozIz.Checked;
            KolonDuseySettings.GovdeMaxAralikAktif = _chkGovdeMax.Checked;
            KolonDuseySettings.GovdeMaxAralikCm = _govdeMax.Deger;
            KolonDuseySettings.PerdeAlinDonati = _chkAlin.Checked;
            KolonDuseySettings.KareIcEtriye = _chkKareIc.Checked;
            KolonDuseySettings.PerdeBagliKolonFiliz = _chkFiliz.Checked;
            KolonDuseySettings.GovdeYatayMaxAktif = _chkGovdeYatay.Checked;
            KolonDuseySettings.GovdeYatayMaxCm = _govdeYatay.Deger;
            KolonDuseySettings.BaslikMaxAralikAktif = _chkBaslikMax.Checked;
            KolonDuseySettings.BaslikMaxAralikCm = _baslikMax.Deger;
            KolonDuseySettings.EtriyeFarkiTiple = _chkEtriyeTip.Checked;
            KolonDuseySettings.PushBaslikGecisFrom(_chkBaslikGecis, _baslikGecisKat);
            KolonDuseySettings.PushKirisBolgesiFrom(_kirisBolgesi);
        }

        private CheckBox MkCheck(string text, bool isaretli)
        {
            var c = new CheckBox
            {
                Text = text,
                AutoSize = true,
                ForeColor = Beykent.Monolit.StandardFormTheme.Text,
                BackColor = Color.Transparent,
                Checked = isaretli
            };
            Controls.Add(c);
            return c;
        }

        private static Button MkButton(string text, int x, int y, int w, bool accent)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Beykent.Monolit.StandardFormTheme.BgAlt,
                ForeColor = accent ? Beykent.Monolit.StandardFormTheme.Accent : Beykent.Monolit.StandardFormTheme.Text,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Beykent.Monolit.StandardFormTheme.InputBorder;
            b.FlatAppearance.MouseOverBackColor = Beykent.Monolit.StandardFormTheme.BgHover;
            return b;
        }
    }

    /// <summary>Kat sınırla: hangi kat son kat sayılsın.</summary>
    internal sealed class KolonDuseyKatSinirForm : Beykent.Monolit.MonolitForm
    {
        private readonly List<(int fi, string name, double elev)> _items;
        private readonly ComboBox _cmbSon;

        public string SelectedSonKatAdi
        {
            get
            {
                int sel = Math.Max(0, Math.Min(_cmbSon.SelectedIndex, _items.Count - 1));
                return _items.Count > 0 ? _items[sel].name : null;
            }
        }

        public KolonDuseyKatSinirForm(List<(int fi, string name, double elev)> items)
        {
            KolonDuseySettings.EnsureLoaded();
            _items = items ?? new List<(int fi, string name, double elev)>();
            Text = "Kat sınırla — son kat";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            BackColor = Beykent.Monolit.StandardFormTheme.Bg;
            ForeColor = Beykent.Monolit.StandardFormTheme.Text;
            Font = new SdFont("Segoe UI", 8.5f);
            KeyPreview = true;
            DialogResult = DialogResult.Cancel;

            int y = 12;
            Controls.Add(new Label
            {
                Text = "Son kat olarak kabul edilecek kat:",
                Location = new Point(12, y),
                AutoSize = false,
                Size = new Size(280, 18),
                ForeColor = Beykent.Monolit.StandardFormTheme.TextMuted,
                BackColor = Color.Transparent
            });
            y += 22;

            _cmbSon = MkCombo(12, y, 260);
            for (int i = 0; i < _items.Count; i++)
                _cmbSon.Items.Add(_items[i].name);
            SelectRememberedOrDefault();
            Controls.Add(_cmbSon);
            y += 34;

            Controls.Add(new Label
            {
                Text = "Seçilen kat ve altı çizilir; üst katlar yok sayılır.",
                Location = new Point(12, y),
                AutoSize = false,
                Size = new Size(280, 18),
                ForeColor = Beykent.Monolit.StandardFormTheme.TextMuted,
                BackColor = Color.Transparent
            });
            y += 28;

            var btnOk = MkBtn("Tamam", 12, y, 100, true);
            btnOk.Click += (s, e) =>
            {
                if (_cmbSon.SelectedIndex < 0) return;
                KolonDuseySettings.SonKatAdi = SelectedSonKatAdi;
                KolonDuseySettings.Save();
                DialogResult = DialogResult.OK;
                Close();
            };
            var btnCancel = MkBtn("İptal", 120, y, 80, false);
            btnCancel.Click += (s, e) =>
            {
                DialogResult = DialogResult.Cancel;
                Close();
            };
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            AcceptButton = btnOk;
            CancelButton = btnCancel;
            ClientSize = new Size(300, y + 40);

            // Kompakt, içerik odaklı form düzeni.
            var ui = BeginCompact(300);
            ui.Section(null).Field("Son kat", _cmbSon).Hint("Seçilen kat ve altı çizilir.");
            ui.Footer(btnOk, btnCancel);
            ui.Finish();
        }

        private void SelectRememberedOrDefault()
        {
            if (_cmbSon.Items.Count == 0) return;
            string remember = KolonDuseySettings.SonKatAdi;
            if (!string.IsNullOrWhiteSpace(remember))
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    if (string.Equals(_items[i].name, remember, StringComparison.OrdinalIgnoreCase))
                    {
                        _cmbSon.SelectedIndex = i;
                        return;
                    }
                }
            }
            if (_cmbSon.Items.Count > 1)
                _cmbSon.SelectedIndex = _cmbSon.Items.Count - 2;
            else
                _cmbSon.SelectedIndex = 0;
        }

        /// <summary>Seçilen son kat + kotu onun altında/eşit olan tüm katlar.</summary>
        public HashSet<int> BuildAllowedUpToSonKat()
        {
            var hs = new HashSet<int>();
            int sel = Math.Max(0, Math.Min(_cmbSon.SelectedIndex, _items.Count - 1));
            if (_items.Count == 0) return hs;
            double zMax = _items[sel].elev;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].elev <= zMax + 1e-6)
                    hs.Add(_items[i].fi);
            }
            hs.Add(_items[sel].fi);
            return hs;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return true;
            }
            if (keyData == Keys.Enter || keyData == Keys.Return)
            {
                DialogResult = DialogResult.OK;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static ComboBox MkCombo(int x, int y, int w) => new ComboBox
        {
            Location = new Point(x, y),
            Size = new Size(w, 22),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Beykent.Monolit.StandardFormTheme.InputBg,
            ForeColor = Beykent.Monolit.StandardFormTheme.Text,
            FlatStyle = FlatStyle.Flat
        };

        private static Button MkBtn(string text, int x, int y, int w, bool accent)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Beykent.Monolit.StandardFormTheme.BgAlt,
                ForeColor = accent ? Beykent.Monolit.StandardFormTheme.Accent : Beykent.Monolit.StandardFormTheme.Text,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Beykent.Monolit.StandardFormTheme.InputBorder;
            b.FlatAppearance.MouseOverBackColor = Beykent.Monolit.StandardFormTheme.BgHover;
            return b;
        }
    }
}
