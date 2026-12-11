# Claude — Yardımcı: kalıp planından çizilen hatta kesit (KALIPKESIT) — 03.12.2026

- Ajan: Claude Code. Güncelleme: 03.12.2026 (Europe/Istanbul). Durum: tamamlandı (20:13).
- Görev: kalıp planında kullanıcının çizdiği X/Y hattı boyunca kesilen kiriş, döşeme, kolon, perde ve boşlukları çizimden okuyup Plan ID kalıp kesiti görünümünde (tarama, KESİT ÇİZGİSİ, KESİT SINIRI, ölçü, kot, isim) belirtilen yere kesit çizen Yardımcı komutu.
- Kontrol: protokol + son 2 gün kayıtları (hepsi tamamlandı, aktif çakışan iş yok); GUNCEL_2027 = Plan 20261202_204828 + Yardımcı 20261202_214427.
- Düzenlenecek: yeni `ST4_Yardimci/KalipKesitAnaliz.cs`, `ST4_Yardimci/KalipKesitRunner.cs`, `ST4_Yardimci/Icons/ba_kalipkesit.png`; `ST4_Yardimci/CommandEntry.cs`, `ST4_Yardimci/BaHomeRibbonCatalog.cs`, `ST4_Yardimci/BaCommandIcons.cs`; yeni `tools/KalipKesit20261203/**`; `docs/modul-durum/ST4_Yardimci.md`.
- Ortak çıktı: izole `tools/KalipKesit20261203/binYardimci2027` (ortak bin/obj kullanılmaz); yayın aşamasında `NETLOAD/GUNCEL_2027/`.
- Sonuç: `KALIPKESIT` komutu (Detay grubu, Monolit simge). Analiz 4 örnek projede ACadSharp ile, çizim Core Console'da (aslim C-C, D-D) doğrulandı; izole net10 derleme 0/0.
- Yayın: `NETLOAD/GUNCEL_2027` = Yardımcı 20261203_201035 + Plan 20261202_204828 (arşiv `NETLOAD/arsiv/GUNCEL_2027_20261203_201225_751`). Canlı AutoCAD'de denenmedi; net48 derlenmedi.
