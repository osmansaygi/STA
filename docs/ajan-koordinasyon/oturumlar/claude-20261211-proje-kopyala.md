# Claude — Rapor Birleştir: "Proje Kopyala" sekmesi

- Ajan: Claude Code (Opus 5.5). Güncelleme: 11.12.2026 18:40 Europe/Istanbul. Durum: tamamlandı (ayırma yok).
- İstek: A blok projesini (rapor PDF + çizim DWG) B bloğa kopyala; kapak "BLOK ADI", "A BLOK", antet blok yazısı, STA4CAD rapor başlığındaki "PROJE : X_A" ve "(X_A_02.ST4)" değişsin.
- Değişen: `RaporBirlestir/AnaForm.cs` (iki sekme, kop= argümanı), `Program.cs` (--kopyala), `PaspayDuzelt.cs` (yalnız private→internal), `RaporBirlestir.csproj` (Acad DLL kopyası), yeni `BlokAdiKurali.cs`, `ProjeKopyala.cs`, `ProjeKopyalaPdf.cs`, `ProjeKopyalaPaneli.cs`, yeni `RaporBirlestirAcad/` (Core Console DLL), `docs/modul-durum/RaporBirlestir.md` (1.6).
- Doğrulama: modül durum dosyası 1.6. Deneme çıktıları `tools/ProjeKopyala20261211/out`. AutoCAD DLL / NETLOAD değişmedi. Commit yok.
