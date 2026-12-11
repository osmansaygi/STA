# Claude — Kalıp planında eksik döşeme etiketleri (PR_CD_02) — 09.12.2026

- Ajan: Claude Code. Durum: tamamlandı. Güncelleme: 09.12.2026 15:05 Europe/Istanbul.
- Sorun: PR_CD_02.ST4 kalıp planında kirişle ayrılmış bazı döşemelerin etiketi yok. Neden: `ComputeSlabIdsToLabel` aynı kalınlık/kot/yük ve `Touches` olan döşemeleri tek etikete topluyor; kiriş ucunda köşe noktası teması da `Touches` sayılıyordu.
- Değişen: `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs` (birleşimde ortak kenar ≥ 50 cm şartı, `SharedBoundaryLengthCm`), `docs/modul-durum/ST4_Plan_ID_Ciz.md`.
- Doğrulama: izole Release net10/2027 0 hata. Core Console KALIP50: PR_CD_02 Z katı 90 → 98 etiket (DZ-013/016/022/031/033/040/077/084 geldi; 2098–2102 ara sahanlık bilinçli etiketsiz), görsel kontrol `tools/DosemeEtiket20261209/KALIP50.png`. CK_20827_2_01 etiket sayıları aynı.
- Yayın: Plan `ST4_Plan_ID_Ciz_2027_20261209_150022` + Yardımcı 20261208_184232, hash PASS, eski `NETLOAD/arsiv/GUNCEL_2027_20261209_150148_879`. Canlı AutoCAD denenmedi.
- Açık iş yok. Dosya/çıktı ayırması yok.
