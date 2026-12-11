# Claude — Cephe iskelesi tek tuş (ST4 → plan + kesit + detay + hesap raporu + kapak)

- Ajan: Claude Code. Durum: tamamlandı (10.12.2026 22:40 Europe/Istanbul). Ayırma yok.
- Görev: `CEPHEISKELESI` — ST4 + kat seçimi → cephe iş iskelesi paftası, PDF hesap raporu, kapak. Ayrıntı: `docs/modul-durum/CepheIskelesi.md`.
- Mevcut ISKELECIZ / ISKELEKESIT / KALIPISKELESI davranışı değişmedi.
- Yeni dosyalar: `ST4_Plan_ID_Ciz/CepheIskelesi{Hesap,Geometri,Commands,RaporPdf}.cs`, `PlanIdDrawingManager.CepheIskelesi.cs`, `Icons/cephe_iskelesi_monolit.png`, `dosyalar/ISKELE_PAFTA.dwg`, `tools/CepheIskelesi20261210/**`, `docs/modul-durum/CepheIskelesi.md`.
- Değişen ortak dosyalar (küçük ek): `PlanIdDrawingManager.cs` (YalnizKatIndex bayrağı), `PlanIdDrawingManager.KalipIskelesiStatikAks.cs` (kapak başlığı isteğe bağlı parametre), `IskelePlanRunner.cs` (4 yöntem internal), `ST4_Plan_ID_Ciz.csproj`, `BeykentRibbonCatalog.cs`, `StaMonolitIcons.cs`, `CommandPaletteManager.cs`, `tools/PlanRibbonCheck/Probe/Program.cs` (29 → 30).
- Kullanıcı kararları: klasik kesit işareti; cepheden mesafe esas 30, program 10–50 arasında seçer; sivri köşede dış hat sade.
- Doğrulama: izole derleme 0 hata; PlanRibbonCheck PASS; Core Console 3 proje (KOS, FHM, A_KS), Tip 1 ve Tip 2, kapak; PNG ile gözle denetim.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_223924.dll`. AutoCAD açıktı: dosya dosya kopya; aynı gün kalıp iskelesi oturumunun 223045 yayını arşive alındı (kaynakları aynı çalışma ağacında, bu derlemede var).
- Açık: gerçek AutoCAD'de form / şerit / çizimden seçme denenmedi; net48 yok.

## 22:40 — 50 cm sınırı kesin
- Kullanıcı: "50'yi aşmasın". 80 cm'lik düz geçiş kuralı kaldırıldı; FHM'deki 60 cm girinti iskeleyle izleniyor (köşe gönyeli).
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_223924.dll (AutoCAD açık, dosya dosya). Arşive giden 223635 kalıp iskelesi oturumunundu; kaynakları 22:36'da değişmiş, bu derleme 22:39'da aynı ağaçtan → içeriyor.

## 22:55 — 1.1: ISKELEKESIT ile aynı görünüş/kesit, statik DWG kat planı, atlamalı ankraj
- Kullanıcı: görünüş ISKELEKESIT'teki gibi aynen; aks seçeneği; etiketlerde kesit; kat planı + akslar statik DWG'den; ANKRAJ yazıları; "1. NORMAL (10m)" yazısı basılmasın; ankrajlar birer atlamalı.
- Görünüş ve A-A kesiti `IskeleKesitRunner.CiGorunusCiz` ile çiziliyor (taban/D1/D2/C1 şablonları, cepli yataylar, kot ve aks ölçü düzeni aynı). ISKELEKESIT davranışı değişmedi (yeni isteğe bağlı parametreler).
- Kat planı: statik DWG verilirse "<KAT> KAT KALIP PLANI" paftasındaki plan kopyası (aks kutusu içindeki tüm nesneler) ST4 akslarına oturtulup kopyalanır (`CiStatikPlanKopyala`, kalıp iskelesi oturumunun `KiStatikAksAc/KiStatikAksSec` yöntemleri yalnız çağrılır). Olmazsa ST4 altlığı + uyarı.
- Aks seçeneği: form onay kutusu + komut satırı istemi (statik DWG yolundan sonra `Akslar çizilsin mi`). Dene.ps1'e `-Aks` eklendi.
- Ankraj: şaşırtmalı (her dikmede iki platform katında bir, en üstte her dikmede); kurtarmazsa aynı kesitle her kata döner. Modele platform diyaframı (her açıklıkta eşdeğer köşegen) eklendi.
- Değişen ortak dosya: `IskeleKesitRunner.cs` (internal giriş + isteğe bağlı parametreler).
- Doğrulama: izole derleme 0 hata; Core Console KOS (statik DWG'li: 880 nesne, Tip 1, 0,82; akssız ST4 altlıklı 29,30 m: Tip 1, 0,93); PNG ile gözle denetim.
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_225441.dll (AutoCAD açık, dosya dosya; 223924 arşive).
- Açık: gerçek AutoCAD'de form denenmedi; ISKELEKESIT komutunun kendisi bu derlemede ayrıca koşturulmadı (kod yolu aynı).

## 22:59 — Ankraj: planda dikme atlamalı
- Kullanıcı şaşırtmalı yerine "Planda dikme atla" seçti. Ankraj her platform katında, her cephede birer dikme atlanarak; cephe uçlarındaki dikmeler hep ankrajlı (`CiPlan.AnkrajAtlanir`, `AktifAnkrajlar`, `AnkrajVar(..., ns)`).
- Yetmezse aynı kesitle her dikmeye dönülür (KOS 29,30 m'de ankraj kuvveti 1,07 → her dikme; 16,80 m'de atlamalı 28 aks, 0,97).
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_225911.dll (225441 arşive).

## 23:18 — Statik plan temizliği, sınır statikten, STA4CAD kotu, tablolar sağ sütunda
- Statik plandan kopyada döşeme etiketleri (isim kutusu + yük + kot simgesi), kiriş/kolon/perde etiketleri ve ölçüler alınmıyor (DOSEME PAFTA, ETIKET CIZGISI, KOT, YUK, OLCU… katmanları + tüm Dimension/yazılar).
- İskele sınırı statik plandaki KIRIS/KOLON/PERDE/DOSEME SINIRI çizgilerinden kuruluyor (StatikBina; uyuşmazsa ST4'e döner, uyarı yazar).
- Kat kotları BuildingBaseKotu + ElevationM (STA4CAD kotu); görünüş/kesit seçilen zemin kotundan başlar.
- ANKRAJ yazısı cephe boşluğunda/platform içinde, bina sınırına girmiyor. Akslar (çizgi, balon, ölçü) iskele zarfından ≥110 cm uzağa kaydırılıyor.
- Hesap özeti + yaklaşık metraj antet sağ sütununa, notların altına, Parametreler biçiminde (ANTET katmanları). Eleman detay başlığındaki alt bilgi satırı kaldırıldı.
- IskeleKesitRunner: yalnız eklenen iç giriş noktası; ISKELEKESIT davranışı aynı.
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_231811.dll (225911 arşivde). Core Console KOS_D1_02 + statik DWG: 0 hata, TİP 1 0,90 YETERLİ. Gerçek AutoCAD'de denenmedi; commit yok.

## 23:27 — Ankrajlar kat seviyesinin 10 cm altında
- Ankrajlar her bina katında kat seviyesinin 10 cm altında; kat arası 4 m'yi aşan yerlerde (zemin–ilk kat dahil) ortaya en yakın platform seviyesinde ara ankraj (kullanıcı: "arada ankraj atabilirsin ama genelde kat seviyelerine uyalım").
- Hesap modeli: düğüm kotları = platform + ankraj kotları; ilk platform çizimdeki gibi ayar mili + 50 cm; ankraj kotunda ankraj borusu (iç–dış dikme) + boyuna kuşak; rüzgâr yükseklik boyunca düğümlere yük yüksekliği oranında, iki sıraya eşit; dikme burkulma boyu platform aralığı.
- Zemin kotu varsayılanı seçilen katın STA4CAD kotu (form + komut satırı).
- KOS (ZEMIN +5,00): birer atlamalı 1,86 yetmedi → her dikmede, TİP 1 0,92 YETERLİ.
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_232725.dll. Gerçek AutoCAD'de denenmedi; commit yok.

## 23:28 — Görünüşteki kırık (devam) çizgisi kaldırıldı
- Yayın: ST4_Plan_ID_Ciz_2027_20261210_232821.dll.

## 23:35 — Sınır kat sınırı çizgisinden, düz köşe, üst ankraj, varsayılanlar
- İskele sınırı önce statik plandaki DOSEME SINIRI (kat sınırı) çizgisinden; kurulamazsa taşıyıcı çizgilerden. 40 cm altı girinti/çıkıntı gönyeli sadeleştirilir → yelpaze köşe yok.
- Hesap: en üst kat ankrajı (son platformun üstünde, korkuluk boyunda) modele girmiyordu → eklendi. Oruç Reis A (OR_Av14-V15, 1. NORMAL, zemin 0): Tip 2, her dikmede ankraj, 0,57 YETERLİ (önce 1,62 YETERSİZ).
- Varsayılan kat "1. NORMAL", zemin kotu 0,00.
- Yayın: ST4_Plan_ID_Ciz_2027_20261210_233501.dll. Gerçek AutoCAD'de denenmedi; commit yok.

## 23:39 — Sınır KAT SINIRI (BEYKENT) katmanından
- Öncelik: KAT SINIRI → DOSEME SINIRI → taşıyıcı çizgiler. Oruç Reis A: iskele yeşil kat sınırı dışında, düz köşe; Tip 2 0,57.
- Yayın: ST4_Plan_ID_Ciz_2027_20261210_233939.dll.

## 23:44 — Rapor PDF hızlandırma (ortak GesRaporu/PdfYazici.cs, küçük değişiklik)
- Logo.Al: logo 200 px yüksekliğe küçültülür (3118x408 alfa maskeli görüntü her sayfada görüntüleyiciyi yavaşlatıyordu).
- İçindekiler nokta dizisi tek kesik çizgi yolu (önce sayfada 1812 ayrı daire).
- Rapor 278 KB → 212 KB. Plan DLL: ST4_Plan_ID_Ciz_2027_20261210_234431.dll. PdfYazici kullanan diğer exe/DLL (GES, Çelik*, İstinat) yeniden derlenmedi.

## 23:46 — Eleman detaylarında profil
- D/C/Y detay etiketleri ve çap ölçüsü hesaptaki kesite göre (Tip 2: D60.3/3.2, ölçü 60.3). Çizim geometrisi şematik, değişmedi.
- Yayın: ST4_Plan_ID_Ciz_2027_20261210_234637.dll.

## 11.12 00:09 — Tip detaylar programdan + görünüş penceresi
- Yeni dosya: ST4_Plan_ID_Ciz/PlanIdDrawingManager.CepheIskelesi.TipDetay.cs (CepheIskelesiCizim partial). Şablondaki hazır tip detay bölgesi (25384..26709 × 2733..4175) klonlanmıyor; yerine 7 detay çiziliyor: tipik sistem (ön+yan, balon+lejant), flanş düğüm, dikme taban, ankraj, platform+korkuluk kesiti, köşe hücresi planı, çıkış merdiveni. Ölçü ve profiller projeden.
- Flanşlı sistem: yatay/korkuluk dikme ekseninde, flanşa kamalı (dış merkezli değil); A-A kesitinde de düzeltildi.
- Görünüş: A-A açıklığı çevresindeki 8 açıklık, başlık B-B, planda B-B işareti, görünüşte A işareti.
- Yayın: ST4_Plan_ID_Ciz_2027_20261211_000937.dll. Core Console + görüntü kontrolü; gerçek AutoCAD yok.

## 11.12 00:23 — Renk, ölçü, ankraj, görünüş, Parametreler, antet
- Tip detay renkleri Plan ID katmanlarına: beton KESIT (151), tarama TARAMA (8), zemin ZEMIN (43), çerçeve 40. Sağ sütun notları (şablon MTEXT) ANTET YAZI katmanına.
- Geometri: aynı dikmede iki ankraj adayı varsa kısa olan; MaksCm+15 üstü ankraj atılmaz (köşe hücresinden geçen 133 cm ankraj kalktı; "cepheden 30–140" hatası).
- Plan: her cephede bir yerde kat sınırı–iskele aralığı ve iskele genişliği ölçüsü.
- Görünüş: ankraj notu kaldırıldı, pencere 12 açıklık, uçta köşe hücresi (70), A-A klasik kesit işareti (CiKesitIsareti).
- Parametreler: şablondaki hazır tablo alınmıyor (bölge SbPr*), metraj altına programdan çiziliyor (Antet.cs).
- Antet: SHEETSUMMARY-40 "---" = proje adı (statik kapakta PROJE SAHİBİ altındaki yazı; yoksa ST4 adı), SHEETSUMMARY-10 "---" = çizim tarihi.
- Yayın: ST4_Plan_ID_Ciz_2027_20261211_002316.dll. Oruç Reis + KOS Core Console; gerçek AutoCAD yok.
- Açık istek: kullanıcı "bütün programlarda antet tarihini çizim tarihiyle doldur" dedi; yalnız CEPHEISKELESI yapıldı.
