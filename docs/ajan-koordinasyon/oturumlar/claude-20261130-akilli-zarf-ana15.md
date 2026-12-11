# Claude — Radye ilave: ana /15 düzeltmesi + güvenlik kontrolü (30.11.2026)

- Durum: tamamlandı (21:30); dosya ayırması yok.
- Sorun: ARD_A_03 (ana ø14/15–ø16/15) akıllı zarfta her yer ø12/15. Kullanıcı: ilave aralığı ana donatıdan bağımsız /20–/30. Kullanıcı vurgusu: temel güvenliği, hata olmamalı.
- Değişen: `ST4_Plan_ID_Ciz/TemelIlaveDenemeCommands.Akilli.cs` (IlaveAralikCm=20; HizaliKumeler 2s yedeği), `ST4_Plan_ID_Ciz/TemelIlaveDenemeCommands.cs` (CizBantlar kontrol noktası, GrupCiz/CizYonKutulariIc toplu yazım + düzeltme, KutuYaz kontrol listesi), yeni `ST4_Plan_ID_Ciz/TemelIlaveDenemeCommands.Guvenlik.cs`, `docs/modul-durum/ST4_Plan_ID_Ciz.md`.
- Doğrulama: Release/net10 0 hata; Core Console ZF_TEST ARD_A_03 + FHM_01, GA_01, VKF_01, CP_03 akıllı açık/kapalı: tüm düğümler karşılanıyor. SAS_TML GPR'si artık yok, koşulamadı. Canlı AutoCAD yok.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261130_212532.dll` + Yardımcı 20261126_172100.
