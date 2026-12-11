# claude-20261126-celik-merdiven

- Ajan: Claude (Code masaüstü)
- Görev: Yeni bağımsız program **CelikMerdiven** — çelik merdiven statik hesap + çizim (altlık DWG planından).
- Güncelleme: 26.11.2026 (Europe/Istanbul)
- Durum: aktif
- Düzenlenecek dosyalar: `CelikMerdiven/**` (yeni klasör), `docs/modul-durum/CelikMerdiven.md` (yeni), `docs/modul-durum/INDEX.md` (tek satır ekleme).
- Ortak çıktı: yalnız `CelikMerdiven/bin`, `CelikMerdiven/obj`. NETLOAD / AutoCAD eklentilerine dokunulmaz.
- Bağlantıyla derlenen (değiştirilmeyen) dosyalar: `CelikCati/Cizim.cs`, `CizimGdi.cs`, `CizimPdf.cs`, `Profiller.cs`, `CelikAntet.cs`; `GesRaporu/PdfYazici.cs`.
- Durum güncellemesi (26.11.2026 14:40): **tamamlandı** (Faz 1). Dosya ayırmaları kaldırıldı.
- Yapılan: `CelikMerdiven/` (Girdi, Altlik, Kesit, Model, Cozucu, Hesap, CizimUret, DwgYazici, Rapor, AnaForm, Program), `docs/modul-durum/CelikMerdiven.md`, INDEX satırı, masaüstü kısayolu.
- Doğrulama: Release 0 hata; `--test` örnek altlık; çözücü kapalı çözüm testleri; DWG Core Console 2027 AUDIT 0 hata; PNG ve form ekran görüntüsü gözle kontrol. PDF sayfaları görsel incelenmedi; canlı AutoCAD / kullanıcı denemesi yok.
- Açık: Faz 2 (döner basamak, omurga limon), STASteel karşılaştırması.
- 1.1 (26.11.2026 akşam): kullanıcı notları uygulandı (limon gerçek geometrisi, ana/tali birleşim, kolon başlığı, basamak profili detayı, rapor satırları, kaplama türü). Yalnız `CelikMerdiven/**` ve `docs/modul-durum/CelikMerdiven.md` değişti. Release 0 hata, AUDIT 0 hata. Durum: tamamlandı.
- 2.0–2.1 (26.11.2026 akşam): Faz 2 yanak merdiven + kullanıcının M1 altlığı (kiriş dış yüz, beton ilk rıhtlar + düşey ayak, basamak bağ çubukları, elle kesit). Yalnız `CelikMerdiven/**`, `docs/modul-durum/CelikMerdiven.md`. Release 0 hata, AUDIT 0 hata. Durum: tamamlandı.

## Güncelleme 26.11.2026 22:05 — oturum kapanışı
- Durum: tamamlandı (sürümler 2.3–2.20, ayrıntı `docs/modul-durum/CelikMerdiven.md`). Son derleme `CelikMerdiven/bin/Uygulama` (22:02) masaüstü kısayolunda.
- Sonraki iş (kullanıcı): Faz 3 — tek omurgalı (orta limonluk kirişli) merdiven. Henüz başlanmadı.
- Commit yapılmadı (kullanıcı istemedi).
