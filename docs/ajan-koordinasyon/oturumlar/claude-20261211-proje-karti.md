# Claude — Proje kartı + Proje Paneli (ARGE-001)

- Ajan: Claude Code (Fable 5.2). Görev: ortak proje kartı (PROJE.json) kütüphanesi, "Proje Paneli" masaüstü programı, Kazı Raporu pilot bağlantısı.
- Güncelleme: 11.12.2026 Europe/Istanbul
- Durum: tamamlandı (11.12.2026) — kullanıcı denemesi bekleniyor
- Ayrılan dosyalar: yeni `Ortak/ProjeKarti/**`, yeni `ProjePaneli/**`, `KaziRaporu/**` (karta bağlama), `docs/modul-durum/ProjePaneli.md` (yeni), `docs/modul-durum/KaziRaporu.md`, `docs/modul-durum/INDEX.md` (tek satır), `docs/arge/**` (yeni).
- Ortak çıktı: `ProjePaneli/bin/**`, `KaziRaporu/bin/**` (yalnız bu iki program). AutoCAD DLL'leri, NETLOAD ve diğer programlara dokunulmaz.
- Yapılan: `Ortak/ProjeKarti/` (5 dosya), `ProjePaneli/` (yeni program 1.0), `KaziRaporu/KartBaglantisi.cs` + Girdi/Program/AnaForm/csproj küçük ekler; masaüstü "Proje Paneli.lnk". GesRaporu ve IstinatDuvari kaynakları yalnız Link ile kullanıldı, değiştirilmedi.
- Doğrulama: iki program Release 0 hata; gerçek projede (salt okuma) ve kopya klasörde `--test`; `--formpng` görsel kontrol. Ayrıntı: `docs/modul-durum/ProjePaneli.md`.
- Yayın: masaüstü programları `bin\Uygulama`'da güncel. AutoCAD DLL / NETLOAD değişmedi. Commit yapılmadı.
- 11.12 ek (1.1): kart kendiliğinden oluşur / güncellenir (`ProjePaneli.exe --guncelle`, Kazı "Dosyalardan oku" çağırır); değişen kaynak şeridi; yalnız değişen kaynak yeniden okunur. Doğrulama: kopya klasörde üç senaryo (kart yok → kökte oluştu; ST4 + etüt sonradan geldi; yeni tarihli statik DWG) `--test` ile geçti; iki program Release 0 hata. Arayüz akışı kullanıcı tarafından denenmedi. Commit yok.

## Ek — 1.2 / 1.3 / 1.4 (2026-12-11)

- 1.2: Zemin.YatakKatsayisi (t/m³) eklendi, Zemin.Qt t/m² oldu (kart sürümü 2, eski kart çevrilir).
- 1.3: Klasördeki sismik tehlike haritası PDF'i okunuyor (SismikHarita dosya türü, Deprem.Pga).
- 1.4: Panel kendiliğinden okumuyor (yalnız düğmeyle); onaylı alan yeniden okunmuyor (`ProjeKarti.Oner`).
- Değişen dosyalar: `Ortak/ProjeKarti/*`, `ProjePaneli/*`, `docs/modul-durum/ProjePaneli.md`. AutoCAD DLL'lerine dokunulmadı. Commit yok.
- 1.5: Blok başına ayrı ST4 / statik / mimari dosya (`St4@BLOK` anahtarları, `DosyaBul` kök adından blok çıkarır, `BlokAdi` eşlemesi). Ek değişen dosya: `KaziRaporu/KartBaglantisi.cs`. Commit yok.

## Ek — KAPAK ↔ proje kartı (11.12.2026, durum: tamamlandı, ayırma yok)

- İstek: AutoCAD tarafı kartı okusun, özellikle kapak okumalarında.
- Ayrılan dosyalar: `ST4_Yardimci/KapakKart.cs` (yeni), `ST4_Yardimci/KapakRunner.cs`, `ST4_Yardimci/KapakForm.cs`, `ST4_Yardimci/ST4_Yardimci.csproj` (yalnız Ortak/ProjeKarti Link satırı). Ortak çıktı: `ST4_Yardimci/bin/Debug/net10.0-windows`, `NETLOAD/GUNCEL_2027` (Yardımcı DLL).
- Kontrol: son 2 günün kayıtları okundu (aktif çakışma yok; codex video kaydı tamamlanmış). NETLOAD: Plan 20261211_115204, Yardımcı 20261210_185310.
- Sonuç: KAPAK kartı okuyor ve karta yazıyor. İzole derleme `tools/KapakKart20261211/binYardimci2027` 0 hata; Core Console `-KAPAK` kartlı klasörde 8 alan karttan, kapak çizildi. Yayın `NETLOAD/GUNCEL_2027/ST4_Yardimci_2027_20261211_165029.dll` (AutoCAD açıktı, dosya dosya kopyalandı, hash doğrulandı; eski `NETLOAD/arsiv/GUNCEL_2027_Yardimci_20261211_*`). Plan 20261211_115204 aynı. Canlı AutoCAD'de form denenmedi. Commit yok.

## Ek — Plan ID anteti + iskele formları ↔ proje kartı (11.12.2026, durum: tamamlandı, ayırma yok)

- Ayrılan dosyalar: `ST4_Plan_ID_Ciz/ProjeKartiBaglanti.cs` (yeni), `PlanIdDrawingManager.cs` (BuildAntetValues, 2 satır), `CepheIskelesiCommands.cs`, `KalipIskelesiCommands.cs`, `ST4_Plan_ID_Ciz.csproj` (Ortak/ProjeKarti Link). Çıktı: `tools/KapakKart20261211/binPlan2027`, `NETLOAD/GUNCEL_2027` (Plan DLL).
- Sonuç: antet proje adı (ST4 başlığı boşsa) karttaki yapı sahibinden; Cephe/Kalıp iskelesi formlarında statik proje DWG'si karttan önerilir; cephe iskelesi antetinde kapak yoksa kart adı. Karta 4 alan eklendi: yapı denetim izin belge no, yapı denetim yetkilisi, statik denetçi, statik denetçi sicil (KAPAK denetçi kutusuyla eşli). İzole derleme 0 hata (Plan + Yardımcı), Panel + Kazı 0 hata. Core Console: `-CEPHEISKELESI` kartlı klasörde antette "ÇAĞLAYAN KIZILKAYA İNŞ. TEKS. GIDA" bulundu; `-KAPAK` yeniden geçti. TEMEL50ST4 Core Console'da dosya diyaloğunda takıldığı için o yoldan denenmedi (aynı BuildAntetValues). Yayın: `ST4_Plan_ID_Ciz_2027_20261211_171014.dll`, `ST4_Yardimci_2027_20261211_171007.dll` (AutoCAD açıktı, dosya dosya; eskiler `NETLOAD/arsiv/GUNCEL_2027_20261211_*`). Canlı AutoCAD'de denenmedi. Commit yok.
- 1.8 (19:35): Bilgileri aynı kapaklar da blok olarak eklenir; adsız tek kapak boşluk harfiyle adlanır; ST4 adlarından blok (MD_A/MD_C). Yalnız `ProjePaneli/Okuyucular.cs`, `ProjePaneli/DosyaBul.cs`. Panel Release 0 hata. AutoCAD DLL'ine dokunulmadı.
- 1.9 (12.12.2026 01:15, tamamlandı): KAPAK formuna "Proje seç…" + kart blok listesi; mimari seçilince mimarinin kartı; onaylı kart alanı mimarinin önüne geçer. `ProjeKarti.Kaydet` boş blokları da yazar. Dosyalar: `ST4_Yardimci/KapakKart.cs`, `KapakForm.cs`, `KapakRunner.cs`, `Ortak/ProjeKarti/ProjeKarti.cs`. Yayın `ST4_Yardimci_2027_20261212_011425.dll` (AutoCAD kapalıydı). Panel/Kazı `bin\Uygulama` güncellendi. Plan DLL'i yeniden yayınlanmadı (yalnız okuyor). Commit yok.
