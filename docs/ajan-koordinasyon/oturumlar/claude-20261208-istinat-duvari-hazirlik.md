# Claude — Betonarme istinat duvarı programı: araştırma + 1.0 uygulama — 08.12.2026

- Ajan: Claude Code. Durum: tamamlandı (dosya ayırması kalmadı). Güncelleme: 08.12.2026 Europe/Istanbul.
- Görev: Yeni bağımsız program `IstinatDuvari/` (konsol T / L istinat duvarı hesap + DWG pafta + PDF rapor).
- Kontrol: PROTOKOL + son 2 gün kayıtları. Mevcut modül / DLL / NETLOAD / bundle'a dokunulmadı; AutoCAD eklentisi değil, menü / panel değişmedi.
- Yazılan: `IstinatDuvari/**` (yeni), `docs/istinat-duvari/**`, `docs/modul-durum/IstinatDuvari.md`, `docs/modul-durum/INDEX.md` (bir satır).
- Bağlantılı okunan, değiştirilmeyen: `CelikCati/{Cizim,CizimGdi,CizimPdf,CelikAntet}.cs`, `GesRaporu/PdfYazici.cs`; `CelikParapet/Varliklar/celik_antet.dwg` kopyalandı.
- Teslim: Release derleme 0 hata / 0 uyarı → `IstinatDuvari/bin/Uygulama/IstinatDuvari.exe`; masaüstü "İstinat Duvarı.lnk".
- Doğrulama: 10 Sta4CAD `.ist` ile 200 değer ≤ %1,5; AFAD Örnek 1 katsayıları; DWG Core Console AUDIT 0 hata; PNG / PDF gözle. Gerçek AutoCAD'de açılış ve kullanıcı denemesi yapılmadı.
- Açık: çok kesitli pafta, kayma dişi, ön görünüş sonraki sürüm. Commit yapılmadı.
