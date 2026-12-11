# Claude — MIMARISTA: kırık uçlu aksları düz aktar (adlar aynen) — 02.12.2026

- Ajan: Claude Code. Güncelleme: 02.12.2026 (Europe/Istanbul). Durum: tamamlandı — dosya ayırması yok.
- Görev: mimari çizimde balon yüzünden ucu bükülmüş aksları ST4'e çevirirken düz yap; balon aksın doğrultusuna taşınır, ad (A', L', M'…) aynen kalır.
- Kontrol: protokol + son 2 gün kayıtları (aktif çakışan iş yok); GUNCEL_2027 = Plan 20261202_204828 + Yardımcı 20261126_172100.
- Değişen: `ST4_Yardimci/MimariStaAnaliz.cs`, `ST4_Yardimci/MimariStaRunner.cs`, `ST4_Yardimci/MimariStaForm.cs` (kayıt yeri/adı sorusu), `tools/MimariSta20261114/Dump/Syn3.cs`, `tools/MimariSta20261114/RunSyn3.ps1`, `docs/modul-durum/ST4_Yardimci.md`.
- Ortak çıktı: izole `tools/MimariSta20261114/binYardimci2027`, yayında `NETLOAD/GUNCEL_2027/`.
- Doğrulama: izole Release/net10 0 hata; Core Console RunSyn3 6/6 kırık uç düz, adlar aynen; emre/selcuklu aks raporu eski DLL ile aynı. Canlı AutoCAD ve kullanıcının çizimi denenmedi.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Yardimci_2027_20261202_214427.dll` + Plan 20261202_204828 (arşiv GUNCEL_2027_20261202_214759_290); klasörde yalnız bu iki ST4 DLL. Commit yok.
