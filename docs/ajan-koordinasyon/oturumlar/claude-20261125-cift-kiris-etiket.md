# claude-20261125-cift-kiris-etiket

- Ajan: Claude (Code). Görev: Kalıp planlarında aynı katta aynı aksta kot farklı (çift) kirişlerin etiketleri üst üste — normal kattakinin etiketi kirişin hemen üstüne, kirişin içine "CIFT KIRIS" (YAZI (BEYKENT), 10 cm).
- Durum: tamamlandı (25.11.2026 21:58) — rezervasyon yok.
- Kontrol: protokol + son 2 gün kayıtları (hepsi tamamlandı, aktif yok). Başta GUNCEL_2027 = Plan 20261124_224532 + Yardımcı 20261124_212419. AutoCAD kapalıydı.
- Değişen: `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs` (DrawBeamsAndWalls etiket döngüsü + `FindCiftKirisDisariEtiketleri`, `CiftKirisNot*` sabitleri), `docs/modul-durum/ST4_Plan_ID_Ciz.md`; yeni `tools/CiftKiris20261125/**` (Build.ps1 izole, Run.ps1 + Native probe CK_TARA/CK_DRAW/CK_BOX, plot.scr, Publish51.ps1, PNG'ler).
- Doğrulama: izole Release net10 0 hata; Core Console: bilsem_06, MS_A_01 (kalıp + Plan ID), AT_01; PNG görsel kontrol. Canlı AutoCAD denenmedi.
- Yayın: GUNCEL_2027 = Plan `ST4_Plan_ID_Ciz_2027_20261125_215432.dll` + Yardımcı 212419 (hash eşit), arşiv `NETLOAD/arsiv/GUNCEL_2027_20261125_215623_476`. Commit yok.
- Açık: kısa çift kirişlerde (≈160 cm) CIFT KIRIS sığmıyor, yazılmıyor; içerideki etiketle kot takımının üst üste binmesi önceden var olan davranış.
- Ek (26.11.2026 12:42, tamamlandı — rezervasyon yok): kullanıcı "etiketler kirişin ortasına kaymış, eski yerinde olsun" dedi. Neden: etiket yeri (uzunluk segmenti) hesabında eş kiriş uç şeritlerinde engel sayılıyordu. Düzeltme: çift kiriş eşleri birbirine engel sayılmıyor (`ciftKirisEsleri`); iki etiket tek kirişteki yerde, biri kirişin üstünde. MS_A_01'de eski DLL'ye göre yalnız 3 çiftin etiketleri değişti; ms_son/bil_son PNG kontrolü. Yayın Plan `ST4_Plan_ID_Ciz_2027_20261126_124018.dll` + Yardımcı 212419, arşiv `NETLOAD/arsiv/GUNCEL_2027_20261126_124142_099`. Yayın sırasında acad.exe açıktı (açık oturumda eski DLL yüklü olabilir). Canlı AutoCAD denenmedi.
