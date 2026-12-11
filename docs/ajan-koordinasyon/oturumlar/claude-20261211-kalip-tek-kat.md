# Claude — Kalıp planı (GPR) tek kat çiziyor

- Ajan: Claude Code (Opus 5.5). Güncelleme: 11.12.2026 21:05 Europe/Istanbul. Durum: tamamlandı. Ayırma yok.
- İstek: MD_B1_01.st4 (makam_dekor_emirgazi) KALIPST4 alınca yalnız tek kat kalıbı çiziliyor.
- Neden: Cephe İskelesi için eklenen `Kalip50LayoutFlags.YalnizKatIndex` (readonly struct). `layoutFlags = default` ile çağrılan tüm kalıp komutlarında değer -1 değil 0 → yalnız Floors[0] çiziliyordu (KALIPST4 → KALIP50/100ST4 ve bayrak vermeyen diğer çağrılar). Projeye özgü değil.
- Değişen: `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs` — değer +1 kaydırmalı alan (`_yalnizKatNo`) olarak saklanır; default = -1 (tüm katlar). CEPHEISKELESI açık dizin verdiği için davranışı aynı.
- Doğrulama: izole Release/net10/2027 0 hata (`tools/KalipTekKat20261211/binPlan2027`). Core Console KALIP50 MD_B1_01: önce "1 benzersiz kat, 2 plan" (yalnız BODRUM), sonra "5 benzersiz kat, 10 plan" (B, Z, 1–4 N grubu, 5 N, Çatı). Gerçek AutoCAD denemesi yok.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261211_205957.dll` (önceki 200056 → `NETLOAD/arsiv/GUNCEL_2027_Plan_20261211_kaliptekkat`). AutoCAD kapalıydı.
