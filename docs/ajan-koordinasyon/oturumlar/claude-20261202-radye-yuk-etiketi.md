# Claude — Radye temel etiketine yük yazısı (V15 dolgu yükü) — 02.12.2026

- Ajan: Claude Code. Güncelleme: 02.12.2026 20:50. Durum: tamamlandı — dosya ayırması yok.
- Görev: radye etiketinde kalıp planı gibi yük satırı; STA4CAD V15 radye satırı 8. sütun dolgu yükü.
- Kontrol: protokol + son 2 gün kayıtları (çakışan aktif iş yok); görev başı GUNCEL_2027 = Plan 20261201_215203 (+ kilitli kalmış 20261130_212532) + Yardımcı 20261126_172100. Plan kaynağında 01.12 21:52 sonrası yalnız bu işin dosyaları değişti.
- Değişen: `ST4_Plan_ID_Ciz/ST4AksCizCSharp/St4Model.cs` (FillLoadKNm2), `St4Parser.cs` (p[7]/10), `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs` (FormatRadyeLoadLabelLine, AppendRadyeLabel, etiket gruplama anahtarı); yeni `tools/RadyeYuk20261202/**`; `docs/modul-durum/ST4_Plan_ID_Ciz.md`.
- Doğrulama: izole Release/net10 0 hata; Core Console temel planı 4 proje (V15 E_TK_02, MS_GV, S_KYM_D2; V14 CK_20827_2_02) beklenen yük satırları. Canlı AutoCAD denenmedi.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261202_201752.dll` + Yardımcı 20261126_172100; arşiv `NETLOAD/arsiv/GUNCEL_2027_20261202_202003_861`; klasörde yalnız bu iki ST4 DLL var. Commit yok.
- 20:50 düzeltme: V15 sütunları ters okunmuştu (ARD_C_02 Q=5 görünmüyordu). V15+: p[6]=dolgu, p[7]=Q; V14: p[6]=Q. Etiket `G=beton+dolgu Q=…`. Yeni yayın `ST4_Plan_ID_Ciz_2027_20261202_204828.dll` (arşiv GUNCEL_2027_20261202_204930_367). Açık: V14'ten dönüştürülmüş V15 dosyada eski Q değeri dolgu sayılıyor; STA4'te nasıl göründüğü kullanıcıya soruldu.
