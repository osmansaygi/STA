# claude-20261127-celik-markiz

- Ajan: Claude (Code masaüstü)
- Görev: Yeni bağımsız program **CelikMarkiz** — bina girişinde iki betonarme kolon arasına ankrajlı iki örme (kafes) çelik kiriş; markiz yükleri (G, kar, rüzgâr, deprem) + cephe dikmelerinden gelen rüzgâr tepkileri. Cephe düşey elemanları kapsam dışı (çizim ve raporda belirtilir). Acil iş: `Desktop\MARKIZ.dwg` hesap + çizim.
- Güncelleme: 27.11.2026 (Europe/Istanbul)
- Durum: aktif
- Düzenlenecek dosyalar: `CelikMarkiz/**` (yeni), `docs/modul-durum/CelikMarkiz.md` (yeni), `docs/modul-durum/INDEX.md` (tek satır), `output/celik-markiz/**`, masaüstü "Çelik Markiz.lnk".
- Bağlantıyla derlenecek (değiştirilmeyecek): `CelikCati/Cizim.cs`, `CizimGdi.cs`, `CizimPdf.cs`, `Profiller.cs`, `CelikAntet.cs`, `AnkrajVidaDetayi.cs`, `Ruzgar.cs`; `GesRaporu/PdfYazici.cs`.
- Ortak çıktı: yalnız `CelikMarkiz/bin`, `CelikMarkiz/obj`. NETLOAD / AutoCAD eklentilerine dokunulmaz.

## Kapanış 27.11.2026 — 1.0
- Durum: tamamlandı (1.0); dosya ayırmaları kaldırıldı.
- Eklenen: `CelikMarkiz/**`, `docs/modul-durum/CelikMarkiz.md`, `docs/modul-durum/INDEX.md` (tek satır), `output/celik-markiz/**`, masaüstü "Çelik Markiz.lnk", masaüstü `MARKIZ STATIK HESAP.pdf` + `MARKIZ CELIK PROJE.dwg` (acil iş teslimi).
- Doğrulama: Release 0 hata, örnek tümü yeterli, denge, AUDIT 0 hata, PNG / PDF / form gözle. Commit yok. NETLOAD'a dokunulmadı.

## Güncelleme 27.11.2026 — 1.1 (2U / HEA / HEB, sade birleşimler)
- Durum: tamamlandı. Yalnız `CelikMarkiz/**`, `docs/modul-durum/CelikMarkiz.md`, masaüstü teslim dosyaları değişti. AUDIT 0 hata. Commit yok.

## Güncelleme 27.11.2026 — 1.2 gergi uç birleşimleri
- Durum: tamamlandı. Yalnız `CelikMarkiz/**`, modül kaydı, masaüstü teslim dosyaları. AUDIT 0 hata. Commit yok.

## Güncelleme 27.11.2026 — 1.3 kapsamlı hesap gözden geçirmesi
- Durum: tamamlandı. Yalnız `CelikMarkiz/**`, modül kaydı, masaüstü teslim dosyaları. AUDIT 0 hata. `bin/Uygulama` program kapatıldıktan sonra güncellendi. Commit yok.
