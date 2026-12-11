# Claude — KIRISACILIMLARI: h ≥ 60 cm kirişlerde gövde çirozu seçeneği — 08.12.2026

- Ajan: Claude Code. Durum: tamamlandı. Güncelleme: 08.12.2026 13:05 Europe/Istanbul.
- Görev: Kontrol mühendisi notu (TBDY 7.4.1.1(c) gövde çirozu). Kiriş açılımı formuna "Çiroz ekle (yükseklik ≥ 60 cm)" + düşey en az aralık (40) + boyuna aralık (40); kesitte çiroz, görünüşte adetli metraj etiketi.
- Kontrol: PROTOKOL + son 2 gün kayıtları (hepsi tamamlandı, ayırma yok). Başlangıçta GUNCEL_2027 = Plan 20261207_222748 + Yardımcı 20261207_205800.
- Değişen: `ST4_Plan_ID_Ciz/KirisAcilimForm.cs`, `ST4_Plan_ID_Ciz/PlanIdDrawingManager.KirisAcilim.cs`, `ST4_Plan_ID_Ciz/PlanIdDrawingManager.KirisAcilim.Kesit.cs`, yeni `ST4_Plan_ID_Ciz/PlanIdDrawingManager.KirisAcilim.Ciroz.cs`, `docs/modul-durum/ST4_Plan_ID_Ciz.md`; test/yayın `tools/KirisCiroz20261208/**`.
- Doğrulama: izole Release net10 0 hata; Core Console 2027 CK_20827_2_01: çirozlu çizim COMPLETE (görünüş etiketi 23ø8/40 L=72 ÇİROZ vb., kesit + açılım PNG kontrolü, form PNG); seçenek kapalı = eski DLL birebir (35334 nesne, SHA 6E28BABE…); DONATIMETRAJ düzenli ifadesi etiketleri okuyor, kesit açılım yazısı L= içermediğinden sayılmıyor.
- Yayın: `NETLOAD/GUNCEL_2027` = Plan `20261208_125907` + Yardımcı `20261207_205800`; önceki paket `NETLOAD/arsiv/GUNCEL_2027_20261208_130220_296`. Canlı AutoCAD: denenmedi (AutoCAD açık; yeni DLL için yeniden başlatılmalı).
- Revizyon 13:19: tek sıra → orta çiroz, çift → simetrik iki çiroz; kesitte kolon tarzı (dıştan sarma, kısa kol); formdan boyuna aralık kaldırıldı (sabit 40). Yayın Plan `20261208_131825` + Yardımcı `20261207_205800`; önceki paket `NETLOAD/arsiv/GUNCEL_2027_20261208_131903_682`. Kapalı seçenek birebir.
- Revizyon 13:24: kesit çiroz açılımına etriye gibi `ø L=` boyu. Yayın Plan `20261208_132330`; önceki paket `NETLOAD/arsiv/GUNCEL_2027_20261208_132406_409`.
- Açık: eğimli zincir ve KIRISMANUEL yolunda çiroz yok. Dosya/çıktı ayırması kaldırıldı.
