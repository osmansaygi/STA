# Claude — OTODONATI: radye/mantar alt-üst bindirmeleri şaşırtmalı — 08.12.2026

- Ajan: Claude Code. Durum: tamamlandı. Güncelleme: 08.12.2026 18:50 Europe/Istanbul.
- Görev: Üst donatı parçalaması alt donatının bindirme yerleriyle çakışmasın (üst sağdan başlasın; yine çakışırsa ilk parça 600).
- Kontrol: PROTOKOL + son 2 gün kayıtları (hepsi tamamlandı). GUNCEL_2027 = Plan 20261208_171733 + Yardımcı 20261207_205800.
- Ayrılan: `ST4_Yardimci/OtoDonatiRunner.cs`, `docs/modul-durum/ST4_Yardimci.md`.
- Ortak çıktı: izole derleme `tools/OtoDonatiSasirtma20261208/`; yayın `NETLOAD/GUNCEL_2027/` + `NETLOAD/arsiv/`.
- Değişen: `ST4_Yardimci/OtoDonatiRunner.cs` (SplitSpanStaggered, SplitSpanFirstFixed, BodiesWithFirst ayrıştırması, LapZones/MinZoneClear/MirrorSegs; üst çağrılarına alt Ø/gönye referansı), `docs/modul-durum/ST4_Yardimci.md`; test `tools/OtoDonatiSasirtma20261208/**`.
- Doğrulama: izole Release net10 0 hata; Probe (yansıma) 11–50 m × ø14/ø20 tüm durumlarda bindirmeler ayrışık; Core Console 2027 AcProbe SASPROBE 7 dikdörtgen: eski DLL üst/alt bindirme aynı yerde, yeni ayrışık, alt satırlar birebir.
- Yayın: `NETLOAD/GUNCEL_2027` = Plan `20261208_184529` (başka ajan) + Yardımcı `20261208_184232`; önceki paket `NETLOAD/arsiv/GUNCEL_2027_20261208_184850_920`. Canlı AutoCAD: denenmedi. Dosya/çıktı ayırması kaldırıldı.
