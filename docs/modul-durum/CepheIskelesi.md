# Cephe iskelesi projesi (CEPHEISKELESI)

Durum: 1.0 — 10.12.2026. Plan ID (AutoCAD 2027 / net10). Şerit: Yapı grubu "Cephe İskelesi". Formsuz: `-CEPHEISKELESI`.

## Ne yapar
- ST4 seçilir, kat sorulur (varsayılan en geniş kat). İstenirse kat sınırı çizimden kapalı çoklu çizgi olarak seçilir (sonradan birleştirilen projeler için).
- İskele iç hattı kat sınırından esas 30 cm uzakta; kademeleri azaltmak için program 10–50 cm arasında kendisi ayarlar. Dar çentik / dilatasyon aralıkları kapatılır.
- Köşe kolonu çıkıntısı, pah gibi kısa kenar dizileri: iki uzun komşu kenar (gerekirse ±10/±20 cm kaydırılıp) uzatılıp kesiştirilir. Sivri köşede (dönüş > 100°) gönye dikmesi yok, üçgen kama hücre.
- Mesafe hiçbir yerde 50 cm’yi aşmaz (kullanıcı kararı 10.12.2026): iskele genişliğinden küçük kademeler (ör. 60 cm) izlenir, köşe hücresi sığmazsa gönyeli geçilir.
- Pafta: kalıp altlığı üstünde iskele planı (Y kodları, ölçü, klasik A-A kesit işareti), görünüş, A-A kesiti (klasik kot simgesi), eleman detayları, tip detaylar ve notlar (`dosyalar/ISKELE_PAFTA.dwg` gömülü şablon), hesap özeti + metraj tablosu, antet. Statik DWG verilirse kapağı "İSKELE PROJESİ" başlığıyla sola kopyalanır (aks katmanı aranmaz).
- Hesap: `CepheIskelesiHesap` 3B çubuk model, TS EN 12811-1 yükleri, TS 648. Önce Tip 1 (P48.3x3.2 / P48.3x2.6 / RH40x30x2, ≈22,5 m'ye kadar), yetmezse Tip 2 (dikme P60.3x3.2, 37,5 m denendi).
- PDF rapor (`<ST4>_ISKELE_HESAP_RAPORU.pdf`): 3B model, plan, kesit, rüzgâr, yükleme, dikme kuvveti ve kullanım oranı şekilleri; kontrol tabloları, metraj, kullanım koşulları.

## Dosyalar
`ST4_Plan_ID_Ciz/CepheIskelesiHesap.cs`, `CepheIskelesiGeometri.cs`, `CepheIskelesiCommands.cs` (komut + form), `CepheIskelesiRaporPdf.cs`, `PlanIdDrawingManager.CepheIskelesi.cs`, `Icons/cephe_iskelesi_monolit.png`, `dosyalar/ISKELE_PAFTA.dwg`. Araçlar: `tools/CepheIskelesi20261210/` (Build, Dene, PlotDwg, YayinAcik, Ikon, Test).

## Ortak dosyalara ek (varsayılan davranış aynı)
`PlanIdDrawingManager.cs` (Kalip50LayoutFlags.YalnizKatIndex), `PlanIdDrawingManager.KalipIskelesiStatikAks.cs` (KiStatikKapakKopyala başlık parametresi), `IskelePlanRunner.cs` (4 yardımcı private → internal), csproj (gömülü şablon), şerit / simge / palet / PlanRibbonCheck (29 → 30).
- 11.12.2026 düzeltme: `YalnizKatIndex` struct `default` ile 0 geliyor, KALIPST4 (KALIP50/100ST4) yalnız ilk katı çiziyordu. Artık +1 kaydırmalı saklanır (default = -1, tüm katlar). Yayın `ST4_Plan_ID_Ciz_2027_20261211_205957`.

## Doğrulama
İzole Release derleme 0 hata; PlanRibbonCheck PASS; Core Console: KOS_D1_02 (Tip 1; 30 m ile Tip 2; kapaklı), FHM_01 (Tip 2, kademeli cephe), A_KS_01; pafta ve rapor PNG ile gözle denetlendi.

## Açık
- Gerçek AutoCAD'de form, şerit düğmesi ve çizimden sınır seçme kipi denenmedi.
- Yaylı / yuvarlak cephede ek sadeleştirme yok. İç avlu iskelesi yalnız Core Console dışı örnekle denenmedi.
- Erişim merdiveni kulesi, konsol platform ve file/branda rüzgârı çizilmiyor / hesaplanmıyor (raporda not).
- net48 / ofis paketi derlenmedi.

## Yayın
`NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_223924.dll` (AutoCAD açıkken dosya dosya; kalıp iskelesi oturumunun 223635 yayını arşivde, kaynakları bu derlemede).

## 1.1 — 10.12.2026 (yayın 225441)
- Görünüş ve A-A kesiti ISKELEKESIT çizim koduyla (`IskeleKesitRunner.CiGorunusCiz`) çizilir; etiketler `Y2 (D48.3/3.2)`, `D1/D2/C1 (…)` biçiminde, Tip 2'de profil yazısı düzeltilir.
- Statik DWG verilirse kat planı (merdiven, boşluk, yazılar, akslar) "… KAT KALIP PLANI" paftasından kopyalanır; kapak da oradan. Aks çizimi seçeneklidir (form + komut satırı).
- Planda "ANKRAJ" yazıları; ST4 altlığındaki kat adı/kot yazısı ("1. NORMAL (10m)") silinir.
- Ankrajlar birer atlamalı (şaşırtmalı), kurtarmazsa her katta; modelde platform diyaframı var. Bu yüzden Tip 1 artık ≈30 m'de de yetiyor (KOS 29,30 m: 0,93).
- Komut satırı istem sırası: ST4, kat, zemin, üst kot, çizimden seç, statik DWG, akslar, nokta, rapor yolu.
- (225911) Ankraj düzeni kullanıcı kararıyla: her platform katında, planda birer dikme atlamalı, cephe uçları hep ankrajlı; kurtarmazsa her dikme.
- 231811: sınır statik plandan, etiket/ölçü alınmaz, STA4CAD kotu, akslar uzak, tablolar antet sağ sütununda.
- 232725: ankraj her katta kat seviyesinin 10 cm altında, kat arası > 4 m'de ara ankraj; zemin kotu varsayılanı seçilen kat.
- 232821: görünüşteki kırık devam çizgisi kaldırıldı.
- 233501: sınır DOSEME SINIRI'ndan, düz köşe, üst kat ankrajı, varsayılan 1. NORMAL / 0,00.
- 233939: sınır KAT SINIRI (BEYKENT) katmanından.
- 234431: rapor PDF hafifletildi (logo 200 px, içindekiler noktaları tek yol).
- 234637: detay etiket/çap ölçüsü hesaptaki kesite göre.
- 20261211_000937: tip detaylar programdan (7 detay, TipDetay.cs), flanşa kamalı korkuluk, görünüş B-B (A-A açıklığı çevresi).
- 20261211_002316: renkler Plan ID katmanlarına, plan aralık/genişlik ölçüsü, kısa ankraj seçimi, görünüş köşe hücresi + klasik kesit işareti, Parametreler programdan, antette proje adı + tarih.
