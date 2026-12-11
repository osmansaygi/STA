# Claude — KOLONST4 aplikasyon formu: düşey / kapama açılım ayar düğmeleri — 08.12.2026

- Ajan: Claude Code. Durum: tamamlandı. Güncelleme: 08.12.2026 17:20 Europe/Istanbul.
- Görev: Kolon Aplikasyon Planı formuna "Kolon düşey ayarları" ve "Kapama perde ayarları" düğmeleri; eklenen açılımlar bu ayarlara göre çizilir (düşey açılım ölçeği 1/25–1/50 aplikasyona özel).
- Kontrol: PROTOKOL + son 2 gün kayıtları (hepsi tamamlandı, ayırma yok). GUNCEL_2027 = Plan 20261208_162742 + Yardımcı 20261207_205800.
- Ayrılan: `ST4_Plan_ID_Ciz/KolonApplicationForm.cs`, `ST4_Plan_ID_Ciz/KolonDuseyForm.cs`, `ST4_Plan_ID_Ciz/KapamaPerdeForm.cs`, `ST4_Plan_ID_Ciz/CommandEntry.cs` (RunKolonApplication), `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs` (DrawColumnApplicationPlan), `ST4_Plan_ID_Ciz/PlanIdDrawingManager.KolonApplicationVertical.cs`, `docs/modul-durum/ST4_Plan_ID_Ciz.md`.
- Ortak çıktı: izole derleme `tools/KolonDuseySecenek20261208/` (binPlan2027/objPlan2027); yayın `NETLOAD/GUNCEL_2027/` + `NETLOAD/arsiv/`.
- Değişen: `ST4_Plan_ID_Ciz/KolonApplicationForm.cs` (iki düğme, `DuseyOlcek25`), `ST4_Plan_ID_Ciz/KolonDuseyForm.cs` ve `ST4_Plan_ID_Ciz/KapamaPerdeForm.cs` (ayar modu), `ST4_Plan_ID_Ciz/CommandEntry.cs`, `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs`, `ST4_Plan_ID_Ciz/PlanIdDrawingManager.KolonApplicationVertical.cs`, `docs/modul-durum/ST4_Plan_ID_Ciz.md`; test `tools/AplikasyonAyar20261208/**`.
- Doğrulama: izole Release net10 0 hata; Core Console 2027 CK_20827_2_01 aplikasyon + düşey (1/25 ve 1/50) + kapama hatasız; 5 form PNG kontrolü.
- Yayın: `NETLOAD/GUNCEL_2027` = Plan `20261208_171733` + Yardımcı `20261207_205800`; önceki paket `NETLOAD/arsiv/GUNCEL_2027_20261208_171803_102`. Canlı AutoCAD: denenmedi. Dosya/çıktı ayırması kaldırıldı.
