# Aktif modüller (kısa indeks)

| Modül | Durum dosyası | Ana komut / klasör | Son not |
|-------|---------------|--------------------|---------|
| ST4 Yardımcı | [ST4_Yardimci.md](ST4_Yardimci.md) | `KURANGLEZ` / `HASIRDONATI` / `KAPAK` / `KALIPKESIT` | Kuranglez + hasır donatı; 24.11 KAPAK (statik proje kapağı); 03.12 KALIPKESIT (kalıp planından kesit) |
| Kalıp iskelesi metrajı | [KalipIskeleMetraj.md](KalipIskeleMetraj.md) | `KALIPISKELEMETRAJ` | ST4 → kat/poz bazında m³; saçak/konsol ve taban incelemesi, ortak metraj tablosu |
| Kalıp iskelesi projesi | [KalipIskelesi.md](KalipIskelesi.md) | `KALIPISKELESI` (Plan ID) | 1.0: ST4 → 1/50 kalıp iskelesi paftası + PDF hesap raporu; endüstriyel ve ahşap sistem |
| Cephe iskelesi projesi | [CepheIskelesi.md](CepheIskelesi.md) | `CEPHEISKELESI` (Plan ID) | 1.0: ST4 → tek tuşla cephe iş iskelesi paftası (plan, görünüş, A-A kesiti, detaylar, kapak) + PDF hesap raporu; Tip 1 / Tip 2 kesit takımı |
| Plan ID çiz | [ST4_Plan_ID_Ciz.md](ST4_Plan_ID_Ciz.md) | `KALIP50` / `KOLONDUSEY` | [Sürekli temel beton görünüşü](ST4_Plan_ID_Ciz.SurekliGorunus.md) |
| Statik rapor (Claude) | [StatikRaporClaude.md](StatikRaporClaude.md) | `StatikRaporClaude/` masaüstü | 0.8: analiz dosyalarından GPR'siz rapor (FEA3D, radye, özel tablolar, metraj, hesap çıktıları) |
| GES çatı raporu | [GesRaporu.md](GesRaporu.md) | `GesRaporu/` masaüstü "GES Hesap Raporu" | 1.0: mimari DWG kapak/kot/çatı planı → PDF (kar, rüzgar, kaplama, bulon, vida, profil) |
| Kazı teknik raporu | [KaziRaporu.md](KaziRaporu.md) | `KaziRaporu/` masaüstü "Kazı Teknik Raporu" | 1.0: statik DWG kapak + temel kotu, jeoloji DOCX → PDF (dik/şevli karar, Ek-1, şevli kesit PDF+DWG) |
| Proje kartı + Proje Paneli | [ProjePaneli.md](ProjePaneli.md) | `Ortak/ProjeKarti/`, `ProjePaneli/` masaüstü "Proje Paneli" | 1.0: PROJE.json ortak proje kartı (kaynak + onay + çelişki), panel; pilot bağlı program Kazı Raporu |
| PDF rapor birleştirme | [RaporBirlestir.md](RaporBirlestir.md) | `RaporBirlestir/` masaüstü "Rapor Birleştir" | 1.6: iki sekme — RAPOR BİRLEŞTİR (statik / iskele / kalıp iskele) (iskele listesi kalıcı); kapak + eklerle birleştirip MS_B_RPR / _ISK_RPR / _KAL_RPR adlarıyla kaydeder; STA4CAD kolon paspayını 4 / 5,5 yapar; yeni kapakta eski kapağı çıkarır; PROJE KOPYALA: A blok PDF+DWG → B blok (kapak, antet, STA4 başlığı, dosya adları; DWG için AutoCAD 2027 Core Console) |
| Çelik çatı raporu | [CelikCati.md](CelikCati.md) | `CelikCati/` masaüstü "Çelik Çatı Raporu" | 2.0: mimari çatı planından saçak çokgeni + kırım/dere/mahya; kutu profil dikme-mertek-aşık yerleşimi, ÇYTHYE 2016 YDKT hesap, DWG pafta + PDF rapor |
| Çelik merdiven | [CelikMerdiven.md](CelikMerdiven.md) | `CelikMerdiven/` masaüstü "Çelik Merdiven" | 3.0: altlık DWG planından uzay çubuk modeli, ÇYTHYE 2016 YDKT; limonluk kirişi üstünde / arasında / tek omurga (guseli konsol), kiriş üstü kolon, kat arası / temel üstü; PDF rapor + DWG pafta |
| Çelik platform | [CelikPlatform.md](CelikPlatform.md) | `CelikPlatform/` masaüstü "Çelik Platform" | 1.0: altlık DWG'de plan sınırları + kesitten kademeli platform; kolon / ana-tali kiriş / çapraz yerleşimi (çaprazlar önizlemede tıklanarak), ÇYTHYE 2016 YDKT + TS 498 toplanma yükleri, titreşim, ankraj, PDF rapor + DWG pafta |
| Çelik markiz | [CelikMarkiz.md](CelikMarkiz.md) | `CelikMarkiz/` masaüstü "Çelik Markiz" | 1.0: iki kolon arası iki uzay örme kiriş + gergili kaynaklı I konsollu cam markiz; markiz yükleri (G, kar + birikme, rüzgâr, deprem) + cephe dikmesi rüzgâr tepkileri (cephe kapsam dışı), kolon yüzüne kimyasal ankraj, PDF rapor + DWG pafta |
| Çelik parapet | [CelikParapet.md](CelikParapet.md) | `CelikParapet/` masaüstü "Çelik Parapet" | 1.0: babalar üstüne kutu dikme + iki yüzde sürekli kutu kuşak; parapet hattı düz / yaylı çoklu çizgi, taş vb. kaplama + fibercement arka yüz; TS EN 1991-1-4 Tablo 7.9 rüzgâr bölgeleri, TBDY Böl. 13 deprem, insan yükü; taban levhası + gömülü / kimyasal ankraj, PDF rapor + DWG pafta |
| Betonarme istinat duvarı | [IstinatDuvari.md](IstinatDuvari.md) | `IstinatDuvari/` masaüstü "İstinat Duvarı" | 1.7: elle donatı sekmesi, rapor şekilleri (kuvvetler, taban basıncı, toptan göçme, ampatman, gövde Md–As), Sta4CAD donatı denetimi; 1.6: sade girdi (tüm ayarlar, ortak değerler, kendi varsayılanın), donatı aralık kuralları + çiroz ızgarası, çap seçim formu; 1.5: zemin etüdü okuyucu yeniden (özet sayfası, OCR, c/φ/γ, Ss/S1/SD1); 1.4: toptan göçme (Bishop, kritik daire); 1.3: pafta Plan ID standardında (1/25, PERDE/ZEMIN, paftada metraj yok); 1.2: duvar türleri — ağırlık (donatısız), payandalı (A-A planlı), bodrum perdesi, kayma dişi, L / ters L; türe göre çizim, rapor, Boyut Öner. 1.1: kesit listesi, plan DWG'den duvar boyları + metraj, zemin etüdü PDF okuma, kalıp önizlemesinde tıklayarak düzenleme, örnek DWG düzeninde pafta. 1.0: konsol T / L duvar; TBDY 2018 Böl. 16 (Mononobe–Okabe) + TS 500; devrilme, kayma, taban basıncı, betonarme; Sta4CAD .ist içe aktarma; Boyut Öner; DWG pafta (kalıp + donatı kesiti / açılım + tablolar) ve PDF rapor. 10 Sta4CAD çözümüyle ≤ %1,5 fark. |
| Çelik prefabrik (hafif çelik yapı) | [CelikPrefabrik.md](CelikPrefabrik.md) | `CelikPrefabrik/` masaüstü "Çelik Prefabrik" | 1.0: mimari DWG'den duvar + kapı / pencere, temel paftasından hatıl + antet (deprem); C / U profil duvar panelleri, makaslar, şerit çapraz, ankraj; AISI S100 YDKT hesap, PDF rapor + DWG pafta (ankraj planı, montaj planı, duvar görünüşleri, makaslar, çatı planı) |
| Çelik çatı ışıklığı | [CelikIsiklik.md](CelikIsiklik.md) | `CelikIsiklik/` masaüstü "Çelik Işıklık" | 1.0: galeri boşluğu üstü cam / polikarbon ışıklık; tonoz / düz / beşik / kırma, alt kot + yükseklik + aks açıklıkları girdisi; düzlem çerçeve, TS 498 + TS EN 1991-1-3/-4, cam (Roark, DIN 18008), ACI 17 ankraj; PDF rapor + DWG pafta |

Yeni modül eklenince bu tabloya bir satır + aynı isimde `.md` ekle.

Yardımcı ve Plan ortak form görünümü: [Monolit + AutoCAD açık/koyu teması](ST4_FormTasarimi.md).

Plan ID çökme takibi ve sürüme göre DLL dağıtımı: [23 Ekim stabilite kaydı](ST4_Plan_ID_Ciz.Stabilite.md).

Genel temizlik, arşivden geri alma ve çizim dışı stabilite: [23 Ekim bakım kaydı](ST4_Bakim.md).

STA4CAD dosya sözlüğü (ST4, GPR, KMX, kiriş dosyaları, sehim tablosu): [../sta4cad-statik-dosyalari.md](../sta4cad-statik-dosyalari.md). Örnek klasör `adem_tafli\STATIK` (A_TFL). Sehim tablosu referansı VKF bodrum `VKF_01_ka1.dwg`.

Kiriş donatı çizimi referansı (sınır değerler, kenetlenme, açılım sırası): [../kiris-donati-cizim-referansi.md](../kiris-donati-cizim-referansi.md).
